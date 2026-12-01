-- =============================================================================
-- SIR.Security - Permisos (scopes) por cliente de máquina
-- BD: seguridad SQL Server (ConnectionStrings:SecurityDb)
-- Requiere las tablas API_CHANNEL, API_CLIENT y API_CLIENT_SECRET y los procedimientos
-- sp_validate_api_channel, sp_get_api_client_auth, sp_register_api_client_auth y sp_create_api_client_secret.
--
-- No modifica tablas ni procedimientos existentes. Script idempotente.
-- =============================================================================

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'API_CLIENT_SCOPE' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.API_CLIENT_SCOPE
    (
        CLIENT_ID   VARCHAR(50)     NOT NULL,
        SCOPE       VARCHAR(100)    NOT NULL,   -- <acción>:<recurso>, por ejemplo read:study-certificates
        CREATED_AT  DATETIME2(0)    NOT NULL CONSTRAINT DF_API_CLIENT_SCOPE_CREATED_AT DEFAULT (SYSUTCDATETIME()),
        CREATED_BY  VARCHAR(50)     NOT NULL,
        CONSTRAINT PK_API_CLIENT_SCOPE PRIMARY KEY CLUSTERED (CLIENT_ID, SCOPE),
        CONSTRAINT FK_API_CLIENT_SCOPE_CLIENT FOREIGN KEY (CLIENT_ID) REFERENCES dbo.API_CLIENT (CLIENT_ID),
        CONSTRAINT CK_API_CLIENT_SCOPE_FORMAT CHECK (SCOPE LIKE '%_:_%' AND SCOPE NOT LIKE '% %')
    );
END
GO

-- -----------------------------------------------------------------------------
-- sp_get_api_client_scopes: permisos del cliente (viajan en el claim "scope" del token).
-- Cliente inexistente o sin permisos: result set vacío.
-- -----------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.sp_get_api_client_scopes
    @client_id VARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT s.SCOPE
    FROM dbo.API_CLIENT_SCOPE s
    WHERE s.CLIENT_ID = @client_id
    ORDER BY s.SCOPE;
END
GO
