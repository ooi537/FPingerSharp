@echo off
setlocal
cd /d "D:\aicode\FPingerSharp"
if exist "package-audit-result.txt" del /q "package-audit-result.txt"
"C:\Program Files\PowerShell\7\pwsh.exe" -NoProfile -ExecutionPolicy Bypass -File "D:\aicode\FPingerSharp\audit-package.ps1" > "D:\aicode\FPingerSharp\package-audit-console.txt" 2>&1
if errorlevel 1 exit /b 1
exit /b 0
