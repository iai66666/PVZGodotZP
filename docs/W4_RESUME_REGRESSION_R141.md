# R141 F-08 快照兼容回归 — R69/R70 resume 与 save golden 修复

日期：2026-12-24；基线 HEAD=`3f30b15`（工作区改动未 commit）。代理：`w4-resume-regression`；tree=`tree-cfd2d76d909797a1`（未收到任务 ID）。

## 1. 结论

R69/R70 的 midlevel resume 红灯与 save golden 3/27 红灯都是 **3f30b15 的 F-08（transition tick 跑完整 UpdateBattle）引入的真实回归**，不是探针过期、也不是旧 bug。F-08 让进入 Battle 的转场 tick 同时执行 `Tick++` 与 `BattleTick=1`，但 `ReplayMidlevelSnapshot` 仍按旧约定 `BattleStartGlobalTick = TargetTick - BattleTick` 计算冻结 Intro 等待预算，由此两个症状：

1. **新快照重放错位**：`AlignReplayFrozenIntroWait` 少补 1 个 Dave 冻结等待 tick。无 chooser 的 1-5/2-5 重放能走到 TargetTick 但 `BattleTick=4`（快照 3）→ `resume replay state mismatch ... battle=4/3`；有 chooser 的 2-x 提前 1 tick 进入 Chooser，此时 Step 是 no-op（`Phase is Chooser` 直接 return），录制的 `chooser` action 在下一 tick 永不执行 → guard 超限 `resume replay did not reach tick 1193 (now 677)`。实测 21_first 快照 `TargetTick=1193 BattleTick=3 Actions=[678:chooser]`：真实 Battle 起点 T=1191（1193-3+1），旧公式算 1190；重放在 677 到达 Chooser（live 678），与日志吻合。
2. **旧 v1 快照全部多跑 1 个战斗 tick**：旧 payload 的 `BattleTick` 不含转场 tick。F-08 后重放到同一 TargetTick 时 `BattleTick = 旧值+1`（如 `361/360`、`4/3`、`3164/3163`），r85 早期 `sun` action 因早一 tick 被拒。**修前（3f30b15 原样）实跑 `tools/save_golden/run-save-golden.ps1`：exit1 `GOLDEN SAVE SUMMARY pass=3 fail=27`。**

修复保留 F-08（不回退）：给快照加**可选 bool `BattleUpdateOnTransitionTick`**，默认 false=旧语义，新 capture 写 true 并只在 true 时序列化（`[JsonIgnore(WhenWritingDefault)]`）；旧 payload / 旧 fixtures / 旧 expected **一字未改**。`CurrentVersion` 仍为 1（additive optional field，同 r66 金币 / r69 Dave / r90 ChooserSelection / r109 WaveSpawnStaggerTicks 的先例）。

## 2. 实现

- `src/Core/Level/LevelMidlevelSnapshot.cs`：新字段 `BattleUpdateOnTransitionTick`（WhenWritingDefault → false 时 JSON 省略，legacy recapture 字节不变）。
- `src/Core/Level/LevelMidlevelCodec.cs`：新纯函数 `BattleStartGlobalTick(snapshot)` = `TargetTick - BattleTick + (Phase==Battle && BattleUpdateOnTransitionTick ? 1 : 0)`；Intro/Chooser 不加偏移。
- `src/Level/LevelRuntime.cs`：`_battleUpdateOnTransitionTick = true`（fresh/live 默认新语义）。
- `src/Level/LevelRuntime.Midlevel.cs`：
  - `TryCaptureMidlevelSnapshot` 写 `BattleUpdateOnTransitionTick = _battleUpdateOnTransitionTick`（新存档 true；从 legacy 恢复后 recapture 仍 false→省略）。
  - `ReplayMidlevelSnapshot` 开头按 snapshot 字段设置 `_battleUpdateOnTransitionTick` 并**在恢复后的会话里记住**（旧档恢复后继续新 Step 也保持旧转场约定；Chooser 旧档确认后进入 Battle 同样按旧约定）。
  - `replayShovelTutorial` 的“动作在 Battle 开始前”阈值和 `AlignReplayFrozenIntroWait` 的 expectedBattleStart 都改走 `LevelMidlevelCodec.BattleStartGlobalTick(snapshot)`。
