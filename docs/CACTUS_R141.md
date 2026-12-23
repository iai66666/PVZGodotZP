# CACTUS_R141 — W4 P_27 CACTUS 完整还原证据卡

- 卡片 ID：W4-CACTUS-R141
- 对应 Timeline：tree-cfd2d76d909797a1 / task=w4-actor-cactus
- 对象：植物 P_27 / CACTUS（SeedType 26；4-2 奖励；4-3..4-9 可选池，4-10 传送带；本任务只做 CACTUS）
- 状态：self-audited（dotnet build 0 error；Core 1688/0；新增 W4CactusR144Tests 9/9；R144 真窗 4:3 41/0 与 16:9 41/0；validate-data crossIssues=0；1-1 selftest 239/0；独立验证留给 lead）
- 证据卡填写人：w4-actor-cactus；复核人：待独立验证
- 基线：commit 7e1c13c（工作区未 commit，不改/不覆盖他人改动）；源码：`work/pvz_research/_src/PvZ-Portable/src`（下称 PvZ）
- 二进制来源：EN 1.0.0.1051 main.pak，pakSha256=437ac2f28f26a40b957360d6a78f4c7c6d29dbbb210c4ddc58156b04d99fbb35（Cactus.json source）

## 1. 原版证据（最高级）

| 原版函数 / 地址 / 文件 | 行号 | 常量 / 分支 / 行为 | 备注 |
| --- | ---: | --- | --- |
| Plant.cpp gPlantDefinition | 76 | SEED_CACTUS: REANIM_CACTUS, packet 15, cost 125, recharge 750, SUBCLASS_SHOOTER, launchRate 150, name CACTUS | cost/recharge 与 GameData plants.json 一致 |
| Plant.cpp PlantInitialize + Plant.h PlantState | 129, 434-436; Plant.h 57-108 | mState 默认 NOTREADY，然后 switch 设 STATE_CACTUS_LOW；CACTUS_LOW=30, RISING=31, HIGH=32, LOWERING=33 | 初始 LOW 已实测 |
| Plant.cpp PlantInitialize | 162-198 | in-play body reanim: anim_idle、mAnimRate=RandRangeFloat(10,15)、mBlinkCountdown=400+Rand(400)、mLaunchCounter=RandRangeInt(0,150)；Cactus switch 不再 roll 其他 rate | 新 actor: `PlantInitializeRateFps` 10..15; 之后被 rise / shot-end 覆盖为 12 |
| Plant.cpp GetDamageRangeFlags | 605-610 | Cactus: WEAPON_SECONDARY→1 (Ground only)，其余 (PRIMARY)→2 (Flying only) | 低态 ground / 高态 flying，不能同时 |
| Plant.cpp FindTargetAndFire | 733-819（771-775, 786-813, 811） | HIGH: PlayBodyReanim("anim_shootinghigh", PLAY_ONCE_AND_HOLD, 20, 35.0f), mShootingCounter=23；LOW: 无 head → generic body anim_shooting, blend20, 35.0f, Cactus mShootingCounter=35 | 两种发刺动画/counter 不同 |
| Plant.cpp UpdateShooter | 946-998（951, 966-976） | mLaunchCounter--；<=0 时无条件 reset = 150−Rand(15)；CACTUS: HIGH→FindTargetAndFire(PRIMARY)，LOW→FindTargetAndFire(SECONDARY)，RISING/LOWERING 不发；无 ==25/==50 追加刺 | 无目标、转换态仍消耗 Rand(15) |
| Plant.cpp UpdateCactus | 1708-1750 | LOW: PRIMARY/flying target 实时检测→RISING + anim_rise(PLAY_ONCE_AND_HOLD,20,defFPS) + FOLEY_PLANTGROW；RISING loopCount>0→HIGH + anim_idlehigh(LOOP,20,0.0f 保留原 rate) + mLaunchCounter=1；HIGH 无飞行目标→LOWERING + anim_lower(…,20,defFPS)；LOWERING loopCount>0→LOW + PlayIdleAnim(0.0f)；mShootingCounter>0 全部 return | 转换 tick 精确见 §3 |
| Plant.cpp Plant::Update | 2545-2582 | 同 tick 顺序：UpdateShooting → (state switch) UpdateCactus → UpdateShooter | CactusComponent.Tick 按此顺序 |
| Plant.cpp UpdateShooting | 3205-3418（3207/3210, 3248, 3284-3286, 3303-3308, 3374-3387, 3411-3417） | mShootingCounter--；==1 时 LOW Fire(…,SECONDARY)，否则 HIGH/默认 Fire(…,PRIMARY)；clip loop 完成前 counter 在 0↔1 反复保持 >0，之后 HIGH 恢复 anim_idlehigh（rate=def FPS），LOW 恢复 PlayIdleAnim(def FPS) | 实际发射 ShotTick=34(LOW) / 22(HIGH)；clip 结束 52 / 40 ticks |
| Plant.cpp PlayBodyReanim / PlayIdleAnim | 1132-1144; 5220-5231 | StartBlend(20) 在切换前 snapshot 当前 pose；只有 theAnimRate>0 才覆盖 rate；PlayIdleAnim → PlayBodyReanim("anim_idle", LOOP, 20, theRate) | 0.0f 不是冻结；动画 rate 12 被保留 |
| Plant.cpp DoBlink / UpdateBlink | 3015-3050（3017,3025-3027） | 400+Rand(400) 必先 roll；RISING/HIGH/LOWERING return（不 EndBlink/不 attach）；mShootingCounter!=0 也 return | PlantBlinkRules 在 pre-roll 后加 blocked |
| Plant.cpp DrawShadow / PlantDrawHeightOffset | 3810-3835; 3901-3905; 3611-3614 | CACTUS aShadowOffsetX=−8, aShadowOffsetY=50；scale 1,1；night plantshadow2.png；heightOffset=0 | actor-shadow layer，非 ground |
| Plant.cpp GetPlantAttackRect | 5161-5191（5187 default） | Rect(mX+60, mY, BOARD_WIDTH=800, mHeight) | attackOffsetX 60 / attackWidth 800 |
| Plant.cpp Plant::Fire | 4477-4769（4515-4518, 4543, 4635-4647, 4663-4677, 4679-4680） | Cactus→PROJECTILE_SPIKE；仅 FOLEY_THROW；无额外 Cactus 音效/无 muzzle 粒子；HIGH origin=(mX+93,mY−50)，LOW=(mX+70,mY+23)；AddProjectile(renderOrder−1) 后 mDamageRangeFlags=GetDamageRangeFlags(weapon) | 花盆 −5 偏移不适用 W4（无花盆）；两种 origin 已实测 |
| Plant.cpp FindTargetZombie | 4771-4906（4821-4828, 4887） | 同 row；EffectedByDamage(flags) 通过；按 body rect 与 attack rect 重叠；weight=−aZombieRect.mX → 最左优先 | 目标 flags 用 getter 的 1/2 |
| Projectile.cpp gProjectileDefinition | 48 | PROJECTILE_SPIKE damage 20（其他 SPIKE 特殊规则见下） | |
| Projectile.cpp ProjectileInitialize / UpdateNormalMotion | 65-157; 718-721 | SPIKE 走普通 STRAIGHT: mWidth/mHeight=40, mPosX+=3.33/tick, mShadowY=GridToPixelY+67；SPIKE 无附加 trail/rotation/初始随机 | |
| Projectile.cpp CheckForCollision / FindCollisionTarget | 226-337（274, 301, 327） | 右界 mPosX>800 或 mPosX+40<0 Die；flags 通过 EffectedByDamage；shadowY−posY>90 的 hit-test 跳过只属于 PEA/STAR，SPIKE 不适用 | 高台（roof）另见 353-390 |
| Projectile.cpp GetDamageFlags / IsSplashDamage | 392-426 | SPIKE 非 splash、非 lob/backwards/star-left/snow → damage flags=0（不绕盾、不双打） | 通用 DamageKind.Normal 0 flags |
| Projectile.cpp PlayImpactSound / DoImpact | 779-823; 825-940 | SPIKE 无 special branch：FOLEY_SPLAT（+ 命中护具时的塑料/铁桶类音）；849-909 无 SPIKE splat particle → 无粒子 | SplatKind=None；命中仍走通用消音/伤害管线 |
| Projectile.cpp Update / Draw / DrawShadow / Die / GetProjectileRect | 942-975; 977-1073; 1075-1152; 1154-1167; 1169-1197 | Draw: IMAGE_PROJECTILECACTUS，无 rotation/scale，top-left=(mPosX,mPosY)；DrawShadow 默认 (0,0) scale1 IMAGE_PEA_SHADOWS, night col 1；GetProjectileRect=Rect(mX−25,mY,65,40)；SPIKE aTime=0 → age>0 即 RENDER_LAYER_PROJECTILE | LeftExtend=25；RightExtend=40 |
| Projectile.cpp PeaAboutToHitTorchwood / ConvertToFireball | 198-224; 1199-1232 | 只有 PEA/SNOW_PEA 可被 Torchwood 转换；SPIKE 不在其中 | SpikeProjectile.CanConvertAtTorchwood=false |
| Zombie.cpp EffectedByDamage / IsFlying | 8088-8181（8175-8180）; 9582-9585 | FLYING 位 (2) && IsFlying() → true；GROUND 位 (1) && !IsFlying() && !submerged && !underground；GROUND-only 打不到 flying；flying-only 打不到 ground | 通用 ActorInstance.Flying 输入；无 actor 名判断 |
| Reanimator.cpp Update / SetFramesForLayer | 427-469; 1040-1073 | mAnimTime += 0.01*mAnimRate/mFrameCount；PLAY_ONCE_AND_HOLD 当 ≥1 设 mLoopCount=1 并 clamp；完成 tick=ceil(frames*100/rate) | rise 125 / lower 109 / low clip 52 / high clip 40 |
| Cactus.json (EN 1.0.0.1051) | — | fps=12, timelineFrames=95, trackCount=22, unresolvedImages=0; anim_blink 0..4(5), anim_idle 5..19(15), anim_shooting 20..37(18), anim_rise 38..52(15), anim_idlehigh 53..67(15), anim_shootinghigh 68..81(14), anim_lower 82..94(13), anim_face 5..94 | 15 张 Cactus_*.png 均在 startup_slice，EN 原字节；Cactus.json sha256 9A9771FA84A0B9BEA7E3EE7E27FBFF7B1A5D54C78F57DD368834B279C33CD0A8 |
| ProjectileCactus.png (EN main.pak entry 441) | — | 985 bytes, 30x16 RGBA, sha256 CE9959746747212A5A9E0063B87FCFD766F74F4106103B95F1CA075CCEA71AF5 | 从 work/pvz_research/asset-pipeline/en/images/ProjectileCactus.png 原字节复制到 startup_slice/images/ProjectileCactus.png |

