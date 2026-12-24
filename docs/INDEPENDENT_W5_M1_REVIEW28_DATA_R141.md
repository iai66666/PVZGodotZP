# W5-M1 第二十八轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：fresh `w5-review28-data`（第二十八轮独立只读；未参与 R49–R90 制作，也未参与前 27 轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review28`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`e5b615c48bdda0c59322ad7785edaecac57ba9d7`（e5b615c，R90 detached-trail 命中 tick 修）。开工、基线、R49 双窗、独立探针与 19 条旧回归期间 `git status --porcelain` 为空；本席未改 production/test、未 commit；仓库内只新增本文件。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。`work`=`D:\all\项目\DSH工作区\work`，`runs`=`D:\all\项目\DSH工作区\runs`。
> 已读：FIDELITY_GATES 全文；USER_BUG_LEDGER §1 K01–K07、§6 V0–V9；WORLD5_SCOPE §0–§2.5 与 §3；W5_M1_R49..R90 全部轮次标题/修法/残余（R88–R90 全文）；前 27 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..27}_{DATA,MECH,VISUAL}_R141.md` 的结论/FAIL 摘要（REVIEW27 三份全文；REVIEW27-DATA 的 299d699 关闭记录）；`git show e5b615c` 与 `git diff 1d38975..HEAD` 全部；PvZ `PvzpLib\EffectSystem.cpp:101-114`、`Lawn\Projectile.cpp:266-278,942-975,1154-1166`、`PvzpLib\Attachment.cpp:727-743,899-911`。

## 0. 结论（先给 lead）

**PASS（数据 / 交互 / 预览席，第二十八轮；审定 HEAD e5b615c）— 0 个新 FAIL。**

- **R90 唯一 production 改动独立复验成立**（`src\Level\LevelRuntime.Particles.cs:104-107,204-207,232-240,550`：detach 当 tick 记 `DetachedAtBattleTick`，`AdvanceProjectileTrails` 对同 tick detach 的 trail 跳过尾部 `Step`；attached 分支不动）：
  - 官方 `R49W5M1Probe` fresh 双窗各 **143 pass / 0 fail**、VALUES 91/0、digest 同 `9C054AD5209480E2` len1068：`hitTick=136 preHitUpdates=136 updatesAtHit=136 crossFadeAgeAtHit=0 crossFades=1 goneTick=187 removedAfterHit=51 updatesAtGone=187`（800 与 1280-Wide 逐值同）。
  - 本席仓外新探针 `W5Review28DataProbe`（新 seed **20261228**，800×600 与 1280×720-Wide 各 **20 pass / 0 fail**）以新角度复验：① 纯 `ParticleEffectState`（snowpea_trail、puff_shroom_trail 两系统）After 14 Step → TriggerCrossFade arm 当刻 Updates 不变 / maxCrossFadeAge=0 → Step+1..+50 恰 age1..50 → Step+51 Finished/live0；② 真 5-1 `SNOW_PEA` HIT（pre 58→at-hit 58、fadeAge0、fades+1、hit+51 移除）；③ **首次真窗实测的 PUFF_SHROOM 命中路径**（puff_shroom_trail；31→31、fadeAge0、hit+51 移除）；④ **首次真窗实测的 PUFF age-75 自然耗尽**（ExpiredAfterMotion 分支；preUpdates74→74、fadeAge0、expiry+51 移除）；⑤ **首次真窗实测的 SCAREDY_PUFF 直飞出界**（straight spore x>800 expiry 分支；219→219、fadeAge0、expiry+51 移除）。三类 detach 路径当 tick 均未 Step，之后逐 tick CrossFadeAge=1..50 且 TotalSpawned 冻结，+51 Finished/live0/移除 —— 与源 tick 序一致。
- **数据无变化**：`git diff 1d38975..HEAD -- src/Data` 为空；`actors.json` SHA-256 `59A69D23D612F755C2329CD56CB534552596F776E9720245E93B95D0F9DC1C4F`、`particles.json` `62E970C4DA50A87508D5D5621CC9519F4B19CEB5425B5F547AB0AC02A738DE4B`、`5-1.json` `3E1D9977BEB6DA832104D85E83B5D6E80DE05F44C5A3448A6C5A8C0C12C048D8`，与 review27 逐字相同。全量 50 关审计与 review27 同值（876 条波预算 / 88 旗波 mismatch=0；唯一旧 BAD 与旧 missingRef 不是新问题，§5）。
- **fresh 基线全绿**：build exit0（0 errors）；Core **1952 passed / 0 failed / 0 skipped**；CoordinateGate **PASS 202 files**；LevelIdGate **PASS 183 files**；capability current；validate-data exit0 **levels=50 … crossIssues=0**；1-1 selftest **239 pass / 0 fail**；save golden **30 pass / 0 fail**（既有 KNOWN-REJECT `2-5-whack-loot-r55` 仍在）。
- **旧回归 fresh 19 条全部 exit0**：标准 12 条（标准 10 条 + 因 R89/R90 受影响的 TGT R60 PuffFume 49/0、R61 Scaredy 34/0）+ 7 条 preview/data 扩展（review27 记 UNVERIFIED 的 R175、PreviewRngR45、R129PoolPreview、R119PreviewHint、R131HitFxLayer、R134ProjectileRowLayer、R159World4Level410）本轮补跑全绿（§6）。
- 本席首跑探针有 1 条**本席 oracle 误写**（把本地化的 `rt.HouseLabel` 当数据 textKey）：`runs\w5rev28data_p800\run.log` B0 FAIL，实际数据 `Definition.Intro.HouseLabel.TextKey=="PLAYERS_ROOF"` 正确；仅改仓外探针这一断言后 `p800b`/`p1280` 各 20/0。不是产品缺陷（§4.1）。
- 未跑/UNVERIFIED 见 §8：未做音频听感、HD/全屏/1920、5-2..5-10 真窗、全 50 关逐关真窗、全部历史独立探针；不把这些写成 PASS。

## 1. 只读边界 / 改动范围（1d38975..e5b615c）

- `git log -1` = `e5b615c fix(w5-m1): round-90 — detached trail skips its hit tick Step; fade ends hit+51`；`head.txt` 同值，`status-before.txt` 0 字节。
- 1d38975→HEAD 的 10 个文件：docs 5（REVIEW27 三份、W5_M1_R89 指针 2 行、W5_M1_R90 新 57 行）；`src\Dev\R49W5M1Probe.cs`（R90 新检查 +24）；`src\Level\LevelRuntime.Particles.cs`（R90 +16，唯一 production 变化）；`tests\PVZGodotZP.Core.Tests\World5M1R87Tests.cs`（+46）；`src\Dev\PuffFumeR60Probe.cs`、`src\Dev\ScaredySporeR61Probe.cs`（299d699 test-only 期望同步）。**`src\Data` 0 改动**。
- R90 production 实为：新增 `ProjectileTrailState.DetachedAtBattleTick`（默认 −1）；`DetachProjectileTrail` 与 `AdvanceProjectileTrails` 的 owner-null arm 写 `BattleTick`；detached 分支在 `State.Step()` 前 `continue`。`BattleTick++` 在 `LevelRuntime.Advance.cs:139-142` 先于 `UpdateBattle`，故下一 tick 值必不同、不会连续跳过；attached 分支（`:193-231`）未动；`UpdateProjectiles` 末尾仍调 `AdvanceProjectileTrails`（`LevelRuntime.Update.cs:627`）。
- 本席全部脚本/日志/隔离 profile/仓外 scratch 都在 `work\w5-review28-data-r141\` 与 `runs\w5rev28data_*`、`appdata\w5rev28data_*`；`scratchproj\src` 由 HEAD src 镜像（robocopy /MIR；assets_local 同），只新增 `src\Dev\W5Review28DataProbe.cs/.tscn`；主仓无写入（落盘只新增本文件）。

## 2. 本轮 fresh 基线（`work\w5-review28-data-r141\run-baseline.ps1`，串行）

| 门禁 | 实测（e5b615c） | 日志（相对 `work\w5-review28-data-r141\`） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug` | exit0；0 errors（console `BUILD EXIT=0`） | `build.log`、`baseline-console.out` |
| Core tests | **1952 passed / 0 failed / 0 skipped**（16 s） | `core.log:4` |
| CoordinateGate | **PASS 202 files** | `coordinate-gate.log` |
| LevelIdGate | **PASS 183 files** | `levelid-gate.log` |
| capability `--check` | `capability report is current` | `capability-check.log` |
| `--validate-data` | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=9 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `validate-data.log:11` |
| 1-1 selftest | exit0；`passes=239 failures=0` | `selftest-1-1.log:1379` |
| save golden | exit0；`GOLDEN SAVE SUMMARY pass=30 fail=0`（KNOWN-REJECT `2-5-whack-loot-r55` 同前） | `save-golden.log:31-32` |

