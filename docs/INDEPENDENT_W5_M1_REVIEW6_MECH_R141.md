# W5 M1 第六轮独立验证 — 机制 / 音频（R141）

> 独立只读验证代理：fresh `w5-review6-mech`；Timeline：tree=`tree-e9fc03cd373e4dd5`，task=`w5-review6`。
> 项目：`D:\all\项目\PVZGodotZP`；HEAD=`3c2fba2d9cc450d4bc8e467f8d5c3b6777865892`（3c2fba2，R60「lower stage layers below row0 band; same-tick and frozen blend decrement」）。开工 `git status --short` 为空；收尾时仅另有他席未跟踪 `docs/INDEPENDENT_W5_M1_REVIEW6_VISUAL_R141.md`（非本席产出）。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。本席未改 production/test、未 commit；仓库内只新增本报告。外置副本/日志在 `work\w5-review6-mech-r141` 与 `runs\w5rev6mech_*`。
> 运行环境：Windows 真实窗口（非 headless）、`--mute`、隔离 APPDATA/profile、seed=20261213、en、800×600 / 1280×720 -Wide；无 HD。

## 0. 结论（先给 lead）

**FAIL / 第六轮仍须打回。** R60 对第五轮 3 项（Stage 降层 row0 / blend 同 tick 与冻住扣减 / target）的修复已在双窗 fresh + 仓库外独立 scratch 探针中复现通过；但本席换到 **5-1 可达的 chill（减速）** 角度，发现一个仍未修的 G2 机制缺口 → 新 FAIL `REVIEW6-MECH-01`：被减速的 Bungee 动画仍按原速推进（2×），且 Grabbing 相位仍固定 63 tick 就举走植物，原版按 chilled reanim 应 125 tick。

| 编号 | 严重度 | 结果 | 摘要 |
| --- | --- | --- | --- |
| **REVIEW6-MECH-01** | 中高（G2 减速/动画/相位时长） | **新 FAIL（双窗逐字）** | 5-1 卡池含 `SNOW_PEA` / `ICE_SHROOM`。源 `ApplyAnimRate` 在 `mChilledCounter>0` 时把 body reanim `mAnimRate` 减半（24→12），项目 `BungeeAnimElapsed++` 不看 `ChilledTicks`：idle 10 tick 光标 `.512→.632`（源 `.512→.572`），grab 5 tick `.016→.096`（源 `.016→.056`）；Grabbing 退出源按 anim `mLoopCount`（chilled 125 tick），项目 `BungeeAnimElapsed>=grabTicks(63)` 仍 63 tick 就 `LiftTarget`，**提前 62 tick 举走植物**。 |

第五轮 3 项复验汇总：

| 第五轮项 | 第六轮判定 | 独立 scratch 证据 |
| --- | --- | --- |
| REVIEW5-VIS5-01/data **Stage 降层 row0**（影/墓碑/初始 Bungee 不再被背景盖） | **PASS** | 活体 CanvasItem：Stage local/eff = **-20/-20**、PoolCaustic **-19/-19**、GraveLayer_0 **-10/-5**、GroundShadowRow_0 **-9/-4**、BungeeShadowRow_0 **-8/-3**、row0 Z_01 eff **15**；只隐藏 `GroundShadowRow_0` 的 on/off 像素差 **902（800）/1325（1280）** >0。根级负 z 子节点只有 StageLayer、PoolCausticLayer 两个，-20 与 -9 之间没有其它根层。 |
| REVIEW5-MECH-01 **blend 同 tick（5→4 / 20→19）+ cursors** | **PASS** | 自然 landing T0（一次 `rt.Step`）：phase=6 clip=`anim_idle` counter=**4** norm=**.512** active timer=300；序列 **[4,3,2,1,0]** / norms **.512,.524,.536,.548,.560**。空目标自然 Grabbing T0：phase=7 clip=`anim_grab` counter=**19** norm=**.016** flag=false；序列 **[19,18,17,16]** / **.016,.032,.048,.064**。同一 Host tick 再 `SyncVisualFrame`×2 仍 4/.512、19/.016。 |
| REVIEW5-MECH-02 **冻住 blend 仍扣减** | **PASS** | T0=4 后立刻 `IceTrapTicks=300`，6 次 `rt.Step` → **[3,2,1,0,0,0]**，elapsed 全 0、norm 恒 .512、timer 300、phase 6、ice 294。`IceTrapTicks=1` 解冻 tick：counter 0、elapsed 1、norm .524、timer 299、ice 0（无残留 blend）。再进 Grabbing 19/.016 后冻住：**[18,17,16]**、elapsed 0、norm .016。 |
| REVIEW5-VIS4-01 **target > hit/thaw 253** | **PASS** | 真实 bait Cabbage (3,2) 有效抓取：root local **250** / eff **255**、ARMS eff **257**、paper target eff **259**（actor-local 4，band **254** = `ProjectileSlot+4`）、`ZombieEffectZ(valid,0)=253`；解冻新节点 z **253** eff **258** < target **259**、> root 255 / ARMS 257，`iceTicks=0`，仍 Grabbing。空目标 Grabbing：root 193/eff198、flag=false、`ZombieEffectZ0=197`、target band 254 / eff259。 |