- 反编译/源码证据路径：`work/pvz_research/_src/PvZ-Portable/src/Lawn/Plant.cpp`、`Projectile.cpp`、`Zombie.cpp`、`PvzpLib/Reanimator.cpp`、`Lawn/Plant.h`；`work/pvz_research/asset-pipeline/out/en_manifest.json` entry index 441；`assets_local/generated/startup_slice/reanim/json/Cactus.json`。
- 配图/截图/帧序列：`work/w4-research/r144-cactus-probe/r144_43_cactus_*.png`（800x600，11 张）与 `r144_169_cactus_*.png`（1280x720，11 张）。日志：`work/r144-cactus-probe-wide0.log` / `work/r144-cactus-probe-wide1.log`。
- 资产计数：startup_slice 现有 15 个 Cactus_*.png 贴图 + Cactus.json，`ProjectileCactus.png` 为本次新增 1 图；manifest 的 legacy runtimeAssets 列表未动（该列表不枚举 W4 增补的 reanim/贴图；ReanimAssetLibrary 直接从磁盘根读取，不依赖 .import）。

## 2. 植吧 / 轨道读本 / wiki 对照（先查再回源码）

| 检索词 / 来源 | 原文摘录/结论 | 是否被原版源码证实 |
| --- | --- | --- |
| `work/pvz_research/tieba_track_reading.txt`（PDF 提取，2049 行）搜 仙人掌 / Cactus / CACTUS / 对空 均 0；气球=1（L548 仅阵容 `车丑铁桶篮球橄榄撑杆气球`），地刺=1，刺=2 | 轨道读本是无尽生存理论，不含 Cactus 条目/机制；不能作为机制来源 | 不适用（无条目） |
| 贴吧《植物触发攻击机制的一些细节》https://tieba.baidu.com/p/6001851164?pn=3 | “地面状态的仙人掌对气球是实时检测的，气球进入范围的下一厘秒，仙人掌开始伸长，伸长过程中[+58]正常倒计时，到0时不改[+90]，伸长过程1.25s，伸长结束时，[+58]重置，[+90]=23，当[+90]=1时，发出尖刺……缩短，持续1.09s，过程中不触发（[+58]到0时不改[+90]）” | 与源码 1708-1750/946-998/3205-3418 一致：实时检测、125/109 ticks、counter23、rise结束 mLaunchCounter=1、lowering 期间 reset 不改 mShootingCounter。文中“x偏移+53”基准未明，与源码 Fire 4635-4647 的 mX+93/mX+70 不同，按原版源码执行并记此差异 |
| wiki.pvz1.com《技术:精确数据》仙人掌节 https://wiki.pvz1.com/doku.php?id=技术:精确数据 | 同段 1.25s/23/1.09s/不触发；另“仙人掌 晃动间隔 1~1.5 秒，攻击后固定1.25秒”；“刺击中左25像素，右40像素，共66像素” | 晃动 1~1.5 = idle 15f @10..15fps；攻击后1.25=15f@12fps（PlayBodyReanim def FPS 覆盖）；命中 rect Projectile.cpp 1189-1192 mX−25..+40 一致 |
| 百度百科“仙人掌” https://baike.baidu.com/item/仙人掌/3901883 | 阳光125，耐久300，攻击20，冷却7.5s，攻击间隔1.4s，能攻击地面与空中；说“攻击范围：一整行（地面和空中）” | 数值与 Plant.cpp 76/134/Projectile.cpp 48 一致。百科把两姿态概括成同时地空；源码是低态只 ground / 高态只 flying（同一时刻只有一种），以后者为准 |
| web_search 查询 `Plants vs Zombies Cactus shoots flying Balloon Zombie spike ProjectileCactus` / `植物大战僵尸 仙人掌 只打气球 低 高 攻击间隔 23帧` | 只作找漏线索（确认 anti-air 与 balloon 联动、1.4s / 7.5s 等概念） | 数值/时序全部回 PvZ-Portable 源码逐行核对；不采用 wiki-only 结论 |

