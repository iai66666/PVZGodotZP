# W5-M2 第三轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m2-review3-data`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review3`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`2e717f298647b4951d3a2e43548748a4c8abc4e0`（`2e717f2`，R95 修复）。开工 `git status --short` 为空；未改 production/test、未 commit；仓内只新增本报告。新探针/镜像/oracle 全在仓外 `work\w5-m2-review3-data-r141\`，运行目录 `runs\w5m2r43data_*`（相对 `D:\all\项目\DSH工作区`）。
> 原版对照：`work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。
> 已读：FIDELITY_GATES 全文；WORLD5_SCOPE（§0–§2、§3.3 及 5-2/5-1/intro/replay 相关节）；W5_M2_R94/R95 全文、W5_M2_R93 结论/相关节；REVIEW1–2 三席报告（DATA 全文、MECH/VISUAL 结论+相关节）；W5_M1_R49..R93 逐份标题/结论。
> 范围：只验 5-2 / 5-1 边界 / R94–R95 近期改动；不重扫 pre-4-1、W4 旧全量真窗。

## 0. 结论（先给 lead）

**PASS（本席 W5-M2 数据/交互/预览范围内未发现新 FAIL）** — R2-DATA-F1（多警告逐条 YES 串联）、R2-DATA-F2（planted BLOVER 不算保护）、R2-MECH-02（finished 5-1 replay 实际 pool49 的 ROOF 警告）均在本席 **800×600 与 1280×720-Wide 独立真窗探针复验成立（各 41 pass / 0 fail）**；5-2 数据/route 边界、30 波 replay 全 30 条预算逐字段独立 oracle **0 mismatch**、advisor 全序/planted/actual-pool API 全部独立对上；fresh 基线全绿。

**另附 1 条范围边界 OBS（非 R95 回归，未计作本轮新 FAIL）：`R3-DATA-OBS-01`** — R95 已按实际 pool49 修好 finished-5-1 replay 的 chooser ROOF 警告；本席用真 pointer 把它一路走到 Battle 后实测波表仍是**首通 10 波**（flags[9]、BUNGEE intro@5,9、base10 不存在），而原版 finished replay 应为 **20 波**（flags[9,19]、base `aWave*2/5+1`、BUNGEE intro@10,19）。作者 R94/R95 已明文「5-1 introduced-BUNGEE finished replay 不在本轮」，前两轮亦未把它计 FAIL；本席据此不把它计作 R95 新 FAIL，但把动态证据列在 §3，请 lead 决定是否接受为已知残余，或把它视为 W5-M2 的未完成边界。

| 编号 | 级别 | 摘要 | 证据 |
| --- | --- | --- | --- |
| **R3-DATA-OBS-01** | 范围边界（非新回归；待 lead 裁决） | finished-5-1 replay 已可按 pool49 选卡并经 R95 ROOF 警告进 Battle，但波表仍是首通 10 波（源 finished = 20 波/`aWave*2/5+1`/flags 9,19/BUNGEE@10,19）。 | §3；`runs\w5m2r43data_800b\run.log:812,890`；PvZ `Board.cpp:611-615,671-674,735-743` |
| 新 FAIL | — | **0**（本席范围内） | — |

**本轮独立复验（HEAD 2e717f2，800 / 1280 两窗同值）：**

- **R2-DATA-F1 已修**：fresh 5-2 无日照无花盆 6 卡 → 真 Start → `SUN`（queue=2,index0）→ 真 YES → `ROOF`（index1/2，Phase 仍 Chooser/UI Interactive/未确认 0，6 选不变）→ 再真 YES → 队列耗尽才确认 6 卡→ LawnLay；自然推进到 Battle：**20 波/plan20、6 卡同序、20 盆、sun50**。replay 5-2 新 seed 424242 → 队列 **[ROOF, GATLING, WINTER]** 3 条，真 YES×3 逐条推进（index1、2 均 Chooser/Interactive/未确认）→ 最后才确认 → Battle **30 波/plan30、6 卡、20 盆、sun50**。800b `:179-194,252,581-597,654`。
- **R2-DATA-F2 已修**：`plantedSeedIds:[BLOVER]` + 气球波 → 仍 `Flyer`；planted CATTAIL/CACTUS → 无；picked BLOVER → 无（`SeedChooserAdvisor.cs:199-200`；800b `:657`）。
- **R2-MECH-02 已修**：finished 5-1 replay（seed 424242）实际 pool49 含 FLOWER_POT，独立 MT oracle auto=`[JALAPENO,REPEATER,SUNFLOWER]` 与界面实拿相同；补 `PEASHOOTER,WALL_NUT,CABBAGE_PULT` 到 6 张有日照无盆 → 真 Start → **`SEED_CHOOSER_ROOF_WARNING`**（queue1/index0）→ 真 Re-pick 回 Interactive 保留 6 未确认（800b `:803-823`）。
- **新方法**：① 真 pointer 把**整条 YES 链**（Sun→Roof；replay Roof→Gatling→Winter）点到底并进 Battle，而不是只验第一条/只验 Re-pick；② 在**第二条**警告处 Re-pick → 取消 TORCHWOOD + 改选 FLOWER_POT → 再 Start，校验警告队列按新选择重算（只剩 SUN），无 stale ROOF；③ 弹窗显示时真点选卡被吞（选择/bank/queue/index 全不变）；④ 新 boardSeed **424242**（fresh 20261244）+ 本席独立 JS MT19937 oracle；⑤ 独立 JS 解析原版源表/公式，对运行时 30 条 replay 预算**全字段**真 dump 比对；⑥ 本次独立探针同时跑了 **1280-Wide**。

## 1. 只读边界 / fresh 镜像 / 基线

- 只读：主仓未写代码/测试、未 commit；开工与落盘前 `git status --short` 只应出现本报告。**所有新代码仅在仓外镜像** `work\w5-m2-review3-data-r141\scratchproj`（从 R2 镜像 copy 后按 HEAD `/MIR` 同步 src/tests/tools/docs；按 SHA256 比对 1390 个 src 文件与主仓一致，仅删旧 R42 探针并新增本席 `W5Review43DataProbe.cs/.tscn`）。
- 新探针源码：`work\w5-m2-review3-data-r141\scratchproj\src\Dev\W5Review43DataProbe.cs`（SHA256 `58A8398778C4B552AD23163E0F664E7ECA2D1B250074160CD9EB2A99940714E9`）、`.tscn`；runner `work\w5-m2-review3-data-r141\run-scratch43.ps1`。
- 主仓未被评测运行污染；官方 R49 两次用任务 runner `work\r142-chooser-rerun.ps1`（主仓构建输出为 gitignore 的 bin/obj）。

**fresh 基线（scratch 镜像，HEAD 2e717f2；`work\w5-m2-review3-data-r141\run-baseline43.ps1`）**

| 门禁 | 实测 | 日志 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug` | exit0；**0 errors / 240 warnings** / 13.49s | `work\w5-m2-review3-data-r141\build.log` |
| Core tests | **1957 passed / 0 failed / 0 skipped** | `work\w5-m2-review3-data-r141\core.log` |
| CoordinateGate | **PASS 203 files** | `work\w5-m2-review3-data-r141\coordinate-gate.log` |
| LevelIdGate | **PASS 183 files** | `work\w5-m2-review3-data-r141\levelid-gate.log` |
| capability `--check` | current | `work\w5-m2-review3-data-r141\capability-check.log` |
| `--validate-data` | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 ... crossIssues=0` | `work\w5-m2-review3-data-r141\validate-data.log` |
| 1-1 selftest | **239 passes / 0 failures** | `work\w5-m2-review3-data-r141\selftest-1-1.log` |
| save golden | **pass=30 fail=0**，exit0（KNOWN-REJECT 同前） | `work\w5-m2-review3-data-r141\save-golden.log` |

（TEMP/TMP 已指到工作区 `tmp-core` 隔离，Core 一次 1957/0，无 ACL 重试。）

**独立真窗探针（本席新写 W5Review43DataProbe，`--locale=en`）**

| 窗 | 结果 | 日志 |
| --- | --- | --- |
| 800×600（window=800x600 visible=800x600 offset=(0,0)） | exit0；**41 pass / 0 fail**；`R43D SUMMARY ... pass=41 fail=0` | `runs\w5m2r43data_800b\run.log`（891 行，SHA256 `1D7A242F...70E314`） |
| 1280×720-Wide（window=1280x720 visible=1066x600 offset=(133,0)） | exit0；**41 pass / 0 fail** | `runs\w5m2r43data_1280\run.log`（891 行，SHA256 `F40F1CDF...CF85DBC8`；:14 window,:891 summary） |
| 两窗 replay30 / replay51 预算 dump | byte-identical（SHA256 同 `7CFDED38...E4C8` / `1C2619B9...02BD`） | `runs\w5m2r43data_800b\replay30_budgets_800.json`、`..._1280\replay30_budgets_1280.json` |

透明记录：本席 scratch 探针**第一次** 800 run 为 `38 pass / 2 fail`，两条均为**我自己的测试夹具错误**，不是产品失败：① A1 用了 `SUNFLOWER` 当「日照植物占位」，但它是 `TWIN_SUNFLOWER` 的升级基础，故 8 对里正确地少返回 1 条（改为 `SUN_SHROOM` 后 8/8）；② 对 finished-5-1 的 10 条预算 dump 取 `[10]` 越界（恰好证明其只有 10 条；改为 guard 后继续跑完）。只改仓外探针夹具后 800b 与 1280 各 **41/0**。

**任务官方 R49 5-1 边界探针（HEAD，主仓，任务 runner 同命令）**：800 `runs\w5m2r43data_r49_800\run.log:2413` **144/0**；1280-Wide `runs\w5m2r43data_r49_1280\run.log:2413` **144/0**、`:535 R49 VALUES ... pass=91 fail=0 potCount=25 ... bungeeWaves=[5,9] sky=2 ... awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`。

## 2. R95 修复的独立复验（800b 行号；1280 同值）

### 2.1 R2-DATA-F1 多警告逐条 YES 串联 — 已修，整链实走

- 源码确认（HEAD）：`SeedChooserAdvisor.cs:178-207` `EvaluateStartButtonWarnings` 以 source `OnStartButton` 顺序 append 全部警告（Sun→Pool→Roof→Art→Flyer→8 对 Upgrade）；`LevelScene.SeedChooser.cs:982-1003` 把全部队列存入 `_chooserWarningQueue`；`:1007-1038` YES 时 `_chooserWarningIndex++`，还有下条→`ShowChooserStartWarning(queue[index])`，耗尽才 `ClearChooserWarningState()+ConfirmChooser`；Re-pick→`ClearChooserWarningState()`。对照 PvZ `SeedChooserScreen.cpp:610-698`（每个 `if (!DisplayRepickWarningDialog(...)) return;` YES 只继续下一检查，698 才 CloseSeedChooser）。
- **fresh 800 真 pointer 全链**：选 `[PEASHOOTER,WALL_NUT,CABBAGE_PULT,SNOW_PEA,CHERRY_BOMB,TORCHWOOD]`（bank6，无日照无 pot）→ 真 Start → `:179` `WARNING ... key=SEED_CHOOSER_SUN_WARNING ... queue=2 index=0 phase=Chooser ui=Interactive confirmed=0 selection=6 lineCount=2 maxLineWidth=415`，官方 EN 文本 `You haven't chosen any sun producing plants, are you sure you want to continue?`（`:180 PASS W1`）。
- 真 YES → `:185` `key=SEED_CHOOSER_ROOF_WARNING ... queue=2 index=1 phase=Chooser ui=Interactive confirmed=0 selection=6 lineCount=1 maxLineWidth=327`，官方文本 `Are you sure want to play this level without flower pots?`（`:186 PASS W3`）——**未提前确认**。
- 真 YES → `:193` `key='' queue=0 index=0 phase=LawnLay ui=SlidingOut confirmed=6 selection=6`（`:194 PASS W4`）→ 推进 Battle `:252 PASS W5` `phase=Battle waves=20 plan=20 cards=6 pots=20 sun=50`（卡片顺序同确认的 6 张）。
- **replay 800 真 pointer 3 条链**：seed 424242，finished 5-2，Dave auto3=`[TALL_NUT,POTATO_MINE,THREEPEATER]`；真 pointer 加 `SUNFLOWER,GATLING_PEA,WINTER_MELON` 到 6（有日照、无 pot、缺 REPEATER 与 MELON_PULT）→ 真 Start `:581 PASS R5` 队列 **[ROOF,GATLING,WINTER]** index0/3 → 真 YES `:584-585` 第 2 条 `SEED_CHOOSER_UPGRADE_WARNING` 文案 `Are you sure you want to use the Gatling Pea without the Repeater?` index1/3、Phase Chooser/Interactive/confirmed0 → 真 YES `:588-589` 第 3 条 `...Winter Melon without the Melon-pult?` index2/3、仍 Chooser/Interactive/confirmed0 → 真 YES `:597 PASS R8` 队列空→确认 6 张（bank 顺序）→ `:654 PASS R9` **Battle waves=30 plan=30 cards=6 pots=20 sun=50**。
- **Re-pick 在第二条警告 + 改选**（新角度，800）：`:406 PASS P2` 第一 YES 后在 ROOF index1/2；真点 Re-pick `:408 PASS P3` → key空/queue0/index0/UI Interactive/6 选保留/confirmed0；取消 bank 的 TORCHWOOD（按 seed.X/Y 真 point）+ 点 FLOWER_POT `:411 PASS P4` → bank6 `[PEASHOOTER,WALL_NUT,CABBAGE_PULT,SNOW_PEA,CHERRY_BOMB,FLOWER_POT]`；再 Start `:414 PASS P5` → 只有 `SUN`（queue1,index0，无 stale ROOF）→ YES `:421 PASS P6` 直接确认改后的 6 张。说明队列不是脏缓存，Re-pick/再次 Start 按最新选择重算。
- **弹窗吞点击**（新角度）：SUN modal 显示时真 pointer 点 `WALL_NUT` 卡 `:182 PASS W2` → selection/bank/queue/index 全不变（6/6/2/0），仍 Chooser/confirmed0。
- **全 8 对升级顺序**：`:655 PASS A1` 用 `[SUN_SHROOM,FLOWER_POT]+8 upgrade` 调 `EvaluateStartButtonWarnings` → 返回恰好 8 条 `Upgrade`（`GATLING_PEA←REPEATER; WINTER_MELON←MELON_PULT; TWIN_SUNFLOWER←SUNFLOWER; SPIKEROCK←SPIKEWEED; COB_CANNON←KERNEL_PULT; GOLD_MAGNET←MAGNET_SHROOM; GLOOM_SHROOM←FUME_SHROOM; CATTAIL←LILY_PAD`），MessageKey 均 `SEED_CHOOSER_UPGRADE_WARNING`。`:656 PASS A2`：无日照无 pot + 气球 → `[Sun,Roof,Flyer]`；`gameMode=seeing_stars` 追加在前 → `[SeeingStars,Sun,Roof,Flyer]`（source 611-686 顺序）。

