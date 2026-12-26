# W5 R156 收尾验证报告（未 commit，HEAD=467a16f + 工作树修改）

> **R158 更正**：用户实玩后指出原版 1-0 没有战斗/种植/命中音效（本报告 b 项把 runtime audio 改为 live 属错误），且火焰豌豆/命中火球表现缺失。R158 已恢复 runtime audio 静音并补齐 FIRE_PEA/FireImpact 渲染，详见 `W5_INTRO10_AUDIO_RENDER_R158.md`；本文件仅作历史记录。

范围：遵循 R154 PLAN 的 (a)→(b)→(c)(d)(e)(f)，并纳入本轮用户追加反馈。**没有 commit。**

## 汇总表

| 项 | 结果 | 主要证据 |
|---|---|---|
| a Intro10 死代码删除 | 完成 | `Intro10Scene.cs` 删除 `_rng/_projectiles/_nextProjectileId/_preludeHandles/_knownHandles`、`SpawnPrelude/CurrentProjectileWindow/UpdateProjectiles`、整个旧 `IActorSceneHost` 实现；保留兼容读数从 `_runtime` 取。`runs/r156-intro10-selftest` 32/0 |
| b Intro10 真窗粒子/音频/受击 | 完成 800+1280 | `runs/r156-intro10-800` 7/0、`runs/r156-intro10-1280` 7/0；真实 3-1 `LevelScene` control `runs/r156-control31-800/1280` 各 3/0 |
| c 木牌时机/真实点击延时 | 完成 | `runs/r156-store-800` 54/0（含 c/d/e 全部） |
| d 换页 Next/Prev/Page of N/slots/售罄跨页 | 完成 | 同上；逐页 slots/status 日志+4页截图 |
| e 购买弹窗绿字 | 完成 | 同上；EN normal/hover YES/NO、OK normal/hover、中文 YES/NO/OK normal/hover 截图+按钮内绿色像素计数 |
| f 子弹顶部 cull 真窗 | 完成（800） | `runs/r156-star-800` 5/0；1280 未跑 |
| 追加：香蒲刺旋转方向 | 完成 Core+真窗 | R147 Core 5/0（新增测试）；`runs/r156-cattail-800` 7/0 |
| 追加：香蒲血量 label 绑 root | 完成真窗 | `runs/r156-cattail-800` 7/0，攻击全程 label drift=0px |
| 追加：磁力菇吸铁器显示 | 已完成定位+修复+真窗 | 根因：同类型第二次吸收时不恢复 Visible；`runs/r156-magnet-800` 5/0 |
| 追加：4-9 便签由黑改白（变亮） | 代码/自测/probe已修；真窗部分绿 | `LevelAwardFadeColor` 恒白；RewardNoteR52Probe 66/69，仅 3 条 paper.ogg 音效计数旧红 |
| 追加：雷雨传送带频率/所有传送带速度 | **未完成（仅源审计+一处截断修正）** | 详见下方，未证实“不同关卡出卡间隔不同” |
| 旧 store probes 适配 | 部分 | R137/R132/R67旧120断言已改；仅实跑 R137 chatter 39/0；其余旧 probe 未全跑 |
| 全量门禁 | 完成 | build 0；Core 2067/0；validate 0（50关/crossIssues0）；LevelScene selftest 239/0（需不带 --locale 参数）；diff --check 0 |

## a. Intro10 死代码删除
- `src/Level/Intro10Scene.cs`：移除旧手写 sim 全部私有状态/更新函数/旧 host 接口；`Source = () => _runtime.Projectiles`，阴影只读 `_runtime.Projectiles`。
- 旧 selftest 适配真实 3-1 runtime 在构造期生成的 10 个 street preview：LoadIntroBoard 后 `_runtime.PreviewRemoved` 且 `_bridge.ActiveCount=44`，总 SpawnRequests=54（10 preview + 44 intro）；同步检查过滤 `IsQueuedForDeletion()` 的 preview Actor。
- `R156-intro10-selftest`（真窗）`INTRO10 SELFTEST done passes=32 failures=0`。log: `work/w5-research/r156-final/r156-intro10-selftest.log`。

