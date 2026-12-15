#requires -Version 5.1
<#
.SYNOPSIS
  静态校验 SavePresets\profiles 下的 10 份预设；可用时回读真实 r40 关卡数据交叉验证。
.DESCRIPTION
  检查每个 preset-NN-level-*.json：
    * 严格 JSON 可解析，字段集合/类型/值精确匹配 UserProfileStore.ProfileDatabase + UserProfile；
    * Version=1、单档 roster、Current/Name 规范、Id=1、UseSeq=1、NextProfileId=2、NextUseSeq=2；
    * Level=N；AdventureFinished=false；Purchases=0；Language 为规范 locale；无 MidlevelResume；
    * Unlocks 恰为真实关卡 JSON 的 reward 在 1-1..1-(N-1) 上累计的结果（含 1-4 的 SHOVEL）。
  找到源码数据（..\src\Data\Levels 或发行目录 3 层上溯的 src\Data\Levels）时还校验：
    * PresetModel 奖励表 == 真实 level reward（按 GetUnlockIds 规则）；
    * 以真实 plants.json / seedBank / presentation 复算默认 unlock-count 的选卡决定、传送带、铲子可用性：
      1-1..1-7 自动带卡；1-8 池 7 选 6；1-9 池 8 选 6；1-5/1-10 传送带；1-5 铲子 always，
      1-6..1-10 凭 1-4 的 SHOVEL token 可用，1-1..1-4 无铲子。
  本脚本只读预设与源码数据，不启动游戏、不写任何文件；退出码 0=全过，1=有失败。
.PARAMETER ProfilesDirectory
  要校验的预设目录，默认 <脚本目录>\profiles。
.PARAMETER LevelsDirectory
  真实关卡 JSON 目录；默认自动在源码布局（项目根 SavePresets 或 release\...\SavePresets）寻找。
.PARAMETER ExpectedLocale
  可选 en 或 zh-Hans；指定后要求每份档案 Language 精确等于它。
.PARAMETER Quiet
  只打印失败项和 SUMMARY。
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File .\Test-SavePresets.ps1
.EXAMPLE
  .\Test-Presets.bat -ExpectedLocale zh-Hans
