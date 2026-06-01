@echo off
REM ============================================================
REM Entrenamiento ampliado:
REM   Paso 1: exporta solicitudes validadas de MySQL a un xlsx
REM   Paso 2: consolida con los GTOR de data/historico/
REM   Paso 3: entrena los 3 clasificadores
REM
REM Resultado: modelos entrenados con GTOR + historico real de la app.
REM Todo el log va a entrenar.log (mismo que entrenar.bat).
REM ============================================================
cd /d "%~dp0"
set PYTHONUNBUFFERED=1

echo === ARRANQUE COMPLETO %DATE% %TIME% === > entrenar.log

echo Activando .venv... >> entrenar.log
call .venv\Scripts\activate.bat >> entrenar.log 2>&1
if errorlevel 1 (
    echo [ERROR] No se ha podido activar .venv. >> entrenar.log
    type entrenar.log
    pause
    exit /b 1
)

echo. >> entrenar.log
echo === Instalando dependencias si faltan... >> entrenar.log
python -m pip install --quiet openpyxl xlrd mysql-connector-python >> entrenar.log 2>&1

echo. >> entrenar.log
echo === Paso 1/3: Exportando solicitudes validadas de MySQL... >> entrenar.log
python -u train\exportar_validadas.py >> entrenar.log 2>&1
if errorlevel 1 (
    echo [WARN] No se pudo exportar validadas. Sigue con los GTOR existentes. >> entrenar.log
)

echo. >> entrenar.log
echo === Paso 2/3: Consolidando todos los GTORs + historico... >> entrenar.log
python -u train\preparar_dataset.py >> entrenar.log 2>&1
if errorlevel 1 (
    echo [ERROR] Fallo preparar_dataset.py. >> entrenar.log
    type entrenar.log
    pause
    exit /b 1
)

echo. >> entrenar.log
echo === Paso 3/3: Entrenando clasificadores... >> entrenar.log
python -u train\entrenar_clasificador.py >> entrenar.log 2>&1
if errorlevel 1 (
    echo [ERROR] Fallo entrenar_clasificador.py. >> entrenar.log
    type entrenar.log
    pause
    exit /b 1
)

echo. >> entrenar.log
echo === LISTO === >> entrenar.log
dir /b models\*.pkl >> entrenar.log 2>&1
echo === FIN %DATE% %TIME% === >> entrenar.log

echo.
echo === ENTRENAMIENTO COMPLETO ===
type entrenar.log | findstr /C:"accuracy" /C:"Total filas" /C:"Tras dedup" /C:"filas validadas"
echo.
pause
