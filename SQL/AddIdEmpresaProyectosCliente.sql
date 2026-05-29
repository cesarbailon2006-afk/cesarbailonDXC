-- AddIdEmpresaProyectosCliente.sql
-- Fase 1: relacion directa opcional ProyectosCliente -> EmpresasValidas.
-- Mantiene IdPrefijo como dato tecnico durante la transicion.

IF OBJECT_ID('dbo.ProyectosCliente', 'U') IS NULL
BEGIN
    RAISERROR('ProyectosCliente no existe. Ejecuta primero SQL\CreateProyectosCliente.sql.', 10, 1);
    RETURN;
END;

IF OBJECT_ID('dbo.EmpresasValidas', 'U') IS NULL
BEGIN
    RAISERROR('EmpresasValidas no existe. Ejecuta primero SQL\CreateTables.sql.', 10, 1);
    RETURN;
END;

IF OBJECT_ID('dbo.PrefijosEmpresa', 'U') IS NULL
BEGIN
    RAISERROR('PrefijosEmpresa no existe. Ejecuta primero SQL\CreatePrefijosEmpresa.sql.', 10, 1);
    RETURN;
END;

IF COL_LENGTH('dbo.ProyectosCliente', 'IdEmpresa') IS NULL
BEGIN
    ALTER TABLE dbo.ProyectosCliente
        ADD IdEmpresa INT NULL;
END;
GO

;WITH EmpresasUnicas AS
(
    SELECT
        UPPER(LTRIM(RTRIM(NombreEmpresa))) AS NombreNormalizado,
        MIN(IdEmpresa) AS IdEmpresa
    FROM dbo.EmpresasValidas
    WHERE NombreEmpresa IS NOT NULL
      AND LTRIM(RTRIM(NombreEmpresa)) <> ''
    GROUP BY UPPER(LTRIM(RTRIM(NombreEmpresa)))
)
UPDATE pc
SET IdEmpresa = eu.IdEmpresa
FROM dbo.ProyectosCliente pc
INNER JOIN dbo.PrefijosEmpresa pe ON pe.IdPrefijo = pc.IdPrefijo
INNER JOIN EmpresasUnicas eu
    ON eu.NombreNormalizado = UPPER(LTRIM(RTRIM(pe.Empresa)))
WHERE pc.IdEmpresa IS NULL;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = 'IX_ProyectosCliente_IdEmpresa'
      AND object_id = OBJECT_ID('dbo.ProyectosCliente')
)
BEGIN
    CREATE INDEX IX_ProyectosCliente_IdEmpresa
        ON dbo.ProyectosCliente(IdEmpresa);
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.foreign_keys
    WHERE name = 'FK_ProyectosCliente_Empresa'
      AND parent_object_id = OBJECT_ID('dbo.ProyectosCliente')
)
BEGIN
    ALTER TABLE dbo.ProyectosCliente WITH CHECK
        ADD CONSTRAINT FK_ProyectosCliente_Empresa
        FOREIGN KEY (IdEmpresa) REFERENCES dbo.EmpresasValidas(IdEmpresa);
END;
GO

SELECT
    COUNT(*) AS TotalProyectos,
    SUM(CASE WHEN IdEmpresa IS NOT NULL THEN 1 ELSE 0 END) AS ProyectosConEmpresa,
    SUM(CASE WHEN IdEmpresa IS NULL THEN 1 ELSE 0 END) AS ProyectosSinEmpresa
FROM dbo.ProyectosCliente;
GO
