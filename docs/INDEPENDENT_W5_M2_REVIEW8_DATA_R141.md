# W5-M2 第八轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh w5-m2-review8-data（未参与 W5-M1/M2 制作）。Timeline：tree=tree-e9fc03cd373e4dd5，task=w5-m2-review8。
> 项目 D:\all\项目\PVZGodotZP；审定 HEAD=dfeb5d92fc021b012cb68bc53ab8c86cb4fd032e（dfeb5d9，R99：5-2 首通 KERNEL_PULT 奖励接上 Cornpult reanim 美术，status 仍 dataOnly）。
> 开工 git status --short 为空；本席未改 production/test、未 commit；仓内只新增本报告。工作产物在 D:\all\项目\DSH工作区\work\w5-m2-review8-data-r141 与 runs\w5r8data_800（下文相对 D:\all\项目\DSH工作区）。
> 原版对照：work\pvz_research\_src\PvZ-Portable\src（下称 PvZ）。
> 已读：docs/FIDELITY_GATES.md 全文；WORLD5_SCOPE.md 首通/replay deferral 与 5-2 条款；W5_M2_R93–R98 结论/修法、W5_M2_R99.md 全文；INDEPENDENT_W5_M2_REVIEW1..7_DATA_R141.md（REVIEW7 DATA 全文；其余 1–6 结论/关键段）；W5_M1_R49..R93 各轮标题/结论摘要。范围按 lead：只验 5-2 / 5-1 边界 / R99 近期改动，首通范围；W5 finished replay 按 W5_SCOPE 明确 deferred；不重扫 pre-4-1 / W4 旧全量。

## 0. 结论（先给 lead）

**PASS（本席数据 / 交互 / 预览范围，HEAD dfeb5d9，800×600 首通范围）— 未发现新 FAIL；R7-DATA-01（5-2 首通 AwardScreen 的 KERNEL_PULT 2× 种子包无植物插画）已由本席独立真窗实测确认修复。**

