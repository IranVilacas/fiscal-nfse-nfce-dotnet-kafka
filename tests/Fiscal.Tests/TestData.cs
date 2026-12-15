using Fiscal.Api.Domain;
using Fiscal.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Fiscal.Tests;

/// <summary>Payloads válidos reutilizados pelos testes (CNPJ/CPF de exemplo
/// com DV correto, sem pertencer a ninguém).</summary>
public static class TestData
{
    public const string CnpjValido = "11.222.333/0001-81";
    public const string CpfValido = "529.982.247-25";

    public static EmitirDocumentoRequest NfseValida(string? idempotencyKey = null) => new(
        Tipo: TipoDocumento.NFSe,
        EmitenteCnpj: CnpjValido,
        DestinatarioDocumento: CpfValido,
        MunicipioIbge: "3304557",
        CodigoServico: "17.01",
        AliquotaPercentual: 5m,
        Desconto: 0m,
        ValorTotalInformado: 1500.00m,
        DataEmissao: DateTimeOffset.UtcNow,
        Itens: new List<ItemDocumentoRequest>
        {
            new("Consultoria de sustentação", 10m, 150.00m)
        },
        IdempotencyKey: idempotencyKey);

    public static EmitirDocumentoRequest NfceValida(string? idempotencyKey = null) => new(
        Tipo: TipoDocumento.NFCe,
        EmitenteCnpj: CnpjValido,
        DestinatarioDocumento: null,
        MunicipioIbge: null,
        CodigoServico: null,
        AliquotaPercentual: 18m,
        Desconto: 5.00m,
        ValorTotalInformado: 95.00m,
        DataEmissao: DateTimeOffset.UtcNow,
        Itens: new List<ItemDocumentoRequest>
        {
            new("Produto de exemplo", 2m, 50.00m, Ncm: "85171231", Cfop: "5102")
        },
        IdempotencyKey: idempotencyKey);

    public static FiscalDbContext NovoDb() =>
        new(new DbContextOptionsBuilder<FiscalDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options);

    public static IOptions<KafkaOptions> KafkaOptionsPadrao() =>
        Options.Create(new KafkaOptions { Topic = "fiscal.documentos.emitidos" });
}

/// <summary>Produtor fake: registra publicações ou falha sob demanda.</summary>
public class FakeEventProducer : IEventProducer
{
    public bool DeveFalhar { get; set; }
    public List<(string Topic, string Key, string Payload)> Publicados { get; } = new();

    public Task PublishAsync(string topic, string key, string payload,
        IReadOnlyDictionary<string, string> headers, CancellationToken ct = default)
    {
        if (DeveFalhar)
            throw new InvalidOperationException("broker indisponível (fake)");
        Publicados.Add((topic, key, payload));
        return Task.CompletedTask;
    }
}
