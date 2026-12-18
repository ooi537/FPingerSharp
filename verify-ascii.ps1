$ErrorActionPreference = 'Stop'
Set-Location 'D:\aicode\FPingerSharp'

# Build
& powershell -ExecutionPolicy Bypass -File 'D:\aicode\FPingerSharp\build-ascii.ps1'
if ($LASTEXITCODE -ne 0) { Write-Output 'BUILD FAILED'; exit 1 }

# Self-test
$p = Start-Process -FilePath 'D:\aicode\FPingerSharp\release\FPingerSharp.exe' -ArgumentList '--self-test' -Wait -PassThru
if ($p.ExitCode -ne 0) { Write-Output 'SELFTEST FAILED'; exit 2 }
$selftest = Get-Content 'D:\aicode\FPingerSharp\release\selftest-result.txt' -Raw
if ($selftest -notmatch 'SELFTEST OK') { Write-Output 'SELFTEST RESULT MISSING'; exit 2 }

# UI smoke
$p = Start-Process -FilePath 'D:\aicode\FPingerSharp\release\FPingerSharp.exe' -ArgumentList '--ui-smoke' -Wait -PassThru
if ($p.ExitCode -ne 0) { Write-Output 'UI SMOKE FAILED'; exit 3 }
$uiSmoke = Get-Content 'D:\aicode\FPingerSharp\release\ui-smoke-result.txt' -Raw
if ($uiSmoke -notmatch 'UI SMOKE OK') { Write-Output 'UI SMOKE RESULT MISSING'; exit 3 }

Write-Output 'ALL CHECKS PASSED'
