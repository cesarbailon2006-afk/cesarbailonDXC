"""Exporta los catalogos reales de MySQL a CSV.

Lee de la BD local validador_solicitud_db las tablas que el Asistente IA
necesita (managers, empresasvalidas, subtiposvalidos, codigosdepago) y escribe
un CSV por cada una en data/.

El servicio FastAPI los lee al arrancar. Si ya existian, los sobrescribe.

Conexion: usa la connection string del proyecto C# (mismas credenciales que
appsettings.json). Si quereis cambiarla, exportad la env var MYSQL_DSN:
    MYSQL_DSN="host=127.0.0.1 port=3306 user=root password=XXXX database=validador_solicitud_db"
"""
from __future__ import annotations
import csv
import os
import sys
from pathlib import Path

# La libreria viene de requirements.txt (mysql-connector-python)
import mysql.connector
from mysql.connector import Error

ROOT = Path(__file__).resolve().parent.parent
DATA = ROOT / "data"
DATA.mkdir(exist_ok=True)


def _conn_kwargs():
    dsn = os.environ.get("MYSQL_DSN", "")
    if dsn:
        # Formato "k=v k=v"
        kv = dict(p.split("=", 1) for p in dsn.split())
        kv["port"] = int(kv.get("port", "3306"))
        return kv
    # Defaults: igual que appsettings.json del proyecto
    return {
        "host": "127.0.0.1",
        "port": 3306,
        "user": "root",
        "password": "2451",
        "database": "validador_solicitud_db",
    }


# Mapeo: tabla MySQL  ->  (nombre CSV, columnas SELECT, columna 'activo')
EXPORTS = {
    "managers": {
        "csv": "managers.csv",
        "sql": "SELECT ManagerID, ManagerName, ManagerEmail FROM managers",
        "header": ["ManagerID", "NombreManager", "Email"],
        "activo_col": None,  # asumimos todos activos por defecto
    },
    "empresasvalidas": {
        "csv": "empresasvalidas.csv",
        "sql": "SELECT * FROM empresasvalidas",
        "header": None,
        "activo_col": None,
    },
    "subtiposvalidos": {
        "csv": "subtiposvalidos.csv",
        "sql": "SELECT IdSubtipo, Codigo AS NombreSubtipo, Categoria, Activo FROM subtiposvalidos",
        "header": ["IdSubtipo", "NombreSubtipo", "Categoria", "Activo"],
        "activo_col": "Activo",
    },
    "codigosdepago": {
        "csv": "codigosdepago.csv",
        "sql": "SELECT IdCodigoDePago, Codigo, Codigo AS Descripcion FROM codigosdepago",
        "header": ["IdCodigoDePago", "Codigo", "Descripcion"],
        "activo_col": None,
    },
}


def exportar(cnx, tabla: str, cfg: dict) -> int:
    cursor = cnx.cursor(dictionary=True)
    try:
        cursor.execute(cfg["sql"])
        rows = cursor.fetchall()
    except Error as e:
        print(f"  [!] {tabla}: {e}", file=sys.stderr)
        return 0

    if not rows:
        print(f"  [!] {tabla}: sin filas")
        return 0

    columnas = cfg["header"] or list(rows[0].keys())
    salida = DATA / cfg["csv"]
    with open(salida, "w", encoding="utf-8", newline="") as f:
        writer = csv.writer(f, quoting=csv.QUOTE_MINIMAL)
        writer.writerow(columnas)
        for r in rows:
            writer.writerow([r[k] for k in r.keys()])
    print(f"  [OK] {tabla} -> {salida.name} ({len(rows)} filas)")
    return len(rows)


def main() -> int:
    print("=== Exportando catalogos de MySQL a CSV ===")
    print(f"Carpeta destino: {DATA}\n")

    try:
        cnx = mysql.connector.connect(**_conn_kwargs())
    except Error as e:
        print(f"[ERROR] No se puede conectar a MySQL: {e}", file=sys.stderr)
        print("Comprueba que MySQL esta corriendo en 127.0.0.1:3306.", file=sys.stderr)
        return 1

    total = 0
    for tabla, cfg in EXPORTS.items():
        total += exportar(cnx, tabla, cfg)

    cnx.close()
    print(f"\n{total} filas exportadas en total.")
    print("Los embeddings se recalcularan automaticamente al arrancar el servicio.")
    # Invalidar embeddings cacheados (forzar recompute con los nuevos datos)
    for npy in (ROOT / "models").glob("emb_*.npy"):
        npy.unlink()
        print(f"  embeddings antiguos eliminados: {npy.name}")

    return 0


if __name__ == "__main__":
    sys.exit(main())
