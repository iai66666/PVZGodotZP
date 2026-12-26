# R145 紫卡 / 商店高级植物实际制作 — 范围调查与实现计划

> 调查者：w5-purple-scope（read-only）。未改产品代码、测试，未 commit。本文件为本轮唯一新增。
> 目标：把 P_41..P_49（GATLING_PEA / TWIN_SUNFLOWER / GLOOM_SHROOM / CATTAIL / WINTER_MELON / GOLD_MAGNET / SPIKEROCK / COB_CANNON / IMITATER）从 dataOnly 做成实际可种、可打、可见的植物，并走既有验收流程。
> 主要源：D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src（下文 Plant.cpp / Board.cpp / Projectile.cpp / Zombie.cpp 均指该树；之前 docs 引用的 GOTY 行号对应 1.0.0.1051，需以该树行为准）。

## 0. 结论先行

1. **9/9 可做；不需要新植物本体美术。** 9 个 reanim JSON 和所有引用 PNG 都已在 startup_slice/reanim，0 unresolved。真正缺的是 5 个粒子系统 + CobCannon 目标光标（见 §1.5）。
2. **多数工作不是“补行为”而是补通用系统**：当前 40/49 植物 implemented，但 **升级种植/替换整套没做**（PlantPlacementRules.cs:10-12、FlowerPotRules.cs:64-65 明说未建模；LevelRuntime.Battle.cs CanPlantSeedAt/TryPlant 只能种空位/叠南瓜）。9 个里有 8 个是升级卡，不能跳过升级系统，否则买得到、选得到、种不下。
3. **难度/量级（S=小，M=中，L=大，粗估）**：TWIN_SUNFLOWER(S) < GATLING_PEA(M) ≈ GLOOM_SHROOM(M) ≈ SPIKEROCK(S~M) ≈ WINTER_MELON(M) < CATTAIL(M~L) ≈ GOLD_MAGNET(M~L) < COB_CANNON(L) < IMITATER(L)。Imitater 含 chooser 对话框、目标类型贯穿卡/存档、变形、滤镜，是本轮最重项。
4. **范围口径**：WORLD5_SCOPE.md:174 说 P_41..P_49 不在 W5 必需范围——仍成立：fresh 5-1..5-9 chooser 最大 0..39；它们只在 finished-adventure replay pool49 和商店出现。本轮是用户明确追加的独立范围，不改 5-1..5-9 fresh 选卡池，也不回退 W5 既有验收。
5. **不改现有卡面颜色/商店目录**：9 个 PLANT_* 商店条目、价格、解锁、premium 紫卡/灰卡、图鉴条目均已在位；缺的是真实植物与（Imitater）选卡目标和（Cob Cannon）点击目标输入。

### 0.1 当前数据事实（2026-12-26 会话读取）

- src/Data/GameData/actors.json：plants 49；implemented 40，dataOnly 9 = P_41..P_49。这 9 个 status=dataOnly、components 仅 [{type:health}]，reanim/shadow/shoot/bodyRate/blink 为 null/缺；P_43 已有旧 plantSleep 数据；P_44 已有 placement.hostsPumpkinWithoutLilypad；P_48 已有 placement.blocksPumpkin。
- src/Data/GameData/plants.json（49 条，schemaVersion 1，source=1.0.0.1051 local static table）：P_41..P_49 的 seedIndex 40..48 与卡片 cost/recharge 已齐；见下表。P_41..P_48 packetBackgroundCel=1，P_49=0。
- docs/CURRENT_CAPABILITIES.md:99 植物 implemented 40；:103 dataOnly 9 植物 + 8 僵尸；CapabilityReportTests.cs:135 pin expectedImplemented:40，:136 zombies:25，DataCrossValidatorTests.cs:110 还要求至少存在一个 dataOnly plant。全部实现后要同步改这些 pin（见 §4.5）。
- 商店 src/Data/GameData/store.json:75-179：9 项齐全（GATLING 500、TWIN 500、GLOOM 750、CATTAIL 1000、SPIKEROCK 750、GOLD_MAGNET 300、WINTERMELON 1000、COBCANNON 2000、IMITATER 3000；部分 minLevel/orAdventureFinished，后三 requiresFinished）。不在此轮范围改动。
- 注意 tools/actorforge/generate_actors.py 已过时：PLANT_IMPLEMENTED 只到早期 9 个（:169-170），生成逻辑也不带 P_13+ 的详细字段。**不要重跑它覆盖 actors.json**；P_33..P_40 都是后续直接扩写 actors.json 的。本轮同样需要直接扩写 actors.json / plants 投影，并写 evidence。

### 0.2 九卡总表（plants.json）

| plant | actor | seedIndex | cost | rechargeTicks | subclass | launchRateTicks | health | damage | projectile | 升级基础或特殊 |
| --- | --- | ---: | ---: | ---: | --- | ---: | ---: | ---: | --- | --- |
| GATLING_PEA | P_41 | 40 | 250 | 5000 | SHOOTER(1) | 150 | 300 | 20 | PEA | ← REPEATER |
| TWIN_SUNFLOWER | P_42 | 41 | 150 | 5000 | NORMAL(0) | 2500 | 300 | 0 | NONE | ← SUNFLOWER |
| GLOOM_SHROOM | P_43 | 42 | 150 | 5000 | SHOOTER(1) | 200 | 300 | 20 | FUME | ← FUME_SHROOM |
| CATTAIL | P_44 | 43 | 225 | 5000 | SHOOTER(1) | 150 | 300 | 20 | SPIKE | ← LILYPAD（占用 normal、消耗 lilypad） |
| WINTER_MELON | P_45 | 44 | 200 | 5000 | SHOOTER(1) | 300 | 300 | 80 | WINTER_MELON | ← MELON_PULT |
| GOLD_MAGNET | P_46 | 45 | 50 | 5000 | NORMAL(0) | 0 | 300 | 0 | NONE | ← MAGNET_SHROOM |
| SPIKEROCK | P_47 | 46 | 125 | 5000 | NORMAL(0) | 0 | 450 | 0 | NONE | ← SPIKEWEED |
| COB_CANNON | P_48 | 47 | 500 | 5000 | NORMAL(0) | 600 | 300 | 0 | NONE | ← 相邻两棵 KERNEL_PULT（双格） |
| IMITATER | P_49 | 48 | 0* | 750* | NORMAL(0) | 0 | 300 | 0 | NONE | 不升级；*实际取被模仿植物的 cost / recharge（Plant.cpp 5024-5034, 5069-5078） |

原版定义表：Plant.cpp:90-98；enum 在 ConstEnums.h:1078-1086（GOLD_MAGNET 同序 45）。

---

## 1. 共通基础：先做 P0（否则 8 张升级卡无法种植）

### 1.1 升级（Plant::IsUpgradableTo / Board::CanPlantAt / Board::Planting）

**源事实**

- 8 对升级关系 + Cattail 特例（Plant.cpp:2603-2638）：
  - GATLING_PEA←REPEATER；WINTER_MELON←MELON_PULT；TWIN_SUNFLOWER←SUNFLOWER；SPIKEROCK←SPIKEWEED；COB_CANNON←KERNEL_PULT（且 IsValidCobCannonSpot(mPlantCol,mRow)）；GOLD_MAGNET←MAGNET_SHROOM；GLOOM_SHROOM←FUME_SHROOM；CATTAIL←LILYPAD（顶部 normal 为空或不是 CATTAIL）。
  - Plant::IsUpgrade 包含除 IMITATER 外的 8 个（5125-5136）；Imitater 不是升级，以被模仿类型参与 CanPlantAt。
- CanPlantAt 关键分支（Board.cpp:2814-2928）：
  - 地刺王/地刺：pool/roof/any under → PlantingReason::PLANTING_NEEDS_GROUND（2814-2820）；
  - 池格无 LilyPad 时，只有 CATTAIL 自身能绕过 water gate（2823-2829）；没有 LilyPad 的香蒲实际落到 2914 NEEDS_UPGRADE，不是直接允许；
  - 有 normal plant 时：如果 normal.IsUpgradableTo(seed) 且不是 GETTING_GRABBED_BY_BUNGEE → OK；否则若是 upgrade → PLANTING_NEEDS_UPGRADE；否则 NOT_HERE（2889-2911）；
  - 空位若是 upgrade（非 easy cheat）→ NEEDS_UPGRADE（2914-2917）；COB_CANNON 额外要求 IsValidCobCannonSpot，CATTAIL 额外要求池格（2918-2925）。
  - CATTAIL 放在 LilyPad 上（aUnderPlant= LilyPad，aNormalPlant 空）走 2865-2878 → OK；已有 CATTAIL 时 IsUpgradableTo 返回 false（2633-2637）。
  - 草地/花盆路径与屋顶 FlowerPotRules.CanPlant（Core/FlowerPotRules.cs:160-211）同样要加升级判断：例如屋顶花盆上的 Repeater 上种 Gatling；Fume→Gloom 要把 asleep / wake counter 继承（见下）。
- 替换规则（Board.cpp 3810-3858）：
  - 先扣钱/卡片，CanPlantAt 成功后，normal.IsUpgradableTo(seed) → normal.Die()；COB 点击左格后还会 Die 右格 GetTopPlantAt(gridX+1, row, ONLY_NORMAL)；CATTAIL 会 Die 其 under plant（LilyPad）和 normal（若有），pumpkin 不动；
  - 只有 GLOOM 特判保留睡眠状态：aIsAwake = !aNormalPlant.mIsAsleep；aWakeUpCounter = 原值；Add 后按 aIsAwake 调 SetSleeping(false)，否则把 wakeUpCounter 写回新植物（3819-3823, 3877-3885）；
  - Cob 条件（2322-2340）：左右两格都须 IsValidCobCannonSpotHelper（有 KERNEL_PULT 且无 pumpkin；easy cheat 忽略）；两格 GetFlowerPotAt 的布尔必须相同（都有盆或都无盆）；左右两棵 KERNEL_PULT 都死，原有的两盆保留；Cob 的 mPlantCol 为点击的左格（x），但逻辑上占 x 和 x+1 两格。
- Plant::GetPlantRect(COBCANNON)=Rect(mX,mY,140,80)（5149-5152）；Board::GetPlantsOnLawn 对 COB 特判 plantCol == theGridX-1 || == theGridX（2194-2200）。项目现有 FindPlantsAtCell 用 abs(snapshot.X - gridPixelX) < 30，只匹配同一列（LevelRuntime.Battle.cs:657-678），必须为 Cob 扩双列归属，否则右格的吃/南瓜/选中都错。

**项目缺口与建议实现**

- 目前 PlantPlacementRules.cs:10-12 / FlowerPotRules.cs:64-65 明确排除 upgrades/Imitater/Cob；LevelRuntime.Battle.cs CanPlantSeedAt(508-586) 不接受被占格的升级、TryPlant(588-645) 只 Spawn 新 actor，不会替换。需要：
  1) 给 actors.json 补数据化升级关系（建议 placement.upgradeFrom 或同一通用 Upgrades 表；不要在运行时 switch legacyId；Cob 用通用 isCobCannonMerge + plantRect 数据）。
  2) 新纯规则（例如 PlantUpgradeRules）：Given existing normal/under/pumpkin、seed traits、pot state → Ok / NeedsUpgrade / NeedsGround / 其他。PlantPlacementRules.CanPlant 与 FlowerPotRules.CanPlant 都必须使用同一规则，避免 roof 漏。更新 PlantingAdviceKeyForSelected 的 PLANTING_NEEDS_UPGRADE 分支到原版 8 个 ADVICE_ONLY_ON_* 文案（Board.cpp 3675-3712；locale 已有）。
  3) TryPlant 成功路径：记录要替换的 actor handle → 分别移除/Die（RequestRemove 即可，源 Die 非 squish）→ Spawn 新 actor（同 gridX,rowY）→ Cob 的双格删除；设置 card cooldown/Cost、sun、planted count 同今天；Gloom 继承 asleep/wake；Cattail 的 LilyPad 移除后不能留下 under 槽。不要在 spawn 后留下旧 plant 的 under 身份；Cattail 应落到 normal 槽。
  4) Host.TryGetPlantTarget / PlantStackRules / 拾取卡/铲子/预览都读 layout；Cob 双列要贯穿 CanTargetPlant、findPlantAtCell、Squish、Bungee 等。
- **关键风险**：升级是存量的核心种植路径，回归测试会覆盖 40 个 implemented 植物；建议先加 Core 纯规则 + 针对性集成测试，再上植物行为。Imitater 需要 target-type 放行，不可用普通 upgrade 逻辑概括。

