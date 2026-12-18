# r114 · 屏幕抖动与爆炸闪屏审计 + 无障碍开关

> 源码基线：`84276b3`（r113 docs；源码 `d9eea3f`，含 r111/r112/r113 全部）。本文中的文件路径均相对仓库根。
> 本文件是在隔离副本里完成的实现证据；主树未直接修改。

## 1. 用户需求 → 结论

- 更多设置 → **帧率与显示 / FPS & Display** 子页新增两个原版石质 checkbox：**屏幕抖动**（默认打开）、**爆炸闪屏**（默认打开）。不新增顶层入口；原 FPS 上限循环按钮、显示 FPS/TPS、返回按钮位置全部不变。
- **屏幕抖动 OFF**：禁止一切屏幕抖动 —— 新增的 Board `ShakeBoard` 全画面偏移、既有 HouseEntry（`SetShakeOverride` 的 `ZombiesWon` 追尾屏抖动）、既有 `Plant::Animate` 植物身体抖动（数据中只有 CherryBomb 的 `plantAnimateShake`）全部归零。
- **爆炸闪屏 OFF**：完全不画 Doom 紫色 / Ice 蓝色全屏闪屏；和屏幕抖动彼此独立（可以只震不闪、只闪不震、都关、都开）。
- 两者都是持久化的 `MenuSettings` 布尔值，`video/screen_shake`、`video/explosion_flash`，默认 `true`；旧 cfg 没有键也得到 `true`。UI 点击后立即保存，下一帧起生效（暂停中打开设置也即时生效）。

## 2. 原版行为审计（本地 PvZ-Portable 源码 + 已解码原版粒子数据）

参考：`work/pvz_research/_src/PvZ-Portable/src/Lawn/Board.cpp`、`Plant.cpp`、`Projectile.cpp`、`Zombie.cpp`、`src/PvzpLib/PvzpParticle.cpp/.h`；以及 `work/pvz_research/asset-pipeline/out/particles/{Doom,IceTrap,ScreenFlash}.json`；旁证 `pvz-remake` 的 `docs/MODS.md`（fullScreen 发射器）。

### 2.1 Board::ShakeBoard —— 全画面偏移，不是局部抖动

- `Board::ShakeBoard(x, y)`（Board.cpp:9508-9513）：`mShakeCounter = 12; mShakeAmountX = x; mShakeAmountY = y`。
- `Board::Update`（Board.cpp:5772-5789）在每 tick 顶部（UpdateGame 之前）：`mShakeCounter--`；为 0 时 `mX=mY=0`；否则 `if (!Rand(3)) mShakeAmountX = -mShakeAmountX;`，再 `mX = AnimateCurve(12,0,mShakeCounter,0,mShakeAmountX,CURVE_BOUNCE)`（Y 同）。
- `CURVE_BOUNCE(t)=1-|2t-1|`，`AnimateCurve` 四舍五入（half away from zero）。因此 counter 12..0 的整数幅度：
  - `amount=3`：`0, 1, 1, 2, 2, 3, 3, 3, 2, 2, 1, 1, 0`
  - `amount=4`：`0, 1, 1, 2, 3, 3, 4, 3, 3, 2, 1, 1, 0`
  - Y 不翻转；X 每 tick 有 1/3 概率翻转。触发 tick 的 offset 仍是 0（Board::Update 顶部已处理过），下一 tick 才开始第一跳；12 tick 时归零。
- 这个偏移是 `Board` widget 的 `mX/mY`，`WidgetContainer::DrawAll` 用 `Translate(mWidget->mX, mWidget->mY)` 平移 **整个 Board 绘制内容**（背景/草皮/角色/HUD/卡片/阳光/提示/光标/全屏 fade）。它只改呈现，不改 Plant/Zombie 的 `mX/mY`、命中矩形或伤害。
- 原版翻转用 `Rand(3)`（Sexy 全局 RNG）。本移植按任务要求 **不得改 RNG/事件/伤害/存档**：用纯哈希 `ScreenShakeRules.FlipX(shakeSerial, step)` 代替随机翻转（约 1/3，且每次重放完全一致）；除此之外的时长、counter、BOUNCE 幅度、取整一致。

**原版调用点（PvZ-Portable 全部 `ShakeBoard` 调用）与当前移植状态**

