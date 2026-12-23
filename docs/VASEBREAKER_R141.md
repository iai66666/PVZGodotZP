# VASEBREAKER_R141 — 4-5 Vasebreaker / Scary Potter 严格还原

状态：**self-audited / lead 工作区（接在 8f2dc3b 后，未 commit）**；未做独立第三方复核。

## 1. 范围与结论

- 4-5（index 35，mLevel35）从 legacy v2（fog / chooser / 20 普通波）迁移为 **v3**，打开
  `capabilities.levelScene=true`，路由数 32→33。4-3/4-4/4-6 未打开、未改。CACTUS 数据/测试未改。
- 新增数据模式 `minigameMode="scary_potter"` + `scaryPotter` block（LevelDefinition / LevelInterpreter /
  LevelValidator / LevelVocab / LevelPlan），运行时不读 level id。
- 实测（真窗 800x600 / 1280x720）R146 探针均 **50 pass / 0 fail**；Core 全量 **1700/0**（含本任务新增 12 tests）。
- 4-5 reward SPLIT_PEA **仅元数据**（SPLIT_PEA 本体/图鉴/卡槽未实现，不声明已实现）。其余新植物/僵尸数据同旧。

## 2. 证据 → 实现（主证据 PvZ-Portable d8be0dc Challenge/Board/Coin/GridItem/CutScene/Zombie；EN 1.0.0.1051 解包资产）

