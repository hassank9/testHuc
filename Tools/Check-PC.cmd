@echo off
echo ==== .NET SDKs ====
dotnet --list-sdks
echo ==== .NET runtimes ====
dotnet --list-runtimes
echo ==== SQL Server services (local) ====
sc query state= all | findstr /i "MSSQL SQLSERVERAGENT"
echo ==== Visual Studio ====
if exist "%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" "%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -all -products * -format table
pause
