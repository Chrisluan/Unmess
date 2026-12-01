import React from "react";

import Container from "@mui/material/Container";
import Typography from "@mui/material/Typography";
import makeStyles from "@mui/styles/makeStyles";

import PainelDeWidgets from "../../platform/widgets/PainelDeWidgets";
import BarraDePersonalizacao from "../../platform/widgets/BarraDePersonalizacao";
import { useEdicaoDeLayout } from "../../platform/widgets/useEdicaoDeLayout";
import { useModulos } from "../../platform/modulos/ModulosContext";

const useStyles = makeStyles((theme) => ({
	container: {
		padding: theme.spacing(3, 4, 4),
		[theme.breakpoints.down("sm")]: {
			padding: theme.spacing(2),
		},
	},
	cabecalho: {
		display: "flex",
		alignItems: "flex-end",
		justifyContent: "space-between",
		gap: theme.spacing(2),
		flexWrap: "wrap",
		marginBottom: theme.spacing(2),
	},
	rotulo: {
		fontSize: "0.8125rem",
		fontWeight: 600,
		color: theme.palette.unmess.textoApagado,
	},
}));

const Dashboard = () => {
	const classes = useStyles();
	const edicao = useEdicaoDeLayout("dashboard");
	const { ramo } = useModulos();

	return (
		<Container maxWidth={false} className={classes.container}>
			<div className={classes.cabecalho}>
				<div>
					<span className={classes.rotulo}>{ramo?.label ? `Painel · ${ramo.label}` : "Painel"}</span>
					<Typography component="h1" sx={{ fontWeight: 700, fontSize: "1.375rem", letterSpacing: "-0.015em" }}>
						Como está o dia
					</Typography>
				</div>
				<BarraDePersonalizacao edicao={edicao} />
			</div>
			<PainelDeWidgets slot="dashboard" edicao={edicao} />
		</Container>
	);
};

export default Dashboard;
