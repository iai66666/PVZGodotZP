# W5-M3 第二十七轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证日期：2026-12-25。验证者：fresh `w5-m3-review27-data`（未参与 W5-M3 制作；只读数据 / 交互 / 预览席）。
> Timeline：`tree=tree-e9fc03cd373e4dd5`；`task=w5-m3-review27`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`feed5c498e8b69aa82c750f1306eea1c37601684`（`feed5c4`，R128）。开工 `git status --short` 为空；本席未改 production/test/data、未 commit，仓内只新增本文件（另见同轮其他席产物）。
> 证据根=`D:\all\项目\DSH工作区`（下文相对路径默认此根）；本轮 scratch=`work\w5-m3-review27-data-r141`；原版源=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 范围：只验 **5-3 / 5-2 / 5-1 与 R124–R128 近期改动**，**首通**。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8.11、磁力吸 Z22 Ladder 按 §8.12 **deferred 到 M4 前**，未修、不声称已修、不计 PASS/FAIL。未重扫 4-1 之前或第四大关旧全量。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第二十七轮 数据 / 交互 / 预览席（审定 HEAD `feed5c4`，首通范围）：本轮新 FAIL = 3。** R128 的 rate/Rand100 两抽、36 帧 `anim_death`、rate 24..30、ceil ticks、hold+fade 移除、legacy auto 停用均成立；R127 partial shield 回归成立。但 R128 新写入的 Z22 下落音效截止时间不是 Ladder 的源值；并且在 R128 新启用的死亡时间线上，爬梯中被致死的 Z22 仍悬空不落地。另在 5-2 范围顺带证实 Z05 的同类下落时间字段也是错的（既有）。

| 新 FAIL | 严重度 / 角度 | 归属 | 一句话 |
| --- | --- | --- | --- |
| **W5-M3-R27-DATA-01** | 中（G3 音频时机；数据） | **R128 新引入** | `Z_22.death.fallingSoundTime=0.77`，但源 `UpdateDeath` 的 `ZOMBIE_LADDER` 专属 `aFallTime=0.62`（普通 NORMAL 才是 0.77）。两个新 seed 的 800×600 真窗实测 `zombie_falling` 分别晚 **20 / 19 tick**（约 0.20 s）。 |
| **W5-M3-R27-DATA-02** | 中（G2 状态/死亡时间线） | R128 死亡时间线缺口（既有路径，非 R128 回归） | 爬梯中被普通致死：源 `PlayDeathAnim` 8976-8979 先把 `HEIGHT_UP_LADDER` 转 `HEIGHT_FALLING`，`UpdateDeath` 9085-9088 每 tick 调 `UpdateZombieFalling`（3327-3345，-1/tick 至地）；项目 `Falling=False`、`LadderClimbActive=True`、`Altitude=6.4` 直到 110 death ticks 仍冻结，死亡 clip 悬空播放。 |
| **W5-M3-R27-DATA-03** | 中低（G3；5-2 范围内既有） | 5-2 `Z_05`，非 R128 引入 | `Z_05.death.fallingSoundTime=0.77`，源 `UpdateDeath` 的 `ZOMBIE_POLEVAULTER` 专属 `aFallTime=0.68`（9142-9144）。两个新 seed 实测 `zombie_falling` 各晚 **9 tick**。 |

