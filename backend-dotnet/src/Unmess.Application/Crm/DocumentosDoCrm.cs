using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Domain.Crm;
using Unmess.Domain.Empresas;

namespace Unmess.Application.Crm;

public sealed record ItemDoDocumento(
    string Descricao, double Quantidade, string Unidade, double PrecoUnitario, double Desconto, double Largura, double Altura, string ModoDeCobranca,
    double MedidaMinima, string? Observacoes, string? Acabamentos, double? CustoUnitario)
{
    public ResultadoDoCalculo Calculo => CalculoDeItem.Calcular(Quantidade, Largura, Altura, PrecoUnitario, Desconto, ModoDeCobranca, MedidaMinima, CustoUnitario,
        CalculoDeItem.Json(Acabamentos));

    public double Total => Calculo.Total;

    public static ItemDoDocumento De(ItemDoNegocio i) => new(i.Descricao, (double)i.Quantidade, i.Unidade, (double)i.PrecoUnitario, (double)i.Desconto,
        (double)i.Largura, (double)i.Altura, i.ModoDeCobranca, (double)i.MedidaMinima, i.Observacoes, i.Acabamentos, (double?)i.CustoUnitario);

    public static ItemDoDocumento De(ItemDoPedido i) => new(i.Descricao, (double)i.Quantidade, i.Unidade, (double)i.PrecoUnitario, (double)i.Desconto,
        (double)i.Largura, (double)i.Altura, i.ModoDeCobranca, (double)i.MedidaMinima, i.Observacoes, i.Acabamentos, (double?)i.CustoUnitario);
}

public static class FormatoBrasileiro
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("pt-BR");

    public static TimeZoneInfo Fuso { get; set; } = TimeZoneInfo.Local;

    private static DateTime Local(DateTimeOffset valor) => TimeZoneInfo.ConvertTime(valor, Fuso).DateTime;

    public static string Dinheiro(double valor)
    {
        var texto = "R$ " + Math.Abs(valor).ToString("#,##0.00", Cultura);
        return valor < 0 ? "-" + texto : texto;
    }

    public static string Numero(double valor) => valor.ToString("#,##0.###", Cultura);

    public static string Quantidade(double valor) => valor == Math.Floor(valor) && double.IsFinite(valor)
        ? valor.ToString(CultureInfo.InvariantCulture)
        : valor.ToString("#,##0.00#", Cultura);

    public static string Data(DateTimeOffset? valor) => valor is { } v ? Local(v).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) : "—";

    public static string DataEHora(DateTimeOffset valor) => Local(valor).ToString("dd/MM/yyyy, HH:mm:ss", CultureInfo.InvariantCulture);

    public static string DataEHoraCurta(DateTimeOffset valor) => Local(valor).ToString("dd/MM/yyyy, HH:mm", CultureInfo.InvariantCulture);

    public static string Escapar(string? texto) =>
        (texto ?? string.Empty).Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
}

