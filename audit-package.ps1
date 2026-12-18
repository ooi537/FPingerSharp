$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
$runtimeZip = 'D:\aicode\FPingerSharp_v0.4_Windows.zip'
$sourceZip = 'D:\aicode\FPingerSharp_v0.4_Source.zip'
$testRoot = Join-Path $projectRoot 'package-test'
if (Test-Path -LiteralPath $testRoot) { Remove-Item -LiteralPath $testRoot -Recurse -Force }
New-Item -ItemType Directory -Path $testRoot -Force > $null
Expand-Archive -LiteralPath $runtimeZip -DestinationPath $testRoot
$exe = Join-Path $testRoot 'FPingerSharp\FPingerSharp.exe'
if (-not (Test-Path -LiteralPath $exe)) { throw '运行包缺少主程序' }
$self = Start-Process -FilePath $exe -ArgumentList '--self-test' -Wait -PassThru
if ($self.ExitCode -ne 0) { throw "解压副本自测失败：$($self.ExitCode)" }
$smoke = Start-Process -FilePath $exe -ArgumentList '--ui-smoke' -Wait -PassThru
if ($smoke.ExitCode -ne 0) { throw "解压副本 UI 自测失败：$($smoke.ExitCode)" }
$selfTest = Get-Content -LiteralPath (Join-Path $testRoot 'FPingerSharp\selftest-result.txt') -Raw
$uiTest = Get-Content -LiteralPath (Join-Path $testRoot 'FPingerSharp\ui-smoke-result.txt') -Raw
if ($selfTest -notmatch 'SELFTEST OK') { throw '解压副本未写入 SELFTEST OK' }
if ($uiTest -notmatch 'UI SMOKE OK') { throw '解压副本未写入 UI SMOKE OK' }

Add-Type -AssemblyName System.IO.Compression.FileSystem
$runtime = [IO.Compression.ZipFile]::OpenRead($runtimeZip)
try { $runtimeNames = @($runtime.Entries | ForEach-Object { $_.FullName }) } finally { $runtime.Dispose() }
$source = [IO.Compression.ZipFile]::OpenRead($sourceZip)
try { $sourceNames = @($source.Entries | ForEach-Object { $_.FullName }) } finally { $source.Dispose() }
$requiredRuntime = @('FPingerSharp/FPingerSharp.exe', 'FPingerSharp/FPingerSharp.exe.config', 'FPingerSharp/README.md', 'FPingerSharp/Maps/Demo.map')
$requiredSource = @(
    'src/History.cs', 'src/UiHelpers.cs', 'src/MapControl.cs', 'src/MainForm.cs',
    'src/MainForm.Advanced.cs', 'src/MapEditing.cs', 'src/ObjectDialogs.cs',
    'src/NetworkScanner.cs', 'src/ExternalCommands.cs', 'src/MapPrinting.cs',
    'src/Monitoring.cs', 'src/Services.cs', 'src/Models.cs', 'src/LegacyFormat.cs',
    'src/app.config', 'src/app.manifest',
    'modern-icons/NetworkMonitor.png', 'build.ps1', 'verify.cmd',
    'package-v0.4.ps1', 'package-v0.4.cmd', 'README.md'
)
foreach ($name in $requiredRuntime) { if ($runtimeNames -notcontains $name) { throw "运行包缺少：$name" } }
foreach ($name in $requiredSource) { if ($sourceNames -notcontains $name) { throw "源码包缺少：$name" } }
$forbidden = @($runtimeNames | Where-Object { $_ -match 'selftest-result|ui-smoke-result|modern-preview|startup-error|FPinger\.exe$|\.dll$' })
if ($forbidden.Count -gt 0) { throw "运行包含有内部或旧版文件：$($forbidden -join ', ')" }
$modernCount = @($runtimeNames | Where-Object { $_ -like 'FPingerSharp/Images/Modern/*.png' }).Count
if ($modernCount -ne 15) { throw "运行包现代图标数量错误：$modernCount" }
$sourceModernCount = @($sourceNames | Where-Object { $_ -like 'modern-icons/*.png' }).Count
if ($sourceModernCount -ne 15) { throw "源码包现代图标数量错误：$sourceModernCount" }
$lines = @(
    'PASS 运行 ZIP 解压副本核心自测',
    'PASS 运行 ZIP 解压副本 UI 启动自测',
    "PASS 运行包必需文件与清洁性（$($runtimeNames.Count) 个 ZIP 条目）",
    "PASS 源码包完整源码和构建脚本（$($sourceNames.Count) 个 ZIP 条目）",
    'PASS 运行包和源码包各含 15 个现代 PNG',
    'PACKAGE AUDIT OK'
)
$lines | Set-Content -LiteralPath (Join-Path $projectRoot 'package-audit-result.txt') -Encoding UTF8
$lines | Write-Output
