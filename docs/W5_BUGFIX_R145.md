# W5 Bugfix R145 — 泳池阴影复核 / Intro10全量角色 / 商店音乐预热 / Squash落水音 / 子弹全局z / 紫卡清晰度核查 / Pogo预览 / BigSun初始阳光

> 未commit。证据目录 `work/w5-research/r145-bugfix/`。本轮生产改动集中在：Intro10数据+验证、商店预热/音频、Squash采样音量、全局植物子弹层、Pogo预览源时钟、BigSun选卡显示。紫卡清晰度实测无代码变更（见第6项），紫卡植物本体仍按 lead 说明为 dataOnly，未在本轮声称已实现。

## 1) 泳池小推车阴影R145复核 — 实测已对齐；未再改代码

- R144最终代码：pool分支直接 `Rect2(MowerX-24, MowerY-Altitude+39, 86,36)`。核查源 `PvzpDrawImageCelCenterScaledF` 710-724 在 scale1走 `Graphics::DrawImageF(Image*,x,y,srcRect)`；`Graphics.cpp` 429-446 只把 `mTransX/mTransY` 各加一次，没有额外cel中心；`LawnMower::Draw`295-301 POOL公式 -24/+39。
- 真实窗口 `R145MowerPoolProbe`：真实3-1、真实POOL_CLEANER拥有、真实LevelScene；仅用测试反射把该测试的MowerX从-21平移到229让整只池车完整入镜（Y273/alt0等正式绘制不变）。在移动前截基线，移动后截 `mower/pool_cleaner_idle_full.png`，逐像素diff。
- 实测（截图坐标，MowerX=229）：车体/轮组带 y315..346 的不透明变化 bbox x=219..278，中心 **248.5**；整只轮廓含右上喇叭/吸管 x=219..283 中心251。`plantshadow.png` 86×36 alpha bbox=12..75 / 4..31 → top-left205+12..205+75 = x217..280，中心 **248.5**；alpha质心43.5→248.5。`plantshadow2.png` 同样中心248.5。即阴影精确位于轮组/车身承重footprint居中，对应源原意。
- 整只轮廓中心比阴影中心右2.5px，来自喇叭向右伸出；这是源原版的可解释视觉偏左。改成按整轮廓中心会违背源公式 -24/+39。未动 pool/land/roof代码。看 `mower/pool_cleaner_center_overlay.png`：红线x248.5穿轮组footprint中心、阴影alpha中心同线；`pool_cleaner_baseline.png`、`pool_cleaner_idle_full.png`、`mower.log`。

## 2) 1-0 Intro10补齐全量 28植物/16僵尸 — 已实现

- `src/Data/Intro/1-0.json` 依原版 `CutScene::LoadIntroBoard` 1771-1819 的**调用顺序**写全：28植物（P_19 THREEPEATER×4? 具体28条，P_17 LILYPAD、P_01 PEASHOOTER、P_02 SUNFLOWER、P_23 TORCHWOOD、P_22 SPIKEWEED）；16僵尸（Z_01 NORMAL、Z_08 FOOTBALL、Z_02 TRAFFIC_CONE、Z_03 PAIL、Z_12 SNORKEL、Z_23 CATAPULT）。具体坐标/行全部原表不变（含同格 LilyPad 下层 + 上层植物顺序）；deferred两个数组清空，source.implementedActors列举实际12个actor类型，fidelity=full-native；notes更新。
- `Intro10Data`：新增 native→actorId 映射（6植物/6僵尸）；校验全部类型/count28/16、deferred=0、坐标合法；允许同格1片LILY_PAD+1个非Lily上层，仍拒绝重复非Lily/重复lily；validate source actors一致。
- `Intro10Scene`：原有SpawnPrelude通用路径现在真实spawn全部44对象（28+16），每个AIActive、非preview、HideTracks空；LoadIntroBoard仍在10ms、先100次预Update（boardTicks100），之后时间线/pan/fade/end不变。Selftest更新为全量顺序/坐标/类型/数量、动态shots/hits等（不再固定旧子集）。
- 真窗 `Intro10Scene --selftest`：exit0 **passes=32 failures=0**；log `intro_selftest_final.log`：`prelude spawned plants=28/28 zombies=16/16 ... handles=44`，preUpdate ticks100 actors44 plantsAlive28 zombiesAlive16 shots3；t5900 boardTicks690 actors44 plantsAlive28 zombiesAlive14 shots84 hits72 panX99.7；t11890 boardTicks1289 actors40 plantsAlive28 zombiesAlive12 shots166 hits154 panX-100；t13890完成1488 Board::Update交接。

