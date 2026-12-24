# W5-M1 第二十七轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：fresh `w5-review27-data`（第二十七轮独立只读；未参与 R49–R89 制作，也未参与前 26 轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review27`。
> 项目：`D:\all\项目\PVZGodotZP`；本报告审定 HEAD=`1d38975813183b259d42f1b88a151de6104e3aad`（1d38975，R89 三根因修）。开工及全部基线/R49/旧回归期间 `git status --porcelain` 为空；落盘时 HEAD 已是 `299d699`（lead 的 test-only 旧探针期望同步；见 §5 与 §0）。本席未改 production/test、未 commit；仓内只新增本报告。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。`work`=`D:\all\项目\DSH工作区\work`，`runs`=`D:\all\项目\DSH工作区\runs`。
> 已读：FIDELITY_GATES 全文；USER_BUG_LEDGER §1 K01–K07、§6 V0–V9；WORLD5_SCOPE §0–§2.5 与 §3；W5_M1_R49..R89 现有全部轮次的标题/修法/残余；前 26 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..26}_{DATA,MECH,VISUAL}_R141.md` 的标题/FAIL/最终判定摘要（REVIEW25/26 DATA 与 REVIEW26 MECH 全文）；R89 完整 diff；PvZ `PvzpParticle.cpp:316-358,1077-1101`、`PvzpParticle.h:43-57`、`Attachment.cpp:727-740,592-650`、`Projectile.cpp:942-975,1223-1232`、`Plant.cpp:4658-4677`。

## 0. 结论（先给 lead）

**FAIL（数据 / 交互 / 预览席，第二十七轮；判定针对 1d38975）— 1 个新 FAIL：`REVIEW27-DATA-01`（低；仅旧回归探针期望层，不是 production 缺陷）。** R89 把 `P_09 PUFF_SHROOM` / `P_14 SCAREDY_SHROOM` 的枪口粒子 z 由 legacy 绝对 400000 改为源式行相对 `fireParticleRowZSlot=61` 后，只同步了 Core 测试，**没有同步两条旧真窗探针**的旧 400000 期望：`src/Dev/PuffFumeR60Probe.cs:344-346` 与 `src/Dev/ScaredySporeR61Probe.cs:325` 仍断言 `ZIndex==LevelLayerZ.TopParticle(591) && !ZAsRelative`。1d38975 上 fresh 实跑：**PuffFumeR60Probe 48/49（fail 1）实际 z=61、ScaredySporeR61Probe 33/34（fail 1）实际 z=361**；实测产品值本身已是正确源式行相对值。

- 该 FAIL 在落盘前已由 lead 的 **`299d699` test-only** 提交（只改上述两个旧探针 3 行，期望改为 `RowBandZ.At(row,61)` 且 `ZAsRelative=true`）关闭；本席在 299d699 上 fresh 重跑两旧探针：**PuffFumeR60Probe 49/0、ScaredySporeR61Probe 34/0**。故按 lead 要求：报告仍以 1d38975 为审定基线、原判 FAIL；当前 HEAD 上该项已修复，不需 production 返工。
- **R89 三项 production 修复本轮全部独立复验成立**（官方 R49 双窗 142/0 ×2 + 本席新 seed 20261227 的独立 800×600 探针 9/0）：① TORCHWOOD 把 SNOW_PEA 原位转 PEA 当刻立即杀 `snowpea_trail`（同 numeric Id、无 FadeOut/crossfade 增量、live0、Updates/TotalSpawned 冻结、之后 30 tick 不复现）；② flags41 的位语义正确：新粒子 age1 起、update20=[16,11,6,1]、`DONT_FOLLOW` bit5 使旧雪晶留在世界（91 对旧粒子 movedWithEmitter=0/notFollowed=91）；③ Puff/Scaredy muzzle z 真实节点为行相对 61 槽（官方 R49 实测 SNOW_PEA row1 puff z=161；本席独立实测 P_14 row2 z=261、P_09 row4 z=461，均 `ZAsRelative=true`，非 TopParticle591）。
- fresh 基线全绿：build exit0（0 errors）；Core **1951 passed / 0 failed / 0 skipped**；CoordinateGate PASS 202 files；LevelIdGate PASS 183 files；capability current；validate-data `levels=50 ... crossIssues=0`；1-1 selftest **239/0**；save golden **30/0**（既有 KNOWN-REJECT `2-5-whack-loot-r55` 仍在）。
- 全量数据 fresh 审计：50 关元数据/路由/波预算 **876** 条/88 旗波 mismatch=0；唯一 BAD 仍是与 R89 前完全相同的旧 `tall_nut_block imageFile particles/Star40.png not registered in images`（非新）；`particles.json` / `5-1.json` SHA-256 逐字未变，`actors.json` 只改 P_09/P_14 两行 z 字段。
- 标准 10 条旧回归 fresh 全 exit0（§7）。未跑 7 条 preview/data 扩展、未跑 HD/全屏/中文 5-1/听感/像素差分 → **UNVERIFIED，不计 PASS**（§8）。

## 1. 只读边界 / 改动范围

- `git log --oneline -2`（开工）：`1d38975` R89 → `883bb80` 第二十六轮 docs。`git diff --name-only HEAD~1 HEAD -- src/Data tests src/Dev`：`src/Data/GameData/actors.json`、`src/Dev/R49W5M1Probe.cs`、`tests/.../PuffFumeR60Tests.cs`、`tests/.../World5M1R87Tests.cs`；production 源另 `src/Actors/ParticleEffects.cs`、`src/Level/LevelRuntime.Particles.cs`、`src/Level/LevelRuntime.World3R118.cs`、`src/Actors/BattleProjectiles.cs`（注释）。
- `src/Data/GameData/actors.json`：`EDA403C5…E679E`（R88）→ `59A69D23D612F755C2329CD56CB534552596F776E9720245E93B95D0F9DC1C4F`（R89），仅 2 行替换：`:1117-1120` P_09 的 `fireParticleZIndex:400000` → `fireParticleRowZSlot:61`；`:1723-1726` P_14 同。P_06（`:770`）仍 `61`。
- `particles.json` SHA-256 `62E970C4DA50A87508D5D5621CC9519F4B19CEB5425B5F547AB0AC02A738DE4B`、`src/Data/Levels/5-1.json` SHA-256 `3E1D9977BEB6DA832104D85E83B5D6E80DE05F44C5A3448A6C5A8C0C12C048D8`，均与 review26 相同；R89 无 level/particle 数据变更。
- 本席脚本/日志/隔离 profile/scratch 均在仓外 `work\w5-review27-data-r141\` 与 `runs\w5rev27data_*`；`scratchproj/src` 由 HEAD 1d38975 src 镜像（1309 文件 SHA-256 diff=0 missing=0）再加本席 1 个新探针；对主仓无写入（落盘只新增本文件）。

## 2. 本轮 fresh 基线（`work\w5-review27-data-r141\run-baseline.ps1`，串行）

| 门禁 | 实测 | 日志（相对 `work\w5-review27-data-r141\`） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug` | exit0；**0 errors**（228 warnings） | `build.log` |
| Core tests | **1951 passed / 0 failed / 0 skipped** | `core.log` |
| CoordinateGate | PASS **202** files | `coordinate-gate.log` |
| LevelIdGate | PASS **183** files | `levelid-gate.log` |
| capability `--check` | `capability report is current` | `capability-check.log` |
| validate-data | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=9 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `validate-data.log` |
| 1-1 selftest | exit0；`passes=239 failures=0` | `selftest-1-1.log` |
| save golden | exit0；`GOLDEN SAVE SUMMARY pass=30 fail=0`（既有 KNOWN-REJECT `2-5-whack-loot-r55` 仍在） | `save-golden.log` |

