# W5 M1 第一轮独立验证 — 机制 / 音频（R141）

> 独立只读代理：`w5-review1-mech`；tree=`tree-e9fc03cd373e4dd5`；task=`w5-review1`。
> 项目 `D:\all\项目\PVZGodotZP`；HEAD `6c47186`（开工工作树 clean）。源对照 = `D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`。
> 权限：未改 production/test，未 commit；本席只新增本报告。外置只读 harness 和实跑日志在 DSH 工作区 `work` / `runs`，不属仓库交付。

## 0. 结论（先给 lead）

**FAIL / 打回修复。5-1 的基准探针虽绿，但机制与音频顺序存在至少 7 个新的、可定位的偏差，其中 4 个直接影响 5-1 可玩状态。** 这些不是 R50 §8 已自列的视觉债务，也不在现有 47 条 R49 探针断言里。

| 编号 | 严重度 | 新 FAIL 摘要 |
| --- | --- | --- |
| MECH-R141-01 | 高 | `RISING_WITH_BUNGEE` 未进入 `NotOnGround`，且种植快照的 grabbed 字段硬编码 false：被吊盆栽/植物仍是正常目标、可继续被啃；被抓空盆的 63 tick 窗口可错误种下 Cabbage。 |
| MECH-R141-02 | 高 | 冰冻的 Bungee 的 `StateTimer`/动画游标仍递减并完成 Grabbing→Lift→Rising→消失；源在冻结时 `UpdateZombieBungee` 整体停更。 |
| MECH-R141-03 | 高 | Z_21 没写碰撞体，实际回落普通 `[36,42]`；源 Bungee 是 `(-20,22,110,94)`。Cabbage 对 Bungee 的目标中心差 22 px，左半身命中缺失（外置 harness 已复现）。 |
| MECH-R141-04 | 高 | Bungee 被烧烤/爆炸火烧时走错 charred 即时死亡分支且没有 `BungeeDropPlant`/释放；被抓住/吊起的盆或植物可永久卡在 Bungee 状态。 |
| MECH-R141-05 | 高（音频/RNG） | Cabbage 发射的旋转随机先于 `PlayFoley(THROW)`；源先播音效（pitch/候选共享 RNG），再 `AddProjectile` 抽旋转随机，整条 RNG 流顺序反了。 |
| MECH-R141-06 | 中 | Cabbage 的 `ZombieTargetLeadX` 用 float 中心/速度公式，源与项目已有工具都用整数 mX/矩形中心；移动目标每发都偏。 |
| MECH-R141-07 | 中低（屋顶几何） | sky-drop 被吊僵尸的 Y 用 `dropped.X=carrier.X-15` 采样坡面；源调用的是 carrier 的 `GetPosYBasedOnRow(row)`，col4 时初始 Y 差 3.75 px（外置 harness/公式可复算）。 |

## 1. 本席实际运行的基线（不是只看作者报告）

- 开工 `git status --short` 为空、`rev-parse --short HEAD`=`6c47186`。
- `dotnet test tests/PVZGodotZP.Core.Tests/PVZGodotZP.Core.Tests.csproj --no-build --nologo --filter FullyQualifiedName~World5M`：**44 passed / 0 failed**（W5M0+M1 聚焦测试，未重建）。
- 用指定 runner、`-NoBuild` 独立重跑 `res://src/Dev/R49W5M1Probe.tscn`：
  - `-Tag mech-r141-800 -Locale en -Resolution 800x600` → exit 0，**47 pass / 0 fail**，`R49 DIGEST battle=9C054AD5209480E2 len=1068`。日志 `D:\all\项目\DSH工作区\runs\mech-r141-800\run.log`。
  - `-Tag mech-r141-1280 -Locale en -Resolution 1280x720 -Wide` → exit 0，**47 pass / 0 fail**，同 digest。日志 `D:\all\项目\DSH工作区\runs\mech-r141-1280\run.log`。16:9 运行报 `visible=1066x600 window=(1280,720)`（等比例内容区，探针自身通过）。
