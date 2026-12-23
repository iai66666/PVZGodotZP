# W4_SCOPE — 第四大关（浓雾）4-1..4-10 严格还原：范围、证据与缺口

> 第四大关范围/证据研究（w4-scope-auditor 只读整理，主代理验收）。未改任何项目代码；本轮只落盘本文件。§7 是尚未证的线索，不能当完成证据。
> 任务引用：tree=`tree-cfd2d76d909797a1`，task=`evidence-w4`。
> 证据优先级：原版可参考代码 > 植吧/外部 wiki（仅线索，须回源码）> 现有 legacy 数据（待验证，不是原版真值）。
> 后续核对：**先读 docs/WORLD4_EVIDENCE_RESOLUTION.md 的纠正**（Plantern 实际裁剪格数、Blover 视觉回填、4-5 seed bank 不可用、4-4 Taco/4-10 奖杯与Cabbage包、legacy w5/w6 intro等）。本文 §7 未证项按该报告为准；尚未被 [S]/[O] 证实的数值不能称原版 1.0.0.1051 已确认。
> 源码路径简写：`PvZ` = `D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`；`proj` = `D:/all/项目/PVZGodotZP`。行号基于当前这份 checkout。

## 0. 给 lead 的结论摘要（先读）

1. **路由门是硬的，且不是加个 `schemaVersion:3` 就行。** `proj/src/Level/LevelSceneRoute.cs:30-42` 要同时满足 `schemaVersion>=3`、handler 有运行时、`capabilities.levelScene==true`、`LevelInterpreter` 可编译。当前 4-1..4-10 全是 v2、没有 `capabilities/intro/lawn/background` 等 v3 字段，`CURRENT_CAPABILITIES.md:21,33-34,70-79` 实测「schemaVersion 2 is legacy」×10。没有 ID 白名单，不能只给 4-x 开洞。
2. **legacy 数据有实质性错误，不能满足“严格还原”。** 已确认：4-5/4-10 被写成普通 chooser+points（原版是 Vasebreaker / Stormy Night 传送带）；4-5 还被标成 fog 地形（原版是 NIGHT 背景、无雾）；4-10 的 chooser pool 整段是假的；4-3/4-6 的 Balloon/Digger 首次强制波次错位（legacy 第 6 波，原版第 7 波）；4-10 一周目被强塞 ZOMBIE_YETI（原版一周目不会出 Yeti）；4-10 的 `firstCountdown` 应为 200 不是 1800；4-4 通关后的 Taco 缺失；10 关 legacy 音乐全是 day 的 `mainmusic`。
3. **最低新增量**：8 个 dataOnly 植物必须变成可玩（SEA_SHROOM、PLANTERN、CACTUS、BLOVER、SPLIT_PEA、STARFRUIT、PUMPKIN、MAGNET_SHROOM），第 9 个 CABBAGE_PULT 只用于 4-10 通关奖励/解锁展示（原版 4-1..4-10 的任何池子都不给卷心菜）；4 个新僵尸 AI（JACK_IN_THE_BOX、BALLOON、DIGGER、POGO）+ 条件性的 ZOMBIE_YETI；外来系统：fog/能见度、Stormy Night（闪电+雨+传送带+×3 点数+无雾/无 BGM）、Vasebreaker（4-5 三阶段）。**BUNGEE_ZOMBIE 不在 4-1..4-10，是 5-1 才出现，别误纳入 W4 必须项。**
4. **最易翻车的冷门点**：Blover 只吹 `PHASE_BALLOON_FLYING` 的气球（不改 Digger/Pogo/Bungee），但也负责吹雾（4000 ticks）；Cactus 是「高空态只打飞行/低姿态只打地面」两套 flags；Spikeweed/普通射手打不到飞行的气球；Split Pea 的后击、Starfruit 向左星、所有 lobbed 弹都绕过护盾；用 Torchwood 能把后击也转成火球（同时失去绕盾改走溅射）；Magnet-shroom 能吸 Pogo 杆、Jack 盒、Football 头盔、矿工**镐**、梯子/门/桶；4-5 的 pot 内容不受 `allowedZombies` 限制；4-10 不是雾天、无雾层、无 BGM、Yeti 仅通关后重玩才有可能。
5. **最短正确顺序**（详见 §6）：先把真值/迁移字段与 v3 契约冻住 → 通用 fog+Plantern（含 pool 行/夜规则）→ Sea-shroom → Jack（4-1/4-2）→ Cactus/Balloon/Blover（4-3/4-4）→ Split Pea/Starfruit/Digger（4-6）→ Pumpkin/Pogo（4-8）→ Magnet、4-5 Vasebreaker、4-10 Stormy Night → Taco/note/Intro/music/Yeti 等收尾。**任何一关在它需要的植物/僵尸/系统没全绿前都不要把 `levelScene` 打开。**

## 1. 证据口径与核对限制

- 原版代码是 `PvZ-Portable`（C++ 反编译/可移植实现），行号见每节。它可能有 `PVZP_DO_FIX_BUGS` 条件分支；本报告引用的块不是那些分支，但仍建议在真机/GOTY 视频抽帧时二次确认。
- **`tieba_track_reading.txt` 是「轨道读本」无尽生存理论，不是冒险攻略。** 关键词计数：浓雾/迷雾/提灯/路灯/三叶草/仙人掌/杨桃/南瓜/卷心菜/海蘑菇/蹦极/暴风雨/闪电/花瓶/传送带 = 0；矿工 17、小丑 10、磁铁 1、气球 1、冰车 6、海豚 6。可用的只有 4 条边角线索，见 §5.1；不能拿这篇补第四大关的机制空白。
- 用 `web_search` 做了关键词线索（strategywiki / 百度百科 / wiki.gg / 9game 等）。**外部 wiki 只用作索引，结论一律回原版源码**。已发现 wiki 的概括与源码有出入（例：百度百科说路灯花「7×5 矩形/57格」，源码实际清雾形状不是完整 35 格；三叶草有「30 秒」说法，源码是 `mFogBlownCountDown=4000`），参见 §5.2。
- 未读数：本轮没有逐行读全部 `Zombie.cpp/Plant.cpp`，只读了与 W4 直接相关的 switch/update 块；没有做真机录像对照、没有跑项目测试、没有验证美术素材完整性。未证项集中列在 §7。

## 2. 原版逐关配置（4-1..4-10）

### 2.0 原版取值锚点（先看这几个函数，后面行号不再重复解释）

- 波数：`Lawn/Challenge.h:263-269` 的 `gZombieWaves[NUM_LEVELS]`。数组 0 基，`mLevel-1` 索引；**4-1..4-10 = index 30..39 = `10,20,10,20,20,10,20,10,20,20`**。
- 该关允许的僵尸：`Lawn/Challenge.h:271-489` 的 `gZombieAllowedLevels`；运行时 `Board::CanZombieSpawnOnLevel`（`Board.cpp:2364-2379`）还会检查起始关/权重。下表已经把矩阵的 4-x 列解析出来（`FLAG_ZOMBIE` 不写进任何 allowed 列表，它由旗波逻辑单独加入，见下）。
- 首波倒计时：`Board.cpp:78-80`（1800/2500/600），`InitZombieWaves`（`Board.cpp:1211-1248`）统一给 1800；特例在 `Challenge::StartLevel` 之后覆盖（4-10 → 200；见 §4.2）。legacy 的 `waves.firstCountdown` 4-1..4-9 都是 1800，4-10 是 1800 但原版应为 200。
- 旗波：`Board::GetNumWavesPerFlag` / `IsFlagWave`（`Board.cpp:549-561`）：首轮冒险 10 波/旗（<10 波时例外，4-x 没有 <10）；所以 10 波 → index 9（1-based 第 10 波）；20 波 → index 9,19（第 10、20 波）。
- 生成骨架（`Board::PickZombieWaves`，`Board.cpp:600-797`）：普通关点数 `aWave/3+1`；旗波先加 `plainNormals=min(points,8)` 只普通+FLAG，再把点数×2.5（整数化），再按 1/2.5 的关卡倍率。**首轮（first-time adventure）没有额外 3/4 补波；重玩才 `mNumWaves<10?20:mNumWaves+10`（`Board.cpp:612-615`）——不要把这个加波逻辑套到 4-x 一周目。** 4-10 首轮 20 波（不是 30；30 波是挑战模式分支 `Board.cpp:632-635`）。
- 新僵尸强制登场：`Board::GetIntroducedZombieType`（`Board.cpp:2381-2397`）按 `mStartingLevel==mLevel` 找（Yeti 还需 `CanSpawnYetis()`）；`PickZombieWaves`（`Board.cpp:717-744`）的实现是：**Balloon/Digger 在 `aWave+1==7` 与最后一波强制；其他普通 intro 在 `aWave==mNumWaves/2` 与最后一波强制；Yeti 只在 `aWave==mNumWaves/2` 且没看过时强制**。4-1/4-8 的「中段」恰是 index 5；4-3/4-6 必须在 index 6（第 7 波），不是 index 5。
- 最后一波补全：`PutInMissingZombies`（`Board.cpp:589-598`）把该关 allowed 里还没出现过的僵尸各补 1；**显式跳过 YETI**。此后才用剩余点数随机花（`PickZombieType`，`Board.cpp:2427-2512`），受 `mFirstAllowedWave`、点数值和权重限制（JACK=3、BALLOON=2、DIGGER=4、POGO=4，见 `Zombie.cpp:99-102`；首次可出波 JACK=10、BALLOON=10、DIGGER=10、POGO=10）。
- 奖励不是「下一关的」：`LawnApp::UpdatePlayerProfileForFinishingLevel` 先 `SetLevel(mLevel+1)`（`LawnApp.cpp:1318-1321`），再 `CheckForGameEnd` → `ShowAwardScreen`（`LawnApp.cpp:1409-1433`）。`AwardScreen` 用 `mPlayerInfo->GetLevel()` 分支：35 = Taco（`AwardScreen.cpp:379-383`）、40 = note4（`384-390`）、其余 `DrawAwardSeed(GetLevel()-1)`（`274,410`）；`GetAwardSeedForLevel`（`LawnApp.cpp:2242-2261`）+ `SeedType` 枚举（`ConstEnums.h:1036-1091`）得到下表。**所以 legacy 的 4-5 Split Pea、4-9 note4、4-10 Cabbage-pult 语义是对的（不是错位）；错的是 4-4 应有 Taco。**
- 音乐：`Music::StartGameMusic`（`Lawn/System/Music.cpp:570-601`）。4-1..4-9（非 4-5）走 `StageIsNight() && StageHasPool()` → `MUSIC_TUNE_FOG_RIGORMORMIST`；4-5 的 `IsScaryPotterLevel` 分支更早 → `MUSIC_TUNE_PUZZLE_CEREBRAWL`；4-10 `IsStormyNightLevel` → `StopAllMusic()`（无 BGM）。**legacy 4-x 的 `mainmusic` 全部要改。**

