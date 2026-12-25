# W5-M3 第二十八轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证日期：2026-12-25。验证者：fresh `w5-m3-review28-data`（只读数据 / 交互 / 预览席，未参与 W5-M3 制作）。
> Timeline：`tree=tree-e9fc03cd373e4dd5`；`task=w5-m3-review28`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`8e904b16eca473f46988908ebd5805bd7db5e9f1`（`8e904b1`，R129「Round129 第27轮FAIL修」）。开工 `git status --short` 为空；本席未改 production/test/data、未 commit；仓内只新增本文件。
> 证据根=`D:\all\项目\DSH工作区`（下文相对路径默认此根）；本轮 scratch=`work\w5-m3-review28-data-r141`；原版源=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 范围：只验 **5-3 / 5-2 / 5-1 与 R129 近期改动**，**首通**。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8.11、磁力吸 Z22 Ladder 按 §8.12 **deferred 到 M4 前**：未修、不声称已修、不计 PASS/FAIL。未重扫 4-1 之前或第四大关旧全量。
> 必读：`FIDELITY_GATES.md`、`WORLD5_SCOPE.md`（范围/§8 债务）、`W5_M3_R105..R129.md`（R128/R129 全文 + 前轮标题/结论）、`INDEPENDENT_W5_M3_REVIEW1..27_*`（结论/FAIL 主表 + R26/R27 数据/机制关键段）；同轮 MECH 报告已读（结论一致）。

## 0. 结论（先给 lead）

**PASS — W5-M3 第二十八轮 数据 / 交互 / 预览席（HEAD `8e904b1`，首通范围）：本轮新 FAIL = 0。**

R129 四项全部经「源行 → 项目代码 → fresh 官方双窗真窗日志 → 本席新角度 scratch」复验成立：
1. **per-type fall time**：Z22 `.62`（源 `Zombie.cpp:9183-9185`）、Z05 `.68`（`:9142-9144`）；fresh Z22 实际死亡 `zombie_falling` 在 **DeathTicks 91**，区间 `[0.61966914, 0.62663174)` 恰跨 **0.62**（0.77 会晚约 22 tick）。
2. **持 LADDER 盾致死四抽**：源 `PlayDeathAnim:8959-8962` 的 `DropShield(1U)` → `DetachShield:8859-8877` → `StartWalkAnim(0):6760/6779`（PickRandomSpeed 浮点 + `Rand(2)`），然后才 death rate（`:9013`）与 `Rand(100)`（`:9017`）。项目 `ActorInstance.cs:1555-1569` 位于 death rolls 之前；fresh 真窗四抽 clone hash exact（`expSpeed=0.36475086 speed=0.36475086 pick=0 … expRate=27.211845 rate=27.211845 rand100=46`）；真实桥 BypassShield lethal 也得 `speed=.31062317 / anim_walk / rate=25.068665 / shield0 / carryfalse / body anim_death`。
3. **爬梯/下落中致死**：源 `:8976-8979` HEIGHT_UP_LADDER→HEIGHT_FALLING、`:9085-9088` 每 dying tick 先 `UpdateZombieFalling:3327-3345`（−1 到 0）。项目 `BeginDeath:1576-1582` 转 Falling、`StepDeath:530` 在 cue/时间线前 `StepFalling`；fresh 真梯夹具 `preAlt=8.000001 → alt1=7.000001 → alt8=9.536743E-07 → alt20=0`、`Falling=False`、无悬空、`removedAt=233=133+100`。
4. **hold/fade +100**：源 `Zombie::Update` DYING 分支 `UpdateDeath()`（`:4340-4344`）在 `UpdateReanim()`（`:4400`，内部 `Reanimation::Update` 置 `mLoopCount=1`）**之前**；因此 `UpdateDeath:9287-9290` 下一 tick 才见完整 → 置 `mZombieFade=100` 后同 tick `Update:4387-4393` 减到 99 → 源 removable=**clipTicks+100**。项目 `ActorInstance.cs:1675-1697` 用 advance 前 `DeathAnimTime>=1` 采样；fresh `removedAt=244=144+100`。

