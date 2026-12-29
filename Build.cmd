@echo off
setlocal
cd /d "%~dp0"
where dotnet >nul 2>nul || (echo Install .NET 10 SDK for Windows x64 first. & pause & exit /b 1)
dotnet run --project Tests/Tests.csproj -c Release || goto fail
dotnet build XelaForma/XelaForma.csproj -c Release || goto fail
echo Build completed. In Dalamud Dev Plugin Locations, add the DLL below.
where /r XelaForma\bin XelaForma.dll
pause
exit /b 0
:fail
echo Build failed. Check .NET 10 SDK and your Dalamud dev folder.
pause
exit /b 1
