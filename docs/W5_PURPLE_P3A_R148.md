# W5 紫卡 Phase3a — COB_CANNON（R148）

> 基于 R147 commit 2af137f，未commit。**仅做 COB_CANNON（P_48）**；IMITATER（P_49）仍 dataOnly、未实现未改 chooser/变形逻辑。真窗800/1280均 **20 PASS / 0 FAIL**，Core **2051/0**。

## 核心已实现

### 1. 数据与双 Kernel-pult 升级
- P48 `status=implemented`，cost500/recharge5000/NORMAL/HP300/launchRate600，`projectile=COBBIG`；CobCannon reanim(`anim_unarmed_idle`19f / `anim_charge`15f / `anim_idle`19f / `anim_shooting`42f / `anim_blink`3f)、bodyRate10..15、blink body anim_face、**无shadow**（源DrawShadow early return），`plantRect {left:0,width:140,height:80}`。
- `placement.upgradeFrom=KERNEL_PULT`、`upgradePartnerOffsetX=1`、`blocksPumpkin=true`。新增纯规则 `CobCannonRules.CanUpgrade`：clicked左格与右邻格都必须是KERNEL_PULT、无pumpkin、两格pot状态相同（都是FLOWER_POT或都没有）。
- `LevelRuntime.Battle.CanPlantSeedAt`：对UpgradePartnerOffsetX非0的seed检查右邻格快照；空位/单棵kernel/点击右侧列均false。`TryPlant`确认左格KERNEL_PULT为upgradeBase后，同时取右邻KERNEL_PULT为upgradePartner，Spawn前对两棵各做一次Shovel式即时移除（保留indestructible under-slot花盆），再在左格生成满血Cob并扣一次新卡成本。真窗：row1 col2+col3两棵KERNEL_PULT，col3右格Cob尝试失败，col2左格成功→旧P_35两棵都消失、只剩1个P_48。
- `FindPlantsAtCell` 对宽度140的cobCannon覆盖右邻列（dx<=130且X在左）：右列现在被视作normal占用，不能另种/升级；`FindShovelTarget`同样把右列点击映射到同一Cob（真窗右侧X+110能命中同一handle）。此改动只对定义含cobCannon组件的植物生效，其它世代的单格逻辑不变。

### 2. 状态机（CobCannonComponent，新 `cobCannon` 类型）
- KnownComponentTypes 51→**52**；工厂注册 `cobCannon`→CobCannonComponent；参数白名单armingTicks/reloadTicks/fireCounter/chargeFrames/fireFrames/chargeRateFps/fireRateFps/chargeCueTicks/launchCueTicks/originX/originY/chargeCue/launchCue/projectileId。states用源Plant枚举数值：**ARMING 60 / LOADING 61 / READY 62 / FIRING 63**。
- OnSpawn：按源 PlantInitialize 190-196 因launchRate600>0，消耗共享RNG `RandRangeInt(0,600)` 一次（`NextBelow(601)`；NORMAL不走UpdateShooter，roll之后不使用），state=ARMING, StateTimer=500。PlantRateRngR56测试已加入此RNG期望，未扰其它RNG顺序。
- ARMING：每tick先减countdown（与UpdateAbilities顺序一致），500→0后进入LOADING。LOADING：anim_charge15f@12=125tick；第50tick触发一次`shoop` cue；125tick完成→READY(无额外random roll)→12fps anim_idle。
- FIRING：点击触发后 State=63, StateTimer=206, anim_shooting42f@12；每tick先减counter；**第205个后续tick(counter==1)** 调 `SpawnCobProjectileRequest` 同时 FOLEY_THROW(`throw`) + Shot事件；第48tick请求`cob_launch`。动画总计350tick，counter归0后仍需等射击clip完成；进入ARMING StateTimer=3000、anim_unarmed_idle；再经3000+125tick回READY。真窗：ARMING耗时500、LOADING125、spawn恰在fire后第205tick、flight期间fire总计时350处已回ARMING、当前timer=2974（3000-26）、余下2974+charge125回READY。

