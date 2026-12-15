#requires -Version 5.1
<#
.SYNOPSIS
  选择 1-1..1-10 的独立存档预设，设置 PVZ_PROFILE_PATH 后启动 PVZGodotZP。
.DESCRIPTION
  启动流程：
    1. 由 -Level（或交互菜单）选一个关卡预设 profiles\preset-NN-level-*.json；
    2. 校验快照存在，并把它原子复制到 runtime\ 下的独立工作副本（每关一个文件，互不覆盖）；
    3. 只为本次子进程设置 PVZ_PROFILE_PATH=该工作副本、PVZ_STARTUP_ASSET_ROOT=<游戏目录>\assets\startup_slice；
    4. 启动 PVZGodotZP.exe；绝不设置 user:// 默认档，不传 --startup-new-profile，也不传 --locale 覆盖存档语言。

  为什么用 runtime 工作副本：
    游戏通关/中途保存会改写当前 PVZ_PROFILE_PATH 指向的 roster。工作副本让实际游玩写不到
    profiles\ 下的 10 份原始快照，也写不到你的真实 user://profile.json；同一关下次启动会再次
    从快照载入，因此十个预设可以反复、分别使用。profiles\ 里 10 份快照不会被任何一次启动改动。

  -Mode（启动路径）：
    Direct         默认。--scene=res://src/Scenes/LevelScene.tscn --level=1-N，直接进入所选关卡；
                   存档照常被 LevelScene 读取（1-8/1-9 的 6 槽选卡、1-5/1-10 传送带、铲子 token 都由它决定）。
    Adventure      正常产品入口：TitleScene（标题）→ 点击/回车 → MainMenu/Selector → Adventure；
                   目标关由存档的 Level 字段决定，Selector 显示 1-N。首次 1-1 新档会按原版先播 1-0 过场。
    AdventureAuto  Adventure + 验收用自动点击参数（--startup-auto-click / --startup-auto-adventure），
                   仍走真实标题/选关/RequestBattle 流程。

.PARAMETER Level
  关卡选择：1..10 或 1-1..1-10 均可（如 8、08、1-8）。省略则进入交互菜单。
.PARAMETER Mode
  Direct（默认）/ Adventure / AdventureAuto，见上。
.PARAMETER GameDir
  包含 PVZGodotZP.exe 与 assets 的游戏目录。省略时自动解析：先看本文件夹的上一级（发行包内），
  再看项目 release 下数值最大的 PVZGodotZP-LevelScene-r*（当前为 r40）。也可用环境变量 PVZ_GAME_DIR。
.PARAMETER LogPath
  可选：把游戏 stdout 重定向到该文件（stderr 写到 <LogPath>.err；如需捕获请配 -Wait）。
.PARAMETER Wait
  可选：等待游戏进程退出并返回它的退出码（自动化/验收用）；不加则立即返回，游戏继续运行。
.PARAMETER ScreenshotPath
  可选，仅 -Mode Direct：传给 LevelScene 的 --screenshot=<路径>；到达帧数后截图并退出（游戏自身参数）。
  Adventure/AdventureAuto 的标题画面 MenuCapture 也会解析 --screenshot 并在标题截图后退出；因此这两种模式禁止传它。
.PARAMETER ScreenshotDelayFrames
  可选：--screenshot-delay-frames=N（LevelScene 启动后 N 帧截图；1-8/1-9 选卡约在 60fps 下第 375 帧后可见）。
.EXAMPLE
  .\Play-Preset.bat
.EXAMPLE
  .\Play-Preset.bat 8
.EXAMPLE
  .\Play-Preset-Adventure.bat 1-8
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File .\Start-SavePreset.ps1 -Level 1-10 -Mode AdventureAuto -Wait -LogPath .\launch.log
.NOTES
  脚本只对自身子进程临时设置 PVZ_PROFILE_PATH/PVZ_STARTUP_ASSET_ROOT，退出前恢复调用者原值。
  不修改任何 .bat、游戏文件、真实 profile 或其它预设；运行时只写 runtime\ 下的工作副本与自己指定的日志/截图。
