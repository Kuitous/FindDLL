@echo off
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /optimize+ /out:FindDll.exe FindDll.cs
if errorlevel 1 exit /b 1
start "" /wait FindDll.exe --test
if errorlevel 1 exit /b 1
echo Build and self-test passed.
