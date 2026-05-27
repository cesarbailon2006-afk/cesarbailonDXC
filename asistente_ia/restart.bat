@echo off
REM Mata el uvicorn corriendo en :8000 y lo relanza con los cambios nuevos.
cd /d "%~dp0"

REM Buscar pid escuchando en 8000 y matarlo
for /f "tokens=5" %%p in ('netstat -ano ^| findstr ":8000" ^| findstr "LISTENING"') do (
    echo Matando proceso %%p en puerto 8000...
    taskkill /F /PID %%p >nul 2>&1
)

REM Esperar 1s para soltar el puerto
timeout /t 1 /nobreak >nul

REM Relanzar con log
call .venv\Scripts\activate.bat
echo === Restart === >> arranque.log
echo Fecha: %DATE% %TIME% >> arranque.log
uvicorn app.main:app --host 0.0.0.0 --port 8000 >> arranque.log 2>&1