## 1. 本轮 fresh 实跑基线

| 检查 | 本轮实测 | 证据 |
| --- | --- | --- |
| `git rev-parse HEAD` / 开工 status | 3c2fba2d9cc450d4bc8e467f8d5c3b6777865892 / clean | 本会话首个命令 |
| 作者 R49W5M1Probe 800×600 fresh（含 build） | exit0，**88 pass / 0 fail**；`R49 VALUES ... pass=77 fail=0 ... bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；battle digest `9C054AD5209480E2 len=1068`；window (800,600) | `runs\w5rev6mech_800\run.log:15,257,498,682` |
| 同上 1280×720 -Wide，`-NoBuild` | exit0，**88 pass / 0 fail**，VALUES 同字段，同 digest `9C054AD5209480E2 len=1068` | `runs\w5rev6mech_1280\run.log:257,498,682` |
| 全量 Core `dotnet test ...Core.Tests.csproj --no-build --nologo` | **1926 passed / 0 failed** | `work\w5-review6-mech-core.log` |
| CoordinateGate / LevelIdGate | **PASS 202 files** / **PASS 183 files** | `work\w5-review6-mech-coord.log`、`...-id.log` |
| 外置独立 scratch `W5Review6MechProbe.tscn` 800×600 / 1280×720 | 双窗 **20 pass / 3 fail**；3 fail 全部是 §3 的 chill 预期正确断言（idle rate、grab rate、grab 时长）；其余 20 条为 Stage/blend/freeze/target 正向；除 tag/wide/pixel 计数外双窗逐字同值 | `runs\w5rev6mech_scratch800\run.log:202,204,206,214`；`...scratch1280\run.log:202,204,206,214` |

作者 R49 新增 R60 断言摘要（本轮 fresh 读值，800/1280 同）：`idle T0counter=4 T0norm=0.512 ... frozen=[3,2,1,0,0,0] T0incl=[4,3,2,1,0,0,0] frozenElapsed=[0,...] frozenCursor=0.512×6 ice=294 timer=300 phase=6; thaw idlenorm=0.524 elapsed=1 counter=0; grabClip=anim_grab T0counter=19 T0norm=0.016 ... next=[18/0.032,17/0.048]; flag=False`（`runs\w5rev6mech_800\run.log:293`）。R60 row0 实窗：`stageZ=-20 stageEff=-20 shadowZ=-9 shadowEff=-4 z01ActorEff=15 graveEff=-5 ... diffPixels=1058`（:677）；`rootLocal=-7 rootEff=-2 stageEff=-20 plantEff=5 spriteVisible=True diffPixels=6516`（:681）；chooser preview `shadowEff=-3 stageEff=-20 bodyEff=12 diffPixels=1557`（:181）/`bodyPixels=3410`（:184）。

## 2. 第五轮 3 项复验（独立 scratch，非转述作者）

本轮新方法：把 HEAD 3c2fba2 整树（src/assets_local/.godot）复制到仓库外 `work\w5-review6-mech-r141\scratchproj`（与主仓 hash 比对一致），只在该副本新增 `src\Dev\W5Review6MechProbe.cs/.tscn`；独立 runner `work\r142-review6-mech-scratch.ps1` 在真实 800×600 与 1280×720 各跑一次。探针用 `Engine.TimeScale=0` + 真实 `LevelRuntime.Step()`；真实 5-1 chooser→Battle（profile Level=41，cabbage_pult 入 6 卡）。

### 2.1 REVIEW5-VIS5-01 — StageLayer 降层后 row0 实际可见（PASS）

- 代码（HEAD）：`src\Level\LevelLayerZ.cs:35-41` 新增 `Stage=-20`、`PoolCaustic=-19`、`LowestBoardZ=EntityRoot(5)+RowBandZ.IceOffset(-14)=-9`；`src\Level\LevelScene.cs:636-653` 把 `_stageLayer.ZIndex=Stage`、`_poolCausticLayer.ZIndex=PoolCaustic`。R58 的 RowBandZ 负槽（`src\Core\RowBandZ.cs:26-35`）与 EntityRoot=5 原封未动 → row0 Ice local -14 = eff -9 > Stage -20。
- 活体实测（双窗同值）：`stage=-20/-20 caustic=-19/-19 grave0=-10/-5 groundShadow0=-9/-4 bungeeShadow0=-8/-3`（scratch800:164）。`scene.GetChildren().OfType<CanvasItem>().Where(ZIndex<0)` 只有 `StageLayer:z-20, PoolCausticLayer:z-19`（:163）：降层没有把别的根级节点留在 Stage 与最低板层之间，也没有新增可疑负层。
- 实际绘制证明（不是只看 z 数字）：真实 row0 静止 Z_01（X=440，`aiEnabled=false`）→ 只切 `GroundShadowRow_0.Visible` 的整屏 A/B，`ChangedPixels=902`（800）/`1325`（1280）>0（:180），证明普通行影确实画在 -20 不透明 Stage 之上；其 eff 链 **Stage -20 < Grave -5 < GroundShadow -4 < actor 15**。R49 fresh 另给出 chooser preview row0 Bungee 影 `diffPixels=1557/2238`、body `3410/4923`、battle row0 shadow `1058/1550`、initial Bungee body `6516/9388`（作者 log 181/184/677/681，1280 同名行）——与本席方向一致（视觉像素归视觉席，本席只确认机制层链）。
- 结论：R60 Stage 降层主路径成立。未发现 5-1 可达的「背景盖 row0」新反例；`PoolSparkly` 仍 eff 2（root5-3）在 Stage 上、原相对序未变。

### 2.2 REVIEW5-MECH-01/02 — blend 同 tick 与冻住扣减（PASS）

- 代码（HEAD）：`src\Presentation\Actors\PlantZombieActors.cs:2810-2826` 只在 phase entry `StartBlend(5/20)`；`2781/2785` 的 cursor 用 `(elapsed+1)`；同文件 `2821-2826` 再按 `Host.Tick` 变化且 `HasActiveBlend` 时恰调一次 `StepBlendTick()`，同 tick 多渲染帧不重复；`src\Presentation\Actors\ActorSprite.cs:1181-1182,1213-1219` 给 Bungee 传 `stepBlendOnCursorChange:false`，不再与外部驱动相撞。`Actor.cs:680-686` 每个 100Hz `Actor.Tick(host)` 末尾 `SyncVisualFrame()`；`LevelRuntime.Advance.cs:38,83` 每 tick `Tick++` 后 `Bridge.Tick(Tick)`，故每 tick 恰消费一次。
- 独立实窗（800/1280 逐字，scratch800:182-188）：
  - 自然 landing（真实 Z_21 X=280 row2，`Altitude=8, StateTimer=0, BungeeAnimElapsed=0` → 一次 `rt.Step()`，同 tick Diving→AtBottom）：`phase=6 clip=anim_idle blend=4 norm=.512 active=True timer=300`；再 `SyncVisualFrame()`×2 仍 `blend=4 norm=.512 active=True`；后 4 次 Step：`[4,3,2,1,0]` / `.512,.524,.536,.548,.560`，active 结束为 False。
  - 清 `StateTimer=0` → 一次 Step 自然 AtBottom→空目标 Grabbing：`phase=7 clip=anim_grab blend=19 norm=.016 active=True flag=False`；后 3 次：`[19,18,17,16]` / `.016,.032,.048,.064`。
  - 冰冻（另一只 X=360）：T0 `phase=6 blend=4 norm=.512 timer=300`；`IceTrapTicks=300` 后 6 次 Step → `[3,2,1,0,0,0]`、`elapsed=[0,0,0,0,0,0]`、`norm=.512`×6、`timer=300`、`phase=6`、`ice=294`（scratch800:192-193）。`IceTrapTicks=1` → Step：`blend=0 elapsed=1 norm=.524 phase=6 ice=0 timer=299`（:194-195）。`StateTimer=0` → Step：Grabbing `19/.016`（:196）；Grabbing 中 `IceTrapTicks=300` 后 3 次 → `[18,17,16]`、elapsed=0、norm=.016（:197）。
- 结论：REVIEW5-MECH-01 与 REVIEW5-MECH-02 关闭；R60 的三处同 tick/冻住处理未发现回归。

### 2.3 REVIEW5-VIS4-01 — target 层仍严格高于 hit/thaw 且低于下一行（PASS）

- `ActorRenderOrderRules.cs:61-77,94`：valid/projectile Bungee `ZombieEffectZ(actor,0)=ProjectileSlot+3=253`；`BungeeTargetZIndex(row)=ProjectileSlot+4=254`；mower=260；下一行 Ice=286。`ZombieEffectZ(valid,1)=254` 与 target 同 band（第五轮已记 residual，见 §4）。
- 独立实窗（scratch800:209-212，1280 同）：真实种 P_33 Cabbage 于预置盆 (3,2) → 真实 Z_21 置 AtBottom targetCol=3、`StateTimer=0` → `rt.Step()`：`phase=7 flag=True rootLocal=250 rootEff=255 armsEff=257 targetLocal=4 targetEff=259 ZombieEffectZ0=253 BungeeTargetZIndex(2)=254 held=39`，target node Visible。随后 `IceTrapTicks=1 → rt.Step()` 新节点 `z253 eff258 < target eff259`，`> root eff255`、`> ARMS eff257`，`iceTicks=0`，phase 仍 7 Grabbing；`newKids=[@Node2D@24:z253]`。
- 空目标 Grabbing：rootLocal193/eff198、flag=false、`ZombieEffectZ0=197`（BungeeInitialEffect）、target band 254/eff259（scratch800:189-190）。
- 结论：target 主路径 PASS；R60 未动这些常量，数值与第五轮一致。

## 3. 新 FAIL — REVIEW6-MECH-01（中高，G2）：chilled Bungee 的 anim rate 未减半；Grabbing 提前 62 tick 举走植物

### 3.1 原版证据

- `Zombie.cpp:7526-7544` `ApplyChill`：`mChilledCounter = max(1000/2000, …)`，随即 `UpdateAnimSpeed()`。
- `Zombie.cpp:6640-6646` `ApplyAnimRate`：`aBodyReanim->mAnimRate = IsMovingAtChilledSpeed() ? theAnimRate * 0.5f : theAnimRate;`；`Zombie.cpp:6596-6599` `IsMovingAtChilledSpeed()` 在 `mChilledCounter > 0` 时返回 true（Bungee 不属 Dancer 分支）。`UpdateAnimSpeed`（6649-6662）只在 `IsImmobilizied()`（IceTrap/Butter）时给 rate 0；chill 只减半、不停表。
- `Zombie.cpp:2898-2910` `PlayZombieReanim` 每次换 clip（drop/idle/grab/raise）末尾都调 `UpdateAnimSpeed()` → Bungee 被 chill 时相应 rate 取半：24→12、36→18。
- `PvzpLib\Reanimator.cpp:427-434`：`mAnimTime += SECONDS_PER_UPDATE * mAnimRate / mFrameCount`；`441-463` loop 处理：`PLAY_ONCE_AND_HOLD` 在 `mAnimTime >= 1.0f` 置 `mLoopCount=1`、钳 1.0。
- `Zombie.cpp:1365-1372` Grabbing 的唯一退出条件：`if (aBodyReanim->mLoopCount > 0) { BungeeLiftTarget(); mZombiePhase = PHASE_BUNGEE_RISING; }`（不是固定 phase counter）。`Zombie.cpp:1341-1344` 只有 `IsDeadOrDying() || IsImmobilizied()` 才早退，chilled 仍运行 UpdateZombieBungee。
- 5-1 可达：`src\Data\Levels\5-1.json:29-35` chooser pool 含 `SNOW_PEA`（并有 `ICE_SHROOM`）；`src\Level\LevelRuntime.Update.cs:602-609` 雪豆命中按 `projectile.ChillTicks`(1000) 调 `ApplyChillToActor`；`src\Actors\NightPlantComponents.cs:227-236` `CanBeChilled` 不排除 Z_21（只排 Zamboni/有雪橇的 Bobsled/死/舞者起立/地下等）；Ice-shroom 也走 `ApplyChill(true)`（ChilledTicks 2000）。本席探针直接调公开 `ActorSimulation.ApplyChill(chb, 1000, 0.4f)`（返回 true，ChilledTicks 1000→990）写入的状态与雪豆命中同一路径。
- 数值：anim_idle 20 帧、rate 24 → 每 100Hz tick mAnimTime +24*.01/20=**.012**；chilled 12 → **.006**。anim_grab 15 帧 → 正常 **.016**，chilled **.008**。所以 chilled 的 Grabbing 要 125 次 Update（含 entry tick）才到 `mAnimTime>=1`，下一 tick 才 `LiftTarget` = **T0+125**（非 chill 是 T0+63，与项目 63 一致）。

### 3.2 项目缺口

- `src\Actors\BungeeComponent.cs:196-207`：只 `if (actor.IceTrapTicks > 0) return;`，随后**无条件** `actor.StateTimer--; actor.BungeeAnimElapsed++;`——整个文件没有读 `ChilledTicks`；`ActorSimulation.cs:302-303` 只把 `ChilledTicks` 递减。
- `src\Presentation\Actors\PlantZombieActors.cs:2778-2789`：AtBottom/Grabbing/Rising 等所有 Bungee clip 的 `rate` 硬编码 24/36，normalized 用 `(elapsed+1)*rate/...`；Chilled 时仍用满速率。
- `src\Actors\BungeeComponent.cs:222-228`：Grabbing 退出 = `actor.BungeeAnimElapsed >= _grabTicks`（`grabTicks=63`，`src\Data\GameData\actors.json:13464`；`BungeeComponent.cs:46` 读入）。这是把原版的「anim 播完（mLoopCount）」近似成固定 tick 数；chill 后 anim 需 125 次 Update，但项目仍 63 tick 就 `LiftTarget`。
- 影响不仅「画面快慢」：Grabbing 举着植物的持续时间、`LiftTarget`（FOLEY_FLOOP、植物 RisingWithBungee、此后可被烧/死清）都比原版早 62 tick 发生；AtBottom 的 300 tick `StateTimer` 在源不受 chill 影响（只受 immobilize），修复时不能把相位计时一并减半。

### 3.3 本轮独立实窗复现（双窗逐字相同）

```text
R6M OBS chillApplied=True chilledTicks=1000 factor=0.4 norm=0.512 blend=4
R6M OBS chilledNorms=0.512,0.524,0.536,0.548,0.56,0.572,0.584,0.596,0.608,0.62,0.632 blends=4,3,2,1,0,0,0,0,0,0,0 chilledTicks=1000,999,998,997,996,995,994,993,992,991,990
R6M FAIL REVIEW6 FINDING BUNGEE-CHILL-RATE: ... | observedNorms=[0.512,...,0.632] observedDelta10=0.12 sourceChilledDelta10=0.06
R6M OBS chilledGrab clip=anim_grab T0blend=19 norms=0.016,0.032,0.048,0.064,0.08,0.096 blendNow=14 chilledTicks=984
R6M FAIL REVIEW6 FINDING BUNGEE-CHILL-RATE (grab): ... after5=0.096 delta=0.08 sourceChilledDelta5=0.04
R6M OBS chilledGrabDuration stepsFromT0=63 phase=8 elapsed=0 chilledTicks=926 clip=anim_raise
R6M FAIL REVIEW6 FINDING BUNGEE-CHILL-GRAB-DURATION: ... observedStepsFromT0=63 phase=8 ... sourceChilledExpected=125
R6M SUMMARY tag=w5rev6mech_scratch800 wide=0 pass=20 fail=3 ...
```

原始行：`runs\w5rev6mech_scratch800\run.log:200-206,214` 与 `...\scratch1280\run.log:200-206,214`（逐字同值；1280 仅 tag/wide 与像素 A/B 数不同）。复现序列：真实 5-1 Battle → `Bridge.Spawn(Z_21, X=440, row2)` → `Sync` → 设 `Altitude=8, StateTimer=0, BungeeAnimElapsed=0, BungeeTargetCol=5, BungeeTargetPlantHandle=0` → `rt.Step()`（自然 Diving→AtBottom T0：phase6、clip anim_idle、blend=4、norm=.512）→ `ActorSimulation.ApplyChill(chb, 1000, 0.4f)`（true，ChilledTicks 1000）→ 10 次 `rt.Step()` 读 norm（`.524…632`，每 tick +.012；源 chilled 应 +.006）→ `StateTimer=0; rt.Step()` 进 Grabbing（chilled 仍在，T0=19/.016）→ 5 次 Step 读 `.032…096`（源 chilled 应 +.008/tick）→ 继续 Step 到 phase!=Grabbing：**63** 步（源 chilled 125）→ `phase=8 anim_raise`，此时 ChilledTicks 仍 926>0。

补充：chilled 期间 blend counter 本身仍按 **4,3,2,1,0** 正确递减（scratch:201 blends 序列），所以这不是 R60 blend 修复的回归，而是 Bungee 的 **rate/chill 分支**与 Grabbing 退出条件未按源实现。作者 R49 的 88 条断言没有 chill Bungee 场景，故 88/0 不覆盖本项。

### 3.4 修复方向（打回要求）

1. Bungee 的动画时间要单独受 `ChilledTicks > 0` 影响：被 chill 时所有 Bungee clip 的进率取半（idle/drop 24→12、raise 36→18），并把 blend/cursor 与「已推进的动画时间」对齐（entry tick 的同 tick +1 也要用减半后的量，如 chilled idle T0 应为 .5+12*.01/20=.506 而不是 .512）。不要用 `BungeeAnimElapsed` 同时充当相位倒计时。
2. Grabbing 退出改为按原版 anim 完成（`mAnimTime>=1`/loopCount 等价量）判定；至少让它随 chilled 时长变化（chilled 应 ~125 tick 后 `LiftTarget`，不 chill 仍 63）。AtBottom `StateTimer=300` 保持不受 chill 影响。
3. 补双窗真实实窗回归：雪豆命中（或 `ApplyChill(1000,0.4)`）后 Bungee AtBottom 每 tick cursor 增量 .006、Grabbing .008、Grabbing→Rising 发生在 ~125 tick，解冻/失效后恢复满速；并验证不被冻住（IceTrap）时 blend decrement/其它已过项不回归。

## 4. 非 FAIL 观察 / 限制

- **default offset tie 仍在（residual，不是本轮新 FAIL）**：valid-grabbing Bungee `ZombieEffectZ(actor, offset=1)` 返回 `50+3+1=54`，与 `BungeeTargetZIndex(row)=ProjectileSlot+4=54` 同 band（scratch800:212：`ZombieEffectZ(validGrabbing,1)=254 == target band 254`）；初始 Bungee 的 `ZombieEffectZ` 仍忽略 offset（固定返回 `BungeeInitialEffect(row)`）。与第五轮 §4 相同，5-1 当前可达调用中没有默认 offset=1 打 valid Bungee 的路径，未单列 FAIL；继续建议把 target 抬到 55 或默认 offset 调开，避免后续 5-2+ 踩线。
- **音频**：R60 diff 仅 `LevelLayerZ.cs / LevelScene.cs / ActorSprite.cs / PlantZombieActors.cs`（+Dev probe/docs），没有任何 foley / 音乐 cue 名称、样本、调度或共享 RNG 改动；本轮双窗均 `--mute` 真窗，未做扬声器听感/波形，不宣称音频逐项重扫全过。未发现 R60 新音频顺序问题。
- 本席未重跑 validate-data、CapabilityReport、1-1 selftest、save golden、R92/R123/R175 等旧探针（R123 的 R60 断言作者自述因 3-1 Intro 前置失败 10/4，本席未复跑，不把它算绿）；只跑了 Core 1926、两静态门禁、R49 双窗、独立 scratch 双窗。5-2..5-10、5-5 BungeeBlitz、Umbrella/HitOuchy、黄油 immobilize、RoofCleaner cache 像素仍不在 M1 验证范围。
- 本轮 scratch 的 3 个 fail 全是「期望正确值」断言，分别对应同一个新 FAIL 的 idle/grab/时长三个可观测面；20 条 pass 为 Stage/blend/freeze/target 正向与截图。未修改主仓 production/test。

## 5. 复现命令 / 证据索引

```powershell
# 作者探针双窗（本席 fresh tag）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev6mech_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev6mech_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild
# Core / 静态门禁
dotnet test D:\all\项目\PVZGodotZP\tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo
pwsh D:\all\项目\PVZGodotZP\tools\fidelity\CoordinateGate.ps1
pwsh D:\all\项目\PVZGodotZP\tools\fidelity\LevelIdGate.ps1
# 外置独立 scratch（只在 work\w5-review6-mech-r141\scratchproj 新增 W5Review6MechProbe.cs/.tscn；不属被审仓库）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review6-mech-scratch.ps1 -Tag w5rev6mech_scratch800 -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review6MechProbe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review6-mech-scratch.ps1 -Tag w5rev6mech_scratch1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review6MechProbe.tscn -TimeoutSec 600 -NoBuild
```

- 主仓 fresh：`D:\all\项目\DSH工作区\runs\w5rev6mech_800\run.log`、`...\w5rev6mech_1280\run.log`（均 88/0；digest :257/:499；R60 断言 :181/:184/:293/:677/:681；SUMMARY :682）；`work\w5-review6-mech-core.log`、`...-coord.log`、`...-id.log`。
- 独立 scratch：`D:\all\项目\DSH工作区\runs\w5rev6mech_scratch800\run.log`、`...\w5rev6mech_scratch1280\run.log`（双窗 20 pass / 3 fail；正向 :162-164,180,182-197,199,211,213；新 FAIL :202,204,206；SUMMARY :214）；截图 `...scratch800/w5rev6mech_scratch800_row0_z01_shadow_on.png` / `_off.png`（1280 同名）。
- 外置副本与探针：`D:\all\项目\DSH工作区\work\w5-review6-mech-r141\scratchproj\src\Dev\W5Review6MechProbe.cs`（.tscn 同目录；未执行于被审仓库）；runner `work\r142-review6-mech-scratch.ps1`；构建日志 `work\w5-review6-mech-scratch-build.log`。
- 原版引用相对 `work\pvz_research\_src\PvZ-Portable\src\Lawn\`：`Zombie.cpp:1234-1250,1292-1338,1341-1400,2898-2910,4311-4402,6596-6662,7526-7544`；`PvzpLib\Reanimator.cpp:427-434,457-463,508-509,1083-1100,1335-1344`。
- 项目行号按 HEAD 3c2fba2：`src\Level\LevelLayerZ.cs:35-41`；`src\Level\LevelScene.cs:636-653`；`src\Core\RowBandZ.cs:26-35,48-52`；`src\Presentation\Actors\PlantZombieActors.cs:2778-2828`；`src\Presentation\Actors\ActorSprite.cs:1181-1221`；`src\Actors\BungeeComponent.cs:196-230,291-306`；`src\Actors\ActorSimulation.cs:284-303,1090-1097`；`src\Actors\ActorInstance.cs:817-825`；`src\Actors\ActorRenderOrderRules.cs:61-77,94`；`src\Actors\NightPlantComponents.cs:227-236`；`src\Level\LevelRuntime.Update.cs:602-609`；`src\Level\LevelRuntime.Advance.cs:38,83`；`src\Level\ActorSceneBridge.cs:501-522`；`src\Presentation\Actors\Actor.cs:237-243,680-686`；`src\Data\Levels\5-1.json:29-35`；`src\Data\GameData\actors.json:13464`。

**退回结论**：REVIEW6-MECH-01 未修前不判通过；按 FIDELITY_GATES §4 修复并重做自审后，重新安排三席 fresh 验证。R60 的 Stage/blend/target 三项修复本身已在本轮独立双窗复现通过。
