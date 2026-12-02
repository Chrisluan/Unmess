import { HttpTransportType, HubConnectionBuilder, LogLevel } from "@microsoft/signalr";
import { getBackendUrl } from "../config";
import { lerToken, renovarSessao, tokenVencido } from "./sessao";

const METODOS_DO_HUB = {
  joinChatBox: "JoinChatBox",
  leaveChatBox: "LeaveChatBox",
  joinNotification: "JoinNotification",
  joinTickets: "JoinTickets",
};

const EVENTOS_DA_CONEXAO = new Set(["connect", "disconnect"]);
const SO_CONECTADO = new Set(["radio:audio", "radio:ptt:start", "radio:ptt:stop"]);
const ESPERA_MAXIMA = 15000;
const ESPERA_SEM_TOKEN = 2000;

export const paraBase64 = (pacote) => {
  let texto = "";
  new Uint8Array(pacote).forEach((byte) => {
    texto += String.fromCharCode(byte);
  });
  return btoa(texto);
};

export const deBase64 = (texto) => Uint8Array.from(atob(texto), (letra) => letra.charCodeAt(0));

const ENTRADA = {
  "radio:audio": (dados) => ({ ...dados, d: deBase64(dados.d) }),
};

const SAIDA = {
  joinChatBox: (ticketId) => [String(ticketId)],
  leaveChatBox: (ticketId) => [String(ticketId)],
  "radio:audio": (pacote) => [paraBase64(pacote)],
  "radio:join": (canalId) => [Number(canalId)],
};

const tokenParaConectar = async () => {
  const token = lerToken();
  if (token && tokenVencido(token)) {
    await renovarSessao();
    return lerToken();
  }
  return token;
};

function connectToSocket() {
  const conexao = new HubConnectionBuilder()
    .withUrl(`${getBackendUrl()}/socket`, {
      accessTokenFactory: () => lerToken() || "",
      transport: HttpTransportType.WebSockets,
      skipNegotiation: true,
    })
    .configureLogging(LogLevel.None)
    .build();

  const daConexao = { connect: new Set(), disconnect: new Set() };
  const traduzidos = new Map();
  const pendentes = [];
  let pronta = false;
  let encerrada = false;
  let tentativas = 0;
  let temporizador = null;

  const avisar = (evento, dados) => [...daConexao[evento]].forEach((funcao) => funcao(dados));

  const enviar = (evento, args, resposta) => {
    const metodo = METODOS_DO_HUB[evento] || evento;
    const valores = SAIDA[evento] ? SAIDA[evento](...args) : args;
    if (!resposta) {
      conexao.send(metodo, ...valores).catch(() => undefined);
      return;
    }
    conexao.invoke(metodo, ...valores).then(resposta, () => resposta(undefined));
  };

  const agendar = (semToken = false) => {
    if (encerrada) return;
    if (semToken) {
      temporizador = setTimeout(conectar, ESPERA_SEM_TOKEN);
      return;
    }
    const espera = Math.min(1000 * 2 ** tentativas, ESPERA_MAXIMA);
    tentativas += 1;
    temporizador = setTimeout(conectar, espera);
  };

  async function conectar() {
    if (encerrada) return;
    try {
      const token = await tokenParaConectar();
      if (encerrada) return;
      if (!token) {
        agendar(true);
        return;
      }
      await conexao.start();
    } catch {
      agendar();
      return;
    }

    if (encerrada) {
      conexao.stop();
      return;
    }
    tentativas = 0;
    pronta = true;
    avisar("connect");
    pendentes.splice(0).forEach((item) => enviar(...item));
  }

  conexao.onclose(() => {
    if (!pronta) return;
    pronta = false;
    avisar("disconnect", encerrada ? "io client disconnect" : "transport close");
    agendar();
  });

  const socket = {
    get connected() {
      return pronta;
    },
    on(evento, funcao) {
      if (EVENTOS_DA_CONEXAO.has(evento)) {
        daConexao[evento].add(funcao);
        return socket;
      }
      const traduzir = ENTRADA[evento];
      const ouvinte = traduzir ? (dados) => funcao(traduzir(dados)) : funcao;
      if (traduzir) traduzidos.set(funcao, ouvinte);
      conexao.on(evento, ouvinte);
      return socket;
    },
    off(evento, funcao) {
      if (EVENTOS_DA_CONEXAO.has(evento)) {
        if (funcao) daConexao[evento].delete(funcao);
        else daConexao[evento].clear();
      } else if (funcao) {
        conexao.off(evento, traduzidos.get(funcao) || funcao);
        traduzidos.delete(funcao);
      } else {
        conexao.off(evento);
      }
      return socket;
    },
    emit(evento, ...args) {
      const resposta = typeof args[args.length - 1] === "function" ? args.pop() : null;
      if (pronta) enviar(evento, args, resposta);
      else if (!SO_CONECTADO.has(evento)) pendentes.push([evento, args, resposta]);
      else if (resposta) resposta(undefined);
      return socket;
    },
    disconnect() {
      encerrada = true;
      clearTimeout(temporizador);
      pendentes.length = 0;
      if (pronta) conexao.stop();
      return socket;
    },
  };

  conectar();
  return socket;
}

export default connectToSocket;
