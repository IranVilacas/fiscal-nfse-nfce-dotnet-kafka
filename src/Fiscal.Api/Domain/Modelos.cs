namespace Fiscal.Api.Domain;

/// <summary>Tipos de documento suportados pela simulação.</summary>
public enum TipoDocumento
{
    NFSe,
    NFCe
}

/// <summary>Item de serviço (NFSe) ou de produto (NFCe).</summary>
public record ItemDocumentoRequest(
    string Descricao,
    decimal Quantidade,
    decimal ValorUnitario,
    string? Ncm = null,
    string? Cfop = null);

/// <summary>
/// Payload de emissão simulada. Os campos específicos de cada tipo
/// (município/código de serviço para NFSe, NCM/CFOP para NFCe) são
/// validados conforme o tipo informado.
/// </summary>
public record EmitirDocumentoRequest(
    TipoDocumento Tipo,
    string EmitenteCnpj,
    string? DestinatarioDocumento,
    string? MunicipioIbge,
    string? CodigoServico,
    decimal AliquotaPercentual,
    decimal Desconto,
    decimal ValorTotalInformado,
    DateTimeOffset DataEmissao,
    List<ItemDocumentoRequest> Itens,
    string? IdempotencyKey = null);

public record DocumentoResponse(
    Guid Id,
    string Tipo,
    string Status,
    string? Numero,
    string? ChaveAcesso,
    string? Protocolo,
    decimal ValorTotal,
    decimal ValorImposto,
    string Xml,
    DateTimeOffset CriadoEm,
    bool Duplicado);

public record ValidacaoResponse(
    bool Valido,
    List<string> Erros,
    decimal ValorCalculado,
    decimal ValorImposto);

public record ValidarXmlRequest(string Xml);

public record ValidacaoXmlResponse(bool Valido, List<string> Erros, string? Tipo);

/// <summary>Documento persistido (SQL Server ou InMemory em dev/testes).</summary>
public class DocumentoFiscal
{
    public Guid Id { get; set; }
    public TipoDocumento Tipo { get; set; }
    public string EmitenteCnpj { get; set; } = "";
    public string? DestinatarioDocumento { get; set; }
    public string Status { get; set; } = "";
    public string? Numero { get; set; }
    public string? ChaveAcesso { get; set; }
    public string? Protocolo { get; set; }
    public decimal ValorTotal { get; set; }
    public decimal ValorImposto { get; set; }
    public string Xml { get; set; } = "";
    public string PayloadJson { get; set; } = "";
    public string IdempotencyKey { get; set; } = "";
    public DateTimeOffset DataEmissao { get; set; }
    public DateTimeOffset CriadoEm { get; set; }
}

/// <summary>
/// Mensagem da tabela outbox: gravada na mesma transação do documento e
/// publicada no Kafka depois, pelo dispatcher. Garante que nenhum evento
/// se perca se o broker estiver fora do ar no momento da emissão.
/// </summary>
public class OutboxMessage
{
    public Guid Id { get; set; }
    public Guid DocumentoId { get; set; }
    public string Topic { get; set; } = "";
    public string Key { get; set; } = "";
    public string EventType { get; set; } = "";
    public string Payload { get; set; } = "";
    public DateTimeOffset CriadoEm { get; set; }
    public DateTimeOffset? PublicadoEm { get; set; }
    public int Tentativas { get; set; }
    public string? UltimoErro { get; set; }
}
