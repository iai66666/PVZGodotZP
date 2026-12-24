# W4 独立验证 #19 — 完整性 / 数据 / 交互 / 预览派（R141）

> 代理：w4-review19-data（fresh 第十九轮，只读）。未改 production/test、未 commit；本席唯一新增为本报告 `docs/INDEPENDENT_REVIEW19_DATA_R141.md`（门禁完成时 `git status --porcelain` 为空；落盘时另有并行席位写入 `docs/INDEPENDENT_REVIEW19_MECHANISM_R141.md`，非本席文件）。
> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`。受审快照 `D:\all\项目\PVZGodotZP`，`HEAD=3d1f5603bb903f20c0775ea1eaa6a4e773cdcd95`（3d1f560，RL18 三份报告的 docs 提交）。
> 环境：en、非全屏、HD off（§3.3 另做 HD on 预览 sweep）；`--mute`；800×600 与 1280×720 `-Wide`（visible 1066×600）；预览主 seed=20261213，另一新 seed=20261216。未运行原版 exe、未新反编译 [O]。

## 0. 结论（先给 lead）

**本席已测范围内没有新的、确定性的产品 FAIL；fresh 门禁全绿。** 但本轮**新发现两个旧官方探针的过时断言/夹具**（R151 双窗 59/1、R119 专用探针 4:3 37/3），以及 1 次 R127 wide 的历史型截图采集 flake（隔离重跑 189/0）。它们不是产品回归，但**意味着“全部旧探针 fresh 全绿”这句话不能写**：RL18 的 17-probe 矩阵没有包含 R151/R119，所以没看见这两条旧债。

- **Fresh 基线全绿（HEAD 3d1f560）**：build exit0 / **0 errors、109 warnings**；Core **1881 passed / 0 failed / 0 skipped**；validate `LEVELS OK levels=50 plants=49 zombies=33 … crossIssues=0`；1-1 selftest **239/0**；save golden **30/0**（2-5 KNOWN-REJECT 照旧）；capability current；CoordinateGate **PASS 190** / LevelIdGate **PASS 171**。全部本轮新跑，见 §1。
- **与 RL18 的唯一差异是 docs**：`git diff --stat 50b68b5..3d1f560` 只有三份 RL18 报告（+330 行）；`git diff --name-only 50b68b5..3d1f560 -- src tests tools` 为空（0 字节）；开工 porcelain 空。
- **数据/引用完整性 0 新问题**：50 关 identity；`schema={v2:9,v3:41}`，`caps={true:40,false:1,none:9}`，routed 40=1-1..4-10；新做全 50 关引用审计（760 个 budget zombie refs、36 个 chooser pool、conveyor pool、seedBank/reward seeds、street types、nextLevel）**全 0 broken**；1-1..4-10 的 allowedZombies 全部 implemented；W4 budget 160 waves 对源复算 **0 diff**；4-5 pots `[15,20,25]`、4-10 conveyor pool 权重、street capacity 全 OK；**ALLOWED_DIFFS=7 旧账原样**（见 §2/§5）。
- **预览 fresh 全扫（新 seed 20261216 双窗 80 个真窗进程）**：78/78 预览（39 关×2）+ 80 PNG，exit0，`lineDiff=0`，候选→配额复算 0 issue；**主 seed 20261213 双窗重扫同样 0 issue，且与 RL18 的 78 行预览日志逐字 0 diff**（跨轮可复现）；与 20261214/20261216 不同种子的对照按预期变化（§3）。HD-on wide 见 §3.3。
- **交互/预览官方探针 fresh 16 个 probe（双窗为主）**：13 个双窗全绿（R164 89/0、R142 37/0、R129 404/0、R123 61/0、R140 12/0、R156 33/0、R144 41/0、R147 87/0、R153 51/0、R155 29/0、R150 34/0、R146 54/0、R160 47/0）；**R151 双窗 59/1**（过时断言，§4.1）；R127 wide 187/2→隔离重跑 **189/0**（§4.2）；R119 专用 zh-Hans 4:3 **37/3**（过时夹具，§4.3）。

## 1. Fresh 门禁（本席本轮实跑，HEAD 3d1f560）

| 项 | 实测 | 证据（相对 `D:/all/项目/DSH工作区/`） |
| --- | --- | --- |
| git | `3d1f5603bb903f20c0775ea1eaa6a4e773cdcd95`；status-before 0 字节；code-diff 0 字节；diff-since-RL18 只有 3 份 docs | `work/r19data/{head.txt,status-before.txt,code-diff-since-rl18.txt,diff-since-rl18.txt}` |
| `dotnet build PVZGodotZP.csproj --nologo -v q` | exit0，**0 errors / 109 warnings** | `work/r19data/{build.log,build-exit.txt}` |
| `dotnet test tests/PVZGodotZP.Core.Tests/PVZGodotZP.Core.Tests.csproj --nologo` | exit0，**1881 passed / 0 failed / 0 skipped**（19 s） | `work/r19data/{core.log,core-exit.txt}` |
| 隔离 headless `--validate-data` | exit0：`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `work/r19data/{validate-data.log,validate-exit.txt}` |
| 隔离 1-1 `--selftest --mute` | exit0，`LEVEL SELFTEST done passes=239 failures=0` | `work/r19data/{selftest.log,selftest-exit.txt}` |
| `--fixed-fps 60 --golden-saves` | exit0，`GOLDEN SAVE SUMMARY pass=30 fail=0`；2-5 KNOWN-REJECT `rejected=true` 照旧 | `work/r19data/{save-golden.log,golden-exit.txt}` |
| CapabilityReport `-- --check` | exit0，`capability report is current` | `work/r19data/{capability.log,capability-exit.txt}` |
| CoordinateGate / LevelIdGate | exit0，**PASS 190 files / PASS 171 files** | `work/r19data/{coordinate-gate.log,levelid-gate.log,*-exit.txt}` |
| golden manifest 静态 | 30 cases；sha256 `01DAAE19733F1A2EE1F4F985FA3A271A51F4EEA42FC0C8983E4F5726CDB829C0`；最后改动 67f53c8（r141 round-5 audited re-record） | 本席 node 读 `tests/fixtures/saves/golden-manifest.json` |