## 3. 官方 R49W5M1Probe 双窗（fresh，e5b615c，-NoBuild）

| 窗（tag） | 结果 | digest / 证据 |
| --- | --- | --- |
| 800×600 `w5rev28data_r49_800`（exit0, 19.5 s） | VALUES **91/0**；SUMMARY **143/0** | digest `9C054AD5209480E2 len1068`（`run.log:257`）；VALUES `:535`；SUMMARY `:2411`；META `:3080` |
| 1280×720-Wide `w5rev28data_r49_1280`（exit0, 27.0 s） | VALUES **91/0**；SUMMARY **143/0**；同 digest | `run.log:257,535,2411`；META `:3077` |

- 双窗 VALUES 逐值同：`potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`。
- **R90 新检查**（双窗同，`:2243`）：`hitTick=136 preHitUpdates=136 updatesAtHit=136 crossFadeAgeAtHit=0 crossFades=1 goneTick=187 removedAfterHit=51 updatesAtGone=187`。即 28 轮前（REVIEW27-VIS-01）的 `58→59` / fadeAge1 / remove50 已变为 `136→136` / fadeAge0 / remove51。
- 旧 R88 SNOWPEA 行仍保留正确生命周期（`:2240`）：`puffZ=161 puffDrawn=11 puffMissing=0 puffGoneTick=20 trailFollowCount=135 trailMaxUpdates=186 trailAgeAt20=0 trailGoneTick=187 trailUpdatesGone=187 trailFinished=True trailCrossFades=1`。R89 TORCH（`:2397`）仍 `convStep=157 sameIdPea=True trailAliveAtConv=False trailFinishedAtConv=True liveAtConv=0 updatesAtConv=36 totalAtConv=7 frozen=True noReappear=True age20=[16,11,6,1] pairs=91 movedWithEmitter=0 notFollowed=91`。R89/R88 未回归。

