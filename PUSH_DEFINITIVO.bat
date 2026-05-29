@echo off
REM Script unico y final. Fetch + rebase + push.
REM Output completo a push_result.txt (que se puede leer despues).
cd /d "%~dp0"

if exist .git\index.lock del /F /Q .git\index.lock 2>nul

REM Sacar logs y artefactos temporales del index si estuvieran trackeados.
git rm --cached -f push.log fix_push.log fix_push2.log push_only.log push_final.log push_result.txt 2>nul

REM Stashear cualquier cambio local antes del fetch.
git stash push --include-untracked -m "auto-PUSH_DEFINITIVO" >nul 2>&1

REM Hacer el flujo completo, sacar todo a push_result.txt.
(
    echo === FECHA: %DATE% %TIME% ===
    echo.
    echo --- git log local -3 ---
    git log --oneline -3
    echo.
    echo --- git fetch origin ---
    git fetch origin
    echo.
    echo --- git log origin/Practicas_DXC_primer_año -3 ---
    git log --oneline origin/Practicas_DXC_primer_año -3
    echo.
    echo --- git pull --rebase origin Practicas_DXC_primer_año ---
    git pull --rebase origin Practicas_DXC_primer_año
    echo.
    echo --- git push origin HEAD ---
    git push origin HEAD
    echo.
    echo === EXITCODE %ERRORLEVEL% ===
) > push_result.txt 2>&1

REM Recuperar el stash (puede fallar si hay conflictos triviales, no importa).
git stash pop >nul 2>&1

REM Mostrar el resultado en la propia ventana.
type push_result.txt
echo.
echo === FIN ===
echo Lee push_result.txt para los detalles completos.
pause
