# W5-M3 第二轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m3-review2-mech`（只读机制 / 音频席；未参与 W5-M3 实现）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review2`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`f2d5bc105caf97876c215f87e1529f5a716328b7`（`f2d5bc1`，R106 修复提交）。开工与落盘前产品工作树 clean；本席未改 production/test、未 commit，仓内只新增本文件。
> 范围：只验 **5-3 / 5-2 / 5-1 / 近期改动**；**首通**范围；W5 finished-adventure replay 按 `WORLD5_SCOPE.md`/R96 明确 **deferred**，不作 PASS/FAIL 依据；不重扫 4-1 之前与第四大关旧全量。
> 证据根：`D:\all\项目\DSH工作区`（下文相对路径默认相对此根）；原版对照根=`work\pvz_research\_src\PvZ-Portable\src`（下称源）。

## 0. 结论（先给 lead）

**FAIL（第二轮机制/音频席，W5-M3 首通范围）— 新发现 7 条产品级 FAIL；R106 声称“首轮三审 FAIL 已全修”不成立，请打回。**

官方 `R105W5M3Probe` 本席 fresh 双窗各 **56 pass / 0 fail**、Core **1960 / 0**，它新增的 R106 断言确实通过；但官方只测到“字段/节点存在/纯 actor 设置计数”，没有测下面任何一条。其中 MECH-R2-01 直接被**本席 fresh 官方日志**的四只真实 Z_22 出生速度证明，其余为当前 HEAD 源码/数据逐行对原版的可复算差异（不冒称各自都跑过临时探针）。

| 新 FAIL | 严重度 | 一句话 |
| --- | --- | --- |
| **M3-R2-MECH-01** | 高 (玩法/RNG) | Z_22 在场搬运梯子出生速度用了普通 `.23..37`；原版 `PHASE_LADDER_CARRYING` 是 `.79..81`。fresh 官方日志四只真实在场 Z_22=`0.2504/0.3116/0.3632/0.3069`。 |
| **M3-R2-MECH-02** | 高 (G5 机制+音频) | R106 把 `ApplyButter` 放开到 Jack/Digger/Pogo/Newspaper/Dancer 等，但这些相位组件仍只认 `IceTrapTicks`；黄油期间 fuse/timer 照走，Jack(运行态) 还会带黄油爆/歌继续。源 `UpdateActions` 对整个 `IsImmobilizied()` 跳过，`ApplyButter` 还会 `StopZombieSound`。 |
| **M3-R2-MECH-03** | 中 (状态/RNG) | Z_22 放梯中途目标消失的回退分支没有 `StartWalkAnim(0)`→`PickRandomSpeed()`：原版先回 CARRYING、再掷 `.79..81` 速度并重播 ladderwalk；项目只换 `WalkOverride`，少一次共享 RNG 且速度不重掷。 |
| **M3-R2-MECH-04** | 中 (状态/可见) | R106 只在阈值 `DropHead` 清黄油；`MowDown`(8623)/`ApplyBurn`(8689)/`PlayDeathAnim`(8934) 的清零全缺。割草机 `mowerKill` 跳过阈值并令 actor Dying，Step 不再减 `ButteredCounter`，`DrawButter` 仍绘制；烤死同理。 |
| **M3-R2-DATA-01** | 高 (Z_22 新 data 错) | R106 新增的 Z_22 `damageStates` 四处接错：`armUpperImage` 用普通 `...OUTERARM_UPPER2`（Ladder 符号不在 `Zombie_ladder` reanim，`SetTrackImageOverride` 返回 false）、`headParticle` 用 `ZombieHead.png`（应 `ZombieLadderHead.png`）、`armParticle` 用 `ZombieArm.png`（应 `Zombie_outerarm_hand.png`）、`armTrack` 用 lower（Ladder 源取 `Zombie_outerarm_hand`）。 |
| **M3-R2-VIS-01** | 中 (粒子位置) | 新 LADDER 破盾粒子走 generic `Zombie_ladder_1` 轨道中心；源 `DropShield` LADDER 是固定 `mPosX+31, mPosY+80`（Zombie.cpp:7597-7599），不是轨道中心。 |
| **M3-R2-VIS-02** | 中 (Butter 位置/层) | 新 `DrawButter` 用 `GetTrackCenterLocal("anim_head1")+(0,-7)` 且 `Centered=true`；源是左上坐标 `trackPos-(mPosX+29,mPosY+36)`。按 Z22 Sprite root `(15,-8)`+52×49 图换算，项目中心应为 local+(0,-7)，源中心=local+(12,-19.5)，即**偏左 12 / 偏下 12.5 px**；且子节点 `ZIndex=1` 使黄油恒在同行其他 z=10 僵尸之上，源与本体同 renderOrder。 |

