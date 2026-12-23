# W4 独立验证 #5 — 原版等价 / 机制 / 音频派（R141）

> Timeline：tree=tree-cfd2d76d909797a1；task=independent-review（本席 = 原版等价/机制/音频派，成员 w4-review5-mechanism）
> 项目：D:/all/项目/PVZGodotZP。审计快照 HEAD=80c5956fbce083a5b5cd97b50ee2b230ff153ab4（round-4 修复提交，2026-12-24 02:37:17 +08:00）。
> 日期：2026-12-24（+08:00）。只读审计：未改 production/test、未 commit；只新增本报告。审计开始与结束时“git status --porcelain”均为空。
> 口径：[S] = work/pvz_research/_src/PvZ-Portable/src（GOTY 口径）；[O] = EN 1.0.0.1051 直接证据（沿用项目已有，本席未反编译）；[P] = 本席实跑（真窗日志或仓外 Core harness）。未标 [O] 的结论为 [S]-only。

## 0. 结论（先给 lead）

**FAIL（第五轮）**。第四轮点名的六项均用**新 tag 复跑或源码复核通过**：R4-01（300-tick !mHasHead/Yeti 主线）、R4-02（DieNoLoot 停声 / BobsledDie）、R4-03（bobsled MC 方向）、R4-D1（RAKE 排除雪橇）、R4-P1（R162 截图等待）、R4-D2（1-10/3-10 preview capacity 18）。但本席换“**把原版 PHASE_ZOMBIE_BURNED 的 14 处用法与 IsDeadOrDying 的消费方全部枚举，再对新分支做反向调用**”的角度，仍找到 3 组不等价；F-08 与 N-02 仍未修。前轮“mKilledYeti 不进 midlevel snapshot”的推断经读恢复架构后**不成立/证据不足**（§4.3）。

| 项 | 本轮判定 | 核心证据 |
|---|---|---|
| R4-01 主线段 | **PASS** | harness A/B；300 tick、RNG 不变、无 AshDeath；runs/r5mech_harness.log |
| R4-02 | **PASS** | harness D/F；R163 前后 Core 全绿；runs/r5mech_harness.log |
| R4-03 | **PASS** | harness E：MC sliding dx=+0.170，crashing +0.245（4 只全部向右） |
| R4-D1 | **PASS**（代码/反射；非自然对局） | R163 9/0 × 两窗（新 tag r5mech_r163_43 / _169） |
| R4-P1 | **PASS** | runs/r5mech_r162_43/r5mech_r162_43_ordinary_rake_wave_attract.png = Battle HUD + 种子槽 + Z_01 + 耙 |
| R4-D2 | **PASS**（数据/Core） | JSON 1-10:437 / 3-10:569；1846 全绿含 StreetPreviewCapacityR141Tests |
| **R5-01** IsFlying BURNED 仍 IsAlive=true | **FAIL（新，正常可达）** | §3.1；harness G/H |
| **R5-02** DYING 对灰烬/爆炸（及 mower）被 IsAlive 过滤 | **FAIL（新，正常可达但窗口短）** | §3.2；harness C |
| **R5-03** BURNED 期呈示（黑体/冻结/age/shield-arm）未做全 | **FAIL（新，可视化）** | §3.3；[S]+端口源码 |
| **F-08** transition tick 仍晚 1 tick | **FAIL（仍未修）** | §4.1；新 R159 日志 wcd=200/200 belt=200 cards=0 |
| **N-02** Intro ESC 暂停仍停 RAIN/digger 与音乐 | **FAIL（仍未修，[S]-only）** | §4.2 |
| 前轮 mKilledYeti 残项 | **前轮推断不成立 / UNVERIFIED** | §4.3；replay 架构自行重算 |
| F-07 Zombologist | 按 K01「不做成就系统」不是阻断项 | §4.4；仅内存 flag/log |

## 1. 本轮实际跑了什么（全新 tag，runner 隔离 APPDATA）

