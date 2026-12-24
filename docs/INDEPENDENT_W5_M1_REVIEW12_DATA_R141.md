# W5-M1 第十二轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：fresh `w5-review12-data`（第十二轮独立只读；未参与 R49–R71 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review12`。
> 项目：`D:\all\项目\PVZGodotZP`；HEAD=`afffb77d9df43b4d0171b1b973b377480f23b4e2`（afffb77，R71）。开工 `git status --short` 为空；本席未改 production/test、未 commit，仓库内只新增本文件。验证结束另有他席未跟踪的 `docs/INDEPENDENT_W5_M1_REVIEW12_VISUAL_R141.md`，非本席产物。
> 原版：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。runner：`D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1`。
> 已读：`FIDELITY_GATES.md`、`USER_BUG_LEDGER_W1_W3.md`（含 §6 V0–V9）、`WORLD5_SCOPE.md`、`W5_M1_R49/R50/R52/R54/R56/R58/R60/R62/R64/R66/R69/R71.md`、前十一轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..11}_{DATA,MECH,VISUAL}_R141.md`（第 10/11 轮 DATA 全文，其余结论/新 FAIL/复核项与关键源码行）；另核对 `SAVE_COMPATIBILITY.md` 与 `src/Dev/SaveGoldenProbe.cs`。
> 环境：Windows 真窗（非 headless）、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、en、800×600 与 1280×720 `-Wide`（可见 1066×600）、无 HD；R119/R120 旧回归 zh-CN。仓库外 scratch 与独立 Core 探针均在 `D:\all\项目\DSH工作区\work\w5-review12-data`。

## 0. 结论（给 lead）

**FAIL（数据 / 交互 / 预览席，第十二轮）— 1 个新 FAIL：`W5-R12-DATA-01`（golden-only legacy tick-order opt-in 掩盖真实回放路径与旧存档兼容回归）。**

R71 的三项主修复本轮均独立复现成立：① Chomper/PotatoMine 的 Bungee 列例外已用真实 X 格列（9 列×targetCol −1..8 全矩阵与独立 Core 探针通过）；② held Blover 的 pre-gate 消失计数 200→1→0→−1 在抓/举两态均继续、第 201 个 held tick 死亡，后段 StateTimer 冻结；③ live 桥默认 plants-first。5-1 数据/cap/奖励/预览、作者 R49 双窗 100/0、基线与十条旧回归本轮 fresh 均通过。

**但 golden 的 30/0 不是通过：** R71 把 `SaveGoldenProbe` 的桥独占设为 `PreserveLegacyInsertionTickOrder=true`，而真实 `LevelScene` 仍走默认 `false`（plant-first）。把同一 HEAD 的 scratch 副本中这一处 `true` 改为 `false`（即 live 默认）并重建后，完整 golden 由 **30/0** 变为 **27/30 个 case 至少一条 FAIL（2 个 ReplayMidlevelSnapshot 直接拒绝、25 个摘要/事件不一致），仅 3 个 case 无 FAIL**；冻结旧行为依赖的正是被测试路径没有使用的那条分支。这不是修好的旧存档兼容，而是把会红的生产路径排除在 golden 之外，违反 `SAVE_COMPATIBILITY.md:3,84-108` 的长期契约。详见 §5。

| 项目 | 本轮 fresh 实测 | 判定 |
| --- | --- | --- |
| **新 FAIL `W5-R12-DATA-01`** | golden legacy=true→30/0；只改 false（live 默认）→27/30 case 失败（`pass=28 fail=87` 计数字段），见 §5 | **FAIL（高，G7/存档与门禁）** |
| R71 根因 1：Bungee 列例外用真实 X 列 | 独立 Core 9列×targetCol −1..8 全矩阵；fresh R49 双窗真实卡种 CHOMPER/POTATO_MINE `Column=0, CellColumn=1`，同列/异列正反对照通过 | PASS |
| R71 根因 2：held Blover pre-gate | 独立 Core 真实 P_28/Step：无 held、held=1、held=2、held-before、mid-release 五路；201 tick 死亡、StateTimer 冻结、无双重扣减；fresh R49 双窗 natural→grab 同 tick cd=50→…→−1 | PASS |
| R71 根因 3：live plants-first 顺序 | fresh R49 双窗老 Bungee(handle57)先、真实卡种 Cabbage(handle58)，一 tick：cooldown10→9 后才被抓；源码/调用图核对 live 默认 false | PASS（新局语义）；兼容见 FAIL |
| 5-1 数据 / cap / 奖励 / 预览 | 独立 parse 50 关 schema 2×8/3×42、cap true×41/false×1/missing×8；5-1 池33、required6、allowed3、reward FLOWER_POT、next 5-2、5-1 唯一第五区可路由；波次重算 MISMATCH0；预览/RNG/奖励链 fresh 通过 | PASS |
| 作者 `R49W5M1Probe` 800×600 / 1280×720 | 各 **100 pass / 0 fail**；VALUES pass89 fail0、pot25、cabbageHitHealth230/shield1100、bungeeWaves[5,9]、sky2、releasedDrops2、awardSeed FLOWER_POT、savedLevel42、hasFlowerPotTrue；battle digest `9C054AD5209480E2` len1068（两窗同） | PASS |
| 基线 | build exit0（0 errors，221 warnings）；Core **1932/0**；validate levels50/crossIssues0；CoordinateGate PASS202 / LevelIdGate PASS183；capability current；1-1 selftest **239/0**；main golden **30/0（flag=true）** | PASS（golden 可信度见 §5） |
| 十条旧回归（fresh 800×600；R119/R120 zh-CN） | R175 37/0；PreviewRng45 80/0；R129 405/0；R119 61/0；R159 61/0；R131 103/0；R134 101/0；R139 160/0；R92 19/19；R120 50/0 | PASS |

## 1. 本轮 fresh 基线（本会话自己跑）

工作目录：`D:\all\项目\DSH工作区\work\w5-review12-data\`。

| 检查 | 实测 | 证据 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` | exit0；0 errors，221 warnings（非 0 warnings，按原样记） | `build.log` 末 5 行 |
| `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo` | exit0，**1932 passed / 0 failed** | `core.log` 末 2 行 |
| Godot headless `--validate-data`（隔离 APPDATA） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=9 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `validate-data.log` |
| CoordinateGate / LevelIdGate | `PASS 202 files` / `PASS 183 files` | `coordinate-gate.log`、`levelid-gate.log` |
| CapabilityReport `--check` | exit0，`capability report is current` | `capability-check.log` |
| `LevelScene.tscn --level=1-1 --selftest --mute` | exit0，`SELFTEST done passes=239 failures=0` | `baseline-selftest.out`、`selftest-1-1.log` |
| `tools\save_golden\run-save-golden.ps1`（隔离） | exit0，`GOLDEN SAVE SUMMARY pass=30 fail=0`（该运行中 SaveGoldenProbe 使用 legacy flag=true；见 §5） | `baseline-golden.out`、`save-golden.log` |
| 50 关独立 parse（PowerShell，不调用产品解释器） | 50 files；schema **2×8 / 3×42**；cap **true×41 / false×1 / missing×8** | `parse-levels.out`、`level-parse.txt` |