### 3. COBBIG 飞行/爆炸
- 新 `ProjectileFamily.CobBig=10`（motion数据仍Lobbed但不走普通Lobbed分支）；actors.json新增 **COBBIG**（projectiles 15→**16**）：damage300仅数据、flags127、speed.001、lobbedGroundZ=-40、minCollisionZ=-60、acc0、rotationStart=π/2、rotationSpeedMin/Max0、image `reanim/textures/reanim/CobCannon_cob.png`(162×78)，fireCues [throw]。
- 新专用 `CobBigProjectile`（BattleProjectile子类不继承普通Lobbed；避免`Z=0 > groundZ=-40`初始即误爆，实际通过**Teleported && Z>-40**触发落地）。字段X/Y/Z/VelocityZ/Rotation/TargetX/TargetRow/Teleported；`AdvanceCobMotion`：Age++, X+=.001；默认Z从0按velZ=-8 freefall；**Z<-700时一次teleport**：velZ=8、Row=TargetRow、X=TargetX、Y=GridToPixelY(X,TargetRow)、ShadowY=Y+67、Rotation=-π/2；之后Z每次+8，严格越过-40的那一tick落地。
- 发射转换：Bridge `SpawnCobProjectileRequest` → ActorProjectileRequest新CobTargetX/Y → LevelRuntime.Host: `targetX=clickX−87`（CobCannonFire先−47，Fire再−40）、`targetRow=PixelToGridYKeepOnBoard(clickX−47,clickY,Plan.Terrain,Plan.Rows)`；origin=mX−44,mY−184；velX=.001,velY0,velZ−8,acc0；request flags127。
- `LevelRuntime.UpdateProjectiles` 最前处理CobBig：`AdvanceCobMotion`；`Teleported && Z>groundZ(-40)` 时爆炸中心 `(X+80,Y+40)`，radius115，rowSpan1（|zombie.Row−TargetRow|<=1），EffectedByDamage(127)，ExplosionGeometry.OverlapsZombieBody完整zombie rect+Altitude。实际对每个候选 ActorSimulation.ApplyBurn（保留原ApplyBurn：body>=1800或Boss走1800伤害，否则charred死亡；不是300 damage普通伤害）。随后 Audio `doomshroom` cue、RequestScreenShake(3,-4,12)；从projectile池移除。不重选目标、不套melon/Cabbage普通lob碰撞。
- 真窗800/1280：FIRING后获COBBIG，X=actor.X−44+0.001，Y=actor.Y−184，TargetX=clickX−87，TargetRow与公开PixelToGrid一致，rotπ/2,velZ−8；飞行171 observed ticks后落地（创建后Age172），其中Age88 teleport；爆炸中心(613.1,290.0) targetRow2、hits3，仅row1/2/3死亡、row4存活；doomshroom cue=1、ScreenShakeCounter=12。截图 `work/w5-research/r148-purple/cob-800|cob-1280/cob_*.png`。

### 4. 目标光标与点击保护
- LevelRuntime新增 partial `LevelRuntime.CobR148.cs`：`CobCannonTargeting`、`CobCannonCursorDelay`、`CobCannonTargetCursor`；每battle tick `AdvanceCobCannonTargeting` decrement匹配Board::Update 5764-5766；READY Cob被点将handle/delay30/mouseXY记录。`TryFireCobCannonTargetAt`：y<80忽略；delay>0且与mouseXY距离<100忽略防误触（保留target状态）；否则若cannon仍READY/alive调用component.BeginFire(clickX,clickY)并清cursor。未READY不响应。右键取消。
- LevelScene：`HandleBattleClick`开头若runtime.CobCannonTargeting先走target click；normal cursor时（无shovel/无selectedcard/无usable seed）在coins/suns之后、卡片/shovel等之前 `TryPickCobCannonAt(position)`；Cob使用Rect(mX,mY,140,80)命中READY。`UpdateCobCannonCursorPreview` 用 `_assets.Texture("CobCannon_target.png")`，在真实场景中以目标鼠标+(−11,+7)显示（y>=80且存活），后接右映射；从asset-pipeline en/images复制 `CobCannon_target.png`/`CobCannon_target_shadow.png` 到 `assets_local/generated/startup_slice/images/`（该目录被ignore，未入git）。800/1280截图可见红白准星。
- 真窗通过真实 `LevelScene.HandleBattleClick` 反射调用（替身鼠标只设强制绘制位置）：点READY Cob→targeting=true/delay30；cursor纹理存在、Visible、位置T+(-11,+7)；点P+50(<100)被ignore仍READY+targeting；点T(620,300)→FIRING63/counter206/targeting清false，后续205tick出弹并验证爆炸。

