# W5 M1 第十七轮独立验证 — 机制 / 音频（R141）

> 独立只读验证代理：fresh `w5-review17-mech`（未参与 R49–R81 制作，也未参与前十六轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review17`。
> 项目：`D:/all/项目/PVZGodotZP`。开工 `git status --short` 为空；审定 HEAD=`9c01b595ac3a6467598b870f7e1d182988c86c86`（R81：HasCollectionDistance 首帧修复）。本席**未改 production/test、未 commit**；仓库内只新增本文档（收尾时另见他席未跟踪的 `docs/INDEPENDENT_W5_M1_REVIEW17_DATA_R141.md`，不是本席产出）。
> 原版对照：`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src/Lawn/Coin.cpp`（下称 PvZ）。已读 FIDELITY_GATES 全文；USER_BUG_LEDGER §1、§6 V0–V9、J08/J16 等；WORLD5_SCOPE §0–§2 摘要/相关条；W5_M1_R49..R81 各报告要点、R79/R81 全文；前 16 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..16}_{MECH,VISUAL,DATA}_R141.md` 各卷结论 / FAIL / 复核项（MECH 全部结论扫读；第 15/16 轮 MECH 全文）。
> 环境：Windows 真窗（非 headless）、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、en、800×600 与 1280×720 `-Wide`（可见 1066×600，rootX=133）、HD=false、非全屏。runner：`work/r142-chooser-rerun.ps1`（作者 R49）；本席仓库外 scratch runner `work/r142-review17-mech-scratch.ps1`、旧探针 runner `work/r142-review17-mech-extra.ps1`；scratch 在 `work/w5-review17-mech-r141/scratchproj`（HEAD 全量复制，仅副本 src/Dev 加 `W5Review17MechProbe.cs/.tscn`）。

## 0. 结论（先给 lead）

**FAIL（第十七轮机制 / 音频席，低严重度，且只在旧探针/门禁层，不是 production 玩法缺陷）。**

R81 对 REVIEW16-MECH-01 / VIS-01 / DATA-01 同一根因的主修经本席独立双窗逐 tick 复验**成立（PASS）**：`HasCollectionDistance` 显式区分「Collected 但尚未跑第一次 collected Update」的 gap 帧后，零 tick 点击帧与 AutoCollect 生成帧都保持旧 mScale（含半成长的生产阳光 .5、生产阳光生成 .4），alpha .35，下一 Step 才 `Has=true` 并按 pre-move `CollectionDistance` 走源公式；全飞行 252 sun / 80 sun15 / 71 gold / 76 diamond 样本 `hasFalse=0、preMismatch=0、formulaMismatch=0、geomMismatch=0`，800 与 1280-Wide 的逐帧序列 hash 逐字相同；R49 双窗各 117/0，R74 旧像素 oracle 恢复到 262/262，R105 51/0，R60 71/0；build、Core 1935/0、静态门禁、validate、selftest 全过。

**但本席 fresh 重跑既有旧探针 `R80CoinRenderProbe`（800×600）从 R79 后的 47/0 变成 45/2（exit1）→ 新 FAIL `REVIEW17-MECH-01`（低；G7 门禁/旧 oracle，R81 引入；test-only 更新即可）。** 根因是 R81 给 token 加了 `HasCollectionDistance` 默认 false 的新契约，却没有同步 R80 探针里两处「把 Collected 但 Has=false 的 gap 帧也当成 pre-move 公式」的夹具/断言（`R80CoinRenderProbe.cs:386-390` 的实时飞行公式断言、`:430-435` 的 `ProbeToken` 手建 collected token 未置 `HasCollectionDistance=true`）。`R81 §5` 自己也写明 R60/R80 未重跑。按 FIDELITY_GATES §4「发现任何一处 → 打回修复」与 G7（旧探针不能回归），本席不能给全绿；但**我未发现任何新的 production/玩法/RNG/tick/音频调用点问题**，REVIEW16-MECH-01（含 VIS-01/DATA-01 同根）按本席机制实测视为已关闭。

