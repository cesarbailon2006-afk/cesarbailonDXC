"""Exporta las solicitudes validadas (Validada=1) de MySQL a un Excel
con el formato Kronos para que se sumen al dataset de entrenamiento.

Las solicitudes con Validada=1 son las que ya pasaron por revision humana,
asi que sus valores son ground truth y enriquecen el dataset.

Salida:
    data/historico/Historico_App_Validadas_YYYYMMDD.xlsx

Se ejecuta antes de entrenar.bat para que el siguiente entrenamiento incluya
estos datos.
"""
from __future__ import annotations
import os
import sys
from datetime import datetime
from pathlib import Path

import mysql.connector
from mysql.connector import Error
import pandas as pd

ROOT = Path(__file__).resolve().parent.parent
DATA_HIST = ROOT / "data" / "historico"
DATA_HIST.mkdir(parents=True, exist_ok=True)


def _conn_kwargs():
    """Mismas credenciales que appsettings.json del proyecto C#."""
    dsn = os.environ.get("MYSQL_DSN", "")
    if dsn:
        kv = dict(p.split("=", 1) for p in dsn.split())
        kv["port"] = int(kv.get("port", "3306"))
        return kv
    return {
        "host": "127.0.0.1",
        "port": 3306,
        "user": "root",
        "password": "2451",
        "database": "validador_solicitud_db",
    }


# Query con joins. Mapea las columnas al formato Kronos que entiende
# preparar_dataset.py (las cabeceras coinciden con MAPEO de ese script).
QUERY = """
SELECT
    s.IdEmpleado                AS `Id. del empleado`,
    e.NombreEmpleado            AS `Nombre empleado`,
    m.ManagerName               AS `Current Manager Name`,
    sv.Codigo                   AS `Request Subtype`,
    cp.Codigo                   AS `Código de pago`,
    e.CurrentEmployeePayrule    AS `Current Employee Payrule`,
    cre.Nombre                  AS `Current Request Status`,
    s.DateCreated               AS `Date Created`,
    s.DateFirstSubmitted        AS `Date First Submitted`,
    s.CurrentRequestStatusDate  AS `Current Request Status Date`,
    d.FechaInicio               AS `Fecha inicio`,
    d.FechaFin                  AS `Fecha fin`,
    d.AmountInHours             AS `Total horas`,
    d.CommentsNotes             AS `Comments / Notes`
FROM solicitudes s
LEFT JOIN empleados e            ON s.IdEmpleado = e.IdEmpleado
LEFT JOIN managers m             ON s.ManagerID = m.ManagerID
LEFT JOIN detallesolicitud d     ON s.IdSolicitud = d.IdSolicitud
LEFT JOIN subtiposvalidos sv     ON s.IdSubtipo = sv.IdSubtipo
LEFT JOIN codigosdepago cp       ON d.IdCodigoDePago = cp.IdCodigoDePago
LEFT JOIN currentrequeststatus cre ON s.IdCurrentRequestStatus = cre.IdCurrentRequestStatus
WHERE s.Validada = 1
  AND sv.Codigo IS NOT NULL
  AND cp.Codigo IS NOT NULL
  AND m.ManagerName IS NOT NULL
"""


def main() -> int:
    print("=== Exportando solicitudes validadas de MySQL ===")
    try:
        cnx = mysql.connector.connect(**_conn_kwargs())
    except Error as e:
        print(f"[ERROR] No se puede conectar a MySQL: {e}", file=sys.stderr)
        print("Comprueba que MySQL esta corriendo en 127.0.0.1:3306.", file=sys.stderr)
        return 1

    try:
        df = pd.read_sql(QUERY, cnx)
    except Exception as e:
        print(f"[ERROR] Fallo la query: {e}", file=sys.stderr)
        cnx.close()
        return 1

    cnx.close()

    if df.empty:
        print("[!] No hay solicitudes validadas en la BD. Nada que exportar.")
        return 0

    # Marca temporal en el nombre para no machacar la anterior si vuelves a exportar
    stamp = datetime.now().strftime("%Y%m%d")
    salida = DATA_HIST / f"Historico_App_Validadas_{stamp}.xlsx"

    df.to_excel(salida, index=False, sheet_name="Sheet1")
    print(f"[OK] {len(df)} filas validadas exportadas a:")
    print(f"     {salida}")
    print()
    print("Ahora ejecuta entrenar.bat para incorporar estos datos al modelo.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
