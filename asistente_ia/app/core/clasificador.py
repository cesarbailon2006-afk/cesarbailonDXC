"""Capa 3 — Clasificador supervisado.

Aprende del HISTORICO de correcciones (solicitudesauditoria) que valor suele
quedar como definitivo dado un contexto. Es la unica capa que necesita datos
reales para entrenar.

Mientras no haya datos, esta capa devuelve None y el sistema usa solo las
capas 1 y 2. Cuando se llene la tabla de auditoria con correcciones, se
ejecuta train/entrenar_clasificador.py y aqui se carga el .pkl resultante.
"""
from __future__ import annotations
import logging
from pathlib import Path
from typing import List, Optional, Tuple

import joblib

from app.config import MODELS_DIR, UMBRAL_CLASIFICADOR
from app.schemas import Alternativa, Sugerencia

logger = logging.getLogger(__name__)

# Un .pkl por campo objetivo. {"Manager": (encoder, modelo), ...}
_modelos: dict[str, tuple] = {}


def _ruta(campo: str) -> Path:
    return MODELS_DIR / f"clf_{campo.lower()}.pkl"


def cargar_si_existe(campo: str) -> bool:
    if campo in _modelos:
        return True
    ruta = _ruta(campo)
    if not ruta.exists():
        return False
    try:
        _modelos[campo] = joblib.load(ruta)
        logger.info("Clasificador cargado para %s desde %s", campo, ruta)
        return True
    except Exception as e:
        logger.warning("No se pudo cargar el clasificador %s: %s", campo, e)
        return False


def predecir(campo: str, contexto: dict) -> Tuple[Optional[Sugerencia], List[Alternativa]]:
    """Predice el valor probable de un campo dado el contexto de la fila.

    contexto: diccionario con el resto de campos de la solicitud
              (Manager, Empresa, Subtipo, ...). Se vectoriza con el OneHotEncoder
              que se guardo durante el entrenamiento.
    """
    if campo not in _modelos and not cargar_si_existe(campo):
        return None, []

    try:
        import pandas as pd  # local import: solo si se usa la capa
        encoder, modelo = _modelos[campo]
        X = pd.DataFrame([contexto])
        X_enc = encoder.transform(X)
        probabilidades = modelo.predict_proba(X_enc)[0]
        clases = modelo.classes_

        # Top N
        orden = probabilidades.argsort()[::-1]
        top = [(clases[i], float(probabilidades[i])) for i in orden[:4]]

        mejor_valor, mejor_score = top[0]
        if mejor_score < UMBRAL_CLASIFICADOR:
            return None, []

        sugerencia = Sugerencia(
            campo=campo,
            valorPropuesto=str(mejor_valor),
            confianza=round(mejor_score, 3),
            metodo="clasificador",
        )
        alternativas = [
            Alternativa(valor=str(v), confianza=round(c, 3))
            for v, c in top[1:]
            if c >= 0.20
        ]
        return sugerencia, alternativas
    except Exception as e:
        logger.warning("Error en el clasificador de %s: %s", campo, e)
        return None, []


def hay_modelos() -> bool:
    return any(_ruta(c).exists() for c in ("Manager", "Empresa", "Subtipo", "CodigoPago"))
