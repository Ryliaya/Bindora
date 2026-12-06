@echo off
REM Builds Bindora.exe and then Bindora-Setup-x.x.exe (saved in your Downloads folder).
cd /d "%~dp0"
call ci.bat
findstr /c:"EXITCODE=0" build_log.txt >nul || (type build_log.txt & echo. & echo Program build failed. & pause & exit /b 1)
set "ISCC=%LOCALAPPDATA%\Programs\Inno Setup 7\ISCC.exe"
if not exist "%ISCC%" set "ISCC=%ProgramFiles(x86)%\Inno Setup 7\ISCC.exe"
if not exist "%ISCC%" set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if not exist "%ISCC%" set "ISCC=%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe"
if not exist "%ISCC%" (echo Inno Setup was not found.>installer_log.txt & echo Inno Setup was not found. & pause & exit /b 1)
"%ISCC%" /Q Bindora.iss > installer_log.txt 2>&1
>>installer_log.txt echo EXITCODE=%ERRORLEVEL%
