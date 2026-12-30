@echo off
rem Cierra el panel (junto al reloj: Salir) antes de compilar.
cd /d "%~dp0fuente"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" -nologo -target:winexe -platform:x64 -optimize -codepage:65001 -win32icon:mezcladora.ico -out:"..\Consola Viva.exe" Mezcladora.cs Demucs.cs Marca.cs
pause
