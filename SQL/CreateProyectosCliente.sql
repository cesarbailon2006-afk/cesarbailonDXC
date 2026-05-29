-- =============================================================================
-- CreateProyectosCliente.sql
-- -----------------------------------------------------------------------------
-- Objetivo:
--   Crear la tabla ProyectosCliente, que almacena los codigos WBS COMPLETOS
--   (p.ej. 'ES1-8MAP6.01.04') asociados a un prefijo de PrefijosEmpresa.
--
-- Filosofia (plantilla):
--   * NO se usa para validar nada en tiempo de carga del Excel (todavia).
--   * Solo se lee desde Estadisticas -> Por Cliente para mostrar un arbol:
--          Empresa -> Prefijo alfa -> Codigo completo (con toggle Activo).
--   * El admin alta/baja codigos a mano por la UI o por SQL si quiere
--     pre-poblarlo. Activo = 1 por defecto; cuando se quiera reactivar el
--     cross-check / un evaluador CMT-009, este sera el campo a consultar.
--
-- Dependencia: PrefijosEmpresa debe existir. Ver SQL\CreatePrefijosEmpresa.sql
-- (la seccion 1 de ese fichero crea PrefijosEmpresa con seed). NO hace falta
-- correr la seccion 2 (ReglasComentarioTemp) para esta feature.
--
-- Idempotente: se puede ejecutar varias veces sin duplicar filas ni datos.
-- =============================================================================

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'PrefijosEmpresa')
BEGIN
    RAISERROR (
        'PrefijosEmpresa no existe. Ejecuta primero la SECCION 1 de SQL\CreatePrefijosEmpresa.sql.',
        16, 1);
    RETURN;
END
GO

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'ProyectosCliente')
BEGIN
    CREATE TABLE ProyectosCliente (
        IdProyecto      INT            IDENTITY(1,1) PRIMARY KEY,
        CodigoCompleto  NVARCHAR(50)   NOT NULL,
        IdPrefijo       INT            NOT NULL,
        NombreProyecto  NVARCHAR(200)  NULL,
        Activo          BIT            NOT NULL DEFAULT 1,
        FechaAlta       DATETIME       NOT NULL DEFAULT GETDATE(),
        CONSTRAINT UQ_ProyectosCliente_Codigo UNIQUE (CodigoCompleto),
        CONSTRAINT FK_ProyectosCliente_Prefijo
            FOREIGN KEY (IdPrefijo) REFERENCES PrefijosEmpresa(IdPrefijo)
    );

    CREATE INDEX IX_ProyectosCliente_IdPrefijo ON ProyectosCliente(IdPrefijo);
END
GO


-- =====================================================
-- Verificacion
-- =====================================================
SELECT COUNT(*) AS TotalProyectos FROM ProyectosCliente;
SELECT
    pc.IdProyecto,
    pc.CodigoCompleto,
    pe.Prefijo,
    pe.Pais,
    pe.Empresa,
    pc.NombreProyecto,
    pc.Activo,
    pc.FechaAlta
FROM ProyectosCliente pc
INNER JOIN PrefijosEmpresa pe ON pe.IdPrefijo = pc.IdPrefijo
ORDER BY pe.Empresa, pe.Prefijo, pc.CodigoCompleto;
GO