## 4. 本席独立探针（仓外 scratch；新 seed 20261228；800 与 1280-Wide 各 20/0）

源码：`work\w5-review28-data-r141\scratchproj\src\Dev\W5Review28DataProbe.cs` + `.tscn`；runner `work\w5-review28-data-r141\run-scratch28.ps1`；scratch build `work\w5-review28-data-r141\scratch-build.log`（0 errors，150 warnings）。日志：`runs\w5rev28data_p800b\run.log`（exit0，6.4 s，`:519` SUMMARY 20/0）、`runs\w5rev28data_p1280\run.log`（exit0，5.2 s，`:519` SUMMARY 20/0）。窗口：800 `window=800x600 visible=800x600 offset=(0,0)`；wide `window=1280x720 visible=1066x600 offset=(133,0)`。

### 4.1 新角度与独立 oracle

1. 用 **新 seed 20261228** 走真实 LevelScene→Intro→Chooser→Battle（真 `TryPlant`、真预置盆、真 `rt.Step()`+`SyncVisualFrame`），不用 R49 的默认 seed。
2. **PUFF_SHROOM 真实 HIT 路径**（`puff_shroom_trail` 同一 runtime 分支的另一用户；review27 只实测 SnowPea hit，明记 Puff 未测）——2-7 夜关真实选卡/种植/Puff 射击/Z_01@+150。
3. **PUFF MOTION_PUFF age-75 自然耗尽**（`ExpiredAfterMotion`→`DetachProjectileTrail` 的另一个调用点，`LevelRuntime.Update.cs:531-536`）——射击后立刻 Shovel 掉目标，让孢子无碰撞活到 age75。
4. **SCAREDY_PUFF 直飞出界 expiry**（`Projectile.cpp:274` 界）——真实 2-7 SCAREDY_SHROOM(0,3)→SCAREDY_PUFF，射击后去掉目标，看它飞到界外。
5. 不是只看移除 tick：逐 tick 验证 FadeOut 的 **CrossFadeAge 1..50** 与 **Updates 每 tick +1**、TotalSpawned 冻结、+51 Finished/live0/移除，并验证 attached 存活期间每 tick 仍恰好 Step 一次（Bounds 前的旧行为不回归）。
6. 纯状态（shipped particles.json）与真窗两条路都独立测；每个窗只 print 一份 OBS 值供对照。
7. 同一次真窗 boot 顺带核 5-1 数据（chooser pool 33 / 无 FLOWER_POT / required6 / pots25 / streetTypes [Z_01,Z_02,Z_21] / capacity10 / textKey PLAYERS_ROOF）。

