# W5-M1 第二十三轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：fresh `w5-review23-data`（第二十三轮独立只读；未参与 R49–R86 制作，也未参与前二十二轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review23`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`38d3ce277a8812ec4d05a14b0e7bee9c458c5817`（38d3ce2，R86）。开工时 `git status --porcelain` 为空；收敛时另有他席未跟踪的 `INDEPENDENT_W5_M1_REVIEW23_MECH_R141.md`、`INDEPENDENT_W5_M1_REVIEW23_VISUAL_R141.md`，不属本席；本席未改 production/test、未 commit，仓库内只新增本报告。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。环境：Windows 真窗、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile，en，800×600 与 1280×720 `-Wide`；HD=false、非全屏、auto_collect=false。下称 `work`=`D:\all\项目\DSH工作区\work`，`runs`=`D:\all\项目\DSH工作区\runs`。
> 已读：FIDELITY_GATES 全文、USER_BUG_LEDGER_W1_W3（§1 K01–K07、§6 V0–V9）、WORLD5_SCOPE（§0–§2、§3.2/§3.3 摘要）、W5_M1_R49..R86（各轮标题/结论/修法摘要，R86 全文）、前 22 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..22}_{DATA,MECH,VISUAL}_R141.md` 的结论 / FAIL / 复核项，以及 R86 的 `HEAD~1..HEAD` diff。

## 0. 结论（先给 lead）

**PASS（数据 / 交互 / 预览席，第二十三轮）— 0 个可复现的新 FAIL。**

HEAD `38d3ce2` 的 R86 修复（Squash 屋顶落地 `dust_squash` 的 Y 原点应为 `mY+69`，非屋顶仍 `mY+80`）在本席 fresh 双窗与独立自然波探针中成立：

- 生产分支：`src\Actors\SquashComponent.cs:313-315`，`var landOffsetY = context.Host.Terrain == TerrainKind.Roof ? _roofLandParticleOffsetY : _landParticleOffsetY;` → `ReportParticle(_landParticle, actor.X + _landParticleOffsetX, actor.Y + landOffsetY, RowBandZ.Dust(actor.Row))`；数据 `src\Data\GameData\actors.json:2224` `"roofLandParticleOffsetY": 69`（`landParticleOffsetY` 仍 80、X 40、Z 4）；`src\Actors\ComponentParameterRules.cs:115` allowlist 已含该键。实时 `Host.Terrain`= `src\Level\ActorSceneBridge.cs:725` 的 `_host?.Layout.Terrain`，不是关卡 id。
- 原版锚点：PvZ `Lawn\Plant.cpp:1569-1570` `aOffsetY = mBoard->StageHasRoof() ? 69.0f : 80.0f; AddPvzpParticle(mX+40, mY+aOffsetY, mRenderOrder+4, PARTICLE_DUST_SQUASH)`；`Lawn\Board.cpp:8729-8732` `StageHasRoof()` = bg5/bg6。
- 官方 R49W5M1Probe（lead runner，fresh）800×600 与 1280×720 Wide 各 **126 pass / 0 fail**，VALUES **91/0**，battle digest 同 `9C054AD5209480E2` len1068。R86 true-window 行两窗一致：`landStep=185 actorX=447 actorY=248 dustFound=True dustCount=1 center=(487,317) expected=(487,317) oldWrongY=328 dustZ=275`（`RowBandZ.Dust(2)`）。
- 本席独立自然波探针（仓库外 scratch，新 seed 20261224 / 20261231，不手放actor、不改计数器/阳光）：5-1 真 Chooser→真 SQUASH 卡在 pot(4,row) 用真实 50 阳光种植，落地当刻读场景真实 `ParticleEffectNode.State.CenterX/CenterY`。seed 20261224：actor=(443,163) row1 → **dust=(483,232)** = `mX+40`,`mY+69`（旧 `mY+80` 会得 243），`ZIndex=175=RowBandZ.Dust(1)`，落地前 dust=0、落地恰 1 个、2 ticks 后中心不变；800 与 1280 Wide 逐值相同，各 **13/0**。seed 20261231：actor=(450,333) row3 → **dust=(490,402)**，`z=375=RowBandZ.Dust(3)`，**13/0**。
- 本席换地形的双向真窗：fresh 3-2（Pool，非屋顶）真 Chooser→真 SQUASH 在陆行 row5（`Host.IsWaterRow=false`）落地，actor=(444,513) → 真实 dust **=(484,593)** = `mX+40`,`mY+80`（屋顶 69 会得 582），`z=575=RowBandZ.Dust(5)`，800 与 1280 Wide 相同；seed 20261231 actor=(452,513)→(492,593)，z575。即 R86 的 terrain 分支不回归非屋顶；LevelIdGate 仍 PASS 183 文件。
- 加载后的数据：P_18 是唯一拥有 `squash` 组件的 actor；P_18.squash `landParticle=dust_squash`、`landParticleOffsetX=40`、`landParticleOffsetY=80`、`roofLandParticleOffsetY=69`、`landParticleZOffset=4`；water 字段未改（`pool_splash`、-11、20、1）。
- 基线全绿：build exit0（0 errors / 0 warnings）；Core **1940 passed / 0 failed / 0 skipped**；CoordinateGate PASS 202、LevelIdGate PASS 183；capability current；validate-data `levels=50 plants=49 zombies=33 ... crossIssues=0`；1-1 selftest **239/0**；save golden **30 pass / 0 fail**（既有 KNOWN-REJECT `2-5-whack-loot-r55` 仍在）；全 50 关解析 50/50；5-1 十波重算 MISMATCH=0；17 条旧回归 + R21 数据探针 10/0 全 exit0。

| 本轮 fresh 检查（HEAD 38d3ce2） | 实测 | 判定 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug --nologo` | exit0，0 errors / 0 warnings | PASS |
| Core tests | **1940 passed / 0 failed / 0 skipped** | PASS |
| CoordinateGate / LevelIdGate | **PASS 202 files / PASS 183 files** | PASS |
| capability `--check` | capability report is current | PASS |
| validate-data | **levels=50 plants=49 zombies=33 ... crossIssues=0** | PASS |
| headless 1-1 selftest | **239 pass / 0 failures** | PASS |
| save golden | **30 pass / 0 failed**（原有 KNOWN-REJECT 在） | PASS |
| 官方 R49 800×600 / 1280×720 Wide | **各 126 pass / 0 fail**；VALUES 91/0；同 digest | PASS |
| 本席新探针 `W5Review23DataProbe`（seed 20261224）800 / 1280 Wide | **各 13 pass / 0 fail**，exit0；两窗逐值相同 | PASS |
| 本席新探针 seed 20261231 800×600 | **13 pass / 0 fail**，exit0；row3 | PASS |
| R21 数据探针（`W5Review21DataProbe`）在新 HEAD 重跑 | **10 pass / 0 fail**，exit0 | PASS |
| 50 关 parse / 5-1 十波重算 | 50 JSON 全解析；wave **MISMATCH count=0** | PASS |
| 旧回归 17 条（10 标准 + 7 preview/data 扩展） | 全 exit0；见 §4 | PASS |

