import React, { useEffect, useMemo, useState } from "react";
import { toast } from "react-toastify";

import Dialog from "@mui/material/Dialog";
import DialogTitle from "@mui/material/DialogTitle";
import DialogContent from "@mui/material/DialogContent";
import DialogActions from "@mui/material/DialogActions";
import Button from "@mui/material/Button";
import TextField from "@mui/material/TextField";
import MenuItem from "@mui/material/MenuItem";
import Stack from "@mui/material/Stack";
import Typography from "@mui/material/Typography";
import CircularProgress from "@mui/material/CircularProgress";

import api from "../../services/api";
import toastError from "../../errors/toastError";

const preencher = (corpo, variaveis) =>
	(corpo || "").replace(/\{\{(\d+)\}\}/g, (trecho, numero) => variaveis[Number(numero) - 1] || trecho);

const ModeloDialog = ({ aberto, ticketId, conexaoId, onFechar, onEnviado }) => {
	const [modelos, setModelos] = useState(null);
	const [escolhido, setEscolhido] = useState("");
	const [variaveis, setVariaveis] = useState([]);
	const [enviando, setEnviando] = useState(false);

	useEffect(() => {
		if (!aberto || !conexaoId) return;
		setModelos(null);
		setEscolhido("");
		api
			.get(`/whatsapp/${conexaoId}/templates`)
			.then(({ data }) => setModelos(data.filter((modelo) => modelo.status === "APPROVED")))
			.catch((err) => {
				setModelos([]);
				toastError(err);
			});
	}, [aberto, conexaoId]);

	const modelo = useMemo(() => (modelos || []).find((item) => `${item.name}|${item.language}` === escolhido), [modelos, escolhido]);

	useEffect(() => {
		setVariaveis(Array.from({ length: modelo?.variables || 0 }, () => ""));
	}, [modelo]);

	const enviar = async () => {
		setEnviando(true);
		try {
			await api.post(`/messages/${ticketId}/template`, { name: modelo.name, language: modelo.language, variables: variaveis });
			toast.success("Modelo enviado.");
			onEnviado?.();
			onFechar();
		} catch (err) {
			toastError(err);
		} finally {
			setEnviando(false);
		}
	};

	const completo = modelo && variaveis.every((valor) => valor.trim() !== "");

	return (
		<Dialog open={aberto} onClose={onFechar} fullWidth maxWidth="sm">
			<DialogTitle>Enviar modelo aprovado</DialogTitle>
			<DialogContent>
				{modelos === null ? (
					<Stack alignItems="center" sx={{ py: 3 }}>
						<CircularProgress size={24} />
					</Stack>
				) : modelos.length === 0 ? (
					<Typography variant="body2" color="text.secondary">
						Nenhum modelo aprovado nesta conta. Crie e aprove modelos no Gerenciador do WhatsApp da Meta.
					</Typography>
				) : (
					<Stack spacing={2} sx={{ pt: 1 }}>
						<TextField select size="small" label="Modelo" value={escolhido} onChange={(e) => setEscolhido(e.target.value)}>
							{modelos.map((item) => (
								<MenuItem key={`${item.name}|${item.language}`} value={`${item.name}|${item.language}`}>
									{item.name} ({item.language})
								</MenuItem>
							))}
						</TextField>
						{variaveis.map((valor, indice) => (
							<TextField
								key={indice}
								size="small"
								label={`Variável {{${indice + 1}}}`}
								value={valor}
								onChange={(e) =>
									setVariaveis((anteriores) => anteriores.map((item, posicao) => (posicao === indice ? e.target.value : item)))
								}
							/>
						))}
						{modelo?.body && (
							<Typography variant="body2" sx={{ whiteSpace: "pre-wrap", p: 1.5, borderRadius: 2, bgcolor: "action.hover" }}>
								{preencher(modelo.body, variaveis)}
							</Typography>
						)}
					</Stack>
				)}
			</DialogContent>
			<DialogActions>
				<Button onClick={onFechar}>Cancelar</Button>
				<Button variant="contained" onClick={enviar} disabled={!completo || enviando}>
					Enviar
				</Button>
			</DialogActions>
		</Dialog>
	);
};

export default ModeloDialog;
