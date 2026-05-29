@echo off
REM Arranca el servicio Windows MySQL80. Requiere admin (UAC pedira permiso).
REM Si UAC aparece, click "Si" o "Yes".
REM Output: start_mysql.log

REM Auto-elevacion: si NO somos admin, nos re-lanzamos con runas.
net session >nul 2>&1
if %errorLevel% neq 0 (
    echo Pidiendo permisos de administrador...
    powershell -Command "Start-Process '%~f0' -Verb RunAs"
    exit /b
)

cd /d "%~dp0"
set OUT=start_mysql.log

echo === ARRANQUE %DATE% %TIME% === > %OUT%
echo. >> %OUT%
echo Estado actual del servicio: >> %OUT%
sc query MySQL80 >> %OUT% 2>&1
echo. >> %OUT%

echo Arrancando MySQL80... >> %OUT%
net start MySQL80 >> %OUT% 2>&1
echo. >> %OUT%

echo Estado tras intento de arranque: >> %OUT%
sc query MySQL80 >> %OUT% 2>&1
echo. >> %OUT%

echo === FIN %DATE% %TIME% === >> %OUT%
type %OUT%
echo.
echo === Listo. Si arriba ves STATE: 4 RUNNING, MySQL esta arrancado.
echo === Si dice STOPPED o aparece un error, copia el texto y pegamelo.
pause