- 5-3 数据/route/Butter/Ladder/preview、5-2、5-1 的 fresh 六窗全绿（见 §1）。**本轮未发现新 FAIL。**
- 一条**范围外**旧线索（NEWSPAPER 的 `DropShield(1U)` flags=1 语义）只在 §5.2 记录，**不计本轮 FAIL、不影响 PASS**（5-1..5-3 allowed 不含 NEWSPAPER/DOOR）。
- **同轮其他席交叉引用**：写毕本报告后见到同轮 VISUAL 席报告 `INDEPENDENT_W5_M3_REVIEW28_VISUAL_R141.md` 的 **W5-M3-R28-VIS-01**（中，G2：持 LADDER 盾致死同 tick 的死亡 blend 来源姿态仍是旧 `anim_ladderwalk` 快照，而非源 `DetachShield→StartWalkAnim(0)→PlayDeathAnim` 的 `anim_walk` frame0）。该缺陷属**表现层动画 blend 快照**，不改变本席实测的 RNG 四抽/Speed/WalkAnimation/DeathRate/Altitude/Cue/removal 状态值，也不在本席数据/交互/预览判定内；本席结论（本席新 FAIL=0）与此不矛盾，**本轮总判定以 lead 聚合并行三席为准**。

## 1. 本轮 fresh 主仓官方实跑（本席自跑）

首跑 M3 800 的 runner 内 `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` exit0：`runs\w5r28data_m3_800\build.log`（84 B，SHA256 `73217BA45CCA5A7DD0FCD812EE14F5E2D576DCC011ECD8D2CA32CDB60030D8CC`，0 warnings / 0 errors）；其余五跑 `-NoBuild` 复用同一 Debug DLL。M3/M1 用 `work\r142-chooser-rerun.ps1 -Locale en`；M2 沿用 locale-neutral `work\r142-chooser-rerun-r13data.ps1`。全部 exit0；六份 log 的 `^R(105M3|93M2|49) FAIL` 均 **0 行**。

| 探针 / 窗口 | 结果 | 日志（相对 `D:\all\项目\DSH工作区`） / 字节 / SHA256 |
| --- | --- | --- |
| R105 M3 5-3 800×600 | **161 pass / 0 fail**；SUMMARY `:925` | `runs\w5r28data_m3_800\run.log` / 173229 / `650F0C058638244027DDB10904472B19302675DC42FE8816EE52805F5F6200C6` |
| R105 M3 5-3 1280×720-Wide | **161/0**；SUMMARY `:925` | `runs\w5r28data_m3_1280\run.log` / 172560 / `9076EE80E9D776A8E0FBECD9FDD9D34E0B0FA02BF74F58D62A2FEEE84DEB7E8F` |
| R93 M2 5-2 800×600 | **142/0**；SUMMARY `:3318` | `runs\w5r28data_m2_800\run.log` / 635241 / `E71A05B62A9F8B845B17D7AB9F644BEEA376FCE3C31A20D078A1E944674CFC47` |
| R93 M2 5-2 1280×720-Wide | **142/0**；SUMMARY `:3326` | `runs\w5r28data_m2_1280\run.log` / 635827 / `C14B9AAEEB0FC7E1323E210EB599EF98131F50FCB0D89C0918ED5839343C16C5` |
| R49 M1 5-1 800×600 | **144/0**；`:2414`；VALUES **91/0** `:536` | `runs\w5r28data_m1_800\run.log` / 428922 / `2AFA4AA5B7DC87ACB68B918BC64671FF273948C6AD014CE6FDFA95D5E473FBC0` |
| R49 M1 5-1 1280×720-Wide | **144/0**；`:2414`；VALUES **91/0** `:536` | `runs\w5r28data_m1_1280\run.log` / 428752 / `C8C86E786195FC6A36D44CE52C028A0FA4115CE750B3BD3D4DE2374D7B60A452` |

5-1 双窗 VALUES 同值：`potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`（两窗 `:536`）。

### 1.1 fresh M3 R129 行（800 / 1280 同号同值；行号为 800 日志）