### 1.2 共同数据与表现：bodyRate / blink / shadow / height / reanim 字段

所有 9 个都缺 bodyRate（至少 initialMinFps:10, initialMaxFps:15；Gatling 需 override 15..20；Imitater 需 override 25..30），缺 blink 配置（初始 400+Rand(400)，15fps，clip=anim_blink，挂在 anim_face / 对 Twin 见下），缺 shadow（除 Cattail/Spikerock/CobCannon 无阴影），缺 reanim/shoot 等（已在上表各节列）。

| plant | bodyRate（源 PlantInitialize） | 眨眼 clips（reanim JSON 的 anim_blink 等） | DrawShadow（Plant.cpp:3810-3935） | PlantDrawHeightOffset |
| --- | --- | --- | --- | --- |
| GATLING_PEA | 10..15 → 15..20（220-239） | anim_blink 3f，attachTo=head，attachTrack=anim_face | 默认 (-3,51) scale1 | 0 |
| TWIN_SUNFLOWER | 10..15 | anim_blink 5f 或 anim_blink2 4f，Rand(2) 二选一；前者 attach anim_face，后者 attach anim_face2 | 默认 (-3,51) scale1 | 0 |
| GLOOM_SHROOM | 10..15 | anim_blink 5f，anim_face | offsetY=47, scaleX=scaleY=1.3（与 Fume 同分支 3862-3866）；X=-3 | 0 |
| CATTAIL | 10..15 | anim_blink 5f，anim_face | **无**（3812-3816 early return） | 0；水中用既有 floating 偏移（不要静态给 25） |
| WINTER_MELON | 10..15 | anim_blink 5f，anim_face | offsetY=47，x=-3，scale1（3867-3870） | 0 |
| GOLD_MAGNET | 10..15 | anim_blink 3f，anim_face | 默认 (-3,51) scale1 | 0 |
| SPIKEROCK | 10..15 | anim_blink 3f，anim_face | **无**（3813-3814） | 基础 21（=通用 15+Spikerock 6）；row5 col0..6 → 18，row5 col7..8 → 7（用现有 plantRowDrawOffsets 语义；与 P_22 的 15/12/1 各 +6）。源 3631-3667 |
| COB_CANNON | 10..15 | anim_blink 3f，anim_face | **无**（3813） | 0 |
| IMITATER | 10..15 → 25..30（316-320） | anim_blink 3f，anim_face | 默认 (-3,51) scale1（未变形）；变形后按被模仿类型的阴影 | 0；变形后按目标类型重算 |

- 阴影贴图统一 plantshadow.png / nightTexture plantshadow2.png，zIndex 0 layer actor；无阴影者**不要写 shadow 字段**（ActorSprite.BuildShadow 只在有 spec 时进行）。
- Blink 现有 BlinkDefinition 只有一个 AttachTrack 和单一 AttachTo（ActorDefinitions.cs:2552-2589）；Twin 需要扩展 **BlinkClipDefinition 可选 AttachTrack**（或平行 Clip 级数据）与 ActorSprite/PlantBlink 选择；ClipRoll=2、weights 1/1。其它植物沿用 attachTo:body、attachTrack:anim_face。Gatling 用 attachTo:head。
- 所有 9 个的 anim_idle/anim_face 等轨道已在 reanim JSON；不要新写死图，只要用数据。

### 1.3 需要的 projectile / motion 新增或扩展

现有 projectiles 13 个：SCAREDY_PUFF, PEA, SNOW_PEA, SPIKE, PUFF, FIRE_PEA, STAR, BACK_PEA, CABBAGE, KERNEL, BUTTER, BASKETBALL, MELON。**没有 WINTER_MELON、没有 COB 大玉米、没有 homing motion**。

| 新定义（建议 id） | 基础复制/参数 | 来源锚点 |
| --- | --- | --- |
| WINTER_MELON（必须精确匹配 P_45.projectile 字符串） | 同 MELON：damage80/splash26/max560/rangeFlags13/lobbed minZ-35/acc.115/velZBase-7；另 chillTicks1000、chillSpeedFactor0.4、chillCue frozen；DAMAGE_FREEZE 要让每个溅射损血目标 ApplyChill(false)。图 reanim/textures/reanim/WinterMelon_projectile.png（已验证 55x48）；impact 粒子 WinterMelonImpact。 | Projectile.cpp 45,110-112,398-423,462-509,554-556,800-804,854-856 |
| CATTAIL_SPIKE（新 id，不能改现有 SPIKE，否则 Cactus 直弹破坏） | 复用 SPIKE 的 Image/rect（ProjectileCactus.png；GetProjectileRect SPIKE=Rect(mX-25,mY,65,40)，Projectile.cpp:1189-1192）与 damage20；新 motion=Homing；initial velX=2,velY=0；目标在发射时按 Cattail 全行选，targetHandle 入 projectile；rangeFlags=11。 | 4752-4757；648-672；280-292；718-721；631-632；5186 |
| COBBIG（新 id） | 新 ProjectileFamily.CobBig / motion Lobbed 特例；draw image CobCannon_cob.png 162x78；damage 字段300只作定义表（实际爆炸走 ApplyBurn/KillAllZombiesInRadius）；宽度=mImageWidth、高度=mImageHeight；rotation=π/2；groundZ=-40，minCollisionZ=-60；velX0.001, velZ-8, acc0；targetX/targetRow 由 cob 组件给出； | 45/51，127-131，513-522，562-565，589-593，625-635，857-864，985-988 |

- **Homing 规则（Projectile.cpp 648-672, 280-292）**：每 tick 若目标存在且 EffectedByDamage(11)：targetCenter=(ZombieTargetLeadX(0), zombieRect.mY+mHeight/2)；toTarget 归一化；motion=(velX,velY)+toTarget*(0.001*age)；再 Normalize()*2.0；velX/velY=该值；rotation=-atan2(velY,velX)。然后 posX+=velX;posY+=velY;shadowY+=velY;mRow=PixelToGridYKeepOnBoard(posX,posY)（投掷物跨行）。目标失效就不转向（仍按原速度飞）；碰撞只检查锁定的 target：GetRectOverlap(projRect,zombieRect)>=0 **且** mPosY > zombieRect.mY 且 < mY+mHeight；不找别的目标、不重选。出界仍死（274）。CantHitHighGround() 对 HOMING 返回 false（341）；CheckForHighGround 对 SPIKE 的 shadowDelta<28 死亡逻辑要小心保留（357-368）——正常 homing 的 shadowY 与 posY 同增同减，delta 约 70。当前 BattleProjectiles.cs 的 ProjectileMotionKind 只有 Straight/Puff/Threepeater/Backwards/Star/Lobbed（7-23），且 UpdateProjectiles 只做同行 Snapshot 命中；需加 Homing 类、target handle 存续/失效、释放时拿目标。
- **CobBig 专属飞行（Projectile.cpp 513-522, 533-535, 562-565, 588-593, 625-635, 857-864）**：出生 origin=mX-44,mY-184；mVelX=0.001,mVelY=0,mVelZ=-8,mAccZ=0；mCobTargetX = mTargetX-40（mTargetX=clickTargetX-47 → 目标X=clickX-87）；mCobTargetRow=PixelToGridYKeepOnBoard(clickTargetX,clickTargetY)。mPosZ < -700 时置 mVelZ=8, mRow=target row, mPosX=cobTargetX, mPosY=GridToPixelY(...), mShadowY=mPosY+67, mRotation=-π/2，再继续下坠；Z>-40（groundZ）或碰撞即触发：Board::KillAllZombiesInRadius(mRow=targetRow, center=(posX+80,posY+40), radius=115, rowSpan=1, burn=true, flags=127) → DoImpact(nullptr) → PARTICLE_BLASTMARK in ground row target-row slot z + PARTICLE_POPCORNSPLASH at z+1、SOUND_DOOMSHROOM、ShakeBoard(3,-4)。已有 host.KillAllZombiesInRadiusRequest（IActorHost.cs:317-339 用 ApplyBurn）可用，但要确认 ladder GridItem 同范围删除（Board.cpp 9406-9417）；现 host 默认可能没有 ladder 清理。
- **WinterMelon 与现有 Melon 代码的复用**：LevelRuntime.Update.cs 572-630 对 lob.Definition.Family == Melon 做 splash；需把 WinterMelon 纳入（新 family 或 isWinterMelon 数据布尔），并给每个 splash 候选 ApplyChillToActor(1000,0.4)（仅当命中/掉血；newly chilled 时播 frozen cue）。不能只复用现有直击 chill（UpdateProjectiles.cs:721-727 只在 straight 命中触发，投掷分支没有）。
- **新 projectile 验证**：补 actors.json.projectiles 的 evidence，ProjectileDefinition JSON 枚举解析为 camelCase；新增 ProjectileMotionKind.Homing 等需同步 ActorCatalog.ValidateProjectiles。

### 1.4 Host / 表现层通用新钩子（按需，建议集中设计）

1. **升级替换**：没有现成 IActorHost hook 能“把一个植物换成另一个并继承 Gloom 睡眠”。建议加在 LevelRuntime/Bridge 的 TryPlant 层处理，而不是组件内；或给 host 加 ReplacePlantRequest(old,newSeed,...)。
2. **全行 Cattail 选敌**：现有 IActorHost.TryGetZombieTargetInRow 只同 row；需要新 TryGetCattailTarget(actor, out ActorTarget) 或通用 TryGetZombieTargetBestByDistance(actor, flags, flyingBonus)，用 Snapshot.Flying（ActorSceneContracts.cs:204-206 已有）+ Body 中心 + 距离。
3. **Gloom 3x3 矩形 area**：现有 RowAreaDamageSpec/RowAreaDamageRequest（CombatDamage.cs:202-229；ActorSceneBridge.cs:1090-1121）只同行、水平轴。需通用 AreaRectDamageSpec（source row±span、x[ left,right] 和 y 矩形/僵尸完整 rect、rangeFlags 9、flags2、strict overlap、board order，每命中一次先伤害后由调用者播 splat），或专门 GloomAreaDamageRequest。注意源 692 还有 mOnHighGround == IsOnHighGround() 条件与 Boss 强制 row deviation 0（683）。
4. **GoldMagnet 金币查询/吸收**：IActorHost 目前没有任何 coin 查询/到账 API（只有 SunRequest/MarigoldCoinRequest 等）。需 host 暴露：遍历 live money coins 的 age、kind、x/y、FromPresent、Collected；最近一枚/全部填充；Die 移除原 coin；到点时直接 wallet+value 与 _coinsCollected += value（**不是** ScoreCoin，不能增 _levelCoinsCollected，不能给正常 coin fly）；以及 ShowCoinBank → _coinBankFadeTicks=1000；还有“All gold magnets about to suck”查询（按 State==SUCKING 且 animTime<0.5）。
5. **Cob Cannon 点击目标输入**：LevelScene 当前点击只处理铲/卡/金币/Whack/ScaryPotter（LevelScene.cs:3990-4135）；需要加 READY Cob 被点击 → 进入 CURSOR_TYPE_COBCANNON_TARGET 等价状态（记录 target plant handle、mCobCannonMouseX/Y、延迟30 ticks）；空地点击 y≥80 才发射，30 tick 内距上一次按下<100px 的点击忽略（Board.cpp 3592-3611,5764-5766）；Rectangle绘制目标图标；Plant::MouseDown 4190-4201 是入口；MouseHitTestPlant 在 targeting 时返回 false（4082-4083）；待发时禁用普通种植/选卡？按源 Normal cursor 状态处理。
6. **Imitater**：chooser target 状态贯穿；替换/变形；ReanimPlayer 滤镜着色。详见 §2.9。
7. **Gargantuar / Spikerock 交互 & Bungee CoB 排除**：见 §2.7 风险。

### 1.5 缺失素材清单（检索结果）

**在 startup_slice 已齐（无需新增本体 art）**：9 个 reanim JSON + 纹理全部存在（GatlingPea 16 图、TwinSunFlower 13、GloomShroom 14、Cattail 13、WinterMelon 11、GoldMagnet 17、SpikeRock 7、CobCannon 10、Imitater 13；按 reanim/manifest imagePathTemplate=textures/{rel} 验证）。plantshadow.png / plantshadow2.png、ProjectileCactus.png、ProjectilePea.png、Coin_* 的 dollar 图等也在 slice。CobCannon_cob 图随 CobCannon.json 在 textures/reanim 下（本步已验证）。WinterMelon_projectile 随 WinterMelon.json 在 textures/reanim 下（55x48）。

