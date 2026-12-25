# W5-M3 第十轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m3-review10-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review10`（lead 派工：w5-m3-review10，角度=W5-M3第十轮视觉/坐标/宽屏）。
> 项目：`D:\all\项目\PVZGodotZP`；审定基线 **HEAD=`a7f0930dc2b72b092aac4fa4ae8dfd4089a0650b`（`a7f0930`，W5-M3 第九轮复审全修 R114）**。开工 `git status --porcelain` 为空；本席只读 production/test/data，未 commit；仓内只新增本文件。
> 证据根=`D:\all\项目\DSH工作区`（下文相对路径默认相对此根）；原版对照=`work\pvz_research\_src\PvZ-Portable\src`（“源”，`Lawn\Zombie.cpp`、`PvzpLib\Reanimator.cpp`）。

已读/核对：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §0/§2/§8（首通范围、§8.12 磁力×Z22 defer）；`W5_M3_R105..R114.md`（R114 全文、R113/R109 相关段）；`INDEPENDENT_W5_M3_REVIEW1..9_VISUAL_R141.md` 结论（R9 全文）与 R9 MECH/DATA 结论；`W5_M2_REVIEW15..17` 结论；`git show HEAD` 全部 R114 源码/探针/测试 diff；源 `Zombie.cpp` 4074-4109 / 6754-6764 / 6800-6822 / 4076-4086、`Reanimator.cpp` 427-465 / 505-509 / 1065-1073 / 1083-1100 / 1335-1345 / 557-573；项目 `WalkerComponent.cs` 171-220 / 298-420 / 940-1015、`ActorSprite.cs` 1352-1380、`PlantZombieActors.cs` 2273-2289 / 2344-2418、`LadderComponent.cs` 148-218、`ReanimPlayer.cs` 1425-1516 / 1543-1575、`Actor.cs` 732-748、`ActorSimulation.cs` 234-469 / 1532-1549、`PlantStackRules.cs` 294-361、`LevelRuntime.Advance.cs` 46-235。

范围：只验 5-3 / 5-2 / 5-1 / R114 近期改动；**首通**范围；W5 finished-adventure replay 按 `WORLD5_SCOPE` 明确 deferred；磁力吸 Z22 按 §8.12 lead 裁定 defer 到 M4 前、不阻断 M3、未改、不声称已修；未重扫 4-1 之前或第四大关旧全量。

## 0. 结论（先给 lead）

**PASS（W5-M3 第十轮 视觉 / 坐标 / 宽屏席，审定 HEAD a7f0930，首通范围）— 未发现新的产品级 FAIL（本轮新 FAIL=0）。**

- **R9-VIS-01（Z_22 PLACING 同 tick 缺 `UpdateReanim`）经 fresh 官方双窗 + 本席独立真窗探针全 50 tick 复验成立**：T0 `anim_placeladder cursor=0.22 blend=9 remaining=50`、T1 `.44/8` … T49 `cursor=11.0(末帧)/blend=0/remaining=1`，T+50 仍 `AddALadder`（placedAt=50）并开始爬梯，`placingStates=50` 未变，T0 X 不动；同一 tick 重复 `SyncVisualFrame` 不重复扣 blend（幂等，停在 9）。
- **R114 的 pre-beat HeadDropped→Walking 恢复在真实呈现层复验成立**（fresh 800/1280 同值）：触发 Step 结束前已由 `Actor.Tick(host)` 内的 `SyncVisualFrame` 消费 `WalkHardCutPending/ClearWalkBlendPending`（`Actor.cs:745-746`）；真实 Body 当 tick 即切回原 `anim_walk`/`anim_walk2`、`HasActiveBlend=false`、`Cursor==WalkLocalFrame`、local 前进 perTick、X 按下一次 `_ground` gait 下降；**warm 与 chilled（rate 恰为 0.5×；gait 同步减半）** 两种都成立；后续 12 tick 保持 Walking、无吃相/blend 残留、wallHP 不变。
- **新角度（R114 未覆盖的入口）：Z_22 携梯正在吃 SUNFLOWER、同格补种 PUMPKIN → 梯目标出现 → `StopEating()+StartWalkAnim(20)` 同 tick 直接进 PLACING**。fresh 真窗实测 T0 `anim_placeladder cursor=.22 blend=9 remaining=50`、T1 `.44/8`、后续 49 tick 全对、50 placing states 后 AddALadder/爬梯正确。**并核对了该路径的 blend 快照**：源第二次 `StartBlend(10)` 的 `GetCurrentTransform` 因上一次 `StartBlend(20)` 的 counter=20→factor=1.0 而折叠回“吃相快照”，与项目 `StartBlend(10)` 在吃相上折叠旧 blend 的结果一致（`Reanimator.cpp:557-573` `GetCurrentTransform`），**不是新差异**。
- **fresh 官方六跑全绿**：R105 5-3 **82/0 ×2**（800/1280-Wide）；R93 5-2 **136/0 ×2**；R49 5-1 **144/0 ×2**（VALUES 91/0，digest `9C054AD5209480E2` len1068 未变）；双窗 M3 的 83 条 PASS/SUMMARY 行归一后 diff=0。Core **1985/0/0**；CoordinateGate PASS(205) / LevelIdGate PASS(185) / `git diff --check HEAD~1 HEAD` exit0。
- 5-3 UI 视觉/宽屏：fresh 10 张截图，**01–04 与 R9 逐字节相同**（800 与 1280 两侧各自同）；**只有 05 变**（R114 在 05 之前追加了新的 pre-beat headless 场景，状态不同所致，已目检 800+1280 构图正常、无白边/撕裂/越框/错位）；800 `root=(0,0) visible=(800,600) clip=True`，1280 `root=(133,0) visible=(1066,600) clip=False`，两窗 83 行同值。

