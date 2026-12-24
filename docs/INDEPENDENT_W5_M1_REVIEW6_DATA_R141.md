# W5-M1 第六轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：fresh `w5-review6-data`（只读独立验证；未参与 R49–R60 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review6`。
> 项目：`D:\all\项目\PVZGodotZP`；`HEAD=3c2fba2d9cc450d4bc8e467f8d5c3b6777865892`（3c2fba2，R60「第五轮三审 3 项修复」）。开工 `git status --porcelain` 为 0 行；本席未改 production/test、未 commit；本席仓库内唯一新增为本报告。
> 原版证据：`work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。本轮独立 scratch 副本、探针、日志、截图全部在仓库外 `D:\all\项目\DSH工作区\work\w5-review6-data`、`runs\w5rev6data_*`，不进入被审仓库。
> 环境：Windows 真窗（非 headless），`--mute`，隔离 APPDATA/profile，seed=20261213，en，800×600 与 1280×720 `-Wide`，无 HD。

## 0. 结论（给 lead）

**PASS（数据 / 交互 / 预览席位）：本轮 0 个新 FAIL。** R60 的两项改动均被本席独立双窗复现：① Stage/PoolCaustic 下移后，第五轮的 W5-R5-DATA-01 全链关闭——row0 的 5 层均在 StageLayer 之上，预览 Bungee 影、战斗 row0 普通影、row0 初始 Bungee 本体/ARMS、2-7 row0 墓碑都真实画出；② Bungee blend 的入场 tick 扣减、渲染同 tick 不重复扣、逐 100Hz tick 扣减、冰冻期间仍扣减均成立。5-1 data/cap/reward、路由与 10 条旧回归（另加一条宽屏旁证）均通过。

| 项目 | 本轮实测 | 判定 |
| --- | --- | --- |
| 作者 R49W5M1Probe 800×600（含 build） | exit0，88 pass / 0 fail；VALUES pass=77 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True；battle digest `9C054AD5209480E2` len=1068 | PASS |
| 作者 R49W5M1Probe 1280×720 `-Wide` `-NoBuild` | exit0，88 pass / 0 fail；同 VALUES 字段、同 digest（仅 tag/wide 与像素数变） | PASS |
| 本席仓库外独立探针 `W5Review6DataProbe` 800×600 | exit0，**48 pass / 0 fail** | PASS |
| 同独立探针 1280×720 `-Wide` | exit0，**48 pass / 0 fail**；层号/步进/blend 数值逐项同 800，像素数按窗口缩放 | PASS |
| Core tests / validate-data / 1-1 selftest / save golden | 1926/0；exit0 crossIssues0；239/0；30/0 | PASS |
| CoordinateGate / LevelIdGate / CapabilityReport `--check` | PASS 202 files / PASS 183 files / current | PASS |
| 旧回归 fresh（800×600） | R175 37/0、PreviewRng45 80/0、R129 405/0、R119(zh-CN) 61/0、R159 61/0、R131 103/0、R134 101/0、R139 160/0、R92 **19/19**；R120 zh-CN 50/0 | PASS |
| R123 池边 seam 旧探针 | 11 pass / 3 fail，全部来自 `3-1 battle reached` 前置停 Intro（与层号无关，见 §5），**不归因 W5-M1/R60** | 观察 |

本席用新角度而不仅是重跑作者探针：① 运行时枚举 LevelScene 全部直属 CanvasItem，断言没有任何层在 StageLayer 之下；② 取真实 row0 的 Ice/Crater/Grave 有效 z 与 Stage 下界对照；③ 独立 scratch 里逐像素 A/B 隐藏层/actor（不是只读 `Visible`/层号）；④ blend 测试加入「连续 `rt.Step()` 不手调 Sync」和「冰冻 5 tick 后解冻」，证明不是只在探针手调 Sync 时成立；⑤ 另跑 R92 1280×720 并用全幅像素 diff 复核其硬编码 800 裁框造成的假失败（§5）。

## 1. 本轮 fresh 基线（全部本会话自己跑，不是转述 R60）

| 检查 | 本轮实测 | 证据（`D:\all\项目\DSH工作区\` 下） |
| --- | --- | --- |
| `r142-chooser-rerun.ps1 … R49W5M1Probe` 800×600（含 build） | exit0，build 0 errors / 0 warnings，**88 pass / 0 fail**；见 §0 VALUES/digest | `runs\w5rev6data_800\run.log`、`build.log` |
| 同上 1280×720 `-Wide` `-NoBuild` | exit0，**88 pass / 0 fail**，digest 同 | `runs\w5rev6data_1280\run.log` |
| 全量 Core `dotnet test …Core.Tests.csproj --no-build` | **1926 passed / 0 failed** | `work\w5-review6-data\core.log` |
| Godot headless `--validate-data`（隔离 APPDATA） | exit0；levels=50，crossIssues=0 | `work\w5-review6-data\validate-data.log` |
| CoordinateGate / LevelIdGate | **PASS 202 files / PASS 183 files** | `work\w5-review6-data\coordinate-gate.log`、`levelid-gate.log` |
| CapabilityReport `--check` | exit0，capability report is current | `work\w5-review6-data\capability-check.log` |
| 1-1 LevelScene `--selftest --mute` | **passes=239 failures=0** | `work\w5-review6-data\selftest-1-1.log` |
| `tools\save_golden\run-save-golden.ps1`（GODOT_BIN 隔离） | **SAVE GOLDEN SUMMARY pass=30 fail=0** | `work\w5-review6-data\save-golden.log` |
| 50 关 JSON 独立 parse（PowerShell ConvertFrom-Json） | schema **2×8 / 3×42**；cap true×41 / false×1 / missing×8；与上轮同；5-1 字段见 §4 | `work\w5-review6-data\level-parse.txt`（脚本 `parse-levels.ps1`） |

独立探针只住在仓库外 `work\w5-review6-data\scratchproj`：从上一轮 scratch 复制后把 `src` 全量同步到 HEAD（`git diff --no-index repo/src scratch/src` 仅多旧探针 `W5Review5DataProbe.cs/.tscn`，无少文件），另新增本席 `src\Dev\W5Review6DataProbe.cs/.tscn`；构建 `work\w5-review6-data\scratch-build.log` exit0（0 errors）。runner `work\w5-review6-data\run-scratch.ps1`。日志 `work\w5-review6-data\runs\w5rev6data_p800\run.log`、`…p1280\run.log`（均 W5R6 SUMMARY pass=48 fail=0）。

## 2. R60 row0 层/可见性复验 — 独立双窗 PASS

### 2.1 静态层号（HEAD 源码 + 运行时读回）
- `src\Level\LevelLayerZ.cs:39-41`：`Stage=-20`、`PoolCaustic=-19`、`LowestBoardZ=EntityRoot+RowBandZ.IceOffset=5+(-14)=-9`；`EntityRoot=5` 和全部 RowBandZ 未动。`LevelScene.cs:637,650` 把 Stage/PoolCaustic 设为这两个槽。
- 独立探针运行时从 5-1 真场景读回：`stageEff=-20 entityRootEff=5 entityLayerEff=5`；row0：**IceLayer_0 eff=-9、CraterLayer_0 eff=-7、GraveLayer_0 eff=-5、GroundShadowRow_0 eff=-4、BungeeShadowRow_0 eff=-3、BungeeInitial root eff=-2、Plant eff=5**，全部严格 > Stage(-20)。枚举 `LevelScene` 全部直属 CanvasItem：没有任何一个 eff < Stage(-20)；负 z 根层只有 `StageLayer=-20; PoolCausticLayer=-19`。800 与 1280 同值。
- 由此第五轮报告 2.5 的 4-5 `ScaryPotLayer_row`/`ScaryPotHighlightLayer_row`/rake 静态风险也随根下移解除：它们都是 `_entityLayer`（eff5）的子节点、`ZIndex=RowBandZ.Grave(row)`（`LevelScene.ScaryPotter.cs:69,79,97,240`），row0 现为 eff=-5 > Stage -20。**本席未对 4-5 另起真窗，只做此静态+算术确认。**

### 2.2 5-1 预览（Intro 街景 tick6500 与 Chooser）— 影子真实恢复
- 真实 `LevelScene` 5-1 Intro（`rt.SeekTo(6500)`，Phase=Intro）读回：`bungeeRow=0 phase=10 actorZ=7 actorEff=12 layer=BungeeShadowRow_0 layerZ=-8 layerEff=-3 stageEff=-20 itemCount=1 itemX=943 itemY=142 scale=1.5`；预览 Bungee 本体 actorEff=12 > stageEff。
- **只切 `BungeeShadowRow_0.Visible` 的 A/B（独立 scratch 真窗截图）**：Intro 800 **diff=1678 px** bbox (560,138)-(655,181)，1280 **2455 px** bbox (991,166)-(1106,217)；Chooser 800 **1678 px** / 1280 **2455 px**。对照：普通预览影 `GroundShadowPreviewLayer` eff=9 仍画，关它 A/B 800 **6769 px** / 1280 **9926 px**。证明不是只把层号抬高而没画。
- 截图：`work\w5-review6-data\runs\w5rev6data_p800\w5rev6data_p800_preview_street_base.png`、`…_chooser_base.png`；1280 同名 `…p1280\…`。R60 由不可见→可见与第五轮数据报告 2.2 的旧 A/B 逐值对应（旧 0，现 1678/2455）。

### 2.3 5-1 战斗 row0 普通影 — 真实像素恢复
- 真 Battle（Chooser 选 6 张含 CABBAGE_PULT）→ 25 个预置花盆，其中 row0 5 个；`grazetheroof`。spawn 真 `Z_01` x=420, row0：`GroundShadowLayer.Source()` 有 item `(443,132) scale=1`（stateX+23），层 local -9/eff -4。
- 只切 `GroundShadowRow_0.Visible`：基线两帧噪点 **0**；800 **A/B diff=1008 px** bbox (455,136)-(518,163)，1280 **1446 px**。对照同型 row1 Z_01：800 955 px、1280 1414 px。R58 时同一 A/B 为 0；现为 1008/1446。
- 对照把 row0 层抬到 local z=1 仍同 1008 px；截图 `…p800_…row0_z01_shadow_raised_z1.png`。

### 2.4 5-1 战斗 row0 初始 Bungee 本体/ARMS — 真实像素恢复；旧 2-7 回归关闭
- 真 Battle spawn 真 `Z_21` x=280 row0，置 `BungeePhase=AtBottom, targetCol=3, Altitude=0, StateTimer=10000` 并 Sync：`phase=6 rootZ=-7 rootEff=-2 stageEff=-20 targetCol=3`（root 与 ARMS 是 actor 子层，均 > stage）。
- 只隐藏 actor root（Probe 确认 Sync 不改 root.Visible，afterHide=False）：800 **diff=7855 px**（bbox 245,87-389,205；与同屏另一 row0 目标影/目标有关的额外像素计在 hide 内，故比作者 6516 大，但 >0 的真实绘制结论一致）；1280 **12382 px**。只隐藏 StageLayer 时同 actor 隐藏仍 **7782 px**。真窗图 `…w5rev6data_p800_row0_bungee_baseline_stage_visible.png` 已肉眼确认 row0 右上完整 Bungee 本体/手臂/纸靶存在（第五轮同图只有悬空纸靶）；`…_row0_bungee_stage_hidden.png` 为对照。
- 随后真实 `StateTimer=0; rt.Step()`：row0 Bungee 抓走 col3 预置 FlowerPot，`phase=7 flag=True targetHandle=25 rootZ=50 rootEff=55 targetAbs=54`；证明 row0 不是只能静态摆姿势，是可达的真实交互。
- 旧关 **2-7 R92 fresh 800**：`checks=19 pass=19 fail=0`；`SHADOW A/B row0 z=-9 (above GraveLayer -10): diffPixels=664`、below grave `z=-11:582 delta=82`，`tomb_centered_2-7.png` 已肉眼确认 row0 上方 (4,0)/(8,0) 两墓碑重新可见（第五轮缺）。证据 `runs\w5rev6data_r92\run.log`、`runs\w5rev6data_r92\w5rev6data_r92_tomb_centered_2-7.png`。

### 2.5 第四轮旧层序/命中/解冻链未回退（独立 probe 同值复测）
- row2：`Grave190<GroundShadow191<BungeeShadow192<Initial root193<ARMS195<InitHit196<InitEffect197<Plant200`；`normalHit245<bungeeHit253<target254`。
- 真 Cabbage 命中 row2 初始 Bungee：hp 450→410、anchored=7 全只进 `BungeeInitialHitParticlesRow_2`(196)；初始解冻 `ICE_TRAP_RELEASE z=197`。真 Grabbing：root250、targetAbs254、命中 10 个全部只进 bungeeHit253、解冻 z253<target254。800/1280 逐字段同值。

## 3. R60 blend 两项改动的独立回归（数据席只证不破坏旧链；语义由机制席终判）

真实 Z_21 用自然 `Altitude=8 → rt.Step()` 落地 AtBottom，随后每一次都额外 `SyncVisualFrame`（旧 800/1280 结果逐字段同）：
- **入场 tick**：`clip=anim_idle, MaxBlendCounter=4`（不是 R58 的 5），elapsed=0 timer=300。
- **同 tick 多次渲染 Sync 不扣**：再加 3 次 Sync 仍 **4**；逐 100Hz `rt.Step();Sync` → **3→2**。
- **换新角度（不是作者断言）**：从 2 连续 `rt.Step(); rt.Step();` **中间不手动 Sync**，结束读 **0**（2→1→0 每 tick 各扣一次）——证明不依赖探针手调 Sync。
- **AtBottom(空目标)→Grabbing**：`clip=anim_grab, counter=19, flag=false`；额外 2 次 Sync 仍 19，下一 tick **18**。
- **冰冻打断（新角度）**：另起 Z_21 自然落地 `4` 后 `IceTrapTicks=300`，逐 tick 5 次得到 `[3,2,1,0,0]`、`BungeeAnimElapsed=[0,0,0,0,0]`、phase=AtBottom、ice=295；解冻后 tick：counter 仍 0、elapsed=1、ice=0。也就是冻结期间只暂停 cursor/elapsed，blend 照常每 100Hz 递减，不残留。
- 源码锚：`PlantZombieActors.cs:1591,2781,2785,2819-2828`、`ActorSprite.cs:1182,1218`；原版 `Lawn\Zombie.cpp:1234-1237`（anim_grab ONCE_AND_HOLD blend20/24fps）、`:1292-1326`（BungeeLanding 末尾 `PlayZombieReanim("anim_idle", REANIM_LOOP, 5, 24.0f)`）。

## 4. 5-1 数据 / 能力 / 奖励 / 路由（fresh，本席范围）

1. **50 关 JSON 独立 parse**（`work\w5-review6-data\level-parse.txt`）：schema 2×8 / 3×42；cap true×41/false×1/missing×8。**5-1**：schema=3 index41 area5 **cap=true** terrain=roof rows=5 **playable=0..4** mode=chooser **pool=33 req=6** allowed `[ZOMBIE,CONEHEAD_ZOMBIE,BUNGEE_ZOMBIE]` **next=5-2 reward=[FLOWER_POT]** waves=10 flagWaves=9 firstCountdown=1800 replay=1800 music=`grazetheroof`；池含 `CABBAGE_PULT`、**不含** `FLOWER_POT`；dave `first-1201`；intro duration 8380、type/roster `[Z_01,Z_02,Z_21]`、house `PLAYERS_ROOF`、background5.jpg offsetX -220、seedBankSlots 6、lawn mowerEntryTicks 550、readySetPlant duration1830。
2. **数据未漂移**：`git diff --name-only 4bab99a..HEAD -- src/Data/Levels` 只有 `src/Data/Levels/5-1.json`；`5-1.json SHA256=3E1D9977BEB6DA832104D85E83B5D6E80DE05F44C5A3448A6C5A8C0C12C048D8`，`actors.json SHA256=1827533A1A4243AB104DFA307866E60945953A2D3EAF0AA2ACFFD6FA528E87DC`（与上轮同）。
3. **路由/能力**：独立探针 `routed=41 area5=[5-1]`；CapabilityReport current；5-2..5-10 未变（5-10 cap=false）；不把未迁移关算本轮 PASS。
4. **真窗数据/奖励**：fresh 作者 R49 双窗 `Chooser pool=33 required=6` → `Battle potCount=25`（row0 5 盆）→ `grazetheroof` → Won → 真实 `awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；5-2 仍不可路由；battle digest `9C054AD5209480E2` len=1068 双窗完全一致。见 §0 日志路径（run.log 中 `R49 VALUES`/`R49 DIGEST`/`R49 SUMMARY`）。