## 3. 冷门特性核对清单

| 可能漏的特性 | 原版有/无？ | 证据 | 我们的实现 / 测试 |
| --- | --- | --- | --- |
| 初始 state 是否 NOTREADY/需倒计时 | 无：switch 直接 STATE_CACTUS_LOW(30)，无 mStateCountdown | Plant.cpp 129/434-436 | CactusComponent.OnSpawn state30, timer0；Core Data/Spawn + probe |
| 低态/高态 flags 是否同时打地空 | 不：低 flags1 仅 ground；高 flags2 仅 flying；高打不到 ground | Plant.cpp 609-610; Zombie.cpp 8175-8180 | CombatEligibility 通用 Flying gating；Core flags tests；probe 高态 ground HP 250 不变 |
| 低态看到飞行目标是否等攻击计时器/可先打地面 | 实时检测；UpdateCactus 在 UpdateShooter 前，进入 RISING 的 tick 起不再触发低态刺 | Plant.cpp 2545-2582, 1744-1749, 946-998 | CactusComponent Tick 同顺序；Core FlyingOnly test 首步 state31 且无低发；probe |
| rise/lower 时长与 blend/rate | rise 125 ticks、lower 109；PlayBodyReanim blend20 rate=def FPS 12；0.0f 参数不覆盖 rate | Reanimator.cpp 427-469; Plant.cpp 1719/1733/1747/5225; Cactus.json | spec RiseTicks125/LowerTicks109/blend20/rate12；probe 逐 tick timer/动画 cursor +0.12 与 blend 20→19 |
| rise 结束 mLaunchCounter=1 是否同 tick 打第一发高态 | 是：UpdateCactus 后同 tick UpdateShooter 消费 1 | Plant.cpp 1725, 2545-2582 | Core/Probe：125 tick 后 state32 且 ShotActive=true/ShotTick0/anim_shootinghigh |
| 高/低发刺 tick 与 clip 尾部 | 高 counter23 → ShotTick22，clip 14f@35=40 ticks；低 counter35→34，clip 18f@35=52 ticks；Fire 后 mShootingCounter 仍 >0 直到 clip 完成 | Plant.cpp 771-775/811/3205-3418; Reanimator | Core/probe：34/52、22/40；尾部仍 ShotActive，结束才 idlehigh/anim_idle |
| 高态下次目标消失何时缩回 | 等 mShootingCounter 归 0 后下一次 UpdateCactus（同 tick UpdateShooting 之后可立即进 LOWERING）；缩回 109 tick | Plant.cpp 1710-1742 | Core/probe：clip end 同 tick state→33 timer109；LOWERING 结束 state30 |
| 高态缩回前是否仍会发刺 | 高态目标丢失但 ShotActive 期间不处理；发刺后的 tail 不额外发 | 1708-1750; 946-998 | probe：state32 flying landed→33 timer109；probe/Core no extra shot |
| 低态 clip 结束时若不满足上升会回到什么 rate | PlayIdleAnim(def FPS)=12 覆盖初始 roll；不再 roll | 3411-3413; 5225 | Core/probe：BodyAnimationRateFps=12, Body speed1.0；初始 idle 才是 rolled 10..15 |
| 高态 idle 是否 rate0 冻结 | 否：PlayBodyReanim 只有 theAnimRate>0 才赋值；idlehigh 保持 12fps | Plant.cpp 1138-1139; 1719/3378 | Cactus visual: `body.AutoAdvance=false; body.Speed=1 (12/12)`；probe rate12 speed1 |
| 同 tick 多次 StartBlend 的 snapshot | 有：shot clip 结束先 restore idle（blend20），同 tick 可再立即 enter LOWERING/RISING 或开新 shot；后一次 blend 的 source 是 idle frame0 | 3205-3418 + 1708-1750 + 946-998; 1132-1144 | CactusIdleSnapshotPending：presentation 先 StartBlend+idle f0，再按目标状态/ShotActive 做第二次 StartBlend；ShotActive 路径也消费 snapshot 后由 SeekShootFrame 起新 blend |
| 动画光标是否随渲染帧漂移 | 否：固定 100Hz tick 驱动；shot 光标=ShotTick*rate/100 | Reanimator 427-469; port tick | OnSimulationTick 每 tick advance一次（切换 tick 跳过）；probe cursor 1.75@ShotTick5、7.35@ShotTick21；rise 0.12/tick |
| 发刺后是否 roll RNG 改 rate | 无 | 3378-3385/3411-3413; 5220 | BodyAnimationRateFps=12 直接赋值；Core RNG hash / cadence tests |
| 无目标/转换态的攻击计时器 | 每 tick 递减；到期无条件 150−Rand(15)；RISING/LOWERING 仅 reset 不发刺 | Plant.cpp 948-976 | Core NoTarget 逐 token/耗时 test；Core/Probe lowering 期 expiry 不发射 |
| Cactus 有无 Repeater 式 counter25 追加发 | 无；Cactus branch 独立 | 987-998 仅 Repeater/Leftpeater/SplitPea | CactusComponent 无 secondary cadence；Core/Probe 每轮只 1 发 |
| preview 是否耗 RNG / 有 blink/launch | 预览不是 PlantInitialize Plant 对象 → 不耗；不 blink | PlantInitialize 仅 in-play；CactusComponent gate IsPreview | Core Spawn preview：RNG hash 不变, cooldown0, blink null; Step 不耗 |
| 初始闲置动画率 roll 与 blink 顺序 | body rate 10..15 → blink 400+Rand(400) → launch Rand(0,150)（OnSpawn） | Plant.cpp 162-198; ActorSimulation.Spawn 顺序 | Core Spawn 逐 token hash 一致；W4 修改 PlantRateRngR56Tests 支持 cactus |
| 眨眼动画 | anim_blink 0..4(5f) @15fps attach anim_face；隐藏 anim_eye（本 reanim 无该 prefix，无实际影响）；Rising/High/Lowering 或 shot 中即使 pre-roll 也拒绝 attach | Plant.cpp 3015-3050; Cactus.json | blink data/5f/attach; PlantBlinkRules 加 blocked states；Core Blink test + probe countdown/blink data |
| 阴影是否默认 | 否：Cactus override (−8,50)，scale1，actor 层，白天/黑夜 plantshadow/2 | 3901-3905; 3611-3614 | actors.json shadow + Core Shadow/ ZombieR6/NightShadow tests + probe visible |
| 攻击矩形是否缩窄/独占 | 默认 mX+60 width800，同 row，最左优先 | 5187; 4771-4906 | Cactus spec attack、Host span query; Core/probe hit |
| 子弹命中范围/绕盾/splash | 左25右40(65宽)；不绕盾、不splash；SPIKE 不参与 Torchwood 转换 | Projectile.cpp 1189-1192, 403-426,198-224 | SpikeProjectile（families、碰撞边界 Core 单测）+ probe 真实命中各 20 |
| 子弹是否有轨迹/粒子/独立音效 | 无 trail/无 splat/无 special cue；仅 Plant Fire FOLEY_THROW + 通用 FOLEY_SPLAT/护具命中音 | Projectile.cpp 65-157/779-823/825-940; Plant.cpp 4543 | SPIKE def no trail; SplatKind None; Core/Probe cues shoot+2, no Particle events; SpikeProjectile.CanConvertAtTorchwood=false |
| 投射物影子 | 默认 DrawShadow：offset0, scale1, IMAGE_PEA_SHADOWS，night col1，mShadowY=rowY+67 | Projectile.cpp 1075-1152; ProjectileShadow style | SpikeProjectile.Style(0,1,1) + HasGroundShadow true；Probe 渲染可拍；Core Style/geometry test（不是具体像素） |
| 死亡/铲除/被吃是否需 Cactus 专属逻辑 | 无：Plant::Die mDead 即移除，无 death clip | Plant.cpp Die (见 FIDELITY_GATES引用); ActorSimulation.Step 通用 plant 移除 | Core DamageAndShovel test：非致伤 HP−100 不改 state/cooldown/blink；Normal 300/Eaten 300/Shovel 1e6 立即 dead+RemoveRequested，不再走火；未新增 dead 状态 |
| IsIZombieLevel 的 rate=0 特判 | 有（1719-1723/3378-3384） | Plant.cpp | W4 无 IZ 模式，不实现不触发（scope 外） |
| roof high-ground SPIKE shadow<28 早爆 | 源码 353-368 有；W4 无 roof | Projectile.cpp | 沿用现有通用投射物高台逻辑；本任务未新增/未在 roof 验证（W4 范围外） |