## 1. 本轮 fresh 官方双窗证据（本席实跑）

Runner=`work\r142-chooser-rerun.ps1`；M2 用同 R9 的 locale-neutral 副本 `work\r142-chooser-rerun-r13data.ps1`（只少 locale/lang 注入，与 R9 同文件 4208 B）。全部 Godot `--mute`。驱动 `work\w5-m3-review10-visual-r141\run-official.ps1`；回执 `official-runs.txt`（6 条 `rc=0` + `ALL_RUNS_DONE`，1027 B，SHA256 `48E966004613F449D41E80FD62EE0C188CB8FD10FEDCA695A30108F2B8E1B2F1`）。800 首跑由 runner 执行 `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly`；其余 5 跑 `-NoBuild` 复用同一次构建输出。

| 检查 | 结果 | 证据（相对 DSH工作区）及 SHA256 |
| --- | --- | --- |
| `R105W5M3Probe` 800×600 | exit0；**82 pass / 0 fail**；805 行；`:32` root=(0,0) size=(800,600) visible=(800,600) clip=True；SUMMARY `:617` | `runs\w5m3r10vis_800\run.log`，119893 B，`BAB7906F79E8CBBD180A38A84F7D8E214BBCE192F49705C2B163B0AE12C2E733`；5 PNG |
| `R105W5M3Probe` 1280×720-Wide | exit0；**82 pass / 0 fail**；802 行；`:32` root=(133,0) size=(800,600) visible=(1066,600) clip=False；SUMMARY `:617` | `runs\w5m3r10vis_1280\run.log`，119540 B，`9ECD826A9C03422350A96EE68218D9815DAF2E87091E527CCFE3A89C5F577381`；5 PNG |
| `R93W5M2Probe` 800×600 | exit0；**136 pass / 0 fail**；3949 行 | `runs\w5m3r10vis_m2_800\run.log`，599000 B，`3F7C8D9857277E9F90A1796FC29E410657F9B3FEF5D37EF4AEC2B87B1BCB6047` |
| `R93W5M2Probe` 1280×720-Wide | exit0；**136 pass / 0 fail**；3949 行 | `runs\w5m3r10vis_m2_1280\run.log`，598795 B，`3CFB378F805428EA7A6766DDBF55CCDBE0D5A67CDF2C0E4316FA5714C63E9C60` |
| `R49W5M1Probe` 800×600 | exit0；**144 pass / 0 fail**；VALUES **91/0**；digest `9C054AD5209480E2` len1068；3083 行 | `runs\w5m3r10vis_m1_800\run.log`，429001 B，`636BD9644DE1200C4E55A7D9133D10948DC150CA1C83730D265FF89ECB34131D` |
| `R49W5M1Probe` 1280×720-Wide | exit0；**144 pass / 0 fail**；VALUES 91/0 同值；同 digest/len；3080 行 | `runs\w5m3r10vis_m1_1280\run.log`，429014 B，`9C10E5DBDF9CBC9A6A35034AAC8E6291EC8A78239568952903D10985E8656F8E` |
| `dotnet test tests\PVZGodotZP.Core.Tests ... -c Debug --no-build --nologo` | exit0；**通过 1985，失败 0，跳过 0**；21 s | `work\w5-m3-review10-visual-r141\core-test.log`（334 B，`AD61E1532AD6B66AD40CD52BC9327A67DBCA25DF0B88C001F1DA3F205633CF4F`） |
| 静态门禁 / diff | CoordinateGate PASS（205 files）；LevelIdGate PASS（185 files）；`git diff --check HEAD~1 HEAD` exit0 | `coord-gate.log`（110 B，`8DBEC905EE1A9E4B4E4148A561EBEA7942F9AF18B0DE1EA97AFE52043AB8A42F`）、`levelid-gate.log`（148 B，`76579964643719C87F33821A6738B909D36AC0159D6234904D00A51D5F59D955`）、`diffcheck.log` 0 B |
| 主 build | exit0；**0 errors**；首跑日志 summary “255 个警告 / 0 个错误”（见 §5 说明：既有 nullable/CS0108 警告，非 R114 新错）；随后增量 build `0 警告 0 错误` | `runs\w5m3r10vis_800\build.log` 86 B；`work\w5-m3-review10-visual-r141\rebuild-verbose.log`（`-t:Rebuild` 明细） |

