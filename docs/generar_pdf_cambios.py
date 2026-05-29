"""
Genera el PDF tecnico "Cambios_CrossCheck_Abril2026.pdf" con el detalle de los
cinco commits aplicados en la rama Lira_pruebas. Se ejecuta una vez y el
resultado se ignora por git (ver .gitignore: carpeta docs/).
"""
from pathlib import Path

from reportlab.lib import colors
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import ParagraphStyle, getSampleStyleSheet
from reportlab.lib.units import cm
from reportlab.platypus import (
    PageBreak,
    Paragraph,
    SimpleDocTemplate,
    Spacer,
    Table,
    TableStyle,
)

SALIDA = Path(__file__).parent / "Cambios_CrossCheck_Abril2026.pdf"

# -------------------------------------------------------------------
# Estilos
# -------------------------------------------------------------------
base = getSampleStyleSheet()

titulo_portada = ParagraphStyle(
    "TituloPortada",
    parent=base["Title"],
    fontSize=26,
    leading=32,
    alignment=1,
    spaceAfter=18,
)

subtitulo_portada = ParagraphStyle(
    "SubtituloPortada",
    parent=base["Normal"],
    fontSize=14,
    leading=18,
    alignment=1,
    textColor=colors.HexColor("#555555"),
    spaceAfter=10,
)

h1 = ParagraphStyle(
    "H1",
    parent=base["Heading1"],
    fontSize=18,
    leading=22,
    spaceBefore=12,
    spaceAfter=10,
    textColor=colors.HexColor("#1f3a5f"),
)

h2 = ParagraphStyle(
    "H2",
    parent=base["Heading2"],
    fontSize=14,
    leading=18,
    spaceBefore=8,
    spaceAfter=6,
    textColor=colors.HexColor("#2c4a6b"),
)

h3 = ParagraphStyle(
    "H3",
    parent=base["Heading3"],
    fontSize=12,
    leading=15,
    spaceBefore=6,
    spaceAfter=4,
    textColor=colors.HexColor("#3c5a7b"),
)

normal = ParagraphStyle(
    "Cuerpo",
    parent=base["Normal"],
    fontSize=10,
    leading=14,
    spaceAfter=6,
    alignment=4,  # justificado
)

viñeta = ParagraphStyle(
    "Vineta",
    parent=normal,
    leftIndent=14,
    bulletIndent=2,
    spaceAfter=3,
)

codigo = ParagraphStyle(
    "Codigo",
    parent=base["Code"],
    fontSize=9,
    leading=11,
    backColor=colors.HexColor("#f2f4f7"),
    borderColor=colors.HexColor("#d0d7e2"),
    borderWidth=0.5,
    borderPadding=4,
    leftIndent=4,
    rightIndent=4,
    spaceBefore=4,
    spaceAfter=6,
)

nota = ParagraphStyle(
    "Nota",
    parent=normal,
    fontSize=9,
    leading=12,
    backColor=colors.HexColor("#fff8e6"),
    borderColor=colors.HexColor("#e8c975"),
    borderWidth=0.5,
    borderPadding=6,
    leftIndent=0,
    rightIndent=0,
    spaceBefore=6,
    spaceAfter=6,
)


# -------------------------------------------------------------------
# Helpers
# -------------------------------------------------------------------
def p(texto, estilo=normal):
    return Paragraph(texto, estilo)


def lista(items, estilo=viñeta):
    return [Paragraph(f"&bull;&nbsp;&nbsp;{t}", estilo) for t in items]


def tabla_resumen(filas, col_widths=None):
    t = Table(filas, colWidths=col_widths, hAlign="LEFT")
    t.setStyle(
        TableStyle(
            [
                ("BACKGROUND", (0, 0), (-1, 0), colors.HexColor("#1f3a5f")),
                ("TEXTCOLOR", (0, 0), (-1, 0), colors.white),
                ("FONTNAME", (0, 0), (-1, 0), "Helvetica-Bold"),
                ("FONTSIZE", (0, 0), (-1, -1), 9),
                ("BOTTOMPADDING", (0, 0), (-1, 0), 6),
                ("TOPPADDING", (0, 0), (-1, 0), 6),
                ("BACKGROUND", (0, 1), (-1, -1), colors.HexColor("#f9fafb")),
                ("ROWBACKGROUNDS", (0, 1), (-1, -1), [colors.white, colors.HexColor("#f1f4f8")]),
                ("GRID", (0, 0), (-1, -1), 0.25, colors.HexColor("#d0d7e2")),
                ("VALIGN", (0, 0), (-1, -1), "TOP"),
                ("LEFTPADDING", (0, 0), (-1, -1), 6),
                ("RIGHTPADDING", (0, 0), (-1, -1), 6),
                ("TOPPADDING", (0, 1), (-1, -1), 4),
                ("BOTTOMPADDING", (0, 1), (-1, -1), 4),
            ]
        )
    )
    return t


