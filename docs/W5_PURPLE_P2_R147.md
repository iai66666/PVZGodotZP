# W5 紫卡 Phase2 — CATTAIL + GOLD_MAGNET（R147）

> 基于 R146 commit 63f2da9，未commit。P2两株已实现并可种、可用；P3 COB_CANNON / IMITATER **未动**（仍dataOnly）。**P1遗漏的 GloomCloud / WinterMelonImpact 专用粒子本轮未接**（时间用于稳两株核心与 Spikerock1280真窗补验），见末节。证据：`work/w5-research/r147-purple`。

## 结果速览

- P44 CATTAIL: 实际 LilyPad 上升级替换（pool×）、全行+飞行优先锁敌、单周期双发、独立 homing projectile target-only碰撞、无shadow、视觉/射击动画已真窗验证。**800×600与1280×720 P2 probe均13 PASS/0 FAIL**。
- P46 GOLD_MAGNET: 新goldMagnet组件状态机 READY→SUCKING(anim_attract)→CHARGING→READY，5槽吸钱、过滤、非计分直接到账、coin cue、coin item图与1.0缩放均已真窗验证；**800与1280同一probe 13 PASS/0 FAIL**。
- P47 R146遗留补验：1280真窗真实 Gargantuar Z24 SMASH Spikerock → Garg扣血（观测总−80，其中含反伤20）且rock450→400、攻击重启并存活；HP300→hidden bigspike3 only、HP150→hidden bigspike3+bigspike2。**R147SpikerockProbe 1280: 5 PASS/0 FAIL**。
- 最终门禁：Build0 errors；Core **2047/0**（+4 R147 tests）；validate-data exit0（plants49 projectiles **15**）；LevelScene selftest **239/0**；CURRENT_CAPABILITIES重新生成（plants implemented **47/49**，余P48/P49）。

## CATTAIL（P_44）

### 放置
- ActorPlacementDefinition新增 `upgradesUnderPlant`；Cattail data `placement:{requiresWater:true,hostsPumpkinWithoutLilypad:true,upgradeFrom:"LILY_PAD",upgradesUnderPlant:true}`。`upgradeFrom`必须用实际legacy `LILY_PAD`（非计划缩写LILYPAD；第一次真窗因此CanPlant false，已修）。
- `PlantPlacementRules.CanPlant`新可选 `upgradesUnderPlant/underPlantLegacyId`：只在waterCell、hasUnder、无normal且under legacy匹配时接受；land/empty/normal占用/错base拒绝。`LevelRuntime.Battle.CanPlantSeedAt` 在普通规则前读取；`TryPlant`优先从under slot取upgradeBase，Shovel式移除LilyPad后同格Spawn Cattail（最终only P44 normal），pumpkin slot不动；R146普通normal升级路径保留。

### 数据与视觉
- P44 status implemented，Cattail reanim bodyIdle anim_idle、shoot anim_shooting start24/end39/frameCount16、rate30、counter50、origin mX+20,mY−3；bodyRate10..15、blink anim_blink5f body anim_face；**无shadow**；现有pool floating继续由原presentation处理。
- `shoot.shotCounters:[19]`→elapsed ShotTick31（不是counter1）；`holdShotAfterRelease:true`让16f@30 clip完整；`extraLaunchCounter:50`。
- plants.json CATTAIL projectile同步改为`CATTAIL_SPIKE`，否则DataCrossValidator plant.projectile.mismatch。