public sealed class DocumentosDoCrm(IUnmessDbContext db, IFileStorage arquivos, TimeProvider relogio)
{
    private const string Css = """

  @page { size: A4; margin: 14mm 12mm; }
  * { box-sizing: border-box; }
  body { margin: 0; font-family: "Segoe UI", system-ui, sans-serif; font-size: 11pt; line-height: 1.45; color: #111; background: #fff; }
  .folha { max-width: 186mm; margin: 0 auto; }
  header { display: flex; justify-content: space-between; align-items: flex-start; gap: 12mm; border-bottom: 2px solid #111; padding-bottom: 6mm; margin-bottom: 6mm; }
  .marca { display: flex; gap: 4mm; align-items: flex-start; }
  .logo { max-height: 18mm; max-width: 40mm; object-fit: contain; }
  .empresa { font-size: 15pt; font-weight: 700; letter-spacing: -0.01em; }
  .linha-empresa { font-size: 8.5pt; color: #555; }
  .doc { text-align: right; white-space: nowrap; }
  .doc .titulo { font-size: 12pt; font-weight: 700; text-transform: uppercase; letter-spacing: 0.04em; }
  .doc .numero { font-size: 20pt; font-weight: 700; font-variant-numeric: tabular-nums; }
  .doc .data { font-size: 9.5pt; color: #555; }
  .dados { display: grid; grid-template-columns: 1fr 1fr; gap: 4mm 10mm; margin-bottom: 6mm; }
  .campo .rotulo { font-size: 8pt; text-transform: uppercase; letter-spacing: 0.07em; color: #666; }
  .campo .valor { font-size: 11pt; font-weight: 600; }
  table { width: 100%; border-collapse: collapse; }
  thead th { background: #f0f0f0; border-bottom: 1.5px solid #111; padding: 2.5mm 2mm; font-size: 8.5pt; text-transform: uppercase; letter-spacing: 0.05em; text-align: left; }
  tbody td { padding: 2.5mm 2mm; border-bottom: 0.4mm solid #e2e2e2; vertical-align: top; }
  tbody tr { break-inside: avoid; }
  .num { text-align: right; font-variant-numeric: tabular-nums; white-space: nowrap; }
  td.num:first-child { text-align: center; color: #777; }
  .forte { font-weight: 700; }
  .obs { font-size: 9pt; color: #555; margin-top: 1mm; }
  .medida { font-size: 9.5pt; font-weight: 700; margin-top: 0.8mm; }
  .vazio { text-align: center; color: #777; padding: 8mm 0; }
  .totais { display: flex; justify-content: flex-end; margin-top: 4mm; }
  .totais table { width: 70mm; }
  .totais td { border: none; padding: 1.5mm 2mm; }
  .totais .rotulo { color: #555; }
  .totais .final td { border-top: 1.5px solid #111; font-size: 13pt; font-weight: 700; padding-top: 2.5mm; }
  .observacoes { margin-top: 6mm; padding: 3mm 4mm; border: 0.4mm solid #ddd; border-left: 1mm solid #111; font-size: 10pt; break-inside: avoid; }
  .observacoes .rotulo { font-size: 8pt; text-transform: uppercase; letter-spacing: 0.07em; color: #666; margin-bottom: 1mm; }
  .conferencia { margin-top: 6mm; display: grid; grid-template-columns: repeat(4, 1fr); gap: 3mm; break-inside: avoid; }
  .conferencia div { border: 0.4mm solid #bbb; padding: 2mm; font-size: 9pt; min-height: 14mm; }
  .assinaturas { display: grid; grid-template-columns: 1fr 1fr; gap: 16mm; margin-top: 18mm; break-inside: avoid; }
  .assinatura { border-top: 0.4mm solid #111; padding-top: 2mm; font-size: 9.5pt; text-align: center; }
  .miniaturas { display: flex; flex-wrap: wrap; gap: 3mm; margin-top: 4mm; }
  .miniaturas img { width: 40mm; height: 30mm; object-fit: contain; border: 0.4mm solid #ddd; }
  .pix { display: flex; gap: 6mm; align-items: center; margin-top: 4mm; break-inside: avoid; }
  .pix img { width: 42mm; height: 42mm; }
  .copia { font-family: Consolas, monospace; font-size: 8.5pt; word-break: break-all; background: #f5f5f5; padding: 2mm; }
  footer { margin-top: 10mm; padding-top: 3mm; border-top: 0.4mm solid #ddd; font-size: 8.5pt; color: #777; display: flex; justify-content: space-between; }
  .imprimir { position: fixed; top: 12px; right: 12px; padding: 8px 16px; font: inherit; font-size: 10pt; background: #111; color: #fff; border: none; border-radius: 6px; cursor: pointer; }
  @media screen { body { padding-top: 46px; } }
  @media print { .imprimir { display: none; } }

""";

