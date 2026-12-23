# W4 独立验证 #2 — 原版等价 / 机制 / 音频派（R141）

> Timeline：tree=tree-cfd2d76d909797a1；task=independent-review（本席=原版等价/机制/音频派，成员 w4-review2-mechanism）
> 项目：D:/all/项目/PVZGodotZP；审计快照 HEAD=48e89b3354f351f4e9735d0f33cbac0913806c75。开始时 `git status --porcelain` 为空；结束时仅新增本报告这一未跟踪文件（无 production/test 改动）。
> 日期：2026-12-24（+08:00）。只读审计：未改 production/test、未 commit；只新增本报告。
> 证据口径沿用第一轮：[S]=PvZ-Portable d8be0dc `src`（GOTY 口径）；[O]=EN 1.0.0.1051 直接证据；[P]=本席实跑/复算。未做 [O] 反编译的项目仍按 [S] 判，但如实标 [S]-only。

## 0. 结论（先给 lead）

**FAIL —— 第二轮发现 1 个新的、可确认的修复实现错误（N-01），另有 1 个低置信 [S]-only 的新差异（N-02）；上一轮 F-07 仍未修、F-08 只补了天气块。**

- **N-01（中）[新] `Challenge::UpdateRain` 的 `aSplashReanim` 覆盖写落点做错了。** [S] 里 `aSplashReanim` 只在 4833 赋值一次（第一张 splash），此后 4841/4848 两次写都落在**第一张 splash** 上；最后一次（第三组）的 alpha3/scale3 才是第一张 splash 的最终值，第三张 splash 与 circle 保持默认 255/1.0。实现却把 alpha2/scale2 给第一张、alpha3/scale3 给第三张（`StormyNightRules.cs:303-328`），并把错误期望写进 Core 测试与 R159 探针（`W4Level410R141Tests.cs:282-287`、`R159World4Level410Probe.cs:199-202`、`:417-422`）。**RNG 13 抽本身是对的，但每次雨滴 spawn 的两张 splash 的 alpha/scale 与原版不符；本轮回跑的 57/0 和 1811/0 恰好因为断言锁错值而发现不了。** 详见 §2.1。
- **N-02（低）[新][S-only，未真窗复现] Intro 里按 ESC 暂停现在会静音 RAIN（及 foley_digger），而 [S] `Board::Pause` 在 `SCENE_LEVEL_INTRO` 进入暂停时不调用 `GamePause`。** 端口允许 Intro ESC 暂停（`LevelScene.cs:3959-3964`）并 `GetTree().Paused=true`（:5495-5496），`AudioDirector` 的 Always `_Process` → `SyncTreePause` → `SyncFoleyPauseState(true)` → `MuteOnPauseFoley`（:1041-1043、:1260-1266、:1908-1957）对所有暂停生效，于是把原版在 Intro 暂停时仍应继续的 RAIN 停掉。未写探针实测；且 [O] 未核 `Board::Pause` 的 Intro 跳过条件，需 lead 复核后再定是否阻断。详见 §2.2。
- 除 N-01/N-02 外：上一轮机制席的 F-01（RNG/调用点/preload/时长）、F-02（live 33/36/37）、F-03、F-04、F-05（Battle 的 RAIN）、F-06、F-08（天气计数）、BACK_PEA×Torchwood、视觉 F1/F2 均已修并可复核；**F-07 仍未接（发布阻断）**，F-08 的 UpdateGame/conveyor transition tick 仍晚 1 tick（文档已承认）。

## 1. 本席实际跑了什么（全部新 tag、新 appdata，不复用旧日志）

| 项 | 命令/参数 | 实测结果 | 日志 |
|---|---|---|---|
| 基线 | `git status --porcelain; git rev-parse HEAD` | 0 行；`48e89b3354f351f4e9735d0f33cbac0913806c75` | — |
| Build | `dotnet build PVZGodotZP.csproj --nologo -v q` | 成功，0 warning / 0 error，3.55s | 本会话 stdout |
| Core 全量 | `dotnet test tests/PVZGodotZP.Core.Tests/PVZGodotZP.Core.Tests.csproj --nologo -v q` | `已通过! - 失败: 0，通过: 1811，已跳过: 0，总计: 1811，持续时间: 14 s`，exit 0 | 本会话 stdout |
| R159 4:3，**新 seed 424242** | Godot 真窗 800x600，`--scene=res://src/Dev/R159World4Level410Probe.tscn --out=runs/r2mech_r159_s424242_43 --tag=r2mech_r159_s424242_43 --locale=en --lang=en --seed=424242`（与 runner 同环境：独立 APPDATA/LOCALAPPDATA/TEMP、music/sfx=0、acceleration3d=true、widescreen16x9=false、--mute） | `R159 STORMY410 SUMMARY ... pass=57 fail=0 seed=424242 wide=False`，exit 0，4498ms | `D:/all/项目/DSH工作区/runs/r2mech_r159_s424242_43/run.log` |
| R159 16:9，同 seed | 1280x720，`--wide=1`，其余同上 | `... pass=57 fail=0 seed=424242 wide=True`，exit 0，5444ms | `.../runs/r2mech_r159_s424242_169/run.log` |
| R151 4:3 | 800x600，`res://src/Dev/R151SplitStarDiggerProbe.tscn` | `R151 SUMMARY pass=39 fail=0 ... wide=False`，exit0 | `.../runs/r2mech_r151_43/run.log` |
| R151 16:9 | 1280x720 | `R151 SUMMARY pass=39 fail=0 ... wide=True`，exit0 | `.../runs/r2mech_r151_169/run.log` |
| R141Fog 4:3 | 800x600，`res://src/Dev/R141FogProbe.tscn` | `R141 SUMMARY pass=67 fail=0 ... wide=False`，exit0 | `.../runs/r2mech_fog_43/run.log` |
| R141Fog 16:9 | 1280x720 | `R141 SUMMARY pass=67 fail=0 ... wide=True`，exit0 | `.../runs/r2mech_fog_169/run.log` |
| R140 旧传送带关（3-10）4:3/16:9 | `res://src/Dev/R140PoolConveyorProbe.tscn` | 两窗均 `pass=12 fail=0 seed=20261213`，exit0 | `.../runs/r2mech_r140_43/run.log`、`.../r2mech_r140_169/run.log` |