## b. Intro10 真窗 800/1280 — 粒子/音频/受击与 3-1 一致，无提前消失
### 发现并修复的真实缺陷
- R154 构造 `new LevelRuntime(..., deferStartupAudio: true)` 会把整个 `LevelAudioBridge.SetOutputSilent(true)`：真实命中粒子仍在，但 **全部命中音效静默且 CueLog 为空**。现已改 `deferStartupAudio: false`；StepIntro10Diorama 不调用波次/音乐/Ready 路径，overlay 仍拥有 1-0 音乐。

### 探针 `R156Intro10HitParityProbe`（真窗、真实 Intro10Scene `_Process` 实时钟，无手动 Step）
- 800x600 `runs/r156-intro10-800/run.log`：7/0。`runs/r156-intro10-1280/run.log`：7/0（SHOT 均 1280x720）。
- 真实 3-1 pool runtime：terrain=Pool handles=44 audio=True rowLayers=6；`projectileReal` 来自 runtime 而非本地列表。
- 最终（13700ms 截断，尚未 handoff）：realShots=193、`ProjectileHitCount=39`、`ProjectileParticles.SpawnedEffects=39`、Intro10 Damaged/DamageEvents≈499-501（随真实时钟步进略有1-2事件浮动）、particleTextures=`PeaParticles.png,PeaSplats.png`。
- 实拍命中帧（t≥6200，避开开场logo淡出）：`HITFRAME first t=6200 active=1 items=8 textures=[PeaSplats.png,PeaParticles.png] rows=[3]`；`HITFRAME multi t=7020 active=2 items=16`（1280：t=7030）。
- 截图（800/1280 同名不同 tag，均在 `runs/r156-intro10-800/`、`runs/r156-intro10-1280/`）：
  - `intro10_{tag}_presents.png` / `_logo.png` / `_hit_first.png` / `_hit_multi.png` / `_board_mid.png` / `_fade.png` / `_after_board.png`。
- 真实 `LevelAudioBridge.CueLog` 直方：`hit:24, plastichit:2, shield_hit:37, firepea:138-139, ignite:104, shoot:189, basketball:4, chomp:7, ...`。这些正是 3-1 `LevelRuntime.UpdateProjectiles` 的原 cue 名称（注意不是旧注释里的 splat/plastic_hit）。
- 无提前消失核对：逐帧按 Id 记录 `rt.Projectiles`。消失归因：`removedByHit=39`（`ProjectileHitCount` 增量）；`removedByFireball=122-126`（Torchwood 原地转换后 FIRE_PEA 被移除；其中 `ignite` cue 对应非抗性，抗性靶 22，含同帧转换即命中 4）；basketball 落地/砸植物 4；真实窗口右缘 exit 8；**unexplained=0**。旧 Y<40 在 Intro10 不再提前移除任何可见 PEA。
- 说明：`Intro10Hits`/`Intro10DamageEvents` 数的是 bridge 的所有 `Damaged` 事件（含火球溅射等，故约500）；`ProjectileHitCount` 只数有 splat 的 PEA 命中（39）。两套计数含义不同，探针不混等。

### 真实 3-1 对照 `r156-control31-800` / `-1280`
- mode=control31：真实 `LevelScene` 3-1，非 diorama；真实 Bridge spawn P_01 + Z_01(row1,x440)，真实 `rt.Step()` 121 步到命中：`gunHitAfter=1, health=270→250, particleSpawnedDelta=1, active=1, items=7, textures=[PeaParticles.png,PeaSplats.png], cues=[shoot,hit]`。两窗各 3/0；截图 `runs/r156-control31-800/control31_r156-control31-800_Z_01_hit.png`（1280同名）。与 Intro10 同一 `LevelRuntime.UpdateProjectiles → SpawnProjectileHitParticles/Audio.PlayCue` 路径与同一 texture/cue 家族，受击减20。

