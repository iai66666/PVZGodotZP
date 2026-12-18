# Actor runtime（植物/僵尸统一 JSON + Sprite/Actor）

> **当前状态（r99 起）**：已实现角色数量、植物/僵尸清单与 `dataOnly` 以 [docs/CURRENT_CAPABILITIES.md](CURRENT_CAPABILITIES.md) 为准（生成自 `actors.json` / `ActorCatalog`）。本文是 Actor 数据、组件与迁移的设计/证据文档；旧数量与早期进度段保留为历史。
>
> 历史原文（迁移前，已过时）：状态：设计 + 首批实现。旧 `World/CombatSystems/PlantBehaviors/Entities` 未删除；等
> level-runtime 把 `BattleScene.tscn` 入口切到新 `LevelScene` 后，由 lead 按
> `work/pvz_research/rebuild/legacy-audit.md` 统一删除。本文所有“删除”均为迁移目标，不是本次已执行。
>
> 状态校正：上述旧文件已按 §11 在 2026-12-14 物理删除；旧 `BattleScene` 也不再是运行时入口，统一入口为 `LevelScene`（可路由范围见能力表）。

## 1. 目标与边界

- 植物/僵尸全部由 `src/Data/GameData/actors.json` 配置；代码只实现通用组件。
- 统一 ID：植物 `P_01..P_49`，僵尸 `Z_01..Z_33`；旧 `SEED_*` / `ZOMBIE_*` 只作为迁移别名。
- 所有角色继承同一 `Actor` 基类；视觉基类为 `ActorSprite`（不另写每植物/每僵尸 View）。
- 预览和战斗使用同一个 `Actor`；`AiEnabled=false` / `IsPreview=true` 只关闭 AI，不改视觉/伤害路径。
- 通用射手：`ShooterComponent` + `ProjectileDefinition`，不再按植物写射子弹类。
- 与关卡运行时解耦：Actor 只依赖 `IActorHost`；不引用 `LevelScene`、`World`、`BattleScene`。
- 不启动 GUI 作为验收：先 `dotnet build` + xUnit；GUI 由 lead/level-runtime 后续接入。

## 2. 统一 ID 契约

| 类别 | ID 规则 | 示例 |
|---|---|---|
| 植物 | `P_{seedIndex+1:00}`，数组顺序 = seedIndex | `P_01 PEASHOOTER`、`P_02 SUNFLOWER`、`P_03 CHERRY_BOMB` |
| 僵尸 | `Z_NN` 按原版登场顺序，`legacyIndex` 保留 1.0.0.1051 ZombieType | `Z_01 ZOMBIE`、`Z_02 CONEHEAD_ZOMBIE`、`Z_03 BUCKETHEAD_ZOMBIE`、`Z_04 FLAG_ZOMBIE` |

`legacyIndex` 只用于旧数据/波次迁移：植物 `seedIndex`、僵尸 `ZombieType`。新代码按 `ActorId`/
`ActorCatalog` 取定义；关卡 JSON 的 `allowedZombies` 等旧字段继续用 `legacyId`，由
`ActorCatalog.TryGetByLegacyId` 转换，迁移完成后再换。

`plants.json` / `zombies.json` 的每条记录也已带 `actorId`（由 `tools/actorforge/generate_actors.py`
同步生成），因此旧 `GameData` 管线读取 `PlantDef.ActorId` / `ZombieDef.ActorId` 即可拿到统一 ID，
不需要先加载 `actors.json`；两边由测试 `LegacyTablesCarryTheSameUnifiedIds` 对拍。

完整性由 `ActorCatalog.Validate()` 强制：49 植物、33 僵尸、ID 连续、`legacyIndex` 0..n-1
无重复、组件/投射物引用可解析。

## 3. JSON schema（src/Data/GameData/actors.json）

```jsonc
{
  "schemaVersion": 1,
  "versionProfile": "1.0.0.1051",
  "projectiles": [
    { "id": "PEA", "damage": 20, "speed": 3.33, "hitRadius": 30, "maxX": 800,
      "image": "images/ProjectilePea.png", "tint": "#FFFFFFFF",
      "evidence": "TECH_BASELINE §10: 3.33 px/tick, 20 damage" }
  ],
  "plants": [
    {
      "actorId": "P_01", "kind": "plant", "legacyId": "PEASHOOTER", "legacyIndex": 0,
      "health": 300, "damage": 20, "speed": 0.0, "attackInterval": 150,
      "projectile": "PEA",
      "muzzle": { "follow": "head", "track": "idle_mouth",
                  "offsetX": 31.5, "offsetY": 24.5,
                  "fallbackX": 40, "fallbackY": -5 },
      "reanim": { "body": "PeaShooterSingle", "head": "",
                   "bodyIdle": "anim_idle", "headIdle": "anim_head_idle",
                   "shoot": "anim_shooting", "hiddenTracks": [], "visibleTracks": [] },
      "attachment": { "target": "head", "track": "anim_stem" },
      "appearance": null,
      "components": [
        { "type": "health" },
        { "type": "shooter", "params": { "burstCount": 1 } }
      ],
      "status": "implemented",
      "evidence": "plants.json; Plant::FindTargetAndFire/Plant::Fire"
    }
  ],
  "zombies": [
    {
      "actorId": "Z_01", "kind": "zombie", "legacyId": "ZOMBIE", "legacyIndex": 0,
      "health": 270, "damage": 4, "speed": 0.30,
      "speedMin": 0.23, "speedMax": 0.37, "attackInterval": 4,
      "reanim": { "body": "Zombie", "walk": "anim_walk", "eat": "anim_eat",
                   "death": "anim_death",
                   "hiddenTracks": ["Zombie_mustache", "anim_tongue", "anim_cone", "anim_bucket"] },
      "appearance": { "variantChance": 0.2, "variantTracks": ["anim_tongue"],
                      "forcedHiddenTracks": ["Zombie_mustache"] },
      "components": [
        { "type": "health" },
        { "type": "armor", "params": { "helmetHealth": 0, "shieldHealth": 0 } },
        { "type": "walker", "params": { "speedMin": 0.23, "speedMax": 0.37, "eatDamage": 4, "eatIntervalTicks": 4, "chilledEatIntervalFactor": 2.0, "chilledEatAnimationRateFactor": 0.5 } }
      ],
      "status": "implemented"
    }
  ]
}
```

字段要点：

| 字段 | 语义 |
|---|---|
| `health` / `damage` | 本体生命 / 有效伤害（爆炸/秒杀作物填实际值，例如樱桃 1800） |
| `speed` / `speedMin` / `speedMax` | 名义速度（px/100Hz tick）与 PickRandomSpeed 范围；植物为 0 |
| `attackInterval` | 射击/啃食/产阳光间隔，单位 100 Hz tick |
| `projectile` | 投射物 id；`NONE` = 非射手 |
| `muzzle.follow/track/offset` | 真实动画轨锚点；follow=head 时用头部层（含 anim_stem overlay） |
| `shoot` | 原版射击动画契约：layer/animation/rate/counter；FireFrame = (counter-1)*rate/100；Puff 额外 originX/Y=40,40 |
| `walk` | 原版 `_ground` 步态契约：start/end/frameCount/distance/groundX/plantedRanges/scale；AnimRate=mVelX*(frames/distance)*47/scale |
| `reanim` | body/head 定义、idle/shoot/walk/eat/death 动画、隐藏/显示轨、报纸/旗杆附属 |
| `attachment.track` | 双层植物的头附着轨；空 `reanim.head` 表示复用 body 定义 |
| `appearance` | 原版 !Rand(5) → 舌头；没有随机 hair |
| `components` | 通用行为组合；同一组件被所有角色复用 |
| `status` | `implemented`（数值/视觉/行为有证据）或 `dataOnly`（数值有、视觉/特殊行为 TODO） |
| `evidence` | 证据指针，失败时不接受“看起来差不多” |

### 3.1 组件清单（唯一实现入口 src/Actors/ActorComponents.cs）

