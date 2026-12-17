#requires -Version 5.1
<#
.SYNOPSIS
  Self-contained regression tests for Set-PvzProgress.ps1. Never reads or writes the real save.
.DESCRIPTION
  Runs the editor as a child process using the current PowerShell host, against copies in a
  unique work directory. Covers DryRun immutability, real level-data milestones, backup SHA,
  atomic-write output, round-trip fields, multi-profile preservation, store preservation/reset,
  SeenZombies policies, max/selected coins, legacy migration, backups, and rejected arguments.
  Exit 0 means every check passed; exit 1 means at least one failed.
.PARAMETER LevelsDirectory
  Real level JSON directory. Defaults to ..\src\Data\Levels relative to this script.
.PARAMETER WorkDirectory
  Parent directory for generated test copies and logs. A fresh run-* child is always created.
  Defaults to the system temporary directory. Use this to keep evidence inside a work folder.
.PARAMETER KeepArtifacts
  Keep the generated run-* folder and print its path. Without it, a temporary folder is removed.
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File .\Test-SetPvzProgress.ps1
.EXAMPLE
  pwsh -NoProfile -File .\Test-SetPvzProgress.ps1 -WorkDirectory D:\pvz-test -KeepArtifacts
#>
[CmdletBinding()]
param(
    [string]$LevelsDirectory,
    [string]$WorkDirectory,
    [switch]$KeepArtifacts
)
Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'
$script:Passed = 0
$script:Failed = 0
$script:CaseNo = 0
$Editor = Join-Path $PSScriptRoot 'Set-PvzProgress.ps1'
$Fixture = Join-Path $PSScriptRoot 'fixtures\full-progress-full-coins-shop-empty.json'
$CurrentExe = (Get-Process -Id $PID).Path
if ([string]::IsNullOrWhiteSpace($LevelsDirectory)) { $LevelsDirectory = Join-Path (Split-Path -Parent $PSScriptRoot) 'src\Data\Levels' }
$LevelsDirectory = [System.IO.Path]::GetFullPath($LevelsDirectory)
$dataDirectory = Split-Path -Parent $LevelsDirectory
$almanacFile = Join-Path $dataDirectory 'GameData\almanac.json'
$storeFile = Join-Path $dataDirectory 'GameData\store.json'
$script:Utf8NoBom = New-Object System.Text.UTF8Encoding($false)

