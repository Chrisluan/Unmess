const MENSAGENS = {
	ERR_NO_PERMISSION: "Você não tem permissão para ver este indicador.",
	ERR_MODULE_DISABLED: "O módulo deste indicador está desligado.",
	ERR_METRIC_NOT_FOUND: "Esta métrica não existe mais.",
	ERR_METRIC_GROUP_INVALID: "Este agrupamento não vale para a métrica escolhida.",
};

export const mensagemDeErro = (codigo) => MENSAGENS[codigo] || "Não foi possível carregar os dados agora.";
