@echo off
setlocal
cd /d "%~dp0"
where dotnet >nul 2>nul
if errorlevel 1 (
  echo .NET 8 SDK is required. Install it from https://dotnet.microsoft.com/download/dotnet/8.0
  pause
  exit /b 1
)
dotnet restore PRO_DJ_STUDIO.csproj
if errorlevel 1 goto failed
dotnet publish PRO_DJ_STUDIO.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
if errorlevel 1 goto failed
echo.
echo Build complete: %CD%\publish\PRO_DJ_STUDIO.exe
pause
exit /b 0
:failed
echo Build failed. Review the error messages above.
pause
exit /b 1
