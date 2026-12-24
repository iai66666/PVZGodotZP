# W5-M1 第十六轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：fresh `w5-review16-data`（第十六轮独立只读；未参与 R49–R79 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review16`。
> 项目：`D:\all\项目\PVZGodotZP`；最终 HEAD=`7679d3da8ddab82b17ee2f72e4e0c97d88b4a017`（7679d3d）。
> 环境：Windows 真窗（非 headless）、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、en、800×600 与 1280×720 `-Wide`（可见 1066×600，rootX=133）、无 HD、非全屏、auto_collect=false（自动收集专项另行临时打开）。
> 本席未改 production/test、未 commit；仓库内只新增本文件。开工 HEAD=10998c6 且工作树带未提交的 test 修复；lead 通知 10998c6 的 solution 因 `World5M1CoreTests` 5 处 `MathF.Clamp` 不可编译，随后 HEAD 更新为 7679d3d（仅这 5 处改 `Math.Clamp`，无生产逻辑改动）。本报告所有 fresh 日志均在 7679d3d 产生；10998c6 上的早期尝试已作废。写本文件前工作树只有同期 MECH 席未跟踪报告。

## 0. 结论（给 lead）

**FAIL（数据 / 交互 / 预览席，第十六轮）— 新增 1 个根因 `REVIEW16-DATA-01`。** R79 对 `mCollectionDistance` 采用移动前距离的修复本身在本席独立全飞行逐 tick 探针（Sun 10/15/25/50/123 × 5、Silver/Gold/Diamond × 3）上成立；R49 双窗 111/0、旧 golden/snapshot、5-1 数据、10 条旧回归也全部通过。但 R79 把“首次 Collected 更新前”的默认 `CollectionDistance=0` 当成真实距离用于 scale，导致 Collected 翻转后、第一次 `UpdateSuns/UpdateCoins` 之前显示的帧出现缩到/淡到 clamp 地板：Sun25 `1.0→0.5`、金币 `1.0→0.5`，下一 tick 又跳回 1。800/1280-Wide 同值。手动点击在无 100Hz tick 的显示帧（产品可选 120/240 FPS）可见；用户明确要求的 AutoCollect=ON 时新生成 sun/coin 的首个显示帧即可见（旧 R78 的几何距离路径为 1/1，是 R79 新引入的回归，违反 `USER_BUG_LEDGER` J08/J16“自动收集不得…动画异常”）。

| 项目 | 本轮 fresh 实测 | 判定 |
| --- | --- | --- |
| 基线与门禁（7679d3d） | build exit0（0 err）；Core **1935/0**；validate `levels=50 ... crossIssues=0`；CoordinateGate PASS 202 / LevelIdGate PASS 183；capability current；1-1 selftest **239/0**；save golden **30/0** | PASS |
| 作者 `R49W5M1Probe` 800 / 1280-Wide | 各 **111 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len=1068 两窗同；latency 80 两窗同 | PASS |
| **R79 全飞行逐 tick（独立探针 B1/B2）** | 两窗各 8 个全飞行样本全过：每 tick `CollectionDistance==上一 token 位置到目标的距离（pre-move）`、view scale/alpha==该 scalar 的源公式；末可见帧 pre>post、credit 值正确；R78 宽屏末帧布局保留 | PASS |
| **首次 Collected 更新前的显示帧（B3/B4/B5/B6）** | 两窗各 **10 个 FAIL**：5 sun + 3 coin 的手动 Collect 后零 tick 帧 scale 掉到一半；AutoCollect 新 sun/coin 首帧 `.5/.35` 后下一 tick 回 `1/1` | **FAIL（REVIEW16-DATA-01）** |
| 快照 / 旧 golden（独立探针 D/E） | D0-D3、E0-E3 两窗全 PASS；golden 30/0；fixture 中 `PlantsFirstTickOrder` 命中 0 | PASS |
| 5-1 数据 / 交互 / 预览 | 50 关 parse：schema 2×8/3×42、cap true41/false1/missing8；5-1 字段与 hash 未变；波次 MISMATCH0；真实 chooser pool33/req6→Battle pots25/6 卡；rootShift 0/133 | PASS |
| 旧回归（fresh，800×600） | 10 条全部 exit0、各自 pass/fail 全绿（§6） | PASS |

