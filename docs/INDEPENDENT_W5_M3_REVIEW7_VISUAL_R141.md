# W5-M3 第七轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m3-review7-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review7`。
> 项目：`D:\all\项目\PVZGodotZP`；审定基线 **HEAD=`0037cbf6bdcb3dc91471d7dad69e6f1bd0346afc`**（`0037cbf`，W5-M3 第六轮复审全修 R111）。开工 `git status --porcelain` 为空；本席只读 production/test/data、未 commit；仓内只新增本文件。
> 仓外证据根=`D:\all\项目\DSH工作区`（下文相对路径默认相对此根）；原版对照=`work\pvz_research\_src\PvZ-Portable\src`（下称“源”，`Zombie.cpp` 在 `src\Lawn\Zombie.cpp`）。

已读/核对：`docs\FIDELITY_GATES.md` 全文；`WORLD5_SCOPE.md` 首通范围与 §8.12 defer；`W5_M3_R105..R111.md`；`INDEPENDENT_W5_M3_REVIEW1..6_VISUAL_R141.md` 及 R6 MECH/DATA 的 FAIL 表；`git diff efb3760..HEAD -- src tests`（R111 全部源码改动）；源 `Lawn\Zombie.cpp` 4437-4439 / 4404-4433 / 4111-4177 / 4258-4264 / 4649-4657 / 3961-3995 / 6649-6702 / 6855-6902 / 7044-7057；`PvzpLib\Reanimator.cpp:1266-1276`；项目 `src\Actors\WalkerComponent.cs` 全文、`LadderComponent.cs` 全文、`ActorInstance.cs` 900-1256、`ActorSimulation.cs` 290-402、`ActorDefinitions.cs` 1758-1856、`ActorSprite.cs` 843-866、`PlantZombieActors.cs` 2399-2406。

范围：只验 5-3 / 5-2 / 5-1 / R111 近期改动；**首通**范围；W5 finished-adventure replay 按 `WORLD5_SCOPE` 明确 deferred；磁力吸 Z22 按 §8.12 lead 裁定 defer 到 M4 前、不阻断 M3、不声称已修；未重扫 4-1 之前或第四大关旧全量。

## 0. 结论（先给 lead）

**FAIL（W5-M3 第七轮 视觉 / 坐标 / 宽屏席，审定 HEAD 0037cbf，首通范围）— 新视觉/坐标产品 FAIL 1 条：`W5-M3-R7-VIS-01`（爬梯期间只补了步态时钟，仍然缺源 `UpdateZombiePosition→UpdateZombieWalking` 的 `_ground` 横向步态位移；整段爬梯 X 比源少 6.5–13.7 px）。**

| 新 FAIL | 严重度 | 一句话 |
| --- | --- | --- |
| **W5-M3-R7-VIS-01** | 中（G1/G2 坐标/轨迹；5-3 首通可达） | R111 `AdvanceClimbGaitClock` (`WalkerComponent.cs:1052-1071`) 只推进 `WalkFrame/WalkFrameCursor/WalkRateFps` 并置 `WalkDeltaX=0`；`WalkerComponent.Tick` 的 `ComponentOwnsWalk` 早退 (`:175-185`) 使 `AdvanceGait` 的 X 位移不跑，`LadderClimbRules.StepClimb` (`LadderComponent.cs:76-77`) 只做 `Altitude+=0.8` / `Speed<0.5` 时 `X-=0.5`。源 `UpdatePlaying` 4649-4653 的顺序是 `UpdateActions`(UpdateClimbingLadder) → `UpdateZombiePosition`→`UpdateZombieWalking`(4111-4113) → `CheckIfPreyCaught`；`ZombieNotWalking()` 3961-3995 **不含** `HEIGHT_UP_LADDER`，4134-4137 在 `TrackExists("_ground")` 时取 `GetTrackVelocity("_ground")*mScaleZombie`，4153 `mPosX -= aSpeed`（Reanimator.cpp 1266-1276 = 帧位移×0.01×mAnimRate）。所以源爬梯每 tick 同时有 `_ground` 步态 X 位移 + 慢速 −0.5；项目只有后者。fresh Core oracle：seed 0x5A21 起点后 112 个爬梯 tick 项目 XΔ=−56.0（=−0.5×112），源步行位移应再 −6.9836 → 源 XΔ≈−62.9836；0x6A21 −6.5456；0x5A41 −13.6526。** |

