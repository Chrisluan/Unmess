import CheckContactOpenTickets from "../../helpers/CheckContactOpenTickets";
import SetTicketMessagesAsRead from "../../helpers/SetTicketMessagesAsRead";
import ResolverNumeroDoSetor from "../../helpers/setores/ResolverNumeroDoSetor";
import ResolverSetorDeEntrada from "../../helpers/setores/ResolverSetorDeEntrada";
import { carregarSetorPadraoId } from "../../helpers/setores/carregar";
import { getIO } from "../../libs/socket";
import {
  companyRoom,
  notificationRoom,
  statusRoom,
  ticketRoom
} from "../../libs/socketRooms";
import Ticket from "../../models/Ticket";
import Contact from "../../models/Contact";
import Setting from "../../models/Setting";
import TicketStatus from "../../models/TicketStatus";
import User from "../../models/User";
import Queue from "../../models/Queue";
import formatBody from "../../helpers/Mustache";
import SendWhatsAppMessage from "../WbotServices/SendWhatsAppMessage";
import ShowWhatsAppService from "../WhatsappService/ShowWhatsAppService";
import ShowTicketService from "./ShowTicketService";
import { logger } from "../../utils/logger";
import { GetSettingBoolean } from "../../helpers/GetSetting";
import AppError from "../../errors/AppError";

interface TicketData {
  status?: string;
  userId?: number | null;
  queueId?: number | null;
  whatsappId?: number | null;
  closingStatusId?: number;
  // Flags explícitas de remoção, usadas pelo modal de transferência para
  // diferenciar "não mexer nesse campo" (undefined) de "remover" (null).
  removeUser?: boolean;
  removeQueue?: boolean;
}

interface Request {
  ticketData: TicketData;
  ticketId: string | number;
  companyId?: number;
  isTransfer?: boolean;
  // Quem fez a mudança. Vai junto no aviso de transferência para que a
  // própria pessoa não seja notificada do que acabou de fazer.
  atorId?: number;
}

interface Response {
  ticket: Ticket;
  oldStatus: string;
  oldUserId: number | undefined;
  aviso?: string;
}

