# W5 紫卡高级植物 Phase1 — P0通用升级种植 + P1五株（R146）

> 未commit。范围严格：P0通用升级种植（仅普通单格替换）+ P1五株 TWIN_SUNFLOWER / GATLING_PEA / GLOOM_SHROOM / SPIKEROCK / WINTER_MELON。**P2/P3未做**：CATTAIL(P_44) / GOLD_MAGNET(P_46) / COB_CANNON(P_48) / IMITATER(P_49) 仍 dataOnly，Cattail(LilyPad)/Cob(双Kernel)特殊升级未实现；未跑actorforge覆盖数据。证据目录 `work/w5-research/r146-purple/`。

## P0 通用升级种植

- `ActorPlacementDefinition`新增 `placement.upgradeFrom`：五株分别 REPEATER→GATLING_PEA、SUNFLOWER→TWIN_SUNFLOWER、FUME_SHROOM→GLOOM_SHROOM、MELON_PULT→WINTER_MELON、SPIKEWEED→SPIKEROCK。空串=普通种子，不按actor/seed id硬编码。
- `PlantPlacementRules.CanPlant` 新可选 upgradeFrom/normalPlantLegacyId：已有normal时只接受匹配升级，空位升级/错base拒绝；普通种植路径默认参数保持旧行为。`FlowerPotRules` 新 IsUpgrade/NormalIsUpgradeBase：屋顶花盆上已有匹配normal允许升级；空位NeedsUpgrade，错base NeedsUpgrade；原有普通放置不变。
- `LevelRuntime.Battle.CanPlantSeedAt`读取placement传给土地/屋顶规则；`TryPlant`匹配确认后按源先移除旧normal（复用现有shovel式即时ActorSimulation.ApplyDamage Shovel；无loot/无铲子计数），再在原格生成升级后actor，满血；新卡扣费/冷却照常；失败不扣费。
- `TryPlant`升级后把旧base的Sleeping/WakeUpCounter继承给新actor（仅实际数据需要Gloom场景；实现为通用继承），为Fume→Gloom保留睡眠/唤醒态。
- 不做：Cattail从LilyPad替换、Cob双Kernel两格合并/保留花盆（P2/P3）；GoldMagnet替换仅数据未启用。

## P1五株实现

### P_41 GATLING_PEA
- 数据：status implemented、GatlingPea reanim、bodyIdle anim_idle、headIdle anim_head_idle、shoot anim_shooting start54 end92 frames39 rate38 counter100 layer=head、shadow/bodyRate(10..15→15..20)/blink(3f@15 attachTo=head anim_face) 与Repeater同族。
- 修正实际reanim结构：GatlingPea.json **没有anim_stem**；按源GetPeaHeadOffset 3673-3691 fallback到`anim_idle`，attachment.track与muzzle.track均用`anim_idle`，muzzle offset +34,-33；否则Spawn会因track缺失失败（真窗首跑发现并修）。
- `ShooterComponent`新数据参数`shotCounters`：本次Counter100下为[68,51,35,18]，转elapsed ShotTick[32,49,65,82]；`AdvanceShot`在salvo模式只按这些tick各挂一次 owed release，不走普通counter1 FireTick，不会多第五发。`holdShotAfterRelease=true`让同一射击clip持续；若慢render帧跨过下次salvo而上次pending仍在则先flush避免丢豆。旧shooter无shotCounters路径不变。
- 真窗2-1：升级替换REPEATER后实际四连发。`R146P1Probe` 两轮攻击16 PEAs，每轮第一发ticks=[71,88,104,121]（间隔17/16/17）后继续下一周期；每轮4的倍数；无额外第五发。实际伤害/RNG/冷却由原Shooter管线执行。

### P_42 TWIN_SUNFLOWER
- 数据：TwinSunFlower reanim，sunProducer params `{intervalMinTicks:2350,intervalMaxTicks:2500,sunValue:25,sunCount:2}`，bodyRate10..15、shadow同Sunflower；BlinkDefinition新增 `BlinkClipDefinition.AttachTrack` 可选 per-clip 轨道。
- `SunProducerComponent`新`sunCount`（默认1）：每周期只有一次reset（同原interval roll）、一次`spawn_sun` cue，然后连续两次 `SunRequest` 同value25/同 actor.X+offsetY；无额外RNG/间隔差异。
- Twin blink数据：ClipRoll2，anim_blink(5f, weight1, attachTrack anim_face)/anim_blink2(4f, weight1, attachTrack anim_face2)；`StartBlinkLayer`按当前clip的AttachTrack覆盖默认宿主轨道。其它植物单clip分支不变（Core Blink tests更新）。
- 真窗：替换SUNFLOWER后首个生产tick `rt.Suns`一次增加 **2个25** token（delta=2 count=2），视觉两个向日葵头/紫卡图标见截图。