| 来源 | 值 | 当前移植 |
|---|---|---|
| CherryBomb `DoSpecial`（Plant.cpp:4318） | (3,-4) | **已接**：`fuseExplosion`（P_03，数据已有 shakeTicks/X/Y=12/3/-4） |
| Doom-shroom `DoSpecial`（Plant.cpp:4332） | (3,-4) | **已接**：`doomBlast`（P_16，新增数据参数） |
| Jalapeno `DoSpecial`（Plant.cpp:4343） | (3,-4) | 未迁移（P_21 仅 data-only；无行为组件，不新增） |
| Potato Mine `DoSpecial`（Plant.cpp:4383） | (3,-4) | **已接**：`proximityMine`（P_05，数据已有） |
| Squash 落地（Plant.cpp:1567） | (1,4) | 未迁移（P_18 仅 data-only） |
| Explode-o-nut（Plant.cpp:2414）/ 普通 rolling nut（2422） | (3,-4)/(1,-2) | 未迁移（无 bowling 组件；Wall-nut Bowling 只做 Powie） |
| Cob Cannon 玉米炮 COBBIG（Projectile.cpp:863） | (3,-4) | 未迁移（P_48 仅 data-only） |
| Jack-in-the-box 爆炸（Zombie.cpp:2074） | (4,-6) | 未迁移（Z_16 仅 data-only） |
| Gargantuar 砸击 / 死亡、Boss、Squash/Jalapeno 头等（Zombie.cpp:2144/2406/2602/9093/9097/9237/9781/9921/10219） | 各值 | 未迁移（对应 zombie 行为不在当前移植范围） |

→ **当前可触发的原版 ScreenShake 全部已实现**：CherryBomb、PotatoMine、Doom-shroom（都是 3,-4，12 tick）。其余调用点在当前仓库没有行为实现，不在本次扩大范围（不是 levelID 特判；未来有组件时可复用 `IActorHost.ScreenShakeRequest`）。
→ **Ice-shroom 原版不震屏**：`Plant::IceZombies`/`DoSpecial(SEED_ICESHROOM)` 只置 `mIceTrapCounter=300` + AddPvzpParticle(ICE_TRAP)，全仓库没有 Ice 的 ShakeBoard 调用。所以 Ice 只有蓝色闪屏（和雪花的 IceTrap 粒子）。
→ Doom 的三个头部 `SetShakeOverride("DoomShroom_head1/2/3", 1/2/2)` 是 **reanim 轨道局部偏移**，本移植没有 `SetShakeOverride`/轨道 shake 系统（搜索不到），本次也未新增；它不是全屏偏移。

### 2.2 全屏闪屏 = PARTICLE_FULLSCREEN（bit 9 = 512）发射器

`ParticleFlags`（PvzpParticle.h:43-57）：bit 9 `PARTICLE_FULLSCREEN` = “rendered as a screen-filling rect”。`PvzpParticleEmitter::RenderParticle`（PvzpParticle.cpp:1001-1010）遇到它时不画粒子 quad，而是用该粒子当前 RGBA `FillRect(-mTransX,-mTransY,800,600)`；相当于屏幕空间填充（覆盖 Board 平移）。已解码的 18 套 particles.json 中 **只有两个** 发射器带 bit 9：

| 粒子系统/发射器 | 原版参数 | 原版颜色 |
|---|---|---|
| `doom` / `DoomFlash`（IMAGE_WHITEPIXEL） | `particleDuration=50` tick；`particleAlpha` 1→0；`systemDuration=400`；`spawnMaxLaunched=1` | R 1→0.6，G 1→0，B 1→0.4（白→紫红），alpha 1→0 |
| `ice_trap` / `IceFlash`（IMAGE_WHITEPIXEL） | `particleDuration=30` tick；`particleAlpha` .5→0；`systemDuration=30` | 常量 (0.5,1.0,1.0) 青蓝，alpha .5→0 |
| `ScreenFlash.xml`（其他菜单/Challenge 用，非植物） | 50 tick，白黄色，alpha .5→0 | **不实现**（不属于 Doom/Ice） |

