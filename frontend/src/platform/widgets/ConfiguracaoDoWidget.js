import React, { useEffect, useMemo, useState } from "react";

import Dialog from "@mui/material/Dialog";
import DialogTitle from "@mui/material/DialogTitle";
import DialogContent from "@mui/material/DialogContent";
import DialogActions from "@mui/material/DialogActions";
import Button from "@mui/material/Button";
import TextField from "@mui/material/TextField";
import MenuItem from "@mui/material/MenuItem";
import FormControlLabel from "@mui/material/FormControlLabel";
import Switch from "@mui/material/Switch";
import Stack from "@mui/material/Stack";

import { AGRUPAMENTOS, PERIODOS, useCatalogoDeMetricas } from "../metricas/useMetrica";

const CampoDeConfiguracao = ({ campo, valor, valores, metricas, onChange }) => {
	const metricaEscolhida = metricas.find((metrica) => metrica.key === valores.metric);

	switch (campo.type) {
		case "metric":
			return (
				<TextField select fullWidth size="small" label={campo.label} value={valor || ""} onChange={(e) => onChange(e.target.value)}>
					{metricas.map((metrica) => (
						<MenuItem key={metrica.key} value={metrica.key}>
							{metrica.label}
						</MenuItem>
					))}
				</TextField>
			);
		case "period":
			if (metricaEscolhida && !metricaEscolhida.usesPeriod) return null;
			return (
				<TextField select fullWidth size="small" label={campo.label} value={valor || "7d"} onChange={(e) => onChange(e.target.value)}>
					{PERIODOS.map((periodo) => (
						<MenuItem key={periodo.valor} value={periodo.valor}>
							{periodo.rotulo}
						</MenuItem>
					))}
				</TextField>
			);
		case "groupBy": {
			const opcoes = metricaEscolhida?.groupBy || [];
			return (
				<TextField select fullWidth size="small" label={campo.label} value={opcoes.includes(valor) ? valor : ""} onChange={(e) => onChange(e.target.value)}>
					{!campo.required && <MenuItem value="">Sem agrupamento</MenuItem>}
					{opcoes.map((opcao) => (
						<MenuItem key={opcao} value={opcao}>
							{AGRUPAMENTOS[opcao] || opcao}
						</MenuItem>
					))}
				</TextField>
			);
		}
		case "select":
			return (
				<TextField select fullWidth size="small" label={campo.label} value={valor ?? ""} onChange={(e) => onChange(e.target.value)}>
					{campo.options.map((opcao) => (
						<MenuItem key={opcao.value} value={opcao.value}>
							{opcao.label}
						</MenuItem>
					))}
				</TextField>
			);
		case "boolean":
			return <FormControlLabel control={<Switch checked={!!valor} onChange={(e) => onChange(e.target.checked)} />} label={campo.label} />;
		case "number":
			return (
				<TextField
					fullWidth
					size="small"
					type="number"
					label={campo.label}
					value={valor ?? ""}
					inputProps={{ min: campo.min, max: campo.max }}
					onChange={(e) => onChange(e.target.value === "" ? undefined : Number(e.target.value))}
				/>
			);
		case "textarea":
			return <TextField fullWidth multiline minRows={4} size="small" label={campo.label} value={valor || ""} onChange={(e) => onChange(e.target.value)} />;
		default:
			return <TextField fullWidth size="small" label={campo.label} value={valor || ""} onChange={(e) => onChange(e.target.value)} />;
	}
};

const ConfiguracaoDoWidget = ({ aberto, definicao, item, onFechar, onSalvar }) => {
	const metricas = useCatalogoDeMetricas();
	const iniciais = useMemo(() => ({ ...(definicao?.defaults || {}), ...(item?.settings || {}) }), [definicao, item]);
	const [valores, setValores] = useState(iniciais);

	useEffect(() => {
		if (aberto) setValores(iniciais);
	}, [aberto, iniciais]);

	if (!definicao) return null;

	const campos = [{ name: "title", label: "Título", type: "text" }, ...definicao.settings];

	return (
		<Dialog open={aberto} onClose={onFechar} fullWidth maxWidth="xs">
			<DialogTitle>{definicao.title}</DialogTitle>
			<DialogContent>
				<Stack spacing={2} sx={{ pt: 1 }}>
					{campos.map((campo) => (
						<CampoDeConfiguracao
							key={campo.name}
							campo={campo}
							valor={valores[campo.name]}
							valores={valores}
							metricas={metricas}
							onChange={(valor) =>
								setValores((anteriores) => ({
									...anteriores,
									[campo.name]: valor,
									...(campo.type === "metric" ? { groupBy: anteriores.groupBy } : {}),
								}))
							}
						/>
					))}
				</Stack>
			</DialogContent>
			<DialogActions>
				<Button onClick={onFechar}>Cancelar</Button>
				<Button variant="contained" onClick={() => onSalvar(valores)}>
					Aplicar
				</Button>
			</DialogActions>
		</Dialog>
	);
};

export default ConfiguracaoDoWidget;