## 1. 7679d3d 上的 fresh 基线（本席自己跑）

工作目录：`D:\all\项目\DSH工作区\work\w5-review16-data\`。

| 检查 | 实测 | 证据 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` | exit0；0 errors（0 warnings） | `build.log` |
| `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo` | exit0，**1935 passed / 0 failed / 0 skipped** | `core.log` |
| Godot `--headless --validate-data`（隔离 APPDATA） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=9 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `validate-data.log` |
| `tools\fidelity\CoordinateGate.ps1` / `LevelIdGate.ps1` | `COORDINATE GATE PASS ... (202 files scanned)` / `LEVEL-ID GATE PASS ... (183 files scanned)`，exit0 | `coordinate-gate.log`、`levelid-gate.log` |
| `dotnet run --project tools/capabilities/CapabilityReport.csproj -- --check` | exit0，`capability report is current` | `capability-check.log` |
| `--scene=LevelScene.tscn --level=1-1 --selftest --mute`（隔离） | exit0，`LEVEL SELFTEST done passes=239 failures=0` | `selftest-1-1.log` |
| `tools\save_golden\run-save-golden.ps1`（隔离） | exit0，**GOLDEN SAVE SUMMARY pass=30 fail=0**；KNOWN-REJECT 仅既有 `2-5-whack-loot-r55` | `save-golden.log` |
| `git diff --check` / 工作树 | 干净；`git diff --name-only f38ca99..HEAD -- src/Data` 为空（R79 只改代码/探针/测试/docs，不改关卡数据） | 本会话命令 |

说明：10998c6 的 `tests/PVZGodotZP.Core.Tests/World5M1CoreTests.cs` 有 5 处 `MathF.Clamp`，lead 告知该 commit 的 solution 不可 build；7679d3d 仅 `tests/PVZGodotZP.Core.Tests/World5M1CoreTests.cs` 5 处改为 `Math.Clamp`（`git show --stat 7679d3d`：10 行 +/−，无 src 改动）。本报告不把 10998c6 上的旧进程日志计入。

## 2. R79 主修复复验（数据/呈现口径）

### 2.1 实现事实（HEAD 7679d3d，只读逐行核对）

- `src\Actors\SunCoin.cs:127-153` / `src\Level\LevelRuntime.Coins.cs:21-47`：`SunToken`/`CoinToken` 末尾 `float CollectionDistance = 0f`，注释写明 pre-move mCollectionDistance。
- `src\Level\LevelRuntime.Update.cs:159-201`：collected sun 先用移动前 `dx/dy/distance` 判 `<8`，存活 token `with { X=..., Y=..., CollectionDistance=distance }`；到账/credit/移除顺序未变。
- `src\Level\LevelRuntime.Coins.cs:661-703`：collected money 先移动前 `deltaX/deltaY/distance`，存 `CollectionDistance=distance` 后再 `<12` 判 `ScoreCoin`；RNG/credit 未动。
- `src\Presentation\Actors\SunSprite.cs:54-68`：`Collected` 时 `distance = sun.CollectionDistance`（非 Collected 才用 geometry）；scale=`CollectedScaleForValue(value,distance)`，alpha=`clamp(distance*.035,.35,1)`。
- `src\Presentation\Actors\CoinSprite.cs:77-104`：`Collected` 时 `distance = coin.CollectionDistance`；父 `Position=visualPosition−coin.XY`、`_Draw` local 坐标不变。
- `src\Level\LevelScene.cs:3182-3228,3258-3310`：R78 宽屏 displayPosition/displayTarget 与 `CollectedPresentationProgress` 原样保留；`SyncSunViews/SyncCoinViews` 传给 `view.Apply`。`SunSprite` 的 `collectTarget` 参数仅非 Collected/签名保留。

### 2.2 原版对照（PvZ-Portable，独立阅读）

