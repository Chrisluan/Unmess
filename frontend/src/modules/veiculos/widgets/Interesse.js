import React, { useCallback, useEffect, useState } from "react";
import { toast } from "react-toastify";

import makeStyles from "@mui/styles/makeStyles";
import Autocomplete from "@mui/material/Autocomplete";
import TextField from "@mui/material/TextField";
import IconButton from "@mui/material/IconButton";
import Tooltip from "@mui/material/Tooltip";
import Chip from "@mui/material/Chip";
import SendOutlinedIcon from "@mui/icons-material/SendOutlined";
import CloseIcon from "@mui/icons-material/Close";

import api from "../../../services/api";
import toastError from "../../../errors/toastError";
import usePermissions from "../../../hooks/usePermissions";
import { useSecaoStyles } from "../../../components/ContactDrawer";
import { useEventosDaEmpresa } from "../../../platform/realtime/useEventosDaEmpresa";
import { descreverVeiculo, formatarPreco, situacao } from "../formatos";

const useStyles = makeStyles((theme) => ({
	item: {
		display: "flex",
		alignItems: "center",
		gap: 6,
		padding: "6px 0",
		borderBottom: `1px solid ${theme.palette.unmess.linha}`,
		"&:last-child": { borderBottom: 0 },
	},
	texto: { flex: 1, minWidth: 0, display: "flex", flexDirection: "column" },
	nome: { fontSize: "0.875rem", fontWeight: 600, overflow: "hidden", textOverflow: "ellipsis", whiteSpace: "nowrap" },
	preco: { fontSize: "0.8125rem", color: theme.palette.unmess.textoApagado },
}));

const Interesse = ({ context }) => {
	const s = useSecaoStyles();
	const classes = useStyles();
	const { can } = usePermissions();
	const { contact, ticket } = context;
	const [interesses, setInteresses] = useState([]);
	const [opcoes, setOpcoes] = useState([]);
	const [busca, setBusca] = useState("");

	const carregar = useCallback(async () => {
		if (!contact?.id) return;
		try {
			const { data } = await api.get(`/vehicle-interests?contactId=${contact.id}`);
			setInteresses(data);
		} catch {
			setInteresses([]);
		}
	}, [contact?.id]);

	useEffect(() => {
		carregar();
	}, [carregar]);

	useEventosDaEmpresa(["vehicleInterest"], carregar);

	useEffect(() => {
		const temporizador = setTimeout(async () => {
			try {
				const params = new URLSearchParams({ status: "disponivel" });
				if (busca) params.set("searchParam", busca);
				const { data } = await api.get(`/vehicles?${params.toString()}`);
				setOpcoes(data.vehicles);
			} catch {
				setOpcoes([]);
			}
		}, 300);
		return () => clearTimeout(temporizador);
	}, [busca]);

	if (!contact?.id) return null;

	const registrar = async (veiculo) => {
		if (!veiculo) return;
		try {
			await api.post("/vehicle-interests", { vehicleId: veiculo.id, contactId: contact.id, ticketId: ticket?.id });
			setBusca("");
			carregar();
		} catch (err) {
			toastError(err);
		}
	};

	const remover = async (interesse) => {
		try {
			await api.delete(`/vehicle-interests/${interesse.id}`);
			carregar();
		} catch (err) {
			toastError(err);
		}
	};

	const enviar = async (veiculo) => {
		if (!ticket?.id) return;
		try {
			await api.post(`/messages/${ticket.id}`, { body: descreverVeiculo(veiculo) });
			toast.success("Veículo enviado na conversa.");
		} catch (err) {
			toastError(err);
		}
	};

	const podeRegistrar = can("vehicles:interest");
	const conversaAberta = ticket?.id && ticket.status !== "closed";

	return (
		<div className={s.secao}>
			<div className={s.secaoTopo}>
				<h3 className={s.secaoTitulo}>Veículos de interesse</h3>
			</div>
			{interesses.length === 0 && <span className={s.vazio}>Nenhum veículo ligado a este contato.</span>}
			<div>
				{interesses.map((interesse) => (
					<div key={interesse.id} className={classes.item}>
						<div className={classes.texto}>
							<span className={classes.nome}>{interesse.vehicle?.title}</span>
							<span className={classes.preco}>{formatarPreco(interesse.vehicle?.price)}</span>
						</div>
						<Chip size="small" color={situacao(interesse.vehicle?.status).cor} label={situacao(interesse.vehicle?.status).rotulo} />
						{conversaAberta && (
							<Tooltip title="Enviar ficha na conversa">
								<IconButton size="small" onClick={() => enviar(interesse.vehicle)} aria-label="Enviar ficha na conversa">
									<SendOutlinedIcon fontSize="small" />
								</IconButton>
							</Tooltip>
						)}
						{podeRegistrar && (
							<Tooltip title="Remover interesse">
								<IconButton size="small" onClick={() => remover(interesse)} aria-label="Remover interesse">
									<CloseIcon fontSize="small" />
								</IconButton>
							</Tooltip>
						)}
					</div>
				))}
			</div>
			{podeRegistrar && (
				<Autocomplete
					size="small"
					options={opcoes.filter((opcao) => !interesses.some((interesse) => interesse.vehicleId === opcao.id))}
					getOptionLabel={(opcao) => `${opcao.title} · ${formatarPreco(opcao.price)}`}
					onChange={(_evento, valor) => registrar(valor)}
					inputValue={busca}
					onInputChange={(_evento, valor) => setBusca(valor)}
					value={null}
					noOptionsText="Nenhum veículo disponível"
					renderInput={(params) => <TextField {...params} placeholder="Ligar veículo do estoque" />}
				/>
			)}
		</div>
	);
};

export default Interesse;
