# W5-M1 第十轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：fresh `w5-review10-data`（第十轮独立只读验证；未参与 R49–R66 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review10`。
> 项目：`D:\all\项目\PVZGodotZP`；HEAD=`7a9361ffb9448eae6d3e9f29bee0bb74f6d78899`（7a9361f，第九轮三席 PASS 的文档提交）。开工 `git status --short` 为空；`git diff --name-only f466c9b..HEAD` 只有第九轮三份 docs，`-- src tests tools` 为 0 文件 → 产品/测试/工具源码与第九轮通过快照相同。本席未改 production/test、未 commit；仓库内只新增本报告。
> 原版证据：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。作者 runner：`D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1`。
> 环境：Windows 真实窗口（非 headless）、`--mute`、隔离 APPDATA/profile、seed=20261213、en、800×600 与 1280×720 `-Wide`（可见 1066×600），无 HD；旧回归 R119 / R120 为 zh-CN。

## 0. 结论（给 lead）

**PASS（数据 / 交互 / 预览席位；在已执行范围内 0 个新 FAIL）。** 本轮作为 fresh 第十轮，没有引用前九轮结果代替实跑：基线、作者 R49W5M1Probe 双窗、十条旧回归全部本会话重跑。上轮叫停未完成的 **R139 / R92 / R120 zh-CN 已补齐并全绿**。HEAD 相对第九轮仅有 docs 变更，本席也未找到新的数据/交互/预览偏差。

| 项目 | 本轮 fresh 实测 | 判定 |
| --- | --- | --- |
| 作者 `R49W5M1Probe` 800×600 | exit0，**92 pass / 0 fail**；VALUES pass=81 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True；digest `9C054AD5209480E2` len=1068 | PASS |
| 同 1280×720 `-Wide -NoBuild` | exit0，**92 pass / 0 fail**；同 VALUES 字段、同 digest；可见 1066×600 / 窗口 1280×720 | PASS |
| 5-1 数据 / cap / cap / 奖励 / 路由边界 | 独立 parse：50 关 schema v2×8 / v3×42，cap true×41 / false×1 / 缺省×8；5-1 池33（含 CABBAGE_PULT、不含 FLOWER_POT）、required6、allowed3、reward FLOWER_POT、next 5-2；只有 5-1 在第五区可路由 | PASS |
| 5-1 波次预算独立重算 | 按 PvZ `Board.cpp:677-754` 从 5-1 JSON 重算 10 波 base/flag/plain/afterFlag/intro/forced/missing：**MISMATCH count=0** | PASS |
| 基线 | build exit0（0 warnings / 0 errors）；Core **1929/0**；validate levels50 / crossIssues0；CoordinateGate PASS 202 files / LevelIdGate PASS 183 files；CapabilityReport current；1-1 selftest **239/0**；golden **30/0** | PASS |
| 旧回归（本轮 fresh 800×600，zh-CN 已注明） | R175 **37/0**；PreviewRngR45 **80/0**；R129PoolPreview **405/0**；R119PreviewHint（zh-CN）**61/0**；R159World4Level410 **61/0**；R131HitFxLayer **103/0**；R134ProjectileRowLayer **101/0**；**R139HealthOverlay 160/0**；**R92GraveCoin 19/19**；**R120ProgressZ（zh-CN）50/0** | PASS |
| 新 FAIL | 未发现（已执行范围） | 0 |

## 1. 本轮 fresh 基线（本会话自己跑）

工作目录：`D:\all\项目\DSH工作区\work\w5-review10-data\`。

| 检查 | 实测 | 证据 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` | exit0，0 warnings / 0 errors | `build.log:3-4` |
| `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo` | exit0，**1929 passed / 0 failed** | `core.log:4` |
| Godot headless `--validate-data`（隔离 APPDATA） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=9 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `validate-data.log:11` |
| `CoordinateGate.ps1` / `LevelIdGate.ps1` | PASS 202 files / PASS 183 files | `coordinate-gate.log:1`、`levelid-gate.log:1` |
| `CapabilityReport --check` | exit0，`capability report is current` | `capability-check.log:1` |
| `LevelScene.tscn --level=1-1 --selftest --mute`（隔离） | exit0，**passes=239 failures=0** | `selftest-1-1.log:1378` |
| `tools\save_golden\run-save-golden.ps1`（隔离） | exit0，**GOLDEN SAVE SUMMARY pass=30 fail=0** | `save-golden.log:32` |
| 50 关独立 parse（PowerShell ConvertFrom-Json） | 50 files；schema **2×8 / 3×42**；cap **true×41 / false×1 / missing×8** | `parse-levels.out` / `level-parse.txt` |

