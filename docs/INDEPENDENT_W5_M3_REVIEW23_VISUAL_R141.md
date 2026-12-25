# W5-M3 第二十三轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证日期：2026-12-25。验证者：fresh `w5-m3-review23-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review23`（lead 派工：角度=W5-M3 第二十三轮视觉/坐标/宽屏；报告 `docs\INDEPENDENT_W5_M3_REVIEW23_VISUAL_R141.md`）。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD **`87473d2e5c7fc386c32a83b325abec68cc66ac8c`**（`87473d2`，R125）。开工 `git status --short` 为空；并行 DATA/MECH 两席本轮 docs 在本席落盘前出现（untracked）；本席未改 production/test/data、未 commit；仓内只新增本文件。仓外证据根=`D:\all\项目\DSH工作区`；本轮 scratch=`work\w5-m3-review23-visual-r141`；原版对照=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 已读/核对：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` 关键范围与 §8.11 finished replay deferred、§8.12 磁力×Z22 Ladder defer（到 M4 前，不阻断 M3）；`docs\W5_M3_R105.md`–`W5_M3_R125.md` 逐轮标题/结论（R125 全文；题述合并文件 `W5_M3_R105-R125.md` 仓内不存在，按前轮惯例改读逐轮原文）；`INDEPENDENT_W5_M3_REVIEW1..22_{DATA,MECH,VISUAL}_R141.md` 结论/FAIL 主表全量检索 + R21/R22 VISUAL 全文；本轮现场重读源 `Zombie.cpp:4404-4440,6389-6406,6722-6822,7033-7055,8846-8887`、`Reanimator.cpp:1335-1345,1065-1073`，项目 `ActorInstance.cs`、`ActorSimulation.cs`、`WalkerComponent.cs`、`LadderComponent.cs`、`PlantStackRules.cs`、`PlantZombieActors.cs`、`ActorSprite.cs`、`AlmanacOverlay.cs`、`almanac.json`。
> 范围：只验 **5-3 / 5-2 / 5-1 / R121–R125 近期改动**，**首通**。W5 finished-adventure replay 与磁力吸 Z22 Ladder 按 SCOPE **deferred**，未修、不计 PASS/FAIL。未重扫 4-1 之前或第四大关旧全量。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第二十三轮 视觉 / 坐标 / 宽屏席（审定 HEAD `87473d2`，首通范围）：本席新 FAIL = 1（`W5-M3-R23-VIS-01`）。**

| 新 FAIL | 严重度 / 门 | 一句话 |
| --- | --- | --- |
| **W5-M3-R23-VIS-01** | 中（G1/G2：爬梯状态被破盾打断，角色悬在 Altitude 6.4 当普通走路） | **携梯 Z_22 走入住已有梯子的格子 → 仍带 LADDER 盾 500 开始爬梯（源正解）→ 爬到 `Altitude=6.4` 时被 500 Normal 打空自己的盾。项目 `ActorInstance.cs:1057-1068` 的 shieldDepleted 分支把 `LadderClimbActive=false; ComponentOwnsWalk=false; WalkOverride=null`；源 `DetachShield`（`Zombie.cpp:8846-8887`）只改 phase/outerarm group/StartWalkAnim(0)，绝不动 `mZombieHeight=HEIGHT_UP_LADDER`，`UpdateActions`（`:4437-4440`）下一 tick 仍 `UpdateClimbingLadder`（`:4404-4433`）。真窗实测 hit 后 `climbActive=False owningWalk=False Falling=False alt=6.4000006` 永远不动（后续 12 Step / 解冻后再 400 Step 仍 6.4），X 却继续走（236.29→234.27）；不爬完、不 Falling、悬空行走。unfrozen 与 butter-frozen 两路、双窗同值。** |