- 现有 `ParticleEffectState.FillRenderItems` 之前未处理 bit 9，于是 DoomFlash/IceFlash 被当普通世界粒子画成 1600×1600 白 quad，且不受设置控制。本次在普通粒子路径跳过 bit 9，由 `LevelScene.DrawExplosionFlash` 以真全屏矩形绘制；`ExplosionFlashEnabled=false` 时既不绘制，也不产生请求状态。
- **颜色按用户指定**：Doom 为紫色（全程紫色系 `(0.78,0.30,0.95) → (0.60,0.00,0.40)`，alpha 1→0，50 tick）。原版 DoomFlash 第一帧是白 (1,1,1)，白→紫；用户明说“紫色闪屏（用户指定紫）”，且纯白全屏峰值对光敏最不友好，因此保留原版时长/线性 alpha，改用全程紫色 ramp（末端仍是原版紫色 0.6/0/0.4）。Ice 原样保留原版 `(0.5,1.0,1.0)` 青蓝和半透明 alpha；二者都是原版 100 Hz 时长（Doom 50 tick=0.50 s，Ice 30 tick=0.30 s）。
- 闪屏不读 HD 贴图：程序化的全视口 `DrawRect(WsFullView())`，HD 开/关完全相同。4:3 覆盖 800×600，16:9 覆盖整个可见跨度（1066×600 逻辑，含两侧宽景）。

## 3. 实现（清晰边界）

### 新文件

- `src/Core/ScreenShakeRules.cs`：纯规则。`CurveOffset(amount, counter, duration)`（BOUNCE 整数表）、`FlipX(serial, step)`（纯哈希 1/3，不碰 `Mt19937`）。
- `src/Core/ExplosionFlashRules.cs`：`ExplosionFlashKind { None, Doom, Ice }`、`DurationTicks`（50/30）、`Sample(kind, age)`（上述颜色/alpha）、`Parse`（doom/purple、ice/blue）。
- `src/Level/LevelRuntime.ScreenEffects.cs`：`LevelRuntime` 的 partial。持有确定性 100 Hz 状态：`ScreenShakeCounter/Duration/AmountX/Y`、raw/applied offsets、`ScreenFlashes`；`RequestScreenShake`（last-wins，与 Board::ShakeBoard 相同）、`RequestScreenFlash`、`AdvanceScreenEffects()`（在 `Step()` 顶部、`Bridge.Tick` 之前，等价原版 Board::Update 顺序）、`ResetScreenEffects()`（InitializeBattle/BeginHouseEntry/EnterGameOver/CompleteLevel/Step 的 Won 分支调用）。
- `src/Dev/R114ExplosionAccessibilityProbe.cs/.tscn`：真窗探针（`ui` / `battle` / `time` / `debugmove`）。
- `tests/PVZGodotZP.Core.Tests/ExplosionAccessibilityR114Tests.cs`：10 条 Core 单测。
- `docs/EXPLOSION_ACCESSIBILITY_R114.md`：本文。

### 请求链（呈现-only，不进入 ActorEvents，不改变 golden digest）

`IActorHost.ScreenShakeRequest(amountX, amountY, ticks)` / `ScreenFlashRequest(kind)`（默认 no-op；`NullActorHost` 记录到 `ScreenShakeRequests` / `ScreenFlashRequests`） → `ActorContext.ScreenShake(...)` / `ScreenFlash(...)` → `ActorSceneBridge` 直接转给 `LevelRuntime.RequestScreenShake/RequestScreenFlash`。**没有新增 ActorEvent**（golden 的 `#events`、EventCount/EventDigest 完全不变）。不调用 Rng，不写 ActorState/存档字段。

### 数据参数（无 actor/level id 特判）

- P_03 `fuseExplosion`：使用原有 `shakeTicks=12, shakeX=3, shakeY=-4`（以前是“unused shake* keys” legacy），在粒子/Explosion event 之后、RequestRemove 之前调 `context.ScreenShake`。
- P_05 `proximityMine`：同上（已有 12/3/-4）。
- P_16 `doomBlast`：`actors.json` 增加 `shakeTicks=12, shakeX=3, shakeY=-4, flashKind="doom"`。组件新增字段，Detonate 顺序：ExplosionRequest → KillPlantsInCell → ReportParticle(doom) → ScreenFlash(Doom) → CraterRequest → ScreenShake → RequestRemove。
- P_15 `iceBlast`：`actors.json` 增加 `flashKind="ice"`；组件 Detonate 在 `ReportParticle(ice_trap)` 后 `ScreenFlash(Ice)`，**不发** ScreenShake（与原版一致）。
- `ComponentParameterRules`：iceBlast 增加 `flashKind`；doomBlast 增加 `shakeTicks/shakeX/shakeY/flashKind`。`DataCrossValidatorTests` 通过。

