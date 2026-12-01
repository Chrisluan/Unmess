import { lazy } from "react";

import { defineWidget } from "../../platform/widgets/registro";

const camposDeMetrica = [
	{ name: "metric", label: "Métrica", type: "metric" },
	{ name: "period", label: "Período", type: "period" },
];

export const widgets = [
	defineWidget({
		key: "nucleo.indicador",
		module: "painel",
		title: "Indicador",
		description: "Um número em destaque: escolha a métrica e o período.",
		slots: ["dashboard"],
		size: { w: 3, h: 2, minW: 2, minH: 2, maxH: 4 },
		settings: camposDeMetrica,
		defaults: { metric: "tickets.novos", period: "7d" },
		component: lazy(() => import("./widgets/Indicador")),
	}),
	defineWidget({
		key: "nucleo.grafico",
		module: "painel",
		title: "Gráfico",
		description: "Barras ou linha de qualquer métrica, agrupada por dia, fila, pessoa ou etapa.",
		slots: ["dashboard"],
		size: { w: 6, h: 4, minW: 3, minH: 3 },
		settings: [
			...camposDeMetrica,
			{ name: "groupBy", label: "Agrupar", type: "groupBy", required: true },
			{
				name: "chart",
				label: "Tipo",
				type: "select",
				options: [
					{ value: "bar", label: "Barras" },
					{ value: "horizontal", label: "Barras deitadas" },
					{ value: "line", label: "Linha" },
				],
			},
		],
		defaults: { metric: "tickets.novos", period: "7d", groupBy: "dia", chart: "bar" },
		component: lazy(() => import("./widgets/Grafico")),
	}),
	defineWidget({
		key: "nucleo.nota",
		module: "painel",
		title: "Recado",
		description: "Um texto fixo para avisos da equipe, metas ou lembretes.",
		slots: ["dashboard"],
		size: { w: 4, h: 3, minW: 2, minH: 2 },
		settings: [{ name: "text", label: "Texto", type: "textarea" }],
		component: lazy(() => import("./widgets/Nota")),
	}),
];
