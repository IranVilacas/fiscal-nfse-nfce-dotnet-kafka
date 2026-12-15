using System.Text.Json;
using System.Text.Json.Serialization;
using Fiscal.Api.Domain;
using Fiscal.Api.Infrastructure;
using Fiscal.Api.Validation;
using Fiscal.Api.Xml;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Fiscal.Api.Services;

/// <summary>
/// Caso de uso central: validar -> autorizar (simulado) -> gravar
/// documento + evento outbox na mesma transação. A publicação no
/// Kafka acontece depois, pelo dispatcher da outbox.
/// </summary>
public class DocumentoService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly FiscalDbContext _db;
    private readonly SimuladorAutorizacao _simulador;
    private readonly KafkaOptions _kafka;

    public DocumentoService(FiscalDbContext db, SimuladorAutorizacao simulador,
        IOptions<KafkaOptions> kafka)
    {
        _db = db;
        _simulador = simulador;
        _kafka = kafka.Value;
    }

    public record Resultado(DocumentoResponse? Documento, List<string> Erros);

    public async Task<Resultado> EmitirAsync(EmitirDocumentoRequest req,
        CancellationToken ct = default)
    {
        var erros = DocumentoFiscalValidator.Validar(req);
        if (erros.Count > 0)
            return new Resultado(null, erros);

        var idempotencyKey = string.IsNullOrWhiteSpace(req.IdempotencyKey)
            ? Guid.NewGuid().ToString("N")
            : req.IdempotencyKey.Trim();

        if (!string.IsNullOrWhiteSpace(req.IdempotencyKey))
        {
            var existente = await _db.Documentos
                .FirstOrDefaultAsync(d => d.IdempotencyKey == idempotencyKey, ct);
            if (existente is not null)
                return new Resultado(ParaResponse(existente, duplicado: true),
                    new List<string>());
        }

        var (_, valorTotal, valorImposto) = DocumentoFiscalValidator.Calcular(req);
        var autorizacao = _simulador.Autorizar(req);
        var xml = XmlFiscal.Gerar(req, autorizacao.Numero, autorizacao.ChaveAcesso,
            autorizacao.Protocolo, valorTotal, valorImposto);
        var agora = DateTimeOffset.UtcNow;

        var documento = new DocumentoFiscal
        {
            Id = Guid.NewGuid(),
            Tipo = req.Tipo,
            EmitenteCnpj = DocumentoFiscalValidator.SomenteDigitos(req.EmitenteCnpj),
            DestinatarioDocumento = req.DestinatarioDocumento is null
                ? null
                : DocumentoFiscalValidator.SomenteDigitos(req.DestinatarioDocumento),
            Status = "AutorizadoSimulado",
            Numero = autorizacao.Numero,
            ChaveAcesso = autorizacao.ChaveAcesso,
            Protocolo = autorizacao.Protocolo,
            ValorTotal = valorTotal,
            ValorImposto = valorImposto,
            Xml = xml,
            PayloadJson = JsonSerializer.Serialize(req, JsonOptions),
            IdempotencyKey = idempotencyKey,
            DataEmissao = req.DataEmissao,
            CriadoEm = agora
        };

        var evento = new
        {
            eventId = Guid.NewGuid(),
            eventType = "documento.fiscal.emitido.simulado",
            occurredAt = agora,
            documentoId = documento.Id,
            tipo = documento.Tipo.ToString(),
            emitenteCnpj = documento.EmitenteCnpj,
            numero = documento.Numero,
            chaveAcesso = documento.ChaveAcesso,
            valorTotal = documento.ValorTotal,
            valorImposto = documento.ValorImposto
        };

        _db.Documentos.Add(documento);
        _db.Outbox.Add(new OutboxMessage
        {
            Id = evento.eventId,
            DocumentoId = documento.Id,
            Topic = _kafka.Topic,
            // Chave por emitente: preserva ordem dos eventos do mesmo CNPJ
            // dentro da partição.
            Key = documento.EmitenteCnpj,
            EventType = evento.eventType,
            Payload = JsonSerializer.Serialize(evento, JsonOptions),
            CriadoEm = agora
        });

        // Um único SaveChanges = documento e outbox na mesma transação.
        await _db.SaveChangesAsync(ct);
        return new Resultado(ParaResponse(documento, duplicado: false), new List<string>());
    }

    public async Task<DocumentoResponse?> ObterAsync(Guid id, CancellationToken ct = default)
    {
        var doc = await _db.Documentos.FindAsync(new object[] { id }, ct);
        return doc is null ? null : ParaResponse(doc, duplicado: false);
    }

    public async Task<List<DocumentoResponse>> ListarAsync(int limite = 50,
        CancellationToken ct = default)
    {
        var docs = await _db.Documentos
            .OrderByDescending(d => d.CriadoEm)
            .Take(Math.Clamp(limite, 1, 200))
            .ToListAsync(ct);
        return docs.Select(d => ParaResponse(d, duplicado: false)).ToList();
    }

    public Task<int> ContarOutboxPendentesAsync(CancellationToken ct = default) =>
        _db.Outbox.CountAsync(m => m.PublicadoEm == null, ct);

    private static DocumentoResponse ParaResponse(DocumentoFiscal d, bool duplicado) =>
        new(d.Id, d.Tipo.ToString(), d.Status, d.Numero, d.ChaveAcesso, d.Protocolo,
            d.ValorTotal, d.ValorImposto, d.Xml, d.CriadoEm, duplicado);
}
