import { Op } from "sequelize";
import AppError from "../errors/AppError";
import Ticket from "../models/Ticket";

const CheckContactOpenTickets = async (
  contactId: number,
  whatsappId: number,
  ignorarTicketId?: number
): Promise<void> => {
  const ticket = await Ticket.findOne({
    where: {
      contactId,
      whatsappId,
      status: { [Op.or]: ["open", "pending"] },
      ...(ignorarTicketId ? { id: { [Op.ne]: ignorarTicketId } } : {})
    },
    attributes: ["id"]
  });

  if (ticket) {
    throw new AppError("ERR_OTHER_OPEN_TICKET", 400, { ticketId: ticket.id });
  }
};

export default CheckContactOpenTickets;