- `Lawn\Coin.cpp:670-689`：先 `aDeltaX/aDeltaY = abs(mPos−aDest)`，再按 `/21` 移动 mPosX/mPosY，**之后**用移动前 aDelta 写 `mCollectionDistance = sqrt(aDeltaY^2+aDeltaX^2)`。
- `Coin.cpp:717-729`：`mCollectionDistance < 8(sun)/12(money)` → `ScoreCoin()`；`mScale = clamp(mCollectionDistance*.05,.5,1)*GetSunScale()`。`Coin.cpp:775-780`：alpha=`clamp(mCollectionDistance*.035,.35,1)`。
- `Coin.cpp:58` `mCollectionDistance=0` 初始化；`Coin.cpp:1047-1054` `Coin::Collect()` 只设 `mCollectX/Y=mPos`、`mIsBeingCollected=true`（不写 mScale、不重算 mCollectionDistance）。
- `Coin.cpp:733-752`：`Update()` 的 fade → `!mIsBeingCollected` fall → collected 顺序；`Coin.cpp:802-...` Draw 使用 mScale 与 `GetColor()`。
- 与 R79 文档一致：R79 主修复的“pre-move scalar”是源 `mCollectionDistance` 的正确口径（不是 R78 的 post-move 几何）。

### 2.3 独立探针全飞行逐 tick（不是只验 R49 末帧；`W5Review16DataProbe` scratch-only）

每个样本都走真实 `SpawnSun` / `SpawnCoinForTest` → 真实 `Sync*Views` → 真实 `Collect*At` → 逐 tick `rt.Step()` + 真实 `Sync*Views`；每 tick 独立重算 `expectedPre = |上一 token 位置 − 当前 runtime target|`，再断言 `live.CollectionDistance≈expectedPre` 与 `view scale/alpha≈f(live.CollectionDistance)`，并统计 last visible/credit。两窗都逐 tick `firstBad=[]`、`preOkAll=True`、`formulaOk=True`。

**Sun（800 与 1280-Wide 同值；wide 的 viewX=lastTokenX−133；末帧 visibleDist==runtime post dist 7.78 等）**

| Sun / 起点 | 最后可见 tick 数 samples | lastPre | lastPost(=runtimeDist) | 末帧 scale | 末帧 alpha | 独立期望 |
| --- | ---: | ---: | ---: | ---: | ---: | --- |
| 10 / (411,60) | 79 | 8.16902 | 7.78002 | 0.178571 | 0.350000 | clamp(pre*.05)*S(10) |
| 15 / (300,200) | 75 | 8.28671 | 7.89211 | 0.250000 | 0.350000 | 同公式 |
| 25 / (600,300) | 90 | 8.02735 | 7.64509 | 0.500000 | 0.350000 | 同公式 |
| 50 / (250,480) | 85 | 8.20844 | 7.81756 | 1.000000 | 0.350000 | 同公式 |
| 123 / (110,500) | 84 | 8.26989 | 7.87608 | 2.460000 | 0.350000 | 同公式 |

**Coin（800 与 1280-Wide 同值；wide parent offset 末帧=−133，800=0）**

| kind | samples | lastPre | lastPost | AppliedScale / AppliedAlpha | 独立期望 |
| --- | ---: | ---: | ---: | ---: | --- |
| Silver | 71 | 12.020097 | 11.44770 | 0.601005 / 0.420703 | clamp(pre*.05) / clamp(pre*.035) |
| Gold | 71 | 12.020097 | 11.44770 | 0.601005 / 0.420703 | 同公式（源锚点 .60100484/.420703388） |
| Diamond | 71 | 12.077774 | 11.50265 | 0.603889 / 0.422722 | 同公式 |

- 每样本下一 Step 到账且 token 不再存在；`rt.Sun` 增量==value、`rt.CoinsCollected` 增量==1/5/100（Silver/Gold/Diamond）；wide 末帧 `visibleDist==runtime post dist`（<0.012），offset 仍为 −133。
- 这证明 R79 的主修复在全飞行每一 tick（不仅最后一帧）成立；R49 双窗两行也是同锚点。

### 2.4 R49 作者探针（runner 同前，7679d3d，独立重跑）