### 5. 动画/视觉
- 新 `PlantZombieActors.R148Cob.cs`：`ApplyCobCannonVisual`按state播 anim_unarmed_idle loop、anim_charge once-hold、anim_idle loop、anim_shooting once-hold；loading/firing AutoAdvance=false由OnSimulationTick每100Hz Advance一次；其余auto。实测初始state60→anim_unarmed_idle、Loading→anim_charge、Ready→anim_idle、Firing→anim_shooting；firing结束回anim_unarmed_idle。启动截图确实显示Cob推车/玉米造型，无shadow。
- **保真缺口未做**：READY态每tick让`CobCannon_cob`轨道按`GetFlashingColor(mBoard->mMainCounter,75)`闪烁尚未实现（当前READY用anim_idle普通渲染）；BlastMark/PopcornSplash粒子系统尚未转换到particles.json/挂到爆炸（当前仅doomshroom cue+ShakeBoard）；`cob_launch`请求已发但无Foley表对应音效（未验证可听）；根号/粒子来自source assets已有但未接。源绘制轨道cob可能在anim_idle中可见，但闪烁/爆炸粒子是明确未完成。

### 6. Bungee拼写风险
- `BungeeComponent.BungeeTargetExcluded` 原 `LegacyId == "COBCANNON"` 永远匹配不到实际 `COB_CANNON`；改为 `plant.Definition.HasComponent("cobCannon")` 数据判断（同时保留graveconsume）。新Core test用反射调用该private predicate，对真实P48 actor=true、P_12 GraveBuster=true。

## 验证

| 门禁 | 结果 |
| --- | --- |
| dotnet build | 0 errors |
| Core | **2051 / 0**（R147的2047 + R148新增4：data/Bungee、pure placement、state timing、CobBig trajectory） |
| validate-data | exit0：levels50 plants49 zombies33 actors82 projectiles **16** cards50 crossIssues0 |
| LevelScene selftest 1-1 fresh | **239 / 0** |
| R148CobProbe 800×600 | **20 / 0** exit0 |
| R148CobProbe 1280×720 | **20 / 0** exit0 |
| capability --write | 已重写，plants implemented **48/49**（仅IMITATER P49 dataOnly） |
| git diff --check（src/tests/generated docs） | exit0 |

测试/pins：新增 `R148PurpleP3aTests.cs` 4条。旧pins按实更新：implemented48、bodyReanim48、projectile16、KnownComponentTypes52；shadowed仍35/declared shadows55（Cob无shadow）；Blink可见列表+P48(anim_blink3f body anim_face)、plain checkedCount32；PlantRateRng加入Cob launch Rate RNG与初始StateTimer500；DataOnly mutation fixtures改只剩IMITATER（P49）仍被route gate拒绝；R146/R147 remaining dataOnly pins更新；R87不新增（Cob无Shoot/非shooter）。

## 文件

新增：`src/Actors/CobCannonComponent.cs`, `src/Core/CobCannonRules.cs`, `src/Level/LevelRuntime.CobR148.cs`, `src/Presentation/Actors/PlantZombieActors.R148Cob.cs`, `src/Dev/R148CobProbe.cs/.tscn`, `tests/.../R148PurpleP3aTests.cs`, assets_local copied CobCannon_target(.png/_shadow.png)。
改：ActorDefinitions(UpgradePartnerOffsetX), ActorComponentFactory/ActorCatalog/ComponentParameterRules, IActorHost, BattleProjectiles(CobBig enum/class/factory), ActorSceneContracts/Cob request fields, ActorSceneBridge spawn request, LevelRuntime.Host, LevelRuntime.Update (cob flight/explosion), LevelRuntime.Battle(placement/dual removal/FindPlantsAtCell/FindShovelTarget), BungeeComponent, LevelScene(target cursor/input), PlantZombieActors hooks, actors.json/plants.json, CURRENT_CAPABILITIES md/json + 相关tests pins。

## 明确未做/风险

- IMITATER（P_49）没有开始。P48以外未新增其它世界/模式。
- BlastMark / PopcornSplash 粒子未提取接入；READY cob轨道闪烁、cob_launch可听音效未完成（上面保真缺口）。
- 未真窗验证pot parity（只Core纯规则覆盖两侧pot相同/不同）；未真窗验证Cob被吃/南瓜叠加/双格存档/多个Cob同时目标；Bungee排除仅Core反射predicate覆盖，未跑真实Bungee抓起战斗。
- 未commit/未release。