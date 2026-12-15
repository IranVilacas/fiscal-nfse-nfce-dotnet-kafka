using Fiscal.Api.Services;
using Fiscal.Api.Xml;
using Xunit;

namespace Fiscal.Tests;

public class XmlESimuladorTests
{
    [Fact]
    public void GerarXml_Nfse_BemFormadoEValido()
    {
        var req = TestData.NfseValida();
        var xml = XmlFiscal.Gerar(req, "000001001", null, "SIM123", 1500m, 75m);

        var resultado = XmlFiscal.Validar(xml);

        Assert.True(resultado.Valido, string.Join("; ", resultado.Erros));
        Assert.Equal("NFSe", resultado.Tipo);
        Assert.Contains("<CodigoServico>17.01</CodigoServico>", xml);
    }

    [Fact]
    public void GerarXml_EscapaCaracteresEspeciais()
    {
        var req = TestData.NfseValida() with
        {
            Itens = new()
            {
                new("Suporte <urgente> & \"prioritário\"", 10m, 150m)
            }
        };
        var xml = XmlFiscal.Gerar(req, "000001001", null, "SIM123", 1500m, 75m);

        Assert.Contains("&lt;urgente&gt;", xml);
        Assert.Contains("&amp;", xml);
        Assert.True(XmlFiscal.Validar(xml).Valido);
    }

    [Fact]
    public void ValidarXml_Malformado_Rejeita()
    {
        var resultado = XmlFiscal.Validar("<DocumentoFiscalSimulado><aberto>");
        Assert.False(resultado.Valido);
        Assert.Contains(resultado.Erros, e => e.Contains("malformado"));
    }

    [Fact]
    public void ValidarXml_NfceSemChave_Rejeita()
    {
        var xml = """
            <DocumentoFiscalSimulado tipo="NFCe">
              <Emitente><Cnpj>11222333000181</Cnpj></Emitente>
              <Itens><Item><Descricao>X</Descricao></Item></Itens>
              <Valores><ValorTotal>10.00</ValorTotal></Valores>
            </DocumentoFiscalSimulado>
            """;
        var resultado = XmlFiscal.Validar(xml);
        Assert.False(resultado.Valido);
        Assert.Contains(resultado.Erros, e => e.Contains("ChaveAcesso"));
    }

    [Fact]
    public void Simulador_Nfce_GeraChave44DigitosComDvCorreto()
    {
        var simulador = new SimuladorAutorizacao();
        var resultado = simulador.Autorizar(TestData.NfceValida());

        Assert.NotNull(resultado.ChaveAcesso);
        Assert.Equal(44, resultado.ChaveAcesso!.Length);
        Assert.All(resultado.ChaveAcesso, c => Assert.True(char.IsDigit(c)));
        // modelo 65 (NFCe) nas posições 21-22 da chave
        Assert.Equal("65", resultado.ChaveAcesso.Substring(20, 2));
        var dvEsperado = SimuladorAutorizacao
            .CalcularDigitoVerificador(resultado.ChaveAcesso[..43]);
        Assert.Equal(dvEsperado, resultado.ChaveAcesso[43] - '0');
    }

    [Fact]
    public void Simulador_NumerosSequenciais()
    {
        var simulador = new SimuladorAutorizacao();
        var a = simulador.Autorizar(TestData.NfseValida());
        var b = simulador.Autorizar(TestData.NfseValida());
        Assert.NotEqual(a.Numero, b.Numero);
        Assert.Null(a.ChaveAcesso); // NFSe não tem chave de 44 dígitos
    }
}