- `:898` R128/R129 actual partial100→lethal1000000：`rate=25.065268 clipTicks=144 clip0=anim_death initialOk=True midSteps=10 midClip=anim_death midCursor=2.436901 midExpected=2.5065267 midOk=True cueAt=91 expCueAt62=91 cueLast=0.61966914 cueNow=0.62663174 cueOk=True removedAt=244 expectedRemoved=244 deathTicks=244 fade=0 fallingCueCount=1 cues=[shield_hit,zombie_died,zombie_falling]`。cue 恰在 **0.62** 的 `[last,current)` 半开区间、**不是** 0.77 的晚响；移除等于 clipTicks+100。
- `:901` R129 held-LADDER-shield direct real-host `BeginDeath`：`expSpeed=0.36475086 speed=0.36475086 pick=0 walk=anim_walk frame=0 cursor=0 delta=0 shield=0/0 carry=False expRate=27.211845 rate=27.211845 rand100=46 ticks=133 rngBefore=12991579970406137078 rngAfter=12991540387987521482 expectedAfter4=12991540387987521482`（4 抽后 hash exact，且≠before）。
- `:908` R129 actual BypassShield lethal 真实桥：`preSpeed=0.80385935 speed=0.31062317 walk=anim_walk rate=25.068665 shield=0/0 carry=False death=True clip=anim_death`；speed 已回落普通 `.23..37`（不是 carry `.79..81 / anim_ladderwalk`）。
- `:915/:919` 真 2-Z22 爬梯夹具 setup：第一只自然在活 WALL_NUT 上放成真梯 `(2,0)`；第二只 500 盾 Z22 走已有梯。
- `:923` climbing Z22 lethal1e6：`guard=230 preClip=anim_ladderwalk preAlt=8.000001 rate=27.216963 ticks=133 immediate=True falling=False climb=False owns=False alt1=7.000001 alt8=9.536743E-07 alt20=0 minAlt=0 midClip=anim_death removedAt=233 expectedRemoved=233 deathTicks=233 fade=0`。即立即转 Falling、逐 dying tick −1、clip 始终 anim_death、无悬浮；233=133+100。
- `:900/:905` setup 行 PASS；`:901/:908/:923` 的 RNG/state/alt 均被 assert；六窗无 `R105M3 FAIL`。

### 1.2 fresh 5-3 数据 / route / Butter / Ladder / preview（800 行号；1280 同号同值）

- `:16`：`5-3 data v3 roof rows5 playable0..4 cap levelScene index43 area5 sub3 chooser10 required6 pool35`（schema=3 cap=True index=43 terrain=roof/5 pool=35）。
- `:17`：pool35 = 5-2 pool34 + `KERNEL_PULT`，`COFFEE_BEAN` 不在池；reward `COFFEE_BEAN`，next `5-4`；尾三 `[CABBAGE_PULT,FLOWER_POT,KERNEL_PULT]`。
- `:18`：allowed 仅 `ZOMBIE,CONEHEAD_ZOMBIE,LADDER_ZOMBIE`；20 波，flag `[9,19]`；intro `[10,19]`；b10 forced `[LADDER_ZOMBIE]`；b19 missing `[CONEHEAD_ZOMBIE]`。
- `:19`：屋顶 intro 8380 / 5 keyframes / house `PLAYERS_ROOF` / street `[Z_01,Z_02,Z_22]` / capacity10 / chooseyourseeds / noDave；music `grazetheroof`；background5 / slots6；**15 预置花盆 cols0..2**。
- `:20`：5x 中只有 `5-1,5-2,5-3` routed；5-4..5-9 仍未；5-10 cap false。
- `:21-:23`：KERNEL_PULT `P_35` 实现（health300、shoot anim_shooting 24..57/34f、rate35 counter30、kernel/butter origins）；`KERNEL20` / `BUTTER40` 的 flags13（lobbed）、minZ、scale、spin 等；`ButterSplat` 6..10 source bits、30t lifetime（`:23`）。
- `:26-:28`：DropHead 清 butter；butter frozen 沿用共享 `IsImmobilizied`；MowDown/ApplyBurn/PlayDeathAnim/DieWithLoot 清 `ButteredCounter=0`（无残 overlay）。
- `:322-:326`：`LEVEL lob hit id=1 type=BUTTER damage=40 flags=BypassShield …`；真实投掷弹 spawn/释放 tick 与预设花盆偏移 pin。
- 5-3 的 R129 真窗行见 §1.1（`:898-:923`）；5-3 全部 161 pin 两窗全 PASS。

## 2. R129 复验（数据 / 交互 / 预览角度）

