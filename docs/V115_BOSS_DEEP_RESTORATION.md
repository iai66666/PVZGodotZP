# v1.0.15 僵王 A-G 深度还原报告

tree=tree-cad282ac4d2923ae。未 commit；工作树含本轮 src/Actors、src/Presentation/Actors 修改及 src/Dev 临时探针。证据：docs/evidence/v1.0.15/boss-main/（logs、screens、dev_probe_sources）；原版行号来自 D:/all/项目/DSH工作区/r165-survival/orig1051。

## 结论 / 用户 A-G

### A. Dave 被抓 312t → Off 与镜头左侧停留：原版就是 5870 Off，不是缺陷（本轮0改）
- 1051 CutScene.cpp 29-55：TimeEarlyDaveEnterEnd=2750、TimePanRightStart=1500、TimePanRightEnd=3500；837-843 mCrazyDaveTime=TimeEarlyDaveLeaveEnd-TimePanRightStart=2500，final boss +4000=6500。
- AnimateBoard 1091-1093：aTimePanRightStart=1500+6500=8000，aTimePanRightEnd=3500+6500=10000。AnimateBoard 1112-1114 在 mCutsceneTime=2750 调 CrazyDaveTalkIndex；对话期间 Update 1444-1449 aCutsceneTimeStop=true，1463-1469 不 ++。最后一次 AdvanceCrazyDaveDialog 1602-1615：CrazyDaveLeave() 同帧再 PlayReanim(anim_grab, ONCE_AND_HOLD, 0, 18)；CrazyDaveLeave 2598-2600 清 mCrazyDaveMessageIndex，下一 Update 时间恢复 +10。
- Reanimation.cpp 401-438：mAnimTime += .01*18/56，431-437 在 mAnimTime>=1 置 mLoopCount=1；第312 update = mCutsceneTime 2750+3120=5870。
- UpdateCrazyDave 调用条件 IsShowingCrazyDave 1396-1399 是 mCutsceneTime < TimePanRightEnd+mCrazyDaveTime =10000（含左侧停留期间）；2936-2939 在 LEAVING && mLoopCount>0 立即 CrazyDaveDie；2568-2580 ReanimationDie + state OFF。AnimateBoard pan 1132-1135 到8000才离左侧。因此原版5870 Off，5870..8000（2130t）画面仅左侧空场；要求“不能312t消失”与1051行为冲突，本轮未违背源。
- 真窗 CameraX（work/v115_final_wide.log 的 V115_CAMERA）：t5870 Off cam=-220 daveVisible=False；6000=-220；7000=-220；7990=-220；8000=-220；8500=-126.25；9990=379.955；11000=380；12000=98.518；12500=0。截图 v115_dave_off_5870.png（Off时仍左置）、v115_camera_left_7990.png（Off后2190t仍左侧）。v114_grab_080/140/190/230 为抓走原版帧。原版 exe 本环境不可用，无法拍原版同时段静帧；上述为1051行号+真窗量化。

### B. ReadySetPlant 时的 Boss 音乐：原版就是16500起播 Brainiac，17050 Ready仍播（本轮0改）
- CutScene.cpp 1321-1324：final boss && mCutsceneTime==aTimeSeedBankOnStart 时 StartGameMusic()。aTimeSeedBankOnStart=TimeSeedBankOnStart4000+aTimePrepareEnd6000+mCrazyDaveTime6500=16500（aTimePrepareEnd=1182-1184）。Music.cpp 691-692 StartGameMusic final boss→MakeSureMusicIsPlaying(FINAL_BOSS_BRAINIAC_MANIAC)；675-681 StopAllMusic+PlayMusic。ReadySet at1329-1338 是 6000+mower+mCrazyDave6500+mBoss4000=17050；1334-1337显式只在非final boss FadeOut(150)，final boss不淡化，still PlaySample(readysetplant)。
- audio-bgm 1051实机 loopback 录音独立确认（docs/evidence/v1.0.15/ready-music/）：Brainiac chroma起点≈19.0s，readysetplant cue@19.512s，Ready窗口19.512..21.342内Brainiac mean cosine .804。与源一致；不能按错误记忆静音/推迟。runtime final wide log同样 16500 brainiac start、17050 ready cue。

