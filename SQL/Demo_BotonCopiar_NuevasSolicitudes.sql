-- =============================================================================
-- Demo del NUEVO boton "Copiar sugerencia IA" en la vista Editar.
--
-- Crea 6 solicitudes erroneas con distintos tipos de error para que cada
-- una active una capa de IA distinta y el manager pueda probar el boton:
--
--   9999200 - typo subtipo (1 letra)             -> Capa 1 fuzzy 98%
--   9999201 - manager con typo                    -> Capa 1 fuzzy 85%
--   9999202 - codigo de pago con typo             -> Capa 1 fuzzy 98%
--   9999203 - subtipo parafrasis en espanol       -> Capa 2 embeddings 85%
--   9999204 - manager con orden cambiado          -> Capa 1/2
--   9999205 - codigo de pago en minusculas        -> Capa 1 fuzzy case
--
-- IDs reservados: 9999200-9999205 (distintos del demo principal 9999100-9999105).
-- Idempotente: se puede correr varias veces sin duplicar.
-- =============================================================================

USE validador_solicitud_db;

-- ---------------------------------------------------------------------------
-- 1. Catalogos: insertar las versiones "validas" (Activo=1) si no estan.
-- ---------------------------------------------------------------------------
INSERT INTO subtiposvalidos (Codigo, Activo, EsFestivo, EsFinDeSemana)
VALUES
    ('ES ON CALL WEEK NORMAL CYA - DISP SEMANA ORDINARIO', 1, 0, 1),
    ('ES SERV TIME DAY CYA - UTS ORDINARIA DIA',           1, 0, 0),
    ('ES ON CALL DAY WEEKEND CYA-DISP DIARIA FIN DE SEM',  1, 0, 1)
ON DUPLICATE KEY UPDATE Activo = 1;

-- Subtipos con typo (Activo=0)
INSERT IGNORE INTO subtiposvalidos (Codigo, Activo, EsFestivo, EsFinDeSemana)
VALUES
    -- Capa 1 fuzzy: falta letras finales (ORDINARI vs ORDINARIO)
    ('ES ON CALL WEEK NORMAL CYA - DISP SEMANA ORDINARI',  0, 0, 0),
    -- Capa 2 embeddings: misma idea expresada en espanol
    ('DISPONIBILIDAD DIARIA FIN DE SEMANA',                 0, 0, 0);

-- Codigos de pago "correctos"
INSERT IGNORE INTO codigosdepago (Codigo) VALUES
    ('DISPON SEMANAL ORDINARIA CYA'),
    ('UTS ORDINARIA DIA CYA'),
    ('DISPON DIARIA FIN DE SEM CYA');

-- Codigos de pago con typo (los anadimos como "validos" para poder referenciarlos
-- pero el validador los marcara como error porque no estan en el catalogo activo)
-- Aqui los anadimos a tabla para poder asignarlos a la solicitud.
INSERT IGNORE INTO codigosdepago (Codigo) VALUES
    ('DISPON SEMNAL ORDINARIA CYA'),    -- typo: SEMNAL en lugar de SEMANAL
    ('uts ordinaria dia cya');           -- minusculas

-- ---------------------------------------------------------------------------
-- 2. Managers con typo (Activo=0)
-- ---------------------------------------------------------------------------
INSERT IGNORE INTO managers (ManagerID, ManagerName, ManagerEmail) VALUES
    (80042418, 'Estaun Munoz, Carlos',  'carlos.estaun@dxc.com'),
    (80042419, 'Colas Larrayad, Victor', 'victor.colas@dxc.com'),
    (80042420, 'Bello Fernandez, Jose Javier', 'jose.bello@dxc.com');

-- Managers con typo en el nombre (NOT NULL, por eso van como managers nuevos)
INSERT IGNORE INTO managers (ManagerID, ManagerName, ManagerEmail) VALUES
    (80049999, 'Estaun Munos, Carlos',         'carlos.estaun@dxc.com'),    -- typo: Munos
    (80049998, 'Victor Colas Larrayad',         'victor.colas@dxc.com');    -- orden cambiado

-- ---------------------------------------------------------------------------
-- 3. Empleados, status (idempotente).
-- ---------------------------------------------------------------------------
INSERT IGNORE INTO empleados
    (IdEmpleado, NombreEmpleado, EmployeeEmail, CurrentEmployeePayrule, CurrentEmployeeAccrualProfile)