- 800×600：`run.log:1392` `R49 SUMMARY ... pass=111 fail=0`；`536` `VALUES ... pass=91 fail=0 potCount=25`；`1383` `R49 R78 SUN ... collectionDistancePre=8.1690 PlayerScale=0.5000 PlayerOpacity=0.3500 expectedScale=0.5000 expectedAlpha=0.3500`；`1390` `R49 R78 COIN ... runtimeDist=11.4477 visibleDist=11.4477 collectionDistancePre=12.0200968 AppliedScale=0.601004839 AppliedAlpha=0.420703381 ... sourceGoldAnchor=True`。
- 1280-Wide：同 111/0、VALUES 91/0、digest `9C054AD5209480E2` len=1068 同；`1383` SUN `lastTokenX=52.754 lastViewX=-80.246 collectionDistancePre=8.1690 PlayerScale=0.5000`；`1390` COIN `parentOffsetX=-133.000 ... AppliedScale=0.601004839 AppliedAlpha=0.420703381`。两窗 latency 80（VIS03）。

## 3. 新 FAIL — REVIEW16-DATA-01：首次 collected 更新前把默认 CollectionDistance=0 当距离，Collected 首帧被缩到地板

### 3.1 源状态（原版）

原版 `Coin::Collect()`（`Coin.cpp:1047-1054`）只置 `mIsBeingCollected=true`；此时 `mCollectionDistance` 仍是初始化值 0（`Coin.cpp:58`），`mScale` 保持此前未收集态的可见值（S25=1.0、S15=.5 等；gold/silver 空中=1.0）。在第一次 `UpdateCollected()` 之前，`GetColor()`（`:775-780`）因 `mIsBeingCollected` 为真而给 alpha=clamp(0*.035,.35,1)=.35；Draw/Attachment 仍用旧 `mScale`，**不会**把 mScale 改成 clamp(0*.05,.5,1)=.5。若此时显示一帧，应为“scale 不变、alpha=.35”，而不是现在这样先缩到地板再下一 tick 跳回。

### 3.2 项目路径（HEAD 7679d3d）

- `src\Level\LevelRuntime.Coins.cs:520-535` `BeginCoinCollection` 只 `Collected=true, FadeTicks=0`；`src\Level\LevelRuntime.Battle.cs:724-740` `CollectSunAt` 只 `sun with { Collected=true }`；`SettingsR109.cs:29-49` 自动收集同样只置 Collected。**这些入口均未写 CollectionDistance**，所以它是记录字段默认 0f。
- `src\Presentation\Actors\SunSprite.cs:60` / `CoinSprite.cs:83` 在 `Collected=true` 时无条件使用 `sun.CollectionDistance` / `coin.CollectionDistance`，`0` 被当作有效距离：Sun `CollectedScaleForValue(value,0)=clamp(0,.5,1)*S(value)=.5*S(value)`（Sun25=.5）；Coin `clamp(0,.5,1)=.5`；alpha 均为 `.35`。直到下一 `UpdateSuns/UpdateCoins` 才写入真实 pre-move scalar。
- `src\Level\LevelScene.cs:2843-2886`：每个 `_Process` 都 `AdvanceRuntime(delta)` 然后无条件 `SyncSunViews/SyncCoinViews`；`SimClock.Advance`（`src\Core\SimClock.cs:29-46`，tick=.01s）在累加器不足 1 tick 时返回 0 steps。产品帧率选项含 **120/240 FPS**（`src\Core\PerformancePreferences.cs:12-16`），这些显示帧会出现 0 个 100Hz tick；此时点击 Collect 后的显示帧就会以 `CollectionDistance=0` 呈现。
- AutoCollect=ON（用户明确新增 J08/J16）：天空阳光在 `LevelRuntime.Update.cs:327` 于 `UpdateSuns` 走到列表末尾后追加（本 tick 已不再被 UpdateSuns 处理），新钱币在 `Coins.cs:481` 追加；`AutoCollect*IfEnabled` 在创建时即置 Collected。本帧 Sync 读到 `CollectionDistance=0`，下一 tick 才补上——因此即使 60 FPS，只要生成发生在该显示帧最后一个 100Hz tick，也会出现首帧地板。