### 2.1 per-type fall time 数据
- 源 `Zombie::UpdateDeath` 的 `aFallTime` 是按类型 switch（`Zombie.cpp:9104-9195`）：NORMAL/FLAG/CONE/PAIL/…→ 0.77/0.71/0.788；`POLEVAULTER` 0.68（`:9142-9144`）；`LADDER` 0.62（`:9183-9185`）；BUNGEE 在 −1 组（`:9109-9113`）。`:9197-9199` 仅在 `aFallTime>0 && ShouldTriggerTimedEvent(aFallTime)` 播 `FOLEY_ZOMBIE_FALLING`。
- 数据抽取（`ConvertFrom-Json` 直读 `actors.json`）确认：Z_01/Z_02/Z_03 `fallingSoundTime=0.77`（alt .71 / super .788）；Z_05=**0.68**；Z_22=**0.62**；Z_21 `death=null`（Bungy 组件路径，不套 0.77）。这是本轮“allowed 类型 × per-type fall time”的完整 sweep（5-1: Z01/Z02/Z21；5-2: +Z03/Z05；5-3: +Z22）。
- 项目 `ActorInstance.cs:1634-1657 TryTakeDeathFallingCue` 的 `[last,current)` 半开判定与源 `Reanimation::ShouldTriggerTimedEvent`（`Reanimator.cpp:1327-1333`）一致；fresh 实测 `cueLast=.61966914 < .62 ≤ cueNow=.62663174`，`cueAt=91=ceil(.62*36*100/25.065268)+1`。
- OBS（非 FAIL）：Z_22 的 `alternativeFallingSoundTime=0.71` / `superLongFallingSoundTime=0.788` 仍不是 LADDER 源值（source LADDER 任何 clip 都 0.62）。但 Z22 仅有 `anim_death` 轨（无 anim_death2 / superlong），`FallingSoundTimeFor(anim_death)` 只读主字段 → 当前不可观测；未计 FAIL。

### 2.2 持 LADDER 盾致死四抽（含本轮新增组合）
- 源顺序已逐行核对：`StopEating:8957` → `DropShield(1U):8959-8962` → LADDER `DetachShield():8859-8877`（`mZombiePhase=NORMAL`，`!mIsEating → StartWalkAnim(0)`）→ `StartWalkAnim:6761 PickRandomSpeed` + `:6780 Rand(2)`（非 carrying）→ `mVelX=0; DYING:8969-8970` → rate `:9013` → `Rand(100):9017`。即 **walk speed float → Rand(2) → death rate float → Rand(100)**。
- 项目 `BeginDeath:1555-1569`：仅 `Definition.Ladder && ShieldType==ShieldLadder && ShieldHealth>0` 触发，位于 death rate/Rand100 `:1588-1594` 之前；`DropShieldAtDeath()` 不设 `ShieldDropParticleSuppressed`（源 `DropShield(1U)` flags=1 只带 BYPASSES_SHIELD，无 DOESNT_LEAVE_BODY=bit4 → LADDER particle 仍应出现；presentation `Actor.cs:598-613` 在失效态 `ApplyArmorDepleted` 发 `Depleted.Particle`，fixed actor origin mPos+(31,80) 与源 `:7597-7600` 一致）。
- 本轮新角度（§3 scratch）补了三组官方未覆盖的组合：**爬梯中 + 满盾 + BypassShield**（两个新块同 tick 同时触发：4 抽、Falling=true、alt 保留）；**HitsShieldAndBody 致死且盾仍 300**（4 抽、盾清）；**吃食中 + 满盾 + BypassShield lethal**（StopEating carrying `.79..81` 无 Rand2 1 抽 → DetachShield `StartWalkAnim(0)` 2 抽 → rate/Rand100 2 抽 = **5 抽**，最终 speed 是第二抽）；**放梯中 + 满盾**（4 抽、placing 中止）。全部与 clone oracle hash exact。
- R127 非致死 partial 不重新打开：ActorSimulation `:625-636` 的 actual-zero gate 未改，fresh M3 的 R127 段（`:884-885`）仍 PASS。