### C. Ice-shroom 冰冻/解冻、覆盖层、受击闪白、低血脉冲、缺失动画
(1) 受击闪白：1051 Zombie.cpp TakeBodyDamage 7771-7776 每次非DAMAGE_DOESNT_CAUSE_FLASH命中设 mJustGotShotCounter=25；DrawReanim 5630-5636把它加进 ExtraAdditiveColor。旧 ActorInstance.ApplyDamage Boss早退分支(原1065)只 PendingBossShieldHitCues++/Health-=，没设 flash也没做Freeze。已修：非suppress时 JustGotShotCounter=25 + Pending..; DamageFlags新增 Freeze=1<<2，命中若带 Freeze 调 ApplyChill(1000,0.4f)（7778-7781, ApplyChill7461-7479）。真窗: ApplyDamage8001后flash25→Step后24，ExtraAdditive R/G=.941（v115_hit_flash_before/after.png 可见整只Boss泛白/泛绿闪）；shield_hit真播（pending queue）；DoesntCauseFlash不闪不播。
(2) 冰覆盖层：1051 DrawIceTrap 6112-6115 对 mInPool 或 ZOMBIE_BOSS 直接 return；原版Boss冻结只有蓝tint/additive（DrawReanim 5618-5623: 75,75,255）。旧 ApplyIceTrapOverlay 注释说排除Boss但条件漏了 IsBossZombie→已加排除。真窗 v115_icetrap_headspit_frozen.png：蓝tint(.294,.294,1)+additive，无冰块。
(3) 可冻白名单：Zombie.cpp CanBeFrozen 8066-8084 boss仅 HEAD_IDLE_BEFORE / HEAD_IDLE_AFTER / HEAD_SPIT 可冻（HEAD_ENTER/LEAVE及他phase return false）。旧 IceTrapRules.CanBeFrozen 无boss分支→加 BossComponent.CanBeFrozen gate（true仅87/88/89；其余false），IceBlastComponent 通过同一 gate。
(4) HitIceTrap：8374-8382 StopZombieSound；若 PHASE_BOSS_HEAD_SPIT 则 RemoveParticleByType(PARTICLE_ZOMBIE_BOSS_FIREBALL)。已在 ice frozen 表现分支移除全部 zombie_boss_fireball/iceball (同源 fireball类型/图override) 粒子；真窗 HEAD_SPIT 冻结前 boss fireball 粒子1→0。Boss无循环声部，StopZombieSound此线无独立可停对象。
(5) 解冻瞬移根因：旧Boss body/driver游标 = PhaseTicks*当前rate；IceShroom同时 ChilledTicks2000(.5) 且冻结时 rate0，解冻后按.5重新从0缩放该段=游标回跳/冻结后一半。1051 Reanimation::Update 401-438 是增量累加 mAnimTime，rate变或0只影响以后。已改 Boss presentation 增量：body _bossBodyProgress (double)+Host.Tick去重，每100Hz +=.01*rate/frameCount，loop回绕/once clamp；clipChanged重置并按1051 UpdateBoss(PlayZombieReanim)后同tick UpdateReanim仍会Update一次→入口同tick加1次；frozen分支不进ApplyBossVisual不推进；thaw从冻住游标续。HeadSpit的driver同样增量（contact后laugh从0重启同tick1次）；Chilled时按UpdateBoss10255-10257 driver rate=6（旧用36/18不减速）。真窗冻结：phase250→250, bodyT.75→.75, driver AutoSpeed>0→0, ball age110→111, fx451.67→451.3, ballPosδ.37；解冻：phase250→251,bodyT.75→.752（不再减半回跳）， clip仍 anim_head_attack_1，继续到HeadIdleAfter。截图 v115_icetrap_headspit_frozen。
(6) 低血脉冲：DrawReanim5595-5610 boss<max/10且非Dying用 mMainCounter%40的CURVE_BOUNCE gray155..255；cold时 (65..75,65..75,155..255)，extra additive黑(仅hit flash另加)。ApplyChillColor 新增 mode4 40tick同值（Host.Tick%40，TodCurveBounce 1-|2t-1|）；真窗 health3999+HeadIdleBefore: statusMode4 tint(.71,.71,.71), 无hit时灰，cold版偏蓝灰；v115_dmg_threshold_smoke3.png可见闪白/脉冲态+smoke。
(7) 其它动作：逐一核对状态→clip/rate均已有原版链；本轮无新增缺失clip；discontinuity主因是上述时钟。保留4:3与旧28断言。