## 1. 本席 fresh 实跑（HEAD f2d5bc1）

官方 runner：`work\r142-chooser-rerun.ps1`（800 首跑触发 fresh `dotnet build PVZGodotZP.sln -c Debug`，0 errors/254 warnings；日志 86 B）；R93 用 R2–R17 同口径 locale-neutral 副本 `work\r142-chooser-rerun-r8mech.ps1`（只删 `--locale/--lang` CLI 覆盖，不改断言）；所有 Godot runner 均 `--mute`。

| 检查（本席实跑） | 结果 | 证据 |
| --- | --- | --- |
| `R105W5M3Probe` 800×600 | exit0；**56 pass / 0 fail**；542 行；SHA256 `446486360E202DE22E78E491FE332AAC9CAB9BC73AFDE67D21F7B4382122552C` | `runs\w5m3r2mech_800\run.log:542` SUMMARY；`:470,509,523,536` 真实 Z_22 speed；`:474` ladder_zombie；`:528` shield stages；`:26` DropHead 清黄油 |
| `R105W5M3Probe` 1280×720-Wide（同 fresh DLL，`-NoBuild`） | exit0；**56 pass / 0 fail**；702 行；SHA256 `2D00FDC3D907CE838486B69DC594DD3B035AF11DC906FB2A5AD13BD0408E81BC` | `runs\w5m3r2mech_1280\run.log:542` SUMMARY；`:30` `WIDESCREEN attach ... position=(133,0) size=(800,600) visible=(1066,600)`；`:470,509,523,536` 与800同 speed |
| `R93W5M2Probe` 800（5-2/5-1 边界，`-NoBuild`） | exit0；**136 pass / 0 fail**；3945 行；SHA256 `DAF94671AD06B7FB9BF0530C1E1806AB80D39E46C3264B97E777115E312EF419` | `runs\w5m3r2mech_m2_800\run.log:3160` SUMMARY；`R93M2 FAIL` 0 行 |
| `R49W5M1Probe` 800（5-1 边界，`-NoBuild`） | exit0；**144 pass / 0 fail**；VALUES **91 / 0**；3095 行；SHA256 `4164DB72D76FC0820F98E4B684509BF4A4E84804ED4218EB4FE10C2FBC0E7771` | `runs\w5m3r2mech_m1_800\run.log:537` VALUES（25盆/FLOWER_POT/savedLevel42），`:2426` SUMMARY |
| Core 全量 `dotnet test ... -c Debug --no-build --nologo` | exit0；**1960 passed / 0 failed / 0 skipped**；15 s；SHA256 `D72FE799970AED2E755428B2D3BC16DAD3E06A9804D1F015A754E21D0EC2D8B2` | `work\w5m3r2mech_core.out`（末4行） |
| 资产 | `ladder_zombie.ogg` 9636 B 与 asset-pipeline EN byte-identical，SHA256 `F76F1091...F737991`；`Cornpult_butter_splat.png` SHA256 `1BF306BA...7F3B` 与 pipeline 同 | 本席 Get-FileHash |

- 本席只 fresh 跑了 800×600 的 R93/R49（未冒称 1280 R93/R49）；M3 专项双窗均 fresh。未做听感/录波（全部 `--mute`，仅 CueLog/资产链）；未自然打完整 20 波、未跑 golden/selftest/validate/capability/gates（本轮机制席只取官方探针+Core）；未重扫旧全量。