#>
[CmdletBinding()]
param(
    [string]$ProfilesDirectory,
    [string]$LevelsDirectory,
    [ValidateSet('', 'en', 'zh-Hans')][string]$ExpectedLocale = '',
    [switch]$Quiet
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PresetModel.ps1')
$script:Passed = 0
$script:Failed = 0

function Add-Check {
    param([Parameter(Mandatory = $true)][string]$Name, [Parameter(Mandatory = $true)][bool]$Ok, [string]$Detail = '')
    if ($Ok) {
        $script:Passed++
        if (-not $Quiet) { Write-Host ("  [PASS] {0}{1}" -f $Name, $(if ($Detail) { ' — ' + $Detail } else { '' })) }
    } else {
        $script:Failed++
        Write-Host ("  [FAIL] {0}{1}" -f $Name, $(if ($Detail) { ' — ' + $Detail } else { '' })) -ForegroundColor Red
    }
}

function Read-JsonStrictFile {
    param([Parameter(Mandatory = $true)][string]$Path)
    $text = [System.IO.File]::ReadAllText($Path, [System.Text.Encoding]::UTF8)
    if ($PSVersionTable.PSVersion.Major -ge 7) {
        $document = [System.Text.Json.JsonDocument]::Parse($text)
        try {
            if ($document.RootElement.ValueKind -ne [System.Text.Json.JsonValueKind]::Object) { throw 'JSON root is not an object' }
            $seen = @{}
            $enumerator = $document.RootElement.EnumerateObject()
            while ($enumerator.MoveNext()) {
                $propertyName = $enumerator.Current.Name
                if ($seen.ContainsKey($propertyName)) { throw ('duplicate JSON key: ' + $propertyName) }
                $seen[$propertyName] = $true
            }
        } finally { $document.Dispose() }
    }
    return (ConvertFrom-Json -InputObject $text -ErrorAction Stop)
}

function Test-StringSequenceEqual {
    param([AllowEmptyCollection()][object[]]$Left = @(), [AllowEmptyCollection()][object[]]$Right = @())
    if ($Left.Count -ne $Right.Count) { return $false }
    for ($i = 0; $i -lt $Left.Count; $i++) { if ([string]$Left[$i] -cne [string]$Right[$i]) { return $false } }
    return $true
}

function Get-RewardFromLevelJson {
    param([Parameter(Mandatory = $true)]$LevelObject)
    $result = New-Object 'System.Collections.Generic.List[string]'
    $reward = $LevelObject.reward
    if ($null -ne $reward) {
        foreach ($propertyName in @('seeds', 'unlockIds')) {
            $prop = $reward.PSObject.Properties[$propertyName]
            if ($null -ne $prop -and $null -ne $prop.Value) {
                foreach ($raw in @($prop.Value)) {
                    $value = ([string]$raw).Trim().ToUpperInvariant()
                    if ($value.Length -gt 0 -and -not $result.Contains($value)) { [void]$result.Add($value) }
                }
            }
        }
        $kindProp = $reward.PSObject.Properties['kind']
        if ($null -ne $kindProp -and ([string]$kindProp.Value).Trim().ToLowerInvariant() -eq 'shovel') {
            if (-not $result.Contains('SHOVEL')) { [void]$result.Add('SHOVEL') }
        }
    }
    return $result.ToArray()
}

if ([string]::IsNullOrWhiteSpace($ProfilesDirectory)) { $ProfilesDirectory = Join-Path $PSScriptRoot 'profiles' }
$ProfilesDirectory = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ProfilesDirectory)
Write-Host ("SavePresets 静态校验: {0}" -f $ProfilesDirectory)
if (-not [System.IO.Directory]::Exists($ProfilesDirectory)) {
    Write-Host ("  [FAIL] 预设目录不存在: {0}" -f $ProfilesDirectory) -ForegroundColor Red
    Write-Host 'SUMMARY passed=0 failed=1'; exit 1
}

# ---- 查找真实数据源（只读）----
if ([string]::IsNullOrWhiteSpace($LevelsDirectory)) {
    foreach ($relative in @('..\src\Data\Levels', '..\..\..\src\Data\Levels', '..\..\src\Data\Levels')) {
        $candidate = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot $relative))
        if ([System.IO.File]::Exists((Join-Path $candidate '1-1.json'))) { $LevelsDirectory = $candidate; break }
    }
}
$dataCrossCheck = $false
$levelsById = @{}
$realRewards = @{}
$plants = @()
if (-not [string]::IsNullOrWhiteSpace($LevelsDirectory) -and [System.IO.File]::Exists((Join-Path $LevelsDirectory '1-10.json'))) {
    $LevelsDirectory = [System.IO.Path]::GetFullPath($LevelsDirectory)
    Write-Host ("真实关卡数据: {0}" -f $LevelsDirectory)
    try {
        for ($i = 1; $i -le $script:PresetCount; $i++) {
            $levelId = Get-PresetLevelId -Number $i
            $levelObject = Read-JsonStrictFile -Path (Join-Path $LevelsDirectory ($levelId + '.json'))
            if ([string]$levelObject.id -cne $levelId) { throw ("关卡 id 不符: " + $levelObject.id) }
            $levelsById[$levelId] = $levelObject
            $realUnlocks = @(Get-RewardFromLevelJson -LevelObject $levelObject)
            $realRewards[$levelId] = $realUnlocks
            $modelRewards = @($script:PresetRewardTable[$i - 1].Rewards)
            Add-Check ("真实数据 1-{0}.reward == PresetModel" -f $i) (Test-StringSequenceEqual -Left $realUnlocks -Right $modelRewards) ("GetUnlockIds=[{0}]" -f ($realUnlocks -join ','))
        }
        $plantsPath = Join-Path (Split-Path -Parent $LevelsDirectory) 'GameData\plants.json'
        $plantsObject = Read-JsonStrictFile -Path $plantsPath
        $plants = @($plantsObject.plants)
        Add-Check 'plants.json 可解析且含起始植物 PEASHOOTER' (@($plants | Where-Object { [string]$_.id -eq 'PEASHOOTER' }).Count -eq 1) ("plants={0}" -f $plants.Count)
        $dataCrossCheck = $true
    } catch {
        Add-Check '真实数据交叉校验可执行' $false $_.Exception.Message
        $dataCrossCheck = $false
    }
} else {
    Write-Host '  [SKIP] 未找到真实关卡数据目录（仅拷贝 SavePresets 的独立包）；按内嵌 PresetModel 校验。'
}

