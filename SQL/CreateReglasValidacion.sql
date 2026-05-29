-- Script para crear la tabla ReglasValidacion en Azure SQL Database: Project_DXC
-- Esta tabla almacena todas las reglas de validacion que antes estaban hardcodeadas en Validador_solicitud.cs
-- El motor de validacion en C# lee estas reglas y las ejecuta dinamicamente.
--
-- AVISO (Pasos A/B/C/D, mayo 2026): muchos tipos del seed de abajo (OBLIGATORIO_*,
-- FORMATO_EMAIL, FORMATO_ENTERO_POSITIVO, FORMATO_ESTADO_VALIDO, FORMATO_REGEX,
-- FORMATO_CONTIENE_ESPACIO, SUBTIPO_VALIDO) ya NO existen en el switch del
-- validador. Si re-ejecutas este script contra una BD limpia, las reglas con
-- esos tipos quedaran como zombies (visibles en admin pero sin efecto). Las
-- 3 con mapeo claro (FMT-005, FMT-015, FMT-023) ya estan actualizadas a los
-- nombres nuevos. Las demas (OBL-* y FMT-001..004, FMT-007, FMT-017, FMT-018)
-- las puedes borrar luego con SQL/LimpiarTiposObsoletos.sql.

-- Tabla ReglasValidacion
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'ReglasValidacion')
BEGIN
    CREATE TABLE ReglasValidacion (
        IdRegla             INT             IDENTITY(1,1) PRIMARY KEY,
        Codigo              NVARCHAR(20)    NOT NULL,   -- Ej: "OBL-001", "FMT-001"
        Campo               NVARCHAR(100)   NOT NULL,   -- Campo que se valida, ej: "IdEmpleado"
        Tabla               NVARCHAR(100)   NOT NULL,   -- Tabla logica, ej: "Solicitudes"
        Severidad           NVARCHAR(20)    NOT NULL,   -- "ERROR" o "WARNING"
        Descripcion         NVARCHAR(500)   NOT NULL,   -- Mensaje descriptivo del error
        TipoValidacion      NVARCHAR(50)    NOT NULL,   -- Tipo de regla (ver catalogo abajo)
        CampoRuta           NVARCHAR(200)   NOT NULL,   -- Ruta al campo en el objeto, ej: "Empleado.NombreEmpleado"
        Parametro1          NVARCHAR(500)   NULL,        -- Parametro adicional segun tipo
        Parametro2          NVARCHAR(500)   NULL,        -- Segundo parametro opcional
        Activa              BIT             NOT NULL DEFAULT 1,  -- 1=activa, 0=desactivada
        Orden               INT             NOT NULL DEFAULT 0   -- Orden de ejecucion
    );
END
GO

