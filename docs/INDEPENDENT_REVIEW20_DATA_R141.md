# W4 独立验证 #20 — 完整性 / 数据 / 交互 / 预览派（R141）

> 代理：`w4-review20-data`（fresh 第二十轮，只读）。未改 production/test、未 commit；本席唯一新增为本报告 `docs/INDEPENDENT_REVIEW20_DATA_R141.md`（开工 `git status --porcelain` 为空；落盘时另有并行席位未跟踪的 `INDEPENDENT_REVIEW20_MECHANISM_R141.md` / `INDEPENDENT_REVIEW20_VISUAL_R141.md`，非本席）。
> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`。
> 受审快照：`D:\all\项目\PVZGodotZP`，`HEAD=a2334dcca9a568d266c22133f40ecee6c153935b`（`a2334dc`，Round43；父 `6ab5658` = RL19 三份报告）。
> 环境：en（R119 专用 zh-Hans）、非全屏、HD off、`--mute`；800×600 与 1280×720 `-Wide`（visible 1066×600）；预览 seed=20261213。未运行原版 exe、未新反编译 [O]。
> 记号：`[P]`=本轮 fresh 隔离 profile 真窗实跑/独立重算；`[D]`=主仓/原版源静态对照；`[H]`=既有截图只读重分析。证据路径除非注明均相对 `D:/all/项目/DSH工作区/`。

## 0. 结论（先给 lead）

**本席已测范围：0 个新的确定 product FAIL；fresh 门禁全绿；Round43 四项测试债的修复经 fresh 双窗复核成立；主 seed 预览双窗 fresh 全绿且与 RL19 同 seed 逐行一致。** 但本轮按 lead 的“立即落盘、不再扩跑”指令停在 10 个 probe run（4 个 probe）之后，**没有**重跑 RL19 的完整 16-probe 交互矩阵，也没有做本轮原计划的新种子 / zh-Hans / HD-on 预览 sweep；这些列入 §7 未证，不签全量发布 PASS。

- **快照/改动边界 [D]**：`6ab5658..HEAD` 只有 7 个文件（`docs/SPLITSTAR_DIGGER_R141.md`、`docs/W4_ROUND43_VALIDATION_DEBT_R43.md` + 5 个 `src/Dev` probe 文件，+126/−3）。`src/Dev` 5 个文件全部是测试探针：R119PreviewHintProbe、R127ThreepeaterPreviewEdgeProbe(.Parts)、R139HealthOverlayProbe.Sections、R151SplitStarDiggerProbe；**没有 production / tests / tools 改动**。
- **Fresh 门禁 [P]**：build exit0（0 errors / 109 warnings）；Core **1881 passed / 0 failed / 0 skipped**；validate exit0 `levels=50 ... crossIssues=0`；1-1 selftest **passes=239 failures=0**；save golden **30/0**（2-5 KNOWN-REJECT 照旧）；capability current；CoordinateGate **PASS 190 files** / LevelIdGate **PASS 171 files**。
- **数据/引用完整性 [D]**：全 50 关引用 0 broken（760 个 budget zombie refs），identity/schema/caps 正常；chooser pool 36/36 规则；W4 budget 160 波源复算 0 diff；`ALLOWED_DIFFS=7` 为 RL19 已列的旧账（非本轮新增）。本轮新增的 6 类一致性检查（budget types⊆allowed、reward∈next chooser pool、chooser 形状、nextLevel 链、x-5/x-10 无 chooser pool、wave count↔budget 长度）**0 新问题**。
- **预览 [P]**：main seed 20261213 双窗 80 进程（40 关×2；39 关有预览、2-5 正确无 street preview），**78 条预览行 / 80 PNG / exitBad=0 / 双窗 lineDiff=0 / issues=0**；同 seed 与 RL19 main 双窗逐行 **39/39 ×2 全等**。
- **Round43 四债 fresh [P]**：R151 双窗 **60/0 ×2**；R119 zh-Hans **61/0（4:3）** / **80/0（16:9）**；R127 **189/0 ×4**（每窗 2 次：`…_43`,`_43b`,`_169`,`_169b`）；R139 **160/0 ×2**（1280×720 + 800×600；`pixel_stats.tsv` 23 行与 r43 逐字相同）。
- **独立验证 Round43 的测试侧改动没有靠“放水”过关 [P/H]**：R119 wide 旧 nearWhite 的 8 个像素独立重算确认全是浅青水花（(235–239,254–255,255)，spread 16–20），neutral-white=0 / pure≥250=0，与日志 avg 一致；R139 全 23 case 的 mask 内差异**全部**落在 FPS/TPS 动态字区 bbox (64..95, 648..667)，独立按探针同公式重算 row4→5 = overlap 485 / visible 87 / hidden 398 / coverPixels 1519 / labelFootprint 1299 / ratio .084，与 tsv 完全一致。

## 1. Fresh 门禁（本席本轮实跑，HEAD a2334dc）

| 项 | 实测 | 证据（`work/r20data/` 或注明的相对路径） |
| --- | --- | --- |
| git | HEAD `a2334dcca9a568d266c22133f40ecee6c153935b`；`status-before.txt` 0 bytes；`6ab5658..HEAD` 7 files / +126−3；code-diff 只 5 个 `src/Dev` | `head.txt`、`status-before.txt`、`log.txt`、`diff-since-rl19.txt`、`names-since-rl19.txt`、`code-diff-since-rl19.txt` |
| build `dotnet build PVZGodotZP.csproj --nologo -v q` | exit0；**0 errors / 109 warnings** | `build.log`、`build-exit.txt` |
| Core 全量 `dotnet test ... --nologo` | exit0；**1881 passed / 0 failed / 0 skipped**（18 s） | `core.log`、`core-exit.txt` |
| 隔离 headless `--validate-data` | exit0：`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `validate-data.log`、`validate-exit.txt` |
| 隔离 1-1 `--selftest --mute` | exit0：`LEVEL SELFTEST done passes=239 failures=0` | `selftest.log`、`selftest-exit.txt` |
| `--fixed-fps 60 --golden-saves` | exit0：**GOLDEN SAVE SUMMARY pass=30 fail=0**；2-5 KNOWN-REJECT rejected=true 照旧 | `save-golden.log`、`golden-exit.txt` |
| CapabilityReport `-- --check` | exit0：`capability report is current (docs/CURRENT_CAPABILITIES.md + .json)` | `capability.log`、`capability-exit.txt` |
| CoordinateGate / LevelIdGate | exit0：**PASS 190 files / PASS 171 files** | `coordinate-gate.log`、`levelid-gate.log`、`*-exit.txt` |
| golden manifest 静态 | 30 cases；sha256 `01DAAE19733F1A2EE1F4F985FA3A271A51F4EEA42FC0C8983E4F5726CDB829C0`，与 RL19 记录相同（本轮未改） | node 读 `tests/fixtures/saves/golden-manifest.json` |

