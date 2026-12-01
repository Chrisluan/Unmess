import { registrarWidgets } from "./registro";
import { widgets as nucleo } from "../../modules/nucleo";
import { widgets as atendimento } from "../../modules/atendimento";
import { widgets as crm } from "../../modules/crm";
import { widgets as veiculos } from "../../modules/veiculos";

registrarWidgets([...nucleo, ...atendimento, ...crm, ...veiculos]);
