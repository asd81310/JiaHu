@echo off
chcp 65001 >nul
setlocal

set "ROOT=%~dp0"
set "CLIENT_DIR=%ROOT%client\Game.Client"
set "CSPROJ=%CLIENT_DIR%\Game.Client.csproj"
set "GODOT_EXE=%LOCALAPPDATA%\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64.exe"

if not exist "%GODOT_EXE%" (
    for /f "delims=" %%I in ('where Godot_v4.8-stable_mono_win64.exe 2^>nul') do set "GODOT_EXE=%%I"
)

if not exist "%GODOT_EXE%" (
    echo [錯誤] 找不到 Godot_v4.8-stable_mono_win64.exe，請確認已安裝 Godot 4.8 .NET 版。
    pause
    exit /b 1
)

echo [1/2] 建置 JiaHu Game.Client ...
dotnet build "%CSPROJ%" --nologo -v minimal
if errorlevel 1 (
    echo.
    echo [錯誤] 建置失敗，請查看上方訊息。
    pause
    exit /b 1
)

echo [2/2] 啟動 Spike 01 演武雛型 ...
start "" "%GODOT_EXE%" --path "%CLIENT_DIR%"
exit /b 0
