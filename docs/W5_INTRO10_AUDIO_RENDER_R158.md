# W5 R158 — 1-0 Intro10 音频回归 + 子弹/命中/火焰豌豆渲染修复

基线：HEAD `cad90a9`（R157 mower 修复保留，4-10 数据回滚）；**本席未 commit**。
用户实玩 R156 后反馈三项：①1-0 原版没有植物/僵尸/种植/命中音效，R156 接真实 runtime 后全响；②子弹命中无可见粒子、火焰豌豆甚至消失；③主菜单→1-0 之间漏出选卡音乐。

## 1) ①③ 音效 / 选卡音乐泄漏 — 根因与修复

### 根因
- R156 为让 Intro10 的“真实 runtime 命中音频与3-1一致”，把 `Intro10Scene._Ready` 构造 `LevelRuntime` 的参数从 R154 的 `deferStartupAudio:true` 改成了 `false`。
- 这解除的是**整个 LevelAudioBridge / runtime 音频闸门**：
  - LevelRuntime 构造末尾 `StartPreviewMusic()` 在 `ResumeAudioSilent==false` 时真的调用 `Audio.PlayPreviewMusic("chooseyourseeds",...)` → 主菜单→1-0/切入 diorama 时漏出选卡音乐（R156 日志确有 `[AUDIO] music start track=chooseyourseeds`）。
  - 之后每次 `UpdateProjectiles` 命中、植物种植/射击等都往 `LevelAudioBridge` 输出 live cue，故 shoot/hit/plastichit/shield_hit/ignite/firepea/chomp 等全响，明显不符原版1-0。

### 修复（`src/Level/Intro10Scene.cs`）
- `new LevelRuntime(..., deferStartupAudio: true, ...)` 恢复静音闸门：构造时 `Audio.SetOutputSilent(true)` + `_deferResumeAudio=true`；
  - `StartPreviewMusic` 的 `ResumeAudioSilent` 分支跳过 `PlayPreviewMusic`，选卡音乐不再实际播放；
  - 所有桥接的 foley/hit/plant cue 均被按 silent 处理，`LevelAudioBridge.CueLog` 保持空；
- **没有**动 `StartupIntroOverlay`／AudioDirector：overlay 自己的原过场音乐 `waterygraves` 按原 timeline 直接播放/淡出，保留。
- 备注：`LevelRuntime.StartPreviewMusic` 的 `GD.Print("LEVEL preview music track=chooseyourseeds ...")` 在 silent 跳过分支仍会打印一行（历史调试打印），但它**没有**调用 AudioDirector，对应 `[AUDIO] music start track=chooseyourseeds` 数为0。

### 真窗实测（`R158Intro10RenderProbe`，800x600 与 1280x720 wide 各 6/0）
- `R158R START state ... audioAvailable=True cueLog=0 track=waterygraves`
- 全程 800: `frames=807 t=13700 ... cueLogCount=0 maxCueLog=0 tracksSeen=[waterygraves] sawChoose=False sawWatery=True`；1280 同。
- 音频日志 `[AUDIO] music start track=` 只有一条 `waterygraves`（fade0.80s/loop）；`music start track=chooseyourseeds` **0条**（`r158-intro10-render-800.log`、`r158-intro10-render-1280.log`）。
- `R156Intro10HitParityProbe` 已更新为 R158 期望（不再要求命中 cues，改断言 CueLog==0+`_silentOutput=true`），并改用 runtime `_nextFireImpactSerial` 做火球命中连续性归因；800 重跑 **7/0**，`cueLog=0 silent=True`、continuity unexplained=0。

## 2) ② 子弹命中粒子 / 火焰豌豆 / 火球命中 — 根因与修复

### 根因（不是“日志说有了”就完事）
- `LevelProjectileLayer._Draw` 对 `projectile.IsFireball` 是**故意 `continue` 不画贴图**：原版 FIREBALL `aImage=nullptr`，实体是单独的循环 `REANIM_FIRE_PEA`；LevelScene 由 `SyncFirePeaNodes()` 自己创建并 seek 这些 ReanimPlayer。
- R156 的 Intro10 只装了 `LevelProjectileLayer`（普通 PEA/雪豆 cel）、`GroundShadowLayer`、`ProjectileParticleLayer` 命中粒子；**没有**移植 `SyncFirePeaNodes()` / `SyncFireImpactNodes()`。
  - 于是豌豆过 Torchwood 被真实 runtime `ConvertToFireball` 后：逻辑上继续飞、有伤害，但 `LevelProjectileLayer` 不画（fireball skip），又没有 FIRE_PEA 节点 → **火焰豌豆肉眼消失**；
  - 火球命中 `ApplyFireballImpact` 产生的 `_runtime.FireImpacts` 是 `REANIM_JALAPENO_FIRE`（13帧 `fireball_impact`），Intro10 无节点绘制 → **命中处空掉**；
  - 普通 PEA 的 `ProjectileParticleSystem`/六条 row layer 其实已挂在 `_entityLayer`（R156 截图可见但很小、且中间几行被过场 logo 大面积盖住，容易被当作没有）。R158 用**冻结帧隐藏图层像素差**而不是只数 RenderItems，逐帧证明其确实绘制可见。

