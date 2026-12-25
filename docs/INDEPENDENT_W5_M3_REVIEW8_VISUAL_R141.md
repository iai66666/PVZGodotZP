# W5-M3 第八轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m3-review8-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review8`。
> 项目：`D:\all\项目\PVZGodotZP`；审定基线 **HEAD=`942009e41f090ed9f89f5eef6e75c4e1b97eef2a`**（`942009e`，W5-M3 第七轮复审全修 R112）。开工 `git status --porcelain` 为空；本席只读 production/test/data、未 commit；仓内只新增本文件。
> 仓外证据根=`D:\all\项目\DSH工作区`（下文相对路径默认相对此根）；原版对照=`work\pvz_research\_src\PvZ-Portable\src`（下称“源”，`Zombie.cpp` 在 `src\Lawn\Zombie.cpp`）。

已读/核对：`docs\FIDELITY_GATES.md` 全文；`WORLD5_SCOPE.md` 首通范围 / allowed 表 / §8.12 defer；`W5_M3_R105..R112.md`（R111/R112 全文）；`INDEPENDENT_W5_M3_REVIEW1..7_VISUAL_R141.md` 结论段与 R7 全文；R7 MECH/DATA 的 FAIL 表；`INDEPENDENT_W5_M2_REVIEW15..17_VISUAL_R141.md` 结论；`git diff 0037cbf..HEAD -- src`（R112 全部源码改动，12 files/+838/−42）；源 `Zombie.cpp` 4111-4155 / 4258-4264 / 4404-4433 / 4649-4657 / 6650-6822 / 7033-7057 / 2898-2910；`PvzpLib\Reanimator.cpp` 427-527 / 1065-1100 / 1335-1345；项目 `WalkerComponent.cs` 171-209,287-430,550-606,1083-1167；`LadderComponent.cs` 12-92；`ActorSprite.cs` 843-870；`PlantZombieActors.cs` 2270-2407；`ReanimPlayer.cs` 1395-1575。

范围：只验 5-3 / 5-2 / 5-1 / R112 近期改动；**首通**范围；W5 finished-adventure replay 按 `WORLD5_SCOPE` 明确 deferred；磁力吸 Z22 按 §8.12 lead 裁定 defer 到 M4 前、不阻断 M3、不声称已修；未重扫 4-1 之前或第四大关旧全量。

## 0. 结论（先给 lead）

**FAIL（W5-M3 第八轮 视觉 / 坐标 / 宽屏席，审定 HEAD 942009e，首通范围）— 新视觉/动画时序产品 FAIL 1 条：`W5-M3-R8-VIS-01`（R112 的 same-tick `UpdateReanim` 只对 `BeginClimb` 生效；普通 / 携梯 `StopEating→StartWalkAnim(20)` 仍整 tick 晚 1 tick：新走路游标停在 0、20-tick blend 停在 20）。**

| 新 FAIL | 严重度 | 一句话 |
| --- | --- | --- |
| **W5-M3-R8-VIS-01** | 中（G2 动画衔接/同 tick 时序；5-3 首通常见） | 目标（植物）被吃完/消失、僵尸走普通 `StopEating→StartWalkAnim(20)` 返回 Walking（**没有梯子**）时，R112 只重置 `WalkFrame=0/WalkFrameCursor=0`，未做源 `Zombie::Update` 同 tick 末尾的 `UpdateReanim`：fresh Core 3 场景转移 tick `WalkLocalFrame=0`（源应 =perTick：0.14681669 / 0.122583136 / 0.3506233），下一 tick 才到 perTick；fresh 真窗双窗 `:564` 读到 `MaxBlendCounter=20`（源同 tick `mBlendCounter` 应 19）。整条步态 / 20-tick blend 相位晚 1 tick。 |

**R112 对第七轮唯一 VIS FAIL（W5-M3-R7-VIS-01：爬梯缺源 `UpdateZombieWalking` 的 `_ground` 位移）的修复经本席独立逐 tick 源公式 oracle 复验成立（§3）**：5 条爬梯路径（4 seeds 预置梯 + 3 seeds 已吃→梯后来 + Z22 自放梯→爬 + chilled）、113（chilled 112）个 tick 逐 tick `X 变化 == gait − slow`、`WalkDeltaX == gait`、`WalkLocalFrame 增量 == rate/100×(fc−1)/fc`、rate 不双推、alt 同 tick +0.8、终点/Falling/post8 全部 `bad=0`；800 与 1280 真窗 `:489 :575 :576 :592` 逐字相同，`:489` `midX=230.75815→228.07736 == expectedMidX`（第7轮同一场景是 −2.0 的错值）、`:575` `triggerLocal=triggerPerTick=0.10864636`、`blend 19→15`；R7 MECH-02/03 与 R7 DATA-01 的修复在真窗日志同样可见。

