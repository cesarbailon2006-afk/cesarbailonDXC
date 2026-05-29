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
-- 1) Tabla PrefijosEmpresa (prefijo de codigo WBS + pais -> empresa)
-- =====================================================
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'PrefijosEmpresa')
BEGIN
    CREATE TABLE PrefijosEmpresa (
        IdPrefijo   INT             IDENTITY(1,1) PRIMARY KEY,
        Prefijo     NVARCHAR(10)    NOT NULL,
        Pais        NVARCHAR(5)     NOT NULL DEFAULT 'ES',
        Empresa     NVARCHAR(100)   NOT NULL,
        Activo      BIT             NOT NULL DEFAULT 1,
        FechaAlta   DATETIME        NOT NULL DEFAULT GETDATE(),
        CONSTRAINT UQ_PrefijosEmpresa_PrefijoPais UNIQUE (Prefijo, Pais)
    );
END
GO

-- Migracion idempotente: si la tabla existe con el esquema antiguo
-- (sin Pais y con UQ solo sobre Prefijo), la evolucionamos en sitio.
IF EXISTS (SELECT * FROM sys.tables WHERE name = 'PrefijosEmpresa')
   AND NOT EXISTS (SELECT * FROM sys.columns
                   WHERE Name = 'Pais'
                     AND Object_ID = OBJECT_ID('PrefijosEmpresa'))
BEGIN
    ALTER TABLE PrefijosEmpresa ADD Pais NVARCHAR(5) NOT NULL DEFAULT 'ES';
END
GO

IF EXISTS (SELECT * FROM sys.key_constraints
           WHERE name = 'UQ_PrefijosEmpresa_Prefijo'
             AND parent_object_id = OBJECT_ID('PrefijosEmpresa'))
BEGIN
    ALTER TABLE PrefijosEmpresa DROP CONSTRAINT UQ_PrefijosEmpresa_Prefijo;
END
GO

IF NOT EXISTS (SELECT * FROM sys.key_constraints
               WHERE name = 'UQ_PrefijosEmpresa_PrefijoPais'
                 AND parent_object_id = OBJECT_ID('PrefijosEmpresa'))
BEGIN
    ALTER TABLE PrefijosEmpresa
        ADD CONSTRAINT UQ_PrefijosEmpresa_PrefijoPais UNIQUE (Prefijo, Pais);
END
GO