| type | 适用 | 参数 | 对应旧专用逻辑 |
|---|---|---|---|
| `health` | 全部 | 无（生命在 health 字段） | PlantEntity.Health / ZombieEntity.Health |
| `armor` | 僵尸 | helmetHealth / shieldHealth | 路障、铁桶、报纸、铁门护甲 |
| `shooter` | 射手植物 | burstCount / launchRate / launchResetJitter / nocturnal；第二发起射由 `shoot.secondaryStartDelayTicks` 驱动（Repeater 125 → launchCounter 25） | ShooterBehavior |
| `sunProducer` | 向日葵等 | intervalMinTicks / intervalMaxTicks / sunValue | SunflowerBehavior |
| `fuseExplosion` | 樱桃等 | fuseTicks / damage / 半径 | CherryBombBehavior |
| `proximityMine` | 土豆雷 | armTicks / triggerRadiusX / damage / 半径 | PotatoMineBehavior |
| `meleeConsume` | 大嘴花 | biteTicks / digestTicks / swallowTicks / biteAnimationTicks / attackOffsetX / attackWidth / bitingExtraRange / eatingExtraRange / biteCue / biteResistantLegacyIndices / biteResistantDamage / biteResistantCue。P_07=70/4000/234/105、attackOffsetX 80 / attackWidth 40 / bitingExtraRange 60 / eatingExtraRange 60、bigchomp、重甲 legacy {23,32,25}→splat+40；目标按原版 Plant::FindTargetZombie 0x4675c0 的 attackRect 水平重叠选：同排、存活、有头，zombie body [zX+36,zX+78] 对 [mX+80,mX+120]，READY 仅 eating 目标享 aExtraRange 60，state 0xA 时所有候选享 60，最左目标优先（不检查中间植物，可隔同排植物咬到）；biteAnimationTicks 到期前保持同一 anim_bite（口含 0xB），随后 anim_chew loop→anim_swallow→idle；普通目标 ChompRequest→Zombie::DieWithLoot 立即移除、无尸无掉落音 | ChomperBehavior |
| `walker` | 全部僵尸 | speedMin/Max / eatDamage / eatIntervalTicks / chilledEatIntervalFactor / chilledEatAnimationRateFactor（B10/r42：原版 Zombie::UpdateEating 只在 mZombieAge % 周期 == 0 时咬；暖周期=eatIntervalTicks=4，冷周期=ceil(4×factor)=8，全部33只原版 factor=2.0；chill解除当tick按 mChilledCounter==0 选回4；仅吃植物计时，不改移速/行走动画。r52：原版 UpdateAnimSpeed 0x52F050→0x52EFF0 在吃植物 mAnimRate=36/20fps 后再乘 chilledEatAnimationRateFactor=0.5（36→18、20→10fps），冷态 anim_eat 的 100Hz 游标步长减半，解除/到期同 tick 恢复；不改咬间隔；全部33只原版 factor=0.5） | ZombieSystem.UpdateWalking/UpdateEating；ZombieActor anim_eat |
| `vault` | 撑杆 | durationTicks / landOffsetX | ZombieSystem.UpdateVault（TypeIndex==Pole 特判） |

## 4. 类与文件

```
src/Data/GameData/actors.json          唯一角色数据表
src/Actors/
  ActorId.cs                            P_01/Z_01 解析与顺序契约
  ActorDefinitions.cs                   JSON DTO + Muzzle/Reanim/Attachment/Appearance
  ActorCatalog.cs                       加载/索引/严格校验（embedded resource）
  ActorInstance.cs                      Actor 运行时状态（位置/血量/护甲/组件）
  ActorComponents.cs                    health/armor/shooter/walker/vault/... 通用组件
  ActorSimulation.cs                    Spawn/Step/ApplyDamage/Remove
  ActorContext.cs                       per-tick host 视图
  IActorHost.cs                         场景唯一接口 + NullActorHost
  Muzzle.cs                             纯 muzzle 求解（可单测）
  ActorFrameClock.cs                    100 Hz fixed step + render alpha
  ProjectileMotion.cs                   通用直线投射物运动/命中

src/Presentation/Actors/
  ActorSprite.cs                        Sprite 基类（reanim body/head/attachment/appearance/muzzle）
  Actor.cs                              Actor 基类 + Spawn/预览/伤害/AI 开关
  PlantZombieActors.cs                  PlantActor/ZombieActor（只做状态→动画映射）
```

依赖方向：`Presentation.Actors -> Actors -> Core`；`Actors` 不引用 Godot。

## 5. 时间模型与 30/60 FPS

- 模拟固定 100 Hz（`ActorFrameClock.StepSeconds=0.01`）；渲染帧只消费整数 tick。
- `ActorFrameClock.Advance(delta)` 返回本帧消费的 tick 数；`Alpha` 给插值。
- 射击/啃食计时全部按 tick，不按 `_Process` 次数；30/60/144 FPS 下 10 秒均为 1000 tick，
  豌豆射手均在第 1/151/.../901 tick 发射（`ActorRuntimeTests`）。
- 动画由 `ReanimPlayer.Advance(deltaSeconds)` 按真实秒推进；尾帧插值不改变逻辑 tick。

## 6. Muzzle 契约（每帧跟随真实轨；豌豆族用 body anim_stem + 原始像素偏移）

原版 `Plant::Fire` 对豌豆的枪口是 `mX + GetPeaHeadOffset().x + 24`、`mY + headOffset.y - 33`，
`GetPeaHeadOffset` 取的是 body 的 `anim_stem`（Plant.cpp:3673-3691, 4589-4595）。本实现把它
一般化为 `muzzle.follow/track/offset`：

1. `ActorSprite` 每个渲染帧调用 `MuzzleSolver.TryResolve`；head 空间使用 `ReanimPlayer`
   的当前轨矩阵 + `Head.OverlayTransform`（由 body `anim_stem` 驱动），因此嘴部随头部摆动。
2. 采样结果写入 `ActorInstance.SetVisualMuzzle(local)`；下一次 `ShooterComponent` 发射时用
   `actor.X + MuzzleLocalX, actor.Y + MuzzleLocalY`。
3. 无视觉层（headless）时用 `muzzle.fallbackX/Y`；不会退化成硬编码屏幕坐标。
4. 单测 `MuzzleSolver_FollowsTheTrackOnEveryFrame` 用移动的假轨道逐帧断言；
   `ShooterUsesTheVisualMuzzleEveryFrame` 断言发射请求使用当前帧锚点。

2026-12-14 校正（source-r4）：1.0.0.1051 的 `Plant::GetPeaHeadOffset` 只返回 **body
`anim_stem` 的 mTransX/mTransY**，随后 `Plant::Fire` 直接加 **raw board pixels**：
`aOriginX = mX + stemX + 24`、`aOriginY = mY + stemY - 33`。这不是 head `idle_mouth`
轨坐标，也不能把 (24,-33) 乘进 `anim_stem` 的 0.555 缩放（乘进去会让豌豆低约 15px）。
因此 `MuzzleDefinition` 增加 `offsetInPixels`：`MuzzleSolver` 先取轨平移
（`GetTrackOriginLocal`），再加原始像素偏移。P_01/P_06/P_08 的 JSON 均为
`follow=body, track=anim_stem, offset=(24,-33), offsetInPixels=true`。

实测（1-1 row2，battle tick 2736，发射后 1 tick）：muzzle world = (181.6, 292.7)；
28x28 豌豆图 top-left 在 mPosX/mPosY，所以豌豆中心 (195.6, 306.7) 与原版嘴尖
(196.1, 307.4) 相差 <1px（旧 head 轨+缩放偏移的中心约 (208, 321)，低约 15px）。
`PuffShroom_head` 等非豌豆族仍按旧轨空间计算，待各自 source 公式补齐。

### 6.1 影子契约（source-r4/r6 top-left；r41 原版实帧像素复核）

- 植物：`Plant::DrawShadow` 默认 `IMAGE_PLANTSHADOW` 以 **top-left** (mX-3, mY+51)
  绘制（白天 type 0；`FUN_005127C0` 的矩阵 m02/m12 就是该点，缩放从图左上角开始），
  在 body 之前、同一 plant render order 绘制。`plantshadow.png` 86x36，暗部 alpha 128，
  椭圆已烘在图内 (alpha bbox x=12..75, y=4..31)。原版 mY=rowY，但 Godot 植物 Actor 生成在
  rowY-3，所以 actor-local top-left = **(-3, 54)**（数据含 +3；P_01/P_02/P_03/P_04/P_05/P_06/P_08）。
  Chomper 源码特例 (-21,57) → actor-local **(-21, 60)**。P_05 的 body scale 0.8 / offset (+12,+12)
  仍由 ActorSprite 对父变换反补偿到 actor-local ( -3, 54 )。**不是中心锚点**：r41 原版 1-2 实帧
  `work/r5_orig_seq/f_0001_t000.png` vs 干净背景 `f_0050_t061.png`，左上向日葵 (mX=40,mY=180)
  阴影可见底边 y≈262、alpha 支撑与 top-left (37,231) 的 86x36 纹理吻合；center 候选 (-6..80,210..246)
  实测无暗化。证据/脚本在 `work/shadow-r41/`。
- 僵尸（source-r6 最终值）：`Zombie::DrawShadow` 普通分支 `IMAGE_PLANTSHADOW` 世界 **top-left**
  = (mPosX+23, mPosY+92)，z = `RENDER_LAYER_GROUND+3`；但 `Zombie::UpdateReanim` 把 reanim overlay
  原点放在 (mPosX+15, mPosY−8)（scale 1）。r42 起 Actor 的 Position=(state.X,state.Y) 始终是**逻辑 raw mPos**
  （碰撞/命中矩形不动），所有 33 个僵尸定义顶层都有 data `visualRootOffset={x:15,y:-8}`；
  `Actor.Bind` 把 Sprite 放到 `(reanim.offset + visualRootOffset)`，所以 Sprite 实际 global = (mPosX+15,mPosY−8)。
  actor-local shadow top-left 仍是 **(+8, +100)**（Z_01..Z_04，普通 DrawShadow 分支）；
  `GroundShadowLayer` 画 `state + visualRootOffset + shadow.offsetX/Y`（共用
  `ActorDefinition.GroundShadowWorldX/Y`），世界 top-left 仍为 (mPosX+23,mPosY+92)。
  （battle 的 state.Y=rowY−40；死亡/移除即隐藏）。source-r5 的“中心锚点”已撤回。
  烧焦尸体、断肢/防具粒子同样以 Sprite.ToGlobal / state+visualRootOffset 为锚点跟随。
  推导：`Graphics::DrawImageCel` (0x5127C0) 加半个 cel，`BltMatrix` 顶点是 ±cel/2 → 传入 (x,y) 是左上角。
