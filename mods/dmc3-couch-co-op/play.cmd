@echo off
rem Starts this copy of DMC3 directly. Steam has to be running. Without the two lines below, the game would
rem hand over to Steam, which then starts the newer version that the co-op can't use.
cd /d "%~dp0"
if not exist dmc3.exe echo Put this file next to dmc3.exe.& pause & exit /b 1
set SteamAppId=631510
set SteamGameId=631510
start "" dmc3.exe
