# W5-M1 第十五轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：fresh `w5-review15-data`（第十五轮独立只读；未参与 R49–R78 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review15`。
> 项目：`D:\all\项目\PVZGodotZP`；HEAD=`f38ca9909fd997126631033dd17a752f01e2ff08`（f38ca99，R78）。开工 `git status --short` 为空；写本文件前仓库内只有同期 VISUAL 席未跟踪的 `docs/INDEPENDENT_W5_M1_REVIEW15_VISUAL_R141.md`。本席未改 production/test、未 commit；仓库内只新增本文件。
> 原版：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ，本轮对照 `Lawn/Coin.cpp:608-731,775-790`）。runner：lead 指定的 `D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1`；独立探针 runner 为本轮仓库外 `work\w5-review15-data\run-scratch.ps1`（project 指向仓库外 scratch 副本 `work\w5-review15-data\scratchproj`，其 `src` 除新增本席探针外与 HEAD 逐文件 hash 相同，仅 obj/bin 构建产物不同）。
> 环境：Windows 真窗（非 headless）、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、en、800×600 与 1280×720 `-Wide`（可见 1066×600，rootX=133）、无 HD、非全屏。
> 已读：`FIDELITY_GATES.md` 全文（§0 铁律、G1/G2/G4/G6/G7）；`W5_M1_R78.md` 全文；`INDEPENDENT_W5_M1_REVIEW14_DATA_R141.md` 全文、REVIEW14 VISUAL/MECH 结论与 FAIL 段；`W5_M1_R49W5M1Probe.cs` 的 R78 区段、`SunSprite.cs`/`CoinSprite.cs`/`SunCoin.cs`/`LevelScene.cs:3182-3329` 及 `LevelRuntime.Update.cs:159-210`、`LevelRuntime.Coins.cs:658-731`、`LevelRuntime.Battle.cs:724-771`。USER_BUG_LEDGER / WORLD5_SCOPE 的长文本轮未逐页重读（受 lead 立即收敛令限制），只沿用 REVIEW14 报告引用的契约结论。

## 0. 结论（给 lead）

**PASS（数据 / 交互 / 预览席，第十五轮）— 0 个新 FAIL。** R78 对 REVIEW14-VIS-01 / MECH-01（宽屏 collected sun/coin 的 scale/alpha 用错距离、末帧不变小不淡出）的修复，在本席独立双窗实测（5 种 sun 值 × 3 种 coin）上成立，且末帧逐值与 800 相同；snapshot flag / 旧 golden / 5-1 数据 / 旧回归保持通过。按本席已执行范围，不阻断发布。

| 项目 | 本轮 fresh 实测 | 判定 |
| --- | --- | --- |
| 基线与门禁 | build exit0（0 err / 223 warnings 既有）；Core **1935/0**；validate `levels=50 ... crossIssues=0`；CoordinateGate **PASS 202** / LevelIdGate **PASS 183**；capability current；1-1 selftest **239/0**；save golden **30/0** | PASS |
| 作者 `R49W5M1Probe` 800×600 / 1280×720 `-Wide` | 各 **111 pass / 0 fail**；VALUES pass=91 fail=0；battle digest `9C054AD5209480E2` len=1068 两窗同 | PASS |
| **R78 collected sun 末帧（审查重点）** | 独立探针 800 / wide 各 **23 pass / 0 fail**；sun 值 10/15/25/50/123 的 wide 末帧 scale/alpha 与 800 **逐值相同**；wide offset 达 −rootShift，visibleDist==runtimeDist | PASS（新 FAIL：0） |
| **R78 collected coin 末帧** | Silver/Gold/Diamond 的 AppliedScale / AppliedAlpha 两窗逐值相同；wide 父偏移 −133、800 为 0；visibleDist==runtimeDist | PASS |
| 5-1 数据 | 独立 parse 50 关：schema v2×8 / v3×42、cap true×41 / false×1 / missing×8；5-1 行与 hash 未变；波次重算 MISMATCH0 | PASS |
| 快照 / 旧 golden | golden 30/0；30 fixture 无 `PlantsFirstTickOrder` 字面；旧 golden 真 LevelScene pending-resume 7163→7165 仍 false/legacy；plant action A=999 拒绝回退 runtime=true + bridge legacy=false + 新 capture true | PASS |
| 旧回归（fresh 800×600） | 10 条全 PASS（§5） | PASS |