- 该探针是制作方自写，只证明它断言的正常路径；以下 FAIL 是它的新反例。探针的 Cabbage 只打静止 `Z_07`，Bungee 只测自然坠落/释放和手改 AtBottom，不覆盖冰冻、Bungee 碰撞体、被抓时种植、火烧或 Bungee 目标瞄准。
- 另建了不修改仓库的外置只读 harness：`D:\all\项目\DSH工作区\work\w5-review1-mech-harness`（引用 HEAD 已编译的 `PVZGodotZP.dll`/Core），结果见 §2.3 与 §4。

## 2. 新 FAIL：原版证据 → 项目证据 → 复现

### MECH-R141-01（高）Bungee 抓/吊植物不进入 NotOnGround，种植快照硬编码 false

**原版**：`Plant.cpp:2880-2889` 的 `Plant::NotOnGround()` 明确包含 `mOnBungeeState == RISING_WITH_BUNGEE`（还包含 squished/dead）。因此 `Board::GetPlantsOnLawn`（`Board.cpp:2208-2211`）跳过吊起的植物，`Zombie::CanTargetPlant`（`Zombie.cpp` / `PlantStackRules.CanTargetPlant` 对照的 `6355`）拒绝僵尸继续选它。`Board::CanPlantAt`：`2776-2786` 对 under plant 的 `GETTING_GRABBED_BY_BUNGEE` 视为没有盆/睡莲；`2830-2837` 建盆早返回、普通种子需 live pot；`2889-2911` 的 normal 存在判断也基于 GetPlantsOnLawn 过滤后的槽。

**项目**：
- `src/Actors/PlantStackRules.cs:209-213` 的 `IsNotOnGround` 只查 dead/squished/squash，**完全没读 `plant.OnBungeeState`**；`GetPlantsOnLawn` 在 `:229-238` 因此照常纳入 rising 植物；`CanTargetPlant` `:295-296` 与 `FindPlantTarget` `:332-345` 因此让同排其他僵尸继续把吊起的植物当可吃目标。
- `src/Actors/BungeeComponent.cs:281` 已把目标置 `RisingWithBungee(=2)`，`:271-272` 置 `GettingGrabbed(=1)` 与 carrier；但 `src/Level/LevelRuntime.Battle.cs:519,522` 在 roof `FlowerPotCellState` 把 `UnderGrabbedByBungee`、`NormalGrabbedByBungee` **写死 false**，`:616-635` 的 `FindPlantsAtCell` 也只过滤 `IsAlive`，不按 `OnBungeeState/NotOnGround` 过滤。
- `src/Level/ActorSceneBridge.cs:1505-1518` 的 `HasFlowerPotAt`（文档称“live, not bungee-grabbed yet”）实际只查 `IsPlant/IsAlive/row/flowerpot`，**不查 `OnBungeeState`，也不查 `Squished`**。它同时污染 `ShooterComponent.ReleaseLobbedShot:426-428` 的花盆 -5 origin 与 `Actor.cs:454-462` 的植物盆栽高度偏移（它只被这两处和接口默认实现调用）。

