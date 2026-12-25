# W5-M3 第六轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m3-review6-data`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review6`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`2d4c8dc9b57b57ed3c26ad777cd65fc467560deb`（`2d4c8dc`，R110 第五轮复审全修）。开工与交卷前 `git status --short` 为空；本席只读 production/test/data、未 commit；仓内只新增本文件。
> 范围：只验 **5-3 / 5-2 / 5-1 边界 / R110 近期改动**；**首通**范围；W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8#11 明确 **deferred**，W5-M3 磁力×Z22 Ladder 按 §8#12 lead 裁定 **deferred 到 W5-M4 前**（不计 FAIL、不声称已修）；未重扫 4-1 之前或第四大关旧全量。
> 证据根=`D:\all\项目\DSH工作区`（下文相对路径未写全路径均相对此根）；项目文件相对项目根；原版对照根=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。

## 0. 结论（先给 lead）

**FAIL（W5-M3 第六轮数据 / 交互 / 预览席，审定 HEAD 2d4c8dc，首通范围）— 新发现 1 条产品级 FAIL（W5-M3-R6-DATA-01）；本席因此不能给 PASS。**

| 新 FAIL | 严重度 | 一句话 |
| --- | --- | --- |
| **W5-M3-R6-DATA-01** | 中（G2 状态转换时序；5-3 首通可达） | **R110 为修「走入已有梯子格 0 draw」把 `TryStopForLadder` 放进 Walking 分支每 tick（且在 walk `frameEvent` 门之前）调用；普通 Z_01/Z_02 在「目标第一次进入 CHEW 矩形」的那一 tick 就 `LadderClimbActive=true`，实测 5/5 seed 的 `AgeTicks % 4 == 2`，不是源 `CheckIfPreyCaught` 的全局吃拍。** 源只有在 `mZombieAge % aTicksBetweenEats == 0` 才 `FindPlantTarget→EatPlant`，梯子分支 `EatPlant:7044-7055` 也只在吃拍到达。R110 没有多抽 RNG（0 draw、不重掷、不进入 Attacking 这部分成立），但爬梯状态、海拔与慢速 X 位移比源最早可调用拍早 2 tick（例 0x5A21：age818 开始爬，源下一吃拍 820；age820 时项目已 alt=1.60、x 已 −1.0）。 |

- **R110 对第五轮三条 FAIL 的“RNG/状态门”修复本身成立**：R5-MECH-01 的走入已有梯格路径现在**不进入 Attacking、sawEatingActive=false、speed/anim 不变、爬梯步 0 raw draws**；R5-MECH-02 / R5-DATA-01 的「断头仍 Attacking + 同格后到梯」经 3 个新 seed、每 seed 8 tick 复验：仍 Attacking/EatingActive/HeadDropped、不爬梯、每 tick 恰 1 个 headless-bleed draw。R109 的“已在吃→后到梯”三态（warm/chilled/carrying）用全新 seed 复验仍分别为 2/2/1 draws、在下一吃拍、速度/变体重掷与 blend 状态成立。见 §3。
- **但 R110 的 Walking 分支引入上述新的非吃拍时序偏差**；R110 官方 72/0 与新增 Core 测只断言 0 draw / 无 Attacking，不记 `AgeTicks`、不对比全局吃拍，因此抓不到本条。见 §2。
- **其余 fresh 官方证据全绿**：R105 M3 双窗各 **72 pass / 0 fail**；R93 M2 双窗各 **136/0**；R49 M1 双窗各 **144/0**、`VALUES` 各 **91/0**、digest 同 `9C054AD5209480E2` len1068；fresh solution build 0 errors；Core 全量 **1975 passed / 0 failed**；独立 5-3 数据重算 **20/20**；CoordinateGate / LevelIdGate PASS，`git diff --check HEAD~1 HEAD` exit0。见 §1、§4。

## 1. 本轮 fresh 实跑（HEAD 2d4c8dc，本席实跑）

