param(
    [string]$LegacyRoot = 'D:\aicode\FPinger',
    [string]$OutputDirectory = ''
)

$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) { $OutputDirectory = Join-Path $projectRoot 'release' }
$sourceDirectory = Join-Path $projectRoot 'src'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) { $csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path -LiteralPath $csc)) { throw 'csc.exe not found' }
if (-not (Test-Path -LiteralPath $LegacyRoot)) { throw "Legacy root not found: $LegacyRoot" }

if (Test-Path -LiteralPath $OutputDirectory) { Remove-Item -LiteralPath $OutputDirectory -Recurse -Force }
New-Item -ItemType Directory -Path $OutputDirectory -Force > $null
New-Item -ItemType Directory -Path (Join-Path $OutputDirectory 'Maps') -Force > $null
New-Item -ItemType Directory -Path (Join-Path $OutputDirectory 'Inventory') -Force > $null

Copy-Item -LiteralPath (Join-Path $LegacyRoot 'Images') -Destination $OutputDirectory -Recurse
New-Item -ItemType Directory -Path (Join-Path $OutputDirectory 'Images\Modern') -Force > $null
Copy-Item -Path (Join-Path $projectRoot 'modern-icons\*.png') -Destination (Join-Path $OutputDirectory 'Images\Modern')
New-Item -ItemType Directory -Path (Join-Path $OutputDirectory 'Images\Custom') -Force > $null
Copy-Item -LiteralPath (Join-Path $LegacyRoot 'Sounds') -Destination $OutputDirectory -Recurse
Copy-Item -LiteralPath (Join-Path $LegacyRoot 'Maps\Demo.map') -Destination (Join-Path $OutputDirectory 'Maps\Demo.map')
Copy-Item -LiteralPath (Join-Path $LegacyRoot 'FPinger.ini') -Destination (Join-Path $OutputDirectory 'FPinger.ini')
Copy-Item -LiteralPath (Join-Path $sourceDirectory 'app.config') -Destination (Join-Path $OutputDirectory 'FPingerSharp.exe.config')

Add-Type -AssemblyName System.Drawing
$iconPath = Join-Path $OutputDirectory 'app.ico'
$sourceImage = [Drawing.Image]::FromFile((Join-Path $projectRoot 'modern-icons\NetworkMonitor.png'))
try {
    $bitmap = New-Object Drawing.Bitmap 32,32
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $graphics.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::HighQuality
        $graphics.DrawImage($sourceImage, 0, 0, 32, 32)
    } finally { $graphics.Dispose() }
    $icon = [Drawing.Icon]::FromHandle($bitmap.GetHicon())
    $stream = [IO.File]::Create($iconPath)
    try { $icon.Save($stream) } finally { $stream.Dispose(); $icon.Dispose(); $bitmap.Dispose() }
} finally { $sourceImage.Dispose() }

$sourceFiles = Get-ChildItem -LiteralPath $sourceDirectory -Filter '*.cs' | ForEach-Object { $_.FullName }
$compilerArguments = @(
    '/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/langversion:5',
    "/out:$(Join-Path $OutputDirectory 'FPingerSharp.exe')",
    "/win32icon:$iconPath",
    "/win32manifest:$(Join-Path $sourceDirectory 'app.manifest')",
    '/reference:System.dll', '/reference:System.Core.dll', '/reference:System.Drawing.dll',
    '/reference:System.Windows.Forms.dll', '/reference:System.Management.dll',
    '/reference:System.Security.dll', '/reference:System.Xml.dll'
) + $sourceFiles
& $csc $compilerArguments
if ($LASTEXITCODE -ne 0) { throw "Compilation failed with exit code $LASTEXITCODE" }

$readme = Join-Path $projectRoot 'README.md'
if (Test-Path -LiteralPath $readme) { Copy-Item -LiteralPath $readme -Destination (Join-Path $OutputDirectory 'README.md') }
Write-Output "BUILD OK: $(Join-Path $OutputDirectory 'FPingerSharp.exe')"