### 4.2 实测结果（p800b 与 p1280 同值，除注明的 wide E 外）

| 组 | 实测（两窗同值；行号为 `runs\w5rev28data_p800b\run.log`） | 结果 |
| --- | --- | --- |
| A 纯状态 snowpea_trail | 14 Step live2；TriggerCrossFade=true；arm 时 Updates=14 不变、maxCrossFadeAge=0；after50=64 Finished=False；+51 Updates=65 Finished=true live0 total 2→2 | PASS（`:16`） |
| A 纯状态 puff_shroom_trail | 同值：pre14 / after50=64 / after51=65 / live0 / total2→2 | PASS（`:17`） |
| B0 真实 5-1 预览/选卡数据 | pool=33 hasFlowerPot=False required=6 pots=25 street=[Z_01,Z_02,Z_21] cap=10 houseKey=PLAYERS_ROOF phase=Battle | PASS（`:165`） |
| B2 真 SNOW_PEA 首发 | shotStep=60 id1 proj=(104.93,265.7)；snowpea_trail Updates=1，center=proj+(8,13) | PASS（`:171-172`） |
| B3 真 SNOW_PEA HIT tick | hitStepAfterShot=57；preHitUpdates=58 → updatesAtHit=58（+0）；maxCrossFadeAgeAtHit=0；fades 0→1；hits 0→1；liveAtHit=4；totalAtHit=11 | PASS（`:174-175`） |
| B4 attached 每 tick 恰 Steps 一次 | 存活期间 Updates 每 tick +1、无 crossfade | PASS（`:176`） |
| B5 FadeOut 逐 tick / 移除 | hit+1..+50 fadeAge=1..50 且 Updates+1；hit+51 移除；finalUpdates=109；Finished/live0；total 11→11 | **PASS（`:177`）** |
| C2 真 PUFF 首发（2-7 夜） | shotStep=143 id1 proj=(243.33,220)；puff_shroom_trail Updates=1，center=proj+(13,13) | PASS（`:282-283`） |
| C3 真 PUFF_SHROOM HIT | hitStepAfterShot=30；preAge=31；preHitUpdates=31→31；maxCrossFadeAge=0；fades0→1；hits0→1；live=4；total=6 | PASS（`:285-286`） |
| C4 PUFF hit 之后 FadeOut | 逐 tick fade1..50；hit+51 移除；finalUpdates=82；Finished/live0；total 6→6 | PASS（`:287`） |
| D2 真 PUFF age-75 EXPIRY | preAge=74→ageAtExpiry=75；hits 0→0（未命中）；preUpdates=74→74；maxCrossFadeAge=0；fades0→1；live=4；present=True | PASS（`:392-393`） |
| D3 PUFF expiry 之后 FadeOut | expiry+51 移除；base74→final125；逐 tick fade1..50；Finished/live0 | PASS（`:394`） |
| E2 真 SCAREDY_PUFF 出界 EXPIRY（800） | preX=798.270508 age=220；hits0→0；preUpdates219→219；maxCross=0；fades0→1；live4 | PASS（`:502-503`） |
| E3 Scaredy expiry 之后 FadeOut（800） | expiry+51 移除；219→270；Finished/live0 | PASS（`:504`） |
| E2/E3 wide（1280） | preX=894.841003 age=249；pre248→248；expiry+51 移除；final299；其余同构；同 PASS | PASS（`p1280 run.log:502-504`） |

