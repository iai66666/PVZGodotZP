# Round18 — R8-V3 `R131HitFxLayerProbe` 定性 + 探针 oracle 修复（R141）

> 来源：lead Round18 派工（承接 `docs/INDEPENDENT_REVIEW8_VISUAL_R141.md` §4A 的 R8-V3）。Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（修复代理，成员 `w4-review8-visual`）。
> 受审快照：`HEAD=bc4ddaa`（docs amend round8 visual final）。工作树当时另有并发代理的未提交改动（`src/Actors/ActorSimulation.cs`、`src/Dev/R164BurnReview5Probe.cs`、tests、`docs/*` 等，**不是本席**；按 lead 要求本席未碰 ActorSimulation/surprise）。本席只改 `src/Dev/R131HitFxLayerProbe.cs`，并新增本文件 / 给第 8 轮视觉报告末尾加一行 Round18 链接。**未 commit**。

## 0. 结论

**R8-V3 不是产品 1px hitfx 层问题，是 R131 像素 oracle 的两处错误假设（探针 bug）。** 未改任何 production 代码。修复只改探针的像素分类：

1. `nextOpaque` 旧假设 `noParticle == nextOnly ⇒ next-row zombie 完全覆盖` 不成立：高 alpha 的抗锯齿轮廓边（≈96–97% opacity）也可 8-bit 取整后相等，而明亮的 hit 粒子仍透出 3–4 级；新增第 6 张 `nextPlusParticle`（target 隐藏、hit 层可见、只显示 next-row zombie）直接做覆盖测试，`nextPlusParticle != nextOnly` 的像素归为轮廓混合（nextPartial）。
2. `AboveOwnZombie` 的 80% 可见率把 footprint 只有 1–2 级的 AA 微弱像素也算进分母（1.2× 窗口缩放下边缘像素变多，73.1% <80%）。改为只在本身可见的显著 footprint（`MaxDiff(particleOnly,bg) > 2`）上算 `TargetExclusiveSig*`，阈值仍 ≥80%、且 hidden<visible。

修复后（同 HEAD、同一 seed 20261213）：

| 配置 | 修前 | 修后 |
|---|---:|---:|
| R131 800×600 | 100 pass / **3 fail** exit1 | **103 pass / 0 fail** exit0 |
| R131 1280×720 -Wide | 96 pass / **7 fail** exit1 | **103 pass / 0 fail** exit0 |

**检查总数不变（双窗都是 103；未删任何 check、未放宽 `BelowNextRow`/`AboveOwnZombie` 的 80% 阈值）。** 负向控制仍能把“抬高层到 next row 上方”的错序打红（见 §3）。

## 1. 根因 A：`nextOpaque` 的 `noParticle == nextOnly` 只是覆盖 proxy，边缘半透明像素被误判

旧日志（`runs/r8vis_131hitfx_43/run.log`、`…_169/run.log`）的失败像素来自 before 捕获（`c0..c4`）。本席以新捕获 `c5_nextPlusParticle_targetHidden` 做独立覆盖测试；同一 seed 下旧/新捕获的 c0..c4 数值一致。

**800×600、row0_pea_manual、像素 (296,139)** 的原始 RGBA（修后 `r18_131_43` 的捕获，与修前 `r8vis_131hitfx_43` 相同）：

| capture | pixel RGBA | 说明 |
|---|---|---|
| `c3_bg` | (36, 212, 25, 255) | 无僵尸无粒子 |
| `c4_particleOnly` | (24, 127, 14, 255) | hit 粒子在背景上的 footprint = G −85 |
| `c2b_nextOnly` | (7, 14, 6, 255) | next-row zombie 单独覆盖背景 |
| `c1_noParticle` | (7, 14, 6, 255) | = nextOnly，旧 oracle 据此判“完全不透明” |
| `c0_both` | (6, 11, 5, 255) | 与 noParticle 的差 = G −3 |
| **`c5_nextPlusParticle`**（target 隐藏、粒子层可见） | **(6, 11, 5, 255)** | **≠ nextOnly，且 = both；同样漏 3 级** |

- 该像素的 next-row zombie 不是不透明：粒子在背景上是 G −85，隔着 next zombie 仍漏 G −3 ⇒ `(1−alpha)≈3/85≈3.5%`，alpha≈0.965。它是轮廓边上抗锯齿的 96–97% 覆盖像素（邻域 `nextOnly` 的 G 为 13/24/14/20/28，是渐变边而不是不透明内部）。旧假设把 target 在 3.5% 透明下的取整贡献当成了 0。
- 4:3 的失败像素：`row0 (296,139)`、`row3 (296,394)`、`row4 (296,479)`；`both−noParticle` 最大差分别是 3/4/3，均 `c5 != nextOnly`。4:3 的 row1/2 没有这种“proxy 通过但实际半透明”的像素（旧 29/0、30/0）。
- 16:9 的 row0..4 各 1 个：`x=515`，row0 `y=167`、row1 `y=269`；它们使旧 `nextOpaqueOverlap=40 nextOpaqueVisible=1`（每行）。
- 这解释 `nextOpaqueVisible=1` 为什么每行**恰好 1 个**且是 3–4 级小差，而不是整片粒子盖住 next-row zombie：层序 `row*10+2 < (row+1)*10+1` 正确（探针 T 的 z 检查全 PASS，未改）。