### 2.2 R2-DATA-F2 planted BLOVER — 已修

- HEAD `SeedChooserAdvisor.cs:199-200`：`flyProtectionPlanted` 只 `CATTAIL || CACTUS`；picked 分支仍含 BLOVER。真调用：`:657 PASS A3` `plantedBLOVER=Flyer plantedCACTUS=None pickedBLOVER=None`。

### 2.3 R2-MECH-02 finished 5-1 replay actual-pool ROOF — 已修（真窗）

- finished 5-1 replay（seed 424242，profile Level41/AdventureFinished/解锁全 49）→ Intro→Chooser：`:803 PASS G1` `pool=49 picked=[JALAPENO,REPEATER,SUNFLOWER] bank=3`（与本席独立 oracle 同）；`:807 PASS G2` 补 `PEASHOOTER,WALL_NUT,CABBAGE_PULT` → 6 卡（SUNFLOWER 已有，无 pot，无升级）；真 Start `:811 PASS G3` → `SEED_CHOOSER_ROOF_WARNING queue=1 index=0 phase=Chooser ui=Interactive confirmed=0`，官方 EN 文本；`:814 PASS G4` 真 Re-pick → Interactive 保留 6 未确认；`:823 PASS G5` 再 Start→ROOF→真 YES→确认 6 张。
- 纯 advisor 对照 `:658 PASS A4`：5-1 静态 33 池无 pot → `[]`；actual available49 无 pot → `[Roof]`；加 pot → `[]`（对应源 `HasSeedType(FLOWER_POT)`；`SeedChooserAdvisor.cs:104-111,192`）。