- runner `work/r142-chooser-rerun.ps1` 没有 `--seed` 参数，因此新 seed 的 R159 由我按 runner 同一环境/参数直接起 Godot console exe（新增 `--seed=424242`）；R151/R141Fog/R140 也用同一自制调用（新 tag、新 appdata）。所有 window 都真窗（非 headless），日志有 `real window` PASS。
- 新 seed 确实改变了实际内容：`LEVEL wave plan pregenerated seed=424242 mode=Points waves=20 counts=[3,3,2,4,2,6,4,6,4,10,5,4,6,6,7,7,8,8,7,19]`；street preview `18/18`、`entries=[Z_01x7,Z_02x3,Z_03x3,Z_11x1,Z_16x1,Z_17x1,Z_18x1,Z_19x1,Z_20x0]`；首张卡 `LEVEL conveyor add card=PUMPKIN ... nextCounter=400`（与默认 20261213 的 CACTUS/18/18 组合不同）。
- 双窗一致性：R151 digest 两窗相同 `tick=881 spX=200 spMuzzle=61.6 frontHealth=0 backHealth=0 starX=280 diggerX=100 diggerState=37`；Fog `scene-battle F4C94990584C30EA` / `after 680669F1E4DD841E` 两窗相同，battle `offsetBits=1015545856 left=5`（16:9 rootX=133 仅呈现平移）。

### 1.1 R159（新 seed）里与此轮复核直接相关的实测值

- tick1：`mRainCounter=0→-1`、`spawns=0 skips=1`、stormy 100→99；tick2：`spawns=1`、`RNG13`、3 个 effects/3 个视觉节点，counter=19。
- Intro Timeline6000：`stageCam=380.000 boardMx=-380.000 offset=300 expected=300`；spawns>1 且 effects>0。
- BattleTick0：`state=Flash1/399 wcd=200/200 cards=0 belt=200`（transition tick 天气已减一次）。
- BattleTick99/100：counter 300 触发战斗雷#1（总3），tick100 counter299（Flash1 time149 max255）；tick200 counter199、waveIndex=1、cards=1、belt=400。
- **F-03 实测 trace**（BattleTick200）：`[rain@1,rain@13,rain@29,rain@40,rain@53,rain@64,rain@79,rain@99,rain@118,rain@135,rain@151,rain@165,rain@186,rain@198,wave0@200,conveyor:PUMPKIN@200]` —— 波次先于传送带，且 rain 已真实消耗 RNG（不再关波次）。
- F-05：暂停前 RAIN(49) loop voice `Playing=true`；`SetPaused(true)` 后 2 帧 `Playing=false`、`PausedForGamePause=true`、`Sounded=true`、`PauseCandidate=false`，`Tick/BattleTick 不动`；`SetPaused(false)` 后同槽 `Playing=true`。暂停时 `AdvanceRuntime(0.01)`×10 使 stormy 400→390 而 BattleTick/Tick 不动，Flash1/150→1 特判成立。
- F-06 纯规则断言在 `R159 PASS F-06 ...` 内：`nearX1=-1 nearY1=-97 nearX80=-50 nearY16=-52 tile63=(-1.5,-145.5)`。

## 2. 新发现（file:line → 原版证据 → 复现 → 影响 → 修复方向）

### 2.1 N-01 [中][新] UpdateRain：`aSplashReanim` 的最后一次覆盖写落点错（第一张 splash 应拿 alpha3/scale3；第三张 splash 应保持默认）

- **原版 [S] 证据** `D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src/Lawn/Challenge.cpp:4826-4854`：
  - `:4833` `Reanimation* aSplashReanim = mApp->AddReanimation(aPosX, aPosY, ..., REANIM_RAIN_SPLASH);`（**全函数唯一一次给 `aSplashReanim` 赋值**）
  - `:4834-4836` 第一组 alpha1/scale1 → 第一张 splash；
  - `:4840` 新建 circle，**返回值被丢弃**；`:4841-4843` `aSplashReanim->...` 仍是第一张 splash → 被 alpha2/scale2 覆盖；
  - `:4847` 新建第三张 splash，**返回值被丢弃**；`:4848-4850` `aSplashReanim->...` 仍写第一张 splash → **最终被 alpha3/scale3 覆盖**；
  - circle 与第三张 splash 从未拿到颜色/缩放覆写，保持 `Reanimation` 默认 `mColorOverride=Color::White(a=255)`、`mOverlayMatrix=identity(scale 1)`（`Reanimator.cpp:316-340、1122-1132`；`OverrideScale` 只写 overlay matrix，默认是 identity）。
  - 13 个 RNG draw 的顺序/次数不变：x1,y1,a1,s1 / x2,y2,a2,s2 / x3,y3,a3,s3 / nextCounter。