| 项 | 本轮实测（HEAD dfeb5d9，800×600，seed 20261272） | 证据 |
| --- | --- | --- |
| **R7-DATA-01 复验** | **已修 / PASS**：5-2 通关 AwardScreen 的 2× KERNEL_PULT 包现在解析出真实 Cornpult 缓存画（Body=Cornpult/anim_idle，parts=20，3 帧非空，bounds 3,24→101,96），只含 CORNPULT_KERNAL、不含 CORNPULT_BUTTER；LastIllustrationSource=reanim；包内插画区实测 891 个玉米黄像素(10.5%)，R7 同区基线仅 2 个(0.02%) | §2；runs\w5r8data_800\run.log:557-558,578-584；w5r8data_800_03_award_screen_kernel_pult.png |
| R99 静态数据（P_35 / Cornpult.json / 跨文件） | **PASS**：源哈希/sha 与官方 EN main.pak 一致；anim 范围、隐藏轨前缀=恰好 1 条 Cornpult_butter、无 anim_eye、bodyRate 10..15、blink15/anim_face/5f、shadow(0,47)、status dataOnly + health-only + shoot:null 全部对上；almanac / cards.json actorCardArt 一致 | §2.1–2.2；run.log :16-23 |
| 5-2 数据 / route 未变 | **PASS**：roof5 / chooser pool34 末 FLOWER_POT 不含 KERNEL_PULT / 20 波 flags[9,19] / reward [KERNEL_PULT] / next 5-3 / 无 replay opt-in；5-1 pool33/wave10；42 routed，5-3 pending schemaVersion 2；全部 34 已实现植物的关卡池里 **0 个** 含 KERNEL_PULT；KERNEL_PULT cost=100 | §3.1；run.log :23 |
| 新 seed 20261272 街景预览 oracle | **PASS（新角度）**：从本 run 真实 20 波表逐类型计数 [0:35,2:8,3:8,4:5,20:2] → BUNGEE 帽 1、total58、cap10 → 期望 6/1/1/1/1=10，与 StreetPreview.Entries/StreetSlots/PreviewHandles 全同；实际 [Z_01x6,Z_02x1,Z_05x1,Z_03x1,Z_21x1] | §3.2；run.log :97-98 |
| 真实 post-5-1 profile → 5-2 首通全链 | **PASS**：Intro 6000/Dave0/street10/house 非空 → 4250 Interactive chooser 34 卡/req6/firstTime/no auto-pick（chooser 中预览仍在 10 个，符合源）→ 真指针选 6 卡无警告 → Battle 20 波/6 卡/20 盆/sun50/grazetheroof → 14929 tick 清场后 KERNEL_PULT seed award → 落地→Collect→600t→Won；profile Level42→43、Unlocks35→36（KERNEL_PULT 恰 1）、AdventureFinished=false | §3.2–3.3；run.log :96,175,188,195,253,546,576 |
| AwardScreen 文本/Award 数据 | **PASS**：title YOU GOT A NEW PLANT!、name Kernel-pult、desc 41 字符真实 EN、price 100；layer visible、ticks 220；_awardPlantPose=null 是 actorCardArt override 的既定缓存包路径 | §2.3；run.log :577-578 |
| **新交互 C7：AwardScreen NEXT LEVEL** | **PASS**（新角度）：淡入完成后真指针点 (402,521) → _awardNextLevelRequested=true、1 条 sfx:tap.ogg（28→29→29）、仍 Won/未暂停；StartupTransition.IsTransitioning=true, PendingLevelId=5-3（5-3 仍 pending 是 M3 边界，非新 FAIL） | §4；run.log :592-593 |
| 自写探针断言 | **25 PASS / 2 FAIL**（800×600 一次；run.log :595 SUMMARY）。2 条 FAIL 都是**本席夹具断言写错**（S3 贴图路径前缀写错；C6 的 green 阈值把绿色包底当失败条件），产品证据同 log 通过；按 lead「立即落盘、不再扩跑」**未重跑修正版、未跑 1280** | §5 |
| Core / validate / selftest / golden / gates / capability / 官方 R93 | **本轮未跑**（静态读码+R99 claim 之外，本席不冒称这些门禁的 fresh 结果；按 lead 收敛指示只跑了一次 800 新探针） | §7 |

**一句话**：R99 把 P_35 的 Cornpult 真实美术元数据接上（仍 dataOnly，未开 M3 玩法），没有改动 5-2 数据/route/池；本席独立真窗 800×600 确认 5-2 首通奖励页 2× 种子包从「空包」变为真实 Kernel-pult 插画，文本/奖励/保存/下一关跳转全部一致，**未发现新 FAIL**。

## 1. 只读边界 / 镜像 / 本轮实测

- 主仓只读：未改 production/test、未 commit；落盘前 git status --short 仅见其他席的 docs/INDEPENDENT_W5_M2_REVIEW8_MECH_R141.md（非本席），落盘后另加本报告。
- 仓外 scratch：work\w5-m2-review8-data-r141\scratchproj（由 REVIEW7 DATA 的 scratch 复制后，把 src/tests/tools 与主仓逐文件 SHA256 比对并同步：actors.json、R93W5M2Probe.cs、7 个测试文件、Cornpult.json；最终 src/tests/tools 相对主仓 diffs=0，仅多本席 src\Dev\W5Review8DataR141Probe.cs/.tscn）。dotnet build PVZGodotZP.sln -c Debug → **0 errors**（158 warnings 既有）。
- 新探针 W5Review8DataR141Probe（新写，非复制 R7 断言）：真窗 800×600，Engine.TimeScale=0 下真实 GetViewport().PushInput 鼠标、真实 SeekTo/Step 推进；**新 seed 20261272**（R7 用 20261271）。runner work\w5-m2-review8-data-r141\run-scratch8.ps1（与 work\r142-chooser-rerun.ps1 同构，只把 --path/scene 指向 scratch、新增 --realprofile=/--seed=）。
- 只跑 **800×600 一次**（tag w5r8data_800，exit1 因 2 条夹具 FAIL；run.log 712 行，SHA256 9CDAFC8657427829D2C3D6D4EC14566F36492363AA499B4F014CBE224D01DE8B）。收到 lead「立即落盘、不再扩跑」后未再启动任何 probe/门禁/1280 运行。
- 真实 profile 来源：work\w5-review2-data\runs\r2_chain_r175_800\profiles\R175Win_r2_chain_r175_800.json（W5-M1 第二轮真实 4-10→5-1 通关链产物：name=R175Win, Level=42, AdventureFinished=false, Unlocks=35, Coins=32）。复制到 runs\w5r8data_800\profiles\real_after51_w5r8data_800.json 后作为 PVZ_PROFILE_PATH（不修改原文件）。