驱动 `work/r19data/gates.ps1`；APPDATA/LOCALAPPDATA/TEMP 隔离到 `work/r19data/isolate/`。主仓构建产物 ignored，写报告前 tracked/untracked 0。

## 2. 数据 / 引用完整性审计（本轮新角度，[D] 为主）

`work/r19data/r19data-audit.mjs`（全新脚本；budget 复算语义沿用 RL18 的源公式，但新增全 50 关引用/实现态检查）→ `work/r19data/audit.log`。

| 检查 | 实测 |
| --- | --- |
| 表计数 | `defs=33 allowed=33 sourceWaves=50 levels=50 plants=49 actors.zombies=33 actorIds=33 cardIds=1`；`STATUS plants={implemented:32,dataOnly:17} zombies={implemented:19,dataOnly:14}`；唯一性 actorId/legacyId/legacyIndex dup 全 0 |
| identity/schema/caps | `IDENTITY issues=0`；`schema={v2:9,v3:41,other:0}`；`caps={true:40,false:1,none:9}`；routed 40 恰为 1-1..4-10（脚本单独打印核对） |
| **全 50 关引用完整性（R19 新）** | `allowed=0 budget=0 chooserCard=0 conveyorCard=0 seedBankSeed=0 rewardSeed=0 streetType=0 next=0 dupes=0`；**760 个 budget 的 forced/missing/intro zombie 全部可解析**；chooser pool 重复 0 |
| **chooser pool 全量规则（R19 新）** | 全 50 关中 36 个有 pool 的关（1-1..4-10 共 26 + 5-1..5-10 共 10）逐项 = `plants.slice(0, unlockCount)`；`bad=0`（RL18 只核了 W4 的 10 个） |
| 实现态（R19 新） | 1-1..4-10 的 allowedZombies **0 个非 implemented**；1-4 的 chooser pool **0 个非 implemented**；`chooserPlantActor=48` 全部是 5-1..5-10 的 W5 dataOnly（未路由，预期）；1-5 conveyor 的 `EXPLODE_O_NUT` 经 `src/Data/GameData/cards.json`（非 Actor 卡）解析，非断链 |
| 源对照 allow | `ALLOWED_DIFFS 7`（旧账原样，非 PASS）：2-5 miss POLE_VAULTING/NEWSPAPER；2-8/2-9/2-10 miss BACKUP_DANCER；5-8/5-9/5-10 miss IMP |
| wave count | `WAVE_COUNT_DIFFS 0` |
| W4 budget 源复算 | `W4_BUDGET_DIFFS 0 wavesChecked=160` |
| W4 rewards | 4-1 PLANTERN→4-2 CACTUS→4-3 BLOVER→4-4 taco→4-5 SPLIT_PEA→4-6 STARFRUIT→4-7 PUMPKIN→4-8 MAGNET_SHROOM→4-9 []→4-10 CABBAGE_PULT→5-1（与 RL18 同） |
| street capacity / 特殊模式 | `STREET_CAPACITY issues=0`；`SPECIAL_X5_X10` 与 RL18 同：1-5 wallnut_bowling:conveyor:cap10 / 1-10 conveyor / 2-5 whack_a_zombie:locked:cap3 / 3-5 little_trouble:conveyor / 4-5 scary_potter:locked:cap1 / 4-10 conveyor；4-5 pots `[15,20,25]` stages=3 disabled `[[0..5],[0..4],[0..3]]` leaf `[0,2,3]` OK，potRefsBad=0 |
| 4-10 | conveyor pool `LILY_PAD:25,SEA_SHROOM:10,MAGNET_SHROOM:5,BLOVER:5,CACTUS:15,STARFRUIT:25,SPLIT_PEA:5,PUMPKIN:10` poolBad0；start=200 slotCap=10 initial=[] firstCountdown=200 replay=200 weighted_pool；waveCount20 budget0 multiplier3 budget19 spend8；`stormyNight={enabled:true}`、`fog={enabled:false,leftColumn:-1}`；4-9 fog enabled leftColumn4 |
| routed keys / seam 常量 | `R19_ROUTED_KEYS missing=0`；`R19_CONSTANTS seam source text ok=true`、Actor aboveFog=true / top=true（与 RL18 同） |

