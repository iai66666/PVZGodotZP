# W5 紫卡机制独立复核 — R152（机制席，第二轮）

> 基线：`9586afef7612ebe423e48b758fce7585260bf08d`（R151 FIX；其父 `69ccc61` 含独立 R151 三席报告）。只读复核；未改产品/测试/数据、未 commit；只新增本文件。
> 证据目录：`D:\all\项目\DSH工作区\work\w5-research\r152-purple-mech\`（本轮新跑）。
> 注：写本文件前工作树已有另一席的 untracked `docs/INDEPENDENT_PURPLE_DATA_R152.md`，不是本席产生，本席未读改。

## 0. 结论
- **门禁独立复跑全绿**：build exit0/0 error/0 warning；Core **2064/2064**；validate-data exit0（levels50 plants49 actors82 projectiles16 crossIssues0）；13 次 probe 全部 exit0/0 exception，摘要全部与作者声称一致。
- 上轮 F-01/F-02/F-03/F-04/F-06/F-08 **CLOSED**；F-07 **代码级 CLOSED（ladder/Boss/Dying 的真关卡 E2E 仍未验证）**；**F-05 只关闭了快照/放置层，仍有一个真实机制缺口（未 CLOSED）**；F-09 **PARTIAL**（Garg/Zamboni/Catapult 已修，Boss/Bungee/Winter/Cattail/high-ground 残）。
- **新发现 N-01（medium，未覆盖）**：R151 给 Imitater 手拿 ghost/格内 preview 新加的 washed 材质没有清理路径；从 Imitater(target X) 切回普通 X 卡时 `EnsurePlantPose` 因 poseKey 相同早退，普通 X 的 ghost/preview 会继续被漂白。
- 机制席复判：**R151 的大部分 FAIL 确已修好；R152 仍为有条件不通过**——F-05（战斗吃序）与 N-01（普通卡 ghost 被漂白）需修，F-09 残余与各未验证项保留为风险。

## 1. 本轮独立门禁 / 探针

| 项 | 结果 | 本席证据 |
|---|---|---|
| `dotnet build PVZGodotZP.sln -c Debug` | exit0，0 error，0 warning | `r152-purple-mech/build.log` |
| Core 全量（`--no-build`） | exit0，**2064 / 2064** | `r152-purple-mech/core-full.log` |
| `--validate-data` | exit0，LEVELS OK levels=50 plants=49 ... actors=82 ... projectiles=16 ... cards=50 crossIssues=0 | `r152-purple-mech/validate.log` |

| 探针（独立复跑，隔离 APPDATA/Profile） | 800 | 1280 | 证据 |
|---|---|---|---|
| R146P1 | `pass=12 fail=0` | `pass=12 fail=0`，`VIEWPORT logical=(1066,600) render=1280x720`，PNG 实测 1280×720 | `p1-800.log`, `p1-1280.log` |
| R147P2 | `pass=16 fail=0` | `pass=16 fail=0` | `p2-800.log`, `p2-1280.log` |
| R147Spikerock | —（probe 硬编码 1280） | `pass=9 fail=0` | `sr-1280.log` |
| R148Cob | `pass=20 fail=0` | `pass=20 fail=0` | `cob-800.log`, `cob-1280.log` |
| R149Imitater | `pass=21 fail=0` | `pass=21 fail=0` | `i-800.log`, `i-1280.log` |
| R150Gap | `pass=9 fail=0` | `pass=9 fail=0` | `gap-800.log`, `gap-1280.log` |
| R151TargetLayer | `pass=6 fail=0` | `pass=6 fail=0` | `layer-800.log`, `layer-1280.log` |

全部 13 次 exit0 且日志无 `EXCEPTION`。方法同 R151：`r152-purple-mech/run-probes.ps1`，每个 tag 独立 appdata/temp/profile；窗口化 console exe；未跑 selftest/golden（非本席必跑项）。

## 2. 逐条 closure（对 R151 F-01..F-09）

### F-01 `ShouldTriggerTimedEvent` 归一化 —— **CLOSED / PASS**
- 本仓新增 `src/Core/ReanimTimedEvent.cs:13-30`：`FirstTick(frames,rate,progress)` 用 `progress*frames/(0.01*rate)` 取严格越界的首个 tick；`AnimationTime` 按 100Hz float 累加。`R151PurpleFixTests.cs:19-31` 钉 104/63/169/96 与 AboutToSuck 129/130；数据改为 `timedEventProgress .4`/`aboutToSuckProgress .5`、`chargeCueProgress .5`/`launchCueProgress .48`、Imitater `.8`（已移除旧 ticks 字段，`TryGet('timedEventTicks')` false）。
- 代码接线：`GoldMagnetComponent.cs:59-81,203-231`；`CobCannonComponent.cs:43-50,94-98,147-151`；`ImitaterComponent.cs:29-41,75-85`。
- 我复跑的证据：p2-800 `elapsed=103 no item/0 cue`、`tick104 items3 fired`、`AboutToSuck elapsed104 true last=129`；gap-1280 `earlyCues=0 at first168`、第169 tick `cob_launch` 新 cue=1；Core `R149ImitaterCoreTests.cs:47-48` 钉 96 tick 粒子。**5 个归一化阈值全部与源公式/资产帧数一致**。

### F-02 Spikerock 重启 —— **CLOSED / PASS**
- `SpikeweedComponent.cs:164`：`SpikeRockTakeDamage` 只在 `State != StateAttacking` 时 `StartAttack`。
- 我复跑 sr-1280：Garg SMASH `attackCount=2, state=1 timer=60`（旧 R151 是 count3 且被重置）；`Z_13` 命中 `hitTimer=32 prevTimer=33 count=2 prevCount=2`；`Z_23` `hitTimer=70 prevTimer=71 count=3`。Core `World3SpikeweedR117Tests.cs:444-462` 已改正确预期（pc70 后 timer 70、AttackCount 1，38 tick 后 pc32，2 次请求）。PASS。

### F-03 Catapult spikeReaction —— **CLOSED / PASS**
- `actors.json` Z_23 已加 `spikeReaction{damage:1800,destroysPlant:true}`，R151 Core `R151PurpleFixTests.cs:54` 钉 Z_13/Z_23；`ActorSceneBridge.World3R117.cs` 旧逻辑即消费它。
- 我真窗 sr-1280 两条：`Z_13 rockHP=150->100 zombieHP=1350->0`；`Z_23 rockHP=100->50 zombieHP=850->0`，各自只 -50、不重启。PASS。

### F-04 Imitater 重选 —— **CLOSED / PASS**
- `UserProfileStore.cs:155,445-481,802-848`：新增 `LastImitaterTargetId`，SaveLastSeedChoice 带 target（旧档 null 省略兼容），LoadLastSeedChoiceTarget 只当 last picks 含 IMITATER 才返回；`LevelScene.SeedChooser.cs:345-351,381-405,1396-1440` 载入/写回/重选计划恢复 target；`ChooserPickSeed` 改 bool，`LaunchChooserReselectPick` 只在成功时 launched++（:436-447）。
- 我复跑 i-800（21/0）关键行：`last-pick history persists IMITATER target ... target=PEASHOOTER`；新场景 `_chooserLastPicksImitaterTarget==PEASHOOTER`；`real Reselect ... ticks=76 bank=6 selection=[IMITATER,...,REPEATER] target=PEASHOOTER`；`reselect -> Let's Rock -> Battle ... target=PEASHOOTER Cost=100`。1280 同 21/0。PASS。