### D. Boss火/冰球图层高于Boss
- 1051 ZombieInitialize 617（boss aRenderLayer=RENDER_LAYER_TOP）+814（mRenderOrder=TOP+row+4）；BossHeadSpitContact 10121/10129 AddReanimation(..., mRenderOrder+1)→anim_form球在全部Boss parts(304xxx)之上。anim_role后 10176/10192改 RENDER_LAYER_PARTICLE+fireballRow（可能低于row4 Boss，是本源的逐行层关系）。
- 旧 SyncBossBall form 分支 z=RowBandZ.At(2,ZombieBodySlot)+1=211，而 boss main422/backarm423/frontleg321→被遮。已改 form: player.ZAsRelative=false, ZIndex=LevelLayerZ.TopParticle(591); glow同步；role: ZAsRelative=true, ZIndex=RowBandZ.At(FireRow,ParticleSlot)（row2=270）不动。真窗 v115_ball_form_contact.png：火球完整盖在Boss嘴/头前；日志form zrel=False z591。
- 另：anim_form 真时长100t是静止；101t后role才移动。本次未变。

### E. 地面轨迹：本来已发射且有像素，是旧截图抓太早/被球遮；本轮不改z，只补真证
- 1051 UpdateBossFireball 10179-10200：role LOOP(age>=102) 每tick Rand(10)==0→ aPosX+100+Rand(0,20), GetPosYBasedOnRow(x-40)+90+Rand(-50,0), MakeRenderOrder(GRAVE_STONE,row,6)→Fireball_Trail/Iceball_Trail。本项目 v1.0.14已照此；runtime旧z=RowBandZ.At(row,GraveOffset+6)（row0=-4）：父EntityLayer在EntityRoot z5下，等效+1>背景Stage -20，非未绘。
- 真窗之前只截 age~8/105/334且row0：trail生成点在球右边约100-120px，169px火球把近期轨迹盖住；等球继续左移才露出旧火星。本轮row2 age520：nodes31, DrawnItemCount sum113, z196，v115_fire_trail_age520.png 球右侧清楚橙黄火星群；ice row4 age300: nodes10, drawn10, v115_ice_trail_age300.png 球下方青色冰屑（截图上方深色旧火星来自前一个强制火球测试遗留，并非Isetrail新生成）。无PARTICLE texture/ACTOR particle warning。原版同样只有role后&随机0才生成，form期无trail。
- 没有把trail抬到Boss之上以免违背源z；用户若希望更显眼属审美非源要求。

### F. 16:9 Boss放僵尸手臂骤然穿帮 → wide-only slide-in（4:3严格原版不动）
- 根因：Zombie_boss.json anim_idle(帧40-54)的 Boss_outerarm* 关键帧为blank（idle根本不画正常外臂）；anim_spawn_1..5(55-160)有完整 Boss_outerarm_*/Boss-outerarm_*，其起点 pose 在1051 4:3屏幕右侧之外（正常原版首次看到是从屏幕右缘进入）。16:9逻辑view1066x600把右边多露266px，整只Boss_outerarm在anim_spawn首帧已全出现在多出的区域内→wide骤然出现；旧wide截图 r4_t1 可见整只绿手在身体右上。
- 修（仅当 GetViewport().GetVisibleRect().Size.X>800.5）：SetupBossPresentation 把 Boss_outerarm*/Boss-outerarm* 从主body HiddenTracks拆到独立 _bossOuterArm ReanimPlayer（同def/同clip/同cursor，Z=RowBandZ.At(4,BossMainSlot)=422）; 主body其余tracks不变。ApplyBossVisual只对 Spawning：extra=max(0,visibleWidth-800)=266，offsetX=extra*(1-PhaseTicks/80)（t1几乎整个266，t80=0）；之后原版抬手动画按原位0偏移继续。其它state offset0。4:3（width800）不建该player、不隐藏任何track、原像素逻辑与之前一致。这不是新增美术，是wide布局适配（用户选B“从屏外进来”，保留原抬手）。
- 真窗1280x720 window/logical1066x600：r4 t1无绿手(与idle一致)、t25从右缘进入、t50更多、t75大半、t95起完整原抬手、t110伸展、t135/160收回/放怪；r1同序列同样。v115_wide_spawn_r4_t{1,25,50,75,95,110,135,160}.png & r1同。V114旧800x600整套28仍过。