- **实现**：`src/Core/StormyNightRules.cs:303-305` 注释写“group 1 ends up with alpha2/scale2”，并在 `:322-327` 返回 `Reanim[0]=(x1,y1,alpha2,scale2)`、`[1]=(circle,255,1)`、`[2]=(x3,y3,alpha3,scale3)`。**正确应为 `[0]=(x1,y1,alpha3,scale3)`、`[1]=circle 255/1`、`[2]=(x3,y3,255,1)`。** alpha1/scale1、alpha2/scale2 只被 RNG 消耗，不再落到任何 reanim 上是 [S] 的真实结果。
- **被锁进测试/探针的错期望**（所以门禁绿不反证）：`tests/PVZGodotZP.Core.Tests/W4Level410R141Tests.cs:282-287` 断言 `roll.Reanims[0].ColorAlpha==alpha2/scale2`、`[2]==alpha3/scale3`；`src/Dev/R159World4Level410Probe.cs:199-202` 断言 `effects[0].ColorAlpha in 50..150`、`effects[2].ColorAlpha in 100..200`；同文件 `:417-422` 也重复了“alpha2/scale2 on splash1”。
- **复现（本席新 seed 424242 R159 日志实值）** `runs/r2mech_r159_s424242_43/run.log`：
  - `LEVEL rain reanim add Rain_splash serial=1 x=629.88 y=115.55 alpha=62 scale=0.965 frames=8`
  - `LEVEL rain reanim add Rain_circle serial=2 x=579.12 y=400.94 alpha=255 scale=1.000 frames=19`
  - `LEVEL rain reanim add Rain_splash serial=3 x=459.26 y=572.46 alpha=167 scale=0.972 frames=8`
  - 按源：serial1 的最终值应是 **alpha=167 / scale=0.972**（第 3 组覆盖写），serial3 应是 **alpha=255 / scale=1.000**，circle 255/1.000 不变。当前实现让第一张用 62/.965、第三张用 167/.972。
- **影响**：每个 UpdateRain 周期（计数器 10..20 tick）的两张 splash 的透明度/缩放都不对：第一张该在 100..200 alpha 区间却落到 50..150（只有 100..150 一段碰巧重叠），第三张原版不应有随机透明/缩放却被改了；这是 G3 “逐项原版常量/函数” 的违例。**未改变 RNG 流（13 draw 正确）与 counter/生成节奏**，所以不是 F-03 类的玩法分叉；但属于“修复实现错误”，且把错误值写进了 Core 测试与探针。
- **修复方向**：只改 `RollRainSpawn` 的返回值（[0] alpha3/scale3；[1] 255/1；[2] 255/1），保留全部 13 次 draw 和消耗的 alpha1/scale1/alpha2/scale2；同时改 `W4Level410R141Tests.cs:282-287`、`R159World4Level410Probe.cs:199-202/417-422` 的期望（并重跑 R159 双窗、Core）。此外 `docs/W4_LEVEL410_R141.md:109` 和 `docs/WORLD4_EVIDENCE_RESOLUTION.md:550` 的描述也要更正（后者只写到第 2 组覆盖，漏了 4848-4850 的第二次覆盖）。[S] 该覆盖本身是 PvZ-Portable 的写法，1.0.0.1051 未反编译核（见 §5），但“忠实 [S]”必须在这一点上按 4848-4850 的最终值。

### 2.2 N-02 [低][新][S-only，未真窗复现] Intro 中 ESC 暂停会把 RAIN/foley_digger 静音，而 [S] Board::Pause 在 SCENE_LEVEL_INTRO 进入暂停时不调用 GamePause

