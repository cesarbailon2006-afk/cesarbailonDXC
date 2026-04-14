-- Script para crear las tablas en Azure SQL Database: Project_DXC
-- Ejecutar en orden (respeta las foreign keys)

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

-- 3. Tabla Solicitudes (requiere CurrentRequestStatus creada antes)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Solicitudes')
BEGIN
    CREATE TABLE Solicitudes (
        IdSolicitud              INT             PRIMARY KEY,
        IdEmpleado               INT             NOT NULL,
        ManagerID                INT             NOT NULL,
        RequestType              NVARCHAR(200)   NULL,
        RequestSubtype           NVARCHAR(200)   NULL,
        DateCreated              DATETIME        NULL,
        DateFirstSubmitted       DATETIME        NULL,
        DaysSinceFirstSubmission INT             NULL,
        CurrentRequestStatusDate DATETIME        NULL,
        CurrentRequestStatusDesc NVARCHAR(500)   NULL,
        Validada                 BIT             NOT NULL DEFAULT 0,
        IdCurrentRequestStatus   INT             NULL,
        IdSolicitudHermana       INT             NULL,

        CONSTRAINT FK_Solicitudes_Empleados FOREIGN KEY (IdEmpleado) REFERENCES Empleados(IdEmpleado),
        CONSTRAINT FK_Solicitudes_Managers  FOREIGN KEY (ManagerID)  REFERENCES Managers(ManagerID),
        CONSTRAINT FK_Solicitudes_Status    FOREIGN KEY (IdCurrentRequestStatus) REFERENCES CurrentRequestStatus(IdCurrentRequestStatus)
    );
END
ELSE
BEGIN
    -- Anadir columna IdSolicitudHermana si la tabla ya existe sin ella
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE Name = N'IdSolicitudHermana' AND Object_ID = Object_ID(N'Solicitudes'))
    BEGIN
        ALTER TABLE Solicitudes ADD IdSolicitudHermana INT NULL;
    END
END
GO

-- 4. Tabla DetalleSolicitud (requiere CodigosDePago creada antes)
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

-- 5. Tabla EmpresasValidas (lista para validación CMT-003)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'EmpresasValidas')
BEGIN
    CREATE TABLE EmpresasValidas (
        IdEmpresa       INT             IDENTITY(1,1) PRIMARY KEY,
        NombreEmpresa   NVARCHAR(200)   NOT NULL
    );
END
GO
