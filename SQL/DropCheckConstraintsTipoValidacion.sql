-- =============================================================================
-- DropCheckConstraintsTipoValidacion.sql
-- -----------------------------------------------------------------------------
-- Desactiva (DROP) los 3 CHECK constraints sobre la columna TipoValidacion
-- de las tablas de reglas:
--   * CK_ReglasValidacion_TipoValidacion
--   * CK_ReglasCategoria_TipoValidacion
--   * CK_ReglasComentario_TipoValidacion
--
-- POR QUE:
--   Estos constraints aplicaban una whitelist de tipos conocidos por el motor
--   en cada momento. El problema: cuando un compañero usa un deployment con
--   una lista de tipos distinta a la que esta en el constraint actualmente
--   (porque otro deployment fue el ultimo en arrancar y lo regenero), no
--   puede insertar reglas con tipos que su app si conoce pero el constraint
--   no permite todavia.
--
-- TRADE-OFF:
--   Sin estos constraints la BD ya no protege contra "reglas zombie" por
--   tipo invalido. Las otras 4 capas anti-zombie siguen activas:
--     1. Catalogo TipoReglaMetadata (fuente de verdad)
--     2. Validacion en POST de los endpoints Crear*
--     3. Banner de auditoria oportunista en cada Index
--     4. Endpoint manual /Reglas/AuditarZombies
--   Asi que si entra un tipo invalido se vera reflejado en el banner de la
--   pestana Reglas y el manager puede borrarlo / corregirlo.
--
-- IDEMPOTENTE:
--   Cada DROP va con IF EXISTS, asi que se puede ejecutar varias veces sin
--   romper. Si los constraints ya no existen, no hace nada.
--
-- COMO REVERTIR:
--   Volver a ejecutar SQL/AddCheckConstraintsTipoValidacion.sql, o re-habilitar
--   el TipoValidacionConstraintSync al arranque en Program.cs (esta comentado
--   tras esta misma decision).
-- =============================================================================

IF EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = 'CK_ReglasValidacion_TipoValidacion'
      AND parent_object_id = OBJECT_ID('dbo.ReglasValidacion')
)
BEGIN
    ALTER TABLE dbo.ReglasValidacion
    DROP CONSTRAINT CK_ReglasValidacion_TipoValidacion;
    PRINT N'Eliminado CK_ReglasValidacion_TipoValidacion.';
END
ELSE
    PRINT N'CK_ReglasValidacion_TipoValidacion ya no existe (skip).';
GO

IF EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = 'CK_ReglasCategoria_TipoValidacion'
      AND parent_object_id = OBJECT_ID('dbo.ReglasCategoria')
)
BEGIN
    ALTER TABLE dbo.ReglasCategoria
    DROP CONSTRAINT CK_ReglasCategoria_TipoValidacion;
    PRINT N'Eliminado CK_ReglasCategoria_TipoValidacion.';
END
ELSE
    PRINT N'CK_ReglasCategoria_TipoValidacion ya no existe (skip).';
GO

IF EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = 'CK_ReglasComentario_TipoValidacion'
      AND parent_object_id = OBJECT_ID('dbo.ReglasComentario')
)
BEGIN
    ALTER TABLE dbo.ReglasComentario
    DROP CONSTRAINT CK_ReglasComentario_TipoValidacion;
    PRINT N'Eliminado CK_ReglasComentario_TipoValidacion.';
END
ELSE
    PRINT N'CK_ReglasComentario_TipoValidacion ya no existe (skip).';
GO

-- -----------------------------------------------------------------------------
-- VERIFICACION: lista los CHECK constraints que sigan vivos sobre las 3 tablas.
-- Si la salida es vacia, los 3 estan eliminados correctamente.
-- -----------------------------------------------------------------------------
SELECT
    OBJECT_NAME(parent_object_id) AS Tabla,
    name                          AS Constraint_Name,
    definition                    AS Definicion
FROM sys.check_constraints
WHERE OBJECT_NAME(parent_object_id) IN ('ReglasValidacion', 'ReglasCategoria', 'ReglasComentario')
ORDER BY Tabla, Constraint_Name;
GO
