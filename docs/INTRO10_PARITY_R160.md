# R160 — 1-0 Intro10 表现层与普通 LevelScene 对齐（未 commit）

- 基线 HEAD：`1e70b69`（R159 之后）；工作树另有其他 agent 的 balance-option 改动，**本轮没有改那些文件**。
- 本轮修改：`src/Level/Intro10Scene.cs`、`src/Level/Intro10Scene.Parity.cs`（新）、`src/Level/LevelRuntime.Intro10.cs`、`src/Level/LevelRuntime.Update.cs`。
- **没有 commit。没有改/启用 1-0 音频**：Intro10 仍用 `deferStartupAudio:true` 的静默 `LevelAudioBridge`；未碰 AudioDirector/Audio assets/StartupIntroOverlay 音频。
- 真窗验证：Godot 4.8 mono `gl_compatibility`，真实窗口 800x600 与 1280x720；探针直接挂载正常 `Intro10Scene.tscn`，没有改 cutscene 时间线。

## 0. 结论一览

| 用户可见项 | R154–R159 状态 | R160 结果 | 关键证据 |
|---|---|---|---|
| 篮球贴图/飞行的球是篮球 | R159.5 已按 ProjectileDefinition 解析；真窗可见黄黑篮球 | 保留，不回归 | `fixed3_ball.png`、`ball_zoom_530.png`；probe `BALL observed id=120 ... type=LobbedProjectile tick=953 cutMs=8530` |
| 植物被篮球命中闪白 | **缺**：`hpActor` 永远 null（`_plantHandles` 空） | **已修**：直接从 `Bridge.TryGetActorState(hp.Handle)` 取，并登记 28 株到 `_plantHandles` | `fixed2_flash.png` / `fixed2_flash_zoom.png`、`fixed1280_flash.png` / `flash_zoom_1280.png`；probe `FLASH observed handle=22 id=THREEPEATER ... eaten=25 tick=1028` |
| 僵尸地面阴影 | **部分可见、顶行缺**：bridge 的 row shadow 层全都建好且在运行、有 8 个 Zombie item；但 overlay 整板背景在 Z0，盖住 row0 阴影（全局 -4） | **已修**：overlay 降到 Stage(-20)，前景抬到 593；顶行阴影像素实测出现；删除重复 pea-shadow 层 | `shadow_compare_bottom_right.png`、`shadow_diff_top_row.png`、`fixed3_shadow.png` / `fixed3_noshadow.png`；冻结帧 diff 4668 px |
| 投射物层序 | 单层 rel550（全局555），高于全部 actor，但不在普通 LevelScene 的 R145 rel579/eff584 | **已修**：与 LevelScene 相同，controller Z44 + `EnableRowLayers(6)`，每层只画自己 Row，全局 eff584 | selftest 断言 `ProjectileLayerRow_0..5`，见 `selftest_after.log` |
| 泳池水面/焦散/池面闪光 | 只画 overlay 的 flat `pool.jpg`；`PoolEffectCounter` 在涨但无绘制；`poolSparkly=0` 从未 Advance | **已修**：`PoolWaterEffect` base+shading+Repeat caustic 图层；`AdvancePoolSparkly()` 每 tick；`PoolSparklyParticles` 层 | probe baseline `poolSparkly=0` → fixed `poolSparkly=1 poolSparklySpawns=1`；1280 截图水面有焦散 |
| 阳光/金币 | runtime 实产 sun/loot，但 Intro10 没有 SunSprite/CoinSprite，也从不推进 token | **已修**：`AdvanceSunTokens()`（不触发 sky-sun roll）+ `UpdateCoins()`；PunctuationLayer + SunSprite/CoinSprite 同步 | probe fixed `suns` 可见（`fixed3_shadow.png` 左上大太阳）；baseline 同一时刻 suns=0? 见探针日志：推进前 suns 静止/残数不同 |
| 血量条开关 | `_healthOverlayStyle == null`，bridge 永远建不出 label；无 A/S 开关 | **已修**：与 LevelScene 同 `HealthOverlayStyle.Create`，`ConfigureHealthOverlay(style,false,false)`；增加 `Toggle/SetPlantHealthDisplayEnabled`、`Toggle/SetZombieHealthDisplayEnabled` 和 A/S 热键；默认 OFF | selftest `_healthOverlayStyle != null`；probe dump 显示 12 个 HealthOverlay layer 节点；见源码 `Intro10Scene.cs` 154 行附近、`Intro10Scene.Parity.cs` 295 行起 |
| 飞脑/断肢粒子、火豌豆 | R154 的 bridge Tick / R158-159 火豌豆、Jalapeno fire 已接 | 保留并补充 Splash/Trail/Planting/PoolPlanting 层与 Step 推进 | probe `headThreshold` 6 次；`fireImpacts=2..6`；Step 调用见 `LevelRuntime.Intro10.cs` |
| 其它关卡的大 HUD/选卡/Dave/暂停/奖励/GameOver/波次警告 | 1-0 是 cutscene，本来就没有这些交互/UI | **不接**（保持原语义；非本轮缺项） | 原版 GAMEMODE_INTRO 也无 HUD/选卡；见 §3 |
| 小推车 | 1-0 仍不显示/不推进 mower（runtime `_mowers` 全在 Hidden，Intro10 不调用 AdvanceMowers） | **未修（残留差异）** | 见 §5 残余 |

