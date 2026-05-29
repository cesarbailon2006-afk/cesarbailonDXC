-- Tabla de auditoria unica para las tres tablas de reglas.
-- Registra QUIEN (ManagerID + ManagerName), CUANDO (FechaAccion),
-- QUE (Accion: CREAR/ACTUALIZAR/ELIMINAR/DUPLICAR/TOGGLE/SEVERIDAD/PARAMETROS/REORDENAR),
-- SOBRE QUE (TablaRegla + IdReglaOrigen + Codigo) y DETALLE (ValoresAntes, ValoresDespues
-- en formato JSON libre) para poder reconstruir cambios.

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'ReglasAuditoria')
BEGIN
    CREATE TABLE ReglasAuditoria (
        IdAuditoria     INT             IDENTITY(1,1) PRIMARY KEY,
        TablaRegla      NVARCHAR(40)    NOT NULL,  -- 'GENERAL' | 'CATEGORIA' | 'COMENTARIO'
        IdReglaOrigen   INT             NULL,      -- null si la regla fue eliminada
        Codigo          NVARCHAR(20)    NULL,      -- snapshot del codigo al momento de la accion
        Accion          NVARCHAR(20)    NOT NULL,  -- CREAR | ACTUALIZAR | ELIMINAR | DUPLICAR | TOGGLE | SEVERIDAD | PARAMETROS | REORDENAR
        ManagerID       INT             NULL,
        ManagerName     NVARCHAR(200)   NULL,
        ValoresAntes    NVARCHAR(MAX)   NULL,      -- JSON con el estado previo (o NULL en CREAR)
        ValoresDespues  NVARCHAR(MAX)   NULL,      -- JSON con el estado nuevo (o NULL en ELIMINAR)
        FechaAccion     DATETIME2       NOT NULL DEFAULT SYSUTCDATETIME()
    );

    CREATE INDEX IX_ReglasAuditoria_Fecha ON ReglasAuditoria (FechaAccion DESC);
    CREATE INDEX IX_ReglasAuditoria_Tabla_Id ON ReglasAuditoria (TablaRegla, IdReglaOrigen);
END
GO

-- Verificar
SELECT TOP 10 * FROM ReglasAuditoria ORDER BY FechaAccion DESC;
GO