# -------------------------------------------------------------------
# Documento
# -------------------------------------------------------------------
doc = SimpleDocTemplate(
    str(SALIDA),
    pagesize=A4,
    leftMargin=2.2 * cm,
    rightMargin=2.2 * cm,
    topMargin=2.0 * cm,
    bottomMargin=2.0 * cm,
    title="Cambios Cross-Check Comentarios - Abril 2026",
    author="Osman Alexander Lira Caceres",
)

story = []

# -------------------------------------------------------------------
# Portada
# -------------------------------------------------------------------
story.append(Spacer(1, 4 * cm))
story.append(p("Mejoras del complemento de lectura", titulo_portada))
story.append(p("Cross-check determinista de comentarios WBS", subtitulo_portada))
story.append(Spacer(1, 1 * cm))
story.append(
    p(
        "Documento tecnico que detalla los cinco commits aplicados en la rama "
        "<b>Lira_pruebas</b> para mejorar el cross-check entre la empresa "
        "resuelta por codigo WBS y la empresa detectada por la API de IA.",
        subtitulo_portada,
    )
)
story.append(Spacer(1, 2 * cm))

meta = [
    ["Proyecto", "Project_DXC / ProyectoExcel"],
    ["Rama", "Lira_pruebas"],
    ["Fecha", "22 de abril de 2026"],
    ["Autor", "Osman Alexander Lira Caceres"],
    ["Commits cubiertos", "6d2586d, 9f7ac0b, 5c3026b, 414fb2b, cdb207d"],
]
story.append(tabla_resumen(meta, col_widths=[4.5 * cm, 10.5 * cm]))

story.append(PageBreak())

# -------------------------------------------------------------------
# Indice
# -------------------------------------------------------------------
story.append(p("Indice", h1))
indice = [
    "1. Resumen ejecutivo",
    "2. Contexto: que es el cross-check y por que existe",
    "3. Commit 6d2586d - Mejora en complemento de lectura (PT1, normalizacion, sentinels)",
    "4. Commit 9f7ac0b - Logger y cache invalidation en reglas de comentario",
    "5. Commit 5c3026b - Soporte de multiples codigos WBS por comentario + CMT-007",
    "6. Commit 414fb2b - Desambiguar PrefijosEmpresa por pais ES/PT",
    "7. Commit cdb207d - UI para registrar prefijos de empresa desde Reglas",
    "8. Pasos de despliegue",
    "9. Cosas que NO se hicieron (y por que)",
    "10. Impacto esperado y metricas recomendadas",
]
for item in indice:
    story.append(p(item, normal))
story.append(PageBreak())

# -------------------------------------------------------------------
# 1. Resumen ejecutivo
# -------------------------------------------------------------------
story.append(p("1. Resumen ejecutivo", h1))
story.append(
    p(
        "Se han aplicado cinco commits en la rama <b>Lira_pruebas</b> que "
        "mejoran de forma incremental el modulo de cross-check de comentarios "
        "(reglas CMT-005, CMT-006 y nueva CMT-007). El objetivo es reducir "
        "falsos positivos, dar observabilidad al fallo silencioso de la API "
        "Python y cerrar el bucle de mantenimiento de prefijos permitiendo "
        "que un administrador registre un nuevo prefijo desde la interfaz "
        "sin tener que editar SQL."
    )
)
story.append(p("Cambios aplicados:", h3))
for item in [
    "<b>6d2586d</b> - Regex de WBS acepta PT1 ademas de ES1, normalizacion de nombres de empresa (acentos, S.A./S.L.) y hashset centralizado de valores sentinel (Sin detectar, Desconocido, N/A).",
    "<b>9f7ac0b</b> - Inyeccion de <font face='Courier'>ILogger</font> en Validador_solicitud y sustitucion de catches silenciosos por logs estructurados. Propagacion del flag <font face='Courier'>Activa</font> a <font face='Courier'>ReglasComentarioTemp</font> con invalidacion de cache.",
    "<b>5c3026b</b> - Deteccion de multiples codigos WBS por comentario, con logica para distinguir el caso de una empresa unica (CMT-006) frente a varias empresas mezcladas (CMT-007, nueva regla).",
    "<b>414fb2b</b> - Columna <font face='Courier'>Pais</font> en <font face='Courier'>PrefijosEmpresa</font>, clave unica compuesta <font face='Courier'>(Prefijo, Pais)</font>, migracion SQL idempotente y soporte en DAO y regex.",
    "<b>cdb207d</b> - Nueva pestana <b>Prefijos de empresa</b> en /Reglas con formulario de alta, tabla listada y toggle activo/inactivo. Todo via AJAX siguiendo el patron ya existente en la vista.",
]:
    story.append(p(f"&bull;&nbsp;&nbsp;{item}", viñeta))

