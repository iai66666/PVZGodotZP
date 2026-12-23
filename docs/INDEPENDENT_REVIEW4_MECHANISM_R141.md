# W4 独立验证 #4 — 原版等价 / 机制 / 音频派（R141）

> Timeline：tree=tree-cfd2d76d909797a1；task=independent-review（本席 = 原版等价/机制/音频派，成员 w4-review4-mechanism）
> 项目：D:/all/项目/PVZGodotZP。审计快照 HEAD=d69c54f0d6b8e1070adf3c04b3d66e5009def203（round-3 修复提交，2026-12-24 02:07 +08:00）。
> 日期：2026-12-24（+08:00）。只读审计：未改 production/test、未 commit；只新增本报告。开始时 `git status --porcelain` 为空。
> 口径：[S] = work/pvz_research/_src/PvZ-Portable/src（d8be0dc，GOTY 口径）；[O] = EN 1.0.0.1051 直接证据（沿用项目已有，本席未反编译）；[P] = 本席实跑/复算（真窗日志或仓外 Core harness）。未标 [O] 的结论为 [S]-only。

## 0. 结论（先给 lead）

**FAIL（第四轮）**：第三轮点名的修复（R3-02/03、R3-V1/V2/V3、R3-D1、R3-D2、R161 宽屏探针）逐项复跑与源码复核均通过，R3-01 的谓词/无掉落也通过；但本席换“条件改完以后，原函数剩下的副作用还在不在”的角度，又确认 1 条**正常可达的原版不等价**（R4-01）和 1 条 R3-01 引入的**静态副作用回归**（R4-02，常规内容不可达），旁及 1 条既有 bobsled 机制缺口（R4-03）。F-08 / N-02 / mKilledYeti 快照 / Yeti 其它未接分支仍未关闭。

- **R4-01 [中][新，正常可达] `ApplyBurn` 的 `!mHasHead` 300-tick BURNED 分支整段没有实现（不是只有 Yeti）**。[S] `Zombie.cpp:8712-8730` 的 `... || IsFlying() || !mHasHead` 分支对无头僵尸（哪怕还没死）走 `SetAnimRate(0); PHASE_ZOMBIE_BURNED; mPhaseCounter=300; DropLoot();`，300 tick 后 `UpdateBurn`→`DieWithLoot`（4302-4309），**不抽 charred 动画的 RandRangeFloat(.9,1.1)**。端口 `ActorSimulation.ApplyBurn`（src/Actors/ActorSimulation.cs:736-797）只在 :762 处理 `actor.Flying`；无头僵尸落到 :770 `actor.ApplyBurn()` 的 charred 路径 → 立刻 `RemoveRequested`、`AshDeathStarted=true`、并在 :772 多抽一次共享 RNG。仓外 harness 实测：Z_01 health 70 且 HeadDropped（`IsDeadOrDying=false`，仍在 Walking）→ ApplyBurn 返回 True、rngChanged=True、当场移除；Yeti 也走 charred。Cherry/Jalapeno/Doom 的 127 能选中无头活僵尸，4-1..4-9 有这些卡 → 正常可触发，属 RNG + 动画 + 死亡时序差异。
- **R4-02 [低][R3-01 引入的副作用缺口；常规内容不可达] 新的“所有 backwards 离场 → DieNoLoot”少了源版 DieNoLoot 的 `StopZombieSound()` 与 `BobsledDie()`**。`ActorSimulation.DieNoLoot`（1066-1073）只做 `actor.DieWithLoot()` + Died；旧分支用的静态 `DieWithLoot`（1046-1061）曾在 :1051 停 Digger 音、:1054 杀 bobsled 全队。源 `DieNoLoot` 7426-7449 先 `StopZombieSound()`（Digger 停 FOLEY_DIGGER 7519-7522），再 `BobsledDie()`（7437-7440）。harness：Z_18 在 TUNNELING 被 MC 后从 X=800 走到 >850 离场，`songPlaying=True`、`stopCues=[]` → 循环 `foley_digger` 留着。**可达性**：端口 MC 只由 Hypno 被啃（`Charm` 997-1012）触发，TUNNELING 的 Digger 不吃植物 → 这条 Digger 音频泄漏正常玩法不可达；bobsled 队灭也因 R4-03 的既有反向移动缺口目前到不了 850。按“潜在但代码已回归”记账。
- **R4-03 [低][既有，旁及] MC bobsled-with-sled 仍向左走**：`BobsledComponent.MoveAndIce`（src/Actors/BobsledComponent.cs:136）与 `TickCrashing`（:249）无条件 `actor.X -= actor.Speed`；[S] `Zombie.cpp:4130,4147-4154` 这类 sled 也走 `IsWalkingBackwards()` → MC 应 `+=`。这也是 R4-02 bobsled 分支不可达的原因。未真窗复现；[S]-only。
- **仍开（本轮复测/复核）**：F-08 transition tick — 本轮新 tag 的 R159 真窗仍 `BattleTick0 wcd=200/200 belt=200 cards=0`（source 同 tick 应已 199）；N-02 Intro 暂停仍会 `MuteOnPauseFoley` 停 RAIN（以及 `foley_digger`）并暂停音乐（[S]-only，未动态复现）；`mKilledYeti` 仍不进 midlevel snapshot（源 SaveGame.cpp:1674）；Yeti 的 `MowDown` puff 分支仍按通用路径（4-10 不可达），`Zombologist` 仍只是内存 flag；无 30 波自然 E2E。

