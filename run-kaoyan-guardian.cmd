@echo off
setlocal
cd /d "%~dp0"
where dotnet >nul 2>nul
if errorlevel 1 (
  echo dotnet was not found. Install the .NET 8 SDK, then run this launcher again.
  pause
  exit /b 1
)
dotnet --list-sdks | findstr /r "^[0-9]" >nul
if errorlevel 1 (
  echo No .NET SDK was found. This app needs the .NET 8 SDK to build and run.
  echo Download: https://dotnet.microsoft.com/download/dotnet/8.0
  pause
  exit /b 1
)
dotnet restore
if errorlevel 1 pause & exit /b 1
dotnet run --project src\KaoyanGuardian.App
if errorlevel 1 pause