| 项目 | 原版证据 | 实现 |
|---|---|---|
| 地形/背景 | Board::PickBackground → BACKGROUND_2_NIGHT；GridToPixelY night y=80+100*row；StageHasPool false；MAX_GRID_SIZE_Y=6 但 NIGHT mPlantRow=[NORMAL×5,DIRT] | 4-5 `terrain={kind:night,rows:5,playableRows:[0..4]}`；无 fog/pool/graves/poolRise；无普通波（见下） |
| 背景/房名 | CutScene 880-883 HOUSE；778-789 Dave 2500 仅 IsScaryPotterLevel && Adventure | background2.jpg offsetX -220；houseLabel PLAYERS_HOUSE；dave.variant startKey 2500 无 when（每次 adventure） |
| 非滚动 CutScene | CutScene::IsNonScrollingCutscene 619-633 含 ScaryPotter；StartLevelIntro 704-723: ReadySetPlantTime=0；mLawnMowerTime=550 | `dave.nonScrollingCutscene=true`；intro keyframes 0..6000 常数 0；`readySetPlant.enabled=false`；lawn.mowerEntryTicks=550；BattleStartTick=9050 (=6000+2500+550) |
| 6 行 mower | Board.cpp 1626-1635 mLevel35 无 row check → 6 mowers | `lawn.mowerRows=[0,1,2,3,4,5]`（新通用可选项），Mowers.InitializeMowers 使用之 |
| 20-wave 表的 RNG 前置 | InitZombieWaves→PickZombieWaves 在 Board::InitLevel 里 4-5 也完整跑（mNumWaves=20），随后才是 Challenge::InitLevel→ScaryPotterPopulate | 保留 legacy 4-5 waves 20/flag[9,19] 数据作 pregen carrier；ComposeSchedule 在构造器里消耗同一前置 RNG；UpdateWaves 对 scary_potter 立即 return；UpdateZombieSpawning 同理（Challenge 2661-2670 返回 true） |
| 起始阳光 | Board 1367-1371 ScaryPotter mSunMoney=0；StageIsNight 不抽 RandRangeInt(425,700) | startingSun=0；RollsInitialSkySun=false；R146 300 ticks 后 Sun=0 |
| seed bank | GetNumSeedsInBank 8642-8647 → 1；InitLevel 1518-1522 packet0=CHERRYBOMB；SeedPacket::SetPacketType 1125-1128 提前 return (mActive=true)；StartLevelIntro 666 放 Y=-height；IsChallengeWithoutSeedBank(LawnApp 2166-2177) 含 ScaryPotter → 不滑下；唯一滑下路径 Challenge::Update 1925-1935 需 sun>0 | seedBank={mode:locked,capacity:1,seeds:[CHERRY_BOMB]} → BattleCards 1 张; ScaryPotterMode UsesSeedChooser=false/UsesSkySun=false；SeedBankSlideOffsetY 取 `_scaryPotterSeedBankY`(-87, 仅 SpendableSun>0 每 tick +2 clip0)；HUD bankVisible 加 !ScaryPotterActive → 不画卡/不画太阳/不注册 hover；ChooseSeedsOnCurrentLevel=false。R146: 300 ticks 后仍未滑出、卡仍1、wave不变、无 chooser |
| 铲子 | ShowShovel 1307-1323 无 ScaryPotter 排除；mShowShovel=true；Board 4254-4267 pot 命中需 CURSOR_TYPE_NORMAL；MouseDownWithTool→ToolHitTest 只找 plant→FOLEY_DROP | IsShovelButtonVisible 特判 Battle+ScaryPotter 为 true（Y=0 固定）；DrawHud 把 DrawShovelHud 从 bankVisible 条件解耦；SelectShovel 在 UsableSeedInHand 时拒绝；拿铲点 pot 走 TryUseShovelAt→drop 清光标；R146 实测三个断言 |
| 锤子 | ScaryPotterMalletPot 3803-3814: AddReanimation(GridToPixelX/Y, REANIM_HAMMER), PlayReanim("anim_pot_open", ONCE_HOLD,0,40), state=MALLETING, PlayFoley(SWING)；Update 3781-3801 loopCount>0→OpenPot→state NORMAL；Board 4254-4267 MALLETING 期间不命中 pot。**EN 1.0.0.1051 Hammer.reanim 实际层名 anim_open_pot (帧9..16,8帧,12fps)，没有 anim_pot_open**（见 §4） | scaryPotter.hammerReanim=Hammer / hammerAnimation=anim_open_pot / hammerAnimRate=40；ScaryPotterClickAt: 需 normal 光标/PB/非 award/非 DaveTalking/非 malleting，取 PixelToGridX/Y 命中 live pot；写状态 + LogResumeAction("pot")+PlayCue("swing")；延迟 = ceil(animation.FrameCount*100/rate)（实为 8→20 tick，不写死）；draw 用 ReanimPlayer SeekFramePosition(age*rate/100)；到 age==delay 开罐并清 state。R146: 点击后19 tick仍持锤，第20 tick开罐，mallet state清，粒子生成，second-click锁定 |
| pot grid item | ScaryPotterPopulate 3535-3596：x 0..8 外循环,y 0..4 内循环 weight1；DontPlaceInCol；PlacePot 每组按声明顺序 while(count--){weighted pick,Rand(sum),weight0,alloc grid item}；ChangePotType 3505-3533 只挑 SCARYPOT_SEED 的 pot，按 grid item 创建顺序 weighted(Rand(seedCount-i)) 转 GRIDITEM_STATE_SCARY_POT_LEAF | Core `VasebreakerRules.Populate(ScaryPotterStagePlan, Mt19937)`；3 stages [disabled 0..5/0..4/0..3; leaf 0/2/3; pot groups count order 与源码 3563-3594 一致]；`_scaryPots` 创建顺序即 mGridItems pot 顺序。Core tests: stage0 oracle 的 RNG 状态 hash 等于 `Rand(15..1)`；stage1/2 等于 Rand(20..1)+Rand(seedCount..seedCount-leaf+1) |
| pot 组成（4-5 adventure） | Challenge 3552-3594 | stage0: seed (PEASHOOTER 5, SQUASH 5) then zombie (ZOMBIE 4, BUCKETHEAD 1); stage1: seed (PEASHOOTER 4,SNOW_PEA 5,SQUASH 4) then zombie (ZOMBIE 5,BUCKETHEAD 1,FOOTBALL 1), leaf2; stage2: seed (PEASHOOTER 5,SNOW_PEA 5,HYPNO_SHROOM 5) then zombie (ZOMBIE 6,BUCKETHEAD 2,DANCING 1,JACK 1), leaf3. 无 SUN pot |
| pot 画 | GridItem::DrawScaryPot 315-401: aX=GridToPixelX-5,aY=GridToPixelY-15；shadow plantshadow2 中心(aX-5,aY+72) scale1.3；Scary_Pot.png cel col=state-QUESTION, row1 (80x101 cels, 240x202 atlas)。mTransparentCounter=Plantern nearby 才画 row0+内容 | LevelScene.ScaryPotter: per-row LevelDrawLayer (z=row*10-1，同 grave 层但 later sibling，below plants)；`DrawScaryPotRow` 使用原版坐标/贴图（assets_local 复制原图） |
| 普通光标开罐 | ScaryPotterOpenPot 3874-3925：SEED→AddCoin(aX+20,aY,COIN_USABLE_SEED_PACKET,FROM_PLANT) mUsableSeedType=pot.seed; ZOMBIE→AddZombieInRow(type,potY,0); mPosX=aX；pot GridItemDie；若 pot 是第1个打开的 advice 从 USE_SHOVEL→DESTROY_POTS；若 completed→(final?SpawnLevelAward:Dave path) else if completed; SOUND_BONK PlaySample；PlayFoley(VASE_BREAKING)；AddPvzpParticle(aX+20,aY,GROUND,VASE_SHATTER[_LEAF|_ZOMBIE]) | Runtime.ScaryPotterOpenPot。SEED→SpawnUsableSeedPacket(aX+20,aY)：先 _rng.NextFloatRange(1.7) (velY), NextFloatRange(0.8) (velX), NextBelow(20) groundY+15；scale0.4；ZOMBIE→SpawnZombieActor(RollInitializeSpawnX:true 消费 AddZombieInRow variant Rand5→Initialize x/groan/speed…)，随后 state.X=pot像素x；Audio SOUND bonk sample + PlayCue vase_breaking (Foley 表 id35,pitch-5)；VaseShatter particle（新增 particles.json systems/IMAGE_VASE_CHUNKS 9x1）；advice 替换；后接 completed 分支（同源顺序） |
| 可用种子包 | Coin.cpp: COIN_USABLE_SEED_PACKET init width=IMAGE_SEEDS(50x70), render order FOG+2；CoinInitialize FROM_PLANT 330-335；同普通 Coin Update/Fall/Collected/Fade 路径：scale +0.02→1；地面 DisappearTime 1500（1507-1510），>1500 后 fade15；near-expiry grayness 192 alternation；点击 Collect：PlaySample(SOUND_SEEDLIFT) → cursor PLANT_FROM_USABLE_COIN → mIsBeingCollected；MouseHitTest 需 NORMAL，rect [X,X+50)x[Y,Y+70)；UpdateCollected 只 mDisappearCounter++；DroppedUsableSeed timesDropped0→DisappearCounter=min(…,1200);timesDropped++ | Runtime UsableSeedPacketState + UpdateUsableSeedPackets （在 TickScaryPotter 里先于 mallet 更新，新 coin 同 tick 不 Step，同 Board::Update order）；TryCollectUsableSeedAt 新→旧命中；UsableSeedInHand；CancelUsableSeedSelection(DroppedUsableSeed)；LevelScene.DrawUsableSeedPackets 在 64 层（FOG）用 RuntimeSeedPacketRenderer style(grayness, drawCost:false)。R146: 等45ticks（scale1）点击→hand；点击空地块→0 阳 PEASHOOTER 种下，plants=1，packet/手清空，卡冷却不变 |
| 可用种子种下 | Board::MouseDownWithPlant 3868-3874 → CURSOR_TYPE_PLANT_FROM_USABLE_COIN: CanPlantAt→AddPlant→aCoin->Die(); 走到 3977 ClearCursor。失败则保留光标；点击界外/非法地→RefreshSeedPacketFromCursor (Dropped) | TryPlantUsableSeedAt: CanPlantSeedAt（共享 Board::CanPlantAt 地形/grave/crater/pot阻挡/双层占用）+Bridge.Spawn+_plantHandles/_plantsPlaced/种植音效/粒子/OnPlantPlaced/ClearAdvice；失败保留；界外/不可种→CancelUsableSeedSelection；plant cursor ghost/preview 支持 usable coin（CursorObject::Draw 同款）；ESC 取消也处理 |
| pot 阻挡种植 | Board 2791 GetScaryPotAt→PLANTING_NOT_HERE | CanPlantSeedAt 加 ScaryPotterHasPotAt 检查（bank/usable 共用） |
| Jack | Zombie.cpp 512-515 Initialize: IsScaryPotterLevel → mPhaseCounter=10；UpdateZombieJackInTheBox 2036-2083 到0→POPPING 110；爆炸 KillAllZombiesInRadius255 burn flags255、KillAllPlantsInRadius90、PARTICLE_JACKEXPLODE、Shake(4,-6)、DieNoLoot；随后 if ScaryPotter → ScaryPotterJackExplode(aPosX,aPosY)（3927-3941: PixelToGrid; GridInRange(x,y,±1,±1) over live GRIDITEM_SCARY_POT in mGridItems order→OpenPot） | ActorSceneBridge.Vasebreaker.cs 实现 `IActorHost.IsScaryPotterLevel`（仅 plan active）与 `ScaryPotterJackExplodeRequest`；runtime.ScaryPotterJackExplode 按 pot 创建顺序开 3x3 内 live pot。为允许爆炸 (ActorSceneBridge.Tick 字典枚举中)调 Spawn 产生的新 zombie，Tick 枚举改 `_actors.ToArray()`（新 actor 下一 tick 才 tick）。R146: Jack pot 开启后 Z_16 StateTimer==10；~110+10 tick 后 3x3 邻居 pot 全开（实测 opened 3，邻 pot 数由位置决定） |
| 清理 | PuzzleNextStageClear 3943-4000: PlaySample(HUGE_WAVE)、counter/progress 0、on-board zombies DieNoLoot、plants Die、RefreshSeedPacketFromCursor、COIN_USABLE_SEED_PACKET Die、其他 coin TryAutoCollectAfterLevelAward、GridItem all Die、mSurvivalStage++、ClearAdviceImmediately、mLevelAwardSpawned=false、PARTICLE_SCREEN_FLASH(400,300,TOP) | ScaryPotterPuzzleNextStageClear：Audio hugewave sample；zombie.DieWithLoot()（无 loot 的 DieNoLoot path）；combat 1e6 kill plants；CancelUsable + _selectedCard/_shovelSelected 清、usable 清；AutoCollectMoneyAfterLevelAward；pots/rakes clear；stage++；ClearBoardAdvice；screen_flash 粒子（particles.json 新增） |
| 阶段/倒计时 | FadeOutLevel 1871-1888 non-final → mNextSurvivalStageCounter=500、ClearAdvice、无 win sound；UpdateLevelEndSequence 1705-1755：counter>0 && !IsScaryPotterDaveTalking → --；==300: CrazyDaveEnter, TalkIndex(stage==0?2700:2800), PuzzleNextStageClear(), counter=100；IsScaryPotterDaveTalking=ScaryPotter && counter>0 && DaveState!=OFF；adventure counter 0 后 return | Runtime ScaryPotterPuzzlePhaseComplete (500, no music), UpdateScaryPotterEndSequence 每 UpdateBattle 末调用；ScaryPotterDaveTalking；ScaryPotterDaveEnterAndTalk 复用 DaveEnter/SetDaveMessage；DaveOnBattleStep 里推进 DaveAdvanceAnimationTick；Battle-click 在 DaveTalking 时消费并 AdvanceScaryPotterDaveDialogue；Space/Enter 亦推进；Advance: next+1 无文本→DaveLeave(musicFade:false)；新 message==2702/2801→ScaryPotterPopulate + PlayFoley(PLANT)+PlaceRake |
| 阶段完成触发 | ScaryPotterOpenPot completed 分支；Zombie::TrySpawnLevelAward 7158-7192（DropLoot 7295 之前 / DieNoLoot 7436）；non-final→PuzzlePhaseComplete(PixelToGridXKeepOnBoard(mPosX+75))；final→coin COIN_FINAL_SEED_PACKET 等 | ScaryPotterOpenPot 直接判定；RequestZombieLoot 开头 `if ScaryPotterActive && TryFinishScaryPotterIfComplete() return`（先于常规战利品 roll，同源先 TrySpawnLevelAward）；每 UpdateBattle 末兜底 TryFinishScaryPotterIfComplete（覆盖 DieNoLoot 无 loot 路径）。final→ScaryPotterSpawnLevelAward：BeginLevelAward(reward, GridToPixelX(col)+40, GridToPixelY(col,row)+40)+screen_flash。R146 实测 stage0→1→2 与 final SPLIT_PEA award→Won |
| 奖励 | SpawnLevelAward(2004-2037): aPosX=GridToPixelX+40, aPosY=GridToPixelY+40; first-time adventure COIN_FINAL_SEED_PACKET; PlayFoley(SPAWN_SUN); AddCoin(COIN_MOTION_COIN); screen flash；AwardScreen GetAwardSeedForLevel(35)=SPLIT_PEA | data.reward.seeds=[SPLIT_PEA]；BeginLevelAward（既有路径，含 award coin/落地/collect 600-tick fade→Phase.Won）；R146 LevelAwardSeedId=SPLIT_PEA，阶段2，counter0，Phase Won |
| 音乐 | Music::StartGameMusic 586-587 ScaryPotter→CEREBRAWL（早于 night&pool）；StartLevelIntro mCrazyDaveTime>0→CrazyDave theme；DaveLeave 后 ChooseSeedsOnCurrentLevel false + IsNonScrolling→FadeOut(50) | 4-5 music.track="cerebrawl"；intro.music track crazy_dave；dave.musicTrack crazy_dave；ChooseSeedsOnCurrentLevel 加 ScaryPotterActive→false（导致 DaveLeave(musicFade:true) 走非滚动分支 fade out，不切 chooseyourseeds）；battle 开始用 cerebrawl（既有 audio） |
| 预览 | PlaceStreetZombies: 由 20-wave 实际表按类型比例 floor(c*10/total),capacity10；StageHasPool false→无 ducky extra；非滚动 intro | intro.streetZombies types [Z_01,Z_02] capacity10；R146 StreetPreview.Count=9 (Z_01x6,Z_02x3)，无 Z_11；intro 结束移除（既有） |
| 存档 | 原版 SaveGame sync mScaryPotterPots / challenge state；本移植用确定性 seed+动作重放 | LevelMidlevelSnapshot 新增可选 ScaryPotterStage/Pots/NextStageCounter/MalletState/MalletAge(+1 编码,0 不写)/UsableSeeds（WhenWritingDefault → 旧 golden bytes 不变）；capture 写入；replay 后比对仅 ScaryPotterActive；actions 新增 pot/useed/uplant；codec Validate 接受这三类；cancel 兼容 usable hand。旧 1-1/1-8/2-5 四个 golden fixture 字节不变（Core 实测） |

