# W5 R159 — 1-0 Intro10 子弹/火焰特效动画冻结修复

基线：HEAD `0c02686`（含 R158 的静音与 FIRE_PEA/FireImpact 渲染修复）。**本席未 commit。**
用户实玩 R158 后反馈：1-0 子弹特效动画卡住不动，空中都是静止的火焰贴图；要求检查 FIRE_PEA/FireballImpact reanim 更新并真窗连续帧证明动画推进、粒子帧不冻结；保留 R158 静音等修复。

## 根因（确定）
- `LevelRuntime.StepIntro10Diorama()`（`src/Level/LevelRuntime.Intro10.cs`）是 Intro10 专用的真实 runtime 战斗步进；它只调了 `AdvanceSplashEffects / AdvancePoolPlantingParticles / AdvanceProjectileParticles / AdvanceGraveRiseParticles / UpdateProjectiles`。
- **漏掉了普通 `UpdateBattle()` 每 tick 必调的 `AdvanceFireImpacts()`**。
  - `ApplyFireballImpact` 创建 `FireImpactEffect`（`AnimTime=.25`）并手动 `StepFireImpact` 一次后，就靠 `AdvanceFireImpacts` 每 tick 推进 `AnimTime += .01*24/13` 并在 `>=1` 时移除。
  - Intro10 diorama 里没有调用它 → 所有 `FireballImpact_*` 的 `AnimTime` 永远停在初始帧、`AgeTicks` 永远1、**永远不退休**。R158 修复后的真实日志显示 t=6210 时 `runtimeImpacts=59`、59个 `FireballImpact_*` 节点全部卡在同一帧——正是用户看到“空中都是静止的火焰贴图”。
  - 这不会影响 `FIRE_PEA` 身体：其 `FireElapsedTicks` 在 `FirePeaProjectile.AdvanceMotion` 每 tick 自增，`SyncFirePeaNodes` 每 tick 按公式 seek；R159 采样也确认 FIRE_PEA 的 ReanimPlayer.Cursor 一直在推进。用户看到堆积的静止火焰主因是永不消失的 FireImpact 状态。

## 修复
- `src/Level/LevelRuntime.Intro10.cs::StepIntro10Diorama()` 在 `BattleTick++` 后、其他 effect systems 前新增 **`AdvanceFireImpacts();`**，与 `UpdateBattle()` 的源顺序一致（每 100Hz real Step 一次）。
- 保留 R158 全部：`deferStartupAudio:true`（runtime 静音/无 chooser 音乐）、`Intro10Scene.Fire.cs` 的 FIRE_PEA/FireImpact `AutoAdvance=false` + 每 Step `SeekFramePosition` 同步；未改 R158 静音或源 rate/timing。
- 同步修 R158 旧探针的 impact 像素差取样：FireImpact 现在会正常过期，原取 `impactPlayers[0]` 可能是生命周期最后只剩几像素的旧 effect；改为按 runtime `FireImpacts` 中 `AgeTicks` 最小的活 effect 取样（`FireballImpact_{serial}`），仍用同帧显/隐像素差，未放宽阈值（>20px）。

## 真窗连续帧实测（`R159Intro10AnimProbe`，真实 Intro10Scene、实时 100Hz，不冻结）
日志：`work/w5-research/r159-final/r159-intro10-anim-800.log`、`r159-intro10-anim-1280.log`。**800 / 1280 wide 各 4/0**。
- 800：`frames=807 t=13700 fireTracks=70 fireMultiFrame=69 fireAdvancing=69 notAdvancing=[] impactTracks=65 impactAdvancing=64 maxLiveImpacts=11 maxLiveImpactPlayers=11 particleFrames=177 distinctParticleSignatures=175`。
- 1280：同结构 `fireTracks=70 fireMultiFrame=69 fireAdvancing=69 notAdvancing=[] impactTracks=65 impactAdvancing=64 maxLiveImpacts=11 maxLiveImpactPlayers=11 particleFrames=172 distinctParticleSignatures=170`。
- 逐帧采样同 id 的 `ReanimPlayer.Cursor` / `CurrentGlobalFrame`：
  - FIRE_PEA 例：id75 `elapsed 3->65 cursor 1.65->11.85 gframe1->11 rate57.4`（800）；id66 `elapsed50->61 cursor11.37->19.16 gframe11->19 rate73.7` … 69/69 多帧样本全部 cursor 推进；
  - FireballImpact 例：serial53 `t5910->6220 cursor4.99->11.86 gframe4->11`；serial56 `t6110->6480 cursor3.66->11.86 gframe3->11`（1280：cursor4.77->11.86 等）；64/65 多帧样本 cursor 改变，另1为极短边界样本。**修复前 R158 运行时 59 个 impact 同帧冻结；修复后同时最多11个活 impact，已消失退休，不再堆积。**
  - 命中粒子：每活跃帧取 `RenderItems` 组合签名（数量/首粒子x,y/alpha/ActiveEffects/加权位置）；800 `particleFrames=177 distinctSignatures=175`，1280 `172/170` → 粒子帧随时间变化，不冻结。