## 4. 我们的实现映射

- 数据 `src/Data/GameData/actors.json`：
  - 新增 projectile `SPIKE`（damage20, speed3.33, family spike, image `images/ProjectileCactus.png`, fireCues ["shoot"]）。
  - `P_27` status=`implemented`；`shoot`=LOW（body `anim_shooting` 20..37 18f 35fps counter35 origin 70,23）；`cactus.highShoot`=HIGH（body `anim_shootinghigh` 68..81 14f 35fps counter23 origin 93,−50）；`cactus` block（flags 1/2, attackOffsetX60, attackWidth800, riseFrame15, highIdleFrame15, lowerFrame13, transitionRateFps12, blendTicks20, riseCue plantgrow, lowIdle anim_idle, launchResetJitter15）；`reanim` body Cactus/bodyIdle anim_idle、hiddenTracks[]；`bodyRate` 10..15；`blink` anim_blink 5f@15 attach anim_face/hidePrefix anim_eye；`shadow` −8,50 scale1 actor；components health+cactus。
- 代码：
  - 新增 `src/Actors/World4Cactus.cs`：`CactusDefinition` 读 actor.Cactus+Shoot；`CactusComponent`（state30/31/32/33，OnSpawn/roll，Tick=AdvanceShooting→UpdateCactusState→UpdateShooter，AdvanceShooting FireTick/clipTicks，StartShot，HoldsShotUntilClipEnd，IsBlinkBlockedState）。
  - `src/Actors/ActorDefinitions.cs`：ActorDefinition.Cactus + CactusDefinition。
  - `src/Actors/ActorInstance.cs`：Flying、ActiveShoot、ActiveShotRangeFlags、PendingShotRangeFlags、CactusIdleSnapshotPending + Initialize reset。
  - `src/Actors/CombatDamage.cs`：EffectedByDamage(…, flying) 通用 FLYING 语义；`IActorHost`/`ActorSceneBridge` 的 6-arg 显式接口 per-shot flags 重载；`ActorSceneContracts.ActorSnapshot` + Bridge MakeActorSnapshot/MatchesCached 增加 Flying。
  - `src/Actors/ActorSimulation.cs ReleaseShot`：shoot=ActiveShoot??Definition.Shoot；pending flags 传 host；Cactus hold（保持 ShotActive 到 clip end）。`Actor.cs` 视觉 shot 选择 ActiveShoot。
  - `src/Actors/BattleProjectiles.cs`：ProjectileFamily.Spike + SpikeProjectile（leftExtend25, right40 inherited, CanConvertAtTorchwood=false, SplatKindNone, SuppressHitTest=false, SpikeShadowStyle(0,1,1)）。
  - `src/Actors/PlantBlink.cs`：Cactus rising/high/lowering 在 pre-roll 后 blocked。
  - `src/Presentation/Actors/PlantZombieActors.cs`：ApplyCactusVisual（idle/low、rise/highIdle/lower 各 20 blend、tick-driven AutoAdvance=false、CactusIdleSnapshotPending 的双 blend snapshot 链、ShotActive seek 由 Actor 通用路径）；OnSimulationTick 每 tick Advance(0.01f)（clip 切换 tick 跳过）。
  - `src/Actors/ActorCatalog.cs` / `ActorComponentFactory.cs` / `ComponentParameterRules.cs`：注册 cactus 组件、whitelist、完整性与 highShoot/Actor 数据校验。
  - assets_local（gitignored）：复制 `assets_local/generated/startup_slice/images/ProjectileCactus.png`（原字节）；Cactus.json+15贴图原已在 startup_slice。未改 manifest runtimeAssets（legacy 列表无 W4 角色条目；不从 manifest 计数读 Cactus）。
