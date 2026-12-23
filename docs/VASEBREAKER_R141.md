# VASEBREAKER_R141 — 4-5 Vasebreaker / Scary Potter 严格还原（含 Round6 RAKE 精确修复）

状态：**self-audited / lead 工作区（基于 3ebc31a，未 commit）**；独立复核待 lead 做。上一版本文档误留有重复段落与 RAKE 近似描述，本版已重写清理。

## 1. 范围与结论

- 4-5（mLevel35）由 legacy v2 迁为 **v3**，`capabilities.levelScene=true`，路由 32→33；4-3/4-4/4-6 未打开。
- 数据模式 `minigameMode="scary_potter"` + `scaryPotter` block（LevelDefinition / LevelInterpreter / LevelValidator / LevelVocab / LevelPlan）；运行时不读 level id。
- 4-5：night rows5（playable0..4）、无 fog/pool/graves、无普通波；sun0；seedBank locked cap1 CHERRY_BOMB（隐藏永不下滑）；三阶段 pot 15/20/25（禁用列6/5/4、LEAF伪装0/2/3）；6 mower；Dave2500 非滚动→Battle@9050；reward SPLIT_PEA（**仅元数据**，本体未实现）；next 4-6；cerebrawl。
- 第二轮收尾：RAKE 逻辑/可见 reanim（Round6 修精确，见 §3）、pot hover highlight、usable packet fade alpha、AdventureFinished 30-wave replay；Plantern 透明看罐按可达性判定不在 4-5 实现。
- **RAKE Round6**：删除 counter==40 近似；改为原版 Reanimation::mAnimTime + ShouldTriggerTimedEvent(0.8f) 精确状态机 + 绘制 REANIM_RAKE。详见 §3。
- 本轮实跑汇总：Core **1828/0**，validate exit0 crossIssues0，CoordinateGate(187)/LevelIdGate(168) PASS，R146 双窗各 **50/0**，R161 RAKE **33/0**（见 §5）。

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

## 4. 其它第二轮收尾（已实现，证据保留）

- **RAKE profile**：`LevelScene.RebuildActorsAndRuntime` 以 optional `rakeCharges` 传 `chooserProfile.StorePurchases["RAKE"]`（resume 用 snapshot 的 `ScaryPotterRakeChargesInitial`）；只有 scary_potter 初始化状态；`ScaryPotterPlaceRake` charge>0 才消费/NextBelow(5)行/递增 `ScaryPotterRakeChargesUsed`；`LevelScene.PersistScaryPotterRakeSpends` 每帧写回 delta 到 profile StorePurchases["RAKE"]（零值规范化删 key）；`_scaryPotterRakeChargesApplied` 基线防 replay 重复扣；Midlevel snapshot 可选 `ScaryPotterRakeChargesInitial/ScaryPotterRakeCharges/ScaryPotterRakeCount` 并参与 replay校验。R146 RAKE=1 实测 2702 放置、持久化1→0、全流程继续过。
- **hover highlight**：`LevelRuntime.UpdateScaryPotterHover` + 每行 additive 层（alpha196/255）画同 cel；R146 直接调用断言 live pot cell→id、board ex→−1。
- **usable fade alpha**：`RuntimeSeedPacketRenderer.Draw/DrawCore` 可选 alpha；`DrawUsableSeedPackets` 传 FadeTicks/15（Coin::GetColor/UpdateFade 线性255→0）；R146 图仍证 hand/placement。
- **Plantern**：见 §2 表；4-5 adventure 不可达，因此未实现 mTransparentCounter 绘制（如未来数据加来源则仍需补）。
- **AdventureFinished replay 30-wave**：`src/Simulation/WaveReplayRules.cs`；Core tests 首通20-wave generator 与 shipped budgets 逐字段一致；replay flags[9,19,29]、wave9/19/29 数值（base 4/8/12、afterFlag5/11/21、final missing CONE2→spend19）等；R146 finished profile：WaveZombiePlan30、stage0 pots==replay oracle、≠首通布局、仍 Battle@9050 15 pots。只支持 introduced=−1 的4-5，其它关 replay 未建模。

## 5. 测试与验证（Round6 实跑；完整命令与输出在 work/ 日志）

| 项 | 结果 |
|---|---|
| dotnet build PVZGodotZP.csproj | 0 error |
| Core 全量 `dotnet test ...` | **1828 passed / 0 failed**（本任务 tests：VasebreakerR141Tests 12 + ScaryPotterRakeRulesR141Tests 8 =20；既有 golden/save tests 通过） |
| Godot `--headless -- --validate-data` | **exit0**：`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` |
| CoordinateGate.ps1 | **PASS**（187 files scanned） |
| LevelIdGate.ps1 | **PASS**（168 files scanned） |
| R146VasebreakerProbe @800x600 / @1280x720 | 本轮重跑均 **50 pass / 0 fail exit0** |
| R161RakeProbe @800x600 | **pass=33 fail=0 exit0**；截图在 `work/r161-rake/`、日志 `work/r161-rake.log` |

## 6. 未证 / 限制（如实）

- **独立复核**：本轮修复为作者自审；`INDEPENDENT_REVIEW2_DATA_R141.md` 的 4-5 RAKE FAIL 结论需要 lead 重新复核后才能改为 PASS。
- 本轮按 lead 要求只复跑 Core/validate/gates/R146双窗/R161；R143/R145 与 1-1 selftest 是上一轮结果（本轮未改非 ScaryPotter 逻辑，未重跑）。
- 1.0.0.1051 直接反编译/视频帧测未做：RAKE 时间线基于 PvZ-Portable 源公式 + EN 1.0.0.1051 解包 Rake.json（fps20/frames8/track frames0..7）+ Core 精确 float 模拟 + 真窗 R161；不是实机逐帧录像比对。1.0.0.1051 与 Portable 若有差异只能以后续[O]核对补。
- RAKE 未做：Rake.reanim 的 attachment flag 语义（mIsAttachment=true 没有外部附着目标；DrawGridItem 内联 draw 已覆盖显示）、rare edges（被铲/被吃）；RakeFindZombie 的 `IsBobsledTeamWithSled` 在4-5无 bobsled可命中，没单独造快照字段（SledRiding已被EffectedByDamage拒）。4-5 所有僵尸 body height基本不影响 GetRectOverlap（Y不参与），未新增vertical field。
- SPLIT_PEA 本体/卡槽/图鉴未实现（仅 metadata）。
- 30-wave replay 仅4-5，其它关和 replay 的 save/resume 不建模。
- 1-1 selftest 和部分整体 E2E 由 lead/其它席位的独立探针覆盖；本任务自审未重跑完整1-1（如最终验证无，就保持为未在本轮重跑）。
- assets_local 的 Rake.json/3贴图是本地未跟踪资源；如果打包环境只取 git 跟踪文件，需要 lead 同步这些文件（来自 research）。