| 检查 | 结果 | 证据（相对 DSH工作区）及 SHA256 |
| --- | --- | --- |
| 官方 runner 内 fresh `dotnet build PVZGodotZP.sln -c Debug` | exit0；**0 errors / 254 warnings**；25.20 s | `runs\w5r6data_m3_800\build.log`，SHA256 `591CF7078F645D2385340D637660C79986F673A5901494725649CE8A46019E5B` |
| `R105W5M3Probe` 800×600（locale en，`--mute`） | exit0；**72 pass / 0 fail**；751 行；`SUMMARY` `:588` | `runs\w5r6data_m3_800\run.log`，110305 B，SHA256 `61E28AE760923B73D926420FDC0A68BE68C968BAA40061F13B8D3CAC4A5081CB` |
| `R105W5M3Probe` 1280×720-Wide（`-NoBuild -Wide`） | exit0；**72 pass / 0 fail**；744 行；`:15 visible=1066x600`、`:32 root=(133,0) size=(800,600)`；`SUMMARY` `:588` | `runs\w5r6data_m3_1280\run.log`，109292 B，SHA256 `C979F2F7D54449E38883BE5856F553D3B3BCDED747D2B8117014668F946DEBB2` |
| `R93W5M2Probe` 5-2 800×600（同源 locale-neutral runner） | exit0；**136 pass / 0 fail**；3951 行；`SUMMARY` `:3160` | `runs\w5r6data_m2_800\run.log`，598412 B，SHA256 `B6E8D42EC1AE4030B1F1736FD12AB373C965A371417539270EBC8FB662D57237` |
| `R93W5M2Probe` 5-2 1280×720-Wide | exit0；**136 pass / 0 fail**；3945 行；`SUMMARY` `:3168` | `runs\w5r6data_m2_1280\run.log`，597463 B，SHA256 `F5DFE356AB739395B7F8B7898D1BB552515D953C844C29A18C7E833E0ED04EB5` |
| `R49W5M1Probe` 5-1 边界 800×600 | exit0；**144 pass / 0 fail**；`VALUES` **91/0**（`:536`）；`SUMMARY` `:2414` | `runs\w5r6data_m1_800\run.log`，428150 B，SHA256 `3E788091B4B93869EF539AC03B818AACD10A17A78AB3D03F1EBBB30F48902D0C` |
| `R49W5M1Probe` 5-1 边界 1280×720-Wide | exit0；**144 pass / 0 fail**；`VALUES` **91/0**（`:536`）；`SUMMARY` `:2414` | `runs\w5r6data_m1_1280\run.log`，428491 B，SHA256 `B8F9FC31DEEF148B1DAFAAA818042C27E6E9861589E6DF65D91D3025D0AE4802` |
| Core 全量 `dotnet test ... -c Debug --no-build --nologo` | exit0；**1975 passed / 0 failed / 0 skipped**；22 s | `work\w5-m3-review6-data-r141\core-full-tests.out`，334 B，SHA256 `AE872FBC4E14A244B51C019A41A9FEFC0EDAF70DAFBC58629A8DEAC68BC5DF12` |
| 5-3 独立数据重算（同 R5 脚本，fresh 重跑） | exit0；**good=20 bad=0** | `work\w5-m3-review6-data-r141\dataaudit.out`，1158 B，SHA256 `D9ED53445A2773BF4D568DA005A48ED3E4D2E9FE19D5EBAC4BC5E5B6728BC15A`；`dataaudit.ps1` 5246 B |
| 仓外 R110 ladder/EatingActive scratch（§2、§3） | exit0；46 行 | `work\w5-m3-review6-data-r141\ladderprobe.out`，11557 B，SHA256 `A2FBF4428B97F24F07A262BF5336F768FD5AD98ECBD3A7376FA2D7C30E2C68C9`；`ladderprobe\Program.cs`，13354 B，SHA256 `EEA8726124E5E1F724903B7F439B5D9542CF4AFC82590256B4DFC84F53169FCB` |
| 静态门禁 | CoordinateGate PASS（205 files）；LevelIdGate PASS（185 files）；`git diff --check HEAD~1 HEAD` exit0 | 本席 console |

