# W5 紫卡 Phase3b — IMITATER（R149）

> 基于 R148 commit 064b4fb，未commit。IMITATER(P_49) 纵向核心已实现：对话框选target、动态费用/冷却、template种植、200t→anim_explode→120t→目标替换、target标记、过滤材质、chooser快照/action带target。**全部49 plants 现 implemented**。真窗R149ImitaterProbe 800/1280 各 **14 PASS /0 FAIL**。

## 读过的原始参考
- `work/pvz_research/asset-pipeline/ref/PvZ-Portable/src/Lawn/Widget/ImitaterDialog.cpp` 全文188行：500x600 modal、GetSeedPosition 8列(54px步长, 40+col54/112+row71)、只列 seed<SEED_GATLINGPEA(0..39)且HasSeedType、gray=allowed||notRecommended、标题CHOOSE_SEED_TO_COPY、MouseDown非禁止→chosenSeed[IMITATER].seedState=IN_CHOOSER/mImitaterType/ClickedSeedInChooser/UpdateImitaterButton/KillDialog、tooltip warnings。
- `.../Lawn/Plant.cpp` 295-325 (SEED_IMITATER: body mAnimRate=RandRangeFloat25..30, mStateCountdown200)、4407-4459 (ImitaterMorph Die+AddPlant target with SEED_IMITATER marker; less-washed list HYPNOSHROOM/SQUASH/POTATOMINE/GARLIC/LILYPAD; UpdateImitater non-morph countdown0→STATE_IMITATER_MORPHING/animexplode ONCE_HOLD blend0 rate26; MORPHING ShouldTriggerTimedEvent.8→particle at mX+40,mY+40; loopCount>0→ImitaterMorph)。
- `Plant.h` 原enum直接计数得 STATE_IMITATER_MORPHING=42；Imitater.json anim_explode53..83=31帧。
- 在PvZ-Portable参考源码里没有名为PickImitater的函数/文件；尝试在research evidence搜索同名无结果。实际读取了其Pick逻辑所在原版路径：ImitaterDialog::MouseDown→SeedChooserScreen选卡/Pick流程(SeedChooserScreen.cpp 963-1020、1011-1020及ImitaterDialog.cpp166-180)以及原版Board光标说明。若所指PickImitater是EN反编译独立符号，本轮未定位到其反编译文本；按Portable等价流程实现并在此记明。

## 已实现核心

### 数据/模型
- P49 status implemented：Imitater reanim anim_idle/anim_blink3f/anim_explode；generic bodyRate10..15**后override25..30**（两个共享RNG token顺序沿用Actor初始化），countdown200；health300 template cost0/recharge750仅在 plants.json 保持模板；shadow默认(-3,51)。新增 actor `ImitaterComponent` 参数 morphCountdownTicks200/explodeAnimation anim_explode/explodeFrames31/explodeRateFps26/timedEventTicks80；KnownComponentTypes 52→**53**；factory注册。
- ActorInstance新增 `ImitaterTargetId`, `IsImitaterCopy`, `ImitaterLessWashed`（source less列表）。ActorSpawnRequest新增可空默认 ImitaterTargetId/IsImitaterCopy；Bridge.Spawn将marker写到实际State。
- BattleCardState新增 `ImitaterTargetId`。`LevelRuntime.ConfirmChooser(selected)`旧签名保留；新重载 `ConfirmChooser(selected, targetId)`规范化IMITATER目标（必须selected含IMITATER、Data target seedIndex0..39且不是IMITATER）。`AddBattleCard(slot,seedId,target)`：Imitater card Cost/RechargeTicks取target数据，SeedId/CardId仍IMITATER，ActorId仍P49模板；无target的Imitater不会生成卡。

### SeedChooser 的 Imitater选择对话框（简化保核心）
- 真实 SeedChooser UI中 Imitater按钮仍原(464,515,50x70)图；当Imitater InChooser且bank未满时点击**不再直接pick**，进入 `_chooserImitaterDialogOpen`；modal(`150,0,500x600`)由 DrawChooserImitaterDialog 在chooser最后绘制，标题CHOOSE_SEED_TO_COPY；按 source网格 8列×5行，只遍历 `_chooserSeeds` 中 SeedIndex<40；用DrawChooserPacket画target卡（50x70格）。不推荐 target (SeedChooserAdvisor.NotRecommendedToPick!=0) 叠暗色；点击其他区域保留dialog，modal期间下层按钮/种子全部被吞。
- 真实鼠标down目标：模态命中此 seed → Imitater seed.ImitaterTargetId=target.SeedId、关闭dialog、tap sfx、调用ChooserPickSeed(飞bank)；未选target的Imitater不能bank（ChooserPickSeed guard）。bank中Imitater取消→清target；恢复时带target；再次点击已入bank的Imitater按钮无动作，点bank中卡照原逻辑回到chooser并清target。
- 选择后的chooser bank/flying packet用target的packet图像/费用（`DrawChooserPacket(targetId)`）；基本图像是正常目标卡（不是原版灰度Imitater套图），这是保真简化。对话框也是自绘简化版：未使用LawnDialog材质按钮/OK-NO、无逐seed hover tooltip warning文字、未独立重现HasSeedType（用现有pool的可用seed，正常情况下=已解锁）；NotRecommended只灰显且仍可选（与原版只禁SeedNotAllowed一致；pool已过滤不允许项）。

