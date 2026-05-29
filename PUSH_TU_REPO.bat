@echo off
REM Cambia origin al repo del USUARIO y empuja el commit con todo el trabajo.
cd /d "%~dp0"

if exist .git\index.lock del /F /Q .git\index.lock 2>nul

(
    echo === %DATE% %TIME% ===
    echo.
    echo --- Remote actual ---
    git remote -v
    echo.
    echo --- Cambiando origin a cesarbailon2006-afk/DXCASISTENTE_IA ---
    git remote set-url origin https://github.com/cesarbailon2006-afk/DXCASISTENTE_IA.git
    echo --- Remote nuevo ---
    git remote -v
    echo.
    echo --- Estado local ---
    git log --oneline -3
    echo.
    echo --- git fetch origin ---
    git fetch origin
    echo.
    echo --- git push origin HEAD:Practicas_DXC_primer_a^^^o^^o ---
    REM Push de la rama local al repo nuevo. Si el repo esta vacio, va limpio.
    git push -u origin HEAD
    set RC=%ERRORLEVEL%
    echo.
    echo === EXITCODE %RC% ===
    if not "%RC%"=="0" (
        echo.
        echo Si fallo por history que no coincide ^(no fast-forward^), reintenta con:
        echo     git push -u origin HEAD --force
    )
) > push_result.txt 2>&1

type push_result.txt
echo.
echo === FIN ===
echo Si pide credenciales, mete tu usuario cesarbailon2006-afk y tu PAT/contraseña.
pause
