import {
  AVISO_NUMERO_DO_SETOR_DESCONECTADO,
  escolherNumero,
  resolverSetorDeEntrada
} from "../../../helpers/setores/regras";

const setores = (...ids: number[]) => ids.map(id => ({ id }));
const on = (id: number) => ({ id, status: "CONNECTED" });
const off = (id: number) => ({ id, status: "DISCONNECTED" });

describe("resolverSetorDeEntrada", () => {
  it("usa o único setor do número, mesmo com outro setor padrão na empresa", () => {
    expect(
      resolverSetorDeEntrada({
        setoresDoNumero: setores(7),
        setorPadraoId: 1,
        permiteMenu: true
      })
    ).toEqual({ queueId: 7, aguardaEscolha: false });
  });

  it("número sem setor cai no setor padrão da empresa", () => {
    expect(
      resolverSetorDeEntrada({
        setoresDoNumero: [],
        setorPadraoId: 1,
        permiteMenu: true
      })
    ).toEqual({ queueId: 1, aguardaEscolha: false });
  });

  it("número sem setor e empresa sem padrão fica sem setor", () => {
    expect(
      resolverSetorDeEntrada({
        setoresDoNumero: [],
        setorPadraoId: null,
        permiteMenu: true
      })
    ).toEqual({ queueId: null, aguardaEscolha: false });
  });

  it("número com vários setores pede escolha quando o menu é permitido", () => {
    expect(
      resolverSetorDeEntrada({
        setoresDoNumero: setores(2, 3),
        setorPadraoId: 2,
        permiteMenu: true
      })
    ).toEqual({ queueId: null, aguardaEscolha: true });
  });

  it("sem menu, usa o padrão da empresa só se o número atende esse setor", () => {
    expect(
      resolverSetorDeEntrada({
        setoresDoNumero: setores(2, 3),
        setorPadraoId: 3,
        permiteMenu: false
      })
    ).toEqual({ queueId: 3, aguardaEscolha: false });

    expect(
      resolverSetorDeEntrada({
        setoresDoNumero: setores(2, 3),
        setorPadraoId: 9,
        permiteMenu: false
      })
    ).toEqual({ queueId: null, aguardaEscolha: false });
  });
});

describe("escolherNumero", () => {
  it("troca para o número do setor de destino", () => {
    expect(
      escolherNumero({
        numerosDoSetor: [on(20)],
        modo: "transferencia",
        atualId: 10
      })
    ).toEqual({ tipo: "numero", whatsappId: 20 });
  });

  it("mantém o número atual quando ele também atende o setor de destino", () => {
    expect(
      escolherNumero({
        numerosDoSetor: [on(10), on(20)],
        modo: "transferencia",
        atualId: 20,
        padraoId: 10
      })
    ).toEqual({ tipo: "numero", whatsappId: 20 });
  });

  it("sai do número atual desconectado se o setor tem outro conectado", () => {
    expect(
      escolherNumero({
        numerosDoSetor: [off(10), on(20)],
        modo: "transferencia",
        atualId: 10
      })
    ).toEqual({ tipo: "numero", whatsappId: 20 });
  });

  it("prefere o número do atendente, depois o padrão, depois o menor id", () => {
    const numerosDoSetor = [on(30), on(10), on(20)];
    expect(
      escolherNumero({ numerosDoSetor, modo: "criacao", preferidoId: 20, padraoId: 30 })
    ).toEqual({ tipo: "numero", whatsappId: 20 });
    expect(
      escolherNumero({ numerosDoSetor, modo: "criacao", preferidoId: 99, padraoId: 30 })
    ).toEqual({ tipo: "numero", whatsappId: 30 });
    expect(escolherNumero({ numerosDoSetor, modo: "criacao" })).toEqual({
      tipo: "numero",
      whatsappId: 10
    });
  });

  it("ignora preferido e padrão desconectados", () => {
    expect(
      escolherNumero({
        numerosDoSetor: [off(10), on(20), off(30)],
        modo: "criacao",
        preferidoId: 10,
        padraoId: 30
      })
    ).toEqual({ tipo: "numero", whatsappId: 20 });
  });

  it("setor sem número devolve a decisão para quem chamou", () => {
    expect(
      escolherNumero({ numerosDoSetor: [], modo: "transferencia", atualId: 10 })
    ).toEqual({ tipo: "setorSemNumero" });
  });

  it("setor com números todos desconectados", () => {
    expect(
      escolherNumero({
        numerosDoSetor: [off(20)],
        modo: "transferencia",
        atualId: 10
      })
    ).toEqual({
      tipo: "numero",
      whatsappId: 10,
      aviso: AVISO_NUMERO_DO_SETOR_DESCONECTADO
    });
    expect(
      escolherNumero({ numerosDoSetor: [off(20)], modo: "criacao" })
    ).toEqual({ tipo: "erro", codigo: "ERR_QUEUE_NO_CONNECTED_WAPP" });
  });

  it("número escolhido à mão precisa atender o setor, salvo em contingência", () => {
    expect(
      escolherNumero({
        numerosDoSetor: [on(20)],
        modo: "criacao",
        explicitoId: 10
      })
    ).toEqual({ tipo: "erro", codigo: "ERR_WAPP_NOT_IN_QUEUE" });
    expect(
      escolherNumero({
        numerosDoSetor: [on(10), on(20)],
        modo: "criacao",
        explicitoId: 10
      })
    ).toEqual({ tipo: "numero", whatsappId: 10 });
    expect(
      escolherNumero({
        numerosDoSetor: [off(20)],
        modo: "criacao",
        explicitoId: 10
      })
    ).toEqual({ tipo: "numero", whatsappId: 10 });
  });
});
