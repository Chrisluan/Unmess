import {
  Op,
  literal,
  Filterable,
  Includeable,
  WhereAttributeHash
} from "sequelize";
import { startOfDay, endOfDay, parseISO } from "date-fns";

import AppError from "../../errors/AppError";
import { alcanca } from "../../helpers/permissions/escopos";
import {
  ContextoDeVisibilidade,
  restringirAoVisivel,
  temVisaoTotal
} from "../../helpers/permissions/visibilidadeDeTickets";
import Ticket from "../../models/Ticket";
import Contact from "../../models/Contact";
import Queue from "../../models/Queue";
import Whatsapp from "../../models/Whatsapp";
import Tag from "../../models/Tag";
import { buildTabWhere, buildContactWhere } from "../../helpers/TicketTabRules";

interface Request {
  searchParam?: string;
  pageNumber?: string;
  status?: string;
  tab?: string; // "myTickets" | "attending" | "waiting" | "known" | "groups" | "closed" | undefined (usa status normal)
  date?: string;
  showAll?: string;
  userId: string;
  withUnreadMessages?: string;
  queueIds?: number[];
  /** Filtro por conexão (número de WhatsApp). Vazio = todas. */
  whatsappIds?: number[];
  /** Filtro por etiqueta. Vazio = todas. */
  tagIds?: number[];
  /**
   * Filtro por atendente responsável. Vazio = todos. Só chega aqui preenchido
   * quando o controller confirmou que o usuário pode ver todas as conversas.
   */
  userIds?: number[];
  /** "only" = só grupos, "exclude" = só individuais, undefined = tudo. */
  groups?: string;
  visibilidade: ContextoDeVisibilidade;
  companyId: number;
}

interface Response {
  tickets: Ticket[];
  count: number;
  hasMore: boolean;
}

