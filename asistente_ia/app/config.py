"""Configuracion centralizada.

Lee variables de entorno con sensatos defaults. Pensado para que el unico
fichero que toca el equipo de ops sea el .env del contenedor.
"""
from __future__ import annotations
import os
from pathlib import Path

# Raiz del proyecto (dos niveles arriba de app/config.py)
ROOT_DIR = Path(__file__).resolve().parent.parent
DATA_DIR = Path(os.getenv("DATA_DIR", ROOT_DIR / "data"))
MODELS_DIR = Path(os.getenv("MODELS_DIR", ROOT_DIR / "models"))

# Umbrales de confianza por capa. Por debajo de este score, la capa
# "pasa" la pelota a la siguiente.
UMBRAL_FUZZY = float(os.getenv("UMBRAL_FUZZY", "0.80"))
UMBRAL_SEMANTICA = float(os.getenv("UMBRAL_SEMANTICA", "0.70"))
UMBRAL_CLASIFICADOR = float(os.getenv("UMBRAL_CLASIFICADOR", "0.65"))

# Modelo de embeddings multilingue, ~470MB, descarga unica al primer arranque.
MODELO_EMBEDDINGS = os.getenv(
    "MODELO_EMBEDDINGS",
    "paraphrase-multilingual-MiniLM-L12-v2",
)

# Para el endpoint /sugerencia: numero maximo de alternativas a devolver.
MAX_ALTERNATIVAS = int(os.getenv("MAX_ALTERNATIVAS", "3"))

# (Legado, no se usa) Mapeo regla -> catalogo.
REGLA_A_CATALOGO = {}

# Mapeo campo (lo que envia el backend C# en req.campo) -> catalogo a buscar.
# El backend C# ya hace el mapping err.Tabla -> nombre humano del campo, asi
# que aqui solo recibimos Manager / Empresa / Subtipo / CodigoPago.
CAMPO_A_CATALOGO = {
    "Manager": "managers",
    "Empresa": "empresasvalidas",
    "Subtipo": "subtiposvalidos",
    "CodigoPago": "codigosdepago",
    # "Empleado": sin catalogo por ahora (PII)
}

# Estructura de cada catalogo: columna que contiene el valor "humano" a buscar.
COLUMNA_BUSQUEDA = {
    "managers": "NombreManager",
    "empresasvalidas": "NombreEmpresa",
    "subtiposvalidos": "NombreSubtipo",
    "codigosdepago": "Descripcion",
}

MODELS_DIR.mkdir(parents=True, exist_ok=True)
