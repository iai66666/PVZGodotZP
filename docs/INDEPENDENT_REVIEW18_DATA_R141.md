# W4 独立验证 #18 — 完整性 / 数据 / 交互 / 预览派（R141）

> 代理：w4-review18-data（fresh 第十八轮，只读）。未改 production/test、未 commit；主仓唯一新增为本报告 `docs/INDEPENDENT_REVIEW18_DATA_R141.md`。写报告前最后一次 `git status --porcelain` 为空；落盘时另有并行席位 `docs/INDEPENDENT_REVIEW18_MECHANISM_R141.md`、`docs/INDEPENDENT_REVIEW18_VISUAL_R141.md` 由它们写入（非本席文件）。
> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`。受审快照 `D:\all\项目\PVZGodotZP`，`HEAD=50b68b57d6c820e2608c3086d1505d9b1bea7a54`（50b68b5，Round40：Plantern AboveFog594、CursorPreview=TopParticle591 tie、seam 590<591<591<593<594<595）。
> 环境：en、非全屏、HD off；`--mute`；800×600 与 1280×720 `-Wide`（visible 1066×600）；默认 seed=20261213（预览另跑 seed=20261214）。未运行原版 exe、未新反编译 [O]。

## 0. 结论（先给 lead）

**本席已测范围 PASS：无确定性新 product FAIL；R17-M01（Plantern 光晕被雾盖）/ R17-M02（CursorPreview 误放 TOP+1）均已关闭。** 但本报告不是“全量发布 PASS”：见 §5 未证，且按 lead“立即落盘、不再扩跑”要求，官方旧探针矩阵在落盘时完成了 18/22 进程（§4），余下 R139/R107 未计入结论。

- **fresh 基线全绿**：build exit0 0 errors（109 存量 warning），Core **1881 passed / 0 failed / 0 skipped**，validate `LEVELS OK levels=50 plants=49 zombies=33 … crossIssues=0`，1-1 selftest **239/0**，golden **30 pass / 0 fail**（2-5 KNOWN-REJECT），capability current，CoordinateGate **PASS 190** / LevelIdGate **PASS 171**。证据全部为本席本轮新跑，见 §1。
- **Round40 修复独立成立**：官方 R164 双窗 **89/0**（含真 4-1 P_26 lantern_shine rel/eff594、preview tie591 + earlier-sibling）；本席全新 work-only `R18DataAuditProbe` 用**真实 4-2 选卡→战斗→选卡槽→种植**链路（不是 bridge 直刷）种下真 P_26：`lantern_shine` **rel=594 / eff=594 / ZAsRelative=false**，`Fog593 > preview=TOP591`，`< Hud595`；双窗 **9/0**，逐值相同（§2）。
- **数据/golden 未被本席改动且干净**：`src/Data`、`tests/fixtures/saves`、`tools/save_golden` 内容对 RL17 快照 **0 改/0 missing/0 new**（仅 git 导出 LF 与工作树 CRLF 归一后比较）；数据审计 identity / waveCount / w4Budget / w4Chooser / streetCapacity / preview 全 0。**ALLOWED_DIFFS=7 旧账仍在，不是 PASS**（与 RL17 逐字同）。
- **预览 fresh 全扫**：主种子 40 关 ×2 =80 个真窗进程 exit0、80 PNG、39 个有街景（2-5 正确无），双窗预览行 0 diff、与 RL17 快照 0 diff；另换新种子 20261214 再扫 80 进程：39/39 预览随种子改变、双窗全等、候选→配额复算 0 issue（§3）。
- **新数据洞察（非 FAIL）**：本席全量 z 字段扫描发现 RL17 脚本漏数的第 12 个绝对 z 字段 `zombies[15].jackInTheBox.explosionParticleZ=400000`；它走 `ReportParticle→SpawnParticleEffect→Actor.ParticleCanvasZ→TopParticle591`，结果正确；当前全部 Data JSON 中唯一 ≥500000 的数是 P_26 的 500001，Round40 的 `>=ZOrder.Fog → AboveFog594` 未误伤其他数据（§2.3）。
- **观察（不阻断）**：少数旧 Core 测试/注释里仍写旧的本地 seam 数字（如 HUD 592、Pause 612）；它们只是测试内本地重算/注释，不断言生产 LevelLayerZ，故 Core 1881/0 仍过，但属测试债（§9）。另 `ParticleCanvasZ` 对 ≥500000 全归 AboveFog 仅当前数据恰好只有 500001 成立，属潜在设计口径需未来有数据时再收紧。

## 1. Fresh 门禁（本席实跑，HEAD 50b68b5）

| 项 | 实测 | 证据（相对 `D:/all/项目/DSH工作区/`） |
| --- | --- | --- |
| git | HEAD=`50b68b57d6c820e2608c3086d1505d9b1bea7a54`；落盘前 porcelain 空 | `work/r18data/head.txt`、`status-before.txt`（0 字节） |
| build `PVZGodotZP.csproj -v q` | exit0，**0 errors / 109 warnings（存量）** | `work/r18data/build.log`、`build-exit.txt` |
| Core 全量（含 build） | exit0，**1881 passed / 0 failed / 0 skipped**，15 s | `work/r18data/core.log`、`core-exit.txt` |
| 隔离 headless `--validate-data` | exit0，`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `work/r18data/validate-data.log`、`validate-exit.txt` |
| 隔离 1-1 `--selftest --mute` | exit0，**passes=239 failures=0** | `work/r18data/selftest.log`、`selftest-exit.txt` |
| `--fixed-fps 60 --golden-saves` | exit0，**GOLDEN SAVE SUMMARY pass=30 fail=0**；2-5 KNOWN-REJECT `rejected=true` 照旧 | `work/r18data/save-golden.log`、`golden-exit.txt` |
| CapabilityReport `-- --check` | exit0，current | `work/r18data/capability.log` |
| CoordinateGate / LevelIdGate | exit0，**PASS 190 files / PASS 171 files** | `work/r18data/coordinate-gate.log`、`levelid-gate.log` |