- **R128 的主时间线数据成立**：`Z_22.death` 为 `anim_death` 36f、rate 24..30、无 alternative/water clip、hold 100/pool 10/fadeAlpha 10、`fallingSoundCue=zombie_falling`；fresh 官方双窗 `R128` 行 PASS（`:890,:898`）；本席 scratch 也在两个新 seed 独立复验 `clipTicks=ceil(36/rate*100)`、实际 `removeStep == clipTicks + 99`（`:232,:459`）。**但 `fallingSoundTime` 填了 0.77，导致音效时点错**；官方 R128 pin 只数 `zombie_falling` 出现 1 次（`R105W5M3Probe.cs:1005` 的 `fallingCueCount==1`），没有 pin 触发 tick / 分母，所以 154/0 抓不到。
- **R127 回归成立**：fresh 双窗 R105 各 **154/0**；`:884-885` R127 fresh Z22 carrying 连打 20/100/200/60/80/17（sum477 leaves23）+ DoesntCauseFlash3 leaves20：partial 只扣盾、carry/type3/步态/游标/组不变、board RNG 仅 `shield_hit` Foley 一次、无额外 StartWalkAnim；下一 active tick 从 pre 续走。
- 新方法：① 不看“有 cue”而量 **cue 触发 tick vs clipTicks**，用 Z01 两种 clip（`anim_death` 0.77 / `anim_death2` 0.71）做 harness 校准；② 把 `R128` 的死亡案例从地面 carrying 扩到 **爬梯中途被致死**，逐 tick 量 `Altitude/Falling/LadderClimbActive`；③ 同法量 5-2 allowed `Z_05` 的 cue 字段。三法都是本轮首次。

## 1. 本轮 fresh 主仓官方实跑（本席自跑）

首跑 M3 800 的 runner 内 `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` exit0：`runs\w5r27data_m3_800\build.log`（86 B，SHA256 `C325605F21066DCE7AD4FC2B253B45A0702B8F257EA8B3DC0D737C5B749D707C`，0 errors / 255 warnings）；其余五跑 `-NoBuild`。M3/M1 用 `work\r142-chooser-rerun.ps1 -Locale en`；M2 沿用前轮同口径的 locale-neutral `work\r142-chooser-rerun-r13data.ps1`。全部 exit0。

| 探针 / 窗口 | 结果 | 日志（相对 `D:\all\项目\DSH工作区`） / 字节 / SHA256 |
| --- | --- | --- |
| R105 M3 5-3 800×600 | **154 pass / 0 fail**；SUMMARY `:900` | `runs\w5r27data_m3_800\run.log` / 169883 / `F8BFEA8F8C3C30D95EC8222035FE6B750A887C30ECC711922F077225EC9CFBB6` |
| R105 M3 5-3 1280×720-Wide | **154/0**；`:900` | `runs\w5r27data_m3_1280\run.log` / 169214 / `4AA7C96B2F3CFCCA6C47AF41810CAA1A0A5896C93ECA5A961DE8F8FE2E1D1924` |
| R93 M2 5-2 800×600 | **142/0**；`:3318` | `runs\w5r27data_m2_800\run.log` / 635240 / `41E0CEE1B4333360CA963C4E57D4612FFCC46DDD1AAF58EDF26D6DBBE7ECCDBE` |
| R93 M2 5-2 1280×720-Wide | **142/0**；`:3326` | `runs\w5r27data_m2_1280\run.log` / 635828 / `97B04B09A7BF14FC98E5312058873EF4179F4BF5A5DFB7477B7E3C54B8A93B5D` |
| R49 M1 5-1 800×600 | **144/0**；`:2414`；VALUES **91/0** `:536` | `runs\w5r27data_m1_800\run.log` / 428739 / `D8B948AFD798BEF98B99EC8CF8CC2EF2EE3D123D2911BDD88E62F8638DA235EA` |
| R49 M1 5-1 1280×720-Wide | **144/0**；`:2414`；VALUES **91/0** `:536` | `runs\w5r27data_m1_1280\run.log` / 428752 / `4FDF7B9F13322D8AFAC55169395D08A154474847F64A8ECD55D5B5F27D9434E0` |

5-1 双窗 VALUES 同值：`potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`（两窗 `:536`）。

### 1.1 5-3 数据 / route / 预览（800 行号；1280 同号同值）

- `:16`：`5-3 data v3 roof rows5 playable0..4 cap levelScene index43 area5 sub3 chooser10 required6 pool35`。
- `:17`：pool35 = 5-2 pool34 + KERNEL_PULT，尾三 `[CABBAGE_PULT,FLOWER_POT,KERNEL_PULT]`，COFFEE_BEAN 不在池；reward COFFEE_BEAN / next 5-4。
- `:18`：allowed 仅 `ZOMBIE,CONEHEAD_ZOMBIE,LADDER_ZOMBIE`；20 波、flag `[9,19]`；LADDER intro 恰 `[10,19]`；b10 forced LADDER；b19 missing CONEHEAD。
- `:19`：roof intro 8380 / 5 keyframes / house `PLAYERS_ROOF` / street `[Z_01,Z_02,Z_22]` / capacity 10 / chooseyourseeds / noDave；music `grazetheroof`；background5 / slots6；15 预置花盆 cols0..2。
- `:20`：only `5-1,5-2,5-3` routed among 5x；5-4..5-9 仍未；5-10 cap false。