console 汇总：`baseline-console.out`（BUILD/CORE/COORD/LEVELID/CAP/VALIDATE/SELFTEST/GOLDEN 全 exit=0）。

### 2.1 官方 R49W5M1Probe 双窗（fresh，1d38975）

| 窗 | 结果 | digest | 日志 |
| --- | --- | --- | --- |
| 800×600（`w5rev27data_r49_800`，含 fresh build，23.2 s） | VALUES **91/0**；SUMMARY **142/0**；exit0 | `9C054AD5209480E2` len1068 | `runs\w5rev27data_r49_800\run.log` |
| 1280×720 Wide（`w5rev27data_r49_1280`，-NoBuild，25.8 s） | VALUES **91/0**；SUMMARY **142/0**；exit0 | 同上 | `runs\w5rev27data_r49_1280\run.log` |

- 两窗 VALUES 逐值同：`potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`。
- 两窗 R49 R89 TORCH 逐值同（`run.log:2395`；SUMMARY `:2409`）：`shotStep=121 prId=1 shotProj=(104.93,265.7) trailAtShot alive=True updates=1 centerX=112.93 converted=True convStep=157 sameIdPea=True convPrId=PEA trailAliveAtConv=False trailFinishedAtConv=True liveAtConv=0 updatesAtConv=36 totalAtConv=7 frozen=True freezeUpdates=36 noReappear=True age20=[16,11,6,1] sawAge1=True pairs=91 movedWithEmitter=0 notFollowed=91 centerAdvance=303.03033 particleAdvance=108.844986`。
- R88 SNOWPEA 回归仍逐值同（`run.log:2240`）：`puffCenter=(109.6,278.7) puffZ=161 puffEmitters=2 puffDurs=20/20 puffDrawn=11 puffMissing=0 puffGoneTick=20 puffMaxSpawned=23 puffFreed=True trailCenterShot=(112.93,278.7) trailFollowCount=135 trailMaxUpdates=186 trailAgeAt20=0 trailGoneTick=186 trailUpdatesGone=187 trailFinished=True trailCrossFades=1`。