- **同一颗火焰豌豆两个时点的真实窗口截图**（800）：id83 row1 `anim_all`25帧；t=6480 `elapsed2 cursor1.477 gframe1 x468.0 y183.7 nodeScreen(523.1,158.7)` → t=6580 `elapsed12 cursor8.865 gframe8 x501.3 y185.4 nodeScreen(553.1,160.4)`（1280同 id/同cursor数值，nodeScreen相应宽屏偏移(511.4→541.6)）。
  - 全图：`r159-final/r159-intro10-anim-800_r159-intro10-anim-800_firepea_anim_t1.png`、`..._firepea_anim_t2.png`（1280同名）。
  - 裁切：`r159_pea_t1_crop.png` / `r159_pea_t2_crop.png`：同一豌豆从 torchwood 火焰右侧飞到更右，火球本体外形/火苗形状已变形推进，不是同一张静止帧。

## R158 回归复测（修复后）
- `R158Intro10RenderProbe` truth re-run：800 `r159-r158probe-800` **6/0**、1280 wide `r159-r158probe-1280` **6/0**。
  - t=6210 `runtimeImpacts=7`（修复前同点59），新 impact `FireballImpact_59 age=7 animTime≈0.379 cursor4.55`；单节点显/隐像素差 800 **689px** bbox(694,404)-(733,431)、1280 **986px** bbox(978,485)-(1025,518)（确认有实际绘制且帧在生命周期中）。
  - FIRE_PEA 单节点显隐差 800 **1495px**、1280 **2137px**；普通 PEA 命中粒子图层显隐差 800 **667px**、1280 **1008px**。
  - 音频仍绿：`cueLogCount=0 maxCueLog=0 tracksSeen=[waterygraves] sawChoose=False sawWatery=True`。
- `R156Intro10HitParityProbe` 复测 `r159-r156probe-800` **7/0**（静音、粒子/伤害连续性不变）。

## 门禁（本席实跑）
- `dotnet build PVZGodotZP.sln -c Debug`：exit0, 0 errors（`work/w5-research/r159-final/build.log`）。
- Core full：**2067 passed / 0 failed / 0 skipped**（`...\core.log`）。
- `--validate-data`：exit0 `LEVELS OK levels=50 ... crossIssues=0`（`...\validate.log`）。
- LevelScene1-1 selftest：**239/0**；Intro10 selftest真窗：**32/0**（`r159-selftest.log`、`r159-intro10-selftest.log`）。
- `git diff --check` 0；**未 commit**（HEAD `0c02686`）。

## R159 改动文件
- `src/Level/LevelRuntime.Intro10.cs`（StepIntro10Diorama 新增 AdvanceFireImpacts();）
- `src/Dev/R158Intro10RenderProbe.cs`（只更新 impact 像素差取样为最年轻活 effect，阈值未放宽）
- 新增 `src/Dev/R159Intro10AnimProbe.cs/.tscn`（真窗逐帧 cursor/frame/粒子签名/同豌豆双时点截图探针）
- 本报告。

## 证据目录 `D:\all\项目\DSH工作区\work\w5-research\r159-final\`
`build.log`, `core.log`, `validate.log`, `r159-selftest.log`, `r159-intro10-selftest.log`, `r159-intro10-anim-800.log`, `r159-intro10-anim-1280.log`, `r159-r158probe-800.log`, `r159-r158probe-1280.log`, `r159-r156probe-800.log`, `r158-before-fix-800.log`（修复前59个冻结 impact 对照）, `r159_pea_t1_crop.png`, `r159_pea_t2_crop.png`，以及 `r159-intro10-anim-{800,1280}_*_firepea_anim_{t1,t2}.png`、`r159-r158probe-*` 显隐对照图。