**本轮 fresh 官方门禁/探针全绿，第六轮唯一 VIS FAIL 的“时钟/混合”修复成立**（§3）：M3 **73/0 ×2**、M2 **136/0 ×2**、M1 **144/0 ×2**（digest 未变）、Core **1978/0**、CoordinateGate PASS(205) / LevelIdGate PASS(185)、`git diff --check` exit0；5-3 十张 fresh 截图目检/模板匹配/宽屏几何复核通过。**但 73/0 的官方探针把“爬梯 X 只由 Ladder 的 −0.5/t 驱动”写进了断言**（`R105W5M3Probe.cs:388,505` 的 `midX=z01ClimbStartX−2.0` / `X−2.0`、`W5M3R111Tests.cs:64,66` 的 `WalkDeltaX==0` / `X==x0−2.0`），R111 的 `AdvanceClimbGaitClock` 注释也明确写 “without its _ground displacement”，所以 73/0 结构上抓不到本条。

## 1. 本轮 fresh 官方双窗证据（本席实跑）

Runner=`work\r142-chooser-rerun.ps1`；R93 的段沿用前轮同口径 locale-neutral 副本 `work\r142-chooser-rerun-r13data.ps1`（与官方只差删除 `--locale`/`--lang` 两行，`Compare-Object` 复核）。Godot 全部 `--mute`。800 首跑由 runner 执行 `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly`：**0 errors / 14.68 s**（`runs\w5m3r7vis_800\build.log`，86 B；本次完整重编报 254 条 CS8602/CS0219 等 nullable/未使用既有警告，另跑一次普通 build 168 警告/0 错误，均在 Dev/主工程旧代码，非 R111 引入；门禁是 0 errors）；其余 5 跑 `-NoBuild` 复用同一 freshly built DLL。

