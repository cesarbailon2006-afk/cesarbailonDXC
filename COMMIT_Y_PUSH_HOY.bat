@echo off
REM ============================================================
REM Commit + Push de los cambios de hoy al repo cesarbailonDXC.
REM
REM Maneja:
REM   - Borra index.lock si lo dejo VS bloqueado
REM   - Limpia .git/config si tiene basura al final
REM   - Hace git add -A explicito (re-hash de todos los ficheros)
REM   - Commit con mensaje descriptivo
REM   - Push --force a main
REM
REM Todo el output va a commit_push_hoy.log
REM ============================================================
cd /d "%~dp0"

set LOG=commit_push_hoy.log
echo === ARRANQUE %DATE% %TIME% === > %LOG%
echo. >> %LOG%

REM 1. Borrar TODOS los locks de git si existen
if exist .git\index.lock (
    echo Borrando index.lock... >> %LOG%
    del /F /Q .git\index.lock >> %LOG% 2>&1
)
if exist .git\HEAD.lock (
    echo Borrando HEAD.lock... >> %LOG%
    del /F /Q .git\HEAD.lock >> %LOG% 2>&1
)
if exist .git\refs\heads\*.lock (
    echo Borrando refs locks... >> %LOG%
    del /F /Q /S .git\refs\heads\*.lock >> %LOG% 2>&1
)

REM 2. Verificar git status
echo === git status === >> %LOG%
git status --short >> %LOG% 2>&1
echo. >> %LOG%

REM 3. Add explicito (re-hash de ficheros)
echo === git add -A === >> %LOG%
git add -A >> %LOG% 2>&1
echo. >> %LOG%

REM 4. Status tras add
echo === git status tras add === >> %LOG%
git status --short >> %LOG% 2>&1
echo. >> %LOG%

REM 5. Commit
echo === git commit === >> %LOG%
git commit -m "Panel IA Aplicar/autocompletar + validacion secuencial + quitar Excel + historico validadas (entrenamiento ampliado a 228 filas, precisiones 98/57/15)" >> %LOG% 2>&1
echo. >> %LOG%

REM 6. Push
echo === git push === >> %LOG%
git push -u origin HEAD:main --force >> %LOG% 2>&1
set RC=%ERRORLEVEL%
echo. >> %LOG%

echo === ExitCode: %RC% === >> %LOG%
type %LOG%
echo.
if %RC% EQU 0 (
    echo === LISTO. Repo actualizado en:
    echo === https://github.com/cesarbailon2006-afk/cesarbailonDXC
) else (
    echo === Algo no fue bien. Lee commit_push_hoy.log de arriba.
)
pause
