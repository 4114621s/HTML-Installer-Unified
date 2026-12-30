@echo off
setlocal EnableExtensions
cd /d "%~dp0"

set "PUBLISH_DIR=%TEMP%\HTMLInstaller-Runtime-%RANDOM%-%RANDOM%"

 echo ============================================================
 echo HTML Installer 1.0.1 - Runtime only
 echo Output: release\HTML-Installer-Runtime.exe
 echo ============================================================
 echo.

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
if exist "%PUBLISH_DIR%" rmdir /s /q "%PUBLISH_DIR%"
mkdir "%PUBLISH_DIR%"

 echo Publishing Runtime...
dotnet publish "%CD%\src\HtmlInstaller.Runtime\HtmlInstaller.Runtime.csproj" -c Release -r win-x64 --self-contained true -p:SkipWebView2OfflinePrepare=true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishTrimmed=false -p:DebugType=None -p:DebugSymbols=false -o "%PUBLISH_DIR%"
if errorlevel 1 goto :build_failed

if not exist "%PUBLISH_DIR%\HTML-Installer-Runtime.exe" (
  echo ERROR: Runtime EXE was not produced.
  goto :build_failed
)

copy /y "%PUBLISH_DIR%\HTML-Installer-Runtime.exe" "%CD%\release\HTML-Installer-Runtime.exe" >nul
rmdir /s /q "%PUBLISH_DIR%" >nul 2>nul

 echo.
 echo ============================================================
 echo DONE
 echo Only this distribution file was produced:
 echo   release\HTML-Installer-Runtime.exe
 echo ============================================================
if /I not "%CI%"=="true" start "" "%CD%\release"
exit /b 0

:build_failed
if exist "%PUBLISH_DIR%" rmdir /s /q "%PUBLISH_DIR%" >nul 2>nul
 echo.
 echo ============================================================
 echo BUILD FAILED - no release EXE was produced.
 echo Read the error lines above.
 echo ============================================================
if /I not "%CI%"=="true" pause
exit /b 1
