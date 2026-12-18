# Fiscal NFSe/NFCe — API .NET + Kafka (simulação)

[English version](README.en.md)

Projeto de estudo/portfólio em **C# / .NET 8** que simula o fluxo de
sustentação de um sistema fiscal: emissão de **NFSe** e **NFCe** com
validação de JSON/XML, persistência em **SQL Server** (EF Core) e
publicação de eventos no **Kafka** usando o padrão **Transactional
Outbox**.

> ⚠️ **É uma simulação educacional.** Não emite documento fiscal real,
> não fala com prefeitura nem SEFAZ, não usa certificado digital e o
> XML gerado é um layout simplificado de estudo — não é o layout
> oficial da NFSe nem o da NFCe. Números, protocolos e chaves gerados
> não têm validade fiscal.

## O que o projeto demonstra

- **API Minimal API (.NET 8)** com Swagger: emitir NFSe/NFCe, validar
  payload (dry-run), validar XML, consultar documentos e outbox.
- **Validação fiscal (regras de estudo)**: CNPJ/CPF com dígito
  verificador, totais recalculados (subtotal − desconto), ISS entre
  0–5% (NFSe), ICMS até 25% (NFCe), município IBGE (7 dígitos) e
  código de serviço (NFSe), NCM (8) e CFOP (4) por item (NFCe),
  data de emissão não futura.
- **XML**: geração com `XDocument` (escape automático) e validação de
  XML bem-formado + campos mínimos; chave de acesso NFCe simulada com
  44 dígitos e DV módulo 11 no formato estrutural real.
- **Idempotência**: reenvio com a mesma `idempotencyKey` retorna o
  documento existente sem duplicar registro nem evento (índice único).
- **Transactional Outbox**: documento e evento são gravados na mesma
  transação; um `BackgroundService` publica os pendentes no Kafka,
  com contador de tentativas e último erro — broker fora do ar não
  perde evento.
- **Kafka**: produtor real via `Confluent.Kafka` (`acks=all`,
  idempotência do produtor, headers `event-type`/`event-id`, chave =
  CNPJ do emitente) atrás de uma abstração (`IEventProducer`), com
  implementação em memória para dev/testes.
- **SQL Server + EF Core**: provider selecionável por configuração
  (`Database:Provider=SqlServer|InMemory`), schema em `db/init.sql`.
- **Testes xUnit**: validador, XML, chave de acesso, serviço de
  emissão (incl. idempotência) e publisher da outbox (sucesso e
  falha/recuperação do broker).
- **CI (GitHub Actions)**: restore/build/test .NET, validação dos
  exemplos em Python e `docker compose config`.

## Arquitetura

```
Cliente ──POST /api/documentos/nfse|nfce──▶ API .NET 8
                                              │ valida (JSON)
                                              │ autoriza (simulado)
                                              │ gera XML
                                              ▼
                                   SQL Server (EF Core)
                                   ├─ DocumentosFiscais
                                   └─ OutboxMessages  ◀─ mesma transação
                                              │
                                   OutboxDispatcher (BackgroundService)
                                              │ publica pendentes
                                              ▼
                                   Kafka: fiscal.documentos.emitidos
                                   (key = CNPJ do emitente)
```

## Como rodar

### Só a API (sem Docker, banco em memória, Kafka em memória)

```bash
dotnet run --project src/Fiscal.Api
# Swagger em http://localhost:5000/swagger (porta exibida no console)
```

### Stack completa (API + SQL Server + Kafka)

```bash
cp .env.example .env   # ajuste a senha do SQL Server
docker compose up --build
# API em http://localhost:8080/swagger
```

### Testes

```bash
dotnet test Fiscal.sln
python3 scripts/validar_exemplos.py   # regras espelhadas sobre examples/
```

## Exemplos de uso

Payloads em [`examples/nfse.json`](examples/nfse.json) e
[`examples/nfce.json`](examples/nfce.json) (ajuste `dataEmissao` para
uma data não futura) e XML em
[`examples/documento-simulado.xml`](examples/documento-simulado.xml).

```bash
curl -X POST http://localhost:8080/api/documentos/nfse \
  -H "Content-Type: application/json" \
  -d @examples/nfse.json

curl http://localhost:8080/api/outbox/pendentes
./scripts/smoke-test.sh http://localhost:8080
```

Endpoints:

| Método | Rota | Descrição |
|---|---|---|
| GET | `/health` | Status, provider de banco e Kafka |
| POST | `/api/documentos/nfse` | Emite NFSe simulada (201; 200 se duplicado; 422 se inválido) |
| POST | `/api/documentos/nfce` | Emite NFCe simulada |
| POST | `/api/documentos/validar` | Dry-run: valida JSON e devolve totais |
| POST | `/api/documentos/validar-xml` | Valida XML bem-formado + campos mínimos |
| GET | `/api/documentos/{id}` | Consulta documento |
| GET | `/api/documentos?limite=50` | Lista documentos recentes |
| GET | `/api/outbox/pendentes` | Quantidade de eventos aguardando publicação |

## Configuração

| Chave | Padrão | Descrição |
|---|---|---|
| `Database:Provider` | `InMemory` | `SqlServer` usa `ConnectionStrings:SqlServer` |
| `Database:EnsureCreated` | `true` | Demo: cria schema. Produção: migrations EF |
| `Kafka:Enabled` | `false` | `true` usa o produtor Kafka real |
| `Kafka:BootstrapServers` | `localhost:9092` | Broker(s) Kafka |
| `Kafka:Topic` | `fiscal.documentos.emitidos` | Tópico dos eventos |
| `Outbox:PollSeconds` / `Outbox:BatchSize` | `5` / `20` | Drenagem da outbox |

Variáveis de ambiente seguem o padrão do .NET (`Kafka__Enabled=true`,
`ConnectionStrings__SqlServer=...`), como no `docker-compose.yml`.

## Estrutura

```
src/Fiscal.Api/
  Domain/          modelos, entidades (documento + outbox)
  Validation/      regras fiscais de estudo (CNPJ/CPF, totais, NFSe/NFCe)
  Xml/             geração e validação do XML simplificado
  Infrastructure/  DbContext (SQL Server/InMemory) e produtor Kafka/memória
  Services/        emissão, simulador de autorização, dispatcher da outbox
tests/Fiscal.Tests/  testes xUnit
examples/          payloads JSON e XML de exemplo
db/init.sql        schema SQL Server de referência
scripts/           smoke test e validador de exemplos (Python)
```

## Limitações conhecidas (de propósito)

- Sem integração real com prefeitura/SEFAZ, sem certificado digital,
  sem layout XML oficial e sem contingência fiscal.
- Schema via `EnsureCreated` no modo demo; produção pediria migrations.
- Outbox sem dead-letter queue: após N tentativas, um sistema real
  moveria a mensagem para DLQ e alertaria a operação.
- Sem autenticação/autorização na API (foco no fluxo fiscal + eventos).

## Licença

Uso educacional/portfólio.

---
<!-- marca-iran-vilacas -->
### ✦ Marca do autor

<p align="center"><img src="https://raw.githubusercontent.com/IranVilacas/IranVilacas/main/assets/marca-iran.jpg" alt="Marca de Iran Vilacas" width="420"></p>

**Iran Vilacas** — Analista de Desenvolvimento Jr. | Sistemas de Informação  
[GitHub](https://github.com/IranVilacas) · [LinkedIn](https://www.linkedin.com/in/iran-vilacas-0ba99320a/) · Rio das Ostras/RJ, Brasil

> Construído com curiosidade, código e persistência. — **Iran Vilacas**