#>
[CmdletBinding()]
param(
    [Parameter(Position = 0)][string]$Level,
    [ValidateSet('Direct', 'Adventure', 'AdventureAuto')][string]$Mode = 'Direct',
    [string]$GameDir,
    [string]$LogPath,
    [switch]$Wait,
    [string]$ScreenshotPath,
    [int]$ScreenshotDelayFrames = 0
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PresetModel.ps1')

if (-not [string]::IsNullOrWhiteSpace($ScreenshotPath) -and $Mode -ne 'Direct') {
    throw 'ScreenshotPath 仅支持 -Mode Direct：Adventure/AdventureAuto 从 TitleScene 进入，标题的 MenuCapture 会消费 --screenshot 并在标题截图后退出。自动验收请用 -Mode AdventureAuto -LogPath <log>，待日志出现目标关卡后自行关闭游戏。'
}

function Test-GameDirectory {
    param([string]$Directory)
    if ([string]::IsNullOrWhiteSpace($Directory)) { return $false }
    return [System.IO.File]::Exists((Join-Path $Directory 'PVZGodotZP.exe'))
}

function Resolve-GameDirectory {
    param([string]$Requested)
    if (-not [string]::IsNullOrWhiteSpace($Requested)) {
        $resolved = (Resolve-Path -LiteralPath $Requested -ErrorAction Stop).Path
        if (-not (Test-GameDirectory $resolved)) { throw ("-GameDir 中找不到 PVZGodotZP.exe: " + $resolved) }
        return $resolved
    }
    $fromEnvironment = [Environment]::GetEnvironmentVariable('PVZ_GAME_DIR', 'Process')
    if (-not [string]::IsNullOrWhiteSpace($fromEnvironment)) {
        $resolved = (Resolve-Path -LiteralPath $fromEnvironment -ErrorAction Stop).Path
        if (-not (Test-GameDirectory $resolved)) { throw ("PVZ_GAME_DIR 中找不到 PVZGodotZP.exe: " + $resolved) }
        return $resolved
    }
    $parents = @((Split-Path -Parent $PSScriptRoot), (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)))
    foreach ($parent in $parents) {
        if (Test-GameDirectory $parent) { return $parent }
        $releaseDir = Join-Path $parent 'release'
        if ([System.IO.Directory]::Exists($releaseDir)) {
            $candidates = @(Get-ChildItem -LiteralPath $releaseDir -Directory | Where-Object { $_.Name -match '^PVZGodotZP-LevelScene-r(\d+)$' -and (Test-GameDirectory $_.FullName) })
            if ($candidates.Count -gt 0) {
                $best = $candidates | Sort-Object @{ Expression = { [int]($_.Name -replace '^PVZGodotZP-LevelScene-r', '') }; Descending = $true } | Select-Object -First 1
                return $best.FullName
            }
        }
    }
    throw '无法定位 PVZGodotZP.exe。请在游戏 release 目录内使用本文件夹的副本，或用 -GameDir 指定包含 PVZGodotZP.exe 的目录。'
}

function Copy-FileAtomically {
    param([Parameter(Mandatory = $true)][string]$Source, [Parameter(Mandatory = $true)][string]$Destination)
    $directory = [System.IO.Path]::GetDirectoryName($Destination)
    if (-not [System.IO.Directory]::Exists($directory)) { [void][System.IO.Directory]::CreateDirectory($directory) }
    $temp = $Destination + '.' + $PID + '.tmp'
    [System.IO.File]::Copy($Source, $temp, $true)
    try {
        if ([System.IO.File]::Exists($Destination)) { [System.IO.File]::Replace($temp, $Destination, [NullString]::Value) }
        else { [System.IO.File]::Move($temp, $Destination) }
    } finally {
        if ([System.IO.File]::Exists($temp)) { try { [System.IO.File]::Delete($temp) } catch { } }
    }
}

function Format-ProcessArgument {
    param([AllowEmptyString()][string]$Argument)
    if ($Argument -notmatch '[\s\"]') { return $Argument }
    return ('"' + ($Argument -replace '"', '\"') + '"')
}

