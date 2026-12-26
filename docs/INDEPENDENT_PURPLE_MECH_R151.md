# W5 紫卡机制独立验收 — R151（机制席）

> 验收基线：`043f4e3db31102b052e2456a73dfd659f79cda94`（R150 gap closure）。只读独立验收；未改产品代码、测试、数据或脚本，未 commit；本文件是唯一新增仓库文件。
> 证据目录（本席独立运行）：`D:\all\项目\DSH工作区\work\w5-research\r151-purple-mech\`。
> 引用约定：`src/...`、`tests/...` 为本仓路径；`PvZ-Portable/...` 指 `D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable`（下文 `Plant.cpp`/`Board.cpp`/`Projectile.cpp`/`Zombie.cpp`/`Reanimator.cpp` 均在该目录 `src/Lawn` 或 `src/PvzpLib` 下）。

## 0. 结论（机制席意见）

**不能按 R146..R150 的作者报告直接签收。** 门禁确实全绿：Build 0 error、Core 2060/2060、validate-data exit0，且我独立重跑了 11 个 800/1280 探针，作者的 SUMMARY 全部复现。
但逐条对 PvZ-Portable 源码后发现：有 4 类已坐实的机制偏差和一个明确假绿；它们被现有 Probes/Core 断言以**错误的源语义**钉成了 PASS，属于“假绿”，不只是未覆盖：

| ID | 判定 | 已确认问题 |
|---|---|---|
| F-01 | **FAIL** | `ShouldTriggerTimedEvent(x)` 的 x 是 **归一化动画进度 0..1**，不是秒/100Hz tick。Cob 的 `shoop`/`cob_launch`、GoldMagnet 的 0.4 吸币事件、0.5 `AboutToSuck`、Imitater 的 0.8 粒子全部按“x×100 tick”实现，早了 2~4 倍。 |
| F-02 | **FAIL** | Spikerock 的 `SpikeRockTakeDamage` 每次被车/巨人触发都会**无条件重启** `SpikeweedAttack`（countdown=100、AttackCount++）；源 `SpikeweedAttack()` 仅在非 ATTACKING 时重启，车内命中永远发生在 ATTACKING，不会重置。Core 测试 `World3SpikeweedR117Tests.cs:444-462` 把错误行为钉死。 |
| F-03 | **FAIL** | `Z_23 CATAPULT_ZOMBIE` 缺 `spikeReaction`（`actors.json` 只有 Z_13 有，11470）；源 `Plant::DoRowAreaDamage` 对 ZAMBONI **和 CATAPULT** 都给 1800 并触发 Spikerock 自伤。当前 Catapult 只会受普通 20、也不触发地刺王 -50。 |
| F-04 | **FAIL** | Imitater “重选上次卡牌”只保存/恢复 seed id 列表；`BeginChooserReselect → ChooserPickSeed` 遇到无 `ImitaterTargetId` 的 IMITATER 会在 guard 处静默 return（不选 target、不入 bank）。R150 自报的“重选未实现”不是边缘缺，而是可复现遗漏。 |
| F-05 | **FAIL** | Imitater 200t 临时模板的占位分类没有按 target：源 `Board::GetPlantsOnLawn` 2189-2192 把 `mSeedType==IMITATER && mImitaterType!=NONE` 的植物按其 target 判 under/pumpkin/normal；本仓 P49 模板只有 P49 自身 definition，无 target 分类/南瓜壳行为。 |
| F-06 | **FAIL** | Cob READY 闪色的相位/幅度与源 `GetFlashingColor` 不同：源 age 0/37/74 亮度 255/55/255（0.216..1.0），本仓 phase 0/37/74 为 0.55/1.0/0.55，且作用到整个 player 而不是 `CobCannon_cob` 单 track。R150 的 `colors.Count>=3` 探针只证明“会变色”，不能证明还原。 |
| F-07 | **FAIL（漏项）** | COBBIG 的 `KillAllZombiesInRadius` 还销毁范围内 ladder grid item（Board.cpp:9404-9417）；本仓 COB 爆炸分支只做 burn/粒子，没有处理梯子。爆炸几何还固定 115 高、top=0，未用各僵尸真实 `mZombieRect`。 |
| F-08 | **FAIL（假绿）** | `R146P1Probe` 不解析 `--width`，且 `RunAsync` 无条件 `Widescreen16x9=false` + `WindowSetSize(800,600)`（`src/Dev/R146P1Probe.cs:29,42`）。我传 `--width=1280` 那次 SUMMARY 仍 12/0，但 PNG 实测 **800×600**；R150 报告里 “R146P1Probe 含 burst 1280 12/0” 不是 1280 验收。 |
| F-09 | **FAIL（泛化）/未验证** | Gloom/COBIG 的几何与筛选使用固定 115 高、`BodyTopOffset` 只平移 top；源用各僵尸真实 `GetZombieRect`（Garg `(-17,-38,125,154)`、Zamboni/Catapult `(0,-13,153,140)` 等，Zombie.cpp:425/468/485）。另外源 DoRowAreaDamage 有 `mOnHighGround == IsOnHighGround()` 且 Boss 的 rowDeviation 归零（Plant.cpp:683-692）；本仓 `GloomAreaDamageFilter` / COB 循环都没有这两个判断。 |

下面给出可复核证据、逐株判定和未覆盖项。

## 1. 门禁与独立复跑（全为我本次输出）

| 门禁 | 结果 | 证据 |
|---|---|---|
| `dotnet build PVZGodotZP.sln -c Debug` | exit0，**0 error**（283 warning） | `r151-purple-mech/build.log` |
| Core 全量 `dotnet test ... --no-build` | exit0，**测试总数 2060 / 通过 2060**（19.9s） | `r151-purple-mech/core-full.log` |
| `--validate-data`（Godot headless） | exit0，`LEVELS OK levels=50 plants=49 ... actors=82 ... projectiles=16 ... cards=50 crossIssues=0` | `r151-purple-mech/validate.log` |
| 独立探针（隔离 APPDATA/设置/Profile） | 11 次全部 exit0、0 exception；SUMMARY 如下 | `r151-purple-mech/*.log` |

独立探针复跑结果（按原 scene、原 out 隔离；源码未改）：

| 探针 | SUMMARY 原文 | PNG 视口实测 |
|---|---|---|
| R146P1 800 | `R146P SUMMARY pass=12 fail=0` | 800×600 |
| R146P1 “1280” | `pass=12 fail=0` | **800×600（不是 1280）** |
| R147P2 800 / 1280 | 13/0，13/0 | 1280 张为 1280×720 |
| R147Spikerock 1280 | `R147SR SUMMARY pass=5 fail=0` | 1280×720（探针硬编码 1280） |
| R148Cob 800 / 1280 | 20/0，20/0 | 1280 张为 1280×720 |
| R149Imitater 800 / 1280 | 14/0，14/0 | 1280 张为 1280×720 |
| R150Gap 800 / 1280 | 7/0，7/0 | 1280 张为 1280×720 |

复跑方法：`r151-purple-mech/run-probes.ps1`（800/1280；每次新隔离 appdata/temp；窗口化 console exe；`--scene=res://src/Dev/... --out=... [--width=...]`）。我**没有**跑 LevelScene selftest / golden（本席任务只要求 build/Core/validate + 上述探针）。

## 2. F-01：把归一化事件当秒/当 tick（跨 P48/P46/P49，最严重的系统性偏差）

源实现（不是我推断）：`PvZ-Portable/src/PvzpLib/Reanimator.cpp:433-434`

```cpp
mLastFrameTime = mAnimTime;
mAnimTime += SECONDS_PER_UPDATE * mAnimRate / mFrameCount;
```

`Reanimation::ShouldTriggerTimedEvent(float theEventTime)`（同文件 1324-1334）断言 `0<=theEventTime<=1`，比较区间是 `[mLastFrameTime, mAnimTime)`，即 **mAnimTime（0..1 归一化进度）**，不是秒。`mAnimTime` 在 ONCE_AND_HOLD 到 1 时止（437-463）。
源调用与按 `mAnimTime=Σ0.01*fps/frames` 首次越过阈值的 tick：

| 源调用 | 动画/参数 | 源阈值首次到达≈tick | 本仓实现 | 本仓结果 | 判定 |
|---|---|---|---|---|---|
| `Plant.cpp:2288` GoldMagnet `ShouldTriggerTimedEvent(0.4f)` | `anim_attract` 31f@12fps（2.583s） | **104** | `src/Actors/GoldMagnetComponent.cs:56,203-210` + `actors.json:5411 timedEventTicks:40` | 第 40 tick 触发；我的复跑 p2-800 明确打印 `fired=True elapsed=40`，随后 `items=20,18,19` | **FAIL** |
| `Plant.cpp:2228` GoldMagnet `mAnimTime < 0.5f`（AboutToSuck 窗口，其他 GoldMagnet 抑制判定） | 同上 | mAnimTime<0.5 约 **1..129 tick** | `GoldMagnetComponent.cs:71` `_suckTicksElapsed < 50` | 只抑制 50 tick | **FAIL** |
| `Plant.cpp:1682` Cob `ShouldTriggerTimedEvent(0.5f)` → `FOLEY_SHOOP` | `anim_charge` 15f@12fps（1.25s） | **63** | `CobCannonComponent.cs:41,94-98` + `actors.json:5624 chargeCueTicks:50` | 第 50 tick 播 shoop | **FAIL** |
| `Plant.cpp:1701` Cob `ShouldTriggerTimedEvent(0.48f)` → `FOLEY_COB_LAUNCH` | `anim_shooting` 42f@12fps（3.5s） | **169**（约 168~169） | `CobCannonComponent.cs:42,147-151` + `actors.json:5625 launchCueTicks:48` | 第 48 tick 播 cob_launch | **FAIL** |
| `Plant.cpp:4450` Imitater `ShouldTriggerTimedEvent(0.8f)` → `PARTICLE_IMITATER_MORPH` | `anim_explode` 31f@26fps（1.1923s） | **96** | `ImitaterComponent.cs:29,73-80` + `actors.json:5717 timedEventTicks:80` | 第 80 tick 报 particle | **FAIL** |

计算所用帧数也与资产 JSON 一致：`assets_local/generated/startup_slice/reanim/json/{GoldMagnet,CobCannon,Imitater}.json` 的 `anim_attract.frame_count=31`/`anim_charge=15`/`anim_shooting=42`/`anim_explode=31`（我的 `reanim_counts2.py` 输出）。所以不是“不同素材帧数”能解释的。

**被钉成错误的测试/假绿：**
- `tests/PVZGodotZP.Core.Tests/R147PurpleP2Tests.cs:106-107`：`for t<40 Step` 后断言 `TimedEventFired`（源应为 ~104）。
- `tests/PVZGodotZP.Core.Tests/R149ImitaterCoreTests.cs:47-48`：79 步不报、第 80 步必须报（源应 ~96）。
- `src/Dev/R150GapProbe.cs:68-69`：fire 后只等 55 tick 断言 `cob_launch` 新 cue==1（源应等到 ~169 tick），并把说明写成“timed0.48”。R150 报告把它当成了 PASS 证据。
- `R148PurpleP3aTests.cs:59-73` 只查“整段 charge 后 shoop=1”，没有查 63 tick，因此没暴露错误，也没有足够证据说正确。

**实际可见后果（可测）**：GoldMagnet 吸币/填槽比源早约 64 tick；AboutToSuck 抑制窗口短 79 tick（两个并排 GoldMagnet 的抢占行为会不同）；COB 装填声/发射声都显著偏早（发射声在 3.5s 动画的 14% 处而非 48% 处）；Imitater 烟雾早 16 tick。R150 报告称“0.4s/0.48s/0.8s”，是把归一化进度误读为秒。

## 3. F-02/F-03：Spikerock 车内命中与 Garg 反伤

### 3.1 源
- `Plant.cpp:1282-1312 UpdateSpikeweed`：ATTACKING 时 countdown==70 或 32 → `DoRowAreaDamage(20,33U)`。
- `Plant.cpp:698-711 DoRowAreaDamage`：车辆 ZAMBONI/CATAPULT + `DAMAGE_SPIKE` → `aDamage=1800`；若为 SPIKEROCK 调 `SpikeRockTakeDamage()`（否则普通地刺 `Die()`）。
- `Plant.cpp:647-667 SpikeRockTakeDamage`：`SpikeweedAttack(); mPlantHealth -= 50; ...`，HP<=300/<=150 隐藏轨道，<=0 `Die()`。
- **`Plant.cpp:1272-1279 SpikeweedAttack`：`if (mState != STATE_SPIKEWEED_ATTACKING) { ... mState=ATTACKING; mStateCountdown=100; }`。** 车辆命中发生在 UpdateSpikeweed 的 ATTACKING 分支里，所以这次 `SpikeweedAttack()` 是 no-op：**不重置 countdown、不重播 anim_attack/cue、不增加 attack count**。
- `Zombie.cpp:2105-2115 Gargantuar SMASH`：目标是 Spikerock → `Garg->TakeDamage(20,32U)`，`rock->SpikeRockTakeDamage()`；若 rock HP<=0 再 `SquishAllInSquare(CHEW)`。

### 3.2 本仓
- 数据/普通两 hurt 的 PASS：`actors.json:5504 damageAtCountdowns [70,32]`、5520 `vehicleSelfDamage 50`；`SpikeweedComponent.cs:102-137` 在 70/32 调 `HitRow`；`ActorSceneBridge.World3R117.cs:22-68` 对 `SpikeReaction` 敌人按 `reaction.damage=1800`、按 `VehicleHits` 回调。R146P1 的 Gloom/Spikerock、R147 SR 探针与我复跑均确认替换与 HP 450。
- **FAIL（重启错误）**：`SpikeweedComponent.cs:161-170` 的 `SpikeRockTakeDamage` 无条件 `StartAttack`（StateTimer=100、AttackCount++）。`SpikeweedComponent.cs:145-156 StartAttack` 每次 `actor.StateTimer = _attackTicks`。我的 sr-1280 复跑 `R147SR GARG ... attackCount=3 ... smashTick=133`；Core `World3SpikeweedR117Tests.cs:444-462` 更把“vehicle hit 后 AttackCount=2、StateTimer=100、68 tick 后 pc32 第二击”写成必过断言——与源的 “70 命中后 countdown 继续 70→32（38 tick）”相反。
  - 直接后果：车辆/巨人每次触发自伤都会推迟第二次刺击并重播 anim_attack（多一次 attack cue、多计一次 AttackCount）；Garg 在 SMASH 前后被地刺攻击的时序也会偏。
- **FAIL（Catapult 缺失）**：`src/Data/GameData/actors.json` 中 `spikeReaction` 只出现 1 次（Z_13：11461 actor、11470 字段）；`Z_23` 15161 没有。`ActorSceneBridge.World3R117.cs:54-61` 只认 `state.Definition.SpikeReaction`，没有类型特判。因此 CATAPULT_ZOMBIE 受 Spikerock 攻击时按 `spec.Damage=20` 普通伤害：不会受 1800、不会令地刺王 -50。
- **未验证**：真实窗口的 Z_13 车撞 Spikerock（作者报告也只做了 Core fake host）、Catapult 对 Spikerock（现在必错）、多个车辆同帧多次命中、Garg 的第二次 SMASH。
- Garg 反伤基础 PASS：`ActorSceneBridge.cs:2100-2132` 的 Garg 分支做 20 反伤 + `SpikeRockTakeDamage(50)` 并在 rock 存活时 continue；我的 sr-1280 复跑 `hp=3000->2920, rock=400, rockAlive=True`（2920 含同期普通刺击，不只反伤）。只是因为重启错误，后续 timing 不可信。
- PASS：HP300 只隐藏 bigspike3、HP150 隐藏 bigspike3+bigspike2（sr-1280 复跑两条）。

## 4. F-04/F-05：Imitater 的 target 保存与重选/占位

### 4.1 已确认 PASS 的部分
- **dialog 基本流**：`src/Level/LevelScene.SeedChooser.cs:1587-1639`：modal 500×600、8 列网格、只遍历 `SeedIndex<40`、NotRecommended 用 115 gray、写 `ImitaterTargetId`；R149I 复跑 `DIALOG target=PEASHOOTER ... bank=1/6` PASS。仍是自绘简化（无源 LawnDialog 按钮/逐 seed warning tooltip/专用灰度 Imitater 套图），不宣称像素 UI 还原。
- **cost / cooldown**：源 `Plant.cpp:4975-5027`（Imitater 取 target 的 mSeedCost）、`5062-5072`（取 target 的 mRefreshTime）。本仓 `LevelRuntime.Battle.cs:118-134` 用 target 的 Cost/RechargeTicks；`Battle.cs:42-44` 从 `_chooserImitaterTargetId` 传；R149I 复跑 `cost=100/100 rec=750/750`，实际 `sunSpent=100`。PASS。
- **200+120 变形**：源 `Plant.cpp:316-320`（override 25..30, countdown200）、`4437-4459`（countdown0→STATE_IMITATER_MORPHING42, anim_explode rate26；loopCount>0→ImitaterMorph），31f@26=119.23→120 tick；本仓 `ImitaterComponent.cs:52-87` 的 200→42→120、`LevelRuntime.ImitaterR149.cs:49-72` 的同格替换成功；R149I 复跑 `arming=200`、`morphTicks=120`、旧 P49 消失→P01、HP300、shooter、`IsImitaterCopy=true`、`sunSpent=100`。PASS（粒子 tick 除外，见 F-01）。
- **chooser 阶段存字段**：`LevelMidlevelSnapshot.cs:165 ChooserImitaterTargetId` + `LevelRuntime.Midlevel.cs:46-106 (93-95)` + `Advance.cs:299-306 LogResumeAction(..., target)` + `Midlevel.cs:562-564` replay 分支；R149I 复跑 `field=PEASHOOTER ok=True`。Core roundtrip 只测 JSON 字段/Clone（`R149ImitaterCoreTests.cs:53-63`）。

### 4.2 FAIL / 未验证
- **FAIL：重选**。`LevelScene.SeedChooser.cs:1396-1416 PersistChooserLastPicks(selection)` 只把 accepted id 列表写进 `UserProfileStore.SaveLastSeedChoice`（无 target 参数）；`LoadChooserLastPicks` (339-353) 只读回字符串。`ChooserReselectPlan` (369-385) 继续按 id 找 seed，`BeginChooserReselect` (391-410) → `LaunchChooserReselectPick` (413-429) → `ChooserPickSeed(seed)`；但 `ChooserPickSeed` 的 773-775 对 `SeedIndex==ImitaterSeedIndex && string.IsNullOrEmpty(ImitaterTargetId)` 直接 `return`。重选队列里 IMITATER 没有被指定 target，会被静默丢弃（且 `_chooserReselectLaunched++` 仍计数）。R150 报告第 56 行只写“未实现”，代码确认它不是待办小项而是实际断链。
- **FAIL：模板 200t 的层叠分类**。源 `Board.cpp:2180-2233 GetPlantsOnLawn` 在 2189-2192 把 `mSeedType==SEED_IMITATER` 的植物改用 `mImitaterType` 来判 flying/under/pumpkin/normal；所以 Imitater-Pumpkin 200t 内也是南瓜壳槽、Imitater-LilyPad 是 under 槽；另外 `Board.cpp:2882-2885` 当 under 是 SEED_IMITATER 时普通种植直接 NOT_HERE。本仓 `TryPlant` 期间生成的是 P49 actor（`LevelRuntime.Battle.cs:707-709`），其 snapshot 的 `IsBasePlant/IsPumpkinPlant` 来自 P49 definition（无 pumpkin 组件/无 isAquaticBase），`FindPlantsAtCell` 也不会把 target 作为分类。即 200t 内与目标层叠规则不同；变形后才正确。
- **未验证（不得算 PASS）**：真实 `ReplayMidlevelSnapshot` 的 Imitater target 恢复（R149I 只做 capture/字段，不 replay），真正 mid-morph 存档/读档；其它 39 个 target；less-washed 目标（HYPNOSHROOM/SQUASH/POTATOMINE/GARLIC/LILYPAD）与 pixel 去饱和 oracle（只见 material uniform，见 R149 报告）。

## 5. F-06/F-07：Cob Cannon 的 READY 闪色、爆炸、目标

### PASS（我的复跑与源逐项对得上）
- 双 Kernel 升级规则：`Board.cpp:2322-2341 IsValidCobCannonSpot`（左右 Kernel、无 pumpkin、`!GetFlowerPotAt(left)==!GetFlowerPotAt(right)`）↔ `src/Actors/CobCannonRules.cs:8-10`、`LevelRuntime.Battle.cs:567-585`；点击必须左格、右邻无效。R148C 800 复跑前三条 PASS。`Board.cpp:5149-5151` 的 140×80 plant rect ↔ P48 data。pot parity 只有纯规则/Core（`R148PurpleP3aTests.cs:45-56`），未真窗（作者已说明）。
- 状态/时间：`Plant.cpp:1669-1706` ARMING 500→LOADING→READY；`Plant.cpp:4461-4475, 3401-3415` FIRING counter206、到1出弹、anim 350tick后 ARMING 3000 reload；`R148CobProbe` 复跑 `ticks=205`、`ARMING500→LOADING125→READY`、`sinceFire=376` 时 `timer=2974`、`reload 2974 + charge125 == READY`、`anim_*` 与 60/61/62/63 全对；我的 800/1280 都 20/0。PASS。
- 目标：`Board.cpp:3592-3610 MouseDownCobcannonFire`（y>=80；delay>0 且距 cursor<100 ignore）；`CobCannonFire` 4469 `mTargetX=click-47`；`Plant.cpp:4766-4767` `mCobTargetX=targetX-40` 与 row=PixelToGrid(click-47) ↔ `LevelRuntime.Host.cs:46-49` 的 click-87 / click-47；`LevelRuntime.CobR148.cs` 的 targeting。R148C 复跑 targeting/delay30/100px ignore/cursor(−11,+7)/FIRING206 均 PASS。
- 弹道：`Projectile.cpp:513-522` 的 Z<-700 teleport、`588-593` 的 groundZ=-40、`625-635` 的 burn 区域；`LevelRuntime.Update.cs:476-508`；R148C 复跑仅 row target±1 死、outRow 存活、`doomshroom` cue + `shake=12`。**普通 Z01 的场景 PASS**。
- `ApplyBurn` 判据 `Zombie.cpp:8668-8677`（body>=1800 或 Boss→1800，否则 charred）↔ `ActorSimulation.ApplyBurn`；R148C 未单独测 1800 血线（应列进未验证）。

### FAIL / 缺口
- **Ready 闪色（F-06）**：源 `Plant.cpp:1695-1696` 只对 `CobCannon_cob` track `mTrackColor=GetFlashingColor(mMainCounter,75)`；`PvzpCommon.cpp:973-981`：`gray=clamp(200*abs(37-age)/37+55)`（age=0→255，37→55，74→255）。本仓 `PlantZombieActors.R148Cob.cs:38-53`：`brightness=0.55+0.45*wave`、`wave=phase<38?phase/37:(74-phase)/36`，整 body `SetColorOverride`。我的 gap-800 复跑打印 `colors=[0.55,0.56,...]`；范围、相位、对象均不对。`R150GapProbe.cs:66-67` 只断言 `colors.Count>=3`，是典型弱断言假绿。
- **COBBIG 漏 ladder 清理（F-07）**：`Board.cpp:9404-9417` 在 KillAllZombiesInRadius 内对 `GRIDITEM_LADDER` 的 2*rowRange 方形 `GridItemDie()`；本仓 COB 分支无任何 ladder 调用（`LevelRuntime.Update.cs:476-508` 只有 zombie snapshot/ApplyBurn/particle）。
- **COBBIG 几何**：`LevelRuntime.Update.cs:493` 调 `ExplosionGeometry.OverlapsZombieBody(cx,cy,115,snap.X,snap.Y,snap.Body,snap.Altitude)`；该函数 `ParticleEffects.cs:1023-1032` 固定 top=`zombieY-altitude`、height=115，没有 `BodyTopOffset`，更不是 `mZombieRect`。源 `GetCircleRectOverlap(theX,theY,115,GetZombieRect())`（Board.cpp:9388）对 Garg 154 高、Zamboni/Catapult 140 高（且 y 偏移 −13/−38）不同。Garg/Boss 等非普通体型的 COBBIG 圆周命中可能在边缘错判。
- **Boss / Dying 遗漏**：源 KillAllZombiesInRadius 先 `if (aZombie->mDead) continue;`，Boss `aRowDist=0`；`EffectedByDamage(127)` 包含 DAMAGES_DYING，所以 dying 仍被 ApplyBurn。本仓 `LevelRuntime.Update.cs:488-496` 用 `!snap.IsAlive`（`ActorInstance.cs:629`：IsAlive 排除 Dying/Burned）+ `abs(row-TargetRow)>1`（无 Boss row=0 例外）。dying 被跳过、Boss 行距不归零。
- **`BlastMark`/`PopcornSplash`**：R150 自报无单像素断言（被 Popcorn 遮住）；我没做像素比对。粒子 event 点 `cx,cy` 与 `mPosX+80,mPosY+40` 对齐，但只是事件而非独立视觉验收。
- **次要 1 tick**：源 `UpdateLobMotion` 在 `mPosZ<-700` 的**下一次** update 先 teleport 再 `mPosZ += 8`，首次 Teleported 在 Age 89（end Z=-696，X=targetX+0.001）；本仓 `CobBigProjectile.AdvanceCobMotion`（`BattleProjectiles.cs:593-610`）在 Age 88 hit Z=-704 后立刻 teleport（X 恰 targetX，Z=-704）。下一 tick 之后两边的 Z 序列一致且落地同为 Age172；`R148PurpleP3aTests.cs:81-85` 把本仓的 Age88/-704/X=targetX 钉成 PASS。观赏差仅 1 tick，但属于源偏差。

## 6. 其余逐株机制（对源行号 ↔ 本仓实现/复跑）

### P_41 GATLING_PEA — 机制 PASS
- 源：`Plant.cpp:765-769`（anim_shooting once-hold rate38、mShootingCounter100）、`3230-3236`（counter 68/51/35/18 四次 Fire，随后 counter1 走 `else if` 不触发普通 fired tick）、`4603-4609` mX+offset+34,mY+offset-33。
- 本仓：`actors.json:4814 P_41` 的 shooter `shotCounters [68,51,35,18]` / `holdShotAfterRelease` / `shotCounters.map(Counter-c)`=`[32,49,65,82]`（`ShooterComponent.cs:92-96,354-376`）；`ShooterComponent.cs:377-388` 的普通 FireTick 分支被 `_salvoFireTicks.Length>0` 的 `if/else` 隔离，不会第五发。
- 我的 p1-800 复跑：`totalPeas=8 allSpawnTicks=[71,88,104,121,220,237,253,270]`，两周期各 4，间隔 +17/+16/+17；`shootCuesNew=1`（两次? 日志只打印计数差，实际仅1次因探测结束？不作为断言）。**四连发 PASS**。探针未直接断言 muzzle/子弹起点；该字段靠数据/代码读审。

### P_42 TWIN_SUNFLOWER — 机制 PASS（范围限）
- 源 `Plant.cpp:1005-1074`：mLaunchCounter 到 0 只 reset 一次（1035），Fix 1036 FOLEY_SPAWN_SUN 一次，1053-1057 同一 mX,mY 连调两次 AddCoin(COIN_SUN)。`Plant.cpp:192-193` 初次 300..launchRate/2；`Plant.cpp:1035` 重置 launchRate-150..launchRate。
- 本仓 `actors.json:4976 sunCount:2`，`SunProducerComponent.cs:141-160`：一个 reset + 一个 `spawn_sun` cue + 循环两次 `SunRequest(value25)`；OnSpawn 75 → `NextRange`。我的 p1-800 复跑 `delta=2 count=2 step=395 values=[25,25]`。**PASS**（探针只衡量首个周期；未独立验证 2350..2500 重置/双 RNG 序列）。

### P_43 GLOOM_SHROOM — 伤害/四 burst PASS；几何/Boss/高地为缺口
- 源 `Plant.cpp:3218-3229`（cloud 136/108/80/52；fire 126/98/70/42）、`5184` 攻击矩形 `(mX-80,mY-80,240,240)`、`4485-4489` Fire 无 FOLEY_FUME、`674-718` DoRowAreaDamage：row ±1（Boss row=0）、`EffectedByDamage(9)`、`mOnHighGround==IsOnHighGround()`、`GetRectOverlap>0`。
- 本仓 `actors.json:5026 P_43` 的 rowAreaAttack `fireTicks [74,102,130,158]`（= elapsed）、`cloudTicks [64,92,120,148]`、offset(-80,-80)/240×240、damage20/flags2/range9/attackCue空；`RowAreaAttackComponent.cs:166-198`；`CombatDamage.cs:230-245` filter。我的 p1-800 复跑 `GLOOM HP ... drops=[8×20,8×20,8×20], row4 drops=[]`（两轮×4 burst×20），row0/1/2 各 8 次。**PASS（Z01/平地）**。
- 但 filter 用固定 115 高：`CombatDamage.cs:238-244`（top=zombieY−altitude+bodyTopOffset，bottom=top+115）；且无 Boss row 归零、无 mOnHighGround 判断。对 Garg(154)、Zamboni/Catapult(140) 等会与源不同。未做 day 场景 Coffee Bean 唤醒后的真实回归（只 code/继承 flag，`LevelRuntime.Battle.cs:712-720` 只在 `inheritSleepOnUpgrade` 为 true 的 P43 继承）。**未验证**。
- 粒子 cloud：`actors.json` cloudParticle=gloomcloud + `RowAreaAttackComponent.cs:174-177` 在 cloudTicks 上报；R150 复跑（探针 p1-burst）只截图/无 not-found 日志，我没做像素比对。

### P_44 CATTAIL — 机制 PASS + 未验证边界
- 放置：源 `Board.cpp:2863-2879`（只有 water、无 normal、under 为可升级 LilyPad）、`Plant.cpp:2633-2637`（LilyPad 且顶 normal≠Cattail）↔ `PlantPlacementRules.cs:30-32`、`LevelRuntime.Battle.cs:672-690`；p2 复跑：空水 false、陆地 false、LilyPad→CATTAIL 成功且 P_17 消失。**PASS**。
- 双发：源 `Plant.cpp:983-986`（mLaunchCounter==50 再 FindTargetAndFire）、`3237-3247`（counter19 再 FindTargetZombie→Fire）；本仓 `extraLaunchCounter=50`（`actors.json:5226`），`ShooterComponent.cs:235-242` + `323-376`；p2 复跑 spawnTicks=`[31,127,177,271,321]`（gap 96/50/94/50），与源“主发后约 44..50 tick 再发”一致。**PASS**。
- 目标/寻的：源 `Plant.cpp:4771-4906`（Cattail 不限行；weight=−Distance2D((mX+40,mY+40),zombieRect中心)+ flying?10000:0；strict >；EffectedByDamage(11)）、`4752-4757` velX2、homing、靶 ID；`Projectile.cpp:648-672` 每 tick 加速度 .001*age→normalize 2→rotation；`280-292` 只测锁定 target、`Y>top && Y<top+height`、水平 GetRectOverlap>=0。
- 本仓：`ActorSceneBridge.cs:1385-1408`（同所有行/11/距离权重/10000/first tie）、`BattleProjectiles.cs:505-550`（SetTargetCenter/ClearTarget/Accel/rotation/row）、`LevelRuntime.Update.cs:691-710`（只查 locked handle alive+EffectedByDamage11 再更新中心；失效 ClearTarget）、`ActorSimulation.cs:1621-1630`（fire 时再选 target，无 target 不生成弹）。p2 复跑：firstTarget=气球14（row0）|普通 row4 较近仍选它；hitTick390；maxSpeed=2.000；气球270→250，普通270→270；`RangeFlags=11`。**PASS（普通/气球）**。
- 微差：中心 Y 用 `+57.5f`（作者日志）；源 `mZombieRect.mHeight/2` 为 int 除法 115/2=57（Plant.cpp:4890），且源用 int 整数中心（Width/2）而本仓 `/2f`；只影响并列/边界，不推翻主行为。垂直同样以 115/固定 top，非普通体型边界未验证。目标飞行中死亡/失效后不重选只有 Core/代码，未见真实窗口。

### P_45 WINTER_MELON — 主机制 PASS；边界/顺序有缺口
- 源：`Plant.cpp:4528-4530`→PROJECTILE_WINTERMELON；`Projectile.cpp:398-425` splash + HITS_SHIELD_AND_BODY + DAMAGE_FREEZE；`462-509 DoSplashDamage`（splash=80/3=26、max560、row±1、rect overlap>=0、direct80）；`420-423` freeze 由 `TakeBodyDamage/TakeHelmDamage`（Zombie.cpp:7735-7737、7835-7838）在扣血前 `ApplyChill(false)`；`ApplyChill` Zombie.cpp:7526-7544（1000；max 既有；0→positive 才 FOLEY_FROZEN）。
- 本仓数据：`actors.json:5266 P_45` shoot36f@35 counter36 origin(25,-46)；`actors.json:304 WINTER_MELON` damage80/splash26/max560/range13/chill1000/0.4/`frozen`/lob 参数；`MelonSplashRules.cs:16-29`；`LevelRuntime.Update.cs:609-633`（direct & splash damage，然后 chill 每个 target）和 662-682（ground splash 同样）；`ShooterComponent.cs:555-559`、`ActorSimulation` 的 lob 弧与 `LevelRuntime.Update.cs:585-651`。p1-800 日志 `melon splash target=17 damage=80 splash=False row=2`、`target=16 damage=26 splash=True row=1`；`PASS WinterMelon fired and chilled a damaged zombie`。**80/26 溅射与至少一个目标被 chill PASS**。
- 偏差1（顺序/覆盖）：源在 `TakeDamage` 内先 ApplyChill 后扣 HP，且早退（IsDeadOrDying/DamageImmune/Jack 等）不会进入；本仓先 `ApplyDamageToActor` 再 `ApplyChillToActor`（Update.cs:620-631/672-680），死亡后 `IsAlive=false` 返回 false → 致命命中的 0→positive 冻结 cue 可能丢失；对伤害免疫的路径也靠另一套 gate，不等价。
- 偏差2：`MelonSplashRules.InSplashRect`（`:21-23`）同样用固定 115 高、top=Y-altitude+BodyTopOffset；源用真实 `GetZombieRect`。Garg/车辆等边缘几何未验证。
- 探针弱断言：R146P1 只查 `Any(Chill>0)`，没断言 direct 与 splash 两者都 chill、值恰 1000/速度 0.4、只播一次 frozen；我在此只确认代码逐条对应与日志 damage，不把该 Check 当完整证据。

### P_46 GOLD_MAGNET — 吸币/到账主机制 PASS；事件时序 FAIL
- 源 `Plant.cpp:2161-2182 FindGoldMagnetTarget`（mDead、IsMoney、mCoinMotion!=FROM_PRESENT、!mIsBeingCollected、age>=50；中心距）；`2184-2217 GoldMagnetFindTargets`（对每个空槽循环重选、coin.Die、item pos+15、DestX Rand20..40、DestY Rand(−20,0)+20、类型）；`2238-2307`（<20 到账：AddCoins+CoinsCollected+=value+FOLEY_COIN；否则 speed=curve(30→0,0.02..0.05)；SUCKING 0.4→magnetshroom+fill；loop>0 且无 in-flight→PlayIdleAnim(14)+CHARGING+Rand200..300；READY：!IsAGoldMagnetAboutToSuck && Rand(50)==0 && FindTarget）；`Coin.cpp:1305-1308` value 1/5/100。
- 本仓 `GoldMagnetComponent.cs:105-125`（filter+中心距+strict<）、`235-257`（填全部空槽+两种 Rand 顺序）、`155-233`（到账1/5/100、speed、state）；`LevelRuntime.Coins.cs:782-810`（TakeCoin只删、Credit只加 `_coinsCollected` 与钱包，不动 level/diamond）；`LevelRuntime` 的 bank fade=1000。p2-800 复跑：`wait=107 state=26 bankFade=999`；items=`[18,19,20]` 只含有效三币、FromPresent/Collected 样本仍在；到账钱包 `5000→5106`、`CoinsCollected 0→106`、`LevelCoinsCollected/DiamondsCollected` 仍 0、3 次 coin cue、1 次 magnetshroom；CHARGING timer=242、rate=14；242 tick 后 READY 不再加钱。**这些 PASS**。
- **FAIL**：见 F-01（event 40 vs 104；AboutToSuck 50 vs 129）。Core `R147PurpleP2Tests.cs:106-107` 与 probe 的 `elapsed=40` 都把错误值当预期。
- 未验证：GoldMagnet 的 in-flight items 存档/读档（midlevel 不直接保存组件内存）；多个磁铁并排时 AboutToSuck 的实际并发（除了时序错，还有 `AnyAboutToSuck` 只检查 `IsAlive` 与 source 只 skip mDead 的 dying 边界）；阳光不入候选由代码结构直接保证（`_suns` 独立），但没单独探针。

### P_47 SPIKEROCK — 双 hit/HP/隐藏 PASS；见 F-02 的 FAIL
- 两块普通 zombie 每轮在 countdown70/32 各吃 `20 flags33 range1` 的来源和当前 `SpikeweedComponent.cs:102-137` 已目视对齐；`actors.json:5464 P_47` HP450、blink、无 shadow、`plantDrawHeightOffsetY21`、onlyOnGround、upgradeFrom SPIKEWEED；p1-800/p1-1280 与 sr-1280 替换+HP 均 PASS。
- Garg 反伤基础 PASS（见 §3.2）；车伤/重启/Catapult FAIL（见 F-02/F-03）。
- 未验证：真实 Z_13 车辆、Z_23 CATAPULT、真实车撞 Spikerock 的实际 1800 + 双 hit 完整时序、Garg 多次 SMASH 后计数/死亡；高 Ground 规则（同理未带 `mOnHighGround`）。

### P_48 COB_CANNON — 见 §5。升级/状态/目标/普通爆炸 PASS；闪色/事件/漏项 FAIL。

### P_49 IMITATER — 见 §4。选择/费用/冷却/200+120 PASS；重选/占位 FAIL；真实 replay 未验证。

### 通用升级替换 — 机制 PASS（附 bungee 边界）
- 源 `Plant.cpp:2603-2638 IsUpgradableTo` 的 8 对：REPEATER→GATLINGPEA、MELONPULT→WINTERMELON、SUNFLOWER→TWINSUNFLOWER、SPIKEWEED→SPIKEROCK、KERNELPULT→COBCANNON（带 IsValidCobCannonSpot）、MAGNETSHROOM→GOLD_MAGNET、FUMESHROOM→GLOOMSHROOM、LILYPAD→CATTAIL。
- 本仓数据逐对 `placement.upgradeFrom`（`actors.json` P41..P48 块）与源一致；`PlantPlacementRules.cs:24-62`；`LevelRuntime.Battle.cs:644-754 TryPlant`：确认 base → 若 `UpgradesUnderPlant` 取 under 否则 normal → `ApplyDamageToActor(1e6, Shovel)`（Cattail 同时删 LilyPad；Cob 另删右 Kernel，pot 保留）→ 新 actor 满血 spawn 同格 → 扣 target/card cost、cooldown 设 RechargeTicks、同格替换只扣一次；`InheritSleepOnUpgrade` 仅 P43（`actors.json` P43）。`LevelRuntime.Battle.cs:690-694` 的日志；我的 p1-800 复跑 5 次替换均 PASS（P02→P42、P08→P41、P40→P45、P11→P43、P22→P47）；p2 复跑 LILY_PAD→P44、MAGNET→P46。**基础 PASS**。
- 边界偏差：`LevelRuntime.Battle.cs:776-778 FindPlantsAtCell` 跳过 `OnBungeeState == BungeeComponent.RisingWithBungee(2)`；源 `Board.cpp:2891/2871` 阻止的是 `GETTING_GRABBED_BY_BUNGEE(1)`（Plant.h:50-55）。被 Bungee 抓住/吊起中的基地是否可升级会错；未探针。Source easy planting cheat 不适用；Boss 等不影响。

## 7. 未验证 / 不能算 PASS 的清单（汇总）

1. 真实窗口的车辆：Z_13 车撞 Spikerock 的 1800+自伤多次；Z_23 CATAPULT（代码已确定缺数据 → 应 FAIL）。
2. Garg 多次 SMASH、Spikerock 死后 fallthrough 到 cell squish；Spikerock 在 70/32 两个自伤点后的完整 timeline（现实现错误重启）。
3. Gloom day 睡眠 + Coffee Bean 唤醒真实回归；Gloom 对 Garg/车辆/Boss/高地的几何；GloomCloud 单帧/多帧视觉隔离。
4. Winter 对 Garg/车辆/带盾盔边界；致命命中冻结 cue；splash 每一目标都 chill 的严格断言（探针只 Any）；`MelonSplashRules` 对非 115 高体型。
5. Cob：pot parity 真窗；被吃/南瓜叠加/双格存档/多个 Cob 同时 targeting；Boss/Dying/ladder 的 COBBIG 效果；BlastMark 单像素；cob_launch 听觉。
6. Cattail：目标中途死亡不重选的真窗；对 Garg/车辆垂直 115 边界；气球以外的 Flying 目标。
7. GoldMagnet：midlevel 存档 in-flight item；多磁铁并发；死亡/铲除/催眠时行为；真实 Z_13 等无关。
8. Imitater：真实 `ReplayMidlevelSnapshot`（target 往返）、mid-morph 存档/真正重选；其它 39 目标；Pumpkin/LilyPad/FlowerPot 初始层叠；less-washed 与像素差 oracle；dialog 原版素材/按钮/警告文字。
9. 1280 宽：R146 的“1280”实际仍 800×600；R146 的 GloomCloud/p1-burst-1280 结论同理只到 800（我的 p1-1280 PNG 实测 800×600）。R147P2/R148/R149/R150 的 1280 是真实 1280×720。
10. 本席没跑：LevelScene selftest、golden、发布包/导出、听觉主观、pixel 级视觉审计（机制席职权外，交由视觉席）。

## 8. 建议修复顺序（供 lead 取舍）
1. **F-01**：所有 5 个 timed 阈值改成归一化进度（或 `ceil(progress * frames*100/fps)` 的 tick），同步修 `timedEventTicks` 数据/参数名、R147P2/R149 Core 断言、R150GapProbe 的 55tick、`AboutToSuck` 窗口。
2. **F-02/F-03**：`SpikeRockTakeDamage` 必须先检查 `State != Attacking` 才 `StartAttack`（或 `SpikeweedAttack` 门控）；给 Z_23 补 `spikeReaction{damage:1800,destroysPlant:true}` 并跑真窗 Z_13/Z_23。
3. **F-04/F-05**：last-pick 结构保存 target/或重选时重新弹 dialog；P49 模板的 snapshot 分类/占位按 target 映射（或直接以 target seed 的 layer 参与 `GetPlantsOnLawn` 等价判断），加 under-Imitater 禁止规则。
4. **F-06**：READY 只给 `CobCannon_cob` track 用源 `GetFlashingColor(…,75)`（0/37/74→255/55/255）；**F-07** 补 ladder 清理、按固定体型的 `GetZombieRect` 爆炸几何、Boss row 与 dying 判定。
5. 回归：修完重跑 build/Core/validate + 11 个探针（R146P1 若要谈 1280 必须先真正支持宽屏），并补 Z_23/Z_13、真实 replay 的专项。

## 9. 本次独立运行的产物（均不在仓库内）
- `work/w5-research/r151-purple-mech/build.log`、`core-full.log`、`validate.log`
- `work/w5-research/r151-purple-mech/{p1-800,p1-1280,p2-800,p2-1280,sr-1280,cob-800,cob-1280,i-800,i-1280,gap-800,gap-1280}.log/.err` 与各自 `out` 目录/截图/隔离 profile
- 辅助只读脚本/输出：`dump_purple.py`、`summarize_purple.py`、`purple_actors_summary.txt`、`reanim_counts*.py`、`run-probes.ps1`
- 仓库内仅新增本文件 `docs/INDEPENDENT_PURPLE_MECH_R151.md`；`git status --porcelain` 在写本文件前为 clean（HEAD 043f4e3）。

**最终判定：机制席有条件不通过。** 建议把 F-01/F-02/F-03/F-04/F-05/F-06/F-07/F-08 作为 R151 阻塞项修复后再签收“紫卡植物还原到位且无动画/贴图/阴影错误”。