### 2.1 逐关总表（首轮冒险）

| 关 | mLevel | 波数 | 旗波 index | 点数倍率 | 强制登场 / 首现 | 本关 allowed（不含 FLAG） | 通关 AwardScreen |
| --- | ---: | ---: | --- | ---: | --- | --- | --- |
| 4-1 | 31 | 10 | 9 | ×1 | JACK 首现，强制 at index 5 & 9（legacy 对） | NORMAL, CONE, JACK | seed **PLANTERN**（#25） |
| 4-2 | 32 | 20 | 9,19 | ×1 | 无 intro；FOOTBALL 只在这关的 4-x allowed（早已 implemented） | NORMAL, CONE, FOOTBALL, JACK | seed **CACTUS**（#26） |
| 4-3 | 33 | 10 | 9 | ×1 | **BALLOON 首现，强制 index 6 & 9**（legacy 写成 5 & 9，错） | NORMAL, CONE, BALLOON | seed **BLOVER**（#27） |
| 4-4 | 34 | 20 | 9,19 | ×1 | 无 intro；DOLPHIN_RIDER 只在这关 allowed（已 implemented；池路限制） | NORMAL, CONE, DOLPHIN_RIDER, BALLOON | **TACO**（aLevel==35；legacy 缺） |
| 4-5 | 35 | —（Vasebreaker，无 waves） | — | — | **Scary Potter，3 个 stage**（见 §4.3）；不含普通波次 | 原版 allowed 表为 NORMAL, CONE，但 pot 内容另有 BUCKET/FOOTBALL/DANCER/JACK | seed **SPLIT_PEA**（#28） |
| 4-6 | 36 | 10 | 9 | ×1 | **DIGGER 首现，强制 index 6 & 9**（legacy 写成 5 & 9，错） | NORMAL, CONE, DIGGER | seed **STARFRUIT**（#29） |
| 4-7 | 37 | 20 | 9,19 | ×1 | 无 intro | NORMAL, CONE, BUCKET, JACK, DIGGER | seed **PUMPKIN**（#30） |
| 4-8 | 38 | 10 | 9 | ×1 | **POGO 首现，强制 index 5 & 9**（legacy 对） | NORMAL, CONE, POGO | seed **MAGNET_SHROOM**（#31） |
| 4-9 | 39 | 20 | 9,19 | ×1 | 无 intro | NORMAL, CONE, BUCKET, BALLOON, POGO | **note4**（aLevel==40；无 seed） |
| 4-10 | 40 | 20 | 9,19 | **×3** | **首轮无 intro/无 Yeti**；通关后重玩 `CanSpawnYetis()` 才在 index 10 强制 Yeti（不补最终波） | NORMAL, CONE, BUCKET, JACK, BALLOON, DIGGER, POGO | seed **CABBAGE_PULT**（#32） |

注：4-5 的 `mLevel35` 在 `Board.cpp:1628-1635` 有单独分支：虽为 Scary Potter，但 **6 行都分配 mower**；同时 4-5 的背景在 `Board.cpp:888-891` 被选成 `BACKGROUND_2_NIGHT`（不是 FOG），所以 `StageHasFog()==false`。4-10 背景仍是 BACKGROUND_4_FOG（`Board.cpp:892-895`），但 `StageHasFog()==false`（`Board.cpp:8760-8763`）。

### 2.2 各关种子池与「新可用」/迁移注意

种子池以 legacy 的 chooser 列表为准核对过：4-1..4-9 的池子与解锁顺序一致（4-1：25 张＝0..23 + SEA_SHROOM；4-2 加 PLANTERN；4-3 加 CACTUS；4-4 加 BLOVER；4-5 同 4-4；4-6 加 SPLIT_PEA；4-7 加 STARFRUIT；4-8 加 PUMPKIN；4-9 加 MAGNET_SHROOM）。**4-10 的 32 张 chooser 池是 legacy 推断，不是原版；原版是 8 种传送带池（见 §4.2），不包含 Peashooter/Sunflower/Plantern/Cabbage-pult 等。**

| 关 | 本关新可用（池相对上一关新增；不是通关奖励） | 本关的新元素 | legacy 迁移必须修正的点 |
| --- | --- | --- | --- |
| 4-1 | **SEA_SHROOM**（3-10 奖励） | 雾系统首次入场；Plantern 作为通关奖励；JACK 首现 | 补 v3 `capabilities/intro/lawn/background`；music 改 fog 曲；`terrain` 要带出 pool rows 2/3 的运行时（legacy 只有 `{kind:fog,rows:6}`）；`allowedZombies` 保留。 |
| 4-2 | +PLANTERN | CACTUS 奖励；FOOTBALL 首次 used in W4（existing） | 补 intro；保留 20 波。 |
| 4-3 | +CACTUS | BALLOON 首现；BLOVER 奖励 | **intro 波 index 5→6**；其余 10 波。 |
| 4-4 | +BLOVER | DOLPHIN_RIDER（existing）；Taco 奖励 | **`reward` 从 null 补成 taco**；v3 RewardKinds 目前没有 taco（`LevelDefinition.cs:1512-1513`）。 |
| 4-5 | 无普通池 | **Vasebreaker 三阶段**；SPLIT_PEA 奖励 | **不要迁移成 fog+chooser+points**；原版是 night 背景的 Scary Potter，单独的数据块/模式；`allowedZombies` 不是 pot 内容。 |
| 4-6 | +SPLIT_PEA | DIGGER 首现；STARFRUIT 奖励 | **intro 波 index 5→6**。 |
| 4-7 | +STARFRUIT | PUMPKIN 奖励；BUCKET/JACK/DIGGER 同场 | 4-7 起雾左界为 4（4-2..4-6 是 5）。 |
| 4-8 | +PUMPKIN | POGO 首现；MAGNET_SHROOM 奖励 | 保留 intro index 5；注意 POGO 的 tall-nut/magnet 交互。 |
| 4-9 | +MAGNET_SHROOM | note4 奖励；BUCKET+BALLOON+POGO 混波 | 补 note4 的 reward 元数据已是 legacy 可行的字段（沿用 v3 3-9 note 样式）。 |
| 4-10 | 传送带 8 种（不是新卡） | **Stormy Night**：×3 点数、20 波、传送带、闪电、雨、无雾、无 BGM | **换掉整个 seedBank/waves/terrain 解释**；`firstCountdown` 200；去掉 Yeti（首轮）；`allowedZombies` 保留 7 种；`music` 无 BGM；`intro` 等补 v3。 |

**legacy 4-x 另一个共同缺口**：顶层完全没有 `intro`（只有 wave 内的 `introZombie` 字段，别混淆）；也没有 `lawn / background / poolRise / readySetPlant / isMinigame / minigameMode / conveyorMode / conveyor`。这些是 v3 关卡可路由/可显示的正常字段（对照 `proj/src/Data/Levels/3-10.json` 与 `LevelDefinition.cs`）。补 v3 不是只改版本号。

## 3. 必须新增/变成可玩的角色

来源：`proj/src/Data/GameData/actors.json`（49 plants, 33 zombies）；status 全是 `dataOnly`（本次 W4 用到的植物 24..32、僵尸 15..20 都如此，除 20 BUNGEE 不用）。原版枚举：`PvZ/ConstEnums.h:1036-1115`（SeedType），ZombieType 见同文件；原版定义名/数值/起始关：`Plant.cpp:74-82`、`Zombie.cpp:99-104`。

### 3.1 植物（W4 直接使用 8 个 + 通关展示 1 个）

