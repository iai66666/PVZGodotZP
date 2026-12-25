# W5-M3 第三轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m3-review3-data`（只读数据 / 交互 / 预览席，未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review3`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`96e94cc8cbe73d5c9d252fbe6f9c2a8593aec70e`（`96e94cc`，W5-M3 第 2 轮复审全修）。开工时 `git status --short` 只有并行席未跟踪的 `docs\INDEPENDENT_W5_M3_REVIEW3_{MECH,VISUAL}_R141.md`；本席未改 production/test/data、未 commit，仓内只新增本文件。
> 范围：只验 **5-3 / 5-2 / 5-1 边界 / R105–R107 近期改动**；**首通**范围；W5 finished-adventure replay 按 `WORLD5_SCOPE.md` / R96 明确 **deferred**，不作 PASS/FAIL 依据；不重扫 4-1 之前或第四大关旧全量。
> 证据根=`D:\all\项目\DSH工作区`（下文未写全路径均相对此根）；原版对照=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）；项目文件相对项目根。

## 0. 结论（先给 lead）

**FAIL（W5-M3 第三轮数据 / 交互 / 预览席，审定 HEAD 96e94cc，首通范围）— 本席新发现 1 条产品级 FAIL（W5-M3-R3-DATA-01）；另独立确认了并行 MECH / VISUAL 席本轮的报告存在于仓内，未把它们重复计为本席新 FAIL。**

| 新 FAIL | 严重度 | 一句话 |
| --- | --- | --- |
| **W5-M3-R3-DATA-01** | 高（G7 RNG 流 / G2 出生状态） | **Z_22 在场出生仍少消耗原版 `LoadReanim → StartWalkAnim(0)` 的 1 次 generic `PickRandomSpeed` + 1 次 `Rand(2)`**：R107 把「CARRYING 才用 .79..81」提前套在第二次掷速上，却跳过了原版位于其前面的第二次 `StartWalkAnim`。原版每次在场 Z22 出生消耗 **3 次速度抽 + 1 次 Rand(2) = 4 draws**（在 variant、groan 两抽之后），项目只消耗 **generic 1 次 + carry 1 次 = 2 draws**；共享 MT19937 永久提前 2 抽，后续所有随机序列错位。 |

**fresh 官方探针本席实跑全部绿**：`R105W5M3Probe` 800×600 与 1280×720-Wide 各 **63 pass / 0 fail**；`R93W5M2Probe` 双窗各 **136 / 0**；`R49W5M1Probe` 双窗各 **144 / 0**、`VALUES 91/0` 同值。**这些 PASS 是真的**；R106/R107 修复项（街景 Z_22、KERNEL/BUTTER 字段、ApplyButter 门、400t 冻结、破盾吃中 cursor、死亡清 butter、固定破盾粒子偏移、放梯回退等）都在本席 fresh 日志里复现。**但官方 63 项和 `W5M3R107Tests` 对 Z22 出生只断言 speed 落在 `.79..81`，从不数 RNG draw；因此 63/0 抓不到本条。**

本席新方法（相对前两轮 DATA）：① 把 `Zombie::ZombieInitialize` 的**执行顺序**逐行走完（`PickRandomSpeed` → `LoadReanim` → `StartWalkAnim` → switch），而不是只看最终 branch；② 用仓外 scratch 直接对 `Mt19937.StateHash` 做「spawn 后 RNG 状态 == 原始序列第 N 抽之后的状态」的等值证明（实测落 `...\rngcheck\rngcheck.out`）。

## 1. 已读 / 范围 / 边界