### 1.2 R128 官方 fresh 双窗行（800 行号；1280 同号同值）

- `:889-890` direct setup/result：rate `29.03362`、expectedRate 同、`rand100=28`、`clip=anim_death`、`ticks=124=ceil(36/29.03362*100)`；`rngBefore=12991526094336354739`、`rngAfter=12991528293359611161`、`expectedAfter` 同，且 before≠after（即 rate 浮点 + 无条件 Rand(100) 两抽；本席同时读 `ActorInstance.cs:1549-1572` 确认 `DeathStarted`、`NextFloatRange` 后紧接 `NextBelow(100)` 的顺序）。
- `:895,898` actual partial100→lethal1000000：`rate=27.493103`、`clipTicks=131`、`clip0=anim_death`、`AutoAdvance=false`、10t 后 `midCursor=2.6729405`（≈10*rate/100=2.7493103）、`removedAt=230=131+99`、`DeathTicks=230`、`fade=0`、`cues=[shield_hit,zombie_died,zombie_falling]`、`fallingCueCount=1`；shield0/carry false。
- 重读 `ActorSimulation.cs:525-535`：`TryTakeDeathFallingCue` 在 `AdvanceDeathTimeline` 之前；其内容 `ActorInstance.cs:1599-1622` 的 `eventTime = death.FallingSoundTimeFor(DeathAnimation)`（`:1610`）就是本次错字段。
- 重读 `assets_local/generated/startup_slice/reanim/json/Zombie_ladder.json`：`animations.anim_death.start=96,end=131,frame_count=36`；仅 `anim_death` 一个 death 轨，无 `anim_death2` / `anim_superlongdeath` / `anim_waterdeath`。

### 1.3 R127 回归官方 fresh 双窗行

- `:884` setup fresh Z22 carrying row0；`:885` PASS：partial 20/100/200/60/80/17 + DoesntCauseFlash3；`preClip=anim_ladderwalk preCursor=2.7692056 frame=2 frac=.7692056 local=2.7692056`；每笔仅扣盾、carry/type3/speed/游标/组 `1/2/2/0` 保持；普通 hit 的 board RNG 变化仅为 `shield_hit` Foley 计划（LastFoleyRngHashBefore/After），DoesntCauseFlash partial RNG 全等；下一 active tick 从 pre 游标续走不是0。两窗 154/0。

## 2. 新 FAIL 详证

### 2.1 W5-M3-R27-DATA-01（中；G3；R128 新引入）— Z22 落地音效时点：0.77 是普通默认，Ladder 源值是 0.62

**源应然（`work/pvz_research/_src/PvZ-Portable/src/Lawn/Zombie.cpp`）**

- `Zombie::UpdateDeath()` `:9179` 起是 `switch (mZombieType)` 的 **per-type** `aFallTime`。`ZOMBIE_LADDER` 专属 `:9183-9185`：`aFallTime = 0.62f; break;`。只有 `ZOMBIE_NORMAL/FLAG/CONE/PAIL/DOOR/…` 的 `:9116-9140` 才用 `anim_superlongdeath ? 0.788 : anim_death2 ? 0.71 : 0.77`。LADDER 不走那条普通分支（它在 switch 里显式列在 9183）。
- `:9197-9203`：`aFallTime > 0 && aBodyReanim->ShouldTriggerTimedEvent(aFallTime)` 时 `PlayFoley(FOLEY_ZOMBIE_FALLING)`（本角色无 Gargantuar 的第二声）。
- 因此 Z22 普通死亡（`anim_death` 36f，rate 24..30）的落地 cue 应在 **0.62 归一化时间**触发，约 `0.62*clipTicks`。R128 的 rate/Rand100 等 `PlayDeathAnim` 源码抄对了，但把 `UpdateDeath` 的 `aFallTime` 误当“普通默认 0.77”。

