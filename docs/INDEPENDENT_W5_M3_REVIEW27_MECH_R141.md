# W5-M3 第二十七轮独立验证 — 机制 / 音频（R141）

> 验证日期：2026-12-25。验证者：fresh `w5-m3-review27-mech`（只读机制/音频席，未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review27`。
> 项目：`D:/all/项目/PVZGodotZP`；审定 HEAD=`feed5c4`（commit `feed5c498e8b69aa82c750f1306eea1c37601684`，R128）。开工 `git status --short` 为空；本席未改 production/test/data、未 commit；仓内只新增本文件。
> 范围：只验 **5-3 / 5-2 / 5-1 与近期 R124–R128 改动**，首通。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8.11 deferred；磁力吸 Z22 Ladder 按 §8.12 在 5-3 首通不可自然达，deferred、未修、不声称已修、不计 PASS/FAIL。未重扫 4-1 之前或第四大关旧全量。
> 原版：`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`（下称「源」）。本轮按 lead 收敛指示停止继续扩跑，未建独立 scratch 新场景；新 FAIL 的证据是**源 vs 项目的确定性代码/数据对照**，另有 fresh 官方六跑。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第二十七轮机制 / 音频席（HEAD `feed5c4`，首通范围）：新 FAIL=3。** R128 补齐 Z22 顶层 `death` 数据后，fresh 官方六跑仍全绿（M3 154/0 ×2、M2 142/0 ×2、M1 144/0 ×2、Core 2003/0），但**只验了「有几次 zombie_falling」和「clip/移除总时长」，没有验源要求的时机与两条死亡前置语义**。以下三条均由源行直接推出，第一为硬数据错，第二为共享 RNG 顺序错，第三为死亡中下落缺失：

| ID | 严重度（G） | 摘要 | 源证据 | 项目证据 |
| --- | --- | --- | --- | --- |
| **W5-M3-R27-MECH-01** | 中；G3 音频时机 / G7 | R128 给 Z22 的 `death.fallingSoundTime` 写了普通默认 **0.77**；源的 ZOMBIE_LADDER 明确分支是 **0.62f**。`zombie_falling` 晚约 **18–23 tick**（0.18–0.225 s）才响。 | `Zombie.cpp:9183-9185` `case ZOMBIE_LADDER: aFallTime = 0.62f;`；`9197-9199` `ShouldTriggerTimedEvent(aFallTime)` → `PlayFoley(FOLEY_ZOMBIE_FALLING)`；`9101-9195` 为 non-pool switch。 | `actors.json:14065` `"fallingSoundTime": 0.77`；`ActorInstance.cs:1599-1622` 用 `death.FallingSoundTimeFor(DeathAnimation)`；`ActorDefinitions.cs:1402-1407` primary → FallingSoundTime；`W5M3R128Tests.cs:42` 把 0.77 写成断言。 |
| **W5-M3-R27-MECH-02** | 高；G3 RNG 顺序 | **致死时 LADDER 盾仍挂着**（5-3 的自然途径：Cabbage/Kernel 投掷弹 `BypassShield`，或 `HitsShieldAndBody` 后盾未归零）→ 源 `PlayDeathAnim` 先 `DropShield(1U)`→`DetachShield`→`StartWalkAnim(0)`，先消耗 2 个共享 RNG（速度、Rand(2)）再消耗死亡 rate、Rand(100)。项目跳过 `StartWalkAnim`，只消耗死亡两抽，**少 2 抽且死亡 rate 取自错误的 RNG 位**，此后整条 board RNG 流错位。 | `Zombie.cpp:8959-8962` 无条件盾 DropShield(1U)；`7592-7602` LADDER 分支；`8869-8877` DetachShield：phase NORMAL，非吃→StartWalkAnim(0)；`6760` PickRandomSpeed、`6779` Rand(2)、`6793-6796` anim_walk；之后 `9013` RandRangeFloat(24,30)、`9017` Rand(100)、`9034` 播 anim_death。 | `ActorSimulation.cs:619-630`：`ladderShieldWasAttached` 明确排除 `BypassShield`，且在 ApplyDamage 后**只有** `ShieldHealth<=0` 才 `StartWalkAnim`；致死时 `ActorSimulation.cs:788` 先 `BeginDeath`（`ActorInstance.cs:1553-1559` rate→Rand100），`:796` 才 `DropShieldAtDeath`；`ActorInstance.cs:1411-1419` 该方法只清零字段（无 RNG/无 walk 重掷）。5-3 投掷：`BattleProjectiles.cs:696` `DamageFlagsOnHit => BypassShield`。 |
| **W5-M3-R27-MECH-03** | 中高；G2 死亡动画衔接 | Z22 **爬梯中/下落中被打死**：源 `PlayDeathAnim` 把 HEIGHT_UP_LADDER 转为 HEIGHT_FALLING，之后每个死亡 tick 的 `UpdateDeath` 调 `UpdateZombieFalling`，altitude −1 直到地面；项目死亡后只推 clip/淡出，**altitude 冻结**，整段死亡动画悬在原高度且永不落地。 | `Zombie.cpp:8976-8979` `if (HEIGHT_UP_LADDER) mZombieHeight = HEIGHT_FALLING;`；`9085-9088` `UpdateDeath` 中 `if (mZombieHeight == HEIGHT_FALLING) UpdateZombieFalling();`；`3327-3345` altitude--，<=ground 清回 normal。 | `ActorSimulation.cs:260-264` 死后只 `StepDeath` 并 return；`:471-536` StepDeath 只有 TryTakeDeathFallingCue/AdvanceDeathTimeline；`:364-365` StepFalling 仅在 `IsAlive` 路径；`LadderComponent.cs:74-76` StepClimb 要求 `IsAlive`；`ActorInstance.cs:1520-1576` BeginDeath 不设 Falling、不动 altitude；`StepFalling` 定义 `:1481-1498`。 |

三条均不是「旧全量重扫」：01 是 R128 新增的 Z22 death 数据本身；02、03 是 R128 新启用的 Z22 原版 Death Timeline 在当前 5-3 自然可达路径上的缺口。R128 的 rate 区间、两抽顺序（无前置盾 drop 时）、36 帧、anim_death、CorpseFade、移除、`zombie_falling` 恰一次这些**已被验的锚点本身成立**，但不足以判 R128 PASS。

## 1. 本轮 fresh 官方执行（本席自跑；全部 exit0）

| 项 | 结果 | 日志 / 证据 |
| --- | --- | --- |
| fresh Debug solution build | exit0；0 warning / 0 error（增量，未清 bin） | `work/w5-m3-review27-mech-build.out`；SHA256 `C80F9134979CFB8F2522FF8136A749503F695C15114D5CCD3023F796FA0EE72B`，84 B |
| `dotnet test` Core 全量（`--no-build`） | **2003 passed / 0 failed / 0 skipped** | `work/w5-m3-review27-mech-core.out`；SHA256 `AE9CF472B8961BBCB5E63BDA73E1A2E6D815F5259FB1DC1770555281B487627A`，334 B |
| R105 M3 5-3，800×600 | exit0，**154 pass / 0 fail** | `runs/w5m3r27mech_m3_800/run.log`；SHA256 `E0AA77368430AD566718C38764D1F148EE2C6EEC0AC9F422877C142282CFAFE8`，169911 B |
| R105 M3 5-3，1280×720 Wide | exit0，**154 / 0** | `runs/w5m3r27mech_m3_1280/run.log`；`8F74AE43935AF133BE6F2C597A472976FEB1426C11306C01F90850D15CA7FABC`，169412 B |
| R93 M2 5-2，800×600（r13data 口径，不注入 locale） | exit0，**142 / 0** | `runs/w5m3r27mech_m2_800/run.log`；`FBACB6480F91C1E97CBE9795BCD45FE2ECAC88BA0A75FDBEA6515DB142BB79DB`，635275 B |
| R93 M2 5-2，1280×720 Wide | exit0，**142 / 0** | `runs/w5m3r27mech_m2_1280/run.log`；`4089BF7577374A208F0170C410417CE13AE9AECE64F80823C95C04243EC77396`，636634 B |
| R49 M1 5-1，800×600 | exit0，**144 / 0**；VALUES 91/0；digest `9C054AD5209480E2` len1068 | `runs/w5m3r27mech_m1_800/run.log`；`12846A56B6C2A9E2916EB361A285D8A5A525B057731A9D0E02EF652D0D184702`，428936 B |
| R49 M1 5-1，1280×720 Wide | exit0，**144 / 0**；VALUES 91/0；digest 同 800 | `runs/w5m3r27mech_m1_1280/run.log`；`DBA0E74C4F0D373EBF88D09282B81F361637BCD1DCCBE710BD791F6BA7422ACD`，429276 B |
| CoordinateGate / LevelIdGate | PASS 205 files / PASS 185 files（exit0） | `work/w5-m3-review27-mech-coord.out`、`work/w5-m3-review27-mech-levelid.out` |
| `git diff --check HEAD` | exit0，空 | — |

命令（DSH工作区）：`work/r142-chooser-rerun.ps1 -Tag <tag> -Locale en -Resolution <800x600|1280x720> [-Wide] -Scene res://src/Dev/{R105W5M3Probe,R49W5M1Probe}.tscn -NoBuild`；M2 用 `work/r142-chooser-rerun-r13data.ps1` + `res://src/Dev/R93W5M2Probe.tscn`。六个日志 summary 分别为 `R105M3 … pass=154 fail=0`、`R93M2 … pass=142 fail=0`、`R49 … pass=144 fail=0`；无 `^R(49|93M2|105M3) FAIL` 前缀行。