## 3. R89 三项修复的独立复验（本席新 seed / 新探针）

### 3.1 独立探针（仓外 scratch，seed=20261227，800×600，1d38975 源）
- 新探针：`work\w5-review27-data-r141\scratchproj\src\Dev\W5Review27DataProbe.cs/.tscn`；runner `work\w5-review27-data-r141\run-scratch27.ps1`；build `scratch-build.log`（0 errors）；最终日志 **`work\runs\w5rev27data_p800b\run.log`**，`R27D SUMMARY tag=w5rev27data_p800b seed=20261227 pass=9 fail=0`（`:206`）。
- 独立样本与官方 R49 不同处：seed=20261227；shotStep=177、convStep=213（shot→conv 仍 36 tick）；同一真实 5-1 LevelScene→Intro→Chooser(pool33, required6, 无 FLOWER_POT)→Battle(25 pots)→真实 `TryPlant`（`SNOW_PEA(0,1)` x40/`TORCHWOOD(2,1)` x200，均在预置盆）→真实 `Z_01@560 row1`；随后另一场景不重建、再真种 P_14(0,2) 与 P_09(0,4) 并对真实 Z_01 目标开火。

| 检 | 独立实测（`w5rev27data_p800b`，`:行`） | 结果 |
| --- | --- | --- |
| D1 数据 | `P_09 slot=61 z=45; P_14 slot=61 z=45; P_06 slot=61`（off 18/13 与 27/13、puff_shroom_muzzle 正确；legacy fallback 45≠400000） `:14-15` | PASS |
| D2 粒子数据 | systems=43、snowpea_trail flags41 duration20 spawnRate20、SNOW_PEA trail offset(8,13) `:16` | PASS |
| A0 真实 5-1 | poolSize=33 hasSnow/Torch/Puff/Scaredy=True hasFlowerPot=False required=6；cards 6；pots=25；snowX=40 torchX=200 `:96,164,172` | PASS |
| A1 shot | step177 id1 proj=(104.93,265.7)，trail=snowpea_trail center=(112.93,278.7)=proj+(8,13)，Updates=1，crossFadesAtShot=0 `:173-174` | PASS |
| A2 Torchwood 转换 | convStep=213，`sameIdPea=True convId=PEA`；当刻 `trailAliveAtConv=False finishedAtConv=True liveAtConv=0 updatesAtConv=36 totalAtConv=7`；之后 30 tick `frozen=True noReappear=True anySnowTrail=False`；`crossFades 0/0/0`（无 FadeOut 增量） `:175-176` | **PASS** |
| A3 flags41 | `age20=[16,11,6,1] sawAge1=True pairs=91 movedWithEmitter=0 notFollowed=91 centerAdvance=303.03033 particleAdvance=104.5339` `:177-178` | PASS |
| B1 P_14 SCAREDY row2 | 真实开火 step78，proj=(72.33,356)，muzzle node Center=(96,369)=spawn+(27,13)，**z=261**，`ZAsRelative=True`，live=6；legacy 400000 映射=591 `:192,194-195` | PASS |
| B1 P_09 PUFF row4 | 真实开火 step30，proj=(83.33,543)，muzzle Center=(98,556)=spawn+(18,13)，**z=461**，`ZAsRelative=True`，live=7 `:189,196-197` | PASS |

