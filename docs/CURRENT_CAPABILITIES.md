# 当前能力表

> **本文件由生成器自动生成，请勿手工编辑。** 它是仓库文档中“现在做到哪里”的唯一入口，取代 README 与专题文档里的旧手工进度清单。
>
> 重新生成：`dotnet run --project tools/capabilities/CapabilityReport.csproj -- --write`
> 只校验不写文件：`dotnet run --project tools/capabilities/CapabilityReport.csproj -- --check`
>
> 机器可读快照：`docs/CURRENT_CAPABILITIES.json`。`CapabilityReportTests` 会在 `dotnet test` 时用当前数据和路由重新计算，逐字比对这两个产物。

## 口径与数据来源

- **关卡路由**：`GameDataLoader.LoadEmbedded()` 载入的 `src/Data/Levels/*.json`，逐关调用 `LevelSceneRoute.GetUnsupportedReason()`。判定必须同时满足：`schemaVersion >= v3`、handler 已实现（当前仅 `adventure`）、`capabilities.levelScene == true`、`LevelInterpreter` 可编译；没有关卡 ID 白名单，schema v3 本身不授予可玩资格。
- **角色**：`ActorCatalog.LoadEmbedded()` 读取 `actors.json` 的 `status`（`implemented` / `dataOnly`）；数据条目总数不是可玩角色数。
- **功能**：唯一手工登记表是 `src/Data/GameData/capabilities.json`，只登记功能状态/范围/证据，不登记关卡或角色数量（这些数字在此实时计算）。
- 状态口径：`implemented` = 当前源码有实现并登记了测试或探针证据（**不等于完整原版逐像素验收**）；`partial` = 只有部分；`pending` = 在范围内尚未完成；`outOfScope` = 按范围决定不做。未列入的子系统请看对应专题文档/测试，本表不是“全部已实现”的声明。

## 1. 关卡路由（实测）

- 总计 **50** 关；**可路由 30**，待迁移 20。
- 可路由：`1-1`–`3-10`（30 关）。
- 待迁移：`4-1`–`5-10`（20 关）。
- schema 分布：v2 × 19、v3 × 31。
- `capabilities.levelScene` 声明：true × 30、false × 1、缺省 × 19。
- 特别说明：`5-10` 是 v3 且带 `completion.finishesAdventure` 元数据，但未通过路由（原因见逐关表）；元数据不等于可执行。

### 分区路由概览

| 区域 | 地形 | 关卡数 | 可路由 | schema | `levelScene` 声明 | 未路由原因（计数） |
| --- | --- | ---: | ---: | --- | --- | --- |
| 1 | day | 10 | 10 | v3 × 10 | true × 10 | — |
| 2 | night | 10 | 10 | v3 × 10 | true × 10 | — |
| 3 | pool | 10 | 10 | v3 × 10 | true × 10 | — |
| 4 | fog | 10 | 0 | v2 × 10 | 缺省 × 10 | `schemaVersion 2 is legacy; LevelScene needs v3+` × 10 |
| 5 | roof | 10 | 0 | v2 × 9、v3 × 1 | false × 1、缺省 × 9 | `capabilities.levelScene is not enabled; level data is loadable but has no executable LevelScene capability` × 1<br>`schemaVersion 2 is legacy; LevelScene needs v3+` × 9 |

<details><summary>逐关路由明细（50 行，点击展开）</summary>

| # | 关卡 | 地形 | schema | handler | 特殊模式 | `levelScene` | 可路由 | 未路由原因 |
| ---: | --- | --- | ---: | --- | --- | --- | --- | --- |
| 1 | `1-1` | day | v3 | `adventure` | — | true | 是 | — |
| 2 | `1-2` | day | v3 | `adventure` | — | true | 是 | — |
| 3 | `1-3` | day | v3 | `adventure` | — | true | 是 | — |
| 4 | `1-4` | day | v3 | `adventure` | — | true | 是 | — |
| 5 | `1-5` | day | v3 | `adventure` | `wallnut_bowling + conveyor:weighted_pool` | true | 是 | — |
| 6 | `1-6` | day | v3 | `adventure` | — | true | 是 | — |
| 7 | `1-7` | day | v3 | `adventure` | — | true | 是 | — |
| 8 | `1-8` | day | v3 | `adventure` | — | true | 是 | — |
| 9 | `1-9` | day | v3 | `adventure` | — | true | 是 | — |
| 10 | `1-10` | day | v3 | `adventure` | `conveyor:weighted_pool` | true | 是 | — |
| 11 | `2-1` | night | v3 | `adventure` | — | true | 是 | — |
| 12 | `2-2` | night | v3 | `adventure` | — | true | 是 | — |
| 13 | `2-3` | night | v3 | `adventure` | — | true | 是 | — |
| 14 | `2-4` | night | v3 | `adventure` | — | true | 是 | — |
| 15 | `2-5` | night | v3 | `adventure` | `whack_a_zombie` | true | 是 | — |
| 16 | `2-6` | night | v3 | `adventure` | — | true | 是 | — |
| 17 | `2-7` | night | v3 | `adventure` | — | true | 是 | — |
| 18 | `2-8` | night | v3 | `adventure` | — | true | 是 | — |
| 19 | `2-9` | night | v3 | `adventure` | — | true | 是 | — |
| 20 | `2-10` | night | v3 | `adventure` | `conveyor:weighted_pool` | true | 是 | — |
| 21 | `3-1` | pool | v3 | `adventure` | — | true | 是 | — |
| 22 | `3-2` | pool | v3 | `adventure` | — | true | 是 | — |
| 23 | `3-3` | pool | v3 | `adventure` | — | true | 是 | — |
| 24 | `3-4` | pool | v3 | `adventure` | — | true | 是 | — |
| 25 | `3-5` | pool | v3 | `adventure` | `little_trouble + conveyor:weighted_pool` | true | 是 | — |
| 26 | `3-6` | pool | v3 | `adventure` | — | true | 是 | — |
| 27 | `3-7` | pool | v3 | `adventure` | — | true | 是 | — |
| 28 | `3-8` | pool | v3 | `adventure` | — | true | 是 | — |
| 29 | `3-9` | pool | v3 | `adventure` | — | true | 是 | — |
| 30 | `3-10` | pool | v3 | `adventure` | — | true | 是 | — |
| 31 | `4-1` | fog | v2 | `adventure` | — | — | 否 | `schemaVersion 2 is legacy; LevelScene needs v3+` |
| 32 | `4-2` | fog | v2 | `adventure` | — | — | 否 | `schemaVersion 2 is legacy; LevelScene needs v3+` |
| 33 | `4-3` | fog | v2 | `adventure` | — | — | 否 | `schemaVersion 2 is legacy; LevelScene needs v3+` |
| 34 | `4-4` | fog | v2 | `adventure` | — | — | 否 | `schemaVersion 2 is legacy; LevelScene needs v3+` |
| 35 | `4-5` | fog | v2 | `adventure` | — | — | 否 | `schemaVersion 2 is legacy; LevelScene needs v3+` |
| 36 | `4-6` | fog | v2 | `adventure` | — | — | 否 | `schemaVersion 2 is legacy; LevelScene needs v3+` |
| 37 | `4-7` | fog | v2 | `adventure` | — | — | 否 | `schemaVersion 2 is legacy; LevelScene needs v3+` |
| 38 | `4-8` | fog | v2 | `adventure` | — | — | 否 | `schemaVersion 2 is legacy; LevelScene needs v3+` |
| 39 | `4-9` | fog | v2 | `adventure` | — | — | 否 | `schemaVersion 2 is legacy; LevelScene needs v3+` |
| 40 | `4-10` | fog | v2 | `adventure` | — | — | 否 | `schemaVersion 2 is legacy; LevelScene needs v3+` |
| 41 | `5-1` | roof | v2 | `adventure` | — | — | 否 | `schemaVersion 2 is legacy; LevelScene needs v3+` |
| 42 | `5-2` | roof | v2 | `adventure` | — | — | 否 | `schemaVersion 2 is legacy; LevelScene needs v3+` |
| 43 | `5-3` | roof | v2 | `adventure` | — | — | 否 | `schemaVersion 2 is legacy; LevelScene needs v3+` |
| 44 | `5-4` | roof | v2 | `adventure` | — | — | 否 | `schemaVersion 2 is legacy; LevelScene needs v3+` |
| 45 | `5-5` | roof | v2 | `adventure` | — | — | 否 | `schemaVersion 2 is legacy; LevelScene needs v3+` |
| 46 | `5-6` | roof | v2 | `adventure` | — | — | 否 | `schemaVersion 2 is legacy; LevelScene needs v3+` |
| 47 | `5-7` | roof | v2 | `adventure` | — | — | 否 | `schemaVersion 2 is legacy; LevelScene needs v3+` |
| 48 | `5-8` | roof | v2 | `adventure` | — | — | 否 | `schemaVersion 2 is legacy; LevelScene needs v3+` |
| 49 | `5-9` | roof | v2 | `adventure` | — | — | 否 | `schemaVersion 2 is legacy; LevelScene needs v3+` |
| 50 | `5-10` | roof | v3 | `adventure` | — | false | 否 | `capabilities.levelScene is not enabled; level data is loadable but has no executable LevelScene capability` |