| 项 | 实测结果 | 日志 |
|---|---|---|
| 基线 | HEAD=80c5956fbce083a5b5cd97b50ee2b230ff153ab4；git status --porcelain 0 行 | 本会话 |
| Build | dotnet build PVZGodotZP.csproj --nologo -v q → 0 warning / 0 error | 本会话 exit0 |
| Core 全量 | dotnet test tests/PVZGodotZP.Core.Tests/... --nologo -v q → **1846 passed / 0 failed / 0 skipped**，12s | 本会话 exit0 |
| R163 4:3 / 16:9 | R163RakeBobsledProbe.tscn，r5mech_r163_43 / _169 → **9/0 × 两窗** | runs/r5mech_r163_{43,169}/run.log |
| R162 4:3 / 16:9 | R162OrdinaryRakeProbe.tscn → **14/0 × 两窗**（旧轮 13 项 + 新 1 项走近检查） | runs/r5mech_r162_{43,169}/run.log |
| R159 4:3 / 16:9 | R159World4Level410Probe.tscn → **57/0 × 两窗** | runs/r5mech_r159_{43,169}/run.log |
| R160 4:3 / 16:9 | R160World4YetiReplayProbe.tscn → **47/0 × 两窗** | runs/r5mech_r160_{43,169}/run.log |
| 仓外 Core harness | tmp/mech5-harness（引用 src/Core bin 的 PVZGodotZP.Core.dll，NullActorHost + Host5）A–H | runs/r5mech_harness.log |

- 8 次 runner 全部 -Locale en -TimeoutSec 300 -NoBuild，自带 --mute（所以音频结论是 Cue/源码，不是“听到”）；新 tag 均不与旧轮重叠。runner 自建独立 APPDATA/LOCALAPPDATA/TMP。
- 本轮**没有**重跑 --validate-data、capability、CoordinateGate/LevelIdGate、1-1 selftest、save golden、R122/R127/R132/R137 等旧 probe，也不代表它们通过；R4-D2 的“全 40 关窗口 sweep”留给数据席，我仅做 JSON 差分 + Core 测试（§2.6）。
- 没有对 [O] 原版 1.0.0.1051 做新反编译；所有原版行为均为项目既有 [S] 口径。

### 1.1 本轮的“新方法”（相对制作自审与前三轮）

1. **PHASE_ZOMBIE_BURNED 全引用枚举**：grep PHASE_ZOMBIE_BURNED 得 14 处（Zombie.cpp:1418,4332,5100,5164,5314,5438,5506,5684,5757,8591,8670,8721,8909,9629），逐个问“端口的新 IsBurnedPhase 有没有对应语义”；由此得到 R5-03 的黑体/冻结/age 与 R5-01 的 IsFlying 分支 IsAlive。
2. **对 R4-01 新状态做“反向调用”harness**：第二次 ApplyBurn、对烧着气球 ApplyDamage、对 DYING 的 Z_01 ApplyBurn（旧测试与作者 6 个新测试只覆盖第一次 burn 主路径）。
3. **IsDeadOrDying 消费方枚举**：IsAlive 过滤的调用点（ApplyAreaDamage、RowBurnRequest、MowerOverlapsZombie 等）对照源码 EffectedByDamage(127)（含 DAMAGES_DYING 位）→ R5-02。
4. **可达性反查**：读 levels 的 seedBank/allowed：4-3 有 Z_17 + CHERRY_BOMB + JALAPENO；2-8/2-9 有 Z_09 + CHERRY_BOMB → R5-01/03 不是纯理论。
5. **重读 midlevel 恢复实现**而不是沿用前轮结论：端口是“seed+actions 从 Level 开头重放”（§4.3），挑战了前轮 mKilledYeti 残项。
6. 新 tag 全套重跑并在新 R159 日志里重新量 F-08 的 BattleTick0 状态（不引用旧轮数字）。


## 2. 第四轮修复逐项复核

### 2.1 R4-01（!mHasHead / Yeti 300-tick BURNED）主线 — **PASS [P]**

- [S] Zombie.cpp:8712-8730：非飞行/非 sled 的 !mHasHead / YETI 走 SetAnimRate(0); mZombiePhase=BURNED; mPhaseCounter=300; mJustGotShotCounter=0; DropLoot();，不抽 RandRangeFloat(.9,1.1)；UpdateBurn 4302-4309 递减到 0 → DieWithLoot。
- 端口：ActorSimulation.cs:784-791（新分支）→ :1187-1198 BeginBurnedPhase（IsBurnedPhase=true、counter=300、WalkBlocked/ComponentOwnsWalk/WalkDeltaX=0、RequestZombieLoot）→ :242-246 Step 分派 → :1201-1207 StepBurnedPhase → :1071 DieWithLoot 接受 IsBurnedPhase；ActorInstance.cs:502 IsAlive 含 !IsBurnedPhase、:515-523 影子仍显示；PlantZombieActors.cs:2935 OnSimulationTick 早退。
- **harness A [P]**（runs/r5mech_harness.log）：Z_01 ApplyDamage(200) → head=True hp=70 alive=True，loot 1（HeadThreshold）。ApplyBurn → alive=False phase=Walking burnedPhase=True/300 ash=False remove=False loot=1 rngUnchanged=True；Step1→counter=299；Step299→counter=1；Step300 → health=0 phase=Dead burnedPhase=True/0 remove=True died=1 ashEvt=0 rngUnchanged=True loot=1。与源一致（无额外 RNG、无 AshDeath、300 tick 后才 DieWithLoot）。
- **harness B [P] 对照**：未掉头 Z_01 ApplyBurn → ash=True remove=True rngChanged=True ashEvt=1（charred 分支未动，一致）。
- 新测试 W4BurnDieNoLootBobsledR164Tests 的 6 项在 1846 全绿内；与我的独立 harness 数字吻合。**R4-01 主线段关闭**。同一源分支的 IsFlying 支仍不完整 → §3.1（不是 R4-01 主线段回归，属同支残项）。