- **原版 [S]** `Board.cpp:4676-4691`：`if (!thePause || mApp->mGameScene != GameScenes::SCENE_LEVEL_INTRO) { GamePause(thePause); GameMusicPause(thePause); }`。即：**在 Intro（scene 仍是 SCENE_LEVEL_INTRO）按暂停时，只暂停音乐，不调用 foley 的 GamePause**；RAIN（InitLevel 起播）、sod 的 foley_digger 等 `MUTE_ON_PAUSE` 类型继续响；退出暂停时 `GamePause(false)` 也不会 Play（因为 `mPaused` 未置位）。
- **端口路径（可达）**：`LevelScene.cs:3959-3964` 明确允许 `Phase==Intro && DaveCanPause` 时 ESC `SetPaused(true, dialog:false)`；`SetPaused` :5476-5478 放行 Intro，:5495-5496 设 `GetTree().Paused = paused`。`AudioDirector` 是 `ProcessMode.Always`（:1024），`_Process` 每帧 `SyncTreePause()`（:1041-1043 → :1260-1266），从而 `SyncFoleyPauseState(true)`（:1908-1918）→ `MuteOnPauseFoley`（:1938-1957）对 `FoleyCueTable.IsMuteOnPauseType` 的 audible candidate 一律 `Stop()`；暂停进入后在 Intro 就会把 RAIN（`FoleyCueTable.cs:226`）与 foley_digger（:197）停掉，恢复时 `ResumeOnPauseFoley` `Play()` 从头重播。
- **复现（静态路径，未写探针）**：4-10 等有 Dave 的关卡进入 Intro（Dave 出现后 `DaveCanPause=true`，`LevelRuntime.Dave.cs:190-191`）→ ESC 暂停 → 等一帧 AudioDirector 处理 → RAIN slot `Playing=false`、`PausedForGamePause=true`（与 R159 在 Battle 暂停时观察到的状态相同，只是现在发生在 Intro）。R159 只在 BattleTick399 测过暂停，不覆盖 Intro。
- **置信度**：`Board::Pause` 的 Intro 特判来自 [S]；端口 r65 的 Intro ESC 暂停注释（`LevelScene.cs:3961` “Esc in the ordinary intro opens the pause menu”）来自更早的 [O]/实机依据，二者可能版本口径不完全一致。 **我没有 [O] 反编译 1.0.0.1051 的 Board::Pause 来确定它是否有同一特判**，因此标 [S]-only；若 lead 以 [S] 为准，这是 F-05 修复引入的一个新音频差异（且影响 sod loop 的 foley_digger）。
- **修复方向**：让 `SyncFoleyPauseState(true)`/GamePause 等价物在 `Phase==Intro`（对应 source scene==INTRO）进入暂停时不执行 MuteOnPause（音乐仍照旧暂停）；或让 Intro 的 SetPaused 不触达 foley pause 生命周期。补一条 Intro 暂停→RAIN 仍在播/恢复不重启的断言（先以 [O] 确认 Board::Pause 特判）。

## 3. 上一轮问题逐项复核（修复正确性）

| 上轮项 | 本轮结论 | 关键证据 |
|---|---|---|
| F-01 UpdateRain | **主逻辑已修，alpha/scale 映射仍错（N-01）** | 调用点/13 draw/preload gate/12fps×8/19/暂停不 decrement 见 §3.1；映射见 §2.1 |
| F-02 Digger 镜像 | **已修（live 阶段）**；dying `mHasObject` 分支仍未建模（残余，§5） | §3.2 + R151 双窗 39/0 |
| F-03 conveyor 顺序 | **已修** | §3.3 + 新 seed trace + R140 双窗 |
| F-04 Starfruit altitude rect | **已修** | §3.4 + R151 真窗 `reach=True withAlt=False control=True` |
| F-05 MUTE_ON_PAUSE | **Battle RAIN 已修**；其它 4 类仅代码/flag；Intro 暂停产生 N-02 | §3.5 + R159 真窗 bank/voice 断言 |
| F-06 int 取整 | **已修**，测试同步更正 | §3.6 |
| F-07 Yeti 重玩 | **仍未修（发布阻断）** | §5.1 |
| F-08 transition tick | **天气块已补**（400→399，thunder 提前 1 tick 对齐）；UpdateGame/conveyor 仍晚 1 tick（文档承认） | §3.7 |
| BACK_PEA×Torchwood 死分支 | **已修** | §3.8 + R151 真窗 |
| 视觉 F2（rain boardOffset 漏 pan） | **已修** | §3.9 + R159 双窗 |
| 视觉 F1（16:9 雾右缘）+ fog_.jpg alpha | **已修** | §3.10 + R141Fog 67/0 双窗 |

### 3.1 F-01：UpdateRain 的调用位置、RNG、preload、寿命（除 N-01 外均正确）

- [S] `Challenge.cpp:1890-1908`：`UpdateStormyNight()` → 若 paused 返回（1895-1903，**暂停不跑 UpdateRain**）→ `UpdateRain()`（1905-1908）→ `if (scene != SCENE_PLAYING) return;` → 更后面才是 `UpdateConveyorBelt()`（1913）。
- 端口 `LevelRuntime.Advance.cs:165-178` 在每非暂停 Step 末尾、fog 之后按 `UpdateStormyNightTick → UpdateRainTick → (ranBattleStep && Phase==Battle) TickConveyorAfterWaves` 调用；house-entry 分支 `:63-66` 也调 stormy+rain（对应 SCENE_ZOMBIES_WON 仍跑 Challenge::Update）。`UpdateRainTick`（`LevelRuntime.Stormy.cs:107-147`）先 `--_rainCounter`，`>=0` return，`<0 && !IsRainBeforePreloading()` 才 `RollRainSpawn(_rng)`（**同一个共享 `_rng`**，13 draw），再 `_rainCounter=NextCounter`。暂停路径 `AdvancePaused`（`LevelRuntime.Stormy.cs:251-256`）只 `UpdateStormyNightTick(paused:true)`，不调 rain（与 [S] 一致）。
- preload：[S] `CutScene.cpp:1373-1379` 在 `mBoardUpdateCounter<=1`（第一次 Board::Update 后为 1）不 `PreloadResources`；端口 `IsRainBeforePreloading => Phase==Intro && Tick<=1`（`LevelRuntime.Stormy.cs:92-98`）。新 seed 实测 tick1 `counter=-1 skips=1 spawns=0`，tick2 `spawns=1 counter=19`。`mRainCounter` ctor=0：[S] Challenge.cpp:87；端口默认 0，R159 boot 断言 0。
- 3 张 reanim：位置 (x1,y1,90..240)/(x2,y2,290..410)/(x3,y3,450..580)、circle/splash/splash 顺序与实现一致；**alpha/scale 映射错见 N-01**。
- 动画寿命：`AdvanceRainEffects`（`LevelRuntime.Stormy.cs:149-166`）在 `Advance.cs:38-42` 于 Tick++ 后、house-entry/UpdateBattle 前推进——对应 [S] `EffectSystem::Update`（Board.cpp:5760）早于 `Challenge::Update`（5815）；新 spawn 本 tick 不推进。`0.01*12/frames` 对应 `Reanimation::Update` 的 `SECONDS_PER_UPDATE*mAnimRate/mFrameCount`（Reanimator.cpp:427-435，mAnimRate=definition fps）。本席核了本地 EN 资产 JSON：`Rain_splash.json` `format.fps=12.0, timelineFrames=8`（1 track 8 keyframes，max frame 7）；`Rain_circle.json` `fps=12.0, timelineFrames=19`（3 tracks，keyframes 稀疏、max frame 17）。R159 日志 `frames=8/19`。`REANIM_PLAY_ONCE` 到 1.0 即 mDead（Reanimator.cpp:448-455），Draw 对 mDead 提前 return（:931-933），所以端口在 `AnimTime>=1` 同 tick 从列表移除不早不晚。
- **仅 [S]**：`Challenge.cpp` 的 `aSplashReanim` 覆盖 bug 本身未获 [O]；若 1.0.0.1051 不是这个写法，N-01 的“正确值”也要跟着 [O] 改。但按项目 [S] 口径，当前实现仍错。

