using System.Text.Json.Serialization;
using Fiscal.Api.Domain;
using Fiscal.Api.Infrastructure;
using Fiscal.Api.Services;
using Fiscal.Api.Validation;
using Fiscal.Api.Xml;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

// JSON: enums como texto ("NFSe"/"NFCe") nos payloads.
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Banco: SQL Server quando Database:Provider=SqlServer (compose/produção);
// InMemory caso contrário (dev local e testes, sem dependência externa).
var databaseProvider = builder.Configuration["Database:Provider"] ?? "InMemory";
builder.Services.AddDbContext<FiscalDbContext>(options =>
{
    if (string.Equals(databaseProvider, "SqlServer", StringComparison.OrdinalIgnoreCase))
    {
        var connectionString = builder.Configuration.GetConnectionString("SqlServer")
            ?? throw new InvalidOperationException(
                "ConnectionStrings:SqlServer não configurada.");
        options.UseSqlServer(connectionString);
    }
    else
    {
        options.UseInMemoryDatabase("fiscal-dev");
    }
});

// Kafka: produtor real quando Kafka:Enabled=true; em memória caso contrário.
builder.Services.Configure<KafkaOptions>(builder.Configuration.GetSection("Kafka"));
builder.Services.Configure<OutboxOptions>(builder.Configuration.GetSection("Outbox"));
var kafkaEnabled = builder.Configuration.GetValue<bool>("Kafka:Enabled");
if (kafkaEnabled)
    builder.Services.AddSingleton<IEventProducer, KafkaEventProducer>();
else
    builder.Services.AddSingleton<IEventProducer, InMemoryEventProducer>();

builder.Services.AddSingleton<SimuladorAutorizacao>();
builder.Services.AddScoped<DocumentoService>();
builder.Services.AddScoped<OutboxPublisher>();
if (builder.Configuration.GetValue("Outbox:Enabled", true))
    builder.Services.AddHostedService<OutboxDispatcher>();

var app = builder.Build();

// Demo/dev: cria o schema se não existir. Em produção, usar migrations
// do EF Core (dotnet ef migrations add) em vez de EnsureCreated.
if (builder.Configuration.GetValue("Database:EnsureCreated", true))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<FiscalDbContext>();
    db.Database.EnsureCreated();
}

app.UseSwagger();
app.UseSwaggerUI();

app.MapGet("/health", (IOptions<KafkaOptions> kafka) => Results.Ok(new
{
    status = "ok",
    databaseProvider,
    kafkaEnabled = kafka.Value.Enabled,
    kafkaTopic = kafka.Value.Topic,
    simulacao = true
}));

app.MapPost("/api/documentos/nfse", async (EmitirDocumentoRequest req,
    DocumentoService service, CancellationToken ct) =>
    await Emitir(req with { Tipo = TipoDocumento.NFSe }, service, ct));

app.MapPost("/api/documentos/nfce", async (EmitirDocumentoRequest req,
    DocumentoService service, CancellationToken ct) =>
    await Emitir(req with { Tipo = TipoDocumento.NFCe }, service, ct));

static async Task<IResult> Emitir(EmitirDocumentoRequest req,
    DocumentoService service, CancellationToken ct)
{
    var resultado = await service.EmitirAsync(req, ct);
    if (resultado.Documento is null)
        return Results.UnprocessableEntity(new { erros = resultado.Erros });
    return resultado.Documento.Duplicado
        ? Results.Ok(resultado.Documento)
        : Results.Created($"/api/documentos/{resultado.Documento.Id}", resultado.Documento);
}

// Dry-run: valida o JSON e devolve os totais calculados, sem persistir.
app.MapPost("/api/documentos/validar", (EmitirDocumentoRequest req) =>
{
    var erros = DocumentoFiscalValidator.Validar(req);
    var (_, total, imposto) = DocumentoFiscalValidator.Calcular(req);
    return Results.Ok(new ValidacaoResponse(erros.Count == 0, erros, total, imposto));
});

// Valida um XML (bem-formado + campos mínimos da simulação).
app.MapPost("/api/documentos/validar-xml", (ValidarXmlRequest req) =>
    Results.Ok(XmlFiscal.Validar(req.Xml ?? "")));

app.MapGet("/api/documentos/{id:guid}", async (Guid id,
    DocumentoService service, CancellationToken ct) =>
{
    var doc = await service.ObterAsync(id, ct);
    return doc is null ? Results.NotFound() : Results.Ok(doc);
});

app.MapGet("/api/documentos", async (int? limite,
    DocumentoService service, CancellationToken ct) =>
    Results.Ok(await service.ListarAsync(limite ?? 50, ct)));

app.MapGet("/api/outbox/pendentes", async (DocumentoService service,
    CancellationToken ct) => Results.Ok(new
{
    pendentes = await service.ContarOutboxPendentesAsync(ct)
}));

app.Run();

// Permite WebApplicationFactory nos testes de integração, se desejado.
public partial class Program { }