## 2. R71 三根因独立复验（主路径 PASS）

### 2.1 真实 X 格列的特例 — `World4Pogo.cs:107,117` PASS

- 源：`PvZ\Lawn\Plant.cpp:4839-4841`（Chomper 在 `ZOMBIE_BUNGEE && mTargetCol == mPlantCol` 时 continue）；`:4864-4867`（Potato Mine 在 `ZOMBIE_BUNGEE && mTargetCol != mPlantCol` 时 continue）。`mPlantCol` 是原版种植时格列；项目 `ActorSceneBridge.Spawn` 传 `Column=0`，真实格列是 `PlantStackRules.CellColumn(plant)`（`:201-207`，`floor(X)` 后 `BoardGeometry.PixelToGridXKeepOnBoard`）。
- 代码：两项 helper 已读 `PlantStackRules.CellColumn(plant)`，不再读恒 0 的 `ActorInstance.Column`；Pogo 原条件保持。
- **独立 Core 探针**（仓库外 `work\w5-review12-data\indep\Program.cs`，真实 `ActorCatalog.LoadEmbedded`、真实 `ActorSimulation.Spawn/Step`，不设任何 `Column`）：真实 spawn P_07/P_05 的 `Column=0`；依次改 X 为 40+80×col, col0..8，`CellColumn` 全部 0..8；对 Z_21 的 targetCol −1..8 共 **90 组 / 180 次** Bungee 谓词结果全匹配（Chomper skip iff 同列；Mine skip iff 异列），另 180 次普通 Z_01 阴性对照全 false；旧 Pogo 规则（Chomper 仅 StateBouncing20、Mine 仅 HasObject）未回退。日志 `indep\run.log` 的 `R12D PASS` 前 4 条。
- fresh R49 双窗（真 chooser 选择 CABBAGE_PULT,SPIKEWEED,CHOMPER,POTATO_MINE,BLOVER,PEASHOOTER，再 `rt.TryPlant`）：`runs\w5rev12data_r49_800\run.log:314` Chomper `colField=0 cellCol=1 x=120; sameColQuery=False otherColQuery=True otherTarget=51; chompState=0 chompTarget=0`；`:320` Potato Mine `colField=0 cellCol=1 x=120; adjQuery=False sameColQuery=True sameColTarget=53; mineAlive=True mineState=2 bAlive=True bHp=450/450`。1280 同行号同值。

