param(
    [string]$GodotBin = $env:GODOT_BIN,
    [string]$ExtraArgs = ''
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if ([string]::IsNullOrWhiteSpace($GodotBin) -or -not (Test-Path -LiteralPath $GodotBin)) {
    throw 'Set GODOT_BIN or pass -GodotBin <Godot 4.8 mono console exe> (SaveGoldenProbe needs the Godot .NET runtime).'
}
if ([string]::IsNullOrWhiteSpace($env:PVZ_EN_DIR) -or [string]::IsNullOrWhiteSpace($env:PVZ_CN_DIR)) {
    throw 'Set PVZ_EN_DIR and PVZ_CN_DIR to the original game asset roots (same requirement as other probes).'
}
$run = Join-Path $root 'build\save-golden-run'
New-Item -ItemType Directory -Force -Path $run,(Join-Path $run 'appdata'),(Join-Path $run 'localappdata'),(Join-Path $run 'tmp') | Out-Null
$stdout = Join-Path $run 'stdout.log'
$stderr = Join-Path $run 'stderr.log'
$saved = @{ APPDATA=$env:APPDATA; LOCALAPPDATA=$env:LOCALAPPDATA; TEMP=$env:TEMP; TMP=$env:TMP }
try {
    # Isolate Godot user logs/caches from the real player AppData; the probe itself never opens UserProfileStore.
    $env:APPDATA = Join-Path $run 'appdata'
    $env:LOCALAPPDATA = Join-Path $run 'localappdata'
    $env:TEMP = Join-Path $run 'tmp'
    $env:TMP = Join-Path $run 'tmp'
    $argList = [System.Collections.Generic.List[string]]::new()
    foreach ($a in @('--headless','--path',$root,'--fixed-fps','60','--mute','--','--golden-saves')) { $argList.Add($a) }
    foreach ($piece in ($ExtraArgs -split ' ')) { if ($piece) { $argList.Add($piece) } }
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    $p = Start-Process -FilePath $GodotBin -ArgumentList $argList -WorkingDirectory $root -RedirectStandardOutput $stdout -RedirectStandardError $stderr -PassThru
    $timedOut = -not $p.WaitForExit(600000)
    if ($timedOut) { try { & taskkill /PID $p.Id /T /F *> $null } catch {}; try { $p.WaitForExit(5000) | Out-Null } catch {} }
    $sw.Stop()
    if ($null -eq $p.ExitCode) { try { $p.Refresh() } catch {} }
    $code = if ($timedOut) { 124 } else { $p.ExitCode }
    if (Test-Path -LiteralPath $stdout) {
        Get-Content -LiteralPath $stdout | Where-Object { $_ -match '^GOLDEN SAVE (FAIL|SUMMARY|KNOWN-REJECT)|^GOLDEN SAVE PASS ' } | Select-Object -Last 45
    }
    if ($code -ne 0 -and (Test-Path -LiteralPath $stderr)) {
        Write-Output '--- stderr tail ---'
        Get-Content -LiteralPath $stderr | Select-Object -Last 15
    }
    Write-Output ('SAVE_GOLDEN exit=' + $code + ' elapsedMs=' + $sw.ElapsedMilliseconds + ' stdout=' + $stdout)
    exit $code
}
finally {
    foreach ($k in $saved.Keys) { Set-Item -Path ('Env:' + $k) -Value $saved[$k] -ErrorAction SilentlyContinue }
}