### 2.3 爬梯致死 / 下落中致死
- 源 `PlayDeathAnim:8976-8979` 只对 `HEIGHT_UP_LADDER` 改成 `HEIGHT_FALLING`；`UpdateDeath:9085-9088` 每个 dying tick 调 `UpdateZombieFalling:3327-3345`（先 `mAltitude--`；仅 `PHASE_POLEVAULTER_PRE_VAULT` 才额外 −1；<= groundHeight 时 clamp0 + HEIGHT_NORMAL）。死亡 phase 是 DYING，不触发 PRE_VAULT 的额外 −1。
- 项目 `BeginDeath:1576-1582`：`if (LadderClimbActive) { Falling=true; LadderClimbActive=false; ComponentOwnsWalk=false; WalkOverride=null; }`（保留 Altitude）；`ActorSimulation.StepDeath:530` 在 `TryTakeDeathFallingCue`/`AdvanceDeathTimeline` 之前 `if (actor.Falling) StepFalling(actor)`；死亡分支 `Step` 在 `!IsAlive` 时只走 `StepDeath` 并 return（`:261-265`），不会再多跑 alive 的 `:364` 下落（无双重 −1）。
- fresh 官方向量见 §1.1 `:923`。本轮 scratch 又覆盖：alt=8 满盾 BypassShield → t1 7、t8≈0、t20=0、Falling 已清；**高 alt 88.8** → t88 仍 0.80000305/Falling、t89=0/Falling=false；**已在下落（梯消失）alt20** → t1=19、t20=0、Falling 清；**0.62 cue 的 tick 不随 alt 改变**（rate 24.395 时落地 tick89、cue tick93；source `ShouldTriggerTimedEvent` 不看高度，落地后仍照常响，故这是源行为而非 bug）。

### 2.4 +100 的 float32 时钟核查（新方法）
- 源时钟：tick 末 `UpdateReanim` 的 `Reanimation::Update`（`Reanimator.cpp:433-463`）`mAnimTime += 0.01f*mAnimRate/mFrameCount`，>=1 的同一 tick 才 `mLoopCount=1` 并 clamp1；下一 tick 的 `UpdateDeath` 才看到 → `mZombieFade=100` → 同 tick `Update:4387-4393` → 99；至 0 `DieNoLoot`。所以若 float32 累加完成于第 n 个死亡 tick，移除应在 **n+100**（`T=n+1` 置 fade，T+99 到 0）。
- 本席用 float32（`Math.fround`）逐行模拟所有 W5 death 数据的 rate×frames：完成 tick n 与 `ceil(frames*100/rate)` 的差 ranges **−1..+1**（每行 200k 随机 rate 采样）：Z22 n=121..150、Z01 n=131..163、Z08（18f / 24fps）n=76=ceil(75)+1，Z12/Z18/Z20 固定 rate 时为 +0。
- 项目 `AdvanceDeathTimeline:1675-1697` 的有效置 fade tick = `max(n+1, DeathAnimationTicks)`（`wasClipComplete` 在 advance 前采样 + `DeathTicks < DeathAnimationTicks` 保底）。因为 n≥ceil−1，二者恒等于 **n+1**：n=ceil−1 与 n=ceil 两种情形都与源一致（旧代码只对前者对）。fresh 的 Z22 actual `n=144=ceil` → `removedAt=244`；R129 的 Z08 旧 pin 从 75/174 改 77/176（n=76 → T=77，remove=176）与模拟一致。
- 其他 Core 旧 duration pins（Cone 210..263 / Newspaper & ScreenDoor land=animTicks+1 firstFade=+91 removed=+100 / Z09/Z10 removed=animTicks+100 / W5M3R128 removals / W5M3R129）已按源同步；本席只用 fresh 官方真窗与 scratch 复核，不改测试（Core 全量由同轮 MECH 自跑 2006/0，本席未冒称自跑）。