## 1. 本席实际跑了什么（全新 tag、runner 隔离 APPDATA）

| 项 | 命令/参数 | 实测结果 | 日志 |
|---|---|---|---|
| 基线 | `git rev-parse HEAD`; `git status --porcelain` | `d69c54f0d6b8e1070adf3c04b3d66e5009def203`；0 行 | 本会话 stdout |
| Build | `dotnet build PVZGodotZP.csproj --nologo -v q` | 成功：0 warning / 0 error，4.12s | 本会话 stdout |
| Core 全量 | `dotnet test tests/PVZGodotZP.Core.Tests/PVZGodotZP.Core.Tests.csproj --nologo -v q` | **已通过：失败 0 / 通过 1836 / 跳过 0**，12s，exit0 | 本会话 stdout |
| R151 4:3 / 16:9 | runner：`-Tag r4mech_r151_43`/`_169`，`R151SplitStarDiggerProbe.tscn`，800x600 / 1280x720 `-Wide`，`-NoBuild` | **60/0 × 两窗**，exit0 | runs/r4mech_r151_43/run.log:269；…_169/run.log:269 |
| R160 4:3 / 16:9 | `R160World4YetiReplayProbe.tscn` | **47/0 × 两窗**，exit0 | runs/r4mech_r160_43/run.log:852 等 |
| R161 4:3 / 16:9 | `R161RakeProbe.tscn` | **33/0 × 两窗**，exit0（R3-V4 修复后） | runs/r4mech_r161_43/run.log:327 等 |
| R162 4:3 / 16:9 | `R162OrdinaryRakeProbe.tscn` | **13/0 × 两窗**，exit0 | runs/r4mech_r162_43/run.log:354 等 |
| R146 4:3 / 16:9 | `R146VasebreakerProbe.tscn` | **54/0 × 两窗**，exit0 | runs/r4mech_r146_43/run.log:553 等 |
| R159 4:3 / 16:9 | `R159World4Level410Probe.tscn` | **57/0 × 两窗**，exit0 | runs/r4mech_r159_43/run.log:385 等 |
| 仓外 Core harness | tmp/mech4-harness（引用 src/Core bin 的 PVZGodotZP.Core.dll，NullActorHost） | N1–N7 实测（见 §3、§4） | runs/r4mech_harness.log |

- 12 次 runner 都以 `-Locale en -TimeoutSec 300 -NoBuild` 运行，均由 runner 建独立 APPDATA/LOCALAPPDATA/TEMP、新 appdata/<tag>；本席没有改用户真档或仓库；真实窗口行可见（如 800x600、wide 1280x720 visible=1066x600）。所有 runner 都带 `--mute`，所以音频结论不是“听到”的实测，而是 Cue/状态或源码。
- 本轮没跑：`--validate-data`、capability check、CoordinateGate/LevelIdGate、1-1 selftest、save golden、R122/R127/R132/R137 等其它旧 probe、4-10 整关 30 波 E2E。不代表它们通过。

### 1.1 本轮的“新方法”（相对制作自审与前三轮）

1. **以 d69c54f 的 diff 为入口逐函数 diff**：把每个改动条件与 [S] 原函数整段对照，专门问“原版这个函数还做了哪些不是这个条件的副作用？”——由此得到 R4-02（DieNoLoot 的 StopZombieSound/BobsledDie）。
2. **仓外 Core harness 直接调用** `ActorSimulation.ApplyBurn` / `Step` / `StartMindControlled`：不经过真窗/探针断言，直接打印组件状态、RNG 是否变化、`StopCues`/`SongPlaying`。这把“已通过 1836 项”的测试与“源版该分支根本不存在”分开。
3. **可达性反查**：逐关读 terrain/playableRows/allowedZombies，结合 `Charm` 的触发路径（必须被啃）与 4-10 传送带池，判断某个漏项到底能否被玩家自然触发（R4-01 可达；R4-02 的 Digger 音频泄漏/ bobsled 分支不可达）。
4. **换 tag 全套重跑**（12 次真窗）并在 R159 新日志里重新量 F-08 的 BattleTick0 状态，不引用旧轮日志。