- **R125 的 A/B/C 三路修复经本席全新 seed 双窗复验成立**：黄油行走 / IceTrap 行走 / 黄油 PLACING 破盾 → 立即 `anim_walk*` cursor0 auto=false blend0(max0,active=false) groups1/0/0/0、`WalkHardCutPending` 已消费、RNG hash 不变；5 个 frozen tick 保持 cursor0；解冻后 WalkFrameCursor>0、无 spurious blend、groups 仍 1/0/0/0。**R125 D（pre-beat 假 Attacking）只修了 clip/cursor**：clip=anim_walk cursor0 auto=false 成立，但 `MaxBlendCounter=19/HasActiveBlend=true`（`ClearWalkBlendPending=false`），**与并行 DATA 席 `W5-M3-R23-DATA-01`、MECH 席 `W5-M3-R23-MECH-01` 同根因**；本席用新 seed 独立复现，并补测 unfrozen pre-beat 破盾亦 `blend=20 active`、buttered `19 active`，故不另计为本席新 FAIL。
- **R125 Almanac live Z22 修复经本席 5-3 关内入口双窗独立复验 PASS**：groups ladder1/hand2/lower2/upper0/innerHand2=0/innerarm_hand=0；additive 物化序 upper15 < inner16 < ladder17 < hand18 < lower19；源组 vs 缺组反事实 800 changed**148** bbox (572,232)..(630,247)、1280 changed**213** bbox (847,278)..(916,297)，alphaChanged=0，restore 0 diff；`ShowZombie(0)`→`ShowZombie(21)` 重建后组仍 1/2/2/0；真 Escape 两次关闭后 flag=false/Active=null/未 paused/无 `Zombie_ladder_anim_idle` 残留，底层 5-3 预览仍 1/2/2/0、IsPreview=true。
- **旧 R22 探针在本 HEAD 真窗回归 96/0（原 90/6）**：四条 source-oracle 与两条 5-tick 持续性共 6 个旧 FAIL 全部转为 PASS（`w5r23v_r22reg_800`，SUMMARY `:2132`），R124/R123/R120/R121 原有 pin 全保留。
- **其它 fresh 门禁全绿**：官方 R105 M3 双窗各 **141/0**、R93 M2 双窗各 **142/0**、R49 M1 双窗各 **144/0**；Core **1999/0/0**；CoordinateGate PASS 205 files；LevelIdGate PASS 185 files；fresh build exit0、0 errors。绿与 FAIL 不矛盾：官方 141 项没有“携梯 Z22 用已有梯爬到中途被破盾”的断言（此前从未构造过该入口）。

## 1. 本轮 fresh 实跑

