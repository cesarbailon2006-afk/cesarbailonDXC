-- =============================================================================
-- AddTriggersAuditoriaReglas.sql
-- -----------------------------------------------------------------------------
-- Triggers de auditoria a nivel BD para las 3 tablas de reglas.
--
-- PROBLEMA QUE RESUELVE:
--   El controller de la app nueva escribe en ReglasAuditoria al hacer
--   toggle/severidad/parametros/etc. Pero si un compañero usa un deployment
--   antiguo (sin esa logica), su UPDATE/INSERT/DELETE sobre las tablas de
--   reglas se aplica en BD pero NO deja rastro en ReglasAuditoria. Lo mismo
--   pasa con scripts SQL ad-hoc o cualquier otro cliente.
--
--   Estos triggers capturan TODO cambio sobre las tablas de reglas a nivel
--   de motor SQL Server, asi da igual quien lo origine.
--
-- DOBLE AUDITORIA EVITADA:
--   La app nueva ejecuta "SET CONTEXT_INFO 0xCC" antes de cada mutacion.
--   Estos triggers leen CONTEXT_INFO() y, si ven el marcador 0xCC, asumen
--   que la app ya escribio la fila de auditoria correspondiente y SALEN
--   sin duplicar. Las mutaciones externas no llevan ese marcador y se
--   capturan como ManagerName = '(externo o codigo antiguo)'.
--
-- DETECCION DE TIPO DE ACCION:
--   - INSERT puro -> 'CREAR'
--   - DELETE puro -> 'ELIMINAR'
--   - UPDATE: usa la funcion UPDATE(col) (que indica si la columna aparece
--     en la clausula SET) para distinguir TOGGLE/SEVERIDAD/PARAMETROS/
--     REORDENAR. Si el UPDATE no toca esos campos, se etiqueta 'ACTUALIZAR'.
--
-- TOLERANCIA A FALLOS:
--   El cuerpo del trigger va envuelto en TRY/CATCH. Si la insercion en
--   ReglasAuditoria fallara (ej. tabla bloqueada, espacio agotado), el
--   error se loguea via PRINT pero NO se propaga, asi la transaccion
--   original (toggle, edit, etc.) sigue adelante. La auditoria es
--   complemento, no debe bloquear cambios legitimos.
--
-- IDEMPOTENTE:
--   DROP IF EXISTS antes de cada CREATE TRIGGER. Re-ejecutable sin riesgo.
-- =============================================================================

-- -----------------------------------------------------------------------------
-- TRIGGER 1/3: ReglasValidacion -> 'GENERAL'
-- -----------------------------------------------------------------------------
IF OBJECT_ID(N'dbo.tr_ReglasValidacion_Audit', N'TR') IS NOT NULL
    DROP TRIGGER dbo.tr_ReglasValidacion_Audit;
GO