六份 Godot runner 均 `exit=0 timedOut=False`、全日志**无** `^R105M3/^R93M2/^R49 FAIL` 行（`build.log` 仅首次 800 跑执行）。运行命令（cwd `D:\all\项目\DSH工作区`）：

```powershell
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r6data_m3_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r6data_m3_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r6data_m2_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r6data_m2_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r6data_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r6data_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo
```

## 2. 新 FAIL 详证 — W5-M3-R6-DATA-01：首次走入已有梯格在非吃拍立即开始爬梯

### 2.1 原版：`HEIGHT_UP_LADDER` 只能从 `CheckIfPreyCaught` 的全局吃拍进入

- 源 `Zombie::Update` `:4649-4653` 的顺序是 `UpdateActions(); UpdateZombiePosition(); CheckIfPreyCaught();`（`:4651-4653`）。`CheckIfPreyCaught` 在所有可达性早退之后先做**全局吃拍门**：`:6866-6874` `aTicksBetweenEats=TICKS_BETWEEN_EATS(4)`（chill ×2）→ `if (mZombieAge % aTicksBetweenEats != 0) return;`。
- 只有通过该门后，`:6885-6888` 才 `FindPlantTarget(ATTACKTYPE_CHEW)` → `EatPlant(aPlant)`；`EatPlant` 的梯子分支 `:7044-7055` 在 `StartEating()`（`:7057`）之前，命中就 `StopEating()` + 设 `mZombieHeight=HEIGHT_UP_LADDER`、`mUseLadderCol=col` 并 return（`:7048-7052`）。对普通行走僵尸，`EatPlant(` 在源里只有 `:6888` 一处调用（另两处 `HEIGHT_UP_LADDER` 是 PoleVaulter `:1724` 与 Z22 放梯完成 `:4098`，都不是普通走入已有梯格）。
- 因此源普通 Z_01/Z_02 在“走进有梯格的植物格”这条路径上，**不可能在非吃拍 tick 开始爬梯**；它必须先走到下一个 `mZombieAge % 4 == 0`（chill 为 8）的全局吃拍，再在 `EatPlant` 里设 `HEIGHT_UP_LADDER`。`UpdateClimbingLadder`（`:4404-4433`）的 `mAltitude += 0.8` 与慢速 `mPosX -= 0.5` 从下一个 tick 才发生。

### 2.2 项目 HEAD 2d4c8dc（R110 后）

- `src\Actors\WalkerComponent.cs:510-517` 在 Walking 分支、**目标取得之后立刻**无条件（只排除 rival）做：`if (!hasRivalTarget && hasPlantTarget && LadderClimbRules.TryStopForLadder(actor, plant, context.Host)) return;`。这一调用的位置在 `frameEvent` 判断（`:519-524`）与 `Phase = ActorPhase.Attacking`（`:527`）之前，也**没有 `onEatBeat / AgeTicks % eatPeriod` 门**；它每个 Walking tick 都执行。R110 的注释与报告写“from the walking frame event”，但代码实际连 `frameEvent` 都不等（实测切换 tick 的 `WalkFrame` 未变，仍是 37 或 38）。
- `src\Actors\LadderComponent.cs:34-58 TryStopForLadder` 命中梯子后 `EatingActive=false`（首次进入本来就是 false）、`Phase=Walking`，并在普通高度/未用列/未 Falling 时 `BeginClimb`（`:55-57`）→ `LadderClimbActive=true`；`ActorSimulation.cs:331-332` 在下一 tick 的组件 Tick 之前调用 `LadderClimbRules.StepClimb`，`LadderComponent.cs:76-78` 每 tick `Altitude += spec.ClimbStep`（普通僵尸默认 0.8），`Speed < ClimbSlowSpeedThreshold`（默认 0.5）时 `X -= spec.ClimbSlowStepX`（默认 0.5）。普通 Z_01/Z_02 速度 .23…37 全 < .5，所以高度与 X 都提前。
- 对照：同在 Attacking 分支的 `TryStopForLadder` 仍正确地由 `onEatBeat` 门控（`WalkerComponent.cs:332-336`）；因此这不是源语义，而是 R110 新增的 Walking 分支**绕过了全局吃拍门**。

