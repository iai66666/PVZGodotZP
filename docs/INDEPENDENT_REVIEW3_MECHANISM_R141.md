# W4 独立验证 #3 — 原版等价 / 机制 / 音频派（R141）

> Timeline：tree=tree-cfd2d76d909797a1；task=independent-review（本席 = 原版等价/机制/音频派，成员 w4-review3-mechanism）。
> 项目：D:/all/项目/PVZGodotZP；审计快照 HEAD=fdf915b5e64490603006547b51a172d38d96251b（fdf915b）。日期：2026-12-24。
> 只读审计：未改 production/test、未 commit。开始时 `git status --porcelain` 为空；审计期间另一席新增 `docs/INDEPENDENT_REVIEW3_VISUAL_R141.md`（与本席无关，未触碰）；结束时本席只新增本报告。
> 口径：[S] = PvZ-Portable d8be0dc `src`（GOTY 口径）；[O] = EN 1.0.0.1051 直接证据（沿用项目已有 [O]，本席**未**反编译）；[P] = 本席实跑/复算。没有 [O] 的条目按 [S] 判并注明。

## 0. 结论（先给 lead）

**FAIL（第三轮）— 三条后修的核心正确性本轮实测通过，但本席另确认 1 个仍存的可达原版不等价（R3-01），并有 2 个潜伏差异、1 个 16:9 探针 bug、1 处文档残留；上一轮残项 F-08 / Digger dying / Intro ESC pause RAIN 也仍未修。**

- **N-01（雨滴三次覆写全落第一张 splash）— PASS**，按 [S] `Challenge.cpp:4833/4840-4850`；13 个 shared draw 顺序不变。新 seed 818181 也复现到同一个结构（serial1 alpha=109/scale=0.982；circle/splash3=255/1）。
- **F-07 Yeti 重玩 — 主链 PASS**：AdventureFinished+Level≥40 才切 30 波；flags 9/19/29、×3、Yeti 只在 index 15 且 final 无；首轮 20 波无 Yeti 不变；重玩预览 `Count=19/18` 含 Z_20×1 + Z_11×1；Z_20 的 data/reanim/RNG 顺序/走·跑·吃·头手·死亡·落声·4 钻石·X>850 逃逸均与 [S] 对照通过（R160 双窗 38/0；独立复算 EN reanim 的 `_ground` 表与 `actors.json` 34 帧最大差 0）。
- **Digger 隧道附着粒子 — PASS（已测生命周期）**：同一 `ParticleEffectNode` 逐 tick 随 actor 平移；RISING / DiggerLoseAxe / 立即移除死亡时隐藏并释放，世界位 DIGGER_RISE 保持原位、不重建；R151 双窗 49/0。但见 R3-03（Dying 阶段提前摘除的潜伏差异）。
- **RAKE — [S] 逻辑 PASS，4:3 可见 PASS**：删除 counter==40 近似；20fps/8 帧 animTime、event 0.8s、counter 200、1800 伤害、纯水平 GetRectOverlap 逐项与 [S] 一致；R161 4:3 33/0，R146 双窗 50/0。**但 R161 在 1280x720 -Wide 跑出 30 pass / 3 fail（3 条像素断言）**——原因是探针把 board 坐标直接套到未变换的窗口截图上，不是产品没画（见 R3-04）。
- **新发现 R3-01 [中]（既有代码，未修）**：`CheckForBoardEdge` 的 x>850 离场路径只有 Yeti 走 `DieNoLoot`；智慧控制（MC）/ Digger 仍走 `DieWithLoot` → 发 `ZombieLootRequested`。原版 `Zombie.cpp:4544-4550` 对**所有** `IsWalkingBackwards()` 都是 `DieNoLoot()`。bare-host 实测：MC 普通僵尸离场 `lootReqDelta=1`。
- **潜伏 R3-02 [低，4-10 不可达]**：running Yeti 被 MC 时 `WalkReverse ^ MindControlled` 双重反向，向左走；源 `IsWalkingBackwards` 首行 MC=true → 始终向右。
- **潜伏 R3-03 [低，4-10 不可达]**：Digger 在 TUNNELING 中被打死时，端口在 Dying 首 tick 就摘掉隧道粒子；源要等死亡动画结束 `DieNoLoot` (7429 `AttachmentDie`) 才调用。
- **仍未修（上一轮/已知）**：F-08 transition tick 的 UpdateGame/conveyor 仍晚 1 tick（`Advance.cs:170-183` 自注；R159 实测 `BattleTick0 wcd=200 belt=200`）；Digger dying `IsWalkingBackwards` 的 `mHasObject` 分支仍缺（`World4Digger.cs:166-169`）；N-02 Intro ESC 暂停会静音 RAIN（[S]-only，见 4.3）。

## 1. 本席实际跑了什么（全新 tag，runner 每 tag 独立 APPDATA/存档）

