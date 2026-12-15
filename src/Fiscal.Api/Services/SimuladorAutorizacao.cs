using Fiscal.Api.Domain;
using Fiscal.Api.Validation;

namespace Fiscal.Api.Services;

/// <summary>
/// Simula a autorização que, num sistema real, viria da prefeitura
/// (NFSe) ou da SEFAZ (NFCe): número sequencial, protocolo e, para
/// NFCe, uma chave de acesso de 44 dígitos com DV módulo 11 no
/// mesmo formato estrutural da chave real (cUF + AAMM + CNPJ +
/// modelo 65 + série + número + tipo de emissão + código + DV).
/// Nada aqui tem validade fiscal.
/// </summary>
public class SimuladorAutorizacao
{
    private int _sequencia = 1000;

    public record Resultado(string Numero, string? ChaveAcesso, string Protocolo);

    public Resultado Autorizar(EmitirDocumentoRequest req)
    {
        var numero = Interlocked.Increment(ref _sequencia);
        var numeroTexto = numero.ToString("D9");
        var protocolo = $"SIM{DateTimeOffset.UtcNow:yyyyMMddHHmmss}{numero:D6}";

        string? chave = null;
        if (req.Tipo == TipoDocumento.NFCe)
        {
            var cnpj = DocumentoFiscalValidator.SomenteDigitos(req.EmitenteCnpj);
            var aamm = req.DataEmissao.ToString("yyMM");
            var codigoNumerico = (numero * 7919 % 100_000_000).ToString("D8");
            // 33 = RJ (cUF de exemplo), 65 = modelo NFCe, série 001, emissão normal (1)
            var base43 = $"33{aamm}{cnpj}65001{numeroTexto}1{codigoNumerico}";
            chave = base43 + CalcularDigitoVerificador(base43);
        }

        return new Resultado(numeroTexto, chave, protocolo);
    }

    /// <summary>DV módulo 11 da chave de acesso (pesos 2..9 da direita p/ esquerda).</summary>
    public static int CalcularDigitoVerificador(string base43)
    {
        var soma = 0;
        var peso = 2;
        for (var i = base43.Length - 1; i >= 0; i--)
        {
            soma += (base43[i] - '0') * peso;
            peso = peso == 9 ? 2 : peso + 1;
        }
        var dv = 11 - soma % 11;
        return dv >= 10 ? 0 : dv;
    }
}