VALUES
    (11708637, 'Casagolda Figuls, Eduard',    'eduard.casagolda@dxc.com', 'ES HP CONSULT', 'ES Vacation Annual 23'),
    (11776073, 'Garcia Perez, Martin',        'martin.garcia@dxc.com',     'ES HP CONSULT', 'ES Vacation Annual 23'),
    (80116547, 'Martin, Paul J',              'paul.martin@dxc.com',       'ES HP CONSULT', 'ES Vacation Annual 23');

INSERT IGNORE INTO currentrequeststatus (Nombre) VALUES ('SUBMITTED');

-- ---------------------------------------------------------------------------
-- 4. Variables con los IDs resueltos.
-- ---------------------------------------------------------------------------
SET @id_status := (SELECT IdCurrentRequestStatus FROM currentrequeststatus
                   WHERE Nombre = 'SUBMITTED' LIMIT 1);

-- Codigos OK
SET @cp_ok_disp_sem := (SELECT IdCodigoDePago FROM codigosdepago WHERE Codigo = 'DISPON SEMANAL ORDINARIA CYA' LIMIT 1);
SET @cp_ok_uts_dia  := (SELECT IdCodigoDePago FROM codigosdepago WHERE Codigo = 'UTS ORDINARIA DIA CYA' LIMIT 1);
SET @cp_ok_disp_fds := (SELECT IdCodigoDePago FROM codigosdepago WHERE Codigo = 'DISPON DIARIA FIN DE SEM CYA' LIMIT 1);

-- Codigos con typo
SET @cp_err_typo   := (SELECT IdCodigoDePago FROM codigosdepago WHERE Codigo = 'DISPON SEMNAL ORDINARIA CYA' LIMIT 1);
SET @cp_err_case   := (SELECT IdCodigoDePago FROM codigosdepago WHERE Codigo = 'uts ordinaria dia cya' LIMIT 1);

-- Subtipos OK
SET @sub_ok_disp_sem := (SELECT IdSubtipo FROM subtiposvalidos WHERE Codigo = 'ES ON CALL WEEK NORMAL CYA - DISP SEMANA ORDINARIO' LIMIT 1);
SET @sub_ok_uts_dia  := (SELECT IdSubtipo FROM subtiposvalidos WHERE Codigo = 'ES SERV TIME DAY CYA - UTS ORDINARIA DIA' LIMIT 1);
SET @sub_ok_disp_fds := (SELECT IdSubtipo FROM subtiposvalidos WHERE Codigo = 'ES ON CALL DAY WEEKEND CYA-DISP DIARIA FIN DE SEM' LIMIT 1);

-- Subtipos con typo
SET @sub_err_typo    := (SELECT IdSubtipo FROM subtiposvalidos WHERE Codigo = 'ES ON CALL WEEK NORMAL CYA - DISP SEMANA ORDINARI' LIMIT 1);
SET @sub_err_embed   := (SELECT IdSubtipo FROM subtiposvalidos WHERE Codigo = 'DISPONIBILIDAD DIARIA FIN DE SEMANA' LIMIT 1);

-- ---------------------------------------------------------------------------
-- 5. Limpiar previas y volver a insertar.
-- ---------------------------------------------------------------------------
DELETE FROM detallesolicitud WHERE IdSolicitud BETWEEN 9999200 AND 9999205;
DELETE FROM solicitudes      WHERE IdSolicitud BETWEEN 9999200 AND 9999205;

-- ---------------------------------------------------------------------------
-- 6. Insertar 6 SOLICITUDES con distintos tipos de error.
--
--   9999200 - Casagolda + Carlos    + subtipo typo "ORDINARI"   -> Capa 1 fuzzy
--   9999201 - Martin G  + "Munos"   + subtipo correcto           -> Capa 1 fuzzy (manager)
--   9999202 - Paul J    + Jose      + codigo pago typo "SEMNAL"  -> Capa 1 fuzzy
--   9999203 - Casagolda + Carlos    + subtipo parafrasis ES      -> Capa 2 embeddings
--   9999204 - Martin G  + orden cmb + subtipo correcto           -> Capa 1/2 (manager)
--   9999205 - Paul J    + Jose      + codigo en minusculas       -> Capa 1 fuzzy case
-- ---------------------------------------------------------------------------