## 1. 本轮 fresh 基线（本会话自己跑）

工作目录：`D:\all\项目\DSH工作区\work\w5-review15-data\`。

| 检查 | 实测 | 证据 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` | exit0；**0 errors / 223 warnings**（既有） | `build.log` |
| `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo` | exit0，**1935 passed / 0 failed / 0 skipped** | `core.log`（含新增 R78 Core 测试） |
| Godot `--headless --validate-data`（隔离 APPDATA） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=9 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `validate-data.log` |
| `tools\fidelity\CoordinateGate.ps1` / `LevelIdGate.ps1` | `COORDINATE GATE PASS ... (202 files scanned)` / `LEVEL-ID GATE PASS ... (183 files scanned)`，exit0 | `coordinate-gate.log`、`levelid-gate.log` |
| `dotnet run --project tools/capabilities/CapabilityReport.csproj -- --check` | exit0，`capability report is current` | `capability-check.log` |
| `--scene=LevelScene.tscn --level=1-1 --selftest --mute`（隔离） | exit0，`LEVEL SELFTEST done passes=239 failures=0` | `selftest-1-1.log` |
| `tools\save_golden\run-save-golden.ps1`（隔离） | exit0，**GOLDEN SAVE SUMMARY pass=30 fail=0**；KNOWN-REJECT 仅既有 `2-5-whack-loot-r55` | `save-golden.log` |
| 独立扫描 30 个旧 payload | 30/30 无 `PlantsFirstTickOrder`；`Select-String` 命中 0 | 本会话命令输出 `scanned=30 withFlag=0`、`fixture-regex-hits=0` |
| 数据未漂移 | `git diff --name-only baffada..HEAD -- src/Data` 为空（R78 未动关卡/角色数据） | 本会话命令 |

## 2. R78 修复复验（数据 / 交互 / 预览面，独立探针双窗）

### 2.1 实现事实（HEAD，已逐行核对）

- `src/Presentation/Actors/SunSprite.cs:46-71`：保留 2 参 wrapper（=`Apply(sun,target,token)`）；新 3 参 `Apply(sun, collectTarget, visualPosition)` 用 `visualPosition` 设 `Position` 并以 `visualPosition.DistanceTo(collectTarget)` 算 scale/alpha。
- `src/Presentation/Actors/CoinSprite.cs:69-109`：新 3 参 `Apply(coin, collectTarget, visualPosition)` 令父节点 `Position = visualPosition - token.XY`（`_Draw` 继续用 local `coin.X/Y`，整体显示=visualPosition），scale/alpha 距离用 `visualPosition`。
- `src/Level/LevelScene.cs:3202-3227 / 3288-3310`：每帧 `displayPos=token`、`displayTarget=runtime target`；仅 `Collected && WsOffsetX>0.01` 时用 `SunCoinRules.CollectedPresentationProgress(start,current,arrive)`（sun arrive=8；coin arrive=12）把 `displayPos += (−shift*progress,0)`、`displayTarget = runtime target+(−shift,0)`；随后**一次** `view.Apply(...)` 同时传显示位置与同空间目标。非 collected / 800 走原 token/原 target。
- `src/Actors/SunCoin.cs:36-41`：`span=start−arrive`；`span<=0.001→1`；否则 `clamp((start−current)/span,0,1)`。`LevelScene` 旧 `1−current/start` 近似已不再使用。
- 运行时未改：`LevelRuntime.Update.cs:177-196`（sun 到账用预移动距离<8、逐帧向 `SunCollectTarget` 移动）、`LevelRuntime.Coins.cs:675-697`（coin 用<12）。runtime target 仍 (45,30)/(39,558)。
- 原版对照：PvZ `Lawn/Coin.cpp:608-731` 的 `UpdateCollected`（aDelta/21、mCollectionDistance<8/12、`mScale=clamp(dist*.05,.5,1)*GetSunScale`）与 `GetColor` `clamp(dist*.035,.35,1)`；与项目 runtime/`CollectedScaleForValue` 一致。

