@echo off
rem Puts the three strengths from presets\ where publish.mjs looks for them. The normal one goes to the path it has in the game.
cd /d "%~dp0"
if exist build rmdir /s /q build
robocopy presets\normal build\LocalMods /e /njh /njs /ndl /nfl >nul
if errorlevel 8 exit /b 1
for %%v in (light big) do (
  robocopy presets\%%v build\variants\%%v\LocalMods /e /njh /njs /ndl /nfl >nul
  if errorlevel 8 exit /b 1
)
exit /b 0
