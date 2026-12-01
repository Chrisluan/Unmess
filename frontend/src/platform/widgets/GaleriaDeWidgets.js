import React, { useContext, useMemo, useState } from "react";

import makeStyles from "@mui/styles/makeStyles";
import Drawer from "@mui/material/Drawer";
import TextField from "@mui/material/TextField";
import ButtonBase from "@mui/material/ButtonBase";
import IconButton from "@mui/material/IconButton";
import Chip from "@mui/material/Chip";
import CloseIcon from "@mui/icons-material/Close";

import { AuthContext } from "../../context/Auth/AuthContext";
import usePermissions from "../../hooks/usePermissions";
import { useModulos } from "../modulos/ModulosContext";
import { widgetsDoSlot } from "./registro";

const useStyles = makeStyles((theme) => {
	const c = theme.palette.unmess;
	return {
		painel: { width: 360, maxWidth: "100vw", padding: 20, display: "flex", flexDirection: "column", gap: 14 },
		topo: { display: "flex", alignItems: "center", justifyContent: "space-between" },
		titulo: { margin: 0, fontSize: "1.0625rem", fontWeight: 700 },
		lista: { display: "flex", flexDirection: "column", gap: 10, overflowY: "auto" },
		cartao: {
			width: "100%",
			textAlign: "left",
			display: "flex",
			flexDirection: "column",
			alignItems: "flex-start",
			gap: 6,
			padding: 14,
			borderRadius: 12,
			border: `1px solid ${c.linha}`,
			"&:hover": { backgroundColor: c.hover },
		},
		nome: { fontWeight: 600, fontSize: "0.9375rem", color: c.texto },
		descricao: { fontSize: "0.8125rem", color: c.textoApagado },
		vazio: { fontSize: "0.875rem", color: c.textoApagado },
	};
});

const GaleriaDeWidgets = ({ aberta, slot, onFechar, onEscolher }) => {
	const classes = useStyles();
	const { canAny, isSuper } = usePermissions();
	const { user } = useContext(AuthContext);
	const { ativo, modulos } = useModulos();
	const [busca, setBusca] = useState("");

	const rotuloDoModulo = useMemo(() => Object.fromEntries(modulos.map((modulo) => [modulo.key, modulo.label])), [modulos]);

	const disponiveis = useMemo(() => {
		const termo = busca.trim().toLowerCase();
		return widgetsDoSlot(slot, { ativo, canAny, isSuper: isSuper || user?.profile === "super" }).filter(
			(definicao) => !termo || `${definicao.title} ${definicao.description}`.toLowerCase().includes(termo)
		);
	}, [slot, ativo, canAny, isSuper, user?.profile, busca]);

	return (
		<Drawer anchor="right" open={aberta} onClose={onFechar}>
			<div className={classes.painel}>
				<div className={classes.topo}>
					<h2 className={classes.titulo}>Adicionar widget</h2>
					<IconButton onClick={onFechar} aria-label="Fechar">
						<CloseIcon />
					</IconButton>
				</div>
				<TextField size="small" placeholder="Buscar widget" value={busca} onChange={(e) => setBusca(e.target.value)} autoFocus />
				<div className={classes.lista}>
					{disponiveis.length === 0 && <span className={classes.vazio}>Nenhum widget disponível para esta tela.</span>}
					{disponiveis.map((definicao) => (
						<ButtonBase key={definicao.key} className={classes.cartao} onClick={() => onEscolher(definicao)}>
							<span className={classes.nome}>{definicao.title}</span>
							{definicao.description && <span className={classes.descricao}>{definicao.description}</span>}
							<Chip size="small" label={rotuloDoModulo[definicao.module] || definicao.module} />
						</ButtonBase>
					))}
				</div>
			</div>
		</Drawer>
	);
};

export default GaleriaDeWidgets;