| 项 | 命令/参数 | 实测结果 | 日志 |
|---|---|---|---|
| 基线/构建 | `git rev-parse HEAD`; `git status --porcelain`; `dotnet build PVZGodotZP.csproj --nologo -v q` | `fdf915b5…`；起始 clean；**0 error / 104 warning**，18.46s | 本会话 stdout |
| Core 全量 | `dotnet test tests/PVZGodotZP.Core.Tests/PVZGodotZP.Core.Tests.csproj --nologo -v q` | **1828 passed / 0 failed / 0 skipped**，14s，exit0 | 本会话 stdout |
| R160 4:3 | runner `-Tag r3mech_r160_43 -Locale en -Resolution 800x600 -Scene res://src/Dev/R160World4YetiReplayProbe.tscn -NoBuild` | **pass=38 fail=0**，exit0，6.36s | `runs/r3mech_r160_43/run.log:606` |
| R160 16:9 | 同上 `r3mech_r160_169 -Resolution 1280x720 -Wide` | **pass=38 fail=0**，exit0，7.43s | `runs/r3mech_r160_169/run.log:606` |
| R159 4:3 / 16:9 | `r3mech_r159_43` / `r3mech_r159_169`，`R159World4Level410Probe.tscn` | **57/0 × 两窗**，exit0 | `runs/r3mech_r159_43/run.log:383`；`…169/run.log:383` |
| R159 新 seed 818181（4:3） | 自写 runner 等价脚本（runner 无 seed 参数）：`r3mech_r159_s818181_43`，`--seed=818181` | **57/0**，exit0，3.95s；实际内容改变（counts 与默认 seed 不同；serial1=109/0.982） | `runs/r3mech_r159_s818181_43/run.log` |
| R151 4:3 / 16:9 | `r3mech_r151_43` / `r3mech_r151_169`，`R151SplitStarDiggerProbe.tscn` | **49/0 × 两窗**，exit0 | `runs/r3mech_r151_43/run.log:251` 等 |
| R161 RAKE 4:3 | `r3mech_r161_43`，`R161RakeProbe.tscn`，800x600 | **33/0**，exit0 | `runs/r3mech_r161_43/run.log:240` |
| R161 RAKE 16:9 | `r3mech_r161_169`，1280x720 `-Wide` | **30 pass / 3 fail，exit1**；3 条都是 pixels（R3-04） | `runs/r3mech_r161_169/run.log:109,134,237,240` |
| R146 Vasebreaker 4:3 / 16:9 | `r3mech_r146_43` / `_169` | **50/0 × 两窗**，exit0 | `runs/r3mech_r146_43/run.log:531` 等 |
| R140 旧传送带回归 4:3 / 16:9 | `r3mech_r140_43` / `_169`，`R140PoolConveyorProbe.tscn` | **12/0 × 两窗**，exit0 | `runs/r3mech_r140_43/run.log:128` 等 |
| 独立 Core harness（仓外） | `tmp/mech3-harness`（引用 `src/Core/bin/Debug/net10.0/PVZGodotZP.Core.dll`，NullActorHost） | `3` 的 A/C/D 三组实测 | `runs/r3mech_harness.log` |
| 16:9 R161 截图交叉分析 | `tmp/mech3_diff.py`（PIL，对 `runs/r3mech_r161_169` 的 before/placed_f0 与 anim 帧做 bbox/diff） | before→placed_f0 1243 px，bbox (658,643)-(782,683) = 4:3 bbox ×1.2+offset(160,0) | `runs/r3mech_r161_169_pixeldiff.log` |

- 800x600 与 1280x720 均是真窗（两份 log 的 real window 行；16:9 visible=1066x600 window=1280x720）；`--mute`，en，HD off，seed 20261213（除注明的新 seed）。
- 自写 seed runner：`tmp/mech3_seedrun3.ps1`（ProcessStartInfo.ArgumentList，等价 runner 的环境/参数 + `--seed`）。曾用 Start-Process 的尝试把 `--scene=` 拆成带空格参数而停在标题页（脚本问题，非产品），已弃用，不计入证据。
- **本席没跑**：`--validate-data`、capability check、CoordinateGate/LevelIdGate、1-1 selftest、save golden、R122/R127/R132/R137/R155 等其余旧 probe、4-10 整关 30 波 E2E。

## 2. 三条后修逐项复核（源码 → 实现 → 实测）

### 2.1 N-01：UpdateRain 三次 aSplashReanim 覆写 → PASS
- [S] `work/pvz_research/_src/PvZ-Portable/src/Lawn/Challenge.cpp:4826-4854`：`:4833` 是 `aSplashReanim` 唯一赋值；`:4840` circle 与 `:4847` 第三张 splash 的 AddReanimation 返回值被丢弃；`:4841-4843`、`:4848-4850` 两次再写第一张。故最终：**splash1 = alpha3/scale3；circle = 255/1；第三张 splash = 255/1**，alpha1/scale1/alpha2/scale2 只消耗随机数。
- 端口 `src/Core/StormyNightRules.cs:307-332`：`:328` splash1 `(alpha3, scale3)`，`:329-330` circle 与 splash3 均 `255,1f`；13 次 draw 及顺序（`:309-321`）未动。测试已同步：`tests/PVZGodotZP.Core.Tests/W4Level410R141Tests.cs:281-288`；探针 `R159World4Level410Probe.cs:199-202,417-425` 期望 alpha0∈[100,200]、scale0∈[.7,1.2]、effect2==255/1。
- 实测 [P]：`runs/r3mech_r159_43/run.log:108-111` → serial1 alpha=100 scale=0.708，serial2 circle 255/1.000，serial3 splash 255/1.000；`runs/r3mech_r159_169/run.log` 两窗逐字同值；新 seed `runs/r3mech_r159_s818181_43/run.log:108-111` → serial1 109/0.982、circle/3 = 255/1。R159 57/0（含纯 roll 13 draw oracle）。**N-01 关闭。**
- 仍有 [S]-only：[O] 1.0.0.1051 的 UpdateRain 指针覆写本身未反编译（与前轮同）。

