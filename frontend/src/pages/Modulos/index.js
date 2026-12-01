import React, { useContext, useEffect, useMemo, useState } from "react";
import { toast } from "react-toastify";

import makeStyles from "@mui/styles/makeStyles";
import Paper from "@mui/material/Paper";
import Switch from "@mui/material/Switch";
import Chip from "@mui/material/Chip";
import Button from "@mui/material/Button";
import Dialog from "@mui/material/Dialog";
import DialogTitle from "@mui/material/DialogTitle";
import DialogContent from "@mui/material/DialogContent";
import DialogActions from "@mui/material/DialogActions";
import Typography from "@mui/material/Typography";
import CheckCircleIcon from "@mui/icons-material/CheckCircle";

import MainContainer from "../../components/MainContainer";
import MainHeader from "../../components/MainHeader";
import Title from "../../components/Title";
import api from "../../services/api";
import toastError from "../../errors/toastError";
import { AuthContext } from "../../context/Auth/AuthContext";
import { useModulos } from "../../platform/modulos/ModulosContext";

const useStyles = makeStyles((theme) => {
	const c = theme.palette.unmess;
	return {
		conteudo: { flex: 1, overflowY: "auto", display: "flex", flexDirection: "column", gap: theme.spacing(3), paddingBottom: theme.spacing(3), ...theme.scrollbarStyles },
		secao: { padding: theme.spacing(2.5), borderRadius: 16 },
		tituloSecao: { margin: 0, fontSize: "1rem", fontWeight: 700 },
		ajuda: { margin: "4px 0 16px", fontSize: "0.875rem", color: c.textoApagado },
		ramos: { display: "grid", gridTemplateColumns: "repeat(auto-fill, minmax(240px, 1fr))", gap: 12 },
		ramo: {
			display: "flex",
			flexDirection: "column",
			gap: 8,
			padding: 16,
			borderRadius: 12,
			border: `1px solid ${c.linha}`,
		},
		ramoAtual: { borderColor: theme.palette.primary.main, backgroundColor: c.primariaSuave },
		ramoNome: { fontWeight: 700, display: "flex", alignItems: "center", gap: 6 },
		ramoDescricao: { fontSize: "0.8125rem", color: c.textoApagado, flex: 1 },
		modulo: {
			display: "flex",
			alignItems: "center",
			gap: 16,
			padding: "14px 0",
			borderBottom: `1px solid ${c.linha}`,
			"&:last-child": { borderBottom: 0 },
		},
		moduloTexto: { flex: 1, minWidth: 0 },
		moduloNome: { fontWeight: 600, display: "flex", gap: 8, alignItems: "center", flexWrap: "wrap" },
		moduloDescricao: { fontSize: "0.8125rem", color: c.textoApagado },
		aviso: { padding: theme.spacing(4), textAlign: "center", color: c.textoApagado },
	};
});

const ERROS = {
	ERR_MODULE_ESSENTIAL: "Este módulo é essencial e não pode ser desligado.",
};