## 2. 首轮修复中实锤通过的部分（官方 fresh + 本席静态复核）

- **DATA-01 街景**：`5-3.json` types 改 `[Z_01,Z_02,Z_22]`；800/1280 `:76-77` preview 9=`Z_01x6,Z_02x2,Z_22x1`，无 Z05/Z03/Z21；R105 断言不再把旧错 types 写为期望。
- **DATA-02/03 + VIS-03**：官方 `:247` KERNEL start0/speed-.105579846/scale.95，BUTTER start-.87964594/speed-.051554598/scale.8；数据 minZ KERNEL-30/BUTTER-32。原始 `Projectile.cpp:114-117,546-561,1019-1023` 对得上。
- **MECH-04/05/06/07/08/09 + VIS-01/04**：`ladder_zombie` 直接 sample cue 在 AddALadder tick 恰一条（`:474`，runtime `AudioDirector.Cues` 已有行、资源哈希相同）；anim_laddereat 实 clip 已在官方 `:516` 通过；shield 500→300 DAMAGE1→100 DAMAGE2→0 drop node（`:528`）、carrying 取消且 120t 不再造空气梯；多植物同格杀内层 WALL_NUT 而 PUMPKIN 仍活 → ladder 即时消失；`anim_laddereat`；Butter bits spin -200..200；`ZombieAttachedPosition` 的 -60 只非 lobbed；梯子层 Z=9<zombie body10。
- Butter 可见贴图节点 `Sprite/DrawButter` 52×49 已建立（官方 `:252` visible/原图52×49、`:255` 400t后隐藏），Butter 命中400、DropHead 阈值清黄油（Z_01 200 伤，`:26`）均实测过；但见下面 MECH-04/VIS-02 的新偏差。

## 3. 新 FAIL 详证（每条：原版证据 / 项目位置 / 复现 / 影响）

### 3.1 M3-R2-MECH-01（高，玩法/RNG）— Z_22 搬运梯子速度错用普通 `.23..37`，原版 `.79..81`

- **原版**：`Zombie.cpp:291-302`（ZOMBIE_LADDER Initialize）在 `IsOnBoard()` 时设 `mZombiePhase=PHASE_LADDER_CARRYING; StartWalkAnim(0);`。`StartWalkAnim(0)`（`:6754-6764`）先 `PickRandomSpeed()` 再因 CARRYING 播 `anim_ladderwalk`（**不烧 Rand(2)**）。`PickRandomSpeed` 的专用分支 `:1209-1211`：`else if (mZombiePhase == PHASE_LADDER_CARRYING || mZombieType == ZOMBIE_SQUASH_HEAD) mVelX = RandRangeFloat(0.79f, 0.81f);`。即在场出生第一次 generic 抽 `.23..37` 被覆盖，**最终速度必须在 .79..81**。
- **项目**：`src/Actors/WalkerComponent.cs:70-72` 在场出生调用 `PickRandomSpeed` 两次（同 `.23..37`，`_speedMin/_speedMax` 来自 Z22 walker data），已正确在 `:80-89` 识别 `ladderCarryWalk` 跳过 `Rand(2)`，但 `PickRandomSpeed` 实现 `:851-884` **完全没有 LADDER_CARRYING 分支**，只处理 Yeti/Vault/普通范围；全 src 无 `WalkSpeedMinOverride` 为 Z22 设 `.79..81`。`LadderComponent.OnSpawn` `:98-107` 只设 `LadderCarrying=true/WalkOverride=_carryWalk`，不设速度。
- **fresh 真窗动态证据（本席新读，不是旧报告）**：`runs\w5m3r2mech_800\run.log`
  - `:470` handle55 row0 `ai=True preview=False speed=0.2504 anim=anim_ladderwalk`
  - `:509` handle59 row3 `... speed=0.3116`；`:523` handle60 row4 `0.3632`；`:536` handle62 row2 `0.3069`。
  - 同批预览 `:76,310`（IsOnBoard=false，只一次 generic 抽）`0.3650` 属 `.23..37`，是对的；**在场四只全落在 .23..37，无一可能落入 .79..81**。1280 同四行同值（`w5m3r2mech_1280\run.log:470,509,523,536`）。
