@echo off
setlocal

set "ROOT=%~dp0"
set "CLIENT_DIR=%ROOT%client\Game.Client"
set "CSPROJ=%CLIENT_DIR%\Game.Client.csproj"
set "GODOT_DIR=%LOCALAPPDATA%\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.8-stable_mono_win64"
set "GODOT_EXE=%GODOT_DIR%\Godot_v4.8-stable_mono_win64_console.exe"

if not exist "%GODOT_EXE%" set "GODOT_EXE=%GODOT_DIR%\Godot_v4.8-stable_mono_win64.exe"
if not exist "%GODOT_EXE%" (
    for /f "delims=" %%I in ('where Godot_v4.8-stable_mono_win64_console.exe 2^>nul') do set "GODOT_EXE=%%I"
)
if not exist "%GODOT_EXE%" (
    for /f "delims=" %%I in ('where Godot_v4.8-stable_mono_win64.exe 2^>nul') do set "GODOT_EXE=%%I"
)

if not exist "%GODOT_EXE%" (
    echo [ERROR] Godot 4.8 Mono executable not found.
    pause
    exit /b 1
)

echo [1/2] Building JiaHu Game.Client...
dotnet build "%CSPROJ%" --nologo -v minimal
if errorlevel 1 (
    echo.
    echo [ERROR] Build failed. See error message above.
    pause
    exit /b 1
)

echo [2/2] Launching JiaHu Full Prototype (Slices 0-4)...
"%GODOT_EXE%" --path "%CLIENT_DIR%" %*
set "EXIT_CODE=%ERRORLEVEL%"
if not "%EXIT_CODE%"=="0" (
    echo.
    echo [ERROR] Godot exited with code %EXIT_CODE%.
    pause
    exit /b %EXIT_CODE%
)
exit /b 0
