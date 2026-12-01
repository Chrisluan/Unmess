import { useCallback, useEffect, useState } from "react";

import api from "../../services/api";
import toastError from "../../errors/toastError";

export const LAYOUTS_DE_RESERVA = {
	dashboard: [
		{ i: "resumo", widget: "atendimento.resumo", x: 0, y: 0, w: 12, h: 2 },
		{ i: "desempenho", widget: "atendimento.desempenho", x: 0, y: 2, w: 12, h: 8 },
	],
	"ticket.lateral": [
		{ i: "negocios", widget: "atendimento.negocios", x: 0, y: 0, w: 1, h: 1 },
		{ i: "etiquetas", widget: "atendimento.etiquetas", x: 0, y: 1, w: 1, h: 1 },
		{ i: "cliente", widget: "clientes.ficha", x: 0, y: 2, w: 1, h: 1 },
		{ i: "campos", widget: "atendimento.campos-extras", x: 0, y: 3, w: 1, h: 1 },
		{ i: "protocolo", widget: "atendimento.protocolo", x: 0, y: 4, w: 1, h: 1 },
	],
};

const reserva = (slot) => ({
	slot,
	items: LAYOUTS_DE_RESERVA[slot] || [],
	source: "default",
	locked: false,
	editable: false,
	canManage: false,
	roleId: null,
	offline: true,
});

export const useLayout = (slot) => {
	const [layout, setLayout] = useState(null);
	const [salvando, setSalvando] = useState(false);

	const carregar = useCallback(async () => {
		try {
			const { data } = await api.get(`/layouts/${encodeURIComponent(slot)}`);
			setLayout({ ...data, offline: false });
		} catch {
			setLayout(reserva(slot));
		}
	}, [slot]);

	useEffect(() => {
		carregar();
	}, [carregar]);

	const salvar = useCallback(
		async (items, { scope = "user", roleId = null, locked = false } = {}) => {
			setSalvando(true);
			try {
				const { data } = await api.put(`/layouts/${encodeURIComponent(slot)}`, { items, scope, roleId, locked });
				setLayout({ ...data, offline: false });
				return true;
			} catch (err) {
				toastError(err);
				return false;
			} finally {
				setSalvando(false);
			}
		},
		[slot]
	);

	const restaurar = useCallback(
		async ({ scope = "user", roleId = null } = {}) => {
			setSalvando(true);
			try {
				const params = new URLSearchParams({ scope });
				if (roleId) params.set("roleId", roleId);
				const { data } = await api.delete(`/layouts/${encodeURIComponent(slot)}?${params.toString()}`);
				setLayout({ ...data, offline: false });
				return true;
			} catch (err) {
				toastError(err);
				return false;
			} finally {
				setSalvando(false);
			}
		},
		[slot]
	);

	return { layout, carregando: layout === null, salvando, salvar, restaurar, recarregar: carregar };
};
