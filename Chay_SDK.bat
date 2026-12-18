@echo off
cd /d "%~dp0"
dotnet run --project Music.csproj
set "mp3_exit=%errorlevel%"
if not "%mp3_exit%"=="0" pause
exit /b %mp3_exit%
