import React, { useCallback, useEffect, useState } from "react";

import makeStyles from "@mui/styles/makeStyles";
import Button from "@mui/material/Button";
import ScheduleOutlinedIcon from "@mui/icons-material/ScheduleOutlined";
import LockClockOutlinedIcon from "@mui/icons-material/LockClockOutlined";

import api from "../../services/api";
import { useEventosDaEmpresa } from "../../platform/realtime/useEventosDaEmpresa";
import ModeloDialog from "./ModeloDialog";

const useStyles = makeStyles((theme) => {
	const c = theme.palette.unmess;
	return {
		faixa: {
			display: "flex",
			alignItems: "center",
			gap: 10,
			padding: "8px 16px",
			fontSize: "0.8125rem",
			borderTop: `1px solid ${c.linha}`,
			backgroundColor: c.superficie,
			color: c.textoApagado,
		},
		fechada: {
			backgroundColor: c.primariaSuave,
			color: c.primariaSuaveTexto,
		},
		texto: { flex: 1 },
	};
});

const restante = (fechaEm) => {
	const minutos = Math.max(0, Math.round((new Date(fechaEm).getTime() - Date.now()) / 60000));
	if (minutos < 60) return `${minutos} min`;
	return `${Math.floor(minutos / 60)} h ${minutos % 60} min`;
};

const JanelaDoCanal = ({ ticketId }) => {
	const classes = useStyles();
	const [janela, setJanela] = useState(null);
	const [modelosAbertos, setModelosAbertos] = useState(false);
	const [, setRelogio] = useState(0);

	const carregar = useCallback(async () => {
		if (!ticketId) return;
		try {
			const { data } = await api.get(`/tickets/${ticketId}/window`);
			setJanela(data);
		} catch {
			setJanela(null);
		}
	}, [ticketId]);

	useEffect(() => {
		setJanela(null);
		carregar();
	}, [carregar]);

	useEffect(() => {
		const temporizador = setInterval(() => setRelogio((valor) => valor + 1), 60000);
		return () => clearInterval(temporizador);
	}, []);

	useEventosDaEmpresa(["appMessage"], carregar, 800);

	if (!janela?.capabilities?.serviceWindow) return null;

	const aberta = janela.open && janela.expiresAt && new Date(janela.expiresAt).getTime() > Date.now();

	return (
		<>
			<div className={`${classes.faixa} ${aberta ? "" : classes.fechada}`} role="status">
				{aberta ? <ScheduleOutlinedIcon fontSize="small" /> : <LockClockOutlinedIcon fontSize="small" />}
				<span className={classes.texto}>
					{aberta
						? `API oficial: a janela de atendimento fecha em ${restante(janela.expiresAt)}.`
						: "API oficial: a janela de 24 horas está fechada. Para falar com o cliente, envie um modelo aprovado."}
				</span>
				{janela.capabilities.templates && (
					<Button size="small" variant={aberta ? "text" : "contained"} onClick={() => setModelosAbertos(true)}>
						Enviar modelo
					</Button>
				)}
			</div>
			<ModeloDialog
				aberto={modelosAbertos}
				ticketId={ticketId}
				conexaoId={janela.whatsappId}
				onFechar={() => setModelosAbertos(false)}
				onEnviado={carregar}
			/>
		</>
	);
};

export default JanelaDoCanal;