- p1280 除窗口行与上面注明的 wide E 值外，所有 R28D 行归一化后与 p800b 逐行相同（A/B/C/D 与 800 完全同值）。
- **wide E 值差为既有用户要求的宽屏行为（J13）**：`LevelRuntime.Modes.cs:107-118` 的 `ProjectileWindow` 由 `LevelScene` 按真实可见世界右界传入；`ActorDefinitions.cs:2235-2240` 注释 4:3=800、16:9 visible-world right+50=983。故 16:9 下 Scaredy 直飞弹在可见区外延后才 expiry（x=894.84 vs 4:3 x=798.27）是 **USER_BUG_LEDGER J13“宽屏子弹消失点右延”**；不是本轮新 FAIL，也不把它当“双窗逐值同”的 PASS。B/C/D 的“宽屏同值”成立。
- **未触达的分支**：`AdvanceProjectileTrails` 的 `owner is null` arm 在本轮真实流程中未走到：真实带 trail 的 3 个弹（SNOW_PEA/PUFF/SCAREDY_PUFF）的离开路径只有 `DetachProjectileTrail`（hit / ExpiredAfterMotion / FirePea）与 Torchwood 的 `KillProjectileTrail`；lobbed 弹（`:476-526`）无 trailParticle（actors.json 仅 `:17,49,87` 三个 trail）。该分支只作静态阅读（与 hit/expiry 共用同一 skip），**未算 PASS / 记 UNVERIFIED**。

### 4.3 首跑自纠（不是产品 FAIL）

- `runs\w5rev28data_p800\run.log`（首跑）：`R28D SUMMARY … pass=19 fail=1`；唯一 FAIL B0 是本席把 `rt.HouseLabel`（运行时本地化后的玩家 house 名 `W5R28DSnow's House`）误当 textKey 与 `PLAYERS_ROOF` 比较。数据字段 `Definition.Intro.HouseLabel.TextKey` 实为 `PLAYERS_ROOF`、其余 B0 条件全真。只改仓外探针对 `intro?.HouseLabel?.TextKey` 判定后重新 build（0 err）→ `p800b` 20/0、`p1280` 20/0。首跑日志保留可核。

## 5. 全量数据审计（fresh，`work\w5-review28-data-r141\audit.js`）

- `audit-summary.txt`：`TOTAL=50 schema={"2":8,"3":42} capTrue=41 capFalse=1 capMissing=8 routable=41 [1-1..5-1] pending=5-2,5-3,5-4,5-5,5-6,5-7,5-8,5-9 levelsWithBudgets=49 budgets=876 flagWaves=88 BAD=1`。唯一 BAD = 旧 `particle tall_nut_block imageFile particles/Star40.png not registered in images`（review27 原文相同；particles.json hash 未变，非新）。`level-table.txt` 50 行；index/area/nextLevel/cap 边界/chooser 池去重与真实植物/allowed 真僵尸引用全部 0 异常。
- 49 个有预算关全部波次不变量（base=floor(i/3)+1；flag plainNormals=min(base,8)；pointsAfterFlag=trunc(base*2.5)−plain−1；pointsAfterMultiplier=trunc(×mult)；flagWaves⇔isFlag；intro 规则；missingZombies 仅末波；FLAG_ZOMBIE 仅旗波）**MISMATCH=0**（与 review27 一致；本轮数据零改动）。
- `refs-summary.txt`：`fire=3 trail=3`（P_06/P_09/P_14 muzzle；SCAREDY_PUFF/SNOW_PEA/PUFF trail）、images=47、missingImages=[]；`missingRefs=[actors.zombies[17].digger.headLightParticle=zombie_headlight NOT in particles.systems]` 为 W4 既有未用字段（旧账，非新）。真实 5-1 数据另由 §4.2 B0 的 LevelRuntime 实测复核（pool33 / 六卡 / 25 盆 / 街景 3 类）。
- 数据 hash 见 §0；`git diff 1d38975..HEAD -- src/Data` 输出为空。

## 6. 旧 golden / 旧回归（fresh，e5b615c，隔离 profile，串行）

- save golden **30/0**、1-1 selftest 239/0、validate-data 见 §2。既有 KNOWN-REJECT `2-5-whack-loot-r55` 仍打印，同前 27 轮，非新。
- **标准 12 条**（`run-oldreg28.ps1` → `oldreg-console.out`；全 exit0；日志 `runs\w5rev28data_<tag>\run.log`）：

