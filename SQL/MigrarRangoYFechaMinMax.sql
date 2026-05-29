-- =============================================================================
-- MigrarRangoYFechaMinMax.sql
-- -----------------------------------------------------------------------------
-- Migra reglas en BD desde los 4 tipos eliminados (FORMATO_RANGO_MAX,
-- FORMATO_RANGO_MIN, FORMATO_FECHA_MINIMA, FORMATO_FECHA_MAXIMA) a sus
-- equivalentes que se conservan (NUMERO_MENOR_QUE, NUMERO_MAYOR_QUE,
-- FECHA_MAYOR_QUE, FECHA_MENOR_QUE).
--
-- DIFERENCIA SEMANTICA QUE OBLIGA AL AJUSTE DEL LIMITE:
--
--   Los eliminados disparaban con OPERADOR ESTRICTO:
--     RANGO_MAX(X)     -> dispara si valor > X
--     RANGO_MIN(X)     -> dispara si valor < X
--     FECHA_MAXIMA(X)  -> dispara si fecha > X (.Date)
--     FECHA_MINIMA(X)  -> dispara si fecha < X
--
--   Los conservados disparan con OPERADOR NO-ESTRICTO:
--     NUMERO_MENOR_QUE(L)  -> dispara si valor >= L  (no es estrictamente menor)
--     NUMERO_MAYOR_QUE(L)  -> dispara si valor <= L
--     FECHA_MENOR_QUE(R)   -> dispara si fecha >= R
--     FECHA_MAYOR_QUE(R)   -> dispara si fecha <= R
--
-- Para preservar el predicado disparador EXACTO ajustamos el parametro:
--
--     RANGO_MAX(X)     -> NUMERO_MENOR_QUE(X+1)    (X+1 unidad para enteros)
--     RANGO_MIN(X)     -> NUMERO_MAYOR_QUE(X-1)
--     FECHA_MAXIMA(X)  -> FECHA_MENOR_QUE(X + 1 dia)
--     FECHA_MINIMA(X)  -> FECHA_MAYOR_QUE(X - 1 dia)
--
-- AVISO PARA DECIMALES:
--   Para campos decimales (ej. AmountInHours), el ajuste +1/-1 introduce
--   drift: una regla RANGO_MAX(24) sobre AmountInHours ahora pasa a
--   NUMERO_MENOR_QUE(25), lo que significa que valores como 24.5 (que
--   antes disparaban) ya NO disparan. Si esto importa para tu negocio,
--   revisa esa regla a mano tras la migracion y ajusta Parametro1 al
--   valor exacto que deseas (p. ej. NUMERO_MENOR_QUE(24.001)).
--
-- IDEMPOTENTE: cada UPDATE solo afecta filas con el tipo legacy. Si se
-- reejecuta no toca las ya migradas.
-- =============================================================================

SET NOCOUNT ON;
PRINT '=== Migracion: RANGO_MAX/MIN -> NUMERO_MENOR/MAYOR_QUE, FECHA_MINIMA/MAXIMA -> FECHA_MAYOR/MENOR_QUE ===';

