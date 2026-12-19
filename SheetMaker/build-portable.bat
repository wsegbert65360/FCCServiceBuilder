@echo off
setlocal
cd /d "%~dp0"
REM Builds one portable FCCSheetMaker.exe (no install, no .NET needed on the PC) into bin\Portable.
dotnet test FCCSheetMaker.sln -c Release
if errorlevel 1 (
    echo [ERROR] Tests failed. Nothing was built.
    if not defined NOPAUSE pause
    exit /b 1
)
dotnet publish src\SheetMaker\SheetMaker.csproj -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true ^
  -p:DebugType=none -p:DebugSymbols=false -o bin\Portable
if errorlevel 1 (
    echo [ERROR] Publish failed.
    if not defined NOPAUSE pause
    exit /b 1
)
echo.
echo Done: bin\Portable\FCCSheetMaker.exe
if not defined NOPAUSE pause