- 已读：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §2.0–2.4、§3.1/3.2（KERNEL_PULT / LADDER_ZOMBIE）、§6、§8 首通/deferred；`docs\W5_M3_R105.md`、`W5_M3_R106.md`、`W5_M3_R107.md` 全文；`docs\W5_M2_R104.md`；`INDEPENDENT_W5_M3_REVIEW1_DATA_R141.md`、`INDEPENDENT_W5_M3_REVIEW2_DATA_R141.md` 全文（并读 REVIEW2 MECH 的关键节）；`INDEPENDENT_W5_M2_REVIEW15/16/17_DATA_R141.md` 的结论与方法。
- 代码：`src\Actors\WalkerComponent.cs`、`LadderComponent.cs`、`ActorSimulation.cs`、`ActorInstance.cs`、`src\Dev\R105W5M3Probe.cs`、`tests\...\W5M3R107Tests.cs`、`src\Core\Mt19937.cs` 对应段；`src\Data\Levels\5-3/5-2/5-1.json`。
- 源：`Zombie.cpp` 142-250、291-302（LADDER Initialize）、1039-1067（LoadReanim）、1182-1225（PickRandomSpeed）、6754-6798（StartWalkAnim）、4404-4433（UpdateClimbingLadder）、4634-4657（UpdatePlaying 门）、6247-6295（DrawButter）、8493-8563（RemoveButter/ApplyButter）、8846-8887（DetachShield）；`Board.cpp:600-797`（PickZombieWaves）；`CutScene.cpp:496-592,130-146`（街景/预览）。
- 边界：未重扫 4-1 之前 / W4；未验 5-4..5-10 的未实现内容；未验 finished-adventure replay。所有 Godot 探针 `--mute`；未做听感/录波；未自然打通 20 波/奖励。未跑 Core 全量 / golden / selftest / validate-data / capability / gates（不把未跑项写成 PASS）。

## 2. fresh 官方双窗实跑（HEAD 96e94cc，本席实跑）

| 检查 | 结果 | 证据（相对 `D:\all\项目\DSH工作区`） |
| --- | --- | --- |
| 官方 runner 内 Debug solution build | exit0；0 warnings / 0 errors（4.64 s，`build.log` 84 B） | `runs\w5r3data_m3_800\build.log` |
| `R105W5M3Probe` 800×600（locale en） | exit0；**63 pass / 0 fail**；716 行；5 PNG；visible=800x600 | `runs\w5r3data_m3_800\run.log:553` SUMMARY；SHA256 `BEA365D00854F3B8A74A2EC5485828406FE1D5D4B677251D1030DB5707BCEFBC` |
| `R105W5M3Probe` 1280×720-Wide（`-NoBuild -Wide`） | exit0；**63 pass / 0 fail**；713 行；5 PNG；`WIDESCREEN ... position=(133,0) size=(800,600) visible=(1066,600)` | `runs\w5r3data_m3_1280\run.log:553` SUMMARY、`:32,267`；SHA256 `730AC5DCC7A44204AD42E4F2E4F081B8EB168C18241D999C4D3708B70F5414E7` |
| `R93W5M2Probe` 5-2 800×600（locale-neutral 副本 `work\r142-chooser-rerun-r13data.ps1`，仅删 `--locale/--lang`） | exit0；**136 pass / 0 fail**；3947 行；24 PNG | `runs\w5r3data_m2_800\run.log:3160` SUMMARY；SHA256 `3491A5FE6D0D38C6D539B523162274B91263C6F76B1AC21FA6118D5F42F5D041` |
| `R93W5M2Probe` 5-2 1280×720-Wide（同上，`-NoBuild`） | exit0；**136 pass / 0 fail**；3953 行；24 PNG | `runs\w5r3data_m2_1280\run.log:3168` SUMMARY；SHA256 `EBC526EDB551B60C3401B362F79AE4EB48CCDBC7D1F8560FA5B147CCFFB0414F` |
| `R49W5M1Probe` 5-1 800×600（默认 runner，`-NoBuild`） | exit0；**144 pass / 0 fail**；VALUES **91/0**；3083 行；37 PNG | `runs\w5r3data_m1_800\run.log:536` VALUES、`:2414` SUMMARY；SHA256 `A0BE6FAB54BB870FA3A2CFF2AEAA7494A75F4D2AB38CCB88B27A8298C39137EB` |
| `R49W5M1Probe` 5-1 1280×720-Wide（默认 runner，`-NoBuild`） | exit0；**144 pass / 0 fail**；VALUES **91/0**；3080 行；37 PNG | `runs\w5r3data_m1_1280\run.log:536` VALUES、`:2414` SUMMARY；SHA256 `19624F756107476380B944E27F8704E1BD27A0A85EDA7E75DF0E084FB1E2DDA2` |