**本轮 fresh 官方门禁/探针全绿，5-3 UI / 宽屏 fresh 复核无新问题**：M3 **75/0 ×2**、M2 **136/0 ×2**、M1 **144/0 ×2**（digest 未变）；Core **1981/0**；build **0 errors**；CoordinateGate PASS(205) / LevelIdGate PASS(185)、`git diff --check` exit0；10 张 fresh 截图目检 + 模板匹配与 R7 一致；M3 双窗 76 条 PASS/SUMMARY 行归一 diff=**0**。

## 1. 本轮 fresh 官方双窗证据（本席实跑）

Runner=`work\r142-chooser-rerun.ps1`；M2 用同一轮的 locale-neutral 副本 `work\r142-chooser-rerun-r13data.ps1`（`Compare-Object` 复核：仅少 `--locale`/`--lang` 两行 + 一个空行，无断言/产品差异）。全部 Godot `--mute`。800 首跑由 runner 执行 `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly`：**0 errors / 255 warnings / 14.81 s**；其余 5 跑 `-NoBuild` 复用同一 freshly built DLL。

| 检查 | 结果 | 证据（相对 DSH工作区）及 SHA256 |
| --- | --- | --- |
| `R105W5M3Probe` 800×600 | exit0；**75 pass / 0 fail**；785 行；`:32` root=(0,0) size=(800,600) visible=(800,600) clip=True；SUMMARY `:596` | `runs\w5m3r8vis_800\run.log`，116582 B，`9ABA8CF4C7210D8C3F075CB42B27FDDF009B918F224D0A1EB4F95671C3943B80` |
| `R105W5M3Probe` 1280×720-Wide | exit0；**75 pass / 0 fail**；781 行；`:32` root=(133,0) size=(800,600) visible=(1066,600) clip=False；SUMMARY `:596` | `runs\w5m3r8vis_1280\run.log`，116116 B，`77BCD0B1998CBD0BBB9700DA4D11FEE0ABB534FCC0E6E18BBB7A29849ADB9E61` |
| `R93W5M2Probe` 800×600（locale-neutral） | exit0；**136 pass / 0 fail**；3947 行；SUMMARY `:3160` | `runs\w5m3r8vis_m2_800\run.log`，598227 B，`216B3E59438D8355A8D7246CFB2685A1583355A024E629922598235C0ABDED72` |
| `R93W5M2Probe` 1280×720-Wide | exit0；**136 pass / 0 fail**；3953 行；SUMMARY `:3168` | `runs\w5m3r8vis_m2_1280\run.log`，599179 B，`8309BE15060FFE11ED6E7ECA5E22547723E00CF8A82E42DF7C8C62E7AFA1D81A` |
| `R49W5M1Probe` 800×600 | exit0；**144 pass / 0 fail**；VALUES **91/0** `:536`；digest `9C054AD5209480E2` len1068 `:537`；3080 行；SUMMARY `:2414` | `runs\w5m3r8vis_m1_800\run.log`，428412 B，`F2461D3513976B84BC49BB0E0382BC9812669224444BA6E374DCC15F98437C2D` |
| `R49W5M1Probe` 1280×720-Wide | exit0；**144 pass / 0 fail**；VALUES **91/0** 同值；同 digest/len；3080 行；SUMMARY `:2414` | `runs\w5m3r8vis_m1_1280\run.log`，428752 B，`38278AF24B08B17D2ABB93946FCC000AFC987499A6D68A1DC8C71A8305028454` |
| `dotnet test tests\PVZGodotZP.Core.Tests ... -c Debug --no-build --nologo` | exit0；**通过 1981，失败 0，跳过 0**；23 s | `work\w5-m3-review8-visual-r141\core-test.log`（334 B，`9E37DF0AE1F01AEA293F5B4D2915C3D0C4D87518099E00C76D302BF7E4BA57D3`） |
| 静态门禁 / diff | CoordinateGate PASS（205 files）；LevelIdGate PASS（185 files）；`git diff --check HEAD~1 HEAD` exit0（console `COORD_EXIT=0 LEVELID_EXIT=0 DIFFCHECK_EXIT=0`） | `work\w5-m3-review8-visual-r141\coord-gate.log`、`levelid-gate.log` |
| 主 build | exit0；0 errors / 255 warnings；14.81 s | `runs\w5m3r8vis_800\build.log`（86 B，`085001D1D31BA62927DF861153A5F29A0892B6B766CD51AC9FB30F7A39B24C02`） |
| 本席仓外 Core 视觉状态 oracle | exit0；50 行；`SAMETICK-MISSING-TOTAL=3` | `work\w5-m3-review8-visual-r141\scratch-oracle-run.log`（8010 B，`EE7D9F66837AD8BBDCE4CEED56CCCAEC2F0FA82287F408BC4FA485B91166FAF5`）；`scratchcore\Program.cs`（15368 B，`71E91FAA08CCD5726AB198A23B5323225DBD94465104B0026E78F8D8E5D82DDD`） |

