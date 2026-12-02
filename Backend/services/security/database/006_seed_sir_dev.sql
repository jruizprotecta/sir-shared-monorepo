-- =============================================================================
-- Seed SIR - ambiente DEV
-- BD: seguridad SQL Server (ConnectionStrings:SecurityDb)
-- Requiere: 005_create_api_client_scope.sql y las tablas y procedimientos base de seguridad.
--
-- Registra:
--   1. Canal   CORE             (dbo.API_CHANNEL)
--   2. Cliente sir-dev-client   (dbo.API_CLIENT)
--   3. Secreto, solo salt + hash (dbo.API_CLIENT_SECRET vía sp_create_api_client_secret)
--   4. Permisos                 (dbo.API_CLIENT_SCOPE)
--
-- ANTES DE EJECUTAR: generar el secreto y reemplazar el bloque 3 con la salida de
--   dotnet run --project services/security/Api/SIR.Security.Api.csproj -- hash-secret
-- El secreto en claro NO se versiona: se entrega por canal seguro al equipo consumidor.
-- Reemplazar <USUARIO> y <CONTACTO> por los datos del responsable. Script idempotente.
-- =============================================================================

SET NOCOUNT ON;

-- 1. Canal ---------------------------------------------------------------------
IF NOT EXISTS (SELECT 1 FROM dbo.API_CHANNEL WHERE CHANNEL_ID = 'CORE')
    INSERT INTO dbo.API_CHANNEL
        (CHANNEL_ID, CHANNEL_NAME, DESCRIPTION, CHANNEL_TYPE, OWNER_AREA, TECHNICAL_CONTACT, ENABLED, CREATED_BY)
    VALUES
        ('CORE', 'Core', 'Frontend SIR y sistemas core internos', 'INTERNAL', 'SIR', '<CONTACTO>', 1, '<USUARIO>');

-- 2. Cliente DEV ---------------------------------------------------------------
IF NOT EXISTS (SELECT 1 FROM dbo.API_CLIENT WHERE CLIENT_ID = 'sir-dev-client')
    INSERT INTO dbo.API_CLIENT
        (CLIENT_ID, CLIENT_NAME, DESCRIPTION, CHANNEL_ID, ACCESS_TOKEN_TTL_MIN, ALLOWED_IPS, ENABLED, CREATED_BY)
    VALUES
        ('sir-dev-client', 'SIR (DEV)', 'Cliente de máquina de SIR - ambiente DEV', 'CORE', 30, NULL, 1, '<USUARIO>');
GO

-- 3. Secreto DEV (reemplazar hash, salt y hint con la salida de hash-secret) -------
IF NOT EXISTS (SELECT 1 FROM dbo.API_CLIENT_SECRET WHERE CLIENT_ID = 'sir-dev-client' AND REVOKED_AT IS NULL)
BEGIN
    DECLARE @secret_id BIGINT, @status INT;
    DECLARE @hint CHAR(4) = 'XXXX';                                                             -- <HINT>

    IF @hint = 'XXXX'
    BEGIN
        RAISERROR('Reemplace @hint, @secret_hash y @secret_salt con la salida de hash-secret antes de ejecutar.', 16, 1);
        RETURN;
    END

    EXEC dbo.sp_create_api_client_secret
         @client_id       = 'sir-dev-client',
         @secret_hash     = 0x0000000000000000000000000000000000000000000000000000000000000000, -- <HASH>
         @secret_salt     = 0x00000000000000000000000000000000,                                 -- <SALT>
         @hash_iterations = 600000,
         @secret_hint     = @hint,
         @expires_at      = NULL,
         @created_by      = '<USUARIO>',
         @secret_id       = @secret_id OUTPUT,
         @status          = @status    OUTPUT;

    -- 0 = OK | -1 cliente no existe | -2 ya hay 2 vigentes | -3 datos inválidos
    SELECT @status AS STATUS, @secret_id AS SECRET_ID;
END
GO

-- 4. Permisos de las APIs ---------------------------------------------------------
-- Agregar aquí el permiso de cada operación nueva (<acción>:<recurso>).
INSERT INTO dbo.API_CLIENT_SCOPE (CLIENT_ID, SCOPE, CREATED_BY)
SELECT 'sir-dev-client', v.SCOPE, '<USUARIO>'
FROM (VALUES
    ('read:study-certificates'),
    ('write:study-certificates')
) v (SCOPE)
WHERE NOT EXISTS (SELECT 1 FROM dbo.API_CLIENT_SCOPE s WHERE s.CLIENT_ID = 'sir-dev-client' AND s.SCOPE = v.SCOPE);
GO

-- Verificación ------------------------------------------------------------------
EXEC dbo.sp_get_api_client_auth   @client_id = 'sir-dev-client';
EXEC dbo.sp_get_api_client_scopes @client_id = 'sir-dev-client';
