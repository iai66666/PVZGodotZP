# W4 第四大关集成门禁实跑报告（R141 / HEAD 3bdcc78）

> 审计代理：w4-integration-gates（只读审计；未改 production / test、未 commit）  
> Timeline：tree=tree-cfd2d76d909797a1；task=integration-gates  
> 项目：D:/all/项目/PVZGodotZP  
> 审计时间：2026-12-23 23:39 ～ 2026-12-24 00:05（+08:00）  
> 受审快照：HEAD=3bdcc78afbbf5c83ead950e9ef8c1b42303e645d（2026-12-23 23:38:06 +0800，feat(r141): 4-10 Stormy Night — v3 conveyor, weather, no-fog/no-BGM, Cabbage reward）；审计开始时 `git status --porcelain` 0 行（clean）。

路径简写：`work` = `D:/all/项目/DSH工作区/work`；`runs` = `D:/all/项目/DSH工作区/runs`。所有真窗探针日志为 `runs/<tag>/run.log`，截图在同目录；Godot 为 `D:/all/Godot_v4.8-stable_mono_win64/Godot_v4.8-stable_mono_win64_console.exe`。**只把实际跑合的记为通过；未跑/未证见 §6。**

## 0. 结论速览

- 已实跑且 exit 0 / SUMMARY fail=0：build（0 error）；Core 全量 **1804/0**；capability --check current；CoordinateGate **185 files PASS**；LevelIdGate **166 files PASS**；validate-data（隔离环境，levels=50，crossIssues=0）；1-1 selftest（隔离 appdata）**239/0**；save golden **30/0**。
- W4 关卡探针 4-1..4-10（4-5 由 R146VasebreakerProbe 覆盖）**两个窗口共 18 次实跑全部 exit 0、fail=0**；4-10 R159 47/0 ×2，4-1 R143 14/0 ×2。
- W4 角色/系统探针：Fog、World4Actors、Cactus、Vasebreaker、BloverBalloon、SplitStarDigger、Pumpkin、PogoMagnet 均双窗 fail=0；Audio 67/0（真窗 800x600）；TacoEndToEnd 34/0（探针自己固定 800x600）。
- 旧 W1–W3 回归：R115（7/0×2）、R127（189/0×2）、R132KeyReward（58/0）、R137 wide（61/0）、R139Health（160/0×2，zh-Hans）、R139Wave（6/0）、R140（12/0×2）、R122ZombieAnimAudit 800x600（164/0）均 exit 0；R122 的“真 16:9 宽屏档”未成立（见 §4/§6）。
- **本轮唯一红色**：在 clean HEAD 上跑旧 `R132LittleTroubleProbe` 的 800x600 得到 **exit=1，`R132 SUMMARY pass=61 fail=4`**。根因是旧断言写死 13 只 tiny 预览，而 W4 按原版 `StageHasPool()->DUCKY_TUBE+1` 得到 14 只（多 `Z_11x1`）；属**旧探针断言待更新，不是 production 回归**。lead 随后把 `src/Dev/R132LittleTroubleProbe.cs` 的期望 13→14（working tree 修改，非本代理）；改后 800x600 与 1280x720 wide 都 **65/0**。该测试期望更新与本文档已由 lead 一并提交（commit 紧随本报告）。详见 §5。
- 未发现需要修改 production 的 FAIL。未跑/未证见 §6；能否进入“三遍独立验证”的结论见 §7。

## 1. 静态 / 数据 / 构建门禁（实际运行）

### 1.1 git 基线
- 命令：`git rev-parse HEAD; git log -1 --format='%h %ci %s'; git status --porcelain=v1`（cwd=REPO）。
- exit 0；输出：`HEAD=3bdcc78afbbf5c83ead950e9ef8c1b42303e645d`；`SUBJECT=3bdcc78 2026-12-23 23:38:06 +0800 feat(r141): 4-10 Stormy Night — v3 conveyor, weather, no-fog/no-BGM, Cabbage reward`；`STATUS_LINES=0`。
- 日志：`work/w4int-git-baseline.log`。

### 1.2 构建
- 命令：`Set-Location REPO; dotnet build PVZGodotZP.csproj --nologo`
- exit **0**；末尾原文：`103 个警告` / `0 个错误` / `已用时间 00:00:16.03` / `W4INT_BUILD_EXIT=0`。
- 日志：`work/w4int-build.log`。