| 检查 | 结果 | 证据（相对 `D:\all\项目\DSH工作区`） / 大小 / SHA256 |
| --- | --- | --- |
| 官方 R105 `R105W5M3Probe` 5-3 800×600 | exit0；**141 / 0**；14.99s；SUMMARY `:847` | `runs\w5m3r23vis_m3_800\run.log`；157163 B；`F9C36C4A110C117C7039E79FF62263F286EB4E99750133BC6907D767D4C19464` |
| 官方 R105 5-3 1280×720-Wide | exit0；**141 / 0**；15.32s；`:847` | `runs\w5m3r23vis_m3_1280\run.log`；156433 B；`272BC0BDC519B9ABD1B7E75D02BF418ED27066CE50EC0284721A68141F47A6B2` |
| 官方 R93 M2 5-2 800×600 | exit0；**142 / 0**；45.60s；`:3318` | `runs\w5m3r23vis_m2_800\run.log`；635257 B；`1D3C5352AA9740C0582607AE506D010CDB8BF939D8B3DD00DBA015C9F8D8A85E` |
| 官方 R93 M2 1280×720-Wide | exit0；**142 / 0**；50.52s；`:3326` | `runs\w5m3r23vis_m2_1280\run.log`；636231 B；`CF7F3212245883C1D70E7943623FBFE6CBAFF528D8E0ADCAAF2D6A399877F03D` |
| 官方 R49 M1 5-1 800×600 | exit0；**144 / 0**；20.18s；`:2414` | `runs\w5m3r23vis_m1_800\run.log`；429001 B；`1584DA29F665CF5B3E9AF5D1DC214283EE79DA4722891465B5ABDB6C8E16E9CF` |
| 官方 R49 M1 1280×720-Wide | exit0；**144 / 0**；25.02s；`:2414` | `runs\w5m3r23vis_m1_1280\run.log`；429014 B；`AF7C30F7F195336559C7882E9A38157C060CEDF078657B8415BAE2BDB003B82D` |
| fresh 主仓 build（800 首跑内） | exit0；`0 个错误`（12.31s；`/clp:ErrorsOnly`） | `runs\w5m3r23vis_m3_800\build.log`；84 B |
| 自写 scratch `W5Review23VisualProbe` 800×600（最终 800b） | exit0；**90 pass / 8 fail**；19 PNG；17.69s；SUMMARY `:2204` | `work\w5-m3-review23-visual-r141\runs\w5r23v_800b\run.log`；498053 B；`1CB36AA07B39B45CB459B249C23520C834D2C3E21D04BE6159CE0F124419390F` |
| 自写 scratch `W5Review23VisualProbe` 1280×720-Wide（最终 1280b） | exit0；**89 / 9**（8 条同 800b + 1 条本席探针 wide 坐标断言错误，§5）；19 PNG；SUMMARY `:2204` | `...\runs\w5r23v_1280b\run.log`；495756 B；`0F77359F00FB34BCC226435FFD995C6D33C84EFF2DFFBAD5CB254279DF93E545` |
| 上轮 `W5Review22VisualProbe` 同 HEAD 真窗回归 800×600 | exit0；**96 pass / 0 fail**（原 90/6）；36 PNG；16.35s；SUMMARY `:2132` | `...\runs\w5r23v_r22reg_800\run.log`；471340 B；`DF7B366CE29749CEE572C4E7E14275FD945224F9127AEFDB83B529AA2C799759` |
| Core 全量 `dotnet test ... -c Debug --no-build --nologo` | exit0；**1999 passed / 0 failed / 0 skipped** | `work\w5-m3-review23-visual-r141\core-test.log`；334 B；`6EF1BEA5426CCD872470BD14A50596A8F1203CE9965522BA890F332CF2505A46` |
| CoordinateGate / LevelIdGate | PASS 205 files / PASS 185 files | `...\coord-gate.log` `8DBEC905…A42F`；`...\levelid-gate.log` `76579964…D955` |

scratch 头两行确认真窗非 headless：800 `visible=800x600`、`WIDESCREEN ... position=(0,0) clip=True`；1280 `visible=1066x600`、`WIDESCREEN ... position=(133,0) size=(800,600) clip=False`。scratch 探针 `work\w5-m3-review23-visual-r141\scratchproj\src\Dev\W5Review23VisualProbe.cs` SHA256 `1846577093FCF2A3FBD1C84B375FF7CC9C6A67154416A53DEF232B50B92D0DA1`。

## 2. 新 FAIL — W5-M3-R23-VIS-01：携梯 Z22 用已有梯爬到中途被破盾 → 爬梯状态被错误取消，悬在 Altitude 6.4 继续走

### 2.1 源应然（新入口，之前从未被构造）