驱动 `work/r20data/gates.ps1`；APPDATA/LOCALAPPDATA/TEMP 隔离到 `work/r20data/isolate/`。

## 2. 数据 / 引用完整性审计（静态，[D]；含本轮新增角度）

`work/r20data/r20data-audit.mjs`（沿用 RL19 的源表语义并重读，新增 6 类检查）→ `work/r20data-audit-console.log`。

| 检查 | 实测 |
| --- | --- |
| 表计数 | `defs=33 allowed=33 sourceWaves=50 levels=50 plants=49 actors.zombies=33 actorIds=33 cardIds=1`；`STATUS plants={implemented:32,dataOnly:17} zombies={implemented:19,dataOnly:14}`；dup zero |
| identity/schema/caps | `IDENTITY issues=0`；`schema={v2:9,v3:41,other:0}`；`caps={true:40,false:1,none:9}`；`routed=40` 本轮逐项确认 = 1-1..4-10（脚本里沿用的 `routedIs31to40` 名字是 RL19 遗留的错误比较对象，显示 false；实际 `routed` 次序与 1-1..4-10 全等，本席已单独核对） |
| 全 50 关引用完整性 | `allowed=0 budget=0 chooserCard=0 conveyorCard=0 seedBankSeed=0 rewardSeed=0 streetType=0 next=0 dupes=0`；`budgetZombieRefsChecked=760`；`NONIMPL_ALLOWED_1to4=0`；`CHOOSER_ALL_LEVELS n=36 bad=0` |
| W4 budget 源复算 | `W4_BUDGET_DIFFS 0 wavesChecked=160`；`WAVE_COUNT_DIFFS 0` |
| 源 allow 表差 | `ALLOWED_DIFFS 7`（旧账原样）：2-5 miss POLE_VAULTING/NEWSPAPER；2-8/2-9/2-10 miss BACKUP_DANCER；5-8/5-9/5-10 miss IMP |
| 旧账负数 | `nonIntBudget=31`（如 1-8.w5=-2、4-1.w5=-1，均 pointsAfterMissing 负值且 spendBudget≥0；RL19 已列为观察，本轮 W4 仍源复算 0 diff） |
| 5-x dataOnly | `chooserPlantActor=48` 全部属于 5-1..5-10 的 W5 dataOnly（未路由；不计 FAIL，不宣称已实现） |
| 特殊模式 1-5..4-10 的 x-5/x-10 | 1-5 wallnut_bowling:conveyor cap10；1-10 conveyor；2-5 whack_a_zombie:locked cap3；2-10 conveyor；3-5 little_trouble:conveyor；3-10 conveyor；4-5 scary_potter:locked cap1；4-10 conveyor；**没有任何 x-5/x-10 有 chooser pool** |
| 4-5 | pots `[15,20,25]` stages=3；disabledColumns / leafDisguises 照源；`potRefsBad=0`；**OK** |
| 4-10 | conveyor pool 权重 `LILY_PAD:25,SEA_SHROOM:10,MAGNET_SHROOM:5,BLOVER:5,CACTUS:15,STARFRUIT:25,SPLIT_PEA:5,PUMPKIN:10`（poolBad=0）；start=200 slotCap=10 initial=[] firstCountdown=200 replay=200 mode=weighted_pool；`stormyNight={enabled:true}`、`fog={enabled:false,leftColumn:-1}`、4-9 fog={enabled:true,leftColumn:4}；waveCount20 budget0 spend3 / budget19 spend8 |
| 街景 capacity | `STREET_CAPACITY issues=0` |
| routed keys / seam 常量 | `ROUTED_KEYS missing=0`；`LevelLayerZ` seam 源文本 ok=true；`Actor` aboveFog/top predicates true |
| **RL20 新：budget types⊆allowed** | `BUDGET_TYPES_NOT_ALLOWED 0`（FLAG_ZOMBIE 按原版 flag 强制、不在 allowed 中属预期，已排除） |
| **RL20 新：reward→next chooser pool** | `REWARD_NOT_IN_NEXT_CHOOSER_POOL 0`；W4 链 4-1 PLANTERN→…→4-10 CABBAGE_PULT→5-1（含 4-9 []） |
| **RL20 新：chooser 形状** | `CHOOSER_SHAPE_BAD 0`（36 个 chooser 均 required=6 ≤ capacity、≤ pool）；`NEXT_CHAIN_BAD 0`；routed allowed 空/重复均空；`ROUTED_WAVECOUNT_BUDGETLEN` 仅 2-5（whack：count8, budgets0，预期特例） |

