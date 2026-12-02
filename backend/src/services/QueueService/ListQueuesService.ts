import { Op } from "sequelize";

import Queue from "../../models/Queue";
import User from "../../models/User";
import Whatsapp from "../../models/Whatsapp";

const ListQueuesService = async (
  companyId: number,
  ids?: number[]
): Promise<Queue[]> => {
  const queues = await Queue.findAll({
    where: {
      companyId,
      ...(ids ? { id: { [Op.in]: ids } } : {})
    },
    include: [
      {
        model: Whatsapp,
        as: "whatsapps",
        attributes: ["id", "name", "status"],
        where: { companyId },
        through: { attributes: [] },
        required: false
      },
      {
        model: User,
        as: "users",
        attributes: ["id", "name"],
        where: { companyId },
        through: { attributes: [] },
        required: false
      }
    ],
    order: [
      ["name", "ASC"],
      [{ model: Whatsapp, as: "whatsapps" }, "name", "ASC"],
      [{ model: User, as: "users" }, "name", "ASC"]
    ]
  });

  return queues;
};

export default ListQueuesService;