## 3. 关键证据：1.0.0.1051 EN Hammer.reanim

- 解包 `work/pvz_research/asset-pipeline/out/reanim_all/Hammer.json`（asset-pipeline，EN 1.0.0.1051 main.pak）；JSON sha256 前16 `3472AF9A63959F28`。
- format.fps=12, timelineFrames=17；animations: anim_whack_zombie(帧0..8,9帧), **anim_open_pot(帧9..16,8帧)** — 没有 anim_pot_open。
- rate 40：8/(40/100)=20 tick；实现通过 FrameCount/rate 计算（不是写死常量）。R146 实测 delay=20。
- 相关原文行在 docs/WORLD4_EVIDENCE_RESOLUTION.md §4 C+L（含 [S]/[W]/[O] 裁决与 wiki 线索）及
  work/w4-research/cards/C_vasebreaker_ui.md。

## 4. 外部线索 → 源码裁决（证据政策）

- 先检 PDF（work/pvz_research/贴吧轨道读本提要V3.0.离线第叁版.pdf）：该读本为轨道/出怪时序提要，无 Vasebreaker 专章（本轮无相关摘录可引；不编造页码）。以既有 `C_vasebreaker_ui.md` 与 WORLD4_EVIDENCE_RESOLUTION §4 的 [W] 记录为外部线索：
  StrategyWiki Fog / PvZ wiki.gg Vasebreaker / PSNProfiles Replanted 指南 提到 Vasebreaker 需谨慎用 Cherry Bomb、要 150 阳——与源码“若可见则有 150 价签”一致；但 Replanted 非 1.0.0.1051。