function Show-PresetMenu {
    Write-Host ''
    Write-Host '=============================================================='
    Write-Host '  PVZGodotZP SavePresets · 选一个进度快照，直接进入对应关卡'
    Write-Host '=============================================================='
    for ($i = 1; $i -le $script:PresetCount; $i++) {
        $unlockCount = @(Get-PresetExpectedUnlocks -Number $i).Count
        Write-Host ("  {0,2}) {1,-4}  {2}  (Unlocks={3})" -f $i, (Get-PresetLevelId -Number $i), (Get-PresetFileName -Number $i), $unlockCount)
    }
    Write-Host '--------------------------------------------------------------'
    if ($Mode -eq 'Direct') { Write-Host '  当前模式: Direct        直接进入所选关卡的 LevelScene（默认）' }
    elseif ($Mode -eq 'Adventure') { Write-Host '  当前模式: Adventure     标题 → 选关（看 1-N 牌子）→ Adventure 正常流程' }
    else { Write-Host '  当前模式: AdventureAuto 自动点击走完正常标题 → 选关 → 关卡流程' }
    Write-Host '  另两个入口: Play-Preset-Adventure.bat（正常选关流程）；Play-Preset.bat -Mode AdventureAuto（自动验收）'
    Write-Host '  每关使用独立的 runtime 工作副本；不会触碰真实 profile 或其他关卡的预设。'
    Write-Host ''
}

# ---- 1. 选择关卡 ----
$levelNumber = 0
if ([string]::IsNullOrWhiteSpace($Level)) {
    Show-PresetMenu
    while ($true) {
        $answer = Read-Host '请输入关卡编号并回车（1-10 或 1-1..1-10；q 退出）'
        if ($null -eq $answer) { Write-Host '未读取到选择，已退出。'; exit 1 }
        if ($answer.Trim() -match '^(?i:q|quit|exit)$') { Write-Host '已取消。'; exit 0 }
        $levelNumber = ConvertTo-PresetNumber -Text $answer
        if ($levelNumber -gt 0) { break }
        Write-Host '  输入无效。请输入 1..10 或 1-1..1-10，例如 8 或 1-8。'
    }
} else {
    $levelNumber = ConvertTo-PresetNumber -Text $Level
    if ($levelNumber -le 0) { throw ("关卡参数无效: '" + $Level + "'。可用 1..10 或 1-1..1-10。") }
}
$levelId = Get-PresetLevelId -Number $levelNumber
$presetFileName = Get-PresetFileName -Number $levelNumber
$canonicalPath = Join-Path (Join-Path $PSScriptRoot 'profiles') $presetFileName
if (-not [System.IO.File]::Exists($canonicalPath)) {
    throw ("找不到预设快照: " + $canonicalPath + "。请先运行 Create-Presets.bat 或 Create-SavePresets.ps1。")
}

# ---- 2. 定位游戏并准备独立工作副本 ----
$resolvedGameDir = Resolve-GameDirectory -Requested $GameDir
$exePath = Join-Path $resolvedGameDir 'PVZGodotZP.exe'
$assetRoot = Join-Path $resolvedGameDir 'assets\startup_slice'
if (-not [System.IO.File]::Exists((Join-Path $assetRoot 'manifest.json'))) {
    throw ("游戏素材不完整，缺少: " + (Join-Path $assetRoot 'manifest.json'))
}
$runtimeDir = Join-Path $PSScriptRoot 'runtime'
$runtimePath = Join-Path $runtimeDir ([System.IO.Path]::GetFileNameWithoutExtension($presetFileName) + '.active.json')
Copy-FileAtomically -Source $canonicalPath -Destination $runtimePath