## 2. 第三轮修复逐项复核（源码 → 实现 → 实测）

### 2.1 R3-01 反向离场 DieNoLoot — 谓词/无掉落 PASS；副作用见 R4-02

- [S] Zombie.cpp:4544-4550：`if (IsWalkingBackwards() && mPosX > 850.0f) { DieNoLoot(); return; }`，无 ZombieType 条件；5081-5109 的 IsWalkingBackwards 首行 `if (mMindControlled) return true;`。
- 端口 src/Actors/ActorSimulation.cs:390-398：谓词内已改为无条件 `DieNoLoot(actor, host)`；`DieNoLoot` 1066-1073 不调 RequestZombieLoot → 无 DropLoot RNG / 无 mKilledYeti / 无钻石。
- 实测 [P]：harness N4，Z_01 在 X=843 被 StartMindControlled 后走到 850.1 离场：`alive=False remove=True lootReqDelta=0 rngChanged=False`。R160 双窗也仍通过 running Yeti 越界无钻石/KilledYeti 断言（run.log）。**谓词修复关闭。**

### 2.2 R3-02 Yeti MC 方向 / Digger — PASS

- [S] Zombie.cpp:5083-5084（MC 首行）、4147-4154（方向 += aSpeed）；Zombie.cpp:5108（Yeti running）。
- 端口 src/Actors/WalkerComponent.cs:352、913-916 两处方向都改成 `ZombieAttackRules.IsWalkingBackwards(actor) ? -1f : 1f`，不再是 `WalkReverse ^ MindControlled`；World4BloverBalloon.MoveFlying 与 World4Pogo direction 也同一谓词（这两类无 Digger/Yeti 组合）。
- 实测 [P]：harness N6：running Yeti state=91，非 MC dx=+0.697/1tick，MC 后 dx=+0.148（StartMindControlled 的 Speed=.17）两段都向右，`backwards=True walkReverse=True`。R160 run.log:611 真窗 MC running Yeti x 300.697→301.437、镜像 -1/+90 仍在；R151 的 WALKING Digger 方向测试仍 60/0。**关闭。**

### 2.3 R3-03 Digger TUNNELING dying 保留隧道粒子 + dying mHasObject — PASS

- [S] Zombie.cpp:5094-5103（Digger DYING/BURNED/MOWERED 返回 mHasObject）；7429/8035 AttachmentDie 在 DieNoLoot；4347-4399 AttachmentUpdateAndMove 在 dying 更新里仍执行；PlayDeathAnim 不杀普通 attachment。
- 端口 World4Digger.cs:154-173：`HasAttachedTunnelParticle` 不再要求 IsAlive（只要 Digger、!IsPreview、!RemoveRequested、State==32）；IsWalkingBackwards 增加 `HasObject && Phase is Dying or Dead`。presentation 每个 100Hz tick 在 clip-only return 之前跑 UpdateDiggerTunnelAttachment（既有）。
- 实测 [P]：R151 run.log:263 真窗：TUNNELING lethal → `phase=Dying alive=False state=32 remove=False attached=True walkingBackwards=True node=visible center=(529.323,490)` = X+60,Y+100；:267 死亡时间线走完（guard 321）→ RemoveRequested、attachedAfter=null、visibleTunnel=0。harness N5 同：Dying 保留 attached，322 ticks 后 remove=true attached=false。**关闭。**

### 2.4 R3-V1/V2/V3 Digger shadow / rising clip / mirror — PASS（[P] 真窗）

- [S] DrawShadow 9383-9384/9452-9462/9559：Digger `aShadowOffsetY+=5; aShadowOffsetX+=17`（backwards +14）；VisualRoot (15,-8) → actor-local (2,105)/( -1,105) → world (X+17,Y+97)/(X+14,Y+97)。取源数据与端口计算：Z_18 shadow 已改 2/-1/105（actors.json），`GroundShadowWorldX(actorX,false)=X+17`、`=X+14` backwards。R151 run.log:200 STUNNED 影子 (23.5,487)=X+14,Y+97；:226 WALKING 同。
- [S] GetDrawPos 6135-6146：RISING/RISE_WITHOUT_AXE 时 mBodyY=-mAltitude；`if (mPhaseCounter > 20) mClipHeight = -mAltitude; else CLIP_HEIGHT_OFF`。端口 PlantZombieActors.cs:1890-1906 在 ApplyVisualState 新增 Digger rising clip，StateTimer>20 才设，State.IsAlive 门（Dying 后清）。R151 run.log:186 pc130 alt-120 → ClipBottomLocal=1；:196 pc30 alt20 → 141；:197 pc20 → null；:201 STUNNED clip null。
- [S] UpdateReanim 5333-5368：anOpposite=IsWalkingBackwards()，非 dancer 直接镜像 +90*mScale。端口 PlantZombieActors.cs:2731-2750 改为 `isDancer ? (dancingIn ^ MindControlled) : IsWalkingBackwards(State)`。R151 run.log:177/187/201/227：TUNNELING scale=+1,posX=15 → RISING/STUNNED/WALKING scale=-1,posX=105；R160 run.log:514 running Yeti 同样 -1/105。
- **关闭**（唯一残余：源版 aRenderOffset=7 的行内压缩、Zombie_surprise 世界坐标近似，均见前报告，本轮未变）。

