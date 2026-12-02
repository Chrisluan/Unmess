import { Request, Response } from "express";
import * as Yup from "yup";
import AppError from "../errors/AppError";
import getCompanyId from "../helpers/GetCompanyId";
import GetDefaultWhatsApp from "../helpers/GetDefaultWhatsApp";
import SetTicketMessagesAsRead from "../helpers/SetTicketMessagesAsRead";
import ResolverNumeroDoSetor from "../helpers/setores/ResolverNumeroDoSetor";
import Message from "../models/Message";
import Queue from "../models/Queue";
import Whatsapp from "../models/Whatsapp";
import CreateOrUpdateContactService from "../services/ContactServices/CreateOrUpdateContactService";
import FindOrCreateTicketService from "../services/TicketServices/FindOrCreateTicketService";
import ShowTicketService from "../services/TicketServices/ShowTicketService";
import CheckIsValidContact from "../services/WbotServices/CheckIsValidContact";
import CheckContactNumber from "../services/WbotServices/CheckNumber";
import GetProfilePicUrl from "../services/WbotServices/GetProfilePicUrl";
import SendWhatsAppMedia from "../services/WbotServices/SendWhatsAppMedia";
import SendWhatsAppMessage from "../services/WbotServices/SendWhatsAppMessage";

type WhatsappData = {
  whatsappId?: number | string;
  queueId?: number | string;
};

type MessageData = {
  body: string;
  fromMe: boolean;
  read: boolean;
  quotedMsg?: Message;
};

interface ContactData {
  number: string;
}

const paraId = (
  valor: number | string | undefined,
  erro: string
): number | undefined => {
  if (valor === undefined || valor === null || valor === "") return undefined;
  const id = Number(valor);
  if (!Number.isInteger(id) || id <= 0) throw new AppError(erro, 404);
  return id;
};

const resolverNumero = async (
  companyId: number,
  whatsappId: number | undefined,
  queueId: number | undefined
): Promise<number> => {
  if (queueId) {
    const setor = await Queue.findOne({
      where: { id: queueId, companyId },
      attributes: ["id"]
    });
    if (!setor) throw new AppError("ERR_QUEUE_NOT_FOUND", 404);

    const { whatsappId: numeroId } = await ResolverNumeroDoSetor({
      companyId,
      queueId,
      modo: "criacao",
      explicitoId: whatsappId ?? null
    });
    return numeroId;
  }

  if (whatsappId === undefined) {
    const padrao = await GetDefaultWhatsApp(companyId);
    if (padrao.status !== "CONNECTED") {
      throw new AppError("ERR_WAPP_NOT_INITIALIZED");
    }
    return padrao.id;
  }

  const whatsapp = await Whatsapp.findOne({
    where: { id: whatsappId, companyId },
    attributes: ["id", "status"]
  });

  if (whatsapp === null) {
    throw new AppError(`whatsapp #${whatsappId} not found`);
  }

  if (whatsapp.status !== "CONNECTED") {
    throw new AppError("ERR_WAPP_NOT_INITIALIZED");
  }

  return whatsapp.id;
};

const createContact = async (
  whatsappId: number | undefined,
  queueId: number | undefined,
  newContact: string,
  companyId: number
) => {
  const numeroId = await resolverNumero(companyId, whatsappId, queueId);

  await CheckIsValidContact(newContact, companyId);

  const validNumber: any = await CheckContactNumber(newContact, companyId);

  const profilePicUrl = await GetProfilePicUrl(validNumber, companyId);

  const number = validNumber;

  const contactData = {
    name: `${number}`,
    number,
    profilePicUrl,
    isGroup: false,
    companyId
  };

  const contact = await CreateOrUpdateContactService(contactData);

  // Fomos nós que iniciamos a conversa pela API, então ela nasce sem nada por
  // ler (o SetTicketMessagesAsRead logo abaixo já dizia isso).
  const createTicket = await FindOrCreateTicketService(
    contact,
    numeroId,
    "zerar"
  );

  if (queueId && !createTicket.queueId) {
    await createTicket.update({ queueId });
  }

  const ticket = await ShowTicketService(createTicket.id, companyId);

  SetTicketMessagesAsRead(ticket);

  return ticket;
};

export const index = async (req: Request, res: Response): Promise<Response> => {
  const newContact: ContactData = req.body;
  const { whatsappId, queueId }: WhatsappData = req.body;
  const { body, quotedMsg }: MessageData = req.body;
  const medias = req.files as Express.Multer.File[];

  newContact.number = newContact.number.replace("-", "").replace(" ", "");

  const schema = Yup.object().shape({
    number: Yup.string()
      .required()
      .matches(/^\d+$/, "Invalid number format. Only numbers is allowed.")
  });

  try {
    await schema.validate(newContact);
  } catch (err: any) {
    throw new AppError(err.message);
  }

  const contactAndTicket = await createContact(
    paraId(whatsappId, "ERR_NO_WAPP_FOUND"),
    paraId(queueId, "ERR_QUEUE_NOT_FOUND"),
    newContact.number,
    getCompanyId(req)
  );

  if (medias) {
    await Promise.all(
      medias.map(async (media: Express.Multer.File) => {
        await SendWhatsAppMedia({ body, media, ticket: contactAndTicket });
      })
    );
  } else {
    await SendWhatsAppMessage({ body, ticket: contactAndTicket, quotedMsg });
  }

  return res.send();
};
