-- =============================================================================
-- SeedEmpresasValidas.sql
-- -----------------------------------------------------------------------------
-- Llena la tabla EmpresasValidas con la lista canonica de clientes que la app
-- ofrece como "Empresas validas" en Estadisticas > Por Cliente y en CMT-003
-- (validacion de empresa detectada por IA).
--
-- Idempotente: MERGE solo inserta filas que aun no existen.
--
-- Dependencia: la tabla EmpresasValidas debe existir. Si no, ejecuta primero
-- SQL\CreateTables.sql (seccion 8).
-- =============================================================================

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'EmpresasValidas')
BEGIN
    RAISERROR (
        'EmpresasValidas no existe. Ejecuta primero la seccion 8 de SQL\CreateTables.sql.',
        16, 1);
    RETURN;
END
GO

MERGE EmpresasValidas AS destino
USING (VALUES
    -- Banca / Seguros
    ('BBVA'),
    ('Banco Sabadell'),
    ('Banco Santander'),
    ('Banca March'),
    ('Bankinter'),
    ('Ibercaja'),
    ('Unicaja'),
    ('CaixaBank'),
    ('VidaCaixa'),
    ('SegurCaixa'),
    ('Andbank'),
    ('Cajamar'),
    ('ALLFUNDS'),
    ('Mapfre'),
    ('Santalucia'),
    ('Compensa'),
    ('Aviva'),
    ('Mutual Midat Cyclops'),
    ('MC Mutual'),
    ('DKV'),
    ('Novo Banco'),
    ('Credibom'),

    -- Retail / Industria
    ('Mango'),
    ('Mercadona'),
    ('Pikolin'),
    ('Puig'),
    ('Teka'),
    ('Gestamp'),
    ('Nordex'),
    ('Cirsa'),
    ('Finsa'),
    ('Maxam'),
    ('Inditex'),
    ('Codere'),
    ('TOUS'),
    ('Carrefour'),
    ('AGBAR'),
    ('Afflelou'),

    -- Telco / Energia / Transporte
    ('Telefonica'),
    ('Cellnex'),
    ('Orange'),
    ('Iberdrola'),
    ('EDP'),
    ('Redexis'),
    ('Renfe'),
    ('Seur'),
    ('Logista'),
    ('Logirail'),
    ('MRW'),

    -- Construccion / Utilities
    ('Acciona'),
    ('Ferrovial'),
    ('FCC'),
    ('Pladur'),

    -- Salud / Farma
    ('Sacyl'),
    ('Esteve'),
    ('Almirall'),
    ('Lusiadas'),

    -- Sector publico
    ('INE'),
    ('GENE'),
    ('Junta de Castilla la Mancha'),
    ('EJIE'),
    ('IMI'),
    ('SPMS Portugal'),
    ('SAS'),
    ('Xunta'),
    ('Aragonesa de Servicios Telematicos'),

    -- Media / Deporte
    ('LaLiga'),

    -- Consultoria / Otros
    ('GMV'),
    ('Mazars'),
    ('ICS'),
    ('UNIR'),
    ('MAPA'),
    ('Expal'),
    ('Pulcra'),
    ('Comercia'),
    ('IFEMA'),
    ('Eulen'),
    ('PRIMA'),
    ('FIPA'),
    ('Olympia'),
    ('ZURICH')
) AS origen (NombreEmpresa)
    ON destino.NombreEmpresa = origen.NombreEmpresa
WHEN NOT MATCHED THEN
    INSERT (NombreEmpresa) VALUES (origen.NombreEmpresa);
GO


-- =====================================================
-- Verificacion
-- =====================================================
SELECT COUNT(*) AS TotalEmpresas FROM EmpresasValidas;
SELECT NombreEmpresa FROM EmpresasValidas ORDER BY NombreEmpresa;
GO