    private const string CssDaOrdemDeServico = """

  @page { size: A4; margin: 14mm 12mm; }

  * { box-sizing: border-box; }

  body {
    margin: 0;
    font-family: "Segoe UI", system-ui, sans-serif;
    font-size: 11pt;
    line-height: 1.45;
    color: #111;
    background: #fff;
  }

  .folha { max-width: 186mm; margin: 0 auto; }

  header {
    display: flex;
    justify-content: space-between;
    align-items: flex-start;
    gap: 16mm;
    border-bottom: 2px solid #111;
    padding-bottom: 6mm;
    margin-bottom: 6mm;
  }

  .empresa { font-size: 15pt; font-weight: 700; letter-spacing: -0.01em; }
  .doc { text-align: right; }
  .doc .titulo { font-size: 13pt; font-weight: 700; text-transform: uppercase; letter-spacing: 0.04em; }
  .doc .numero { font-size: 20pt; font-weight: 700; font-variant-numeric: tabular-nums; }
  .doc .data { font-size: 9.5pt; color: #555; }

  .dados {
    display: grid;
    grid-template-columns: 1fr 1fr;
    gap: 4mm 10mm;
    margin-bottom: 6mm;
  }

  .campo .rotulo {
    font-size: 8pt;
    text-transform: uppercase;
    letter-spacing: 0.07em;
    color: #666;
  }

  .campo .valor { font-size: 11pt; font-weight: 600; }

  table { width: 100%; border-collapse: collapse; }

  thead th {
    background: #f0f0f0;
    border-bottom: 1.5px solid #111;
    padding: 2.5mm 2mm;
    font-size: 8.5pt;
    text-transform: uppercase;
    letter-spacing: 0.05em;
    text-align: left;
  }

  tbody td {
    padding: 2.5mm 2mm;
    border-bottom: 0.4mm solid #e2e2e2;
    vertical-align: top;
  }

  /* Uma linha do pedido não pode ser partida entre duas páginas: o item ficaria
     com a descrição numa folha e o preço na outra. */
  tbody tr { break-inside: avoid; }

  .num { text-align: right; font-variant-numeric: tabular-nums; white-space: nowrap; }
  td.num:first-child { text-align: center; color: #777; }
  .forte { font-weight: 700; }
  .obs { font-size: 9pt; color: #555; margin-top: 1mm; }
  /* A medida é o que se procura primeiro na oficina; vem em destaque. */
  .medida { font-size: 9.5pt; font-weight: 700; margin-top: 0.8mm; }
  .vazio { text-align: center; color: #777; padding: 8mm 0; }

  .totais { display: flex; justify-content: flex-end; margin-top: 4mm; }

  .totais table { width: 70mm; }
  .totais td { border: none; padding: 1.5mm 2mm; }
  .totais .rotulo { color: #555; }
  .totais .final td {
    border-top: 1.5px solid #111;
    font-size: 13pt;
    font-weight: 700;
    padding-top: 2.5mm;
  }

  .observacoes {
    margin-top: 8mm;
    padding: 3mm 4mm;
    border: 0.4mm solid #ddd;
    border-left: 1mm solid #111;
    font-size: 10pt;
    break-inside: avoid;
  }

  .observacoes .rotulo {
    font-size: 8pt;
    text-transform: uppercase;
    letter-spacing: 0.07em;
    color: #666;
    margin-bottom: 1mm;
  }

  .assinaturas {
    display: grid;
    grid-template-columns: 1fr 1fr;
    gap: 16mm;
    margin-top: 18mm;
    break-inside: avoid;
  }

  .assinatura { border-top: 0.4mm solid #111; padding-top: 2mm; font-size: 9.5pt; text-align: center; }

  footer {
    margin-top: 10mm;
    padding-top: 3mm;
    border-top: 0.4mm solid #ddd;
    font-size: 8.5pt;
    color: #777;
    display: flex;
    justify-content: space-between;
  }

  .imprimir {
    position: fixed;
    top: 12px;
    right: 12px;
    padding: 8px 16px;
    font: inherit;
    font-size: 10pt;
    background: #111;
    color: #fff;
    border: none;
    border-radius: 6px;
    cursor: pointer;
  }

  /* Na tela, o documento desce para o botão não cobrir o cabeçalho; no papel
     essa folga não existe. */
  @media screen { body { padding-top: 46px; } }

  /* O botão é da tela, não do papel. */
  @media print { .imprimir { display: none; } }

""";

    private static readonly Dictionary<string, string> TiposDeImagem = new()
    {
        [".png"] = "image/png", [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".webp"] = "image/webp", [".svg"] = "image/svg+xml", [".gif"] = "image/gif"
    };

    private static readonly Dictionary<string, string> BaseLegivel = new()
    {
        ["area"] = "m²", ["perimetro"] = "m de contorno", ["linear"] = "m", ["unidade"] = "un", ["fixo"] = ""
    };

    private static string E(string? texto) => FormatoBrasileiro.Escapar(texto);

    private DateTimeOffset Agora => relogio.GetUtcNow();

    private string? Embutir(string? arquivo, long limite, string? tipo = null)
    {
        if (string.IsNullOrEmpty(arquivo)) return null;
        try
        {
            var caminho = arquivos.CaminhoCompleto(Path.GetFileName(arquivo));
            var tipoFinal = tipo ?? TiposDeImagem.GetValueOrDefault(Path.GetExtension(caminho).ToLowerInvariant());
            if (tipoFinal is null || !File.Exists(caminho) || new FileInfo(caminho).Length > limite) return null;
            return $"data:{tipoFinal};base64,{Convert.ToBase64String(File.ReadAllBytes(caminho))}";
        }
        catch (IOException)
        {
            return null;
        }
    }

    private string CabecalhoDaEmpresa(Empresa? empresa)
    {
        if (empresa is null) return "<div class=\"empresa\">Unmess</div>";
        var logo = Embutir(empresa.Logo, 600 * 1024);
        var contato = string.Join(" · ", new[] { empresa.Telefone, empresa.Email }.Where(item => !string.IsNullOrEmpty(item)));
        var linhas = new[]
        {
            !string.IsNullOrEmpty(empresa.RazaoSocial) && empresa.RazaoSocial != empresa.Nome ? empresa.RazaoSocial : null,
            !string.IsNullOrEmpty(empresa.Documento) ? $"CNPJ/CPF {empresa.Documento}" : null,
            string.IsNullOrEmpty(empresa.Endereco) ? null : empresa.Endereco,
            contato.Length > 0 ? contato : null
        }.Where(item => item is not null);
        return $"""

    <div class="marca">
      {(logo is not null ? $"<img class=\"logo\" src=\"{logo}\" alt=\"\" />" : "")}
      <div>
        <div class="empresa">{E(empresa.Nome)}</div>
        {string.Concat(linhas.Select(linha => $"<div class=\"linha-empresa\">{E(linha)}</div>"))}
      </div>
    </div>
""";
    }