### F-05 Imitater 200t 模板层叠/吃序 —— **PARTIAL / 仍 FAIL**
已修/已证：
- `ActorInstance.cs:33-36` 新 `ImitaterTargetIsBasePlant/IsPumpkinPlant`；`ActorSceneBridge.cs:376-382` 在 Spawn 时按 target definition 记录；`:1760-1766` `MakeActorSnapshot` 对 `!ImitaterCopy && ImitaterComponent存在 && target非空` 的模板用 target 分类。`LevelRuntime.Battle.cs:566-570` 对 under 模板禁止上种（源 Board.cpp 2882-2885），`CanPlantSeedAt`/`FindShovelTarget` 走 snapshot flags。
- `R151TargetLayerProbe` 我复跑 800/1280 均 6/0：LILY_PAD template snapshot IsBasePlant=true、上种 Peashooter 被拒、morph 后真实 P17 下种正常；PUMPKIN template snapshot IsPumpkinPlant=true，Sunflower 仍 normal；morph 后 P31 为 pumpkin。

**仍未修（静态可证）**：
- 吃序/僵尸目标仍走 `ActorSceneBridge.cs:1300-1308 TryGetPlantTarget → PlantStackRules.FindPlantTarget`（`EnsurePlantInstances()` 的 ActorInstance 列表）；`PlantStackRules.cs:224-246 GetPlantsOnLawn` 用 `SlotOf(plant.Definition)`（:113-125，只认 definition 的 pumpkin 组件 / aquaticBase / plantFlying），:238 switch 未看 `ImitaterTarget*`；`CanTargetPlant` :332-338 用其 `GetTopPlantAt(EatingOrder)` 做 CHEW 顶层过滤。
- 源 `Board.cpp:2189-2192` 的 `GetPlantsOnLawn` 把 `mSeedType==IMITATER && mImitaterType!=NONE` 植物按 target 分类，**同样供** `Zombie::FindPlantTarget`（Zombie.cpp:6429-6448）/Chew 使用。
- 直接反例：R151TargetLayerProbe 自己的场景（先种 Sunflower，再在其上种 Imitater-target-PUMPKIN）中，snapshot 说模板是 pumpkin，但 PlantStackRules 视它 Normal，`GetPlantsOnLawn` 的 normal 槽先遇到 Sunflower → Chew 的 EatingOrder 返回 Sunflower；僵尸会先吃/伤 Sunflower，而源先吃作为南瓜壳的 Imitater 模板。模板先于 Sunflower 时又因同一 normal 槽先遇到模板而“碰巧”正确 → 行为依赖插入顺序。
- 因此 R151 的 F-05 只关闭了 **放置/铲取/CanPlantAt 层**；战斗吃序（该层叠最重要的效果）没有回归测试并仍不正确。**本席判 F-05 未 CLOSED。**