## 2. R7-DATA-01 复验（R99）：5-2 首通 AwardScreen 的 2× KERNEL_PULT 种子包已有真实植物插画

### 2.1 R99 改动面（git diff e3ed07c..dfeb5d9）

- src/Data/GameData/actors.json +53 行：P_35 reanim/bodyRate/blink/shadow（status 仍未 dataOnly）
- src/Dev/R93W5M2Probe.cs：R99 5-2 真通关 AwardScreen 段
- tests/...：World5M2CoreTests + 7 个 art snapshot 计数/分支（34→35 bodyReanim、28→29 shadow、P_35 blink 等）
- docs/W5_M2_R99.md / R98.md 附注 / REVIEW7 三席
- 未改 5-2/5-1 关卡 JSON、未改任何 gameplay/状态机/路由/池。本地 ignored 新产物只有 assets_local/generated/startup_slice/reanim/json/Cornpult.json（235680 B，SHA256 B902AA7F63A44BE99722EA80BC784C2730900E790D6B946240694F557FA14E8C）；20 张被引用的 png 早已在 assets_local/generated/startup_slice/reanim/textures/reanim/（本席用 Node 逐个 fs.access 20/20 存在）。

### 2.2 静态核对（本席独立读 JSON + 原版源码，不是复述 R99）

- 原版锚点：PvZ PvzpLib/Reanimator.cpp:126 REANIM_KERNELPULT → reanim/Cornpult.reanim；Lawn/Plant.cpp:162-184 body rate RandRangeFloat(10,15) + mBlinkCountdown=400+Rand(400)；Plant.cpp:453-455 初始化隐藏 Cornpult_butter 前缀；Plant.cpp:786-812 shoot anim_shooting/counter30（M3 玩法，未实现）；AttachBlinkAnim（Plant.cpp:2891-3030）rate15、默认 attach anim_face；Plant.cpp:3044 hide prefix anim_eye；Plant.cpp:3871-3875 shadow (0,47)；PlantDrawHeightOffset（Plant.cpp:3538-3699）Kernel-pult 无分支→0；ReanimationLawn.cpp:94-96 cached frame：hide Cornpult_butter 轨 + anim_waterline；MakeCachedPlantFrame（:210-275）默认 anim_idle、mAnimTime 0。
- actors.json P_35（probe S1/S2 PASS）：body=Cornpult, bodyIdle=anim_idle, shoot=anim_shooting, hiddenTracks=[Cornpult_butter]；bodyRate 10..15；blink rateFps=15, attachTrack=anim_face, clips=[{anim_blink, frames:5}]；shadow offset(0,47) scale1；status=dataOnly, components=[health], shoot=null；嵌入 catalog 同值；Implemented plants 仍 **34**、P_35 无 shooter。
- Cornpult.json（probe S3 通过项）：format fps=12, timelineFrames=77, trackCount=26；anims 5 个：anim_blink 0..4(5f)、anim_idle 5..23(19f)、anim_shooting 24..57(34f)、anim_full_idle 58..76(19f)、anim_face 5..76；tracks 26，含 Cornpult_kernal，**以 Cornpult_butter 开头的轨恰好 1 条**（所以 hiddenTracks 的精确名匹配等价原版前缀隐藏），无 anim_eye*；unresolvedImages 0；parts=22，distinct imageFile=20。渲染日志 :557 REANIM loaded Cornpult fps=12 frames=77 tracks=26 anims=5；:558 SEEDPACKET r26 frame card=KERNEL_PULT kind=actor actor=P_35 body=Cornpult/anim_idle@5+0 (animTime=0) ... parts=20 symbols=18 hd=240x240 key=753a08f03fc3f2e9 rebuild=first rasterized=35。
- 源校验（S4 PASS）：磁盘 Cornpult.json SHA256 == B902AA7F…；其 source.pakSha256=437ac2f2… == **本席对官方 EN D:\all\Plants_Vs_Zombies_V1.0.0.1051_EN\main.pak（25020334 B）实算 SHA256 437AC2F28F26A40B957360D6A78F4C7C6D29DBBB210C4DDC58156B04D99FBB35**；source.entry=compiled/reanim/Cornpult.reanim.compiled。
- 跨文件一致（S6 PASS）：almanac.json KERNEL_PULT → reanim=Cornpult, cacheAnim=anim_idle, cacheAnimTime=0, cacheHiddenTracks=[Cornpult_butter,anim_waterline], cardScaleX=.8, cardOffsetX=8, cardOffsetY=6, liveShadowGeometry(0,47)；cards.json actorCardArt KERNEL_PULT → scale .8, offset 8,6, sheetColumn 9。三者（actor / almanac / actorCardArt）彼此一致。
- 非阻断观察：P_35 reanim.walk/eat/death = anim_walk/anim_eat/anim_death 在 Cornpult.json 不存在（同 P_33 的占位惯例）；这三个字段在本项目里只对可生成/可种的 actor 生效，P_35 status=dataOnly 不会生成（implemented 植物仍 34），本席未发现它们被任何生产路径消费（run.log :20）。