**复现（纯状态，已实跑）**：用 `ActorCatalog.LoadEmbedded().GetPlant(33)` 初始化 P_34，`IsNotOnGround=False`；置 `OnBungeeState=2` 后仍为 **False**；源 `Plant.cpp:2888` 应为 True。harness 原始输出：
```text
P_34 pot IsPlant=True IsAlive=True baseline IsNotOnGround=False
P_34 pot OnBungeeState=2 -> PlantStackRules.IsNotOnGround=False (source Plant.cpp:2888 true)
P_34 pot OnBungeeState=0 control IsNotOnGround=False
```
**游戏复现**：5-1 用预置空盆（例如 col0,row2，无其他植物）等到 Z_21 落在该格进入 GRABBING（盆栽 `OnBungeeState=1`，约 63 tick 窗口）。选 `CABBAGE_PULT` 点这格：源 `aHasFlowerPot=false → PLANTING_NEEDS_POT`；项目 roof 分支因 hardcoded false 仍 `HasLiveFlowerPot=true`、normal 为空 → `CanPlantSeedAt=true`，会在被抓的盆上多长出一棵 Cabbage；随后盆被吊走，Cabbage 留在裸屋顶。反向地，在 `OnBungeeState=2` 的空盆处，源允许重种一个新的 FlowerPot，项目仍把旧盆当 under 而返回 NotHere。另一个现实后果：正在被吃/被瞄准的 Cabbage 被吊起后，项目仍允许普通僵尸继续啃它。

### MECH-R141-02（高）冰冻不会暂停 Bungee 状态机与共享游标

**原版**：`Zombie.cpp:1341-1344` `UpdateZombieBungee()` 首句 `if (IsDeadOrDying() || IsImmobilizied()) return;`；`Zombie.cpp:4347-4350` 的 mPhaseCounter 递减也受 `!IsImmobilizied()` 保护。Ice-shroom 的冻结包含 `EffectedByDamage` 可命中的 AT_BOTTOM/GRABBING（`Zombie.cpp:8107-8110`；5-1 选卡池本身就有 ICE_SHROOM）。

**项目**：`src/Actors/BungeeComponent.cs:173-180` 只对 `IsPreview || !IsAlive` 返回，没有 `actor.IceTrapTicks > 0` 检查；顶部无条件 `StateTimer--` 与 `BungeeAnimElapsed++`，随后仍执行 AtBottom→StealTarget、Grabbing 到点 LiftTarget、Rising `Altitude+=8`→`DieNoLoot`（`:186-205,218-259`）。`src/Actors/ActorSimulation.cs:280-295,303-317` 只递减 IceTrapTicks/ChilledTicks，冻结时仍遍历调用所有组件 Tick（Walker 自己在 `WalkerComponent.cs:149-152` 有 ice gate，但 BungeeComponent 没有）。

**复现**：5-1 等 Z_21 到 AT_BOTTOM/GRABBING；种/使用 ICE_SHROOM（或探针设 `IceTrapTicks=300` 后正常 Step）。源：静止 300 tick，解冻才继续，Grabbing 计时也停；项目：在 GRABBING 动画中冻结后仍约 63 tick 进 LIFT→RISING，再过约 75 tick 升到 600 消失，总共约 138 tick 内整只吊索在冰里完成偷/升空并 DieNoLoot。AT_BOTTOM 的 300 tick 倒计时也会在冻结中走完。

### MECH-R141-03（高）Z_21 没有 Bungee 碰撞矩形，Cabbage 命中体/瞄准点错误

**原版**：`Zombie.cpp:304-340` Bungee 初始化里 `:338` `mZombieRect = Rect(-20, 22, 110, 94)`（`mWidth` 仍是普通 120）。`Zombie::GetZombieRect` 把它 Offset(mX,mY+bodyY)；`ZombieTargetLeadX(50)`（`:3955-3958`）用该矩形中心。Cabbage 的 `FindCollisionTarget/Collide` 和 `Plant::Fire` 的 `aRangeX/aRangeY`（`Plant.cpp:4686-4690`）都依赖它。