| 项 | 本轮实测 | 判定 |
| --- | --- | --- |
| sln build (HEAD 9c01b59) | exit0；0 warning / 0 error | PASS |
| Core tests | **1935 passed / 0 failed**（14 s） | PASS |
| CoordinateGate / LevelIdGate / capability --check | PASS 202 files / PASS 183 files / capability report is current | PASS |
| headless --validate-data / 1-1 selftest | levels=50 ... crossIssues=0；passes=239 failures=0 | PASS |
| 作者 R49 800×600 / 1280×720-Wide | 各 **117 pass / 0 fail**；R81 4 条 gap 断言 PASS | PASS |
| 本席独立 W5Review17MechProbe 800×600（p800c） | **29 pass / 0 fail**（exit0） | PASS |
| 同独立探针 1280×720-Wide（p1280b） | **29 pass / 0 fail**（exit0）；逐帧 hash 与 800 同 | PASS |
| 旧 R74PunctZProbe --case=all 800 | **262 checks / 262 pass / 0 fail**（R79 时曾 260/1） | PASS（REVIEW16-VIS-01 像素 oracle 闭环） |
| 旧 R105LimbCoordsProbe --case=all 800 | **51 checks / 0 fail** | PASS |
| 旧 R60SunCardProbe 800 | **71 checks / 0 fail** | PASS（R60 不受 Has 门影响） |
| 旧 R80CoinRenderProbe 800 | **47 checks / 45 pass / 2 fail**（R79 后为 47/0） | **FAIL（新 REVIEW17-MECH-01，test-only oracle）** |

**判定：FAIL（低，仅 G7 旧探针）；R81 主修（REVIEW16-MECH-01 根因）机制/音频侧 PASS。** 若 lead 把 R80CoinRenderProbe 正式退役并另有替代 oracle，则本席的 production 面结论为全绿；但在未同步/未退役前，按门禁字面必须打回 test-only 修复并重跑三席。

## 1. 本轮 fresh 基线（本席自己跑，非转述）

