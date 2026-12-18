@echo off
setlocal
cd /d "D:\aicode\FPingerSharp"
if exist "build-output.txt" del /q "build-output.txt"
if exist "selftest-console.txt" del /q "selftest-console.txt"
if exist "release\selftest-result.txt" del /q "release\selftest-result.txt"
if exist "release\ui-smoke-result.txt" del /q "release\ui-smoke-result.txt"
"C:\Program Files\PowerShell\7\pwsh.exe" -NoProfile -ExecutionPolicy Bypass -File "D:\aicode\FPingerSharp\build.ps1" > "D:\aicode\FPingerSharp\build-output.txt" 2>&1
if errorlevel 1 exit /b 1
"C:\Program Files\PowerShell\7\pwsh.exe" -NoProfile -Command "$p = Start-Process -FilePath 'D:\aicode\FPingerSharp\release\FPingerSharp.exe' -ArgumentList '--self-test' -Wait -PassThru; exit $p.ExitCode" > "D:\aicode\FPingerSharp\selftest-console.txt" 2>&1
if errorlevel 1 exit /b 2
"C:\Program Files\PowerShell\7\pwsh.exe" -NoProfile -Command "if (-not (Select-String -LiteralPath 'D:\aicode\FPingerSharp\release\selftest-result.txt' -Pattern 'SELFTEST OK' -SimpleMatch -Quiet)) { exit 1 }"
if errorlevel 1 exit /b 2
"C:\Program Files\PowerShell\7\pwsh.exe" -NoProfile -Command "$p = Start-Process -FilePath 'D:\aicode\FPingerSharp\release\FPingerSharp.exe' -ArgumentList '--ui-smoke' -Wait -PassThru; exit $p.ExitCode"
if errorlevel 1 exit /b 3
"C:\Program Files\PowerShell\7\pwsh.exe" -NoProfile -Command "if (-not (Select-String -LiteralPath 'D:\aicode\FPingerSharp\release\ui-smoke-result.txt' -Pattern 'UI SMOKE OK' -SimpleMatch -Quiet)) { exit 1 }"
if errorlevel 1 exit /b 3
exit /b 0
