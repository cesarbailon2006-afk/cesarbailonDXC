-- =============================================================================
-- CreatePrefijosEmpresa.sql
-- -----------------------------------------------------------------------------
-- Objetivo:
--   1) Crear PrefijosEmpresa (nueva) con seed de prefijos conocidos de WBS.xlsx.
--   2) Crear ReglasComentarioTemp como DUPLICADO de ReglasComentario mas las
--      dos nuevas reglas de cross-check (CMT-005 y CMT-006).
--
-- Motivo del duplicado:
--   La API Python lee ReglasComentario y podria no reconocer los nuevos
--   TipoValidacion. Para no arriesgar la validacion en produccion, dejamos la
--   tabla original intacta y apuntamos el motor C# (cross-check) a la copia.
--
-- Idempotente: se puede ejecutar varias veces sin duplicar filas.
-- =============================================================================


-- =====================================================
-- 1) Tabla PrefijosEmpresa (prefijo de codigo WBS -> empresa)
-- =====================================================
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'PrefijosEmpresa')
BEGIN
    CREATE TABLE PrefijosEmpresa (
        IdPrefijo   INT             IDENTITY(1,1) PRIMARY KEY,
        Prefijo     NVARCHAR(10)    NOT NULL,
        Empresa     NVARCHAR(100)   NOT NULL,
        Activo      BIT             NOT NULL DEFAULT 1,
        FechaAlta   DATETIME        NOT NULL DEFAULT GETDATE(),
        CONSTRAINT UQ_PrefijosEmpresa_Prefijo UNIQUE (Prefijo)
    );
END
GO

-- Seed ampliado desde WBS.xlsx. Solo se incluyen prefijos inequivocos:
-- si un mismo prefijo aparece con empresas distintas (ST, BS, AF, UR, CM, MCM,
-- RD, AB, CAF, KON, NW, APP, APPS, OMC, PS, GP, G, ITO, IWO) NO se agrega aqui
-- a proposito. Esos casos disparan CMT-005 (prefijo no registrado) y se
-- resuelven manualmente.
MERGE PrefijosEmpresa AS destino
USING (VALUES
    -- Banca / Seguros
    ('BB',   'BBVA'),
    ('SL',   'Santalucia'),
    ('MAP',  'Mapfre'),
    ('MP',   'Mapfre'),
    ('BM',   'Banca March'),
    ('BK',   'Bankinter'),
    ('IJ',   'Ibercaja'),
    ('UCJ',  'Unicaja'),
    ('VX',   'VidaCaixa'),
    ('CX',   'CaixaBank'),
    ('SX',   'SegurCaixa'),
    ('CMP',  'Compensa'),
    ('AV',   'Aviva'),
    ('CDR',  'Codere'),

    -- Retail / Industria
    ('MNG',  'Mango'),
    ('MN',   'Mango'),
    ('MC',   'Mercadona'),
    ('PKL',  'Pikolin'),
    ('PU',   'Puig'),
    ('TEK',  'Teka'),
    ('GST',  'Gestamp'),
    ('NX',   'Nordex'),
    ('CIR',  'Cirsa'),
    ('FS',   'Finsa'),
    ('MX',   'Maxam'),
    ('TIEA', 'Inditex'),
    ('GCP',  'Inditex'),

    -- Telco / Energia / Transporte
    ('TF',   'Telefonica'),
    ('CEL',  'Cellnex'),
    ('SV',   'Cellnex'),
    ('OR',   'Orange'),
    ('IB',   'Iberdrola'),
    ('RNF',  'Renfe'),
    ('SE',   'Seur'),
    ('CA',   'Carrefour'),
    ('LO',   'Logista'),
    ('LGR',  'Logirail'),
    ('MR',   'MRW'),
    ('FE',   'Ferrovial'),
    ('PX',   'FCC'),
    ('AQ',   'FCC'),

    -- Construccion / Utilities
    ('AC',   'Acciona'),

    -- Salud / Farma
    ('DKV',  'DKV'),
    ('CL',   'Sacyl'),
    ('EH',   'Esteve'),
    ('ALM',  'Almirall'),

    -- Sector publico
    ('NE',   'INE'),
    ('GC',   'GENE'),
    ('JCC',  'Junta de Castilla la Mancha'),
    ('EJI',  'EJIE'),
    ('AYB',  'IMI'),

    -- Media / Deporte
    ('LN',   'LaLiga'),

    -- Consultoria / Otros
    ('GM',   'GMV'),
    ('MZ',   'Mazars'),
    ('ICS',  'ICS'),
    ('UNI',  'UNIR'),
    ('MA',   'MAPA'),
    ('EXP',  'Expal'),
    ('PC',   'Pulcra'),
    ('CO',   'Comercia'),
    ('IFM',  'IFEMA'),
    ('GEE',  'Eulen'),
    ('WC',   'PRIMA'),
    ('FIP',  'FIPA'),
    ('OLY',  'Olympia'),

    -- Portugal (PT1-*)
    ('NB',   'Novo Banco'),
    ('CB',   'Credibom'),
    ('HPP',  'Lusiadas'),
    ('EDP',  'EDP'),
    ('SPMS', 'SPMS Portugal')
) AS origen (Prefijo, Empresa)
    ON destino.Prefijo = origen.Prefijo
