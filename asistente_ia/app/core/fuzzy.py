"""Capa 1 — Fuzzy matching sobre catalogos.

Cubre el 60-70% de los errores del validador: cuando el usuario ha escrito
algo muy parecido a una entrada del catalogo (typos, espacios, mayusculas,
falta una letra).

Sin ML. Sin internet. C++ nativo via rapidfuzz: miles de comparaciones por
segundo en una sola CPU.
"""
from __future__ import annotations
from typing import List, Optional, Tuple

from rapidfuzz import fuzz, process

from app.config import UMBRAL_FUZZY, MAX_ALTERNATIVAS
from app.data.loader import valores_busqueda
from app.schemas import Alternativa, Sugerencia


def buscar(catalogo: str, valor: str, campo: str) -> Tuple[Optional[Sugerencia], List[Alternativa]]:
    """Busca el valor en el catalogo dado.

    Devuelve (sugerencia_principal, lista_de_alternativas).
    Si nada supera el umbral, devuelve (None, []).
    """
    candidatos = valores_busqueda(catalogo)
    if not candidatos:
        return None, []

    # WRatio combina varios scorers — robusto frente a typos, swap de palabras y
    # diferencias de longitud. Es lo mas seguro como default.
    resultados = process.extract(
        valor,
        candidatos,
        scorer=fuzz.WRatio,
        limit=MAX_ALTERNATIVAS + 1,
    )

    if not resultados:
        return None, []

    mejor_valor, mejor_score, _ = resultados[0]
    confianza = mejor_score / 100.0

    if confianza < UMBRAL_FUZZY:
        # No estamos seguros — dejamos pasar a la siguiente capa.
        return None, []

    sugerencia = Sugerencia(
        campo=campo,
        valorPropuesto=mejor_valor,
        confianza=round(confianza, 3),
        metodo="fuzzy",
    )

    alternativas = [
        Alternativa(valor=v, confianza=round(s / 100.0, 3))
        for (v, s, _) in resultados[1:]
        if s / 100.0 >= 0.5
    ]

    return sugerencia, alternativas
