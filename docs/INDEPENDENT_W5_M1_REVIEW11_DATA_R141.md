# W5-M1 第十一轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-review11-data`（第十一轮独立只读；未参与 R49–R69 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review11`。
> 项目：`D:\all\项目\PVZGodotZP`；HEAD=`945dea84ad2a5593192296265aa3c8343a4dabe8`（945dea8「round-69 — Bungee-held plants skip UpdateAbilities; Chomper/PotatoMine Bungee target-column exceptions」）。开工 `git status --short` 为空；本席未改 production/test、未 commit，仓库内只新增本报告。
> 已读：`FIDELITY_GATES.md`、`USER_BUG_LEDGER_W1_W3.md`（§6 V0–V9 清单全文）、`WORLD5_SCOPE.md`、`W5_M1_R49/R50/R52/R54/R56/R58/R60/R62/R64/R66/R69.md`、前十轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..10}_{DATA,MECH,VISUAL}_R141.md`。原版：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。runner：`work\r142-chooser-rerun.ps1`。
> 环境：Windows 真实窗口（非 headless）、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP 与 profile、seed=20261213、en、800×600 与 1280×720 `-Wide`（可见 1066×600）、无 HD；R119/R120 旧回归为 zh-CN。另有**仓库外**独立 Core 控制台探针（非真窗），只引用 `src\Core\PVZGodotZP.Core.csproj`，不写仓库。

## 0. 结论（给 lead）

**FAIL（数据 / 交互 / 预览席，第十一轮）— 1 个新 FAIL：`W5-R11-DATA-01`。**

R69 的两项主修复本轮独立复验成立：被 Bungee 抓/举的 Cabbage-pult 与 FlowerPot 的 ability 已按源冻结；Chomper / Potato Mine 的 Z_21 列特判已补上且无旧 Pogo 回归。基线、作者 `R49W5M1Probe` 双窗（97/0 ×2）、5-1 数据/cap/奖励/预览、十条旧回归全部 fresh 通过。**但 R69 的 gate 放得比源更宽，把源 `Plant::UpdateAbilities` 在 gate 之前执行的 `DOINGSPECIAL` 的 `mDisappearCountdown--` 也跳过了**：`P_28 BLOVER` 在 5-1 池内，被 Bungee 抓住/吊起期间源仍逐 tick 扣这个 200 计数并在第 201 tick `Die()`，项目现在计数冻结在 200、一直活到 BungeeDie。独立 Core 探针已逐 tick 复现（无 Bungee 控制组 201 tick 死；抓/举状态组 205 tick 仍 alive）。详见 §3。

| 项目 | 本轮 fresh 实测 | 判定 |
| --- | --- | --- |
| **新 FAIL** | `W5-R11-DATA-01`：R69 gate 跳过源 pre-gate 的 DOINGSPECIAL disappear countdown（held Blover） | **1 个新 FAIL** |
| REVIEW10-MECH-01 主路径（R69 修） | 独立 Core 探针：held=1/2 时 Cabbage AttackCooldown=10、ShotsFired 不变、ShotActive=false、FlowerPot StateTimer=50/State=47；释放后 1 tick 变 9/49；held 期间 HP≤0 仍走死亡尾 | 主路径 PASS，**over-skip 见 §3** |
| REVIEW10-MECH-02（R69 修） | 独立 Core 探针 9 列 × targetCol −1..8 = 90 组合全对；非 Bungee 永不 skip；原 Pogo 例外保持 | PASS |
| 作者 `R49W5M1Probe` 800×600 | exit0，**97 pass / 0 fail**；VALUES pass=86 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True；digest `9C054AD5209480E2` len=1068 | PASS |
| 同上 1280×720 `-Wide -NoBuild` | exit0，**97 pass / 0 fail**；同 VALUES 字段、同 digest；可见 1066×600 / 窗口 1280×720 | PASS |
| 基线 | build exit0（0 warnings / 0 errors）；Core **1931/0**；validate levels50 / crossIssues0；CoordinateGate **PASS 202** / LevelIdGate **PASS 183**；CapabilityReport current；1-1 selftest **239/0**；golden **30/0** | PASS |
| 5-1 数据 / cap / 奖励 / 预览 | 独立 parse：50 关、schema 2×8 / 3×42、cap true×41 / false×1 / missing×8；5-1 池33（含 CABBAGE_PULT、不含 FLOWER_POT）、req6、allowed3、roof5、reward FLOWER_POT、next 5-2；波次重算 MISMATCH 0；哈希同前十轮 | PASS |
| 十条旧回归 fresh（800×600；R119/R120 zh-CN） | R175 37/0；PreviewRngR45 80/0；R129 405/0；R119 61/0；R159 61/0；R131 103/0；R134 101/0；R139 160/0；R92 19/19；R120 50/0 | PASS |

## 1. 本轮 fresh 基线（本会话自己跑）

工作目录：`D:\all\项目\DSH工作区\work\w5-review11-data\`。

| 检查 | 实测 | 证据 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` | exit0，0 warnings / 0 errors | `build.log:3-4` |
| `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo` | exit0，**1931 passed / 0 failed** | `core.log:4` |
| Godot headless `--validate-data`（隔离 APPDATA） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=9 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `validate-data.log:11` |
| `CoordinateGate.ps1` / `LevelIdGate.ps1` | PASS 202 files / PASS 183 files | `coordinate-gate.log:1`、`levelid-gate.log:1` |
| `CapabilityReport --check` | exit0，`capability report is current (docs/CURRENT_CAPABILITIES.md + .json)` | `capability-check.log:1` |
| `LevelScene.tscn --level=1-1 --selftest --mute`（隔离） | exit0，**passes=239 failures=0** | `selftest-1-1.log:1378` |
| `tools\save_golden\run-save-golden.ps1`（隔离） | exit0，**GOLDEN SAVE SUMMARY pass=30 fail=0** | `save-golden.log:32` |
| 50 关独立 parse（PowerShell ConvertFrom-Json） | 50 files；schema **2×8 / 3×42**；cap **true×41 / false×1 / missing×8** | `parse-levels.out:1`、`level-parse.txt` |