-- =====================================================
-- CATALOGO DE TipoValidacion:
-- =====================================================
-- OBLIGATORIO_ENTERO       -> Campo int == 0 significa ausente
-- OBLIGATORIO_TEXTO        -> Campo string es null/empty/whitespace
-- OBLIGATORIO_FECHA        -> Campo DateTime es default o MinValue
-- FORMATO_EMAIL            -> Campo no cumple patron email
-- FORMATO_ENTERO_POSITIVO  -> Campo int <= 0
-- FORMATO_NUMERO_MENOR_QUE -> Campo numerico >= Parametro1 (limite estricto: dispara si es >=)
-- FORMATO_NUMERO_MAYOR_QUE -> Campo numerico <= Parametro1 (limite estricto: dispara si es <=)
-- FORMATO_DECIMAL_NEGATIVO -> Campo decimal < 0
-- FORMATO_ESTADO_VALIDO    -> Campo no esta en lista (Parametro1 = valores separados por |)
-- FORMATO_SOLO_DIGITOS     -> Campo string contiene solo digitos
-- FORMATO_LONGITUD_MAX     -> Campo string.Length > Parametro1
-- FORMATO_FECHA_ANTERIOR   -> CampoRuta (fecha fin) < Parametro1 (campo fecha inicio)
-- FORMATO_FECHA_FUTURA     -> Campo fecha > DateTime.Now
-- FORMATO_FECHA_FUTURA_DIAS -> Campo fecha > DateTime.Now + Parametro1 dias
-- FORMATO_FECHA_MENOR_QUE  -> Campo fecha >= Parametro1 (dispara si es >=)
-- FORMATO_FECHA_MAYOR_QUE  -> Campo fecha <= Parametro1 (dispara si es <=)
-- FORMATO_FECHA_ANTERIOR_A_CAMPO -> CampoRuta < campo en Parametro1
-- FORMATO_REGEX            -> Campo no cumple regex en Parametro1
-- FORMATO_CONTIENE_ESPACIO -> Campo string no contiene espacio
-- FORMATO_MULTIPLO         -> Campo decimal no es multiplo de Parametro1
-- SUBTIPO_VALIDO           -> Campo no coincide con catalogo de subtypes
-- FORMATO_VALOR_IGUAL      -> Campo string es igual a Parametro1
-- FORMATO_DECIMAL_POSITIVO -> Campo decimal <= 0 (excepto detalles.AmountInHours
--                             cuando HoraInicio = 00:00, caso en que el subtipo
--                             no requiere horas - ON_CALL / AUSENCIA)
-- =====================================================

-- Limpiar datos existentes para re-insertar (idempotente)
DELETE FROM ReglasValidacion;
GO

-- =====================================================
-- REGLAS DE CAMPOS OBLIGATORIOS (OBL-xxx)
-- =====================================================

INSERT INTO ReglasValidacion (Codigo, Campo, Tabla, Severidad, Descripcion, TipoValidacion, CampoRuta, Parametro1, Parametro2, Activa, Orden)
VALUES
-- OBL-001: IdEmpleado obligatorio
('OBL-001', 'IdEmpleado', 'Solicitudes', 'ERROR', 'Id. del empleado es obligatorio', 'OBLIGATORIO_ENTERO', 'IdEmpleado', NULL, NULL, 1, 1),

-- OBL-002: NombreEmpleado obligatorio
('OBL-002', 'NombreEmpleado', 'Empleados', 'ERROR', 'Nombre empleado es obligatorio', 'OBLIGATORIO_TEXTO', 'Empleado.NombreEmpleado', NULL, NULL, 1, 2),

-- OBL-003: EmployeeEmail obligatorio
('OBL-003', 'EmployeeEmail', 'Empleados', 'ERROR', 'Employee E-mail es obligatorio', 'OBLIGATORIO_TEXTO', 'Empleado.EmployeeEmail', NULL, NULL, 1, 3),

-- OBL-004: CurrentEmployeePayrule obligatorio
('OBL-004', 'CurrentEmployeePayrule', 'Empleados', 'ERROR', 'Current Employee Payrule es obligatorio', 'OBLIGATORIO_TEXTO', 'Empleado.CurrentEmployeePayrule', NULL, NULL, 1, 4),

-- OBL-005: ManagerID obligatorio
('OBL-005', 'ManagerID', 'Solicitudes', 'ERROR', 'Current Manager ID es obligatorio', 'OBLIGATORIO_ENTERO', 'ManagerID', NULL, NULL, 1, 5),

-- OBL-006: ManagerName obligatorio
('OBL-006', 'ManagerName', 'Managers', 'ERROR', 'Current Manager Name es obligatorio', 'OBLIGATORIO_TEXTO', 'Manager.ManagerName', NULL, NULL, 1, 6),

-- OBL-007: ManagerEmail obligatorio
('OBL-007', 'ManagerEmail', 'Managers', 'ERROR', 'Current Manager E-mail es obligatorio', 'OBLIGATORIO_TEXTO', 'Manager.ManagerEmail', NULL, NULL, 1, 7),

