@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "FLAGS=/nologo /optimize+ /platform:x64 /r:Microsoft.CSharp.dll /r:System.Net.Http.dll /r:System.Runtime.Serialization.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /codepage:65001"
"%CSC%" %FLAGS% /win32manifest:src\asInvoker.manifest /win32icon:assets\aurelia.ico /target:winexe /out:AureliaSetup.exe src\*.cs
if errorlevel 1 exit /b 1
echo Built AureliaSetup.exe
if /i not "%~1"=="test" exit /b 0
"%CSC%" %FLAGS% /win32icon:assets\aurelia.ico /target:exe /main:Aurelia.Test /out:Test.exe src\*.cs tests\*.cs
if errorlevel 1 exit /b 1
Test.exe
exit /b %errorlevel%