### 3.3 独立实测（两窗各 10 FAIL；`W5Review16DataProbe` B3/B4/B5/B6）

**手动 Collect 后、未 Step 的显示帧（`rt.Collect*At` → 真实 `Sync*Views`，不调用 Step；800 与 1280-Wide 同值）**

| 对象 | Collect 前初始 scale | Collect 后首 Sync scale | alpha（源期望 .35） | CollectionDistance | 下一 tick scale |
| --- | ---: | ---: | ---: | ---: | ---: |
| Sun 10 | 0.357143 | **0.178571** | 0.350000 | 0 | 0.357143 |
| Sun 15 | 0.500000 | **0.250000** | 0.350000 | 0 | 0.500000 |
| Sun 25 | 1.000000 | **0.500000** | 0.350000 | 0 | 1.000000 |
| Sun 50 | 2.000000 | **1.000000** | 0.350000 | 0 | 2.000000 |
| Sun 123 | 4.920000 | **2.460000** | 0.350000 | 0 | 4.920000 |
| Silver / Gold / Diamond | 1.000000 | **0.500000** | 0.350000 | 0 | 1.000000（下一 Step 后） |

证据（p800 与 p1280 同）：`run.log:172` Sun25 `initialScale=1.000000 clickCellScale=0.500000 clickAlpha=0.350000 collectionDistance=0.000000`；`183/191/199` 三 coin `initialScale=1 clickScale=.5 clickAlpha=.35 collectionDistance=0`；INFO 行显示下一 tick 恢复（Sun25 cd=617.1912→scale1；coin cd=365.7280→scale1）。五个 Sun 的 `initialScale` 正是 `SunScaleForValue(value)`（10=.357143,15=.5,25=1,50=2,123=4.92），即收集前正常 standing scale；R79 后均被砍半。

**AutoCollect=ON（用户明确要求；两窗同值）**

- Sun：`SpawnSun(25,600,300)`（`AutoCollectSunIfEnabled` 立即 Collected）→ 首个 Sync `firstScale=0.500000 firstAlpha=0.350000 firstCd=0.0000`；下一 `rt.Step()`+Sync `nextStepScale=1.000000 nextStepAlpha=1.000000 nextStepCd=617.1912`。日志 `run.log:206`。
- Gold：`SpawnCoinForTest(Gold,300,300,Coin)` → 首个 Sync `firstScale=0.500000 firstAlpha=0.350000 firstCd=0.0000`；下一 Step `nextStepScale=1.000000 nextStepAlpha=1.000000 nextStepCd=365.7280`。日志 `run.log:207`。
- 旧 R78 代码（94e4c30）在 Collected 分支用 `visualPosition.DistanceTo(collectTarget)`：在生成时位置到目标距离约 617/366，clamp 后为 1.0（SunScale25=1；coin=1），即首显示帧本来为 1/1；R79 把它改为读取尚未写入的默认 0 → 单帧 `.5/.35` 再弹回。该回归是 R79 引入（非 R78），且两窗一致。本席没有回滚运行旧 commit，1/1 结论由 94e4c30 的清晰代码路径给出。
- 用户契约：`USER_BUG_LEDGER_W1_W3.md:311`（J08“战斗中阳光和钱币一旦生成即自动收”）与 `:319`（J16“自动收集不得重复入账/动画异常”）明确要求 AutoCollect 生效且动画不得异常；首帧半尺寸再跳回即属该契约下的可见动画异常。

### 3.4 为何作者/R49 未捕获 & 建议

- R49 `while` 循环是“先 `rt.Step()` 后采样”的末帧/逐 tick 采样，从未采样 `Collect` 已置位而尚未 `Step` 的显示帧；R79 只改 R60/R80 公式未重跑这两旧大探针。
- 建议（未改码）：给 token 增加“是否已记录 mCollectionDistance”的状态（如 `HasCollectionDistance`/nullable），`Collected` 但尚未经过首个 collected Update 时 `SunSprite/CoinSprite` 保持收集前 mScale、alpha 按源 `.35`；不要把默认 0 当真实距离。或另存前一可见 scale。修复后需双窗覆盖“Collect 后零 tick 帧 / AutoCollect 开启首帧 / 每 tick pre-move 曲线 / R49 双窗”并重跑三席。

