import { useCallback, useEffect, useState } from "react";

import api from "../../services/api";
import { useEventosDaEmpresa } from "../realtime/useEventosDaEmpresa";

const INTERVALO_MS = 60000;

export const useMetrica = ({ metric, period, groupBy, refreshOn = [] }) => {
	const [estado, setEstado] = useState({ dados: null, erro: null, carregando: true });

	const consultar = useCallback(async () => {
		if (!metric) {
			setEstado({ dados: null, erro: null, carregando: false });
			return;
		}
		try {
			const { data } = await api.post("/metrics/query", { metric, period, groupBy: groupBy || null });
			setEstado({ dados: data, erro: null, carregando: false });
		} catch (err) {
			const codigo = err?.response?.data?.error || err?.message || "erro";
			setEstado((anterior) => ({ dados: anterior.dados, erro: codigo, carregando: false }));
		}
	}, [metric, period, groupBy]);

	useEffect(() => {
		setEstado((anterior) => ({ ...anterior, carregando: true }));
		consultar();
		const temporizador = setInterval(consultar, INTERVALO_MS);
		return () => clearInterval(temporizador);
	}, [consultar]);

	useEventosDaEmpresa(refreshOn, consultar, 1500);

	return { ...estado, recarregar: consultar };
};

let catalogo = null;

export const useCatalogoDeMetricas = () => {
	const [metricas, setMetricas] = useState(catalogo || []);

	useEffect(() => {
		if (catalogo) return;
		api
			.get("/metrics")
			.then(({ data }) => {
				catalogo = data;
				setMetricas(data);
			})
			.catch(() => setMetricas([]));
	}, []);

	return metricas;
};

const moeda = new Intl.NumberFormat("pt-BR", { style: "currency", currency: "BRL", maximumFractionDigits: 0 });
const numero = new Intl.NumberFormat("pt-BR", { maximumFractionDigits: 1 });

export const formatarValor = (valor, formato) => {
	const n = Number(valor || 0);
	if (formato === "currency") return moeda.format(n);
	if (formato === "minutes") {
		if (n < 60) return `${numero.format(n)} min`;
		return `${numero.format(n / 60)} h`;
	}
	return numero.format(n);
};

export const PERIODOS = [
	{ valor: "today", rotulo: "Hoje" },
	{ valor: "7d", rotulo: "Últimos 7 dias" },
	{ valor: "30d", rotulo: "Últimos 30 dias" },
	{ valor: "90d", rotulo: "Últimos 90 dias" },
	{ valor: "month", rotulo: "Este mês" },
	{ valor: "year", rotulo: "Este ano" },
	{ valor: "all", rotulo: "Desde sempre" },
];

export const AGRUPAMENTOS = {
	dia: "Por dia",
	fila: "Por fila",
	usuario: "Por pessoa",
	situacao: "Por situação",
	etapa: "Por etapa",
	quadro: "Por quadro",
	veiculo: "Por veículo",
};