story.append(
    p(
        "Todos los cambios compilan sin errores (54 warnings preexistentes de "
        "nulabilidad, no relacionados con estos commits).",
        nota,
    )
)

story.append(PageBreak())

# -------------------------------------------------------------------
# 2. Contexto
# -------------------------------------------------------------------
story.append(p("2. Contexto: que es el cross-check y por que existe", h1))
story.append(
    p(
        "El proyecto valida comentarios del campo <font face='Courier'>CommentsNotes</font> "
        "en dos capas complementarias:"
    )
)
story.append(
    p(
        "&bull;&nbsp;&nbsp;<b>Capa IA (API Python)</b>: aplica CMT-001 a CMT-004 "
        "(obligatorio, prefijo de codigo, empresa reconocida, descripcion requerida). "
        "Es flexible con lenguaje natural pero se equivoca con comentarios caoticos.",
        viñeta,
    )
)
story.append(
    p(
        "&bull;&nbsp;&nbsp;<b>Capa determinista (C#)</b>: extrae con regex el "
        "codigo WBS (ES1-* o PT1-*) del comentario y lo resuelve contra la tabla "
        "<font face='Courier'>PrefijosEmpresa</font>. Cuando el codigo encuentra empresa, "
        "la respuesta es 100% fiable.",
        viñeta,
    )
)
story.append(
    p(
        "El cross-check usa ambas fuentes para: (1) suprimir CMT-003 si el codigo "
        "ya identifico la empresa aunque el texto no lo nombre literalmente; "
        "(2) emitir CMT-005 si hay codigo pero el prefijo no esta en el catalogo "
        "(posible cliente nuevo); (3) emitir CMT-006 si la IA y el codigo "
        "discrepan en que empresa es; (4, nuevo) emitir CMT-007 si el comentario "
        "menciona codigos de empresas distintas entre si."
    )
)

# -------------------------------------------------------------------
# 3. Commit 6d2586d
# -------------------------------------------------------------------
story.append(p("3. Commit 6d2586d - Mejora en complemento de lectura", h1))
story.append(p("Tres arreglos de precision sobre el cross-check existente.", h3))

story.append(p("3.1 Regex de WBS acepta PT1", h2))
story.append(
    p(
        "El regex anterior solo capturaba codigos <font face='Courier'>ES1-</font>, lo que "
        "hacia invisible a todo proyecto portugues aunque el seed de "
        "<font face='Courier'>PrefijosEmpresa</font> ya incluia NB, CB, HPP, EDP y SPMS. "
        "La regla CMT-002 si aceptaba ambos formatos, por lo que habia una "
        "inconsistencia entre reglas."
    )
)
story.append(
    p(
        "<b>Antes:</b><br/>"
        "<font face='Courier'>@\"ES1-\\d([A-Z]{2,4})\\d\"</font><br/><br/>"
        "<b>Despues:</b><br/>"
        "<font face='Courier'>@\"(?:ES1|PT1)-\\d([A-Z]{2,4})\\d\"</font>",
        codigo,
    )
)

story.append(p("3.2 Normalizacion de nombres de empresa", h2))
story.append(
    p(
        "La comparacion antigua usaba <font face='Courier'>OrdinalIgnoreCase</font> solo. "
        "Eso fallaba con variantes reales que devuelve la IA: <i>Telefonica</i> vs "
        "<i>Telefonica S.A.</i>, <i>BBVA</i> vs <i>BBVA S.A.</i>, <i>Mapfre Seguros</i>. "
        "Cada variante disparaba un CMT-006 falso."
    )
)
story.append(
    p(
        "Se añadio la funcion <font face='Courier'>NormalizarNombreEmpresa</font> que "
        "elimina acentos (descomposicion Unicode NFD + filtrado de "
        "<font face='Courier'>NonSpacingMark</font>), pasa a minuscula invariante, "
        "elimina sufijos societarios <font face='Courier'>S.A., S.A.U., S.L., S.L.U., "
        "Lda., Inc., Ltd., GmbH</font> y colapsa la puntuacion. Tras normalizar, "
        "<i>Telefonica S.A.</i> y <i>Telefonica</i> se comparan como "
        "<font face='Courier'>telefonica</font>."
    )
)

story.append(p("3.3 Sentinels centralizados", h2))
story.append(
    p(
        "Se sustituyo la comparacion literal contra la cadena "
        "<font face='Courier'>\"Sin detectar\"</font> por un <font face='Courier'>HashSet</font> "
        "estatico <font face='Courier'>EmpresaSinDetectarValores</font> que acepta "
        "<i>Sin detectar, No detectado, Desconocido, Unknown, N/A, NA</i>. Se añade "
        "tambien un helper <font face='Courier'>EsEmpresaDetectada</font> que aplica "
        "<font face='Courier'>Trim</font> antes de comparar. Esto protege frente a "
        "pequeños cambios del contrato con la API Python."
    )
)