- **复现**：5-3 任选 `SpawnZombieAtForTest("Z_22",330f,row)` 或自然波，打印刚出生 `ActorInstance.Speed`，必在 `.23..37`；官方 R105 的“walk 540t 才到 PLACING”正是该错速的产物（正确 .8 速度约 2.6× 快）。
- **影响**：时长/到达节奏完全错（R105 的 540t 不是原版），共享 RNG 区间被用了错误范围（虽抽数同）；靠速度阈值的移动、后续出怪/费用时序都会移。属 G2/G7 数值与 RNG FAIL。修复：`PickRandomSpeed` 在 `actor.IsZombie && actor.LadderCarrying` 时直接用 `RandRangeFloat(.79,.81)`；注意 DetachShield 后 `LadderCarrying=false` 再 `StartWalkAnim` 才回普通 `.23..37`。

### 3.2 M3-R2-MECH-02（高，G5：新植物 P35 × 全部已实现僵尸；含音频）— Butter 只冷冻 Walker/Bungee/Ladder，其它相位组件不认 `ButteredCounter`

- **原版**：`Zombie::IsImmobilizied()` 定义 `mIceTrapCounter > 0 || mButteredCounter > 0`（`Zombie.cpp:6591-6594`）。`UpdatePlaying` 在 `:4649-4657` 仅在 `!IsImmobilizied()` 时 `UpdateActions(); UpdateZombiePosition(); CheckIfPreyCaught();...`——所以 Jack 的 `mPhaseCounter`/爆炸、Digger 隧道/起身、Newspaper gasp、Dancer 舞步/召唤、Pogo 跳、Balloon 走路态等**全部冻结**。`ApplyButter` 末尾明确 `UpdateAnimSpeed(); StopZombieSound();`（`:8561-8562`；对运行中 Jack 的 `mPlayingSong`，`StopZombieSound` `:7511-7522` 会 `StopFoley(FOLEY_JACKINTHEBOX)`）。
- **项目**：R106 `ActorSimulation.ApplyButter` `:1141-1164` 已正确用 `CanBeFrozen` 放开 Jack 运行态、Digger normal、Pogo normal、Catapult、Walking Vault 等（官方 `run.log:25` `jackNormal=True` 等），并设 `ButteredCounter=400`；但 `ActorSimulation.Step` `:360-362` 对全部组件照常 `Tick`，未按 `actor.Immobilized` 全局跳过 `UpdateActions` 等价物。全 src 的 `Immobilized` 检查仅 `Walker/Bungee/Ladder`（及共享 row position/Falling gate）。代表点：
  - `src\Actors\World4Actors.cs:119-126` JackComponent.PreTick **只判 `actor.IceTrapTicks > 0`**，注释还写“Butter is not implemented by this port”；因此黄油后 `StateTimer--`/`EnterPopping`/爆炸照走、`StartSong` 照播。
  - `src\Actors\NightZombieComponents.cs:39` `NightZombieRules.IsImmobilized(actor) => actor.IceTrapTicks > 0`（Newspaper `:108`、Dancer/Backup 等用它）→ 黄油 Newspaper 仍会把 gasp timer 走成 MAD；Dancer 仍走相位。
  - `World4Digger.cs:200`、`World4Pogo.cs:154`、`World4BloverBalloon.cs:212,218`、`World4Yeti.cs:99`、`BobsledComponent.cs:95`、`DolphinRiderComponent.cs:92`、`SnorkelComponent.cs:145`、`ZamboniComponent.cs:68`、`World4Actors.cs:122` 全部只判 `IceTrapTicks>0`。
  - `ApplyButter` `:1163` 自认 `UpdateAnimSpeed/StopZombieSound` 未接；`World4Actors.cs:120` 自认 Butter 未实现。源 `ApplyButter` 的 `StopZombieSound`、Pogo 的 high-ground、Balloon 螺旋桨停、Zombotany head rate=0 均无对应。
