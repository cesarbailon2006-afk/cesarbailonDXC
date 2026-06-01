-- =============================================================================
-- Genera ~30 solicitudes historicas con Validada=1 cubriendo combinaciones
-- diversas de manager/subtipo/codigopago.
--
-- Estas son las que el script exportar_validadas.py recogera para entrenar.
--
-- Idempotente: borra previas con IdSolicitud entre 9999300 y 9999400 antes
-- de insertar.
-- =============================================================================
USE validador_solicitud_db;

-- 1. Asegurar empleados, managers y subtipos basicos
INSERT IGNORE INTO empleados
    (IdEmpleado, NombreEmpleado, EmployeeEmail, CurrentEmployeePayrule, CurrentEmployeeAccrualProfile)
VALUES
    (11708637, 'Casagolda Figuls, Eduard',    'eduard.casagolda@dxc.com', 'ES HP CONSULT', 'ES Vacation Annual 23'),
    (11776073, 'Garcia Perez, Martin',        'martin.garcia@dxc.com',     'ES HP CONSULT', 'ES Vacation Annual 23'),
    (80116547, 'Martin, Paul J',              'paul.martin@dxc.com',       'ES HP CONSULT', 'ES Vacation Annual 23'),
    (11888001, 'Lopez Sanz, Maria',           'maria.lopez@dxc.com',       'ES HP CONSULT', 'ES Vacation Annual 23'),
    (11888002, 'Ruiz Vera, Pedro',            'pedro.ruiz@dxc.com',        'ES HP CONSULT', 'ES Vacation Annual 23');

INSERT IGNORE INTO managers (ManagerID, ManagerName, ManagerEmail) VALUES
    (80042418, 'Estaun Munoz, Carlos',           'carlos.estaun@dxc.com'),
    (80042419, 'Colas Larrayad, Victor',         'victor.colas@dxc.com'),
    (80042420, 'Bello Fernandez, Jose Javier',   'jose.bello@dxc.com');

INSERT IGNORE INTO currentrequeststatus (Nombre) VALUES ('SUBMITTED'), ('APPROVED');

INSERT INTO subtiposvalidos (Codigo, Activo, EsFestivo, EsFinDeSemana)
VALUES
    ('ES ON CALL WEEK NORMAL CYA - DISP SEMANA ORDINARIO', 1, 0, 1),
    ('ES SERV TIME DAY CYA - UTS ORDINARIA DIA',           1, 0, 0),
    ('ES ON CALL DAY WEEKEND CYA-DISP DIARIA FIN DE SEM',  1, 0, 1)
ON DUPLICATE KEY UPDATE Activo = 1;

INSERT IGNORE INTO codigosdepago (Codigo) VALUES
    ('DISPON SEMANAL ORDINARIA CYA'),
    ('UTS ORDINARIA DIA CYA'),
    ('DISPON DIARIA FIN DE SEM CYA');

-- 2. Variables con IDs resueltos
SET @id_approved := (SELECT IdCurrentRequestStatus FROM currentrequeststatus WHERE Nombre = 'APPROVED' LIMIT 1);

SET @sub1 := (SELECT IdSubtipo FROM subtiposvalidos WHERE Codigo = 'ES ON CALL WEEK NORMAL CYA - DISP SEMANA ORDINARIO' LIMIT 1);
SET @sub2 := (SELECT IdSubtipo FROM subtiposvalidos WHERE Codigo = 'ES SERV TIME DAY CYA - UTS ORDINARIA DIA' LIMIT 1);
SET @sub3 := (SELECT IdSubtipo FROM subtiposvalidos WHERE Codigo = 'ES ON CALL DAY WEEKEND CYA-DISP DIARIA FIN DE SEM' LIMIT 1);

SET @cp1 := (SELECT IdCodigoDePago FROM codigosdepago WHERE Codigo = 'DISPON SEMANAL ORDINARIA CYA' LIMIT 1);
SET @cp2 := (SELECT IdCodigoDePago FROM codigosdepago WHERE Codigo = 'UTS ORDINARIA DIA CYA' LIMIT 1);
SET @cp3 := (SELECT IdCodigoDePago FROM codigosdepago WHERE Codigo = 'DISPON DIARIA FIN DE SEM CYA' LIMIT 1);

-- 3. Limpiar previas
DELETE FROM detallesolicitud WHERE IdSolicitud BETWEEN 9999300 AND 9999400;
DELETE FROM solicitudes      WHERE IdSolicitud BETWEEN 9999300 AND 9999400;