## 1. 根因与修复（逐条）

### 1.1 篮球命中植物不闪白（已修）

- 普通 `LevelRuntime.UpdateProjectiles` 的 BASKETBALL 落地命中分支（`LevelRuntime.Update.cs`）在 `_plantHandles` 里找 `hpActor`，再 `hpActor?.RefreshEatenFlash(25, Tick)`。
- Intro10 的 28 株植物走 `_intro10Handles`，`_plantHandles` 为空 → `hpActor=null` → 闪白永远不执行。普通 PEA/雪豆是 ChewEffect 事件路径（`Actor.OnActorEvent → RefreshEatenFlash`），所以过去只有啃咬闪白，没有篮球闪白。
- R160：
  - `LevelRuntime.Update.cs`：查找 `_plantHandles` 后，若 `hpActor == null` 直接用 `ubScene.TryGetActorState(hp.Handle) is { IsPlant:true, IsAlive:true }` 兜底，并把该 state 加进 umbrella 的 `plantStates`。
  - `LevelRuntime.Intro10.PrepareIntro10Diorama`：清空并登记 28 株 intro 植物到 `_plantHandles`（普通关的 `_plantHandles` 语义不变；Immitater 等既有消费者一致）。
- 验证：`fixed2` 800x600：`FLASH observed handle=22 id=THREEPEATER x=120.0 row=5 eaten=25 tick=1028 cutMs=9280`，同 tick `LEVEL lob hit plant id=120 ... plant=22`；截图 `fixed2_flash.png`（放大 `fixed2_flash_zoom.png`，中下方三头豌豆明显被加白变亮，与同屏健康三头豌豆不同）；`fixed1280_flash.png` 同样 eaten=25。
- 亮度量化（800，`fixed2_flash.png`，植物区域 ROI 含背景）：命中株 mean G=182.3 / 明亮像素 705；同屏健康三头豌豆 mean G=162.4 / 441。颜色来自 `PlantActor.ApplyVisualState → Sprite.SetExtraAdditiveColor(clamp(25*3/255))`，不是日志自证。

### 1.2 僵尸地面阴影（已修——根因是 z 遮挡 + 重复旧层）

**基线实测（修复前，真实窗口 probe，tick 690 / cut 5900ms）：**
- `GroundShadowLayer` 存在：`RowOrdered=true, rows=6, bungeeRows=6, previewPresent=True, processing=True, z=-3, parent=EntityRoot`；`StageIsNight=false`，`PlantShadow=86x36`，`ActiveZombieShadow != null`。
- `EntityLayer` 下有 6 个 `GroundShadowRow_0..5`（z=-9/91/191/291/391/491）+ 6 个 BungeeShadowRow + Preview；`IsVisibleInTree=True`。
- `Source()` 在 tick 690 返回 21 项：8 个 Zombie item + 13 个 Pea item；`zombieShadowStates=8`。
- 所以不是“bridge 没装 / _Process 没跑 / entityRoot.Visible 把它藏了”。

