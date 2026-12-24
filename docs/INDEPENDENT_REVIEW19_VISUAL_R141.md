# W4 独立验证 #19 — 视觉 / 坐标 / 宽屏派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（fresh 第十九轮视觉 / 坐标 / 宽屏，成员 `w4-review19-visual`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照 **HEAD=`3d1f5603bb903f20c0775ea1eaa6a4e773cdcd95`**（短 `3d1f560`，父 `50b68b5`）。开工 `git status --porcelain=v1` 为空。
> 只读边界：未改 production/test、未 commit；本席在主仓唯一写入为本文件 `docs/INDEPENDENT_REVIEW19_VISUAL_R141.md`。所有本轮脚本、重评分脚本、日志、截图只在 `D:/all/项目/DSH工作区/work/r19vis/`、`runs/r19vis_*` 等 work 路径。同期另有其它席位写各自的 RL19 报告，不是本席写入。
> 记号：`[D]`=主仓静态对照；`[P]`=本轮 fresh 真窗隔离 profile 实跑或独立像素重评分；`[H]`=历史已存截图重分析。未运行原版 exe、未新反编译。

## 0. 结论（先给 lead）

**产品层：PASS（本席本轮已跑范围）——未发现新的、可坐实的 product FAIL。** 但**官方探针没有稳定全绿**：本轮 fresh 17×2 视觉矩阵 32/34 首跑绿，2 条首红都是 R127 的截图夹具竞态；随后 R139 16:9 同一官方探针在隔离重复中出现 158/2。两者均已用新证据定位为**验证侧像素 oracle 缺陷**，不是 z/坐标/宽屏图层回归。

1. **快照没有产品/测试改动。** 开工干净，`git diff --stat 50b68b5..3d1f560` 只有 RL18 三份 docs（+330 行）；`src/tests/tools` 0 变更。以下基线也是 fresh 全绿（除既定 Intro10 旧红）：build exit0/0 errors，Core **1881/0/0**，CoordinateGate **PASS 190**，LevelIdGate **PASS 171**，validate exit0 `levels=50 ... crossIssues=0`，capability current，1-1 selftest **239/0**，save golden **30/0**（2-5 KNOWN-REJECT 照旧）；Intro10 仍是既定旧红 **31/1**，仅记录、不冒称 PASS。
2. **全视觉矩阵 fresh 17 probes × 2 窗。** 32/34 首跑 exit0 / fail0：R164 89/0、R131 103/0、R134 101/0、R141Fog 67/0、R159 61/0、PlantsR24 169/0、PuffFume60 49/0、NightPlants54 42/0、ScaredySpore61 34/0、R107 all 34/0、R120 50/0、R139 160/0、R156 33/0、R124 58/0、R60Layers 54/0、R113 dave 18/0 均为**双窗**；**R127 首跑 800×600 与 1280×720 都是 188/1**（唯一红 A23）。
3. **R139 wide：本轮 fresh 不是稳定绿，但红已定位为旧 oracle 读取动态 FPS/TPS HUD。** fresh wide 3 次：矩阵 `r19vis_r139_169` **160/0**，隔离重复 `r19vis_139w_1` **158/2**（row3→4 .511、row4→5 .563），`r19vis_139w_2` **160/0**。失败截图与绿截图 targeted 区域完全一致：只屏蔽最左下角动态 FPS/TPS 文字（x<200,y≥600）后，所有 **23/23** 像素遮挡断言通过，且 **7 个宽屏 run（含 4 个历史 run：2 红 2 绿，及 3 个本轮 fresh）重评分的 23 项 masked signature 全等**（SHA256 `cb99a7a0c6489eabce72a5648175307636665d9275f29fddbbfcb661a426308a`）。因此不能写“R139 双窗稳定绿”；也不能把它当新产品 FAIL。
4. **R127 A23：旧截图夹具竞态本轮在两窗再次出现。** 首跑 43 与 169 都是 188/1；隔离重跑 43b=188/1、169b=188/1、43c=189/0。真截图显示失败 run 的第一张 baseline/body-only 还处于加载前占位（屏底 `r127_preview_<tag>'s House`，无 HUD/seed bank），数帧后的 head/ghost/grid 截图已切为完整 HUD/Board，于是“相对 baseline 的全窗 diff”变成整窗；几何、三头、Tint、位置等 188 条逻辑断言全部 PASS，稳定窗口的正常 bbox 是 68×78、x 差 5。不是产品图层问题，但不能声称矩阵全绿。