### G. 受损图 / 烟雾 / 受击音 真生效（此前多为未被真窗口看到或hit flash漏）
- 1051 TakeBodyDamage 7866-7905：非flash命中 FOLEY_SHIELD_HIT；idx1(<80%) head/jaw/outerarm_hand/outerarm_thumb2/innerleg_foot→DAMAGE1；idx2(<50%) 同5件DAMAGE2但脚换outerleg_foot；进入idx2 ApplyBossSmokeParticles(true)；跨<10% AddTodParticle(770,260,400000,BOSS_EXPLOSION)+FOLEY_BOSS_EXPLOSION_SMALL+ApplyBossSmokeParticles(true)。ApplyBossSmokeParticles10597-10630挂ZAMBONI_SMOKE到Boss_head offsets(120,30)(205,58)，<10%加(193,27)，DontDrawIfParentHidden+DontPropagateColor。
- 已实现v1.0.14但本轮用真实伤害链重新验：ApplyDamage8001→idx1、shield_hit cue、5 damage1 override；ApplyDamage12000→hp19999 idx2、nodes2 visible2；ApplyDamage16000→hp3999 idx3 threshold、nodes3 visible3、cues=shield_hit,boss_explosion_small；v115_dmg2_smoke2/v115_dmg_threshold_smoke3.png实窗可见头部/下颌裂纹图与右脸白色 smoke puff（particle spawnRate需数tick；idx2刚开时只有1-2t的截屏粒子尚在初生，threshold时已可见）。受击闪白同上；low hp脉冲同上。DamageFlags.DoesntCauseFlash不闪不播（test）。
- G已全真生效；若用户看不到，之前是Boss分支没设 JustGotShotCounter导致闪白缺，以及截图时机太早。

### 追加：Boss火/冰球碾压植物与小推车（user提醒，对照1051 10147-10170 + SquishAllInSquare6391-6410）
- 植物：每tick移动后 col=PixelToGridX(floor(FireballX+75)), row=FireRow→DRIVE_OVER SquishAllInSquare；跳spiky（Spikeweed/Rock），其它调用 Plant::Squish（DoSpecial/Damage免等已复用共享SquishPlant），不是TakeDamage/普通伤害死；不产生crater/steam（1051未做）。真窗：在row2 col3放wallnut(id=P_04)，x220→rt.Step后x219.63, PixelToGridX(294)=3, wallnut.IsAlive=true, Squished=true, Cue squish。v115_mower_squished_by_ball.png。
- 小推车：10164-10168 条件 !mDead&&state!=SQUISHED&&row==fireBallRow&&(fireballX<mowerX<fireballX+50)；SquishMower设MOWER_SQUISHED、SquishedCounter500、FOLEY_SQUISH，不调用StartMower，不写mWaveRowGotLawnMowered。真窗 row1 mowerX=-21：SquishMowersInBossFireball(row,mx+50)==0(边界严格)、Idle不变；真正rt.Step设置 ballX=mx-20 rolling age150后 MowerPhase Idle→Squished, MowerRunTicks=0, cue squish（未开动/未记wave）。v115_mower_squished_by_ball.png（部分截屏是squished状态）。
- 移动用轨道 GetTrackVelocity("_ground")（form静止/role~0.37px/t）原已按v1.0.14；球到x<-180 ReanimationDie→FireballActive=false；fire/ice行由BossHeadSpit随机0..4/0..1，与源同；IceShroom/ Jalapeno销毁球规则现有未改。