| 探针（tag） | 本轮摘要（行号） |
| --- | --- |
| R80CoinRenderProbe（`r80_800`） | checks=47 pass=47 fail=0（:231） |
| R74PunctZProbe `--case=all`（`r74_800`） | checks=262 pass=262 fail=0（:2768） |
| R105LimbCoordsProbe `--case=all`（`r105_800`） | checks=51 failures=0（:175） |
| R60SunCardProbe（`r60_800`） | checks=71 failures=0 skipped=0 windowed=True（:394） |
| R92GraveCoinProbe（`r92_800`） | checks=19 pass=19 fail=0（:371） |
| R72CoinClickProbe（`r72_800`） | checks=67 pass=67 fail=0（:928） |
| R66CoinsProbe（`r66_800`） | checks=48 pass=48 fail=0（:48798） |
| R139HealthOverlayProbe（`r139_800`） | pass=160 fail=0 seed=20261213（:873） |
| R120ProgressZProbe zh-CN（`r120zh_800`） | level=3-1 locale=zh-Hans pass=50 fail=0（:203） |
| SunflowerR21LiveProbe（`sun21c_800`） | checks=22 failures=0（:144） |
| **PuffFumeR60Probe**（`pufffume_r60`，R89/R90 直接影响） | **checks=49 pass=49 fail=0**（:184） |
| **ScaredySporeR61Probe**（`scaredy_r61`，R89/R90 直接影响） | **checks=34 pass=34 fail=0**（:164） |

- **7 条 preview/data 扩展**（review27 未跑 → UNVERIFIED；本轮 `run-extra28.ps1` → `extra-console.out`，全 exit0）：

| 探针（tag） | 本轮摘要（行号） |
| --- | --- |
| R175EndToEndProbe（`r175_800`） | pass=37 fail=0（:2287） |
| PreviewRngR45Probe（`previewrng45`） | checks=80 failures=0（3 seeds: 96/94/93 real previews；:1403） |
| R129PoolPreviewProbe（`r129pool`） | pass=405 fail=0 seed=20261213 window=800x600（:3258） |
| R119PreviewHintProbe zh-CN（`r119hint`） | pass=61 fail=0 locale=zh-Hans（:885） |
| R131HitFxLayerProbe（`r131`） | pass=103 fail=0（:1430） |
| R134ProjectileRowLayerProbe（`r134`） | pass=101 fail=0（:1305） |
| R159World4Level410Probe（`r159_410`） | pass=61 fail=0（:412） |

- 旧回归未发现新 FAIL；R89 时两条旧 muzzle z 探针（299d699 已同步）本轮 fresh 49/0、34/0，确认未回归。与 trail 生命周期直接相关的旧断言（R60 R61、R49 的 R88/R89 行）在 R90 后仍全绿。

## 7. 新 FAIL / 既有边界（都不是本轮新 FAIL）

- **新 FAIL：无（0 条）**。
- 既有旧边界（非新，未当作新增通过）：① 5-1 `presentation.gameOverArt` 仍 legacy `gameover_1_2.png`（实际 roof GameOver 走 terrain 分支，前 20+ 轮已记）；② audit 的 `tall_nut_block→particles/Star40.png` 旧未注册 image；③ `digger.headLightParticle=zombie_headlight` 旧未用引用；④ 5-2..5-9 pending、5-10 cap=false；⑤ §4.2 的 wide Scaredy expiry 值差 = J13 既有宽屏约定。

## 8. 未跑 / UNVERIFIED / 诚实边界

- 未做 HD=true、全屏/1920/1080、中文 5-1、音频听感/波形、录屏/像素差分；本席是数据/交互/预览席，全部探针 `--mute`。
- 未跑 5-2..5-10 真窗、Boss、其他大关逐关真窗；未重跑前 27 轮全部独立探针（只跑 §6 列出的 19 条官方/旧探针 + 本席新探针）；未重跑 R122/R115/etc 全矩阵；不把这些写成 PASS。
- 独立探针各窗只 1 次（seed 20261228，800/1280-Wide）；官方 R49 双窗用其自带 seed/场景各 1 次；未在 1024×768/1920×1080 重跑。
- p800/p1280 的 E 组在 16:9 走的 expiry 点不同（J13）；只有同窗内 E 的 R90 skip/FadeOut 时序算 PASS。
- `AdvanceProjectileTrails` 的 `owner is null` arm 未真实触达（§4.2 末）——静态看与 hit/expiry 共用同一 `DetachedAtBattleTick` 检查，但不算实测 PASS。
- 未改 production/test、未 commit；`scratchproj`、日志、profiles 全在仓库外。落盘时仓内只多本报告。

## 9. 证据索引（除另有注明外均相对 `D:\all\项目\DSH工作区\`）

