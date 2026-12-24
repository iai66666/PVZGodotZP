# W4 独立验证 #20 — 视觉 / 坐标 / 宽屏派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（fresh 第二十轮视觉/坐标/宽屏，成员 `w4-review20-visual`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照 **HEAD=`a2334dcca9a568d266c22133f40ecee6c153935b`**（短 `a2334dc`，父 `6ab5658`，提交标题 Round43 清四项验证债）。开工 `git status --porcelain=v1` 为空。
> 只读边界：未改 production/test、未 commit；本席主仓唯一新增为本文件 `docs/INDEPENDENT_REVIEW20_VISUAL_R141.md`。脚本、日志、重评分结果只写入 `D:/all/项目/DSH工作区/work/r20vis/` 与 `runs/r20v_*`。落盘时看到另一席的 `docs/INDEPENDENT_REVIEW20_MECHANISM_R141.md`，非本席写入。
> 记号：`[S]`=原版/来源研究源码对照（沿用 `work/pvz_research/_src/PvZ-Portable/src`，未新反编译）；`[D]`=主仓静态对照；`[P]`=本席 fresh 真窗实跑/隔离；`[H]`=历史截图/日志重分析。

## 0. 结论（先给 lead）

**产品层：PASS（本席本轮实际已跑范围）；未发现新的、可坐实的 product FAIL。Round43 四项验证债的指定目标复跑全通过。**

1. **快照是 probe-only。** `6ab5658..a2334dc` 共 7 文件（+126/−3）：2 份 docs + 5 个 `src/Dev` 探针；`src` production/tests 无改动。开工 `status-before.txt` 0 字节。
2. **fresh 基线全绿（本轮实跑）：** build exit0；Core **1881 passed / 0 failed / 0 skipped**；CoordinateGate **PASS 190 files**；LevelIdGate **PASS 171 files**；capability current；validate `levels=50 … crossIssues=0`；1-1 selftest **239/0**；save-golden **30/0**（exit0）。
3. **四项债务 fresh 双窗全绿，均为新 tag/独立 APPDATA+profile/TEMP：**
   - R151：**60/0 ×2**；关键 `TUNNELING->RISING` `z=411 actorZ=410`、位置 `(69.5,508)`。
   - R119 zh-Hans：**61/0（800×600）**、**80/0（1280×720 -Wide）**；三次 `R119 DAVE advanced lines=5 phase=Battle battle=True`；宽屏各区 neutral nearWhite=0。
   - R127：**189/0 ×2**；两处 settle 均 `frames=4 stable=3`；额外重复 4 个（每窗再 2 个）继续 **189/0**，合计本席完成的 6/6 全绿。之后按 lead「立即落盘、不再扩跑」停止余下 stress，只计已完成项。
   - R139：**160/0 ×2**；宽屏 `row4→5 overlap=485 visible=87 hidden=398 coverPixels=1519 footprint=1299 strengthRatio=.084`，不再翻红；本席独立 Python 从 4 张原 PNG 重算 23/23 PASS，masked signature `cb99a7a0c6489eabce72a5648175307636665d9275f29fddbbfcb661a426308a` 与 RL19 的 7 个宽屏 run 完全一致。
4. **非阻断观察 OBS-20-V01（验证侧残余，不是 product FAIL）：** R43 的 `x<200 && y>=600` mask 在 1280×720 宽屏有效且未吞真实对象；但 800×600 的 `y>=600` 为空，4:3 oracle 仍读动态 FPS/TPS。归档 4:3 run `r19vis_r139_43` 的 `r141_above_own_zombie_row0` TSV `overlap=1442, ratio=.801`，只屏蔽紧贴 FPS 数字的 ROI（x45..105,y535..562）后为 `overlap=1297, ratio=.809`；说明 4:3 结果仍受该动态层影响（145 个 overlap 像素），只是本次/归档都未越阈值。fresh 4:3 该例已是 1297/.809 且 160/0。故可称「宽屏 FPS 污染已修，fresh 双窗全绿」，不能称「所有分辨率的 pixel oracle 已彻底隔离 FPS」。未改 probe/阈值。
5. **收敛边界：** lead 中途要求立即落盘，故本轮**未跑**前 19 轮那套 17×2 全视觉矩阵，只跑了 4 个被修 probe 的双窗 + 基线 + 少量 R127 重复；也未做 R139 的 zh/HD/1920×1080/换 seed、R119 的 en、全 50 关 E2E、原版 exe 或人耳。不得把本报告当全量发布 DoD 通过。

