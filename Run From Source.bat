@echo off
setlocal
cd /d "%~dp0"
dotnet run --project "src\CGVideoCompressor\CGVideoCompressor.csproj"
if errorlevel 1 pause