### 2.3 动态复现（仓外 fresh scratch，直接引用本 HEAD fresh build 的 Core.dll）

夹具 `work\w5-m3-review6-data-r141\ladderprobe`（只引用 `tests\PVZGodotZP.Core.Tests\bin\Debug\net10.0\PVZGodotZP.Core.dll`，未改主仓）：`LadderHost : NullActorHost, IActorHost` 显式实现 `HasLadderAt`（从 tick0 起对 (2,0) 返回 true）与 `TryGetPlantTarget(CHEW)`（`PlantStackRules.FindPlantTarget`）；`Terrain=Roof`；`P_04 WALL_NUT` x=200 row0 + `Z_01` x=330 row0，`GroanCounter=1_000_000` 隔离环境 groan；每步 `host.Advance(); ActorSimulation.Step(z, host)`，用 `Mt19937.Clone()/StateHash()` 数该步 raw draws，并用 `IActorHost.TryGetPlantTarget` 查该 tick 目标是否在 CHEW 矩形。**5 个 seed = 官方/前席用过的 0x5A21 加 4 个此前未用的 0x6D41 1001..4**。

| seed | 目标首次在 CHEW 矩形 tick = 开始爬梯 tick | AgeTicks@climb | Age%4 | 无梯同 seed 对照：target 为真且 %4==0 的首拍 | 比该源最早拍早 | sawAttacking / sawEatingActive | 爬梯步 draws（累计） | speed / anim |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: | --- |
| `0x00005A21` | 818 | 818 | **2** | 820 | 2 | false / false | 0（0） | 0.23639607→0.23639607；anim_walk2 不变 |
| `0x6D411001` | 746 | 746 | **2** | 748 | 2 | false / false | 0（0） | 0.2586718 不变；anim_walk2 不变 |
| `0x6D411002` | 674 | 674 | **2** | 676 | 2 | false / false | 0（0） | 0.2880474 不变；anim_walk 不变 |
| `0x6D411003` | 598 | 598 | **2** | 600 | 2 | false / false | 0（0） | 0.32354528 不变；anim_walk2 不变 |
| `0x6D411004` | 798 | 798 | **2** | 800 | 2 | false / false | 0（0） | 0.24303702 不变；anim_walk 不变 |

原文（`ladderprobe.out:2-3,7-8,12-13,17-18,22-23`；`climbStartedFirstTargetTick=True`、`targetAtThatBeat=True` 每例均 True）：

```text
[WALK 00005A21] ladder: firstTargetT=818 ageFirstTarget=818 climbT=818 ageAtClimb=818 ageMod4=2 stepDraws=0 sawAttacking=False sawEating=False beforeClimbDrawSum=0 speed=0.23639607->0.23639607 anim=anim_walk2->anim_walk2 altAtClimb=0 xAtClimb=230.87459
[WALK 00005A21] sourceOracle: firstBeatWithTargetAge=820 targetAtThatBeat=True controlPhaseAtThatBeat=Attacking earlyByTicks=2 targetAtClimbAge=True climbStartedFirstTargetTick=True
[WALK 6D411001] ladder: firstTargetT=746 ageFirstTarget=746 climbT=746 ageAtClimb=746 ageMod4=2 stepDraws=0 sawAttacking=False sawEating=False beforeClimbDrawSum=0 speed=0.2586718->0.2586718 anim=anim_walk2->anim_walk2 altAtClimb=0 xAtClimb=230.95306
[WALK 6D411001] sourceOracle: firstBeatWithTargetAge=748 targetAtThatBeat=True controlPhaseAtThatBeat=Walking earlyByTicks=2 targetAtClimbAge=True climbStartedFirstTargetTick=True
```