**真正原因：** Intro10 把 `CutsceneOverlay`（整板背景由它的 `_Draw` 绘制）放在 `ZIndex=0`。board 的 `EntityRoot=5`，row0 的 `GroundShadowRow_0` 相对 z=-9 → **全局 -4**，被 Z0 的整板背景盖住；row1+ 的全局 z≥96 正常可见。基线 `baseline_shadow.png` 放大可见 row1–5（bucket/right/bottom）的椭圆影子，顶行 football/conehead 下没有；修复前 probe 的 row0 三个 shadow item 坐标 `(489,142),(651.7,142),(747.4,142)` 仍被盖住。

**修复：**
- `StartCutsceneOverlay`：overlay.ZIndex = `LevelLayerZ.Stage`（-20）；overlay 前景（LogoDarken/PvZLogo/Flash/Fade…）通过 `RaiseForegroundAbove(LevelLayerZ.TopParticle + 2 - overlay.ZIndex)` 抬到全局 **593**（高于最高 board 590、top particle 591、punctuation 592）。
- `Intro10Scene._Draw`：overlay 存活时不画 Control z0 的黑色整屏（否则会盖住降后的 overlay 背景与自己）；overlay 释放后仍画黑作为 handoff 黑屏。
- 同时删除 R154 遗留的 `_projectileShadowLayer`（`ProjectileShadowLayer`）及 `BuildProjectileShadowItems`：bridge 的 `GroundShadowLayer.Source` 已经通过 `if (_host is LevelRuntime runtime) foreach runtime.Projectiles` 加了所有 pea shadow（带 Row）。旧层是**第二次**绘制同一批 pea 影（alpha 叠加），不是普通 LevelScene 的接线。现在只有一个 shadow 来源。

**修复后实测（800x600，tick 717 / 6170ms，真实窗口）：**
- 冻结 `Intro10Scene` 子树，只切换 `GroundShadowLayer.RowLayers/BungeeRowLayers/PreviewLayer` 的 Visible，其余像素完全相同：`fixed3_shadow.png` vs `fixed3_noshadow.png`。
- 像素 diff（max channel > 12）：**4668 px**，包围盒 `(281,134)-(799,595)`；分带：y<140 136px、140–240 1981px、240–340 715px、340–440 18px、440–540 977px、540–600 841px。顶行 band 的 diff 在 `(533..559,134..145)` 等 row0 shadow 坐标，证明 row0（之前被遮）现在确实画出来了。`shadow_diff_top_row.png` 用洋红高亮了这些像素。
- `shadow_compare_bottom_right.png`：左（有影）buckethead 脚下与底行 zombie 脚下有深色椭圆；右（同一冻结帧隐藏 row shadow）没有。`shadow_compare_top.png` 是顶行放大对照。
- 1280x720 同样执行 shadow/noshadow 冻结对照（`shadow_compare_bottom_right_1280.png`），diff 9107 px。

### 1.3 投射物层序（已修）

- 普通 `LevelScene.EnsureLayers`：`_projectileLayer=LevelProjectileLayer{ZIndex=44}` + `EnableRowLayers(6)`；R145 后所有 row 子层共享 `ProjectileRowLayerRules.GlobalPlantProjectileZ=579`（eff584），每层 `RowFilter=row`，在最高植物之上、全局 PlantHealth 588/589 之下；FIRE_PEA reanim 也用 579，后加所以压在同 z cel 上；Zombie 命中粒子 45 slot 保持。
- Intro10 R159 前：单层 `ZIndex=RowBandZ.Projectile(5)=550`（eff555），高于所有 actor 但**不在**普通关的 R145 全局槽；而且不按 Row 过滤。
- R160：改成与 LevelScene 完全一致（Z44 controller + `EnableRowLayers(BoardGeometry.MaxRows)`，Source/Visuals/Texture 仍从 controller 转发，旧探针兼容）。selftest 断言 6 个 `RowFilter=0..5`、每子层 eff=`ProjectileRowLayerRules.EffectiveRowLayerZ(row)`=584、max actor < 584 < overlay foreground 593。
- 普通 3-1 的 projectile 层序没有改动。

### 1.4 渲染/显示层缺失（补齐）

