# W4 独立验证 #1 — 原版等价 / 机制 / 音频派（R141）

> Timeline：tree=tree-cfd2d76d909797a1；task=independent-review（本席位=原版等价/机制/音频派，成员 w4-review-mechanism）
> 项目：D:/all/项目/PVZGodotZP；审计快照 HEAD=752aec645285b43ed0fbce39aaf17be6a93d47b5（审计开始与结束时 git status 均 clean）
> 日期：2026-12-24（+08:00）。只读审计：未改 production/test、未 commit；只新增本报告。
> 证据等级：下文 [S]=PvZ-Portable d8be0dc 源码（community reimplementation，GOTY 口径）；[O]=EN 1.0.0.1051 直接证据；[P]=本席实跑/算术复现。没有 [O] 的地方仍按项目既有口径以 [S] 为准，但明确不是 1051 exe 已证。

## 0. 结论（先给 lead）

- **结论：不通过（FAIL）。** 本次独立实跑确认门禁绿（Core 1804/0；R159 换 seed 20261224 双窗各 47/0），但源码对照发现 **6 项新问题**；另有 2 项已知但仍未闭合的发布阻断项（4-10 Yeti 重玩未接线；战斗第一个 tick 的天气计数少减 1 次）。门禁的绿只证明既有断言，不证明原版等价。
- 新问题按严重度：
  1. **F-01（高）** 4-10 的 `Challenge::UpdateRain` 整段未实现：没有雨滴 splash/circle 三连 reanim，也没有它每 10–20 tick 消耗的 13 个共享 RNG draw。不是“视觉少一点”，而是让 4-10 从 intro 起所有随机序列与原版分叉；RNG/出怪/传送带同 seed 等价说法不成立。
  2. **F-02（高）** Digger 的 `IsWalkingBackwards` 僵尸矩形镜像未进入任何 hitbox/target 快照：Digger 在 RISING/STUNNED/WALKING 的判定体应是 `mPosX+42..70`，实现仍用 `+50..78`，整条投影命中、射手索敌、Starfruit 索敌都右移 8 px。项目自己的证据文档已经写明 42..70，但代码没接。
  3. **F-03（中高）** 传送带 tick 调在 `UpdateWaves` 之前：原版 `UpdateZombieSpawning → UpdateFog → mChallenge->Update(Stormy→Rain→Conveyor)`；端口是 `TickModeBattle(Conveyor) → … → UpdateWaves`。第一波倒计时与原版同为 200，**第一张卡与第一波必在同一 tick 到期**；R159 在 tick 99 前把 `_waveCountdown` 改成 10,000,000，恰好把这个冲突屏蔽了，所以 probe 的 47/0 不能覆盖该顺序差。
  4. **F-04（中）** Starfruit `FindStarFruitTarget` 的僵尸矩形漏了 `-Altitude` 与 `BodyTopOffset`：对 Pogo（可被 Ground 伤害选中的空中单位）角度/距离算错，可造成原版不开火而实现开火。给出整数可复算例子（P-30 在 col1/row2，Pogo state21、X=300、alt≈55）。
  5. **F-05（中）** 暂停时 RAIN 仍在播：原版 `PvzpFoley::GamePause` 对 flags 含 `MUTE_ON_PAUSE` 的 FOLEY_RAIN(49, flags 0x05) 进入暂停即 Stop、恢复才 Play；端口 `SetPaused` 只播 pause/click，`FoleyCueTable` 自认未建模此 flag，RAIN 是 loop 行会一直响。
  6. **F-06（低）** DrawRain 近景偏移用了 float 曲线，原版调用的是**返回 int 的** `PvzpAnimateCurve`（先四舍五入为整数再 ×1.5）。例 t=1 原版 -1，实现 -100/161=-0.6211；测试还把错误值写死。
