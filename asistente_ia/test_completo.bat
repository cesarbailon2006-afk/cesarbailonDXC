@echo off
REM Bateria de tests del microservicio IA + endpoints C#.
REM Resultado completo en test_completo.txt.
cd /d "%~dp0"

set OUT=test_completo.txt
echo === BATERIA DE TESTS - %DATE% %TIME% === > %OUT%
echo. >> %OUT%

REM ==========================================================
REM TESTS DEL MICROSERVICIO PYTHON
REM ==========================================================
echo ##### MICROSERVICIO PYTHON localhost:8000 ##### >> %OUT%
echo. >> %OUT%

echo --- /health --- >> %OUT%
curl -s http://localhost:8000/health >> %OUT% 2>&1
echo. >> %OUT%
echo. >> %OUT%

echo --- Capa 1 fuzzy: Manager con typo de 1 letra --- >> %OUT%
echo Request: campo=Manager valor="Estaun Munos" >> %OUT%
curl -s -X POST http://localhost:8000/sugerencia ^
  -H "Content-Type: application/json" ^
  -d "{\"solicitudId\":1,\"campo\":\"Manager\",\"valorActual\":\"Estaun Munos\",\"reglaViolada\":\"MANAGER_VALIDO\",\"contextoFila\":{}}" >> %OUT% 2>&1
echo. >> %OUT%
echo. >> %OUT%

echo --- Capa 1 fuzzy: Subtipo con letras quitadas --- >> %OUT%
echo Request: campo=Subtipo valor="ES ON CALL WEEK NORMAL CYA - DISP SEMANA ORDINAR" >> %OUT%
curl -s -X POST http://localhost:8000/sugerencia ^
  -H "Content-Type: application/json" ^
  -d "{\"solicitudId\":2,\"campo\":\"Subtipo\",\"valorActual\":\"ES ON CALL WEEK NORMAL CYA - DISP SEMANA ORDINAR\",\"reglaViolada\":\"SUBTIPO_VALIDO\",\"contextoFila\":{}}" >> %OUT% 2>&1
echo. >> %OUT%
echo. >> %OUT%

echo --- Capa 2 embeddings: Subtipo con forma totalmente distinta --- >> %OUT%
echo Request: campo=Subtipo valor="DISPONIBILIDAD SEMANAL ORDINARIA" >> %OUT%
curl -s -X POST http://localhost:8000/sugerencia ^
  -H "Content-Type: application/json" ^
  -d "{\"solicitudId\":3,\"campo\":\"Subtipo\",\"valorActual\":\"DISPONIBILIDAD SEMANAL ORDINARIA\",\"reglaViolada\":\"SUBTIPO_VALIDO\",\"contextoFila\":{}}" >> %OUT% 2>&1
echo. >> %OUT%
echo. >> %OUT%

echo --- Capa 1 fuzzy: CodigoPago con typo --- >> %OUT%
echo Request: campo=CodigoPago valor="DISPON SEMANL ORDINARIA CYA" >> %OUT%
curl -s -X POST http://localhost:8000/sugerencia ^
  -H "Content-Type: application/json" ^
  -d "{\"solicitudId\":4,\"campo\":\"CodigoPago\",\"valorActual\":\"DISPON SEMANL ORDINARIA CYA\",\"reglaViolada\":\"CODIGO_PAGO_VALIDO\",\"contextoFila\":{}}" >> %OUT% 2>&1
echo. >> %OUT%
echo. >> %OUT%

echo === FIN === >> %OUT%
type %OUT%
pause