- **复现（静态可执行路径）**：纯 actor 先 `Spawn(catalog.Get("Z_16"), onBoard true)` 再 `ApplyButter`（R106 gate 明确允许 normal Jack，官方 `run.log:25 gateJackNormalApplied=True`）；把 `StateTimer` 置 50 后 `Step` 60：项目 `JackComponent.PreTick` 会从50减到0并进入 Popping/爆炸，期间 `ButteredCounter` 仍>0；原版应 freeze 50 直到黄油结束。运行态 Jack 的 `SFX` 也会在黄油400t内继续，源在 ApplyButter 即停止。Newspaper/Digger/Pogo 同理。
- **影响**：R106 只修“门”不修“门后每人是否承认黄油”，新植物 P35 对已实现僵尸的 G5 矩阵大面积不成立；5-3 内仅 Normal/Cone/Ladder/Bungee(AT_BOTTOM) 已接（这几类过），但门已明确放开的非5-3类型全部带病。必须让所有相位组件用 `actor.Immobilized`（含 butter）语义，并补 Jack/Digger 的 StopZombieSound（但 source StopZombieSound 仅 Jack/Digger 等 looping sound 实际受影响）。

### 3.3 M3-R2-MECH-03（中，状态/RNG）— 放梯中途目标消失回退缺 `StartWalkAnim(0)` 的 `PickRandomSpeed`

- **原版**：`Zombie::UpdateLadder` `:4088-4106`：PLACING 且 body reanim loopCount>0 时重找 `ATTACKTYPE_LADDER` 目标；无目标 → `mZombiePhase=PHASE_LADDER_CARRYING; StartWalkAnim(0);`。`StartWalkAnim` `:6754-6764` 无条件 `PickRandomSpeed()` → CARRYING 分支 `:1209-1211` 掷 `.79..81`，再播 `anim_ladderwalk`。**每次目标中途消失都消耗一次共享 RNG 并重掷速度**。
- **项目**：`LadderComponent.cs:141-147` 的 fallback 只 `LadderPlacing=false; ComponentOwnsWalk=false; WalkOverride=_carryWalk; WalkHardCutPending=true; Phase=Walking;`；无 `WalkerComponent.StartWalkAnim(actor,host)`、无 `PickRandomSpeed`。对照正常完成分支 `:136` 有 `StartWalkAnim`。
- **复现**：5-3 先种 WALL_NUT(2,0)，Z_22 进入 PLACING（50t 中）后第10t把 WALL_NUT 铲掉/打死；放梯完成tick走 fallback 分支。项目：无 `RandRangeFloat(.79,.81)` 消耗、`Speed` 保持进入前值；原版：消耗该 RNG、重掷速度、`anim_ladderwalk` 从头开始。之后共享 RNG 的波次/其他行为全错位。
- **影响**：G2 状态转换缺 StartWalkAnim 语义 + G7 RNG 流不等价。修复：fallback 先置回 CARRYING（`LadderCarrying` 已 true）并调用 `Walker.StartWalkAnim` 但需保留 `anim_ladderwalk` 不被通用 `RollWalkAnimation` 烧 Rand(2)（源 CARRYING 分支不抽 Rand2）；不能仅换 WalkOverride。

### 3.4 M3-R2-MECH-04（中，状态/可见）— R106 掉头清黄油只补了阈值 DropHead；MowDown/ApplyBurn/PlayDeathAnim 的清零未补，死亡后 Butter 贴图仍在

