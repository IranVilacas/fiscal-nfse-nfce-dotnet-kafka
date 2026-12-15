using System.Globalization;
using System.Xml.Linq;
using Fiscal.Api.Domain;
using Fiscal.Api.Validation;

namespace Fiscal.Api.Xml;

/// <summary>
/// Geração e validação de um XML fiscal SIMPLIFICADO de estudo.
/// Não é o layout oficial da NFSe (ABRASF/padrão nacional) nem o da
/// NFCe (layout SEFAZ), e não há assinatura com certificado digital.
/// </summary>
public static class XmlFiscal
{
    private static string F(decimal v) => v.ToString("0.00", CultureInfo.InvariantCulture);

    public static string Gerar(
        EmitirDocumentoRequest req,
        string numero,
        string? chaveAcesso,
        string protocolo,
        decimal valorTotal,
        decimal valorImposto)
    {
        var doc = new XDocument(
            new XDeclaration("1.0", "utf-8", null),
            new XElement("DocumentoFiscalSimulado",
                new XAttribute("tipo", req.Tipo.ToString()),
                new XAttribute("versao", "simulacao-1.0"),
                new XElement("Numero", numero),
                chaveAcesso is null ? null : new XElement("ChaveAcesso", chaveAcesso),
                new XElement("ProtocoloSimulado", protocolo),
                new XElement("DataEmissao",
                    req.DataEmissao.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture)),
                new XElement("Emitente",
                    new XElement("Cnpj", DocumentoFiscalValidator.SomenteDigitos(req.EmitenteCnpj))),
                req.DestinatarioDocumento is null
                    ? null
                    : new XElement("Destinatario",
                        new XElement("Documento",
                            DocumentoFiscalValidator.SomenteDigitos(req.DestinatarioDocumento))),
                req.Tipo == TipoDocumento.NFSe
                    ? new XElement("Servico",
                        new XElement("MunicipioIbge", req.MunicipioIbge),
                        new XElement("CodigoServico", req.CodigoServico),
                        new XElement("AliquotaIss", F(req.AliquotaPercentual)))
                    : new XElement("Venda",
                        new XElement("AliquotaIcms", F(req.AliquotaPercentual))),
                new XElement("Itens",
                    req.Itens.Select(item => new XElement("Item",
                        new XElement("Descricao", item.Descricao),
                        new XElement("Quantidade",
                            item.Quantidade.ToString(CultureInfo.InvariantCulture)),
                        new XElement("ValorUnitario", F(item.ValorUnitario)),
                        item.Ncm is null ? null : new XElement("Ncm", item.Ncm),
                        item.Cfop is null ? null : new XElement("Cfop", item.Cfop)))),
                new XElement("Valores",
                    new XElement("Desconto", F(req.Desconto)),
                    new XElement("ValorTotal", F(valorTotal)),
                    new XElement("ValorImposto", F(valorImposto)))));

        return doc.ToString();
    }

    /// <summary>Valida XML bem-formado e os campos mínimos da simulação.</summary>
    public static ValidacaoXmlResponse Validar(string xml)
    {
        var erros = new List<string>();
        XDocument doc;
        try
        {
            doc = XDocument.Parse(xml);
        }
        catch (Exception ex)
        {
            return new ValidacaoXmlResponse(false,
                new List<string> { $"XML malformado: {ex.Message}" }, null);
        }

        var root = doc.Root;
        if (root is null || root.Name.LocalName != "DocumentoFiscalSimulado")
        {
            erros.Add("Elemento raiz esperado: DocumentoFiscalSimulado.");
            return new ValidacaoXmlResponse(false, erros, null);
        }

        var tipo = root.Attribute("tipo")?.Value;
        if (tipo is not ("NFSe" or "NFCe"))
            erros.Add("Atributo tipo deve ser NFSe ou NFCe.");

        var cnpj = root.Element("Emitente")?.Element("Cnpj")?.Value;
        if (!DocumentoFiscalValidator.CnpjValido(cnpj))
            erros.Add("Emitente/Cnpj ausente ou inválido.");

        var totalTexto = root.Element("Valores")?.Element("ValorTotal")?.Value;
        if (!decimal.TryParse(totalTexto, NumberStyles.Number,
                CultureInfo.InvariantCulture, out var total) || total <= 0)
            erros.Add("Valores/ValorTotal ausente ou inválido.");

        if (root.Element("Itens")?.Elements("Item").Any() != true)
            erros.Add("Informe ao menos um Item em Itens.");

        if (tipo == "NFCe")
        {
            var chave = root.Element("ChaveAcesso")?.Value;
            if (chave is null || chave.Length != 44 || !chave.All(char.IsDigit))
                erros.Add("ChaveAcesso da NFCe deve ter 44 dígitos.");
        }

        return new ValidacaoXmlResponse(erros.Count == 0, erros, tipo);
    }
}