- 已知未闭（均在集成报告 §6 已点名，但仍是 FAIL，不是 UNVERIFIED 可放行）：**F-07** 4-10 重玩 Yeti/30 波未接进 LevelRuntime（仅 helper+单测）；**F-08** 转 Battle 的那个 tick 不做 storm tick，FLASH_1/400 比原版晚 1 tick 才开始减。
- 原版一致的部分（本席核对通过，但不等同整项通过）：InitLevel FLASH_2/100+RAIN；CutScene AnimateBoard 两次 reset（Dave shift 后 5000/8500）；StartLevel FLASH_1/400；counter/雷声阈值（300/150）；pause 1/150 特判；counter 0 先 ZOMBIES_WON→FLASH_3 再判非 PLAYING 再 PLAYING 的抽签顺序；DrawStormFlash 的 seed/噪声/alpha；DrawStormNight 分支；DrawRain 126 瓦片与相位周期（除下述取整差及缺 UpdateRain）。

## 1. 实际跑了什么（可复现）

| 项 | 命令/参数 | 结果与原始输出 | 日志 |
|---|---|---|---|
| 基线 | `git rev-parse HEAD; git status --porcelain` | 752aec645285b43ed0fbce39aaf17be6a93d47b5；0 行 | — |
| Core 全量 | `dotnet test tests/PVZGodotZP.Core.Tests/PVZGodotZP.Core.Tests.csproj --nologo -v q` | `已通过! - 失败: 0，通过: 1804，已跳过: 0，总计: 1804，持续时间: 12 s`，exit 0 | 本次 shell 输出 |
| R159 换 seed / 4:3 | 真窗 800x600，`--scene=res://src/Dev/R159World4Level410Probe.tscn --seed=20261224 --tag=ind_mech_r159_s2_43b`（runner 同参数但须手工传 --seed，独立 appdata） | `R159 STORMY410 SUMMARY tag=ind_mech_r159_s2_43b pass=47 fail=0 seed=20261224 wide=False`；`R159 DONE ... stormyResets=2 thunder=4`；exit 0 | D:/all/项目/DSH工作区/runs/ind_mech_r159_s2_43b/run.log |
| R159 换 seed / 16:9 | 1280x720，widescreen16x9=true，`--seed=20261224 --tag=ind_mech_r159_s2_169 --wide=1` | `R159 STORMY410 SUMMARY ... pass=47 fail=0 seed=20261224 wide=True`；visible=1066x600 window=(1280, 720) | D:/all/项目/DSH工作区/runs/ind_mech_r159_s2_169/run.log |

- 换 seed 后真实差异（说明不是只复读默认 seed）：`LEVEL wave plan pregenerated seed=20261224 ... counts=[3,3,2,6,3,3,3,3,6,11,6,7,5,8,5,5,8,7,9,17]`；街道 preview 为 `17/18`、`entries=[Z_01x7,Z_02x2,Z_03x3,Z_11x1,Z_16x1,Z_17x1,Z_18x1,Z_19x1,Z_20x0]`（默认 seed 的 18/18 组合不同，仍通过 probe 的 Z_20=0 断言）；第一张传送带卡为 CACTUS（不是默认 seed 的卡）。
- 重要限制：R159 在步进到 tick200 之前执行 `SetField(rt, "_waveCountdown", 10_000_000)`（R159World4Level410Probe.cs:225-226），即**主动关闭了真实出怪**。因此上表 47/0 的“tick200 第一张卡 CACTUS / tick400 新天气状态”都是在没有首波 RNG 消耗的人造状态；真实首轮 tick200 两者同 tick，见 F-03。

### 1.1 三种新方法（相对实现者自审）

1. **源码 diff（逐函数，不是只看测试）**：把 Challenge.cpp 117-129/200-204/1377-1405/1712-1762/1890-1908/2766-2865/4826-4854、Board.cpp 5661-5815/600-615/728-734/8305 镜像相关、Zombie.cpp 5081-5109/8305-8323、PvzpFoley.cpp 320-351、PvzpCommon.cpp 341-384 与实现逐项并排。下面每条 finding 的 source/impl 行号就是对照结果。
2. **换 seed + 双窗 + 读 probe 的“前提话术”**：换 seed=20261224 跑 4:3 与 16:9；并检查 probe 是否为了定时把真实系统关掉——发现 line 225-226 关闭波次，于是把“第一张卡与首波同 tick 到期”这个被屏蔽的交点挖出来（F-03）。
3. **状态矩阵/数值反例 + 音频调用路径扫描**：枚举 Stormy 的 INIT/CUTSCENE/START/递减/阈值/PASS/各分支，逐行 confirm；另用 S 源码公式算 Digger/Starfruit 的整数反例；全扫 W4 所有 `context.Cue` 与对应原版 `PlayFoley/PlaySample`，发现 MUTE_ON_PAUSE 缺口（F-05）。