## 3. 预览 fresh 全扫（主 seed，[P]，真窗双分辨率）

驱动 `work/r20data/r20data-preview-run.ps1`（RL19 预览法 + `-Locale` 支持；每关每窗独立进程/独立 APPDATA/profile、all-plants 解锁、en、HD off），解析 `work/r20data/r20data-preview-compare.mjs`。因为 runner 每次只跑一个窗，本席分别跑了 43 与 169 两批（各 40 进程）。

| 批次 | seed | 窗 | 进程 / 目录 | 预览行（39 关×2） | PNG | exitBad | 双窗 lineDiff | issue |
| --- | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| main | 20261213 | 800×600 + 1280×720 -Wide | 80 | **78** | **80** | 0 | 0 | **0** |

- 证据：`work/r20data-preview-prev.out`、`work/r20data-preview-prev-wide.out`、`work/r20data-prev-summary-r20data_prev-{43,169}.txt`、`work/r20data-preview-summary-r20data_prev.json`、`work/r20data-preview-prev-compare.log`；逐 run `runs/r20data_prev_<a><s>_{43,169}/run.log` + 1 PNG。
- 每条预览验证：`count==actors数==sum(roster)`；`candidateCounts` 合计 == candidates 分子/分母；按 `cap=(10/20/30/40→18, 25→15, 其余10)`、`n=max(1,min(floor(c*cap/total),c))`（pool/fog 另加 index10 Ducky=1，不参与分母）复算 roster 逐一相等；**2-5 正确无 street preview**，有 PNG。
- 主 seed counts 样例：1-1=5、1-10=15、2-10=17、3-5=14、3-10=16、4-1=10、4-5=9、4-10=18（全表 COUNTS 行）。4-10 行：`count=18 source=waves candidates=122/122 candidateCounts=[0:54,2:29,4:16,15:5,16:6,17:7,18:5] ... types=[Z_01x7,Z_02x4,Z_03x2,Z_11x1,Z_16x1,Z_17x1,Z_18x1,Z_19x1,Z_20x0]`。
- **跨轮同 seed 复现**：本席 main 双窗 78 条预览行与 RL19 `r19data_main` 的对应 78 条逐字比较 → 43: `compared 39 diff 0`、169: `compared 39 diff 0`（见 §6 的 node 内联核对；RL19 summary 文件 `work/r19data-preview-summary-r19data_main.json`）。
- **未做（原计划被 lead 停止指令取消）**：新种子 20261217、zh-Hans 4:3、HD-on 4:3 全量预览 sweep（RL19 已做过其他 seed/HD wide，不是本轮 fresh）；见 §7。