| 检查 | 结果 | 证据（相对 DSH工作区） |
| --- | --- | --- |
| `R105W5M3Probe` 800×600 | exit0；**73 pass / 0 fail**；752 行；5 PNG；`:15 visible=800x600`；`:32 root=(0,0) size=(800,600) visible=(800,600) clip=True`；SHA256 `5DA389DD1857038A9BBD54CF387B1F72CC6E59A778AF46F33DD2AD1AB84DFB9D` | `runs\w5m3r7vis_800\run.log`；SUMMARY `:589` |
| `R105W5M3Probe` 1280×720-Wide | exit0；**73 pass / 0 fail**；749 行；5 PNG；`:15 visible=1066x600`；`:32 root=(133,0) size=(800,600) visible=(1066,600) clip=False`；SHA256 `B8962BC97B481CF038BBB589781CCDEE01CCF3415C51D7D630415092E5CBBEAB` | `runs\w5m3r7vis_1280\run.log`；SUMMARY `:589` |
| `R93W5M2Probe` 800×600（locale-neutral） | exit0；**136 pass / 0 fail**；3945 行；SHA256 `93B5919DFA2F594B8DDE84298A69BED2422B1CC4D5799CE071C39190D6163FA8` | `runs\w5m3r7vis_m2_800\run.log`；SUMMARY `:3160` |
| `R93W5M2Probe` 1280×720-Wide（同上） | exit0；**136 pass / 0 fail**；3953 行；SHA256 `D1C6E3C44C6D7A4A99A1A2CF1A48123E7D68AA79C4431F4AF081CE473EF5A4CC` | `runs\w5m3r7vis_m2_1280\run.log`；SUMMARY `:3168` |
| `R49W5M1Probe` 800×600 | exit0；**144 pass / 0 fail**；`VALUES` **91/0**（potCount=25、awardSeed=FLOWER_POT、savedLevel=42）；digest `9C054AD5209480E2` len1068；3080 行；SHA256 `49B97AF1C69AE96EB8CA5D6635969DCA907F51AB4746042366B01CD2B0E2273C` | `runs\w5m3r7vis_m1_800\run.log`；VALUES `:536`、DIGEST `:258/:537`、SUMMARY `:2414` |
| `R49W5M1Probe` 1280×720-Wide | exit0；**144 pass / 0 fail**；`VALUES` **91/0** 同值；同 digest；3080 行；SHA256 `574F7D27FD065226A1B37AE20C0A3564BEC60D6F3ECFF52173EF64CE2358A47B` | `runs\w5m3r7vis_m1_1280\run.log`；VALUES `:536`、DIGEST `:258/:537`、SUMMARY `:2414` |
| `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo` | exit0；**通过 1978，失败 0，跳过 0**；19 s | `work\w5-m3-review7-visual-r141\core-test.log`（334 B，SHA256 `0D0C3E19DCF234B35470D7C853FB81A12B0A47787B35824ED11BECE057ECCE07`） |
| 静态门禁 | CoordinateGate PASS（205 files）；LevelIdGate PASS（185 files）；`git diff --check` exit0 | 本席 console（`COORD_EXIT=0` / `LEVELID_EXIT=0` / `DIFFCHECK_EXIT=0`） |
| 本席仓外 Core 视觉状态 oracle（§2.3 / §3） | exit0；**54 行**；`ORACLE-BAD-TOTAL=0` | `work\w5-m3-review7-visual-r141\scratch-oracle-run.log`（7970 B，SHA256 `49F61642E088B48539B4D91F2FB4B78B72339643703552616050377E462B306E`）；`scratchcore\Program.cs`（11600 B，SHA256 `E3FDBC5379F68C20EB7C172E7D0B738E15B6CB225BFD8558F3E9B838726F60FA`） |

六份 Godot runner 均 `exit=0 timedOut=False`；全日志无任何 `R105M3/R93M2/R49 FAIL` 行。

**双窗逐条归一比较**：把两窗 M3 的 74 条 `^R105M3 (PASS|SUMMARY)` 行按位置配对，仅归一 `tag=/wide=/out=/visible=800x600|1066x600/文件名` 后逐条比较 → **0 条差异**（所有实测数值、R111 两行逐字相同）。

复现命令（cwd `D:\all\项目\DSH工作区`）：

```powershell
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r7vis_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r7vis_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5m3r7vis_m2_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5m3r7vis_m2_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r7vis_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r7vis_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo
```

## 2. 新 FAIL 详证 — W5-M3-R7-VIS-01：R111 爬梯步态只补时钟，缺源 `UpdateZombieWalking` 的 `_ground` X 位移

### 2.1 原版：`HEIGHT_UP_LADDER` 的每个 tick 仍然跑 `UpdateZombieWalking` 的 `_ground` 位移，与 `UpdateClimbingLadder` 的 −0.5 叠加