### 1.2 状态矩阵：Stormy 计时器（逐项判定）

| 原版行为（Challenge.cpp） | 实现位置 | 结果 |
|---|---|---|
| InitLevel：state FLASH_2 / 100 + PlayFoley(RAIN)（117-129） | LevelRuntime.Stormy.cs:45-53；StormyNightRules.cs:74-78；Audio[rain] | PASS（结构、顺序；RAIN 的暂停静音另见 F-05） |
| AnimateBoard 在 aTimePanRightEnd-1000 / aTimePanLeftEnd（含 Dave 2500 shift → 5000/8500）重设 FLASH_2/310（CutScene 1262-1267） | StormyNightRules.cs:83-92；Advance.cs:139-142 | PASS（probe：5000→c309，6000 不触发，8500→c309，reset=2） |
| StartLevel：FLASH_1 / 400（200-204） | StormyNightRules.cs:94-99；Advance.cs:276-277 | PASS（BattleTick0=Flash1/400） |
| 每 tick --；paused：c==1 return；FLASH_1&&c==150→c=1 return，否则继续减 | StormyNightRules.cs:118-129；AdvancePaused() | PASS（规则/调用；真实暂停音频失败见 F-05） |
| c==300 且 FLASH_1/2 → THUNDER；c==150 且 FLASH_1/3 → THUNDER | StormyNightRules.cs:130-132；Audio[thunder] | PASS（probe：总 4 次，含 intro 2） |
| c==0：ZOMBIES_WON→c=150+Rand(-50..50)、FLASH_3；非 PLAYING→NORMAL/0；PLAYING 有 Yeti→150+[200..300]，否则 Rand(2)?400:750→150+[300,max]；state [1..3] | StormyNightRules.cs:136-159 | PASS（纯规则抽签顺序/端点）；Yeti 真实路径未接（F-07） |
| 战斗更新序：… UpdateGame(含 Spawning) → UpdateFog → Challenge.Update=Stormy→Rain→Conveyor… | Update.cs:62/68/93；Advance.cs:137-161 | FAIL：Conveyor 早于 Spawning；Rain 整段缺失（F-01/F-03） |
| DrawStormNight 分支（FLASH1 c<300 等）/ DrawStormFlash；黑 rect (-1000,-1000,2800,2600) | StormyNightRules.cs:161-217；LevelScene.Stormy.cs:112-129 | PASS（逐值；噪声 seed mMainCounter/6、0→4357、31bit%64 与 MTRand.cpp 一致） |
| DrawRain：63 远(100px,int)+63 近(×1.5)；相位 mEffectCounter % 100/20/161/33；aBoardOffsetX=mX/100*-100 | StormyNightRules.cs:219-255；LevelScene.Stormy.cs:78-105 | PASS（周期/数量/顺序/offset）；**近景取整 FAIL F-06** |
| UpdateRain：mRainCounter--；<0→3 个 reanim + 13 个 RNG；mRainCounter=RandRangeInt(10,20)（4826-4854） | **全仓库没有 UpdateRain / mRainCounter / rain splash / circle 实现** | **FAIL F-01** |

## 2. Findings（按严重度；原版证据→实现→复现→影响）

### F-01 [高][新] 4-10 整段 `UpdateRain` 未实现：缺少雨滴 reanim 和共享 RNG 消耗