- **原版**：`mButteredCounter` 全部清零点：初始化 `:180`；`DropHead` `:3521-3523`（R106 已对）；`MowDown` `:8623` `std::min(mButteredCounter,0)`；`ApplyBurn` `:8689`；`PlayDeathAnim` `:8934`。`MowDown` 在设 `mButteredCounter=0` 后才 `DropShield/DropHelm/...`；被割的黄油僵尸不会再画 Butter。
- **项目**：非 Dev 的 `ButteredCounter =` 只有 `ActorInstance.cs:692` 的 Initialize 清零、`:1098` 的 `ApplyDamage` 阈值 DropHead 清零、`ActorSimulation.cs:1151` 的置400，以及 countdown 的 `ActorSimulation.cs:317-318`。`ActorInstance.ApplyDamage:1065-1069` 在 `kind=Mower && MowerSquash` 时设 `mowerKill` 并**跳过整个 damageStates 阈值块** → 不会走 `:1098` 清黄油；随后 `Health<=0` 走 `BeginMowerSquash`（`:1582-1613`，也不清）。`ActorSimulation.Step:261-264` `!IsAlive → StepDeath; return` 在黄油递减之前，故 Dying/Dead 阶段 counter 永远停在400；`Actor.SyncVisualFrame:275` 无条件 `SyncButterOverlay`，`:516-537` 只看 `State.ButteredCounter>0`，所以 `DrawButter` 在割草机、碳化、无头尸/死亡动画上仍可见。
- **复现**：5-3 真窗让黄油命中 Z_01（`ButteredCounter>0`）后在同窗用小推车 `ApplyDamage(kind=Mower)` 或 `ApplyBurn` 碳化分支弄死：`ButteredCounter` 仍非0；`Sprite/DrawButter.Visible` 仍 true，直到尸体移除。原版 MowDown/PlayDeathAnim 即时清0（无 Butter 贴图）。`ApplyBurn` 分支 `ActorInstance.cs:1204-1215` 走 AshDeathStarted/DieWithLoot 完全绕过阈值。
- **影响**：首轮 MECH-02 仅封闭“阈值掉头”子路径，G5 的 小推车/火焰交互不成立且玩家可见黄油贴在死尸/灰化上；属产品 FAIL。修复：在 MowDown/ApplyBurn/Death 等所有源清零路径同时清 `ButteredCounter`（并停止/恢复相关 looping sound，如 Jack）。

### 3.5 M3-R2-DATA-01（高，首轮 MECH-06 新 data 接错）— Z_22 `damageStates` 四个“按类型 override”被普通 Z_01 值抄来

- **原版 SetupReanimForLostArm `Zombie.cpp:3813-3816`**：`case ZOMBIE_LADDER: GetTrackPosition("Zombie_outerarm_hand",aPosX,aPosY); aBodyReanim->SetImageOverride("Zombie_ladder_outerarm_upper", IMAGE_REANIM_ZOMBIE_LADDER_OUTERARM_UPPER2); break;`；arm 粒子覆盖 `:3875-3876` `case ... ZOMBIE_LADDER: aParticle->OverrideImage(nullptr, IMAGE_REANIM_ZOMBIE_OUTERARM_HAND);`。**DropHead `:3608-3611`** `else if (mZombieType == ZOMBIE_LADDER) aParticle->OverrideImage(nullptr, IMAGE_ZOMBIELADDERHEAD);`。
- **项目 `src\Data\GameData\actors.json`**：`:13931-13932` `armUpperTrack: Zombie_ladder_outerarm_upper` + **`armUpperImage: IMAGE_REANIM_ZOMBIE_OUTERARM_UPPER2`**（普通，错）；`:13941` `armParticle.image: particles/ZombieArm.png`（普通，错）；`:13962` `headParticle.image: particles/ZombieHead.png`（普通，错）；`:13926` `armTrack: Zombie_outerarm_lower`（普通，Ladder 源取 hand，错）；缺 `armUpperImageFile`。
- **原版符号/资源存在**：`assets_local\generated\startup_slice\reanim\json\Zombie_ladder.json:110` 有 `"IMAGE_REANIM_ZOMBIE_LADDER_OUTERARM_UPPER2": "reanim/Zombie_ladder_outerarm_upper2.png"`，PNG 在本机 slice；`images\particles\ZombieLadderHead.png`（6705 B）与 `reanim\Zombie_outerarm_hand.png` 亦存在。
- **为何会真的坏**：`ReanimPlayer.SetTrackImageOverride` `:611-619` 在 `_definition.GetTexture(imageSymbol) is null` 时返回 false；`Zombie_ladder` 的 images 里没有普通 `IMAGE_REANIM_ZOMBIE_OUTERARM_UPPER2`（本席 grep 0 命中），所以 `ApplyArmDrop` 隐藏 lower/hand 后，upper 仍原样（没有 torn `Zombie_ladder_outerarm_upper2` 图；不是“换对图”）；head/arm 粒子则画成普通僵尸的头/手臂。R106 探针只断言 `DamageStates is not null`/字段存在，不检查这 4 个值，因此 56/0 抓不到。
- **复现**：5-3 Z_22 身体打到 <2/3（如 500→300）观察 `Sprite.Body.TrackImageOverrides`：`Zombie_ladder_outerarm_upper` 无 override（`:613` false）；打到 <1/3 观察 HeadDropped 粒子贴图为 `ZombieHead.png` 不是 `ZombieLadderHead.png`，手臂粒子是 `ZombieArm.png` 不是 `Zombie_outerarm_hand.png`，arm spawn track 用的是 lower。属 G2/G6 产品 FAIL。

