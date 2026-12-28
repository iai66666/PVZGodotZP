# v1.0.16 Boss 火球/冰球熔毁特效修复（task=v116-ball-melt）

tree=tree-aee2d71f19e81aee。未 commit。按 1051 Zombie.cpp。

## 1. Ice-shroom 销毁 Boss 火球（BossDestroyFireball 10058-10079）
- 原版10061-10073：有效火球时 aPosX=mOverlay.m02+80，aPosY=mOverlay.m12+40；for i=0..5，angle=2*PI*i/6+PI/2，AddReanimation(aPosX+60*sin(angle), aPosY+60*cos(angle), 400000, REANIM_JALAPENO_FIRE)，mAnimTime=.2，mLoopType=REANIM_PLAY_ONCE_FULL_LAST_FRAME，mAnimRate=RandRangeFloat(20.0,25.0)（每i一次，6次共享RNG）。
- 原版10075-10077：ReanimationDie + id=null + Board::RemoveParticleByType(PARTICLE_FIREBALL_TRAIL)。
- 修复：
  - LevelRuntime.World3R118.cs 新增 LevelRuntime.SpawnBossFireMeltExplosions(fireballX,fireRow)：overlay y=GetPosYBasedOnRow(fireballX+75,row)-90，center=(fireballX+80,overlayY+40)，按i0..5同角度生成6个FireImpactEffect；每i先 _rng.NextFloatRange(5f)得rate=20+..；AnimTime=.2,RateFps=rate,FrameCount=13,ScaleX=ScaleY=1,ZIndex=LevelLayerZ.TopParticleLocal（EntityRoot5+586=压缩591=源TOP400000），FullLastFrame=true。
  - FireImpactEffect 新FullLastFrame flag；LevelScene.World3R118.SyncFireImpactNodes 在FULL_LAST时按GetFrameTime使用mAnimTime*13（源835-843）而非mAnimTime*12。
  - ActorSceneBridge.DestroyBossFireballWithIceShroom（Plant::IceZombies→BoardIceTrapRequest）：DestroyFireballByIceShroom() true时先 runtime.SpawnBossFireMeltExplosions(...)，再 node.RemoveBossBallTrailParticles(fire:true)。
  - PlantZombieActors.Boss.RemoveBossBallTrailParticles(true)：清pvz_particle_effect中名称含fireball_trail的所有节点（RemoveFromGroup+QueueFree）=Board::RemoveParticleByType(FIREBALL_TRAIL)。

## 2. Jalapeno 销毁 Boss 冰球（BossDestroyIceballInRow 10039-10056）
- 原版10045-10054：active且！mIsFireBall（row判断已由Plant::BurnRow4252-4256做）：aPosX=mOverlay.m02+80，aPosY=mOverlay.m12+80；AddTodParticle(aPosX,aPosY,400000,PARTICLE_ICEBALL_DEATH)；ReanimationDie/id=null；Board::RemoveParticleByType(PARTICLE_ICEBALL_TRAIL)。
- 修复：
  - particles.json 新增原导出 iceball_death（IceballDeath.xml.compiled：1个EMITTER_CIRCLE，IMAGE_SNOWFLAKES，imageFrames3；IMAGE_SNOWFLAKES的SnowFlakes.png 3x1与PNG已在runtime slice，无新贴图/音频）。sourceEntry/sha保留。
  - ActorSceneBridge.DestroyBossIceballInRow(row)（Plant::BurnRow→RowBurnRequest末尾）：DestroyIceballByJalapeno(row) true→算overlay y=GetPosYBasedOnRow(fireballX+75,FireRow)-90；node.SpawnBossIceballDeathEffect(FireballX+80,y+80)（SpawnActorParticle("iceball_death",x,y,400000)）；RemoveBossBallTrailParticles(false)清全部iceball_trail。
- 探针at0图是RowBurn返回后、同tick视觉sync前（tick-driven需Step），仍见旧球；after1为Step后：球消失+原版冰屑爆开，用于最终证据。

