# W5 紫卡 R150 — GAP CLOSE（R149可见缺口收尾）

> 基线：R149 commit `536f92c`。未 commit。优先做1–3可见项；4（Imitater重选、真实midlevel replay/mid-morph存档、临时层叠）仍列缺，不在本轮冒充通过。证据目录：`work/w5-research/r150-gapclose/`。

## 1) Imitater 卡面 / 动态费用 / 紫卡标识 / 9紫卡预览

### 生产修改
- `RuntimeSeedPacketRenderer.Draw(..., imitaterTargetId="")`：IMITATER + 合法target时保持**Imitater灰底 cel0**（不是假装target普通卡），插画/actor reanim/价格身份改用target `CardIdentity`；新增 `LastImitaterTargetId` diagnostic。绘制结束后叠紫色方块+浅紫边框作为**紫卡/Imitater标识**（R150自绘标志，不是新原版素材）。
- `DrawCore`：target override仅改变artIdentity与价格读取；IMITATER自身 `ShowPrice`不再遮蔽target费用；普通卡完全走旧路径。target价通过 `FindCost(targetIdentity)` 动态读取；插画用target reanim缓存（含多头部如Gatling/Twin）。
- `Battle HUD`：`CurrentCardHudStates` 的 `CardHudState` 新增可选 `ImitaterTargetId`，从 `BattleCardState`复制；`liveCost` 对Imitater用已解析的 `card.Cost`（target价）， affordability/style用此动态价；`RuntimeSeedPacketRenderer.Draw` 传target。Conveyor path同样透传。
- `SeedChooser`：模态target网格改为原版语义 `DrawSeedPacket(IMITATER,target,grayed?115:255)`——灰底Imitater + 目标卡面 + 目标价格 + 紫标；不推荐target用Grayness115（此前是正常彩卡+黑罩）。bank/flying packet也走 `IMITATER + 已选target`，不再只把seedId替换成target。
- **手拿ghost和格内放置预览**：`UpdatePlantCursorPreview` 对选中Imitater且有target时，seedId/identity=target，actorId通过 `_bridge.TryGetActorIdForSeed(targetSeedIndex)`取真正target actor（不是P49模板），因此 `EnsurePlantPose` 缓存key、缓存首帧、cursor offset与格子预览均为target外观。放置合法性仍由target规则 `CanPlantSelectedAt`决定。
- 真窗自动验证（`R150GapProbe`，800/1280各7/0）：
  - R149 Imitater probe重跑：dialog/ bank/ battle HUD现在可见目标图+紫标+费用100；`imitater_dialog.png` 中0..39变灰底目标卡（PEASHOOTER、SUNFLOWER等）；`imitater_bank_target.png` bank Imitater卡显示Peashooter图/100/紫标；`imitater_morphing.png` HUD原Imitater卡显示Peashooter图+100+紫标（已select后变暗是正常Deactivate）。耗时与冷却仍为target 100/750，R149运行时扣费/替换断言继续全过。
  - R150GapProbe：chooser包含8张高级网格卡GATLING/TWIN/GLOOM/CATTAIL/WINTER/GOLD/SPIKEROCK/COB + Imitater按钮（9/9），截图 `gap-800/chooser_all9.png`、`gap-1280/chooser_all9.png`。
  - SceneA bank真实显示 `[GATLING250,TWIN150,GLOOM150,CATTAIL225,WINTER200,GOLD50]`，`bank_purple_A.png`；SceneB bank `[SPIKEROCK,COB,IMITATER(target Peashooter,cost100),...]`，`bank_purple_B.png`。
  - 9张紫卡逐一 `SelectBattleCard` +真实 `UpdatePlantCursorPreview` handler：手拿ghost与合法格内半透明preview都Visible/IsConfigured，且 `Body.Definition.Name` 分别匹配自己：GatlingPea、TwinSunFlower、GloomShroom、Cattail、WinterMelon、GoldMagnet、SpikeRock、CobCannon；Imitater显示 **PeaShooterSingle**（P_01 target），不是Imitater。Cob用两块Kernel base、Cattail用池中LilyPad、各升级卡用对应base真实`CanPlantSelectedAt`验证格合法。截图 `gap-800/ghost_Cattail.png`,`ghost_Cob_Cannon.png`,`ghost_Imitater_Peashooter.png`及1280同套。
- 说明：HUD卡面没有“冷却秒数/费用第二行”原版UI文字；**Cost数字**已target动态显示，**Recharge**是通过 `card.RechargeTicks` 控制冷却变暗进度（target750）并在R149 probe runtime断言。没有额外杜撰数字。

## 2) 五个缺失粒子已接入