- **DONT_FOLLOW 双向核对**：旧粒子配对按 Age 递增（91 对）；累计 emitter center 前进 303.03033 px 而旧粒子自身仅前进 104.5339 px（场速度），没有任何一对随 emitter 整段平移（moved=0）。与官方 R49 的 91 对 / moved0 / notFollowed91 同构（官方 particleAdvance=108.844986；差来自本探针在转化前实际步进的粒子场相位/目标被固定，仅影响自身场漂移量汇总，不影响判定）。
- **Puff/Scaredy 动态条件的诚实说明**：5-1 是白昼且 chooser 池无 COFFEE_BEAN（pool 33），两者实际为 `Sleeping=true`；本席按 review26 同法在探针里把 `State.Sleeping=false` 强制唤醒（`awakeForced=True`，只改内存状态），随后走真实 `ShooterComponent`/`ReleaseShot`/`ActorEvent`/`ParticleEffectNode` 路径。自然夜晚关卡（2-7）由旧探针真实覆盖：1d38975 上 `PuffFumeR60Probe` 实测 Puff 行 0 muzzle `center=(174,135) z=61 live=6`；`ScaredySporeR61Probe` 实测 Scaredy 行 3 `center=(96,414) z=361 live=6`（即 §5 的旧期望失败行）；299d699 期望同步后二者 49/0、34/0。
- **探针自纠（非产品）**：首跑 `w5rev27data_p800` 的 B1 Scaredy 为 8 pass/1 fail：本席用 `FindChildren("*puff_shroom_muzzle*")` 只找到 1 个 muzzle 节点；原因是第二个粒子节点与原节点同名 `ParticleEffect_puff_shroom_muzzle_0` 冲突时被 Godot 自动改名为 **`@Node2D@26`**（不再含原名，最终日志 `:192` 可见）。改为按类型枚举 `ParticleEffectNode` 且 `State.Name=="puff_shroom_muzzle"` 过滤后，`p800b` 同时读到两个节点并逐一行 z 判定 PASS（9/0）。此点也解释 review26 的「节点同名复名」取到前一个节点的探针限制；不是产品问题，首跑不计 FAIL。

### 3.2 与源语义逐点对照（只读）

- `PvzpParticle.h:43-57`：bit5=`PARTICLE_PARTICLES_DONT_FOLLOW`、bit6=`PARTICLE_RANDOM_START_TIME`；`PvzpParticle.cpp:357-358` 随机起始 age 用 `PARTICLE_RANDOM_START_TIME`（bit6）；R89 `ParticleEffects.cs:824` 用 `Bit(def.ParticleFlags,6)`，`Translate` `:380-398` 只移动中心/发射器、bit5 时不平移既有粒子，与 `PvzpParticle.cpp:1083-1101 SystemMove` 一致。
- 更新顺序：源 `Projectile::Update` `Projectile.cpp:973-974` → `AttachmentUpdateAndMove` `Attachment.cpp:727-740` 先 `Attachment::Update`（粒子系统 Step）再 `SetPosition`（SystemMove）；R89 `LevelRuntime.Particles.cs:181-240` 的 attached 分支先 `trail.State.Step()`（已 spawn 的粒子用旧中心），再 `Translate(target−center)`，一致。`KillProjectileTrail` `:75-92` 由 `LevelRuntime.World3R118.cs:97` 在 `ConvertTo(peaDefinition)` 前调用，并只做 `KillImmediately()`+List 移除（`ParticleEffects.cs:415-426`），无 TriggerCrossFade → 对齐 `Projectile.cpp:1223-1231` 的 `AttachmentDie(mAttachmentID)` → `Attachment.cpp:592-650` → `PvzpParticle.cpp:316-326 ParticleSystemDie`。
- `Plant.cpp:4668-4677` 的 Puff/Scaredy 均 `MakeRenderOrder(RENDER_LAYER_LAWN_MOWER,mRow,1)` → `RowBandZ.At(row,61)`；R89 `actors.json:1120,1726` 行相对 slot61（无 400000）、`ActorSimulation.cs:1560-1565` 选择 row 槽；实际节点 z=61/261/361/461 且 `ZAsRelative=true`（行带内，在 mower 与 particle 之间）。