六份 Godot runner 全部 `exit=0 timedOut=False`；日志无 `^R105M3 FAIL` / `^R93M2 FAIL` / `^R49 FAIL` 行。**双窗逐条归一比较**（`summary.py`，把两窗 M3 的 83 条 `^R105M3 (PASS|SUMMARY)` 行按位置配对，仅归一 `tag=/wide=/out=/visible=/window=`）：**0 条差异**。M1 的 VALUES 两窗同值、digest 未变。R114 新增官方检查两窗同值（`:481` PLACING：`T0 clip=anim_placeladder cursor=0.22 blend=9 remaining=50 dX=0; T1 cursor=0.44 blend=8; last cursor=11 blend=0 remaining=1; placingTicks=50 placedAt=274`；`:612/:615` pre-beat headless：`preAge=545 mod4=1 ... phaseAfter1=Walking ... local0=15.014628->15.126787 x0=259.87534->259.72635 ... anim=anim_walk2 clipPre=anim_eat clipAfter=anim_walk2 activeBlendAfter=False draws=[1×11] wallHP=4000/4000 health=69`）。

复现命令（cwd `D:\all\项目\DSH工作区`）：

```powershell
pwsh -NoProfile -File work\w5-m3-review10-visual-r141\run-official.ps1
pwsh -NoProfile -File work\w5-m3-review10-visual-r141\run-core-gates.ps1
pwsh -NoProfile -File work\w5-m3-review10-visual-r141\run-scratch.ps1 -Tag w5r10v_800 -Locale en -Resolution 800x600 -TimeoutSec 600
pwsh -NoProfile -File work\w5-m3-review10-visual-r141\run-scratch.ps1 -Tag w5r10v_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -TimeoutSec 600
```

## 2. 第九轮 FAIL（W5-M3-R9-VIS-01）修复复验 — PASS

**官方 fresh 双窗**（`:481`，两窗逐字同值）：PLACING transition tick → `cursor=0.22 blend=9 remaining=50 dX=0`；T1 `.44/8`；last placing tick `cursor=11.0 blend=0 remaining=1`；`placingTicks=50 placedAt=274`（与 R9 的 placedAt=274 相同，状态机/AddALadder tick 未动）。

**本席独立真窗探针**（仓外 scratch 副本 `work\w5-m3-review10-visual-r141\scratchproj`，**主仓未动**；新增 `src\Dev\W5Review10VisualProbe.cs/.tscn`；只读真实 `Actor.Sprite.Body`；5-3 真实 LevelScene/chooser/真实卡片种 WALL_NUT(2,0)/`SpawnZombieAtForTest("Z_22",330,0)`；800 与 1280-Wide 均跑，两窗 64 条 R10V 行归一后仅 1 条差 = 窗口尺寸行本身）：