六份 Godot runner 均 `exit=0 timedOut=False`；全日志无 `^R105M3 / ^R93M2 / ^R49 FAIL` 行。

**双窗逐条归一比较**：把两窗 R105 M3 的 76 条 `^R105M3 (PASS|SUMMARY)` 行按位置配对，仅归一 `tag=/wide=/out=/visible=…` 后逐条比较 → **0 条差异**（`work\w5-m3-review8-visual-r141\normalize_diff.py` / `.out`）。M2/M1 两窗的其余 diff 均为窗口几何的预期值（camera/rootX、UI 像素数、tooltip 屏幕 x 等），未见产品断言差异。

复现命令（cwd `D:\all\项目\DSH工作区`）：

```powershell
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r8vis_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r8vis_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5m3r8vis_m2_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5m3r8vis_m2_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r8vis_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r8vis_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo
```

## 2. 新 FAIL 详证 — W5-M3-R8-VIS-01：普通/携梯 StopEating→StartWalkAnim(20) 的同 tick UpdateReanim 仍缺

### 2.1 源：`StopEating()` 的 `StartWalkAnim(20)` 在 `CheckIfPreyCaught` 内发生，同 tick 末尾仍跑 `UpdateReanim`（推进一帧 + blend 20→19）

- 源 `Zombie.cpp:4649-4653` `UpdatePlaying`：`UpdateActions(); UpdateZombiePosition(); CheckIfPreyCaught();`。目标植物被吃死/消失后，`CheckIfPreyCaught` → `StopEating()`（`:6800-6822`）：`mIsEating=false` → `StartWalkAnim(20)`（`:6813`）→ `PlayZombieReanim("anim_walk"/"anim_walk2"/"anim_ladderwalk", REANIM_LOOP, theBlendTime=20, 0.0f)`（`:6761-6797`）→ `PlayReanim`（`PvzpLib/Reanimator.cpp:1335-1345`）：`if (theBlendTime>0) StartBlend(20)`（`:1337-1338`，快照旧姿态、counter=20）→ `SetFramesForLayer` `mAnimTime=0`（`:1065-1073`）。
- 之后同一个 `Zombie::Update` 仍执行 `Animate()`（`:4375`）与 `UpdateReanim()`（`:4400`）→ `aBodyReanim->Update()`（`:5389`）→ `Reanimator.cpp:427-434`：`mAnimTime += 0.01*mAnimRate/mFrameCount`；`:505-509`：`if (aTrack->mBlendCounter>0) aTrack->mBlendCounter--`。**即触发 tick 结束时新走路游标已经走了一帧（localFrame = perTick = rate/100×(fc−1)/fc），blendCounter 已是 19。**（与 R7-MECH-03 对爬梯 case 的源论证逐字同一式；`PlayZombieReanim` 的 `UpdateAnimSpeed()` 在 `:2909` 已在同一调用里把 `mAnimRate` 设为走速。）
- 该 tick 的 `UpdateZombieWalking`（在 `UpdateZombiePosition` 内，早于 `CheckIfPreyCaught`）当时 `mIsEating` 仍 true → `ZombieNotWalking()` 早退（`:3963` / `:4113`），所以**该 tick 没有 X 位移是对的**；缺的只是同 tick 的动画游标推进 / blend 计数（下一 tick 起才走步态 X 与 cursor，整相位晚 1 tick）。
- 同源位置对“已在吃→梯后来”的 `StopEating`（`Zombie.cpp:7044-7055` 的梯子分支）R112 已修（§3）；本条是同一个 `StopEating()` 在**非梯**路径的残留。

### 2.2 项目：R112 的同 tick 补步被 `BeginClimb` 条件包住；普通 StopEating 分支只重置 0