**不在 startup_slice，需补（源文件已找到）**：

| 需要的东西 | 缺失状态 | 可用的源路径（项目内） |
| --- | --- | --- |
| GloomCloud 粒子（含 PuffShroom_puff1 图，图已在 startup_slice/images/particles） | 缺 particles/json/GloomCloud.json | D:/all/项目/DSH工作区/work/pvz_research/asset-pipeline/out/particles/GloomCloud.json；en/compiled/particles/GloomCloud.xml.compiled；rebuild/r6_en/particles/GloomCloud.json |
| WinterMelonImpact 粒子（IMAGE_WINTERMELON_PARTICLES，图 WinterMelon_particles.png 334x37） | 缺 JSON 和图 | asset-pipeline/out/particles/WinterMelonImpact.json；en/images/WinterMelon_particles.png；rebuild/r6_en/... |
| ImitaterMorph 粒子（ImitaterClouds.png 240x120、ImitaterPuffs.png 400x50） | 缺 JSON 和两图 | asset-pipeline/out/particles/ImitaterMorph.json；en/particles/ImitaterClouds.png, ImitaterPuffs.png |
| BlastMark 粒子（BlastMark.png 200x200） | 缺 JSON 和图 | asset-pipeline/out/particles/BlastMark.json；en/particles/BlastMark.png |
| PopcornSplash 粒子（CobCannon_popcorn.png 140x30） | 缺 JSON 和图 | asset-pipeline/out/particles/PopcornSplash.json；en/images/CobCannon_popcorn.png |
| CobCannon_target.png 70x63（CURSOR_TYPE_COBCANNON_TARGET 画 -11,+7；CursorObject.cpp:212-221） | 缺图；startup_slice 无 CobCannon_target* | en/images/CobCannon_target.png；草稿/可选 en/images/CobCannon_target_shadow.png（70x63，源码 grep 没发现引用） |

- 这些 particle JSON 是 AssetForge 的编译格式（schema: emitters/images/unresolvedImages），需按现有自定粒子 loader/particles.json 的方式转成 src/Data/GameData/particles.json 的 systems 条目，同时将 JSON 放入 startup_slice/particles/json 和 PNG 放到对应目录（保持现有 43 个系统不破）。目前 src/Data/GameData/particles.json 的 systems 中没有 gloomcloud/wintermelon/imitater_morph/popcorn/blastmark（已 grep 确认）；这些植物相关粒子也确实缺失。
- 其余：无新音效文件需求（复用现 cue：throw/splat/frozen/melon impact/coin/magnetshroom 等；Gatling 只 FOLEY_THROW；Winter 多了 FOLEY_SNOW_PEA_SPARKLES；Cob 的 launch cue FOLEY_COB_LAUNCH 及 LOADING 的 FOLEY_SHOOP 需对照 FoleyCueTable 登记/已有无缺，实施时核）。
- 只改 startup_slice 本地资产不会进 git（gitignored），发布包/验证环境需要同步；文档注明来源即可。

---

## 2. 逐植物：原版事实 / 复用与缺口 / 视觉 / 风险

### 2.1 P_41 GATLING_PEA — M

**原版与数据**：Plant.cpp:90（250/5000/SHOOTER/150/300）；PlantInitialize 220-239（pea-family 有独立 head reanim；body+head 同一 REANIM_GATLINGPEA，head 挂 anim_stem 或 anim_idle）；初始 launch counter RandRangeInt(0,150)（190-196）。

**行为/时序**
- FindTargetAndFire（733-819）：有目标后，head anim_shooting（PLAY_ONCE_AND_HOLD, StartBlend20）rate **38fps**，mShootingCounter=**100**（765-769）。
- UpdateShooting（3230-3236）：该次动画中只在 counter 68/51/35/18 发 4 颗 PEA（对应当前 ShotTick 32/49/65/82；即从 100 递减到这些值），**没有** counter==1 的普通 Fire（GATLING 分支截走 else-if）。
- 四发后等 head clip loopCount 结束回 idle（3389-3399）；UpdateShooter 959-981 在 launchCounter<=0 时重置 launchRate-Rand(15)、再 FindTargetAndFire。最小循环间隔 136 ticks > 100 tick 动画，所以一个动画内只有这四发。
- Fire 来源：PEA 20（4498-4506）；FOLEY_THROW（4543）；origin：GetPeaHeadOffset（3673-3691：body anim_stem 的当前 mTransX/mTransY，若无则 anim_idle）+ mX + **34**, mY - 33（4603-4609）；花盆额外 -5（4658-4661）；之后正常直 pea。

**复用/缺口**
- 复用：PEA projectile、ShooterComponent、Actor 的 pea-head/muzzle 机制（P_08 Repeater 的 attachment.target=head, track=anim_stem、headIdle、shoot.layer=head 可照写）。
- 缺：ShooterComponent 目前只支持 1 次释放/代 + Repeater 式第二轮单独 StartShot（_secondaryLaunchCounter 只在 AttackCooldown==125 时启动另一 shot animation）；**不支持一次 shot generation 内多时点释放**。建议加数据字段（如 shotCounters:[68,51,35,18] 或 shotTicks:[32,49,65,82]），仅在新字段存在时走新路径，保留旧 Repeater/SplitPea/Threepeater 原逻辑。需要每发独立 pending（现在一个 ShotReleasePending/one _releasedShotGeneration 只能一颗）；holdShotAfterRelease 保持到完整 39f clip（ceil(39*100/38)=103 ticks）。不要用二次 StartShot 伪装四发，否则动画/RNG/时序全不原版、会多一发动画。

**视觉**
- reanim.body=GatlingPea；bodyIdle=anim_idle；headIdle=anim_head_idle；head=空（body 同定义）；attachment.target=head；attachment.track=anim_stem；shoot.layer=head；shoot.animation=anim_shooting；startFrame54/end92/frameCount39；rate38；counter100；muzzle（动态） body anim_stem + offsetX34, offsetY-33（fallback 参考 P_08/PeaShooter）。GatlingPea.json animations：anim_idle 4..28 (25f)、anim_head_idle 29..53 (25f)、anim_face 29..92 (64f)、anim_shooting 54..92 (39f)、anim_blink 1..3 (3f)。
- bodyRate 两次 roll：10..15 然后 15..20。blink: attachTo=head，attachTrack=anim_face，anim_blink 3f，15fps。shadow 默认 (-3,51)、scale1。plantDrawHeightOffsetY 0。
- 无新 asset；已有的 PEA 及 pea 音效可直接用。
- **风险**：不可破坏其它 shooter；Gatling 的 head reanim 是否与 Repeater 完全一样的 attach 路径，需 ActorSprite 两帧验证（head 独立对象、挂 overlay）；4 发是否都在 muzzle 对齐，建议截图看 4 颗流。

### 2.2 P_42 TWIN_SUNFLOWER — S

**原版与数据**：Plant.cpp:91（150/5000/NORMAL/2500/HP300）；MakesSun 包含 TWIN（1002）；初始生产计数 MakesSun=>RandRangeInt(300, launchRate/2)=300..1250（190-196）；到点重置 RandRangeInt(launchRate-150,launchRate)=2350..2500（1035）；按源顺序：PlayFoley(SPAWN_SUN) → AddCoin(COIN_SUN) → **再 AddCoin(COIN_SUN)**（1053-1056），两个都是 mX,mY 的 FROM_PLANT，每个价值25 → 每轮 50，不是 25×2 合并成一个 50 币。RNG：上一轮已消耗的随机数必须发生在两枚 coin 的 AddCoin 抽样之前，现有 SunProducer 的 Cue→SunRequest 顺序要保留，再加第二发（同 tick）。

**复用/缺口**
- 复用 SunProducerComponent：已有 firstMin/Max（300..1250）、intervalMin/Max（2350..2500）、sunValue25、production glow、SunProduced event。缺：只调一次 SunRequest。加通用 sunCount（默认1）即可；Twin 设 2。每次 Tick 到点重置一次 RNG（只 NextRange(intervalMin, intervalMax+1) 一次），播一次 spawn_sun，调用两次 SunRequest。不要额外加 RNG。
- 无额外行为/子弹；Twin 不是 nocturnal。

**视觉**
- TwinSunFlower.json：anim_blink2 0..3 (4f)、anim_blink 4..8 (5f)、anim_idle 9..33 (25f)、anim_face/anim_face2 9..33 (25f)。body=TwinSunFlower；bodyIdle=anim_idle；无 head、无 shoot。
- **Blink 特殊**：Plant.cpp 2952-2964 选 Rand(2)==0 → anim_blink + attach anim_face；否则 anim_blink2 + attach anim_face2。当前 PlantBlink 有 weights/ClipRoll（可设 ClipRoll=2 weights1/1），但 BlinkDefinition 只有单一 AttachTrack，**无法按 clip 换挂点**。需要给 BlinkClipDefinition 增可选 attachTrack（并让 ActorSprite 按选中 clip 挂 overlay），否则视觉只对一半。初始 blink countdown 400+Rand(400) 通用。
- bodyRate 仅 10..15。shadow 默认 (-3,51) scale1。height 0。无新 art。

### 2.3 P_43 GLOOM_SHROOM — M

**原版与数据**：Plant.cpp:92（150/5000/SHOOTER/200/HP300）；nocturnal（IsNocturnal 5093 包括 GLOOM），白天 SetSleeping(true)（187-188）；本数据已有 nocturnal:true + plantSleep（sleepAnimation anim_sleep; Z reanim offset x50,y28,z2; rate6..8; 无 sleep track 时 wake rate 1 etc.），只缺有 reanim 后的实际睡眠体。注意 SetSleeping 对 GLOOM 的 sleep Z 位置 y 比通用少12（547-548；当前数据 reanimOffsetY=28 已是 40-12，保持）。
- 攻击范围：GetPlantAttackRect(GLOOM)=Rect(mX-80,mY-80,240,240)（5184）；FindTargetZombie 对 GLOOM 允许 row dev -1..+1（4807-4813）；GetDamageRangeFlags=9（ground|dog，628-630）。
- FindTargetAndFire（776-780）：body anim_shooting PLAY_ONCE_AND_HOLD blend20 rate **14fps**，mShootingCounter=**200**。
- UpdateShooting（3218-3229）：counter 136/108/80/52 时 AddAttachedParticle(mX+40,mY+40, RENDER_LAYER_PARTICLE mRow, PARTICLE_GLOOMCLOUD)；counter 126/98/70/42 时 Fire(nullptr,row,primary)。对应 ShotTick 64/92/120/148（cloud）和 74/102/130/158（fire），每次4个 burst。
- Fire（4485-4488）：DoRowAreaDamage(20, 2U); return; 无总 cue；DoRowAreaDamage（674-718）对每个命中：aDiffY=mRow-z.mRow（Boss 时强制0）；|diffY|<=1；aZombie.mOnHighGround == IsOnHighGround()；EffectedByDamage(9)；GetRectOverlap(attackRect, GetZombieRect()) > 0（严格）；每个命中 TakeDamage(20, flags2=HitsShieldAndBody) → 再 FOLEY_SPLAT（每次命中一次，含护甲命中也 splat）。四轮分别都遍历全部命中者，因此目标每轮独立吃 20+20+20+20（会被打得血/盾都掉）。
- UpdateShooter：launchRate 200，reset 200-Rand(15)；到点仅在 3x3 的 FindTargetZombie 成功时才 start shot；否则只有 cooldown 重置与 RNG。

**复用/缺口**
- 无 3x3 伤害组件；RowAreaAttackComponent 只同行，单次，带 FUME cue，不适用。建议新建 generic gloomShroom 或扩展 RowAreaAttack 加 rowSpan:1, rectY, burstCount:4, cloudCounters, skipEndCue 等，但扩展现有 Fume 高风险；独立组件最稳。
- 需新 host area 查询/命中（见 §1.4-3）；不能把 RowAreaDamageSpec 硬用 row±1（它只同 row）。可在 ActorSceneBridge 加 GloomAreaDamageRequest(source, rowSpan, left,right,top,height, damage, flags, rangeFlags)，按 Snapshot 顺序和 GetZombieRect 的 top（Y-Altitude+BodyTopOffset? 注意源 GetZombieRect 的 y 是 mY - mAltitude，高 115；项目 Snapshot 有 Altitude/BodyTopOffset）做 240×240 的 strict overlap。
- 粒子：GLOOMCLOUD 缺，见 §1.5；4 个 emitter 朝四方向，用现有 PuffShroom_puff1。每次 AddAttachedParticle 的渲染层是 RENDER_LAYER_PARTICLE 行 mRow（项目 RowBandZ.Particle(row) 类似 Fume cloud 的 z）。粒子位置 mX+40,mY+40。
- 睡眠/唤醒：现有 PlantSleep 规则应可以用新增 body reanim 激活；但需检查当前没有 body reanim 时 dataOnly 的 sleep contract 相关测试（PlantSleepR59Tests:445-473 把 P_43 当唯一剩余 bodyless dataOnly 夜间植物）— 实现后该测试必须改/删（不可再断言 dataOnly）。GLOOM 在白天 spawn 后 be asleep，且其 attack component 必须像 ShooterComponent 一样先 if actor.Sleeping return（UpdateAbilities 2542-2543 早退）。Coffee Bean 唤醒后的 wakeUpCounter 继承在升级时也重要。