# ---- 逐份校验预设文件 ----
$actualProfileObjects = @{}
$expectedFiles = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
for ($n = 1; $n -le $script:PresetCount; $n++) {
    $levelId = Get-PresetLevelId -Number $n
    $fileName = Get-PresetFileName -Number $n
    $path = Join-Path $ProfilesDirectory $fileName
    [void]$expectedFiles.Add($fileName)
    Write-Host ("[{0}] {1}" -f $levelId, $fileName)
    if (-not [System.IO.File]::Exists($path)) {
        Add-Check ("{0}: 预设文件存在" -f $levelId) $false $path
        continue
    }
    Add-Check ("{0}: 预设文件存在" -f $levelId) $true
    try { $doc = Read-JsonStrictFile -Path $path } catch { Add-Check ("{0}: 严格 JSON 可解析" -f $levelId) $false $_.Exception.Message; continue }
    Add-Check ("{0}: 严格 JSON 可解析（无注释/尾随逗号/重复键）" -f $levelId) $true
    $topKeys = @($doc.PSObject.Properties.Name | Sort-Object)
    $wantedTop = @('Current', 'NextProfileId', 'NextUseSeq', 'Profiles', 'Version')
    Add-Check ("{0}: 顶层恰为 Version/Current/NextProfileId/NextUseSeq/Profiles" -f $levelId) (($topKeys -join ',') -eq ($wantedTop -join ',')) ($topKeys -join ',')
    $profiles = @($doc.Profiles)
    Add-Check ("{0}: 单档 roster（Profiles.Count=1）" -f $levelId) ($profiles.Count -eq 1) ("Profiles={0}" -f $profiles.Count)
    if ($profiles.Count -ne 1) { continue }
    $p = $profiles[0]
    $profilesKeys = @($p.PSObject.Properties.Name | Sort-Object)
    $wantedProfileKeys = @('AdventureFinished', 'Id', 'Language', 'Level', 'Name', 'Purchases', 'Unlocks', 'UseSeq')
    Add-Check ("{0}: Profile 字段集合精确且不含 MidlevelResume" -f $levelId) (($profilesKeys -join ',') -eq ($wantedProfileKeys -join ',')) ($profilesKeys -join ',')
    Add-Check ("{0}: Version=1 / Current==Name==Preset NN / NextProfileId=NextUseSeq=2" -f $levelId) (([int]$doc.Version -eq 1) -and ([string]$doc.Current -ceq (Get-PresetProfileName -Number $n)) -and ([string]$p.Name -ceq (Get-PresetProfileName -Number $n)) -and ([int]$doc.NextProfileId -eq 2) -and ([int]$doc.NextUseSeq -eq 2)) ("Version={0} Current={1} NextProfileId={2} NextUseSeq={3}" -f $doc.Version, $doc.Current, $doc.NextProfileId, $doc.NextUseSeq)
    Add-Check ("{0}: Name 仅字母数字/空格且 1..12 字符" -f $levelId) ([string]$p.Name -match '^[A-Za-z0-9 ]{1,12}$') ([string]$p.Name)
    $language = [string]$p.Language
    $languageOk = (@('en', 'zh-Hans') -contains $language)
    if ($ExpectedLocale) { $languageOk = $languageOk -and ($language -ceq $ExpectedLocale) }
    Add-Check ("{0}: Language 是规范 locale（en 或 zh-Hans）" -f $levelId) $languageOk $language
    Add-Check ("{0}: Level={1}（下一关冒险序号）" -f $levelId, $n) ([int]$p.Level -eq $n) ([string]$p.Level)
    # 预设的 Unlocks 是之前已通关关卡奖励的累计（不含目标关自身）；$realRewards[levelId] 则是目标关自己的奖励。
    $cumulative = New-Object 'System.Collections.Generic.List[string]'
    for ($j = 1; $j -lt $n; $j++) {
        $priorId = Get-PresetLevelId -Number $j
        $priorRewards = @(if ($dataCrossCheck) { $realRewards[$priorId] } else { @($script:PresetRewardTable[$j - 1].Rewards) })
        foreach ($u in $priorRewards) { if (-not $cumulative.Contains($u)) { [void]$cumulative.Add($u) } }
    }
    $expectedUnlocks = $cumulative.ToArray()
    $actualUnlocks = @($p.Unlocks | ForEach-Object { [string]$_ })
    Add-Check ("{0}: Unlocks == 已通关 1-1..1-{1} 的累计真实奖励（{2} 项，顺序一致）" -f $levelId, ($n - 1), $expectedUnlocks.Count) (Test-StringSequenceEqual -Left $actualUnlocks -Right $expectedUnlocks) ("actual=[{0}]" -f ($actualUnlocks -join ','))
    Add-Check ("{0}: AdventureFinished 为布尔 false" -f $levelId) (($p.AdventureFinished -is [bool]) -and (-not [bool]$p.AdventureFinished))
    Add-Check ("{0}: Purchases=0（未买卡槽升级）" -f $levelId) ([int]$p.Purchases -eq 0) ([string]$p.Purchases)
    Add-Check ("{0}: Id=1 / UseSeq=1" -f $levelId) (([int]$p.Id -eq 1) -and ([int]$p.UseSeq -eq 1)) ("Id={0} UseSeq={1}" -f $p.Id, $p.UseSeq)
    $actualProfileObjects[$levelId] = $p
}

