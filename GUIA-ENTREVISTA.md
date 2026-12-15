# Guia de entrevista — Fiscal NFSe/NFCe .NET + Kafka

Como apresentar este projeto sem inventar experiência: ele é um
**estudo** dos temas de sustentação fiscal (NFSe/NFCe) e mensageria
(Kafka), não um sistema que rodou em produção.

## Pitch de 30 segundos

"Montei uma API em C#/.NET 8 que simula emissão de NFSe e NFCe:
valida o payload (CNPJ/CPF com DV, totais recalculados, campos de
cada tipo de documento), gera o XML, grava no SQL Server via EF Core
e publica o evento no Kafka usando o padrão outbox — documento e
evento na mesma transação, com um serviço em background drenando a
outbox e contando tentativas. Tem testes xUnit, docker-compose com
Kafka e SQL Server e CI no GitHub Actions. É simulação: não fala com
prefeitura/SEFAZ nem usa layout oficial."

## Perguntas prováveis e respostas honestas

- **Por que outbox em vez de publicar direto no Kafka?**
  Publicar direto cria o problema do dual-write: se grava no banco e
  o Kafka cai, o evento se perde; se publica e o banco falha, sai
  evento de documento inexistente. A outbox grava os dois na mesma
  transação e publica depois, com retry.
- **Como evita documento duplicado em retry do cliente?**
  `idempotencyKey` com índice único; reenvio retorna o documento já
  emitido (200) sem gerar novo evento.
- **Por que a chave da mensagem Kafka é o CNPJ?**
  Ordenação por partição: eventos do mesmo emitente ficam na mesma
  partição e em ordem.
- **O que falta para ser real?**
  Layout XML oficial + assinatura com certificado A1, integração com
  prefeitura (NFSe) e SEFAZ (NFCe, incl. contingência), migrations em
  vez de EnsureCreated, DLQ na outbox, autenticação e observabilidade.
- **Como testou sem Kafka/SQL Server?**
  Abstrações: `IEventProducer` com implementação em memória/fake e EF
  Core InMemory nos testes; o compose sobe a stack real para testar
  ponta a ponta.

## O que NÃO dizer

- Não afirmar que emitiu nota real, que integrou com prefeitura/SEFAZ
  ou que trabalhou com Kafka/SQL Server em produção por causa deste
  projeto. O correto: "estudei e implementei uma simulação".
