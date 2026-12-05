const mockQueue = { count: jest.fn() };
const mockWhatsapp = { count: jest.fn() };
const mockUser = { findOne: jest.fn(), create: jest.fn() };
const mockShowUser = jest.fn();

jest.mock("../../../models/Queue", () => ({ __esModule: true, default: mockQueue }));
jest.mock("../../../models/Whatsapp", () => ({ __esModule: true, default: mockWhatsapp }));
jest.mock("../../../models/User", () => ({ __esModule: true, default: mockUser }));
jest.mock("../../../models/Role", () => ({ __esModule: true, default: {} }));
jest.mock("../../../services/AccessServices/ShowRoleService", () => ({
  __esModule: true,
  default: jest.fn()
}));
jest.mock("../../../services/UserServices/ShowUserService", () => ({
  __esModule: true,
  default: mockShowUser
}));
jest.mock("../../../helpers/SerializeUser", () => ({
  SerializeUser: (user: unknown) => user
}));

import AppError from "../../../errors/AppError";
import CreateUserService from "../../../services/UserServices/CreateUserService";
import UpdateUserService from "../../../services/UserServices/UpdateUserService";
import ValidarSetoresDaEmpresa from "../../../services/QueueService/ValidarSetoresDaEmpresa";

const usuarioGravado = (dados: Record<string, unknown> = {}): any => ({
  id: 7,
  companyId: 1,
  maxSimultaneousTickets: 0,
  update: jest.fn(),
  $set: jest.fn(),
  reload: jest.fn(),
  ...dados
});

const codigoDoErro = async (promessa: Promise<unknown>): Promise<string> => {
  try {
    await promessa;
  } catch (err) {
    expect(err).toBeInstanceOf(AppError);
    return (err as AppError).message;
  }
  throw new Error("era esperado um erro");
};

beforeEach(() => {
  jest.clearAllMocks();
  mockQueue.count.mockImplementation(async ({ where }: any) => {
    const ids: number[] = where.id[Object.getOwnPropertySymbols(where.id)[0]];
    return ids.filter(id => id < 100).length;
  });
  mockWhatsapp.count.mockImplementation(async ({ where }: any) =>
    where.id < 100 ? 1 : 0
  );
});

describe("ValidarSetoresDaEmpresa", () => {
  it("aceita setores da empresa e tira repetidos", async () => {
    expect(await ValidarSetoresDaEmpresa([1, "2", 2], 1)).toEqual([1, 2]);
    expect(mockQueue.count).toHaveBeenCalledWith(
      expect.objectContaining({
        where: expect.objectContaining({ companyId: 1 })
      })
    );
  });

  it("lista vazia não consulta o banco", async () => {
    expect(await ValidarSetoresDaEmpresa([], 1)).toEqual([]);
    expect(mockQueue.count).not.toHaveBeenCalled();
  });

  it("recusa setor de outra empresa, id inválido ou algo que não é lista", async () => {
    expect(await codigoDoErro(ValidarSetoresDaEmpresa([1, 150], 1))).toBe(
      "ERR_QUEUE_NOT_FOUND"
    );
    expect(await codigoDoErro(ValidarSetoresDaEmpresa(["x"], 1))).toBe(
      "ERR_QUEUE_NOT_FOUND"
    );
    expect(await codigoDoErro(ValidarSetoresDaEmpresa("1", 1))).toBe(
      "ERR_QUEUE_NOT_FOUND"
    );
  });
});

