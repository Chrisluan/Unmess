import React from "react";

import Grafico from "../../nucleo/widgets/Grafico";

const NegociosPorEtapa = ({ settings }) => (
	<Grafico
		settings={{
			metric: settings.metric || "negocios.abertos-valor",
			groupBy: "etapa",
			chart: "horizontal",
			refreshOn: ["deal"],
		}}
	/>
);

export default NegociosPorEtapa;
