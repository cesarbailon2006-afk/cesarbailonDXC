-- Script para crear la tabla PrefijosEmpresa y registrar las reglas de
-- cross-check (CMT-005 y CMT-006) en ReglasComentario.
--
-- OBJETIVO
-- Resolver la empresa de una solicitud a partir del prefijo de letras del
-- codigo WBS (ej. "BB" en ES1-8BB31.01.02 => BBVA) cuando el nombre de la
-- empresa no aparece explicito en el texto del comentario.
--
-- Este enfoque complementa a la deteccion por IA que ya existe en la tabla
-- dbo.EmpresasValidas y permite cruzar ambos resultados (cross-check).

-- =====================================================
-- Tabla PrefijosEmpresa (prefijo de codigo WBS -> empresa)
-- =====================================================
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'PrefijosEmpresa')
BEGIN
    CREATE TABLE PrefijosEmpresa (
        IdPrefijo   INT             IDENTITY(1,1) PRIMARY KEY,
        Prefijo     NVARCHAR(10)    NOT NULL,   -- Ej: "BB", "MAP", "MNG"
        Empresa     NVARCHAR(100)   NOT NULL,   -- Ej: "BBVA", "Mapfre", "Mango"
        Activo      BIT             NOT NULL DEFAULT 1,
        FechaAlta   DATETIME        NOT NULL DEFAULT GETDATE(),
        CONSTRAINT UQ_PrefijosEmpresa_Prefijo UNIQUE (Prefijo)
    );
END
GO

-- Semilla inicial con prefijos confirmados desde WBS.xlsx.
-- Ampliar manualmente conforme se detecten nuevos clientes / prefijos.
-- NOTA: si la tabla ya tiene datos, el MERGE actualiza sin duplicar.
MERGE PrefijosEmpresa AS destino
USING (VALUES
    ('BB',  'BBVA'),
    ('SL',  'Santalucia'),
    ('MAP', 'Mapfre'),
    ('GST', 'Gestamp'),
    ('MN',  'Mango'),
    ('MNG', 'Mango')
) AS origen (Prefijo, Empresa)
    ON destino.Prefijo = origen.Prefijo
WHEN MATCHED THEN
    UPDATE SET Empresa = origen.Empresa, Activo = 1
WHEN NOT MATCHED THEN
    INSERT (Prefijo, Empresa) VALUES (origen.Prefijo, origen.Empresa);
GO

-- =====================================================
-- Nuevas reglas en ReglasComentario (cross-check)
-- =====================================================
-- CMT-005: el prefijo extraido del codigo no esta registrado en
--          PrefijosEmpresa. Indica cliente nuevo / prefijo huerfano.
-- CMT-006: la empresa resuelta por codigo discrepa de la empresa detectada
--          por la IA en el texto. Senal para auditar.
--
-- Ambas reglas son enforced por el Validador_solicitud en C#, pero se
-- almacenan aqui para permitir toggle desde la vista de administracion.

MERGE ReglasComentario AS destino
USING (VALUES
    ('CMT-005', 'CommentsNotes', 'DetalleSolicitud', 'WARNING',
     'Prefijo del codigo no registrado en PrefijosEmpresa (posible cliente nuevo)',
     'COMMENT_PREFIJO_NUEVO', NULL, NULL, 1, 5),
    ('CMT-006', 'CommentsNotes', 'DetalleSolicitud', 'WARNING',
     'La empresa detectada por IA no coincide con la resuelta por el codigo WBS',
     'COMMENT_CROSSCHECK_EMPRESA', NULL, NULL, 1, 6)
) AS origen (Codigo, Campo, Tabla, Severidad, Descripcion, TipoValidacion,
             Parametro1, Parametro2, Activa, Orden)
    ON destino.Codigo = origen.Codigo
WHEN MATCHED THEN
    UPDATE SET
        Campo = origen.Campo,
        Tabla = origen.Tabla,
        Severidad = origen.Severidad,
        Descripcion = origen.Descripcion,
        TipoValidacion = origen.TipoValidacion,
        Parametro1 = origen.Parametro1,
        Parametro2 = origen.Parametro2,
        Orden = origen.Orden
WHEN NOT MATCHED THEN
    INSERT (Codigo, Campo, Tabla, Severidad, Descripcion, TipoValidacion,
            Parametro1, Parametro2, Activa, Orden)
    VALUES (origen.Codigo, origen.Campo, origen.Tabla, origen.Severidad,
            origen.Descripcion, origen.TipoValidacion, origen.Parametro1,
            origen.Parametro2, origen.Activa, origen.Orden);
GO

-- Verificacion
SELECT Prefijo, Empresa, Activo FROM PrefijosEmpresa ORDER BY Prefijo;
SELECT Codigo, TipoValidacion, Severidad, Activa FROM ReglasComentario ORDER BY Orden;
GO