### 2.3 5-2 首通 AwardScreen 实测（800×600，R7-DATA-01 复验）

- 真 profile（Level42/Unlocks35/Coins32/no KERNEL_PULT）→ 5-2 Intro 6000/0 → chooser 4250 Interactive 34 卡 req6 firstTime=true replay=false bank0（预览 10 个仍在 chooser，previewRemoved=False）；真指针依次选 SUNFLOWER/FLOWER_POT/CABBAGE_PULT/PEASHOOTER/WALL_NUT/SNOW_PEA → bank6 → Start 无警告（warn='' q=0 phase=LawnLay selected=6）→ Battle：waves20/plan20/cards6/pots20/sun50/music grazettheroof（:96,175,188,195,253）。
- 清场：每 tick KillActorWithLoot 所有存活僵尸，guard=14929 → LevelAwardActive=True kind=seed seed=KERNEL_PULT，ReferenceEquals(LevelAwardReward, Definition.Reward) 成立，battleTick=14930（:545-546）。落地（:559 截图）→ CollectLevelAward() → 恰 600 tick → Phase.Won，LevelAwardActive=false（:576）。
- 保存：_awardCompletionPersisted=true；saved.Level=43、Unlocks=36、KERNEL_PULT 恰 1 次、AdventureFinished=false、finishesAdventure=false、_awardNextLevelId=5-3（:576）。
- 220 tick 后 AwardScreen（:577-578）：Phase=Won, AwardScreenTicks=220, _awardScreenLayer.Visible=True；AwardSeedId=KERNEL_PULT；title YOU GOT A NEW PLANT!；name Kernel-pult；desc 长度 41 = Flings corn kernels and butter at zombies（真实 EN，不是 key）；_awardPlantPose=null（因 actorCardArt override，BuildAwardPlantPose 走 cached Actor card art 分支）。
- **修复证据 C4（:579）**：renderer.TryGetPlantArt("KERNEL_PULT", out art) → got=True, HasPlant=True, BodyDefinition=Cornpult, BodyAnimation=anim_idle, PartCount=20；NativeFrame/HalfFrame/HighResolutionFrame 三者均非 null；HasContentBounds=True，ContentBounds=3,24→101,96；ImageSymbols（18 个）**含 IMAGE_REANIM_CORNPULT_KERNAL，不含 IMAGE_REANIM_CORNPULT_BUTTER**；ReanimLibrary.LoadDefinition("Cornpult")：Textures.Count=21, MissingImageSymbols.Count=0。
- **修复证据 C5（:580-581）**：CardCatalog KERNEL_PULT：HasActorArtOverride=True, ActorArtScaleX=0.8, ActorArtOffsetX=8, ActorArtOffsetY=6, SheetTexture=packet_plants.png@9；ResolveActorArtLayout → (Left=5,Top=7,Width=48,Height=48)，Fitted=False, UseNativeFrame=True；2× 后落在 (360,143)-(456,239)，在 AwardPacketRect(350,129,100,140) 内；绘制后 renderer.LastIllustrationSource="reanim"（真的走了 reanim 缓存，不是 sheet 回退或 blank）。**关键：R7 时同一路径为空包，且 log 有 no plant reanim for card=KERNEL_PULT 警告；本轮 run.log 中该警告 0 条、SEEDPACKET 警告 0 条。**
- **像素证据（独立于贴图 API，C6 数值部分）**：屏幕截图 800×600；只统计解析出的 2× 插画帧 (360,143)-(456,239) 内部（inset 2px，inside=8464）：cornYellow=891 (10.5%)、warm=220、green=6237；R7 同一 96×96 帧的「空包」基线（calib_metric.py 对 R7 截图）只有 **2 个** 玉米黄像素(0.02%)、warm=0。本席目检自己的截图：中央 2× 包内是完整 Kernel-pult（玉米粒主体+投石机臂+叶子），价格 100、标题/名字/两行描述/NEXT LEVEL! 均正常。我的截图 w5r8data_800_03_award_screen_kernel_pult.png SHA256 27C557ABE275C4D6FF33A9E0790C5EF1FFE6F5D1E1E8859C6CAD97A45A65FC13（与作者 r99b 800 同名截图逐字节相同）。