驱动脚本 `work/r18data/gates.ps1`；APPDATA/LOCALAPPDATA/TEMP 全部隔离到 `work/r18data/isolate/`。主仓构建产物 ignored；写报告前 tracked/untracked 0。

## 2. Round40 seam 修复的独立核验（本席 [P]/[D]）

### 2.1 新角度：4-2 真实选卡→种植→Plantern 光晕（work-only `R18DataAuditProbe`）

`work/r18data/R18DataAuditProbe.cs` + `probe-repo/` = `git archive HEAD` 的 work-only 副本，编译 `probe-copy-build.log` 0 errors；双窗真窗、seed 20261213、隔离新 profile。不是照抄 R164 的 bridge Spawn：走真实关卡数据/选卡/战斗卡槽/种植入口。

| run | 800×600 | 1280×720 -Wide |
| --- | ---: | ---: |
| `r18data_probe2_43` / `r18data_probe2_169` | **9 PASS / 0 FAIL**, exit0 | **9 PASS / 0 FAIL**, exit0 |

实测（`runs/r18data_probe2_{43,169}/run.log`；双窗逐值相同）：

- 4-2 v3 数据：`pool=26 idx=25 required=6 startingSun=50`；PLANTERN 真在可选池；从池取 6 张 `[PLANTERN,PEASHOOTER,SUNFLOWER,CHERRY_BOMB,WALL_NUT,POTATO_MINE]`。
- 真实 `LevelScene.ConfirmChooser(picks)` → Battle：`BattleCards` 6 张顺序一致，slot0 `SeedId=PLANTERN / ActorId=P_26 / Cost=25`，`SpendableSun=50`。
- 4-2 真战斗场景：`stageFog=True fogVisible=True opacity(6,0)=255`；`topEff(PlantingParticles)=591`，`prevEff(PlantPreviewLayer)=591`，`fogEff=593`，`hudEff=595`；`prevIdx=4 < entityRootIdx=8`（同层 tie 的 earlier-sibling 树序成立）。
- `SelectBattleCard(0)=True`；尝试水格 `(1,2)` 不可种（4-2 **row2 是池水**，`waterRow2=True`，Plantern land-only → 失败属正确数据行为；首次 probe 曾误选该格，改陆地 row1）；`CanPlantSelectedAt(1,1)=True` → `TryPlantSelected(1,1)=True` → 真活 P_26 `snapHandle=12 row=1` 节点存在。
- 真种植后节点：`ParticleEffect_lantern_shine_0`，`parent=Actor_P_26_12`，`rel=594 eff=594 asRelative=False`；`eff594 > fogEff593 > top/prev591`，`< hud595`。
- 数据映射断言：`PCZ(400000)=591`、`PCZ(45)=591`、`PCZ(500001)=594`、`IsAboveFog(500001)=True`、`IsAboveFog(400000)=False`、`IsTopCanvasParticleZ(500001)=True`；常量 590/591/591/593/594/595。