### 2.5 R3-D1 mSawYeti 重启一次性携带 — 主链 PASS

- [S] LawnApp.cpp:1000-1008（FinishRestartConfirmDialog：`mSawYeti = mBoard->mKilledYeti`）、NewOptionsDialog.cpp:374-381 同；Board.cpp:1222 PickZombieWaves 先读 `!mSawYeti`（728-734 只在 aWave==mNumWaves/2 且 !mSawYeti 加 YETI），1227 才 `mSawYeti=false`；LawnApp.cpp:1168 是进程初始清零，不是每次 PreNewGame。
- 端口 LevelScene.cs:475-482（_Ready 仅在 pendingLevelId==队列 level 时消费）、1217-1224（作为 ctor 参数 sawYeti）、5664-5706（RestartLevel→QueueRestartCarryForNextBoard 读 KilledYeti，所有 RestartLevel 调用点都走它）；LevelRuntime.cs:166-177 → WaveReplayRules.cs:157-164 `sawYeti==true` 直接返回 30 波 replay schedule（不加强制 YETI，15 波预算保持 21、introduced=-1）。LevelScene.cs:343-346 的两个 static 仅进程内。
- 实测 [P]：R160 双窗 run.log:612 前置 KilledYeti=true/w15 Yeti=1；:694 重启后 `waves=30 saw=True suppressed=True introduced=-1 w15spend=21 yetiWaves=[] killed=False`；:695 preview 18/18、Z_20=0、ducky=1；:763 再重启（本 board 没杀 Yeti）carry=false；:848 下一 board `saw=False yetiWaves=[15] z20=1`。**主链关闭。** 但 KilledYeti 仍不存 midlevel 快照（§4.3）。

### 2.6 R3-D2 RAKE stage0 / 普通关 / charge / 行权 / R161 宽屏 — PASS（源码 + [P]）

- [S] CutScene.cpp:594-612 `mPlacedLawnItems` 一次性 → InitLawnMowers/AddFlowerPots/PlaceRake；:865-869 对 FinalBoss/ScaryPotter/WallnutBowling 在 StartLevelIntro 立即 PlaceLawnItems；:1384-1387 无 chooser 第一个 Update 也调；:1224-1228 有 chooser 在 `aTimePanLeftStart=4500+mCrazyDaveTime`（:1081）调。Board.cpp:1564-1614（无 charge 早退；ScaryPotter 用 pot 拉左列，否则 StageHasZombieWalkInFromRight 8744-8758 且非 BEGHOULED 等；行=0..MAX 中 aRow!=5 且 mPlantRow==NORMAL 等权 Pick，再扣 charge、ATTRACTING）。[S] PickRowForNewZombie 2574-2583：GetRake 首个活 rake、ATTRACTING 且 RowCanHaveZombieType → WAITING + PvzpUpdateSmoothArrayPick(rakeRow)，**不抽 RNG**；PvzpCommon.cpp:230-243 逐句平滑更新。
- 端口 LevelRuntime.cs:320-327 `if (!ChooserEnabled) EnsureCutSceneRakePlaced()`；Advance.cs:149-154 chooser pan-left（4500+_daveShiftTicks），:266-272 ConfirmChooser 无 pan-left 兜底；ScaryPotter.cs:780-785 一次性 guard、:800-851 RakeNormalPlantRows/PlaceRake、:857-873 TryTakeRakeAttractedRow、Waves.cs:258-318 主/fallback 都先问 rake；WaveRowPicker.cs:193-206 PickByRakeAttraction 只动 last/second、不画 RNG。
- 行权：RakeNormalPlantRows 用 row<5/<Plan.Rows、IsWaterRow 排除、first-time Adventure 用 Plan.PlayableRows 复刻 Board.cpp:1024-1038 的 1-1/1-2/1-3 dirt 排除；核对 50 关 terrain：day5/night5/pool6/fog6 均与源 mPlantRow 表一致（1-1 [2]、1-2/1-3 [1,2,3]、pool/fog 排除 2,3 与 row5 → 0,1,4）。StageHas... 端口仅排除 WhackAZombie/ScaryPotter（其余来源模式未 port）。**代码级 PASS。**
- 实测 [P]：R146 双窗 54/0，run.log:69 `grid=(5,4) chargesLeft=2 ... tick=0 phase=Intro`（stage0 自然放置，无 step），:93 断言 stage0 pots 15/charges 2/used1；:208 stage1 2702 `grid=(4,3) tick=565`；:295 stage2 2801 `grid=(3,3) tick=927`（三阶段 3→2→1→0）。R161 双窗 33/0（R3-V4 已修，16:9 现 green；run.log:327）。R162 双窗 13/0：1-1 boot（2 unlocks/无 chooser）`rake placed grid=(7,2) chargesLeft=0 ... tick=0 phase=Intro`（4:3 日志:61/80），profile RAKE 1→0，view Rake/anim_all 8f 在 (620,280) z=19（日志:82）；RNG oracle 仅多 NextBelow(1) 一次且 state hash 与 baseline.NextBelow(1) 相等（日志:149）；自然第一波 `ATTRACTING->WAITING pulls zombie row=2 wave=1 tick=1600`，zombies=[Z_01@row2]；4-1 chooser all unlocks：Let's Rock 后不立刻放，pan-left `placedTimeline=7000` (phase=LawnLay) 放一次，到 Battle=12280 仍 1 把、charge0/used1。**关闭（其未验项见 §5）。**