-- 4. Insertar 30 solicitudes historicas VALIDADAS (Validada=1, estado APPROVED)
--    cubriendo todas las combinaciones de manager/subtipo/empleado.
INSERT INTO solicitudes
    (IdSolicitud, IdEmpleado, ManagerID, RequestType, IdSubtipo,
     DateCreated, DateFirstSubmitted, DaysSinceFirstSubmission,
     IdCurrentRequestStatus, CurrentRequestStatusDate, CurrentRequestStatusDesc, Validada)
VALUES
    -- Bloque A: Carlos Estaun (10 solicitudes)
    (9999300, 11708637, 80042418, 'GLOBAL_TIME_OFF', @sub1, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),
    (9999301, 11708637, 80042418, 'GLOBAL_TIME_OFF', @sub2, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),
    (9999302, 11708637, 80042418, 'GLOBAL_TIME_OFF', @sub3, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),
    (9999303, 11776073, 80042418, 'GLOBAL_TIME_OFF', @sub1, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),
    (9999304, 11776073, 80042418, 'GLOBAL_TIME_OFF', @sub2, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),
    (9999305, 11888001, 80042418, 'GLOBAL_TIME_OFF', @sub1, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),
    (9999306, 11888002, 80042418, 'GLOBAL_TIME_OFF', @sub3, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),
    (9999307, 80116547, 80042418, 'GLOBAL_TIME_OFF', @sub2, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),
    (9999308, 11708637, 80042418, 'GLOBAL_TIME_OFF', @sub2, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),
    (9999309, 11888001, 80042418, 'GLOBAL_TIME_OFF', @sub3, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),

    -- Bloque B: Victor Colas (10 solicitudes)
    (9999310, 11776073, 80042419, 'GLOBAL_TIME_OFF', @sub2, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),
    (9999311, 11776073, 80042419, 'GLOBAL_TIME_OFF', @sub1, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),
    (9999312, 11888001, 80042419, 'GLOBAL_TIME_OFF', @sub2, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),
    (9999313, 11888001, 80042419, 'GLOBAL_TIME_OFF', @sub3, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),
    (9999314, 11888002, 80042419, 'GLOBAL_TIME_OFF', @sub1, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),
    (9999315, 11888002, 80042419, 'GLOBAL_TIME_OFF', @sub2, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),
    (9999316, 80116547, 80042419, 'GLOBAL_TIME_OFF', @sub3, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),
    (9999317, 11708637, 80042419, 'GLOBAL_TIME_OFF', @sub1, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),
    (9999318, 11776073, 80042419, 'GLOBAL_TIME_OFF', @sub3, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),
    (9999319, 11888001, 80042419, 'GLOBAL_TIME_OFF', @sub1, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),

    -- Bloque C: Jose Bello (10 solicitudes)
    (9999320, 80116547, 80042420, 'GLOBAL_TIME_OFF', @sub3, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),
    (9999321, 80116547, 80042420, 'GLOBAL_TIME_OFF', @sub2, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),
    (9999322, 80116547, 80042420, 'GLOBAL_TIME_OFF', @sub1, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),
    (9999323, 11888002, 80042420, 'GLOBAL_TIME_OFF', @sub2, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),
    (9999324, 11888002, 80042420, 'GLOBAL_TIME_OFF', @sub3, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),
    (9999325, 11888001, 80042420, 'GLOBAL_TIME_OFF', @sub2, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),
    (9999326, 11708637, 80042420, 'GLOBAL_TIME_OFF', @sub3, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),
    (9999327, 11776073, 80042420, 'GLOBAL_TIME_OFF', @sub2, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),
    (9999328, 11888002, 80042420, 'GLOBAL_TIME_OFF', @sub1, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1),
    (9999329, 11708637, 80042420, 'GLOBAL_TIME_OFF', @sub2, NOW(), NOW(), 1, @id_approved, NOW(), 'Approved', 1);

-- 5. Insertar los detalles con relacion correcta subtipo->codigopago
INSERT INTO detallesolicitud
    (IdSolicitud, FechaInicio, FechaFin, HoraInicio, IdCodigoDePago,
     AmountInHours, SymbolicSourceType, SymbolicAmountType, UnavailableAmountHours,
     OverrideShift, CreateOpenShift, AutomaticApproval, CommentsNotes)