### 2.2 F-07：Yeti 重玩、30 波、Z_20、预览、钻石 — 主链 PASS
**调度门（数据驱动，无关卡字面量）**
- [S] `Board.cpp:611-615`（非首通非 miniboss：<10→20，否则+10 → 4-10 20→30）；`:671-674`（HasFinishedAdventure && mLevel!=5：`wave*2/5+1`）；`:680-693` flag 规则；`:708-711` stormy adventure ×3；`:728-734` YETI 只在 `aWave==mNumWaves/2`（30/2=15）且 `!mSawYeti`；`:752-755` final missing（`PutInMissingZombies` 跳过 YETI）；`Board.cpp:1227` InitZombieWaves 在 PickZombieWaves 后把 `mSawYeti=false`；`LawnApp.cpp:2423-2427` CanSpawnYetis。
- 端口 `src/Level/LevelRuntime.cs:149-176`：`_waveSchedule = Plan.Waves`，仅当 `IsStormyNight && chooserProfile.AdventureFinished && Level>=40 && Mode==Points` 用 `WaveReplayRules.BuildFinishedAdventureStormySchedule`；`_waveSchedule` 是 readonly，`WaveCount`(:567)/flag/countdown/stagger/health/preview 等读者都改读它（`LevelRuntime.Waves.cs:72,152,215,244,318,456`；`Battle.cs:67-73`；`LevelRuntime.cs:593-600`）。`WaveReplayRules.cs:154-234` 的 30 波 builder 用 `baseSchedule` + index15 forced YETI（forced 里追加一次，intro 元数据同时置 19；`WaveBudgetComposer` 只读 Forced，不会重复）。
- 实测：R160 两窗 check #5（首轮 20、schedule==Plan.Waves、无 Yeti）/#7（重玩 30、flags 9/19/29、×3、Yeti 仅 index15、w15 spend17、intro19）。`runs/r3mech_r160_43/run.log` 中重玩 `counts=[2,2,2,5,5,4,4,5,6,12,8,8,6,9,8,10,8,9,8,24,11,13,11,9,13,10,16,13,15,34]`，首轮同 seed 为 20 波 `counts=[2,2,2,5,5,3,4,5,6,11,6,5,8,6,6,7,8,8,7,18]`。R159 首轮双窗 57/0 未回归；R140 3-10 传送带双窗 12/0 未回归。
**预览**
- [S] `CutScene.cpp:496-592`：逐波表计 candidate（520-527：YETI 仅 `IsStormyNightLevel()` 计入，FLAG 跳过；DUCKY 池关强制1），capacity stormy adventure=18，每类 `clamp(floor(count*18/total),1,count)`，**无全局总上限**。
- 端口 `StreetPreviewInterpreter.cs` 新增 `isStormyNight`（唯一 runtime 调用 `LevelRuntime.cs:290`）；`StreetPreviewRules.LegacyZombieYeti=19`。R160 实测：首轮 18/18 无 Z_20（entry/candidate/actor 都没有）；重玩 candidate 287/287、entries `Z_01x6,Z_02x4,Z_03x3,Z_11x1,Z_16x1,Z_17x1,Z_18x1,Z_19x1,Z_20x1` = **19 slots / Capacity 18**（源 per-type clamp 真结果；5×5 网格放 19 个仍合法）。预览里真实绑定了 ZombieActor Z_20（1350 HP、anim_idle on Zombie_yeti、visible、HasObject、timer 1735、Speed .4），6000 段实际在屏幕上（4:3 screenX=571 / 16:9 837）。
**Z_20 数据/reanim/资产独立复算**
- `actors.json` Z_20：implemented、health1350、speed .4、visualRoot(15,-28)、melee 36/42/20/50/120、shadow offsetX -12 / backwards 5 / offsetY 120、death 27f rate14 fall .68 hold100 / pool10 / fade10、damageStates 2/3+1/3 / armTrack+upperImage+粒子 / headParticles、yeti 组件；`components` 顺序 health→armor→walker→yeti（决定 OnSpawn RNG 顺序，见下）。
- 本席直接解析本地 EN 资产 `assets_local/generated/startup_slice/reanim/json/Zombie_yeti.json`：[P] `animations` = idle 0..14 / head1+head2 0..77 / walk 15..48(34f) / eat 49..77(29f) / death 78..104(27f)，fps20 timeline105，无 anim_idle2/anim_walk2/anim_death2/anim_waterdeath/anim_superlongdeath；把 `_ground` keyframe 的 x 按帧 15..48 前向继承后与 `actors.json` 的 34 个 `groundX` 比较 **maxdiff=0**，帧38/39 都继承 -26.8，distance=115.600003；`particles/ZombieYetiHead.png`、`reanim/Zombie_yeti_outerarm_hand.png` 实际存在。
**RNG 顺序**
- [S] `Zombie.cpp:164-165,193`（x/groan）→`:240` PickRandomSpeed →`:248` LoadReanim（预览 `:1046-1060` Rand(4)+rate+start；on-board `:1061-1064` StartWalkAnim：`:6760` PickRandomSpeed + `:6779` Rand(2)）→`:284-289` YETI switch `RandRangeInt(1500,2000)`。
- 端口 `ActorSimulation.cs:66-95,127-136,178-196`：walker 在前（components 顺序），yeti.OnSpawn 在后 → on-board 先 Rand(2) 后 phase roll；预览 `ChooseIdle` 后 `AfterIdleChoice` 才 roll（`World4Yeti.cs:72-91`）。Core 测试用同 seed 控制组逐 draw 验证 `Rand(5),Rand(101),Rand(4),rate,start,1500+Rand(501)`。R160 实测 preview timer=1735（1500..2000）。
**行为**
- `World4Yeti.cs:66-127`：OnSpawn State=0/HasObject=true/WalkReverse=false；PreTick 在冰 trap 外/存活/AiEnabled 时 StateTimer-- 再 UpdateYeti（source `4347-4350` 在 UpdateActions/走位前，且 `4063` early return MC/without head）；PreTick 在组件 Tick 之前（`ActorSimulation.cs:295-308`）；State91/HasObject=false/WalkReverse=true/Speed .8，**无 RNG**。 `WalkerComponent.cs:802-812` Yeti 两固定速度分支（state==91→.8，否则 .4）在 speedMin 前 return，不抽 RNG。
- `ZombieAttackRules.cs:74-76,130-137` IsWalkingBackwards 尾条件 Yeti&&!HasObject；body 120-36-42=42..84；attack 120-20-50=50..100；`ZombieBodySpan.From` 自动覆盖所有弹/星/磁/squash 等消费点；`ActorSceneBridge.cs:281-285` / `LevelScene.cs:1562-1566` 把 shadowBackwards 传 GroundShadowWorldX（Yeti +20 vs +3；Y 世界 +92）。
- 实测 R160 双窗 #15-#38：spawn 1350/anim_walk/rate 5.529；1 步 timer--、x 809→808.652；走/定时转换（x 488.804→489.28 同 tick 向右，body 42..84、attack 50..100、shadow (X+20,Y+92)、sprite 仍 anim_walk）；吃 Wall-nut（20fps、4/4tick、镜像 rect 才能 30 overlap）；吃后 state91/.8 继续；X>850 DieNoLoot 无钻石 KilledYeti=false；1350-451→899 只掉臂；再 -450→449 掉头：KilledYeti true、4 颗 Diamond 坐标 center-20/-30/-40/-50−15（x=548/538/528/518, y=403）、cue `zombie_died×2,spawn_sun,chime×4`；无额外 Rand(30000)；致死 anim_death rate14 193tick、fall 在第133tick cue zombie_falling、hold100+fade10 后移除；`ZombologistAwarded` 仅在 adventure 且 Definition.Index==Z_20.StartingLevel 时 +1。

