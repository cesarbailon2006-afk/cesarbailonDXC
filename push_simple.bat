@echo off
REM Push lo mas simple posible. Mantiene la ventana abierta para que veas el resultado.
cd /d "%~dp0"

if exist .git\index.lock del /F /Q .git\index.lock 2>nul

echo Estado actual:
git log --oneline -3
echo.
echo Subiendo a GitHub...
git push origin HEAD
echo.
echo === FIN ===
pause
