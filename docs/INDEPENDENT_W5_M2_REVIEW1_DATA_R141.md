# W5-M2 第一轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m2-review1-data`（W5-M2 第一轮 · 数据 / 交互 / 预览只读席；未参与 W5-M1/M2 任何制作）。
> Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review1`。项目 `D:\all\项目\PVZGodotZP`，审定 HEAD=`14257f2d127dad515e45469de8a346188950534b`（`14257f2`，W5-M2 首实现）。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。`work`=`D:\all\项目\DSH工作区\work`，`runs`=`D:\all\项目\DSH工作区\runs`。
> 开工/落盘前 `git status --short` 为空；本席未改 production/test、未 commit；主仓只新增本报告。全部新探针/日志/scratch 在 `work\w5-m2-review1-data-r141` 与 `runs\w5m2r41data_*`。
> 已读：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §0–§2（含 §2.1 5-2 行、§2.2、§2.3、§2.4、§2.5 与 M2 顺序）；`docs\W5_M2_R93.md` 全文；`W5_M1_R49..R93` 逐份标题/修法/残余；前 32 轮 W5_M1 三审的结论摘要（读 DATA32 全文；前 31 轮读结论/标题摘要与 W5_M1 各轮修法记录）。
> 范围：只验 5-2 / W5-M2 与 5-1 边界、近期改动；按 lead 新范围不重跑 1-1..4-10 旧全量真窗，不重跑旧全量探针。

## 0. 结论（先给 lead）

**FAIL — 本轮发现 4 个新 FAIL（2 个 5-2/W5-M2 主缺陷 + 2 个 W5-M2 新 `SeedChooserAdvisor` 的源码偏差），本轮不可 PASS。**

| 编号 | 级别 | 摘要 | 直接证据 |
| --- | --- | --- | --- |
| **FAIL-01** | 严重（数据/预览/流程） | **5-2 缺整个关卡 intro**：fresh 5-2 直接 `Phase=Chooser`，`IntroEndTick=0`、`StreetSlots=0`、`HouseLabel=''`、无街景预览；原版 5-2 必须走 `SCENE_LEVEL_INTRO` → `CutScene::StartLevelIntro`（无 Dave）。同 seed 同法的 5-1 正对照是 `Phase=Intro / introEnd=8500 / 9 streetSlots`。作者还把旧测试里「2-5 是唯一无街景预览的路由关」的不变量改成允许 5-2（无原版证据）。 | §3.1；`runs\w5m2r41data_800\run.log:213-216`；`runs\w5m2r41data_1280\run.log:213-216` |
| **FAIL-02** | 严重（数据/流程 · replay 路径） | **finished-adventure replay 的 5-2 自动选卡用 49 卡池开了，但波表仍是首通 20 波**（`WaveCount=20`，wave10 `BasePoints=4`）；原版 finished 冒险应为 **30 波**、旗波 9/19/29、`aWave*2/5+1`（wave10=5）。`LevelRuntime` 只在 4-5 ScaryPotter / 4-10 Stormy 调 `WaveReplayRules`。 | §3.2；`runs\w5m2r41data_800\run.log:427-428` |
| **FAIL-03** | 中（交互 · 新 advisor 泛化到旧关） | `SeedChooserAdvisor.CheckStartButton` 对**所有 night 关**返回 `NightSun`；原版只有 `IsFirstTimeAdventureMode() && mLevel==11`（2-1）才用 `SEED_CHOOSER_NIGHT_SUN_WARNING`，其他夜关是通用 `SEED_CHOOSER_SUN_WARNING`。实测 2-2（mLevel 12）无阳光植物 → 返回 `NightSun`。 | §3.3；`run.log:429-430`；源码 `SeedChooserScreen.cpp:627-641` |
| **FAIL-04** | 中（交互 · finished replay 可达） | 新 advisor **整段没有 `CheckSeedUpgrade`**：5-2 replay pool49 选 `GATLING_PEA` 不选 `REPEATER` 时源码应弹 `SEED_CHOOSER_UPGRADE_WARNING`，项目 `CheckStartButton` 返回 `None`（会直接确认）。源码 `SeedChooserScreen.cpp:688-696`（8 对升级植物）。 | §3.4；`run.log:431-432` |

**已独立确认 PASS 的部分（不是空转）：**

- **5-2 v3 数据本身（除 intro 外）逐项与原版一致**：schema3 / cap levelScene / index42 / roof5 playable0..4 / sun50 / coinDrop / chooser cap10 req6 **pool34=SeedType 0..33（FLOWER_POT 末尾，#34 KERNEL_PULT 未提前入池）** / allowed 5 / 20 波 flags 9,19 / 无 introZombie / 20 条 budgets 逐字段重算 0 mismatch / first1800 replay1800 / music grazettheroof + loopOffset / bg5 -220 / seedBankSlots6 / reward **KERNEL_PULT** / next **5-3** / lawn550 / ready1830 / 20 预置盆（4 列×5 行）。见 §2 的 `audit52.txt`。
- **route/count 门禁**：42 routed（1-1..5-2，连续），5-3..5-9 仍 schema2 pending，5-10 cap false；**5-1 data 未改**（`git diff 2336ff3..HEAD -- src/Data/Levels/5-1.json` 空）。
- **新真窗 A 路（真实 Viewport 指针）** 在 800×600 与 1280×720-Wide 各 **16 PASS / 4 FAIL**（4 FAIL 即上表 I1/R1/X1/X2 四条 source-oracle 断言；其余全 PASS）：fresh 5-2 34 卡选卡器、12 张 hover 警告优先级、真指针选 6（有日照无花盆）→ 真 Let's Rock → Roof 警告 modal → 真指针 Pick Again → 真指针取消 SNOW_PEA → 真指针选 FLOWER_POT（row4 col1 seedIndex33）→ 真 Let's Rock 确认 → Battle：6 卡同序、20 盆、sun50、preview 0。**R93 作者探针用私有 handler 直调而非真实 Viewport 指针；本席第一次用真实指针走 5-2。**
- **自动选卡算法独立复核**：新 seed **20261241** 用本席独立 JS MT19937（31-bit % range；`LevelRandSeed = seed+1*101+42 = 20261384`）算得 `[CHOMPER,WALL_NUT,CABBAGE_PULT]`，与项目 replay 界面实拿一致（pool49、bank3、三条 Dave-locked）。JS 模型也算出 R93 报告使用的 seed 20261225 → `[CHOMPER,MARIGOLD,REPEATER]`，与 R93 记录逐字同，说明 oracle 互证。**R93 探针的 expectedPicks 只是再次调用 `SeedChooserAdvisor.CrazyDavePickSeeds` 本身（自比），不是独立 oracle。**
- **fresh 基线全绿**：build 0 error；Core **1956/0/0**；CoordinateGate PASS 203 files；LevelIdGate PASS 183 files；capability current；validate `levels=50 ... crossIssues=0`；selftest **239/0**；golden **30/0**（KNOWN-REJECT 同前）。

**重要提醒：作者 R93 探针/新测试把 FAIL-01 的错写成了期望**——`R93W5M2Probe.cs:167,181,215`（`d52.Intro is null` 与 `phase==Chooser` 断言）、`World5M2CoreTests.cs:15,24`、`StreetPreviewCapacityR141Tests.cs:44,52-53,61`（把旧不变量「只有 2-5 无街景预览」改成 `new[]{"2-5","5-2"}`）、`W5_M2_R93.md:8,44`。这些不是原版证据；必须按 `FIDELITY_GATES` §2 G7「更新旧测试期望必须给原版证据」修回。**所以「R93 39/0」不能算通过。**

## 1. 只读边界 / 方法 / fresh 基线

- HEAD 稳定 `14257f2`；`git diff --numstat 2336ff3..HEAD` 共 28 个文件，其中 src/tests 即 W5-M2 的改动（已逐项看）；`5-1.json` 0 diff。`git status --short` 开工为空；本席落盘前仍为空，仅在本目录新增本文件。
- **隔离**：本席不往主仓写代码/测试。完整镜像 `work\w5-m2-review1-data-r141\scratchproj`（源文件数与主仓同为 1390，src 已 /MIR，并含 tests/tools/docs/.godot/assets_local）；所有新代码只在镜像的 `src\Dev\W5Review41DataProbe.cs/.tscn`。真窗跑也用镜像。
- **新方法（相对作者 R93）**：
  1. **原版逐数组重解析**（`audit52.js`）：直接解析 `Challenge.h` 的 `gZombieWaves`/`gZombieAllowedLevels`、`Zombie.cpp` 的 `gZombieDefs` 和 `LawnApp.cpp` 的 `GetAwardSeedForLevel`，按公式重算 5-2 全 20 波预算；非只复述数据。
  2. **5-2 source intro oracle + 5-1 正对照**：同一 probe、同一 seed、同一加载路径，仅换 profile/levelId。
  3. **真实 `GetViewport().PushInput` 鼠标 motion/button** 走完 5-2 34 卡（旧 R93 是直调私有 `HandleChooserPointerDown`；旧 R32 只走过 5-1 33 卡）。
  4. **独立 JS MT19937 加权抽 3** 与项目 auto-pick 比对新 seed 20261241；并交叉 R93 seed。
  5. **replay 波表实查**：AdventureFinished profile 5-2 推入 Battle 前读 `rt.WaveCount / rt.WaveSchedule`。
  6. 对 W5-M2 新 advisor 顺带反查 night-2-2 与 upgrade 两个源分支（`SeedChooserAdvisor` 是 W5-M2 新代码，适用所有关）。

**fresh 基线**（`work\w5-m2-review1-data-r141\run-baseline41.ps1`，全部在 scratch 镜像，串行，HEAD 14257f2；日志在同目录）：

| 门禁 | 实测 | 日志 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug` | exit0；**0 errors**（238 warnings，既有） | `build.log` |
| Core tests | **1956 passed / 0 failed / 0 skipped** | `core2.log:3` |
| CoordinateGate | PASS **203 files** | `coordinate-gate.log` |
| LevelIdGate | PASS **183 files** | `levelid-gate.log` |
| capability `--check` | current | `capability-check.log` |
| `--validate-data` | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 ... crossIssues=0` | `validate-data.log` |
| 1-1 selftest | exit0；`LEVEL SELFTEST done passes=239 failures=0` | `selftest-1-1.log` |
| save golden | exit0；`GOLDEN SAVE SUMMARY pass=30 fail=0`；KNOWN-REJECT `2-5-whack-loot-r55` 同前 | `save-golden.log` |

> 透明记录：第一次 Core 跑 63 failed，全是 `TempDirectory` 在 `C:\Users\Administrator\AppData\Local\Temp\pvz-levels-*` `Directory.CreateDirectory` 的 `UnauthorizedAccessException`（环境 TEMP ACL，与本项目行为断言无关，见 `core.log`）；把 TEMP/TMP 指到本次工作区 `tmp-core` 重跑即 **1956/0**（`core2.log`）。不把第一次当产品 FAIL、也不掩盖它。

## 2. 5-2 数据独立核对（除 intro 外全部 PASS）

工具：`work\w5-m2-review1-data-r141\audit52.js` → `audit52.txt`（SHA256 `ED8F3CD6…E187`）。摘要：

| 项 | 原版证据（逐数组解析） | 5-2 数据 | 判定 |
| --- | --- | --- | --- |
| 波数 | `Challenge.h:263-269` `gZombieWaves[41]=20` | count 20 | PASS |
| 旗波 | `Board.cpp:549-561`（每 10 波 index%10==9） | flagWaves [9,19]，flagWaveEvery0 | PASS |
| 20 波预算 | `Board.cpp:677` base=`w/3+1`；680-693 flag plain=min(p,8)，`p*=2.5`，扣 plain normal+FLAG；752-755 PutInMissingZombies | **20/20 全字段 0 mismatch**；w9 afterFlag5；w19 forced 7×ZOMBIE+FLAG、missing=CONEHEAD/POLE_VAULTING/BUCKETHEAD/BUNGEE、afterMissing−2、spend0 | PASS |
| introZombie | `GetIntroducedZombieType`（Board.cpp:2381-2397）无 startingLevel=42 的僵尸 | 20 波全 null | PASS |
| allowed | `Challenge.h:271-489` index41 矩阵为1：NORMAL/FLAG/CONE/POLE/PAIL/BUNGEE；排除 FLAG(weight0)、其余 start≤42&weight>0 | [ZOMBIE,CONEHEAD,POLE_VAULTING,BUCKETHEAD,BUNGEE] | PASS |
| 池 34 | `LawnApp.cpp:2242-2273`：player level=42 → `GetAwardSeedForLevel(42)=34` → `GetSeedsAvailable()=34`（Seed 0..33） | 34 张 == plant.seedIndex 0..33 逐项；末位 FLOWER_POT；无 KERNEL_PULT；无重复 | PASS |
| 奖励/下一关 | aLevel=42 → award seed index34=`KERNEL_PULT`；next 42+1=43（5-3） | seeds [KERNEL_PULT]，next5-3 | PASS |
| 屋顶预置盆 | `CutScene.cpp:1036-1070`：mLevel==42 → 4 列×5 | 20 盆，cols0..3 rows0..4（`PreplacedRoofCells(42)` 与实窗 `rt.RoofFlowerPotsPlaced=20`） | PASS |
| 音乐/背景/Ready | `Music.cpp:570-601` roof→grazetheroof；`PickBackground`→background5；`CutScene.cpp:720-723` ready=1830；mowerEntry=550 | grazettheroof/3.999637188208617；background5；presentation -220/slots6；lawn550；ready1830；first1800；firstReplay1800 | PASS |
| Dave | `CutScene.cpp:790-819` 首通仅 mLevel41→1201、BungeeBlitz45→1301/1304、final50→2300 | 5-2 无 dave **正确** | PASS |
| **intro** | **见 §3.1：5-2 不在 `IsNonScrollingCutscene`；`StartLevelIntro` 通用必走；只有 41/45/50 专属 Dave** | **数据无 `intro` 键 → FAIL-01** | **FAIL** |
| route/count | 42 routed，5-3..5-9 schema2，5-10 capfalse | 实测 42；5-1 data 0 diff | PASS |

## 3. FAIL 明细（每条带文件:行 / 复现 / 原版证据）

### 3.1 FAIL-01（严重）5-2 没有关卡 intro → 整段街景预览/屋名/切歌被跳过

**原版：**

- `LawnApp.cpp:431-442` `NewGame()`：`MakeNewBoard(); mBoard->InitLevel(); mGameScene = SCENE_LEVEL_INTRO; ShowSeedChooserScreen(); mBoard->mCutScene->StartLevelIntro();` —— 对任何 adventure 关（包括 5-2）都设置 LEVEL_INTRO 并 StartLevelIntro。
- `LawnApp.cpp:573-589` `EndLevel()`（通关下一关路径）同样 `mGameScene=SCENE_LEVEL_INTRO; ... StartLevelIntro();`。
- `CutScene.cpp:663-933` `StartLevelIntro` 全文**没有 mLevel==42 的跳过**；唯一的提前 return 是 859-863 `if (IsNonScrollingCutscene() && mCrazyDaveTime == 0) { CancelIntro(); return; }`。`IsNonScrollingCutscene()`（619-633）只含 ICE/UPPSALE/Zen/Tree/Zombiquarium/ScaryPotter/IZombie/Whack/Bowling/Squirrel 等挑战/小游戏，**不含普通 adventure 5-2**。
- `CutScene.cpp:790-819` Dave 分支只给 41/45/50；5-2 的 `mCrazyDaveDialogStart` 保持 -1 → `mCrazyDaveTime=0`。但后续 871-907 仍对 bg5 显示 `PLAYERS_ROOF` 屋名；921-932 在非 Dave、非 final 时 `MakeSureMusicIsPlaying(MUSIC_TUNE_CHOOSE_YOUR_SEEDS)`。`CutScene.cpp:496-592` `PlaceStreetZombies()` 按已组成 mZombiesInWave 表摆街景预览（5-2 的 allowed 5 型会参与）——这一整段都不该没有。
- 对比：全 42 个 routed level 的 JSON 中 **只有 5-2 无 `intro` 键**（本席 `audit52.js` 遍历 `src/Data/Levels/*.json`：`noIntro among routed 5-2`）。2-5 有 intro，它只是无 `streetZombies`（Whack-a-Zombie 非滚动 cutscene 的正当特例）。

**项目（实际）：** `5-2.json` 无 `intro`；`LevelRuntime.cs:253-257` `_cameraTrack=null`→`_introEndTick=0`；`LevelRuntime.cs:323-327` `Phase = _introEndTick>0 && intro!=null ? Intro : ChooserEnabled ? Chooser : ...` → **直接 Chooser**；`LevelRuntime.cs:289-291` `_houseLabel` 空；`LevelRuntime.cs:293-316` 无 StreetPreview/StreetSlots；因此没有 LEVEL_INTRO、没有街景预览、没有 PLAYERS_ROOF 屋名、没有 chooseyourseeds cutscene 窗口（author 的 8380 时长也不存在）。

**真窗复现（同 probe，同 seed 20261241，800 与 wide 同号）：**

- `runs\w5m2r41data_800\run.log:213` `OBS fresh52-boot | phase=Chooser introEnd=0 introNull=True daveCount=0 streetSlots=0 houseLabel='' previewHandles=0 ui=Interactive`；`:214` FAIL I1 `actual phase=Chooser introEnd=0 streetSlots=0 introNull=True`。
- 正对照 `:87-88`：`OBS control51 | phase=Intro introEnd=8500 streetSlots=9 introNull=False houseLabel='Rev41Control51's House'` PASS —— 同一场景加载路径、同 seed，仅换成 fresh 5-1（Level41, unlocks33）就正确地走 Intro 并有 9 个街景槽。**排除 probe 不会加载 intro 的可能。**
- wide `runs\w5m2r41data_1280\run.log:213-214` 同值（`:88` 5-1 对照同 PASS）。
- 后果：`rt.StreetSlots=0`、`rt.PreviewHandles=0`、`ActivePreviewActors=0`（`:216` PASS 只是记录缺失）；5-2 的 G4「预览来自真实出怪表」整段缺失。全程 0 预览不是「5-2 没有预览」的原版事实。

**把错误写成期望（需要一起退回）：**

- `src\Dev\R93W5M2Probe.cs:167` `d52.Intro is null`、`:181-183` `fresh 5-2 NO intro: boot phase Chooser directly` 的 Check、`:215` 的 no-intro 注释。作者 39/0 是围绕该错误 oracle 写的。
- `tests\PVZGodotZP.Core.Tests\World5M2CoreTests.cs:15,24` `Assert.Null(d.Intro)`；`StreetPreviewCapacityR141Tests.cs:44,52-53,61` 把「唯一允许无街景的路由关 2-5」扩展为 `new[]{"2-5","5-2"}` 并把 streetLevels 40 当期望；`docs\W5_M2_R93.md:8,44` 写「5-2 无 intro，直接 Chooser」。**没有任何原版证据支持，原版源码直接相反**（见上）。按 FIDELITY_GATES G7 必须改回：修复数据/探针/核心断言 + 还原旧不变量（只允许 2-5 因非滚动 cutscene 例外）。
- 修法方向（供制作）：按 5-1/4-2 的通用 intro 模板为 5-2 补 `intro`：`durationTicks 8380`、camera 通用 keyframes、`houseLabel.textKey=PLAYERS_ROOF`、`streetZombies` 来自 5-2 真实波表（allowed 5 型，`capacity=10` 默认，项目 enum 顺序 Z_01,Z_02,Z_05,Z_03,Z_21）、music chooseyourseeds + fade；**不加 dave**（5-2 无 Dave）。之后 `Phase=Intro`、街景预览按 `PlaceStreetZombies` 派生、confirm 后同一条 cutscene 时间轴接 Chooser。`dave` 缺失本身不是错。

### 3.2 FAIL-02（严重 · replay）finished-adventure replay 5-2 的波表仍是首通 20 波

**原版：** `Board.cpp:611-615` `mNumWaves = gZombieWaves[mLevel-1]; if (!IsFirstTimeAdventureMode() && !IsMiniBossLevel()) mNumWaves = mNumWaves < 10 ? 20 : mNumWaves + 10;` → 5-2 finished = **30**；`Board.cpp:671-674` `else if (IsAdventureMode() && HasFinishedAdventure() && mLevel != 5) aZombiePoints = aWave*2/5 + 1;`（首通才是 `aWave/3+1`）；旗波按 `GetNumWavesPerFlag()/IsFlagWave`（549-561）→ 9/19/29。`HasFinishedAdventure()` 等价于项目 `profile.AdventureFinished`（`LawnApp.cpp:2456-2458`）。

**项目：** `LevelRuntime.cs:160-188`：`var waveSchedule = Plan.Waves;` 只有 `if (ScaryPotterActive && AdventureFinished && Points) waveSchedule = BuildFinishedAdventureSchedule(...)`（169-171，4-5 专用）或 `else if (IsStormyNight && ...)`（180-186，4-10 专用）。5-2 两个都不成立 → 用首通 `Plan.Waves`（20 波，base w/3+1，flags9/19）。W5-M2 新增的 `ChooserAdventureReplay`（`LevelRuntime.cs:385-388`）与 `ApplyCrazyDaveChooserPicks` 让 finished-adventure 5-2 真正可达（可自动选卡、pool49），却仍用首通波表 → 半套状态。

**真窗复现（独立新 seed 20261241，AdventureFinished profile，5-2）：**
`runs\w5m2r41data_800\run.log:425-428`：R0 PASS（pool49、自动选卡 [CHOMPER,WALL_NUT,CABBAGE_PULT]、bank3）；`:427` `OBS replay-wave | actualWaveCount=20 planWaves=20 budget10Base=4 firstTimeBudget10Base=4`；`:428` FAIL R1 `actualWaveCount=20 budgets=20 budget10Base=4`。wide `:425,428` 同值。**原版应为 30 波、budgets count 30、wave10 base=5、wave29 isFlag=true**；本席用源公式算出的 30 波首项：base(10)=5、plain(19)=min(9,8)=8、…；连 `WaveReplayRules.BuildFinishedAdventureSchedule(5-2.Waves,data)` 本身都能产出（因 5-2 `IntroducedZombieTypeIndex<0` 不触 35-37 的拒绝），只是从未被 5-2 调用（`src\Simulation\WaveReplayRules.cs:28-139`）。`W5_M2_R93.md:61` 的 replay 只在 chooser 层比 bank，没走到 Battle。

**范围张力（老实写明）**：`WORLD5_SCOPE.md:37` 当时说「本轮首通范围明确不接 replay 加波，firstCountdownReplay 只填字段」。但 W5-M2 自行实现了 replay-only 的 CrazyDave 自动选卡与真实 pool49（`ChooserAdventureReplay`/auto-pick/tooltip lock），**finished replay 已经可达且被这一轮宣称**；此时波表仍是首通数值就是实际行为错。请 lead 二选一并要求制作明确：要么把 replay 波表一起按源接上（30 波/2/5 公式/旗 29；5-1 的 BUNGEE intro 需另处理，`BuildFinishedAdventureSchedule` 当前拒绝 introduced 型）；要么在声明/门禁里明确禁用/标注 W5 的 finished-replay（把 auto-pick 限定回尚未开放的范围），不能像现在「选卡是 replay，波表是首通」的混合。**本轮按源算 FAIL-02。**

### 3.3 FAIL-03（中）新 `SeedChooserAdvisor.CheckStartButton` 的 NightSun 判定泛化错误

- 项目 `src\Data\SeedChooserAdvisor.cs:132-145`：`if (!SunProducerSeeds.Any(...)) return StageIsNight(definition) ? NightSun : Sun;`（136 行）。`StageIsNight` 见 74 行→`BoardGeometry.StageIsNight`。**所有 night 关**无日照植物都会显示 `SEED_CHOOSER_NIGHT_SUN_WARNING`。
- 原版 `SeedChooserScreen.cpp:627-641`：无向日葵/双子/阳光菇时，**只有** `IsFirstTimeAdventureMode() && mBoard->mLevel == 11`（2-1）用 `[SEED_CHOOSER_NIGHT_SUN_WARNING]`；其余（含 2-2..2-10 first-time 夜关、以及 finished replay 的 2-1）走 `[SEED_CHOOSER_SUN_WARNING]`。两条文案不同（项目 EN 资源：NightSun = "Now that it's nighttime, you need sunflowers more than ever..."；Sun = "You haven't chosen any sun producing plants..."）。
- 实测：`runs\w5m2r41data_800\run.log:429-430` `OBS warning-2-2 | terrain=night no-sun-picked CheckStartButton=NightSun`。2-2=mLevel12；该代码路径是 W5-M2 新增（`TryStartChooserCheckingWarnings` → `CheckStartButton`，任何选关卡按 Start 都走），所以旧夜关行为被这一轮改了。
- 修法：按源只给 first-time mLevel==11 (2-1) 的 NightSun；其余 night 用 Sun。需要 mLevel/关卡类判定时走数据或 profile 快照（不要新增关卡 id 字面量；`LevelIdGate` 禁止通用规则里写 id；可由数据字段/首通 flag 表达）。

### 3.4 FAIL-04（中）新 advisor 没有 `CheckSeedUpgrade`（以及其它 `OnStartButton` 分支）

- 项目 `SeedChooserAdvisor.CheckStartButton` 在 Flyer 后直接 `return None`（`SeedChooserAdvisor.cs:132-145`）；`SeedChooserStartWarning` 枚举（25-33）连 Upgrade 都没有。
- 原版 `SeedChooserScreen.cpp:688-696` 在 OnStartButton 末尾依次 `CheckSeedUpgrade(GATLINGPEA,REPEATER) / (WINTERMELON,MELONPULT) / (TWINSUNFLOWER,SUNFLOWER) / (SPIKEROCK,SPIKEWEED) / (COBCANNON,KERNELPULT) / (GOLDMAGNET,MAGNETSHROOM) / (GLOOMSHROOM,FUMESHROOM) / (CATTAIL,LILYPAD)`：选了升级植物但没选对应基础植物 → `DisplayRepickWarningDialog("[SEED_CHOOSER_UPGRADE_WARNING]")`，答案为 NO 时不关选卡。`CheckSeedUpgrade` 599-608。
- 可达性：fresh pool34 没有升级植物，所以 5-2 fresh 不走；但 W5-M2 新增的 finished-adventure replay pool49 含全部升级植物（本席 `rt2.ChooserPoolSeedIds.Count=49`），玩家选 `GATLING_PEA` 不选 `REPEATER` 时真实源码会弹窗，项目不弹。
- 实测：`run.log:431-432` `OBS warning-upgrade | 5-2 replay49 chosen GATLING_PEA without REPEATER -> CheckStartButton=None ...`。
- 同段源码还有 `mLevel==11 first-time 不选 PUFFSHROOM`（620-626）、`mLevel==21 不选 LILY_PAD` 的 `LILY_WARNING`（642-655）、`FlyersAreComming()` 是扫实际 `mZombiesInWave`（568-583）而项目用 `AllowedZombies.Any(BALLOON)`、challenge 各分支（612-618,664-686）、CheckSeedUpgrade 以上 8 对——都是新 `CheckStartButton` 对其自称覆盖的 `SeedChooserScreen.cpp:610-662` 的缺项。**本轮只把「NightSun 泛化」与「upgrade 缺失」计两条可复现 FAIL**；其余同源缺项列为需一起核的残余（不要只修这两条）。

## 4. 本轮真窗新证据（真实指针，双窗）

源码：`work\w5-m2-review1-data-r141\scratchproj\src\Dev\W5Review41DataProbe.cs`（SHA256 `1E26D1C2…3075`）；`.tscn`；runner `work\w5-m2-review1-data-r141\run-scratch41.ps1`；scratch build `scratch-build.log`（0 errors / 159 warnings）。

| 窗 | 结果 | 日志 |
| --- | --- | --- |
| 800×600 | exit1（因为 4 条 source-oracle FAIL）；**16 PASS / 4 FAIL**；window=800x600 visible=800x600 offset=(0,0) | `runs\w5m2r41data_800\run.log:14,433`；SHA256 `5230CF4102FB81FC…ADFDBFB2`，804 行 |
| 1280×720-Wide | exit1；**16 PASS / 4 FAIL**；window=1280x720 visible=1066x600 offset=(133,0) | `runs\w5m2r41data_1280\run.log:14,433`；SHA256 `4D387C4EF45F2BF4…476197BA55`，808 行 |

**新 seed 20261241**；profile fresh 5-2 = Level42/unlocks34（含 FLOWER_POT）/AdventureFinished=false；replay = Level42/finished=true/pool49。步骤（800 行号）：

| 组 | 实测 | 判定 |
| --- | --- | --- |
| S0 window | 两窗 resolution/visible 正确 | PASS |
| D1 data | 5-2 v3 pool34 allowed5 waves20 flags9,19 reward KERNEL_PULT next5-3 | PASS |
| C0 control | fresh 5-1：phase=Intro introEnd=8500 streetSlots=9 houseLabel非空（`:87-88`） | PASS |
| I1 | fresh 5-2：phase=Chooser introEnd=0 streetSlots=0 introNull=True（`:213-214`） | **FAIL-01** |
| A0/A1 | fresh 5-2 Interactive 34 卡==pool、req6、5 行（`:215`）；34 标题/正文 EN 全非空（`:217`） | PASS |
| P0 | fresh 5-2 preview slots0 / handles0 / ActivePreviewActors0（`:216`）＝缺 intro 后果 | 记录 |
| H1 | **真指针** hover 12 卡：PUFF/SCAREDY/SEA→NOCTURNAL_WARNING；SPIKEWEED/GRAVE/PLANTERN/LILY/TANGLE→NOT_RECOMMENDED_FOR_LEVEL；FLOWER_POT/TORCHWOOD/CABBAGE/SUNFLOWER→空；tooltip 非空。800：Puff rect 137x51；FLOWER_POT 111x39；TORCHWOOD 149x39（`:218-221`）。wide 内容坐标 −133 抵消后 screenX 同值 | PASS |
| B1 | 真指针点 6：`[SUNFLOWER,PEASHOOTER,WALL_NUT,CABBAGE_PULT,SNOW_PEA,CHERRY_BOMB]` bank6/6 全 InBank、flight0（`:228`） | PASS |
| B2 | 真指针 Let's Rock（有日照无花盆）→ `_chooserWarningKey=SEED_CHOOSER_ROOF_WARNING`、仍 Chooser/Interactive、6 选不变、tooltip 隐藏（`:230-231`） | PASS |
| B3 | 真指针点 modal Pick Again → 清 warning、回 Interactive、6 选保留、未确认（`:234`） | PASS |
| B4 | 真指针点 InBank 的 SNOW_PEA → bank5、它回 InChooser、FLOWER_POT InChooser（`:236`） | PASS |
| B5 | 真指针点 FLOWER_POT（seedIndex33，row4 col1）→ slot5、bank6、InBank、Start enabled（`:238`） | PASS |
| B6 | 真指针 Let's Rock（有花盆）→ warning 空、Confirm、`rt.ChooserSelected` == 指针 bank（6）、UI SlidingOut、phase LawnLay（`:245`） | PASS |
| B7 | 推进到 Battle tick1：BattleCards==6 同序、`RoofFlowerPotsPlaced=20`、sun50、previewNow0（`:299-300`） | PASS |
| R0/R0b | replay49 **独立 MT oracle**：picked=[CHOMPER,WALL_NUT,CABBAGE_PULT]、bank3、Dave locked；weights TORCHWOOD0、UMBRELLA1、weight1=24（`:425-426`） | PASS |
| R1 | replay 5-2：`WaveCount=20 budgets=20 budget10Base=4`（`:427-428`） | **FAIL-02** |
| X1 | 2-2 无日照 → `NightSun`（`:429-430`） | **FAIL-03** |
| X2 | 5-2 replay49 GATLING_PEA 无 REPEATER → `None`（`:431-432`） | **FAIL-04** |

- 800 与 wide 除宽屏坐标外逐值同；**wide 的真指针 Pick Again / 取消 / 选 FLOWER_POT / Start 都真实生效**（不是 API 直调），说明新 modal 在 wide 的真实指针输入路通（本席没做 modal 像素 A/B）。
- 本 probe 的「FAIL」是 source-oracle 断言失败（产品缺陷）；除 4 条外没有别的 unexpected FAIL。exit1 是脚本约定（`Quit(_failed==0?0:1)`），**不是 probe 崩溃**。日志末尾 552–805 是 stderr 的 FAIL 重印。

**独立 JS MT oracle（`independent_picks.js`）**：标准 MT19937（seed=boardSeed+0+1×101+42），每次 `(out & 0x7fffffff) % total`，按 plant.seedIndex 序 weights。seed 20261241 → levelSeed 20261384 → `CHOMPER,WALL_NUT,CABBAGE_PULT`（replay49 有效 weight1=24）；seed 20261225 → 20261368 → `CHOMPER,MARIGOLD,REPEATER`（与 R93 `W5_M2_R93.md:61` 的 bank-order 同）；seed 0 → `CHOMPER,THREEPEATER,MELON_PULT`，seed 1 → `PUMPKIN,TALL_NUT,CHOMPER`，seed 20261213 → `CABBAGE_PULT,SNOW_PEA,JALAPENO`，0xDEADBEEF → `GARLIC,PEASHOOTER,THREEPEATER`。本轮只把 seed 20261241 写进真窗断言。

## 5. 其它核对 / 未发现新问题

- 5-1 边界：`5-1.json` 未改（pool33 无 FLOWER_POT、intro 在、dave1201、music graze、reward FLOWER_POT、next5-2）；fresh 5-1 真窗仍 Intro（8500/9 槽）。`R49W5M1Probe` 本轮未重跑（按 lead 范围，只留基线；基线 validate/golden/selftest 全绿）。
- `SeedChooserAdvisor` 的 source 对应：`NotRecommendedForLevel`（Board.cpp:9048-9080）8 flag 与源码一致；`NotRecommendedToPick` 只清 Nocturnal（317-323）；tooltip 优先级 Dave>Nocturnal>generic（891-909）；`CrazyDaveSeedWeights` 排除 NotRecommended/upgrade/Imitater/Umbrella/Blover，然后 BUNGEE/CATAPULT→Umbrella1、BALLOON/fog→Blover1、roof→Torchwood0（226-274）逐行一致；fresh34 weight1=18；replay49=24 且 UMBRELLA_LEAF=1。
- 工具函数：`TooltipWrapWidth/BoxWidth/BoxHeight` 新参、warning 高度公式——本轮视觉/像素未评（另有 VISUAL 席）；本席只验 warningKey 与矩形非空/在 span。
- 5-2 `presentation.gameOverArt=gameover_1_2.png` 与 5-1 同（W5_M1_R49 已知余项，本轮不新增；不是本轮 FAIL）。
- `docs\CURRENT_CAPABILITIES`：42 routed / 8 pending 与实测一致；capability check current。

## 6. 未跑 / 未证（不写成 PASS）

- 按 lead 范围未重跑 1-1..4-10 旧全量/旧探针、未复跑作者 R49/R93 探针（R93 的 39/0 已知含错误 oracle，复跑无意义）；未做完 5-2 自然 20 波全程（到 Battle tick1 即止，之后用确定性 `SeekTo` 不是自然打完）；未验 reward 结算/解锁 KERNEL_PULT→5-3（5-1 已有 R49 路径；KERNEL_PULT 仍 dataOnly M3）。
- 未听感/录屏；未跑 HD/中文/全屏/1920×1080；未做像素 A/B、截图对比（视觉席另验）；未穷举全部 seed 的 auto-pick（新 seed 20261241 + JS 交叉 6 个 seed，均为模型级，不宣称 UI 全 seed）。
- 未验全部 8 对 upgrade 的 UI 文案/两按钮；只证「该弹没弹」。
- 未把 `WORLD5_SCOPE` 的旧「replay 不接」声明当作放行：FAIL-02 给出两种合法收敛（接全 replay 或明确禁回/标注），请 lead 决策。

## 7. 证据索引（除注明外相对 `D:\all\项目\DSH工作区`）

- 头部：`git rev-parse HEAD`=`14257f2d127dad515e45469de8a346188950534b`；`git status --short` 开工空/落盘前仅本报告。
- 原版：`work\pvz_research\_src\PvZ-Portable\src\LawnApp.cpp:431-442,573-589,2456-2458,2242-2273`；`Lawn\CutScene.cpp:496-592,619-633,663-933,871-907,921-932,1036-1070`；`Lawn\Board.cpp:549-561,600-797（611-615,671-674,717-755）,2364-2397,9048-9080`；`Lawn\Widget\SeedChooserScreen.cpp:46-206,208-274,317-323,556-566,610-698,854-945`；`Lawn\Plant.cpp:5081-5136`；`Lawn\Challenge.h:263-269,271-489`；`Lawn\Zombie.cpp:83-117`；`LawnApp.cpp:2242-2273`。
- 本席产物：`work\w5-m2-review1-data-r141\audit52.js` / `audit52.txt`（`ED8F3CD6…E187`）；`independent_picks.js`（`19216555…50FC`）；`run-baseline41.ps1`、`run-scratch41.ps1`；`build.log`、`core2.log`、`coordinate-gate.log`、`levelid-gate.log`、`capability-check.log`、`validate-data.log`、`selftest-1-1.log`、`save-golden.log`；`scratch-build.log`；`scratchproj\src\Dev\W5Review41DataProbe.cs`（`1E26D1C2…3075`，290 行）+`.tscn`（`8E5C9886…120C`）。
- 真窗日志：`runs\w5m2r41data_800\run.log`（SHA256 `5230CF4102FB81FC5A98CC785326C632AACD284B7FF7FBE3DA06BBCCADFDBFB2`）；`runs\w5m2r41data_1280\run.log`（`4D387C4EF45F2BF4F7F2046FF8FEE69F8AF2ADB37CCF077C66B24D476197BA55`）。
- 项目锚点：`src\Level\LevelRuntime.cs:160-188,253-257,289-291,293-316,323-327,385-388`；`src\Data\SeedChooserAdvisor.cs:132-145`；`src\Data\Levels\5-2.json`（无 intro；其余见 §2）；`src\Simulation\WaveReplayRules.cs:28-139`；`src\Dev\R93W5M2Probe.cs:167,181,215`；`tests\PVZGodotZP.Core.Tests\World5M2CoreTests.cs:24`；`tests\PVZGodotZP.Core.Tests\StreetPreviewCapacityR141Tests.cs:44,52-53,61`；`docs\W5_M2_R93.md:8,44,61,93`；`docs\WORLD5_SCOPE.md:37,45-58,83-91`。

**最终判定（W5-M2 第一轮数据 / 交互 / 预览席，HEAD 14257f2）：FAIL — 4 个新 FAIL（FAIL-01 5-2 缺 intro；FAIL-02 finished-adventure replay 用首通波表；FAIL-03 NightSun 泛化；FAIL-04 CheckSeedUpgrade 缺失）。** 其余 5-2 v3 数据字段/pool34/allowed/budgets/reward/route/count 与 fresh 真指针选卡流均通过；本结论只覆盖已执行范围，待制作修复 + 全部三席重验。