| 检查 | 本轮实测 | 证据（`D:/all/项目/DSH工作区/`） |
| --- | --- | --- |
| 开工 / 终判 HEAD、状态 | `9c01b595ac3a6467598b870f7e1d182988c86c86`；开工 status 空；终判时仅他席 DATA 报告未跟踪 | 本会话命令 |
| `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` | **exit0**，0 warning / 0 error | `work/w5-review17-mech-r141/build-sln.log` |
| `dotnet test tests/PVZGodotZP.Core.Tests/... --no-build --nologo` | **1935 passed / 0 failed / 0 skipped** | `work/w5-review17-mech-r141/core-test.log` |
| `tools/fidelity/CoordinateGate.ps1` / `LevelIdGate.ps1` | **PASS 202 files** / **PASS 183 files**，exit0 | `work/w5-review17-mech-r141/coordinate-gate.log`、`levelid-gate.log` |
| `CapabilityReport --check` | exit0，`capability report is current` | `work/w5-review17-mech-r141/capability-check.log` |
| `godot --headless --path . -- --validate-data`（隔离） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 ... crossIssues=0` | `work/w5-review17-mech-r141/validate-data.log` |
| `godot --headless -- ... --level=1-1 --selftest --mute`（隔离） | exit0；`LEVEL SELFTEST done passes=239 failures=0` | `work/w5-review17-mech-r141/selftest-1-1.log` |
| scratch（HEAD 全量副本 + 本席探针）`dotnet build PVZGodotZP.csproj -c Debug` | exit0，0 error（146 warnings，scratch 探针附加） | `work/w5-review17-mech-r141/scratch-build.log` |
| 作者 R49 800×600（runner -NoBuild） | exit0；**117 pass / 0 fail**；SUN/COIN anchors 与 R81 gap 值见 §3 | `runs/w5rev17mech_r49_800/run.log`（SUMMARY :1400；R81 :1382/1392/1394-1399） |
| 作者 R49 1280×720 `-Wide -NoBuild` | exit0；**117 pass / 0 fail**；同值，wide parentOffset −133 | `runs/w5rev17mech_r49_1280/run.log`（SUMMARY :1400） |
| **本席独立探针** W5Review17MechProbe 800×600（最终 p800c） | exit0；**29 pass / 0 fail** | `runs/w5rev17mech_p800c/run.log`（SUMMARY :564） |
| 同独立探针 1280×720-Wide（最终 p1280b） | exit0；**29 pass / 0 fail** | `runs/w5rev17mech_p1280b/run.log`（SUMMARY :564） |
| 旧探针 R74PunctZProbe --case=all 800 | exit0；**262 checks / 262 pass / 0 fail** | `work/w5-review17-mech-r141/runs/w5rev17mech_r74_800.log` |
| 旧探针 R105LimbCoordsProbe --case=all 800 | exit0；**51 checks / 0 fail** | `work/w5-review17-mech-r141/runs/w5rev17mech_r105_800.log` |
| 旧探针 R60SunCardProbe 800 | exit0；**71 checks / 0 fail / 0 skipped** | `work/w5-review17-mech-r141/runs/w5rev17mech_r60_800.log` |
| 旧探针 R80CoinRenderProbe 800 | **exit1；47 checks / 45 pass / 2 fail** | `work/w5-review17-mech-r141/runs/w5rev17mech_r80_800.log`（FAIL :192、:231；OBS :166、:230；SUMMARY :233） |

**未完成 / 未计 PASS**：save golden 30/0、R49 --case=all 之外的 R102/R108/R113/R114/R175 等整批旧回归、HD/全屏/中文、听感/波形、120/240fps 整帧长跑、5-2..5-10、存档/继续；本席不用历史或他席结果冒充 PASS。

## 2. R81 代码 / 原版对照（只读）

### 2.1 R81 改动（9c01b59 对 a94e252，9 files / +196 −9）

- `src/Actors/SunCoin.cs:150-157`：`SunToken` 末尾新增 optional `bool HasCollectionDistance = false`（在 `CollectionDistance` 后）。
- `src/Level/LevelRuntime.Coins.cs:45-50`：`CoinToken` 同字段；`:698` 在 collected 移动分支的同一 `with` 里写 `CollectionDistance = distance, HasCollectionDistance = true`。
- `src/Level/LevelRuntime.Update.cs:194-200`：`UpdateSuns` collected 分支同一 `with` 写 `CollectionDistance` 与 `HasCollectionDistance = true`。
- `src/Presentation/Actors/SunSprite.cs:60-70`：`hasDistance = sun.Collected && sun.HasCollectionDistance`；`Collected && !hasDistance` 时 distance=0（alpha→.35），scale=`Mathf.Max(.01f, sun.Scale)`（旧 mScale）；仅在 `hasDistance` 时用 `CollectedScaleForValue(value, CollectionDistance)`。
- `src/Presentation/Actors/CoinSprite.cs:83-94`：同构；gap 时 `AppliedScale = MathF.Max(.01f, coin.Scale)`，alpha 用 distance=0→.35；`hasDistance` 后走 `clamp(CD*.05,.5,1)`。
- `src/Dev/R49W5M1Probe.cs` 加 6 条 R81 断言/窗；`tests/PVZGodotZP.Core.Tests/World5M1CoreTests.cs:83-85` 加 `Assert.False(default(SunToken).HasCollectionDistance)`；`docs/W5_M1_R79.md`、`docs/W5_M1_R81.md` 文档。**R80CoinRenderProbe 未在 diff 内。**
- R81 未改任何 `Audio.PlayCue/PlaySfx/PlayMusic` 调用点（diff 中无 audio 文件/调用点），本轮 cues 实测见 §3.3。

### 2.2 原版语义（PvZ `Lawn/Coin.cpp`）

- `:58` `CoinInitialize` 置 `mCollectionDistance = 0.0f`；`:69` `mScale = 1.0f`。`:1047-1055` `Coin::Collect()` 只置 `mCollectX/mCollectY/mIsBeingCollected=true`，**不写 mScale/mCollectionDistance**。
- `UpdateCollected` `:670-689` 先移动再 `mCollectionDistance = sqrt(aDeltaX²+aDeltaY²)`（用移动前 delta）；`:728-729` 才 `mScale = clamp(mCollectionDistance*.05,.5,1)*GetSunScale()`。
- `GetColor` `:775-781`：`(IsSun()||IsMoney()) && mIsBeingCollected` → alpha=`clamp(mCollectionDistance*.035,.35,1)`；尚未更新时 mCollectionDistance=0 → **alpha .35，mScale 仍是 Collect 前值**。
- `TryAutoCollectAfterLevelAward` `:1024-1042` 先 `PlayCollectSound()` 再 `Collect()`（源本来就有通关后自动收集路径；用户全局 AutoCollect 复用了同一 Collect 语义）。

→ R81 的 `Has=false → scale=旧 token.Scale、alpha=.35` 与源 gap 帧一致（25 值旧 1、15 值旧 .5、半成长生产阳光旧 .50000006、生成即自动收的生产阳光旧 .4）；`Has=true → pre-move CD 公式` 与源 UpdateCollected 一致。**R81 主修方向/实现本席认为正确。**

## 3. 本席独立探针（W5Review17MechProbe，仓库外 scratch）实测

探针只走真实入口：`LevelScene` 5-1 真窗 → `ReachBattle` → 真实 `CollectSunAt/CollectCoinAt/SpawnSun/SpawnCoinForTest/SpawnProducedSun` → 真实 `SyncSunViews/SyncCoinViews`（反射调用）读真实 `SunSprite.Player.Scale.X/Opacity`、`CoinSprite.AppliedScale/AppliedAlpha`/`Player`。期望值**不读生产 `CollectionDistance` 自证**：逐 tick 维护**上一 tick token 位置**独立算 pre-move 距离，并与 token 新字段 `HasCollectionDistance`、`CollectionDistance`、sprite 值逐样本比较；wide 进度按 R78 公式 `clamp((startDistance−rd)/(startDistance−arrive),0,1)` 用 `_sunWideFlightStartDistance`/`_coinWideFlightStartDistance` 独立复算。

### 3.1 全飞行 pre-move + Has 逐样本（PASS）

| 场景 | 样本 | hasFalse | preMismatch | formulaMismatch | geom/child | seqHash（800 = wide 逐字） | 末帧锚 |
| --- | ---: | ---: | ---: | ---: | ---: | --- | --- |
| 5-1 自然天空 Sun×3（真实点击） | 252 | 0 | 0 | 0 | 0 | `6CA1EF89B13DBA5C` | 3 枚末可见 pre=8.16901684 / 8.33036137 / 8.2178154；post=7.78001785 / 7.93367815 / 7.82648945；scale .5 alpha .349999994；wide viewX −80.2459869 / −80.0819702 / −80.1832428，p=1 |
| value-15 Sun（SpawnSun→CollectSunAt） | 80 | 0 | 0 | 0 | — | — | pre=8.3388567 post=7.94176769；末 scale .25 alpha .349999994；Sun 125→140 |
| Gold（SpawnCoinForTest→CollectCoinAt） | 71 | 0 | 0 | 0 | 0 | `7C4DB27E0138A031` | preCD=12.0200968 postRd=11.4476995；**AppliedScale .601004839 / AppliedAlpha .420703381**；旧 post 公式 .572385013/.400669485；wide parentOffsetX=−133、dd 11.4476976；800 parentOffset 0 |
| Diamond（同路径） | 76 | 0 | 0 | 0 | 0 | `93567DA0F09C785D` | preCD=12.0732307 postRd=11.4983072；scale .603661537 alpha .422563076；child 每样本 pos=coin+15−18s/+17−13s、child scale/alpha==parent；wide p=1 |

- S 摘要（p800c :189 / p1280b :189）：`collected=3 lat=[80,85,90] expected=[80,85,90] totalSteps=1961 samples=252 minScale=.5 minAlpha=.349999994 preMismatch=0 formulaMismatch=0 hasFalse=0 geomMismatch=0 preGreaterCount=252`；两窗唯一差是 `wide=0/1 shift=0/133`。
- C 摘要（两窗 :360 / :371）：Gold `samples=71 preMismatch=0 formulaMismatch=0 geomMismatch=0 hasFalse=0 preGreater=71`；Diamond `samples=76 ... childMismatch=0 hasFalse=0`。
- 到账/链：S 末 `sun=125 sunCol=3`；Gold wallet 0→5、coins 0→5、levelCoins 0→1、cue 1；Diamond wallet 5→105、coins 5→105、levelCoins 不变、diamonds 0→1、chimes 2。C1/C5 非采集视图：offset 0、scale==token.Scale、alpha 1、Gold usesDollarFace=true、Diamond reanimVisible=true。
- SIG 两窗逐字同：S `tick=3050 bt=1962 tl=10880 phase=Battle sun=125 sunCol=3 sky=3 wave=1 plants=0 wallet=0 coins=0 levelCoins=0 diamonds=0 rng=17669071389286414005 alive=26`；C `tick=1238 bt=150 tl=10880 ... wallet=105 coins=105 levelCoins=1 diamonds=1 rng=17668976831286387859 alive=25`（p800c :196/:374；p1280b 同行）。

### 3.2 gap 帧（Collected 但尚未首次 collected Update）双窗逐字同（PASS）

| case | 触发 | gap 实测（800 与 wide 同值） | 下一真实 Step |
| --- | --- | --- | --- |
| G1 Gold 点击 | SpawnCoinForTest(Gold,400,300)→CollectCoinAt→`Advance(0.004)`（tick **1238→1238**）→Sync | Collected=true, **Has=false, CD=0**；prior 1 → **AppliedScale 1**、alpha **.349999994** | Has=true；CD=**440.405487**==独立 prev 距离；scale 1 alpha 1 |
| G2 Sun25 点击 | SpawnSun(25,400,200)→CollectSunAt→Advance(.004)（**1239→1239**）→Sync | Has=false CD=0；Player.Scale **1**（旧 .5 回归已闭）、Opacity **.349999994** | Has=true；CD=**393.605133**；scale 1 alpha 1 |
| G3 Sun15 点击 | 同上 | prior .5 → gap **.5**（旧 .25 回归已闭）、alpha .35 | Has=true；after .5；CD 393.605133 |
| **G3b 生产阳光半成长** | SpawnProducedSun(25,300,250,…,startScale .4)，5 Steps 后 token.Scale=**0.50000006**→点击→gap | Has=false CD=0；**gap scale=.50000006**（=旧 token.Scale，非 1、非 clamp 地板）、alpha .35 | Has=true；CD=337.374878；scale 1（pre-move 公式） |
| G4 AutoCollect Gold | AutoCollect=true；SpawnCoinForTest(Gold,500,300) | Collected=true **Has=false CD=0**；**1/.349999994**（旧 .5/.35 回归已闭）；token.Scale=1 | Has=true；CD=523.600037；scale 1 alpha 1；`coin_collected` cue=1；wallet 110→115、coins 110→115、levelCoins 2→3 **只一次 +5** |
| G4b AutoCollect Sun25 | AutoCollect=true；SpawnSun(25,520,220) | Has=false CD=0；**1/.349999994**；token.Scale=1 | Has=true；CD=511.590668；scale 1 alpha 1；`sun_collected` cue=1；sun 1000065→1000090（+25 一次）、SunCollectedCount 3→4 |
| **G4c AutoCollect 生产阳光生成** | AutoCollect=true；SpawnProducedSun(25,300,250,0,0,500,.4) | tokenScale=**.400000006**；gap **.400000006/.349999994**（不是 1、不是 .5） | Has=true；CD=336.786285；scale 1（公式）；cue=1；sun +25 一次 |
| G4d AutoCollect Diamond | AutoCollect=true；SpawnCoinForTest(Diamond,460,320) | Has=false CD=0；scale 1 alpha .35 | Has=true；CD=478.377472；scale 1 alpha 1；chime=2 |
| **A1 全新 5-1 自然天空 Sun（AutoCollect ON，真实 UpdateSuns 生成）** | 新 Boot；waitSteps=590；Sync | `Collected=True hasAtSpawn=False cd=0 tokenScale=1`；Player.Scale **1**、Opacity **.349999994**；sun=50；cue=1 | Has=true；CD=**367.227448**；scale 1 alpha 1 |
| A3 同 sun 全飞行到账 | 再 79 Steps | — | **sun 50→75**、SunCollectedCount=1、`sun_collected` **cuesAfter=1**（到账不再播、不重复入账） |

- 证据行：p800c/p1280b `:376-377` G1；`:379-380` G2；`:381-382` G3；`:384-385` G3b；`:392-393` G4；`:394-395` G4b；`:397-398` G4c；`:399-400` G4d；`:557-561` A1/A2/A3。
- A SIG 两窗同：`tick=1759 bt=671 tl=10880 phase=Battle sun=75 sunCol=1 sky=1 wave=0 plants=0 wallet=115 coins=0 levelCoins=0 diamonds=0 rng=17668985627379413547 alive=25`（p800c :563）。
- 结论：R81 在**所有**被测 gap 入口（手动 0-tick 点击、SpawnSun/SpawnCoinForTest 生成即 AutoCollect、真实天空 Sun 生成即 AutoCollect、半成长/生成 .4 生产阳光）都保持旧 mScale 并 alpha .35；下一 Step 全部 `Has=true` + pre-move 公式。**REVIEW16-MECH-01 根因已关闭。**

### 3.3 音频（本轮本席实测，未见新 FAIL）

- S：真实 3 次点击恰 3 个 `sun_collected`。Gold：1 个 `coin_collected`。Diamond：2 个 `sfx:chime.ogg`（AddCoin 的 launch + 点击 collect）。
- AutoCollect：Gold `coin_collected` 1（生成时）且到账不再多播；Sun25 1；生产阳光 1；Diamond 2（chime），到账无新增。自然天空 Sun AutoCollect：生成帧 cue=1，A3 到账后 cuesAfter 仍=1。
- 无重复入账：G4 +5 一次；G4b/G4c 各 +25 一次；A3 50→75 一次。R81 diff 无音频调用点变更。**未做听感/波形/音量/限流**（列残余）。

## 4. 新 FAIL — REVIEW17-MECH-01：R81 未同步 R80CoinRenderProbe，旧 oracle 由 47/0 → 45/2

### 4.1 复现（本席 fresh；HEAD 9c01b59 的仓库外 HEAD 副本 scratch 构建后运行）

`work/r142-review17-mech-extra.ps1 -Tag w5rev17mech_r80_800 -Scene res://src/Dev/R80CoinRenderProbe.tscn` → exit1，`R80 SUMMARY checks=47 pass=45 fail=2`，日志 `work/w5-review17-mech-r141/runs/w5rev17mech_r80_800.log`。上一轮（7679d3d）该探针为 47/0（REVIEW16 VISUAL §0）。

