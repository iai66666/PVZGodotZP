# W5-M2 第七轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m2-review7-data`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review7`；本席是第七轮数据/交互/预览只读席。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`e3ed07c4fffb1ed0259919a23d5b28c4709e8b35`（`e3ed07c`，仅第六轮三席 PASS 报告；production 相对 `31a53f9` 未变）。
> 开工 `git status --short` 为空；本席未改 production/test、未 commit；仓内只新增本报告。仓外产物在 `D:\all\项目\DSH工作区\work\w5-m2-review7-data-r141\` 与 `runs\w5r7data_800\`（下文相对 `D:\all\项目\DSH工作区`）。原版对照：`work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。
> 已读：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md`（§0–§2 与首通/replay deferral 条款）；`docs/W5_M2_R93`–`R98` 全文；`INDEPENDENT_W5_M2_REVIEW1..5_{DATA,MECH,VISUAL}_R141.md` 的结论与 FAIL/关键段、`REVIEW6_{DATA,MECH,VISUAL}_R141.md` 全文；`W5_M1_R49..R93` 各轮标题/结论摘要。范围按 lead：只验 5-2 / 5-1 边界 / 最近改动，首通范围；W5 finished-adventure replay 按 R96/W5_SCOPE 明确 deferred，不重扫 pre-4-1/W4 旧全量。

## 0. 结论（先给 lead）

**FAIL — 本轮新发现 1 条首通范围可达的产品级可见缺陷：`R7-DATA-01`（中）— 5-2 首通通关后的 AwardScreen「YOU GOT A NEW PLANT! / Kernel-pult」展示的 2× 种子包没有植物插画（只有空包底图 + 价格 100 + 名称/描述文字）。** 这是前六轮都未实走过的「5-2 通关 → KERNEL_PULT 奖励 → AwardScreen」路径（前六轮报告均明写未验 reward 结算）。本席用 W5-M1 第二轮真实 5-1 通关后持久化 profile 启动 5-2，真实打完奖励流程到 `Phase.Won`，`AwardScreenTicks=220` 截图确认：`_awardPlantPose=null`，仅走 `DrawAwardPacketFallback`，种子包内无 KERNEL_PULT 植物图（对照 5-1 的 FLOWER_POT AwardScreen 有真实花盆插画）。KERNEL_PULT（P_35）仍是 `status:dataOnly, reanim:null`（M3 计划），但该页是 **5-2 首通通关**（不是 deferred 的 finished-adventure replay），且 M2 退出门径写明 `reward KERNEL_PULT`；按门禁不能写「0 新问题」。请 lead 裁定按 FAIL 打回（建议实现 P_35 的 AwardScreen reanim/插画）或明确记为 M3 前置债务。

| 项 | 本轮实测（HEAD e3ed07c，800×600） | 证据 |
| --- | --- | --- |
| **新 FAIL R7-DATA-01** | 1（中）：5-2 首通通关 AwardScreen 的 KERNEL_PULT 2× 种子包无植物插画（空包底图+价格，无植物图） | §2；`runs\w5r7data_800\w5r7data_800_03_award_screen_kernel_pult.png`；run.log `:588-590` |
| 5-2 通关 → 奖励/保存/下一关 | **PASS**：award seed=KERNEL_PULT，落地→Collect→600t→Won；profile Level 42→43、Unlocks 35→36、KERNEL_PULT 恰 1 个、AdventureFinished=false；next=5-3（仍 pending v2） | run.log `:560-592` |
| 真实持久化 profile（W5-M1 R2 的 5-1 通关产物）启动 5-2 | **PASS**：Intro 6000/0 Dave、house、street preview、4250 Interactive chooser、34 卡/pool34/req6/firstTime/replay=false/无 auto-pick | run.log `:86-96,160-170` |
| 新 seed 20261271 街景预览 | **PASS（新角度）**：**11 槽**（不是 10）按源 `clamp(floor(c*10/total),1,c)` 逐类型 oracle 对上：c=36/12/7/4/1、total60 → 6/2/1/1/1=11；preview 在 chooser 期间保留（源 SeedChooserScreen 1024-1033 依赖它），battle 才移除 | run.log `:15,90,165-169`；§3.2 |
| 警告 modal 打开时的 tooltip | **PASS（新角度）**：SUN modal 打开时 hover PUFF → tooltip rect=(0,0)、warningKey=''；Re-pick 后 tooltip 恢复 NOCTURNAL_WARNING/h50 | run.log `:179,182` |
| 警告队列 Re-pick 后改选重算 | **PASS（新角度）**：改选 POT（无日照）→ Start 仅 `[SUN]`；换选 SUNFLOWER（无 POT）→ Start 仅 `[ROOF]`；无 stale 队列，Esc 静默、未暂停 | run.log `:187-197` |
| 自写探针断言 | **24 PASS / 4 FAIL**（800×600，`runs\w5r7data_800\run.log:738 SUMMARY`）。4 条 FAIL 全是**本席探针夹具的期望值写错**（不是产品，详见 §4）；按 lead「立即落盘/不再扩跑」，修正后的重跑**未做**。 | §4 |
| 官方 R93/R49、Core、gates、1280-Wide | **本轮未跑**（收到 lead 收敛指示后停止）；不作为本轮 PASS 证据 | §8 |

**一句话**：除 `R7-DATA-01` 外，本轮新角度动态验证都通过；该缺陷是首通 5-2 实际可到达的奖励展示缺图，需要 lead 裁定。

## 1. 只读边界 / 镜像 / 本轮实测

- 主仓只读：未改 production/test、未 commit；落盘前 `git status --short` 仅见本席新增的这份报告。
- 仓外 scratch：`work\w5-m2-review7-data-r141\scratchproj`（从 R6 数据席镜像复制；关键 production 文件 SHA256 与主仓相同：`LevelRuntime.cs`/`LevelScene.SeedChooser.cs`/`SeedChooserAdvisor.cs`/`5-2.json`；只新增 `src\Dev\W5Review7DataR141Probe.cs/.tscn`，SHA256 `A893D8470F101A572AE683178B5FF7B41C26A3D32B1611DC091019E1C4ED7A6E`）。`dotnet build scratchproj\PVZGodotZP.csproj -c Debug` → **0 errors**（157 warnings 既有）。
- 新探针：`W5Review7DataR141Probe`（新写，不复用 R6 断言）；真窗 800×600，`Engine.TimeScale=0` 下用真实 `GetViewport().PushInput` 鼠标、真实 `Input.ParseInputEvent` 键盘、`SeekTo/Step` 推进；seed **20261271**（此前轮次未用）。runner `work\w5-m2-review7-data-r141\run-scratch7.ps1`（与任务 `work\r142-chooser-rerun.ps1` 同构，只把 `--path`/scene 指向 scratch、新增 `--realprofile=`）。仅跑 **800×600 一次**（tag `w5r7data_800`，exit1 因 4 条夹具 FAIL；log 933 行，SHA256 `9ACEC6878B62E532E6D4C790120ACE48AE78AF762352D41532C517ACBA54B4D3`）。
- **未运行**：1280×720-Wide、官方 `R93W5M2Probe`/`R49W5M1Probe`、Core、validate-data、selftest、golden、CoordinateGate/LevelIdGate、capability。本轮不宣称这些门禁的 fresh 结果（只引用前轮记录作背景，不作本轮 PASS）。
- **真实 profile 来源**：`work\w5-review2-data\runs\r2_chain_r175_800\profiles\R175Win_r2_chain_r175_800.json`（W5-M1 第二轮 DATA 席真实 4-10→5-1 通关链产物：`Level=42`、`AdventureFinished=false`、`Unlocks` 35 个＝33 种子+SHOVEL+CABBAGE_PULT+FLOWER_POT、`Coins=32`、`SeenPlants=[CABBAGE_PULT,FLOWER_POT]`）。复制到 `runs\w5r7data_800\profiles\real_after51_w5r7data_800.json` 后作为 `PVZ_PROFILE_PATH`（不修改原文件）。这是前六轮 W5-M2 探针未用的「真实历史 profile」，不是手写 42 级夹具。

## 2. 新 FAIL R7-DATA-01（中）— 5-2 首通通关 AwardScreen 的 KERNEL_PULT 种子包无植物插画

### 2.1 复现（本轮真实路径，800×600）

1. 用上述真实 post-5-1 profile 起 5-2：`Phase=Intro introEnd=6000 daveShift=0 house='R175Win\'s House' pool=34`（log `:87`）；自然推进到 4250 Interactive chooser（34 卡）。
2. 真实视口 pointer 选 6 张（无日照+最终版含 POT）→ 真 Start → 警告链 [SUN]→Re-pick→[ROOF]→YES → Battle（20 波/20 盆/sun50/music grazettheroof，`:204-268`）。
3. 以 R49 相同方式清场：每 tick `combat.SnapshotActors()` 里所有存活僵尸 `KillActorWithLoot` → 14929 tick 后 `LevelAwardActive=true kind=seed LevelAwardSeedId=KERNEL_PULT`（`:560-562`）；等待种子包落地（`:563`）→ `CollectLevelAward()` → 600 tick 后 `Phase.Won`（`:581`）。
4. 220 tick 后截图 `runs\w5r7data_800\w5r7data_800_03_award_screen_kernel_pult.png`（800×600，SHA256 `65E6B3311F8AA1F5F4CD990EBFA15D7CE81C75932A5FBCD4606410544A03BE39`）；同日志 `:588`：`award-screen | seed=KERNEL_PULT title='YOU GOT A NEW PLANT!' name='Kernel-pult' descLen=41 pose=null visible=True ticks=220`。

**截图目检**：页面标题、植物名 `Kernel-pult`、描述（41 字符，两行正确换行）、`100` 价格、`NEXT LEVEL!` 按钮与背景都正常；但中央 2× 种子包是空的绿底「BLOOM & DOOM SEED CO.」包，**包内没有任何 KERNEL_PULT 植物图**（只有包内背景图）。对照 W5-M1 第二轮真实 5-1 通关的 FLOWER_POT AwardScreen（`work\w5-review2-data\runs\r2_chain_51_800\r2_chain_51_800_06_award_flower_pot.png`）：同位置同一 2× 包内是完整的真实花盆插画（以及价格 25）。两者差异一眼可见。

### 2.2 根因（项目代码链，HEAD e3ed07c）

- `src\Data\GameData\actors.json`：`P_35 KERNEL_PULT` → `status:"dataOnly"`、`reanim:null`（`legacyId` 约 `:4103`；`actors.json:4103-4105` 附近）。`WORLD5_SCOPE §3.1` 与 `W5_M2_R93.md:94` 明写 KERNEL_PULT 仍 dataOnly（M3）。
- `src\Level\LevelScene.cs:1300` 调 `BuildAwardPlantPose()`；`:2242-2267` 里 `_actorCatalog.TryGet(...) ... definition.Reanim == null` → `return;`（不建 pose，`_awardPlantPose` 保持 null）。`_awardPlantPose=null` 已在日志 `:588` 实测。
- `src\Level\LevelScene.cs:7382-7400`：`poseReady=false` → `DrawAwardPacketFallback(canvas, seedId)` → `_packetRenderer.Draw(canvas, "KERNEL_PULT", AwardPacketRect.Position, 2f, ...)`。
- `src\Level\RuntimeSeedPacket.cs:819-822`：Actor art 分支 `actor.Reanim == null` → `WarnOnce(... "SEEDPACKET r26: no plant reanim for card=KERNEL_PULT; base+price only")` 并 `return false` → 只画包底+价格。同日志 `:854,918` 在后续 pool35 chooser 重入时确实打出了这条 warning。
- 结果：AwardScreen 的文字链（标题/名字/描述）从真实字符串表取到并正确；**唯独 2× 大种子包的植物插画缺失**（不是模板缺失/字号问题，是 P_35 没 reanim）。

### 2.3 范围与影响（请 lead 裁定）

- 这是 **5-2 首通**（profile 是 `Level=42, AdventureFinished=false`，不是 finished-adventure 回放）的奖励页；`W5_M2` M2 退出门径含「reward KERNEL_PULT」；前六轮报告均明写未验 reward 结算，因此这是本轮首次实达的新发现，不是旧账重报。
- 影响：玩家通关 5-2 后「YOU GOT A NEW PLANT!」页展示空包（新植物奖励的重大可见呈现缺失）。按 `FIDELITY_GATES` G4「Almanac/SeedPacket/Store 缓存图不能用错帧/空白」类似口径，本席判为 **FAIL（中）**。
- KERNEL_PULT dataOnly 本属 M3 计划（投掷/黄油未实现）；若 lead 按「M3 再一起补」处置，也请明确记为 M2 已知可见缺陷/债务，不能写「0 新问题」。建议：实现 P_35 KERNEL_PULT 的 reanim 与 AwardScreen 大图（或至少让 `BuildAwardPlantPose`/fallback 取到 5-2 reward 的真实美术），再合 M2。
- 不是问题（本轮实测 PASS）：奖励数据/流程本身正常——`LevelAwardSeedId=KERNEL_PULT`、落地→Collect→600t→Won、profile Level 42→43、Unlocks 35→36（KERNEL_PULT 恰 1 次）、AdventureFinished=false、`_awardNextLevelId=5-3`、`finishesAdventure=false`。`5-3` 仍 pending（`GetUnsupportedReason='schemaVersion 2 is legacy; LevelScene needs v3+'`）是 M3 边界，非新 FAIL。

## 3. 本轮新角度 PASS 明细

### 3.1 真实持久化 post-5-1 profile → 5-2（不是手写夹具）

- 读入 `R175Win...json` 后 `UserProfileStore.LoadOrCreate()`：`level=42 finished=False unlocks=35 hasPot=True hasCabbage=True coins=32 seenPlants=CABBAGE_PULT,FLOWER_POT`（log `:18-19`），与 W5-M1 第二轮真实 4-10→5-1 链的记录一致。
- 由此 profile boot 5-2：`Phase=Intro tick=0 introEnd=6000 daveShift=0 streetSlots=11 previewHandles=11 house='R175Win\'s House' pool=34`（`:87-90`）。`SeekTo` 自然到 `tick 4250` → `Phase=Chooser ui=Interactive pool=34 cards=34 snapFinished=False snapUnlocks=35 snapLevel=42 firstTime=True replay=False req=6 bank=0 waves=20`（`:165-169`）。→ 真实解锁史可用；`snapLevel=42`、`snapUnlocks=35` 与真实 profile 一致。

### 3.2 新 seed 的街景预览 oracle：容量 10 不是硬上限（11 槽按源正确）

- 同日志 `:15`：`LEVEL wave plan pregenerated seed=20261271 ... waves=20 counts=[1,1,1,1,1,1,2,2,2,9,3,3,4,4,3,3,2,3,4,12]`（合计 62，含 2 个 FLAG → 60 个候选）。
- `:16`：`LEVEL street preview actors=11 type=Z_01 types=[Z_01x6(c=36),Z_02x2(c=12),Z_05x1(c=7),Z_03x1(c=4),Z_21x1(c=1)] aiEnabled=False removeAtBattle=True hideTracks=10`。
- 源 `CutScene.cpp:583-589`：`aZombiePreviewNum = clamp(aZombieNumInWave * 10 / aTotalZombieCount, 1, aZombieNumInWave)`；逐类型：floor(36·10/60)=6；floor(12·10/60)=2；floor(7·10/60)=1；floor(4·10/60)=0→clamp 1；floor(1·10/60)=0→clamp 1 ⇒ **6+2+1+1+1=11**，与项目 11 槽/11 handles 逐类型全同。→ 本 seed 首次暴露「容量 10 但逐类型 min 1 可多出 1 槽」，实现正确（R6 seed 20261261 的 10 槽只是该 seed 的巧合）。这是新方法/新 seed 的额外证据。
- 预览在 chooser 期间**未移除**（`:168`：`previewSpawned=True previewRemoved=False handles=11`）是**正确**：源 `SeedChooserScreen.cpp:1024-1033` 在选卡鼠标未命中时对 `ZOMBIE_WAVE_CUTSCENE` 预览僵尸做 Almanac 命中；项目 `LevelRuntime.Advance.cs:307-319` 在 `StartBattle` 才移除（`removeAtBattle=True`）。→ 本席原断言「intro 结束/chooser 前应移除」写错（见 §4）。

### 3.3 警告 modal 与 tooltip 互斥；Re-pick 后改选会重算警告队列（新角度）

- P1 基线：hover PUFF → `NOCTURNAL_WARNING`，tooltip rect `(-0,271),(184,50)`（h=50）（`:168` 附近 PASS）。
- P3：6 张无日照无 POT 真指针选满 → Start down 恰 +1 `sfx:tap.ogg`，up 0 cue；`WARNING_SHOW 1/2 key=SEED_CHOOSER_SUN_WARNING`，queue2 `[SUN,ROOF]`（`:176-178`）。
- **P4 新**：SUN modal 打开时把真指针 hover 到 PUFF → `_chooserLastTooltipRect=(0,0),(0,0)`、`_chooserLastTooltipWarningKey=''`；warning 仍 SUN idx0、bank6/selection 未变（`:179`）。对应源 `SeedChooserScreen::ShowToolTip:856-859` 在 `GetDialogCount()>0` 时 `RemoveToolTip()`。
- P5 Re-pick（pointer down 1 gravebutton/up 0）→ 清 warning/queue，同 6 卡未确认；**P5b** hover PUFF 再次得到 `NOCTURNAL_WARNING` + h50 tooltip（`:180-182`）。
- **P8 新**：Re-pick 后取消 REPEATER（bank5）→ 改选 FLOWER_POT → 真 Start → `START WARNING QUEUE count=1 keys=[SEED_CHOOSER_SUN_WARNING]`（ROOF 已消失，因 POT 已选）；queue1 idx0、未确认（`:187-189`）。
- P9：在 SUN warning 上真 `Input.ParseInputEvent(Escape)` → 清 warning/queue、`cueDelta=0`、`paused=False`、同 6 卡未确认（`:190-191`）。
- **P11 新**：取消 FLOWER_POT → 改选 SUNFLOWER → 真 Start → `START WARNING QUEUE count=1 keys=[SEED_CHOOSER_ROOF_WARNING]`（SUN 已消失，无 stale 条目）；随后真 YES → `WARNING_ACCEPT_FINAL`，确认的 6 卡 = 被编辑的选择；`Phase=LawnLay`（`:195-198,204`）。
- P12 后 Battle：`Phase=Battle waves=20 cards=6 pots=20 sun=50 music=grazetheroof`（`:267-268`），4 列 20 盆与 R6 既有结果一致。

### 3.4 5-2 通关奖励流程的 PASS 部分（配套 R7-DATA-01）

- C1：清场后 `LevelAwardActive=True kind=seed seed=KERNEL_PULT`，`ReferenceEquals(LevelAwardReward, Definition.Reward)` 成立（`:560-562`）；award 落地日志 `level award landed x=413 y=277 age=64`（`:563`）。
- C2：`CollectLevelAward()` → 600 tick 后 `Phase.Won`（`:575-581`）；`award music start track=zen_garden`。
- C3：`PROFILE saved ... level=43 unlocks=36`；`LEVEL award COMPLETION saved source=won level 42->43 ... added=[KERNEL_PULT] ... adventureFinished False->False finishesAdventure=False next=5-3`（`:584-587`）；`_awardCompletionPersisted=True`、`_awardNextLevelId=5-3`。
- C4：`AwardSeedId=KERNEL_PULT`、title `YOU GOT A NEW PLANT!`、name `Kernel-pult`、descLen 41、`AwardScreenTicks=220`、`_awardScreenLayer.Visible=True`（`:588-590`）——**文字全对**；只有 `_awardPlantPose=null` 的 2× 包无图（R7-DATA-01）。
- C5：next `5-3` 仍 `LevelSceneRoute.IsImplemented=false`，unsupported=`schemaVersion 2 is legacy; LevelScene needs v3+`（`:591-592`）。

## 4. 本席探针 4 条 FAIL 的自查（全部是夹具期望错误，不是产品 FAIL；按 lead 指示未重跑修正版）

800 run SUMMARY `:738`：`pass=24 fail=4`。4 条 FAIL 的逐条诊断（都可在同一 log 其余 PASS 行中交叉证实产品行为正确）：

| FAIL | 本席原断言（错的） | 实测 | 诊断 |
| --- | --- | --- | --- |
| R2 `:90` | 期望街景 preview 恰 10 槽 | slots=11 handles=11 | 错在期望值：§3.2 的源公式 oracle 得 11（6/12/7/4/1→6/2/1/1/1）；其余项（Intro/6000/0 Dave/house/pool34）全对。**非产品**。 |
| R3 `:167` | 额外要求 intro 完/chooser 时 `previewRemoved=True,handles=0` | previewRemoved=False handles=11 | 该期望与源相反：`SeedChooserScreen.cpp:1024-1033` 在 chooser 期间用预览僵尸做 Almanac 命中；`LevelRuntime.Advance.cs:307-319` 到 StartBattle 才移除。chooser 34 卡/req6/firstTime/replay=false/bank0/4250 全对。**非产品**。 |
| P6 `:184` | 银行点击后立刻要求 `State==InChooser` | bank=5，state=`FlyingToChooser` | 取消飞回动画靠 chooser tick 推进；本席忘了在 click 后 `AdvanceChooserForTest(30)`（PickUi 里有）。bank5 已发生，P7/P8/P10/P11 后续证明 REPEATER 已回可选的 InChooser 并被换选。**非产品**。 |
| P12 `:204` | 用早期 `cKb0`（Escape 时）作 cue 基线，要求只 +1 | cues 11→15（+4） | 中间有 3 次真实操作各自合法 tap：取消 FLOWER_POT(tap)+选 SUNFLOWER(tap)+Start down(tap)，最后 YES down 的 gravebutton 1 条；`WARNING_ACCEPT_FINAL` 与确认 6 卡/LawnLay 都正确。**基线写错，非产品**。 |

→ 未发现这些 FAIL 对应的产品偏差；但按「未跑到的不写成 PASS」：**修正断言后的 800/1280 重跑没有做**（lead 叫停），上述「通过」依据是同 log 的通过行 + 源码/已有 oracle 交叉，不冒称一次全绿探针。

## 5. 非阻断观察（本轮新证据，供 lead）

1. **O1 post-5-2 重入 5-2（非 finished profile）**：完成 5-2 后 `Level=43, Unlocks=36 (含 KERNEL_PULT), AdventureFinished=false` 再启动 5-2：`pool=35 cards=35 snapFinished=False snapUnlocks=36 snapLevel=43 firstTime=True replay=False waveCount=20 poolHasKernel=True`（run.log `:631-735`）。即「首通范围内再打已通关的 5-2」目前掉进 first-run 数据路径（35 卡含 KERNEL_PULT、20 波、无 Dave 自动选卡），并且 chooser 中 KERNEL_PULT 卡同样打出 `no plant reanim for card=KERNEL_PULT; base+price only`（`:854,918`）。这属于 R96 已宣布 deferred 的 replay 边界（本轮不要求 replay）；但 R96 只写了 finished profile fallback，此非 finished 的 mid-adventure 重入是**此前未见动态证据的新边界**，请 lead 知晓/记入 M9 债务。
2. **AwardScreen 大图走 packet 回退**：`_awardPlantPose=null`（P_35 dataOnly），与 R3-VIS 报的 pool49 空卡同根；本轮 5-2 首通 reward 把它带进首通主流程（R7-DATA-01）。
3. 前轮既有边界（非本轮新报）：`presentation.gameOverArt` 仍是 legacy `gameover_1_2.png`（实际 roof game over 走 terrain 分支）、finished 5-1 fallback 的 `InitializeDave` 用 raw profile（daveShift=0）、snapLevel 保留 50 等——本轮未碰、未重验，沿用前轮记录。

## 6. 本轮新方法（相对 R93–R98 作者探针 / 前六轮 DATA）

1. **真实持久化历史 profile**：用 W5-M1 R2 真 4-10→5-1 通关链写出的 `R175Win` profile（Level42/35 unlocks/SeenPlants/Coins32）起 5-2，而不是 R6 手写的 `{Level:42, Unlocks:[seed<=33]+SHOVEL}` 夹具。
2. **首次实走 5-2 通关→KERNEL_PULT 奖励→AwardScreen→持久化→next**：R49 式的 `KillActorWithLoot` 清场（14929 tick）→真实 seed 奖励包落地/Collect/600t/Won→AwardScreen 文字 oracle→profile 42→43/36 unlocks→next 5-3 pending。前六轮均未验 reward 结算。
3. **AwardScreen 像素目检 + 与 5-1 FLOWER_POT 奖励页对照**（同 800×600、同 2× 包位）：抓出 `R7-DATA-01` 空包。
4. **警告 modal 拥有输入时 tooltip 隐藏**（源 `GetDialogCount()>0→RemoveToolTip`）动态验证（P4），及 Re-pick 后 tooltip 恢复（P5b）。
5. **Re-pick 后改选/交换两张卡的警告队列重算**（P8 `[SUN]`、P11 `[ROOF]`），证明不复用 stale 队列、不清错选择；含键盘 Escape 静默。
6. **新 seed 20261271**：从同日志真正的 20 波 counts（62→60 非 FLAG）与逐类型 c（36/12/7/4/1）按 `CutScene.cpp:583-589` 独立手算，首次证明**容量 10 可合法出 11 个预览**（clamp min1）；并把「预览在 chooser 期间仍存在」与源 `SeedChooserScreen.cpp:1024-1033` 对应起来。

## 7. 证据索引（除注明外相对 `D:\all\项目\DSH工作区`）

- 主仓 HEAD `e3ed07c4fffb1ed0259919a23d5b28c4709e8b35`；`git status --short` 开工为空；落盘后仅 `?? docs/INDEPENDENT_W5_M2_REVIEW7_DATA_R141.md`。`git diff --stat 31a53f9..e3ed07c` 仅 3 份 REVIEW6 文档。
- 本轮 run：`runs\w5r7data_800\run.log`（933 行，SHA256 `9ACEC6878B62E532E6D4C790120ACE48AE78AF762352D41532C517ACBA54B4D3`）。关键行：`:15-16` 波表/预览；`:18-19` 真 profile 读入；`:86-96` boot；`:160-170` chooser/preview；`:176-182` P3-P5b；`:184-198` P6-P12；`:204-268` Battle；`:560-592` 奖励/保存/AwardScreen；`:631-735` O1；`:738` SUMMARY 24/4；`:854,918` KERNEL_PULT base+price only。
- 截图（800×600）：`runs\w5r7data_800\w5r7data_800_01_battle_20pots_after_realprofile.png`（SHA256 `AB7CB4DA1B9B3622067F9F3EBE477B5416BFDE731B62F0E32C1EA6B4038A720C`）；`..._02_award_kernel_pult_packet_landed.png`（`B49C4D017595D0ADC00C6F9692D16710B57A3CB854936638B2C69A8C4DCD8F9A`）；**`..._03_award_screen_kernel_pult.png`（`65E6B3311F8AA1F5F4CD990EBFA15D7CE81C75932A5FBCD4606410544A03BE39`）**。
- 对照：`work\w5-review2-data\runs\r2_chain_51_800\r2_chain_51_800_06_award_flower_pot.png`（上一轮真实 5-1 FLOWER_POT AwardScreen，有花盆插画）；`work\w5-review2-data\runs\r2_chain_r175_800\profiles\R175Win_r2_chain_r175_800.json`（真实 post-5-1 profile 源）。
- 本轮 scratch/探针：`work\w5-m2-review7-data-r141\scratchproj\src\Dev\W5Review7DataR141Probe.cs`（SHA256 `A893D8470F101A572AE683178B5FF7B41C26A3D32B1611DC091019E1C4ED7A6E`）/.tscn；runner `work\w5-m2-review7-data-r141\run-scratch7.ps1`；副本 profile `runs\w5r7data_800\profiles\real_after51_w5r7data_800.json`（跑后 Level43/unlocks36）。
- 源码锚点：`src\Level\LevelScene.cs:1300,2242-2267,7382-7400,7571-7574`；`src\Level\RuntimeSeedPacket.cs:819-822`（`actor.Reanim == null` → base+price only）；`src\Data\GameData\actors.json` P_35 KERNEL_PULT `status:dataOnly, reanim:null`（约 `:4103-4105`）；`src\Level\LevelRuntime.Advance.cs:307-319`（preview 到 StartBattle 才移除）；`src\Level\LevelRuntime.cs:398-425`（BuildEffectiveChooserProfile）。
- 原版锚点：PvZ `Lawn\CutScene.cpp:496-592`（`PlaceStreetZombies`，含 583-589 clamp min1）；`Lawn\Widget\SeedChooserScreen.cpp:854-939`（ShowToolTip，`GetDialogCount()>0→RemoveToolTip`）、`:1024-1033`（chooser 里预览僵尸点击 Almanac）；`Lawn\Board.cpp:9048-9080`（NotRecommended flags）；`Lawn\Widget\SeedChooserScreen.cpp:556-698`（警告链）。

## 8. 诚实边界 / 未做

- **仅跑了 800×600 的一次新探针**（24 PASS / 4 夹具 FAIL）；**未跑 1280×720-Wide**、未重跑修正后的探针。按 lead「立即落盘最终报告，不再扩跑」停止。
- **未跑** Core / validate-data / selftest / golden / capability / 两 gate；本轮不把作者或前轮的绿数当本席结果。未重跑官方 R93/R49。
- 5-2 通关是**确定性清场**（每 tick KillActorWithLoot，R49 5-1 同法），不是自然操作打 20 波；Battle 前段只到 tick1 后直接清场。未验证 CN/HD/1920×1080/全屏；未验音频听感（`--mute`，只读 CueLog 计数，见 P3/P5/P9/P12 相关行）。
- R7-DATA-01 的「空包」来自 800×600 截图目检与代码链；未测 1280 下同一页是否同样（同一 `DrawAwardPacketFallback` 路径，预期同）。未修任何 production；未 commit。
- 未把 KERNEL_PULT 的 dataOnly/M3 事实当作它已在 M2 合格：首通 5-2 的奖励页可见缺图已如实列 FAIL 供 lead 裁定。

**最终判定（W5-M2 第七轮数据/交互/预览，审定 HEAD e3ed07c，800×600，首通范围）：FAIL — 新发现 `R7-DATA-01`（中，5-2 首通通关 AwardScreen 的 KERNEL_PULT 2× 种子包无植物插画）。其余本轮新角度（真实 post-5-1 profile→5-2、新 seed 11 槽预览 oracle、modal 时 tooltip 隐藏/恢复、Re-pick 后改选警告重算、5-2 奖励落地→Won→Level42→43/KERNEL_PULT unlock）均 PASS；自写探针 4 条 FAIL 全为本席夹具期望写错（R2/R3 预览语义、P6 未推 chooser tick、P12 cue 基线），非产品。未改 production/test、未 commit，仓内仅新增本报告。**