- 豌豆投射物：`Projectile::DrawShadow` 用 `IMAGE_PEA_SHADOWS`（2 cel：白天/夜晚，
  21x9），锚在 `(mPosX, rowY+40)`，**不是飞行高度 mPosY**；雪豌豆 x-1、scale 1.3。
  同样由 `GroundShadowLayer` 在 ground 层绘制；豌豆图 source 为
  `asset-pipeline/en/images/pea_shadows.png`（运行时 `images/pea_shadows.png`）。
- 层级：ground shadow layer 挂在 EntityRoot、z=-3（在背景/推车影之上、所有 actor 之下）；
  植物影子仍在 plant actor 内、body 之前。mower 影子沿用 LevelSceneMath
  (mPosX-7, mPosY+47)，未改。

## 7. 随机外观（舌头 20%，无随机头发，无胡子）

证据（source-supplement.md §1）：

- `Board::AddZombieInRow`：`bool aVariant = !Rand(5)` → 20%。
- `ZombieInitialize`：`if (mVariant) ReanimShowPrefix("anim_tongue", RENDER_GROUP_NORMAL)`；
  `SetupReanimLayers` 默认 `anim_tongue` hidden。
- `SetupReanimLayers` 默认 `Zombie_mustache` hidden；只有 `mMustacheMode`（打字彩蛋）才 `EnableMustache`。
- `anim_hair` 只在 cone/pail/screendoor 等类型显式 hidden；**没有“随机换发型”原版/GOTY 证据**。

实现：

- `AppearanceDefinition.VariantChance` 只允许 0 或 0.2；`ActorSimulation.Spawn` 用
  `host.Rng.NextBelow(5) == 0`，顺序在 `PickRandomSpeed` 之前（与 Board→ZombieInitialize 一致）。
- `variantTracks` 只允许 `anim_tongue`；`ActorCatalog` 拒绝 `anim_hair`/`Zombie_mustache`。
- `ActorSprite` 始终隐藏 `Zombie_mustache`；`variant=true` 时只显示舌头轨。
- 头发按类型处理：cone/bucket/football 的 `hiddenTracks` 包含 `anim_hair`；普通僵尸默认显示。

## 8. 预览 = 战斗（同一 Actor）

```csharp
// 战斗：LevelScene/ActorSceneBridge 每 tick 调 actor.Tick(host)
var battle = Actor.Spawn(ActorId.Parse("P_01"), catalog, assets, x, y, row,
    aiEnabled: true, host: bridge, handle: id, parent: entityLayer);

// 预览：同一 Actor 类，只关 AI；可覆盖 idle/隐藏轨
var preview = Actor.Spawn(ActorId.Parse("Z_01"), catalog, assets, x, y, row: 2,
    aiEnabled: false, isPreview: true, host: new NullActorHost(seed),
    idleAnimation: "anim_idle", hideTracks: new[] { "anim_tongue", "Zombie_mustache" },
    parent: previewLayer);
```

`Actor.IsPreview`/`AiEnabled` 只影响 `ActorSimulation.Step`；`ApplyDamage`、`ApplyChill`、
`Remove`、`OnActorEvent` 在预览中同样可用（子弹可伤害预览 Actor）。

## 8.1 动画驱动事件（2026-12-14 修正）

证据：`work/pvz_research/rebuild/hud-anim-source.md` §5。

### P_01 / 射手

- 原版 `Plant::FindTargetAndFire`：head `anim_shooting`，`mAnimRate=35`，`mShootingCounter=35`；
  `UpdateShooting` 每 tick 递减，**counter==1 才 Fire**（约 34 tick 后）。Puff 是 body、rate35/counter29，
  origin `mX+40,mY+40`。
- JSON `shoot` 固化这些值：`rate`, `counter`, `startFrame/endFrame/frameCount`；`FireTick=Counter-1`，
  `FireFrame=FireTick*Rate/100`。P_01 = FireTick 34 / FireFrame 11.9（25 帧动画的第 11.9 帧）。
- `ShooterComponent` 只启动 `ShotActive` 并逐 tick 推进 `ShotFrame`；到达 FireFrame 时置
  `ShotReleasePending`。Godot `Actor.SyncVisualFrame` 在**同一帧**把 head 动画 seek 到 `ShotFrame`，
  采样当前 muzzle，再调用 `ActorSimulation.ReleaseShot`。headless `Actor.Tick` 也会调用
  `SyncVisualFrame`，所以 SeekTo/无渲染也能在动画帧触发。
- 子弹不再在 launcher tick 生成；`ShotsFired`/`ShotFrameReached` 事件可验收。

### Repeater 双发（r41，本地 1.0.0.1051）

- 本地 0x45F8A0 `UpdateShooter`：`mLaunchCounter--`；`<=0` 时重置 `150-Rand(15)` 并 `FindTargetAndFire`；
  **之后**仍检查 `mLaunchCounter==25`（0x45F935..0x45F975），Repeater(seed 7/0x34) 再次 `FindTargetAndFire`。
  这是普通流程不是仅限后续周期：初始 `mLaunchCounter=Rand(151)`，seed1234 为144，tick119 首次到25，
  先起一次射击动画（tick144 发），tick144 到期再起 primary（tick169 发）；之后每轮 reset 都成对。
- `FindTargetAndFire` 0x45EF10 对 Repeater 设 `mShootingCounter=26`、`mAnimRate=45.0f`（[0x679680]），
  不检查已有 `ShotActive/ShotReleasePending`；0x464820 `UpdateShooting` 每 tick 先递减，mShootingCounter==1
  时 `Fire`（= `ShotTick=25`、`ShotFrame=11.25`），到0才回 idle。第二发起射动画的 Fire 与下一轮 primary
  的 `FindTargetAndFire` 落在同一 100Hz tick（局部原版顺序：UpdateShooting→Fire→UpdateShooter→重启动画）。
- 本项目 `ShooterComponent` 的通用数据：`burstCount>1` + `shoot.secondaryStartDelayTicks=125` →
  `secondaryLaunchCounter=launchRate-125=25`；不用 primary 的 `BurstRemaining` 当门控（死字段 `burstIntervalTicks` 已删）。
- 视觉绑定运行时的关键顺序：`ActorSimulation.Step` 先把这个 tick 该发的 shot 记成 pending（带自己的
  `PendingShotTick/PendingShotFrame/PendingShotGeneration`），同 tick 稍后 `StartShot` 新 generation 只重置当前
  `ShotTick/ShotFrame`，不清 pending；`Actor.Tick` 随后 `SyncVisualFrame` **先**用 pending 的旧帧 seek/采样 muzzle
  并 `ReleaseShot`（仅 pending generation==当前 generation 时清 `ShotActive`），**再** seek 新 generation 的 frame0
  （`StartBlend(20)` 重启混合）。旧实现用 `!ShotActive` 门控 primary 且 `StartShot` 清 pending，导致实际只发一颗。
- 验收：`RepeaterR41Tests`（纯模拟+Core 模拟 VisualBound deferred release+seed1234 全序列）与
  `src/Dev/RepeaterR41Probe.tscn`（真实 PlantActor/ReanimPlayer：seed1234 144,169,288,313,...；真实
  LevelRuntime+ActorSceneBridge 合成1行通用关 2600 tick 36颗 PEA，gaps交替25与111..125，成对时池中2..4颗 distinct PEA；
  P_01/P_06 保持单发 `[178,322,459,597,736,875]`）。

### Z_01 / 步态（2026-12-14 修正，source-r2 反汇编）

- 原版 `UpdateAnimSpeed` @0x52F050：`aDistance=_ground[start+frameCount-1].x-_ground[start].x`；
  `animRate=mVelX*(frameCount/aDistance)*47/scale`。47 是速度缩放，不是单位换算；
  实际平均速度≈0.47×mVelX。
- 原版 `UpdateWalking` @0x52AA40 → `GetTrackVelocity` @0x4738D0：每个 100 Hz tick
  `mPosX -= (_ground[after].x-_ground[before].x)*0.01*mAnimRate*mScaleZombie`。
  本项目 reanim 1:1 绘制（Z_01 身体≈115 units≈115 px），因此 1 unit=1 board px，
  `pixelsPerUnit=1`；`100/47` 会让每 tick 多 2.13 倍并让着地脚倒滑。
- `_ground` 用**当前播放 clip 自己**的区间：anim_walk 44..90、anim_walk2 91..137、
  pole run 13..49。JSON `walk` 同时保存 `groundX` 与 `alternativeGroundX`（walk2）。
- 平台段 61..66/84..90 是慢速趾滚，不是硬停：61..64 每帧 +0.1，65..68 为 0；
  84 +1.2，85..90 每帧 +0.1。`WalkerComponent` 因此每 tick 按当前帧 `_ground` delta
  施加**分数**位移；旧实现把整帧 delta 攒到帧号变化才加，右脚 2.4 units 一帧
  = 单 tick 瞬移 5.1 px（30/60/144 fps 都能看到）。chilled 仍 ×0.5。
- `ZombieActor` 把同一个 `WalkLocalFrame` seek 到 body 当前 walk clip，脚和世界 X 同步。
- 攻击/撑杆切换仍等到下一个 `_ground` 帧事件（`WalkFrame` 变化）再切。

### 视觉验收

