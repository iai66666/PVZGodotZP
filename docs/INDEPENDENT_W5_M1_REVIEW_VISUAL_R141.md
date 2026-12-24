# W5 M1 第一轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review1-visual`（只读独立复验）  
> Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review1`  
> 项目：`D:\all\项目\PVZGodotZP`；检查时 HEAD=`6c47186`，开工时 `git status --short` 无本代理改动（另有并行代理的 DATA 文档）。  
> 结论：**FAIL / 不可判绿**。独立重放确认 5 个视觉 FAIL（VIS-01..VIS-05）。VIS-01/02/03 为本轮新发现且 R49/R50 的 47/0 探针没有覆盖；VIS-04 为 R50 §8 已披露但未关闭；VIS-05 的 ZIndex 风险已由 R50 披露，本次定位到其未移植 ARMS 渲染组的根因。

本代理未改 production/test、未 commit；唯一新增仓库文件为本报告。为取得作者探针没有渲染过的中间飞行帧，我在**仓库外**的 `work\w5-research\ind-review-visual-r141\scratchproj` 逐文件复制当前 HEAD 的工程，在副本中临时加入 `IndR141VisualProbe.cs/.tscn`；副本的构建/运行/截图均不进入被审仓库或测试集。

## 1. 实跑基线与新方法

1. 先读 `docs/FIDELITY_GATES.md`、`docs/USER_BUG_LEDGER_W1_W3.md`、`docs/WORLD5_SCOPE.md`、`docs/W5_M0_ROOF_GEOMETRY_R141.md`、`docs/W5_M1_PARTIAL.md`、`docs/W5_M1_R49.md`、`docs/W5_M1_R50.md`，并按侧栏要求复核 A/B/G6 历史视觉项。
2. `dotnet build PVZGodotZP.sln -c Debug --nologo`：exit 0（0 error / 192 warning，均为既有警告量级）。
3. 用 lead 给的 runner 实跑作者探针 `res://src/Dev/R49W5M1Probe.tscn`（`-NoBuild -Locale en -TimeoutSec 300`）：
   - 800×600：`-Tag ind_r141_vis_800`，**47 pass / 0 fail**，`window visible=800x600`，battle digest `9C054AD5209480E2 len=1068`；日志 `runs\ind_r141_vis_800\run.log`，截图 01..08。
   - 1280×720：`-Tag ind_r141_vis_1280 -Wide`，**47 pass / 0 fail**，`window visible=1066x600 window=(1280,720)`，battle digest 同为 `9C054AD5209480E2 len=1068`；日志 `runs\ind_r141_vis_1280\run.log`，截图 01..08。
   - 作者探针证明 25 盆位置/数量、battle digest 两窗相同、Cabbage 数值命中/绕盾、Bungee wave/sky-drop 计数、奖励、RoofCleaner owned/trigger 等；**它的截图断言不是全状态视觉证明**（见 §3 VIS-01）。
4. **新方法（针对作者探针漏掉的渲染窗口）**：在外部副本中用同 seed=20261213、真实 `LevelScene`、同真实窗口/同 `DisplayServer` 复现到 Battle，然后在 `rt.Step()` 之间 `await ProcessFrame + FramePostDraw` 把 Cabbage 发射后的每一段飞行暂停到屏幕并截图；另独立生成一个 `related=0` 的普通 `Z_21` 俯冲，在高空→低空阶段逐步 `rt.Step()` 后截图。两窗各跑；日志：`indvis_800.log`、`indvis_1280.log`，`indvis2_800.log`、`indvis2_1280.log`（在 `work\w5-research\ind-review-visual-r141`）。`indvis*` 目标在 x=420 屏门（复验 R49 同场景，证实 fallback），`indvis2*` 目标在 x=650 普通 Z_01（长抛物线、影子越过左 5 列盆区，可在裸屋顶上直接看影子）。

### 1.1 已实窗确认通过的部分（不是全绿背书）

