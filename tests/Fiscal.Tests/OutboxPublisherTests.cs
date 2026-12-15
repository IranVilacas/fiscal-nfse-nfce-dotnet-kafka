using Fiscal.Api.Domain;
using Fiscal.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Fiscal.Tests;

public class OutboxPublisherTests
{
    private static OutboxMessage MensagemPendente() => new()
    {
        Id = Guid.NewGuid(),
        DocumentoId = Guid.NewGuid(),
        Topic = "fiscal.documentos.emitidos",
        Key = "11222333000181",
        EventType = "documento.fiscal.emitido.simulado",
        Payload = "{\"eventType\":\"documento.fiscal.emitido.simulado\"}",
        CriadoEm = DateTimeOffset.UtcNow
    };

    [Fact]
    public async Task PublicarPendentes_Sucesso_MarcaPublicado()
    {
        await using var db = TestData.NovoDb();
        db.Outbox.Add(MensagemPendente());
        await db.SaveChangesAsync();
        var producer = new FakeEventProducer();
        var publisher = new OutboxPublisher(db, producer,
            NullLogger<OutboxPublisher>.Instance);

        var publicados = await publisher.PublicarPendentesAsync();

        Assert.Equal(1, publicados);
        Assert.Single(producer.Publicados);
        var mensagem = await db.Outbox.SingleAsync();
        Assert.NotNull(mensagem.PublicadoEm);
        Assert.Equal(0, mensagem.Tentativas);
    }

    [Fact]
    public async Task PublicarPendentes_BrokerFora_MantemPendenteEContaTentativa()
    {
        await using var db = TestData.NovoDb();
        db.Outbox.Add(MensagemPendente());
        await db.SaveChangesAsync();
        var producer = new FakeEventProducer { DeveFalhar = true };
        var publisher = new OutboxPublisher(db, producer,
            NullLogger<OutboxPublisher>.Instance);

        var publicados = await publisher.PublicarPendentesAsync();

        Assert.Equal(0, publicados);
        var mensagem = await db.Outbox.SingleAsync();
        Assert.Null(mensagem.PublicadoEm); // não se perde: tenta de novo depois
        Assert.Equal(1, mensagem.Tentativas);
        Assert.Contains("broker indisponível", mensagem.UltimoErro);

        // Broker voltou: próximo ciclo publica.
        producer.DeveFalhar = false;
        Assert.Equal(1, await publisher.PublicarPendentesAsync());
        Assert.NotNull((await db.Outbox.SingleAsync()).PublicadoEm);
    }
}