### 2.4 5-2 数据 / route / intro / replay / 独立 oracle

- `:14` window 两窗正确；`:16 PASS D1`：5-2 schema3/cap true/index42/roof/chooser required6 **pool34 末位 FLOWER_POT 且无 KERNEL_PULT**/allowed5 `[ZOMBIE,CONEHEAD_ZOMBIE,POLE_VAULTING_ZOMBIE,BUCKETHEAD_ZOMBIE,BUNGEE_ZOMBIE]`/20 波 flags9,19/无 introZombie/reward KERNEL_PULT/next5-3/music grazettheroof/background5 offset-220/slots6/lawn550/ready1830/`finishedAdventureReplaySchedule=true`。
- `:17 PASS D2`：intro 8380、5 keyframes 末 6000、houseLabel PLAYERS_ROOF、street types `[Z_01,Z_02,Z_05,Z_03,Z_21]`、cap10、5×5、chooseyourseeds fade6550/150、`d52.Dave is null`、无 forced intro。`:18 PASS D3`：5-1 pool33 无 pot、intro 在、next5-2、未 opt-in；5-3/5-10 未路由（capability current：可路由 42，1-1..5-2；`docs/CURRENT_CAPABILITIES.md`）。5-1.json 本轮 `git diff` 未改。
- fresh 5-2 真窗：`:89 PASS F1` boot `phase=Intro introEnd=6000 daveShift=0 streetSlots=10 previewHandles=10 house='Rev43Fresh52's House' pool=34`；`:92 PASS F2` 不调用强推、自然 `SeekTo` 到 Chooser@**4250**；`:167 PASS F3` UI Interactive 34 卡==pool 顺序、req6、5 行、FLOWER_POT idx33；`:168-169 PASS L1/L2` 警告/dialog EN key 全非空，真 hover PUFF `Nocturnal - sleeps during day` rect 高 50（宽 184×50）。
- **replay 30 波逐字段独立 oracle**：`work\w5-m2-review3-data-r141\oracle_waves30.js` 直接解析 PvZ `Challenge.h` 的 `gZombieWaves`/`gZombieAllowedLevels` 与 `Zombie.cpp` 的 `gZombieDefs`（值：ZOMBIE1 FLAG1 CONE2 POLE2 BUCKET4 BUNGEE3），按 `Board.cpp:611-615,671-755` 公式重算 30 条 `[isFlag,basePoints,plainNormals,pointsAfterFlag,pointMultiplier,pointsAfterMultiplier,introZombie,forcedZombies,missingZombies,pointsAfterMissing,spendBudget]`，对 `runs\w5m2r43data_800b\replay30_budgets_800.json`（30 条）比对 **0 mismatch**；同法重算首通 20 波对 5-2.json 原 budgets **0 mismatch**。摘要 `work\w5-m2-review3-data-r141\oracle_waves30.txt`：w0 base1；w9 base4 plain4 afterFlag5 forced5；w10 base5；w19 base8 plain8 afterFlag11 forced9；w20 base9；w29 base12 plain8 afterFlag21 forced9 missing4 afterMissing10 spend10（30 条全等于源公式）。两窗 dump SHA256 相同。
- replay 5-2 boot/Chooser：`:491 PASS R0` replay boot 仍 Intro/street9≤10/pool49；`:570 PASS R1` finished 5-2 seed424242 auto=`[TALL_NUT,POTATO_MINE,THREEPEATER]`==独立 MT oracle，bank3 全 InBank；`:572 PASS R2` waveCount30/plan30/budgets30/flags[9,19,29]/base10=5、base29=12、all Intro=-1；`:573 PASS R3` 首通 control 仍 20 波/base10=4。
- **独立 MT oracle** `work\w5-m2-review3-data-r141\oracle_picks3.js`：按源 `SeedChooserScreen.cpp:208-274` 权重（白天屋顶零 Nocturnal/水生/墓碑/fog/SPIKEWEED·ROCK/升级/Imitater/Umbrella/Blover；BUNGEE allowed→Umbrella=1；roof→TORCHWOOD=0）和 `GetLevelRandSeed=seed+101+level`、`Mt19937.Next(31bit%)` 算 5-2 seed424242→`[TALL_NUT,POTATO_MINE,THREEPEATER]`、5-1 seed424242→`[JALAPENO,REPEATER,SUNFLOWER]`；并复算前两轮用过的 seed 20261225(5-2)=`[CHOMPER,MARIGOLD,REPEATER]`、20261250(5-1)=`[POTATO_MINE,WALL_NUT,CACTUS]`、20261241(5-2)=`[CHOMPER,WALL_NUT,CABBAGE_PULT]`，与本席独立实现及前两轮记录一致。

