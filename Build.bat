@echo off
REM Builds Bindora.exe using the C# compiler that ships with Windows (.NET Framework 4).
REM No downloads or installs needed.
setlocal
cd /d "%~dp0"

if not exist "src\MainForm.cs" (
  echo Can't find the "src" folder next to Build.bat.
  echo Make sure you unzipped the whole Bindora folder and are running Build.bat from inside it.
  pause
  exit /b 1
)

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo Could not find the .NET Framework 4 compiler.
  echo Turn on ".NET Framework 4.8 Advanced Services" in "Turn Windows features on or off", then run this again.
  pause
  exit /b 1
)

:checkrunning
tasklist /FI "IMAGENAME eq Bindora.exe" 2>nul | find /I "Bindora.exe" >nul
if not errorlevel 1 (
  echo.
  echo Bindora is still open, so the new version can't replace it.
  echo Save your macro, close Bindora, then press any key here.
  pause >nul
  goto checkrunning
)

if exist "Bindora.exe" del /f /q "Bindora.exe"
if exist "Bindora.exe" (
  echo Could not delete the old Bindora.exe. Close it and try again.
  pause
  exit /b 1
)

set "ICON="
if exist "Bindora.ico" set "ICON=/win32icon:Bindora.ico"

echo Building Bindora.exe ...
"%CSC%" /nologo /target:winexe /optimize+ /platform:anycpu /out:Bindora.exe %ICON% ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
  src\*.cs > build_log.txt 2>&1

if errorlevel 1 goto failed
if not exist "Bindora.exe" goto failed

echo.
echo Done! The new Bindora.exe is ready (the title bar says "Bindora 1.2").
echo Starting it now...
start "" "%~dp0Bindora.exe"
endlocal
exit /b 0

:failed
type build_log.txt
echo.
echo BUILD FAILED. The errors are listed above and saved in build_log.txt.
echo Please send me the contents of build_log.txt.
pause
exit /b 1