**项目**：`src/Data/GameData/actors.json:13371-13453` 的 Z_21 对象没有任何 `melee`/bodyRect 字段（从 JSON 载入 `def.Melee == null`），`src/Actors/ZombieAttackRules.cs:12-33` 的 `ZombieBodySpan.From` 因 `Melee is null` 回落 `Default=(36,42)`；`BungeeComponent` 也没有设 `BodySpanLeftOverride/WidthOverride`。`src/Actors/BattleProjectiles.cs:709-722` 的 `OverlapsZombieLob`、`src/Actors/ShooterComponent.cs:429-446` 都用这个默认 span。于是源 Bungee 世界矩形 = `[zX-20,zX+90] × [zY+22,zY+116]`，项目 = `[zX+36,zX+78] × [zY,zY+115]`；Bungee 目标中心源 `zX+35`，项目 `zX+57`（差 22 px），Cabbage 对 Bungee 的 rangeY 也差 22 px（源 zTop=zY+22，项目 zTop=zY）。

**复现（harness 已实跑）**：Z_21 ActorInstance 在 X=400,Y=300,row2,Altitude=0；构造项目 `CABBAGE` 的 LobbedProjectile 在 X=340,Y+Z=330（40×40 rect `[340,380]×[330,370]`），用项目实际 `ZombieBodySpan.From(z)` 调 `OverlapsZombieLob` → **False**。源 Bungee 矩形 `[380,510]×[322,438]` 与 projectile 恰在 x=380、y330-370 命中 → **True**。即 Cabbage 穿过 Bungee 左侧 56 px 的一段完全不判命中；瞄准 Bungee 的发射也整体偏前 22 px。原版 5-1 的 Bungee 可在 AT_BOTTOM/GRABBING 被直接打（`CombatEligibility` 6/7 gate 这部分项目有做），所以这不是理论边角。

### MECH-R141-04（高）Bungee 火烧/爆燃死亡走错通用 charred 路径，留下无主吊起状态

**原版**：`Zombie.cpp:8668-8724` `ApplyBurn` 对 Bungee（BodyHealth 450 < 1800）：`:8692` 先 `BungeeDropPlant()`；在 GRABBING 它把 `GETTING_GRABBED_BY_BUNGEE` 复位为 `NOT_ON_BUNGEE`（`:7384-7402`）；在 Rising 保持吊起状态。随后 `:8712-8724` Bungee 与 Yeti/飞行等一起走 **PHASE_ZOMBIE_BURNED、counter=300、停动画、无 charred 尸** 分支；300 tick 后 `DieWithLoot`→`DieNoLoot`→`BungeeDie`（`:7441-7444,7405-7424`），GRABBING 的植物已复位；Rising 的植物最后被 `aPlant->Die()`。火烧路径不会在命中当刻按普通 charred `DieNoLoot` 清场。

**项目**：`src/Actors/ActorSimulation.cs:853-865` 的注释自己还写着“（and the unported Bungee/ Zombotany）”（`:853-854`），分支只给 `actor.HeadDropped || Definition.Yeti is not null` 走 `BeginBurnedPhase`；Z_21 两者皆否，落到 `:866 actor.ApplyBurn()`。`src/Actors/ActorInstance.cs:1133-1149` 的通用 ApplyBurn 直接 `AshDeathStarted=true, Health=0, Phase=Dead, RemoveRequested=true`；`ActorSimulation.cs:866-892` 随后按普通焦尸报告 AshDeath/Died。**全程没有调用 `BungeeComponent.CleanupOnDeath`**（仅在 `ActorSimulation.cs:725,1211,1234` 调用，火烧分支不到）。`ApplyBurnDiesImmediately` `:901-905` 也不含 Bungee phase。

**复现**：5-1 在 pot col0,row2 种 Cabbage，等 Z_21 选该格并处于 GRABBING（`OnBungeeState=1, BungeeCarrierHandle=carrier.Handle`）。Jalapeno 烧同一行（ICE_SHROOM/爆炸类打底同理，5-1 池可用 JALAPENO）：源立刻释放 pot/Cabbage 回 NotOnBungee，Bungee 进入300t燃烧；项目 Bungee 立即 AshDeath/RemoveRequested，但 `OnBungeeState` 与 `BungeeCarrierHandle` 不再有人清。该植物的 ActorSprite ApplyBungeePlantFollow 先隐藏影子，之后 `carrier is null` 只把 altitude 归零，不恢复；堆叠/目标查询又因 F01 仍把它当正常。若在 RISING 阶段烧则 Cabbage 无人复位，永久留 `OnBungeeState=2`/旧 carrier handle（之后是否碰巧被其他僵尸啃掉取决于 F01 的漏口，不能当作正常清理）。**新的 W5 Z_21 被纳入 roster 后，这个原本遗留的“unported Bungee”分支现在必须是 FAIL。**

