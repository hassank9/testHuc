@echo off
setlocal
cd /d "%~dp0"
dotnet restore HucDoc.sln || goto fail
dotnet build HucDoc.sln -c Release --no-restore || goto fail
dotnet run --project Tools\RegressionTests\RegressionTests.csproj -c Release || goto fail
dotnet run --project Tools\PolicyTests\PolicyTests.csproj -c Release || goto fail
dotnet run --project Tools\SmokeTests\SmokeTests.csproj -c Release || goto fail
echo.
echo Smoke checks passed. Continue with SQL and Word integration acceptance tests.
pause
exit /b 0
:fail
echo Build or smoke tests failed.
pause
exit /b 1