## 4. 全量数据独立审计（fresh，`work\w5-review27-data-r141\audit.js` 等）

- `audit-summary.txt`：`TOTAL=50 schema={"2":8,"3":42} capTrue=41 capFalse=1 capMissing=8 routable=41 [1-1..5-1] pending=5-2,…,5-9 levelsWithBudgets=49 budgets=876 flagWaves=88 BAD=1`。唯一 BAD = 旧 `particle tall_nut_block imageFile particles/Star40.png not registered in images`，与 review26 原文相同且 `particles.json` 本轮零改动（旧账，不新报）。
- 每关 file/index/area/nextLevel、cap 边界（1-1..5-1 routable=41、5-2..5-9 cap 缺失=8、5-10 cap=false）、chooser 池去重/引用真实植物、allowedZombies 引用真实僵尸：全 0 异常。`level-table.txt` 50 行。
- 49 个有预算关卡全部波次不变量（base=floor(i/3)+1、旗波 plainNormals=min(base,8)、pointsAfterFlag=trunc(base*2.5)−plain−1、afterMultiplier=trunc(afterFlag*mult)、flagWaves⇔isFlag、intro 规则、missingZombies 仅末波、FLAG_ZOMBIE 仅旗波）**MISMATCH=0**；这一遍重跑与 review26 数值一致。
- `refs-summary.txt`：`fire=3 trail=3`（P_06/P_09/P_14 muzzle；SCAREDY_PUFF/PUFF/SNOW_PEA trail）全在 particles.systems；47 images 全在 assets_local（missingImages=[]）。`missingRefs=[actors.zombies[17].digger.headLightParticle=zombie_headlight NOT in particles.systems]` 为 W4 既有未用字段（前轮旧账，不新报）。
- `particle-compare.js` 重跑：snowpea_puff/snowpea_trail 2 emitters 与提取源 JSON 逐键全等（0 diff）；systems=43。`old-new-compare.js`：41→43 只新增这两系统；旧 41 systems 无改动。`src-images.js`：源 image 映射 unresolved=[]。

## 5. 新 FAIL：`REVIEW27-DATA-01` — R89 改对 muzzle z 后两条旧真窗探针仍固化旧 400000 期望

### 5.1 事实与证据（1d38975）
- 数据/生产侧：R89 `actors.json` P_09/P_14 去掉 `fireParticleZIndex:400000`，改 `fireParticleRowZSlot:61`；Core `PuffFumeR60Tests.cs:86-90,267-270` 已同步为 `RowBandZ.At(row,61)` 且 `!=400000`（Core 1951/0）——**生产值与源一致**（本席 §3 实测 z=61/361/261/461 relative）。
- 旧探针未同步（1d38975）：
  - `src\Dev\PuffFumeR60Probe.cs:344-346`：标题仍 `z=LevelLayerZ.TopParticle=591`，断言 `muzzleNodes[0].ZIndex == LevelLayerZ.TopParticle && !muzzleNodes[0].ZAsRelative`。
  - `src\Dev\ScaredySporeR61Probe.cs:325`：同样 `ZIndex == LevelLayerZ.TopParticle && !ZAsRelative`。
- fresh 实跑（1d38975，800×600，隔离 profile，-NoBuild）：
  - `runs\w5rev27data_pufffume_r60\run.log:135`：`PUFFFUME R60 FAIL real muzzle … z=LevelLayerZ.TopParticle=591 … | center=(174,135) z=61 live=6 total=6`；`:184`：`PUFFFUME R60 SUMMARY checks=49 pass=48 fail=1`，exit=1。
  - `runs\w5rev27data_scaredy_r61\run.log:139`：`SCAREDYR61 FAIL … z45 … | nodes=1 center=(96,414) expect=(96,414) z=361 live=6 total=6`；`:164`：`SCAREDYR61 SUMMARY checks=34 pass=33 fail=1`，exit=1。
- 这两条是**旧期望错误固化**（W4 R16 把 Puff/Scaredy muzzle 当 source TOP 的旧读法），R89 只改了 Core，漏改这两条旧真窗探针，属 G7 旧回归未全绿。非 R89 production regression；仅 probe/test 层，严重度低。