六份 `run.log` 尾行均为 `META exit=0 timedOut=False ...`；无 `FAIL` 行。两窗 R49 VALUES 同值：`pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`。

复现命令（cwd `D:\all\项目\DSH工作区`）：

```powershell
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r3data_m3_800  -Locale en -Resolution 800x600  -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r3data_m3_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r3data_m2_800  -Locale en -Resolution 800x600  -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r3data_m2_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r3data_m1_800  -Locale en -Resolution 800x600  -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r3data_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
```

## 3. 新 FAIL 详述 — W5-M3-R3-DATA-01：Z_22 在场出生缺 `LoadReanim` 的 generic 掷速 + `Rand(2)` 两抽

### 3.1 原版链路（源，逐行）

1. `Zombie.cpp:240`：`PickRandomSpeed();`（Initialize 第一次，generic）。此时 `mZombiePhase` 仍是 `:198` 设的 `PHASE_ZOMBIE_NORMAL` → `:1218-1220` 走 `RandRangeFloat(0.23f, 0.37f)`。
2. `Zombie.cpp:246-249`：`gZombieDefs[LADDER].mReanimationType=REANIM_LADDER`（`:105`）≠ NONE → `LoadReanim(REANIM_LADDER)`。`LoadReanim` 对 `IsOnBoard()==true` 走 `:1061-1064` → **`StartWalkAnim(0)`**。
3. `StartWalkAnim` `:6760` 先 `PickRandomSpeed()`：CARRYING 尚未设置（switch 还在后面）→ 仍 generic `RandRangeFloat(0.23,0.37)`（**第二次 generic 速度抽**）；`:6779` `int aWalkAnimVariant = Rand(2);`（**第 3 抽**）→ `:6789-6795` 播 `anim_walk2`/`anim_walk`。
4. 回到 switch `:291-302` 的 LADDER 分支：`:298` `mZombiePhase = PHASE_LADDER_CARRYING;` `:299` `StartWalkAnim(0);` → `:6760 PickRandomSpeed()` → `:1209-1211` `RandRangeFloat(0.79f, 0.81f)`（**第四次速度抽、也是该次出生的第 4 抽**）→ `:6761-6763` `PlayZombieReanim("anim_ladderwalk", ...)`，**不再抽 `Rand(2)`**。

→ 在场 Z22 在 variant（AddZombieInRow `:2650` `!Rand(5)`）与 groan（`:193` `RandRangeInt(300,400)`）之后，共 **3 次 `RandRangeFloat` + 1 次 `Rand(2)` = 4 draws**；最终速度来自第 4 个速度取（`.79..81`），最终 clip=`anim_ladderwalk`。

对照：`IsOnBoard()`（`:4291-4300`）只看 `mFromWave` 不是 `ZOMBIE_WAVE_CUTSCENE(=-2)`/`ZOMBIE_WAVE_UI(=-3)`，所以普通波次/强制 intro 出生在 `ZombieInitialize` 内确实是 on-board；街景 `PlaceAZombie`（`CutScene.cpp:139`）传 `-2`，走 `LoadReanim` 的 `!IsOnBoard()` 分支（`:1046-1060`，idle2/idle，无 carrying、无额外速度抽）→ 预览只 1 次 generic 速度抽，项目现在的预览行为是对的。

### 3.2 项目链路（HEAD 96e94cc）

