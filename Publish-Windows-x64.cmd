@echo off
setlocal
cd /d "%~dp0"
dotnet publish HucDoc\HucDoc.csproj -c Release -r win-x64 --self-contained false -o "%~dp0Publish\win-x64" || goto error
echo Publish succeeded. Copy the whole Publish\win-x64 folder to each client.
pause
exit /b 0
:error
echo Publish failed.
pause
exit /b 1