### 1.3 Core 全量测试
- 命令：`dotnet test tests/PVZGodotZP.Core.Tests/PVZGodotZP.Core.Tests.csproj --nologo`
- exit **0**；原文：`已通过! - 失败:     0，通过:  1804，已跳过:     0，总计:  1804，持续时间: 12 s - PVZGodotZP.Core.Tests.dll (net10.0)`（应 1804，实际 1804）。
- 日志：`work/w4int-core-full.log`。

### 1.4 capability --check
- 命令：`dotnet run --project tools/capabilities/CapabilityReport.csproj -- --check`
- exit **0**；原文：`capability report is current (docs/CURRENT_CAPABILITIES.md + .json).`
- 日志：`work/w4int-capability-check.log`。

### 1.5 静态门禁
- `pwsh -NoProfile -File tools/fidelity/CoordinateGate.ps1` → exit **0**；原文：`COORDINATE GATE PASS: no viewport/window/screen-pixel API in actor/rule simulation files (185 files scanned)`（应 185，实际 185）。日志 `work/w4int-coordinate-gate.log`。
- `pwsh -NoProfile -File tools/fidelity/LevelIdGate.ps1` → exit **0**；原文：`LEVEL-ID GATE PASS: no level-id string literal in generic LevelRuntime/Interpreter/Validator/WaveBudget/Actors/Core/Simulation (166 files scanned)`（应 166，实际 166）。日志 `work/w4int-levelid-gate.log`。

### 1.6 validate-data（隔离 APPDATA / PVZ_STARTUP_ASSET_ROOT）
- 隔离 env：`APPDATA=work/w4int-isolated/appdata/validate`；`LOCALAPPDATA=work/w4int-isolated/localappdata/validate`；`TEMP=TMP=work/w4int-isolated/tmp/validate`；`PVZ_STARTUP_ASSET_ROOT=REPO/assets_local/generated/startup_slice`；`PVZ_EN_DIR=D:/all/Plants_Vs_Zombies_V1.0.0.1051_EN`；`PVZ_CN_DIR=D:/all/Plants_Vs_Zombies_V1.0.0.1051_CN_V2`。
- 命令：`Godot --headless --path REPO -- --validate-data`
- exit **0**；原文：`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0`
- 日志：`work/w4int-validate-data.log`（= `work/w4int-isolated/validate.stdout.log`；stderr 空）。

### 1.7 1-1 selftest（隔离 appdata）
- 隔离 env 同上，目录前缀 `work/w4int-isolated/{appdata,localappdata,tmp}/selftest`。
- 命令：`Godot --headless --path REPO -- --scene=res://src/Scenes/LevelScene.tscn --level=1-1 --selftest --mute`
- exit **0**；原文：`LEVEL SELFTEST done passes=239 failures=0`（另计 `LEVEL SELFTEST FAIL` 行=0；临时 profile 落在 `work/w4int-isolated/tmp/selftest/pvz-level-selftest-12548.json`）。
- 日志：`work/w4int-selftest-11.log`（= `work/w4int-isolated/selftest.stdout.log`）。

### 1.8 save golden
- 命令：`$env:GODOT_BIN=Godot; $env:PVZ_EN_DIR=...; $env:PVZ_CN_DIR=...; pwsh -NoProfile -File tools/save_golden/run-save-golden.ps1`（脚本自带隔离 APPDATA）。
- exit **0**；原文：`GOLDEN SAVE SUMMARY pass=30 fail=0`；`SAVE_GOLDEN exit=0 elapsedMs=39922 stdout=D:\all\项目\PVZGodotZP\build\save-golden-run\stdout.log`。
- 日志：`work/w4int-save-golden.log`；完整 stdout 在 `REPO/build/save-golden-run/stdout.log`。

## 2. W4 关卡真窗探针：4-1..4-10 at 800x600 与 1280x720（-Wide）

统一命令模板（-Locale en、-NoBuild、-TimeoutSec 300）：

```
pwsh -NoProfile -File 'D:/all/项目/DSH工作区/work/r142-chooser-rerun.ps1' -Tag <tag> -Locale en -Resolution 800x600|1280x720 (-Wide) -Scene 'res://src/Dev/<Probe>.tscn' -TimeoutSec 300 -NoBuild
```

