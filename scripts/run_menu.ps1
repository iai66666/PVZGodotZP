param(
    [ValidateSet("title", "menu", "options")]
    [string]$Scene = "title",
    [string]$GodotExe = $env:GODOT_BIN,
    [switch]$OpenOptions,
    [string]$Screenshot,
    [switch]$KeepOpen,
    [int]$Level = 0,
    [ValidateSet("new", "unlocked")]
    [string]$Profile = "new"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($GodotExe)) {
    throw "请设置 GODOT_BIN 环境变量，或传入 -GodotExe 参数。"
}
if (-not (Test-Path -LiteralPath $GodotExe)) {
    throw "Godot 可执行文件不存在: $GodotExe"
}

$scenePath = switch ($Scene) {
    "title"   { "res://src/Scenes/TitleScene.tscn" }
    "menu"    { "res://src/Scenes/MainMenu.tscn" }
    "options" { "res://src/Scenes/OptionsMenu.tscn" }
}

$godotArgs = @("--path", $root, "--resolution", "800x600", "--", "--scene=$scenePath")
if ($OpenOptions) { $godotArgs += "--options" }
if ($Screenshot) { $godotArgs += "--screenshot=$Screenshot" }
if ($KeepOpen) { $godotArgs += "--keep-open" }
if ($Level -gt 0) { $godotArgs += "--level=$Level" }
if ($Profile -ne "new") { $godotArgs += "--profile=$Profile" }

Push-Location $root
try {
    & $GodotExe @godotArgs
}
finally {
    Pop-Location
}