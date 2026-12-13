param(
    [string]$EnDir = $env:PVZ_EN_DIR,
    [string]$CnDir = $env:PVZ_CN_DIR,
    [string]$Out = (Join-Path $PSScriptRoot '..\..\assets_local\generated\assetforge_out'),
    [string]$Bundle = ''
)
$ErrorActionPreference = 'Stop'
$env:PYTHONIOENCODING = 'utf-8'
if (-not $EnDir) { throw 'Pass -EnDir (folder with main.pak) or set PVZ_EN_DIR.' }
$cli = Join-Path $PSScriptRoot 'assetforge.py'
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$argsAll = @('all', '--en-dir', $EnDir, '--out', $Out)
if ($CnDir) { $argsAll += @('--cn-dir', $CnDir) }
if ($Bundle) { $argsAll += @('--bundle', $Bundle) }
python $cli @argsAll
if ($LASTEXITCODE -ne 0) { throw "assetforge failed with exit code $LASTEXITCODE" }
if ($Bundle) { python $cli verify --out $Bundle }
Write-Host 'AssetForge done.' -ForegroundColor Green
