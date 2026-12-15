using Fiscal.Api.Infrastructure;
using Fiscal.Api.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Fiscal.Tests;

public class DocumentoServiceTests
{
    private static DocumentoService NovoServico(FiscalDbContext db) =>
        new(db, new SimuladorAutorizacao(), TestData.KafkaOptionsPadrao());

    [Fact]
    public async Task Emitir_NfseValida_PersisteDocumentoEOutbox()
    {
        await using var db = TestData.NovoDb();
        var service = NovoServico(db);

        var resultado = await service.EmitirAsync(TestData.NfseValida());

        Assert.Empty(resultado.Erros);
        Assert.NotNull(resultado.Documento);
        Assert.Equal("AutorizadoSimulado", resultado.Documento!.Status);
        Assert.Equal(1500.00m, resultado.Documento.ValorTotal);
        Assert.Equal(75.00m, resultado.Documento.ValorImposto); // ISS 5%

        Assert.Equal(1, await db.Documentos.CountAsync());
        var outbox = await db.Outbox.SingleAsync();
        Assert.Equal("fiscal.documentos.emitidos", outbox.Topic);
        Assert.Equal("11222333000181", outbox.Key); // chave = CNPJ emitente
        Assert.Null(outbox.PublicadoEm);
        Assert.Contains("documento.fiscal.emitido.simulado", outbox.Payload);
    }

    [Fact]
    public async Task Emitir_Invalido_NaoPersisteNada()
    {
        await using var db = TestData.NovoDb();
        var service = NovoServico(db);
        var req = TestData.NfseValida() with { EmitenteCnpj = "123" };

        var resultado = await service.EmitirAsync(req);

        Assert.Null(resultado.Documento);
        Assert.NotEmpty(resultado.Erros);
        Assert.Equal(0, await db.Documentos.CountAsync());
        Assert.Equal(0, await db.Outbox.CountAsync());
    }

    [Fact]
    public async Task Emitir_MesmaIdempotencyKey_RetornaDuplicadoSemNovoEvento()
    {
        await using var db = TestData.NovoDb();
        var service = NovoServico(db);
        var req = TestData.NfceValida(idempotencyKey: "pedido-123");

        var primeiro = await service.EmitirAsync(req);
        var segundo = await service.EmitirAsync(req);

        Assert.False(primeiro.Documento!.Duplicado);
        Assert.True(segundo.Documento!.Duplicado);
        Assert.Equal(primeiro.Documento.Id, segundo.Documento.Id);
        Assert.Equal(1, await db.Documentos.CountAsync());
        Assert.Equal(1, await db.Outbox.CountAsync());
    }
}