- `src\Data\GameData\actors.json` Z_22 `components` 顺序为 `[health, armor, ladder, walker]`（fresh `run.log:24` 断言 `comps=[health,armor,ladder,walker]`）；`ActorSimulation.Spawn` `src\Actors\ActorSimulation.cs:128-129` 按序调用 `OnSpawn`。
- `LadderComponent.OnSpawn`（`LadderComponent.cs:98-107`）提前设 `LadderCarrying=true; WalkOverride=_carryWalk;`。
- `WalkerComponent.OnSpawn`（`WalkerComponent.cs:54-96`）：`:73-74` 识别出 `ladderCarryWalk=true`；`:75` `PickRandomSpeed(actor, host, ignoreLadderCarrying:true)` 抽 **1 次 generic**；`:76-77` `if (!IsPreview && _spawnSpeedRolls >= 2) PickRandomSpeed(actor, host)` 第 **2** 次（此时 `LadderCarrying` 已为 true → `.79..81`）；`:89-92` 因 `ladderCarryWalk` **跳过 `RollWalkAnimation`**（不抽 `NextBelow(2)`）；`:20,49` `_spawnSpeedRolls` 被 clamp 到 `1..2`。
- `PickRandomSpeed` 的全部调用点只有 `WalkerComponent.cs:75,77,121,140,275,738,831,911,953` 等，OnSpawn 路径无第三抽；`ActorSimulation.Spawn` 在 walker OnSpawn 之前只有 variant `NextBelow(5)` 与 groan 一抽（`:68-71,95-96`）。
- **结果**：项目在场 Z22 出生只消耗 **2 draws（generic + carry）**，比源少 **2 draws**（缺中间的 generic `PickRandomSpeed` 与 `Rand(2)`）；最终 clip 与速度范围恰好仍落在 `.79..81`，所以只断言范围和 clip 的探针看不出来。

### 3.3 动态复现（仓外 scratch；不改主仓）

- 位置：`work\w5-m3-review3-data-r141\rngcheck\Program.cs`（SHA256 `F786D3F1…327D79`，仅引用主仓已构建的 `PVZGodotZP.Core.dll`，无仓内改动）；输出 `...\rngcheck\rngcheck.out`（SHA256 `0248D49B…401865`）。
- 场景：`var host=new NullActorHost(0x10701u); ActorSimulation.Spawn(catalog, catalog.Get("Z_22"), 0x10701, 330f, 100f, 0, 0, true, host, isPreview:false)`（与 `tests\...\W5M3R107Tests.cs:18-21` 完全同一夹具/seed）。
- 实测输出：

```
seed10701 hash after4=F49DDF0F154C0726
seed10701 hash after6=F49DDD0F154C03C0
spawn speed=0.8064797 carrying=True hostHashAfter=F49DDF0F154C0726
next host draw=977151305 (should equal raw draw #5=977151305)
draw values #1..#8: 921277791,930056243,1502931942,1769492231,977151305,860404389,873999037,1858230705
draw4 carry=0.806479680611044
draw6 carry=0.7980131403114709
```

- 读法：`Mt19937(0x10701)` 原始序列 #1=921277791（variant NextBelow(5)）、#2=930056243（groan）、#3=1502931942（项目 generic、被 ignore 覆盖）、#4=1769492231（项目 carry=.80647968）→ **spawn 后 host 状态哈希恰等于原始「只抽 4 次」的状态**，下一次 host draw 就是原始 #5=977151305。
- 按源顺序应为：#3 generic（被覆盖）、#4 generic、#5 `Rand(2)`（977151305%2=1）、#6 carry=.79801314；spawn 后应处在原始 #6 的状态（`F49DDD0F154C03C0`），下一次 draw 应是 #7=873999037。**项目比源提前 2 抽，且同一 seed 的最终速度值也不对（.80647968 vs 源 .79801314）**。
- 官方 `W5M3R107Tests.cs:19-24` 只 `Assert.InRange(carrying.Speed,0.79f,0.81f)`；fresh 官方 `run.log:475` 只打印 `spawnSpeed=0.79291046 ... placedAt=274`（范围断言），**不数 draw**。这是 63/0 没抓到的原因，也是「新方法」所在。

