# W5 M1 第十六轮独立验证 — 机制 / 音频（R141）

> 独立只读验证代理：fresh w5-review16-mech（未参与 R49–R80 制作，也未参与前十五轮）。Timeline：tree=tree-e9fc03cd373e4dd5，task=w5-review16。
> 项目：D:/all/项目/PVZGodotZP。开工 HEAD=10998c6（第 15 轮 pre-move CollectionDistance 修复）；审查中 lead 将 HEAD 更新为 7679d3d（R80：只把 World5M1CoreTests 5 处 MathF.Clamp 改 Math.Clamp；production 与 10998c6 逐文件相同）。本报告终判以 7679d3d 为准；10998c6 的不可 build 单列为 REVIEW16-MECH-02（已由 R80 关闭）。开工 git status --short 为空；本席只新增本文档；未改 production/test、未 commit。
> 原版对照：D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src（下称 PvZ）。已读 FIDELITY_GATES 全文；USER_BUG_LEDGER（§1 契约、§6 V0–V9、J08/J16 等相关条）；WORLD5_SCOPE（§0–§3 摘要/相关条）；W5_M1_R49..R79 各报告要点、R78/R79 全文；INDEPENDENT_W5_M1_REVIEW{,2..15}_{MECH,VISUAL,DATA}_R141.md 各卷结论 / FAIL / 复核项（MECH 全部结论扫读，第 14/15 轮 MECH 全文），并读 R79 production diff 与 R80 test-only diff 全文。
> 环境：Windows 真窗（非 headless）、--mute、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、en、800×600 与 1280×720 -Wide（可见 1066×600，rootX=133）、HD=false、非全屏。scratch、探针、日志全在仓库外：work/w5-review16-mech-r141、runs/w5rev16mech_*。runner：work/r142-review16-mech-scratch.ps1（scratch 副本）；作者 runner：work/r142-chooser-rerun.ps1。

## 0. 结论（先给 lead）

**FAIL（第十六轮机制 / 音频席，终判 HEAD=7679d3d）— R79 的 pre-move CollectionDistance 主修经本席独立双窗逐 tick 复验成立（PASS，§2）；但 R79 新引入 1 个低严重度 G2/G6（兼 J08/J16 Auto Collect）回归 REVIEW16-MECH-01（§3）：`CollectionDistance` 的默认 0 没有「尚未跑过第一次 collected Update」的区分，任何 Collected=true 但还没经历第一次 collected update 的帧都会把 scale 按 0 算成 clamp 下限（.5；value-15 阳光 .25）并在下一 tick 弹回 1（value-15 .5），原版同一 gap 帧 mScale 保持上一值不变、只有 alpha 因 mCollectionDistance=0 得 .35。**

该 gap 帧的实测来源：① 点击后 `Advance(0.004)` 产出 0 tick 的那次 `_Process`（`SimClock.Advance` 不足 1 tick 返回 0；项目可选 120/240 fps 时单帧 8.33/4.17 ms，必然出现 0-tick 帧）；② J08 Auto Collect 生成即 Collected 的生成帧（自然天空阳光 / 生产阳光 / 金币，双窗逐字同）。`REVIEW16-MECH-02`（10998c6 上 `dotnet build PVZGodotZP.sln` 因 tests 的 5 处 `MathF.Clamp` 编译失败）也在本席审查中独立发现，lead 已以 7679d3d（R80）修复并复验通过（§4）；它不是 7679d3d 的残留 FAIL。

