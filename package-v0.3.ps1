param(
    [string]$OutputRoot = 'D:\aicode'
)

$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
$release = Join-Path $projectRoot 'release'
$exe = Join-Path $release 'FPingerSharp.exe'
if (-not (Test-Path -LiteralPath $exe)) { throw "找不到已编译程序：$exe" }
if (-not (Test-Path -LiteralPath $OutputRoot)) { throw "找不到输出目录：$OutputRoot" }

$packageRoot = Join-Path $projectRoot 'package'
$stage = Join-Path $packageRoot 'FPingerSharp'
if (Test-Path -LiteralPath $packageRoot) { Remove-Item -LiteralPath $packageRoot -Recurse -Force }
New-Item -ItemType Directory -Path $stage -Force > $null

Copy-Item -LiteralPath (Join-Path $projectRoot 'README.md') -Destination (Join-Path $release 'README.md') -Force
$runtimeFiles = @('FPingerSharp.exe', 'FPingerSharp.exe.config', 'app.ico', 'FPinger.ini', 'README.md')
foreach ($name in $runtimeFiles) {
    Copy-Item -LiteralPath (Join-Path $release $name) -Destination (Join-Path $stage $name)
}
$runtimeDirectories = @('Maps', 'Images', 'Sounds', 'Inventory')
foreach ($name in $runtimeDirectories) {
    Copy-Item -LiteralPath (Join-Path $release $name) -Destination (Join-Path $stage $name) -Recurse
}

$runtimeZip = Join-Path $OutputRoot 'FPingerSharp_v0.3.1_Windows.zip'
$sourceZip = Join-Path $OutputRoot 'FPingerSharp_v0.3.1_Source.zip'
$hashFile = Join-Path $OutputRoot 'FPingerSharp_v0.3.1_SHA256.txt'
foreach ($file in @($runtimeZip, $sourceZip, $hashFile)) {
    if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file -Force }
}

Compress-Archive -LiteralPath $stage -DestinationPath $runtimeZip -CompressionLevel Optimal
$sourceItems = @(
    (Join-Path $projectRoot 'src'),
    (Join-Path $projectRoot 'modern-icons'),
    (Join-Path $projectRoot 'build.ps1'),
    (Join-Path $projectRoot 'verify.cmd'),
    (Join-Path $projectRoot 'package-v0.3.ps1'),
    (Join-Path $projectRoot 'package-v0.3.cmd'),
    (Join-Path $projectRoot 'README.md')
)
Compress-Archive -LiteralPath $sourceItems -DestinationPath $sourceZip -CompressionLevel Optimal

$runtimeHash = (Get-FileHash -LiteralPath $runtimeZip -Algorithm SHA256).Hash
$sourceHash = (Get-FileHash -LiteralPath $sourceZip -Algorithm SHA256).Hash
$runtimeCount = (Get-ChildItem -LiteralPath $stage -Recurse -File).Count
$sourceCount = ($sourceItems | ForEach-Object {
    if (Test-Path -LiteralPath $_ -PathType Container) { (Get-ChildItem -LiteralPath $_ -Recurse -File).Count } else { 1 }
} | Measure-Object -Sum).Sum
$version = (Get-Item -LiteralPath $exe).VersionInfo.FileVersion
$modernCount = (Get-ChildItem -LiteralPath (Join-Path $stage 'Images\Modern') -Filter '*.png' -File).Count
if ($version -ne '0.3.1.0') { throw "程序版本不正确：$version" }
if ($modernCount -ne 15) { throw "现代图标数量不正确：$modernCount" }

$result = @(
    "VERSION=$version",
    "RUNTIME_ZIP=$runtimeZip",
    "RUNTIME_BYTES=$((Get-Item -LiteralPath $runtimeZip).Length)",
    "RUNTIME_FILES=$runtimeCount",
    "RUNTIME_SHA256=$runtimeHash",
    "SOURCE_ZIP=$sourceZip",
    "SOURCE_BYTES=$((Get-Item -LiteralPath $sourceZip).Length)",
    "SOURCE_FILES=$sourceCount",
    "SOURCE_SHA256=$sourceHash",
    "MODERN_ICONS=$modernCount",
    'PACKAGE OK'
)
$result | Set-Content -LiteralPath (Join-Path $projectRoot 'package-result.txt') -Encoding UTF8
@(
    "FPingerSharp_v0.3.1_Windows.zip  $runtimeHash",
    "FPingerSharp_v0.3.1_Source.zip  $sourceHash"
) | Set-Content -LiteralPath $hashFile -Encoding ASCII
$result | Write-Output
