import AppError from "../errors/AppError";
import CheckContactOpenTickets from "./CheckContactOpenTickets";
import Ticket from "../models/Ticket";
import { logger } from "../utils/logger";
import GetDefaultWhatsApp from "./GetDefaultWhatsApp";
import ResolverNumeroDoSetor from "./setores/ResolverNumeroDoSetor";

const resolverNumero = async (ticket: Ticket): Promise<number> => {
  try {
    const { whatsappId } = await ResolverNumeroDoSetor({
      companyId: ticket.companyId,
      queueId: ticket.queueId,
      modo: "criacao",
      userId: ticket.userId
    });
    return whatsappId;
  } catch (err) {
    if (
      !(err instanceof AppError) ||
      err.message !== "ERR_QUEUE_NO_CONNECTED_WAPP"
    ) {
      throw err;
    }
    const contingencia = await GetDefaultWhatsApp(
      ticket.companyId,
      ticket.userId || undefined
    );
    return contingencia.id;
  }
};

const ensureTicketWhatsapp = async (ticket: Ticket): Promise<number> => {
  if (ticket.whatsappId) return ticket.whatsappId;

  const whatsappId = await resolverNumero(ticket);

  await CheckContactOpenTickets(ticket.contactId, whatsappId, ticket.id);

  await ticket.update({ whatsappId });

  logger.warn(
    { ticketId: ticket.id, whatsappId },
    "Ticket sem conexão religado a uma conexão da empresa"
  );

  return whatsappId;
};

export default ensureTicketWhatsapp;