| 植物 / enum index / actorId | 原版定义（cost/recharge/launch 等） | 首次可用 / 首次奖励 | 必须实现的核心（源码锚点） |
| --- | --- | --- | --- |
| **SEA_SHROOM** #24 P_25 | cost 0, recharge 3000, subclass SHOOTER, launchRate 150；HP 300；aquatic + nocturnal（`Plant.cpp:74,5081-5118`） | 3-10 奖励；**4-1 起可用至 4-10**（10 关所有池都含它） | 只能种池内（`IsAquatic`；`Core/AquaticPlantingRules.cs` 已有参考）；发射 PUFF 弹 dmg20（`Projectile.cpp:44`）；攻击矩形 `mX+60,w230`（`Plant.cpp:5182`）；水中外观/水线 hidden track；蘑菇在 fog 不睡（`StageIsNight`）。**当前 actors.json dataOnly，只有 health 组件；3-10 仅做了奖励展示**（`Dev/R116World3R120Probe*.cs`）。 |
| **PLANTERN** #25 P_26 | cost 25, recharge 3000, subclass NORMAL；HP 300；placement particle + `SOUND_PLANTERN`（`Plant.cpp:75,413-426`） | 4-1 奖励；**4-2..4-9 池内可用；不在 4-10 传送带池** | 清雾（不是普通攻击）；`UpdateFog` 以 `ClearFogAroundPlant(thePlant,4)` 重算；初始 `mStateCountdown=50`；无 sleep（非 nocturnal）。**当前仅 almanac 数据，无运行时**。 |
| **CACTUS** #26 P_27 | cost 125, recharge 750, SHOOTER, launch 150；HP 300 | 4-2 奖励；**4-3..4-9 + 4-10 传送带** | 两姿态：低态 `WEAPON_SECONDARY` 只打 GROUND（flags=1），高态 `WEAPON_PRIMARY` 只打 FLYING（flags=2）（`GetDamageRangeFlags` `Plant.cpp:605-610`）；见飞行目标先 rise→high（`UpdateCactus` 1708-1750）；`FindTargetAndFire` 中高态动画 23 ticks（743-775）；SPIKE 弹 dmg20（`Projectile.cpp:48`）；吐刺会打气球。**无 Cactus 项目代码（grep 0）**。 |
| **BLOVER** #27 P_28 | cost 100, recharge 750, NORMAL；HP 300；种下 50 tick 后 DoSpecial | 4-3 奖励；**4-4..4-9 + 4-10 传送带** | `DoSpecial`→`BlowAwayFliers`（`Plant.cpp:4259-4277,4300-4307`）：只把 `PHASE_BALLOON_FLYING` 的僵尸置 `mBlowingAway=true`，**不改血、不造成伤害**；全场 `SOUND_BLOVER`；`mFogBlownCountDown=4000` 吹雾。吹走后的走位逻辑在 `Zombie.cpp` `mBlowingAway` 处理；**不管 Digger/Pogo/Bungee**。动画 `anim_blow`，`anim_idle` in-play 等见 `Plant.cpp:202-219`。**项目无 Blover**。 |
| **SPLIT_PEA** #28 P_29 | cost 125, recharge 750, SHOOTER, launch 150；HP 300；两套 head reanim（`anim_head_idle` + `anim_splitpea_idle`，`Plant.cpp:240-260`） | 4-5 奖励；**4-6..4-9 + 4-10 传送带** | 每轮 `UpdateShooter`（946-998）`FindTargetAndFire(PRIMARY)` + `FindTargetAndFire(SECONDARY)`；secondary 用独立后脑动画和 `mShootingCounter=26`（743-751）；又会在 `mLaunchCounter==25` 时再找一次后向目标（993-996）。前击原点 `mX+aOffsetX+24`，后击 `mX+aOffsetX-64`（`Fire` 4610-4624）；后击弹 `MOTION_BACKWARDS`（4744-4747），速度 -3.33（`Projectile.cpp:644-647`）。`GetDamageFlags`：backwards → `DAMAGE_BYPASSES_SHIELD`（`Projectile.cpp:411-414`）；**前击默认不绕盾**。**项目只有注释提到 secondary，不是支持**。 |
| **STARFRUIT** #29 P_30 | cost 125, recharge 750, SHOOTER, launch 150；HP 300 | 4-6 奖励；**4-7..4-9 + 4-10 传送带** | 5 发 STAR（dmg20）方向：左/上/下/+30°/-30°（`Plant.cpp:922-944`）；特别的目标判定 `FindStarFruitTarget`（859-911）：同行更左目标、斜向角度窗口、不同 row 的 Digger 宽度+10 等；左移星（mVelX<0）绕过护盾（`Projectile.cpp:415-418`）；对 Digger 前 25 tick 的右向星跳过；星飞出上下界/`mShadowY-mPosY>90` 处理（`Projectile.cpp:295-304`）。**项目无 Starfruit**。 |
| **PUMPKIN** #30 P_31 | cost 125, recharge 3000, NORMAL；HP 4000；width=120；`PLANT_ORDER_PUMPKIN` 渲染排序（`Plant.cpp:80,401-409,517-520`） | 4-7 奖励；**4-8..4-9 + 4-10 传送带** | 壳有独立 4000 HP，可叠在已有植物上；被吃时僵尸先啃壳/壳死后内部才可被吃（`Board::FindPlantTarget`/`GetTopPlantAt` 等要按原版叠放规则）；`Plant::GetPlantRect` 对 pumpkin 用 `mX,w-20`（`Plant.cpp:5145-5147`）；伤害传递、可被 digger? (pumpkin 不能保护? 需逐项验证)；`Pumpkin_back` 渲染组。**项目只在 WalkerComponent 注释提到，没有叠壳规则**。 |
| **MAGNET_SHROOM** #31 P_32 | cost 100, recharge 750, NORMAL；HP 300；nocturnal；`mLaunchRate=0`；`mMagnetItems[5]` | 4-8 奖励；**4-9 + 4-10 传送带** | `UpdateMagnetShroom`（2008-2159）与 `MagnetShroomAttactItem`（1858-1970）见 §5 冷门；目标半径 270（eating 320），行差 ±2、只挑有铁；吸：桶(Helm PAIL)、橄榄球头盔、纱门 shield、梯子 shield **及已放梯子 GridItem**、**POGO 杆 → PogoBreak**、**JACK_RUNNING → 回 normal/隐藏盒子**、**DIGGER → DiggerLoseAxe**；冷却状态 `STATE_MAGNETSHROOM_SUCKING` `mStateCountdown=1500`（另有动画完成→CHARGING→READY）。`mHasHead/mHasObject` 检查、`PHASE_DIGGER_TUNNELING/STUNNED/WALKING` 等。**项目无任何 magnet 运行时代码**。 |
| **CABBAGE_PULT** #32 P_33 | cost 100, recharge 750, SHOOTER, launch 300；HP 300 | 4-10 通关奖励（award #32）；**4-1..4-10 的原版任何池/传送带都不含它**（下一世界才可用） | W4 只需：reward `seed` 展示/解锁（名称/图鉴/卡包/下一关种子池）。若要完整实现（供后续 5-x）再补：lobbed 弹 dmg40（`Projectile.cpp:42`）、`MOTION_LOBBED` 走 `UpdateLobMotion`、`DAMAGE_BYPASSES_SHIELD`；`Fire` 里 `aOrigin=mX+5,mY-12`，`mVelX=range/120, mVelZ=rangeY/120-7, accZ=0.115`（4682-4723）。 |

注：W4 全部新植物（#24..#32）都是 `dataOnly`；`CABBAGE_PULT` 之外 8 个必须在本轮升级；`P_25 SEA_SHROOM` 已有奖励/图鉴展示探针，可复用其 reanim、almanac、award 路径。

### 3.2 僵尸（4 个必须 + 1 个通关后条件性）

