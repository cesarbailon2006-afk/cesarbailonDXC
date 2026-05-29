-- =============================================================================
-- RevertirRangoYFechaMinMax.sql
-- -----------------------------------------------------------------------------
-- Revierte la migracion de SQL/MigrarRangoYFechaMinMax.sql: vuelve a los
-- tipos antiguos (RANGO_MAX, RANGO_MIN, FECHA_MINIMA, FECHA_MAXIMA) y revierte
-- el ajuste +1/-1 que se aplico al Parametro1.
--
-- IMPORTANTE: este script SOLO revierte la BD. Para que las reglas vuelvan a
-- funcionar tras la reversion, hay que reactivar tambien los evaluadores en
-- el codigo (commit 0a3f5f9 los elimino). Opciones:
--
--   (A) Hacer `git revert 0a3f5f9` en la rama Lira_pruebas. Esto restaura
--       automaticamente switch + metodos + catalogo + wizard + CHECK SQL.
--
--   (B) Si solo quieres el revert de datos pero no del codigo, recuerda que
--       tras este script las reglas con los tipos antiguos quedan como
--       "zombies" (visibles en admin pero el switch las ignora con _ => false).
--       Util si quieres conservar el comportamiento de "regla desactivada"
--       hasta volver a alinear codigo y datos.
--
-- COMO IDENTIFICAR LAS REGLAS A REVERTIR:
-- No hay forma automatica de distinguir reglas que originalmente eran
-- RANGO_MAX/MIN/FECHA_MINIMA/FECHA_MAXIMA de las que siempre fueron
-- NUMERO_MENOR_QUE/MAYOR_QUE/FECHA_MENOR_QUE/FECHA_MAYOR_QUE. Por eso este
-- script trabaja con una LISTA DE CODIGOS EXPLICITA (variable @CodigosARevertir
-- abajo). Edita esa lista para incluir solo los Codigo que migraron.
--
-- Reversiones aplicadas (cada una invierte el ajuste del script de migracion):
--
--   FORMATO_NUMERO_MENOR_QUE(L)  -> FORMATO_RANGO_MAX(L-1)
--   FORMATO_NUMERO_MAYOR_QUE(L)  -> FORMATO_RANGO_MIN(L+1)
--   FORMATO_FECHA_MENOR_QUE(R)   -> FORMATO_FECHA_MAXIMA(R - 1 dia)
--   FORMATO_FECHA_MAYOR_QUE(R)   -> FORMATO_FECHA_MINIMA(R + 1 dia)
-- =============================================================================

SET NOCOUNT ON;

-- =====================================================
-- EDITA AQUI: lista de codigos a revertir.
-- Solo se afectaran reglas cuyo Codigo este en esta lista
-- Y cuyo TipoValidacion sea uno de los nuevos.
-- =====================================================
DECLARE @CodigosARevertir TABLE (Codigo NVARCHAR(20));
INSERT INTO @CodigosARevertir (Codigo) VALUES
    ('FMT-006'),   -- AmountInHours - originalmente RANGO_MAX(24)
    ('FMT-019'),   -- IdEmpleado    - originalmente RANGO_MAX(9999999)
    ('FMT-014');   -- FechaInicio   - originalmente FECHA_MINIMA(2010-01-01)

-- Si tienes mas reglas migradas, anade lineas arriba antes de ejecutar.

PRINT '=== Reversion: NUMERO_*/FECHA_*_QUE -> RANGO_MAX/MIN/FECHA_MINIMA/MAXIMA ===';
PRINT 'Codigos a procesar:';
SELECT Codigo FROM @CodigosARevertir;

