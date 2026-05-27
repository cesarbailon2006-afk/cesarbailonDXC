@echo off
echo Matando ProyectoExcel.exe...
taskkill /F /IM ProyectoExcel.exe >nul 2>&1
taskkill /F /IM dotnet.exe >nul 2>&1
echo Hecho.
timeout /t 2 /nobreak >nul
