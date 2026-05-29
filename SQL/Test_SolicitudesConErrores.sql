-- =============================================================================
-- Test: 5 solicitudes con errores reales para ver la IA en accion.
-- Datos basados en una fila autentica de GTOR (Eduard Casagolda / Estaun Carlos).
--
-- Idempotente: se puede correr varias veces sin duplicar nada.
-- Los IDs de prueba estan en el rango 9999001-9999005 para no chocar
-- con datos reales.
--
-- COMO USARLO:
--   1. Abre este fichero en MySQL Workbench.
--   2. Asegurate de que estas en la BD validador_solicitud_db.
--   3. Click en el rayo amarillo (Execute) para correr todo.
--   4. En Project_DXC ve a /SolicitudesPendientes y veras:
--        - 1 solicitud en "Validas" (la fila 1 de control)
--        - 4 solicitudes con bombilla verde en "Con Errores"
-- =============================================================================

USE validador_solicitud_db;

-- ---------------------------------------------------------------------------
-- 1. Asegurar que la regla OBL-013 (SUBTIPO_VALIDO) esta en la BD.
--    Si tu BD viene del seed antiguo ya la tendra. Si no, la insertamos.
--    El switch del validador (Services/Validador_solicitud.cs) ya conoce
--    el TipoValidacion="SUBTIPO_VALIDO" gracias a los cambios recientes.
-- ---------------------------------------------------------------------------
INSERT IGNORE INTO reglasvalidacion
    (Codigo, Campo, Tabla, Severidad, Descripcion, TipoValidacion,
     CampoRuta, Parametro1, Parametro2, Activa, Orden)
VALUES
    ('OBL-013', 'RequestSubtype', 'Solicitudes', 'ERROR',
     'Request Subtype no coincide con ningun subtipo valido del catalogo',
     'SUBTIPO_VALIDO', 'RequestSubtype', NULL, NULL, 1, 13);

-- ---------------------------------------------------------------------------
-- 2. Insertar 4 subtipos con TYPOS deliberados, marcados como Activo=0.
--    Asi quedan en la tabla (satisfacen la FK desde Solicitudes) pero NO
--    aparecen en ObtenerSubtiposActivosAsync(), que es lo que el validador
--    consulta para decidir si fallan o no.
-- ---------------------------------------------------------------------------
INSERT IGNORE INTO subtiposvalidos (Codigo, Activo, EsFestivo, EsFinDeSemana) VALUES
    -- Capa 1 fuzzy: faltan 2 letras al final
    ('ES ON CALL WEEK NORMAL CYA - DISP SEMANA ORDINAR', 0, 0, 0),
    -- Capa 1 fuzzy: todo en minusculas
    ('es on call week normal cya - disp semana ordinario', 0, 0, 0),
    -- Capa 2 embeddings: forma distinta, mismo significado
    ('DISPONIBILIDAD SEMANAL ORDINARIA', 0, 0, 0),
    -- Capa 1 fuzzy: prefijo "ES " omitido
    ('ON CALL WEEK NORMAL CYA - DISP SEMANA ORDINARIO', 0, 0, 0);

-- Asegurar que el subtipo correcto existe y esta activo (para la fila 1 control).
INSERT INTO subtiposvalidos (Codigo, Activo, EsFestivo, EsFinDeSemana)
VALUES ('ES ON CALL WEEK NORMAL CYA - DISP SEMANA ORDINARIO', 1, 0, 0)
ON DUPLICATE KEY UPDATE Activo = 1;

-- ---------------------------------------------------------------------------
-- 3. Asegurar catalogos de Empleado, Manager, Status y CodigoPago.
--    Si ya estaban (ej. desde la importacion de GTOR), IGNORE no hace nada.
-- ---------------------------------------------------------------------------
INSERT IGNORE INTO empleados
    (IdEmpleado, NombreEmpleado, EmployeeEmail, CurrentEmployeePayrule, CurrentEmployeeAccrualProfile)
VALUES
    (11708637, 'Casagolda Figuls, Eduard', 'eduard.casagolda@dxc.com',
     'ES HP CONSULT', 'ES Vacation Annual 23');

INSERT IGNORE INTO managers (ManagerID, ManagerName, ManagerEmail)
VALUES (80042418, 'Estaun Munoz, Carlos', 'carlos.estaun@dxc.com');

INSERT IGNORE INTO currentrequeststatus (Nombre) VALUES ('SUBMITTED');

INSERT IGNORE INTO codigosdepago (Codigo) VALUES ('DISPON SEMANAL ORDINARIA CYA');

-- ---------------------------------------------------------------------------
-- 4. Resolver IDs (algunos son AUTO_INCREMENT) a variables locales.
-- ---------------------------------------------------------------------------
SET @id_emp := 11708637;
SET @id_mgr := 80042418;

SET @id_status := (SELECT IdCurrentRequestStatus FROM currentrequeststatus WHERE Nombre = 'SUBMITTED' LIMIT 1);
SET @id_codigo := (SELECT IdCodigoDePago FROM codigosdepago WHERE Codigo = 'DISPON SEMANAL ORDINARIA CYA' LIMIT 1);

SET @id_subtipo_correcto := (SELECT IdSubtipo FROM subtiposvalidos
    WHERE Codigo = 'ES ON CALL WEEK NORMAL CYA - DISP SEMANA ORDINARIO' LIMIT 1);
SET @id_subtipo_typo1 := (SELECT IdSubtipo FROM subtiposvalidos
    WHERE Codigo = 'ES ON CALL WEEK NORMAL CYA - DISP SEMANA ORDINAR' LIMIT 1);
