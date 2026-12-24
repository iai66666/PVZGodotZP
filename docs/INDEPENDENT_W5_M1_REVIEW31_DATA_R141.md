# W5-M1 第三十一轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-review31-data`（第三十一轮数据 / 交互 / 预览只读席；未参与 R49–R93 制作，也未参与前三十轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review31`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`b827921973f465ae544c72d04a834b0f336a9730`（b827921，docs-only on top of R93 5cdb7b3）。开工 `git status --short` 为空；HEAD 未变；本席未改 production/test、未 commit；仓库内只新增本文件。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。工作区简写 `work`=`D:\all\项目\DSH工作区\work`，`runs`=`D:\all\项目\DSH工作区\runs`。
> 已读：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md`；`docs/W5_M1_R49.md`、R50、R52、R54、R56、R58、R60、R62、R64、R66、R69、R71、R73、R75、R76、R78、R79、R81、R82、R83、R84、R85、R86、R87、R88、R89、R90、R92、R93（逐份标题/修法/残余，关键段 R88–R93）；前三十轮三审 `docs/INDEPENDENT_W5_M1_REVIEW{,2..30}_{DATA,MECH,VISUAL}_R141.md` 逐份结论/FAIL 摘要（REVIEW29、30 关键段）。
> 范围：按 lead 最新范围只验 5-1/W5-M1 及近期改动；不重跑 1-1..4-10 旧全量/旧探针，只留必要 Core/gates/selftest/golden。**收到 lead“完成已做的探针即落盘最终报告；不再扩新角度”后，未启动新的独立探针。** 本报告不把未跑项写成 PASS。

## 0. 结论（先给 lead）

**PASS（第三十一轮数据 / 交互 / 预览席，已执行范围）— 0 个新 FAIL。**

- HEAD 相对上一生产提交 R93 仅增加三份 REVIEW30 文档，无 production/test 改动；`src/Data/GameData/actors.json`、`particles.json`、`5-1.json` 的 SHA-256 与 REVIEW30/29/28 逐字相同，5-1 focus 审计 `W5-FOCUS bad=0`。
- fresh 基线全绿：build 0 warnings / 0 errors；Core **1953 passed / 0 failed / 0 skipped**；CoordinateGate **PASS 202 files**；LevelIdGate **PASS 183 files**；capability current；`--validate-data` crossIssues=0；1-1 selftest **239 pass / 0 fail**；save golden **30 pass / 0 fail**。
- 官方 `R49W5M1Probe` 800×600 与 1280×720→visible 1066×600 两窗 fresh 均 exit0：**144 pass / 0 fail**，VALUES **91/0**，battle digest 均 `9C054AD5209480E2` len=1068。R93 SOURCE 行（双窗同）：`hitSnapCount=4 comparisons=192 sourceAgeAdvanced=True sourceMismatchTicks=0 firstN=-1 maxAlphaDiff=0 scaleMismatchTicks=0 maxScaleDiff=0 posMismatchTicks=0 maxPosDiff=0 countMismatch=False`；R92 HIT 行仍 `hitTick=136 preHitUpdates=136 updatesAtHit=136 crossFadeAgeAtHit=1 hitAlphaOk=True preVis=4 hitVis=4 hitAlphaMin=0.5085304 crossFades=1 goneTick=186 removedAfterHit=50 updatesAtGone=186`。
- 没有发现可定位的新数据 / 交互 / 预览 FAIL。**本轮没有执行新的独立 scratch 探针/新 seed oracle**：按 lead 收束指令停止扩新角度；结论只覆盖本轮实跑的基线、R49 双窗和 5-1 数据审计，不等于 §§5 未跑项或全游戏发布签字。

## 1. 只读边界 / 改动范围

- HEAD=`b827921973f465ae544c72d04a834b0f336a9730`；`git show --stat HEAD` 仅 `docs/INDEPENDENT_W5_M1_REVIEW30_{DATA,MECH,VISUAL}_R141.md`（3 files +375）。
- 最近生产提交 `5cdb7b3`（R93）只改 `src/Actors/ParticleEffects.cs`、R49 probe、Core R93 test 与 R92/R93 文档；`src/Data` 自 e5b615c/a16b10c 到 HEAD 0 改动。
- 本席全部脚本/日志/隔离 profile 在 `work\w5-review31-data-r141\`；仓内最终只新增本报告。其他席位的未跟踪文档非本席产出。

## 2. 本轮 fresh 基线（`work\w5-review31-data-r141\run-baseline31.ps1`，串行，HEAD b827921）

| 门禁 | 实测 | 日志（相对 `work\w5-review31-data-r141\`） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug` | exit0；0 warnings，0 errors | `build.log` |
| Core tests | **1953 passed / 0 failed / 0 skipped**（17 s） | `core.log`（SHA256 前16 `76487D43359ED809`） |
| CoordinateGate | **PASS 202 files** | `coordinate-gate.log` |
| LevelIdGate | **PASS 183 files** | `levelid-gate.log` |
| capability `--check` | `capability report is current ...` | `capability-check.log` |
| `--validate-data` | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=9 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `validate-data.log` |
| 1-1 selftest | exit0；`passes=239 failures=0` | `selftest-1-1.log` |
| save golden | exit0；`GOLDEN SAVE SUMMARY pass=30 fail=0`；既有 KNOWN-REJECT `2-5-whack-loot-r55` 仍在（同前） | `save-golden.log` |

