-- =============================================================================
-- Demo para la exposicion: 6 solicitudes con datos reales del GTOR.
--
--   3 solicitudes "correctas"  -> apareceran en "Solicitudes Validas"
--   3 solicitudes "con error"  -> apareceran en "Solicitudes con Errores",
--                                 cada una con bombilla verde IA distinta.
--
-- Empleados/managers/subtipos distintos para que la exposicion sea variada.
-- Idempotente: se puede correr varias veces sin duplicar.
-- IDs reservados: 9999100-9999105.
-- =============================================================================

USE validador_solicitud_db;

-- ---------------------------------------------------------------------------
-- 1. Asegurar que la regla OBL-013 (SUBTIPO_VALIDO) existe.
-- ---------------------------------------------------------------------------
INSERT IGNORE INTO reglasvalidacion
    (Codigo, Campo, Tabla, Severidad, Descripcion, TipoValidacion,
     CampoRuta, Parametro1, Parametro2, Activa, Orden)
VALUES
    ('OBL-013', 'RequestSubtype', 'Solicitudes', 'ERROR',
     'Request Subtype no coincide con ningun subtipo valido del catalogo',
     'SUBTIPO_VALIDO', 'RequestSubtype', NULL, NULL, 1, 13);

-- ---------------------------------------------------------------------------
-- 2. Insertar SUBTIPOS:
--    - Los 3 correctos los aseguramos como Activo=1 (catalogo activo).
--    - Los 3 con typo los insertamos con Activo=0 -> NO estan en el catalogo
--      activo del validador, por lo que SUBTIPO_VALIDO dispara error.
-- ---------------------------------------------------------------------------
INSERT INTO subtiposvalidos (Codigo, Activo, EsFestivo, EsFinDeSemana)
VALUES
    ('ES ON CALL WEEK NORMAL CYA - DISP SEMANA ORDINARIO', 1, 0, 1),
    ('ES SERV TIME DAY CYA - UTS ORDINARIA DIA',           1, 0, 0),
    ('ES ON CALL DAY WEEKEND CYA-DISP DIARIA FIN DE SEM',  1, 0, 1)
ON DUPLICATE KEY UPDATE Activo = 1;

INSERT IGNORE INTO subtiposvalidos (Codigo, Activo, EsFestivo, EsFinDeSemana)
VALUES
    -- Capa 1 fuzzy: faltan 2 letras al final (ORDINAR vs ORDINARIO)
    ('ES ON CALL WEEK NORMAL CYA - DISP SEMANA ORDINAR',  0, 0, 0),
    -- Capa 1 fuzzy con mayus/minus: el catalogo es case-sensitive
    ('es serv time day cya - uts ordinaria dia',          0, 0, 0),
    -- Capa 2 embeddings: forma distinta, mismo significado semantico
    ('GUARDIA DIARIA FIN DE SEMANA',                       0, 0, 0);

-- ---------------------------------------------------------------------------
-- 3. Empleados, managers, status y codigos (idempotente).
-- ---------------------------------------------------------------------------
INSERT IGNORE INTO empleados
    (IdEmpleado, NombreEmpleado, EmployeeEmail, CurrentEmployeePayrule, CurrentEmployeeAccrualProfile)
VALUES
    (11708637, 'Casagolda Figuls, Eduard',    'eduard.casagolda@dxc.com', 'ES HP CONSULT', 'ES Vacation Annual 23'),
    (11776073, 'Garcia Perez, Martin',        'martin.garcia@dxc.com',     'ES HP CONSULT', 'ES Vacation Annual 23'),
    (80116547, 'Martin, Paul J',              'paul.martin@dxc.com',       'ES HP CONSULT', 'ES Vacation Annual 23');

INSERT IGNORE INTO managers (ManagerID, ManagerName, ManagerEmail)
VALUES
    (80042418, 'Estaun Munoz, Carlos',  'carlos.estaun@dxc.com'),
    (80042419, 'Colas Larrayad, Victor', 'victor.colas@dxc.com'),
    (80042420, 'Bello Fernandez, Jose Javier', 'jose.bello@dxc.com');

INSERT IGNORE INTO currentrequeststatus (Nombre) VALUES ('SUBMITTED');

