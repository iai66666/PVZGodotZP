# W5 紫卡 R151 FIX — 独立验收逐项修复

> 基线 `043f4e3`，独立报告已 commit。本轮**未 commit**。所有已确认 FAIL 均改产品代码并回归；未做/未直接真窗断言在末节明列。证据目录：`work/w5-research/r151-fix/`。

## 逐条状态

| ID | 处理 | 回归证据 |
|---|---|---|
| D1 | **FIXED** COBBIG `drawScale=.9`；`LobbedShadowStretch=3`；COBBIG shadow offsetX57/offsetY0/scale1/xstretch3；`CobBigProjectile.DrawScale`改读definition；`TryGroundShadowAnchor`乘stretch。 | Core R151/R148：def .9/57/0/1/3；600tick后 height200 falloff .5 → ScaleX1.5,ScaleY.5。 |
| D2 | **FIXED**粒子atlas列数 WinterMelon9、CobCannon_popcorn5、ImitaterClouds2、ImitaterPuffs8、BlastMark1、Puff1。 | Core R151 pin；新粒子真实截图正常（此前1列时动画裁成单格）。 |
| D3 | **FIXED** `LastImitaterTargetId`随 last-pick持久化（可空省略旧档兼容），载入/Restore进Imitater seed；reselect只入队有合法target的Imitater；`ChooserPickSeed`改bool，`launched++`仅成功。 | R149真窗新场景Reselect：磁盘 picks含IMITATER target=PEASHOOTER；new chooser loaded；reselect 6/6 → Battle card IMITATER/PEASHOOTER/cost100。 |
| D4 | **FIXED** P41..49 evidence重写为当前事实，去pending/dataOnly/bodyless/错误timed0.8；P41 reanim.walk/eat/death空串消除不存在动画WARN；P45/P43等shadow evidence base scale改1.0。 | Core R151断言无陈旧词、P41空名、data validate0。 |
| V1 | **FIXED** cards.json actorCardArt新增源比例/偏移：MELON_PULT/WINTER_MELON `.35/(18,19)`，COB_CANNON `.26/(6,22)`；reanim缓存路径不再用默认1/(5,9)越框。 | R151真窗 chooser_all9/bank_purple_A/B 800/1280目检卡框正确；Core pin。 |
| V2 | **FIXED** R150GapProbe设置 `_demoPointer`（不是会被_Process真实鼠标覆盖的forcedMouse），渲染帧后再截图。 | 800/1280 9/0；`ghost_Imitater_Peashooter.png`苍白ghost+valid-cell preview；`ghost_Imitater_invalid_pool.png` hand ghost仍显示、grid preview=false（空pool非法）；其他紫卡/Cattail/Cob有效格。 |
| V3/V-F1 | **FIXED（实测上屏）** 精确源HSL：RGB→HSL, s*=sat,l*=lum,HSL→RGB，正常1.8/.2、less1.2/.3。根因修为 `ReanimPlayer.ApplyImitaterWashedOutFilter` 设置 **player自身 Material**（单遍_Draw真的用），同时仍设各layer；每帧Actor sync后重挂。卡面target art用同公式CPU烘焙（alpha不动），ghost/preview同样Apply；删除自造紫方块badge。 | R149 800/1280各**21/0**。`R149I PASS V-F1 filter material is actual single-pass ReanimPlayer.Material`；`imitater_wash_compare.png`800/1280。800截图区域 copy S=.667,L=.299 vs normal S=.814,L=.256；1280 copy S=.668,L=.297 vs normal S=.827,L=.250。目检copy淡薄荷、normal鲜绿。less-on-screen经真实Actor sync：uniform1.2/.3，800 less S=.705,L=.266（normal .814/.256, full .667/.299）；1280 less S=.711,L=.260（normal .827/.250, full .668/.297）。真实target=LILY_PAD probe lessWashed=true+材质1.2/.3（`layer-*/imitater_target_lilypad_morphed_less_wash.png`）。卡片/ghost washed由同CPU公式+材质；目检苍白。 |
| V4/F-06 | **FIXED** ReanimPlayer新增per-track mTrackColor override；READY每sync只对 `CobCannon_cob` 设 `clamp(200*abs(37-(tick%75))/37+55)/255`；其余轨与body Tint保持白；离开READY清override。 | R150Gap 800/1280 9/0：75/75 tick值匹配公式（min.2157,max1.0），所有其他tracks/body白；`cob_ready_single_track.png`。 |
| V5/F-04 | **FIXED** RowBandZ.Ground(row,offset) 映射源ground；BlastMark=`Ground(TargetRow,2)`下置地面槽；Popcorn/Winter=`Projectile(row)+1`；ImitaterMorph=`ZOrder.Top(400000)`→LevelLayerZ.TopParticle。 | source/Core geometry；真实粒子截图照常显示；Winter两个重载都改51。未做逐粒子像素遮挡实验。 |
| V6 | **FIXED截图** R147SpikerockProbe在阈值截图前隐藏遮挡Garg node，重拍 `spikerock_hidden_hp300_unobstructed.png`（仅少bigspike3）与hp150（再少bigspike2），1280真窗无遮挡清晰可见。 | R147SR 1280 9/0；截图实测1280x720。 |
| F-01/M1 | **FIXED**新增Core `ReanimTimedEvent`归一化进度→tick。数据去旧ticks改progress：Gold `timedEventProgress.4`→tick104；`aboutToSuckProgress.5` → mAnimTime<.5最后elapsed129（130释放）；Cob charge .5→63 shoop；launch .48→169 cob_launch；Imitater .8→96粒子。Whitelist加新keys。 | Core R147/R148/R149改正确预期并全绿；R151 helper pin 104/129/63/169/96。R147P2真窗800/1280各16/0：tick103未报/noitems/no cue、104 items3+cue；AboutToSuck elapsed104 true last129。R150Gap：168tick前cue0，169cue+1；Imitater probe98? 实际 firing stage仍120 morph，粒子96。 |
| F-02/M2 | **FIXED** `SpikeRockTakeDamage`仅`actor.State != ATTACKING`时StartAttack；ATTACKING车内命中只扣50，不重设计数/cue/countdown。旧Core错误pin改：pc70命中后timer70/count1，38tick后pc32/count2 requests only。 | Core World3SpikeweedR117全绿；真窗R147SR 9/0。 |
| F-03/M3 | **FIXED** Z_23 CATAPULT补spikeReaction `{damage:1800,destroysPlant:true}`（同Z13）。 | Core pin两者1800/destroys。R147SR真窗1280：Z_13 HP1350→0 rock150→100，命中timer32 count2未重置；Z_23 HP850→0 rock100→50，命中timer70 count3未重置；各loss50/伤害1800 PASS。 |
| F-05/M4 | **FIXED** Spawn用catalog target definition记 `ImitaterTargetIsBasePlant/IsPumpkinPlant`；MakeActorSnapshot模板按target分类under/pumpkin/normal（真实target morph后按自身）；FindPlantsAtCell/铲取等消费snapshot flags；CanPlantSeedAt加under实际为Imitater模板→false（Board2882-2885）。`ImitaterLessWashed`补canonical下划线ID（HYPNO_SHROOM/POTATO_MINE/LILY_PAD）。 | R151TargetLayerProbe 800/1280各6/0：LILY_PAD空泳池种P49→snapshot IsBasePlant true；模板active时Peashooter同格被拒；morph成P17后Peashooter可种上。PUMPKIN目标套Sunflower→P49 snapshot IsPumpkinPlant true、Sunflower normal false；morph成P31。真实LILY_PAD copy lessWashed+uniform1.2/.3。 |
| F-07/M5 | **FIXED（代码+Core/部分真窗）** Cob KillAll: `Phase==Dead`才跳过（Dying保留给ApplyBurn）、Boss行距归零、geometry传snap.BodyTopOffset+BodyHeight。Z13/Z23/Z24 melee bodyHeight140/140/154及top-13/-13/-38；ExplosionGeometry/Gloom filter用真实top+height；Gloom加Boss行0与source/zombie highGround相等guard，Dy沿用Dead-only。Cob爆炸后 `KillLaddersInCobSquare(cx,cy,1)`按源PixelToGridKeepOnBoard范围清ladder。额外修CobBig teleport minor：tick88 Z=-704未teleport，tick89先teleport再Z+8=-696、X=target+.001，落地仍tick172。 | Core R151 geometry：Garg新rect命中upper-body而旧固定115不命中；Boss/highground guard assertions。R148Cob probe800/1280 20/0。**ladder/boss/dying真实Boss关卡专项未跑**（见未验证）。 |
| F-08/M6 | **FIXED** R146P1Probe解析`--width`，Widescreen/窗口尺寸actual请求，渲染后记录真实texture尺寸。 | 800：logical800x600 render800x600 12/0；1280：logical1066x600 **render1280x720** 12/0，PNG实际1280x720。此前“128012/0”假绿已消除。 |