# ---- 3. 生成游戏参数（不传 --startup-new-profile / --locale）----
$playArgs = New-Object 'System.Collections.Generic.List[string]'
$playArgs.Add('--')
if ($Mode -eq 'Direct') {
    $playArgs.Add('--scene=res://src/Scenes/LevelScene.tscn')
    $playArgs.Add('--resolution'); $playArgs.Add('800x600')
    $playArgs.Add("--level=$levelId")
} else {
    $playArgs.Add('--scene=res://src/Scenes/TitleScene.tscn')
    $playArgs.Add('--resolution'); $playArgs.Add('800x600')
    if ($Mode -eq 'AdventureAuto') {
        $playArgs.Add('--startup-auto-click=0.3')
        $playArgs.Add('--startup-auto-adventure')
        $playArgs.Add('--startup-auto-adventure-delay=0.3')
    }
}
if (-not [string]::IsNullOrWhiteSpace($ScreenshotPath)) {
    $shotFull = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ScreenshotPath)
    $shotDir = [System.IO.Path]::GetDirectoryName($shotFull)
    if (-not [string]::IsNullOrEmpty($shotDir) -and -not [System.IO.Directory]::Exists($shotDir)) { [void][System.IO.Directory]::CreateDirectory($shotDir) }
    $playArgs.Add("--screenshot=$shotFull")
    if ($ScreenshotDelayFrames -gt 0) { $playArgs.Add("--screenshot-delay-frames=$ScreenshotDelayFrames") }
}
$argumentLine = (@($playArgs | ForEach-Object { Format-ProcessArgument ([string]$_) }) -join ' ')

# ---- 4. 仅对本进程/子进程短时设置隔离环境，随后启动 ----
$logFull = $null
$errFull = $null
if (-not [string]::IsNullOrWhiteSpace($LogPath)) {
    $logFull = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($LogPath)
    $logDir = [System.IO.Path]::GetDirectoryName($logFull)
    if (-not [string]::IsNullOrEmpty($logDir) -and -not [System.IO.Directory]::Exists($logDir)) { [void][System.IO.Directory]::CreateDirectory($logDir) }
    $errFull = $logFull + '.err'
}
Write-Host ''
Write-Host ("PVZGodotZP SavePresets: Level={0} Mode={1}" -f $levelId, $Mode)
Write-Host ("  游戏: {0}" -f $exePath)
Write-Host ("  快照(只读源): {0}" -f $canonicalPath)
Write-Host ("  PVZ_PROFILE_PATH(本次工作副本): {0}" -f $runtimePath)
Write-Host '  真实 user://profile.json 与其它关卡预设不会被本次启动读写。'

$oldProfile = [Environment]::GetEnvironmentVariable('PVZ_PROFILE_PATH', 'Process')
$oldAssets = [Environment]::GetEnvironmentVariable('PVZ_STARTUP_ASSET_ROOT', 'Process')
$exitCode = 0
$process = $null
try {
    $env:PVZ_PROFILE_PATH = $runtimePath
    $env:PVZ_STARTUP_ASSET_ROOT = $assetRoot
    $startParameters = @{
        FilePath = $exePath
        ArgumentList = $argumentLine
        WorkingDirectory = $resolvedGameDir
        PassThru = $true
    }
    if ($null -ne $logFull) {
        $startParameters.RedirectStandardOutput = $logFull
        $startParameters.RedirectStandardError = $errFull
    }
    $process = Start-Process @startParameters
    if ($null -eq $process) { throw 'Start-Process 未返回进程句柄。' }
    if (-not $Wait) {
        Write-Host ("已启动游戏 PID={0}；本脚本立即返回，游戏继续运行。" -f $process.Id)
        Write-Host '要再次从同一进度快照开始，关闭游戏后重新运行本启动器即可（runtime 工作副本会重新从快照生成）。'
    } else {
        # Windows PowerShell 5.1 的 Process 对象需先缓存句柄，退出码才可靠可读。
        $null = $process.Handle
        $process.WaitForExit()
        $process.Refresh()
        $exitCode = $process.ExitCode
        if ($null -eq $exitCode) { throw '未能读取游戏进程退出码（-Wait 自动化）。' }
        Write-Host ("游戏已退出，exit code={0}" -f $exitCode)
        if ($null -ne $logFull) { Write-Host ("日志: {0} / {1}" -f $logFull, $errFull) }
    }
} finally {
    if ($null -ne $oldProfile) { $env:PVZ_PROFILE_PATH = $oldProfile } else { Remove-Item Env:PVZ_PROFILE_PATH -ErrorAction SilentlyContinue }
    if ($null -ne $oldAssets) { $env:PVZ_STARTUP_ASSET_ROOT = $oldAssets } else { Remove-Item Env:PVZ_STARTUP_ASSET_ROOT -ErrorAction SilentlyContinue }
}
if ($Wait) { exit $exitCode } else { exit 0 }