注：本轮 **未** 自跑 validate-data / selftest / golden / capability；未做自然 20 波、未做听感（探针 `--mute`，只证 CueLog/时机/RNG）。官方 R128 pin 只断言 `r128Cues.Count(c => c == "zombie_falling") == 1`（`src/Dev/R105W5M3Probe.cs:1005`）与 `removedAt == clipTicks+99`；`tests/PVZGodotZP.Core.Tests/W5M3R128Tests.cs:41-42` 只校验 cue 名并把 0.77 写成期望。因此六跑全绿不覆盖上述三条。

## 2. 新 FAIL 详细推导

### 2.1 W5-M3-R27-MECH-01（必改）：Z22 falling cue 时间 0.77 → 0.62

- 源 `Zombie::UpdateDeath` 的 `aFallTime` switch（`Zombie.cpp:9104-9195`）为不同 zombie type 单独赋值：LADDER 在 `case ZOMBIE_LADDER:` `9183-9185` 得 **0.62f**，不是普通僵尸 default 的 0.77/0.71/0.788（后者仅 `NORMAL/FLAG/TRAFFIC_CONE/PAIL/DOOR/...` 的 `9116-9139` 分支）。然后 `9197-9199`：`if (aFallTime > 0 && aBodyReanim->ShouldTriggerTimedEvent(aFallTime)) PlayFoley(FOLEY_ZOMBIE_FALLING)`。
- 源 `PlayDeathAnim` 的 **rate** 才是走普通 else：`8981-9014` LADDER 不在任何特殊 case → `RandRangeFloat(24.0f,30.0f)`；之后 `9016-9017` 无条件 `Rand(100)`（无 anim_death2 也抽），`9034` `PlayZombieReanim("anim_death", PLAY_ONCE_AND_HOLD, 20, rate)`。R128 把这些做对了；但把 **UpdateDeath 的 fall time** 也当成普通 default 0.77，是取错源行。
- 项目 `ActorInstance.cs:1610` 取 `death.FallingSoundTimeFor(DeathAnimation)`；`ActorDefinitions.cs:1402-1407` 对 `anim_death` 返回 `FallingSoundTime`；数据 `actors.json:14065` 为 0.77。`alternativeFallingSoundTime:0.71`、`superLongFallingSoundTime:0.788` 因无 anim_death2/superlong track 不会走，不影响本条。
- 影响量化：`T % .62` 与 `.77` 的差为 `0.15 × clip 时长`；36 帧 @24..30fps → clip 120..150 tick，差约 **18–22.5 tick（0.18–0.225 s）**，cue 触发晚一整个落地的听觉点。此时机由 R128 的随机 rate 决定但**与 seed 无关，永远偏晚**。
- 修复建议：`actors.json` Z22 `death.fallingSoundTime = 0.62`（同时改 evidence 文案）；把 `W5M3R128Tests` 的 0.77f 期待纠正为 0.62f，并在 R105/R128 pin 中增加「cue 出现 tick / 归一化 anim time 落在 0.62」的断言，而非只 count。