### 2.2 R4-02（DieNoLoot：StopZombieSound + BobsledDie） — **PASS [P]**

- [S] Zombie.cpp:7426-7449 开头 StopZombieSound()（7484-7524：dancer 组扫描 / Jack 的 mPlayingSong / Digger 的 mPlayingSong）；7435-7440 mDead=true; TrySpawnLevelAward(); if BOBSLED BobsledDie()。
- 端口：ActorSimulation.cs:1068-1087 DieWithLoot → :1075 StopZombieSoundAtDieNoLoot → actor.DieWithLoot → :1080 KillBobsledTeamNoLoot；:1092-1103 DieNoLoot 同序；:1110-1131 停声助手（dancer 扫描含“当前 actor 尚未 mDead 仍计入”，与源 7494-7498 相同；Jack/Digger 组件的 SongPlaying 门）。
- **harness D [P]**：Z_18 在 X=849.9 TUNNELING，SongPlaying=true → StartMindControlled → 1 tick 跨 850.1 → remove=True alive=False songAfter=False stopCues=[foley_digger] loot=0 rngSame=True（修复前 songAfter=True、stopCues=[]）。**harness F [P]**：4 只 bobsled 队 MC 后同一 tick 过 850：leaderRemove=True allRemove=True loot=0 rngSame=True died=4（BobsledDie 全队 4 个 Died、无掉宝/RNG）。
- Jack 停声、Bobsled MC 进边界、Dancer 分支在作者 6 项测试内（Dancer 组未动态断言，作者也注明；本轮未新增动态）。**关闭**。唯一残余仍是全项目既有：正常死亡 StepDeath 在 Dying 第一 tick 就停 digger/jack 音（源在 fade 尾才 DieNoLoot→StopZombieSound，ActorSimulation.cs:428-429），以及 TrySpawnLevelAward 的级奖触发在端口走 UpdateWaves 的另一条模型（§5）。

### 2.3 R4-03（MC bobsled 方向） — **PASS [P]**

- [S] Zombie.cpp:4147-4154 IsWalkingBackwards（首行 MC=true）→ mPosX += aSpeed。
- 端口 BobsledComponent.cs:135-139 MoveAndIce、:251-254 TickCrashing 都改 direction = IsWalkingBackwards(actor) ? -1 : 1; X -= Speed*direction（其余无 actor.X 移动点，grep 过）。
- **harness E [P]**：Z_14 队 4 只（sliding state=1）：MC 后一 tick 全员 dx=**+0.170**；leader.HelmetHealth=0 进入 crashing state=3 后一 tick 全员 dx=**+0.245**。方向上正确。**关闭**。

### 2.4 R4-D1（RAKE 排除 IsBobsledTeamWithSled） — **PASS（代码/反射）**

- 端口：ScaryPotterRakeRules.cs:100-108 新谓词；LevelRuntime.ScaryPotter.cs:934-942 FindRakeZombie 用它；ActorSceneContracts.cs:216-221 ActorSnapshot 新增 IsBobsledTeamWithSled；ActorSceneBridge.cs:1530-1534 填充、:1574-1578 缓存比较（flag-only 变化会失效 cache）。唯一生产 ActorSnapshot 构造点（grep 全部 13 处，其余为 Dev 场景）。
- 与源对齐：GridItem.cpp:592-611（!mDead / !IsDeadOrDying && !IsBobsledTeamWithSled && mRow==mGridY && EffectedByDamage(1U)）；源 IsBobsledTeamWithSled = GetBobsledPosition!=-1（9619-9622），端口 ActorInstance.World3R116.cs:50-52 = slot>=0 且 Sliding/Boarding/Crashing/Burned。leader 的 -50..275 sled body 也处理到了。
- **R163 双窗 9/0 [P]**（新 tag r5mech_r163_{43,169}/run.log: R163 RAKE BOBSLED SUMMARY pass=9 fail=0）：leader 真形状用反射调真 LevelRuntime.FindRakeZombie 被排除（旧形状 Hit 为灵敏度正例）、follower 排除、普通 Z_01 命中、sled 消失后（flag=false）可再命中、bridge snapshot 填充与 cache 失效。
- 限制：R163 是**合成快照 + 反射**，不是 bobsled 自然走进耙子的真对局；本轮未跑。**视为关闭**（前轮 D1 也是方法级）。