## 1. 本轮实跑基线（[P]，本席自己跑）

驱动 `work/r20vis/baseline.ps1`（隔离 `work/r20vis/isolate/`，`PVZ_EN_DIR`/`PVZ_CN_DIR`/`PVZ_STARTUP_ASSET_ROOT` 指向既有本地资产）；原始日志相对 `D:/all/项目/DSH工作区/`。

| 项 | 实测 | 证据 |
| --- | --- | --- |
| git | HEAD `a2334dcca9a568d266c22133f40ecee6c153935b`；`status-before` 空；`6ab5658..HEAD` 2 docs + 5 Dev files（+126/−3） | `work/r20vis/{head.txt,status-before.txt,since-r19.txt,code-diff-stat.txt}` |
| `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` | exit0 | `work/r20vis/{build.log,exit.txt}` |
| `dotnet test tests/PVZGodotZP.Core.Tests/PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo` | exit0；**1881 passed / 0 failed / 0 skipped** | `work/r20vis/{core.log,exit.txt}` |
| CoordinateGate / LevelIdGate | exit0；**PASS 190 files / PASS 171 files** | `work/r20vis/{coordinate.log,levelid.log,exit.txt}` |
| `CapabilityReport --check` | exit0；capability report is current | `work/r20vis/{capability.log,exit.txt}` |
| headless `--validate-data` | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `work/r20vis/validate-data.log` |
| `LevelScene.tscn --level=1-1 --selftest --mute` | exit0；`LEVEL SELFTEST done passes=239 failures=0` | `work/r20vis/selftest-11.log` |
| `run-save-golden.ps1` | exit0；`GOLDEN SAVE SUMMARY pass=30 fail=0` | `work/r20vis/save-golden.log` |

## 2. Round43 四项指定修复的源码 / probe 对照与 fresh 复核

### 2.1 R151：`digger_rise` 旧 z 期望 → actor z+1（PASS）

- `[D]` `src/Dev/R151SplitStarDiggerProbe.cs:421-422`：条件改为 `riseNode.ZIndex == ActorRenderOrderRules.ZombieEffectZ(dz)` **且** `riseNode.ZIndex == dn.ZIndex + 1`，不再用旧的 `RowBandZ.Particle(4)=470`。这是新增了 actor-relative 的独立约束，不是只删旧断言。
- `[S]` 源依据仍是 `Lawn/Zombie.cpp:2733,2776` 的 `mRenderOrder + 1`（前轮已对照）；row4 actor z=410，故 411。
- `[P]` `r20v_r151_43` / `r20v_r151_169` 均 exit0、**60/0**；两窗 log 均 `rise=69.5,508 z=411 expected=(69.5,508) actorZ=410`。位置、隧道隐藏、死亡/移除清理等 59 条没有退化。见 `runs/r20v_r151_{43,169}/run.log`。

### 2.2 R119：3-1 Dave 首次 `first-501` + 按 shift 重 seek + 中性占位白判定（PASS，zh-Hans 双窗）