**视觉**：GloomShroom.json animations anim_blink 0..4(5f)、anim_idle 5..23(19f)、anim_sleep 24..42(19f)、anim_shooting 43..70(28f)、anim_face 5..70(66f)。body=GloomShroom；bodyIdle=anim_idle；shoot.animation=anim_shooting；无 head。bodyRate 10..15；blink anim_blink 5f attach anim_face；shadow offsetY47 x-3 scale1.3；height 0。nocturnal= true，plantSleep 已存在可沿用/补足。
- 风险：4 hits ×20 会快速触发盾/甲死亡和受击管线；要测试在 3 行、高台和不合格种类（flying/submerged）的命中条件。Gloom 对潜水的 Snorkel 仅 ground|dog 不可命中；对 Vaulting 的 OffGround 不可以；沿用 EffectedByDamage(9)。**不要用半径或圆形**，是 240×240 rect。

### 2.4 P_44 CATTAIL — M~L

**原版与数据**：Plant.cpp:93（225/5000/SHOOTER/150/HP300）；IsAquatic 包括 CATTAIL（5111-5118），IsFlying 不含，所以放置需 LilyPad 升级（见 §1.1），之后无 LilyPad 仍在 normal slot；isAquatic 的浮动绘制（PlantDrawHeightOffset 3550-3572）是 2px sin 浮动，不改变逻辑 mY。已 data Placement.hostsPumpkinWithoutLilypad（2823-2829 的 shell 例外）。
- 初始 launchCounter=RandRangeInt(0,150)（190-196）。
- UpdateShooter（946-998）：到点重置 150-Rand(15) 后调 FindTargetAndFire；另 **mLaunchCounter==50 时再 FindTargetAndFire**（983-986）。所以每个约136..150 tick 周期有 2 发（第二发总在重置后 50 tick 处；间隔 86..100 tick）。
- FindTargetAndFire（781-785）：body anim_shooting PLAY_ONCE_AND_HOLD blend20 rate **30 fps**，mShootingCounter=**50**。
- UpdateShooting（3237-3247）：Cattail 的 else-if 在 counter==**19**（ShotTick31）时**才** FindTargetZombie(row, PRIMARY)，找到目标才 Fire(aZombie,row,PRIMARY)；找不到则本次空放并走完动画。不是 counter==1；也不是无目标就取消整个射击（动画已放）。
- FindTargetZombie 的 Cattail 特例（4771-4906）：跳过 row 过滤（4805：只有非 CATTAIL 才做 row 检查）；攻击矩形 Rect(-BOARD_WIDTH,-BOARD_HEIGHT,2*BOARD_WIDTH,2*BOARD_HEIGHT)（5186），实际只受 EffectedByDamage(11) 约束；每 zombie 权重 = -Distance2D(plant.mX+40,plant.mY+40, rect中心)；若 zombie->IsFlying() 加 10000（4887-4895）→ 空中气球优先，其次最近。最大权重者，平局取先出现（严格 >）。GetDamageRangeFlags(CATTAIL)=11（ground|flying|dog，631-632）。
- Fire（4574-4578, 4752-4757）：origin=mX+20,mY-3（再花盆 -5）；PROJECTILE_SPIKE 20；新 projectile：mVelX=2,mMotionType=MOTION_HOMING,mTargetZombieID=this target；mDamageRangeFlags=11；mRow 传 mRow（theRow 为 mRow）。FOLEY_THROW。
- homing 数学/碰撞见 §1.3。强调：目标死了不重选，飞出界死；本弹只对锁定目标判定（不碰其他僵尸）；row 每 tick 按 (mPosX,mPosY) 求回；shadowY += velY；旋转 = -atan2(velY,velX)；初始 rotation 0。
- 数值注意：ZombieTargetLeadX(0.0f) 返回的是目标当前 centerX（lead 0）；目标中心 Y=zombieRect.mY+mHeight/2（不是 body top offset）。用 snapshots 时以 X+Body.Left+Body.Width/2 与 Y - Altitude + BodyTopOffset + ... 对齐；不能简单用 X、Y。

**复用/缺口**
- 复用：ShooterComponent 的 cooldown 结构、动画/状态（ShotTick/ShotFrame）、ActorSprite.Shoot 驱动；SPIKE 图像和矩形；已有 IActorHost.TryGetZombieTargetInRow（但不能全行距离）。缺：全行距离选敌 + flying 优先（新 host 方法/纯规则）；同一次 active shot 在 counter19 释放（ShooterComponent 新 releaseCounter 数据字段）；launchCooldown==50 额外 shot（新字段约定）——当前 _secondaryLaunchCounter 只做 _launchRate - secondaryStartDelayTicks，不可复用；两发都各开一次 shoot 动画（第二发也 FindTargetAndFire→动画开始）。注意 counter reset 时只有目标存在才 StartShot；无目标不启动动画。
- 新 ProjectileMotionKind.Homing + HomingSpike projectile；要能把 target handle 随 spawn 传入（现 SpawnProjectileRequest 参数只 owner/projectile/x/y/row/direction/flags）。建议新 host request SpawnHomingProjectileRequest；若 target 已死/为空则不 fire（counter19 时再查）。

**视觉**
- Cattail.json animations：blink 0..4(5f)、idle 5..23(19f)、face 5..39(35f)、shooting 24..39(16f)。body=Cattail；bodyIdle=anim_idle；shoot.animation=anim_shooting；start24/end39/frameCount16/rate30/counter50；无 head。bodyRate 10..15；blink anim_blink 5f attach anim_face；**无 shadow**；height 0（水中浮动交给既有逻辑）；无新本体 art。
- bodyRate 的 generic 10..15，不重 roll（不是 pea head family）。初始 launch counter 0..150。

**风险**：homing 是唯一会跨行且只验目标 rect 的子弹；需求回归 Cactus SPIKE（不能改用 CATTAIL_SPIKE）、Star/Pea 等碰撞顺序；跨行后 Row 影响 z 层，需按源在 UpdateMotion 后重算；锁定目标死亡的残留弹要飞出界死；气球飞行时优先与 flag 11 的兼容；Cattail 放置升级会删除 LilyPad，注意 PlantStackRules 下的 FindPlantsAtCell / pumpkin on cattail / LawnMower/Bungee/铲子；第二发时 cooldown 机制与现有 Shooter AttackCooldown 可能被 ShotActive 等逻辑错误 gate，移植时要专门 oracle。

### 2.5 P_45 WINTER_MELON — M

**原版与数据**：Plant.cpp:94（200/5000/SHOOTER/300/HP300）；FindTargetAndFire 797/786-813 走 body 分支（非 head）：anim_shooting blend20 rate **35**，mShootingCounter=**36**；Fire 4528-4530 → PROJECTILE_WINTERMELON；FOLEY_THROW（4543）+ FOLEY_SNOW_PEA_SPARKLES（4544-4547）；origin mX+25,mY-46（4569-4573）；之后同 CABBAGE/MELON 的 LOBBED arc 计算（4682-4723：rangeX=targetLead(50)-x-30, min40, /120, velZ=rangeY/120-7, accZ0.115；Pogo带杆/dolphin -60, snorkel -40, boss 行8）。
- Projectile：表 45 damage80；rotation -2π/5 与 RandRangeFloat(-.08,-.02)（109-113）；IsSplashDamage 为 true（392-401）；GetDamageFlags 对 WINTERMELON：HITS_SHIELD_AND_BODY（bit1）+ DAMAGE_FREEZE（bit2，420-423），不像普通 LOBBED 那样 bypass shield（411 的 else-if 不会走）。DoSplashDamage：直接目标原伤80，其它同 IsZombieHitBySplash 条件（rowdev<=1, EffectedByDamage(rangeFlags13), 矩形 overlap>=0；462-509）；溅射=80/3=26，max=80*7=560，超过时按原公式；所有候选（含 direct）都以同一 flags TakeDamage → TakeHelmDamage/TakeBodyDamage 里若含 DAMAGE_FREEZE 就 ApplyChill(false)（7735-7738,7835-7838）。所以 **每个实际掉血的溅射候选都变冷 1000 tick、速度因子0.4**（不是只直接目标）。ApplyChill（7526-7544）：CanBeChilled，初试0→>0 才 FOLEY_FROZEN，mChilledCounter=max(1000,old)，UpdateAnimSpeed。CanBeChilled 排除 Zamboni/Bobsled队/钻地/rising/死亡/mindcontrolled 等（8039-8063）。
- UpdateLobMotion：WINTERMELON 的 minCollisionZ=-35（554-556），groundZ80；年龄>20 的 rising / minZ 等 gate 同 Melon；命中时 PlayImpactSound 对 MELON/WINTERMELON 播 FOLEY_MELONIMPACT（800-804）；DoImpact 对 WINTERMELON 加 PARTICLE_WINTERMELON，位置 aLastPosX+30,aLastPosY+30、renderOrder+1（844-856；不是 MelonSplash 粒子）。
- Splash 死亡分支 DoImpact(nullptr) 也会 DoSplashDamage（因为 IsSplashDamage 包括 WINTERMELON，无 direct 目标时所有命中候选仅26）→ 同样要 chill。

**复用/缺口**
- 复用：ShooterComponent 的 shooter + holdShotAfterRelease:true（与 MELON 相同的 shoot 配置，counter36 rate35 frameCount38，origin25,-46）。“Melon family” 溅射路径（MelonSplashRules + LevelRuntime.Update.cs:572-630 + 615-629）要扩 winter 分支；chill 的 host ApplyChillToActor（IActorHost/ ActorSceneBridge?) 已有。
- 缺：新 projectile 定义 WINTERMELON（含 chill 字段）及 DamageFlags.Freeze 或等效显式 ApplyChill；目前 DamageFlags 无 Freeze 位（CombatDamage.cs:12-50），而 straight snowpea 只是 combat.ApplyChillToActor 单独调用（Update.cs:721-727）。**建议明确**：在 winter splash 每个损血目标应用 chill（第一次冻上播 frozen cue），不要改全局 DamageFlags 语义影响其它。
- 新粒子 WinterMelonImpact 缺失（§1.5）。
- 升级：只能种在 MELON_PULT 上（§1.1）。

**视觉**：WinterMelon.json animations：blink0..4(5f)、idle5..35(31f)、face5..73(69f)、shooting36..73(38f)；body=WinterMelon；bodyIdle=anim_idle；shoot.animation=anim_shooting start36/end73/frameCount38/rate35/counter36/origin25,-46；无 head；bodyRate10..15；blink anim_blink5f attach anim_face；shadow offsetY47 x-3 scale1；height0。投射物图 WinterMelon_projectile.png (55x48) 已在 reanim/textures/reanim 下（不要写成单独的 images 新文件）。无本体新 art；缺的只有 WinterMelonImpact 粒子和图。
**风险**：splash 目标必须用同一套 MelonSplashRules（rowdev<=1，rect 60 宽或 Winter 同宽? 源 GetProjectileRect 对 MELON/WINTERMELON 都是 default? 需查 1181-1188；现有 MelonSplashRules 按 melon 60 宽/中心，应对 winter 相同）与伤害 flag；chill 应在伤害时按每个目标“实际受到伤害”判定（如盾/无头/冻结免疫）— 用现有 CanBeChilled/ApplyChill；不要重复播放 frozen cue；升级替换后原 MELON 的冷却/卡充能仍照卡（新卡 5000）。

### 2.6 P_46 GOLD_MAGNET — M~L