INSERT IGNORE INTO codigosdepago (Codigo) VALUES
    ('DISPON SEMANAL ORDINARIA CYA'),
    ('UTS ORDINARIA DIA CYA'),
    ('DISPON DIARIA FIN DE SEM CYA');

-- ---------------------------------------------------------------------------
-- 4. Variables con los IDs resueltos.
-- ---------------------------------------------------------------------------
SET @id_status := (SELECT IdCurrentRequestStatus FROM currentrequeststatus
                   WHERE Nombre = 'SUBMITTED' LIMIT 1);

SET @codigo_disp_sem := (SELECT IdCodigoDePago FROM codigosdepago WHERE Codigo = 'DISPON SEMANAL ORDINARIA CYA' LIMIT 1);
SET @codigo_uts_dia  := (SELECT IdCodigoDePago FROM codigosdepago WHERE Codigo = 'UTS ORDINARIA DIA CYA' LIMIT 1);
SET @codigo_disp_fds := (SELECT IdCodigoDePago FROM codigosdepago WHERE Codigo = 'DISPON DIARIA FIN DE SEM CYA' LIMIT 1);

-- Subtipos correctos (Activo=1)
SET @sub_ok_disp_sem := (SELECT IdSubtipo FROM subtiposvalidos WHERE Codigo = 'ES ON CALL WEEK NORMAL CYA - DISP SEMANA ORDINARIO' LIMIT 1);
SET @sub_ok_uts_dia  := (SELECT IdSubtipo FROM subtiposvalidos WHERE Codigo = 'ES SERV TIME DAY CYA - UTS ORDINARIA DIA' LIMIT 1);
SET @sub_ok_disp_fds := (SELECT IdSubtipo FROM subtiposvalidos WHERE Codigo = 'ES ON CALL DAY WEEKEND CYA-DISP DIARIA FIN DE SEM' LIMIT 1);

-- Subtipos con typo (Activo=0)
SET @sub_err_fuzzy  := (SELECT IdSubtipo FROM subtiposvalidos WHERE Codigo = 'ES ON CALL WEEK NORMAL CYA - DISP SEMANA ORDINAR' LIMIT 1);
SET @sub_err_case   := (SELECT IdSubtipo FROM subtiposvalidos WHERE Codigo = 'es serv time day cya - uts ordinaria dia' LIMIT 1);
SET @sub_err_embed  := (SELECT IdSubtipo FROM subtiposvalidos WHERE Codigo = 'GUARDIA DIARIA FIN DE SEMANA' LIMIT 1);

-- ---------------------------------------------------------------------------
-- 5. Limpiar previas y volver a insertar.
-- ---------------------------------------------------------------------------
DELETE FROM detallesolicitud WHERE IdSolicitud BETWEEN 9999100 AND 9999105;
DELETE FROM solicitudes      WHERE IdSolicitud BETWEEN 9999100 AND 9999105;

-- ---------------------------------------------------------------------------
-- 6. Insertar 6 SOLICITUDES.
--
--   3 CORRECTAS (iran a "Solicitudes Validas")
--   --------------------------------------------
--    9999100 - Eduard Casagolda  + Estaun Carlos   + ON CALL WEEK NORMAL  + DISPON SEMANAL ORDINARIA
--    9999101 - Martin Garcia     + Colas Victor    + SERV TIME DAY        + UTS ORDINARIA DIA
--    9999102 - Paul J Martin     + Bello Jose      + ON CALL DAY WEEKEND  + DISPON DIARIA FIN DE SEM
--
--   3 CON ERROR (iran a "Solicitudes con Errores" + bombilla IA)
--   ------------------------------------------------------------
--    9999103 - subtipo typo "...DISP SEMANA ORDINAR"      -> capa 1 fuzzy
--    9999104 - subtipo en minusculas                       -> capa 1 fuzzy (case)
--    9999105 - subtipo "GUARDIA DIARIA FIN DE SEMANA"      -> capa 2 embeddings
-- ---------------------------------------------------------------------------