### 全画面偏移：实现与踩到的 Godot 坑

`LevelScene.ApplyBoardShift()`（每帧 `_Process` 调用）读取 `_runtime.ScreenShakeOffsetX/Y`（已按 `video/screen_shake` 门控），叠加到与 r113 相同的那组 board 层：`_stageLayer/_mowerShadowLayer/_mowerLayer/_zombiesWonLayer/_sodRollLayer/_sodParticles/_plantPreviewLayer/_decorLayer/_entityRoot/_hudLayer/_tooltipLayer/_overlayLayer/_awardRaysLayer/_awardLayer/_awardStarsLayer`；并把原版属于 Board 绘制但 r113 pan 没移动的 `_waveWarningLayer/_plantCursorLayer/_whackPowLayer/_hammerCursorLayer/_awardFadeLayer/_finalWaveBanner` 也按 **shake-only** 位移（不给 visualShift，保持 r113 的 pan 几何不变）。`_pauseLayer/_pauseTextLayer/_awardScreenLayer/_gameOverLayer` 及设置页不动（原版 dialog 是 app 级）。命中与逻辑坐标（`runtime`/`ActorState`/`GetLocalMousePosition` 相对 LevelScene）不涉及这些层位置。

**Godot 坑**：`LevelDrawLayer : Control` 原本 `Size=(0,0)`。Godot 会在 Control 的 Position 非零时按空 rect 剔除其 `_draw`；debugmove 探针实测 `stage.Position=(2,-3)` 时清屏色 `#4c4c4c` 占满全屏（均值 76,76,76），给这些会被平移的 LevelDrawLayer 显式 `Size=800×600` 后恢复（截图均值恢复为 53,74,106；`ClipContents=false`，`MouseFilter=Ignore`，坐标不变）。已给 `_stageLayer/_mowerShadowLayer/_hudLayer/_waveWarningLayer/_tooltipLayer/_overlayLayer/_awardRaysLayer/_awardLayer/_awardStarsLayer/_awardFadeLayer` 设显式 Size。还加了“shake-only 帧 greyFraction<0.35”回归守卫，防止再次出现“偏移生效但画面消失”。（r113 的 house-entry pan 也恰好因同一原因一直不显示被平移的 Control 层；本次 Size 修复后它们也能正常绘制。）

### 门控（即时 + 持久化）

- `MenuSettings.ScreenShakeEnabled`（默认 true，读/写 `video/screen_shake`）、`MenuSettings.ExplosionFlashEnabled`（默认 true，读/写 `video/explosion_flash`）。`EnsureLoaded()` 用 `GetValue(..., default)`，旧 cfg 缺失→true。
- 请求时门控：OFF 时 `RequestScreenShake/Flash` 直接不建立状态（counter=0、无 flash entry）。飞行中切 OFF：`AdvanceScreenEffects()` 每 Step 检测并清掉状态；不依赖 Step 的 getter/Draw 也按门控返回 0/不画，所以暂停中切开关也下一帧即时生效。重新打开不会恢复已取消的旧抖动。
- `ScreenShakeOffsetX/Y => ScreenShakeEnabled ? raw : 0`；`DrawExplosionFlash` 第一行 `if (!MenuSettings.ExplosionFlashEnabled || _runtime.ScreenFlashCount==0) return;`。
- 既有 shake 也门控：`LevelScene.UpdateZombiesWonCutscene` 的 `if (_runtime.HouseEntryShakeActive && MenuSettings.ScreenShakeEnabled)`（runtime 的 `HouseEntryShakeActive` 字段/日志/测试值不动）；`PlantZombieActors.ApplyPlantShakeOffset` 在 `ScreenShakeEnabled=false` 时用 `Vector2.Zero`（RNG 抽样和 `State.PlantShakeOffsetX/Y` 照旧，只是绘制不偏移）。仓库中无其他屏幕/轨道/植物 shake 实现；粒子内部的 `FIELD_SHAKE`（云/尘的粒子内抖动）不是屏幕变换，未改。`DaveRules.Shake` 是语音风格，不是抖动。
- 计时：全部是整数 100 Hz Step；`Engine.TimeScale` 自然缩放松弛时长（TimeScale=0.3 时 12 tick≈0.40 s、50 tick≈1.67 s；暂停冻结；30/60/120/240 FPS 无关）。

### 闪屏绘制