## 3) 商店首次OpenChooserStore纹理加载阻塞导致第一音缺失 — 已做预热+music-before-AddChild

- 根因：`OpenChooserStore` 先 AddChild(StoreScreenOverlay) → _Ready 同步 LoadFonts/Strings/Textures/Sounds/PacketRenderer（大图HD加载/Create、OGG加载、RuntimeSeedPacketRenderer构造）→ 才 `_audio.PlayStoreMusic()`。尝试 `AddChild` 的阻塞约712ms+构造，音乐启动被固定推迟到切图之后。
- `StoreScreenOverlay`新增幂等 `PrewarmVisuals()`（_catalog、语言、LoadFonts/Strings/Textures/Sounds/LoadPacketRenderer，`_visualsWarmed`标志）；`_Ready`已预热时不再重复加载，只建树/状态/backdrop/Dave。
- `OpenChooserStore`：构造 overlay→注册Closed→**在旧chooser仍显示时 overlay.PrewarmVisuals()**→`_audio.PlayStoreMusic()`→`AddChild(overlay)`（音乐先注册，AddChild轻量）→记录overlay。真实log：`LEVEL chooser STORE audio_sync prewarmMs=712 musicBeforeAddChild=true musicCallMs=51 addChildMs=92`；`[AUDIO] store music start track=crazy_dave previous='chooseyourseeds' ... loopOffset0`；后续真实关闭/购买/返回仍通过R142探针的大部分测试（包括shared music切换/关闭恢复）。
- 真窗 `R142ChooserStoreProbe`800/en 本次 **36 pass /1 fail**：唯一fail是既有探针在第三次选择WALL_NUT后点Start触发游戏真实LilyPad警告对话框（`phase Chooser->Chooser selection=[]`），非商店/音乐断言；该探针商店打开、音频切换、关闭恢复、购买更新、第三次选卡等均PASS。未将此旧警告交互纳入R145音频修改范围。
- 说明：预热发生在用户点击处理内、旧chooser还可见时，首音不再被AddChild贴图加载吞掉；prewarm仍约712ms点击等待，若还需“点击零阻塞”可进一步提前到chooser进交互后后台预热（本轮未做）。

## 4) Squash跳进泳池落水音 — 修正0dB直达sample并真窗CueLog验证

- 源 `Plant::UpdateSquash`1554-1559水落地：AddReanimation(REANIM_SPLASH)→`PlayFoley(FOLEY_SPLAT)`→`PlaySample(SOUND_ZOMBIESPLASH)`→Die。Port组件已按同序发 `squash_hmm`(look)→`splat`(foley splat)→`zombiesplash`(non-Foley sample)，不是漏cue。
- 根因：`AudioDirector` non-Foley `zombiesplash` cue定义为 `zombiesplash.ogg` 但 **-4dB**；源 `SexyAppBase::PlaySample`→`SoundInstance::Play(false,true)`无额外衰减，同plantern/boing/blover/balloon_pop为default0dB；所以听感上被splat压住/像没播。改为 **0dB**（资源仍是原sounds/zombiesplash.ogg）；同时加只读诊断 LastNonFoleyCue/File/VolumeDb/Started。
- 真窗 `R116World3SquashProbe` 水落地日志（`squash2.log`）：`R145 SQUASH WATERLOG cues=[squash_hmm,splat,zombiesplash] nonFoleyCue=zombiesplash file=zombiesplash.ogg vol=0.0dB started=True`，新增目标 Check PASS。原探针总体 pass=78 fail=7，7条是R116旧z/旧“3-3 pending”历史断言（如旧z21粒子节点名、旧P18仅implemented等），非本轮音频；目标水落地Check通过。
- Core `World3SquashR116Tests`等仍全绿（见Core汇总）。只改音色音量/诊断，不改伤害/时序/粒子。

