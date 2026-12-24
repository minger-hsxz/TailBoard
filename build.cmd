@echo off
setlocal
cd /d "%~dp0"
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" exit /b 2
if not exist bin mkdir bin
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /out:bin\TailBoard.exe TailBoard.cs
if errorlevel 1 exit /b 1
if /i not "%~1"=="test" exit /b 0
"%CSC%" /nologo /main:Tests /out:bin\Tests.exe TailBoard.cs Tests.cs
if errorlevel 1 exit /b 1
bin\Tests.exe
exit /b %errorlevel%