### 2.2 官方 R164 双窗（含作者本轮新增断言）

`R164BurnReview5Probe` fresh 双窗 **89/0 / 89/0 exit0**（`runs/r18data_164_{43,169}/run.log`）：R17-M01 real 4-1 P_26 lantern_shine AboveFog594 > Fog593；R17-M02/R16-V02 real 4-1 top dirt591 == preview591 < Fog593、previewIdx<entityRootIdx；Powie TOP591、Dancer puff 等历史断言仍过。

### 2.3 全量 z 数据/静态一致性扫描（新角度）

`work/r18data/r18data-audit.mjs`（RL17 审计为底 + R18 新段），两窗同输出 `audit43-console.log` / `audit169-console.log`：

- `R18_ZFIELDS numeric=40 absoluteN=12 atOrAboveFog=1 actors.plants[25].components[1].params.particleZIndex=500001`。12 个绝对值字段：9 个 400000（P_03/05/16/21 detonation、P_09/14 fire、P_15 blast）→ TOP；P_26 500001 → AboveFog；P_04/24 chew 305000 与 P_11 cloud 307000 属 **行层绝对值**，现由 `RowBandZ.Projectile(row)` / `RowBandZ.Particle(row)` 直接消费（不走 `ParticleCanvasZ`）；**新数出 `zombies[15].jackInTheBox.explosionParticleZ=400000`** → `World4Actors.cs:181 ReportParticle → ActorContext.cs:38 → PlantZombieActors.cs:1013 SpawnParticleEffect → Actor.ParticleCanvasZ` → TopParticle591（正确；RL17 的正则 `[zZ](Index|Offset)$` 漏了该 `…ParticleZ` 键）。
- `R18_ALLDATA numeric>=500000 count=1 GameData/actors.json: 500001`：全部 `src/Data/**/*.json` 扫描，没有任何其他 ≥500000 的数值，所以 `IsAboveFogCanvasParticleZ(z) => z >= ZOrder.Fog` 目前唯一命中就是 P_26 的 500001（无潜在 AboveUi/CoinBank 数据误归类）。
- `R18_SNAPSHOT dataDiffVsRL17 changed=0 missing=0 new=0`（`src/Data`、`tests/fixtures/saves`、`tools/save_golden`；对 RL17 work 副本，仅做 CRLF→LF 归一）；`git diff 4d668ac..HEAD -- src/Data tests/fixtures/saves tools/save_golden` = 0 行，`work/r18data/data-diff-names.txt` 0 字节。
- `R18_ROUTED_KEYS missing=0`：40 个 v3/routed 关均含 id/index/area/sub/type/capabilities/terrain/startingSun/seedBank/allowedZombies/waves/music/ui/presentation/background/intro/lawn/readySetPlant/nextLevel/reward + waves.firstCountdown/points，`2-5` 按其 whack 模式正确无 `intro.streetZombies`（未计入缺失）。
- `R18_CONSTANTS seam source text ok=true`，Actor predicates aboveFog=true/top=true；生产 `src` 中未发现残留的旧 seam 数字字面量（592/593/594/595 的命中均为无关注释/坐标）。
- 源码锚点 [S]（`work/pvz_research/_src/PvZ-Portable/src/`）：`Lawn/Plant.cpp:419` 唯一 `RENDER_LAYER_FOG + 1`；`Lawn/Coin.cpp:199` 另有 COIN_USABLE_SEED_PACKET=`RENDER_LAYER_FOG,0,2`、`Board.cpp:6357/6361` Fog/Storm=`RENDER_LAYER_FOG`；`ConstEnums.h:978-994` TOP400000/FOG500000/UI_TOP700000。

## 3. 数据 / golden / 预览 fresh 结果