| 僵尸 / enum index / actorId | 原版 startingLevel / firstAllowedWave / 价值 / 权重 | 首次出现关 | 必须实现的核心 |
| --- | --- | --- | --- |
| **JACK_IN_THE_BOX_ZOMBIE** `Z_16` (#15) | starting 31 / firstWave 10 / value 3 / weight 1000（`Zombie.cpp:99`）；body 500（`Zombie.cpp:499-522`） | **4-1**（allowed 4-1,4-2,4-7,4-10；**另在 4-5 stage2 的 pot 里**） | `UpdateZombieJackInTheBox`（2036-2083）：RUNNING 时 `mPhaseCounter<=0` → 110 tick POPPING → 爆炸；爆炸 `KillAllZombiesInRadius(row,115,...127/255)` + `KillAllPlantsInRadius(pos,90)`、粒子/震屏/DieNoLoot；ScaryPotter 里 `ScaryPotterJackExplode` 连锁开相邻 pot（Challenge 3927-3941）。初值 `aDistance=450+Rand(300)`，1/20 概率 `aDistance/=3`，`mPhaseCounter = aDistance/mVelX*ZOMBIE_LIMP_SPEED_FACTOR(2)`（`Zombie.cpp:499-515`）；ScaryPotter 中强制 `mPhaseCounter=10`（512-515）。磁铁可拔盒（`Plant.cpp:1944-1958`）→ 回 normal。**项目零代码**。 |
| **BALLOON_ZOMBIE** `Z_17` (#16) | starting 33 / firstWave 10 / value 2 / weight 2000（`Zombie.cpp:100`）；`mFlyingHealth=20`；初始 altitude 25（622-649） | **4-3**（allowed 4-3,4-4,4-9,4-10；4-10 传送带允许） | `PHASE_BALLOON_FLYING`：`IsFlying()` true（`Zombie.cpp:9582-9585`）；地面-only flags 打不到；`EffectedByDamage` 的飞行旗判断（8175-8180）；被飞行伤害打中 → `LandFlyer`（1647-1664）→ POPPING→WALKING；**若 row 是 POOL，则 DieWithLoot（落水死）**；`mFlyingHealth` 20（被 SPIKE dmg20 正好打爆）；Blover 只对 `PHASE_BALLOON_FLYING` 吹飞；气球飞行状态在 `UpdateShooter` 的 target flags 下才被 Cactus high 选中。**项目零代码**。 |
| **DIGGER_ZOMBIE** `Z_18` (#17) | starting 36 / firstWave 10 / value 4 / weight 1000（`Zombie.cpp:101`）；`mHelmType=DIGGER,mHelmHealth=100`（353-378） | **4-6**（allowed 4-6,4-7,4-10） | 初始 `PHASE_DIGGER_TUNNELING`、`mHasObject=true`；隧道走到 `mPosX<10` → `PHASE_DIGGER_RISING`，`mPhaseCounter=130`（2717-2736），升出→STUNNED→WALKING；隧道期只受 `DAMAGES_UNDERGROUND`（`EffectedByDamage` 8169-8173）；磁铁 `DiggerLoseAxe`：隧道中→TUNNELING_PAUSE_WITHOUT_AXE（200 tick）→RISE_WITHOUT_AXE→WALKING_WITHOUT_AXE（2700-2812）；Blover 不影响。**项目零代码**。 |
| **POGO_ZOMBIE** `Z_19` (#18) | starting 38 / firstWave 10 / value 4 / weight 1000（`Zombie.cpp:102`）；body 500；`POGO_BOUNCE_TIME=80`；初始 `PHASE_POGO_BOUNCING`（`Zombie.cpp:602-611`） | **4-8**（allowed 4-8,4-9,4-10） | `UpdateZombiePogo`（1435-1525）：`IsBouncingPogo` 区间；高度曲线；**TALLNUT 挡跳**：FORWARD_BOUNCE_2 时 phaseCounter==70 遇到 TALLNUT → bonk + `PogoBreak(0)`（1482-1494）；普通植物跳越；`PogoBreak`（1402-1428）→ falling/normal/清 `mHasObject`；Magnet → `PogoBreak(16U)` 且吸走杆（`Plant.cpp:1931-1943`）；**Spikeweed 对 pogo 的落地伤害要专项验证**（见 §7）。**项目零代码**。 |
| **ZOMBIE_YETI** `Z_20` (#19)（条件，不是一周目必须） | starting 40 / firstWave 1 / value 4 / weight 1（`Zombie.cpp:103`）；HP 1350（284-289） | 只 `CanSpawnYetis()` 时（`LawnApp.cpp:2423-2427`：`HasFinishedAdventure() && (mFinishedAdventure>=2 || mLevel>=40)`）；首轮 4-10 不会出 | `GetIntroducedZombieType` 只在 canSpawn 时返回；`PickZombieWaves` 中 Yeti 仅在 `aWave==mNumWaves/2` 且 `!mSawYeti` 放（`Board.cpp:728-734`），不进 PutInMissingZombies；`mSawYeti` 重置于 `InitZombieWaves`/`LawnApp` 读档处；`ZOMBIOLOGIST` 成就在 adventure mLevel40 杀死时给（`Board.cpp:2645-2648`）。**legacy 4-10 把 Yeti 当普通 intro 强制在 index10 和 final，必须删/改。** 如仅承诺「首轮通关」可不做 Yeti；若承诺重玩/成就则需要。 |

**4-5 Vasebreaker 会在 pot 里生成的僵尸（不算普通 allowed）**，按 stage：Stage0：NORMAL×4、PAIL×1；Stage1：NORMAL×5、PAIL×1、FOOTBALL×1；Stage2：NORMAL×6、PAIL×2、DANCER×1、JACK_IN_THE_BOX×1（`Challenge.cpp:3552-3596`）。所以 Jack 在 4-5 也必需；DANCER 已 implemented，但要能在 pot 中生成且用 `mPhaseCounter` 等规则正常。

**明确不在 4-1..4-10 的**：`BUNGEE_ZOMBIE`（#20 Z_21；startingLevel 41 / firstWave 10，gZombieAllowedLevels 的 4-x 列全 0；首次 allowed 5-1）——不要按用户列的候选把它算进 W4。`DUCKY_TUBE`、`SNORKEL`、`ZOMBONI`、`BOBSLED`、`LADDER`、`CATAPULT`、`GARGANTUAR`、`IMP`、`BOSS` 等也不在 W4（4-5 pot 里也没有）；只有上表和 4-5 pot 的 DANCER/FOOTBALL/BUCKET 例外。

## 4. 外围系统与原版函数（W4 必须）

### 4.1 雾（fog）+ Plantern / Torchwood 能见度 + Blover 吹雾

**何时有雾**：`Board::StageHasFog()`（`Board.cpp:8760-8763`）＝`!IsStormyNightLevel() && gameMode!=INVISIGHOUL && mBackground==BACKGROUND_4_FOG`。**4-10 Stormy Night 没雾**；4-5 是 BACKGROUND_2_NIGHT 也没雾。4-1..4-9 除 4-5 都有雾。

- 雾覆盖起点：`Board::LeftFogColumn()`（8773-8783）：4-1 → **6**；4-2..4-6 → **5**；4-7..4-10 → **4**（0 基列号；即覆盖 6..8 / 5..8 / 4..8 列，越后越靠近房子）。这条只对 StageHasFog 时使用；`LeftFogColumn` 的 31/32..36/37..40 分段不等于「四阶段递增」，注意 4-5 无雾。
- 状态：`mGridCelFog[9][7]`（`Board.cpp:129,132,147`；绘制 y 用 `MAX_GRID_SIZE_Y+1`，第 7 行复用 shape）；`mFogOffset`、`mFogBlownCountDown`；`Board::InitLevel` 时 `mFogBlownCountDown=200; mFogOffset=1065−LeftFogColumn()*80`（1547-1551）→ intro 雾滚入；`UpdateGame` 里按 countdown 的动画曲线（5662-5677）；countdown 每 tick 递减（5699-5702）。
- `UpdateFog`（7356-7398）：每 tick 对 `x>=aLeft` 的 fog cell 加 opacity，上限 255（最左列 200）；默认 +3，若 0<countdown<2000 → +1，若 countdown>0 且 ≥2000 → +20（Blover 刚吹完时快速回来）。`ClearFogAroundPlant`（7304-7354）：默认 −6；0<countdown<2000 → −2；countdown≥2000 → −40。**这两个速度分支是 Blover 时序的一部分，别只做「雾隐藏 3 秒」**。
- **Plantern 视野并非简单 7×5**：`UpdateFog` 只对非 dead、`!NotOnGround()` 的 plant：PLANTERN → `ClearFogAroundPlant(p,4)`；TORCHWOOD → `ClearFogAroundPlant(p,1)`（7382-7397）。size=4 的实际格子条件（7335-7345）：`dx≤3 && dy≤2`，且排除 `dx+dy==5`（即 (3,2) 的四个角）；**静止时是 31 个格，不是 35 个**（外部百科的「7×5/57格」不可直接写测试）。size=1 的 Torchwood 是 `dx+dy≤1` 的 5 格十字。`aFogOffsetX=(mFogOffset+50)/100` 还要按雾的滚动位移折算（7317-7326），**所以清雾区间随 mFogOffset 移动**；`mGridCelFog` 只在 x≥aLeft 的区域内可见。
- `DrawFog`（7400-7446）：3D/software 两张 fog 图；`aTime = (mMainCounter % 4500)*2π`（900 与 500 帧周期取 lcm 4500）；sin 漂移；`aPosX=x*80+mFogOffset−15`，`aPosY=y*85+20`；色差 `255−cel*1.5−motion*1.5`、亮度 `255−cel−motion`；末列 x=8 额外再画一张 +80；y 到 6 行复用 row0 的 `mGridCelLook`。这就是雾的「两套周期、两套速度、两层图片」的冷门视觉；不能只画一张半透明矩形。
- **Blover 与雾**：`Plant::BlowAwayFliers`（4259-4277）设 `mFogBlownCountDown=4000`（100Hz；不是百科常说的 30 秒，也不是永久）；`mFogOffset` 重置曲线见 5662-5677。存活时间同时影响 fog cell 和能见度；不要把 `mFogBlownCountDown` 当 bool。
- 4-1 首次到底有没有「Plantern 可用」：4-1 的 chooser 池本身不含 PLANTERN（legacy 也对）；Plantern 是通关后奖励（`AwardScreen` aLevel32），从 4-2 才在池中出现。**所以 4-1 只有雾 + 无 Plantern，必须靠 4-1 纯原始打法过；若 4-1 的雾视觉/能见度没做，4-1 就不可玩。**
- 4-1..4-9 的雾还影响 `SeedNotRecommendedForLevel`：`SEED_PLANTERN && !StageHasFog()` → not-recommended（`Board.cpp:9063-9066`）；`StageIsNight()`（8704-8712）把 FOG 背景视作夜：蘑菇不睡（`Plant.cpp:187-188` 仅 `!StageIsNight` 才 SetSleeping）、不天降阳光（`Board.cpp:5205-5222`）；`LawnApp::IsNight` 也把 31..40 当 night（`LawnApp.cpp:2179-2185`）。

### 4.2 Stormy Night（4-10）——不是「加个传送带」而已

- 判定：`LawnApp::IsStormyNightLevel()`（`LawnApp.cpp:2125-2134`）＝gameMode Stormy 或 adventure `mLevel==40`。
- 背景：`Board.cpp:892-895` → BACKGROUND_4_FOG；行：bg4 → rows0-1 NORMAL、2-3 POOL、4-5 NORMAL（1054-1062）；**StageHasFog false**（8760-8763）→ 没有雾层/Plantern；但有 pool 行，所以 Sea-shroom/Lily Pad/池僵尸规则照常。
- 波数：adventure → `gZombieWaves[39]=20`；**30 波分支只在非冒险**（`Board.cpp:632-635`）；首轮无重玩加波。点数：`IsStormyNightLevel() && IsAdventureMode()` → 点数 ×3（`Board.cpp:708-711`）；旗波普通/FLAG 逻辑同普通（`PickZombieWaves` 680-693）。首轮无 intro（Yeti 需 CanSpawnYetis）；重玩时 Yeti 只在 index10（`Board.cpp:728-734`）。
- **首波/传送带倒计时**：`InitZombieWaves` 默认 1800，但 `Challenge::StartLevel` 的 Stormy 分支（`Challenge.cpp:233-238`）把 `mZombieCountDown=200`、`mZombieCountDownStart=200`、`mConveyorBeltCounter=200`。legacy 的 `waves.firstCountdown=1800` 对 4-10 是错的。
- 传送带：`HasConveyorBeltSeedBank()` 对 Stormy 返回 true（`Board.cpp:8627-8640`）；`ChooseSeedsOnCurrentLevel()` 在 conveyor 时 false（1639-1642）；`GetNumSeedsInBank()` = 10（8656-8659）；`SeedPacketPositionX` 用 conveyor 布局（8785-8794）。`Challenge::UpdateConveyorBelt`（1377-1681）实现：每张卡在带上的速度、数量到阈值的时间、选卡。**4-10 的专属池与权重**（`Challenge.cpp:1465-1484`）：`LILY_PAD 25`, `SEA_SHROOM 10`, `MAGNET_SHROOM 5`, `BLOVER 5`, `CACTUS 15`, `STARFRUIT 25`, `SPLIT_PEA 5`, `PUMPKIN 10`；**没有 CABBAGE_PULT，也没有 PEASHOOTER/SUNFLOWER/PLANTERN 等 legacy 池里的东西**。通用修正（1616-1675）：若该卡在带内 count≥4 → weight=1；≥3 → 5；若同上一张 → weight/2；LILY_PAD 按总数 0..18 从原权重降到 1（`PvzpAnimateCurve`）；这些是 vanilla 4-10 也生效的（`aSeedPickCount=8 >2`）。`mConveyorBeltCounter` 每次出卡后按带上一张数量设 400/425/500/1000（1404-1405）。项目 `3-10.json` 的 `conveyor` 已有 `crowdWeightRule{minCountFor5:3,minCountFor1:4}`、`lastCardHalfWeight:true`、`countWeightRamp`——**可复用的引擎基础在**。
- **闪电/雨**：`Challenge::InitLevel`（124-129）Stormy → `mChallengeState=STATECHALLENGE_STORM_FLASH_2; mChallengeStateCounter=100; PlayFoley(FOLEY_RAIN)`；`Challenge::StartLevel`（200-204）→ `FLASH_1; counter=400`；`UpdateStormyNight`（1712-1762）每 tick 递减，在 300/150 tick 阈值播 `FOLEY_THUNDER`（条件依 FLASH 1/2/3），到 0 后根据 `SCENE_ZOMBIES_WON`/非 PLAYING/PLAYING 切状态：赢→FLASH_3；非 playing→NORMAL；playing→ 若场上有 Yeti 则 `STORM_FLASH_TIME + RandRangeInt(200,300)`，否则 `STORM_FLASH_TIME + RandRangeInt(300, aMaxDur= Rand(2)?400:750)`，且下一个 FLASH 是 1..3 随机。暂停有特判（1714-1724）：暂停中若 counter==1 不继续；counter==150 且 FLASH_1 时设 1。**这些计时/暂停/状态机不是纯视觉小事；是实现「原版暴风雨节奏」必需的。**
- 绘制：`Board.cpp:6359-6362` 在 FOG 层 +3 加 `RENDER_ITEM_STORM`；`6552-6554` → `mChallenge->DrawWeather(g)`（`Challenge.cpp:2777`）。雨/闪电 foley 预载在 `CutScene.cpp:420-424`（RAIN_CIRCLE/RAIN_SPLASH）。4-10 还有 CutScene 的 Dave dialog 1101（`CutScene.cpp:786-789`）、preview capacity 18（566-569）。
- 音乐：`StartGameMusic`：Stormy → **StopAllMusic()**（`Music.cpp:584-585`），不是 fog 曲；intro 阶段仍按 CutScene 的 choose seeds 播放（`CutScene.cpp:921-932`）。legacy 的 `mainmusic` 必须改成无 BGM。
- 4-10 关卡结束奖励：award aLevel=41 → `DrawAwardSeed(GetLevel()-1=40)` = 32 **CABBAGE_PULT**（`AwardScreen.cpp:274,410`）；不是 4-10 可用的卡，只解锁给后续。

### 4.3 Vasebreaker / Scary Potter（4-5）

- 判定：`LawnApp::IsScaryPotterLevel`（`LawnApp.cpp:2117-2123`）＝ScaryPotter 模式或 adventure `mLevel==35`。**4-5 不是普通波次关**：波数/`allowedZombies` 意义不大；4-5 legacy 的 wave/chooser 全部不可作为实现依据。
- 背景：`Board.cpp:888-891` 在 mLevel<=40 的 fog 判定之前 → `BACKGROUND_2_NIGHT`。因此 4-5 是 **night 背景、无雾、无泳池**；`StageHasGraveStones` 对 ScaryPotter 返回 false（`Board.cpp:8714-8727`）；有 6 行 mower 的特例（1628-1635）。
- 流程：3 个 stage（`mSurvivalStage` 0..2）；`Board::IsFinalScaryPotterStage`（5154-5165）在 adventure 为 `mSurvivalStage==2`。每 stage 清空 pot（及场上僵尸）后进入下一 stage；`FadeOutLevel` 对非最终 ScaryPotter 设 `mNextSurvivalStageCounter=500`（1871-1887）；`UpdateLevelEndSequence` 在 counter==300 时让 Dave 说话（2700/2800）并 `PuzzleNextStageClear`（1709-1718）；最终 stage 完成才 `mLevelComplete`。**具体 Dave 文案/时序还需逐帧验证**。
- 棋盘/pot 摆放（`Challenge::ScaryPotterPopulate`，3535-3596）：候选是所有 x=0..8, y=0..4 的格（**第 6 行永不摆 pot**，3539-3546）；先按 stage 禁用左列，然后随机选“未占用”的格；同一格只会有一个 pot（选中后 weight 置 0，3485-3503）。
  - **Stage 0**：禁用 col0..5；pot：**PEASHOOTER×5、SQUASH×5、NORMAL×4、PAIL×1**；不换叶子。
  - **Stage 1**：禁用 col0..4；**PEASHOOTER×4、SNOWPEA×5、SQUASH×4、NORMAL×5、PAIL×1、FOOTBALL×1**；再随机把 2 个 seed pot 标成 `SCARY_POT_LEAF`（伪装叶形）。
  - **Stage 2**：禁用 col0..3；**PEASHOOTER×5、SNOWPEA×5、HYPNOSHROOM×5、NORMAL×6、PAIL×2、DANCER×1、JACK_IN_THE_BOX×1**；随机 3 个 seed pot 换 LEAF 状态。
  - 合计 pot 数 15 / 20 / 25；可用列分别 6..8 / 5..8 / 4..8。`ScaryPotterChangePotType`（3505-3533）只挑 seed pot 改状态，不改变内容。
- pot 打开（`ScaryPotterOpenPot`，3874-3925）：SEED → 生成 `COIN_USABLE_SEED_PACKET`（`mUsableSeedType=pot.mSeedType`），可点击用于种下；ZOMBIE → `AddZombieInRow(pot.mZombieType, potY, 0)` 并把它 mPosX 设为 pot 的 X；SUN → 多个 sun；然后 pot Die；播放 bonk/vase break 粒子；全部 pot 清完且场上无僵尸 → 完成（`ScaryPotterIsCompleted` 3766-3779）。**4-5 没有 SUN pot（只有上面 0-2 的 seed/zombie pot）**。
- 锤子/铲子：`Board::MouseDown` 命中 ScaryPot 时走 `ScaryPotterMalletPot`（`Board.cpp:1090-1092`；`Challenge.cpp:3803-3814` 用 REANIM_HAMMER、`anim_pot_open`、FOLEY_SWING）；`ScaryPotterUpdate`（3781-3800）等锤子动画 loop 完再开 pot（延迟打开）。`ScaryPotterStart` 在 adventure 显示 `[ADVICE_USE_SHOVEL_ON_POTS]`（3758-3764）。
- **Jack 在 pot 里**：`ZombieInitialize` 对被放进 ScaryPotter 的 Jack 设 `mPhaseCounter=10`（`Zombie.cpp:512-515`）；出来很快进入 POPPING→爆炸；爆炸后 `ScaryPotterJackExplode(aPosX,aPosY)`（`Challenge.cpp:3927-3941`）把周围 1 格范围内的 pot 全部打开（**连锁**）；爆炸的 `KillAllPlantsInRadius(90)` 也会炸掉你已种下的植物/可能炸到自己 pot 里的僵尸；`UpdateZombieJackInTheBox` 2063-2071 的 `KillAllZombiesInRadius(...,255)` 用于非 mind-controlled：会杀死周围僵尸（包含从其他 pot 出来的）；实现时要按原版。
- 4-5 的 `seedBank` 原版特殊：`GetNumSeedsInBank` 对 ScaryPotter 返回 1（`Board.cpp:8642-8647`），`Board.cpp:1518-1522` 唯一 packet 设为 `SEED_CHERRYBOMB`；`ChooseSeedsOnCurrentLevel` 等走特殊路径。用项目现有 `seedBank` chooser 语义会出错；需要专用 Vasebreaker mode 数据/运行时。**这一点具体 UI 表现（1 格卡/铲子替换等）未在本报告完全追清，列为 §7 未证项。**
- 4-5 奖励 = SPLIT_PEA（SPLIT_PEA 于 4-5 后才进池，故 4-6 才可用；与 legacy 池一致）。4-5 的 award 后手 `AwardScreen` 无特殊分支（4-5 完成后 aLevel=36 走 seed）。

### 4.4 其他 W4 外围条件（容易漏）

- **Ice/冰车/雪橇**：world 4 的 allowed 里没有 ZOMBONI/BOBSLED（W4 不出），但 fog 背景有 pool；不要误把泳池 3-x 的冰车逻辑当成 W4 必需；也不要在 W4 生成它们（`allowedZombies` 要保持原版 4-x 的集合）。
- **植物卡池/解锁**：`SeedChooserPolicy`、`GetSeedsAvailable`/`GetAwardSeedForLevel`；legacy 的 `chooser.pool` 是策划生成好的一组；v3 池只放「该关已解锁的」。W4 的 4-2..4-9 的池逐个加新卡如 §2.2；**4-10 不用 chooser**。
- **雾/夜与蘑菇**：world 4 是 night（`LawnApp::IsNight` 31..40；`StageIsNight` background4）；所以 4-1 开始向日葵/咖啡豆等推荐规则、蘑菇不需要咖啡豆，必须与 2-x 的 night 规则共用同一 `StageIsNight` 判定；不要因为 `terrain.kind=fog` 只识别 Night 而漏掉。
- **图鉴/卡片**：`actors.json`/`AlmanacCatalog` 已有全部 dataOnly 植物图鉴/名字/费用/卡 id；项目 `CardIdentity`/`SeedChooser` 已支持 49 张卡（grep 到 SPLIT_PEA 仅注释，CardIdentity 有 id）。数据是可复用的，运行时没有。
- **奖励/便条/通关**：4-4 taco 是 v3 Reward 缺失项；4-9 note4 已有 legacy 完整元数据，沿用 v3 3-9 note 的 kind/资源；`RewardKinds` 需加 `taco` 并补 `FOUND_TACO`/`TACO_DESCRIPTION` 文案、`IMAGE_TACO` 等 resources（`AwardScreen.cpp:379-383`）。4-10 Cabbage 种子奖励是解锁下一世界的卡，不应加入 4-10 池。
- **Intro/CutScene**：`CutScene::StartLevelIntro`（`CutScene.cpp:663-933`）：4-1 first-time `mCrazyDaveDialogStart=801`（778-781）、4-5 Scary Potter `2500`（782-785）、4-10 Stormy `1101`（786-789）；Dave 退出后室内标签 `PLAYERS_BACKYARD` for fog（884-887）；intro 后 `mApp->StartGameMusic` 等。legacy 4-x 无 `intro` 数据；v3 3-1/3-10 的 `intro{camera,streetZombies,houseLabel,music,hugeWaveSound,sirenSound}` 是模板但**不能整段照抄**（雾的背景/泳池/夜/暴风雨 preload 和街道僵尸都不同；4-10 preview capacity 18、Stormy 专用 CutScene roll 等）。**v3 的 intro 及首次 CutScene 是 W4 的必补项，不是可选打磨**。

### 4.5 当前项目的可复用基础 vs 缺口（代码级）

| 资产 | 可复用 | 缺口 |
| --- | --- | --- |
| 路由/is v3 解析 | `LevelSceneRoute`、`LevelInterpreter`、`LevelValidator`、`LevelDefinition` 全部在 | 4-x 全 v2；`LevelVocab.MinigameModes` 只有 `wallnut_bowling, whack_a_zombie, little_trouble`（`LevelDefinition.cs:1503-1504`），没有 scary_potter/stormy；RewardKinds 无 taco；需加验证/编译分支 |
| 关卡运行时 | `LevelRuntime` 30 关已跑通 1-1..3-10；`LevelRuntime.Modes.cs` 有 whack/bowling/little trouble；`LevelRuntime.Waves.cs`；存档/快照 | 没有 fog 的 visibility/Plantern/雾绘制；没有 Stormy 规则；没有 Vasebreaker 状态机；不能套 `LevelScene` 现有 1-1..3-10 的 wave/chooser 假定 |
| 传送带 | `ConveyorWeightRules`/`ConveyorHudLayout`/3-10 v3 conveyor；`crowdWeightRule`、`lastCardHalfWeight`、`countWeightRamp` 已在数据/代码 | 4-10 需要专属 pool（8 种权重）与 Stormy challenge 接入；通用引擎够用但必须验权重退化/同上一张/池内计数；3-10 的 pool 别直接拿去当 4-10 |
| 夜规则 | 2-x 已完成蘑菇睡/醒、无天降阳光、选卡/推荐；`StageIsNight` 的 fog 判定已有数据层（`LevelInterpreter.cs:176-181,385-387`） | 4-x 运行时需真把 fog 放行到 StageIsNight 分支（目前 4-x 无法路由）；别复制 Night 的 grave 生成到 fog（4-x `StageHasGraveStones` 为 false）。 |
| 泳池 | 3-x 池水、泳池种植、Lily Pad、`AquaticPlantingRules`、Snorkel/Dolphin 等已实现 | 4-x 目前 v2，行数据 `fog` 不在池水渲染分支（`LevelScene.cs:3977` 注释：目前只有真 Pool 有 pool water，Fog 仍是 legacy look）；必须把 fog 的 rows2/3 接入 pool water/种植与路径。 |
| 植物/僵尸通用组件 | `ActorComponentFactory`、health/shooter/armor/melee/vault/spikeweed/torchwood 等；`actors.json` 49/33 条数据+reanim/almanac；Sea-shroom 奖励展示探针 | 对 W4 新 plant 的 **玩法组件均无**：grep 项目 C#：`PLANTERN` 只在 Almanac/Menus；`MAGNET_SHROOM/STARFRUIT/CACTUS/BLOVER` 0 命中；`SPLIT_PEA/PUMPKIN` 只在注释；`JACK_IN_THE_BOX/BALLOON_ZOMBIE/DIGGER_ZOMBIE/POGO_ZOMBIE` 0 命中；`ZOMBIE_YETI` 只在 SquashTargetRules 注释；`BUNGEE_ZOMBIE` 只在 Dev probe。**没有 fog/stormy/lightning 运行时代码**（在 src C# grep 0）。 |
| 奖励 | 1-4 shovel、1-9/2-9/3-9 note、3-4 carkeys、2-4 almanac 已跑通；`LevelRuntime.Awards.cs` | 无 taco；4-4 元数据缺；4-10 新奖励路径（但 seed award 通用） |
| 美术/动画 | actors.json 有 reanim 元数据；Sea-shroom 等素材资产在 startup_slice 有 9 图；3-x/2-x 的 reanim runtime 可复用 | 全部 9 植物/5 僵尸的 body/head/prop（气球 propeller、pogo、digger tunnel、jack box 等）在 `ActorSceneBridge` 的 W4 分支都没接；`fog.png`/`fog_software`、storm weather 图层、暴风雨 foley 资源/调度需新增 |

### 4.6 v3 迁移字段清单（不要只升版本号）

以 `proj/src/Data/Levels/3-10.json` 的 v3 形态为模板，4-x 至少补：`schemaVersion:3`、`capabilities.levelScene=true`、`background`、`lawn`、`poolRise`（fog 有泳池）、`intro`、`readySetPlant`、`presentation` 中的 background/seedBankSlots 等；4-10 还要 `seedBank.mode=conveyor` + `conveyorMode` + `conveyor` 块（pool 权重见 §4.2）；4-5 需要新的 special-mode 数据块/vocab（目前没有）。保留 `terrain.kind=fog` 只会给验证器接受地形，不会让运行时放行；`LevelInterpreter.cs` 有 fog 词表（523）和 StageIsNight 判定，但现场景必须有对应 runtime。**建议：迁移数据与实现一起进，但每关 `capabilities.levelScene` 在验收前保持 false。**

## 5. 最容易漏的冷门特性 / 交互（先植吧/wiki，再源码确认）

### 5.1 植吧线索 → 原版函数 → 我们该实现什么

| 植吧原文（`tieba_track_reading.txt` 行号） | 原版函数/证据 | 我们该实现什么（W4 范围） |
| --- | --- | --- |
| 第 890 行：「FE: Y 轴间距 85，蘑菇无须唤醒，前场有雾影响视线」 | `StageIsNight`/`StageHasFog`（`Board.cpp:8704-8712,8760-8763`）；`Plant.cpp:187-188`；fog 绘制 7400-7446；`StageIsNight` 还使 `UpdateSunSpawning` 提前返回（5205-5222） | fog 背景必须进 night 语义：蘑菇不睡（无需咖啡豆）；无天降阳光；雾只做视觉能见度，不是战争迷雾屏蔽 AI；同时做 fog 的动态绘制/Plantern 视野。Y 间距 85 属原版坐标常量，不是可选的调色；棋盘加行距时用原版坐标。 |
| 第 1563-1565 行：「小丑爆炸计时 5% 440–750cs，95% 1320–2270cs」 | 实际初始化（`Zombie.cpp:499-515`）：`aDistance=450+Rand(300)`；`Rand(20)==0` 时 /3；`mPhaseCounter=(aDistance/mVelX)*2`；`PickRandomSpeed` 在前（240）；爆炸前还有 110 tick POPPING（2040-2081） | 不要硬编码 5%/95% 的毫秒表，也不要自己固定 10 秒。按原版：随机速度 → 距离倒数 → 相位计数 → 110 tick 表演，才能复现早爆概率/距离感。ScaryPotter 里强制 10 tick（512-515）。 |
| 第 1580 行：「僵尸出生 X 780–819；关底整体右移 40px」 | `Zombie.cpp:164` `mPosX=780+Rand(ZOMBIE_START_RANDOM_OFFSET)`；旗波 `mPosX+=40`（`Zombie.cpp:236-239`） | wave 生成/预算的重排不能省：出生随机范围、旗波 +40 都是原版硬细节；legacy 预算表没有这些字段；4-10 首轮生成器要先还原这些。 |
| 第 1319-1323、1917-1920 行：矿工连续减速波冰杀、热过渡等 | `Zombie.cpp:2717-2812`（Digger TUNNELING/RISING/STUNNED/WALKING；没镐后的 TUNNELING_PAUSE_WITHOUT_AXE 200 tick）；`EffectedByDamage` 8169-8173（隧道只受 underground flags） | W4 只需「矿工从隧道到 x<10 出来后走位/受击/无镐状态」；植吧的无尽冰杀节奏不属于 W4。别误把无尽「矿工冰杀」当作冒险 4-6 的机制。 |
| 第 2020-2026 行：「植物/僵尸特性的精准应用。远有饲养海豚磁铁四…」 | `Plant::UpdateMagnetShroom` 2008-2159（实际可吸的种类）；`PogoBreak` `Zombie.cpp:1402-1428`；`DiggerLoseAxe` 2700-2715 | 无尽的「饲养海豚磁铁」说明 Magnet/Pogo/Digger 交互是真实深机制；W4 先实现全种类吸铁与状态机（包括 Pogo/Digger/Jack），不是只吸桶。 |

### 5.2 外部 wiki 线索（仅索引，源码优先）

- StrategyWiki 的 `Plants vs. Zombies/Fog` 条目确认 4-5 是 Vasebreaker（https://strategywiki.org/wiki/Plants_vs_Zombies/Fog）。与源码 `IsScaryPotterLevel` 一致。
- 百度百科「路灯花」写 7×5 矩形/57 格；**源码 `ClearFogAroundPlant` 的 size=4 是 dx≤3,dy≤2 去掉 (3,2) 角，共 31 格**（静止时）。以源码为准，不要按 57 格写断言；若原版真机录像证明是 35/57，再回来改（列为 §7 未证）。
- 三叶草词条写「出场 1 秒后…持续 30 秒」（biligame 融合版，不是 GOTY 原版）；源码 `mDoSpecialCountdown=50`（0.5s）、`mFogBlownCountDown=4000`（40s）。**不要拿融合版 wiki 当 GOTY 数值**。
- 9game「磁力菇范围及恢复时间」写 10s；源码：目标半径 270/320（Plant.cpp:2098-2099），取物状态 1500 tick（1860-1861），另有动画状态。百科只能当找漏的提示，数值以源码为准。
- 植物大战僵尸 wiki.gg / fandom 的 Balloon Zombie 条目作为概念索引（飞越植物、戳破气球）；具体 flags/`mFlyingHealth` 以 `Zombie.cpp:622-649,1647-1664,8088-8181` 为准。

### 5.3 源码已确认的冷门交互清单（W4 验收要写断言）

1. **Blover 的波及范围比直觉窄**：`BlowAwayFliers`（Plant.cpp:4259-4277）只遍历并 `mBlowingAway=true` 处理 `mZombiePhase==PHASE_BALLOON_FLYING`；**不碰** PHASE_BALLOON_POPPING（不算），也不碰 Digger/Pogo/Bungee/其他僵尸。它同时把 `mFogBlownCountDown=4000`。气球被吹走 ≠ 被伤害/击杀；别触发正常死亡掉落。`BUNGEE_ZOMBIE` 只在 `PHASE_BUNGEE_AT_BOTTOM/GRABBING` 可被伤害（`EffectedByDamage` 8107-8110）；Blover 不碰它。
2. **Cactus 只有「对空」或「对地」一种状态**：`GetDamageRangeFlags(PRIMARY)=2`（FLYING）、`SECONDARY=1`（GROUND）（Plant.cpp:605-610）；`UpdateCactus` 用 `FindTargetZombie(PRIMARY)` 决定升空/降下（1708-1750）。`FindTargetAndFire` 的高态用 `anim_shootinghigh` 23 tick，低态走 body anim（771-812）。不要把 Cactus 做成「同时打天+地」的普通射手。
3. **Spikeweed 对空无效**：`SpikeweedAttack` 的 flags 取 `GetDamageRangeFlags(PRIMARY)`，默认 1（ground only），气球飞行时 `IsFlying` true → `EffectedByDamage` 的 ground 分支失败。**Spikeweed 不是气球的解**；4-3 的 Balloon 只能靠 Cactus high（或 Blover 吹、或让它落地后等）。Spikeweed 对 Pogo 的交互（落地踩刺/是否触发）本轮未逐条确认 → §7 待验证。
4. **Split Pea 两发/后击与 Torchwood**：前击与后击都受 Torchwood 影响：`Plant::UpdateTorchwood`（1378-1402）只按 `mRow`、`PROJECTILE_PEA/SNOWPEA` 和 rect overlap 判断，**不区分方向**；`Projectile::ConvertToFireball` 还对 `MOTION_BACKWARDS` 做镜像 reanim（1211-1214）。所以把 Torchwood 放在 Split Pea 左侧可点燃后击，放右侧点燃前击。但火球会走 `IsSplashDamage` → `GetDamageFlags` 给 `DAMAGE_HITS_SHIELD_AND_BODY`（Projectile.cpp:392-410），**后击原本的绕盾在转火后消失**；两者都不改 `mDamageRangeFlags`（仍 ground only），别期待火球打气球。`UpdateShooter` 的 `mLaunchCounter==25` 还会再打一次 secondary（Plant.cpp:987-997），前/后击节奏不是简单「同帧各一发」。
5. **绕盾的三种项目**：`Projectile::GetDamageFlags`（403-426）：`MOTION_LOBBED` 或 `MOTION_BACKWARDS` → `DAMAGE_BYPASSES_SHIELD`；`MOTION_STAR && mVelX<0` → 也绕盾。所以 Split Pea 后击、Cabbage/Kernel/Melon/WinterMelon 抛投、Starfruit 的向左星都会绕过 Newspaper/ScreenDoor/Ladder 等护盾（另有 SPLASH 双打类）。前向星不绕。**要逐 flag 测试，不要只做“子弹命中”。**
6. **Starfruit 的 5 发角度与特殊 Digger 判定**：左 0°、竖 ±90°、斜 ±30°（`Plant.cpp:926-940`）；`FindStarFruitTarget` 不只看同行正前方：跨行用角度窗（同近行 ±(20..40)/(−25..−45)，远行 ±(25..35)/(−28..−38)），Digger 宽度 +10（885-905）；左向星绕盾；星 projectile 的边界/轨迹见 Projectile.cpp:295-304、673-683。
7. **Cabbage / Kernel / Melon 是抛投**：`MOTION_LOBBED` → bypass shield；`UpdateLobMotion`（Projectile.cpp:511+）有 z 轴重力；`Fire` 的抛物线参数（Plant.cpp:4682-4723）；Cabbage dmg40（Projectile.cpp:42）；对 Pogo 有 `aRangeX -= 60` 的特殊提前量（4696-4699），对 Dolphin 也 -60（4692-4695）。W4 先只需 Cabbage 奖励展示。
8. **Pumpkin 是套在别的植物外面的 4000 HP 壳**：`Plant.cpp:401-409` health=4000,width=120；`CalcRenderOrder` 的 `PLANT_ORDER_PUMPKIN`（517-520）；`GetPlantRect` 特例 `mX,w−20`（5145-5147）。**僵尸吃哪一个、壳与内植物受伤顺序、能不能套在 Tall-nut/Tangle Kelp 上等，必须按 Board/Zombie 的 `FindPlantTarget`/`GetTopPlantAt` 的排序实现**；不要把 Pumpkin 当「4000 HP 的普通植物」。
9. **Magnet-shroom 不只是吸桶**：`MagnetShroomAttactItem`（Plant.cpp:1858-1970）可吸：PAIL 桶、FOOTBALL 头盔、SCREENDOOR 门、LADDER 梯子（僵尸持有的和地上已放的（2142-2157））、**POGO 杆**（1931-1943，调 `PogoBreak(16U)`）、**JACK 盒**（1944-1958：只在 `PHASE_JACK_IN_THE_BOX_RUNNING` 才生效，拉回 normal 且隐藏 box/handle）、**DIGGER 镐**（1959-1969，`DiggerLoseAxe()`）。不能吸：cone 路障（HelmType TRAFFIC_CONE 不在条件里）、报纸、其他。选目标（2057-2159）：非 mind-control、有头、非 dying、非 rising、高度 normal；行差 ≤2；`aZombieRect.mX > BOARD_WIDTH` 跳过；Digger 的 TUNNELING/STUNNED/WALKING 或 Pogo 要求 `mHasObject`；其他要有 PAIL/FOOTBALL/DOOR/LADDER/JACK_RUNNING；半径 270（eating 320）、取最近（距离+行差×80）。填满 5 个 `mMagnetItems` 的视觉 `DrawMagnetItems` 也需实现。
10. **Jack 爆炸的范围与群体**：`UpdateZombieJackInTheBox`（2036-2083）在 POPPING 计数器到 0 时 `KillAllZombiesInRadius(mRow, pos,115, 1, true, 255)`（同一行 115）和 `KillAllPlantsInRadius(pos,90)`；`mMindControlled` 的 Jack 只杀僵尸 flags=127；普通爆炸 255 会杀到僵尸（包括其它 jack 出来的）。爆炸前 110 tick 的 pop 阶段不可伤害（`EffectedByDamage` 8078 等）；被 Magnet 拔盒只能发生在 RUNNING（1944）。ScaryPotter 中爆炸后连锁开邻 pot（Challenge 3927-3941）。
11. **Digger 的隧道/出土/无镐**：初始 `mHelmType=DIGGER,mHelmHealth=100`，`mHasObject=true`；`PHASE_DIGGER_TUNNELING` 直到 `mPosX<10` 才 `mPhaseCounter=130` 上升（Zombie.cpp:2717-2736），落定 stunned 后 WALKING；隧道时只受 `DAMAGES_UNDERGROUND`（`EffectedByDamage` 8169-8173）；无镐后 `TUNNELING_PAUSE_WITHOUT_AXE`（200 tick，2700-2710）→ `RISE_WITHOUT_AXE` → WALKING_WITHOUT_AXE（2781-2802）。**Magnet 是唯一能提前破镐的；Blover 不行。** 出土后是否触发 mower、方向（原版从 x<10 往右走食）需实机复核（§7）。
12. **Pogo 与 Tall-nut**：`UpdateZombiePogo` 在 FORWARD_BOUNCE_2 的 phaseCounter==70 时如果目标是 Tall-nut → bonk、`PogoBreak(0)`（1482-1494）；普通植物跳越；Magnet 直接 `PogoBreak(16U)`（Plant.cpp:1933）+ 吸杆。`PogoBreak` 清 `mHasObject`、改回 normal/falling、`mZombieRect=Rect(36,17,42,115)`（1402-1428）。**不要写成「Pogo 跳过一切」**；TALLNUT 是原版硬停。Pogo 落地时对 Spikeweed 是否受伤暂未证（§7）。
13. **Balloon**：`mFlyingHealth=20`；`IsFlying` 仅 FLYING/POPPING 两阶段（9582-9585）；被可打 flying 的伤害戳破后 `LandFlyer`→POPPING→WALKING（1647-1664）；**若落在 pool 行就直接 `DieWithLoot`**（1656-1659）；POOL 行允许 Balloon（`RowCanHaveZombieType` 2530-2533）。地面-only 攻击标志不能打它（`EffectedByDamage` 8175-8180）；爆炸/灰烬等 flags 是否能打气球，取决于各 `mDamageRangeFlags` 的位（例如 Doom 127 含 flying；不要「一刀切」）。
14. **Yeti**：首轮 4-10 不出现（`CanSpawnYetis` 要求 HasFinishedAdventure，或二次通关 mFinishedAdventure≥2；mLevel≥40 在重玩时成立）；只在中段 wave index10，不进 missing；1350 HP；`mPhaseCounter=RandRangeInt(1500,2000)`（284-289）；被发现后 `mSawYeti` 控制下次不再出现；成就 `Zombologist` 在 adventure mLevel40 杀死 Yeti 时给（Board 2645-2648）。**不要按 legacy 的 4-10 固定 Yeti 波做首轮验收。**
15. **Stormy Night 的「无雾」与「无歌」**：4-10 背景仍是 fog 图但 StageHasFog false（没有 Plantern 效果/雾层）；StartGameMusic 直接 StopAllMusic（音乐不是 fog 曲）；intro 结束和关卡开始之间的音乐状态不同；不能用普通 4-9 的 `mainmusic` 或 fog 曲。
16. **植物/僵尸 flags 的通则**：地图 pool 行只有 `ZOMBIE_BALLOON` 和 pool-capable 僵尸可走（Board 2530-2533）；Balloon 飞行时无视地面植物/地刺；`StageHasPool` 决定 6 行；fog 也是 `StageHasPool` true（8734-8737）。所有“某植物能不能种”的判断要同时看 `IsAquatic`（SeaShroom/TangleKelp/LilyPad/Cattail）、`IsNocturnal`（SeaShroom/Magnet 等）与 `StageIsNight`，不能只看 terrain enum 的 `fog`。

## 6. 风险排序与最短正确实现顺序

**风险/阻塞排序（从最硬到最软）**

1. **P0 — 数据真值 + 路由门**：v3 缺字段、4-5/4-10 语义错误、4-3/4-6 intro 波错位、4-10 Yeti/首波倒计时、4-4 taco、全部 music。若直接拿 legacy 迁 v3，会把错误固化成绿灯。先写一份「源值对照 + 单测/探针」，确保 4-x 仍被 `LevelSceneRoute` 拒绝。
2. **P0 — 4-5/4-10 是完全不同模式**：现有 `LevelVocab.MinigameModes` 无 scary_potter/stormy；Vasebreaker 需要 pot/grid/coin/seed packet/Jack 连锁/三阶段状态机；Stormy 需要 conveyor 专属 pool + 天气状态机 + 首波 200 + 无雾无歌 + ×3 points。它们不能复用 `whack_a_zombie/little_trouble` 的通用逻辑来“糊”。
3. **P1 — fog + Plantern 视界**：雾是 4-1..4-9 全程背景，错了全关画面都假；`Right/LeftFogColumn` 逐关、滚动、Plantern/Torchwood 形状、Blover 的 4000 tick 都互相耦合。项目目前只有 pool water 的 fog 缺口注释（`LevelScene.cs:3977`），没有 fog runtime。
4. **P1 — 基础新植物/僵尸**：Sea-shroom（4-1 就可选，必须最先）；Jack（4-1 就出现）；Cactus+Blover+Balloon（4-3/4-4）；Split Pea（4-6 前）；Starfruit+Digger（4-6）；Pumpkin+Pogo（4-8）；Magnet+4-9 混波（4-9）；4-10 传送带同时依赖上面多数。
5. **P2 — 冷门交互/验收风险**：Magnet 对 Pogo/Digger/Jack、Pogo vs Tall-nut、Split Pea 后击/火、Star 绕盾、Pumpkin 叠壳、Balloon 落水、Jack 连锁、fog 视野形状、Stormy 天气状态机。最容易“能跑≠原版”的点；需要逐项可复现测试。
6. **P3 — 打磨**：Award Taco 图/文、note4、Intro 各关 Dave 文案/首现、音乐/loop、音效 foley（thunder/rain, balloon pop, pogo, magnet, digger rise, vase break）、图鉴/种子卡预览、存档/奖励 legacy。Yeti 后日谈与成就可以作为通关后条件项（如果本轮范围只承诺首轮，应明确标为 out-of-scope，而不是假实现）。

**最短正确顺序（建议施工批次）**

- **批次 0（不改可玩门）**：冻结 W4 证据表；把 4-1..4-10 的期望值（波数/旗/倍率/池/奖励/特殊模式/音乐/地形）写成测试数据；修 4-4 Taco 与 v3 资产；验证所有 4-x 仍 unsupported。
- **批次 1（fog 基座）**：`StageHasFog`/`LeftFogColumn`/`mGridCelFog`/`DrawFog`/`UpdateFog`；Plantern、Torchwood 清雾；Blover 的 fog blow；把 fog background 的行 2/3 接进 pool water + StageIsNight；用 4-1 无 Plantern 的真实可玩验证。
- **批次 2（植物先行）**：SEA_SHROOM → PLANTERN → CACTUS → BLOVER → SPLIT_PEA → STARFRUIT → PUMPKIN → MAGNET_SHROOM（每个都连同卡池/种子卡/费用/冷却/图鉴一起；CABBAGE_PULT 只做 award）。对应上 §3.1 的代码锚点，不照抄 wiki 数值。
- **批次 3（僵尸）**：JACK → BALLOON → DIGGER → POGO（按首次关次序）；每个都含出生/阶段/伤害 flags/被磁铁/被灰烬/被冰冻/被催眠等跨切面（灰烬/催眠已存在的 engine 需检查 `EffectedByDamage` 位）。
- **批次 4（4-5）**：新增 ScaryPotter mode 数据与运行时（3 stage pot composition、hammer、usable seed coin、开 pot、Jack 连锁、mower/背景特例、phase/Dave 过渡）。
- **批次 5（4-10）**：v3 conveyor 数据 + Stormy weather 状态机 + 无雾/无歌/×3/首波 200 + 20 波；复用 conveyor 的 crowd/last-card/lilypad ramp；首轮不生成 Yeti。
- **批次 6（验收/收尾）**：Taco/note4、intro/Dave 801/2500/1101、music foley、存档兼容、Yeti 条件；最后才打开 `capabilities.levelScene`/v3 并更新能力表。**验收门：每个 4-x 必须先通过其自身“全元素”测试，不能把可路由当进展展示。**

## 7. 未证 / 下一轮补的清单

1. **PvZ-Portable 版本与 GOTY 1.0.0.1051 是否逐数值一致**：未比对 commit / bugfix 宏；Plantern 31 格 vs wiki 的 7×5/57、Blover 4000 tick vs 常见 30 秒说法，需要真机视频抽帧或另一份反编译证据二次确认。**不要未经验证就写死成用户可感知的“原版”口径。**
2. **4-5 的 hammer 与 shovel UI**：`ScaryPotterMalletPot`/`ScaryPotterStart` 看到了，但 `seedBank` 那唯一的 CHERRYBOMB packet 在 UI 上如何呈现、是否由鼠标锤子替代铲子、点击/冷却/动画具体帧，未追全。
3. **Pumpkin 叠壳的完整顺序**：`FindPlantTarget`/`GetTopPlantAt`/`EatPlant` 在 `Zombie.cpp` 的完整调用链未逐行读；僵尸啃壳→壳碎→内植物、套在 Tall-nut/Tangle Kelp/Spikeweed 上时的优先级、Pumpkin 对保护对象渲染/血条等未证。
4. **Pogo vs Spikeweed/Spikerock**：`FindPlantTarget(ATTACKTYPE_VAULT)` 是否忽略地刺（应跳过还踩伤？）未逐行确认；Spike 对 Pogo 的落地伤害/是否触发 `SpikeBreak` 未证。
5. **Digger 出土后的方向、mower 触发、与 Split Pea/Star 反向攻击的细节**：只读了控制阶段；`WALKING` 的 mVelX 方向/lawnmower 判定/被 hypnotize 等未完全验证。
6. **Balloon 的 damaged flags 细节**：哪些灰烬（Jalapeno/Cherry/Doom）能打 flying（Doom flags 127 能；Cherry 127；Jalapeno 127），普通 Ice-shroom 是否冻气球？`TakeDamage` 里 `PHASE_BALLOON_FLYING` 只对 `DAMAGE_DOESNT_LEAVE_BODY` 不触发落地（1649），其余伤害对飞行血/主体血怎么算未逐行读；§5 的“哪种攻击能戳破”只对 Cactus SPIKE/SPIKE 弹有直接证据。
7. **4-10 天气的精确视觉数值**：`DrawWeather` 的雨滴/闪电亮度曲线、foley 节拍、`mChallengeStateCounter` 初值在 InitLevel 与 StartLevel 的先后（100→400 哪个最后生效）需真机核对；本报告给的是状态机与初始点，不是最终调参表。
8. **4-x 的完整逐波 RNG/组成**：legacy 的 `waves.points.budgets` 只保存了骨架（flag forced/missing/intro），随机花点未固定；`PickZombieType` 的权重依赖 RNG 序列/种子；未枚举每个 seed 的 wave 结果。若现有项目要求“原版逐波 composition”，还要补 `GetLevelRandSeed` 相关（Board.cpp:799）与 `PickZombieWaves` 的 RNG 调用序。**本报告只确认了骨架与已知错位，没有重建全波表**。
9. **4-10 首轮 x3 与 legacy 的 budgets 是否整体自洽**：该关 legacy 有 `ZOMBIE_YETI` 混入，所以其 `pointsAfterMissing/spendBudget` 不能直接用于验收；需用无 Yeti 的原版算法重算。其余 4-1..4-9 的 budget 骨架我抽查了 4-1/4-3/4-6 等，未见与源码公式矛盾（除已标注的 intro index 问题）；没有逐项跑完所有 10 关。
10. **Intro/视频素材**：v3 intro 的具体 camera keyframes、streetZombies 类型/数量、houseLabel 坐标等需要从真实 4-1 首次/重玩与 4-10 捕获；本轮只确认了原版的分支（Dave 801/2500/1101、preview 18、首次无 Yeti 等），没有生成可用的 intro 数值。
11. **奖励/存档**：Taco 的 `unlockIds`/`awardTitleKey`/音效等元数据未从 legacy 找到样例；4-9 note4 的 v3 化可用 3-9 作模板但要重跑归档；`GetAwardSeedForLevel` 的 level 参数在项目实现里是否用同一个「已完成关」语义需对照 `LevelRuntime.Awards`。
12. **Web**：只做了搜索，没有逐条抓全页面、没有截图存档；外部 wiki 的“57 格/30 秒”等与源码不一致处已标注，不应作为测试期望。

---

**本文件是第一阶段范围结论；未改项目，未跑游戏；后续如修正，只改本文件并向 lead 报告差异。**
