import { Transaction } from "sequelize";

import Queue from "../../models/Queue";
import {
  desmarcarSetorPadrao,
  normalizarSaudacao,
  validarDadosDoSetor
} from "./RegrasDoSetor";

interface QueueData {
  name: string;
  color: string;
  greetingMessage?: string;
  companyId: number;
  isDefault?: boolean;
}

interface Response {
  queue: Queue;
  padroesAnteriores: number[];
}

const CreateQueueService = async (
  queueData: QueueData,
  transaction?: Transaction
): Promise<Response> => {
  const { companyId } = queueData;

  const { name, color } = await validarDadosDoSetor({
    name: queueData.name,
    color: queueData.color,
    companyId,
    obrigatorio: true,
    transaction
  });

  const isDefault = queueData.isDefault === true;

  const padroesAnteriores = isDefault
    ? await desmarcarSetorPadrao(companyId, undefined, transaction)
    : [];

  const queue = await Queue.create(
    {
      name,
      color,
      greetingMessage: normalizarSaudacao(queueData.greetingMessage) ?? null,
      isDefault,
      companyId
    },
    { transaction }
  );

  return { queue, padroesAnteriores };
};

export default CreateQueueService;
