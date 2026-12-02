import { Request, Response } from "express";
import { getIO } from "../libs/socket";
import getCompanyId from "../helpers/GetCompanyId";
import { comConsistencia } from "../helpers/consistencia/motor";
import CreateQueueService from "../services/QueueService/CreateQueueService";
import DeleteQueueService from "../services/QueueService/DeleteQueueService";
import ListQueuesService from "../services/QueueService/ListQueuesService";
import ShowQueueService from "../services/QueueService/ShowQueueService";
import UpdateQueueService from "../services/QueueService/UpdateQueueService";
import Queue from "../models/Queue";

const emitirSetoresAlterados = async (
  req: Request,
  companyId: number,
  queue: Queue,
  padroesAnteriores: number[]
): Promise<Queue> => {
  const alterados = await ListQueuesService(companyId, [
    queue.id,
    ...padroesAnteriores
  ]);

  const io = getIO();
  alterados.forEach(alterado => {
    io.to(`company-${req.user.companyId}`).emit("queue", {
      action: "update",
      queue: alterado
    });
  });

  return alterados.find(alterado => alterado.id === queue.id) || queue;
};

export const index = async (req: Request, res: Response): Promise<Response> => {
  const queues = await ListQueuesService(getCompanyId(req));

  return res.status(200).json(queues);
};

export const store = async (req: Request, res: Response): Promise<Response> => {
  const { name, color, greetingMessage, isDefault } = req.body;

  const companyId = getCompanyId(req);
  const { queue, padroesAnteriores } = await comConsistencia(
    companyId,
    "fila",
    transaction =>
      CreateQueueService(
        { name, color, greetingMessage, isDefault, companyId },
        transaction
      )
  );

  const criado = await emitirSetoresAlterados(
    req,
    companyId,
    queue,
    padroesAnteriores
  );

  return res.status(200).json(criado);
};

export const show = async (req: Request, res: Response): Promise<Response> => {
  const { queueId } = req.params;

  const queue = await ShowQueueService(queueId, getCompanyId(req));

  return res.status(200).json(queue);
};

export const update = async (
  req: Request,
  res: Response
): Promise<Response> => {
  const { queueId } = req.params;

  const companyId = getCompanyId(req);
  const { name, color, greetingMessage, isDefault } = req.body;
  const { queue, padroesAnteriores } = await comConsistencia(
    companyId,
    "fila",
    transaction =>
      UpdateQueueService(
        queueId,
        { name, color, greetingMessage, isDefault },
        companyId,
        transaction
      )
  );

  const atualizado = await emitirSetoresAlterados(
    req,
    companyId,
    queue,
    padroesAnteriores
  );

  return res.status(201).json(atualizado);
};

export const remove = async (
  req: Request,
  res: Response
): Promise<Response> => {
  const { queueId } = req.params;

  const { destinoId } = req.query as { destinoId?: string };
  const destino =
    destinoId !== undefined && destinoId !== "" ? Number(destinoId) : undefined;

  const companyId = getCompanyId(req);
  await comConsistencia(companyId, "fila", transaction =>
    DeleteQueueService(queueId, companyId, transaction, destino)
  );

  const io = getIO();
  io.to(`company-${req.user.companyId}`).emit("queue", {
    action: "delete",
    queueId: +queueId
  });

  return res.status(200).send();
};