### 2.3 Digger 隧道附着粒子 — 已测生命周期 PASS，潜伏见 R3-03
- [S] `Zombie.cpp:371` TUNNELING Initialize `AddAttachedParticle(60,100,PARTICLE_DIGGER_TUNNEL)`（`8357` 创建在 mX+60,mY+100，`8360` attach）；`4399` 每 tick `AttachmentUpdateAndMove(mAttachmentID,mPosX,mPosY)`；`2708` DiggerLoseAxe 与 `2730` TUNNELING→RISING 都 `AttachmentDetachCrossFadeParticleType(...,nullptr)` 立即 die；`6332-6344` 在 Zombie::Draw 内画；particle systemDuration=0（持久）。
- 端口 `World4Digger.cs:148-164` 移除旧的一次性 spawn 事件，新增 `HasAttachedTunnelParticle`（Digger、非 preview、IsAlive、!RemoveRequested、State==32）和 `TunnelParticleAnchor`=(X+60,Y+100)；`PlantZombieActors.World4R150.cs:236-308`：每 100Hz visual tick（在 clip-only early return 之前）建/复用同一个 `ParticleEffectNode`（SpawnActorParticle(digger_tunnel, X+60,Y+100,row*10+1)），逐 tick 对粒子系统 `Translate(anchorDelta)`；变 RISING/pause/death/removal 时 `Visible=false + QueueFree`；`PrepareForRemoval`(:1606) 和 `_ExitTree` 也释放。
- 实测 [P]：R151 两窗 49/0；`runs/r3mech_r151_43/run.log` 的 r152 项：spawn 节点 state=digger_tunnel center=(657.962,490)=X+60/Y+100 z=41/actor 41；40tick 后同节点 center=(630.792,490) delta=-27.17=actorDx、live=8+1；LoseAxe→state34，attachedAfter=null、visibleTunnel=0；PAUSE 199 tick 后 state35 timer130、world digger_rise=(558.671,508)（=pauseX+60,Y+118）；TUNNELING 中 DieWithLoot → removed、tunnel 释放、visibleTunnel=0。digger_rise 世界位不跟随后续移动（源是 world AddPvzpParticle + 普通 reanim）。