## 2. R69 两项的独立复验

### 2.1 REVIEW10-MECH-01：Bungee 抓/举 plants 冻结 UpdateAbilities — 主路径 PASS

- 源：`PvZ\Lawn\Plant.cpp:2542-2543` 的 `if (mIsAsleep || mSquished || mOnBungeeState != NOT_ON_BUNGEE) return;` 位于 `UpdateShooting()`(:2545)、`mStateCountdown--`(:2547)、各 `UpdateXxx` 与 `mDoSpecialCountdown`(:2583-2590) 之前；`Plant::Animate/UpdateReanim` 在 `Plant::Update`(:2856-2878) 里照跑。
- 项目 HEAD：`src\Actors\ActorSimulation.cs:318-338` 新增 `plantAbilitiesSkipped = actor.IsPlant && actor.OnBungeeState != 0`，跳过 PreTick 与全部 component.Tick；`PlantAnimateRng/PlantAnimationRates/PlantBlinkRules`(:375-384) 与死亡尾(:403-419) 仍运行。
- **独立 Core 探针**（仓库外 `work\w5-review11-data\indep\Program.cs`，真实 `ActorCatalog.LoadEmbedded()`、`ActorSimulation.Spawn`、真实 `ActorSimulation.Step`、真实 P_33/P_34 组件）：
  - `R11D PASS gate held=1 freezes Cabbage AttackCooldown/ShotsFired/ShotActive and FlowerPot timer/state | cd=10 shots=0 active=False potTimer=50 potState=47`
  - `R11D PASS gate held=2 … | cd=10 shots=0 active=False potTimer=50 potState=47`
  - `R11D PASS gate released resumes Cabbage cooldown 10->9 and FlowerPot timer 50->49 | cd=9 potTimer=49`
  - `R11D PASS gate does not suppress death tail (hp<=0 path still dies while held) | alive=False removed=True health=0`