## 4. Round43 四项验证债 — fresh 双窗与独立核对

### 4.1 fresh 结果（[P]）

| Probe | 800×600 | 1280×720 -Wide | 证据（`runs/<tag>/run.log`） |
| --- | ---: | ---: | --- |
| R151SplitStarDiggerProbe | **60/0** exit0 | **60/0** exit0 | `r20d_151_43`、`r20d_151_169` |
| R119PreviewHintProbe（zh-Hans） | **61/0** exit0 | **80/0** exit0 | `r20d_119_43`、`r20d_119_169`（passed locale=zh-Hans） |
| R127ThreepeaterPreviewEdgeProbe | **189/0**（`_43`、`_43b`） | **189/0**（`_169`、`_169b`） | `r20d_127_{43,43b,169,169b}` |
| R139HealthOverlayProbe | **160/0** exit0（1 次） | **160/0** exit0（1 次） | `r20d_139_43`、`r20d_139_169` |

- R151 详情 fresh 双窗一致：`R151 PASS r152 TUNNELING->RISING: ... rise=69.5,508 z=411 expected=(69.5,508) actorZ=410`（断言已改为 `ActorRenderOrderRules.ZombieEffectZ(dz)` 且 `riseNode.ZIndex == dn.ZIndex + 1`，不再期望旧 470）。
- R119 详情：每次 `R119 DAVE advanced lines=5 phase=Battle battle=True`（4:3/169 各有 3 次）；wide 水条 `nearWhite(neutral RGB>=235, spread<=10)=0`，`intro_mid [-61.966,300..−1.5,420] pixels=10224 avg=(60.5,230.1,249.9)`、`intro_end [-131,300..−1.5,420] pixels=22176 avg=(109.3,228.6,253.4)`；4:3 也 61/0（不含 wide-only 水条断言）。
- R127 详情：fresh 4 次全部 189/0、exit0；wide 日志有两段 settle：`SETTLE preview_battle frames=4 stable=3 window=1280x720`、`SETTLE preview_selected_battle frames=4 stable=3 window=1280x720`。未再出现 A23 整窗 bbox；本轮只做 4 次（每窗 2 次），少于 Round43 的 11/11，但方向一致。
- R139 详情：`C oracle mask: CoverTest excludes dynamic FPS/TPS pixels x<200 && y>=600 ...`，23 条 `C stat` 的 tsv 与 r43 的 tsv 去 tag 后 **23/23 行相同**。