## 2. 5-1 数据 / 能力 / 路由 / 奖励（独立读值 + fresh 运行时）

1. **独立 parse（不转述作者）**：`5-1`: schema3, index41, cap=true, terrain roof rows5 playable[0..4], mode chooser, pool=33, req=6, allowed=`ZOMBIE,CONEHEAD_ZOMBIE,BUNGEE_ZOMBIE`, next=`5-2`, reward=`[FLOWER_POT]`, waves=10, flagWaves=`9`, first=1800, replay=1800, music=`grazetheroof`；池含 `CABBAGE_PULT`、不含 `FLOWER_POT`；`intro` duration 8380 / houseLabel `PLAYERS_ROOF` / types `[Z_01,Z_02,Z_21]` / capacity10；`background5.jpg` offsetX −220；`seedBankSlots=6`；`lawn.mowerEntryTicks=550`；`readySetPlant.durationTicks=1830`；`dave.first-1201`。
2. **数据未漂移**：`git diff --name-only 4bab99a..HEAD -- src/Data/Levels` 只有 `src/Data/Levels/5-1.json`；`5-1.json SHA256=3E1D9977BEB6DA832104D85E83B5D6E80DE05F44C5A3448A6C5A8C0C12C048D8`，`actors.json SHA256=1827533A1A4243AB104DFA307866E60945953A2D3EAF0AA2ACFFD6FA528E87DC`（与前轮同）。
3. **cap/路由边界**：`docs/CURRENT_CAPABILITIES.md:19-23` 50/41 可路由/9 待迁移；独立 parse 计数一致；`CapabilityReport --check` current。fresh R49 800 日志 `run.log:20`：`impl5=[5-1] impl52=False impl510=False`；5-2..5-9 仍 v2 pending，5-10 仍 v3 cap=false，未冒认。
4. **fresh 运行时（R49 双窗）**：`R49 PASS 5-1 data ... | schema=3 cap=True terrain=roof bg=background5.jpg/-220 slots=6`（`:16`）；`R49 PASS 5-1 chooser pool 33 required6 includes CABBAGE_PULT not FLOWER_POT ...`（`:17`）；Chooser 实际进入 `pool=33 required=6 grid=5x8 slots=40`（`:112`）；确认后 `phase=Battle ... pots=25 music=grazetheroof`（`:253`）；裸屋顶 Cabbage 提示 `ADVICE_PLANT_NEED_POT1` = `You can only plant in flower pots`（`:260`），Spikeweed `ADVICE_PLANTING_NEEDS_GROUND` = `Spikeweeds can only be planted on solid ground`（`:261`）。
5. **预览（fresh，seed 20261213）**：`run.log:76` count=9, candidates=18/19, candidateCounts=[Z_01:12,Z_02:5,Z_21:1], slots=`[(4,2)@1056,250;(2,3)@951,318;(2,1)@944,151;(2,0)@942,65;(0,3)@834,304;(1,1)@892,165;(2,4)@940,406;(0,1)@827,141;(0,0)@950,50]`；`:105` PASS：无普通僵尸占 roof 禁格 (0,0)、roof 修正坐标、Bungee 固定 (950,50) row0 不占格、raw Bungee 2→cap1、total保留19、row4 仅 (2,4)@940,406 且 Y 为基准 406（X-only）。
6. **奖励链（fresh）**：`:480` 末波清场→`LevelAwardKind=seed`/`FLOWER_POT`；`:494` 种子包落地、真实 `CollectLevelAward`→600t fade→Phase.Won；`:497` `level 41->42 ... added=[FLOWER_POT] adventureFinished False->False finishesAdventure=False`；`:502` `5-2 remains unrouted/pending after 5-1 win`；`:503` VALUES 见 §0；`:504` digest `9C054AD5209480E2` len=1068；`:687` SUMMARY `pass=92 fail=0`（800/1280 同行号、逐字段相同）。

