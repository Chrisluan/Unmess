import React from "react";
import { toast } from "react-toastify";

import Button from "@mui/material/Button";
import Tooltip from "@mui/material/Tooltip";
import ContentCopyIcon from "@mui/icons-material/ContentCopy";

import { useSecaoStyles } from "../../../components/ContactDrawer";
import { i18n } from "../../../translate/i18n";

const ProtocoloDoTicket = ({ ticket }) => {
	const s = useSecaoStyles();
	if (!ticket?.protocol) return null;

	const copiar = async () => {
		try {
			await navigator.clipboard.writeText(ticket.protocol);
			toast.success(i18n.t("ticketInfo.protocolCopied"));
		} catch {
			toast.info(ticket.protocol);
		}
	};

	return (
		<div className={s.secao} style={{ borderBottom: 0 }}>
			<div className={s.secaoTopo}>
				<h3 className={s.secaoTitulo}>Protocolo</h3>
				<Tooltip title={i18n.t("ticketInfo.protocolTooltip")}>
					<Button size="small" startIcon={<ContentCopyIcon />} onClick={copiar}>
						Copiar
					</Button>
				</Tooltip>
			</div>
			<span style={{ fontFamily: "ui-monospace, monospace", fontSize: "0.8125rem" }}>{ticket.protocol}</span>
		</div>
	);
};

export default ProtocoloDoTicket;