-- Seed ampliado desde WBS.xlsx. Solo se incluyen prefijos inequivocos:
-- si un mismo prefijo aparece con empresas distintas (ST, BS, AF, UR, CM, MCM,
-- RD, AB, CAF, KON, NW, APP, APPS, OMC, PS, GP, G, ITO, IWO) NO se agrega aqui
-- a proposito. Esos casos disparan CMT-005 (prefijo no registrado) y se
-- resuelven manualmente.
--
-- Pais: 'ES' para proyectos ES1-*, 'PT' para PT1-*. Un mismo prefijo puede
-- coexistir en ambos paises si llega a haberlo (hoy no ocurre).
MERGE PrefijosEmpresa AS destino
USING (VALUES
    -- Banca / Seguros (ES)
    ('BB',   'ES', 'BBVA'),
    ('SL',   'ES', 'Santalucia'),
    ('MAP',  'ES', 'Mapfre'),
    ('MP',   'ES', 'Mapfre'),
    ('BM',   'ES', 'Banca March'),
    ('BK',   'ES', 'Bankinter'),
    ('IJ',   'ES', 'Ibercaja'),
    ('UCJ',  'ES', 'Unicaja'),
    ('VX',   'ES', 'VidaCaixa'),
    ('CX',   'ES', 'CaixaBank'),
    ('SX',   'ES', 'SegurCaixa'),
    ('CMP',  'ES', 'Compensa'),
    ('AV',   'ES', 'Aviva'),
    ('CDR',  'ES', 'Codere'),

    -- Retail / Industria (ES)
    ('MNG',  'ES', 'Mango'),
    ('MN',   'ES', 'Mango'),
    ('MC',   'ES', 'Mercadona'),
    ('PKL',  'ES', 'Pikolin'),
    ('PU',   'ES', 'Puig'),
    ('TEK',  'ES', 'Teka'),
    ('GST',  'ES', 'Gestamp'),
    ('NX',   'ES', 'Nordex'),
    ('CIR',  'ES', 'Cirsa'),
    ('FS',   'ES', 'Finsa'),
    ('MX',   'ES', 'Maxam'),
    ('TIEA', 'ES', 'Inditex'),
    ('GCP',  'ES', 'Inditex'),

    -- Telco / Energia / Transporte (ES)
    ('TF',   'ES', 'Telefonica'),
    ('CEL',  'ES', 'Cellnex'),
    ('SV',   'ES', 'Cellnex'),
    ('OR',   'ES', 'Orange'),
    ('IB',   'ES', 'Iberdrola'),
    ('RNF',  'ES', 'Renfe'),
    ('SE',   'ES', 'Seur'),
    ('CA',   'ES', 'Carrefour'),
    ('LO',   'ES', 'Logista'),
    ('LGR',  'ES', 'Logirail'),
    ('MR',   'ES', 'MRW'),
    ('FE',   'ES', 'Ferrovial'),
    ('PX',   'ES', 'FCC'),
    ('AQ',   'ES', 'FCC'),

    -- Construccion / Utilities (ES)
    ('AC',   'ES', 'Acciona'),

    -- Salud / Farma (ES)
    ('DKV',  'ES', 'DKV'),
    ('CL',   'ES', 'Sacyl'),
    ('EH',   'ES', 'Esteve'),
    ('ALM',  'ES', 'Almirall'),

    -- Sector publico (ES)
    ('NE',   'ES', 'INE'),
    ('GC',   'ES', 'GENE'),
    ('JCC',  'ES', 'Junta de Castilla la Mancha'),
    ('EJI',  'ES', 'EJIE'),
    ('AYB',  'ES', 'IMI'),

    -- Media / Deporte (ES)
    ('LN',   'ES', 'LaLiga'),

    -- Consultoria / Otros (ES)
    ('GM',   'ES', 'GMV'),
    ('MZ',   'ES', 'Mazars'),
    ('ICS',  'ES', 'ICS'),
    ('UNI',  'ES', 'UNIR'),
    ('MA',   'ES', 'MAPA'),
    ('EXP',  'ES', 'Expal'),
    ('PC',   'ES', 'Pulcra'),
    ('CO',   'ES', 'Comercia'),
    ('IFM',  'ES', 'IFEMA'),
    ('GEE',  'ES', 'Eulen'),
    ('WC',   'ES', 'PRIMA'),
    ('FIP',  'ES', 'FIPA'),
    ('OLY',  'ES', 'Olympia'),

    -- Portugal (PT1-*)
    ('NB',   'PT', 'Novo Banco'),
    ('CB',   'PT', 'Credibom'),
    ('HPP',  'PT', 'Lusiadas'),
    ('EDP',  'PT', 'EDP'),
    ('SPMS', 'PT', 'SPMS Portugal')
) AS origen (Prefijo, Pais, Empresa)
    ON destino.Prefijo = origen.Prefijo AND destino.Pais = origen.Pais
WHEN MATCHED THEN
    UPDATE SET Empresa = origen.Empresa, Activo = 1
WHEN NOT MATCHED THEN
    INSERT (Prefijo, Pais, Empresa) VALUES (origen.Prefijo, origen.Pais, origen.Empresa);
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

-- Insertar CMT-005..008 solo en la tabla temp (no tocamos la original)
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
     'COMMENT_CODIGOS_MULTIEMPRESA', NULL, NULL, 1, 7),
    ('CMT-008', 'CommentsNotes', 'DetalleSolicitud', 'WARNING',
     'Empresa inferida del codigo; se recomienda escribir el nombre explicitamente en el comentario',
     'COMMENT_EMPRESA_INFERIDA_POR_CODIGO', NULL, NULL, 1, 8)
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
SELECT Prefijo, Pais, Empresa FROM PrefijosEmpresa ORDER BY Pais, Empresa, Prefijo;
SELECT Codigo, TipoValidacion, Severidad, Activa FROM ReglasComentarioTemp ORDER BY Orden;
GO
