param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug",
    [switch]$SkipImport
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    Write-Host "== dotnet restore =="
    dotnet restore
    Write-Host "== dotnet build ($Configuration) =="
    dotnet build --no-restore -c $Configuration

    if (-not $SkipImport) {
        $godot = $env:GODOT_BIN
        if ([string]::IsNullOrWhiteSpace($godot)) {
            Write-Warning "GODOT_BIN 未设置，跳过 Godot 导入。请设置为 Godot 4.8 mono 控制台 exe 的绝对路径。"
        }
        elseif (-not (Test-Path -LiteralPath $godot)) {
            throw "GODOT_BIN 不存在: $godot"
        }
        else {
            Write-Host "== Godot import (windowed; Godot 4.8 mono headless C# import currently crashes) =="
            & $godot --path $root --import
            if ($LASTEXITCODE -ne 0) { throw "Godot import 失败，退出码 $LASTEXITCODE" }
        }
    }
}
finally {
    Pop-Location
}