### 3.4 可达性 / 影响 / 修法

- **可达性**：5-3 首通 wave 10 与 wave 19 的 intro 强制 LADDER_ZOMBIE（`5-3.json` budgets `index10/19`；源 `Board.cpp:735-743` 的 `aWave == mNumWaves/2 || final`）；5-3 的随机点预算也可随机抽出 LADDER。它们全部经同一 `ActorSimulation.Spawn`→Walker OnSpawn 路径（非预览）。第一次入场即开始错位。
- **影响**：共享 MT19937 在每次在场 Z22 出生后少前进 2 步。之后任何随机：后续波次的 `PickZombieType` 花点、随机出怪行/种类、groan、其他僵尸的 `PickRandomSpeed`、植物射击抖动/子弹 1/4 黄油判定等，全部与同 seed 原版错位；G7「RNG 次序」/ G3 RNG 顺序 / G2 出生状态要求同一事件同 draw 数。即使最终显示速度也在 `.79..81` 内，具体数值（如本 seed .80648 vs 源 .79801）不同 → 到达时间、哪 tick 进放置、伤害时序都会移。属产品级 FAIL。
- **与并行 MECH 席本轮 M3-R3-MECH-01 的区别**：对方是「吃完非梯目标→恢复行走」的内联 `PickRandomSpeed + RollWalkAnimation` 多抽 1 个 `Rand(2)`；本条是**出生 OnSpawn 本身就少 2 抽**（在吃任何东西之前已发生），两条独立，均可叠加。
- **建议修法（方向）**：在场 Z22（或通用 `Ladder` 数据）OnSpawn 按源顺序补回 LoadReanim 的 `StartWalkAnim(0)`：先 generic `PickRandomSpeed`（`.23..37`，即使被覆盖）、随后消耗 `NextBelow(2)` 并走 `anim_walk2/anim_walk` 的临时 clip 选择、最后才置 carrying 并做 `.79..81` carry `PickRandomSpeed` + `anim_ladderwalk`（不再 Rand2）。预览（`IsPreview`）保持现状单次 generic + idle。修后按 `StateHash after spawn == 原始第 6 抽状态` 加断言（并保留一个「源 draw 数」的 Core pin），不要只改范围。

## 4. 本轮复验 PASS（仅列本席 fresh/直读确认）

### 4.1 5-3 数据 / 路由 / 预览