**相关死亡时序差（同根因，未单列编号）**：`ActorSimulation.cs:723-726` 在任何普通 lethal hit 的 `died` 分支就调 `CleanupOnDeath`，而源的 `BungeeDie` 只由 `DieNoLoot`（`Zombie.cpp:7441-7444`）在移除时调用；普通弹杀死在 GRABBING/RISING 的 Bungee 时，源先播完整 dying 再释放/杀植物，项目在命中 tick 就释放/杀植物。应与 F04 一起收敛“何时释放、何时杀”的时序。

### MECH-R141-05（高，音频/RNG）Cabbage 的 FOLEY_THROW 与旋转随机顺序相反

**原版顺序**：`Plant.cpp:4543` `mApp->PlayFoley(FoleyType::FOLEY_THROW)`（共享 board RNG：pitch 与候选选择），然后 `:4679` `AddProjectile` → `Projectile::ProjectileInitialize` `Projectile.cpp:104-107` 的 `mRotation=-7*PI/25; mRotationSpeed=RandRangeFloat(-0.08,-0.02)`。即 **throw foley 的两段 RNG 先，旋转随机后**。

**项目顺序**：`src/Actors/ShooterComponent.cs:470` 先 `host.SpawnLobbedProjectileRequest(...)`，同步进 `src/Level/LevelRuntime.Host.cs:39-45`，其中 **`_rng.NextFloatRange(hi-lo)` 在 `:44` 已消耗旋转随机**；返回到 `src/Actors/ActorSimulation.cs:1481` 后，`:1490-1491` 才 `foreach CuesFor(projectile) host.PlayCue(cue)`。`src/Actors/LevelAudioBridge.cs` 中 `PlayCue` 在 `:360-364` 调 `PlayCueWithBoardRandom` 消耗 pitch/候选 RNG。Cabbage 数据 `actors.json:177-179 fireCues=["throw"]`，`LevelRuntime.Host.cs:91-96` 把 `throw` 映射为 `shoot`，`FoleyCueTable.cs:192` 该行 id=FOLEY_THROW、pitchRange10、候选 throw×3+throw2。因此**音效名字/素材并没有错，但固定 seed 下第一发就把 foley pitch 的那一抽与旋转的那一抽对调；随后所有板 RNG 消费者整体错位**。这条新 RNG draw 是 M1 的 Lobbed 项目引入，不能拿普通豌豆无 spawn RNG 来豁免。

**复现**：任意固定 seed 的 5-1，种 CABBAGE_PULT 等第一次射击；在 `Host.cs:44`（rotation）和 `PlayCueWithBoardRandom`（pitch）各记录一次 `_rng` 状态/抽值：项目先 rotation 后 pitch；源 `Plant.cpp:4543,4679` 对照必须反过来。当前 47 条探针只断言能发射/命中，未记录 CueLog 与 RNG 顺序，所以不报警。

### MECH-R141-06（中）Cabbage 瞄准用了 float 中心，而源和既有实现使用整数矩形中心

**原版**：`Zombie::ZombieTargetLeadX` `Zombie.cpp:3939-3958` 的 `aCurrentPosX = aZombieRect.mX + aZombieRect.mWidth/2`；`GetZombieRect` `:8305-8322` 的 mZombieRect/mWidth/mX 都是整数，`/2` 是整数除。项目已有正确先例：`src/Actors/SquashTargetRules.cs:53-65`、`src/Actors/World4SplitStar.cs:256-265` 都先 `(int)zombie.X + (int)body.Left + ((int)body.Width)/2`。

