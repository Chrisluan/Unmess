import { lazy } from "react";

import { defineWidget } from "../../platform/widgets/registro";
import { SITUACOES } from "./formatos";

export const widgets = [
	defineWidget({
		key: "veiculos.estoque",
		module: "veiculos",
		title: "Estoque de veículos",
		description: "Disponíveis, reservados, vendidos e o valor do estoque.",
		size: { w: 12, h: 2, minW: 4, minH: 2, maxH: 3 },
		permissions: ["vehicles:view"],
		component: lazy(() => import("./widgets/Estoque")),
	}),
	defineWidget({
		key: "veiculos.recentes",
		module: "veiculos",
		title: "Últimos veículos",
		description: "Os veículos cadastrados mais recentemente.",
		size: { w: 5, h: 5, minW: 3, minH: 3 },
		permissions: ["vehicles:view"],
		settings: [
			{
				name: "status",
				label: "Situação",
				type: "select",
				options: [{ value: "", label: "Todas" }, ...SITUACOES.map((item) => ({ value: item.valor, label: item.rotulo }))],
			},
			{ name: "limit", label: "Quantos mostrar", type: "number", min: 1, max: 20 },
		],
		defaults: { status: "", limit: 8 },
		component: lazy(() => import("./widgets/Recentes")),
	}),
	defineWidget({
		key: "veiculos.interesse",
		module: "veiculos",
		title: "Veículos de interesse",
		description: "Liga veículos do estoque ao contato e envia a ficha na conversa.",
		slots: ["ticket.lateral"],
		permissions: ["vehicles:view"],
		component: lazy(() => import("./widgets/Interesse")),
	}),
];