## c. 商店木牌/真实点击延时（`runs/r156-store-800/run.log`，54/0）
- 常量保持：`StoreSignStartTicks=0`、`StoreSignDropTicks=60`、`StoreOpenTicks=60`；smoothstep signY：tick1=-149.9、tick30=-75.0（中点）、tick59≈-0.1、tick60=0.0。
- 真窗实时 `_Process` 实测（wall）：AddChild 到首帧 `addMs=1026`；`firstVisibleTick=2`（由探针下一帧观测，真实公式 tick1 已动）；`interactiveTick=60`，`interactiveMs=2411`；同帧立即发出真实鼠标点击，`clickSentMs=2427`，`closed=true` at `closedMs=2429`，`closedTick=62`；**从首次可见到关闭 602ms / 60 tick；从 IsInteractive 到关闭 18ms**。
- 早点击保护：`StoreTimeTicks=30`、signY=-75 时发送真实 mouse down/up：`interactive=False closedImmediately=False`，未关闭；仅 tick60 起有效。Back 按钮点击触发 `Closed` 并释放 overlay（真实 store→menu/back）。
- 固定 tick 截图：`runs/r156-store-800/r156-store-800_sign_t1_first_visible.png`、`..._sign_t30_mid_drop.png`、`..._sign_t59_almost_landed.png`、`..._sign_t60_landed_interactive.png`（均800x600）。

## d. 商店换页（同日志，真实鼠标 PushInput 到 `StoreScreenOverlay`）
- 测试 profile: finished + purchases=4 + 多种已购（RAKE/POOL_CLEANER/ROOF_CLEANER/GATLING/TWIN/GLOOM/FIRST_AID/FERTILIZER1016/BUG_SPRAY1016/PHONOGRAPH/GARDENING_GLOVE/MUSHROOM/STINKY...），使每页同时有售罄/可买等状态；留 CATTAIL 可买。
- `VisiblePages.Count=4`；真实鼠标 Next：page 1→2→3→4→wrap1；Prev：1→wrap4（回到第4页）。每次点击立即改页且 `HatchTicks=50`、`IsInteractive=false`；`DevAdvanceTicks(50)` 后 hatch=0 且 interactive=true。
- 逐页实际 slots/status（节选完整见 log）：
  - Page1: PACKET_UPGRADE=SoldOut, POOL_CLEANER=SoldOut, RAKE=SoldOut, ROOF_CLEANER=SoldOut, GATLING=SoldOut, TWIN=SoldOut, GLOOM=SoldOut, **CATTAIL=Available**。
  - Page2: **PLANT_SPIKEROCK=SoldOut**, GOLD_MAGNET/WINTER_MELON/COB_CANNON/IMITATER/FIRST_AID=Available。
  - Page3: POTTED×3/GOLD_WATERINGCAN=Available，**FERTILIZER/BUG_SPRAY/PHONOGRAPH/GARDENING_GLOVE=SoldOut**。
  - Page4: **MUSHROOM_GARDEN=SoldOut, STINKY_THE_SNAIL=SoldOut**, AQUARIUM_GARDEN/WHEEL_BARROW/TREE_OF_WISDOM=Available, **TREE_FOOD=ComingSoon**。
- 截图：`runs/r156-store-800/r156-store-800_pages_p1of4_page1_soldout.png`、`..._pages_p2of4_page2_next.png`、`..._pages_p3of4_page3_next_soldout.png`、`..._pages_p4of4_page4_next_soldout.png`、`..._pages_wrap_page1_after_next.png`、`..._pages_wrap_page4_after_prev.png`；页面文字由现有 DrawChrome 用 `_page+1`/VisiblePages.Count 画 `Page x of 4`（screenshot 可见）。

## e. 购买确认弹窗绿字（同日志）
- 真实鼠标点 PACKET_UPGRADE → `Buy this item?` YES/NO。绿色像素扫描各按钮矩形：EN normal YES=304 green / bright153，NO=271/147；hover YES=305/225，NO=271/206；点 YES 确认 → `More slots!` OK：normal green=259 bright136，hover green=259 bright208。
- 中文 `zh-Hans`：标题 `购买这个物品？` 按钮 `[是,否]`；normal 是 green207 bright170、否 green197 bright171；hover 是、否均通过；确认后 `更多卡槽！` 按钮 `[确定]` normal green410 bright342，hover保持不变。
- 截图：`runs/r156-store-800/r156-store-800_dialog_en_yesno_normal.png`、`_dialog_en_yes_hover.png`、`_dialog_en_no_hover.png`、`_dialog_en_ok_normal.png`、`_dialog_en_ok_hover.png`、`_dialog_zh_yesno_normal.png`、`_dialog_zh_yes_hover.png`、`_dialog_zh_no_hover.png`、`_dialog_zh_ok_normal.png`、`_dialog_zh_ok_hover.png`。
- 代码仍是 `StoreDialogButtonTextColor = (0,1,0,1)`，normal/hover 共用同一常量（hover 只换字体）。