```
godot --headless --path . res://src/Dev/ActorAnimationAcceptance.tscn
  checks=5931 failures=0
  P_01 30/60/144fps shot ticks = [35,185,335,485,635,785,935]
  P_01 FireFrame head=anim_shooting/Cursor≈11.9，muzzle 从帧0到FireFrame移动，projectile 用当前 muzzle
  Z_01 30/60/144fps 6s 终点 X = 629.2519（同一 _ground cursor）
  Z_01 maxTickStep=0.2192px plantedFootSlip=0.0461px（平台窗内着地脚世界 X 漂移）
```

## 8.2 层级与 Z_01 多 idle / walk2（source2）

证据：`work/pvz_research/rebuild/hud-anim-source2.md` §8/§9。

- 原版 render layer：`PROJECTILE=305000` > `ZOMBIE=303000` > `PLANT=302000`（数值越大越靠前）。
  本项目：battle `Actor.ZIndex = row*10 + (zombie ? 1 : 0)`；`_projectileLayer` 相对 EntityRoot 的 Z=44
  （EntityRoot Z=5 → 全局 49），HUD=50、Overlay=60；预览不覆盖 bridge 的 z。
- 豌豆子弹仍用 FireFrame 当前 muzzle 的 X/Y；层级修复只改绘制顺序，不改弹道逻辑。
- Z_01 预览 idle（`Zombie::LoadReanim` off-board）：75% `anim_idle2` rate `RandRangeFloat(12,24)`，
  25% `anim_idle` rate `RandRangeFloat(12,18)`，`mAnimTime=RandRangeFloat(0,0.99)`。
- 上棋盘 `StartWalkAnim`：先第二次 `PickRandomSpeed`（覆盖初始化首 roll），再 `Rand(2)==0` 用 `anim_walk2`，否则 `anim_walk`（50/50）；
  `PickRandomSpeed` 0.23..0.37；`UpdateAnimSpeed` 仍用 `_ground` 距离算 rate。r42 起 `OnSpawn` 先消费两次速度 roll 再选 clip。
- 预览和 AI 禁用使用同一套 `IdleDefinition`，`Actor.Bind`/`ZombieActor` 不再有单独 preview 动画；
  预览速度取 `IdleRateFps / reanim.fps`，随机 `IdleStartNormalized`。

验收：ActorAnimationAcceptance 额外检查 idle2/idle 约 75/25、rate 范围、walk2/walk 约 50/50、
视觉 cursor 与 `State.WalkLocalFrame` 一致；总计 checks=5931 failures=0。

## 8.3 source-r6：多步态 / idle / mower 压扁 / 僵尸影子最终值（2026-12-14）

证据：`work/pvz_research/rebuild/source-r6.md`（EN 1.0.0.1051 反汇编 `Zombie::UpdateReanim` FUN_0052C310、
`Zombie::DrawShadow` FUN_005340C0、`Graphics::DrawImageCel` FUN_005127C0；解包 `LawnMoweredZombie.reanim.compiled`）。

### 步态与 idle

- Z_01 的 `Zombie.reanim` 只有两条真 walk：`anim_walk` 44..90（前倾/低头摆头，kx 0..20°级）与
  `anim_walk2` 91..137（头更直/双手在前；用户所说“仰头走”对应这条），各 47 帧、各用自己的 `_ground`
  （−9.8..40.0，diff=49.8）。`anim_idle`(0..28) / `anim_idle2`(29..43) 仅 off-board 预览/AI 禁用使用
  （75% idle2 rate12..24 / 25% idle rate12..18，startTime 0..0.99）；`anim_head2` 不是 walk 变体。
- `StartWalkAnim`：先 `PickRandomSpeed()`（0.23..0.37），再 `Rand(2)==0`（Flag 强 walk2、PeaHead 强 walk）
  → walk2，否则 walk。上棋盘初始化是 `Zombie::Initialize` 先 `PickRandomSpeed()` 一次，随后
  `LoadReanim → StartWalkAnim(0)` **再次** `PickRandomSpeed()`（最终采用第二次）再 `Rand(2)` 选 clip。
  实现：`WalkerComponent.OnSpawn` 对上棋盘先消费两次速度 roll 再 `RollWalkAnimation`；离线预览仍只 roll
  一次速度后走 idle RNG。`Attacking → Walking`（植物目标消失/StopEating）只重 roll 一次
  `PickRandomSpeed` + `RollWalkAnimation` 并清零 `WalkFrame/WalkFrameCursor`（原版 `StartWalkAnim(20)` 的
  20 帧混合未做，直接切 clip）。
- 30/60/144：`WalkerComponent.AdvanceGait` 仍按 100 Hz tick 推进 `_ground`；`ZombieR6Tests` 用参考
  Mt19937 逐项对拍 spawn/resume 的 RNG 序列与最终 speed/clip/rate。

### mower 压扁（Zombie::MowDown → PHASE_ZOMBIE_MOWERED）

- 原版不是 `anim_death`：`Zombie::MowDown` 加 `REANIM_LAWN_MOWERED_ZOMBIE`（`LawnMoweredZombie.reanim`，
  205B，1 条 locator 轨，无图片、无动画名），`mAnimRate=8.0`、`PLAY_ONCE_AND_HOLD`，把它的 attachment
  overlay 乘到当前 body reanim。EN 1.0.0.1051 解包 8 个源帧（fps 字段 12 只是 reanim 自身帧率，播放rate=8）：
  kx 0→32.6→65.2→97.8°（向后倒），sx 1.001→1→0.815→0.631→0.447→0.263（压扁），sy→1.042，
  x→184.9，y→119.8。loop 结束（8 帧 / 8 fps = **100 tick**）后 `UpdateMowered` DropHead/DropArm/DieWithLoot
  移除；不走普通死亡 DropArm/DropHead 阈值、`anim_death`、尸体淡出。
- 数据：`actors.json` Z_01 `mowerSquash`（rateFps 8、durationTicks 100、8 帧原始 locator 值；缺省字段按
  原版继承规则展开）。`DamageKind.Mower` → `ActorInstance.BeginMowerSquash/AdvanceMowerSquash`；
  `ActorSprite.SeekMowerSquashFrame` 把插值后的 `ReanimPlayer.BuildMatrix` 写进 `Body.OverlayTransform`；
  `ZombieActor.ApplyVisualState` 在 Dying 分支优先走它。未做 MoweredZombieHead/Arm 粒子（runtime bundle
  暂无该图/粒子），100 tick 后直接移除。
- `LevelRuntime.AdvanceMowerCombat` 的 1800 伤害由 level-r6 改传 `DamageKind.Mower`；其它伤害仍 Normal 走原
  `anim_death`。无 mowerSquash 数据的僵尸传 Mower 时回落普通死亡。
- 验证：`ZombieR6Tests`（mower 语义/100 tick/30-60-144 timeline 一致/吃完重 roll RNG 对拍）；
  Godot `ZombieR6Probe` → `work/r6/r6_zombie_walk_variants.png`、`r6_zombie_idle_variants.png`、
  `r6_zombie_mower_squash.png`、`r6_zombie_mower_fps.png`。最终 build：Core 155/155、
  ActorAnimationAcceptance 5931/0、LevelScene selftest 113/0；真实战斗端到端 mower 在 30/60/144 的
  等 tick 截图 SHA-256 完全一致（battle tick 227 命中，100 tick 后移除）。

### 影子最终值（top-left；actor-local）

- `Graphics::DrawImageCel` (0x5127C0) 的 m02 = celW*0.5*scale + x + transX；SexyApp `BltMatrix` 顶点是
  ±cel/2 → 实际左上角就是传入 (x,y)。source-r5 的“中心锚点”结论错，actor-r5 的 top-left 对；本轮错位来自
  actor origin 与原版 mPos 基准差。
- 世界 top-left = (mPosX+23, mPosY+92)（Z_01..Z_04，scale 1、altitude 0、普通 body reanim 且非倒走）。
  `Zombie::UpdateReanim` 的 reanim overlay 原点 = (mPosX+15, mPosY−8)：`anOffsetX=imageOffsetX+15.0`，
  `anOffsetY=imageOffsetY+bodyY−28.0+20.0`，`m02=anOffsetX+30−30*scale`，`m12=anOffsetY+120−120*scale`。
  本项目 Actor Position 是逻辑 raw mPos；r42 数据 `visualRootOffset=(15,-8)` 由 `ActorSprite.Configure`
  加到 Sprite 上（P_05 的 reanim(12,12) 等植物内层偏移保持原义），因此 Sprite global 就是 reanim overlay 原点。
  actor-local top-left = (23−15, 92+8) = **(8, 100)**。
- `actors.json` 全部 33 个 zombie 顶层 `visualRootOffset={x:15,y:-8,evidence}`（Z_01..Z_04
   `shadow.offsetX=8.0, offsetY=100.0` 保持 actor-local）；`GroundShadowLayer` 用
   `ActorDefinition.GroundShadowWorldX/Y = state + visualRootOffset + shadow.offset`，
   例 state(520,40) → shadow world (543,132)。植物没有 visualRootOffset；植物影子 `ActorShadow` 保持 top-left；
  actor-local 数据为 (-3,54)（Chomper -21,60），已含 Godot 植物 rowY-3 的 origin 差 +3（r41 原版实帧复核）。
- 未覆盖：特殊僵尸各自的 DrawShadow 分支偏移（撑杆/橄榄球等）、夜间 plantshadow2、池水 shadow（沿用原状）。

