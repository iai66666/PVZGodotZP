# W5-M2 第四轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh 'w5-m2-review4-data'（未参与 W5-M1/M2 制作）。Timeline：'tree=tree-e9fc03cd373e4dd5'，'task=w5-m2-review4'。
> 项目 D:\all\项目\PVZGodotZP；审定 HEAD=37d45b1（R96：warning modal 键盘 + 停用 W5 finished-adventure replay）。开工 git status --short 为空；本席未改 production/test、未 commit；仓内只新增本报告。
> 原版对照：work\pvz_research\_src\PvZ-Portable\src（下称 PvZ）。work / runs 默认相对 D:\all\项目\DSH工作区。
> 已读：FIDELITY_GATES.md 全文；WORLD5_SCOPE.md §0–§2、§5–§8 的 W5 首通/replay deferral/5-2/5-1 条款；W5_M2_R93 开头/更正及结论、R94/R95/R96 全文及源点；INDEPENDENT_W5_M2_REVIEW1-3 的 DATA 各轮全文及 R96 修复针对性项；W5_M1_R49..R93 逐份标题、修法与结论摘要。范围按 lead：4-1 之前与 W4 不重扫；只验 5-2 / 5-1 边界 / R96 近期改动。

## 0. 结论（先给 lead）

**FAIL（审定 HEAD 37d45b1）— 新发现 1 个高严重度数据/交互缺陷 R4-DATA-F01：R96 的 W5 finished-profile first-run fallback 只在构造时建立。finished profile 的 5-2 或 5-1 只要在 chooser 点真实 SHOP、再真实 Back 关闭（无需购买任何东西），fallback 就被持久化 profile 覆盖回去：选卡池/卡片 34→49（5-2）或 33→49（5-1），Snapshot.AdventureFinished false→true、ChooserIsFirstTimeAdventure true→false。随后真实指针可再次把 pool49-only 的 GATLING_PEA / WINTER_MELON / COFFEE_BEAN / MARIGOLD 选入 6 卡并确认进 Battle。**

**边界要准确：** 此回退并未恢复 30/20 波 replay（ChooserAdventureReplay 仍有 Area5 gate；5-2.json opt-in 已移除；WaveCount 仍 20/10），但重新暴露了 R96 明确要 defer 的 pool49 与缺图 dataOnly 卡选卡入口，且使“any finished W5 profile 回落首通数据池/首通 chooser”的裁定、R96 报告/门禁不成立。这是一条根因、两条产品不变量失败断言（5-2 E52-6、5-1 E51-3），800 与 1280-Wide 均复现。

| 编号 | 级别 | 摘要 | 直接证据 |
| --- | --- | --- | --- |
| **R4-DATA-F01** | **高（阻断 R96 deferral）** | finished W5 profile 初始 fallback 正确（5-2 pool34 / 5-1 pool33）；真实 SHOP→Back（0 购买）后 LevelRuntime.ChooserStore.cs:29-38 从持久化 finished profile 重建 snapshot，绕过 R96 的构造期 fallback：pool/cards→49，snapshot finished→true，firstTime→false；随后 pool49-only 卡可真实选中并进 Battle。 | §2；800b runs/w5m2r44data_800b/run.log:412,476-477,488,553,756；1280 :412,483-484,495,560,764 |

**已独立复验为 PASS：**

- **R96 warning 键盘路径**：fresh 5-2 真窗，真 Input.ParseInputEvent：Y/Space/Enter=YES 逐条推进，N/Esc=NO/Re-pick 且不弹暂停菜单/不清选择，未知 A 被 modal 吞掉，无 warning 的 Space 不确认，Escape 不暂停；连续两个 Enter 最终才确认；R96 重构后的真 pointer YES/Re-pick 仍正确。两窗同值（§3）。
- **R96 finished W5 初始 fallback**（store 未打开之前）：5-2 pool34/cards34、5-1 pool33/cards33、首通 waveCount 20/10、无自动选卡、无 pool49 卡；成立（§4）。
- **5-2 数据/route/首通 preview**、5-1 数据边界：无 opt-in、波表首通、route/pending 正确（§4）；R96 的先前复验未被推翻。
- fresh 冻结镜像基线全绿：build exit0；Core **1957/0**；CoordinateGate 203 files PASS；LevelIdGate 183 PASS；capability current；validate exit0；selftest 239/0；golden 30/0（§1）。