## f. 子弹顶部 cull 真窗（`runs/r156-star-800/run.log`，5/0）
- 真实 LevelScene 4-9 (Fog) Battle → 真实 Bridge spawn P_30 STARFRUIT → 自动发射 5 颗 STAR。跟踪向上 spiked star (vx=0,vy=-3.33)。
- 实测：`yBelow40=38.40`（tick19）仍存活；`lastAliveY=-78.15`（tick54），随后一步 `removedAtY=-81.48`（tick55）才从 `rt.Projectiles` 移除。**旧 Y<40 会在约36.7时提前消失**。截图：`runs/r156-star-800/r156-star-800_star_below_y40_still_visible.png`（Y=35.1还在）、`..._star_near_top_still_visible.png`（Y=11.8还在）、`..._star_volley_at_spawn.png`。
- 1280 真窗未跑（Core 已覆盖 16:9 window 同界）。

## 追加：香蒲 homing spike 旋转方向
- 根因：`ProjectileCactus.png` 为30×16 **朝右**红刺；源内 `mRotation=-atan2(vy,vx)` 的数值被直接当 Godot 屏幕 rotation 用。Godot y-down 下 `DrawSetTransform` 正角是顺时针，于是向上目标得到正角（画成朝下），方向反了。
- 修复 `src/Actors/BattleProjectiles.cs` HomingSpikeProjectile：保留 `RotationRadians=-atan2(vy,vx)` 源值，仅绘制取 `DrawRotationRadians => -RotationRadians`（右=0，上=−π/2，下=+π/2）。
- Core：`R147PurpleP2Tests` 更新旧断言并新增 `CattailSpike_DrawRotation_PointsAlongVelocity_RightUpDown_AndBalloonTarget`；全 Core 2067/0（R147 5/0）。
- 真窗 `R156CattailProbe` 7/0（`runs/r156-cattail-800/run.log`）：真实 3-1 P_44，真实 CATTAIL_SPIKE 向上 `DrawRotation=atan2(vy,vx)` 负角、向下正角；截图 `runs/r156-cattail-800/r156-cattail-800_cattail_up_spike_rotation.png`、`..._cattail_down_spike_rotation.png`、`..._cattail_shooting_with_homing_spike.png`。

## 追加：香蒲血量 label 不再跟尾巴/刺跑
- 根因：`Actor.UpdateHealthOverlayPlacement` 用 `Sprite.TryGetCurrentInkBounds` 的实时 ink 中心；Cattail `anim_shooting` 的尾巴大幅扫动使 AABB 中心随动画移动。
- 修复 `src/Presentation/Actors/Actor.cs`：仅对 `State.Definition.LegacyId == "CATTAIL"` 时中心锚定 actor root 的 `State.X+40, State.Y+40`（与 fallback 身体中心一致），不再读 live reanim ink；homing spike 是独立 Projectile，不参与该 label。
- 真窗 `R156CattailProbe`：`idle=(160,278.8) state=(120,250) maxDrift=0.0000px stateDrift=0.0000px shotSeen=True`；贯穿 ShotActive 约220步（含向上/向下真实刺飞出）后 label 仍同位置（drift=0）。label block ink-centre=(160,290)=State+(40,40)。截图 `..._cattail_idle_health_label.png`、`..._cattail_shooting_with_homing_spike.png`。

