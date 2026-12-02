import AppError from "../../errors/AppError";
import Whatsapp from "../../models/Whatsapp";

const ValidarNumeroPreferencial = async (
  whatsappId: unknown,
  companyId: number
): Promise<number | null> => {
  if (whatsappId === null || whatsappId === "" || whatsappId === 0) {
    return null;
  }

  const id = Number(whatsappId);

  if (!Number.isInteger(id) || id <= 0) {
    throw new AppError("ERR_NO_WAPP_FOUND");
  }

  const existe = await Whatsapp.count({ where: { id, companyId } });

  if (!existe) {
    throw new AppError("ERR_NO_WAPP_FOUND");
  }

  return id;
};

export default ValidarNumeroPreferencial;
