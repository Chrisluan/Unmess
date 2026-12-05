import { Op, WhereOptions, literal } from "sequelize";

import UserQueue from "../../models/UserQueue";
import { EscopoResolvido, alcanca, filtroDeEscopo } from "./escopos";
import { resolverAcessoDoUsuario } from "./resolve";

export interface ContextoDeVisibilidade {
  isSuper: boolean;
  viewAll: boolean;
  userId: number;
  queueIds: number[];
  connection: EscopoResolvido;
}

export interface TicketVisivel {
  userId?: number | null;
  queueId?: number | null;
  whatsappId?: number | null;
  isGroup?: boolean | null;
  contact?: { isKnown?: boolean | null } | null;
}

export type MotivoDeBloqueio = "conexao" | "setor";

const SEM_CONEXAO: EscopoResolvido = {
  irrestrito: false,
  ids: [],
  negados: []
};

export const montarContextoDeVisibilidade = async (
  userId: number | string
): Promise<ContextoDeVisibilidade> => {
  const id = Number(userId);
  const acesso = await resolverAcessoDoUsuario(id);

  const setores = await UserQueue.findAll({
    where: { userId: id },
    attributes: ["queueId"]
  });

  return {
    isSuper: acesso.isSuper,
    viewAll: acesso.permissions.includes("tickets:viewAll"),
    userId: id,
    queueIds: setores.map(s => s.queueId),
    connection: acesso.scopes.connection ?? SEM_CONEXAO
  };
};

export const temVisaoTotal = (contexto: ContextoDeVisibilidade): boolean =>
  contexto.isSuper || contexto.viewAll;

export const motivoDeBloqueio = (
  contexto: ContextoDeVisibilidade,
  ticket: TicketVisivel
): MotivoDeBloqueio | null => {
  if (contexto.isSuper) return null;

  if (!alcanca(contexto.connection, ticket.whatsappId)) return "conexao";

  if (contexto.viewAll) return null;

  if (
    ticket.userId !== null &&
    ticket.userId !== undefined &&
    Number(ticket.userId) === contexto.userId
  ) {
    return null;
  }

  if (ticket.queueId === null || ticket.queueId === undefined) return null;

  if (ticket.isGroup || ticket.contact?.isKnown) return null;

  if (contexto.queueIds.includes(Number(ticket.queueId))) return null;

  return "setor";
};

export const podeVerTicket = (
  contexto: ContextoDeVisibilidade,
  ticket: TicketVisivel
): boolean => motivoDeBloqueio(contexto, ticket) === null;

export const ondeTicketVisivel = (
  contexto: ContextoDeVisibilidade
): WhereOptions | undefined => {
  if (contexto.isSuper) return undefined;

  const conexao = filtroDeEscopo(contexto.connection, "whatsappId");

  if (contexto.viewAll) return conexao;

  const alternativas: WhereOptions[] = [
    { userId: contexto.userId },
    { queueId: null },
    { isGroup: true },
    {
      contactId: {
        [Op.in]: literal("(SELECT id FROM Contacts WHERE isKnown = true)")
      }
    }
  ];

  if (contexto.queueIds.length > 0) {
    alternativas.push({ queueId: { [Op.in]: contexto.queueIds } });
  }

  const setores = { [Op.or]: alternativas } as WhereOptions;

  return conexao
    ? ({ [Op.and]: [conexao, setores] } as WhereOptions)
    : setores;
};

export const restringirAoVisivel = (
  where: WhereOptions,
  contexto: ContextoDeVisibilidade
): WhereOptions => {
  const visivel = ondeTicketVisivel(contexto);
  if (!visivel) return where;
  return { [Op.and]: [where, visivel] } as WhereOptions;
};