CREATE TRIGGER dbo.tr_ReglasValidacion_Audit
ON dbo.ReglasValidacion
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;

    -- Si la app nueva ya escribio la fila de auditoria (marcador 0xCC),
    -- no duplicamos. CONTEXT_INFO() devuelve BINARY(128) con padding 0x00.
    IF SUBSTRING(CONTEXT_INFO(), 1, 1) = 0xCC
        RETURN;

    BEGIN TRY
        DECLARE @Accion NVARCHAR(20);

        IF NOT EXISTS (SELECT 1 FROM deleted)
            SET @Accion = N'CREAR';
        ELSE IF NOT EXISTS (SELECT 1 FROM inserted)
            SET @Accion = N'ELIMINAR';
        ELSE IF UPDATE(Activa)
            SET @Accion = N'TOGGLE';
        ELSE IF UPDATE(Severidad)
            SET @Accion = N'SEVERIDAD';
        ELSE IF UPDATE(Parametro1) OR UPDATE(Parametro2)
            SET @Accion = N'PARAMETROS';
        ELSE IF UPDATE(Orden)
            SET @Accion = N'REORDENAR';
        ELSE
            SET @Accion = N'ACTUALIZAR';

        INSERT INTO dbo.ReglasAuditoria
            (TablaRegla, IdReglaOrigen, Codigo, Accion,
             ManagerID, ManagerName, ValoresAntes, ValoresDespues, RazonCambio)
        SELECT
            N'GENERAL',
            COALESCE(i.IdRegla, d.IdRegla),
            COALESCE(i.Codigo, d.Codigo),
            @Accion,
            NULL,
            N'(externo o codigo antiguo)',
            CASE WHEN d.IdRegla IS NOT NULL THEN
                (SELECT d.IdRegla, d.Codigo, d.Activa, d.Severidad, d.TipoValidacion,
                        d.Parametro1, d.Parametro2, d.Orden
                 FOR JSON PATH, WITHOUT_ARRAY_WRAPPER)
            END,
            CASE WHEN i.IdRegla IS NOT NULL THEN
                (SELECT i.IdRegla, i.Codigo, i.Activa, i.Severidad, i.TipoValidacion,
                        i.Parametro1, i.Parametro2, i.Orden
                 FOR JSON PATH, WITHOUT_ARRAY_WRAPPER)
            END,
            NULL
        FROM inserted i
        FULL OUTER JOIN deleted d ON i.IdRegla = d.IdRegla;
    END TRY
    BEGIN CATCH
        -- No propagamos: la auditoria nunca debe bloquear el cambio.
        PRINT N'[tr_ReglasValidacion_Audit] Fallo al registrar: ' + ERROR_MESSAGE();
    END CATCH;
END;
GO

-- -----------------------------------------------------------------------------
-- TRIGGER 2/3: ReglasCategoria -> 'CATEGORIA'
-- -----------------------------------------------------------------------------
IF OBJECT_ID(N'dbo.tr_ReglasCategoria_Audit', N'TR') IS NOT NULL
    DROP TRIGGER dbo.tr_ReglasCategoria_Audit;
GO

CREATE TRIGGER dbo.tr_ReglasCategoria_Audit
ON dbo.ReglasCategoria
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;

    IF SUBSTRING(CONTEXT_INFO(), 1, 1) = 0xCC
        RETURN;

    BEGIN TRY
        DECLARE @Accion NVARCHAR(20);

        IF NOT EXISTS (SELECT 1 FROM deleted)
            SET @Accion = N'CREAR';
        ELSE IF NOT EXISTS (SELECT 1 FROM inserted)
            SET @Accion = N'ELIMINAR';
        ELSE IF UPDATE(Activa)
            SET @Accion = N'TOGGLE';
        ELSE IF UPDATE(Severidad)
            SET @Accion = N'SEVERIDAD';
        ELSE IF UPDATE(Parametro1) OR UPDATE(Parametro2)
            SET @Accion = N'PARAMETROS';
        ELSE IF UPDATE(Orden)
            SET @Accion = N'REORDENAR';
        ELSE
            SET @Accion = N'ACTUALIZAR';

        INSERT INTO dbo.ReglasAuditoria
            (TablaRegla, IdReglaOrigen, Codigo, Accion,
             ManagerID, ManagerName, ValoresAntes, ValoresDespues, RazonCambio)
        SELECT
            N'CATEGORIA',
            COALESCE(i.IdReglaCategoria, d.IdReglaCategoria),
            COALESCE(i.Codigo, d.Codigo),
            @Accion,
            NULL,
            N'(externo o codigo antiguo)',
            CASE WHEN d.IdReglaCategoria IS NOT NULL THEN
                (SELECT d.IdReglaCategoria, d.Codigo, d.Activa, d.Severidad, d.TipoValidacion,
                        d.Categoria, d.Parametro1, d.Parametro2, d.Orden
                 FOR JSON PATH, WITHOUT_ARRAY_WRAPPER)
            END,
            CASE WHEN i.IdReglaCategoria IS NOT NULL THEN
                (SELECT i.IdReglaCategoria, i.Codigo, i.Activa, i.Severidad, i.TipoValidacion,
                        i.Categoria, i.Parametro1, i.Parametro2, i.Orden
                 FOR JSON PATH, WITHOUT_ARRAY_WRAPPER)
            END,
            NULL
        FROM inserted i
        FULL OUTER JOIN deleted d ON i.IdReglaCategoria = d.IdReglaCategoria;
    END TRY
    BEGIN CATCH
        PRINT N'[tr_ReglasCategoria_Audit] Fallo al registrar: ' + ERROR_MESSAGE();
    END CATCH;