- 作者真窗 R49（本会话 fresh）：`runs\w5rev11data_r49_800\run.log:286` = `R69 PASS … onBungeeState=2 cooldown=9 shots=1/before=1 shotActive=False settle=0 phase=8`；1280 同行号同值。
- **但 gate 过宽**：源在 :2542 gate 之前还有 :2519-2527 的 `STATE_DOINGSPECIAL` 消失计数；项目把整个 component.Tick 跳过，连它一起冻结 → §3 的新 FAIL。

### 2.2 REVIEW10-MECH-02：Z_21 对 Chomper / Potato Mine 的列特判 — PASS

- 源 `PvZ\Lawn\Plant.cpp:4839-4841`（Chomper：`ZOMBIE_BUNGEE && mTargetCol == mPlantCol` → `continue`）与 `:4864-4867`（Potato Mine：`ZOMBIE_BUNGEE && mTargetCol != mPlantCol` → `continue`）。
- 项目 HEAD：`src\Actors\World4Pogo.cs:102-105` `PotatoMineSkipsTarget` 增加 `zombie.IsBungeeZombie && zombie.BungeeTargetCol != plant.Column`；`:111-114` `ChomperSkipsTarget` 增加 `zombie.IsBungeeZombie && zombie.BungeeTargetCol == plant.Column`；调用点不变：`ActorSceneBridge.cs:1160`（range/Potato Mine）与 `:1209`（attack rect/Chomper）。
- **独立 Core 探针（新角度：全矩阵）**：对 P_07/P_05 的 `Column=0..8` × Z_21 的 `BungeeTargetCol=-1..8` 共 **90** 组合逐一比对源公式，并用 `Z_01`（同字段仍取 −1..8）做非 Bungee 阴性对照：
  - `R11D PASS Bungee column matrix (col0..8 x targetCol-1..8): Chomper skip iff targetCol==col; PotatoMine skip iff targetCol!=col; non-Bungee never skipped | all 90 combinations matched; non-Bungee controls false`
  - `R11D PASS existing Pogo skip rules unchanged: Chomper only STATE_BOUNCING(20); PotatoMine only HasObject stick | chomp20=True chomp21=False mineStick=True mineNoStick=False`（用真实 `Z_19 POGO_ZOMBIE`）
- 作者真窗 R49（本会话 fresh，双窗同值）：`:313` Chomper `sameColQuery=False sameTarget=0 otherColQuery=True otherTarget=51 chompState=0 chompTarget=0 … bAlive=True`；`:318` Potato Mine `adjQuery=False adjTarget=0 sameColQuery=True sameColTarget=53 mineAlive=True mineState=2 mineCol=1 bAlive=True bHp=450/450 … bPhase=6`。

## 3. 新 FAIL `W5-R11-DATA-01`（中低，G2/G5；R69 gate 的 over-skip 回归）

### 3.1 源

`PvZ\Lawn\Plant.cpp` `Plant::UpdateAbilities()`：

```
2514 void Plant::UpdateAbilities()
2516   if (!IsInPlay()) return;
2519   if (mState == PlantState::STATE_DOINGSPECIAL || mSquished) {
2521     mDisappearCountdown--;
2522     if (mDisappearCountdown < 0) { Die(); return; }
2527   }
2529   if (mWakeUpCounter > 0) { … }
2542   if (mIsAsleep || mSquished || mOnBungeeState != NOT_ON_BUNGEE) return;
```

- `mDisappearCountdown = 200` 对所有植物在 `PlantInitialize` 设置（`:136`）；Blover 的 `mDoSpecialCountdown = 50` 在 `:202-204`。
- Blover 的 `DoSpecial` 在 `:4300-4307` 把 `mState` 置 `STATE_DOINGSPECIAL`。此后每个 100Hz tick，**:2519-2525 在 :2542 的 OnBungee gate 之前**减 `mDisappearCountdown`，到 <0 就 `Die()` —— 即使该植物正在 `GETTING_GRABBED` 或 `RISING_WITH_BUNGEE`。

