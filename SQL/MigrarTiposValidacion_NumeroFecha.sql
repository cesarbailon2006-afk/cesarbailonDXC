-- =============================================================================
-- MigrarTiposValidacion_NumeroFecha.sql
-- -----------------------------------------------------------------------------
-- Migra los tipos de validacion antiguos a sus equivalentes nuevos cuando la
-- semantica del predicado disparador coincide. NO todos los nombres antiguos
-- tienen un mapeo limpio a los nuevos: solo migramos los que SI son
-- equivalentes para no introducir bugs de comportamiento (la regla en BD
-- empezaria a disparar en los casos opuestos).
--
-- Equivalencias migrables:
--
--   FORMATO_DECIMAL_POSITIVO  -> FORMATO_NUMERO_MAYOR_QUE  (limite=0)
--       Antiguo dispara si valor <= 0; nuevo con limite=0 dispara si valor <= 0. OK.
--
--   FORMATO_FECHA_FUTURA      -> FORMATO_FECHA_MENOR_QUE   (referencia=ahora)
--       Antiguo dispara si fecha > Now (la fecha esta en el futuro = error).
--       Nuevo con ref=Now dispara si fecha >= Now. Equivalente practico
--       (la diferencia solo aplica al instante exacto de Now, irrelevante).
--
-- NO migrables automaticamente:
--
--   FORMATO_DECIMAL_NEGATIVO  ->  (no hay equivalente directo)
--       Antiguo dispara si valor < 0 ("no aceptamos negativos"). El mas
--       parecido seria un COMPARAR_CAMPO con operador MENOR y Parametro2=0,
--       pero requiere reescribir la regla. Mientras tanto el switch del
--       validador conserva el evaluador propio EvalDecimalNegativo, asi que
--       las reglas existentes siguen funcionando con su semantica original.
--
-- Diseno:
--   - Las reglas migradas dejan Parametro1 = NULL para que el evaluador use el
--     limite/referencia implicito (0 numerico, fecha actual). Esto preserva
--     exactamente el comportamiento original sin requerir editar cada regla.
--
-- IDEMPOTENTE: cada UPDATE busca solo el nombre antiguo. Si se reejecuta no
-- afecta a las filas ya migradas.
-- =============================================================================

SET NOCOUNT ON;
PRINT 'Migracion de tipos: DECIMAL_POSITIVO -> NUMERO_MAYOR_QUE, FECHA_FUTURA -> FECHA_MENOR_QUE';

-- =====================================================
-- 1) ReglasValidacion (reglas generales)
-- =====================================================
PRINT '  ReglasValidacion: actualizando nombres legacy migrables...';

UPDATE ReglasValidacion
SET    TipoValidacion = 'FORMATO_NUMERO_MAYOR_QUE'
WHERE  TipoValidacion = 'FORMATO_DECIMAL_POSITIVO';
PRINT  CONCAT('    DECIMAL_POSITIVO -> NUMERO_MAYOR_QUE: ', @@ROWCOUNT, ' filas.');

UPDATE ReglasValidacion
SET    TipoValidacion = 'FORMATO_FECHA_MENOR_QUE'
WHERE  TipoValidacion = 'FORMATO_FECHA_FUTURA';
PRINT  CONCAT('    FECHA_FUTURA     -> FECHA_MENOR_QUE:  ', @@ROWCOUNT, ' filas.');

PRINT '';
PRINT 'NOTA: las reglas con FORMATO_DECIMAL_NEGATIVO NO se migran automaticamente.';
PRINT '      No hay equivalente directo entre el antiguo (dispara si valor < 0) y los';
PRINT '      nuevos (que disparan cuando NO se cumple un predicado de orden). El';
PRINT '      switch del validador mantiene el evaluador propio EvalDecimalNegativo,';
PRINT '      asi que esas reglas siguen funcionando con su semantica original.';

-- =====================================================
-- 2) Verificacion: ver que sigue habiendo
-- =====================================================
PRINT '';
PRINT 'Verificacion: reglas con tipos legacy aun en BD';

SELECT TipoValidacion, COUNT(*) AS Filas
FROM   ReglasValidacion
WHERE  TipoValidacion IN ('FORMATO_DECIMAL_NEGATIVO','FORMATO_DECIMAL_POSITIVO','FORMATO_FECHA_FUTURA')
GROUP  BY TipoValidacion;

PRINT 'Migracion completada.';
