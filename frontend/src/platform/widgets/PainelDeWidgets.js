import React, { useMemo } from "react";
import { Responsive, WidthProvider } from "react-grid-layout";
import "react-grid-layout/css/styles.css";
import "react-resizable/css/styles.css";

import makeStyles from "@mui/styles/makeStyles";

import MolduraDoWidget, { Carregando } from "./MolduraDoWidget";
import ConfiguracaoDoWidget from "./ConfiguracaoDoWidget";
import GaleriaDeWidgets from "./GaleriaDeWidgets";
import { buscarWidget } from "./registro";

const Grade = WidthProvider(Responsive);

const COLUNAS = { lg: 12, md: 12, sm: 6, xs: 1, xxs: 1 };
const PONTOS = { lg: 1200, md: 900, sm: 600, xs: 400, xxs: 0 };

const useStyles = makeStyles((theme) => ({
	grade: {
		minWidth: 0,
		"& .react-grid-item.react-grid-placeholder": {
			backgroundColor: theme.palette.primary.main,
			borderRadius: 16,
		},
	},
	vazio: {
		padding: theme.spacing(6, 2),
		textAlign: "center",
		color: theme.palette.unmess.textoApagado,
		border: `1px dashed ${theme.palette.unmess.linha}`,
		borderRadius: 16,
	},
}));

const PainelDeWidgets = ({ slot = "dashboard", edicao, contexto }) => {
	const classes = useStyles();

	const grade = useMemo(
		() =>
			edicao.itens.map((item) => {
				const definicao = buscarWidget(item.widget);
				const tamanho = definicao?.size || {};
				return {
					i: item.i,
					x: item.x,
					y: item.y,
					w: item.w,
					h: item.h,
					minW: tamanho.minW,
					minH: tamanho.minH,
					maxW: tamanho.maxW,
					maxH: tamanho.maxH,
				};
			}),
		[edicao.itens]
	);

	if (edicao.carregando) return <Carregando />;

	const configurando = edicao.configurando;

	return (
		<>
			{edicao.itens.length === 0 ? (
				<div className={classes.vazio}>
					{edicao.editando ? "Adicione widgets para montar esta tela." : "Nenhum widget nesta tela."}
				</div>
			) : (
				<Grade
					className={classes.grade}
					layouts={{ lg: grade }}
					breakpoints={PONTOS}
					cols={COLUNAS}
					rowHeight={64}
					margin={[16, 16]}
					containerPadding={[0, 0]}
					isDraggable={edicao.editando}
					isResizable={edicao.editando}
					draggableHandle=".alca-do-widget"
					compactType="vertical"
					onLayoutChange={(atual, todos) => edicao.editando && edicao.aplicarGrade(todos.lg || atual)}
				>
					{edicao.itens.map((item) => (
						<div key={item.i}>
							<MolduraDoWidget
								definicao={buscarWidget(item.widget)}
								item={item}
								contexto={contexto}
								editando={edicao.editando}
								onConfigurar={() => edicao.abrirConfiguracao(item)}
								onRemover={() => edicao.remover(item.i)}
							/>
						</div>
					))}
				</Grade>
			)}
			<GaleriaDeWidgets aberta={edicao.galeriaAberta} slot={slot} onFechar={edicao.fecharGaleria} onEscolher={edicao.adicionar} />
			<ConfiguracaoDoWidget
				aberto={!!configurando}
				definicao={configurando ? buscarWidget(configurando.widget) : null}
				item={configurando}
				onFechar={edicao.fecharConfiguracao}
				onSalvar={(settings) => edicao.configurar(configurando.i, settings)}
			/>
		</>
	);
};

export default PainelDeWidgets;