INSERT INTO solicitudes
    (IdSolicitud, IdEmpleado, ManagerID, RequestType, IdSubtipo,
     DateCreated, DateFirstSubmitted, DaysSinceFirstSubmission,
     IdCurrentRequestStatus, CurrentRequestStatusDate, CurrentRequestStatusDesc, Validada)
VALUES
    -- ===== CORRECTAS =====
    (9999100, 11708637, 80042418, 'GLOBAL_TIME_OFF', @sub_ok_disp_sem,
     NOW(), NOW(), 0, @id_status, NOW(), 'Submitted by the employee', 0),

    (9999101, 11776073, 80042419, 'GLOBAL_TIME_OFF', @sub_ok_uts_dia,
     NOW(), NOW(), 0, @id_status, NOW(), 'Submitted by the employee', 0),

    (9999102, 80116547, 80042420, 'GLOBAL_TIME_OFF', @sub_ok_disp_fds,
     NOW(), NOW(), 0, @id_status, NOW(), 'Submitted by the employee', 0),

    -- ===== CON ERROR =====
    (9999103, 11708637, 80042418, 'GLOBAL_TIME_OFF', @sub_err_fuzzy,
     NOW(), NOW(), 0, @id_status, NOW(), 'Submitted by the employee', 0),

    (9999104, 11776073, 80042419, 'GLOBAL_TIME_OFF', @sub_err_case,
     NOW(), NOW(), 0, @id_status, NOW(), 'Submitted by the employee', 0),

    (9999105, 80116547, 80042420, 'GLOBAL_TIME_OFF', @sub_err_embed,
     NOW(), NOW(), 0, @id_status, NOW(), 'Submitted by the employee', 0);

-- ---------------------------------------------------------------------------
-- 7. Insertar DETALLES (FK -> Solicitudes).
-- ---------------------------------------------------------------------------
INSERT INTO detallesolicitud
    (IdSolicitud, FechaInicio, FechaFin, HoraInicio, IdCodigoDePago,
     AmountInHours, SymbolicSourceType, SymbolicAmountType, UnavailableAmountHours,
     OverrideShift, CreateOpenShift, AutomaticApproval, CommentsNotes)
VALUES
    -- CORRECTAS
    (9999100, CURDATE(), CURDATE(), NULL, @codigo_disp_sem, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0,
     'DEMO 1/6: Guardia semanal ordinaria - solicitud correcta'),
    (9999101, CURDATE(), CURDATE(), NULL, @codigo_uts_dia,  0, 'FIXED', 'FULL_DAY',  8, 0, 0, 0,
     'DEMO 2/6: UTS ordinaria dia - solicitud correcta'),
    (9999102, CURDATE(), CURDATE(), NULL, @codigo_disp_fds, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0,
     'DEMO 3/6: Guardia fin de semana - solicitud correcta'),

    -- CON ERROR
    (9999103, CURDATE(), CURDATE(), NULL, @codigo_disp_sem, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0,
     'DEMO 4/6: subtipo con typo - debe disparar capa 1 fuzzy'),
    (9999104, CURDATE(), CURDATE(), NULL, @codigo_uts_dia,  0, 'FIXED', 'FULL_DAY',  8, 0, 0, 0,
     'DEMO 5/6: subtipo en minusculas - debe disparar capa 1 fuzzy con case'),
    (9999105, CURDATE(), CURDATE(), NULL, @codigo_disp_fds, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0,
     'DEMO 6/6: subtipo expresado distinto - debe disparar capa 2 embeddings');

-- ---------------------------------------------------------------------------
-- 8. Resumen final.
-- ---------------------------------------------------------------------------
SELECT
    'Demo cargada para exposicion' AS estado,
    (SELECT COUNT(*) FROM solicitudes      WHERE IdSolicitud BETWEEN 9999100 AND 9999105) AS solicitudes,
    (SELECT COUNT(*) FROM detallesolicitud WHERE IdSolicitud BETWEEN 9999100 AND 9999105) AS detalles,
    (SELECT COUNT(*) FROM solicitudes      WHERE IdSolicitud BETWEEN 9999100 AND 9999102) AS correctas,
    (SELECT COUNT(*) FROM solicitudes      WHERE IdSolicitud BETWEEN 9999103 AND 9999105) AS con_errores;
