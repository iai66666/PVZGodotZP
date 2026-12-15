#requires -Version 5.1
<#
.SYNOPSIS
  创建/更新 PVZGodotZP r40 的 10 份独立存档预设，分别停在 1-1 .. 1-10。
.DESCRIPTION
  在脚本同目录的 profiles 子目录写出 10 个独立的 UserProfileStore 花名册 JSON：
    preset-01-level-1-1.json .. preset-10-level-1-10.json
  每份文件都是独立的单档 roster（Current=Preset NN、NextProfileId=2、NextUseSeq=2、Id=1、UseSeq=1），
  只描述‘尚未通关目标关、下一步从 1-N 开始’的真实正常进度：
    Level = N（UserProfile.Level 是下一关的冒险序号；Selector 据此显示 1-N 并请求该关）
    Unlocks = 通关 1-1 .. 1-(N-1) 时 LevelRewardDefinition.GetUnlockIds() 依次写入的累计结果
              （包含 SHOVEL；不包含目标关及其后的奖励，也不含商店植物）
    AdventureFinished = false（只通关第 1 章前 9 关不是通关整个冒险）
    Purchases = 0（未买卡槽升级；因此 1-8/1-9 默认 unlock-count 下都是 6 槽选卡）
    Language = -Locale 归一化后的值（zh-Hans 或 en；与 StartupLanguage.Normalize 一致）
    MidlevelResume 不写入（干净开局，无中途存档）

  本脚本只写 profiles 下自己的 10 个文件：不会读取、写入或删除真实 user://profile.json，
  不修改根目录/发行目录启动器，也不会改动其它文件。每个 JSON 先在内存中严格校验，
  同目录临时文件写完后用原子替换落盘；重复运行是幂等的（内容不变，除非改了 -Locale）。

.PARAMETER Locale
  写入 profile 的 Language：zh-Hans（默认）或 en。按游戏 StartupLanguage.Normalize：
  任何 zh* 值（zh、zh-CN、zh_CN、zh-Hant ...）都归一化为 zh-Hans，其它值归一化为 en。
  它只影响游戏显示语言，不影响进度。启动器不会用 --locale 覆盖它。
.PARAMETER OutputDirectory
  预设输出目录，默认 <脚本目录>\profiles。
.PARAMETER Quiet
  只打印一行汇总。
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File .\Create-SavePresets.ps1
.EXAMPLE
  .\Create-SavePresets.ps1 -Locale en
.EXAMPLE
  .\Create-Presets.bat -Locale zh-Hans
.NOTES
  r40 数据核对：src/Data/Levels/1-1..1-10.json 的 reward；src/Data/GameData/plants.json。
  Test-SavePresets.ps1 会在源码/发行布局中回读这些真实数据并交叉校验奖励表与运行期决策。
