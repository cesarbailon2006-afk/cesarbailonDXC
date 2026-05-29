-- ============================================================================
-- Script para crear las tablas en Azure SQL Database: Project_DXC
-- Ejecutar PRIMERO, antes que cualquier otro script.
-- Orden correcto de ejecucion de scripts:
--   1. CreateTables.sql          (este fichero - estructura de todas las tablas)
--   2. CreateSubtiposValidos.sql (inserta los 199 subtipos del catalogo GTOR)
--   3. CreateReglasValidacion.sql
--   4. CreateReglasComentario.sql
--   5. CreateReglasCategoria.sql (ALTER SubtiposValidos + reglas por categoria)
--   6. CreateReglasAuditoria.sql (tabla para el historial del CRUD de reglas)
-- ============================================================================

-- ============================================================================
-- TABLAS SIN DEPENDENCIAS (ejecutar primero)
-- ============================================================================

-- 1. Tabla Empleados
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Empleados')
BEGIN
    CREATE TABLE Empleados (
        IdEmpleado              INT             PRIMARY KEY,
        NombreEmpleado          NVARCHAR(200)   NULL,
        EmployeeEmail           NVARCHAR(200)   NULL,
        CurrentEmployeePayrule  NVARCHAR(200)   NULL,
        CurrentEmployeeAccrualProfile NVARCHAR(200) NULL
    );
END
GO

-- 2. Tabla Managers
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Managers')
BEGIN
    CREATE TABLE Managers (
        ManagerID    INT             PRIMARY KEY,
        ManagerName  NVARCHAR(200)   NULL,
        ManagerEmail NVARCHAR(200)   NULL
    );
END
GO

-- 3. Tabla CurrentRequestStatus (catalogo de estados: submitted, approved, etc.)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'CurrentRequestStatus')
BEGIN
    CREATE TABLE CurrentRequestStatus (
        IdCurrentRequestStatus  INT             IDENTITY(1,1) PRIMARY KEY,
        Nombre                  NVARCHAR(100)   NOT NULL
    );
END
GO

-- 4. Tabla CodigosDePago (catalogo de codigos de pago importados del Excel)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'CodigosDePago')
BEGIN
    CREATE TABLE CodigosDePago (
        IdCodigoDePago  INT             IDENTITY(1,1) PRIMARY KEY,
        Codigo          NVARCHAR(200)   NOT NULL
    );
END
GO

-- 5. Tabla SubtiposValidos (catalogo de Request Subtypes del GTOR)
--    Se crea aqui la estructura; los 199 registros se insertan en CreateSubtiposValidos.sql
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'SubtiposValidos')
BEGIN
    CREATE TABLE SubtiposValidos (
        IdSubtipo       INT             IDENTITY(1,1) PRIMARY KEY,
        Codigo          NVARCHAR(200)   NOT NULL,
        Activo          BIT             NOT NULL DEFAULT 1,
        FechaAlta       DATETIME2       NOT NULL DEFAULT SYSUTCDATETIME(),
        FechaBaja       DATETIME2       NULL
    );

    CREATE UNIQUE NONCLUSTERED INDEX IX_SubtiposValidos_Codigo
        ON SubtiposValidos (Codigo)
        WHERE Activo = 1;
END
GO

-- ============================================================================
-- TABLAS CON DEPENDENCIAS (las anteriores deben existir)
-- ============================================================================

-- 6. Tabla Solicitudes
--    FK -> Empleados, Managers, CurrentRequestStatus, SubtiposValidos
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Solicitudes')
BEGIN
    CREATE TABLE Solicitudes (
        IdSolicitud              INT             PRIMARY KEY,
        IdEmpleado               INT             NOT NULL,
        ManagerID                INT             NOT NULL,
        RequestType              NVARCHAR(200)   NULL,
        IdSubtipo                INT             NULL,
        DateCreated              DATETIME        NULL,
        DateFirstSubmitted       DATETIME        NULL,
        DaysSinceFirstSubmission INT             NULL,
        CurrentRequestStatusDate DATETIME        NULL,
        CurrentRequestStatusDesc NVARCHAR(500)   NULL,
        Validada                 BIT             NOT NULL DEFAULT 0,
        IdCurrentRequestStatus   INT             NULL,

        CONSTRAINT FK_Solicitudes_Empleados  FOREIGN KEY (IdEmpleado)              REFERENCES Empleados(IdEmpleado),
        CONSTRAINT FK_Solicitudes_Managers   FOREIGN KEY (ManagerID)               REFERENCES Managers(ManagerID),
        CONSTRAINT FK_Solicitudes_Status     FOREIGN KEY (IdCurrentRequestStatus)  REFERENCES CurrentRequestStatus(IdCurrentRequestStatus),
        CONSTRAINT FK_Solicitudes_Subtipo    FOREIGN KEY (IdSubtipo)               REFERENCES SubtiposValidos(IdSubtipo)
    );
END
GO

-- 7. Tabla DetalleSolicitud
--    FK -> Solicitudes, CodigosDePago
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'DetalleSolicitud')
BEGIN
    CREATE TABLE DetalleSolicitud (
        IdDetalle            INT             IDENTITY(1,1) PRIMARY KEY,
        IdSolicitud          INT             NOT NULL,
        FechaInicio          DATETIME        NULL,
        FechaFin             DATETIME        NULL,
        HoraInicio           TIME            NULL,
        IdCodigoDePago       INT             NULL,
        AmountInHours        DECIMAL(10,2)   NULL,
        SymbolicSourceType   NVARCHAR(200)   NULL,
        SymbolicAmountType   NVARCHAR(200)   NULL,
        UnavailableAmountHours DECIMAL(10,2) NULL,
        OverrideShift        BIT             NULL,
        CreateOpenShift      BIT             NULL,
        AutomaticApproval    BIT             NULL,
        CommentsNotes        NVARCHAR(MAX)   NULL,

        CONSTRAINT FK_Detalle_Solicitudes FOREIGN KEY (IdSolicitud) REFERENCES Solicitudes(IdSolicitud),
        CONSTRAINT FK_Detalle_CodigosPago FOREIGN KEY (IdCodigoDePago) REFERENCES CodigosDePago(IdCodigoDePago)
    );
END
GO

-- 8. Tabla EmpresasValidas (lista para validacion CMT-003)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'EmpresasValidas')
BEGIN
    CREATE TABLE EmpresasValidas (
        IdEmpresa       INT             IDENTITY(1,1) PRIMARY KEY,
        NombreEmpresa   NVARCHAR(200)   NOT NULL
    );
END
GO