### 3.6 M3-R2-VIS-01（中，粒子位置）— LADDER 破盾粒子生成点不是源的固定 `mPos+(31,80)`

- **原版** `DropShield` LADDER `Zombie.cpp:7592-7601`：`DetachShield(); ... float aPosX=mPosX+31.0f; float aPosY=mPosY+80.0f; AddPvzpParticle(..., PARTICLE_ZOMBIE_LADDER);`（固定在 actor mPos 偏移，不随动画/轨道）。
- **项目** R106 `actors.json:14006-14013` 只填 `depleted.particleTrack:"Zombie_ladder_1"`、`emitterOffsetX/Y:0`；generic `Actor.ApplyArmorDepleted` `:599-600` → `SpawnArmorDropParticle` `:650-664` 取 `body.GetTrackCenterLocal("Zombie_ladder_1")` 为世界起点。`Zombie_ladder_1` 是手持梯子轨道，随 `anim_walk/placeladder` 动；r105 自带证据文本也写源 `(mPosX+31,mPosY+80)`，实现却没按固定偏移。
- **复现**：5-3 Z_22 盾 100→0 破盾时读 `ArmorDropParticle_shield_Zombie_ladder_1.Position` 与 `(z.X+31,z.Y+80)` 不等（官方 `run.log:528` 只证明节点存在）；同帧不同动画姿势位置还变。属 G3/G6 位置 FAIL（generic OffX/Y 无法表达 actor-root 固定偏移）。

### 3.7 M3-R2-VIS-02（中，Butter 贴图位置/层）— 新 DrawButter 用未换算的 track center + (0,-7) 且相对 Z+1

- **原版** `Zombie::DrawButter` `Zombie.cpp:6247-6295`：`GetTrackPosition("anim_head1",aOffsetX,aOffsetY)` → 减 `(mPosX+29,mPosY+36)`；随后 `PvzpDrawImageScaledF(g, CORNPULT_BUTTER_SPLAT, aOffsetX,aOffsetY,1,1)`。`PvzpDrawImageScaledF` 在 `PvzpCommon.cpp:772-777` 的 scale1 路径是 `DrawImageF(image,thePosX,thePosY)` → **pos 是左上角**，不是中心。
- **项目** `Actor.cs:516-542`：新子 `Sprite2D` `Centered=true`，`Position=body.GetTrackCenterLocal("anim_head1") + (0,-7)`。`GetTrackCenterLocal` 已是 cel 中心（其自身注释/实现在 `ReanimPlayer.cs:797-807`）；没有减去源的29/36。以 Z22 的 `VisualRootOffset=(15,-8)`、贴图52×49、scale1 换算：正确中心 = local+(15,-8)−(29,36)+(26,24.5) = **local+(12,-19.5)**；项目中心=local+(0,-7) → 相对源**左偏12 / 下偏12.5 px**（换算基于源码常量，不是像素体感）。
- **层**：`Actor.cs:531` `ZIndex=1` 且为 `Sprite` 子节点（Godot 默认相对）= 生效 `ZombieBodySlot(10)+1=11`；同排普通僵尸 z=10，原版 butter 是在该僵尸自己的 renderOrder 内、body 之后立即画（`Zombie.cpp:6327-6330`），不是在同行所有僵尸之上。重叠时后面的同行僵尸原版可盖住先画者的黄油，项目不会。
- **影响**：新 R106 实现视觉可见但仍不是原版位置/层；G6 位置+层 FAIL。修复：按源把左上换算成 `Sprite` 本地坐标 `trackCenterLocal + (VisualRootOffsetX-29, VisualRootOffsetY-36)`，用 `Centered=false` 并把相对 Z 放 0（保持自身 body 之后树序）。