**边界**：仅 W5-M1 的 5-1 及本轮指定 R86 改动；不是整个 W5、HD/中文 5-1、全屏、真实听感、录屏或全部历史探针的发布签字。

## 1. 改动边界与只读性

- `git show --stat HEAD`：7 files changed，129 insertions(+) / 4 deletions(-)。`git diff --name-only HEAD~1 HEAD`：`docs/W5_M1_R85.md`（R86 指针）、`docs/W5_M1_R86.md`（新）、`src/Actors/ComponentParameterRules.cs`、`src/Actors/SquashComponent.cs`、`src/Data/GameData/actors.json`、`src/Dev/R49W5M1Probe.cs`、`tests/PVZGodotZP.Core.Tests/World3SquashR116Tests.cs`。`git diff --check HEAD~1 HEAD` exit0。R86 未改 `src/Data/Levels/5-1.json`，data 只多 `actors.json` 的 `roofLandParticleOffsetY` 一行。
- 生产改动只有 3 处：`SquashComponent.cs`（+私有字段/构造读取/`Land()` 按 `Host.Terrain==Roof` 选 Y），`ComponentParameterRules.cs:115` allowlist，`actors.json:2224` 数据 69；其它为 probe/test/docs。
- 原版/项目锚点：PvZ `Lawn\Plant.cpp:1569-1570`、`Lawn\Board.cpp:8729-8732`；项目 `SquashComponent.cs:74,122,313-315`、`actors.json:2224`、`ComponentParameterRules.cs:115`、`ActorSceneBridge.cs:725`、`tests\...\World3SquashR116Tests.cs:88,319-357`。
- 自写 scratch/探针/日志/隔离 profile 全在仓库外 `work\w5-review23-data-r141\`、`work\runs\w5rev23data_*`、`runs\w5rev23data_*`；scratch `src`+`tests` 1051 个 tracked 文件与 HEAD 的 SHA-256 比对 `compared=1051 mismatch=0 missing=0`（`work\w5-review23-data-r141\verify-hashes.out`）；额外只含前轮已存档的 R21 探针源码与本轮 `W5Review23DataProbe.cs/.tscn` 及 `.uid`（均不入主仓）。
- 本席未改 production/test、未 commit。收敛时仓库内其它两个未跟踪报告是他席产物；本席只新增本报告。

## 2. R86 修复的双向真窗复核

### 2.1 官方 R49W5M1Probe（lead runner，fresh）

| 窗 | 结果 | digest | R86 ROOF DUST 行 |
| --- | --- | --- | --- |
| 800×600（`w5rev23data_r49_800`） | VALUES 91/0；SUMMARY **126/0**；exit0 | `9C054AD5209480E2` len1068 | `landStep=185 actorX=447 actorY=248 dustFound=True dustCount=1 center=(487,317) expected=(487,317) oldWrongY=328 dustZ=275` |
| 1280×720 Wide（`w5rev23data_r49_1280`） | VALUES 91/0；SUMMARY **126/0**；exit0 | 同上 | 与左列逐值相同（wide=1） |

- 日志：`runs\w5rev23data_r49_800\run.log:257,535,1877,1899`；`runs\w5rev23data_r49_1280\run.log:257,535,1877,1899`（DIGEST / VALUES / R86 ROOF DUST / SUMMARY）。
- R86 行是真实 5-1 fresh `SQUASH` 真卡种预置 pot(4,2) → 自然 LOOK/PRE_LAUNCH/RISING/FALLING 的落地步；作者在 R49 探针中从真实场景 `FindChildren("ParticleEffect_dust_squash*")` 读 `ParticleEffectNode.State.CenterX/CenterY` 与 ZIndex（本轮只读）。R49 126 条包含 R84/R85/R83 及更早全链断言，全部 0 fail。

### 2.2 本席独立自然波探针（800 与 1280 Wide，各 13/0）

仓库外 scratch 新增 `src\Dev\W5Review23DataProbe.cs/.tscn`。不手放僵尸、不写 `_waveCountdown`/`_battleSun`：5-1 真 Intro→真 Chooser→真 Battle，选 `[SQUASH, PUFF_SHROOM, SUN_SHROOM, PEASHOOTER, CHOMPER, SNOW_PEA]`（`ConfirmChooser` 真选卡），等自然波真实僵尸到 X∈[430,470]，再用真实初始 50 阳光 `TryPlant(SQUASH,4,row)`（actions 1→2，slot0）。从种植到落地逐 tick `rt.Step()`；在首次 `StateDoneFalling` 的同一 tick 扫描场景真实 `ParticleEffectNode`(`Name=ParticleEffect_dust_squash_0`, `State.Name=dust_squash`)。

| seed | 窗 | 落地步 / actor X,Y,row | 真实 `State.Center` | 期望 `(mX+40,mY+69)` | 旧 `+80` 错值 | Z | preDust→count | 结果 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 20261224 | 800×600 | 306 / (443,163) row1 | **(483,232)** | (483,232) | (483,243) | 175 = `RowBandZ.Dust(1)` | 0→1 | 13/0 |
| 20261224 | 1280×720 Wide | 306 / (443,163) row1 | **(483,232)** | (483,232) | (483,243) | 175 | 0→1 | 13/0 |
| 20261231 | 800×600 | 226 / (450,333) row3 | **(490,402)** | (490,402) | (490,413) | 375 = `RowBandZ.Dust(3)` | 0→1 | 13/0 |

- 三跑均断言：`State.Center` 与 `(actor.X+40, actor.Y+69)` 差 <0.01；与 `(actor.Y+80)` 差 >10；`ZIndex==RowBandZ.Dust(row)`；落地前无 dust；落地恰 1 个；落地后 2 ticks 中心与 Z 不变（`after2=(483,232)`/`(490,402)`）；落点 X≥440、`PlantCellColumn` 仍 4（跨列后固定列不变）。
- 日志：`work\runs\w5rev23data_p800b\run.log:181,305,323`；`work\runs\w5rev23data_p1280\run.log:181,305,323`；`work\runs\w5rev23data_p800s2b\run.log:182,307,325`（R-land/G-land/SUMMARY）。
- 这补足了作者 R49 只测 row2 的维度：row1/row2/row3 三类行 Y（163/248/333）分别观测到 `dustY=actorY+69`（232/317/402），Z 分别 175/275/375。

### 2.3 真实非屋顶（3-2 Pool）回归：+80 不变

同探针 G 块 fresh `3-2` 真 Intro/Chooser/Battle（`bridge.Terrain==Pool`，`IsWaterRow(2)=IsWaterRow(3)=True`、row0=False），选真卡 `SQUASH` 等自然 zombie 到 X∈[430,470] 且在陆行（跳过 2/3 水行），真实 `TryPlant(SQUASH,4,row5)`（先记录 50 阳光/动作，真种植 50→0、actions 1→2）。

| seed | 窗 | 落地步 | actor X,Y,row | 真实 dust Center | 期望 `+80` | 屋顶 `+69` 会错得 | Z | 结果 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 20261224 | 800×600 | 235 | (444,513) row5 | **(484,593)** | (484,593) | (484,582) | 575=`Dust(5)` | 13/0 |
| 20261224 | 1280×720 Wide | 235 | (444,513) row5 | **(484,593)** | (484,593) | (484,582) | 575 | 13/0 |
| 20261231 | 800×600 | 246 | (452,513) row5 | **(492,593)** | (492,593) | (492,582) | 575 | 13/0 |

- 断言 `Host.IsWaterRow(landRow)==false`（确实走地面 dust，不是水花分支），且 dust 中心与 `(mX+40,mY+80)` 一致（<0.01）、与 `+69` 差 >10。是数据 + 活 `Host.Terrain` 分支，不按关卡 id（LevelIdGate PASS 183）。
- 日志：`w5rev23data_p800b\run.log:305`、`w5rev23data_p1280\run.log:305`、`w5rev23data_p800s2b\run.log:307`；`G2`/`G3` PASS 详情见各 `run.log`。

### 2.4 数据/参数面（加载后的真实数据）

- `ActorCatalog.LoadEmbedded()` 实测：P_18 `squash` 的 `landParticle=dust_squash`、`landParticleOffsetX=40`、`landParticleOffsetY=80`、`roofLandParticleOffsetY=69`、`landParticleZOffset=4`、`waterLandParticle=pool_splash`、`waterLandParticleOffsetX=-11`、`waterLandParticleOffsetY=20`、`waterLandParticleZOffset=1`。
- 全 catalog 只有 P_18 拥有 `squash` 组件（`owners=[P_18]`）→ 没有别的 actor 静默吃默认 69。
- `git diff HEAD~1 HEAD -- src/Data/GameData/actors.json` 仅 `+ "roofLandParticleOffsetY": 69,` 一行；`actors.json` SHA256 由评审22 的 `1827533A...` 变为 `F8E9CE6B1846AEA2248C6E9D269B15AAEC29A71104160F1EA1365719B57FB072`（同一文件仅加该键）；`5-1.json` SHA256 保持 `3E1D9977BEB6DA832104D85E83B5D6E80DE05F44C5A3448A6C5A8C0C12C048D8`。

## 3. 全 50 关数据 / 5-1 波次（fresh）

- `work\w5-review23-data-r141\level-parse.txt`（60 行）：`TOTAL files=50`；schema `2x8,3x42`；cap true=41 false=1 missing=8（5-2..5-9 仍 pending）；50 JSON 全解析。`5-1.json schema=3 index=41 area=5 cap=True terrain=roof rows=5 playable=0,1,2,3,4 mode=chooser pool=33 req=6 allowed=[ZOMBIE,CONEHEAD_ZOMBIE,BUNGEE_ZOMBIE] next=5-2 reward=[FLOWER_POT] waves=10 flag=9 first=1800 replay=1800 music=grazetheroof`。
- `5-1 pool contains FLOWER_POT=False CABBAGE_PULT=True`；w5 intro/forced `BUNGEE_ZOMBIE`，w9 forced=`ZOMBIE ZOMBIE ZOMBIE ZOMBIE FLAG_ZOMBIE BUNGEE_ZOMBIE`；`parse-levels.out:1-4,11-12` 是控制台摘要；全 50 行见 `level-parse.txt`。
- `work\w5-review23-data-r141\wave-check.out`：5-1 十波 base/flag/plain/afterFlag/intro/forced/missing 重算 **`MISMATCH count=0`**；`flagWaves=9`；`first=1800 replay=1800`；`missing=CONEHEAD_ZOMBIE`（既有表）。

## 4. 旧 golden / 旧回归（全部 fresh，串行，未并发）

### 4.1 基线门禁（`work\w5-review23-data-r141\run-baseline23.ps1`）

| 门禁 | 实测 | 日志 |
| --- | --- | --- |
| build | exit0，0 errors / 0 warnings | `build.log` |
| Core | **1940 passed / 0 failed / 0 skipped**（14s） | `core.log` |
| CoordinateGate | PASS 202 files | `coordinate-gate.log` |
| LevelIdGate | PASS 183 files | `levelid-gate.log` |
| capability --check | capability report is current | `capability-check.log` |
| validate-data | `LEVELS OK levels=50 plants=49 zombies=33 ... crossIssues=0`，exit0 | `validate-data.log` |
| 1-1 selftest | `passes=239 failures=0`，exit0 | `selftest-1-1.log` |
| save golden | `SUMMARY pass=30 fail=0`，exit0；`KNOWN-REJECT 2-5-whack-loot-r55` 仍在 | `save-golden.log` |

### 4.2 标准旧回归 10 条（`run-oldreg23.ps1`，`oldreg-console.out` 全 exit0）

| 探针 | 实测摘要 | exit |
| --- | --- | ---: |
| R80CoinRenderProbe | `checks=47 pass=47 fail=0` | 0 |
| R74PunctZProbe --case=all | `checks=262 pass=262 fail=0` | 0 |
| R105LimbCoordsProbe --case=all | `checks=51 failures=0` | 0 |
| R60SunCardProbe | `checks=71 failures=0 skipped=0 windowed=True` | 0 |
| R92GraveCoinProbe | `checks=19 pass=19 fail=0` | 0 |
| R72CoinClickProbe | `checks=67 pass=67 fail=0` | 0 |
| R66CoinsProbe | `checks=48 pass=48 fail=0` | 0 |
| R139HealthOverlayProbe（en） | `pass=160 fail=0 seed=20261213` | 0 |
| R120ProgressZProbe（zh-CN） | `locale=zh-Hans level=3-1 ... pass=50 fail=0` | 0 |
| SunflowerR21LiveProbe（既有参数） | `checks=22 failures=0` | 0 |

### 4.3 preview/data 扩展旧回归 7 条（`run-extraprobes23.ps1`，`extraprobes-console.out` 全 exit0）

| 探针 | 实测摘要 | exit |
| --- | --- | ---: |
| R175EndToEndProbe | `pass=37 fail=0`（4-10 true run → 奖励 → Continue 真 5-1） | 0 |
| PreviewRngR45Probe | `checks=80 failures=0`（7 seeds，真实 preview RNG/位置） | 0 |
| R129PoolPreviewProbe | `pass=405 fail=0`（3-1..3-10 选卡/预览真窗） | 0 |
| R119PreviewHintProbe（zh-CN） | `pass=61 fail=0 locale=zh-Hans`（宽屏预览提示） | 0 |
| R131HitFxLayerProbe | `pass=103 fail=0`（行命中特效层） | 0 |
| R134ProjectileRowLayerProbe | `pass=101 fail=0`（弹道行层） | 0 |
| R159World4Level410Probe | `pass=61 fail=0`（4-10 Stormy Night→5-1 链路数据） | 0 |

### 4.4 R21 数据探针旧链重跑

`W5Review21DataProbe.tscn`（从评审22 存档复制到本轮 scratch，源码与评审22 相同）在 HEAD 38d3ce2 的 scratch 重跑 800×600：**10 pass / 0 fail**，exit0（`work\runs\w5rev23data_prev21_800\run.log:523`），含固定列、腾空中真实 midlevel 快照/JSON/fresh-runtime replay、原 pot 重掷 oracle、covered pot 冻结及 shovel 解冻。

## 5. 前轮 FAIL 收敛核对

- **REVIEW22-MECH-01（屋顶 Squash 落地 dust Y 应为 69 而非 80）**：官方 R49 双窗 R86 ROOF DUST 两窗 center=(487,317) = (447,248)+(40,69)、dustCount=1、z=275；本席独立自然波 seed 20261224/20261231 在 row1/row3 得 (483,232)/(490,402)，均 = +40/+69 且 Z=RowBandZ.Dust(row)；旧 +80 值被排除。**关闭**。
- **REVIEW21-MECH-01 / VIS-01（Squash 跳列固定列高度偏移 -5）**：R49 126/0 包含 R85 全链断言；本席自然波落地 `landX=443.0≥440`、`PlantCellColumn=4` 与 `landRow==targetRow` 通过（R5）。**保持关闭**。
- **REVIEW20-MECH-01（固定列重掷）/ REVIEW20-VIS-01（covered pot 冻结）**：R49 126/0 含 R84/R83/R49 全链；R21 数据探针重跑 10/0（midflight 快照/replay、reroll、covered pot/shovel）；旧 goldens 30/0。**保持关闭**。
- **REVIEW19-MECH-01/02、REVIEW16..3 等更早修复**：R49 的 126 条链、R80/R74/R105/R60/R92/R72/R66/R139/R120zh、R175/R129/R131/R134/R159 等本轮 fresh 全绿；未发现 R86 引入数据/交互/预览回归。**无新 FAIL**。

## 6. 诚实边界 / 未证

- 未跑 HD=true、全屏、CN 的 5-1、真实听感/波形、整段录屏、全 50 关真窗通关；5-2..5-10 仍 pending，不作已验。
- 本席探针以真实节点 `State.CenterX/CenterY` + `ZIndex` 为 oracle（与作者 R49 同型的数据面读数），未做人眼/像素差分或截图；本轮重点是数据/交互/预览且 R86 只改 dust 原点偏移。
- 未重跑全部历史探针（如 R102/R108/R113/R114/R119Mower/R127 等整批宽屏/高分辨率矩阵）；只跑 §4 的 17 条旧回归 + baseline + R49 双窗 + 本席探针 4 跑（800/1280/seed2）+ R21 数据探针。
- 本席探针首跑（`w5rev23data_p800`）曾报 1 个自测 FAIL：因在 `TryPlant` 之后才捕获 `beforeSun/beforeActions`（得到 0/2 而非 50/1），系探针测量顺序 bug；已改为 `TryPlant` 前捕获后 `w5rev23data_p800b` 13/0。不是产品 FAIL，未改 production。
- 3-2 真窗 Battle 启动时 Godot stderr 有既有警告 `reanim 'FinalWave': no animations found, adding anim_all`（`BuildFinalWaveBanner`，仅 3-2 出现；与 Squash/dust/R86 无关，3-2 的 FinalWave banner 资源旧状）。未计入本轮 W5-M1 FAIL，仅作范围外旁见。
- 未修改 production/test、未 commit。仓库内只新增本报告；他席未跟踪报告不属本席。

## 7. 复现 / 证据索引

- 主报告：`docs\INDEPENDENT_W5_M1_REVIEW23_DATA_R141.md`。
- Baseline：`work\w5-review23-data-r141\{build.log,core.log,coordinate-gate.log,levelid-gate.log,capability-check.log,validate-data.log,selftest-1-1.log,save-golden.log,verify-hashes.out}`；脚本 `run-baseline23.ps1`。
- 官方 R49：`runs\w5rev23data_r49_800\run.log`、`runs\w5rev23data_r49_1280\run.log`（各 126/0；DIGEST/VALUES/R86 行见 §2.1）。
- 独立探针：`work\w5-review23-data-r141\scratchproj\src\Dev\W5Review23DataProbe.cs/.tscn`（本轮新增，仓库外）；runner `work\w5-review23-data-r141\run-scratch.ps1`；日志 `work\runs\w5rev23data_p800b\run.log`（13/0）、`work\runs\w5rev23data_p1280\run.log`（13/0）、`work\runs\w5rev23data_p800s2b\run.log`（seed2，13/0）。
- 数据：`work\w5-review23-data-r141\level-parse.txt`（全 50 行）、`parse-levels.out`、`wave-check.out`；脚本 `parse-levels.ps1`、`wave-check.ps1`；hash 验证 `verify-hashes.out`。
- 旧回归：`work\w5-review23-data-r141\oldreg-console.out`、`extraprobes-console.out`；各日志 `runs\w5rev23data_{r80_800,r74_800,r105_800,r60_800,r92_800,r72_800,r66_800,r139_800,r120zh_800,sun21c_800,r175_800,previewrng45,r129pool,r119hint,r131,r134,r159_410}\run.log`。
- R21 数据探针：`work\runs\w5rev23data_prev21_800\run.log:523`（10/0）。
- 原版锚点：PvZ `Lawn\Plant.cpp:1569-1570`、`Lawn\Board.cpp:8729-8732`；项目 `src\Actors\SquashComponent.cs:74,122,313-315`、`src\Data\GameData\actors.json:2224`、`src\Actors\ComponentParameterRules.cs:115`、`src\Level\ActorSceneBridge.cs:725`、`tests\PVZGodotZP.Core.Tests\World3SquashR116Tests.cs:88,319-357`、`src\Dev\R49W5M1Probe.cs:2029-2088`。

**最终判定（第二十三轮数据 / 交互 / 预览席）：PASS — 0 个可复现新 FAIL。** R86 屋顶 Squash 落地 dust 的 Y 偏移 69 在官方 R49 双窗与独立自然波 row1/row3 真实节点读数成立；真实非屋顶 3-2 Pool 陆行仍 +80；数据 allowlist/参数、Core 1940/0、golden 30/0、全 50 关数据/5-1 波次、17 条旧回归 + R21 数据探针全部绿。
