@echo off
setlocal
cd /d "%~dp0"
dotnet --version || goto error
dotnet restore HucDoc.sln || goto error
dotnet build HucDoc.sln -c Release --no-restore || goto error
echo.
echo Build succeeded. Open HucDoc\bin\Release\net8.0-windows\HucDoc.exe
pause
exit /b 0
:error
echo Build failed. Review the error above and send it to the developer.
pause
exit /b 1