- 源码裁决覆盖 wiki：“4-5 显示一个 CHERRYBOMB 卡”是误读：数据上 1 张、mActive=true，但 adventure 4-5 的 mSunMoney 恒 0、seed bank 永不滑下 ⇒ 不可见/不可用。樱桃花费逻辑只在假设 sun>0 的 future/challenge 才可达。
- 源码裁决覆盖 SCOPE：4-5 不是 fog/pool，是 NIGHT；无普通波；pot 组成/leaf 随机/Populate 顺序；Dave2500 每 adventure 且非滚动。
- 1.0.0.1051 直接反编译只为 [O] 部分（Hammer 美术布局、anim_open_pot）复核；没有 video 帧测（UNVERIFIED 部分见 §6）。

## 5. 测试与验证（本人实跑，2026-12-23）

| 项 | 结果 |
|---|---|
| dotnet build PVZGodotZP.csproj | 0 error |
| Core 全量 dotnet test ... | **1700 passed / 0 failed**（本任务 12 tests；routed count 32→33 断言、ExplosionAccessibility fullscreen 2→3(screen_flash)、golden snapshot bytes 不动） |
| Godot --headless -- --validate-data | exit0, LEVELS OK levels=50 plants=49 zombies=33 ... crossIssues=0；4-5 rows=Night5 sun=0 cards=1 |
| CoordinateGate.ps1 | PASS (174 files) |
| LevelIdGate.ps1 | PASS (155 files) |
| R146VasebreakerProbe @800x600（真窗，seed 20261213） | **pass=50 fail=0** exit0；`work/r146-vasebreaker/r146-43_*.png` |
| R146VasebreakerProbe @1280x720（真窗，seed 20261213） | **pass=50 fail=0** exit0；`.../r146-wide_*.png` |
| 1-1 selftest（AutoCollect 默认关；临时关掉本机残留 auto_collect=true 后跑，跑完恢复原 config） | **passes=239 failures=0** exit0 |
| 4-1 probe R143 / 4-2 probe R145 真窗 800x600 | 各 **pass=14 fail=0** exit0（未回归） |
| capability report | 已按当前树 `--write`；feature `scary_potter_vasebreaker` 已登记 |