### 2.2 独立探针的末帧实测（不是引用 R49 断言；`W5Review15DataProbe`）

每个样本都由真实 `SpawnSun(value,x,y)` → 真实 `SyncSunViews` → 真实 `CollectSunAt` → 逐 tick `Step()` + 真实 `SyncSunViews`，并独立读取 `SunSprite.Position / Player.Scale.X / Player.Opacity` 与 runtime token；coin 用真实 `SpawnCoinForTest(kind,300,300,Coin)` → `SyncCoinViews` → `CollectCoinAt` 逐 tick 读 `AppliedScale / AppliedAlpha / Position`。

**收集阳光：最后一可见帧（下一 tick 即被 credit 移除）**

| sun 值 / 起点 | 800：runtimeDist=visibleDist；scale / alpha | wide：runtimeDist=visibleDist；scale / alpha | wide tokenX / viewX（差=133） |
| --- | --- | --- | --- |
| 10 / (411,60) | 7.7800；0.178571 / 0.350000 | **7.7800；0.178571 / 0.350000** | 52.7540 / −80.2460 |
| 15 / (300,200) | 7.8921；0.250000 / 0.350000 | **7.8921；0.250000 / 0.350000** | 51.5666 / −81.4334 |
| 25 / (600,300) | 7.6451；0.500000 / 0.350000 | **7.6451；0.500000 / 0.350000** | 51.8747 / −81.1253 |
| 50 / (250,480) | 7.8176；1.000000 / 0.350000 | **7.8176；1.000000 / 0.350000** | 48.2409 / −84.7591 |
| 123 / (110,500) | 7.8761；2.460000 / 0.350000 | **7.8761；2.460000 / 0.350000** | 46.0790 / −86.9210 |

- 每行 wide 的 lastRuntimeDist 与 800 完全一致（runtime 不受窗口影响）；wide 的 `visibleDist`(=|displayPos − (target−shift)|) 等于 `runtimeDist`（误差<0.012），scale/alpha 等于 `CollectedScaleForValue(value,lastRuntimeDist)` / `clamp(lastRuntimeDist*.035,.35,1)`（误差阈值 0.0025+0.02% 与 0.0015）；且 `lastRuntimeDist ∈ (8×20/21, 8)` 即到达带内、最后可见帧后 token 被移除且 `rt.Sun` 增量==value。800 的 `viewX==tokenX`（无偏移）。
- 例：wide sun25 末帧 `viewX=−81.1253 = 51.8747−133`，scale 0.500000 / alpha 0.350000，与 800 同（修正前 R75 是 1/1）。

**收集金币（Silver / Gold / Diamond）**

| kind | 800：runtimeDist=visibleDist；AppliedScale / AppliedAlpha | wide：同距；同 scale / alpha | wide 父节点 Position |
| --- | --- | --- | --- |
| Silver | 11.4477；0.572385 / 0.400669 | **11.4477；0.572385 / 0.400669** | (−133.000, 0.000) |
| Gold | 11.4477；0.572385 / 0.400669 | **11.4477；0.572385 / 0.400669** | (−133.000, 0.000) |
| Diamond | 11.5027；0.575133 / 0.402593 | **11.5027；0.575133 / 0.402593** | (−133.000, 0.000) |