-- OBL-008: RequestSubtype obligatorio
('OBL-008', 'RequestSubtype', 'Solicitudes', 'ERROR', 'Request Subtype es obligatorio', 'OBLIGATORIO_TEXTO', 'RequestSubtype', NULL, NULL, 1, 8),

-- OBL-009: DateFirstSubmitted obligatorio
('OBL-009', 'DateFirstSubmitted', 'Solicitudes', 'ERROR', 'Date First Submitted es obligatorio', 'OBLIGATORIO_FECHA', 'DateFirstSubmitted', NULL, NULL, 1, 9),

-- OBL-010: CurrentRequestStatus obligatorio
('OBL-010', 'CurrentRequestStatus', 'Solicitudes', 'ERROR', 'Current Request Status es obligatorio', 'OBLIGATORIO_TEXTO', 'CurrentRequestStatus', NULL, NULL, 1, 10),

-- OBL-011: CurrentRequestStatusDate obligatorio
('OBL-011', 'CurrentRequestStatusDate', 'Solicitudes', 'ERROR', 'Current Request Status Date es obligatorio', 'OBLIGATORIO_FECHA', 'CurrentRequestStatusDate', NULL, NULL, 1, 11),

-- OBL-012: CodigoDePago obligatorio
('OBL-012', 'CodigoDePago', 'DetalleSolicitud', 'ERROR', 'Codigo de pago es obligatorio', 'OBLIGATORIO_TEXTO', 'detalles.CodigoDePago', NULL, NULL, 1, 12),

-- OBL-013: RequestSubtype debe coincidir con catalogo
('OBL-013', 'RequestSubtype', 'Solicitudes', 'ERROR', 'Request Subtype no coincide con ningun subtipo valido del catalogo GTOR', 'SUBTIPO_VALIDO', 'RequestSubtype', NULL, NULL, 1, 13),

-- OBL-014: FechaInicio obligatoria
('OBL-014', 'FechaInicio', 'DetalleSolicitud', 'ERROR', 'Fecha de inicio es obligatoria', 'OBLIGATORIO_FECHA', 'detalles.FechaInicio', NULL, NULL, 1, 14),

-- OBL-015: FechaFin obligatoria
('OBL-015', 'FechaFin', 'DetalleSolicitud', 'ERROR', 'Fecha de fin es obligatoria', 'OBLIGATORIO_FECHA', 'detalles.FechaFin', NULL, NULL, 1, 15),

-- OBL-017: IdSolicitud obligatorio
('OBL-017', 'IdSolicitud', 'Solicitudes', 'ERROR', 'Id. de solicitud es obligatorio', 'OBLIGATORIO_ENTERO', 'IdSolicitud', NULL, NULL, 1, 17);
GO

-- =====================================================
-- REGLAS DE FORMATO (FMT-xxx)
-- =====================================================

INSERT INTO ReglasValidacion (Codigo, Campo, Tabla, Severidad, Descripcion, TipoValidacion, CampoRuta, Parametro1, Parametro2, Activa, Orden)
VALUES
-- FMT-001: EmployeeEmail formato email
('FMT-001', 'EmployeeEmail', 'Empleados', 'ERROR', 'Debe cumplir formato usuario@dominio.ext', 'FORMATO_EMAIL', 'Empleado.EmployeeEmail', NULL, NULL, 1, 101),

-- FMT-002: ManagerEmail formato email
('FMT-002', 'ManagerEmail', 'Managers', 'ERROR', 'Debe cumplir formato usuario@dominio.ext', 'FORMATO_EMAIL', 'Manager.ManagerEmail', NULL, NULL, 1, 102),

-- FMT-003: IdEmpleado debe ser positivo
('FMT-003', 'IdEmpleado', 'Solicitudes', 'ERROR', 'Debe ser entero positivo', 'FORMATO_ENTERO_POSITIVO', 'IdEmpleado', NULL, NULL, 1, 103),

