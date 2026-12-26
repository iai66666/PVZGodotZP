# W5 紫卡机制独立复核 — R153 FINAL SIGNOFF（机制席）

> 基线：`5194281121eaa4134d46468981143b474ba0260e`（R152 FIX）。只读定向复核；未改产品/测试/数据、未 commit；仓库内只新增本文件。
> 证据目录：`D:\all\项目\DSH工作区\work\w5-research\r153-purple-mech\`（本轮新跑）。
> 范围严格限定：R152 仍开放的 mech F-05（Imitater 模板僵尸吃序）、N-01（ghost washed 材质泄漏）、F-09 残余（BodyHeight/high-ground/几何），并顺带用探针数据确认 R152-V1 卡面缩放与 ghost 泄漏的回归检查。不扩新范围。

## 0. 最终判定：**PASS（本轮定向范围）**

R152 仍开放的 F-05、新回归 N-01、F-09 残余均已关闭；R152-V1 卡面缩放的 bbox pin 在真实探针里通过。独立复跑的门禁与 7 个关键 probe 全绿，未发现新的阻断问题。

## 1. 本轮独立门禁 / 探针（r153-purple-mech）

| 项 | 结果 | 证据 |
|---|---|---|
| `dotnet build PVZGodotZP.sln -c Debug` | exit0，**0 error**（289 个既有 nullable/风格 warning） | `build.log` |
| Core 全量 `--no-build` | exit0，**2064 / 2064 通过** | `core-full.log` |
| `--validate-data` headless | exit0，LEVELS OK levels=50 plants=49 zombies=33 actors=82 actorPlants=49 actorZombies=33 projectiles=16 cards=50 crossIssues=0 | `validate.log` |

| 关键 probe（独立复跑，隔离 APPDATA/Profile） | 结果 | 日志 |
|---|---|---|
| R150Gap 800 / 1280（11 条，含 V1 bbox、N-01、Cob） | **11/0**，**11/0**，exit0 | `gap-800.log`, `gap-1280.log` |
| R151TargetLayer 800 / 1280（9 条，F-05 真 Z01 吃序、high-ground 赋值） | **9/0**，**9/0**，exit0 | `layer-800.log`, `layer-1280.log` |
| R149Imitater 800（滤镜上屏/重选回归） | **21/0**，exit0 | `i-800.log` |
| R147P2 800（Cattail 等旧门禁回归） | **16/0**，exit0 | `p2-800.log` |
| R148Cob 800（Cob 旧门禁回归） | **20/0**，exit0 | `cob-800.log` |

全部探针 exit0、日志无 `EXCEPTION`；1280 截图实测 1280×720（`gap-1280\ghost_ordinary_peashooter_after_imitater.png` 等），800 实测 800×600。

## 2. 上轮未关闭项逐条签核

### F-05 Imitater 模板僵尸吃序 —— **CLOSED / PASS**
- 源要求：Board.cpp:2189-2192 把 `mSeedType==IMITATER && mImitaterType!=NONE` 的模板按 target 分类；同一 `GetPlantsOnLawn` 供 Zombie::FindPlantTarget/Chew 的 EatingOrder（Zombie.cpp:6429-6448）。
- 修复：`src/Actors/PlantStackRules.cs:131-148` 新实例级 `IsImitaterTemplate` / `SlotOf(ActorInstance)`（只在 live template 上按 `ImitaterTargetIsPumpkinPlant/IsBasePlant/IsFlyingPlant` 分类；morph 后按真实 definition）；`GetPlantsOnLawn` 的 `switch (SlotOf(plant))`（:258）改走实例级。`ActorInstance.cs` 新 `ImitaterTargetIsFlyingPlant`，`ActorSceneBridge.Spawn` 从 targetDef.PlantFlying 填。`MatchesCached` 也按模板预期值比较 base/pumpkin，并加入 BodyHeight/OnHighGround 比较。
- 真窗证据（我独立复跑 layer-800/layer-1280 均 9/0）：
  - `R151L PASS real Z01 FindPlantTarget on (Sunflower normal first, Imitater-PUMPKIN template second) selects the Imitater pumpkin shell | planted=True queried=True target=25 template=25 sunflower=24`（先种的 Sunflower handle24 不再抢 EatingOrder）；
  - `R151L PASS real chewing first damages Imitater-target-Pumpkin shell; Sunflower stays untouched | firstTick=11 firstHandle=25 template=25 hp0=300/300`；
  - 仍保留原 6 条：LILY_PAD template snapshot/under 槽与拒绝上种、morph 后真实 P17/P31、less-washed 等。
- 关闭确认：上一轮本席指出的 `SlotOf(plant.Definition)` 断点已不存在，真实僵尸路径与探针均通过。**PASS**。

### N-01 Ghost/preview washed 材质泄漏 —— **CLOSED / PASS**
- 修复：`ReanimPlayer.cs:1126-1137 ClearImitaterWashedOutFilter()` 只重置与自身 filter material 相等的 player/track material 并 `RefreshClipMaterials()`；`LevelPlantPoseView.cs:75-80 ClearImitaterCopyFilter()` 对 Body/Head/ExtraHeads 清除；`LevelScene.cs:2512-2518` 在非 Imitater（`imitaterGhostTarget` 空）路径每次调用两个 view 的 Clear，因此即使 `EnsurePlantPose` 同 poseKey 早退也会清掉旧 washed Material。
- 真窗证据（gap-800/gap-1280 各 11/0）：`R150G PASS R152 N-01 ordinary Peashooter ghost/preview after Imitater target ghost: washed Material cleared, no tint leakage | ghostMat=null previewMat=null`；我目检 `gap-800\ghost_ordinary_peashooter_after_imitater.png`：普通 Peashooter 手拿 ghost 为正常鲜绿、无洗白，且格内 preview 可见。
- 回归：R149Imitater 800 仍 21/0（完整 washed/less-washed/重选/构造回归）。**PASS**。

### F-09 残余（BodyHeight / high-ground / 几何） —— **CLOSED / PASS（残余风险见 §3）**
- 数据补全：`actors.json` 给 Z_21 BUNGEE 加 `bodyHeight=94`；Z_26 BOSS melee=`bodyLeft700,bodyWidth90,bodyTop80,bodyHeight430,attackWidth0`（源 Zombie.cpp691-694）；Z_33 REDEYE_GARG 同 Garg `(-17,-38,125,154)`。`ActorCatalog.cs:887-899` 只为 bungee/boss 允许 0 attackWidth。此前 Garg/Z13/Z23 的 140/140/154 已在上轮确认。
- 几何消费：`MelonSplashRules.cs:21` zBottom 改为 `top+zombie.BodyHeight`；`BattleProjectiles.cs:544-550` HomingSpike `OverlapsLockedTarget(..., bodyHeight=115)`，`LevelRuntime.Update.cs:776-777` 运行时传 `snapshot.BodyHeight`；Cob/Gloom/Explosion 上轮已传 BodyHeight/BodyTopOffset。
- high-ground：`ActorSceneBridge.cs:369-380` Spawn 时按 `BoardGeometry.IsHighGround/IsZombieOnHighGround` 赋值；`:1797-1807 RefreshHighGroundStates(terrain)` 每 Bridge.Tick 后由 `LevelRuntime.Advance.cs:113` 调用赋值并计 `OnHighGroundUpdates`。`BoardGeometry.cs:93` 的 HighGround 只在 PLANTROW_HIGH_GROUND 的 col4..8 成立，retail 表无该 row → 实测全 false 是源正确值，不再是未初始化默认。
- 真窗证据（layer-800/layer-1280 9/0）：`R151L PASS R152 F-09 OnHighGround is assigned live from source board predicates (spawn counters >0; retail cells false) | plantUpdates=1 zombieUpdates=1 plantHigh=False zombieHigh=False`。
- **PASS**：上一轮列出的 Boss/Bungee/Redeye 数据、Winter/Cattail 固定 115、OnHighGround 未赋值三项均已关闭。

### R152-V1 卡面缩放（探针/数据层确认） —— **PASS（视觉席最终签核为准）**
- `CardIdentity/ActorCardArtEntry` 新 `CacheWidth/CacheHeight`，`RuntimeSeedPacket` 的 Rasterize/HD 用真实 wide cache 尺寸（Melon/Winter160×120、Cob200×120）并计入 cache key；cards.json 改为源式相对布局（Melon/Winter .70 offset(6,10)、Cob .52 offset(1,13)），`ResolveActorArtLayout` frameWidth=60×relative×(native/120)。
- 真窗实测（gap-800/gap-1280 11/0 的 `R152CARD` 行）：`MELON_PULT layout=(4.00,12.00,56.00,42.00) native=160x120 opaqueBBox=(6.45,13.75,36.75,31.15)` vs 期望 `(6,14,37,33)`；`WINTER_MELON ...=(6.80,12.00,36.40,32.90)` vs `(6,12,37,35)`；`COB_CANNON layout=(0.80,16.80,52.00,31.20) native=200x120 opaqueBBox=(3.40,18.62,43.68,24.70)` vs `(3,19,44,26)`——全部在探针容差内（pos/width ±1px，height ±2.25px，差值属缓存 pose 的 opaque 范围）。我目检 800 的 `chooser_all9.png`：紫卡/西瓜/Cob 卡面大小正常，无越框或 1/4 小团；1280 PNG 实测 1280×720。
- 注：这是机制席对探针数值与截图的签核；最终像素/UI观感仍以视觉席为准。

## 3. 残余风险（不阻断本轮签收）
- 仍未有真实窗口：Boss/ladder/Dying 的 COBIG E2E；真实 `ReplayMidlevelSnapshot`（含 Imitater target 往返）/mid-morph 存档/重载；其它 39 个 Imitater target；真实听觉；BlastMark 独立像素。
- `OnHighGround` 赋值已真实运行且计数 >0，但 retail 地形无 HIGH_GROUND row → 只有 false live 路径，没有 true 的真窗场景；Core 手工 mismatch 守卫已覆盖逻辑。
- V1 卡面高约短 1.3~2.1px 为缓存 pose opaque 范围差（已写容差）；R152 视觉席可能仍以像素/观感做最终判断。
- build 有 289 个既有 warning（0 error，失败门禁不涉及）。
- 数据 evidence 属数据席范围；本席仅确认 validate-data exit0，未声称复核数据席全部文案。

**FINAL：机制席对 R153 定向复核签收 PASS。** 上轮未关闭的 F-05、N-01、F-09 及 V1 数据/探针层均已关闭；阻塞项无，残余仅限上述已披露未验证项。