- 测试/探针：新增 `tests/PVZGodotZP.Core.Tests/W4CactusR144Tests.cs`（9 tests）；新增 `src/Dev/R144CactusProbe.cs/.tscn`。
- 更新既有测试（仅因 status/count 与新增 component/spike 数目变化）：ShadowR41Tests, ZombieR6Tests, NightShadowR56Tests, PlantMechanismsR24Tests, PlantRateRngR56Tests, BlinkClipsR58Tests, World3KelpR116Tests, World3VehiclesR116Tests, World3TorchwoodDolphinR118Tests, DataCrossValidatorTests, World3SeaShroomR120Tests, World3JalapenoR116Tests, CapabilityReportTests（以及由 CapabilityReport --write 重新生成的 docs/CURRENT_CAPABILITIES.md/.json）。3 个 dataOnly 反例从 CACTUS 换为仍 dataOnly 的 BLOVER(P_28)。未触碰 4-2.json/4-5/关卡 JSON/fog/他人 actor 实现。

## 5. 完整表现与交互清单

- 正常 idle：LOW(30) anim_idle loop，初始 body rate=PlantInitialize Rand(10,15) fps；首次 rise 或首次 shot clip 完成后固定 12 fps（1.25s 周期，wiki 佐证）。
- 特殊动作/转换：RISING anim_rise 15f PLAY_ONCE_AND_HOLD @12fps blend20（Cursor 0→; 125 ticks）+ PLAY FOLEY_PLANTGROW；HIGH idle anim_idlehigh 15f LOOP @12fps blend20；LOWERING anim_lower 13f PLAY_ONCE_AND_HOLD @12fps blend20（109 ticks）；LOW 恢复 `PlayIdleAnim(0.0f)` blend20。
- 发刺：HIGH anim_shootinghigh 14f PLAY_ONCE_AND_HOLD 35fps blend20 counter23→Fire at 22，尾到 40；LOW anim_shooting 18f … counter35→Fire at 34，尾到52；每次发刺 shot generation 重启 clip/blend。
- 阴影/层：actor-local ( −8, 50 ) scale1 actor shadow，night texture；PlantDrawHeightOffset 0；Cactus 在 normal plant render order（非 Pumpkin/Flyer）。
- 粒子/光效：无 muzzle/无拖尾/无命中splat（DoImpact 无 SPIKE case）。
- 音效：出生无；rise 启动 FOLEY_PLANTGROW（cue “plantgrow”，Foley 63）；每次 Fire FOLEY_THROW（cue “shoot”，Foley 3, 4候选）；命中 default FOLEY_SPLAT + 护具类音沿用通用管线；无额外 special cue（check: shoot +2/grow +1 in probe）。
- 预览/图鉴/卡：almanac entry intact（Cactus reanim/cache anim_idle/cacheHidden anim_waterline/liveshadow −8,50/cost125/recharge750）；CardCatalog contains CACTUS；SeedPacket data preexisting；preview 不耗 RNG，不 blink/launch。`AlmanacR80DisplayTests`等既有 Core 全过。
- 互动：与 Balloon 未实现本体解耦，用通用 ActorInstance.Flying → Snapshot.Flying → CombatEligibility（flags1/2）；probe 用 Z_01.State.Flying=true 验证真实 bridge/projectile 20伤害，ground target 在高态不被伤；Torchwood 不转换 SP; 爆炸/冰/魅惑/吃/铲/灰烬等植物通用伤害管线没有 Cactus 专属分支（Cactus 上没有重写）；4-3 Balloon 本体、4-5..4-10 关卡接入不在本任务。
- 双窗：R144 探针 4:3 800x600 与 16:9 1280x720(visible 1066.667x600) 各自 41/41 PASS；坐标全部用 actor.X/Y/BoardGeometry，未使用屏幕像素/关卡 id。