`LevelScene._explosionFlashLayer`（LevelDrawLayer，Z=69，top-level，`ProcessMode=Always`，每帧 `QueueRedraw`）→ `DrawExplosionFlash(CanvasItem)`：按 `_runtime.ScreenFlashes` 顺序对 `WsFullView()` 画 `DrawRect(span, Sample(Age))`；Z=69 在全部棋盘/HUD/割场层之上、暂停层 (70/71/72) 与 MoreSettingsPage (3000) 之下。暂停后画面冻结在原 alpha。不读任何贴图 → HD 无关。

## 4. 验证摘要（全部在隔离副本最终源码上）

| 套件 | 结果 | 证据 |
|---|---|---|
| `dotnet build PVZGodotZP.csproj -c Debug --no-incremental` | 0 errors / 24 warnings（与 r113 baseline 相同） | 手跑；下文 patch 后同样 |
| Core xUnit 全套 | **1242 passed / 0 failed / 0 skipped**（含新增 10 条 `ExplosionAccessibilityR114Tests`；TEMP 指向可写工作目录） | `reg/core_tests.log` |
| golden30 headless | `GOLDEN SAVE SUMMARY pass=30 fail=0`（exit 0，selfExited=True） | `reg/golden_console.txt`, `runs/t_reg_golden/run.log` |
| `--validate-levels` | `LEVELS OK levels=50 plants=49 zombies=33 ... actors=82 ... crossIssues=0` | `reg/validate_console.txt` |
| LevelScene `--selftest --level=1-1 --mute` | `LEVEL SELFTEST done passes=239 failures=0`（同 r113） | `reg/selftest_console.txt` |
| R102 WidescreenProbe 全矩阵 | 14 runs / **259 checks / 0 fail** | `reg/r102_matrix_console.txt` |
| R107HdTexturesProbe 全矩阵 | 9 runs / **272 checks / 0 fail** | `reg/r107_matrix_console.txt` |
| R109SettingsFeaturesProbe UI | 4 runs / **182 checks / 0 fail**（46/45/46/45） | `reg/r109_ui_matrix_console.txt` |
| R109 battle default | 4 runs / 220 checks / 0 fail（55×4） | `reg/r109_matrix_console.txt` |
| R109 realtime / restart | 7 + 6 checks / 0 fail | `reg/r109_matrix_console.txt` |
| R111 battle overlay / UI / guards | 23/0、59/0、5/0、5/0（固定 60 fps 参数修正后；见下） | `reg/r111_console2.txt`, `reg/r111_console.txt` |
| R113 slow/fade/dave 全矩阵 | 9 runs / **177 checks / 0 fail**（18×3+25+25+19+18×3） | `reg/r113_matrix_console.txt` |
| R109WaveStagger `--mode=timing` / SpawnRngR44 | 35/0、23/0 | `reg/extra_console.txt` |
| **R114 真窗 battle（6 配置）** | **6 runs × 77 checks = 462 / 0 fail** | `runs/t_r114_battle_*/run.log`, `*_frame_table.csv` |
| **R114 真窗 UI（2 配置）** | 2 × 21 = 42 / 0 fail | `runs/t_r114_ui_1280_zh`, `t_r114_ui_800_hd1_en` |
| **R114 TimeScale** | 10 checks / 0 fail（正常 0.108 s / 0.475 s；0.3× 0.400 s / 1.667 s；ratio 3.69 / 3.51） | `runs/t_r114_time_1280_hd0_zh/run.log` |

> R111 说明：第一次直接套用 run_reg 默认 `--fixed-fps 60` 时 `Engine.MaxFps` 被固定帧率模式接管（probe 自身 skip=`fixed-fps`），与 r111/r113 的实测参数不同，全部 FPS 断言失败；改用 `-FixedFps 0` 且 UI 用 fresh cfg（fps60/stats off）后 23/0、59/0 全部通过，guard 5/0+5/0。这是运行器参数，不是 r114 回归。

### 真窗矩阵（`--mute`，实际窗口/实际 100 Hz `Step()`）