- `WalkerComponent.cs:320-365` Attacking 无可吃目标的 StopEating 分支：`wasEating` 时（`:331-347`）重掷 speed / Rand(2) / WalkRateFps（carrying 走 `StartWalkAnim(20)`），随后 `:350-354` `actor.WalkFrame=0; actor.WalkFrameCursor=0f;`，`:365` return。**没有对重置后的新走路时钟做一次同 tick 推进。**
- R112 新加的 same-tick 块 `WalkerComponent.cs:200-206` 明确只在 `!climbingBefore && actor.LadderClimbActive && actor.ComponentOwnsWalk && phaseBefore==Attacking` 时调用 `AdvanceClimbReanimFirstTick`（`:1101-1109`，`AdvanceGaitClockOnly`，无 X）或 `AdvanceClimbGait`（`:1089-1096`）。普通 StopEating 不满足 `LadderClimbActive` → 不执行。
- 呈现 `ActorSprite.cs:862-868`：`:864-865` 只对 `!switched && abs(localFrame−_lastWalkSeekFrame)>0.0001f` 调 `Body.StepBlendTick()`；`:866-867` 的 R112 补步要求 `switched && blendTicks>0 && |localFrame|>0.0001f`。本路径切换 eat→walk 时由 `PlantZombieActors.cs:2344,2405` 传 `walkBlend=20`（`WalkHardCutPending=false`）→ `SeekWalkFrame` 在 `localFrame=0` 时 `StartBlend(20)` 后**不 StepBlendTick** → counter 停 20，直到下一 tick localFrame 变 perTick 才 →19。

### 2.3 本席 fresh Core 视觉状态 oracle（仓外，未改仓内）

`work\w5-m3-review8-visual-r141\scratchcore`（直接引用本席 fresh build 的 `.godot\mono\temp\bin\Debug\PVZGodotZP.Core.dll`，只读呈现层读取的 `WalkLocalFrame/WalkFrameCursor/WalkFrame/WalkRateFps/WalkDeltaX/WalkHardCutPending/EatingActive`）。`[E]`：真实 `ActorSimulation.Step` 喂到 `EatingActive=true`（再吃 12 tick）→ `ActorSimulation.ApplyDamage(plant, 1e6, Normal, host)` 杀植物 → 1 个 Step 后 `Phase==Walking`（`afterTicks=1`）读值：

```
[E 0x6C310001 Z_01] afterTicks=1 phase=Walking eating=False localWhileEating=0 local=0 perTick=0.14681669 frame=0 cursor=0 rate=15.000834 speed=0.33818087 anim=anim_walk2 deltaX=0 plantAliveAfterKill=False hardCut=False age=669 age%4=1
[E 0x6C310001 Z_01] SAMETICK MISSING actualLocal=0 sourceExpectedLocal=0.14681669 ...
[E 0x6C310001 Z_01] +1 local=0.14681669 d=0.14681669 phase=Walking x=229.69292 deltaX=-0.19501089 ...
[E 0x6C310002 Z_01] afterTicks=1 ... local=0 perTick=0.122583136 frame=0 cursor=0 rate=12.524798 speed=0.28236076 anim=anim_walk2 deltaX=0 ... age=545
[E 0x6C310002 Z_01] SAMETICK MISSING actualLocal=0 sourceExpectedLocal=0.122583136 ...
[E 0x6C320001 Z_22] afterTicks=1 phase=Walking ... local=0 perTick=0.3506233 frame=0 cursor=0 rate=35.824554 speed=0.80763364 anim=anim_ladderwalk deltaX=0 ... age=237
[E 0x6C320001 Z_22] SAMETICK MISSING actualLocal=0 sourceExpectedLocal=0.3506233 ...
SAMETICK-MISSING-TOTAL=3
```

（`work\w5-m3-review8-visual-r141\scratch-oracle-run.log:29-50`）。三个场景（2 个普通 Z_01 吃死 WALL_NUT：`0x6C310001/0x6C310002`；1 个携梯 Z_22 吃死 SUNFLOWER：`0x6C320001`，`anim_ladderwalk` / speed .8076 / carrying range）转移 tick 都 `WalkLocalFrame=0, WalkFrameCursor=0, WalkFrame=0, WalkDeltaX=0`，下一 tick（`+1`）才到 perTick；`+1..+5` 每 tick 正好 perTick，说明是**固定的 1 tick 相位差**，不是永久冻结。source 期望 perTick 由同一 Core 自己的 `WalkRateFps/100×(FrameCount−1)/FrameCount`（R112 测试同式，`W5M3R112Tests.cs:121-127`）算得。

### 2.4 fresh 真窗双窗证据 + 为何官方 75/0 抓不到

