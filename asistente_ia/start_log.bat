@echo off
REM Lanzador con log — para diagnosticar
cd /d "%~dp0"

echo === Arranque con log === > arranque.log
echo Fecha: %DATE% %TIME% >> arranque.log
echo. >> arranque.log

call .venv\Scripts\activate.bat

echo. >> arranque.log
echo === Exportador de catalogos === >> arranque.log
python train\exportar_catalogos.py >> arranque.log 2>&1

echo. >> arranque.log
echo === Lanzando uvicorn === >> arranque.log
echo (la salida que sigue es del servidor en vivo) >> arranque.log
echo. >> arranque.log

uvicorn app.main:app --host 0.0.0.0 --port 8000 >> arranque.log 2>&1