**观察（非 FAIL）**：`pointsAfterMissing` 有 31 个负值（如 1-8.w5=-2、4-1.w5=-1；均 `spendBudget=0`，是最终波 forced/missing 扣点可为负的既有数据），脚本的 `>=0` 一般性检查把它计入 `nonIntBudget=31`。它不是新改动：W4 的 4-1.w5 等负数与源公式复算 **0 diff**（同属 `W4_BUDGET_DIFFS 0`）；1-3 老关的负数未逐项源复算（与本轮新增内容无关，只留档，不作 PASS 依据）。

## 3. 预览 fresh 全扫（[P]，真窗双分辨率）

驱动 `work/r19data/r19data-preview-run.ps1`（沿用 RL18 预览法：每关每窗独立进程、独立 APPDATA/profile、all-plants 解锁、en、HD off 除 §3.3）；解析 `work/r19data/r19data-preview-compare.mjs`。

| 批次 | seed | 窗 | 进程 / 目录 | 预览行（39 关×2） | PNG | exitBad | 双窗 lineDiff | issue |
| --- | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| main | 20261213 | 800×600 + 1280×720 -Wide | 80 | **78** | **80** | 0 | 0 | **0** |
| alt2（新种子） | 20261216 | 800×600 + 1280×720 -Wide | 80 | **78** | **80** | 0 | 0 | **0** |
| HD wide（§3.3，单窗） | 20261213 | 1280×720 -Wide -Hd | 40 | **39** | **40** | 0 | n/a（单窗） | **0** |

- 证据：`work/r19data/preview-{main,alt2,hd}-*.out`、`work/r19data-preview-summary-r19data_{main,alt2,hd}.json`、`work/r19data/preview-{main,alt2}-compare.log`、`runs/r19data_{main,alt2}_{a}{s}_{43,169}/run.log`+1 PNG。
- 每条预览都验证：`count==actors数==sum(roster)`；candidateCounts 合计==candidates 分子==分母；按 `cap=(10/20/30/40→18, 25→15, 其余10)`、`n=max(1,min(floor(c*cap/total),c))`（`total`=candidateCounts 原始和；pool/fog 另加 index10 Ducky=1 进 expected，不参与分母）复算 roster 逐一相等。**2-5 正确无 street preview**，但有 PNG。
- 主 seed 20261213 的 78 条 `LEVEL street preview layout/actors` 行与 **RL18 的 `runs/r18data_prev_*` 78 条逐字相同**（`work/r19data/preview-cross.log`: `SAME_SEED_VS_RL18 linesCompared=78 diff=0 missingOld=0`）＝跨轮确定性。
- 新种子 20261216 与 main 20261213：`compared=39 changed=33 same=6`；相同的 6 关是 1-1/1-2/1-8/4-1/4-3/4-8（candidateCounts 相同，非固定名单问题；`work/r19data/preview-cross.log`）。与 RL18 的 20261214 对照：`MAIN_VS_RL18_ALT linesCompared=39 diff=39`（换种子 39/39 变），支持“预览不是静态图”。
- 主 seed counts 样例：1-1=5、1-10=15、2-10=17、3-5=14、3-10=16、4-1=10、4-5=9、4-10=18（全表 `COUNTS` 行；与 RL18 §3 样例同）。