- 官方 `R105W5M3Probe` 的 R109 携梯场景（`R105W5M3Probe.cs:497-499`）：Z_22 携梯吃 SUNFLOWER，目标死后 `StopEating→StartWalkAnim(20)`，fresh 800/1280 `:564` **两窗同值**：
  `R105M3 PASS ... target dies -> StopEating StartWalkAnim(20): hardCut=false, real presentation Body.HasActiveBlend=true/MaxBlendCounter=20, clip=anim_ladderwalk ... | eatingClip=anim_laddereat goneTicks=1 phase=Walking carrying=True ... blendCounter=20`。
  该行是 `Call(rtL,"Step")` 循环停在 Phase Walking 后 `SyncVisualFrame()` 一次读到（`:497-499`）。**按 §2.1 源语义该触发 tick 应为 19**；官方断言/说明把它写成了 “blendCounter=20（PASS）”，等于把晚 1 tick 当作期望（与 R7 的 −2.0 错 pin 同类，只是这次是时序）。
- 官方 `:575` 的 “already eating → ladder arrives” 在 R112 后是 `triggerLocal=0.10864636 == triggerPerTick` / `blendCounter=19`（修正成功），正说明同样起点时**有梯子的那条**已同 tick 推进、**无梯子的普通 StopEating**（`:564`、本席 `[E]`）没有——两条路径只差 `BeginClimb`。
- 官方 Core `W5M3R112Tests` 只测 `AlreadyEating_LadderLater...` / `PreBeatAttacking_LadderArrives...`；R105 的 R109 carrying 检查只断言 `MaxBlendCounter==20`，没有任何一条测普通 `StopEating→Walking` 转移 tick 的 `WalkLocalFrame` / blend=19。`SAMETICK-MISSING-TOTAL=3` 在 75/0 与 1981/0 之外仍成立。

### 2.5 可达性 / 影响 / 修复方向

- **可达性（5-3 首通自然路径）**：普通 Z_01/Z_02 吃 WALL_NUT/TALL_NUT/PUMPKIN 等直到目标死 → 下一 tick 无目标 → 本分支；Z_22 携梯吃 SUNFLOWER / 非梯植物 / 空花盆吃完 → carrying `StopEating`（`:331-339` `StartWalkAnim(20)`）同样落在本分支。这是每一顿饭结束都会出现的转移，不只是探针夹具。
- **影响**：吃完恢复走的第一帧动画 / 步态时钟晚 1 个 100Hz tick（10 ms）；源从触发 tick 结束即已 `local=perTick`，项目该 tick 仍是 eat 姿势对应的 reset 0；`StartBlend(20)` 从触发 tick 起保持 20，源同 tick 19，20-tick 混合整段晚 1 tick（且后续 X 步态用晚 1 tick 的 `WalkFrame` 读 `_ground` delta，相位整体错后 1 tick）。G2 动画衔接/时序，非宽屏/坐标常量问题（两窗同值）。
- **修复方向（给制作者）**：在普通 `StopEating` 分支把新走路时钟按 reset 后的 `WalkRateFps` 做一次 `AdvanceGaitClockOnly`（只推 cursor/frame，不推 X——该 tick 源 `UpdateZombieWalking` 被 `mIsEating` 挡住），或者在 `TickActions` 之后把 R112 的 same-tick 块扩为“本 tick `wasEating→Walking`（含 carrying）都补一次”，同时**排除已由 `AdvanceClimbReanimFirstTick` 处理的梯子路径**避免双推；`ActorSprite.SeekWalkFrame` 的 `switched && blendTicks>0 && localFrame!=0 → StepBlendTick` 已能在 local 非 0 时把 20→19，无需再改呈现。同步改官方 `:564` 的 `MaxBlendCounter==20` pin（改 19 或加转移 tick local=perTick）与 Core 新 pin（普通 Z_01 + 携梯 Z_22 StopEating 转移 tick）。

## 3. R112 对第七轮 VIS FAIL 的复验 — 爬梯 `_ground` 步态 X / 同 tick / pre-beat 连续性 PASS（§2 的普通 StopEating 除外）

fresh Core oracle 的 `VerifyClimb` 对每个“pre-state 仍 `LadderClimbActive`”的 tick（含 alt≥90 转 Falling 的末 tick）用**该 tick 之前的** `WalkFrame/WalkRateFps` 按源 `GetTrackVelocity` 同式算 `gait=-(ground[f+1]-ground[f])*px*(rate/100)*scale*direction`，断言 `ΔX == gait − slow(0.5，speed<.5)`、`WalkDeltaX == gait`、`Δlocal == rate/100×(fc−1)/fc`、`rate == AnimRateFps(speed,anim)/scale×(chilled?.5:1)`、alt 预期 +0.8（末 tick 同 tick StepFalling −1 后为 89.400055）；结束后 8 个 awake tick 继续验证 `ΔX == gait`（无 slow）。全部 `bad=0`、`POST8 ok=8/8`：