### 2.5 R4-P1（R162 截图等待） — **PASS [P]**

- R162OrdinaryRakeProbe.cs:171-192：步进到 row2 zombie x<=650（新日志 approach=945 nearX=649.8993 phase=27），然后 await Frames(2) 再 GetImage。新 tag 两窗 14/0。
- 我直接看了 runs/r5mech_r162_43/r5mech_r162_43_ordinary_rake_wave_attract.png：是 Battle 画面（阳光 150、2 张种子卡、Level 1-1、HUD、草地、Z_01 在 row2 草地上、耙子在其前）。不再是 Intro 裸土旧帧。**关闭**。

### 2.6 R4-D2（1-10 / 3-10 street preview capacity 18） — **PASS（数据/Core）**

- JSON：src/Data/Levels/1-10.json:437、3-10.json:569 的 intro.streetZombies.capacity 从默认 10 → 18（两文件中另一处 "capacity" 是 seedBank.conveyor=10，不是 preview）。
- Core：1846 全绿含 StreetPreviewCapacityR141Tests：39 个有 street 的已路由关全部等于源容量规则（Index 25→15；10/20/30/40→18；其余 10），1-10 15 只（Z_01x6,Z_02x5,Z_05x2,Z_03x2）、3-10 16 只（含 1 Ducky）、2-10 17 只正对照；R129PoolPreviewProbe/PreviewRngR45 期望同步（661 previews）。源规则 CutScene.cpp:555-569 + LawnApp.cpp 2112-2153。
- 我只做数据/Core 层；未自己跑 40 关窗口预览 sweep（数据席负责）。**按已给证据关闭**。

## 3. 新发现（file:line → 源证据 → 复现 → 影响）

### 3.1 R5-01 [中][既有（同 R4-01 的 IsFlying 支）][正常可达] IsFlying 的 300-tick BURNED 仍 IsAlive=true：可继续挨打、可被再次 ApplyBurn 变成 charred + RNG

- **源 [S]** ApplyBurn 的同一分支 8712-8729：IsFlying（9582-9585 = BALLOON_FLYING/POPPING）也设 PHASE_ZOMBIE_BURNED、300；9624-9631 IsDeadOrDying 含 BURNED ⇒ 7979 TakeDamage 直接 return；8907-8910 PlayDeathAnim 对 BURNED return；8670 ApplyBurn 对 mZombiePhase==BURNED return。所以源：烧着的气球在 300 tick 内不可被伤害/不可再 burn/不播 anim_death。
- **端口**：ActorSimulation.cs:1169-1180 BeginFlyingBalloonBurn 只设 State=BalloonComponent.StateBurned(2)、StateTimer、Flying=false、WalkBlocked、RequestZombieLoot；**没有** IsBurnedPhase、没有改 Phase。ActorInstance.cs:502 IsAlive 只排除 IsBobsledBurned/IsBurnedPhase ⇒ alive=True。World4BloverBalloon.cs:186-196 的 StateBurned 只递减 StateTimer 再 DieWithLoot（所以 IsAlive 必须 true 才能走到），说明这是旧表示没跟上 R4-01 的新状态。
- **harness G [P]**（runs/r5mech_harness.log）：Z_17 spawn state=73；ApplyBurn → state=2 timer=300 alive=True flying=False burnedPhase=False rngChanged=False；60 tick 后 state=2 timer=240 alive=True；随后 ActorSimulation.ApplyDamage(z,10,Normal) → hp 270→260（源应拒绝）。若继续打到 0，会进 ActorInstance.cs:1021 的 Phase=Dying → anim_death（源 8907-8910 拒绝）。
- **harness H [P]**：对同一只烧着气球再次 ApplyBurn → ret=True ash=True remove=True rngChanged=True ashEvt=1。源 8670 直接 return（无任何状态/RNG 变化）。**可达路径**：FuseExplosionComponent.cs:176 / LevelRuntime.Modes.cs:451 等把 AreaDamageSpec.Flags=Burn 送进 ActorSceneBridge.ApplyAreaDamage；:1644 只看 snapshot.IsAlive（烧着气球为 true）→ ApplyDamageToActor:1598 → ActorSimulation.ApplyDamage:487 → ApplyBurn：此时 Flying 已被置 false、IsAlive true、不是 Yeti → 落进 :792 actor.ApplyBurn() → charred + AshDeath + RNG。4-3 的 seedBank 同时有 CHERRY_BOMB、JALAPENO 且 allowed 含 Z_17；4-10 也有 Z_17 但无火。
- **影响**：同一只烧着气球再被灰烬/爆炸类命中时，源无操作；端口立刻 charred 移除（动画/时序）+ 抽一次 0.9..1.1 共享 RNG → 之后出怪行/速度/掉币序列分叉。普通豌豆也能在 300 tick 内把它打死成 anim_death（源不能）。AliveZombieCount/索敌/血显等把它当活。**方向**：让 IsFlying 支也走 IsBurnedPhase（或把 IsAlive 的“非存活”判定包含 Balloon StateBurned 且让 Balloon Tick 不靠 IsAlive）；补“烧着气球再 burn 应 no-op”“烧着气球不可被 TakeDamage”两个 Core 用例。