    public static string DescreverMedida(ItemDoDocumento item)
    {
        var modo = string.IsNullOrEmpty(item.ModoDeCobranca) ? "unit" : item.ModoDeCobranca;
        var calculo = item.Calculo;
        var minimo = calculo.AplicouMinimo ? $" (min. {FormatoBrasileiro.Numero(calculo.MedidaCobrada)} {(modo == "area" ? "m²" : "m")})" : "";
        double Positivo(double valor) => double.IsFinite(valor) && valor >= 0 ? valor : 0;
        if (modo == "area")
        {
            var l = Positivo(item.Largura);
            var a = Positivo(item.Altura);
            if (l == 0 || a == 0) return "";
            return $"{FormatoBrasileiro.Numero(l)} × {FormatoBrasileiro.Numero(a)} m = {FormatoBrasileiro.Numero(calculo.MedidaUnitaria)} m²{minimo}";
        }
        if (modo == "linear") return calculo.MedidaUnitaria == 0 ? "" : $"{FormatoBrasileiro.Numero(calculo.MedidaUnitaria)} m{minimo}";
        return "";
    }

    private static string LinhaDeAcabamentos(ItemDoDocumento item, bool mostrarValores)
    {
        var calculados = item.Calculo.Acabamentos;
        if (CalculoDeItem.Json(item.Acabamentos) is not { ValueKind: System.Text.Json.JsonValueKind.Array } lista || lista.GetArrayLength() == 0) return "";
        var partes = calculados.Select(a =>
        {
            var qtd = a.Base == "fixo" || !BaseLegivel.ContainsKey(a.Base) ? "" : $" ({FormatoBrasileiro.Quantidade(a.Quantidade)} {BaseLegivel[a.Base]})";
            return $"{E(a.Nome)}{qtd}{(mostrarValores ? $" — {FormatoBrasileiro.Dinheiro(a.Total)}" : "")}";
        });
        return $"<div class=\"medida\">Acabamentos: {string.Join(" · ", partes)}</div>";
    }

    private static string Celulas(ItemDoDocumento item, bool mostrarValores) => mostrarValores
        ? $"""
<td class="num">{FormatoBrasileiro.Dinheiro(item.PrecoUnitario)}</td>
          <td class="num">{(item.Desconto > 0 ? $"− {FormatoBrasileiro.Dinheiro(item.Desconto)}" : "—")}</td>
          <td class="num forte">{FormatoBrasileiro.Dinheiro(item.Total)}</td>
"""
        : "";

    private static string Cabecalhos(bool mostrarValores) => mostrarValores
        ? """
<th class="num" style="width:26mm">Unitário</th>
          <th class="num" style="width:24mm">Desconto</th>
          <th class="num" style="width:28mm">Total</th>
"""
        : "";

    public static string TabelaDeItens(IReadOnlyList<ItemDoDocumento> itens, bool mostrarValores)
    {
        var linhas = new StringBuilder();
        for (var i = 0; i < itens.Count; i++)
        {
            var item = itens[i];
            var medida = DescreverMedida(item);
            linhas.Append($"""

        <tr>
          <td class="num">{i + 1}</td>
          <td>
            {E(item.Descricao)}
            {(medida.Length > 0 ? $"<div class=\"medida\">{E(medida)}</div>" : "")}
            {LinhaDeAcabamentos(item, mostrarValores)}
            {(!string.IsNullOrEmpty(item.Observacoes) ? $"<div class=\"obs\">{E(item.Observacoes)}</div>" : "")}
          </td>
          <td class="num">{FormatoBrasileiro.Quantidade(item.Quantidade)} {E(item.Unidade)}</td>
          {Celulas(item, mostrarValores)}
        </tr>
""");
        }
        return $"""

    <table>
      <thead>
        <tr>
          <th style="width:8mm">#</th>
          <th>Descrição</th>
          <th class="num" style="width:22mm">Qtd.</th>
          {Cabecalhos(mostrarValores)}
        </tr>
      </thead>
      <tbody>{(itens.Count > 0 ? linhas.ToString() : $"<tr><td colspan=\"{(mostrarValores ? 6 : 3)}\" class=\"vazio\">Nenhum item registrado.</td></tr>")}</tbody>
    </table>
""";
    }

    public static string BlocoDeTotais(IReadOnlyList<ItemDoDocumento> itens, double total, bool mostrarValores)
    {
        var soma = itens.Sum(item => item.Total);
        var desconto = Math.Round(soma - total, 2, MidpointRounding.AwayFromZero);
        var descontoHtml = mostrarValores && desconto > 0
            ? $"""
<tr><td class="rotulo">Subtotal</td><td class="num">{FormatoBrasileiro.Dinheiro(soma)}</td></tr>
               <tr><td class="rotulo">Desconto</td><td class="num">− {FormatoBrasileiro.Dinheiro(desconto)}</td></tr>
"""
            : "";
        var totalHtml = mostrarValores ? $"<tr class=\"final\"><td>Total</td><td class=\"num\">{FormatoBrasileiro.Dinheiro(total)}</td></tr>" : "";
        return $"""

    <div class="totais">
      <table>
        <tr><td class="rotulo">Itens</td><td class="num">{itens.Count}</td></tr>
        {descontoHtml}
        {totalHtml}
      </table>
    </div>
""";
    }