- 原版 [S]：Challenge.cpp:1905-1908，在 `Challenge::Update` 中，UpdateStormyNight 之后、`if (mApp->mGameScene != SCENE_PLAYING) return` 之前，**只要 stormy（或 raining seeds）就调 `UpdateRain()`**；即 Intro 的 Challenge::Update（非 paused）也会执行。Challenge.cpp:4826-4854：`mRainCounter--`；`<0 && !IsBeforePreloading()` → 3 个 `AddReanimation`（REANIM_RAIN_SPLASH / RAIN_CIRCLE / RAIN_SPLASH）各带 RandRangeFloat pos(2)+RandRangeInt alpha+RandRangeFloat scale；最后一共 4 次随机区间（见 [S] 属性覆盖 bug）+ `RandRangeInt(10,20)`，合计每个周期 13 次 board RNG draw。Challenge.cpp:87 `mRainCounter=0`。
- 实现：`rg 'UpdateRain|mRainCounter|rain_splash|RAIN_SPLASH|RAIN_CIRCLE|rain_circle' src` 无命中（只有 DrawRain 绘制 126 瓦片）。`LevelRuntime.Update.cs:91-93` 只有 `UpdateStormyNightTick(paused:false)` 就结束这一函数；没有雨滴 reanim 事件、没有 counter、没有 RNG。`LevelRuntime.Stormy.cs` 全部成员也没有 rain counter。自审文档 docs/W4_LEVEL410_R141.md:78 已承认：“UpdateRain 的 rain splash/circle reanim ... 未实现”。
- 复现：用任一 seed（含 probe 默认 20261213）运行 4-10 Intro≥preload 后 ~1 tick，原版会在此开始 mRainCounter 从 0→-1 并抽 13 次；端口不抽。对照 R159 日志：全日志没有任何 rain splash/circle reanim；`_stormyStateCounter` 的 4 次 thunder 和 tick400 的随机落点完全是另一条 RNG 流（probe 还人为关了波次）。实际后果：同一 seed 下，从第一场雨开始，后续出怪行/种类、速度、传送带选牌、掉币都与原版不同。
- 严重度：**高**。直接违反 G2/G3（粒子/reanim、所有行为音效与 RNG 顺序）；修 F-02..F-06 不能把 4-10 判为等价。
- 修复方向：按 4 个 update 点接入 Rain：`mRainCounter` 构造=0；每 Challenge::Update 的非 paused 路径先 stormy 后 `UpdateRain`（intro 也走，受 `IsBeforePreloading` 限制；port 的 preload 对应阶段需要定界）；3 个 reanim 的 y 区间 90..240 / 290..410 / 450..580、x 40..740、alpha/scale 区间照 4831-4852，注意 [S] 的三个 `aSplashReanim` 赋值覆盖 bug（是 PvZ-Portable 本身写法，1.0.0.1051 未核 [O]）；最后一个 `RandRangeInt(10,20)` 必须与其它 board RNG 同一流。

### F-02 [高][新] Digger 的 IsWalkingBackwards 矩形镜像没有进入 hitbox / 索敌 / 快照