| 路径（`scratchcore\Program.cs`；日志 `scratch-oracle-run.log` 行） | fresh 实测 | 判定 |
| --- | --- | --- |
| A 预置梯 Z_01→P_04 ×4 seeds（`:2-13`） | 0x5A21：climbAt=820（%4=0），113 tick，ΔX **−63.619873** == expDx −63.61994（gaitSum −7.119942 + slowSum 56.5），localEnd 3.751817；0x6A21：−63.1792 == −63.179436；0x5A41：−70.34918 == −70.34887；**新 seed 0x6B210001**：−72.44838 == −72.44818。全部 `bad=0`；sawAttacking=False、EatingActive=False、speed/anim 不变 | **第7轮 R7-VIS-01 已修**；0x5A21 前 112 tick 部分 −62.9836 与 R7 [E] 源期望 −62.983624 一致，末 tick −0.636 为转 Falling 当 tick 的 `_ground` 步态（源同） |
| B 已吃→梯后来 Z_01 ×3 seeds（`:14-22`） | 0x5A23：climbAt=4、age640 %4=0、transitionNoX=True、**transitionLocal 0.15386105 == expPerTick**、hardCut=False；0x6B230001：0.1325457 == exp；0x6B230002：0.16013731 == exp。之后 113 tick ΔX −77.203415 / −76.36665 / −77.34491 与各自 expDx 同（gaitSum −20.704/−19.867/−20.845 + slow 56.5）；`bad=0` | R111 的 R7-MECH-03 同 tick 补步（BeginClimb 路径）成立；transition tick 无 X 符合源 `mIsEating` 仍 true |
| C Z22 自己放梯→爬（`:23-25`） | sawPlacing=True、carrying0=True、climbAt=275、ladders=(2,0)、local0 **0.15737318 == perTick**、rate16.079433、deltaX −0.22511216（放梯完成 tick StartWalkAnim(0)→新 anim_walk 第一帧），alt=0（首 StepClimb 下一 tick）；113 tick ΔX −77.40335 == expDx −77.40327，`bad=0` | PASS（R7 oracle 的第三条路径 R112 后仍对） |
| D chilled 爬梯（`:26-28`） | applied=True，rateBefore 10.485922 → rateAfter 5.242961 ratio .5，delta 0.051315308（stepExp 0.051314086），112 tick ΔX −58.01361 == expDx −58.013298，`bad=0` | PASS（0.5× chill 保持） |
| 终 tick / 落顶后衔接（`:4,7,10,13,…`） | 113 tick 后 altEnd 89.400055、falling=True、climb=False、ownswalk=False；POST8 每 tick ΔX==gait、Δlocal==perTick，`ok=8/8`（800/1280 无涉） | PASS（转 Falling 当 tick 与之后仍每 tick 走一次 gait，无双推/冻结） |

**真窗两窗同值（800 :行 = 1280 :行）**：`:489` `midX=230.75815→228.07736 expectedMidX=228.07736 expectedMidGaitTotal=-0.68079853 finalExpectedX=160.10303 finalGaitTotal=-14.154927 midAlt=0→3.2 midLocal=38.3998→38.955067 midCursor=38.3998→38.955067 midRate=14.183293 maxAlt=89.60005 falling=True`（第7轮同一行是 −2.0 错值）；`:575` `triggerLocal=triggerPerTick=0.10864636 entry... entryEatingActive=False ... interruptTicks=277 triggerAge=912 ... blendCounter=19 ... actualClip=anim_walk`；`:576` `local 0.10864636→0.54323184 expectedLocal=0.54323184 cursor=… rate=11.100824 blend=19→15 activeBlend=True alt=0→3.2 x=230.14523→227.52359 expectedX=227.52359 gaitTotal=-0.6216464`；`:592` pre-beat：`local0=39.12981 cursor0=0.35099998 clip0=anim_eat anim0=anim_walk ageAtClimb=620 mod4=0 draws=0 phase=Walking climb=True speed=0.3178114→0.3178114 anim=anim_walk localAfter=39.267784 hardCutAtTransition=False hardCutAfterSync=False actualClip=anim_walk activeBlend=False cursor=39.267784` —— R7-MECH-02（pre-beat 恢复原 walk 无 blend20/reset）与 R7-MECH-03 在真窗成立；R7-DATA-01（断头 rival 先早退）由 Core 1981/0 的 R112 测试覆盖，本席未另建 rival 动态 fixture，不另计。

## 4. 5-3 UI 视觉 / 宽屏 / 像素复核（fresh R8）