const ListTicketsService = async ({
  searchParam = "",
  pageNumber = "1",
  queueIds,
  status,
  tab,
  date,
  showAll,
  userId,
  withUnreadMessages,
  whatsappIds,
  tagIds,
  userIds,
  groups,
  visibilidade,
  companyId
}: Request): Promise<Response> => {
  const setoresFiltrados =
    queueIds ?? (temVisaoTotal(visibilidade) ? undefined : visibilidade.queueIds);

  const filtroDeSetores: WhereAttributeHash = setoresFiltrados
    ? { queueId: { [Op.or]: [setoresFiltrados, null] } }
    : {};

  let whereCondition: Filterable["where"] = {
    companyId,
    [Op.or]: [{ userId }, { status: "pending" }],
    ...filtroDeSetores
  };
  let includeCondition: Includeable[];

  includeCondition = [
    {
      model: Contact,
      as: "contact",
      // isKnown vai junto para o frontend distinguir a conversa na lista.
      attributes: ["id", "name", "number", "lid", "profilePicUrl", "isKnown"]
    },
    {
      model: Queue,
      as: "queue",
      attributes: ["id", "name", "color"]
    },
    {
      model: Whatsapp,
      as: "whatsapp",
      attributes: ["id", "name"]
    },
    {
      model: Tag,
      as: "tags",
      attributes: ["id", "name", "color"],
      through: { attributes: [] },
      required: false
    }
  ];

  if (showAll === "true" && temVisaoTotal(visibilidade)) {
    whereCondition = { companyId, ...filtroDeSetores };
  }

  // As abas do painel são definidas uma única vez em TicketTabRules, de onde
  // saem tanto esta cláusula quanto a regra que o frontend recebe pela API.
  const tabWhere = tab
    ? buildTabWhere(tab, { companyId, userId, queueIds: setoresFiltrados })
    : null;

  if (tabWhere) {
    whereCondition = tabWhere;
  }

  // Abas que filtram por atributo do contato viram condição no join. required
  // fica true para o join restringir a consulta, não só enriquecer o retorno.
  const contactWhere = tab ? buildContactWhere(tab) : null;
  if (contactWhere) {
    includeCondition = includeCondition.map(include =>
      (include as { as?: string }).as === "contact"
        ? {
            model: Contact,
            as: "contact",
            attributes: ["id", "name", "number", "lid", "profilePicUrl", "isKnown"],
            where: contactWhere,
            required: true
          }
        : include
    );
  }

  if (status && !tab) {
    whereCondition = {
      ...whereCondition,
      status
    };
  }

  if (searchParam) {
    const sanitizedSearchParam = searchParam.toLocaleLowerCase().trim();

    // A busca só compara colunas da própria tabela de tickets (contactId, id).
    // Referenciar "contact.name" ou "message.body" direto quebrava com
    // "Unknown column in where clause": o limit faz o Sequelize embrulhar a
    // consulta numa subconsulta onde esses joins não existem.
    //
    // O termo passa pelo escape do Sequelize — é entrada do usuário indo para
    // SQL literal.
    const conexao = Ticket.sequelize;
    if (!conexao) throw new AppError("ERR_DB_NOT_INITIALIZED");

    const termo = conexao.escape(`%${sanitizedSearchParam}%`);
    const empresa = conexao.escape(companyId);

    const criterios: WhereAttributeHash[] = [
      {
        contactId: {
          [Op.in]: literal(
            `(SELECT id FROM Contacts WHERE companyId = ${empresa} ` +
              `AND (LOWER(name) LIKE ${termo} OR number LIKE ${termo}))`
          )
        }
      },
      {
        id: {
          [Op.in]: literal(
            `(SELECT DISTINCT ticketId FROM Messages WHERE LOWER(body) LIKE ${termo})`
          )
        }
      }
    ];

    // Protocolo (AAAAMMDD + id com 6 dígitos, ver BuildTicketProtocol).
    //
    // Só entra na busca quando o termo é numérico do começo ao fim. Assim
    // "joão 11" não vira consulta por protocolo — o "11" casaria com quase
    // tudo. Separadores comuns são tolerados porque o cliente dita o número em
    // blocos e o atendente digita como ouviu ("2026 0729 000482", "#2026...").
    //
    // O mínimo de 4 dígitos existe pelo mesmo motivo: termo mais curto é quase
    // sempre pedaço de telefone, que as outras cláusulas já cobrem.
    //
    // Casa por trecho para aceitar tanto o protocolo colado inteiro quanto só
    // o final, que é o pedaço que o atendente costuma digitar.
    const protocoloDigitado = sanitizedSearchParam.replace(/[\s.\-/#]/g, "");

    if (/^\d{4,}$/.test(protocoloDigitado)) {
      criterios.push({
        protocol: { [Op.like]: `%${protocoloDigitado}%` }
      });
    }

    whereCondition = {
      ...whereCondition,
      companyId,
      [Op.or]: criterios
    };
  }

  if (date) {
    whereCondition = {
      companyId,
      ...filtroDeSetores,
      createdAt: {
        [Op.between]: [+startOfDay(parseISO(date)), +endOfDay(parseISO(date))]
      }
    };
  }

  if (withUnreadMessages === "true") {
    whereCondition = {
      companyId,
      [Op.or]: [{ userId }, { status: "pending" }],
      ...filtroDeSetores,
      unreadMessages: { [Op.gt]: 0 }
    };
  }

  const pedidas = whatsappIds && whatsappIds.length > 0 ? whatsappIds : null;

  const permitidas = pedidas
    ? pedidas.filter(id => alcanca(visibilidade.connection, id))
    : null;

  if (permitidas) {
    whereCondition = {
      ...whereCondition,
      whatsappId: { [Op.in]: permitidas }
    };
  }

  // Filtro por atendente. Mesma posição do filtro de conexão, e pelo mesmo
  // motivo: aplicado por último para não ser sobrescrito por aba/data.
  // Ele restringe o que a aba já traz — nunca amplia a visibilidade.
  if (userIds && userIds.length > 0) {
    whereCondition = {
      ...whereCondition,
      userId: { [Op.in]: userIds }
    };
  }

  // Filtro por etiqueta: força o join a ser obrigatório e restrito às tags
  // escolhidas. Aplicado depois do include base para não perder as demais.
  if (tagIds && tagIds.length > 0) {
    includeCondition = includeCondition.map(include => {
      const asName = (include as { as?: string }).as;
      if (asName !== "tags") return include;
      return {
        model: Tag,
        as: "tags",
        attributes: ["id", "name", "color"],
        through: { attributes: [] },
        where: { id: { [Op.in]: tagIds } },
        required: true
      };
    });
  }

  // Grupos: por padrão o painel mistura tudo; as abas do frontend usam este
  // filtro para separar conversas de grupo das individuais.
  if (groups === "only") {
    whereCondition = { ...whereCondition, isGroup: true };
  } else if (groups === "exclude") {
    whereCondition = { ...whereCondition, isGroup: false };
  }

  const limit = 40;
  const offset = limit * (+pageNumber - 1);

  const { count, rows: tickets } = await Ticket.findAndCountAll({
    where: restringirAoVisivel(whereCondition ?? {}, visibilidade),
    include: includeCondition,
    distinct: true,
    limit,
    offset,
    order: [["updatedAt", "DESC"]]
  });

  const hasMore = count > offset + tickets.length;

  return {
    tickets,
    count,
    hasMore
  };
};

export default ListTicketsService;