### 5.2 纠正与关闭
- lead `299d699`（test-only，`src/Dev/PuffFumeR60Probe.cs`、`src/Dev/ScaredySporeR61Probe.cs` 共 3 行）：两处期望改 `RowBandZ.At(row,61)` 且 `ZAsRelative==true`（Puff 用 `puffProj.Row`、Scaredy 用 `firstSpore.Row`）。
- 本席在 299d699 上 fresh 重跑（-NoBuild，800×600）：`runs\w5rev27data_pufffume_r60_fixed\run.log` → `PUFFFUME R60 SUMMARY checks=49 pass=49 fail=0`，exit0；`runs\w5rev27data_scaredy_r61_fixed\run.log` → `SCAREDYR61 SUMMARY checks=34 pass=34 fail=0`，exit0。两者均 5.5 s/3.7 s。
- **结论**：`REVIEW27-DATA-01` 在审定 HEAD 1d38975 上成立（FAIL），当前 HEAD 299d699 已只改测试期望关闭；无需 production 修改。除此之外本轮未发现其它新 FAIL（production 或旧回归）。

## 6. 旧 golden / 标准旧回归（fresh，1d38975，串行，隔离 profile）

- save golden：**30 pass / 0 fail**（`work\w5-review27-data-r141\save-golden.log`；既有 `GOLDEN SAVE KNOWN-REJECT id=2-5-whack-loot-r55` 仍打印，同前 26 轮，非新问题）。1-1 selftest **239/0**；validate-data 见 §2。
- 标准 10 条（`run-oldreg27.ps1` → `oldreg-console.out`，全 exit=0）：

| 探针（tag `w5rev27data_*`） | 本轮摘要 |
| --- | --- |
| R80CoinRenderProbe（`r80_800`） | `checks=47 pass=47 fail=0` |
| R74PunctZProbe --case=all（`r74_800`） | `checks=262 pass=262 fail=0` |
| R105LimbCoordsProbe --case=all（`r105_800`） | `checks=51 failures=0` |
| R60SunCardProbe（`r60_800`） | `checks=71 failures=0 skipped=0 windowed=True` |
| R92GraveCoinProbe（`r92_800`） | `checks=19 pass=19 fail=0` |
| R72CoinClickProbe（`r72_800`） | `checks=67 pass=67 fail=0` |
| R66CoinsProbe（`r66_800`） | `checks=48 pass=48 fail=0` |
| R139HealthOverlayProbe（`r139_800`） | `pass=160 fail=0 seed=20261213` |
| R120ProgressZProbe zh-CN（`r120zh_800`） | `level=3-1 locale=zh-Hans pass=50 fail=0` |
| SunflowerR21LiveProbe（`sun21c_800`） | `checks=22 failures=0` |

- **定向旧真窗回归（R89 直接受影响）**：1d38975 上 PuffFumeR60Probe 48/49、ScaredySporeR61Probe 33/34（即 §5 FAIL）；299d699 后 49/0、34/0。其余标准 10 条全绿。
- 旧回归探针轮次没有发现其它新 FAIL。`run-extra27.ps1`（preview/data 7 条）本轮未跑，记 UNVERIFIED（§8）。

## 7. 未跑 / UNVERIFIED / 诚实边界

- 未跑 7 条 preview/data 扩展旧回归（R175EndToEndProbe、PreviewRngR45Probe、R129PoolPreviewProbe、R119PreviewHintProbe zh-CN、R131HitFxLayerProbe、R134ProjectileRowLayerProbe、R159World4Level410Probe）→ **UNVERIFIED**，不计 PASS。
- 未跑 HD=true、全屏/1920、5-1 zh-CN、音频听感/波形、像素 diff（本轮数据/交互/预览席；R49/探针均 `--mute`，未录屏）。
- 独立探针只 800×600 单 seed（20261227，新种子）；1280×720-Wide 只由官方 R49 双窗覆盖。Puff/Scaredy 白昼 5-1 需强制 `Sleeping=false` 才开火（5-1 卡池无 COFFEE_BEAN），自然夜晚路径由 2-7 旧探针实测。
- 5-2..5-10 仍 pending（5-10 cap=false）；未作已验。未在本轮重新全扫旧 50 关逐关真窗。
- R89 修改 `Translate` 对 bit5 的既有系统（puff_shroom_trail、zamboni_smoke/tire、digger_tunnel 等）按源语义同样生效；本轮未逐一重跑这些旧系统旧探针（仅标准 10 条与 R89 定向；`PuffFumeR60Probe` 的 old trail 断言仍通过，48/49 唯一 fail 是 muzzle z 旧期望）。未证部分不写成 PASS。

