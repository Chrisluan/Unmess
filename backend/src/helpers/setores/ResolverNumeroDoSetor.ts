import AppError from "../../errors/AppError";
import User from "../../models/User";
import Whatsapp from "../../models/Whatsapp";
import GetDefaultWhatsApp from "../GetDefaultWhatsApp";
import { carregarNumerosDoSetor } from "./carregar";
import { escolherNumero, ModoDeEscolha } from "./regras";

export interface NumeroResolvido {
  whatsappId: number;
  trocou: boolean;
  aviso?: string;
}

const validarExplicito = async (
  whatsappId: number,
  companyId: number
): Promise<void> => {
  const escolhido = await Whatsapp.findOne({
    where: { id: whatsappId, companyId },
    attributes: ["id", "status"]
  });
  if (!escolhido) throw new AppError("ERR_NO_WAPP_FOUND", 404);
  if (escolhido.status !== "CONNECTED") {
    throw new AppError("ERR_WAPP_NOT_INITIALIZED");
  }
};

const numeroPreferidoDoAtendente = async (
  userId: number | null | undefined,
  companyId: number
): Promise<number | null> => {
  if (!userId) return null;
  const atendente = await User.findOne({
    where: { id: userId, companyId },
    attributes: ["id", "whatsappId"]
  });
  return atendente?.whatsappId ?? null;
};

const numeroPadraoDaEmpresa = async (
  companyId: number
): Promise<number | null> => {
  const padrao = await Whatsapp.findOne({
    where: { companyId, isDefault: true },
    attributes: ["id"]
  });
  return padrao ? padrao.id : null;
};

const ResolverNumeroDoSetor = async ({
  companyId,
  queueId,
  modo,
  atualId,
  explicitoId,
  userId
}: {
  companyId: number;
  queueId: number | null | undefined;
  modo: ModoDeEscolha;
  atualId?: number | null;
  explicitoId?: number | null;
  userId?: number | null;
}): Promise<NumeroResolvido> => {
  if (explicitoId) await validarExplicito(explicitoId, companyId);

  const resultado = (whatsappId: number, aviso?: string): NumeroResolvido => ({
    whatsappId,
    trocou: !!atualId && atualId !== whatsappId,
    ...(aviso ? { aviso } : {})
  });

  const semSetorDefinido = async (): Promise<NumeroResolvido> => {
    if (explicitoId) return resultado(explicitoId);
    if (atualId) return resultado(atualId);
    const qualquer = await GetDefaultWhatsApp(companyId, userId || undefined);
    return resultado(qualquer.id);
  };

  if (!queueId) return semSetorDefinido();

  const [numerosDoSetor, preferidoId, padraoId] = await Promise.all([
    carregarNumerosDoSetor(queueId, companyId),
    numeroPreferidoDoAtendente(userId, companyId),
    numeroPadraoDaEmpresa(companyId)
  ]);

  const escolha = escolherNumero({
    numerosDoSetor,
    modo,
    atualId,
    explicitoId,
    preferidoId,
    padraoId
  });

  if (escolha.tipo === "erro") throw new AppError(escolha.codigo);
  if (escolha.tipo === "setorSemNumero") return semSetorDefinido();

  return resultado(escolha.whatsappId, escolha.aviso);
};

export default ResolverNumeroDoSetor;