- 源 `Zombie.cpp:4649-4653`（`Zombie::UpdatePlaying`）：`if (!IsImmobilizied()) { UpdateActions(); UpdateZombiePosition(); CheckIfPreyCaught(); ... }`。`UpdateZombiePosition()` (`:4258-4264`) 第一件事就是 `UpdateZombieWalking();`，**没有任何 `HEIGHT_UP_LADDER` 早退**（只有 bungee/boss/rising/ zombiquarium 在 `:4260-4262` 早退）。
- `UpdateActions()` `:4437-4439`：`if (mZombieHeight == ZombieHeight::HEIGHT_UP_LADDER) UpdateClimbingLadder();` → `:4418-4422` `mAltitude += 0.8f; if (mVelX < 0.5f) mPosX -= 0.5f;`。随后函数继续，不 return，之后同一 tick 的 `UpdateZombiePosition()` 再进 `UpdateZombieWalking()`。
- `UpdateZombieWalking()` `:4111-4113`：`if (ZombieNotWalking()) return;`。`ZombieNotWalking()` `:3961-4028` 的列表：`mIsEating || IsImmobilizied()`、`PHASE_LADDER_PLACING`、`HEIGHT_IN_TO_CHIMNEY`、`HEIGHT_GETTING_BUNGEE_DROPPED`、`HEIGHT_ZOMBIQUARIUM` 等——**没有 `HEIGHT_UP_LADDER`**（`PHASE_LADDER_PLACING` 是搭梯停走，与本条 `HEIGHT_UP_LADDER` 是两件事）。爬梯时 `mIsEating=false`（`EatPlant` 7046 先 `StopEating()`，且 `CheckIfPreyCaught` 6857 对 `HEIGHT_UP_LADDER` 早退，不会再 `StartEating`）。
- `UpdateZombieWalking()` `:4134-4137`：`else if (aBodyReanim->TrackExists("_ground")) { aSpeed = aBodyReanim->GetTrackVelocity("_ground") * mScaleZombie; }`，`:4152-4154` `mPosX -= aSpeed;`（普通非倒退僵尸）。`Reanimation::GetTrackVelocity`（`PvzpLib\Reanimator.cpp:1266-1276`）= `(transX[after]−transX[before]) * 0.01 * mAnimRate`，正是项目 `WalkerComponent.AdvanceGait` `:1090-1098` 的同一式子。爬梯不调 `UpdateAnimSpeed` 改成 0（`mAnimRate` 保持 `StartWalkAnim` 已设的 `mVelX*(frameCount/distance)*47/scale`，`ZombieNotWalking` 不含 UP_LADDER），所以 `_ground` 速度仍是走路时的值。
- 结论：源爬梯的每 tick X = `−(mVelX<0.5 ? 0.5 : 0)` + `−_ground 步态位移`；**不是只有 −0.5**。

### 2.2 项目：`ComponentOwnsWalk` 早退只跑 `AdvanceClimbGaitClock`，它明确不给 X；`StepClimb` 只有 −0.5

- `src\Actors\LadderComponent.cs:15-25` `BeginClimb` 置 `ComponentOwnsWalk=true`；`:63-84` `StepClimb` 仅 `:76` `Altitude += spec.ClimbStep`、`:77` `if (Speed < threshold) X -= ClimbSlowStepX`。
- `src\Actors\WalkerComponent.cs:175-185`：`if (actor.ComponentOwnsWalk) { if (actor.LadderClimbActive && actor.IsAlive) AdvanceClimbGaitClock(actor); return; }`——**整个 `AdvanceGait`（`:1073-1114`，唯一施加 `_ground` deltaX 的地方）不跑**。
- `WalkerComponent.cs:1052-1071` `AdvanceClimbGaitClock`：`actor.WalkDeltaX = 0f;` 并只更新 `WalkRateFps/WalkFrame/WalkFrameCursor`；注释自述 “The same rate/frame formula as AdvanceGait, without its _ground displacement.”
- 所以 R111 补的是 **时钟**（R6-VIS-01 的定格问题，修复成立，§3），但源的 `UpdateZombieWalking` 在这一 tick 除了推进钟还做了 X 位移——这一半仍缺失。整段 112 个爬梯 tick 项目 `WalkDeltaX` 恒 0（oracle `badTicks=0` 即项目自洽的 −0.5/t，不是源自洽）。

### 2.3 本席 fresh Core 视觉轨迹 oracle（仓外，未改仓内）

