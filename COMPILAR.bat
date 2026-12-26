@echo off
setlocal EnableExtensions EnableDelayedExpansion
cd /d "%~dp0"
title haptic.iv - Compilar
set "VERSION=2.8"

echo ============================================================
echo   haptic.iv v%VERSION% - Compilar y preparar la release
echo ============================================================
echo.
echo   (Cierra GTA IV antes de seguir)
echo.

where dotnet >nul 2>nul
if errorlevel 1 goto :nodotnet

set "GAMEDIR="
if exist "GameDir.txt" set /p GAMEDIR=<"GameDir.txt"
if defined GAMEDIR if not exist "!GAMEDIR!\GTAIV.exe" set "GAMEDIR="

:pedir
if defined GAMEDIR goto :tengo
echo   Escribe o pega la carpeta de tu GTA IV, la que contiene GTAIV.exe
set /p "GAMEDIR=  Carpeta: "
set "GAMEDIR=!GAMEDIR:"=!"
if "!GAMEDIR:~-1!"=="\" set "GAMEDIR=!GAMEDIR:~0,-1!"
if not exist "!GAMEDIR!\GTAIV.exe" (
    echo.
    echo   No encuentro GTAIV.exe en esa carpeta. Prueba otra vez.
    echo.
    set "GAMEDIR="
    goto :pedir
)
>"GameDir.txt" echo !GAMEDIR!

:tengo
if "!GAMEDIR:~-1!"=="\" set "GAMEDIR=!GAMEDIR:~0,-1!"
echo   Juego: !GAMEDIR!
echo.
echo   Compilando...
dotnet build "haptic.csproj" -c Release -nologo -p:GameDir="!GAMEDIR!"
if errorlevel 1 goto :fallo

rem --- si el haptic.ini del juego es de una version muy antigua, se respalda y se reemplaza ---
set "SCR=!GAMEDIR!\IVSDKDotNet\scripts"
if exist "!SCR!\haptic.ini" (
    findstr /r /c:"^IniVersion *= *8" "!SCR!\haptic.ini" >nul
    if errorlevel 1 (
        copy /y "!SCR!\haptic.ini" "!SCR!\haptic.ini.viejo" >nul
        copy /y "haptic.ini" "!SCR!\" >nul
        echo   haptic.ini antiguo reemplazado, copia en haptic.ini.viejo
    )
)

rem --- archivos de la release ---
rem   haptic.iv_v%VERSION%.zip         archivos listos (DLL, ini, README)
rem   haptic.iv_codigo_v%VERSION%.zip  codigo y compilador (para compilarlo uno mismo)
rem   haptic.ivsdk.dll y haptic.ini    sueltos
set "OUT=%~dp0Release_v%VERSION%"
if exist "!OUT!" rmdir /s /q "!OUT!"
mkdir "!OUT!"
set "TMP1=%~dp0_tmp_listo\haptic.iv"
set "TMP2=%~dp0_tmp_codigo\haptic.iv"
if exist "%~dp0_tmp_listo" rmdir /s /q "%~dp0_tmp_listo"
if exist "%~dp0_tmp_codigo" rmdir /s /q "%~dp0_tmp_codigo"
mkdir "!TMP1!"
mkdir "!TMP2!"

copy /y "bin\Release\net472\haptic.ivsdk.dll" "!OUT!\" >nul
if errorlevel 1 goto :fallo
copy /y "haptic.ini" "!OUT!\" >nul

copy /y "!OUT!\haptic.ivsdk.dll" "!TMP1!\" >nul
copy /y "haptic.ini" "!TMP1!\" >nul
copy /y "README.md" "!TMP1!\" >nul

copy /y "haptic.cs" "!TMP2!\" >nul
copy /y "haptic.csproj" "!TMP2!\" >nul
copy /y "haptic.ini" "!TMP2!\" >nul
copy /y "README.md" "!TMP2!\" >nul
copy /y "COMPILAR.bat" "!TMP2!\" >nul

powershell -NoProfile -ExecutionPolicy Bypass -Command "Compress-Archive -Path '%~dp0_tmp_listo\haptic.iv' -DestinationPath '!OUT!\haptic.iv_v%VERSION%.zip' -Force"
powershell -NoProfile -ExecutionPolicy Bypass -Command "Compress-Archive -Path '%~dp0_tmp_codigo\haptic.iv' -DestinationPath '!OUT!\haptic.iv_codigo_v%VERSION%.zip' -Force"
rmdir /s /q "%~dp0_tmp_listo"
rmdir /s /q "%~dp0_tmp_codigo"

echo.
echo ============================================================
echo   LISTO. Ya esta instalado en tu juego.
echo   Archivos para subir a la release, en Release_v%VERSION%:
echo     haptic.iv_v%VERSION%.zip
echo     haptic.iv_codigo_v%VERSION%.zip
echo     haptic.ivsdk.dll
echo     haptic.ini
echo ============================================================
explorer "!OUT!"
goto :fin

:nodotnet
echo   No encuentro "dotnet". Instala el .NET SDK (gratis):
echo   https://dotnet.microsoft.com/download
goto :fin

:fallo
echo.
echo   La compilacion fallo. Si dice que no puede copiar la DLL, cierra el juego.
echo   Si dice otra cosa, copia el mensaje de arriba.

:fin
echo.
pause
endlocal