function Check {
    param([string]$Name, [bool]$Ok, [string]$Detail = '')
    if ($Ok) { $script:Passed++; Write-Host ('[PASS] ' + $Name) }
    else { $script:Failed++; Write-Host ('[FAIL] ' + $Name + $(if ($Detail) { ' -- ' + $Detail } else { '' })) -ForegroundColor Red }
}
function Read-Json {
    param([string]$Path)
    return ([System.IO.File]::ReadAllText($Path, [System.Text.Encoding]::UTF8) | ConvertFrom-Json)
}
function Write-Json {
    param([string]$Path, $Object)
    [System.IO.File]::WriteAllText($Path, ($Object | ConvertTo-Json -Depth 100), $script:Utf8NoBom)
}
function Get-Sha { param([string]$Path) return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash }
function Get-BytesText { param([string]$Path) return [Convert]::ToBase64String([System.IO.File]::ReadAllBytes($Path)) }
function Same-Strings {
    param($Actual, $Expected)
    $a = @($Actual | ForEach-Object { [string]$_ }); $b = @($Expected | ForEach-Object { [string]$_ })
    if ($a.Count -ne $b.Count) { return $false }
    for ($i = 0; $i -lt $a.Count; $i++) { if ($a[$i] -cne $b[$i]) { return $false } }
    return $true
}
function Invoke-Editor {
    param([string[]]$EditorArgs)
    $script:CaseNo++
    $stdout = Join-Path $script:RunRoot ('stdout-' + $script:CaseNo + '.txt')
    $stderr = Join-Path $script:RunRoot ('stderr-' + $script:CaseNo + '.txt')
    $all = @('-NoLogo', '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $Editor) + $EditorArgs
    $oldErrorPreference = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { & $script:CurrentExe @all > $stdout 2> $stderr }
    finally { $ErrorActionPreference = $oldErrorPreference }
    $code = $LASTEXITCODE
    $out = @([System.IO.File]::ReadAllLines($stdout, [System.Text.Encoding]::UTF8))
    $errLines = @([System.IO.File]::ReadAllLines($stderr, [System.Text.Encoding]::UTF8))
    $summary = $null; $start = -1; $end = -1
    for ($i = 0; $i -lt $out.Count; $i++) { if ($out[$i] -ceq '{') { $start = $i; break } }
    if ($start -ge 0) { for ($i = $start + 1; $i -lt $out.Count; $i++) { if ($out[$i] -ceq '}') { $end = $i; break } } }
    if ($start -ge 0 -and $end -gt $start) {
        try { $summary = (($out[$start..$end] -join "`n") | ConvertFrom-Json) } catch { $summary = $null }
    }
    return [pscustomobject]@{ ExitCode = $code; Lines = $out; Summary = $summary; ErrorText = ($errLines -join "`n"); Stdout = $stdout; Stderr = $stderr }
}
function New-Copy {
    param([string]$Source, [string]$Name)
    $dest = Join-Path $script:WorkDir $Name
    Copy-Item -LiteralPath $Source -Destination $dest -Force
    return $dest
}
function Get-BackupFiles {
    param([string]$Directory, [string]$Leaf)
    return @(Get-ChildItem -LiteralPath $Directory -Filter ($Leaf + '.bak-*') -File -ErrorAction SilentlyContinue | Sort-Object Name)
}

if (-not (Test-Path -LiteralPath $Editor -PathType Leaf)) { throw ('Editor not found: ' + $Editor) }
if (-not (Test-Path -LiteralPath $Fixture -PathType Leaf)) { throw ('Fixture not found: ' + $Fixture) }
if (-not (Test-Path -LiteralPath $LevelsDirectory -PathType Container)) { throw ('LevelsDirectory not found: ' + $LevelsDirectory) }
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$baseRoot = if ([string]::IsNullOrWhiteSpace($WorkDirectory)) { [System.IO.Path]::GetTempPath() } else { [System.IO.Path]::GetFullPath($WorkDirectory) }
if (-not (Test-Path -LiteralPath $baseRoot -PathType Container)) { [void](New-Item -ItemType Directory -Force -Path $baseRoot) }
$script:RunRoot = Join-Path $baseRoot ('r80-progress-tests-' + $stamp + '-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
$script:WorkDir = Join-Path $script:RunRoot 'files'
[void](New-Item -ItemType Directory -Force -Path $script:WorkDir)
$fixtureBefore = Get-Sha $Fixture
Write-Host ('Host: ' + $CurrentExe)
Write-Host ('Run directory: ' + $script:RunRoot)

try {
    # ---------------------------------------------------------------- actual data + fixture
    $levelDocs = @(Get-ChildItem -LiteralPath $LevelsDirectory -Filter '*.json' -File | ForEach-Object { Read-Json $_.FullName } | Sort-Object { [int]$_.index })
    Check 'real level data has 50 contiguous levels' ($levelDocs.Count -eq 50 -and [int]$levelDocs[0].index -eq 1 -and [int]$levelDocs[49].index -eq 50)
    $rewardByLevel = @{}; $finishByLevel = @{}
    foreach ($lv in $levelDocs) {
        $tokens = New-Object 'System.Collections.Generic.List[string]'
        if ($null -ne $lv.PSObject.Properties['reward'] -and $null -ne $lv.reward) {
            $rw = $lv.reward
            if ($null -ne $rw.PSObject.Properties['seeds']) { foreach ($raw in @($rw.seeds)) { $t = ([string]$raw).Trim().ToUpperInvariant(); if ($t.Length -gt 0 -and -not $tokens.Contains($t)) { $tokens.Add($t) } } }
            if ($null -ne $rw.PSObject.Properties['unlockIds']) { foreach ($raw in @($rw.unlockIds)) { $t = ([string]$raw).Trim().ToUpperInvariant(); if ($t.Length -gt 0 -and -not $tokens.Contains($t)) { $tokens.Add($t) } } }
            if ($null -ne $rw.PSObject.Properties['kind'] -and ([string]$rw.kind -ieq 'shovel') -and -not $tokens.Contains('SHOVEL')) { $tokens.Add('SHOVEL') }
        }
        $rewardByLevel[[string]$lv.id] = $tokens.ToArray()
        $finishByLevel[[string]$lv.id] = ($null -ne $lv.PSObject.Properties['completion'] -and $null -ne $lv.completion -and [bool]$lv.completion.finishesAdventure)
    }
    $naturalByCleared = @{}
    function Get-NaturalForCleared {
        param([int]$ClearedIndex)
        if ($script:naturalByCleared.ContainsKey($ClearedIndex)) { return $script:naturalByCleared[$ClearedIndex] }
        $list = New-Object 'System.Collections.Generic.List[string]'
        foreach ($lv in $script:levelDocs) { if ([int]$lv.index -gt $ClearedIndex) { break }; foreach ($t in @($script:rewardByLevel[[string]$lv.id])) { if (-not $list.Contains($t)) { $list.Add($t) } } }
        $script:naturalByCleared[$ClearedIndex] = $list.ToArray()
        return $script:naturalByCleared[$ClearedIndex]
    }
    $script:naturalByCleared = @{}
    $fixtureDoc = Read-Json $Fixture
    Check 'fixture is a one-profile Version 1 roster' ($fixtureDoc.Version -eq 1 -and @($fixtureDoc.Profiles).Count -eq 1 -and $fixtureDoc.Current -ceq 'R80 Full')
    $fp = $fixtureDoc.Profiles[0]
    Check 'fixture Level=50 and AdventureFinished=true' ([int]$fp.Level -eq 50 -and $fp.AdventureFinished -eq $true)
    Check 'fixture Unlocks is 40 natural tokens' (@($fp.Unlocks).Count -eq 40 -and (Same-Strings $fp.Unlocks (Get-NaturalForCleared 50)))
    Check 'fixture SeenPlants is 40 natural tokens' (@($fp.SeenPlants).Count -eq 40 -and (Same-Strings $fp.SeenPlants $fp.Unlocks))
    Check 'full natural tokens are 39 plants + SHOVEL' (@($fp.Unlocks | Where-Object { $_ -ne 'SHOVEL' }).Count -eq 39 -and @($fp.Unlocks) -contains 'SHOVEL')
    Check 'fixture wallet is capped 99999 internal units, earned total too' ([int]$fp.Coins -eq 99999 -and [long]$fp.CoinsEarnedTotal -eq 99999)
    Check 'fixture store is empty and unpurchased' (@($fp.StorePurchases.PSObject.Properties).Count -eq 0 -and [int]$fp.Purchases -eq 0 -and [int]$fp.DidntPurchasePacketUpgrade -eq 0)
    Check 'fixture pending=false and no MidlevelResume' ($fp.AlmanacPopupPending -eq $false -and $null -eq $fp.PSObject.Properties['MidlevelResume'])
    $catalog = Read-Json $almanacFile; $storeDoc = Read-Json $storeFile
    $allZombies = @($catalog.zombies | ForEach-Object { [string]$_.id }); $allPlants = @($catalog.plants | ForEach-Object { [string]$_.id })
    $shopPlants = @($storeDoc.items | Where-Object { [string]$_.kind -ieq 'plant' } | ForEach-Object { [string]$_.plantId })
    Check 'fixture SeenZombies is all 26 catalog ids' (@($fp.SeenZombies).Count -eq 26 -and (Same-Strings $fp.SeenZombies $allZombies))
    Check 'shop catalog has 9 plant entries and none are in the natural full save' ($shopPlants.Count -eq 9 -and @($shopPlants | Where-Object { @($fp.Unlocks) -contains $_ }).Count -eq 0)
    Check 'natural 39 + starter PEASHOOTER shows 40 of 49 catalog plants, not 49' (@($allPlants).Count -eq 49 -and (@($fp.Unlocks | Where-Object { $_ -ne 'SHOVEL' }) + @('PEASHOOTER') | Select-Object -Unique).Count -eq 40)

    # ---------------------------------------------------------------- milestones / DryRun
    $milestones = @(
        @('1-1','Before',1,0,$false), @('1-1','ClearedThrough',2,1,$false),
        @('1-4','Before',4,3,$false), @('1-4','ClearedThrough',5,4,$false),
        @('1-8','Before',8,7,$false), @('1-10','ClearedThrough',11,9,$false),
        @('2-3','ClearedThrough',14,12,$false), @('2-4','Before',14,12,$false),
        @('2-4','ClearedThrough',15,12,$false), @('2-5','Before',15,12,$false),
        @('2-5','ClearedThrough',16,13,$false), @('2-10','ClearedThrough',21,17,$false),
        @('3-4','ClearedThrough',25,20,$false), @('4-1','Before',31,25,$false),
        @('4-10','ClearedThrough',41,33,$false), @('5-4','Before',44,36,$false),
        @('5-10','Before',50,40,$false), @('5-10','ClearedThrough',50,40,$true)
    )
    $base = Read-Json $Fixture; $base.Profiles[0].Level = 1; $base.Profiles[0].Unlocks = [string[]]@(); $base.Profiles[0].AdventureFinished = $false
    foreach ($k in @('SeenPlants','SeenZombies','StorePurchases','Coins','CoinsEarnedTotal','DidntPurchasePacketUpgrade','AlmanacPopupPending')) { if ($null -ne $base.Profiles[0].PSObject.Properties[$k]) { $base.Profiles[0].PSObject.Properties.Remove($k) } }
    $basePath = Join-Path $script:WorkDir 'base.json'; Write-Json $basePath $base
    $dryPath = New-Copy $basePath 'milestones.json'
    $dryHash = Get-Sha $dryPath
    foreach ($m in $milestones) {
        $id = [string]$m[0]; $mode = [string]$m[1]; $expLevel = [int]$m[2]; $expCount = [int]$m[3]; $expFinished = [bool]$m[4]
        $lv = @($levelDocs | Where-Object { [string]$_.id -eq $id })[0]
        $cleared = if ($mode -eq 'Before') { [int]$lv.index - 1 } else { [int]$lv.index }
        $res = Invoke-Editor @('-ProfilePath', $dryPath, ('-' + $mode), $id, '-DryRun', '-LevelsDirectory', $LevelsDirectory)
        $s = $res.Summary; $natural = @(Get-NaturalForCleared $cleared)
        $ok = $res.ExitCode -eq 0 -and $null -ne $s -and [int]$s.Level -eq $expLevel -and [int]$s.UnlockCount -eq $expCount -and [int]$s.SeenPlants.Count -eq $expCount -and [bool]$s.AdventureFinished -eq $expFinished -and (Same-Strings $s.Unlocks $natural) -and (Same-Strings $s.SeenPlants $natural)
        Check ('DryRun derives ' + $mode + ' ' + $id + ' -> Level=' + $expLevel + ' tokens=' + $expCount + ' finished=' + $expFinished) $ok ($res.ErrorText + ' ' + $res.ExitCode)
    }
    Check 'all DryRuns leave the input byte-identical' ((Get-Sha $dryPath) -eq $dryHash)
    Check 'all DryRuns create no backup or temp file' (@(Get-BackupFiles $script:WorkDir 'milestones.json').Count -eq 0 -and @(Get-ChildItem -LiteralPath $script:WorkDir -Filter '*.tmp-*').Count -eq 0)
    Check 'fresh profile DryRun reports Before 1-1 has no unlocks' ([int](Invoke-Editor @('-ProfilePath', $dryPath, '-Before', '1-1', '-DryRun', '-LevelsDirectory', $LevelsDirectory)).Summary.UnlockCount -eq 0)

    # ---------------------------------------------------------------- multi-profile write, preserve store
    $orig = Read-Json $Fixture
    $target = $orig.Profiles[0]
    $target.Name = 'Target'; $target.Language = 'en'; $target.Level = 8; $target.AdventureFinished = $false; $target.Purchases = 2; $target.Id = 3; $target.UseSeq = 4
    $target.Unlocks = [string[]]@('SUNFLOWER'); $target.SeenPlants = [string[]]@('SUNFLOWER'); $target.Coins = 12345; $target.CoinsEarnedTotal = 54321; $target.DidntPurchasePacketUpgrade = 2
    $target.StorePurchases = [pscustomobject]@{ PLANT_GATLINGPEA = 1; POOL_CLEANER = 1; ODD_KEY = 2 }
    $target.SeenZombies = [string[]]@('ZOMBIE', 'CONEHEAD_ZOMBIE', 'CUSTOM')
    $target.AlmanacPopupPending = $true
    $target | Add-Member -MemberType NoteProperty -Name MidlevelResume -Value ([pscustomobject]@{ LevelId = '1-8'; Payload = 'opaque-old-snapshot'; SavedAtUtc = '2026-01-01T00:00:00Z' })
    $other = [pscustomobject][ordered]@{ Name = 'Other'; Language = 'zh-Hans'; Level = 33; Unlocks = [string[]]@('REPEATER','SHOVEL'); AdventureFinished = $true; Purchases = 3; Id = 5; UseSeq = 2; Coins = 222; CoinsEarnedTotal = 333; DidntPurchasePacketUpgrade = 1; StorePurchases = [pscustomobject]@{ POOL_CLEANER = 1 }; SeenPlants = [string[]]@('REPEATER'); SeenZombies = [string[]]@('BOSS'); AlmanacPopupPending = $false; MidlevelResume = [pscustomobject]@{ LevelId = '3-4'; Payload = 'other-resume'; SavedAtUtc = '2026-01-02T00:00:00Z' } }
    $orig.Current = 'Target'; $orig.NextProfileId = 7; $orig.NextUseSeq = 9; $orig.Profiles = [object[]]@($target, $other)
    $multiBase = Join-Path $script:WorkDir 'multi-original.json'; Write-Json $multiBase $orig; $origBytes = Get-BytesText $multiBase; $origHash = Get-Sha $multiBase
    $otherSnapshot = ($other | ConvertTo-Json -Depth 100 -Compress)
    $multi = New-Copy $multiBase 'multi.json'
    $res1 = Invoke-Editor @('-ProfilePath', $multi, '-Before', '2-4', '-Coins', '777', '-LevelsDirectory', $LevelsDirectory)
    $s1 = $res1.Summary; $w1 = Read-Json $multi; $tp1 = @($w1.Profiles | Where-Object { $_.Name -eq 'Target' })[0]; $op1 = @($w1.Profiles | Where-Object { $_.Name -eq 'Other' })[0]
    $nat14 = @(Get-NaturalForCleared 13)
    Check 'actual write Before 2-4 exits 0 and summary Level=14' ($res1.ExitCode -eq 0 -and $null -ne $s1 -and [int]$s1.Level -eq 14 -and [bool]$s1.DryRun -eq $false) $res1.ErrorText
    Check 'multi: target gone to Level14, natural tokens + preserved store GATLING_PEA' ([int]$tp1.Level -eq 14 -and $tp1.AdventureFinished -eq $false -and (Same-Strings $tp1.Unlocks (@($nat14) + @('GATLING_PEA'))) -and (Same-Strings $tp1.SeenPlants $nat14))
    Check 'multi: store purchase tokens/keys and store counters preserved' ([int]$tp1.StorePurchases.PLANT_GATLINGPEA -eq 1 -and [int]$tp1.StorePurchases.POOL_CLEANER -eq 1 -and [int]$tp1.StorePurchases.ODD_KEY -eq 2 -and [int]$tp1.Purchases -eq 2 -and [int]$tp1.DidntPurchasePacketUpgrade -eq 2)
    Check 'multi: existing wallet/earned total preserved per -Coins' ([int]$tp1.Coins -eq 777 -and [long]$tp1.CoinsEarnedTotal -eq 54321 -and [int]$s1.StorePurchasesCount -eq 3 -and (Same-Strings $s1.StorePlantTokensAdded @('GATLING_PEA')))
    Check 'multi: target MidlevelResume removed; existing SeenZombies kept; pending reset false' ($null -eq $tp1.PSObject.Properties['MidlevelResume'] -and (Same-Strings $tp1.SeenZombies @('ZOMBIE','CONEHEAD_ZOMBIE','CUSTOM')) -and $tp1.AlmanacPopupPending -eq $false -and $s1.RemovedMidlevelResume -eq $true) $res1.ErrorText
    Check 'multi: target identity preserved' ($tp1.Name -ceq 'Target' -and $tp1.Language -ceq 'en' -and [int]$tp1.Id -eq 3 -and [int]$tp1.UseSeq -eq 4)
    Check 'multi: root metadata and Current unchanged' ($w1.Version -eq 1 -and $w1.Current -ceq 'Target' -and [int]$w1.NextProfileId -eq 7 -and [int]$w1.NextUseSeq -eq 9 -and @($w1.Profiles).Count -eq 2)
    Check 'multi: Other profile is semantically identical including its MidlevelResume' ((($op1 | ConvertTo-Json -Depth 100 -Compress) -ceq $otherSnapshot) -and $null -ne $op1.MidlevelResume)
    $bak1 = @(Get-BackupFiles $script:WorkDir 'multi.json'); $h1 = Get-Sha $multi
    Check 'backup exists with exact original bytes and matching SHA' ($bak1.Count -eq 1 -and (Get-Sha $bak1[0].FullName) -ceq $origHash -and (Get-BytesText $bak1[0].FullName) -ceq $origBytes)
    Check 'stdout WROTE/BACKUP/AFTER hashes match files and final is UTF-8 without BOM' (@($res1.Lines | Where-Object { $_ -ceq ('WROTE ' + $multi) }).Count -eq 1 -and @($res1.Lines | Where-Object { $_ -like ('BACKUP ' + $bak1[0].FullName + ' SHA256=' + $origHash) }).Count -eq 1 -and @($res1.Lines | Where-Object { $_ -like ('AFTER * SHA256=' + $h1) }).Count -eq 1 -and -not ([System.IO.File]::ReadAllBytes($multi)[0] -eq 0xEF -and [System.IO.File]::ReadAllBytes($multi)[1] -eq 0xBB -and [System.IO.File]::ReadAllBytes($multi)[2] -eq 0xBF))
    Check 'no temporary file remains in profile directory' (@(Get-ChildItem -LiteralPath $script:WorkDir -Filter '*.tmp-*').Count -eq 0)

    # second write: reset store, max coins, all zombies, pending true
    $res2 = Invoke-Editor @('-ProfilePath', $multi, '-ClearedThrough', '2-4', '-AlmanacPopupPending', '-ResetStore', '-MaxCoins', '-AllZombiesSeen', '-LevelsDirectory', $LevelsDirectory)
    $s2 = $res2.Summary; $w2 = Read-Json $multi; $tp2 = @($w2.Profiles | Where-Object { $_.Name -eq 'Target' })[0]; $op2 = @($w2.Profiles | Where-Object { $_.Name -eq 'Other' })[0]
    $natCleared24 = @(Get-NaturalForCleared 14)
    Check 'second write ClearedThrough 2-4 -> Level15, natural 12, unfinished' ($res2.ExitCode -eq 0 -and [int]$tp2.Level -eq 15 -and $tp2.AdventureFinished -eq $false -and (Same-Strings $tp2.Unlocks $natCleared24) -and (Same-Strings $tp2.SeenPlants $natCleared24)) $res2.ErrorText
    Check 'ResetStore: store plant token dropped, StorePurchases={}, Purchases=0, Didnt=0' (@($tp2.StorePurchases.PSObject.Properties).Count -eq 0 -and [int]$tp2.Purchases -eq 0 -and [int]$tp2.DidntPurchasePacketUpgrade -eq 0 -and @($tp2.Unlocks) -notcontains 'GATLING_PEA' -and [bool]$s2.StoreReset -eq $true)
    Check 'MaxCoins: Coins=99999, CoinsEarnedTotal=99999, wallet cap reported' ([int]$tp2.Coins -eq 99999 -and [long]$tp2.CoinsEarnedTotal -eq 99999 -and [int]$s2.WalletCap -eq 99999)
    Check 'AllZombiesSeen replaces history with all 26 catalog ids' ((Same-Strings $tp2.SeenZombies $allZombies) -and [int]$s2.SeenZombiesCount -eq 26 -and $s2.SeenZombiesPolicy -ceq 'all')
    Check 'AlmanacPopupPending switch stores true' ($tp2.AlmanacPopupPending -eq $true -and [bool]$s2.AlmanacPopupPending -eq $true)
    Check 'second write keeps Other/root unchanged' ((($op2 | ConvertTo-Json -Depth 100 -Compress) -ceq $otherSnapshot) -and $w2.Current -ceq 'Target' -and [int]$w2.NextProfileId -eq 7 -and [int]$w2.NextUseSeq -eq 9 -and $null -eq $tp2.PSObject.Properties['MidlevelResume'])
    $bak2 = @(Get-BackupFiles $script:WorkDir 'multi.json'); $h2 = Get-Sha $multi
    $bakHasPrevious = @($bak2 | Where-Object { (Get-Sha $_.FullName) -ceq $h1 }).Count -eq 1
    Check 'second write adds a new backup of the previous state; first backup never overwritten' ($bak2.Count -eq 2 -and $bakHasPrevious -and @($bak2 | Where-Object { (Get-Sha $_.FullName) -ceq $origHash }).Count -eq 1)
    $prevBakPath = @($bak2 | Where-Object { (Get-Sha $_.FullName) -ceq $h1 })[0].FullName
    Check 'second stdout SHA matches final and backup' (@($res2.Lines | Where-Object { $_ -like ('AFTER * SHA256=' + $h2) }).Count -eq 1 -and @($res2.Lines | Where-Object { $_ -ceq ('BACKUP ' + $prevBakPath + ' SHA256=' + $h1) }).Count -eq 1) ('lines=' + @($res2.Lines | Where-Object { $_ -like 'BACKUP *' }).Count)

    # ResetStore alone keeps wallet; a clean rewrite removes legacy unlocks
    $resetOnly = New-Copy $multiBase 'reset-only.json'
    $res3 = Invoke-Editor @('-ProfilePath', $resetOnly, '-Before', '1-1', '-ResetStore', '-LevelsDirectory', $LevelsDirectory)
    $w3 = Read-Json $resetOnly; $tp3 = @($w3.Profiles | Where-Object { $_.Name -eq 'Target' })[0]
    Check 'ResetStore alone preserves wallet and earned total, removes unlocks/store/counters' ($res3.ExitCode -eq 0 -and [int]$tp3.Level -eq 1 -and @($tp3.Unlocks).Count -eq 0 -and @($tp3.SeenPlants).Count -eq 0 -and @($tp3.StorePurchases.PSObject.Properties).Count -eq 0 -and [int]$tp3.Purchases -eq 0 -and [int]$tp3.Coins -eq 12345 -and [long]$tp3.CoinsEarnedTotal -eq 54321 -and [int]$tp3.DidntPurchasePacketUpgrade -eq 0) $res3.ErrorText

    # custom backup directory + -Coins 0 with existing earned total
    $custom = New-Copy $multiBase 'custom.json'; $customBackupDir = Join-Path $script:RunRoot 'backups-custom'
    $res4 = Invoke-Editor @('-ProfilePath', $custom, '-Before', '3-1', '-Coins', '0', '-BackupDirectory', $customBackupDir, '-LevelsDirectory', $LevelsDirectory)
    $w4 = Read-Json $custom; $tp4 = @($w4.Profiles | Where-Object { $_.Name -eq 'Target' })[0]; $customBaks = @(Get-BackupFiles $customBackupDir 'custom.json')
    Check '-Coins 0 sets zero wallet but preserves larger earned total; -BackupDirectory receives exact backup' ($res4.ExitCode -eq 0 -and [int]$tp4.Coins -eq 0 -and [long]$tp4.CoinsEarnedTotal -eq 54321 -and [int]$tp4.Level -eq 21 -and $customBaks.Count -eq 1 -and (Get-Sha $customBaks[0].FullName) -ceq $origHash -and @(Get-BackupFiles $script:WorkDir 'custom.json').Count -eq 0 -and @($tp4.Unlocks) -contains 'GATLING_PEA') $res4.ErrorText

    # -ProfileName selection does not switch Current
    $otherDry = New-Copy $multiBase 'other-dry.json'; $otherDryHash = Get-Sha $otherDry
    $res5 = Invoke-Editor @('-ProfilePath', $otherDry, '-ProfileName', 'Other', '-Before', '1-1', '-DryRun', '-LevelsDirectory', $LevelsDirectory)
    Check '-ProfileName selects another existing profile in DryRun, leaves file/Current untouched' ($res5.ExitCode -eq 0 -and $res5.Summary.Profile -ceq 'Other' -and [int]$res5.Summary.Level -eq 1 -and (Get-Sha $otherDry) -ceq $otherDryHash) $res5.ErrorText

    # legacy single-profile migration
    $legacy = [pscustomobject][ordered]@{ Name = 'Old Player'; Language = 'en'; Level = 5; Unlocks = [string[]]@('SUNFLOWER'); AdventureFinished = $false; Purchases = 1; Coins = 50; SeenPlants = [string[]]@('SUNFLOWER'); SeenZombies = [string[]]@('ZOMBIE'); StorePurchases = [pscustomobject]@{ ODD_KEY = 2 }; MidlevelResume = [pscustomobject]@{ LevelId = '1-5'; Payload = 'old'; SavedAtUtc = '2026-01-03T00:00:00Z' } }
    $legacyPath = Join-Path $script:WorkDir 'legacy.json'; Write-Json $legacyPath $legacy; $legacyBytes = Get-BytesText $legacyPath; $legacyHash = Get-Sha $legacyPath
    $res6 = Invoke-Editor @('-ProfilePath', $legacyPath, '-Before', '2-4', '-Coins', '3', '-LevelsDirectory', $LevelsDirectory)
    $w6 = Read-Json $legacyPath; $lp = $w6.Profiles[0]; $legacyBak = @(Get-BackupFiles $script:WorkDir 'legacy.json')
    Check 'legacy single profile is wrapped into Version 1 roster with stable identity' ($res6.ExitCode -eq 0 -and [bool]$res6.Summary.MigratedLegacy -eq $true -and $w6.Version -eq 1 -and $w6.Current -ceq 'Old Player' -and [int]$w6.NextProfileId -eq 2 -and [int]$w6.NextUseSeq -eq 2 -and @($w6.Profiles).Count -eq 1 -and $lp.Name -ceq 'Old Player' -and [int]$lp.Id -eq 1 -and [int]$lp.UseSeq -eq 1 -and $lp.Language -ceq 'en') $res6.ErrorText
    Check 'legacy progress/coins/seen/store semantics applied; MidlevelResume cleared' ([int]$lp.Level -eq 14 -and (Same-Strings $lp.Unlocks (Get-NaturalForCleared 13)) -and (Same-Strings $lp.SeenPlants (Get-NaturalForCleared 13)) -and [int]$lp.Coins -eq 3 -and [long]$lp.CoinsEarnedTotal -eq 3 -and [int]$lp.Purchases -eq 1 -and (Same-Strings $lp.SeenZombies @('ZOMBIE')) -and [int]$lp.StorePurchases.ODD_KEY -eq 2 -and $null -eq $lp.PSObject.Properties['MidlevelResume'])
    Check 'legacy backup contains raw pre-migration bytes' ($legacyBak.Count -eq 1 -and (Get-Sha $legacyBak[0].FullName) -ceq $legacyHash -and (Get-BytesText $legacyBak[0].FullName) -ceq $legacyBytes)

    # effective default path: PVZ_PROFILE_PATH override, then APPDATA default
    $envCopy = New-Copy $basePath 'env-active.json'; $envHash = Get-Sha $envCopy
    $savedOverride = [Environment]::GetEnvironmentVariable('PVZ_PROFILE_PATH'); $savedAppData = [Environment]::GetEnvironmentVariable('APPDATA')
    try {
        $env:PVZ_PROFILE_PATH = $envCopy
        $res7 = Invoke-Editor @('-UseDefaultProfile', '-Before', '2-4', '-DryRun', '-LevelsDirectory', $LevelsDirectory)
        Check '-UseDefaultProfile follows PVZ_PROFILE_PATH (like the game), DryRun only' ($res7.ExitCode -eq 0 -and $res7.Summary.PathSource -ceq 'PVZ_PROFILE_PATH' -and $res7.Summary.ProfilePath -ceq $envCopy -and (Get-Sha $envCopy) -ceq $envHash) $res7.ErrorText
        Remove-Item Env:PVZ_PROFILE_PATH -ErrorAction SilentlyContinue
        $fakeApp = Join-Path $script:RunRoot 'fake-appdata'
        $fakeProfileDir = Join-Path $fakeApp 'Godot\app_userdata\PVZGodotZP'
        [void](New-Item -ItemType Directory -Force -Path $fakeProfileDir)
        $fakeProfile = Join-Path $fakeProfileDir 'profile.json'; Copy-Item -LiteralPath $basePath -Destination $fakeProfile -Force; $fakeHash = Get-Sha $fakeProfile
        $env:APPDATA = $fakeApp
        $res8 = Invoke-Editor @('-UseDefaultProfile', '-ClearedThrough', '2-4', '-DryRun', '-LevelsDirectory', $LevelsDirectory)
        Check '-UseDefaultProfile resolves %APPDATA%\Godot\app_userdata\PVZGodotZP\profile.json' ($res8.ExitCode -eq 0 -and $res8.Summary.PathSource -ceq 'default user://profile.json' -and $res8.Summary.ProfilePath -ceq $fakeProfile -and (Get-Sha $fakeProfile) -ceq $fakeHash) $res8.ErrorText
        $res9 = Invoke-Editor @('-UseDefaultProfile', '-ClearedThrough', '2-4', '-LevelsDirectory', $LevelsDirectory)
        Check '-UseDefaultProfile can write the isolated default path with backup' ($res9.ExitCode -eq 0 -and (Get-Sha $fakeProfile) -ne $fakeHash -and @(Get-BackupFiles $fakeProfileDir 'profile.json').Count -eq 1 -and [int](Read-Json $fakeProfile).Profiles[0].Level -eq 15) $res9.ErrorText
    }
    finally {
        if ($null -eq $savedOverride) { Remove-Item Env:PVZ_PROFILE_PATH -ErrorAction SilentlyContinue } else { $env:PVZ_PROFILE_PATH = $savedOverride }
        if ($null -eq $savedAppData) { Remove-Item Env:APPDATA -ErrorAction SilentlyContinue } else { $env:APPDATA = $savedAppData }
    }

    # regenerate from fixture: full options are idempotent
    $regen = New-Copy $Fixture 'regen.json'; $regenHash = Get-Sha $regen
    $res10 = Invoke-Editor @('-ProfilePath', $regen, '-ClearedThrough', '5-10', '-MaxCoins', '-ResetStore', '-AllZombiesSeen', '-LevelsDirectory', $LevelsDirectory)
    $regenDoc = Read-Json $regen
    Check 'fixture is idempotent under full options' ($res10.ExitCode -eq 0 -and (($regenDoc | ConvertTo-Json -Depth 100 -Compress) -ceq ($fixtureDoc | ConvertTo-Json -Depth 100 -Compress))) $res10.ErrorText
    Check 'fixture backup matches the canonical fixture file' (@(Get-BackupFiles $script:WorkDir 'regen.json').Count -eq 1 -and (Get-Sha (Join-Path $script:WorkDir (@(Get-BackupFiles $script:WorkDir 'regen.json')[0].Name))) -ceq $regenHash)

    # rejected invocations: no writes, no backup
    $bad = New-Copy $basePath 'bad.json'; $badHash = Get-Sha $bad
    $badCases = @(
        @{ N = 'missing both ProfilePath and UseDefaultProfile'; A = @('-Before','2-4') },
        @{ N = 'ProfilePath plus UseDefaultProfile'; A = @('-ProfilePath',$bad,'-UseDefaultProfile','-Before','2-4','-DryRun') },
        @{ N = 'both Before and ClearedThrough'; A = @('-ProfilePath',$bad,'-Before','2-4','-ClearedThrough','2-4','-DryRun') },
        @{ N = 'neither mode'; A = @('-ProfilePath',$bad,'-DryRun') },
        @{ N = 'unknown level id'; A = @('-ProfilePath',$bad,'-Before','6-1','-DryRun') },
        @{ N = 'negative Coins'; A = @('-ProfilePath',$bad,'-Before','2-4','-Coins','-1','-DryRun') },
        @{ N = 'Coins above 99999'; A = @('-ProfilePath',$bad,'-Before','2-4','-Coins','100000','-DryRun') },
        @{ N = 'MaxCoins plus Coins'; A = @('-ProfilePath',$bad,'-Before','2-4','-MaxCoins','-Coins','5','-DryRun') },
        @{ N = 'missing profile file (never creates one)'; A = @('-ProfilePath',(Join-Path $script:WorkDir 'does-not-exist.json'),'-Before','2-4','-DryRun') },
        @{ N = 'missing LevelsDirectory'; A = @('-ProfilePath',$bad,'-Before','2-4','-LevelsDirectory',(Join-Path $script:RunRoot 'no-levels'),'-DryRun') }
    )
    foreach ($case in $badCases) {
        $r = Invoke-Editor ($case.A + @('-LevelsDirectory', $LevelsDirectory))
        # For the explicit missing LevelsDirectory case, the trailing real path wins only if supplied twice; test it directly without the added real path.
        if ($case.N -eq 'missing LevelsDirectory') { $r = Invoke-Editor $case.A }
        Check ('reject: ' + $case.N) ($r.ExitCode -ne 0) ('exit=' + $r.ExitCode)
    }
    Check 'rejected invocations did not alter bad.json' ((Get-Sha $bad) -ceq $badHash)
    Check 'rejected invocations created no backup/temp/missing profile' (@(Get-BackupFiles $script:WorkDir 'bad.json').Count -eq 0 -and @(Get-ChildItem -LiteralPath $script:WorkDir -Filter '*.tmp-*').Count -eq 0 -and -not (Test-Path -LiteralPath (Join-Path $script:WorkDir 'does-not-exist.json')))

    Check 'canonical fixture in fixtures/ was never modified' ((Get-Sha $Fixture) -ceq $fixtureBefore)
}
finally {
    Write-Host ''
    Write-Host ('SUMMARY passed=' + $script:Passed + ' failed=' + $script:Failed)
    if ($KeepArtifacts) { Write-Host ('KEPT ' + $script:RunRoot) }
    elseif ($script:RunRoot -and (Test-Path -LiteralPath $script:RunRoot)) {
        $resolvedRun = [System.IO.Path]::GetFullPath($script:RunRoot)
        if ($resolvedRun.StartsWith([System.IO.Path]::GetFullPath($baseRoot), [StringComparison]::OrdinalIgnoreCase)) { Remove-Item -LiteralPath $resolvedRun -Recurse -Force -ErrorAction SilentlyContinue }
    }
}
if ($script:Failed -gt 0) { exit 1 }
exit 0