- 源 `Zombie.cpp:6389-6406` `CanTargetPlant`：`mZombiePhase==PHASE_LADDER_CARRYING` 且该格**已有梯**时 `aPlaceLadder=false`。于是 `ATTACKTYPE_LADDER` 被拒（不再放新梯），而 `ATTACKTYPE_CHEW` 反而通过。带自己 LADDER 盾的第二个 Z22 走到此格，吃拍执行 `EatPlant` `7044-7055`：`StopEating()`（`mIsEating=false` 立即 return）→ `mZombieHeight=HEIGHT_UP_LADDER; mUseLadderCol=col` → return。**它不 DetachShield，盾 500 原样保留，直接开始爬前一个 Z22 留下的梯子。** 源 `CanTargetPlant` 既有梯检查是 **thePlant 的格子** `GetLadderAt(thePlant->mPlantCol, mPlantRow)`，与已放梯对得上。
- `Zombie.cpp:4074-4109` `UpdateLadder`：只有 `PHASE_LADDER_CARRYING && HEIGHT_ZOMBIE_NORMAL && FindPlantTarget(ATTACKTYPE_LADDER)` 才转 PLACING；已有梯时该目标为 null，**不会**走放置。
- 爬到中途盾被打空 → `TakeShieldDamage→DropShield→DetachShield` `Zombie.cpp:8846-8887`。LADDER 分支只做：`ReanimShowPrefix("Zombie_outerarm", NORMAL)`；`mZombiePhase=PHASE_ZOMBIE_NORMAL`；`mIsEating? PlayZombieReanim(anim_eat,20): StartWalkAnim(0)`；清 `mShieldType/mShieldHealth`。**全文没有改 `mZombieHeight`、`mAltitude`、`mUseLadderCol`。**
- `Zombie.cpp:4437-4440` `UpdateActions` 顶部 `if (mZombieHeight==HEIGHT_UP_LADDER) UpdateClimbingLadder();` 与 phase 无关。`UpdateClimbingLadder` `4404-4433`：每 tick `mAltitude += 0.8`、`mVelX<0.5` 时 `mPosX-=0.5`，到 `>=90` 才 `HEIGHT_FALLING`（`4431`），随后 `UpdateZombieFalling`。故**源此后仍继续爬完并翻上屋顶下落**，只是身体 clip 按 `StartWalkAnim(0)` 立即换成 `anim_walk`/`anim_walk2`（blend0，冻结时 rate0）。
- 项目 `PlantStackRules.cs:301-310` 已按源实现「已有梯 → placeLadder=false / Ladder 拒绝、Chew 允许」，所以第二条 Z22 **确实**走 `WalkerComponent.cs:608-615` 的已有梯入口 → `LadderClimbRules.TryStopForLadder`（`LadderComponent.cs:35-69`）→ `BeginClimb` 置 `LadderClimbActive=true; ComponentOwnsWalk=true`（`:17-19`），且**不**清 `LadderCarrying/ShieldHealth`。这前半段正确。

### 2.2 项目缺口（根因：R106 起 shieldDepleted 的“搬梯状态复位”把正在进行的爬梯也取消了）

- `src\Actors\ActorInstance.cs:1051-1078`：盾归零（`shieldDepleted`）且 `Definition.Ladder is not null` 时无条件执行 `LadderCarrying=false; LadderPlacing=false; …; LadderClimbActive=false; ComponentOwnsWalk=false; WalkOverride=null; WalkHardCutPending=true; … Phase=Walking`（`:1059-1068,1078`）。无论当时是否在爬梯。
- `src\Actors\ActorSimulation.cs:331-332`：`if (actor.IsZombie && actor.IsAlive && actor.LadderClimbActive) LadderClimbRules.StepClimb(...)`——一被清就不再爬。`Falling` 也没置（只有 `LadderClimbRules.StepClimb` 的缺梯/到顶分支 :82-93 才置），因此 `Altitude` 停在 6.4、`Falling=false`。
- 之后 Walker 以普通 Walking 继续：`WalkerComponent.cs:175-184` 只有在 `ComponentOwnsWalk && LadderClimbActive` 才 `AdvanceClimbGait`；被清后回 `TickActions` 走普通 `_ground` 步态，X 继续减。绘制用 `Sprite.SetAltitude(State.Altitude)`（`PlantZombieActors.cs:1968`）→ 僵尸悬在 6.4px 高度行走。
- `TryStopForLadder` 的 `BeginClimb` 还要求 `actor.Altitude <= 0.001f`（`LadderComponent.cs:66-68`），此时 alt=6.4 → 再也无法重新 BeginClimb；`LadderComponent.cs:157,221` 的爬梯/放置入口也因 `LadderClimbActive=false`/`LadderCarrying=false` 不会再救回。状态**永久**（直到被杀/其它外部事件）。
- R125 的 frozen 消费 `ConsumePendingDetachWalkRestart`（`PlantZombieActors.cs:2203-2212,2589-2597`）在这个入口确实把 clip 切到 `anim_walk` cursor0（本席实测 PASS，见 §3），但那只补了 clip；`LadderClimbActive=false` 依旧 → **冻结/非冻结都一样中止爬梯**。

