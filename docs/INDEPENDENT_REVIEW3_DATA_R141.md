# W4 第三轮独立验证报告 — 席位 3【完整性 / 数据 / 交互 / 预览】

> 代理：`w4-review3-data`（fresh、只读；未改 production/test、未 commit；本文件是唯一新增产物）。
> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`。
> 受审快照：`D:/all/项目/PVZGodotZP`，`HEAD=fdf915b5e64490603006547b51a172d38d96251b`（`00b0d83` N-01 + `3ebc31a` F-07 Yeti + `fdf915b` Digger tunnel/RAKE）。开始时 `git status --short` 为 0 行；写报告时仓库另有同轮视觉/机制席的未跟踪报告（`docs/INDEPENDENT_REVIEW3_VISUAL_R141.md`、`docs/INDEPENDENT_REVIEW3_MECHANISM_R141.md`），不是本席产物、本席未改它们。
> 时间：2026-12-24 01:34–01:52 +08:00。
> 证据等级：`[S]` = 本地 `work/pvz_research/_src/PvZ-Portable/src`（GOTY 口径社区实现，d8be0dc）；`[P]` = 本席本次实跑/独立复算。未运行 1.0.0.1051 exe，未新做 `[O]` 反编译；下文凡只凭 `[S]` 的结论如实标明。

## 0. 结论（先给 lead）

**不通过（FAIL）。** 上一轮收尾（N-01、F-07 主链、RAKE Round6、Digger 隧道附着）的主路径本身已验证；但本轮从 **源调用点完整性** 与 **自然游玩流程** 角度新发现 2 组未被现有探针覆盖的确定性缺口，必须打回：

1. **R3-D1（新，[S]）`mSawYeti` 没接**：击杀 Yeti 后在本局点 **Restart Level**，原版下一 board 的 `PickZombieWaves` 因 `mSawYeti=true` **不再在 index15 放 Yeti**；本 port 的新 runtime 只看 profile，下一局仍排 Yeti（预览也仍出 Yeti）。两份文档把源里 `PickZombieWaves()` 与 `mSawYeti=false` 的先后顺序写反，正是漏项根因。
2. **R3-D2（新，[S]+[P]）`CutScene::PlaceLawnItems → Board::PlaceRake` 未接**：
   - **4-5 第 0 阶段无耙**：源在 `StartLevelIntro` 的 ScaryPotter 分支立刻 `PlaceLawnItems→PlaceRake`（`Challenge::InitLevel` 已先放好 15 个 stage0 罐），本 port 只在战斗中的 Dave 2702/2801 才调用 `ScaryPotterPlaceRake`，所以买了 RAKE 的玩家在 4-5 **第 0 阶段没有耙**，到第 1 阶段才出现；3 充能会在 4-5 只花 2 个。R146 只断言 2702 之后，R161 又用反射手动调 private `ScaryPotterPlaceRake`，恰好把缺的 intro 调用遮住。
   - **普通关完全不消耗 RAKE**：`StorePurchases["RAKE"]` 传入所有关卡（`LevelScene.cs:1202-1206`），但生产代码唯一消费点只有 `LevelRuntime.ScaryPotter.cs`；普通关（1-1 等）走完 intro→Battle，RAKE 仍为 1、无任何 `rake placed`。源中普通关在 intro `PlaceLawnItems→PlaceRake`（无 chooser 时 `CutScene::Update:1384-1387`；有 chooser 时由 pan-left/chooser 结束后路径）会放耙、扣充能并消耗行权重 RNG；`PickRowForNewZombie` 还会把新僵尸引到耙行。

其余结论：

- **F-07 主链 PASS（限已跑范围）**：独立重算的 4-10 重玩 30 波预算（flags 9/19/29、×3、w15 唯一 Yeti/spend17、w29 final missing6/spend44）与 `WaveReplayRules.BuildFinishedAdventureStormySchedule` 逐字段一致；R160 fresh 双窗 **38/0**、R159 首轮 **57/0** 双窗。首轮 profile 仍 20 波、无 Yeti、预览18/18无Z_20；重玩预览按源公式 `clamp(floor(c*18/total),1,c)` 得 **19 槽**（含 Z_20×1 + Ducky×1，容量仍18；源无全局限额，不是 bug）。
- **N-01 已修并复核 PASS**：R159 双窗日志 首张 splash=`alpha3/scale3`（如 serial1=100/0.708）、circle 与第三张=255/1；RNG 仍 13 抽。
- **RAKE 4-5 的 Round6 逻辑/动画本身 PASS**（800×600 R161 33/0；R146 双窗 50/0）；但自然触发时机见 R3-D2。Round2 把“水平 body span 而非 63×80 box”当缺陷是误读：源 `GetRectOverlap` 本来只算水平（Board.cpp:9019-9023），Round6 的整数水平比较是正确方向。
- **Digger 隧道粒子状态/跟随 PASS**：R151 fresh 双窗 49/0；spawn/跟随/转段/失去镐/死亡释放与锚点均对，见 §3.4。
- **仍阻断/未证**：4-10 没有从首波自然打到 20/30 波→FINAL_SEED_PACKET→Cabbage Award→存档→5-1 的 E2E；`ZOMBIES_WON→FLASH_3` 完整 11000ms、midlevel 天气/雨恢复未跑；且当前可路由关卡里没有 `finishesAdventure=true`，正常游玩无法把 `AdventureFinished` 置真（仅 fixture），F-07 的“用户可达重玩”要等 5-10 迁移。第三轮视觉席另报的 R3-V1/V2/V3、机制席另报的 R3-01/R3-02/R3-03 不是本席结论，本席没有反驳它们，仍是 blocker。详见 §6/§7。

## 1. 本轮方法（相对前两轮新增/独立）

1. **不读上一轮脚本，重写独立复算**：`work/r3data-audit.py` 直接解析 `Zombie.cpp:83-117 gZombieDefs` 的 value/startingLevel 和 `4-10.json`，按 `Board.cpp:600-797` 重算 30 波 replay 与首轮20波预算；从 R160 fresh run.log 的 `candidateCounts` 按 `CutScene.cpp:505-590` 重算预览。结果见 `work/r3data-audit.log`。
2. **外部 net10 控制台实调当前 Core**（`work/r3data-budgetcheck`，ProjectReference 到 `src/Core/PVZGodotZP.Core.csproj`）：dump `BuildFinishedAdventureStormySchedule` 的全部 30 个 budget 与同 seed `ComposeSchedule` 的 w9/w15/w19/w29 组成，和上面手算逐字段对比；`work/r3data-budgetcheck.log`。
3. **全部新 tag 真窗重跑**（`work/r142-chooser-rerun.ps1 -NoBuild`，独立 APPDATA/profile；800×600 与 1280×720 `-Wide`；default en/HD off/seed 20261213）。日志在 `runs/r3data_*`；汇总 `work/r3data-all-summary.txt`。
4. **新自然流程复现（不是利用探针私有方法）**：用外部只读 `work/ivis-live-capture.ps1` +Boot 真 `LevelScene.tscn`，给 1-1 一个 `StorePurchases={RAKE:1}`、仅 2 个解锁（保证不弹 chooser）的真实 profile，运行 Intro→LawnLay→ReadySetPlant→Battle；同时检查 profile 是否扣费/日志有无 `rake placed`。
5. **生产读写点全扫**：grep `KilledYeti|_killedYeti|PlaceRake|rakeCharges` 证明 `_killedYeti` 是只写不读、PlaceRake 仅 ScaryPotter；再回读 `CutScene.cpp` 的 `StartLevelIntro/PlaceLawnItems/Update`、`Board.cpp InitLevel/PlaceRake/PickRowForNewZombie`、`LawnApp.cpp/NewOptionsDialog.cpp` 的 restart 代码。
6. 重新 `dotnet build` 后才跑 runner（`-NoBuild`）；所有测试/探针都未改主仓。

## 2. 新 FAIL（必须打回）

### R3-D1（FAIL，新，[S]-only）击杀 Yeti 后本局 Restart：原版抑制下一 board 的 Yeti，port 仍出

**原版 [S]（文件:行）**
- `Board.cpp:1222` 先 `PickZombieWaves();`，**之后** `:1227` 才 `mApp->mSawYeti = false;`；`PickZombieWaves` 内 `:728-733`：`aWave == mNumWaves / 2 && !mApp->mSawYeti` 才 `PutZombieInWave(YETI)`。
- `LawnApp.cpp:1000-1008 FinishRestartConfirmDialog()`：`mSawYeti = mBoard->mKilledYeti; KillDialog...; KillBoard(); PreNewGame(...)`。`NewOptionsDialog.cpp:374-381` 的局内 Options→Restart 确认同样先 `mApp->mSawYeti = mApp->mBoard->mKilledYeti;` 再 `PreNewGame`。
- `Zombie.cpp:7290-7292` 的 `DropLoot()` 对 Yeti 即置 `mBoard->mKilledYeti = true`（爆头掉钻即触发，不要求真正死亡）；`CheckForBoardEdge` 的 Yeti 逃跑 `DieNoLoot` 不置该 flag。
- 因而 **AdventureFinished 的 4-10 重玩**：本局把 Yeti 打到掉头 → 暂停 Restart Level → 新 board 的 `PickZombieWaves` 看到 `mSawYeti=true`，index15 **不再 intro Yeti**（预览来自同一 `mZombiesInWave`，也不再有）；随后 `:1227` 才复位 false，所以再下一次 restart 才恢复有 Yeti。若上一局 Yeti 是逃跑（DieNoLoot），则下一局仍会出现。

**port 现状**
- `src/Level/LevelRuntime.cs:167-169` 注释写反：“`mSawYeti` is reset to false by Board::InitZombieWaves 1227 before PickZombieWaves ... not persisted across boards here”；`:170-173` 的 30 波选择只依赖 `StormyNightRules.CanSpawnYetis(yetiProfile.AdventureFinished, yetiProfile.Level)`。
- `_killedYeti` 只有写入 `LevelRuntime.Coins.cs:230` 和 getter `LevelRuntime.cs:571`；全 `src` grep 无生产读取（除 Dev 探针/注释）。`RestartLevel()`（`LevelScene.cs:5647-5671`）只 `ClearCurrentLevelResume` + `QueueLevelRestart(levelId)` + reload/ChangeScene；`QueueLevelRestart` 只带 levelId。没有任何跨 board/跨 reload 的 `mSawYeti` 或 `KilledYeti` 状态。
- 两处文档重复了错误顺序并据此得出“每次重玩都排 Yeti”：`docs/W4_LEVEL410_R141.md:153`、`docs/W4_YETI_REPLAY_R160.md:80`（“1227 在 PickZombieWaves 之前”）。

**复现（代码路径推导；未另写私有探针做完整 Restart UI 驱动）**
1) 用 `AdventureFinished=true, Level≥40` 的档进 4-10（R160 同类 fixture）→ 30 波；2) 对 w15 Yeti 造成掉头（`ApplyDamageToActor` 到 <1/3 血，`KilledYeti=true`；R160 已实测 `rt.KilledYeti==true` 在 HP449）；3) 暂停→Restart Level→确认。本 port：`RestartLevel` reload 同一 profile，`LevelRuntime` ctor 再次只按 profile 选 30 波 schedule，`_killedYeti` 已随旧 scene 丢弃 → **w15 仍有 Yeti**；原版按上面 [S]：该局 w15 无 Yeti。

**影响**：重玩流程与预览真实出怪表在“击杀 Yeti 后立刻重开”的一局出错（低/中频，但命中后必现）。不是新关卡或难度问题，是 deterministic 的源行为缺项。
**修复方向（未由我改）**：把本 board 的 `KilledYeti` 在 restart 确认时传给下一次 `LevelRuntime` 构造（与 profile 分离的 one-shot 输入，`AdventureFinished` 条件仍生效）；`PickZombieWaves` 结构在置 false 之前读取它一次；预览/波表使用同一结果；midlevel 的 `KILLED_YETI` 若 source SaveGame 有，按同一字段持久化。顺带改正两文档的源顺序。

### R3-D2（FAIL，新，[S]+[P]）`CutScene::PlaceLawnItems → Board::PlaceRake` 未实现：4-5 stage0 无耙；普通关 RAKE 不消耗/不放置

**原版 [S]（文件:行）**
- `Board.cpp:1552`（`Board::InitLevel` 末尾）`mChallenge->InitLevel();` → `Challenge.cpp:163-166` 对 ScaryPotter 先 `ScaryPotterPopulate()` 放好 stage0 的 15 个罐。之后 `LawnApp.cpp:441/588` 调 `mBoard->mCutScene->StartLevelIntro();`。
- `CutScene.cpp:865-869`（`StartLevelIntro` 内）：`if (IsFinalBossLevel() || IsScaryPotterLevel() || IsWallnutBowlingLevel()) { PreloadResources(); PlaceLawnItems(); }`；`CutScene.cpp:594-612 PlaceLawnItems()` 末尾 `mBoard->PlaceRake();`（普通关无 chooser 在 `CutScene::Update:1384-1387` 首次 update 即调；有 chooser 的关由后面 pan-left `:1224-1228` 流程调）。
- `Board.cpp:1564-1614 PlaceRake()`：ScaryPotter 时 `aGridX=7` 被每个 live pot 的 `mGridX<=aGridX && >0` 拉到 `mGridX-1`；其它关卡要求 `StageHasZombieWalkInFromRight()`（`:8744-8758`：1-1 等普通冒险关满足），`aGridX=7`；`:1591-1603` 等权行 pick（消耗共享 RNG）；`:1604` 扣 `mPurchases[STORE_ITEM_RAKE]`；`:1605-1613` 建 `GRIDITEM_RAKE`（ATTRACTING）+ `REANIM_RAKE`。
- 之后战斗中的 `Challenge.cpp:1003-1009` 在 Dave 2702/2801 才 `ScaryPotterPopulate(); PlayFoley(PLANT); PlaceRake();`（给后续阶段/下一阶段），不能代替 intro 的 stage0 调用。另 `Board.cpp:2574-2583 PickRowForNewZombie`：ATTRACTING 的 rake 会把新僵尸拉进耙行并转 WAITING（普通关效果的一部分）。

**port 现状**
- 生产代码只有 `LevelRuntime.ScaryPotter.cs:781-799 private ScaryPotterPlaceRake()`；唯一调用 `:429`，位于 `AdvanceScaryPotterDaveDialogue()` 的 `next==2702 || next==2801` 分支（且 `ScaryPotterPopulate()` 之后，与源 2702 段一致）。
- `LevelRuntime.ScaryPotter.cs:150-170 InitializeScaryPotterLevel()` 只 `ScaryPotterPopulate()`（stage0），无 PlaceRake。全 `src` grep `PlaceRake|rakeCharges`：普通关卡从不调用；`LevelScene.cs:1202-1206` 虽把 `StorePurchases["RAKE"]` 传给所有关卡、`LevelRuntime.cs:124-125` 存储它，但之后没人消费（除 ScaryPotter 的 2702/2801）。
- 普通关没有 `PickRowForNewZombie` 的 rake ATTRACTING→WAITING/拉行分支（`LevelRuntime` 里也无任何 grid RAKE item/层）。

**真实窗口复现 [P]**
1) **4-5 自然流程（R146 fresh）**：`runs/r3data_r146_43/run.log` 第 54 行 `scary potter populate stage=0 pots=15`；第 101 行 `phase=Battle tick=455 timeline=9050 battle=0 reason=battle start`；在 2702 前没有任何 `rake placed`；第 201 行 `populate stage=1 pots=20` 后第 202 行才第一次 `LEVEL scary potter rake placed grid=(4,4) chargesLeft=0`。该 profile 是 RAKE=1，若按源，stage0 的 `StartLevelIntro→PlaceLawnItems→PlaceRake` 应已在 intro 扣掉这 1 并放耙（`StartLevelIntro` 865-869，pots 已在 1552→163-166 生成）。R146 的 50/0 只断言 2702 的后续路径；R161 在 line 166-168 直接反射调 private `ScaryPotterPlaceRake` 后测试，绕过了自然时机。
2) **普通关 1-1（本轮新 live）**：`runs/r3data_rake11b_live/run.log`：profile 为 Level=1 / `AdventureFinished=false` / 仅 2 个 Unlocks / `StorePurchases: {RAKE: 1}`，无 chooser；自然到达 `Intro`→`LawnLay timeline=6000`→`ReadySetPlant timeline=8550`→`Battle timeline=10380`（run.log:81/98/106/111）。全日志无 `rake placed`/无 `LEVEL ... rake`；运行后 `appdata/r3data_rake11b_live/profiles/bootstrap.json:23` 仍 `"RAKE": 1`。按 [S] 1-1 `ChooseSeedsOnCurrentLevel()==false`→`CutScene::Update:1384-1387` 立即 `PlaceLawnItems→PlaceRake`，应扣 1、在 col7 行随机放耙并消耗一次行权重 RNG。
   （另：全解锁 1-1 的 `r3data_rake11_live` 在 chooser 阶段停止（timeline4250），也一直无 rake；该 profile 源端会等 chooser，所以不作为“已到 Battle”证据，只列为旁证。）

**影响**：买 20 金币的 3 次 RAKE 在 4-5 的 stage0 完全无效、正常关完全无效；4-5 只会在 stage1、2 消耗至多 2 次；拥有 RAKE 时的 intro 行权重 RNG 与源分叉，`PickRowForNewZombie` 的拉行效果缺失。属于“购买项功能没完成”，不是单纯美术。
**修复方向（未由我改）**：把 RAKE 抽成数据门控的 GridItem 通用生命周期（当前仅 4-5 的 ScaryPotter 专用实现不够），在 `StartLevelIntro` 等价的 CutScene PlaceLawnItems 点消费一次并对所有合法关卡生成/绘制/计时；ScaryPotter 保留 2702/2801 为下一阶段；把 rake ATTRACTING→WAITING 接入普通关 `PickRowForNewZombie`；补 stage0 与普通关的自然真窗断言（不能再用反射手动调用代替）；顺带在 `R146/R161` 增加“stage0 无耙/RAKE 尚 1”的断言。

## 3. 指定修复/数据复核（PASS/部分）

### 3.1 F-07 主链：30 波、index15、preview 19/18、首轮20无Yeti — PASS（已跑范围）

- **新跑 R160**：`r3data_r160_43`/`r3data_r160_169` 均 `R160 YETI REPLAY SUMMARY pass=38 fail=0`，exit0。
- **首轮 profile**：`WaveCount=20`，`WaveSchedule==Plan.Waves`，无 Yeti budget/plan；预览 `count=18`、`Z_20x0(c=0)`、无 Z_20 actor。**重玩 profile**：`WaveCount=30`，flags `[9,19,29]`，`yetiWaves=[15]`、w15 Yeti count=1、w29 Yeti=0，`spend=17`。日志 `r3data_r160_43/run.log`（R160 PASS 行）与 `r3data_r159_43/run.log`。
- **独立预算复算**（`work/r3data-audit.log` / `work/r3data-budgetcheck.log`）：按源 `Board.cpp:600-797` 手算 20 首轮与 30 重玩预算；首轮对 shipped `4-10.json` **0 diff**；重玩关键：w09 base4/flag plain4/afterFlag5/afterMult15/spend15，w15 base7/afterMult21/intro YETI/spend17，w19 base8/flag plain8/afterMult33/spend33，w29 base12/flag plain8/afterMult63/forced 8N+Flag 后 missing `CONE,BUCKET,JACK,BALLOON,DIGGER,POGO` /spend44；30 个 budget 与 `WaveReplayRules.BuildFinishedAdventureStormySchedule` 输出**逐字段相同**。Yeti startingLevel=40 且是 enum 中唯一 startingLevel=40 的 `ZOMBIE_*`（Zombie.cpp:103），value=4。同 seed 20261213 `ComposeSchedule` 的 w09/w15/w19/w29 条数 12/10/24/34 及内容与 R160 log 的 `[2,2,2,5,5,4,4,5,6,12,8,8,6,9,8,10,8,9,8,24,11,13,11,9,13,10,16,13,15,34]` 相符（w15 首项 `ZOMBIE_YETI`，仅 w15 有）。
- **预览独立复算**：R160 replay layout `candidates=287/287`、`candidateCounts=[0:107,2:67,4:52,15:14,16:22,17:14,18:10,19:1]`。按 `CutScene.cpp:571-590` 逐类 `max(1,min(floor(c*18/287),c))`：Z01=6,Z02=4,Z03=3,Z16=1,Z17=1,Z18=1,Z19=1,Z20=1 合计18；`StageHasPool()` 强加 Ducky `Z_11=1` 后**19**，与日志 `actors=19` 与实际 entries **逐项相等**。`Capacity=18` 与 `Count=19`并存是源 Clamp 无全局上限的真实结果；首轮 candidate=122 且无 Z20→18/18（含 Ducky）同样复算相符。
- **Z_20 真窗行为**：R160 fresh 断言 `SpawnWave(15)` 恰1只 Z20、1350HP、state0/timer 1500..2000、HasObject、speed0.4、anim_walk；随后 timer→0 转 **state91 / HasObject=false / WalkReverse / speed0.8**，body 42..84、attack 50..100，GroundShadow 选 backward +20；吃 P_04 4HP/4tick、eatRate20、停止吃后保持 .8；掉臂(899)/掉头(449)+4 Diamond（X=center-35..-65,Y=centerY-15）、spawn_sun + 4 chime；死亡 anim_death 14fps、falling 0.68、死后移除不再掉钻；DieNoLoot 逃跑无钻/KilledYeti=false。以上读自 `r3data_r160_43/run.log` 的 PASS 行，未把其当整关 E2E。
- **`Z_20` 数据**（`actors.json:12037+`）：HP1350、visualRoot(15,-28)、melee width120/body36×42/attack20×50、walk15..48（34f，_ground 首-103.8末11.8 distance115.6）、idle anim_idle（no idle2）、eat anim_eat 29f 20fps、death anim_death 27f 14fps/fall0.68、shadow offsets(-12/5,120)、damage arm2/3 head1/3（armTrack `Zombie_outerarm_hand`, upper `Zombie_yeti_outerarm_upper` + upper2）、headParticle `ZombieYetiHead.png`、armParticle `Zombie_yeti_outerarm_hand.png`、yeti block 0.4/0.8/1500..2000/state91——与本席回读的 `Zombie.cpp:284-289,1191-1198,4061-4072,5081-5109,5974-5975,6670-6680,8999-9002,9179-9181,9488-9493` 相符。未新做该数据每个粒子/贴图逐像素审计（见 §7）。
- **限制**：R160 是在手动 `SetFld(_waveIndex,15); SpawnWave(15)` 后测行为，不是从第0波自然打到 w15/结算；首轮回放的可达性见 §7。

### 3.2 N-01（雨 splash 覆盖写落点）— PASS

- 源 `Challenge.cpp:4833-4850`：`aSplashReanim` 仅第一张被赋值，第二次/第三次写仍落第一张；退出第一张=alpha3/scale3，circle 与第三张默认255/1。`00b0d83` 的 `StormyNightRules.cs:319-331` 与此一致，`W4Level410R141Tests` / R159 断言也已改对。
- 本席 fresh R159 双窗 57/0：`runs/r3data_r159_43/run.log` 首组 `serial1 alpha=100 scale=0.708 / circle 255,1 / serial3 255,1`；后续组仍按同一映射（103/104/105、106/107/108）。F2 rain offset 和 Rain_circle 可见在上一轮/视觉席已核，本轮只确认未回归。

### 3.3 RAKE Round6 的 4-5 后续阶段逻辑 — PASS；缺 intro/stage0 见 R3-D2

- 源/实现核对：`ScaryPotterRakeRules.cs` 的 8 帧/20fps、rate0→trigger20/counter200、`ShouldTriggerTimedEvent(0.8)` 的 `[last,anim)` 判定、trigger tick 不 decrement、k=33 命中(foot 167)、k=200 die、`GetRectOverlap` 只水平、`AdvanceAnimation` 的 float/double 语义、`ScaryPotterRakeRules.Tick` 在 `Bridge.Tick` 前（对应 Board UpdateGridItems 先于 UpdateGame）与 `GridItem.cpp:560-644` 对齐。
- fresh R161 800×600 **33/0**（`r3data_r161_43`）：live player `Rake/anim_all` 8帧、pos=(460,480)、z=row*10-1=39；放置真窗差分 828px；trigger T、T+33 HIT、T+200 DIE、后隐藏。R146 双窗 50/0（stage1 `rake placed grid=(4,4)`、charge 1→0、profile 持久化0）。
- **但** R161 的 16:9 跑出 30/3（非产品：硬编码 800x600 截图区域）；且 R161/R146 都未覆盖 stage0 RAKE（R3-D2）。

### 3.4 Digger 隧道粒子附着 — 状态/位置 PASS；实际像素未由本席证

- 源 `Zombie.cpp:353-378,2700-2731,4399,8349-8364` 的 `AddAttachedParticle(60,100,DIGGER_TUNNEL)` 随 `mPosX/mPosY` 每 100Hz 更新，转 RISING/LoseAxe/death 即 detach→Die；`World4Digger.cs` 去掉 spawn 时的一次性世界粒子，改由 `HasAttachedTunnelParticle`/`TunnelParticleAnchor` 和 `PlantZombieActors.World4R150.cs:150-306` 的 `UpdateDiggerTunnelAttachment` 维护（Z=actor 同层，detach 隐藏/QueueFree，`PrepareForRemoval`/`_ExitTree` 兜底）。
- fresh R151 双窗 **49/0**：`digger_tunnel` 节点存在 (X+60,Y+100)、40 tick 后同节点 ReferenceEquals 中心 x 由 657.962→630.792=actor dx -27.17、live 8+1；转 RISING 后 `visibleTunnel=0`、rise 世界节点 (69.5,508) Z=actor+1；LoseAxe→PAUSE detach、RISE_WITHOUT_AXE 新 rise (558.671,508)；TUNNELING 中死亡/移除后 tunnel 0。`runs/r3data_r151_43/run.log` 与 `_169`。
- 视觉席另列 Digger 阴影/rising clip/镜像仍缺（R3-V1/V2/V3），不是本席新发现，但同为当前 blocker。

## 4. 本轮机械门禁（全部本席实跑）

| 门禁 | 结果 | 日志 |
|---|---|---|
| `dotnet build PVZGodotZP.csproj --nologo -v q` | exit0；**0 warning / 0 error**（2.77s） | `work/r3data-build.log` |
| `dotnet test tests/PVZGodotZP.Core.Tests/... -v q` | exit0；**1828 passed / 0 failed / 0 skipped**（12s） | `work/r3data-core-full.log` |
| `dotnet run --project tools/capabilities/CapabilityReport.csproj -- --check` | exit0；`capability report is current` | `work/r3data-capability.log` |
| `tools/fidelity/CoordinateGate.ps1` | exit0；**PASS 187 files** | `work/r3data-coordinate.log` |
| `tools/fidelity/LevelIdGate.ps1` | exit0；**PASS 168 files** | `work/r3data-levelid.log` |
| Godot `--headless -- --validate-data`（隔离 APPDATA、PVZ_STARTUP_ASSET_ROOT=assets_local/startup_slice） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `work/r3data-validate-data.log` |
| `--headless -- --scene LevelScene.tscn --level=1-1 --selftest --mute` | exit0；`LEVEL SELFTEST done passes=239 failures=0` | `work/r3data-selftest.log` |
| `tools/save_golden/run-save-golden.ps1` | exit0；`GOLDEN SAVE SUMMARY pass=30 fail=0`（40.6s） | `work/r3data-save-golden.log` |

## 5. 本轮真窗实跑（全部新 tag、独立 APPDATA）

| 探针/关卡 | 800×600 | 1280×720 `-Wide` | 备注 |
|---|---|---|---|
| R160World4YetiReplayProbe | **38/0** | **38/0** | `r3data_r160_{43,169}` |
| R159World4Level410Probe | **57/0** | **57/0** | 首轮 profile，57/0 |
| R151SplitStarDiggerProbe | **49/0** | **49/0** | 含 Digger 隧道附着 |
| R161RakeProbe | **33/0** | **30/3 (exit1)** | 16:9 仅探针像素区域错，详见 §6 |
| R146VasebreakerProbe | **50/0** | **50/0** | R3-D2 说明其覆盖盲区 |
| R141FogProbe | 67/0 | 67/0 | |
| R142World4ActorsProbe | 37/0 | 37/0 | |
| R144CactusProbe | 41/0 | 41/0 | |
| R147BloverBalloonProbe | 87/0 | 87/0 | |
| R153PumpkinProbe | 51/0 | 51/0 | |
| R155PogoMagnetProbe | 29/0 | 29/0 | |
| 4-1..4-4 /4-6..4-8 (R143/145/148/149/152/154/157) | 14/0 各 | 14/0 各 | 7关×2；R148/145 输出标题仍叫 LEVEL41，沿用旧名 |
| 4-9 R158 | 13/0 | 13/0 | |
| R141AudioProbe（仅43） | **checks=67 fails=0** | 未跑 | 34.5s，exit0；DONE 之后 stderr 有既有 `FinalWave` reanim warning/堆栈，不是失败 |
| R150TacoEndToEndProbe（仅43） | **34/0** | 未跑 | 4-4→taco→4-5 |
| R132LittleTroubleProbe | 65/0 | 65/0 | 旧关回归 |
| R140PoolConveyorProbe | 12/0 | 12/0 | 旧 3-10 conveyor |
| R115SeedPacketVisualProbe | 7/0 | 7/0 | |
| R127ThreepeaterPreviewEdgeProbe | 189/0 | 189/0 | |
| R156BowlingLayerProbe | 33/0 | 33/0 | `zs=7,17,27,37,47` |
| BowlingOriginalR60Probe | 15/0 | 15/0 | |
| R113LevelFeelProbe `-Mode dave` | 18/0 | 18/0 | |
| R132KeyRewardProbe (en,43) | 58/0 | 未跑 | |
| R137StoreWideProbe (`-Mode wide`,169) | 未跑 | 61/0 | |
| R67AlmanacProbe（不加 --locale） | **147/0** | 未跑 | 跑 runner 强制 `--locale=en` 时 143/147，4条 CN 失败=探针/profile语言被覆盖，见 §6；Yeti silhouette / all-26 相关英文断言均 PASS |

汇总文件：`work/r3data-all-summary.txt`（逐 tag）；每条 run.log 末尾 `META exit=...`。

## 6. 非产品 FAIL / 与同轮 peer 的交叉

- **R161 16:9 的 30/3 是探针坐标 bug，不是 RAKE 不可见**：`R161RakeProbe.cs:181-193,308-311` 用内容局部 `origin=(460,480)` 生成截图 region `(340,440,240,160)`，而 1280×720 截图的物理像素要先加宽屏 root offset(133)，再乘1.2 缩放；测试当然裁不到。日志 `r3data_r161_169` 的 3 条都是 `changedPixels=0`；本席读取的 `runs/r3data_r161_169/r3data_r161_169_rake_placed_f0.png` 目检底部行有耙（与视觉席 PIL 独立差分 1232 px 的结论一致）。因此不要把 30/3 计为产品失败，但也**不能**把“R161 已双窗通过”写成事实；需修探针后重跑。
- **R67Almanac 的 4 条 CN 失败是 runner 强制 locale 覆盖**：R67 probe 里 CN 段建 `language="zh-Hans"` profile，但 runner 固定传 `--locale=en --lang=en`，`StartupLanguage.GetCommandLineOverride` 优先于 profile 的 UI 语言；同一 probe 去掉 `--locale/--lang` 直跑（全部 147 条，含 CN 段）→ **147/0**（日志 `runs/r3data_almanac_43_nolocale.log`）。不是本轮回归。
- **同轮视觉席 R3-V1/V2/V3 仍为 blocker**：Digger 阴影仍走普通分支（Z_18 `offsetX=8,backwardsOffsetX=-4,offsetY=100`、桥只给 Yeti 传 backward）；Digger rising clip 未实现；Digger 33/36/37 与 Yeti 91 的全身反向镜像 +90px 未接（同轮视觉席新截图显示 Yeti running 仍朝左）。本席只从数据/交互角度读其报告，没有重做这些视觉断言，也不把它们列为本席 PASS；请 lead 按视觉席报告打回。
- **本轮 `_killedYeti` 只写不读**的 grep 也覆盖 Dev：只有 R160 探针读 `KilledYeti`；生产落点 `LevelRuntime.cs:571` getter 无调用者。

## 7. 仍未证 / 限制（不得算 PASS）

- **4-10 完整自然 E2E**：未从第一波真打到 20/30 波→FINAL_SEED_PACKET→CABBAGE_PULT Award→持久化→NextLevel(5-1)。R159 只到约 tick400；R160 只手动 `SpawnWave(15)`；`4-10 first-time` 与 `replay` 30 波都没完整通关。`ZOMBIES_WON→FLASH_3` 11000ms、`Won`/Award 后天气/雨、`UpdateGame`/conveyor 仍晚 1 tick 的 transition 残留、midlevel resume 的 stormy/rain counter、PausedForGamePause 存档恢复、time-stop、雨逐像素——本轮未验（上轮同列）。
- **F-07 当前无法由正常游玩到达**：当前全部 `src/Data/Levels/*.json` 无 `finishesAdventure=true`（4-10 的值为空/false，next=5-1）；1-1..4-10 可路由流程不能把 `UserProfile.AdventureFinished` 置真。R160 的 30 波/Yeti 证据来自 fixture profile（`AdventureFinished=true, Level40`）。这不否定实现方向，但“用户可自然打到的 4-10 重玩”要等 5-10 迁移/完成整轮冒险；本轮不能写“已 E2E 验证”。
- **Yeti 交互/边界**：`ApplyBurn` 的 Yeti 300-tick burned 分支、`MowDown` 的 puff 分支、冰冰/催眠/Chomper/土豆雷等植物×Yeti 真窗未跑；`mKilledYeti` 不进 Midlevel snapshot（`KILLED_YETI` 丢失；R3-D1 相关）；`Zombologist` 只有内存 flag/log；未验 Yeti 的 3 个状态各死亡路径与所有粒子/贴图逐帧（视觉席只覆盖 idle/running/eat/arm head diamonds/death）。
- **4-5 RAKE rare edges**：被铲/被吃、RAKE 与其它 grid item 的遮挡、后期阶段 3 充值时的消耗、Rake `WAITING`/`PickRowForNewZombie`（R3-D2）自然流程未验。4-5 整关还没做“买 RAKE=3 的自然流程”。
- **其他既有未证**：G5 全植物×僵尸互动矩阵（冷却/冰/火/催眠/灰烬/地雷/南瓜等）、Balloon hitbox top=0、R116 一带的旧探针（本轮只重跑 R127/R132LT/R140/R115/R156/R60/R113/R132KR/R137 等）、R122 AnimAudit/R139Health 的 wide HD/CN、全旧 W1–W3 回归、原版 exe 录屏/`[O]` 反编译、真听音（runner --mute）、`N-02`（第二轮 [S]-only：Intro ESC pause 静音 RAIN；`48e89b3..HEAD` 的 `src/UI/Audio` 未改，本轮未实测）仍开放。
- **本轮限制**：只验 en/HD off/非全屏/800×600 与1280×720；未做 CN/HD/1920×1080/全屏；seed 固定 20261213（未做第二 seed 的 R160/R159 全量）；未新反编译 1.0.0.1051。

## 8. 证据索引

- 机械日志（本席新）：`D:/all/项目/DSH工作区/work/r3data-{build,core-full,capability,coordinate,levelid,validate-data,selftest,save-golden}.log`；`work/r3data-all-summary.txt`。
- 复算/外部控制台：`work/r3data-audit.py` + `work/r3data-audit.log`；`work/r3data-budgetcheck/{Program.cs,r3data-budgetcheck.csproj}` + `work/r3data-budgetcheck.log`。
- 真窗新 tag：`D:/all/项目/DSH工作区/runs/r3data_*`（r160/r159/r151/r161/r146/fog/actors/cactus/blover/pumpkin/pogo/lvl41..49/audio/taco/lt/r140/r115/r127/r156/bowl60/dave/r132kr/r137_wide/almanac）；每目录 `run.log`。
- 新自然流程：`runs/r3data_rake11b_live/run.log`（1-1 无 chooser，RAKE=1，到 Battle 仍 RAKE=1）与 `appdata/r3data_rake11b_live/profiles/bootstrap.json`；`runs/r3data_rake11_live/run.log`（全解锁 chooser 旁证）；`work/r3data-rake-profile{,2}.json`。
- R160 关键证据：`runs/r3data_r160_43/run.log`（wave counts；preview counts；R160 PASS 38 条；`work/…/profiles/r160_*`）；`runs/r3data_r160_169/run.log`。
- 本轮无生产修改：`git status --short` 只有本报告与同轮视觉/机制席未跟踪报告；无 commit。