SET @id_subtipo_typo2 := (SELECT IdSubtipo FROM subtiposvalidos
    WHERE Codigo = 'es on call week normal cya - disp semana ordinario' LIMIT 1);
SET @id_subtipo_typo3 := (SELECT IdSubtipo FROM subtiposvalidos
    WHERE Codigo = 'DISPONIBILIDAD SEMANAL ORDINARIA' LIMIT 1);
SET @id_subtipo_typo4 := (SELECT IdSubtipo FROM subtiposvalidos
    WHERE Codigo = 'ON CALL WEEK NORMAL CYA - DISP SEMANA ORDINARIO' LIMIT 1);

-- ---------------------------------------------------------------------------
-- 5. Borrar previas de prueba (idempotencia) y volver a insertar.
-- ---------------------------------------------------------------------------
DELETE FROM detallesolicitud WHERE IdSolicitud BETWEEN 9999001 AND 9999005;
DELETE FROM solicitudes      WHERE IdSolicitud BETWEEN 9999001 AND 9999005;

-- ---------------------------------------------------------------------------
-- 6. Insertar 5 solicitudes de prueba con sus FKs.
--
--   Fila    Subtipo                                                         Capa IA esperada
--   -----   ------------------------------------------------------          -----------------
--   9999001 ES ON CALL WEEK NORMAL CYA - DISP SEMANA ORDINARIO (correcto)   ninguna (sana)
--   9999002 ES ON CALL WEEK NORMAL CYA - DISP SEMANA ORDINAR  (typo)        Capa 1 fuzzy
--   9999003 es on call week normal cya - disp semana ordinario (lower)     Capa 1 fuzzy
--   9999004 DISPONIBILIDAD SEMANAL ORDINARIA           (forma distinta)     Capa 2 embeddings
--   9999005 ON CALL WEEK NORMAL CYA - DISP SEMANA ORDINARIO (sin prefijo)   Capa 1 fuzzy
-- ---------------------------------------------------------------------------
INSERT INTO solicitudes
    (IdSolicitud, IdEmpleado, ManagerID, RequestType, IdSubtipo,
     DateCreated, DateFirstSubmitted, DaysSinceFirstSubmission,
     IdCurrentRequestStatus, CurrentRequestStatusDate, CurrentRequestStatusDesc, Validada)
VALUES
    (9999001, @id_emp, @id_mgr, 'GLOBAL_TIME_OFF', @id_subtipo_correcto,
     NOW(), NOW(), 0, @id_status, NOW(), 'Submitted by the employee', 0),
    (9999002, @id_emp, @id_mgr, 'GLOBAL_TIME_OFF', @id_subtipo_typo1,
     NOW(), NOW(), 0, @id_status, NOW(), 'Submitted by the employee', 0),
    (9999003, @id_emp, @id_mgr, 'GLOBAL_TIME_OFF', @id_subtipo_typo2,
     NOW(), NOW(), 0, @id_status, NOW(), 'Submitted by the employee', 0),
    (9999004, @id_emp, @id_mgr, 'GLOBAL_TIME_OFF', @id_subtipo_typo3,
     NOW(), NOW(), 0, @id_status, NOW(), 'Submitted by the employee', 0),
    (9999005, @id_emp, @id_mgr, 'GLOBAL_TIME_OFF', @id_subtipo_typo4,
     NOW(), NOW(), 0, @id_status, NOW(), 'Submitted by the employee', 0);

-- ---------------------------------------------------------------------------
-- 7. Insertar el detalle de cada solicitud (FK -> Solicitudes).
-- ---------------------------------------------------------------------------
INSERT INTO detallesolicitud
    (IdSolicitud, FechaInicio, FechaFin, HoraInicio, IdCodigoDePago,
     AmountInHours, SymbolicSourceType, SymbolicAmountType, UnavailableAmountHours,
     OverrideShift, CreateOpenShift, AutomaticApproval, CommentsNotes)
VALUES
    (9999001, CURDATE(), CURDATE(), NULL, @id_codigo, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0,
     'Test fila 1: SANA - todos los campos correctos, ira a Validas'),
    (9999002, CURDATE(), CURDATE(), NULL, @id_codigo, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0,
     'Test fila 2: subtipo con typo (le faltan 2 letras), capa 1 fuzzy'),
    (9999003, CURDATE(), CURDATE(), NULL, @id_codigo, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0,
     'Test fila 3: subtipo en minusculas, capa 1 fuzzy'),
    (9999004, CURDATE(), CURDATE(), NULL, @id_codigo, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0,
     'Test fila 4: subtipo expresado distinto pero mismo significado, capa 2 embeddings'),
    (9999005, CURDATE(), CURDATE(), NULL, @id_codigo, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0,
     'Test fila 5: subtipo sin el prefijo ES, capa 1 fuzzy');

-- ---------------------------------------------------------------------------
-- 8. Verificacion: estado final.
-- ---------------------------------------------------------------------------
SELECT
    'Datos de test cargados' AS estado,
    (SELECT COUNT(*) FROM solicitudes      WHERE IdSolicitud BETWEEN 9999001 AND 9999005) AS solicitudes,
    (SELECT COUNT(*) FROM detallesolicitud WHERE IdSolicitud BETWEEN 9999001 AND 9999005) AS detalles,
    (SELECT COUNT(*) FROM subtiposvalidos  WHERE Activo = 0 AND Codigo LIKE '%DISP%' OR Codigo LIKE '%DISPON%' OR Codigo LIKE '%on call week normal%') AS subtipos_typo_inactivos;