（`sourceOracle` 的“首拍”= 同一 seed 无梯对照中，用同一 `TryGetPlantTarget` 查询为真且 `AgeTicks % 4 == 0` 的首个 tick；不是项目自己的 Attacking/EatingActive 时刻。5 例都在 climb+2，且该拍 target 仍为真。0x6D411001/002/004 的无梯对照此时还是 Walking——因为项目既有的 Attacking pose 在 walk frame event 才进入，可能比源首拍晚若干 tick；这一既有的 pose 入点问题不是本条新 FAIL 的依据，**本条只要求源唯一入口的全局吃拍门（`%4==0`）**；R110 的 age%4==2 无论何种口径都不可能是源的 EatPlant tick。）

**后果量化（`ladderprobe.out:45-46`，真实继续 Step）**：`0x00005A21` climb age818 alt0 x230.87 → age819 alt0.80 x230.37 → **age820（源最早的吃拍）alt1.60 x229.87** → age821 alt2.40 x229.37 → age822 alt3.20 x228.87；`0x6D411001` climb age746 → age748（源最早拍）alt1.60 x229.95。即项目在源应刚设 `HEIGHT_UP_LADDER`、尚未开始 `UpdateClimbingLadder` 的 tick，已经完成 2 次高度/慢速位移。整段爬梯轨迹及到达 90→Falling 的 tick 都比源提前 2 tick。

### 2.4 5-3 首通可达性、影响、盲区与最小修法方向

- **可达**：5-3 `allowedZombies=[ZOMBIE,CONEHEAD_ZOMBIE,LADDER_ZOMBIE]`（数据审计与 fresh `run.log:18`），Z_22 在 5-3 第10/19波 intro、可正常把梯放在 WALL_NUT/TALL_NUT/PUMPKIN（fresh `:474,:480` AddALadder），普通 Z_01/Z_02 随后走入该格即进入本路径；不是篡改状态的死分支。该路径对普通速度僵尸的 X 慢移与高度都生效，对搬运 Z22 也生效（只高度，speed>.5 不慢移）。
- **影响**：`LadderClimbActive`/高度/爬梯完成与 Falling tick 提前 2 tick（100Hz 下 20 ms），并改变 X/碰撞/后续状态轨迹；违反 G2“状态转换/开始结束条件按源”与 FIDELITY_GATES §1.2 的逐常量/逐时序要求。**RNG 流没有被本条污染**（仍 0 draw），所以它是时序/状态错误，不应误报成 RNG 错。
- **为什么 72/0、1975/0 抓不到**：R110 新增 Core `W5M3R110Tests.WalkingIntoExistingLadder_FirstEntry_ZeroStartWalkDraws_NoReroll_NoAttacking`（`tests\...\W5M3R110Tests.cs:49-77`）只断言 `LadderClimbActive` 达成、`transitionDraws==0`、`!sawAttacking`、`!EatingActive`、speed/anim/hp 不变，**没有记录达到时的 `AgeTicks` 或 `%4`**；fresh 官方 probe 的对应行（`run.log:489`）同样只 pin `climbStepDraws=0 sawAttacking=False ateFlag=False speed…anim…`，**没有 pin 开始爬梯的 age/全局吃拍**。R110 报告 §2 也只说「在 frameEvent 进入 Attacking 之前先调用」，未断言吃拍对齐；R109 报告曾把“不再提前1–3 tick”列为 cadence 修复，本条是 R110 在 Walking 分支的回归。
- **最小修法方向**：让 Walking 分支的 `TryStopForLadder` 只在全局吃拍调用（`actor.AgeTicks > 0 && actor.AgeTicks % EatIntervalTicks(actor) == 0`，与 Attacking 分支同一式）；在目标格有梯时，非吃拍 tick 不得走 `frameEvent`→`Phase=Attacking` 的 pose 转换（保持 Walking，等待吃拍；吃拍时 `TryStopForLadder` 因 `EatingActive=false` 走 0 draw、不调用 `StartWalkAnim`，随后 BeginClimb）。这样同时保留 R110 已成立的「不进入 Attacking / 0 draw / 不重掷」与源的吃拍门。补 Core/真窗 pin：`ageAtClimb % 4 == 0`、吃拍前的每个 Walking tick 都未爬梯、`sawAttacking=false`、draws=0；可用 **0x5A21** 复现当前 818/`%4==2` 对 820 的失败。补修后需重跑三席复审。