## 3. 5-2 数据 / route / 预览（首通）

### 3.1 数据与 route（S7 PASS，run.log :23）

5-2：schemaVersion=3, terrain=roof rows5, chooser pool=34（末尾 FLOWER_POT，不含 KERNEL_PULT）, required=6, waves=20, flags=[9,19], reward.seeds=[KERNEL_PULT], nextLevel=5-3, FinishedAdventureReplaySchedule=false；KERNEL_PULT cost=100；5-1（边界）pool=33, waves=10；LevelSceneRoute.IsImplemented("5-2")=true、5-3=false 且 reason 含 schemaVersion 2；42 个 routed；**逐一遍历 42 个 routed 关的 chooser pool：含 KERNEL_PULT 的 = 0**。R99 未改任何关卡 JSON（diff 空），故 R1–R6 的 20 条首通预算逐字段 oracle 结论沿用不重算。

### 3.2 新 seed 20261272 街景预览 oracle（R3 PASS，:97-98）

- 本 run 实际 20 波 WaveZombiePlan 计数：[1,1,1,1,1,2,2,2,2,10,2,3,2,4,3,2,5,2,2,12]（合计 60，含 2 个 FLAG → 58 候选）；按类型 index 原始候选 [0:35, 2:8, 3:8, 4:5, 20:2]。
- 原版 CutScene.cpp:583-589：BUNGEE 帽 1；n=clamp(floor(c*cap/total),1,c)，cap=10（Intro.StreetZombies.Capacity 实测 10），total=58：35→6；8→1；8→1；5→0→夹 1；1→0→夹 1 ⇒ **6+1+1+1+1=10**。
- 实际 StreetPreview.Entries 非零项 = Z_01x6(c=35), Z_02x1(c=8), Z_05x1(c=8), Z_03x1(c=5), Z_21x1(c=1)，与 oracle **逐项全同**；TotalCandidateCount=58 与手工一致；Count=10 == StreetSlots.Count=10 == PreviewHandles.Count=10。
- Intro：Phase=Intro, tick=0, introEnd=6000, daveShift=0, streetSlots=10, previewHandles=10, house='R175Win's House', pool=34（:95-96）。自然推进到 **4250** 才入 Chooser；ui=Interactive, cards=34 == pool order, req6, firstTime=true, replay=false, bank0, 未确认=0；chooser 期间预览仍 10 个（previewRemoved=false，源 SeedChooserScreen.cpp:1024-1033 在 chooser 里用预览僵尸做 Almanac 命中；项目在 StartBattle 才移除——R7 已把该语义对上）。

