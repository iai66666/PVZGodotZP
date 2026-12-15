#requires -Version 5.1
<#
.SYNOPSIS
  SavePresets 共享模型：r40 关卡 1-1..1-10 的真实奖励表、命名规则和小工具。
.DESCRIPTION
  这是 Create-SavePresets.ps1 / Start-SavePreset.ps1 / Test-SavePresets.ps1 共用的唯一数据源。
  奖励行逐项抄自 r40 的真实关卡数据 src/Data/Levels/1-1.json .. 1-10.json 的 reward，
  与 LevelDefinition.GetUnlockIds()（LevelScene.PersistLevelCompletion 使用的同一函数）一致：
    * seed 奖励：reward.seeds 中的 id（去空白、转大写、去重）
    * 显式能力：reward.unlockIds
    * kind=shovel：额外写入 SHOVEL（即便 unlockIds 未重复列出）
  不要把 plants.json 的商店植物或其它回合的奖励加进来；1-1..1-10 的实际奖励只有下面这些。
#>
Set-StrictMode -Version 2.0

$script:PresetStarterSeedId = 'PEASHOOTER'
$script:PresetBaseSlots = 6
$script:PresetCount = 10

# 真实奖励表（顺序 = 通关时 PersistLevelCompletion 追加 Unlocks 的顺序）。
$script:PresetRewardTable = @(
    [pscustomobject]@{ LevelId = '1-1';  Rewards = @('SUNFLOWER') },
    [pscustomobject]@{ LevelId = '1-2';  Rewards = @('CHERRY_BOMB') },
    [pscustomobject]@{ LevelId = '1-3';  Rewards = @('WALL_NUT') },
    [pscustomobject]@{ LevelId = '1-4';  Rewards = @('SHOVEL') },
    [pscustomobject]@{ LevelId = '1-5';  Rewards = @('POTATO_MINE') },
    [pscustomobject]@{ LevelId = '1-6';  Rewards = @('SNOW_PEA') },
    [pscustomobject]@{ LevelId = '1-7';  Rewards = @('CHOMPER') },
    [pscustomobject]@{ LevelId = '1-8';  Rewards = @('REPEATER') },
    [pscustomobject]@{ LevelId = '1-9';  Rewards = @() },
    [pscustomobject]@{ LevelId = '1-10'; Rewards = @('PUFF_SHROOM') }
)

function Get-PresetLevelId {
    param([Parameter(Mandatory = $true)][int]$Number)
    return ('1-{0}' -f $Number)
}

function Get-PresetProfileName {
    param([Parameter(Mandatory = $true)][int]$Number)
    # 仅字母数字/空格，长度 <= 12，符合原版 NewUserDialog 的用户名规则。
    return ('Preset {0:D2}' -f $Number)
}

function Get-PresetFileName {
    param([Parameter(Mandatory = $true)][int]$Number)
    return ('preset-{0:D2}-level-{1}.json' -f $Number, (Get-PresetLevelId -Number $Number))
}

# 用于 1-1..1-10 进度快照的累计解锁：只包含之前已通关关卡（1-1..1-(Number-1)）的奖励。
# 不包含目标关卡自己的奖励，也不包含未游玩关卡或商店购买。
function Get-PresetExpectedUnlocks {
    param([Parameter(Mandatory = $true)][int]$Number)
    $unlocks = New-Object 'System.Collections.Generic.List[string]'
    for ($i = 1; $i -lt $Number; $i++) {
        $row = $script:PresetRewardTable[$i - 1]
        foreach ($reward in @($row.Rewards)) {
            if (-not $unlocks.Contains($reward)) { [void]$unlocks.Add($reward) }
        }
    }
    return $unlocks.ToArray()
}

# 与 StartupLanguage.Normalize 同规则：trim、_ -> -、小写；zh* -> zh-Hans；其它 -> en。
function ConvertTo-PresetLocale {
    param([AllowNull()][AllowEmptyString()][string]$Locale)
    if ([string]::IsNullOrWhiteSpace($Locale)) { return 'en' }
    $text = $Locale.Trim().Replace('_', '-').ToLowerInvariant()
    if ($text.StartsWith('zh', [System.StringComparison]::Ordinal)) { return 'zh-Hans' }
    return 'en'
}

# 把用户输入的关卡编号（1..10、1-1..1-10，大小写/首尾空白不敏感）规范成 1..10；无效返回 0。
function ConvertTo-PresetNumber {
    param([AllowNull()][AllowEmptyString()][string]$Text)
    if ([string]::IsNullOrWhiteSpace($Text)) { return 0 }
    $t = $Text.Trim().ToLowerInvariant()
    if ($t -match '^1-(10|[1-9])$') { return [int]$Matches[1] }
    if ($t -match '^0?(10|[1-9])$') { return [int]$Matches[1] }
    return 0
}
