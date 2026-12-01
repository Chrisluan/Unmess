import React from "react";

import makeStyles from "@mui/styles/makeStyles";

import { AvisoDoWidget, Carregando } from "../../../platform/widgets/MolduraDoWidget";
import { PERIODOS, formatarValor, useMetrica } from "../../../platform/metricas/useMetrica";
import { mensagemDeErro } from "./mensagens";

const useStyles = makeStyles((theme) => ({
	numero: {
		fontWeight: 700,
		fontSize: "2rem",
		letterSpacing: "-0.02em",
		lineHeight: 1.15,
		color: theme.palette.unmess.texto,
	},
	legenda: {
		fontSize: "0.8125rem",
		color: theme.palette.unmess.textoApagado,
	},
}));

const Indicador = ({ settings }) => {
	const classes = useStyles();
	const { dados, erro, carregando } = useMetrica({
		metric: settings.metric,
		period: settings.period,
		refreshOn: settings.refreshOn || ["ticket", "appMessage", "vehicle"],
	});

	if (!settings.metric) return <AvisoDoWidget icone={false}>Escolha uma métrica na configuração.</AvisoDoWidget>;
	if (carregando && !dados) return <Carregando />;
	if (erro && !dados) return <AvisoDoWidget>{mensagemDeErro(erro)}</AvisoDoWidget>;

	const periodo = PERIODOS.find((item) => item.valor === dados.period);

	return (
		<div>
			<div className={classes.numero}>{formatarValor(dados.value, settings.format || dados.format)}</div>
			<div className={classes.legenda}>{dados.period === "all" ? dados.label : periodo?.rotulo || dados.label}</div>
		</div>
	);
};

export default Indicador;