### 3.3 HD-on wide（本轮新维度）

- `work/r19data/r19data-preview-run.ps1 -TagPrefix r19data_hd -Seed 20261213 -Wide -Hd`：40 个真窗进程（1280×720 -Wide -Hd），40 目录 / **40 PNG**，exit0；**39 条预览**（2-5 正确无预览），169 侧按同一配额公式复算 **0 issue**（两窗比较器报的 40 条 issue 全是我只跑单窗导致的 `_43 MISSING LOG`，已单独识别）。
- 39 关的 `LEVEL street preview layout/actors` 行与 HD-off 主 seed wide 的对应 39 行**逐字相同**（`work/r19data/preview-hd-compare.log`: `HD_WIDE_ONLY present=39 png=40 exitBad=0 ... missing43Only=40 diffVsMainHDoff=0 rosterDiff=0`）→ HD 资源开关不改变预览 roster/布局。仅跑 169 窗，未跑 HD 43。

## 4. Fresh 官方探针：交互 / 预览（16 probes，双窗除 R119）

runner `work/r142-chooser-rerun.ps1 -Tag r19d_<probe>_{43,169} -Locale en -Resolution 800x600|1280x720 [-Wide] -Scene … -TimeoutSec 300 -NoBuild`（每 tag 独立 APPDATA/LOCALAPPDATA/TEMP/profile）。日志 `runs/r19d_<probe>_{43,169}/run.log`，汇总 `work/r19data/probes-summary.txt`、lane `work/r19data/lane-{151,142}.txt`。

| Probe（交互/预览/层） | 800×600 | 1280×720 -Wide | 备注 |
| --- | ---: | ---: | --- |
| R164BurnReview5Probe | **89/0** | **89/0** | seam/preview tie/真 4-1 P_26 lantern |
| R142ChooserStoreProbe | **37/0** | **37/0** | chooser/store |
| R129PoolPreviewProbe | **404/0** | **404/0** | pool preview |
| R123LastChooserProbe | **61/0** | **61/0** | 重选上次 |
| R140PoolConveyorProbe | **12/0** | **12/0** | conveyor |
| R156BowlingLayerProbe | **33/0** | **33/0** | checks=33 zs=55,155,255,355,455 |
| R144CactusProbe | **41/0** | **41/0** | |
| R147BloverBalloonProbe | **87/0** | **87/0** | |
| R153PumpkinProbe | **51/0** | **51/0** | |
| R155PogoMagnetProbe | **29/0** | **29/0** | |
| R150TacoEndToEndProbe | **34/0** | **34/0** | |
| R146VasebreakerProbe | **54/0** | **54/0** | 4-5 |
| R160World4YetiReplayProbe | **47/0** | **47/0** | 4-10 Yeti replay |
| R151SplitStarDiggerProbe | **59/1 exit1** | **59/1 exit1** | 过时断言 → §4.1（非产品 FAIL） |
| R127ThreepeaterPreviewEdgeProbe | **189/0** | **187/2 exit1 → 隔离重跑 189/0** | 历史采集 flake → §4.2 |
| R119PreviewHintProbe（专用 zh-Hans 4:3） | **37/3 exit1** | 未跑（§4.3） | 过时夹具（Dave 对话）→ §4.3 |

### 4.1 R151SplitStarDiggerProbe：双窗 59/1，旧断言过期（测试债，非产品 FAIL）