### 4.2 两条失败与根因（代码 `src/Dev/R80CoinRenderProbe.cs`，R81 未改它）

1. **实时飞行公式断言（log :192 FAIL，:166 OBS）**：`R80CoinRenderProbe.cs:376-392` 的 `TestRuntimeCollection` 对**任何** `c.Collected` 的可见帧都用 `dist=c.CollectionDistance` 算 expScale/expAlpha。点击后 `Frames(2)` 内 `_Process` 的 `SyncCoinViews` 有 0-tick gap 帧：R81 后该帧 `Collected=true,Has=false,CD=0` → sprite 按源 gap 保持 **scale 1/alpha .35**；探针却仍算 `CoinScaleAt(0)=.5` → 报 `dist=0.0000 viewScale=1.00000 expScale=0.50000 viewAlpha=0.35000 expAlpha=0.35000`（tick=0）。这是探针期望值没带 `HasCollectionDistance` 条件，不是 sprite 错。
2. **collected overlay 手建 token（log :231 FAIL，:230 OBS）**：`R80CoinRenderProbe.cs:544-558` 的 `ProbeToken(...collected:true)` 在 `:430-435` 只填 `CollectionDistance`（39,542→target 39,558 = 16），**未填 `HasCollectionDistance=true`**。R81 后 `CoinSprite.Apply` 视 `hasDistance=false` → `AppliedScale=coin.Scale=1.000`、`AppliedAlpha=.350`，而探针仍期望 `.8/.56`（旧 .8 来自 clamp(16*.05)）。第 2 条像素 bbox 检查（:232）因用实际 `s` 预测仍 PASS，只有数值断言 FAIL。