WHEN MATCHED THEN
    UPDATE SET Empresa = origen.Empresa, Activo = 1
WHEN NOT MATCHED THEN
    INSERT (Prefijo, Empresa) VALUES (origen.Prefijo, origen.Empresa);
GO


-- =====================================================
-- 2) Tabla ReglasComentarioTemp (duplicado temporal de ReglasComentario)
-- =====================================================
-- Misma estructura que ReglasComentario. Contiene TODAS las reglas de la tabla
-- original MAS las dos nuevas de cross-check (CMT-005 y CMT-006).
-- El motor C# del cross-check lee de esta tabla; la API Python sigue leyendo
-- de la original.
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'ReglasComentarioTemp')
BEGIN
    CREATE TABLE ReglasComentarioTemp (
        IdReglaComentario   INT             IDENTITY(1,1) PRIMARY KEY,
        Codigo              NVARCHAR(20)    NOT NULL,
        Campo               NVARCHAR(100)   NOT NULL,
        Tabla               NVARCHAR(100)   NOT NULL,
        Severidad           NVARCHAR(20)    NOT NULL,
        Descripcion         NVARCHAR(500)   NOT NULL,
        TipoValidacion      NVARCHAR(50)    NOT NULL,
        Parametro1          NVARCHAR(500)   NULL,
        Parametro2          NVARCHAR(500)   NULL,
        Activa              BIT             NOT NULL DEFAULT 1,
        Orden               INT             NOT NULL DEFAULT 0,
        CONSTRAINT UQ_ReglasComentarioTemp_Codigo UNIQUE (Codigo)
    );
END
GO

-- Copiar/sincronizar CMT-001..004 desde la tabla original. Si un admin cambia
-- Activa en la original, tras re-ejecutar este script se propaga a la copia.
MERGE ReglasComentarioTemp AS destino
USING (
    SELECT Codigo, Campo, Tabla, Severidad, Descripcion, TipoValidacion,
           Parametro1, Parametro2, Activa, Orden
    FROM ReglasComentario
) AS origen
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
        Activa = origen.Activa,
        Orden = origen.Orden
WHEN NOT MATCHED THEN
    INSERT (Codigo, Campo, Tabla, Severidad, Descripcion, TipoValidacion,
            Parametro1, Parametro2, Activa, Orden)
    VALUES (origen.Codigo, origen.Campo, origen.Tabla, origen.Severidad,
            origen.Descripcion, origen.TipoValidacion, origen.Parametro1,
            origen.Parametro2, origen.Activa, origen.Orden);
GO

-- Insertar CMT-005, CMT-006 y CMT-007 solo en la tabla temp (no tocamos la original)
MERGE ReglasComentarioTemp AS destino
USING (VALUES
    ('CMT-005', 'CommentsNotes', 'DetalleSolicitud', 'WARNING',
     'Prefijo del codigo no registrado en PrefijosEmpresa (posible cliente nuevo)',
     'COMMENT_PREFIJO_NUEVO', NULL, NULL, 1, 5),
    ('CMT-006', 'CommentsNotes', 'DetalleSolicitud', 'WARNING',
     'La empresa detectada por IA no coincide con la resuelta por el codigo WBS',
     'COMMENT_CROSSCHECK_EMPRESA', NULL, NULL, 1, 6),
    ('CMT-007', 'CommentsNotes', 'DetalleSolicitud', 'WARNING',
     'El comentario menciona codigos de empresas distintas',
     'COMMENT_CODIGOS_MULTIEMPRESA', NULL, NULL, 1, 7)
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


-- =====================================================
-- Verificacion
-- =====================================================
SELECT COUNT(*) AS TotalPrefijos FROM PrefijosEmpresa WHERE Activo = 1;
SELECT Prefijo, Empresa FROM PrefijosEmpresa ORDER BY Empresa, Prefijo;
SELECT Codigo, TipoValidacion, Severidad, Activa FROM ReglasComentarioTemp ORDER BY Orden;
GO