本轮结论是“**产品范围未发现新 FAIL；两条验证夹具 FAIL/不稳定需继承给 lead/后续修探针，不应改生产阈值或改 z**”。lead 在 R139 重复中途要求立即落盘、不再扩跑；本席已停掉剩余 stress（`job_kill`），未启动 R139 换 seed/HD/zh 或额外 R127 stress，均不计结果。

## 1. 本轮 fresh 基线与范围（[P]）

驱动 `work/r19vis/baseline.ps1`，隔离 APPDATA/LOCALAPPDATA/TEMP；日志相对 `D:/all/项目/DSH工作区/`。

| 检查 | 本轮实测 | 证据 |
| --- | --- | --- |
| git | HEAD `3d1f5603bb903f20c0775ea1eaa6a4e773cdcd95`；开工 porcelain 空；`50b68b5..HEAD` 只有 RL18 三份 docs（+330） | `work/r19vis/head.txt`、`status-before.txt`（0 B）、`since-r18.txt` |
| `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` | exit0，0 errors（185 条 solution-build 告警） | `work/r19vis/build.log`（末段“0 个错误”） |
| Core 全量 `--no-build` | exit0，**1881 passed / 0 failed / 0 skipped**（19 s） | `work/r19vis/core.log` |
| CoordinateGate / LevelIdGate | **PASS 190 files / PASS 171 files** | `work/r19vis/coordinate.log`、`levelid.log` |
| CapabilityReport `--check` | exit0，current | `work/r19vis/capability.log` |
| 隔离 `--headless --mute -- --validate-data` | exit0：`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `work/r19vis/validate-data.log` |
| 1-1 `--selftest --mute` | exit0：`LEVEL SELFTEST done passes=239 failures=0` | `work/r19vis/selftest-11.log` |
| Intro10 `--selftest` | exit1：**31/1**，仍 `live pea ground shadows ... projectiles=0 shadowItems=0`（RL16–18 同条旧红） | `work/r19vis/selftest-intro10.log` |
| save golden | exit0：**GOLDEN SAVE SUMMARY pass=30 fail=0**；2-5 KNOWN-REJECT rejected=true 照旧 | `work/r19vis/save-golden.log` |

范围是视觉/坐标/宽屏回归：17 个既有官方视觉探针（与 RL18 相同集合）、R139 重复、独立像素重评分。未重跑全部旧 W1–W3 机制/玩法探针，未做全 50 关自然通关、全角色 N×M 或原版 exe 逐像素；本报告不是整项目发布通过。

## 2. 全视觉矩阵（[P]，fresh 隔离 profile；`work/r19vis/matrix.ps1`）

统一 runner `work/r13vis/r13vis-runner.ps1`（参同 `r142-chooser-rerun.ps1`，多透传 Extra），`-Locale en -NoBuild -TimeoutSec 300`；每 tag 独立 APPDATA/LOCALAPPDATA/TEMP/profile、`--mute`、HD off，43=800×600 / 169=1280×720 `-Wide`。逐 run `runs/r19vis_<short>_<43|169>/run.log`；汇总 `work/r19vis/matrix-results.txt` 有 34 行 + `R19VIS MATRIX DONE`，全量未筛。`r19vis_r120_*` 带 `--expect-locale=en --expect-wide=<...> --expect-hd=false`；`r19vis_r107all_*` 带 `--case=all`；`r19vis_r113dave_*` 带 `--mode=dave`。

| Probe（Scene 名） | 800×600 | 1280×720 -Wide | 首跑 |
| --- | ---: | ---: | --- |
| R164BurnReview5Probe | **89/0** | **89/0** | 双绿 |
| R131HitFxLayerProbe | **103/0** | **103/0** | 双绿 |
| R134ProjectileRowLayerProbe | **101/0** | **101/0** | 双绿 |
| R141FogProbe | **67/0** | **67/0** | 双绿 |
| R159World4Level410Probe | **61/0** | **61/0** | 双绿 |
| PlantsR24Probe | **169/0** | **169/0** | 双绿 |
| PuffFumeR60Probe | **49/0** | **49/0** | 双绿 |
| NightPlantsBR54Probe | **42/0** | **42/0** | 双绿 |
| ScaredySporeR61Probe | **34/0** | **34/0** | 双绿 |
| R107CraterHouseProbe `--case=all` | **34/0** | **34/0** | 双绿 |
| R120ProgressZProbe | **50/0** | **50/0** | 双绿 |
| R139HealthOverlayProbe | **160/0** | **160/0** | 本轮首跑双绿（但见 §3 不稳定） |
| R156BowlingLayerProbe | **33/0** | **33/0** | 双绿 |
| R124SquashLayerProbe | **58/0** | **58/0** | 双绿 |
| R60LayersProbe | **54/0** | **54/0** | 双绿 |
| R127ThreepeaterPreviewEdgeProbe | **188/1（exit1）** | **188/1（exit1）** | **双红 A23，见 §4** |
| R113LevelFeelProbe `-Mode dave` | **18/0** | **18/0** | 双绿 |

统计：34 行中 exit0=32、exit1=2；除 R127 两条外未发现 FAIL/ABORT。首跑期间同机有其它席位 data preview sweep（`r19data_main/alt2` 等）与 mechanism probe 并发，此环境事实与下述两个时序型截图 flake 相符；不把它当产品豁免，也不把“首跑不绿”掩盖。

### 2.1 R127 隔离重跑（仍按 lead 早前指示，在停跑前已完成）

| Tag | 结果 | 关键 BBOX / 备注 |
| --- | ---: | --- |
| `r19vis_r127_43` | 188/1 exit1 | ghost/grid/head 全窗 `x=10 y=0 w=788 h=593 count≈62k`；body 正常小框；first-run |
| `r19vis_r127_169` | 188/1 exit1 | ghost/grid/head 全窗 `x=12 y=0 w=1266 h=712 count≈90k`；first-run |
| `r19vis_r127_43b` | 188/1 exit1 | 第一隔离复跑仍红；ghost count 62818 / grid 62805 全窗 |
| `r19vis_r127_169b` | 188/1 exit1 | 隔离复跑仍红；ghost 90747 / grid 90734 全窗 |
| `r19vis_r127_43c` | **189/0 exit0** | 稳定后正常：ghost `(364,155)-(432,233)` 68×78、grid `(369,165)-(437,243)` 68×78、x 差 5；body 46×57 count1242、shell empty |

## 3. R139 wide flake：新根因与独立重评分（[P]/[H]）

### 3.1 本轮 fresh 结果与证据

- 官方 `R139HealthOverlayProbe`：`r19vis_r139_43` **160/0**（33.3 s）；矩阵 `r19vis_r139_169` **160/0**（52.8 s）；隔离 fresh 重复 `r19vis_139w_1` **158/2 exit1**（51.8 s）；`r19vis_139w_2` **160/0**（50.8 s）。合计本轮 fresh wide **2/3 绿、1/3 红**，同一 HEAD/seed/en/1280×720/隔离 profile。因此本轮不能说稳定绿。
- `r19vis_139w_1` 两条原文：`R139 FAIL C PIXELS row3->4: ... ProjectileLayerRow_4 (eff 455) detail=overlap=975 labelVisibleOnCover=578 hiddenByCover=397 strengthRatio=0.511`；`R139 FAIL C PIXELS row4->5: ... ProjectileLayerRow_5 (eff 555) detail=overlap=974 labelVisibleOnCover=576 hiddenByCover=398 strengthRatio=0.563`。结构/z/seam/字体等其余 158 条全 PASS，只有整窗像素遮挡 oracle 的比率越 `<=0.42` 门槛。
- 日志 `runs/r19vis_139w_1/run.log` 亦可复现 `R139 SUMMARY ... pass=158 fail=2 ... resolution=(1280, 720)`；`r19vis_r139_169` 为 160/0。lead 要求收敛后已停后续 stress（未完成的 `r19vis_139w_3` 目录不计）。

### 3.2 新方法：把 oracle 脏 ROI 找出来，再做独立重评分

官方探针的像素法在 `src/Dev/R139HealthOverlayProbe.Sections.cs:422-483`：依次截 base/cover/label/both，整张 1280×720 RGBA 逐像素判 `coverPaints`/`labelPaints`/`overlap`，以 `bothDeltaSum/labelDeltaSum` 比 `strengthRatio`；阈值 Above≥.48、Below≤.42。截图入口 `R139HealthOverlayProbe.cs:272-282`。`PixelOcclusionAsync` 开头（Sections:578-584）写 `MenuSettings.ShowPerformanceStats=false` 并日志 `PERF stats visible=False source=r141-probe-pixel-isolation`。

**但实际存档的像素隔离截图仍带最左下角动态 `FPS:<n> / TPS:<n>` 文字**（`PerformanceStatsView.cs:159-170` 是它绘制）。例：`runs/r18vis_139_169/r18vis_139_169_r141_below_next_row_projectile_4_to_5_base.png` 可见 `FPS:10 TPS:0`；`runs/r18mech_r139_169b/..._base.png` 可见 `FPS:9 TPS:0`。所以每次顺序截图时 FPS 数字变化被 whole-screen diff 误当 cover/label 的变化。

**独立重评分脚本** `work/r19vis/reoracle_r139.py`（本席新写，只读 PNG；不调用探针的内部统计，也不改 product）：读每个 tag 的 23 个 `*_pixel_stats.tsv` 名字，逐一读四张原 PNG 重算同样的 RGBA delta>2、overlap/visible/ratio，仅额外屏蔽左下动态区 `x<200, y>=600`（FPS/TPS 在 x≈8–90、y≈648–680；健康标签在 x≈430–710，不会碰到）。结果：

| Width-1280 tag | 原 C-pixel 23 例 | 屏蔽 FPS ROI 后 23 例 | 说明 |
| --- | ---: | ---: | --- |
| `r17vis_r139_169`（旧红） | 20/23 | **23/23** | row0→1 .555、row3→4 .511、row4→5 .430 均回绿 |
| `r17vis_r139_169b`（旧绿） | 23/23 | **23/23** | — |
| `r18vis_139_169`（旧绿） | 23/23 | **23/23** | — |
| `r18mech_r139_169b`（旧红） | 20/23 | **23/23** | own pea .349、row0→1 .646、row4→5 .563 均回绿 |
| `r19vis_r139_169`（本轮矩阵绿） | 23/23 | **23/23** | — |
| `r19vis_139w_1`（本轮 fresh 红） | 21/23 | **23/23** | row3→4 .511→masked .079；row4→5 .563→masked .084 |
| `r19vis_139w_2`（本轮 fresh 绿） | 23/23 | **23/23** | — |

**Masked signature**：对 23 个 case 的 (overlap, visible, coverPixels, labelFootprint, maskedRatio) 串联取 SHA256；上述 **全部 7 个 1280×720 run 完全相同** `cb99a7a0c6489eabce72a5648175307636665d9275f29fddbbfcb661a426308a`。例如 row4→5 在所有 run 都是 masked `overlap=485, visible=87, coverPx=1519, labelPx=1299, ratio=.084`。只读的绿色 `r19vis_r139_43` 4:3 masked signature 不同是分辨率缩放所致，23/23 亦全过。

直接差分（[H]）也支持同一结论：绿 `r18vis_139_169` 与红 `r18mech_r139_169b` 的同一 `r141_below_next_row_projectile_4_to_5` 的 base 图只差 **478 px、bbox=(64,648)-(89,667)**，即左下 FPS 文字；两张 label 图只差同区 **288 px**；目标健康标签/cover 的静态像素完全一致。差分图 `work/r19vis/r139_green_red_base_diff.png`，裁切 `work/r19vis/crop_*.png`。

**判定：R139 wide 的失败是旧验证侧像素 oracle 未屏蔽动态性能 HUD 的确定性缺陷，产品目标区渲染多次逐像素完全一致（非新 z 回归）；但官方探针在相同 HEAD 本次 fresh 仍会翻红，故必须如实记录“不是稳定绿”，不能把此探针两个窗的通过写为无条件全绿。** 后续合适修复是探针层屏蔽 FPS/TPS ROI 或在像素阶段真正冻结/隐藏该 overlay，不得改生产层序或阈值。本席只读，未改探针。

## 4. R127 A23 首跑双红的截图夹具根因（[P]）

- 原码 `src/Dev/R127ThreepeaterPreviewEdgeProbe.Parts.cs:177-221`：`ghost=false; grid=false` 后 `CaptureAsync(preview_base_none)`，再依次仅显示 ghost shell/body/one-head/ghost，再 grid、both，均与该 **同一个 base** 做 `DiffBox`；A23 要求 ghost/grid 的整图 diff bbox 只有 68×78 且 x 差 5、alpha-100 count≥ghost 的95%。
- 首跑两窗的失败仅 A23（结果 188 passed / 1 failed）：`runs/r19vis_r127_43/run.log` 中 shell=`empty`、body=46×57 count1242 正常，但 head0/1/2、ghost、grid、both 全是整窗 bbox `(10,0)-(797,592)` 62–63k；wide 同型 90k。前 188 条逻辑（位置、三头、缩放、Tint、层级、preview cache 帧等）全 PASS。
- 目视与日志两两对照：失败 run 的 `..._preview_base_none.png` 与 `..._preview_ghost_body_only.png` 仍是加载前占位 `r127_preview_r19vis_r127_43's House`、无 HUD/seed bank；而 `..._preview_ghost_only.png` 已出现完整顶部 seed bank（999999 等）与 `Level 3-3`。所以 base 在早期占位帧，后续 shot 在完成加载后的完整 HUD/Board 帧，差分自然遍布全窗。成功 `43c` 的 base 也是早期占位帧，但其后每张都在同一个早期状态，故 bbox 正常 68×78；说明这是加载状态随时间变化的**截图竞态**，不是预览几何/draw order 变化。
- 隔离重跑 43b/169b 仍 188/1，43c 189/0，已足以在 lead 停跑前证明 R127 也不稳定；本席未继续做原计划的其它 R127 stress，不计。对比 RL18：当时 `r18vis_127_43` 与 `_169` 都 189/0；本轮同 HEAD 再次出现，**不能把 RL18 一次全绿当稳定**。建议探针层等完整加载稳定后再捕获 base（或在同一加载 state 完成全序列），非改产品。