BEGIN TRANSACTION;
BEGIN TRY

    -- =========================================================
    -- 1) FORMATO_NUMERO_MENOR_QUE(L)  ->  FORMATO_RANGO_MAX(L-1)
    -- =========================================================
    PRINT '';
    PRINT '1) NUMERO_MENOR_QUE -> RANGO_MAX (Param1 = limite - 1)';

    UPDATE r
    SET    r.TipoValidacion = 'FORMATO_RANGO_MAX',
           r.Parametro1     = CAST(CAST(r.Parametro1 AS DECIMAL(38, 10)) - 1 AS NVARCHAR(500))
    FROM   ReglasValidacion r
    WHERE  r.Codigo IN (SELECT Codigo FROM @CodigosARevertir)
      AND  r.TipoValidacion = 'FORMATO_NUMERO_MENOR_QUE'
      AND  r.Parametro1 IS NOT NULL
      AND  TRY_CAST(r.Parametro1 AS DECIMAL(38, 10)) IS NOT NULL;
    PRINT CONCAT('   ', @@ROWCOUNT, ' filas revertidas (con Param1 numerico).');

    -- =========================================================
    -- 2) FORMATO_NUMERO_MAYOR_QUE(L)  ->  FORMATO_RANGO_MIN(L+1)
    -- =========================================================
    PRINT '';
    PRINT '2) NUMERO_MAYOR_QUE -> RANGO_MIN (Param1 = limite + 1)';

    UPDATE r
    SET    r.TipoValidacion = 'FORMATO_RANGO_MIN',
           r.Parametro1     = CAST(CAST(r.Parametro1 AS DECIMAL(38, 10)) + 1 AS NVARCHAR(500))
    FROM   ReglasValidacion r
    WHERE  r.Codigo IN (SELECT Codigo FROM @CodigosARevertir)
      AND  r.TipoValidacion = 'FORMATO_NUMERO_MAYOR_QUE'
      AND  r.Parametro1 IS NOT NULL
      AND  TRY_CAST(r.Parametro1 AS DECIMAL(38, 10)) IS NOT NULL;
    PRINT CONCAT('   ', @@ROWCOUNT, ' filas revertidas.');

    -- =========================================================
    -- 3) FORMATO_FECHA_MENOR_QUE(R)  ->  FORMATO_FECHA_MAXIMA(R - 1 dia)
    -- =========================================================
    PRINT '';
    PRINT '3) FECHA_MENOR_QUE -> FECHA_MAXIMA (Param1 = referencia - 1 dia)';

    UPDATE r
    SET    r.TipoValidacion = 'FORMATO_FECHA_MAXIMA',
           r.Parametro1     = CONVERT(NVARCHAR(10), DATEADD(DAY, -1, CAST(r.Parametro1 AS DATE)), 23)
    FROM   ReglasValidacion r
    WHERE  r.Codigo IN (SELECT Codigo FROM @CodigosARevertir)
      AND  r.TipoValidacion = 'FORMATO_FECHA_MENOR_QUE'
      AND  r.Parametro1 IS NOT NULL
      AND  TRY_CAST(r.Parametro1 AS DATE) IS NOT NULL;
    PRINT CONCAT('   ', @@ROWCOUNT, ' filas revertidas.');

    -- =========================================================
    -- 4) FORMATO_FECHA_MAYOR_QUE(R)  ->  FORMATO_FECHA_MINIMA(R + 1 dia)
    -- =========================================================
    PRINT '';
    PRINT '4) FECHA_MAYOR_QUE -> FECHA_MINIMA (Param1 = referencia + 1 dia)';

    UPDATE r
    SET    r.TipoValidacion = 'FORMATO_FECHA_MINIMA',
           r.Parametro1     = CONVERT(NVARCHAR(10), DATEADD(DAY, 1, CAST(r.Parametro1 AS DATE)), 23)
    FROM   ReglasValidacion r
    WHERE  r.Codigo IN (SELECT Codigo FROM @CodigosARevertir)
      AND  r.TipoValidacion = 'FORMATO_FECHA_MAYOR_QUE'
      AND  r.Parametro1 IS NOT NULL
      AND  TRY_CAST(r.Parametro1 AS DATE) IS NOT NULL;
    PRINT CONCAT('   ', @@ROWCOUNT, ' filas revertidas.');

    COMMIT TRANSACTION;
    PRINT '';
    PRINT '=== COMMIT: cambios aplicados ===';

END TRY
BEGIN CATCH
    ROLLBACK TRANSACTION;
    PRINT '';
    PRINT '=== ERROR: rollback aplicado ===';
    THROW;
END CATCH

-- =========================================================
-- 5) Verificacion: ver el estado final
-- =========================================================
PRINT '';
PRINT '=== Verificacion final: estado actual de las reglas afectadas ===';
SELECT IdRegla, Codigo, TipoValidacion, CampoRuta, Parametro1, Parametro2, Severidad, Activa, Descripcion
FROM   ReglasValidacion
WHERE  Codigo IN (SELECT Codigo FROM @CodigosARevertir)
ORDER  BY Codigo;

PRINT '';
PRINT 'Si los TipoValidacion arriba son RANGO_MAX/MIN/FECHA_MINIMA/MAXIMA,';
PRINT 'recuerda que necesitas reactivar los evaluadores en el codigo:';
PRINT '   git revert 0a3f5f9   (en la rama Lira_pruebas)';
PRINT 'Si NO lo haces, esas reglas quedaran como zombies (sin disparar).';
