# W5 M1 第五轮独立验证 — 机制 / 音频（R141）

> 独立只读验证代理：fresh `w5-review5-mech`；Timeline：tree=`tree-e9fc03cd373e4dd5`，task=`w5-review5`。
> 项目：`D:\all\项目\PVZGodotZP`；HEAD=`d630c9a648fa924d17bcc5895f2fc2bbd52d44f7`（d630c9a，R58「reband negative z slots, Bungee blends, target above thaw fx」）。开工 `git status --short` 为空；写报告前再次为空。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。本席未改 production/test、未 commit；仓库内只新增本报告。仓库外副本/日志在 `work\w5-review5-mech-r141` 与 `runs\w5rev5mech_*`。
> 运行环境：Windows 真实窗口（非 headless）、`--mute`、隔离 APPDATA/profile、seed=20261213、en、800×600 / 1280×720 -Wide；无 HD。

## 0. 结论（先给 lead）

**FAIL / 第五轮仍须打回。** R58 对第 4 轮 3 项的**层序 / 目标层**主路径在双窗 fresh 实跑中复现通过；但 R58 新加的 Bungee reanimation blend 在 **100Hz 同 tick 时序**上仍有两类可复现偏差，因此 **REVIEW4-MECH-02 不能算关闭**（`StartBlend(5/20)` 调用本身已落，但整个 blend 晚一个 source update）。

| 编号 | 严重度 | 结果 | 摘要 |
| --- | --- | --- | --- |
| **REVIEW5-MECH-01** | 中（G2 逐 tick 动画衔接） | 新 FAIL（双窗逐字） | R58 的 blend 只把 `StartBlend(5/20)` 参数做对；切换 tick 不消费 source `Zombie::Update` 同 tick 末尾的 `UpdateReanim→aBodyReanim->Update`。实测 `MaxBlendCounter` 为 **5,4,3,2,1**（idle）/ **20,19,18,17**（grab），source end-of-tick 应 **4,3,2,1,0** / **19,18,17,16**；`mAnimTime` 首帧 .5/.0 而 source 同 tick .512/.016。首帧 blend factor=1.0 全旧 pose（source .8），整段多拖一个 100Hz tick。 |
| **REVIEW5-MECH-02** | 中（G2 状态打断/冰冻） | 新 FAIL（双窗逐字） | 同套 seek 时钟把 blend 递减绑在 normalized cursor 变化上。AtBottom 切换后立刻 `IceTrapTicks=300`，再 Step 6 次，`MaxBlendCounter` **始终 5（[5,5,5,5,5,5]）**、`BungeeAnimElapsed` 始终 0；source 在 immobilized 时 `UpdateAnimSpeed` 仅把 rate 设 0（mAnimTime 不动），`Zombie::Update` 仍调 `UpdateReanim`，`Reanimation::Update` 每 tick 照减 `mBlendCounter`（5→4→3→2→1→0）。解冻后项目才 5→4 继续，残留一段延迟 blend；5-1 Grabbing 63t、20t blend 窗口可被 ICE_SHROOM 冻到。 |

第 4 轮 3 项复验汇总：

| 第 4 轮项 | 第五轮判定 | 独立证据 |
| --- | --- | --- |
| REVIEW4-MECH-01 / VIS4-01 **负槽普通影 / 初始 Bungee / 初始 hit** | **PASS** | 双窗实读：row2 `Ice186 < Crater188 < Grave190 < GroundShadow191 < BungeeShadow192 < BungeeInitial193 < cargo194 < ARMS195 < BungeeInitialHit196 < BungeeInitialEffect197 < Plant200`；同排真实 Z_01 普通影矩形 `(303,332)+86×36` 与 Bungee body `(260,262)+110×94` **确相交**，但 `GroundShadowRow_2.ZIndex=191 < root193`；冻结 AtBottom 被真实 Cabbage 命中 `hp=410`、锚定 7 splat 只进初 hit 层 196；初始解冻真实节点 `z=197`。 |
| REVIEW4-MECH-02 **anim_idle blend5 / anim_grab blend20** | **仍有 FAIL（REVIEW5-MECH-01/02）** | 调用已真实落在 clip 切换前：自然 Diving→AtBottom 后 `clip=anim_idle, MaxBlendCounter=5, HasActiveBlend=True`；自然 AtBottom→空目标 Grabbing 后 `clip=anim_grab, MaxBlendCounter=20, HasActiveBlend=True, flag=False`。但 end-of-tick 序列/光标均晚 1 tick，冰冻时完全停表；见 §3。 |
| VIS4-01 **target > ice** | **PASS** | 独立 scratch 有效抓取：`root=250 Projectile`、`ARMS=252`、`targetAbs=254`（`BungeeTargetZIndex(2)`），`IceTrapReleased` 新节点 `iceZ=253 == ZombieEffectZ(actor,0)`，严格 `253<254`；作者 fresh 双窗同值（`iceZ=253 targetAbs=254`）。另全行静态链：hit53 < target54 < mower60，target54 < 下一行 Ice（row2 254<286，row4 454<486）。 |

