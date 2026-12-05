export interface SetorDoNumero {
  id: number;
}

export interface NumeroDoSetor {
  id: number;
  status: string;
}

export interface SetorDeEntrada {
  queueId: number | null;
  aguardaEscolha: boolean;
}

export const resolverSetorDeEntrada = ({
  setoresDoNumero,
  setorPadraoId,
  permiteMenu
}: {
  setoresDoNumero: SetorDoNumero[];
  setorPadraoId: number | null;
  permiteMenu: boolean;
}): SetorDeEntrada => {
  if (setoresDoNumero.length === 1) {
    return { queueId: setoresDoNumero[0].id, aguardaEscolha: false };
  }

  if (setoresDoNumero.length === 0) {
    return { queueId: setorPadraoId, aguardaEscolha: false };
  }

  if (permiteMenu) {
    return { queueId: null, aguardaEscolha: true };
  }

  const padraoAtendidoPeloNumero =
    setorPadraoId !== null &&
    setoresDoNumero.some(setor => setor.id === setorPadraoId);

  return {
    queueId: padraoAtendidoPeloNumero ? setorPadraoId : null,
    aguardaEscolha: false
  };
};

export type ModoDeEscolha = "criacao" | "transferencia";

export type EscolhaDeNumero =
  | { tipo: "numero"; whatsappId: number; aviso?: string }
  | { tipo: "setorSemNumero" }
  | { tipo: "erro"; codigo: string };

export const AVISO_NUMERO_DO_SETOR_DESCONECTADO =
  "AVISO_NUMERO_DO_SETOR_DESCONECTADO";

const conectado = (numero: NumeroDoSetor): boolean =>
  numero.status === "CONNECTED";

export const escolherNumero = ({
  numerosDoSetor,
  modo,
  atualId,
  explicitoId,
  preferidoId,
  padraoId
}: {
  numerosDoSetor: NumeroDoSetor[];
  modo: ModoDeEscolha;
  atualId?: number | null;
  explicitoId?: number | null;
  preferidoId?: number | null;
  padraoId?: number | null;
}): EscolhaDeNumero => {
  const conectados = numerosDoSetor.filter(conectado);
  const atendeOSetor = (id?: number | null): boolean =>
    !!id && numerosDoSetor.some(numero => numero.id === id);
  const conectadoNoSetor = (id?: number | null): boolean =>
    !!id && conectados.some(numero => numero.id === id);

  if (explicitoId) {
    if (conectados.length > 0 && !atendeOSetor(explicitoId)) {
      return { tipo: "erro", codigo: "ERR_WAPP_NOT_IN_QUEUE" };
    }
    return { tipo: "numero", whatsappId: explicitoId };
  }

  if (numerosDoSetor.length === 0) {
    return { tipo: "setorSemNumero" };
  }

  if (atendeOSetor(atualId) && (conectadoNoSetor(atualId) || !conectados.length)) {
    return { tipo: "numero", whatsappId: atualId as number };
  }

  if (conectados.length === 0) {
    if (modo === "transferencia" && atualId) {
      return {
        tipo: "numero",
        whatsappId: atualId,
        aviso: AVISO_NUMERO_DO_SETOR_DESCONECTADO
      };
    }
    return { tipo: "erro", codigo: "ERR_QUEUE_NO_CONNECTED_WAPP" };
  }

  if (conectadoNoSetor(preferidoId)) {
    return { tipo: "numero", whatsappId: preferidoId as number };
  }

  if (conectadoNoSetor(padraoId)) {
    return { tipo: "numero", whatsappId: padraoId as number };
  }

  const menorId = Math.min(...conectados.map(numero => numero.id));
  return { tipo: "numero", whatsappId: menorId };
};