**项目**：`src/Actors/ShooterComponent.cs:429-446` 的 `ReleaseLobbedShot` 另写了 float 版：`centerX = target.X + body.Left + body.Width * 0.5f`（`:431`）且 `zTop=zombie.Y - zombie.Altitude + zombie.BodyTopOffset`（`:446`）。`target.X` 来自 `ActorSceneBridge.cs:1007` 的 `best.X`，是连续 float mPosX，不是源 GetZombieRect 的整数 mX。对 body[36,42]、`zombie.X=419.6` 的普通步行僵尸：源中心 `419+36+21=476`，项目 `419.6+36+21=476.6`；`rangeX=center-lead-x-30` 每发多 0.6 px，`velX=/120` 也随之偏，命中 tick/落点会平移（速度/受寒时还会影响 lead）。由于普通僵尸 mPosX 几乎总带小数，这是每发常态不是罕见情况。应对齐既有整数 helper，而不是新造 float 版。

### MECH-R141-07（中低，屋顶几何）sky-drop cargo 的初始 Y 用 dropped X 采样了错误坡面

**原版**：`Zombie::BungeeDropZombie` `Zombie.cpp:1153-1164` 先给 carrier `mPosX=GridToPixelX(col); mPosY=GetPosYBasedOnRow(mRow)`；然后给 dropped `mPosX=mPosX-15`，但下一句 `theDroppedZombie->mPosY=GetPosYBasedOnRow(theGridY)` 是 **carrier 这个 `this`** 的成员函数；其定义 `Zombie.cpp:8006-8020` 用 `mBoard->GetPosYBasedOnRow(mPosX+40,row)-30`，即用 carrier 的 X（col4 =360，样本=400，坡高10）。`GetPosYBasedOnRow` 在项目 `src/Core/BoardGeometry.cs:159-168` 是 `x<440: (440-x)*.25`。

**项目**：`src/Actors/BungeeComponent.cs:326-328` 先 `dropped.X=carrier.X-15`，再 `dropped.Y=host.GetZombieRowY(dropped.X,gridY)`；`ActorSceneBridge.cs:875-881`→`BoardGeometry.cs:186-187` 又加40，所以 dropped 样本=345+40=385，坡高 **13.75**。col4 时项目初始 Y 比源 **低3.75 px**（源10，项目13.75）。5-1 sky-drop 恰含 col4（R49 探针两 carrier 就是 col4/col5）；释放时源才开始每 tick 1px 追到 dropped 自身坡度13.75，项目一开始就在13.75。carrier-follow 视觉因 R50 以 `carrier.Y - State.Y` 抵消前段不显，但释放头几 tick 的 State.Y、瞄准区/子弹 hitY 不同。修复应把 carrier 的 X（或直接 carrier.Y）用于 dropped 的源公式，而不是 dropped.X。

## 3. 对照通过 / 没发现新问题的部分（限定在已读/已跑范围）