### 2.4 RAKE：animTime/0.8s/200/1800/horizontal — [S] PASS；4:3 可见 PASS；16:9 探针见 R3-04
- [S] `GridItem.cpp:560-644`：GridItem::Update 先 `Reanimation::Update()` 再 UpdateRake；ATTRACTING/WAITING `RakeFindZombie()`→ animRate=20、counter=200、TRIGGERED、FOLEY_SWING（trigger tick 不 decrement）；TRIGGERED 时 `ShouldTriggerTimedEvent(0.8f)` 若真再 RakeFindZombie→TakeDamage(1800,0)+FOLEY_BONK，然后 counter--，==0 GridItemDie；`RakeFindZombie` `:592-611`= row 相等、!IsDeadOrDying、!IsBobsledTeamWithSled、EffectedByDamage(1U)、`GetRectOverlap(aRakeRect(63×80), GetZombieRect())>=0`；`Board.cpp:9019-9023` GetRectOverlap 确实只有水平 min(right)-max(left)——**前轮曾质疑“仍按水平 body span”是误判**；`Reanimator.cpp:427-469,1324-1334` 更新/触发；`Board.cpp:1555-1562,1564-1614` CreateRakeReanim/PlaceRake（gridX=7 起、被 live pot `mGridX<=aGridX&&>0` 拉到 col-1，row 权重 0..4 等权）；`Board.cpp:5811-5815` GridItems 在 UpdateGame 前。
- 端口 `src/Core/ScaryPotterRakeRules.cs:72-129`：AdvanceAnimation 用 float 累加 `(float)(t + (double)0.01f * rate / 8)`（与源 float + double 常量一致）、clamp1；ShouldTrigger 逐句；`Tick`: trigger 当 tick 只设 rate/counter/state；Triggered 先判 event 再 counter--/die；`RakeRectOverlapsZombie` 用 `(int)z.X+(int)bodyLeft` 与 int 宽，和源 integer Rect 一致。`LevelRuntime.ScaryPotter.cs:820-867` 每 tick 在 `Bridge.Tick` 之前执行（`Advance.cs:78-82`，对应 Board UpdateGridItems 前于 UpdateGame）；每次用当前 `SnapshotActors()`，hit 用 `ApplyDamageToActor(handle,1800,DamageKind.Normal)`（flags None=0U）；Swing/Bonk cues；死亡 RemoveAll（同一 tick 后续 rake 的 snapshot 不含已死者）。`ScaryPotterPlaceRake`(:781-799) gridX 调整/等权行/扣 charge 保持一致。`ScaryPotterRakeRules` Core 8 tests。
- 可见：`LevelScene.ScaryPotter.cs:98-229` 加载 `Rake/anim_all`（8f、fps20）建 `ReanimPlayer`(AutoAdvance=false)，Position=(GridToPixelX+20,GridToPixelY)，ZIndex=row*10-1，每帧 `SeekFramePosition(clamp(AnimTime)*(frames-1))`；dead index 隐藏/复用。
- 实测 [P]：R161 4:3 **33/0**：trigger 后 AnimTime=.79999977→false、k=33 .82499975 → HIT（log `LEVEL scary potter rake HIT ... tick=787`）、counter 167、k=200 DIE；R161 clean pass 把 Z_01 移到 760 后 0.8s 不命中、counter160、anim clamp=1；4:3 截图像素 maskPlace=828、f1=770、f20=827、f32=827、f33=828、f40=828；R146 双窗 50/0（含 2702 自然 PlaceRake 与存档/花费）。

## 3. 新发现（file:line → 原版证据 → 复现/影响 → 方向）

### R3-01 [中][仍存·既有代码] CheckForBoardEdge：MC / Digger 向右离场仍走 DieWithLoot → DropLoot 请求；源为 DieNoLoot
- 原版 [S] `Zombie.cpp:4544-4550`: `if (IsWalkingBackwards() && mPosX > 850.0f) { DieNoLoot(); return; }` —— 无 ZombieType 条件；`DieNoLoot()` `7426-7449` 只停声/AttachmentDie/移除 reanim/`mDead=true`，**不调用 DropLoot**。`IsWalkingBackwards` `:5083-5084` 首行 `if (mMindControlled) return true;`，`:5094-5098` Digger RISING/STUNNED/WALKING true，`:5108` Yeti && !mHasObject。
- 端口 `src/Actors/ActorSimulation.cs:390-401`：注释自己引用 DieNoLoot，但只有 `actor.Definition.Yeti is not null` 走新加的 `DieNoLoot(actor, host)`；else（MC 的普通僵尸、Digger）仍 `DieWithLoot(actor, host)`。而 `DieWithLoot` `:1050-1064` 在 `:1061` 调 `RequestZombieLoot` → `LevelRuntime.Coins.cs:222-271`：CanDropLoot 后（非 LittleTrouble/Yeti）`RequestLootPiece` 会消耗 shared `_rng` 并可能掉币。
- 复现 [P]（`runs/r3mech_harness.log` D 组）：seed 0x77C 的 NullActorHost，Z_01 在 X=843 被 `StartMindControlled`，Step 到离场 → `alive=False remove=True X=850.1 lootReqDelta=1`（源应 0）；bare host 的 `CanDropLoot` 默认 false，所以该次 `rngChanged=False`，但**请求本身已经发出**。在真 4-10，`4-10.json coinDropEnabled=true` 且 `CoinLootRules.CanDropLoot=true`（coinDropEnabled||adventureFinished），同一请求会进入 DropLootPiece → shared RNG 抽取。
- 可达性：4-10 `allowedZombies` 含 DIGGER；Digger 钻到左端 RISING→STUNNED→WALKING（`DiggerComponent.IsWalkingBackwards` true）后要向右走出 x>850 → 走该分支；W3 被 Hypno 魅惑的僵尸同样。原版离场不给钱、不抽 loot RNG。
- 影响：每次这类离场多一次 `ZombieLootRequested`（可能掉币）与 DropLoot RNG，污染后续共享随机序列。属“漏音/RNG”范围。
- 方向：把 `ActorSimulation.cs:398-401` 改成所有 backwards walker 离场都走 `DieNoLoot`（Yeti 现在是特例，应反过来）；加 Core/真窗断言 MC 与 Digger 离场 `LootRequests` 不增加、RNG 不变。