**另附低严重度源偏差（未计作第二条阻断）：** R96 用 Input.ParseInputEvent(Key.Y) 真窗接受 SUN 警告时 cue log 实测新增 sfx:tap.ogg。项目把新键盘路径接进原鼠标 AcceptChooserWarning/RepickChooserWarning，二者无条件 _audio.PlaySfx("tap.ogg", -8f)；原版 LawnDialog::KeyDown（210-234）直接 Dialog::ButtonDepress(ID_YES/NO)，不经过 LawnDialog::ButtonPress 的 SOUND_GRAVEBUTTON/按键音（Dialog.cpp:448-460），即键盘确认不带这个鼠标 tap。键盘行为状态机正确，但音效源等价有偏差；另有静态观察：HandleChooserWarningKey 接受 Key.KpEnter，原版 210-234 只列 SPACE/RETURN/y/Y（未在真窗另验 KpEnter）。非本席主角度，请 MECH/音频席裁定是否单列。

## 1. 只读边界 / fresh 镜像 / 基线

- **开工/探针时：** HEAD 37d45b1；git status --short 为空。主仓只读；没有改 production/test、没有 commit。
- **仓外镜像：** work\w5-m2-review4-data-r141\scratchproj。从上一轮镜像刷新主仓 src/tests/tools/docs，构建前逐文件 SHA256 对齐：LevelRuntime.cs 49F084C8…F1F2A3、LevelScene.SeedChooser.cs E8937CBE…57F8CB、LevelScene.cs 7B7466CB…D9B32、5-2.json 171DC3D9…C116D8、LevelRuntime.ChooserStore.cs 均与主仓 HEAD 同。新代码只在镜像的 src/Dev/W5Review44DataProbe.cs/.tscn（源码 SHA256 5E91FC44…F5BF7F / B6D13B4D…95D149）；runner run-scratch44.ps1、基线 run-baseline44.ps1。
- **透明记录（并发改动）：** 本席完成两窗独立探针并开始/完成冻结镜像基线后，主仓在工作期间被其他方的未提交 R97 修改弄脏（LevelRuntime.cs、LevelRuntime.ChooserStore.cs、LevelRuntime.Coins.cs、R93W5M2Probe.cs；另有别席未跟踪的 INDEPENDENT_W5_M2_REVIEW4_VISUAL_R141.md）。这不是本席写入，也**未纳入本报告结论**；本报告所有产品引证/失败/计数均来自镜像同步时的 clean 37d45b1（镜像未再同步）。本席确曾用任务 runner 在其后误跑一次 R49 800，exit0/144 pass，但已非 frozen HEAD，故不把它当 HEAD 证据。R97 修复的复验需另轮/lead另派。

**fresh 冻结镜像基线（work/w5-m2-review4-data-r141/run-baseline44.ps1）**

| 门禁 | 实测 | 日志 |
| --- | --- | --- |
| solution build / probe build | exit0，0 errors | work/w5-m2-review4-data-r141/{build.log,probe-build.log} |
| Core tests | **1957 passed / 0 failed / 0 skipped** | .../core.log |
| CoordinateGate | **PASS 203 files** | .../coordinate-gate.log |
| LevelIdGate | **PASS 183 files** | .../levelid-gate.log |
| capability --check | current | .../capability-check.log |
| --validate-data | exit0；levels=50 / crossIssues=0 | .../validate-data.log |
| 1-1 selftest | **239 passes / 0 failures** | .../selftest-1-1.log |
| save golden | **pass=30 fail=0**，exit0（KNOWN-REJECT 同前） | .../save-golden.log |

**独立真窗探针（新写 W5Review44DataProbe，EN；Engine.TimeScale=0；真窗口 + 真 GetViewport().PushInput pointer；键盘走真 Input.ParseInputEvent）**