**项目现状（file:line）**

- `src/Data/GameData/actors.json:14065`：Z22 `death.fallingSoundTime: 0.77`（另 `:14066 alternativeFallingSoundTime: 0.71`、`:14067 superLongFallingSoundTime: 0.788`；因无 alt/super 轨，实际只用 `fallingSoundTime`）。`:14068` 的 evidence 也明写 “at default 0.77”。
- `src/Actors/ActorDefinitions.cs:1388-1390` 默认三值；`:1402-1407 FallingSoundTimeFor(animation)` 只按 anim_superlongdeath / AlternativeAnimation 分，不按僵尸类型。
- `src/Actors/ActorInstance.cs:1610`：`var eventTime = death.FallingSoundTimeFor(DeathAnimation);`；`:1615-1622` 按 `[last,current)` 半开区间触发一次；`src/Actors/ActorSimulation.cs:528-529` 调 `host.PlayCue(fallingCue)`。所以数据 0.77 直接决定实际触发 tick。

**本席独立 scratch 真窗实测（800×600，两个新 seed，`work\w5-m3-review27-data-r141\runs\w5r27d_scratch_800\run.log`）**

| 样本 | rate/frames/clipTicks | 实际 cueStep | 数据 0.77 预期 tick | 源 Ladder 0.62 预期 tick | 晚 |
| --- | --- | ---: | ---: | ---: | ---: |
| `R27Z22DeathCueA` seed 2026123101，`:232-234` | 26.475067 / 36 / 136 | **106**（fraction .7794118） | 106 | **86** | **+20 tick** |
| `R27Z22DeathCueB` seed 2026123102，`:459-461` | 28.410397 / 36 / 127 | **99**（fraction .77952754） | 99 | **80** | **+19 tick** |

- 同一 harness 的 **Z01 校准 PASS**：`:225` seed A `anim_death2`（0.71）rate28.641546 frame33 ticks116 → cueStep83 == expectedByClock83，removeStep215==116+99；`:452` seed B `anim_death`（0.77）rate28.58917 frame39 ticks137 → cueStep107 == expectedByClock107，removeStep236==137+99。说明计 tick 的 harness 是可靠的、且普通 Z01 的 0.77 确为正确（Ladder 是例外）。
- 两样本 Z22 的 `removeStep=235`（=136+99）与 `226`（=127+99）、主 timeline PASS（`:232,:459`）；**即只有 cue deadline 一项错**。本条 A/B 各 2 条 FAIL：`:233-234`、`:460-461`。
- 影响：Z22 普通致死（5-3 首通 allowed Z_22，intro 10/19，可被普通/爆炸/小推车等致死）落地声每只晚约 **0.19–0.20 s**（19–20 个 100Hz tick，对应 clip 的 0.77−0.62=0.15 比例；rate 随机会使绝对 tick 微变），不是纯观感。R128 的 Core/官方 pin 只断言 `zombie_falling` 出现 1 次（`src/Dev/R105W5M3Probe.cs:1005` 的 `fallingCueCount==1`），未断言 tick、未断言 `FallingSoundTime`。
- **修法方向（未改码）**：把 Z22 `death.fallingSoundTime` 改为 `0.62`（若沿用目录里非默认类型三字段同值的惯例，可把 alt/super 也置 0.62；因无 alt/super 轨，实际只读主字段）；加 Core/真窗 pin：event tick == `R27ExpectedCueTick(36,rate,0.62)`，并保留一个普通 Z01 0.77 的正控。

### 2.2 W5-M3-R27-DATA-02（中；G2；R128 死亡时间线缺口，非 R128 回归）— 爬梯中途致死 Z22 不转 Falling、Altitude 冻结悬空

**源应然**