## 最终门禁

| 项 | 结果 |
|---|---|
| dotnet build | **0 errors** |
| Core | **2064 / 0**（旧2060含修正错误预期；本轮新增 R151 4 tests） |
| validate-data | exit0，levels50 plants49 zombies33 actors82 actorPlants49 projectiles16 cards50 crossIssues0 |
| LevelScene selftest | **239 / 0** |
| git diff --check | 0 |
| capabilities --write | 已重生成 |

真窗 SUMMARY（本轮证据目录）：

| Probe | 800 | 1280 |
|---|---|---|
| R150GapProbe（卡面/ghost valid-invalid/Cob exact pulse+launch169） | **9/0** | **9/0** |
| R149ImitaterProbe（core+reselect+Hsv上屏+less） | **21/0** | **21/0** |
| R151TargetLayerProbe（LilyPad/Pumpkin模板层+真实less） | **6/0** | **6/0** |
| R147P2Probe（GoldMagnet104/129） | **16/0** | **16/0** |
| R147SpikerockProbe（Garg SMASH+unobstructed截图+真实Z13/Z23车撞） | (原hardcode1280) | **9/0** |
| R148CobProbe | **20/0** | **20/0** |
| R146P1Probe（actual1280x720后） | **12/0** | **12/0** |

## 重要证据文件

