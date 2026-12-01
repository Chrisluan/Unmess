import React, { createContext, useCallback, useContext, useEffect, useMemo, useState } from "react";

import api from "../../services/api";
import { AuthContext } from "../../context/Auth/AuthContext";
import { useEventosDaEmpresa } from "../realtime/useEventosDaEmpresa";

const ModulosContext = createContext(null);

const ESTADO_INICIAL = {
	carregado: false,
	disponivel: false,
	modulos: [],
	ramo: { key: null, label: null, vocabulary: {} },
};

export const ModulosProvider = ({ children }) => {
	const { user } = useContext(AuthContext);
	const [estado, setEstado] = useState(ESTADO_INICIAL);

	const carregar = useCallback(async () => {
		if (!user?.companyId) {
			setEstado({ ...ESTADO_INICIAL, carregado: true });
			return;
		}
		try {
			const [{ data: modulos }, { data: ramo }] = await Promise.all([
				api.get("/modules"),
				api.get("/segments/current"),
			]);
			setEstado({ carregado: true, disponivel: true, modulos, ramo });
		} catch {
			setEstado({ ...ESTADO_INICIAL, carregado: true });
		}
	}, [user?.companyId]);

	useEffect(() => {
		carregar();
	}, [carregar]);

	useEventosDaEmpresa(["modules", "segment"], carregar);

	const valor = useMemo(() => {
		const ativos = new Set(estado.modulos.filter((modulo) => modulo.enabled).map((modulo) => modulo.key));
		const vocabulario = estado.ramo?.vocabulary || {};
		return {
			...estado,
			recarregar: carregar,
			ativo: (chave) => !chave || !estado.disponivel || ativos.has(chave),
			termo: (chave, padrao) => vocabulario[chave] || padrao,
		};
	}, [estado, carregar]);

	return <ModulosContext.Provider value={valor}>{children}</ModulosContext.Provider>;
};

const SEM_PROVEDOR = {
	...ESTADO_INICIAL,
	carregado: true,
	recarregar: () => undefined,
	ativo: () => true,
	termo: (_chave, padrao) => padrao,
};

export const useModulos = () => useContext(ModulosContext) || SEM_PROVEDOR;