## 3. 本轮独立 scratch 探针（新角度）
- scratch：`work\w5-m3-review28-data-r141\scratchproj` 自 review27 scratch 克隆；先 `robocopy /MIR` 同步主仓 HEAD `src`，再对主仓 `src` 1316 个非 bin/obj 文件逐一 SHA256 比对：**differing=0 missing=0 extra=2**（仅本席新 probe 的 `.cs/.tscn`）；主仓 `src` 未改。
- 新 probe：`work\w5-m3-review28-data-r141\scratchproj\src\Dev\W5Review28DataProbe.cs`（18999 B，SHA256 `6959960D7471D1DE1C1B89A03780B6D98A7EF881472F8927A85D1898721FD48E`）；`.tscn` 189 B / `8276213143D0A3C5A6A61C40C5272AC2B8D0982463B9F97EC9A004C3760A5186`；runner `work\w5-m3-review28-data-r141\run-scratch.ps1`（4323 B / `8EA053F2230B3E8FAE0BBA06465DCBF266714F5A6960FE7FE9F5990D702C7E00`）。
- 跑法：真窗 800×600 与 1280×720-Wide（`DisplayServer.GetName()!=headless`；`Engine.TimeScale=0` 手工 `host.Advance()`+`ActorSimulation.Step` 100Hz；`--mute`）。`runs\w5r28d_scratch_800b\run.log` 4819 B / `FD92D822E53624DD25416B49F60AAFB95F1E436716975C5964C8A4FA76D992B0`；`runs\w5r28d_scratch_1280\run.log` 4830 B / `5CE073337DB7A360ABE0E2B1543C2927B0FDE1F6914F21EDAAC3EC2C0BFD9DF6`；两窗均 **12 pass / 0 fail**。
- 透明记录：首跑 `w5r28d_scratch_800` 是 11/1，唯一 FAIL 是本席在 E 里多加的 `altAtCue>0` 断言（rate=24.395058 → 落地 tick89、cue tick93，`altAtCue=0`）；源 `ShouldTriggerTimedEvent` 与高度无关，落地后 cue 仍响是该源行为，非产品 FAIL。只删该多余断言（改 probe 名/描述），最终 800b 与 1280 均 12/0；未改任何产品断言。

| 新角度 Check | 结果 | 关键实测（800 窗口） |
| --- | --- | --- |
| real window not headless 800×600 | PASS | display=Windows window=(800,600) |
| allowed aFallTime sweep（Z01/Z02/Z03 .77；Z05 .68；Z22 .62；Z21 death null） | PASS | 同左 |
| A 爬梯+满盾+BypassShield lethal 立即态 | PASS | speed=expSpeed=0.33781236 walk=anim_walk rate=28.92692 hit=20 ticks=125 Falling=True climb=False owns=False shield0 alt=8.000001；rng 四抽 hash exact |
| A 其死亡时间线 | PASS | alt1=7.000001 altEnd=0 fallingEnd=False cue=79 expCue=79 fade=126 exp=126 removed=225 exp=225 |
| B 爬梯+HitsShieldAndBody 致死（盾仍300）四抽 | PASS | shield 0/0, Falling=True, speed=0.2446307, rate=26.382555, hit=55, hash exact |
| B 其时间线 | PASS | alt1=7 → 0；cue86 exp86；fade138；removed237=clip+100 |
| C 吃食+满盾+BypassShield lethal = 5 抽 | PASS | carryDraw=0.80257076（第1抽）、最终 speed=0.31876248（第2抽）、walk=anim_walk、rate=24.663063、hit=48、hash exact |
| C 其时间线 | PASS | cue92、fade147、removed246、Falling=false |
| D 放梯中+满盾+BypassShield lethal = 4 抽 | PASS | placing/carry false、shield0、Falling=false、speed=0.3055779、rate=24.55772、hit=43、hash exact |
| D 其时间线 | PASS | cue92、fade148、removed247=clip+100 |
| E 高 alt 88.8 爬梯死亡 | PASS | a88=0.80000305/Falling=true；a89=0/Falling=false；cue93=cueExp（altAtCue=0，已先落地）；fade149；removed248=clip+100 |
| F 已 Falling（梯消失）alt20 + 满盾 lethal | PASS | 4 抽；alt1=19；altEnd=0；Falling 清；cue92；removed246=clip+100 |

新方法汇总：① 满盾 BypassShield/HitsShieldAndBody **爬梯中**同时触发 R129 两新块；② 吃食中/still-placing 时满盾 lethal 的 5/4 抽 oracle；③ 高 alt 88.8 与“已 Falling”的死亡下落 + cue 高度无关性；④ 用 float32 累加 oracle 独立算 `n` 与 `n+100`（不照抄 ceil）；⑤ allowed 类型 aFallTime 全 sweep + 两窗。

## 4. 改动 / 只读声明
- 本席在项目仓内只新增本文件 `docs/INDEPENDENT_W5_M3_REVIEW28_DATA_R141.md`；未改 production/test/data、未 commit、未改 `actors.json` 或任何 `.cs`。同轮 MECH 席的 `docs/INDEPENDENT_W5_M3_REVIEW28_MECH_R141.md` 同时出现在未跟踪列表（非本席产物）。
- scratch 全部在 `work\w5-m3-review28-data-r141`（仓外）；官方六跑日志在 `D:\all\项目\DSH工作区\runs\w5r28data_*`。

