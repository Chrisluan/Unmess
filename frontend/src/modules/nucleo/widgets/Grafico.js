import React from "react";

import { useTheme } from "@mui/material/styles";
import { Bar, BarChart, CartesianGrid, Line, LineChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";

import { AvisoDoWidget, Carregando } from "../../../platform/widgets/MolduraDoWidget";
import { formatarValor, useMetrica } from "../../../platform/metricas/useMetrica";
import { mensagemDeErro } from "./mensagens";

const Grafico = ({ settings }) => {
	const theme = useTheme();
	const { dados, erro, carregando } = useMetrica({
		metric: settings.metric,
		period: settings.period,
		groupBy: settings.groupBy,
		refreshOn: settings.refreshOn || ["ticket", "appMessage", "vehicle"],
	});

	if (!settings.metric || !settings.groupBy) {
		return <AvisoDoWidget icone={false}>Escolha a métrica e o agrupamento na configuração.</AvisoDoWidget>;
	}
	if (carregando && !dados) return <Carregando />;
	if (erro && !dados) return <AvisoDoWidget>{mensagemDeErro(erro)}</AvisoDoWidget>;
	if (!dados.series?.length) return <AvisoDoWidget icone={false}>Sem dados no período.</AvisoDoWidget>;

	const formato = settings.format || dados.format;
	const cor = theme.palette.primary.main;
	const eixo = { fontSize: 12, fill: theme.palette.unmess.textoApagado };
	const horizontal = settings.chart === "horizontal";
	const serie = dados.series.map((ponto) => ({ rotulo: ponto.label, valor: ponto.value }));
	const dica = (
		<Tooltip
			formatter={(valor) => [formatarValor(valor, formato), dados.label]}
			contentStyle={{ borderRadius: 10, border: `1px solid ${theme.palette.unmess.linha}` }}
		/>
	);

	return (
		<ResponsiveContainer width="100%" height="100%" minHeight={120}>
			{settings.chart === "line" ? (
				<LineChart data={serie} margin={{ top: 8, right: 8, left: 0, bottom: 0 }}>
					<CartesianGrid strokeDasharray="3 3" stroke={theme.palette.unmess.linha} vertical={false} />
					<XAxis dataKey="rotulo" tick={eixo} />
					<YAxis tick={eixo} width={48} tickFormatter={(valor) => formatarValor(valor, formato)} />
					{dica}
					<Line type="monotone" dataKey="valor" stroke={cor} strokeWidth={2} dot={false} />
				</LineChart>
			) : horizontal ? (
				<BarChart data={serie} layout="vertical" margin={{ top: 8, right: 16, left: 8, bottom: 0 }}>
					<CartesianGrid strokeDasharray="3 3" stroke={theme.palette.unmess.linha} horizontal={false} />
					<XAxis type="number" tick={eixo} tickFormatter={(valor) => formatarValor(valor, formato)} />
					<YAxis type="category" dataKey="rotulo" tick={eixo} width={110} />
					{dica}
					<Bar dataKey="valor" fill={cor} radius={[0, 6, 6, 0]} />
				</BarChart>
			) : (
				<BarChart data={serie} margin={{ top: 8, right: 8, left: 0, bottom: 0 }}>
					<CartesianGrid strokeDasharray="3 3" stroke={theme.palette.unmess.linha} vertical={false} />
					<XAxis dataKey="rotulo" tick={eixo} />
					<YAxis tick={eixo} width={48} tickFormatter={(valor) => formatarValor(valor, formato)} />
					{dica}
					<Bar dataKey="valor" fill={cor} radius={[6, 6, 0, 0]} />
				</BarChart>
			)}
		</ResponsiveContainer>
	);
};

export default Grafico;
