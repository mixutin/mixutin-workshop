@echo off
rem Uses Visual Studio 2022 when it's there, like the published version. Otherwise the newest one.
set "W=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
for /f "usebackq delims=" %%i in (`"%W%" -latest -products * -property installationPath`) do set "VS=%%i"
for /f "usebackq delims=" %%i in (`^""%W%" -latest -products * -version "[17,18)" -property installationPath^"`) do set "VS=%%i"
call "%VS%\VC\Auxiliary\Build\vcvarsall.bat" x64 >nul || exit /b 1
cd /d "%~dp0"
if not exist build mkdir build
cl /nologo /LD /MT /O2 /W3 /GS- /D_CRT_SECURE_NO_WARNINGS /Fobuild\ /Febuild\dinput8.dll src\*.c /link /DEF:src\dinput8.def user32.lib winmm.lib dxguid.lib