</details>

## 2. 角色（ActorCatalog.LoadEmbedded / actors.json）

| 类别 | 定义总数 | implemented | dataOnly |
| --- | ---: | ---: | ---: |
| 植物 | 49 | 24 | 25 |
| 僵尸 | 33 | 14 | 19 |

**植物 implemented（24）**：`P_01` PEASHOOTER、`P_02` SUNFLOWER、`P_03` CHERRY_BOMB、`P_04` WALL_NUT、`P_05` POTATO_MINE、`P_06` SNOW_PEA、`P_07` CHOMPER、`P_08` REPEATER、`P_09` PUFF_SHROOM、`P_10` SUN_SHROOM、`P_11` FUME_SHROOM、`P_12` GRAVE_BUSTER、`P_13` HYPNO_SHROOM、`P_14` SCAREDY_SHROOM、`P_15` ICE_SHROOM、`P_16` DOOM_SHROOM、`P_17` LILY_PAD、`P_18` SQUASH、`P_19` THREEPEATER、`P_20` TANGLE_KELP、`P_21` JALAPENO、`P_22` SPIKEWEED、`P_23` TORCHWOOD、`P_24` TALL_NUT

**僵尸 implemented（14）**：`Z_01` ZOMBIE、`Z_02` CONEHEAD_ZOMBIE、`Z_03` BUCKETHEAD_ZOMBIE、`Z_04` FLAG_ZOMBIE、`Z_05` POLE_VAULTING_ZOMBIE、`Z_06` NEWSPAPER_ZOMBIE、`Z_07` SCREEN_DOOR_ZOMBIE、`Z_08` FOOTBALL_ZOMBIE、`Z_09` DANCING_ZOMBIE、`Z_10` BACKUP_DANCER、`Z_12` SNORKEL_ZOMBIE、`Z_13` ZOMBONI、`Z_14` ZOMBIE_BOBSLED_TEAM、`Z_15` DOLPHIN_RIDER_ZOMBIE

**dataOnly（不是可玩）**：植物 25 个：`P_25`、`P_26`、`P_27`、`P_28`、`P_29`、`P_30`、`P_31`、`P_32`、`P_33`、`P_34`、`P_35`、`P_36`、`P_37`、`P_38`、`P_39`、`P_40`、`P_41`、`P_42`、`P_43`、`P_44`、`P_45`、`P_46`、`P_47`、`P_48`、`P_49`；僵尸 19 个：`Z_11`、`Z_16`、`Z_17`、`Z_18`、`Z_19`、`Z_20`、`Z_21`、`Z_22`、`Z_23`、`Z_24`、`Z_25`、`Z_26`、`Z_27`、`Z_28`、`Z_29`、`Z_30`、`Z_31`、`Z_32`、`Z_33`。

> `implemented` 是角色数据的实现状态，表示有数值/视觉/行为证据；不等于“已路由关卡的逐帧验收”，也不代表 `dataOnly` 可用。本表不推导每个已路由关卡实际出现哪些角色。

## 3. 功能与范围（登记表：`src/Data/GameData/capabilities.json`）

登记表当前共 28 项：implemented × 24、partial × 1、pending × 1、outOfScope × 2。

### 关卡流程

