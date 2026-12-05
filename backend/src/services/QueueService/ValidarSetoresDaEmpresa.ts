import { Op, Transaction } from "sequelize";

import AppError from "../../errors/AppError";
import Queue from "../../models/Queue";

const ValidarSetoresDaEmpresa = async (
  queueIds: unknown,
  companyId: number,
  transaction?: Transaction
): Promise<number[]> => {
  if (!Array.isArray(queueIds)) {
    throw new AppError("ERR_QUEUE_NOT_FOUND");
  }

  const ids = Array.from(new Set(queueIds.map(Number)));

  if (ids.some(id => !Number.isInteger(id) || id <= 0)) {
    throw new AppError("ERR_QUEUE_NOT_FOUND");
  }

  if (ids.length === 0) return [];

  const encontrados = await Queue.count({
    where: { id: { [Op.in]: ids }, companyId },
    transaction
  });

  if (encontrados !== ids.length) {
    throw new AppError("ERR_QUEUE_NOT_FOUND");
  }

  return ids;
};

export default ValidarSetoresDaEmpresa;
