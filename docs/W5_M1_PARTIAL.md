# W5 M1 5-1 垂直切片 — 部分实现（未完成、未开 capability、未 commit）

> 更新：R49 已完成并打开 5-1（见 docs/W5_M1_R49.md）；本文件保留 728735e 之前首轮部分实现记录。
> 实现代理：w5-m1；tree=`tree-e9fc03cd373e4dd5`。基线：`D:\all\项目\PVZGodotZP` HEAD `d882fde`（W5 M0）。
> 本文件诚实记录本轮已落的可验证代码与未完成项；**5-1/5-2..5-10 的 JSON、capability、路由、奖励链均未改动**，5-1 仍 pending、5-10 仍 cap=false。
> 结论：M1 验收条件（双窗 5-1 专项真窗探针全绿、BUNGEE/sky-drop、完整 v3 数据与奖励）未满足，不能打开 `capabilities.levelScene`，不能交付为已完成 M1。

## 0. 本轮已完成并验证的代码/数据

### 0.1 屋顶呈现（部分）
- `src/Level/LevelScene.cs`：`HouseGameOverArt` 增加 `TerrainKind.Roof`：无 interior overlay（源 Board.cpp 6686-6696 没有 roof 分支）；mask=`background5_gameover_mask.png`，位置 `(-220,81)`（源 Board.cpp 6706 `IMAGE_BACKGROUND5_GAMEOVER_MASK, -220, 81`）。`InteriorOverlay` 改为可空，绘制条件加空判断。
- background5 资产在 M0 已落 manifest；`presentation.background` 偏移 `-220` 有源 `Board::DrawBackdrop` 的 `-BOARD_OFFSET`（GameConstants.h:33 BOARD_OFFSET=220）依据。**尚未修改 5-1 JSON，也不会为半成品补 level background 字段**。
- 未做：RoofCleaner mower、roof 街景/预览修正、屋顶 intro 相机/预览数值、roof 专项双窗视觉验证。

### 0.2 P_33 CABBAGE-PULT + MOTION_LOBBED（核心代码已落，未接 route）
数据 `src/Data/GameData/actors.json`：
- 新增 projectile `CABBAGE`：`family=cabbage`、`motion=lobbed`、`damage=40`、`damageRangeFlags=13`、`lobbedMinCollisionZ=-30`、`lobbedGroundZ=80`、`lobbedRotationStart=-7π/25`、`lobbedRotationSpeedMin/Max=-0.08/-0.02`、`lobbedShadowOffsetX/Y=3/10`、`lobbedShadowScale=1.6`、`lobbedAccelerationZ=0.115`、`lobbedRangeDivisorTicks=120`、`lobbedMinRangeX=40`、`lobbedVelocityZBase=-7`、`image=reanim/textures/reanim/Cabbagepult_cabbage.png`、`fireCues=["throw"]`（Projectile.cpp 42, 89-92, 104-107, 511-640, 825-939, 1013-1015, 1119-1127, 1172-1197；Plant.cpp 4543, 4564-4568, 4658-4660, 4682-4723）。
- `P_33`：reanim `Cabbagepult`（`anim_idle`/`anim_shooting`；Cabbagepult.json anim_idle 5..35、anim_shooting 36..73）；`shoot`: layer body、anim_shooting、rate 35、counter 32、origin (5,-12)；`shooter` 参数 burstCount1/launchRate300/launchResetJitter15/attackOffsetX60/attackWidth800/damageRangeFlags13/holdShotAfterRelease true；`bodyRate` 10..15；`blink` anim_blink 5f attach anim_face hide anim_eye；shadow (-3,51)。**status 仍为 `dataOnly`（未假称 implemented）**。
代码：
- `src/Actors/BattleProjectiles.cs`：新增 `ProjectileMotionKind.Lobbed`、`ProjectileFamily.Cabbage`、`LobbedProjectile`。`AdvanceLobMotion` 按源序 `mVelZ+=accZ; X+=VelX; Y+=VelY; Z+=VelZ; rotation+=rotSpeed; slope=GetPosYBasedOnRow(new)-old; Y+=slope; Z-=slope; ShadowY+=slope`；`CollisionAllowedThisTick`（age>20 且 rising 或 Z<=-30 禁止命中）；`HitGround` Z>80；`OverlapsZombieLob` 用整数截断的 40×40 projectile rect 对同一行 body span + `Y-Altitude`、115 高 zombie rect；`DamageFlagsOnHit` 返回 `BypassShield`；roof shadow anchor 用 +3/+10、scale 1.6*200/(clamp(-Z,0,200)+200)；绘制用 rotation 并返回 `(X,Y+Z)`。
- `src/Actors/ShooterComponent.cs` / `ActorSimulation.ReleaseShot`：lobbed 弹在 fire tick 重新 `TryGetZombieTargetInAttackSpan` 找目标并算 `rangeX = targetCenterX - velocity*50 - originX - 30`、`rangeY = zombieTop - originY`，clamp rangeX>=40，`velX=rangeX/120, velZ=rangeY/120-7, accZ=0.115`；目标在花盆上时 originY-=5；处理 chilled/backwards/NotWalking 的 lead 归零，Dolphin/Pogo/Snorkel/Boss 的特判按数据/阶段写；host 新增 `SpawnLobbedProjectileRequest`（宽屏无关）。
- `src/Level/LevelRuntime.Host.cs`：`SpawnProjectile` 在 lobbed 时于 Fire/AddProjectile 点 roll `RandRangeFloat(-.08,-.02)` rotation speed、传 lobbed 参数；`src/Level/LevelRuntime.Update.cs`：`UpdateProjectiles` 单独走 lobbed 物理，处理垂直碰撞、同排最左目标、BypassShield 伤害、groundZ 落地与命中音效。
- 未做：`PARTICLE_CABBAGE_SPLAT`（startup_slice particles.json 无该粒子）、`ApplyButter`/Kernel/Melon 后续，roof 全范围专项真窗；**P_33 `status` 仍 dataOnly**。