story.append(p("3.4 Archivos tocados", h2))
story.append(
    p("&bull;&nbsp;&nbsp;<font face='Courier'>Services/Validador_solicitud.cs</font>", viñeta)
)

story.append(PageBreak())

# -------------------------------------------------------------------
# 4. Commit 9f7ac0b
# -------------------------------------------------------------------
story.append(p("4. Commit 9f7ac0b - Logger y cache invalidation", h1))

story.append(p("4.1 Logger en Validador_solicitud", h2))
story.append(
    p(
        "Antes habia cinco bloques <font face='Courier'>catch { }</font> silenciosos "
        "que ocultaban: evaluacion de reglas genericas, evaluacion de reglas de "
        "categoria, caida de la API Python de comentarios (lote), caida de la "
        "API de empresas (IA) y caida de la API de comentarios (individual). "
        "Si la API Python se caia en produccion, el validador daba una respuesta "
        "incompleta en silencio."
    )
)
story.append(
    p(
        "Se inyecto <font face='Courier'>ILogger&lt;Validador_solicitud&gt;</font> y se "
        "transformaron los catches a <font face='Courier'>catch (Exception ex)</font> + "
        "<font face='Courier'>LogWarning</font> con contexto estructurado "
        "(codigo de regla, tipo de validacion, id de solicitud, tamaño del lote). "
        "El comportamiento funcional no cambia (los fallbacks siguen ejecutandose); "
        "solo se añade observabilidad."
    )
)

story.append(p("4.2 Propagacion de Activa a ReglasComentarioTemp", h2))
story.append(
    p(
        "El motor C# lee las reglas de comentario desde la tabla "
        "<font face='Courier'>ReglasComentarioTemp</font> (duplicado que incluye "
        "CMT-005/006/007) y las cachea 10 minutos. Cuando un administrador "
        "desactivaba una regla desde la UI de Reglas, el UPDATE solo afectaba "
        "a <font face='Courier'>ReglasComentario</font>, por lo que la Temp seguia "
        "con el valor antiguo hasta ejecutar de nuevo el script SQL."
    )
)
story.append(
    p(
        "Se reescribio <font face='Courier'>ReglaComentarioDAO.ActualizarActivaAsync</font> "
        "para que, en una sola conexion abierta, actualice la fila en la tabla "
        "original (capturando <font face='Courier'>OUTPUT inserted.Codigo</font>) y "
        "propague el mismo <font face='Courier'>Activa</font> a la Temp comparando "
        "por <font face='Courier'>Codigo</font> (unico en ambas tablas, los IDs "
        "IDENTITY pueden diferir). Al final invalida la cache "
        "<font face='Courier'>ReglasComentarioTempActivas</font> para que el validador "
        "re-lea la BD en la proxima llamada."
    )
)

story.append(p("4.3 Archivos tocados", h2))
story.append(p("&bull;&nbsp;&nbsp;<font face='Courier'>Services/Validador_solicitud.cs</font>", viñeta))
story.append(p("&bull;&nbsp;&nbsp;<font face='Courier'>Models/DAO/ReglaComentarioDAO.cs</font>", viñeta))

story.append(PageBreak())

# -------------------------------------------------------------------
# 5. Commit 5c3026b
# -------------------------------------------------------------------
story.append(p("5. Commit 5c3026b - Multiples codigos por comentario + CMT-007", h1))

story.append(p("5.1 Motivacion", h2))
story.append(
    p(
        "Un comentario puede mencionar varios codigos WBS (<i>\"he pasado de "
        "ES1-8BB31 a ES1-7CX12 por un incidente\"</i>). La version anterior usaba "
        "<font face='Courier'>Match</font> y solo miraba el primero, perdiendo "
        "informacion importante: si los codigos pertenecen a empresas distintas "
        "es muy probable que el comentario este mal asignado."
    )
)

story.append(p("5.2 API nueva: ResolverEmpresasPorCodigoAsync (plural)", h2))
story.append(
    p(
        "Se introduce una nueva funcion publica que devuelve "
        "<font face='Courier'>List&lt;(string Prefijo, string? Empresa)&gt;</font> con "
        "todos los matches del comentario, preservando orden y sin deduplicar. "
        "La funcion singular <font face='Courier'>ResolverEmpresaPorCodigoAsync</font> "
        "se conserva como wrapper de retrocompatibilidad (devuelve el primer match)."
    )
)

story.append(p("5.3 Nueva regla CMT-007", h2))
story.append(
    p(
        "Tipo de validacion <font face='Courier'>COMMENT_CODIGOS_MULTIEMPRESA</font>, "
        "severidad <i>WARNING</i>, orden 7. Descripcion: <i>El comentario menciona "
        "codigos de empresas distintas</i>. Se dispara solo cuando, tras normalizar, "
        "el comentario resuelve a dos o mas empresas distintas. Incluye en la "
        "descripcion extendida la lista de empresas detectadas."
    )
)

