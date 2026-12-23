# VASEBREAKER_R141 — 4-5 Vasebreaker / Scary Potter 严格还原（含 Round6/8 RAKE 修复）

状态：**self-audited / lead 工作区（基于 a990d3d，Round9 修复未 commit）**；第四轮独立复核复审待 lead 做。Round8 修 R3-D2/R3-V4；Round9 修 INDEPENDENT_REVIEW4_DATA_R141 R4-D1 与 VISUAL R4-P1。

## 1. 范围与结论

- 4-5（mLevel35）由 legacy v2 迁为 **v3**，`capabilities.levelScene=true`，路由 32→33；4-3/4-4/4-6 未打开。
- 数据模式 `minigameMode="scary_potter"` + `scaryPotter` block（LevelDefinition / LevelInterpreter / LevelValidator / LevelVocab / LevelPlan）；运行时不读 level id。
- 4-5：night rows5（playable0..4）、无 fog/pool/graves、无普通波；sun0；seedBank locked cap1 CHERRY_BOMB（隐藏永不下滑）；三阶段 pot 15/20/25（禁用列6/5/4、LEAF伪装0/2/3）；6 mower；Dave2500 非滚动→Battle@9050；reward SPLIT_PEA（**仅元数据**，本体未实现）；next 4-6；cerebrawl。
- 第二轮收尾：RAKE 逻辑/可见 reanim（Round6 修精确，见 §3）、pot hover highlight、usable packet fade alpha、AdventureFinished 30-wave replay；Plantern 透明看罐按可达性判定不在 4-5 实现。
- **RAKE Round6**：删除 counter==40 近似；改为原版 Reanimation::mAnimTime + ShouldTriggerTimedEvent(0.8f) 精确状态机 + 绘制 REANIM_RAKE。详见 §3。
- Round9 实跑汇总：Core **1840/0**，validate exit0 crossIssues0，CoordinateGate(187)/LevelIdGate(168) PASS，R146 双窗各 **54/0**，R161 RAKE 双窗各 **33/0**，R162 ordinary RAKE 双窗各 **14/0**，R163 bobsled reflection harness 双窗各 **9/0**，1-1 selftest 239/0（见 §5/§9）。
- Round11（仅探针，无产品改动）：R5-P2 将 R161 的 count 不等启发式换成 placement-footprint 内直接 masked-pair 像素比较；HD+seed424243 双窗各 **33/0**（f20==f40 覆盖计数 1245 但 20→40 直接差 577）。R5-P3 在 R129 按数据区分 chooser/conveyor、非 chooser用4500+daveShift与jitter offset、只允许Z_05右缘杆尖≤16px；双窗 **404/0**。详见 docs/ROUND11_PROBE_FIXES_R141.md。

## 2. 主证据 → 实现（PvZ-Portable d8be0dc；EN 1.0.0.1051 解包资产）