- **5-1 数据/门禁基线**：独立读 `src/Data/Levels/5-1.json` diff 与实跑自写探针一致：v3、`levelScene=true` 仅 5-1、roof 5行 playable0..4、chooser pool33（含CABBAGE_PULT不含FLOWER_POT、required6/capacity10）、allowed NORMAL/CONE/BUNGEE、10波 flag9、firstCountdown/replay1800、background5 offset-220、grazetheroof loopOffset3.999637188208617、reward FLOWER_POT、Dave1201、intro duration8380/PLAYERS_ROOF/capacity10。5-2..5-10 未开。
- **屋顶几何/预置盆**：抽查 `BoardGeometry.GetPosYBasedOnRow`/`GetZombiePosYBasedOnRow` 与 M0 源式一致；探针确认开局25个真实P_34、col0..4×row0..4、实际列坡 Y，bare roof 点 Cabbage 被拒、在预置盆上可种，盆被覆盖 animRate=0。FlowerPot 100t 无敌、揭除后重掷、静态/动态 draw offset 主路径和 harness 中 P33=-5/P34 flowerpot 数据未见额外可确定新FAIL；F01对其种植资格的破坏除外。
- **Cabbage 正常路径**：`BattleProjectiles.cs:682-707` AdvanceLobMotion 顺序 `VelZ+=acc; X/Y/Z; Rotation; slope; ShadowY+=slope` 与 `Projectile.cpp:524-531,749-776` 对照；`CollisionAllowedThisTick`（age>20 且 rising 或 Z<=-30 禁止）对 `:533-575`、`HitGround Z>80` 对 `:588-593`、`DamageFlagsOnHit=BypassShield` 对 `GetDamageFlags:403-414` 均对。R49探针确认 Z_07 shield1100不变/body270→230、弧线真实、150t命中；本席没有重测其影子数值，F03/F06已说明它的目标几何不等于全通过。
- **Bungee 基本时间线/音效名**：静态对照 `OnSpawn alt3000+NextBelow151`、`Diving -8`、`<1500 PlayFoley bungee_scream` strict、`<=40 return`、`<=0 land/释放`、`AtBottom300`、`Grabbing63`、`Rising+8→600 DieNoLoot` 与 `Zombie.cpp:304-340,1292-1399` 相符；`CombatEligibility` 只允许 AT_BOTTOM(6)/GRABBING(7)，`BungeeDropImmune` 免伤，普通被吊僵尸落地后 `StartWalkAfterBungeeDrop` 会重掷速度/走路。F02/F04/F03是这些 happy path 之外的缺口。
- **BungeeScream 音频资产/行**：`PvzpFoley.cpp:77` 与 `FoleyCueTable.cs:86-89,287-289` 相符（id44,pitch2.0,三候选）。实测 startup_slice 三个 ogg 长度32260/31757/27903，与 EN `work/pvz_research/asset-pipeline/en/sounds` SHA256完全相同；`grassstep.ogg`、`floop.ogg`、`throw.ogg/throw2.ogg` 也均存在且有对应 cue。未发现走错文件/漏拷；唯一音频阻断是 F05 的顺序。
- **roof sky-drop 主链**：`RoofSkyDropRules.cs:17-48` 与 `Board.cpp:4793-4858` 的 41/42→(2,3)、43..45→(3,5)、else(3,7)、x4..8×y0..4 weight10000选中后置1、200t由 final wave arm、逐次 type加权→cell加权→两个 AddZombie 的 row pick/Initialize→BungeeDropZombie 绑定 的顺序基本匹配。R49 probe实际观测sky=2、living carrier/drop、+200t、release。仅F07的cargo Y坡面样本新错；R49 probe未检cargo初始Y。
- **RoofCleaner owned**：`LevelRuntime.Mowers.cs:93-125,298-305`、`LevelScene.cs:1225-1228,1380+` 与 `Board.cpp:1616-1637`/`LawnMower.cpp:48-70` 相符；未购0台、购1后5台均为RoofCleaner reanim、启动/9帧推进/触发均被实际 probe 覆盖。R50自列“idle用live frame0非cache、未像素比/SQUISHED未单独验”仍是旧残余；本席不把视觉债务另报新机制FAIL。
- **继承未决边界**：Umbrella反射/HitOuchy、5-5 BungeeBlitz、绳索/BungeeTarget标记、预览altitude改40等仍是作者/范围自列，不属于本轮新FAIL，也不构成5-1全量通过；本报告仅以5-1 M1机制/音频为裁决。

## 4. 复现命令与证据索引