### 种植 (target rules + template actor)
- `EffectivePlacementActorId(card)`：IMITATER且有target→Data.GetPlant(target).SeedIndex→Bridge.TryGetActorIdForSeed；CanPlant/PlantingAdviceKeyForSelected/TryPlant全部用这个target definition做地形、层级、upgrade、Cob/Cattail等规则；无target fallback template。实际Spawn仍用`card.ActorId` P_49，新增请求带 `ImitaterTargetId=card.ImitaterTargetId, IsImitaterCopy=false`。费用/cooldown来自target的card；只扣一次。
- 真窗：BattleCard IMITATER/P_49/target PEASHOOTER,Cover target Cost100/Recharge750；TryPlant成功sun−100，card cooldown=750，snapshot实际actor=P49 template, target marker PEASHOOTER, IsImitaterCopy false, bodyRate25.216（25..30），state0 timer200，无shooter组件（200t内不是最终行为）。

### 计时/变形替换
- `ImitaterComponent`：state0倒计时每tick减（UpdateAbilities先于UpdateImitater）；200t到0→State42(MORPHING), `_morphAnimTicksRemaining=ceil(31*100/26)=120`。MORPHING每tick再减；第80tick semantic `ReportParticle("ImitaterMorph", actor.X+40,actor.Y+40, RowBandZ.Particle(row))`（**粒子系统未接，见缺**）；120tick调用一次 Host.ReplaceImitaterRequest（idempotent guard）。睡觉/预览/死亡/被压/铲除时不Tick，不会变形。
- Presentation新增 `PlantZombieActors.R149Imitater.cs`：MORPHING state期间 body `anim_explode` once-hold rate26 tick-driven(AutoAdvance false, OnSimulationTick每100Hz Advance一次)；非morphing走普通target动画。
- `LevelRuntime.ReplaceImitaterActor(old)`：验证target seedIndex0..39→target actorId→同X/Y/row Spawn(targetActorId, Ai=true, ImitaterTargetId=target.Id, IsImitaterCopy=true)，成功后对旧P49 `ApplyDamageToActor(...,1_000_000,Shovel)`（无loot/new plant count），将`_plantHandles`旧handle替换为新handle；不重新扣费/不重置已用卡cooldown。新actor用自己的完整definition/components初始化（满血、target行为）；变形不保留Imitater倒计时state以外任何临时属性。
- 真窗：step200→State42，step60秒后仍Imitater且anim=anim_explode/rem60（截图灰色Imitater轮廓）；总morphTicks120后旧handle移除、同格只P01 Peashooter、health300、HasComponent shooter、IsImitaterCopy true、targetId PEASHOOTER、sunSpent仍100一次；随后真实spawn Z01 row1，观察到PEA projectile→功能target通过。

### 滤镜（shader材质已接；视觉pixel保真未完全确认）
- `ReanimPlayer`新增 `ApplyImitaterWashedOutFilter(less)`：canvas_item fragment对最终COLOR做 luminance=dot(rgb,.299,.587,.114)，mix(gray,color,sat_mul)*lum_mul clamp；NORMAL lum1.8/sat.2，LESS lum1.2/sat.3。ShaderMaterial赋给所有track draw layers（含lazy构建后重apply）；`Actor.SyncVisualFrame`在动画/材质更新后的每帧对IsImitaterCopy body/Head/ExtraHeads重apply；PlantActor早钩子也调用。
- probe在morph后Sync确认 ReanimPlayer.ImitaterFilterMaterial uniform = lum1.79999995/sat0.200000003，材质对象存在。**但800截图 `imitater_morphed_peashooter.png` 肉眼仍偏亮绿，未做与普通Peashooter的像素差/HSL oracle；因此仅能说shader材质已挂/参数正确，不能声称原版滤镜视觉完全达到；less-washed 1.2/.3 code已写但真窗未抽样验证。**