- `[D]` `src/Dev/R119PreviewHintProbe.cs:152-159` 在 `Phase=Intro && DaveDialogueActive` 调 `rt.AdvanceDaveDialogue()`；`:311-325` 在 `EffectiveCutsceneTick<2600/3500` 时按 `DaveShiftTicks` 重 seek；`:205-208` 把 `nearWhite` 收紧为中性白 `cmin>=235 && max-min<=10 && B>=232`，原有 `nearWhite==0`、颜色阈值与 `stats.n>100` 均未放宽（`:245` 保留）。
- `[P]` 隔离真窗 zh-Hans：`r20v_r119_43` **61/0**、`r20v_r119_169` **80/0**，各 exit0。日志三次 `R119 DAVE advanced lines=5 phase=Battle battle=True`，说明三个主要用例不再卡在 Intro；宽屏各预览/战斗区段的池水样本全部 PASS。
- `[P]` 宽屏真实像素摘要：intro start 右边 `[801.5,300..821,420]` 3168 px `avg=(26.6,217.6,248.9)`；mid `[-61.966,300..-1.5,420]` 10224 px `avg=(60.5,230.1,249.9)`；end `[-131,300..-1.5,420]` 22176 px `avg=(109.3,228.6,253.4)`；各 `nearWhite=0`。见 `runs/r20v_r119_{43,169}/run.log` 与对应 PNG/observations。
- 范围限制：仅 R119 既有固定 seed/profile、zh-Hans；未跑 en 或 `--sweep=true`，不记其通过。

### 2.3 R127：Battle / selected-packet 两段 settle，清截图竞态（PASS，双窗 + 已完成重复）

- `[D]` 新增 `WaitForSettledViewportAsync`（`src/Dev/R127ThreepeaterPreviewEdgeProbe.cs:276` 起）要求连续 3 帧 RGBA 全等、上限 240 帧；`:93` 在选卡前等 Battle 真正画出，`R127ThreepeaterPreviewEdgeProbe.Parts.cs:112-115` 再开 `LevelScene._Process` 等 selected darkening 落帧后关回；未放宽 A21/A23 的 bbox、alpha、check 数。
- `[P]` 首跑：`r20v_r127_43` **189/0**、`r20v_r127_169` **189/0**；两窗均有 `SETTLE preview_battle frames=4 stable=3` 与 `SETTLE preview_selected_battle frames=4 stable=3`。4:3 `ghost=(364,155)-(432,233) 68×78`、`grid=(369,165)-(437,243) 68×78`、`body 46×57`、`shell=empty`；16:9 `ghost=(597,187)-(679,279) 82×92 count=4084`、`grid=(603,199)-(685,291) 82×92 count=4074`，整窗 HUD 差值不再混进 ghostBox。
- `[P]` 额外重复（已完成、无 FAIL）：`r20v_s127_43_1/169_1/43_2/169_2` 各 **189/0**（本轮完成的 4 个 stress + 首跑 2 = **6/6**，每窗 3/3）；见 `work/r20vis/stress-r127.txt`（无 DONE 行，因 lead 令收敛后 `job_kill` 了余下两轮；未完成目录不计）。
- 结论：R43 的两段 settle 在当前 HEAD 的 6 次完成真窗跑中全部 189/0；不能由这 6 次外推「永久无 flake」，但 RL19 的两条旧竞态在本轮未复现。

### 2.4 R139：宽屏 pixel oracle 屏蔽动态 FPS/TPS ROI（宽屏 PASS；4:3 有 OBS-20-V01）

