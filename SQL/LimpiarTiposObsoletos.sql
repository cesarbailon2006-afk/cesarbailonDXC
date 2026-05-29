-- =============================================================================
-- LimpiarTiposObsoletos.sql
-- -----------------------------------------------------------------------------
-- Limpia las reglas que apuntan a TipoValidacion eliminados en el Paso B
-- (alineacion con main). El script tiene 3 fases dentro de una transaccion:
--
--   1) PREVIEW: SELECT que muestra cuantas filas se afectaran.
--   2) UPDATE:  reemplaza 3 reglas con valor real (FMT-003, FMT-004, FMT-007)
--               por equivalentes en los nuevos evaluadores. Asi conservamos
--               su CampoRuta, Codigo y Descripcion.
--   3) DELETE:  borra el resto (todas las que tengan tipos no soportados
--               por el switch del validador).
--
-- Si algo falla, se hace ROLLBACK. Para ejecutar en seco basta con cambiar
-- la ultima linea a ROLLBACK TRANSACTION.
--
-- Tipos eliminados:
--   OBLIGATORIO_ENTERO/TEXTO/FECHA, FORMATO_EMAIL, FORMATO_ENTERO_POSITIVO,
--   FORMATO_ESTADO_VALIDO, FORMATO_REGEX, FORMATO_CONTIENE_ESPACIO,
--   SUBTIPO_VALIDO, FORMATO_PREFIJO, FORMATO_SUFIJO, FORMATO_NO_CONTIENE,
--   FORMATO_MAYUSCULAS, FORMATO_ALFANUMERICO, FORMATO_SIN_ESPACIOS,
--   FORMATO_VALOR_DISTINTO, FORMATO_NO_EN_LISTA.
--
-- Reemplazos efectuados (Fase 2):
--   FMT-003 (FORMATO_ENTERO_POSITIVO sobre IdEmpleado)
--      -> FORMATO_NUMERO_MAYOR_QUE con Parametro1 = '0'
--   FMT-004 (FORMATO_ENTERO_POSITIVO sobre ManagerID)
--      -> FORMATO_NUMERO_MAYOR_QUE con Parametro1 = '0'
--   FMT-007 (FORMATO_ESTADO_VALIDO sobre CurrentRequestStatus)
--      -> COMPARAR_CAMPO, Parametro1 = 'NO_EN_LISTA',
--         Parametro2 = lista que estaba en Parametro1
--      El operador es NO_EN_LISTA (no EN_LISTA) porque el original disparaba
--      cuando el valor NO estaba en la lista de "estados validos".
-- =============================================================================

SET NOCOUNT ON;

DECLARE @TiposObsoletos TABLE (Tipo NVARCHAR(60));
INSERT INTO @TiposObsoletos (Tipo) VALUES
    ('OBLIGATORIO_ENTERO'), ('OBLIGATORIO_TEXTO'), ('OBLIGATORIO_FECHA'),
    ('FORMATO_EMAIL'), ('FORMATO_ENTERO_POSITIVO'), ('FORMATO_ESTADO_VALIDO'),
    ('FORMATO_REGEX'), ('FORMATO_CONTIENE_ESPACIO'), ('SUBTIPO_VALIDO'),
    ('FORMATO_PREFIJO'), ('FORMATO_SUFIJO'), ('FORMATO_NO_CONTIENE'),
    ('FORMATO_MAYUSCULAS'), ('FORMATO_ALFANUMERICO'), ('FORMATO_SIN_ESPACIOS'),
    ('FORMATO_VALOR_DISTINTO'), ('FORMATO_NO_EN_LISTA');

-- =====================================================
-- 1) PREVIEW: que reglas se afectaran
-- =====================================================
PRINT '=== PREVIEW ===';
PRINT 'Reglas obsoletas detectadas en ReglasValidacion:';
SELECT IdRegla, Codigo, TipoValidacion, Severidad, Activa, Descripcion
FROM   ReglasValidacion
WHERE  TipoValidacion IN (SELECT Tipo FROM @TiposObsoletos)
ORDER  BY TipoValidacion, Codigo;

PRINT '';
PRINT 'Reglas obsoletas detectadas en ReglasComentario:';
SELECT IdReglaComentario, Codigo, TipoValidacion, Severidad, Activa, Descripcion
FROM   ReglasComentario
WHERE  TipoValidacion IN (SELECT Tipo FROM @TiposObsoletos)
ORDER  BY TipoValidacion, Codigo;