该 runner 每个 tag 用独立 `work/appdata/<tag>` 与 fresh `PVZ_PROFILE_PATH`，写 `menu_settings.cfg`（`widescreen16x9=true` 当且仅当 -Wide），并写 `runs/<tag>/run.log`。下表全部 runs 的 META 均为 `exit=0 timedOut=False`，` FAIL ` 行计数均为 0。

| 关 | 探针场景 | 800x600: tag / exit / SUMMARY 原文 | 1280x720 -Wide: tag / exit / SUMMARY 原文 |
|---|---|---|---|
| 4-1 | R143World4Level41Probe | w4int_41_43 / 0 / `R143 LEVEL41 SUMMARY tag=w4int_41_43 pass=14 fail=0 seed=20261213` | w4int_41_169 / 0 / `R143 LEVEL41 SUMMARY tag=w4int_41_169 pass=14 fail=0 seed=20261213` |
| 4-2 | R145World4Level42Probe | w4int_42_43 / 0 / `R145 LEVEL41 SUMMARY tag=w4int_42_43 pass=14 fail=0 seed=20261213` | w4int_42_169 / 0 / `R145 LEVEL41 SUMMARY tag=w4int_42_169 pass=14 fail=0 seed=20261213` |
| 4-3 | R148World4Level43Probe | w4int_43_43 / 0 / `R148 LEVEL41 SUMMARY tag=w4int_43_43 pass=14 fail=0 seed=20261213` | w4int_43_169 / 0 / `R148 LEVEL41 SUMMARY tag=w4int_43_169 pass=14 fail=0 seed=20261213` |
| 4-4 | R149World4Level44Probe | w4int_44_43 / 0 / `R149 LEVEL41 SUMMARY tag=w4int_44_43 pass=14 fail=0 seed=20261213` | w4int_44_169 / 0 / `R149 LEVEL41 SUMMARY tag=w4int_44_169 pass=14 fail=0 seed=20261213` |
| 4-5 | R146VasebreakerProbe（4-5 无普通关卡探针） | w4int_45_43 / 0 / `R146 VASEBREAKER SUMMARY tag=w4int_45_43 pass=50 fail=0 seed=20261213` | w4int_45_169 / 0 / `R146 VASEBREAKER SUMMARY tag=w4int_45_169 pass=50 fail=0 seed=20261213` |
| 4-6 | R152World4Level46Probe | w4int_46_43 / 0 / `R152 LEVEL41 SUMMARY tag=w4int_46_43 pass=14 fail=0 seed=20261213` | w4int_46_169 / 0 / `R152 LEVEL41 SUMMARY tag=w4int_46_169 pass=14 fail=0 seed=20261213` |
| 4-7 | R154World4Level47Probe | w4int_47_43 / 0 / `R154 LEVEL41 SUMMARY tag=w4int_47_43 pass=14 fail=0 seed=20261213` | w4int_47_169 / 0 / `R154 LEVEL41 SUMMARY tag=w4int_47_169 pass=14 fail=0 seed=20261213` |
| 4-8 | R157World4Level48Probe | w4int_48_43 / 0 / `R157 LEVEL48 SUMMARY tag=w4int_48_43 pass=14 fail=0 seed=20261213` | w4int_48_169 / 0 / `R157 LEVEL48 SUMMARY tag=w4int_48_169 pass=14 fail=0 seed=20261213` |
| 4-9 | R158World4Level49Probe | w4int_49_43 / 0 / `R158 LEVEL49 SUMMARY tag=w4int_49_43 pass=13 fail=0 seed=20261213` | w4int_49_169 / 0 / `R158 LEVEL49 SUMMARY tag=w4int_49_169 pass=13 fail=0 seed=20261213` |
| 4-10 | R159World4Level410Probe | w4int_410_43 / 0 / `R159 STORMY410 SUMMARY tag=w4int_410_43 pass=47 fail=0 seed=20261213 wide=False` | w4int_410_169 / 0 / `R159 STORMY410 SUMMARY tag=w4int_410_169 pass=47 fail=0 seed=20261213 wide=True` |