## 3. R110 声称修复的复核（其余路径 PASS）

| 项 | 本席复核（fresh `ladderprobe.out`） | 判定 |
| --- | --- | --- |
| R5-MECH-01：走入已有梯格 | 5/5 seed：`stepDraws=0`、`beforeClimbDrawSum=0`、`sawAttacking=false`、`sawEatingActive=false`、speed/anim 不变、不重掷（详见 §2 表）；但开始拍非全局吃拍 → 新 FAIL | **RNG 部分成立；时序新 FAIL** |
| R5-MECH-02 / R5-DATA-01：HeadDropped 仍 Attacking，后到梯 | 3 新 seed `0x6D431001..3`（`:35-37`）：真实先吃到 `EatingActive=true` 再 `ApplyDamage(200,Normal)`（270→70，HeadDropped=True）；开梯后每 tick 8 个真实 Step，`draws=[1,1,1,1,1,1,1,1]`（只有 bleed `Rand(5)` 1 draw）、`phase=Attacking`、`eat=True`、`head=True`、`climb=False`、`useCol=-1`，speed/anim 不变（`bad=False`）。8 tick 后仍 alive（health 65/69/70）。与 fresh 官方 `run.log:585`（4 tick 各1 draw、climb=False）一致。 | **PASS** |
| R109 warm：已吃至少 1 拍→后到梯 | 3 新 seed `0x6D421001..3`（`:27-29`）：下个全局吃拍（climbAge 696/780/640，`%4==0`）才转；停前每步 0 draw；`stepDraws=2`（.23..37 + Rand2）、speed 改变、`walkAnim` 按结果变化、hardCut=false、eatT=0/eatLast=-1、EatingActive=false、climb=True/useCol=2。 | **PASS** |
| R109 chilled：chill 下 8t 吃拍 | 2 新 seed `0x6D422001..2`（`:30-31`）：age0 648→climb 656、848→856（均 `%8==0`），每步 0 draw 直至停步 2 draws；speed 改变、hardCut=false。 | **PASS** |
| R109 carrying：搬运已吃→后到梯 | 3 新 seed `0x6D423001..3`（`:32-34`）：climbAge 232/228/228（`%4==0`），`stepDraws=1`（.79..81，**无** Rand2）、speed 改变仍在 .79..81（.8023919/.8045877/.8092593）、`anim=anim_ladderwalk`、carrying=True、hardCut=false、eatT=0/eatLast=-1。 | **PASS** |
| R110 新增的「Attacking pose 已进、未首拍，目标先消失」 | 3 新 seed `0x6D451001..3`（`:42-44`）：`Phase=Walking`、`EatingActive=false`、`stepDraws=0`、speed/anim 不变（不再误做 StopEating 重掷）。 | **PASS** |
| R110 新增的「Attacking pose 已进、未首拍，梯子才出现」 | 4 新 seed `0x6D441001..3` + 0x5A21（`:38-41`）：等下一个全局吃拍才爬（climbAge 540/540/580/820 全 `%4==0`），此前各步 0 draw；停步 0 draw、speed/anim 不变、sawAttacking（只 Attacking pose 已有）但不再 Attacking，EatingActive=false。 | **PASS**（对照说明 Walk 分支才是异常） |
| fresh 官方 R109/R110 真窗 | `run.log:574` 普通已吃→后到梯 `triggerAge=1064(%4==0) speed .24486816->.35263067 hardCut=False activeBlend=True blendCounter=20`；`:489` 已有梯 `climbStepDraws=0 sawAttacking=False ...`；`:585` headless `draws=[1,1,1,1] ... climb=False`；`:563` carrying 恢复 blend20。双窗同值（800/1280）。 | **PASS（除 §2 未覆盖的时序）** |