## 3. R3-DATA-OBS-01 — finished-5-1 replay 波表仍是首通 10 波（范围边界，非 R95 回归）

**实测（EVIDENCE，不是推断）**：本席在 `:803-823` 做完 G1–G5 后不重启场景，直接从 Chooser 确认进入 Battle：`:890 R43D OBS replay51-battle | phase=Battle waveCount=10 plan=10 budgets=10 flags=[9] base10=-1 introIdx=[5,9] sourceExpected=20/20/[9,19]/5/base10`；`:812` 进 Battle 前同值（`flags=[9] introIdx=[5:20,9:20]`）。两窗同。`runs\w5m2r43data_800b\replay51_budgets_800.json` 的 wave9：`introZombie=BUNGEE_ZOMBIE, forced=[ZOMBIE×4,FLAG_ZOMBIE,BUNGEE_ZOMBIE], missing=[CONEHEAD_ZOMBIE], afterMissing=0, spend=0` —— 就是 5-1 首通 10 波表。

**原版**：`Board.cpp:611-615` 对 `!IsFirstTimeAdventureMode() && !IsMiniBossLevel()` 把 10 波改为 `mNumWaves+10=20`；`671-674` finished 用 `aWave*2/5+1`（不是首通 `aWave/3+1`）；`735-743` 把 introduced BUNGEE 放 `aWave==mNumWaves/2`（=10）与 final（=19）。`GetIntroducedZombieType` 对 5-1 得 BUNGEE（项目5-1数据 introZombie 在首通 index5,9 可对照）。故源 finished-5-1 replay 应为 **20 波 / flags[9,19] / base10=5 / BUNGEE intro@10,19**。

