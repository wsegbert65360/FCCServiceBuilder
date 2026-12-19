@echo off
setlocal enabledelayedexpansion
cd /d "%~dp0"

REM Build script for FCC Service Builder: clean, test, publish (self-contained), installer.
REM Set CI or NOPAUSE to run unattended (no "Press any key" at the end).
echo ===================================================
echo Building FCC Service Builder Release ^& Installer
echo ===================================================
echo.

REM 1. Clean previous builds
echo Cleaning previous builds...
if exist "bin\Publish" (
    echo Removing bin\Publish...
    rmdir /s /q "bin\Publish"
)
if exist "bin\Installer" (
    echo Removing bin\Installer...
    rmdir /s /q "bin\Installer"
)
dotnet clean ServiceBuilder.sln -c Release -v q
echo.

REM 2. Run the tests (stop on failure)
echo Running tests...
dotnet test ServiceBuilder.sln -c Release
if !errorLevel! neq 0 (
    echo [ERROR] Tests failed. Nothing was published.
    call :maybepause
    exit /b 1
)
echo.

REM 3. Publish self-contained folder (the church PC may have no .NET installed)
echo Publishing self-contained app for win-x64...
dotnet publish src\ServiceBuilder\ServiceBuilder.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:PublishReadyToRun=true -p:DebugType=none -p:DebugSymbols=false -o bin\Publish\win-x64
if !errorLevel! neq 0 (
    echo [ERROR] Publish failed.
    call :maybepause
    exit /b 1
)
if not exist "bin\Publish\win-x64\ServiceBuilder.exe" (
    echo [ERROR] bin\Publish\win-x64\ServiceBuilder.exe was not produced.
    call :maybepause
    exit /b 1
)
echo.

REM 4. Check for Inno Setup 6
set "ISCC="
for %%I in (ISCC.exe) do set "ISCC=%%~$PATH:I"
if not defined ISCC set "ISCC=C:\Program Files (x86)\Inno Setup 6\ISCC.exe"
if not exist "!ISCC!" (
    echo [WARNING] Inno Setup 6 not found at "!ISCC!".
    echo Skipping installer creation.
    echo.
    echo The portable version is available at: bin\Publish\win-x64\
    echo.
    call :maybepause
    exit /b 0
)

REM 5. Create Windows Installer
echo Creating Windows Installer using Inno Setup...
"!ISCC!" ServiceBuilder.iss
if !errorLevel! neq 0 (
    echo [ERROR] Installer creation failed.
    call :maybepause
    exit /b 1
)

echo.
echo ===================================================
echo DONE!
echo ===================================================
echo.
echo Portable Version: bin\Publish\win-x64\
echo Installer Output: bin\Installer\
echo.
call :maybepause
exit /b 0

:maybepause
if defined CI exit /b 0
if defined NOPAUSE exit /b 0
pause
exit /b 0