## 4. 快照 / 旧 golden（独立探针 D0-D3、E0-E3，两窗全 PASS）

- **D0**：旧 `1-1-reward-landed-r85` parse 成功、`PlantsFirstTickOrder=false`、LevelId=1-1、TargetTick=7163、Phase=Battle。
- **D1**：写进隔离 profile pending-resume → 实例化真实 `LevelScene` → `_Ready` 真实 pending-resume：`prompt=True paused=True tick=7163/7163 battle=6125/6125 sun=150/150 plants=2/2 rtFlag=False bridge legacy=True`。
- **D2**：`ContinueFromResumePrompt` + 2 次真实 `Step()` → tick 7165；`SaveCurrentLevelResume` 成功；槽 payload parse 后 `TargetTick=7165`、flag false、**JSON 不含 `PlantsFirstTickOrder`**；runtime flag false、bridge legacy true。
- **D3**：该 recapture 再走真实 LevelScene 再次恢复：`prompt=True tick=7165/7165 rtFlag=False bridgeLegacy=True`。
- **E0-E3**：旧 `1-1-card-actions-r14` 最后 plant action `A=999` → 真实 LevelScene 回放被拒 → fail-closed `prompt=False slotCleared=True Phase=Intro tick=0`；fallback `runtime.PlantsFirstTickOrder=True`、复用 bridge legacy=false；继续到 Battle(10) 后 `TryCaptureMidlevelSnapshot` 成功、snap flag=true、JSON 含 `"PlantsFirstTickOrder":true`、bridge 仍 false。
- golden 30/0（§1）；manifest 30 cases，非 manifest fixture JSON 31 个中 `PlantsFirstTickOrder` 字面命中 0。旧 snapshot/golden 与 R79 的 token 记录字段无序列化冲突。

## 5. 5-1 数据 / chooser / 交互（fresh）

- 独立 parse（`parse-levels.ps1`→`level-parse.txt`）：50 关；schema **2×8 / 3×42**；cap **true×41 / false×1 / missing×8**。
- 5-1：`schema=3 index=41 area=5 cap=True terrain=roof rows=5 playable=0,1,2,3,4 mode=chooser pool=33 req=6 allowed=[ZOMBIE,CONEHEAD_ZOMBIE,BUNGEE_ZOMBIE] next=5-2 reward=[FLOWER_POT] waves=10 flag=9 first=1800 replay=1800 music=grazetheroof`；pool 含 CABBAGE_PULT、不含 FLOWER_POT（原版 5-1 预置 5 列盆，不靠选卡）；intro forced w5/w9 = BUNGEE；Dave first-1201；presentation background5/seedBankSlots6。
- SHA256：`5-1.json = 3E1D9977BEB6DA832104D85E83B5D6E80DE05F44C5A3448A6C5A8C0C12C048D8`；`actors.json = 1827533A1A4243AB104DFA307866E60945953A2D3EAF0AA2ACFFD6FA528E87DC`（与 REVIEW15 同）。`git diff --name-only f38ca99..HEAD -- src/Data` 为空（R79 未改数据）。
- 波次独立重算（`wave-check.out`）：`MISMATCH count=0`、`flagWaves=9`、`start=1800 replay=1800`。
- 独立探针 A1-A4（两窗）：真实 Intro→Chooser：pool=33、required=6；6 个 chosen seed 全在池内；ConfirmChooser→Battle：`RoofFlowerPotsPlaced=25`、6 张 BattleCards、`SunCollectTarget=(45,30)`、`CoinCollectTarget=(39,558)`；rootShift 800=0 / wide=133。R49 VALUES 91/0 的 potCount=25、awardSeed=FLOWER_POT 等亦同。

## 6. 旧回归 fresh（800×600，隔离 profile；7679d3d，`-NoBuild`）