**项目现状**：`LevelDefinition.FinishedAdventureReplaySchedule`（`LevelDefinition.cs:174`）只在 `5-2.json:75` 置 true；`LevelRuntime.cs:191-194` 通用 finished 分支要求该 flag，而 `WaveReplayRules.BuildFinishedAdventureSchedule` 又对 `IntroducedZombieTypeIndex>=0` 抛异常（`WaveReplayRules.cs:35-37`）。5-1 未 opt-in 且 introduced=-1 不成立，于是 finished 5-1 仍走 `Plan.Waves` 的 10 波首通表。R95 却已把 5-1 finished replay 的 chooser 行为（pool49 + ROOF 警告）修对，故该路径在 UI 上确实可走到 Battle（本席实走）。

**定级（请 lead 裁决）**：作者 R94 `W5_M2_R94.md:21,66` 与 R95 明文「5-1 introduced-BUNGEE finished replay 不在本轮/未冒称已做」；本轮 lead 范围也是「只验5-2/5-1/近期改动」。因此本席**不把它计作 R95 新 FAIL、不阻断本轮 R95 数据修复的复验结论**；但它是真实、可达、可复现的源差异（非视觉/非推测）。若 lead 认为「finished-5-1 replay」既然 R95 修了其 chooser 就必须算 W5-M2 可玩面，则请将其作为独立未完成项处理（修法：为 5-1 补 replay 波表能力——20 波、`aWave*2/5+1`、flags 9,19、BUNGEE intro@10,19、allowed missing 按源顺序——或明确以数据/声明禁用 5-1 finished replay 的自动选卡路径）。