**原版与数据**：Plant.cpp:95（50/5000/NORMAL/0/HP300）。**不是 nocturnal**（IsNocturnal 的列表不含 GOLD_MAGNET，5081-5094）；只有 PlantInitialize 的 SetTruncateDisappearingFrames（312-315）额外处理。初 launchCounter=0（launchRate 0）。
- UpdateGoldMagnetShroom（2238-2307）完整状态机（状态复用 MAGNETSHROOM_SUCKING=26 / CHARGING=27 / READY=1 等；从 Plant.h 状态枚举/既有 MagnetShroom 常量）。
  - 每 tick 遍历 mMagnetItems（最多 MAX_MAGNET_ITEMS，Plant.h 通常5）：向 (mX+DestOffsetX, mY+DestOffsetY) 收缩；若距离<20 → 按 itemType 取 CoinType（silver/gold/diamond）→ mApp->mPlayerInfo->AddCoins(value) + mBoard->mCoinsCollected += value + FOLEY_COIN → 清槽；否则 speed = PvzpAnimateCurveFloatTime(30,0,aDistance,0.02,0.05,LINEAR)，pos += vector*speed；并置 isSuckingCoin。
  - state==CHARGING：countdown==0 → READY（仅此）。
  - state==SUCKING：body anim ShouldTriggerTimedEvent(0.4f) → FOLEY_MAGNETSHROOM + GoldMagnetFindTargets()；anim loopCount>0 且 !isSuckingCoin → PlayIdleAnim(14.0f); state=CHARGING; countdown=RandRangeInt(200,300)。
  - else(READY/其他)：若 !IsAGoldMagnetAboutToSuck() 且 Sexy::Rand(50)==0 且 FindGoldMagnetTarget()!=null → mBoard->ShowCoinBank(); state=SUCKING; PlayBodyReanim("anim_attract", PLAY_ONCE_AND_HOLD, 20, 12.0f)。
- IsAGoldMagnetAboutToSuck（2219-2236）：遍历所有植物，活、非 NotOnGround、GOLD_MAGNET、state==SUCKING、取 body anim，animTime<0.5 → true。它是多金磁共用冷却的 gate。
- FindGoldMagnetTarget（2161-2182）：遍历 mCoins；!dead；IsMoney()（仅 silver/gold/diamond）；mCoinMotion != COIN_MOTION_FROM_PRESENT；!mIsBeingCollected；mCoinAge >= 50；按 Distance2D(mX+mWidth/2,mY+mHeight/2,coin.mPosX+mWidth/2,coin.mPosY+mHeight/2) 最近。返回首个最近（严格 <）。
- GoldMagnetFindTargets（2184-2217）：循环填满所有空磁铁槽；每次再 FindGoldMagnetTarget（因为被选 coin Die 后下一最近）。槽 pos = coin.mPosX+15,mPosY+15；destOffsetX=RandRangeFloat(20,40)；destOffsetY=RandRangeFloat(-20,0)+20（即 0..20）；itemType=SilverCoin/GoldCoin/Diamond 对应；coin->Die()。所有随机数用共享 board RNG。
- 变量：GOLD_MAGNET 也出现在 DrawMagnetItemsOnTop（1974-1984）；显示时 coin item 的绘制缩放为1.0（而装备物品 0.8），见 Plant.cpp 3772-3799 / 3794-3799。

**复用/缺口**
- 复用：MagnetItemState/MagnetItemType（World4Magnet.cs:7-45）可原样用，磁铁物品槽最多 5、payload 表扩展（SilverCoin=18/GoldCoin=19/Diamond=20 已有）；PlantZombieActors.World4R155.cs:120-200 已有逐槽 Sprite2D 绘制引擎，但 ResolveMagnetItemSprite 的 switch 没有 18/19/20（default:false），需要加 coin_silver_dollar.png / coin_gold_dollar.png / Diamond.png，并把 scale 改成 1.0 for coin types；World4Magnet 里原 MAGNETSHROOM 的 DrawMagnetItemsOnTop/presentation 判断只对 HasComponent("magnetShroom")，gold magnet 新组件要接同一渲染逻辑（复用绘制函数，避免重复）。图这三张都已在 startup_slice/reanim/textures/reanim（验证存在）。 
- 缺：新 goldMagnet 组件（或让 MagnetShroomComponent 支持另一种模式；建议独立明确, shared MagnetItemState 复用）。缺 host coin API（见 §1.4-4）；缺 ShowCoinBank 调用；缺读 body animTime<0.5 的时机数据—建议用组件内“进入 SUCKING 的 tick 数”近似（0.5s=50 ticks；anim_attract 12fps 31帧 →循环2.58s）或让表现/状态提供 GoldMagnetSuctionStartTicks；要与原版 ShouldTriggerTimedEvent(0.4) 对齐（40 ticks 后，按源 anim time 尺度），需做 oracle。
- IsMoney 的过滤和 mCoinMotion（FROM_PRESENT 不吸，FROM_PLANT sun 不是 money 天然排除；Marigold 的 COIN_MOTION_COIN 是 money；computed drops silver/gold/diamond from non-present）；mCoinAge>=50 不计被收集/飞行中；coin->Die() 不要让 ScoreCoin 或任何钱包入账/levelCoinsCollected/CoinDrop 统计。到点 credit 只在 wallet + _coinsCollected，不增加 _levelCoinsCollected；不要二次保存或重播重复入账（存读档需考虑）。
- 视觉：GoldMagnet.json animations：blink1..3(3f)、idle5..51(47f)、face5..82(78f)、attract52..82(31f)。body=GoldMagnet；bodyIdle=anim_idle；无 head/shoot；state进入SUCKING由组件驱动 body anim_attract；其余 anim_idle；bodyRate10..15；blink anim_blink3f attach anim_face；shadow 默认(-3,51) scale1；height0。

**风险**：golden magnet 的 Rand(50)==0 每 tick 都要抽（即使在 charging/ready? 源在 else 分支只在 not CHARGING/not SUCKING 时抽，即 READY/other）。必须把握状态机抽 RNG 的分支和顺序（影响全盘 RNG）；带 animTime<0.5 的 aboutToSuck gate。吸收金币期间 anim_attract 播放的 31 帧按 12fps →约 258 tick；loopCount 端需对齐现有 World4Magnet 的 _suckAnimTicksRemaining 做法（源 loopCount>0 在下一次 Update 检测）。最大5个槽，多个金币依次填满。不要抢 sun/其他 coin。

### 2.7 P_47 SPIKEROCK — S~M

**原版与数据**：Plant.cpp:96（125/5000/NORMAL/0/HP）；PlantInitialize 461-463 设 HP=**450**；IsSpiky() 671 包括 SPIKEROCK；IsUpgrade 5131；**无阴影**（3813-3814）；height 基础 21 & row rules +6（见 §1.2）。
- UpdateSpikeweed（1282-1312）复用给 SPIKEROCK：SpikeweedAttack（1268-1280）同 anim_attack PLAY_ONCE_AND_HOLD blend20 rate18；cue SOUND_THROW；state=ATTACKING、mStateCountdown=100。ATTACK 中：countdown==0→NOTREADY；**SPIKEROCK 在 countdown ==70 和 ==32 各 DoRowAreaDamage(20,33U)**（Spikeweed 仅==75 一次）。attack clip 取 anim_attack 15 frames（Spikeweed 10f），rate18 → ceil(15*100/18)=84 ticks 后 loopCount>0 → PlayIdleAnim(RandRangeFloat(12,15))（同现有组件做法）；state 仍持续100。
- 攻击矩形 GetPlantAttackRect: mX+20,mY,mWidth−50=30,mHeight（5177-5178）；rangeFlags 默认1（GetDamageRangeFlags default 638-639）。DoRowAreaDamage 713-714: 每个命中 TakeDamage(20, flags33=BypassShield|Spike) 并 FOLEY_SPLAT。普通僵尸：血和盾都掉（bypass shield 直接身体；盾存在时 TakeDamage 会先 shield 吗？BypassShield 跳过 shield 直接 body/helmet）。车辆（ZAMBONI / CATAPULT，源码 698-711）：若 flags 含 Spike，aDamage=1800；若 mSeedType==SPIKEROCK → SpikeRockTakeDamage() 而不是 Die；然后 z.TakeDamage(1800, flags33)。因此每次计数命中车辆都会使地刺王 −50 HP。
- SpikeRockTakeDamage（647-667）：**先调用 SpikeweedAttack()**（开启/续 ATTACK 动画、state/countdown=100），然后 mPlantHealth -= 50；≤300 隐藏 bigspike3 渲染组；≤150 隐藏 bigspike2；≤0 → PlayFoley(FOLEY_SQUISH); Die()。即每次 vehicle 伤害都会重启一次 attack（重设 countdown=100）。一个 cycle 内 countdown 70/32 两次命中车辆 → 每次触发 −50；若车辆在范围内导致死也先走上述。
- SquishAllInSquare（Zombie.cpp 6483-6503）：只有 ATTACKTYPE_DRIVE_OVER 会 skip IsSpiky；CHEW 不 skip；Gargantuar 对 SPIKEROCK 的 SMASH 特判（2105-2120）：先本身 TakeDamage(20,32)+对 rock 调 SpikeRockTakeDamage()，若 rock 死亡 → SquishAllInSquare(CHEW)。项目当前 ActorSceneBridge.SquishPlantsInCellRequest 2025-2029 对所有 attack 类型 skip HasComponent("spikeweed")，且 GargantuarComponent 没有 Spikerock 20/flag32 反伤分支 → 需修，否则 W5 Gargantuar 能直接忽视地刺王。
- 车辆伤害可能涉及 Catapult (zombie has SpikeReaction) / Zamboni，两个都要 vehicleHits*50；若 result.DestroysPlant 目前只由 reaction 导致，SPIKEROCK 应**不**据此立刻 Die，而是按 50 递减（如 450→400→...→0），只有 ≤0 才 remove；不要错误地把 DestroysPlant=true 当死亡。

**复用/缺口**
- 可复用：SpikeweedComponent 大体结构（attack state/ticks/clip/idle rate/RNG 等）；在同一个组件上参数化：damageAtCountdowns:[70,32]（现有单 damageAtCountdown 是 SPIKEWEED 75，向后兼容）、attackAnimationFrames:15、selfDamagePerVehicleHit:50、vehicleSelfDamageInsteadOfDestroy:true、hiddenTracksByHealth:[{maxHealth:300,hide:["bigspike3"]},{maxHealth:150,hide:["bigspike2"]}]。将 P_47.components 设为 [{health},{spikeweed,params...}]（用同一 component type 使所有 HasComponent("spikeweed") 的 IsSpiky 逻辑自动适用）。如果判定不能共用，再加独立 spikeweed 变体仍要让 HasComponent predicate 通用化。
- 桥接：SpikeweedAttackRequest 已有 VehicleHits/DestroysPlant，但为了扣除每次 vehicle 的真实伤害，建议在 spec/target 回调中立刻应用自伤（源在同次 DoRowAreaDamage 循环内先 SpikeRockTakeDamage，再 z.TakeDamage；顺序影响死亡/掷出）；或在结果中拿 vehicleHits=次数然后 Health -= 50*VehicleHits，对多个 vehicle 等重复。SpikeRockTakeDamage 每次还调用 SpikeweedAttack（重置 countdown=100）,一次 DoRowAreaDamage 多次 vehicle hit → countdown 被重置多次；需对齐（按源逐命中回调处理最好，别简单在函数结束后一次性扣）。
- 表现：AssignRenderGroupToTrack("bigspike3", RENDER_GROUP_HIDDEN) / bigspike2 在最大 health 阈值隐藏；项目目前只有静态 hiddenTracks，需要新增血量-隐藏组数据 + 让 ActorSprite 根据 Health/阈值应用（P_31 Pumpkin 的 healthStage 可能是类似先例；可复用状态不重造）。tracks 有 bigspike1/2/3，现有 JSON images 7 个全部在 slice。HP 初始 450。
- 新 component 参数加入 ComponentParameterRules 白名单；Test count KnownComponentTypes 不变 if reusing spikeweed.

**视觉**：SpikeRock.json animations blink0..2(3f)、eye_leftbrow0..32(33f)、eye_rightbrow0..32(33f)、idle3..17(15f)、face3..32(30f)、attack18..32(15f)。body=SpikeRock；bodyIdle=anim_idle；shoot none。
**风险**：Gargantuar/车辆交互、2次伤害/周期、track 隐藏、读档/新植物的 Spikeweed 功能回归；Spikeweed 的“一次命中即 Die 车辆”只有 flags 32 时；别让 SPIKEROCK 在 DoRowAreaDamage 的 20 普通伤害里扣血（它只在 SpikeRockTakeDamage 路径 −50）。数值 450 在 actors.json 已有，不随 upgrades 保留旧血（新种满血 450）。