- **路由**：fresh `run.log:20` `only 5-1+5-2+5-3 routed among5x; 5-4..5-9 still not; 5-10 cap false; 5-1/5-2 unchanged caps | impl5=[5-1,5-2,5-3] impl54=False`；`docs\CURRENT_CAPABILITIES.md:20-21,82` 一致（可路由 1-1..5-3）。
- **schema/地形**：`5-3.json` `schemaVersion=3,index=43,area=5,sub=3,capabilities.levelScene=true,terrain={roof,rows5,playableRows[0..4]}`；fresh `:16` PASS。
- **chooser/pool**：我直读并程序化比对：`5-3.seedBank.chooser.pool.length=35, required=6`，逐项 `== 5-2.pool(34)+[KERNEL_PULT]`，**不含 COFFEE_BEAN**；`COFFEE_BEAN` 仍是 reward seed、`nextLevel=5-4`（`:17`）。fresh 真窗 `:67,173` 选卡 open，pool35 含 Kernel、required6/cap10。
- **allowed/waves**：`allowedZombies=[ZOMBIE,CONEHEAD_ZOMBIE,LADDER_ZOMBIE]`；20 波，flagWaves `[9,19]`，firstCountdown/replay 1800。按源 `Board.cpp:677-755` 独立重算并逐波比对 budgets：`base=floor(w/3)+1`、旗波 `plain=min(base,8)`、`pointsAfterFlag=floor(base*2.5)-plain-1`（w9=10-4-1=5，w19=17-7-1=9）、intro 在 `w=10,19` 且为 LADDER_ZOMBIE（w10 4-4=0；w19 9-4=5）、w19 missing `CONEHEAD_ZOMBIE` 后 3；forced 列表逐项与预算一致（w9 4×ZOMBIE+FLAG；w19 7×ZOMBIE+FLAG+LADDER）。missing/spend 是原版随机预算的人工资段（scope 已注明不是模拟结果），本席未把它当随机 oracle。
- **intro/表现**：duration 8380、5 camera keyframes、house `PLAYERS_ROOF`、preview music `chooseyourseeds`、capacity10、无 Dave；正片 `grazetheroof`（loopOffset 3.999637188208617）；background5.jpg / offset -220 / seedBankSlots 6；readySetPlant 1830；mowerEntry 550；`stage` 15 盆。fresh `:19,228,236` PASS（15 盆仅 cols0..2 rows0..4，maxX=200）。
- **街景预览（R1-DATA-01 已修）**：`5-3.json intro.streetZombies.types=[Z_01,Z_02,Z_22]`；fresh 双窗 `run.log:79` `preview actors=9 types=[Z_01x6(c=41),Z_02x2(c=17),Z_22x1(c=4)]`、`:80` `candidates=62/62 candidateCounts=[0:41,2:17,21:4]`；按源 `CutScene.cpp:583-588` 的 clamp 公式 6+2+1=9 一致，无 Z_05/Z_03/Z_21。Z22 预览 speed `0.36497122` ∈ `.23..37`（`:95`，预览只 1 次 generic，符合源）。
- **注**：`run.log:78` 的 `anim=anim_ladderwalk` 是 `State.WalkAnimation` 字段日志（`ActorSceneBridge.cs:424-426`），预览实际 Body clip 走 `ChooseIdle`（`:181-183`，`Actor.ZombieActor.OnBound→ApplyIdleVariant`），`run.log:85` 显示 9 只 preview 的 idle variant 混合；不能据该日志字段判 preview clip 错。

### 4.2 KERNEL / BUTTER（含前两轮 DATA / MECH 修复）

- 数据直读：KERNEL rotStart 0 / speed [-.2,-.08] / minZ -30 / drawScale .95；BUTTER rotStart -.879645943 / speed [-.08,-.02] / minZ -32 / drawScale .8；均 lobbed、damage 20/40、flags13（fresh `:22`）。
- fresh live 值：`:250` `KERNEL start=0 speed=-0.105579846 scale=0.95; BUTTER start=-0.87964594 speed=-0.051554598 scale=0.8`；`:251` `kernelStarts=1 butterStarts=1 shots=2`（真实 1/4 Rand(4) 切换）；`:253` 实击 KERNEL 20 / BUTTER 40、flags13、ButterSplat 当 tick 生成；`:254` 命中设 400；`:258` 400t 冻结期间 X 不变、归 0 同 tick 恢复、overlay 0 隐藏。
- R106/R107 冻结矩阵：`:25` BUNGEE diving 拒/AT_BOTTOM 400 收、Vaulting 拒/Walking 收、bouncing POGO 拒/normal 收+alt0、Digger underground 拒/normal 收、Jack popping 拒/normal 收、Flying balloon 拒；`:27` 60 Steps 冻结 Jack/Digger/Newspaper/Dancer/Pogo/Balloon walking 与 Bungee AT_BOTTOM 30 Steps；counter 400→340（Bungee 400→370）；`:28` MowDown/ApplyBurn/Death/DieWithLoot 清 butter；`:26` DropHead 清 butter。
- **未计入本席 PASS 的视觉项**：官方 `:255` 的 DrawButter position 断言通过，但该 expected 与产品同式（并行 VIS 席本轮报 `W5-M3-R3-VIS-01`，以他们的模板匹配实证为准）；本席不把它当独立正确性证据。

### 4.3 LADDER（除 3 节出生 RNG 外的复验）