### 2.2 held Blover pre-gate / post-gate 分界 — `ActorSimulation.cs:318-323`, `World4BloverBalloon.cs:48-82` PASS

- 源 `PvZ\Lawn\Plant.cpp:2514-2543`：`:2519-2527` 在 `mState==STATE_DOINGSPECIAL || mSquished` 时先 `mDisappearCountdown--`，`<0` 调 `Die(); return;`；`:2542-2543` 的 asleep/squished/OnBungee gate 在其后。Blover 的 `DoSpecial` 在 `:4300-4307` 置 DoingSpecial；初始 countdown 是 200。
- R71 将 `TickPreGate` 从 `Tick` 拆出，并在 `plantAbilitiesSkipped` 为真时只调用 pre-gate，其它 component 仍全部跳过；未 held 时 `Tick` 开头只调用一次 `TickPreGate`（无双重扣减）。
- **独立 Core 探针**（真实 P_28，真实 Step，9 pass / 0 fail）：自然 50 tick 到 State2，timer0，`SquishDisappearCountdown=200`；无 held 对照在第 201 个 post-entry tick 死亡、计数 −1。将 `OnBungeeState=1` 与 `=2` 两组分别 held：第 199 tick 计数1且存活、第200 tick 计数0且存活、第201 tick 计数−1且 `IsAlive=false`/Died 事件1次，StateTimer 全程0。held-before-DoSpecial 60 tick：State0/StateTimer50/cd200 全冻结；解除后再50 tick 正常进 State2、cd200。mid-release：held100 tick cd200→100，解除第一 tick 仅到99（只扣一次），再100 tick 死亡。日志 `indep\run.log` `R12D PASS` 第5–9条。
- fresh R49 双窗：`:329` 真实卡种 Blover `(1,1)x120 colField0 cellCol1`；自然 `doSpecial=True guard=50`、`cdAtGrab=50`（Bungee抓取同tick plant先tick已扣）→ 后续 `cdSeq=[49,…,1,0,-1]` 共51项，`deadOk=True removeReq=True plantAlive=False bAlive=True bPhase=7 stillGrabbingAtDeath=True`，`StateTimerAtGrab=0` 后全程不变。

### 2.3 live 默认 plants-before-zombies — `ActorSceneBridge.cs:518-548` PASS（新局）

- 源 `PvZ\Lawn\Board.cpp:4981-4995`：`UpdateGameObjects` 先遍历全部 `mPlants` 调 Update，再遍历 `mZombies`；projectile/coin/mower 在其后。
- R71 桥对快照做稳定两段排序：plants（保持原相对序）→ all non-plants（zombies 保持原相对序）；新生成 actor 仍下一 tick。默认 `PreserveLegacyInsertionTickOrder=false`（`:200`）；只有 `SaveGoldenProbe.cs:357` 置 true（全树 grep 仅此一处 true）。
- fresh R49 双窗 `:334`：先 spawn 老 Z_21 `bH=57`（AtBottom targetCol2），后真实卡种 Cabbage `cabH=58`、`cooldown10`；一步后 `cooldown=9 onBungee=1 bPhase=7 bTarget=58 oldBungeeFirst=True`，即植物先tick了 10→9，随后被僵尸抓；没有按插入序先被抓住而少tick。两窗同值。
- 独立 Core 控制台不能实例化 Godot `Node2D` 派生 Bridge，故第③项的独立证据是真实双窗 R49 + 全树调用点核对 + `Board.cpp` 原文，不冒称独立真窗自制探针。

## 3. 5-1 数据 / cap / 奖励 / 预览（fresh）