- **10 张 fresh 截图目检**（800/1280 各 5，`runs\w5m3r8vis_{800,1280}_{01..05}_*.png`）：`01_53_chooser35_kernel`=35 卡（8 列×4 整行+末行 3 张，6 槽含 KERNEL_PULT 100）；`02_53_battle15pots`=15 盆仅 cols0..2×rows0..4、6 卡、sun 50；`03_kernel_butter_hit`=黄油头顶可见、Z_01 被黄油（400 sun）；`04_53_ladder_on_wallnut`=梯子在 WALL_NUT 前、Z_01 在梯上爬姿；`05_53_after_ladder_scenarios`=双梯（row0/row4）+ 太阳 + 无白边/撕裂/越框。宽屏构图与 800 一致，左右多出街景（visible 1066×600，root=(133,0)，两窗 `:32/:270`；800 root=(0,0) clip=True）。
- **fresh 模板匹配**（`work\w5-m3-review8-visual-r141\tm_fresh.py` / `.out`，原贴图 + 新截图，非复用前轮）：黄油 52×49 alpha≥128：800 top-left **(667,362)** err 3.200、1280 bilinear 降 1066×600 后 **(800,362)** err 8.733 =133+(667,362)；梯子 `Zombie_ladder_5.png`×0.8：04 800 (225,126) err 39.77 / wide 降采样 (358,126) err 32.9 =133+225；05 下排梯 800 (225,466) / wide (358,466)。**与 R7/R6 完全一致**。
- **跨轮确定性**：fresh 800 01–03 SHA256 与 R7 `w5m3r7vis_800` 逐字节相同（01 `9F62792D3E02EF74…`、02 `60BB2BE1A4365AF4…`、03 `DF960352C6F7E3B7…`）；1280 01–03 也与 R7 同（`3A61D219AE14FDC9…`/`DFF8D86243C2E6F4…`/`C1C6DE9F94866AA3…`）。**只有 04/05 变**：800 04 `76306CAE21695D6E…`（R7 `E6B14F83…`）、05 `BE4513CACC…`（R7 `9DEDBEF7…`）；1280 04 `AE7E9249…`（R7 `579BCA68…`）、05 `1C6F121E…`（R7 `18EEF4BA…`）。04 的变化像素包围盒 800=(258,87)-(343,205)、1280=(469,104)-(571,246)（=133+335 一类的同一爬梯 Z_01 区域）——正是 R112 爬梯 X 修正令 Z_01 一路更靠左（第7轮 [E] 量到的漏位移）；01–03（非爬梯场景）逐字节不变，非渲染回归。
- **静态门禁/宽屏**：R112 只改 4 个 src actor/presentation 文件 + probe/tests/docs（`git diff --stat 0037cbf..HEAD`：12 files，838 insertions / 42 deletions；无 viewport/widescreen/ContentOffset 进入玩法）；CoordinateGate PASS 205 files、LevelIdGate PASS 185 files。爬梯 X 数值与 `:489/:575/:576/:592` 两窗逐字同值（非 UI 事件同一 seed 双窗相等）。

## 5. 已做 / 未做 / 边界（诚实）

- **未重扫**：4-1 之前、第四大关旧全量；**未跑** validate-data / golden / selftest / capability（视觉席只 fresh 三探针双窗 + Core + gates）；**未听感/录波**（全 `--mute`，只读 CueLog/状态）；**未**自然打通 20 波到奖励；**未**跑 CN/HD/全屏/第三窗；**未**验 finished-adventure replay（deferred）。磁力×Z22 按 §8.12 defer，本轮未碰、不计 FAIL、不声称已修。
- **W5-M3-R8-VIS-01 证据层级**：源逐行（§2.1）+ fresh Core 动态量化（§2.3，同一 fresh Core.dll 的呈现读取字段）+ fresh 真窗双窗 `:564`（`blendCounter=20`）与 `:575` 对照（同起点有梯时 19）。`blendCounter 20→19` 的“源应 19”是源 `Reanimation::Update` 逐行 + `Reanimation::StartBlend(20)` 语义算出的期望，不是跑了原版；本席只读、未改 probe 去真窗加新读点。
- **OBS（非新 FAIL，不计条）**：① pre-beat `Attacking` pose 入点近似（源在 eat beat 前仍 Walking，项目 walk frameEvent 先摆 anim_eat，且该 ≤3 tick 窗内不走 `_ground` 步态）仍是既有已记录 OBS（R6-DATA `:122`/R7-DATA `OBS-R7-01`），R112 只让 ladder 打断后恢复原 cursor，不补该窗位移；本席不据此另开 FAIL。② R112 `ActorSprite.SeekWalkFrame` 的 `else if (switched) Body.ClearBlend()` 对所有 blend0 切换清旧 blend，而源 `PlayReanim` 只在 `theBlendTime>0` 才 `StartBlend`、blend0 不重置 `mBlendCounter`（`Reanimator.cpp:1335-1345`）。本席静态核查 5-1..5-3 可见的 blend0 切换（vault 落地的 jump blend 已在 ~150t 前耗尽; ladder place 的 blend10 已耗尽）未见触发中的旧 blend；**未动态证**，仅列 OBS 供后续。③ `w5m3r8vis_*` 日志里既有 `WARNING: reanim 'FinalWave': no animations found, adding anim_all` 仍存在（非新增）。
- 并行 MECH/DATA 席如另有 FAIL，非本席发现、不计入本席数字；本席只新增本文件。