| 窗 | 结果 | 日志（SHA256） |
| --- | --- | --- |
| 800×600，window=800x600 visible=800x600 offset=(0,0) | exit1（仅两条产品 invariant FAIL）；**32 pass / 2 fail**；:762 summary | runs/w5m2r44data_800b/run.log（1336 行；E17E4DC04E2BD868B0E56BD735E4E85F91186E2F0E3B6442D7D15DADC6690AC5） |
| 1280×720-Wide，window=1280x720 visible=1066x600 offset=(133,0) | exit1（同两条）；**32 pass / 2 fail**；:770 summary | runs/w5m2r44data_1280/run.log（1344 行；C0B7DBCAF3E2490D07DAEB6C8984095627A85D01376CDF0FDAF1E2CD7F1AB08D） |

> 透明记录：第一版 800 跑过一次 31 pass / 3 fail；第 3 条是我自己的夹具把 fresh5-2 streetSlots 写死 ==10。新 seed 20261249 的推导 preview count=9（RT.StreetSlots=9、PreviewHandles=9、StreetPreview.Count=9，三者一致；capacity 不是硬总和），不是产品缺陷。改成核对 plan/handles 一致并加新 seed 后 800b 与 1280 均只剩 E52-6/E51-3 两条产品 fail。第一版日志保留作透明记录，不作为判定。

## 2. R4-DATA-F01 — fallback 在 chooser SHOP→Back 后丢失（高，阻断）

### 2.1 源因果链（clean 37d45b1）

1. R96 只把 W5 fallback 放在 LevelRuntime.cs:216-239 的构造期选卡快照分支：AdventureFinished==true && definition.Area==5 时把 snapshot.Unlocks 换为 definition.SeedBank.Chooser.Pool、snapshot.AdventureFinished=false，随后才 SeedChooserPolicy.Evaluate。初始检查显示这个分支生效（§4）。
2. 真实的 chooser 内 SHOP 按钮对 finished 或 Level>=25 的 profile 解锁（LevelScene.SeedChooser.Store.cs:33-34,85-159）。真实 Back 走 StoreScreenOverlay.Close → Closed 回调 ApplyChooserStoreClosed（LevelScene.SeedChooser.Store.cs:165-186）；即使没有购买，也重读 UserProfileStore.LoadOrCreate() 然后调用 _runtime.SyncPersistedProfileAfterChooserStore(profile)。
3. LevelRuntime.ChooserStore.cs:29-38 直接以持久化 profile 重建：Unlocks = profile.Unlocks.ToArray()、AdventureFinished = profile.AdventureFinished、…；**没有重走 R96 的 Area5/fallback gate**。持久化 profile 仍是 finished=true / 49 个植物解锁（+SHOVEL 共 50 token）。SeedChooserPolicy.Evaluate 因而重新得到 pool49、showChooser=true，覆盖 _chooserDecision；ChooserAdventureReplay（LevelRuntime.cs:408）仍被 Area5 gate 压为 false，_autoCardSeedIds 被置空。
4. LevelScene.SeedChooser.Store.cs:197-243 ApplyChooserUpdateAfterPurchase 按新 rt.ChooserPoolSeedIds 给 UI 补缺失的 live 卡（:205-220），_chooserSeeds 从 34/33 真增到 49；旧选择/银行保留；ChooserIsFirstTimeAdventure 由 snapshot 的 true 状态变为 false。R96 报告 W5_M2_R96.md:24,35-36 的 “finished profile 对 W5 回落首通数据池/无 pool49” 与 WORLD5_SCOPE.md:37,316 的 defer 条件均被此可达路径打破。

### 2.2 fresh 真窗复现（both 800/1280，持久化 finished profile 形状）

用 Level=50, AdventureFinished=true, Unlocks=全49植物+SHOVEL, Purchases=0 的 profile（真实通关后的 Profile 形状；不是作者探针 Level42 的替身），Seed=20261250/20261251。

**A. 5-2**