## 5) 植物子弹跨行被下面植物遮挡 — 全战斗子弹改全局 above-all-plants层

- 根因：`LevelProjectileLayer.EnableRowLayers` 每行子层 Z=RowBandZ.Projectile(row)=row*100+50；row0 Star=rel50/eff55，在row1..5植物(100..500)/僵尸之上之下交错时被下面一行植物盖住。
- `ProjectileRowLayerRules`新增 `GlobalPlantProjectileZ = PlantHealthLayerOffset+(RowCount-1)*Stride-1 = 579`；`RowLayerZ(row)`不再按row返回旧50+100r，统一返回579；子层相对旧controller44的Z均535 → actual `5+44+535=584`。`FireReanimZ(row)`也沿用RowLayerZ，所以激光/火豌豆（REANIM_FIRE_PEA）、投手lobbed、Star/Peas/Snow/Puff/Spike在共享主层同一规则；`ProjectileRowLayerRules.Draws`按原Row过滤不变（Row是碰撞/伤害归属，不改伤害）。
- 实际真窗 `R145ProjectileLayerProbe`（真实3-1 Battle）读 `_projectileLayer`：6个 RowFilter0..5 child `ZIndex=[535x6]`, controller44, parent EntityRoot5 → effective `[584x6]`；`maxPlantRel=500`(plant row5, eff505) / `bulletRel579(eff584)` / highestEffect row5 rel585 eff590 / CursorPreview591 / Hud595。**初次交付时只低于最高行plant health580；后续follow-up已把全部health层抬到全局583/584，见5b最新真窗结果和`healthlift/`。** 初版截图 `projectile/projectile_layer_ready.png`。
- 保持不变：`RowBandZ.Projectile(row)`旧slot仍用于hit/chew等row-local效果，未全改；r134 hit effects/粒子层低于新的全局子弹；row5最高fwoosh/火impact(585)仍高于子弹；HUD/preview/Fog不变；伤害/RNG不改。
- 初版限制已在R145 follow-up解决：当时低行health(80..480)在弹道之下；follow-up将**所有**植物/zombie health层迁到全局顶部带，全部植物弹道 < 全部植物血量 < 顶部UI。详见下节5b（已覆盖本条旧限制）。Core原projectile行层测试已按新全局规则更新，并新增 `AllProjectileKindsShareTheGlobalPlantTier_row0StarAboveRow5Plant`（row0Star与row5同z、Row/Damage20保持）。

## 5b) R145 follow-up（commit7074847之后）：全部行health抬到全局弹道之上 — 已修，未commit