- 800 的父 `Position=(0,0)`；wide 恰为 −rootShift（不是旧 R75 的仅部分比例），使 displayed distance == runtime distance。三种 coin 的 `CoinsCollected` 增量分别 ==1/5/100（ScoreCoin 路径），最后可见帧 runtimeDist∈(12×20/21,12)，下一 tick 移除。
- 同时验证了 `CoinSprite._Draw` 的 local 坐标语义：wide 显示点 = token + 父 Position = token−133，`visibleDist` 用此点对 bank target−133 计算。

### 2.3 其它边界 / 回归（独立探针，双窗各 23 pass / 0 fail）

- **纯规则 P0**：`CollectedPresentationProgress(400,400,8)=0`、`(400,8,8)=1`、`(400,7,8)=1`、`(400,0,8)=1`、`(5,5,8)=1`（start≤arrive）、`(8,8,8)=1`、`(400,8.0001,8)>0.9999`、`(400,204,8)=0.5`；0.25px 步长 1601 点单调不减。
- **R76 非采集位置未回归**：非采集 `SpawnSun(25,400,200)` 后 `SunSprite.Position=(400,200)==token`（两窗）；非采集 coin `CoinSprite.Position=(0,0)` 且 token 仍在 (410,272)（两窗）。说明 R78 给 CoinSprite 新增的 `Position=visualPosition−token` 在非采集/800 时归零，未破坏 R76。
- **5-1 交互/数据**：真实 Intro→Chooser：pool=33、required=6；6 个真实 chosen seed 全在池内；ConfirmChooser 后到 Battle：`RoofFlowerPotsPlaced=25`、6 张真实 BattleCards、`SunCollectTarget=(45,30)`、`CoinCollectTarget=(39,558)`；A4 窗口几何 800 rootShift=0 / wide 133。

### 2.4 呈现近似残余（非新 FAIL，交 lead/视觉席裁决）

- R78 的 progress 在 runtime 进入 arrival 带时才=1。wide 的**中段**呈现距离仍大于 runtime 距离（因 displayPos 用 -shift×progress 而非完整 -shift，直到 band 内才达满偏移）：本席 mid 样本（rt≈145-150 px）wide visible≈158-205 px、800 visible=runtime≈145-150；这些中段样本 scale/alpha 两端多数被 clamp 到 1/1 相同，靠近到达带时会短暂有差（例如 sun25：d=15 时 wide ≈16.6→scale .83 vs 800 .75；d=10 时 .523 vs .5），进入 band 后精确收敛到 800。这是 R78 注释自述的呈现插值（「呈现 progress」），不改 runtime token/credit/tick/RNG，不入 FAIL；若要求中段也逐帧等于 800 则需另行设计，不属于本轮数据/交互判定。
- 首次采集帧 `startDistance` 在 `SyncSunViews` 里记录（可能已是第一 tick 移动后的值）；start≤arrive 时返回 1（与 800 末帧距离仍一致）。本席未把它计入 FAIL。

### 2.5 作者 R49 双窗 fresh

- 800：`runs\w5rev15data_r49_800\run.log:1392` `R49 SUMMARY ... pass=111 fail=0`；`:536` VALUES pass=91 fail=0 potCount=25；`:1383` R78 SUN `rootShift=0.0 lastTokenX=52.754 lastViewX=52.754 runtimeDist=7.7800 visibleDist=7.7800 PlayerScale=0.5000 PlayerOpacity=0.3500 expectedScale=0.5000 expectedAlpha=0.3500`；`:1390` R78 COIN `parentOffsetX=0.000 runtimeDist=11.4477 visibleDist=11.4477 AppliedScale=0.572385 AppliedAlpha=0.400669`。
- 1280 wide：同 111/0；`:1383` R78 SUN `rootShift=133.0 lastTokenX=52.754 lastViewX=-80.246 runtimeDist=7.7800 visibleDist=7.7800 PlayerScale=0.5000 PlayerOpacity=0.3500`；`:1390` R78 COIN `parentOffsetX=-133.000 ... AppliedScale=0.572385 AppliedAlpha=0.400669`。
- 两窗 `R49 DIGEST battle=9C054AD5209480E2 len=1068` 同；VIS03 collect 591→arrival 671 latency 80 两窗同。