### 2.8 P_48 COB_CANNON — L

**原版与数据**：Plant.cpp:97（500/5000/NORMAL/600/HP300）；把 mShootingCounter 用作 firing countdown（非 UpdateShooter，因为 mSubclass NORMAL 不调用 UpdateShooter）。plantRect [0,140,80]，双格归属（§1.1）。
- **放置/合并**（§1.1）：只在相邻两格 KERNEL_PULT 并且 pot 状态相同、无 pumpkin 时；点击左格才 OK；吃掉两棵 kernel，保留盆；之后在左格 x 存一个 Cob。GetPlantsOnLawn 对 gridX=x 或 x+1 都视作 normal。IsValidCobCannonSpotHelper 对每格要求有 KERNEL_PULT（cannon 自身不算）且无 pumpkin。
- **生命周期**（Plant.cpp 443-451, 1669-1706, 3401-3415）：
  - PlantInitialize（in play）：state=STATE_COBCANNON_ARMING，stateCountdown=**500**，body=anim_unarmed_idle（loop, 12fps? default fps）。
  - UpdateCobCannon：ARMING：countdown 由 UpdateAbilities 每 tick 先减（2547-2548）→ 0 时 state=LOADING，PlayBodyReanim(anim_charge, ONCE_HOLD, blend20, rate12)。LOADING：ShouldTriggerTimedEvent(0.5) → FOLEY_SHOOP；reanim loopCount>0 → state=READY，PlayIdleAnim(12.0f)。READY：每 tick 将 CobCannon_cob 轨道颜色设为 GetFlashingColor(mBoard->mMainCounter,75)（闪烁提示）；FIRING：ShouldTriggerTimedEvent(0.48) → FOLEY_COB_LAUNCH。
  - 点击 READY cob（Plant.cpp 4185-4201）：清 cursor、设 CURSOR_TYPE_COBCANNON_TARGET、mCobCannonPlantID=this、mCobCannonCursorDelayCounter=30、mCobCannonMouseX/Y=click。Board::Update 5764-5766 递减该 counter。MouseDownCobcannonFire（Board.cpp 3592-3611）：clickCount>=0 且 y>=80；若 delay>0 且与 mCobCannonMouseX/Y 距离<100 → 忽略（防误触）；否则 plant.CobCannonFire(x,y)；无论是否发射 ClearCursor。CursorObject::Draw（212-221）：cursor target 时若鼠标命中 OBJECT_TYPE_NONE 且 y>=80 → 画 IMAGE_COBCANNON_TARGET at (-11,7)。MouseHitTestPlant 在 target cursor 下返回 false（4082-4083）；Board::UpdateCursor 对 READY 植物显示手指（2999-3002）。
  - CobCannonFire(targetX,targetY)（4461-4475）：state=FIRING；mShootingCounter=**206**；PlayBodyReanim("anim_shooting", ONCE_HOLD, blend20, rate12)（42f，源 JSON 58..99）；mTargetX=targetX−47，mTargetY=targetY；CobCannon_Cob 轨道颜色 White。
  - UpdateShooting（3205-3418）每次先递减 mShootingCounter；counter==1 → 走 else Fire(null,row,PRIMARY)（3305）生成 COBBIG（4758-4768）；counter 到 0 后等 anim loopCount>0 → state=ARMING，stateCountdown=**3000**，PlayBodyReanim(anim_unarmed_idle, LOOP,20,defFPS)（3401-3409）。因此再装填定时约：FIRING 350 tick 完整 42f@12，射弹在开始后205 tick生成；play完→ARMING 3000→charge 125→READY。
  - Fire 对 COBCANNON：projectile COBBIG，flags=127（GetDamageRangeFlags 613-615），origin=mX−44,mY−184（4648-4652），先 FOLEY_THROW（4543）。mMotionType=LOBBED，velX=.001,velY=0,accZ=0,velZ=−8，mCobTargetX=mTargetX−40，mCobTargetRow=PixelToGridYKeepOnBoard(mTargetX,mTargetY)（4758-4768）；细节见 §1.3。
  - 爆炸（625-635, 857-864）：KillAllZombiesInRadius(row=targetRow?, theX=mPosX+80, theY=mPosY+40, radius115,rowRange1, burn=true, flags127)；实际传 mRow（此时已设 targetRow）。随后 DoImpact(nullptr) 播冲击。ApplyBurn 源 8668-8724：body≥1800 或 Boss→TakeDamage(1800,18)；否则 charred 死亡（特殊阶段如 flying 等 300 tick burned）; 爆炸实际伤害不是 300——300 只是 Projectile 定义表的字段，真正生效的是上述对每个合格目标的 ApplyBurn（或 1800）。CobGiant 可在 radius 内杀普通/装甲，按 EffectedByDamage(127) & 圆形与僵尸完整 rect（ExplosionGeometry）判定；row ±1。
- 其他源码：CobCannon 的 Bungee 排除（BungeeStealTarget）需在项目“僵尸排除”与 BungeeComponent.cs:129-131 修正 legacy 名（见风险）；SquishAllInSquare 的 aPlant->mSeedType != SEED_SPIKEROCK 特例；IsValidCobCannonSpot 与 CanPlantAt 等；mCatapultPlantsUsed 由 AddPlant 对 COB? AddPlant 2120-2126 只 CABBAGEPULT/KERNELPULT/MELONPULT/WINTERMELON，COB 不算；Grounded 成就若后续有。
- **RNG**：初始/状态动画是否消耗共享 RNG：body rate 10..15（一次，默认）；blink 400+Rand(400)；无其他如 launchCounter 的随机（mLaunchRate>0 时 PlantInitialize 190-196 也会 roll Rand(0,600)！虽然 COB 不是 shooter，但它的 mLaunchRate=600>0 → 会先消耗一次 RandRangeInt(0,600)，需要保留以 RNG 对齐；mLaunchCounter 之后不用）。所以数据/组件需要保留该初始化 RNG 序列。 

**复用/缺口**
- 无 cob 组件/目标光标/输入；需新 cobCannon 数据 block + component（state machine），或扩展现有 shooter? 不建议硬塞，源用同一个 mShootingCounter 但状态复杂；独立组件更清晰，必须确保 UpdateShooting 的顺序（同 tick 动作）。可复用 host: KillAllZombiesInRadiusRequest（ApplyBurn），SpawnProjectileRequest 新专用 SpawnCobProjectileRequest（target 参数）。
- plantRect 数据可加 {left:0,width:140,height:80} → ActorCatalog 已有 PlantRect; 注意 plantStack FindPlantsAtCell 是列 px 距离<30，不含 COB 双格；PlantStackRules 的 RectOf 等会用到 definition.PlantRect；但 Board GetPlantsOnLawn 的列归属还需在 LevelRuntime.Battle.FindPlantsAtCell、PlantStackRules / 吃 / 南瓜 / 铲子 / 拖拽预览读 cookie 所有地方。**高回归风险**（W5 各关普通植物的吃/南瓜/地刺叠加）。
- 目标 UI：新增 CobCannonTargeting runtime state (SelectedCannonHandle? mouse X,Y, delay ticks) 并在 LevelScene 输入最前层接：Battle 点击在 base/PlantTarget上方时判断 cob→arm；targeting 状态时优先于正常选卡/铲；CursorPreview/tooltip 不显示种卡预览；cursor 图；在 target 状态下的鼠标 Shift/esc 可取消（按现有输入约定）。Board::MouseDownCobcannonFire y>=80 是 widget local; 移植要按项目 scene 坐标减去 board 偏移（需确认）。
- 缺 assets：CobCannon_target.png（必补）、BlastMark、PopcornSplash。
- **Bungee 排除 bug**：BungeeComponent.cs:129-131 使用 LegacyId == "COBCANNON"，而 actors.json P_48 legacyId 是 "COB_CANNON" → 一旦 P_48 implemented/可上场，Bungee 会错误把它当可偷目标；需修成数据化排除或正确 id，并加回归测试。BungeeComponent.BungeeStealTarget 的 source 列表也排除 GRAVEBUSTER；当前 GRAVEBUSTER 已 implementation 应该有排除逻辑，检查同一处。
- Gargantuar 会砸 Cob Cannon 吗？原版 IsSpiky 不包含 COB。Cob 是 normal，会被啃/被砸；SquishAllInSquare 会 squish；需要双列归属/rect 正确才能被点/被吃；如果双列导致吞吃目标位置错，优先验证 W5 roof replay 的场景。
- 其它：cannon 的闪烁 GetFlashingColor(counter,75) 为 presentation-only，需要读取 runtime tick 计算；不要放组件 tick 消耗 RNG。音效 cue 名需查 FoleyCueTable 是否存在 shoop/coblaunch 等（没有则登记）。

**视觉**：CobCannon.json animations：blink1..3(3f)、anim_unarmed_idle 5..23(19f)、anim_face5..99(95f)、anim_charge24..38(15f)、anim_idle39..57(19f)、anim_shooting58..99(42f)。body=CobCannon；bodyIdle=anim_idle；无 head、无 shoot 数据可做（组件驱动）；track 名 CobCannon_cob 用于闪光（大小写注意 source 中 CobCannon_Cob/CobCannon_cob 两处，取 JSON 实际名）；bodyRate10..15；blink anim_blink3f attach anim_face；shadow 无；height0。
**风险（最高）**：新输入状态机 & 双格占位影响普通世界/存档；COBBIG 特例路径不能套普通 Lobbed 的 collision/击地形逻辑（需要 Z<-700 teleport 与 groundZ=-40，且 rising always ignore collision）；ApplyBurn 语义、全屏闪/震动、粒子层；多个 Cob/选择取消/目标越界 (y<80) / 点击在 UI 上不发射（源 MouseHitTest 条件）。初始 ARMING 500+charge 125 ≈6.25s 内不能点击；卡片 cooldown50s 是另外的。

### 2.9 P_49 IMITATER — L（含 UI/存档）