### 3.3 真实指针选卡 → Battle（R5/R6/B1 PASS，:177-253）

6 张（SUNFLOWER/FLOWER_POT/CABBAGE_PULT/PEASHOOTER/WALL_NUT/SNOW_PEA）逐张真实视口 pointer 点击 → 每次 bank 1..6、最终 selection 与选择一致（未确认 0）；Start 后 warn=''、q=0、phase=LawnLay、ChooserSelected=6；自然推到 Battle：waves=20, plan=20, cards=6（==选择，无 KERNEL_PULT）, RoofFlowerPotsPlaced=20, sun=50, LastMusicTrack=grazetheroof；截图 w5r8data_800_01_battle_20pots.png（SHA256 BC1C758E…）。

## 4. 新角度：AwardScreen「NEXT LEVEL!」真实指针交互（C7）

- 淡入 220t 后按钮 rect=(324,500,156,42)，中心 (402,521)；Snapshot: _awardButtonGlowLayer.Visible=True。
- 真 pointer 在按钮上 down+up：_awardNextLevelRequested=true、未暂停、Phase 仍 Won；CueLog 28→29→29（down 恰 +1 sfx:tap.ogg，up 0）；StartupTransition.Instance.IsTransitioning=true, PendingLevelId="5-3"（:592-593）。即 **NEXT LEVEL 不是死按钮、不会崩溃**；它按数据 nextLevel=5-3 开始转场，而 5-3 仍是 pending（GetUnsupportedReason=schemaVersion 2 → ShowNotMigrated「重建中」屏）——M3 边界，不是本轮新 FAIL。
- 观察（未计 FAIL，需真实 OS 指针才能定论）：把合成 pointer hover 到按钮上，w5r8data_800_04_award_before_hover.png 与 05_award_hover_next.png 与 03_*.png 逐字节相同（hoverChangedPixelsInButtonRect=0）。DrawAwardScreenGlow 用 GetLocalMousePosition()；Viewport.PushInput 未必更新该值（本席其它 hover 断言靠游戏自己的 GuiInput 才成功）。本席未用 Input.WarpMouse/真实桌面前后截屏复核（lead 已叫停），因此只记 OBS，不当作产品 FAIL。

## 5. 本席探针 2 条 FAIL 的自查（都是夹具期望错误，不是产品；按 lead 指示未重跑）

800 run :595 R8D SUMMARY tag=w5r8data_800 wide=0 pass=25 fail=2。

| FAIL | 本席原断言（错的） | 实测 | 诊断 |
| --- | --- | --- | --- |
| :18 S3 | 用 res://assets_local/generated/startup_slice/ + imageFile（"reanim/Cornpult_*.png"）检查 20 张引用贴图存在 | missingFiles=20 | **路径拼错**：真实目录是 startup_slice/reanim/textures/<imageFile>（例 ...\reanim\textures\reanim\Cornpult_husk5.png）。本席另用 Node 对 20 个 distinct imageFile 逐个 fs.access（已核实全部存在，missing=0）；同 log 的渲染器也以 35 张贴图成功 rasterize（rasterized=35→35 textures）。**非产品**。S3 中其余项（fps/timeline/tracks/anims/prefix/no anim_eye/unresolved0）全已实测为真。 |
| :584 C6 | 在 yellow>300 且占比>3% 之外，另加 green < inside*0.5 | inside=8464, yellow=891(10.5%), **green=6237** | 绿色条件是本席错的：种子包的插画窗口底图本身是绿色（BLOOM & DOOM 绿田+草地），R7 空包的该区域也几乎全绿。**黄色条件实际成立**（891 个 / 10.5% ≫ R7 基线 2 个 / 0.02%）。**非产品**。 |

