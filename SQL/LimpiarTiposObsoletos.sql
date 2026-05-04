-- =============================================================================
-- LimpiarTiposObsoletos.sql
-- -----------------------------------------------------------------------------
-- Borra de la BD las reglas que apuntan a TipoValidacion eliminados en el
-- Paso B (alineacion con main). Cada bloque tiene 2 partes:
--
--   1) PREVIEW: SELECT que muestra cuantas filas se afectan, sin tocar BD.
--   2) DELETE:  comentado por defecto; descomenta para aplicar en limpio.
--
-- Tipos eliminados (ningun evaluador en codigo los soporta ya):
--
--   OBLIGATORIO_ENTERO, OBLIGATORIO_TEXTO, OBLIGATORIO_FECHA  (obsoletos: la
--      semantica "campo no nulo" se cubre con NUMERO_MAYOR_QUE / VALOR_IGUAL
--      / FECHA_* segun corresponda)
--
--   FORMATO_EMAIL, FORMATO_ENTERO_POSITIVO, FORMATO_ESTADO_VALIDO,
--   FORMATO_REGEX, FORMATO_CONTIENE_ESPACIO, SUBTIPO_VALIDO  (no aportan
--      valor practico; sustituibles con COMPARAR_CAMPO o validacion manual)
--
--   FORMATO_PREFIJO, FORMATO_SUFIJO  (cubiertos por COMPARAR_CAMPO con
--      operadores EMPIEZA_CON / TERMINA_CON respectivamente)
--
--   FORMATO_NO_CONTIENE  (negacion de FORMATO_CONTIENE; usar
--      COMPARAR_CAMPO con un operador inverso si se necesita en el futuro)
--
--   FORMATO_MAYUSCULAS, FORMATO_ALFANUMERICO, FORMATO_SIN_ESPACIOS  (rara
--      vez utiles, expandibles con COMPARAR_CAMPO + regex en su momento)
--
--   FORMATO_VALOR_DISTINTO, FORMATO_NO_EN_LISTA  (cubiertos por
--      COMPARAR_CAMPO con operadores DISTINTO / negacion de EN_LISTA)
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
-- 1) PREVIEW: que reglas se borrarian
-- =====================================================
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

PRINT '';
PRINT 'Reglas obsoletas detectadas en ReglasComentarioTemp:';
SELECT IdReglaComentario, Codigo, TipoValidacion, Severidad, Activa, Descripcion
FROM   ReglasComentarioTemp
WHERE  TipoValidacion IN (SELECT Tipo FROM @TiposObsoletos)
ORDER  BY TipoValidacion, Codigo;

-- =====================================================
-- 2) DELETE (descomenta despues de revisar el preview)
-- =====================================================
/*
DELETE FROM ReglasValidacion
WHERE  TipoValidacion IN (SELECT Tipo FROM @TiposObsoletos);
PRINT CONCAT('  ReglasValidacion: ', @@ROWCOUNT, ' filas borradas.');

DELETE FROM ReglasComentario
WHERE  TipoValidacion IN (SELECT Tipo FROM @TiposObsoletos);
PRINT CONCAT('  ReglasComentario: ', @@ROWCOUNT, ' filas borradas.');

DELETE FROM ReglasComentarioTemp
WHERE  TipoValidacion IN (SELECT Tipo FROM @TiposObsoletos);
PRINT CONCAT('  ReglasComentarioTemp: ', @@ROWCOUNT, ' filas borradas.');
*/

PRINT '';
PRINT 'Preview completado. Para aplicar el borrado, descomenta el bloque DELETE.';