-- ReglasComentarioTemp es una tabla legacy del cross-check eliminado.
-- Solo aparece si todavia existe en BD.
IF EXISTS (SELECT * FROM sys.tables WHERE name = 'ReglasComentarioTemp')
BEGIN
    PRINT '';
    PRINT 'Reglas obsoletas detectadas en ReglasComentarioTemp:';
    EXEC ('
        SELECT IdReglaComentario, Codigo, TipoValidacion, Severidad, Activa, Descripcion
        FROM   ReglasComentarioTemp
        WHERE  TipoValidacion IN (
            ''OBLIGATORIO_ENTERO'',''OBLIGATORIO_TEXTO'',''OBLIGATORIO_FECHA'',
            ''FORMATO_EMAIL'',''FORMATO_ENTERO_POSITIVO'',''FORMATO_ESTADO_VALIDO'',
            ''FORMATO_REGEX'',''FORMATO_CONTIENE_ESPACIO'',''SUBTIPO_VALIDO'',
            ''FORMATO_PREFIJO'',''FORMATO_SUFIJO'',''FORMATO_NO_CONTIENE'',
            ''FORMATO_MAYUSCULAS'',''FORMATO_ALFANUMERICO'',''FORMATO_SIN_ESPACIOS'',
            ''FORMATO_VALOR_DISTINTO'',''FORMATO_NO_EN_LISTA''
        )
        ORDER  BY TipoValidacion, Codigo;
    ');
END

-- =====================================================
-- TRANSACCION: UPDATE (Fase 2) + DELETE (Fase 3)
-- =====================================================
BEGIN TRANSACTION;

BEGIN TRY

    -- =================================================
    -- 2) UPDATE: reemplazar reglas con valor real
    -- =================================================
    PRINT '';
    PRINT '=== FASE 2: UPDATEs (preservar reglas con valor real) ===';

    UPDATE ReglasValidacion
    SET    TipoValidacion = 'FORMATO_NUMERO_MAYOR_QUE',
           Parametro1     = '0'
    WHERE  Codigo IN ('FMT-003', 'FMT-004')
      AND  TipoValidacion = 'FORMATO_ENTERO_POSITIVO';
    PRINT CONCAT('  FMT-003 / FMT-004 (ENTERO_POSITIVO -> NUMERO_MAYOR_QUE limite=0): ',
                 @@ROWCOUNT, ' filas actualizadas.');

    UPDATE ReglasValidacion
    SET    TipoValidacion = 'COMPARAR_CAMPO',
           Parametro2     = Parametro1,
           Parametro1     = 'NO_EN_LISTA'
    WHERE  Codigo = 'FMT-007'
      AND  TipoValidacion = 'FORMATO_ESTADO_VALIDO';
    PRINT CONCAT('  FMT-007 (ESTADO_VALIDO -> COMPARAR_CAMPO NO_EN_LISTA): ',
                 @@ROWCOUNT, ' filas actualizadas.');

    -- =================================================
    -- 3) DELETE: borrar el resto
    -- =================================================
    PRINT '';
    PRINT '=== FASE 3: DELETEs (borrar reglas obsoletas restantes) ===';

    DELETE FROM ReglasValidacion
    WHERE  TipoValidacion IN (SELECT Tipo FROM @TiposObsoletos);
    PRINT CONCAT('  ReglasValidacion:     ', @@ROWCOUNT, ' filas borradas.');

    DELETE FROM ReglasComentario
    WHERE  TipoValidacion IN (SELECT Tipo FROM @TiposObsoletos);
    PRINT CONCAT('  ReglasComentario:     ', @@ROWCOUNT, ' filas borradas.');

    IF EXISTS (SELECT * FROM sys.tables WHERE name = 'ReglasComentarioTemp')
    BEGIN
        EXEC ('
            DELETE FROM ReglasComentarioTemp
            WHERE  TipoValidacion IN (
                ''OBLIGATORIO_ENTERO'',''OBLIGATORIO_TEXTO'',''OBLIGATORIO_FECHA'',
                ''FORMATO_EMAIL'',''FORMATO_ENTERO_POSITIVO'',''FORMATO_ESTADO_VALIDO'',
                ''FORMATO_REGEX'',''FORMATO_CONTIENE_ESPACIO'',''SUBTIPO_VALIDO'',
                ''FORMATO_PREFIJO'',''FORMATO_SUFIJO'',''FORMATO_NO_CONTIENE'',
                ''FORMATO_MAYUSCULAS'',''FORMATO_ALFANUMERICO'',''FORMATO_SIN_ESPACIOS'',
                ''FORMATO_VALOR_DISTINTO'',''FORMATO_NO_EN_LISTA''
            );
        ');
        PRINT '  ReglasComentarioTemp: filas borradas (ver mensajes anteriores).';
    END

    -- =================================================
    -- 4) Confirmar transaccion
    -- =================================================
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

-- =====================================================
-- 5) Verificacion final
-- =====================================================
PRINT '';
PRINT '=== VERIFICACION FINAL ===';
PRINT 'Reglas con tipos obsoletos restantes en ReglasValidacion (deberia estar vacio):';
SELECT TipoValidacion, COUNT(*) AS Filas
FROM   ReglasValidacion
WHERE  TipoValidacion IN (SELECT Tipo FROM @TiposObsoletos)
GROUP  BY TipoValidacion;

PRINT '';
PRINT 'Reglas migradas correctamente (deben aparecer las 3):';
SELECT IdRegla, Codigo, TipoValidacion, CampoRuta, Parametro1, Parametro2
FROM   ReglasValidacion
WHERE  Codigo IN ('FMT-003', 'FMT-004', 'FMT-007');
