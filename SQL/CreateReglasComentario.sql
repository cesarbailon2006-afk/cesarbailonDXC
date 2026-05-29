-- Script para crear la tabla ReglasComentario en Azure SQL Database: Project_DXC
-- Esta tabla almacena las reglas de validacion del campo CommentsNotes que antes
-- estaban hardcodeadas en Validador_solicitud.ValidarAsync_Comment.
-- El motor de validacion en C# lee estas reglas y las ejecuta dinamicamente.

-- Tabla ReglasComentario
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'ReglasComentario')
BEGIN
    CREATE TABLE ReglasComentario (
        IdReglaComentario   INT             IDENTITY(1,1) PRIMARY KEY,
        Codigo              NVARCHAR(20)    NOT NULL,   -- Ej: "CMT-001"
        Campo               NVARCHAR(100)   NOT NULL,   -- Campo logico, ej: "CommentsNotes"
        Tabla               NVARCHAR(100)   NOT NULL,   -- Tabla logica, ej: "DetalleSolicitud"
        Severidad           NVARCHAR(20)    NOT NULL,   -- "ERROR" o "WARNING"
        Descripcion         NVARCHAR(500)   NOT NULL,   -- Mensaje descriptivo del error
        TipoValidacion      NVARCHAR(50)    NOT NULL,   -- Tipo de regla (ver catalogo abajo)
        Parametro1          NVARCHAR(500)   NULL,        -- Parametro adicional segun tipo
        Parametro2          NVARCHAR(500)   NULL,        -- Segundo parametro opcional
        Activa              BIT             NOT NULL DEFAULT 1,  -- 1=activa, 0=desactivada
        Orden               INT             NOT NULL DEFAULT 0   -- Orden de ejecucion
    );
END
GO

-- =====================================================
-- CATALOGO DE TipoValidacion para ReglasComentario:
-- =====================================================
-- COMMENT_OBLIGATORIO            -> CommentsNotes es null/vacio
-- COMMENT_PREFIJO_CODIGO         -> CommentsNotes no contiene un token con uno de los
--                                   prefijos de Parametro1 (separados por |), ej: "ES1-|PT1"
-- COMMENT_EMPRESA_VALIDA         -> CommentsNotes no contiene una empresa de la tabla
--                                   dbo.EmpresasValidas
-- COMMENT_DESCRIPCION_REQUERIDA  -> Tras quitar el codigo y la empresa, no queda ninguna
--                                   palabra descriptiva (alfanumerica)
-- =====================================================

-- Limpiar datos existentes para re-insertar (idempotente)
DELETE FROM ReglasComentario;
GO

-- =====================================================
-- REGLAS DE COMMENTS/NOTES (CMT-xxx)
-- =====================================================

INSERT INTO ReglasComentario (Codigo, Campo, Tabla, Severidad, Descripcion, TipoValidacion, Parametro1, Parametro2, Activa, Orden)
VALUES
-- CMT-001: CommentsNotes obligatorio
('CMT-001', 'CommentsNotes', 'DetalleSolicitud', 'ERROR',
 'Comments/Notes es obligatorio',
 'COMMENT_OBLIGATORIO', NULL, NULL, 1, 1),

-- CMT-002: Debe contener un codigo valido (ES1- o PT1)
('CMT-002', 'CommentsNotes', 'DetalleSolicitud', 'ERROR',
 'Comments/Notes debe contener un codigo valido que empiece por ES1- o PT1',
 'COMMENT_PREFIJO_CODIGO', 'ES1-|PT1', NULL, 1, 2),

-- CMT-003: Debe contener una empresa reconocida de la lista maestra
('CMT-003', 'CommentsNotes', 'DetalleSolicitud', 'WARNING',
 'Comments/Notes no contiene una empresa reconocida de la lista.',
 'COMMENT_EMPRESA_VALIDA', NULL, NULL, 1, 3),

-- CMT-004: Sin comentario descriptivo (solo codigo + empresa)
('CMT-004', 'CommentsNotes', 'DetalleSolicitud', 'WARNING',
 'Comments/Notes no contiene comentario descriptivo ademas del codigo y empresa',
 'COMMENT_DESCRIPCION_REQUERIDA', NULL, NULL, 1, 4);
GO

-- Verificar las reglas insertadas
SELECT Codigo, Campo, TipoValidacion, Severidad, Activa FROM ReglasComentario ORDER BY Orden;
GO