- **双窗/宽屏**：作者探针两个分辨率 47/0，battle digest 完全一致；实际视口 800×600 与 1066×600（窗口 1280×720，宽屏世界 1.2×、左扩 160px）。HUD/卡槽锚定与屋顶背景左右扩展符合既有 W4 宽屏框架，未见黑边、拉伸或新坐标 FAIL。
- **roof 地图 / 25 花盆**：`runs\ind_r141_vis_800\ind_r141_vis_800_02_battle_25_pots.png` 与 1280 同名 02 图：背景 background5 正常、左上 5 列×5 行 25 盆随屋顶坡度，第 4 行被底缘裁切属于 800×600 原版布局；作者探针同时实测 x=40+80col、y=GridToPixelY(col,row,Roof)，25 个全 `IsBasePlant`。未购 RoofCleaner 时 0 mower。
- **Cabbage 轨迹与抛物线影子本身**（数值 + 实际像素）：独立 `indvis2_800.log` 逐 tick（tick679 age1→797 age119）记录；例：age25 `(125.603,302.849,Z=-141.016,rot=-1.691)`，age55 `(222.326,278.669,Z=-215.361,rot=-2.664)`，age85 `(319.049,254.488,Z=-186.205)`，age115 `(636.189,224.25,Z=-47.492,rot=-4.611)`（x650 长射）；Z 先升后落。`shadowAnchor=True`，锚点始终 X+3、Y=ShadowY+10，scale 依次 0.938→0.800→0.829→1.293，等于 `1.6*200/(clamp(-Z,0,200)+200)`。800/1280 的 `indvis2_*_b_cabbage_age115.png` 可见裸屋顶上随高度变大小的暗椭圆影子（800 放大裁图 `out\crop_long115_proj_shadow.png`）；投影逻辑无 FAIL。**注意：这里通过的是“弧 + 影子”，不是投射物美术——VIS-01 的弹体贴图错误另列。**
- **Cabbage 命中/奖励**：hit tick=797，hp270→230，shield1100→1100（长射为 Z_01 无盾）；`indvis*_c_cabbage_hit_frame.png` 命中帧；`ind_r141_vis_*_05_flower_pot_seed_packet.png` 可见 FLOWER_POT 卡包；`ind_r141_vis_*_06_award_flower_pot.png` 两窗均显示 “YOU GOT A NEW PLANT!”、Flower Pot 卡图、25 价、英文名/描述和 NEXT LEVEL 按钮，未见缺字/错位；作者探针记录 `awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`。
- **RoofCleaner（已购）**：`runs\ind_r141_vis_*\ind_r141_vis_*_07_roof_cleaner_idle.png` 两窗可见 5 个屋顶清洁车（800 靠左屏边缘裁切对应 mPosX=-21 源值，1280 宽屏可完整看到）；`08_roof_cleaner_triggered.png` 顶行触发后动画 frame=3.733、MowerPhase Running。未对 idle cache 像素级同一性给出通过结论（见 §5）。

## 2. 失败清单（按严重度）

### VIS-01【新发现 / blocker】Cabbage 飞行体实际画成绿色豌豆 fallback，不是 CABBAGE 美术，旋转全不可见

- **复现（800 与 1280 双窗）**：真实 5-1 Battle 在 pot(0,2) 种 Cabbage-pult，对 row2 的 Z_01/Z_07 发射；在 rt.Step 后渲染中间帧，两窗弹体都是无叶脉的纯绿圆球（`out\indvis_800_b_cabbage_age025.png`、`out\indvis_1280_b_cabbage_age115.png`、`out\indvis2_800_b_cabbage_age115.png`、`out\indvis2_1280_b_cabbage_age115.png`）。在 `indvis2_800` 的绿色圆球没有肉眼看出的旋转；正确贴图应是有叶脉/白高光的 30×27 `Cabbagepult_cabbage.png`（已实看该原版资源），而画面是无叶脉的 28×28 绿圆（与 `ProjectilePea.png` 一致）。
- **实窗日志原文**（四条 scratch 日志均同一行号 257，800/1280 都 hit）：
  `WARNING: projectile 'CABBAGE' declares image 'reanim/textures/reanim/Cabbagepult_cabbage.png' but it could not be loaded; using fallback texture`
