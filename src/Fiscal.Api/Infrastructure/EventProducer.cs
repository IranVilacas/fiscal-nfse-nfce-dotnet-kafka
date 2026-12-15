using System.Collections.Concurrent;
using System.Text;
using Confluent.Kafka;
using Microsoft.Extensions.Options;

namespace Fiscal.Api.Infrastructure;

public class KafkaOptions
{
    public bool Enabled { get; set; }
    public string BootstrapServers { get; set; } = "localhost:9092";
    public string Topic { get; set; } = "fiscal.documentos.emitidos";
    public string ClientId { get; set; } = "fiscal-api";
}

/// <summary>
/// Abstração do produtor de eventos. Em produção/compose usa Kafka
/// (Confluent.Kafka); em dev/testes, uma implementação em memória —
/// o restante do sistema (outbox, serviço) não muda.
/// </summary>
public interface IEventProducer
{
    Task PublishAsync(string topic, string key, string payload,
        IReadOnlyDictionary<string, string> headers, CancellationToken ct = default);
}

/// <summary>Produtor Kafka com acks=all e idempotência do produtor ligadas.</summary>
public class KafkaEventProducer : IEventProducer, IDisposable
{
    private readonly IProducer<string, string> _producer;
    private readonly ILogger<KafkaEventProducer> _logger;

    public KafkaEventProducer(IOptions<KafkaOptions> options,
        ILogger<KafkaEventProducer> logger)
    {
        _logger = logger;
        var config = new ProducerConfig
        {
            BootstrapServers = options.Value.BootstrapServers,
            ClientId = options.Value.ClientId,
            Acks = Acks.All,
            EnableIdempotence = true,
            MessageTimeoutMs = 10_000
        };
        _producer = new ProducerBuilder<string, string>(config).Build();
    }

    public async Task PublishAsync(string topic, string key, string payload,
        IReadOnlyDictionary<string, string> headers, CancellationToken ct = default)
    {
        var message = new Message<string, string>
        {
            Key = key,
            Value = payload,
            Headers = new Headers()
        };
        foreach (var (nome, valor) in headers)
            message.Headers.Add(nome, Encoding.UTF8.GetBytes(valor));

        var result = await _producer.ProduceAsync(topic, message, ct);
        _logger.LogInformation(
            "Evento publicado em {Topic}[{Partition}]@{Offset} key={Key}",
            result.Topic, result.Partition.Value, result.Offset.Value, key);
    }

    public void Dispose() => _producer.Dispose();
}

/// <summary>Produtor em memória para dev/testes (Kafka:Enabled=false).</summary>
public class InMemoryEventProducer : IEventProducer
{
    public record EventoPublicado(string Topic, string Key, string Payload,
        IReadOnlyDictionary<string, string> Headers);

    private readonly ConcurrentQueue<EventoPublicado> _eventos = new();
    private readonly ILogger<InMemoryEventProducer> _logger;

    public InMemoryEventProducer(ILogger<InMemoryEventProducer> logger) => _logger = logger;

    public IReadOnlyList<EventoPublicado> Eventos => _eventos.ToList();

    public Task PublishAsync(string topic, string key, string payload,
        IReadOnlyDictionary<string, string> headers, CancellationToken ct = default)
    {
        _eventos.Enqueue(new EventoPublicado(topic, key, payload, headers));
        _logger.LogInformation("[in-memory] Evento {Topic} key={Key}: {Payload}",
            topic, key, payload);
        return Task.CompletedTask;
    }
}