- 原版 [S]：Zombie.cpp:8305-8323 `GetZombieRect()` 先 `if (IsWalkingBackwards()) aZombieRect.mX = mWidth - aZombieRect.mX - aZombieRect.mWidth;`；Zombie.cpp:5081-5109 `IsWalkingBackwards` 对 Digger 的 **RISING(33)/STUNNED(36)/WALKING(37)** 为 true（5094-5100），mindcontrol 首行 true。Digger 数据 `mWidth=120, mZombieRect=(50,0,28,115)`（Zombie.cpp:168/359），故 36/37 的判定体是 **mPosX+42..70**，不是 50..78。项目自己的 docs/WORLD4_EVIDENCE_RESOLUTION.md:26 与 :430 也明确写了 `120−50−28=42 → mPosX+42..70`（并说 mower 因此不触发）。
- 实现：`src/Actors/ZombieAttackRules.cs:20-32` 的 `ZombieBodySpan.From` 只返回定义里的 Melee.bodyLeft/bodyWidth（Z_18 数据=50/28），没有 IsWalkingBackwards 镜像；`ActorSceneBridge.cs:1517-1528` 的 `MakeActorSnapshot` 直接 `ZombieBodySpan.From(state)` 写入 Body；`ActorSceneBridge.cs:985-987` 的 `TryGetZombieTargetInAttackSpan` 与 `Level/ActorSceneBridge.cs:1028` Use `snapshot.Body`/`other.State.X` 横向判定；`LevelRuntime.Update.cs:513` 的 `projectile.OverlapsZombieBody(snapshot.X, snapshot.Body)`；`Actors/World4SplitStar.cs:281-308` Starfruit 同用未镜像 Body。`World4Magnet.cs:144-150` 的 `GetZombieRect` 也未镜像。**全仓库 grep `BodySpanLeftOverride` 只有 Dolphin/Squash/车辆置值，没有任何 Digger 镜像或通用镜像。**
- 可复现反例 [P，源公式算术]：Starfruit P-30 种在 col0 X=40, row r（centerX=80），Digger 在 37 WALKING、X=9.5（自然可达：进 RISING 时 mPosX<10 且 RISING/STUNNED 的 ZombieNotWalking 不动 X）→ 原版 body 右缘 = floor(9.5)+42+28 = 79 < 80 → `FindStarFruitTarget` 的同行分支返回 true；实现右缘 = 9+50+28=87，不小于 80 → 不索敌。对任何从左侧飞来的 PEA/SPIKE/STAR：实现的可命中区间整体右移 8 px（等价地，应在 [42,70] 命中的弹丸在 [50,78] 才命中）。
- 影响：新角色 Digger 的 36/37 两个阶段（全图大部分时间都在 WALKING）的**所有弹丸命中、Cactus/SplitPea/Starfruit 索敌、爆炸/面积命中**都偏 8px；这是机制/手感/数值都可观察的差。测试 R151SplitStarDiggerProbe 只对 TUNNELING 状态发 PEA（不伤）和看走到 X 增大，未测 WALKING 的命中，故 32/0 绿灯不覆盖。
- 修复方向：At snapshot/body-span 入口（ZombieBodySpan.From 或 MakeActorSnapshot）按 IsWalkingBackwards 镜像 `bodyLeft = melee.Width - bodyLeft - bodyWidth`（对 Digger 33/36/37；还要考虑 mindcontrol）。同时核对 StarTargetRules 里 width 的原整型除法与镜像后的 right edge。注意该镜像只改变判定矩形的 X，不应改 actor.X。

### F-03 [中高][新] 传送带 `TickModeBattle` 早于 `UpdateWaves`，RNG 顺序与原版相反；R159 的 47/0 靠关掉波次才得到

- 原版 [S]：Board.cpp:5813-5815 `UpdateGame(); UpdateFog(); mChallenge->Update();`；UpdateGame 内 5682-5684 `mMainCounter++; UpdateSunSpawning(); UpdateZombieSpawning();`；Challenge::Update 1890-1908 先 UpdateStormyNight → UpdateRain → `if scene != PLAYING return` → 之后才是 UpdateConveyorBelt(1377-1405) 等。即同一 100Hz tick 内是 **波次出怪 → 天气 → 雨 → 传送带**。
- 实现：LevelRuntime.Update.cs:62 `TickModeBattle();`（内部 Modes.cs:152-156 调用 `_conveyor?.Tick()`）在 :68 `UpdateWaves();` 之前；天气 tick 在 :93 最后。即 **传送带选牌 → 波次 → 天气**。
- 复现/为何是真实冲突：4-10 的 `waves.firstCountdown=200` 与 `conveyor.startCountdownTicks=200` 同时从 BattleTick0 的 200 递减，到 **BattleTick200 两者同时到期**（首张卡与第一波）。真实新局会同时走两边；原版先花波次 RNG（选行/Initialize 的 variant/x/groan/speed、健康阈值/倒计时 rolls）再选第一张卡；端口先 `NextRandom(totalWeight)` 选卡再用后续 RNG 出第一波，同 seed 的第一波与首卡从此刻起都与原版不同。R159 在步进前把 `_waveCountdown` 设 10,000,000（R159World4Level410Probe.cs:225-226）——日志中没有 `LEVEL wave battle=` 行（我用 grep 确认）——所以它测的 CACTUS 首卡、tick400 的随机结果都只在“没有真实波次 RNG”的世界成立。
- 严重度：**中高**（RNG 等价/同 seed 序列；也是所有 conveyor 关的通用既定顺序差，4-10 是这轮新接入）。
- 修复方向：把 `TickModeBattle` 的 conveyor 部分移到 UpdateWaves/冰/fog 计数之后、天气 tick 之前（与 `Challenge::Update` 对齐；注意 `TickModeBattle` 也包含 WallnutBowling 等旧模式，别破坏旧关）；补一个“不关波次”的 tick200 对照断言。

