import React, { useContext } from "react";

import makeStyles from "@mui/styles/makeStyles";

import useTickets from "../../../hooks/useTickets";
import { AuthContext } from "../../../context/Auth/AuthContext";
import { i18n } from "../../../translate/i18n";

const useStyles = makeStyles((theme) => {
	const c = theme.palette.unmess;
	return {
		grade: {
			display: "grid",
			gridTemplateColumns: "repeat(auto-fit, minmax(140px, 1fr))",
			gap: 12,
			height: "100%",
		},
		bloco: {
			borderRadius: 12,
			padding: "10px 14px",
			backgroundColor: c.hover,
		},
		destaque: {
			backgroundColor: c.primariaSuave,
			"& $rotulo, & $numero": { color: c.primariaSuaveTexto },
		},
		rotulo: { fontSize: "0.8125rem", fontWeight: 600, color: c.textoApagado },
		numero: { fontWeight: 700, fontSize: "1.75rem", letterSpacing: "-0.02em", lineHeight: 1.2, marginTop: 4, color: c.texto },
	};
});

const Contagem = ({ status, rotulo, destaque, filas }) => {
	const classes = useStyles();
	const { count } = useTickets({ status, showAll: "true", withUnreadMessages: "false", queueIds: filas });
	return (
		<div className={`${classes.bloco} ${destaque ? classes.destaque : ""}`}>
			<span className={classes.rotulo}>{rotulo}</span>
			<div className={classes.numero}>{count}</div>
		</div>
	);
};

const Resumo = () => {
	const classes = useStyles();
	const { user } = useContext(AuthContext);
	const filas = JSON.stringify((user?.queues || []).map((fila) => fila.id));

	return (
		<div className={classes.grade}>
			<Contagem status="open" rotulo={i18n.t("dashboard.messages.inAttendance.title")} destaque filas={filas} />
			<Contagem status="pending" rotulo={i18n.t("dashboard.messages.waiting.title")} filas={filas} />
			<Contagem status="closed" rotulo={i18n.t("dashboard.messages.closed.title")} filas={filas} />
		</div>
	);
};

export default Resumo;
