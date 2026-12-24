# W5-M1 第二十二轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：fresh `w5-review22-data`（第二十二轮独立只读；未参与 R49–R85 制作，也未参与前二十一轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review22`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`592a2a63e192e4fef66c88b462bf466e0354a44d`（592a2a6，R85）。开工及写报告前 `git status --porcelain` 为空；本席未改 production/test、未 commit，仓库内只新增本报告（收敛时另有他席未跟踪的 `INDEPENDENT_W5_M1_REVIEW22_MECH_R141.md`，不属本席）。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。环境：Windows 真窗、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile，en，官方 R49 为 800×600 与 1280×720 `-Wide`；HD=false、非全屏、auto_collect=false。
> 已读：FIDELITY_GATES 全文、USER_BUG_LEDGER_W1_W3（§1 K01–K07、§6 V0–V9）、WORLD5_SCOPE（§0–§2、§3.3 摘要）、W5_M1_R49..R85（各轮结论/修复正文；R83/R84/R85 全文）、前 21 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..21}_{DATA,MECH,VISUAL}_R141.md` 的结论 / FAIL / 复核项，以及 R85 的 `HEAD~1..HEAD` diff。

## 0. 结论（先给 lead）

**PASS（数据 / 交互 / 预览席，第二十二轮）— 0 个可复现的新 FAIL。**

HEAD `592a2a6` 的 R85 修复在本席 fresh 双窗数据/交互检查中成立：`PlantDrawHeightOffsetFor` 改用固定 `PlantStackRules.CellColumn(state)`（`src\Presentation\Actors\Actor.cs:454-466`，关键行 `:460`），真实 5-1 **自然波**驱动、真实 SQUASH 卡种在预置 pot(4,row)、不手放僵尸/不覆盖计数器/不造落点盆的情况下，逐 100Hz tick 观测 361 个样本，helper 与真实 `ActorSprite._drawHeightOffsetY` 全程 **-5**（首跨 col5 airborne、DONE_FALLING 落地均 -5）、`_dynamicDrawHeightOffsetY` 全程 **0**；官方 R49 双窗各 **125 pass / 0 fail**，同 digest `9C054AD5209480E2` len1068。R84 固定列重掷亦继续通过（原格盆 rate 0→11.4198，恰一抽 RNG hash）。

本席另用 R85 未覆盖的新角度验证了固定 `mPlantCol` 语义对非移动植物的同一规则：真实 Puff-shroom 种在 col0 预置盆，PlantInitialize 的 `Rand(10)-5` 抖动把 X 落到 **35.0**（旧几何列 -1）；HEAD 仍存 `PlantCellColumn=0`，helper/真实 draw 得 **0**（静态 +5 加盆 -5），旧 X 列公式会错得 **+5**。这条在 R85 的 Squash oracle 中未出现，也未在官方 R49 中出现。

| 本轮 fresh 检查（HEAD 592a2a6） | 实测 | 判定 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug --nologo` | exit0，0 errors | PASS |
| Core tests | **1939 passed / 0 failed / 0 skipped** | PASS |
| CoordinateGate / LevelIdGate | **PASS 202 files / PASS 183 files** | PASS |
| capability `--check` | capability report is current | PASS |
| validate-data | **levels=50 plants=49 zombies=33 ... crossIssues=0** | PASS |
| headless 1-1 selftest | **239 pass / 0 failures** | PASS |
| save golden | **30 pass / 0 failed**（原有 KNOWN-REJECT 2-5-whack-loot-r55 仍在） | PASS |
| 官方 R49 800×600 / 1280×720 Wide | **各 125 pass / 0 fail**；VALUES 91/0；同 digest | PASS |
| 本席新探针 `W5Review22DataProbe` 800 / 1280 Wide | **各 10 pass / 0 fail**，exit0；两窗逐值相同 | PASS |
| R21 数据探针在新 HEAD 重跑 | **10 pass / 0 fail**，exit0 | PASS |
| 50 关 parse / 5-1 十波重算 | 50 JSON 全解析；wave **MISMATCH count=0** | PASS |
| 旧回归 17 条（10 条标准 + 7 条 preview/data 扩展） | 全 exit0；见 §4 | PASS |