## 5. 新方法（相对前 18 轮）

1. **整个 17-probe×2矩阵 fresh 重跑**，而非引用 RL18 结果；把 R127 A23 的整窗竞态在本轮 4:3 与 16:9 同时留下 fresh 失败与原图。
2. **R139 外部重评分**：对存档像素对做独立 Python RGBA 重算并屏蔽动态 FPS/TPS ROI；不是只重跑/看 summary。跨旧红、旧绿、本轮 fresh 红/绿比较 23 项 masked signature 得完全相同的 SHA256，直接证明目标层序没变；定位到仅 FPS 区的 478 px 差分。
3. **R139 多次隔离重复**：同 HEAD/seed/en/1280×720 下 3 次 fresh wide 2 绿 1 红（160/0、158/2、160/0），把“偶发红”变为本轮可复核的原图/日志。
4. **R127 大图/日志对应**：不只看 188/1 文本，直接看基础/后续截图中的占位 `...House` 与 HUD 切换，证明整窗 bbox 来源；这不是沿用 RL17 的猜测。

## 6. 未验 / 限制（不计 PASS）

- 未运行原版 EN 1.0.0.1051 exe/录像；本轮结论是产品源码/真窗结构和像素，不是原版实机像素比对。
- 主矩阵只 en、HD off、非全屏、seed=20261213、800×600/1280×720；计划中的 R139 新 seed/HD/1920×1080/zh 因 lead 说立即收敛落盘、停 stress，**未做**，不记通过。
- R127 只做了首跑双窗+3 个隔离重跑（43b/169b/43c）；未做进一步竞态复现、未重跑其它旧探针，也未证明“等待加载”修复。
- R139 外部重评分是诊断证据，不是改过官方探针后的 fresh 双窗全绿；官方探针两窗本轮有成功也有失败，保持“不稳定”结论。
- 未重扫全部历史 W1–W3 动画/阴影/贴图/音频/互动，亦未完成全50关自然通关/高倍速/奖赏E2E；不把本报告当发布 DoD 全量通过。其它两席 RL19 报告与总发布判定由 lead 汇总。

