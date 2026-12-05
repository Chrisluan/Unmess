const mockTicket = {
  findOne: jest.fn(),
  create: jest.fn(),
  count: jest.fn()
};
const mockUser = { findAll: jest.fn() };
const mockResolverSetorDeEntrada = jest.fn();
const mockAutoAssign = jest.fn();
const mockShowTicket = jest.fn();
const mockCarregarSetoresDoNumero = jest.fn();
const mockResolverAcesso = jest.fn();
const mockGetSettingBoolean = jest.fn();

jest.mock("../../../models/Ticket", () => ({
  __esModule: true,
  default: mockTicket
}));
jest.mock("../../../models/User", () => ({
  __esModule: true,
  default: mockUser
}));
jest.mock("../../../models/Queue", () => ({ __esModule: true, default: {} }));
jest.mock("../../../models/Contact", () => ({ __esModule: true, default: {} }));
jest.mock("../../../helpers/setores/ResolverSetorDeEntrada", () => ({
  __esModule: true,
  default: mockResolverSetorDeEntrada
}));
jest.mock("../../../helpers/setores/carregar", () => ({
  carregarSetoresDoNumero: mockCarregarSetoresDoNumero
}));
jest.mock("../../../helpers/permissions/resolve", () => ({
  resolverAcessoDoUsuario: mockResolverAcesso
}));
jest.mock("../../../services/TicketServices/ShowTicketService", () => ({
  __esModule: true,
  default: mockShowTicket
}));
jest.mock("../../../helpers/GetSetting", () => ({
  GetSettingNumber: jest.fn().mockResolvedValue(2),
  GetSettingBoolean: mockGetSettingBoolean
}));
jest.mock("../../../helpers/BuildTicketProtocol", () => ({
  ensureProtocol: jest.fn()
}));
jest.mock("../../../utils/logger", () => ({
  logger: { info: jest.fn(), error: jest.fn(), warn: jest.fn() }
}));

import FindOrCreateTicketService from "../../../services/TicketServices/FindOrCreateTicketService";

const AutoAssignReal = jest.requireActual(
  "../../../services/TicketServices/AutoAssignTicketService"
).default;

jest.mock("../../../services/TicketServices/AutoAssignTicketService", () => ({
  __esModule: true,
  default: mockAutoAssign
}));

const contato = (dados: Record<string, unknown> = {}): any => ({
  id: 10,
  companyId: 1,
  isKnown: false,
  isGroup: false,
  ...dados
});

const ticketGravado = (dados: Record<string, unknown> = {}): any => ({
  id: 99,
  companyId: 1,
  whatsappId: 5,
  update: jest.fn(),
  increment: jest.fn(),
  reload: jest.fn(),
  ...dados
});

beforeEach(() => {
  jest.clearAllMocks();
  mockShowTicket.mockImplementation(async (id: number) => ({ id }));
  mockAutoAssign.mockImplementation(async (ticket: unknown) => ticket);
});

describe("FindOrCreateTicketService", () => {
  it("conversa aberta segue como está, sem recalcular setor", async () => {
    const aberto = ticketGravado();
    mockTicket.findOne.mockResolvedValueOnce(aberto);

    await FindOrCreateTicketService(contato(), 5, "somar");

    expect(aberto.increment).toHaveBeenCalledWith("unreadMessages");
    expect(mockResolverSetorDeEntrada).not.toHaveBeenCalled();
    expect(mockAutoAssign).not.toHaveBeenCalled();
  });

  it("conversa nova de cliente em número com vários setores aguarda o menu e não é distribuída", async () => {
    mockTicket.findOne.mockResolvedValue(null);
    mockResolverSetorDeEntrada.mockResolvedValue({
      queueId: null,
      aguardaEscolha: true,
      setoresDoNumero: []
    });
    mockTicket.create.mockResolvedValue(ticketGravado());

    await FindOrCreateTicketService(contato(), 5, "somar");

    expect(mockResolverSetorDeEntrada).toHaveBeenCalledWith({
      whatsappId: 5,
      companyId: 1,
      permiteMenu: true
    });
    expect(mockTicket.create).toHaveBeenCalledWith(
      expect.objectContaining({
        status: "pending",
        queueId: null,
        greetingSent: false,
        menuEnviadoEm: null,
        menuTentativas: 0,
        unreadMessages: 1,
        isGroup: false,
        whatsappId: 5,
        companyId: 1
      })
    );
    expect(mockAutoAssign).not.toHaveBeenCalled();
  });

  it("conversa iniciada pela empresa nasce com a saudação dada, sem menu, e é distribuída", async () => {
    mockTicket.findOne.mockResolvedValue(null);
    mockResolverSetorDeEntrada.mockResolvedValue({
      queueId: 7,
      aguardaEscolha: false,
      setoresDoNumero: []
    });
    mockTicket.create.mockResolvedValue(ticketGravado());

    await FindOrCreateTicketService(contato(), 5, "zerar");

    expect(mockResolverSetorDeEntrada).toHaveBeenCalledWith(
      expect.objectContaining({ permiteMenu: false })
    );
    expect(mockTicket.create).toHaveBeenCalledWith(
      expect.objectContaining({
        queueId: 7,
        greetingSent: true,
        unreadMessages: 0
      })
    );
    expect(mockAutoAssign).toHaveBeenCalledTimes(1);
  });

  it("reabertura de contato conhecido volta aberta, sem dono, com setor recalculado e sem distribuição", async () => {
    const fechado = ticketGravado();
    mockTicket.findOne.mockResolvedValueOnce(null).mockResolvedValueOnce(fechado);
    mockResolverSetorDeEntrada.mockResolvedValue({
      queueId: 3,
      aguardaEscolha: false,
      setoresDoNumero: []
    });

    await FindOrCreateTicketService(contato({ isKnown: true }), 5, "somar");

    expect(mockResolverSetorDeEntrada).toHaveBeenCalledWith(
      expect.objectContaining({ permiteMenu: false })
    );
    expect(fechado.update).toHaveBeenCalledWith({
      status: "open",
      userId: null,
      closingStatusId: null,
      queueId: 3,
      greetingSent: false,
      menuEnviadoEm: null,
      menuTentativas: 0,
      unreadMessages: 1
    });
    expect(mockTicket.create).not.toHaveBeenCalled();
    expect(mockAutoAssign).not.toHaveBeenCalled();
  });

  it("reabertura de cliente passa pela distribuição depois de definido o setor", async () => {
    const fechado = ticketGravado();
    mockTicket.findOne.mockResolvedValueOnce(null).mockResolvedValueOnce(fechado);
    mockResolverSetorDeEntrada.mockResolvedValue({
      queueId: 3,
      aguardaEscolha: false,
      setoresDoNumero: []
    });

    await FindOrCreateTicketService(contato(), 5, "somar");

    expect(fechado.update).toHaveBeenCalledWith(
      expect.objectContaining({ status: "pending", queueId: 3 })
    );
    expect(mockAutoAssign).toHaveBeenCalledWith(fechado);
  });

  it("grupo nunca recebe menu", async () => {
    mockTicket.findOne.mockResolvedValue(null);
    mockResolverSetorDeEntrada.mockResolvedValue({
      queueId: null,
      aguardaEscolha: false,
      setoresDoNumero: []
    });
    mockTicket.create.mockResolvedValue(ticketGravado());

    await FindOrCreateTicketService(
      contato(),
      5,
      "somar",
      contato({ id: 20, isGroup: true })
    );

    expect(mockResolverSetorDeEntrada).toHaveBeenCalledWith(
      expect.objectContaining({ permiteMenu: false })
    );
    expect(mockTicket.create).toHaveBeenCalledWith(
      expect.objectContaining({ contactId: 20, isGroup: true })
    );
  });
});