| tag | 探针 | 实测摘要 | handler exit |
| --- | --- | --- | ---: |
| `w5rev16data_r175_800` | R175EndToEndProbe | **37 pass / 0 fail** | 0 |
| `w5rev16data_previewrng45` | PreviewRngR45Probe | `checks=80 failures=0` | 0 |
| `w5rev16data_r129pool` | R129PoolPreviewProbe | **405 pass / 0 fail** | 0 |
| `w5rev16data_r119hint` | R119PreviewHintProbe（zh-CN） | **61 pass / 0 fail** locale=zh-Hans | 0 |
| `w5rev16data_r159_410` | R159World4Level410Probe | **61 pass / 0 fail** | 0 |
| `w5rev16data_r131` | R131HitFxLayerProbe | **103 pass / 0 fail** | 0 |
| `w5rev16data_r134` | R134ProjectileRowLayerProbe | **101 pass / 0 fail** | 0 |
| `w5rev16data_r139` | R139HealthOverlayProbe | **160 pass / 0 fail** | 0 |
| `w5rev16data_r92` | R92GraveCoinProbe | `checks=19 pass=19 fail=0` | 0 |
| `w5rev16data_r120zh` | R120ProgressZProbe（zh-CN） | **50 pass / 0 fail** locale=zh-Hans | 0 |

十条全部 `R142 PROBE RUN ... exit=0`（`run-oldreg.out`）；逐日志大写 `\bFAIL\b` 扫描 0 命中（只存在 summary 的 `fail=0`）。日志 `D:\all\项目\DSH工作区\runs\w5rev16data_*\run.log`。

## 7. 本轮新方法 / 对抗角度

1. **不把 R79 的修复只验末帧**：对 5 个 Sun 值 × 3 个 coin，逐 tick 用“上一 token 位置到 runtime target”独立重算 pre-move 距离，再对 `CollectionDistance` 和 view scale/alpha 同步断言；逐样本 `firstBad=[]`、credit==value。
2. **专查 R49/作者没采样的状态边界**：`Collect` 已置位、尚未 `Step` 的首个显示帧（零 100Hz tick 帧）是新角度；对照 Coin.cpp 的 `Collect()`/`mCollectionDistance=0`/Draw 用 mScale，而不是只对 `UpdateCollected` 之后的公式自洽。
3. **把用户新增的 AutoCollect 交互纳入呈现验证**：J08/J16 要求自动收集且动画无异常；临时 `MenuSettings.AutoCollect=true` 走生产 `SpawnSun`/`SpawnCoinForTest` 的 auto hook，读首 Sync vs 下一 Step，抓单帧 `.5/.35→1/1` pop；800/wide 双窗复现。
4. **代码可达性而非仅人工探针**：对照 `LevelScene._Process` 的 Advance→无条件 Sync、`SimClock` 0-tick 条件、产品 120/240 FPS tiers，说明零 tick 显示帧真实可达；AutoCollect 的 spawn 追加在 UpdateSuns 之后（Update.cs:327/Coins.cs:481）。
5. 旧 golden/snapshot 再用真实 LevelScene pending-resume、Continue、save、再次恢复、A=999 fail-closed fallback 独立走一遍（不是只看 golden 30/0 数字）。
6. 5-1 独立数据 parse + 波次重算 + 真实 chooser/battle 探针交叉；旧回归全 10 条 fresh。

## 8. 诚实边界 / 非阻断观察