### 存档/恢复带target
- `LevelMidlevelSnapshot`新增可空省略字段 `ChooserImitaterTargetId`（JsonIgnore WhenWritingNull，旧快照json字节不变；golden serialization test仍绿）；`TryCaptureMidlevelSnapshot(...,chooserSelection,chooserImitaterTargetId)` capture时normalize并写；scene保存调用传 ChooserImitaterTargetId。
- `LevelResumeAction`新增可空省略 `ImitaterTargetId`；ConfirmChooser记录LogResumeAction("chooser", items, target)；Clone保留null/值；replay case chooser `ConfirmChooser(action.Items, action.ImitaterTargetId)`从而重建cards时动态Cost/Recharge+target。ReplayMidlevelSnapshot恢复 `_restoredChooserImitaterTargetId`，保存chooser UI `RestoreChooserSelection(selection,target)`将target放回Imitater seed；旧caller默认空。`RestoreChooserSelection`旧内存调用/旧字符串API保持。
- 真窗：chooser阶段 real `TryCaptureMidlevelSnapshot(sel, PEASHOOTER)`快照.ChooserImitaterTargetId=PEASHOOTER且serialize JSON包含PEASHOOTER。Core roundtrip test checks snapshot字段/action字段/Clone/旧snapshot无字段。**未跑完整 ReplayMidlevelSnapshot 在Imitater场景的真实恢复probe**；mid-morph/已morph重放未有独立验收（理论按原actions重放会再走200+120计时）。Last-pick history重选未保存Imitater target（仍存string列表）；reselect Imitater可能因无target被pick guard拒绝→未专项处理，记缺。

## 真窗与门禁

| 项 | 结果 |
| --- | --- |
| dotnet build | 0 errors |
| Core | **2054 / 0**（R148 2051 + R149新增3：data/bodyRate/flags；morph timing；target snapshot/action roundtrip） |
| validate-data | exit0；plants49 all implemented；actors82；projectiles16；crossIssues0 |
| LevelScene selftest | **239 / 0** |
| R149ImitaterProbe 800×600 | **14 / 0** exit0 |
| R149ImitaterProbe 1280×720 | **14 / 0** exit0 |
| capability --write | 已重生成；plants implemented **49/49** |

Probe日志证据 `work/w5-research/r149-purple/i-800.log`,`i-1280.log`；截图 i-800/i-1280: `imitater_dialog.png`（8x5模态target网格）, `imitater_bank_target.png`, `imitater_morphing.png`（anim_explode中段）, `imitater_morphed_peashooter.png`。

## 修改文件

新增：`src/Actors/ImitaterComponent.cs`, `src/Level/LevelRuntime.ImitaterR149.cs`, `src/Presentation/Actors/PlantZombieActors.R149Imitater.cs`, `src/Dev/R149ImitaterProbe.cs/.tscn`, `tests/PVZGodotZP.Core.Tests/R149ImitaterCoreTests.cs`, 本报告。
改：ActorInstance(markers), IActorHost ReplaceImitaterRequest, ActorComponentFactory/ActorCatalog(imitater)/ComponentParameterRules, ActorSceneContracts(spawn target/copy), ActorSceneBridge(Spawn markers/Replace), BattleCardState target, LevelRuntime.Advance ConfirmChooser overload/Log action, Battle AddBattleCard dynamic+EffectivePlacement/TryPlant spawn/CanPlant/Advice, Midlevel snapshot/restore/actions, LevelScene chooser dialog/draw/click/bank art/ConfirmChooser/capture target, LevelScene runtime capture caller, ReanimPlayer washed shader/filter method, Actor presentation reapply, PlantZombieActors hooks, actors.json P49, CURRENT_CAPABILITIES md/json; test pins: implemented49/bodyReanim49/shadowed36/shadowCount56/KnownTypes53/Blink P49+count33/all dataOnly route mutation fixtures forced test-local Imitater DataOnly (because none naturally dataOnly now).

## 明确未做/简化缺口（先报）

- ImitaterMorph粒子(源ImitaterClouds/ImitaterPuffs + JSON)未提取接到 particles.json；现在仅semantic ReportParticle/component事件点，无可见变形烟雾。
- 对话框为自绘简化版：无完整原版按钮/tooltip/灰度Imitater套图；bank目标卡为普通目标packet；battle HUD IMITATER卡面图标/价格渲染仍可能是模板(day2-1截图顶栏显示0；实际Card.Cost=100且扣费/冷却正确)。动态费用逻辑在runtime生效，但卡面美术未完全target化。
- 滤镜只验证material/uniform，未确认pixel washed-out；less-washed未真窗验证；eaten-flash mImitaterType灰阶上限128未做。
- 仅真实target=PEASHOOTER抽样通过；其它0..39未逐一真窗。Target placement规则共用EffectivePlacementActorId；但初始Imitater模板actor自身snapshot层级不按target的IsBasePlant/IsPumpkinPlant分类（临时200t内Pumpkin/LilyPad/FlowerPot等层叠/铲/吃交互未比对），这是双格/层叠保真缺口；变形后才成为真正target actor。
- 未跑真实midlevel Replay/重选历史target；未做mid-morph存档快照专项。未commit/未release。