### 3.2 F-02：Digger IsWalkingBackwards 镜像进共享 body span

- [S] `Zombie.cpp:5081-5109`（mindcontrol 首行 true；DIGGER RISING/STUNNED/WALKING true）、`8305-8323`（`aZombieRect.mX = mWidth - rect.mX - rect.mWidth`）。Digger `mWidth=120, body=(50,28)` → 42..70。
- 端口 `ZombieAttackRules.cs:29-44` 在 `ZombieBodySpan.From(ActorInstance)` 统一镜像（`width - left - width`，width 取 `Melee.Width`），`IsWalkingBackwards` 委托 `DiggerComponent.IsWalkingBackwards`（`World4Digger.cs:147-150`：MindControlled 或 Digger 33/36/37）；`IActorHost` 的三处 legacy 几何回退改为 `BodyForTarget`（:`127、241、263`），`ZombieMeleeRules.HorizontalOverlap`（`NightPlantComponents.cs:582-589`）、`SquashTargetRules` 的朝向/lead、`StarTargetRules` 共用同一 predicate；`ActorSceneBridge.MakeActorSnapshot` 走 `From(state)`（:1519、:1573）。
- 本轮 R151 双窗 39/0 有真窗断言：`F-02 real PEA at X=108 right edge 148 hits only the mirrored Digger body (left 142); helmet 100->80, body 270`；`DIGEST` 两窗一致；Core 1811/0（W4SplitStarDiggerR150Tests 17 facts）。**TUNNELING 及 WALKING_WITHOUT_AXE 不镜像**的负例也被新单测覆盖（与 [S] 一致：WALKING_WITHOUT_AXE 不在 5094-5099 列表）。
- 残余：`Zombie.cpp:5100-5102` 的 `DYING/BURNED/MOWERED → return mHasObject` 没有进 `DiggerComponent.IsWalkingBackwards`；端口死亡时只设 `ActorPhase.Dying` 不清 Digger State，若在 TUNNELING（32）时被打死且仍有斧，源会 true、端口为 false（影响濒死单位的几何命中，低概率、玩家不易察觉）。建议在 `IsWalkingBackwards` 加 dying 分支（以 mHasObject/axe 状态为准）。

### 3.3 F-03：传送带顺序

- [S] `Board.cpp:5813-5815` `UpdateGame(); UpdateFog(); mChallenge->Update();`；Challenge::Update 内 1890-1916 为 stormy→rain→conveyor。端口 `LevelRuntime.Update.cs:62` 只 `TickModeBattle()`（Modes.cs:152-155 现只 `_boardMode.Tick()`）；`Advance.cs:177-178` 在 `UpdateFogGridStep`/stormy/rain 之后 `TickConveyorAfterWaves()`（Modes.cs:165-168 `_conveyor?.Tick()`）。
- 新 seed 实测（不再 SetField 关波次）：BT0 waveIndex0/wcd200/cards0/belt200 → BT200 waveIndex1、cards1（PUMPKIN）、belt400、Stormy199，trace 里 `wave0@200` 在 `conveyor:PUMPKIN@200` 之前（见 §1.1 全文）。R159 不再有把 `_waveCountdown` 设 1e7 的那段（本轮 grep 了文件，没有 `10_000_000`/`SetField(..."_waveCountdown"`）。
- 回归：另一条旧传送带关 3-10 的 `R140PoolConveyorProbe` 两窗 12/0（首卡 BT200、第二张 BT600、HUD slide BT2260 等旧断言仍过）。**没有**跑 R60 bowling/其它非 conveyor 大套件（本席时间/范围，见 §5）。

### 3.4 F-04：Starfruit rect 的 altitude 与 BodyTopOffset