R146 覆盖（摘要）：v3/night 行/无 fog·pool·graves·waves；背景/房名/Dave2500 非滚动；3 阶段组成、禁用列、leaf；
stage0 placement 与独立 oracle（ComposeSchedule→VasebreakerRules）逐项一致；StreetPreview capacity10=9 无 ducky；
Intro 三句→Battle@9050；Battle 初隐藏 Y=-87/1 CHERRYBOMB/六个 mower；300 tick 后 pots15/wave0/cd1800/bank-87/sun0；
铲子显示且可选，点 pot 无效；normal click→mallet delay20/age 锁；19 仍持锤，20 开罐；
advice 切换；usable packet 生成（X=potX+20,Y=potY,Age0）/45tick落地scale1/点击进手(gray128)；
点空地块0阳种 P_01 成功；阶段清理→counter>0→Dave2700(counter100)→2701→2702 populate 20/leaf2→2704 离开→counter0；
stage1 清理→Dave2800→2801 populate 25/leaf3→离开；stage2 Jack phaseCounter=10→3x3 邻罐链开；
final SPLIT_PEA award→land→collect→Won；截图包括 intro、battle pots、mallet in-flight、usable in-hand、stage1/2 布局、award。

测试文件：tests/PVZGodotZP.Core.Tests/VasebreakerR141Tests.cs（12）：
data 字段/3 stages 组成顺序；interp plan/card locked/sky flags；stage0 RNG oracle=15..1；
stage1/2 leaf oracle；leaf 非 zombie/边界 throws；PickWeightedIndex 0 权/一次 draw；Jack range 3x3；
validator 负例（sun pot、2 stage、leaf 超、dup/越界 col、无 pot、seedBank 非 locked/cap/seed、scary 缺失/多余、
hammerAnimation 空、mowerRows dup/越界、seedId 空、IsMinigame=false、Plantern 不在 4-5 可得 pot 种子/种子槽 等）；
`WaveReplayRules`：首通 20-wave 重建与 shipped budgets 逐字段一致；AdventureFinished 30-wave flags[9,19,29]/budget 样例（wave9/19/29）/同 seed 下与首通 pot 布局不同且确定性；introduced-zombie 日程被拒绝。

## 5b. 收尾项（第二轮：RAKE / hover / fade / Plantern / 30-wave replay）

### RAKE（可达）
- 证据：Board::PlaceRake 1564-1614（需要 mPurchases[STORE_ITEM_RAKE]；gridX 从7开始被每个 live pot 的 gridX≤当前→pot.col-1 拉左，忽略 col0；row 是 rows0..4 等权 weighted pick）；GridItem::UpdateRake 592-644（RakeFindZombie rect 63x80 同行+EffectedByDamage(1)；trigger→reanim rate20/counter200/FOLEY_SWING；ShouldTriggerTimedEvent(0.8) → TakeDamage(1800)+FOLEY_BONK；counter0→die）；Board::Update 的 mGridItems update 每 tick。
- 实现：LevelScene 把 `chooserProfile.StorePurchases["RAKE"]` 作为新可选 `rakeCharges` 传入 `new LevelRuntime(...)`；runtime fields `_scaryPotterRakeChargesAtStart/_scaryPotterRakeCharges/ScaryPotterRakeChargesUsed`；`ScaryPotterPlaceRake` 无 charge 早退，消费 charge/NextBelow(rows weights 5)，在 2702/2801 的 populate 后调用（同一 AdvanceCrazyDaveDialog 分支）；`UpdateScaryPotterRakes` 近似实现 trigger+1800 伤害+200 countdown（0.8s 窗口用 counter==40 近似 ShouldTriggerTimedEvent，未播放 rake reanim 本体/也未绘制 rake 贴图——只见击中效果）。`PersistScaryPotterRakeSpends` 在 LevelScene 每帧把消费 delta 写回 profile StorePurchases["RAKE"]（原版是在 PlayerInfo 内存中 mPurchases--；零值规范化为删 key）；`_scaryPotterRakeChargesApplied` 基线避免 resume replay 重复扣。Midlevel snapshot 增 `ScaryPotterRakeChargesInitial/ScaryPotterRakeCharges/ScaryPotterRakeCount` 可选字段（WhenWritingDefault）并参与 replay 校验；加载 resume 时 ctor 使用 snapshot 的初始 charge。
- R146 实测（profile StorePurchases RAKE=1）：2702 populate 后 `ScaryPotterRakes.Count==1`、列=leftmost pot column−1、row0..4、charges0、used1；随后帧（Shot）持久化把 profile RAKE 1→0（读取 DB shape 验证）；之后仍能走完 30 波前/全流程。
- 未做：RAKE 的 reanim 美术/动画（只做了逻辑）、RakeFindZombie 的完整 zombie rect（用 snapshot Body span）、被吃/铲除等边缘；文档标注为近似。

### pot hover highlight（可达视觉）
- 证据：Board::UpdateMousePosition 3136-3160 对 ScaryPot set mHighlighted=false，再对 OBJECT_TYPE_SCARY_POT 命中 set true；GridItem::DrawScaryPot 388-398 在 mHighlighted 时 additive 重画 row1 cel，Color(255,255,255,196)（mTransparentCounter==0 时）。
- 实现：`LevelRuntime.UpdateScaryPotterHover(Vector2)`（仅 Battle、非 DaveTalking、非 MALLETING、无 card/shovel/usable 光标；PixelToGridX/Y→live pot id or -1）；LevelScene 每帧 SyncScaryPotterViews 里用 `GetLocalMousePosition()` 调它并存 `_scaryPotterHoveredPotId`；每行新增 additive CanvasItemMaterial 的 `ScaryPotHighlightLayer_row`（z=row*10−1，在 pot 层之后 sibling）画同一 cel + alpha 196/255。R146 直接调用 UpdateScaryPotterHover 断言 live pot cell→其 id、board 外→−1。