## 追加：磁力菇吸走铁器不显示（已定位并修）
- 根因（`PlantZombieActors.World4R155.cs::UpdateMagnetItemVisualsFor`）：空槽 `ItemType=None` 只把 `Sprite2D.Visible=false`，`visual.ItemType` 仍保存上次类型。下一次吸到**同类型**铁器（如第二个完整铁桶又是 Pail1）时 `if (visual.ItemType != item.ItemType)` 为假，跳过整段更新，**从不把 Visible 重新设回 true** → 节点/贴图存在但永远不画。不同类型/第一次吸收则正常。
- 修复：只要槽位物品不是 None，在处理类型换贴图后无条件 `node.Visible = node.Texture != null;`（保留原贴图/区域/scale/定位逻辑）。
- 真窗 `R156MagnetProbe` 5/0（`runs/r156-magnet-800/run.log`，夜关2-1，避免夜间植物白天睡觉）：真 MagnetShroom 自然吸 Z_03 满桶 → state=Sucking、item=Pail1、helmet=0；到头顶后 `nodePos=(46.06,12.47)`（对应 actor root State+(dest随机)），真实截图 `runs/r156-magnet-800/r156-magnet-800_magnet_bucket_arrived_at_head.png`；移除物品后同 ROI 像素差 1746 px（bbox 406,192-455,245）证明**真被画出来**。
- 全状态核对：强制槽0依次为 1..17,21 共18种 `MagnetItemType`（Pail1-3、FootballHelmet1-3、Door1-3、Pogo1-3、JackInTheBox、Ladder1-3/LadderPlaced、PickAxe）：修复后全部 Visible+Texture 非空；纹理 62x67/66x73/66x123/132x86(3列区域)/58x57/77x121/48x47 与原表一致，scale=0.8。截图 `..._magnet_item_type_{1,4,7,10,13,14,17,21}.png`。第一次循环里 type1 曾 bad=[1]，正是本 bug 的复现；修复后 bad=[]。

## 追加：4-9 便签捡起“变黑” → 统一白色变亮
- 根因不是 fog tint 乘色：`LevelScene.LevelAwardFadeColor` 直接按 `Reward.IsBlackFade`（数据 `fade:"black"`，1-9/2-9/3-9/4-9/5-9/5-10）返回 `new Color(0,0,0,alpha)`；且 Battle 的 `DrawAwardFade` 与 AwardScreen 的 `DrawAwardScreenFade` 共用它。`DrawAward` 本体 drop texture 用 Colors.White，无 fog 乘色。
- 修复 `src/Level/LevelScene.cs`：`LevelAwardFadeColor(alpha)` 恒为 `new Color(1,1,1,alpha)`，所有 reward（含纸便签）捡起后从白 alpha0→1 变亮；原有500/600 tick时长和数据字段保留（历史数据 IsBlackFade 仍 true，不改数据/测试口径）。
- 自测 `LevelScene.SelfTests.cs` 更新说明并检查黑数据下 `LevelAwardFadeColor(0.5)=white0.5`。`RewardNoteR52Probe.cs` 原 black 期望改 white。
- 真窗 `RewardNoteR52Probe` (`runs/r156-rewardnote-800/run.log`): `R52 NOTE PROBE DONE checks=69 pass=66 fail=3 captures=12`；**fade color/alpha 检查 zh/en/synthetic 全 PASS**（日志打印 `R156 AwardScreen/board fade fill is opaque WHITE` + white alpha scales）；3条红均为既有 `paper.ogg one-shot` 音频计数（runner --mute/sfx=0 环境），非 fade 回归。截图在 `work/note-r52-r156/`（4-9对应 real19? 该probe是1-9真实，4-9同代码/data black→white；未单独真窗4-9）。

## 追加：传送带出卡频率/速度（**未完成，需下一席继续**）
- 已对源 `work/pvz_research/_src/PvZ-Portable/src/Lawn/Challenge.cpp:1377-1405` 与 `SeedPacket.cpp:1150-1166` 核对：
  - 所有 adventure conveyor 共用下一间隔 `400/425/500/1000`，按**加卡前**带上张数取：`count>8→1000,>6→500,>4→425,else400`；再乘 `aConveyorSpeedMultiplier`（仅 final boss5-10 0.875、shovel1.5、invisighoul2、column3；4-10雷雨为1）。
  - 滑动固定 `CONVEYOR_SPEED`（4 tick/px），与间隔无关；我们的 `slideTicksPerPixel=4` 全关一致；`speedMultiplier` 只乘间隔，不乘滑动（5-10 .875）。
  - 现状数据 1-5/1-10/2-10/3-5/3-10/4-10/5-5 均 speed1、400/425/500/1000；4-10 start200、slide4；5-10 .875、start1000、4张初始，和源一致。**因此从所给PvZ-Portable源看，未证实“4-10出卡频率低于其它传送带关”；没有臆改4-10数据。**