→ 本席未跑修正后的 800 重跑、未跑 1280-Wide、未跑官方 R93W5M2Probe、Core、validate-data、selftest、golden、CoordinateGate/LevelIdGate、capability。上述 PASS 依据是本 log 的通过行 + 独立静态核对 + 原版源码，本席不冒称全绿计数。

## 6. 非阻断观察（供 lead 记账，不构成本轮新 FAIL）

1. **R7-DATA-01 已清**：本轮 run.log 0 条 SEEDPACKET ... KERNEL_PULT ... base+price only/no-reanim 警告；AwardScreen 2× 包已有真实玉米图（像素+符号双证）。
2. **1× 落地包/卡面外观按 r115 规则 switched to reanim cache**：R7 的 1× 落地包走 allowOriginalSheet 的 packet_plants.png@9；R99 后 1× 同样因有缓存而走 reanim cache（TryGetCardArt && HasPlant 优先于 sheet；这是 r115 注释写明的既定规则，所有 reanimable 卡一样）。本席 800 落地截图 02_award_packet_landed.png（SHA256 59927A2C…）中 1× 包有真实 Kernel-pult 图；不当作新回归。
3. **placeholders**：P_35 walk/eat/death 指向 Cornpult.json 不存在的 anim_*（同 P_33 的占位惯例），当前 P_35 dataOnly 不生成、无消费路径；记 OBS。
4. **既有 deferred 边界（未重验）**：post-5-2 非 finished profile 重入 5-2（R7 O1）仍按 firstTime 35 卡含 KERNEL_PULT（现在卡面已有图，但它仍只有 health 组件、无 shooter）；finished-adventure replay 按 W5_SCOPE/R96 明确 deferred；snapLevel/Dave 回退等前轮记录未碰。
5. **AwardScreen hover glow 像素未变**（§4）——合成指针 / GetLocalMousePosition() 的疑问，未定论，未计 FAIL。

## 7. 证据索引（除注明外相对 D:\all\项目\DSH工作区）