### usable seed packet fade alpha（已修）
- 证据：Coin::GetColor 775-790 / UpdateFade 472-482（FadeCount 15→0 线性 alpha 255→0）；可用的 COIN_USABLE_SEED_PACKET 到 GetDisappearTime 1500 后 StartFade。
- 实现：RuntimeSeedPacketRenderer.Draw/DrawCore 加可选 `alpha`（默认1，不改其它调用）；tint/darkTint alpha 乘之。LevelScene.DrawUsableSeedPackets 把 `FadeTicks/15` 传给 renderer（之前只跳过≤0.001）；grayness/near-expiry 逻辑不变。

### Plantern 透明看罐（4-5 adventure 不可达，不实现）
- 证据：GridItem::UpdateScaryPot 507-541 只有在 `aPlant->mSeedType == SEED_PLANTERN && !NotOnGround()` 且 |Δcol|≤1/|Δrow|≤1 才 mTransparentCounter++；DrawScaryPot 324-385 只在 >0 时画 row0 空白罐+内容包/缓存僵尸。
- 4-5 adventure 可达植物来源：pot seeds 仅 PEASHOOTER / SNOW_PEA / SQUASH / HYPNO_SHROOM；seed bank 唯一卡 CHERRY_BOMB（且隐藏不可用）；没有预种植物/gift 植物；无其他来源。故 4-5 上没有合法方式把 PLANTERN 放到罐旁，`mTransparentCounter` 永远 0，透明分支不可达。Core 测试锁定 4-5 pot seed 无 PLANTERN、seed bank 仅 CHERRY_BOMB。若未来加入“put plantern nearby”的 cheat/额外数据，此视觉分支仍需实现。

### AdventureFinished 4-5 replay 30-wave
- 证据 Board::PickZombieWaves 600-797：AdventureFinished (HasFinishedAdventure) & mLevel!=5 → aZombiePoints=aWave*2/5+1；mNumWaves=gZombieWaves[34]=20 → (!first-time && !miniboss) mNumWaves=30；flags mNumWaves>=10 → wave%10==9（9,19,29）；旗波 plain=min(points,8); points=(int)(points*2.5f)-plain*NORMAL value−FLAG value；final PutInMissingZombies 依 type 升序补未在 forced/pick 的 allowed types（skip YETI）并扣 value；4-5 无 introduced zombie；x1 multiplier。
- 实现：`src/Simulation/WaveReplayRules.cs` 生成 replay `LevelWaveSchedule`（30 waves + 30 budgets: BasePoints/PlainNormals/PointsAfterFlag/Forced/Missing/SpendBudget 等；只支持 introduced=-1），LevelRuntime ctor 在 `ScaryPotterActive && chooserProfile.AdventureFinished && Points` 时用 replay schedule 跑 `WaveBudgetComposer.ComposeSchedule`（同共享 RNG）再 ScaryPotterPopulate；plan carrier 仍 20。Core test 将首次 20-wave generator 与 shipped budgets 逐字段对拍（验证公式/生成器）；R146 用 finished=true profile 跑启动：WaveZombiePlan=30、stage0 pots 与 replay oracle 完全相等、与首通布局不同、仍进 Battle@9050 且 15 pots。
- 限制：仅 4-5（scary_potter）；其它关 AdventureFinished 仍未建模；generator 遇到 introduced zombie 会抛异常（4-5 为 none）；30-wave 只用于 RNG 前置与 preview 的 composed 表。

## 6. 未完成 / 未证 / 必须在后续修

- RAKE：放置/扣 profile charge（可持久化）/NextBelow(5) 行选/触发 1800 伤害+200 倒计时已实现；**reanim 本体与 rake 贴图/trigger 时序（counter==40 近似 0.8s）为已知近似**，RakeFindZombie 用 snapshot Body span；被铲/被吃等边缘未做。
- Plantern 透明看罐按 4-5 可达性证明不可达（§5b），未实现。
- pot hover highlight、usable packet fade alpha、AdventureFinished 30-wave replay 已按 §5b 实现；replay 仅 4-5。
- 1.0.0.1051 直接反编译只为 [O] 部分（Hammer 美术布局、anim_open_pot）复核；没有 video 帧测（UNVERIFIED 部分见 §6）。

## 5. 测试与验证（本人实跑，2026-12-23）

| 项 | 结果 |
|---|---|
| dotnet build PVZGodotZP.csproj | 0 error |
| Core 全量 dotnet test ... | **1700 passed / 0 failed**（本任务 12 tests；routed count 32→33 断言、ExplosionAccessibility fullscreen 2→3(screen_flash)、golden snapshot bytes 不动） |
| Godot --headless -- --validate-data | exit0, LEVELS OK levels=50 plants=49 zombies=33 ... crossIssues=0；4-5 rows=Night5 sun=0 cards=1 |
| CoordinateGate.ps1 | PASS (174 files) |
| LevelIdGate.ps1 | PASS (155 files) |
| R146VasebreakerProbe @800x600（真窗，seed 20261213） | **pass=50 fail=0** exit0；`work/r146-vasebreaker/r146-43_*.png` |
| R146VasebreakerProbe @1280x720（真窗，seed 20261213） | **pass=50 fail=0** exit0；`.../r146-wide_*.png` |
| 1-1 selftest（AutoCollect 默认关；临时关掉本机残留 auto_collect=true 后跑，跑完恢复原 config） | **passes=239 failures=0** exit0 |
| 4-1 probe R143 / 4-2 probe R145 真窗 800x600 | 各 **pass=14 fail=0** exit0（未回归） |
| capability report | 已按当前树 `--write`；feature `scary_potter_vasebreaker` 已登记 |