| 功能 | 状态 | 说明 | 证据（源码/数据 → 测试/探针） |
| --- | --- | --- | --- |
| **统一 LevelScene 路由**<br>`level_scene_router` | `implemented` | 只有 schema≥v3、已实现 handler（当前 adventure）、显式 capabilities.levelScene=true 且 LevelInterpreter 可编译的关卡才可路由；无关卡 ID 白名单。旧 BattleScene/旧 Simulation 已删除，不再回退。 | 源码/数据：[`src/Level/LevelSceneRoute.cs`](../src/Level/LevelSceneRoute.cs)<br>[`src/Level/LevelScene.cs`](../src/Level/LevelScene.cs)<br>[`src/Level/LevelRuntime.cs`](../src/Level/LevelRuntime.cs)<br>测试/探针：[`tests/PVZGodotZP.Core.Tests/LevelRoutingTests.cs`](../tests/PVZGodotZP.Core.Tests/LevelRoutingTests.cs)<br>[`tests/PVZGodotZP.Core.Tests/LevelV3Tests.cs`](../tests/PVZGodotZP.Core.Tests/LevelV3Tests.cs) |
| **选卡（SeedChooser）**<br>`seed_chooser` | `implemented` | 按档案解锁数与关卡能力决定自动选卡或等待选卡；数据驱动的选卡策略、布局（含空槽/重选）与 CN V2 tooltip 换行已有实现。 | 源码/数据：[`src/Data/SeedChooserPolicy.cs`](../src/Data/SeedChooserPolicy.cs)<br>[`src/Level/LevelScene.SeedChooser.cs`](../src/Level/LevelScene.SeedChooser.cs)<br>[`src/Core/SeedChooserLayout.cs`](../src/Core/SeedChooserLayout.cs)<br>测试/探针：[`tests/PVZGodotZP.Core.Tests/SeedChooserPolicyTests.cs`](../tests/PVZGodotZP.Core.Tests/SeedChooserPolicyTests.cs)<br>[`tests/PVZGodotZP.Core.Tests/SeedChooserLayoutTests.cs`](../tests/PVZGodotZP.Core.Tests/SeedChooserLayoutTests.cs)<br>[`tests/PVZGodotZP.Core.Tests/SeedPacketRuntimeTests.cs`](../tests/PVZGodotZP.Core.Tests/SeedPacketRuntimeTests.cs) |
| **种子卡绘制、价格与冷却**<br>`seed_packet_and_cooldowns` | `implemented` | 种子包/传送带卡的布局、价格、冷却灰度与可用性走数据驱动规则（冷却按 tick，成功种植后开始）；不表示每一关的卡片池都经过独立验收。 | 源码/数据：[`src/Core/SeedPacketLayout.cs`](../src/Core/SeedPacketLayout.cs)<br>[`src/Level/RuntimeSeedPacket.cs`](../src/Level/RuntimeSeedPacket.cs)<br>[`src/Level/LevelRuntime.cs`](../src/Level/LevelRuntime.cs)<br>测试/探针：[`tests/PVZGodotZP.Core.Tests/SeedPacketRuntimeTests.cs`](../tests/PVZGodotZP.Core.Tests/SeedPacketRuntimeTests.cs)<br>[`tests/PVZGodotZP.Core.Tests/CardIdentityR26Tests.cs`](../tests/PVZGodotZP.Core.Tests/CardIdentityR26Tests.cs) |
| **传送带供卡（冒险内模式）**<br>`conveyor_belt` | `implemented` | 关卡 JSON 的 conveyorMode/配置触发 ConveyorBeltRuntime；传送带 HUD、免费/无冷却卡、加权池与运行时接入存在。属于冒险关卡内规则，不是独立菜单模式。 | 源码/数据：[`src/Level/LevelRuntime.Modes.cs`](../src/Level/LevelRuntime.Modes.cs)<br>[`src/Core/ConveyorHudLayout.cs`](../src/Core/ConveyorHudLayout.cs)<br>[`src/Data/LevelInterpreter.cs`](../src/Data/LevelInterpreter.cs)<br>测试/探针：[`tests/PVZGodotZP.Core.Tests/ConveyorHudR40Tests.cs`](../tests/PVZGodotZP.Core.Tests/ConveyorHudR40Tests.cs)<br>[`tests/PVZGodotZP.Core.Tests/CardIdentityR26Tests.cs`](../tests/PVZGodotZP.Core.Tests/CardIdentityR26Tests.cs) |
| **铲子与解锁**<br>`shovel` | `implemented` | 铲子可用性由关卡能力/数据与档案解锁共同约束；ShovelPolicy 有规则测试，LevelScene/LevelRuntime 有选铲、悬停、使用和取消的运行时实现。 | 源码/数据：[`src/Data/ShovelPolicy.cs`](../src/Data/ShovelPolicy.cs)<br>[`src/Level/LevelRuntime.cs`](../src/Level/LevelRuntime.cs)<br>[`src/Level/LevelScene.cs`](../src/Level/LevelScene.cs)<br>测试/探针：[`tests/PVZGodotZP.Core.Tests/ShovelR40Tests.cs`](../tests/PVZGodotZP.Core.Tests/ShovelR40Tests.cs)<br>[`tests/PVZGodotZP.Core.Tests/RewardR24Tests.cs`](../tests/PVZGodotZP.Core.Tests/RewardR24Tests.cs) |
| **关卡结算、奖励与冒险解锁**<br>`award_and_adventure_completion` | `implemented` | 奖励/解锁/下一关由关卡数据与档案通用字段驱动；completion.finishesAdventure 是 v3 元数据，不自动赋予 LevelScene 执行资格。是否可执行以上方逐关实测为准，有结局元数据不等于可路由。 | 源码/数据：[`src/Level/LevelRuntime.cs`](../src/Level/LevelRuntime.cs)<br>[`src/Level/LevelScene.cs`](../src/Level/LevelScene.cs)<br>[`src/Data/Levels/5-10.json`](../src/Data/Levels/5-10.json)<br>测试/探针：[`tests/PVZGodotZP.Core.Tests/AdventureCompletionR41Tests.cs`](../tests/PVZGodotZP.Core.Tests/AdventureCompletionR41Tests.cs)<br>[`tests/PVZGodotZP.Core.Tests/RewardR24Tests.cs`](../tests/PVZGodotZP.Core.Tests/RewardR24Tests.cs)<br>[`tests/PVZGodotZP.Core.Tests/RewardNoteR52Tests.cs`](../tests/PVZGodotZP.Core.Tests/RewardNoteR52Tests.cs) |
| **多档案与关卡中途续玩**<br>`profile_slots_and_midlevel_resume` | `implemented` | UserProfileStore 管理多档案、槽位/解锁/金币与关卡中动作回放存档；LevelRuntime.Midlevel 记录种子+动作流+校验摘要。证据包含 Godot 探针与既有验收记录；不宣称跨版本存档兼容已经冻结。 | 源码/数据：[`src/UI/Menus/UserProfileStore.cs`](../src/UI/Menus/UserProfileStore.cs)<br>[`src/Level/LevelRuntime.Midlevel.cs`](../src/Level/LevelRuntime.Midlevel.cs)<br>[`src/Level/LevelScene.cs`](../src/Level/LevelScene.cs)<br>测试/探针：[`src/Dev/SaveR14Probe.cs`](../src/Dev/SaveR14Probe.cs)<br>[`src/Dev/WhackResumeR55Probe.cs`](../src/Dev/WhackResumeR55Probe.cs)<br>[`src/Dev/R69DaveResumeProbe.cs`](../src/Dev/R69DaveResumeProbe.cs) |