| 项目 | 原版证据 | 实现 |
|---|---|---|
| 地形/背景 | Board::PickBackground NIGHT；GridToPixelY；StageHasPool false | terrain night rows5；background2 offsetX−220；无 fog/pool |
| Dave/CutScene | CutScene::IsNonScrollingCutscene 含 ScaryPotter；mCrazyDaveTime 2500；ReadySetPlant=0；mLawnMowerTime 550 | dave variant 2500 无 when；intro keyframes const0；readySetPlant disabled；mowerEntryTicks550；BattleStartTick9050 |
| mower | Board.cpp 1626-1635 mLevel35 无 row check →6 | lawn.mowerRows[0..5] |
| 20-wave RNG 前置 | Board::InitLevel→PickZombieWaves 在 Challenge::InitLevel→ScaryPotterPopulate 之前 | 20-wave data carrier；ctor ComposeSchedule 同 RNG；UpdateWaves 在 scary_potter 直接 return |
| 隐藏 seed bank | GetNumSeedsInBank=1；InitLevel packet0=CHERRYBOMB；IsChallengeWithoutSeedBank 使 bank 不下滑；sun>0 才下滑 | seedBank locked cap1 CHERRY_BOMB；SeedBankSlideOffsetY 走 `_scaryPotterSeedBankY`(−87 +2/tick 仅 SpendableSun>0)；HUD 不画 bank/sun；CHOOSER/SKY 关 |
| 铲子 | ShowShovel 含 4-5；pot 命中需 CURSOR_TYPE_NORMAL；铲子走 ToolHitTest 只找 plant→FOLEY_DROP | IsShovelButtonVisible Battle+ScaryPotter=true；click pot 不开锤只落铲；R146 实跑 |
| Hammer | Challenge::ScaryPotterMalletPot 3803-3814 rate40；Update 3781-3801 完成→OpenPot。EN Hammer.reanim 实际层 **anim_open_pot**(9..16,8帧)，无 anim_pot_open | delay=ceil(FrameCount*100/rate)=20；ReanimPlayer SeekFramePosition(age*rate/100)；MALLETING 锁；点击→开 pot；R146 19仍持锤/20开罐/粒子 |
| Pot populate | ScaryPotterPopulate 3535-3596（x0..8外/y0..4内；组顺序 weighted pick；ChangePotType 3505-3533） | Core VasebreakerRules.Populate；RNG oracle 与 runtime pots 逐项一致（stage0=15..1 draws；stage1/2 加 seed pots leaf draws） |
| Pot groups | 4-5 adventure 三阶段 | s0 seed PEASHOOTER5,SQUASH5 / zombie ZOMBIE4,BUCKETHEAD1；s1 seed PEASHOOTER4,SNOW_PEA5,SQUASH4 / zombie ZOMBIE5,BUCKETHEAD1,FOOTBALL1 leaf2；s2 seed PEASHOOTER5,SNOW_PEA5,HYPNO_SHROOM5 / zombie ZOMBIE6,BUCKETHEAD2,DANCING1,JACK1 leaf3 |
| Pot 绘制 | GridItem::DrawScaryPot 315-401：x=GridToPixelX−5,y=GridToPixelY−15；shadow plantshadow2 centre(x−5,y+72) scale1.3；Scary_Pot.png row1 cel=state | LevelScene.ScaryPotter per-row LevelDrawLayer；逐项像素 | 
| 开罐 | ScaryPotterOpenPot 3874-3925：SEED→COIN_USABLE_SEED_PACKET at (aX+20,aY)；ZOMBIE→AddZombieInRow(type,gridY,0) 后 mPosX=aX；第1个 pot 换 advice；bonk sample + vase_breaking Foley + shatter particle | ScaryPotterOpenPot；usable packet 初始三 RNG 顺序（velY -1.7−Rand(1.7), velX -0.4+Rand(0.8), groundY+15+Rand(20)）；SpawnZombieActor then X=potX；Audio PlaySfx bonk/PlayCue vase_breaking；particles.json 新增 vase_shatter/leaf/zombie/screen_flash |
| usable seed packet | Coin.cpp COIN_USABLE_SEED_PACKET 50x70；scale .4 +0.02→1；ground expire1500后 fade15；gray; click→hand；放地判 CanPlantAt；PFROM_USABLE_COIN 种下 | UsableSeedPackets runtime; TryCollectUsableSeedAt→hand；TryPlantUsableSeedAt 0阳种植；cursor ghost/preview 支持；DrawUsableSeedPackets 走 seed packet renderer；Round2 加 fade alpha |
| Jack | Zombie.cpp 512-515 phaseCounter=10；2036-2083 爆炸→ScaryPotterJackExplode 3927-3941（GridInRange ±1） | ActorSceneBridge.Vasebreaker partial 实现 host.IsScaryPotterLevel + ScaryPotterJackExplodeRequest；runtime 按 pot 创建顺序开 3x3；ActorSceneBridge.Tick 枚举 snapshot（防 Spawn 改 dict 崩溃） |
| Stage 清理/倒计时 | PuzzleNextStageClear 3943-4000；UpdateLevelEndSequence 1705-1755：counter500→300 Dave(stage?2700:2800)+counter100→dialogue advance；2702/2801 Populate+Foley PLANT+PlaceRake | Runtime ScaryPotter…；Dave 2700/2800；2702/2801；screen_flash；stages 0→1→2→Won 全 R146 实跑 |
| 完成/奖励 | TrySpawnLevelAward 7158-7192 先于 loot；SpawnLevelAward 2004-2037 Coin FINAL at GridToPixel+40；reward SPLIT_PEA | RequestZombieLoot 开头 TryFinish…；UpdateBattle 末尾兜底；BeginLevelAward→land→collect→Won；R146 实测 |
| 音乐/preview | StartGameMusic → CEREBRAWL；street preview 由 20-wave 表 floor(c*capacity/total)，无 ducky | music cerebrawl；intro street [Z_01,Z_02] cap10 →9预览；R146 断言 |
| 存档 | 原版 mScaryPotterPots/challenge state | LevelMidlevelSnapshot 加可选 ScaryPotter summary + rake 字段（WhenWritingDefault）；存在时 capture/compare；actions pot/useed/uplant；旧 golden bytes 不变；Core 1700→1828 含 golden tests 通过 |
| hover（Round2） | Board::UpdateMousePosition 3136-3160 mHighlighted；DrawScaryPot 388-398 additive (255,255,255,196) | runtime.UpdateScaryPotterHover；per-row additive highlight layer alpha196 |
| Plantern（Round2判定） | GridItem::UpdateScaryPot 507-541 仅 live PLANTERN 邻近使 mTransparentCounter++；Draw 324-385 仅>0画 row0+内容 | 4-5 adventure 的 pot 种子仅 PEASHOOTER/SNOW_PEA/SQUASH/HYPNO_SHROOM，seedBank 仅隐藏 CHERRY_BOMB，无预种/gift → 无 PLANTERN 来源，分支不可达；Core 锁定 |
| 30-wave replay | PickZombieWaves 600-797：AdventureFinished & mLevel≠5 → aWave*2/5+1；20→30；flag i%10==9；final missing | WaveReplayRules；仅 ScaryPotterActive&&AdventureFinished 时使用；首通20重建对拍shipped budgets；R146 finished profile WaveZombiePlan30/pots==replay oracle≠首通 |

## 3. Round6：RAKE 精确状态机 + 可见 REANIM_RAKE（回应 INDEPENDENT_REVIEW2_DATA_R141 §7 行128）

原评审所指两处：① `counter==40`（160 tick）是近似；② 全场景无 RAKE 绘制（只有扣次数）。本轮按原版源逐条重写，**不再用近似**。

### 3.1 源事实（PvZ-Portable）