```
R10V PLACE-T0 transStep=220 remaining=50 clip=anim_placeladder cursor=0.22 activeBlend=True maxBlend=9 x=240.28613->240.28613 dX=0 autoAdvance=False
R10V PLACE-T1 remaining=49 cursor=0.44 expCursor=0.44 blend=8 expBlend=8 active=True clip=anim_placeladder
R10V PLACE-T2 remaining=48 cursor=0.66 ... blend=7 ... T3 0.88/6 ... T4 1.1/5 ... T5 1.32/4
R10V PLACE-T9 remaining=41 cursor=2.2 blend=0 active=False clip=anim_placeladder
R10V PLACE-T10 remaining=40 cursor=2.42 blend=0
R10V PLACE-T49 remaining=1 cursor=11 expCursor=11 blend=0 active=False clip=anim_placeladder
R10V PLACE-AFTER placedAt=50 phase=Walking climb=True alt=0 clip=anim_walk cursor=0.15580693 activeBlend=False walkAnim=anim_walk local=0.15580693 speed=0.35888922 x=240.06326
```

- T0 在 `rt.Step()` 返回后已由 `Actor.Tick(host)` 内 `SyncVisualFrame` 呈现（`Actor.cs:741-747`）；本席再调 `SyncVisualFrame` 两次：`cursor=.22 blend=9` 不变 → **同 tick 重复同步不重复扣 blend**（`_lastTimedClipFrame` 已同步为 .22，`!switched` 分支不再命中）。
- 逐 tick 全量校验 49 个后续 tick：clip 恒 `anim_placeladder`、cursor==`min(11,(k+1)*0.24*11/12)`（误差<.004）、blend==`max(0,9−k)` → `cursorBad=0 blendBad=0 clipBad=0`。
- T+50（k=50）`LadderPlacing` 结束：`placedAt=50`（T0 后 50 步）、`placingStates=50`、`rt.HasLadderAt(2,0)=true`、`LadderClimbActive=true LadderUseCol=2`；此时 clip==`WalkAnim`=`anim_walk`、`Body.Cursor==WalkLocalFrame==0.15580693`、`activeBlend=False`。
- 源锚点（R9 §3 已引，复核）：`Zombie.cpp:4074-4109`（PLACING→`PlayZombieReanim(anim_placeladder, PLAY_ONCE_AND_HOLD, 10, 24)`，完成才 AddALadder/DetachShield）、`Reanimator.cpp:427-434,505-509`（同一 `Update` 先 `mAnimTime+=.01*24/12=.02` → `.22`，再 blend 10→9）、`:1335-1345` `PlayReanim`、`:1065-1073` `SetFramesForLayer`（mAnimTime=0）。`PlaceTicks=50`（`ActorDefinitions.cs:1850` 的 ceil(12*100/24)）与 50 次 update 后 frametime 到 11.0 的算术一致。

→ **W5-M3-R9-VIS-01 关闭**（R114 的两点修复：presentation `placeElapsed+1` + `SeekTimedClipFrame` switched 后 `StepBlendTick`，在真实 Body 全 50 tick 中可见成立）。

## 3. R114 的 pre-beat HeadDropped→Walking 恢复 — 真窗 PASS（warm + chilled，新角度）

**源**：`Zombie.cpp:6862` 的 `CheckIfPreyCaught` 在 `!mHasHead` 时早退（先于 eat-beat 门/目标查询）；pre-beat 假 Attacking 时源仍在 Walking，头掉后仍 Walking 并照 `UpdateZombieWalking` 走 `_ground` gait。项目 R114 在 `WalkerComponent.cs:313-341` 的 `HeadDropped && !EatingActive` 分支设 `WalkHardCutPending/ClearWalkBlendPending`、清 EatingActive/EatAnimTime、`Phase=Walking`，用 `ActiveWalk(actor)` 取原 walk clip、`ScaleAwareRate × (ChilledTicks>0 ? .5 : 1)` 并**同 tick `AdvanceGait`**（clock+X 各一次）。

**本席 fresh 真窗**（新 seed；5-3 真实场景，WALL_NUT(2,0) + Z_01@330 row0；走到 `Attacking && !EatingActive && AgeTicks%4!=0` 时 `ApplyDamageToActor(handle,200)` 掉头，此前 wallHP 4000）：

