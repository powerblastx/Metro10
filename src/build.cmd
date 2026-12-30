@echo off
rem Rebuilds Metro10ExplorerPatcher.exe on Windows using the .NET Framework C# compiler.
rem Run from this folder. Requires .NET Framework 4.x (built into Windows 10).
setlocal
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
"%CSC%" /nologo /target:winexe /platform:x64 ^
  /win32manifest:src\app.manifest ^
  /reference:System.Windows.Forms.dll /reference:System.Drawing.dll ^
  /resource:patch-explorer81.ps1,patch.ps1 ^
  /resource:prepare-start81.ps1,prepare.ps1 ^
  /out:Metro10ExplorerPatcher.exe ^
  src\Program.cs
if errorlevel 1 ( echo. & echo Build FAILED. & pause ) else ( echo. & echo Built Metro10ExplorerPatcher.exe & pause )
endlocal
