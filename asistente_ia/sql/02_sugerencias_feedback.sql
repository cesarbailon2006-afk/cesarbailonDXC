-- 02_sugerencias_feedback.sql
-- Feedback del manager sobre las sugerencias del Asistente IA.
-- Esta tabla cierra el bucle de mejora: cada vez que el manager pulsa
-- "Aplicar", "Editar" o ignora una sugerencia, se inserta una fila.
-- El script de reentrenamiento la usara para reforzar lo que funciona y
-- corregir lo que no.

USE validador_solicitud_db;

CREATE TABLE IF NOT EXISTS sugerencias_feedback (
    IdFeedback       INT AUTO_INCREMENT PRIMARY KEY,
    IdSolicitud      INT          NOT NULL,
    Campo            VARCHAR(100) NOT NULL,
    ReglaViolada     VARCHAR(100) NOT NULL,
    ValorOriginal    VARCHAR(500) NOT NULL,
    ValorSugerido    VARCHAR(500) NULL,        -- lo que devolvio el IA
    ValorFinal       VARCHAR(500) NULL,        -- lo que finalmente quedo
    MetodoIA         VARCHAR(50)  NULL,        -- fuzzy | embedding | clasificador
    ConfianzaIA      DECIMAL(4,3) NULL,
    Resultado        VARCHAR(20)  NOT NULL,    -- 'ACEPTADA', 'EDITADA', 'RECHAZADA', 'IGNORADA'
    ManagerID        INT          NOT NULL,
    FechaFeedback    DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    INDEX idx_solicitud (IdSolicitud),
    INDEX idx_campo (Campo),
    INDEX idx_resultado (Resultado),
    INDEX idx_fecha (FechaFeedback)
);

-- Vista de utilidad: tasa de aceptacion por campo, ultimos 30 dias.
-- Util para el dashboard de Estadisticas que ya existe en el proyecto.
CREATE OR REPLACE VIEW vw_tasa_aceptacion_ia AS
SELECT
    Campo,
    MetodoIA,
    COUNT(*) AS TotalSugerencias,
    SUM(CASE WHEN Resultado = 'ACEPTADA' THEN 1 ELSE 0 END) AS Aceptadas,
    ROUND(100 * SUM(CASE WHEN Resultado = 'ACEPTADA' THEN 1 ELSE 0 END) / COUNT(*), 1)
        AS PorcentajeAceptacion
FROM sugerencias_feedback
WHERE FechaFeedback >= DATE_SUB(NOW(), INTERVAL 30 DAY)
GROUP BY Campo, MetodoIA;