- 实测两窗同一 FAIL（`runs/r19d_151_43/run.log`、`runs/r19d_151_169/run.log`）：`R151 FAIL r152 TUNNELING->RISING: attached digger_tunnel hidden/freed; one world digger_rise at (x+60,y+118), z=actor z+1 | after=null visibleTunnel=0 rise=69.5,508 z=411 expected=(69.5,508) actorZ=410`；`R151 SUMMARY pass=59 fail=1`。位置、人数、隐藏/释放、中心都正确，**唯一不符的是 z：实际 411，测试仍期望旧的 RowBandZ.Particle(4)=470**。
- 断言：`src/Dev/R151SplitStarDiggerProbe.cs:418-424` 条件含 `riseNode.ZIndex == RowBandZ.Particle(dz.Row)`（检查标题自己写的是 `z=actor z+1`！）。
- 现在的产品实现（Round15 `dc5efa5` 起）：`src/Actors/World4Digger.cs:249-250,311-312` → `ActorRenderOrderRules.ZombieEffectZ(actor)`（`src/Actors/ActorRenderOrderRules.cs:61-62`）= `RowBandZ.At(row, ZombieBodySlot+1)` = row*100+11 = **411**；`src/Core/RowBandZ.cs:53,66` 的 `Particle(row)=row*100+70` = 470。
- 原版证据 [S]：`work/pvz_research/_src/PvZ-Portable/src/Lawn/Zombie.cpp:2733` 与 `:2776` 都是 `AddPvzpParticle(..., mRenderOrder + 1, ParticleEffect::PARTICLE_DIGGER_RISE)` —— 现实现的 **actor z+1=411 才与源一致**，470 是 Round15 前的旧实现。
- 回归时间线：本轮之前最后一次运行 R151 是 `runs/r15b_R151SplitStarDiggerProbe_{43,169}/run.log`（08:30，Round15 前，PASS 行 `… z=470 … actorZ=410`，60/0）；Round15 在 08:56 改了实现但没改 R151 断言；RL18 的 17-probe 矩阵不含 R151，所以此后无人发现。
- 结论：**产品无回归，探针断言过期**。lead 若要让“旧探针全绿”成立，需在允许修改 test 的一轮把 R151 的 `RowBandZ.Particle(dz.Row)` 断言按 `ZombieEffectZ`/`actor+1` 更新（本席只读，不能改）；在此之前官方矩阵不能写“全绿”。

### 4.2 R127 wide：187/2，历史型截图采集 flake → 隔离重跑 189/0

- `runs/r19d_127_43/run.log` = 189/0 exit0；`runs/r19d_127_169/run.log` = 187/2 exit1：唯一两条 FAIL 均为截图全窗 diff 型 `A21 ghost … detail=ghost=x=12 y=0 x1=1278 y1=712 w=1266 h=712 count=89015 body=x=12 y=0 x1=1278 y1=712 w=1266 h=712 count=86711` 与 `A23 … grid=x=12 … w=1266 h=712 count=89002 ghost=… count=89015`（包围盒突然整屏，不是 Threepeater 光标几何读数）。
- 隔离重跑 `runs/r19d_127_169b/run.log`：**189/0 exit0**。同型在 RL14、RL15、RL17 均出现过（含 `INDEPENDENT_REVIEW17_VISUAL_R141.md` §4.2 的 188/1→189/0），RL18 视觉席同轮 189/0；定性为既有采集 flake，不是本轮新产品 FAIL，但本轮 wide 首跑不是绿，如实记录。

### 4.3 R119PreviewHintProbe：专用 zh-Hans 4:3 37/3，旧夹具被 3-1 Dave 对话卡住（测试债）

- 本席最初用 `r142-chooser-rerun.ps1 -Locale en` 直接跑，没传它必需的 `--expect-locale/--expect-wide`，探针按默认 `zh-Hans` 而 app locale en → `locCN=False`（37/3、36/4）；那两次（`r19d_119_43/169`）是**本席调用参数错误，不计**。
- 用正确参数重跑 4:3（`r13vis-runner.ps1 -Locale zh-Hans -Extra '--expect-locale=zh-Hans --expect-wide=false'`，tag `r19d_119b_43`）：`R119 SUMMARY pass=37 fail=3 locale=zh-Hans wide=False`，仅三条 `advice pool zh-Hans {live,paused,dialog}: reached Battle` 失败，detail 均 `level=3-1 phase=Intro battleTick=0 locCN=True`。
- 日志直接原因：`LEVEL dave msg=501 anim=anim_mediumtalk …`, 3-1 的 `dave.variants=[{id:first-501, when:firstAdventure:true, startKey:501}]`；探针 `src/Dev/R119PreviewHintProbe.cs:145-155` 的 `ReachBattle` 只 `rt.Step()`（Chooser 时 Confirm），**没有点 Dave 对话**，所以 3-1 停在 Intro。1-8 无该对话，3 条 normal 全过。
- 这是 r132 之后的新夹具债，不是本轮回归：`git log -S '"dave"' -- src/Data/Levels/3-1.json` 命中 `46e5648`（2026-12-21，r132 world3 Dave dialogs/upsells）；旧的绿日志 `work/r119-final-verify/runs/ph_800_zh/run.log`（mtime 2026-12-20 01:54，pass=74 fail=0）里 `LEVEL dave msg=` 计数 0，本轮日志 8。
- 未跑 R119 16:9（r13vis 传参 -Wide 重复了，命令报参数绑定错误；4:3 已因同一过时夹具红，不再扩跑）。若 lead 要旧全矩阵 fresh，需把 R119 的 `ReachBattle` 补 Dave 点击/Dismiss 后再跑。