## 3. 5-1 波次预算独立重算（新对照脚本）

本席只读 `src/Data/Levels/5-1.json`，按 PvZ `Lawn/Board.cpp:677`（`aWave/3+1`）、`:680-693`（旗波 `plainNormals=min(points,8)`、`points*=2.5f`、PutZombie normal×plain + FLAG）、`:718-744`（intro 在 `aWave==mNumWaves/2` 与 final）、`:752-754`（final missing）写成 `wave-check.ps1`，逐项比对 budgets：

- 10 波 base=`1,1,1,2,2,2,3,3,3,4`；flagWaves=`[9]`；w9 plainNormals=4、afterFlag=`int(4*2.5)-4-1=5`；w5 `intro=BUNGEE_ZOMBIE, forced=[BUNGEE_ZOMBIE], afterMissing=-1, spend=0`；w9 `forced=[ZOMBIE×4,FLAG_ZOMBIE,BUNGEE_ZOMBIE], missing=[CONEHEAD_ZOMBIE], afterMissing=0, spend=0`；其余 spend=`1,1,1,2,2,3,3,3`。
- 结果：`wave-check.out:11` `MISMATCH count=0`；`firstCountdown=1800`、`firstCountdownReplay=1800`、`flagWaves=9`。

## 4. R49 双窗复验 / 旧问题未回退