### 玩法模块

| 功能 | 状态 | 说明 | 证据（源码/数据 → 测试/探针） |
| --- | --- | --- | --- |
| **坚果保龄球（冒险内变体）**<br>`wallnut_bowling` | `implemented` | 由关卡数据 minigameMode/conveyorMode 选择 WallnutBowlingMode：滚动坚果、碰撞/伤害、音乐/Ready 差异与原版规则表有 Core 测试；仅冒险内变体，不是独立 Mini-Games 入口；启用关卡见上方逐关表的“特殊模式”列。 | 源码/数据：[`src/Level/LevelRuntime.Modes.cs`](../src/Level/LevelRuntime.Modes.cs)<br>[`src/Actors/BowlingRules.cs`](../src/Actors/BowlingRules.cs)<br>[`src/Data/Levels/1-5.json`](../src/Data/Levels/1-5.json)<br>测试/探针：[`tests/PVZGodotZP.Core.Tests/BowlingR40Tests.cs`](../tests/PVZGodotZP.Core.Tests/BowlingR40Tests.cs)<br>[`tests/PVZGodotZP.Core.Tests/BowlingOriginalR60Tests.cs`](../tests/PVZGodotZP.Core.Tests/BowlingOriginalR60Tests.cs) |
| **打僵尸（冒险内变体）**<br>`whack_a_zombie` | `implemented` | 由关卡数据 minigameMode 选择 WhackAZombieMode；墓碑位、波次出怪曲线、锤击/护甲、金币窗口与中断恢复由 LevelRuntime.Whack + WhackAZombieRules 实现；仅冒险内变体，不是独立 Mini-Games；启用关卡见上方逐关表的“特殊模式”列。 | 源码/数据：[`src/Level/LevelRuntime.Whack.cs`](../src/Level/LevelRuntime.Whack.cs)<br>[`src/Level/LevelRuntime.Modes.cs`](../src/Level/LevelRuntime.Modes.cs)<br>[`src/Actors/WhackAZombieRules.cs`](../src/Actors/WhackAZombieRules.cs)<br>[`src/Data/Levels/2-5.json`](../src/Data/Levels/2-5.json)<br>测试/探针：[`tests/PVZGodotZP.Core.Tests/WhackR54Tests.cs`](../tests/PVZGodotZP.Core.Tests/WhackR54Tests.cs)<br>[`tests/PVZGodotZP.Core.Tests/CoinRulesR66Tests.cs`](../tests/PVZGodotZP.Core.Tests/CoinRulesR66Tests.cs) |
| **小小麻烦（冒险内变体）**<br>`little_trouble` | `implemented` | 由关卡数据 minigameMode=little_trouble + littleTrouble/conveyor 块选择 LittleTroubleMode：3-5 无选卡/无天降，通用加权传送带（LILY_PAD 权重随总株数线性衰减），20 波 x4（冒险首通 gZombieWaves[24]=20）、旗波 9/19、非旗后固定 750；所有僵尸上板/预览 mScaleZombie=.5、body/helmet/shield 整数÷4；walk 动画速率÷scale 而世界速度不变；阴影/足球 pivot/池水线 clip/charred 按原版缩放；预览 capacity15、Rand(50)-25、tiny；掉落 1/4、groan pitch 40..50；奖励 JALAPENO。仅冒险内变体，不是独立 Mini-Games 入口。 | 源码/数据：[`src/Data/Levels/3-5.json`](../src/Data/Levels/3-5.json)<br>[`src/Level/LevelRuntime.Modes.cs`](../src/Level/LevelRuntime.Modes.cs)<br>[`src/Actors/ActorInstance.cs`](../src/Actors/ActorInstance.cs)<br>[`src/Actors/WalkerComponent.cs`](../src/Actors/WalkerComponent.cs)<br>[`src/Core/ConveyorWeightRules.cs`](../src/Core/ConveyorWeightRules.cs)<br>测试/探针：[`tests/PVZGodotZP.Core.Tests/LittleTroubleR132Tests.cs`](../tests/PVZGodotZP.Core.Tests/LittleTroubleR132Tests.cs)<br>[`src/Dev/R132LittleTroubleProbe.cs`](../src/Dev/R132LittleTroubleProbe.cs) |
| **金币掉落、拾取与钱包**<br>`coins` | `implemented` | 银/金/钻面值、掉落判定、钱包上下限/显示与商店费用相关纯规则有 Core 测试；LevelRuntime.Coins 中有掉落/飞币/钱包同步运行时。禅境花园等范围外内容没有因此变成已实现。 | 源码/数据：[`src/Core/CoinRules.cs`](../src/Core/CoinRules.cs)<br>[`src/Level/LevelRuntime.Coins.cs`](../src/Level/LevelRuntime.Coins.cs)<br>测试/探针：[`tests/PVZGodotZP.Core.Tests/CoinRulesR66Tests.cs`](../tests/PVZGodotZP.Core.Tests/CoinRulesR66Tests.cs)<br>[`tests/PVZGodotZP.Core.Tests/ZombieLootHooksR66Tests.cs`](../tests/PVZGodotZP.Core.Tests/ZombieLootHooksR66Tests.cs) |
| **夜间关卡内容（墓碑/夜间植物/夜间僵尸）**<br>`night_content` | `implemented` | 夜间关卡是否可路由由上方数据实测；墓碑生成/出土、夜生植物行为与夜间僵尸数据/组件有 Core 测试。具体关卡与角色覆盖以本表生成结果为准。 | 源码/数据：[`src/Level/LevelRuntime.Graves.cs`](../src/Level/LevelRuntime.Graves.cs)<br>[`src/Actors/NightPlantComponents.cs`](../src/Actors/NightPlantComponents.cs)<br>[`src/Actors/NightZombieComponents.cs`](../src/Actors/NightZombieComponents.cs)<br>测试/探针：[`tests/PVZGodotZP.Core.Tests/NightLevelR54Tests.cs`](../tests/PVZGodotZP.Core.Tests/NightLevelR54Tests.cs)<br>[`tests/PVZGodotZP.Core.Tests/NightPlantsAR54Tests.cs`](../tests/PVZGodotZP.Core.Tests/NightPlantsAR54Tests.cs)<br>[`tests/PVZGodotZP.Core.Tests/NightPlantsBR54Tests.cs`](../tests/PVZGodotZP.Core.Tests/NightPlantsBR54Tests.cs)<br>[`tests/PVZGodotZP.Core.Tests/NightZombiesR54Tests.cs`](../tests/PVZGodotZP.Core.Tests/NightZombiesR54Tests.cs) |
| **图鉴（数据、规则、入口/浮层）**<br>`almanac` | `implemented` | almanac.json 目录、AlmanacCatalog/AlmanacRules 的解锁/展示规则、AlmanacOverlay 与主菜单入口都有实现，Core 测试覆盖目录与显示数据；不宣称逐像素全量原版验收已完成。 | 源码/数据：[`src/Data/AlmanacCatalog.cs`](../src/Data/AlmanacCatalog.cs)<br>[`src/Core/AlmanacRules.cs`](../src/Core/AlmanacRules.cs)<br>[`src/UI/Menus/AlmanacOverlay.cs`](../src/UI/Menus/AlmanacOverlay.cs)<br>[`src/UI/Menus/SelectorMenuScreen.Almanac.cs`](../src/UI/Menus/SelectorMenuScreen.Almanac.cs)<br>[`src/Data/GameData/almanac.json`](../src/Data/GameData/almanac.json)<br>测试/探针：[`tests/PVZGodotZP.Core.Tests/AlmanacR67Tests.cs`](../tests/PVZGodotZP.Core.Tests/AlmanacR67Tests.cs)<br>[`tests/PVZGodotZP.Core.Tests/AlmanacR80DisplayTests.cs`](../tests/PVZGodotZP.Core.Tests/AlmanacR80DisplayTests.cs) |
| **商店（数据、规则、入口/浮层）**<br>`store` | `implemented` | store.json 目录/页面、StoreRules/StoreCatalog 的价格/解锁/库存规则、StoreScreenOverlay 与主菜单入口都有实现，Core 测试覆盖目录、门槛与购买状态；不宣称逐像素全量原版验收已完成。 | 源码/数据：[`src/Data/StoreCatalog.cs`](../src/Data/StoreCatalog.cs)<br>[`src/Core/StoreRules.cs`](../src/Core/StoreRules.cs)<br>[`src/UI/Menus/StoreScreenOverlay.cs`](../src/UI/Menus/StoreScreenOverlay.cs)<br>[`src/UI/Menus/SelectorMenuScreen.Store.cs`](../src/UI/Menus/SelectorMenuScreen.Store.cs)<br>[`src/Data/GameData/store.json`](../src/Data/GameData/store.json)<br>测试/探针：[`tests/PVZGodotZP.Core.Tests/StoreRulesR67Tests.cs`](../tests/PVZGodotZP.Core.Tests/StoreRulesR67Tests.cs) |
| **CN V2 中文内容与排版**<br>`cn_v2` | `implemented` | 中文图鉴描述、CN V2 字体（cn12/cn36 等）及排版/换行规则（图鉴、选卡 tooltip 等）按来源接入并有数据驱动测试；默认中文可切英文。不是全部 UI 的逐像素验收。 | 源码/数据：[`src/UI/Menus/AlmanacStrings.cs`](../src/UI/Menus/AlmanacStrings.cs)<br>[`src/Level/CnV2FontText.cs`](../src/Level/CnV2FontText.cs)<br>[`src/Core/SeedChooserLayout.cs`](../src/Core/SeedChooserLayout.cs)<br>[`src/Dev/R67AlmanacProbe.cs`](../src/Dev/R67AlmanacProbe.cs)<br>测试/探针：[`tests/PVZGodotZP.Core.Tests/AlmanacR80DisplayTests.cs`](../tests/PVZGodotZP.Core.Tests/AlmanacR80DisplayTests.cs)<br>[`tests/PVZGodotZP.Core.Tests/SeedChooserLayoutTests.cs`](../tests/PVZGodotZP.Core.Tests/SeedChooserLayoutTests.cs) |
| **16:9 宽屏模式**<br>`widescreen_16_9` | `implemented` | “16:9 屏幕”开关只位于“更多设置”常规页（从主菜单 Options 与暂停 Options 内原版石三切片“更多设置”按钮进入；主菜单不再有外置入口，Options 仍只有原4项）；默认 false，立即 ApplyDisplayMode 并持久化 video/widescreen16x9。关=4:3 keep 800x600；开=Expand 逻辑1066x600，原800内容根@133不缩放。r106 清掉全部非主菜单宽补丁素材：widescreen_16x9 仅留 main_menu 三张原生宽 Selector 图；MoreSettings 为普通不可拖页面，4:3 原版800 Challenge 1:1，16:9 用同一原版图水平9-slice(180 cap，外层标题/边框+内容面板横跨1066，无新宽图)；Almanac 主菜单+in-level 回原版800x600居中1:1+同原图柔化侧光(无宽底新图/无新UI)；Title/Award/关卡恢复 r104 原版800/1400+模糊延展/相机clamp。r104 宽舞台/贴边HUD、r105 断肢坐标修复保留。 | 源码/数据：[`project.godot`](../project.godot)<br>[`src/UI/WidescreenLayout.cs`](../src/UI/WidescreenLayout.cs)<br>[`src/UI/WidescreenBackdrop.cs`](../src/UI/WidescreenBackdrop.cs)<br>[`src/Level/LevelScene.Widescreen.cs`](../src/Level/LevelScene.Widescreen.cs)<br>[`src/UI/Menus/MenuSettings.cs`](../src/UI/Menus/MenuSettings.cs)<br>[`src/UI/Menus/OptionsOverlay.cs`](../src/UI/Menus/OptionsOverlay.cs)<br>测试/探针：[`src/Dev/R102WidescreenProbe.cs`](../src/Dev/R102WidescreenProbe.cs) |
| **高清贴图模式**<br>`hd_texture_pack` | `implemented` | 更多设置普通页第 2 行 HD Textures/高清模式（第 1 行 16:9 与原 Options 四项不动；默认关，video/hd_textures 持久化）。用户提供的原版替换式高清修复 PAK（PopCap PAK v0）由 tools/prepare_hd_texture_pack.py 只映射 1492 张贴图到 gitignored 的 assets_local/generated/hd_texture_pack（1492 PNG；不写 startup_slice/widescreen_16x9）；优先级 16:9 专属宽图 > locale > HD 镜像 > 原版。MenuAssets/LevelAssets/ReanimAssetLibrary/粒子/阴影/金币银行等按原相对路径取 HD；HD pak 贴图尺寸与原版相同，不改坐标/布局。主菜单 Back 即时重建；r108 修复发布包根路径（PVZ_HD_TEXTURE_ROOT/实际 startup_slice 的 sibling/res://assets_local/generated/hd_texture_pack/exe 旁 assets/hd_texture_pack 等候选，仅接受有效 manifest），关卡内切换即时原地重传同一批 Texture2D 并失效种子卡帧缓存（不重开、Tick/RNG 不前进，同关可来回切）。r115 起所有有 reanim 的种子卡包（含魅惑菇/大嘴花/土豆雷）在 HD 开/关都统一优先缓存 reanim 首帧 HighResolutionFrame（图鉴/其他卡包同源），旧 packet_plants.png 预烘焙 cel 仅作无 reanim 时最后兜底，选卡/战斗/奖励的几何与 HD 贴图映射不变。 | 源码/数据：[`src/UI/Menus/HdTexturePack.cs`](../src/UI/Menus/HdTexturePack.cs)<br>[`src/UI/Menus/MenuSettings.cs`](../src/UI/Menus/MenuSettings.cs)<br>[`src/UI/Menus/MenuAssets.cs`](../src/UI/Menus/MenuAssets.cs)<br>[`src/Presentation/Reanim/ReanimAssetLibrary.cs`](../src/Presentation/Reanim/ReanimAssetLibrary.cs)<br>[`src/UI/Menus/MoreSettingsPage.cs`](../src/UI/Menus/MoreSettingsPage.cs)<br>[`src/UI/Menus/SelectorMenuScreen.MoreSettings.cs`](../src/UI/Menus/SelectorMenuScreen.MoreSettings.cs)<br>[`src/Level/RuntimeSeedPacket.cs`](../src/Level/RuntimeSeedPacket.cs)<br>[`tools/prepare_hd_texture_pack.py`](../tools/prepare_hd_texture_pack.py)<br>[`docs/HD_TEXTURES.md`](HD_TEXTURES.md)<br>测试/探针：[`src/Dev/R107HdTexturesProbe.cs`](../src/Dev/R107HdTexturesProbe.cs)<br>[`src/Dev/R108HdFixProbe.cs`](../src/Dev/R108HdFixProbe.cs) |
| **战斗快捷键与时缓**<br>`hotkeys_and_slowmo` | `implemented` | 战斗中 1-9/0 选第1-10卡槽（同键再按取消，等价鼠标点卡包；暂停/模态忽略）、Q 铲子；默认 Tab 时缓切换（r113：TimeScale 0.3↔1.0，固定100Hz模拟约30 TPS、渲染FPS照旧；暂停挂起恢复1.0，回游戏复0.3，战斗结束/重开重置）。更多设置“快捷键”原版按钮材质子页可逐项重绑、冲突交换、清空/重置、Esc取消等待；12项热键与设置持久化（默认 Key1..Key9,Key0,Q,Tab）。 | 源码/数据：[`src/UI/Menus/MenuSettings.cs`](../src/UI/Menus/MenuSettings.cs)<br>[`src/UI/Menus/MoreSettingsPage.cs`](../src/UI/Menus/MoreSettingsPage.cs)<br>[`src/Level/LevelScene.SettingsR109.cs`](../src/Level/LevelScene.SettingsR109.cs)<br>[`src/Level/LevelRuntime.SettingsR109.cs`](../src/Level/LevelRuntime.SettingsR109.cs)<br>测试/探针：[`src/Dev/R109SettingsFeaturesProbe.cs`](../src/Dev/R109SettingsFeaturesProbe.cs) |
| **大阳光设置**<br>`big_sun_mode` | `implemented` | 更多设置 checkbox，默认关；开启后仅“生产”的阳光数值×2（天空、植物产出、阳光菇、whack sun burst），唯一例外阳光菇小太阳15→25。初始阳光和种子消耗均不变（r110澄清）；统一经 SunValueRules；持久化且不新增HUD。 | 源码/数据：[`src/Core/SunValueRules.cs`](../src/Core/SunValueRules.cs)<br>[`src/Level/LevelRuntime.SettingsR109.cs`](../src/Level/LevelRuntime.SettingsR109.cs)<br>[`src/Level/LevelScene.SettingsR109.cs`](../src/Level/LevelScene.SettingsR109.cs)<br>[`src/UI/Menus/MoreSettingsPage.cs`](../src/UI/Menus/MoreSettingsPage.cs)<br>[`src/UI/Menus/MenuSettings.cs`](../src/UI/Menus/MenuSettings.cs)<br>测试/探针：[`tests/PVZGodotZP.Core.Tests/SunValueRulesR109Tests.cs`](../tests/PVZGodotZP.Core.Tests/SunValueRulesR109Tests.cs)<br>[`src/Dev/R109SettingsFeaturesProbe.cs`](../src/Dev/R109SettingsFeaturesProbe.cs) |
| **自动收集阳光与金币**<br>`auto_collect` | `implemented` | 更多设置 checkbox，默认关；战斗中阳光和钱币一生成即进入原 Collected 飞行/到账状态（原 cue/动画/到账路径，无重复收取），不新增HUD；持久化。 | 源码/数据：[`src/Level/LevelRuntime.SettingsR109.cs`](../src/Level/LevelRuntime.SettingsR109.cs)<br>[`src/Level/LevelScene.SettingsR109.cs`](../src/Level/LevelScene.SettingsR109.cs)<br>[`src/UI/Menus/MoreSettingsPage.cs`](../src/UI/Menus/MoreSettingsPage.cs)<br>[`src/UI/Menus/MenuSettings.cs`](../src/UI/Menus/MenuSettings.cs)<br>测试/探针：[`src/Dev/R109SettingsFeaturesProbe.cs`](../src/Dev/R109SettingsFeaturesProbe.cs) |
| **同波僵尸错峰入场**<br>`wave_stagger_spawning` | `implemented` | 新关卡默认 waves.spawnStaggerTicks=20（数据可调，0=legacy整波同tick）：触发tick仍按原版顺序与RNG预生成整波全部请求/血量阈值，但首只立即上板，后续staged隐藏不Tick/不计数，按触发tick+序数×20逐只释放；下一波倒计时照常。旧快照无该字段保持legacy；runtime/存档字段升级且 golden 30保持。 | 源码/数据：[`src/Level/LevelRuntime.Waves.cs`](../src/Level/LevelRuntime.Waves.cs)<br>[`src/Level/LevelRuntime.cs`](../src/Level/LevelRuntime.cs)<br>[`src/Level/LevelRuntime.Update.cs`](../src/Level/LevelRuntime.Update.cs)<br>[`src/Core/Level/LevelMidlevelSnapshot.cs`](../src/Core/Level/LevelMidlevelSnapshot.cs)<br>[`src/Core/Level/LevelMidlevelCodec.cs`](../src/Core/Level/LevelMidlevelCodec.cs)<br>[`src/Data/LevelDefinition.cs`](../src/Data/LevelDefinition.cs)<br>[`src/Data/LevelInterpreter.cs`](../src/Data/LevelInterpreter.cs)<br>测试/探针：[`tests/PVZGodotZP.Core.Tests/WaveStaggerR109Tests.cs`](../tests/PVZGodotZP.Core.Tests/WaveStaggerR109Tests.cs)<br>[`src/Dev/R109WaveStaggerProbe.cs`](../src/Dev/R109WaveStaggerProbe.cs) |
| **帧率上限与实时FPS/TPS显示**<br>`fps_limit_and_stats_overlay` | `implemented` | 更多设置新增原石按钮“帧率与显示/FPS & Display”（位于r109快捷键按钮左侧，HotkeysButtonRect及既有布局不变；原版9slice背景、不可拖）。子页只有一个原石循环按钮，按钮文字显示当前值，点击按30→60→120→240→30循环；默认60，持久化video/max_fps，正常窗口启动即应用Engine.MaxFps；--headless/--fixed-fps/--max-fps不代管帧率，LevelScene/Intro10不再用硬编码60覆盖所选档。子页原版checkbox持久化video/show_perf_stats（默认关），开启后顶层CanvasLayer在所有场景/弹层真屏左下显示FPS:{n}/TPS:{n}（约250ms更新、1秒滑动窗）；菜单无模拟时采引擎物理tick，LevelScene按LevelRuntime.Advance真实执行的100Hz tick计TPS（正常≈100、Tab时缓≈30（r113，TimeScale 0.3）、暂停0、奖励≈100，不伪造）。CN用cn19、EN用原DwarvenTodcraft18GreenInset字形（内存去烘焙阴影）+1px黑描边，统一绿字无阴影；随ui语言切换，抵消canvas_items缩放贴可见屏幕左下，涵盖1280/1920/4:3。原版CN六套字库只有1543字符，均无捷/键/帧，无同风格完整原版字库，保留既有系统fallback，不引入外部字体。 | 源码/数据：[`src/Core/PerformancePreferences.cs`](../src/Core/PerformancePreferences.cs)<br>[`src/UI/PerformanceDisplay.cs`](../src/UI/PerformanceDisplay.cs)<br>[`src/UI/PerformanceStatsView.cs`](../src/UI/PerformanceStatsView.cs)<br>[`src/UI/PerformanceDisplay.tscn`](../src/UI/PerformanceDisplay.tscn)<br>[`src/UI/Menus/MoreSettingsPage.cs`](../src/UI/Menus/MoreSettingsPage.cs)<br>[`src/UI/Menus/MenuSettings.cs`](../src/UI/Menus/MenuSettings.cs)<br>[`src/Level/LevelRuntime.Advance.cs`](../src/Level/LevelRuntime.Advance.cs)<br>[`src/Level/LevelScene.cs`](../src/Level/LevelScene.cs)<br>[`src/Level/Intro10Scene.cs`](../src/Level/Intro10Scene.cs)<br>[`docs/PERFORMANCE_DISPLAY_R111.md`](PERFORMANCE_DISPLAY_R111.md)<br>测试/探针：[`tests/PVZGodotZP.Core.Tests/PerformancePreferencesR111Tests.cs`](../tests/PVZGodotZP.Core.Tests/PerformancePreferencesR111Tests.cs)<br>[`src/Dev/R111PerformanceDisplayProbe.cs`](../src/Dev/R111PerformanceDisplayProbe.cs) |
| **关卡体验优化 r113（时缓30TPS / 波次右入口淡入 / 戴夫宽屏左锚）**<br>`level_feel_r113` | `implemented` | ① Tab时缓常量 SlowModeTimeScale 0.1→0.3：固定100Hz模拟约30 TPS（正常约100），渲染FPS照旧；暂停挂起为1.0并冻结tick、恢复回0.3；关掉/重开/离开关卡重置1.0。② 仅16:9实际宽舞台（WsOffsetX>0）下，由 LevelRuntime.SpawnWave 波生成器从右侧入口生成的僵尸（含r109错峰staged在释放时起算）用30个100Hz sim tick从alpha0线性淡入到1（常速0.3s，时缓仍恰好30 tick≈1s）；纯呈现层，不改RNG/位置/出现tick/碰撞/命中/存档；头/护甲/旗帜companion/地表影子/冰与舞者sibling灯随整只淡入；4:3、预览、教程、whack、墓碑出土、召唤等其它生成无fade。③ 16:9下Dave头像/挂件层、所有对话气泡(含文字与点击提示)、Dave advice band文字与指针按战斗左HUD同一 O=max(0,(visibleX-800)/2) 左锚：统一 content x−O（4:3 O=0原坐标）；头像层从 root+O 移到逻辑屏幕x0，气泡回到逻辑285..565，advice文字回到原4:3屏幕中心区，指针命中已左锚的铲子/卡槽；居中模态（含Dave upsell对话框）保持原居中约定。 | 源码/数据：[`src/Actors/WaveSpawnFadeRules.cs`](../src/Actors/WaveSpawnFadeRules.cs)<br>[`src/Presentation/Actors/Actor.cs`](../src/Presentation/Actors/Actor.cs)<br>[`src/Presentation/Actors/ActorSprite.cs`](../src/Presentation/Actors/ActorSprite.cs)<br>[`src/Presentation/Actors/PlantZombieActors.cs`](../src/Presentation/Actors/PlantZombieActors.cs)<br>[`src/Presentation/Combat/GroundShadowLayer.cs`](../src/Presentation/Combat/GroundShadowLayer.cs)<br>[`src/Level/ActorSceneBridge.cs`](../src/Level/ActorSceneBridge.cs)<br>[`src/Level/ActorSceneContracts.cs`](../src/Level/ActorSceneContracts.cs)<br>[`src/Level/LevelRuntime.Waves.cs`](../src/Level/LevelRuntime.Waves.cs)<br>[`src/Level/LevelScene.Dave.cs`](../src/Level/LevelScene.Dave.cs)<br>[`src/Level/LevelScene.Widescreen.cs`](../src/Level/LevelScene.Widescreen.cs)<br>[`src/Level/LevelScene.SettingsR109.cs`](../src/Level/LevelScene.SettingsR109.cs)<br>[`docs/LEVEL_FEEL_R113.md`](LEVEL_FEEL_R113.md)<br>测试/探针：[`tests/PVZGodotZP.Core.Tests/WaveSpawnFadeRulesR113Tests.cs`](../tests/PVZGodotZP.Core.Tests/WaveSpawnFadeRulesR113Tests.cs)<br>[`src/Dev/R113LevelFeelProbe.cs`](../src/Dev/R113LevelFeelProbe.cs) |
| **爆炸屏幕抖动与爆炸闪屏（无障碍开关 r114）**<br>`explosion_accessibility_r114` | `implemented` | 更多设置→帧率与显示子页新增两个原版checkbox：屏幕抖动（默认开，video/screen_shake）与爆炸闪屏（默认开，video/explosion_flash），均持久化且即时生效、互相独立。屏幕抖动OFF时禁止一切屏幕抖动：新增的原版Board::ShakeBoard全画面偏移（仅当前已迁移的CherryBomb/DoomShroom/PotatoMine，原版(3,-4)/12tick/BOUNCE整数表；确定性哈希替代原版Rand(3)翻转，RNG/命中/伤害/存档/事件不变；Ice原版不震只闪）、既有HouseEntry reanim shake、既有Plant::Animate CherryBomb身体shake全部归零。爆炸闪屏OFF时不绘制Doom紫色(0.78,0.30,0.95→0.60,0.00,0.40,alpha1→0,50tick)与Ice蓝色(0.5,1.0,1.0,alpha0.5→0,30tick)真全屏闪屏（仅这两个原版PARTICLE_FULLSCREEN发射器；不再作为世界白quad绘制；颜色按用户指定紫/蓝，时长/淡出取原版粒子数据）。全画面层偏移含HUD/提示/光标/全屏fade，暂停/设置对话框不动；HD开/关与4:3/16:9一致。 | 源码/数据：[`src/Core/ScreenShakeRules.cs`](../src/Core/ScreenShakeRules.cs)<br>[`src/Core/ExplosionFlashRules.cs`](../src/Core/ExplosionFlashRules.cs)<br>[`src/Level/LevelRuntime.ScreenEffects.cs`](../src/Level/LevelRuntime.ScreenEffects.cs)<br>[`src/Level/LevelScene.cs`](../src/Level/LevelScene.cs)<br>[`src/Actors/NightPlantComponents.cs`](../src/Actors/NightPlantComponents.cs)<br>[`src/Actors/FuseExplosionComponent.cs`](../src/Actors/FuseExplosionComponent.cs)<br>[`src/Actors/ProximityMineComponent.cs`](../src/Actors/ProximityMineComponent.cs)<br>[`src/Actors/ParticleEffects.cs`](../src/Actors/ParticleEffects.cs)<br>[`src/UI/Menus/MenuSettings.cs`](../src/UI/Menus/MenuSettings.cs)<br>[`src/UI/Menus/MoreSettingsPage.cs`](../src/UI/Menus/MoreSettingsPage.cs)<br>[`src/Presentation/Actors/PlantZombieActors.cs`](../src/Presentation/Actors/PlantZombieActors.cs)<br>[`docs/EXPLOSION_ACCESSIBILITY_R114.md`](EXPLOSION_ACCESSIBILITY_R114.md)<br>测试/探针：[`tests/PVZGodotZP.Core.Tests/ExplosionAccessibilityR114Tests.cs`](../tests/PVZGodotZP.Core.Tests/ExplosionAccessibilityR114Tests.cs)<br>[`src/Dev/R114ExplosionAccessibilityProbe.cs`](../src/Dev/R114ExplosionAccessibilityProbe.cs) |