本轮没有新增独立测试文件、没有修改测试/ fixtures。

## 3. 官方 R49W5M1Probe 双窗 fresh（`-NoBuild`，同一基线构建）

| 窗（唯一 tag） | 结果 | 关键值 / 证据 |
| --- | --- | --- |
| 800×600 `w5rev31data_r49_800` | exit0；**144 pass / 0 fail**；22.4 s | `runs\w5rev31data_r49_800\run.log`；`:15` visible=800x600 window=(800,600)；`:257/:536` DIGEST；`:535` VALUES；`:2240/:2243/:2245`；`:2413` SUMMARY |
| 1280×720 Wide `w5rev31data_r49_1280` | exit0；**144 pass / 0 fail**；25.4 s | `runs\w5rev31data_r49_1280\run.log`；`:15` visible=1066x600 window=(1280,720)；同号同值；`:3079` META |

- 两窗逐值同：`R49 VALUES ... pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；`DIGEST battle=9C054AD5209480E2 len=1068`。
- 数据/交互/预览面：真实 5-1 intro/chooser/25预置盆/挑卡→Battle/奖励→Level42/解锁 FLOWER_POT 主链仍被 R49 旧断言实测（144 条全部通过）；R92 target 与 R93 source 观测行在两窗一致。
- R88 行（两窗同）：`step=121 ... puffCenter=(109.6,278.7) puffZ=161 puffDrawn=11 puffMissing=0 puffGoneTick=20 ... trailFollowCount=135 trailGoneTick=186 trailUpdatesGone=186 trailFinished=True trailCrossFades=1`；R89 TORCH 行仍 `converted=True convStep=157 ... liveAtConv=0 ... noReappear=True age20=[16,11,6,1] pairs=91 movedWithEmitter=0 notFollowed=91`。
- 日志 SHA256：800 `10965D234BDDD8628A9585C83DD75BD3FEDA51C31A91CE166C41D8FAB2F1FB22`；1280 `0E2ECFB740AF8F6399BFE2D6080BC8911E3CFD49E602B6978DE48F2B4980FCDF`。

## 4. 5-1 / W5-M1 数据审计（`work\w5-review31-data-r141\audit31.js` → `audit31.txt`）

- 脚本由 REVIEW30 同口径 focus 审计仅改输出目录/文件名后 fresh 执行；**只把 5-1/W5-M1 及 5-10 边界计作本轮范围**，5-2..5-9 pending、5-10 cap=false 不作为本轮通过项。
- `audit31.txt`：`W5-FOCUS bad=0`，`budgets=10 flagWaves=1`；`audit31.txt` SHA256 前16 `C9C88CAEE7ED9723` 与 REVIEW30 逐字同。
- 数据 hash：`actors.json 59A69D23D612F755C2329CD56CB534552596F776E9720245E93B95D0F9DC1C4F`；`particles.json 62E970C4DA50A87508D5D5621CC9519F4B19CEB5425B5F547AB0AC02A738DE4B`；`5-1.json 3E1D9977BEB6DA832104D85E83B5D6E80DE05F44C5A3448A6C5A8C0C12C048D8`（与 REVIEW28/29/30 逐字同）。
- 5-1 关键字段仍：schema3 / index41 / cap=true / terrain roof rows5 playable[0..4] / chooser capacity10 required6 pool33（精确 SeedType0..32，无 FLOWER_POT）/ allowed `[ZOMBIE,CONEHEAD_ZOMBIE,BUNGEE_ZOMBIE]` / startingSun50 / nextLevel5-2 / reward FLOWER_POT / music grazetheroof / background5 offsetX−220 / intro houseKey PLAYERS_ROOF capacity10 street `[Z_01,Z_02,Z_21]` / dave1201 / waves10 first1800 flag[9] / 每波 base=floor(i/3)+1，flag plainNormals=4 pointsAfterFlag=5，intro BUNGEE @5,9，flag 强制含 FLAG 与 BUNGEE，missing 仅末波。

## 5. 新方法 / 诚实边界 / 未跑

- 按 FIDELITY_GATES §0.6，必须说明换了什么方法。本轮原拟从数据/交互/预览面构造新的独立 scratch 探针，但**探索性 scratch 镜像仅复制、未编译/未运行任何新探针**，随后按 lead“不再扩新角度”停止。因此本轮**未形成新的独立 oracle、未增加新 seed；不声称满足新的独立方法要求之外的更多覆盖**。本轮新增的是对 HEAD 的 fresh 复跑：R49 双窗、5-1 focus 审计、全量必要基线门禁，并确认 R93 无数据/预览改动且旧断言保持。
- **未重跑** 1-1..4-10 旧全量/旧探针（按 lead 最新范围）；未跑 5-2..5-10 真窗/Boss；未做新独立 scratch 探针、音频听感/波形、HD/中文/全屏/1920、截图像素 A/B、自然多 seed 或长时间压力。上述均 UNVERIFIED，不能算 PASS。
- 既有未变边界不计本轮新 FAIL：5-2..5-9 legacy v2 pending、5-10 cap=false、`presentation.gameOverArt=gameover_1_2.png` 旧名、旧粒子引用等。
- 本席没有独立复核 R93 的源模型，只做数据/交互/预览范围与官方 R49 双窗回归；R93 语义成立以同轮机制/视觉席及上一轮为准。

## 6. 证据索引（除注明外相对 `D:\all\项目\DSH工作区\`）

- 基线：`work\w5-review31-data-r141\run-baseline31.ps1`、`build.log`、`core.log`、`coordinate-gate.log`、`levelid-gate.log`、`capability-check.log`、`validate-data.log`、`selftest-1-1.log`、`save-golden.log`、`head.txt`、`status-before.txt`。
- 官方 R49：`runs\w5rev31data_r49_800\run.log`（`SHA256 10965D...`，`:15/:257/:535/:536/:2240/:2243/:2245/:2399/:2413/:3082`）；`runs\w5rev31data_r49_1280\run.log`（`0E2ECF...`，同号同值，`:3079` META）。命令：`pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5rev31data_r49_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800 -NoBuild`；同 1280 用 `-Wide -Resolution 1280x720`。
- 数据审计：`work\w5-review31-data-r141\audit31.js`、`audit31.txt`、`audit31-console.out`。
- 项目锚点（b827921）：`src/Actors/ParticleEffects.cs:617-664`（R93 fall-through）；`:898-908`（R92 target alpha）；`:955-995`（arm age1）；`src/Level/LevelRuntime.Particles.cs` same-tick skip；`src/Dev/R49W5M1Probe.cs` R93 source observation；`src/Data/GameData/actors.json`、`particles.json`、`src/Data/Levels/5-1.json`。
- 文档：`docs/W5_M1_R93.md`、`docs/W5_M1_R92.md`、`docs/INDEPENDENT_W5_M1_REVIEW30_DATA_R141.md`。

**最终判定（第三十一轮数据 / 交互 / 预览席，审定 HEAD b827921）：在已执行范围内 PASS — 0 个新 FAIL。** fresh 基线全绿；官方 R49 双窗各 144/0、VALUES 91/0、同 digest；5-1 focus 审计 bad=0、数据 hash 未变。因 lead 收束指示未新增独立 scratch 探针，未跑项与 §0.6 方法边界已如实列出；本报告只作本轮数据/交互/预览范围意见，不是全游戏发布签字。