INSERT INTO solicitudes
    (IdSolicitud, IdEmpleado, ManagerID, RequestType, IdSubtipo,
     DateCreated, DateFirstSubmitted, DaysSinceFirstSubmission,
     IdCurrentRequestStatus, CurrentRequestStatusDate, CurrentRequestStatusDesc, Validada)
VALUES
    -- 9999200: subtipo typo
    (9999200, 11708637, 80042418, 'GLOBAL_TIME_OFF', @sub_err_typo,
     NOW(), NOW(), 0, @id_status, NOW(), 'Submitted by the employee', 0),

    -- 9999201: manager con typo
    (9999201, 11776073, 80049999, 'GLOBAL_TIME_OFF', @sub_ok_uts_dia,
     NOW(), NOW(), 0, @id_status, NOW(), 'Submitted by the employee', 0),

    -- 9999202: codigo de pago typo (en detallesolicitud)
    (9999202, 80116547, 80042420, 'GLOBAL_TIME_OFF', @sub_ok_disp_sem,
     NOW(), NOW(), 0, @id_status, NOW(), 'Submitted by the employee', 0),

    -- 9999203: subtipo parafrasis (embeddings)
    (9999203, 11708637, 80042418, 'GLOBAL_TIME_OFF', @sub_err_embed,
     NOW(), NOW(), 0, @id_status, NOW(), 'Submitted by the employee', 0),

    -- 9999204: manager con orden cambiado
    (9999204, 11776073, 80049998, 'GLOBAL_TIME_OFF', @sub_ok_uts_dia,
     NOW(), NOW(), 0, @id_status, NOW(), 'Submitted by the employee', 0),

    -- 9999205: codigo de pago en minusculas
    (9999205, 80116547, 80042420, 'GLOBAL_TIME_OFF', @sub_ok_uts_dia,
     NOW(), NOW(), 0, @id_status, NOW(), 'Submitted by the employee', 0);

-- ---------------------------------------------------------------------------
-- 7. Insertar DETALLES (FK -> Solicitudes).
-- ---------------------------------------------------------------------------
INSERT INTO detallesolicitud
    (IdSolicitud, FechaInicio, FechaFin, HoraInicio, IdCodigoDePago,
     AmountInHours, SymbolicSourceType, SymbolicAmountType, UnavailableAmountHours,
     OverrideShift, CreateOpenShift, AutomaticApproval, CommentsNotes)
VALUES
    (9999200, CURDATE(), CURDATE(), NULL, @cp_ok_disp_sem, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0,
     'BOTON COPIAR 1/6: subtipo typo - prueba boton Copiar en Editar'),

    (9999201, CURDATE(), CURDATE(), NULL, @cp_ok_uts_dia,  0, 'FIXED', 'FULL_DAY',  8, 0, 0, 0,
     'BOTON COPIAR 2/6: manager con typo - prueba boton Copiar'),

    (9999202, CURDATE(), CURDATE(), NULL, @cp_err_typo,    0, 'FIXED', 'FULL_DAY',  8, 0, 0, 0,
     'BOTON COPIAR 3/6: codigo pago typo - prueba boton Copiar'),

    (9999203, CURDATE(), CURDATE(), NULL, @cp_ok_disp_sem, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0,
     'BOTON COPIAR 4/6: subtipo parafrasis embeddings'),

    (9999204, CURDATE(), CURDATE(), NULL, @cp_ok_uts_dia,  0, 'FIXED', 'FULL_DAY',  8, 0, 0, 0,
     'BOTON COPIAR 5/6: manager con orden cambiado'),

    (9999205, CURDATE(), CURDATE(), NULL, @cp_err_case,    0, 'FIXED', 'FULL_DAY',  8, 0, 0, 0,
     'BOTON COPIAR 6/6: codigo de pago en minusculas - case insensitive');

-- ---------------------------------------------------------------------------
-- 8. Resumen final.
-- ---------------------------------------------------------------------------
SELECT
    'Demo boton Copiar cargada' AS estado,
    (SELECT COUNT(*) FROM solicitudes      WHERE IdSolicitud BETWEEN 9999200 AND 9999205) AS solicitudes,
    (SELECT COUNT(*) FROM detallesolicitud WHERE IdSolicitud BETWEEN 9999200 AND 9999205) AS detalles;