### 2.2 W5-M3-R27-MECH-02（必改）：致死且盾未在本次伤害中归零时，源 DropShield→StartWalkAnim 的两抽被漏掉

源 `Zombie::PlayDeathAnim` 顺序（`Zombie.cpp:8907-9034`）：
1. `AttachmentReanimTypeDie`、`StopEating()`（8956-8957；正在吃则 StopEating→StartWalkAnim(20) 另有两抽，是既有 R120/R121 已覆盖路径）；
2. **`if (mShieldType != SHIELDTYPE_NONE) DropShield(1U);`（8959-8962）**。LADDER：`DropShield` `7592-7602` → `DetachShield()`；`DetachShield` `8859-8877` 对 LADDER `ReanimShowPrefix("Zombie_outerarm", NORMAL); mZombiePhase = PHASE_ZOMBIE_NORMAL;`，非 `mIsEating` → **`StartWalkAnim(0)`（8876）**；`StartWalkAnim` 先 `PickRandomSpeed()`（6760 → `RandRangeFloat(.23,.37)` 一抽），非 carrying 分支 `Rand(2)`（6779，LADDER 无 anim_walk2 也照抽）。**即 2 个共享 RNG 抽**；
3. 然后才是 `mZombiePhase = DYING`（8970）与 rate `RandRangeFloat(24,30)`（9013）、无条件 `Rand(100)`（9017）、`PlayZombieReanim`（9034）。

