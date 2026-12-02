import AppError from "../../errors/AppError";
import CheckContactOpenTickets from "../../helpers/CheckContactOpenTickets";
import GetDefaultWhatsApp from "../../helpers/GetDefaultWhatsApp";
import ResolverNumeroDoSetor from "../../helpers/setores/ResolverNumeroDoSetor";
import ResolverSetorDeEntrada from "../../helpers/setores/ResolverSetorDeEntrada";
import { carregarSetorPadraoId } from "../../helpers/setores/carregar";
import Queue from "../../models/Queue";
import Ticket from "../../models/Ticket";
import User from "../../models/User";
import ShowContactService from "../ContactServices/ShowContactService";
import { ensureProtocol } from "../../helpers/BuildTicketProtocol";

interface Request {
  contactId: number;
  status: string;
  userId: number;
  companyId: number;
  queueId?: number | null;
  whatsappId?: number | null;
}

const resolverSetor = async (
  companyId: number,
  atendente: User,
  queueId?: number | null,
  whatsappId?: number | null
): Promise<number | null> => {
  if (queueId) {
    const setor = await Queue.findOne({
      where: { id: queueId, companyId },
      attributes: ["id"]
    });
    if (!setor) throw new AppError("ERR_QUEUE_NOT_FOUND", 404);
    return setor.id;
  }

  const setoresDoAtendente = (atendente.queues || []).filter(
    setor => setor.companyId === companyId
  );
  const setorUnico =
    setoresDoAtendente.length === 1 ? setoresDoAtendente[0].id : null;

  if (whatsappId) {
    const { queueId: setorDoNumero, setoresDoNumero } =
      await ResolverSetorDeEntrada({
        whatsappId,
        companyId,
        permiteMenu: false
      });
    if (setorDoNumero) return setorDoNumero;
    return setorUnico && setoresDoNumero.some(setor => setor.id === setorUnico)
      ? setorUnico
      : null;
  }

  return setorUnico ?? carregarSetorPadraoId(companyId);
};

const CreateTicketService = async ({
  contactId,
  status,
  userId,
  companyId,
  queueId,
  whatsappId
}: Request): Promise<Ticket> => {
  const atendente = await User.findOne({
    where: { id: userId, companyId },
    attributes: ["id"],
    include: [
      {
        model: Queue,
        as: "queues",
        attributes: ["id", "companyId"],
        through: { attributes: [] }
      }
    ]
  });
  if (!atendente) throw new AppError("ERR_NO_USER_FOUND", 404);

  const { isGroup } = await ShowContactService(contactId, companyId);

  const setorId = await resolverSetor(
    companyId,
    atendente,
    queueId,
    whatsappId
  );

  const numeroId = await ResolverNumeroDoSetor({
    companyId,
    queueId: setorId,
    modo: "criacao",
    explicitoId: whatsappId || null,
    userId
  })
    .then(resolvido => resolvido.whatsappId)
    .catch(async erro => {
      if (whatsappId || erro?.message !== "ERR_QUEUE_NO_CONNECTED_WAPP") {
        throw erro;
      }
      const contingencia = await GetDefaultWhatsApp(companyId, userId);
      return contingencia.id;
    });

  await CheckContactOpenTickets(contactId, numeroId);

  const { id }: Ticket = await Ticket.create({
    contactId,
    status,
    isGroup,
    userId,
    queueId: setorId,
    whatsappId: numeroId,
    greetingSent: true,
    companyId
  });

  const ticket = await Ticket.findByPk(id, {
    include: ["contact", "whatsapp"]
  });

  if (!ticket) {
    throw new AppError("ERR_CREATING_TICKET");
  }

  await ensureProtocol(ticket);

  return ticket;
};

export default CreateTicketService;