### F-04 [中][新] Starfruit `FindStarFruitTarget` 的僵尸矩形漏了 altitude 与 BodyTopOffset（Pogo）

- 原版 [S]：GetZombieRect (Zombie.cpp:8305-8323) 的 `Offset(mX, mY + aDrawPos.mBodyY)`；`GetDrawPos` 的 `mBodyY=-mAltitude`（如 6008/6030/…），Pogo 的 `GetPosYBasedOnRow=-16`、Break 后 mZombieRect.mY=17（1423）。即跨行判断所需的 rect centerY = Y(含行位置) + 静态 bodyTop − altitude（Break 后再加 17）。
- 实现：World4SplitStar.cs:293 `var rectY = zY + (int)(z.Definition.Melee?.BodyTop ?? 0f);`，没有 `-z.Altitude`，也没有用 `z.BodyTopOffset`（PogoBreak=17）。对比同轮实现的 MagnetShroomRules.GetZombieRect (World4Magnet.cs:144-150)：`y = zombie.Y - zombie.Altitude + zombie.BodyTopOffset`。
- 可复算例子 [P，源公式]：P-30 在 col1 (X=120, fog row2 Y=250)，center=(160,290)。Pogo 在 row3 (Y=335)、X=300、state21 (HIGH_BOUNCE_1，speed 0，altitude 取 55；5=50·w+9 可达，counter≈51)，同旗标/可 Ground 命中。实现：rectY=335，centerY=392 → dx=197, dy=102 → angle=27.4°，落在相邻行 (20,40) 带内 → **返回 true**；原版：rectY=335−55=280，centerY=337 → dy=47 → angle=13.4° → **不在带内**（hitX 条件 336<160 也不成立）→ 不索敌。即原版不发射时星果会发射。altitude=40 时两端都 true（20.29°），0 时相同；差异只从 alt≳48 起出现。用的状态/高度均 Pogo 原版可达（state21 高度 50→最大 59；state27 高度 90→99）。
- 另同函数在其它行的 `dx/dy/time` 中用了不做镜像的 centerX（见 F-02），所以 Digger 的 leadX 也会偏。测试 W4SplitStarDiggerR150Tests 没有覆盖 altitude 或 walking Digger 的矩形。
- 严重度：**中**（只在跨行且目标带 altitude 时翻转开火决策；Pogo 是本轮新角色，频率不低）。
- 修复方向：StarTargetRules 用与原版 `GetZombieRect` 相同的 rect（BodyLeft/BodyWidth 镜像 + `Y − Altitude + BodyTopOffset`，整型截断）；同函数同行分支的 X 右缘也用镜像 rect。

### F-05 [中][新] 暂停没有静音 RAIN（MUTE_ON_PAUSE）；4-10 的雨在暂停菜单里继续播

- 原版 [S]：PvzpFoley.cpp:320-351 `GamePause(bool)` 对所有 flags 含 `FOLEYFLAGS_MUTE_ON_PAUSE`(bit2) 的 foley：entering pause → `aSoundInstance->Stop()`；leaving → `Play(true,false)` 重播。`FOLEY_RAIN` 的 local 1.0.0.1051 表 flags=0x05=LOOP|MUTE_ON_PAUSE（docs/AUDIO_W4_R141.md:32,50,117,119；FoleyCueTable.cs:107-110/217-223）。
- 实现：FoleyCueTable.cs:218-222 自认 “the MUTE_ON_PAUSE flag ... is not modelled by this project pause model yet”；`FoleyCueSpec` 没有该 flag；`LevelScene.SetPaused`（LevelScene.cs:5471-5510）只 `_audio.PlaySfx("pause.ogg")` / 关闭 click 并 `GetTree().Paused=true`，从未调 foley pause/stop；`LevelScene.cs:2930-2935` 暂停仅 `AdvancePaused(delta)` 推天气状态机。RAIN 是 Loop 行（FoleyCueTable:222），会一直 audible。
- 复现：4-10 Battle 中按暂停 → 原版 RAIN 停（恢复时重播），端口 loop 继续；GamePause 的同一 flag 也使 JACK_IN_THE_BOX（row14）等既有声漏掉。此条与 F-01 独立（即使 UpdateRain 未做，RAIN 已在 InitLevel 播了）。
- 严重度：**中**（可听；协议要求的 G3 暂停/恢复/音频全扫）。
- 修复方向：给 FoleyCueSpec 加 MuteOnPause，并在暂停/恢复入口对所有含该 flag 的类型执行 Stop / re-Play（只停 foley，不清槽位）；补 RAIN 的暂停实际音频/Cue 断言。