- `[D]` `src/Dev/R139HealthOverlayProbe.Sections.cs:441-464`：`CoverTestAsync` 的逐像素 RGBA 统计对 `px<200 && py>=600` 直接 `continue`；`CheckAbove>=0.48`、`CheckBelow<=0.42`、`overlap>=40` 和结构/z/seam/字体断言均未改。hit/visible/hidden/coverPixels/footprint/strengthRatio 仍全部计算。4:3 图高 600，mask 为空；这是明确的 scope 限制，不是 4:3 被保护。
- `[P]` fresh 真窗：`r20v_r139_43` **160/0** exit0（31979 ms），`r20v_r139_169` **160/0** exit0（54399 ms）。16:9 掩膜日志 `row4→5 overlap=485 visible=87 hidden=398 coverPixels=1519 footprint=1299 strengthRatio=.084 image=1280x720`；`row3→4` 不再因 FPS 数字被判红；与 RL19 独立重评分记录一致。
- `[P]` **独立重评分（不引用 probe 内部统计）：** `work/r19vis/reoracle_r139.py` 只读 23 个 case 的 4 张未掩膜原 PNG，用 NumPy 重算 `MaxDelta>2`、overlap/visible/cover/footprint/比例并仅屏蔽 `x<200,y>=600`：`SUMMARY r20v_r139_169 rows 23 origPass 23 maskedPass 23`；SIG `cb99a7a0c6489eabce72a5648175307636665d9275f29fddbbfcb661a426308a`，与 RL19 的 7 个宽屏 run（2 红 5 绿）masked signature 逐字节一致（`work/r20vis/reoracle-r139-169.log`）。fresh 4:3 重评分同样 23/23 pass（`reoracle-r139-43.log`）。
- `[P]/[H]` **mask 只命中动态 HUD 墨迹，而非真实图层：** `work/r20vis/analyze_mask.py` 对 fresh 16:9 的 23 个 case 把被 mask 的差异像素做并集/bbox；23/23 命中全部落在 `x64..91,y648..667` 的 FPS 数字 ROI（RL19 归档宽屏为 `x64..95,y648..667`），`outside_ov` 仍保留 311–2500 个真实 overlap 像素；例 `r141_below_next_row_projectile_4_to_5` fresh masked `overlap=485`、unmasked 同口径重算的 outside 部分仍远过阈值。归档 `r19vis_139w_1` 全 23 case 的 mask diff bbox 同样只在此 ROI，没有真实 cover/label 被吞。故宽屏证据不是「把测点遮没换绿」。
- `[H]/[P]` **OBS-20-V01 详细数值：** 归档 4:3 `r19vis_r139_43`（RL19）的 `r141_above_own_zombie_row0` TSV `overlap=1442, ratio=.801`；只屏蔽底左 FPS 数字 ROI `x45..105,y535..562` 后 `overlap=1297, ratio=.809`（差 145 overlap 像素），见 `work/r20vis/obs-43-fps-residual.log`。fresh `r20v_r139_43` 同一行 TSV 已是 1297/.809，说明本次没碰上数字变化，但仍 160/0。归档 4:3 截图底左可见 `FPS:20/TPS:0`；`PerformanceDisplay` 在 Section A 为字型 parity 显式打开 stats，Section C 才关，故所有 4:3 读数必须在「未被 mask」的口径下理解。**这是验证侧 timing 风险（非产品层 FAIL）：当前 dual-window 全绿，不阻塞产品；后续若要彻底清债，可把 mask 的 4:3 动态 FPS ROI 也按实测墨迹 box 屏蔽并重评分，但不得改生产层或阈值。**

## 3. 新 FAIL / 非阻断观察

- **未发现新的、可坐实的 product FAIL。** Round43 只有 Dev probe 改动，fresh 基线全绿；四个被修 probe 双窗全绿（R127 额外 4 个完成重复也全绿）。
- **唯一新观察 OBS-20-V01（非阻断、validation-only）：** 见 §2.4；4:3 R139 oracle 仍读动态 FPS/TPS，是 RL19 已见污染在 R43 mask 之外的残余；当前不翻红，不能写成「全分辨率已隔离」。
- **非产品/非本席：** 同期另一席的 mechanism 报告落盘时在 git status 出现；工作区在落盘本文件前仅有该别的 docs 文件，不是本席写入。无其它生产/测试回归证据。

## 4. 相对 RL19 / Round43 的新方法（即便未找到新 FAIL 也说明）

1. **独立重评分对齐 Round43 掩膜：** 未复用 R43 的自报数值，直接解码 fresh 23×4 PNG 用 NumPy 重算掩膜前后 `overlap/visible/ratio`；得到与 RL19 完全相同的 masked signature，证明新提交没有改变被测物（只改变判定读数）。
2. **掩膜反证（mask provenance）：** 不是只重算总数；把 23 case 被排除像素投影到 bbox，确认 R43 mask 只罩住 FPS 墨迹 `x64..95,y648..667`，没有罩住实际 HealthOverlay/sprite/projectile 的 overlap。同时反查出 4:3 未屏蔽时还混入 145 个动态像素，区分「已修宽屏」与「4:3 仍未隔离」。
3. **R127 多跑并真读 settle 日志：** fresh 首跑双窗 + 4 个额外 stress 完成，读 `SETTLE frames=4 stable=3`、`BBOX_A` 的稳定数值，不只看 189/0 总数。
4. **R151/R119 的修复强度：** 读 diff + source 行号，确认 R151 不只是删旧期望而是加 actor+1 约束；R119 不是放宽 `nearWhite==0`/颜色门槛，而是把 near-white 定义为中性占位白，并保留像素数/均值/三角几何/文字中心原断言；用 fresh 双窗日志三段 Dave advance 和 nearWhite=0 交叉。