项目路径：
- `ActorSimulation.ApplyDamage` 在 `actor.ApplyDamage(...)`（:628）之后，仅当 `ladderShieldWasAttached && ShieldHealth <= 0 && ShieldType == 0 && !wasEatingBeforeShieldDrop` 才 `StartWalkAnim`（:629-630）。但 `ladderShieldWasAttached`（:619-621）要求 `ShieldType==3 && ShieldHealth>0 && (normalMowerDrop || amount>0 && !flags.HasFlag(DamageFlags.BypassShield))`。
- 因此以下两种「**致死但盾还在**」的路径都不走 :630：`BypassShield` 致死（盾 500 不动），或 `HitsShieldAndBody` 致死但该击后盾仍 >0（部分扣盾，身体死亡）。随后 `:788` 调 `actor.BeginDeath(host)`：`ActorInstance.cs:1553-1559` 立即抽 rate + `Rand(100)`；`:796` 才 `DropShieldAtDeath()`，而 `ActorInstance.cs:1411-1419` 只 `ShieldHealth=0; ShieldType=0;`，既不重掷 Speed/WalkAnimation，也不抽 RNG。结果共享 RNG 序列 **少两次 Next**，死亡 rate 是源第 3 抽而项目是第 1 抽，之后抽到的值及整条 board RNG 流错位。

5-3 自然可达（不是只 probe flag）：5-3 卡池有 CABBAGE_PULT、KERNEL_PULT（`R105W5M3Probe` 的 `Chosen` 及前轮真实真窗均用），其投掷弹类 `LobbedProjectile`（`BattleProjectiles.cs:680-696`）`DamageFlagsOnHit => DamageFlags.BypassShield`（:696）；KERNEL 的黄油同样走此。Z22 携 LADDER 盾 500 时被 Cabbage/Kernel 连续命中：每次 **绕过盾**只扣 body 500；到 body 归零那一下，Z22 仍 shield=500/type3/carrying（除更早的 normal 伤害）；源按上序先抽 speed+Rand2 再 rate+Rand100，项目只抽 rate+Rand100。该差异还会在 `Speed`/`WalkAnimation` 上可见：源已重掷为普通 .23–.37 / anim_walk，项目仍是携带时的 .79–.81 / anim_ladderwalk（之后 death clip 覆盖显示，但 RNG 后果持续全关）。

修复方向（供制作席）：致死路径在 `BeginDeath` **之前**补做 `PlayDeathAnim` 的 `DropShield(1U)` 等价的 RNG/walk/盾清（并且只能用于致死且 `HasOriginalDeathTimeline`、非 ImmediateBodyRemoval/MowerSquash；不要把正常 `TakeShieldDamage` 非致死 BypassShield 的 R127 禁区重新打开），或把 :796 的死亡 DropShield 移到 BeginDeath 前并按源调用 StartWalkAnim。同时更正 `DropShieldAtDeath` 现在无 RNG 的职责。