### 2.3 真窗复现（双窗逐字同值；新 seed 2026122731 unfrozen / 2026122732 buttered）

夹具（`W5Review23VisualProbe.R23ClimbCarryBreakCase`）：真实 5-3 LevelScene → 真实 chooser 6 选 → Battle（20 波）→ `PlantOnPreset(rt,"WALL_NUT",2,0)`（预置盆上的 WALL_NUT，`P_04`）→ `SpawnZombieAtForTest("Z_22",330,0)` 第一只 → 它自然走到放置（placedAt 271 / 275）→ `AddLadderAt(2,0)` → DetachShield → 开始爬。**把第一只 Z_22 用 1e6 Normal 移走以隔离第二条**（只为夹具确定性；梯与 WALL_NUT 都还活着：`hasLadder=True plantAlive=True`，800b `:1966`；自然局中第一条还在啃 WALL_NUT 时第二条即可抵达，同样成立）→ 再 `SpawnZombieAtForTest("Z_22",330,0)` 第二只 → 它**不**再放置（已有梯），`climbAt=223` 开始爬，`LadderCarrying=true, ShieldHealth=500/3, LadderUseCol=2, LadderPlacing=false`（800b `:1969`）→ 再 8 Step 到 `Altitude=6.4000006`、`LadderClimbActive=true`、clip=`anim_ladderwalk` cursor≈34.14（`:1971`）→ 打 500 Normal（黄油路先 `ApplyButterToActor` 冻住，`:2194` 实测 Immobilized/climb active/shield500/clip anim_ladderwalk）。

| 变体 / 窗口 | hit 后即时（真实 `_Process` 2 frame，无手调 Sync） | 之后 |
| --- | --- | --- |
| **unfrozen** 800b `:1972-1976` / 1280b 同号 | `shield=0/0 carrying=False climbActive=False owningWalk=False falling=False alt 6.4000006→6.4000006 phase=Walking useCol=2 clip=anim_walk cursor=0 blend=0 groups1/0/0/0` | 12 Step 后 `:1974` alt **仍 6.4000006**、climb=False、x `236.29337→234.26749`（普通走路继续），alive=True |
| **buttered** 800b `:2195-2203` / 1280b 同号 | 同上 `climbActive=False owningWalk=False alt 6.4000006→6.4000006 Falling=False`；**R125 clip 消费成立**（`:2197` shown==State.WalkAnimation=`anim_walk` cursor0 auto=false blend0 groups1/0/0/0） | 5 frozen tick 后 `:2198` butter395 alt仍6.4 climb=False；再 400 Step 解冻后 `:2201` alive、imm=False、alt **仍6.4**、climb=False、x `235.28287→234.08234`（悬空走）；未到顶/未 Falling |

截图（800b）：`...\runs\w5r23v_800b\w5r23v_800b_R23ClimbCarryUnfrozen_after_break_climb.png`、`..._R23ClimbCarryButtered_after_break_climb.png`（1280b 同名于其 runs 目录）。肉眼：Z22 停在 WALL_NUT 前的梯子上方、盾闪特效在，之后不再向上移动。

### 2.4 可达性 / 影响 / 为什么是新 FAIL