附注：
- 4-1..4-9 的探针各约 13–14 项，是入口/选择/时间线/预览/战斗开局的专项探针，**不是整关通关**；4-10 R159 是 47 项专项（数据/闪电视觉/传送带首卡/雨/暂停等），也非整关 E2E。
- **4-8 800x600（w4int_48_43）stderr 异常噪音**：log 中有 7 条 `ERROR: Leaked unsafe reference to object: ():<Image#...>`、末尾 `WARNING: 7 ObjectDB instances were leaked at exit`；但该次 exit=0、`pass=14 fail=0`，且有 14 项 PASS 与截图。同项 169 未出现这些 ERROR。未把它算作 gate FAIL，如实登记供独立复验。
- 多份日志 stderr 有 Godot WARNING 及 C# backtrace（如 `WARNING: reanim 'FinalWave': no animations found, adding anim_all`）；属警告噪音，exit=0/SUMMARY 不受影响。
- 截图在 `runs/<tag>/*.png`；全部 w4int 汇总 `work/w4int-all-runs-summary.txt`（含 META/SUMMARY/faillines）；关卡汇总 `work/w4int-level-probes-summary.txt`。

## 3. W4 角色 / 系统专用探针（真窗优先）

全部用 §2 同一 runner（-Locale en, -NoBuild, -TimeoutSec 300），各 tag 的 `runs/<tag>/run.log` 为证据。

| 探针 | 800x600（tag / exit / SUMMARY 原文） | 1280x720 -Wide（tag / exit / SUMMARY 原文） |
|---|---|---|
| R141FogProbe | w4int_fog_43 / 0 / `R141 SUMMARY pass=63 fail=0 tag=w4int_fog_43 wide=False out=D:\all\项目\DSH工作区\runs\w4int_fog_43` | w4int_fog_169 / 0 / `R141 SUMMARY pass=63 fail=0 tag=w4int_fog_169 wide=True out=D:\all\项目\DSH工作区\runs\w4int_fog_169` |
| R141AudioProbe | w4int_audio / 0 / `R141AUDIO DONE checks=67 fails=0`（`R141AUDIO PROBE start display=Windows driver=WASAPI`；探针无 wide 参数） | 未跑（探针按头注释为 headless OK，无宽屏参数） |
| R142World4ActorsProbe | w4int_142_43 / 0 / `R142 SUMMARY pass=37 fail=0 tag=w4int_142_43 wide=False out=D:\all\项目\DSH工作区\runs\w4int_142_43` | w4int_142_169 / 0 / `R142 SUMMARY pass=37 fail=0 tag=w4int_142_169 wide=True out=D:\all\项目\DSH工作区\runs\w4int_142_169` |
| R144CactusProbe | w4int_144_43 / 0 / `R144 SUMMARY pass=41 fail=0 tag=w4int_144_43 wide=False out=D:\all\项目\DSH工作区\runs\w4int_144_43` | w4int_144_169 / 0 / `R144 SUMMARY pass=41 fail=0 tag=w4int_144_169 wide=True out=D:\all\项目\DSH工作区\runs\w4int_144_169` |
| R146VasebreakerProbe | w4int_45_43 / 0 / `R146 VASEBREAKER SUMMARY tag=w4int_45_43 pass=50 fail=0 seed=20261213` | w4int_45_169 / 0 / `R146 VASEBREAKER SUMMARY tag=w4int_45_169 pass=50 fail=0 seed=20261213` |
| R147BloverBalloonProbe | w4int_147_43 / 0 / `R147 SUMMARY pass=87 fail=0 tag=w4int_147_43 wide=False out=D:\all\项目\DSH工作区\runs\w4int_147_43` | w4int_147_169 / 0 / `R147 SUMMARY pass=87 fail=0 tag=w4int_147_169 wide=True out=D:\all\项目\DSH工作区\runs\w4int_147_169` |
| R150TacoEndToEndProbe | w4int_150_43 / 0 / `R150 TACO E2E SUMMARY pass=34 fail=0 tag=w4int_150_43 out=D:\all\项目\DSH工作区\runs\w4int_150_43` | 未跑：探针 `_Ready` 固定 `WindowSetSize(800,600)`（R150TacoEndToEndProbe.cs:104），无 wide 参数 |
| R151SplitStarDiggerProbe | w4int_151_43 / 0 / `R151 SUMMARY pass=32 fail=0 tag=w4int_151_43 wide=False out=D:\all\项目\DSH工作区\runs\w4int_151_43` | w4int_151_169 / 0 / `R151 SUMMARY pass=32 fail=0 tag=w4int_151_169 wide=True out=D:\all\项目\DSH工作区\runs\w4int_151_169` |
| R153PumpkinProbe | w4int_153_43 / 0 / `R153 SUMMARY pass=51 fail=0 tag=w4int_153_43 wide=False out=D:\all\项目\DSH工作区\runs\w4int_153_43` | w4int_153_169 / 0 / `R153 SUMMARY pass=51 fail=0 tag=w4int_153_169 wide=True out=D:\all\项目\DSH工作区\runs\w4int_153_169` |
| R155PogoMagnetProbe | w4int_155_43 / 0 / `R155 SUMMARY pass=29 fail=0 tag=w4int_155_43 wide=False out=D:\all\项目\DSH工作区\runs\w4int_155_43` | w4int_155_169 / 0 / `R155 SUMMARY pass=29 fail=0 tag=w4int_155_169 wide=True out=D:\all\项目\DSH工作区\runs\w4int_155_169` |