BEGIN TRANSACTION;
BEGIN TRY

    -- =========================================================
    -- 1) FORMATO_RANGO_MAX -> FORMATO_NUMERO_MENOR_QUE (X+1)
    -- =========================================================
    PRINT '';
    PRINT '1) RANGO_MAX -> NUMERO_MENOR_QUE (limite = Param1 + 1)';

    UPDATE ReglasValidacion
    SET    TipoValidacion = 'FORMATO_NUMERO_MENOR_QUE',
           Parametro1     = CAST(CAST(Parametro1 AS DECIMAL(38, 10)) + 1 AS NVARCHAR(500))
    WHERE  TipoValidacion = 'FORMATO_RANGO_MAX'
      AND  Parametro1 IS NOT NULL
      AND  TRY_CAST(Parametro1 AS DECIMAL(38, 10)) IS NOT NULL;
    PRINT CONCAT('   ', @@ROWCOUNT, ' filas migradas (con Param1 numerico).');

    -- Filas con Param1 NULL o no parseable: dejar el tipo nuevo pero NULL.
    UPDATE ReglasValidacion
    SET    TipoValidacion = 'FORMATO_NUMERO_MENOR_QUE',
           Parametro1     = NULL
    WHERE  TipoValidacion = 'FORMATO_RANGO_MAX';
    PRINT CONCAT('   ', @@ROWCOUNT, ' filas migradas (sin Param1, quedan limite=0 por default).');

    -- =========================================================
    -- 2) FORMATO_RANGO_MIN -> FORMATO_NUMERO_MAYOR_QUE (X-1)
    -- =========================================================
    PRINT '';
    PRINT '2) RANGO_MIN -> NUMERO_MAYOR_QUE (limite = Param1 - 1)';

    UPDATE ReglasValidacion
    SET    TipoValidacion = 'FORMATO_NUMERO_MAYOR_QUE',
           Parametro1     = CAST(CAST(Parametro1 AS DECIMAL(38, 10)) - 1 AS NVARCHAR(500))
    WHERE  TipoValidacion = 'FORMATO_RANGO_MIN'
      AND  Parametro1 IS NOT NULL
      AND  TRY_CAST(Parametro1 AS DECIMAL(38, 10)) IS NOT NULL;
    PRINT CONCAT('   ', @@ROWCOUNT, ' filas migradas (con Param1 numerico).');

    UPDATE ReglasValidacion
    SET    TipoValidacion = 'FORMATO_NUMERO_MAYOR_QUE',
           Parametro1     = NULL
    WHERE  TipoValidacion = 'FORMATO_RANGO_MIN';
    PRINT CONCAT('   ', @@ROWCOUNT, ' filas migradas (sin Param1).');

    -- =========================================================
    -- 3) FORMATO_FECHA_MAXIMA -> FORMATO_FECHA_MENOR_QUE (X + 1 dia)
    -- =========================================================
    PRINT '';
    PRINT '3) FECHA_MAXIMA -> FECHA_MENOR_QUE (referencia = Param1 + 1 dia)';

    UPDATE ReglasValidacion
    SET    TipoValidacion = 'FORMATO_FECHA_MENOR_QUE',
           Parametro1     = CONVERT(NVARCHAR(10), DATEADD(DAY, 1, CAST(Parametro1 AS DATE)), 23)
    WHERE  TipoValidacion = 'FORMATO_FECHA_MAXIMA'
      AND  Parametro1 IS NOT NULL
      AND  TRY_CAST(Parametro1 AS DATE) IS NOT NULL;
    PRINT CONCAT('   ', @@ROWCOUNT, ' filas migradas (con Param1 fecha valida).');

    UPDATE ReglasValidacion
    SET    TipoValidacion = 'FORMATO_FECHA_MENOR_QUE',
           Parametro1     = NULL
    WHERE  TipoValidacion = 'FORMATO_FECHA_MAXIMA';
    PRINT CONCAT('   ', @@ROWCOUNT, ' filas migradas (sin Param1, queda referencia=Now por default).');

    -- =========================================================
    -- 4) FORMATO_FECHA_MINIMA -> FORMATO_FECHA_MAYOR_QUE (X - 1 dia)
    -- =========================================================
    PRINT '';
    PRINT '4) FECHA_MINIMA -> FECHA_MAYOR_QUE (referencia = Param1 - 1 dia)';

    UPDATE ReglasValidacion
    SET    TipoValidacion = 'FORMATO_FECHA_MAYOR_QUE',
           Parametro1     = CONVERT(NVARCHAR(10), DATEADD(DAY, -1, CAST(Parametro1 AS DATE)), 23)
    WHERE  TipoValidacion = 'FORMATO_FECHA_MINIMA'
      AND  Parametro1 IS NOT NULL
      AND  TRY_CAST(Parametro1 AS DATE) IS NOT NULL;
    PRINT CONCAT('   ', @@ROWCOUNT, ' filas migradas (con Param1 fecha valida).');

    UPDATE ReglasValidacion
    SET    TipoValidacion = 'FORMATO_FECHA_MAYOR_QUE',
           Parametro1     = NULL
    WHERE  TipoValidacion = 'FORMATO_FECHA_MINIMA';
    PRINT CONCAT('   ', @@ROWCOUNT, ' filas migradas (sin Param1).');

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
-- 5) Verificacion: que no queden tipos legacy en BD
-- =========================================================
PRINT '';
PRINT '=== Verificacion final ===';
SELECT TipoValidacion, COUNT(*) AS Filas
FROM   ReglasValidacion
WHERE  TipoValidacion IN ('FORMATO_RANGO_MAX','FORMATO_RANGO_MIN','FORMATO_FECHA_MINIMA','FORMATO_FECHA_MAXIMA')
GROUP  BY TipoValidacion;

PRINT '';
PRINT 'Reglas migradas (deben aparecer con su tipo nuevo):';
SELECT IdRegla, Codigo, TipoValidacion, CampoRuta, Parametro1, Parametro2, Severidad, Activa, Descripcion
FROM   ReglasValidacion
WHERE  Codigo IN ('FMT-006','FMT-014','FMT-019')
   OR  TipoValidacion IN ('FORMATO_NUMERO_MENOR_QUE','FORMATO_NUMERO_MAYOR_QUE','FORMATO_FECHA_MENOR_QUE','FORMATO_FECHA_MAYOR_QUE')
ORDER  BY Codigo;
