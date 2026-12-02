import Queue from "../../models/Queue";
import Whatsapp from "../../models/Whatsapp";

const ListWhatsAppsService = async (companyId: number): Promise<Whatsapp[]> => {
  const whatsapps = await Whatsapp.findAll({
    where: { companyId },
    include: [
      {
        model: Queue,
        as: "queues",
        attributes: ["id", "name", "color", "greetingMessage", "isDefault"]
      }
    ]
  });

  return whatsapps;
};

export default ListWhatsAppsService;