describe("AutoAssignTicketService", () => {
  const escopoDeConexao = (ids: number[]) => ({
    isSuper: false,
    scopes: { connection: { irrestrito: false, ids, negados: [] } }
  });

  const atendente = (id: number) => ({
    id,
    name: `A${id}`,
    maxSimultaneousTickets: 0
  });

  beforeEach(() => {
    mockGetSettingBoolean.mockResolvedValue(true);
    mockTicket.count.mockResolvedValue(0);
    mockTicket.findOne.mockResolvedValue(null);
  });

  it("não distribui ticket sem setor quando o número tem setores", async () => {
    mockCarregarSetoresDoNumero.mockResolvedValue([{ id: 1, companyId: 1 }]);
    const ticket = ticketGravado({ queueId: null, userId: null });

    await AutoAssignReal(ticket);

    expect(mockUser.findAll).not.toHaveBeenCalled();
    expect(ticket.update).not.toHaveBeenCalled();
  });

  it("distribui ticket sem setor quando o número não tem setores", async () => {
    mockCarregarSetoresDoNumero.mockResolvedValue([]);
    mockUser.findAll.mockResolvedValue([atendente(1)]);
    mockResolverAcesso.mockResolvedValue(escopoDeConexao([5]));
    const ticket = ticketGravado({ queueId: null, userId: null });

    await AutoAssignReal(ticket);

    expect(ticket.update).toHaveBeenCalledWith({ userId: 1, status: "open" });
  });

  it("ignora atendente cujo escopo de conexão não alcança o número do ticket", async () => {
    mockUser.findAll.mockResolvedValue([atendente(1), atendente(2)]);
    mockResolverAcesso.mockImplementation(async (id: number) =>
      id === 1 ? escopoDeConexao([8]) : escopoDeConexao([5])
    );
    const ticket = ticketGravado({ queueId: 3, userId: null });

    await AutoAssignReal(ticket);

    expect(mockCarregarSetoresDoNumero).not.toHaveBeenCalled();
    expect(ticket.update).toHaveBeenCalledWith({ userId: 2, status: "open" });
  });

  it("super-admin passa pelo escopo de conexão", async () => {
    mockUser.findAll.mockResolvedValue([atendente(1)]);
    mockResolverAcesso.mockResolvedValue({
      isSuper: true,
      scopes: { connection: { irrestrito: false, ids: [], negados: [] } }
    });
    const ticket = ticketGravado({ queueId: 3, userId: null });

    await AutoAssignReal(ticket);

    expect(ticket.update).toHaveBeenCalledWith({ userId: 1, status: "open" });
  });

  it("ninguém no escopo: o ticket fica pendente", async () => {
    mockUser.findAll.mockResolvedValue([atendente(1)]);
    mockResolverAcesso.mockResolvedValue(escopoDeConexao([]));
    const ticket = ticketGravado({ queueId: 3, userId: null });

    await AutoAssignReal(ticket);

    expect(ticket.update).not.toHaveBeenCalled();
  });
});