describe("UpdateUserService: edição parcial não apaga", () => {
  it("sem queueIds não mexe nos setores e sem whatsappId não mexe no número", async () => {
    const usuario = usuarioGravado();
    mockShowUser.mockResolvedValue(usuario);

    await UpdateUserService({
      userId: 7,
      companyId: 1,
      userData: { name: "Novo nome" }
    });

    expect(usuario.$set).not.toHaveBeenCalled();
    const gravado = usuario.update.mock.calls[0][0];
    expect(gravado.whatsappId).toBeUndefined();
    expect(gravado.name).toBe("Novo nome");
  });

  it("whatsappId null limpa o número preferencial", async () => {
    const usuario = usuarioGravado();
    mockShowUser.mockResolvedValue(usuario);

    await UpdateUserService({
      userId: 7,
      companyId: 1,
      userData: { whatsappId: undefined }
    });

    expect(usuario.update.mock.calls[0][0].whatsappId).toBeUndefined();
    expect(mockWhatsapp.count).not.toHaveBeenCalled();
  });

  it("grava setores e número da empresa", async () => {
    const usuario = usuarioGravado();
    mockShowUser.mockResolvedValue(usuario);

    await UpdateUserService({
      userId: 7,
      companyId: 1,
      userData: { queueIds: [3, 4], whatsappId: 5 }
    });

    expect(usuario.$set).toHaveBeenCalledWith("queues", [3, 4]);
    expect(usuario.update.mock.calls[0][0].whatsappId).toBe(5);
    expect(mockWhatsapp.count).toHaveBeenCalledWith({
      where: { id: 5, companyId: 1 }
    });
  });

  it("queueIds vazio tira a pessoa de todos os setores", async () => {
    const usuario = usuarioGravado();
    mockShowUser.mockResolvedValue(usuario);

    await UpdateUserService({
      userId: 7,
      companyId: 1,
      userData: { queueIds: [] }
    });

    expect(usuario.$set).toHaveBeenCalledWith("queues", []);
  });

  it("recusa setor de outra empresa sem gravar nada", async () => {
    const usuario = usuarioGravado();
    mockShowUser.mockResolvedValue(usuario);

    const codigo = await codigoDoErro(
      UpdateUserService({
        userId: 7,
        companyId: 1,
        userData: { name: "Outro", queueIds: [3, 200] }
      })
    );

    expect(codigo).toBe("ERR_QUEUE_NOT_FOUND");
    expect(usuario.update).not.toHaveBeenCalled();
    expect(usuario.$set).not.toHaveBeenCalled();
  });

  it("recusa número preferencial de outra empresa sem gravar nada", async () => {
    const usuario = usuarioGravado();
    mockShowUser.mockResolvedValue(usuario);

    const codigo = await codigoDoErro(
      UpdateUserService({
        userId: 7,
        companyId: 1,
        userData: { whatsappId: 300 }
      })
    );

    expect(codigo).toBe("ERR_NO_WAPP_FOUND");
    expect(usuario.update).not.toHaveBeenCalled();
  });
});

describe("CreateUserService: setores e número da empresa", () => {
  const dados = {
    name: "Ana",
    email: "ana@empresa.com",
    password: "segredo1",
    companyId: 1
  };

  beforeEach(() => {
    mockUser.findOne.mockResolvedValue(null);
    mockUser.create.mockImplementation(async (valores: any) =>
      usuarioGravado(valores)
    );
  });

  it("grava os setores e o número validados", async () => {
    await CreateUserService({ ...dados, queueIds: [2, 2, 3], whatsappId: 4 });

    const criado = await mockUser.create.mock.results[0].value;
    expect(mockUser.create.mock.calls[0][0].whatsappId).toBe(4);
    expect(criado.$set).toHaveBeenCalledWith("queues", [2, 3]);
  });

  it("sem número preferencial grava null", async () => {
    await CreateUserService(dados);

    expect(mockUser.create.mock.calls[0][0].whatsappId).toBeUndefined();
    expect(mockWhatsapp.count).not.toHaveBeenCalled();
  });

  it("recusa setor de outra empresa antes de criar", async () => {
    expect(
      await codigoDoErro(CreateUserService({ ...dados, queueIds: [500] }))
    ).toBe("ERR_QUEUE_NOT_FOUND");
    expect(mockUser.create).not.toHaveBeenCalled();
  });

  it("recusa número de outra empresa antes de criar", async () => {
    expect(
      await codigoDoErro(CreateUserService({ ...dados, whatsappId: 500 }))
    ).toBe("ERR_NO_WAPP_FOUND");
    expect(mockUser.create).not.toHaveBeenCalled();
  });
});