story.append(p("5.4 Refactor del cross-check", h2))
story.append(
    p(
        "<font face='Courier'>AplicarCrossCheckEmpresaAsync</font> se reorganizo en "
        "cuatro bloques claros:"
    )
)
bloques = [
    "<b>Supresion CMT-003</b>: si <i>al menos uno</i> de los codigos resuelve empresa, se elimina el CMT-003.",
    "<b>CMT-005</b>: se emite un warning por cada prefijo distinto no registrado (un mismo prefijo repetido se avisa una sola vez).",
    "<b>CMT-007</b>: si hay mas de una empresa unica resuelta por codigo, se emite un warning con el listado.",
    "<b>CMT-006</b>: se emite solo cuando hay exactamente una empresa resuelta por codigo (evita solaparse con CMT-007) y la IA devuelve una empresa distinta tras normalizar.",
]
for b in bloques:
    story.append(p(f"&bull;&nbsp;&nbsp;{b}", viñeta))

story.append(p("5.5 Archivos tocados", h2))
story.append(p("&bull;&nbsp;&nbsp;<font face='Courier'>Services/Validador_solicitud.cs</font>", viñeta))
story.append(p("&bull;&nbsp;&nbsp;<font face='Courier'>SQL/CreatePrefijosEmpresa.sql</font> (se añade CMT-007 al MERGE de ReglasComentarioTemp)", viñeta))

story.append(PageBreak())

# -------------------------------------------------------------------
# 6. Commit 414fb2b
# -------------------------------------------------------------------
story.append(p("6. Commit 414fb2b - Desambiguar prefijos por pais ES/PT", h1))

story.append(p("6.1 Motivacion", h2))
story.append(
    p(
        "El seed actual excluye explicitamente 19 prefijos que aparecen con "
        "empresas distintas (ST, BS, AF, UR, CM, MCM, RD, AB, CAF, KON, NW, "
        "APP, APPS, OMC, PS, GP, G, ITO, IWO). Muchos de ellos son ambiguos "
        "solo entre paises (ej. mismo prefijo en ES vs PT). Añadiendo "
        "<font face='Courier'>Pais</font> a la clave natural, esos casos dejan de "
        "ser ambiguos y pueden entrar al catalogo."
    )
)

story.append(p("6.2 Cambios en BD", h2))
story.append(
    p(
        "El script <font face='Courier'>SQL/CreatePrefijosEmpresa.sql</font> es "
        "idempotente y se puede re-ejecutar con datos existentes:"
    )
)
for item in [
    "<b>CREATE TABLE</b>: la tabla nueva incluye <font face='Courier'>Pais NVARCHAR(5) NOT NULL DEFAULT 'ES'</font> y la restriccion <font face='Courier'>UQ_PrefijosEmpresa_PrefijoPais UNIQUE (Prefijo, Pais)</font>.",
    "<b>ALTER TABLE ADD</b>: si la tabla ya existia sin la columna Pais, se añade con DEFAULT 'ES' (los datos previos quedan marcados como España).",
    "<b>Migracion de restricciones</b>: si la UQ antigua <font face='Courier'>UQ_PrefijosEmpresa_Prefijo</font> existe, se elimina. Si la nueva no existe, se crea.",
    "<b>Seed</b>: las filas VALUES incluyen ahora <font face='Courier'>(Prefijo, Pais, Empresa)</font> con 'PT' en los cinco portugueses (NB, CB, HPP, EDP, SPMS) y 'ES' en el resto. El MERGE compara por el par para permitir coexistencia.",
]:
    story.append(p(f"&bull;&nbsp;&nbsp;{item}", viñeta))

story.append(p("6.3 Cambios en codigo", h2))
story.append(
    p(
        "<b>Regex</b>: <font face='Courier'>@\"(ES|PT)1-\\d([A-Z]{2,4})\\d\"</font>. "
        "Ahora tiene dos grupos capturados - pais y prefijo de letras."
    )
)
story.append(
    p(
        "<b>DAO</b>: <font face='Courier'>PrefijoEmpresaDAO.ObtenerMapaAsync</font> devuelve "
        "<font face='Courier'>Dictionary&lt;(string Prefijo, string Pais), string&gt;</font>. "
        "Se añaden <font face='Courier'>ObtenerTodosAsync</font>, <font face='Courier'>UpsertAsync</font> "
        "y <font face='Courier'>ActualizarActivoAsync</font> como base para la UI del siguiente commit."
    )
)
story.append(
    p(
        "<b>Modelo nuevo</b>: <font face='Courier'>Models/PrefijoEmpresa.cs</font> con "
        "<font face='Courier'>IdPrefijo, Prefijo, Pais, Empresa, Activo, FechaAlta</font>."
    )
)
story.append(
    p(
        "<b>Validador</b>: <font face='Courier'>ResolverEmpresasPorCodigoAsync</font> devuelve "
        "<font face='Courier'>(string Prefijo, string Pais, string? Empresa)</font>. Los CMT-005 "
        "se emiten por par <font face='Courier'>(Prefijo, Pais)</font> distinto y el mensaje de "
        "error incluye el pais detectado para facilitar el triage."
    )
)

