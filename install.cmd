@echo off
setlocal
title Hotline Miami 2 - Chinese Patch - install
set "HM2_SOURCE=%~dp0"
set "HM2_TARGET=%~1"
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -STA -Command "$ErrorActionPreference='Stop'; try { $src=[IO.File]::ReadAllText((Join-Path $env:HM2_SOURCE 'HM2.cs')); Add-Type -TypeDefinition $src -ReferencedAssemblies System.Windows.Forms,System.Core,System; [HM2]::Run($env:HM2_SOURCE,'install',$env:HM2_TARGET) } catch { Write-Host $_.Exception.GetBaseException().Message -ForegroundColor Red; exit 1 }"
set "result=%errorlevel%"
if "%~1"=="" pause
exit /b %result%