    private static string Campo(string rotulo, string? valor)
    {
        var escapado = E(valor);
        return $"""

  <div class="campo">
    <div class="rotulo">{E(rotulo)}</div>
    <div class="valor">{(escapado.Length > 0 ? escapado : "—")}</div>
  </div>
""";
    }

    private static string Observacoes(string rotulo, string? texto) =>
        string.IsNullOrEmpty(texto) ? "" : $"<div class=\"observacoes\"><div class=\"rotulo\">{E(rotulo)}</div>{E(texto).Replace("\n", "<br />")}</div>";

    private string Montar(string tituloDaAba, Empresa? empresa, string tipo, string numero, IEnumerable<string> linhasDoNumero, string corpo, string? rodape) => $"""
<!doctype html>
<html lang="pt-BR">
<head>
<meta charset="utf-8" />
<title>{E(tituloDaAba)}</title>
<style>{Css}</style>
</head>
<body>
  <button class="imprimir" onclick="window.print()">Imprimir / Salvar PDF</button>
  <div class="folha">
    <header>
      {CabecalhoDaEmpresa(empresa)}
      <div class="doc">
        <div class="titulo">{E(tipo)}</div>
        <div class="numero">nº {E(numero)}</div>
        {string.Concat(linhasDoNumero.Select(linha => $"<div class=\"data\">{E(linha)}</div>"))}
      </div>
    </header>
    {corpo}
    <footer>
      <span>{E(rodape ?? "")}</span>
      <span>Emitido em {FormatoBrasileiro.DataEHora(Agora)}</span>
    </footer>
  </div>
</body>
</html>
""";

    private Task<Empresa?> EmpresaAsync(int empresaId, CancellationToken cancellationToken) =>
        db.Empresas.AsNoTracking().FirstOrDefaultAsync(item => item.Id == empresaId, cancellationToken);

    private static string Entrega(bool aCombinar, DateTimeOffset? quando, string? modo, string? transportadora, bool comTraco)
    {
        if (aCombinar) return "A combinar";
        var partes = new[]
        {
            quando is { } q ? FormatoBrasileiro.DataEHoraCurta(q) : comTraco ? "—" : null,
            modo == "delivery" ? $"Entrega{(string.IsNullOrEmpty(transportadora) ? "" : $" ({transportadora})")}" : modo == "pickup" ? "Retirada" : null
        }.Where(item => !string.IsNullOrEmpty(item));
        return string.Join(" · ", partes);
    }

    public async Task<string> PropostaAsync(int negocioId, int empresaId, bool mostrarValores, CancellationToken cancellationToken)
    {
        var negocio = await db.Negocios.AsNoTracking().FirstOrDefaultAsync(item => item.Id == negocioId && item.EmpresaId == empresaId, cancellationToken)
            ?? throw AppException.NotFound("ERR_NO_DEAL_FOUND");
        var empresa = await EmpresaAsync(empresaId, cancellationToken);
        var itens = (await db.ItensDeNegocio.AsNoTracking().Where(item => item.NegocioId == negocio.Id).OrderBy(item => item.Posicao).ThenBy(item => item.Id).ToListAsync(cancellationToken))
            .Select(ItemDoDocumento.De).ToList();
        var cliente = negocio.ClienteId is { } c ? await db.Clientes.AsNoTracking().FirstOrDefaultAsync(item => item.Id == c, cancellationToken) : null;
        var contato = negocio.ContatoId is { } ct ? await db.Contatos.AsNoTracking().FirstOrDefaultAsync(item => item.Id == ct, cancellationToken) : null;
        var responsavel = negocio.ResponsavelId is { } r ? await db.Usuarios.AsNoTracking().Where(item => item.Id == r).Select(item => item.Nome).FirstOrDefaultAsync(cancellationToken) : null;
        var condicao = negocio.CondicaoDePagamentoId is { } p ? await db.CondicoesDePagamento.AsNoTracking().Where(item => item.Id == p).Select(item => item.Nome).FirstOrDefaultAsync(cancellationToken) : null;
        var total = ItensDoNegocioService.ValorLiquido((double)negocio.Valor, negocio.Desconto, negocio.TipoDeDesconto);
        var nomeCliente = Primeiro(cliente?.NomeFantasia, cliente?.Nome, contato?.Nome) ?? "Cliente não identificado";
        var numero = (negocio.NumeroDoOrcamento is { } n && n != 0 ? n : negocio.Id).ToString(CultureInfo.InvariantCulture);
        var pagamento = string.Join(" · ", new[] { condicao, negocio.Parcelas is > 1 ? $"{negocio.Parcelas}x" : null, negocio.CondicaoDePagamento }.Where(item => !string.IsNullOrEmpty(item)));
        var contatoTexto = string.Join(" · ", new[] { Primeiro(cliente?.Telefone, contato?.Numero), Primeiro(cliente?.Email, contato?.Email) }.Where(item => !string.IsNullOrEmpty(item)));
        var corpo = $"""

    <section class="dados">
      {Campo("Cliente", nomeCliente)}
      {Campo("CNPJ/CPF", cliente?.Documento)}
      {Campo("Contato", contatoTexto)}
      {Campo("Referência", negocio.Titulo)}
      {Campo("Vendedor", responsavel)}
      {Campo("Entrega", Entrega(negocio.EntregaACombinar, negocio.EntregaEm, negocio.ModoDeEntrega, negocio.Transportadora, true))}
      {(mostrarValores ? Campo("Condição de pagamento", pagamento) : "")}
      {Campo("Validade da proposta", negocio.ValidoAte is { } v ? $"até {FormatoBrasileiro.Data(v)}" : "—")}
    </section>
    {TabelaDeItens(itens, mostrarValores)}
    {BlocoDeTotais(itens, total, mostrarValores)}
    {Observacoes("Observações", negocio.Observacoes)}
    <div class="assinaturas">
      <div class="assinatura">{E(empresa?.Nome ?? "")}</div>
      <div class="assinatura">De acordo — {E(nomeCliente)}<br />Data: ____/____/______</div>
    </div>
""";
        return Montar($"Proposta nº {numero} — {nomeCliente}", empresa, "Proposta comercial", numero, [$"Data {FormatoBrasileiro.Data(Agora)}"], corpo,
            negocio.ValidoAte is { } validade ? $"Proposta válida até {FormatoBrasileiro.Data(validade)}." : "");
    }

