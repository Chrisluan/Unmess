import { lazy } from "react";

import { defineWidget } from "../../platform/widgets/registro";

export const widgets = [
	defineWidget({
		key: "crm.negocios-por-etapa",
		module: "crm",
		title: "Funil por etapa",
		description: "Quanto há em negociação em cada etapa do funil.",
		size: { w: 8, h: 5, minW: 4, minH: 3 },
		permissions: ["crm:viewAll"],
		settings: [
			{
				name: "metric",
				label: "Mostrar",
				type: "select",
				options: [
					{ value: "negocios.abertos-valor", label: "Valor em negociação" },
					{ value: "negocios.abertos", label: "Quantidade de negócios" },
				],
			},
		],
		defaults: { metric: "negocios.abertos-valor" },
		component: lazy(() => import("./widgets/NegociosPorEtapa")),
	}),
];