### 3.2 R5-02 [中/低][既有；正常可达但窗口短] DYING 的僵尸对灰烬/爆炸（及 running mower）被 IsAlive 过滤，源会立即 DieWithLoot

- **源 [S]** ApplyBurn 8670 只挡 mDead/BURNED；8694-8711 的 phase 表包含 PHASE_ZOMBIE_DYING ⇒ DieWithLoot()（立即移除+DropLoot）。爆炸/爆炸植物命中表 GetDamageRangeFlags：Cherry/Jalapeno/Cob/Doom = 127（Plant.cpp:611-615），127 的 bit5 是 DAMAGES_DYING（ConstEnums.h:258-268）⇒ EffectedByDamage(127) 不挡 dying（Zombie.cpp:8090）。KillAllZombiesInRadius 只跳过 mDead（9377）。Jalapeno 的 BurnRow 同（4231-4239）。
- **端口**：ActorSimulation.cs:749 if (!actor.IsAlive || !actor.IsZombie) return false; ⇒ DYING 直接回 false；ActorSceneBridge.cs:1644 if (!snapshot.IsZombie || !snapshot.IsAlive) continue;（ApplyAreaDamage）；:1719/:1728 RowBurnRequest 同样 IsAlive 过滤（而且 :1730 只清 ChilledTicks、不调用 ActorInstance.World3R118.cs:54 RemoveColdEffects()）。调用方已经过滤，所以 CombatEligibility.EffectedByDamage（CombatDamage.cs:85-120）里的 DAMAGES_DYING 位在端口永远看不到 dying。
- **harness C [P]**：Z_01 用 ApplyDamage(10000,Normal) → phase=Dying alive=False hp=0 remove=False；CombatEligibility.EffectedByDamage(z, DamageRangeFlags.All)=True（该 helper 本身允许 Dying）；ActorSimulation.ApplyBurn(z) → returned=False，1 Step 后仍 Dying（DeathTicks 继续 150，不是移除）。源版应 DieWithLoot → mDead/移除。
- **同一 IsAlive 过滤也作用于 mower**：源 LawnMower.cpp:219-235 的目标门是 !MOWERED && !IsTangleKelpTarget() && EffectedByDamage(127U)（127 含 Dying）→ MowZombie → Zombie::MowDown；8586-8616 的 puff 分支含 PHASE_ZOMBIE_DYING 与 PHASE_ZOMBIE_BURNED → DieWithLoot。端口 LevelRuntime.Mowers.cs:326 MowerOverlapsZombie 用 !zombie.IsAlive ⇒ R4-01 后 IsBurnedPhase 的活尸也不会被 running mower 吃掉（球车会从它身上开过去，直到 300 tick 自己 DieWithLoot）；dying 同理。源是立即 puff + DropHead/DropArm/DropHelm/DropShield + DieWithLoot。
- **影响**：玩家击杀僵尸后、在死亡动画结束前打出 Cherry/Jalapeno/Doom/Cob，源版尸体立刻消失（并 DropLoot；若 mDroppedLoot 已置则无额外抽），端口继续播死亡动画/仍存在；running mower 穿过 dying/burning 的僵尸（源会 MowDown）。无直接输赢影响，属性与时序不等价。**方向**：在用 EffectedByDamage 的入口处（AreaDamage/mower 等）按 flags 的 Dying 位放行 dying（下游 TakeDamage 仍需对 dying 拒绝，注意 ApplyBurn 与 TakeDamage 的区别）；补 Core：dying × Cherry(127) → ApplyBurn→DieWithLoot；dying × Mower → puff。

### 3.3 R5-03 [中][新（R4-01 后暴露）] 300-tick BURNED 的呈示没做全：不黑、dancer 动画仍在走、age 冻结、eating shield-arm 翻转

