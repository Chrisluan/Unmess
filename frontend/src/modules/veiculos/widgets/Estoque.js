import React from "react";

import makeStyles from "@mui/styles/makeStyles";

import { AvisoDoWidget, Carregando } from "../../../platform/widgets/MolduraDoWidget";
import { formatarValor, useMetrica } from "../../../platform/metricas/useMetrica";
import { mensagemDeErro } from "../../nucleo/widgets/mensagens";
import { SITUACOES } from "../formatos";

const useStyles = makeStyles((theme) => {
	const c = theme.palette.unmess;
	return {
		grade: { display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(130px, 1fr))", gap: 12 },
		bloco: { borderRadius: 12, padding: "10px 14px", backgroundColor: c.hover },
		destaque: { backgroundColor: c.primariaSuave, "& $rotulo, & $numero": { color: c.primariaSuaveTexto } },
		rotulo: { fontSize: "0.8125rem", fontWeight: 600, color: c.textoApagado },
		numero: { fontWeight: 700, fontSize: "1.5rem", lineHeight: 1.2, marginTop: 4, color: c.texto },
	};
});

const Estoque = () => {
	const classes = useStyles();
	const porSituacao = useMetrica({ metric: "veiculos.estoque", groupBy: "situacao", refreshOn: ["vehicle"] });
	const valor = useMetrica({ metric: "veiculos.valor-estoque", refreshOn: ["vehicle"] });

	if (porSituacao.carregando && !porSituacao.dados) return <Carregando />;
	if (porSituacao.erro && !porSituacao.dados) return <AvisoDoWidget>{mensagemDeErro(porSituacao.erro)}</AvisoDoWidget>;

	const contagem = Object.fromEntries((porSituacao.dados?.series || []).map((ponto) => [ponto.key, ponto.value]));

	return (
		<div className={classes.grade}>
			{SITUACOES.map((item) => (
				<div key={item.valor} className={classes.bloco}>
					<span className={classes.rotulo}>{item.rotulo}</span>
					<div className={classes.numero}>{formatarValor(contagem[item.valor] || 0)}</div>
				</div>
			))}
			<div className={`${classes.bloco} ${classes.destaque}`}>
				<span className={classes.rotulo}>Valor disponível</span>
				<div className={classes.numero}>{formatarValor(valor.dados?.value || 0, "currency")}</div>
			</div>
		</div>
	);
};

export default Estoque;
