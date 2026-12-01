import React, { useEffect, useState } from "react";
import { toast } from "react-toastify";

import Dialog from "@mui/material/Dialog";
import DialogTitle from "@mui/material/DialogTitle";
import DialogContent from "@mui/material/DialogContent";
import DialogActions from "@mui/material/DialogActions";
import Button from "@mui/material/Button";
import TextField from "@mui/material/TextField";
import Stack from "@mui/material/Stack";
import Typography from "@mui/material/Typography";

import api from "../../services/api";
import toastError from "../../errors/toastError";
import QueueSelect from "../../components/QueueSelect";

const VAZIO = {
	name: "",
	phoneNumberId: "",
	businessAccountId: "",
	accessToken: "",
	appSecret: "",
	verifyToken: "",
	greetingMessage: "",
	farewellMessage: "",
};

const ConexaoOficialModal = ({ aberto, conexao, onFechar }) => {
	const [dados, setDados] = useState(VAZIO);
	const [filas, setFilas] = useState([]);
	const [salvando, setSalvando] = useState(false);
	const editando = !!conexao;

	useEffect(() => {
		if (!aberto) return;
		setDados(
			conexao
				? { ...VAZIO, name: conexao.name, phoneNumberId: conexao.externalId || "", businessAccountId: conexao.businessAccountId || "" }
				: VAZIO
		);
		setFilas([]);
	}, [aberto, conexao]);

	const campo = (nome, extra = {}) => ({
		value: dados[nome],
		onChange: (e) => setDados((anteriores) => ({ ...anteriores, [nome]: e.target.value })),
		size: "small",
		fullWidth: true,
		...extra,
	});

	const salvar = async (evento) => {
		evento.preventDefault();
		setSalvando(true);
		try {
			if (editando) {
				await api.put(`/channels/cloud/${conexao.id}`, dados);
				toast.success("Credenciais atualizadas.");
			} else {
				await api.post("/channels/cloud", { ...dados, queueIds: filas });
				toast.success("Número da API oficial adicionado.");
			}
			onFechar();
		} catch (err) {
			toastError(err);
		} finally {
			setSalvando(false);
		}
	};

	return (
		<Dialog open={aberto} onClose={onFechar} fullWidth maxWidth="sm">
			<form onSubmit={salvar}>
				<DialogTitle>{editando ? "Credenciais da API oficial" : "Número pela API oficial do WhatsApp"}</DialogTitle>
				<DialogContent>
					<Stack spacing={2} sx={{ pt: 1 }}>
						<Typography variant="body2" color="text.secondary">
							Use os dados do app no Meta for Developers. No app, aponte o webhook para o endereço público do gateway, no caminho
							/webhooks/meta, com o mesmo token de verificação informado aqui.
						</Typography>
						{!editando && <TextField label="Nome da conexão" required autoFocus {...campo("name")} />}
						<TextField label="Phone number ID" required {...campo("phoneNumberId")} />
						<TextField label="WhatsApp Business Account ID" helperText="Necessário para listar os modelos aprovados" {...campo("businessAccountId")} />
						<TextField label="Token de acesso" required type="password" autoComplete="off" {...campo("accessToken")} />
						<TextField label="App secret" required type="password" autoComplete="off" {...campo("appSecret")} />
						<TextField label="Token de verificação do webhook" required autoComplete="off" {...campo("verifyToken")} />
						{!editando && (
							<>
								<QueueSelect selectedQueueIds={filas} onChange={setFilas} />
								<TextField label="Mensagem de saudação" multiline minRows={2} {...campo("greetingMessage")} />
								<TextField label="Mensagem de despedida" multiline minRows={2} {...campo("farewellMessage")} />
							</>
						)}
					</Stack>
				</DialogContent>
				<DialogActions>
					<Button onClick={onFechar}>Cancelar</Button>
					<Button type="submit" variant="contained" disabled={salvando}>
						Salvar
					</Button>
				</DialogActions>
			</form>
		</Dialog>
	);
};

export default ConexaoOficialModal;