### 4.3 定性与建议（未改码）

- 严重度 **低**；**不是 production/玩法/RNG/tick/音频缺陷**，只是 R81 新 token 契约漏更 test oracle。按 G7「旧探针不能回归」与 §4「发现任何一处 → 打回修复」计 **FAIL（低）**。
- 修复仅需 test-only：① `R80CoinRenderProbe.ProbeToken` 在 `collected` 时置 `HasCollectionDistance: true`（否则它构造的是 R81 的 gap 态，应期望旧 scale）；② `TestRuntimeCollection` 的公式期望按 `c.HasCollectionDistance` 分支：gap 帧期望旧 `c.Scale`/alpha .35，或用 `if (!c.HasCollectionDistance) { ... }` 跳过公式断言但仍保留截图。或由 lead 明确退役该探针，用其它 pixel oracle 替代。
- 同批旧探针其余仍绿：R74 262/0（REVIEW16-VIS-01 的 after-click 像素 oracle 已被 R81 修回；R79 时 260/1）、R105 51/0、R60 71/0。R60 的 collected flight 循环在 `Step` 之后才读 `CollectionDistance`，所以不受 Has 门影响；R60 的 standing token `Apply` 是 `Collected=false`，也未受影响。

## 5. 探针自纠（不计产品 FAIL，留痕）