## 5. 未证 / 不能算 PASS

1. **路由未完成**：v3 caps=true=40（1-1..4-10）；5-1..5-9 schema2 无 cap、5-10 v3 cap=false，仍 legacy；CURRENT_CAPABILITIES 40/50。5-x 的 dataOnly 植物/僵尸（chooserPlantActor 48 条）未在本席验证，也未计 FAIL。
2. **4-10 自然整关 E2E 未做**：未从第一波真打到 20 波结束/领奖/新植物页/保存→5-1；Yeti 30 波 replay 仅 R160 探针 47/0 的规则/夹具范围；mKilledYeti 快照、银向日葵（5-10）未验。
3. **交互未全矩阵**：本轮 fresh 的是 §4 的 16 个 probe（及各自断言范围），没有逐植物×僵尸/弹种/冰/催眠/南瓜/地刺/磁力/下水/灰烬 N×M 的新独立矩阵；不能据探针绿宣称全覆盖。
4. **未 fresh 重跑 RL18 的 17-probe 大部分**：RL18 视觉席的 R131/R134/R141Fog/R159/PlantsR24/Puff60/NightPlantsBR54/Scaredy61/R107/R120/R139/R124/R60/R113 本轮沿用 RL18 报告（不是本轮 fresh）；本席 fresh 重跑了其中的 R164/R156/R127。其它旧 probe（R116 系、R118、R122、R143..158 逐关、R161-163、R60/R69/R70 等）本轮未跑。
5. **环境**：本轮门禁与标准探针只 en、HD off、非全屏、800×600 / 1280×720 -Wide、seed 20261213；预览另做了 20261216 与 HD-on wide（§3.3），但**未做 zh-Hans 的完整预览全扫、1920×1080、全屏、4x/16x 长跑**；未人耳/波形，未跑原版 exe、未新 [O]。
6. **旧账 allowedZombies 7 条**未修也未验证为可接受，原样列出（§2）交 lead 裁决。
7. **旧探针不是全绿**：R151（双窗红，断言过期）、R119（4:3 红，Dave 夹具过期）是已坐实的测试债；R127 wide 是采集 flake（重跑回绿）。本席只读不能改。
8. **RL18 的潜在口径观察仍成立**（本轮未改）：`Actor.IsAboveFogCanvasParticleZ(z) => z >= ZOrder.Fog` 把 ≥500000 全归 594；Storm 仍 `LevelScene.Stormy.cs:47` z=593 与源 FOG+3=500003 不同，但 4-10 无雾/无 Plantern 当前不可达；`UsableSeedPacketLayer` 用 Fog593 替代源 FOG+2。仍非当前产品 FAIL。

## 6. 本轮相对 RL18 换了什么新方法

