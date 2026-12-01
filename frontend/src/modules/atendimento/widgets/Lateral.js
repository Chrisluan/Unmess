import React from "react";

import { useSecaoStyles } from "../../../components/ContactDrawer";
import MarkdownWrapper from "../../../components/MarkdownWrapper";
import TicketDeals from "../../../components/TicketDeals";
import TicketTagsSelect from "../../../components/TicketTagsSelect";
import CustomerPanel from "../../../components/ContactDrawer/CustomerPanel";
import { i18n } from "../../../translate/i18n";
import ProtocoloDoTicket from "./ProtocoloDoTicket";

export const Negocios = () => <TicketDeals />;

export const Etiquetas = ({ context }) => {
	const s = useSecaoStyles();
	const { ticket } = context;
	if (!ticket?.id) return null;
	return (
		<div className={s.secao}>
			<div className={s.secaoTopo}>
				<h3 className={s.secaoTitulo}>Etiquetas</h3>
			</div>
			<TicketTagsSelect ticket={ticket} disabled={ticket.status === "closed"} />
		</div>
	);
};

export const FichaDoCliente = ({ context }) => (context.contact?.id ? <CustomerPanel contact={context.contact} /> : null);

export const CamposExtras = ({ context }) => {
	const s = useSecaoStyles();
	const campos = context.contact?.extraInfo || [];
	if (campos.length === 0) return null;
	return (
		<div className={s.secao}>
			<div className={s.secaoTopo}>
				<h3 className={s.secaoTitulo}>{i18n.t("contactDrawer.extraInfo")}</h3>
			</div>
			<dl className={s.linhas}>
				{campos.map((info) => (
					<React.Fragment key={info.id}>
						<dt>{info.name}</dt>
						<dd>
							<MarkdownWrapper>{info.value}</MarkdownWrapper>
						</dd>
					</React.Fragment>
				))}
			</dl>
		</div>
	);
};

export const Protocolo = ({ context }) => <ProtocoloDoTicket ticket={context.ticket} />;