#>
[CmdletBinding()]
param(
    [string]$Locale = 'zh-Hans',
    [string]$OutputDirectory,
    [switch]$Quiet
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PresetModel.ps1')

function ConvertTo-JsonStringLiteral {
    param([AllowNull()][AllowEmptyString()][string]$Value)
    if ($null -eq $Value) { return '""' }
    $sb = New-Object 'System.Text.StringBuilder'
    [void]$sb.Append('"')
    foreach ($ch in $Value.ToCharArray()) {
        $code = [int]$ch
        if ($ch -eq '"') { [void]$sb.Append('\"') }
        elseif ($ch -eq '\') { [void]$sb.Append('\\') }
        elseif ($code -lt 0x20) { [void]$sb.Append(('\u{0:x4}' -f $code)) }
        else { [void]$sb.Append($ch) }
    }
    [void]$sb.Append('"')
    return $sb.ToString()
}

function New-PresetJson {
    param(
        [Parameter(Mandatory = $true)][int]$Number,
        [Parameter(Mandatory = $true)][string]$ProfileLocale
    )
    $name = Get-PresetProfileName -Number $Number
    $unlocks = @(Get-PresetExpectedUnlocks -Number $Number)
    $lines = New-Object 'System.Collections.Generic.List[string]'
    $lines.Add('{')
    $lines.Add('  "Version": 1,')
    $lines.Add('  "Current": ' + (ConvertTo-JsonStringLiteral $name) + ',')
    $lines.Add('  "NextProfileId": 2,')
    $lines.Add('  "NextUseSeq": 2,')
    $lines.Add('  "Profiles": [')
    $lines.Add('    {')
    $lines.Add('      "Name": ' + (ConvertTo-JsonStringLiteral $name) + ',')
    $lines.Add('      "Language": ' + (ConvertTo-JsonStringLiteral $ProfileLocale) + ',')
    $lines.Add('      "Level": ' + $Number + ',')
    if ($unlocks.Count -eq 0) {
        $lines.Add('      "Unlocks": [],')
    } else {
        $lines.Add('      "Unlocks": [')
        for ($i = 0; $i -lt $unlocks.Count; $i++) {
            $comma = if ($i -lt $unlocks.Count - 1) { ',' } else { '' }
            $lines.Add('        ' + (ConvertTo-JsonStringLiteral ([string]$unlocks[$i])) + $comma)
        }
        $lines.Add('      ],')
    }
    $lines.Add('      "AdventureFinished": false,')
    $lines.Add('      "Purchases": 0,')
    $lines.Add('      "Id": 1,')
    $lines.Add('      "UseSeq": 1')
    $lines.Add('    }')
    $lines.Add('  ]')
    $lines.Add('}')
    return ($lines -join "`n")
}

function Assert-GeneratedPreset {
    param(
        [Parameter(Mandatory = $true)][string]$Json,
        [Parameter(Mandatory = $true)][int]$Number,
        [Parameter(Mandatory = $true)][string]$ProfileLocale,
        [AllowEmptyCollection()][string[]]$ExpectedUnlocks = @()
    )
    # 严格语法：.NET System.Text.Json（PS7）；Windows PowerShell 5.1 用 ConvertFrom-Json -ErrorAction Stop。
    if ($PSVersionTable.PSVersion.Major -ge 7) {
        $document = [System.Text.Json.JsonDocument]::Parse($Json)
        $document.Dispose()
    }
    $obj = ConvertFrom-Json -InputObject $Json -ErrorAction Stop
    $topKeys = @($obj.PSObject.Properties.Name | Sort-Object)
    $wantedTop = @('Current', 'NextProfileId', 'NextUseSeq', 'Profiles', 'Version')
    if (($topKeys -join ',') -ne ($wantedTop -join ',')) { throw ('顶层字段不符: ' + ($topKeys -join ',')) }
    if ([int]$obj.Version -ne 1) { throw 'Version 必须为 1' }
    $name = Get-PresetProfileName -Number $Number
    if ([string]$obj.Current -cne $name) { throw ('Current 不符: ' + $obj.Current) }
    if ([int]$obj.NextProfileId -ne 2) { throw 'NextProfileId 必须为 2' }
    if ([int]$obj.NextUseSeq -ne 2) { throw 'NextUseSeq 必须为 2' }
    $profiles = @($obj.Profiles)
    if ($profiles.Count -ne 1) { throw 'Profiles 必须恰有 1 项' }
    $p = $profiles[0]
    $wantedProfile = @('AdventureFinished', 'Id', 'Language', 'Level', 'Name', 'Purchases', 'Unlocks', 'UseSeq')
    $profileKeys = @($p.PSObject.Properties.Name | Sort-Object)
    if (($profileKeys -join ',') -ne ($wantedProfile -join ',')) { throw ('Profile 字段不符: ' + ($profileKeys -join ',')) }
    if ([string]$p.Name -cne $name) { throw 'Profile.Name 不符' }
    if ($p.Language -isnot [string] -or @('en', 'zh-Hans') -notcontains [string]$p.Language) { throw 'Language 不是规范值' }
    if ([string]$p.Language -cne $ProfileLocale) { throw ('Language 不符: ' + $p.Language) }
    if ([int]$p.Level -ne $Number) { throw ('Level 不符: ' + $p.Level) }
    if ($p.AdventureFinished -isnot [bool] -or [bool]$p.AdventureFinished) { throw 'AdventureFinished 必须为 bool false' }
    if ([int]$p.Purchases -ne 0) { throw 'Purchases 必须为 0' }
    if ([int]$p.Id -ne 1) { throw 'Id 必须为 1' }
    if ([int]$p.UseSeq -ne 1) { throw 'UseSeq 必须为 1' }
    $actualUnlocks = @($p.Unlocks | ForEach-Object { [string]$_ })
    $expected = @($ExpectedUnlocks)
    if ($actualUnlocks.Count -ne $expected.Count) { throw ('Unlocks 数量不符: ' + $actualUnlocks.Count + ' != ' + $expected.Count) }
    for ($i = 0; $i -lt $expected.Count; $i++) {
        if ($actualUnlocks[$i] -cne $expected[$i]) { throw ('Unlocks 第 ' + ($i + 1) + ' 项不符: ' + $actualUnlocks[$i] + ' != ' + $expected[$i]) }
    }
}

$ProfileLocale = ConvertTo-PresetLocale -Locale $Locale
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) { $OutputDirectory = Join-Path $PSScriptRoot 'profiles' }
$OutputDirectory = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
if (-not [System.IO.Directory]::Exists($OutputDirectory)) { [void][System.IO.Directory]::CreateDirectory($OutputDirectory) }

# 第一阶段：纯内存生成 + 严格校验全部 10 份；任何一份失败都不会写盘。
$records = New-Object 'System.Collections.Generic.List[object]'
for ($n = 1; $n -le $script:PresetCount; $n++) {
    $fileName = Get-PresetFileName -Number $n
    $expectedUnlocks = @(Get-PresetExpectedUnlocks -Number $n)
    $json = New-PresetJson -Number $n -ProfileLocale $ProfileLocale
    Assert-GeneratedPreset -Json $json -Number $n -ProfileLocale $ProfileLocale -ExpectedUnlocks $expectedUnlocks
    $records.Add([pscustomobject]@{
        Number = $n
        LevelId = Get-PresetLevelId -Number $n
        FileName = $fileName
        Path = Join-Path $OutputDirectory $fileName
        TempPath = Join-Path $OutputDirectory ('.' + $fileName + '.' + $PID + '.tmp')
        Json = $json
        UnlockCount = $expectedUnlocks.Count
    })
}

# 第二阶段：全部写同目录临时文件（UTF-8 无 BOM，不污染现有预设）。
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$staged = New-Object 'System.Collections.Generic.List[string]'
try {
    foreach ($rec in $records) {
        [System.IO.File]::WriteAllText($rec.TempPath, $rec.Json, $utf8NoBom)
        [void]$staged.Add($rec.TempPath)
    }
    # 第三阶段：逐份原子替换（同目录 rename / Replace）；每份都是独立文件，互不覆盖。
    foreach ($rec in $records) {
        if ([System.IO.File]::Exists($rec.Path)) {
            [System.IO.File]::Replace($rec.TempPath, $rec.Path, [NullString]::Value)
        } else {
            [System.IO.File]::Move($rec.TempPath, $rec.Path)
        }
    }
} finally {
    foreach ($tmp in $staged) {
        if ([System.IO.File]::Exists($tmp)) { try { [System.IO.File]::Delete($tmp) } catch { } }
    }
}

Write-Host ("SavePresets: 已创建/更新 {0} 份独立存档预设 (Locale={1})" -f $records.Count, $ProfileLocale)
if (-not $Quiet) {
    Write-Host ("  输出目录: {0}" -f $OutputDirectory)
    foreach ($rec in $records) {
        $name = Get-PresetProfileName -Number $rec.Number
        Write-Host ("  [{0:D2}] {1,-4}  Level={2,-2} Unlocks={3} (含实际奖励累计)  {4}  ({5})" -f $rec.Number, $rec.LevelId, $rec.Number, $rec.UnlockCount, $name, $rec.FileName)
    }
    Write-Host '  AdventureFinished=false Purchases=0 MidlevelResume=无；每份文件都是独立的单档 roster。'
    Write-Host '  未读取/写入真实 profile.json；启动请用同目录 Play-Preset.bat 或 Start-SavePreset.ps1。'
}