- `Zombie::PlayDeathAnim` `:8976-8979`：`if (mZombieHeight == ZombieHeight::HEIGHT_UP_LADDER) { mZombieHeight = ZombieHeight::HEIGHT_FALLING; }`。
- 同函数 `:9085-9088`（`UpdateDeath`）：`if (mZombieHeight == HEIGHT_FALLING) UpdateZombieFalling();`。`UpdateZombieFalling` `:3327-3345`：每 tick `mAltitude--`，≤0 归零并置 `HEIGHT_ZOMBIE_NORMAL`。
- 故爬梯中（`mZombieHeight=HEIGHT_UP_LADDER`）被普通致死后，**死亡是真实下落**：每 tick -1 直到地（屋顶地面高度 0），不是继续爬、也不是停在半空。该死亡 phase 的 `UpdateActions` 不再调用 `UpdateClimbingLadder`（它由 `mZombieHeight==HEIGHT_UP_LADDER` 驱动）；clip 仍按 R128 的 `anim_death` rate/时间线播放。

**项目现状（file:line）**

- `src/Actors/ActorInstance.cs:1520-1575 BeginDeath()` 只设 `DeathStarted/DeathRateFps/DeathAnimation/DeathTicks`，**没有** 读取 `LadderClimbActive` / `Falling` / `Altitude`（Z22 的 `HEIGHT_UP_LADDER` 对应 `LadderClimbActive`）。
- `src/Actors/LadderComponent.cs:76 StepClimb` 以 `!actor.IsAlive` 早退（死亡后不再爬，正确），但 `:82-84,:91-94` 的 `Falling=true` 只在活着的 `StepClimb` 里发生；`ActorSimulation.cs:364-365` 的 `StepFalling` 同样被 `actor.IsAlive` 限定，`ActorSimulation.cs:471-536 StepDeath` 里没有高度处理；`ActorInstance.cs:1630-1657 AdvanceDeathTimeline` 也没有。结果是死亡期间 `Falling=false`、`LadderClimbActive` 仍 true、`ComponentOwnsWalk` 仍 true、`Altitude` 不减少。

**本席独立 scratch 真窗实测（seed 2026123111；同一 `run.log`）**

- `:677-680` 真窗 5-3 Battle 种 WALL_NUT(2,0)，spawn Z22#1 then real `rt.Step` 到 `HasLadderAt(2,0)=True`（placed=274 步），Z22#1 盾已0；`:688` 对 #1 的 1_000_000 Normal 致死走 R128 新 timeline 并 `removedAt=226` 移除，**梯子仍在(2,0)、WALL_NUT仍活**。
- `:690-692` spawn Z22#2 进入真实已有梯攀爬：`climbAt=223`，`carry=True shield=500/3 col=2`，再走8步后 `alt=6.4000006 climb=True own=True shield=500/3 clip=anim_ladderwalk`。
- `:696` 中段普通致死 `ApplyDamageToActor(1_000_000,Normal)`：`alive=False phase=Dying deathStarted=True deathAnim=anim_death clip=anim_death shield=0 carry=False alt0=6.4000006 altAfterHit=6.4000006`（R128 主 timeline 已正常建起）。
- `:697` FAIL：`Falling=False LadderClimbActive=True ComponentOwnsWalk=True altitude=6.4000006 deathTicks=0`。源应已经 `Falling=True` 且不再 climb-active。
- `:698` FAIL：10 个死亡 tick 后 `altAfter10DeathTicks=6.4000006`，源按 3327-3345 应为 `max(0, 6.4-10)=0`、`Falling` 已回落为 false。项目 `DeathTicks=10, Falling=False, climb=True`。
- `:699` FAIL：再走到 110 death ticks，`finalAlt=6.4000006` 仍未下降，clip 仍 `anim_death`（`removed=False` 此时正常，因为 clipTicks+99 尚未到；本条不主张未移除，只主张高度冻结）。
- 呈现使用 `PlantZombieActors.cs:1968` `Sprite.SetAltitude(State.Altitude)`，所以这不是只读字段：**整段死亡动画/sprite 悬在 alt6.4，不落地**，与源 `UpdateZombieFalling` 偏差；5-3 首通真实可达（WALL_NUT 上放梯后 Z22 爬梯时被 KERNEL/CABBAGE/BUTTER 等普通伤害致死；本测试用真实 `rt.Step` 和真实 `ApplyDamageToActor`，非改造 fixture）。
- **修法方向（未改码）**：在 `PlayDeathAnim` 等价入口（`BeginDeath` 或 `StepDeath` 进入处）对 Z22 `LadderClimbActive && !Falling` 置 `LadderClimbActive=false; ComponentOwnsWalk=false; Falling=true;`（保 `Altitude` 原值），并让 `StepDeath` 对死亡中的 `Falling` 调与 `StepFalling` 相同的 -1/tick 逻辑；补 pin：爬梯致死 alt>0 → 10 tick 后 alt 降 min(10,alt) → 最终 0。**注意不是简单在 `Step` 去除 alive gate**（会误动其他死亡），要按源只对 `HEIGHT_FALLING` 的 dying actor。