## 8.4 r80：Z_06 读报僵尸接入通用断肢/死亡数据与门槛（2026-12-17）

原版 `Zombie::UpdateDamageStates` / `DropArm` / `DropHead` / `PlayDeathAnim` / `UpdateDeath` 对普通僵尸通用；r80 仅用数据把 `Z_06` 接入既有通用路径，没有 actor/level 特判。

- **数据（Z_06）**：`damageStates`（2/3 断臂、1/3 断头；`armTrack=Zombie_paper_leftarm_lower`，隐藏 `Zombie_paper_hands`+`Zombie_paper_leftarm_lower`，`Zombie_paper_leftarm_upper` 覆盖为 `IMAGE_REANIM_ZOMBIE_PAPER_LEFTARM_UPPER2`；头隐藏前缀 `anim_head`/`anim_hair`/`anim_tongue`，覆盖 `anim_head_glasses`/`anim_hairpiece`）。
- **粒子(原版解包)**：臂 = `PARTICLE_ZOMBIE_ARM` 参数 + `OverrideImage(IMAGE_REANIM_ZOMBIE_PAPER_LEFTARM_LOWER)` → `reanim/Zombie_paper_leftarm_lower.png`；头 = `PARTICLE_ZOMBIE_NEWSPAPER_HEAD` 两个 emitter：`particles/ZombieHead.png` 与额外 `headParticleExtras[0]=reanim/Zombie_paper_glasses.png`（180 tick，速度 5.0，角度 150..170，自旋 ±1720）。`DamageStateDefinition.HeadParticleExtras` 是通用多 emitter 列表，`ZombieActor.ApplyHeadDrop` 同 `anim_head1` 原点各起一个 100Hz particle。
- **死亡**：`Zombie_paper.reanim` 只有 `anim_death` 36 帧（无 `anim_death2`/`anim_superlongdeath`）。`death.animationFrames=36`、`alternativeAnimation=""`、rate 24..30、hold 100、fade 10、fall 0.63；`BeginDeath` 仍按原版 9017 行**无条件消耗** `Rand(100)`（有备用轨才按 >50 选择）。36 帧 @24..30fps = 120..150 tick，`mZombieFade=100` 起始并同 tick 递减到 99；alpha=clamp(CorpseFade/10)；在 `animTicks+99` 置 `RemoveRequested`（如 24fps → T+249；30fps → T+219），不再走 200-tick 桥回退。
- **DropArm 门槛（通用）**：`ActorInstance.ApplyDamage` 的阈值段在护甲结算之后判断——`ArmorFoley.BlocksArmDrop(ShieldType)`（DOOR/NEWSPAPER 仍挂着）或 `Definition.Newspaper != null && State==StateReading && ShieldHealth>0`（READING）时不断臂。断纸的那一击已清 `ShieldType` 并进入 MADDENING，所以同一击把血打到 <2/3 且 >0 时按原版可断臂；断头不受此门槛。
- **PlayDeathAnim DropShield(1U)**：`ActorSimulation.ApplyDamage` 在 `BeginDeath` 后对 `HasOriginalDeathTimeline` 且未 `ImmediateBodyRemoval`/未 Mower 的僵尸调用 `ActorInstance.DropShieldAtDeath()`；NEWSPAPER 类型播一次 `newspaper_rip`。随后的观察层 `ApplyArmorAppearance` 按 `armorAppearance.shield.depleted` 隐藏 `Zombie_paper_paper` 并生成纸张粒子。`DoesntLeaveBody` 的立即 DieNoLoot 不走 DropShield；普通破盾路径已播过 rip，不重复。
- **测试**：`tests/PVZGodotZP.Core.Tests/NewspaperDeathR80Tests.cs`（数据轨/粒子、护甲+READING 门槛、同一击破盾可断臂、24..30 两种 roll 消耗/只选 `anim_death`、clip→hold→fade timeline、DropShield(1U) 正/负路径）；`ZombieLootHooksR66Tests` 更新 Z_06 阈值先掉宝 + Z_08 无阈值对照；`ZombieCriticalDeathTests` 纳入 Z_06。真窗口探针 `src/Dev/R80NewspaperProbe.cs/.tscn`。

## 8.5 r87：Z_07 铁栅门接入通用断肢/死亡数据；出土 clip 世界 Y；出土粒子 rowY-30（2026-12-17）

- **Z_07 数据（仅 actors.json，无 actor/level 特判）**：Z_07 的 `reanim.body` 本来就是普通 `Zombie`（`anim_death` 39 帧、`anim_death2` 33 帧），r87 直接补上与 Z_01 相同的 `damageStates`（2/3 断臂、1/3 断头；`armTrack=Zombie_outerarm_lower`、隐藏 lower/hand、upper 覆盖 `IMAGE_REANIM_ZOMBIE_OUTERARM_UPPER2`；头粒子 `particles/ZombieHead.png`、臂粒子 `particles/ZombieArm.png`）和 `death`（rate 24..30、threshold 50、hold 100、fade 10、falling 0.77/0.71/0.788）。Z_07 自己的 `armorAppearance.shield`（门 1100 HP / type1、depleted 恢复 `anim_innerarm*`+`Zombie_outerarm_*`、生成 `reanim/Zombie_screendoor3.png` 门粒子）与 `hiddenTracks` 不改。
- **Fume 实测（真实 2-9、真实 P_11 开火）**：Fume flags=HitsShieldAndBody，每发本体与盾各 -20。第 5 发本体 170（<180）但 DOOR 仍挂着 → 原版 `DropArm` 的 DOOR 门槛不断臂（`Zombie_outerarm_lower` 仍隐藏、门臂在）；第 9 发 90 不低于 90 → 不断头；第 10 发 70 → 断头粒子 `particles/ZombieHead.png` 生成、`anim_head1` 隐藏、仍不断臂。因为真实 AI 下断头后原版 `Zombie::UpdatePlaying` 每 tick `Rand(5)==0` 的 1 点头部 bleeding（flags=9 BypassShield|DoesntCauseFlash）会继续扣本体，实测第 11 发后本体 23→被 bleed 打到 0（door 仍 880/type1）即死；这正是原版行为（不是 Fume 少发）。纯 Fume flags 14 连发（测试/探针不 rt.Step，故无 bleed）时第 14 发本体 270→0、盾算术剩 820，随后 `PlayDeathAnim DropShield(1U)` 等价清盾。
- **死亡/门**：`ActorSimulation.ApplyDamage` 的 `DropShieldAtDeath` + 观察层 `ApplyArmorAppearance`（r80 通用）在 Z_07 数据到位后自动生效：清盾 0/type0（未 suppressed），隐藏 `anim_screendoor`/`Zombie_innerarm_screendoor*`/`Zombie_outerarm_screendoor`，显示普通 `anim_innerarm*`+`Zombie_outerarm_hand/upper/lower` 并生成 1 个 `ArmorDropParticle_shield_anim_screendoor`（`reanim/Zombie_screendoor3.png`）。真实 Fume（39f `anim_death`, rate25.050, animTicks156）：+156 hold（CorpseFade99/alpha1），+202 仍在桥（fade53/alpha1），+250 fade5→alpha0.5，+255 移除。纯 Fume flags（33f `anim_death2`, rate29.576, animTicks112）：+112 hold，+206 fade5，+211 移除（>202）。两者 `AutoAdvance=false`（100Hz DeathTicks 驱动，不是 12fps auto-play），`zombie_falling` 各恰 1 次。
- **clip shader（r65/r87）**：`ReanimPlayer.cs` 的 mix/add shader 改为 `varying world_y; vertex(){ world_y=(MODEL_MATRIX*vec4(VERTEX,0.0,1.0)).y; } fragment(){ if(world_y>clip_bottom) discard; }`。`clip_bottom` uniform = `GlobalPosition.Y + ClipBottomLocal`（原 Body-local 值仍保留，121-clipHeight）；`RefreshClipMaterials`/`RefreshClipWorldAnchor` 同时写单 pass 与 _trackLayers normal/additive 共享的两个 clip material；`ActorSprite.SetAltitude` 位置变化后调用 `Body.RefreshClipWorldAnchor()`。r87 真实窗口：alt−40/clipLocal71/Body.GlobalPosition.Y272 → 世界线 343，actor-only clip mask 2473px、bbox(521,278)-(585,342) **maxY342**、noclip 4535px maxY397；mask 与“noclip 中 y≤342 的像素”逐像素相同（missing/below/outside/colorBad 全 0）；clip30→max301、clip21→max292、clip0→0px；chilled 时 61 个 clip material（单pass+60 ordered normal/additive layers）uniform 都 343 且 mask 同样成立。
- **出土粒子 Y**：新增 `BoardGeometry.GetZombiePosYBasedOnRow(posX,row,terrain) = GetPosYBasedOnRow(posX+40,row,terrain) - 30`（`posX`=僵尸 mPosX；原版 `Zombie::GetPosYBasedOnRow` 在身体中心采样 roof 斜率再 -30）、`IsZombieOnHighGround` 与 `GetZombieRiseParticleY = GetZombiePosYBasedOnRow + 110 - (highground?30:0)`。`LevelRuntime.GraveRise.SpawnGraveRiseParticles` 与 `LevelRuntime.Whack` 的调用点传 `GetZombieRiseParticleY`；不碰 raw `GetPosYBasedOnRow`（mower/projectile-shadow 仍用原值）也不改 state.Y。真实 2-9 11 个墓：11 个 `zombie_rise` 中心 Y=160/260/360/460/560（旧 bug 为 +30 的 190/290/390/490/590）；X=graveX+60 不变；100Hz 系统仍 T+200 退役；真实 risers 逐 tick 世界 clip 线全部等于 Body.GlobalPosition.Y+local（timer 0 清除），代表 tick 的 live pixel mask 全部匹配。
- **测试/探针**：`tests/PVZGodotZP.Core.Tests/ScreenDoorDeathR87Tests.cs`（Z_07 数据契约、14 发 Fume flags 阈值/盾 820 死亡/hold-fade timeline/64 seeds 两种 anim_death/破盾后正常断臂）；`ZombieCriticalDeathTests` 的 opt-in 名单纳入 Z_07（Z_06 保留）；`BoardGeometryTests` 新增 zombie rowY/rise particle Y（含 roof 高台额外 -30）；`GraveRiseR65Probe` 的期望中心改用 helper。真实窗口探针 `src/Dev/R87ClipZ07Probe.cs/.tscn`（1-1 控制 rise、2-9 真墓群、2-9 真 Fume + Z_07、1-5 smoke）。

