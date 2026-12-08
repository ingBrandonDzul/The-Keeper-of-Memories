@echo off
rem ============================================================
rem  The Keeper of Memories - abre el juego en Unity con doble clic.
rem  Abre ESTA carpeta como proyecto (no crea uno nuevo).
rem  Despues de cargar, pulsa Play: arranca en el Menu Principal.
rem ============================================================
setlocal EnableDelayedExpansion
title The Keeper of Memories
set "PROJ=%~dp0"
if "%PROJ:~-1%"=="\" set "PROJ=%PROJ:~0,-1%"
set "VER=6000.6.1f1"
set "UNITY="

rem 1) Version exacta en la ruta por defecto de Unity Hub
if exist "%ProgramFiles%\Unity\Hub\Editor\%VER%\Editor\Unity.exe" set "UNITY=%ProgramFiles%\Unity\Hub\Editor\%VER%\Editor\Unity.exe"

rem 2) Version exacta en la carpeta de instalacion personalizada del Hub
if not defined UNITY if exist "%APPDATA%\UnityHub\secondaryInstallPath.json" (
    for /f "usebackq delims=" %%S in (`powershell -NoProfile -Command "(Get-Content '%APPDATA%\UnityHub\secondaryInstallPath.json' -Raw | ConvertFrom-Json)"`) do (
        if exist "%%S\%VER%\Editor\Unity.exe" set "UNITY=%%S\%VER%\Editor\Unity.exe"
    )
)

rem 3) Cualquier Unity 6000.x instalado (avisa: puede pedir actualizar el proyecto)
if not defined UNITY (
    for /f "delims=" %%D in ('dir /b /ad /o-n "%ProgramFiles%\Unity\Hub\Editor\6000.*" 2^>nul') do (
        if not defined UNITY if exist "%ProgramFiles%\Unity\Hub\Editor\%%D\Editor\Unity.exe" (
            set "UNITY=%ProgramFiles%\Unity\Hub\Editor\%%D\Editor\Unity.exe"
            echo Aviso: no se encontro Unity %VER%; se usara %%D.
        )
    )
)

if not defined UNITY (
    echo.
    echo  No se encontro Unity %VER%.
    echo  Instalalo desde Unity Hub ^(Installs ^> Install Editor ^> 6000.6.1f1^) y vuelve a abrir este archivo.
    echo.
    pause
    exit /b 1
)

echo Abriendo "%PROJ%"
echo con "%UNITY%"
echo.
echo La primera vez Unity tarda varios minutos en importar el proyecto.
echo Cuando cargue, pulsa Play: el juego arranca en el Menu Principal.
start "" "%UNITY%" -projectPath "%PROJ%"
timeout /t 6 >nul