- 基线：`work\w5-review28-data-r141\run-baseline.ps1`、`baseline-console.out`、`build.log`、`core.log`、`coordinate-gate.log`、`levelid-gate.log`、`capability-check.log`、`validate-data.log`、`selftest-1-1.log`、`save-golden.log`、`head.txt`、`status-before.txt`。
- 官方 R49 双窗：`runs\w5rev28data_r49_800\run.log`（`:257,535,2240,2243,2397,2411`）、`runs\w5rev28data_r49_1280\run.log`（同号，META :3077）；console `work\w5-review28-data-r141\r49-console.out`。
- 独立探针：`work\w5-review28-data-r141\scratchproj\src\Dev\W5Review28DataProbe.cs/.tscn`、`run-scratch28.ps1`、`run-probe-pair.ps1`、`scratch-build.log`；最终日志 `runs\w5rev28data_p800b\run.log`（`:16-17,165-177,275-287,388-394,498-504,519,811`）、`runs\w5rev28data_p1280\run.log`（同号）；首跑自纠 `runs\w5rev28data_p800\run.log`。
- 全量数据：`work\w5-review28-data-r141\{audit.js,audit-summary.txt,level-table.txt,refs-summary.txt}`。
- 旧回归：`work\w5-review28-data-r141\{run-oldreg28.ps1,oldreg-console.out,run-extra28.ps1,extra-console.out,run-extraargs28.ps1,run-sun21-28.ps1}`；日志 `runs\w5rev28data_{r80_800,r74_800,r105_800,r60_800,r92_800,r72_800,r66_800,r139_800,r120zh_800,sun21c_800,pufffume_r60,scaredy_r61,r175_800,previewrng45,r129pool,r119hint,r131,r134,r159_410}\run.log`。
- 源锚点：PvZ `PvzpLib\EffectSystem.cpp:101-114`（mIsAttachment skip）、`Lawn\Projectile.cpp:942-975`（UpdateMotion→AttachmentUpdateAndMove）、`:1154-1166`（Die：CrossFade+Detach；else AttachmentDie）、`:266-278`（MOTION_PUFF age≥75 Die；x>WIDE_BOARD_WIDTH Die）、`PvzpLib\Attachment.cpp:727-743`（ID NULL return；否则 Update→SetPosition）、`:899-911`（Detach 先置 NULL）。
- 项目断点（e5b615c）：`src\Level\LevelRuntime.Particles.cs:97-112,185-254,544-551`；`src\Level\LevelRuntime.Update.cs:462-627`（`:533,587,619,627` 的 detach 调用点；lob `:511,521` 无 trail）；`src\Level\LevelRuntime.Advance.cs:138-142`（BattleTick++）；`src\Actors\ParticleEffects.cs:954-995`（TriggerCrossFade 只 arm/停 spawn）；`src\Level\LevelRuntime.Modes.cs:107-118` 与 `src\Actors\ActorDefinitions.cs:2235-2240`（J13 wide ProjectileWindow）；`src\Data\GameData\actors.json:17,49,87`（trailParticle 只有 3 个弹）。
- 文档：`docs\W5_M1_R90.md`、`docs\INDEPENDENT_W5_M1_REVIEW27_{DATA,MECH,VISUAL}_R141.md`、`docs\USER_BUG_LEDGER_W1_W3.md:316`（J13）。

**最终判定（第二十八轮数据 / 交互 / 预览席，审定 HEAD e5b615c）：PASS — 0 个新 FAIL。** R90 的命中 tick trail skip / FadeOut hit+1..hit+50 / hit+51 移除经官方 R49 双窗 143/0 ×2 与本席新 seed 20261228 的仓外双窗独立探针 20/0 ×2（纯状态 + 真 SnowPea HIT + 首次真窗 Puff HIT + 首次真窗 Puff age-75 expiry + 首次真窗 Scaredy 直飞出界 expiry）逐项复验成立，attached 的 Step→Translate 与 R88/R89 旧断言无回归；数据零改动、全 50 关审计同 review27、fresh 基线（Core 1952/0、golden 30/0、selftest 239/0、validate crossIssues=0、gates/capability 全过）与 19 条旧回归（含前轮 UNVERIFIED 的 7 条 preview/data 扩展及 R60/R61）全绿。未跑项见 §8，不写成 PASS。
