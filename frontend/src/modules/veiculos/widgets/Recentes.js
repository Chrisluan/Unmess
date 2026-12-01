import React, { useCallback, useEffect, useState } from "react";
import { Link as RouterLink } from "react-router-dom";

import makeStyles from "@mui/styles/makeStyles";
import Chip from "@mui/material/Chip";
import Link from "@mui/material/Link";

import api from "../../../services/api";
import { AvisoDoWidget, Carregando } from "../../../platform/widgets/MolduraDoWidget";
import { useEventosDaEmpresa } from "../../../platform/realtime/useEventosDaEmpresa";
import { formatarPreco, situacao } from "../formatos";

const useStyles = makeStyles((theme) => ({
	lista: { listStyle: "none", margin: 0, padding: 0, display: "flex", flexDirection: "column" },
	linha: {
		display: "flex",
		alignItems: "center",
		gap: 8,
		padding: "8px 0",
		borderBottom: `1px solid ${theme.palette.unmess.linha}`,
		"&:last-child": { borderBottom: 0 },
	},
	nome: { flex: 1, minWidth: 0, fontSize: "0.875rem", fontWeight: 600, overflow: "hidden", textOverflow: "ellipsis", whiteSpace: "nowrap" },
	preco: { fontSize: "0.8125rem", color: theme.palette.unmess.textoApagado },
}));

const Recentes = ({ settings }) => {
	const classes = useStyles();
	const [veiculos, setVeiculos] = useState(null);
	const [erro, setErro] = useState(false);
	const limite = Number(settings.limit || 8);

	const carregar = useCallback(async () => {
		try {
			const params = new URLSearchParams();
			if (settings.status) params.set("status", settings.status);
			const { data } = await api.get(`/vehicles?${params.toString()}`);
			setVeiculos(data.vehicles.slice(0, limite));
			setErro(false);
		} catch {
			setErro(true);
		}
	}, [settings.status, limite]);

	useEffect(() => {
		carregar();
	}, [carregar]);

	useEventosDaEmpresa(["vehicle"], carregar);

	if (erro && !veiculos) return <AvisoDoWidget>Não foi possível carregar o estoque.</AvisoDoWidget>;
	if (!veiculos) return <Carregando />;
	if (veiculos.length === 0) {
		return (
			<AvisoDoWidget icone={false}>
				Nenhum veículo ainda.{" "}
				<Link component={RouterLink} to="/veiculos">
					Cadastrar
				</Link>
			</AvisoDoWidget>
		);
	}

	return (
		<ul className={classes.lista}>
			{veiculos.map((veiculo) => (
				<li key={veiculo.id} className={classes.linha}>
					<span className={classes.nome}>{veiculo.title}</span>
					<span className={classes.preco}>{formatarPreco(veiculo.price)}</span>
					<Chip size="small" color={situacao(veiculo.status).cor} label={situacao(veiculo.status).rotulo} />
				</li>
			))}
		</ul>
	);
};

export default Recentes;