## 3. 快照 / 旧 golden（独立探针 D、E，双窗同 PASS）

- **D0**：旧 `1-1-reward-landed-r85` parse 成功、`PlantsFirstTickOrder=false`、TargetTick=7163、Battle。
- **D1**：把旧 payload 写进隔离 profile 的 pending-resume 槽 → 实例化真实 `LevelScene` → `_Ready` 走真实 pending-resume：`prompt=True paused=True tick=7163/7163 battle=6125/6125 sun=150/150 plants=2/2 rtFlag=False bridgeLegacy=True`。
- **D2**：`ContinueFromResumePrompt` + 2 次真实 `Step()` → tick 7165；`SaveCurrentLevelResume` 成功；槽 payload parse 后 `TargetTick=7165`、`PlantsFirstTickOrder=false`、**JSON 不含该字段**；runtime flag 仍 false、bridge legacy 仍 true。
- **D3**：用该 recapture 再走真实 `LevelScene` 再次恢复：`prompt=True tick=7165/7165 rtFlag=False bridgeLegacy=True`。
- **E0-E3**：旧 `1-1-card-actions-r14` 最后 plant action `A=999` → 真实 LevelScene 回放被拒 → fail-closed `prompt=False slotCleared=True Phase=Intro tick=0`；fallback `runtime.PlantsFirstTickOrder=True` 且复用 `bridge.PreserveLegacyInsertionTickOrder=False`；继续自然到 Battle(1038) 后 `TryCaptureMidlevelSnapshot` 成功、snap flag=true、JSON 含 `"PlantsFirstTickOrder":true`、bridge 仍 false。
- 与 golden 30/0 与 30 fixture 无字段字面互相独立。

## 4. 5-1 数据 / 能力 / 预览（fresh）

- 独立 parse（`parse-levels.ps1`→`level-parse.txt`）：50 文件；schema **2×8 / 3×42**；cap **true×41 / false×1 / missing×8**。5-1：`schema=3 index=41 area=5 cap=True terrain=roof rows=5 playable=0,1,2,3,4 mode=chooser pool=33 req=6 allowed=[ZOMBIE,CONEHEAD_ZOMBIE,BUNGEE_ZOMBIE] next=5-2 reward=[FLOWER_POT] waves=10 flag=9 first=1800 replay=1800 music=grazetheroof`。
- `5-1.json` SHA256 `3E1D9977BEB6DA832104D85E83B5D6E80DE05F44C5A3448A6C5A8C0C12C048D8`；`actors.json` `1827533A1A4243AB104DFA307866E60945953A2D3EAF0AA2ACFFD6FA528E87DC`（与 REVIEW14 相同）。
- 波次独立重算（`wave-check.out`）：`MISMATCH count=0`、`flagWaves=9`、`start=1800 replay=1800`。
- 真实 5-1 的 chooser pool33/req6/Battle pots25/6 cards 由独立探针 A1–A3 与作者 R49 双窗 111/0 的 VALUES 再次确认（§2.3、§2.5）。

## 5. 旧回归 fresh（本会话自己跑，800×600，隔离 profile）

| tag | 探针 | 实测摘要 | handler exit |
| --- | --- | --- | --- |
| `w5rev15data_r175_800` | R175EndToEndProbe | **37 pass / 0 fail** | 0 |
| `w5rev15data_previewrng45` | PreviewRngR45Probe | `PREVIEWRNG45 DONE checks=80 failures=0` | 0 |
| `w5rev15data_r129pool` | R129PoolPreviewProbe | **405 pass / 0 fail** | 0 |
| `w5rev15data_r119hint` | R119PreviewHintProbe（zh-CN） | **61 pass / 0 fail** locale=zh-Hans | 0 |
| `w5rev15data_r159_410` | R159World4Level410Probe | **61 pass / 0 fail** | 0 |
| `w5rev15data_r131` | R131HitFxLayerProbe | **103 pass / 0 fail** | 0 |
| `w5rev15data_r134` | R134ProjectileRowLayerProbe | **101 pass / 0 fail** | 0 |
| `w5rev15data_r139` | R139HealthOverlayProbe | **160 pass / 0 fail** | 0 |
| `w5rev15data_r92` | R92GraveCoinProbe | `checks=19 pass=19 fail=0` | 0 |
| `w5rev15data_r120zh` | R120ProgressZProbe（zh-CN） | **50 pass / 0 fail** locale=zh-Hans | 0 |

