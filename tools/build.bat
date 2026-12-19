@echo off
setlocal enabledelayedexpansion
set "ROOT=%~dp0.."
set "ISCC=%USERPROFILE%\.nuget\packages\tools.innosetup\7.1.1\tools\ISCC.exe"

if not exist "%ISCC%" (
    echo [1/3] Restoring Inno Setup compiler...
    if not exist "%ROOT%\.build\isstool\IsTool.csproj" (
        dotnet new classlib -n IsTool -o "%ROOT%\.build\isstool" -f net8.0 --force --no-restore >nul
    )
    dotnet add "%ROOT%\.build\isstool\IsTool.csproj" package Tools.InnoSetup --version 7.1.1 >nul
)

echo [2/3] Publishing MicBoost (self-contained, single file)...
dotnet publish "%ROOT%\src\MicBoost\MicBoost.csproj" -c Release -r win-x64 --self-contained true -o "%ROOT%\output\publish"
if errorlevel 1 exit /b 1

echo [3/3] Compiling installer...
"%ISCC%" "%ROOT%\installer\MicBoost.iss"
if errorlevel 1 exit /b 1

echo.
echo Done: "%ROOT%\MicBoost-Setup.exe"
endlocal