## 4. OBS / 不计入新 FAIL 的旁证

1. **OBS-01 `DrawScale` 旋转=0 分支**：`LevelProjectileLayer.cs:164-173` 只在 `abs(rotation)>1e-6` 用中心缩放；源 `Projectile.cpp:1052-1063` 的条件是 `rotation≈0 && aScale≈1` 才 plain，KERNEL 初始 rotation0、scale.95 应走中心变换。现非转分支按 `frame.X/Y` 左上缩放，首帧比源偏约(0.5,0.55)px。幅度小且只在首帧/恰0旋转，记 OBS 不单独计 FAIL。
2. **OBS-02 R106 显式未接的副作用**：`ActorSimulation.cs:1162-1164` 自述 `UpdateAnimSpeed/StopZombieSound` 是“presentation/runtime side effects”；`BalloonPropellerHatSpin(false)`/Zombotany head rate=0/高地基线 亦无。5-3 可達 normal/cone/ladder/Bungee 不受这部分影响，但 G5 的 P35×全已实现僵尸未闭（合并到 MECH-02）。
3. **OBS-03 官方探针盲区**：R106 新增 ApplyButter gate 只做 `ApplyButter` 后读 counter（`R105W5M3Probe.cs:143-174`），不 `Step` 任何被放开的非 Walker 类型；Z22 damageStates 只断言非 null/部分 shield 字段（`:138+`），没断言 head/arm 图/源 track；shield drop 只断言节点存在；DrawButter 只断言 visible/52×49，不验位置/Z；Z_22 speed 无任何断言（R105 历史把540t当成功）。官方 fresh 56/0 是真实的，但**不能反证本报告**。
4. **OBS-04 清梯 tracker 边界**：`LevelRuntime.Ladders.cs:81-113` 以“上一 tick 存活集合消失”近似 `Plant::Die`；新种下当tick死亡（上一 tick 无 handle）不触发，且同一 Bridge.Tick 中另一植物死与本 tick 新放梯会把它误删（源 `Plant::Die` 时梯子尚未存在不应删）。常規同格死（官方已测）通过，这不是本轮主 FAIL，列 OBS 供后续收敛。
5. **未做范围**：未另写 scratch 探针跑 MECH-02/03/04/DATA-01/VIS-01/VIS-02 的临时动态复现（本席按 lead 新范围收敛，仅 fresh 官方双窗/Core + 源码数据直读，所有静态条已给执行路径/精确常量）；未听感/录波；未跑 1280 R93/R49；未重扫 pre-4-1/W4；未重开 W5 finished replay（deferred，不据此判）。

## 5. 最终判定

**FAIL（W5-M3 第二轮机制/音频席，HEAD f2d5bc1，首通范围）— 新 FAIL = 7（M3-R2-MECH-01..04 / DATA-01 / VIS-01..02）。** R105 首轮大部分修复在官方 56/0 与资产/源码复核下成立，但“全修”不成立：最严重的是 Z_22 搬运梯子速度仍用错区间（本席 fresh 官方日志直接实测）、黄油只接进 Walker 而放开的其它相位僵尸不认黄油、Z_22 新增 limb damageStates 用错普通僵尸素材/轨道，及首轮改 Butters 后新出现的贴图位置/清黄油遗漏。需按 FIDELITY_GATES §4 打回修复后重跑全部三遍独立验证；本席未改 production/test、未 commit，仓内仅新增本文件。
