<#
.SYNOPSIS
    Exports PVZGodotZP for Windows x64 with Godot 4.8 mono.

.DESCRIPTION
    Wraps the Godot CLI export so the C#/export-template prerequisites are checked
    before the (slow) export starts, and so a missing C# assembly is reported as an
    error instead of silently producing an exe without game code.

    Debug  -> <OutputDir>/PVZGodotZP.exe + PVZGodotZP.pck + PVZGodotZP.console.exe
              + data_PVZGodotZP_windows_x86_64/
    Release -> same layout; use a different -OutputDir to keep both builds.

.PARAMETER Configuration
    Debug (default) or Release.

.PARAMETER GodotExe
    Godot 4.8 mono console executable. Defaults to $env:GODOT_BIN, then a known
    local install path, then "godot" from PATH.

.PARAMETER OutputDir
    Output directory, relative to the repository root or absolute. Default: build.

.PARAMETER Preset
    Export preset name. Default: "Windows Desktop".

.PARAMETER SkipPrebuild
    Skip the dotnet build precheck (Godot performs its own C# build anyway).

.PARAMETER Verify
    After export, run the exported console wrapper headless for one second
    (--headless --quit-after 60) and fail if it does not exit 0.

.EXAMPLE
    ./scripts/export.ps1 -Configuration Debug

.EXAMPLE
    ./scripts/export.ps1 -Configuration Release -OutputDir build/release -Verify
#>
param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug",
    [string]$GodotExe = $env:GODOT_BIN,
    [string]$OutputDir = "build",
    [string]$Preset = "Windows Desktop",
    [switch]$SkipPrebuild,
    [switch]$Verify
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    # --- resolve Godot -----------------------------------------------------
    $candidates = @()
    if (-not [string]::IsNullOrWhiteSpace($GodotExe)) { $candidates += $GodotExe }
    if (-not [string]::IsNullOrWhiteSpace($env:GODOT_BIN)) { $candidates += $env:GODOT_BIN }
    $candidates += "D:\all\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe"
    $godot = $candidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if (-not $godot) {
        $fromPath = Get-Command godot -ErrorAction SilentlyContinue
        if ($fromPath) { $godot = $fromPath.Source }
    }
    if (-not $godot) {
        throw "找不到 Godot 4.8 mono 控制台 exe。请设置 GODOT_BIN 或传 -GodotExe <绝对路径>。"
    }

    # --- prerequisites -----------------------------------------------------
    $sln = Join-Path $root "PVZGodotZP.sln"
    if (-not (Test-Path -LiteralPath $sln)) {
        throw "缺少 PVZGodotZP.sln。Godot 4 C# 导出依赖 .sln，没有它不会导出 C# 程序集。"
    }
    $slnText = Get-Content -Raw -LiteralPath $sln
    if ($slnText -notmatch "ExportDebug\|Any CPU") {
        throw "PVZGodotZP.sln 缺少 'ExportDebug|Any CPU' 解决方案配置；Godot C# 导出会失败。"
    }

    $templateDir = Join-Path $env:APPDATA "Godot\export_templates\4.8.stable.mono"
    $templateVersion = Join-Path $templateDir "version.txt"
    $templateExe = Join-Path $templateDir $(if ($Configuration -eq "Debug") { "windows_debug_x86_64.exe" } else { "windows_release_x86_64.exe" })
    if (-not (Test-Path -LiteralPath $templateVersion) -or -not (Test-Path -LiteralPath $templateExe)) {
        throw "缺少 Godot 4.8 mono Windows 导出模板：$templateDir（需要 version.txt 和 windows_debug/release_x86_64.exe）。"
    }

    $outDir = if ([System.IO.Path]::IsPathRooted($OutputDir)) { $OutputDir } else { Join-Path $root $OutputDir }
    $outDir = [System.IO.Path]::GetFullPath($outDir)
    New-Item -ItemType Directory -Force -Path $outDir | Out-Null
    $outExe = Join-Path $outDir "PVZGodotZP.exe"
    $pck = Join-Path $outDir "PVZGodotZP.pck"
    $console = Join-Path $outDir "PVZGodotZP.console.exe"
    $dataDir = Join-Path $outDir "data_PVZGodotZP_windows_x86_64"
    $assembly = Join-Path $dataDir "PVZGodotZP.dll"

    # The console wrapper is a debug-export feature (debug/export_console_wrapper=1);
    # release templates do not emit one, so release verification uses the main exe.
    $verifyExe = $outExe

    Write-Host "== PVZGodotZP export =="
    Write-Host "Godot     : $godot"
    Write-Host "Preset    : $Preset"
    Write-Host "Config    : $Configuration"
    Write-Host "Output    : $outExe"
    Write-Host "Templates : $templateDir"

    # --- precheck ----------------------------------------------------------
    if (-not $SkipPrebuild) {
        Write-Host "== dotnet build ($Configuration) precheck =="
        & dotnet build (Join-Path $root "PVZGodotZP.csproj") -c $Configuration -nologo -v:m
        if ($LASTEXITCODE -ne 0) { throw "dotnet build ($Configuration) 失败，退出码 $LASTEXITCODE" }
    }

    # --- export ------------------------------------------------------------
    # Do NOT add --headless: Godot 4.8 mono's headless import path crashes with a
    # C# project (see docs/GODOT_BUILD_NOTES.md). A window may flash briefly.
    $flag = if ($Configuration -eq "Debug") { "--export-debug" } else { "--export-release" }
    Write-Host "== godot $flag =="
    & $godot --path $root $flag $Preset $outExe
    $exportExit = $LASTEXITCODE
    if ($exportExit -ne 0) { throw "Godot 导出失败，退出码 $exportExit" }

    # --- artifact checks ---------------------------------------------------
    $required = @($outExe, $pck, $dataDir, $assembly)
    if ($Configuration -eq "Debug") { $required += $console }
    $missing = @()
    foreach ($path in $required) {
        if (-not (Test-Path -LiteralPath $path)) { $missing += $path }
    }
    if ($missing.Count -gt 0) {
        throw ("导出返回 0 但产物不完整，缺少：" + [Environment]::NewLine + "  " + ($missing -join ([Environment]::NewLine + "  ")) +
            [Environment]::NewLine + "C# 程序集缺失通常表示 .sln/导出配置问题，不能只看退出码。")
    }
    if ((Get-Item -LiteralPath $assembly).Length -le 0) {
        throw "C# 程序集为空：$assembly"
    }

    if (Test-Path -LiteralPath $console) {
        $verifyExe = $console
    }
    else {
        Write-Host "note       : 未生成 PVZGodotZP.console.exe（release 模板没有 console wrapper；用主 exe 验证）"
    }

    Write-Host "== artifacts =="
    $artifactList = @($outExe, $pck, $assembly)
    if (Test-Path -LiteralPath $console) { $artifactList += $console }
    Get-Item -LiteralPath $artifactList |
        Select-Object Name, Length, LastWriteTime | Format-Table -AutoSize
    $dataSize = (Get-ChildItem -LiteralPath $dataDir -Recurse -File | Measure-Object -Property Length -Sum).Sum
    Write-Host ("data dir   : {0} ({1:N2} MiB)" -f $dataDir, ($dataSize / 1MB))

    # --- optional smoke test ----------------------------------------------
    if ($Verify) {
        Write-Host "== headless smoke test =="
        & $verifyExe --headless --quit-after 60
        if ($LASTEXITCODE -ne 0) { throw "导出产物启动验证失败，退出码 $LASTEXITCODE" }
        Write-Host ("smoke test : exit 0 ({0})" -f (Split-Path -Leaf $verifyExe))
    }

    Write-Host "EXPORT OK ($Configuration) -> $outDir"
}
finally {
    Pop-Location
}