- 数据审计（`work/r18data/r18data-audit.mjs 43|169`；两窗同）：`TABLE defs=33 allowed=33 waves=50 levels=50 plants=49 zombies=33`；`IDENTITY issues=0 schema={v2:9,v3:41,other:0} caps={true:40,false:1,none:9} routed=40 nextBad=0 rewardBad=0`；`WAVE_COUNT_DIFFS 0`；`W4_BUDGET_DIFFS 0 wavesChecked=160`；`W4_CHOOSER_DIFFS 0`；`STREET_CAPACITY issues=0`；`PREVIEW_43 issues=0 present=39` / `PREVIEW_169 issues=0 present=39`；`FINAL identity=0 w4Budget=0 w4Chooser=0 streetCap=0 previews=0 nextBad=0 rewardBad=0`。
- 特殊关（同审计）：`SPECIAL_X5_X10 1-5:wallnut_bowling:conveyor:cap10 | 1-10:-:conveyor:cap10 | 2-5:whack_a_zombie:locked:cap3 | 2-10:-:conveyor:cap10 | 3-5:little_trouble:conveyor:cap10 | 3-10:-:conveyor:cap10 | 4-5:scary_potter:locked:cap1 | 4-10:-:conveyor:cap10`。4-5 pots `[15,20,25]`、disabled/leaf OK；4-10 conveyor pool `LILY_PAD:25,SEA_SHROOM:10,MAGNET_SHROOM:5,BLOVER:5,CACTUS:15,STARFRUIT:25,SPLIT_PEA:5,PUMPKIN:10` poolBad0，`start=200 slotCap=10 initial=[] first=200 replay=200 mode=weighted_pool`。
- **ALLOWED_DIFFS 7（旧账原样，不是 PASS）**：2-5 miss POLE_VAULTING/NEWSPAPER；2-8/2-9/2-10 miss BACKUP_DANCER；5-8/5-9/5-10 miss IMP（见 §5）。
- **主种子预览** `r18data-preview-run.ps1 -TagPrefix r18data_prev -Seed 20261213`：80 个真窗独立进程（40 关×2 窗），`preview43.out`/`preview169.out` 各 40 条 exit0 hasLayout/hasActors；`r18data-prev-compare.mjs` → **`PREVIEW_LINE_DIFF=0 PRESENT=39 PNG=80 DIRS=80 BAD=0 OLD_DIFF=0 MISSING=0 EXITBAD=0`，`exit_ok=true`**；每目录 1 PNG；双窗 layout+actors 行全等；与 RL17 的 layout 0 diff；2-5 正确无街景（有 PNG）。计数样例：1-1=5、1-10=15、2-10=17、3-5=14、3-10=16、4-1=10、4-5=9、4-10=18（全表见 `work/r18data/prev-compare.log` COUNTS）。
- **新种子预览（本席新法）** seed=20261214 再扫 40 关×2 窗 =80 独立进程：`alt43.out`/`alt169.out` 各 40 exit0；`r18data-alt-compare.mjs` → **`ALT_PREVIEW present=39 diffW=0 diffSeedVsMain=39 PNG=80 DIRS=80 BAD=0 missing=0 exitBad=0 exit_ok=true`**：39/39 个可预览关的 layout 均随种子改变（证明预览不是固定名单），双窗行全等，按各关状态从 candidateCounts 重新推导 `cap=max(1,min(floor(c*cap/total),c))`（10/15/18 规则；pool/fog 加 Ducky index10=1）与实际 actors= 逐关全等且无 2-5 预览。

## 4. 官方旧探针双窗矩阵（本席 fresh，截至本报告落盘）

每 tag 全新隔离 profile；主 runner `work/r142-chooser-rerun.ps1`，R120/R139/R107 用带 Extra 的 `work/r13vis/r13vis-runner.ps1`；驱动 `work/r18data/run-probe-matrix.ps1`，输出 `probe-matrix-out.txt` / `r18data_*.out`。

| Probe | 800×600 | 1280×720 -Wide | 说明 |
| --- | ---: | ---: | --- |
| R164BurnReview5Probe | **89/0 exit0** | **89/0 exit0** | 新 seam 全断言 + P26 AboveFog + preview tie |
| R131HitFxLayerProbe | **103/0 exit0** | **103/0 exit0** | |
| R134ProjectileRowLayerProbe | **101/0 exit0** | **101/0 exit0** | |
| R141FogProbe | **67/0 exit0** | **67/0 exit0** | |
| PlantsR24Probe | **169/0 exit0** | **169/0 exit0** | `R24 PROBE done checks=169 failures=0` |
| PuffFumeR60Probe | **49/0 exit0** | **49/0 exit0** | |
| NightPlantsBR54Probe | **42/0 exit0** | **42/0 exit0** | |
| ScaredySporeR61Probe | **34/0 exit0** | **34/0 exit0** | |
| R120ProgressZProbe | **50/0 exit0** | **50/0 exit0** | Extra locale=en wide=… hd=false |
| R139HealthOverlayProbe | 落盘时未完成（不计） | 未完成（不计） | R17-D01 flake 重验未含 |
| R107CraterHouseProbe `--case=all` | 落盘时未完成（不计） | 未完成（不计） | |