**原版与数据**：Plant.cpp:98（cost0/refresh750/NORMAL/0/HP300 的**模板**）；实际费用/冷却取被模仿类型（GetCost 5024-5034；GetRefreshTime 5069-5078）。IsUpgrade(IMITATER)=false（5125-5136），不是升级；放置按被模仿种子的规则走（Board::GetSeedTypeInCursor 返回 mImitaterType，2020；CanPlantAt 的实参由调用者从 cursor 的 GetSeedTypeInCursor 传入）。选卡只允许 seed 0..GATLINGPEA（不含 GATLINGPEA 本身；ImitaterDialog.cpp:54,99）即 seedIndex 0..39，全为现有已实现（P_01..P_40），且需 HasSeedType（已解锁/拥有）。
- **Chooser**：点击 Imitater 按钮（独立 464,515 50x70；SeedChooserLayout）仅在 mSeedsInBank != num_packets 时打开 ImitaterDialog（SeedChooserScreen.cpp 1011-1020）。对话框 500×600：标题 [CHOOSE_SEED_TO_COPY]；8 列 × 5 行排列被模仿种子，DrawSeedPacket(... SEED_IMITATER, aSeedType, aGrayed?115:255, true,false)，不允许/不推荐的置灰、悬浮 tooltip；点击非禁止种子：chosenSeed[IMITATER].seedState=IN_CHOOSER、mImitaterType=选中类型、x/y=按钮坐标、ClickedSeedInChooser + UpdateImitaterButton（ImitaterDialog.cpp 166-180；GetSeedPosition 89-93；Draw 95-110；SeedHitTest 52-67；灰色 105-106）。把正在模仿的 Imitater 从 bank 拿回 chooser 时清 mImitaterType=SEED_NONE 并按钮恢复（SeedChooserScreen.cpp 486-491）。ChosenSeed.mImitaterType 是逐 seed 存储；种子的 bank 绘制是灰度 Imitater 卡；种下后 cursor.mImitaterType 随 seed packet 带入（SeedPacket.cpp 835 等）。
- **种植**：放置通过被模仿类型的规则；实际 Spawn 的是 SEED_IMITATER 本体，mImitaterType=目标。初始 body=REANIM_IMITATER；PlantInitialize IMITATER 分支：body animRate=**RandRangeFloat(25,30)**（先经通用10..15 roll），mStateCountdown=**200**（316-320）；blink 按通用400+Rand(400)。UpdateImitater（4437-4459）：非 MORPHING 且 countdown==0 → state=STATE_IMITATER_MORPHING；PlayBodyReanim("anim_explode", ONCE_HOLD, blend0, rate**26**)。MORPHING：ShouldTriggerTimedEvent(0.8) → AddPvzpParticle(mX+40,mY+40, RENDER_LAYER_TOP, PARTICLE_IMITATER_MORPH)；anim loopCount>0 → ImitaterMorph()。200 tick 倒计时 +31f/26fps=约120tick 变形动画。
- ImitaterMorph()（4407-4435）：Die() 旧 Imitater；AddPlant(mPlantCol,mRow, mImitaterType, SeedType::SEED_IMITATER) → 新植物的 mSeedType=被模仿类型（所以行为/数据走目标），mImitaterType=**SEED_IMITATER（已变形标记）**；对新 body/head/head2/head3 reanim 设 FilterEffect：默认 WASHED_OUT；HYPNOSHROOM/SQUASH/POTATOMINE/GARLIC/LILYPAD 用 LESS_WASHED_OUT。FilterEffect.cpp 109-141：FilterEffectDoLumSat(lum,sat)：WASHEDOUT lum*1.8,sat*0.2；LESS lum*1.2,sat*0.3（HSL，不是简单变灰）。1.0.0.1051 的 UpdateReanimColor 的 eaten flash 等也有 mImitaterType==IMITATER 的灰阶上限 128（Plant.cpp 2675-2709；非首要）。变形后的植物血量/费用/冷却按所模仿植物（新 AddPlant 默认 300 等；原 Imitater 模板生命300），升级/睡眠行为跟随目标（例：模仿 Fume→其实是 Fume 不是 Gloom；模仿香蒲不可用？Imitater 对话框只列0..39, CATTAIL=43, 所以不可模仿 upgrade 型、Cattail、WinterMelon、Gatling、TwinSunflower、Gloom、GoldMagnet、Spikerock、Cob；可模仿的所有 0..39 中包括 MelonPult 等）。
- **卡面/价格**：Imitater 在 chooser bank 里是灰色 ImitaterSeed（有 target 时是否绘制目标图符？源 DrawSeedPacket(packetType=IMITATER, imitaterType=target) 会绘制灰度目标覆盖图；项目目前只有 IMITATER 卡面无 target），费用/冷却按目标; card cost display target cost, cooldown target refresh. 
- **当前项目状态**：LevelScene.SeedChooser.cs 里的 Imitater 只是普通候选（_chooserHasImitater/button 画 IMITATERSEED）；ChooserSeed 类只有 SeedId/SeedIndex/坐标/状态/CrazyDavePicked（31-42），**没有 ImitaterTargetType**；_chooserSelection List<string>；ConfirmChooser(list) 只字符串；BattleCardState 字段无目标；AddBattleCard 只 cost/recharge from plant.Cost/plant.RechargeTicks（Imitater 模板 0/750，显然不能直接用）；TryPlant Spawn(card.ActorId) 没 target 参数；ActorSpawnRequest 无 imitater 额外字段。全项目 grep 没任何 ImitaterDialog/target 相关（只有卡面/图鉴/布局）。所以需要一整套纵向切面。

**实现清单（建议）**
1. **数据/模型**：ChooserSeed.ImitaterTargetId（或等价）；_chooserSelection 改为含 target 的 record/list（同时保留现有 API 重载给旧测试/快照，默认 target null）；BattleCardState.ImitaterTargetId + 计算 Cost/Recharge；LevelMidlevel 存档/恢复字段；当前 RestoreChooserSelection 等也要带 target；选卡警告和 SeedChooserAdvisor 对 IMITATER 的语义（已识别为 seed 48，不作 upgrade；同 target 的价格显示）。
2. **ImitaterDialog**：点击 Imitater 按钮（仅 bank 未满）弹一个 500×600 模态窗口（标题/背景/按钮边界用现有 LawnDialog 框架）/8×5 网格、可用状态过滤（HasSeedType=已解锁0..39；如已拥有全部则40格；SeedNotAllowedToPick/SeedNotRecommendedToPick 同源）、灰色状态、悬浮 tooltip（源 112-158）、点击后设 target 并飞行入 bank；选中后 bank 卡面/图/费用/冷却显示为 Imitater(target)（灰色滤镜或现有灰度）。返回拾卡时清 target。
3. **种植**：TryPlant 对 Imitater 使用 target definition 做放行/位置/升级判定（Imitater本身不能再做 upgrade base；例如把 Imitater 种在 Repeater 上？源 CanPlantAt 传 target 的 seed type；若 target = REPEATER 且已有 Repeater，相当于 CanPlantAt(REPEATER) 在已占用格：Repeater 非 upgrade→NOT_HERE，不可升级；Imitater 目标如 PEA 只能空位）。成功后 Spawn P_49，并让 actor 记录 ImitaterTargetId（新增 ActorInstance/请求字段）与 mImitaterType 标记；卡片费用/冷却用 target；此时 HP 300/body Imitater/25-30fps/200t 等。
4. **变形组件** imitater：OnSpawn 等 countdown 200 → MORPHING (anim_explode 26fps) → at 0.8s particle → loopend；host 需要 ReplaceWithImitatedPlantRequest：移除旧（Die 不 squish）→ 用 target actor id 在同一格重新 Spawn（保留？）→ 标 IsImitaterCopy / ImitaterWashed；新 actor 用 target 的 definition/reanim/components (所以 Gloom→nocturnal, Fume→sleep, Sunflower→2 sun? 按 base type；基础 0..39 每个都有自己已实现逻辑)，同时保留 Imitater marker 供滤镜。替代方案：一开始就 Spawn target definition 并用 flag 先不可行为…但源码是先 spawn Imitater 且有独立 anim/rate/等待，因此建议真实替换。**需保留已用卡牌冷却和阳光扣费**（发生在种下 Imitater 时，变形不重复扣）。在 200t 内的被吃/铲除/砸死等应正确终止（源 Die 后不 add；直接移除即可）。 
5. **滤镜**：ReanimPlayer 现在只有 tint/extra additive；需要 washed-out shader 或预烘焙颜色变换：HSL luminance *1.8, saturation *0.2（less 1.2/.3）应用到该 actor 的 body（以及头、附件）上。若用 shader，可只在 IsImitaterCopy 时启用；不可改原贴图文件。或者近似到 shader 要明确不是“变灰”而是提亮去饱和。更新 eaten flash 的 mImitaterType 灰阶行为（2675-2709）可后置，但会属视觉差异需记录。
6. **RNG/时序**：初始 10..15 roll 之后 25..30 覆盖（两个 token 都消耗）；blink 400+Rand(400)；200t 等待；anim_explode 31f/26fps；triggered .8s 粒子；变形后新 plant 的初始化又消耗目标 plant 的通用 roll（10..15 etc）；务必以 oracle 对比 RNG 状态/重播。
7. **资产**：ImitaterMorph 粒子缺失（§1.5）。Imitater.json 本体及被模仿 0..39 所有 reanim 均已在（因已实现）。不能只做卡面或不出 dialog。 
8. **测试**：chooser 真实鼠标：选 Imitater → dialog→选 target→bank 飞入→费用/冷却显示；再取回清空；选一个 target=upgrade 不可在 dialog 灰色；种植在合法/非法格（target=Spikeweed 在 roof/pool需要 ground；target=FlowerPot? target0..39 includes FLOWERPOT? seed 32 FLOWERPOT yes 能用? HasSeedType yes；Imitater of FLOWERPOT can plant on roof etc。）；变形后行为（选 target=PEASHOOTER 验证可射击/目标伤害；target=SUNFLOWER 产 sun；target=FUME 睡眠；target=TORCHWOOD 改弹；target=SPIKEWEED 地刺行为；target=PUMPKIN 等已有叠层兼容）——Imitater 必须对 0..39 全部可玩，至少抽样 + 适配已实现全部组件；存档 mid-morph/已 morph；费用/冷却。

**风险**：极高的模型/存档/UI 耦合；选择列表序列当前只有 string 被大量测试/probe 直接使用，改动要向后兼容；Imitater 对话框并非现成；HSL滤镜需 GPU/像素实现；变形替换时植物卡冷却/阳光、统计、教程、存档节点（Midlevel actions 里的 plant action 只记 slot/grid，没有 target 需扩）；Imitater target=正在冷却的升级? 不在 0..39 所以无；target 选择含本场被 ban 的植物（画面灰色不可选）；玩家没拥有某 base seed 的 Imitater target 不在 HasSeedType 列表。建议最后单独阶段，不和 Cob 同批实现，先做 P0→P1→P2→P3。

---

## 3. 建议分阶段顺序（给 w5-m1）

### P0 — 数据骨架 + 升级规则（无新玩法也可单测）
- 写 actors.json 的 9 植物最小真实数据（reanim/bodyRate/blink/shadow/height/组件占位；P_41..P_46.. 等不能一步到位的仍继续 dataOnly 直到行为完成）；加新 projectile 定义（WINTERMELON、CATTAIL_SPIKE、COBBIG）和必要 ProjectileMotionKind。
- 实施升级规则/替换（§1.1）；先把 TwinSunflower + Gatling + WinterMelon 等注册并验 CanPlantAt 合法/非法/roof；更新 PlantStackRules、LevelRuntime.Battle；加纯规则测试。
- 补 5 个 particle 源 + target 图 + loader 注册（§1.5）。可以先做完整资产清单与 SHA/来源记录。
- 更新 ComponentParameterRules、KnownComponentTypes（新组件名会破 DataCrossValidatorTests:123 的 known.Count=50 pin；按新总数改）。
- 不要重跑过时的 actorforge；手改 actors.json + 用 tools/capabilities 重新生成 CURRENT_CAPABILITIES（后面统一做）.

### P1 — 五个“不换输入/存档”的植物（逐个 commit/证据）
1. **TWIN_SUNFLOWER**：SunProducer sunCount=2 + blink 每 clip attach + reanim/bodyRate/blink/shadow 数据。验收 2 个 sun 同 tick、RNG 对源、两次 AddCoin 顺序、sleep 无关。
2. **GATLING_PEA**：Shooter salvo(multi shot counters) + head/attachment/muzzle+34,-33 + 数据。验 4 发/100t、各发 tick、无第五发、正确 idle/rate、与 Repeater 回归。
3. **GLOOM_SHROOM**：gloom area 组件 + hard area request + 四次云/四次伤害 + sleep 接入 + 粒子；验 3x3/±1 row/严格 overlap、4×20、flag2、无 FUME cue、4 cloud 时点、白天睡/咖啡豆唤醒。
4. **SPIKEROCK**：spikeweed 参数化（两次 damage tick、15f clip、vehicle self-damage 50/次、track hide）+ Gargantuar 特判；验 450 HP、每次 vehicle−50、两次/周期、隐藏 bigspike、Bobsled/Zamboni/Catapult 的反伤。
5. **WINTER_MELON**：WINTERMELON projectile + splash/chill + 粒子 + 数据；验 80 direct/26 splash、每命中变冷1000t、newly chilled cue only、frozen immune、无 direct 时全 splash26、impact 粒子位置。
- 每个植物后跑 Core 全测 + 一个机制 probe + 实际窗截图（800×600 与 1280×720）：选卡池49、商店拥有/未拥有、种下、动画、阴影、投射物、受击；一次做一张验收卡。

### P2 — 新 projectile 规则更复杂的两个
6. **CATTAIL**：homing motion + 全行/flying 选敌 + 双发 cooldown + Cattail placement（LilyPad upgrade、hosts pumpkin 特例、无阴影、浮水）。验 target priority、跨行弹道、锁定后不重选、只有锁定的目标受伤、影子跟随、Cactus SPIKE 回归。
7. **GOLD_MAGNET**：goldMagnet 组件 + host coin API + magnet item 绘制扩展 + ShowCoinBank/入账；验 coin age/motion 过滤、slot 填满、到点入账与 mCoinsCollected、不增 levelCoinsCollected、Rng50 与 aboutToSuck、与普通 MAGNET_SHROOM 区分（Still nocturnal，金磁不睡）、不吸 sun。

### P3 — 输入/UI/存档重项
8. **COB_CANNON**：双格占位 + 合并两 KERNEL_PULT + 状态机 + COBBIG 飞行/爆炸 + 新光标/目标输入 + 缺图粒子 + Bungee exclusion bug fix + Gargantuar/吃/铲双格回归。验 2 格占用/单格不能种、pot parity、ARM 500→charge→READY、click delay30/100px、fire 206/发弹 tick/3000 reload、爆炸 115/±1/ApplyBurn、shovel/南瓜/啃/boom、Bungee 不偷、存档。
9. **IMITATER**：chooser→dialog→target 模型→卡片费用/冷却→放置按 target→200t→morph→替换 target + washed 滤镜 + 粒子 + 所有 0..39 目标抽样行为 + 存档/回选/清 target。建议最后。

