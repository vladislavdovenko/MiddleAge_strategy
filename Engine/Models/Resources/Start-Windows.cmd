@echo off
setlocal
cd /d "%~dp0"
if defined GODOT_EXE goto build
for %%G in (Godot_v4.7.2*mono*win64.exe Godot_v4.7.2*mono*win64\Godot_v4.7.2*mono*win64.exe) do if exist "%%G" set "GODOT_EXE=%%~fG"
if defined GODOT_EXE goto build
where godot >nul 2>&1 && set "GODOT_EXE=godot"
if defined GODOT_EXE goto build
echo Install Godot 4.7.2 .NET and set GODOT_EXE to its executable.
goto fail
:build
dotnet build "Lab\ResourceLab.NG.csproj" -m:1
if errorlevel 1 goto fail
"%GODOT_EXE%" --path Lab
if errorlevel 1 goto fail
exit /b 0
:fail
pause
exit /b 1
