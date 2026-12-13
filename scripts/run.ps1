param(
    [string]$GodotExe = $env:GODOT_BIN
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($GodotExe)) {
    throw "请设置 GODOT_BIN 环境变量，或传入 -GodotExe 参数。"
}
if (-not (Test-Path -LiteralPath $GodotExe)) {
    throw "Godot 可执行文件不存在: $GodotExe"
}
Push-Location $root
try {
    & $GodotExe --path $root
}
finally {
    Pop-Location
}