## 1. 本轮 fresh 实跑基线

| 检查 | 本轮实测 | 证据 |
| --- | --- | --- |
| `git rev-parse HEAD` / status | d630c9a648fa924d17bcc5895f2fc2bbd52d44f7 / clean | 本会话首个命令及写报告前 |
| 作者 R49W5M1Probe 800×600 fresh（含 build） | exit0，**76 pass / 0 fail**，`R49 VALUES pass=71 fail=0 ... bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；battle digest `9C054AD5209480E2 len=1068`；window `800x600` | `runs\w5rev5mech_800\run.log:180,431-432,607` |
| 同上 1280×720 -Wide，`-NoBuild` | exit0，**76 pass / 0 fail**，同 digest；visible `1066x600` window `(1280,720)` | `runs\w5rev5mech_1280\run.log:180,431-432,607` |
| 全量 Core `dotnet test ...Core.Tests.csproj --no-build --nologo` | **1926 passed / 0 failed** | `work\w5-review5-mech-core.log` |
| CoordinateGate / LevelIdGate | **PASS 202 files** / **PASS 183 files** | `work\w5-review5-mech-coord.log`、`...-id.log` |
| 外置独立 scratch `W5Review5MechProbe.tscn` 800×600 与 1280×720 | 双窗均 **19 pass / 3 fail**，3 个 fail 正是 §3 的 3 条 expected-correct 断言（idle/grab 各 1 + 冰冻 1），其余 19 条为层序/目标层/命中/解冻正向与量测；除 tag/wide 外双窗逐字同值 | `runs\w5rev5mech_scratch800\run.log:160-212`、`runs\w5rev5mech_scratch1280\run.log:160-212` |

注意：作者 R49 探针的 R58 断言写死的是 `5→4→3` / `20→19`（`...\run.log:228`），即把「切换 tick 的 StartBlend 参数」当成 end-of-tick 观测值；探针绿不能证明 source 等价，见 §3.1。

## 2. 第 4 轮 3 项复验（独立 scratch 实读）

### 2.1 负槽重排 / 普通行影 / 初始 Bungee / 初始 hit（PASS）

- 代码静态：`RowBandZ.cs:26-35,48-52` 的 100 槽重排；`GroundShadowLayer.cs:130,145` 两行影层分别 `GroundShadow(row)` / `BungeeShadow(row)`；`ActorRenderOrderRules.cs:72-74,101` 初始 Bungee root `BungeeInitial(row)`、效果 `BungeeInitialEffect(row)`；`LevelScene.cs:825` 初始 hit 层 `BungeeInitialHit(row)`；`LevelScene.cs:810` / `ActorRenderOrderRules.cs:73,94` 仍为 Grabbing hit53 / target54。
- 本轮 scratch 独立构造真实 5-1 Battle、真实 Bridge Z_21（冻结 AtBottom, alt0, row2）、真实 Cabbage 命中：
  - 常量链（双窗）：`ice186 crater188 grave190 groundShadow191 bungeeShadow192 init193 cargo194 arms195 initHit196 initEffect197 plant200 proj250 hitFx253 target254 mower260; Ice1=86 Highest0=85; Ice5=486 Highest4=485`。所有 row0..4 严格链 + 跨行 `HighestEffect(r)<Ice(r+1)` 全真（scratch log 162-163）。
  - 初始根层：`root=193, armsAbs=195, groundShadow=191, bungeeShadow=192, grave=190, plant=200`，严格 `Grave<GroundShadow<BungeeShadow<root<ARMS<initHit<initEffect<Plant`（log 182）。
  - 真实 Z_01 同排静止 actor 生成普通影子：`shadowItem=(303,332) s1`，`rectTopLeft=(303,332)+86x36`，Bungee body `(260,262)+110x94`，`intersects=True`，但 `shadowLayerZ=191<rootZ=193`。与 R58 报告 `(468,302)/(420,232)` 仅因测试 X 选择（我们 280，作者 440）不同，结论同（log 199）。
  - 真实 Cabbage 命中初始 Bungee：`hp=410, phase=6(AtBottom), flag=False, anchored=7`，锚点 7 个 splat 全部 `initLayer.SpriteFilter true, bungeeHit false, normalHit false`；`initHitZ=196 > shadows191/192/root193/ARMS195, < plant200`（log 185-186）。
  - 解冻：设 `IceTrapTicks=1` 后真实 Step 新节点 `ParticleEffect_ice_trap_release_0:z197`，等于 `ZombieEffectZ(ih,0)==BungeeInitialEffect(2)`，`>initHit196>ARMS195>shadows191/192>root193`，`<plant200<targetAbs254`；`phase` 仍 AtBottom（本轮 StateTimer 未被清零，不像作者探针同 tick 转 Grabbing），`iceNow=0`（log 202）。
- 结论：第 4 轮 REVIEW4-MECH-01 / VIS4-01 的三处层序主路径（其它普通影、初始本体/cargo/ARMS、初始 hit/thaw）**在双窗均已修好**。不再把 R56 的「影子压 Bungee」判为 FAIL。

### 2.2 有效抓取 target > ice（PASS）

- 独立 scratch：在 (2,2) 真实种 Cabbage 后又在 (3,2) 种 bait Cabbage；spawn Z_21 置 `AtBottom, targetCol=3, StateTimer=0, alt=0`，真实 `rt.Step()` → `phase=7 Grabbing, flag=True, root=250 (Projectile), arms=252, targetAbs=254, held=40, OnBungeeState=1`（log 208）。
- 设 `IceTrapTicks=1 → rt.Step()`：新增解冻节点 `iceZ=253 == ZombieEffectZ(v,0)`，`253 > root250 & > ARMS252`，严格 `253 < targetAbs254`；`iceTicks=0`，相位仍 Grabbing（log 210）。
- 作者 fresh 双窗同：`iceZ=253 expected=253 rootZ=250 targetAbs=254`，`R58 initial...thaw` 197 `< targetAbs254`（`runs\w5rev5mech_{800,1280}\run.log:255,264`）。全行数学 `target54<mower60<nextIce` 通过（scratch log 162-163）。
- 结论：VIS4-01 **PASS**，R58 抬 target 到 54 与 hit/thaw 53 分离正确；下一行/推车不被压。

## 3. 新 FAIL（原版 → 项目 → 复现）

### 3.1 REVIEW5-MECH-01（中，G2 逐 tick）：R58 blend 晚一个 100Hz update；首帧仍是旧 pose、整段多拖一 tick

**原版同 tick 顺序（关键）**
- `Zombie.cpp:4311-4402` `Zombie::Update()` 在一个 100Hz update 内依次：`UpdatePlaying()`（4363）→ `UpdateZombieBungee()`（4366-4369）→ `Animate()`（4375）→ **`UpdateReanim()`（4400）**。
- `Zombie.cpp:1334-1337` `BungeeLanding` 在 `UpdateZombieBungee` 内置 phase=AT_BOTTOM、counter=300、`PlayZombieReanim("anim_idle", LOOP, 5, 24.0f)`，再 `mAnimTime=0.5f`；`Zombie.cpp:1236` `BungeeStealTarget` 第一句即 `PlayZombieReanim("anim_grab", PLAY_ONCE_AND_HOLD, 20, 24.0f)`。
- `Reanimation::PlayReanim`（`Reanimator.cpp:1335-1344`）在有 blend 时先 `StartBlend(theBlendTime)`（`:1083-1100`：可见 track `mBlendCounter=mBlendTime`、并快照旧 transform）；随后 `Zombie::UpdateReanim`（`Zombie.cpp:5284-5391`）在同 tick 末尾 `aBodyReanim->Update()`（`:5389`）。`Reanimation::Update`（`Reanimator.cpp:427-509`）先推进 `mAnimTime += .01*rate/frameCount`（`:433-434`），随后对每条可见 track `if(mBlendCounter>0) mBlendCounter--`（`:508-509`）。`SetFramesForLayer` 在 `PlayReanim` 内把 `mAnimTime=0`（`Reanimator.cpp:1065-1071`），所以 anim_grab 从 0 起；anim_idle 随后被 `:1337` 显式改成 .5。
- 故原版在一个 `Zombie::Update` **返回后的可观测状态**：
  - AtBottom 切换 tick：`anim_idle`, `mBlendCounter=5-1=4`, `mAnimTime=0.5 + 24*.01/20 = 0.512`；下一 tick `3/.524`，再 `2/.536` … 即 **4,3,2,1,0**，对应 mixed factor .8, .6, .4, .2, 0。
  - Grabbing 切换 tick：`anim_grab`, `mBlendCounter=20-1=19`, `mAnimTime=0 + 24*.01/15 = 0.016`；下一 tick `18/.032`，即 **19,18,17,16**。

**项目缺口**
- `src\Presentation\Actors\PlantZombieActors.cs:2803-2812`：R58 在 phase entry 调 `bungeeBody.StartBlend(5)` / `StartBlend(20)` 后调 `Sprite.SeekSnorkelBodyFrame(...)`。
- `src\Presentation\Actors\ActorSprite.cs:1181-1219`：`SeekSnorkelBodyFrame` 在 `switched` 时只 `TryPlay`/`SeekFramePosition`，**不 `StepBlendTick()`**；首次设置 `_lastSnorkelSeekTime=normalizedTime`（`:1208-1212`），只有之后 normalized 变化才 `Body.StepBlendTick()`（`:1213-1216`）。注释「First tick is the StartBlend snapshot; later new 100Hz cursors consume one tick」是项目自定惯例，不是 source 的 `Zombie::Update` 同 tick `UpdateReanim` 语义。
- `src\Actors\BungeeComponent.cs:205-207,214-221,282-288`：AtBottom 入场把 `BungeeAnimElapsed=0` 放在同 tick 顶部 `BungeeAnimElapsed++` 之后；切换 tick 不经过第二遍 increment。即使 blend 修复后，cursor 也仍是 `.5`（idle）/`0`（grab），而 source 同 update 已是 `.512`/`.016`。

**本轮独立实窗复现（800×600 / 1280×720 逐字相同）**
```text
R5M OBS idleT0 preClip=anim_drop phase=6 clip=anim_idle blend=5 norm=0.5 active=True timer=300
R5M PASS R58 idle blend argument present on natural landing tick (StartBlend5, clip anim_idle) ... | phase=6 clip=anim_idle blend=5 active=True timer=300
R5M OBS idleSeq=5,4,3,2,1 norm=0.5,0.512,0.524,0.536,0.548
R5M FAIL REVIEW5 FINDING IDLE-BLEND-OFFBYONE: ... observedSeq=5,4,3,2,1 observedNorm0=0.5 sourceEndOfTickSeqExpected=4,3,2,1,0 sourceAnimTimeExpected=0.512
R5M OBS grabT0 phase=7 clip=anim_grab blend=20 norm=0 active=True flag=False seq=20,19,18,17 norms=0,0.016,0.032,0.048
R5M FAIL REVIEW5 FINDING GRAB-BLEND-OFFBYONE: ... observedSeq=20,19,18,17 observedNorm0=0 sourceEndOfTickSeqExpected=19,18,17,16 sourceAnimTimeExpected=0.016
```
原始行：`runs\w5rev5mech_scratch800\run.log:167-171` 与 `...scratch1280\run.log:167-171`（另汇总重复在 :265-266）。

**复现序列**：真实 5-1 Battle，未先种任何植物；`Bridge.Spawn(Z_21)` row2 X=280 → `Sync` 成 anim_drop → 设 `Altitude=8, StateTimer=0, BungeeTargetCol=5` → `rt.Step()`（自然 8→0 落 AtBottom，得到 T0）→ 连续 4 次 `rt.Step()` 记 `MaxBlendCounter`/`Body.Cursor`；清空 `StateTimer=0 → rt.Step()` 自然进 Grabbing（空目标）→ 连续 3 次 `rt.Step()`。所有 tick 用 `Engine.TimeScale=0` + 真实 `LevelRuntime.Step`；不是只改私字段伪造 phase。

**为什么作者 76/0 与 round4 措辞没抓到**：R58 probe `src\Dev\R49W5M1Probe.cs` 的 R58 断言把 `MaxBlendCounter` 期望写为 5→4→3 / 20→19，直接接受「切换 tick 尚未 UpdateReanim」的项目自定惯例；round4 报告的「expected 5 at switch / 20 at switch」说的是 `StartBlend` 的**参数**，没有展开 `Zombie::Update` 同 tick 内的 `UpdateReanim`。在 source 中 `mBlendCounter` 是 track instance 的**剩余 tick 数**（`Reanimator.cpp:508-509,568-570`），一个 update 之后应为 4/19，而不是 5/20。

**影响 / 修法**：
- 切换帧实际 `Counter/Time = 1.0` → 新 clip 完全不可见，显示的是旧 reanim 快照；source 同帧 .8 已明显进入新姿。之后每帧都落后 1 个 update，blend 结束也晚 1 tick，G2「逐 tick MaxBlendCounter/cursor」不等价；对 AtBottom(5) 与 Grabbing(20) 的所有 Bungee（5-1 每只自然/强制/skydrop？skydrop 走 Diving→Rising 不经这两处）都适用。
- 修法方向：让 Bungee 的这两个 phase-entry 100Hz tick 与 source 的 `Zombie::Update` 对齐：在切换的同一次视觉同步中消费这一次 `Reanimation::Update`（blend counter 减 1；cursor 用已推进后的 elapsed，如 AtBottom `.5+(elapsed+1)*24/(100*20)`，Grabbing `(elapsed+1)*24/(100*15)`），不要停在「StartBlend 原值/初始 mAnimTime」；确保一 tick 只消费一次 update（60/144fps 多渲染帧重复 Sync 不变）。并把 probe 的期望序列改为 source end-of-tick `4,3,2,1,0` / `19,18,17,16` 与 normalized `.512/.016`。

### 3.2 REVIEW5-MECH-02（中，G2 冰冻打断）：冰冻期间 blend counter 停表，source 仍在减；解冻后才继续残留

**原版**
- `Zombie.cpp:4347-4350` 只保护 `mPhaseCounter`；`IsImmobilizied()` 只让 `UpdateZombieBungee`（`:1343`）与 `Animate`（`:4938-4948` 的 `IsImmobilizied` 早退）不推进；`Zombie::Update` 末尾 **`:4400 UpdateReanim()` 仍无条件调用**。
- `Zombie.cpp:6649-6660 UpdateAnimSpeed`：`if (IsImmobilizied() ...) { ApplyAnimRate(0.0f); return; }` → 只把 `mAnimRate=0`，`mAnimTime` 不推进；`Reanimation::Update`（`Reanimator.cpp:427-509`）在 rate=0 时 `mAnimTime` 不变（分支 470-502），但 **`mBlendCounter--`（508-509）仍每 100Hz update 执行**。即冰里的动画 pose 继续按 counter 从旧 snapshot 混到新 clip，5/20 tick 后就到终态。

**项目**
- `src\Actors\BungeeComponent.cs:200-207`：`IceTrapTicks>0` 时 `Tick` 直接 return，**在 `BungeeAnimElapsed++` 之前**，所以 elapsed 与 normalized 完全不变。
- `src\Presentation\Actors\ActorSprite.cs:1208-1216`：blend counter 只能由 normalized 变化触发 `StepBlendTick()`；冻结期间 normalized 不变 → 永不递减。`ReanimPlayer` 的 AutoAdvance 被 `SeekSnorkelBodyFrame` 设 false（`:1195-1196`），所以没有别的每 tick 递减源。
- `src\Actors\ActorSimulation.cs:288-303` 的 IceTrapTicks 递减仍每 tick 执行，故这是**部分冻结**：相位/游标/计时按 R52 修复停住（这点正确），但 source 仍走的 reanim blend 更新被顺带停了。

**本轮独立实窗复现（双窗逐字）**
```text
R5M OBS freeze basePhase=6 baseBlend=5 frozenBlend=[5,5,5,5,5,5] elapsed=[0,0,0,0,0,0] stateTimer=300 ice=294 phase=6
R5M FAIL REVIEW5 FINDING BLEND-FREEZE-STALL: ... observedAfterFreeze6=[5,5,5,5,5,5] sourceExpectedAfter6=4,3,2,1,0,0 while still frozen ice=294 phase=6 timer=300
R5M OBS thawResumes blend=4 elapsed=1 phase=6 ice=0 timer=299
```
原始行：`runs\w5rev5mech_scratch800\run.log:174-176` 与 `...scratch1280\run.log:174-176`。
- 复现：真实 Z_21 置 `Altitude=8` 自然落 AtBottom → T0 `blend=5`、`timer=300`；立刻 `IceTrapTicks=300`，连 `rt.Step()` 6 次：`phase=6, timer=300（冻结不递减，正确）, elapsed=0, ice=294（共扣 6）, blend=[5,5,5,5,5,5]`。source 同 6 次应把 `mBlendCounter` 从 T0 的 4 继续 `3,2,1,0,0`（完全解冻前已归零）。随后 `IceTrapTicks=1 → Step` 解冻：项目 `blend=4, elapsed=1, timer=299`，即冻结前欠的 blend 现在才开始还。
- 可达性：5-1 选卡池含 ICE_SHROOM（`ICE_SHROOM` 0..32）；Bungee 在 `AtBottom/Grabbing` 才 EffectedByDamage 可被冻结；AtBottom blend 5t、Grabbing 63t 中前 20t blend 行程都是合法窗口。每个在冰里进入/停留于这些 phase 的 Bungee 都会命中；100% 可达，不需要私改状态（探针设 `IceTrapTicks` 是把真实 Ice-shroom 的计数直接置入，等价于被命中后的状态）。
- 影响：冰封期间项目停在旧 clip 的 snapshot 姿态（factor=1.0），source 5/20 tick 内混到新 pose（随后静止），例如刚落地应渐成 idle 却整段冰封保持 drop 旧姿；解冻后还额外拖 5/20 tick 才完成。属 G2「状态被打断（冰冻…）不得残留旧 clip/旧 blend」红线。
- 修法方向：Bungee body 的 blend 递减要由 **100Hz simulation tick** 驱动（与是否推进 cursor 解耦；冻结时仍每次 update 一次），例如记录每 tick 待消耗的 1 次 `UpdateReanim`，在视觉同步时消费；至少确保 `IceTrapTicks>0` 的冻结 tick 也 `StepBlendTick()` 一次。并补冰冻 blend 实窗回归（切后立刻冻、序列 4,3,2,1,0；解冻不再残留）。

## 4. 非 FAIL 观察 / 限制

- **默认 offset=1 与 target54 的新碰撞（当前 5-1 不可达，记为 residual）**：`ActorRenderOrderRules.ZombieEffectZ(actor, offset=1)`（默认）对 `BungeeProjectileLayer=true` 返回 `50+3+1=54`，与 R58 新 `BungeeTargetZIndex(row)=54` **同 z**（scratch log 209：`ZombieEffectZ(validGrabbing,1)=254 target=254`）；同 z 时若事件节点晚于 target 会重新出现「效果盖纸靶」。5-1 当前唯一默认-offset 可达候选是 `StartMindControlled` 的 mind_control 粒子（`ActorSimulation.cs:1146-1147`），而 Bungee 只可被吃 Trigger（source `Zombie.cpp:4835-4844` AnimateChewSound 才 `StartMindControlled`），它不吃东西，故 5-1 不实际触发；其余默认 offset 调用都是 Dolphin/Snorkel/TangleKelp/Pogo/Digger/Zamboni 等非 Bungee 组件。R58 应把 Bungee 默认 offset 也调开（例如 target 到 55，或 `ZombieEffectZ` 不留 54），避免任何新 `ZombieEffectZ(actor)` 调用/后续 5-2+ 效果踩线。另 `ZombieEffectZ(actor, offset)` 对 initial Bungee 返回常量 `BungeeInitialEffect(row)`，**忽略 offset**（初始层 offset0/1 都 197，scratch log 里 `ZombieEffectZ(ih,1)` 与 0 同），同样是潜在碰撞源。不把两者单列本轮 FAIL。
- **static 链**：R58 `RowBandZ` 对 row0..4 的严格链与跨行 `HighestEffect(r)<Ice(r+1)` 均通过（含 row1 Ice=86 > row0 Highest=85 边距 1；row5 Ice=486 > row4 Highest=485，但 row5 非 playable）。未发现新槽与 `HouseDoorTopLayer`/ScaryPotter shadow 的 5-1 可达反例。
- **音频**：R58 diff 未改任何 foley/音乐 cue 名称/素材/调度/RNG（`ActorRenderOrderRules`/`RowBandZ`/`LevelScene`/`PlantZombieActors` 的改动也不触及音频或 RNG）；本轮双窗都是 `--mute` 真窗，只验证 cue 路径与共享 RNG 不被 R58 改动、未做扬声器听感/波形。未发现 R58 新音频顺序问题，但本席不宣称音频逐项重扫全过。
- 本席未重跑 validate-data、CapabilityReport、1-1 selftest、save golden、R175 或其它旧 W-probe；只跑了 Core + 两静态门禁 + R49 双窗 + 独立 scratch。5-2..5-10、5-5 BungeeBlitz、Umbrella/HitOuchy、黄油 immobilize、RoofCleaner pixels 等仍是范围外/未验，不算通过。

## 5. 复现命令 / 证据索引

```powershell
# 作者探针双窗（本席 fresh tag）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev5mech_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev5mech_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild
# Core / 静态门禁（本席 fresh）
dotnet test D:\all\项目\PVZGodotZP\tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo
pwsh D:\all\项目\PVZGodotZP\tools\fidelity\CoordinateGate.ps1
pwsh D:\all\项目\PVZGodotZP\tools\fidelity\LevelIdGate.ps1
# 外置独立 scratch（只在副本新增 W5Review5MechProbe.cs/.tscn；不属被审仓库）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review5-mech-scratch.ps1 -Tag w5rev5mech_scratch800 -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review5MechProbe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review5-mech-scratch.ps1 -Tag w5rev5mech_scratch1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review5MechProbe.tscn -TimeoutSec 600 -NoBuild
```

- 主仓 fresh：`D:\all\项目\DSH工作区\runs\w5rev5mech_800\run.log`、`...\runs\w5rev5mech_1280\run.log`（76/0；R58 断言 :228，:255，:258，:263，:264；SUMMARY :607）。
- 独立 scratch：`...\runs\w5rev5mech_scratch800\run.log`、`...\runs\w5rev5mech_scratch1280\run.log`（19 pass / 3 fail；§3 行号 :167-176、:265-267；正向层序 :162-163,182-210；SUMMARY :212）。
- 截图：`...\runs\w5rev5mech_scratch800\w5rev5mech_scratch800_initial_shadow_on.png` / `_initial_shadow_off.png` / `_initial_thaw_after_shadow.png` / `_grabbing_thaw_below_target.png`（1280 同名）。
- 外置副本与探针：`D:\all\项目\DSH工作区\work\w5-review5-mech-r141\scratchproj\src\Dev\W5Review5MechProbe.cs`（.tscn 同目录；未执行于被审仓库）；runner `work\r142-review5-mech-scratch.ps1`；Core/门禁日志 `work\w5-review5-mech-{core,coord,id}.log`。
- 原版引用相对 `work\pvz_research\_src\PvZ-Portable\src\Lawn\`：`Zombie.cpp:1234-1248,1292-1338,1341-1400,4311-4402,4938-4948,5284-5391,6649-6660`；`PvzpLib\Reanimator.cpp:427-509,1065-1100,1335-1344`。
- 项目行号按 HEAD d630c9a：`src\Core\RowBandZ.cs:26-35,48-52`；`src\Actors\ActorRenderOrderRules.cs:61-76,91-104`；`src\Level\LevelScene.cs:804-832`；`src\Presentation\Combat\GroundShadowLayer.cs:121-149`；`src\Presentation\Actors\PlantZombieActors.cs:2797-2814`；`src\Presentation\Actors\ActorSprite.cs:1181-1219`；`src\Actors\BungeeComponent.cs:196-244,257-289`；`src\Actors\ActorSimulation.cs:284-303`；`src\Dev\R49W5M1Probe.cs`（R58 断言）。

**退回结论**：REVIEW5-MECH-01 与 REVIEW5-MECH-02 未修前不判通过；按 FIDELITY_GATES §4 修复并重做自审后，重新安排三席 fresh 验证，不能仅以作者 76/0 + 第 4 轮 3 项层序通过放行。
