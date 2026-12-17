#requires -Version 5.1
<#
.SYNOPSIS
  Edit one existing PVZGodotZP profile to an exact Adventure progress point.

.DESCRIPTION
  This changes the saved progress that the real game loads. It does NOT launch the game and
  does NOT open/teleport a level. "Before 2-4" means: the player is about to start 2-4.
  "ClearedThrough 2-4" means: the player has just received 2-4's completion result.

  Progress is derived from the actual files in <project>\src\Data\Levels\*.json:
    * Level is the next Adventure ordinal stored by the game (1..last level index; 50 = complete).
    * Unlocks / SeenPlants accumulate reward.seeds, reward.unlockIds and the implicit SHOVEL.
    * AdventureFinished becomes true when a cleared level's completion.finishesAdventure is true.
  Store-bought plant tokens are added to Unlocks while the store is preserved. SeenPlants is
  the natural level-reward acquisition list. With an empty store a full natural save has
  40 tokens (39 plants + SHOVEL), not all 49 plants: the nine shop plants are not free rewards.

  The script modifies exactly one selected profile in exactly one JSON file. The original
  bytes are backed up and SHA-256 checked before a same-directory temporary file atomically
  replaces the profile. The temporary and final files are parsed and checked before/after.

.PARAMETER ProfilePath
  Path to an existing roster JSON (for example a test copy of profile.json). Cannot be
  combined with -UseDefaultProfile.