## 6. 验证方案与结果（实际命令/数字）

| 测试 / 探针 / 命令 | 4:3 800x600 | 16:9 1280x720 | 结果 / 日志 |
| --- | --- | --- | --- |
| `dotnet build PVZGodotZP.csproj --nologo -v q` | — | — | 0 errors（92 warnings 均为既有） |
| `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --nologo -v q` | — | — | **1688 passed / 0 failed / 0 skipped**（含 W4CactusR144Tests 9 与 W4Level42R141Tests；日志 work/r144-core-final.log） |
| `dotnet test … --filter FullyQualifiedName~W4CactusR144Tests` | — | — | 9 passed / 0 failed |
| `pwsh tools\fidelity\CoordinateGate.ps1` | PASS 174 files | — | exit 0 |
| `pwsh tools\fidelity\LevelIdGate.ps1` | PASS 155 files | — | exit 0 |
| `Godot --headless --path . -- --validate-data`（隔离 APPDATA；PVZ_STARTUP_ASSET_ROOT=startup_slice） | — | — | exit 0；LEVELS OK levels=50 plants=49 zombies=33 projectiles=6 crossIssues=0（work/r144-validate-data.log） |
| `Godot --headless --path . -- --scene=res://src/Scenes/LevelScene.tscn --level=1-1 --selftest --mute` | — | — | exit 0；`LEVEL SELFTEST done passes=239 failures=0`（work/r144-selftest-11.log） |
| `Godot --path . -- --scene=res://src/Dev/R144CactusProbe.tscn … --tag=r144_43 --wide=0` | 41 pass / 0 fail | — | work/r144-cactus-probe-wide0.log；11 shots |
| same `--tag=r144_169 --wide=1` | — | 41 pass / 0 fail | work/r144-cactus-probe-wide1.log；11 shots |
| 1-1 selftest 比对已知 239/0 | — | — | 无回归 |