## 3. 新发现（file:line → 源证据 → 复现 → 影响 → 方向）

### 3.1 R4-01 [中][新，正常可达] ApplyBurn 的 !mHasHead（以及 Yeti）300-tick BURNED 分支未实现

- **源 [S]** `Zombie.cpp:8712-8730`：第一个分支（8694-8711）对 DYING 等 phase 与 mInPool 立即 DieWithLoot；**否则** `if (mZombieType == ZOMBIE_BUNGEE || mZombieType == ZOMBIE_YETI || Zombie::IsZombotany(...) || IsBobsledTeamWithSled() || IsFlying() || !mHasHead)` → `SetAnimRate(0); mZombiePhase = PHASE_ZOMBIE_BURNED; mPhaseCounter = 300; mJustGotShotCounter = 0; DropLoot(); ...`。之后 UpdateActions→UpdateBurn（4302-4309）`mPhaseCounter--; if ==0 DieWithLoot()`。无 RandRangeFloat(.9,1.1)。`DropHead`（3514-3525）只置 `mHasHead=false`，`IsDeadOrDying`（9624-9631）不含它 —— 无头僵尸在被烧前仍可是 Walking/alive。
- **端口**：ActorSimulation.cs:736-797：仅 :762 `if (actor.Flying)` → BeginFlyingBalloonBurn；否则 :770 `if (!actor.ApplyBurn())`（ActorInstance.cs:1055-1072 的 charred immediate 路径：`AshDeathStarted=true; Health=0; Phase=Dead; RemoveRequested=true`）；:772 随后抽 `profile.RateMin + NextFloatRange(RateMax-RateMin)`；:783-795 报 AshDeath/Died。无 `HeadDropped`、无 `Definition.Yeti` 的 BURNED 状态。`ApplyBurnDiesImmediately`（:805-809）也不含它们。
- **证据文档自己也写了**：docs/WORLD4_EVIDENCE_RESOLUTION.md:491 明确 `... || IsFlying() || !mHasHead` 分支 → “不是 Charred 动画 … PHASE_ZOMBIE_BURNED … 300 tick”；但实现从未加（此前独立席只把它作为 Yeti residual 提过，没发现 !mHasHead 的通用可达路径）。
- **复现 [P]**（runs/r4mech_harness.log，N1/N2/N3）：
  - `N1 before burn: health=70 headDropped=True alive=True phase=Walking max=270`
  - `N1 ApplyBurn returned=True health=0 alive=False removeRequested=True ashDeathStarted=True phase=Dead rngChanged=True`
  - N2 对照（未掉头 Z_01）同为 charred/rngChanged=True（源分支一致，正常）。
  - `N3 Yeti: ApplyBurn returned=True health=0 removeRequested=True ashDeathStarted=True rngChanged=True`
- **影响（可达）**：4-1..4-9 的种子池含 Cherry Bomb / Jalapeno / Doom-shroom 等，这些走 Board::KillAllZombiesInRadius(...,theBurn=true,flags=127) → ApplyBurn（[S] Board.cpp:9390-9393、Plant.cpp:4227-4240）。玩家先用豌豆/寒冰等把一只僵尸打到 <1/3（无头）再用灰烬，源版：该僵尸站着不动 300 tick（SetAnimRate 0，无 charred reanim），3s 后 DieWithLoot，且**不消耗**那一次随机；端口：立刻换成 Zombie_charred 动画并消失，**多抽一次 RandRangeFloat(0.9..1.1)** → 从这一 tick 起后续所有出怪行/速度/掉币的 shared RNG 与原版分叉。还有死亡时机（0 tick vs 300）与 visible 状态差。W4 的 4-10 无火源，但 4-1..4-9 正常。
- **方向**：在 ActorSimulation.ApplyBurn 的 Flying 分支同样处理 `actor.HeadDropped || actor.Definition.Yeti is not null`（兄弟的 Bungee/Zombotany 未 port 可注明）：进入一个 300 tick 倒计时状态（SetAnimRate(0)-等价、DropLoot/RequestZombieLoot），倒计时到 0 才 DieWithLoot；**不抽 rate RNG、不报 AshDeath**；补 Core/真窗（无头 Z_01 + 火焰；Yeti×火只作核心测试，因 4-10 无火）。也可把“仅当 !HeadDropped 且非 Yeti 才 charred”写进现有 ActorInstance.ApplyBurn。

