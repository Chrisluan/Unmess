import Queue from "../../models/Queue";
import {
  carregarSetoresDoNumero,
  carregarSetorPadraoId
} from "./carregar";
import { resolverSetorDeEntrada, SetorDeEntrada } from "./regras";

export interface SetorDeEntradaResolvido extends SetorDeEntrada {
  setoresDoNumero: Queue[];
}

const ResolverSetorDeEntrada = async ({
  whatsappId,
  companyId,
  permiteMenu
}: {
  whatsappId: number;
  companyId: number;
  permiteMenu: boolean;
}): Promise<SetorDeEntradaResolvido> => {
  const [setoresDoNumero, setorPadraoId] = await Promise.all([
    carregarSetoresDoNumero(whatsappId),
    carregarSetorPadraoId(companyId)
  ]);

  const daEmpresa = setoresDoNumero.filter(
    setor => setor.companyId === companyId
  );

  return {
    ...resolverSetorDeEntrada({
      setoresDoNumero: daEmpresa,
      setorPadraoId,
      permiteMenu
    }),
    setoresDoNumero: daEmpresa
  };
};

export default ResolverSetorDeEntrada;