- **5-3 首通可达，无需磁力/咖啡豆/finished replay**：`5-3` allowedZombies 含 `Z_22`（官方 R105 已 pin）；同排两只 ladder zombie 在 5-3 的多波自然出怪里可出现。第一只把梯放到 WALL_NUT(4000HP) 后自己爬/啃；第二只在其仍活着时走到同格 → 已有梯 → 带盾爬。本席夹具中移走第一只只是隔离；不改变第二只面对的状态（梯+植物都在）。
- **影响不是 1 帧**：hit 后爬梯永久停止，`Altitude` 停在 0<alt<90 任意当前值（本席 6.4），不继续 +0.8、不到 90 不 `Falling`、不上到屋顶；`TryStopForLadder` 的 `Altitude<=0.001` 门槛又阻止再次 BeginClimb → 僵尸一直悬空走（`SetAltitude` 画出 6.4px 升高），不会恢复。源同刻只是 clip 变 anim_walk，爬梯继续（`UpdateClimbingLadder`）直至到顶 Fall。G1 坐标（悬空/不落地）与 G2 动画状态被打断均不符。
- **为什么不属既有 OBS / 旧 FAIL**：R106 的「破盾时搬梯状态复位」验收（REVIEW6 VIS-04 等）只覆盖**地面** carrying（walking）破盾，那里清 `LadderClimbActive` 无害；此前 R105–R125 任何探针都未构造过“carrying Z22 走已有梯 → 爬梯中 → 破盾”。本席 grep 全部 REVIEW1..22 无该入口；与 deferred 磁力×Z22 无关，与 R125 blend 残留也无关（blend 两条走的是不同 state 条件）。

## 3. R125 目标复验（新 seed，双窗同值；真实 `_Process` 自动 Sync，不手调 Sync）

| 入口（800b/1280b 同号同值） | 关键实测 | 判 |
| --- | --- | --- |
| A 黄油行走（seed 2026122721）：pre `anim_ladderwalk` cursor **2.7999074**（`:661`）→ 真桥黄油 → 500 Normal | `:664` `anim_walk` cursor0 auto=false `blend=0 active=False` groups1/0/0/0 `pending=False wfc=0` rngSame=True；`:669` 5 frozen tick 后 butter395 仍 cursor0/auto=false；`:671` 解冻后 cursor=**0.61569345**=WalkFrameCursor、blend0、groups1/0/0/0 | **PASS** |
| B IceTrap400 行走（2026122722）：pre cursor **2.7669635**（`:876`）→ `IceTrapTicks=400` → 500 Normal | `:878` 同上 `anim_walk` cursor0 blend0 groups1/0/0/0；`:883` 5 frozen 后 ice395；`:885` 解冻 cursor **0.75677955**、blend0、groups同 | **PASS** |
| C 黄油 PLACING（2026122723）：placingAt=224、`anim_placeladder`、no ladder（`:1094-1095`）→ 500 Normal | `:1096` `anim_walk` cursor0 auto=false blend0 groups1/0/0/0；no ladder、carrying/placing false；`:1099` 5 frozen 后 butter395 cursor0；`:1101` thawAt=394，解冻首 tick Phase Walking、cursor .13708647、blend0、groups1/0/0/0 | **PASS** |
| D 黄油 pre-beat Attacking（2026122724）：preAt=221、fake `anim_laddereat`（`:1308`）→ 500 Normal | `:1310` clip=`anim_walk` cursor0 auto=false groups1/0/0/0 均成立；**但 `blend=19 active=True clearPending=False`** → §4 | **clip PASS / blend 残留（并行席已报）** |
| 旧 R22 探针（seed 2026122601..604）| `w5r23v_r22reg_800` **96/0**（原 90/6）：四条 oracle + 两条 5-tick 持续性全转 PASS，R22 原有 90 项（R124/R123/R120/R121 等）保持 PASS | **PASS** |

### 3.1 Almanac live Z22（5-3 关内入口，新 seed 2026122710）

| 检查 | 800×600 | 1280×720-Wide |
| --- | --- | --- |
| 开图鉴前 5-3 chooser 预览 Z22 | `IsPreview=true` groups 1/2/2/0（`:366`） | 同 |
| `OpenInLevelAlmanac(...,21)` | open=True selected=21 paused=True clip=anim_idle 全轨 visible；groups `ladder=1 hand=2 lower=2 upper=0 innerHand2=0 innerarm_hand=0`（`:435-436`） | 同 |
| additive 物化序（临时白 additive 后恢复 appearance） | `upper15 < inner16 < ladder17 < hand18 < lower19`（orderCount20，`:437`） | 同 |
| 实际源组 vs 清空两组反事实（同帧 RGBA） | changed **148**，bbox `(572,232)..(630,247)`，alphaChanged=0，restoredDiff=0（`:441-442`） | changed **213**，bbox `(847,278)..(916,297)`，alphaChanged=0，restoredDiff=0（`:441-442`） |
| `ShowZombie(0)` → `ShowZombie(21)` 重建 | selected0 后无 Z22 live；回21 后新 live groups1/2/2/0 且 visible（`:446-448`） | 同 |
| 真 Escape 两次离开 + 等待 | open=False active=False paused=False liveResidue=False；底层预览 previewGroups 1/2/2/0、IsPreview=true（`:454`） | 同 |

