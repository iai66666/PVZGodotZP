# 紫卡 R153 定向终审签核（Data seat）

> 对象：`D:\all\项目\PVZGodotZP`，**HEAD `5194281121eaa4134d46468981143b474ba0260e`**（R152 修复提交），工作树干净。只读、未改产品/测试、未 commit；本报告是本席唯一新增文件。本轮限定只复核上轮残余及对应回归，不扩新范围。

## 最终判定：**PASS（定向签核）**

上轮数据证据残余、mech F-05（Imitater 模板吃序）、mech N-01（普通卡 ghost 漂白泄漏）、mech F-09 残余（BodyHeight/Boss/Bungee/高地面）、visual R152-V1（Winter/Cob 卡面过小）**均已在本次代码+实跑复核中关闭**。未发现这些定向修复引入的新阻断。下文残余均为非阻断、未扩大验证。

## 本次门禁/探针（R153 新跑，全部本席自己的日志）

证据目录：`D:\all\项目\DSH工作区\work\w5-research\r153-purple-signoff`。

| 项 | 结果 | 证据 |
|---|---|---|
| `dotnet build` | exit0，0 errors（增量构建）；`core-full`全套无 build 失败 | `build.log` |
| Core full `--no-build` | exit0；**通过 2064 / 失败 0 / 跳过 0 / 总计 2064**；31s | `core-full.log` |
| 隔离 headless `--validate-data` | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=16 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `validate.log`，`validate.err` 0B |
| capabilities `--check` | exit0 current | `capabilities-check.log` |
| **R150GapProbe 800 / 1280** | **均 exit0，11 PASS / 0 FAIL**（新增 R152-V1 bbox pin + R152 N-01 ghost清理；原全绿项无回归） | `gap-800.log`、`gap-1280.log`、对应 `gap-800/`、`gap-1280/` 实截图 |
| **R151TargetLayerProbe 800 / 1280** | **均 exit0，9 PASS / 0 FAIL**（新增 F-05 真实Z01先啃模板；F-09 OnHighGround updates>0） | `layer-800.log`、`layer-1280.log` |

本轮仅抽跑这两个直接命中残项的窗口探针 + 全量 Core；未重跑R149/R148/R147/R146/R147SR，不把它们说成本轮独立重跑结果。

## 1. 数据 evidence 残余 — CLOSED PASS

- `src/Data/GameData/actors.json:4982` P42 改成 `launchRate2500 with interval2500`（原错1500已消失）；`:5242` P44 改 `anim_shooting16f@30 counter50`（原30f已消失）；`:5704` P49 reanim 改 `format.fps=48 (not12)`；`:5047` P43 plantSleep evidence 已改为 implemented 事实。
- 本席用递归 JSON 遍历九株 P41..49 的所有字符串字段（含 reanim/plantSleep/blink/placement/evidence 等嵌套）：**stale hits = 0**（`pending/dataOnly/bodyless/not yet implemented`均无）。旧错词仅在本席扫描的全文件其它历史/zombie条目出现，不属九紫卡，未计入。`R151PurpleFixTests.cs:64-76` 已改为 JsonDocument 递归扫 `evidence` 并 pin 上述4处，2064全量通过。

## 2. MECH F-05（Imitater 模板吃序）— CLOSED PASS

- `src/Actors/PlantStackRules.cs:135-145` 新增实例级 `SlotOf(ActorInstance)`：Imitater模板按spawn捕获的 `ImitaterTargetIsPumpkinPlant/Base/Flying` 分类，morph后的真实target按自身Definition；`:244-276` GetPlantsOnLawn/EatingOrder 现在调用 `SlotOf(plant)`，所以僵尸目标优先级不再依赖插入顺序。`ActorSceneBridge.cs:392` Spawn fills `ImitaterTargetIsFlyingPlant`；`MatchesCached` 的模板预期也已同步。
- 本席实跑 `R151TargetLayerProbe` 800和1280均 **9/0**。关键两行：`real Z01 FindPlantTarget ... target=25 template=25 sunflower=24`（先种Sunflower24、后种target=PUMPKIN模板25，僵尸实际选25）；`real chewing first damages Imitater-target-Pumpkin shell; Sunflower stays untouched | firstTick=11 firstHandle=25 ... hp0=300/300`。随后模板完成morph，真实P31占pumpkin slot且Sunflower不变。上轮F-05“模板视作Normal→先吃Sunflower”的反例已关闭。

## 3. MECH N-01 / visual ghost 泄漏 — CLOSED PASS

- `LevelScene.cs:2502-2518` 非Imitater路径（`imitaterGhostTarget`为空）现在每次显式调用 `_plantCursorGhost.ClearImitaterCopyFilter()`、`_plantGridPreview.ClearImitaterCopyFilter()`，即使 `EnsurePlantPose` 因同poseKey早退也会清。`LevelPlantPoseView.cs:75-80` 对 Body/Head/ExtraHeads 调clear。`ReanimPlayer.cs:1126-1135` 只在 `ReferenceEquals(Material, _imitaterFilterMaterial)` 时清player/各layer，再 `RefreshClipMaterials()` 恢复普通材质，不清普通材质。
- 本席实跑 `R150GapProbe` 800/1280 均 **11/0**。两宽日志都含：`R150G PASS R152 N-01 ordinary Peashooter ghost/preview after Imitater target ghost: washed Material cleared, no tint leakage | ghostMat=null previewMat=null`。本席另目检本次 `gap-1280/ghost_ordinary_peashooter_after_imitater.png`：普通Peashooter为正常鲜绿，已无R152所见漂白残影。