`work\w5-m3-review7-visual-r141\scratchcore`（直接引用本席 fresh build 的 `.godot\mono\temp\bin\Debug\PVZGodotZP.Core.dll`；读 `WalkLocalFrame/WalkFrame/WalkFrameCursor/WalkRateFps/WalkDeltaX/ComponentOwnsWalk/LadderClimbActive/Altitude/X`）。`[E]` 段在同一帧序列上按 `AdvanceGait` 的公式逐 tick 累加被项目跳过的 `_ground` 位移（`−(g[f+1]−g[f])*PixelsPerUnit*(rate/100)*ZombieScale`），对照项目实测 XΔ。

```
[E] seed=0x5A21 omittedClimbTicks=112 totalClimbTicks=113 projectXdeltaOverOmittedTicks=-56 sourceWalkingGaitDeltaOmitted=-6.9836254 => sourceClimbXdeltaOverOmittedTicks=-62.983624 (avg omitted/tick -0.062353797 on top of project -0.5)
[E] seed=0x6A21 omittedClimbTicks=112 totalClimbTicks=113 projectXdeltaOverOmittedTicks=-56 sourceWalkingGaitDeltaOmitted=-6.545641 => sourceClimbXdeltaOverOmittedTicks=-62.545643 (avg omitted/tick -0.058443222 on top of project -0.5)
[E] seed=0x5A41 omittedClimbTicks=112 totalClimbTicks=113 projectXdeltaOverOmittedTicks=-56 sourceWalkingGaitDeltaOmitted=-13.652631 => sourceClimbXdeltaOverOmittedTicks=-69.65263 (avg omitted/tick -0.12189849 on top of project -0.5)
ORACLE-BAD-TOTAL=0
```

（`scratch-oracle-run.log:48-53`）三个 seed 的 `_ground` 帧相位不同所以漏值不同（每 tick −0.058…−0.122 px 平均；个别帧的 `_ground` delta 单 tick 可到 −0.64 px，见 `POST+1 delta` 与 `projectXdelta` 差：−56.6363 里含爬梯结束当 tick 恢复的 1 次 AdvanceGait −0.63632）。112 个“仍 active”的 tick 项目正好 −56.0 = −0.5×112（`badTicks=0`，逐 tick 校验 X−0.5、alt+0.8、`WalkDeltaX==0`）。爬梯开始的那一 tick（BeginClimb）项目已在 Walker.Tick 的 AdvanceGait 里走过一次 X，与源 tick T 的 UpdateZombieWalking 对齐；**缺口从 T+1 到结束前共 112 tick**。

对照：同一 `[A 0x5A21]` 爬梯结束 (Altitude 89.6→Falling) 之后 `WalkerComponent.Tick` 恢复 `AdvanceGait`，`POST+1 local=3.8544452 delta=0.10262823 rate=10.485922 alt=88.400055 x=173.73494`（X 从 173.87126 → 173.73494，−0.13632/t）——`_ground` deltaX 是活的、只在爬梯的 `ComponentOwnsWalk` 分支被抑制。

**后果/可达性**：5-3 首通 allowed=Z_01/Z_02/Z_22，Z_22 的梯子放在 WALL_NUT/TALL_NUT/PUMPKIN 上，普通僵尸走入已有梯格（R111 官方探针本身这条路径）即触发。整段爬梯横向少走约 6.5–13.7 px（本席样本；随 seed/速度/`_ground` 帧相位变化），爬梯结束后的落点 X 偏右同量，其后行走/啃食/小推车接触全部跟偏。并且源的 `UpdateClimbingLadder` 每 tick 用 `PixelToGridXKeepOnBoard(mX+5+alt*0.5)` 查梯，X 轨迹不同还可能影响判定列/翻越时刻（后者未单独动态复算，仅列作后续风险）。这是坐标/可见运动 FAIL，非 RNG/数值舍入。

**为何前六轮没抓到（新角度）**：前轮只读了肢体重绘时钟（R6-VIS-01）、`WalkHardCutPending`/blend、altitude/落点终值（`maxAlt=89.6`、`falling=True` 都成立于这个错 X 上）；R105 探针把 `X−2.0/4t` 写成 PASS 的正向条件，等于把项目自己的偏差契约钉成了期望。本轮第一次把源的 `UpdateZombieWalking` 在 UP_LADDER 下的 `_ground` 位移按逐 tick 同一帧序列算出来，和项目 X 实测量对账。