## 5. 旧回归 fresh 结果与两类「探针假失败」分类（不算产品 FAIL）

- **全绿**（800×600；日志 `runs\w5rev6data_<tag>\run.log`，汇总 `work\w5-review6-data\regressions-summary.txt`）：`R175EndToEndProbe` **37/0**；`PreviewRngR45Probe` **80/0**（三 seed 实跑 94/93/… previews）；`R129PoolPreviewProbe` **405/0**；`R119PreviewHintProbe` zh-CN **61/0**；`R159World4Level410Probe` **61/0**；`R131HitFxLayerProbe` **103/0**；`R134ProjectileRowLayerProbe` **101/0**；`R139HealthOverlayProbe` **160/0**；`R92GraveCoinProbe` **19/19**；`R120ProgressZProbe` zh-CN **50/0**。
- **R120 en 首次 49/1**：唯一 fail 是 `locale matches expectation (zh draws localized level text) detail=locale=zh-Hans isChinese=False`，与上轮同；换正确前置 `-Locale zh-CN` 后 50/0，**不计 W5 回归**。
- **R123 旧池缝探针**：本轮 800×600 `pass=11 fail=3`（`work\…` → `runs\w5rev6data_r123\run.log`）。唯一根因是 `3-1 battle reached | phase=Intro counter=120000`，其后 `150 caustic triangles` 与 top-seam 两项只是前置没进 Battle 的连锁；`R60 PoolCausticLayer… Stage=-20…lowest=-9` 断言本身 PASS。作者 R60 §5 已报同一旧前置；本席**未发现它与 R60 两处改动有因果**（层号/世界坐标/阶段条件均未由 Stage 数值参与），故列为既有旧探针流程限制，**不当作 W5-M1 新 FAIL**。
- **R92 在 1280×720 `-Wide` 第一次 18/19**：唯一 fail 是 `SHADOW A/B … diffPixels=0`。查 `src\Dev\R92GraveCoinProbe.cs:430,445` 的像素统计框写死 x=350..460,y=128..172（800×600 坐标），宽屏 stage 右移后影子在 x≈606..678，裁框根本取不到。本席用 PIL 对同两张 fresh 宽屏截图做**全幅 diff**：`shadowonly vs shadowoff` = **1157 px** bbox (606,176)-(678,211)；`zbelow vs shadowoff` = **1010 px**；above 比 below 多 147 px（宽屏下仍压在墓碑上）。因此这是**旧探针硬编码 800 裁框的假失败**，不是产品回归；也顺势证明 R60 没有破坏宽屏 row0 影。日志 `runs\w5rev6data_r92_1280\run.log`，截图同目录。
- **既知但不计本轮**：`presentation.gameOverArt` 仍为 `gameover_1_2.png`（5-1.json 旧字段；首轮 data 已记录，实际 roof GameOver 由 terrain 分支/`HouseGameOverArtFor(Roof)` 走 mask，不被该字段消费）；`RowBandZ` 顶部旧注释仍写 `ice(-10)…` 与 R58 新值不同（纯注释）；5-1..5-10 中 5-2..5-10 与 4-5 真窗不在本轮范围。

