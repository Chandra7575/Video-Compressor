@echo off
setlocal
cd /d "%~dp0"
where dotnet >nul 2>nul
if errorlevel 1 (
  echo .NET 10 SDK was not found.
  echo Install the .NET 10 SDK, then run this file again.
  pause
  exit /b 1
)
echo Publishing CG Video Compressor for Windows x64...
dotnet publish "src\CGVideoCompressor\CGVideoCompressor.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o "publish"
if errorlevel 1 (
  echo.
  echo Publish failed. Review the errors above.
  pause
  exit /b 1
)
echo.
echo Build complete: publish\CGVideoCompressor.exe
echo FFmpeg and FFprobe can be installed on first launch using Manage FFmpeg, or supplied manually.
pause
