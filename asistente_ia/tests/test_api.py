"""Tests de humo del microservicio.

Solo cubren el camino feliz para garantizar que el servicio arranca y
responde con el formato correcto. Las pruebas finas se anaden cuando lleguen
los datos reales.
"""
from fastapi.testclient import TestClient

from app.main import app


def test_health():
    with TestClient(app) as client:
        r = client.get("/health")
        assert r.status_code == 200
        data = r.json()
        assert data["status"] == "ok"
        assert "catalogosCargados" in data


def test_sugerencia_fuzzy_manager():
    """Un error tipografico claro en un manager debe resolverse por fuzzy."""
    with TestClient(app) as client:
        payload = {
            "solicitudId": 1,
            "campo": "Manager",
            "valorActual": "Colas Larrayad, Victor",   # falta una 'g'
            "reglaViolada": "REG_MANAGER_NO_VALIDO",
            "contextoFila": {},
        }
        r = client.post("/sugerencia", json=payload)
        assert r.status_code == 200
        data = r.json()
        assert data["sugerencia"] is not None
        assert "Larrayagad" in data["sugerencia"]["valorPropuesto"]
        assert data["sugerencia"]["metodo"] == "fuzzy"


def test_sugerencia_sin_match():
    """Valor sin nada de parecido en el catalogo: sin sugerencia firme."""
    with TestClient(app) as client:
        payload = {
            "solicitudId": 1,
            "campo": "Manager",
            "valorActual": "xxxxxxxxxxxx",
            "reglaViolada": "REG_MANAGER_NO_VALIDO",
            "contextoFila": {},
        }
        r = client.post("/sugerencia", json=payload)
        assert r.status_code == 200
        data = r.json()
        # Puede ser None o tener confianza baja
        if data["sugerencia"]:
            assert data["sugerencia"]["confianza"] < 0.8