END;
GO

-- -----------------------------------------------------------------------------
-- TRIGGER 3/3: ReglasComentario -> 'COMENTARIO'
-- -----------------------------------------------------------------------------
IF OBJECT_ID(N'dbo.tr_ReglasComentario_Audit', N'TR') IS NOT NULL
    DROP TRIGGER dbo.tr_ReglasComentario_Audit;
GO

CREATE TRIGGER dbo.tr_ReglasComentario_Audit
ON dbo.ReglasComentario
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;

    IF SUBSTRING(CONTEXT_INFO(), 1, 1) = 0xCC
        RETURN;

    BEGIN TRY
        DECLARE @Accion NVARCHAR(20);

        IF NOT EXISTS (SELECT 1 FROM deleted)
            SET @Accion = N'CREAR';
        ELSE IF NOT EXISTS (SELECT 1 FROM inserted)
            SET @Accion = N'ELIMINAR';
        ELSE IF UPDATE(Activa)
            SET @Accion = N'TOGGLE';
        ELSE IF UPDATE(Severidad)
            SET @Accion = N'SEVERIDAD';
        ELSE IF UPDATE(Parametro1) OR UPDATE(Parametro2)
            SET @Accion = N'PARAMETROS';
        ELSE IF UPDATE(Orden)
            SET @Accion = N'REORDENAR';
        ELSE
            SET @Accion = N'ACTUALIZAR';

        INSERT INTO dbo.ReglasAuditoria
            (TablaRegla, IdReglaOrigen, Codigo, Accion,
             ManagerID, ManagerName, ValoresAntes, ValoresDespues, RazonCambio)
        SELECT
            N'COMENTARIO',
            COALESCE(i.IdReglaComentario, d.IdReglaComentario),
            COALESCE(i.Codigo, d.Codigo),
            @Accion,
            NULL,
            N'(externo o codigo antiguo)',
            CASE WHEN d.IdReglaComentario IS NOT NULL THEN
                (SELECT d.IdReglaComentario, d.Codigo, d.Activa, d.Severidad, d.TipoValidacion,
                        d.Campo, d.Parametro1, d.Parametro2, d.Orden
                 FOR JSON PATH, WITHOUT_ARRAY_WRAPPER)
            END,
            CASE WHEN i.IdReglaComentario IS NOT NULL THEN
                (SELECT i.IdReglaComentario, i.Codigo, i.Activa, i.Severidad, i.TipoValidacion,
                        i.Campo, i.Parametro1, i.Parametro2, i.Orden
                 FOR JSON PATH, WITHOUT_ARRAY_WRAPPER)
            END,
            NULL
        FROM inserted i
        FULL OUTER JOIN deleted d ON i.IdReglaComentario = d.IdReglaComentario;
    END TRY
    BEGIN CATCH
        PRINT N'[tr_ReglasComentario_Audit] Fallo al registrar: ' + ERROR_MESSAGE();
    END CATCH;
END;
GO

-- -----------------------------------------------------------------------------
-- VERIFICACION: lista los triggers instalados sobre las 3 tablas
-- -----------------------------------------------------------------------------
SELECT
    OBJECT_NAME(parent_id) AS Tabla,
    name AS Trigger_,
    is_disabled AS Deshabilitado,
    create_date AS Creado,
    modify_date AS Modificado
FROM sys.triggers
WHERE OBJECT_NAME(parent_id) IN ('ReglasValidacion', 'ReglasCategoria', 'ReglasComentario')
ORDER BY Tabla, Trigger_;
GO