## 8.6 r90：Z_10 备份舞者 PHASE_DANCER_RISING 接入 clip；世界线经 GlobalTransform（缩放父级）

- **原版**：`Zombie.cpp:6125-6128` 对 `PHASE_DANCER_RISING` 设 `mBodyY=-mAltitude; mClipHeight=-mAltitude`（没有普通墓 rise 的 `min(phaseCounter,40)` 封顶；roof 高台再减 bodyY 30）。`SummonBackupDancer` 设 `mAltitude=-200/mPhaseCounter=150/SetAnimRate(0)`；`UpdateZombieBackupDancer` 线性 −200→0 150 tick。原版 `DrawReanim` 的 `SetClipRect` 在 screen 坐标，reanim 自身用 `OverrideScale(mScaleZombie=.8)`；Z_10 因此也要从地面线裁切上升，而不是整只从地下滑出。
- **状态**：`BackupDancerComponent.OnSpawn`（有 leader 的 summoned backup）现在在设 `State=StateRising` 后调用 `actor.BeginGraveRise(_spec.RiseTicks)`（置 `GraveRising=true` + 初始 timer/altitude/WalkBlocked）再用 `_spec.RiseStartAltitude` 覆写 altitude。`PreTick` 在 timer0 转 `DancingLeft` 时和 `IsMindControlled` 强制结束上升时调用 `actor.EndGraveRise()`（只清 `GraveRising`，不改 Walker/组件计时）；非 summoned 的 Z_10 仍 `DancingLeft/Altitude0/GraveRising=false`。
- **clip 规则**：`GraveRiseRules.DancerClipHeight(alt)=-alt`；`DancerClipBottomLocal(alt,scaleY)=(121−clipHeight)/scaleY=(121+alt)/scaleY`。`ActorInstance.GraveRiseClipBottomLocal` 对 `Definition.BackupDancer != null && State==StateRising` 返回该值，普通/Whack `PHASE_RISING_FROM_GRAVE` 仍返回 `121−(−alt+min(timer,40))`。Z_10 `Scale=.8` 时 local 底 = `(121+alt)/.8`（alt−200→−98.75，−100→26.25，alt0→151.25）。
- **世界线**：`ReanimPlayer.SetClipWorldUniform()` 改为 `(GlobalTransform * new Vector2(0f, ClipBottomLocal)).Y`（含父/祖先 `Scale.Y`、平移、旋转/切变；r87 的 `GlobalPosition.Y+local` 仅在无缩放时为等价）。对 Z_10：Body origin=state.Y−8−alt、Body.GlobalScale.Y=.8，line = state.Y−8−alt + .8*(121+alt)/.8 = **state.Y+113** 恒定（与未缩放普通 rise 在 timer0 的最终地面线一致；项目僵尸比原版 mPosY+113 高 10px 的既有约定）。`ActorSprite.SetAltitude` 每次仍读取新 GlobalTransform 刷新 uniform。
- **不改姿态语义**：`WalkerComponent` 的 `GraveRising` 步态推进分支现在只对 `Definition.BackupDancer is null` 生效（Z_10 rising 原本 `SetAnimRate(0)` 静止 anim_walk，不能因加 flag 让 WalkLocalFrame 动起来）；`PlantZombieActors.ApplyVisualState` 只在 `State.IsAlive && State.GraveRising` 时设置 clip，Dying/IsAlive=false 时清除（原版 Dying 不再走 rising clip；普通墓升到一半被打死也适用）。
- **验证（r90）**：Core 新 `DancerRiseClipR90Tests` 4 Facts（规则/缩放补偿、summon rising flag+local+walk 冻结+清零、charmed 清除、非 summoned 无 flag）；Core 全量 **1097 passed**。真窗 `R87ClipZ07Probe -only=z10`（真实 2-9，Z_09 x600,row2 真实 snap +347tick 在 ActorSceneBridge 召唤 4 个 Z_10，rows[1,3,2,2] x[600,600,500,700]）：4×150 tick 数值全过（`StateRising → GraveRising`、local=(121+alt)/.8、uniform=GlobalTransform*(0,local)=state.Y+113、Body.GlobalScale.Y=.8、timer0 清 clip/转 DancingLeft）；Z_10 选择 x500,row2 做 20 个帧（spawn + 19 rising timers）真实像素 mask 全过：timer75 alt−100 local26.25 worldLine353 → clip 1101px maxY352 vs noclip 2443px maxY436（missing/below/outside/colorBad=0）；spawn timer150 clip0px vs noclip975px maxY532；timer1 worldLine353 clip3184 maxY338 = noclip。原 R87 Z01 alt−40/3 worldline343 等场景重跑保持通过。

## 9. 与 LevelScene 的接口（解耦）

`src/Level/ActorSceneBridge.cs`（level-runtime 负责）实现 `IActorHost`：

```csharp
public interface IActorHost {
    int Tick { get; }
    bool IsNight { get; }
    Mt19937 Rng { get; }
    float GetRowY(int row);
    bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target);
    bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target);
    void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile,
                               float x, float y, int row, int direction);
    void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind);
    void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows);
    void SunRequest(ActorInstance source, int value, float x, float y);
    void ChompRequest(ActorInstance source, ActorTarget target);
    void ReportActorEvent(in ActorEvent evt);
    void PlayCue(string cue);
}
```

职责分界：

- Actor 自己持 WorldX/WorldY/Row/AiEnabled/Phase/Health；LevelScene 不搬位置，每 tick 调
  `actor.Tick(host)` 或 `bridge.Tick(tick)` 批量调用。
- 投射物池归 LevelScene：射手只发 `SpawnProjectileRequest`；LevelScene 用 `ProjectileMotion`
  推进/命中，命中后回调 `actor.ApplyDamage`（预览也走同一路径）。
- 爆炸/产阳光/啃食由 host 请求落地；事件用于音效/粒子/HUD，不反向依赖模拟。
- `Actor.Spawn` 是唯一生成入口，预览和战斗参数只差 `aiEnabled/isPreview/idleAnimation/hideTracks`。

## 10. 证据 → 实现 → 测试

| 项 | 证据 | 实现 | 测试 |
|---|---|---|---|
| 统一 ID/49+33 | 旧 plants.json/zombies.json；用户 ID 契约 | ActorCatalog.Validate | Catalog_UsesUnifiedIdsInIntroductionOrder |
| 舌头 20% | !Rand(5)；mVariant | ActorSimulation.Spawn | TongueVariant_MatchesTheOriginalRand5Rule |
| 无随机 hair | source-supplement §1 | catalog 拒绝 anim_hair variant | Catalog_HasNoRandomHairAndNoMustache |
| 无胡子 | SetupReanimLayers hidden；仅 mMustacheMode | ActorSprite 始终隐藏 | 同上 |
| 豌豆 150 tick | baseline §10 | ShooterComponent + JSON | ShooterShotTicks_AreFrameRateIndependent (30/60/144) |
| muzzle 跟随头 | Plant::Fire/GetPeaHeadOffset | MuzzleSolver + ActorSprite | MuzzleSolver... / ShooterUsesTheVisualMuzzle... |
| 僵尸速度 0.23..0.37 | PickRandomSpeed @0x524A70 | WalkerComponent + JSON | 组件测试 |
| 啃食 4HP/4tick | baseline §10 | WalkerComponent | WalkerMovesAndEatsThroughGenericComponents |
| 撑杆 60 tick/落点 | baseline §10 (TODO exact) | WalkerComponent + VaultComponent | PoleVaulterVaultsAndLandsAheadOfThePlant |
| 预览=战斗 | 用户要求 | 同一 Actor.Spawn | PreviewAndBattleUseTheSameActorState_OnlyAiFlagDiffers |
| 30/60 固定步 | 100 Hz 基线 | ActorFrameClock | FrameClock_ConsumesTheSameTicksAtAnyRenderRate |

## 11. 旧代码迁移/删除清单（2026-12-14 已执行）

依据 work/pvz_research/rebuild/legacy-audit.md；下列旧文件已物理删除，不保留空壳。