- 独立 parse（`level-parse.txt`）：50 关；`5-1` schema3、index41、cap=true、roof5 playable0..4、模式 chooser、池33（含 CABBAGE_PULT、不含 FLOWER_POT）、required6、allowed `[ZOMBIE,CONEHEAD_ZOMBIE,BUNGEE_ZOMBIE]`、next `5-2`、reward `[FLOWER_POT]`、waves10 flag9、first1800/replay1800、music `grazetheroof`、intro duration8380/houseLabel PLAYERS_ROOF/types[Z_01,Z_02,Z_21]/capacity10、background5 offsetX−220、seedBankSlots6、LAWN mowerEntryTicks550、readySetPlant1830、dave first-1201。
- 数据哈希（本轮 fresh）：`5-1.json SHA256=3E1D9977BEB6DA832104D85E83B5D6E80DE05F44C5A3448A6C5A8C0C12C048D8`；`actors.json SHA256=1827533A1A4243AB104DFA307866E60945953A2D3EAF0AA2ACFFD6FA528E87DC`（与前十轮同，未漂移）。
- 5-1 波次独立重算（`wave-check.ps1`，只读 JSON，按 Board.cpp 677/680-693/718-744/752-754）：10波 base 1,1,1,2,2,2,3,3,3,4；flagWaves9；w9 plain4 afterFlag5 intro BUNGEE forced 4NORMAL+FLAG+BUNGEE missing CONEHEAD afterMissing0 spend0；w5 intro=forced=BUNGEE；**`MISMATCH count=0`**，start=1800 replay=1800。
- fresh R49 双窗关键行（800 与1280同行号同值）：`:16` 5-1 data v3 cap true roof5 playable0..4 bg5 −220 slots6；`:17` pool33 required6 includes CABBAGE_PULT not FLOWER_POT allowed3；`:20` `impl5=[5-1] impl52=False impl510=False`；`:253` chooser confirm→battle `bt=1 pots=25 music=grazetheroof`；`:256` 25 preplaced pots roof cols0..4 rows0..4 `base=25 cellsOk=True`。
- 预览：`:76` `count=9 source=waves candidates=18/19 candidateCounts=[Z_01:12,Z_02:5,Z_21:1]`，slots 同前轮（含 row4 `(2,4)@940,406`，Bungee `(0,0)@950,50`）；`:105` PASS 无普通僵尸占 roof 禁格、roof 坐标、Bungee固定(950,50) row0不占格、raw Bungee2→cap1 total19；`:106` post-preview hash `F5348FD0556E3620` 且 nextSky=591（补回两次丢弃 jitter RNG + row4 X-only）。
- 种植提示/奖励链：`:260` 裸屋顶 Cabbage `ADVICE_PLANT_NEED_POT1='You can only plant in flower pots'`；`:502` 清场→WinLevel seed award FLOWER_POT；`:516` land→真实 CollectLevelAward→600t→Won；`:522` 持久化 Level41→42、FLOWER_POT 解锁一次、`AdventureFinished False->False`；`:523` AwardScreen 可见新植物 Flower Pot；`:524` 5-2 仍 pending/unrouted。

## 4. 十条旧回归 fresh（本轮自己跑，800×600 -NoBuild，隔离 profile）

| tag | 探针 | 实测摘要 | META |
| --- | --- | --- | --- |
| `w5rev12data_r175_800` | R175EndToEndProbe | 37 pass / 0 fail | exit0 |
| `w5rev12data_previewrng45` | PreviewRngR45Probe | checks=80 failures=0 | exit0 |
| `w5rev12data_r129pool` | R129PoolPreviewProbe | 405 pass / 0 fail | exit0 |
| `w5rev12data_r119hint` | R119PreviewHintProbe（zh-CN） | 61 pass / 0 fail locale=zh-Hans | exit0 |
| `w5rev12data_r159_410` | R159World4Level410Probe | 61 pass / 0 fail | exit0 |
| `w5rev12data_r131` | R131HitFxLayerProbe | 103 pass / 0 fail | exit0 |
| `w5rev12data_r134` | R134ProjectileRowLayerProbe | 101 pass / 0 fail | exit0 |
| `w5rev12data_r139` | R139HealthOverlayProbe | 160 pass / 0 fail | exit0 |
| `w5rev12data_r92` | R92GraveCoinProbe | checks=19 pass=19 fail=0 | exit0 |
| `w5rev12data_r120zh` | R120ProgressZProbe（zh-CN） | 50 pass / 0 fail locale=zh-Hans | exit0 |

日志均在 `D:\all\项目\DSH工作区\runs\w5rev12data_*\run.log`；12 个 fresh probe 日志（含 R49 双窗）扫描无 `R* FAIL`、无 `Unhandled/FATAL/SCRIPT ERROR`、无非0 fail 摘要。

