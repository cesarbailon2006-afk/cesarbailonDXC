"""Entrena un clasificador por campo objetivo a partir del historico de
correcciones.

Espera un CSV en data/solicitudes_corregidas.csv con columnas:
  Manager, Empresa, Subtipo, CodigoPago_anterior, CodigoPago_correcto, ...

Cada fila representa una correccion: dado el contexto (Manager, Empresa,
Subtipo), aprende cual fue el valor final que quedo en cada campo.

Uso:
    python train/entrenar_clasificador.py
    python train/entrenar_clasificador.py --campo Manager --datos otro.csv
"""
from __future__ import annotations
import argparse
import logging
from pathlib import Path

import joblib
import pandas as pd
from sklearn.ensemble import RandomForestClassifier
from sklearn.model_selection import train_test_split
from sklearn.preprocessing import OneHotEncoder
from sklearn.metrics import classification_report

logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s %(message)s")
log = logging.getLogger(__name__)

ROOT = Path(__file__).resolve().parent.parent
DATA = ROOT / "data"
MODELS = ROOT / "models"
MODELS.mkdir(exist_ok=True)


def entrenar_un_campo(df: pd.DataFrame, campo_objetivo: str) -> None:
    columnas_contexto = [c for c in ("Manager", "Empresa", "Subtipo")
                         if c != campo_objetivo and c in df.columns]
    if not columnas_contexto:
        log.warning("No hay columnas de contexto para %s, salto", campo_objetivo)
        return

    columna_y = f"{campo_objetivo}_correcto"
    if columna_y not in df.columns:
        log.warning("Falta columna %s en los datos, salto %s", columna_y, campo_objetivo)
        return

    X = df[columnas_contexto].astype(str).fillna("__NA__")
    y = df[columna_y].astype(str)

    if len(X) < 20:
        log.warning("Solo %d filas para %s, no entreno (minimo 20)", len(X), campo_objetivo)
        return

    encoder = OneHotEncoder(handle_unknown="ignore")
    X_enc = encoder.fit_transform(X)

    # Train/test
    X_tr, X_te, y_tr, y_te = train_test_split(X_enc, y, test_size=0.2, random_state=42)
    clf = RandomForestClassifier(n_estimators=200, random_state=42, n_jobs=-1)
    clf.fit(X_tr, y_tr)

    log.info("=== %s ===", campo_objetivo)
    log.info("\n%s", classification_report(y_te, clf.predict(X_te), zero_division=0))

    salida = MODELS / f"clf_{campo_objetivo.lower()}.pkl"
    joblib.dump((encoder, clf), salida)
    log.info("Modelo guardado en %s", salida)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--datos", default=str(DATA / "solicitudes_corregidas.csv"))
    ap.add_argument("--campo", default=None,
                    help="Si se indica, entrena solo ese campo")
    args = ap.parse_args()

    ruta = Path(args.datos)
    if not ruta.exists():
        log.error("No existe %s. Genera el CSV desde solicitudesauditoria.", ruta)
        return

    df = pd.read_csv(ruta)
    log.info("Cargadas %d filas de %s", len(df), ruta)

    campos = [args.campo] if args.campo else ["Manager", "Empresa", "Subtipo", "CodigoPago"]
    for campo in campos:
        entrenar_un_campo(df, campo)


if __name__ == "__main__":
    main()