story.append(p("6.4 Archivos tocados", h2))
story.append(p("&bull;&nbsp;&nbsp;<font face='Courier'>SQL/CreatePrefijosEmpresa.sql</font>", viñeta))
story.append(p("&bull;&nbsp;&nbsp;<font face='Courier'>Models/DAO/PrefijoEmpresaDAO.cs</font>", viñeta))
story.append(p("&bull;&nbsp;&nbsp;<font face='Courier'>Models/PrefijoEmpresa.cs</font> (nuevo)", viñeta))
story.append(p("&bull;&nbsp;&nbsp;<font face='Courier'>Services/Validador_solicitud.cs</font>", viñeta))

story.append(PageBreak())

# -------------------------------------------------------------------
# 7. Commit cdb207d
# -------------------------------------------------------------------
story.append(p("7. Commit cdb207d - UI para registrar prefijos desde Reglas", h1))

story.append(p("7.1 Motivacion", h2))
story.append(
    p(
        "Sin esta pieza, CMT-005 era un warning sin accion: cuando se disparaba, "
        "el administrador no podia cerrar el bucle y tenia que editar el SQL a "
        "mano. Con la nueva pestana, un CMT-005 se convierte en una tarea "
        "accionable: ir a Reglas, registrar el prefijo, y el proximo lote ya "
        "no genera el warning."
    )
)

story.append(p("7.2 Backend", h2))
story.append(
    p(
        "Se extendio <font face='Courier'>ReglasController</font> (ya estaba protegido "
        "por el filtro <font face='Courier'>[Autenticado]</font>) con dos endpoints "
        "POST protegidos con antifalsificacion:"
    )
)
for item in [
    "<font face='Courier'>AgregarPrefijo(prefijo, pais, empresa)</font>: valida formato (2-4 letras A-Z), pais en lista blanca (ES/PT) y empresa no vacia (max 100). Llama al <font face='Courier'>UpsertAsync</font> del DAO, que hace MERGE por (Prefijo, Pais) e invalida la cache.",
    "<font face='Courier'>TogglePrefijo(id, activo)</font>: activa o desactiva un prefijo existente. No se borra para preservar el historico de warnings ya emitidos.",
]:
    story.append(p(f"&bull;&nbsp;&nbsp;{item}", viñeta))
story.append(
    p(
        "Ambos endpoints usan el helper <font face='Courier'>Resultado(...)</font> "
        "preexistente, que detecta si la llamada es AJAX y devuelve JSON "
        "<font face='Courier'>{ ok, mensaje, tipo }</font> o hace redirect con "
        "<font face='Courier'>TempData</font> como fallback clasico."
    )
)

story.append(p("7.3 Frontend", h2))
story.append(
    p(
        "Se añadio una cuarta pestana <b>Prefijos de empresa</b> a "
        "<font face='Courier'>Views/Reglas/Index.cshtml</font> siguiendo el patron de "
        "las tres existentes. Contiene:"
    )
)
for item in [
    "Formulario de alta arriba, con input del prefijo (pattern HTML5), selector de pais (ES/PT) e input de empresa.",
    "Tabla con columnas Estado (switch), Prefijo, Pais (badge), Empresa y Fecha de alta.",
    "Texto de ayuda explicando que la combinacion (Prefijo, Pais) es unica y que re-insertar reactiva.",
]:
    story.append(p(f"&bull;&nbsp;&nbsp;{item}", viñeta))

story.append(
    p(
        "El JavaScript reutiliza <font face='Courier'>enviarFormAjax</font> y "
        "<font face='Courier'>mostrarToast</font>. Tras alta exitosa, la pagina se "
        "recarga con un <font face='Courier'>setTimeout</font> de 400ms para que el "
        "toast sea visible y la nueva fila aparezca en tabla sin tener que "
        "construirla en JS. El toggle usa la misma mecanica que los toggles "
        "de reglas existentes."
    )
)

story.append(p("7.4 ViewModel", h2))
story.append(
    p(
        "<font face='Courier'>ReglasAdminViewModel</font> ahora expone "
        "<font face='Courier'>List&lt;PrefijoEmpresa&gt; Prefijos</font> y la constante "
        "<font face='Courier'>PaisesDisponibles = { \"ES\", \"PT\" }</font> que usan "
        "tanto la vista como el controller para la lista blanca de validacion."
    )
)