    public async Task<string> OrdemDeProducaoAsync(int pedidoId, int empresaId, bool mostrarValores, CancellationToken cancellationToken)
    {
        var pedido = await db.Pedidos.AsNoTracking().FirstOrDefaultAsync(item => item.Id == pedidoId && item.EmpresaId == empresaId, cancellationToken)
            ?? throw AppException.NotFound("ERR_PEDIDO_NAO_ENCONTRADO");
        var empresa = await EmpresaAsync(empresaId, cancellationToken);
        var itens = (await db.ItensDePedido.AsNoTracking().Where(item => item.PedidoId == pedido.Id).OrderBy(item => item.Posicao).ThenBy(item => item.Id).ToListAsync(cancellationToken))
            .Select(ItemDoDocumento.De).ToList();
        var cliente = pedido.ClienteId is { } c ? await db.Clientes.AsNoTracking().FirstOrDefaultAsync(item => item.Id == c, cancellationToken) : null;
        var contato = pedido.ContatoId is { } ct ? await db.Contatos.AsNoTracking().FirstOrDefaultAsync(item => item.Id == ct, cancellationToken) : null;
        var responsavel = pedido.ResponsavelId is { } r ? await db.Usuarios.AsNoTracking().Where(item => item.Id == r).Select(item => item.Nome).FirstOrDefaultAsync(cancellationToken) : null;
        var nomeCliente = Primeiro(cliente?.NomeFantasia, cliente?.Nome, contato?.Nome) ?? "Cliente não identificado";
        var entrega = Entrega(pedido.EntregaACombinar, pedido.EntregaEm, pedido.ModoDeEntrega, pedido.Transportadora, false);
        if (entrega.Length == 0) entrega = "—";
        var arte = await MiniaturasAsync(new[] { pedido.NegocioId, pedido.RaizId }.OfType<int>().Where(id => id != 0).ToList(), empresaId, cancellationToken);
        var cancelado = pedido.CanceladoEm is { } em
            ? $"<div class=\"observacoes\"><div class=\"rotulo\">Pedido cancelado</div>Cancelado em {FormatoBrasileiro.Data(em)}{(string.IsNullOrEmpty(pedido.MotivoDoCancelamento) ? "" : $": {E(pedido.MotivoDoCancelamento)}")}. Não produzir.</div>"
            : "";
        var corpo = $"""

    {cancelado}
    <section class="dados">
      {Campo("Cliente", nomeCliente)}
      {Campo("Telefone", Primeiro(cliente?.Telefone, contato?.Numero))}
      {Campo("Referência", pedido.Titulo)}
      {Campo("Vendedor", responsavel)}
      {Campo("Entrega", entrega)}
      {Campo("Aprovado em", FormatoBrasileiro.Data(pedido.AprovadoEm ?? pedido.CriadoEm))}
    </section>
    {TabelaDeItens(itens, mostrarValores)}
    {(mostrarValores ? BlocoDeTotais(itens, ItensDoNegocioService.ValorLiquido((double)pedido.Valor, pedido.Desconto, pedido.TipoDeDesconto), true) : "")}
    {Observacoes("Observações", pedido.Observacoes)}
    {arte}
    <div class="conferencia">
      <div>Arte conferida</div>
      <div>Impressão</div>
      <div>Acabamento</div>
      <div>Conferência final</div>
    </div>
""";
        var linhas = new List<string> { $"Pedido nº {pedido.Numero}" };
        if (pedido.NumeroDoOrcamento is { } orcamento && orcamento != 0) linhas.Add($"Orçamento nº {orcamento}");
        return Montar($"O.P. — Pedido nº {pedido.Numero} — {nomeCliente}", empresa, "Ordem de produção", pedido.Numero.ToString(CultureInfo.InvariantCulture), linhas, corpo, null);
    }