### 探针修复

- `RunHitExperimentAsync` 在 `particleOnly` 之后、恢复 target 前新增一张 `c5_nextPlusParticle_targetHidden`：target 隐藏，hit 层保持可见，next visible；`nextActor.Visible=true; await Frames(1); Capture…`。
- `Classify(..., Image? nextPlusParticle = null)`：`nextOpaque` 现在要求 `targetPaints && !AnyDiff(dn,dno) && !AnyDiff(dnp,dno)`；之前 proxy 通过但 coverage 失败的像素落入 `nextPartial`，新字段 `NextOpaqueReclassifiedByCoverage` 计数并 `R131 LOG COVERAGE …` 打出来。
- `NextRowBreakdown`（NEGATIVE CONTROL 用）同样传入 `nextPlusParticle`，使用相同的 fully-covered 分类，避免负向控制与正向标准不一致。
- `c0..c4` 的旧字段仍保留（`nextOpaque*` 用新定义；旧 `TargetExclusive*` 原样）；`pixel_stats.tsv` 增 4 列（`targetExclusiveSig*`、`nextOpaqueReclassifiedByCoverage`），旧列名不变。

### 修复后数值（来自 `runs/r18_131_{43,169}/run.log`）

| 配置/row | before `nextOpaque`（overlap/visible） | after `nextOpaque` | after `reclassified` |
|---|---:|---:|---:|
| 43 row0 | 31 / 1 | **30 / 0** | 1 |
| 43 row1 | 29 / 0 | 29 / 0 | 0 |
| 43 row2 | 30 / 0 | 30 / 0 | 0 |
| 43 row3 | 31 / 1 | **30 / 0** | 1 |
| 43 row4 | 31 / 1 | **30 / 0** | 1 |
| 169 row0..4 | 40 / 1（每行） | **39 / 0**（每行） | 1（每行） |

`BelowNextRow` 原式未改：`NextOpaqueOverlap>0 && NextOpaqueVisible==0 && NextOpaqueHidden==NextOpaqueOverlap && NextVisible==NextPartialVisible && NextHidden==NextOpaqueHidden+NextPartialHidden`；重分类后 43 row0 为 opaque 30/0/30、partial 63/17/46，`NextVisible=17=NextPartialVisible`，满足。

## 2. 根因 B：`AboveOwnZombie` 的 80% 分母含 1–2 级 AA 微弱 footprint

修前 16:9 row5 `PUFF` / `SCAREDY_PUFF` 两条：`targetExclusiveOverlap=67 targetExclusiveVisible=49 targetExclusiveHidden=18` = 73.1% <80% → FAIL。修前 4:3 同一检查 `39/36` = 92.3% → PASS（所以只在 16:9 爆）。

- 隐藏的 18 个像素是**极弱 footprint**：如 16:9 (519,672)：`bg (1,234,83)` → `particleOnly (4,232,85)`，footprint=`MaxDiff=3`；`both (209,229,171)` vs `noParticle (210,230,171)` 仅差 1（原判据 `>1` 才算 visible）。这种像素无法证明 draw order，把它算进 80% 分母使 1.2× 窗口缩放（更多抗锯齿边缘）时比值由 92.3% 掉到 73.1%。
- 修复：`Classify` 新增 `TargetExclusiveSigOverlap/Visible/Hidden`，只对 `MaxDiff(particleOnly,bg) > 2` 的显著 footprint 计数（阈值与 next-row 分支的 >2 一致）；`AboveOwnZombie` 改为 `SigOverlap>0 && SigVisible>0 && SigVisible*5 >= SigOverlap*4 && SigHidden<SigVisible`。**80% 与 `Hidden<Visible` 没放宽**。
- 修复后：16:9 row5 PUFF / SCAREDY_PUFF 各 **sig 47 / visible 46 = 97.9%**，sigHidden=1（footprint 3、后僵尸差 1）；4:3 各 **30/30 = 100%**。16:9 row5 FIRE_PEA（FireballImpact）sig 1317/1313 = 99.7% 仍 PASS（旧 all 1335/1317=98.7%）。
- 43/169 的 row0..4 `Sig` 亦满足 ≥80%（例如 43 row0 98/97=99.0%；169 row0 140/137=97.9%；169 row2 187/184=98.4%）。

## 3. 仍有牙齿：负向控制（未改断言）