### 3.2 R4-02 [低][R3-01 回归，常规内容不可达] DieNoLoot 少了 StopZombieSound / BobsledDie

- 源 [S] Zombie.cpp:7426-7449 的开头是 `StopZombieSound(); AttachmentDie(...); ... mDead=true; TrySpawnLevelAward(); if (ZOMBIE_BOBSLED) BobsledDie(); ...`。`StopZombieSound` 7484-7524：dancer 组 FOLEY_DANCER、`mPlayingSong` 的 JACK_IN_THE_BOX→FOLEY_JACKINTHEBOX / DIGGER→FOLEY_DIGGER（:7519-7522）。
- 端口旧版（476aaa1，见 d69c54f diff 的 390-402 段）：非 Yeti 的 backwards 离场走静态 `DieWithLoot`（ActorSimulation.cs:1046-1061）；它 :1051 调 `DiggerComponent.StopSoundIfPlaying`、:1054 `KillBobsledTeamNoLoot`。d69c54f 改成所有 backwards 都走 `DieNoLoot`（:1066-1073），而 DieNoLoot 只 `actor.DieWithLoot(); Report Died;` —— 没有 StopSound、没有 KillBobsledTeamNoLoot。`ActorInstance.DieWithLoot`（1087-1105）也不碰组件音。
- 复现 [P]（harness N7）：`Z_18 x=800 TUNNELING spawn songPlaying=True cues=[foley_digger]` → `StartMindControlled` → 295 steps → `alive=False x=850.14 songPlaying=True cues=[foley_digger,mindcontrolled] stopCues=[]`。即 DieNoLoot 后循环 foley_digger 仍在播（再无组件能停它）。
- **可达性**：本席读 `Charm`（ActorSimulation.cs:997-1012；“Called by WalkerComponent at the eat-reanim timed event”，:993-995）与 `StartMindControlled` 的调用点：端口 MC 仅由 Hypno-shroom 被啃触发；TUNNELING Digger 不吃植物且 `EnterRising` 已 StopSound。所以“MC TUNNELING Digger 离场”目前只能如上 harness 直接 StartMindControlled 制造，正常内容不可达。`BobsledDie` 分支同样因为 R4-03（MC sled 在端口仍向左）到不了 X>850，亦不可达。**把这条当代码回归/下一轮风险，不称用户可触发**。
- **方向**：让 `DieNoLoot` 与源一样先 `StopZombieSound`-等价（至少 Digger StopSoundIfPlaying + Jack StopSongIfPlaying + dancer foley），再 `KillBobsledTeamNoLoot`（无 DropLoot）；补 MC Digger/Jack/Bobsled 的 Core 用例。注意不要顺手改成 RequestZombieLoot。

### 3.3 R4-03 [低][既有，旁及，未真窗] MC bobsled-with-sled 仍向左

- [S] Zombie.cpp:4129-4133 这类 sled 使用 `mVelX`；:4147-4154 `if (IsWalkingBackwards() ...) mPosX += aSpeed; else -=`；IsWalkingBackwards 首行 MC=true。
- 端口 src/Actors/BobsledComponent.cs:133-147 `MoveAndIce`（:136）与 :242-253 `TickCrashing`（:249）都是 `actor.X -= actor.Speed`，从不看 MindControlled/IsWalkingBackwards；Tick 的 Sliding/Boarding/Crashing 全走这两条。未见其它路径。故被 Hypno 魅惑的 bobsled 仍往左走（源向右）。这也使得 R4-02 的 BobsledDie 缺口和任何 MC sled 离场都不可达。
- **影响**：3-8 等 bobsled 关 × Hypno 的互动；若 Hypno 无法被 bobsled 吃（未核）则同样 latent。**未真窗**；建议做一条 MC bobsled 的 Core/真窗探针后一起修。**本轮不以此单独阻断。**

## 4. 仍未关闭（本轮复核/复测）

### 4.1 F-08：transition tick 的 UpdateGame/waves/conveyor 仍晚 1 tick