### 3.2 项目（HEAD 945dea8）

- `src\Actors\ActorSimulation.cs:318-338`：`plantAbilitiesSkipped = actor.IsPlant && actor.OnBungeeState != 0` 时跳过全部 PreTick 和 component.Tick。
- Blover 的 pre-gate 消失计数写在 `BloverComponent.Tick` 内：`src\Actors\World4BloverBalloon.cs:51-60`（`if (actor.State == StateDoingSpecial) { actor.SquishDisappearCountdown--; if (< 0) Die; }`），初值 200 在 `:40-42`。R69 之后只要 `OnBungeeState != 0`，这个 `Tick` 根本不被调用 → 消失计数冻结。
- R69 之前此 `Tick` 不被跳过，该计数是对的（当时只是多了 StateTimer 不冻结的旧问题）。所以这是 **R69 引入的 over-skip 回归**，不是历史遗留。

### 3.3 独立复现（仓库外 Core 探针，真实 P_28 Blover 组件 / 真实 Step）

命令：
```powershell
cd D:\all\项目\DSH工作区\work\w5-review11-data\indep
dotnet build W5Review11DataIndep.csproj -c Debug --nologo /clp:ErrorsOnly   # exit0，0 warnings / 0 errors
dotnet run --no-build --project W5Review11DataIndep.csproj                  # exit1（探针 FAIL 计数）
```
日志 `work\w5-review11-data\indep\run.log`：
```
R11D PASS Blover spawned awake state=NotReady with StateTimer 50 and SquishDisappearCountdown 200 | state=0 timer=50 disappear=200 sleeping=False
R11D PASS Blover reaches DOINGSPECIAL(2) after 50 steps with disappear countdown 200 | steps=50 state=2 disappear=200 timer=0
R11D FAIL source Plant.cpp:2519-2527/2542: held Blover keeps decrementing mDisappearCountdown and dies at <0 within 201 ticks | heldSteps=205 alive=True removed=False state=2 disappear=200 onBungee=1
R11D PASS control (not held) Blover dies after 201 ticks of DOINGSPECIAL | postDoSpecialSteps=201 alive=False disappear=-1
R11D SUMMARY pass=9 fail=1
```
- 探针用真实 `ActorSimulation.Spawn`→真实 P_28（`blover` 组件）→`ActorSimulation.Step` 50 tick 自然到 `State=2 DOINGSPECIAL`、`SquishDisappearCountdown=200`、`StateTimer=0`。随后设 `OnBungeeState=GETTING_GRABBED(1)`（Bungee 抓取时写的同一字段/同一值）：205 次 `Step` 后仍 `alive=True removed=False state=2 disappear=200`。无 Bungee 的同样控制组第 201 tick `alive=False disappear=-1`。
- 此探针是 console/Core 级（非 Godot 窗口），但走的是窗口战斗每 tick 调用的同一 `ActorSimulation.Step` + 真实 Blover 组件/真实字段；对 R69 gate 的布尔判断这是直接行为复现。

### 3.4 5-1 可达性与可观察差异