| tag | 窗口 | wide | HD | locale | checks |
|---|---|---:|---:|---|---:|
| `t_r114_battle_1280_hd0_zh` | 1280×720 | true | off | zh-Hans | 77/0 |
| `t_r114_battle_1280_hd1_en` | 1280×720 | true | on | en | 77/0 |
| `t_r114_battle_1920_hd0_zh` | 1920×1080 | true | off | zh-Hans | 77/0 |
| `t_r114_battle_1920_hd1_en` | 1920×1080 | true | on | en | 77/0 |
| `t_r114_battle_800_hd0_zh` | 800×600 | false | off | zh-Hans | 77/0 |
| `t_r114_battle_800_hd1_en` | 800×600 | false | on | en | 77/0 |
| `t_r114_ui_1280_zh` | 1280×720 | true | off | zh-Hans | 21/0 |
| `t_r114_ui_800_hd1_en` | 800×600 | false | on | en | 21/0 |

每个 battle 配置：真实 2-9 夜关（11 碑）、Engine.TimeScale=0 手动 100 Hz Step；Plant 100 tick 引信 → 第 100 tick 触发。实际测得（1280 hd0 zh，其余 5 配置趋势一致）：

**Doom（默认 ON/ON）逐 tick（rel 0=触发 tick）：**

| rel | counter | raw X,Y | applied X,Y | flash age | alpha | mean R,G,B | stage dX,dY | hud dX,dY | entity dX,dY |
|---:|---:|---|---|---:|---:|---|---|---|---|
| -1 | 0 | (0,0) | (0,0) | -1 | 0.00 | (24.04,64.33,75.94) | (0.00,0.00) | (0.00,0.00) | (0.00,0.00) |
| 0 | 12 | (0,0) | (0,0) | 0 | 1.00 | (199.00,76.00,243.00) | (0.00,0.00) | (0.00,0.00) | (0.00,0.00) |
| 1 | 11 | (1,-1) | (1,-1) | 1 | 0.98 | (194.22,74.80,236.12) | (1.00,-1.00) | (1.00,-1.00) | (1.00,-1.00) |
| 2 | 10 | (1,-1) | (1,-1) | 2 | 0.96 | (189.83,72.75,230.27) | (1.00,-1.00) | (1.00,-1.00) | (1.00,-1.00) |
| 3 | 9 | (-2,-2) | (-2,-2) | 3 | 0.94 | (185.34,71.13,224.29) | (-2.00,-2.00) | (-2.00,-2.00) | (-2.00,-2.00) |
| 4 | 8 | (2,-3) | (2,-3) | 4 | 0.92 | (180.78,69.59,218.57) | (2.00,-3.00) | (2.00,-3.00) | (2.00,-3.00) |
| 5 | 7 | (-3,-3) | (-3,-3) | 5 | 0.90 | (176.43,68.14,212.84) | (-3.00,-3.00) | (-3.00,-3.00) | (-3.00,-3.00) |
| 6 | 6 | (-3,-4) | (-3,-4) | 6 | 0.88 | (171.93,66.50,207.40) | (-3.00,-4.00) | (-3.00,-4.00) | (-3.00,-4.00) |
| 7 | 5 | (-3,-3) | (-3,-3) | 7 | 0.86 | (167.67,65.10,201.79) | (-3.00,-3.00) | (-3.00,-3.00) | (-3.00,-3.00) |
| 8 | 4 | (-2,-3) | (-2,-3) | 8 | 0.84 | (163.25,63.84,196.54) | (-2.00,-3.00) | (-2.00,-3.00) | (-2.00,-3.00) |
| 9 | 3 | (2,-2) | (2,-2) | 9 | 0.82 | (158.87,62.62,191.16) | (2.00,-2.00) | (2.00,-2.00) | (2.00,-2.00) |
| 10 | 2 | (1,-1) | (1,-1) | 10 | 0.80 | (154.55,61.25,186.16) | (1.00,-1.00) | (1.00,-1.00) | (1.00,-1.00) |
| 11 | 1 | (-1,-1) | (-1,-1) | 11 | 0.78 | (150.41,60.15,181.04) | (-1.00,-1.00) | (-1.00,-1.00) | (-1.00,-1.00) |
| 12 | 0 | (0,0) | (0,0) | 12 | 0.76 | (147.82,59.36,175.84) | (0.00,0.00) | (0.00,0.00) | (0.00,0.00) |
| 25 | 0 | (0,0) | (0,0) | 25 | 0.49 | (98.56,51.22,122.74) | (0.00,0.00) | (0.00,0.00) | (0.00,0.00) |
| 49 | 0 | (0,0) | (0,0) | 49 | 0.00 | (24.65,64.71,76.58) | (0.00,0.00) | (0.00,0.00) | (0.00,0.00) |
| 50 | 0 | (0,0) | (0,0) | -1 | 0.00 | (24.71,64.75,76.64) | (0.00,0.00) | (0.00,0.00) | (0.00,0.00) |
| 55 | 0 | (0,0) | (0,0) | -1 | 0.00 | (24.48,64.63,76.44) | (0.00,0.00) | (0.00,0.00) | (0.00,0.00) |