十条全部 `R142 PROBE RUN ... exit=0`，汇总 `run-oldreg.out`；逐日志大小写敏感扫描无真实 FAIL 行（PowerShell `-match '\bFAIL\b'` 会把 `fail=0` 大小写不敏感命中，人工复核这些命中都是 summary 的 `fail=0` 文本）。日志在 `D:\all\项目\DSH工作区\runs\w5rev15data_*\run.log`。

**未跑（诚实边界）**：R105LimbCoords `--case=all` 双窗、R109Wave、R69Dave 本轮未跑（lead 通知「不再扩跑」时基线+独立探针+10 旧回归已完成）；R102/R108/R113/R114 等旧宽屏矩阵亦未跑。R78 报告自述 R105 双窗 51/0 是作者结果，不记作本席 fresh PASS。

## 6. 本轮新方法 / 对抗角度

1. **把 R78 的修复从「被点名的 2 个样本」扩到 5 个 sun 值（10/15/25/50/123，覆盖小于 15、等于锚点、50、123 的 `SunScaleForValue` 分段）× 3 种 coin（Silver/Gold/Diamond）**，每样本真实 spawn→collect→逐 tick 实读 `SunSprite.Player.Scale/Opacity` 或 `CoinSprite.AppliedScale/AppliedAlpha`，并在 800 与 1280-Wide 两进程独立跑、逐值比对末帧。不是只重跑作者已改的 R49。
2. **同一探针逐样本读 `SunSprite.Position` / `CoinSprite.Position` / 计算 visibleDist**，验证「显示空间距离」而不是只验 clamp 常量；wide tokenX−viewX 精确=133（5 个 sun 全样本）、coin 父 Position=−133，800 均 0；visibleDist==runtimeDist（<0.012）。
3. **纯函数边界 sweep**：0.25px 1601 点单调、start=arrive、start<arrive、current<arrive、band 外 0.0001 连续性——都在独立 Core 规则上验证（不依赖 `LevelScene`）。
4. **R76 非采集位置在 R78 后重新确认**（sun Position==token；coin Position 归零、token 不动），专抓 R78 给 CoinSprite 新增 `Position` 赋值可能造成的旧回归。
5. **旧 golden 不只跑 save_golden**：30/30 + 30 fixture 字面扫描；再用旧 `1-1-reward-landed-r85` 走真实 LevelScene pending-resume→Continue→Step→SaveCurrentLevelResume→再次恢复；另用旧的 plant action 拒绝类 late-fail 验证 fallback 的 runtime/bridge flag 与新 capture。
6. **5-1 独立数据 parse + 波次重算 + 真实 chooser/battle 实测**三者交叉（不是只信 R49 的 VALUES）。

## 7. 诚实边界 / 非阻断观察