## 7. 证据索引（相对 `D:/all/项目/DSH工作区`，另注明除外）

- 受审仓：`D:/all/项目/PVZGodotZP` HEAD `3d1f5603bb903f20c0775ea1eaa6a4e773cdcd95`；开工 `work/r19vis/head.txt`、`status-before.txt`（0 B）、`since-r18.txt`；本席唯一交付 `D:/all/项目/PVZGodotZP/docs/INDEPENDENT_REVIEW19_VISUAL_R141.md`。
- 基线：`work/r19vis/{baseline.ps1,build.log,core.log,coordinate.log,levelid.log,capability.log,validate-data.log,selftest-11.log,selftest-intro10.log,save-golden.log}`。
- 矩阵：`work/r19vis/matrix.ps1`、`matrix-results.txt`、`r19vis_*.out`；逐 run `runs/r19vis_<probe>_{43,169}/run.log`（34 目录）。
- R139：`runs/r19vis_r139_43/run.log`、`runs/r19vis_r139_169/run.log`、`runs/r19vis_139w_1/run.log`（158/2）、`runs/r19vis_139w_2/run.log`（160/0）、`runs/r19vis_139w_1/r19vis_139w_1_pixel_stats.tsv`；历史对照 `runs/r18vis_139_169/`、`runs/r18mech_r139_169b/`、`runs/r17vis_r139_169/`、`runs/r17vis_r139_169b/`（原 PNG+TSV）。重评分 `work/r19vis/reoracle_r139.py`；差分/裁切 `work/r19vis/analyze_r139.py`、`analyze_r139_fps_roi.py`、`analyze_r139_crop.py`、`r139_green_red_base_diff.png`、`crop_r18vis_139_169_label.png`、`crop_r18mech_r139_169b_label.png`。
- R127：`runs/r19vis_r127_43/run.log`（188/1）、`runs/r19vis_r127_169/run.log`（188/1）、`runs/r19vis_r127_43b/run.log`（188/1）、`runs/r19vis_r127_169b/run.log`（188/1）、`runs/r19vis_r127_43c/run.log`（189/0）；对照截图 `runs/r19vis_r127_43/r19vis_r127_43_preview_base_none.png`、`..._preview_ghost_body_only.png`、`..._preview_ghost_only.png` 与 `runs/r19vis_r127_43c/r19vis_r127_43c_preview_base_none.png`。
- 源码锚点：`src/Dev/R139HealthOverlayProbe.Sections.cs:422-483,578-584`；`src/Dev/R139HealthOverlayProbe.cs:272-282`；`src/UI/PerformanceStatsView.cs:159-170`；`src/UI/PerformanceDisplay.cs:150-174`；`src/Dev/R127ThreepeaterPreviewEdgeProbe.Parts.cs:177-221`。

## 8. 判定

**PASS — 产品层（本轮视觉/坐标/宽屏已跑范围）未发现新的已坐实 product FAIL；但验证侧两条 RED/不稳定必须保留：R139 16:9 官方像素 oracle 仍会被动态 FPS/TPS 污染（fresh 158/2 可复现，屏蔽 ROI 后 23/23 且 7 个宽屏 run masked signature 同一），R127 A23 首跑双窗因加载期 base 截图竞态 188/1（重跑 188/1、188/1、189/0）。** 两者均不是可改生产 z/阈值的产品回归；禁止把本轮写为“全旧探针稳定全绿”。本席只读，未改 production/test、未 commit，唯一新增本报告。