- 用户要求落实“植物子弹 < 全部植物血量”，不再只保最高行。`RowBandZ`新增 `GlobalPlantHealthOffset=83` / `GlobalZombieHealthOffset=84`（top row stride → rel **583/584**, 加 EntityRoot5 → eff **588/589**）；canonical `RowBandZ.PlantHealth(row)`/`ZombieHealth(row)`与`HealthOverlayRules.PlantHealthLayerZ(row)`/`ZombieHealthLayerZ(row)`都返回全局kind band（全部row相同kind z）。
- 实际场景不新建/删除node、不改健康文字/逻辑/可见开关、不改ActorSceneBridge与标签坐标；只z改由规则返回。植物health eff588、zombiehealth eff589：**所有植物弹道584 < 全部6个plantHP节点588 < 全部6个zombieHP节点589 < top-row fwoosh/fire impact590 < CursorPreview/TopParticle591 < Fog593/AboveFog594 < Hud/TopUi595**。同kind多row共享z，tree row顺序处理罕见跨行标签重叠；不同kind严格错开1。伤害/弹道Row/RNG不改。
- `HealthOverlayRules`新增 `AboveAllPlantProjectiles(row)`、`BelowTopEffectsAndHud(row)`；旧`BelowNextRowGroundAndCore`仅保留函数并用于断言旧row-local契约已废止（更低行返回false）。Core健康层测试更新为全局band并逐row断言所有植物/僵尸/旧effect/mower/dust < 两端health、所有plant/zombie health > 全局弹道、<590/591/595；其它dancer测试对应最高effect仅row5仍高于health。
- 真窗补测：`R145ProjectileLayerProbe`最新 `healthlift.log`（真实3-1 Battle）：projectile six layers eff=[584,584,584,584,584,584]；**实际6个 `HealthOverlayPlantLayer_0..5` rel=[583×6] eff=[588×6]；实际6个 `HealthOverlayZombieLayer_0..5` rel=[584×6] eff=[589×6]**；PASS **1/0**；截图`healthlift/projectile_layer_ready.png`。
- Core follow-up：**2029/0**；LevelScene默认设置selftest **239/0**（`selftest_healthlift.log`）。未commit。

## 6) 紫卡/Imitater卡包清晰度核查 — 实测全部同绿卡HD50 mip；无代码改动；仅卡面，不是植物实现

- 数据：plants.json `packetBackgroundCel`：GATLING_PEA/TWIN_SUNFLOWER/GLOOM_SHROOM/CATTAIL/WINTER_MELON/GOLD_MAGNET/SPIKEROCK/COB_CANNON=1；IMITATER=0；PEASHOOTER/SUNFLOWER=2。全部走RuntimeSeedPacketRenderer的PacketBackgroundForScale(scale,cel)。
- R144已实现cel1/cel0各缓存完整HD变体 `_backgroundVariantMips`：真窗诊断 `R145S HDMIP variantCel=1 widths=[3,6,12,25,50,100]`、`variantCel=0 widths=[3,6,12,25,50,100]`；真实chooser scale1时 `PacketBackgroundForScale(1,2)=50x70`、`(1,1)=50x70`、`(1,0)=50x70`；half(0.5)=25x35。即紫/Imitater与绿卡实际取同一50×70 HD mip，非低清seeds fallback（LastBackgroundSource仍larger-mip）。
- 截图：`purplediag/800x600_chooser.png`（真实2-1 chooser含8紫+Imitater）；`green_vs_purple_equal_zoom.png`（普通SUNFLOWER与紫TWIN_SUNFLOWER同尺寸最近邻放大对照：二者边缘/像素颗粒同阶；紫底原本是柔和渐变云纹，非低清拉伸）；前R144 `purple800/800x600_battle_seedbank.png`、`purple1280/1280x720_chooser.png`。`purplediag/run.log`有HDMIP实测。
- 结论：未见“只绿卡HD、紫卡低清”的实现问题；TwinSunflower卡面图符与其他卡同为原reanim缓存1×像素风，玩家主观“糊”可能来自紫底柔和云纹与原版色板；本轮没有改动颜色/锐化以伪造。重要：按lead补充，P_41..P49九个植物本体仍dataOnly，本轮未实际制作其种植/动画/阴影，不在本项声称已实现。

## 7) Pogo僵尸选卡预览不动 — 已按源off-board Update补动态