- `src/Level/LevelRuntime.Advance.cs`：F-08 的 `if (Phase == Battle && !ranBattleStep && …)` 追加 `&& _battleUpdateOnTransitionTick`。legacy 时整块跳过且 `cutsceneFogTick` 不会被清 false，之后的 `AdvanceFogCutsceneTick → UpdateFogGridStep → stormy → ranBattleStep` 与 pre-F-08 代码路径逐行一致。fresh/live/新快照 true → F-08 行为不变（R159 双窗仍 61/0）。
- `tests/PVZGodotZP.Core.Tests/LevelMidlevelCodecR100Tests.cs`：新增 fact `TransitionTickContract_IsAdditiveOptional_AndBattleStartTickMatchesBothConventions`：legacy 缺省 false/JSON 无字段/旧公式 1190；true 时 JSON 含 true/新公式 1191；转场 tick 自身快照（BattleTick=1）回到自身；Chooser/Intro 不加偏移。
- 探针侧（不改断言、不弱化）：
  - `src/Dev/R69DaveResumeProbe.cs`：16:9 下 `HandleDaveIntroClick` 收到的应是 content-root-local 坐标，左侧 HUD 铲子按钮画在 `rect-O`；原探针直接传 `ShovelButtonRect().GetCenter()` 在 16:9 点不中（`picks=399700 digs=0`，发生在 live DriveToBattle，进入任何 resume 之前，与 F-08 无关的老探针缺口）。改为 `rect.GetCenter() - (ContentOffset.X,0)`（与 R113ShovelTutorialProbe 的 localPoint 算法一致；4:3 O=0 不变）。
  - `src/Dev/R109WaveStaggerProbe.cs`：人工“pre-r109”快照是从**当前**快照复制并只把 `WaveSpawnStaggerTicks` 置 0 的测试夹具，TargetTick/BattleTick 仍是新转场约定；补 `BattleUpdateOnTransitionTick = snap.BattleUpdateOnTransitionTick`，只让 stagger 走 legacy 维度（真实 pre-F-08 payload 两字段都缺省，两种 legacy 都会生效）。修前该探针 34 checks/1 fail（battle=5/6），修后 35/0。

## 3. 验证（全部在最终 build 上实跑）

| 项 | 结果 | 日志 |
|---|---|---|
| `dotnet build PVZGodotZP.csproj --nologo -v q` | **0 errors**，108 warnings（与 §8.3 同） | 本次会话 |
| `dotnet test tests/PVZGodotZP.Core.Tests/PVZGodotZP.Core.Tests.csproj --nologo --no-restore` | **1857 passed / 0 failed / 0 skipped**；新 fact 单跑 1/1 | `DSH工作区/work/r13resume-core-full.log` |
| `pwsh tools/save_golden/run-save-golden.ps1 -GodotBin …` | **pass=30 fail=0 exit0**（elapsedMs=41533；旧 30 全绿，含 behaviorHash；known-incompatible 仍 rejected） | `DSH工作区/work/r13resume-golden-after.log`（stdout 副本） |
| R69 800×600 `-NoBuild` | **207/207 pass**, exit0 | `DSH工作区/runs/r13resume_final_r69_43/run.log` |
| R69 1280×720 `-Wide -NoBuild` | **207/207 pass**, exit0 | `DSH工作区/runs/r13resume_final_r69_169/run.log` |
| R70 800×600 | **83/83 pass**, exit0 | `DSH工作区/runs/r13resume_final_r70_43/run.log` |
| R70 1280×720 | **83/83 pass**, exit0 | `DSH工作区/runs/r13resume_final_r70_169/run.log` |
| R159 800×600 | **61/0**, exit0 | `DSH工作区/runs/r13resume_final_r159_43/run.log` |
| R159 1280×720 | **61/0**, exit0 | `DSH工作区/runs/r13resume_final_r159_169/run.log` |
| `--validate-data`（隔离 env） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `DSH工作区/work/r13resume-validate.log` |
| 1-1 `--selftest --mute`（隔离 APPDATA） | **passes=239 failures=0**, exit0 | `DSH工作区/work/r13resume-selftest.log` |
| CoordinateGate / LevelIdGate | PASS 188 files / PASS 169 files | `DSH工作区/work/r13resume-{coordinate,levelid}-gate.log` |
| `dotnet run --project tools/capabilities/CapabilityReport.csproj -- --check` | current, exit0 | 本次会话 |