.PARAMETER UseDefaultProfile
  Explicitly opt in to the real save the game uses: PVZ_PROFILE_PATH when that environment
  variable is non-empty, otherwise %APPDATA%\Godot\app_userdata\PVZGodotZP\profile.json
  (Godot's Windows user://profile.json). Never implied when ProfilePath is omitted.

.PARAMETER ProfileName
  Existing profile to edit. Defaults to the roster's Current profile. Does not switch Current.

.PARAMETER Before
  Level id (for example 2-4). Set progress to just before that level starts.

.PARAMETER ClearedThrough
  Level id (for example 2-4 or 5-10). Set progress to just after clearing that level.
  -Before and -ClearedThrough are mutually exclusive and one is required.

.PARAMETER LevelsDirectory
  Directory containing the real 1-1..5-10 JSON files. Defaults to ..\src\Data\Levels
  relative to this script. store.json and almanac.json are read from ..\GameData.

.PARAMETER Coins
  New wallet in internal coin units, 0..99999. The HUD displays x10 (99999 -> $999,990).
  Cannot be combined with -MaxCoins. Omit both to keep the existing wallet (clamped on write).

.PARAMETER MaxCoins
  Set Coins to the game's hard cap, 99999 ($999,990 in the HUD). This is NOT infinite money.

.PARAMETER ResetStore
  Clear StorePurchases to {}, set Purchases and DidntPurchasePacketUpgrade to 0, and drop
  shop-plant tokens that only came from the cleared store. Keeps the wallet unless -Coins or
  -MaxCoins is also given. This also removes the credit-slot upgrade count.

.PARAMETER AllZombiesSeen
  Replace SeenZombies with every zombie id in almanac.json (26 entries in this data set).
  Without this switch SeenZombies is preserved exactly (an absent/null list becomes []).
  This is a test convenience and is not evidence of a natural playthrough.

.PARAMETER AlmanacPopupPending
  Store true in the target profile to exercise the first-run Almanac popup. Without it the
  saved value is false. This does not by itself unlock the Almanac; Level >= 15 does.

.PARAMETER BackupDirectory
  Optional directory for the exact original-byte backup. Defaults to the profile directory.
  Backups are named <filename>.bak-yyyyMMdd-HHmmss-fff and never overwrite an older backup.

.PARAMETER DryRun
  Parse, derive and print the summary, but write nothing (no backup and no profile change).

.EXAMPLE
  .\Set-PvzProgress.ps1 -ProfilePath D:\pvz-test\active.json -Before 2-4 -DryRun
.EXAMPLE
  .\Set-PvzProgress.ps1 -ProfilePath D:\pvz-test\active.json -ClearedThrough 2-4 -AlmanacPopupPending
.EXAMPLE
  .\Set-PvzProgress.ps1 -ProfilePath D:\pvz-test\full.json -ClearedThrough 5-10 -MaxCoins -ResetStore -AllZombiesSeen
.EXAMPLE
  .\Set-PvzProgress.ps1 -UseDefaultProfile -Before 1-8 -DryRun

.NOTES
  Close the game before writing. Never run this against a live user save from a test harness.
  A backup is a recovery aid, not a substitute for using a copy. MidlevelResume is removed
  for the edited profile because a snapshot from another progress point would be stale.
#>
[CmdletBinding()]
param(
    [string]$ProfilePath,
    [switch]$UseDefaultProfile,
    [string]$ProfileName,
    [string]$Before,
    [string]$ClearedThrough,
    [string]$LevelsDirectory,
    [int]$Coins,
    [switch]$MaxCoins,
    [switch]$ResetStore,
    [switch]$AllZombiesSeen,
    [switch]$AlmanacPopupPending,
    [string]$BackupDirectory,
    [switch]$DryRun
)

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'

$MaxWallet = 99999
$coinsSpecified = $PSBoundParameters.ContainsKey('Coins')

function Has-Prop {
    param($Object, [string]$Name)
    return ($null -ne $Object -and $null -ne $Object.PSObject -and (@($Object.PSObject.Properties.Name) -contains $Name))
}

function Put-Prop {
    param($Object, [string]$Name, $Value)
    if (Has-Prop $Object $Name) { $Object.$Name = $Value }
    else { $Object | Add-Member -MemberType NoteProperty -Name $Name -Value $Value }
}

function Remove-PropIgnoreCase {
    param($Object, [string]$Name)
    $found = @($Object.PSObject.Properties | Where-Object { $_.Name -ieq $Name })
    foreach ($property in $found) { $Object.PSObject.Properties.Remove($property.Name) }
    return ($found.Count -gt 0)
}

function Get-BytesSha256 {
    param([byte[]]$Bytes)
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try { return ([System.BitConverter]::ToString($sha.ComputeHash($Bytes))).Replace('-', '') }
    finally { $sha.Dispose() }
}

function Get-FileSha256 {
    param([string]$Path)
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToUpperInvariant()
}

function ConvertFrom-Utf8Bytes {
    param([byte[]]$Bytes)
    $offset = 0
    if ($Bytes.Length -ge 3 -and $Bytes[0] -eq 0xEF -and $Bytes[1] -eq 0xBB -and $Bytes[2] -eq 0xBF) { $offset = 3 }
    $utf8 = New-Object System.Text.UTF8Encoding($false, $true)
    return $utf8.GetString($Bytes, $offset, $Bytes.Length - $offset)
}

function Read-JsonFile {
    param([string]$Path)
    try {
        $text = [System.IO.File]::ReadAllText($Path, [System.Text.Encoding]::UTF8)
        return ($text | ConvertFrom-Json)
    }
    catch { throw ("Cannot parse JSON file '" + $Path + "': " + $_.Exception.Message) }
}

function Add-Token {
    param([System.Collections.Generic.List[string]]$List, [string]$Token)
    if (-not $List.Contains($Token)) { $List.Add($Token) }
}

function Test-StringSequence {
    param($Actual, [string[]]$Expected)
    $items = @($Actual)
    if ($items.Count -ne $Expected.Count) { return $false }
    for ($i = 0; $i -lt $Expected.Count; $i++) {
        if (-not [string]::Equals([string]$items[$i], $Expected[$i], [StringComparison]::Ordinal)) { return $false }
    }
    return $true
}

function Get-ZombieIdsFromCatalog {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { throw ("AllZombiesSeen: almanac catalog missing: " + $Path) }
    $catalog = Read-JsonFile $Path
    if (-not (Has-Prop $catalog 'zombies')) { throw ("almanac catalog lacks zombies: " + $Path) }
    $ids = New-Object 'System.Collections.Generic.List[string]'
    foreach ($entry in @($catalog.zombies)) {
        if ($null -eq $entry -or -not (Has-Prop $entry 'id')) { continue }
        $id = ([string]$entry.id).Trim()
        if ($id.Length -eq 0) { continue }
        if (-not $ids.Contains($id)) { $ids.Add($id) }
    }
    if ($ids.Count -eq 0) { throw ("almanac catalog has no zombie ids: " + $Path) }
    return $ids.ToArray()
}

function Get-PurchasedPlantTokens {
    param($ExistingStorePurchases, [string]$StoreFile)
    $tokens = New-Object 'System.Collections.Generic.List[string]'
    if ($null -eq $ExistingStorePurchases) { return $tokens.ToArray() }
    if (-not (Test-Path -LiteralPath $StoreFile -PathType Leaf)) {
        $ownedKeys = @($ExistingStorePurchases.PSObject.Properties | Where-Object { try { [int]$_.Value -gt 0 } catch { $false } })
        if ($ownedKeys.Count -gt 0) { throw ("StorePurchases has owned entries but the store catalog is missing: " + $StoreFile) }
        return $tokens.ToArray()
    }
    $storeDoc = Read-JsonFile $StoreFile
    if (-not (Has-Prop $storeDoc 'items')) { throw ("store catalog lacks items: " + $StoreFile) }
    foreach ($item in @($storeDoc.items)) {
        if ($null -eq $item -or -not (Has-Prop $item 'id') -or -not (Has-Prop $item 'kind')) { continue }
        if (([string]$item.kind) -ine 'plant') { continue }
        $key = ([string]$item.id).Trim()
        $owned = $false
        foreach ($property in $ExistingStorePurchases.PSObject.Properties) {
            if ($property.Name -ieq $key) {
                try { if ([int]$property.Value -gt 0) { $owned = $true } } catch { }
            }
        }
        if (-not $owned -or -not (Has-Prop $item 'plantId')) { continue }
        $plantId = ([string]$item.plantId).Trim().ToUpperInvariant()
        if ($plantId.Length -gt 0 -and -not $tokens.Contains($plantId)) { $tokens.Add($plantId) }
    }
    return $tokens.ToArray()
}

function Assert-ResultProfile {
    param($Roster, [string]$Name, [int]$Level, [bool]$Finished, [string[]]$Unlocks,
        [string[]]$SeenPlants, [int]$CoinAmount, [long]$EarnedTotal, [bool]$Pending,
        [bool]$StoreShouldBeEmpty, [string[]]$SeenZombies, [bool]$ExpectResume)
    if (-not (Has-Prop $Roster 'Profiles')) { throw 'read-back validation: roster lacks Profiles' }
    $found = New-Object 'System.Collections.Generic.List[object]'
    foreach ($candidate in @($Roster.Profiles)) {
        if ($null -ne $candidate -and (Has-Prop $candidate 'Name') -and ([string]$candidate.Name -ieq $Name)) { $found.Add($candidate) }
    }
    if ($found.Count -ne 1) { throw ("read-back validation: expected one profile named '" + $Name + "', got " + $found.Count) }
    $p = $found[0]
    if ([int]$p.Level -ne $Level -or [bool]$p.AdventureFinished -ne $Finished) { throw 'read-back validation: Level or AdventureFinished mismatch' }
    if (-not (Test-StringSequence $p.Unlocks $Unlocks)) { throw 'read-back validation: Unlocks mismatch' }
    if (-not (Test-StringSequence $p.SeenPlants $SeenPlants)) { throw 'read-back validation: SeenPlants mismatch' }
    if (-not (Test-StringSequence $p.SeenZombies $SeenZombies)) { throw 'read-back validation: SeenZombies mismatch' }
    if ([int]$p.Coins -ne $CoinAmount) { throw 'read-back validation: Coins mismatch' }
    if ([long]$p.CoinsEarnedTotal -ne $EarnedTotal) { throw 'read-back validation: CoinsEarnedTotal mismatch' }
    if ([bool]$p.AlmanacPopupPending -ne $Pending) { throw 'read-back validation: AlmanacPopupPending mismatch' }
    if ($ExpectResume -ne (Has-Prop $p 'MidlevelResume')) { throw 'read-back validation: MidlevelResume presence mismatch' }
    if ($StoreShouldBeEmpty) {
        if (-not (Has-Prop $p 'StorePurchases') -or $null -eq $p.StorePurchases) { throw 'read-back validation: StorePurchases missing' }
        if (@($p.StorePurchases.PSObject.Properties).Count -ne 0) { throw 'read-back validation: StorePurchases is not empty' }
        if ([int]$p.Purchases -ne 0 -or [int]$p.DidntPurchasePacketUpgrade -ne 0) { throw 'read-back validation: store counters are not zero' }
    }
}

# ---------------------------------------------------------------------------- arguments
if ($MaxCoins -and $coinsSpecified) { throw 'Use -MaxCoins or -Coins, not both.' }
if ($coinsSpecified -and ($Coins -lt 0 -or $Coins -gt $MaxWallet)) {
    throw ("-Coins must be 0.." + $MaxWallet + " internal units (the game's wallet cap).")
}
$hasExplicitPath = -not [string]::IsNullOrWhiteSpace($ProfilePath)
if ($hasExplicitPath -and $UseDefaultProfile) { throw 'Use -ProfilePath or -UseDefaultProfile, not both.' }
if (-not $hasExplicitPath -and -not $UseDefaultProfile) {
    throw 'Specify an existing -ProfilePath <copy.json>, or explicitly opt in to the real save with -UseDefaultProfile. Try -DryRun first.'
}

$hasBefore = $PSBoundParameters.ContainsKey('Before')
$hasCleared = $PSBoundParameters.ContainsKey('ClearedThrough')
if ($hasBefore -and $hasCleared) { throw 'Use exactly one of -Before or -ClearedThrough.' }
if (-not $hasBefore -and -not $hasCleared) { throw 'Specify -Before <level-id> or -ClearedThrough <level-id>.' }
$pick = if ($hasCleared) { $ClearedThrough } else { $Before }
if ([string]::IsNullOrWhiteSpace($pick)) { throw 'The selected level id is empty.' }
$pick = $pick.Trim()

$resolvedPathSource = 'ProfilePath'
if ($UseDefaultProfile) {
    $override = [Environment]::GetEnvironmentVariable('PVZ_PROFILE_PATH')
    if (-not [string]::IsNullOrWhiteSpace($override)) {
        $ProfilePath = $override
        $resolvedPathSource = 'PVZ_PROFILE_PATH'
    }
    else {
        $appData = [Environment]::GetEnvironmentVariable('APPDATA')
        if ([string]::IsNullOrWhiteSpace($appData)) { $appData = [Environment]::GetFolderPath([Environment+SpecialFolder]::ApplicationData) }
        if ([string]::IsNullOrWhiteSpace($appData)) { throw 'Cannot resolve the Windows user:// data directory (APPDATA is empty).' }
        $ProfilePath = Join-Path $appData 'Godot\app_userdata\PVZGodotZP\profile.json'
        $resolvedPathSource = 'default user://profile.json'
    }
}
$ProfilePath = [System.IO.Path]::GetFullPath($ProfilePath)
if (-not (Test-Path -LiteralPath $ProfilePath -PathType Leaf)) {
    throw ("Profile not found: '" + $ProfilePath + "'. Start the game once to create it, or pass a test-copy path. This script never creates a save.")
}

# ---------------------------------------------------------------------------- real level data
if ([string]::IsNullOrWhiteSpace($LevelsDirectory)) {
    $candidates = @((Join-Path $PSScriptRoot '..\src\Data\Levels'))
    $LevelsDirectory = $candidates | Where-Object { Test-Path -LiteralPath $_ -PathType Container } | Select-Object -First 1
}
if ([string]::IsNullOrWhiteSpace($LevelsDirectory)) {
    throw 'Level data not found. Keep this script in <project>\SavePresets, or pass -LevelsDirectory <project>\src\Data\Levels.'
}
$LevelsDirectory = [System.IO.Path]::GetFullPath($LevelsDirectory)
if (-not (Test-Path -LiteralPath $LevelsDirectory -PathType Container)) { throw ("LevelsDirectory not found: '" + $LevelsDirectory + "'") }
$dataDirectory = Split-Path -Parent $LevelsDirectory
$storeFile = Join-Path $dataDirectory 'GameData\store.json'
$almanacFile = Join-Path $dataDirectory 'GameData\almanac.json'

$levelDocsRaw = New-Object 'System.Collections.Generic.List[object]'
foreach ($file in @(Get-ChildItem -LiteralPath $LevelsDirectory -Filter '*.json' -File)) {
    $docLevel = Read-JsonFile $file.FullName
    if (-not (Has-Prop $docLevel 'index') -or -not (Has-Prop $docLevel 'id')) { throw ("Level JSON lacks index/id: " + $file.FullName) }
    $levelDocsRaw.Add($docLevel)
}
if ($levelDocsRaw.Count -eq 0) { throw ("No level JSON files in " + $LevelsDirectory) }
$levelDocs = @($levelDocsRaw | Sort-Object { [int]$_.index })
$seenIndexes = New-Object 'System.Collections.Generic.HashSet[int]'
$seenLevelIds = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
for ($i = 0; $i -lt $levelDocs.Count; $i++) {
    $idx = [int]$levelDocs[$i].index
    $id = ([string]$levelDocs[$i].id).Trim()
    if ($idx -ne ($i + 1)) { throw ("Level indexes must be contiguous 1..N; found index " + $idx + " at sorted position " + ($i + 1)) }
    if ($id.Length -eq 0 -or -not $seenLevelIds.Add($id)) { throw ("Empty or duplicate level id in " + $LevelsDirectory + ": '" + $id + "'") }
    [void]$seenIndexes.Add($idx)
}
$target = $null
foreach ($lv in $levelDocs) { if (([string]$lv.id).Trim() -ieq $pick) { $target = $lv; break } }
if ($null -eq $target) { throw ("Unknown level id '" + $pick + "'. Expected one of: " + (($levelDocs | ForEach-Object { [string]$_.id }) -join ', ')) }
$clearedIndex = if ($hasCleared) { [int]$target.index } else { [int]$target.index - 1 }
$lastLevelIndex = [int]$levelDocs[$levelDocs.Count - 1].index

$natural = New-Object 'System.Collections.Generic.List[string]'
$finished = $false
foreach ($lv in $levelDocs) {
    $idx = [int]$lv.index
    if ($idx -gt $clearedIndex) { break }
    $rw = if (Has-Prop $lv 'reward') { $lv.reward } else { $null }
    if ($null -ne $rw) {
        $rewardTokens = New-Object 'System.Collections.Generic.List[string]'
        if (Has-Prop $rw 'seeds') { foreach ($tokenRaw in @($rw.seeds)) { if ($null -ne $tokenRaw) { $token = ([string]$tokenRaw).Trim().ToUpperInvariant(); if ($token.Length -gt 0) { Add-Token $rewardTokens $token } } } }
        if (Has-Prop $rw 'unlockIds') { foreach ($tokenRaw in @($rw.unlockIds)) { if ($null -ne $tokenRaw) { $token = ([string]$tokenRaw).Trim().ToUpperInvariant(); if ($token.Length -gt 0) { Add-Token $rewardTokens $token } } } }
        if ((Has-Prop $rw 'kind') -and ([string]$rw.kind -ieq 'shovel')) { Add-Token $rewardTokens 'SHOVEL' }
        foreach ($token in $rewardTokens) { Add-Token $natural $token }
    }
    if ((Has-Prop $lv 'completion') -and $null -ne $lv.completion -and (Has-Prop $lv.completion 'finishesAdventure') -and $lv.completion.finishesAdventure -eq $true) { $finished = $true }
}
$derivedLevel = if ($clearedIndex -ge $lastLevelIndex) { $lastLevelIndex } else { $clearedIndex + 1 }
$clearedId = '(none)'
if ($clearedIndex -ge 1) { foreach ($lv in $levelDocs) { if ([int]$lv.index -eq $clearedIndex) { $clearedId = [string]$lv.id; break } } }
$nextId = ''
foreach ($lv in $levelDocs) { if ([int]$lv.index -eq $derivedLevel) { $nextId = [string]$lv.id; break } }
$nextDisplay = if ($finished -and $derivedLevel -eq $lastLevelIndex) { '(adventure complete)' } else { $nextId }

# ---------------------------------------------------------------------------- read old profile
$profileBytes = [System.IO.File]::ReadAllBytes($ProfilePath)
$hashAtRead = Get-BytesSha256 $profileBytes
try { $doc = ConvertFrom-Utf8Bytes $profileBytes | ConvertFrom-Json }
catch { throw ("Profile is not valid UTF-8 JSON: '" + $ProfilePath + "': " + $_.Exception.Message) }
if ($null -eq $doc) { throw 'Profile JSON root is null.' }

$isLegacy = -not (Has-Prop $doc 'Profiles')
$originalIsRoster = -not $isLegacy
$rootOriginalVersion = $null; $rootOriginalCurrent = $null; $rootOriginalNextId = $null; $rootOriginalNextSeq = $null
if ($originalIsRoster) {
    if (Has-Prop $doc 'Version') { $rootOriginalVersion = $doc.Version }
    if (Has-Prop $doc 'Current') { $rootOriginalCurrent = [string]$doc.Current }
    if (Has-Prop $doc 'NextProfileId') { $rootOriginalNextId = $doc.NextProfileId }
    if (Has-Prop $doc 'NextUseSeq') { $rootOriginalNextSeq = $doc.NextUseSeq }
}
else {
    if (-not (Has-Prop $doc 'Name')) { throw 'Profile JSON is neither a roster (Profiles) nor a legacy single profile (Name).' }
    $legacyProfile = $doc
    $legacyName = [string]$legacyProfile.Name
    if ([string]::IsNullOrWhiteSpace($legacyName)) { throw 'Legacy profile has an empty Name.' }
    $legacyId = if (Has-Prop $legacyProfile 'Id') { [int]$legacyProfile.Id } else { 0 }
    if ($legacyId -le 0) { $legacyId = 1; Put-Prop $legacyProfile 'Id' $legacyId }
    $legacySeq = if (Has-Prop $legacyProfile 'UseSeq') { [int]$legacyProfile.UseSeq } else { 0 }
    if ($legacySeq -le 0) { $legacySeq = 1; Put-Prop $legacyProfile 'UseSeq' $legacySeq }
    $doc = [pscustomobject][ordered]@{
        Version = 1; Current = $legacyName; NextProfileId = ($legacyId + 1); NextUseSeq = ($legacySeq + 1); Profiles = [object[]]@($legacyProfile)
    }
}
$profiles = @($doc.Profiles)
if ($profiles.Count -eq 0) { throw 'Profile roster is empty; nothing to edit.' }
if ([string]::IsNullOrWhiteSpace($ProfileName)) {
    if (-not (Has-Prop $doc 'Current')) { throw 'Roster has no Current profile name.' }
    $ProfileName = [string]$doc.Current
}
if ([string]::IsNullOrWhiteSpace($ProfileName)) { throw 'Current profile name is empty; pass -ProfileName.' }
$matches = New-Object 'System.Collections.Generic.List[object]'
foreach ($candidate in $profiles) {
    if ($null -ne $candidate -and (Has-Prop $candidate 'Name') -and ([string]$candidate.Name -ieq $ProfileName)) { $matches.Add($candidate) }
}
if ($matches.Count -eq 0) { throw ("Profile '" + $ProfileName + "' not found. Names: " + (($profiles | ForEach-Object { [string]$_.Name }) -join ', ')) }
if ($matches.Count -gt 1) { throw ("Profile name '" + $ProfileName + "' is ambiguous (duplicate names in roster).") }
$profile = $matches[0]
$originalProfileName = [string]$profile.Name
$originalProfileLanguage = if (Has-Prop $profile 'Language') { $profile.Language } else { $null }
$originalProfileId = if (Has-Prop $profile 'Id') { $profile.Id } else { $null }
$originalProfileSeq = if (Has-Prop $profile 'UseSeq') { $profile.UseSeq } else { $null }

$otherSnapshots = @{}
foreach ($candidate in $profiles) {
    if (-not [object]::ReferenceEquals($candidate, $profile)) {
        $otherName = [string]$candidate.Name
        if ($otherSnapshots.ContainsKey($otherName)) { throw ("Duplicate other profile name '" + $otherName + "'; refusing to edit ambiguous roster.") }
        $otherSnapshots[$otherName] = ($candidate | ConvertTo-Json -Depth 100 -Compress)
    }
}
$otherCount = $otherSnapshots.Count

# ---------------------------------------------------------------------------- build new values
$existingStore = if (Has-Prop $profile 'StorePurchases') { $profile.StorePurchases } else { $null }
$oldStorePropertyCount = if ($null -ne $existingStore) { @($existingStore.PSObject.Properties).Count } else { 0 }
$storePlantTokens = @()
if (-not $ResetStore) { $storePlantTokens = @(Get-PurchasedPlantTokens $existingStore $storeFile) }
$unlocks = New-Object 'System.Collections.Generic.List[string]'
foreach ($token in $natural) { Add-Token $unlocks $token }
$storeTokensAdded = New-Object 'System.Collections.Generic.List[string]'
if (-not $ResetStore) {
    foreach ($token in $storePlantTokens) {
        if (-not $unlocks.Contains($token)) { $unlocks.Add($token); $storeTokensAdded.Add($token) }
    }
}

$seenZombieIds = New-Object 'System.Collections.Generic.List[string]'
if ($AllZombiesSeen) {
    foreach ($id in @(Get-ZombieIdsFromCatalog $almanacFile)) { Add-Token $seenZombieIds $id }
}
else {
    if (Has-Prop $profile 'SeenZombies') {
        if ($null -ne $profile.SeenZombies) { foreach ($id in @($profile.SeenZombies)) { if ($null -ne $id) { $text = [string]$id; if ($text.Length -gt 0) { $seenZombieIds.Add($text) } } } }
    }
}

$oldCoins = if (Has-Prop $profile 'Coins') { [int]$profile.Coins } else { 0 }
if ($MaxCoins) { $newCoins = $MaxWallet }
elseif ($coinsSpecified) { $newCoins = $Coins }
else { $newCoins = [Math]::Max(0, [Math]::Min($MaxWallet, $oldCoins)) }
$oldEarned = if (Has-Prop $profile 'CoinsEarnedTotal') { [long]$profile.CoinsEarnedTotal } else { [long]0 }
$newEarned = [long][Math]::Max([long]0, [Math]::Max($oldEarned, [long]$newCoins))

Put-Prop $profile 'Level' ([int]$derivedLevel)
Put-Prop $profile 'Unlocks' ([string[]]@($unlocks))
Put-Prop $profile 'SeenPlants' ([string[]]@($natural))
Put-Prop $profile 'AdventureFinished' ([bool]$finished)
Put-Prop $profile 'AlmanacPopupPending' ([bool]$AlmanacPopupPending)
Put-Prop $profile 'Coins' ([int]$newCoins)
Put-Prop $profile 'CoinsEarnedTotal' ([long]$newEarned)
Put-Prop $profile 'SeenZombies' ([string[]]@($seenZombieIds))
$removedResume = Remove-PropIgnoreCase $profile 'MidlevelResume'
if ($ResetStore) {
    Put-Prop $profile 'StorePurchases' ([pscustomobject]@{})
    Put-Prop $profile 'Purchases' ([int]0)
    Put-Prop $profile 'DidntPurchasePacketUpgrade' ([int]0)
}
elseif (-not (Has-Prop $profile 'StorePurchases') -or $null -eq $profile.StorePurchases) {
    Put-Prop $profile 'StorePurchases' ([pscustomobject]@{})
}

$unlockArray = [string[]]@($unlocks)
$naturalArray = [string[]]@($natural)
$zombieArray = [string[]]@($seenZombieIds)
$pendingBool = [bool]$AlmanacPopupPending
$summary = [ordered]@{
    Profile = $originalProfileName
    ProfilePath = $ProfilePath
    PathSource = $resolvedPathSource
    Mode = $(if ($hasCleared) { 'ClearedThrough' } else { 'Before' })
    Selected = $pick
    ClearedThrough = $clearedId
    NextLevelId = $nextDisplay
    Level = [int]$derivedLevel
    AdventureFinished = [bool]$finished
    UnlockCount = $unlockArray.Count
    NaturalUnlockCount = $naturalArray.Count
    NaturalPlantTokenCount = @($naturalArray | Where-Object { $_ -ne 'SHOVEL' }).Count
    StorePlantTokensAdded = [string[]]@($storeTokensAdded)
    Unlocks = $unlockArray
    SeenPlants = $naturalArray
    Coins = [int]$newCoins
    CoinsEarnedTotal = [long]$newEarned
    WalletCap = [int]$MaxWallet
    StoreReset = [bool]$ResetStore
    StorePurchasesCount = $(if ($ResetStore) { 0 } else { $oldStorePropertyCount })
    SeenZombiesPolicy = $(if ($AllZombiesSeen) { 'all' } else { 'preserved' })
    SeenZombiesCount = $zombieArray.Count
    AlmanacPopupPending = $pendingBool
    RemovedMidlevelResume = [bool]$removedResume
    MigratedLegacy = [bool]$isLegacy
    DryRun = [bool]$DryRun
}
$summary | ConvertTo-Json -Depth 8

if ($DryRun) {
    Write-Output 'DRY RUN: no file written, no backup created.'
    return
}

# ---------------------------------------------------------------------------- serialize + validate before backup
$json = $doc | ConvertTo-Json -Depth 100
$parsedNew = $null
try { $parsedNew = $json | ConvertFrom-Json } catch { throw ("Generated JSON failed validation: " + $_.Exception.Message) }
Assert-ResultProfile -Roster $parsedNew -Name $originalProfileName -Level $derivedLevel -Finished $finished -Unlocks $unlockArray -SeenPlants $naturalArray -CoinAmount $newCoins -EarnedTotal $newEarned -Pending $pendingBool -StoreShouldBeEmpty ([bool]$ResetStore) -SeenZombies $zombieArray -ExpectResume $false
foreach ($otherName in @($otherSnapshots.Keys)) {
    $rerunProfile = @($parsedNew.Profiles | Where-Object { [string]$_.Name -ieq $otherName })[0]
    if (($rerunProfile | ConvertTo-Json -Depth 100 -Compress) -cne $otherSnapshots[$otherName]) { throw ("Generated JSON changed non-target profile '" + $otherName + "'") }
}
if (@($parsedNew.Profiles).Count -ne ($otherCount + 1)) { throw 'Generated JSON changed the number of profiles.' }
if ($originalIsRoster) {
    if (-not (Has-Prop $parsedNew 'Current') -or [string]$parsedNew.Current -cne $rootOriginalCurrent) { throw 'Generated JSON changed roster Current.' }
    if ($null -ne $rootOriginalVersion -and [string]$parsedNew.Version -cne [string]$rootOriginalVersion) { throw 'Generated JSON changed roster Version.' }
    if ($null -ne $rootOriginalNextId -and [string]$parsedNew.NextProfileId -cne [string]$rootOriginalNextId) { throw 'Generated JSON changed NextProfileId.' }
    if ($null -ne $rootOriginalNextSeq -and [string]$parsedNew.NextUseSeq -cne [string]$rootOriginalNextSeq) { throw 'Generated JSON changed NextUseSeq.' }
}

# ---------------------------------------------------------------------------- backup (exact original bytes)
$backupDirResolved = if ([string]::IsNullOrWhiteSpace($BackupDirectory)) { Split-Path -Parent $ProfilePath } else { [System.IO.Path]::GetFullPath($BackupDirectory) }
if (-not (Test-Path -LiteralPath $backupDirResolved -PathType Container)) { [void](New-Item -ItemType Directory -Force -Path $backupDirResolved) }
if ((Get-FileSha256 $ProfilePath) -cne $hashAtRead) { throw 'Profile changed on disk while it was being prepared; nothing was written. Close the game and retry.' }
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$backup = $null
for ($attempt = 0; $attempt -lt 1000; $attempt++) {
    $suffix = if ($attempt -eq 0) { $stamp } else { $stamp + '-' + $attempt }
    $candidateBackup = Join-Path $backupDirResolved ((Split-Path -Leaf $ProfilePath) + '.bak-' + $suffix)
    if (Test-Path -LiteralPath $candidateBackup) { continue }
    try { [System.IO.File]::Copy($ProfilePath, $candidateBackup, $false); $backup = $candidateBackup; break }
    catch { if (Test-Path -LiteralPath $candidateBackup) { continue } else { throw } }
}
if ($null -eq $backup) { throw 'Could not allocate a unique backup filename.' }
$hashBackup = Get-FileSha256 $backup
if ($hashAtRead -cne $hashBackup) { throw ("Backup SHA-256 mismatch; no write. backup='" + $backup + "'") }
if ((Get-FileSha256 $ProfilePath) -cne $hashAtRead) { throw 'Profile changed while its backup was being made; nothing was written.' }

# ---------------------------------------------------------------------------- atomic same-directory replace + read-back
$tmp = $ProfilePath + '.tmp-' + $PID + '-' + [Guid]::NewGuid().ToString('N')
$finalHash = $null
try {
    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($tmp, $json, $utf8NoBom)
    $tmpHash = Get-FileSha256 $tmp
    $check = Read-JsonFile $tmp
    Assert-ResultProfile -Roster $check -Name $originalProfileName -Level $derivedLevel -Finished $finished -Unlocks $unlockArray -SeenPlants $naturalArray -CoinAmount $newCoins -EarnedTotal $newEarned -Pending $pendingBool -StoreShouldBeEmpty ([bool]$ResetStore) -SeenZombies $zombieArray -ExpectResume $false
    if ((Get-FileSha256 $ProfilePath) -cne $hashAtRead) { throw 'Profile changed on disk before atomic replace; original was not replaced.' }
    try { [System.IO.File]::Replace($tmp, $ProfilePath, [NullString]::Value) }
    catch { throw ("Atomic replace failed; the original profile was left in place. Close the game and retry. " + $_.Exception.Message) }
    if (Test-Path -LiteralPath $tmp) { throw 'Atomic replace reported success but the temporary file still exists.' }
    $finalHash = Get-FileSha256 $ProfilePath
    if ($finalHash -cne $tmpHash) { throw 'Final SHA-256 differs from the validated temporary file. Restore the backup if needed.' }
    $after = Read-JsonFile $ProfilePath
    Assert-ResultProfile -Roster $after -Name $originalProfileName -Level $derivedLevel -Finished $finished -Unlocks $unlockArray -SeenPlants $naturalArray -CoinAmount $newCoins -EarnedTotal $newEarned -Pending $pendingBool -StoreShouldBeEmpty ([bool]$ResetStore) -SeenZombies $zombieArray -ExpectResume $false
    if (@($after.Profiles).Count -ne ($otherCount + 1)) { throw 'Final read-back changed the number of profiles.' }
    foreach ($otherName in @($otherSnapshots.Keys)) {
        $otherAfter = @($after.Profiles | Where-Object { [string]$_.Name -ieq $otherName })[0]
        if (($otherAfter | ConvertTo-Json -Depth 100 -Compress) -cne $otherSnapshots[$otherName]) { throw ("Final read-back changed non-target profile '" + $otherName + "'.") }
    }
    $targetAfter = @($after.Profiles | Where-Object { [string]$_.Name -ieq $originalProfileName })[0]
    if ([string]$targetAfter.Name -cne $originalProfileName) { throw 'Final read-back changed target Name.' }
    if ($null -ne $originalProfileLanguage -and ([string]$targetAfter.Language -cne [string]$originalProfileLanguage)) { throw 'Final read-back changed target Language.' }
    if ($null -ne $originalProfileId -and [string]$targetAfter.Id -cne [string]$originalProfileId) { throw 'Final read-back changed target Id.' }
    if ($null -ne $originalProfileSeq -and [string]$targetAfter.UseSeq -cne [string]$originalProfileSeq) { throw 'Final read-back changed target UseSeq.' }
    if ($originalIsRoster) {
        if ([string]$after.Current -cne $rootOriginalCurrent) { throw 'Final read-back changed roster Current.' }
        if ($null -ne $rootOriginalVersion -and [string]$after.Version -cne [string]$rootOriginalVersion) { throw 'Final read-back changed roster Version.' }
        if ($null -ne $rootOriginalNextId -and [string]$after.NextProfileId -cne [string]$rootOriginalNextId) { throw 'Final read-back changed NextProfileId.' }
        if ($null -ne $rootOriginalNextSeq -and [string]$after.NextUseSeq -cne [string]$rootOriginalNextSeq) { throw 'Final read-back changed NextUseSeq.' }
    }
}
finally {
    if (Test-Path -LiteralPath $tmp) { try { [System.IO.File]::Delete($tmp) } catch { } }
}

Write-Output ("WROTE " + $ProfilePath)
Write-Output ("BACKUP " + $backup + " SHA256=" + $hashBackup)
Write-Output ("AFTER Level=" + $derivedLevel + " finished=" + $finished + " unlocks=" + $unlockArray.Count + " seenPlants=" + $naturalArray.Count + " seenZombies=" + $zombieArray.Count + " coins=" + $newCoins + " SHA256=" + $finalHash)