- 源 Board.cpp:5729 `mCutScene->Update()`（StartPlaying 把 scene 置 PLAYING）之后，同一次 Board::Update 继续到 :5811-5815 `UpdateGridItems(); UpdateGame(); UpdateFog(); mChallenge->Update();`（UpdateGameObjects 先跑，再 mMainCounter++ → UpdateSunSpawning → UpdateZombieSpawning，countdown--；conveyor 在 Challenge::Update 内）。
- 端口 LevelRuntime.Advance.cs:176-189 仍自注“first UpdateBattle is BattleTick1”：`ranBattleStep` 在 switch 前为 false，ReadySetPlant 的 `StartBattle()`（:135-136）之后不会回头跑 UpdateBattle；只额外跑天气块。真窗：runs/r4mech_r159_43/run.log:232、257：`BattleTick0 ... state=Flash1/399 wcd=200/200 cards=0 belt=200`；:282 tick100 才 belt100；两窗相同。**未修**（影响首波倒计时/首张 conveyor 卡/首 tick sun/ice/fog/progress 整体 1 tick 平移）。

### 4.2 N-02：Intro 暂停会静音 RAIN / foley_digger（并暂停 music），源在 Intro 不调 GamePause/GameMusicPause

- 源 Board.cpp:4676-4697 `if (!thePause || mApp->mGameScene != SCENES::LEVEL_INTRO) { GamePause; GameMusicPause; }`。
- 端口 LevelScene.cs:3979-3985（Intro 且 DaveCanPause 时 ESC SetPaused(true,false)）、:5492-5516（SetPaused 放行 Intro、`GetTree().Paused=true`）；AudioDirector.cs:1024 ProcessMode=Always、:1041-1043 _Process→`SyncTreePause()`、:1260-1266 SyncTreePause → PauseMusic + SyncFoleyPauseState、:1908-1928 / :1938-1957 MuteOnPauseFoley 对 `FoleyCueTable.IsMuteOnPauseType`（FoleyCueTable.cs:197 foley_digger、:222-225 RAIN 49 flags 0x05、:302-306）Stop。4-10 Intro 有 Dave（R159 log:231 “Intro(Dave+2500)”），DaveCanPause（LevelRuntime.Dave.cs:189-191）可达 → RAIN 被停；恢复时 ResumeOnPauseFoley 重播。**本席只做静态 [S]+端口核对，未写新探针（与上轮同）。**

### 4.3 mKilledYeti 仍不进 midlevel snapshot

- 源 SaveGame.cpp:1674 `BOARD_FIELD_KILLED_YETI -> SyncBool(theBoard->mKilledYeti)`（是存档字段）。
- 端口 Core/Level/LevelMidlevelSnapshot.cs:87-140 的字段表没有 killedYeti（只有 ScaryPotterRake* 等）；LevelRuntime.Midlevel.cs:56-101 的 TryCapture 不写、ReplayMidlevelSnapshot 的恢复校验也不含。后果：4-10 重玩波 15 杀掉 Yeti（KilledYeti=true）→ 中途存档/退出重进（snapshot）→ 再在暂停菜单 Restart：`_runtime.KilledYeti` 为 false（`QueueRestartCarryForNextBoard`，LevelScene.cs:5672-5680）→ 下一个 board 的 mSawYeti=false → 波 15 的 Yeti 又回来；源版会抑制。本席只做源码核对，未做 save/resume 真窗。

### 4.4 其它已知 Yeti/音频残项（本轮未变）

- `ApplyBurn` 的 Yeti 300-tick 分支（并入 R4-01 修复；4-10 无火源不可达）。
- `MowDown` 的 Yeti puff 分支（源 Zombie.cpp:8597 → smoke/puff + DropHead/DropArm）仍走通用 MowDown；4-10 普通流程不可达（前轮 harness 算过跑不到 mower attack rect；本轮未重算）。
- `Zombologist` 仅内存 flag/log，未持久化；无成就 UI；未跑 30 波自然 E2E / 4-10 通关→5-1 路由。
- Digger aRenderOffset=7 的源行级（row*10000+…）顺序仍是全项目压缩的 row*10+1 近似；Zombie_surprise 仍是世界坐标 OneShotReanim；DIGGER_TUNNEL 的逐像素 mask 未核（上轮记录，本轮未变）。
- 音频时序旁及：源 `DieNoLoot` 只在死亡 fade 末（Zombie.cpp:4387-4393 或立即 DieWithLoot）执行 StopZombieSound；端口 StepDeath 在 Dying 第一个 Step 就停 digger/jack 音（ActorSimulation.cs:418-420）。所以即使正常死亡（非离场），“TUNNELING 被打死”的 digger 隧道循环音在源里还会随 100-tick fade 继续，端口立刻停。既有 [S]-only 差异，未动态核。

## 5. 未验 / 限制（不得算 PASS）

