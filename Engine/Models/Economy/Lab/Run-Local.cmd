@echo off
cd /d "%~dp0"
dotnet run --project Economy.Lab.csproj -c Release
if errorlevel 1 pause