## 代码变更（本轮）
- src/Actors/CombatDamage.cs：DamageFlags.Freeze=1<<2。
- src/Actors/ActorInstance.cs：boss命中非suppress→JustGotShotCounter=25；Freeze→ApplyChill(1000,.4f)。
- src/Actors/BossComponent.cs：CanBeFrozen whitelist；immobilized时仍按源执行HEAD_IDLE_BEFORE/AFTER Health1→BossStartDeath（源10236-10469不因冰冻跳过phase dispatch）。
- src/Actors/NightPlantComponents.cs：IceTrapRules.CanBeFrozen 加boss whitelist。
- src/Presentation/Actors/PlantZombieActors.cs：frozen boss分支+SyncBossBall+RemoveBossSpitParticlesOnIceTrap；ApplyIceTrapOverlay排除IsBossZombie；ApplyChillColor增加boss<1/10血40tick pulse(mode4/cold variant)且hit flash叠加。
- src/Presentation/Actors/PlantZombieActors.Boss.cs：增量body/driver mAnimTime clocks（entry同tick+1、frozen不推、driver chilled6）；anim_form z=absolute TopParticle591+glow同步；wide-only outerarm分离player，Spawning phase0..80 offsetX266→0。
- 未新增runtime资产（复用v1.0.14已加入的粒子/贴图/音频）；未commit。

## 最终验证（当前主树）
- FINAL WIDE真实窗口 1280x720（logical1066x600）V114BossProbe含旧28+V115新21：**SUMMARY pass=49 fail=0**，EXIT=0，50 SHOT 1279x720，无SCRIPT ERROR/FATAL。log work/v115_final_wide.log。
- V114RegressProbe：**89 pass/0 fail**（仅更新过时的form z211→TOP591断言；0.42归一化断言保留且现通过）。
- R163MowerProbe headless：**53 pass/0 fail**。
- dotnet build 0 errors。无missing sfx/ACTOR particle/PARTICLE texture warning。
- 证据 docs/evidence/v1.0.15/boss-main/（64文件）：screens含v115_hit_flash_before/after、v115_dmg2_smoke2、v115_dmg_threshold_smoke3、v115_ball_form_contact、v115_fire_trail_age520、v115_ice_trail_age300、v115_icetrap_headspit_frozen、v115_mower_squished_by_ball、v115_dave_off_5870、v115_camera_left_7990、v115_wide_spawn_r{4,1}_t{1,25,50,75,95,110,135,160}及旧v114原版时间线截图；logs含final_wide/regress/mower；dev_probe_sources为全部可复跑探针。


## 独立审计 v115 final（after 快照 diff sha256 2842479a…）全部 PASS
- 审计 V115VerifyProbe 13/0（真窗1280x720, vp1066x600）：FLASH ApplyDamage20→just25 hp39980, Step后just24/additive(.941,.941,.941), shield_hit cue,30t归0；Freeze flag→Chilled1000。DMG hp31999 idx1→16999 idx2 smoke nodes2→3999 nodes3 +boss_explosion_small tint.9686。SPIT row2 age40 z591 TopParticle>boss main422, age150 z270; trail age520 x299.9 nodes49 drawn196 z196 截屏可见。ICE freeze phase250/bodyT.75 hold,fx451.67→447.23 age110→122；thaw phase251 bodyT.75→.7515 连续，driver Auto false speed0。WIDE TargetRow1 anim_spawn_2 p1无臂→p25右缘→p50抬起→p95/110下压→guard175 Idle；Camera after 同值5870/8000 −220,8010−219.955。V114BossProbe after 49/0 exit0 40.8s；README §5 最终结论。
- 审计注明未亲驱动：Jalapeno全链、fireball滚动碾压矩阵（静态核过映射无待修）；fireball squish/mower我方的V115 suite真窗已覆盖基础单测。