### P_43 GLOOM_SHROOM
- 数据：status implemented；GloomShroom reanim、anim_shooting start43 end70 frames28 rate14 counter200；nocturnal/plantSleep继承原数据；shadow (-3,47) scale1.3；bodyRate10..15；blink anim_blink5f body anim_face。
- 复用`rowAreaAttack`组件，用新参数扩展（旧Fume默认保持单行/单次/原cloudTick）：`fireTicks:[74,102,130,158]`（对应mShootingCounter126/98/70/42→elapsed 74/102/130/158）、`cloudTicks:[64,92,120,148]`（counter136/108/80/52）、attackOffsetX/Y -80/-80、attackWidth/Height240/240、damage20、damageFlagsRaw2、damageRangeFlags9、hitCue splat、attackCue空。保留 `actor.Sleeping`早退及LaunchRate/Jitter/StartShot gate。
- Host新增`GloomAreaHasTarget`与`GloomAreaDamageRequest` + `GloomAreaDamageSpec`/`GloomAreaDamageFilter`：|zombieRow-sourceRow|<=1；EffectedByDamage(9)；GetZombieRect完整115px高/数据body span/Altitude/BodyTopOffset，与[-80,+160]²矩形严格positive overlap；按board顺序每个命中ApplyDamageToActor(20,flags2)并即时onHit(splat)。四轮各自独立伤害。
- 真窗2-1（night，Gloom awake）：升级替换Fume；对row0/1/2/4同时放僵尸，650tick内row0/1/2每个收到8次20（=两个完整4-burst cycle，每次只掉20），row4完全未受伤；四burst/cycle确认。无Fume总cue；睡眠继承代码已接，但未做day-level真实Coffee Bean唤醒回归。
- **未接素材**：GloomCloud particle JSON/粒子尚未提取，数据cloudParticle暂为空（不冒用错误贴图）；所以四轮伤害/出手存在但紫雾粒子未画。下轮/收尾应把asset-pipeline out/particles/GloomCloud.json及PuffShroom_puff1转particles.json并挂4个emitter。

### P_45 WINTER_MELON
- 数据：WinterMelon reanim/idle/shoot36..73 38f rate35 counter36、origin25,-46；shadow (-3,47) scale1；bodyRate10..15；blink5f anim_face；shooter params launchRate300/jitter15/rangeFlags13/holdShotAfterRelease true。
- 新 projectile `WINTER_MELON`（actors.json projectiles，14个）：沿MELON同family/hitRadius60/damage80/splash26/max560/minCollisionZ-35/ground80/accZ.115/lobbed arc；image reanim/textures/reanim/WinterMelon_projectile.png；fireCues throw+snow_pea_sparkles；chillTicks1000/chillSpeedFactor0.4/chillCue frozen。重用MelonSplashRules矩形/±1行/最大溅射规则（WINTER同shape）。
- `LevelRuntime.Update`两个melon溅射分支（直击+落地空爆）对每个候选先ApplyDamageToActor，再（lob.Definition.ChillTicks>0）调用ApplyChillToActor；仅在首次0→positive播frozen cue。因ApplyDamageToActor返回的是**是否死亡**不是是否扣血，初版用错返回值导致没chill，已改；1000/0.4对实际受到伤害者生效。
- 真窗：升级替换MELON_PULT；`WINTER_MELON` lob命中日志：direct target row2 damage80、splash row1 damage26，随后目标 `ChilledTicks>0`；R146P1Probe PASS。
- **未接素材**：WinterMelonImpact粒子JSON/PNG尚未提取→当前沿用melon family现有impact/splat路径，无专用WinterMelon_particles.png粒子。

