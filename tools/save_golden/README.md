# save_golden

Runs the r99 frozen save-replay golden gate (`src/Dev/SaveGoldenProbe.cs`).

```powershell
$env:GODOT_BIN = 'D:\all\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe'
pwsh tools/save_golden/run-save-golden.ps1
```

Requires Godot 4.8 mono and `PVZ_EN_DIR` / `PVZ_CN_DIR`. It never reads the real user profile.
Manifest, fixtures, digest and version/migration policy: `docs/SAVE_COMPATIBILITY.md`.