R146 覆盖（摘要）：v3/night 行/无 fog·pool·graves·waves；背景/房名/Dave2500 非滚动；3 阶段组成、禁用列、leaf；
stage0 placement 与独立 oracle（ComposeSchedule→VasebreakerRules）逐项一致；StreetPreview capacity10=9 无 ducky；
Intro 三句→Battle@9050；Battle 初隐藏 Y=-87/1 CHERRYBOMB/六个 mower；300 tick 后 pots15/wave0/cd1800/bank-87/sun0；
铲子显示且可选，点 pot 无效；normal click→mallet delay20/age 锁；19 仍持锤，20 开罐；
advice 切换；usable packet 生成（X=potX+20,Y=potY,Age0）/45tick落地scale1/点击进手(gray128)；
点空地块0阳种 P_01 成功；阶段清理→counter>0→Dave2700(counter100)→2701→2702 populate 20/leaf2→2704 离开→counter0；
stage1 清理→Dave2800→2801 populate 25/leaf3→离开；stage2 Jack phaseCounter=10→3x3 邻罐链开；
final SPLIT_PEA award→land→collect→Won；截图包括 intro、battle pots、mallet in-flight、usable in-hand、stage1/2 布局、award。

测试文件：tests/PVZGodotZP.Core.Tests/VasebreakerR141Tests.cs（12）：
data 字段/3 stages 组成顺序；interp plan/card locked/sky flags；stage0 RNG oracle=15..1；
stage1/2 leaf oracle；leaf 非 zombie/边界 throws；PickWeightedIndex 0 权/一次 draw；Jack range 3x3；
validator 负例（sun pot、2 stage、leaf 超、dup/越界 col、无 pot、seedBank 非 locked/cap/seed、scary 缺失/多余、
hammerAnimation 空、mowerRows dup/越界、seedId 空、IsMinigame=false、Plantern 不在 4-5 可得 pot 种子/种子槽 等）；
`WaveReplayRules`：首通 20-wave 重建与 shipped budgets 逐字段一致；AdventureFinished 30-wave flags[9,19,29]/budget 样例（wave9/19/29）/同 seed 下与首通 pot 布局不同且确定性；introduced-zombie 日程被拒绝。

## 5b. 收尾项（第二轮：RAKE / hover / fade / Plantern / 30-wave replay）

### RAKE（可达）
- 证据：Board::PlaceRake 1564-1614（需要 mPurchases[STORE_ITEM_RAKE]；gridX 从7开始被每个 live pot 的 gridX≤当前→pot.col-1 拉左，忽略 col0；row 是 rows0..4 等权 weighted pick）；GridItem::UpdateRake 592-644（RakeFindZombie rect 63x80 同行+EffectedByDamage(1)；trigger→reanim rate20/counter200/FOLEY_SWING；ShouldTriggerTimedEvent(0.8) → TakeDamage(1800)+FOLEY_BONK；counter0→die）；Board::Update 的 mGridItems update 每 tick。
- 实现：LevelScene 把 `chooserProfile.StorePurchases["RAKE"]` 作为新可选 `rakeCharges` 传入 `new LevelRuntime(...)`；runtime fields `_scaryPotterRakeChargesAtStart/_scaryPotterRakeCharges/ScaryPotterRakeChargesUsed`；`ScaryPotterPlaceRake` 无 charge 早退，消费 charge/NextBelow(rows weights 5)，在 2702/2801 的 populate 后调用（同一 AdvanceCrazyDaveDialog 分支）；`UpdateScaryPotterRakes` 近似实现 trigger+1800 伤害+200 countdown（0.8s 窗口用 counter==40 近似 ShouldTriggerTimedEvent，未播放 rake reanim 本体/也未绘制 rake 贴图——只见击中效果）。`PersistScaryPotterRakeSpends` 在 LevelScene 每帧把消费 delta 写回 profile StorePurchases["RAKE"]（原版是在 PlayerInfo 内存中 mPurchases--；零值规范化为删 key）；`_scaryPotterRakeChargesApplied` 基线避免 resume replay 重复扣。Midlevel snapshot 增 `ScaryPotterRakeChargesInitial/ScaryPotterRakeCharges/ScaryPotterRakeCount` 可选字段（WhenWritingDefault）并参与 replay 校验；加载 resume 时 ctor 使用 snapshot 的初始 charge。
- R146 实测（profile StorePurchases RAKE=1）：2702 populate 后 `ScaryPotterRakes.Count==1`、列=leftmost pot column−1、row0..4、charges0、used1；随后帧（Shot）持久化把 profile RAKE 1→0（读取 DB shape 验证）；之后仍能走完 30 波前/全流程。
- 未做：RAKE 的 reanim 美术/动画（只做了逻辑）、RakeFindZombie 的完整 zombie rect（用 snapshot Body span）、被吃/铲除等边缘；文档标注为近似。

### pot hover highlight（可达视觉）
- 证据：Board::UpdateMousePosition 3136-3160 对 ScaryPot set mHighlighted=false，再对 OBJECT_TYPE_SCARY_POT 命中 set true；GridItem::DrawScaryPot 388-398 在 mHighlighted 时 additive 重画 row1 cel，Color(255,255,255,196)（mTransparentCounter==0 时）。
- 实现：`LevelRuntime.UpdateScaryPotterHover(Vector2)`（仅 Battle、非 DaveTalking、非 MALLETING、无 card/shovel/usable 光标；PixelToGridX/Y→live pot id or -1）；LevelScene 每帧 SyncScaryPotterViews 里用 `GetLocalMousePosition()` 调它并存 `_scaryPotterHoveredPotId`；每行新增 additive CanvasItemMaterial 的 `ScaryPotHighlightLayer_row`（z=row*10−1，在 pot 层之后 sibling）画同一 cel + alpha 196/255。R146 直接调用 UpdateScaryPotterHover 断言 live pot cell→其 id、board 外→−1。

