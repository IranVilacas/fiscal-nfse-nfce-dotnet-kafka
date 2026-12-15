using Fiscal.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Fiscal.Api.Services;

public class OutboxOptions
{
    public bool Enabled { get; set; } = true;
    public int PollSeconds { get; set; } = 5;
    public int BatchSize { get; set; } = 20;
}

/// <summary>
/// Publica as mensagens pendentes da outbox. Separado do BackgroundService
/// para poder ser testado diretamente (sem subir o host).
/// Falha de publicação não perde o evento: incrementa Tentativas,
/// guarda o erro e tenta de novo no próximo ciclo.
/// </summary>
public class OutboxPublisher
{
    private readonly FiscalDbContext _db;
    private readonly IEventProducer _producer;
    private readonly ILogger<OutboxPublisher> _logger;

    public OutboxPublisher(FiscalDbContext db, IEventProducer producer,
        ILogger<OutboxPublisher> logger)
    {
        _db = db;
        _producer = producer;
        _logger = logger;
    }

    public async Task<int> PublicarPendentesAsync(int batchSize = 20,
        CancellationToken ct = default)
    {
        var pendentes = await _db.Outbox
            .Where(m => m.PublicadoEm == null)
            .OrderBy(m => m.CriadoEm)
            .Take(batchSize)
            .ToListAsync(ct);

        var publicados = 0;
        foreach (var mensagem in pendentes)
        {
            try
            {
                await _producer.PublishAsync(mensagem.Topic, mensagem.Key,
                    mensagem.Payload,
                    new Dictionary<string, string>
                    {
                        ["event-type"] = mensagem.EventType,
                        ["event-id"] = mensagem.Id.ToString()
                    }, ct);
                mensagem.PublicadoEm = DateTimeOffset.UtcNow;
                publicados++;
            }
            catch (Exception ex)
            {
                mensagem.Tentativas++;
                mensagem.UltimoErro = ex.Message;
                _logger.LogWarning(ex,
                    "Falha ao publicar outbox {Id} (tentativa {Tentativas})",
                    mensagem.Id, mensagem.Tentativas);
            }
            // Salva por mensagem: progresso parcial não se perde.
            await _db.SaveChangesAsync(ct);
        }

        return publicados;
    }
}

/// <summary>Loop em background que drena a outbox periodicamente.</summary>
public class OutboxDispatcher : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly OutboxOptions _options;
    private readonly ILogger<OutboxDispatcher> _logger;

    public OutboxDispatcher(IServiceScopeFactory scopes,
        Microsoft.Extensions.Options.IOptions<OutboxOptions> options,
        ILogger<OutboxDispatcher> logger)
    {
        _scopes = scopes;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Outbox dispatcher iniciado (poll a cada {Segundos}s)",
            _options.PollSeconds);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopes.CreateScope();
                var publisher = scope.ServiceProvider.GetRequiredService<OutboxPublisher>();
                await publisher.PublicarPendentesAsync(_options.BatchSize, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro no ciclo do outbox dispatcher");
            }

            await Task.Delay(TimeSpan.FromSeconds(Math.Max(1, _options.PollSeconds)),
                stoppingToken);
        }
    }
}
