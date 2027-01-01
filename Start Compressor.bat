@echo off
setlocal
cd /d "%~dp0"
if exist "publish\CGVideoCompressor.exe" (
  start "" "publish\CGVideoCompressor.exe"
  exit /b 0
)
echo The application has not been published yet.
echo Run "Build Release.bat" first with the .NET 10 SDK installed.
pause
