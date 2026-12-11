@echo off
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
"%CSC%" /nologo /codepage:65001 /target:winexe /unsafe /optimize+ /platform:x64 /out:Pufulet.exe /win32icon:src\pufulet.ico /win32manifest:src\app.manifest /resource:src\atlas.png,atlas.png /resource:src\atlas.txt,atlas.txt /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll src\*.cs