- 初始（还未开商店）：runs/w5m2r44data_800b/run.log:412 =
  phase=Chooser ui=Interactive pool=34 cards=34 maxIdx=33 snapFinished=False snapUnlocks=34 snapLevel=50 firstTime=True replay=False ... req=6 autoPicked=0 bank=0 selection=[] ... waveCount=20 budgets=20 → **R96 初始 fallback PASS**。
- 真实 pointer 选 SUNFLOWER、FLOWER_POT（bank2/selection2）→ 点真实 SHOP → :462 opened=True overlay=ChooserStoreOverlay intro=False → 真时间让商店 interactive（:474 waited=119 interactive=True）→ 点真实 Back → :474 clickedBack=True openAfter=False valid=False，回同一个 Chooser/Interactive、选择[SUNFLOWER,FLOWER_POT]/bank2 保留。**0 购买、0 改档**。
- 回 chooser 后同处立即（:476）：
  phase=Chooser ui=Interactive pool=49 cards=49 maxIdx=48 snapFinished=True snapUnlocks=50 snapLevel=50 firstTime=False replay=False decisionShow=True retail=49 req=6 autoPicked=0 bank=2 selection=[SUNFLOWER,FLOWER_POT] ... waveCount=20 budgets=20
  → E52-6 FAIL（:477）：pool/cards 必须保持 34、snapshotFinished 必须 false、firstTime 必须 true、不得出现 GATLING_PEA 等 pool49-only 卡。实际全部相反。
- 波表此时仍 :479 waveCount=20 plan=20 budgets=20 flags=[9,19]；replay=False。**30 波未恢复**。
- 继续真实 pointer 点 GATLING_PEA、WINTER_MELON、COFFEE_BEAN、MARIGOLD（前 3 个中 GATLING_PEA/COFFEE_BEAN/MARIGOLD 在 R96 的 pool49 缺图 dataOnly 名册中；GATLING_PEA/WINTER_MELON 是升级卡）进入 6 卡后 Start：:488 warn='SEED_CHOOSER_UPGRADE_WARNING' q=2 idx=0 phase=Chooser firstTime=False queueKeys=[Upgrade,Upgrade]；真 Enter 两次到确认；:553 phase=Battle waves=20 plan=20 cards=[SUNFLOWER,FLOWER_POT,GATLING_PEA,WINTER_MELON,COFFEE_BEAN,MARIGOLD] confirmed=6 → 真实可达、已进 Battle，虽然 20 波首通。E52-8/E52-9/E52-10 PASS 说明这不是仅内部字段：用户确实能选到/带上 deferred 卡。

**B. 5-1**

- 初始（:696）：pool=33 cards=33 maxIdx=32 snapFinished=False snapUnlocks=33 snapLevel=50 firstTime=True replay=False ... bank=0 ... waveCount=10 budgets=10 → **初始 fallback PASS**。
- 真 pointer 选 SUNFLOWER（bank1）→ 真 SHOP/Back，:753 opened=True waited=119 interactive=True clickedBack=True openAfter=False（1280 :761 waited=118）→ :755 pool=49 cards=49 maxIdx=48 snapFinished=True snapUnlocks=50 firstTime=False replay=False decisionShow=True retail=49 req=6 autoPicked=0 bank=1 selection=[SUNFLOWER] ... waveCount=10 budgets=10。E51-3 FAIL（:756）。随后真 pointer 点 GATLING_PEA 可入 bank2（E51-5 PASS），pool又包含 FLOWER_POT（16 张额外 live 卡），waveCount 仍 10。1280 :703,763-764 同值。

**严重度/范围解释：** 这是 R96 本轮裁定和改动的核心不变量；不是旧 W4、pre-4-1、也不是 R95 的 finished-5-1 replay 争议重提。触发条件是任何 finished profile 都默认有权的 chooser SHOP 按钮一次真实往返；R96 自己把 full replay defer 的理由之一就是 pool49 8 张缺植物图，现在该池/入口又对 5-2 和 5-1 都可达。应视为**阻断**，不可写 PASS。

