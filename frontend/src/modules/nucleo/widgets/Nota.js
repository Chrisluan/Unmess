import React from "react";

import Typography from "@mui/material/Typography";

import { AvisoDoWidget } from "../../../platform/widgets/MolduraDoWidget";

const Nota = ({ settings }) => {
	if (!settings.text) return <AvisoDoWidget icone={false}>Escreva o recado na configuração.</AvisoDoWidget>;
	return (
		<Typography component="div" sx={{ whiteSpace: "pre-wrap", fontSize: "0.9375rem", lineHeight: 1.5 }}>
			{settings.text}
		</Typography>
	);
};

export default Nota;
