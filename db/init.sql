-- Schema de referência para SQL Server.
-- A API cria as tabelas via EF Core (EnsureCreated) no modo demo;
-- em produção, o caminho recomendado é gerar migrations do EF Core
-- (dotnet ef migrations add Inicial) e aplicá-las no deploy.
-- Este script serve para inspeção/criação manual equivalente.

IF DB_ID('FiscalDb') IS NULL
    CREATE DATABASE FiscalDb;
GO
USE FiscalDb;
GO

IF OBJECT_ID('dbo.DocumentosFiscais') IS NULL
CREATE TABLE dbo.DocumentosFiscais (
    Id                  UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    Tipo                NVARCHAR(10)     NOT NULL,  -- NFSe | NFCe
    EmitenteCnpj        NVARCHAR(14)     NOT NULL,
    DestinatarioDocumento NVARCHAR(14)   NULL,
    Status              NVARCHAR(30)     NOT NULL,
    Numero              NVARCHAR(MAX)    NULL,
    ChaveAcesso         NVARCHAR(44)     NULL,      -- NFCe: 44 dígitos
    Protocolo           NVARCHAR(MAX)    NULL,
    ValorTotal          DECIMAL(18,2)    NOT NULL,
    ValorImposto        DECIMAL(18,2)    NOT NULL,
    Xml                 NVARCHAR(MAX)    NOT NULL,
    PayloadJson         NVARCHAR(MAX)    NOT NULL,
    IdempotencyKey      NVARCHAR(100)    NOT NULL,
    DataEmissao         DATETIMEOFFSET   NOT NULL,
    CriadoEm            DATETIMEOFFSET   NOT NULL
);
GO

CREATE UNIQUE INDEX IX_DocumentosFiscais_IdempotencyKey
    ON dbo.DocumentosFiscais (IdempotencyKey);
CREATE INDEX IX_DocumentosFiscais_Emitente_CriadoEm
    ON dbo.DocumentosFiscais (EmitenteCnpj, CriadoEm);
GO

IF OBJECT_ID('dbo.OutboxMessages') IS NULL
CREATE TABLE dbo.OutboxMessages (
    Id           UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    DocumentoId  UNIQUEIDENTIFIER NOT NULL,
    Topic        NVARCHAR(200)    NOT NULL,
    [Key]        NVARCHAR(100)    NOT NULL,
    EventType    NVARCHAR(100)    NOT NULL,
    Payload      NVARCHAR(MAX)    NOT NULL,
    CriadoEm     DATETIMEOFFSET   NOT NULL,
    PublicadoEm  DATETIMEOFFSET   NULL,  -- NULL = pendente
    Tentativas   INT              NOT NULL DEFAULT 0,
    UltimoErro   NVARCHAR(MAX)    NULL
);
GO

CREATE INDEX IX_OutboxMessages_Pendentes
    ON dbo.OutboxMessages (PublicadoEm, CriadoEm);
GO
