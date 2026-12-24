# W4-CARD — SPLIT_PEA P_29 / STARFRUIT P_30 / DIGGER_ZOMBIE Z_18 (r150/r151)

- Timeline: tree=tree-cfd2d76d909797a1 / task=w4-actor-splitstar-digger
- 对象: P_29 SPLIT_PEA (SeedType 28), P_30 STARFRUIT (SeedType 29), Z_18 DIGGER_ZOMBIE (ZombieType 17)
- 状态: self-audited (未独立验证); status=implemented (行为/数据/表现已落盘)
- 基线: HEAD de0f15a + lead 的 4-4 v3 工作区改动 (不改/不覆盖); 未 commit.
- 源码: [S] PvZ-Portable, 实际路径 D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src (PVZGodotZP/work 下没有 _src); 辅以本地 EN Ghidra 证据 source-r21-evidence/ghidra_r21_plantall.txt.
- 二进制/资源: EN 1.0.0.1051 main.pak, pakSha256=437ac2f28f26a40b957360d6a78f4c7c6d29dbbb210c4ddc58156b04d99fbb35; asset-pipeline en/reanim, en/images, en/particles, en/sounds, out/reanim_all, out/particles.

## 1. 原版证据 (函数 / 行号 / 常量)

### 1.1 P_29 SPLIT_PEA
| 函数 / 文件 | 行号 | 常量 / 分支 |
| --- | ---: | --- |
| Plant.cpp gPlantDefinition | 76-79 | seed 28: cost 125 / recharge 750 / SUBCLASS_SHOOTER / mLaunchRate 150; HP 300 |
| Plant.cpp PlantInitialize | 240-260 | body mAnimRate=RandRangeFloat(15,20); head1 anim_head_idle 附 body anim_idle @ mRenderOrder+2; head2 anim_splitpea_idle 同挂载; 两头 rate=body rate |
| Plant.cpp FindTargetAndFire | 733-764 | 先 EndBlink; secondary: head2 StartBlend(20), PLAY_ONCE_AND_HOLD, rate 35, anim_splitpea_shooting, mShootingCounter=26; primary: head1 anim_shooting, 种子28 分支改 rate45, counter26 |
| Plant.cpp UpdateShooter | 946-998 | mLaunchCounter--; <=0 reset=150-Rand(15) (136..150); Portable 961-965 SPLITPEA 调 PRIMARY 后 SECONDARY; 993-996 mLaunchCounter==25 再调 SECONDARY; 每次 FindTargetAndFire 都把共享 counter 置 26 |
| Plant.cpp UpdateShooting | 3205-3418 (3271-3282,3350-3372) | counter>0 先 --; ==1: front 若 loopType==PLAY_ONCE_AND_HOLD (Portable 另加 mLaunchCounter>25) -> Fire PRIMARY; back 同条件 -> Fire SECONDARY; 到0后各头 loopCount>0 恢复 anim_head_idle / anim_splitpea_idle (blend20, rate=body rate, time=body time) |
| Plant.cpp GetPlantAttackRect | 5161-5187 | PRIMARY 默认 Rect(mX+60,mY,800,mH); SECONDARY(SplitPea) 5168-5171 Rect(0,mY,mX+16,mH) |
| Plant.cpp GetPeaHeadOffset | 3673-3691 | 读 body anim_stem (无则 anim_idle) mTransX/mTransY; SplitPea 用 anim_idle |
| Plant.cpp Plant::Fire | 4610-4624, 4744-4747 | PRIMARY origin=(mX+aOffsetX+24,mY+aOffsetY-33); SECONDARY=(mX+aOffsetX-64, 同Y); secondary 设 MOTION_BACKWARDS; FOLEY_THROW |
| Projectile.cpp | 644-647, 411-414 | BACKWARDS mPosX-=3.33; backwards -> DAMAGE_BYPASSES_SHIELD; 直 PEA 0 flags |
| Plant.cpp AttachBlinkAnim | 2937-2951 | SplitPea Rand(2)==0 -> anim_blink/anim_face on head1; else head2 (reanim key anim_SplitPea_blink) |
| Plant.cpp DrawShadow | 3810-3936 | 默认 branch: plantshadow (-3,51) scale1; night plantshadow2 |

**版本分歧处置**: 本地 EN Ghidra 0x45F8A0 显示 expiry->SECONDARY only、==25->PRIMARY+SECONDARY。该顺序会产生前后同时有敌时 front 多打一发的 PC Split Repeater glitch; PVZGG 明确该 glitch 不在 GOTY; wiki 命中延迟只给 前向25, 左向25/50。实现采用 PvZ-Portable/GOTY 语义 (expiry->PRIMARY+SECONDARY; ==25->SECONDARY), 并保留 frontRequiresLaunchCounterAbove25 数据。

### 1.2 P_30 STARFRUIT
| 函数 / 文件 | 行号 | 常量 / 分支 |
| --- | ---: | --- |
| Plant.cpp gPlantDefinition | 79-81 | seed29 cost125 recharge750 SHOOTER launch150 HP300 |
| Plant.cpp LaunchStarFruit | 913-920 | if FindStarFruitTarget(): PlayBodyReanim("anim_shoot",PLAY_ONCE_AND_HOLD,20,28.0f); mShootingCounter=40 |
| Plant.cpp UpdateShooting | 3248,3303-3306,3411-3417 | counter==1 -> Fire -> 4490-4493 StarFruitFire() (仅 FOLEY_THROW); body clip loopCount>0 -> PlayIdleAnim(def mFPS=12) |
| Plant.cpp StarFruitFire | 922-944 | 5x PROJECTILE_STAR at (mX+25,mY+25); vel (-3.33,0),(0,+3.33),(0,-3.33),(+2.883865,+1.665),(+2.883865,-1.665) |
| Plant.cpp FindStarFruitTarget | 859-911 | RecentlyEaten>0 true; flags1; boss col>=5 true; same row: rect.right<mX+40 -> true; 不同row: Digger width+10; time=Distance2D(centerStar,rectCenter)/3.33; hitX=int(ZombieTargetLeadX(time)-width/2); hitX+width>centerStarX && hitX<centerStarX -> true; angle=atan2(int(centerZY-centerSY),int(centerZX-centerSX))*180/pi; abs(rowdiff)<2: (20,40) or (-45,-25); else (25,35) or (-38,-28); 严格不等式 |
| Zombie.cpp ZombieTargetLeadX | 3939-3958 | speed=mVelX; chilled*0.4; walkingBackwards 取负; NotWalking->0; center int; center-speed*time |
| Projectile.cpp | 142-149 | star mShadowY+=15; rotationSpeed=RandRangeFloat(.05,.1), Rand(2)==0 取负; mWidth/mHeight=40 |
| Projectile.cpp UpdateNormalMotion/Update | 673-683,971 | posY+=velY; posX+=velX; shadowY+=velY; velY!=0 时 row=PixelToGridYKeepOnBoard(mPosX,mPosY); mRotation+=rotationSpeed/tick |
| Projectile.cpp CheckForCollision/FindCollisionTarget/GetProjectileRect/GetDamageFlags | 246-249,295-304,415-418,1193-1196 | star age<25 && velX>=0 skip Digger; Y>600 or Y<40 -> Die; PEA|STAR shadowY-Y>90 skip hit; STAR velX<0 -> BYPASSES_SHIELD; rect 40x40 no left extend |
| Projectile.cpp Draw/DrawShadow | 1002-1004,1057-1063,1115-1117 | IMAGE_PROJECTILE_STAR 绕 cel 中心旋转; shadow offsetX+=7, scale1, PEA_SHADOWS |
| Plant.cpp PlantInitialize/DrawShadow | 162-168,3810-3936 | body rate 10..15 (no override); PlantDrawHeightOffset=10; STARFRUIT early-return 无影子; blink anim_blink 0..4(5f) attach anim_face 15fps |