截图在 `...\runs\w5r23v_800b\` / `...\w5r23v_1280b\`（命名为 `..._R23AlmanacZ22_almanac_z22_source_groups*.png`、`..._missing_groups_counterfactual.png`、`..._restored.png` 等，各 3 张 + 切后与关闭后截图）。反事实像素数 148/213 与 R125 官方值完全一致（本席同一 idle 相位）。

### 3.2 5-3 选卡 UI（新 seed 2026122700）

- 800 与 1280 都走真实 `EnterChooser → PickSeedUi×6 → HandleChooserPointerDown/Up Start → AdvanceChooser(120) → Battle waves=20`：`pool=35, ui=Interactive, hasKernel=True, hasCoffee=False`；选 `[SUNFLOWER,WALL_NUT,TALL_NUT,PUMPKIN,KERNEL_PULT,FLOWER_POT]` 后 `bank=6 warningKey=""`；Start 后 `phase=Battle waves=20`（800b `:160-223`，1280b `:168,223` 同 PASS）；800 截图 `..._R23ChooserUi_53_chooser6.png`。
- 宽屏下 `WIDESCREEN attach root=LevelScene position=(133,0) size=(800,600) visible=(1066,600) clip=False`；真实点击坐标走的是 LevelScene 本地坐标（`ChooserSlotCenterForTest` 返回），本席另写的 “slot center 是否在 visible rect 内” 断言误拿本地坐标与 1066 宽比较 → 1280b 多 1 条 FAIL；加上 133 offset 后全部与 800 值逐字相同（SUNFLOWER 100,163 … FLOWER_POT 100,455；Start 232,566）。**此条是本席探针错误，不是产品 FAIL**，同 run 的 6 选/Start 指针全 PASS。

## 4. 独立确证并行席位的 pre-beat 假吃 blend 残留（不另计本席新 FAIL）

DATA 席 `W5-M3-R23-DATA-01` 与 MECH 席 `W5-M3-R23-MECH-01` 已报：R125 D 路（黄油 pre-beat → 500 破盾）clip/cursor0 对，但旧 `anim_laddereat` 假吃的 20t blend 没清，立即 `MaxBlendCounter=19/HasActiveBlend=true`。**本席用新 seed 2026122724 / 2741 / 2742 独立复现并扩展**（800b `:1310, :1526, :1744`；1280b 同号）:

- frozen D：`blend=19 active=True clearPending=False`，5 frozen tick 后 clip/cursor 仍保持、但 blend 19→14；解冻首 tick blend0。
- **新发现（本席扩展，强于 DATA 席的冻结核对）**：unfrozen pre-beat 破盾同样 `blend=20 active=True clearPending=False`；黄油版 `blend=19 active=True`；`State.WalkHardCutPending` 已 false 但 `ClearWalkBlendPending` 始终 false（DetachShield 非吃食路径从未置位）。即残留不是“冻结”引入，而是 R125/R112 pre-beat 假吃 pose 中断路径的共性缺口。
- 可见性反事实（`body.ClearBlend()` 前/后同帧 RGBA）：800 unfrozen changed **6774** bbox(258,324)..(342,459)、buttered changed **7638** bbox(253,311)..(342,459)；1280 unfrozen **9780** bbox(469,389)..(570,552)、buttered **11043** bbox(464,373)..(570,552)；全部 alphaChanged=0。故不是纯内部字段。
- 只作独立佐证与 RCA 补充，**不另计新 FAIL**（归并行 DATA/MECH 已立案的同根因）。本席唯一新 FAIL 仍是 `W5-M3-R23-VIS-01`。

## 5. 新方法 / 透明记录 / 未做

- **本轮新方法**：① 新入口“两只 Z22 共用已有梯”：第一只真放梯→移走，第二只带 LADDER 盾 500 在已有梯上真实爬（climbAt=223）→ 中途 500 Normal（unfrozen 与先黄油两法），读 `LadderClimbActive/ComponentOwnsWalk/Altitude/Falling/X/clip`；② 对 R125 四路用**全新 seed** 且只等真实 `_Process` 自动 Sync（不手调），新增断言 blend0 / RNG hash / 解冻后 WalkFrameCursor>0 / 无 spurious blend；③ 旧 R22 探针原样在 HEAD 上回归 96/0；④ 5-3 关内 Almanac 加上 `ShowZombie` 往返重建与真 `HandleEscape` 两次关闭；⑤ 自写 5-3 选卡 6 选/Start 真指针 UI 双窗；⑥ 对 pre-beat 残留做 unfrozen 扩展与 ClearBlend 像素反事实。
- **透明记录（探针自身，不是产品 FAIL）**：首跑 `w5r23v_800a`（73 pass/8 fail）中 `plantAlive=False` 是本席把快照 ActorId 写成 `WALL_NUT`；真值 `P_04`（`actors.json:532`），改对后 800b 该断言 PASS 并得最终 90/8。800a 不含后来加的 unfrozen pre-beat 2 个 case，故以 800b/1280b 为最终证据（均保留）。1280b 的 9 个 fail = 800b 的 8 个 + §3.2 所说本席 wide 本地坐标断言错误 1 个。
- **scratch 干净性**：`work\w5-m3-review23-visual-r141\scratchproj` 从主仓 HEAD 镜像（排除 `.git/.godot/build/shots/release/work`，`.godot` 导入缓存取自 R22 scratch）；source-only 1712 文件与主仓逐文件 SHA 相同；仅仓外加 `W5Review22/23VisualProbe`。主仓 production/test/data 未改（`git status --short` 仅 3 份未跟踪 review23 docs：DATA/MECH/本文件；未 commit）。
- **未做 / 不冒称**：未跑自然 20 波完整通关/奖励/存档；未跑 selftest/save-golden/validate-data/capability（作者旧绿不算本席证据；核心/gates/build/官方六跑/自写探针是本席 fresh）；未跑 HD/全屏/1366 第三窗；所有 Godot `--mute`，无实声听感；未重扫 4-1 之前或 W4 全量；磁力×Z22、finished replay deferred 未计 PASS/FAIL。因 lead 收敛指令，1280-Wide 未再跑旧 R22 探针（1280 新探针已覆盖同一四路与 96 项旧状态的关键值；旧探针完整回归只在 800）。

## 6. 最终判定

**FAIL — W5-M3 第二十三轮 视觉 / 坐标 / 宽屏席（审定 HEAD `87473d2`，首通范围）：本席新 FAIL = 1，`W5-M3-R23-VIS-01`；另独立确证并行 DATA/MECH 的 pre-beat 假吃 blend 残留同根因（不另计）。**

R125 的 A/B/C 三路 frozen clip/cursor0/blend0/groups 复位成立，改后的 R22 四路 oracle 已收口（旧探针 96/0），Almanac live Z22（groups/order/RGBA/关闭无残留/重建）与 5-3 UI 双窗 PASS，官方六跑/Core/gates/build 全绿；但新入口（携梯 Z22 用已有梯爬到中途被破盾）暴露 `ActorInstance.shieldDepleted` 无条件清 `LadderClimbActive/ComponentOwnsWalk`，源 `DetachShield` 从不动 `mZombieHeight`，故源应继续爬完/下落而项目停在 Alt=6.4 悬空走，unfrozen 与 frozen 双窗同值复现；加上并行 pre-beat blend 残留未清。按 FIDELITY_GATES §4，本轮视觉席不能按 PASS 合并，需修复后重走三遍独立验证。
