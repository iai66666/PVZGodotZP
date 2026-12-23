param([switch]$FixHint)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
if(-not (Test-Path (Join-Path $root 'PVZGodotZP.csproj'))) { throw 'Cannot locate PVZGodotZP repo root' }
Set-Location $root
# Only generic rule engine/data-driven code. Presentation/scene selftests and probes may mention fixtures.
$files=@()
$files += Get-ChildItem 'src/Level' -File -Filter '*.cs' | Where-Object { $_.Name -match '^LevelRuntime' -or $_.Name -match '^LevelInterpreter' -or $_.Name -match '^LevelValidator' -or $_.Name -match '^WaveBudget' }
$files += Get-ChildItem 'src/Actors','src/Core','src/Simulation' -Recurse -File -Filter '*.cs' -ErrorAction SilentlyContinue
# Ignore test-only helpers if any; Core data files may contain no literal level ids.
$files=$files | Where-Object { $_.FullName -notmatch '\\(Dev|tests)\\' }
$rx='"(?:[1-5])-(?:[0-9]|10)"'
$hits=@()
foreach($f in $files){
  $n=0
  foreach($line in Get-Content -LiteralPath $f.FullName){
    $n++
    $t=$line.Trim(); if($t.StartsWith('//')){continue}
    if($line -match $rx){ $hits += [pscustomobject]@{File=$f.FullName.Substring($root.Length+1); Line=$n; Text=$t} }
  }
}
if($hits.Count -eq 0){ "LEVEL-ID GATE PASS: no level-id string literal in generic LevelRuntime/Interpreter/Validator/WaveBudget/Actors/Core/Simulation ($($files.Count) files scanned)"; exit 0 }
'LEVEL-ID GATE FAIL: literal level ids in generic rule/actor code. Put the behavior behind data fields, not id checks:'
$hits | ForEach-Object { "  $($_.File):$($_.Line): $($_.Text)" }
exit 1