| 旧文件 | 旧专用逻辑 | 迁移到 | 状态 |
|---|---|---|---|
| src/Simulation/PlantBehaviors.cs | ShooterBehavior/SunflowerBehavior/CherryBombBehavior/PotatoMineBehavior/ChomperBehavior | ActorComponents.cs 的 shooter/sunProducer/fuseExplosion/proximityMine/meleeConsume | 新组件在 LevelScene 跑通 + 对拍 |
| src/Simulation/CombatSystems.cs | PlantSystem 查表、ZombieSystem 撑杆特判/Animate/Eating、ProjectileSystem 寒冰特判 | ActorSimulation + walker/shooter/ProjectileMotion | LevelScene 替换旧 World |
| src/Simulation/Entities.cs | PlantEntity.SeedIndex、ZombieEntity.TypeIndex 及每类字段 | ActorInstance + ActorDefinition | 旧 World 删除时 |
| src/Simulation/World.cs | 旧 100Hz world/tick 顺序 | 新 runtime（level-runtime） | 场景入口替换后 |
| src/Simulation/CombatTypes.cs/Systems.cs/SimQueries.cs | 旧战斗类型/系统/查询 | 保留 Core 常量/RNG/几何；实体查询由 host 提供 | 旧 World 删除时 |
| src/Presentation/Battle/BattleViews.cs | PlantView/ZombieView 每 seed/type 分支与 fallback | PlantActor/ZombieActor + JSON | LevelScene 接管表现 |
| src/Presentation/Battle/ManifestActors.cs | 旧 manifest/fallback actors | ActorSprite + actors.json | 同上 |
| src/Presentation/Battle/BattleScene.cs 等 | 旧 Battle 总控 | LevelScene | lead 统一提交删除 |