**按 lead 指示“立即落盘、不再扩跑”，矩阵未跑完部分不计入结论，也不冒称全绿。** 已完成的 18 个进程全部 exit0 / 0 fail（R164/R131/R134/R141Fog/PlantsR24/PuffFume60/NightPlantsBR54/ScaredySpore61/R120 各双窗）；余下 4 个进程（R139 双窗、R107 双窗）在本报告落盘时仍在后台/未完成，未计入结论（日志见 `work/r18data/probe-matrix-out.txt` 及 `runs/r18data_*`，继续完成的结果不在本报告/本席结论内）。RL17 的 22 进程旧矩阵可作历史参考（当时除 R139 wide 一次 pixel flake 外全绿，隔离重跑 160/0）。

## 5. 全量未证 / 不能算 PASS（延续账）

1. **路由未完成**：`schema v3 caps true=40` =1-1..4-10；5-1..5-9 schema2 无 cap、5-10 v3 cap=false 仍 legacy。CURRENT_CAPABILITIES 40/50，不是 50/50。
2. **4-10 自然完整 E2E 未做**：未从第一波真打到 20 波结束、未完整点领奖/新植物页/保存→5-1；30 波 Yeti replay 未由本席 fresh（仅旧记录/单测）；`mKilledYeti` 快照、银向日葵（5-10）未验。
3. **互动矩阵未全量**：本席只动态加测 4-2 真 chooser→Plantern 种植、4-2 seam；未逐角色逐状态动态触发全部新植物×旧植物/弹种/冰/催眠/南瓜/地刺/磁力/下水/灰烬 N×M。官方 R164/Plant 旧探针只覆盖其既有范围。
4. **视觉/机制/音频有专门席**：本席未做逐帧动画/贴图白边/影子/音频人耳/波形；runner 全 `--mute`；未运行原版 exe、未新 [O]。
5. **环境**：只 en、HD off、非全屏、800×600/1280×720；未 zh-Hans、HD on、1920×1080、全屏、高倍速长跑；预览只换了一个额外 seed（20261214），不是多 seed 统计结论。
6. **旧账 allowedZombies 7 条**未修也未在本席验证为可接受，只报告原样；5-x IMP 属未迁移；2-5/2-8/2-9/2-10 条目需 lead/后续单独裁决。
7. **官方旧探针矩阵不完整（§4）**：本席落盘前完成 18/22 进程（9 probe 各双窗）；R139 双窗与 R107 双窗（含 R139 wide 历史 pixel flake 风险再验证）未完成；不据此声称“全旧探针 fresh 全绿”。
8. **未 fresh 全量旧探针**：R160/R159/R151/R155/R161-163/R124/R156/R127/R60/R69/R70 等未由本席重跑；本轮只覆盖 §4 的已完项与 §2 独立探针。
9. **Round40 潜在口径（非当前数据事实）**：`Actor.IsAboveFogCanvasParticleZ(z) => z >= ZOrder.Fog` 把所有 ≥FOG 都归 594；当前数据只有 500001 命中，未来若新增 600000+/800000+ 的 actor 粒子会被压进 AboveFog（低于 TopUi）——需届时再按源分带；`UsableSeedPacketLayer` 现用 `LevelLayerZ.Fog=593` 承载源 `COIN_USABLE_SEED_PACKET=FOG+2(500002)`，4-5 无雾层故实际顺序正确（>preview591、<Hud595）；若未来雾关复用它需复核。

## 6. 新方法（相对 RL17）

- **自然链路替代 bridge 直刷**：全新 work-only `R18DataAuditProbe` 从真实 4-2 v3 数据/选卡池 → LevelScene.ConfirmChooser → Battle.BattleCards → SelectBattleCard(0) → CanPlantSelectedAt → TryPlantSelected(1,1) → 真 P_26 OnSpawn 的 `lantern_shine`，双窗验证（并顺带发现 4-2 row2 是池水/Plantern land-only 的负例）。
- **换种子**：主种子 20261213 外，用 20261214 全量 40 关×2 窗预览重扫：39/39 roster 变化、双窗全等、quota 复算全过；不是沿用 RL17 结果。
- **全量 z 字段扫描升级**：发现 RL17 正则漏的 `jackInTheBox.explosionParticleZ=400000`（第12个绝对字段），并扫全部 `src/Data/**/*.json` 确认 ≥500000 仅 P_26 一个；读实际消费者 `ReportParticle→SpawnParticleEffect→ParticleCanvasZ`。
- 不沿用 RL17 日志：本轮所有 gate、80+80 预览、7 个旧探针进程、独立探针双窗均为本席本轮 fresh 启动；数据与 RL17 快照作 0 diff 对照。

