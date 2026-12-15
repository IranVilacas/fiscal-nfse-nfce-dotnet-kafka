using Fiscal.Api.Domain;
using Fiscal.Api.Validation;
using Xunit;

namespace Fiscal.Tests;

public class ValidatorTests
{
    [Theory]
    [InlineData("11.222.333/0001-81", true)]
    [InlineData("11222333000181", true)]
    [InlineData("11.222.333/0001-82", false)] // DV errado
    [InlineData("11.111.111/1111-11", false)] // dígitos repetidos
    [InlineData("123", false)]
    public void Cnpj_ValidaDigitoVerificador(string cnpj, bool esperado) =>
        Assert.Equal(esperado, DocumentoFiscalValidator.CnpjValido(cnpj));

    [Theory]
    [InlineData("529.982.247-25", true)]
    [InlineData("529.982.247-24", false)]
    [InlineData("111.111.111-11", false)]
    public void Cpf_ValidaDigitoVerificador(string cpf, bool esperado) =>
        Assert.Equal(esperado, DocumentoFiscalValidator.CpfValido(cpf));

    [Fact]
    public void NfseValida_SemErros()
    {
        var erros = DocumentoFiscalValidator.Validar(TestData.NfseValida());
        Assert.Empty(erros);
    }

    [Fact]
    public void NfceValida_SemErros()
    {
        var erros = DocumentoFiscalValidator.Validar(TestData.NfceValida());
        Assert.Empty(erros);
    }

    [Fact]
    public void TotalDivergente_GeraErro()
    {
        var req = TestData.NfseValida() with { ValorTotalInformado = 999m };
        var erros = DocumentoFiscalValidator.Validar(req);
        Assert.Contains(erros, e => e.Contains("ValorTotalInformado"));
    }

    [Fact]
    public void NfseSemCodigoServico_GeraErro()
    {
        var req = TestData.NfseValida() with { CodigoServico = null };
        var erros = DocumentoFiscalValidator.Validar(req);
        Assert.Contains(erros, e => e.Contains("CodigoServico"));
    }

    [Fact]
    public void NfseAliquotaIssAcimaDe5_GeraErro()
    {
        var req = TestData.NfseValida() with { AliquotaPercentual = 7m };
        var erros = DocumentoFiscalValidator.Validar(req);
        Assert.Contains(erros, e => e.Contains("ISS"));
    }

    [Fact]
    public void NfceSemNcmECfop_GeraErros()
    {
        var req = TestData.NfceValida() with
        {
            Itens = new List<ItemDocumentoRequest> { new("Produto", 2m, 50m) }
        };
        var erros = DocumentoFiscalValidator.Validar(req);
        Assert.Contains(erros, e => e.Contains("Ncm"));
        Assert.Contains(erros, e => e.Contains("Cfop"));
    }

    [Fact]
    public void DataEmissaoFutura_GeraErro()
    {
        var req = TestData.NfseValida() with
        {
            DataEmissao = DateTimeOffset.UtcNow.AddDays(1)
        };
        var erros = DocumentoFiscalValidator.Validar(req);
        Assert.Contains(erros, e => e.Contains("futuro"));
    }

    [Fact]
    public void Calcular_AplicaDescontoEImposto()
    {
        var (subtotal, total, imposto) =
            DocumentoFiscalValidator.Calcular(TestData.NfceValida());
        Assert.Equal(100.00m, subtotal);
        Assert.Equal(95.00m, total);
        Assert.Equal(17.10m, imposto); // 18% de 95
    }
}