    private async Task<string> MiniaturasAsync(IReadOnlyList<int> negocios, int empresaId, CancellationToken cancellationToken)
    {
        if (negocios.Count == 0) return "";
        var anexos = await db.AnexosDeNegocio.AsNoTracking()
            .Where(item => negocios.Contains(item.NegocioId) && item.EmpresaId == empresaId && EF.Functions.Like(item.TipoDeConteudo, "image/%"))
            .OrderByDescending(item => item.Capa).ThenBy(item => item.Id).Take(4).ToListAsync(cancellationToken);
        var imagens = anexos.Select(anexo => Embutir(anexo.NomeDoArquivo, 400 * 1024, anexo.TipoDeConteudo) is { } dados ? $"<img src=\"{dados}\" alt=\"{E(anexo.Nome)}\" />" : null)
            .OfType<string>().ToList();
        return imagens.Count > 0 ? $"<div class=\"miniaturas\">{string.Concat(imagens)}</div>" : "";
    }

    private static string? Primeiro(params string?[] valores) => valores.FirstOrDefault(item => !string.IsNullOrEmpty(item));

    public async Task<string> OrdemDeServicoAsync(int negocioId, int empresaId, bool mostrarValores, CancellationToken cancellationToken)
    {
        var negocio = await db.Negocios.AsNoTracking().FirstOrDefaultAsync(item => item.Id == negocioId && item.EmpresaId == empresaId, cancellationToken)
            ?? throw AppException.NotFound("ERR_NO_DEAL_FOUND");
        var itens = (await db.ItensDeNegocio.AsNoTracking().Where(item => item.NegocioId == negocio.Id).OrderBy(item => item.Posicao).ThenBy(item => item.Id).ToListAsync(cancellationToken))
            .Select(ItemDoDocumento.De).ToList();
        var cliente = negocio.ClienteId is { } c ? await db.Clientes.AsNoTracking().FirstOrDefaultAsync(item => item.Id == c, cancellationToken) : null;
        var contato = negocio.ContatoId is { } ct ? await db.Contatos.AsNoTracking().FirstOrDefaultAsync(item => item.Id == ct, cancellationToken) : null;
        var responsavel = negocio.ResponsavelId is { } r ? await db.Usuarios.AsNoTracking().Where(item => item.Id == r).Select(item => item.Nome).FirstOrDefaultAsync(cancellationToken) : null;
        var nomeDaEmpresa = await db.Empresas.AsNoTracking().Where(item => item.Id == empresaId).Select(item => item.Nome).FirstOrDefaultAsync(cancellationToken);
        var quadro = negocio.QuadroId is { } q ? await db.Quadros.AsNoTracking().FirstOrDefaultAsync(item => item.Id == q, cancellationToken) : null;
        var pedido = await db.Pedidos.AsNoTracking().Where(item => item.NegocioId == negocio.Id).OrderBy(item => item.Id).FirstOrDefaultAsync(cancellationToken);

        var soma = itens.Sum(item => item.Total);
        var total = ItensDoNegocioService.ValorLiquido((double)negocio.Valor, negocio.Desconto, negocio.TipoDeDesconto);
        var desconto = Math.Round(soma - total, 2, MidpointRounding.AwayFromZero);
        var nomeCliente = Primeiro(cliente?.Nome, contato?.Nome) ?? "Cliente não identificado";
        int? numeroDeProducao = negocio.NumeroDoPedido is { } np && np != 0 ? np : pedido?.Numero is { } pn && pn != 0 ? pn : null;
        var eOrcamento = numeroDeProducao is null && quadro?.EhFunilDeVendas != false;
        var tipo = eOrcamento ? "Orçamento" : "Pedido";
        var orcamentoOuId = negocio.NumeroDoOrcamento is { } no && no != 0 ? no : negocio.Id;
        var numero = eOrcamento ? orcamentoOuId : numeroDeProducao ?? orcamentoOuId;
        int? origem = pedido?.NumeroDoOrcamento is { } po && po != 0 ? po : !eOrcamento && negocio.NumeroDoOrcamento is { } dn && dn != 0 ? dn : null;
        var empresaNome = E(string.IsNullOrEmpty(nomeDaEmpresa) ? "Unmess" : nomeDaEmpresa);
        var situacao = negocio.Situacao switch
        {
            "open" => "Em aberto",
            "won" => "Fechado",
            "lost" => "Perdido",
            "moved" => "Em andamento",
            var outra => E(outra)
        };

        var linhas = new StringBuilder();
        for (var i = 0; i < itens.Count; i++)
        {
            var item = itens[i];
            var medida = DescreverMedida(item);
            linhas.Append($"""

        <tr>
          <td class="num">{i + 1}</td>
          <td>
            {E(item.Descricao)}
            {(medida.Length > 0 ? $"<div class=\"medida\">{E(medida)}</div>" : "")}
            {(!string.IsNullOrEmpty(item.Observacoes) ? $"<div class=\"obs\">{E(item.Observacoes)}</div>" : "")}
          </td>
          <td class="num">{FormatoBrasileiro.Quantidade(item.Quantidade)} {E(item.Unidade)}</td>
          {Celulas(item, mostrarValores)}
        </tr>
""");
        }
        var semItens = $"""

        <tr><td colspan="{(mostrarValores ? 6 : 3)}" class="vazio">Nenhum item registrado neste pedido.</td></tr>
""";
        var descontoHtml = mostrarValores && desconto > 0
            ? $"""
<tr>
                 <td class="rotulo">Subtotal</td>
                 <td class="num">{FormatoBrasileiro.Dinheiro(soma)}</td>
               </tr>
               <tr>
                 <td class="rotulo">Desconto</td>
                 <td class="num">− {FormatoBrasileiro.Dinheiro(desconto)}</td>
               </tr>
"""
            : "";
        var totalHtml = mostrarValores
            ? $"""
<tr class="final">
          <td>Total</td>
          <td class="num">{FormatoBrasileiro.Dinheiro(total)}</td>
        </tr>
"""
            : "";
        var observacoes = string.IsNullOrEmpty(negocio.Observacoes)
            ? ""
            : $"""
<div class="observacoes">
      <div class="rotulo">Observações</div>
      <div>{E(negocio.Observacoes).Replace("\n", "<br />")}</div>
    </div>
""";
        return $"""
<!doctype html>
<html lang="pt-BR">
<head>
<meta charset="utf-8" />
<title>{tipo} nº {numero} — {E(nomeCliente)}</title>
<style>{CssDaOrdemDeServico}</style>
</head>
<body>
  <button class="imprimir" onclick="window.print()">Imprimir / Salvar PDF</button>
  <div class="folha">
    <header>
      <div>
        <div class="empresa">{empresaNome}</div>
        <div style="font-size:9.5pt;color:#555">Ordem de serviço / {tipo}</div>
      </div>
      <div class="doc">
        <div class="titulo">Ordem de Serviço</div>
        <div class="numero">{tipo} nº {numero}</div>
        {(origem is not null ? $"<div class=\"data\">Orçamento nº {origem}</div>" : "")}
        <div class="data">Emitida em {FormatoBrasileiro.Data(Agora)}</div>
      </div>
    </header>
    <section class="dados">
      <div class="campo">
        <div class="rotulo">Cliente</div>
        <div class="valor">{E(nomeCliente)}</div>
      </div>
      <div class="campo">
        <div class="rotulo">Telefone</div>
        <div class="valor">{(string.IsNullOrEmpty(contato?.Numero) ? "—" : E(contato.Numero))}</div>
      </div>
      <div class="campo">
        <div class="rotulo">Referência</div>
        <div class="valor">{E(negocio.Titulo)}</div>
      </div>
      <div class="campo">
        <div class="rotulo">Responsável</div>
        <div class="valor">{E(responsavel ?? "—")}</div>
      </div>
      <div class="campo">
        <div class="rotulo">Previsão de entrega</div>
        <div class="valor">{FormatoBrasileiro.Data(negocio.PrevisaoDeFechamento)}</div>
      </div>
      <div class="campo">
        <div class="rotulo">Situação</div>
        <div class="valor">{situacao}</div>
      </div>
    </section>
    <table>
      <thead>
        <tr>
          <th style="width:8mm">#</th>
          <th>Descrição</th>
          <th class="num" style="width:22mm">Qtd.</th>
          {Cabecalhos(mostrarValores)}
        </tr>
      </thead>
      <tbody>{(itens.Count > 0 ? linhas.ToString() : semItens)}</tbody>
    </table>
    <div class="totais">
      <table>
        <tr>
          <td class="rotulo">Itens</td>
          <td class="num">{itens.Count}</td>
        </tr>
        {descontoHtml}
        {totalHtml}
      </table>
    </div>
    {observacoes}
    <div class="assinaturas">
      <div class="assinatura">{empresaNome}</div>
      <div class="assinatura">{E(nomeCliente)}</div>
    </div>
    <footer>
      <span>{tipo} nº {numero}</span>
      <span>Gerado em {FormatoBrasileiro.DataEHora(Agora)}</span>
    </footer>
  </div>
</body>
</html>
""";
    }
}