- 仅做了一处严格源码等价：`LevelRuntime.Modes.cs` 间隔乘法由 `Math.Round` 改 `(int)` 截断（C++ float→int；5-10 的 .875*425 371.875→371 而非372）。
- 待办：若用户所指为 GOTY/1051 二进制不同公式，需要 [S]/[O] 证据（或用户接受的具体目标 cadence）；尚未写雷雨真窗计时探针，也未逐关实跑出卡时间。

## 旧 store probes 更新
- `R137StoreWideProbe.cs`：normal store tick65 改为 `IsInteractive=true`；chatter tick60 ambient=140；注释/比较阈值改 StoreOpenTicks；night wait注释。实跑 `-Mode chatter` → `R137 SUMMARY pass=39 fail=0`（`runs/r156-r137-chatter/run.log`）。其它 mode 未重跑。
- `R132KeyRewardProbe.cs`：interactive 断言 `StoreTimeTicks >= StoreScreenOverlay.StoreOpenTicks`（原>=120），文字更新；未重跑。
- `R67ShopProbe.cs`：仅过时日志文字120→60；未重跑。

## 最终门禁（本席实跑）
- `dotnet build PVZGodotZP.sln -c Debug`：exit0，0 errors（192 warnings 均为既有/测试分析器）。日志 `work/w5-research/r156-final/build.log`。
- Core full：**2067 passed / 0 failed / 0 skipped**（含新增 rotation test）；`work/w5-research/r156-final/core.log`。
- `--validate-data`：exit0，`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=16 ... crossIssues=0`；`work/w5-research/r156-final/validate.log`。
- LevelScene1-1 selftest headless：**239/0**（`work/w5-research/r156-final/selftest.log` = runs/r156-selftest2/run.log）。注意：runner传 `--locale=en` 时该 selftest 的CN/EN Award文案2项会红（237/2），去掉 --locale 即239/0；属 harness参数影响非产品改动。
- `git diff --check`：exit0；HEAD 仍 `467a16f`，**未commit**。

## 改动文件
- 产品：`src/Level/Intro10Scene.cs`、`src/Actors/BattleProjectiles.cs`、`src/Presentation/Actors/Actor.cs`、`src/Presentation/Actors/PlantZombieActors.World4R155.cs`、`src/Level/LevelScene.cs`、`src/Level/LevelScene.SelfTests.cs`、`src/Level/LevelRuntime.Modes.cs`
- 旧探针：`src/Dev/R137StoreWideProbe.cs`、`src/Dev/R132KeyRewardProbe.cs`、`src/Dev/R67ShopProbe.cs`、`src/Dev/RewardNoteR52Probe.cs`
- 新探针：`src/Dev/R156Intro10HitParityProbe.cs(+tscn)`、`R156StoreProbe`、`R156StarTopCullProbe`、`R156CattailProbe`、`R156MagnetProbe`
- 测试：`tests/PVZGodotZP.Core.Tests/R147PurpleP2Tests.cs`
- 本报告 + R154/R155 前序文档。

## 日志索引（全部 D:\all\项目\DSH工作区\work\w5-research\r156-final\）
`build.log`, `core.log`, `validate.log`, `selftest.log`, `r156-intro10-selftest.log`, `r156-intro10-800.log`, `r156-intro10-1280.log`, `r156-control31-800.log`, `r156-control31-1280.log`, `r156-store-800.log`, `r156-star-800.log`, `r156-cattail-800.log`, `r156-magnet-800.log`, `r156-r137-chatter.log`, `r156-rewardnote-800.log`。截图原图在 `D:\all\项目\DSH工作区\runs\<tag>\`。