- `World4SplitStar.cs:285-293`：body span 已是镜像；`rectY = (int)(Melee?.BodyTop ?? 0f) + (int)(z.Y + z.BodyTopOffset - z.Altitude)`，centerY 用 `rectY + (int)115/2`；与 [S] `GetZombieRect`（`Rect` int 截断，`mBodyY=-mAltitude`；PogoBreak `mZombieRect=17`）一致。
- R151 双窗实测：`F-04 real 4-1: P_30 col1/row2 center(160,290) vs Pogo row3 X300 Y335 alt55 -> rectY 280 centerY 337 angle 13.4 => no target; alt0 => target | reach=True withAlt=False control=True`。Core `StarTargetRules` 新反例覆盖相同值。

### 3.5 F-05：MUTE_ON_PAUSE

- [S] `PvzpFoley.cpp:320-351` 对所有 flags 含 bit2(0x04) 的类型，enter pause → `mPaused=true; mPauseOffset=0; Stop()`，leave → `Play(isLooping,false)`。`PvzpFoley.cpp` 里 flags & 4 的只有：JACKINTHEBOX(47, 7)、DIGGER(66, 7)、RAIN(82, 5)、GRAVEBUSTERCHOMP(87, 4)、DANCER(133, 6)。
- 端口 `FoleyCueTable.cs:197,219,226,248,276` 给 jackinthebox / foley_digger / rain / gravebusterchomp / dancer 加 `muteOnPause: true`（与 local 1.0.0.1051 rows 14/33/49/54/100 相符）；`IsMuteOnPauseType` :303-307；`AudioDirector.cs:1908-1928` 在 pause 边界先 MarkPauseCandidates 再 MuteOnPauseFoley；`MuteOnPauseFoley` :1938-1957 仅对 `IsSounded && IsPauseCandidate` 的槽 Stop 并清 PauseCandidate、置 PausedForGamePause；`ResumeOnPauseFoley` :1959-1974 对仍 Sounded 的槽 `Play()`。pool 槽复用/停止/释放时清 flag（`:158、1799、1853、2094、2131` 等）。
- 本轮 R159 真窗（非静音实际播放流，只 --mute，bank 状态真实）：暂停前 `slot0 Playing=true`；`SetPaused(true)` 后 `Playing=false, PausedForGamePause=true, Sounded=true, PauseCandidate=false`，游戏 Tick/BattleTick 不因暂停帧移动；`SetPaused(false)` 后 `Playing=true` 且 flag 清。**只有 RAIN 有真窗断言**；jack/foley_digger/gravebusterchomp/dancer 只核了 flag/代码（实现者报告也如此）。`PausedForGamePause` 未进 midlevel 存档（文档已记）。
- Intro 暂停的新差异见 N-02。

### 3.6 F-06：DrawRain 近景 int 取整

- 端口 `StormyNightRules.cs:255-261` 改用 `AnimateCurveInt`；`AnimateCurveInt`（:195-203）语义 = `FloatRoundToInt`（正数 `(int)(x+0.5)`、负数 `(int)(x-0.5)`），与 [S] `PvzpCommon.cpp:381-384` + `FloatRoundToInt` 一致。R159 断言 `RainNearOffsetX(1)=-1, (80)=-50, (160)=-99; Y(1)=-97,(16)=-52,(32)=-3; tile63=(-1.5,-145.5)` 通过。Core 旧错的 `-100f/161f` 期望已改（W4Level410R141Tests.cs:238-244 左右）。

### 3.7 F-08：transition tick

- `Advance.cs:172-176` 在 `StartBattle()` 设 `Phase=Battle` 的同一 Step 末尾仍跑 `UpdateStormyNightTick(false); UpdateRainTick();`，所以 `BattleTick0` 的 stormy 是 `Flash1/399`（R159 实测），thunder 在 BT99（counter300）出现，较上轮提前 1 tick，与 [S] transition tick 的 Challenge::Update 对齐。
- **残留仍在**：同一 transition tick 没有跑 `UpdateGame`（waves/sun 的 countdown 第一次减）与 conveyor；因此 RT 的 wave0/首卡仍在 BT200，而 [S] 在 transition tick 已经把 200→199，首波/首卡会在 T0+199。`Advance.cs:165-171` 注释和 `W4_LEVEL410_R141.md:113` 已承认“只补 Challenge 天气块”。这是一 tick 的既有 transition 约定残余，不是新回归，但严格等价仍未闭合。

### 3.8 BACK_PEA×Torchwood

- [S] `Plant.cpp:1378-1403` UpdateTorchwood 按 `mProjectileType==PEA/SNOWPEA`（不看 motion）；`4744-4747` SplitPea 副头只是同一 PROJECTILE_PEA 的 `MOTION_BACKWARDS`；`ConvertToFireball` 1199-1221 对 backwards 额外 +80 X 与 OverrideScale(-1,1)。
- 端口 `BattleProjectile.IsTorchwoodPeaType`（PeaProjectile=true、SnowPea/Spike/FirePea=false；`FirePeaProjectile.cs:31-32`、`BattleProjectiles.cs:274-275,391,421`）；`ApplyTorchwoodConversion`（`LevelRuntime.World3R118.cs:66-107`）`isPea=projectile.IsTorchwoodPeaType`、`isSnow=id or SnowPeaProjectile`；`ConvertTo`（BattleProjectiles.cs:199-217）对 `Motion==Backwards && Family==Fireball` 产生 `BackwardsFirePeaProjectile`；`FirePeaProjectile.ReanimOffsetX = -25+80`、`ReanimMirroredX`，scene `SyncFirePeaNodes` 设 scale(-1,1)。
- R151 真窗（双窗 39/0）：`BACK_PEA x Torchwood ... id=FIRE_PEA motion=Backwards dmg=40 tick=846 ... vx=-3.33 col=3`；`Backwards fireball live visual ... pos=(265.3903,155.7) expect=(265.39,155.7) scale=(-1, 1) parts=3`；`Torchwood control: straight PEA still converts to normal FirePeaProjectile (offset -25, no mirror)`。**修复正确**。