### R3-02 [低][潜伏；4-10 标准内容不可达] running Yeti + MindControlled 会向左走（源恒向右）
- [S] `Zombie.cpp:5083-5084` MC 优先返回 true；`:4147-4154` UpdateZombieWalking：`if (IsWalkingBackwards() || ...) mPosX += aSpeed; else mPosX -= aSpeed;` → 任何 MC 僵尸都向右，不论之前是否已处于“倒走”相。
- 端口 `World4Yeti.cs:124` transition 置 `WalkReverse=true`；walker 方向用 `(WalkReverse ^ MindControlled) ? -1 : 1`（`WalkerComponent.cs:352,914`），两者皆 true → direction=+1 → `X -= Speed`（左）。
- 复现 [P]（`runs/r3mech_harness.log` A 组）：non-MC running 下一 tick X 600.697→601.393（dx +0.697）；`StartMindControlled(y)` 后 X 601.393→601.245（**dx -0.148**），且 `IsWalkingBackwards=True`；A3 MC 尚未 running（WalkReverse=false）dx +0.148 正常。
- 可达性：Yeti 只在 4-10（首通无、重玩 index15）出现；`4-10.json conveyor.pool` 8 张 = LILY_PAD/SEA_SHROOM/MAGNET_SHROOM/BLOVER/CACTUS/STARFRUIT/SPLIT_PEA/PUMPKIN，**没有 HYPNO_SHROOM**；无其他魅惑来源。故当前内容不可达，但违反 G5“新僵尸×全旧植物”的矩阵预期。
- 方向：walker 方向改为直接读 `IsWalkingBackwards`（或 `WalkReverse = !MC && ...`，不要在 MC 时再 XOR），补 MC×running 的 Core。

### R3-03 [低][潜伏；4-10 标准内容不可达] Digger 在 TUNNELING 中被普通打死：隧道粒子在 Dying 首 tick 就摘，源保留到死亡结束 DieNoLoot
- [S] `PlayDeathAnim`（`Zombie.cpp:8950-8970` 等）不杀普通 particle attachment（只 `AttachmentReanimTypeDie(...,REANIM_ZOMBIE_SURPRISE)` 8965）；mAttachmentID 在 dying 期间仍每 tick `AttachmentUpdateAndMove`（`:4399`，不在 dying 分支 return 之前）并被 `Zombie::Draw` 画（`:6332-6344`）；最终 `DieNoLoot` `:7429` `AttachmentDie`（在 mZombieFade 降到 0 时 `:4387-4393`，或立即 DieNoLoot 型死亡）。
- 端口 `World4Digger.cs:153-155` `HasAttachedTunnelParticle` 要求 `actor.IsAlive`；`ActorInstance.cs:494 IsAlive` 在 Dying/Dead 为 false → 每次 visual tick `PlantZombieActors.World4R150.cs:257-262` 调 `ReleaseDiggerTunnelAttachment` 在 Dying 首 tick 隐藏/QueueFree；而 R151 的死亡用例用的是 `ActorSimulation.DieWithLoot`（立即 DieNoLoot 路径），覆盖不到 normal death 的 100+ tick 死亡动画区间。
- 可达性：TUNNELING 的 Digger 只被 Underground / Off-ground 型伤害打（`Zombie.cpp:8142-8180`：普通 Ground 1U 对 underground 返回 false）；4-10 的传送带卡没有这种来源（CACTUS primary=2=flying-only, `Plant.cpp:609-610`；其余默认 1 或 9=ground|dog），4-5 的 rake 也只用 Ground。故 4-10 常规不可达；含 Doom(127 含64)/Jalapeno/Cherry 的关卡或特殊组合才会出现“死亡开始时隧道粒子提前消失”。
- 方向：`HasAttachedTunnelParticle` 增加 Dying 阶段/到 RemoveRequested 才 false（源直到 DieNoLoot），补 normal-death 断言。

### R3-04 [低][探针 bug] R161RakeProbe 不是 16:9-safe：1280x720 -Wide 得 30 pass / 3 fail（都是 pixels）
- 复现 [P]：`& work/r142-chooser-rerun.ps1 -Tag r3mech_r161_169 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R161RakeProbe.tscn -TimeoutSec 300 -NoBuild` → exit 1；`runs/r3mech_r161_169/run.log:109,134,237` 三条 FAIL：`changedPixels=0 region=(340,440,240,160)`、`f0->20=0 ...`、`maskPlace=0`；逻辑 30 条 PASS（窗口 visible=1066x600 window=(1280,720)）。
- 原因：`R161RakeProbe.cs:181-196` 直接拿 board-space `origin=(GridToPixelX+20,GridToPixelY)` 去切 `GetViewport().GetTexture().GetImage()`（原始 1280x720 窗口）。16:9 下世界根经 `WIDESCREEN attach root=LevelScene position=(133,0)` 并在 1280 窗口按 1.2 放大，正确窗口坐标应是 1.2*(boardX+133)、1.2*boardY；探针没有做这个变换（`:308-313` 的 clean pass 同样问题）。
- 我独立做 PIL diff（`runs/r3mech_r161_169_pixeldiff.log`）：before_place→placed_f0 变 1243 px，bbox (658,643)-(782,683)；4:3 对应 bbox (415,536)+(103×33) → ×1.2+offset(160,0) = (658,643,124×40)，**完全吻合**——所以 16:9 下 RAKE 确实被创建/绘制了，不是产品没画。3 条 fail 是探针坐标 bug。
- 影响：a) 报告/探针声称的“RAKE 真窗证据”只在 4:3；16:9 下 R161 必红，会误导后续 gate；b) 16:9 的 RAKE 动画帧像素（f1..f40）本席只证到 placement diff（anim 帧 diff 里混有其他动态对象，不能严格归因）。
- 方向：探针按 `LevelScene` 根变换/窗口缩放换算 region，或显式声明 R161 仅 4:3 并在 16:9 用独立可视探针；修后复跑。