-- FMT-004: ManagerID debe ser positivo
('FMT-004', 'ManagerID', 'Solicitudes', 'ERROR', 'Debe ser entero positivo', 'FORMATO_ENTERO_POSITIVO', 'ManagerID', NULL, NULL, 1, 104),

-- FMT-005: AmountInHours no negativo
('FMT-005', 'AmountInHours', 'DetalleSolicitud', 'ERROR', 'No se aceptan valores negativos', 'COMPARAR_CAMPO', 'detalles.AmountInHours', 'MENOR', '0', 1, 105),

-- FMT-006: AmountInHours >= 25 inusual.
-- Migrado desde FORMATO_RANGO_MAX(24) -> FORMATO_NUMERO_MENOR_QUE(25) para preservar
-- el predicado disparador "valor > 24" como "valor >= 25". Para enteros es exacto;
-- AmountInHours es decimal asi que 24.5 ya NO dispara la regla (antes si).
('FMT-006', 'AmountInHours', 'DetalleSolicitud', 'WARNING', 'Superar 24h es inusual', 'FORMATO_NUMERO_MENOR_QUE', 'detalles.AmountInHours', '25', NULL, 1, 106),

-- FMT-007: CurrentRequestStatus valor no reconocido
('FMT-007', 'CurrentRequestStatus', 'Solicitudes', 'WARNING', 'Valores validos: submitted, approved, retract, pending, rejected, cancelled', 'FORMATO_ESTADO_VALIDO', 'CurrentRequestStatus', 'submitted|approved|retract|pending|rejected|cancelled', NULL, 1, 107),

-- FMT-008: NombreEmpleado solo digitos
('FMT-008', 'NombreEmpleado', 'Empleados', 'WARNING', 'Nombre no debe ser solo numeros', 'FORMATO_SOLO_DIGITOS', 'Empleado.NombreEmpleado', NULL, NULL, 1, 108),

-- FMT-009: ManagerName solo digitos
('FMT-009', 'ManagerName', 'Managers', 'WARNING', 'Nombre no debe ser solo numeros', 'FORMATO_SOLO_DIGITOS', 'Manager.ManagerName', NULL, NULL, 1, 109),

-- FMT-010: FechaFin anterior a FechaInicio
('FMT-010', 'FechaFin', 'DetalleSolicitud', 'WARNING', 'Fecha fin no puede ser anterior a fecha inicio', 'FORMATO_FECHA_ANTERIOR_A_CAMPO', 'detalles.FechaFin', 'detalles.FechaInicio', NULL, 1, 110),

-- FMT-011: NombreEmpleado longitud max 70
('FMT-011', 'NombreEmpleado', 'Empleados', 'WARNING', 'Nombre del empleado excede 70 caracteres', 'FORMATO_LONGITUD_MAX', 'Empleado.NombreEmpleado', '70', NULL, 1, 111),

-- FMT-012: ManagerName longitud max 150
('FMT-012', 'ManagerName', 'Managers', 'WARNING', 'Nombre del manager excede 150 caracteres', 'FORMATO_LONGITUD_MAX', 'Manager.ManagerName', '150', NULL, 1, 112),

-- FMT-013: FechaInicio demasiado lejana en futuro (365 dias)
('FMT-013', 'FechaInicio', 'DetalleSolicitud', 'WARNING', 'Fecha de inicio supera un anio en el futuro, posible error de captura', 'FORMATO_FECHA_FUTURA_DIAS', 'detalles.FechaInicio', '365', NULL, 1, 113),

-- FMT-014: FechaInicio anterior a 2010.
-- Migrado desde FORMATO_FECHA_MINIMA(2010-01-01) -> FORMATO_FECHA_MAYOR_QUE(2009-12-31)
-- para preservar el predicado "fecha < 2010-01-01" como "fecha <= 2009-12-31".
('FMT-014', 'FechaInicio', 'DetalleSolicitud', 'WARNING', 'Fecha de inicio anterior a 2010, posible error de parseo', 'FORMATO_FECHA_MAYOR_QUE', 'detalles.FechaInicio', '2009-12-31', NULL, 1, 114),

