# v1.0.14 僵王关卡全量还原（5-10 / Zomboss / 1051）

范围：5-10 首次冒险/重玩的 CutScene、Dave、street preview、PlayBossEnter、ReadySetPlant、Boss 状态机/演出/音效/粒子/HUD/奖励时机。权威源码：D:/all/项目/DSH工作区/r165-survival/orig1051（Zombie.cpp / CutScene.cpp / Challenge.cpp / LawnApp.cpp / TodFoley.h）。独立审计证据 docs/evidence/v1.0.14/boss-audit/。未 commit。

## 一、对应用户 10 条问题

1) **Dave 被蹦极抓走**：CutScene::AdvanceCrazyDaveDialog 1602-1615：最后句 CrazyDaveLeave 同帧覆盖 PlayReanim(anim_grab, ONCE_AND_HOLD, 0,18fps)、FadeOut(50)、PlaySample(SOUND_BUNGEE_SCREAM)；anim_grab 是 CrazyDave 同一 reanim 的 154-209 帧(56f)，含僵尸手脚。增加 Dave _daveBossGrab：最后句同帧 anim_grab@18、StopMusicNow(0.5s)、PlaySfx(bungee_scream.ogg)；312 tick 后 DavePhase Off。截图 v114_grab_080/140/190/230。修复 Dave PLAY_ONCE 游标 = elapsed*(F-1)/F（140t 局部24.75）。
2) **5-10 预览**：1051 PlaceStreetZombies 485-492 final boss mPlacedZombies 后直接 return。LevelRuntime ctor 在 IsBossLevelActive 时不建/不spawn StreetPreview、不消耗 preview RNG；旧 5-10 intro.streetZombies 的 Z_01/capacity1 不再生效。探针 PreviewHandles=0/StreetSlots=0。
3) **进场音效**：1051 UpdateBoss 10224-10232 intro只由 anim_enter ShouldTriggerTimedEvent(.24/.79) 触发 FOLEY_THUMP+mBoard->ShakeBoard(1,4)。增加 BattlePhaseActive 门/TickBossIntro：Intro/LawnLay/Ready 仅推进 anim_enter；80t/264t 两次 Cue(thump)+ScreenShake(1,4,8)。
4) **进场位置/姿态**：原来 boss 13050 spawn 后 14650(1.6s)就Idle，anim_enter 333t 未播完就切姿态/攻击；原版保持 ENTER 到 18880。现在 Intro 不切状态/不递减冷却/不切动画；40f@12 全播后 hold 末帧到战首；18880 后首个 Battle tick 才 Enter→BossPlayIdle(anim_idle@6fps, phaseCounter Rand100..200)。root world(15,-8)全程一致。截图 enter80/264、ready、battle_enter。
5) **开局不能砸车/蹦极**：初始 StompCounter/BungeeCounter 按1051 Zombie.cpp145-147 改 -1（原R163=0），仅 Summon500/Head5000；Intro 不动冷却。满血首击必须是 Spawning summon（实测战+559t），hydraulic_short；不是 RV/Bungee。SpawnContact 改 actor.AgeTicks（含intro）而非 Host.Tick：<3500 Z_01、<8000 Z_02、<12500 Z_03、之后按 gBossZombieList 12项(row0排除Garg)。
6) **Boss 音效**：补齐 RVAttack/BungeeAttack/HeadAttack/HeadEnter/SpawnAttack/StompAttack hydraulic_short；BungeeAttack bungee_scream；HeadEnter .55 hydraulic；HeadSpit .37 boss_boulder_attack、.42 hydraulic_short；RVLanding PlaySample RVthrow；HeadLeave .48/.80 thump；death bossexplosion sample+gargantuadeath+13×boss_explosion_small+.93 explosion_small/thump；1/10血 boss_explosion_small；每次有效hit shield_hit（ActorInstance.PendingBossShieldHitCues，不计 DoesntCauseFlash）；删掉错误 boing。新增5个ogg+4个Foley行。
7) **Boss 动画**：除R164 body/driver/ball、四层part外，本轮发现 State=Defeated 后 PhaseTicks 不再++ 导致 anim_death 永远卡 frame0；补完整 TickBossDeath，driver anim_death→anim_flag@30→anim_flag_loop@17 tick驱动；补10张 damage1/2 图并注册到正确part layer；intro anim_enter 全播；所有动作/head_leave/RV/Spit tick按1051。
8) **ReadySetPlant**：1051 CutScene AnimateBoard1329-1337 在17050同tick AddReanimation+PlaySample(SOUND_READYSETPLANT)；旧逻辑17060晚1tick。EnterReadyOrBattle 在切Phase=ReadySetPlant 的同tick PlayReadyCueOnce；探针 READY_ENTER CueLog 已有 sfx:readysetplant.ogg。17050+0/400/1100/1500真实截图为准备→开始→植物原版帧；otherZombies=0、boss仍ENTER。
9) **预览→战斗衔接**：空preview+Intro门+计数器修复后，Ready无bungee/靶纸，Boss保持ENTER末帧，18880转Battle后GoIdle原版idle；16500播Brainiac前 StopMusicNow(0) 清pending 1.5s旧Dave尾并硬停，不再重叠；Ready cue同tick。截图 ready_enter/1100/1500、battle_enter、battle_plus300。
10) **彻底对照1051**：主要机制/演出/粒子/音效已按源落实；追加收口的 1tick 首战顺序、Boss头部烟雾、火/冰球尾焰见第五节。