### R3-05 [文档] W4_LEVEL410_R141.md 的旧句与后修结论自相矛盾
- `docs/W4_LEVEL410_R141.md:133` 仍写“**F-07 仍未修** / Z_20 dataOnly”；`:136` 仍写“UpdateRain … 测试 alpha0=alpha2/scale0=scale2”，而本文 `:142-146` 与 `:149-157` 已写 N-01（alpha3/scale3）与 F-07 接入。属上轮正文未清理的残留句（不影响运行，但会误导证据检索/下次审计）。

## 4. 仍未修 / 上一轮残项（本轮核对）

### 4.1 F-08：transition tick 的 UpdateGame/conveyor 仍晚 1 tick（未修）
- `src/Level/LevelRuntime.Advance.cs:170-183` 自注仍只补 Challenge 天气块；“first UpdateBattle is BattleTick1”。R159 本轮实测 `runs/r3mech_r159_43/run.log:230,255`：`BattleTick0 … state=Flash1/399 wcd=200/200 cards=0 belt=200`（天气已 400→399，但 wave countdown 仍 200、belt 仍 200、cards0），而 [S] `Board.cpp:5721-5815` 同一次 Board::Update 在 `mCutScene->Update()`（StartPlaying）之后继续 `UpdateGridItems/UpdateGame/UpdateChallenge`，首波/首卡应已减为 199。属严格等价未闭合（1 tick）。
### 4.2 Digger dying mHasObject 分支仍缺（未修）
- [S] `Zombie.cpp:5094-5103` 对 DIGGER 的 DYING/BURNED/MOWERED 返回 `mHasObject`；端口 `World4Digger.cs:166-169` 仅 live RISING/STUNNED/WALKING（+MC），不处理 Dying。故 TUNNELING 中被打死的 Digger（未失斧）源为 walking-backwards=true，端口 false。影响 dying 的几何/呈示镜像；本轮未实测（4-10 对 TUNNELING 的 normal-death 不可达，见 R3-03 同因）。
### 4.3 N-02：Intro ESC 暂停会静音 RAIN / foley_digger（[S]-only，未动态复现）
- [S] `Board.cpp:4676-4697`：`if (!thePause || mApp->mGameScene != SCENES::LEVEL_INTRO) { GamePause(thePause); GameMusicPause(thePause); }` → Intro 暂停时不调用 foley GamePause。端口 `LevelScene.cs:3961-3968` 允许 Intro+DaveCanPause ESC `SetPaused(true,false)`，`:5475-5499` 设 `GetTree().Paused=true`；`AudioDirector.cs:1260-1266` SyncTreePause → `:1908-1927` SyncFoleyPauseState(paused) → `:1938-1957` MuteOnPauseFoley 对 `FoleyCueTable.IsMuteOnPauseType`（含 RAIN，`FoleyCueTable.cs:226`；foley_digger :197 等）的 audible 槽 Stop，恢复时 `:1959-1974` 从 Play() 重头。故 4-10 Intro 的 RAIN（`LevelRuntime.Stormy.cs:82-90` 起播）与 sod foley_digger 在 ESC 暂停被停。此条自上轮至今代码未变。**置信度**：只有 [S] 的 Intro 特判，未做 [O] 反编译与真窗复现（无现成 probe 覆盖 Intro 暂停）。
### 4.4 已知其余残项（未逐项重测，沿用作者/上轮自述）
- Yeti `ApplyBurn` 的 300-tick burned 分支未接（4-10 传送带无 Jalapeno/Cherry/Doom/Torchwood；**本轮未发现该路径可达**）；Yeti `MowDown` puff 分支未接：本席用 harness C 组实测 X0=780、timer=1969 → minX=388.278、turn 后 390.988（源速度 .4 是动画 rate 参数，实际 _ground gait 每 tick≈0.194px；timer 1500..2000 只走 ~291..388px），到不了休息 mower attack rect（-21..29，需 body left <29 → X<-7），故 4-10 正常不可达（与实现者文档一致）。
- `mKilledYeti` 不进 midlevel 快照（源 SaveGame BOARD_FIELD_KILLED_YETI `Board.cpp:1674`），本 port kill 后退出续局会丢；`Zombologist` 仅内存 flag/日志，无成就持久化（无成就 UI）。
- Digger 的 DrawShadow 类型分支/shadow data、GetDrawPos rising clip（mClipHeight）仍按 `DIGGER_TUNNEL_PARTICLE_R152.md` §4 未还原（本席只看到文档自述，未重测）。
- 4-5 SPLIT_PEA 只有元数据/AWARD，无本体；4-9 note4 E2E 等是数据/完整性席范围，本席未跑。

## 5. 未验 / 限制（不得算 PASS）