| 状态 | 数据 |
| --- | --- |
| WARM pre（800 `:455` 附近；1280 同值） | `age=587 phase=Attacking eatingActive=False clip=anim_eat cursor=0.35099998 local=39.019035 x=229.99133 speed=0.33362055 anim=anim_walk hp=4000 preActiveBlend=True preMaxBlend=20` |
| WARM T0（掉头后 Step 1） | `phase=Walking headDropped=True eatingActive=False hardCutAfterStep=False clearBlendAfterStep=False clipAtStepEnd=anim_walk cursorAtStepEnd=39.16387 clip=anim_walk cursor=39.16387 local=39.16387 dl=0.14483643 perTick=0.14483687 rate=14.79855 expRate=14.79855 speed=0.33362055 anim=anim_walk activeBlend=False maxBlend=0 x=229.99133->229.81375 dx=-0.17758271 chilled=0 hp=4000` |
| WARM END（+12 tick） | `x=228.65945 local=40.90191 health=69 wallHP=4000 phase=Walking headDropped=True bad=0` |
| CHILLED pre | `age=770 phase=Attacking eatingActive=False clip=anim_eat cursor=0.35099998 local=38.075035 x=230.47612 speed=0.2515076 anim=anim_walk2 hp=4000 preActiveBlend=True preMaxBlend=20` |
| CHILLED T0 | `phase=Walking headDropped=True eatingActive=False hardCutAfterStep=False clearBlendAfterStep=False clipAtStepEnd=anim_walk2 cursorAtStepEnd=38.12963 local=38.12963 dl=0.054595947 perTick=0.054594327 rate=5.578116 expRate=5.578116 speed=0.2515076 anim=anim_walk2 activeBlend=False maxBlend=0 x=230.47612->230.37572 dx=-0.10040626 chilled=799 hp=4000` |
| CHILLED END | `x=229.17088 local=38.784782 health=68 wallHP=4000 phase=Walking headDropped=True bad=0` |

- 掉头后下一 Step 的真实呈现：clip 已回原 walk clip、`Cursor==WalkLocalFrame`、`HasActiveBlend=false/maxBlend=0`（假吃相 blend 全清）；`dl==perTick`（含 chilled 0.5×，warm 14.79855→ chilled 5.578116 同式为 .5×）、`rate==expRate`（含 chill .5）、`dx==WalkDeltaX==gait`（warm −0.17758271、chilled −0.10040626 恰一半）；speed/walk clip 不变、wallHP 4000 不变；此后 12 tick 逐 tick 保持 Walking、cursor 随 local、无 blend/吃相残留、X 持续按 gait 下降（`bad=0`，warm x→228.65945、chilled x→229.17088）。
- **观察到的时序细节（非缺陷）**：真实窗口下 `hardCutAfterStep=False clearBlendAfterStep=False` 是因为 `Actor.Tick(IActorHost)` 在 `ActorSimulation.Step` 之后立即 `SyncVisualFrame()`（`Actor.cs:745-746`）已消费这两个 one-shot flag；`clipAtStepEnd` 记录的是该同步后的 `anim_walk`，与“硬切+ClearBlend”一致。本席临时探针曾预期 flag 在 Step 返回后仍为 true 而得 2 个假 FAIL；核对 `Actor.cs` 后把判据改为读 Step 结束时的真实 clip/cursor/blend，修正后 43/0。不构成产品 FAIL。
- 该场景官方 R114 探针（`:612/:615`）在 800/1280 均 PASS；本席独立 seed/视角复现了同样的值（preAge 545 vs 587/770 不同 seed；值型态一致）。

## 4. 新角度 — “吃中→同格 PUMPKIN→PLACING” 入口（R114 之前未动态构造）— PASS

**构造**：5-3 真实 chooser/卡片：SUNFLOWER 种在 (2,0) 预设花盆上；`SpawnZombieAtForTest("Z_22",330,0)` → Z_22 携梯走到并 **`EatingActive=true`（clip=anim_laddereat）**；此时 `PlantOnPreset("PUMPKIN",2,0)` 在同格（SUNFLOWER 上方）成功补种 PUMPKIN → 下一 Step 的 `LadderComponent.Tick` 发现 `TryGetPlantTarget(Ladder)` 命中（carrying 的 CHEW 拒绝 ladderTarget，LADDER 只认它）且 `EatingActive` → `StartWalkAnim(20)` + `LadderPlacing=true; LadderPlacementTicks=50`（`LadderComponent.cs:193-217`）。这是 5-3 首通可达（PUMPKIN 在 35 张池内，LADDER 自第 10 波 intro/waves 出现）。

