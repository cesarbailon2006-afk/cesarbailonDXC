@echo off
REM Prueba el endpoint /sugerencia con un Manager mal escrito.
cd /d "%~dp0"

echo === Test /health === > test_resultado.txt
curl -s http://localhost:8000/health >> test_resultado.txt 2>&1

echo. >> test_resultado.txt
echo === Test /sugerencia (Manager con typo) === >> test_resultado.txt
curl -s -X POST http://localhost:8000/sugerencia ^
  -H "Content-Type: application/json" ^
  -d "{\"solicitudId\":1,\"campo\":\"Manager\",\"valorActual\":\"Osman Lir\",\"reglaViolada\":\"REG_MANAGER_NO_VALIDO\",\"contextoFila\":{}}" >> test_resultado.txt 2>&1

echo. >> test_resultado.txt
echo === Test /sugerencia (Empresa) === >> test_resultado.txt
curl -s -X POST http://localhost:8000/sugerencia ^
  -H "Content-Type: application/json" ^
  -d "{\"solicitudId\":1,\"campo\":\"Empresa\",\"valorActual\":\"Accion\",\"reglaViolada\":\"REG_EMPRESA_NO_VALIDA\",\"contextoFila\":{}}" >> test_resultado.txt 2>&1
