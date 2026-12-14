@echo off
setlocal
set "ROOT=%~dp0"
set "PUBLISHED=%ROOT%publish\win-x64-framework-dependent\DsBalancePet.exe"
if exist "%PUBLISHED%" (
  start "" "%PUBLISHED%"
  exit /b 0
)
set "DOTNET=dotnet"
if exist "%USERPROFILE%\.dotnet\dotnet.exe" set "DOTNET=%USERPROFILE%\.dotnet\dotnet.exe"
"%DOTNET%" run --project "%ROOT%src\DsBalancePet\DsBalancePet.csproj" -c Release
