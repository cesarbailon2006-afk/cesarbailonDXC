"""Modelos Pydantic — el contrato del API.

Lo que entra y sale del endpoint /sugerencia.
El backend C# usara exactamente este formato.
"""
from __future__ import annotations
from typing import Dict, List, Optional
from pydantic import BaseModel, Field


class SugerenciaRequest(BaseModel):
    """Lo que envia el backend C# por cada error detectado por Validador_solicitud."""
    solicitudId: int = Field(..., description="Id de la solicitud con error")
    campo: str = Field(..., description="Nombre del campo erroneo (Manager, Empresa, Subtipo, ...)")
    valorActual: str = Field(..., description="El valor que introdujo el usuario y que dio error")
    reglaViolada: str = Field(..., description="Codigo de la regla, ej. REG_MANAGER_NO_VALIDO")
    contextoFila: Dict[str, str] = Field(
        default_factory=dict,
        description="Resto de la fila para que el clasificador pueda aprovecharlo",
    )


class Alternativa(BaseModel):
    valor: str
    confianza: float = Field(..., ge=0.0, le=1.0)


class Sugerencia(BaseModel):
    campo: str
    valorPropuesto: str
    confianza: float = Field(..., ge=0.0, le=1.0)
    metodo: str = Field(..., description="fuzzy | embedding | clasificador")


class SugerenciaResponse(BaseModel):
    """Lo que devolvemos para mostrar como tarjeta accionable al manager."""
    diagnostico: str
    explicacion: str
    sugerencia: Optional[Sugerencia] = None
    alternativas: List[Alternativa] = []
    fuentes: List[str] = []
    procesadoMs: Optional[int] = None


class HealthResponse(BaseModel):
    status: str
    version: str
    catalogosCargados: List[str]
    embeddingsListos: bool
    clasificadorListo: bool