## 真窗验证（final wide：1280x720 window / logical1066x600）
日志 docs/evidence/v1.0.16/ball-melt/logs/v116_final_wide.log / work/v116_final_wide.log：
- V114BOSS SUMMARY pass=61 fail=0（前49+v116新12）；V114Regress 89/0；build0err；无SCRIPT ERROR/FATAL/PARTICLE texture/ACTOR particle warning。
- Fire（真实Plant::IceZombies桥 BoardIceTrapRequest(300)）：
  before age520 x299.893 row2 active trailNodes35 drawn136 impacts0 → 调用后 active=False reason=iceshroom trailsLeft0, impacts +6；rates=23.92,21.485,23.67,20.953,22.003,24.836（20..25）；6 centers均匹配(x+80,overlayY+40)+r60角度i0..5；z相对586/绝对591；AnimTime=.2 FullLast=true Scale1。
  rt.Step同日更新后 animTimes=.218,.217,.218,.216,.217,.219；首=.2+.01*23.92/13匹配。
  图 v116_fire_before_ice.png（球+火星）→ v116_fire_melt_ice_after1.png / after7.png：火球+fireball_trail全无，原处六瓣环形JalapenoFire火焰，后续逐帧烧尽；fireball_trail剩余0。
- Ice（真实RowBurnRequest(boss,4,flags127) hits1）：
  before age300 x383.86 row4 active iceTrailNodes19 drawn19 deathNodes0 → 调用后 active=False reason=jalapeno trailsLeft0 deathNodes1 FireImpacts未变；iceball_death drawn80 z591 rel=False；Step后 updates1 drawn80 finishedFalse。
  图 v116_ice_before_jalapeno.png → v116_ice_melt_jalapeno_after1.png：冰球+青色trail全无，原处爆原版SnowFlakes冰屑；iceball_trail剩余0。

## 本轮修改
- src/Data/GameData/particles.json：+iceball_death。
- src/Level/LevelRuntime.World3R118.cs：+FullLastFrame、SpawnBossFireMeltExplosions。
- src/Level/LevelScene.World3R118.cs：FullLast seek mAnimTime*frames。
- src/Level/ActorSceneBridge.cs：两个Destroy方法追加特效+trail清理。
- src/Presentation/Actors/PlantZombieActors.Boss.cs：SpawnBossIceballDeathEffect、RemoveBossBallTrailParticles。
- src/Dev/V116BallMeltSuite.cs 等探针（untracked，不提交）；docs/evidence/v1.0.16/ball-melt（17文件：6图、logs、sources）。

## 范围说明
本轮按task只改两条指定melt路径（Ice-shroom→fire / Jalapeno→ice）。BossDie中旧直接清理FireballActive的路径本轮未改（仍v1.0.15行为）；如需同样补入BossDestroy调用可另列。H及其它v1.0.16线未动。


## 独立复验（v114-boss-audit / V116MeltAuditProbe）
- 独立真窗 1280x720/vp1066x600：**13 pass / 0 fail**（快照 diff 2a4702c4…）。A Ice→fire：trailNodes35→0，FireImpactsΔ6，rates∈20..25，AnimTime=.2 FULL_LAST scale1，z=586=TopParticleLocal(根591)，六中心逐一=overlay+(80,40)+60*(sin,cos)@2πi/6+π/2，overlayY=166.277；同tick .2→.218；50t后FireImpacts回0；after1见六瓣火焰环。B Jalapeno→ice：iceTrail14→0 hp40000→38200，iceball_death 1节点 z591 relFalse 1emitter，drawn80；after1见雪花死亡粒子。after0旧球只是Step外取样尚未ApplyVisualState的一帧，不是缺帧。证据 docs/evidence/v1.0.16/ball-melt/audit/。
- 审计注明其运行后主树 diff 更新为498a5445…，变化来自其它线（Bungee/IActorHost/Foley等02:47-48），本次melt文件mtime02:44:03未变。