## 7. 证据索引

- 基线：`work/r18data/{gates.ps1,head.txt,status-before.txt,build.log,build-exit.txt,core.log,core-exit.txt,validate-data.log,validate-exit.txt,selftest.log,selftest-exit.txt,save-golden.log,golden-exit.txt,capability.log,coordinate-gate.log,levelid-gate.log}`；隔离 `work/r18data/isolate/`。
- 独立探针（work-only，不在主仓）：`work/r18data/R18DataAuditProbe.cs|.tscn`、`work/r18data/probe-repo/`、`work/r18data/r18data-copy-runner.ps1`、`work/r18data/probe-copy-build.log`；日志 **`runs/r18data_probe2_43/run.log`、`runs/r18data_probe2_169/run.log`（各 9/0）**；首次误把 Plantern 种在池水行的 `runs/r18data_probe_43/run.log`（6/3，6 PASS 同值，3 FAIL 仅为选错格）保留可复现。
- 数据/预览：`work/r18data/r18data-audit.mjs`、`audit43-console.log`、`audit169-console.log`、`work/r18data-audit-43.log`、`work/r18data-audit-169.log`、`data-diff-names.txt`（0 字节）；`r18data-preview-run.ps1`、`preview43.out`、`preview169.out`、`r18data-prev-compare.mjs`、`prev-compare.log`；备选 seed `alt43.out`、`alt169.out`、`r18data-alt-compare.mjs`、`alt-compare.log`；`runs/r18data_prev_<level>_{43,169}` 与 `runs/r18data_alt_<level>_{43,169}`（各80目录+PNG）。
- 官方回归：`work/r18data/run-probe-matrix.ps1`、`probe-matrix-out.txt`、`r18data_*.out`；`runs/r18data_{164,131,134,fog,plants24,puff60,night54,scaredy61,120}_{43,169}`；`work/r18data/r142-chooser-rerun.ps1`（沿用主仓 runner）。
- 关键源码锚点：[S] `work/pvz_research/_src/PvZ-Portable/src/Lawn/Plant.cpp:419`（FOG+1）、`ConstEnums.h:978-994`、`Lawn/Board.cpp:6357,6361`、`Lawn/Coin.cpp:199`；[D] `src/Level/LevelLayerZ.cs:43-95`、`src/Presentation/Actors/Actor.cs:815-832`、`src/Presentation/Actors/PlantZombieActors.cs:131-144,1003-1026`、`src/Presentation/Actors/World4Actors.cs:40,181`、`src/Actors/ActorContext.cs:38`、`src/Level/ActorSceneContracts.cs:267-275`。

## 8. 给 lead 的最小行动单

1. 可采纳本席范围：**R17-M01/M02 关闭；Round40 数据/预览面 fresh 证据成立；无确定性新 product FAIL；golden 30/0、validate/crossIssues 0、Core 1881/0、selftest 239/0、capability current、双门禁 PASS。**
2. **不能据本席报告签全量发布 PASS**：§5 未证仍开放；特别§4 的官方旧探针矩阵本席已实测 18/22（R139 双窗、R107 双窗共 4 进程未计），如发布要求“旧探针全矩阵 fresh 全绿”，需另由 lead 跑完/确认剩余进程（`work/r18data/probe-matrix-out.txt` 会继续追加）。
3. 本席只读边界：写报告前主仓 clean；唯一新增 `docs/INDEPENDENT_REVIEW18_DATA_R141.md`；所有 work-only 探针/副本/日志都在 `work/r18data/`、`runs/r18data*`、`appdata/r18data*` 等，不改 production/test、不 commit。
4. 非阻断测试债（可后续清理，不影响本次结论）：`tests/PVZGodotZP.Core.Tests/{ProjectileHitFxLayerR131Tests.cs:79-86,ProjectileRowLayerR134Tests.cs:78-84,HealthOverlayR139Tests.cs:183-191,SquashR124Tests.cs:366}` 仍写旧本地 seam 数字（HUD 592、Pause 612 等）却依然通过（只是测试内本地常量/注释，不断言 LevelLayerZ）；不要把它当产品层序证据。
