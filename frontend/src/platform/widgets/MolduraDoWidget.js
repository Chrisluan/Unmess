import React, { Suspense } from "react";

import makeStyles from "@mui/styles/makeStyles";
import IconButton from "@mui/material/IconButton";
import Tooltip from "@mui/material/Tooltip";
import CircularProgress from "@mui/material/CircularProgress";
import SettingsOutlinedIcon from "@mui/icons-material/SettingsOutlined";
import CloseIcon from "@mui/icons-material/Close";
import DragIndicatorIcon from "@mui/icons-material/DragIndicator";
import ReportProblemOutlinedIcon from "@mui/icons-material/ReportProblemOutlined";

const useStyles = makeStyles((theme) => {
	const c = theme.palette.unmess;
	return {
		moldura: {
			height: "100%",
			display: "flex",
			flexDirection: "column",
			border: `1px solid ${c.linha}`,
			borderRadius: 16,
			backgroundColor: c.superficie,
			overflow: "hidden",
		},
		editando: {
			outline: `2px dashed ${theme.palette.primary.main}`,
			outlineOffset: -2,
		},
		topo: {
			display: "flex",
			alignItems: "center",
			gap: 4,
			minHeight: 40,
			padding: "8px 8px 0 16px",
		},
		titulo: {
			flex: 1,
			fontSize: "0.8125rem",
			fontWeight: 600,
			color: c.textoApagado,
			whiteSpace: "nowrap",
			overflow: "hidden",
			textOverflow: "ellipsis",
		},
		alca: {
			cursor: "grab",
			color: c.textoApagado,
			display: "flex",
		},
		corpo: {
			flex: 1,
			minHeight: 0,
			overflow: "auto",
			padding: "8px 16px 16px",
		},
		centro: {
			height: "100%",
			display: "flex",
			alignItems: "center",
			justifyContent: "center",
			gap: 8,
			color: c.textoApagado,
			fontSize: "0.8125rem",
			textAlign: "center",
		},
	};
});

export class LimiteDeErro extends React.Component {
	constructor(props) {
		super(props);
		this.state = { erro: null };
	}

	static getDerivedStateFromError(erro) {
		return { erro };
	}

	componentDidUpdate(anteriores) {
		if (anteriores.chave !== this.props.chave && this.state.erro) {
			this.setState({ erro: null });
		}
	}

	render() {
		if (this.state.erro) return this.props.fallback;
		return this.props.children;
	}
}

export const AvisoDoWidget = ({ children, icone = true }) => {
	const classes = useStyles();
	return (
		<div className={classes.centro}>
			{icone && <ReportProblemOutlinedIcon fontSize="small" />}
			<span>{children}</span>
		</div>
	);
};

export const Carregando = () => {
	const classes = useStyles();
	return (
		<div className={classes.centro}>
			<CircularProgress size={20} />
		</div>
	);
};

const MolduraDoWidget = ({ definicao, item, editando, onConfigurar, onRemover, contexto, semMoldura = false }) => {
	const classes = useStyles();
	const configuracao = { ...(definicao?.defaults || {}), ...(item.settings || {}) };
	const titulo = configuracao.title || definicao?.title || "Widget";

	const conteudo = !definicao ? (
		<AvisoDoWidget>Este widget não está disponível. Remova ou ative o módulo dele.</AvisoDoWidget>
	) : (
		<LimiteDeErro chave={JSON.stringify(configuracao)} fallback={<AvisoDoWidget>Não foi possível mostrar este widget.</AvisoDoWidget>}>
			<Suspense fallback={<Carregando />}>
				<definicao.component settings={configuracao} context={contexto || {}} editing={editando} />
			</Suspense>
		</LimiteDeErro>
	);

	const acoes = editando && (
		<>
			{definicao?.settings?.length > 0 && (
				<Tooltip title="Configurar">
					<IconButton size="small" onClick={onConfigurar} aria-label={`Configurar ${titulo}`}>
						<SettingsOutlinedIcon fontSize="small" />
					</IconButton>
				</Tooltip>
			)}
			<Tooltip title="Remover">
				<IconButton size="small" onClick={onRemover} aria-label={`Remover ${titulo}`}>
					<CloseIcon fontSize="small" />
				</IconButton>
			</Tooltip>
		</>
	);

	if (semMoldura) {
		return (
			<div className={editando ? classes.editando : undefined}>
				{editando && (
					<div className={classes.topo}>
						<span className={classes.titulo}>{titulo}</span>
						{acoes}
					</div>
				)}
				{conteudo}
			</div>
		);
	}

	return (
		<section className={`${classes.moldura} ${editando ? classes.editando : ""}`} aria-label={titulo}>
			<div className={classes.topo}>
				{editando && (
					<span className={`${classes.alca} alca-do-widget`}>
						<DragIndicatorIcon fontSize="small" />
					</span>
				)}
				<span className={classes.titulo}>{titulo}</span>
				{acoes}
			</div>
			<div className={classes.corpo}>{conteudo}</div>
		</section>
	);
};

export default MolduraDoWidget;