- `Board::CreateRakeReanim` 1555-1562：`AddReanimation(theRakeX+20,theRakeY,0,REANIM_RAKE)`；`mAnimRate=0`；`mLoopType=PLAY_ONCE_AND_HOLD`；`mIsAttachment=true`。
- `Board::PlaceRake` 1564-1614：无 RAKE charge 早退；ScaryPotter gridX 从7开始被每个 live pot 的 `mGridX <= aGridX && >0` 拉到 `mGridX-1`；行=rows0..4等权 weighted pick；扣 `mPurchases[RAKE]`；新建 `GRIDITEM_RAKE`，state=`GRIDITEM_STATE_RAKE_ATTRACTING`(26)。
- `GridItem::Update` 560-590：**先** `aGridItemReanim->Update()`（每条 grid item 每 tick），**再** `UpdateRake()`。
- `Reanimation::Update` 433-434/457-464：`mLastFrameTime=mAnimTime; mAnimTime += SECONDS_PER_UPDATE*mAnimRate/mFrameCount`（`SECONDS_PER_UPDATE=0.01f`，声明为 double）；PLAY_ONCE_AND_HOLD 的 mAnimTime 到 1 保持。fps=20 只在初始（随后被 CreateRakeReanim 置0）；mFrameCount=8。
- `Reanimation::ShouldTriggerTimedEvent` 1324-1334：mLastFrameTime<=0 或 rate<=0 返 false；正常前进 `eventTime >= mLastFrameTime && eventTime < mAnimTime`。
- `GridItem::UpdateRake` 613-644：ATTRACTING/WAITING 时 `RakeFindZombie()` 命中→rate=20、counter=200、state=TRIGGERED(28)、PlayFoley(SWING)；TRIGGERED 每 tick：`if (aRakeReanim && ShouldTriggerTimedEvent(0.8f))` 再 `RakeFindZombie()`，命中→TakeDamage(1800,0)+PlayFoley(BONK)；然后 counter--；counter==0→GridItemDie（同时 ReanimationDie）。**trigger tick 不 decrement**。
- `GridItem::RakeFindZombie` 592-611：`Rect aRakeRect(mPosX,mPosY,63,80)`；遍历中跳过 mDead；要求 `!IsDeadOrDying() && !IsBobsledTeamWithSled() && mRow-mGridY==0 && EffectedByDamage(1U)`；然后 `GetRectOverlap(aRakeRect,aZombieRect)>=0`。
- **重要更正**：`GetRectOverlap`（Board.cpp 9019-9023）只有 `min(rect1.mX+rect1.mWidth, rect2.mX+rect2.mWidth) - max(rect1.mX, rect2.mX)` —— 是**纯水平**区间，80px 高度不参与。故评审指出"仍按水平 body span"并不是偏离原版；真正的偏差是计时近似与无绘制。本轮保留源水平判断并改为整数 Rect 算术（`(int)mX+(int)bodyLeft`, `(int)bodyWidth`），同时保留源 row / IsAlive / EffectedByDamage(Ground) gates（4-5 无 bobsled team；SledRiding 已被 EffectedByDamage 拒）。
- `Board::Update` 5811-5815：`UpdateGridItems()` 在 `UpdateGame()` 与 `Challenge::Update()` **之前**。本轮把 RAKE tick 从 Challenge 区（post-Bridge.Tick）移到 `LevelRuntime.Step` 中 `Bridge.Tick(Tick)` 之前（仅 ScaryPotterActive && Battle），因此 RakeFindZombie 读取此 tick 的 zombie 移动前 snapshot，符合原版顺序。

### 3.2 实现

- 新 Core `src/Core/ScaryPotterRakeRules.cs`：`ScaryPotterRakePhase`(26/27/28)、`ScaryPotterRakeState`、`ScaryPotterRakeRules`（ReanimationFrames=8、Fps=20、TriggerAnimRate=20、TriggerCounter=200、HitEventTime=.8f、HitDamage=1800、RakeRectWidth=63、RakeRectHeight=80、RakeReanimXOffset=20、SecondsPerUpdate=.01f），`AdvanceAnimation`、`ShouldTriggerTimedEvent`（逐句移植）、`RakeRectOverlapsZombie`（源整数 GetRectOverlap）、`Tick`（ATTRACTING/WAITING→TRIGGERED；TRIGGERED→hit判定→counter--→counter0 die）。
- `LevelRuntime.ScaryPotter.cs`：删除旧 `ScaryPotterRakeState`/counter==40 分支；`ScaryPotterPlaceRake` 初始 Phase=Attracting；`UpdateScaryPotterRakes` 每活 rake 调 `ScaryPotterRakeRules.Tick`；Triggered→Audio.PlayCue("swing")；HitLanded→`combat.ApplyDamageToActor(target.Handle, 1800, DamageKind.Normal)` + Audio.PlayCue("bonk")；Died→移除。调用点仅 `LevelRuntime.Advance.cs` Step 的 Bridge.Tick 之前；从 `TickScaryPotter` 移除。每 tick 日志 `rake TRIGGERED/HIT/DIE` 便于复核。
- `LevelScene.ScaryPotter.cs`：`EnsureScaryPotterLayers` 加载 `_assets.Reanim("Rake")`（JSON 无 anim_* track→loader 自动 anim_all 0..7）；`SyncScaryPotterRakeViews` 为每个 live rake 建/复用一个 `ReanimPlayer`（AutoAdvance=false），Position=`(GridToPixelX(col)+20, GridToPixelY(col,row,Terrain))`，ZIndex=row*10−1（与 pot 层同 band，晚 sibling 绘制），每帧 `SeekFramePosition(clamp(AnimTime,0,1)*(FrameCount-1))`（PLAY_ONCE_AND_HOLD 的 GetFrameTime 用 mFrameCount−1，Reanimator.cpp 912-917）；死 rake 隐藏。源 GridItem::DrawGridItem 的 RAKE case 不画任何东西，完全靠绘制后的 attached reanim（116-120）。
- 素材（本地 research → repo startup slice，assets_local 因 gitignore 由 lead 决定是否打包）：`work/pvz_research/asset-pipeline/out/reanim_all/Rake.json` → `assets_local/generated/startup_slice/reanim/json/Rake.json`；三贴图 `en/reanim/rake_handle.png`、`rake1.png`、`rake2.png` → `startup_slice/reanim/textures/reanim/`。SHA256 前20：Rake.json D64AFB3EB6F00BF4529F；rake_handle 6964C8B7CBA5777A989E；rake1 65902DE505009BAC6C66；rake2 3EE972F8AA8E3B4E2A28。EN 1.0.0.1051 main.pak（pakSha256 437ac2f2…9fbb35）。JSON：fps20/timeline8/trackCount2；tracks "Layer 1"(handle,kx270等) / "Layer 2"(rake1→rake2 at frame4)。**如果 release/另一个启动环境不带 assets_local，此 Rake.json/三贴图必须随包带，否则会报 missing 并退回不可见；源文件仍在 research 可复制。**