fresh 真窗实测（800/1280 同值；`:897/`:901/`:903`；1280 同）：

```
R10V EATPLACE-PRE clip=anim_laddereat cursor=1.035 activeBlend=True maxBlend=18 phase=Attacking eatingActive=True x=240.80898 age=224 eatAnimTime=0.044999998
R10V EATPLACE-T0 placing=True remaining=50 clip=anim_placeladder cursor=0.22 activeBlend=True maxBlend=9 hardCutBeforeSync=True preClip=anim_laddereat preCursor=1.035 x=240.80898
R10V EATPLACE-T1 remaining=49 cursor=0.44 blend=8 clip=anim_placeladder
R10V EATPLACE-DONE placingStates=50 placedAt=50 miss=0 lastCur=11 lastBlend=0 hasLadder=True climb=True useCol=2 x=240.63838
R10V SUMMARY tag=w5r10v_800 wide=0 pass=43 fail=0 out=...\runs\w5r10v_800
```

→ R114 的 `placeElapsed+1` 与 switched `StepBlendTick` **同样覆盖了该同 tick 双转换入口**：T0 `.22/9`（不是此前会出现的 `.22/10` 或 0 滞后），49 个后续 tick 的 cursor/blend 全对（miss=0），50 placing states 后 AddALadder/爬梯（useCol=2）正确，T0 X 不动。

**blend 来源（快照）核对 — 无差异**：项目 `SeekTimedClipFrame` 在 `Body.CurrentAnimation=anim_laddereat`（cursor 1.035，旧 blend 18/20）上先 `StartBlend(10)`（`ReanimPlayer.cs:1425-1480` 把旧 blend 按 18/20 折叠进快照）再 `PlayBody(anim_placeladder)`。源：`StopEating()`（`Zombie.cpp:6800-6822`）→ `StartWalkAnim(20)` → `PlayZombieReanim("anim_ladderwalk", LOOP, 20, 0)` 的 `StartBlend(20)` 先记录吃相快照 → `SetFramesForLayer` 把 `mAnimTime=0`；紧接同 tick `PlayZombieReanim("anim_placeladder", ONCE_AND_HOLD, 10, 24)` 的第二次 `StartBlend(10)` 调 `GetCurrentTransform` 时，上一次 blend 的 counter/time=20/20=1.0（`Reanimator.cpp:568-571`）→ `BlendTransform(…, 1.0)` 得到旧吃相快照 → 存为 blend10 的源；随后 `Update` 推 `.22` 并减到 9。**因此项目以吃相为 blend10 源与源的原版行为一致**，不另计 FAIL（本席最初怀疑“源应是 anim_ladderwalk frame0”，核对 `GetCurrentTransform` 的 blend 折叠后否定）。

## 5. 5-3 UI 视觉 / 宽屏 / 共享 helper 影响面