**修复方向（供制作，不是本席改码）：** 将 R96 构造期 fallback 抽成唯一 effective-profile 转换，构造、SyncPersistedProfileAfterChooserStore、SyncPersistedProfileAfterDaveAnswer 每一个重建 snapshot 的入口都必须过同一 gate；或 live rebuild 从已生效 snapshot 的 fallback 字段延续而不是从持久化 finished profile 原样重读。补两条无购买/有购买 SHOP→Back 的 Core+真窗回归（5-2 pool34/firstTime true/49→34、5-1 pool33/no POT/firstTime true；auto0/wave 20/10；W4 unchanged）。

## 3. R96 warning 键盘独立复验 — PASS（两窗）

场景：fresh5-2（Level42/未 finished/unlocks33），新 seed **20261249**。真窗 boot phase=Intro introEnd=6000 daveShift=0 streetSlots=9 previewPlan=9 previewHandles=9 house='R44Fresh52's House' pool=34；自然 SeekTo 进 Chooser **4250**，UI Interactive 34 卡==pool、req6（800b :87,163；1280 :87,163）。

选无日照无盆 6 卡（真 viewport pointer）：[PEASHOOTER,WALL_NUT,CABBAGE_PULT,SNOW_PEA,CHERRY_BOMB,TORCHWOOD]，bank6/selection6（:170）→ 真 pointer Start：SUN，queue2 index0，Chooser/Interactive/unpaused/unconfirmed，官方 EN 文案（:173）。

| 操作（真 Input.ParseInputEvent，Pressed 后 2 frames → Released 后 1 frame） | 实测 | 行（800b/1280 同号） |
| --- | --- | --- |
| 真 pointer YES on SUN | 仍同一 Chooser/Interactive、SUN→ROOF index1/2、同6、未确认 | K2 :176 |
| 真 pointer Re-pick on ROOF | 清 warning/queue/index、同6、Interactive/Chooser/unpaused/unconfirmed | K3 :178 |
| 新 Start→**Y** | SUN→ROOF index1/2，queue2，same6，Chooser/Interactive/unpaused/unconfirmed | K4 :183 |
| **N** | ROOF 清除、queue0、same6、Interactive、不暂停、未确认 | K5 :186 |
| 无 warning 按 **Space** | 不确认/不暂停，仍 Chooser/Interactive/same6/unconfirmed | K6 :187 |
| 新 Start→**Space** | SUN→ROOF index1/2，still Interactive/unconfirmed | K7 :192 |
| **Escape** on ROOF | =NO/Re-pick：清除、Interactive/Chooser、paused=false、same6 未确认；**不弹暂停菜单** | K8 :194 |
| 新 Start→未知 **A** | 被 modal 吞；仍 SUN queue2/index0/unpaused/unconfirmed | K9 :197 |
| **Enter** | SUN→ROOF index1/2，still Interactive/unconfirmed | K10 :200 |
| 第二次 **Enter** | 队列耗尽才确认 same6，key/queue/index 清，LawnLay | K11 :207 |
| 推进到 Battle | wave20/plan20，BattleCards6 同序，20 盆，sun50 | K12 :265 |

- 说明：新键盘路径按原版 LawnDialog.cpp:210-234 映射 Y/Space/Enter→YES、N/Esc→NO；LevelScene.cs:4093-4100 在 _resumePrompt/_paused、chooser ESC/Menu/Space/Enter 分派之前处理，且只对非 Echo 的 pressed key；N/Esc 清 warning 后不落入暂停，实测成立。R96 把鼠标/KB 合到 Accept/Repick 后 pointer 仍正确（K2/K3）。Key.KpEnter 额外接受见 §0 观察，未实测。
- **新观察（低，非主判定）**：Y 后 _audio.CueLog new [sfx:tap.ogg]（800b:184；1280:184）。原因：LevelScene.SeedChooser.cs:1008-1040 的 AcceptChooserWarning/RepickChooserWarning 无条件 _audio.PlaySfx("tap.ogg",-8f)，KB 共用；原版 LawnDialog::KeyDown 直接 Dialog::ButtonDepress(ID_YES/NO)，没有走 LawnDialog::ButtonPress 的 SOUND_GRAVEBUTTON，也无 tap 调用（PvZ LawnDialog.cpp:197-207,210-234，Dialog.cpp:448-460）。状态机 PASS 不受影响。