- 800×600：`runs\w5rev10data_r49_800\run.log` 出口 0；`:15` `window visible size visible=800x600 window=(800, 600)`；96 行 `R49` 输出=92 PASS + VALUES/DIGEST/SUMMARY 等，**0 FAIL**；`:503` VALUES `pass=81 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；`:504` digest；`:687` `R49 SUMMARY ... pass=92 fail=0`。
- 1280×720 `-Wide -NoBuild`：`runs\w5rev10data_r49_1280\run.log` 出口 0；`:15` `visible=1066x600 window=(1280, 720)`；同 92/0、同 VALUES 字段、同 digest。归一化 tag/wide 后比较全部 96 行 `R49` 输出：仅 10 行不同，全部是窗口尺寸/像素 A/B 计数（preview shadow/body、row0 shadow、row0 initial Bungee、window 行），无逻辑值差异。
- R66 `REANIM_LOOP` 回归在本轮 fresh 双窗仍 PASS（`:309`）：warm AtBottom 299 tick & chilled-from-landing 299 tick 逐 tick 等 float32 add→while subtract1 源模型；warm t124 `p=1.7881393E-06/frame0`（非 1.999998/frame18），chilled t248 `p=0.99999756/cursor=18.9999/frame18`（非 2.000005/frame0）；最终 `warm p=.100003526`、`chilled p=.30599758 ChilledTicks=701 phase=6`。两窗同值。
- 同一现场仍包含并 PASS 的既有断言：R60 层序/row0 像素、R62 chilled/CanBeFrozen、R64 mixed k、R52 preview slots/advice、R50 Bungee-held plant 等（见 `:105,253,260-261,286,480,494,502` 等）；本席未发现回退。

## 5. 旧回归 fresh（全部本轮自己跑）

runner：lead `work\r142-chooser-rerun.ps1`，800×600，`-NoBuild`，隔离 AppData/profile；日志 `D:\all\项目\DSH工作区\runs\w5rev10data_*\run.log`。

| tag | 探针 | 实测摘要 | 日志行 |
| --- | --- | --- | ---: |
| `w5rev10data_r175_800` | R175EndToEndProbe | **37 pass / 0 fail**（4-10 真实 NEXT LEVEL→5-1 Intro） | 2287 |
| `w5rev10data_previewrng45` | PreviewRngR45Probe | **checks=80 failures=0**（多 seed，真实 previews） | 1403 |
| `w5rev10data_r129pool` | R129PoolPreviewProbe | **405 pass / 0 fail** | 3258 |
| `w5rev10data_r119hint` | R119PreviewHintProbe（zh-CN） | **61 pass / 0 fail locale=zh-Hans** | 885 |
| `w5rev10data_r159_410` | R159World4Level410Probe | **61 pass / 0 fail** | 412 |
| `w5rev10data_r131` | R131HitFxLayerProbe | **103 pass / 0 fail** | 1430 |
| `w5rev10data_r134` | R134ProjectileRowLayerProbe | **101 pass / 0 fail** | 1305 |
| `w5rev10data_r139` | R139HealthOverlayProbe | **160 pass / 0 fail**（上轮未跑，本轮补齐；一次通过） | 873 |
| `w5rev10data_r92` | R92GraveCoinProbe | **checks=19 pass=19 fail=0**（上轮未跑，本轮补齐） | 371 |
| `w5rev10data_r120zh` | R120ProgressZProbe（zh-CN） | **50 pass / 0 fail locale=zh-Hans**（上轮未跑，本轮补齐） | 203 |

全部 `run.log` 的 `===== META exit=0 timedOut=False ...`，无 `FAIL`/`Unhandled`/`FATAL` 行（除正文 0 fail 摘要）。

## 6. 新角度 / 诚实边界

1. **本轮新做/换法**：① 不引用第九轮结论，fresh 重跑全套基线与作者双窗；② 本轮把上轮叫停时未完成的 R139/R92/R120 zh-CN 三条旧回归补齐；③ 用独立脚本 `wave-check.ps1` 从 JSON 重算 5-1 十波预算并与 PvZ 源公式对照（MISMATCH 0）；④ 对 800/1280 作者日志做归一化逐行差分（96 行 R49 输出，仅窗口尺寸/像素计数不同），并独立读 5-1 全字段/SHA/路由计数。
2. **未新建仓库外 scratch 探针**（按 lead 本轮收敛要求）：因此没有自写独立探针的新路径证据；也没有多 seed 的 5-1 预览扫描（只 seed=20261213）、无 5-1 zh-CN / HD 真窗。上述不冒认 PASS。
3. **范围**：本席只判数据/交互/预览；未重跑全部 W1–W4 逐帧视觉/音频/所有历史 R-probe（只跑上表十条 + R49 双窗）；未冒认 5-2..5-10、5-5 BungeeBlitz、5-10 Boss、重玩 5-1（20波/CrazyDave 自动选卡等）、成就。未跑 R123PoolSeam（前轮已知旧 Intro 前置 observation）。
4. **已知边界（非本轮新 FAIL，未当作新验收）**：`5-1.presentation.gameOverArt` 仍为 legacy 旧名 `gameover_1_2.png`（实际 roof go 走 terrain 分支）；非屋顶旧关 row4 冻结兼容仍在；5-2 起 POT1/POT2 等未来关边界未在 M1 范围。
5. **FIDELITY_GATES §4**：本轮在已执行范围内 0 FAIL，故数据/交互/预览席不阻断；但全项目是否可发布仍由 lead 综合其余两席与全量门禁。

## 7. 证据索引

- 仓库内唯一新增：`docs\INDEPENDENT_W5_M1_REVIEW10_DATA_R141.md`（本文件）。写报告时另有他席未跟踪 `docs\INDEPENDENT_W5_M1_REVIEW10_VISUAL_R141.md`，非本席产物。
- 基线：`D:\all\项目\DSH工作区\work\w5-review10-data\{build.log,core.log,validate-data.log,coordinate-gate.log,levelid-gate.log,capability-check.log,selftest-1-1.log,save-golden.log,parse-levels.out,level-parse.txt,wave-check.ps1,wave-check.out}`；脚本 `run-baseline.ps1`、`parse-levels.ps1`。
- 作者 R49 fresh 双窗：`D:\all\项目\DSH工作区\runs\w5rev10data_r49_800\run.log`、`...\w5rev10data_r49_1280\run.log`（92/0；`:15,16,17,20,76,105,112,253,260-261,286,309,480,494,497,502,503,504,687`）。
- 旧回归：`runs\w5rev10data_{r175_800,previewrng45,r129pool,r119hint,r159_410,r131,r134,r139,r92,r120zh}\run.log`（摘要行见 §5 表）。
- 原版：`PvZ\Lawn\Board.cpp:677,680-693,718-744,752-754`。HEAD 限制：`git diff --name-only f466c9b..HEAD` 仅三份第九轮 docs，src/tests/tools 0 文件。

**最终判定（数据 / 交互 / 预览席，第十轮）：已执行范围内 PASS，0 个新 FAIL；5-1 数据/cap/奖励/预览与十条旧回归（含上轮缺的 R139/R92/R120zh）全部 fresh 通过。**