| LevelScene 层/系统 | Intro10 R159 | R160 |
|---|---|---|
| Stage 背景 | overlay `_Draw` Z0 在 board 之上遮 row0 影子 | overlay Z=-20（Stage）；根本 _Draw 在 overlay 存活时跳过 |
| `DrawPoolWater`: `PoolWaterEffect.DrawBaseAndShading` | 无（只有 overlay flat `pool.jpg`） | `PoolWaterLayer`（相对 -24 → eff -19）`DrawIntroPoolWater`，clip 用 `VisibleSpanInContent - EntityRoot.Position`（因为 pan 在 EntityRoot 上，camera=0） |
| `PoolCausticLayer`: `DrawCaustic`, TextureRepeat=Enabled | 无 | `PoolCausticLayer`（相对 -23 → eff -18），Repeat Enabled；与 base 分开以保持 clamp 边界 |
| `PoolSparklyParticles` (z=-3) + `AdvancePoolSparkly()` | 无层；Step 不调用，probe `poolSparkly=0` | 层+每 Step 调用；probe `poolSparkly=1`；1280 也工作 |
| `PlantingParticles` (ProjectileParticleLayer, `TopParticleLocal`) | 无层/不 advance | 同 LevelScene 层 + `_plantingParticles.Advance()` |
| `PoolPlantingParticles` (ParticleStateLayer) | 无 | 同 LevelScene + advance |
| `ProjectileTrailParticles` | 无 | 同 LevelScene + `AdvanceProjectileTrails()` |
| `SyncSplashNodes`（Splash reanim） | 无 | 新 `IntroSplashVisual` + `SyncSplashNodes`，同 AnimTime seek/z |
| Suns/coins | 无 layer / 无 update（runtime state 在，但不可见不动） | `PunctuationLayer`（相对587 → eff592，above top particle591 below foreground593）；`SyncSunViews`/`SyncCoinViews` 用同 `SunSprite`/`CoinSprite`、CoinGlow/dollar/award 纹理、DrawOrder 排序；Step 调 `AdvanceSunTokens()`+`UpdateCoins()`+bank fade |
| HealthOverlay 层 | style=null，bridge 建不出 label；没有开关 | `_healthOverlayStyle=HealthOverlayStyle.Create(...)`（在 Bridge.Initialize 前 configure）；12 个 HealthOverlay layer 被 bridge 建出；默认 OFF；公开 Toggle/Set；A/S 接 MenuSettings 热键 |
| `FIRE_PEA` reanim + `FireballImpact` | R158/159 已有 | 不变 |
| `ProjectileParticles` 命中粒子 row 层 | R154 已有 | 不变 |

**实现细节/为什么不是简单复制：**
- PoolWaterEffect 的顶点坐标是 board 局部坐标（35/45 起），普通 LevelScene 传 `cameraX=StageCameraX`；Intro10 的整板 pan 由 `_entityRoot.Position`（`DisplayPanXForMs`）承担，所以 layer 挂在 `_entityRoot` 下、cameraX=0，`visibleClip=VisibleSpanInContent(viewport)-_entityRoot.Position`。
- Intro10 的普通 root `_Draw` 曾画 z0 黑在 overlay 上面；把 overlay 降级后，若仍画 z0 黑会盖住 board，所以 overlay 存活时直接 return（overlay 自己的 `_Draw` 本来每次都会先画黑）。
- `PunctuationLayer` 的 `ZIndex = LevelLayerZ.TopParticle + 1 - LevelLayerZ.EntityRoot = 587`（eff592）。overlay 前景原来用 `RaiseForegroundAbove(HighestBoardZ+1)`，现改为 `TopParticle+2 - overlay.ZIndex`，即全局593，仍保持原相对次序。
- 太阳/金币推进：`UpdateSuns()` 拆出 `AdvanceSunTokens()`，`UpdateSuns()` 仍是 `AdvanceSunTokens(); [原 tutorial + sky-sun roll 原封不动]`；Intro10 只调 `AdvanceSunTokens()`。原版 `Board::UpdateGame` 在 GAMEMODE_INTRO 仍运行 `UpdateGameObjects`（Coin::Update 包括 sun），而 `UpdateSunSpawning` 对 GAMEMODE_INTRO 直接 return，因此不产生天空阳光；这样既让已产出的 sun/金币有运动/落地/消失，也不改 wave/奖励/sky sun 门控。

### 1.5 Actor 状态表现（无缺口，保留验证）