| 项 | 本轮实测（独立探针 + 作者 R49） | 判定 |
| --- | --- | --- |
| R79 collected Sun 全飞行 pre-move 口径 | 双窗 3 枚自然天空 sun 共 252 样本；`token.CollectionDistance == 距离(上一 tick token 位置, runtime target)` 0 mismatch、`pre > post` 252/252；`scale/alpha == clamp(cd*.05,.5,1)*GetSunScale(value) / clamp(cd*.035,.35,1)` 0 mismatch；末可见 pre=8.16901684/8.33036137/8.2178154、post=7.78001785/7.93367815/7.82648945，scale .5 alpha .349999994；value-15 sun 80 样本全过（末 pre 8.3388567、post 7.94176769、scale .25/.35） | **PASS（REVIEW15-MECH-01 已关闭）** |
| R79 collected Gold 全飞行 | 71 样本；preMismatch 0、formulaMismatch 0、geomMismatch 0、preGreater 71/71；末帧 pre=12.0200968、post=11.4476995、**AppliedScale .601004839 / AppliedAlpha .420703381**（旧 post 公式 .572385013/.400669485），p=1@wide、parentOffsetX=-133；800 与 wide 逐值同 | **PASS** |
| R79 collected Diamond 全飞行 | 76 样本；preMismatch/formulaMismatch/childMismatch/geomMismatch 全 0；末 pre=12.0732307、post=11.4983072、scale .603661537、alpha .422563076；reanim child local pos/scale/alpha 每样本符合 `x+15-18s, y+17-13s` | **PASS** |
| R78 wide 呈现几何保留 | 每样本 `view.Position == token - 133*normalizedProgress`（独立公式），末帧 screenX==800 tokenX（52.7540131 等）；800 非采集 view==token；pMismatch/geomMismatch 0 | **PASS** |
| 全链（玩法/RNG/tick） | 双窗 S SIG 逐字同：`tick=3050 bt=1962 tl=10880 phase=Battle sun=125 sunCol=3 sky=3 wave=1 plants=0 wallet=0 coins=0 levelCoins=0 diamonds=0 rng=17669071389286414005 alive=26`；lat [80,85,90]=独立期望、totalSteps 1961；C SIG 双窗同：`tick=1238 bt=150 tl=10880 ... wallet=105 coins=105 levelCoins=1 diamonds=1 rng=17668976831286387859 alive=25`；gold 到账 0→5/0→5/0→1；diamond 5→105/5→105/levelCoins 不变/Diamonds 0→1 | **PASS** |
| 音频 | sun_collected=3（3 次点击）；gold coin_collected=1；diamond chime=2（AddCoin launch + click collect）；R79/R80 diff 无音频调用点改动；Auto Collect 生成时 1 次 cue、无重复入账（sun 50→75、SunCollectedCount=1） | 未发现新音频 FAIL |
| 作者 R49W5M1Probe 800×600 / 1280×720 -Wide | 各 **111 pass / 0 fail**；R78 SUN：pre=8.1690、PlayerScale .5000/.3500、viewX -80.246@wide；R78 COIN：pre=12.0200968、AppliedScale .601004839/Alpha .420703381、parentOffsetX -133@wide；两窗同 | PASS |
| 最终 HEAD 7679d3d 基线 | sln build exit0（0 error）；Core **1935 passed / 0 failed**；CoordinateGate PASS 202；LevelIdGate PASS 183；capability current；validate-data levels=50 ... crossIssues=0；1-1 selftest 239/0 | PASS |
| **REVIEW16-MECH-01** | **新 FAIL（低；G2/G6；R79 引入；J08/J16 Auto Collect）**：`CollectionDistance` 默认 0 被当作真实距离；zero-tick 帧 / AutoCollect 生成帧 scale 掉到 clamp 下限再弹回。双窗实测见 §3 | **FAIL（新增）** |
| **REVIEW16-MECH-02** | 10998c6 上 `dotnet build PVZGodotZP.sln -c Debug` exit 1（5× CS0117 MathF.Clamp）；test DLL 18:36:04 早于源码 18:48:02，作者「Core 1935/0」只能是旧二进制。7679d3d（R80，test-only 5 处 Math→MathF）后 sln build exit0、Core 1935/0 | **已修（R80），非 HEAD 残留** |

**判定：FAIL（第十六轮机制 / 音频）。** 新的阻断项只有 REVIEW16-MECH-01（R79 引入、7679d3d 仍存在）。R79 本身要修的 REVIEW15-MECH-01 已关闭，R79 未改玩法/音频主链；但按 FIDELITY_GATES §4「发现任何一处 → 打回修复」与 G2/G6/J16，本席必须把该新回归报为 FAIL。

## 1. 本轮 fresh 实跑（本席自己跑，非转述）

