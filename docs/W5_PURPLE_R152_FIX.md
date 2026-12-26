# W5 紫卡 R152 FIX — 三席第二轮残项

> 基线 `e0a5345`（独立 R152 报告），未 commit。逐项关闭 R152-V1 / F-05 吃序 / N-01 / F-09 残留 / 数据 evidence 残留。证据：`work/w5-research/r152-fix/`。

## 1. R152-V1 卡面过小（可见阻断）— FIXED，真实 wide cache

根因确认：`.26/.35` 是源 **wide ReanimatorCache 缓冲区**的绝对 aScale；上一轮误当相对scale，导致120模式画15.6/21px。不是继续猜相对数值，而是把源宽缓存真正加入 rasterizer：
- `CardIdentity` / `cardCatalog actorCardArt` 新 `cacheWidth/cacheHeight`（默认120x120）。
- `RuntimeSeedPacket.Rasterize` 从固定 `size×size` 改 `width×height`；按 Identity 的 cache dims/origin 建图，高分辨率也为 `2W×2H`。cache Key包含 `frame=WxH`。
- cards数据：
  - MELON_PULT、WINTER_MELON：**160x120 wide cache**，OriginX=40（源偏移−40），OriginY20；绝对aScale .35 / aOffset(18,19) → 相对 `.70`（.35/.5），等效anchor delta `(6,10)`。
  - COB_CANNON：**200x120 wide cache**，OriginX20,OriginY20；绝对aScale .26 / aOffset(6,22) → 相对 `.52`，anchor delta `(1,13)`。
- `ResolveActorArtLayout` frameWidth =60×relative×(NativeWidth/120)，因此源宽图160×.35=56px、200×.26=52px；宽缓存缓冲区里的透明padding也保留正确。

**bbox pin（R150GapProbe 真窗读取实际 CachedArt/Native bounds，800/1280均断言）**：

| 卡 | 原1x packet_plants cel alpha bbox (PIL量) | 新wide-cache实际opaque bbox (card-local) | pin |
|---|---|---|---|
| MELON_PULT cel10 | (6,14)-(43,47) =37×33 | (6.45,13.75,36.75,31.15) | left/top/width ±1px，height ±2.25px |
| WINTER_MELON cel11 | (6,12)-(43,47) =37×35 | (6.80,12.00,36.40,32.90) | 同上 PASS |
| COB_CANNON cel7 | (3,19)-(47,45) =44×26 | (3.40,18.62,43.68,24.70) | 同上 PASS |

位置与宽度与源sheet一致在约1px内；高度为同一缓存动画pose的opaque范围，比预烘sheet高约1.3~2.1px（已作为pose差写入pin tolerance）。之前约1/4小团/越框两种回归均被bbox pin防回退。800/1280 `chooser_all9.png`、`bank_purple_A/B.png`目检：Winter蓝帽、Cob炮车、Melon西瓜均正常大小且不压邻卡。

## 2. MECH F-05 仍开的吃序 — FIXED

- `PlantStackRules`新增实例级 `SlotOf(ActorInstance)`：若 `IsImitaterTemplate`（IsPlant&&!IsImitaterCopy&&target非空&&有ImitaterComponent），按 Spawn 时记载的target分类 `ImitaterTargetIsPumpkinPlant→Pumpkin` / `ImitaterTargetIsBasePlant→Under` / `ImitaterTargetIsFlyingPlant→Flying` / else Normal；非模板/morph后真实target仍按自身Definition。`GetPlantsOnLawn` switch改调用实例级；EatingOrder/CanTargetPlant/FindPlantTarget全走它。
- ActorInstance新增 `ImitaterTargetIsFlyingPlant`，Bridge.Spawn从targetDef.PlantFlying填。另修 SnapshotMatchesCache 对模板base/pumpkin预期值与BodyHeight/OnHighGround比较，避免模板快照永远cache miss（R152§4低风险）。
- **真实窗口新回归（R151TargetLayerProbe 800/1280各9/0）**：Sunflower先种 normal-slot、Immutater target=PUMPKIN后种在同一格。real `Z_01` 经真实 `ActorSceneBridge.TryGetPlantTarget` 返回 **template P49 handle25**，不是先插入的Sunflower24。继续step：首咬 tick11，模板 HP300下降、Sunflower HP仍300（`imitater_pumpkin_first_chew.png`）。移除测试僵尸后模板完成morph，真实P31占pumpkin slot且Sunflower不变（原6/0扩展为9/0）。

## 3. MECH N-01 ghost漂白泄漏 — FIXED

- `ReanimPlayer.ClearImitaterWashedOutFilter`：仅清除等于自身filter material的player/track Material（root设null，恢复additive/clip通过RefreshClipMaterials），不清普通材质。`LevelPlantPoseView.ClearImitaterCopyFilter`对Body/Head/ExtraHeads调用。
- `UpdatePlantCursorPreview`在非Imitater（imitaterGhostTarget空）路径显式clear两个view，即使EnsurePlantPose poseKey相同早退也会清。
- **真窗回归**：R150GapProbe SceneB先看 Imitater(target Peashooter) ghost（washed），再选普通PEASHOOTER（同actorId/poseKey）。断言 ordinary ghost/preview root Material均为null，截图 `gap-800/ghost_ordinary_peashooter_after_imitater.png` 鲜绿正常（连同格内preview）；800/1280 `R150GapProbe`均 **11/0**。

## 4. F-09 残余 — FIXED