### 选敌/双发/homing
- `ShooterComponent`新增 `extraLaunchCounter`：在UpdateShooter的AttackCooldown==50且 `TryGetCattailTarget` 有目标时再StartShot（独立generation/动画），不改Repeater的burst/secondary逻辑。主Cooldown<=0时有全行目标才StartShot，无目标不空开动画。真窗spawn ticks [31,127,177,271,321]：primary→secondary间隔96（86..100随reset），secondary→下一primary间隔50，然后重复；即每约136..150 tick周期两发（不是每秒两发）。
- `ShooterComponent` homing目标检查走host新 `TryGetCattailTarget`；`ActorSimulation.ReleaseShot` 对Motion.Homing在pending tick(fire frame)再选目标：有→`SpawnHomingProjectileRequest` + Shot/cue；无→本次空放，不生成弹/不播throw，但仍走完clip/清pending（source counter19 target missing行为）。
- `ActorSceneBridge.TryGetCattailTarget`：不论row；只 `EffectedByDamage(flags=11)`；权重 = −Distance2D((actor.X+40,actor.Y+40), zombieRect中心)+flying?10000:0；strict `>`保留board顺序平局首个；zombieRect中心用 X+Body/2，Y−Altitude+BodyTopOffset+57.5。
- 新 `ProjectileDefinition` actors.json **CATTAIL_SPIKE**（保留Cactus SPIKE不变）：family spike、motion homing、damage20、speed2、rangeFlags11、image images/ProjectileCactus.png、fireCues ["throw"]。`ProjectileMotionKind.Homing=6`。
- 新 `HomingSpikeProjectile : SpikeProjectile`（SpikeProjectile取消sealed；复用左伸25/右40、ground shadow、spike splat none、原图像）。`ActorProjectileRequest.TargetHandle` 经LevelRuntime.Host传给工厂；初始velX2 velY0。
- `LevelRuntime.UpdateProjectiles` 每tick先为Homing检查锁定handle：只有仍alive、EffectedByDamage(range)才 SetTargetCenter；失效 ClearTarget不重选。`AdvanceMotion`: AgeTicks++；朝向目标单位向量* (0.001*AgeTicks)累加到速度；总速度normalize回2；rotation=−atan2(vy,vx)；X/Y+=v；ShadowY+=vY；Row=PixelToGridYKeepOnBoard。
- 碰撞只为该锁handle：要求 target zombie alive/EffectedByDamage；`zombieTop < Y < zombieTop+115`（strict）且水平GetRectOverlap（left X−25,right X+40——Spike家形状）。不与任何其他zombie交集、无torchwood转换、其他projectile路径不动。目标死亡/失效后沿既有速度飞出边界正常Die。
- 真窗800/1280：3-1 pool，LILY_PAD→CATTAIL成功并旧LilyPad消失；空水池/陆地直接种Cattail均false；同时放普通Z01(row4,x620)与气球Z17(row0,x700，Flying=true)，第一发TargetHandle=气球，速度稳定2.000、跨row命中气球−20、普通Z01血未变；双发间隔与上述匹配。截图 `p2-1280/A_cattail_upgrade.png`,`A_cattail_homing.png`。

## GOLD_MAGNET（P_46）

### 数据/视觉
- P46 status implemented；GoldMagnet reanim bodyIdle anim_idle（GoldMagnet.json 17 textures），bodyRate10..15，blink anim_blink3f body anim_face，shadow默认(-3,51) scale1、height0；**非nocturnal、无plantSleep**；placement.upgradeFrom MAGNET_SHROOM。
- 组件 factory新 `"goldMagnet"`→GoldMagnetComponent，KnownComponentTypes 50→**51**（测试pins更新）；whitelist参数 maxItems5/suckRateFps12/suckAnimationFrames31/timedEventTicks40/chargeMinTicks200/chargeMaxTicks300/idleRateFps14/cue magnetshroom/coinCue coin_collected/suckBlendTicks20。
- `PlantZombieActors.World4R155.cs`扩展：GOLDMAGNET SUCKING以tick-driven body播放`anim_attract`（31f@12，blend20）；结束时恢复idle@14；`OnSimulationTick`每100Hz执行一次Advance（仅SUCKING），coin item用现有MagnetItem slot渲染，新增 SilverCoin/GoldCoin/Diamond图像`reanim/coin_silver_dollar.png`,`reanim/coin_gold_dollar.png`,`reanim/Diamond.png`，并scale=1.0（装备仍0.8）。截图1280 `B_goldmagnet_attract.png`/`B_goldmagnet_coins.png` 实际可见吸金磁、银/金/钻石三张item图。

