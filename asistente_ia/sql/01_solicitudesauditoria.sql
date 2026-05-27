-- 01_solicitudesauditoria.sql
-- Auditoria de cambios sobre solicitudes y detallesolicitud.
-- Misma estructura que reglasauditoria (ya existente). Cada vez que un
-- manager edita una solicitud erronea, se inserta una fila con el JSON
-- de antes y despues. Esto es el "oro" que alimentara la Capa 3 del IA.

USE validador_solicitud_db;

CREATE TABLE IF NOT EXISTS solicitudesauditoria (
    IdAuditoria       INT AUTO_INCREMENT PRIMARY KEY,
    TablaOrigen       VARCHAR(50)  NOT NULL,    -- 'SOLICITUD' o 'DETALLESOLICITUD'
    IdSolicitud       INT          NOT NULL,
    IdDetalle         INT          NULL,
    Accion            VARCHAR(50)  NOT NULL,    -- 'EDITAR', 'APLICAR_SUGERENCIA', 'VALIDAR'
    CampoModificado   VARCHAR(100) NULL,        -- ej. 'Manager', 'CodigoPago'
    ValoresAntes      LONGTEXT     NULL,        -- JSON con la fila entera antes
    ValoresDespues    LONGTEXT     NULL,        -- JSON con la fila entera despues
    ManagerID         INT          NOT NULL,
    ManagerName       VARCHAR(150) NOT NULL,
    FechaAccion       DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    RazonCambio       VARCHAR(255) NULL,        -- opcional, regla que disparo el cambio
    INDEX idx_solicitud (IdSolicitud),
    INDEX idx_fecha (FechaAccion),
    INDEX idx_campo (CampoModificado)
);

-- Index compuesto para el query mas frecuente:
-- "dame todas las correcciones del campo X en los ultimos N dias"
CREATE INDEX idx_campo_fecha ON solicitudesauditoria (CampoModificado, FechaAccion);
