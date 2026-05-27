@echo off
REM Entrena la capa 3 con los GTOR historicos. Todo a entrenar.log.
cd /d "%~dp0"
set PYTHONUNBUFFERED=1

echo === ARRANQUE %DATE% %TIME% === > entrenar.log

echo Activando .venv... >> entrenar.log
call .venv\Scripts\activate.bat >> entrenar.log 2>&1
if errorlevel 1 (
    echo [ERROR] No se ha podido activar .venv. >> entrenar.log
    exit /b 1
)

echo. >> entrenar.log
echo === Instalando openpyxl/xlrd si faltan... >> entrenar.log
python -m pip install --quiet openpyxl xlrd >> entrenar.log 2>&1

echo. >> entrenar.log
echo === Paso 1/2: Consolidando GTORs... >> entrenar.log
python -u train\preparar_dataset.py >> entrenar.log 2>&1
if errorlevel 1 (
    echo [ERROR] Fallo preparar_dataset.py. >> entrenar.log
    exit /b 1
)

echo. >> entrenar.log
echo === Paso 2/2: Entrenando clasificadores... >> entrenar.log
python -u train\entrenar_clasificador.py >> entrenar.log 2>&1
if errorlevel 1 (
    echo [ERROR] Fallo entrenar_clasificador.py. >> entrenar.log
    exit /b 1
)

echo. >> entrenar.log
echo === LISTO === >> entrenar.log
dir /b models\*.pkl >> entrenar.log 2>&1
echo === FIN %DATE% %TIME% === >> entrenar.log