## 4. 数据 / route / deferral（初始）/ advisor 边界

- **D1/D2 PASS**（数据断言约在 :77-82）：5-2 FinishedAdventureReplaySchedule=false、首通 waveCount20、flags[9,19]、budgets[9].BasePoints=4、budget count20；pool34 末位 FLOWER_POT、无 KERNEL_PULT；5-1 waveCount10、flags[9]、pool33 无 FLOWER_POT、无 opt-in。**所有 Area5 data opt-in=false**；optIn=[]。5-2 routed，5-3/5-10 pending。
- **初始 fallback 真窗 PASS**：见 §2.2；5-2 pool34/cards34 maxIdx33 snapFinished=false snapUnlocks34 firstTime=true replay=false；5-1 pool33/cards33 maxIdx32 snapFinished=false snapUnlocks33 firstTime=true replay=false；autoPicked 0，无 Dave locked bank；5-2 初始 req6/waves20，5-1 waves10。初始状态下没有 pool49 卡。
- **边界数据未改坏**：5-2 数据、intro/preview 与 5-1 初态/波表仍首通；R96 只删除 5-2 opt-in；LevelRuntime.ChooserAdventureReplay 的 Area5 gate（:408）在 store leak 后也保持 false，所以 **没有恢复 replay30/20、auto3、Dave-lock**；不要把这行误报成“replay回归”。R4-DATA-F01 是 fallback 的另一半（pool/firstTime）被绕过。
- **辅助状态观察（不另计 FAIL）**：fallback 初始 snapshot 仍保留 Level=50，故 :412 的 decisionRetailSeedsAvailable=40；若按首通 mLevel42 取值源公式应是34。该字段仅在诊断日志使用，Chooser req 仍正确6；记录此半归一化状态，修复时一并处理更干净。
- 未重扫 advisor 所有分支（R94/R95 已过、R96 diff 未动 advisor）；R96 使用的 EvaluateStartButtonWarnings(...ChooserIsFirstTimeAdventure, availableSeedIds:ChooserPoolSeedIds) 在 fallback初态依旧从池34/33取；store leak 后 firstTime=false + available49 是上条 F01 的次生证据（:488 两次 Upgrade，5-1 ROOF可达条件随 POT 回池）。
- 未复跑作者 R93W5M2Probe；未验 CN/HD/像素 A/B/听感；未自然打穿20/10波；不重扫pre-4-1/W4全量。R49 官方 runner 在并发 dirty 后的结果不作为审定证据。

## 5. 新方法（相对 R93–R96 / 前三轮 DATA）

1. **第一次覆盖 chooser-owned Store 往返**：R96 探针仅检查 fresh/replay fallback 初态，没有打开/关闭 SHOP；本席用新 finished-profile 形态（Level50 而非探针 Level42）走真视口 pointer 点 SHOP、等真实 Store 达 interactive、真点 Back，并断言 0 购买后的全部首通 fallback 状态 → 抓到构造期 gate 未覆盖 live 重建路径。
2. **真键盘状态机扩展**：不只测某一条 YES，独立新 seed 下交错 pointer/键盘测 Y、N、Space(Esc/no-warning)、Enter 两次、未知 A 吞键、Esc不暂停、pointer refactor仍正确，并把确认6推进到 Battle 核卡/盆/波。
3. **新 seed 20261249**：fresh5-2 得到 StreetSlots=9 = StreetPreview.Count = PreviewHandles.Count，证明 preview容量非硬和；避免把10当夹具。
4. **两窗一致**（800×600/1280×720-Wide）：核心状态/计数一致，KB/modal/Store Back在 wide 真实生效。
5. **反例边界收紧**：同时报告 leak 后仍20/10、auto0/replayfalse，明确不夸大；动态真选/确认4张pool49-only卡展示实际后果。

## 6. 证据索引（除注明外相对 D:\all\项目\DSH工作区）