### 4.2 独立重算：R119 nearWhite、R139 mask（[H]/[P]）

- **R119**：用 PIL 直接读本席 fresh `runs/r20d_119_169/r20d_119_169_preview_intro_end.png`（1280×720，root offset 133；rect 22176 px）与 r43 原图，`work/r20data/r20data-check-r119.py` 两图结果一致：**旧谓词 `R≥235&&G≥235&&B≥232` 命中 8 px**，颜色 `(237,254,255)×2,(238,254,255)×2,(239,255,255)×2,(235,254,255)×1,(239,254,255)×1`，spread 16–20；**新 neutral 谓词命中 0；pure≥250 为 0；avg=(109.3,228.6,253.4)** 与日志一致。即 8 个旧命中是浅青水花（红通道 235–239 而 G/B 254–255），不是未覆盖的 placeholder 白；新的 neutral 谓词仍能抓 255/255/255，但语义范围确实收窄为“中性白”。
- **R139**：`work/r20data/r20data-check-r139-rescore.py` 对 fresh `r20d_139_169` 的四张 PNG 按探针同公式重算：`row4→5` 未 mask 时 overlap=755 visible=357 hidden=398 coverPx=1789 labelFootprint=1569 ratio=.312；**mask 时 overlap=485 visible=87 hidden=398 coverPx=1519 labelFootprint=1299 ratio=.084**（与 `r20d_139_169_pixel_stats.tsv` 的 485/87/398/1519/1299/.084 全等；`.312` 处不 mask 也在 .42 内，但 RL19 当时的动态 FPS 变化可把它推到 .563）。`above own zombie row0` 未 mask .702 → mask .811（tsv .811）。
- **mask 是否伤到真 label**：`work/r20data/r20data-check-r139-maskall.py` 对 fresh 23 case 的 base→label / base→cover 差异做全图扫描，**mask 内（x<200,y≥600）所有差异 bbox 均为 x=64..95, y=648..667**，正是 FPS/TPS 动态字区（每 case 270–567 px）；未发现 mask 内落在任何健康标签上的差异。另 `both` 图相对 cover 的 mask 内差异为 0。说明 mask 只剔除 FPS 噪声、未丢 label 证据。
- **边界观察（非 FAIL）**：mask 是粗略矩形（200×120=24000 px，占 1280×720 的 2.6%），本轮只验证了这 23 个 case 的标签都不在该区；R119 的 neutral-white 是新谓词（spread≤10），理论上会漏掉被轻微染色的白孔。二者都是测试侧改动，不是产品改动；后续若复用需配合更精确的 ROI/中性白像素断言。

## 5. 本轮 fresh 官方探针（交互 / 预览）——仅 4 个 probe / 10 run

