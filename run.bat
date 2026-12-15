@echo off
cd /d "%~dp0"
if exist "publish\GrcBmsViewer.exe" (
    start "" "publish\GrcBmsViewer.exe"
) else if exist "bin\Release\net10.0\GrcBmsViewer.exe" (
    start "" "bin\Release\net10.0\GrcBmsViewer.exe"
) else (
    dotnet run --project "GrcBmsViewer.csproj" -c Release
)
