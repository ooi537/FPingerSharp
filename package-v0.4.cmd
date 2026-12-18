@echo off
setlocal
cd /d "D:\aicode\FPingerSharp"
if exist "package-result.txt" del /q "package-result.txt"
"C:\Program Files\PowerShell\7\pwsh.exe" -NoProfile -ExecutionPolicy Bypass -File "D:\aicode\FPingerSharp\package-v0.4.ps1" > "D:\aicode\FPingerSharp\package-console.txt" 2>&1
if errorlevel 1 exit /b 1
exit /b 0
