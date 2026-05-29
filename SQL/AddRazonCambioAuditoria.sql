-- =============================================================================
-- AddRazonCambioAuditoria.sql
-- -----------------------------------------------------------------------------
-- Anade la columna RazonCambio a ReglasAuditoria para guardar el motivo
-- ingresado por el manager al editar parametros o eliminar reglas. La columna
-- es NULL para no romper auditorias historicas; nuevas filas la requieren
-- segun la politica del controller (PARAMETROS y ELIMINAR la exigen, el resto
-- la dejan null).
--
-- Idempotente: comprueba si la columna existe antes de crearla.
-- =============================================================================

IF NOT EXISTS (
    SELECT 1
    FROM sys.columns
    WHERE Name = N'RazonCambio'
      AND Object_ID = Object_ID(N'dbo.ReglasAuditoria')
)
BEGIN
    ALTER TABLE dbo.ReglasAuditoria
    ADD RazonCambio NVARCHAR(500) NULL;
END
GO

-- Verificacion
SELECT TOP 5 IdAuditoria, Accion, Codigo, RazonCambio, FechaAccion
FROM dbo.ReglasAuditoria
ORDER BY FechaAccion DESC;
GO