```powershell
# 真实窗口（本席实跑，-NoBuild）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag mech-r141-800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 300 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag mech-r141-1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 300 -NoBuild
# 聚焦测试（本席实跑，44/0）
dotnet test D:\all\项目\PVZGodotZP\tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo --filter FullyQualifiedName~World5M
# 外置只读 harness（本席构造，修改产物仅在 DSH工作区/work，不在仓库）
dotnet run --project D:\all\项目\DSH工作区\work\w5-review1-mech-harness\Harness.csproj --nologo -v q
```

外置 harness 实际 stdout（HEAD 6c47186 已编译 DLL）：
```text
HARNESS HEAD 6c47186 Z_21 X=400 Y=300 MeleeNull=True
Z_21 actual body span left=36 width=42; project Cabbage overlap at x340,y330 = False
Z_21 source body span left=-20 width=110 (Zombie.cpp:338); source Cabbage overlap at x340,y330 = true (380..510 vs 340..380; 322..438 vs 330..370)
P_34 pot IsPlant=True IsAlive=True baseline IsNotOnGround=False
P_34 pot OnBungeeState=2 -> PlantStackRules.IsNotOnGround=False (source Plant.cpp:2888 true)
P_34 pot OnBungeeState=0 control IsNotOnGround=False
P_33=P_33 FlowerPotHeightOffsetY=-5; P_34 flowerpot=True
```

原版路径均指 `work/pvz_research/_src/PvZ-Portable/src/Lawn/`（`Board.cpp`、`Plant.cpp`、`Projectile.cpp`、`Zombie.cpp`、`PvzpLib/PvzpFoley.cpp`、`PvzpLib/Reanimator.cpp`、`LawnMower.cpp`）；项目路径均相对仓库根。行号为本快照实测。

## 5. 退回修复清单（给制作方）

1. 在植物状态/快照契约中携带 `OnBungeeState`（至少 `RisingWithBungee`）；`PlantStackRules.IsNotOnGround` 对齐 `Plant.cpp:2888`；`HasFlowerPotAt` 对齐 `GetFlowerPotAt` 的 not-dead/not-squished/`!NotOnGround`；roof 种植从真实状态填 `UnderGrabbedByBungee/NormalGrabbedByBungee` 并按源过滤槽位。补：Bungee Grabbing 空盆点 Cabbage 拒绝、Rising 空盆允许重种新盆、被吊 Cabbage 不被旧僵尸继续啃的实窗/核心回归。
2. `BungeeComponent.Tick` 与相位时钟加 `IceTrapTicks>0` gate；补冻结 GRABBING/AT_BOTTOM 300t 的实窗或 Core 回归，确认解冻后才继续。
3. Z_21 数据补 Bungee 专用 `mZombieRect(-20,22,110,94)`（若统一 body span 仅 x，还需 Cabbage zTop=Y+22）；Cabbage 对 Bungee 左/右/中三段命中与瞄准实窗矩阵。
4. Bungee 纳入 `ApplyBurn` 的 burned-300 分支；在 burn/普通致死路径按源时序调用释放（`BungeeDropPlant` 仅 Grabbing 立即复位、Rising 由 BungeeDie 杀），火烧后不残留 OnBungeeState/carrier。补 Jalapeno on GRABBING/RISING。
5. Cabbage 发射把共享 RNG 的 `FOLEY_THROW` 放到 AddProjectile/rotation 随机之前；探针断言 CueLog顺序、RNG抽取顺序（并重录 golden/digest）。
6. 复用既有整数 `ZombieTargetLeadX` 公式替换 `ReleaseLobbedShot` float center；回归移动目标、受寒、不同 body widths，并断言 rangeX/命中 tick。
7. sky-drop cargo Y 按 carrier 的 X/当前 Y 对齐源 `Zombie::GetPosYBasedOnRow`；在 col4 屋顶断言 dropped 初始 Y 与源相差 0（当前3.75）。

修后至少全部三席重新验证，本席分项不因自写 R49 绿灯而放行。
