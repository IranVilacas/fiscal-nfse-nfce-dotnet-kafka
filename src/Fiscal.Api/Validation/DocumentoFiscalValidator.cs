using System.Text.RegularExpressions;
using Fiscal.Api.Domain;

namespace Fiscal.Api.Validation;

/// <summary>
/// Regras de validação da simulação fiscal: documentos (CNPJ/CPF com
/// dígito verificador), itens, totais e campos específicos de NFSe/NFCe.
/// São regras de estudo — não substituem as validações oficiais de
/// prefeituras (NFSe) ou da SEFAZ (NFCe).
/// </summary>
public static class DocumentoFiscalValidator
{
    public static (decimal Subtotal, decimal ValorTotal, decimal ValorImposto) Calcular(
        EmitirDocumentoRequest req)
    {
        var subtotal = req.Itens.Sum(i => Math.Round(i.Quantidade * i.ValorUnitario, 2));
        var total = Math.Round(subtotal - req.Desconto, 2);
        var imposto = Math.Round(total * req.AliquotaPercentual / 100m, 2);
        return (subtotal, total, imposto);
    }

    public static List<string> Validar(EmitirDocumentoRequest req, DateTimeOffset? agora = null)
    {
        var erros = new List<string>();
        var referencia = agora ?? DateTimeOffset.UtcNow;

        if (!CnpjValido(req.EmitenteCnpj))
            erros.Add("EmitenteCnpj inválido (esperado CNPJ com 14 dígitos e DV correto).");

        if (!string.IsNullOrWhiteSpace(req.DestinatarioDocumento)
            && !CpfValido(req.DestinatarioDocumento)
            && !CnpjValido(req.DestinatarioDocumento))
            erros.Add("DestinatarioDocumento inválido (esperado CPF ou CNPJ válido).");

        if (req.Itens is null || req.Itens.Count == 0)
        {
            erros.Add("Informe ao menos um item.");
            return erros;
        }

        for (var i = 0; i < req.Itens.Count; i++)
        {
            var item = req.Itens[i];
            if (string.IsNullOrWhiteSpace(item.Descricao))
                erros.Add($"Itens[{i}].Descricao é obrigatória.");
            if (item.Quantidade <= 0)
                erros.Add($"Itens[{i}].Quantidade deve ser maior que zero.");
            if (item.ValorUnitario <= 0)
                erros.Add($"Itens[{i}].ValorUnitario deve ser maior que zero.");

            if (req.Tipo == TipoDocumento.NFCe)
            {
                if (item.Ncm is null || !Regex.IsMatch(item.Ncm, @"^\d{8}$"))
                    erros.Add($"Itens[{i}].Ncm deve ter 8 dígitos (NFCe).");
                if (item.Cfop is null || !Regex.IsMatch(item.Cfop, @"^\d{4}$"))
                    erros.Add($"Itens[{i}].Cfop deve ter 4 dígitos (NFCe).");
            }
        }

        if (req.Tipo == TipoDocumento.NFSe)
        {
            if (req.MunicipioIbge is null || !Regex.IsMatch(req.MunicipioIbge, @"^\d{7}$"))
                erros.Add("MunicipioIbge deve ter 7 dígitos (NFSe).");
            if (req.CodigoServico is null || !Regex.IsMatch(req.CodigoServico, @"^\d{1,2}\.\d{2}$"))
                erros.Add("CodigoServico deve seguir o formato 00.00 (ex.: 17.01) para NFSe.");
            if (req.AliquotaPercentual < 0 || req.AliquotaPercentual > 5)
                erros.Add("AliquotaPercentual de ISS deve estar entre 0 e 5 na simulação.");
        }
        else
        {
            if (req.AliquotaPercentual < 0 || req.AliquotaPercentual > 25)
                erros.Add("AliquotaPercentual de ICMS deve estar entre 0 e 25 na simulação.");
        }

        var (subtotal, total, _) = Calcular(req);
        if (req.Desconto < 0)
            erros.Add("Desconto não pode ser negativo.");
        if (req.Desconto >= subtotal && subtotal > 0)
            erros.Add("Desconto deve ser menor que o subtotal.");
        if (Math.Abs(req.ValorTotalInformado - total) > 0.01m)
            erros.Add(
                $"ValorTotalInformado ({req.ValorTotalInformado:0.00}) difere do total " +
                $"calculado ({total:0.00} = subtotal {subtotal:0.00} - desconto {req.Desconto:0.00}).");

        if (req.DataEmissao > referencia.AddMinutes(5))
            erros.Add("DataEmissao não pode estar no futuro.");

        return erros;
    }

    public static string SomenteDigitos(string? valor) =>
        new((valor ?? "").Where(char.IsDigit).ToArray());

    public static bool CnpjValido(string? cnpj)
    {
        var d = SomenteDigitos(cnpj);
        if (d.Length != 14 || d.All(c => c == d[0])) return false;
        return DigitoCnpj(d, 12) == d[12] - '0'
            && DigitoCnpj(d, 13) == d[13] - '0';
    }

    private static int DigitoCnpj(string d, int posicao)
    {
        var soma = 0;
        var peso = posicao - 7;
        for (var i = 0; i < posicao; i++)
        {
            soma += (d[i] - '0') * peso--;
            if (peso < 2) peso = 9;
        }
        var resto = soma % 11;
        return resto < 2 ? 0 : 11 - resto;
    }

    public static bool CpfValido(string? cpf)
    {
        var d = SomenteDigitos(cpf);
        if (d.Length != 11 || d.All(c => c == d[0])) return false;
        return DigitoCpf(d, 9) == d[9] - '0'
            && DigitoCpf(d, 10) == d[10] - '0';
    }

    private static int DigitoCpf(string d, int posicao)
    {
        var soma = 0;
        for (var i = 0; i < posicao; i++)
            soma += (d[i] - '0') * (posicao + 1 - i);
        var resto = soma * 10 % 11;
        return resto == 10 ? 0 : resto;
    }
}