关键实测：R69 日志 `LEVEL resume replay Dave skip tick=275->278 wait=3 remaining=913 expectedBattleStart=1191` → `LEVEL resume replay ok tick=1193 timeline=11880 battle=3 …` → `LEVEL resume prompt OPEN level=2-1 tick=1193 … treePaused=True`；15_first_tutorial `… wait=5 remaining=180 expectedBattleStart=611` → `replay ok tick=613 … battle=3`。R70 `… expectedBattleStart=1194` → `replay ok tick=1196 … battle=3`。最终 capture 出的 R69 新快照（15_first_tutorial/21_first/25_whack）JSON 均含 `BattleUpdateOnTransitionTick:true`（TargetTick 613/1193/464，BattleTick 均 3）；golden fixture `2-1-dave-battle-r69.json` 仍无该字段。R69 双窗各有 2 条 `WARNING: LEVEL resume replay failed`，逐条核对是预期的负例（unknown variant / tampered captured script），对应 `R69 PASS failure:` 断言。

额外重放相关探针（4:3，冒烟）：R109WaveStagger **35/0**（`r13resume_r109_43b`）；WhackResumeR55 48/0；PlantSleepR59 58/0；FoleyResumeParityR48 13/0；FoleyResumeLiveR49 15/0；FoleyReloadR51 2/0（save 摘要）；PlantRateRngR56 44/0；PlantRngR58 30/0。日志均在 `DSH工作区/runs/r13resume_*`。

## 4. 非本轮回归 / 残余（不影响上述通过项）

- `FoleyLiveProgressR50Probe` 4:3 本次 20 checks / 4 fail：失败是墙钟相关断言（M2 第二次 300ms 暂停等）——本次 `replayMs=3`、`posN2=0.305`，历史通过日志为 `replayMs=270`、`posN2=0.374`，0.755s 语音在本次快照时只播 0.305s，300ms 后未播完；后续 CHAIN 等为级联。该探针用合成 1 行关卡（无 Dave/无对齐路径），与 F-08/本修复无关，属探针时序易碎；未改。
- `AudioRngR45Probe` 4:3 33 checks / 1 fail：`bad=[vase_breaking:missing,pogo_zombie:missing,magnetshroom:missing]` —— 目录新增的 4-5 相关 cue 未登记进 AudioDirector.Cues，与本轮无关的既有目录漂移；未改。
- 未复跑全部 40 个旧真窗探针（只复跑 R159×2 与上述重放类）；本修复对 fresh/live 走 `_battleUpdateOnTransitionTick=true` 原路径，无行为变化。
- 改动未 commit；未改任何 fixtures / manifest / expected。

## 5. 改动文件

`src/Core/Level/LevelMidlevelSnapshot.cs`、`src/Core/Level/LevelMidlevelCodec.cs`、`src/Level/LevelRuntime.cs`、`src/Level/LevelRuntime.Advance.cs`、`src/Level/LevelRuntime.Midlevel.cs`、`src/Dev/R69DaveResumeProbe.cs`、`src/Dev/R109WaveStaggerProbe.cs`、`tests/PVZGodotZP.Core.Tests/LevelMidlevelCodecR100Tests.cs`、`docs/W4_RESUME_REGRESSION_R141.md`、`docs/W4_LEVEL410_R141.md`、`docs/SAVE_COMPATIBILITY.md`。