### 状态机 / 过滤 / 到账（GoldMagnetComponent）
- 新组件0/1/26/27同原状态数值。OnSpawn State=READY(1)，5空槽，awake。每tick普通状态timer递减。
- READY/else：先 `AnyAboutToSuck`（其他alive、非NotOnGround植物、has goldMagnet、State==Sucking且进入动画<0.5s≈50tick；自身排除）→true则**不抽Rand50**；false则每tick无条件共享RNG `NextBelow(50)`一次（即使无coin），==0且`FindClosest`非空→`GoldMagnetShowBankRequest` (fade=1000)、State=SUCKING、记录动画起始elapsed0、清事件标记；不抽其他随机。
- FindClosest只取host live `_coins`（sun是独立_suns永不入候选）：非Collected、非FromPresent、Age>=50、Kind Silver/Gold/Diamond；中心Distance2D((actor.X+40,actor.Y+40),(coin.X+30,coin.Y+30))；strict `<`保持creation order首个；不设范围限制、不重选后延迟。
- SUCKING每tick先执行物品运动再状态机：每槽向 `(actor.X+DestOffsetX, actor.Y+DestOffsetY)`；距离<20→按item18/19/20映射 Silver1/Gold5/Diamond100→host直接到账、发coin_collected cue、Reset槽；否则`t=clamp((30−dist)/30,0,1); speed=.02+.03*t; Pos += vector*speed`，保留 seeking。
- elapsed==40（ShouldTriggerTimedEvent 0.4s近似，按100Hz）：只触发一次 `magnetshroom` cue；`FillEmptySlots`循环填满空槽，每枚都重新FindClosest（前一枚已从live coins移除）：`GoldMagnetTakeCoin(id)`从_coins移除（非ScoreCoin，无钱包/计数/flight），槽Pos=coin.X+15/coin.Y+15；DestOffsetX=20+RandFloat(20)（20..40），DestOffsetY=RandFloat(20)（0..20）；itemType18/19/20。共享RNG顺序：coin Die/take后DestX、DestY，再下一枚。
- `_suckAnimTicksRemaining=ceil(31*100/12)=259`逐tick递减；动画完成且无在途item→State=CHARGING，`BodyAnimationRateFps=14`（PlayIdleAnim14等价），StateTimer=200+Rng.NextBelow(101)（200..300）；否则保持SUCKING等物品全部到齐。CHARGING仅当倒计时0→READY。
- Host APIs added IActorHost defaults + ActorSceneBridge delegation to LevelRuntime.Coins: `GoldMagnetCoins()` snapshot view、`GoldMagnetTakeCoin(id)`、`GoldMagnetCreditRequest(value)`、`GoldMagnetShowBankRequest()`。Credit：`_coinsCollected+=value`；非replay时`UserProfileStore.AddCoins(profile,value)`+Save，更新`_walletCoins/_coinsEarnedTotal`；replay不重复入账wallet（同ScoreCoin）。**不增加 `_levelCoinsCollected`、不增加 `_diamondsCollected`、不走ScoreCoin/coin flight**。
- 真窗800/1280（3-1）：GOLD_MAGNET空位不能种、先MAGNET_SHROOM再升级成功、旧P32消失、P46 awake READY5槽空。准备40t时3枚有效Silver/Gold/Diamond（age人工龄≥50）+随后FromPresent与Collected排除样本：等待107tick READY→SUCKING、bank fade起1000(观测999);捕获attract后到elapsed40触发一次magnetshroom，槽itemType恰为[18,19,20]，仅三枚有效coin从live列表移除，FromPresent/Collected样本仍留存，此刻wallet/CoinsCollected未变。物品到达日志 credit100→1→5（顺序按距离/路径），最终wallet 5000→5106、CoinsCollected0→106、LevelCoinsCollected0、DiamondsCollected0、coin_collected cue3；同tick后续到CHARGING(27) timer242（in200..300）rate14；242tick后回READY且wallet/collected不再变。

## R146 更正 & Spikerock1280补验