- 数据：Z22 implemented body500 armor LADDER shield500/type3、components `[health,armor,ladder,walker]`、reanim `Zombie_ladder`、`anim_ladderwalk/anim_walk/anim_placeladder 12f`、attackRect(10,50)、ladderTarget 仅 WALL_NUT/TALL_NUT/PUMPKIN（fresh `:24`）；R107 damageStates 的 `armUpperImage=IMAGE_REANIM_ZOMBIE_LADDER_OUTERARM_UPPER2`、`armTrack=Zombie_outerarm_hand`、`armParticle=reanim/Zombie_outerarm_hand.png`、`headParticle=particles/ZombieLadderHead.png` 已在 slice 存在且与源 `Zombie.cpp:3608-3611,3813-3815,3875-3876` 对应；`:24` PASS。
- 在场 Z22 实测 `:473` speed 0.7929（范围 PASS；**draw 数见 FAIL**）；携带→WALL_NUT `PLACING` 恰 50t，`placedAt=274`，AddALadder(2,0)、shield detach、UseLadderCol2、climb（`:475,477`）；普通/PoleVaulter 爬梯、Digger 忽略（`:496,508`）；非目标向日葵：不搭梯、正常吃 `anim_laddereat`（`:517`）；吃中破盾 cursor：`:518` `eatBefore=.03→0, eatLast .015→−1, speed 不变, clip=anim_eat`（R2-DATA-01 已修）；携带中破盾取消状态、无空梯（`:531`）；放梯中目标消失回退 StartWalkAnim 新抽 `.79..81`、clip ladderwalk、无梯（`:549`；R2-MECH-03 已修）。
- R107 固定破盾粒子偏移：`:530` 新 LimbParticleNode `Position=(361,477.5)==(State.X+31,State.Y+80)`（R2-VIS-01 已修）；R107 DrawButter overlay 的 node 存在/可见/counter0 隐藏（视觉位置另见并行席）。

### 4.4 5-2 / 5-1 边界

- fresh R93 双窗 136/0（5-2 池34、20波、20盆、R104 EffectiveCutsceneTick 首屏等原断言全过）；fresh R49 双窗 144/0、VALUES 91/0（5-1 池33、10波、25盆、BUNGEE waves[5,9]、sky=2、award FLOWER_POT、savedLevel42、hasFlowerPot=True）。与 R107 前一致，无回归迹象。

## 5. OBS / 不计入新 FAIL 的边界

1. **`RemoveButter` 到期副作用未见等价实现**：源 `Zombie.cpp:8493-8522` 在 butter 归 0 时 `BalloonPropellerHatSpin(true)` / Zombotany head rate / `UpdateAnimSpeed()` / `StartZombieSound()`（Jack running 重播 FOLEY_JACKINTHEBOX、Digger tunneling 重播 FOLEY_DIGGER）。项目 `ActorSimulation.Step` 只在 317-318 递减计数、无 RemoveButter 等价（全 src grep 无）；表现层同 tick 解除 hold、恢复正常 seek 属 `AnimSpeed` 的一部分。5-3 allowed 的 Z_01/Z_02/Z_22 既非 Jack/Digger 也非 Balloon/Zombotany，本席未把它作为 5-3 首通 FAIL；但 R107 把 Butter 门扩到全僵尸后，G5 跨角色（Jack/Digger 在别的关卡可与 Kernel 同场的前提）可能需 MECH 席另裁。
2. **`CheckForBoardEdge` 仍在 butter 门之外**：源 `UpdatePlaying` `:4649-4657` 的 `!IsImmobilizied()` 包裹 `CheckForBoardEdge`；项目 `ActorSimulation.cs:457-461` 的 `IsWalkingBackwards && X>850 → DieNoLoot` 没有 `!actor.Immobilized`。仅当 buttern 命中瞬间被控僵尸已 X>850（或同 tick 跨界）时产生差异；5-3 只有 Hypno 可造成反向行走且实际到达窗口极窄。**列为 OBS，不计本轮 FAIL**；建议顺手在下一修里补 `!butterFrozen` 门。
3. **官方断言的自证性**：`W5M3R107Tests.cs:16-29` 仅 `InRange(speed,.79,.81)`，不含 draw 计数；`R105W5M3Probe.cs:346` 同样只 range；`:300` DrawButter 的 expected 与产品同式（并行 VIS 席详述）。这些不影响本轮其它 PASS，但不能用 63/0 反证本条。

