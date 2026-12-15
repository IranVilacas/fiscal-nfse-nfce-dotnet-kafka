# Fiscal NFSe/NFCe — .NET API + Kafka (simulation)

[Versão em português](README.md)

Study/portfolio project in **C# / .NET 8** simulating the maintenance
flow of a Brazilian fiscal system: issuing **NFSe** (service invoice)
and **NFCe** (consumer e-invoice) with JSON/XML validation,
persistence in **SQL Server** (EF Core) and event publishing to
**Kafka** using the **Transactional Outbox** pattern.

> ⚠️ **Educational simulation only.** It does not issue real fiscal
> documents, does not talk to city halls or SEFAZ, uses no digital
> certificate, and the generated XML is a simplified study layout —
> not the official NFSe/NFCe layouts. Generated numbers, protocols
> and access keys have no fiscal validity.

## What it demonstrates

- **Minimal API (.NET 8)** with Swagger: issue NFSe/NFCe, dry-run
  validation, XML validation, document/outbox queries.
- **Fiscal validation (study rules)**: CNPJ/CPF check digits,
  recalculated totals (subtotal − discount), ISS 0–5% (NFSe), ICMS
  up to 25% (NFCe), IBGE municipality code and service code (NFSe),
  NCM/CFOP per item (NFCe), no future issue dates.
- **XML**: generation with `XDocument` (automatic escaping) and
  well-formedness + minimum-field validation; simulated NFCe access
  key with 44 digits and mod-11 check digit in the real structural
  format.
- **Idempotency**: resending with the same `idempotencyKey` returns
  the existing document without duplicating record or event.
- **Transactional Outbox**: document and event are stored in the same
  transaction; a `BackgroundService` publishes pending events to
  Kafka with attempt counter and last error — a broker outage does
  not lose events.
- **Kafka**: real producer via `Confluent.Kafka` (`acks=all`,
  producer idempotence, `event-type`/`event-id` headers, key =
  issuer CNPJ) behind an `IEventProducer` abstraction, with an
  in-memory implementation for dev/tests.
- **SQL Server + EF Core**: provider selected by configuration
  (`Database:Provider=SqlServer|InMemory`), schema in `db/init.sql`.
- **xUnit tests**: validator, XML, access key, issuance service
  (incl. idempotency) and outbox publisher (success and
  broker-failure recovery).
- **CI (GitHub Actions)**: .NET restore/build/test, Python example
  validation and `docker compose config`.

## Run it

```bash
# API only (in-memory DB and Kafka)
dotnet run --project src/Fiscal.Api

# Full stack (API + SQL Server + Kafka)
cp .env.example .env
docker compose up --build   # API at http://localhost:8080/swagger

# Tests
dotnet test Fiscal.sln
python3 scripts/validar_exemplos.py
```

Sample payloads live in `examples/` (set `dataEmissao` to a
non-future date). See the [Portuguese README](README.md) for the
endpoint table, configuration keys and known limitations.

## License

Educational/portfolio use.
