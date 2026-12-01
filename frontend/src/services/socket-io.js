import openSocket from "socket.io-client";
import { HubConnectionBuilder, LogLevel } from "@microsoft/signalr";
import { getBackendUrl, getPlatformUrl, platformIsSeparate } from "../config";
import api from "./api";

const METODOS_DO_HUB = {
  joinChatBox: "JoinChatBox",
  leaveChatBox: "LeaveChatBox",
  joinNotification: "JoinNotification",
  joinTickets: "JoinTickets",
};

const EVENTOS_SO_DO_SOCKET = new Set(["connect", "disconnect", "connect_error"]);

const lerToken = () => {
  try {
    return JSON.parse(localStorage.getItem("token"));
  } catch {
    return null;
  }
};

/**
 * Conecta ao servidor em tempo real.
 *
 * O token de acesso vale 15 minutos, e o servidor só o confere no momento de
 * conectar. A conexão guardava o token da primeira vez: quando a rede oscilava
 * ou o servidor reiniciava, ela reconectava com um token já vencido, o
 * servidor a recusava e a tela ficava sem tempo real — mensagem enviada ou
 * recebida só aparecia depois de recarregar a página.
 *
 * Por isso, a cada reconexão o token é relido do armazenamento. E quando o
 * próprio servidor derruba a conexão (é o que ele faz com token vencido), o
 * cliente renova o token e tenta de novo, porque o socket.io não reconecta
 * sozinho nesse caso.
 */
function conectarAoHub() {
  const conexao = new HubConnectionBuilder()
    .withUrl(`${getPlatformUrl()}/socket`, { accessTokenFactory: () => lerToken() || "" })
    .withAutomaticReconnect()
    .configureLogging(LogLevel.None)
    .build();

  const salas = [];
  let pronta = false;
  let encerrada = false;

  const invocar = (metodo, args) => conexao.invoke(metodo, ...args).catch(() => undefined);

  conexao.onreconnected(() => salas.forEach(([metodo, args]) => invocar(metodo, args)));

  conexao
    .start()
    .then(() => {
      if (encerrada) {
        conexao.stop();
        return;
      }
      pronta = true;
      salas.forEach(([metodo, args]) => invocar(metodo, args));
    })
    .catch(() => undefined);

  return {
    on: (evento, funcao) => conexao.on(evento, funcao),
    off: (evento, funcao) => (funcao ? conexao.off(evento, funcao) : conexao.off(evento)),
    emit: (evento, ...args) => {
      const metodo = METODOS_DO_HUB[evento];
      if (!metodo) return;
      if (metodo === "LeaveChatBox") {
        const indice = salas.findIndex(([m, a]) => m === "JoinChatBox" && a[0] === args[0]);
        if (indice >= 0) salas.splice(indice, 1);
      } else {
        salas.push([metodo, args]);
      }
      if (pronta) invocar(metodo, args);
    },
    disconnect: () => {
      encerrada = true;
      if (pronta) conexao.stop();
    },
  };
}

function combinar(socket, hub) {
  const combinado = {
    io: socket.io,
    get connected() {
      return socket.connected;
    },
    on(evento, funcao) {
      socket.on(evento, funcao);
      if (!EVENTOS_SO_DO_SOCKET.has(evento)) hub.on(evento, funcao);
      return combinado;
    },
    off(evento, funcao) {
      socket.off(evento, funcao);
      if (!EVENTOS_SO_DO_SOCKET.has(evento)) hub.off(evento, funcao);
      return combinado;
    },
    emit(evento, ...args) {
      socket.emit(evento, ...args);
      hub.emit(evento, ...args);
      return combinado;
    },
    connect() {
      socket.connect();
      return combinado;
    },
    disconnect() {
      socket.disconnect();
      hub.disconnect();
      return combinado;
    },
  };
  return combinado;
}

function connectToSocket() {
  const socket = conectarSocketIo();
  return platformIsSeparate() ? combinar(socket, conectarAoHub()) : socket;
}

function conectarSocketIo() {
  const socket = openSocket(getBackendUrl(), {
    transports: ["websocket", "polling", "flashsocket"],
    query: {
      token: lerToken(),
    },
  });

  socket.io.on("reconnect_attempt", () => {
    socket.io.opts.query = { token: lerToken() };
  });

  socket.on("disconnect", async (motivo) => {
    if (motivo !== "io server disconnect") return;

    try {
      const { data } = await api.post("/auth/refresh_token");
      if (data?.token) {
        localStorage.setItem("token", JSON.stringify(data.token));
      }
    } catch {
      // Sem renovar não há o que tentar: o interceptor da API cuida de
      // mandar a pessoa para o login se a sessão acabou.
      return;
    }

    socket.io.opts.query = { token: lerToken() };
    socket.connect();
  });

  return socket;
}

export default connectToSocket;