### F-06 Cob READY 闪色 —— **CLOSED / PASS**
- `PlantZombieActors.R148Cob.cs:38-53` 改为只 `body.SetTrackColor("CobCannon_cob", gray)`，`gray=clamp(200*abs(37-age)/37+55)/255`；`ReanimPlayer.cs:887-912,1700,1828` 的 per-track override 被正常绘制路径 `EffectiveTintForTrack` 消费；`CobCannon.json` 实测确有 track `CobCannon_cob`（见本席 `cobtracks.py`）。
- 我复跑 gap-1280：`matched=75/75 min=0.2157 max=1.0000`，且其余 track/body Tint 白；源码 `GetFlashingColor` 973-981 逐值一致。PASS。

### F-07 COBBIG ladder/Boss/Dying/几何 —— **代码级 CLOSED；E2E 未验证**
- `LevelRuntime.Update.cs:483-509`：只有 `Phase==Dead` 跳过（Dying 给 ApplyBurn），`!snap.IsBoss && rowdiff>1`；几何追加 `BodyTopOffset, BodyHeight`；`LevelRuntime.GapR150.cs:14-32 KillLaddersInCobSquare` 由 `Update.cs:506` 调用；我读到移除 `_ladders` 及存活标记。
- `CombatDamage.cs:230-253` Gloom filter 加 BodyHeight/Boss 行归零/highGround 相等；`ActorSceneBridge.World3R117.cs:73-101` 传 `snapshot.BodyHeight/IsBoss/OnHighGround`；`ParticleEffects.cs:1023-1033` circle 用 top/height；`BattleProjectiles.cs:593-618` CobBig 改为 tick88 不 teleport、tick89 teleport 后 Z=-696/X=targetX+.001（与源一致），Core `R148PurpleP3aTests.cs:91-108` 钉。
- Core `R151PurpleFixTests.cs:61-72` 只用合成参数测几何/守卫；**真实 ladder/Boss/Dying 关卡没有 probe**（R148CobProbe 未改动，仍只 Z01 普通僵尸）→ 功能代码看成立，但 E2E 留风险。

### F-08 R146 “1280” 假绿 —— **CLOSED / PASS**
- `R146P1Probe.cs:23,29,42` 解析 `--width`、按宽设 Widescreen/WindowSetSize 并打印 `VIEWPORT`。我复跑 `p1-1280.log`：`R146P VIEWPORT logical=(1066,600) render=1280x720 requested=1280`，`R146P SUMMARY pass=12 fail=0`，PNG 实测 1280×720；p1-800 仍 800×600。PASS。

### F-09 几何/Boss/high-ground 泛化 —— **PARTIAL（残余）**
- 已修：`actors.json` 的 Z_13/Z_23/Z_24 加了 `melee.bodyHeight=140/140/154`（`R151PurpleFixTests.cs:55-56`）；`GloomAreaDamageFilter` 的 bodyHeight 参数、Cob 的爆炸 radius 都消费它。
- **未修完**：`ActorSnapshot.BodyHeight = Definition.Melee?.BodyHeight ?? 115f`（`ActorSceneBridge.cs:1780`）；`Z_26 BOSS` 的 melee 仍为 null（本席 `bodyrect.py` 列出所有 33 zombie，只有 Z_13/23/24 非默认），源 `mZombieRect Boss=Rect(700,80,90,430)`，本仓仍 36/42/115 默认；Z_21 BUNGEE 源 94 高也仍 115。`MelonSplashRules.cs:21-23` 与 `BattleProjectiles.cs:549`（Cattail homing）仍是固定 115。
- **high-ground**：`ActorInstance.cs:110-111 OnHighGround` 全仓无赋值（git grep 仅定义/默认），所以新加的 `sourceOnHighGround != zombieOnHighGround` 在实际运行时恒通过，未还原屋顶高地规则。

