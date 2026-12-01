import React, { useMemo } from "react";

import makeStyles from "@mui/styles/makeStyles";
import IconButton from "@mui/material/IconButton";
import Tooltip from "@mui/material/Tooltip";
import ArrowUpwardIcon from "@mui/icons-material/ArrowUpward";
import ArrowDownwardIcon from "@mui/icons-material/ArrowDownward";

import MolduraDoWidget, { Carregando } from "./MolduraDoWidget";
import ConfiguracaoDoWidget from "./ConfiguracaoDoWidget";
import GaleriaDeWidgets from "./GaleriaDeWidgets";
import BarraDePersonalizacao from "./BarraDePersonalizacao";
import { buscarWidget } from "./registro";
import { useEdicaoDeLayout } from "./useEdicaoDeLayout";

const useStyles = makeStyles((theme) => ({
	barra: {
		padding: "12px 20px",
		borderBottom: `1px solid ${theme.palette.unmess.linha}`,
		display: "flex",
		justifyContent: "flex-end",
	},
	ordem: {
		display: "flex",
		justifyContent: "flex-end",
		padding: "0 12px",
	},
}));

const PilhaDeWidgets = ({ slot, contexto }) => {
	const classes = useStyles();
	const edicao = useEdicaoDeLayout(slot, { colunas: 1 });
	const ordenados = useMemo(() => [...edicao.itens].sort((a, b) => a.y - b.y), [edicao.itens]);

	if (edicao.carregando) return <Carregando />;

	const configurando = edicao.configurando;

	return (
		<>
			{ordenados.map((item, posicao) => (
				<div key={item.i}>
					<MolduraDoWidget
						semMoldura
						definicao={buscarWidget(item.widget)}
						item={item}
						contexto={contexto}
						editando={edicao.editando}
						onConfigurar={() => edicao.abrirConfiguracao(item)}
						onRemover={() => edicao.remover(item.i)}
					/>
					{edicao.editando && (
						<div className={classes.ordem}>
							<Tooltip title="Subir">
								<span>
									<IconButton size="small" disabled={posicao === 0} onClick={() => edicao.mover(item.i, -1)} aria-label="Subir">
										<ArrowUpwardIcon fontSize="small" />
									</IconButton>
								</span>
							</Tooltip>
							<Tooltip title="Descer">
								<span>
									<IconButton
										size="small"
										disabled={posicao === ordenados.length - 1}
										onClick={() => edicao.mover(item.i, 1)}
										aria-label="Descer"
									>
										<ArrowDownwardIcon fontSize="small" />
									</IconButton>
								</span>
							</Tooltip>
						</div>
					)}
				</div>
			))}
			<div className={classes.barra}>
				<BarraDePersonalizacao edicao={edicao} compacta />
			</div>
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

export default PilhaDeWidgets;