- 根因：`ActorSimulation.StepPreviewClock`只TickPreview了Bungee；Pogo的`PogoComponent.Tick`对IsPreview直接return，所以选卡阶段Pogo的StateTimer/Altitude不更新；画面上只在`ApplyPogoVisual`播anim_pogo并`SeekNormalized(1.0)+AutoAdvance=false`锁死最后一帧（Initialize源确实mAnimTime=1.0，但源off-board Zombie::Update仍doUpdate=true→decrement phaseCounter→UpdateZombiePogo→Animate）。
- 修复（仅预览分支）：`PogoComponent.TickPreview`：每100Hz `StateTimer--`；`BounceAltitude(StateTimer, DefaultHeight40, spec)`写Altitude（min9..max49）；pc==7设`PogoAnimationResetPending`并把`PogoPreviewAnimationTicks=1`（同tick Animate一次）；pc==0无植物分支回State20/Speed0.45/StateTimer80。不移动X、不发Foley/不给RNG、不改战斗PogoComponent.Tick。`StepPreviewClock`增加调用Pogo TickPreview。
- `ActorInstance.PogoPreviewAnimationTicks`(-1=Initialize held last)；`ApplyPogoVisual`预览分支：保留PlayBody(anim_pogo,PLAY_ONCE_AND_HOLD,40fps)，不AutoAdvance；等待pc7 reset时重Play，之后确定性tick cursor `ticks*40*0.01*(frames-1)/frames`，封顶最后帧。战斗/非预览仍走原逻辑。
- 真窗 `R145PogoPreviewProbe`真实4-9选卡（preview actors12含Z_19一个）：`t0 tmr25 alt43.4 cur11.00 ticks-1`→`t20 tmr5 alt18.4 cur1.09 ticks3`→`t40 tmr65 alt33.4 cur8.36 ticks23`→`t60 tmr45 alt48.4 cur10 ticks43`→t80递归...；**minAlt9 maxAlt49，anims=[anim_pogo]，minCur0.36 maxCur11.00，AutoAdvance=False**；3/3 PASS exit0。截图 `pogo/chooser_pogo_preview.png`，log `pogo.log`。

## 8) BigSun大阳光模式选卡显示100应为50 — 已修

- 根因：LevelScene HUD bank太阳文本只有 `Phase==Battle ? _runtime.Sun : LevelRuntime.EffectiveSunValue(_plan.StartingSun)`；BigSun开启时把chooser的raw50变成100。实际`_battleSun=Plan.StartingSun`（raw50），生产sun才走EffectiveSunValue。
- 修：非Battle显示直接用裸 `_plan.StartingSun`（注释：BigSun只翻倍产生阳光，不翻初始钱包/显示）。Battle起始rt.Sun本来raw50；所有产生路径（自然sky sun/plant sun/coin/sun burst/actor event）保持原EffectiveSunValue不变。
- 真窗 `R145BigSunProbe`真实2-1 Level11：BigSun=True planSun50→chooser显示50（截图 `bigsun/chooser_big_sun_50.png`可读左上“50”）；Battle进入Sun=50 raw；EffectiveSunValue(25)=50,(15)=25,(50)=100仍翻倍；3/3 PASS exit0。**注意**：probe会把隔离配置写big_sun=true；之后selftest需用fresh APPDATA/恢复设置，否则会受BigSun影响（本轮`selftest_final_fresh.log`用fresh env passes239/0）。

## 验证汇总

| 项 | 结果 |
| --- | --- |
| build final | 0 errors |
| Core final | **2029/0**（新增1个R145全局弹道测试；原2028+1=2029） |
| LevelScene selftest | fresh settings **239/0**（默认配置；见BigSun note） |
| Intro10 selftest real window | **32/0**、44 actors、timeline t5900/t11890/t13890原样 |
| validate-data | exit0，cards50 crossIssues0 |
| R145MowerPoolProbe | exit0；基线/全图/overlay实测 center248.5==248.5；未改代码 |
| R145PogoPreviewProbe | **3/0** exit0 |
| R145BigSunProbe | **3/0** exit0 |
| R145ProjectileLayerProbe | **1/0** exit0；follow-up `healthlift.log` 实测 health nodes 588/589 > bullets584 PASS |
| R142HdSeedProbe --purple / HDMIP诊断 | 4/0、variant widths[3,6,12,25,50,100]、cel2/1/0 scale1均50x70 |
| R142ChooserStoreProbe | 36/1（唯一fail旧LilyPad警告交互；非音频断言） |
| R116World3SquashProbe | 78/7（7旧历史断言）；新增水落地cue/0dB Check PASS |
| scoped git diff --check | exit0 |

未commit/release。