"""Carga de catalogos.

Lee los CSV de la carpeta data/ una sola vez al arrancar la app y los deja
cacheados en memoria. Si en produccion sustituis el CSV (porque os pasaron
el dato real), basta con reiniciar el contenedor.

En el futuro, este loader podra leer directamente de MySQL — el resto del
sistema no se enterara.
"""
from __future__ import annotations
import logging
from pathlib import Path
from typing import Dict, List

import pandas as pd

from app.config import DATA_DIR, COLUMNA_BUSQUEDA

logger = logging.getLogger(__name__)


class CatalogoNoEncontrado(Exception):
    pass


_cache: Dict[str, pd.DataFrame] = {}


def cargar_catalogo(nombre: str) -> pd.DataFrame:
    """Carga un catalogo del CSV correspondiente."""
    if nombre in _cache:
        return _cache[nombre]

    ruta = DATA_DIR / f"{nombre}.csv"
    if not ruta.exists():
        raise CatalogoNoEncontrado(f"No existe el catalogo {nombre} en {ruta}")

    df = pd.read_csv(ruta)
    # Solo registros activos (si la columna existe)
    for col in ("Activo", "Activa"):
        if col in df.columns:
            df = df[df[col] == 1].reset_index(drop=True)
            break
    _cache[nombre] = df
    logger.info("Cargado catalogo %s con %d registros", nombre, len(df))
    return df


def valores_busqueda(catalogo: str) -> List[str]:
    """Devuelve la lista de strings sobre los que se buscara similitud."""
    df = cargar_catalogo(catalogo)
    columna = COLUMNA_BUSQUEDA[catalogo]
    return df[columna].astype(str).tolist()


def cargar_todos() -> List[str]:
    """Precarga al arrancar. Devuelve la lista de catalogos cargados."""
    cargados = []
    for nombre in COLUMNA_BUSQUEDA.keys():
        try:
            cargar_catalogo(nombre)
            cargados.append(nombre)
        except CatalogoNoEncontrado as e:
            logger.warning(str(e))
    return cargados


def hay_catalogo(nombre: str) -> bool:
    return (DATA_DIR / f"{nombre}.csv").exists()
