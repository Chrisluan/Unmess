import * as Yup from "yup";

import AppError from "../../errors/AppError";
import sequelize from "../../database";
import Whatsapp from "../../models/Whatsapp";
import AssociateWhatsappQueue from "./AssociateWhatsappQueue";
import ValidarSetoresDaEmpresa from "../QueueService/ValidarSetoresDaEmpresa";

interface Request {
  name: string;
  queueIds?: number[];
  greetingMessage?: string;
  farewellMessage?: string;
  status?: string;
  isDefault?: boolean;
  companyId: number;
}

interface Response {
  whatsapp: Whatsapp;
  oldDefaultWhatsapp: Whatsapp | null;
}

const CreateWhatsAppService = async ({
  name,
  status = "OPENING",
  queueIds = [],
  greetingMessage,
  farewellMessage,
  isDefault = false,
  companyId
}: Request): Promise<Response> => {
  const schema = Yup.object().shape({
    name: Yup.string()
      .required()
      .min(2)
      .test(
        "Check-name",
        "This whatsapp name is already used.",
        async value => {
          if (!value) return false;
          const nameExists = await Whatsapp.findOne({
            where: { name: value, companyId }
          });
          return !nameExists;
        }
      ),
    isDefault: Yup.boolean().required()
  });

  try {
    await schema.validate({ name, status, isDefault });
  } catch (err) {
    throw new AppError(err.message);
  }

  const setores = await ValidarSetoresDaEmpresa(queueIds, companyId);
  const saudacao =
    typeof greetingMessage === "string" ? greetingMessage.trim() : greetingMessage;

  if (setores.length > 1 && !saudacao) {
    throw new AppError("ERR_WAPP_GREETING_REQUIRED");
  }

  const whatsappFound = await Whatsapp.findOne({ where: { companyId } });
  const seraPadrao = !whatsappFound || isDefault === true;

  return sequelize.transaction(async transaction => {
    let oldDefaultWhatsapp: Whatsapp | null = null;

    if (seraPadrao) {
      oldDefaultWhatsapp = await Whatsapp.findOne({
        where: { isDefault: true, companyId },
        transaction
      });
      if (oldDefaultWhatsapp) {
        await Whatsapp.update(
          { isDefault: false },
          { where: { companyId, isDefault: true }, transaction }
        );
        await oldDefaultWhatsapp.reload({ transaction });
      }
    }

    const whatsapp = await Whatsapp.create(
      {
        name,
        status,
        greetingMessage: saudacao,
        farewellMessage,
        isDefault: seraPadrao,
        companyId
      },
      { include: ["queues"], transaction }
    );

    await AssociateWhatsappQueue(whatsapp, setores, transaction);

    return { whatsapp, oldDefaultWhatsapp };
  });
};

export default CreateWhatsAppService;