### 2.3 W5-M3-R27-DATA-03（中低；G3；5-2 范围内既有）— `Z_05 POLE_VAULTING` 下落时间 0.77 应为源 0.68

- 源 `Zombie.cpp:9142-9144`：`case ZOMBIE_POLEVAULTER: aFallTime = 0.68f; break;`（不在普通 9116-9140 分支）。
- `src/Data/GameData/actors.json:7372`（Z_05.death）：`fallingSoundTime: 0.77`，另 alt 0.71 / super 0.788；`:7375 evidence` 只写 default 24..30、hold/fade，未提 per-type fall time。Z05 的 clip 是 `anim_death` 27f；`FallingSoundTimeFor` 仅看 animation，仍用 0.77。
- `R27Z22DeathCueA` seed 2026123101 `:242-243`：Z05 rate `25.498634`、frames27、clipTicks106；实际 `cueStep=83`（fraction .7830189），源 0.68 预期 **74**，**晚9 tick**；removeStep205=106+99（主 clip/fade 正常）。`R27Z22DeathCueB` seed 2026123102 `:471-472`：rate `26.74594`、frames27、clipTicks101；实际 `cueStep=79`（fraction .7821782），源 0.68 预期 **70**，**晚9 tick**；removeStep200=101+99。
- 可达：5-2 首通 allowed 含 `POLE_VAULTING_ZOMBIE`（R93 M2 fresh `:16`/`:17` 一带；官方 M2 142/0），非 deferred 项。该字段属既有数据，不是 R128 修改；但 5-2 已在本轮范围且前 26 轮未覆盖（grep 全部独立 W5 文档无 `POLEVAULTER 0.68` / `0.77` 记录），故作为新 FAIL 上报。
- **修法方向**：Z05 `death.fallingSoundTime` 改 `0.68`，加同样的真窗 cue tick pin。

## 3. 本轮 scratch 独立证据 / 新方法细节