**修复方向（给制作者）**：爬梯 tick 既推进时钟也施加 `_ground` deltaX（等价于让 `AdvanceGait` 的位移段在 `ComponentOwnsWalk && LadderClimbActive` 时也跑，但时钟只加一次、不要 `AdvanceGait` + `AdvanceClimbGaitClock` 双推）；`StepClimb` 的 alt/慢速 −0.5 保留。同步更新被写反的 pins：`W5M3R111Tests.cs:64,66`（`WalkDeltaX==0`、`X==x0−2.0`）与 `R105W5M3Probe.cs:388,505`（`midX=...−2.0`、`X−2.0`），改 pin 为源式 “慢速 −0.5 + `_ground` 当帧 deltaX”。注意 4t 的期望 X 不再是整数 −2.0。

## 3. 第六轮 VIS FAIL（W5-M3-R6-VIS-01）的 R111 修复复验 — 时钟/混合 PASS（但 X 见 §2）

| 项 | 双窗一致实测（800 :行号 = 1280 同行号） | 判定 |
| --- | --- | --- |
| pre-placed 梯 Z_01 首次爬梯（真窗） | `:489` `climb=True maxAlt=89.60005 useCol=2 falling=True wallHP=4000/4000 climbStepDraws=0 sawAttacking=False ateFlag=False speed=.31975013→.31975013 anim=anim_walk→anim_walk ageAtClimb=608 mod4=0 midLocal=38.3998→38.955067 midCursor=38.3998→38.955067 midAlt=0→3.2 midX=230.75815→228.75815 midRate=14.183293` | 时钟/姿态 PASS；**midX −2.0 正是 §2 的错契约** |
| R109 已吃→梯后来 StopEating blend20（真窗） | `:575` `climb=True local=0→0.55205524 cursor=0.55205524 rate=14.101411 blend=20→16 activeBlend=True clip=anim_walk/anim_walk alt=0→3.2 x=230.111→228.111` | 时钟/blend PASS；X 同 |
| fresh Core oracle `[A]` 3 seed preplaced | `:2-27` 0x5A21 age820/0x6A21 age836/0x5A41 age616 均 `%4==0`、sawAttacking=False、ateActive=False；112 tick 逐步 `minDelta≈maxDelta≈rate/100*46/47`、`badTicks=0`、alt 逐 tick +0.8、X 逐 tick −0.5、`WalkDeltaX==0` | 时钟 PASS、无零步/无双推；X 缺位 = §2 |
| fresh Core oracle `[B]` R109 late-ladder | `:29-36` lateLadder climbAt=4 age=668(%4=0) hardCut=False local0=0 rate=13.996317；112 tick minDelta=.13698483 maxDelta=.1369853 badTicks=0 endLocal=15.479312 endAlt=89.400055 | PASS（blend20 已由真窗 :575 断言 20→16） |
| fresh Core oracle `[C]` **Z22 自己放梯→爬**（R111 探针没有 mid-climb 读数的第三条路径） | `:38-45` sawPlacing=True carrying0=True climbAt=275 ladders=(2,0) local0=0.15737318 anim=anim_walk speed=.36249697 rate=16.079433 hardCut=True shield=0；112 tick minDelta=.15737247 maxDelta=.15737343 badTicks=0 endLocal=17.940552 maxAlt=89.60005 | PASS（时钟在第三条路径也推进；hardCut=True 是 DetachShield 的 startwalk(0) 语义） |
| fresh Core oracle `[D]` chilled 爬梯 | `:47` applied=True chilledTicks=499 rateBefore=10.485922 rateAfter=5.242961 ratio=0.5 delta=0.051315308 stepExp=0.051314086 | PASS（新时钟尊重 0.5× chilled） |
| 爬梯结束后衔接 | `[A/B/C] POST+1..6`：`falling=True` 后 local 继续 +delta、rate 不变、X 恢复 `_ground` 位移，无重置/跳帧 | PASS |

