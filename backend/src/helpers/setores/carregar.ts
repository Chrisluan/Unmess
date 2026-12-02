import Queue from "../../models/Queue";
import Whatsapp from "../../models/Whatsapp";

export const carregarSetoresDoNumero = async (
  whatsappId: number
): Promise<Queue[]> =>
  Queue.findAll({
    attributes: ["id", "name", "color", "greetingMessage", "isDefault", "companyId"],
    include: [
      {
        model: Whatsapp,
        as: "whatsapps",
        where: { id: whatsappId },
        attributes: [],
        through: { attributes: [] },
        required: true
      }
    ],
    order: [
      ["name", "ASC"],
      ["id", "ASC"]
    ]
  });

export const carregarNumerosDoSetor = async (
  queueId: number,
  companyId: number
): Promise<Whatsapp[]> =>
  Whatsapp.findAll({
    where: { companyId },
    attributes: ["id", "name", "status", "isDefault"],
    include: [
      {
        model: Queue,
        as: "queues",
        where: { id: queueId },
        attributes: [],
        through: { attributes: [] },
        required: true
      }
    ],
    order: [["id", "ASC"]]
  });

export const carregarSetorPadraoId = async (
  companyId: number
): Promise<number | null> => {
  const padrao = await Queue.findOne({
    where: { companyId, isDefault: true },
    attributes: ["id"]
  });
  return padrao ? padrao.id : null;
};