### 3.3 精确时间线（Core + 真窗 R161 均验证）

- 触发 tick T：Reanimation::Update 以 rate0 先走（mAnimTime 仍0/mLast=0）→ UpdateRake 命中→ rate=20,counter=200,state=TRIGGERED,swing；T 不 decrement，不 hit。
- T+1..：每 tick 先 `mLastFrameTime=mAnimTime`，再加 `0.01*20/8 = 0.025`（C# float 与源一致）。k=32 后 mLast=.7749998→mAnimTime=.79999977，ShouldTrigger(0.8) **false**，counter=168。
- k=33：mLast=.7999998→mAnimTime=.82499975，`0.8 >= last && 0.8 < anim`→**true**；此 tick RakeFindZombie 若命中：TakeDamage(1800,0)→**Z_01 死**，PlayFoley BONK；之后 counter-- → **167**。
- k=40：mAnimTime≈0.9999996（下一次 Update clamp 到 1.0）；k=199 counter=1；k=200 counter 0→die→removed。**不是 counter==40；命中在 33，死亡在 200。**
- Core `ScaryPotterRakeRulesR141Tests`（8 tests）锁：常量/Phase enum值、无僵尸保持 ATTRACTING rate0、trigger tick不decrement、33命中/167/counter、200死亡/AnimTime=1、hit 只在 ShouldTrigger tick 需 zombie（前/后命中窗口否则丢失）、WAITING 同触发、整数边界 overlap（含 truncation、Football50/57）、dead rake 不动。
- R161 真窗实测（800x600, seed20261213, grep `work/r161-rake.log`）：PlaceRake→col5,row4（seed），phase26；Z_01 从 x=560 走入→触发（walkSteps 755，rt.BattleTick755）；tick20 AnimTime .5/counter180/生；tick32 生/counter168/.7999998；tick33 死/counter167/.82499975/**log HIT tick=787**；tick40 .9999996/counter160；tick199 counter1；tick200 DIE removed，stage仍0 pots15；CueLog含 swing/bonk。
- 像素（真窗 R161，800x600，engine TimeScale=0；PIL 交叉分析）：`rake_before_place.png` vs `rake_placed_f0.png` 在 reanim 区变更 **828 px**，bbox=(415,536,103×33)。新开同一 scene 第二次（无 corpse）trigger 后把 Z_01 移到 x=760 远处，对 **828px 放置足迹**内计数：f0→f1=770、→f20=827、→f32=827、→f33=828、→f40=828 变更（`work/r161-pix…` 的 R161 ANIM PIXELS / probe 日志）。图示：`work/r161-rake/r161-rake_rake_placed_f0.png`（耙横躺 frame0）、`..._triggered_f20.png`（抬起中）、`..._triggered_f33_hit.png`（命中帧）、`..._anim_f0.png / _anim_f20.png`（clean 帧对比）。R146 的 `r146-43_stage1_20pots_2702.png` 也能看到 2702 自然放置的 rake（Dave 气泡左下 bottom-row）。

## 7. Round8：R3-D2（stage0/intro 与普通关 RAKE）＋ R3-V4（R161 宽屏像素坐标）

### 7.1 原版调用链（PvZ-Portable）

- `Board::InitLevel` 末尾 1552: `mChallenge->InitLevel();` → Challenge.cpp 163-166 对 ScaryPotter 先 `ScaryPotterPopulate()`（stage0 15罐）。
- 之后 LawnApp 441/588 `mBoard->mCutScene->StartLevelIntro();`。`CutScene.cpp 865-869`: 若 FinalBoss/ScaryPotter/WallnutBowling → `PreloadResources(); PlaceLawnItems();`（PreloadResources 内部 490 `PlaceStreetZombies()`）。
- `CutScene::PlaceLawnItems` 594-612（`mPlacedLawnItems` guard）：`InitLawnMowers(); AddFlowerPots(); ... mBoard->PlaceRake();`，末尾无条件调 PlaceRake（是否消耗由 Board::PlaceRake 自己判断）。
- 普通关无 chooser：`CutScene::Update` 1384-1387 `if (IsNonScrollingCutscene() || !mBoard->ChooseSeedsOnCurrentLevel()) PlaceLawnItems();`（首个 Update 即调）。
- 有 chooser：`CutScene::AnimateBoard` 1225-1228 在 `mCutsceneTime == aTimePanLeftStart`（= TimePanLeftStart 4500 + mCrazyDaveTime）调用 `PlaceLawnItems()`；CancelIntro 987 也是 PlaceLawnItems。即 Let's Rock 后不立即放，而是在 pan-left 时间点放。  
- `Board::PlaceRake` 1564-1614：无 charge 早退；ScaryPotter 用 pot 拉左列；非 ScaryPotter 要求 `StageHasZombieWalkInFromRight()`（8744-8758；Whack-a-Zombie/Ice/Zen/Tree/Zombiquarium/FinalBoss/IZombie/Squirrel/ScaryPotter 返回 false；普通冒险关 true）；行 = 对 `aRow!=5 && mPlantRow[aRow]==PLANTROW_NORMAL` 的行等权 weighted pick（一次 `Rnd(total)`，含 total=1 仍消耗 token）；`mPurchases[RAKE]--`；建 `GRIDITEM_RAKE`，state=ATTRACTING(26)。Pool/Fog 的 row2/3 是 POOL 不参与；Roof/Night/Day 0..4；初次冒险 1-1 只 row2、1-2/1-3 只 rows1..3（Board::PickBackground 1024-1038 dirt 行），AdventureFinished 后无 dirt 限制（所有非水行）。
- `Board::PickRowForNewZombie` 2574-2583：`GetRake()` 首个 live rake；若 state==ATTRACTING 且 `RowCanHaveZombieType(rake.mGridY, type)` → state=WAITING(27)，`PvzpUpdateSmoothArrayPick(mRowPickingArray, MAX_GRID_SIZE_Y, rake.mGridY)`（对上次 `mWeight>0` 的行 last/second 各 +1，再 second[rakeRow]=last[rakeRow], last[rakeRow]=0），直接 return rake row；**无随机 draw**。否则走原平滑权重 draw。
- 之后 2702/2801 Challenge::AdvanceCrazyDaveDialog 仍 `ScaryPotterPopulate(); PlayFoley(PLANT); PlaceRake();`（若还有 charge 放下一阶段；stage0 已在 intro 花掉一次）。

### 7.2 实现（Round8）

- `LevelRuntime.cs` ctor：`_scaryPotterRakeChargesAtStart/_scaryPotterRakeCharges` 从 `rakeCharges`（profile StorePurchases["RAKE"]）对所有 level 初始化（旧仅 scary_potter → 普通关恒0的实际缺陷已修）。ctor 在 `InitializeMowers()` 之后：`if (!ChooserEnabled) EnsureCutSceneRakePlaced();` —— 4-5 与所有 no-chooser 普通关在 StartLevelIntro 等价点（预览已生成、mower 已建）自然放。`_rakeLawnItemsPlaced` 是 mPlacedLawnItems 的 one-shot flag。
- Chooser 关：ctor 暂不放；`LevelRuntime.Advance.Step` 在 switch 之后按 `ChooserEnabled && _chooserConfirmed && !_rakeLawnItemsPlaced && TimelineTick >= 4500 + _daveShiftTicks` 调 `EnsureCutSceneRakePlaced()`（AnimateBoard pan-left 对应）。`ConfirmChooser` 的“确认后直接进入 Ready/Battle（无 pan-left 机会）”分支兜底调一次。Replay 的 chooser 动作走同一路径。
- `ScaryPotterPlaceRake` 改名为通用 `PlaceRake`：ScaryPotter 用 pot 拉左列；其它 level 用 `StageHasZombieWalkInFromRight => !WhackAZombieActive && !ScaryPotterActive`（port已实现且源列表不包含的门控；其余排除模式未 port）；行用 `RakeNormalPlantRows()` = row<5/<Plan.Rows、非水面；firstTimeAdventureDirtRules（!_daveAdventureFinished && Definition.Type=="adventure"）时按 Plan.PlayableRows 排除 dirt 行；AdventureFinished 则所有非水行（源 mPlantRow 无 dirt）。行 pick 用 `VasebreakerRules.PickWeightedIndex(weights(1), _rng)` 一次 Rand(total)。扣 charge、Used++、Phase=Attracting(26)。无 charge/无合法行早退不耗 RNG。
- `LevelRuntime.Waves.SpawnWave`：普通行选择前 `if (hasDefinition && TryTakeRakeAttractedRow(zombieDefinition, waveIndex, out var rakeAttractedRow)) row=rakeAttractedRow; else ...原PickWithRowFilter/Pick`；bobsled 无效 fallback 的 4 个 ZOMBIE_NORMAL 每次也先尝试 `TryTakeRakeAttractedRow(fallbackDefinition,...)`（源 4959 AddZombie→PickRowForNewZombie）。`TryTakeRakeAttractedRow` 找第一个 live rake、要求 Attracting + `RowCanHaveZombieType(def,row,waveIndex)`；命中→Phase=Waiting、`_rowPicker.PickByRakeAttraction(row)`（返回 row，**不调 rng**）。
- 新 `WaveRowPicker.PickByRakeAttraction(row)` 逐句复刻 PvzpUpdateSmoothArrayPick 230-243：对当前 `_rawWeights[i]>0` 的行 last/second +=1，然后 second[row]=last[row]; last[row]=0；无 RNG。返回值 row。
- View/Persistence 通用化：`LevelScene.ScaryPotter.EnsureScaryPotterLayers` 开头先调 `EnsureRakeLayers()`（所有 level 加载 Rake.json/anim_all）；`SyncScaryPotterViews` 开头（ScaryPotterActive guard 之前）`PersistScaryPotterRakeSpends(); SyncScaryPotterRakeViews(); if (!ScaryPotterActive) return;`。故普通关的 RAKE 也可见、动画计时（同 Core state machine）并持久化 profile 扣费。普通关不会创建 pot/hammer/usable 层（原 guard 保留）。`UpdateScaryPotterRakes()` 从 Step 中 `ScaryPotterActive && Battle` 限定改为对所有 level（Step 在 Bridge.Tick 前调，列表空即 return；Intro/LawnLay/ReadySetPlant 也会 advance reanim）；普通关触发/命中/1800伤害/200tick同一 Core 状态机。
- 存档：scary_potter 的 rake snapshot 字段继续存在；普通关因为 charges 现在非0，capture 也会写同一可选字段（WhenWritingDefault；旧无 rake 的 golden 字节不变），resume ctor 以 snapshot 的 `ScaryPotterRakeChargesInitial` 作为 rakeCharges → 普通/4-5 replay 都从相同初始 charge 重建。

### 7.3 R3-V4：R161 宽屏像素 region 修复

- 旧 R161 用内容局部 `origin=(460,480)→region(340,440,240,160)` 直接当 1280x720 截图像素；实际 16:9 逻辑 viewport=1066.67x600，`WsOffsetX=133.33`，窗口纹理 1280x720=1.2x → screen x=(contentX+offsetX)*1.2。旧断言裁不到 → 30/3。
- 新 `R161.RakeRegion(scene,origin)`：`visible=GetViewport().GetVisibleRect().Size`；`image=GetViewport().GetTexture().GetImage()`；`kx=image.Width/visible.X, ky=image.Height/visible.Y`；`offset=LevelScene.WsOffsetX`；`region=(floor((originX−120+offset)*kx), floor((originY−40)*ky), ceil(240*kx), ceil(190*ky))` 再与图像边界相交。
- 实测：800x600 visible=(800,600), region=(340,440,240,160), baseline-vs-rake changed **828** bbox(415,536,103×33)；1280x720 visible=(1066,600), region=(567,528,289×192), changed **1243** bbox(658,643,124×40)（与 review3 独立 PIL 1232px/bbo×(658,643)-(782,683) 同区）。Clean anim mask 800: mask828 f1=770 f20=827 f32=827 f33=828 f40=828；1280: mask1243 f1=1162 f20=1242 f32=1240 f33=1242 f40=1239。R161 双窗均 33/0 exit0。无像素断言再硬编码 800x600。

### 7.4 Round8 真窗探针（全部自然流程，无反射 PlaceRake）

- R146（RAKE=3）：log 三次 `LEVEL rake placed`：`grid=(5,4) chargesLeft=2 scaryPotter=True tick=0 phase=Intro`；`grid=(4,3) chargesLeft=1 tick=565 phase=Battle`（2702）；`grid=(3,2) chargesLeft=0 tick=927 phase=Battle`（2801）。新增断言：ctor/intro 未任何 sim step 时 rakes1 charges2 used1 AtStart3 col5 row0..4 phase26 anim0，pots15；2700 cleared rakes≥0；2702 rakes1 charges1 used2 col=leftmost−1；2801 rakes1 charges0 used3 col=leftmost−1；profile persisted处读 1 后再读0（3→2→1→0）。双窗 54/0。
- R161（RAKE=1，4-5）：阶段0自然 intro placement：`phase=Intro tick=0 stage=0 pots=15 rakes=1 charges=0 used=1 AtStart=1 pos=5,4`；profile persisted已0；drive Battle@9050 后 rakes仍1；之后 trigger/hit33/death200 同 §3 精确时间线（无手动调用）。baseline（RAKE=0）与 main（RAKE=1）对比像素如上。双窗33/0。
- R162（1-1 普通关；2 unlocks=PEASHOOTER,SUNFLOWER，无 chooser）：Phase Intro tick0：`LEVEL rake placed grid=(7,2) chargesLeft=0 scaryPotter=False ... phase=Intro`；rakes1 charge0 used1 AtStart1 phase26 row2（唯一 mPlantRow NORMAL）；view ReanimPlayer visible/anim_all/8 frames Position=(620,280) z=19；profile RAKE 1→0；与 RAKE=0 baseline 对比，RAKE=1 ctor 的 RNG state == baseline.Clone().NextBelow(1) 的 StateHash（证明只多耗一个行权重 token：1-1 总权重1仍 draw）。drive 到 Battle@10380 后 rake alive；自然第一波（steps=1600）日志 `rake ATTRACTING->WAITING pulls zombie row=2 wave=1 tick=1600`，实快照 zombies=[Z_01@row2]，phase27，charges0 used1。  
- R162 chooser 分支（4-1 all unlocks）：`ChooserEnabled=true`、ctor 后 rakes0/charge1；Chooser 出现→ConfirmChooser（Let's Rock）后 `placedAtConfirm=False`；pan-left 发生在 `placedTimeline=7000`（4500+DaveShift2500）→ `LEVEL rake placed grid=(7,0) ... phase=LawnLay`；到 Battle@12280 时 rakes1 charge0 used1 col7 row0（正常行0,1,4,5之一，fog 排除水2,3）phase26。双窗13/0。
- 新 Core tests（在 ScaryPotterRakeRulesR141Tests，8→11）：`WaveRowPicker_RakeForcedPick_UpdatesSameSmoothArrayWithoutConsumingRng`（上次 raw>0 行 last/second+1；forced row second=last,last=0；RNG hash 不变）、`WaveRowPicker_RakeForcedPick_OnlyValidBoardRows`、`WeightedPick_TotalOne_StillConsumesOneRakeRowDraw`（NextBelow(1) 消耗且与 oracle hash相等）。

## 4. 其它第二轮收尾（已实现，证据保留）

- **RAKE profile（Round8 已通用化，见 §7）**：`LevelScene.RebuildActorsAndRuntime` 以 optional `rakeCharges` 传 `chooserProfile.StorePurchases["RAKE"]`（resume 用 snapshot 的 `ScaryPotterRakeChargesInitial`）；所有 level 初始化 charges；`PlaceRake` charge>0 才消费/行 draw/递增 `ScaryPotterRakeChargesUsed`；`LevelScene.PersistScaryPotterRakeSpends` 每帧写回 delta 到 profile StorePurchases["RAKE"]（零值规范化删 key）；`_scaryPotterRakeChargesApplied` 基线防 replay 重复扣；Midlevel snapshot 可选 rake 字段并参与 ScaryPotter replay校验。R146 RAKE=3 实测 stage0/1/2 三次放置、3→2→1→0。
- **hover highlight**：`LevelRuntime.UpdateScaryPotterHover` + 每行 additive 层（alpha196/255）画同 cel；R146 直接调用断言 live pot cell→id、board ex→−1。
- **usable fade alpha**：`RuntimeSeedPacketRenderer.Draw/DrawCore` 可选 alpha；`DrawUsableSeedPackets` 传 FadeTicks/15（Coin::GetColor/UpdateFade 线性255→0）；R146 图仍证 hand/placement。
- **Plantern**：见 §2 表；4-5 adventure 不可达，因此未实现 mTransparentCounter 绘制（如未来数据加来源则仍需补）。
- **AdventureFinished replay 30-wave**：`src/Simulation/WaveReplayRules.cs`；Core tests 首通20-wave generator 与 shipped budgets 逐字段一致；replay flags[9,19,29]、wave9/19/29 数值（base 4/8/12、afterFlag5/11/21、final missing CONE2→spend19）等；R146 finished profile：WaveZombiePlan30、stage0 pots==replay oracle、≠首通布局、仍 Battle@9050 15 pots。只支持 introduced=−1 的4-5，其它关 replay 未建模。

## 5. 测试与验证（Round8 实跑；完整命令与输出在 work/ 日志）

| 项 | 结果 |
|---|---|
| dotnet build PVZGodotZP.csproj | 0 error |
| Core 全量 `dotnet test ...` | **1840 passed / 0 failed**（本任务 tests：VasebreakerR141Tests 12 + ScaryPotterRakeRulesR141Tests 12 =24；既有 golden/save tests 通过） |
| Godot `--headless -- --validate-data` | **exit0**：`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` |
| CoordinateGate.ps1 / LevelIdGate.ps1 | **PASS**：187 files / 168 files scanned |
| R146VasebreakerProbe @800x600 / @1280x720 | **54 pass / 0 fail exit0** 双窗；RAKE=3（stage0/1/2 三次自然放置） |
| R161RakeProbe @800x600 / @1280x720 | **33 pass / 0 fail exit0** 双窗；mapped pixel region（§7.3） |
| R162OrdinaryRakeProbe @800x600 / @1280x720 | **14 pass / 0 fail exit0** 双窗；1-1 自然普通关 + chooser 4-1；wave attract 截图已 await Frames2 并走入视野 |
| R163RakeBobsledProbe @800x600 / @1280x720 | **9 pass / 0 fail exit0** 双窗；真实 FindRakeZombie 反射 harness（Bobsled leader 排除） |
| 1-1 selftest | 239 pass / 0 fail exit0（备份 config→临时 auto_collect=false→finally 原样恢复，未污染设置） |

R146 覆盖摘要（保留）：v3/night行/无 fog·pool·graves·waves；背景/房名/Dave2500；3阶段组成/禁用列/leaf；stage0 placement oracle；preview；Battle@9050；隐藏 bank/CHERRY_BOMB/6 mower/sun0；锤 20tick/19 hold/20 开；usable seed→hand→0阳种下；阶段计数 500/300/100 与 Dave 2700/2800/2702/2801 populate；Jack；SPLIT_PEA award→Won；hover/rake persist/AdventureFinished 30-wave replay。Round8 新增/改为 RAKE=3 + stage0 intro/stage1 2702/stage2 2801 三处自然放置断言。

## 6. 未证 / 限制（如实）

- **独立复核**：Round8 修复为作者自审；`INDEPENDENT_REVIEW3_DATA_R141.md` 的 R3-D2 与 VISUAL R3-V4 结论需 lead 重新复核。此前 Round6 RAKE 逻辑/动画在 round3 复核中已是 PASS。
- Round8按 lead 要求复跑：Core、validate、gates、R146/R161/R162 双窗与 1-1 selftest（239/0）。没有改 Cactus/Digger 等其它文件。
- 1.0.0.1051 直接反编译/视频帧测未做：RAKE 时间线基于 PvZ-Portable 源公式 + EN 1.0.0.1051 解包 Rake.json（fps20/frames8/track frames0..7）+ Core 精确 float 模拟 + 真窗 R161；不是实机逐帧录像比对。1.0.0.1051 与 Portable 若有差异只能以后续[O]核对补。
- RAKE 未做：Rake.reanim 的 attachment flag 语义（mIsAttachment=true 没有外部附着目标；DrawGridItem 内联 draw 已覆盖显示）、rare edges（被铲/被吃）。`IsBobsledTeamWithSled` 的 ActorSnapshot 字段已在 Round9 补上（见 §9）；4-5 自身无 bobsled。4-5 所有僵尸 body height基本不影响 GetRectOverlap（Y不参与）。
- SPLIT_PEA 本体/卡槽/图鉴未实现（仅 metadata）。
- 30-wave replay 仅4-5，其它关和 replay 的 save/resume 不建模。
- assets_local 的 Rake.json/3贴图是本地未跟踪资源；如果打包环境只取 git 跟踪文件，需要 lead 同步这些文件（来自 research）。

## 8. Round8 仍存限制

- R162 的 chooser 分支用 4-1 all unlocks验证了 pan-left hook；其它 chooser level 的 daveShift/pan-left 时间未逐个对照。若某关 ConfirmChooser 直接跳 Battle（无 pan-left）由 ConfirmChooser fallback 立即放置，可能与源具体时间点有极小时刻差；普通 no-chooser/4-5 路径已实窗验证。
- RakeNormalPlantRows 的 AdventureFinished 提权（1-1/1-2/1-3 无 dirt 限制）按源推导实现但未做 replay 真窗行位断言；R162 首通 1-1 只 row2 与 R146 4-5 row0..4已验证。
- 普通关 RAKE 的触发→伤害→200tick死亡沿用同一已 Core 验证状态机并在 R162 验证 ATTRACTING→WAITING/拉行；普通关的完整 hit/death 真窗未单独跑（4-5 已跑）。
- 未做的罕见路径：被铲/被吃、同屏多 rake（PlaceRake 每次只有一盘一个 rake；多 charge 是跨阶段不是同时）、普通关 rake 的 save/resume 真窗（只代码/字段闭环+既有 golden）。
- 既有限制仍在：SPLIT_PEA 仅 metadata；30-wave replay 仅 4-5；无 1.0.0.1051 实机逐帧；Plantern 透明看罐不可达未实现；assets_local 的 Rake 素材 gitignored 需 lead 随包带。


## 9. Round9：R4-D1 Bobsled 排除 + R4-P1 R162 截图帧等待

### 9.1 R4-D1（源 GridItem.cpp:600）
- 源条件：`!IsDeadOrDying() && !IsBobsledTeamWithSled() && mRow==mGridY && EffectedByDamage(1U)` 后才 GetRectOverlap。Bobsled 队长是 Phase=Walking、EffectedByDamage(Ground)=true、Body -50..275（BobsledComponent.OnSpawn），所以只看 EffectedByDamage 会误中；整个雪橇队（leader+followers）在 sled 存在时 IsBobsledTeamWithSled()==true。
- 实现：
  - `ActorSnapshot`（src/Level/ActorSceneContracts.cs）新可选尾字段 `bool IsBobsledTeamWithSled=false`。
  - `ActorSceneBridge.MakeActorSnapshot` 传 `state.IsBobsledTeamWithSled`（ActorInstance.World3R116.cs：BobsledSlot>=0 && state Sliding/Boarding/Crashing/Burned）；`MatchesCached` 也对比此字段，确保只变 sled 状态时 snapshot cache 会失效重建。
  - Core `ScaryPotterRakeRules.IsRakeFindZombieCandidate(isZombie,isAlive,isBobsledTeamWithSled,zombieRow,rakeRow,effectedByGround)` 纯判定；`LevelRuntime.FindRakeZombie` 用它替代旧三条件，`IsBobsledTeamWithSled` 与 EffectedByDamage 并列；旧的“4-5无bobsled/SledRiding已拒”注释已删除。
  - Core tests 12（新增 `RakeFindZombieEligibility_BobsledTeamWithSledExcluded_EvenWhenLeaderWalkingAndGroundEffectable`：leader flag true→false；follower→false；sled后 flag false→true；dead/row/plant/ground gates）。
- **R163 反射 harness**（src/Dev/R163RakeBobsledProbe.cs/.tscn，真实 LevelScene 实例，反射调用私有 LevelRuntime.FindRakeZombie）：双窗各 **9/0 exit0**。实测：
  - leader 快照（Handle7, Z_14, X=650, Row2, Phase=Walking, BodyLeft=-50/Width275, IsAlive=true, EffectedDamage(Ground)=true, flag=true）→ **null**；同一快照 flag=false → 返回 Handle7（harness sensitivity，旧 bug 可复现）。
  - follower（SledRiding+flag）→ null；混合列表 [leader,follower,normal Handle9 X570 body36/42]→ 返回 Handle9；sled后 flag=false + body36/42 → 返回 Handle7。
  - 对真实 live ActorInstance 设 BobsledSlot0/Sliding/Walking/SetBodySpanOverride(-50,275)：Bridge SnapshotActors 的 flag 从 false→true（缓存失效验证），该真实 state snapshot 经 FindRakeZombie → null。
  - 限制：本轮未做 3-6/3-7/3-9/3-10 的 full-live Zomboni造冰→Bobsled滑到耙 真窗动画；但真实生产方法 FindRakeZombie 已被反射执行、真实 ActorInstance 状态到快照字段已实测，源排除条件完整。可达关 3-6/3-7/3-9/3-10 allowed 含 bobsled 由 review4 数据审计确认。

### 9.2 R4-P1 R162 截图 stale frame
- 原 R162 在 `rt.Step()` 后立即 `GetViewport().GetTexture().GetImage()`；渲染帧未刷新→截图还是 Intro。另：wave spawn tick Z_01 在 x=784（800宽边缘外），即使渲染刷新也可能看不到；故修正为：
  1. wave spawn 断言后，让已被拉入 row2 的 Z_01 继续走到 X<=650（`approach` 循环，800 run approach=1148，nearX=649.8454；此时 rake 仍 WAITING(27)、charges0 used1、无新 draw/charge）；
  2. `await Frames(2);` 后再 GetImage 保存 `_ordinary_rake_wave_attract.png`。
- 结果：R162 双窗各 **14/0 exit0**（新增 walks-into-view 断言）。人工看图确认 800及1280两张 `r162-rake11..._ordinary_rake_wave_attract.png`：真实 Battle HUD（sun250/两卡/Level1-1/progress bar）+ Z_01 站在 row2 耙右侧（绿草行、耙可见）。R4-P1不复现。

### 9.3 Round9 验证
- build 0 error；Core 全量 **1840/0**（RakeRules 12，Vasebreaker12）；
- validate exit0 LEVELS OK crossIssues0；CoordinateGate PASS(187 files)；LevelIdGate PASS(168 files)；
- R146 800/1280 **54/0**；R161 800/1280 **33/0**；R162 800/1280 **14/0**；R163 800/1280 **9/0**；所有 final logs 无 ERROR。
- 1-1 selftest **239/0**（备份 menu_settings.cfg→临时 auto_collect=false→finally原样恢复，未污染）。
- 新文件：src/Dev/R163RakeBobsledProbe.cs/.tscn；修改：ActorSceneContracts.cs、ActorSceneBridge.cs、ScaryPotterRakeRules.cs、LevelRuntime.ScaryPotter.cs、R162OrdinaryRakeProbe.cs、ScaryPotterRakeRulesR141Tests.cs、docs、card。未 commit。
- 仍未做：full-live 3-6/3-7/3-9/3-10 冰道 Bobsled 真窗；其余既有未证不变（R4-D2 非本任务/其它代理；SPLIT_PEA metadata；30-wave仅4-5；无1.0.0.1051实机逐帧）。


## 10. Round11（仅探针修复，R5-P2）

- `R161RakeProbe` clean-anim check 去掉 `m1!=m20 && m20!=m40` 的“相对baseline覆盖像素数不等”启发式；新增
  `MaskedPairDiff(before,placed,first,second,region)` 在 placement footprint mask 内直接比较 f0→1、1→20、
  20→32、32→33、33→40、20→40 的逐像素差异，全部要求>0。HD 重采样下 f20/f40 计数可恰好同为1245/824
  但直接masked pair不同（wide 577、800 373）。
- 实跑（review5 runner HD isolated profile，seed424243）：800x600 HD **33/0 exit0**，1280x720 -Wide -Hd
  **33/0 exit0**；默认seed non-HD 双窗重跑各33/0。详细数值表见 docs/ROUND11_PROBE_FIXES_R141.md。
- 本轮仅改探针/文档，无产品代码变更；Core/gates/selftest 见最终回报。R129 的 R5-P3 见同文档。