- 数据补全：Z21 BUNGEE BodyHeight=94（已有left−20/width110/top22）；Z26 BOSS melee=`bodyLeft700,bodyWidth90,bodyTop80,bodyHeight430,attackWidth0`（源Zombie.cpp691-694）；Z33 REDEYE_GARG同Garg rect `(-17,-38,125,154)`。ActorCatalog校验允许boss/bungee零attackWidth（源数据本来如此）；FootballHitbox和Chomper旧测试同步成真实Boss rect（Chomper Boss位置调为world rect700..790重叠的mX−450）。
- `MelonSplashRules.InSplashRect`: zBottom=`top+zombie.BodyHeight`，不再115。
- `HomingSpikeProjectile.OverlapsLockedTarget`新增live `bodyHeight`参数（默认115兼容旧caller），runtime传入 `snapshot.BodyHeight`；Core R151测试证明Garg上段point在154命中、旧115 miss。
- **high-ground不是只guard**：ActorInstance增加 `OnHighGroundUpdates`诊断；`ActorSceneBridge.Spawn`及新增 `RefreshHighGroundStates(TerrainKind)`在每次 Bridge.Tick 后用源谓词 `Plant::IsOnHighGround(mPlantCol,row)` ↔ `BoardGeometry.IsHighGround`、`Zombie::IsOnHighGround(PixelToGridX(mX+75),row)` ↔ `BoardGeometry.IsZombieOnHighGround` 赋值并计数。LevelRuntime.Advance每次Bridge.Tick后调用。
- 真窗 R151TargetLayer 新断言：模板Pumpkin及real Z01的 `OnHighGroundUpdates>0`，当前零售地形/格子 `OnHighGround=false`（源表只对 PLANTROW_HIGH_GROUND 且col4..8为true；本移植所有retail terrain均为Normal/Pool/Dirt，且源 Board 没有给cam paign定义该row，因此实际false是正确结果，不是未初始化）。Core mismatch/equality guards仍保留；没有伪造不存在的retail high-ground场景。

## 5. 数据席残余 evidence — FIXED（顶层+嵌套一起扫）

- P43 `plantSleep.evidence`删掉旧 “DataOnly plant…reanim/runtime body is not yet implemented” 段落，改成已实现事实且无残留旧关键词。
- P49 `reanim.evidence` fps12→**format.fps=48**（并注明启动时以rate26/baseFps48换算＝实速26fps）。P44/P48 nested fps12经核对确为12，保留。
- P42顶层 `launchRate1500`→**launchRate2500**（源/plants.json实际2500）。
- P44顶层 `anim_shooting30f`→**anim_shooting16f@30 counter50**（Cattail.json range24..39=16f）。
- R151 Core证据测试升级：用JsonDocument递归遍历 `evidence`（含reanim/plantSleep/shadow等嵌套），统一禁 pending/dataOnly/not-yet-implemented/bodyless；并pin P42/P44/P49/P43具体正确文案。ActorDefinitions.ReanimVisualDefinition新增Evidence属性保留嵌套文本。

## 6. 最终门禁 / 双窗证据

| 项 | 结果 |
|---|---|
| build | **0 errors** |
| Core | **2064 / 0**（更新既有R151数据/几何测试及旧Football/Chomper数据预期；无skip） |
| validate-data | exit0，levels50 plants49 zombies33 actors82 actorsProjectiles16 cards50 crossIssues0 |
| LevelScene selftest | **239 / 0** |
| git diff --check | 0 |
| capabilities --write | 已重生成 |

| 真窗Probe | 800 | 1280 |
|---|---|---|
| R150GapProbe（新bbox pins + N-01+既有全部） | **11/0** | **11/0** |
| R151TargetLayerProbe（新F-05 real zombie吃序 + OnHighGround assigned +原有） | **9/0** | **9/0** |
| R149ImitaterProbe（滤镜上屏/重选回归） | **21/0** | **21/0** |
| R148CobProbe | **20/0** | **20/0** |
| R147P2Probe | **16/0** | **16/0** |
| R146P1Probe（actual wide） | **12/0**（render800x600） | **12/0**（render1280x720） |
| R147SpikerockProbe（硬编码1280） | — | **9/0** |

证据目录中关键图：`r152-fix/gap-800/{chooser_all9,bank_purple_A,bank_purple_B,ghost_ordinary_peashooter_after_imitater}.png`，`r152-fix/gap-1280/...`同套；`layer-800/imitater_pumpkin_first_chew.png`,`layer-800/imitater_target_pumpkin_morphed.png`及1280同套。

## 7. 仍未直接端到端 / 说明（不冒称）

- 真实 Boss/ladder/Dying 的 CobBig关卡专项、完整 ReplayMidlevel/mid-morph 重放、BlastMark 独立隔离像素、真实听觉仍属上轮未验证边界，本轮未扩展。
- 本移植retail地形源表没有 HIGH_GROUND row，因此live OnHighGround实测均false；已改为源谓词赋值（updates>0）并保留Core mismatch guard，未虚构真实高地场景。
- 卡面alpha bbox为真实reanim wide cache pose，与旧预烘sheet的宽度/位置一致约1px，但高度略短1.3~2.1px属动画pose差异，已写入bbox pin tolerance；若要求逐像素等于sheet则需完全改用1x预烘cel（会牺牲HD），本轮按源缓存几何实现。
- R152视觉席提及的Z13 probe `anim_walk not found Zombie_zamboni`已有警告非九紫卡本轮修改，未处理。

未 commit；主要修改：RuntimeSeedPacket/CardIdentity/CardCatalog/cards.json/actors.json；PlantStackRules/ActorSceneBridge/LevelRuntime.Advance/Update/MelonSplashRules/BattleProjectiles/ActorInstance/ActorDefinitions/ActorCatalog；ReanimPlayer/LevelPlantPoseView/LevelScene；R150GapProbe/R151TargetLayerProbe；R151PurpleFixTests/FootballHitboxR61Tests/ChomperR41Tests；capability docs。