R144 探针覆盖摘要（真实 LevelScene/LevelRuntime/ActorSceneBridge/PlantActor/AudioDirector，3-1 routed battle，Engine.TimeScale=0）：P_27 implemented 数据/almanac/card；桥 spawn initial LOW/anim_idle/rate；shadow 存在；blink；LOW 实际 anim_shooting at tick0、cursor 1.75@tick5、Fire tick34 (ShotsFired1, SpikeProjectile flags=Ground, origin 核对)、真实 Z_01 270→250、clip 完 tick52 anim_idle/rate12/blend20；generic Flying==true 只被 flags2 选中 → RISING timer125/anim_rise/blend20/plantgrow、1 tick cursor +0.12、blend 20→19、125 ticks后 HIGH + first shot tick0 counter23、Fire tick22 flags Flying origin 核对、飞行 Z_01 270→250 而地面 Z_01 保持250、clip 40 完→idlehigh/rate12/blend20；Flying=false→LOWERING timer109/anim_lower/blend20；LOWERING expiry 不发射；109 tick→LOW/anim_idle/rate12/blend20；最终 HP300/shadow visible、shoot 音效+2、plantgrow+1。

- 自攻 3 法：
  - Attack A 资料逐函数 diff：回源读 Plant.cpp 全部 Cactus 命中点、Projectile.cpp 全程、Zombie EffectedByDamage/IsFlying、Reanimator update/SetFramesForLayer；核对 Cactus.json 动画区间/帧数；发现并实现“先 rise 完成同 tick mLaunchCounter=1→首发射”及“Fire 后 mShootingCounter 仍保持到 clip loop 结束”两个容易错的点；发现 src 默认 mShootingCounter=35（低）、23（高）与普通射手 35/29 的差别。
  - Attack B 双窗/不同速/渲染时序：R144 真窗 800x600 与 1280x720 各 41/0；Engine TimeScale=0 的 rt.Step 逐 tick 验 cursor/blend/timer；同 test 通过 sprite.MaxBlendCounter/cursor 与 simulation 同步验证；对比 R142 跑过的 baseline 3-1 环境。
  - Attack C 红队：换种子/无目标 -> 验证 Rand(15) 仅 1 token/reset 不误耗且无射击；preview 0 token；状态边界的同 tick 失败/成功（low 打完 52 tick 才 rise；high 只打 Flying、ground HP 不变）；Blink 在三种非低态/ShotsActive 时 pre-roll 仍耗但不 attach；Spike 边界碰撞 rect 的精确接触 (304/304.01,197/196.99)；Damage/Eaten/Shovel 不复活；过程中发现并修复：默认接口方法未被运行时 bridge/测试 host 隐式覆盖 → 改为显式 `IActorHost.SpawnProjectileRequest` 重载（否则 actual per-shot flags 会丢，探针 flags=2 验证抓到）。
- 未证 / 未解（scope 依赖，见 §7）：
  1. Balloon 本体（Z_17）与 4-3 未实现/未打开：真实 Balloon 的 Flying/POPPING/落水/飞行血 20 与 Cactus 的联动未在真窗验证；本任务用通用 ActorInstance.Flying 与 Z_01.State.Flying=true 验证了标志/弹体/伤害链路。
  2. 4-2 奖励界面/4-10 传送带实际关卡流程（lead/fog/level42 代理负责）未由本探针打开；仅核对 almanac/card Cactus 数据 intact，World4Level42R141Tests 在 Core 全过。
  3. 独立三遍验证未做（留给 lead 指派 fresh 只读审计）。
  4. roof/high-ground 的 SPIKE shadow-delta<28 早爆仅保留既有通用逻辑，不在 W4 关卡验证；IsIZombieLevel 的 animRate=0 Cactus 特判不在 W4 范围，未实现。

## 7. 三遍独立验证结果

未做（本轮只做实现 + 制作自审）。待 lead 指派 fresh 只读独立验证（原版等价/机制/音频、视觉/坐标/宽屏、完整性/交互/数据/预览）。
