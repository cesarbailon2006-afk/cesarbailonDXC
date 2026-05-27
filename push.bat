@echo off
REM Commit y push de todo el trabajo del asistente IA al repo de GitHub.
REM Pensado para lanzarse con doble click; deja todo el output en push.log.
cd /d "%~dp0"

echo === ARRANQUE %DATE% %TIME% === > push.log

REM Liberar el lock si Visual Studio lo dejo abierto.
if exist .git\index.lock (
    echo [INFO] Borrando .git\index.lock dejado por otro proceso... >> push.log
    del /F /Q .git\index.lock >> push.log 2>&1
)

REM Config local del repo (no toca la global de tu maquina).
git config user.email "cesar.bailon@dxc.com" >> push.log 2>&1
git config user.name  "Cesar Bailon Garcia" >> push.log 2>&1

echo. >> push.log
echo === git add -A === >> push.log
git add -A >> push.log 2>&1
if errorlevel 1 (
    echo [ERROR] git add fallo. Revisa push.log. >> push.log
    pause
    exit /b 1
)

echo. >> push.log
echo === git status --short === >> push.log
git status --short >> push.log 2>&1

echo. >> push.log
echo === git commit === >> push.log
git commit -m "feat(ia): asistente local de sugerencias + Registro de Solicitudes + memoria" -m "" -m "- Microservicio Python (FastAPI) con cascada de 3 capas: fuzzy + embeddings + clasificador" -m "- Integracion en C#: AsistenteValidacionService con HttpClient, IMemoryCache, degradacion elegante" -m "- Badges IA en /SolicitudesPendientes con tooltip de sugerencia" -m "- Dos botones de exportar erroneas: formato Kronos original + Excel en español con columnas IA" -m "- Nueva pantalla Registro de Solicitudes (audit log) con filtros y resumen 7 dias" -m "- DAO + tabla solicitudesauditoria con hooks en ValidarTodas y Descargar" -m "- Pipeline de entrenamiento: preparar_dataset.py + entrenar_clasificador.py + entrenar.bat" -m "- Memoria tecnica profesional en docs/Memoria_AsistenteIA.docx" >> push.log 2>&1
if errorlevel 1 (
    echo [WARN] git commit fallo o no habia cambios. Revisa push.log. >> push.log
)

echo. >> push.log
echo === git push === >> push.log
git push origin HEAD >> push.log 2>&1
if errorlevel 1 (
    echo [ERROR] git push fallo. Lo mas probable es que necesites autenticarte. >> push.log
    echo [ERROR] Si nunca has subido nada desde este equipo, abrira un dialogo de GitHub para login. >> push.log
    pause
    exit /b 1
)

echo. >> push.log
echo === LISTO %DATE% %TIME% === >> push.log
pause