### F-06 [低][新] DrawRain 近景偏移丢失原版的 int 四舍五入；测试锁定错值

- 原版 [S]：Challenge.cpp:2821-2822 用 `PvzpAnimateCurve(0,161,(int)(aTime%161u),0,-100,CURVE_LINEAR)` 与 `(0,33,...)`，这是 **int 返回**的重载（PvzpCommon.cpp:381-384 → FloatRoundToInt，PvzpCommon.h:180：正数+0.5/负数−0.5 后截断）。远雨 2807-2808 也是 int 版，实现 Far 用 int 正确。
- 实现：Core/StormyNightRules.cs:228-232 的 `RainNearOffsetX/Y` 用 `AnimateCurveFloat`（未取整）返回 -0.6211/-96.9697；不是原版 -1/-97（t=1）。近景要乘 1.5，位置最大差 1.5 px；看起来小，但属“公式/常量逐项要原版”。`tests/PVZGodotZP.Core.Tests/W4Level410R141Tests.cs:238-239` 还明确断言 `-100f/161f`（错的），需要改期望。
- 复现 [P]：effectCounter=1：原版 `Round(-100/161)=-1`、`Round(-100/33)=-3`；端口 `-0.6211`/`-3.0303`；1.5×(hor*100+offX) 差 0.57px（Y 差 0.05px）；t=10 等同样每 tick 有 ≤1 int 差。
- 严重度：**低**（视觉，亚像素 ~0.6–1.5px）。
- 修复方向：RainNearOffset 两次都改用 `AnimateCurveInt`（注意 int 结果赋给 float）。

### F-07 [阻断][已知未闭] 4-10 重玩 Yeti/30 波仍未接入 LevelRuntime

- 原版 [S]：Board.cpp:611-615 非首轮冒险 +10 波（4-10→30）；:728-734 `aWave == mNumWaves/2`（=15）且 !mSawYeti → 把 YETI 放入 intro 波；Board.cpp:2391/2367 CanSpawnYetis。
- 实现：LevelRuntime.cs:149-158 只在 `ScaryPotterActive && chooserProfile.AdventureFinished` 回放 4-5 的 30 波；4-10 没有对应分支。`WaveReplayRules.BuildFinishedAdventureStormySchedule` 仅在本文件定义 + 测试出现（我 grep 过全部 src），`CanSpawnYetis` 只在 Core/测试/Almanac，不到 runtime。docs/W4_INTEGRATION_GATES_R141.md:151 与 W4_LEVEL410_R141.md:75 已记。
- 复现：用 AdventureFinished=true 的 profile 进 4-10（选关/直接构造 LevelRuntime）→ 日志 wave plan 仍为 20 波；没有 Yeti 波。原版该 profile 应为 30 波、w15 有 YETI。**这是用户可触发的重玩流程，不是缺测试。**
- 结论：**FAIL/发布阻断**，已知；未在 752aec6 中修复。

### F-08 [低][已知未闭] 进入 Battle 的 transition tick 天气少减 1 次（FLASH_1/400 比原版多保持一 tick）

