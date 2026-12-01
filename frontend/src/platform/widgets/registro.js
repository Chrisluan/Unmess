const widgets = new Map();

const TAMANHO_PADRAO = { w: 4, h: 3, minW: 2, minH: 2, maxW: 12, maxH: 16 };

export const defineWidget = (definicao) => {
	if (!definicao?.key || !definicao.component) {
		throw new Error("widget precisa de key e component");
	}
	return {
		module: "painel",
		description: "",
		slots: ["dashboard"],
		settings: [],
		defaults: {},
		refreshOn: [],
		permissions: [],
		...definicao,
		size: { ...TAMANHO_PADRAO, ...(definicao.size || {}) },
	};
};

export const registrarWidgets = (lista) => {
	lista.forEach((definicao) => widgets.set(definicao.key, definicao));
};

export const buscarWidget = (chave) => widgets.get(chave);

export const todosOsWidgets = () => Array.from(widgets.values());

export const podeUsar = (definicao, { ativo, canAny, isSuper }) => {
	if (!definicao) return false;
	if (!ativo(definicao.module)) return false;
	if (definicao.permissions.length > 0 && !isSuper && !canAny(definicao.permissions)) return false;
	return true;
};

export const widgetsDoSlot = (slot, acesso) =>
	todosOsWidgets()
		.filter((definicao) => definicao.slots.includes(slot) && podeUsar(definicao, acesso))
		.sort((a, b) => a.title.localeCompare(b.title, "pt-BR"));

export const novoIdDeItem = (chave) => `${chave.split(".").pop()}-${Date.now().toString(36)}`;