## 4. 新方法 / 与第一、二轮的不同

1. 第一轮验「缺哪些警告」，第二轮验「第一条 YES 后有没有下一条」，本轮把**整条队列从第一条 YES 一直点到确认并进 Battle**（fresh 2 条；replay 3 条含 ROOF→Gatling→Winter）；第二轮没跑到 Battle30（当时因提前确认/队列不存在），本轮真 pointer 全走到。
2. 新增「第二条警告处 Re-pick 后改选再 Start」的队列失效/重算验证（取消 TORCHWOOD 改选 FLOWER_POT → 只剩 SUN）。
3. 新增「弹窗显示时点选卡被吞」真 pointer 验证。
4. 换新 boardSeed **424242**（独立 oracle；不是作者的 20261225 或前两轮的 20261241/2），fresh 20261244；并用我的 oracle 交叉重算前两轮 seed 得到相同结果。
5. 首次用独立 JS **直接解析源表**重算 finished replay 30 条全部预算字段，与运行时 dump 全字段比对（前轮只核 count/flags/base 关键值 ≠ 逐字段）；两窗 dump 哈希同。
6. 首次把 finished-5-1 replay 从 Chooser 一路真 pointer 到 Battle 并读取 WaveCount/预算（得到 OBS-01）。
7. 本轮独立探针跑了 **1280×720-Wide**（第二轮 DATA 只跑 800）；两窗各 41/0、replay30/replay51 dump SHA256 相同。