### 修复
- 新增 `src/Level/Intro10Scene.Fire.cs`（partial `Intro10Scene`）：按 `LevelScene.World3R118.cs` 同一实现移植：
  - `SyncFirePeaNodes()`：遍历 `_runtime.Projectiles` 的 `FirePeaProjectile`，每 id 新建 `ReanimPlayer`（`AutoAdvance=false`，`anim_all` 25帧，`ZIndex=ProjectileRowLayerRules.FireReanimZ(row)`），挂到 `Intro10Scene._entityRoot`（与 actor/projectile 层同一 Canvas 树，`Z=5` 之上相对行 z）；位置 `(X+ReanimOffsetX, Y+FireReanimOffsetY)`、高亮/反向镜像/`Scale`、按 `FireElapsedTicks*FireAnimRate*0.01/frames*(frames-1)` seek，死亡即 QueueFree。
  - `SyncFireImpactNodes()`：按 `_runtime.FireImpacts` 建 `FireballImpact_{serial}` ReanimPlayer（`fireball_impact`，13帧，`AutoAdvance=false`，`state.ZIndex`），位置 `(state.X,state.Y)`、scale `(0.7,0.4)`、seek `AnimTime*(frames-1)`，生命周期结束移除。
- `Intro10Scene.StepBoardTick()` 在 `_runtime.Step()` 后每次调用 `SyncFirePeaNodes(); SyncFireImpactNodes();`；`LoadIntroBoard` 后也同步一次。
- 未改普通 PEA 渲染/粒子系统本身；`R156` 的粒子层/阴影仍保留。

### 真窗逐帧像素证明 `R158Intro10RenderProbe`（800 & 1280 wide 各6/0）
方法：真实 Intro10Scene `_Process` 实时跑；检测到目标时 `Engine.TimeScale=0` 且 `scene.ProcessMode=Disabled` 完全冻结，同一帧截两张 RGBA：可见图 vs 隐藏目标节点/图层后的图，逐像素差。

| 对象 | 800 证据 | 1280 证据 |
|---|---|---|
| 普通 PEA 命中粒子层 | t=7050, ActiveEffects 帧 items=16, 取样 item=(528.5,405.8) `PeaParticles.png` row3 alpha1.0；隐藏6条 `ProjectileParticleLayer`（Z 45/145/245/345/445/545）差 **663 px**, bbox (556,347)-(594,409) | 差 **989 px**, bbox (815,412)-(860,491) |
| FIRE_PEA 本体 | t=6210 id71 x=619.1 y=539.5 row5 FireElapsed47 rate50.7；`FirePeaProjectile_71` `anim_all` 25f, pos(594.14,514.49), Visible=True；仅隐藏该节点差 **1016 px**, bbox (691,536)-(740,570) | 差 **1491 px**, bbox (965,643)-(1033,684) |
| 火球命中 REANIM_JALAPENO_FIRE | t=6210 runtime FireImpacts=59；`FireballImpact_1:fireball_impact:13f:pos(485.97,58.61) scale(.7,.4)`；仅隐藏该节点差 **49 px**, bbox (556,71)-(599,79) | 差 **67 px**, bbox (812,86)-(864,96) |

- 800 当帧共 `aliveFirePeas=7`、fire/reimpact 全程都在（`firstFireTick=5910 firstImpactTick=5910`）；1280同。
- 可见图 `work/w5-research/r158-final/r158-intro10-render-800_r158-intro10-render-800_firepea_visible.png`：真实截图可见多行 Torchwood 火焰豌豆本体（25帧 REANIM_FIRE_PEA）与击中僵尸处的火球爆炸痕迹；修复前该图应是普通豌豆或空。
- 命中粒子的可见裁切 `r158_hit_crop_x6.png`：真实截图中僵尸/铁桶身上绿色 PEA 溅射点（并非仅内存 RenderItems）。全图 `..._hit_particles_visible.png` vs `..._hit_particles_layer_hidden.png` 对照可复现。
- 另：`r158-final/r158-intro10-render-800.log` 与 `...-1280.log`含所有 HITFRAME/FIREFRAME/IMPACTFRAME/RESULT/PASS; 1280截图同名1280。

## 门禁（本席实跑）
- `dotnet build PVZGodotZP.sln -c Debug`：exit0, 0 errors（`work/w5-research/r158-final/build.log`）。
- Core full：**2067 passed / 0 failed / 0 skipped**（`...\core.log`）。
- `--validate-data`：exit0 `LEVELS OK levels=50 ... crossIssues=0`（`...\validate.log`）。
- LevelScene1-1 selftest headless：**239/0**（`...\r158-selftest.log`）。
- Intro10 selftest真窗：**32/0**（`...\r158-intro10-selftest.log`）。
- `git diff --check` 0；**未 commit**。

## 改动文件（R158）
- `src/Level/Intro10Scene.cs`（deferStartupAudio true；Step/Load 调 Fire sync）
- `src/Level/Intro10Scene.Fire.cs`（新：FIRE_PEA + FireImpact visuals）
- `src/Dev/R156Intro10HitParityProbe.cs`（更新为静音断言 + _nextFireImpactSerial 连续性）
- `src/Dev/R158Intro10RenderProbe.cs/.tscn`（新真窗像素差/音频探针）
- `docs/W5_POOL_INTRO_STORE_R156.md`（顶部加 R158 更正注）
- 本报告。

## 证据索引 `D:\all\项目\DSH工作区\work\w5-research\r158-final\`
`build.log`, `core.log`, `validate.log`, `r158-selftest.log`, `r158-intro10-selftest.log`, `r158-intro10-render-800.log`, `r158-intro10-render-1280.log`, `r158-r156probe-800.log`, `r158_hit_crop_x6.png`，以及 `r158-intro10-render-{800,1280}_*_{hit_particles_visible,hit_particles_layer_hidden,firepea_visible,firepea_layer_hidden,fire_impact_visible,fire_impact_hidden}.png`。