const UpdateTicketService = async ({
  ticketData,
  ticketId,
  companyId,
  isTransfer = false,
  atorId
}: Request): Promise<Response> => {
  const {
    status,
    whatsappId,
    closingStatusId,
    removeUser,
    removeQueue
  } = ticketData;

  // userId/queueId: undefined = não mexe; null ou removeX = true = limpa de
  // verdade. O Sequelize ignora chaves `undefined` num update(), então sem
  // essa normalização explícita nunca é possível remover o atendente/setor
  // de um ticket (era a causa da transferência ficar "presa" ao atendente
  // anterior).
  let { userId, queueId } = ticketData;
  if (removeUser) userId = null;
  if (removeQueue) queueId = null;

  const ticket = await ShowTicketService(ticketId, companyId);

  // O destino tem de ser da mesma empresa do ticket. Sem esta checagem, um id
  // de atendente ou de setor de outro cliente do SaaS era aceito e a conversa
  // ia parar dentro de outra empresa.
  if (userId) {
    const destino = await User.findOne({
      where: { id: userId, companyId: ticket.companyId },
      attributes: ["id"]
    });
    if (!destino) throw new AppError("ERR_NO_USER_FOUND", 404);
  }

  if (queueId) {
    const setor = await Queue.findOne({
      where: { id: queueId, companyId: ticket.companyId },
      attributes: ["id"]
    });
    if (!setor) throw new AppError("ERR_QUEUE_NOT_FOUND", 404);
  }

  const oldStatus = ticket.status;
  const oldUserId = ticket.user?.id;
  const oldQueueId = ticket.queueId;
  const empresaId = ticket.companyId;

  const setorMudou = !!queueId && queueId !== oldQueueId;
  const numeroExplicito =
    whatsappId && whatsappId !== ticket.whatsappId ? whatsappId : null;
  let numeroFinalId = ticket.whatsappId;
  let aviso: string | undefined;

  if (numeroExplicito || setorMudou) {
    const resolvido = await ResolverNumeroDoSetor({
      companyId: empresaId,
      queueId: queueId !== undefined ? queueId : oldQueueId,
      modo: "transferencia",
      atualId: ticket.whatsappId,
      explicitoId: numeroExplicito,
      userId: userId ?? ticket.userId
    });
    numeroFinalId = resolvido.whatsappId;
    aviso = resolvido.aviso;
  }

  const numeroMudou = !!numeroFinalId && numeroFinalId !== ticket.whatsappId;

  if (numeroMudou || oldStatus === "closed") {
    await CheckContactOpenTickets(ticket.contactId, numeroFinalId, ticket.id);
  }

  // Exigir motivo de encerramento, se a empresa configurou assim. Sem isso o
  // relatório de status de encerramento fica cheio de buracos.
  if (status === "closed" && oldStatus !== "closed" && ticket.companyId) {
    const requireClosingStatus = await GetSettingBoolean(
      "requireClosingStatus",
      ticket.companyId,
      false
    );

    const resultingClosingStatusId =
      closingStatusId !== undefined ? closingStatusId : ticket.closingStatusId;

    if (requireClosingStatus && !resultingClosingStatusId) {
      throw new AppError("ERR_CLOSING_STATUS_REQUIRED", 400);
    }
  }

  // O motivo tem de ser desta empresa e de encerramento. Antes qualquer id
  // passava: um motivo de outra empresa do SaaS, um status de "pendente", ou
  // um id inexistente que estourava como erro 500 na chave estrangeira.
  if (closingStatusId) {
    const motivo = await TicketStatus.findOne({
      where: { id: closingStatusId, companyId: ticket.companyId },
      attributes: ["id", "type"]
    });
    if (!motivo || motivo.type !== "closed") {
      throw new AppError("ERR_CLOSING_STATUS_INVALID", 400);
    }
  }

  await SetTicketMessagesAsRead(ticket);

  const ficaraFechado = (status ?? oldStatus) === "closed";
  const resultingQueueId = queueId !== undefined ? queueId : oldQueueId;
  if (!resultingQueueId && !ficaraFechado) {
    const setorDeFallback = numeroFinalId
      ? (
          await ResolverSetorDeEntrada({
            whatsappId: numeroFinalId,
            companyId: empresaId,
            permiteMenu: false
          })
        ).queueId
      : await carregarSetorPadraoId(empresaId);
    if (setorDeFallback) {
      queueId = setorDeFallback;
    }
  }

  // Métricas: registra o instante em que o atendimento passa a ter um
  // atendente humano de fato (primeira resposta) e o instante de fechamento.
  const metricsUpdate: { firstResponseAt?: Date; closedAt?: Date } = {};
  if (userId && !ticket.firstResponseAt) {
    metricsUpdate.firstResponseAt = new Date();
  }

  const updatePayload: Record<string, unknown> = {
    status,
    closingStatusId,
    ...metricsUpdate
  };
  if (userId !== undefined) updatePayload.userId = userId;
  if (queueId !== undefined) updatePayload.queueId = queueId;
  if (numeroMudou) updatePayload.whatsappId = numeroFinalId;
  if (updatePayload.userId || (setorMudou && isTransfer)) {
    updatePayload.greetingSent = true;
  }

  // Conversa de pessoa conhecida não tem dono: qualquer atendente fala com o
  // gerente ou com o dono sem precisar assumir a conversa. Sem esta trava,
  // aceitar ou transferir prenderia o chat a uma pessoa e ele sumiria da aba
  // Conhecidos para os demais.
  const contatoConhecido = await Contact.findByPk(ticket.contactId, {
    attributes: ["isKnown"]
  });

  if (contatoConhecido?.isKnown) {
    updatePayload.userId = null;
    delete updatePayload.firstResponseAt;
  }

  // Ao finalizar o atendimento: some das filas ativas (Meus / Em
  // Atendimento / Aguardando), mas SEM apagar nada — mensagens, contato e o
  // próprio ticket continuam intactos no banco para consulta de histórico
  // e dashboard. Também libera o atendente/setor para que o próximo
  // atendimento desse contato comece "do zero" no roteamento.
  if (status === "closed" && oldStatus !== "closed") {
    metricsUpdate.closedAt = new Date();
    updatePayload.closedAt = metricsUpdate.closedAt;
    updatePayload.userId = null;
    updatePayload.queueId = null;
  }

  await ticket.update(updatePayload);

  await ticket.reload();

  // Mensagem de transferência: só dispara em transferências reais (feitas
  // por um atendente movendo o chat), nunca na atribuição automática inicial
  // do bot, e apenas se o admin habilitou essa automação nas configurações.
  const wasTransferred =
    isTransfer &&
    ((updatePayload.userId !== undefined && updatePayload.userId !== oldUserId) ||
      (updatePayload.queueId !== undefined && updatePayload.queueId !== oldQueueId));

  if (wasTransferred && ticket.companyId) {
    try {
      if (
        await GetSettingBoolean("transferMessageEnabled", ticket.companyId, false)
      ) {
        const messageSetting = await Setting.findOne({
          where: { key: "transferMessage", companyId: ticket.companyId }
        });

        if (messageSetting?.value) {
          await SendWhatsAppMessage({
            body: formatBody(messageSetting.value, ticket),
            ticket
          });
        }
      }
    } catch (error) {
      logger.error("Error sending transfer message:", error);
    }
  }

  const io = getIO();

  if (ticket.status !== oldStatus || ticket.user?.id !== oldUserId) {
    io.to(companyRoom(ticket.companyId))
      .to(statusRoom(ticket.companyId, oldStatus))
      .emit("ticket", {
        action: "delete",
        ticketId: ticket.id
      });
  }

  io.to(companyRoom(ticket.companyId))
    .to(statusRoom(ticket.companyId, ticket.status))
    .to(notificationRoom(ticket.companyId))
    .to(ticketRoom(ticket.companyId, ticketId))
    .emit("ticket", {
      action: "update",
      ticket,
      // Quem recebe uma conversa transferida precisa saber na hora, com som
      // próprio — o ticket sozinho não diz que ele acabou de chegar.
      ...(wasTransferred
        ? {
            transferencia: {
              deUsuarioId: oldUserId ?? null,
              paraUsuarioId: ticket.userId ?? null,
              paraSetorId: ticket.queueId ?? null,
              porUsuarioId: atorId ?? null
            }
          }
        : {})
    });

  return { ticket, oldStatus, oldUserId, ...(aviso ? { aviso } : {}) };
};

export default UpdateTicketService;
