@echo off
setlocal
cd /d "%~dp0"
where dotnet >nul 2>nul
if errorlevel 1 (
    echo Instale o SDK .NET 10 x64: https://dotnet.microsoft.com/download/dotnet/10.0
    pause
    exit /b 1
)
echo Rodando os testes do algoritmo...
dotnet run --project tests\ExpeditionOnly\ExpeditionOnly.Tests.csproj -c Release
if errorlevel 1 goto fail
echo Compilando Expedition Pather...
dotnet run --project tests\Updates\Updates.Tests.csproj -c Release
if errorlevel 1 goto fail
dotnet publish src\POE2Radar.ExpeditionOnly\POE2Radar.ExpeditionOnly.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o "%~dp0bin"
if errorlevel 1 goto fail
copy /Y LICENSE "%~dp0bin\LICENSE.txt" >nul
copy /Y LEIA-ME.txt "%~dp0bin\LEIA-ME.txt" >nul
copy /Y FARM_RULES.md "%~dp0bin\FARM_RULES.md" >nul
echo Pronto: bin\ExpeditionPather.exe
pause
exit /b 0
:fail
echo Falha na compilacao ou nos testes. Copie a mensagem acima.
pause
exit /b 1