- BLOVER 在 5-1 的 33 张池内（seed 28；`5-1.json` chooser.pool 已 parse 确认）。Blover 是日间植物（非 nocturnal），5-1 屋顶白天醒着。
- Bungee 选格对「有植物」权重 10000（源 `Zombie.cpp:1101-1151`；项目 `BungeeComponent.cs:160-209`），不排除 DOINGSPECIAL 的 Blover；`BungeeStealTarget`(`Zombie.cpp:1234-1250`) 只要求非 COBCANNON/GRAVEBUSTER 且 `!NotOnGround()`，DOINGSPECIAL 的 Blover 可被 `StealTarget` 置 `OnBungeeState=1`（`BungeeComponent.cs:359-374`）并 `LiftTarget` 置 2（`:376-385`）。
- 时点（项目/源同公式）：未 chill 的 Bungee 俯冲 alt 3000..3150 每 tick −8 到 0（≈375–394 tick）；AtBottom 300 tick 后开始抓（≈675–694 tick）；Grabbing 正常 63 tick + Rising 0→600 每 tick +8=75 tick 后 BungeeDie（≈813–832 tick from spawn）。Blover 种植后 50 tick 进入 DOINGSPECIAL，再过 201 tick 到消失死亡（= plant+251）。**在 Bungee spawn 后约 424..581 tick 种下 Blover（抓/举窗 138 tick 内）即可让源在第 201 tick 消失，而项目活到 BungeeDie。** 即使不回算时点，任何「Bungee grab 期间 Blover 的 DOINGSPECIAL 已接近 201t」情形都分叉；状态 1/2 都会被 gate 覆盖。
- 差异：源 Blover 在抓/举中提前 `Die()`（从板上消失，Bungee 的 target 变 dead）；项目保留到 BungeeDie 才被同归于尽。早最多约 63..138 tick 的植物存活/死亡时机差（并影响后续对该格的占位/选卡的瞬间，取决于死亡时刻）。

### 3.5 建议修法（给制作者；未由本席实施）

把源 :2519-2527 的 pre-gate 消失计数从 `plantAbilitiesSkipped` 中独立出来：例如在 `ActorSimulation.Step` 计算 gate 之前，若 `actor.IsPlant && actor.State == Doom/Blover/Ice/… DoingSpecial` 就 `SquishDisappearCountdown--` 并按 <0 走 `Die` 事件（注意与 BloverComponent 现逻辑不要双扣；Doom/Ice 目前用 StateTimer 且有各自常量，项目里 `DoomBlastComponent.StateDoingSpecial=1`、`IceBlastComponent.StateDoingSpecial=1`、`BloverComponent.StateDoingSpecial=2`，需要按组件数据而非硬编码状态值）；随后 `plantAbilitiesSkipped` 仍照 R69 只跳过 gate 之后的 abilities（StateTimer/射击/通用 UpdateXxx）。或让 `BloverComponent.Tick` 的 :51-60 段在 gate 之外单独跑，其余段留 gate 内。

### 3.6 不作为本轮新 FAIL 的相邻观察（防守范围）

- 源 :2519-2527 对其它 DOINGSPECIAL 植物同样在 gate 前计数；项目 `DoomBlastComponent` / `IceBlastComponent` 没有独立的 `SquishDisappearCountdown`（只有 StateTimer）。但 5-1 是白天屋顶，ICE_SHROOM/DOOM_SHROOM 是 nocturnal（`PlantSleep` 于 OnSpawn 睡），5-1 池不含 COFFEE_BEAN（5-4 才有），**本轮 5-1 不可达 DOINGSPECIAL**；故仅作同根因注记，不计新 FAIL。
- 源 :2529-2540 的 `mWakeUpCounter` 同样在 gate 前；项目未建模该字段，Coffee Bean 不在 5-1 池，5-1 不触发。注记，不计 FAIL。

## 4. 5-1 数据 / 能力 / 路由 / 奖励 / 预览（fresh）

