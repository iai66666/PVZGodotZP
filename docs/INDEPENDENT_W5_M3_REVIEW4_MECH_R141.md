# W5-M3 第四轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m3-review4-mech`（只读机制 / 音频席，未参与 W5-M3 实现）。
> Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review4`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`621bdb6ee25feea9b82511f012f79ef0168b7b42`（`621bdb6`，R108 第三轮复审全修）。开工时 `git status --porcelain` 为空；本席未改 production/test、未 commit；仓内只新增本文件。
> 范围：只验 5-3 / 5-2 / 5-1 边界与 R105–R108 近期改动；首通范围；W5 finished-adventure replay 按 `WORLD5_SCOPE.md`/R96 明确 **deferred**，不作 PASS/FAIL 依据；未重扫 4-1 之前或第四大关旧全量。
> 证据根：`D:\all\项目\DSH工作区`（下文相对路径默认相对此根）；项目文件相对项目根；原版对照根=`work\pvz_research\_src\PvZ-Portable\src`（下称“源”）。

## 0. 结论（先给 lead）

**FAIL（第四轮机制 / 音频席，W5-M3 首通范围）— 新发现 2 条产品级 FAIL。** 官方探针双窗与 Core 全绿是真的，R108 的三条主修（carrying 恢复 RNG、KERNEL/BUTTER 命中/落地 Foley、Z22 出生 4-draw 顺序）也都在本人 fresh 实跑/源码/仓外探针下成立；但 R108 没有覆盖下面两条新的、M3 引入的路径。按 FIDELITY_GATES §4，只要有一条即打回并重跑三遍独立验证，本轮判定不可发布。

| 新 FAIL | 严重度 | 一句话 |
| --- | --- | --- |
| **M3-R4-MECH-01** | 高（G2 / G7 RNG 流；5-3 首通可达） | 普通僵尸**已经在吃**、梯子随后才出现时，`LadderComponent.TryStopForLadder` 只把 `Phase` 置为 Walking 就 `BeginClimb`；没有 `Zombie::EatPlant` 梯子分支里的 `StopEating()→StartWalkAnim(20)`：少一次 `PickRandomSpeed(.23..37)` + 一次 `Rand(2)`，也不重选 `anim_walk/anim_walk2`。而且这个 M3 新检查在每个 tick 都做，原版只在 `mZombieAge % aTicksBetweenEats == 0` 的 `CheckIfPreyCaught` 周期才调 `EatPlant`。 |
| **M3-R4-MECH-02** | 高 / 中高（G5：新僵尸 × 磁力） | ① `World4Magnet` 的 LADDER 护盾磁吸分支只清 `ShieldType/ShieldHealth`，不清 R107+ 新加的 `LadderCarrying/WalkOverride`；随后 `StartWalkAnim` 仍走 carrying 分支 → 磁铁吸走梯子后 Z22 继续 `anim_ladderwalk`、`.79..81`、不抽 `Rand(2)`。② 已放梯子的磁吸分支完全没接：real host 没实现 `MagnetLadders/TryFindMagnetLadder/MagnetLadderRequest`（`src/Level` 0 命中），`LevelRuntime._ladders` 永远到不了 `MagnetShroomComponent`。注：5-3 pool 有 MAGNET_SHROOM，但屋顶白天它睡眠、5-3 尚未解锁 COFFEE_BEAN（5-3 奖励）→ 5-3 首通内该分支不可实际开火；5-4 起 COFFEE_BEAN 入池且 LADDER allowed 必现。此条按 G5 的“新僵尸也要和其它…磁力…互动”记产品 FAIL，并明示该可达性注记（见 §2.2）。 |

两条都不依赖听感：FAIL-01 由源码分支 + 仓外 Core 探针的真实 Step/RNG 计数证明；FAIL-02 由源码 `DetachShield` + 项目调用路径 + 仓外 Core 探针的动态读数 + host 接口穷举证明。

## 1. 本席 fresh 实跑（HEAD 621bdb6）

| 检查 | 结果 | 证据（相对 `D:\all\项目\DSH工作区`） |
| --- | --- | --- |
| 主仓 Debug solution fresh build（官方 runner 内） | exit0；**0 errors / 254 warnings**；17.06 s | `runs\w5m3r4mech_800\build.log`（86 B，SHA256 `05A6B01F2574E531CA6FCECCAE7A51AA69D9ACE36B87AFD4DA0894959EAA4966`） |
| 官方 `R105W5M3Probe` 800×600（`--mute`） | exit0；**66 pass / 0 fail**；713 行 | `runs\w5m3r4mech_800\run.log:555` SUMMARY；106025 B；SHA256 `26CB5D273C3138980C58A992E214D7D177F46212B3B81EE14851C5E208C5DEAB` |
| 官方 `R105W5M3Probe` 1280×720-Wide（同 fresh DLL，`-NoBuild`） | exit0；**66 pass / 0 fail**；712 行；`:32` `WIDESCREEN attach root=LevelScene position=(133, 0) size=(800, 600) visible=(1066, 600)` | `runs\w5m3r4mech_1280\run.log:32,555`；105950 B；SHA256 `97C3F89D9FE515C7F92A094C3681ADBB6E0EAE77FE82DB2438A880D38170E58C` |
| 官方 `R93W5M2Probe` 800×600（locale-neutral runner 副本，`-NoBuild`） | exit0；**136 pass / 0 fail**；3946 行 | `runs\w5m3r4mech_m2_800\run.log:3160`；599000 B；SHA256 `437B03F7F21F1CB1F3270FFA09A2811552A269A33D637D5DC2DCEDC9A96474CE` |
| 官方 `R93W5M2Probe` 1280×720-Wide（同上） | exit0；**136 pass / 0 fail**；3950 行 | `runs\w5m3r4mech_m2_1280\run.log:3168`；599567 B；SHA256 `C0C68DCE0145125BCF9FCAB9A004E697803393A0F65AE3A81277EB1EE32180F3` |
| 官方 `R49W5M1Probe` 5-1 边界 800×600（`-NoBuild`） | exit0；**144 pass / 0 fail**；`VALUES` **91 / 0**（25 盆 / `FLOWER_POT` / savedLevel42）；3092 行 | `runs\w5m3r4mech_m1_800\run.log:537,2426`；431154 B；SHA256 `63308F19583C8D6800BD7A1230A2B46DA059FE20A636FFC4F496BE1007B1BC33` |
| 官方 `R49W5M1Probe` 1280×720-Wide（`-NoBuild`） | exit0；**144 pass / 0 fail**；`VALUES` **91 / 0** 同值；3089 行 | `runs\w5m3r4mech_m1_1280\run.log:537,2426`；431191 B；SHA256 `35087B6E79AF1E9429ABD09A35CA9187FBB1238A5F08BEC63C6EEC5C1B611BDF` |
| Core 全量 `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo` | exit0；**1970 passed / 0 failed / 0 skipped**；17 s（含 R108 新增 6 项） | `work\w5m3r4mech_core.out`（334 B，SHA256 `0A6153E86C9E0A30EE33EC008157601B400C42F07BE6DD84A4ED68949F913F9A`） |
| 静态门禁 | `CoordinateGate` PASS（205 files）；`LevelIdGate` PASS（185 files）；`git diff --check HEAD~1 HEAD` exit0 | 本席 console |
| 本席仓外 Core scratch（只找新 FAIL / 复验 R108；见 §5） | exit0；输出见 §2.1 / §2.2 / §3 | `work\w5-m3-review4-mech-r141\scratch-probe-run.log`（22 行，2731 B，SHA256 `A0FE3B87B4C2359ACD701C79CE25465BA7A353626FD2D29B2C7AA41D584BBD01`） |

官方 runner：`work\r142-chooser-rerun.ps1`（M3 用，未改）；R93/R49 用同一 locale-neutral 副本 `work\r142-chooser-rerun-r8mech.ps1`（只删 `--locale/--lang`，未改断言/产品）。全部 Godot runner 均 `--mute`。本席**没有**跑 validate/golden/selftest/capability（机制席只 fresh 跑官方探针 + Core + gates），不把未跑项写成 PASS。

## 2. 新 FAIL 详证

### 2.1 M3-R4-MECH-01（高，G2 / G7）— 已在吃的普通僵尸遇到“新出现的梯子”：`TryStopForLadder` 漏 `StopEating()→StartWalkAnim(20)` 的 2 个 RNG draw 与变速/重选走动画

**原版（源）**
- `Zombie.cpp:7044-7054` `Zombie::EatPlant(Plant*)`：`if (mBoard->GetLadderAt(col,row) && mZombieType != ZOMBIE_DIGGER) { StopEating(); if (mZombieHeight==HEIGHT_ZOMBIE_NORMAL && mUseLadderCol!=col) { height=HEIGHT_UP_LADDER; useCol=col; } return; }`。
- `Zombie.cpp:6800-6822` `StopEating()`：`mIsEating=false`；body reanim 存在且非 Snorkel → **`StartWalkAnim(20)`**；末尾 `UpdateAnimSpeed()`。
- `Zombie.cpp:6754-6797` `StartWalkAnim(20)`：`PickRandomSpeed()` → 非 CARRYING（这里是普通 Z_01 等）→ `Rand(2)` 选 `anim_walk2`/`anim_walk`，blend 20。`Zombie.cpp:1218-1228` 普通 `PickRandomSpeed` 为 `RandRangeFloat(0.23,0.37)`（1 draw）。**即普通僵尸从吃中切到“有梯可爬”共消耗 2 个共享 RNG draw，并重掷速度/重选走动画。**
- **触发时机**：`EatPlant` 只由 `CheckIfPreyCaught()` 调（`Zombie.cpp:6885-6888`），而它在 `:6871-6874` 先 `if (mZombieAge % aTicksBetweenEats != 0) return;`（温暖 4 tick，chilled 8 tick）→ 梯子出现后原版在下一个吃周期点才做这个转换。
- 可达性：5-3 的 WALL_NUT（P_04）/ TALL_NUT / PUMPKIN 都可能是 Z_01 正在吃的目标；Z_22 走到同一格进入 PLACING 50 tick 后 `AddALadder`（Z_22 也可抢在 Z_01 之前或之后到时）。梯子放成后，正在啃该植物的 Z_01 的下一次 `EatPlant` 必进上面分支。

**项目（HEAD 621bdb6）**
- `src\Actors\WalkerComponent.cs:312-315`（Attacking 分支内，且在 `:336-355` 的 `eatAge % eatPeriod` 检查**之前**，每个 tick 都执行）：`if (LadderClimbRules.TryStopForLadder(actor, food, context.Host)) return;`。
- `src\Actors\LadderComponent.cs:29-43` `TryStopForLadder`：`var wasEating = actor.Phase == ActorPhase.Attacking; actor.Phase = Walking; actor.EatAnimTime=0; actor.EatAnimLastTime=-1;` 需要时 `BeginClimb(actor, column)`；`_ = wasEating;` **没有** `StartWalkAnim`/`PickRandomSpeed`/`RollWalkAnimation`。
- 同文件 `TryStopForLadder` 只判 `!actor.IsZombie || Digger` 与 `HasLadderAt`；并无 `mZombieHeight` / `mUseLadderCol` 之外的原版 RNG 语义。R108 修的是 `LadderComponent.Tick` 的 CARRYING→PLACING 吃中分支（`LadderComponent.cs:174-182`），**没修这里的普通僵尸 Branch**。

**本席动态复现（仓外 Core scratch，seed 0x4A19，未改主仓）**
- 场景：`LadderHost : NullActorHost` 覆写 `HasLadderAt`（开关）与 `TryGetPlantTarget`（`PlantStackRules.FindPlantTarget(actor, Chew, Plants, this)`）；`Terrain=Roof`；spawn `P_04` WALL_NUT(x=200,row0) 与 `Z_01`(x=330,row0)，真实 `ActorSimulation.Step` 走到 `Phase=Attacking`（x=230.07，speed=0.28738，anim_walk，wall HP=4000，age=682）。
- 然后打开 host `LadderExists`（col=2,row0）模拟 Z22 放成梯子；再真实 Step 8 tick。输出（scratch 日志 `:2-14`）：
  - `t+0: phase=Walking climb=True alt=0.00 speed=0.28738 anim=anim_walk cues=0`
  - `t+7: climb=True alt=5.60 speed=0.28738 anim=anim_walk`
  - `afterLadder: phase=Walking climb=True speed 0.28738->0.28738 anim anim_walk->anim_walk groan 1068->1060 rageDrawsTotal8=0`
- `DrawsBetween(seed,h0,h1)`（从 seed 重建 MT19937 找 state hash）得 **8 tick 总计 0 个共享 RNG draw**（ groan 8 tick 只减 1/次，没到 0；cues=0，没有别的随机源）。**按源应在此阶段有 2 个 draw（`NextFloatRange(.23,.37)` + `Rand(2)`）并重掷速度/重选走动画。**
- 附：`t+0` 就 climb=True（发生在 age=682，非 4 的倍数）；源最早要在 `age 684` 的周期点才 `EatPlant`，项目因为每 tick 检查提前了最多 3 tick。

**影响**：每次“僵尸已在吃时新梯子落地”的普通 Z_01（以及 5-3 的 Z_22 被别的梯子? 不，这里只算普通）都会永久少消耗 2 个共享 MT19937 draw，后续波次、黄油 1/4 掷、groan、foley pitch 等全部与同 seed 原版错位；`Speed` 不重掷、走动画不按源重选（50% 应换 anim_walk2）、无 blend20 起点。属 FIDELITY_GATES G2/G7 的产品级 FAIL。官方 66 项里的 ladder 用例都是“先放好梯再 spawn Z_01”，没有“吃中才出现梯”的用例。

**修复方向（给制作者）**：在 `TryStopForLadder` 里对 `wasEating` 走与 `WalkerComponent.StartWalkAnim(20)` 同语义的 StopEating（普通/非 carrying 分支：`PickRandomSpeed` + `RollWalkAnimation`；如 Z22 能命中此路径也需 carrying 分支）并置 `WalkRateFps`、clear eat cursor；同时按源把梯子检查放到 `mZombieAge % aTicksBetweenEats == 0` 的周期点（与吃伤害/ chew 同一节拍），不要每 tick 提前。补一条“先吃→后放梯”动态 RNG-pin 测试（Core 或真窗）。

### 2.2 M3-R4-MECH-02（高 / 中高，G5 新僵尸 × 磁力）— 磁铁吸 Z22：① 护盾分支残留 carrying 状态；② 已放梯子根本没接 host

**原版（源）**
- `Plant.cpp:1917-1929` `MagnetShroomAttactItem` 的 `SHIELDTYPE_LADDER` 分支：`int aDamageIndex=GetShieldDamageIndex(); theZombie->DetachShield();`（没有手工清 ShieldType/Health）。
- `Zombie.cpp:8859-8877` `DetachShield()` 的 LADDER 分支：`ReanimShowPrefix("Zombie_outerarm", RENDER_GROUP_NORMAL); mZombiePhase=PHASE_ZOMBIE_NORMAL; if (mIsEating) PlayZombieReanim("anim_eat", LOOP, 20, 0); else StartWalkAnim(0);` → 非 CARRYING 的普通 `PickRandomSpeed(.23..37)` + `Rand(2)` 选 `anim_walk/anim_walk2`。
- 已放梯子：`Plant.cpp:2118-2157` 在无铁质僵尸目标时扫描 `GRIDITEM_LADDER`（Chebyshev ≤2），`StartSucking`（= `mState=SUCKING; mStateCountdown=1500; anim_shooting; PlayFoley(FOLEY_MAGNETSHROOM)`）→ `GridItemDie()`，并生成 `MAGNET_ITEM_LADDER_PLACED` 物品（`RandRangeFloat(-10,10)` 两次）。

**项目（HEAD 621bdb6）**
- **① 护盾磁吸** `src\Actors\World4Magnet.cs:459-473`：`zombie.ShieldHealth=0; zombie.ShieldType=ArmorFoley.ShieldNone; zombie.SuppressShieldDropParticle(); zombie.State=0; if (!zombie.IsEating) StartWalkAnimForMagnet(zombie, context.Host);`。**没有清 `LadderCarrying`、`WalkOverride`、`LadderPlacing`**（R107/R108 才引入的 carrying 状态）。`StartWalkAnimForMagnet`（`:523-530`）→ `WalkerComponent.StartWalkAnim`：`PickRandomSpeed` 的 `if (actor.IsZombie && actor.LadderCarrying)` 分支（`WalkerComponent.cs:916-920`）→ `.79..81`；随后 carrying 分支（`:868-880`）→ `anim_ladderwalk`、**不抽 Rand(2)**。
  - 源还有一个次生点：吃中（`IsEating`）磁吸在源里先 `DetachShield` 改 phase NORMAL 并 `PlayZombieReanim("anim_eat", LOOP, 20, 0)`；项目这里 `if (!IsEating)` 不调用，`LadderCarrying` 仍 true，presentation 的 `anim_laddereat` 选择也会错。
- **② 已放梯子**：`src\Actors\IActorHost.cs:467-478` 默认 `IReadOnlyList<MagnetLadderItem> MagnetLadders => Array.Empty<MagnetLadderItem>()`、`TryFindMagnetLadder` 返回 `ladders=…`（空）、`MagnetLadderRequest` 空；`src\Actors\World4Magnet.cs:378-390` 是唯一调用。全 `src\Level` 对 `MagnetLadders|TryFindMagnetLadder|MagnetLadderRequest|Magnet` 的 grep **0 命中**（`ActorSceneBridge` 没覆写）。虽然 `src\Level\LevelRuntime.Ladders.cs:18-25` 有 `_ladders` / `Ladders`，但没有任何 host 把它交给磁铁；真实运行中已放梯子永远不被扫到 → 没有 SUCKING/cue/动画、不会 `GridItemDie`、不会生成 `LadderPlaced` 物品。

**本席动态复现（仓外 Core scratch，seed 0x4A1B，未改主仓）**
- 场景：`NullActorHost`，`Terrain=Roof`，`host.IsNight=true`（**仅为免除屋顶白天睡眠**让 P_32 的 `MagnetShroomComponent.Tick` 能跑；见可达性注）；spawn P_32 at x=300,row0 与 Z_22 at x=330,row0；`host.Zombies.Add(z)`；每 tick 只 `ActorSimulation.Step(magnet,host)`。第一 tick（tick=0）磁铁就选择 Z22 的梯子护盾（`MagnetItemType=14=Ladder1`）。
- before：`zShieldType=3 shieldHP=500 carry=True walkOverride=anim_ladderwalk walkAnim=anim_ladderwalk speed=0.79174 eating=False`。
- attack tick=0（scratch 日志 `:16`）：`hostRngDraws=3`（项目：1 次 speed + 2 次 Magnet dest roll），`zShieldType=0 shieldHP=0 carry=True walkOverride=anim_ladderwalk walkAnim=anim_ladderwalk speed=0.79012 hardCut=True item=14`。**源应：2 次 StartWalkAnim draw（PickRandomSpeed + Rand(2)）+ 2 次 dest roll = 4 draws；speed ∈ .23..37；anim_walk/anim_walk2；carry/phase 清。**
- 3 tick 后 `:18`：`carry=True placing=False walkOverride=anim_ladderwalk walkAnim=anim_ladderwalk speed=0.79012 ladderClimb=False` → 残留状态持续，非一帧 glitch。
- ② 的静态穷举见上；可在 §1 fresh 官方日志看到 `Magnet` 字符串 0 命中（R105 probe 全文无 magnet 断言）。

**可达性注记（如实给 lead 裁定）**：5-3 的 seedBank chooser `pool35` 含 `MAGNET_SHROOM`（#31，`src\Data\Levels\5-3.json`；`P_32` 的 `nocturnal:true` 在 `actors.json:3827`）。屋顶是白天（`StageIsNight=false`），5-3 尚未解锁 `COFFEE_BEAN`（5-3 的 reward 才是 COFFEE_BEAN，且不在 5-3 pool）→ **5-3 首通中玩家能种下的 MAGNET_SHROOM 会睡眠，实际开不了火**，所以这不是一条 5-3 首通现场即现的 FAIL。但：G5 明文“新僵尸也要和其它植物/子弹/冰冻/灰烬/磁力/变形/冰消等互动”；`src\Data\Levels\5-4.json` 的 chooser pool 有 COFFEE_BEAN（36 张）且 allowed 含 LADDER → 5-4 首通起必现；W4 已把 magnet 的 ladder 分支列为 implemented（`P_32` 的 evidence 甚至列了 LADDER shield/ladder placed）。因此本席按 G5 新僵尸互动矩阵记产品级 FAIL；若 lead 认为首通 5-3 的“睡了等于不在场”可暂缓，则至少必须在路由/开放 5-4 之前把它修掉，不能算已闭。

**修复方向**：① magnet 的 LADDER 护盾分支复用/等价 `DetachShield`：清 `LadderCarrying/LadderPlacing/LadderClimbActive/LadderUseCol/WalkOverride`，按是否 IsEating 走 `StartWalkAnim(0)`（普通 .23..37 + Rand(2)）或重播 `anim_eat`；② 在 `ActorSceneBridge` 覆写 `MagnetLadders` 读 `LevelRuntime.Ladders`（给出 Handle/Column/Row），`MagnetLadderRequest` 走 `RemoveLadderAt`/`GridItemDie`；不要把 `_ladders` 直接暴露成可变。

## 3. R108 声称修复的复核（本轮 fresh 通过 / 静态对源成立）

- **M3-R3-MECH-01 carrying 吃完/死亡 StopEating**：`WalkerComponent.cs:287-302`（Attacking→无食物）与 `:758-779`（RollStopEatingForDeath）在 `actor.IsZombie && actor.LadderCarrying` 时走 `StartWalkAnim` 或直接 carry 分支，只 `PickRandomSpeed` 一次不抽 Rand2。**本席仓外动态复核**（seed 0x4A1D，scratch 日志 `:20-21`）：Z22 吃 SUNFLOWER，`attackAt=219 x=240.32 speed=0.80935 anim=anim_ladderwalk`；杀向日葵后一 Step：`afterMealGone: phase=Walking speed 0.80935->0.79644 carry=True anim=anim_ladderwalk groan 270->269 drawsThisStep=1`（正好 1 个 speed draw，∈.79..81，no Rand2）。**成立。**
- **M3-R3-MECH-01 附注（放梯时吃中）**：`LadderComponent.cs:174-182` 在 carrying&Attacking 进 PLACING 前调 `StartWalkAnim` + 清 eat cursor。源码上走的是 carrying 分支（1 draw、无 Rand2）；Core R108 没有专门 pin 这一支，本席静态确认。**同根因的普通僵尸分支仍缺**——见 M3-R4-MECH-01。
- **M3-R3-AUDIO-01 KERNEL/BUTTER 命中/落地**：`ArmorFoley.AppendProjectileImpactCues(cues,helmet,projectileId)`（`ArmorRules.cs:86-101`）KERNEL 只 `kernel_splat` 并抑制 helmet/splat；BUTTER 先 butter 再按 helmet（PAIL→shield_hit、CONE/FOOTBALL/DIGGER→plastichit）且不追加 generic splat；其它走原 generic。`LevelRuntime.Update.cs:497-526,609-615` 的 lob hit / lob ground / straight hit 都传了 ProjectileId。`FoleyCueTable` 新行 32 KernelSplat(pitch10,[kernelpult.ogg,kernelpult2.ogg])、43 Butter(pitch2,[butter.ogg])，`AudioDirector.Cues` 加 `kernel_splat`/`butter`；三个 ogg 已 byte-copy 进 runtime slice，SHA256 与 asset-pipeline EN 相等（本席 Get-FileHash 复核）。fresh 真窗 800 日志 `:254-256`：`kernelHitCues=[kernel_splat] butterHitCues=[butter]`，ground 各自 only、矩阵 pail/cone 对；source `Projectile.cpp:779-823`、`PvzpFoley.cpp:65,76` 行号/候选/pitch 一致。**成立。**
- **M3-R3-DATA-01 Z22 出生 4 speed/Rand draw 顺序**：`LadderComponent.OnSpawn` 对 on-board 先不置 carrying（`:110-111`），`WalkerComponent.OnSpawn:80-110` 依次 generic speed #1/#2、Rand(2) #3、`BeginCarrying`、`StartWalkAnim` carrying speed #4（无 Rand2）；预览仍单 generic。fresh 800 `:478`：`spawnSpeed=0.7918842 afterDetachSpeed=0.25511795 placedAt=274`（均为新区间值）；`:95` 预览 `0.36497122`；Core R108 的 state-hash pin 通过。**成立（对本条静态+官方+Core）。**
- **M3-R3-VIS-01 DrawButter 偏移**：`Actor.cs:534-536` 已改为 `GetTrackCenterLocal("anim_head1")+(-29,-36)` 作为 Sprite 子节点 local 坐标；fresh 800 `:258` 独立 world oracle：`actualWorld=(666.9911,361.96518)==expectedWorld(695.9911,397.96518)-(29,36)`、visible/52×49/Centered=False/Z=0。**成立**（视觉像素仍归 visual 席）。
- **OBS CheckForBoardEdge**：`ActorSimulation.cs:455-461` 加 `!actor.Immobilized`；源 `Zombie.cpp:4649-4657` 把 CheckForBoardEdge 放在 `if (!IsImmobilizied())` 内。**成立**。
- 其它 R107 修复复查：`R105` fresh 66/0 中 `:254-258,478` 等有关项通过；本席未发现 R108 给 5-2/5-1 引入回归（R93 136/0 ×2、R49 144/0 ×2 纯 fresh）。

## 4. OBS（不计产品 FAIL；前轮已记或非首通路径）

1. **M3-R4-OBS-01 `TryStopForLadder` 的每 tick 检查**：即使补上 RNG，`WalkerComponent.cs:314` 在 `eatAge % eatPeriod` 之前调它，会令“吃中→爬/放梯”的切换比源 `CheckIfPreyCaught` 的 4/8 tick 周期最多早 3 tick（本席 scratch：age=682 即切，源最早 684）。已并在 M3-R4-MECH-01 的修复建议里，不另计条。
2. **RemoveButter 到期完整副作用**（Balloon propeller / Zombotany head rate / UpdateAnimSpeed / StartZombieSound 恢复）R108 仍自认未接；5-3 allowed 仅 Z01/Z02/Z22，不受影响（R107 已记）；留给 Balloon/Zombotany 接入时。
3. **ApplyBurn 在 >=1800 body 分支前清 butter**：5-3 无 Garg/Boss，当前不可达（R3 已记）。
4. **R108 `CheckForBoardEdge`** 只覆盖 `IsWalkingBackwards` 分支；非 backwards 的 `mX<=aEdgeX` 在项目的既有实现范围外，本席未重开（首通 5-3 无 mind-control 常态）。
5. 本席**未做**：听感/录波（全部 `--mute`，仅 CueLog/源码/资产）；全 20 波自然通关；1280 视觉像素；validate/golden/selftest/capability；finished-adventure replay（deferred）。不把这些写成 PASS。

## 5. 本轮方法与边界（换的新角度）

- **不复用作者/前轮数字**：从 HEAD 621bdb6 重新 `dotnet build PVZGodotZP.sln -c Debug`（官方 runner 内），fresh 跑 R105 双窗 / R93 双窗 / R49 双窗 / Core / gates。
- **新角度 ①（此前各轮未做）**：“普通僵尸**已经在吃**”时让梯子出现（动态真实 `Step` 到 Attacking → 打开 host `HasLadderAt` → 量 8 tick 的共享 RNG 消耗）→ 证明 `TryStopForLadder` 漏 `StopEating→StartWalkAnim(20)` 的 2 个 draw。此前官方/前轮都只测“先有梯、后 spawn 僵尸”。
- **新角度 ②（此前各轮未做）**：对 W4 已 implemented 的 P_32 MAGNET_SHROOM 实际 `MagnetShroomComponent.Tick` 驱到攻击 Z_22 的 Ladder shield（动态，item=Ladder1），量同一 attack tick 的 RNG 并跟到 3 tick 后，证明 carrying 状态残留；再用 grep 证明 host 的 placed-ladder 钩子 0 实现。
- **新角度 ③**：重新动态复核 R108 的 carrying 吃完恢复（seed 0x4A1D）：1 draw and .79..81。
- 已读：`docs\FIDELITY_GATES.md` 全文；`WORLD5_SCOPE.md` §0/§2.1-2.5/§3.1-3.3；`W5_M3_R105.md`、`R106.md`、`R107.md`、`R108.md` 全文；`INDEPENDENT_W5_M3_REVIEW1/2/3_MECH_R141.md` 全文；`W5_M2_R104.md` 与 `INDEPENDENT_W5_M2_REVIEW15/16/17_MECH_R141.md`（读结论/修复/边界）；`src\Actors\WalkerComponent.cs`、`LadderComponent.cs`、`World4Magnet.cs`、`PlantStackRules.cs`、`ArmorRules.cs`、`FoleyCueTable.cs`、`IActorHost.cs` 相关段；`src\Level\LevelRuntime.Update.cs`、`LevelRuntime.Particles.cs`、`LevelRuntime.Ladders.cs`；`AudioDirector.cs` 的 cue 映射；源 `Zombie.cpp`（291-302, 1209-1211, 4074-4109, 4404-4433, 4649-4657, 6754-6822, 6871-6901, 7044-7055, 8039-8086, 8818-8877）、`Plant.cpp`（1858-1970, 2118-2157, 4477-4543, 4682-4723）、`Projectile.cpp`（779-940）、`PvzpFoley.cpp`（32-103）；`src\Data\Levels\5-3.json` / `5-4.json` 的 pool/allowed/reward；`actors.json` P_32/P_35/Z_22 相关块。
- **未重扫**：4-1 之前 / W4 旧全量；W5 finished replay（deferred，不作 PASS/FAIL 依据）。

## 6. 复现 / 证据索引

```powershell
# 项目根 D:\all\项目\PVZGodotZP；以下 work/... 相对 D:\all\项目\DSH工作区
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r4mech_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r4mech_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5m3r4mech_m2_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5m3r4mech_m2_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5m3r4mech_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5m3r4mech_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo
# 新 FAIL 的仓外 Core scratch（不写主仓，HEAD 621bdb6 的 src\Core,Data,Actors,Simulation + Level\LevelSceneRoute.cs 副本）
dotnet run --project work\w5-m3-review4-mech-r141\scratchcore\W5Review4Probe.csproj -c Debug --nologo
pwsh -NoProfile -File tools\fidelity\CoordinateGate.ps1
pwsh -NoProfile -File tools\fidelity\LevelIdGate.ps1
```

- fresh 官方日志：`runs\w5m3r4mech_800\run.log`、`runs\w5m3r4mech_1280\run.log`、`runs\w5m3r4mech_m2_800\run.log`、`runs\w5m3r4mech_m2_1280\run.log`、`runs\w5m3r4mech_m1_800\run.log`、`runs\w5m3r4mech_m1_1280\run.log`（SHA256 见 §1）；Core `work\w5m3r4mech_core.out`。
- 新 FAIL scratch：`work\w5-m3-review4-mech-r141\scratchcore\Program.cs`（自写，仓外）与 `work\w5-m3-review4-mech-r141\scratch-probe-run.log`（22 行，SHA256 `A0FE3B87B4C2359ACD701C79CE25465BA7A353626FD2D29B2C7AA41D584BBD01`）。该 scratch 只复制主仓 `src\Core,Data,Actors,Simulation` 与 `src\Level\LevelSceneRoute.cs` 到仓外（HEAD 副本），未改主仓任何 production/test 文件。
- 新 FAIL-01 关键行：scratch log `:2-14`（`attackAt=681 … speed 0.28738->0.28738 … rageDrawsTotal8=0`）；代码 `src\Actors\LadderComponent.cs:29-43`、`src\Actors\WalkerComponent.cs:312-315,336-355`；源 `Zombie.cpp:7044-7054,6800-6822,6754-6797,1218-1228,6871-6888`。
- 新 FAIL-02 关键行：scratch log `:15-18`（`hostRngDraws=3 … carry=True … walkAnim=anim_ladderwalk … speed=0.79012`）；代码 `src\Actors\World4Magnet.cs:459-473,523-530,378-390`、`src\Actors\WalkerComponent.cs:868-880,916-920`、`src\Actors\IActorHost.cs:467-478`、`src\Level\LevelRuntime.Ladders.cs:18-25`；源 `Plant.cpp:1917-1929,2118-2157`、`Zombie.cpp:8859-8877`；数据 `src\Data\Levels\5-3.json` pool（MAGNET_SHROOM/无 COFFEE_BEAN、reward=COFFEE_BEAN）、`src\Data\Levels\5-4.json`（pool 有 COFFEE_BEAN、allowed 含 LADDER）、`src\Data\GameData\actors.json:3827`（`nocturnal:true`）。
- R108 复核动态：scratch log `:20-21`（`afterMealGone … 0.80935->0.79644 … drawsThisStep=1`）；官方 fresh `runs\w5m3r4mech_800\run.log:254-258,478`。

## 7. 最终判定

**FAIL — W5-M3 第四轮机制 / 音频席，HEAD `621bdb6`，首通范围：新 FAIL = 2（M3-R4-MECH-01、M3-R4-MECH-02）。** 官方双窗 66/0、R93 136/0、R49 144/0、Core 1970/0 与 gates 均成立；R108 的 carrying 恢复、KERNEL/BUTTER 命中/落地 Foley（含 3 个运行时 ogg 哈希）、Z22 出生 4-draw、DrawButter 公式在 fresh 复核中成立。但（1）普通僵尸“吃中才出现梯子”漏 `StopEating→StartWalkAnim(20)` 的 2 个共享 RNG draw + 变速/重选走动画（5-3 首通可达，动态实测 0 draw）；（2）磁铁 × Z22 梯子：护盾分支残留 carrying 状态/速度/走动画（动态 3 vs 4 draw），已放梯子的 host 钩子 0 实现（5-3 白天磁铁睡眠，5-4 起必现）——按 G5 记产品 FAIL 并附可达性注。按 FIDELITY_GATES §4 打回修复并重跑全部三遍独立验证。本席未改 production/test、未 commit；仓内只新增本文件。