VALUES
    -- Bloque A: Carlos
    (9999300, CURDATE(), CURDATE(), NULL, @cp1, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0, 'Historico aprobado Carlos sub1'),
    (9999301, CURDATE(), CURDATE(), NULL, @cp2, 0, 'FIXED', 'FULL_DAY',  8, 0, 0, 0, 'Historico aprobado Carlos sub2'),
    (9999302, CURDATE(), CURDATE(), NULL, @cp3, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0, 'Historico aprobado Carlos sub3'),
    (9999303, CURDATE(), CURDATE(), NULL, @cp1, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0, 'Historico aprobado Carlos sub1'),
    (9999304, CURDATE(), CURDATE(), NULL, @cp2, 0, 'FIXED', 'FULL_DAY',  8, 0, 0, 0, 'Historico aprobado Carlos sub2'),
    (9999305, CURDATE(), CURDATE(), NULL, @cp1, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0, 'Historico aprobado Carlos sub1'),
    (9999306, CURDATE(), CURDATE(), NULL, @cp3, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0, 'Historico aprobado Carlos sub3'),
    (9999307, CURDATE(), CURDATE(), NULL, @cp2, 0, 'FIXED', 'FULL_DAY',  8, 0, 0, 0, 'Historico aprobado Carlos sub2'),
    (9999308, CURDATE(), CURDATE(), NULL, @cp2, 0, 'FIXED', 'FULL_DAY',  8, 0, 0, 0, 'Historico aprobado Carlos sub2'),
    (9999309, CURDATE(), CURDATE(), NULL, @cp3, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0, 'Historico aprobado Carlos sub3'),

    -- Bloque B: Victor
    (9999310, CURDATE(), CURDATE(), NULL, @cp2, 0, 'FIXED', 'FULL_DAY',  8, 0, 0, 0, 'Historico aprobado Victor sub2'),
    (9999311, CURDATE(), CURDATE(), NULL, @cp1, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0, 'Historico aprobado Victor sub1'),
    (9999312, CURDATE(), CURDATE(), NULL, @cp2, 0, 'FIXED', 'FULL_DAY',  8, 0, 0, 0, 'Historico aprobado Victor sub2'),
    (9999313, CURDATE(), CURDATE(), NULL, @cp3, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0, 'Historico aprobado Victor sub3'),
    (9999314, CURDATE(), CURDATE(), NULL, @cp1, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0, 'Historico aprobado Victor sub1'),
    (9999315, CURDATE(), CURDATE(), NULL, @cp2, 0, 'FIXED', 'FULL_DAY',  8, 0, 0, 0, 'Historico aprobado Victor sub2'),
    (9999316, CURDATE(), CURDATE(), NULL, @cp3, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0, 'Historico aprobado Victor sub3'),
    (9999317, CURDATE(), CURDATE(), NULL, @cp1, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0, 'Historico aprobado Victor sub1'),
    (9999318, CURDATE(), CURDATE(), NULL, @cp3, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0, 'Historico aprobado Victor sub3'),
    (9999319, CURDATE(), CURDATE(), NULL, @cp1, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0, 'Historico aprobado Victor sub1'),

    -- Bloque C: Jose Bello
    (9999320, CURDATE(), CURDATE(), NULL, @cp3, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0, 'Historico aprobado Jose sub3'),
    (9999321, CURDATE(), CURDATE(), NULL, @cp2, 0, 'FIXED', 'FULL_DAY',  8, 0, 0, 0, 'Historico aprobado Jose sub2'),
    (9999322, CURDATE(), CURDATE(), NULL, @cp1, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0, 'Historico aprobado Jose sub1'),
    (9999323, CURDATE(), CURDATE(), NULL, @cp2, 0, 'FIXED', 'FULL_DAY',  8, 0, 0, 0, 'Historico aprobado Jose sub2'),
    (9999324, CURDATE(), CURDATE(), NULL, @cp3, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0, 'Historico aprobado Jose sub3'),
    (9999325, CURDATE(), CURDATE(), NULL, @cp2, 0, 'FIXED', 'FULL_DAY',  8, 0, 0, 0, 'Historico aprobado Jose sub2'),
    (9999326, CURDATE(), CURDATE(), NULL, @cp3, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0, 'Historico aprobado Jose sub3'),
    (9999327, CURDATE(), CURDATE(), NULL, @cp2, 0, 'FIXED', 'FULL_DAY',  8, 0, 0, 0, 'Historico aprobado Jose sub2'),
    (9999328, CURDATE(), CURDATE(), NULL, @cp1, 0, 'FIXED', 'FULL_DAY', 24, 0, 0, 0, 'Historico aprobado Jose sub1'),
    (9999329, CURDATE(), CURDATE(), NULL, @cp2, 0, 'FIXED', 'FULL_DAY',  8, 0, 0, 0, 'Historico aprobado Jose sub2');

-- 6. Resumen
SELECT 'Historico validadas generadas' AS estado,
       (SELECT COUNT(*) FROM solicitudes WHERE Validada = 1) AS total_validadas;