R4-01 只改了仿真与 OnSimulationTick 的早退（PlantZombieActors.cs:2935）。Actor.SyncVisualFrame → ApplyVisualState 仍每帧跑（Actor.cs:209-229；ZombieActor.ApplyVisualState :1860-2296），而源 DrawReanim 在 BURNED 有明确的呈示语义：

- **黑体缺失（每次命中都可见）**：源 DrawReanim 5684-5689 if (phase == BURNED) aColorOverride = Color(0,0,0,alpha); additive off；shield 组 5757-5762 同样黑。端口 ApplyChillColor（PlantZombieActors.cs:2631-2649）只有 MC/chill/white 三态，没有 IsBurnedPhase 分支；全套 IsBurnedPhase 只出现在 :2935 这一处（grep 全部 src）。只有 bobsled 队在 ApplyBobsledTeamVisual（World3R116.cs:171-180）里设了黑。故“无头 Z_01 被 Cherry 点燃后 300 tick”：源是黑色剪影停住，端口是正常彩色站 3 秒。烧着的气球（R5-01）同样不黑。
- **dancer/backup 动画未冻**：ApplyVisualState 的 dancer 分支（:2246-2277）在 DanceBlocksWalk(Host.Tick,…) 时 Sprite.PlayBody(RaiseAnimation,true,rate) → ActorSprite.cs:728-733 把 Body.AutoAdvance=true；而 Host.Tick 继续每 tick 走、State 不前进，所以烧着的 Z_09/Z_10 会在 300 tick 里继续 armraise 动画并随 Host.Tick 在 walk/armraise 间来回切。源 ApplyBurn SetAnimRate(0) 是 hold 当前帧。Z_09 只在 2-8/2-9/2-10；2-8/2-9 的 seedBank 有 CHERRY_BOMB（可达）。
- **mZombieAge++ 冻结**：源 Update 4315 每 tick 都 mZombieAge++（包括 BURNED）；端口 Step 在 :242 的早退发生在 :256 actor.AgeTicks++ 之前。Dancer 的 spotlight 在源 BURNED 仍画且颜色按 age 100 tick 变（5616-5621），端口 AgeTicks 冻结 ⇒ 颜色不变。
- **shield-arm pose 用 IsAlive 当 mIsEating 的近似（副点）**：ApplyShieldArmPose :2689 eating = Phase==Attacking && IsAlive；烧着时 IsAlive=false → 门臂切回非吃，源 BURNED 不调用 StopEating、mIsEating 保持 true。
- **IceTrap 未清（副点）**：源 ApplyBurn 8685-8688 先 if(mIceTrapCounter>0) RemoveIceTrap()，8689 butter 清零；端口 ApplyBurn :745-819 不清 IceTrapTicks/ChilledTicks；RowBurnRequest :1730 只置 ChilledTicks=0（源 RemoveColdEffects 8654-8666 两个都清并 UpdateAnimSpeed/StartZombieSound）。当前已实现最大 body HP=1350 < 1800，所以 1800-Threshold 分支不可达，只影响“冻结且已掉头再被烧”的 300 tick 内状态（会被 IsAlive=false 的冰 overlay gate 遮住，主要混在缺黑体里）。**注**：mButteredCounter 项目本来就未建模（POGO_MAGNET_R141.md:76），不另计。
- **方向**：给 IsBurnedPhase 加与 bobsled BURNED 同样的 black override（含 shield 组）与 body AutoAdvance=false/当前帧 hold（不要重选 clip）；AgeTicks 在 burned 期照常++；ApplyBurn 清 IceTrapTicks（对 RowBurn 用完整 RemoveColdEffects）；至少补 Core/presentation 断言。


## 4. 仍未关闭 / 前轮结论复核

### 4.1 F-08 — **仍未修**：StartPlaying 的 transition tick 只补了天气，UpdateGame/waves/conveyor 仍从 BattleTick1 才开始

- [S] Board.cpp:5729 mCutScene->Update()；同一次 Board::Update 继续 :5811-5815 UpdateGridItems/UpdateGame/UpdateFog/Challenge::Update（UpdateGame 内 mMainCounter++/UpdateZombieSpawning/countdown--；conveyor 在 Challenge::Update）。
- 端口 LevelRuntime.Advance.cs:176-189 **自己写明**“keeps its established transition-tick convention for UpdateGame/waves/conveyor (first UpdateBattle is BattleTick1), so only the Challenge weather block is added”；:138-147 Battle 分支才 BattleTick++/UpdateBattle。本轮 80c5956 未改 Advance.cs（diff 无它）。
- **新 tag 实测 [P]**：runs/r5mech_r159_43/run.log:232、257 BattleTick0 … state=Flash1/399 wcd=200/200 cards=0 belt=200；:264/266/282 bt=98 belt=102 → bt=99 101 → bt=100 100（两窗同）。即 transition tick 的天气/FLASH 已进，但 wcd/belt/card 仍晚 1 tick。影响首波倒计时/首张传送带卡/首 tick sun/ice/fog/progress 整体 1 tick 平移。**未修**。
- 注：R159 probe 该行名为 “F-08 PASS”，实际只断言 FLASH_1/399（R159World4Level410Probe.cs:243），不能当作 F-08 已关。

