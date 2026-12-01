import React, { useEffect, useState } from "react";
import { toast } from "react-toastify";

import Dialog from "@mui/material/Dialog";
import DialogTitle from "@mui/material/DialogTitle";
import DialogContent from "@mui/material/DialogContent";
import DialogActions from "@mui/material/DialogActions";
import Button from "@mui/material/Button";
import TextField from "@mui/material/TextField";
import MenuItem from "@mui/material/MenuItem";
import Grid from "@mui/material/Grid";

import api from "../../services/api";
import toastError from "../../errors/toastError";
import { CAMBIOS, COMBUSTIVEIS, SITUACOES } from "./formatos";

const VAZIO = {
	brand: "",
	model: "",
	version: "",
	modelYear: "",
	manufactureYear: "",
	plate: "",
	color: "",
	mileage: "",
	fuel: "",
	transmission: "",
	price: "",
	status: "disponivel",
	notes: "",
	photoUrl: "",
};

const NUMERICOS = ["modelYear", "manufactureYear", "mileage", "price"];

const paraEnvio = (dados) =>
	Object.fromEntries(
		Object.entries(dados).map(([campo, valor]) => [
			campo,
			NUMERICOS.includes(campo) ? (valor === "" || valor === null ? null : Number(valor)) : valor ?? "",
		])
	);

const VeiculoModal = ({ aberto, veiculo, onFechar, onSalvo }) => {
	const [dados, setDados] = useState(VAZIO);
	const [salvando, setSalvando] = useState(false);

	useEffect(() => {
		if (!aberto) return;
		setDados(veiculo ? Object.fromEntries(Object.keys(VAZIO).map((campo) => [campo, veiculo[campo] ?? ""])) : VAZIO);
	}, [aberto, veiculo]);

	const campo = (nome) => ({
		value: dados[nome],
		onChange: (e) => setDados((anteriores) => ({ ...anteriores, [nome]: e.target.value })),
		size: "small",
		fullWidth: true,
	});

	const salvar = async (evento) => {
		evento.preventDefault();
		if (!dados.brand.trim() || !dados.model.trim()) {
			toast.error("Informe marca e modelo.");
			return;
		}
		setSalvando(true);
		try {
			const corpo = { ...paraEnvio(dados), price: dados.price === "" ? 0 : Number(dados.price) };
			const { data } = veiculo ? await api.put(`/vehicles/${veiculo.id}`, corpo) : await api.post("/vehicles", corpo);
			toast.success(veiculo ? "Veículo atualizado." : "Veículo cadastrado.");
			onSalvo?.(data);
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
				<DialogTitle>{veiculo ? "Editar veículo" : "Novo veículo"}</DialogTitle>
				<DialogContent>
					<Grid container spacing={2} sx={{ pt: 1 }}>
						<Grid item xs={12} sm={4}>
							<TextField label="Marca" required autoFocus {...campo("brand")} />
						</Grid>
						<Grid item xs={12} sm={4}>
							<TextField label="Modelo" required {...campo("model")} />
						</Grid>
						<Grid item xs={12} sm={4}>
							<TextField label="Versão" {...campo("version")} />
						</Grid>
						<Grid item xs={6} sm={3}>
							<TextField label="Ano fabricação" type="number" {...campo("manufactureYear")} />
						</Grid>
						<Grid item xs={6} sm={3}>
							<TextField label="Ano modelo" type="number" {...campo("modelYear")} />
						</Grid>
						<Grid item xs={6} sm={3}>
							<TextField label="Placa" {...campo("plate")} />
						</Grid>
						<Grid item xs={6} sm={3}>
							<TextField label="Cor" {...campo("color")} />
						</Grid>
						<Grid item xs={6} sm={4}>
							<TextField label="Quilometragem" type="number" {...campo("mileage")} />
						</Grid>
						<Grid item xs={6} sm={4}>
							<TextField label="Combustível" select {...campo("fuel")}>
								<MenuItem value="">Não informado</MenuItem>
								{COMBUSTIVEIS.map((opcao) => (
									<MenuItem key={opcao} value={opcao}>
										{opcao}
									</MenuItem>
								))}
							</TextField>
						</Grid>
						<Grid item xs={12} sm={4}>
							<TextField label="Câmbio" select {...campo("transmission")}>
								<MenuItem value="">Não informado</MenuItem>
								{CAMBIOS.map((opcao) => (
									<MenuItem key={opcao} value={opcao}>
										{opcao}
									</MenuItem>
								))}
							</TextField>
						</Grid>
						<Grid item xs={6} sm={6}>
							<TextField label="Preço (R$)" type="number" inputProps={{ min: 0, step: "0.01" }} {...campo("price")} />
						</Grid>
						<Grid item xs={6} sm={6}>
							<TextField label="Situação" select {...campo("status")}>
								{SITUACOES.map((opcao) => (
									<MenuItem key={opcao.valor} value={opcao.valor}>
										{opcao.rotulo}
									</MenuItem>
								))}
							</TextField>
						</Grid>
						<Grid item xs={12}>
							<TextField label="Link da foto" {...campo("photoUrl")} />
						</Grid>
						<Grid item xs={12}>
							<TextField label="Observações" multiline minRows={3} {...campo("notes")} />
						</Grid>
					</Grid>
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

export default VeiculoModal;