## 6. 诚实边界 / 未做
- 本席只判数据/交互/预览席位：未做全 W1–W4 视觉逐帧、音频全扫、全角色动画状态矩阵；未重跑所有历史 R-probe（跑的是上轮列出的数据相关旧回归集合 + R123/R92 wide 旁证）。
- 未对 4-5 Vasebreaker 起真窗，只按源码层号对 row0 做静态确认；未跑 HD/中文 5-1（本轮 en 800/1280）。
- blend 的逐帧 cursor 数值/原版精确时序由机制席与作者 R60 报告负责；本席仅独立确认 counter 递减与冻结/同 tick 不重复扣，不把机制席结论代替成本席签字。

## 7. 证据索引（均在 `D:\all\项目\DSH工作区\`，除本报告）
- 本报告（仓库内唯一新增）：`docs/INDEPENDENT_W5_M1_REVIEW6_DATA_R141.md`。
- 作者探针 fresh：`runs\w5rev6data_800\{run.log,build.log}`、`runs\w5rev6data_1280\run.log`。
- 基线：`work\w5-review6-data\{core.log,validate-data.log,coordinate-gate.log,levelid-gate.log,capability-check.log,selftest-1-1.log,save-golden.log,scratch-build.log}`、`level-parse.txt`。
- 独立探针：`work\w5-review6-data\scratchproj\src\Dev\W5Review6DataProbe.cs/.tscn`（仓库外）；`work\w5-review6-data\run-scratch.ps1`；**`work\w5-review6-data\runs\w5rev6data_p800\run.log`（48/0）**、**`…\p1280\run.log`（48/0）**。
- 独立截图：`work\w5-review6-data\runs\w5rev6data_p800\w5rev6data_p800_{preview_street_base,chooser_base,row0_bungee_baseline_stage_visible,row0_bungee_stage_hidden,row0_z01_shadow_raised_z1}.png` 及 `…p1280\` 同名；`runs\w5rev6data_r92\w5rev6data_r92_tomb_centered_2-7.png`；`runs\w5rev6data_r92_1280\…shadow_over_grave_{shadowonly,shadowoff,zbelow}.png`（全幅 diff 1157/1010）。
- 旧回归：`work\w5-review6-data\regressions-summary.txt`；`runs\w5rev6data_{r175_800,previewrng45,r129pool,r119hint,r159_410,r92,r131,r134,r139,r120,r120zh,r123,r92_1280}\run.log`。
- HEAD 源码行：`src\Level\LevelLayerZ.cs:39-41`；`src\Level\LevelScene.cs:637,650`；`src\Presentation\Actors\PlantZombieActors.cs:1591,2781-2785,2810-2828`；`src\Presentation\Actors\ActorSprite.cs:1182,1218`；`src\Level\LevelScene.ScaryPotter.cs:69,79,97,240`。原版：`Lawn\Zombie.cpp:1234-1237,1292-1326`、`Lawn\Board.cpp:6412-6436`（ZOMBIE/ZOMBIE_SHADOW draw items）、`:6428`、`:6479`（DrawShadow）。
