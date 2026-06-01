@echo off
REM ============================================================
REM Hace push de todo el repo Project_DXC al NUEVO repositorio
REM   https://github.com/cesarbailon2006-afk/cesarbailonDXC.git
REM
REM El origin ya esta cambiado y hay un commit pendiente con
REM todos los cambios. Solo falta el push (Windows tiene tus
REM credenciales guardadas en Credential Manager).
REM
REM Si pide login, mete tu usuario de GitHub + Personal Access
REM Token (NO la password de la cuenta).
REM ============================================================
cd /d "%~dp0"

set LOG=push_nuevo_repo.log
echo === PUSH NUEVO REPO %DATE% %TIME% === > %LOG%
echo. >> %LOG%

echo === Verificando origin === >> %LOG%
git remote -v >> %LOG% 2>&1
echo. >> %LOG%

echo === Forzando push a 'main' del nuevo repo === >> %LOG%
echo (Empuja HEAD del branch actual y lo nombra 'main' en el remoto) >> %LOG%
git push -u origin HEAD:main --force >> %LOG% 2>&1
set RC=%ERRORLEVEL%
echo. >> %LOG%

echo === ExitCode: %RC% === >> %LOG%
type %LOG%
echo.
if %RC% EQU 0 (
    echo === LISTO. Repo subido a:
    echo === https://github.com/cesarbailon2006-afk/cesarbailonDXC
) else (
    echo === ERROR. Mira las lineas de arriba.
    echo === Si dice "could not read Username/Password" entonces:
    echo ===   1. Abre https://github.com/settings/tokens
    echo ===   2. Genera un Personal Access Token con permiso "repo"
    echo ===   3. Vuelve a lanzar este bat y pega el token como password
)
pause