## 4. MECH F-09 残余（geometry / high-ground）— CLOSED PASS（定向，非全E2E）

- 几何data已补：`actors.json:14625` Z_21 BUNGEE `bodyHeight=94`；`:15703-15708` Z_26 BOSS `bodyLeft700,bodyTop80,bodyWidth90,bodyHeight430,attackWidth0`（源Zombie.cpp691-695）；`:15485` Z_33 REDEYE_GARG=154及同Garg rect。ActorCatalog允许boss零attackWidth（与Bungee一致），R151 Core pin实际值 `R151PurpleFixTests.cs:61-62`。
- 消费者不再固定115：`MelonSplashRules.cs:21` zBottom使用 `zombie.BodyHeight`；`BattleProjectiles.cs:546-550` homing锁敌含 `bodyHeight` 参数，`LevelRuntime.Update.cs:776-777` 传 `snapshot.BodyHeight`；Cob/Gloom此前已把BodyTopOffset/BodyHeight送几何，现Boss/Bungee有真数据。`R151PurpleFixTests.cs:90-95` 用Garg154证明homing上段命中/旧115 miss。
- high-ground不再是无赋值默认：`ActorSceneBridge.cs:373-380` Spawn按 `BoardGeometry.IsHighGround`/`IsZombieOnHighGround` 初值，`:1797-1808` `RefreshHighGroundStates` 每Bridge tick后重算 `OnHighGround` 并计 `OnHighGroundUpdates`；`LevelRuntime.Advance.cs` 在 `Bridge.Tick` 后调用。`BoardGeometry.cs:93-94,200-201` 是源谓词（HighGround cell仅HighGround row；retail地形无该row）。本席 `R151TargetLayerProbe` 800/1280 的 `R152 F-09 OnHighGround is assigned live...` 行通过：`plantUpdates=1 zombieUpdates=1 plantHigh=False zombieHigh=False`。
- **保守残余：** retail没有可生成真实HighGround row的关卡，所以只验证“赋值发生且值为源规则应得的false”，未实演true分支；真实Boss/ladder/Dying CobBig端到端仍未跑（与作者报告一致）。此为未验证边界，不是本轮已发现新FAIL。

## 5. VISUAL R152-V1（Winter/Cob 卡面过小）— CLOSED PASS

- `cards.json` 的 `actorCardArt` 已恢复“真实wide cache而非拿绝对aScale当相对”的源几何：MELON_PULT/WINTER_MELON：scale .70, offset(6,10), cache160×120, origin(40,20)；COB_CANNON：scale .52, offset(1,13), cache200×120, origin(20,20)。`CardIdentity.cs:182-183` + `CardCatalog.cs:37-38,265-266` 增加 `ActorArtCacheWidth/Height`（默认120），`RuntimeSeedPacket.cs:241-245`按cache宽高实际Rasterize（高分辨率2W×2H，`:255-258`），`:388-393` frameWidth=60×relative×native/120，故160×.70相对→56px、200×.52→52px，不是上轮15.6/21px。
- **本席实跑** `R150GapProbe` 800/1280 均11/0，新增bbox pin两边都通过：`MELON_PULT native160x120 layout(4.00,12.00,56,42) opaqueBBox(6.45,13.75,36.75,31.15) expected(6,14,37,33)`；`WINTER_MELON same layout opaqueBBox(6.80,12.00,36.40,32.90) expected(6,12,37,35)`；`COB_CANNON native200x120 layout(0.80,16.80,52,31.2) opaqueBBox(3.40,18.62,43.68,24.70) expected(3,19,44,26)` 全部 ok=True。本席目检本次 `gap-800/chooser_all9.png`：Winter蓝帽/紫卡与Cob炮车/紫卡恢复正常大小，不压邻卡也不缩成小点。
- 残余（非阻断）：reanim wide-cache pose高度比1x预烘sheet高少约1.3–2.1px，作者按动画pose差接受并 pin ±2.25px；不是逐像素等于预烘sheet。此处仅验证其尺寸/bbox目标已从“过小1/3~1/4”恢复至源约1px宽/位置，未扩成卡面逐像素美术重做。

## 6. 残余风险汇总（均不阻断本次签核）

- 本轮定向复核只覆盖上述五组；真实Boss/ladder/Dying COBBIG E2E、真实HighGround=true场景、完整ReplayMidlevel含Imitater/mid-morph存档、逐粒子遮挡、听觉、逐像素卡面pose与sheet差异，仍保留未验证。
- 本轮只抽跑800/1280 R150Gap 与 R151TargetLayer，未重跑其它窗口probe；全量Core 2064/0与validate覆盖其余代码。未发现新阻断或新回归。
- 本席未改产品/测试、未commit。本席开始审计时工作树干净；定稿时另见其它席位并发新增的 `INDEPENDENT_PURPLE_MECH_R153_SIGNOFF.md`、`INDEPENDENT_PURPLE_VISUAL_R153_SIGNOFF.md`，非本席改动；本席唯一新增文件为本报告。