### 数据/资源
- `src/Data/GameData/particles.json` 从43增至**48** systems；从 `asset-pipeline/out/particles/{...}.json` 加入：`gloomcloud`(GloomCloud,8 emitters), `wintermelonimpact`(WinterMelonImpact,1), `blastmark`(BlastMark,1), `popcorn_splash`(PopcornSplash,1), `imitater_morph`(ImitaterMorph,2)。保留原文件indent/字节，最小additive diff（+4178行）。sourceEntry/sourceEntrySha256/emitter fields原样；仅把raw imageFile路径规范到 `particles/<basename>`。
- 新PNG实际复制到 `assets_local/generated/startup_slice/images/particles/`：`WinterMelon_particles.png`,`BlastMark.png`,`CobCannon_popcorn.png`,`ImitaterClouds.png`,`ImitaterPuffs.png`；Gloom复用已有`PuffShroom_puff1.png`。新增粒子IMAGE_SYMBOL entries（WinterMelon_particles,BlastMark,CobCannon_popcorn,ImitaterClouds,ImitaterPuffs）。资产在ignored assets_local，同机验收需保留。

### 运行时挂接
- **GloomCloud**：P43 actors.json `rowAreaAttack.cloudParticle="gloomcloud"`；原Gloom component每次burst已有ReportParticle，4次攻击窗口自动显示紫色云。
- **WinterMelonImpact**：`BattleProjectile.OwnerHandle`从projectile request OwnerActorId填；`SpawnProjectileHitParticles`两个overload（命中zombie/纯地面）在SplatKind gate之前，对`WINTER_MELON`在 `(LastX+30,LastWorldY+30)`，z=`RowBandZ.Particle(row)+1` ReportOwnerParticle("wintermelonimpact")。事件路由走owner actor的 `ActorEventType.Particle` → `SpawnActorParticle` → `ParticleEffectNode`（原ParticleCatalog实际100Hz状态）。
- **BlastMark + PopcornSplash**：Cob BIG爆炸原doomshroom cue位置之前，对owner handle分别报 `(cx,cy)` `blastmark` z=`RowBandZ.Particle(TargetRow)` 和 `popcorn_splash` z同上+1。复用`LevelRuntime.GapR150.cs ReportOwnerParticle`；owner解析为当前ActorState并发ActorEvent，未另造粒子播放器。
- **ImitaterMorph**：原component第80 tick semantic改名 `"imitater_morph"`，位置 `actor.X+40,actor.Y+40`，z=`RowBandZ.Particle(actor.Row)`不变；现在catalog有该system，不再只是空事件。
- Core：`R150GapCloseTests` 5个Theory逐系统 pin SourceName/emitters/sourceEntry/sha/IMAGE symbol实际有image file + Foley test；particle count pin43→48。

### 真窗截图（均为实际Viewport保存）
- **ImitaterMorph**：R149 probe `i-800/imitater_morphed_peashooter.png` 与 `i-1280/...` 捕获到morph瞬间大量白色Clouds/Puffs，覆盖Peashooter位置；证明原Imitater morph粒子不仅事件且有可见渲染。
- **GloomCloud**：R146P1Probe新增“第一次造成20伤害时立即截图”（仅探针改动），`p1-burst/B_gloom_cloud_burst.png`（tick213）与 `p1-burst-1280/B_gloom_cloud_burst.png`可见Gloom周围/僵尸间紫色蘑菇云；原P1 800/1280仍12/0（含4 burst×20伤害逻辑）。
- **WinterMelonImpact**：R146P1Probe `p1/A_gatling_winter.png` 与 `p1-1280/...`可见WinterMelon命中后的蓝/红粒子群；P1 800/1280各12/0。
- **BlastMark + PopcornSplash**：R148CobProbe `cob-800/cob_exploded.png` 与 `cob-1280/...` 可见爆炸区大量白色爆米花PopcornSplash及charred zombie；COB probe800/1280各20/0；runtime无“particle system not found”。BlastMark由同一tick事件在Corn下方一层报出并进catalog，但**没有单独隔离出BlastMark的截图/像素断言**（被密集Popcorn重叠）；保守记作组合视觉证据，不声称单独像素验收。
- 以上800/1280所有日志未出现新增 `particle system ... not found` / ACTOR particle warning。

## 3) Cob READY闪烁 / cob_launch / Imitater滤镜

### Cob READY
- `PlantZombieActors.R148Cob.cs`：StateReady时按 `Host.Tick %75` 三角波 `brightness=0.55+0.45*wave`，调用 `body.SetColorOverride(brightness..,Black)`；离开Ready恢复White并清flag。真实R150GapProbe等待625tick到READY(62)后采样80tick：Tint.R集合从0.55到...明显变化（≥3个值），PASS。
- **简化/缺口**：原版是 `CobCannon_cob` 单轨道GetFlashingColor；我们的ReanimPlayer color override作用到整个Cob player（整株/炮车同步共振），不是只cob轨道；幅度/GetFlashingColor精确公式也未逐字对照，只验证确定性的可见闪烁色变化。