1. **独立 parse**（`parse-levels.out` / `level-parse.txt`）：50 关；schema 2×8 / 3×42；cap true×41 / false×1 / missing×8；`5-1.json` = 池33、required6、allowed `[ZOMBIE,CONEHEAD_ZOMBIE,BUNGEE_ZOMBIE]`、roof5 playable0..4、first 1800 / replay 1800、music `grazetheroof`、next `5-2`、reward `[FLOWER_POT]`、10 波 flag9、intro 类型 `[Z_01,Z_02,Z_21]` capacity10 duration8380、background5.jpg offsetX −220、seedBankSlots6、lawn.mowerEntryTicks550、readySetPlant.durationTicks1830；池含 `CABBAGE_PULT`、不含 `FLOWER_POT`。
2. **数据未漂移**：`5-1.json SHA256=3E1D9977BEB6DA832104D85E83B5D6E80DE05F44C5A3448A6C5A8C0C12C048D8`；`actors.json SHA256=1827533A1A4243AB104DFA307866E60945953A2D3EAF0AA2ACFFD6FA528E87DC`（与前十轮同）。
3. **波次预算重算**（`wave-check.ps1` 只读 5-1 JSON，按 `Board.cpp:677-754`：base=aWave/3+1、flag plain=min(points,8)、×2.5、intro 在 half 与 final、final missing）：**`MISMATCH count=0`**；flagWaves=9；start=1800 replay=1800。
4. **fresh 运行时**：`runs\w5rev11data_r49_800\run.log:16` 5-1 data v3 cap true roof5 playable0..4 bg5 −220 slots6；`:17` pool33 required6 includes CABBAGE_PULT not FLOWER_POT allowed3；`:20` `impl5=[5-1] impl52=False impl510=False`（只有 5-1 可路由，5-10 cap false）；`:253` `chooser confirm → natural lawn/ready → battle[;] battle music grazetheroof; 25 preplaced pots | phase=Battle bt=1 pots=25 music=grazetheroof`；`:501` FLOWER_POT seed packet lands + real `CollectLevelAward`→600t fade→Won；`:504` `LEVEL award COMPLETION saved source=won level 41->42`；`:508` AwardScreen 显示 FLOWER_POT NEW PLANT；`:509` `5-2 remains unrouted/pending after 5-1 win`。
5. **预览**：R49 fresh 的既有预览断言全 PASS（800 与 1280 同字段）：9 个 preview slot、raw Bungee 2→cap1、total19、普通不得占 (0,0)、row4 仅 (2,4)@940,406 X-only、Bungee 固定 (950,50) row0 `PHASE_CUTSCENE`、CUTSCENE `anim_drop` 曲线；本席未发现新偏差（详见 R49 日志与第 10 轮 DATA 报告）。

## 5. 旧回归 fresh（本会话自己跑，800×600 `-NoBuild` 隔离 profile）

runner：`D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1`；日志 `D:\all\项目\DSH工作区\runs\w5rev11data_*\run.log`。

| tag | 探针 scene | 实测摘要 |
| --- | --- | --- |
| `w5rev11data_r175_800` | R175EndToEndProbe | **37 pass / 0 fail** |
| `w5rev11data_previewrng45` | PreviewRngR45Probe | **checks=80 failures=0**（真实 preview 多 seed） |
| `w5rev11data_r129pool` | R129PoolPreviewProbe | **405 pass / 0 fail** |
| `w5rev11data_r119hint` | R119PreviewHintProbe（zh-CN） | **61 pass / 0 fail** locale=zh-Hans |
| `w5rev11data_r159_410` | R159World4Level410Probe | **61 pass / 0 fail** |
| `w5rev11data_r131` | R131HitFxLayerProbe | **103 pass / 0 fail** |
| `w5rev11data_r134` | R134ProjectileRowLayerProbe | **101 pass / 0 fail** |
| `w5rev11data_r139` | R139HealthOverlayProbe | **160 pass / 0 fail** |
| `w5rev11data_r92` | R92GraveCoinProbe | **checks=19 pass=19 fail=0** |
| `w5rev11data_r120zh` | R120ProgressZProbe（zh-CN） | **50 pass / 0 fail** locale=zh-Hans |

全部 run.log 的 `===== META` 为 exit=0、timedOut=False；除探针自身的 0 fail 摘要无 FAIL/Unhandled/FATAL。

## 6. 新方法 / 诚实边界

