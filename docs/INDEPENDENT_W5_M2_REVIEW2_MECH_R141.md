# W5-M2 第二轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m2-review2-mech`（W5-M2 第二轮机制/音频只读席）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review2`。
> 项目 `D:\all\项目\PVZGodotZP`，审定 HEAD=`61767fbd145030092d7009c3eabb2c1a16c1a70f`（`61767fb`，W5-M2 首轮三审 FAIL 修复）。开工时 `git status --short` 仅有另两位审阅者新增的 DATA/VISUAL 报告；本席未改 production/test、未 commit，主仓只新增本文件。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。`work`=`D:\all\项目\DSH工作区\work`。
> 已读：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` 的 5-2/5-1、intro、replay、选卡/M2 段；`docs\W5_M2_R93.md`、`docs\W5_M2_R94.md` 全文；`docs\INDEPENDENT_W5_M2_REVIEW1_{MECH,DATA,VISUAL}_R141.md` 全文；`W5_M1_R49..R93.md` 各轮标题/结论（R49、R93 与 R94 提及的邻接段细读）。
> 改动审阅：`git diff 14257f2..61767fb` 的 13 个源码/测试文件逐项读过；原版 `SeedChooserScreen.cpp:556-698`、`ToolTipWidget.cpp:117-150,205-240`、`LawnApp.cpp:2275-2322`、`Board.cpp:600-811`、`MTRand.cpp:115-119`、`WaveReplayRules.cs` 对照。
> **本轮动态复验边界（必须先看）**：按 lead 在 01:31 的“立即落盘、不再扩跑”指示，本席停止在探针准备阶段；本轮**没有完成任何新的独立真窗运行，也没有可计入的独立探针日志/Core 测试日志**。没有把作者 R94 的 55/0、R49 的 144/0 或作者截图当作本席 PASS。下面两条 FAIL 是对 HEAD 源码的**确定性静态源码对照**（非推测），其触发条件与源码推导完整写出；动态复现因收束未跑。

## 0. 结论（先给 lead）

**FAIL — 第二轮机制/音频席在已完成的源码对照范围内发现 2 个新的可触发源码偏差。** 首轮 3 条机制 FAIL 的修复在静态对照上均已对上（§3）；未发现新的音频缺陷（本轮无运行时音频证据，只做源码核对）。

| 编号 | 级别 | 摘要 | 直接证据 |
| --- | --- | --- | --- |
| **W5M2R2-MECH-01** | 中 | **OnStartButton 的多条警告不串联：只显示第一条；点 YES 直接 `ConfirmChooser`，后续源码警告全部被跳过。** 例：fresh 5-2 选了 6 张无日照、无 FLOWER_POT 的卡，原版应 Sun 警告→YES→Roof 警告→YES→关选卡；项目 Sun 警告→YES→直接离开选卡。 | §1；`LevelScene.SeedChooser.cs:954-995` vs `SeedChooserScreen.cpp:610-698` |
| **W5M2R2-MECH-02** | 中 | **finished-adventure 5-1 replay 的屋顶缺 FLOWER_POT 警告：原版 `mApp->HasSeedType(FLOWER_POT)` 在 finished profile 为真（49 解锁，5-1 实际 chooser pool49 含 FLOWER_POT），但项目 Roof 分支查的是静态 5-1 `seedBank.chooser.pool`（33 张，无 pot），结果为假。** | §2；`SeedChooserAdvisor.cs:190,104-111` vs `SeedChooserScreen.cpp:656-662`、`LawnApp.cpp:2275-2322` |

- 本轮没有把任何“未动态跑到”的项写成 PASS；§3 全部是**静态 PASS**。§5 列明未证/未跑。

## 1. W5M2R2-MECH-01 — 多警告只弹第一条，YES 后不再走 OnStartButton 余下分支

### 1.1 原版行为（逐分支）

`PvZ/Lawn/Widget/SeedChooserScreen.cpp:610-698` 的 `OnStartButton` 是一条顺序链：每个警告都是
`if (!DisplayRepickWarningDialog(kKey)) return;` —— `DisplayRepickWarningDialog`（同文件 556-566）在 YES 时返回 true。**YES 只表示“接受这一条、继续检查下一条”，不是直接关闭选卡。** 只有 698 行 `CloseSeedChooser()` 才确认。

5-2 fresh 可实际同时命中两条：
1. `627-641`：没有 SUNFLOWER/TWIN_SUNFLOWER/SUN_SHROOM 且非 last_stand → 首次 5-2（mLevel42 ≠ 11）走 `else if (!DisplayRepickWarningDialog("[SEED_CHOOSER_SUN_WARNING]")) return;`。YES 后**继续往下执行**。
2. `656-662`：`StageHasRoof() && !PickedPlantType(SEED_FLOWERPOT) && mApp->HasSeedType(SEED_FLOWERPOT)`。fresh 5-2 的 pool34 在 5-2 数据 `seedBank.chooser.pool` 末尾就含 FLOWER_POT（`5-2.json:29-64`，FLOWER_POT 在 63 行）；原版 `HasSeedType` 的 default 是 `theSeedType < GetSeedsAvailable()`（`LawnApp.cpp:2275` 起，default 分支约 2319-2320），fresh 5-2 `GetSeedsAvailable()==34`，FLOWER_POT SeedType=33<34 为真 → 应弹 **`SEED_CHOOSER_ROOF_WARNING`**。
3. 后续 680-686 的 Flyer（5-2 allowed 不含 BALLOON）不走；688-696 的 8 对升级（fresh pool34 无升级）不走；最后 Close。

### 1.2 项目实际

- `src/Level/LevelScene.SeedChooser.cs:954-984` `TryStartChooserCheckingWarnings()`：只调用一次 `SeedChooserAdvisor.EvaluateStartButton(...)`，得到**一个** `decision`；`decision.Warning != None` 时设置 `_chooserWarningKey/_chooserWarningMessageText`、播 buzzer 后 `return;`（979）。`EvaluateStartButton`（`SeedChooserAdvisor.cs:178-201`）每命中第一条就 `return Warn(...)`，没有输出剩余警告列表。
- YES 分支 `LevelScene.SeedChooser.cs:990-996`：清掉 warning 字段后，**995 行无条件 `ConfirmChooser(_chooserSelection.ToList())`**。没有再次调用 `TryStartChooserCheckingWarnings`，也没有队列/已接受索引。
- 因此 5-2 fresh “无日照、无 pot” 的实现路径固定为：Start → `SEED_CHOOSER_SUN_WARNING` → 点 YES → 进入 `ConfirmChooser`/`LawnLay`，原版下一条 `SEED_CHOOSER_ROOF_WARNING` 永远不弹。重放 5-2 里可选的 Roof→Upgrade 等多条同理会丢后续；两条以上同时满足时原版逐条确认，项目只确认第一条。

### 1.3 确定性触发选择（fresh 5-2）

`[PEASHOOTER, CHERRY_BOMB, WALL_NUT, POTATO_MINE, SNOW_PEA, CHOMPER]` 六张都在 5-2 pool34（`5-2.json:30-64`）；不含 SUNFLOWER/TWIN_SUNFLOWER/SUN_SHROOM，也不含 FLOWER_POT。首次通过 5-2 的 profile（Level42、unlocks34、未 finished）下：
- `EvaluateStartButton(def52, sel, firstTimeAdventure:true, ...)` 到 `186-187` 行返回 `Sun`（枚举 `SEED_CHOOSER_SUN_WARNING`）——这与 R94 修复的第一条一致；
- 但按照 `SeedChooserScreen.cpp:630-641,656-662`，对 SUN 点 YES 之后必须继续检查 roof 并弹 `SEED_CHOOSER_ROOF_WARNING`。项目 995 行已 `ConfirmChooser`，所以这是可实现、未覆盖的偏差。

### 1.4 影响 / 修法

- 影响：中。首次 5-2 正常的“忘带日照 + 没选花盆”组合就会少一次关键提醒（花盆提醒是 5-2 新增入口的核心提示）；replay 还能发生 Roof/Upgrade 等后续被跳。玩家没有机会在确认第一条后看到后续警告。
- 修法：让 advisor 返回**按源码顺序的全部命中警告**（或返回带剩余队列的分页决定）；`TryStartChooserCheckingWarnings` 只在队列空时才 `ConfirmChooser`。YES 处理不应直接 `ConfirmChooser`，应清当前提示后推进到下一个未确认警告；REPICK 清队列回 Interactive。新增 fresh5-2 无日照+无 pot 的 `Sun→YES→Roof→YES→LawnLay` 测试，以及 replay 的 Roof→YES→Upgrade 链。

## 2. W5M2R2-MECH-02 — finished 5-1 replay 缺 FLOWER_POT 屋顶警告（HasSeedType 用错等价物）

### 2.1 原版

- `SeedChooserScreen.cpp:656-662`：`if (mBoard->StageHasRoof() && !PickedPlantType(SEED_FLOWERPOT) && mApp->HasSeedType(SEED_FLOWERPOT))` → `[SEED_CHOOSER_ROOF_WARNING]`。第三个条件是**玩家是否已解锁 FLOWER_POT**（`LawnApp.cpp:2275` `HasSeedType`；default 分支 `theSeedType < GetSeedsAvailable()`）。
- `HasFinishedAdventure()` 时 `GetSeedsAvailable()` 返回 49（`SeedChooserPolicy.cs:168-175` 同一原版公式，`LawnApp.cpp:2456-2459` IsFirstTimeAdventureMode 的 !finished）。FLOWER_POT SeedType=33<49 → `HasSeedType(FLOWER_POT)==true`。
- 因此：**任何 finished 存档重玩屋顶关（5-1 是最早可复现的屋顶关）**，若 chooser 里没有选 FLOWER_POT，原版在 OnStartButton 的 roof 分支会弹出要求确认的 `SEED_CHOOSER_ROOF_WARNING`。

### 2.2 项目实际（完整链）

1. finished profile 时 5-1 确实进入 finished replay chooser：`LevelRuntime.cs:395-397` `ChooserAdventureReplay => snapshot.AdventureFinished==true && !Plan.IsMinigame && Plan.Handler=="adventure"`（5-1 的 Type/Handler 是 adventure）；`LevelRuntime.ChooserIsFirstTimeAdventure` 为 false。
2. 5-1 的实际 chooser pool 是 49 且含 FLOWER_POT：`SeedChooserPolicy.Evaluate`（`SeedChooserPolicy.cs:226-234`）用 `AvailableSeeds(data, profile.Unlocks)` 作 candidates；只有顶层 `definition.Chooser?.Pool` 才过滤。`5-1.json` 只有 `seedBank.chooser.pool`（24 行起），没有顶层 `chooser`，因此不参与该过滤；finished 的 `profile.Unlocks` 为 49 项。作者 R94 自己也记录 finished replay 实际 pool49（`docs/W5_M2_R94.md:18`）。所以 `mApp->HasSeedType(FLOWER_POT)` 的等价事实是 **true**。
3. 但 `SeedChooserAdvisor.EvaluateStartButton` 的 Roof 判定（`SeedChooserAdvisor.cs:190`）是 `StageHasRoof(definition) && !Picked(chosen, FlowerPot) && UnlockedForAutoPick(definition, FlowerPot)`；`UnlockedForAutoPick`（同文件 104-111）在未传 `availableSeedIds` 时读 `definition.SeedBank.Chooser.Pool`。5-1 的这个静态池是 **33 张且不含 FLOWER_POT**（`5-1.json:24-65`）→ 返回 false。
4. UI 调用 `EvaluateStartButton` 只传 `_runtime.Definition, _chooserSelection, _runtime.ChooserIsFirstTimeAdventure, actualWaveZombies`（`LevelScene.SeedChooser.cs:962-963`），**没有把实际 `ChooserPoolSeedIds` 或解锁状态传入**；这个错误分支在真实 UI 唯一入口成立。

### 2.3 确定性触发例

- profile：AdventureFinished=true，Unlocks=全部49（finished replay）。关卡 5-1，seed 20261250。
- 项目 auto-pick（本席仓外独立 JS `work/w5-review2-m2-mech-r141/oracle2.js` 按源码权重算 L41）应为 `[POTATO_MINE, WALL_NUT, CACTUS]`；再经真实 chooser 选 `SUNFLOWER, PEASHOOTER, CHERRY_BOMB`，得到 6 张：`[POTATO_MINE, WALL_NUT, CACTUS, SUNFLOWER, PEASHOOTER, CHERRY_BOMB]`。含日照、不含 pot、不含任何升级（因此 688-696 不触发），5-1 波表实际无 BALLOON（flyer 不触发），非特殊模式（art 不触发）。
- 原版：前面 Sun/Lily/Pool 均过；656 行 roof 真、未选 pot 真、HasSeedType(FLOWER_POT) 真 → **`SEED_CHOOSER_ROOF_WARNING`**。
- 项目：`UnlockedForAutoPick(definition51, FLOWER_POT)` 对 5-1 静态 pool33 为 false → 跳过 roof；后续无命中 → `None` → `TryStartChooserCheckingWarnings` 直接 `ConfirmChooser`，**不弹屋顶警告直接离开 Chooser**。

### 2.4 影响 / 修法

- 影响：中。finished 5-1 replay 的 5-1 屋顶选卡少原版花盆提醒。根因是 R93 的 `UnlockedForAutoPick(definition, FlowerPot)`（当时 5-1 仅 fresh 33 池碰巧等价）在 R94 把 finished replay 开放到 5-1 后不再等价于源 `HasSeedType`。若 lead 把“5-1 finished replay”整体认定为不在 W5-M1 范围，也至少应在 advisor 的 `HasSeedType` 等价条件上关掉这条错误；目前它是可达的 chooser 行为。
- 修法：给 `EvaluateStartButton` 增加实际 chooser pool/可用种子参数（UI 传 `_runtime.ChooserPoolSeedIds`，或传 profile 解锁/IsFirstTime 快照），Roof 条件用 `actualPool.Contains(FLOWER_POT)`（等价 `HasSeedType`）；不要用 `definition.SeedBank.Chooser.Pool` 作 HasSeedType。加 finished 5-1 replay 6 张无 pot → `SEED_CHOOSER_ROOF_WARNING` 的 Core/真窗断言（fresh 5-1 仍不弹；5-2 fresh/replay 仍弹）。

## 3. 首轮修静态复核（全部为源码级，不是动态 PASS）

| 首轮项 | R94 修法 / HEAD 位置 | 本席静态结论 |
| --- | --- | --- |
| MECH-01 warning tooltip 高度 | `SeedChooserLayout.cs:249` warning reservation 改 `titleAscent+2`；draw pen 仍 body ascent（`LevelScene.SeedChooser.cs:1665` 前后） | 对 `ToolTipWidget.cpp:137-149`：`hasTitle?titleAsc+8:6` + `warning?titleAsc+2:0` + `lineCount*bodyAsc + lineCount*2-2`，一致。未跑新真窗，未量 50。 |
| MECH-02 FlashWarning | 新字段 `LevelScene.SeedChooser.cs:73`；Dave-lock 点击置 70（856）；`AdvanceChooserTick` 每 tick 递减（427）；draw `counter>0 && counter%20<10 ? Black : Red`（1665-1668）；Reset/警告 modal 清 0（121,975,992,999） | 对 `ToolTipWidget.h:58-59` 与 `ToolTipWidget.cpp:219-222` / `SeedChooserScreen.cpp:522,1059-1063` 一致。未跑真窗红黑序列。 |
| MECH-03 SRand(0)→4357 | `SeedChooserAdvisor.cs:255-257` 在 `LevelRandSeed` 为 0 时置 4357 后 new Mt19937 | 对 `MTRand.cpp:115-119` 一致；未改全局 `Mt19937`（对照 `StormyNightRules` 旧实现）。未跑真窗 seed0。 |
| DATA-F1 5-2 intro | `5-2.json` 新增 intro：durationTicks8380、5 kf 末 6000、PLAYERS_ROOF、street types `[Z_01,Z_02,Z_05,Z_03,Z_21]`、capacity10、chooseyourseeds、无 Dave；`LevelRuntime.cs:261-265` IntroEnd=camera last + DaveShift | 程序化比较：5-2 intro 与既有 5-1 intro 字节仅 `streetZombies.types` 不同（5-1 `[Z_01,Z_02,Z_21]` → 5-2 五类）；顺序等于 5-2 allowed 的 source enum 顺序（Z_05=pole, Z_03=bucket），与 R94 声明一致。未跑 Intro→Chooser 真窗。 |
| DATA-F2 5-2 replay 30 波 | `LevelDefinition.FinishedAdventureReplaySchedule`，仅 5-2 true；`LevelRuntime.cs:187-194` 通用 finished-adventure 分支 → `BuildFinishedAdventureSchedule`；5-1 有 introduced BUNGEE 不进入 | 对 `Board.cpp:611-615,671-674,680-693` 与 `WaveReplayRules.cs:28-139`：20→30、base=wave*2/5+1、flags 9/19/29、末波 missing；静态一致。未跑真窗到 Battle。 |
| VIS-01 EN warning 真表 | `LevelLocalization.EnglishRewardKeys` 加 CRAZY_DAVE_WANTS/NOCTURNAL_WARNING/NOT_RECOMMENDED_FOR_LEVEL/SEED_CHOOSER_*_WARNING×10/DIALOG_WARNING/DIALOG_BUTTON_YES/NO/REPICK_BUTTON/NOT_ALLOWED_ON_THIS_LEVEL/FULL_VERSION_ONLY；tooltip/modal 去掉自造 fallback、用 `_loc.Text(key, string.Empty)` | 逐个读 `assets_local/generated/startup_slice/text/LawnStrings_almanac_en.json`：20 个 key 全部存在且非空（如 NOCTURNAL=`Nocturnal - sleeps during day`，ROOF=`Are you sure want to play this level without flower pots?`，REPICK=`Re-pick`，升级模板含 `{UPGRADE_TO}/{UPGRADE_FROM}`）。代码加载路径静态一致。未看新截图。 |
| DATA-F3/F4 OnStartButton | `SeedChooserAdvisor.cs:148-223,178-207`：Puff only firstTime&&Index11；NightSun 只 firstTime&&Index11；Lily firstTime&&Index21；8 对升级源序；Flyer 用实际 `WaveZombiePlan`；UI 替换 `{UPGRADE_TO}`/`{UPGRADE_FROM}` 为 `CardDisplayName` | 上述各条**单条**静态均与 `SeedChooserScreen.cpp:612-696` 一致（包括 R94 之前的 NightSun 泛化已撤回）；但整链仍有 §1/§2 两个漏洞，不能算完整 PASS。另：`FlyProtectionCurrentlyPlanted` 项目把 BLOVER 也算 planted（源 585-597 只 CATTAIL/CACTUS），但 UI 不传 plantedSeedIds，chooser 阶段不可达，未计 FAIL；`IsSurvivalRepick/IsSurvivalMode` 项目无 survival 模式，未计。 |

## 4. 新方法 / 与首轮不同的角度

1. 对 **R94 新增的整条 OnStartButton 链**做“YES 之后”控制流比对：首轮只指出缺分支；本轮把每个 `if (!DisplayRepickWarningDialog) return;` 的 continues-after-YES 语义与项目 `HandleChooserWarningDialogClick` 对照，发现多警告链缺失。
2. 对 Roof 警告的第三个条件做**状态空间反例**：不只 fresh 5-2（R93/R1 用过的 33/34 池），而是 finished profile（49 解锁）重玩 5-1；用 `SeedChooserPolicy.Evaluate` 的候选池构造证明“实际 pool 与静态 pool 不同”，暴露 `UnlockedForAutoPick` 不再等价 `HasSeedType`。
3. 新 seed 20261250、新独立 JS oracle：`oracle2.js`（仓外）按 seedIndex 顺序与源码权重算得 L42 replay `[CHERRY_BOMB,SNOW_PEA,REPEATER]`、L41 replay `[POTATO_MINE,WALL_NUT,CACTUS]`；另算 L42 replay seed0→SRand4357 `[CACTUS,GARLIC,SNOW_PEA]`。这些只作为触发选择/oracle 准备，动态比对未跑。
4. 已备但未完成：仓外 `work\w5-review2-m2-mech-r141\scratchproj`（src 与主仓 HEAD 逐文件 hash 一致，仅额外 `src\Dev\W5M2Review2MechProbe.cs/.tscn`）、runner `run-mech-review2.ps1`。因 lead 收束没有完成有效运行，**不引用其任何结果**。

## 5. 未证 / 未跑（不得算 PASS）

- 本轮没有成功的动态探针/截图/双窗对比；未复跑官方 `R93W5M2Probe`、未跑自己的 `W5M2Review2MechProbe`、未跑 `dotnet test`、validate-data、selftest、golden、CoordinateGate、LevelIdGate、capability `--check`。
- 未复跑 `R49W5M1Probe`（5-1 fresh/奖励）；未重扫 4-1 之前或第四大关旧全量真窗；未做音频听感/录波（runner 即使运行也是 mute）。
- §3 的“对上了”仅指静读 HEAD 代码/数据与源；没有新动态证据证明 visual 像素/帧时序/实际渲染。R94 文档中的 55/0、144/0 是作者自报，本席未复跑，未作为本席 PASS。
- 未把 §3 未列的其它候选写成 PASS；未发现新的可确认音频问题，只是没有动态证据。

## 6. 证据/复现索引

- 原始对照：`work\pvz_research\_src\PvZ-Portable\src\Lawn\Widget\SeedChooserScreen.cpp:556-566,568-608,610-698,1057-1063`；`Lawn\ToolTipWidget.cpp:117-150,205-240`；`Lawn\ToolTipWidget.h:58-59`；`Lawn\Board.cpp:600-811`；`src\LawnApp.cpp:2275-2322,2456-2459`；`SexyAppFramework\misc\MTRand.cpp:115-119`。
- 项目 HEAD 点：`src\Level\LevelScene.SeedChooser.cs:954-984`（TryStart 单次 Evaluate/return）、`986-1005`（YES 995 直 Confirm；No 999）、`853-858`（Dave lock/计数器）、`421-458`（tick/递减）、`1659-1669`（draw warning颜色）；`src\Data\SeedChooserAdvisor.cs:104-111,148-223,178-207,251-258`；`src\Data\SeedChooserPolicy.cs:226-234`；`src\Level\LevelRuntime.cs:187-194,395-400`；`src\Core\SeedChooserLayout.cs:243-251`；`src\Data\Levels\5-1.json:24-65`；`src\Data\Levels\5-2.json:24-64,75`。
- 文档：`docs\W5_M2_R94.md:18,41-43,46`（作者自报，供交叉定位）；`docs\W5_M2_R93.md:23,25,27-32`；`docs\INDEPENDENT_W5_M2_REVIEW1_MECH_R141.md:16-18,51-83`、`..._DATA_R141.md:12-19,104-128`、`..._VISUAL_R141.md:24-49`。
- 仓外准备件：`work\w5-review2-m2-mech-r141\oracle2.js`（新 seed 权重 oracle）、`...\scratchproj\src\Dev\W5M2Review2MechProbe.cs/.tscn`（独立探针草稿，未有效运行）、`...\run-mech-review2.ps1`（未成功产出日志；无证据效力）。
- 落盘后 `git status --short`：除另席 DATA/VISUAL 与本席 MECH 报告外应为空；无 production/test 改动、无 commit。

**最终判定（W5-M2 第二轮机制/音频席，HEAD 61767fb，源码静态范围）：FAIL — 2 个新 FAIL（W5M2R2-MECH-01 多警告链跳过；W5M2R2-MECH-02 finished 5-1 replay 缺 FLOWER_POT roof 警告）。** 本轮未完成动态复验；其余首轮修在静态对照上对上，未证项见 §5。