- 未重做 [O] 反编译：以上按项目既有 [S] 口径；R4-01 的 !mHasHead 分支、R4-02 的 StopZombieSound/BobsledDie、R4-03 的 MC sled 方向都未核 1.0.0.1051 二进制（[O] UNVERIFIED）。
- 未真窗动态复现 R4-01/R4-02/R4-03 的实际 UI 命中/存档；R4-01 的 Core harness 用 `ApplyDamage(200)` 造成 HeadDropped 后直接 ApplyBurn，未经过 Cherry 的真实 AreaDamage。N-02 同前两轮 [S]-only。
- 仍未做 4-10 完整 30 波自然 E2E、4-10 通关奖励→5-1、midlevel 存档恢复；未逐项 Yeti×植物真窗（Cactus/Starfruit/SplitPea 只做了共享 body-span 静态核对；Magnet 的 IsEligibleTarget 排除 Yeti；Hypno 不在 4-10 池）。
- 未听音（runner 全带 --mute）；音频结论只是 Cue/状态/源码。未跑 validate/gates/selftest/save golden/R122/R127/R132/R137/R116/R140 等其它旧 probe；不代表它们通过。未验 RAKE 在普通关的完整 hit→1800→200 tick→DIE 真窗（R162 只到 ATTRACTING→WAITING；4-5 的 R161 已跑完整路径）。
- RAKE 的新代码仍有作者自述的未验：被铲/被吃、普通关 save/resume 真窗、AdventureFinished 1-1/1-2/1-3 无 dirt 限制的 replay 行位、chooser 各关 pan-left 个体时序。本轮只核了 4-1（all unlocks）与 1-1。

## 6. 证据索引

- 本轮新日志（均在 D:/all/项目/DSH工作区/）：`runs/r4mech_r151_{43,169}/run.log`、`r4mech_r160_{43,169}`、`r4mech_r161_{43,169}`、`r4mech_r162_{43,169}`、`r4mech_r146_{43,169}`、`r4mech_r159_{43,169}`、`runs/r4mech_harness.log`；仓外 `tmp/mech4-harness/{Program.cs,mech4-harness.csproj}`。
- 源 [S]：`Zombie.cpp:3514-3525,4302-4309,4387-4393,4544-4550,5081-5109,5333-5368,6135-6146,7426-7449,7484-7524,8305-8323,8712-8730,9383-9396,9452-9463,9559,9624-9631`；`Board.cpp:576,589-598,600-797,1024-1038,1222-1228,1564-1614,2574-2623,4676-4697,5729-5815,8744-8758,9390-9393`；`CutScene.cpp:594-612,865-869,1081,1224-1228,1384-1387`；`LawnApp.cpp:1000-1008,1168,2456-2459`；`Lawn/Widget/NewOptionsDialog.cpp:374-381`；`Lawn/System/SaveGame.cpp:1674`；`Plant.cpp:4227-4257`；`PvzpLib/PvzpCommon.cpp:126-151,197-243`。
- 端口：`src/Actors/ActorSimulation.cs:390-398,736-797,805-809,1046-1073,1204-1221`；`ActorInstance.cs:1055-1072,1087-1105`；`World4Digger.cs:154-173,372-385`；`WalkerComponent.cs:349-353,909-920`；`BobsledComponent.cs:133-147,242-253`；`ActorDefinitions.cs:509-523`；`PlantZombieActors.cs:1890-1906,2731-2750`；`LevelRuntime.ScaryPotter.cs:776-873,894-942`；`LevelRuntime.Waves.cs:258-318`；`LevelRuntime.Advance.cs:78-82,149-154,176-189,266-272`；`LevelRuntime.cs:320-327`；`LevelRuntime.GraveRise.cs:249-256`；`LevelScene.cs:475-482,1217-1224,3979-3985,5492-5516,5664-5706`；`WaveRowPicker.cs:188-207`；`WaveReplayRules.cs:157-164`；`Core/Level/LevelMidlevelSnapshot.cs:87-140`；`LevelRuntime.Midlevel.cs:56-101,330-351`；`UI/Audio/AudioDirector.cs:1041-1043,1260-1266,1908-1928,1938-1957`；`Actors/FoleyCueTable.cs:197,222-225,302-306`；`Data/GameData/actors.json Z_18 shadow（2/-1/105）`。
- 原报告/文档：`docs/INDEPENDENT_REVIEW_MECHANISM_R141.md`、`…2…`、`…3…`（含 R3-01..05）；`docs/WORLD4_EVIDENCE_RESOLUTION.md:486-510`；`docs/W4_YETI_REPLAY_R160.md`；`docs/DIGGER_YETI_REVIEW3_R153.md`；`docs/VASEBREAKER_R141.md:72-107`。
- 本轮未新增/修改 production/test；本席唯一新增文件为本报告（审计期间另有并行席新增 docs/INDEPENDENT_REVIEW4_VISUAL_R141.md，与机制席无关）。