## 8. 证据索引（均相对 `D:\all\项目\DSH工作区\`）

- 基线：`work\w5-review27-data-r141\{run-baseline.ps1, baseline-console.out, build.log, core.log, coordinate-gate.log, levelid-gate.log, capability-check.log, validate-data.log, selftest-1-1.log, save-golden.log}`。
- 官方 R49 双窗：`runs\w5rev27data_r49_{800,1280}\run.log`（`:2395` R89 TORCH、`:2240` R88 SNOWPEA、`:2409` SUMMARY 142/0、`:257` digest）；console `work\w5-review27-data-r141\r49-console.out`。
- 独立探针：`work\w5-review27-data-r141\scratchproj\src\Dev\W5Review27DataProbe.cs/.tscn`（scratch 源对 HEAD 1d38975 diff=0）；runner `run-scratch27.ps1`；build `scratch-build.log`；最终日志 `runs\w5rev27data_p800b\run.log`（`:173-178` snow/trail，`:192-197` spore muzzle，`:206` SUMMARY 9/0）；首跑自纠 `runs\w5rev27data_p800\run.log`（B1 命中同名被自动改名的节点问题，不计产品 FAIL）。
- 新 FAIL 两旧探针：`runs\w5rev27data_pufffume_r60\run.log:135,184`；`runs\w5rev27data_scaredy_r61\run.log:139,164`；299d699 后 `runs\w5rev27data_pufffume_r60_fixed\run.log`（49/0）、`runs\w5rev27data_scaredy_r61_fixed\run.log`（34/0）。
- 全量数据：`work\w5-review27-data-r141\{audit.js, audit-summary.txt, level-table.txt, refs-summary.txt, audit-console.txt, particle-compare.js/out, old-new-compare.js/out, src-images.js/out, particles-r87.json}`；`actors-prev.json` 为 HEAD~1 的 actors.json。
- 标准旧回归：`work\w5-review27-data-r141\{run-oldreg27.ps1, oldreg-console.out, run-extra27.ps1, run-sun21.ps1}`；各日志 `runs\w5rev27data_{r80_800,r74_800,r105_800,r60_800,r92_800,r72_800,r66_800,r139_800,r120zh_800,sun21c_800}\run.log`。
- 源锚点（PvZ）：`PvzpLib\PvzpParticle.h:43-57`；`PvzpLib\PvzpParticle.cpp:316-326,357-358,1083-1101`；`PvzpLib\Attachment.cpp:592-650,727-740`；`Lawn\Projectile.cpp:942-975,1223-1231`；`Lawn\Plant.cpp:4658-4677`。
- 项目锚点（1d38975）：`src\Actors\ParticleEffects.cs:380-398,415-426,824`；`src\Level\LevelRuntime.Particles.cs:75-92,181-240`；`src\Level\LevelRuntime.World3R118.cs:97`；`src\Data\GameData\actors.json:770,1120,1726`；`src\Actors\ActorSimulation.cs:1555-1565`；旧探针 `src\Dev\PuffFumeR60Probe.cs:344-346`，`src\Dev\ScaredySporeR61Probe.cs:325`。

**最终判定（第二十七轮数据 / 交互 / 预览席，审定 HEAD 1d38975）：FAIL — 1 个新 FAIL `REVIEW27-DATA-01`：R89 改对 P_09/P_14 muzzle z 为行相对 slot61 后未同步旧真窗探针 PuffFumeR60Probe（48/49，期望旧 TopParticle591，实际 z=61）与 ScaredySporeR61Probe（33/34，旧 591，实际 z=361）；纯旧探针期望层，非 production 回归。R89 三项 production 修复经官方 R49 双窗 142/0 ×2 与本席新 seed 独立探针 9/0 全部独立复验成立；fresh 基线/Core 1951/0/golden30/0/selftest239/0/validate/gates/capability 与全数据审计、标准旧回归 10 条全绿；7 条 preview 扩展未跑记 UNVERIFIED。该 FAIL 已由 lead 299d699 test-only 修复并在其上重跑 49/0、34/0 关闭。**
