import Queue from "../../models/Queue";
import User from "../../models/User";
import Whatsapp from "../../models/Whatsapp";
import { alcanca } from "../../helpers/permissions/escopos";
import { resolverAcessoDoUsuario } from "../../helpers/permissions/resolve";

interface NumeroDeInicio {
  id: number;
  name: string;
  status: string;
  isDefault: boolean;
}

interface SetorDeInicio {
  id: number;
  name: string;
  color: string;
  numeros: NumeroDeInicio[];
}

interface Response {
  setores: SetorDeInicio[];
  numeros: NumeroDeInicio[];
}

const paraNumero = (numero: Whatsapp): NumeroDeInicio => ({
  id: numero.id,
  name: numero.name,
  status: numero.status,
  isDefault: Boolean(numero.isDefault)
});

const carregarSetores = async (
  companyId: number,
  userId: number,
  todos: boolean
): Promise<Queue[]> => {
  const incluirNumeros = {
    model: Whatsapp,
    as: "whatsapps",
    where: { companyId },
    attributes: ["id"],
    through: { attributes: [] },
    required: false
  };

  if (todos) {
    return Queue.findAll({
      where: { companyId },
      attributes: ["id", "name", "color"],
      include: [incluirNumeros],
      order: [
        ["name", "ASC"],
        ["id", "ASC"]
      ]
    });
  }

  return Queue.findAll({
    where: { companyId },
    attributes: ["id", "name", "color"],
    include: [
      incluirNumeros,
      {
        model: User,
        as: "users",
        where: { id: userId },
        attributes: [],
        through: { attributes: [] },
        required: true
      }
    ],
    order: [
      ["name", "ASC"],
      ["id", "ASC"]
    ]
  });
};

const ListarOpcoesDeInicioService = async ({
  userId,
  companyId
}: {
  userId: number;
  companyId: number;
}): Promise<Response> => {
  const acesso = await resolverAcessoDoUsuario(userId);
  const todosOsSetores =
    acesso.isSuper || acesso.permissions.includes("tickets:viewAll");

  const [setores, numerosDaEmpresa] = await Promise.all([
    carregarSetores(companyId, userId, todosOsSetores),
    Whatsapp.findAll({
      where: { companyId },
      attributes: ["id", "name", "status", "isDefault"],
      order: [
        ["name", "ASC"],
        ["id", "ASC"]
      ]
    })
  ]);

  const numeros = numerosDaEmpresa
    .filter(
      numero => acesso.isSuper || alcanca(acesso.scopes.connection, numero.id)
    )
    .map(paraNumero);

  return {
    setores: setores.map(setor => {
      const idsDoSetor = new Set(
        (setor.whatsapps || []).map(numero => numero.id)
      );
      return {
        id: setor.id,
        name: setor.name,
        color: setor.color,
        numeros: numeros.filter(numero => idsDoSetor.has(numero.id))
      };
    }),
    numeros
  };
};

export default ListarOpcoesDeInicioService;
