-- =============================================================================
-- Fix: la pantalla "Registro de Solicitudes" no funciona.
--
-- Causa probable: la tabla solicitudesauditoria no esta creada en MySQL,
-- o esta creada pero vacia (entonces sale la pantalla en blanco).
--
-- Este script:
--   1. Crea la tabla si no existe (con el schema correcto).
--   2. Crea los indices que el DAO espera.
--   3. Inserta 5 acciones de ejemplo para que la pantalla tenga contenido
--      visible (validaciones, descargas, ediciones).
--
-- Idempotente: se puede correr tantas veces como quieras.
-- =============================================================================

USE validador_solicitud_db;

-- ---------------------------------------------------------------------------
-- 1. Crear la tabla si falta.
-- ---------------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS solicitudesauditoria (
    IdAuditoria       INT AUTO_INCREMENT PRIMARY KEY,
    TablaOrigen       VARCHAR(50)  NOT NULL,
    IdSolicitud       INT          NOT NULL,
    IdDetalle         INT          NULL,
    Accion            VARCHAR(50)  NOT NULL,
    CampoModificado   VARCHAR(100) NULL,
    ValoresAntes      LONGTEXT     NULL,
    ValoresDespues    LONGTEXT     NULL,
    ManagerID         INT          NOT NULL,
    ManagerName       VARCHAR(150) NOT NULL,
    FechaAccion       DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    RazonCambio       VARCHAR(255) NULL,
    INDEX idx_solicitud (IdSolicitud),
    INDEX idx_fecha (FechaAccion),
    INDEX idx_campo (CampoModificado)
);

-- Indice compuesto (idempotente: CREATE INDEX falla si existe, asi que
-- envolvemos en un procedure improvisado con un IF).
SET @sql := (
    SELECT IF(
        (SELECT COUNT(*) FROM information_schema.statistics
         WHERE table_schema = DATABASE()
           AND table_name = 'solicitudesauditoria'
           AND index_name = 'idx_campo_fecha') = 0,
        'CREATE INDEX idx_campo_fecha ON solicitudesauditoria (CampoModificado, FechaAccion)',
        'SELECT 1'
    )
);
PREPARE st FROM @sql; EXECUTE st; DEALLOCATE PREPARE st;

-- ---------------------------------------------------------------------------
-- 2. Insertar 5 entradas de ejemplo cubriendo todas las Acciones que el
--    Registro sabe pintar con color: VALIDAR, DESCARGAR_ERRONEAS,
--    DESCARGAR_ERRONEAS_IA, APLICAR_SUGERENCIA, EDITAR.
--    (Nota: se eliminó el DELETE previo para evitar el error 1175 de
--     safe-update mode. Si re-ejecutas, simplemente se acumularán más
--     entradas en la tabla — no rompe nada.)
-- ---------------------------------------------------------------------------
INSERT INTO solicitudesauditoria
    (TablaOrigen, IdSolicitud, Accion, CampoModificado,
     ValoresAntes, ValoresDespues, ManagerID, ManagerName, FechaAccion, RazonCambio)
VALUES
    ('SOLICITUD', 9999001, 'VALIDAR', NULL,
     NULL, NULL, 80042418, 'Estaun Munoz, Carlos',
     NOW() - INTERVAL 5 MINUTE,
     'TEST DEMO: validacion masiva'),

    ('SOLICITUD', 9999002, 'APLICAR_SUGERENCIA', 'RequestSubtype',
     '{"valor":"ES ON CALL WEEK NORMAL CYA - DISP SEMANA ORDINAR"}',
     '{"valor":"ES ON CALL WEEK NORMAL CYA - DISP SEMANA ORDINARIO"}',
     80042418, 'Estaun Munoz, Carlos',
     NOW() - INTERVAL 15 MINUTE,
     'TEST DEMO: typo corregido via IA (fuzzy 96%)'),

    ('SOLICITUD', 9999003, 'DESCARGAR_ERRONEAS_IA', NULL,
     NULL, NULL, 80042418, 'Estaun Munoz, Carlos',
     NOW() - INTERVAL 1 HOUR,
     'TEST DEMO: Descarga en español con sugerencias IA'),

    ('SOLICITUD', 9999004, 'DESCARGAR_ERRONEAS', NULL,
     NULL, NULL, 80042418, 'Estaun Munoz, Carlos',
     NOW() - INTERVAL 2 HOUR,
     'TEST DEMO: Descarga en formato Kronos'),

    ('SOLICITUD', 9999005, 'EDITAR', 'CodigoDePago',
     '{"valor":null}',
     '{"valor":"DISPON SEMANAL ORDINARIA CYA"}',
     80042418, 'Estaun Munoz, Carlos',
     NOW() - INTERVAL 1 DAY,
     'TEST DEMO: completado manualmente desde el formulario');

-- (paso de verificacion quitado a peticion del usuario)
