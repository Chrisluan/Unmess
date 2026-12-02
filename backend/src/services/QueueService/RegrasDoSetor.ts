import { Op, Sequelize, Transaction } from "sequelize";

import AppError from "../../errors/AppError";
import Queue from "../../models/Queue";

export const COR_DO_SETOR = /^#([0-9a-f]{3}|[0-9a-f]{6})$/i;
export const TAMANHO_MINIMO_DO_NOME = 2;
export const TAMANHO_MAXIMO_DO_NOME = 50;

interface DadosParaValidar {
  name?: unknown;
  color?: unknown;
  companyId: number;
  queueId?: number;
  obrigatorio: boolean;
  transaction?: Transaction;
}

interface DadosValidados {
  name?: string;
  color?: string;
}

export const validarDadosDoSetor = async ({
  name,
  color,
  companyId,
  queueId,
  obrigatorio,
  transaction
}: DadosParaValidar): Promise<DadosValidados> => {
  const validados: DadosValidados = {};

  if (name !== undefined || obrigatorio) {
    const nome = typeof name === "string" ? name.trim() : "";

    if (
      nome.length < TAMANHO_MINIMO_DO_NOME ||
      nome.length > TAMANHO_MAXIMO_DO_NOME
    ) {
      throw new AppError("ERR_QUEUE_INVALID_NAME");
    }

    const mesmoNome = await Queue.findOne({
      where: {
        companyId,
        ...(queueId !== undefined ? { id: { [Op.ne]: queueId } } : {}),
        [Op.and]: [
          Sequelize.where(
            Sequelize.fn("LOWER", Sequelize.col("name")),
            nome.toLowerCase()
          )
        ]
      },
      attributes: ["id"],
      transaction
    });

    if (mesmoNome) {
      throw new AppError("ERR_QUEUE_NAME_ALREADY_EXISTS");
    }

    validados.name = nome;
  }

  if (color !== undefined || obrigatorio) {
    const cor = typeof color === "string" ? color.trim() : "";

    if (!COR_DO_SETOR.test(cor)) {
      throw new AppError("ERR_QUEUE_INVALID_COLOR");
    }

    validados.color = cor;
  }

  return validados;
};

export const normalizarSaudacao = (
  greetingMessage: unknown
): string | null | undefined => {
  if (greetingMessage === undefined) return undefined;
  if (typeof greetingMessage !== "string") return null;
  return greetingMessage.trim();
};

export const desmarcarSetorPadrao = async (
  companyId: number,
  exceto: number | undefined,
  transaction?: Transaction
): Promise<number[]> => {
  const padroes = await Queue.findAll({
    where: {
      companyId,
      isDefault: true,
      ...(exceto !== undefined ? { id: { [Op.ne]: exceto } } : {})
    },
    attributes: ["id"],
    transaction
  });

  const ids = padroes.map(queue => queue.id);

  if (ids.length > 0) {
    await Queue.update(
      { isDefault: false },
      { where: { id: { [Op.in]: ids } }, transaction }
    );
  }

  return ids;
};