- **fresh 截图 10 张**（`runs\w5m3r10vis_800\*.png` 与 `runs\w5m3r10vis_1280\*.png`）。SHA256：800 01 `9F62792D…1D82`、02 `60BB2BE1…09C4`、03 `DF960352…0C0A`、04 `76306CAE…CFC1` 与 R9 `w5m3r9vis_800` 完全逐字节相同；1280 01 `3A61D219…B055`、02 `DFF8D862…BA1C`、03 `C1C6DE9F…7FC5`、04 `AE7E9249…1A6E` 与 R9 1280 逐字节相同。**05 变**：800 `299B7185BCBCE89D8897B2E441F3E87A7E88B7D9D33E9BCB36E142B0ACA6B7F6`（596893 B；R9 800 05=`FA1783BC…AA69`），1280 `C20B41E19088F1A38DA4E6085B3A24672DE74B8868AE3D95943A52DAE3E69DF4`（1108488 B；R9 1280 05=`63EA048D…1FAD`）——原因是 R114 在 `05_53_after_ladder_scenarios` 截图前追加了 pre-beat headless 场景（官方 `R105W5M3Probe.cs` diff），非渲染/定位回归；已目检两张 05：屋顶/卡片/太阳/南瓜/梯/WALL_NUT/10 盆/街景均正常，wide 只是左右多街景（root x 133），无白边/撕裂/越框/元素缺失。01–04 未变说明非新增场景的像素定位无回归。**本轮未重做模板匹配**（R9 已对相同 01–04 做黄油/两梯匹配；01–04 fresh 哈希与 R9 一致，且 05 仅场景状态不同）。
- **共享 helper 影响面（`ActorSprite.cs:1375-1376` 新 switched→StepBlendTick 对所有 `SeekTimedClipFrame` 调用者）**：static 枚举全部 7 个调用点：Spikeweed `anim_attack`（transition tick `SpikeweedAttackTicks=0`，localFrame=0 → 新分支持不触发）；Bobsled `anim_jump`（blendTicks=0）；Jack `anim_pop` / Newspaper `anim_gasp` / Dancer `anim_point` / Balloon `anim_pop`（state 进入时 StateTimer 仍是满值 → elapsed=0 → localFrame=0，新分支不触发）；**只有 Zamboni 的 `anim_wheelie1/2` 在首次 sync 时 elapsed=1**（`ZamboniSpikeDeathElapsed` 同 Step 从 0→1），R114 使它同样 StepBlendTick 10→9，和 R122 audit `:63-65` 已经使用的 “elapsed=1 after first Step” 源时序（plant-first `Bridge.Tick` 后才 zombie StepDeath，再同 tick UpdateReanim）一致；本席未另跑 3-7 旧全量/未动态复测该旧关。其余调用点不变更。**静态未见 R114 共享改动引入旧关回归。**
- 坐标/宽屏：R114 未改坐标/viewport 代码（`git show --stat HEAD` 仅 8 files：docs×2、WalkerComponent/ActorSprite/PlantZombieActors/R105 探针、W5M3R112/114 tests）；CoordinateGate/LevelIdGate PASS；双窗 M3 83 行归一 diff=0；800/1280 的 scratch 64 条 R10V 行只差 visible 尺寸。没有新增 screen-pixel 参与玩法。

## 6. Gate / build 透明说明

- Core 全量 `1985 passed / 0 failed / 0 skipped`（21 s，`--no-build`，跑在 runner 刚构建的 Debug 输出上；含 R114 新 `W5M3R114Tests` ×1 与 R112 fixture 按 R114 期望更新）。
- `CoordinateGate.ps1`：`COORDINATE GATE PASS: … (205 files scanned)`；`LevelIdGate.ps1`：`LEVEL-ID GATE PASS: … (185 files scanned)`；`git diff --check HEAD~1 HEAD` exit0。
- **build warning**：runner 首次全量构建的 `w5m3r10vis_800\build.log` 报 `255 个警告 / 0 个错误`（16.92 s）；紧接着的增量 build（`--no-build` 前以及本席另跑）显示 `0 警告 0 错误`（4.81 s）。本席用 `dotnet build ... -t:Rebuild` 复核：255 警告是仓库既有的 nullable CS8602 / CS0108 / CS0109 / CS8622 等（散布在 ShooterComponent.cs、许多旧 tests 与 R105 探针旧行，例如 `ShooterComponent.cs(471)`、`W4PogoMagnetR155Tests.cs`、`R105W5M3Probe.cs(142)` 等），**0 errors；没有看到 R114 新增逻辑的错误**。R9 报告写“0 warnings”应是当时增量构建的统计；本轮如实记录首跑 255 warnings/0 errors，不把它当产品 FAIL。

## 7. 已做 / 未做 / 边界

