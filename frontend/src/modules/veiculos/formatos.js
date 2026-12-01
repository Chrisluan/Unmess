const moeda = new Intl.NumberFormat("pt-BR", { style: "currency", currency: "BRL" });
const inteiro = new Intl.NumberFormat("pt-BR");

export const SITUACOES = [
	{ valor: "disponivel", rotulo: "Disponível", cor: "success" },
	{ valor: "reservado", rotulo: "Reservado", cor: "warning" },
	{ valor: "vendido", rotulo: "Vendido", cor: "default" },
];

export const COMBUSTIVEIS = ["Flex", "Gasolina", "Etanol", "Diesel", "Elétrico", "Híbrido", "GNV"];

export const CAMBIOS = ["Manual", "Automático", "CVT", "Automatizado"];

export const situacao = (valor) => SITUACOES.find((item) => item.valor === valor) || SITUACOES[0];

export const formatarPreco = (valor) => moeda.format(Number(valor || 0));

export const anos = (veiculo) =>
	veiculo.manufactureYear && veiculo.modelYear
		? `${veiculo.manufactureYear}/${veiculo.modelYear}`
		: veiculo.modelYear || veiculo.manufactureYear || "";

export const descreverVeiculo = (veiculo) =>
	[
		`*${veiculo.title}*`,
		[anos(veiculo), veiculo.color, veiculo.mileage != null ? `${inteiro.format(veiculo.mileage)} km` : null].filter(Boolean).join(" · "),
		[veiculo.fuel, veiculo.transmission].filter(Boolean).join(" · "),
		`Preço: ${formatarPreco(veiculo.price)}`,
		veiculo.notes || null,
	]
		.filter(Boolean)
		.join("\n");