- 全部 6 配置的 Doom rel0 平均像素都精确是 `(199.00,76.00,243.00)`（= round(255×(0.78,0.30,0.95))），HD on/off、4:3/16:9、zh/en 一致：真·全屏紫色 flash（Z=69 覆盖 HUD，采样均值不再是草地色）。
- 每 tick 都校验：`ScreenShakeOffsetX/Y == ScreenShakeRules.CurveOffset(amount, counter, duration)`；`_stageLayer/_hudLayer/_tooltipLayer/_overlayLayer/_award*` 等以及 `_entityRoot`、`_waveWarningLayer/_plantCursorLayer/_awardFadeLayer/_finalWaveBanner` 的 Position delta 恰等于 applied offset；`_pauseLayer/_pauseTextLayer/_awardScreenLayer/_gameOverLayer` 永远不动。Control 层显式 Size=800×600 后，shake-only 的 11 帧 greyFraction 守卫通过（画面仍在）。
- Doom rel0 的 counter=12 且 offset=(0,0)（原版触发 tick 无位移），rel12 counter=0 且所有层回到 rest。

**Ice（默认 ON/ON）**：

| rel | counter | applied X,Y | Ice age | alpha | 平均 RGB |
|---:|---:|---|---:|---:|---|
| -1 | 0 | (0,0) | — | 0 | (25.97,64.88,75.70) |
| 0 | 0 | (0,0) | 0 | 0.50 | (76.97,160.37,166.29) |
| 1 | 0 | (0,0) | 1 | 0.48 | (75.36,157.18,163.31) |
| 6 | 0 | (0,0) | 6 | 0.40 | (67.50,141.46,148.59) |
| 29 | 0 | (0,0) | 29 | 0 | — |
| 30 | 0 | (0,0) | flash removed | — | — |

- Ice 全程 `ScreenShakeCounter==0`、offset=(0,0)、所有层 delta=0（原版无 Ice ShakeBoard）。全部 6 配置一致。
- 蓝闪触发帧平均像素从草绿 (26,65,76) 升到 (77,160,166)（G/B 同时 +95 左右，B>R），符合原版半透明青蓝 (0.5,1,1,.5)。HD on/off 差异仅来自底层贴图平均色（HD 平均 pre=(23.5,60.7,71.9) → rel0=(75.7,158.2,164.4)）。
- 同时校验：被冰冻的 Z_01 仍 `alive hp270→250, chilled=2000, ice=400..600`（逐 tick 与 flash gate 无关）。

**四组合独立性（每配置都跑，均 PASS）**：

| 场景 | ScreenShake | ExplosionFlash | 结果 |
|---|---|---|---|
| `doom_on` | ON | ON | counter 12→0，X/Y 按 BOUNCE 表 ±(3,-4) 实际位移；rel0 紫色 (199,76,243)，age0..49，rel50 移除 |
| `doom_flash_only` | **OFF** | ON | counter 恒 0、applied 全 0、所有层/暂停层 rest；rel0 仍紫 (199,76,243)；flash 50 tick 完整 |
| `doom_shake_only` | ON | **OFF** | flashCount 恒 0、无紫色像素；rel0 counter=12/offset0 → rel1..11 正常 BOUNCE → rel12 0；画面被实际平移且未丢层（greyFraction 守卫） |
| `doom_both_off` | OFF | OFF | counter 恒 0、flashCount 恒 0、层 delta 全 0、无紫像素；但 crater 仍建、Z_01 仍被烧死、explosion event 仍有 → 游戏照常 |
| `ice_on` | ON | ON | 蓝闪 30 tick；counter 恒 0/offset0/层全 rest |
| `ice_flash_off` | ON | **OFF** | flashCount 恒 0、无青色抬升；冰的效果（chilled/frozen/HP-20）仍发生 |

**TimeScale（1280×720 hd0 zh，真实时间不手动 Step）**：

