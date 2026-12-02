import { Sequelize } from "sequelize";
import User from "../../models/User";
import AppError from "../../errors/AppError";
import Queue from "../../models/Queue";
import Whatsapp from "../../models/Whatsapp";
import Role from "../../models/Role";

const ShowUserService = async (id: string | number): Promise<User> => {
  const user = await User.findByPk(id, {
    attributes: [
      "name",
      "id",
      "email",
      "profile",
      "tokenVersion",
      "whatsappId",
      "companyId",
      "roleId",
      "accessExceptions",
      "maxSimultaneousTickets"
    ],
    include: [
      {
        model: Queue,
        as: "queues",
        attributes: ["id", "name", "color"],
        where: Sequelize.where(
          Sequelize.col("queues.companyId"),
          "=",
          Sequelize.col("User.companyId")
        ),
        required: false
      },
      { model: Whatsapp, as: "whatsapp", attributes: ["id", "name"] },
      {
        model: Role,
        as: "role",
        attributes: ["id", "name", "slug", "isSystem", "permissions"],
        required: false
      }
    ],
    order: [[{ model: Queue, as: "queues" }, "name", "asc"]]
  });
  if (!user) {
    throw new AppError("ERR_NO_USER_FOUND", 404);
  }

  return user;
};

export default ShowUserService;