- 本轮只裁 5-1 的数据/交互/预览与 R78 改动；没有重跑 5-2..5-9、5-10 Boss、5-5 Bungee Blitz 的完整关卡；未做完整自然 10 波通关/奖励结算。seed 只用 20261213、en（R119/R120 为 zh-CN），无 HD/全屏。
- 首次独立探针 `w5rev15data_p800` 得 22 pass / 1 fail：唯一 FAIL 是本席自己的 C1 断言把 `SunSprite.GlobalPosition` 当作 `root+token`；实测 `view.Position=(400,200)` 正确，`GlobalPosition=(620,200)` 是因为到达 Battle 第 1 tick 时 `_entityRoot` 仍在 house-entry/BoardShift 平移（entityOffset 220）。删掉该非产品断言（保留 `Position==token`）后 `w5rev15data_p800b` **23/0**，`w5rev15data_p1280b` **23/0**。首版含错误断言的日志保留在 `runs\w5rev15data_p800\run.log`，不计产品 FAIL。
- R78 中段呈现距离与 800 不完全相同（仅在 arrival band 内精确对齐），见 §2.4；是否要求更严格的中段逐帧一致由 lead/视觉席裁决，本席不把它算新 FAIL（不改 runtime/credit/RNG/tick）。
- `W5Review15DataProbe` 在仓库外 scratch 的 `src` 为 HEAD 逐文件 hash 镜像（仅 obj/bin 构建产物 hash 不同；探针与 `.tscn` 为本轮新增），主仓未改；日志在 `D:\all\项目\DSH工作区\work\runs\w5rev15data_{p800b,p1280b}\run.log`。
- 未对音频/音乐/粒子等非数据面作新判断；未把前十四轮未执行的项冒名 PASS；未将作者 R78 的 R105 结果写成本席 fresh PASS。

## 8. 证据索引

- 仓库内唯一新增：`docs\INDEPENDENT_W5_M1_REVIEW15_DATA_R141.md`（本文件）。
- 基线：`work\w5-review15-data\{build.log,core.log,validate-data.log,coordinate-gate.log,levelid-gate.log,capability-check.log,selftest-1-1.log,save-golden.log,level-parse.txt,wave-check.out,start-git.txt,head.txt}`。
- R49：`D:\all\项目\DSH工作区\runs\w5rev15data_r49_800\run.log`（111/0：:536 VALUES、:1381 VIS03、:1383 SUN、:1390 COIN、:1392 SUMMARY）、`...\runs\w5rev15data_r49_1280\run.log`（同行号 111/0；DIGEST 同）。
- 独立探针：`work\w5-review15-data\scratchproj\src\Dev\W5Review15DataProbe.cs`/`.tscn`；构建 `scratch-build.log`；runner `run-scratch.ps1`；最终日志 `work\runs\w5rev15data_p800b\run.log`、`work\runs\w5rev15data_p1280b\run.log`（均 `R15D SUMMARY ... pass=23 fail=0`；B1 sun×5、B2 coin×3、A1-A4、P0、C1-C2、D0-D3、E0-E3）。
- 旧回归：`runs\w5rev15data_{r175_800,previewrng45,r129pool,r119hint,r159_410,r131,r134,r139,r92,r120zh}\run.log`；汇总 `work\w5-review15-data\run-oldreg.out`。
- 源行（HEAD f38ca99）：`src\Presentation\Actors\SunSprite.cs:46-71`；`src\Presentation\Actors\CoinSprite.cs:69-109`；`src\Level\LevelScene.cs:3182-3329`；`src\Actors\SunCoin.cs:31-41,115-116`；`src\Level\LevelRuntime.Update.cs:159-210`；`src\Level\LevelRuntime.Coins.cs:675-697,756-793`；`src\Core\CoinRules.cs:104-110`；原版 PvZ `Lawn\Coin.cpp:608-731,775-790`。
- 工作树：开工 `git status --short` 为空；写此文件前只有同期 `?? docs\INDEPENDENT_W5_M1_REVIEW15_VISUAL_R141.md`（他席未跟踪）；本席唯一新增为本文件，未改 production/test、未 commit。HEAD=`f38ca9909fd997126631033dd17a752f01e2ff08`。

**最终判定（数据 / 交互 / 预览席，第十五轮）：PASS — 0 个新 FAIL；R78 的宽屏 collected sun/coin scale-alpha 修复在独立双窗多值探针（sun 10/15/25/50/123、coin Silver/Gold/Diamond 末帧）与 R49 双窗 111/0 上均成立；旧 golden 30/0、5-1 数据、10 条旧回归全过。**
