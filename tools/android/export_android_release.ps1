#requires -Version 7.0
<#
.SYNOPSIS
  One-command Android release APK export for PVZGodotZP.

.DESCRIPTION
  Mirrors the v1.0.0 export pipeline:
    1. reads the version from project.godot config/version and checks the Android preset's version/name.
    2. regenerates the launcher PNGs from assets_local/generated/app_icon.ico (same ICO as the Windows EXE).
    3. regenerates android_payload/ from the three generated raw asset layers (startup_slice, widescreen_16x9, hd_texture_pack).
    4. copies a clean snapshot to an ASCII staging directory (Gradle dislikes the CJK project path).
    5. patches the installed Godot Android source template with tools/android/GodotApp.java
       (requests the highest refresh-rate Display.Mode; one-time pristine backup, idempotent).
    6. runs windowed Godot 4.8 mono: --export-release Android (never --headless: the C# editor headless import crashes).
    7. verifies the APK (aapt2 badging + tools/android/verify_apk.py) and copies it unchanged to
       <OutDir>\PVZGodotZP-v<version>.apk (default OutDir: D:\all\PVZ_ZP).

  Prerequisites: Python with Pillow, Godot 4.8 mono console + 4.8.stable.mono export templates,
  Android SDK (C:\android-sdk, build-tools 36.1.0, platform 36), JDK 17, Android debug keystore.
  See docs/evidence/v1.0.0/apk/REPORT.md for the fully recorded build environment.

.EXAMPLE
  pwsh -File tools/android/export_android_release.ps1
.EXAMPLE
  pwsh -File tools/android/export_android_release.ps1 -OutDir D:\all\PVZ_ZP -KeepStage
#>
[CmdletBinding()]
param(
    [string]$Version = '',
    [string]$GodotConsole = 'D:\all\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe',
    [string]$OutDir = 'D:\all\PVZ_ZP',
    [string]$StageRoot = '',
    [string]$JdkHome = 'C:\Program Files\Java\jdk-17',
    [string]$AndroidSdk = 'C:\android-sdk',
    [string]$BuildTools = '36.1.0',
    [switch]$KeepStage,
    [switch]$SkipVerify
)

$ErrorActionPreference = 'Stop'
$Project = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if (-not $StageRoot) { $StageRoot = Join-Path ([IO.Path]::GetTempPath()) 'pvzgodotzp-android-stage' }
$StageRoot = [IO.Path]::GetFullPath($StageRoot)
if ($StageRoot -match '[^\x20-\x7e]') { throw "StageRoot must be an ASCII path: $StageRoot" }
if ($StageRoot.TrimEnd('\') -eq $Project.TrimEnd('\')) { throw 'StageRoot must differ from the project directory.' }

$projectGodot = Get-Content (Join-Path $Project 'project.godot') -Raw -Encoding UTF8
if (-not $Version -and $projectGodot -match '(?m)^config/version="([^"]+)"') { $Version = $Matches[1] }
if (-not $Version) { throw 'No version: set [application] config/version in project.godot or pass -Version.' }
if ($projectGodot -notmatch ('(?m)^config/version="' + [regex]::Escape($Version) + '"')) { throw "project.godot config/version is not $Version" }
$presetText = Get-Content (Join-Path $Project 'export_presets.cfg') -Raw -Encoding UTF8
if ($presetText -notmatch ('(?m)^version/name="' + [regex]::Escape($Version) + '"')) { throw "export_presets.cfg Android version/name is not $Version" }
if ($presetText -notmatch '(?m)^version/code=(\d+)') { throw 'export_presets.cfg has no version/code' }
$VersionCode = $Matches[1]
if (-not (Test-Path $GodotConsole)) { throw "Godot console not found: $GodotConsole" }

$Stage = Join-Path $StageRoot 'proj'
$StageOut = Join-Path $StageRoot 'out'
$StageLogs = Join-Path $StageRoot 'logs'
New-Item -ItemType Directory -Force -Path $StageLogs, $StageOut | Out-Null
$Log = Join-Path $StageLogs 'export-release.log'

Write-Host "[1/7] Regenerate launcher icons + android payload ($Version)..."
& python (Join-Path $Project 'tools\android\make_launcher_icons.py')
if ($LASTEXITCODE -ne 0) { throw 'make_launcher_icons.py failed' }
& python (Join-Path $Project 'tools\android\make_android_payload.py') --project-root $Project
if ($LASTEXITCODE -ne 0) { throw 'make_android_payload.py failed' }

Write-Host '[2/7] Snapshot project to ASCII staging...'
if (Test-Path $Stage) { Remove-Item -Recurse -Force $Stage }
$excludeDirs = @('.git', 'work', 'docs', 'assets_local', '.godot', 'bin', 'obj', 'build', 'release', 'android_payload', 'android', 'exports', 'src\Dev') | ForEach-Object { Join-Path $Project $_ }
# src/Dev holds local-only editor probe scenes (untracked); never ship them in the release APK.
# Also drop nested C# build folders (e.g. src/Core/obj, src/Core/bin) created by a standalone
# dotnet build; otherwise a stray 0-byte obj file can leak into assets/src/ of the APK.
$excludeDirs += @('obj', 'bin', '.vs', '.idea')
& robocopy $Project $Stage /E /R:1 /W:1 /NFL /NDL /NJH /NJS /NP /XD @excludeDirs | Out-Null
if ($LASTEXITCODE -ge 8) { throw "robocopy snapshot failed ($LASTEXITCODE)" }
New-Item -ItemType Directory -Force -Path (Join-Path $Stage 'assets_local\generated\android_icons') | Out-Null
Copy-Item (Join-Path $Project 'assets_local\generated\android_icons\*') (Join-Path $Stage 'assets_local\generated\android_icons') -Force
Copy-Item (Join-Path $Project 'android_payload') (Join-Path $Stage 'android_payload') -Recurse -Force

Write-Host '[3/7] Patch installed Godot Android template (GodotApp.java display refresh-rate override)...'
& python (Join-Path $Project 'tools\android\apply_android_display_mode.py') --godot-app (Join-Path $Project 'tools\android\GodotApp.java')
if ($LASTEXITCODE -ne 0) { throw 'Android display-mode template patch failed' }

Write-Host '[4/7] Run windowed Godot --export-release Android...'
$env:JAVA_HOME = $JdkHome
$env:ANDROID_HOME = $AndroidSdk
$env:ANDROID_SDK_ROOT = $AndroidSdk
$env:GRADLE_OPTS = '-Dorg.gradle.internal.http.connectionTimeout=120000 -Dorg.gradle.internal.http.socketTimeout=120000 -Xmx2g -Dorg.gradle.daemon=true'
$env:Path = (Join-Path $JdkHome 'bin') + ';' + (Join-Path $AndroidSdk 'platform-tools') + ';' + (Join-Path $AndroidSdk ('build-tools\' + $BuildTools)) + ';' + $env:Path
$OutFile = Join-Path $StageOut ("PVZGodotZP-v$Version.apk")
if (Test-Path $OutFile) { Remove-Item $OutFile -Force }
& $GodotConsole --path $Stage --export-release 'Android' $OutFile *> $Log
$exportCode = $LASTEXITCODE
if ($exportCode -ne 0 -or -not (Test-Path $OutFile)) {
    Write-Host (Get-Content $Log -Tail 30 | Out-String)
    throw "Android export failed (exit $exportCode); see $Log"
}

Write-Host '[5/7] aapt2 badging checks...'
$aapt2 = Join-Path $AndroidSdk ('build-tools\' + $BuildTools + '\aapt2.exe')
$badging = (& $aapt2 dump badging $OutFile 2>&1 | Out-String)
$badging | Set-Content (Join-Path $StageLogs 'aapt2-badging.txt') -Encoding UTF8
if ($badging -notmatch "package: name='([^']+)' versionCode='($VersionCode)' versionName='([^']+)'") { throw 'aapt2 badging header not understood' }
$packageName = $Matches[1]
if ($Matches[2] -ne $VersionCode -or $Matches[3] -ne $Version) { throw "badging version mismatch: code=$($Matches[2]) name=$($Matches[3]) expected $VersionCode/$Version" }
if ($badging -notmatch "native-code: 'arm64-v8a'") { throw 'APK has no arm64-v8a native code' }
Write-Host ("  package={0} versionName={1} versionCode={2} arm64-v8a" -f $packageName, $Version, $VersionCode)

if (-not $SkipVerify) {
    Write-Host '[6/7] verify_apk.py (payload sha256, sparse PCK, ELF, managed DLL)...'
    & python (Join-Path $Project 'tools\android\verify_apk.py') $OutFile --source-generated (Join-Path $Project 'assets_local\generated') *> (Join-Path $StageLogs 'verify-apk.txt')
    if ($LASTEXITCODE -ne 0) { Write-Host (Get-Content (Join-Path $StageLogs 'verify-apk.txt') -Tail 20 | Out-String); throw 'APK static verification failed' }
}

Write-Host '[7/7] Copy the verified APK unchanged to the release folder...'
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$Final = Join-Path $OutDir ("PVZGodotZP-v$Version.apk")
Copy-Item $OutFile $Final -Force
$h1 = (Get-FileHash $OutFile -Algorithm SHA256).Hash; $h2 = (Get-FileHash $Final -Algorithm SHA256).Hash
if ($h1 -ne $h2) { throw 'copied APK hash mismatch' }
# Retain only the newest versioned APK in the release folder (user policy: no old APKs).
$resolvedFinal = [IO.Path]::GetFullPath($Final)
$oldApks = @(Get-ChildItem -LiteralPath $OutDir -File -Filter 'PVZGodotZP-v*.apk' |
    Where-Object { [IO.Path]::GetFullPath($_.FullName) -ine $resolvedFinal })
$cleanupFailed = @()
foreach ($oldApk in $oldApks) {
    $removedOld = $false
    for ($attempt = 0; $attempt -lt 5 -and -not $removedOld; $attempt++) {
        try {
            Remove-Item -LiteralPath $oldApk.FullName -Force -ErrorAction Stop
            $removedOld = $true
            Write-Host "  removed old APK: $($oldApk.Name)"
        } catch {
            if ($attempt -lt 4) { Start-Sleep -Milliseconds 500 }
        }
    }
    if (-not $removedOld) {
        $cleanupFailed += $oldApk.Name
        Write-Warning "old APK could not be removed (file is in use): $($oldApk.FullName) — close any file previewer and delete it manually. The new APK is valid; cleanup is non-fatal."
    }
}
if ($cleanupFailed.Count -gt 0) {
    Write-Warning "Old-APK cleanup left $($cleanupFailed -join ', '); successful export is not failed by this."
}
if (-not $KeepStage) { Write-Host "  (staging kept at $StageRoot for logs; delete it if space is needed)" }
Write-Host "OK APK=$Final bytes=$((Get-Item $Final).Length) sha256=$h2 exit=$exportCode"