- **根因代码链**：
  - `src/Data/GameData/actors.json:175`：CABBAGE `image = "reanim/textures/reanim/Cabbagepult_cabbage.png"`（该文件实际在 `assets_local/generated/startup_slice/reanim/textures/reanim/`，存在；在同目录 `images\reanim\...` 不存在）。
  - `src/Level/LevelAssets.cs:88-100`：`Texture()` 只保留 `images/`、`menu/`、`locale/` 前缀，其余一律拼成 `images/`，于是请求一个不存在的 `images/reanim/textures/reanim/Cabbagepult_cabbage.png`。
  - `src/Presentation/Combat/ProjectileVisualCatalog.cs:45-60`：加载失败立即 PushWarning 并返回 `_fallbackTexture`；`src/Level/LevelScene.cs:1243-1246` 把 fallback 设为 `ProjectilePea.png`。
  - `src/Level/LevelProjectileLayer.cs:150-176` 仍按 28×28 豌豆尺寸/ResolveDraw 绘制并旋转，所以错误弹体横飞全程；命中/绕盾数值正确掩盖了此视觉故障。
- **为什么作者 47/0 没拦住**：`src/Dev/R49W5M1Probe.cs:269-294` 在 `rt.Step()` 循环中只读逻辑，直到 hp 变化（弹体已移除）才 `await Frames(1); Shot("03_cabbage_planted")`；期间从未渲染过飞行中的 projectile，因此 `ProjectileVisualCatalog.Resolve("CABBAGE")` 从未执行，warning 不出现在作者日志。新独立法在飞行中停帧渲染立刻暴露。
- **修法要求**：让 ProjectileDefinition 的 reanim texture 路径通过正确的资源解析（或把贴图放到现有 `images/` 契约并同步 data），并在探针加 `UsesFallbackTexture == false`、加载纹理 30×27、两窗至少一张 age>0 飞行帧；不能只保留数值断言。

### VIS-02【新发现 / blocker】Bungee 没有绳索与落点纸靶的画面，普通俯冲也无预警

- **原版证据**：`PvZ-Portable/src/Lawn/Zombie.cpp:5543-5585` 的 `DrawBungeeReanim` 先 `DrawBungeeCord(g,-22)` 画整条从屏幕顶到身体的绳索，再画 body/cargo，最后画 arms；`Zombie.cpp:5588-5609` `DrawBungeeTarget` 在无 cargo 的 Diving/Screaming/AtBottom/Grabbing 阶段在目标落点画 `IMAGE_BUNGEETARGET`（`Board.cpp:6434-6438` 单独 RENDER_ITEM_ZOMBIE_BUNGEE_TARGET）；`Zombie.cpp:5866-5899` 是以 body 轨道位置向上平铺 `BungeeCord`。原版 EN 素材实际存在：`work\pvz_research\asset-pipeline\en\images\BungeeTarget.png`(71×76，纸靶+箭)、`BungeeCord.png`(8×64)。
- **项目现状**：`src/Presentation/Actors/PlantZombieActors.cs:2642-2686` 的 `ApplyBungeeVisual` 只切 body clip，未画任何 aux；全 `src/**/*.cs` 搜 `BungeeCord` 命中 0；`assets_local/generated/startup_slice` 下 `BungeeCord*`/`BungeeTarget*` 均为 0 个文件（只有 3 个 bungee_scream.ogg 和 Zombie_bungi reanim）。R50 §8.1 已自认未画。
- **独立实窗复现**：`out\indvis_800_a_bungee_natural_dive_no_cargo.png`、`out\indvis_1280_a_bungee_natural_dive_no_cargo.png`。日志 `INDVIS BUNGEE0 phase=4 alt=3073 col=4 row=1 x=360 y=135 related=0` → `INDVIS BUNGEE1 phase=5 alt=89 col=4 row=1 x=360 y=135 related=0 guard=373`；即 Screaming/Diving、无 cargo、目标落点在 pot(col4,row1)，此时应有纸靶+上拉绳。1280 宽屏图里整只 Bungee 在 x≈610–710/y≈55–155 完全可见，上方天空与落点盆面均无绳、无纸靶（800 因 HUD 遮住头顶只看得到手足，**以 1280 图为准**；裁图 `out\crop_a_bungee_target.png` 另见 800 目标格无纸靶）。作者 04b 两窗的 sky-drop 载体同样无绳（`runs\ind_r141_vis_1280\ind_r141_vis_1280_04b_bungee_descending.png`）。
- **影响**：Bungee 是 5-1 allowed + 强制 intro 的正式敌人；落点预警是原版完整视觉表现，缺绳还破坏“从天上吊下来”的读形。属于 G1/G6 与用户原版还原硬门禁，不是可接受的“后续 polish”。

### VIS-03【新发现 / blocker】Bungee 载体完全没有原版随高度缩放的落点影子（Z_21 无 shadow 数据）