### 4.2 N-02 — **仍未修，[S]-only**：Intro 里 ESC 暂停会停 RAIN / foley_digger 并暂停音乐

- [S] Board.cpp:4687-4691：if (!thePause || mApp->mGameScene != SCENES::LEVEL_INTRO) { GamePause(thePause); GameMusicPause(thePause); } ⇒ Intro 暂停时两者都不调（继续播），恢复时因 !thePause 才调用。
- 端口：LevelScene.cs:3979-3985 Intro+DaveCanPause 时 SetPaused(true)（DaveCanPause 见 LevelRuntime.Dave.cs:189-191）；:5496-5498 放行 Intro；:5515-5516 GetTree().Paused=true。AudioDirector.cs:1041-1043 _Process→SyncTreePause（ProcessMode Always）、:1260-1266 无条件下 PauseMusic(true)+SyncFoleyPauseState(true)；:1908-1927 → :1938-1957 MuteOnPauseFoley 停掉 FoleyCueTable.cs:197 foley_digger、:222-226 RAIN（muteOnPause），并停音乐。4-10 Intro 有 Dave（新 R159 log:231 “Intro(Dave+2500)”）→ 可达。**未修**（本轮同前三轮只静态 [S]+端口，未新写探针）。

### 4.3 前轮“mKilledYeti 不进 midlevel snapshot”的推断 — **不成立/证据不足**（本轮静态推翻，未动态）

- 事实：LevelRuntime.Midlevel.cs:46-101 TryCapture 不写 killedYeti；LevelMidlevelSnapshot.cs:87-160 也无此字段。前轮由此推“重进后 Restart 不带 suppression”。
- 但此端口的 midlevel restore **不是摘要还原**，而是 fresh runtime + 同 seed + 同 action 流从 Level 开头重放：LevelRuntime.Midlevel.cs:108-224（while (Tick < snapshot.TargetTick) Step(); + ApplyResumeActions），成功后才把 _replayingResume 关闭。_killedYeti 只在 RequestZombieLoot（LevelRuntime.Coins.cs:222-230，且在任何 Phase gate 之前）对 Z_20 置位；重放会走同一确定性路径（Audio silent 只关输出，不关 RequestZombieLoot）。所以 replay 到 TargetTick 后 KilledYeti 应重新为 true，QueueRestartCarryForNextBoard（LevelScene.cs:5672-5680）读到的也是 true。
- 结论：仅凭“快照字段里没有”列缺陷是不成立的；前轮 4.3 的“→ false”推理与 port 的 replay 架构矛盾。**标 UNVERIFIED / 前轮误报**（要最终钉死，加一条 Yeti 头部钻石后 TryCaptureMidlevelSnapshot→ReplayMidlevelSnapshot→KilledYeti 的 Godot probe 即可；本轮只读不能加 probe）。ZombologistAwarded 同理是 replay 重算的。

### 4.4 Zombologist

- 端口 LevelRuntime.Waves.cs:239-247 只在 AddZombieInRow/生成时置 ZombologistAwarded 并打 log（LevelRuntime.cs:591-594），无持久化/成就 UI。源 Board.cpp:2647 ReportAchievement(Zombologist)。K01 底账写明“只做冒险50关+图鉴/商店（原版无成就/统计页，后确认不做）”，所以按最终契约这是**不做成就系统**的范围内，**不作为阻断**；前轮把它列残项但未证成用户要求。

### 4.5 其他既有残项（本轮未变/未重验）

- Yeti 的 MowDown puff 分支仍走通用路径（4-10 无 mower，普通流程不可达）；TrySpawnLevelAward 的源式“最后一只死亡立即起奖”在端口走 UpdateWaves 的 AliveEnemyZombieCount==0 && waveIndex>=WaveCount（Waves.cs:61-65）另一模型，本轮未重验与 DieNoLoot 的联动。
- Digger aRenderOffset=7 的行内压缩、Zombie_surprise 世界坐标 OneShotReanim、DIGGER_TUNNEL 逐像素 mask 未核；正常死亡 StepDeath 首 tick 就停 digger/jack 音（源 100-tick fade 尾才 DieNoLoot）的 [S]-only 时序差未变。
- 4-10 完整 30 波自然 E2E、4-10 通关奖励→5-1、midlevel save/resume 本轮均未跑；W4 全植物×僵尸矩阵未跑；旧 W1–W3 probe 本轮未重跑。

