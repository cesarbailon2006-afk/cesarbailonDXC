"""Orquestador — decide que capa(s) usar para cada error.

Estrategia: cascada por confianza.
  1. Si la regla mapea a un catalogo conocido -> fuzzy (capa 1).
  2. Si fuzzy no llega al umbral -> embeddings (capa 2).
  3. Si tampoco -> clasificador (capa 3, si esta entrenado).

Construye ademas el texto de diagnostico / explicacion para mostrar en la UI.
"""
from __future__ import annotations
import logging
from typing import List, Optional, Tuple

from app.config import CAMPO_A_CATALOGO, REGLA_A_CATALOGO
from app.core import clasificador, fuzzy, semantica
from app.schemas import Alternativa, Sugerencia, SugerenciaRequest, SugerenciaResponse

logger = logging.getLogger(__name__)


def _texto_diagnostico(req: SugerenciaRequest) -> str:
    return f"El valor '{req.valorActual}' del campo '{req.campo}' no cumple la regla {req.reglaViolada}."


def _texto_explicacion(req: SugerenciaRequest, sug: Optional[Sugerencia]) -> str:
    if sug is None:
        return ("No hemos encontrado una sugerencia con confianza suficiente. "
                "Revisa manualmente.")
    if sug.metodo == "fuzzy":
        return (f"El valor introducido se parece a '{sug.valorPropuesto}' "
                f"con un {int(sug.confianza * 100)}% de similitud. "
                f"Probablemente es un error tipografico.")
    if sug.metodo == "embedding":
        return (f"Por significado, '{sug.valorPropuesto}' es lo mas cercano "
                f"({int(sug.confianza * 100)}% similitud semantica) en el catalogo.")
    if sug.metodo == "clasificador":
        return (f"En casos similares (mismo manager/empresa/subtipo) lo habitual "
                f"es '{sug.valorPropuesto}' (probabilidad {int(sug.confianza * 100)}%).")
    return ""


def procesar(req: SugerenciaRequest) -> SugerenciaResponse:
    fuentes: List[str] = [f"regla:{req.reglaViolada}"]
    # Preferimos el campo (Manager/Empresa/Subtipo/...) que envia el backend.
    # Fallback a REGLA_A_CATALOGO por si en el futuro se usa el codigo de regla.
    catalogo = CAMPO_A_CATALOGO.get(req.campo) or REGLA_A_CATALOGO.get(req.reglaViolada)

    sugerencia: Optional[Sugerencia] = None
    alternativas: List[Alternativa] = []

    # --- Capa 1: fuzzy ---
    if catalogo:
        fuentes.append(f"catalogo:{catalogo}")
        sugerencia, alternativas = fuzzy.buscar(catalogo, req.valorActual, req.campo)

    # --- Capa 2: embeddings ---
    if sugerencia is None and catalogo:
        sugerencia, alternativas = semantica.buscar(catalogo, req.valorActual, req.campo)

    # --- Capa 3: clasificador (solo si tenemos contexto) ---
    if sugerencia is None and req.contextoFila:
        sugerencia, alternativas = clasificador.predecir(req.campo, req.contextoFila)

    return SugerenciaResponse(
        diagnostico=_texto_diagnostico(req),
        explicacion=_texto_explicacion(req, sugerencia),
        sugerencia=sugerencia,
        alternativas=alternativas,
        fuentes=fuentes,
    )