### 2.3 W5-M3-R27-MECH-03（必改）：Z22 爬梯/下落中死亡，死亡时间线不更新 altitude

- 源 `Zombie::PlayDeathAnim` `8976-8979`：`if (mZombieHeight == ZombieHeight::HEIGHT_UP_LADDER) mZombieHeight = ZombieHeight::HEIGHT_FALLING;`；`UpdateDeath` `9085-9088`：每个 dying tick 若 `HEIGHT_FALLING` → `UpdateZombieFalling()`；`3327-3345`：`mAltitude--` 每 tick，直到 `<= aGroundHeight` → clamp、`mZombieHeight = HEIGHT_ZOMBIE_NORMAL`。所以 Z22 在 LADDER 上被打死时会从当前高度一路下落，死亡 clip 与下落同时进行（屋顶普通行 ground=0）。
- 项目：`ActorSimulation.Step` 的 `!actor.IsAlive` 分支（:260-264）直接 `StepDeath` 并 return；`StepDeath`（:471-536）只做 TryTakeDeathFallingCue → AdvanceDeathTimeline → remove，**没有调用 StepFalling**（`StepFalling` 只在 alive 路径 :364-365；定义 :1481-1498）。`LadderClimbRules.StepClimb` :76 因 `!actor.IsAlive` 立即 return；`ActorInstance.BeginDeath` :1520-1576 也没有把 `LadderClimbActive`/`Falling` 转成 FALLING 或触碰 `Altitude`。故源应每 tick −1 的 altitude 恒为死亡瞬间值（例如 20tick 后仍 20 多），死亡 clip 播完到移除 (~clip+99tick) 一直悬空；随后才移除，全程无落地帧。
- 自然可达：5-3 第一只 Z22 放梯后脱离盾（shield0）并爬梯（`LadderClimbActive`、`Altitude` 0→90）；爬升中 Cabbage/Kernel/Pea 的普通或 Bypass 伤害杀 body500 即可。官方 R105 的 R126 仅测「爬梯中打空 500 盾、仍存活继续爬到90再 Falling」，R128 新 pins 只测地面 row0 lethal；**无任何 pin 覆盖「爬梯中被打死」**，所以全绿不反证。
- 修复方向：致死时若 `LadderClimbActive`（或已 Falling），在死亡路径每 tick 执行与 `UpdateZombieFalling` 相同的 altitude 递减并落回 0（并保持源不受 butter/冰冻结 gate 的 UpdateDeath 顺序—源 `UpdateDeath` 在 dying 分支无条件做 `UpdateZombieFalling`）；补 pin 记录死亡起始 altitude>0、20 tick 后 altitude 降低、最终 0 与 draw offset。

## 3. R127 partial shield 回归与旧链

- fresh R105 M3 双窗 154/0 含上一轮 150 条旧 pins 及 R127 partial shield 行（20/100/200/60/80/17 + DoesntCauseFlash3 等），两窗都无 `R105M3 FAIL` → 官方覆盖的 R127 回归未见破坏。
- 但本轮未另写 R127 新边界 scratch（lead 收敛）；且 MECH-02 正是 R127 的 `ladderShieldWasAttached` 守卫在「致死 + 盾未归零」组合下的新缺口，说明 R127 回归 PASS 只覆盖非致死路径。
- 5-2 R93 双窗 142/0、5-1 R49 双窗 144/0（VALUES 91/0，digest 与既往相同 `9C054AD5209480E2` len1068）→ 未改区域无回归。R128 只动 `actors.json` Z22 `death`、R105 probe、Core 测试与 docs；没有改其它角色。

## 4. 附注（低优先、非本轮新增 FAIL 计数，备查）

