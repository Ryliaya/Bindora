@echo off
REM Quiet build used while developing: compiles Bindora.exe and writes the result to build_log.txt.
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
"%CSC%" /nologo /target:winexe /optimize+ /platform:anycpu /out:Bindora.exe /win32icon:Bindora.ico /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll src\*.cs > build_log.txt 2>&1
>>build_log.txt echo EXITCODE=%ERRORLEVEL%
