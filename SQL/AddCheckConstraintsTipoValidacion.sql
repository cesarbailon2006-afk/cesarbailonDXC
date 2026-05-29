-- =============================================================================
-- AddCheckConstraintsTipoValidacion.sql
-- -----------------------------------------------------------------------------
-- Anade un CHECK constraint a cada una de las 3 tablas de reglas para que la
-- BD rechace cualquier INSERT/UPDATE con un TipoValidacion no registrado.
-- Cierra el vector "alguien escribe directamente en SQL con un tipo inventado"
-- (lo que crea reglas zombie).
--
-- Las listas de tipos validos deben mantenerse sincronizadas con
-- Services/TipoReglaMetadata.cs. Si se anade un tipo nuevo en ese fichero,
-- hay que volver a ejecutar este script para que la BD lo acepte.
--
-- IDEMPOTENTE: hace DROP + ADD para que se pueda re-ejecutar cuando se
-- amplie la lista de tipos. WITH CHECK valida las filas existentes; si hay
-- zombies, el ALTER falla y hay que limpiarlas antes (no se silencian).
-- =============================================================================


-- =====================================================
-- 1) ReglasValidacion (reglas generales)
-- =====================================================
IF EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = 'CK_ReglasValidacion_TipoValidacion'
      AND parent_object_id = OBJECT_ID(N'dbo.ReglasValidacion')
)
BEGIN
    ALTER TABLE dbo.ReglasValidacion
    DROP CONSTRAINT CK_ReglasValidacion_TipoValidacion;
END
GO

ALTER TABLE dbo.ReglasValidacion
WITH CHECK
ADD CONSTRAINT CK_ReglasValidacion_TipoValidacion
CHECK (TipoValidacion IN (
    'OBLIGATORIO_ENTERO',
    'OBLIGATORIO_TEXTO',
    'OBLIGATORIO_FECHA',
    'FORMATO_EMAIL',
    'FORMATO_ENTERO_POSITIVO',
    'FORMATO_DECIMAL_NEGATIVO',
    'FORMATO_DECIMAL_POSITIVO',
    'FORMATO_SOLO_DIGITOS',
    'FORMATO_CONTIENE_ESPACIO',
    'FORMATO_FECHA_FUTURA',
    'SUBTIPO_VALIDO',
    -- 'FORMATO_RANGO_MAX' eliminado, usar 'FORMATO_NUMERO_MENOR_QUE'
    'FORMATO_NUMERO_MENOR_QUE',
    'FORMATO_NUMERO_MAYOR_QUE',
    'FORMATO_LONGITUD_MAX',
    'FORMATO_LONGITUD_MINIMA',
    'FORMATO_CAMPO_CONTIENE',
    'FORMATO_FECHA_FUTURA_DIAS',
    -- 'FORMATO_FECHA_MINIMA' eliminado, usar 'FORMATO_FECHA_MAYOR_QUE'
    -- 'FORMATO_FECHA_MAXIMA' eliminado, usar 'FORMATO_FECHA_MENOR_QUE'
    'FORMATO_FECHA_MENOR_QUE',
    'FORMATO_FECHA_MAYOR_QUE',
    'FORMATO_MULTIPLO',
    'FORMATO_SOLO_DIGITOS',

    -- === Texto (alineados con main) ===
    'FORMATO_LONGITUD_MAX',
    'FORMATO_LONGITUD_MINIMA',
    'FORMATO_CAMPO_CONTIENE',
    'FORMATO_VALOR_IGUAL',

    -- === Fechas (parametrizables) ===
    'FORMATO_FECHA_MENOR_QUE',
    'FORMATO_FECHA_MAYOR_QUE',
    'FORMATO_FECHA_ANTERIOR_A_CAMPO',
    'FORMATO_FECHA_POSTERIOR_A_CAMPO',

    -- === Comparaciones genericas ===
    'COMPARAR_CAMPO'
));
GO


-- =====================================================
-- 2) ReglasCategoria (reglas por categoria de subtipo)
-- =====================================================
IF EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = 'CK_ReglasCategoria_TipoValidacion'
      AND parent_object_id = OBJECT_ID(N'dbo.ReglasCategoria')
)
BEGIN
    ALTER TABLE dbo.ReglasCategoria
    DROP CONSTRAINT CK_ReglasCategoria_TipoValidacion;
END
GO

ALTER TABLE dbo.ReglasCategoria
WITH CHECK
ADD CONSTRAINT CK_ReglasCategoria_TipoValidacion
CHECK (TipoValidacion IN (
    'FECHA_INICIO_IGUAL_FIN',
    'AMOUNT_DEBE_SER_CERO',
    'HORA_INICIO_OBLIGATORIA',
    'HORA_INICIO_NO_REQUERIDA',
    'FIN_SEMANA_REQUIERE_FESTIVO',
    'FESTIVO_EN_DIA_LABORAL',
    'AMOUNT_MAX_HORAS',
    'FECHA_DIA_SEMANA',
    'HORA_EN_RANGO',
    'HORA_EN_RANGO_NOCTURNO'
));
GO


-- =====================================================
-- 3) ReglasComentario (validacion del texto de comentario)
-- =====================================================
IF EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = 'CK_ReglasComentario_TipoValidacion'
      AND parent_object_id = OBJECT_ID(N'dbo.ReglasComentario')
)
BEGIN
    ALTER TABLE dbo.ReglasComentario
    DROP CONSTRAINT CK_ReglasComentario_TipoValidacion;
END
GO

ALTER TABLE dbo.ReglasComentario
WITH CHECK
ADD CONSTRAINT CK_ReglasComentario_TipoValidacion
CHECK (TipoValidacion IN (
    'COMMENT_OBLIGATORIO',
    'COMMENT_EMPRESA_VALIDA',
    'COMMENT_DESCRIPCION_REQUERIDA',
    'COMMENT_PREFIJO_CODIGO'
));
GO


-- =====================================================
-- Verificacion: ver los 3 constraints recien creados
-- =====================================================
SELECT
    OBJECT_NAME(parent_object_id) AS Tabla,
    name AS Constraint_Name,
    definition
FROM sys.check_constraints
WHERE name LIKE 'CK_Reglas%_TipoValidacion'
ORDER BY OBJECT_NAME(parent_object_id);
GO