- 本轮只裁 5-1 的数据/交互/预览与 R79 相关改动；未重跑 5-2..5-10、Boss/Bungee Blitz、完整自然 10 波通关/奖励结算。
- seed 只用 20261213、en（R119/R120 为 zh-CN）；无 HD/全屏；旧回归按 lead 指定 10 条 800×600 跑完，R105 双窗、R60SunCardProbe/R80CoinRenderProbe、R102/R108/R113/R114 等未在本席重跑。作者报告自述 R105 双窗 51/0、R60/R80 改动未重跑，不记作本席 fresh PASS。
- 新 FAIL 是确定性数值探针 + `SimClock`/`_Process` 代码可达性证明；本席没有做 120/240 FPS 真窗录屏/截图，也没有回滚旧 commit 实跑对比（旧 R78 首帧 1/1 由 94e4c30 源码路径推导）。这不影响两窗实测的当前状态与源状态差异。
- `CollectionDistance` 为 record 附加 optional 尾字段、默认 0；R49 digest 两窗仍 `9C054AD5209480E2` len1068，旧 golden 不序列化该字段（本席 D/E 及 fixture scan 0）。未发现除首帧外的 R79 新回归；R49 前 R78 中段 wide 呈现距离近似（仅到达带内精确等于 runtime）是前轮已记录、本轮未重裁。
- 本席已在 7679d3d 重建 scratch 副本（`work\w5-review16-data\scratchproj`，src 与 HEAD 同；仅新增 `src\Dev\W5Review16DataProbe.cs/.tscn` 与 build/obj/.godot 缓存）；主仓 production/test/docs 未改，只新增本报告。

## 9. 证据索引

- 仓库内唯一新增：`docs\INDEPENDENT_W5_M1_REVIEW16_DATA_R141.md`（本文件）。
- 基线：`work\w5-review16-data\{build.log,core.log,validate-data.log,coordinate-gate.log,levelid-gate.log,capability-check.log,selftest-1-1.log,save-golden.log,level-parse.txt,parse-levels.out,wave-check.out,head.txt,start-7679d3d-git.txt,scratch-build.log,run-oldreg.out}`。
- 独立探针：`work\w5-review16-data\scratchproj\src\Dev\W5Review16DataProbe.cs` / `.tscn`（scratch-only）；runner `work\w5-review16-data\run-scratch.ps1`；日志 `work\w5-review16-data\runs\w5rev16data_p800\run.log`、`...\p1280\run.log`（均 `R16D SUMMARY ... pass=20 fail=10`；PASS 行 A1-A4/B1×5/B2×3/D0-D3/E0-E3 + FAIL B3×5/B4×3/B5/B6；800 主要行号 94-95,163-164,168,171,174,177,180,188,196,205,206,207,223,410,420,602,604,701,702,720,723；1280 同结构）。
- R49：`D:\all\项目\DSH工作区\runs\w5rev16data_r49_800\run.log` 与 `..._r49_1280\run.log`（111/0：:1392；VALUES :536；SUN :1383；COIN :1390；DIGEST :257）。
- 旧回归：`D:\all\项目\DSH工作区\runs\w5rev16data_{r175_800,previewrng45,r129pool,r119hint,r159_410,r131,r134,r139,r92,r120zh}\run.log`；汇总 `work\w5-review16-data\run-oldreg.out`。
- 源行（HEAD 7679d3d）：`src\Level\LevelRuntime.Update.cs:159-201,325-327`；`src\Level\LevelRuntime.Coins.cs:21-47,481,520-535,661-703`；`src\Level\LevelRuntime.Battle.cs:724-740`；`src\Level\LevelRuntime.SettingsR109.cs:29-49`；`src\Presentation\Actors\SunSprite.cs:54-71`；`src\Presentation\Actors\CoinSprite.cs:77-104`；`src\Level\LevelScene.cs:2843-2886,3044-3053,3182-3228,3258-3310`；`src\Core\SimClock.cs:29-46`；`src\Core\SimConstants.cs:8-10`；`src\Core\PerformancePreferences.cs:12-16`；`src\Actors\SunCoin.cs:127-153`。
- 原版（PvZ-Portable）：`Lawn\Coin.cpp:58,670-689,717-729,733-773,775-780,802-... ,1047-1054`。

**最终判定（数据 / 交互 / 预览席，第十六轮）：FAIL — 1 个新根因 REVIEW16-DATA-01（Collected 首帧使用未初始化的 CollectionDistance=0，scale 单帧缩半再弹回；800/1280-Wide 同现，AutoCollect=ON 违反 J08/J16；手动点击在 120/240 FPS 零 tick 帧可达）。R79 的 pre-move 全程逐 tick 修复、旧 golden/snapshot、5-1 数据与 10 条旧回归均 PASS；修复该首帧问题后需 fresh 三席复验。**