1. 首跑 w5rev17mech_p800（未入最终结论）：26 pass / 3 fail，全在 G4/G4b/G4c 的次帧断言。原因是本席探针把 `CoinSprite`/`SunSprite` 引用存到等待整段飞行结束后才读 `AppliedScale/AppliedAlpha`，读到的是**末可见帧** .6115/.428 与 .5/.35 而非第一 Step 后的 1/1；且未先 flush G1 的飞行金币，G4 到账 delta 被 G1 的 +5 污染成 10。已改为在首 Step+Sync 后立刻快照数值并在 G4 前 flush 所有手動 gap 飞行；之后 p800b 29/0。非产品问题。
2. 首跑 w5rev17mech_p1280（未入最终结论）：26 pass / 3 fail，全在 S6/C2/C6 的 geomMismatch=12/4/4。原因是本席最初用了自创启发式阈值（`rd>=arrive && p<0.15` 等）而非 R78 真公式，误伤 wide 早段 p≈0 的样本。改为用 `_sunWideFlightStartDistance`/`_coinWideFlightStartDistance` 与 `CollectedPresentationProgress` 同式独立复算 p 后 p1280b 29/0。非产品问题。
3. 最终权威跑：p800c（800×600）、p1280b（1280×720-Wide），各 29/0；源码此后未再改。p800a/p800b/w5rev17mech_p1280 旧日志仅留作上述自纠证据。