## 3. 新问题 N-01：Imitater ghost 的 washed 材质会泄漏到普通卡 ghost

- 新代码 `LevelScene.cs:2502-2511`：当选中 IMITATER 且有 target 时，`EnsurePlantPose` 后用 `imitaterGhostTarget` 对 `_plantCursorGhost` / `_plantGridPreview` `ApplyImitaterCopyFilter`；`LevelPlantPoseView.cs:65-71` 直接对 Body/Head `ApplyImitaterWashedOutFilter`；`ReanimPlayer.cs:1123-1135` 把 `_imitaterFilterMaterial` 赋给 `Material`（含 player 自身，正确上屏）。
- 但 `EnsurePlantPose` 的复用键（`LevelScene.cs:2263-2271`）只含 `actorId + ActorArtAnimation/AnimTime/CacheScale/Origin`，**不含 imitater target 状态**；若 poseKey 与已配置的普通目标卡相同，函数直接 return，随后不满足 `string.IsNullOrEmpty(imitaterGhostTarget)` 时不会再清 filter；`LevelPlantPoseView` 没有 ClearImitater 方法，只有 `ReanimPlayer.cs:269/284` 的 Configure 清 `Material=null` 会清，但复用路径不 Configure。
- 可复现路径：选 Imitater(target=PEASHOOTER) 查看 ghost（已漂白）→ 点取消 → 选普通 PEASHOOTER 卡：actorId/art 参数同 Peashooter，poseKey 相同 → 继续用漂白 Material。反向（普通先→Imitater后）正常因为后 apply。
- 现有 probes 未涵盖：R150GapProbe 在 Scene B 的 Imitater 之前处理 Spikerock/Cob，之后未选普通 Peashooter；R149/R151Layer 不测普通卡 ghost；所以 13 个全绿未暴露。此项是 R151 ghost 滤镜修复引入的副作用，非 R150 旧账。**需修**：poseKey 加 washed 状态或切回非 Imitater 时清材质（并补回归）。

## 4. 其他残余 / 非阻断
- `SnapshotMatchesCache`（`ActorSceneBridge.cs:1813-1823`）仍用 `state.Definition` 的 base/pumpkin 去比 snapshot；对 Imitater 模板（snapshot 按 target）永远不相等 → 每次 SnapshotActors 都重算模板 snapshot。结果正确但 O(n) 无效分配；若模板很多或高频调用，性能风险（低）。
- R151 FIX 报告承认的未验证项我复核后仍成立：真实 ladder/Boss/Dying 的 COBIG E2E；high-ground（代码实际恒 false）；Boss 几何（见 F-09）；真实 `ReplayMidlevelSnapshot`（含 target 往返）/mid-morph 存档/重载；其它 39 个 Imitater target；真实 SQUASH 等 less-washed 目标（R149 probe 是把已 morph 的 copy `ImitaterTargetId='SQUASH'` 改 field 测材质，不是真实 Squash 目标 morph）；R149Dialog 原版按钮/tooltip/视觉仍简化；听觉/逐像素遮挡未测。
- R149I 的 `real Reselect` 行 `launched=0/0` 是因为 `FinishChooserReselectIfDone` 已重置计数后再打印；不能拿它单独当失败，实际 bank=6/selection 含 IMITATER/target 正确（上文）。

## 5. 结论与建议

- **已关闭：F-01, F-02, F-03, F-04, F-06, F-08；F-07 代码级关闭（E2E 留风险）。**
- **未关闭：F-05（僵尸吃序/PlantStackRules 未按 target 分类）**；**F-09 残余**（Boss/Bungee/Winter/Cattail 几何、high-ground 恒等）。
- **新问题：N-01**（普通卡 ghost 在 Imitater 后复用 pose 被漂白）。
- 建议：修 F-05（PlantStackRules 的 `SlotOf/GetPlantsOnLawn` 接受 ActorInstance 的 target layer 或 template override）+ N-01（poseKey 加 imitated/wash 状态或显式清 Material），补一条“Sunflower 先种 + Imitater-PUMPKIN 模板 → 僵尸先啃模板”和“Imitater ghost → 普通同卡 ghost 无漂白”的探针。其余残余列 §4。

**机制席第二轮判定：R151 修复质量明显改善、绝大多数 FAIL 关闭；但因 F-05 仍开放与 N-01 新回归，R152 仍不签收。**