窗口核验（日志原文示例）：`R142 META tag=w4int_142_169 wide=True display=Windows visible=1066x600 window=(1280, 720)`；`R151 META ... visible=1066x600 window=(1280, 720)`；`R155 META ... visible=1066x600 window=(1280, 720)`；800 档为 visible=800x600 window=(800,600)。`work/w4int-all-runs-summary.txt` 汇总了全部 w4int 运行的 SUMMARY/META/FAILLINES。

## 4. 旧 W1–W3 历史门禁（本轮实跑部分）

| 旧门禁探针 | 本轮 800x600 | 本轮 1280x720（-Wide） | 备注 |
|---|---|---|---|
| R115SeedPacketVisualProbe | w4int_r115_43 exit0 `R115 SEED SUMMARY tag=w4int_r115_43 pass=7 fail=0` | w4int_r115_169 exit0 `R115 SEED SUMMARY tag=w4int_r115_169 pass=7 fail=0` | |
| R122ZombieAnimAuditProbe `--level=3-8` | w4int_r122b_43 exit0 `R122 META SUMMARY tag=w4int_r122b_43 level=3-8 display=800x600 viewport=800x600 pass=164 fail=0` | w4int_r122b_169 exit0 `R122 META SUMMARY tag=w4int_r122b_169 level=3-8 display=1280x720 viewport=800x600 pass=164 fail=0` | 169 只是 1280x720 窗口，viewport 仍 800x600，**不算真 16:9 宽屏**；见 §6。初跑作废见 §5-F2。 |
| R127ThreepeaterPreviewEdgeProbe | w4int_r127_43 exit0 `R127 SUMMARY tag=w4int_r127_43 pass=189 fail=0 seed=20261213 window=(800, 600) visible=(800, 600)` | w4int_r127_169 exit0 `R127 SUMMARY tag=w4int_r127_169 pass=189 fail=0 seed=20261213 window=(1280, 720) visible=(1066, 600)` | |
| R132KeyRewardProbe（--lang=en） | w4int_r132kr_43 exit0 `R132 SUMMARY pass=58 fail=0 tag=w4int_r132kr_43 lang=en out=D:\all\项目\DSH工作区\runs\w4int_r132kr_43` | 未跑（探针 `_Ready` 固定 800x600：R132KeyRewardProbe.cs:40） | |
| R132LittleTroubleProbe | **clean HEAD：w4int_r132lt_43 exit1 `R132 SUMMARY pass=61 fail=4`**；lead 更新探针后 w4int_r132lt_43b exit0 `R132 SUMMARY pass=65 fail=0` | 更新探针后 w4int_r132lt_169 exit0 `R132 SUMMARY pass=65 fail=0` | 详见 §5-F1；更新前未跑宽屏 |
| R137StoreWideProbe（-Mode wide，lang=en） | 未跑（mode=wide 针对 1280x720；本轮只跑宽档） | w4int_r137_wide exit0 `R137 SUMMARY pass=61 fail=0 mode=wide tag=w4int_r137_wide lang=en out=D:\all\项目\DSH工作区\runs\w4int_r137_wide` | 仅 mode=wide；dialog/music35/chatter/dialogfx 未跑 |
| R139HealthOverlayProbe（Locale zh-Hans） | w4int_r139h_43 exit0 `R139 SUMMARY tag=w4int_r139h_43 pass=160 fail=0 seed=20261213 language=zh-Hans resolution=(800, 600)` | w4int_r139h_169 exit0 `R139 SUMMARY tag=w4int_r139h_169 pass=160 fail=0 seed=20261213 language=zh-Hans resolution=(1280, 720)` | |
| R139FlagWaveDelayProbe | w4int_r139w_43 exit0 `R139 WAVE SUMMARY tag=w4int_r139w_43 pass=6 fail=0 seed=20261213` | 未跑 | 纯 runtime 时序，本轮只跑 800 |
| R140PoolConveyorProbe | w4int_r140_43 exit0 `R140 SUMMARY tag=w4int_r140_43 pass=12 fail=0 seed=20261213` | w4int_r140_169 exit0 `R140 SUMMARY tag=w4int_r140_169 pass=12 fail=0 seed=20261213` | |

