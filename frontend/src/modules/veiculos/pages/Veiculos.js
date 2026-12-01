import React, { useCallback, useEffect, useState } from "react";

import makeStyles from "@mui/styles/makeStyles";
import Paper from "@mui/material/Paper";
import Table from "@mui/material/Table";
import TableHead from "@mui/material/TableHead";
import TableBody from "@mui/material/TableBody";
import TableRow from "@mui/material/TableRow";
import TableCell from "@mui/material/TableCell";
import TextField from "@mui/material/TextField";
import MenuItem from "@mui/material/MenuItem";
import Button from "@mui/material/Button";
import IconButton from "@mui/material/IconButton";
import Chip from "@mui/material/Chip";
import Tooltip from "@mui/material/Tooltip";
import Avatar from "@mui/material/Avatar";
import AddIcon from "@mui/icons-material/Add";
import EditOutlinedIcon from "@mui/icons-material/EditOutlined";
import DeleteOutlineIcon from "@mui/icons-material/DeleteOutline";
import DirectionsCarOutlinedIcon from "@mui/icons-material/DirectionsCarOutlined";

import MainContainer from "../../../components/MainContainer";
import MainHeader from "../../../components/MainHeader";
import MainHeaderButtonsWrapper from "../../../components/MainHeaderButtonsWrapper";
import Title from "../../../components/Title";
import ConfirmationModal from "../../../components/ConfirmationModal";
import api from "../../../services/api";
import toastError from "../../../errors/toastError";
import usePermissions from "../../../hooks/usePermissions";
import { useModulos } from "../../../platform/modulos/ModulosContext";
import { useEventosDaEmpresa } from "../../../platform/realtime/useEventosDaEmpresa";
import VeiculoModal from "../VeiculoModal";
import { SITUACOES, anos, formatarPreco, situacao } from "../formatos";

const useStyles = makeStyles((theme) => ({
	papel: { flex: 1, overflowY: "auto", ...theme.scrollbarStyles },
	filtros: { display: "flex", gap: 12, flexWrap: "wrap", padding: theme.spacing(2) },
	veiculo: { display: "flex", alignItems: "center", gap: 12 },
	titulo: { fontWeight: 600 },
	detalhe: { fontSize: "0.8125rem", color: theme.palette.unmess.textoApagado },
	vazio: { padding: theme.spacing(6), textAlign: "center", color: theme.palette.unmess.textoApagado },
}));

const Veiculos = () => {
	const classes = useStyles();
	const { can } = usePermissions();
	const { ativo, termo } = useModulos();
	const [busca, setBusca] = useState("");
	const [filtro, setFiltro] = useState("");
	const [lista, setLista] = useState({ vehicles: [], count: 0 });
	const [modal, setModal] = useState({ aberto: false, veiculo: null });
	const [excluindo, setExcluindo] = useState(null);

	const carregar = useCallback(async () => {
		try {
			const params = new URLSearchParams();
			if (busca) params.set("searchParam", busca);
			if (filtro) params.set("status", filtro);
			const { data } = await api.get(`/vehicles?${params.toString()}`);
			setLista(data);
		} catch (err) {
			toastError(err);
		}
	}, [busca, filtro]);

	useEffect(() => {
		const temporizador = setTimeout(carregar, 300);
		return () => clearTimeout(temporizador);
	}, [carregar]);

	useEventosDaEmpresa(["vehicle"], carregar);

	const excluir = async () => {
		try {
			await api.delete(`/vehicles/${excluindo.id}`);
			setExcluindo(null);
			carregar();
		} catch (err) {
			toastError(err);
		}
	};

	if (!ativo("veiculos")) {
		return (
			<MainContainer>
				<div className={classes.vazio}>O módulo de veículos está desligado. Ative em Ajustes &gt; Módulos e ramo.</div>
			</MainContainer>
		);
	}

	const podeGerenciar = can("vehicles:manage");

	return (
		<MainContainer>
			<MainHeader>
				<Title>{`${termo("products", "Veículos")} (${lista.count})`}</Title>
				<MainHeaderButtonsWrapper>
					{podeGerenciar && (
						<Button variant="contained" startIcon={<AddIcon />} onClick={() => setModal({ aberto: true, veiculo: null })}>
							Novo veículo
						</Button>
					)}
				</MainHeaderButtonsWrapper>
			</MainHeader>
			<Paper className={classes.papel} variant="outlined">
				<div className={classes.filtros}>
					<TextField size="small" placeholder="Marca, modelo, versão ou placa" value={busca} onChange={(e) => setBusca(e.target.value)} sx={{ minWidth: 280 }} />
					<TextField size="small" select label="Situação" value={filtro} onChange={(e) => setFiltro(e.target.value)} sx={{ minWidth: 160 }}>
						<MenuItem value="">Todas</MenuItem>
						{SITUACOES.map((opcao) => (
							<MenuItem key={opcao.valor} value={opcao.valor}>
								{opcao.rotulo}
							</MenuItem>
						))}
					</TextField>
				</div>
				{lista.vehicles.length === 0 ? (
					<div className={classes.vazio}>Nenhum veículo encontrado.</div>
				) : (
					<Table size="small">
						<TableHead>
							<TableRow>
								<TableCell>Veículo</TableCell>
								<TableCell>Ano</TableCell>
								<TableCell>Placa</TableCell>
								<TableCell align="right">Preço</TableCell>
								<TableCell align="center">Situação</TableCell>
								{podeGerenciar && <TableCell align="right" />}
							</TableRow>
						</TableHead>
						<TableBody>
							{lista.vehicles.map((veiculo) => (
								<TableRow key={veiculo.id} hover>
									<TableCell>
										<div className={classes.veiculo}>
											<Avatar variant="rounded" src={veiculo.photoUrl || undefined}>
												<DirectionsCarOutlinedIcon />
											</Avatar>
											<div>
												<div className={classes.titulo}>{veiculo.title}</div>
												<div className={classes.detalhe}>
													{[veiculo.color, veiculo.fuel, veiculo.transmission].filter(Boolean).join(" · ")}
												</div>
											</div>
										</div>
									</TableCell>
									<TableCell>{anos(veiculo)}</TableCell>
									<TableCell>{veiculo.plate}</TableCell>
									<TableCell align="right">{formatarPreco(veiculo.price)}</TableCell>
									<TableCell align="center">
										<Chip size="small" color={situacao(veiculo.status).cor} label={situacao(veiculo.status).rotulo} />
									</TableCell>
									{podeGerenciar && (
										<TableCell align="right">
											<Tooltip title="Editar">
												<IconButton size="small" onClick={() => setModal({ aberto: true, veiculo })}>
													<EditOutlinedIcon fontSize="small" />
												</IconButton>
											</Tooltip>
											<Tooltip title="Excluir">
												<IconButton size="small" onClick={() => setExcluindo(veiculo)}>
													<DeleteOutlineIcon fontSize="small" />
												</IconButton>
											</Tooltip>
										</TableCell>
									)}
								</TableRow>
							))}
						</TableBody>
					</Table>
				)}
			</Paper>
			<VeiculoModal aberto={modal.aberto} veiculo={modal.veiculo} onFechar={() => setModal({ aberto: false, veiculo: null })} onSalvo={carregar} />
			<ConfirmationModal title={`Excluir ${excluindo?.title || "veículo"}?`} open={!!excluindo} onClose={() => setExcluindo(null)} onConfirm={excluir}>
				Os interesses registrados para este veículo também serão apagados.
			</ConfirmationModal>
		</MainContainer>
	);
};

export default Veiculos;