### 1.3 Z_18 DIGGER_ZOMBIE
| 函数 / 文件 | 行号 | 常量 / 分支 |
| --- | ---: | --- |
| Zombie.cpp gZombieDefs | 99-102 | ZOMBIE_DIGGER value4 startingLevel36 firstAllowedWave10 weight1000 |
| Zombie.cpp ZombieInitialize | 353-378 | helmType DIGGER, helmHealth100, mVariant=false, mHasObject=true, mZombieRect=(50,0,28,115), SetTruncateDisappearingFrames(false); on-board phase TUNNELING(32), AddAttachedParticle(60,100,DiggerTunnel), renderOffset=7, PlayZombieReanim(anim_dig,LOOP_FULL_LAST_FRAME,0,12), PickRandomSpeed -> .66...68; off-board CUTSCENE(39) |
| Zombie.cpp PickRandomSpeed | 1176-1186,1204-1208 | WALKING->0.12 (IZombie .23); TUNNELING -> RandRangeFloat(.66,.68); WALKING_WITHOUT_AXE 落普通 .23...37 |
| Zombie.cpp UpdateZombieDigger | 2717-2813 | TUNNELING posX<10 -> RISING pc130 alt-120 anim_drill LOOP 20fps + FOLEY_DIRT_RISE/FOLEY_WAKEUP + detach + DiggerRise particle (X+60,Y+118) + Digger_rising_dirt reanim (X+13,Y+97,rate24); RISING pc>40 AnimateCurve(130,40,pc,-120,20,EASE_OUT), pc<=40 AnimateCurve(30,0,pc,20,0,EASE_IN); pc30 anim_landing blend0 rate12; pc0 STUNNED anim_dizzy LOOP blend10 rate12; STUNNED loopCount>1 -> WALKING StartWalkAnim(20); PAUSE pc150 AddAttachedReanim(23,93,Zombie_surprise), pc0 RISE_WITHOUT_AXE pc130 alt-120 anim_landing rate0; pc30 landing blend20 rate12; pc0 WALKING_WITHOUT_AXE StartWalkAnim(20) |
| Zombie.cpp DiggerLoseAxe | 2700-2715 | TUNNELING -> PAUSE pc200 SetAnimRate(0) UpdateAnimSpeed detach StopZombieSound; 一律 mHasObject=false, hide Zombie_digger_pickaxe/dirt |
| Zombie.cpp UpdateZombieWalking/ZombieNotWalking/IsWalkingBackwards | 3940-3995,4111-4154,5081-5109 | TUNNELING 用 mVelX; RISING/PAUSE/RISE_WITHOUT_AXE/STUNNED NotWalking true; IsWalkingBackwards: RISING/STUNNED/WALKING true -> walk mPosX+=speed; WALKING_WITHOUT_AXE 不在表 -> 向左 |
| Zombie.cpp UpdateAnimSpeed | 6649-6702 | TUNNELING _ground Δ0 保留 rate12; WALKING rate=mVelX*(37/dist)*47; eat 20fps; 冻 rate0 |
| Zombie.cpp EffectedByDamage | 8039-8180 | CanBeChilled false: TUNNELING/RISING/PAUSE/RISE_WITHOUT_AXE; off-ground 只受 OFF_GROUND(16); TUNNELING 仅受 UNDERGROUND(64); STUNNED/WALKING 正常 |
| Zombie.cpp HasShadow | 9304-9317 | false: TUNNELING/RISING/PAUSE/RISE_WITHOUT_AXE; STUNNED true |
| Zombie.cpp UpdateDamageStates/DropArm/DropHead/SetupReanimForLostArm | 3911-3937,3628-3630,3766-3768,3868-3869 | head<1/3 DropHead+Loot+StopZombieSound; arm<2/3 DropArm; armUpperImage IMAGE_REANIM_ZOMBIE_DIGGER_OUTERARM_UPPER2 (Zombie_digger_outerarm_upper); Digger head/arm particle images IMAGE_ZOMBIEDIGGERHEAD/ARM |
| Zombie.cpp PlayDeathAnim/UpdateDeath | 8995-8998,9171-9173 | Digger death rate 固定 18.0; falling 0.85; 仍抽 Rand(100) anim_death2 (reanim 无 -> anim_death 40f) |
| Zombie.cpp ApplyBurn | 8668-8781 | Digger TUNNELING/RISING/PAUSE/RISE_WITHOUT_AXE -> DieWithLoot 立即 (无 Rand(.9,1.1)/无 AshDeath); 其它 charred: REANIM_ZOMBIE_CHARRED_DIGGER, IsWalkingBackwards +14 X, WALKING_WITHOUT_AXE anim_crumble_noaxe else anim_crumble |
| Zombie.cpp StartZombieSound/StopZombieSound | 7467-7524; calls 2709,2731,3925,7428,8417,8562 | TUNNELING -> FOLEY_DIGGER loop; LoseAxe/rising/DropHead threshold/DieNoLoot/HitIceTrap/RemoveColdEffects 停 |
| Zombie.cpp DropHelm digger | 7704-7709 | HELMTYPE_DIGGER GetTrackPosition(Zombie_digger_hardhat), HIDDEN, PARTICLE_ZOMBIE_HEADLIGHT; helm stage hardhat2/3 |

## 2. 植吧 / PDF / wiki 证据