### 3.9 视觉 F2：DrawRain boardOffset

- `StormyNightRules.BoardMx(stageCameraX, boardShiftX)=boardShiftX-stageCameraX`（:241-246 左右）与 `BoardOffsetX((int)mx/100*-100)` 是呈现层使用 StageCameraX（不含任何玩法）；R159 新 seed 双窗：4:3 t0 `stageCam=-220 boardMx=220 offset=-200`；t6000 `stageCam=380 boardMx=-380 offset=300`；16:9 同式 expected 对齐（实测 details 见 §1.1）。Battle camera0 两窗 `boardMx=0 offset=0`。**已修**。

### 3.10 视觉 F1 + fog_.jpg alpha

- R141Fog 新一轮双窗 67/0：4:3 `copies=1 coveredRight=915.0166 visibleRightLocal=800`；16:9 `copies=2 coveredRight=995.0166 visibleRightLocal=933 singleCopyRight=915.0166`（hw）；software 16:9 copies=2 covered 984.0002。`F1 coverage is render-only: columns=9 left=5 opacity/digest same` 通过；两窗 `scene-battle F4C94990584C30EA`、`after 680669F1E4DD841E` 相同。
- 硬件雾 alpha：`ComposedHardwareFogTexture`（`LevelScene.Fog.cs` 48e89b3 版）将 `fog.jpg` RGB 与 `fog_.jpg` 灰度作为 alpha 合成 RGBA 并缓存；R141Fog `composed RGBA has soft cloud alpha (not opaque tile blocks)`、`mask=True comp=True alphaRangeOk=True`（1680×190）通过。`fog_.jpg` 的 alpha 语义是 PopCap underscore-pair 约定（[S]/资产，不属本席强项）；**未做像素级与原版对照**。

## 4. 本席通过的独立判断（不是复述实现者）

1. 逐函数重读 [S] `Challenge.cpp` 的 `UpdateRain` 指针写入，自己推出最后写落点（发现 N-01）。
2. 用新 seed 424242 双窗重跑 R159（57/0 两次），并专门检查 trace/计数/生成值，确认不是默认 seed 的复读；新 seed 首卡 PUMPKIN/波表 counts 与默认不同。
3. 对另一条旧 conveyor 关 3-10 跑 R140 双窗（12/0），验证 F-03 改序未破坏旧传送带。
4. 重跑 R151 双窗（39/0，digest 相同）与 R141Fog 双窗（67/0，digest 相同）复核 F-02/F-04/BACK_PEA 与 F1/F2/alpha。
5. 沿 Intro ESC 暂停 → tree pause → AudioDirector Always _Process → SyncFoleyPauseState → MuteOnPauseFoley 的完整调用链，找出 N-02（[S]-only，未写探针）。

## 5. 仍未闭合 / 未验 / 未证（不得算通过）

### 5.1 F-07 4-10 Yeti 重玩：**仍未接**（发布阻断）

- `LevelRuntime.cs:149-157` 只在 `if (ScaryPotterActive && chooserProfile?.AdventureFinished == true && Plan.Waves.Mode == WaveMode.Points)` 用 `WaveReplayRules.BuildFinishedAdventureSchedule`（4-5 的 30 波）；**没有任何 4-10/Stormy 分支**。全 src grep `BuildFinishedAdventureStormySchedule` 只命中定义（`src/Simulation/WaveReplayRules.cs:143-165`）和单测，无 runtime 调用者；`CanSpawnYetis` 只命中 `Core/StormyNightRules.cs:331-334` 和 `AlmanacRules`/探针，不进 runtime。
- 因此 AdventureFinished 档进 4-10 仍是 20 波/无 w15 Yeti/预览 18 无 Z_20；Z_20 仍 dataOnly 无 walk/reanim。R159 的 first-time profile 断言不能覆盖。**未修，不能发布。**

### 5.2 其它残余 / 未证