### usable seed packet fade alpha（已修）
- 证据：Coin::GetColor 775-790 / UpdateFade 472-482（FadeCount 15→0 线性 alpha 255→0）；可用的 COIN_USABLE_SEED_PACKET 到 GetDisappearTime 1500 后 StartFade。
- 实现：RuntimeSeedPacketRenderer.Draw/DrawCore 加可选 `alpha`（默认1，不改其它调用）；tint/darkTint alpha 乘之。LevelScene.DrawUsableSeedPackets 把 `FadeTicks/15` 传给 renderer（之前只跳过≤0.001）；grayness/near-expiry 逻辑不变。

### Plantern 透明看罐（4-5 adventure 不可达，不实现）
- 证据：GridItem::UpdateScaryPot 507-541 只有在 `aPlant->mSeedType == SEED_PLANTERN && !NotOnGround()` 且 |Δcol|≤1/|Δrow|≤1 才 mTransparentCounter++；DrawScaryPot 324-385 只在 >0 时画 row0 空白罐+内容包/缓存僵尸。
- 4-5 adventure 可达植物来源：pot seeds 仅 PEASHOOTER / SNOW_PEA / SQUASH / HYPNO_SHROOM；seed bank 唯一卡 CHERRY_BOMB（且隐藏不可用）；没有预种植物/gift 植物；无其他来源。故 4-5 上没有合法方式把 PLANTERN 放到罐旁，`mTransparentCounter` 永远 0，透明分支不可达。Core 测试锁定 4-5 pot seed 无 PLANTERN、seed bank 仅 CHERRY_BOMB。若未来加入“put plantern nearby”的 cheat/额外数据，此视觉分支仍需实现。

### AdventureFinished 4-5 replay 30-wave
- 证据 Board::PickZombieWaves 600-797：AdventureFinished (HasFinishedAdventure) & mLevel!=5 → aZombiePoints=aWave*2/5+1；mNumWaves=gZombieWaves[34]=20 → (!first-time && !miniboss) mNumWaves=30；flags mNumWaves>=10 → wave%10==9（9,19,29）；旗波 plain=min(points,8); points=(int)(points*2.5f)-plain*NORMAL value−FLAG value；final PutInMissingZombies 依 type 升序补未在 forced/pick 的 allowed types（skip YETI）并扣 value；4-5 无 introduced zombie；x1 multiplier。
- 实现：`src/Simulation/WaveReplayRules.cs` 生成 replay `LevelWaveSchedule`（30 waves + 30 budgets: BasePoints/PlainNormals/PointsAfterFlag/Forced/Missing/SpendBudget 等；只支持 introduced=-1），LevelRuntime ctor 在 `ScaryPotterActive && chooserProfile.AdventureFinished && Points` 时用 replay schedule 跑 `WaveBudgetComposer.ComposeSchedule`（同共享 RNG）再 ScaryPotterPopulate；plan carrier 仍 20。Core test 将首次 20-wave generator 与 shipped budgets 逐字段对拍（验证公式/生成器）；R146 用 finished=true profile 跑启动：WaveZombiePlan=30、stage0 pots 与 replay oracle 完全相等、与首通布局不同、仍进 Battle@9050 且 15 pots。
- 限制：仅 4-5（scary_potter）；其它关 AdventureFinished 仍未建模；generator 遇到 introduced zombie 会抛异常（4-5 为 none）；30-wave 只用于 RNG 前置与 preview 的 composed 表。

## 6. 未完成 / 未证 / 必须在后续修

- **RAKE 未接 profile 购买**：`ScaryPotterPlaceRake` 已按 Board::PlaceRake 1564-1614 实现（无 charge 早退、gridX=≤7 拉至最左 pot 左一格、rows 0..4 均匀 weighted pick、consumes charge），
  UpdateScaryPotterRakes 实现 trigger/damage 200/0.8s 近似；但 `_scaryPotterRakeCharges` 目前无来源（LevelRuntime 未接收 profile.StorePurchases["RAKE"]）。故实际 4-5 若玩家买过 rake，原版会放耙，本实现目前无耙。需把 rake charges 从 profile 传入 runtime 并验证消费持久化。
- **Plantern 透明看罐**（GridItem::UpdateScaryPot/mTransparentCounter、DrawScaryPot row0+内容+alpha）未实现；4-5 adventure 不会在 pot 旁边有 plantern（种子池无 plantern），但若把 plantern 种到旁边，视觉缺。
- pot hover highlight（Board::UpdateMousePosition mHighlighted 加色）未实现（纯视觉）。
- 可用种子包/球衰减 alpha 未应用（DrawUsableSeedPackets 只按 grayness，FadeTicks 仅决定是否跳过；无线性 alpha）。不影响生命周期/点击。
- 1.0.0.1051 直接反编译/视频帧测未做：本任务使用 PvZ-Portable 源码 + 解包 1.0.0.1051 美术资产（Hammer/Scary_Pot/vase_chunks/vase_breaking/ScreenFlash/VaseShatter*.json）交叉；[O] UNVERIFIED 部分同 WORLD4_EVIDENCE_RESOLUTION §4。
- SPLIT_PEA 本体/卡槽/图鉴 未实现（仅 reward metadata；与 4-2 CACTUS 一样 data-only）。
- 本轮未做独立复核；R146 是真窗实跑但作者自审。