## 6. 本轮新方法 & 判定

- 新角度 ①：**把 R112 的“same-tick UpdateReanim”从 `BeginClimb` 分支推广为对“所有 StopEating→StartWalkAnim(20)”的源式断言**——fresh Core 用 `ApplyDamage` 杀植物、真实 Step 到 `Phase==Walking`，比较转移 tick 的 `WalkLocalFrame` 与同式 `perTick`。R7 的 oracle 之前把“转移 tick local 0 / 下一 tick 才 perTick”当成了自然起点（R7 `:14` `local0=0`），没把它当被测对象；本轮第一次逐类检查**无梯 StopEating**。
- 新角度 ②：**逐 tick 源公式复核爬梯 X**（不止终值/alt）：用该 tick 之前的 frame/rate 独立算 gait，逐 tick 断言 `ΔX=gait−slow`、`WalkDeltaX=gait`、`Δlocal=rate/100×span/fc`、rate 不双推、终 tick/StepFalling 衔接、post8；新增 seed `0x6B210001`（预置）/ `0x6B230001, 0x6B230002`（已吃→梯）/ 0x5A31 Z22 自放梯 / chilled，覆盖 R112 四条改动路径（`WalkerComponent` same-tick / `LadderComponent` / `ActorSprite` / `ReanimPlayer`）中可观察的三条。
- 新角度 ③：fresh 双窗 76 条 M3 PASS/SUMMARY 行按位归一 diff=0；fresh 模板匹配（黄油 / 两道梯）；R7→R8 截图 SHA256 对账（01–03 同 / 04–05 变且 04 diff bbox 只包住爬梯 Z_01）；10 张截图全目检。
- 判定：**FAIL — W5-M3 第八轮视觉 / 坐标 / 宽屏席，审定 HEAD 942009e（clean），首通范围：新 VIS/时序产品 FAIL=1（W5-M3-R8-VIS-01）；第七轮唯一 VIS FAIL（爬梯 X）R112 修复复验成立；官方三探针双窗、Core 1981/0、gates、build 全绿。** 本席未改 production/test/data、未 commit，仓内只新增本文件；按 FIDELITY_GATES §4 任一 FAIL 打回修复并重跑三遍独立验证。

## 7. 证据索引

- 官方 fresh：`runs\w5m3r8vis_800\run.log`（`:32,:270,:489,:564,:575,:576,:592,:596`）、`runs\w5m3r8vis_1280\run.log`（同）、`runs\w5m3r8vis_{m2,m1}_{800,1280}\run.log`、`runs\w5m3r8vis_800\build.log`；截图 `runs\w5m3r8vis_{800,1280}\*.png`（10 张）。
- 本席仓外：`work\w5-m3-review8-visual-r141\scratch-oracle-run.log`（50 行；`:2-13` A、`:14-22` B、`:23-25` C、`:26-28` D、`:29-50` E）；`...\scratchcore\Program.cs` + `W5Review8VisualProbe.csproj`；`...\tm_fresh.py` + `tm_fresh.out`；`...\normalize_diff.py` + `.out`；`...\core-test.log`；`...\coord-gate.log` / `levelid-gate.log`。
- 源码定位：`src\Actors\WalkerComponent.cs:171-209,320-365,1089-1124`；`src\Actors\LadderComponent.cs:43-59`；`src\Presentation\Actors\ActorSprite.cs:843-869`；`src\Presentation\Actors\PlantZombieActors.cs:2344-2347,2405`；`src\Presentation\Reanim\ReanimPlayer.cs:1425-1554`；`src\Dev\R105W5M3Probe.cs:497-499,516-522,554-556`；`tests\PVZGodotZP.Core.Tests\W5M3R112Tests.cs:102-146`；源 `Lawn\Zombie.cpp:4375,4400,4649-4657,3961-3966,4111-4114,5389,6754-6822`；`PvzpLib\Reanimator.cpp:427-434,505-509,1335-1345,1083-1100`。