story.append(p("7.5 Archivos tocados", h2))
story.append(p("&bull;&nbsp;&nbsp;<font face='Courier'>Controllers/ReglasController.cs</font>", viñeta))
story.append(p("&bull;&nbsp;&nbsp;<font face='Courier'>Models/ReglasAdminViewModel.cs</font>", viñeta))
story.append(p("&bull;&nbsp;&nbsp;<font face='Courier'>Views/Reglas/Index.cshtml</font>", viñeta))

story.append(PageBreak())

# -------------------------------------------------------------------
# 8. Pasos de despliegue
# -------------------------------------------------------------------
story.append(p("8. Pasos de despliegue", h1))
story.append(
    p(
        "Los cambios de codigo no requieren configuracion adicional, pero si "
        "hay un paso SQL obligatorio antes de reiniciar el servicio:"
    )
)
story.append(p("8.1 Ejecutar SQL en Azure SQL (Project_DXC)", h2))
story.append(
    p(
        "Ejecutar el script completo <font face='Courier'>SQL/CreatePrefijosEmpresa.sql</font>. "
        "Es idempotente y maneja los siguientes escenarios:",
    )
)
for item in [
    "<b>BD limpia</b>: crea la tabla con el esquema nuevo, añade la UQ compuesta y el seed con Pais.",
    "<b>BD con esquema antiguo</b>: detecta que falta la columna Pais, la añade con DEFAULT 'ES', quita la UQ antigua y crea la nueva. El seed hace MERGE y solo inserta/actualiza lo necesario.",
    "<b>BD ya migrada</b>: el script no hace nada destructivo, solo confirma el estado con los SELECT de verificacion al final.",
]:
    story.append(p(f"&bull;&nbsp;&nbsp;{item}", viñeta))
story.append(
    p(
        "El mismo script inserta CMT-007 en <font face='Courier'>ReglasComentarioTemp</font>. "
        "La regla queda activa por defecto. Si se quiere silenciar, se puede "
        "desactivar desde la UI de Reglas como cualquier CMT.",
        nota,
    )
)

story.append(p("8.2 Reinicio de la aplicacion", h2))
story.append(
    p(
        "No hay cambios en <font face='Courier'>appsettings</font> ni en Azure AD. "
        "Un reinicio estandar del App Service aplica los cambios."
    )
)

story.append(p("8.3 Verificacion post-despliegue", h2))
for item in [
    "Entrar en /Reglas y comprobar que aparece la pestana <b>Prefijos de empresa</b> con el listado completo.",
    "Probar alta de un prefijo ficticio (ej. ZZ / ES / Empresa de prueba), comprobar que aparece en la tabla.",
    "Desactivarlo con el switch, comprobar que la fila queda atenuada.",
    "Cargar un Excel con un comentario con codigo PT1-* y verificar que ya no se emite CMT-003 falso (la empresa se resuelve).",
    "Revisar los logs de Application Insights en busqueda de eventos de <font face='Courier'>Validador_solicitud</font> para confirmar que se estan registrando.",
]:
    story.append(p(f"&bull;&nbsp;&nbsp;{item}", viñeta))

story.append(PageBreak())

# -------------------------------------------------------------------
# 9. Cosas NO hechas
# -------------------------------------------------------------------
story.append(p("9. Cosas que NO se hicieron (y por que)", h1))

story.append(p("9.1 Migracion a Dapper", h2))
story.append(
    p(
        "Se analizo la posibilidad de sustituir los 89 usos de "
        "<font face='Courier'>SqlCommand</font> por Dapper para reducir boilerplate "
        "en los 14 DAOs. Se descarto por dos razones:"
    )
)
for item in [
    "El proyecto no tiene tests unitarios ni de integracion. Un refactor de mapeo columna->propiedad sin red de seguridad tiene alta probabilidad de introducir bugs sutiles (ej. columnas que se leen en distinto orden, conversiones de tipo diferentes con DBNull).",
    "El ROI de Dapper es mantenibilidad a largo plazo. Sin tests, el refactor se puede hacer cuando se añadan pruebas. Un plan posible es: añadir un proyecto <font face='Courier'>ProyectoExcel.Tests</font> con XUnit cubriendo <font face='Courier'>Validador_solicitud</font> y los DAO que usan la BD con un esquema de prueba, y despues migrar un DAO cada vez.",
]:
    story.append(p(f"&bull;&nbsp;&nbsp;{item}", viñeta))