- 主仓 HEAD dfeb5d92fc021b012cb68bc53ab8c86cb4fd032e；git diff --stat e3ed07c..dfeb5d9 仅 R99 + REVIEW7 文档。本席只新增 docs\INDEPENDENT_W5_M2_REVIEW8_DATA_R141.md。
- **本轮 run**：runs\w5r8data_800\run.log（712 行，SHA256 9CDAFC8657427829D2C3D6D4EC14566F36492363AA499B4F014CBE224D01DE8B）。关键行：:14-15 window；:16-23 S1–S7（:18 夹具 FAIL，:20 placeholders OBS）；:25 真 profile；:95-98 Intro + 新 seed 预览 oracle；:174-175 chooser 4250；:177-188 6 次 pick + R5；:195 R6；:253 B1；:545-546 award-start guard14929/seed；:557-558 REANIM/SEEDPACKET 成功帧；:576 C2 保存；:577-578 AwardScreen 文本；:579 C4 art；:580-581 C5 layout；:583-584 像素 OBS + 夹具 FAIL；:592-593 C7 NEXT LEVEL；:595 SUMMARY 25/2。
- **本席截图（800×600）**：runs\w5r8data_800\w5r8data_800_01_battle_20pots.png（BC1C758EDEC7F87E69CB283BDB8FDB4774C213197005DDE8AD747D45E779118E）；..._02_award_packet_landed.png（59927A2CD49125C752EE04BCE06E523F0A87F20DCF5679C52D259C90E567432A）；**..._03_award_screen_kernel_pult.png（27C557ABE275C4D6FF33A9E0790C5EF1FFE6F5D1E1E8859C6CAD97A45A65FC13）**；..._04_award_before_hover.png / ..._05_award_hover_next.png（与 03 同 SHA）。
- **对照**：runs\w5r7data_800\w5r7data_800_03_award_screen_kernel_pult.png（R7 空包 2× 包）；标定脚本 work\w5-m2-review8-data-r141\calib_metric.py 对 R7/R99 同 96×96 帧：R7 yellow=2(0.02%), warm=0；R99-author yellow=893(9.7%)。本席 w5r8data_800 的 03 实算 891(10.5%)。
- **本轮 scratch/探针**：work\w5-m2-review8-data-r141\scratchproj\src\Dev\W5Review8DataR141Probe.cs/.tscn（新写）；runner work\w5-m2-review8-data-r141\run-scratch8.ps1；profile 副本 runs\w5r8data_800\profiles\real_after51_w5r8data_800.json（跑后 Level43/unlocks36）。
- **源/产物**：src\Data\GameData\actors.json P_35（约 :4112-4177）；src\Data\GameData\cards.json actorCardArt KERNEL_PULT；src\Data\GameData\almanac.json KERNEL_PULT；assets_local\generated\startup_slice\reanim\json\Cornpult.json；reanim\textures\reanim\Cornpult_*.png；src\Level\LevelScene.cs:2242-2296（BuildAwardPlantPose actorCardArt override）、:7326-7424（DrawAwardScreen）、:7571-7574（DrawAwardPacketFallback）、:3631-3681（AwardScreen click/key）、:3865-3897（NEXT LEVEL→RequestBattle）；src\Level\RuntimeSeedPacket.cs:833-936（TryResolveActorParts + hiddenTracks）、:341-388（ResolveActorArtLayout）、:469-504（reanim cache 优先于 sheet）、:819-824（R7 空包旧分支）。
- **原版锚点**：见 §2.2（Reanimator.cpp:126、Plant.cpp:162-184/453-455/786-812/2891-3030/3044/3538-3699/3871-3875、ReanimationLawn.cpp:94-96,210-275、CutScene.cpp:583-589、SeedChooserScreen.cpp:1024-1033）。

## 8. 诚实边界 / 未做

- **只跑了 800×600 一次新探针**（25 PASS/2 夹具 FAIL）；**未跑 1280×720-Wide**、未重跑修正后探针；按 lead「立即落盘、不再扩跑」停止。
- **未跑** Core / validate-data / selftest / golden / capability / CoordinateGate / LevelIdGate / 官方 R93W5M2Probe；本席不把 R99 文档中的 1958/0、93/0、30/0、239/0 等当成本轮独立结果。R99 静态数据与 AwardScreen 新角度为独立实测。
- 5-2 通关是确定性清场（每 tick KillActorWithLoot，与 R49/R7 同法 14929 tick），不是自然操作打完 20 波；未验 CN/HD/1920×1080/全屏/音频听感（--mute，只看 CueLog 计数）。AwardScreen hover glow 只有合成指针 OBS（见 §4）。
- 未修任何 production；未 commit。未把 P_35 的 dataOnly/M3 未实现当合格；R99 的「只补美术、不开玩法」事实（status 仍 dataOnly、无 shooter、不在任何已实现 chooser 池、5-3 仍 pending）已独立核到。

**最终判定（W5-M2 第八轮数据 / 交互 / 预览，HEAD dfeb5d9，800×600，首通范围）：PASS — 未发现新 FAIL；R7-DATA-01 已由独立真窗确认修复（5-2 首通 AwardScreen 的 2× KERNEL_PULT 包已有真实 Cornpult 植物插画，符号/布局/像素三重证据）；5-2 数据/route/新 seed 预览 oracle、真实 post-5-1 profile 首通全链、奖励保存与 NEXT LEVEL 交互一致。自写探针 2 条 FAIL 均为本席夹具路径/阈值写错（S3 / C6），非产品；未重跑修正版、未跑 1280 与全套门禁。未改 production/test、未 commit，仓内只新增本报告。**