## 5. 新 FAIL `W5-R12-DATA-01` — golden-only legacy order 把真实回放路径排除在 gate 外（高）

### 5.1 契约与代码

- `docs/SAVE_COMPATIBILITY.md:3`：从 r99 起，任何影响 `LevelRuntime.Step()`、动作回放、RNG 顺序的提交须先过 golden gate；`:86` 明禁为了让灯变绿改旧 payload/expected；`:90` 说明摘要变化是隐藏的 tick 内顺序/状态漂移；`:92-108` 规定重排旧 tick 的共享 RNG 消费属破坏性变更，必须版本升级/迁移，不能只改 expected。
- R71 为符合 `Board.cpp:4981-4995` 把 live 桥默认改为两段 plants-first（`src/Level/ActorSceneBridge.cs:200,526-547`）。`LevelScene.cs:519` 的 live 桥 `new ActorSceneBridge(_assets)` 不赋 flag，走默认 **false**。全树只有 `src/Dev/SaveGoldenProbe.cs:357` 置 `PreserveLegacyInsertionTickOrder = true`。
- 即：旧存档在真实 `LevelScene`/生产重放中按新顺序执行；golden harness 却按旧插入序执行。R71 文档如实写了这一 workaround（`W5_M1_R71.md:36,42`），但把它当兼容结论不成立。

### 5.2 单变量 A/B 复现（不修改主仓）

在仓库外做 HEAD 逐文件副本 `work\w5-review12-data\scratchproj`：复制前 1309 个 tracked `src` 文件 SHA-256 全部与主仓一致，top-level project/csproj 一致。只改 scratch 的 `src\Dev\SaveGoldenProbe.cs:357` 一个布尔值并重建（exit0）后跑同一 headless `--golden-saves` 全量：

| scratch 的 flag | 输出摘要 | 实际无 FAIL 的 case | 证据 |
| --- | --- | ---: | --- |
| `true`（R71 主仓 golden 路径） | `GOLDEN SAVE SUMMARY pass=30 fail=0` | 30/30 | `work/w5-review12-data/golden-legacy-full-control2.log` |
| `false`（= live `ActorSceneBridge` 默认） | `GOLDEN SAVE SUMMARY pass=28 fail=87`（pass 是“执行未异常”，含带差异的 25 case） | **3/30**（仅 1-1-battle-oldest-r14、1-1-card-actions-r14、2-5-whack-base-r69） | `work/w5-review12-data/golden-live-order-full.log` |

false 组明细：**27 个不同 case 至少一条 FAIL**。其中 2 个直接重放失败：

- `1-1-reward-landed-r85`: `ReplayMidlevelSnapshot failed: resume action failed at tick 4440: 'sun' rejected at tick 4440 (a=0,b=0,c=0,x=444.000,y=325.000)`；
- `1-1-reward-close-r85`: 同 API 在 tick 5282 拒绝 `/sun`（x=200,y=440）。

另 25 个 case 仅摘要变（例 `1-5-shovel-tutorial-r69` expected EventDigest `170673…` actual `5715ec…`；`2-7-real-profile-r85` 连 PlantDigest/EventDigest/StateDigest/BehaviorHash 全不同）；按 field 统计：25×StateDigest、25×EventDigest、25×BehaviorHash、10×PlantDigest、2×replay。以上仅在 scratch 改 golden harness 的测试路径，主仓未改。R71 主仓 golden 30/0 与 scratch true 组 full-control 30/0 一致，而只改该布尔值即大面积转红，说明差异就来自该分支，而不是环境/素材/清单路径。

### 5.3 判定与最小返修方向（未由本席实施）

`W5-R12-DATA-01` 不是“又发现一个可宽容的旧期望差异”：它是**实际旧 v1 存档回放在生产默认顺序下失败/漂移，而 golden 为保绿给测试专用旧顺序**，因此 R71 报告中的 golden 30/0 不能证明存档兼容。旧存档不含 tick-order 版本标记，生产加载也没有迁移分支；按 `SAVE_COMPATIBILITY` 必须走显式版本/迁移或经审计的兼容重冻结（并保留旧 v1 可读），不能测试才 legacy。若维护者要让旧 v1 继续按旧序回放，应在生产 `LevelRuntime`/恢复入口按快照版本显式选择旧序并测两条路径；若认定 plants-first 必须用于所有新旧局，则应按文档走迁移/版本工作，不能把 false 行的 27 个 case 红藏起来。

