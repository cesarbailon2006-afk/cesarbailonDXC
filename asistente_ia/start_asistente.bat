@echo off
REM ============================================================
REM Asistente IA — arranque en local (sin Docker)
REM Doble click para:
REM   1) Crear venv si no existe
REM   2) Instalar dependencias
REM   3) Arrancar el servicio en http://localhost:8000
REM ============================================================

cd /d "%~dp0"

echo.
echo === Asistente IA — Validador de Solicitudes ===
echo Carpeta: %CD%
echo.

REM 1) Comprobar Python
where python >nul 2>&1
if errorlevel 1 (
    echo [ERROR] Python no esta en el PATH.
    echo Instala Python 3.11 o 3.13 desde https://www.python.org/downloads/
    pause
    exit /b 1
)

REM 2) Crear venv si no existe
if not exist ".venv\Scripts\activate.bat" (
    echo [1/3] Creando entorno virtual .venv ...
    python -m venv .venv
    if errorlevel 1 (
        echo [ERROR] No se pudo crear el venv.
        pause
        exit /b 1
    )
) else (
    echo [1/3] Entorno virtual ya existe.
)

REM 3) Activar venv e instalar dependencias
call .venv\Scripts\activate.bat
echo [2/3] Instalando dependencias (primera vez tarda ~5 min, descarga el modelo de embeddings) ...
pip install --quiet --upgrade pip
pip install --quiet -r requirements.txt
if errorlevel 1 (
    echo [ERROR] Fallo al instalar dependencias.
    pause
    exit /b 1
)

REM 4) Exportar los catalogos reales de MySQL a CSV
echo [3/4] Exportando catalogos reales de MySQL a data\*.csv ...
python train\exportar_catalogos.py
if errorlevel 1 (
    echo [WARN] La exportacion fallo. Se usaran los CSV existentes (de muestra si es la primera vez).
)

REM 5) Arrancar el servicio
echo [4/4] Arrancando FastAPI en http://localhost:8000 ...
echo.
echo Cuando este corriendo, abre en el navegador:
echo   http://localhost:8000/docs    -- interfaz Swagger para probar
echo   http://localhost:8000/health  -- healthcheck
echo.
echo Pulsa Ctrl+C para parar.
echo.

uvicorn app.main:app --host 0.0.0.0 --port 8000