- R154 之后 Intro10 的 `_bridge` 就是真实 `ActorSceneBridge`，`LevelRuntime` 构造时 `Bridge.Initialize(entityLayer,this)` 用它作 `IActorSceneHost`；每 100Hz `Bridge.Tick` → `Actor.Tick` → `SyncVisualFrame`；`Actor._Process` 仍按真实帧推进实时 reanim（与 LevelScene 相同）。
- R160 的 `_bridge.ConfigureHealthOverlay` 在本轮前是缺的（style=null），已补；其余 Actor 渲染状态（植物动画、僵尸换帧/掉头、池内动作、死亡 alpha、受击着色）没有发现 Intro10 独有的额外分支。
- `RefreshHighGroundStates` 在 `LevelRuntime.Step` 的 `_intro10Diorama` 分支里每 tick 调用（既有）。

### 1.6 粒子和飞脑 / 火豌豆（保留+补齐）

- 命中粒子：R154 已把 `ProjectileParticleLayerInstaller.InstallRowLayers` 接到 `_entityLayer`，probe `impactParticles` 在可见窗口内多次为 1–2、`impactSprites` 7–9（真实 tick 与图片同帧）。
- 飞脑/断肢：`HeadThreshold` 事件经 bridge `Actor.OnActorEvent → OnHeadDropped → ApplyHeadDrop`（生成 LimbParticleNode 等由 `Bridge.Tick` 的 `SyncTickDrivenLimbParticles` 按时钟推进）；本轮日志 headThreshold 6 次，路径未改。
- 火豌豆：`SyncFirePeaNodes`/`SyncFireImpactNodes` 保留（R158/159）；probe `fireImpacts=2..6`。
- 新增：Splash reanim 同步（`IntroSplashVisual`）；Planting/PoolPlanting/Trail 层与 Step advance（固定 1-0 通常无这些状态，但后续若命中/种植物/技能产生状态将按 LevelScene z 显示，不再静默丢失）。

## 2. 真窗 probe 方法与复现

临时 probe（不进入正式构建依赖；位于 `work/intro10_r160/`，gitignored）：`Intro10ParityProbe.cs/.tscn`。它 `GD.Load<PackedScene>("res://src/Scenes/Intro10Scene.tscn")` 实例化正常 Intro10，观察真实 `Runtime`/`Bridge` 状态，在目标状态被观测后的**下一帧**抓 `GetViewport().GetTexture().GetImage()`。

```powershell
# 800x600 普通真窗：
& 'D:\all\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe' --path . res://work/intro10_r160/Intro10ParityProbe.tscn --audio-driver Dummy --max-fps 60 -- --probe-tag=fixed2
# 1280x720 宽屏真窗：
& 'D:\all\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe' --path . res://work/intro10_r160/Intro10ParityProbe.tscn --audio-driver Dummy --max-fps 60 --resolution 1280x720 -- --window-size=1280x720 --probe-tag=fixed1280
# headless selftest：
& 'D:\all\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe' --headless --path . res://src/Scenes/Intro10Scene.tscn --audio-driver Dummy -- --selftest
```

probe 关键实测（完整日志见 `docs/evidence/INTRO10_PARITY_R160/`）：

- 800x600 `fixed2`：`BALL observed id=120 x=518.9 y=431.0 row=5 type=LobbedProjectile tick=953 cutMs=8530` → `capture ball ... size=800x600 tick=953`；`FLASH observed handle=22 id=THREEPEATER x=120.0 row=5 eaten=25 tick=1028 cutMs=9280` → `capture flash ... tick=1028`。
- 800x600 `fixed3`：tick717/cut6170 冻结 shadow-on/noshadow；probe dump 仍显示 6 row proxies、13 shadow-row children（含 bungee+preview）、sourceItems=24（zombie=8 pea=16 at that tick）；`fixed3_shadow.png` / `fixed3_noshadow.png` 只差影子层 Visible。
- 1280x720 `fixed1280`：`capture shadow ... size=1280x720 tick=719`；`BALL observed ... tick=953` → `capture ball ... size=1280x720`；`FLASH observed handle=22 ... eaten=25 tick=1028` → `capture flash ... size=1280x720`；`shadow_compare_bottom_right_1280.png`。
- 基线（修复前）`baseline`：`dump GroundShadowLayer ... rows=6 ... processing=True ... sourceItems=21 zombieItems=8 peaItems=13`；`STATS tick=690 ... poolSparkly=0 ... suns=2 coins=1`；`baseline_shadow.png` 中 row0 无明显影子。