- **未做 [O]**：本席结论按项目现有 [S]（PvZ-Portable d8be0dc）口径。N-01 的 aSplashReanim 指针覆写、Yeti 的 IsWalkingBackwards/GetZombieRect/UpdateAnimSpeed、RAKE 的 ShouldTriggerTimedEvent/GetRectOverlap 都未对 1.0.0.1051 反编译。
- **未做完整 30 波 E2E**：R160 只直接把已 compose 的 wave 15 SpawnWave(15) 做 Yeti 行为；没有自然走完 0..29 波、没有 4-10 重玩通关→奖励→5-1、没有 midlevel 存档恢复、没有真实游戏里等到第15波。
- **Yeti×植物矩阵未逐项真窗**：probe 只用了 Wall-nut(P_04)；Cactus/Starfruit/SplitPea 走共享 body-span 静态核对；Magnet 的 IsEligibleTarget 排除 Yeti（无 helmet/shield/pogo/digger/jack，`World4Magnet.cs:169-194`，与源 2091-2096 一致）；Blover 只吹 balloon（`Plant.cpp:4259-4277`）；Seashroom 等未实测。Hypno 不在 4-10 池（R3-02）。
- **未听音**：全部 runner 带 `--mute`；音频结论只是 CueLog/源码调用（Yeti `zombie_died→limbs_pop.ogg`、spawn_sun、chime×4、zombie_falling；Rake swing/bonk）。没有 AudioServer 真实输出/音量/限流核。
- **N-02（Intro ESC pause）未动态复现**，R3-03（Digger Dying detach）未动态复现；均为静态 [S]/代码。
- **R161 16:9 动画帧像素**未证（只证 placement diff）；**HD / 全屏 / 中文界面 / 新 seed 的 R160** 未跑。R159 新 seed 只跑了 4:3。
- 本席**未跑** validate/capability/gates/selftest/golden/其他旧 R-probe；不代表它们通过。

## 6. 证据索引

- 本席新日志：`D:/all/项目/DSH工作区/runs/r3mech_r160_{43,169}/run.log`；`r3mech_r159_{43,169}/run.log`；`r3mech_r159_s818181_43/run.log`；`r3mech_r151_{43,169}/run.log`；`r3mech_r161_{43,169}/run.log`；`r3mech_r146_{43,169}/run.log`；`r3mech_r140_{43,169}/run.log`；`r3mech_harness.log`；`r3mech_r161_169_pixeldiff.log`。
- 仓外 harness/脚本（非产品）：`D:/all/项目/DSH工作区/tmp/mech3-harness/{Program.cs,mech3-harness.csproj}`；`tmp/mech3_seedrun3.ps1`；`tmp/mech3_diff.py`。
- 原版 [S]：`work/pvz_research/_src/PvZ-Portable/src/Lawn/Challenge.cpp:4826-4854`；`Lawn/Board.cpp:600-797,1200-1240,1555-1614,4676-4697,5721-5819,9019-9023`；`Lawn/Zombie.cpp:160-290,353-378,1039-1067,1182-1205,2700-2736,3514-3600,3890-3937,4061-4072,4111-4180,4258-4289,4311-4402,4440-4520,4544-4551,4583-4692,5081-5109,5969-5985,6649-6702,6754-6798,7240-7331,7410-7450,8088-8180,8305-8364,8565-8730,8910-9181,9360-9505`；`Lawn/LawnMower.cpp:32-87,195-275,419-422`；`Lawn/GridItem.cpp:560-644`；`PvzpLib/Reanimator.cpp:427-469,1266-1276,1324-1334`；`Lawn/Plant.cpp:605-640,2008-2160,4259-4277`；`Lawn/CutScene.cpp:496-592`；`LawnApp.cpp:2423-2427`；`ConstEnums.h:258-268`。
- 端口：`src/Core/StormyNightRules.cs:307-337`；`src/Actors/World4Yeti.cs:50-132`；`src/Actors/WalkerComponent.cs:802-815`；`src/Actors/ZombieAttackRules.cs:29-44,74-76,105-137`；`src/Actors/ActorSimulation.cs:60-200,288-320,384-402,1050-1077,1198-1225`；`src/Level/LevelRuntime.cs:149-176,563-600`；`src/Level/LevelRuntime.Waves.cs:69-76,152,215,244,318,456`；`src/Level/LevelRuntime.Battle.cs:64-76`；`src/Level/LevelRuntime.Coins.cs:222-291`；`src/Level/ActorSceneBridge.cs:272-290`；`src/Level/LevelScene.cs:1558-1572,3961-3968,5475-5501`；`src/Data/StreetPreviewInterpreter.cs:73-113,211-214,268-345`；`src/Simulation/WaveReplayRules.cs:28-234`；`src/Simulation/WaveBudgetComposer.cs:220-230`；`src/Actors/World4Digger.cs:139-170`；`src/Presentation/Actors/PlantZombieActors.World4R150.cs:148-310`；`src/Presentation/Actors/PlantZombieActors.cs:1603-1608`；`src/Core/ScaryPotterRakeRules.cs:1-129`；`src/Level/LevelRuntime.ScaryPotter.cs:776-867`；`src/Level/LevelRuntime.Advance.cs:78-83,170-184`；`src/Level/LevelScene.ScaryPotter.cs:98-229`；`src/UI/Audio/AudioDirector.cs:1260-1266,1908-1974`；`src/Actors/FoleyCueTable.cs:181-182,219,226,236-237`。
- 资产：[P] `assets_local/generated/startup_slice/reanim/json/Zombie_yeti.json`（format.fps20/timeline105/animations/；`_ground` frames 15..48 前向继承→与 `actors.json` 34 项完全相等）；`images/particles/ZombieYetiHead.png`；`reanim/textures/reanim/Zombie_yeti_outerarm_hand.png`；`reanim/json/Rake.json`（8f/fps20）。
- 测试/probe：`tests/PVZGodotZP.Core.Tests/W4YetiReplayR160Tests.cs:40-398`；`tests/PVZGodotZP.Core.Tests/W4Level410R141Tests.cs:274-293`；`tests/PVZGodotZP.Core.Tests/ScaryPotterRakeRulesR141Tests.cs`；`src/Dev/R160World4YetiReplayProbe.cs`；`src/Dev/R161RakeProbe.cs:181-196,308-313`；`src/Dev/R159World4Level410Probe.cs:196-203,414-425`；`src/Dev/R151SplitStarDiggerProbe.cs`。