## 6. 新方法 / 诚实边界

- **本轮新方法**：① 独立 Core 探针不是只看作者 R49：真实 `ActorSimulation.Spawn` 从 X 生成列、9列×targetCol −1..8 全矩阵、普通 Z_01 阴性对照；held Blover 五路径（未 held 对照、held=1/2、held-before、中途 release）测到 201tick 边界/事件数；② 全新真窗 R49 双窗（100条×2）与十条旧回归不引用前轮结果；③ 对 R71 golden workaround 做**同一 HEAD 逐文件副本单布尔 A/B**（`true`控制 30/0 vs `false` 27/30 case 红），并逐条统计真正的 clean case 数量（3/30，不是表面 pass=28）。
- **未冒认**：本席只判 W5-M1 5-1 与数据/交互/预览、golden/存档契约；未重跑全部 W1–W4 逐帧视觉/音频；未跑 5-2..5-10、5-5 BungeeBlitz、5-10 Boss、重玩5-1、HD/中文 R49、全屏、多 seed 5-1 预览（仅 seed20261213 en）。R49 本轮 `releasedDrops=2` 是本次真实选卡/时序变化（R71 文档已说明），两窗一致，不是失败断言。
- **不把作者自测当结论**：R71 的三根因本席已 fresh 复现，但它们成立不抵销 §5 的 golden 契约 FAIL；按 FIDELITY_GATES §4 任一 FAIL 即打回，数据/交互/预览席第十二轮不能判 PASS。

## 7. 证据索引

- 仓库内唯一新增：`docs\INDEPENDENT_W5_M1_REVIEW12_DATA_R141.md`（本文件）。
- 基线：`work\w5-review12-data\{build.log,core.log,validate-data.log,coordinate-gate.log,levelid-gate.log,capability-check.log,selftest-1-1.log,save-golden.log,baseline-*.out,parse-levels.out,level-parse.txt,wave-check.out}`。
- 独立 Core：`work\w5-review12-data\indep\{W5Review12DataIndep.csproj,Program.cs,build.log,run.log}`；`dotnet run` exit0，`R12D SUMMARY pass=9 fail=0`（列/Matrix×3、Pogo回归×1、Blover×5）。
- 作者 R49 fresh 双窗：`D:\all\项目\DSH工作区\runs\w5rev12data_r49_800\run.log`、`...\w5rev12data_r49_1280\run.log`（各 104 条 R49 输出、100 PASS/0 FAIL，`SUMMARY` 第709行；关键 :16,17,18,20,76,105,106,253,256,260,314,320,329,334,502,516,522,523,524）。两窗 R49 行仅窗口尺寸与 R60 像素 A/B 计数（preview body 3410/4923、row0 shadow、Bungee body）差异，信号量/坐标/次数逐项一致。
- 旧回归：`work\w5-review12-data\runs\w5rev12data_{r175_800,previewrng45,r129pool,r119hint,r159_410,r131,r134,r139,r92,r120zh}\run.log`（摘要见 §4）。
- Golden A/B：`work\w5-review12-data\golden-legacy-full-control2.log`（scratch true，30/0）、`golden-live-order-full.log`（scratch false，27/30 case 有 FAIL）、`golden-audit` 所用 scratch 源码 `work\w5-review12-data\scratchproj\src\Dev\SaveGoldenProbe.cs:357`（现 false）；主仓原样 true，未改。
- 源码：`src\Actors\World4Pogo.cs:102-117`；`src\Actors\ActorSimulation.cs:318-343`；`src\Actors\World4BloverBalloon.cs:48-82`；`src\Level\ActorSceneBridge.cs:200,518-548`；`src\Level\LevelScene.cs:519`；`src\Dev\SaveGoldenProbe.cs:356-358`；`src\Data\Levels\5-1.json`；`src\Data\GameData\actors.json`。
- 原版：`PvZ\Lawn\Board.cpp:4981-4995`；`PvZ\Lawn\Plant.cpp:2514-2543,4300-4307,4839-4841,4864-4867`；contract `docs\SAVE_COMPATIBILITY.md:3,84-108`。

**最终判定（数据 / 交互 / 预览席，第十二轮）：FAIL — 新增 1 个 `W5-R12-DATA-01`（golden-only legacy tick order 掩盖生产回放/旧存档兼容失败）。R71 三项主修复、5-1 数据/cap/奖励/预览、基线和十条旧回归分别通过，但 golden 30/0 不能作为真实回放路径通过证据。**