- **原版证据**：`Zombie.cpp:9372-9390` 每个 Bungee 走 DrawShadow；`9537-9546` `ZOMBIE_BUNGEE` 分支 `aShadowOffsetX -=12`、`aScale = AnimateCurveFloat(BUNGEE_ZOMBIE_HEIGHT-1000=2000,100,mAltitude,0.1→1.5,LINEAR)`，随后因 `mZombieType==ZOMBIE_BUNGEE` 执行 `aShadowOffsetY += mAltitude` 把影子钉回地面；`9557-9560` 以 `PvzpDrawImageCenterScaledF(PLANTSHADOW, …, aScale,aScale)` 画随下降从极小长到 1.5× 的椭圆。这是原版可见的 Bungee 影子，不是额外特效。
- **项目现状**：`src/Data/GameData/actors.json` 的 Z_21 对象没有 `shadow` 字段（PowerShell 读得 `Z_21 shadow = null`；keys 也确认不存在）；`src/Actors/ActorInstance.cs:528-536` 的 `ShowsGroundShadow` 首个 gate 是 `Definition.Shadow is not null`，所以从不下发任何 GroundShadowItem；`src/Level/ActorSceneBridge.cs:260-289` 的普通 zombie 影子循环永远跳过它，也没有高度曲线补偿。故不是“用错偏移”而是整个 Bungee 影子缺失。
- **实窗**：`runs\ind_r141_vis_1280\ind_r141_vis_1280_04b_bungee_descending.png`（alt<150、cargo 正在松开）和独立 `out\indvis_1280_a_bungee_natural_dive_no_cargo.png` 中未见载体下方的椭圆影子（独立日志确认 `related=0`、alt89 可见）。其中自然俯冲目标格有盆，单张图可能受盆遮挡，**实窗缺席只作辅助；决定性证据是上述源分支与项目无 shadow 数据的代码链**。项目此前 G6 明确要求“阴影所有飞弹/角色不得缺失”，这是新漏项（R50 §8 并未列 Z_21 影子）。

### VIS-04【已披露但仍 FAIL】被举 Cabbage 无随高度移动的影子（旧地面影子被隐藏，未重画）

- **原版证据**：`src/Lawn/Plant.cpp:4005` 的 `Plant::Draw` 内先 `DrawShadow(g,aOffsetX,aOffsetY)` 再画 body；`Zombie.cpp:5563-5582` 的 `DrawBungeeReanim` 以新 Graphics `mTransY +=30 - mAltitude`（roof col≤4 再 +10）调用整个 `aPlant->Draw(&aPlantGraphics)`，因此被举植物的影子与 body 一起随 carrier 上升（并保持原版相对偏移）。
- **项目现状**：`PlantZombieActors.cs:562-588` 的 `ApplyBungeePlantFollow` 在 `OnBungeeState != 0` 时仅把 Sprite 上移并 `SetShadowVisible(false)`（571-574），没有任何替代 shadow 绘制；`ActorSceneBridge.cs:246-309` 的 BuildGroundShadowItems 只遍历僵尸与 projectiles，不补被举植物。结果影子完全消失。R50 §8.1 已披露“未在 carrier 上重画随高度的移动阴影”。
- **实窗**：`runs\ind_r141_vis_800\ind_r141_vis_800_03b_bungee_holding_plant.png` / 1280 同名图，Cabbage 被托举到 carrier 高度（探针测 alt=144，视觉 delta=-144）时，原格与盆面均无影子；R50 自称的“阴影随 carrier 上移”并未实现。验收按 G6“阴影位置原版、不能缺失”应 FAIL。

### VIS-05【新发现 / 高，层级】Bungee 的 ARMS 覆盖组未移植：被抓植物/货物与 carrier 的前后叠层不等价原版