### 范围与边界

| 功能 | 状态 | 说明 | 证据（源码/数据 → 测试/探针） |
| --- | --- | --- | --- |
| **泳池 / 浓雾 / 屋顶与最终关**<br>`roof_pool_fog_content` | `pending` | 泳池/浓雾/屋顶关卡数据存在，但对应 LevelScene 运行时仍在迁移（哪些关可路由见上方逐关实测）；Boss 运行时尚未接入，最终关的结局元数据不自动赋予执行资格。 | 源码/数据：[`src/Data/Levels/3-1.json`](../src/Data/Levels/3-1.json)<br>[`src/Data/Levels/5-10.json`](../src/Data/Levels/5-10.json)<br>[`src/Data/GameData/actors.json`](../src/Data/GameData/actors.json)<br>[`src/Level/LevelSceneRoute.cs`](../src/Level/LevelSceneRoute.cs)<br>测试/探针：[`tests/PVZGodotZP.Core.Tests/LevelRoutingTests.cs`](../tests/PVZGodotZP.Core.Tests/LevelRoutingTests.cs) |
| **Mod API 与数据覆盖**<br>`mod_api` | `partial` | 当前只有数据/关卡文件覆盖与本地资源覆盖等有限入口（--level-file/--level-dir 等）；src/Modding 只有规划占位，没有公开 Mod API/脚本扩展。 | 源码/数据：[`src/Modding/README.md`](../src/Modding/README.md)<br>[`src/Data/LevelLoader.cs`](../src/Data/LevelLoader.cs)<br>[`README.md`](../README.md)<br>测试/探针：[`tests/PVZGodotZP.Core.Tests/GameDataTests.cs`](../tests/PVZGodotZP.Core.Tests/GameDataTests.cs)<br>[`tests/PVZGodotZP.Core.Tests/LevelRoutingTests.cs`](../tests/PVZGodotZP.Core.Tests/LevelRoutingTests.cs) |
| **独立迷你游戏 / 生存 / 解谜 / 禅境花园**<br>`independent_minigames_survival_puzzle_zen` | `outOfScope` | 按 README 与 DECISIONS D-004，独立迷你游戏、生存、解谜、禅境花园不在当前范围；主菜单里这些入口只是锁定/占位，不代表已实现玩法。注意：冒险内的坚果保龄球/打僵尸变体已单列。 | 源码/数据：[`README.md`](../README.md)<br>[`docs/DECISIONS.md`](DECISIONS.md)<br>测试/探针：— |
| **成就 / 统计页**<br>`achievements_and_stats` | `outOfScope` | 原版 1.0.0.1051 没有成就/统计页，按 DECISIONS D-021 不做，不是待实现功能。 | 源码/数据：[`README.md`](../README.md)<br>[`docs/DECISIONS.md`](DECISIONS.md)<br>测试/探针：— |

---

生成器不读系统时间或 git 状态；相同工作树总是得到相同字节。改了关卡 JSON、`actors.json`、`LevelSceneRoute` 或功能登记表之后，都要运行 `dotnet run --project tools/capabilities/CapabilityReport.csproj -- --write`；否则 `dotnet test` 的 `CapabilityReportTests` 会失败。