本席使用全新 seed `0x6D411001..4`（walk 已有梯）、`0x6D421001..3`（warm）、`0x6D422001..2`（chilled）、`0x6D423001..3`（carrying）、`0x6D431001..3`（HeadDropped）、`0x6D441001..3`（pre-beat ladder）、`0x6D451001..3`（pre-beat vanish）外，加用官方 `0x5A21` 复现 §2；未复用前席结论数字。每步 draws 用 `before.Clone()/StateHash()` 对 live 的差分，不靠累计推测。

## 4. 5-3 数据 / route / 预览 / Butter / Ladder 复验（数据口径）

- **独立 5-3 数据重算 20/20**（`work\w5-m3-review6-data-r141\dataaudit.out`，未改断言的 R5 同源脚本；fresh `dataaudit.ps1` 重跑）：schema3/index43/area5/sub3/`capabilities.levelScene=true`；roof rows5 playable0..4；allowed `[ZOMBIE,CONEHEAD_ZOMBIE,LADDER_ZOMBIE]`；pool 5-1=33 / 5-2=34 / 5-3=35，`pool[0..33]==5-2.pool`、`pool[34]=KERNEL_PULT`、distinct 35、无 `COFFEE_BEAN`；chooser cap10 required6；reward `[COFFEE_BEAN]`、next5-4；5-1 含 CABBAGE_PULT 不含 FLOWER_POT、5-2 末项 FLOWER_POT；20 波按 `Board.cpp:677-755` 重算 budgets 0 mismatch（base=floor(w/3)+1、旗波 plain=min(base,8)、afterFlag=C++ `int(base*2.5)-plain-1`、intro LADDER 仅 w10/w19、w19 missing CONE 后 spend3），flagWaves `[9,19]`、flagWaveEvery0、pointMultiplier1。
- **route**：fresh `run.log:20` `only 5-1+5-2+5-3 routed among5x; 5-4..5-9 still not; 5-10 cap false; 5-1/5-2 unchanged caps | impl5=[5-1,5-2,5-3] impl54=False`（未越权开 5-4）。
- **intro / 预览**：fresh `:19` full roof intro 8380t/5kf/house PLAYERS_ROOF/street types `[Z_01,Z_02,Z_22]`/capacity10/`chooseyourseeds`/无Dave；`:94` street 预览 9 actors=`Z_01x6+Z_02x2+Z_22x1`（仅真实 wave 候选，无Z_05/Z_03/Z_21）；`:95` off-board Z22 preview speed=.36497122∈.23..37 只 1 个 generic 抽（不进 on-board carrying reroll）；`:173` 真 chooser 到达 pool35 含 KERNEL 不含 COFFEE；`:180` 真实 pointer 选 6 张入 bank 6/6 无 warning；`:235-236` 真 Battle 20 波/15 预置盆 cols0..2×rows0..4/`grazetheroof`/6 卡；`:16-19` 数据/音乐/背景/slots 等字段 fresh 复核 PASS。仅数据/预览口径，不代视觉像素席。
- **Butter**：fresh `:249-250` KERNEL/BUTTER 真发射坐标与实弹旋转/scale 值（KERNEL start0 speed-.105579846 scale.95；BUTTER start-.87964594 speed-.051554598 scale.8）；`:251-252` 1/4 Rand(4) 实发双方皆出现、butter pending 隐藏 kernel/显示 butter 并恢复；`:253` 实命中 KERNEL20/BUTTER40、ButterSplat 真产生；`:254-256` 命中/落地 cue 分流（KERNEL 仅 kernel_splat；BUTTER butter+按 helmet，无 generic），`:256` 显式 helmet 矩阵；`:257` BUTTER applied=400；`:258` overlay 世界 oracle；`:261` 400t immobile 结束恢复且隐藏。仅数据/事件口径，未听感、未 PNG 模板。
- **Ladder**：fresh `:474-475` 三目标+非目标、GridItem layerZ9<ZombieBody10；`:477-480` Z22 在场 carrying spawn .79..81、真实 PLACING 50t→AddALadder(2,0)、shield0/type0、`ladder_zombie` cue 1 次、随后爬梯；`:483` Z22 爬梯 +0.8/tick 至≥90→Falling；`:489` 普通 Z01 走入已有梯（本席发现其 age 未 pin，见 §2）；`:500` PoleVaulter 遇梯改爬；`:511` Digger 忽略；`:520-521` Z22 对 SUNFLOWER 不搭梯、盾破吃中 cursor 清0；`:525` WALL_NUT 死清梯；`:533-534` 盾 stage/破盾粒子/取消 carrying 无 air ladder；`:544` 多植物格内 WALL_NUT 死即清梯（POT/PUMPKIN仍活）；`:551` 放置中目标消失 fallback；`:563/:574/:585` R109/R110 场景。
- **defer 边界**：磁力×Z22（magnet ladder）按 lead 裁定 / `WORLD5_SCOPE.md:317`（§8#12）继续 deferred 到 M4 前；5-3 首通白天 MagnetShroom 睡眠、5-3 pool 含 MAGNET_SHROOM 但无 COFFEE_BEAN（仅 reward），故本轮不以其未修计 FAIL，也**不声称已修**；未把 finished-adventure replay（§8#11）作为依据。