## 5. 未验 / 限制（不计 PASS）

- **未跑 17×2 全视觉矩阵**（lead 要求立即落盘、不再扩跑）；未跑 RL19 的其余 13 probes、R164/R131/R134/R141Fog 等本轮未 fresh。表内只对列出的运行负责。
- **R127 stress 不全：** 额外计划 6 个（每窗 3 个），在 lead 指示后被 `job_kill`，实际完成的是 `r20v_s127_{43,169}_{1,2}` 4 个；未完成不计。
- **R139 仅 en、HD off、非全屏、seed=20261213、800×600/1280×720**；未做 R139 zh-Hans/HD/1920×1080/新 seed、R119 en/sweep、R127 zh-Hans/HD/新 seed。
- 未做 4-10 自然 20/30 波 E2E、全 50 关、全角色×植物互动/音频真听、原版 exe/[O] 对照、Core 重复跑在 probe 修改之后（probe-only 后无 production 变化，基线在运行前完成）。
- 未重新检查 RL19 之外的旧 OBS（如 Storm FOG+3 等）是否变化；本报告只覆盖本席已跑范围。

## 6. 证据索引（相对 `D:/all/项目/DSH工作区`，另注明除外）

- 受审仓：`D:/all/项目/PVZGodotZP`，HEAD `a2334dcca9a568d266c22133f40ecee6c153935b`；`work/r20vis/{head.txt,status-before.txt,since-r19.txt,code-diff-stat.txt,exit.txt}`。本席唯一主仓交付：`D:/all/项目/PVZGodotZP/docs/INDEPENDENT_REVIEW20_VISUAL_R141.md`。
- 本轮脚本：`work/r20vis/{baseline.ps1,first4.ps1,stress127.ps1,analyze_mask.py}`；`work/r20vis/matrix.ps1` 虽已备但按 lead 指示未运行，不计结果。
- 基线日志：`work/r20vis/{build.log,core.log,coordinate.log,levelid.log,capability.log,validate-data.log,selftest-11.log,save-golden.log}`。
- fresh 四修复：`work/r20vis/first-run.txt`、`runs/r20v_r151_{43,169}/run.log`、`runs/r20v_r119_{43,169}/run.log`、`runs/r20v_r127_{43,169}/run.log`、`runs/r20v_r139_{43,169}/run.log` 及同目录 PNG/observations。
- R127 重复：`work/r20vis/stress-r127.txt`（仅 4 个完成项，无 DONE）、`runs/r20v_s127_{43,169}_{1,2}/run.log`。
- R139 外部证据：`work/r20vis/reoracle-r139-{169,43}.log`、`mask-r20v-r139-169.log`、`mask-r19vis-139w-1.log`、`obs-43-fps-residual.log`；脚本 `work/r19vis/reoracle_r139.py`（既有，只读）、`work/r20vis/analyze_mask.py`。
- 源码锚点：`D:/all/项目/PVZGodotZP/src/Dev/R151SplitStarDiggerProbe.cs:421-422`；`.../R119PreviewHintProbe.cs:152-159,311-325,205-208,245`；`.../R127ThreepeaterPreviewEdgeProbe.cs:276`；`.../R127ThreepeaterPreviewEdgeProbe.Parts.cs:93,112-115`；`.../R139HealthOverlayProbe.Sections.cs:441-464,592-595`。

## 7. 判定

**本席第二十轮（视觉/坐标/宽屏）已跑范围：PASS，未发现新的 product FAIL；Round43 的 R151/R119/R127/R139 指定目标全部 fresh 通过（R139 宽屏专项 23/23 独立重评分对齐旧签名）。保留 1 条非阻断 validation-only OBS-20-V01：R139 4:3 oracle 仍受动态 FPS/TPS 影响但未翻红。未跑全矩阵，不签全量发布 PASS。**