- **hold/fade 的 1 tick 边界**：项目 `AdvanceDeathTimeline`（`ActorInstance.cs:1630-1656`）在 `DeathTicks` 达 `DeathAnimationTicks` 的**同一 tick** 置 `CorpseFade=100` 并立即减到 99（移除为 clipTicks+99）。源同一 tick `Zombie::Update` 先 `UpdateDeath`（`4340-4344`）再在末尾 `UpdateReanim`（`4400` → `Reanimator.cpp:427-465` 才把 `mLoopCount` 置 1）；所以源下一 tick 的 `UpdateDeath` 才见 `mLoopCount>0`、`mZombieFade=100`（`9287-9290`）随后 `Update` 同 ticking 减到 99（`4387-4393`），源 removable 为 **clipTicks+100** 而非 +99。本轮因前 26 轮已多次按项目「同 tick 递减」约定验收、且 lead 要求收敛，仅将此作为源对照备查，不计新 FAIL。若修，统一改 `AdvanceDeathTimeline` 的 fade 起始延后 1 tick 时须同步所有死亡 pins（Z_01/Z_07/Z_12/Z_15/Z_20 等），影响范围大。
- **CorpseAlpha 的取整**：源 `5140-5142` `std::clamp(255*mZombieFade/10,0,255)` 是整数 alpha（fade=1 为25/255≈.098，fade=5 为127/255≈.498），项目 `ActorInstance.cs:1801-1810` 返回 `CorpseFade/10f`（fade=1 →.1, fade=5 →.5），呈现像素可能差 1–2 级。非 R128 新代码、本轮不实测不计数。
- **R128 的 probe-only cleanup 等待**（`R105W5M3Probe.cs:714-716` 等）只等死亡 actor 清场，未改 production；其存在本身说明新死亡时间线约 218–249 tick 已生效，但也让旧断言仍全绿。

## 5. 证据边界 / 未做

- 本轮实际读：`FIDELITY_GATES.md` 全文；`WORLD5_SCOPE.md` §0、§8.11/§8.12（及关键行）；`W5_M3_R128.md` 全文；`W5_M3_R127.md` 指针与 R126/R124/R120/R123 相关段、`REVIEW26_MECH` 全文及 REVIEW25/24 的部分；源 `Zombie.cpp` 的 `PlayDeathAnim`/`UpdateDeath`/`DropShield`/`DetachShield`/`StartWalkAnim`/`UpdateZombieFalling`/`UpdateReanim`/`Update`/`Reanimation::Update`；项目 `actors.json` Z22 death、`ActorInstance.cs` death 段、`ActorSimulation.cs` ApplyDamage/StepDeath、`WalkerComponent.cs` StartWalkAnim/PickRandomSpeed、`BattleProjectiles.cs` lobbed、`ActorDefinitions.cs` DeathDefinition、`R105W5M3Probe.cs` R128 段、`W5M3R128Tests.cs`。**未逐字读完** R105–R128 的全部 24 份逐轮 docs 与 REVIEW1–26 三席全部文件（仓内无 `W5_M3_R105-R128.md` 单文件；lead 收敛指示）。
- 未跑 natural 20 波/奖励/存档/通关；未跑 validate/selftest/golden/capability；未做 HD/全屏第三窗或真实听感（`--mute`，仅 CueLog/RNG/state）。
- 新 FAIL 01 是数据与源常量直接不符（可静态判定）；02、03 是**源 vs 项目代码路径**的确定性对照，本轮未及构建独立 scratch 场景复现（lead 指示立即收敛）；bounded 证据为上面 file:line。建议制作席修复后至少补：① Z22 falling cue tick 在 0.62 交叉后的下一 tick、不在 0.77；② `BypassShield` 致死仍持 LADDER 盾时 RNG 推进=4 抽且 rate 是第3抽；③ 爬梯中致死 altitude 逐 tick −1 到 0。
- 工作树：本轮只新增本文件；`docs/INDEPENDENT_W5_M3_REVIEW27_DATA_R141.md` 是并行 DATA 席新增，非本席。无 production/test/data 改动、无 commit。

## 6. 最终判定

**FAIL — W5-M3 第二十七轮机制 / 音频席（HEAD `feed5c4`，首通范围）：新 FAIL=3（W5-M3-R27-MECH-01/02/03）。** R128 解决了「Z22 没有 death timeline、无 rate/Rand100、legacy 12fps」的主问题，官方 fresh 六跑全绿，但 Z22 的 `fallingSoundTime` 取错（0.62→0.77）；致死时盾未归零的场景漏掉 `PlayDeathAnim → DropShield(1U) → DetachShield → StartWalkAnim(0)` 的 2 个 RNG 抽并把死亡 rate 放在错误 RNG 位；爬梯/下落中死亡不更新 altitude，尸体悬空不落地。按 `FIDELITY_GATES` §4「发现任何一处 → 打回修复 → 重新跑三遍独立验证」，本轮不通过，需回制作席修后开启下一轮 fresh 三席。