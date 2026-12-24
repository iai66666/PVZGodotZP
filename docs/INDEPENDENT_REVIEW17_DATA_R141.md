# W4 独立验证 #17 — 完整性 / 数据 / 交互 / 预览派（R141）

> 代理：w4-review17-data（fresh 第十七轮，只读）。未改 production/test、未 commit；主仓唯一新增为本报告 `docs/INDEPENDENT_REVIEW17_DATA_R141.md`。开工/收尾（写报告前）`git status --porcelain` 为空。
> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`。受审快照 `D:\all\项目\PVZGodotZP`，`HEAD=4d668ace80781c83677885cae498decd4d299817`（4d668ac；Round36–38）。
> 环境：en、非全屏、HD off、默认 seed=20261213；800×600 与 1280×720 `-Wide`（visible 1066×600）；runner/probe 均 `--mute`，不作音频结论；未运行原版 exe、未新做 [O]。

## 0. 结论（先给 lead）

**本席已测范围：PASS（无确定性新 product FAIL；R16-D01/R16-D02 关闭），但全量发布不能签“全量 PASS”。**

- fresh 基线全绿：build 0 errors，Core **1881 passed / 0 failed / 0 skipped**，validate `levels=50 … crossIssues=0`，1-1 selftest **239/0**，golden **30 pass / 0 fail**（2-5 KNOWN-REJECT），capability current，CoordinateGate PASS 190 files，LevelIdGate PASS 171 files。
- **R16-D01 已关闭**：独立 work-only `R17DataAuditProbe` 双窗实测真实 1-5 conveyor `EXPLODE_O_NUT` 命中后 Powie `z=591/eff=591/ZAsRelative=false/parent=EntityLayer`，不再 eff50；官方 fresh R164 也 88/0 ×2。
- **R16-D02 已关闭**：RL16 指出的旧探针旧 z 期望已全部按源同步并在本席 fresh 双窗通过：R164 88/0、R131 103/0、R134 101/0、R141Fog 67/0、PlantsR24 169/0、PuffFume60 49/0、NightPlantsBR54 42/0、ScaredySpore61 34/0、R120 50/0、R107 `--case=all` 34/0（均各窗）。
- **Round36–38 数据/交互面修复独立成立**：4-1 真实层栈 `HighestBoard590 < TOP591 < preview592 < fog593 < TopUi594`；自然跑动小推车命中真实受伤 DYING lead Dancer：body213/eff218，Puff215/eff220、cloud214/eff219、killsDelta1/removed=True。R38 FadeOut 由独立 fresh Core+PuffFume60 覆盖。详见 §2。
- **数据/预览全绿**：data 与 RL16 快照零差异；独立复算 identity/wave/chooser/reward/capacity/4-5/4-10 0 issue（7 条 allowedZombies 旧账仍在，不是 PASS）；fresh **80 个预览进程 exit0、80 PNG、39 个街景（2-5 正确无）、双窗行 0 diff、与 RL16 0 diff**。
- **必须保留的探针级保留项 R17-D01（非 product FAIL，未能稳定复现）**：官方 R139HealthOverlayProbe 16:9 首次在矩阵批跑中 **159/1、exit1**（`runs/r17data_139_169/run.log:443`，row0->row1 真实 PEA 像素遮挡 `strengthRatio=0.836 > 0.42`）；紧接着隔离新 tag `r17data_139_169b` 重跑 **160/0 exit0**，4:3 同批 160/0，结构层断言两次都过。未能确定性复现，倾向并发/截图稳定性的探针问题，不可算产品 FAIL；但也**不能声称旧探针矩阵“一次跑全绿”**，需 lead 知悉这一 flake 风险。
- **全量未证仍多**（§5）：只路由 1-1..4-10（40/50，5-x 仍 legacy）；4-10 自然 20 波完整通关/领奖→5-1 E2E、30/20 波各长跑未做；完整新植物×旧全互动矩阵、全角色动态粒子/动画/音频、多 seed/HD/zh/fullscreen/高倍速、同屏真实录制等未做。本报告不把「本席已测范围 PASS」写成「三席全量通过/可发布」。

## 1. Fresh 门禁（本席实跑，HEAD 4d668ac）

| 项 | 实测 | 证据（相对 D:/all/项目/DSH工作区） |
| --- | --- | --- |
| git | HEAD=`4d668ace80781c83677885cae498decd4d299817`；开工/写报告前 porcelain 空 | `work/r17data/head.txt`、`status-now.txt`（0 字节） |
| build | exit0，0 warnings / 0 errors | `work/r17data/build.log`、`build-exit.txt` |
| Core 全量 `--no-build` | exit0，**1881 passed / 0 failed / 0 skipped**，14 s | `work/r17data/core.log`、`core-exit.txt` |
| 隔离 headless `--validate-data` | exit0，`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 … cards=50 crossIssues=0` | `work/r17data/validate-data.log`、`validate-exit.txt` |
| 隔离 1-1 `--selftest --mute` | exit0，`passes=239 failures=0` | `work/r17data/selftest.log`、`selftest-exit.txt` |
| `--fixed-fps 60 --golden-saves` | exit0，`GOLDEN SAVE SUMMARY pass=30 fail=0`；`2-5-whack-loot-r55 rejected=true` 仍 KNOWN-REJECT | `work/r17data/save-golden.log:1704-1705` |
| CapabilityReport `-- --check` | exit0，`capability report is current` | `work/r17data/capability.log` |
| CoordinateGate / LevelIdGate | exit0，PASS **190 files** / PASS **171 files** | `work/r17data/coordinate-gate.log`、`levelid-gate.log` |

基线脚本 `work/r17data/gates.ps1`；隔离 APPDATA/LOCALAPPDATA/TEMP。主仓仅构建产物变化（ignored）；写报告前无 tracked/untracked 改动。

## 2. Round36–38 修复的独立核验（本席 [P]/[W]）

独立探针是 RL16 的 `R16DataAuditProbe` 拷到 **全新 HEAD work-only copy** `work/r17data/repo`（`git archive HEAD`+assets/.godot），重新编译后改名 `R17DataAuditProbe`。除重跑原16条，另新增本轮两个新角度：S6 真 4-1 seam 层栈、S7 真正自然跑动 mower 撞**真实 ApplyDamage 进入 Dying** 的 lead Dancer（不是手动设 Phase）。所有 run 用 `work/r17data/r17data-copy-runner.ps1` 隔离新 profile、`--mute`、真 Windows 窗。

| run | 800×600 | 1280×720 -Wide | 结论 |
| --- | ---: | ---: | --- |
| `r17data_probe2_43` / `_169`（扩展后最终，21 checks） | **21 PASS / 0 FAIL**, exit0 | **21 PASS / 0 FAIL**, exit0 | PASS；双窗 check 值同 |
| 较早同 HEAD 未扩展 `r17data_probe43` / `_169` | 16/0 | 16/0 | 原 S1–S5 复核 PASS |

关键实测（`runs/r17data_probe2_{43,169}/run.log`）：

- **S1 数据面 TOP/legacy 路径**：`PlantingParticles`/pool/trail/sodRoll/sodParticles 有效 **591**；真 `P_03` CherryBomb Powie `z591/eff591/rel=False`，对照 row2 P_01 eff205；真 `P_26` lantern_shine `z591/eff591/rel=False`；4-5 mallet eff591 > 6 行罐最高 eff502；house actor eff210 > row2 plant205 < ordinary215，door rel299/eff304 > row2 highest290、row3 grave302 < row3 plant305。
- **S5 / R16-D01 关闭**：真实 1-5 Battle conveyor `AddCard("EXPLODE_O_NUT")`→select slot1→`TryPlantSelected(1,2)`→真 explosive nut x120/r2；spawn Z_01@520 后 **174 tick** 命中、nuts归0、真 `ParticleEffect_powie` parent=EntityLayer、**rel=591/eff=591/ZAsRelative=false**；行2僵尸 eff215、HighestBoard590。旧值 rel45/eff50 已不复现；`ExplosionFx.cs:25` 默认源 TOP400000→`:38-39` PCZ+root-level。
- **S6 / R16-V02 seam（本轮新角度）**：4-1 实 scene `StageHasFog=True, FogLayer.Visible=True, FogOpacityAt(6,0)=200`；实际 `TopParticle(eff591) < PlantPreviewLayer(eff592) < FogLayer(eff593) < TopUi594`，root entityRoot eff5、previewIdx4 < fogIdx5 < entityRootIdx8，HighestBoard590。真节点数值，不是只看常量。双窗同。
- **S7 / R16-M02（本轮新角度、自然可达）**：1-3 row2；真 Z_01 在 x70 触发 running mower（guard451, kills1, mowerX=-19.996）；在 `min(720,mowerX+160)=140.004` spawn **真 lead Z_09**，先 `ActorSimulation.ApplyDamage(5000,Normal,Bridge)`→`dmg=True, IsAlive=False, Phase=Dying, RemoveRequested=False, bodyRel=213/eff218`；mower 实际接触后 `killsDelta=1, RemoveRequested=True, Phase=Dead, guard56`，真实 Puff **rel215/eff220**、mower_cloud **rel214/eff219**，满足 Puff>cloud=arm214/eff219>Dancer body213/eff218；普通槽仍12/11（`Mowers.cs` 按 snapshot.IsDancer 分流，Z_09 Definition.Dancer 非空、Z_10 为 null）。
- **R38 FadeOut 生命周期**：读 `src/Actors/ParticleEffects.cs:331-336,478-494,932-973` 对比 [S] `PvzpLib/PvzpParticle.cpp:1175-1231`：CrossFade 即使源 0 粒仍为每个源 emitter 建 FadeOut target（systemDuration=50）；端口新增 `_crossFadeHoldTicks` 按 live emitter 取 max、Step 递减、仅 hold归0且无alive才Finished。fresh Core 新增事实 + 官方 `PuffFumeR60Probe` 双窗 **49/0**（包含 projectile trail death 后 active>=1 及55tick清理）支持。本席未逐 tick 重测全粒子视觉，详见未证。

## 3. 数据 / golden / 预览 fresh 结果

- **差异面**：`git diff --name-only dc5efa5..HEAD -- src/Data tests/fixtures/saves tools/save_golden` **空**（`work/r17data/data-diff-since-RL16.txt` 0 字节）。本轮是 production/presentation/particles/probe 修复，无数据/金标 fixture 改动；golden 30/0 是实跑不是沿用。
- **独立脚本** `work/r17data/r17data-audit.mjs`（RL16 audit 为底，仅替换快照/输出/预览前缀；读当前 50 JSON）+ 两个输出 `work/r17data/audit43-console.log`、`audit169-console.log`，两窗同：
  - `TABLE defs=33 allowed=33 waves=50 levels=50 plants=49 zombies=33`。`IDENTITY issues=0 schema={v2:9,v3:41,other:0} caps={true:40,false:1,none:9} routed=40 nextBad=0 rewardBad=0`。
  - `WAVE_COUNT_DIFFS 0`；`W4_BUDGET_DIFFS 0 wavesChecked=160`；`W4_CHOOSER_DIFFS 0`；`STREET_CAPACITY issues=0`；`W4_REWARDS` 4-1→…→4-9、4-10 `["CABBAGE_PULT"]->5-1`。
  - 特殊：`1-5 wallnut_bowling conveyor; 1-10 conveyor; 2-5 whack_a_zombie locked cap3; 2-10 conveyor; 3-5 little_trouble conveyor; 3-10 conveyor; 4-5 scary_potter locked cap1; 4-10 conveyor`；4-5 stages pots `[15,20,25]` disabled/leaf OK。
  - 4-10 池 `LILY_PAD:25, SEA_SHROOM:10, MAGNET_SHROOM:5, BLOVER:5, CACTUS:15, STARFRUIT:25, SPLIT_PEA:5, PUMPKIN:10` poolBad0；start200 slotCap10 initial[] firstCountdown200 replay200 weighted_pool。
  - `PREVIEW_43 issues=0 present=39` / `PREVIEW_169 issues=0 present=39`；`FINAL identity=0 w4Budget=0 w4Chooser=0 streetCap=0 previews=0 nextBad=0 rewardBad=0`。
  - `R17_ZDATA changedVsRL16=0`（actors.json 与 RL16 work 快照零 z 字段差异）、`shortLeftovers=0`（无44/45/55/64 z残留）、`topSourceFields bad=0`、absoluteSourceZ n=11（P_03/05/16/21 detonation400000，P_09/14 fire400000，P_15 blast400000，P_26 500001，P_11 cloud307000，P_04/24 chew305000）。
  - **仍非 PASS**：`ALLOWED_DIFFS 7` 与 RL16 逐字同：2-5 miss POLE_VAULTING/NEWSPAPER；2-8/2-9/2-10 miss BACKUP_DANCER；5-8/5-9/5-10 miss IMP。前两组已知为 summon/特殊模式不直接 spawn 的旧账，第三组属未迁移 5-x；本席未将其改成“0 issue”，也不把它签成产品通过；详见 §5。
- **预览 fresh 全扫**：`work/r17data/r17data-preview-run.ps1` 新 tag `r17data_prev_<level>_{43,169}`，40关×两窗=**80 个独立真窗进程**，每关全新隔离 profile/APPDATA、seed20261213、en、LevelScene.tscn `--seed --screenshot-delay-frames=2`。`work/r17data/preview43.out`/`preview169.out` 各40条均 exit0 hasLayout=True hasActors=True。
  - `work/r17data/r17data-prev-compare.mjs` → `PREVIEW_LINE_DIFF=0 PRESENT=39 PNG=80 DIRS=80 BAD=0 OLD_DIFF=0 MISSING=0 EXITBAD=0`，`exit_ok=true`。每目录恰好1 PNG；43/169 layout+actors 行全等，与 RL16 的43 layout 0 diff；2-5 正确无街景预览（有PNG）。
  - 计数样例：1-1=5、1-10=15、2-10=17、3-5=14、3-10=16、4-1=10、4-5=9、4-10=18；全表见 `prev-compare.log` COUNTS。完整组合（capacity/候选人配比）已由 audit PREVIEW_43/169 0 issue 对照真实日志。

## 4. 官方旧探针 fresh 回归矩阵（en, seed20261213, -NoBuild）

每 tag 全新隔离 profile；主 runner `work/r142-chooser-rerun.ps1`，R120/R139/R107 用带 Extra 的 `work/r13vis/r13vis-runner.ps1`。原始日志 `runs/<tag>/run.log`；驱动 `work/r17data/run-probe-matrix.ps1`、输出 `work/r17data/probe-matrix-out.txt` 与 `r17data_*.out`。

| Probe | 800×600 | 1280×720 -Wide | 说明 |
| --- | ---: | ---: | --- |
| R164BurnReview5Probe | **88/0 exit0** | **88/0 exit0** | 同一 probe 含新 Scene N/O/P：Powie591、Dancer215/214、4-1 seam全PASS |
| R131HitFxLayerProbe | **103/0 exit0** | **103/0 exit0** | 新 seam 同步 |
| R134ProjectileRowLayerProbe | **101/0 exit0** | **101/0 exit0** | |
| R141FogProbe | **67/0 exit0** | **67/0 exit0** | |
| PlantsR24Probe | **169/0 exit0** | **169/0 exit0** | R16-D02 Powie/chew旧期望已消 |
| PuffFumeR60Probe | **49/0 exit0** | **49/0 exit0** | R16-D02 z + R38 FadeOut + wide-aware capture全绿 |
| NightPlantsBR54Probe | **42/0 exit0** | **42/0 exit0** | R16-D02 旧 z+non-z 期望均消 |
| ScaredySporeR61Probe | **34/0 exit0** | **34/0 exit0** | |
| R120ProgressZProbe | **50/0 exit0** | **50/0 exit0** | Extra expect locale=en wide=... hd=false |
| R107CraterHouseProbe `--case=all` | **34/0 exit0** | **34/0 exit0** | crater+preview+house |
| R139HealthOverlayProbe | **160/0 exit0** | 首批 **159/1 exit1**；隔离重跑 `r17data_139_169b` **160/0 exit0** | 见 R17-D01，非确定性 |

**R17-D01（probe-only，flaky/pixel oracle；非 product FAIL）**：首批 `runs/r17data_139_169/run.log:443` 唯一失败 `R139 FAIL C PIXELS row0->1: row0 health text is BELOW the next-row real PEA layer ProjectileLayerRow_1 (eff 155) detail=overlap=601 labelVisibleOnCover=369 hiddenByCover=232 strengthRatio=0.836`；同批4:3全160/0，16:9结构 seams row5 health585/587<CursorPreview592/HUD594 通过。立即在无并发矩阵/预览的隔离新 tag `r17data_139_169b` 同参数重跑：**160/0 exit0**，同机同二进制。因此本席不把它计为可复现产品层序错（层号 row0 health87 < row1 projectile155明确正确），但记录为探针像素统计/截图稳定性风险；不能宣称旧探针一次全绿。

## 5. 全量未证 / 不能算 PASS（延续账）

1. **路由未完成**：`schema v3 caps true=40`=1-1..4-10；5-1..5-9 schema2无cap、5-10 v3 cap=false（仍 legacy/未迁移）。CURRENT_CAPABILITIES 40/50，不是 50/50。
2. **4-10 自然完整 E2E 未做**：本席只做数据校验/40关预览/旧探针，未从第一波自然打到20波结束、未完整点领奖/新植物页/保存→5-1；30波 Yeti replay 只旧探针/记录（本席未 fresh R160），`mKilledYeti` 快照、银向日葵（5-10）未验。
3. **互动矩阵未全量**：本席只动态跑 1-1 P_03/P_26、4-5 mallet、1-1 house、1-5 Explode-o-nut、1-3 Dancer mower、4-1 fog seam、PuffFume旧探针；未逐角色逐状态动态触发全部新植物×旧植物/弹种/冰/催眠/南瓜/地刺/磁力/下水/灰烬等 N×M，不把静态/Core继承当全矩阵动态 PASS。
4. **视觉/机制/音频有专门席**：本席未做逐帧动画/贴图白边/影子/音频人耳/波形；runner 全 `--mute`；未运行原版1.0.0.1051 exe、未新反编译 [O]；`ParticleEffects` R38 只做源码对照+Core+官方 Puff probe，未逐 tick all emitters。
5. **环境矩阵**：只 en、HD off、非全屏、默认 seed20261213、800×600 /1280×720；未 zh-Hans、HD on、1920×1080、全屏、多 seed（本轮未换种子）、高倍速/长时跑；没有逐像素截屏审所有预览（只有日志 roster/layout/PNG存在及旧探针像素）。
6. **旧账 allowedZombies 7 条**未修也未在本席验证为可接受，只报告 `ALLOWED_DIFFS 7` 原样；5-x IMP 属未迁移；2-5/2-8/2-9/2-10 条目需 lead/后续单独裁决。
7. **R17-D01 R139 wide flaky**：首次失败保留日志；隔离重跑绿但不证明统计/时序稳健，若要严格“连续 retry 全绿”需后续观察；本席不再扩跑（lead要求立即落盘）。
8. **未 fresh 全量旧探针**：本席只跑 §4 22个进程（含复跑）；RL16 列的 R160/R159/R151/R155/R161-163/R124/R156/R127/R60/R69/R70 等大量旧探针本席未重跑，仅沿用历史记录，不冒称全量绿；R131/R134/R141Fog/R164/R120/R139/R107 等的16:9本轮已补。

## 6. 新方法（相对 RL16）

- 不复用 RL16 运行结果：在全新 `git archive HEAD` work-only copy 重新编译并真窗双窗跑独立探针；**新增 S6 真4-1 seam 节点实测、S7 真自然 mower×真实受伤DYING Dancer**（不是作者/官方手动 Phase 夹具）。S1–S5 重放复验 R16-D01/Powie 及旧修复。
- 两窗 fresh 80 预览重新生成并对比 RL16 日志；重新运行数据审计并比对 actors.json z 字段与 RL16快照（0 diff）；fresh 重跑受影响旧探针矩阵含 D02 四个旧植物探针+R107 all+R120/R139；首次发现 R139 wide 单次 pixel flake 并隔离重跑对照。

## 7. 证据索引（相对 D:/all/项目/DSH工作区 与仓内）

- 基线：`work/r17data/{gates.ps1,head.txt,status-now.txt,build.log,build-exit.txt,core.log,core-exit.txt,validate-data.log,validate-exit.txt,selftest.log,selftest-exit.txt,save-golden.log,golden-exit.txt,capability.log,capability-exit.txt,coordinate-gate.log,levelid-gate.log,data-diff-since-RL16.txt}`；隔离 `work/r17data/isolate/`。
- 独立探针（work-only，不进主仓）：`work/r17data/repo/src/Dev/R17DataAuditProbe.cs|.tscn`；`work/r17data/r17data-copy-runner.ps1`；`probe-copy-build.log`、`probe-copy-build2.log`（均0 error）；日志 **`runs/r17data_probe2_43/run.log`、`runs/r17data_probe2_169/run.log`（各21/0）**；较早16/0 `runs/r17data_probe43|169`。
- 数据/预览：`work/r17data/r17data-audit.mjs`、`audit43-console.log`、`audit169-console.log`、`work/r17data-audit-43.log`、`work/r17data-audit-169.log`；`r17data-preview-run.ps1`、`preview43.out`、`preview169.out`、`r17data-prev-compare.mjs`、`prev-compare.log`；`runs/r17data_prev_<level>_{43,169}`（80目录+PNG）。
- 官方回归：`work/r17data/run-probe-matrix.ps1`、`probe-matrix-out.txt`、`r17data_*.out`；`runs/r17data_{164,131,134,fog,plants24,puff60,night54,scaredy61,120,139,107}_{43,169}`；`runs/r17data_139_169b`（160/0隔离复跑）；`work/r17data/r17data_139_169b.out`。
- 源码锚点 [S]（`work/pvz_research/_src/PvZ-Portable/src/`）：`Lawn/Plant.cpp:2413` EXPLODE_O_NUT Powie TOP400000；`ConstEnums.h:976-994` layers；`Lawn/Board.cpp:6043-6056,6355-6365` cursor preview=mRenderOrder(TOP)与 fog/render sort；`Lawn/GameObject.cpp:36` default mRenderOrder=TOP；`Lawn/Zombie.cpp:651-667,8586-8605` Dancer offset8/Puff +2/+1；`PvzpLib/PvzpParticle.cpp:1175-1231` CrossFade target emitter。
- 端口锚点：`src/Presentation/Actors/ExplosionFx.cs:25,35-43`；`src/Level/LevelLayerZ.cs:43-59`；`src/Presentation/Actors/Actor.cs:826-830`（latent OBS 仍在）；`src/Level/LevelRuntime.Mowers.cs:425-435`；`src/Level/ActorSceneContracts.cs:239-243`；`src/Level/ActorSceneBridge.cs:1533,1582-1588`；`src/Actors/ParticleEffects.cs:331-336,478-494,932-973`。

## 8. 给 lead 的最小行动单

1. 可采纳本席范围：**R16-D01/D02 关闭，Round36–38 修复后 fresh 数据/golden/80预览/独立双窗探针和旧探针矩阵（除一次R139 flake且隔离重跑绿）均成立，无确定性新 product FAIL**。
2. **不能据本席报告签全量发布 PASS**：需其他两席本轮 fresh 结论齐全，并接受 §5 未证依然开放；5-x 路由、4-10自然E2E、完整互动/音频/视觉全扫不因本报告绿而关闭。
3. 将 `R139 wide 首跑159/1→隔离160/0` 留入最终验收记录/稳定性积压（探针级）。若 lead 还要求一次无 flake 矩阵，需后续单跑确认；本席按 lead「立即落盘不再扩跑」收尾。
4. 本席只读边界：写报告前主仓 clean；唯一新增 `docs/INDEPENDENT_REVIEW17_DATA_R141.md`；work-only探针/脚本/日志均在 `work/r17data`、`runs/r17data*`、`appdata/r17data*` 等，不改 production/test、不 commit。
