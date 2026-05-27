"""Capa 2 — Busqueda semantica con embeddings locales.

Sentence-transformers convierte cada valor del catalogo en un vector de 384
dimensiones que captura el significado. Al recibir un valor erroneo, calculamos
su vector y buscamos el mas cercano por similitud coseno.

Por que sirve: fuzzy matching falla cuando el usuario escribe algo "parecido en
sentido" pero diferente en letras. Ej: "On call semanal" vs "ON CALL WEEK".

Modelo: paraphrase-multilingual-MiniLM-L12-v2 (~470MB, multilingue, gratis,
sin internet despues de la primera descarga). Se ejecuta en CPU sin problema.
"""
from __future__ import annotations
import hashlib
import logging
from pathlib import Path
from typing import List, Optional, Tuple

import numpy as np

from app.config import (
    MAX_ALTERNATIVAS,
    MODELO_EMBEDDINGS,
    MODELS_DIR,
    UMBRAL_SEMANTICA,
)
from app.data.loader import valores_busqueda
from app.schemas import Alternativa, Sugerencia

logger = logging.getLogger(__name__)

# Carga perezosa — el modelo pesa, queremos evitar cargarlo al importar.
_modelo = None
# Cache de embeddings por catalogo
_embeddings: dict[str, np.ndarray] = {}
_valores: dict[str, List[str]] = {}


def _get_modelo():
    global _modelo
    if _modelo is None:
        # Import perezoso para que la app arranque incluso si el paquete no esta
        # disponible (por ejemplo, en tests sin red).
        from sentence_transformers import SentenceTransformer

        logger.info("Cargando modelo de embeddings %s ...", MODELO_EMBEDDINGS)
        _modelo = SentenceTransformer(MODELO_EMBEDDINGS)
    return _modelo


def _hash_lista(items: List[str]) -> str:
    h = hashlib.sha256()
    for it in items:
        h.update(it.encode("utf-8"))
        h.update(b"\n")
    return h.hexdigest()[:12]


def _ruta_embeddings(catalogo: str, firma: str) -> Path:
    return MODELS_DIR / f"emb_{catalogo}_{firma}.npy"


def precalcular(catalogo: str) -> None:
    """Calcula y guarda en disco los embeddings de un catalogo.

    Idempotente: si ya existen y la firma coincide, no recalcula.
    """
    valores = valores_busqueda(catalogo)
    if not valores:
        return
    firma = _hash_lista(valores)
    ruta = _ruta_embeddings(catalogo, firma)

    if ruta.exists():
        _embeddings[catalogo] = np.load(ruta)
        _valores[catalogo] = valores
        logger.info("Embeddings de %s cargados de cache (%s)", catalogo, firma)
        return

    modelo = _get_modelo()
    emb = modelo.encode(valores, convert_to_numpy=True, normalize_embeddings=True)
    np.save(ruta, emb)
    _embeddings[catalogo] = emb
    _valores[catalogo] = valores
    logger.info("Embeddings de %s precalculados (%d items, firma %s)",
                catalogo, len(valores), firma)


def buscar(catalogo: str, valor: str, campo: str) -> Tuple[Optional[Sugerencia], List[Alternativa]]:
    if catalogo not in _embeddings:
        precalcular(catalogo)

    if catalogo not in _embeddings or _embeddings[catalogo].size == 0:
        return None, []

    modelo = _get_modelo()
    emb_in = modelo.encode([valor], convert_to_numpy=True, normalize_embeddings=True)[0]

    sims = _embeddings[catalogo] @ emb_in  # ya estan normalizados -> coseno
    orden = np.argsort(-sims)[: MAX_ALTERNATIVAS + 1]

    mejor_idx = int(orden[0])
    mejor_score = float(sims[mejor_idx])
    if mejor_score < UMBRAL_SEMANTICA:
        return None, []

    sugerencia = Sugerencia(
        campo=campo,
        valorPropuesto=_valores[catalogo][mejor_idx],
        confianza=round(mejor_score, 3),
        metodo="embedding",
    )

    alternativas: List[Alternativa] = []
    for idx in orden[1:]:
        idx = int(idx)
        s = float(sims[idx])
        if s >= 0.5:
            alternativas.append(
                Alternativa(valor=_valores[catalogo][idx], confianza=round(s, 3))
            )

    return sugerencia, alternativas


def estado() -> bool:
    return bool(_embeddings)