## 6. 本轮换的新方法 / 新角度（gate §0.6）

1. **逐样本 Has + pre-move 独立重算 + 双窗逐帧序列 hash**：不是只看末帧或 R49 结果；每 tick 用上一 token 位置独立算 pre 距离，验 `HasCollectionDistance` 与 `CollectionDistance`、scale/alpha 四项；S/Gold/Diamond 的序列 hash 800 与 wide 逐字相同（`6CA1EF89B13DBA5C` / `7C4DB27E0138A031` / `93567DA0F09C785D`）。
2. **半成长生产阳光 gap**（G3b：旧 mScale=.50000006）与 **生成即 AutoCollect 生产阳光**（G4c：旧 mScale=.4）：证明 R81 的“保持旧 mScale”是取 token.Scale 的真实部分值，不是碰巧落在 1 或 clamp 地板 .5；这是 R49 没有的用例。
3. **真实自然天空阳光 + AutoCollect 全链**（A1–A3：新 Boot→真实 UpdateSuns→生成帧→全飞行→到账）：补了 R81 自述未做的 fresh natural 首帧；生成帧 1/.35，下一 tick Has/CD 367.227448，到账 +25 且 cue 仍 1。
4. **R81 后 fresh 重跑既有旧探针 R60/R74/R80/R105**：R74 像素 oracle 从 260/1 恢复 262/0（闭环 REVIEW16-VIS-01），同时抓到 R80 因新 Has 字段契约未同步而 45/2 的新门禁回归 REVIEW17-MECH-01（R81 自述未跑）。
5. **default token 记录断言**：`default(SunToken/CoinToken).HasCollectionDistance == false` 且 `CollectionDistance==0`；全飞行的全部显示 collected 样本 `hasFalse=0`。
6. **宽屏几何独立式**：用 R78 的 normalized progress 独立式验 `viewX==tokenX−133*p`（p 由 startDistance 推得），pMismatch=0；不是只对末帧。

## 7. 复现命令 / 证据索引

~~~powershell
# 基线（主仓 HEAD 9c01b59；本席实际运行）
cd D:/all/项目/PVZGodotZP
dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly       # exit0, 0 warning/0 error
dotnet test tests/PVZGodotZP.Core.Tests/PVZGodotZP.Core.Tests.csproj --no-build --nologo   # 1935 passed / 0 failed
pwsh -NoProfile -File tools/fidelity/CoordinateGate.ps1             # PASS 202 files
pwsh -NoProfile -File tools/fidelity/LevelIdGate.ps1                # PASS 183 files
dotnet run --project tools/capabilities/CapabilityReport.csproj -- --check   # current
# headless validate-data / 1-1 selftest 见 §1（隔离 APPDATA）

# 作者 R49 双窗（主仓，已 build）
pwsh -NoProfile -File D:/all/项目/DSH工作区/work/r142-chooser-rerun.ps1 -Tag w5rev17mech_r49_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:/all/项目/DSH工作区/work/r142-chooser-rerun.ps1 -Tag w5rev17mech_r49_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild

