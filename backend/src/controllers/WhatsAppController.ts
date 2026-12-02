import { Request, Response } from "express";
import { getIO } from "../libs/socket";
import { StartWhatsAppSession } from "../services/WbotServices/StartWhatsAppSession";

import CreateWhatsAppService from "../services/WhatsappService/CreateWhatsAppService";
import DeleteWhatsAppService from "../services/WhatsappService/DeleteWhatsAppService";
import ListWhatsAppsService from "../services/WhatsappService/ListWhatsAppsService";
import ShowWhatsAppService from "../services/WhatsappService/ShowWhatsAppService";
import UpdateWhatsAppService from "../services/WhatsappService/UpdateWhatsAppService";
import { whatsappProvider } from "../providers/WhatsApp";
import getCompanyId from "../helpers/GetCompanyId";
import { escopoDaRequisicao } from "../helpers/permissions/escopoDaRequisicao";
import { alcanca } from "../helpers/permissions/escopos";
import Whatsapp from "../models/Whatsapp";

interface WhatsappData {
  name: string;
  queueIds: number[];
  greetingMessage?: string;
  farewellMessage?: string;
  isDefault?: boolean;
}

const semSessao = (whatsapp: Whatsapp): Record<string, unknown> => {
  const { session, ...resto } = whatsapp.toJSON() as Record<string, unknown>;
  return resto;
};

const semSessaoNemQrcode = (whatsapp: Whatsapp): Record<string, unknown> => {
  const { qrcode, ...resto } = semSessao(whatsapp);
  return resto;
};

export const index = async (req: Request, res: Response): Promise<Response> => {
  const whatsapps = await ListWhatsAppsService(getCompanyId(req));

  /**
   * O escopo é aplicado aqui, e não dentro do serviço.
   *
   * `ListWhatsAppsService` é chamado também pelo processo que sobe as sessões
   * no boot, que não roda em nome de ninguém — filtrar lá dentro faria o
   * sistema deixar de conectar os números que o último usuário não alcançava.
   */
  const escopo = await escopoDaRequisicao(req, "connection");

  return res
    .status(200)
    .json(
      whatsapps
        .filter(whatsapp => alcanca(escopo, whatsapp.id))
        .map(semSessao)
    );
};

export const store = async (req: Request, res: Response): Promise<Response> => {
  const {
    name,
    isDefault,
    greetingMessage,
    farewellMessage,
    queueIds
  }: WhatsappData = req.body;

  const { whatsapp, oldDefaultWhatsapp } = await CreateWhatsAppService({
    name,
    isDefault,
    greetingMessage,
    farewellMessage,
    queueIds,
    companyId: getCompanyId(req)
  });

  StartWhatsAppSession(whatsapp);

  const io = getIO();
  io.to(`company-${req.user.companyId}`).emit("whatsapp", {
    action: "update",
    whatsapp: semSessaoNemQrcode(whatsapp)
  });

  if (oldDefaultWhatsapp) {
    io.to(`company-${req.user.companyId}`).emit("whatsapp", {
      action: "update",
      whatsapp: semSessaoNemQrcode(oldDefaultWhatsapp)
    });
  }

  return res.status(200).json(semSessaoNemQrcode(whatsapp));
};

export const show = async (req: Request, res: Response): Promise<Response> => {
  const { whatsappId } = req.params;

  const whatsapp = await ShowWhatsAppService(whatsappId, getCompanyId(req));

  return res.status(200).json(semSessao(whatsapp));
};

export const update = async (
  req: Request,
  res: Response
): Promise<Response> => {
  const { whatsappId } = req.params;
  const {
    name,
    isDefault,
    greetingMessage,
    farewellMessage,
    queueIds
  } = req.body;

  const { whatsapp, oldDefaultWhatsapp } = await UpdateWhatsAppService({
    whatsappData: { name, isDefault, greetingMessage, farewellMessage, queueIds },
    whatsappId,
    companyId: getCompanyId(req)
  });

  const io = getIO();
  io.to(`company-${req.user.companyId}`).emit("whatsapp", {
    action: "update",
    whatsapp: semSessaoNemQrcode(whatsapp)
  });

  if (oldDefaultWhatsapp) {
    io.to(`company-${req.user.companyId}`).emit("whatsapp", {
      action: "update",
      whatsapp: semSessaoNemQrcode(oldDefaultWhatsapp)
    });
  }

  return res.status(200).json(semSessaoNemQrcode(whatsapp));
};

export const remove = async (
  req: Request,
  res: Response
): Promise<Response> => {
  const { whatsappId } = req.params;

  await DeleteWhatsAppService(whatsappId, getCompanyId(req));
  whatsappProvider.removeSession(+whatsappId);

  const io = getIO();
  io.to(`company-${req.user.companyId}`).emit("whatsapp", {
    action: "delete",
    whatsappId: +whatsappId
  });

  return res.status(200).json({ message: "Whatsapp deleted." });
};
