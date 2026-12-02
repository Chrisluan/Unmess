import { Op, Transaction } from "sequelize";

import AppError from "../../errors/AppError";
import Queue from "../../models/Queue";
import Ticket from "../../models/Ticket";
import UserQueue from "../../models/UserQueue";
import WhatsappQueue from "../../models/WhatsappQueue";
import ShowQueueService from "./ShowQueueService";

interface Response {
  destinoId: number | null;
}

const resolverDestino = async (
  queue: Queue,
  companyId: number,
  destinoId: number | null | undefined,
  transaction?: Transaction
): Promise<number | null> => {
  if (destinoId !== undefined && destinoId !== null) {
    if (!Number.isInteger(destinoId) || destinoId === queue.id) {
      throw new AppError("ERR_QUEUE_INVALID_TARGET");
    }

    const destino = await ShowQueueService(destinoId, companyId);
    return destino.id;
  }

  const padrao = await Queue.findOne({
    where: { companyId, isDefault: true, id: { [Op.ne]: queue.id } },
    attributes: ["id"],
    transaction
  });

  return padrao ? padrao.id : null;
};

const DeleteQueueService = async (
  queueId: number | string,
  companyId: number,
  transaction?: Transaction,
  destinoId?: number | null
): Promise<Response> => {
  const queue = await ShowQueueService(queueId, companyId);

  const destinoFinal = await resolverDestino(
    queue,
    companyId,
    destinoId,
    transaction
  );

  await Ticket.update(
    { queueId: destinoFinal },
    {
      where: {
        companyId,
        queueId: queue.id,
        status: { [Op.in]: ["open", "pending"] }
      },
      transaction
    }
  );

  await Ticket.update(
    { queueId: null },
    { where: { companyId, queueId: queue.id }, transaction }
  );

  await WhatsappQueue.destroy({ where: { queueId: queue.id }, transaction });
  await UserQueue.destroy({ where: { queueId: queue.id }, transaction });

  await queue.destroy({ transaction });

  return { destinoId: destinoFinal };
};

export default DeleteQueueService;