## 5. 限制 / OBS / 未跑项

- 本席 fresh 跑了六份 Godot 官方 probe（`--mute`）、Core 全量、独立 5-3 数据重算、CoordinateGate/LevelIdGate/git diff --check，及仓外 Core scratch；**没有**跑 validate-data / golden / selftest / capability（不把未跑写成 PASS）；未做听感、PNG 像素匹配（归并行 MECH/VISUAL 席）；未自然打通 20 波或奖励存档流程。
- 新 FAIL 的动态复现是 Core `ActorSimulation.Step` + host 的 `HasLadderAt`/`TryGetPlantTarget` 夹具（同 R110 单测同型），不是完整自然 5-3 通关录屏；可达性依据为 fresh 数据 allowed/pool（含 Z22、Z01/Z02）与官方 probe 已实跑的 Z22 放梯 300+ tick/普通 Z01 走已放梯路径。*原版* 期望来自 `CheckIfPreyCaught` 的全局吃拍门（源 `:6871-6874`）+ `EatPlant` 梯子分支（`:7044-7055`），不是本席自设 oracle。
- OBS（不计产品 FAIL，非新回归）：项目无梯 normal 的 `Attacking` pose 在 walk `frameEvent` 才进入，个别 seed 的首次 `EatingActive` 比“目标在 CHEW 矩形且 %4==0 的首拍”晚若干 tick（如 6D411001：对照首拍 748、首次 EatingActive 752）。这是既有 pose 入点近似，前轮未计；本席不据此另开新 FAIL，只用它说明 §2.1 的源拍是独立取的。R110 的 72/0、R109 的 70/0 与 Core 1975/0 是真实；但都未 pin 本条的 `AgeTicks%4`。
- 未重扫 4-1 前 / W4 旧全量 / 5-4..5-10 / finished replay；不评价并行机制/视觉席是否另有发现。

## 6. 最终判定

**FAIL — W5-M3 第六轮数据 / 交互 / 预览席，审定 HEAD 2d4c8dc，首通范围。新 FAIL=1：W5-M3-R6-DATA-01（R110 Walking 分支的 TryStopForLadder 未按全局吃拍门控，5/5 seed 在 AgeTicks%4==2 就开始爬梯；比源最早可调用拍早 2 tick，age820 已 alt1.60/x−1.0）。** R110 的 0-draw/不重掷/不进 Attacking、HeadDropped 不爬梯/仅 bleed 1 draw、R109 warm/chilled/carrying 2/2/1 draws/blend20 均复验成立；fresh 官方六跑 72/0×2、136/0×2、144/0×2 + VALUES91/0×2、Core1975/0、数据重算20/20 全绿，但探针/Core 未 pin 开始爬梯的全局吃拍，故漏本条。请将 Walking 分支爬梯改为全局吃拍门控并补 `ageAtClimb%4==0` 动态 pin 后重跑独立复审。本席未改 production/test/data、未 commit；仓内只新增本文件。