按 lead 停止指令，本轮只完成 10 个 probe run（见 §4.1 的四行）。**RL19 其余 12 个交互/预览 probe 本轮未 fresh 重跑**：R164BurnReview5Probe、R142ChooserStoreProbe、R129PoolPreviewProbe、R123LastChooserProbe、R140PoolConveyorProbe、R156BowlingLayerProbe、R144CactusProbe、R147BloverBalloonProbe、R153PumpkinProbe、R155PogoMagnetProbe、R150TacoEndToEndProbe、R146VasebreakerProbe、R160World4YetiReplayProbe、R159World4Level410Probe、R141FogProbe、R131HitFxLayerProbe、R134ProjectileRowLayerProbe、R141AudioProbe、R143..R158 逐关探针。它们在 RL19 的 green 是历史记录，**不是本席 fresh 结论**。

## 6. 本轮相对 RL19 换了什么新方法

1. **静态一致性新角度**：在 RL19 的引用完整性之外，新做 `budget types ⊆ allowedZombies`（除 FLAG）、`reward seeds ∈ next chooser pool`、`chooser required=6 ≤ capacity`、`nextLevel` 整链、`x-5/x-10 无 chooser pool`、`waveCount↔budgets 长度`（只允许 2-5 特例）；结果 0 新问题。
2. **R119/R139 独立像素重算**：不只看 probe PASS 文本，直接 PIL 读 1280×720 原 PNG 重算 nearWhite 构成与 R139 四项统计，验证测试侧改动的语义与边界（§4.2）；并全 23 case 扫 mask 内差异 bbox，证明没有掩掉健康标签。
3. **Round43 四债 fresh 双窗实跑**（含 zh-Hans 16:9 的 R119、R127 每窗 2 次重复、R139 双窗），不只是复述 Round43 的 60/0、61/0、80/0、189/0、160/0。
4. **主 seed 预览双窗 fresh + 跨轮同 seed 逐行比对**：78 条预览行与 RL19 同 seed 双窗 diff=0，确认 Round43 未改变预览 roster/布局。

## 7. 未证 / 不能算 PASS（本轮明确不签）

1. **非全量交互矩阵**：本轮只 fresh 跑 4 个 probe（§4.1）；RL19 的其余 12 个交互/预览 probe 与更老全集（R116 系、R122、R143..R158、R60/R69/R70 等）未 fresh 重跑；**不能**写“旧 probe 全绿 / 全矩阵 fresh 通过”。
2. **预览新维度未做**：本轮只有 seed 20261213 的 en/HD-off 双窗；新 seed（20261217）、zh-Hans 全扫、HD-on 4:3、1920×1080 / 全屏 / 4x-16x 长跑均未做。RL19 做过 20261216+HD wide 等，非本轮 fresh。
3. **5-x 未路由**：5-1..5-9 仍 legacy（schema2）、5-10 cap=false；5-x 的 dataOnly 植物/僵尸（48 条 chooserPlantActor）不在本轮验证/实现范围，未计 FAIL。
4. **4-10 自然整关 E2E 未做**：未从第一波真打到 20 波结束→CABBAGE_PULT 掉落/领奖→5-1 持久化；R159/R160 本轮未 fresh 重跑（停止指令）；Yeti 重玩/30 波只到既有历史证据，不是本席结论。
5. **原版证据**：未运行 EN 1.0.0.1051 exe、未新反编译 [O]；所有 [S] 对照来自既有 `work/pvz_research/_src/PvZ-Portable/src`，本轮只做静态复读。
6. **旧账**：`ALLOWED_DIFFS=7`、`nonIntBudget=31` 负数、`chooserPlantActor=48` dataOnly 原样存在，未修也不计 PASS；`routedIs31to40` 是 RL19 脚本遗留的命名/比较对象错误（已单独核对 routed=1-1..4-10），不是产品数据错误。
7. **被中断的运行**：`r20d_139_169b` 在 lead 停止时仍在跑（out 0 字节），`lane-priority.ps1` 中其后的 R159/R160/R140/R146 未启动；`lane-rest.ps1` 虽已写好但未运行。以上一律不计结果。
8. **R139 mask / R119 neutral-white 的通用性**：仅验证本轮 23+1 例；mask 是粗 ROI 矩形、neutral-white 是收窄后的谓词，若以后 case 的标签落进 x<200,y≥600 或白孔被染色，oracle 可能误判/漏判。非当前产品 FAIL。

