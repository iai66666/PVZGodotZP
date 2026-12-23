param([switch]$FixHint)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$root=Split-Path -Parent (Split-Path -Parent $myInvocation.MyCommand.Path)
# (script lives at PVZGodotZP/tools/fidelity/CoordinateGate.ps1; repo root is two parents up)
$root=Split-Path -Parent (Split-Path -Parent $PSCommandPath)
if(-not (Test-Path (Join-Path $root 'PVZGodotZP.csproj'))) {
  # fallback: tests often invoke from anywhere; walk up
  $p=$PSScriptRoot
  while($p -and -not (Test-Path (Join-Path $p 'PVZGodotZP.csproj'))){ $p=Split-Path -Parent $p }
  $root=$p
}
if(-not $root){ throw 'Cannot locate PVZGodotZP repo root' }
Set-Location $root
$patterns='GetViewport\s*\(|GetVisibleRect\s*\(|WidescreenLayout\s*\.|ContentOffset\s*\(|WindowGetSize\s*\(|DisplayServer\s*\.\s*WindowGet'
# Gameplay/rule/actor-rule code must use stage-absolute coordinates only. Presentation/LevelScene/UI/Dev probes may use viewport/UI anchoring.
$paths=@('src/Actors','src/Core','src/Simulation','src/Data')
$files=@()
foreach($d in $paths){ if(Test-Path $d){ $files += Get-ChildItem $d -Recurse -File -Filter '*.cs' } }
$files += Get-ChildItem 'src/Level' -File -Filter 'LevelRuntime*.cs' -ErrorAction SilentlyContinue
$hits=@()
foreach($f in $files){
  $n=0
  foreach($line in Get-Content -LiteralPath $f.FullName){
    $n++
    $t=$line.Trim(); if($t.StartsWith('//')) { continue }
    if($line -match $patterns){ $hits += [pscustomobject]@{File=$f.FullName.Substring($root.Length+1); Line=$n; Text=$t} }
  }
}
if($hits.Count -eq 0){ "COORDINATE GATE PASS: no viewport/window/screen-pixel API in actor/rule simulation files ($($files.Count) files scanned)"; exit 0 }
'COORDINATE GATE FAIL: viewport/window/screen-pixel API found in gameplay/rule files. Game logic must use stage absolute coords (BoardGeometry, Actor.X/Y); only UI/presentation may use screen anchoring:'
$hits | ForEach-Object { "  $($_.File):$($_.Line): $($_.Text)" }
'If this is a comment or a deliberate non-gameplay presentation line, move it to a UI/Presentation file (or rename this script allowlist only with a recorded evidence card).'
exit 1