- 审定 HEAD 37d45b1（开工 clean）；落盘后本席只新增本报告（主仓其他 R97/视觉文件为他人并发，见 §1）。冻结镜像源与主仓 HEAD SHA256 在构建前一致。
- 本席新探针（仓外）：work/w5-m2-review4-data-r141/scratchproj/src/Dev/W5Review44DataProbe.cs（SHA256 5E91FC441379E05F520582B64DB32E9F852A10BE58BA93354FFF440EACF5BF7F，最终夹具修正版）+ .tscn（B6D13B4D5F31566EFF9DA20548C8C089423212C1CAA1538D3A82E52E9ED5D149）。
- 800 最终真窗：runs/w5m2r44data_800b/run.log（1336行；summary:762=32/2；关键 412/462/474/476-477/479/488/553/696/753/755-756；窗口:14）；SHA256 E17E4DC04E2BD868B0E56BD735E4E85F91186E2F0E3B6442D7D15DADC6690AC5。
- 1280 最终真窗：runs/w5m2r44data_1280/run.log（1344行；summary:770=32/2；关键 412/469/481/483-484/486/495/560/703/761/763-764；窗口:14=1280x720 visible1066x600 offset133）；SHA256 C0B7DBCAF3E2490D07DAEB6C8984095627A85D01376CDF0FDAF1E2CD7F1AB08D。
- 首版夹具透明记录：runs/w5m2r44data_800/run.log（31/3，仅F1 self-fixture），修后弃用；不混入最终统计。
- 基线：work/w5-m2-review4-data-r141/{build.log,probe-build.log,core.log,coordinate-gate.log,levelid-gate.log,capability-check.log,validate-data.log,selftest-1-1.log,save-golden.log,baseline-driver.log}，路径镜像。命令 work/w5-m2-review4-data-r141/run-baseline44.ps1、run-scratch44.ps1。
- 项目源点（HEAD）：src/Level/LevelRuntime.cs:216-239（R96 构造期 fallback）、:408（ChooserAdventureReplay Area5 gate）、:412（firstTime）；src/Level/LevelRuntime.ChooserStore.cs:19-64（29-38 重建 snapshot，60 auto 清空）；src/Level/LevelRuntime.Coins.cs:131-149（Dave路径另一快照重建）；src/Level/LevelScene.SeedChooser.Store.cs:33-34,85-159,165-186,197-243（真 SHOP/Back/Apply）；src/Level/LevelScene.SeedChooser.cs:962-1058（R95/R96警告、Accept/Repick含tap无条件、KB）；src/Level/LevelScene.cs:4093-4100（KB优先）；src/Data/Levels/5-2.json:72-75（无opt-in）、src/Data/SeedChooserPolicy.cs:216-299。
- 原版：work/pvz_research/_src/PvZ-Portable/src/Lawn/Widget/SeedChooserScreen.cpp:556-566,610-698；Lawn/Widget/LawnDialog.cpp:197-207,210-234；SexyAppFramework/widget/Dialog.cpp:448-460；Lawn/Board.cpp:611-615,671-674（首通/replay边界）；Lawn/CutScene.cpp:1036-1070（W5 pots）。
- 前轮/范围：docs/W5_M2_R94.md、W5_M2_R95.md、W5_M2_R96.md:19-36；docs/WORLD5_SCOPE.md:37,264-288,304-316；docs/INDEPENDENT_W5_M2_REVIEW1-3_DATA_R141.md。

**最终判定（W5-M2 第四轮数据/交互/预览，审定 HEAD 37d45b1）：FAIL — 新 FAIL R4-DATA-F01（高/阻断），finished profile 的 W5 first-run fallback 经真实 chooser SHOP→Back（0 购买）被覆盖：5-2 pool/cards 34→49、5-1 33→49，snapFinished→true、firstTime→false；pool49-only 卡可真实选中并进 Battle，虽波表仍首通20/10。R96 的 warning 键盘状态机与初始 fallback 复核 PASS；冻结基线全绿。并发 R97 修改未审，需修复后 fresh 重验。**
