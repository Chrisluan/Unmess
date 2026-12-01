import { lazy } from "react";

import { defineWidget } from "../../platform/widgets/registro";

const lateral = (nome) => lazy(() => import("./widgets/Lateral").then((modulo) => ({ default: modulo[nome] })));

export const widgets = [
	defineWidget({
		key: "atendimento.resumo",
		module: "atendimento",
		title: "Conversas agora",
		description: "Em atendimento, aguardando e encerradas.",
		size: { w: 12, h: 2, minW: 4, minH: 2, maxH: 3 },
		permissions: ["dashboard:view", "tickets:view"],
		component: lazy(() => import("./widgets/Resumo")),
	}),
	defineWidget({
		key: "atendimento.desempenho",
		module: "atendimento",
		title: "Desempenho do atendimento",
		description: "Tempo de resposta, volume por atendente e por fila.",
		size: { w: 12, h: 8, minW: 6, minH: 5 },
		permissions: ["dashboard:view"],
		component: lazy(() => import("./widgets/Desempenho").then((modulo) => ({ default: modulo.Desempenho }))),
	}),
	defineWidget({
		key: "atendimento.do-dia",
		module: "atendimento",
		title: "Atendimentos de hoje",
		description: "Conversas abertas hoje, hora a hora.",
		size: { w: 12, h: 4, minW: 4, minH: 3 },
		permissions: ["dashboard:view"],
		component: lazy(() => import("./widgets/Desempenho").then((modulo) => ({ default: modulo.AtendimentosDoDia }))),
	}),
	defineWidget({
		key: "atendimento.negocios",
		module: "crm",
		title: "Negócios do contato",
		description: "Negócios ligados à conversa, com orçamento e trilha comercial.",
		slots: ["ticket.lateral"],
		permissions: ["crm:view"],
		component: lateral("Negocios"),
	}),
	defineWidget({
		key: "atendimento.etiquetas",
		module: "atendimento",
		title: "Etiquetas",
		description: "Etiquetas da conversa.",
		slots: ["ticket.lateral"],
		component: lateral("Etiquetas"),
	}),
	defineWidget({
		key: "clientes.ficha",
		module: "clientes",
		title: "Ficha do cliente",
		description: "Dados cadastrais do cliente ligado ao contato.",
		slots: ["ticket.lateral"],
		permissions: ["clients:view"],
		component: lateral("FichaDoCliente"),
	}),
	defineWidget({
		key: "atendimento.campos-extras",
		module: "atendimento",
		title: "Informações extras",
		description: "Campos personalizados do contato.",
		slots: ["ticket.lateral"],
		component: lateral("CamposExtras"),
	}),
	defineWidget({
		key: "atendimento.protocolo",
		module: "atendimento",
		title: "Protocolo",
		description: "Número de protocolo da conversa.",
		slots: ["ticket.lateral"],
		component: lateral("Protocolo"),
	}),
];