### P_47 SPIKEROCK
- 数据：HP450；status implemented；SpikeRock reanim，bodyIdle anim_idle；bodyRate10..15；blink anim_blink3f body anim_face；无shadow；plantDrawHeightOffsetY21 + row5 col0..6=18/col7..8=7；placement onlyOnGround+upgradeFrom SPIKEWEED。
- 复用`spikeweed`组件参数化：attackTicks100、`damageAtCountdowns:[70,32]`（原Spikeweed仍单75）、attackAnimationFrames15/rate18、damage20/flags33/rangeFlags1、vehicleSelfDamage50。`SpikeweedComponent.Tick`在70和32各HitRow。`SpikeRockTakeDamage`：先StartAttack(countdown=100)，再ApplyDamage50；<=0请求remove；Spikerock不会按`result.DestroysPlant`立即Die（只有plain Spikeweed old path保留）。
- 车辆/真窗部分：真实SpikeweedAttackRequest返回VehicleHits时按次调用SpikeRockTakeDamage；普通僵尸命中不扣地刺王HP（纯组件Core测试：pc70 vehicle hit → HP450→400、AttackCount+1、StateTimer回到100，后续pc70/pc32继续普通命中；pass）。未跑真实Z_13/Catapult真窗场景（计时/数值以Core组件测试+桥参数为准）。
- 隐藏：Actor.SyncVisualFrame读spikeweed params hiddenTracksBelow300=[bigspike3] / hiddenTracksBelow150=[bigspike2] 调Sprite.HideTrack；数据由HP450递减触发。只做隐藏（不恢复），未单独截图核视觉。
- Gargantuar SMASH：`ActorSceneBridge.SquishPlantsInCellRequest`原统一skip HasComponent(spikeweed)；改为若source has gargantuar 且该spikeweed的vehicleSelfDamage>0（Spikerock）：对Garg ApplyDamage20 flags Spike，然后 rock SpikeRockTakeDamage(50)（若rock死，随后不再进入handles，仅其它plants按原squish）；plain Spikeweed仍skip不反伤。已编译，尚未跑真实Gargantuar对Spikerock窗口/死亡后的SquishAllInSquare截图测试。

## 数据/验证pin更新

- actors.json手动扩写五株并新增WINTER_MELON projectile；**没有运行actorforge**。
- 新`R146PurpleP1Tests`13条：五株Implemented/upgradeFrom、其余四株dataOnly；通用placement接受/拒绝升级；屋顶花盆升级；Twin sunCount2/双blink轨道；Gatling counter映射/anim_idle attachment；Gloom 240rect/4fire/4cloud；Winter字段；Spikerock字段。另World3SpikeweedR117Tests新增Spikerock组件双hit/车辆自伤测试。
- 现有CapabilityReport/Dancer/Shadow/Blink/Sleep/R87等pins按实做更新：plants implemented **45/49**、bodyReanimPlants45、shadowed34、projectile14、新增Gatling/Gloom/Winter shooter覆盖；原把P43当dataOnly bodyless的PlantSleep测试改为Gloom implemented/body/Blink回归；DataOnly mutation fixture改用仍dataOnly的CATTAIL(P44)。docs/CURRENT_CAPABILITIES.{md,json}已用tools/capabilities --write重生成。
- 新真窗探针 `src/Dev/R146P1Probe.cs/.tscn`（真实LevelScene 2-1，真实chooser确认6卡→Battle→真实TryPlant/升级→Step）。最终日志 `work/w5-research/r146-purple/p1.log` **12 PASS /0 FAIL**：升级5+缺base验证、Twin双sun、Gatling四连发、Winter直击+溅射后chill、Gloom 3行四burst/周期、Spikerock替换。截图 `p1/A_upgrades_planted.png`（Twin/Gatling/Winter在真实2-1地块），`A_twin_two_suns.png`,`A_gatling_winter.png`,`B_gloom_spikerock_planted.png`。

## 最终门禁

| 项 | 结果 |
| --- | --- |
| dotnet build | 0 errors |
| Core | **2043/0**（R145 2029 + R146新增13 + Spikerock组件1 = 2043） |
| validate-data | exit0；levels50 plants49 zombies33 actors82 projectiles **14** cards50 crossIssues0 |
| LevelScene selftest（默认设置） | **239/0** |
| R146P1Probe 真窗800x600 2-1 | **12/0**, exit0 |
| capability report | --write 已更新，Core CapabilityReportTests全绿 |
| scoped git diff --check | exit0 |

## 明确未完成 / 风险

- **未做P2/P3**：P44 Cattail、P46 GoldMagnet、P48 CobCannon、P49 Imitater仍dataOnly，不声称已可用；Cattail/Cob特殊升级规则没有实现。
- GloomCloud、WinterMelonImpact专用粒子未提取/未挂；Gloom数据cloudParticle暂空，Winter仍走melon现有impact表现（无专用粒子）。这是本轮asset缺口，不是已完成。
- Spikerock隐藏组/Gargantuar反伤代码已接但缺真实车辆/Gargantuar窗口验收；车辆真实攻击可用性未在真窗跑。Gloom day sleep/coffee唤醒继承仅代码/字段继承，未真实Coffee Bean回归。
- 800×600真窗已跑；1280×720 wide未单跑R146P1Probe。未commit/release。