- **原版证据**：`Zombie.cpp:54` `constexpr int RENDER_GROUP_ARMS=2`；`Zombie.cpp:330-333` 把 `Zombie_bungi_rightarm_lower2`、`Zombie_bungi_rightarm_hand2`、`Zombie_bungi_leftarm_lower2`、`Zombie_bungi_leftarm_hand2` 赋给 ARMS 组；`Reanimation::Draw` 只画 normal 组（`PvzpLib/Reanimator.cpp:957-960`），`DrawBungeeReanim` 顺序为 `DrawBungeeCord → Draw body normal → Draw cargo/plant → DrawRenderGroup(ARMS)`（`Zombie.cpp:5547-5585`），即**只有第二对手臂覆盖在货物/植物上，carrier 的躯干/头/腿/正常组在植物之后面**。
- **项目现状**：`ReanimPlayer.cs:50-59,858-867` 只有 shield/overShield 两个分组；`PlantZombieActors.cs:1661-1662` 只在 `Definition.ArmorAppearance?.Shield` 存在时 ConfigureShieldGroups；Z_21 无 armor，全项目 grep `Zombie_bungi_rightarm_lower2`/`RENDER_GROUP_ARMS` 零命中，也无任何 Bungee 专用 supersequence 分层绘制。所有 33 根 Zombie_bungi 轨道都在 base group；程序集里 carrier 与 plant 的 Actor Z 分别是 `RowBandZ.ZombieBodySlot(row)` 与 `PlantSlot(row)`（`ActorRenderOrderRules.cs:70-75`），同排 zombie 的**整个 Sprite**晚于植物绘制，因此不仅第二对手臂、carrier 的躯干/衬衫/头等也压在植物或 cargo 上。
- **实窗可见证据**：1280 `runs\ind_r141_vis_1280\ind_r141_vis_1280_04b_bungee_descending.png` 中部被吊的 CONE 货物把 carrier 的持物第二对手臂完全盖住（`out\crop_04b_wide_cargo.png` 放大：CONE 完整盖在红衣 Bungee 前，看不到源版压在货物前/环抱的 Bungee 大臂）；`out\crop_800_03b_held.png` 中白菜遮住 carrier 躯干。作者 47/0 只断言父级 ActorSprite visible/follow，没有验证渲染组顺序。R50 仍只写用 dropped 自身 Sprite 跟随并承认“不是 carrier 内部渲染子层，ZIndex/绘制顺序仍按 dropped 自己”，但没有指出 arms 组的源顺序缺口。
- **影响**：货物/被举植物的遮挡关系与原版明确不同；对 5-1 的 cargo/held plant 是可见层序错误，也对后续 5-5 BungeeBlitz 的所有空投埋同一个根因。

## 3. 结论与返修准入

- **判定：W5-M1 第一轮独立视觉验证 FAIL。** 作者探针两窗 47/0 与相同 digest 只能证明其已测数值/对象属性，不推翻上述实窗/源码证据。尤其 VIS-01 是“运行时看得见的错误角色贴图 + 未经渲染的覆盖盲区”，VIS-02/03 是整类必需 Bungee 画面缺失，按 `FIDELITY_GATES.md` §2 G1/G6 与 §4 必须打回修复，重新自审后再跑全新三遍独立验证。
- **关闭证据建议**：修复后除作者探针外，至少重跑本报告 `out\indvis*` 对应中段截帧：CABBAGE 正确纹理且非 fallback；普通 Bungee 在 alt≈89 时可见 rope+paper target；Bungee shadow 可按高度尺度核对；held plant alt144 有移动 shadow；cargo/holding 时仅 ARMS 覆盖货物、躯干在货物后方。

## 4. 覆盖声明 / 未升级为 FAIL 的风险

- 本代理主要负责列出的 roof 地图、25 盆、Cabbage 抛投/影、Bungee cargo/held plant/sky drop、RoofCleaner、奖励画面；未重审全部 5-2..5-10（仍 pending，不在本轮范围），也未重复机制/数据派的全量源码对照。
- **RoofCleaner idle cache**：`LevelScene.cs:1398-1410` 用 live ReanimPlayer 的 9 帧 timeline 代替原版 `DrawCachedMower` cache（R50 §8.3 已披露）。本次 800/1280 07/08 图未见明显缺件/错位，但未做像素级 cache 同一性对照，保留为未关闭风险而非新增 FAIL。
- **Bungee preview**：作者探针只截 Intro 首帧，未截 chooser 街景。此次没把 roof street placement/Dave/Bungee 预览列为本轮通过或失败；本轮已确认的 FAIL 足以判不绿。
- **无外部依赖修改**：未改 `src/`、`tests/`、工具或资产；临时探针位于外部 scratch 副本，证据日志/截图位于 `D:\all\项目\DSH工作区\work\w5-research\ind-review-visual-r141`；本报告是仓库唯一新增本代理文件。