### cob_launch Foley
- 查原版：PvZ-Portable `PvzpLib/PvzpFoley.h` FOLEY_COB_LAUNCH=**76**；`PvzpFoley.cpp:109` pitchRange=**10.0**，candidate `SOUND_COBLAUNCH`=`coblaunch.ogg`, flags0。本仓 `FoleyCueTable.CobLaunch=76`，新增 `["cob_launch"]=new(CobLaunch,["coblaunch.ogg"],10f)`；`AudioDirector` Cues map新增 `["cob_launch"]=Foley("cob_launch")`（之前只有PlayCue请求没有映射）。
- 将真实官方样本 `asset-pipeline/en/sounds/coblaunch.ogg`复制到 `assets_local/generated/startup_slice/sounds/coblaunch.ogg`（26326 bytes）。
- R150GapProbe真实种COB→picked→fired→step55：`rb.Audio.CueLog`中`cob_launch` **+1**，PASS；新Core test pin row76/pitch10/candidate。**未做扬声器实录/听觉主观验收**，只验证注册/实际cue进入及样本文件存在。

### Imitater washed-out 滤镜
- 未改滤镜算法。R149 Imitater probe在800/1280各14/0再通过，normal morph后的ReanimPlayer ShaderMaterial uniform仍被断言为lum1.8/sat0.2。
- **pixel仍未解决/未确认**：本轮morph瞬间新粒子云覆盖了morph后Peashooter截图，无法从该帧肉眼判断去饱和；没有做正常Peashooter vs imitater的像素差/ HSL oracle。less-washed 1.2/.3仅代码路径保留（R149），本轮未跑真实SQUASH等less target、未uniform专项复验。明确不宣称已视觉保真。

## 未关（第4项及上列保真缺）
- Imitater last-pick reselect target未实现；`PersistChooserLastPicks`仍无target。
- 真实 MidlevelResume replay含Imitater target、mid-morph存档/回放未跑；只有R149代码路径/roundtrip字段测试。
- Imitater 200t临时模板的Pumpkin/LilyPad/FlowerPot层叠槽位未按target完整映射。
- Dialog仍自绘简化：无原版LawnDialog按钮/tooltip warning；灰底目标卡+目标价+紫标已可见。
- BlastMark单独像素验收缺；READY仅整player近似；滤镜pixel/less未确认。这些是下一轮独立验收应重点检查点。

## 门禁（最终，未commit）
| 项 | 结果 |
|---|---|
| build | **0 errors** |
| Core | **2060 / 0**（R149 2054 + R150 6新test cases；particle count43→48） |
| validate-data | exit0，levels50 plants49 actors82 projectiles16 almanac49 cards50 crossIssues0 |
| LevelScene selftest | **239 / 0** |
| R150GapProbe 800 / 1280 | **7/0**, **7/0** |
| R149ImitaterProbe 800 / 1280 | **14/0**, **14/0** |
| R148CobProbe 800 / 1280 | **20/0**, **20/0** |
| R146P1Probe(含burst截图) 800 / 1280 | **12/0**, **12/0** |
| R147P2Probe 800 (回归) | 13/0 |
| git diff --check | 0 |

## 主要文件
- Production: `src/Level/RuntimeSeedPacket.cs`(target render+紫标), `src/Level/LevelScene.cs`(HUD card target/liveCost/ghost), `src/Level/LevelScene.SeedChooser.cs`(dialog/bank gray Imitater target packet), `src/Actors/BattleProjectiles.cs`, `src/Actors/FoleyCueTable.cs`, `src/UI/Audio/AudioDirector.cs`, `src/Level/LevelRuntime.GapR150.cs`(new), `LevelRuntime.Host.cs`, `LevelRuntime.Particles.cs`, `LevelRuntime.Update.cs`, `src/Actors/ImitaterComponent.cs`, `src/Data/GameData/particles.json`, `actors.json`, `src/Presentation/Actors/PlantZombieActors.R148Cob.cs`。
- Probes/tests: `src/Dev/R150GapProbe.cs/.tscn`, `src/Dev/R146P1Probe.cs`(+burst截图hook), `tests/PVZGodotZP.Core.Tests/R150GapCloseTests.cs`, `World5M1R87Tests.cs` count48。
- 资产（ignored assets_local）：上述5 PNG + coblaunch.ogg；证据 `work/w5-research/r150-gapclose/`。