- scratch：`work\w5-m3-review27-data-r141\scratchproj` 从 review26 scratch 克隆；先 `Copy-Item` 同步 HEAD 的 `src\Data\GameData\actors.json`、`src\Dev\R105W5M3Probe.cs` 后，对主仓 `src` 全部 1316 个非 `bin/obj` 文件逐一 SHA256 比对：**differing=0，extra=2（仅原 review25 probe 的 .cs/.tscn）**；然后只在该 scratch 新增 `src\Dev\W5Review27DataProbe.cs` + `.tscn`。主仓 `src` 未改。
- 新 probe：`work\w5-m3-review27-data-r141\scratchproj\src\Dev\W5Review27DataProbe.cs`（151361 B，SHA256 `5B42DBFC84A54F7841BFB535731C5DC9433E30C5004AB50BFEEC3E65DCD7D70C`）；tscn 189 B，SHA256 `26E38C4E8161486F9FE2004CC61DE475DB65493311C9959346C4FA34C6450C57`；runner `work\w5-m3-review27-data-r141\run-scratch.ps1`（4321 B，SHA256 `99D99BD2103094C3EE50CACB9C507D3FE173A0EA208A79DA49E0BE16FDC2325F`）。
- scratch 跑：800×600 真窗（`DisplayServer.GetName()!=headless`、visible=800×600；`--mute`；`Engine.TimeScale=0` 手工 `rt.Step` 100Hz），命令等价 `run-scratch.ps1 -Tag w5r27d_scratch_800 -Locale en -Scene res://src/Dev/W5Review27DataProbe.tscn -Resolution 800x600`；`runs\w5r27d_scratch_800\build.log` 0 errors / 169 warnings，86 B，SHA256 `132E5935724DDCAAB56C2531C2FC2DE3389C46F5A84821F53C25004D7FCFA467`。
- 最终 scratch 日志 `work\w5-m3-review27-data-r141\runs\w5r27d_scratch_800\run.log`：**160247 B / SHA256 `F9D160427475AEBF9859DC09701774B3D7BB1266B292EF6B3FA24CC4791494FE`**；`:700` SUMMARY `pass=20 fail=11`（无 EXCEPTION）。11 fail = Z22 cue 数据+时点 2×2=4 + Z05 2×2=4 + climb 死亡 3；其余 20 pass 含 real window、3 个 EnterBattle/chooser、2 个 Z01 harness 校准、Z22 两个主 timeline pass、climb setup 等。
- 新观察角度汇总：① 不是“cue 有出现”而量 cue tick 并对 clipTicks；② 用 Z01 两种 death clip 做 0.71/0.77 校准正控；③ 爬梯中 lethal → 连续量 `Altitude/Falling/LadderClimbActive`（死亡中）；④ 同法顺带量 5-2 Z05 的 per-type fall time。

## 4. 未做 / 限制（不写成 PASS）

- 本席未跑主仓 `dotnet test` 全量、validate-data、selftest、golden、capability、CoordinateGate/LevelIdGate（不作本轮 PASS 证据）；只跑 fresh 官方 6 个真窗 R 探针与 scratch 800×600。
- scratch 只跑 800×600 一轮（不冒称双窗）；官方六跑双窗全绿。未 HD/全屏第三窗；未实声听感（全部 `--mute`，cues 来自 Audio CueLog / 状态字段）；未自然打完整 20 波/通关/奖励/存档。
- 未重扫 4-1 之前或 4-x 旧全量；未重查 5-4..5-10。
- 未修未 commit；R128 主时间线（rate/Rand100/36f/ticks/hold99/legacy auto off）与本报告 3 条 FAIL 分开陈述：**不能因主时间线 PASS 抵消 cue 时点错误或死亡悬空，也不能把本报告的 FAIL 说成 R128 rate/RNG 主逻辑坏**。
- W5 finished-adventure replay（§8.11）与磁力吸 Z22 Ladder（§8.12）继续 deferred，未修、未声称已修、不计 PASS/FAIL。

## 5. 最终判定

**FAIL — W5-M3 第二十七轮 数据 / 交互 / 预览席（审定 HEAD `feed5c4`，首通范围）：新 FAIL = 3。**

- **W5-M3-R27-DATA-01（中，R128 新引入）**：`Z_22.death.fallingSoundTime=0.77` 应为源 Ladder 0.62；fresh 真窗两 seed 晚 20/19 tick（~0.20 s）。R128 的 Core/官方只数 cue 一次，未 pin 时点。
- **W5-M3-R27-DATA-02（中，R128 死亡时间线缺口）**：爬梯中被致死 Z22 不转 Falling、Altitude 6.4 冻结整个死亡 clip（110 death ticks 仍 6.4），源应为 HEIGHT_FALLING 并 -1/tick 到 0。
- **W5-M3-R27-DATA-03（中低，5-2 既有）**：`Z_05.death.fallingSoundTime=0.77` 应为源 POLEVAULTER 0.68；两 seed 晚 9 tick。

R127 partial shield 回归、R128 rate/Rand100 两抽/36f/anim_death/ceil ticks/hold99+fade/legacy auto off、5-3 数据/route/Butter/预览、5-1/5-2 官方六窗全绿均成立；按 FIDELITY_GATES §4 有本轮新 FAIL，打回，修后重走三遍独立验证。主仓只新增本报告，未改 production/test/data、未 commit。
