@echo off
setlocal EnableExtensions
cd /d "%~dp0"

set "BROWSER_DIR=%TEMP%\HTMLInstaller-Browser-%RANDOM%-%RANDOM%"
set "RUNTIME_DIR=%TEMP%\HTMLInstaller-Runtime-%RANDOM%-%RANDOM%"

 echo ============================================================
 echo HTML Installer 1.0.0 - Browser + Runtime
 echo One source tree, two compressed EXEs
 echo ============================================================
 echo.

if not exist "%CD%\src\HtmlInstaller.Windows\GlobalUsings.cs" (
  echo ERROR: GlobalUsings marker is missing. You may be running an older extracted folder.
  goto :build_failed
)
findstr /C:"global using System.IO;" "%CD%\src\HtmlInstaller.Windows\GlobalUsings.cs" >nul
if errorlevel 1 (
  echo ERROR: System.IO global using is missing.
  goto :build_failed
)

where dotnet >nul 2>nul
if errorlevel 1 (
  echo ERROR: .NET 10 SDK was not found.
  echo Install the .NET 10 SDK and run this file again.
  goto :build_failed
)

powershell -NoProfile -ExecutionPolicy Bypass -File "%CD%\tools\validate-source.ps1"
if errorlevel 1 goto :build_failed

powershell -NoProfile -ExecutionPolicy Bypass -File "%CD%\tools\prepare-webview2.ps1" -Destination "%CD%\vendor\WebView2\MicrosoftEdgeWebView2RuntimeInstallerX64.exe"
if errorlevel 1 goto :build_failed

if exist "%CD%\release" rmdir /s /q "%CD%\release"
mkdir "%CD%\release"
if exist "%BROWSER_DIR%" rmdir /s /q "%BROWSER_DIR%"
if exist "%RUNTIME_DIR%" rmdir /s /q "%RUNTIME_DIR%"
mkdir "%BROWSER_DIR%"
mkdir "%RUNTIME_DIR%"

 echo.
 echo [1/2] Publishing Browser...
dotnet publish "%CD%\src\HtmlInstaller.Browser\HtmlInstaller.Browser.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishTrimmed=false -p:DebugType=None -p:DebugSymbols=false -o "%BROWSER_DIR%"
if errorlevel 1 goto :build_failed
if not exist "%BROWSER_DIR%\HTML-Installer-Browser.exe" (
  echo ERROR: Browser EXE was not produced.
  goto :build_failed
)
copy /y "%BROWSER_DIR%\HTML-Installer-Browser.exe" "%CD%\release\HTML-Installer-Browser.exe" >nul

 echo.
 echo [2/2] Publishing Runtime...
dotnet publish "%CD%\src\HtmlInstaller.Runtime\HtmlInstaller.Runtime.csproj" -c Release -r win-x64 --self-contained true -p:SkipWebView2OfflinePrepare=true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishTrimmed=false -p:DebugType=None -p:DebugSymbols=false -o "%RUNTIME_DIR%"
if errorlevel 1 goto :build_failed
if not exist "%RUNTIME_DIR%\HTML-Installer-Runtime.exe" (
  echo ERROR: Runtime EXE was not produced.
  goto :build_failed
)
copy /y "%RUNTIME_DIR%\HTML-Installer-Runtime.exe" "%CD%\release\HTML-Installer-Runtime.exe" >nul

rmdir /s /q "%BROWSER_DIR%" >nul 2>nul
rmdir /s /q "%RUNTIME_DIR%" >nul 2>nul

 echo.
 echo ============================================================
 echo DONE - version 1.0.0
 echo Only these distribution files were produced:
 echo   release\HTML-Installer-Browser.exe
 echo   release\HTML-Installer-Runtime.exe
 echo ============================================================
if /I not "%CI%"=="true" start "" "%CD%\release"
exit /b 0

:build_failed
if exist "%BROWSER_DIR%" rmdir /s /q "%BROWSER_DIR%" >nul 2>nul
if exist "%RUNTIME_DIR%" rmdir /s /q "%RUNTIME_DIR%" >nul 2>nul
 echo.
 echo ============================================================
 echo BUILD FAILED - no complete release was produced.
 echo Read the error lines above.
 echo ============================================================
if /I not "%CI%"=="true" pause
exit /b 1
