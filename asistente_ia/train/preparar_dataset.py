"""Consolida los ficheros GTOR-* historicos en un unico CSV que entiende
entrenar_clasificador.py.

Como funciona:
  1. Recorre data/historico/*.xlsx (y .xls si xlrd esta instalado).
  2. Lee la primera hoja de cada uno (las demas son resumenes a cuenta).
  3. Mapea columnas Kronos al formato del trainer.
  4. Dedupe por (Empleado, Manager, Subtipo, CodigoPago).
  5. Guarda data/solicitudes_corregidas.csv con columnas _correcto.

Uso:
    python train/preparar_dataset.py
"""
from __future__ import annotations
import logging
from pathlib import Path
import sys

import pandas as pd

logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s %(message)s")
log = logging.getLogger(__name__)

ROOT = Path(__file__).resolve().parent.parent
DATA = ROOT / "data"
HIST = DATA / "historico"
SALIDA = DATA / "solicitudes_corregidas.csv"

# Detectar soporte para .xls (necesita xlrd>=2.0).
try:
    import xlrd  # noqa: F401
    SOPORTE_XLS = True
except ImportError:
    SOPORTE_XLS = False

# Mapeo columna Kronos -> nombre interno que entiende el trainer.
# Aceptamos ambas variantes de "Codigo" (con y sin tilde) porque Kronos
# las suele exportar con tilde pero a veces las usuarios renombran.
MAPEO = {
    "Id. del empleado": "Empleado",
    "Nombre empleado": "NombreEmpleado",
    "Current Manager Name": "Manager",
    "Request Subtype": "Subtipo",
    "Código de pago": "CodigoPago",  # con tilde (real de Kronos)
    "Codigo de pago": "CodigoPago",        # sin tilde (fallback)
    "Current Employee Payrule": "Payrule",
    "Current Request Status": "Estado",
}

REQUERIDAS = ["Empleado", "Manager", "Subtipo", "CodigoPago"]


def cargar_un_gtor(ruta: Path) -> "pd.DataFrame | None":
    try:
        df = pd.read_excel(ruta, sheet_name=0)
    except Exception as e:
        log.warning("%s: no se pudo leer (%s)", ruta.name, e)
        return None

    presentes = {col_xl: col_int for col_xl, col_int in MAPEO.items()
                 if col_xl in df.columns}
    if not all(req in presentes.values() for req in REQUERIDAS):
        log.warning("%s: faltan columnas requeridas, salto", ruta.name)
        return None

    subset = df[list(presentes.keys())].rename(columns=presentes).copy()
    for c in subset.columns:
        subset[c] = subset[c].astype(str).str.strip()

    antes = len(subset)
    for c in REQUERIDAS:
        subset = subset[subset[c].notna() & (subset[c] != "") & (subset[c] != "nan")]
    log.info("%s: %d -> %d filas validas", ruta.name, antes, len(subset))
    subset["fuente"] = ruta.name
    return subset


def main() -> int:
    if not HIST.exists():
        log.error("No existe %s. Crea la carpeta y pon ahi los GTOR.", HIST)
        return 1

    extensiones = (".xlsx",) if not SOPORTE_XLS else (".xlsx", ".xls")
    ficheros = sorted([p for p in HIST.iterdir() if p.suffix.lower() in extensiones])

    # Si tenemos foo.xls y foo.xlsx, ignorar el .xls.
    xlsx_basenames = {p.stem for p in ficheros if p.suffix.lower() == ".xlsx"}
    ficheros = [p for p in ficheros
                if not (p.suffix.lower() == ".xls" and p.stem in xlsx_basenames)]

    if not ficheros:
        log.error("No hay ficheros xlsx en %s. Convierte .xls a .xlsx primero.", HIST)
        return 1

    if not SOPORTE_XLS:
        log.info("(xlrd no instalado; solo proceso .xlsx)")
    log.info("Procesando %d ficheros de %s", len(ficheros), HIST)

    parts: list[pd.DataFrame] = []
    for f in ficheros:
        parte = cargar_un_gtor(f)
        if parte is not None and not parte.empty:
            parts.append(parte)

    if not parts:
        log.error("Ningun fichero produjo filas validas.")
        return 1

    todo = pd.concat(parts, ignore_index=True)
    log.info("Total filas brutas: %d", len(todo))

    todo = todo.drop_duplicates(subset=REQUERIDAS, keep="first")
    log.info("Tras dedup: %d", len(todo))

    todo["Manager_correcto"] = todo["Manager"]
    todo["Subtipo_correcto"] = todo["Subtipo"]
    todo["CodigoPago_correcto"] = todo["CodigoPago"]

    columnas_finales = [
        "Empleado", "NombreEmpleado", "Manager", "Subtipo", "CodigoPago",
        "Manager_correcto", "Subtipo_correcto", "CodigoPago_correcto",
        "Payrule", "Estado", "fuente",
    ]
    columnas_finales = [c for c in columnas_finales if c in todo.columns]
    todo = todo[columnas_finales]

    SALIDA.parent.mkdir(parents=True, exist_ok=True)
    todo.to_csv(SALIDA, index=False, encoding="utf-8")
    log.info("Guardado %s con %d filas", SALIDA, len(todo))

    log.info("--- Estadisticas ---")
    log.info("  Managers unicos:    %d", todo["Manager"].nunique())
    log.info("  Empleados unicos:   %d", todo["Empleado"].nunique())
    log.info("  Subtipos unicos:    %d", todo["Subtipo"].nunique())
    log.info("  CodigosPago unicos: %d", todo["CodigoPago"].nunique())
    return 0


if __name__ == "__main__":
    sys.exit(main())