- **新方法**：① 仓库外独立 Core 控制台探针（不引用作者 R49 断言）：真实 Spawn/Step 下对 R69 两个修复做正反例（gate 冻结/恢复/死亡尾；Chomper×PotatoMine 的 90 组合全矩阵 + 非 Bungee 阴性对照 + 旧 Pogo 例外），并首次针对「src 在 gate 之前执行的 DOINGSPECIAL 消失计数」做 held 对照（得 W5-R11-DATA-01）。② 全部基线/双窗 R49/十条旧回归本轮 fresh 重跑，不引用上轮结论；③ 独立重算 5-1 波次与 50 关 parse。
- **FAIL 的证据强度**：W5-R11-DATA-01 是由源码规则差异（Plant.cpp:2519-2527 vs :2542）逐字对照 + 真实组件逐 tick 复现（非窗口，Core 层）成立。未做「真实 5-1 窗口中让真实 Bungee 抓真实 Blover」的 scratch 画面复现，亦未实拍差异帧；该 FAIL 是 `ActorSimulation.Step` 的纯逻辑回归，窗口战斗同 tick 调用的就是这个 Step。
- **未冒认**：未重跑视觉/机制席的各自扩展探针与全部 W1–W4 逐帧/音频；未跑 5-2..5-10、5-5/5-10、HD/中文 R49、全屏、完整自然通关；R49 只有 seed 20261213 的 5-1；未做新音频项。
- **范围**：本席只判 W5-M1（5-1）数据/交互/预览及 R69 改动对其影响；全项目是否可发布由 lead 结合其余两席。

## 7. 证据索引

- 仓库内唯一新增：`docs\INDEPENDENT_W5_M1_REVIEW11_DATA_R141.md`（本文件）。
- 基线：`work\w5-review11-data\{build.log,core.log,validate-data.log,coordinate-gate.log,levelid-gate.log,capability-check.log,selftest-1-1.log,save-golden.log,baseline-validate.out,baseline-selftest.out,baseline-golden.out}`；脚本 `run-all.ps1`、`run-baseline.ps1`、`parse-levels.ps1`、`wave-check.ps1`；输出 `parse-levels.out`、`level-parse.txt`、`wave-check.out`。
- 独立 Core 探针（仓库外）：`work\w5-review11-data\indep\{W5Review11DataIndep.csproj,Program.cs,build.log,run.log}`；`dotnet run` exit=1，`R11D SUMMARY pass=9 fail=1`（唯一 FAIL = W5-R11-DATA-01；其余 9 PASS 含 R69 主路径/激活恢复/死亡尾/矩阵/旧 Pogo）。
- 作者 R49 fresh 双窗：`runs\w5rev11data_r49_800\run.log`、`runs\w5rev11data_r49_1280\run.log`（各 97/0；`:15,16,17,20,253,257,286,313,318,501,504,508,509,510,694`）。
- 旧回归：`runs\w5rev11data_{r175_800,previewrng45,r129pool,r119hint,r159_410,r131,r134,r139,r92,r120zh}\run.log`。
- 源码（HEAD）：`src\Actors\ActorSimulation.cs:265-279,312-338,375-384,403-419`；`src\Actors\World4BloverBalloon.cs:33-69`；`src\Actors\World4Pogo.cs:98-117`；`src\Level\ActorSceneBridge.cs:1142-1225`；`src\Actors\BungeeComponent.cs:160-209,359-385,405-426`。
- 原版：`PvZ\Lawn\Plant.cpp:136,202-204,2514-2543,2856-2878,4300-4307`；`PvZ\Lawn\Zombie.cpp:1090-1151,1234-1250,1252-1290,1291-1400,7405-7424`。

**最终判定（数据 / 交互 / 预览席，第十一轮）：FAIL — 新增 1 个 `W5-R11-DATA-01`（R69 gate 跳过源 pre-gate DOINGSPECIAL `mDisappearCountdown`，held Blover 消失计时冻结；Core 实跑复现）。R69 两项主修复、5-1 数据/cap/奖励/预览、基线与十条旧回归均 PASS。**