$presentJsonFiles = @(Get-ChildItem -LiteralPath $ProfilesDirectory -File -Filter '*.json' | ForEach-Object { $_.Name } | Sort-Object)
$extraJson = @($presentJsonFiles | Where-Object { -not $expectedFiles.Contains([string]$_) })
Add-Check 'profiles 目录恰含 10 个预期 JSON 文件名' (($presentJsonFiles.Count -eq 10) -and ($extraJson.Count -eq 0)) ("count={0} extra=[{1}]" -f $presentJsonFiles.Count, ($extraJson -join ','))

# ---- 运行期决策静态复算（使用真实 plants.json / level seedBank / presentation）----
if ($dataCrossCheck -and $actualProfileObjects.Count -eq 10) {
    $expectedDecisions = @{
        '1-1' = @{ Kind = 'auto'; Available = 1 }
        '1-2' = @{ Kind = 'auto'; Available = 2 }
        '1-3' = @{ Kind = 'auto'; Available = 3 }
        '1-4' = @{ Kind = 'auto'; Available = 4 }
        '1-5' = @{ Kind = 'conveyor'; Available = 4 }
        '1-6' = @{ Kind = 'auto'; Available = 5 }
        '1-7' = @{ Kind = 'auto'; Available = 6 }
        '1-8' = @{ Kind = 'chooser'; Available = 7; Required = 6 }
        '1-9' = @{ Kind = 'chooser'; Available = 8; Required = 6 }
        '1-10' = @{ Kind = 'conveyor'; Available = 8 }
    }
    $expectedShovel = @{ '1-1' = $false; '1-2' = $false; '1-3' = $false; '1-4' = $false; '1-5' = $true; '1-6' = $true; '1-7' = $true; '1-8' = $true; '1-9' = $true; '1-10' = $true }
    Write-Host '运行期决策静态复算（默认 unlock-count / 真实 JSON）:'
    for ($n = 1; $n -le $script:PresetCount; $n++) {
        $levelId = Get-PresetLevelId -Number $n
        $level = $levelsById[$levelId]
        $profile = $actualProfileObjects[$levelId]
        $unlocks = @($profile.Unlocks | ForEach-Object { [string]$_ })
        $available = New-Object 'System.Collections.Generic.List[string]'
        foreach ($plant in @($plants | Sort-Object { [int]$_.seedIndex })) {
            $plantId = [string]$plant.id
            $owned = @($unlocks | Where-Object { $_ -ieq $plantId }).Count -gt 0
            if (($plantId -ieq $script:PresetStarterSeedId) -or $owned) { [void]$available.Add($plantId) }
        }
        $mode = [string]$level.seedBank.mode
        $capacity = [Math]::Min([Math]::Max([int]$level.seedBank.capacity, 1), 10)
        $effectiveCap = [Math]::Min($capacity, $script:PresetBaseSlots + [Math]::Max(0, [int]$profile.Purchases))
        $isConveyor = ($mode -eq 'conveyor')
        if ($isConveyor) { $kind = 'conveyor'; $required = 0 }
        elseif ($available.Count -gt $effectiveCap) { $kind = 'chooser'; $required = $effectiveCap }
        else { $kind = 'auto'; $required = 0 }
        $expected = $expectedDecisions[$levelId]
        $decisionOk = ($kind -eq $expected.Kind) -and ($available.Count -eq $expected.Available)
        if ($expected.ContainsKey('Required')) { $decisionOk = $decisionOk -and ($required -eq $expected.Required) }
        $decisionDetail = "mode={0} available={1} cap={2} kind={3} required={4}" -f $mode, $available.Count, $effectiveCap, $kind, $required
        Add-Check ("{0}: 默认 unlock-count 决策 = {1} / 可用 {2}" -f $levelId, $expected.Kind, $expected.Available) $decisionOk $decisionDetail
        if ($expected.Kind -eq 'chooser') {
            $staticRequired = 0
            if ($null -ne $level.seedBank.chooser -and $null -ne $level.seedBank.chooser.PSObject.Properties['required']) { $staticRequired = [int]$level.seedBank.chooser.required }
            Add-Check ("{0}: 6 槽选卡（动态 required={1}；真实 seedBank.chooser.required={2}）" -f $levelId, $required, $staticRequired) (($required -eq 6) -and ($staticRequired -eq 6)) ($decisionDetail)
        }
        $showProp = $level.presentation.PSObject.Properties['showShovel']
        $accessProp = $level.presentation.PSObject.Properties['shovelAccess']
        $showShovel = ($null -ne $showProp -and [bool]$showProp.Value)
        $access = 'unlock'
        if ($null -ne $accessProp -and -not [string]::IsNullOrWhiteSpace([string]$accessProp.Value)) { $access = ([string]$accessProp.Value).Trim().ToLowerInvariant() }
        $hasShovelToken = @($unlocks | Where-Object { $_ -ieq 'SHOVEL' }).Count -gt 0
        $shovelAvailable = $showShovel -and (($access -eq 'always') -or $hasShovelToken)
        Add-Check ("{0}: 铲子可用={1}（showShovel={2} access={3} token={4}）" -f $levelId, $expectedShovel[$levelId], $showShovel, $access, $hasShovelToken) ($shovelAvailable -eq $expectedShovel[$levelId])
    }
} elseif (-not $dataCrossCheck) {
    Write-Host '  [SKIP] 无真实数据时不做运行期决策复算（Unlocks 本身已按内嵌表校验）。'
}

Write-Host ''
Write-Host ("SUMMARY checks passed={0} failed={1} dataCrossCheck={2} profilesDir={3}" -f $script:Passed, $script:Failed, $dataCrossCheck, $ProfilesDirectory)
if ($script:Failed -gt 0) { exit 1 } else { exit 0 }