- **睡眠继承更正**：R146把所有升级新株都复制base的Sleeping/WakeUpCounter，导致day pool上升级GOLDMAGNET继承了催眠中的MAGNET_SHROOM而睡着。新增 `placement.inheritSleepOnUpgrade`，只P43 GLOOM_SHROOM数据true；TryPlant只在该flag为true时继承。Cattail/GoldMagnet不继承，真窗确认GoldMagnet awake。P43的R146行为保持。
- Gargantuar原`PlantStackRules.CanTargetPlant` IsSpiky白名单只含zamboni/pool/flowerpot，导致Garg路过Spikerock不SMASH（首跑仅被普通刺扣100血、state永0）。修：数据驱动的gargantuar组件加入允许；`ActorSceneBridge.SquishPlantsInCellRequest` 对Gargantuar：Spikerock走原有20反伤+SpikeRockTakeDamage50并restart，rock仍alive则挡住；rock死则fallthrough到CHEW cell squish；纯Spikeweed由Garg CHEW squish；非Garg仍保持原spiky skip。
- 真窗1280 `R147SpikerockProbe`：真实3-1种植升级、Z24在150,row1；在SMASH状态70 anim0.684、rock450→400、Garg总HP3000→2920（含反伤20，另有spike普通刺伤害）、AttackCount3、rock alive。随后真实actor状态/hidden集合：HP300 hidden=[bigspike3]（无bigspike2），HP150 hidden=[bigspike3,bigspike2]；截图`sr-1280/spikerock_hidden_hp300.png`,`...hp150.png`。5/0 PASS。

## 修改文件 / 测试

- 新增：`src/Actors/GoldMagnetComponent.cs`、`src/Dev/R147P2Probe.cs/.tscn`、`src/Dev/R147SpikerockProbe.cs/.tscn`、`tests/.../R147PurpleP2Tests.cs`。改：ActorDefinitions(placement flags)、ActorCatalog/KnownComponentTypes+factory、ComponentParameterRules、IActorHost、ShooterComponent、ActorSimulation.ReleaseShot、BattleProjectiles(+HomingSpikeProjectile、unseal SpikeProjectile)、ActorProjectileRequest、LevelRuntime.Host、LevelRuntime.Update、LevelRuntime.Battle、LevelRuntime.Coins、ActorSceneBridge、PlantStackRules、World4R155 presentation、PlantZombieActors sync/tick、actors.json、plants.json、CURRENT_CAPABILITIES两个生成产物。旧Core pins按实更新（plants47/bodyReanim47/shadows35/projectiles15/KnownTypes51，R87 shooter CATTAIL，Blink P44/P46并隔离GoldMagnet READY Rand50，dataOnly mutation fixture改COB_CANNON）。R146测试的剩余dataOnly改只P48/P49，其总数47。
- 新R147 tests(4)：P2 data/placement flags；Cattail under-placement仅接受匹配water under；homing projectile data/speed/rotation/strict vertical/no steering after target stale；GoldMagnet确定性host state machine（5槽、age/FromPresent/Collected过滤、40t事件、三值credits1/5/100、不增其他score、CHARGING timer范围/rate14/READY）。
- 末次完整Core **2047/0**；Build0；validate exit0 plants49/projectiles15；LevelScene selftest239/0；capabilities --write已更新。R147 P2 probe：800与1280都13/0 exit0；R147SpikerockProbe 1280 5/0 exit0。R146 P1 probe未在最终R147后再跑（R146更改仅sleep继承flag/data及Garg targeting，Core及R147两场景已测）；真窗只证实以上列出的场景，不是全关卡回归。

## 未完成/可commit判断

- **可先commit**：P2两株核心 + R146 sleep修正 + Spikerock1280补验已齐且Core/probe绿；无已知P2卡点。
- **未完成**：GloomCloud / WinterMelonImpact（及P3所需粒子）尚未提取接入；R146已明确列缺，本轮未新增。P3 COB_CANNON/IMITATER仍dataOnly未touch。
- 未产新P2存读档专项probe；GoldMagnet items是组件内存态/现有大存档未写midlevel（计划risk项），本轮未做。
- 未commit/未release。