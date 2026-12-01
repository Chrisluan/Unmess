import { useCallback, useContext, useMemo, useState } from "react";

import { AuthContext } from "../../context/Auth/AuthContext";
import usePermissions from "../../hooks/usePermissions";
import { useModulos } from "../modulos/ModulosContext";
import { useLayout } from "../layout/useLayout";
import { buscarWidget, novoIdDeItem, podeUsar } from "./registro";

const proximaLinha = (itens) => itens.reduce((maior, item) => Math.max(maior, (item.y || 0) + (item.h || 1)), 0);

export const useEdicaoDeLayout = (slot, { colunas = 12 } = {}) => {
	const { layout, carregando, salvando, salvar, restaurar } = useLayout(slot);
	const { user } = useContext(AuthContext);
	const { canAny, isSuper } = usePermissions();
	const { ativo } = useModulos();
	const [rascunho, setRascunho] = useState(null);
	const [galeriaAberta, setGaleriaAberta] = useState(false);
	const [configurando, setConfigurando] = useState(null);

	const acesso = useMemo(() => ({ ativo, canAny, isSuper: isSuper || user?.profile === "super" }), [ativo, canAny, isSuper, user?.profile]);
	const editando = rascunho !== null;
	const salvos = useMemo(() => layout?.items || [], [layout]);

	const itens = useMemo(() => {
		const base = editando ? rascunho : salvos;
		return base.filter((item) => editando || podeUsar(buscarWidget(item.widget), acesso));
	}, [editando, rascunho, salvos, acesso]);

	const comecar = useCallback(() => setRascunho(salvos.map((item) => ({ ...item }))), [salvos]);
	const cancelar = useCallback(() => {
		setRascunho(null);
		setGaleriaAberta(false);
	}, []);

	const adicionar = useCallback(
		(definicao) => {
			setRascunho((atual) => {
				const lista = atual || [];
				const largura = Math.min(definicao.size.w, colunas);
				return [
					...lista,
					{
						i: novoIdDeItem(definicao.key),
						widget: definicao.key,
						x: 0,
						y: proximaLinha(lista),
						w: largura,
						h: definicao.size.h,
						settings: {},
					},
				];
			});
			setGaleriaAberta(false);
		},
		[colunas]
	);

	const remover = useCallback((id) => setRascunho((atual) => (atual || []).filter((item) => item.i !== id)), []);

	const mover = useCallback((id, direcao) => {
		setRascunho((atual) => {
			const lista = [...(atual || [])].sort((a, b) => a.y - b.y);
			const indice = lista.findIndex((item) => item.i === id);
			const destino = indice + direcao;
			if (indice < 0 || destino < 0 || destino >= lista.length) return atual;
			[lista[indice], lista[destino]] = [lista[destino], lista[indice]];
			return lista.map((item, posicao) => ({ ...item, y: posicao }));
		});
	}, []);

	const aplicarGrade = useCallback((grade) => {
		setRascunho((atual) => {
			if (!atual) return atual;
			const porId = Object.fromEntries(grade.map((celula) => [celula.i, celula]));
			return atual.map((item) =>
				porId[item.i] ? { ...item, x: porId[item.i].x, y: porId[item.i].y, w: porId[item.i].w, h: porId[item.i].h } : item
			);
		});
	}, []);

	const configurar = useCallback((id, settings) => {
		setRascunho((atual) => (atual || []).map((item) => (item.i === id ? { ...item, settings } : item)));
		setConfigurando(null);
	}, []);

	const concluir = useCallback(
		async (opcoes) => {
			const ok = await salvar(rascunho || [], opcoes);
			if (ok) setRascunho(null);
		},
		[rascunho, salvar]
	);

	const voltarAoPadrao = useCallback(async () => {
		const ok = await restaurar({ scope: "user" });
		if (ok) setRascunho(null);
	}, [restaurar]);

	return {
		layout,
		carregando,
		salvando,
		itens,
		editando,
		galeriaAberta,
		configurando,
		podeEditar: !!layout && !layout.offline && (layout.editable || layout.canManage),
		podeGerenciar: !!layout?.canManage,
		abrirGaleria: () => setGaleriaAberta(true),
		fecharGaleria: () => setGaleriaAberta(false),
		abrirConfiguracao: (item) => setConfigurando(item),
		fecharConfiguracao: () => setConfigurando(null),
		comecar,
		cancelar,
		adicionar,
		remover,
		mover,
		aplicarGrade,
		configurar,
		concluir,
		voltarAoPadrao,
	};
};