### 0.3 P_34 FLOWER_POT（数据/规则/组件/预置均落，未开 route）
数据 `actors.json`：
- `P_34`：`reanim.body=Pot`（Pot.json anim_idle 0..12）、`bodyRate` 10..15、`blink` 空 clips 但保留 400+Rand(400) roll、`flowerpot` 组件、shadow raw(-4,46)+height26 = (-4,72)（Plant.cpp 3886-3890, 3583-3586）、`plantDrawHeightOffsetY=26` 已有。**status 仍 dataOnly**。
- 给 P_07 CHOMPER/P_26 PLANTERN 加 `flowerPotHeightOffsetY=-10`，P_14 SCAREDY_SHROOM 加 `0`，其余默认 `-5`（PlantFlowerPotHeightOffset 3486-3536 at scale 1）。
代码：
- `src/Actors/FlowerPotComponent.cs`：OnSpawn（非 preview）置 `State=47`（STATE_FLOWERPOT_INVULNERABLE，Plant.h 106）、`StateTimer=100`、`CanBeEaten=false`；每 tick 按源先递减计时，到 0 清成 `STATE_NOTREADY=0` 并恢复 CanBeEaten（仍可被选为吃目标但该 100 tick 不掉血，对应 Zombie.cpp 7057-7072）；若上覆活植物则 `BodyAnimationRateFps=0`，被揭除后 `RandRangeFloat(10,15)` 重置（Plant.cpp 495-500, 4955-4963）。
- `ActorCatalog/ComponentParameterRules/ActorComponentFactory` 注册 `flowerpot` 组件类型与空参数 whitelist。
- `src/Level/ActorSceneBridge.cs`：Snapshot 的 `IsBasePlant` 把 `HasComponent("flowerPot")` 归入 under 槽（与 M0 FlowerPotRules 顺序一致）；缓存比较同步；新增 host `HasFlowerPotAt(column,row)` 与 `HasPlantAbovePotAt(column,row)` 实时查询。
- `src/Level/LevelRuntime.Battle.cs`：`CanPlantSeedAt` 在 `Plan.Terrain==Roof` 时走 M0 `FlowerPotRules.CanPlant`（IsRoof/IsDirt/under/normal/pumpkin/flowerpot/IsAquaticOnly/IsSpikeweed/IsPumpkin trait），非 roof 保持旧 PlantPlacementRules 不动；`TryPlant` 的 Y 改为 `BoardGeometry.GridToPixelY(gridX, gridY, Terrain)`（源 PlantInitialize 用实际列；旧非 roof 地形公式与 x 无关，不变），`plantedIsBase` 包含 flowerpot。
- 新增 `src/Level/LevelRuntime.Roof.cs`：`PlaceRoofFlowerPots` 在 `InitializeBattle` 末尾（skySunCountdown draw 之后、旧关卡不进入），仅在 Roof 地形按 `FlowerPotRules.PreplacedRoofCells(Definition.Index,false,true)` 生成真实 P_34（x=0..4/y=0..4 共 25，使用实际列 `GridToPixelY(gridX,gridY)`）；`RoofFlowerPotsPlaced` 可观测。**未写 route，未创建 5-1 v3 JSON**。
- `src/Presentation/Actors/Actor.cs`：构造 Sprite 时对非盆、非 preview 植物，若 `Host.HasFlowerPotAt(col,row)` 则 height += `definition.FlowerPotHeightOffsetY`（静态构造期；未做运行时 pot 被铲/死后动态更新 height 的联动）。
- 未做：屋顶预置盆已存在但 5-1 不开 route，所以本探针没有真窗证据；未做 Bungee 抓盆让位、动态 pot offset、铲/偷后的完整交互、Bungee sky-drop。

## 1. 门禁/测试结果（本轮实跑）

