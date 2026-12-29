@echo off
rem Recompile ConsoClaude.exe avec le compilateur C# fourni avec Windows.
cd /d "%~dp0"
set NET=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319
"%NET%\csc.exe" /nologo /target:winexe /win32icon:ConsoClaude.ico /codepage:65001 /out:ConsoClaude.exe /lib:"%NET%\WPF" /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll ConsoClaude.cs
