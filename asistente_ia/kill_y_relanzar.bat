@echo off
REM Mata TODOS los python.exe y relanza el servicio.
cd /d "%~dp0"

echo Matando todos los python.exe...
taskkill /F /IM python.exe >nul 2>&1
taskkill /F /IM pythonw.exe >nul 2>&1
timeout /t 2 /nobreak >nul

echo Relanzando uvicorn...
call .venv\Scripts\activate.bat

echo. >> arranque.log
echo === Restart limpio === >> arranque.log
echo Fecha: %DATE% %TIME% >> arranque.log

REM -u: unbuffered, los logs se escriben en tiempo real
set PYTHONUNBUFFERED=1
python -u -m uvicorn app.main:app --host 0.0.0.0 --port 8000 >> arranque.log 2>&1