## 二、本轮新增关键实现

- IActorHost/ActorContext/ActorSceneBridge：BattlePhaseActive、PlaySampleSfx、BossDeathStarted。
- BossComponent：初始-1/-1、intro/death/spit flags；Tick 先判 StateDefeated→TickBossDeath，!BattlePhaseActive→TickBossIntro，战首Enter→GoIdle；各动作cues、SpawnContact Age/list、HeadLeave events；TickBossDeath 107f@18fps：60/72/90/113/119/155/179/238/250/298/345/363/423 t 每处 2×NextFloatRange(600..750,50..300)+ReportParticle boss_explosion + boss_explosion_small；.93 Shake(1,2)+explosion_small+thump；.99 driver flag；595t 才 Host.BossDefeated→奖励。BeginDeathRetract ReportParticle(boss_explosion,700,150,400000)+bossexplosion.ogg+gargantuadeath+EnsureBossDeathStarted；BossDeathStarted 在 retract 起点 wipe其他僵尸/第二Boss及球+music fade2s（1051 BossDie）。UpdateDamageState 1/10 threshold ReportParticle(770,260)+cue；shield_hit队列。
- ActorInstance：PendingBossShieldHitCues（ApplyDamage boss branch，非DoesntCauseFlash命中排队）。
- FoleyCueTable：boss_explosion_small(45,pitch2 explosion.ogg)、hydraulic_short(89,pitch3)、hydraulic(90)、boss_boulder_attack(93)（1051 TodFoley.h ids/PvzpFoley rows）。
- LevelRuntime.R165BossIntro：16500 StopMusicNow(0) 后 PlayLevelMusic；Advance：PlayReadyCueOnce 同tick；Boss：OnBossDeathStarted；Dave：_daveBossGrab/BeginBossDaveGrab/non-loop cursor；LevelRuntime.cs final boss跳过street preview；LevelAudioBridge.StopMusicNow。
- PlantZombieActors.Boss：driver death/flag tick、explicit frozen early return（AutoAdvance=false Speed0 保留clip）、damage1/2图应用、SpitEffectSerial→Boss_jaw.Origin+(100,50) spawn粒子、frozen路径also SyncBossDamageImages。
- src/Data/GameData/particles.json：新增原版导出 BossExplosion(5 emitters)、zombie_boss_fireball(2)、zombie_boss_iceball(同构复制+image覆盖)；images IMAGE_BOSSEXPLOSION1..3(1x1)、ZOMBIE_BOSS_FIREBALL_PARTICLES(4x1)、ICEBALL_PARTICLES(4x1)。
- assets_local/generated/startup_slice 新增（gitignore，必须保留）：images/particles/BossExplosion1..3.png、Zombie_boss_fireball_particles.png、Zombie_boss_iceball_particles.png；sounds/bossboulderattack.ogg、bossexplosion.ogg、hydraulic_short.ogg、hydraulic.ogg、RVthrow.ogg；reanim/textures/reanim/Zombie_boss_{head,jaw,outerarm_hand,outerarm_thumb}_damage{1,2}.png、foot_damage{1,2}.png(10张)。R164 upperbody_/neck_ alpha mask、blue glow仍必需。

## 三、真窗时间线（自动点击Dave对话；100Hz手动Step；800x600）

