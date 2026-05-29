-- MakeIdPrefijoNullableProyectosCliente.sql
-- Fase 2: permite crear proyectos WBS asociados directamente a EmpresasValidas.
-- IdPrefijo se mantiene como columna legacy/opcional.

IF OBJECT_ID('dbo.ProyectosCliente', 'U') IS NULL
BEGIN
    RAISERROR('ProyectosCliente no existe. Ejecuta primero SQL\CreateProyectosCliente.sql.', 10, 1);
    RETURN;
END;
GO

DECLARE @fkName sysname;

SELECT @fkName = fk.name
FROM sys.foreign_keys fk
INNER JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id = fk.object_id
INNER JOIN sys.columns c
    ON c.object_id = fkc.parent_object_id
   AND c.column_id = fkc.parent_column_id
WHERE fk.parent_object_id = OBJECT_ID('dbo.ProyectosCliente')
  AND c.name = 'IdPrefijo';

IF @fkName IS NOT NULL
BEGIN
    DECLARE @sqlDrop nvarchar(max) =
        N'ALTER TABLE dbo.ProyectosCliente DROP CONSTRAINT ' + QUOTENAME(@fkName) + N';';
    EXEC sp_executesql @sqlDrop;
END;
GO

IF EXISTS (
    SELECT 1
    FROM sys.columns
    WHERE object_id = OBJECT_ID('dbo.ProyectosCliente')
      AND name = 'IdPrefijo'
      AND is_nullable = 0
)
BEGIN
    ALTER TABLE dbo.ProyectosCliente
        ALTER COLUMN IdPrefijo INT NULL;
END;
GO

IF OBJECT_ID('dbo.PrefijosEmpresa', 'U') IS NOT NULL
   AND NOT EXISTS (
        SELECT 1
        FROM sys.foreign_keys
        WHERE name = 'FK_ProyectosCliente_Prefijo'
          AND parent_object_id = OBJECT_ID('dbo.ProyectosCliente')
   )
BEGIN
    ALTER TABLE dbo.ProyectosCliente WITH CHECK
        ADD CONSTRAINT FK_ProyectosCliente_Prefijo
        FOREIGN KEY (IdPrefijo) REFERENCES dbo.PrefijosEmpresa(IdPrefijo);
END;
GO

SELECT
    COUNT(*) AS TotalProyectos,
    SUM(CASE WHEN IdEmpresa IS NOT NULL THEN 1 ELSE 0 END) AS ProyectosConEmpresa,
    SUM(CASE WHEN IdPrefijo IS NULL THEN 1 ELSE 0 END) AS ProyectosSinPrefijo
FROM dbo.ProyectosCliente;
GO