## 5. 观察、范围外线索、未做

### 5.1 OBS（非 FAIL）
- Z22 `alternativeFallingSoundTime=0.71` / `superLongFallingSoundTime=0.788` 未按 LADDER per-type 改（当前无 alt/super 轨，`FallingSoundTimeFor(anim_death)` 只读 0.62；不可观测，不计 FAIL）。
- 同轮 MECH OBS：旧 W3/W4 **Dev** 探针（`R80NewspaperProbe.cs`、`R87ClipZ07Probe.cs`）仍写死 `animTicks+99`；Lead 已裁定旧 W3/W4 Dev 探针不属本轮重扫门禁。本席核对 Core 旧测试 expectation 已按源 +100 同步。

### 5.2 范围外线索（**不计本轮 FAIL、不要求本轮动作**）
- 源 `PlayDeathAnim:8959-8962` 的 `DropShield(1U)` 传 **flags=1 = DAMAGE_BYPASSES_SHIELD（bit0）**，不是 DOESNT_LEAVE_BODY（bit4=16）。因此 NEWSPAPER 分支 `:7586` 的 `!DOESNT_LEAVE_BODY && !BYPASSES_SHIELD` 为假：**BypassShield 致死且报纸仍在时，源不发 `FOLEY_NEWSPAPER_RIP`、不加 surprise**（只加 paper 粒子 `:7578-7584`）。项目 `ActorSimulation.cs:799-811` 对 `droppedShieldType==ShieldNewspaper` 无条件 `PlayCue(NewspaperRipCue)` + `ReportNewspaperSurprise`，并在注释里称 “flags 1 has neither DoesntLeaveBody nor BypassShield”——这一句与源位定义相反（`ConstEnums.h:249-257`；`DamageFlags.BypassShield=1<<0`）。
- 为何不计本轮：5-1 allowed = NORMAL/CONE/BUNGEE，5-2 = NORMAL/CONE/POLE_VAULTING/BUCKETHEAD/BUNGEE，5-3 = NORMAL/CONE/LADDER；**不含 NEWSPAPER（也不含 DOOR）**，roof 天降也只挑 NORMAL/CONE/PAIL。此为旧轮代码（非 R129），不在「5-3/5-2/5-1 首通范围」内，仅作为 W4/后续线索交 lead triage；未改码、未声称已修。

### 5.3 未做 / 限制（不写成 PASS）
- 本席**未跑** Core 全量、validate-data、selftest、golden、capability、CoordinateGate/LevelIdGate（同轮 MECH 已自跑 Core 2006/0 与 gates；本席只把 fresh 官方六窗 + scratch 作为自己的证据）。
- 未做 HD/全屏第三窗；未做真实整 20 波自然通关/奖励/存档；未做实声听感（全部 `--mute`，cues 来自 Audio CueLog/state）；scratch 为 bare-host `NullActorHost`（非 LevelScene 呈现），presentation 只做代码核查，未用真窗像素验证满盾致死掉落粒子/混合（官方 R129 真窗 actual 只判 state+clip）。
- 未重扫 4-1 之前或 4-x 旧全量；未验 5-4..5-10；W5 finished replay 与磁力×Z22 Ladder 按 SCOPE §8.11/§8.12 deferred，未修、未声称已修、未计 PASS/FAIL。

## 6. 最终判定

**PASS — W5-M3 第二十八轮 数据 / 交互 / 预览席（审定 HEAD `8e904b1`，首通范围）：本轮新 FAIL = 0。**

R129 的 per-type fall time（Z22 .62 / Z05 .68、cue tick 0.62 交叉）、持 LADDER 盾致死四抽顺序、爬梯/下落中致死逐 tick 下降、hold/fade +100 全部在源行、fresh 官方双窗真窗（161/0×2、142/0×2、144/0×2）与独立 scratch 新角度（12/0×2）上成立；5-3 数据/route/Butter/Ladder/preview 与 5-1/5-2 均无本轮新问题，可进入下一轮独立验证。主仓只新增本报告，未改 production/test/data、未 commit。