`RunHitExperimentAsync` 的 NEGATIVE CONTROL 把本 row hit 层 Z 抬到 next-row zombie 上方再捕获：

- 4:3 row0：`NEGCTRL row0_pea_manual raised row0 layer Z 2 -> 22 … opaqueNextOverlap=30 opaqueVisible=29 partial=63 partialVisible=59` → PASS（96.7% >80%）；
- 16:9 row0：`opaqueNextOverlap=39 opaqueVisible=36 …` → PASS（92.3% >80%）；
- 说明新分类没有把 oracle 变成永真：真抬高层后，opaque 仍可见且翻转。`T` 拓扑 z 检查、`R131 SUMMARY` 的 103 条检查全部保留。

## 4. 改动文件（仅这些）

- `src/Dev/R131HitFxLayerProbe.cs`（+72/−17）：HitStats 新字段、Classify 的 coverage 条件与 sig 统计、AboveOwnZombie 用 sig、NextRowBreakdown 透传、`c5_nextPlusParticle_targetHidden` 捕获、StatFields/TSV 新列。**无 production 改动**。
- 本文件 `docs/ROUND18_R131_HITFX_ORACLE_R141.md`。
- `docs/INDEPENDENT_REVIEW8_VISUAL_R141.md` 末尾追加一行 Round18 指引（不改原 FAIL 记录，保留当时事实）。
- 未动 `src/Actors/ActorSimulation.cs`、`R164BurnReview5Probe.cs`、tests 或任何 surprise 相关（并发代理文件按 lead 要求避开）。

## 5. 验证（本席新跑）

| check | 结果 | 日志 |
|---|---|---|
| `dotnet build PVZGodotZP.csproj --nologo -v q` | exit0，**0 errors**，108 warnings（既有） | `D:/all/项目/DSH工作区/work/r18-build.log` |
| R131HitFxLayerProbe 800×600 | **103 pass / 0 fail** exit0（修前 100/3） | `runs/r18_131_43/run.log`；修前 `runs/r8vis_131hitfx_43/run.log` |
| R131HitFxLayerProbe 1280×720 -Wide | **103 pass / 0 fail** exit0（修前 96/7） | `runs/r18_131_169/run.log`；修前 `runs/r8vis_131hitfx_169/run.log` |
| Core `dotnet test tests/PVZGodotZP.Core.Tests/… --nologo -v q` | **1863 passed / 0 failed / 0 skipped** exit0（含并发代理新增 tests） | `work/r18-core.log` |
| CoordinateGate.ps1 | PASS 189 files | `work/r18-coordinate-gate.log` |
| LevelIdGate.ps1 | PASS 170 files | `work/r18-levelid-gate.log` |
| 1-1 selftest headless（隔离 APPDATA） | **passes=239 failures=0** exit0 | `work/r18-selftest.log` |

命令：`pwsh work/r142-chooser-rerun.ps1 -Tag r18_131_43 -Locale en -Resolution 800x600 -Scene res://src/Dev/R131HitFxLayerProbe.tscn -TimeoutSec 300 -NoBuild`；169 同但 `-Resolution 1280x720 -Wide`。selftest 的环境：`APPDATA=work/r18-selftest/appdata`，headless godot `--scene=res://src/Scenes/LevelScene.tscn --level=1-1 --selftest --mute`。

## 6. 未验 / 限制

- 只跑了 R131 默认 seed 20261213、en、HD off；未跑其它 seed/CN/HD/1920×1080。修复只影响探针分类，不改产品；无新机制要证。
- 同 HEAD 工作树含并发代理未提交改动（ActorSimulation 等）；`dotnet build`/Core/selftest 是在该工作树状态上运行（build 0 error / Core 1863/0 / selftest 239/0）。本席的 R131 改动自身不依赖这些文件；我未对其改动作背书。
- 该定性依据的是保存的 PNG 捕获（c0..c5）与逐像素 RGBA 数值，没有原版实机录像；结论为“探针 oracle 误判 AA 半透明边”，非产品层序回归。

## 7. 证据索引

- 修前失败：`runs/r8vis_131hitfx_43/run.log`（100/3）、`runs/r8vis_131hitfx_169/run.log`（96/7）及同目录 PNG c0..c4。
- 修后：`runs/r18_131_43/run.log`、`runs/r18_131_169/run.log`（各 103/0，exit0），同目录 PNG 含新增 `*_c5_nextPlusParticle_targetHidden.png`；`R131 LOG COVERAGE` 行 43=3 行/169=5 行（每行 reclassified=1）。
- 像素诊断脚本：`work/r8vis/analyze_r131_pixels.py`、`analyze_r131_pixels2.py`、`px_c5.py`、`sim_criteria.py`、`px_row5.py`。
- 检查码：`src/Dev/R131HitFxLayerProbe.cs`（Classify/AboveOwnZombie/BelowNextRow/NextRowBreakdown/RunHitExperimentAsync）。