story.append(p("9.2 Colapsar ReglasComentarioTemp en ReglasComentario", h2))
story.append(
    p(
        "La tabla temporal existe unicamente como proteccion frente a la API "
        "Python, que hoy podria romperse si encuentra un <font face='Courier'>TipoValidacion</font> "
        "desconocido (CMT-005, CMT-006, CMT-007). Para fusionar ambas tablas "
        "hace falta que el codigo Python ignore los tipos desconocidos en lugar "
        "de fallar. Sin coordinar ese cambio con el equipo Python, fusionar "
        "unilateralmente romperia el validador de comentarios en produccion."
    )
)
story.append(
    p(
        "<b>Plan sugerido:</b> (1) Pedir al equipo Python que añada "
        "<font face='Courier'>if tipo not in CONOCIDOS: continue</font> en su ciclo "
        "de reglas. (2) Desplegar esa version. (3) Cambiar "
        "<font face='Courier'>ReglaComentarioDAO.ObtenerTodasDesdeTempAsync</font> para "
        "leer de la tabla original. (4) Migrar las tres reglas de cross-check de "
        "Temp a la tabla original. (5) Eliminar Temp y toda la logica de "
        "propagacion de <font face='Courier'>Activa</font>.",
        nota,
    )
)

story.append(p("9.3 Otros temas identificados", h2))
story.append(
    p(
        "Se identificaron ademas estos puntos, mencionados en el diagnostico "
        "previo pero fuera del alcance de esta serie de commits:"
    )
)
for item in [
    "<b>Credenciales de Azure SQL en appsettings.json</b> (trackeado en git). Prioridad maxima: rotar contraseña y mover a Azure Key Vault o variables de entorno.",
    "<b>Archivos de uploads trackeados</b> (<font face='Courier'>wwwroot/uploads/GTOR_Feb2026_JBello.xls</font> podria contener datos personales reales).",
    "<b>Sin proyecto de tests</b>: añadir <font face='Courier'>ProyectoExcel.Tests</font> con XUnit cubriendo el validador.",
    "<b>URL de la API Python hardcoded</b> en <font face='Courier'>Program.cs:139</font>. Moverla a <font face='Courier'>appsettings.json</font>.",
    "<b>Panel IA vs codigo</b> en Estadisticas: contar aciertos, discrepancias y validaciones humanas para justificar la inversion en ambos motores.",
]:
    story.append(p(f"&bull;&nbsp;&nbsp;{item}", viñeta))

story.append(PageBreak())

# -------------------------------------------------------------------
# 10. Impacto y metricas
# -------------------------------------------------------------------
story.append(p("10. Impacto esperado y metricas recomendadas", h1))

story.append(p("10.1 Reduccion de falsos positivos", h2))
story.append(
    p(
        "Los tres arreglos de precision (PT1, normalizacion, sentinels) atacan "
        "falsos positivos de CMT-006. Estimacion prudente: entre el 20% y el 40% "
        "de los CMT-006 emitidos en produccion podrian ser falsos (variantes de "
        "nombre de empresa y sentinels de la API Python comparados como valor real). "
        "Tras estos commits, la expectativa es que la mayoria desaparezca."
    )
)

story.append(p("10.2 Cobertura de Portugal", h2))
story.append(
    p(
        "Los proyectos PT1-* pasan de ser invisibles para el cross-check a "
        "resolverse deterministicamente. Esto afecta a NB (Novo Banco), CB "
        "(Credibom), HPP (Lusiadas), EDP y SPMS Portugal. Para estos clientes, "
        "CMT-003 ya no se disparara falsamente cuando el comentario contenga el "
        "codigo aunque la empresa no este nombrada literalmente."
    )
)

story.append(p("10.3 Accionabilidad de CMT-005", h2))
story.append(
    p(
        "Antes, un CMT-005 requeria editar SQL a mano. Ahora un administrador "
        "con permisos de Reglas puede registrar el prefijo en segundos. "
        "La hipotesis es que el tiempo medio de resolucion de un CMT-005 baja "
        "de <i>dias</i> (hay que pedir al tecnico que edite el SQL) a "
        "<i>minutos</i> (un click en la UI)."
    )
)

story.append(p("10.4 Metricas sugeridas para monitorizar el impacto", h2))
for item in [
    "Numero de CMT-006 emitidos por dia, antes y despues del despliegue.",
    "Numero de CMT-005 resueltos por dia mediante la UI de Reglas (telemetria en el nuevo endpoint AgregarPrefijo).",
    "Numero de CMT-007 emitidos por semana (regla nueva, se espera un volumen bajo pero aporta valor).",
    "Logs de warning en Application Insights filtrados por <font face='Courier'>Validador_solicitud</font>: contar las caidas de API Python para saber si el SLA del servicio externo justifica invertir en caching o circuit breaker.",
    "Comparar en Estadisticas la tasa de aciertos del cross-check vs la tasa de aciertos de la IA aislada, una vez haya datos historicos suficientes.",
]:
    story.append(p(f"&bull;&nbsp;&nbsp;{item}", viñeta))

story.append(Spacer(1, 1 * cm))
story.append(
    p(
        "<i>Fin del documento - Cambios Cross-Check Abril 2026</i>",
        ParagraphStyle("Pie", parent=normal, alignment=1, textColor=colors.HexColor("#777777")),
    )
)

# -------------------------------------------------------------------
# Build
# -------------------------------------------------------------------
doc.build(story)
print(f"PDF generado: {SALIDA}")