- 贴吧 PDF 文本 work/pvz_research/tieba_track_reading.txt (2049 行): 检索词 裂荚/双向/杨桃/星星果/矿工/Digger/Split/Starfruit。裂荚/杨桃/星星果无专门机制条目; 矿工命中为轨道策略语境 ("分离炸炸掉当前波矿工, 上一波矿工起身冰住" 1917-1920; 1935 等), 仅作"起身后矿工可被冰冻"侧证, 未用其数值。
- wiki.pvz1.com 技术:精确数据 (https://wiki.pvz1.com/doku.php?id=技术:精确数据): 命中延迟表 "豌豆射手、寒冰射手、仙人掌 34; 双发射手、裂荚射手(左向)、反向双发射手 25、50; ... 裂荚射手(右向) 25; ... 杨桃 39"; "星星的斜前方向与水平方向成30度角, 横坐标每厘秒加2.883865, 纵坐标每厘秒减或加1.665"; "直线类子弹每厘秒3.33 (两位小数)"; "星星...击中范围 +40~+80". 据此确认前1后2发与角度/速度, 并解决 GOTY 顺序。
- PVZ Game Guide Split Pea (https://raw.githubusercontent.com/NitroQ/PVZGG/refs/heads/main/plants/fog/splitpea.html): "backwards head can shoot peas twice as fast as forwards"; Trivia: "When it is firing from both heads, a glitch occurs that causes the front head to also fire two peas... This glitch does not happen in the Xbox Live Arcade version and Game of the Year versions."
- 萌娘百科 矿工僵尸 (https://zh.moegirl.org.cn/植物大战僵尸:矿工僵尸): 出土时间1.5秒、出土后僵直3.5秒、行走7秒/格、挖掘1.2秒/格。与 130/350 tick、0.12 px/tick 及源动画相符 (仅旁证, 数值以源码为准)。

## 3. 冷门特性核对 (原版有/没有)

| 项 | 结论 | 证据 |
| --- | --- | --- |
| 前向 PEA 不绕盾、后向 BACK_PEA 绕盾 | 有(仅后向) | Projectile.cpp 411-414; DamageFlagsOnHit |
| SplitPea ==25 再后向一发 | 有 | 993-996; 单测 counter=26 |
| 两头共享 mShootingCounter, 独立 loopType | 有 | 743-764 + 3205-3418 |
| GOTY 无 front 双发 glitch | 取 Port/GOTY 顺序 | PVZGG Trivia; wiki 25/50 |
| 后方攻击矩形 (0,0,mX+16,H) | 有 | 5168-5171 |
| Starfruit 同排只向左, 斜向窄角窗 | 有 | 859-911 |
| Starfruit 异 row Digger 宽+10 (只影响水平窗) | 有 | 885-894 |
| 星 age<25 && velX>=0 跳过 Digger; 左向不跳 | 有 | Projectile.cpp 246-249 |
| 左移星绕盾; 其它不绕 | 有 | 415-418 |
| 星 Y>600/Y<40 消除; shadowDelta>90 跳过命中 | 有 | 295-304 |
| 星无影子, heightOffset10 | 有 | DrawShadow early-return / 3595-3610 |
| Digger 隧道仅受 UNDERGROUND(64) | 有 | 8169-8173 |
| Digger RISING/PAUSE/RISE_WITHOUT_AXE 仅 OFF_GROUND(16) | 有 | 8142-8155 |
| 四相位不可 chill/freeze; STUNNED/WALKING 可 | 有 | 8047-8053 + 测试 |
| 起身僵直 350 tick; 冰冻可打断 UpdateActions | 有 | anim_dizzy 21f@12fps loopCount>1; 2*21*100/12=350 |
| 无镐 WALKING_WITHOUT_AXE 普通 .23...37 向左 | 有 | 1176-1215 + 5081-5109 |
| Digger DropHelm headlight/hardhat2/3/arm/head 图 | 有 | 7704-7709,7766-7774,3628-3630,3868-3869 |
| Digger 死亡固定18fps | 有 | 8995-8998 |
| Digger burn 隧道系立即Die; STUNNED charred_digger(+14/noaxe) | 有 | 8694-8781 |
| 四相位无影子; STUNNED 有 | 有 | 9304-9317 |
| 磁铁 hook DiggerLoseAxe | 保留hook (磁铁未实现) | TryLoseAxeForMagnet + 单测 |

## 4. 我们的映射

- 数据 src/Data/GameData/actors.json: P_29/P_30/Z_18 dataOnly -> implemented; 新增 projectile BACK_PEA (motion backwards, damage20, speed3.33, flags1) 与 STAR (motion star, family star, damage20, speed3.33, images/Projectile_star.png); Z_17 melee.bodyTop=30 (源值, 仅 Starfruit Y中心用)。新增顶层块 splitPea/starfruit/digger; 重写 reanim/attachmentLayers/blink/muzzle/shadow/bodyRate/damageStates/death/armorAppearance/burn/walk/idle/melee。
- 定义/组件: src/Actors/World4SplitStar.cs (SplitPeaDefinition, SplitPeaComponent, StarfruitDefinition, StarfruitComponent, StarTargetRules); src/Actors/World4Digger.cs (DiggerDefinition, DiggerComponent, 32..39, 源 EaseOut/EaseIn, TryLoseAxeForMagnet, sound stop hooks).
- 通用接线: ActorDefinitions (新增 blocks + ZombieMeleeRectDefinition.BodyTop); ActorInstance (SplitPeaFront/BackShotTick, DiggerPhase, HasPickaxe, Underground, OffGroundOnly, HideGroundShadow, AshCorpseExtraOffsetX, AshAnimationOverride); ActorComponentFactory; ActorCatalog (KnownComponentTypes + ValidateComponents); ComponentParameterRules (空参数表); CombatDamage (EffectedByDamage underground/offGround); ActorSceneContracts (ActorSnapshot 新字段 Underground/OffGroundOnly/StarEarlyDiggerSkip + ActorProjectileRequest.RotationSpeed); ActorSceneBridge; NightPlantComponents (CanBeChilled 排除); ActorSimulation (ApplyBurn immediate/ash override, DropHead/DieWithLoot/StepDeath StopZombieSound, board edge walkingBackwards).
- 弹道: BattleProjectiles (motion Backwards/Star; family Star; DamageFlagsOnHit; DrawRotationRadians; BackwardsPeaProjectile, BackwardsFirePeaProjectile, StarProjectile; ConvertTo 保留 backwards; Create terrain/rows/rotationSpeed); FirePeaProjectile.DamageFlagsOnHit; BoardGeometry.PixelToGridYKeepOnBoard; ProjectileParticles (SplatKind.Star + StarSplat profile); LevelRuntime.Host/Update (star request, flags passed to ApplyDamageToActor, early Digger skip, star rotation); LevelProjectileLayer (绕中心旋转绘制).
- 表现: Presentation/Actors/PlantZombieActors.World4R150.cs (ApplySplitPeaVisual 双头 seek, ApplyStarfruitVisual, ApplyDiggerVisual + AdvanceDiggerVisualTick, 隐藏 pickaxe/dirt); PlantZombieActors.cs 调用 + OnSimulationTick; Actor.cs OneShotReanim 事件; Presentation/Reanim/OneShotReanimEffect.cs; AshCorpseNode.Configure animationOverride; ApplyAshDeath offset.
- 音频: FoleyCueTable Wakeup=83 + "wakeup" (wakeup.ogg); AudioDirector "wakeup" -> Foley("wakeup"); 既有 foley_digger/dirt_rise 复用.
- 粒子: src/Data/GameData/particles.json 加 digger_tunnel/digger_rise (asset-pipeline JSON verbatim, sourceEntrySha256 保留); images 加 IMAGE_REANIM_ZOMBIE_DIGGER_HARDHAT3.
- 素材: 见 §6; startup_slice 新复制文件与 asset-pipeline 原字节相同 (copy_assets_r150.py same 校验). manifest legacy runtimeAssets 未改 (沿用 Cactus r144).
- 测试: tests/PVZGodotZP.Core.Tests/W4SplitStarDiggerR150Tests.cs (14 facts); 旧 dataOnly gate SPLIT_PEA->PUMPKIN(P_31), DIGGER->POGO(Z_19) (只换仍 dataOnly 的示例, 不删断言); 计数 28->30 plants, 16->17 zombies, 32->35 component types, 6->8 projectiles, 18->19 blink plain species; shadows 等; PlantRateRngR56 增加 splitpea/starfruit cooldown 抽签期望。
- 真窗探针: src/Dev/R151SplitStarDiggerProbe.cs/.tscn (Taco 已占 R150; lead 指示命名 R151)。

## 5. 完整表现清单

- SplitPea: body idle 15..20fps; 双头 idle (anim_head_idle + anim_splitpea_idle, rate=body, attach body anim_idle); shot front anim_shooting 25f@45fps / back anim_splitpea_shooting 13f@35fps, blend20, PLAY_ONCE_AND_HOLD; fire at tick25; 恢复 idle blend20 + body rate/normalized time; blink Rand(2) (anim_blink / anim_SplitPea_blink); plantshadow (-3,51) p2 night; muzzle=body anim_idle 翻译; 前后 origin差88; 各带自身 flags; FOLEY_THROW.
- Starfruit: body anim_idle 10..15fps; anim_shoot 17f@28fps PLAY_ONCE_AND_HOLD blend20 tick-driven; fire tick39; 5x STAR, 逐发 rotationSpeed+sign RNG; STAR 位置/velY/shadow/row 变化/旋转绘制; Y上下界/左右出界 cull; left star 绕盾; early Digger skip; 无 shadow; PlantDrawHeight10; blink anim_blink/anim_face; 恢复 idle blend20 + 12fps; STAR splat (Star_splats/Star_particles).
- Digger: idle/walk/eat/death; tunnel anim_dig loop12fps 0.66..0.68 左移无影子; x<10 -> anim_drill 20fps alt -120..20..0 + dirt_rise/wakeup/StopDigger + digger_rise particle + Digger_rising_dirt reanim24; pc30 anim_landing; pc0 STUNNED anim_dizzy12 loop blend10 (shadow回), 350 tick -> WALKING right .12; 无镐: pause200 froze anim_dig, pc150 Zombie_surprise, rise_without_axe frozen->landing blend20@pc30->walking_without_axe 普通速度向左, hide pickaxe/dirt; helmet100 type4, hardhat2/3, DropHelm headlight, drop head/arm 专属粒子图, armUpper2 override; Drop/死亡: anim_death40f@18fps falling0.85; charred_digger (+14,noaxe); magnet DiggerLoseAxe hook.

## 6. 本轮新增资源 SHA-256 (EN 1.0.1051 asset pipeline 原字节)

| startup_slice 相对路径 | bytes | sha256 |
| --- | ---: | --- |
| images/Projectile_star.png | 1808 | 24e18dcbf0aad6fb04caabeb05aa19e918a8fedec447c6dd337a032afddcb50d |
| images/particles/Star_splats.png | 4088 | a0d86c665a903a28f816d8794496a31bddaafcbe9efa4c8c8dc1a542802b9242 |
| images/particles/Star_particles.png | 685 | a13f08f71ed573b76ad0ae9587524ea216f0a7de49e35d694dd95158c62919a5 |
| images/particles/ZombieDiggerHead.png | 6912 | d18043550a703afa60e61301a38f35cf5e3650dbf2e6f62b313356732e832018 |
| images/particles/ZombieDiggerArm.png | 3741 | f06a4cd978e00768f7347a358810383eb0c56448626d8e9efa32d45cbfedd3fb |
| sounds/wakeup.ogg | 11356 | b44bc24fdcdfe3c25c21222da240fbb15031792d3c3d32611a398b548d86340e |
| reanim/textures/reanim/Zombie_digger_hardhat2.png | 5499 | fa3f8ed2dbe387edb36a90aa92b17420d30cfaea7add1a42173a1d2b5ff44519 |
| reanim/textures/reanim/Zombie_digger_hardhat3.png | 4598 | 2ceae791f77ace0d1c4c72f21c3b7468cd867c366aee029b5ad99b6410c1fe32 |
| reanim/json/Digger_rising_dirt.json | 3039 | f68e8f065e41faa002b4c8641e464766526a5906f741fe0df77197e12a68da79 |
| reanim/json/Zombie_surprise.json | 3352 | 06fe4d2985bc56ec76a73171ed0e8e25a4985355bd796830084c63541eb95148 |
| reanim/json/Zombie_charred_digger.json | 26279 | 36596c4bbe020310a4a2f1bfe177dd0a661e2cbc64148e93f1eddb81e7ba8c07 |

另: Digger_rising_dirt 9 张、Zombie_surprise 1 张、Zombie_charred_digger 20 张纹理逐个复制 (sha same); SplitPea/Starfruit/Zombie_digger 原 reanim JSON 与全部原 digger 32 张纹理、SplitPea/Starfruit 纹理原已在 startup_slice, 未动。manifest legacy runtimeAssets 未改。

## 7. 验证结果 (实际执行)

| 检查 | 结果 | 证据 |
| --- | --- | --- |
| dotnet build PVZGodotZP.csproj | 0 errors (既有 warnings) | 本会话 |
| Core 全量 dotnet test | **1747/0** (原 1733 基线 + 新 14) | 本会话 (改前另跑 1733/0) |
| 新测试 --filter W4SplitStarDiggerR150Tests | **14/14** | 本会话 |
| R151 真窗 4:3 (800x600, Windows 800x600) | **32 PASS / 0 FAIL**, exit0 | D:/all/项目/DSH工作区/work/r151-probe-43.log; 截图 work/w4-research/r151-splitstar-digger-probe/r151_43_*.png |
| R151 真窗 16:9 (1280x720, visible 1066x600) | **32 PASS / 0 FAIL**, exit0 | .../work/r151-probe-169.log; 截图 r151_169_*.png |
| 双窗 digest | 完全相同: tick=817, spX=200, spMuzzle=61.6, frontHealth=50, backHealth=50, starX=280, diggerX=10.528, diggerState=37 | 两个 log 的 R151 DIGEST 逐字相同 |
| godot --headless --validate-data (isolated APPDATA) | exit0; LEVELS OK levels=50 plants=49 zombies=33 projectiles=8 crossIssues=0 | .../work/r151-validate-data.log |
| CoordinateGate.ps1 | exit0 PASS (179 files) | .../work/r151-coordinate-gate.log |
| LevelIdGate.ps1 | exit0 PASS (160 files) | .../work/r151-levelid-gate.log |
| 1-1 selftest (isolated APPDATA) | **passes=239 failures=0**, exit0 | .../work/r151-selftest.log |
| CURRENT_CAPABILITIES --write | plants implemented 30 / zombies 17 | docs/CURRENT_CAPABILITIES.{md,json} |

R151 真窗覆盖 (4:3/16:9 各一次): real window/visible; 数据; particles/cues/assets; 真 4-1 LevelScene; bridge 生成 P_29/P_30/Z_18; SplitPea body+双头 idle、shot tick0、anim_shooting/anim_splitpea_shooting 45/35fps seek blend<=20、tick25 真池出现直 PEA + BackwardsPeaProjectile (origin 差 88+6.66n; flags 不同; 两边真僵尸掉血); Starfruit anim_shoot 28fps、tick39 真池 5 StarProjectile 五速度、rotation 速度 [.05,.1] 互异、左绕盾/右不绕、tick61 清 ShotActive+rate12、初始五边星全部离池; Digger state32/Underground/helmet100/pickaxe/速度/foley_digger、真 snapshot reach、真 PEA 穿过隧道无伤; x=9.5 -> RISING pc130 alt-120/cue dirt_rise+wakeup+OneShotReanim、anim_drill 20fps; pc30 alt20/anim_landing; pc0 STUNNED pc350 anim_dizzy12、shadow 恢复、Ground 可达; 350 tick 后 WALKING right .12 anim_walk 真 X 增加。

## 8. 已知边界 / residual

- Digger 的 PARTICLE_DIGGER_TUNNEL 附着粒子原残留已在 r152 修复（spawn attach/逐 tick 跟随/RISING·LoseAxe·死亡立即 detach，见 §10 与 docs/DIGGER_TUNNEL_PARTICLE_R152.md）；本行保留作历史指示。
- Z_17 melee 增 bodyTop=30 纯数据补全 (现有源码证据已在 melee; 仅 Starfruit 角度/Y 中心使用); 未改 Z_17 其它逻辑。
- 未改 4-4 schema / LevelRuntime 奖励 / Store / Taco; 未打开/改 4-6 JSON; 未 git commit。


## 10. Round6 r152 — attached DIGGER_TUNNEL lifecycle fixed

- The §8 DiggerTunnel dust residual is now fixed: attached particle follows the actor (SystemMove/Translate on live anchor X+60,Y+100), immediately dies on TUNNELING→RISING / DiggerLoseAxe / death/removal (PrepareForRemoval + _ExitTree), no spawn world event; world DIGGER_RISE at X+60,Y+118 on both rise paths verified as real ParticleEffectNode.
- Final: Core full **1828/0** (includes concurrent RAKE tests; W4SplitStarDiggerR150Tests **18/18**), R151 real window 4:3 **49/0** / 16:9 **49/0**, digest tick=1085 (same both windows: spX200 spMuzzle61.6 frontHealth0 backHealth0 starX280 diggerX100 diggerState37), validate crossIssues0, CoordinateGate 187 files PASS, LevelIdGate 168 files PASS, selftest **239/0**, build 0 errors.
- NEW screenshot r151_{43,169}_digger_tunnel_attached_following.png; new doc docs/DIGGER_TUNNEL_PARTICLE_R152.md (contains honest remaining Digger residuals: DrawShadow +5/+17/+14 branch; RISING draw clip; mRenderOffset7 compression; dying mHasObject IsWalkingBackwards branch; surprise reanim position-equivalent).
- Files changed this round: src/Actors/World4Digger.cs, src/Presentation/Actors/PlantZombieActors.World4R150.cs, src/Presentation/Actors/PlantZombieActors.cs (PrepareForRemoval call only), src/Dev/R151SplitStarDiggerProbe.cs, tests/.../W4SplitStarDiggerR150Tests.cs, docs. No commit; other agents' RAKE/Fog files untouched.


## 11. Round8 r153 — independent review3 Digger/Yeti fixes

- R3-V1 fixed: Z_18 shadow data OffsetX=2.0, BackwardsOffsetX=-1.0, OffsetY=105.0 (with visual root 15,-8 => forward X+17,Y+97 / backwards X+14,Y+97); bridge + house-entry now pass ZombieAttackRules.IsWalkingBackwards(state); real R151 STUNNED/WALKING shadow items (X+14,Y+97) PASS.
- R3-V2 fixed: ApplyVisualState Digger RISING/RISE_WITHOUT_AXE pc>20 ClipBottomLocal=121+altitude (entry pc130 alt-120 =>1; pc30=>141; pc20=>null); real R151 PASS.
- R3-V3 fixed: ApplyMindControlPose opposite = ZombieAttackRules.IsWalkingBackwards(State) for non-dancers (dancer special preserved); full Sprite.Scale.X=-base, Position.X+=90*base. Real R151 Digger 33/36/37 and R160 Yeti 91 (+ MC) scale -1 posX105.
- R3-01 fixed: ActorSimulation board edge x>850 IsWalkingBackwards always DieNoLoot; Core MC Z_01 + Digger + MC Yeti no LootRequest/RNG delta.
- R3-02 fixed: WalkerComponent both direction sites (and BloverBalloon/Pogo) use IsWalkingBackwards OR; MC running Yeti moves right (Core + real R160 x300.697->301.437).
- R3-03 fixed: HasAttachedTunnelParticle no longer checks IsAlive, persists through Dying until RemoveRequested; dying mHasObject branch added to DiggerComponent.IsWalkingBackwards. Core + real R151 (fourth Digger death guard 321) PASS.
- Final: Core **1836/0** (our classes 21+10), R151 **60/0** both windows (digest tick1408), R160 **47/0** both windows (isolated APPDATA), validate crossIssues0, gates 187/168 files PASS, selftest **239/0**, build 0 errors. Details docs/DIGGER_YETI_REVIEW3_R153.md. Remaining honest: renderOffset7 compression, surprise world-equivalent, tunnel dust pixel-mask UNVERIFIED.

## 9. review1-fix-actors-visible (r151) — F-02 / F-04 / BACK_PEA×Torchwood 已修

- 本段 supersedes §7 的旧计数：Core 全量 **1811/0**（含其他 agent 并发测试）；W4SplitStarDiggerR150Tests **17/17**；R151 真窗 4:3 **39/0**、16:9 **39/0**，两窗 DIGEST 同为 tick=881 spX=200 spMuzzle=61.6 frontHealth=0 backHealth=0 starX=280 diggerX=100 diggerState=37；validate crossIssues=0；CoordinateGate 185 files PASS；LevelIdGate 166 files PASS；1-1 selftest **239/0**；build 0 errors。
- F-02：ZombieAttackRules.IsWalkingBackwards + ZombieBodySpan.From(instance) 统一镜像（Digger 33/36/37 → 42..70；普通 mindcontrolled → 42..84），snapshot / 全部 target / projectile / area / mower / coin / magnet 自动受益；GetWorldBodySpan、legacy IActorHost BodyForTarget、Squash facing/lead、ZombieMeleeRules 同步修正。
- F-04：StarTargetRules.FindStarFruitTarget rectY = BodyTop + (int)(Y + BodyTopOffset − Altitude)，rectX/width 用镜像 span。Pogo alt55 例 13.4° 不再误索敌；PogoBreak BodyTopOffset17 有专门边界测试+真窗 PASS。
- BACK_PEA×Torchwood：BattleProjectile.IsTorchwoodPeaType（PeaProjectile true；Snow/Fire/Spike false）；ApplyTorchwoodConversion 按类型而非 id/motion；BackwardsFirePeaProjectile 分支复活（FIRE_PEA、Motion Backwards、dmg40、flags 随 fireResistant）；FirePeaProjectile.ReanimOffsetX/ReanimMirroredX 与 LevelScene.SyncFirePeaNodes 实现 −25+80=+55、Y−25、Scale(-1,1)，ResolveDraw 同步。真窗 back 转换 tick846 / 前向 control tick881；活视觉 FirePea anim_all 3 parts @ (265.3903,155.7)= (X+55,Y−25), Scale(-1,1)。
- 完整细节（行号、公式、探针数值、改动文件）见 docs/SPLITSTAR_DIGGER_REVIEW_FIX_R151.md。


## 12. Round9 r164 — independent review4 R4-01/R4-02/R4-03 fixes

R4-01 ApplyBurn !mHasHead/Yeti generic PHASE_ZOMBIE_BURNED 300-tick branch (no charred, no AshDeath, no rate RNG; Step countdown then DieWithLoot); R4-02 DieNoLoot StopZombieSound (Digger/Jack/Dancer group) + BobsledDie; R4-03 Bobsled MoveAndIce/TickCrashing IsWalkingBackwards MC rightward. Details docs/W4_REVIEW4_BURN_DIENOOT_BOBSLED_R164.md. New Core class W4BurnDieNoLootBobsledR164Tests 6/6; full Core 1846/0; build0; validate crossIssues0; gates PASS 187/168; selftest239/0. No commit; 真窗未跑。


## 13. Round11 r165 — independent review5 burn fixes

R5-01 balloon shared IsBurnedPhase/IsAlive false; R5-02 dying immediate DieWithLoot + area/row/mower Dying flag paths + RemoveColdEffects; R5-V1/V2/V3 burned black body+shield, limb particles stepping, health overlay visible, Dancer hold/Age, ice cleanup, eating door-arm pose. Full details docs/W4_REVIEW5_BURN_R165.md. Verification: build0; Core 1851/0; R164BurnReview5Probe 33/0 both windows; validate crossIssues0; gates 187/168 PASS; selftest239/0. No commit. Residual MOWER_CLOUD asset absent (Puff reanim emitted).


## 14. Round13 r166 — independent review6 R6-V1/R6-01/R6-02/R6-D1 fixes

OneShotReanimEffect definition binding fixed (Puff/Digger_rising_dirt/Zombie_surprise real nodes now draw); full MowDown Puff predicate for alive special types; mower gates EffectedByDamage(127)+!IsTangleKelpTarget+Boss; DropHead/Arm/Helm/Shield before immediate DieWithLoot with bridge sync; decoded mower_cloud particle system merged from MowerCloud.xml.compiled. Verification: build0; Core 1856/0; R164BurnReview5Probe 41/0 both windows; validate crossIssues0; gates 188/169 PASS; selftest239/0. No commit. Details docs/W4_REVIEW6_ONESHOT_MOWER_R166.md.


## 15. Round16 r167 — independent review7 fixes

R7-V1 OneShot PLAY_ONCE frame position now elapsed*rate/100*(N-1)/N (N=9 Puff samples 37/50/60/70=3.9467/5.3333/6.4/7.4667, lifetime75); R7-01/D1 mower READY headless/Bungee gate + Balloon overlap>20; R7-02 newspaper DropShield rip+surprise; R7-D2 Catapult/Zamboni MowDown explosion special (catapult_explosion imported 6 emitters + 3 image mappings + pole_damage texture from research). Verification: build0; Core 1860/0; R164 probe 48/0 both; validate crossIssues0; gates189/170 PASS; selftest239/0. Details docs/W4_REVIEW7_ONESHOT_MOWER_R167.md. No commit.


## 16. Round18 r168 — independent review8 newspaper surprise fixes

MowDown newspaper puff DropShield(0) no longer draws a visible Zombie_surprise (same-tick AttachmentDie), keeps rip+shield particle; normal Newpaper shield break / death DropShieldAtDeath / ShieldOnly break now emit visible Zombie_surprise at raw (actor.X-11, actor.Y) without VisualRootOffset via ReportNewspaperSurprise. Verification: build0; Core 1863/0; R164 probe 52/0 both windows; validate crossIssues0; gates189/170; selftest239/0. Details docs/W4_REVIEW8_NEWSPAPER_SURPRISE_R168.md. No commit.


## 17. Round19 r169 — attached follow for normal Newspaper surprise

Normal three DropShield paths emit ActorEvent.OneShotReanim with Attached:true; Actor tracks and syncs these nodes after raw Position updates, OneShotReanimEffect follows actor.X-11,actor.Y each tick, keeps 125tick lifetime, frees on source disappearance. Ordinary OneShots (Digger dirt/surprise, Puff) remain non-attached and static. Verification: build0; Core 1864/0; R164 probe 56/0 both windows; validate crossIssues0; gates189/170; selftest239/0. Details docs/W4_ROUND19_ATTACHED_SURPRISE_R169.md. No commit.


## 18. Round20 r170 — independent review9 R9-V/V2/M01 fixes

BeginDeath invokes IActorHost.AttachmentReanimTypeDie(handle,"Zombie_surprise") before StopEating/DropShield; bridge calls Actor.KillAttachedOneShotReanim -> OneShotReanimEffect.ReanimationDie (hide, RemoveChild, QueueFree immediate; zero nodes at death tick). Lethal HitsShieldAndBody shield-break no longer emits transient surprise; ordinary 51-tick MowerSquash path still emits its DropShield(0) attached surprise until actor removal. Z_06 actors.json gets verified generic LawnMoweredZombie mowerSquash (8 frames/101 updates/51 ticks); mower Running pass skips the READY-triggered handle same tick -> no double dispatch/killsDelta1. Verification: build0; Core1867/0; R164 probe63/0 both; validate crossIssues0; gates189/170; selftest239/0; capability current; golden30/0. Docs W4_REVIEW9_ATTACHED_DEATH_MOWER_R170.md. No commit.


## 19. Round22 r171 — independent review10 R10-M01/D1/V1 + R10-M02

Newspaper ordinary MowDown T immediate DropHead(0): BeginMowerSquash sets HeadDropped/pending; ApplyDamage consumes pending and reports HeadDropped + zombie_died limbs cue at T; presentation uses DamageStates newspaper head particle (ground90/angle150) + glasses extra, not generic MowerSquash head. T+51 Complete only Arm: MOWERED arm params with WithImage(reanim/Zombie_paper_leftarm_lower.png) override; no second head; eating StopEating shared RNG now allowed on mowerSquash path. Mower combat rewritten to one ordered Idle-or-Running snapshot pass, no revisit of earlier READY-skipped headless; phase guard for Finished selftest. Verification: build0; Core1869/0; R164 probe68/0 both windows; validate crossIssues0; gates189/170; selftest239/0; capability current; golden30/0. Docs W4_REVIEW10_NEWSPAPER_MOWER_R171.md. No commit.


## 20. Round24 r172 — independent review11 R11-O1/O2 all-type MowDown

Source table enumeration: normal branch23 rows all now mowerSquash-complete (add Z07,Z08,Z09,Z10,Z11,Z14,Z22,Z27..Z32; type image overrides; fix Z12/Z15/Z17/Z18/Z19 images); only 7 excluded rows remain null (Z13,Z21,Z23,Z24,Z25,Z26,Z33). Balloon/Pogo T DropHead immediate with real ds head+extras (BalloonHead+hat+propeller; PogoHead+glasses), PogoBreak clears HasObject/alt and phase restored Dying; newspaper unchanged. Mower normal armor pre-clear DropShield(0)/DropHelm(0) before damage (fixes Z32 Tallnut helmet2200). Verification build0; Core1874/0; R164 probe71/0 both windows; validate crossIssues0; gates189/170; selftest239/0; capability current; golden30/0. Docs W4_REVIEW11_ALLTYPE_MOWER_R172.md. No commit.


## 21. Round26 r173 — independent review12 M12-01 mower shield_hit + Ladder RNG + Dancer-z

Normal Mower skips TakeShieldDamage shield_hit foley/state (Z07 READY T cue exact [mower,mower_splat]); ordinary shield damage still shield_hit. Ladder DropShield->DetachShield StartWalkAnim(0) PickRandomSpeed+Rand(2) modeled for non-eating; no RNG if eating; Core hash matches. Dancer DropHead z = actor ZIndex-1 (source mRenderOrder-1), normal heads/arms remain +1; true-window 20 vs21. Verification build0; Core1876/0; R164 probe72/0 both; validate crossIssues0; gates189/170; selftest239/0; capability current; golden30/0. Docs W4_REVIEW12_MOWER_CUE_ZORDER_R173.md. No commit.


## 22. Round28 r174 — independent review13 R13-D01/M01/V01/M02

RollWalkAnimation always consumes Rand(2) even walk=null (Ladder; OnSpawn guards keep routed spawn RNG unchanged); independent cloned RNG Core oracle + true-window Scene J two-draw hash passes. Snorkel PlayDeathAnim-only DieNoLoot gated !mowerKill; Walking/IntoPool mower get 51-tick squash (Core + Scene K; head snorkle_head + generic arm, 2 cues). Dancer/Backup high-offset body slot4 (24); Dancer DropHead slot3 (23) > ordinary body21/head22/all plants20 and < own/Backup body24; Core pure slots + Scene G mower & Scene I normal death with real old/new plants pass. Verification build0; Core1878/0; R164 probe79/0 both; validate crossIssues0; gates189/170; selftest239/0; capability current; golden30/0. Docs W4_REVIEW13_RNG_SNORKEL_DANCERZ_R174.md. No commit.


## 23. Round30 r14 — independent review14 cross-layer RowBandZ expansion

New Core RowBandZ stride100: ice-10/crater-6/grave-3<plant0<ordinary body10<head11<Dancer head12<body13<arm14<hit45<projectile50<mower60<particle70<dust75<health80/82<highest85<next-row ice90. Backup ordinary (SetRow offset4); only Lead Dancer high. Level seam HighestBoardZ590/CursorPreview591/TopUi592. R14-T1 IntoPool Core fixture now asserts puff (EnteringPool), Walking 51-tick retained. Core1878/0; R164 80/0 both incl Scene L real P18/projectile/mower/hit/plant/Backup effectives; R131 matrix 4:3 103/0; selftest239/0; golden30/0; gates190/171; capability current; validate crossIssues0. Docs W4_REVIEW14_ROWZ_EXPANSION_R30.md. No commit. Older R124/R134/R139/R120/R60/R92 numeric visual probes not yet migrated (disclosed).


## 24. Round31 zfix — legacy numeric-z probes migrated to RowBandZ

15 old `src/Dev` probes mechanically migrated to RowBandZ stride100 (R124/R134+More/R139Sections/R120/R60/R92/AshR40/R116Snorkel/R118ResidualB/R122Approx/R122Vehicles/GraveRiseR65/PlantsR24/R156); no production/test change, no assertion deleted. R134 101/0, R139 160/0, R120 50/0, R60 54/0, R92 19/19 (4:3; 16:9 fixed-ROI pixel check not wide-aware), AshR40 43/0, R122Approx 40/0, R122ZombieAnim 164/0, R156 33/0, PlantsR24 169/0 — all both windows where applicable. Main regression both windows: R164 80/0, R131 103/0 (16:9 rerun green), R151/R160/R161/R162/R163/R159/R141Fog/R142/R127/R155/R153 all 0 fail (26 runs, 780/window). Still red = 4 pre-existing non-z stale probes: R124 P3 2 (natural landing x=289.359 → legitimate Look; old "too far left" premise stale), R116Snorkel 7, R118ResidualB 7 (old 3-1 picks not in current pool), GraveRiseR65 1 (non-z geometry subcheck). Baseline: build0; Core1878/0; gates190/171; capability current; validate crossIssues0; selftest239/0; golden30/0. Docs W4_REVIEW14_ROWZ_EXPANSION_R30.md (Round31 section). No commit.


## 25. Round32 — 4 remaining old red visual probes triaged (worktree, no commit)

R124 58/0×2: P3 natural landing x=289.359 right=351.359>=facingAnchor320 range28.64<=70 -> source (Plant.cpp:1454-1465) targets; asserts StateLook landingAim290 / look timer 80->72, x=300 lock290, PRE_LAUNCH re-aim301. R116Snorkel 74/0×2: P_20/P_23 implemented; routed40 with 3-4..3-10 yes and 5-1..5-10 pending; row0 THREEPEATER 3 shots [1,0,0] (J05 edge comp); eating-window wait up to 250t for first hit (observed 101t, plantHp300->148, snorkHp270->250); 3-4 routed after Award; Dave skip before 3-1 chooser. R118ResidualB 19/0×2: fixture 3-1 -> routed 3-4 (first pool offering TANGLE_KELP; 3-1 17 pool no longer has it), Dave skip; same assertions. GraveRiseR65 64/0×2: expectedY -40 -> -30 per Zombie::GetPosYBasedOnRow 8006-8031/RiseFromGrave 8196. R92 16:9 still 18/1 fixed-4:3-ROI pixel check (unchanged; 4:3 19/19). Baseline: build0; Core1878/0; gates190/171; capability current; validate crossIssues0; selftest239/0; golden30/0. Docs W4_REVIEW14_ROWZ_EXPANSION_R30.md Round32 section. No commit.


## 24. Round34 r15 — TOP particles / Intro10 / house / zombie-effect bands

TOP planting/pool/trail/mallet layers now TopParticleLocal586→eff591 (root sod layers591); Actor.ParticleCanvasZ maps TOP/FOG/legacy44/45 to TopParticle591 with ZAsRelative=false; actors.json TOP fields400000, Fume cloud307000→row Particle70, chew305000→row Projectile50. Intro10 projectile RowBandZ.Projectile(5)=550/eff555; overlay foreground lifted above board preserving relative order; measured selftest shooter305/maxActor515/proj555/foreground591 PASS (31/1 only old live-shadow fail). House winner HouseEntryZombieSlot5 rel205/eff210 hidden+visible; door Grave(3)+2 rel299/eff304. ZombieEffectZ restored PoolSplash/Dolphin/Snorkel/Tangle target/Digger/Pogo/TallNut/mindcontrol/tire/explosion/puff-mower to ordinary ZombieLimb11/DancerArm14; attached ice release/smoke offset0 body; true particle70 kept for plant layer. Core1878/0; R164 85/0 both incl Scene M TOP Powie/house/door; R131 4:3 103/0; Intro selftest measured z PASS; 1-1 selftest239/0; golden30/0; gates190/171; validate crossIssues0; capability current. Docs W4_REVIEW15_TOP_HOUSE_EFFECTZ_R34.md. No commit. R134/R107 updated statically not rerun; no visible Intro10 screenshot.


## 25. Round36 r16 — review16 Powie TOP / strict Fog seam / Dancer puff

ExplosionFx.SpawnPowie source TOP400000→Actor.ParticleCanvasZ591 + ZAsRelative=false; R164 Scene N real1-5 conveyor Explode-o-nut hit nut id1 guard17 powie rel591/eff591 PASS. LevelLayerZ strict seam board590<TopParticle591<CursorPreview592<Fog/Storm593<TopUi/Hud594; R164 Scene P real4-1 fog StageHasFog true opacity200 topEff591<preview592<fog593<topUi594 PASS. ActorSnapshot.IsDancer; mower puff Dancer +2 slot15 eff220 / cloud +1 slot14 eff219 > Dancer body213/eff218/arm214/eff219; ordinary 12/11; R164 Scene O PASS. Core1878/0; R164 88/0 both; R131 4:3 103/0; selftest239/0; golden30/0; gates190/171; validate crossIssues0; capability current. Docs W4_REVIEW16_POWIE_FOG_DANCER_R36.md. No commit. Old probes PlantsR24/PuffFume60/Night54/Scaredy61/R107 crater/R120 seam not updated (disclosed).


## 26. Round37 — old probe expectations synced to R16 seam/z

Only old src/Dev probes touched (no prod/test, no commit; base 2e68e5a). PlantsR24 169/0×2 (Powie 45→LevelLayerZ.TopParticle591+!ZAsRelative; chew 44→RowBandZ.Projectile(row)=150 both paths). PuffFume60 4:3 48/1, 16:9 41/8 (muzzle→591, FumeCloud→RowBandZ.Particle(4)=470; remaining pre-existing non-z FadeOut + known non-wide pixel). NightPlantsBR54 42/4 both (ice_trap→591; four non-z R16-D02 fails unchanged). ScaredySporeR61 34/0 4:3, 28/6 wide (muzzle→591; known wide pixel). R107CraterHouse --case=all 34/0×2 (crater row RowBandZ.Crater(i); preview row RowBandZ.Plant(r); wide t0 State.Y 250). R120 50/0×2 (seam 590/591/592/593/594; boardMax≤TopParticle; band-top==TopParticle). R139 160/0×2 (same seam). R134 101/0×2, R141Fog 67/0×2, R131 103/0×2 (16:9 rerun). Baseline build0 Core1878/0 gates190/171 capability current validate crossIssues0 selftest239/0 golden30/0. Docs W4_REVIEW16_POWIE_FOG_DANCER_R36.md Round37 section.


## 26. Round38 — non-z old-probe triage; FadeOut product fix

Verdicts: chill1999/1899, frozen exact-X (combined failure only chilled1900), P16 hits2, Doom row0 ash=False are old expectation errors per source plant-before-zombie counter decrement and circle/GetZombieRect geometry; added Core evidence tests (1999 to1899, exact X; row0 y50 dy255>250 miss, only row2/3 hit). PuffFume FadeOut active0 WAS product bug: source CrossFade always allocates target fade emitter even with zero source particles; target systemDuration50 keeps system alive. ParticleEffectState _crossFadeHoldTicks fixed; Core test active49-51 ticks zero particles PASS. Real-window PuffFume60 4:3 now crossfades1 active1 (still48/1 only because Round37 probe asserts active==0 — ask probe agent revert). Core1881/0 (+3 facts), build0, validate crossIssues0, gates190/171, selftest239/0, capability current, golden30/0. Docs W4_ROUND38_NONZ_TRIAGE_FADEOUT_R38.md. No commit.


Probe-agent addendum (Round38): ScaredySporeR61/PuffFumeR60 captures are now wide-aware (DisplayServer.WindowGetSize check + ShotRect content→shot via WidescreenLayout.ContentOffset & shot.Width/visible.X; applied to Puff age30, Scaredy age30/age75, FumeCloud ROI). PuffFume FadeOut assertion restored to active>=1 after concurrent product `_crossFadeHoldTicks` fix. Final both-window: Scaredy 34/0×2, PuffFume 49/0×2, NightPlants 42/0×2 (1999/1899, P16 hits2, in0 alive270). Baseline Core1881/0 (+3 concurrent facts), gates190/171, selftest239/0, validate crossIssues0, golden30/0. See W4_ROUND38_NONZ_TRIAGE_FADEOUT_R38.md follow-up.


## 27. Round40 — review17 FOG+1 AboveFog + CursorPreview/TOP tie

Seam: HighestBoard590 < TopParticle591 == CursorPreview591 (PlantPreview earlier sibling) < Fog/Storm593 < AboveFog594 < TopUi/Hud595. Actor.ParticleCanvasZ maps source FOG+1/>=500000 to AboveFog594 (Plantern P26 500001 rel/eff594 ZAsRelative=false > Fog593), TOP400000/legacy44/45 stays TopParticle591. R164 true4-1 PCZ400000=591 PCZ500001=594, previewIndex4<EntityRoot8, dirt591=Fog? <Fog593, Plantern handle147 eff594. R164 89/0 both; R131 4:3 103/0; R141Fog 4:3 67/0; Core1881/0; selftest239/0; golden30/0; gates190/171; validate crossIssues0; capability current. R134/R139/R120 seam static updated not rerun. Docs W4_REVIEW17_ABOVEFOG_PREVIEW_R40.md. No commit.


## 28. Round43 — close Round19 four probe debts (probe-only)

R151 digger_rise z → ZombieEffectZ(dz)=411 & actor+1: 60/0×2. R119 zh-Hans: ReachBattle clicks Dave first-501 (lines=5) → Battle; also re-seek 2600/3500 by DaveShift (eff tick restored) and nearWhite=neutral placeholder white only: 61/0 4:3, 80/0 16:9. R127: added settled-viewport waits before & after SelectBattleCard (Intro→Battle and HUD selected-packet repaint races; geometry asserts unchanged): final 11/11 runs 189/0 (5×4:3 + 6×wide incl smoke), pre-fix stress 169_2 188/1 recorded. R139: CoverTest wide oracle excludes dynamic FPS/TPS ROI x<200,y>=600 only (4:3 mask empty; thresholds/z unchanged): wide 5/5 & 4:3 3/3 all160/0. Baseline build0 Core1881/0 gates190/171 capability current validate crossIssues0 selftest239/0 golden30/0. Docs W4_ROUND43_VALIDATION_DEBT_R43.md. No commit.
