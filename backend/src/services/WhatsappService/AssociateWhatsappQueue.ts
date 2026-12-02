import { Transaction } from "sequelize";

import Whatsapp from "../../models/Whatsapp";
import ValidarSetoresDaEmpresa from "../QueueService/ValidarSetoresDaEmpresa";

const AssociateWhatsappQueue = async (
  whatsapp: Whatsapp,
  queueIds: number[],
  transaction?: Transaction
): Promise<void> => {
  const setores = await ValidarSetoresDaEmpresa(
    queueIds,
    whatsapp.companyId,
    transaction
  );

  await whatsapp.$set("queues", setores, { transaction });

  await whatsapp.reload({ transaction });
};

export default AssociateWhatsappQueue;
