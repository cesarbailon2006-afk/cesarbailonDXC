-- =============================================================================
-- MigrarTiposValidacion_NumeroFecha.sql
-- -----------------------------------------------------------------------------
-- Renombra los tipos de validacion antiguos (DECIMAL_NEGATIVO/POSITIVO,
-- FECHA_FUTURA) a sus equivalentes nuevos (NUMERO_MENOR_QUE, NUMERO_MAYOR_QUE,
-- FECHA_MAYOR_QUE) para alinearse con la nomenclatura de la rama main
-- (commit 85d0aab "elimino zombies y cambio metodos de validacion generales").
--
-- Equivalencias aplicadas:
--
--   FORMATO_DECIMAL_NEGATIVO  -> FORMATO_NUMERO_MENOR_QUE   (limite implicito 0)
--   FORMATO_DECIMAL_POSITIVO  -> FORMATO_NUMERO_MAYOR_QUE   (limite implicito 0)
--   FORMATO_FECHA_FUTURA      -> FORMATO_FECHA_MAYOR_QUE    (referencia implicita = ahora)
--
-- Diseno:
--   - Las reglas migradas dejan Parametro1 = NULL para que el evaluador use el
--     limite/referencia implicito (0 numerico, fecha actual). Esto preserva
--     exactamente el comportamiento original sin requerir editar cada regla.
--   - El switch del Validador_solicitud.cs mantiene aliases legacy durante un
--     release, asi que se puede ejecutar antes o despues del despliegue del
--     codigo sin downtime; pero lo recomendado es: codigo primero, script
--     despues, y en el siguiente release retirar los aliases legacy.
--
-- IDEMPOTENTE: cada UPDATE busca solo el nombre antiguo. Si se reejecuta no
-- afecta a las filas ya migradas.
-- =============================================================================

SET NOCOUNT ON;
PRINT 'Migracion de tipos: DECIMAL_*/FECHA_FUTURA -> NUMERO_*/FECHA_MAYOR_QUE';

-- =====================================================
-- 1) ReglasValidacion (reglas generales)
-- =====================================================
PRINT '  ReglasValidacion: actualizando nombres legacy...';

UPDATE ReglasValidacion
SET    TipoValidacion = 'FORMATO_NUMERO_MENOR_QUE'
WHERE  TipoValidacion = 'FORMATO_DECIMAL_NEGATIVO';
PRINT  CONCAT('    DECIMAL_NEGATIVO  -> NUMERO_MENOR_QUE: ', @@ROWCOUNT, ' filas.');

UPDATE ReglasValidacion
SET    TipoValidacion = 'FORMATO_NUMERO_MAYOR_QUE'
WHERE  TipoValidacion = 'FORMATO_DECIMAL_POSITIVO';
PRINT  CONCAT('    DECIMAL_POSITIVO  -> NUMERO_MAYOR_QUE: ', @@ROWCOUNT, ' filas.');

UPDATE ReglasValidacion
SET    TipoValidacion = 'FORMATO_FECHA_MAYOR_QUE'
WHERE  TipoValidacion = 'FORMATO_FECHA_FUTURA';
PRINT  CONCAT('    FECHA_FUTURA      -> FECHA_MAYOR_QUE:  ', @@ROWCOUNT, ' filas.');

-- =====================================================
-- 2) ReglasComentario (mismas equivalencias por si en el futuro se aplican
--    estos tipos a comentarios; hoy no se usan, pero queda preparado)
-- =====================================================
PRINT '  ReglasComentario: actualizando nombres legacy (si los hubiera)...';

UPDATE ReglasComentario
SET    TipoValidacion = 'FORMATO_NUMERO_MENOR_QUE'
WHERE  TipoValidacion = 'FORMATO_DECIMAL_NEGATIVO';

UPDATE ReglasComentario
SET    TipoValidacion = 'FORMATO_NUMERO_MAYOR_QUE'
WHERE  TipoValidacion = 'FORMATO_DECIMAL_POSITIVO';

UPDATE ReglasComentario
SET    TipoValidacion = 'FORMATO_FECHA_MAYOR_QUE'
WHERE  TipoValidacion = 'FORMATO_FECHA_FUTURA';

-- Espejo a ReglasComentarioTemp (cross-check empresa por WBS).
UPDATE ReglasComentarioTemp
SET    TipoValidacion = 'FORMATO_NUMERO_MENOR_QUE'
WHERE  TipoValidacion = 'FORMATO_DECIMAL_NEGATIVO';

UPDATE ReglasComentarioTemp
SET    TipoValidacion = 'FORMATO_NUMERO_MAYOR_QUE'
WHERE  TipoValidacion = 'FORMATO_DECIMAL_POSITIVO';

UPDATE ReglasComentarioTemp
SET    TipoValidacion = 'FORMATO_FECHA_MAYOR_QUE'
WHERE  TipoValidacion = 'FORMATO_FECHA_FUTURA';

-- =====================================================
-- 3) Verificacion: que no queden zombies
-- =====================================================
PRINT '';
PRINT 'Verificacion final: reglas con tipos legacy aun en BD';

SELECT 'ReglasValidacion'  AS Tabla, TipoValidacion, COUNT(*) AS Filas
FROM   ReglasValidacion
WHERE  TipoValidacion IN ('FORMATO_DECIMAL_NEGATIVO','FORMATO_DECIMAL_POSITIVO','FORMATO_FECHA_FUTURA')
GROUP  BY TipoValidacion
UNION ALL
SELECT 'ReglasComentario', TipoValidacion, COUNT(*)
FROM   ReglasComentario
WHERE  TipoValidacion IN ('FORMATO_DECIMAL_NEGATIVO','FORMATO_DECIMAL_POSITIVO','FORMATO_FECHA_FUTURA')
GROUP  BY TipoValidacion
UNION ALL
SELECT 'ReglasComentarioTemp', TipoValidacion, COUNT(*)
FROM   ReglasComentarioTemp
WHERE  TipoValidacion IN ('FORMATO_DECIMAL_NEGATIVO','FORMATO_DECIMAL_POSITIVO','FORMATO_FECHA_FUTURA')
GROUP  BY TipoValidacion;

-- Si la consulta de arriba devuelve 0 filas, la migracion esta completa.

PRINT 'Migracion completada.';