- IntroEnd12500 LawnEnd17050 BossEnter13050 ReadyStart17050 BattleStart18880 IntroMusic16500。
- Dave grab tick2750: phaseLeaving/anim_grab/Cue sfx:bungee_scream.ogg/music stop fade0.50s；Off tick5870(+312)。
- Boss spawn13050 state78 anim_enter；enter80t/264t两thump+shake；到18880前state78、Summon500 Head5000 Stomp-1 Bungee-1、无火球/RV/bungee/压植物；Ready时otherZombies0。
- 16500 audio硬停旧theme→start brainiac（无1.5s旧尾日志）。
- 17050 Ready banner+cue同tick；Boss state78 anim_enter，其他zombie0；+400/1100/1500截图。
- 18880→1889 首次Battle update state79 anim_idle；全血首击战+559t state80 Spawning，cue hydraulic_short，SummonCounter→550（无RV/bungee）。
- 死亡：HeadIdleAfter HP1→retract188t→StateDefeated anim_death phase0（奖励未发）；death ticks 13爆炸+small cue；553t .93 shake/explosion/thump（第14个small）；589t driver anim_flag；636t anim_flag_loop；595t才 BossDefeatedFlag=true；bodyT 0→1不冻结。截 retract_start/anim0/120/300/600/640，600中可见原版BossExplosion烟团与奖励开始掉落。
- HeadSpit .37 SpitEffectSerial→Boss_jaw.Origin+(100,50) spawn；tick125刚spawn drawn0/updates1，tick132 drawn6/updates8，截图 v114_spit_effect_132.png 口部火苗可见；系统 catalog 加载无warning。

## 四、验证结果（当前主树）

- dotnet build PVZGodotZP.sln -c Debug --no-restore：0 errors。
- **V114BossProbe(真窗)**：28 pass / 0 fail，exit0，无SCRIPT ERROR/missing sfx/ACTOR particle warning；覆盖 preview空、timeline、intro thumps、Ready cue同tick、grab、首战idle、首击summon、damage1/2 images、1/10 cue、RV/Bungee/HeadEnter/HeadSpit/HeadLeave sounds/timing、jaw fire particle、death retract188/flag589/loop636/award595/14 small cues/explosion nodes。日志 work/v114_boss_intro_console.log、work/v114_boss/out/v114_boss_probe.log。
- **V114RegressProbe**（R164机制回归，adapter）：89 pass / 0 fail。
- **R163MowerProbe(headless)**：53 pass / 0 fail（work/v114_boss_mower_console.log）。
- 独立审计 v114-boss-audit 在较早快照已亲验第一轮（Preview0、Ready17050 state78、1889 idle、2475 hydraulic_short/Spawning、Dave Off5870、cues正确）；本轮death/粒子/音乐/cue已通知按同探针复跑。

## 五、追加三项收口（lead 复审要求，全部已真窗验证）

### ① 18880 切换首战不再晚 1 tick
- 原问题：Step 先 Bridge.Tick(Tick)（仍 Ready、BattlePhaseActive=false），之后 switch 才 StartBattle→UpdateBattle；Boss 首次 Active tick 在 1889，晚 10ms。
- 修法（LevelRuntime.Advance.cs）：当 Phase==ReadySetPlant && _battleUpdateOnTransitionTick && TimelineTick+10 >= _battleStartTick，跳过切换前的 Bridge.Tick/RefreshHighGround/CleanupLadders/AdvanceMowers；Ready 分支 TimelineTick+=10、StartBattle()切 Phase=Battle 后，在同一 18880 tick 补一次且仅一次 Bridge.Tick+Refresh+Cleanup+AdvanceMowers；原 post block 照旧 BattleTick++/UpdateBattle。无双重 actor tick、无重复 BattleTick。
- 真窗：V114BossProbe 在时间线到18880当步结束后 **bossState=79, phaseTicks=0, clip=anim_idle, pos=700,210**（此前78/583/anim_enter）；SummonCounter在首战tick已开始递减；首击在战+558步左右且仍是Spawning/hydraulic_short。V114Regress 起点战斗路径也仍89/0。