| TimeScale | 12-tick shake 墙钟 | 50-tick flash 墙钟 |
|---:|---:|---:|
| 1.0 | 0.108 s | 0.475 s |
| 0.3 | 0.400 s | 1.667 s |
| 比值 | 3.69× | 3.51× |

（理论 0.12/0.50 s 与 0.40/1.667 s；正常档测量含 60 FPS 帧粒度，第一个观测帧已到 tick2。比值≈3.33 表明严格随模拟时钟 100 Hz tick 而非渲染帧率。）

**UI 流程（真实 MainMenu 点击）**：默认 ON/ON（旧 cfg 无新键）；FPS & Display rects：cycle(295,130,209,46)、ShowStats(471,252,46,45)、**ScreenShake(471,302,46,45)**、**ExplosionFlash(471,352,46,45)**、Back(218,432,360,100)；全部在 800×600 内、两两不重叠、下方距 Back 35px。点击 ScreenShake → `video/screen_shake=false` 且 flash 仍 true；重新 EnableLoaded 持久；点击 ExplosionFlash → `video/explosion_flash=false`；恢复 ON 后两者 true；旧 Show FPS/TPS、FPS 循环仍工作且互不影响。截图 zh(1280) / en(800,HD on) 均正常（EN 用原 DwarvenTodcraft18；CN 缺字走既有系统 fallback）。

## 5. 产物 / 证据索引

- 集成：`work/r114-explosion-accessibility/r114-explosion-accessibility.patch`（对本 r114 workdir 的 `project/` `git diff` + 新文件；主树 clean @84276b3）；`git diff --check` 0。
- `runs/t_r114_battle_<res>_<hd>_<locale>/`：`*_frame_table.csv`（每个 302 行：每个 label 的 rel -1 + 0..55/0..35，列含 shake counter/raw/applied offsets/所有相关层 delta/mean RGB/flash color/alpha/controlPlantX）；60 张 PNG（Doom/Ice on 的 before、rel 0/1/3/6/12/25/49/50…；shake-only/flash-only/both-off/flash-off 的 before + 触发帧）。
- `runs/t_r114_ui_1280_zh`、`runs/t_r114_ui_800_hd1_en`：FPS & Display 默认 / 关屏抖 / 双关 / 恢复 等 UI 截图。
- `runs/t_r114_time_1280_hd0_zh/run.log`：TimeScale 实测。
- `shots/`：从上述原始截图挑选的交付集（见 `shots/SHOTS_MANIFEST.csv`）。
- `analysis/`：`analyze_r114_frames.py`、`frame_table_selected.md`（从 6 配置 CSV 抽出的精确表）、`verify_r114_evidence.py` 等。
- `reg/`：各回归 console/log；`reg/regression_summary.txt` 汇总。
- 探针与运行器：`project/src/Dev/R114ExplosionAccessibilityProbe.cs/.tscn`；`run.ps1`（r114 真窗）、`run_reg.ps1`/`run_gate.ps1`/`run_r102_matrix.ps1`/`run_r107_matrix.ps1`/`run_r109_*`/`run_r113_matrix.ps1`/`run_r113.ps1`。

## 6. 集成注意

1. 主树 clean @ `84276b3`；`git apply work/r114-explosion-accessibility/r114-explosion-accessibility.patch` 即可。新 `.cs/.tscn` 未附 `.uid`（与 r111/r113 同；真实 Godot 按 path 加载成功）。
2. 新增 `IActorHost` 两个 default no-op 方法 + `NullActorHost` 记录列表；若其它自建 host 需要观察可 override，但不强制（默认 no-op 保持编译）。
3. `LevelDrawLayer` 显式 Size=800×600 只加给被平移的 Control 层（不改坐标/裁剪/鼠标过滤）；它同时让 r113 的 board pan 不再丢层。
4. R111 回归务必 `-FixedFps 0`、UI fresh cfg；否则 `--fixed-fps` 会接管 MaxFps（不是本次代码回归）。
5. 未改变：RNG、命中、伤害、事件列表、存档、golden；未新增任何顶层菜单；未改其它视觉；HD 开/关闪屏完全一样；4:3 与 16:9 均全窗覆盖。
6. 范围边界：原版 Squash/Exploding-o-nut/CobCannon/Gargantuar/Boss 等 shake 调用点在当前仓库没有行为组件（data-only），未实现；Ice 不震屏（原版无调用）；reanim 轨道 `SetShakeOverride` 系统未移植（Doom 头部局部 shake 不在本次范围）。