- 原版 [S]：Board::Update 5715-5815，`mCutScene->Update()`（CutScene 1429 的 StartPlaying() 将 scene 置 PLAYING）之后同一 tick 继续走 UpdateGame→Challenge::Update→UpdateStormyNight（1712-1762 的 decrement 恰一次，400→399）。
- 实现：Advance.cs:124-125 `StartBattle()` 设在 switch 的 `case ReadySetPlant` 尾部；之后 :160 的 `IsStormyNight && Phase is Intro or …` 已经因 Phase=Battle 而 false；`UpdateBattle` 的 :93 本 tick 没跑。下一 Step 才 400→399。文档 W4_LEVEL410_R141.md:36 自认 “只差本移植既有 transition-tick 约定，探针按此断言”。R159 因此断言 BattleTick0=400、tick100=300（thunder 比原版晚 1 tick），并把它包装成通过。
- 影响：只差 1 tick（10 ms），但会平移整场雷声阈值/状态切换的相对时序；虽全项目通用，仍属与原版不等价，独立验证不能写成 PASS。**不单独阻断但必须记账**。

## 3. 明确验过（PASS）的小项，以及仍不能覆盖的

已验 PASS：
- Stormy 纯规则：Step 的暂停特判/阈值/零分支抽签顺序与端点（StormyNightRules.cs:107-159 vs Challenge.cpp:1712-1762）；FlashFor/DrawStormNight 派发；FlashNoise 的 MTRand 0→4357、seed=mMainCounter/6、NextNoAssert(64) 31-bit（对照 MTRand.cpp:115-177）；AnimateCurve 的 FloatRoundToInt 语义；远雨 63 张 9..1×7..1 顺序与 offset 取整；近雨 63 张 ×1.5 的坐标与周期（除 F-06 的取整）。
- 数据：4-10 v3 读取、conveyor8 池权重 25/10/5/5/15/25/5/10、LILYPAD ramp 0..18→1、crowd>=3→5 / >=4→1、lastCardHalfWeight、间隔 400/425/500/1000、start 200、capacity10；首轮 20 波 flags[9,19]×3、first 200、w10=12/w19=8（去掉了首轮 Yeti 预算）；reward seed Cabbage（非银奖杯，见 doc 更正）；CABBAGE 奖励路径 [S] 复核（LawnApp 1302-1326、Zombie 7193-7230、GetAwardSeedForLevel 2242-2260 → 32）。
- 4-1..4-9 数据形状/波次预算等有 W4_LEVEL4x 文档与 probe 绿；但其中“未证”项（整关 E2E、真实 Pogo 首现、4-6 波 6 Digger 实际出怪、4-9 note4 等）我**没有重复跑**，仍在未证。
- 4-10 首次通关的 FINAL_SEED_PACKET→Award→5-1 路由、ZOMBIES_WON→FLASH_3 的 11000ms、midlevel resume、rain 逐像素、全语言/HD 等：本席未验（集成报告已列为未证）。

仍不能覆盖（所以不是“通过”）：
- [O] 1.0.0.1051 未反编译 UpdateRain / IsWalkingBackwards / GetZombieRect / MUTE_ON_PAUSE / rain 取整等；本报告这些按项目现有 [S] 证据口径判定。尤其 [S] 的 UpdateRain 三行属性覆盖疑似 port bug（docs/WORLD4_EVIDENCE_RESOLUTION.md:823），需要 [O] 决断。
- 没有做实际听音（runner 用 --mute，本席无音频输出验证）；音频结论基于调用路径/CueLog 与源码，不是“听到/没听到”。
- 没有逐帧看 4-10 全动画/截图、没有 16:9 除 R159 之外的视觉核对（那是第二席）；没有玩完整 20 波通关/Yeti/奖励 E2E。
- 没有跑全部旧 R-probe、golden、validate-data/selftest（本轮只复跑 Core 全量与 R159 新 seed 双窗）；本席结论不替代其他两席。

## 4. 后记：必须修什么后才能谈“通过”

1. 先修 F-01 的 UpdateRain（含 RNG）与 F-03 的 tick 顺序；否则同 seed 对照在所有后续结论（出怪/卡/掉币/天气分支）上不成立。2. 修 F-02 的 Digger 镜像矩形（并让它进 snapshot 与所有 body 使用点）。3. 修 F-04 的 Starfruit 矩形 altitude/BodyTopOffset。4. 修 F-05 暂停 RAIN。5. 修 F-06 取整、改 W4Level410 测试期望；6. 接 F-07 Yeti 重玩（含 30 波、index15、preview/candidate 的 18）和 F-08 的 transition tick（至少明确记录为与源不等价）。修完需要重新做三遍独立验证，不能只重跑本席。