- 滤镜：`i-800/imitater_wash_compare.png`, `i-1280/imitater_wash_compare.png`, `i-*/imitater_less_wash_on_screen.png`, `layer-*/imitater_target_lilypad_morphed_less_wash.png`。
- 卡：`gap-800/chooser_all9.png`,`gap-1280/chooser_all9.png`,`gap-*/bank_purple_A.png`,`gap-*/bank_purple_B.png`,`i-*/imitater_dialog.png`,`i-*/imitater_bank_target.png`,`i-*/imitater_morphing.png`。
- ghost：`gap-800/ghost_Imitater_Peashooter.png`,`ghost_Imitater_invalid_pool.png`,`ghost_Cattail_valid.png`,`ghost_Cob_Cannon.png` 及1280同套。
- Cob：`gap-800/cob_ready_single_track.png`；粒子 `cob-*/cob_exploded.png`（V5后层序）。
- Spikerock：`sr-1280/spikerock_hidden_hp300_unobstructed.png`,`spikerock_hidden_hp150_unobstructed.png`。
- layer：`layer-800/layer-1280` 的 `imitater_target_lilypad_morphed_less_wash.png`,`lilypad_real_pea_on_top.png`,`imitater_target_pumpkin_template_slot.png`,`imitater_target_pumpkin_morphed.png`。
- Reselect：`i-800/imitater_reselect_complete.png`；磁盘profile字段与日志见i-800.log。
- R146P1实际尺寸见p1-1280.log `VIEWPORT ... render=1280x720` 与PNG。

## 仍未直接验证 / 边界（不冒充全量）

- Ladder grid清除/Boss行归零/Dying ApplyBurn/真实高地守卫：已实现并Core pin guard/geometry；**未在真实Boss/梯子关卡做端到端probe**。Ladder清理范围为impact cx,cy的PixelToGrid square range1。
- 高ground：A常默认false（本移植无board分配highground cell）；只加相等guard与Core mismatch unit test，未创建真实highground场景。
- V5粒子层修正用source映射与截图常规可见性，未逐粒子做遮挡像素实验；BlastMark独立目检仍未被单独隔离。
- 真窗less分支：R149用真实显示材质切LESS target再走Actor per-frame sync验证1.2/.3与HSV；另有真实LILY_PAD morph材质uniform1.2/.3+属性验证；未逐像素测真实LilyPad copy的HSV（截图目检苍白薄荷）。
- R149完整ReplayMidlevelSnapshot（非仅reselect/new scene/chooser字段）与mid-morph存档重放仍未做真窗专项，R149报告既有缺口保留。
- 原版ImitaterDialog完整按钮/tooltip/HasSeedType美术仍是R149简化版；视觉席称非九卡核心阻断。
- 听感未录音；cob_launch真cue+样本映射仍为证据。

## 主要修改文件

`src/Core/ReanimTimedEvent.cs`(new),`FilterEffectLumSat.cs`(new),`RowBandZ.cs`; `src/Actors/{ActorDefinitions,ActorInstance,BattleProjectiles,CobCannonComponent,CombatDamage,ComponentParameterRules,GoldMagnetComponent,ImitaterComponent,ParticleEffects,SpikeweedComponent}.cs`; `src/Level/{ActorSceneBridge,ActorSceneBridge.World3R117,ActorSceneContracts,LevelPlantPoseView,LevelRuntime.Battle,LevelRuntime.GapR150,LevelRuntime.Particles,LevelRuntime.Update,LevelScene.SeedChooser,LevelScene,RuntimeSeedPacket}.cs`; `src/Presentation/Actors/{Actor,PlantZombieActors.R148Cob}.cs`, `src/Presentation/Reanim/ReanimPlayer.cs`; `src/UI/Menus/UserProfileStore.cs`; GameData `actors.json,cards.json,particles.json`; probes `R146P1/R147P2/R147Spikerock/R149Imitater/R150Gap/R151TargetLayer(new)`; tests R147/R148/R149/World3Spikeweed updated + `R151PurpleFixTests.cs`(new). Capabilities regenerated. **未commit。**