保留：src/Core/*（Mt19937/SimClock/SimConstants/BoardGeometry/ZOrder）、src/Data/* 数据管线、
src/Presentation/Reanim/*。

## 12. 已知 TODO / 边界（早期快照；数量与状态已过时，当前见能力表）

> 下文“13/10”“40/26”等是当时的阶段数字，后续轮次已继续补齐；当前 `implemented/dataOnly` 数量与清单只以 [docs/CURRENT_CAPABILITIES.md](CURRENT_CAPABILITIES.md) 的 actors 表为准。

- 视觉映射 13 植物/10 僵尸；其余 40 植物/26 僵尸是 `dataOnly`（其中 4 植物/3 僵尸已有 visual，
  但行为/数值仍未逐项验收），evidence 里标 TODO，不凭记忆补图。
- P_01/P_06/P_08 的 muzzle offset 初值来自嘴图尺寸，需原版逐帧截图校准。
- Newspaper 断纸后的 anim_gasp 时长、MAD 速度 0.89..0.91 尚未进新组件。
- 特殊僵尸（矿工/蹦极/气球/巨人/Boss 等）只有通用 walker/armor 数据，特殊行为 TODO。
- 非射手/特殊植物行为除首批 8 个外仍是 dataOnly。
- _ground 步态已迁入 WalkerComponent；Z_05 撑杆的 anim_run 37 帧/U 30 units 已按同一公式生成，但 61..66/84..90 平台窗只适用于共享 Zombie anim_walk。

## 13. 已执行验证（2026-12-14）

```
dotnet build PVZGodotZP.csproj                 0 warnings / 0 errors
dotnet test  PVZGodotZP.Core.Tests             130 passed / 0 failed
godot --headless --path . res://src/Scenes/LevelScene.tscn -- --selftest
                                               56 passed / 0 failed（5 个 Z_01 预览 + 2 个 P_01 +
                                               1 个 Z_01 战斗；投射物/伤害/死亡事件已到 host）
godot --headless --path . res://src/Dev/ActorSmoke.tscn
                                               P_01 head=true muzzle=true moved=true（60 帧）
godot --headless --path . res://src/Dev/ActorAnimationAcceptance.tscn
                                                checks=5931 failures=0；
                                                P_01 30/60/144fps shots=[35,185,...,935]；
                                                muzzle 从帧0到 FireFrame 移动；
                                                Z_01 30/60/144fps 6s X=629.2519（同一 _ground cursor）；
                                                Z_01 maxTickStep=0.2192px plantedFootSlip=0.0461px；
                                                Z_01 idle2/idle 约75/25、rate 范围、walk2/walk 约50/50
```

`src/Dev/ActorSmoke.tscn` 是 headless 冒烟工具（60 帧后自退），用于验证同一 `Actor.Spawn`
路径确实加载了 PeaShooterSingle/Zombie、头部层和逐帧移动的 muzzle；不是生产场景。

## 14. r92：全动画状态阴影显隐 + 舞王/伴舞缩放锚点（2026-12-18）

- **原版门控**：`Zombie::HasShadow`（GOTY Zombie.cpp:9304-9340）对普通 dying / burned / dead 无影；`PHASE_RISING_FROM_GRAVE`、`PHASE_DANCER_RISING`、`PHASE_POLEVAULTER_IN_VAULT` 无影；`PHASE_ZOMBIE_MOWERED`（mower 压扁 51 tick）**仍返回 true**（影保持到 DieWithLoot 移除）。`Zombie::DrawShadow` 本身不随 walk/eat/snap/hold/chill/freeze 动画帧移动；只有 mindControl 的 backwards X 分支（r87）和已数据化的类型分支。
- **`ActorInstance.ShowsGroundShadow`**：`IsZombie && !RemoveRequested && !GraveRising && Phase != Vaulting && (IsAlive || (MowerSquashStarted && Phase == Dying))`。`ActorSceneBridge.BuildGroundShadowItems` 改用该属性（原只排除 Vaulting 且要求 IsAlive）。
- **缩放锚点**：`Zombie::UpdateReanim`（GOTY 5312-5365；本地 `FUN_0052c310`）用 `SetPosition(anOffsetX+30−30s, anOffsetY+120−120s)` 围绕 (30,120) 缩放。`ActorSprite.Configure` 在 `isZombie` 时把 `(30(1−sx),120(1−sy))` 加到 scale-1 的 `visualRootOffset` 上：Z_09/Z_10（s=.8）本体根 **(15,−8)→(21,16)**；state.X/Y、碰撞、`GroundShadowWorldX/Y`、灰烬/肢体/冰层坐标不变（灰烬/冰层仍按原版 mPos 偏移）。
- **Dancer opposite**：`Zombie::UpdateReanim` 5333-5369 对 DANCER/BACKUP 重置 opposite，`PHASE_DANCER_DANCING_IN && !mIsEating` → true，再 `mMindControlled` 取反；opposite 时 `anOffsetX += 90*s` 且 m00=−s。`ApplyMindControlPose` 现按 `dancingIn ^ MindControlled` 处理（`!IsPreview` 防止预览 State=0 误当 DANCING_IN；`Phase != Attacking` 对应 !mIsEating）。影子/粒子不镜像；魅惑舞王影 X=state+7，普通舞王影 X=state+19。
- **Dancer rising clip**：`DancerClipBottomLocal(alt, .8)` = `(121−24+alt)/.8` = `(97+alt)/.8`（扣除 r92 的 24px 缩放锚点补偿）；`GlobalTransform*(0,local)` 的原版世界线仍为 `state.Y+113`。
- **证据**：`work/r92-shadows/R92ShadowProbe.cs/.tscn`（真实 800×600 窗口、真实 LevelRuntime/ActorBridge/GroundShadowLayer；基线 52 checks 37 pass/15 fail → 修后 **52/52 PASS**，日志 `runs/baseline.log` / `runs/after2.log`），含真窗像素影心/影框、Z_09 起手 DANCING_IN 镜像、arm-raise 姿势脚底到影子的 24px 差、四个 Z_10 真 summon rising、mower 51 tick、进食/进食时击杀/魅惑/魅惑死/灰烬/出土/寒冰。回归：GeometryR60 144/144、ZombieVisualRootR42 57/57、NightShadowR56 58/58、ShadowR41 140/140、R65Shadow 17/17、NightZombiesR54 56/56、R87ClipZ07 104/104、R60Layers 54/54、R60Combat 44/44、GraveRiseR65 64/64；Core tests 1099/1099。

## 15. r94：舞王聚光灯 + 舞伴 DANCER_RISE + 舞者视觉大小产品覆盖（2026-12-18）

- **聚光灯（仅 Dancer prefab）**：原版 `Zombie::DrawDancerReanim`（PvZ-Portable `Zombie.cpp:5612-5656`，调用 `5746-5748` 仅 ZOMBIE_DANCER）。`Zombie::BeginDraw` 把 Graphics 移到角色根 `(mX,mY)`；`Reanimation::Draw` 只对 body 的 track matrices 乘 overlay scale/mirror，不修改 Graphics，因此两盏灯的原点都是 **actor root**，不是 Sprite/Body 局部坐标。`PvzpDrawImageScaledF` 以 4× scale 画白 alpha 贴图：先 `spotlight2.png` (50×20)→矩形200×80 @(-30,60)，再 body reanim，再 `spotlight.png` (50×155)→矩形200×620 @(-30,-480)。`DancerSpotlightNode` 为 `ZombieActor` 同 Z 层兄弟：`DancerSpotlightFront → Sprite/Body → DancerSpotlightBack`（冰层仍保持 IceBack→front→body→back→IceFront）；不是 `Sprite` 子节点，故不乘 body 的显示缩放、不被镜像，也不新建独立/高 z 图层。
- **颜色/门控**：`DancerSpotlightRules.ColorIndexForAge(age)` = `age>=700 ? age/100*7%5 : 0`，case0..4 字节色为 (250,250,160),(114,234,170),(216,126,202),(90,110,140),(240,90,130)。两盏 `CanvasItem.Modulate` 同色、alpha1；白 alpha mask 原字节/分辨率保留在 `assets_local/generated/startup_slice/images/spotlight{2,}.png`（交付目录 `deliverables/assets/images/`，不进 git patch）。门控：`DANCING_IN` / `SNAPPING_FINGERS`(state1) / 普通 dying / 被移除 / ash / `SCENE_ZOMBIES_WON` 不画；`SNAPPING_FINGERS_WITH_LIGHT`(retry state4)、`HOLD`(state2)、`DANCING_LEFT`(state3) 画；魅惑仍画且灯锚在 actor root；来源 `PHASE_ZOMBIE_MOWERED` 未排除（port=Dying+MowerSquashStarted）。`IActorHost.ZombiesWonScene` 由 ActorSceneBridge 按 `HouseEntryActive || Phase==Lost` 提供，`ZombieActor.SetAnimationsFrozen(true)` 会立即同步门控，冻结的非 winner 不残留灯。
- **舞伴出土粒子**：`SummonBackupDancer`（`Zombie.cpp:2815-2849`）只对成功 `AddZombie` 的 backup 在 `int(mPosX)+60, int(mPosY)+110`（roof high-ground 再 −30）、`MakeRenderOrder(RENDER_LAYER_PARTICLE,row,0)` 添加 `PARTICLE_DANCER_RISE` id33 并 `FOLEY_GRAVESTONE_RUMBLE`。`DancerComponent.SummonBackups` 在 `SpawnSummonedZombie` 返回非零时调用 `IActorHost.BackupDancerSummoned` 并播放 `gravestone_rumble`；`ActorSceneBridge` 把真实 backup 的 row/X 交给 `LevelRuntime.RequestDancerRiseParticle`，不消耗 board RNG。粒子数据 `systems.dancer_rise` 原样合并 EN `DancerRise.xml.compiled` 解码 JSON（sha256 `17755a…`，2 emitters DancerDirtSplash/DancerDirtClumps，200 tick，DIRTSMALL/DIRTBIG 已存在）。复用 `_graveRiseFxByRow` 与 `GraveRiseParticles_0..5` 子层（相对 Z `row*10+3`，EntityRoot +5→有效 `row*10+8`，同行 actor `row*10+6` 上方、下一行 actor 之下）。请求在 Bridge.Tick 排队，在该 tick `AdvanceGraveRiseParticles` 之后才构造，故出生 tick `Updates=0`（构造器首 Update）且当 tick 不重复 Step；T+199 仍活但 alpha0，T+200 移除。`DancerRiseParticleSystemsSpawned` 单独累计，`GraveRiseParticleSystemsSpawned` 仍只数墓 rise，row 列表供共用层绘制。中心用 r87 的 `BoardGeometry.GetZombieRiseParticleY`（已含 −30；night 平地=rowY+80，不是 state.Y+110，也不含 altitude）。
- **大小（按用户偏好偏离原版，强制标注）**：原版证据 `Zombie.cpp:651-677` 对 Z_09/Z_10 仅设 `mScaleZombie=0.8`，`UpdateReanim:5364` 只 `OverrideScale(.8,.8)` 一次，结合 pivot `SetPosition` 与 `Reanimator::GetTrackMatrix` overlay 相乘；原美术本就更大（Dancer body64×59 vs normal53×63，头同53×48）。r94 实测 .8 时 idle中位高 Z_01=120/Z_08=138/Z_09=113/Z_10=120，walk 123/125/110/114——只矮约6–11%，不存在双重.8。按用户“太小”体感，**产品覆盖**把 `Z_09/Z_10` 的 `reanim.scaleX/Y` 与 `shadow.scaleX/Y` 同升到 **.9**（原版.8保留于报告/本段）；walk/移动 scale、速度、hitbox、State/位置不变。pivot 随 effective scale：root (15,−8)+(3,12)=(18,4)，世界 pivot 仍 state+(45,112)；魅惑/入场 opposite 仍由 `ApplyMindControlPose` 用 Sprite 当前基准 .9：DANCING_IN 镜像 root X=99，魅惑镜像 X=99；Shadow 参数中心仍 state+(19,92)、尺寸×.9；clip local=(109+alt)/.9，world line 仍 state.Y+113；四个 backup 的 rising root Y=4−altitude。改后真窗全动画帧中位高：idle Z09=127/Z10=135（Z01=120、Z08=138），walk Z09=124/Z10=128（Z01=123、Z08=125），均落普通范围±5%；原.8数据/截图保留于 `work/r94-dancerfx/out_r94-size2/`，产品后 `out_r94-size-final/`。

## 16. r109：伴舞僵尸断头耳环 / 断臂骨 / 图鉴舞王舞伴 1.0 预览（2026-12-18）

- **断头后悬浮金色耳坠（BACKUP_DANCER）**：EN 1.0.0.1051 `Zombie::DropHead @0x529a30` 先对所有僵尸 `ReanimShowPrefix("anim_head"/"anim_hair"/"anim_tongue")`，随后对 `mZombieType == 9` 单独 `ReanimShowPrefix("anim_earing", HIDDEN)`。本地 `Zombie_dancer` 没有 GOTY 的 `Zombie_disco_chops`/`Zombie_backup_stash` 轨；头部饰品轨名是 `anim_earing`（金色闪电耳坠），不在旧的三个前缀里，所以掉头后悬空。r109 仅在 Z_10 的 `damageStates.headHidePrefixes` 追加 `anim_earing`（数据驱动，`HideTracksWithPrefixLocked` 原有代码无需改）；Z_09 舞蹈家与其它 9 个有 DamageStates 的僵尸数据不动。`anim_head1/2`、`anim_hair`、`anim_earing` 隐藏，而 `Zombie_Jackson_body1/colar/innerarm_*` 等无头身体轨照常播放（R109 探针掉头后 12 tick 再验）。
- **断臂骨（BACKUP_DANCER）**：EN 1.0.0.1051 `Zombie::SetupReanimForLostArm @0x529ef0` 对 type 9 只隐藏 `Zombie_outerarm_lower`/`Zombie_outerarm_hand`，无 upper 图覆盖（type 8 DANCER 有 `DAT_006a7a54` upper2）；EN `main.pak` 也没有 GOTY 的 `IMAGE_REANIM_ZOMBIE_BACKUP_OUTERARM_UPPER2` PNG。r109 为 Z_10 补上数据化的断臂状态：`armUpperTrack=Zombie_Jackson_outerarm_upper`、`armUpperImage=IMAGE_REANIM_ZOMBIE_BACKUP_OUTERARM_UPPER2`、`armUpperImageFile=reanim/Zombie_dancer_outerarm_upper2.png`。该 23×30 PNG 是派生图（EN 1.0.0.1051 原包无此文件，放在 gitignored `assets_local/generated/startup_slice/reanim/textures/reanim/`，交付 `work/r109-dancer-art/assets_overlay/reanim/`；`analysis/make_backup_upper2.py` 可复现）：`Zombie_dancer_outerarm_upper.png` 第 0..21 行原样 + `Zombie_Jackson_outerarm_upper2.png` 第 22..29 行的白色骨头/破袖口，红袖色调映射到伴舞手臂的深绿描边。原有 `ApplyArmDrop` 的 `SetTrackImageOverride` 通用代码直接生效；无 actor-id 分支，其它僵尸的 upper2 覆盖未改。
- **图鉴舞王/舞伴预览大小**：r108 给 `almanac.json` 的 DANCING_ZOMBIE / BACKUP_DANCER 写了 `liveScale=0.8` 与 `liveShadowGeometry.scaleX/Y=0.8`（GOTY 源 mScaleZombie）。r109 按用户反馈/lead 确认的预览产品口径，两类改为 `liveScale=1.0`、shadow `scaleX/Y=1.0`（`offsetX=19, offsetY=92` 不变），数据驱动、其它 24 个图鉴僵尸不变。按 r108 的 `AddLiveZombie` 公式：body overlay=(559+15,175−8)=(574,167)、scale (1,1)；shadow top-left=(559+19,175+92)=(578,267)、scale (1,1)，shadow 中心 (621,285)=mPos+(62,110) 不动，相对 body 原点 (47,118) 与普通僵尸相同，即影随体缩放且脚底对齐。Gameplay r94 的 0.9 产品缩放（actors.json reanim/shadow scaleX/Y=0.9）不受影响。
- **验证**：`src/Dev/R109DancerArtProbe.cs/.tscn`（真窗，非 headless）→ `work/r109-dancer-art/run_matrix.ps1` 10 run（almanac/dancer × 800×600 4:3、1280×720 16:9、1920×1080 × HD off/on）：almanac 14 checks/run、dancer 29 checks/run 全 0 fail；`reg/r109_matrix_summary.txt`、`runs/*/run.log`、`out/*/`。回归：Core 1204/0、golden-saves 30/0、validate-levels LEVELS OK、LevelScene selftest(1-1) 239/0、R107 9-run 272 checks/0、R108 almanac 6×12/0、R67Almanac 147/0；均见 `reg/`。