-- FMT-015: DateFirstSubmitted no deberia ser futura
('FMT-015', 'DateFirstSubmitted', 'Solicitudes', 'WARNING', 'Date First Submitted no deberia ser una fecha futura', 'FORMATO_FECHA_MENOR_QUE', 'DateFirstSubmitted', NULL, NULL, 1, 115),

-- FMT-016: CurrentRequestStatusDate no anterior a DateFirstSubmitted
('FMT-016', 'CurrentRequestStatusDate', 'Solicitudes', 'WARNING', 'Fecha del estado actual no puede ser anterior a Date First Submitted', 'FORMATO_FECHA_ANTERIOR_A_CAMPO', 'CurrentRequestStatusDate', 'DateFirstSubmitted', NULL, 1, 116),

-- FMT-017: CodigoDePago solo alfanumerico y guiones
('FMT-017', 'CodigoDePago', 'DetalleSolicitud', 'WARNING', 'Codigo de pago contiene caracteres especiales no esperados', 'FORMATO_REGEX', 'detalles.CodigoDePago', '^[a-zA-Z0-9\s\-_]+$', NULL, 1, 117),

-- FMT-018: NombreEmpleado debe contener espacio (nombre y apellido)
('FMT-018', 'NombreEmpleado', 'Empleados', 'WARNING', 'Se esperan al menos nombre y apellido', 'FORMATO_CONTIENE_ESPACIO', 'Empleado.NombreEmpleado', NULL, NULL, 1, 118),

-- FMT-019: IdEmpleado fuera de rango.
-- Migrado desde FORMATO_RANGO_MAX(9999999) -> FORMATO_NUMERO_MENOR_QUE(10000000)
-- para preservar el predicado "valor > 9999999" como "valor >= 10000000". IdEmpleado
-- es entero asi que la equivalencia es exacta.
('FMT-019', 'IdEmpleado', 'Solicitudes', 'WARNING', 'Id. del empleado fuera del rango esperado (max 9,999,999)', 'FORMATO_NUMERO_MENOR_QUE', 'IdEmpleado', '10000000', NULL, 1, 119),

-- FMT-020: AmountInHours no es multiplo de 0.5
('FMT-020', 'AmountInHours', 'DetalleSolicitud', 'WARNING', 'Las horas normalmente son multiplos de 0.5', 'FORMATO_MULTIPLO', 'detalles.AmountInHours', '0.5', NULL, 1, 120),

-- FMT-021: CurrentRequestStatus = RETRACT
('FMT-021', 'CurrentRequestStatus', 'Solicitudes', 'ERROR', 'La solicitud esta en estado RETRACT. Debe ser aprobada (APPROVED) para ser procesada.', 'FORMATO_VALOR_IGUAL', 'CurrentRequestStatus', 'RETRACT', NULL, 1, 121),

-- FMT-022: CurrentRequestStatus = SUBMITTED
('FMT-022', 'CurrentRequestStatus', 'Solicitudes', 'WARNING', 'La solicitud esta en estado SUBMITTED. Debe ser aprobada (APPROVED), al confirmar la validacion se aprobara.', 'FORMATO_VALOR_IGUAL', 'CurrentRequestStatus', 'SUBMITTED', NULL, 1, 122),

-- FMT-023: AmountInHours es 0 (intervencion con hora de inicio debe tener horas)
('FMT-023', 'AmountInHours', 'DetalleSolicitud', 'ERROR', 'El total de horas no puede ser 0. Si existe una hora de inicio, la intervencion debe tener duracion.', 'FORMATO_NUMERO_MAYOR_QUE', 'detalles.AmountInHours', NULL, NULL, 1, 123);
GO

-- Verificar las reglas insertadas
SELECT Codigo, Campo, TipoValidacion, Severidad, Activa FROM ReglasValidacion ORDER BY Orden;
GO