## 8. 证据索引（相对 `D:/all/项目/DSH工作区/`，除注明外）

- 门禁：`work/r20data/{gates.ps1,head.txt,status-before.txt,log.txt,diff-since-rl19.txt,names-since-rl19.txt,code-diff-since-rl19.txt,build.log,build-exit.txt,core.log,core-exit.txt,validate-data.log,validate-exit.txt,selftest.log,selftest-exit.txt,save-golden.log,golden-exit.txt,capability.log,capability-exit.txt,coordinate-gate.log,coordinate-gate-exit.txt,levelid-gate.log,levelid-gate-exit.txt}`。
- 数据审计：`work/r20data/r20data-audit.mjs`、`work/r20data-audit-console.log`、`work/r20data-audit.out.txt`。
- 预览：`work/r20data/r20data-preview-run.ps1`、`work/r20data/r20data-preview-compare.mjs`、`work/r20data-preview-prev.out`、`work/r20data-preview-prev-wide.out`、`work/r20data-preview-prev-compare.log`、`work/r20data-preview-summary-r20data_prev.json`、`work/r20data-prev-summary-r20data_prev-{43,169}.txt`；逐 run `runs/r20data_prev_<a><s>_{43,169}/run.log` + PNG（80 目录、80 PNG）。
- Probes：`work/r20data/lane-priority.ps1`、`work/r20data/lane-priority.txt`、`work/r20data/r20d_*.out`；逐 run `runs/r20d_{151,119,127,139}_*/run.log`（`r20d_151_{43,169}`、`r20d_119_{43,169}`、`r20d_127_{43,169,43b,169b}`、`r20d_139_{43,169}`）。
- 独立像素重算：`work/r20data/r20data-check-r119.py`、`work/r20data/r20data-check-r139-rescore.py`、`work/r20data/r20data-check-r139-maskall.py`；原图 `runs/r20d_119_169/r20d_119_169_preview_intro_end.png`、`runs/r20d_139_169/r20d_139_169_*_{base,cover,label,both}.png`；统计 `runs/r20d_139_169/r20d_139_169_pixel_stats.tsv`、`runs/r20d_139_43/r20d_139_43_pixel_stats.tsv`；对照 `runs/r43c_r119_169/r43c_r119_169_preview_intro_end.png`。
- 源码锚点 [D]：`src/Dev/R151SplitStarDiggerProbe.cs`（z 断言）、`src/Dev/R119PreviewHintProbe.cs`（Dave 对话 / Seek shift / nearWhite 谓词）、`src/Dev/R127ThreepeaterPreviewEdgeProbe*.cs`（settle）、`src/Dev/R139HealthOverlayProbe.Sections.cs`（mask）；`docs/W4_ROUND43_VALIDATION_DEBT_R43.md`、`docs/W4_GOLDEN_RECORD_R141.md`、`docs/FIDELITY_GATES.md`、`docs/USER_BUG_LEDGER_W1_W3.md`。

## 9. 判定

**PASS — 本席已测范围（fresh 门禁、数据/引用审计、主 seed 预览双窗、Round43 四债的 fresh 双窗与独立像素重算）未发现新的确定 product FAIL。** 按 lead 停止指令，本轮只跑到 10 个 probe run；未重跑完整 16-probe 交互矩阵、未做新 seed/zh/HD 预览 sweep、未做 4-10 自然 E2E / 5-x 路由 / 原版 exe；未证项见 §7。本报告不能替代整项目发布 DoD，最终由 lead 汇总三席后裁决。