### ② ApplyBossSmokeParticles（ZAMBONI_SMOKE attached to Boss_head）
- 1051：Zombie.cpp TakeBodyDamage idx2(7891) / <10%血(7899)、UpdateBoss HeadEnter .37若idx2(10392) → ApplyBossSmokeParticles(true)；HeadLeave loop完成(10466) → false。
- BossComponent 新增 BossSmokeEnabled：DamageVisualIndex由非2→2置true（合成回血<2只测试清false）；1/10 threshold置true；HeadEnter .37且idx2置true；HeadLeave完成（normal与death retract）false。
- Presentation SyncBossSmokeParticles：经 SpawnActorParticle("zamboni_smoke",…,400000) 建最多3个独立 ParticleEffectNode；Boss_head track通过 body.GetTrackPointLocal 给世界锚点，偏移严格 (120,30)、(205,58)、health<10%加第三 (193,27)；每帧以锚点delta Translate 跟随（Z_13原机制）；Visible = body.IsTrackVisibleNow("Boss_head") 实现 DontDrawIfParentHidden；不污染共享RNG；Reset释放 QueueFree。
- 真窗探针：DMG_THRESHOLD 时 BossSmokeEnabled=True，pvz_particle_effect 组内 boss_smoke nodes=3（idx2触发2个，<10%触发第3），无 ACTOR particle / PARTICLE texture warning。

### ③ UpdateBossFireball 随机 trail 粒子
- 1051 10179-10200：仅 anim_role 成为 LOOP（age>=102）后每tick Rand(10)；==0 → X=fireX+100+RandRangeFloat(0,20)，Y=GetBoardPosYBasedOnRow(X-40,row)+90+RandRangeFloat(-50,0)，z=MakeRenderOrder(GRAVE_STONE,row,6)→port RowBandZ.At(row, GraveOffset+6)，fire → PARTICLE_FIREBALL_TRAIL / ice → PARTICLE_ICEBALL_TRAIL。
- 已以共享 context.Rng.NextBelow(10)→NextFloatRange(20)→NextFloatRange(50) 的原始顺序实现（影响后续Boss随机流也与源同序）；context.ReportParticle("fireball_trail"/"iceball_trail",…) 生成 tick同步粒子。
- particles.json 追加原版导出 Fireball_Trail(2 emitters: ground 4f + additive flag256)、Iceball_Trail(1 emitter ground 4f)；images IMAGE_ZOMBIE_BOSS_FIREBALL_GROUNDPARTICLES 4x1、ZOMBIE_BOSS_FIREBALL_ADDITIVEPARTICLE 1x1、ZOMBIE_BOSS_ICEBALL_GROUNDPARTICLES 4x1；startup_slice/images/particles 复制对应3张 PNG（原始 en/particles）。
- 真窗：HeadSpit后 SPIT_TRAIL nodes=12, catalog=True ice=True；截图 v114_spit_trail_end.png；无particle warning；V114Regress 89/0 证明原R164火/冰球轨迹/core不变。

### 最终验证（当前主树）
- V114BossProbe(真窗)：**28 pass / 0 fail**，exit0。
- V114RegressProbe：**89 pass / 0 fail**。
- R163MowerProbe：**53 pass / 0 fail**。
- dotnet build：0 errors；无SCRIPT ERROR/missing sfx/ACTOR particle system/PARTICLE texture警告；git diff --check clean。
- 主报告内先前列出的 smoke/trail/1tick 三项均已关闭；无已知未完成项。

### 独立审计 after3 最终复跑（已回报全部 PASS）
- 快照=最终主树 diff sha256 3861c566…。自然5-10探针：预览0；Dave grab→+312t Off+bungee_scream；intro13050 state78至18870不动，thump13850/15690；Ready cue t=17050同tick；18880 BATTLE_ENTER state79 phaseTicks0 sum499 head4999；2474 first hydraulic_short→state80 anim_spawn_4（战+586t）；CueLog 8条。
- V114BossProbe after3 28/0 exit0 17.1s。
- 独立stage2-4：Death retract188t→Defeated anim_death；driver anim_flag589/loop636；small14；boss_explosion max nodes10；BossDefeatedFlag首次true deathTick595→chime×3+spawn_sun；Spit火boulder@124 fireNodes1 334t trail14；冰row4 140t iceNodes1 359t trail12；Smoke idx2 nodes2、hp3999 nodes3、HeadLeave完 nodes0 enFalse；IceTrap HeadEnter phase200 visTrue autoTrue speed1.059→trap visTrue autoFalse speed0 phaseTicks hold→clear autoTrue speed1.059 phaseTicks+1。审计清单无剩余未通过项；其README §8c–§9与184文件证据 docs/evidence/v1.0.14/boss-audit/。