**P 阶段的定义**：每个阶段均须可单独验收/可回滚；状态 status 只在该植物完成并过审后才从 dataOnly 改 implemented（不要提前改）。

---

## 4. 验收清单（沿用既有流程，按每株/全量勾）

### 4.1 数据/静态
- [ ] 9 个 plants actors.json：status=implemented；reanim/bodyRate/blink/shadow/height 等与 §2 表一致；components 类型/参数已在 ComponentParameterRules 白名单；evidence 有版本+源行；P_47 HP450/P_48 pot/plantRect/P_44 hostsPumpkin。
- [ ] 新 projectiles 定义（WINTERMELON/CATTAIL_SPIKE/COBBIG）id 与 P_45/P_44/P_48 的引用字符串一致；family/motion 枚举+解析验证；damage/lob 参数与源一致。
- [ ] 新缺失粒子 JSON/PNG、CobCannon_target.png 存在且 loader 可读；无 unresolvedImages；所有 startup_slice 引用的纹理存在。
- [ ] 升级关系以数据声明，无 actor/legacy/level id switch；8 对全部正确；Cattail 第二棵拒绝；Cob pot parity/pumpkin blocked。
- [ ] 数据验证器全绿；任何新的 KnownComponents/parameter count pin 已更新。

### 4.2 Core/纯规则（dotnet test）
- [ ] 升级规则正反例：8 对 + Cattail + Cob（含左右） + 错误基础/屋顶/盆栽/被抓/无目标。
- [ ] Gloom area：3 行矩形严格 overlap、高台相等、exclude flags 9、4 轮独立命中、Boss row=0。
- [ ] Cattail target：跨行距离、flying +10000、tie order；homing 数学与只锁目标。
- [ ] WinterMelon flag/chill/splash 数值（80 direct/26×N、cap 560 公式、每个 splash 命中 ApplyChill 1000）。
- [ ] Spikerock：2 次 countdown 命中、HP 450→每次 vehicle -50、300/150 藏组、≤0 Die、Gargantuar 20/32 反伤。
- [ ] GoldMagnet：过滤条件/Rng50/5 槽/到点钱包计数/不增 levelCoins。
- [ ] Cob 状态时间表（500/charge 125/206/3000/再 charge）与 COBBIG 飞行 teleport/爆炸 prediction。
- [ ] Imitater：费用/冷却=target、dialog候选=0..39 灰色规则、200t/morph 200+31/26fps、filter 颜色（若单测可测）、placement 用 target 规则。
- [ ] 现有全量测试：dotnet test tests/PVZGodotZP.Core.Tests/PVZGodotZP.Core.Tests.csproj 全绿；注意更新：CapabilityReportTests:135（40→49）、可能 DataCrossValidatorTests 110/115、PlantSleepR59Tests 445-473（P_43 唯一 dataOnly 夜间 bodyless 断言）、World3JalapenoR116Tests:287 & World3SeaShroomR120Tests:242（用 GATLING_PEA 当 dataOnly 变异夹具，现会不再 dataOnly → 换合成/剩余 dataOnly 对象或改断言）、ShadowR41Tests:46 注释、World5M2CoreTests 等相关硬编码。KnownComponentTypes count（DataCrossValidatorTests:123）随新组件数改。
- [ ] CapabilityReport 重新生成 CURRENT_CAPABILITIES.json/.md（tools/capabilities）；expected 49 implemented for plants?（或确认工具输出）；docs CURRENT_CAPABILITIES 数据一致。
 
### 4.3 机制（真实 runtime / 共享 RNG oracle / 回放）
- [ ] 用真实 LevelRuntime（不是只有 mock host）走战斗；对每个植物逐步 tick 断言与源常量/公式；共享 RNG 序列对比（尤其 Twin 2 sun、Gloom 4 cloud 抽 RNG、GoldMagnet Rand50、Spikerock idle rate、Cob initial roll、Gatling burst）。
- [ ] 所有投射物命中/护盾/冻结/范围规则；Chill 时间与速度 0.4、不得对冻结免疫错误；scope/level flags；气球优先；Cattail row 曲线；Cob 爆炸 ApplyBurn 和 ladder grid 清理。
- [ ] 升级替换：旧植物消失、新植物行为生效、Gloom 睡眠继承、Cattail LilyPad 消失、Cob 双 Kernel 消失/盆保留、卡冷却/阳光正确；再次种植/失败不消费卡。
- [ ] 存读档（midlevel）对 Imitater target / Cob 目标/状态 / GoldMagnet slots / 冷却；重放确定性。

### 4.4 真实窗口验收（既有流程）
- [ ] 真实窗口 800×600 & 1280×720（16:9）由 finished profile（实际 pool49）进入可选这些卡的关（5-x replay）；真实 pointer 选卡；商店购买/拥有状态；Imitater dialog 真实 pointer；Cob 目标真实 pointer；每植物至少一组截图（选卡/放置预览或种下/开火/受击/阴影/粒子）。
- [ ] 种植预览（cursor preview）、实际种下后的 reanim 动画、阴影偏移/缩放、层级（Cob 目标层/粒子/爆炸）、走路/受击/死亡/铲除/啃食等通用生命周期不出错；Cattail/Spikerock/Cob 无阴影符合源。
- [ ] 每种植物真实行为验收：Gatling 4发/波；Twin 每轮2个25；Gloom 三行 4×20+会睡；Cattail 跨行追踪+气球优先；WinterMelon 大范围减速；GoldMagnet只吸钱不吸阳光；Spikerock 多次撞车不掉血到死；Cob READY闪/点击瞄准/爆炸；Imitater 选目标/卡面费用/变形/复制行为。
- [ ] 旧 50 关与全测试无回归（尤其 W5 5-8 Gargantuar、5-9、5-10、4-x replay；Cob/Spikerock 不要影响普通僵尸/吃/南瓜逻辑）。
- [ ] 独立审阅（既有三席）：data / mechanism / visual 各出报告，按 findings 修完再复核；修订文档。
- [ ] 最终 docs（本调查→实现记录/验收证据）+ README/CURRENT_CAPABILITIES + 发布说明（如本轮需要包）一致；evidence 可追溯。

### 4.5 必须改的旧测试/pin（提前列出，不然以为是回归）
- CapabilityReportTests.cs:135 expectedImplemented 40→49（plant），:136 zombies保持25。DataCrossValidatorTests.cs:110 Assert.Contains(..., DataOnly) loses all dataOnly plants after all 9 → 必须改为断言当前 catalog 无 dataOnly plants 或调整该 invariants；:115 almanac contains dataOnlyPlant likewise；:123 known.Count=50 会因新 component 增加。
- PlantSleepR59Tests.cs:445-473 用 P_43 as唯一 bodyless dataOnly夜间植物 → 删/改这个测试（它不再 dataOnly 且现在有 body）。
- World3JalapenoR116Tests.cs:282-287、World3SeaShroomR120Tests.cs:242：以 GATLING_PEA 当 dataOnly mutation 夹具 → 9 个都实现后没有植物可作该夹具，改用合成定义/手工改 DataOnly 标记的副本（在这些测试内查有没有 helper）。
- ShadowR41Tests.cs:46 注释提到 Spikerock 仍 dataOnly → 注释/预期确认；其他 grep P_41..P_49/GATLING_PEA 的测试（World5M2CoreTests, ChooserStoreR142Tests, SeedChooserLayoutTests 等）逐个确认不再把新实现植物当 dataOnly。

---

## 5. 主要行号速查（PvZ-Portable src）

- 植物定义表：Plant.cpp 50-102（本案 90-98）。PlantInitialize 公共 setup：109-502（body rate 168、sleep 187-188、launch 190-196、peashooter head 220-239、GOLD_MAGNET 312-315、IMITATER 316-320、COB 443-451、SPIKEROCK 461-463）。
- SetSleeping 533-603（Gloomy y-12 547-548）；GetDamageRangeFlags 605-640；SpikeRockTakeDamage 647-667；IsSpiky 669-672；DoRowAreaDamage 674-718；FindTargetAndFire 733-819；UpdateShooter 946-998；MakesSun 1000-1003；UpdateProductionPlant 1005-1075；SpikeweedAttack 1268-1280；UpdateSpikeweed 1282-1312；UpdateCobCannon 1669-1706；UpdateMagnetShroom 2008-2159；FindGoldMagnetTarget 2161-2182；GoldMagnetFindTargets 2184-2217；IsAGoldMagnetAboutToSuck 2219-2236；UpdateGoldMagnetShroom 2238-2307；UpdateAbilities dispatch 2542-2591；IsUpgradableTo 2603-2638；blink twin 2952-2964；UpdateShooting 3205-3418；UpdateImitater 4437-4459；CobCannonFire 4461-4475；Fire 4477-4769；FindTargetZombie 4771-4906；IsNocturnal 5081-5094；IsFlying 5120-5123；IsUpgrade 5125-5136；GetPlantRect/AttackRect 5138-5191；PlantDrawHeightOffset 3538-3671；DrawMagnetItems 3693-3802；DrawShadow 3810-3936；UpdateShooting GLOOM 3218-3229；GATLING 3230-3236；CATTAIL 3237-3247；lobbed Fire 4564-4578,4682-4723；Cob Fire 4758-4768；Magnet gold 3772-3799；UpdateReanimColor 2675-2709。
- Board.cpp: AddPlant 2099-2137；GetPlantsOnLawn 2167-2234（COB 2194-2200）；IsValidCobCannonSpotHelper 2322-2340；CanPlantAt 2716-2928；MouseDownCobcannonFire 3592-3611；MouseDownWithPlant 3613-；Planting 3800-3858；Cursor target Draw CursorObject.cpp 212-221；KillAllZombiesInRadius 9372-9420。
- Projectile.cpp: 种类表 39-54；Initialize 65-157；CheckForCollision 266-337；IsSplashDamage/GetDamageFlags 392-426；IsZombieHitBySplash 428-460；DoSplashDamage 462-509；UpdateLobMotion 511-640；Homing 648-672；UpdateNormalMotion 642-739；DoImpact 825-940；Update 942-975；GetProjectileRect 1172-1197；UpdateMotion 741-777。
- Zombie.cpp: ApplyChill 7526-7544；TakeHelm/Body damage 7724-7838；TakeDamage 7977-8004；CanBeChilled 8039-8063；EffectedByDamage 8088-；ApplyBurn 8668-8724；Gargantuar smash Spikerock 2105-2121；SquishAllInSquare 6483-6503；SpikeReaction/vehicle damage 6507-6559/7852-7895。
- FilterEffect.cpp (PvzpLib) 109-141 washed-out HSL（lum1.8/sat0.2；less 1.2/0.3）。ImitaterDialog.cpp 34-180。SeedChooserScreen.cpp Imitater 475-491, 1011-1020。

## 6. 需 lead 决定 / 未决点

1. **是否本轮一并做升级系统**：做 9 个植物实际可种必需；这是跨 40 个已实现植物的共同基础，工作量高于单株。建议明确列为 P0。只做“能选卡/能种空位”的伪实现不可接受（原版 normal seed 能在空位种升级卡？不能，CanPlantAt 2914 NEEDS_UPGRADE）。
2. **Imitater 完整复制 0..39 的期望边界**：源 dialog 只允许 seed 0..39；这些现在都 implemented（P_01..P_40）。若 user 只要求“Imitater本身可种/可变形”仍需 UI target；是否本轮接受把全部 40 目标一起做测试（需要很大的真实窗回归）或先做核心目标采样，由 lead 定验收口径。
3. **P0 的代码修改 scope 很广**（升级、Cob 双格、Imitater target 存档）。建议由 lead 分派多名实现者/审查时明确 ownership；我的报告只做调查，没有改代码。
4. 素材入 slice 后为 gitignored 本地资产，须同步到验收/发布环境；现有源码发布包不含素材。需要把 5 个粒子+1图加入生成/拷贝流程（docs/ASSET_PIPELINE）。
5. 任务树/任务 ID：我收到的上下文仅有 tree-e9fc03cd373e4dd5（世界5屋顶 5-1..5-10 严格迁移），没有单独 task id；请 lead 需要时关联。本报告路径 docs/INVESTIGATE_R145_PURPLE_PLANTS.md。

---
（完）