# 本席独立 scratch（仓库外 HEAD 副本 src/Dev 加 W5Review17MechProbe.cs/.tscn）
pwsh -NoProfile -File D:/all/项目/DSH工作区/work/r142-review17-mech-scratch.ps1 -Tag w5rev17mech_p800c -Locale en -Resolution 800x600 -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File D:/all/项目/DSH工作区/work/r142-review17-mech-scratch.ps1 -Tag w5rev17mech_p1280b -Locale en -Resolution 1280x720 -Wide -TimeoutSec 900 -NoBuild

# 旧探针 fresh（scratch 构建后）
pwsh -NoProfile -File D:/all/项目/DSH工作区/work/r142-review17-mech-extra.ps1 -Tag w5rev17mech_r74_800 -Scene res://src/Dev/R74PunctZProbe.tscn -Extra '--case=all' -TimeoutSec 600
pwsh -NoProfile -File D:/all/项目/DSH工作区/work/r142-review17-mech-extra.ps1 -Tag w5rev17mech_r80_800 -Scene res://src/Dev/R80CoinRenderProbe.tscn -TimeoutSec 600   # exit1: 45/2
~~~

- 最终独立日志：`D:/all/项目/DSH工作区/runs/w5rev17mech_p800c/run.log`（29/0，SUMMARY :564；S :189-197、C :360-374、G :376-400、A :557-563）；`runs/w5rev17mech_p1280b/run.log`（同结构，SUMMARY :564）。旧失败留痕：`runs/w5rev17mech_p800/run.log`（26/3 探针自纠）、`runs/w5rev17mech_p800b/run.log`（29/0）、`runs/w5rev17mech_p1280/run.log`（26/3 探针自纠）。
- 作者 R49：`runs/w5rev17mech_r49_800/run.log`、`runs/w5rev17mech_r49_1280/run.log`（各 117/0；R81 四条 PASS :1394/1397/1398/1399；800 的 full-flight PASS :1382/:1392；SUN/COIN :1384/:1391）。
- 旧探针：`work/w5-review17-mech-r141/runs/w5rev17mech_r74_800.log`（262/0）、`w5rev17mech_r105_800.log`（51/0）、`w5rev17mech_r60_800.log`（71/0）、`w5rev17mech_r80_800.log`（45/2，FAIL :192/:231）。
- 基线：`work/w5-review17-mech-r141/{build-sln,core-test,coordinate-gate,levelid-gate,capability-check,validate-data,selftest-1-1,scratch-build}.log`。
- 本席探针源码（仓库外）：`work/w5-review17-mech-r141/scratchproj/src/Dev/W5Review17MechProbe.cs`、`.tscn`；runner：`work/r142-review17-mech-scratch.ps1`、`work/r142-review17-mech-extra.ps1`。
- 关键源码：`src/Actors/SunCoin.cs:150-157`；`src/Level/LevelRuntime.Coins.cs:45-50,698`；`src/Level/LevelRuntime.Update.cs:194-200`；`src/Presentation/Actors/SunSprite.cs:60-70`；`CoinSprite.cs:83-94`；`src/Level/LevelRuntime.SettingsR109.cs:29-50`；`src/Dev/R80CoinRenderProbe.cs:376-392,430-435,544-558`；PvZ `Lawn/Coin.cpp:58,69,670-689,728-729,775-781,1024-1042,1047-1055`。

## 8. 最终判定

**第十七轮机制 / 音频席：FAIL（低，仅 G7 旧探针门禁）— 新 FAIL 只有 `REVIEW17-MECH-01`（R80CoinRenderProbe 45/2，test-only oracle 未随 HasCollectionDistance 契约同步）。**

R81 主修（HasCollectionDistance 门控）经本席独立双窗全飞行 + 0-tick 点击 + AutoCollect 生成帧 + 半成长/生成即收生产阳光 + 自然天空阳光真实路径复验 **PASS**；REVIEW16-MECH-01 的 scale 单帧缩半/弹回根因在本席机制实测中**已关闭**（含 REVIEW16-VIS-01 的 R74 像素 oracle 恢复 262/0）。未见新的 production 缺陷、RNG/tick 偏移或音频调用点回归。请 lead 安排 test-only 更新 R80CoinRenderProbe（或在门禁中正式退役并替代）后，按 §4 重新 fresh 跑三席；正式全绿前本席不能签 PASS。
