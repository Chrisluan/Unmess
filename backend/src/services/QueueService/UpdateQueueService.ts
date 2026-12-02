import { Transaction } from "sequelize";

import Queue from "../../models/Queue";
import ShowQueueService from "./ShowQueueService";
import {
  desmarcarSetorPadrao,
  normalizarSaudacao,
  validarDadosDoSetor
} from "./RegrasDoSetor";

interface QueueData {
  name?: string;
  color?: string;
  greetingMessage?: string | null;
  isDefault?: boolean;
}

interface Response {
  queue: Queue;
  padroesAnteriores: number[];
}

const UpdateQueueService = async (
  queueId: number | string,
  queueData: QueueData,
  companyId: number,
  transaction?: Transaction
): Promise<Response> => {
  const queue = await ShowQueueService(queueId, companyId);

  const { name, color } = await validarDadosDoSetor({
    name: queueData.name,
    color: queueData.color,
    companyId,
    queueId: queue.id,
    obrigatorio: false,
    transaction
  });

  const isDefault =
    queueData.isDefault === undefined ? undefined : queueData.isDefault === true;

  const padroesAnteriores =
    isDefault === true
      ? await desmarcarSetorPadrao(companyId, queue.id, transaction)
      : [];

  // Só os campos do setor: o corpo da requisição chegava inteiro e dava para
  // trocar a empresa dona do setor.
  await queue.update(
    {
      name,
      color,
      greetingMessage: normalizarSaudacao(queueData.greetingMessage),
      isDefault
    },
    { transaction }
  );

  return { queue, padroesAnteriores };
};

export default UpdateQueueService;