上述旧门禁（除 R132LittleTrouble 那一项历史断言外）全部 exit 0 / fail=0。

## 5. FAIL 列表 / 复现 / 说明

### F1（唯一红，历史断言过期，非 production 回归）：R132LittleTroubleProbe 800x600 @ clean HEAD
- 运行：`pwsh -NoProfile -File work/r142-chooser-rerun.ps1 -Tag w4int_r132lt_43 -Locale en -Resolution 800x600 -Scene res://src/Dev/R132LittleTroubleProbe.tscn -TimeoutSec 300 -NoBuild` → **exit 1**，`R132 SUMMARY pass=61 fail=4`（`runs/w4int_r132lt_43/run.log`）。
- 4 条 FAIL 原文（同一根因：旧期望 13，实际 14，多 `Z_11x1`；candidate 仍 160）：
  - `R132 FAIL 3-5 street preview: capacity 15, 13 actors tiny-mix Z01x6,Z02x4,Z08x1,Z12x2, 160 candidates (first-play 20-wave budgets) detail=count=14 cap=15 cand=160 mix=Z_01x6,Z_02x4,Z_08x1,Z_11x1,Z_12x2`
  - `R132 FAIL 3-5 preview actors are tiny in the real window: 13/13 scale .5 and HP 67 (health/4) detail=n=14 scales=[0.5] hp=[67]`
  - `R132 FAIL 3-5 preview sprites: real ReanimPlayer scale .5 and corrected pivot (normal/cone/snorkel Y=52, football Y=46) detail=sprites=14 pos=[Z_01:30,52;...]`
  - `R132 FAIL 3-5 preview hold at timeline 4500 shows the 13 tiny actors in the real window detail=timeline=4500 phase=Intro zombies=14`
- 断言位置（修复前 clean HEAD）：[R132LittleTroubleProbe.cs](D:/all/项目/PVZGodotZP/src/Dev/R132LittleTroubleProbe.cs) 的 `sp.Count == 13` / `rt.StreetSlots.Count == 13`（原 227–230 行）、`previewStates.Count == 13`（原 233–234）、`sprites.Count == 13`（原 237–238）、`Snap(rt).Count(...) == 13`（原 250–251）。
- 原版证据：`docs/WORLD4_EVIDENCE_RESOLUTION.md:632`（`StageHasPool()` → `aZombieTypeCount[ZOMBIE_DUCKY_TUBE]=1`，且发生在 `aTotalZombieCount` 统计之后）、`:666`；`docs/W4_LEVEL41_R141.md:41`（“r141 street preview：StageHasPool→额外 1 只 DUCKY_TUBE(Z_11) 且不增 candidate/total”；63 行记录“整合后修复：street DUCKY/col0 的前三关 bug”）。实际 4:3 的 `LEVEL street preview actors=14 ... Z_11x1(c=0)`。
- 分类：**旧探针断言待更新，非 production 回归**。lead 随后把期望 13→14 并加入 `Z_11x1`（`git diff` 可见，working tree 的 `M src/Dev/R132LittleTroubleProbe.cs`，不是本代理改的）；lead 自跑 800x600 65/0。本代理在更新后复跑：`w4int_r132lt_43b`（800x600）exit0 `R132 SUMMARY pass=65 fail=0`，`w4int_r132lt_169`（1280x720 -Wide）exit0 `R132 SUMMARY pass=65 fail=0`。
- 注意：更新后两次跑的是 working-tree 修改版（非 clean HEAD）；独立验证前需要 lead 提交该探针更新，锁定新 HEAD。