- 未重扫 4-1 之前与第四大关旧全量；未跑 validate-data/golden/selftest/capability（视觉席只 fresh 三探针双窗 + Core + gates + 独立 scratch 真窗）；未听感/录波（全部 `--mute`，只读状态/cue 不涉）；未自然打通 20 波到奖励（官方探针内的既有场景照常跑）；未跑 CN/HD/全屏/第三窗；未验 finished-adventure replay（deferred）；磁力×Z22 按 §8.12 defer，本轮未碰、不计 FAIL、不声称已修；未重做 R9 模板匹配（理由见 §5）；未动态复测 3-7 Zamboni 等旧关的共享 helper 行为（只静态影响面，未计 PASS 条目）。
- 本轮新增方法：① 用独立 scratch Godot 真窗探针读真实 `Body` 的 Cursor/MaxBlendCounter/HasActiveBlend/AutoAdvance，**逐 tick 检查完整 50 tick PLACING**（T0..T49 全部 cursor/blend 公式 + T+50 + 重复 Sync 幂等），800/1280 各一遍；② pre-beat HeadDropped→Walking 在**真实呈现**层复验 warm 与 **chilled（rate/gait .5×）** 两种，逐 tick 12 次检查 cursor==local、无 blend 残留、X==WalkDeltaX；③ 首次动态构造“Z_22 吃 SUNFLOWER + 同格补种 PUMPKIN → 吃中进 PLACING”入口并确认 R114 在 T0 生效、对 blend 快照做原版二次 StartBlend 折叠核对；④ 对 R114 改动的共享 `SeekTimedClipFrame` 做全调用点影响面审计。
- 本席未修改任何 production/test/data，未 commit；仓内只新增本文件（写报告时 `git status --porcelain` 仅见本文件与并行 DATA 席的 `INDEPENDENT_W5_M3_REVIEW10_DATA_R141.md` 未跟踪文件，均非本席改动）。并行 MECH/DATA 席若另有 FAIL，非本席发现、不计入本席数字。

## 8. 证据索引

- 官方 fresh：`runs\w5m3r10vis_800\run.log`（`:32,:481,:612,:615,:617`）、`runs\w5m3r10vis_1280\run.log`（同）；`runs\w5m3r10vis_{m2,m1}_{800,1280}\run.log`；`runs\w5m3r10vis_800\build.log`；截图 `runs\w5m3r10vis_{800,1280}\*.png`（10 张）。
- 本席仓外：`work\w5-m3-review10-visual-r141\`：`run-official.ps1` / `official-runs.txt` / `summary.py` / `run-core-gates.ps1` / `core-test.log` / `coord-gate.log` / `levelid-gate.log` / `diffcheck.log` / `rebuild-verbose.log`；scratch：`scratchproj\src\Dev\W5Review10VisualProbe.cs`（30751 B，`338C87AEABBAB48C718F52A0FEE773383FC2C5FC603DF62866BDF8A178DDBC2D`）与 `.tscn`；`runs\w5r10v_800\run.log`（189437 B，`8CBC9DFD722DF5E6B208318AC310DA4981D231C9E1AACA18F833E8594A6B75F5`，43/0）、`runs\w5r10v_1280\run.log`（189551 B，`895FB39C8D5DBC2C94BED96CE4C7F773A01DB49E4522BEC2FDA77B04782529E8`，43/0）。
- 项目源码定位：`src\Presentation\Actors\ActorSprite.cs:1352-1380`（switched→StartBlend 1358-1360；localFrame 1370-1371；R114 StepBlendTick 1375-1376）；`src\Presentation\Actors\PlantZombieActors.cs:2276-2288`（placeElapsed+1 2284）；`src\Actors\WalkerComponent.cs:313-341`（R114 pre-beat headless 分支；AdvanceGait 338）、`940-1015`（StartWalkAnim/CheckForPool）；`src\Actors\LadderComponent.cs:148-218`（193-217 吃中→PLACING）；`src\Presentation\Actors\Actor.cs:732-748`（Tick 内 SyncVisualFrame）；`src\Presentation\Reanim\ReanimPlayer.cs:1425-1516, 1543-1575`（StartBlend 折叠；StepBlendTick；TryApplyBlend）；`src\Actors\ActorInstance.cs:517`（ActiveWalk）；`src\Actors\PlantStackRules.cs:294-361`（ladder carry 目标过滤）。
- 源定位：`Lawn\Zombie.cpp:4074-4109, 6754-6764, 6800-6822`；`PvzpLib\Reanimator.cpp:427-434, 457-464, 505-509, 557-573, 1065-1073, 1083-1100, 1335-1345`。
- 前轮对照：`docs\INDEPENDENT_W5_M3_REVIEW9_VISUAL_R141.md`（R9-VIS-01 定义/源推导）；`docs\W5_M3_R114.md`（修复宣称）；`runs\w5m3r9vis_{800,1280}\*.png`（哈希对账）。