- **F-08 transition tick 的 UpdateGame/conveyor** 仍晚 1 tick（§3.7，文档已记）。
- **F-02 濒死 Digger 的 `IsWalkingBackwards` dying 分支**（[S] 5100-5102 `return mHasObject`）未建模（§3.2 残余）。
- **F-01 / F-02 / F-04 / F-06 / N-01 的 [S] 依据未获 [O] 反编译确认**：UpdateRain 的指针覆盖、GetZombieRect、IsWalkingBackwards、AnimateCurve int 等均来自 PvZ-Portable；项目明确 [S] 是 GOTY 口径，不等同 1.0.0.1051（`WORLD4_EVIDENCE_RESOLUTION.md:821-823` 已自认）。本报告按 [S] 判。
- **F-05**：只 RAIN 有真窗播放器断言；jackinthebox/foley_digger/gravebusterchomp/dancer 只加 flag；`PausedForGamePause` 未进 midlevel 存档/恢复；暂停恢复从头 `Play()` 与 `Play(looping,false)` 的偏移语义未听音/逐样本核。
- **4-10 全流程**：20 波完整通关、奖励 FINAL_SEED_PACKET→AwardScreen→CABBAGE_PULT→持久化→NextLevel（5-1）、ZOMBIES_WON→FLASH_3 的 11000ms、Won/Award 后天气/雨、midlevel resume 的 stormy/rain counter、time-stop 冻结、DrawRain 逐像素、thunder pitch 真实音频——本轮均未验（R159 只到 BT399 + 纯规则；R159 也不跑完整波次）。
- **未跑**：golden 30/30、validate-data、capability check、CoordinateGate/LevelIdGate、1-1 selftest、W1–W3 旧 R-probe 全套（R122/R127/R132/R140 以外等）本轮我没跑；只有其他代理/lead 的 fix1 日志（`runs/lead_fix1_*` 均绿）可参考，**不算我验证**。本席只跑 §1 表内项目。
- **上一轮数据席的未闭项仍成立**（我确认相关文件未被 cc683 修改）：4-5 RAKE 近似不可见（`LevelRuntime.ScaryPotter.cs:823-871` 一带，data R141 §5.4）；Digger 隧道粒子不跟随（`World4Digger.cs:142-144`，§5.5）；Balloon 竖直 hitbox top=0（源 30，§5.6）；交互矩阵不全、AdventureFinished 其它关、4-9 note4 E2E 等（data R141 §5.7-5.9）。这些不是本席新发现，也未在本轮重新实测。

## 6. 结论 / 给 lead 的动作

1. **打回**：修 N-01（`RollRainSpawn` 正确映射 + 改 Core 测试/R159 探针期望 + 文档 W4_LEVEL410 §7.1 与 WORLD4 证据 §H 的描述）。这是本轮唯一“源码+实值”都可确认的新 bug。
2. 复核 N-02：[O] 确认 `Board::Pause` 在 Intro 是否跳过 `GamePause`；若是，则加 Intro 不静音条件与断言。若 lead 决定按现有 [S] 收口，也需把它记为已知差异。
3. F-07 仍是发布阻断；F-08 transition tick 的 UpdateGame/conveyor 仍晚 1 tick，不能写成完全等价。
4. 修完需再跑三遍独立验证（不应只重跑本席）。

## 7. 证据索引

- 本席新日志：`D:/all/项目/DSH工作区/runs/r2mech_r159_s424242_43/run.log`、`r2mech_r159_s424242_169/run.log`、`r2mech_r151_43/run.log`、`r2mech_r151_169/run.log`、`r2mech_fog_43/run.log`、`r2mech_fog_169/run.log`、`r2mech_r140_43/run.log`、`r2mech_r140_169/run.log`。
- 原版 [S]：`.../work/pvz_research/_src/PvZ-Portable/src/Lawn/Challenge.cpp:1890-1916,4826-4854`；`Lawn/Board.cpp:4676-4697,5721-5819`；`Lawn/Zombie.cpp:5081-5109,8305-8323,3939-3995`；`PvzpLib/PvzpFoley.cpp:320-351,47,66,82,87,133`；`PvzpLib/Reanimator.cpp:316-340,427-455,908-933,1122-1132`；`Lawn/CutScene.cpp:1373-1379`；`LawnApp.cpp:1588-1606`；`PvzpLib/PvzpCommon.cpp:381-396`。
- 资产：`assets_local/generated/startup_slice/reanim/json/Rain_splash.json`（fps12, timelineFrames8）、`Rain_circle.json`（fps12, timelineFrames19）。
- 实现：`src/Core/StormyNightRules.cs:195-203,241-261,287-329`；`src/Level/LevelRuntime.Stormy.cs:92-166,251-256`；`src/Level/LevelRuntime.Advance.cs:38-42,63-66,165-178`；`src/Level/LevelRuntime.Update.cs:62,88-93`；`src/Level/LevelRuntime.Modes.cs:152-168`；`src/Actors/ZombieAttackRules.cs:29-90`；`src/Actors/World4SplitStar.cs:247-324`；`src/Actors/BattleProjectiles.cs:125-131,199-217,274-275,391,421,435-462`；`src/Actors/FirePeaProjectile.cs:29-32,63-71,89-90`；`src/Level/LevelRuntime.World3R118.cs:50-107`；`src/Level/LevelScene.World3R118.cs:68-78`；`src/Actors/FoleyCueTable.cs:45,197,219,226,248,276,303-307`；`src/UI/Audio/AudioDirector.cs:1020-1043,1260-1266,1908-1974`；`src/Level/LevelScene.cs:3959-3964,5472-5496`；`src/Level/LevelRuntime.Dave.cs:190-191`；`src/Level/LevelRuntime.cs:149-157`；`src/Core/FogRules.cs`、`src/Level/LevelScene.Fog.cs`（F1/alpha）。
- 错误期望被锁：`tests/PVZGodotZP.Core.Tests/W4Level410R141Tests.cs:282-287`；`src/Dev/R159World4Level410Probe.cs:199-202,417-422`。