## 5. 未跑 / 未证（不得写成 PASS）

- 未复跑作者 R93W5M2Probe 的 67/0（本席不把作者自探针当独立证据；其默认 runner `-Locale en` 的 CN 段口径冲突见第二轮 VISUAL `OBS-01`，本轮未重议）。跑了官方 R49 5-1 探针两窗 144/0（上表）。
- 未跑中文/HD/全屏/像素 A&B/截图目检（本席数据席；只读日志字段 lineCount/maxLineWidth：EN SUN=2行/415、Roof=1/327、Gatling=1/394、Winter=1/407，均≤420；未看像素、未验 CN）。未听感。
- 未自然把 20/30 波打到结算/奖励；只到 `Phase Battle` 并核对波表/卡/盆/阳光。未穷举 seed（仅 fresh 20261244、replay 424242 两种 + oracle 交叉计算的旧 seed 数值）；未跑 all 8 upgrade 的 UI 文案（UI 只真窗看到 Gatling/Winter 两条替换；8 对全序仅纯 advisor 调用）。未重扫 pre-4-1、W4 旧全量真窗；未跑 5-3..5-10（未路由）。
- 未在 main repo 直接 `dotnet test`（在 SHA256 与主仓 src 相同的 scratch 镜像跑；基线数字见 §1）。未验证 survival/challenge 分支（项目 route 里无这些玩法），只验了纯 API 顺序。
- **OBS-01 未修、未验其修复**：5-1 finished replay 20 波/新公式/BUNGEE intro 未实现；本席只给动态证据，未将其算 PASS。

## 6. 证据索引（均相对 `D:\all\项目\DSH工作区`，除注项目）