证据目录（会话工作区）：`D:\all\项目\DSH工作区\work\w5-research\m1-partial\`。
| 检查 | 结果 | 日志 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.csproj --nologo` | exit0；0 errors；109 warnings（既有量级） | `build.log` |
| `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --nologo --no-restore` | exit0；**通过 1922 / 失败 0**（原1917 + 新 World5M1CoreTests 5） | `core-full.log` |
| `godot --headless --path REPO -- --validate-data`（隔离 APPDATA + slice root） | exit0；`LEVELS OK levels=50 ... projectiles=9 ... crossIssues=0` | `validate-data.log` |
| `pwsh tools\fidelity\CoordinateGate.ps1` | exit0；PASS 199 files | `coordinate-gate.log` |
| `pwsh tools\fidelity\LevelIdGate.ps1` | exit0；PASS 180 files | `levelid-gate.log` |
| `dotnet run --project tools\capabilities\CapabilityReport.csproj -- --check` | exit0；report is current（未重生成，因为未改 capability） | `capability-check.log` |
| `godot --headless ... LevelScene.tscn --level=1-1 --selftest --mute` | exit0；`passes=239 failures=0` | `selftest-1-1.log` |
| `pwsh tools\save_golden\run-save-golden.ps1`（GODOT_BIN、EN/CN env） | exit0；`GOLDEN SAVE SUMMARY pass=30 fail=0` | `save-golden.log` |

新增 `World5M1CoreTests.cs`（5 facts）：`CabbagePultAndFlowerPot_Data_WireShooterReanimAndPotComponents`、`CabbageLob_FlatArc_MatchesSourceOrderAndGroundHit`、`CabbageLob_RoofSlope_ShadowAndFlightHandOffEveryTick`、`CabbageLob_CollisionGatesAfterAge20_AndUsesTruncatedRectAndBodySpan`、`FlowerPot_StartsInvulnerableFor100Ticks_ThenBecomesEatable`。

因数据新增 Cabbage 投射物、Cabbage/Pot 体 reanim/阴影、flowerpot 组件，按新真值更新了既有数据计数/阴影 oracle 门禁：`World3TorchwoodDolphinR118Tests`（projectile 8→9）、`BlinkClipsR58Tests`（+P_33、20→21）、`World3KelpR116Tests`（known component 39→40）、`PlantRateRngR56Tests` 与 `PlantMechanismsR24Tests`（body reanim 32→34）、`ShadowR41Tests`（plant shadows 26→28、oracle 加 FLOWER_POT raw(-4,46)/+26→72、Cabbage -3,51）、`NightShadowR56Tests`（all shadows 45→47）、`DataCrossValidatorTests`（known component 39→40）、`ZombieR6Tests`（FLOWER_POT 分支）。**未改 capability 数量/40→41 等任何路由期望**。

## 2. 明确未完成（M1 不能判绿）
1. **BUNGEE Z_21 全状态机**：PickBungeeZombieTarget/偷植物/承载/降落伞/技能/受击门/音效/绘制均未实现。`actors.json` 仍 dataOnly、reanim.body 空；未改。
2. **最后波 roof sky-drop**：`SpawnZombiesFromSky`、`SetupBungeeDrop`、200 tick after final wave roof branch、`BungeeDropZombie` 绑定/渲染都没做；所有 roof 关仍不能正常打完最后一波。
3. **5-1 v3 数据/奖励/呈现链**：5-1.json 未改（仍 schemaVersion 2、无 capability/background/intro/lawn/readySetPlant/firstCountdownReplay）；未做 33 张 pool 校验、intro/Dave 1201/roof music `grazetheroof`/FLOWER_POT 奖励展示与解锁、seedbank/解锁链；因此 5-1 仍 pending。
4. **专项双窗探针**：25 盆开局/无盆拒绝/Cabbage 抛物命中与绕盾/Bungee intro@5,9/最后波空投/通关→FLOWER_POT/仅 5-1 可路由，这些真窗探针尚未写、未跑；没有 800×600/1280×720 结果。
5. **未做/已知缺口**：Cabbage 命中/落地 CabbageSplat 粒子（startup_slice particles.json 缺该粒子）；FlowerPot 动态 drawHeightOffset（目前只在 Actor 构造期应用，铲盆后的运行时更新未做）；FlowerPot/目标 Sleep/Wake 与 Coffee IsFlying 数据字段（仅预留 `ActorPlacementDefinition.IsFlying`，无 P_36）；RoofCleaner mower/购买门/绘制；roof intro 街景与预览修正；成就与 5-5 BungeeBlitz/5-10 完全未碰。
6. **capability 未开**：`src/Data/Levels/5-*.json` 零改动；`docs/CURRENT_CAPABILITIES.*` 未重生成；5-1 仍不可路由，5-10 仍 false。

## 3. 建议下一轮接续顺序
1. 先实现 BungeeComponent（Z_21）+ roof sky-drop（用通用数据/地形判定，禁止 level-id 字面量）；用 headless 测试覆盖 target/pick/drop/lift/damage gate。
2. 发 5-1 v3（cap 仍 false）并写专用双窗真窗探针；修完 Cabbage splat、动态 pot offset、preview 等呈现项。
3. 全过后再只把 5-1 `capabilities.levelScene=true`，同步 capability/validator/golden/路由计数期望与探针证据，最后才考虑 5-2。

## 4. 改动文件清单（未 commit）
见 `git status --short`（24 modified + 3 untracked 本轮文件；测试改10个；产品改16个：Actors 7+新增 FlowerPotComponent、Level 5+新增 LevelRuntime.Roof、Presentation Actor、GameData actors.json）。