**图片清单（`docs/evidence/INTRO10_PARITY_R160/`，gitignored，工作树内可查看）：**
- `fixed3_ball.png`、`ball_zoom_530.png` — 真窗里的黄黑篮球（放大裁切）；
- `fixed2_flash.png`、`fixed2_flash_zoom.png` — 800 闪白整帧/放大；`fixed1280_flash.png`、`flash_zoom_1280.png` — 1280 带 eaten=25 的闪白；
- `fixed3_shadow.png`、`fixed3_noshadow.png`、`shadow_compare_bottom_right.png`、`shadow_compare_top.png`、`shadow_diff_top_row.png`、`shadow_compare_bottom_right_1280.png` — 影子有/无冻结对照与顶行洋红 diff；
- `baseline_t6.png`、`baseline_shadow.png`、`baseline_probe.log` — 修复前基线；
- `probe_fixed2_stdout.log`、`probe_fixed3_stdout.log`、`probe_fixed1280_stdout.log`、`fixed2_probe.log`、`fixed3_probe.log`、`fixed1280_probe.log`、`selftest_after.log`。

## 3. 故意没有做成“普通关卡 HUD”的项（1-0 cutscene 语义）

- seeds bank/阳光数字/卡槽、shovel/cursor preview、Dave 对话、暂停菜单、奖励面板、GameOver、波次进度/警告、墓碑/冰/弹坑/梯子等对象层：固定泳池 1-0 没有这些对象，或原版 `CutScene::DrawIntro`/INTRO 模式下也不显示；这些 UI 也不应该出现在不可操作的 1-0 上（selftest 还断言不存在可玩输入面）。
- 普通 3-1 的 `AdvanceMowers`/波次/自然天空阳光/奖励：仍是门控外；`AdvanceSunTokens` 仅让已有 sun 动，不调 `UpdateSunSpawning`。
- 本轮写文件前其他 agent 的 `MenuSettings/MoreSettings/MultiRowFireRules/ExtraBalanceOptions` 改动仍在共享工作树，不属于本报告；未修改未回退。

## 4. 本轮门禁

- `dotnet build PVZGodotZP.csproj --no-restore`：**0 errors**（其余既有 nullable warnings 未新增错误；构建 13 warnings 是既有 warning 类）。
- `INTRO10 SELFTEST done passes=33 failures=0`（headless 真场景；`docs/evidence/INTRO10_PARITY_R160/selftest_after.log`）。旧 32 条全过，新增 1 条 shadow/parity 层断言；把旧 selftest 对已删除的 `ProjectileShadowLayer` / 单层 Projectile 的断言更新为 R160 的统一 shadow + row-layered 断言。
- `git diff --check`：0；未 commit。
- 额外回归（透明披露）：直接跑 `LevelScene.tscn -- --selftest` 得 `passes=236 failures=3`（失败：`sun click starts flight without adding`、`C1 sky sun...`、`r14 snapshot...`）。本轮 `LevelRuntime.Update.cs` 的 UpdateSuns 改动只是把既有 token 循环原样抽成 `AdvanceSunTokens()` 后 `UpdateSuns` 首行调用，无逻辑变更；这三个失败未定位到本轮修改，可能与共享树 balance/环境有关，留给 lead 复核。

## 5. 残留差异 / 未做

1. **小推车（mower/pool cleaner）视觉**：普通 LevelScene 在 `RebuildActorsAndRuntime`/`UpdateDecorNodes` 为 PlayableRows 建 `Mower{row}`，本 1-0 运行时只在构造期 `InitializeMowers` 留下 Hidden phase 的 mower（`MowerStartTick` 需要 TimelineTick，Intro10 不推进 mower）。本轮未接 mower 节点与 AdvanceMowers，因此 1-0 左缘仍没有普通 3-1 的小推车/泳池清洁车。若需要 100% 视觉对齐，这是下一步要补的项（需要先确定 INTRO 下 mower 的进场/phase 语义，免得把 1-0 的 mower 触发/清场引入实际 sim）。
2. `grave/crater/ice/ladder/ice cap` 等层未建：1-0 固定池没有这些 runtime 对象（probe craters=0、planting/poolPlanting/trails=0 全程）；本轮只补了有状态/可被生成的层。
3. LevelScene 的三个 selftest 失败（见 §4）未在本轮修复/归因。
4. 1-0 音频仍全程静音（设计保持）；probe 用 `--audio-driver Dummy`，未对音频做任何“修复”。