const Modulos = () => {
	const classes = useStyles();
	const { user } = useContext(AuthContext);
	const { modulos, ramo, disponivel, carregado, recarregar } = useModulos();
	const [ramos, setRamos] = useState([]);
	const [confirmando, setConfirmando] = useState(null);
	const [ocupado, setOcupado] = useState(false);

	const ehAdmin = user?.profile === "admin" || user?.profile === "super";
	const rotulos = useMemo(() => Object.fromEntries(modulos.map((modulo) => [modulo.key, modulo.label])), [modulos]);

	useEffect(() => {
		api
			.get("/segments")
			.then(({ data }) => setRamos(data))
			.catch(() => setRamos([]));
	}, []);

	const alternar = async (modulo) => {
		setOcupado(true);
		try {
			await api.put(`/modules/${modulo.key}`, { enabled: !modulo.enabled });
			await recarregar();
		} catch (err) {
			const codigo = err?.response?.data?.error || "";
			if (codigo.startsWith("ERR_MODULE_REQUIRED_BY:")) {
				const dependente = codigo.split(":")[1];
				toast.error(`Desligue antes o módulo "${rotulos[dependente] || dependente}", que depende deste.`);
			} else if (ERROS[codigo]) {
				toast.error(ERROS[codigo]);
			} else {
				toastError(err);
			}
		} finally {
			setOcupado(false);
		}
	};

	const aplicarRamo = async () => {
		setOcupado(true);
		try {
			const { data } = await api.post(`/segments/${confirmando.key}/apply`);
			toast.success(
				data.boardCreated
					? `Ramo "${confirmando.label}" aplicado. O quadro "${confirmando.funnel}" foi criado no funil.`
					: `Ramo "${confirmando.label}" aplicado.`
			);
			setConfirmando(null);
			await recarregar();
		} catch (err) {
			toastError(err);
		} finally {
			setOcupado(false);
		}
	};

	if (carregado && !disponivel) {
		return (
			<MainContainer>
				<div className={classes.aviso}>Não foi possível falar com o servidor da plataforma. Confira se o backend .NET está no ar.</div>
			</MainContainer>
		);
	}

	return (
		<MainContainer>
			<MainHeader>
				<Title>Módulos e ramo</Title>
			</MainHeader>
			<div className={classes.conteudo}>
				<Paper variant="outlined" className={classes.secao}>
					<h2 className={classes.tituloSecao}>Ramo de atuação</h2>
					<p className={classes.ajuda}>
						O ramo liga os módulos certos, cria um funil com as etapas do seu negócio, ajusta os nomes das telas e monta o painel
						inicial. Nada é apagado: módulos podem ser ligados e desligados depois.
					</p>
					<div className={classes.ramos}>
						{ramos.map((item) => {
							const atual = item.key === ramo?.key;
							return (
								<div key={item.key} className={`${classes.ramo} ${atual ? classes.ramoAtual : ""}`}>
									<span className={classes.ramoNome}>
										{atual && <CheckCircleIcon fontSize="small" color="primary" />}
										{item.label}
									</span>
									<span className={classes.ramoDescricao}>{item.description}</span>
									{ehAdmin && (
										<Button size="small" variant={atual ? "outlined" : "contained"} onClick={() => setConfirmando(item)} disabled={ocupado}>
											{atual ? "Aplicar de novo" : "Usar este ramo"}
										</Button>
									)}
								</div>
							);
						})}
					</div>
				</Paper>

				<Paper variant="outlined" className={classes.secao}>
					<h2 className={classes.tituloSecao}>Módulos</h2>
					<p className={classes.ajuda}>Módulo desligado some do menu, dos widgets e das rotas da API para toda a empresa.</p>
					{modulos.map((modulo) => (
						<div key={modulo.key} className={classes.modulo}>
							<div className={classes.moduloTexto}>
								<div className={classes.moduloNome}>
									{modulo.label}
									{modulo.essential && <Chip size="small" label="Essencial" />}
									{modulo.dependsOn.length > 0 && (
										<Chip size="small" variant="outlined" label={`Precisa de ${modulo.dependsOn.map((chave) => rotulos[chave] || chave).join(", ")}`} />
									)}
								</div>
								<div className={classes.moduloDescricao}>{modulo.description}</div>
							</div>
							<Switch
								checked={modulo.enabled}
								disabled={!ehAdmin || modulo.essential || ocupado}
								onChange={() => alternar(modulo)}
								inputProps={{ "aria-label": `Ligar ou desligar ${modulo.label}` }}
							/>
						</div>
					))}
				</Paper>
			</div>

			<Dialog open={!!confirmando} onClose={() => setConfirmando(null)} maxWidth="xs" fullWidth>
				<DialogTitle>Usar o ramo {confirmando?.label}?</DialogTitle>
				<DialogContent>
					<Typography variant="body2" gutterBottom>
						Módulos que serão ligados: {(confirmando?.modules || []).map((chave) => rotulos[chave] || chave).join(", ") || "nenhum"}.
					</Typography>
					{confirmando?.funnel && (
						<Typography variant="body2" gutterBottom>
							Um quadro {`“${confirmando.funnel}”`} será criado no funil, se ainda não existir.
						</Typography>
					)}
					<Typography variant="body2" color="text.secondary">
						Quem ainda não personalizou o painel passa a ver o painel padrão do ramo.
					</Typography>
				</DialogContent>
				<DialogActions>
					<Button onClick={() => setConfirmando(null)}>Cancelar</Button>
					<Button variant="contained" onClick={aplicarRamo} disabled={ocupado}>
						Aplicar
					</Button>
				</DialogActions>
			</Dialog>
		</MainContainer>
	);
};

export default Modulos;