## 6. 未做 / 未证 / 限制

- 本席只 fresh 跑官方 R105/R93/R49 双窗（共 6 跑）并做静态源码/数据核对 + 仓外 RNG scratch；**未跑 Core 全量、golden、selftest、validate-data、capability、CoordinateGate/LevelIdGate**（本轮只读审计，未把作者数字当本席新证据）；未重扫 4-1 前/W4 全量；未测 5-4..5-10 或 W5 finished replay；未听音、未做像素模板匹配（视觉归并行席）。
- W5-M3-R3-DATA-01 的最终判定基于源 `Zombie.cpp` 逐行调用顺序 + 仓外动态 StateHash 复现；本席未改仓内 test/production。`git diff --check` exit0；落盘前 `git status --short` 只有并行席两份未跟踪文档，本席再新增本文件。

## 7. 证据索引

| 主题 | 位置 |
| --- | --- |
| fresh R105 800 / 1280 | `runs\w5r3data_m3_800\run.log:553`；`runs\w5r3data_m3_1280\run.log:553`（SHA 见 §2） |
| fresh R93 5-2 800 / 1280 | `runs\w5r3data_m2_800\run.log:3160`；`runs\w5r3data_m2_1280\run.log:3168` |
| fresh R49 5-1 800 / 1280 | `runs\w5r3data_m1_800\run.log:536,2414`；`runs\w5r3data_m1_1280\run.log:536,2414` |
| 新 FAIL：源码链 | 源 `Zombie.cpp:240,246-249,105,198,291-301,6760,6779,6789-6795,1209-1211,1061-1064,1046-1060,4291-4300`；`CutScene.cpp:139,496-592` |
| 新 FAIL：项目链 | `src\Actors\WalkerComponent.cs:49,54-96,868-884,927-934`；`LadderComponent.cs:98-107`；`ActorSimulation.cs:68-71,95-96,128-129`；`tests\...\W5M3R107Tests.cs:16-29`；`src\Dev\R105W5M3Probe.cs:346` |
| 新 FAIL：动态复现 | `work\w5-m3-review3-data-r141\rngcheck\Program.cs` SHA `F786D3F1…327D79`；`rngcheck.out` SHA `0248D49B…401865`；输出 `after4=F49DDF0F154C0726` == `hostHashAfter`，next draw #5=977151305；源应 after6=`F49DDD0F154C03C0`，next #7=873999037；项目 speed .80647968 vs 源 .79801314 |
| 复验：5-3 数据 | `src\Data\Levels\5-3.json`（`seedBank.chooser.pool` 35、`allowedZombies` 3、budgets 20、`intro.streetZombies.types` 3、`music`、`lawn`）；fresh `run.log:16-20,79-80,94-95,173,228-236` |
| 复验：Butter/Ladder | fresh `run.log:22-28,250-258,473-475,477,517-518,530-531,549`（1280 同号同值） |
| 并行席本轮（非本席） | `docs\INDEPENDENT_W5_M3_REVIEW3_MECH_R141.md`（M3-R3-MECH-01 / AUDIO-01）；`docs\INDEPENDENT_W5_M3_REVIEW3_VISUAL_R141.md`（W5-M3-R3-VIS-01） |

**最终判定：W5-M3 第三轮数据 / 交互 / 预览席，审定 HEAD 96e94cc，首通范围：FAIL — 新 FAIL=1（W5-M3-R3-DATA-01）。** 官方探针双窗全绿不构成反证；打回修复后按 FIDELITY_GATES §4 重新三遍独立验证。未改 production/test/data、未 commit，仓内只新增本报告。
