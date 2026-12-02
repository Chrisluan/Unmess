import * as Yup from "yup";
import { Op } from "sequelize";

import AppError from "../../errors/AppError";
import sequelize from "../../database";
import Whatsapp from "../../models/Whatsapp";
import ShowWhatsAppService from "./ShowWhatsAppService";
import AssociateWhatsappQueue from "./AssociateWhatsappQueue";
import ValidarSetoresDaEmpresa from "../QueueService/ValidarSetoresDaEmpresa";

interface WhatsappData {
  name?: string;
  isDefault?: boolean;
  greetingMessage?: string | null;
  farewellMessage?: string | null;
  queueIds?: number[];
}

interface Request {
  whatsappData: WhatsappData;
  whatsappId: string;
  companyId: number;
}

interface Response {
  whatsapp: Whatsapp;
  oldDefaultWhatsapp: Whatsapp | null;
}

const UpdateWhatsAppService = async ({
  whatsappData,
  whatsappId,
  companyId
}: Request): Promise<Response> => {
  const schema = Yup.object().shape({
    name: Yup.string().min(2),
    isDefault: Yup.boolean()
  });

  const {
    name,
    isDefault,
    greetingMessage,
    farewellMessage,
    queueIds
  } = whatsappData;

  try {
    await schema.validate({ name, isDefault });
  } catch (err) {
    throw new AppError(err.message);
  }

  const whatsapp = await ShowWhatsAppService(whatsappId, companyId);

  const setores =
    queueIds !== undefined
      ? await ValidarSetoresDaEmpresa(queueIds, companyId)
      : undefined;

  const saudacao =
    typeof greetingMessage === "string" ? greetingMessage.trim() : greetingMessage;

  if (setores !== undefined || saudacao !== undefined) {
    const setoresResultantes =
      setores ?? (whatsapp.queues || []).map(queue => queue.id);
    const saudacaoResultante =
      saudacao !== undefined ? saudacao : whatsapp.greetingMessage;

    if (setoresResultantes.length > 1 && !(saudacaoResultante || "").trim()) {
      throw new AppError("ERR_WAPP_GREETING_REQUIRED");
    }
  }

  return sequelize.transaction(async transaction => {
    let oldDefaultWhatsapp: Whatsapp | null = null;

    if (isDefault === true) {
      oldDefaultWhatsapp = await Whatsapp.findOne({
        where: { isDefault: true, companyId, id: { [Op.not]: whatsapp.id } },
        transaction
      });
      if (oldDefaultWhatsapp) {
        await Whatsapp.update(
          { isDefault: false },
          {
            where: { isDefault: true, companyId, id: { [Op.not]: whatsapp.id } },
            transaction
          }
        );
        await oldDefaultWhatsapp.reload({ transaction });
      }
    }

    await whatsapp.update(
      {
        name,
        greetingMessage: saudacao,
        farewellMessage,
        isDefault
      },
      { transaction }
    );

    if (setores !== undefined) {
      await AssociateWhatsappQueue(whatsapp, setores, transaction);
    }

    return { whatsapp, oldDefaultWhatsapp };
  });
};

export default UpdateWhatsAppService;