1. **全量引用完整性审计**（新脚本 r19data-audit.mjs）：全 50 关 760 个 budget zombie refs、36 个 chooser pool、全部 conveyor/seed/reward/street/next 引用、1-4 allowed 与 chooser 的 implemented 状态——RL18 只做了 W4 budget/chooser + 预览；本轮把“数据可解析/可实现”扩到所有关与 W5 未路由区（并明确区分 5-x dataOnly 预期）。
2. **第三个新种子 20261216** 全 40 关×2 窗 80 进程；并用 **同种子 20261213 重跑与 RL18 的 78 条预览行逐字比对**（跨轮确定性，diff=0；对比 RL18 没有做的 same-seed replay）。
3. **HD on 的 1280×720 wide 全 40 关预览 sweep**（§3.3，RL18 §5 列为未测维度）：新增 `-Hd` 参数，HD 资源开关不改变预览布局/roster。
4. **16 个交互/预览官方 probe 双窗 fresh**（其中 R144/R147/R153/R155/R150/R146/R160/R142/R129/R123 不在 RL18 的 17-probe 表里）：包括 Split Pea/Starfruit/Digger、Blover/Balloon、Pumpkin、Pogo/Magnet、Taco E2E、Vasebreaker、Yeti replay、Chooser/Store、Pool preview、LastChooser 等。
5. **发现 RL18 矩阵未覆盖的两条旧探针债务**：R151（Round15 改层后断言未跟）与 R119（r132 加 3-1 Dave 对话后 ReachBattle 没点击）；解释了为何“RL18 三席 no new FAIL”与“旧探针全绿”不是同一命题。

## 7. 证据索引（相对 `D:/all/项目/DSH工作区/`，除注明外）

- 基线：`work/r19data/{gates.ps1,head.txt,status-before.txt,code-diff-since-rl18.txt,diff-since-rl18.txt,build.log,build-exit.txt,core.log,core-exit.txt,validate-data.log,validate-exit.txt,selftest.log,selftest-exit.txt,save-golden.log,golden-exit.txt,capability.log,coordinate-gate.log,levelid-gate.log}`；隔离 `work/r19data/isolate/`。
- 数据审计：`work/r19data/r19data-audit.mjs`、`work/r19data/audit.log`、`work/r19data-audit-console.log`。
- 预览：`work/r19data/r19data-preview-run.ps1`、`r19data-preview-compare.mjs`、`r19data-preview-cross.mjs`、`preview-{main,alt2,hd}-*.out`、`work/r19data-preview-summary-r19data_{main,alt2,hd}.json`、`preview-{main,alt2}-compare.log`、`preview-hd-compare.log`（脚本 `r19data-hd-compare.mjs`）、`preview-cross.log`；`runs/r19data_{main,alt2,hd}_<a><s>_{43,169}/run.log`+PNG（main/alt2 各 80 目录、80 PNG；HD wide 40 目录/40 PNG）。
- 探针：`work/r19data/laneA.ps1`、`laneB.ps1`、`lane-151.txt`、`lane-142.txt`、`probes-summary.txt`；`runs/r19d_<probe>_{43,169}/run.log`；R127 重跑 `runs/r19d_127_169b/`；R119 重跑 `runs/r19d_119b_43/`；旧绿对照 `runs/r15b_R151SplitStarDiggerProbe_43/run.log`、`work/r119-final-verify/runs/ph_800_zh/run.log`。
- 源码锚点：[S] `work/pvz_research/_src/PvZ-Portable/src/Lawn/Zombie.cpp:2733,2776`；[D] `src/Dev/R151SplitStarDiggerProbe.cs:418-424`、`src/Actors/World4Digger.cs:249-250,311-312`、`src/Actors/ActorRenderOrderRules.cs:61-62`、`src/Core/RowBandZ.cs:53,66`、`src/Dev/R119PreviewHintProbe.cs:145-155`、`src/Data/Levels/3-1.json`（dave first-501）、git `dc5efa5`、`46e5648`。

## 8. 给 lead 的最小行动单

1. **可采纳本席范围**：HEAD 3d1f560 fresh gates 全绿；数据/引用完整性 0 新问题；预览 main+新种子 20261216+HD wide 全 0 issue；16 个交互/预览 probe 中 13 个双窗全绿，**无新的产品 FAIL**。
2. **不能写“旧探针全绿/全矩阵 fresh 通过”**：R151 双窗 59/1（断言过期：应改 `RowBandZ.Particle` 期望为 actor z+1/ZombieEffectZ），R119 4:3 37/3（ReachBattle 需处理 3-1 Dave）。两者是 test 侧旧债，非产品回归；需由可写 test 的一轮更新或明确留账。
3. R127 wide 187/2 为历史采集 flake，已隔离重跑 189/0；R139/R127 历史同型 flake 仍在（不是新 FAIL）。
4. 发布仍有 §5 未证（5-x 路由、4-10 自然 E2E、全互动矩阵、全旧 probe、全环境/音频视觉席），本报告不签全量发布 PASS。