| 检查 | 本轮实测 | 证据（D:/all/项目/DSH工作区/） |
| --- | --- | --- |
| 开工 HEAD / status | `10998c632edf33221a21fc5a4b81558669e7b6db`，`git status --short` 空 | 本会话命令 |
| 10998c6：`dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` | **exit 1**；5× `error CS0117: MathF 未包含 Clamp`（World5M1CoreTests.cs:96,120,121,132,133）；223 warnings | work/w5-review16-mech-r141/build.log |
| 10998c6：`dotnet build PVZGodotZP.csproj -c Debug` | exit 0（0 warning / 0 error）→ 游戏本体可 build，坏的只有 test 工程 | work/w5-review16-mech-r141/main-build.log |
| 10998c6：`dotnet test tests/PVZGodotZP.Core.Tests/...csproj` | exit 1 于编译（同 5× CS0117）；旧 test DLL LastWriteTime 18:36:04 < World5M1CoreTests.cs 18:48:02 | work/w5-review16-mech-r141/core-build.log |
| lead 更新 HEAD | `7679d3da8ddab82b17ee2f72e4e0c97d88b4a017`；diff 只有 tests/PVZGodotZP.Core.Tests/World5M1CoreTests.cs 5 行 MathF.Clamp→Math.Clamp；git status 空 | git show HEAD |
| 7679d3d：`dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` | **exit 0**（0 error / 223 warnings） | work/w5-review16-mech-r141/build-7679d3d.log |
| 7679d3d：`dotnet test ...Core.Tests.csproj --no-build --nologo` | **1935 passed / 0 failed**（19 s） | work/w5-review16-mech-r141/core-7679d3d.log |
| CoordinateGate.ps1 / LevelIdGate.ps1 | **PASS 202 files** / **PASS 183 files**（exit0） | work/w5-review16-mech-r141/coordinate-gate.log、levelid-gate.log（10998c6 实跑；与 7679d3d 的 production 相同） |
| CapabilityReport --check | exit0，`capability report is current` | work/w5-review16-mech-r141/capability-check.log |
| godot --headless -- --validate-data（隔离） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 ... crossIssues=0` | work/w5-review16-mech-r141/validate-data.log |
| LevelScene --level=1-1 --selftest --mute（隔离、headless） | exit0；`LEVEL SELFTEST done passes=239 failures=0` | work/w5-review16-mech-r141/selftest-1-1.log |
| 作者 R49 800×600（新 tag） | exit0；**111 pass / 0 fail**；R78 SUN :1383-1384、COIN :1390-1391、SUMMARY :1392 | runs/w5rev16mech_r49_800/run.log |
| 作者 R49 1280×720 -Wide -NoBuild | exit0；**111 pass / 0 fail**；同值；window visible=1066x600 window=(1280,720) :15 | runs/w5rev16mech_r49_1280/run.log |
| 本席独立探针 W5Review16MechProbe 800×600 最终跑 | exit0，**25 pass / 0 fail**；SUMMARY p800b :550 | runs/w5rev16mech_p800b/run.log |
| 同独立探针 1280×720 -Wide -NoBuild | exit0，**25 pass / 0 fail**；SUMMARY p1280a :550 | runs/w5rev16mech_p1280a/run.log |
| 探针自纠（不计产品 FAIL） | 首次 p800a 为 24 pass / 1 fail：唯一 FAIL 是 C2 断言 `oldPostFormulaDiffSamples > 60` 过严，实际 12（多数样本 pre/post 都 clamp 在 1 所以旧新公式相等；preMismatch/formulaMismatch/geomMismatch 均 0）。改为 >0 后 p800b/p1280a 各 25/0 | runs/w5rev16mech_p800a/run.log |

**未完成 / 未计 PASS**：save golden 30/0、R105 --case=all、R102/R108/R113/R114/R175、R60SunCardProbe/R80CoinRenderProbe（作者在 R79 只改了引用未重跑）、HD、全屏、中文、听感/波形、5-2..5-10 本轮未跑；不用历史或他席结果冒充本席 PASS。

## 2. R79 pre-move CollectionDistance 修复独立复验（PASS）

独立探针在仓库外 HEAD 副本（src 与 10998c6 相同、production 与 7679d3d 相同）真窗 5-1 Battle，用真实 `CollectSunAt` / `SpawnCoinForTest(AddCoin)` + `CollectCoinAt`，每 `Step` 后调用真实 `SyncSunViews/SyncCoinViews`；逐 tick 记录**上一 tick 的 token 位置**（prev）→ 独立算 `preExpected = |prev - runtimeTarget|`，与 token 新字段 `CollectionDistance` 及 `Player.Scale/Opacity`（SunSprite）或 `AppliedScale/AppliedAlpha`（CoinSprite）比较，不调用生产 `CollectedPresentationProgress` 做前值证据。

### 2.1 Sun（自然 3 枚天空 sun，value 25）

| 观测 | 800×600（p800b） | 1280×720 -Wide（p1280a） |
| --- | ---: | ---: |
| latency / final Sun / totalSteps | [80,85,90] / 125 / 1961 | 同 |
| collected 样本 / preMismatch / formulaMismatch | 252 / 0 / 0 | 252 / 0 / 0 |
| pre>post 样本 / 旧 post 公式与 pre 公式不同样本 | 252 / 45 | 252 / 45 |
| min scale / min alpha | 0.5 / 0.349999994 | 0.5 / 0.349999994 |
| 末帧 #1 pre=CollectionDistance / post rd | 8.16901684 / 7.78001785 | 同 |
| 末帧 #1..#3 tokenX / viewX | 52.7540131 / 52.9180336 / 52.8167572（view==token） | 同 tokenX；viewX -80.2459869 / -80.0819702 / -80.1832428 |
| 末帧 #1..#3 screenX = viewX(+shift) | 52.7540131 / 52.9180336 / 52.8167572 | 同 800 |
| 末帧 p / dd | p=0（4:3 无 offset）/ dd==rd | p=1；dd==rd（误差 ≤4e-6） |
| 末帧 #1..#3 post rd | 7.78001785 / 7.93367815 / 7.82648945 | 同 |
| value-15 sun（SpawnSun(15,400,200)→CollectSunAt） | preCollectScale .5；80 样本 mismatch 0；末 pre 8.3388567 / post 7.94176769 / scale .25 / alpha .349999994；Sun 125→140 | 同 |
| S SIG | `tick=3050 bt=1962 tl=10880 phase=Battle sun=125 sunCol=3 sky=3 wave=1 plants=0 wallet=0 coins=0 levelCoins=0 diamonds=0 rng=17669071389286414005 alive=26` | 逐字相同 |

- 证据行（两 log 同行号）：p800b/p1280a `run.log:188` S last-visible、`:189` S summary、`:196` S SIG、`:197` S value15；S 详细采集 :161-181 等。
- 关键点：`CollectionDistance` 每样本等于上一 token 位置到 runtime target 的 pre-move 距离（不是移动后位置）；`SunSprite` 的 scale/alpha 确实读该值，R78 的 wide 显示位置（token−133）与 p 归一化进度没有被 R79 破坏，末帧屏幕位置回到 800 值。

### 2.2 Gold / Diamond（真实 AddCoin + CollectCoinAt）

| 观测 | 800×600 | 1280×720 -Wide |
| --- | ---: | ---: |
| Gold 样本 / preMismatch / formulaMismatch / geomMismatch | 71 / 0 / 0 / 0 | 同 |
| Gold pre>post / 旧 post 公式不同样本 | 71/71 / 12 | 71/71 / 12 |
| Gold 末帧 pre / post rd / prevPostRd | 12.0200968 / 11.4476995 / 12.0200968 | 同 |
| Gold 末帧 AppliedScale / AppliedAlpha | **0.601004839 / 0.420703381** | **0.601004839 / 0.420703381** |
| 旧 post 公式同帧（仅供对照） | .572385013 / .400669485 | 同 |
| Gold 末帧 dd / p / parentOffsetX | 11.4476995 / 0（4:3）/ 0 | 11.4476976 / 1 / **-133** |
| Gold 链：wallet / CoinsCollected / LevelCoinsCollected / cue | 0→5 / 0→5 / 0→1 / 1 | 同 |
| Diamond 样本 / 4 类 mismatch | 76 / 0 | 76 / 0 |
| Diamond 末帧 pre / post rd | 12.0732307 / 11.4983072 | 同 |
| Diamond 末帧 scale / alpha / p / parentOffsetX | .603661537 / .422563076 / 0 / 0 | .603661537 / .422563076 / 1 / -133 |
| Diamond 链：wallet / CoinsCollected / LevelCoins / Diamonds / chimes | 5→105 / 5→105 / 1→1 / 0→1 / 2 | 同 |
| C SIG | `tick=1238 bt=150 tl=10880 phase=Battle sun=1000000 sunCol=0 sky=0 wave=0 plants=0 wallet=105 coins=105 levelCoins=1 diamonds=1 rng=17668976831286387859 alive=25` | 逐字相同 |

- 证据行：两 log `:360` C gold summary、`:361` C gold last sample、`:371` C diamond summary、`:374` C SIG；C1/C5 非采集（view scale==token.Scale==1、alpha 1、gold dollar face / diamond reanim 正确）。
- 与 REVIEW15 的 FAIL 对比：当时的末帧 .572385/.400669 来自 post 距离 11.4477；本轮项目用 pre 12.0200968 得 .601004839/.420703381，等于源公式 `clamp(12.0200968*.05)=.60100484`、`clamp(12.0200968*.035)=.420703388`（float32 打印差 ~7e-9），且与上一 tick 的 post 距离逐值一致（prevPostRd=12.0200968）。Diamond 同根：pre 12.0732307 → .603661537 / .422563076（旧 post 11.4983 → .5749）。
- 全飞行 pre 证据：`CollectionDistance == |goldPrev/diaPrev - CoinCollectTarget|` 每样本 0 mismatch（不是只核末帧）；`CollectionDistance` 总是上一帧到账判定用的 pre-move distance，等于上一帧的 post 几何距离。

### 2.3 作者 R49 与音频

- R49 双窗各 111/0（上文 §1）；R79 断言实测 `collectionDistancePre=12.0200968`、`AppliedScale=0.601004839`、`AppliedAlpha=0.420703381`，wide `parentOffsetX=-133.000`、800 `0.000`，SUN `PlayerScale .5000 / PlayerOpacity .3500`、wide `lastViewX=-80.246`。
- Cue：本席探针 S8 `sun_collected=3`；C gold `coin_collected=1`；C diamond `chime.ogg=2`（同 REVIEW15：AddCoin launch + click collect）；A3 `sun_collected=1` @AutoCollect 生成、credit 只 +25 一次。R79 diff 未改 `Audio.PlayCue/PlaySfx` 调用点。未做听感/波形。

## 3. 新 FAIL — REVIEW16-MECH-01：CollectionDistance=0 哨兵被当成真实距离（R79 引入）

### 3.1 本轮双窗实测（同一独立探针）

| 场景 | 800×600 | 1280×720 -Wide |
| --- | --- | --- |
| **G1** 点击 Gold 后 `Advance(0.004)`（0 tick）→ Sync | tick 1238→1238；Collected=true、CollectionDistance=0；**AppliedScale 1→0.5**、alpha 0.349999994；下一 Step preCD=440.405487 → scale 1 / alpha 1 | 同（刻度/值逐字同） |
| **G2** 点击 Sun25 后同法（0-tick 帧） | tick 1239→1239；cd=0；**Player.Scale 1→0.5**、Opacity .349999994；下一 Step preCD=393.605133 → scale 1 / alpha 1 | 同 |
| **G3** Sun15（SpawnSun(15)）同法 | 采集前 scale .5 → gap **.25** → 下一 Step .5（preCD 393.605133） | 同 |
| **G4** AutoCollect=true，SpawnCoinForTest(Gold,500,300) 生成帧 | Collected=true、cd=0、**AppliedScale .5 / alpha .349999994**；下一 Step preCD=523.600037 → scale 1 / alpha 1；spawn 时 coin_collected cue=1 | 同 |
| **G4b** AutoCollect=true，SpawnSun(25,520,220) 生成帧 | cd=0、Player.Scale .5 / Opacity .349999994 | 同 |
| **A1** AutoCollect=true 全新 5-1，自然天空 sun 生成帧（真实 UpdateSuns 路径） | waitSteps=590；Collected=true、cd=0、Player.Scale .5 / Opacity .349999994；sun=50 | 同 |
| **A2** 同 sun 下一 Step | preCD=367.227448、scale 1 / opacity 1 | 同 |
| **A3** 一直跑到到账 | 79 步后 sun 50→75、SunCollectedCount=1、sun_collected cues=1（不重复入账） | 同 |

证据行：p800b / p1280a `run.log:376` G1、`:379` G2、`:381` G3、`:383` G4、`:385` G4b、`:543` A1、`:545` A2、`:547` A3；G1..A3 另见各自 PASS 行（探针断言 reproduces finding）。p800a/p1280a 的 G/A 观测与 p800b 相同（p800a 在改 C2 断言前已打印同样数值）。

### 3.2 根因（项目代码，HEAD 7679d3d = 10998c6 production）

- `src/Actors/SunCoin.cs:150-153`：`SunToken` 新 optional 字段 `float CollectionDistance = 0f`（注释自己写明「0 until the first collected update」）。`src/Level/LevelRuntime.Coins.cs:43-47` 的 `CoinToken.CollectionDistance = 0f` 同。
- `src/Presentation/Actors/SunSprite.cs:60-66`：`var distance = sun.Collected ? sun.CollectionDistance : visualPosition.DistanceTo(collectTarget); var scale = sun.Collected ? SunCoinRules.CollectedScaleForValue(sun.Value, distance) : Mathf.Max(0.01f, sun.Scale);`。即只要 `Collected==true`，第一个 collected update 之前的 0 被当作距离 → `clamp(0*.05,.5,1)*GetSunScale(value)`（25 → .5，15 → .25）。`CoinSprite.cs:83-89` 同：`var distance = coin.Collected ? coin.CollectionDistance : 0f;` → scale `clamp(0*.05,.5,1)`=.5，且 Diamond 的 reanim offset/scale（`:96-103`）也由该 .5 推出。
- 设置 Collected 的入口不会同步写距离：`LevelRuntime.Battle.cs:732` `CollectSunAt` 只 `sun with { Collected = true }`；`LevelRuntime.Coins.cs:524` `BeginCoinCollection` 只 `coin with { Collected = true, FadeTicks = 0 }`；`LevelRuntime.SettingsR109.cs:29-50` 的 `AutoCollectSunIfEnabled` / `AutoCollectCoinIfEnabled` 同样只设 Collected（+cue）。`CollectionDistance` 只在 `LevelRuntime.Update.cs:191-199`（UpdateSuns）与 `LevelRuntime.Coins.cs:693-695`（UpdateCoins）的 collected 移动分支里写。
- `_Process` 的调用顺序：`LevelScene.cs:2862` `AdvanceRuntime(delta)` → `:2885` `SyncSunViews` → `:2886` `SyncCoinViews`；`AdvanceRuntime`（`:3044-3054`）调 `_runtime.Advance(delta)` → `SimClock.Advance`（`src/Core/SimClock.cs:37-46`）只在累计 ≥1 tick 时执行 Step，否则返回 0。点击是在输入阶段由 `LevelScene.HandleBattleClick`（`:3899-3940` 的 `CollectTopCoinAt`）完成的；若本帧 `_Process` 的 Advance 产出 0 tick，就以 `Collected=true, CollectionDistance=0` 进入 Sync。全局 FPS 上限是用户可选项 30/60/120/240（`src/Core/PerformancePreferences.cs:12-25`），120/240 fps 时单帧 8.33/4.17 ms < 10 ms，0-tick 帧必然出现（默认 60 fps 下短帧也可）。
- Auto Collect：`Update.cs:325-327` 自然天空 sun 生成后立刻 `AutoCollectSunIfEnabled`（上一行 sun 是 `Collected:false`），生成tick后 Sync（同一 Step 的 _Process 末尾）即 `Collected=true, cd=0`；金币 `AddCoin` 后在 `Coins.cs:481` 包 `AutoCollectCoinIfEnabled` 同理。这不是「差一帧的偶发」，只要开启 Auto Collect，每次生成的天降/生产 sun、掉落/奖励金币都确定性地在生成帧掉到最小 scale、下一 tick 弹回。
- 旧版（R78 f38ca99 / R79 之前的 94e4c30）同场景不是这样：`git show HEAD~1 -- src/Presentation/Actors/SunSprite.cs` 显示旧 `distance = visualPosition.DistanceTo(collectTarget)`，生成帧对 target 距离 ~367 → scale 1，不会掉 .5；R79 把距离来源改为 0 哨兵后新引入。

### 3.3 原版同帧是什么（源码）

- `PvZ/Lawn/Coin.cpp:58` `CoinInitialize` 量 `mCollectionDistance = 0.0f`；`:69` `mScale = 1.0f`。
- `Coin::Collect()`（`:1047-1055`）只置 `mCollectX/mCollectY` 与 `mIsBeingCollected = true`，**不写 mScale**；`Coin::MouseDown`（`:1386-1396`）走 `Collect()`。
- 同帧 `Coin::Draw`（`:802-880`）先 `GetColor()`：`GetColor` 的 `(IsSun() || IsMoney()) && mIsBeingCollected` 分支（`:775-781`）用 `mCollectionDistance` → 0 得 alpha `clamp(0*.035,.35,1)=.35`；金币的 `aDrawScale = mScale`（`:862`）仍是 Collect 前的值（`:69` 初始 1；Diamond attachment 也仍用旧 mScale）。
- `Coin::Update`（`:733-752`）在 `mIsBeingCollected` 时走 `UpdateCollected()`；`UpdateCollected` 在 `:670-689` 用 pre-move aDelta 移动后才写 `mCollectionDistance`，并在 `:723-729` 才 `mScale = clamp(mCollectionDistance*.05,.5,1) * GetSunScale()`。**所以原版在点后第一帧画的是「旧 mScale（1）+ alpha .35」；项目的同帧却是「.5（或 15 值 .25）+ alpha .35」。** 原版这一帧的大缩是 R79 新造的，不是原版怪特性。
- 对 Auto Collect（J08 是用户明确的新增功能，不是原版）：原版没有可对照的自动采集；但 `USER_BUG_LEDGER` J16 明写「自动收集不得重复入账/**动画异常**」。生成帧先 .5/.35 下一 tick 弹回 1/1（G4/A1/A2）是明确的动画异常，且 R79 之前旧公式下生成帧为 1/1（旧距离大），故是本次回归。

### 3.4 严重度 / 定性 / 建议（未改码）

- 严重度 **低**（单帧；需要 0-tick 帧才在点击时出现，但 Auto Collect 开启时每次生成必现；alpha 与源 gap 帧同为 .35，主要是 scale 与由此派生的 Diamond reanim offset/scale 错）。**不是**玩法/RNG/tick 错（G1/G2 的 tick 未变、到账/计数正确），不是 wide-only（双窗同值），不是 REVIEW15-MECH-01 未修（主修 PASS）。
- 按 FIDELITY_GATES G2（逐 tick 动画/首帧）、G6（表现）、J16（Auto Collect 动画不得异常）与 §4「发现任何一处 → 打回修复」，本席报 FAIL（低）。
- 建议（未实施）：不要用 0 兼作「尚未 collected update」的哨兵。例如给 token 加 `bool HasCollectionDistance`（或 `float?`），或在 Sun/Coin token 中保留「上一个显示 scale」；sprite 在 `Collected && !HasCollectionDistance` 时：scale 用 `token.Scale`（原版未更新 mScale），alpha 用 `clamp(0*.035,.35,1)=.35`（原版 GetColor）；等第一次 collected update 写距离后才用 `CollectionDistance`。Auto Collect 若希望生成即呈「第一次 collected」状态，应在 `AutoCollect*IfEnabled` 时就把 pre-move 距离填入（或明确保持旧 scale），保证生成帧不是 clamp 下限；补双窗断言：Collect 后未 Step 的 Sync 期望 scale==token/旧 scale 且 alpha==.35；AutoCollect 生成帧 scale==1（25/`token.Scale`），不是 .5。

## 4. REVIEW16-MECH-02：10998c6 的 solution/test build 不就绪（已由 R80/7679d3d 修复）

### 4.1 独立发现（HEAD=10998c6 时）

- `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` → **exit 1**，`tests/PVZGodotZP.Core.Tests/World5M1CoreTests.cs` 5 处 `error CS0117: MathF 未包含 Clamp 的定义`：`:96,120,121,132,133`（见 work/w5-review16-mech-r141/build.log；同一命令 223 warnings）。
- `dotnet build PVZGodotZP.csproj` → exit 0（游戏本体可 build）。`dotnet test ...Core.Tests.csproj --no-build` 的 bin 里 test DLL LastWriteTime **18:36:04**，而 World5M1CoreTests.cs 文件时间 **18:48:02**、commit 时间 18:54:21 → 作者报告的「Core 1935/0」只能是早于最后测试编辑的旧二进制，不能证明提交态测试通过；连 `dotnet build PVZGodotZP.sln`（门禁 §6 的第一条）都不会过。
- 原 10998c6 的 `git show -- tests/...` 确认这 5 行是 R79 新加（`MathF.Clamp(pre * ...Factor, ...Min, 1f)`）。`MathF` 无 Clamp，应 `Math.Clamp`。

### 4.2 7679d3d 复验（已关闭）

- `git show HEAD --stat`：只 `tests/PVZGodotZP.Core.Tests/World5M1CoreTests.cs`（5 insertions / 5 deletions，全部 MathF.Clamp→Math.Clamp）；production 无改动。
- 7679d3d：`dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` → exit 0（0 error）；`dotnet test ...Core.Tests.csproj --no-build --nologo` → **1935 passed / 0 failed**（19 s）；见 work/w5-review16-mech-r141/build-7679d3d.log、core-7679d3d.log。
- 结论：REVIEW16-MECH-02 已在 7679d3d 关闭；本报告不把它计为 HEAD 的残留 FAIL。它的价值是记录「R79 当时未 fresh build/test；作者报告的 build/Core 结果不可复现」，供 lead 核对。

## 5. 本轮换的新方法 / 未证 / 残余

1. **pre-move 前帧位置对照**：不是只核「当前 token 距离」或作者 R49 的末帧锚点；为每枚 sun/coin 维护上一 tick 的 token 位置，逐样本验证 `CollectionDistance == |prevPos - target|`，并用同一 prev 从源码公式重算 `scale/alpha`。252 + 71 + 76 + 80 样本全部 0 mismatch，这是把 R79 修法真正钉在「移动前」语义上的新证据。
2. **零 tick / 生成帧边界**（本轮新 FAIL 来源）：从 `_Process` 顺序与 `SimClock.Advance` 的 0-tick 路径出发，构造「Collect 后不 Step 直接 Sync」并实测 `Advance(0.004)` 后 tick 不变；再逐一覆盖 gold/sun25/sun15、AutoCollect 的 SpawnCoinForTest/SpawnSun，以及全新 5-1 自然天空 sun 的真实 `UpdateSuns` 生成路径。之前各轮只测 Step 后的样本，从未看 `CollectionDistance=0` 的哨兵态。
3. **双窗逐字**：p800b 与 p1280a 的 S/C/A SIG 与 G1..A3 数字逐字对照（见 §2/§3）；wide 末帧 screenX==800 token；R78 display geometry 独立公式 0 mismatch。
4. **动态验证接口调用顺序**：直接走 `CollectSunAt/CollectCoinAt/SpawnCoinForTest/SpawnSun/AutoCollect` 的真实入口，不绕过 gameplay 入口伪造 `Collected=true`。
5. **FPS 可达性**：查 `PerformancePreferences` 的 120/240 可选上限与 `SimClock` 的累加器阈值，说明 zero-tick 帧不是理论构造。

残余 / 未证（不写成 PASS）：未跑 save golden、R105 --case=all、R102/R108/R113/R114/R175、R60/R80 旧呈现大探针（R79 改过它们的引用）、HD、全屏、中文、听感/波形、5-2..5-10。未做逐像素 bbox；本轮以 view/Player 数值与源函数为准（前十五轮 VISUAL 席已做截图）。p800a 的一次 C2 FAIL 是本席探针阈值写错（oldDiff 实际 12），已改正并重跑 p800b/p1280a 均 25/0；p800a 的 G/A 观测与 p800b 相同。all other findings 已列。

## 6. 复现命令 / 证据索引

~~~powershell
# 10998c6 开工基线（此 HEAD 的 test 工程 build 失败；R80 后 HEAD=7679d3d 成功）
cd D:/all/项目/PVZGodotZP
dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly   # 10998c6 exit1: 5x CS0117 MathF.Clamp
# 7679d3d 后:
dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly   # exit0
dotnet test tests/PVZGodotZP.Core.Tests/PVZGodotZP.Core.Tests.csproj --no-build --nologo  # 1935 passed / 0 failed
pwsh -NoProfile -File tools/fidelity/CoordinateGate.ps1            # PASS 202 files
pwsh -NoProfile -File tools/fidelity/LevelIdGate.ps1               # PASS 183 files
dotnet run --project tools/capabilities/CapabilityReport.csproj -- --check  # current
# headless validate-data / 1-1 selftest 见 §1 日志（隔离 APPDATA）

# 作者 R49 双窗（lead runner）
pwsh -NoProfile -File D:/all/项目/DSH工作区/work/r142-chooser-rerun.ps1 -Tag w5rev16mech_r49_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:/all/项目/DSH工作区/work/r142-chooser-rerun.ps1 -Tag w5rev16mech_r49_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild

# 本席独立 scratch（仓库外副本；src=10998c6，production 与 7679d3d 相同；仅副本 src/Dev 加 W5Review16MechProbe.cs/.tscn）
pwsh -NoProfile -File D:/all/项目/DSH工作区/work/r142-review16-mech-scratch.ps1 -Tag w5rev16mech_p800b -Locale en -Resolution 800x600 -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File D:/all/项目/DSH工作区/work/r142-review16-mech-scratch.ps1 -Tag w5rev16mech_p1280a -Locale en -Resolution 1280x720 -Wide -TimeoutSec 900 -NoBuild
~~~

- 独立探针：runs/w5rev16mech_p800b/run.log（25/0，SUMMARY :550；S :188-197、C :360-374、G/A :376-547）；runs/w5rev16mech_p1280a/run.log（25/0，同结构 :550）。首跑 p800a 见 runs/w5rev16mech_p800a/run.log（24/1 仅探针 C2 阈值）。
- 作者 R49：runs/w5rev16mech_r49_800/run.log、runs/w5rev16mech_r49_1280/run.log（R78 SUN :1383-1384、COIN :1390-1391、SUMMARY :1392；wide window :15）。
- 基线日志：work/w5-review16-mech-r141/{build.log,main-build.log,test-build.log,core-build.log,build-7679d3d.log,core-7679d3d.log,coordinate-gate.log,levelid-gate.log,capability-check.log,validate-data.log,selftest-1-1.log,scratch-build.log,scratch-build2.log}。
- 独立探针源码（仓库外）：work/w5-review16-mech-r141/scratchproj/src/Dev/W5Review16MechProbe.cs、.tscn；runner work/r142-review16-mech-scratch.ps1。
- 关键源码：src/Actors/SunCoin.cs:127-153；src/Level/LevelRuntime.Coins.cs:21-47, 675-700（693-695 字段写）, 520-535, 546-561；src/Level/LevelRuntime.Update.cs:159-200（191-199）, 325-327；src/Presentation/Actors/SunSprite.cs:54-72；CoinSprite.cs:77-109；src/Level/LevelRuntime.Battle.cs:724-740；src/Level/LevelRuntime.SettingsR109.cs:29-50；src/Level/LevelScene.cs:2862, 2885-2886, 3044-3054, 3182-3227, 3258-3311, 3899-3940；src/Core/SimClock.cs:29-60；src/Core/PerformancePreferences.cs:12-25；tests/PVZGodotZP.Core.Tests/World5M1CoreTests.cs:85-141（10998c6 的 96/120/121/132/133）；docs/W5_M1_R78.md、W5_M1_R79.md。
- 原版：PvZ/Lawn/Coin.cpp:53-69（:58 mCollectionDistance=0、:69 mScale=1）、:484-606（UpdateFall；:594-605 FROM_PLANT 成长）、:608-731（UpdateCollected；:670-689 先动后设 mCollectionDistance、:723-729 mScale）、:733-752（Update 分派）、:775-790（GetColor）、:802-880（Draw 用 mScale）、:1047-1055（Collect 只设 mIsBeingCollected/mCollectX/Y）、:1386-1396（MouseDown→Collect）、:1295-1298（GetSunScale）；SexyAppBase.cpp:2211-2272（更新/绘制循环，仅作可达性背景）。

## 7. 最终判定

**第十六轮机制 / 音频席：FAIL。** 本轮对 R79「collected sun/coin scale-alpha 用 pre-move CollectionDistance」的主修做了独立双窗全飞行逐 tick 复验（Sun 252 + value15 80、Gold 71、Diamond 76 样本，pre/formula/geometry mismatch 全 0；Gold 末帧 .601004839/.420703381，wide 与 800 同，R78 显示几何与全链 RNG/到账/音频 cue 均 PASS）——REVIEW15-MECH-01 已关闭，R79 主修可接受。但 R79 引入的 **REVIEW16-MECH-01**（`CollectionDistance=0` 默认值在「Collected 但尚未 collected update」帧被当作真实距离：点后 0-tick 帧 1→.5→1 / value15 .5→.25→.5；Auto Collect 生成帧必现 .5/.35→1/1）是新的低严重度 G2/G6/J16 回归，在终判 HEAD=7679d3d 仍存在；按门禁「发现任何一处 → 打回修复」本席不能给全绿。`REVIEW16-MECH-02`（10998c6 的 tests MathF.Clamp 编译失败）已由 lead 的 7679d3d（R80）修复并本席复验通过，不再阻 HEAD。请 lead 安排 R81 修 MECH-01（未改码），并在修复后重跑三审。