### F2（作废运行，非产品 fail）：R122 首次调用的参数引号错误
- 本代理初跑 `w4int_r122_43`（以及随后的 `w4int_r122_169`）时，自写的 PowerShell 参数拼接缺括号，Godot 收到的是 `--scene=`（无值）+ 单独的场景路径；日志显示 `BOOT default scene: res://src/Scenes/TitleScene.tscn`，探针未启动，直到超时：`w4int_r122_43` META `exit=124 timedOut=True elapsedMs=300053`；`w4int_r122_169` 在外部超时前未写出可接受日志。目录 `runs/w4int_r122_43`、`runs/w4int_r122_169` 属作废，**不是探针/产品失败**。
- 修复调用后（正确传 `--scene=...`、`--level=3-8`）用新 tag `w4int_r122b_43` / `w4int_r122b_169` 得到 §4 的 164/0；800x600 有效；169 的 viewport 仍 800x600（旧探针不接 Widescreen 开关），故只算“1280x720 窗口下跑过”，不算真宽屏验证。

### 其余
- 除上述外，本轮实跑的所有 w4int 运行 exit=0、SUMMARY fail=0、无 ` FAIL ` 行。
- 未见/未报需要改 production 的缺陷；未修任何代码。

## 6. 未跑 / 未证 / 残余风险（不得算通过）

1. **4-10 重玩 Yeti 运行时未接**：仅 helper+单测有；`LevelRuntime` 仍对所有 profile 走首轮 20 波（30 波/Yeti index15 未接进运行时；Z_20 为 dataOnly）。见 `docs/W4_LEVEL410_R141.md:75`。本轮没有真窗 Yeti 重玩 E2E。
2. **4-10 完整通关 E2E 未跑**：未从第一波真打到 20 波结束；未实测最后 FINAL_SEED_PACKET 掉落/点击、Cabbage-pult 新植物 AwardScreen、持久化、NextLevel→5-1 待迁移路由。见 `docs/W4_LEVEL410_R141.md:76`。R159 专项 47/0 不等于整关通关。
3. 4-10：ZOMBIES_WON→FLASH_3 完整 11000ms house-entry 未实际驱动；Won/Award 后状态未验证；DrawRain 的 splash/circle reanim 未实现、雨未逐像素对照；midlevel resume 未保存 stormy/传送带剩余；暂停音频细节、conveyor 后续随机抽样未逐一定点验证；rain.png 只在 gitignore 的 assets_local（clean checkout 需重新解包）。见 `docs/W4_LEVEL410_R141.md:77-82`。
4. **R122 的真 16:9 宽屏档未证**：旧 R122ZombieAnimAuditProbe 在 1280x720 窗口下 `viewport=800x600`（不加载/不开启 Widescreen），只能确认 800x600 的 `164/0`。
5. 未跑的可选旧探针/模式：R122PlantsAnimProbe、R122ApproxFollowupProbe、R115WhackLiveProbe、R138SpeedHotkeysProbe、R139FlagWaveDelay 宽屏、R137 的 dialog/music35/chatter/dialogfx 模式、R132KeyReward 宽屏（探针固定 800x600）、R156BowlingLayerProbe 等其它本轮未列探针。
6. **R116 系列本轮未跑**：历史 `r143_r116_800` 与 `r139_r116_after4` 的 `R118 TORCH SUMMARY pass=116 fail=9` 是已知旧探针红（内容如 “TALL_NUT stays dataOnly / 3-9 pending legacy” 等旧期望，后 W4 已改变），本轮没有复跑/逐条归因，不能当作通过。
7. 4-1..4-10 本轮只跑了专项关卡探针（入口/时间线/数据/预览/部分战斗）；不是每一关的整关通关 E2E（4-4 有 R150 Taco E2E 34/0；4-10 无 full E2E）。全 50 关流程/真人输入全通关、全 HD/全语言组合（本轮主用 en，R139Health 用 zh-Hans）、全量全部 Godot 探针、性能/存档中途退出等未覆盖。
8. **三遍独立验证尚未进行**；本报告只是集成门禁。`R132LittleTroubleProbe` 期望更新与这份 report 目前未提交：working tree 会显示 `M src/Dev/R132LittleTroubleProbe.cs` + 新增本报告。

## 7. 发布门禁是否具备进入“三遍独立验证”的条件