## 4. 5-3 UI 视觉 / 宽屏 / 像素复核（fresh）

- **10 张 fresh 截图目检**（800/1280 各 5，`w5m3r7vis_{800,1280}_{01..05}_*.png`）：`01_53_chooser35_kernel`=35 卡（8 列×4+末行3，6 槽含 KERNEL_PULT(100)）；`02_53_battle15pots`=15 盆 cols0..2×rows0..4、6 卡；`03_kernel_butter_hit` 黄油头顶可见；`04_53_ladder_on_wallnut` 梯子在 WALL_NUT 前、Z22 在梯上（**现在是连续行走帧的爬姿，不再定格**）；`05_53_after_ladder_scenarios` 无白边/撕裂/越框。宽屏构图与 800 一致，多出两侧街景（visible 1066×600，root=(133,0)）。
- **跨轮确定性**：fresh 800 的 01–03 SHA256 与 R6 `w5m3r6vis_800` 逐字节相同（01 `9F62792D3E02EF74…`、02 `60BB2BE1A4365AF4…`、03 `DF960352C6F7E3B7…`）；1280 的 01–03 也与 R6 相同（`3A61D219AE14FDC9…` / `DFF8D86243C2E6F4…` / `C1C6DE9F94866AA3…`）。**只有 04 与 05 变**：800 04 `E6B14F83023847BC…`（R6 `4BDF2A1AEFED6F8B…`）、05 `9DEDBEF7659B8D56…`（R6 `34A72FA65C4CFA11…`）；1280 04 `579BCA681B3F9247…`（R6 `D0F7E669F84D9669…`）、05 `18EEF4BA4C585F9A…`（R6 `B592192BCB56E3EB…`）。变因 = 爬梯时步态时钟现在前进（04 的 Z22 爬姿换帧），不是渲染回归。
- **fresh 模板匹配**（`work\w5-m3-review7-visual-r141\tm_fresh.py`，原贴图 + 新截图，非复用前轮）：黄油 52×49 alpha≥128 全图匹配 800 top-left **(667,362)** err 3.200；1280 bilinear 降 1066×600 后 **(800,362)** err 8.733 = 133+(667,362)。梯子 `Zombie_ladder_5.png`×0.8：800 **(225,126)** err 39.77、wide 降采样 **(358,126)** err 32.9 = 133+225；05 下排梯 800 (225,466)、wide (358,466) 也 +133。与 R5/R6 一致（世界坐标 666.9911,361.96518 / GridToPixelX(2)+25、GridToPixelY(2,0)−4）。
- **宽屏几何**：800 root (0,0) 800×600 visible 800×600 clip=True；1280 root (133,0) 800×600 visible 1066×600 clip=False（各窗 `run.log:15,:32,:270`）。R111 只改 `WalkerComponent/ActorInstance/ActorSimulation` 的吃/爬更新（`git diff efb3760..HEAD --stat`: 3 src actor + probe + tests + docs），无 viewport/widescreen/ContentOffset 进入玩法；CoordinateGate PASS 205 files、LevelIdGate PASS 185 files。§2 的 X 是 HUD 无关的舞台绝对坐标差，与宽屏无关（两窗数值相同）。

## 5. 已做 / 未做 / 边界（诚实）