## 5. 未验 / 限制（不得算 PASS）

- 未重做 [O] 反编译：R5-01/02/03 的源码依据是 [S] PvZ-Portable（项目既有 GOTY 口径）；未核 1.0.0.1051 二进制。
- R5-01/02/03 均**只有仓外 Core harness + 静态端口证据**，未在真窗口运行（未改/新增探针于仓库）。“烧着气球再被 Cherry/Jalapeno 命中”和“dying×Cherry”的完整自然对局未拍；R5-03 的黑体/冻结是 [S]+代码读，未用 rendered frame 证明（按逻辑直接可判）。
- 未听音（runner 全 --mute）；R4-02 的音频结论只是 StopCues/状态。N-02 仍 [S]-only。
- 未跑：validate-data、capability check、CoordinateGate/LevelIdGate、1-1 selftest、save golden、R122/R127/R132/R137/R116/R140 等旧 probe；不代表通过。4-10 30 波 E2E、W4 互动矩阵、1-10/3-10 的 40 关窗口 preview sweep 均未在本席完成。
- 前轮部分结论（mKilledYeti）我认为不成立，但没有动态替它定论；见 §4.3。

## 6. 证据索引

- 本轮新日志（D:/all/项目/DSH工作区/）：runs/r5mech_r163_{43,169}/run.log、r5mech_r162_{43,169}、r5mech_r159_{43,169}、r5mech_r160_{43,169}、runs/r5mech_harness.log；harness 源码 tmp/mech5-harness/{Program.cs,mech5-harness.csproj}；新截图 runs/r5mech_r162_43/r5mech_r162_43_ordinary_rake_wave_attract.png。
- 源 [S]：Zombie.cpp:4312-4315, 4302-4309, 5612-5656, 5684-5689, 5757-5762, 7426-7449, 7484-7524, 7977-7980, 8088-8105, 8380-8429, 8586-8617, 8654-8666, 8668-8730, 8907-8910, 9582-9585, 9587-9631；Plant.cpp:605-640, 4227-4257；LawnMower.cpp:203-235；Board.cpp:5721-5815, 4676-4697；ConstEnums.h:258-268；CutScene.cpp:555-569；LawnApp.cpp:2112-2153。
- 端口：Actors/ActorSimulation.cs:221-256, 382-412, 745-819, 827-831, 1068-1131, 1169-1207, 1275-1300；Actors/ActorInstance.cs:497-523, 1065-1115；Actors/World4BloverBalloon.cs:117-229；Actors/World4Digger.cs:167-173；Actors/World3R116.cs:49-62；Actors/ZombieAttackRules.cs:71-76；Actors/DancerSpotlightRules.cs:51-69；Presentation/Actors/PlantZombieActors.cs:1860-1956, 2233-2295, 2631-2649, 2689, 2931-2936；Presentation/Actors/ActorSprite.cs:728-747；Presentation/Actors/Actor.cs:197-229；Level/ActorSceneBridge.cs:1574-1602, 1636-1656, 1714-1735；Level/ActorSceneContracts.cs:216-221；Level/LevelRuntime.Advance.cs:138-189；Level/LevelRuntime.Midlevel.cs:46-101,108-311；Level/LevelRuntime.Coins.cs:222-260；Level/LevelRuntime.Mowers.cs:324-340, 356-383；Level/LevelRuntime.Waves.cs:61-65, 239-247；Level/LevelScene.cs:3979-3985, 5492-5516, 5672-5680；Level/LevelRuntime.Dave.cs:189-191；UI/Audio/AudioDirector.cs:1041-1043,1260-1266,1908-1927,1938-1974；Actors/FoleyCueTable.cs:197,219-227,302-308。
- 前轮：docs/INDEPENDENT_REVIEW4_MECHANISM_R141.md（R4-01..03、F-08/N-02/mKilledYeti §4）、docs/INDEPENDENT_REVIEW4_DATA_R141.md（R4-D1/D2）、docs/INDEPENDENT_REVIEW4_VISUAL_R141.md（R4-P1）、docs/W4_REVIEW4_BURN_DIENOOT_BOBSLED_R164.md、docs/R4D2_STREET_PREVIEW_CAPACITY.md。
- 本席唯一新增：本文件（docs/INDEPENDENT_REVIEW5_MECHANISM_R141.md）。未改 production/test、未 commit。
