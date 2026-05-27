# start_asistente.ps1
# Lanzador del microservicio Asistente IA — version PowerShell.
# Equivalente a start_asistente.bat. Util si tienes politica de ejecucion permisiva.
#
# Uso:
#   .\start_asistente.ps1
#
# Si PowerShell se queja por la politica, ejecutar UNA vez:
#   Set-ExecutionPolicy -Scope CurrentUser -ExecutionPolicy RemoteSigned

$ErrorActionPreference = "Stop"
Set-Location -Path $PSScriptRoot

Write-Host "`n=== Asistente IA - Validador de Solicitudes ===" -ForegroundColor Cyan
Write-Host "Carpeta: $PSScriptRoot`n"

# 1) Comprobar Python
if (-not (Get-Command python -ErrorAction SilentlyContinue)) {
    Write-Host "[ERROR] Python no esta en el PATH." -ForegroundColor Red
    Write-Host "Instala Python 3.11+ desde https://www.python.org/downloads/"
    exit 1
}

# 2) Crear venv si no existe
if (-not (Test-Path ".venv\Scripts\Activate.ps1")) {
    Write-Host "[1/3] Creando entorno virtual .venv ..." -ForegroundColor Yellow
    python -m venv .venv
} else {
    Write-Host "[1/3] Entorno virtual ya existe."
}

# 3) Activar e instalar
. .\.venv\Scripts\Activate.ps1
Write-Host "[2/3] Instalando dependencias (primera vez tarda ~5 min)..." -ForegroundColor Yellow
pip install --quiet --upgrade pip
pip install --quiet -r requirements.txt

# 4) Arrancar el servicio
Write-Host "[3/3] Arrancando FastAPI en http://localhost:8000 ...`n" -ForegroundColor Green
Write-Host "  Swagger:    http://localhost:8000/docs"
Write-Host "  Healthcheck: http://localhost:8000/health`n"
Write-Host "Ctrl+C para parar.`n"

uvicorn app.main:app --host 0.0.0.0 --port 8000
