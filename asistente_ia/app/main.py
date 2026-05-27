"""Punto de entrada del microservicio Asistente IA.

Arranque:
    uvicorn app.main:app --host 0.0.0.0 --port 8000
"""
from __future__ import annotations
import logging
import time

from fastapi import FastAPI, HTTPException
from fastapi.middleware.cors import CORSMiddleware

from app import __version__
from app.config import REGLA_A_CATALOGO
from app.core import clasificador, semantica
from app.core.orquestador import procesar
from app.data import loader
from app.schemas import HealthResponse, SugerenciaRequest, SugerenciaResponse

logging.basicConfig(
    level=logging.INFO,
    format="%(asctime)s %(levelname)s %(name)s :: %(message)s",
)
log = logging.getLogger("asistente_ia")

app = FastAPI(
    title="Asistente IA — Validador de Solicitudes",
    description="Sugerencias y autocorreccion de errores. Sin LLM, sin tokens.",
    version=__version__,
)

# El backend C# vivira normalmente en otro host/puerto.
app.add_middleware(
    CORSMiddleware,
    allow_origins=["*"],
    allow_methods=["GET", "POST"],
    allow_headers=["*"],
)


@app.on_event("startup")
def _calentar():
    log.info("Calentando el servicio...")
    cargados = loader.cargar_todos()
    log.info("Catalogos cargados: %s", cargados)

    # Precalcular embeddings de cada catalogo (puede tardar la primera vez
    # porque baja el modelo). Idempotente.
    for catalogo in cargados:
        try:
            semantica.precalcular(catalogo)
        except Exception as e:
            log.warning("No se pudieron precalcular embeddings de %s: %s", catalogo, e)

    # Cargar clasificadores si existen
    for campo in ("Manager", "Empresa", "Subtipo", "CodigoPago"):
        clasificador.cargar_si_existe(campo)

    log.info("Servicio listo.")


@app.get("/health", response_model=HealthResponse)
def health():
    return HealthResponse(
        status="ok",
        version=__version__,
        catalogosCargados=[c for c in REGLA_A_CATALOGO.values() if loader.hay_catalogo(c)],
        embeddingsListos=semantica.estado(),
        clasificadorListo=clasificador.hay_modelos(),
    )


@app.post("/sugerencia", response_model=SugerenciaResponse)
def sugerencia(req: SugerenciaRequest):
    """Punto principal: recibe un error, devuelve una sugerencia accionable."""
    t0 = time.time()
    try:
        resp = procesar(req)
    except Exception as e:
        log.exception("Error procesando sugerencia")
        raise HTTPException(status_code=500, detail=str(e))
    resp.procesadoMs = int((time.time() - t0) * 1000)
    return resp


@app.post("/reentrenar")
def reentrenar():
    """Hook para recargar modelos tras un reentreno offline.

    Pensado para llamarse desde un job cron. NO ejecuta el entrenamiento aqui
    (eso lo hace train/entrenar_clasificador.py por separado), solo recarga
    los .pkl actualizados.
    """
    recargados = []
    for campo in ("Manager", "Empresa", "Subtipo", "CodigoPago"):
        if clasificador.cargar_si_existe(campo):
            recargados.append(campo)
    return {"recargados": recargados}