**边界**：仅 W5-M1 的 5-1 及本轮指定改动；不是整个 W5、HD/中文 5-1、全屏、真实听感、录屏或全部历史探针的发布签字。

## 1. 改动边界与只读性

- `git show --stat HEAD`：4 files changed，106 insertions / 1 deletion；production 只有 `src\Presentation\Actors\Actor.cs`（6 行，见 diff），另 `src\Dev\R49W5M1Probe.cs`（+50 行 R85 oracle）、`docs\W5_M1_R84.md`、`docs\W5_M1_R85.md`。无数据、测试或其他 production 改动。
- `Actor.cs:460`：`var column = PlantStackRules.CellColumn(state);`。`src\Actors\PlantStackRules.cs:205-212`：`CellColumn(ActorInstance)` 优先 `PlantCellColumn>=0`，未初始化/preview 才回退 `CellColumn(X)`（`PixelToGridXKeepOnBoard`）。`src\Actors\ActorInstance.cs:588-591`：Spawn 初始化时按种植 X 保存固定列（非 plant 或 preview 为 -1）。
- 原版锚点：`PvZ\Lawn\Plant.cpp:111` `mPlantCol = theGridX`；`:165`/`:2749`/`:3941` `PlantDrawHeightOffset(..., mPlantCol, mRow)`；`:3486-3536` 花盆偏移（scale=1 时 Puff/Sun 也是 -5）；`:3574-3580` 该列活盆且非 FLOWERPOT 时加偏移；`:393-400` Puff/Sea-shroom `mX += Rand(10)-5` 是 mPlantCol 固定之后的 mX 抖动。
- 自写 scratch/探针/日志/隔离 profile 全部位于仓库外 `D:\all\项目\DSH工作区\work\w5-review22-data-r141\` 及 `...\runs\w5rev22data_*`；scratch 副本 1051/1051 tracked `src`+`tests` SHA-256 与 HEAD 一致（`verify-hashes.ps1`，mismatch=0 missing=0），额外只含本轮/前轮的仓库外探针源码。仓库内只新增本报告。

## 2. R85 修复的双窗复核

### 2.1 官方 R49W5M1Probe（lead runner，fresh）

| 窗 | 结果 | digest | R85 DRAW |
| --- | --- | --- | --- |
| 800×600（`w5rev22data_r49_800`） | VALUES 91/0；SUMMARY **125/0**；exit0 | `9C054AD5209480E2` len1068 | `firstAirCross=True crossStep=147 crossX=440 crossState=Rising crossHelper=-5 drawHeight=-5 dynamicDrawDelta=0 shadowY=182`；`landingHold=True landStep=185 landX=447 landState=DoneFalling landHelper=-5 drawHeightLand=-5 dynamicDrawDeltaLand=0 shadowYLand=73` |
| 1280×720 Wide（`w5rev22data_r49_1280`） | VALUES 91/0；SUMMARY **125/0**；exit0 | 同上 | 与左列逐值相同（wide=1） |

- 日志：`D:\all\项目\DSH工作区\runs\w5rev22data_r49_800\run.log:535,536,1877,1897,2431`；`...\runs\w5rev22data_r49_1280\run.log:535,536,1877,1897,2431`。
- R85 报告的 125 条包含原 R84/R83/R49 全链，本轮 fresh 双窗均为 125/0，未见旧断言回归。R85 DEBUG 行显示真实节点/sprite 类型为 `PlantActor`/`ReanimActorSprite`（该行仅调试，不断言）。

### 2.2 本席独立 natural-wave 探针（800 与 1280 Wide，各 10/0）

仓库外 scratch 工程新增 `src\Dev\W5Review22DataProbe.cs/.tscn`（不进入主仓/测试集）。不手动 Bridge.Spawn、不写 `_waveCountdown`/`_battleSun`/冷却：5-1 真 Chooser 选中 `[SQUASH, PUFF_SHROOM, SUN_SHROOM, CABBAGE_PULT, PEASHOOTER, BLOVER]`，等 **自然波** 的真实 Z_01 走到 X=469.9662，再用真实 50 起始阳光 `TryPlant(SQUASH,4,3)`（actions 1→2，slot0，Squash H36，盆 H33）。之后每 `rt.Step()` 后调用真实 `ActorSprite` 的 `SyncVisualFrame`，反射只读 helper、sprite 字段与 shadow `Position.Y`。

| 检查 | 800×600（`w5rev22data_p800a`） | 1280×720 Wide（`w5rev22data_p1280`） |
| --- | --- | --- |
| S1 25 个真实预置 P_34 固定列 = 实际 0..4 列 | 25/25 | 25/25 |
| S2 自然目标、真实 50 阳光 | targetRow=3 X=469.9662；sun 50→0；actions 1→2；potRateStart=0 | 同值 |
| S3 首次跨列 airborne | step **223**, state3(Rising), X=**441**, geoCol=5, PlantCellColumn=**4**, pot5=False | 同值 |
| S4 airborne helper / `_drawHeightOffsetY` / dynamic / shadowY | **-5 / -5 / 0 / 186** | 同值 |
| S5 DONE_FALLING hold | step **260**, state5, X=**445**, Y=333, helper/draw **-5/-5**, dyn=0, shadowY=73 | 同值 |
| S5 全生命周期逐 tick（361 样本） | helper[-5,-5]、draw[-5,-5]、maxAbsDyn=**0** | 同值 |
| S6 死亡当点（step **360**） | deathX=445, geoCol5, PlantCellColumn4；potRateBefore=0；potRateAtDeath=**11.4198** == 10+clone.NextFloatRange(5)；hash `F5339CD0556C9937` → `F5339BD0556C9784` == oracle after exactly one draw | 同值 |

- 结论：R85 的固定列高度偏移在整个自然跳跃/落地/死亡前窗口无丢 5px、无 +5 delta 突跳；R84 固定列重掷也继续正确（原 pot(4,3) 得 10..15 的一抽、落点 col5 无盆）。
- 日志：`D:\all\项目\DSH工作区\work\runs\w5rev22data_p800a\run.log:181-188,352-354,366`；`...\w5rev22data_p1280\run.log:181-188,353,366`（OBS/ PASS / SUMMARY 行见引用）。

### 2.3 新角度：非 Squash 的 X 抖动跨列边界（真实 Puff-shroom 在 col0 盆）

- 同一探针 J 场景 fresh 5-1 真 Chooser；关闭波/天光计数只为隔离（不改种植逻辑），真实 `TryPlant(PUFF_SHROOM,0,0)` + `rt.Step()` + `SyncVisualFrame`。
- 实测（800 与 1280 相同）：`X=35.0, Y=169.0`，`PlantCellColumn=0`，`oldGeoCol=PixelToGridX(floor X)=-1`；helper=**0**, real `_drawHeightOffsetY`=**0**, expected=static0(5)+potOff(-5)=**0**；若仍按旧 X 列公式会得 `PlantDrawHeightOffsetAt(row,-1)+无盆=5`（多 5px）。
- 原版：`Plant.cpp:111` 在抖动前固定 mPlantCol=0；`:393-400` 仅 mX+-5；`:3941` 的 Draw 仍传 mPlantCol。故 HEAD 的 0 正确，旧 X 列公式错。该 Puff 边界不在 R85 的 Squash oracle 中，是本席本轮新增验证；R85 的 `CellColumn(state)` 对非移动但 X 抖动的普通植物同样受益，未见 preview 之外副作用。
- 日志：`w5rev22data_p800a\run.log:352-354`；`w5rev22data_p1280\run.log:353`（J1 PASS）。

### 2.4 R21 数据探针重跑（旧链保持）

`W5Review21DataProbe.tscn` 在 HEAD 592a2a6 的 scratch 工程重跑 800×600：**10 pass / 0 fail**，exit0（`work\runs\w5rev22data_prev21_800\run.log:523`）。其中固定列、腾空中真实 midlevel 快照/JSON/fresh-runtime replay、原 pot 重掷 oracle、covered pot 冻结及 shovel 解冻均继续通过。

## 3. 全 50 关数据 / 5-1 波次（fresh）

- `parse-levels.out`：`TOTAL files=50`；schema `2x8,3x42`；cap true=41 false=1 missing=8（5-2..5-9 仍待迁移）；50 JSON 全解析。5-1 `schema=3 cap=true`、pool33/required6、CABBAGE_PULT 在池/FLOWER_POT 不在池（`pool contains FLOWER_POT=False CABBAGE_PULT=True`）、预置花盆由真窗探针/官方 R49 每窗 25 个、奖励 `FLOWER_POT`（官方 R49 VALUES awardSeed=FLOWER_POT，savedLevel=42）。
- `5-1.json SHA256=3E1D9977BEB6DA832104D85E83B5D6E80DE05F44C5A3448A6C5A8C0C12C048D8`；`actors.json SHA256=1827533A1A4243AB104DFA307866E60945953A2D3EAF0AA2ACFFD6FA528E87DC`（与评审18..21同）。HEAD 无数据文件改动（`git show --stat HEAD`）。
- `wave-check.out`：5-1 十波 base/flag/plain/afterFlag/intro/forced/missing 重算 `MISMATCH count=0`；flagWaves=9；first=1800 replay=1800；w5/w9 intro/forced 含 BUNGEE_ZOMBIE，w9 forced=4×ZOMBIE+FLAG_ZOMBIE+BUNGEE_ZOMBIE；missing=CONEHEAD_ZOMBIE（既有表）。

## 4. 旧 golden / 旧回归（全部 fresh，未并发）

### 4.1 标准旧回归 10 条

`work\w5-review22-data-r141\run-oldreg22.ps1`，串行跑，`oldreg-console.out` 全部 exit0：

| 探针 | 实测摘要 | exit |
| --- | --- | ---: |
| R80CoinRenderProbe | `checks=47 pass=47 fail=0` | 0 |
| R74PunctZProbe --case=all | `checks=262 pass=262 fail=0` | 0 |
| R105LimbCoordsProbe --case=all | `checks=51 failures=0` | 0 |
| R60SunCardProbe | `checks=71 failures=0 skipped=0 windowed=True` | 0 |
| R92GraveCoinProbe | `checks=19 pass=19 fail=0` | 0 |
| R72CoinClickProbe | `checks=67 pass=67 fail=0` | 0 |
| R66CoinsProbe | `checks=48 pass=48 fail=0` | 0 |
| R139HealthOverlayProbe（en） | `pass=160 fail=0`（本轮未复现 R21 的一次像素阈值波动；本轮为单独/串行运行） | 0 |
| R120ProgressZProbe（zh-CN） | `locale=zh-Hans ... pass=50 fail=0` | 0 |
| SunflowerR21LiveProbe（既有参数） | `checks=22 failures=0` | 0 |

### 4.2 preview/data 扩展旧回归 7 条（fresh）

`run-extraprobes22.ps1`，`extraprobes-console.out` 全部 exit0：

| 探针 | 实测摘要 | exit |
| --- | --- | ---: |
| R175EndToEndProbe | `pass=37 fail=0`（4-10 true run → 奖励 CABBAGE_PULT → Continue 到真 5-1） | 0 |
| PreviewRngR45Probe | `checks=80 failures=0`（7 seeds，真实 preview RNG/位置） | 0 |
| R129PoolPreviewProbe | `pass=405 fail=0`（3-1..3-10 选卡/预览真实窗口） | 0 |
| R119PreviewHintProbe（zh-CN） | `pass=61 fail=0`（宽屏预览提示） | 0 |
| R131HitFxLayerProbe | `pass=103 fail=0`（行命中特效层） | 0 |
| R134ProjectileRowLayerProbe | `pass=101 fail=0`（弹道行层） | 0 |
| R159World4Level410Probe | `pass=61 fail=0`（4-10 Stormy Night→5-1 链路数据） | 0 |

旧 golden 由 §0 的 save-golden 30/0 覆盖；`R80`/`R74` 等旧 oracle 全绿。无旧失败被跳过/改写、无 test-only 修改。

## 5. 前轮 FAIL 收敛核对

- **REVIEW21-MECH-01 / VIS-01（Squash 跳列丢 -5px）**：官方 R49 双窗 R85 AIR/landing 均 -5，dynamic0；本席自然波 361 tick helper/draw 全程 -5、dynamic0（w441/445、shadow186/73），关闭。
- **REVIEW20-MECH-01（固定列重掷）**：官方 R49 和本席 S6 rate 0→11.4198 == oracle、hash 恰一抽、PlantCellColumn4/deathGeo5；R21 数据探针重跑 10/0 含 midflight 快照/replay，保持关闭。
- **REVIEW20-VIS-01（covered pot 呈现冻结）**：R21 数据探针的新 HEAD 重跑 10/0 覆盖覆盖冻结与 shovel 解冻，保持关闭。
- 更早的 R19/R17/R16/R15/R12/R13/R11/R10 等修复所依赖的旧探针（R49 双窗、R105/R74/R80/R60/R66/R72/R92/R139/R120zh/R175/R129/R131/R134/R159/R119 等）本轮 fresh 全过；未发现 R85 引入数据/交互/预览回归。

## 6. 诚实边界 / 未证

- 未跑 HD=true、全屏、CN 的 5-1、真实听感/波形、整段录屏、全 50 关真窗通关；5-2..5-10 仍 pending，不作已验。
- 本席新探针 800 与 1280 Wide 都跑了（10/0 ×2），但只覆盖 5-1 的 Squash 自然波与 Puff col0 jitter；未逐帧像素截图对比（R85 的断言用真实节点字段；截图/像素非本轮新增）。
- 未重跑全部历史探针（如 R102/R108/R113/R114/R119Mower/R127/R72 之外整批宽屏/高分辨率矩阵）；只跑 §4 的 17 条 + baseline + R21 旧探针。
- **范围外静态旁见（不计本轮 W5-M1 FAIL、未真窗复现）**：`src\Presentation\Actors\Actor.cs:480` 的 `ApplyPoolFloatingOffset` 仍用 `State.X` 取列；它只在池/水行影响 ±2px 浮动呈现，5-1 屋顶不可达且非 R85 改动。`PlantZombieActors.cs:582` 的 bungee 持有植物 roof col≤4 判定同样仍用 State.X 几何；静态看对不移动的持有植物无差，本轮未把两者扩成新 FAIL。
- 未修改 production/test、未 commit。仓库内仅新增本报告；其他席位若有未跟踪报告不属本席产物。

## 7. 复现 / 证据索引

- 主报告：`docs\INDEPENDENT_W5_M1_REVIEW22_DATA_R141.md`。
- Baseline：`work\w5-review22-data-r141\{build.log,core.log,coordinate-gate.log,levelid-gate.log,capability-check.log,validate-data.log,selftest-1-1.log,save-golden.log}`。
- 官方 R49：`runs\w5rev22data_r49_800\run.log`、`runs\w5rev22data_r49_1280\run.log`（125/0；VALUES/DIGEST/R85 行见 §2.1）。
- 独立探针：`work\w5-review22-data-r141\scratchproj\src\Dev\W5Review22DataProbe.cs/.tscn`（本轮新增，仓库外）；runner `work\w5-review22-data-r141\run-scratch.ps1`；日志 `work\runs\w5rev22data_p800a\run.log`、`work\runs\w5rev22data_p1280\run.log`（各 10/0）。R21 探针重跑：`work\runs\w5rev22data_prev21_800\run.log`（10/0）。
- 数据：`work\w5-review22-data-r141\{parse-levels.out,wave-check.out}`；脚本 `parse-levels.ps1`、`wave-check.ps1`。
- 旧回归：`work\w5-review22-data-r141\oldreg-console.out`、`extraprobes-console.out`；日志 `runs\w5rev22data_{r80_800,r74_800,r105_800,r60_800,r92_800,r72_800,r66_800,r139_800,r120zh_800,sun21c_800,r175_800,previewrng45,r129pool,r119hint,r131,r134,r159_410}\run.log`。
- 原版锚点：`PvZ\Lawn\Plant.cpp:111,165,393-400,2749,3486-3536,3574-3580,3941`；项目锚点：`src\Presentation\Actors\Actor.cs:454-466`、`src\Actors\PlantStackRules.cs:205-212`、`src\Actors\ActorInstance.cs:588-591`、`src\Dev\R49W5M1Probe.cs:2025-2094`。

**最终判定（第二十二轮数据 / 交互 / 预览席）：PASS — 0 个可复现新 FAIL。** R85 固定列高度修复在官方 R49 双窗与自然波 361 tick 全生命周期逐值成立；Puff col0 抖动边界的新角度也验证固定 mPlantCol 正确；Core 1939/0、golden 30/0、50 关数据/波次、17 条旧回归全部绿。