- **未重扫**：4-1 之前、第四大关旧全量；**未跑** validate-data / golden / selftest / capability（视觉席只 fresh 三探针双窗 + Core + gates）。**未听感/录波**（全部 `--mute`，只读 CueLog/状态）。**未**自然打通 20 波到奖励；**未**跑 CN/HD/全屏/第三窗；**未**验 finished-adventure replay（deferred）。
- **magnet×Ladder**：按 §8.12 defer 到 M4 前，不计 FAIL、不声称已修；本轮未碰。
- **R7-VIS-01 的证据层级**：源逐行 + fresh Core 动态量化（同一 Core.dll，读呈现接口 `WalkLocalFrame` 等字段 + `ActiveWalk.GroundFor/WalkAnimation` 数据）+ 官方真窗两行（证明现网 X 实测 −0.5/t 与 −2.0/4t）。未改生产探针去真窗读“源式 X”（需改 probe/tick 合同，本席只读）；`[E]` 的 source 期望是逐 tick 按源公式复算，不是跑了原版。
- 并行 DATA/MECH 席如果另有 FAIL，非本席发现、不计入本席数字；本席只新增本文件。
- OBS（非 FAIL）：`w5m3r7vis_*` 日志里 `WARNING: reanim 'FinalWave': no animations found, adding anim_all` 仍存在（与 R5/R6 同，非新增）。

## 6. 本轮新方法 & 判定

- 新角度 ①：**把“爬梯是否执行源 `UpdateZombieWalking` 的 `_ground` 位移”当被测对象**——前六轮只测 alt 终值/时钟/混合/落点状态，未把每 tick 世界 X 与源 `UpdateZombieWalking` 对照；R111 的注释/探针把 “X not gait-moved” 当成正确，本轮按 `Zombie.cpp:4111-4154,3961-4095,4649-4653,4404-4433 + Reanimator.cpp:1266-1276` 复算，逐 tick 同一 `_ground` 帧序列求和得 −6.98/−6.55/−13.65 px 漏量。
- 新角度 ②：fresh Core oracle 新增 **Z22 自己放梯→爬**（`[C]`，官方探针/R111 测试都没有的第三路径）的 mid-climb 读数，及 3 条路径的 **112 tick 逐 tick 时钟增量/不重算/不位移叠加**、chilled 0.5× (`[D]`)、fall 后衔接（POST+1..6）。
- 新角度 ③：fresh 双窗 **全量 PASS 行按位归一 diff（0 差异）**、fresh 模板匹配（黄油/梯子，含 05 下排梯）、跨轮截图 SHA256 对账（01–03 同 / 04–05 变且归因 R111 步态帧）。
- 判定：**FAIL — W5-M3 第七轮视觉 / 坐标 / 宽屏席，审定 HEAD 0037cbf（clean），首通范围：新 VIS/坐标产品 FAIL=1（W5-M3-R7-VIS-01）；官方三探针双窗、Core 1978/0、gates 全绿，R6-VIS-01 的时钟/blend 修复复验成立。** 本席未改 production/test/data、未 commit，仓内只新增本文件。

## 7. 证据索引

- 官方 fresh：`runs\w5m3r7vis_800\run.log`（`:15,:32,:270,:489,:575,:589` SUMMARY）、`runs\w5m3r7vis_1280\run.log`（同）、`runs\w5m3r7vis_{m2,m1}_{800,1280}\run.log` 六份 SUMMARY；`runs\w5m3r7vis_800\build.log`。
- 本席仓外：`work\w5-m3-review7-visual-r141\scratch-oracle-run.log`（54 行；`:2-27` A、`:29-36` B、`:38-45` C、`:47` D、`:48-53` E）、`...\scratchcore\Program.cs` + `W5Review7VisualProbe.csproj`、`...\tm_fresh.py` + `tm_fresh.out`、`...\core-test.log`、`...\build-verbose.log`、`...\w5m3r7vis_1280_03_down.png`。
- 源码定位：`src\Actors\WalkerComponent.cs:175-185,1052-1071,1073-1114,522-538`；`src\Actors\LadderComponent.cs:15-25,63-84`；`src\Actors\ActorSimulation.cs:330-332`；`src\Dev\R105W5M3Probe.cs:388,505`；`tests\PVZGodotZP.Core.Tests\W5M3R111Tests.cs:64,66`；源 `Lawn\Zombie.cpp:4111-4177,4258-4264,4404-4433,4649-4657,3961-4028`；`PvzpLib\Reanimator.cpp:1266-1276`。