- 项目 HEAD `2e717f298647b4951d3a2e43548748a4c8abc4e0`；`git status --short` 落盘后仅 `docs/INDEPENDENT_W5_M2_REVIEW3_DATA_R141.md` 新增（无 production/test 改动）。
- 关键原版：`work/pvz_research/_src/PvZ-Portable/src/Lawn/Widget/SeedChooserScreen.cpp:208-274,556-566,568-597,599-608,610-698,854-945`；`Lawn/Board.cpp:599-797`（尤其611-615,671-674,680-696,735-755）；`Lawn/Zombie.cpp:83-117`；`Lawn/Challenge.h` gZombieWaves/gZombieAllowedLevels；`LawnApp.cpp` HasSeedType/GetSeedsAvailable（前轮已引）。
- 项目 HEAD 源码点：`src/Data/SeedChooserAdvisor.cs:104-111,178-207,199-200,201-205,244-288`；`src/Level/LevelScene.SeedChooser.cs:961-1038,1049-1087`；`src/Level/LevelRuntime.cs:191-194,395-400`；`src/Simulation/WaveReplayRules.cs:28-139`；`src/Data/LevelDefinition.cs:174`；`src/Data/Levels/5-2.json:75,412-490`；`5-1.json` 未改。
- 本席独立探针源码（仓外镜像）：`work/w5-m2-review3-data-r141/scratchproj/src/Dev/W5Review43DataProbe.cs`（45,026 B，SHA256 `58A83987...0714E9`）+ `.tscn`；runner `work/w5-m2-review3-data-r141/run-scratch43.ps1`；probe-build `.../probe-build.log`（exit0，0 errors/158 warnings）。
- 本席真窗最终日志：`runs/w5m2r43data_800b/run.log`（275,425 B，SHA256 `1D7A242F...70E314`，891 行，summary:891=41/0；`WARN`:179/185/193；关键 PASS：180-194,252,401-421,491,570-597,654-658,803-823,890）；`runs/w5m2r43data_1280/run.log`（275,467 B，SHA256 `F40F1CDF...CF85DBC8`，891 行，summary:891=41/0；:14 window=1280x720 visible=1066x600 offset133）。
- 本席独立 oracle：`work/w5-m2-review3-data-r141/oracle_picks3.js`、`oracle_waves30.js`、`oracle_waves30.txt`（SHA256 `E4F87916...F35C4C`；0 mismatch 摘要）；运行时 budget dump `runs/w5m2r43data_800b/replay30_budgets_800.json` 与 `runs/w5m2r43data_1280/replay30_budgets_1280.json` 同 SHA256 `7CFDED38...E4C8`。
- 基线日志：`work/w5-m2-review3-data-r141/{build.log,core.log,coordinate-gate.log,levelid-gate.log,capability-check.log,validate-data.log,selftest-1-1.log,save-golden.log}` + `run-baseline43.ps1`。
- 官方 R49（HEAD，任务 runner）：`runs/w5m2r43data_r49_800/run.log:2413`（144/0，SHA256 `2C2D8B4A...7017D4`）；`runs/w5m2r43data_r49_1280/run.log:2413`（144/0，:535 VALUES 91/0，SHA256 `F4D67B0C...E97789`）。
- 前轮/作者文档：`docs/W5_M2_R94.md:17-22,41-66`；`docs/W5_M2_R95.md`；`docs/INDEPENDENT_W5_M2_REVIEW1_{DATA,MECH,VISUAL}_R141.md`；`docs/INDEPENDENT_W5_M2_REVIEW2_{DATA,MECH,VISUAL}_R141.md`；`docs/CURRENT_CAPABILITIES.md`（42 routed=1-1..5-2）。

**最终判定（W5-M2 第三轮数据/交互/预览席，HEAD 2e717f2）：PASS（本席范围内 0 新 FAIL）。** R95 的三项修（多警告逐条 YES 串联、planted BLOVER、finished 5-1 replay actual-pool ROOF）经 800×600 与 1280×720-Wide 独立真 pointer 探针各 41/0 复验；5-2 数据/intro/replay30 逐字段/advisor/route 边界与基线门禁一致。另见 §3 `R3-DATA-OBS-01`：finished-5-1 replay 波表仍首通 10 波（源应 20），作者已声明的范围外残余，请 lead 决定是否接受。