**具备进入“三遍独立验证”的前置候选条件；不等于发布通过。** 依据：本轮实际运行的自动门禁（build / Core 1804 / capability / 两静态门 / validate / selftest 239 / golden 30）均 exit 0；W4 4-1..4-10 关卡双窗与 10 个角色系统探针（除仅 800 的 R150）实跑 fail=0；旧 W1–W3 所跑回归也全通过（R132LT 仅历史断言在更新前红，按原版源改期望后两个窗口 65/0）。

但是：**这不是发布门禁已通过**。三遍独立验证（FIDELITY_GATES §4 的 fresh 只读三席位）还没做；上文 §6 的残余未证（尤其 4-10 Yeti replay 运行时未接、4-10 full E2E 未跑、R122 真宽屏未证、旧 R116 历史红未复验）必须由三遍独立验证如实标 UNVERIFIED/FAIL，不得写成通过；若独立验证发现任一问题，打回修复并全量重跑。进入前请 lead 先提交 `src/Dev/R132LittleTroubleProbe.cs` 的 14/14 更新和本报告，使三遍验证锁定同一个 clean commit（本报告实测：clean HEAD 3bdcc78 + 更新后 working-tree 验证）。

## 8. 关键日志索引

- 静态/数据：`work/w4int-git-baseline.log`、`w4int-build.log`、`w4int-core-full.log`、`w4int-capability-check.log`、`w4int-coordinate-gate.log`、`w4int-levelid-gate.log`、`w4int-validate-data.log`、`w4int-selftest-11.log`、`w4int-save-golden.log`；隔离环境原件 `work/w4int-isolated/{validate,selftest}.{stdout,stderr}.log`。
- 汇总：`work/w4int-all-runs-summary.txt`（全部 w4int 运行）；`work/w4int-level-probes-summary.txt`；`work/w4int-role-probes-summary.txt`。
- 逐次真窗日志：`runs/w4int_*/run.log` 与同目录截图。关键 tag：关卡 `w4int_41_43`..`w4int_410_169`、`w4int_45_43/169`；角色 `w4int_fog_43/169`、`w4int_audio`、`w4int_142_43/169`、`w4int_144_43/169`、`w4int_147_43/169`、`w4int_150_43`、`w4int_151_43/169`、`w4int_153_43/169`、`w4int_155_43/169`；旧 `w4int_r115_43/169`、`w4int_r122b_43/169`、`w4int_r127_43/169`、`w4int_r132kr_43`、`w4int_r132lt_43`（红）/`w4int_r132lt_43b`（更新后）/`w4int_r132lt_169`、`w4int_r137_wide`、`w4int_r139h_43/169`、`w4int_r139w_43`、`w4int_r140_43/169`。

## 9. 双窗同 digest 数值检查（R155 / R151）

- **R155PogoMagnetProbe**：800x600（w4int_155_43）与 1280x720 -Wide（w4int_155_169）日志最后一条 DIGEST：
  - 800: `R155 DIGEST wide=False magState=27 magTimer=999580 magRate=12.682 mcompItem=10 magX=360 magY=165 p2X=391.14 p2Y=34 p2State=0 p2Alt=21.375 p2MaxAlt=59 p2Has=False p4Hp=480 p4Alt=30.775 p3Hp=480 hTall=8000`
  - 1280: `R155 DIGEST wide=True magState=27 magTimer=999580 magRate=12.682 mcompItem=10 magX=360 magY=165 p2X=391.14 p2Y=34 p2State=0 p2Alt=21.375 p2MaxAlt=59 p2Has=False p4Hp=480 p4Alt=30.775 p3Hp=480 hTall=8000`
  - 除 `wide=` 标志外**逐字段完全相等**。
- **R151SplitStarDiggerProbe**：
  - 800（w4int_151_43）: `R151 DIGEST tag=w4int_151_43 wide=False tick=817 spX=200 spMuzzle=61.6 frontHealth=50 backHealth=50 starX=280 diggerX=10.528 diggerState=37`
  - 1280（w4int_151_169）: `R151 DIGEST tag=w4int_151_169 wide=True tick=817 spX=200 spMuzzle=61.6 frontHealth=50 backHealth=50 starX=280 diggerX=10.528 diggerState=37`
  - 除 tag / wide 外**全部数值相等**（tick=817、spX=200、spMuzzle=61.6、front/back health=50、starX=280、diggerX=10.528、diggerState=37）。
- R159 的日志未输出 digest 字段（已检索），因此 digest 对照只取 R155 与 R151；不声称 R159 有 digest。

