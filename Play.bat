@echo off
rem Helmet Hustle launcher: double-click to play the local Windows build.
rem The build itself is not in Git. Create or refresh it in Unity with
rem "Helmet Hustle > Build and Play Windows".
chcp 65001 >nul
cd /d "%~dp0"
set "EXE=Builds\Windows\HelmetHustle.exe"

if not exist "%EXE%" (
    echo Chưa có bản build: %EXE%
    echo Mở project trong Unity, chọn menu  Helmet Hustle ^> Build and Play Windows
    echo Lần sau chỉ cần nhấn đúp Play.bat.
    pause
    exit /b 1
)

rem Warn when the build is older than the last pulled commit.
powershell -NoProfile -Command "$built = (Get-Item '%EXE%').LastWriteTimeUtc; $commit = git log -1 --format=%%cI 2>$null; if ($commit -and ([datetimeoffset]::Parse($commit).UtcDateTime -gt $built)) { exit 2 }"
if errorlevel 2 (
    echo Bản build cũ hơn code vừa pull. Nên build lại: Unity ^> Helmet Hustle ^> Build and Play Windows
    echo Vẫn mở bản build hiện tại sau 5 giây...
    ping -n 6 127.0.0.1 >nul
)

start "" "%EXE%"
