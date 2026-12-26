# R162 全植物 × 全僵尸 × 全地图交互回归 · 验证总报告

**任务树：** tree-d3756b637d4628e7 ｜ **项目：** PVZGodotZP ｜ **生成：** 2026-12-26T23:11:52+08:00 ｜ **状态：** 10/10 组最终签收；集成审计“有条件通过”；未 commit，未修改游戏源码或已签证据。

**交付物：** [Excel 总表 R162_INTERACTION_MATRIX.xlsx](R162_INTERACTION_MATRIX.xlsx)（12 sheets，约 1.07 MB）｜ [离线 HTML 查找表 R162_INTERACTION_MATRIX.html](R162_INTERACTION_MATRIX.html)（单文件约 6.90 MB，无 CDN）｜ [TABLE_MANIFEST.json](evidence/R162/TABLE_MANIFEST.json)（统计、文件哈希、3705 图逐文件 sha256/解码）。证据根：[docs/evidence/R162/README.md](evidence/R162/README.md)。

## 1. 结论与验收数字

- **10 组 b_signoff.json 全部 passed:true**；逐组 reviewed==cases，manifest 与签收一致。最终 **1302 案 = 1290 pass + 12 fixed**；无 needs_review、无未清零 GAP（各组 coverage 自签口径）。fixed 12 案分布：G01 1、G02 2、G04 6、G05 1、G08 2。
- **图像：** 1302 × start/process/effect 三条引用 = **3906 条**；经绝对路径、SHA-256、Pillow verify+load 全量核验：**3705 个唯一 PNG 路径，全部存在且可解码，缺失 0、损坏 0**，每案三条阶段路径互异。3906 是引用次数，不是不同文件数：G02 多行多僵尸的 MX 场景有 60 个路径被复用 201 次（G02 693 引用→492 唯一 PNG）。唯一内容 3642 个 SHA-256；唯一文件尺寸：1280×720 1281、800×600 2232、1280×960 192（合计 3705）。
- **集成审计：** [integration_audit.md](evidence/R162/integration_audit.md) 结论为**有条件通过**：最终 build gate 0 warning / 0 error（exit 0）；未发现尚未修复、可静态确证的 R162 源码级阻断缺陷。不是“无保留全绿”，审计保留项见 §5。
- **selftest 更正（重要，以 lead 后续复跑为准）：** 审计初稿的 3 条 selftest 失败系未隔离 APPDATA、沿用了用户 AutoCollect 设置。Lead 用干净临时 APPDATA 复跑 1-1：**exit 0，passes=239 failures=0**（日志 %TEMP%\pvz-r162-final-selftest.log，已核末尾 LEVEL SELFTEST done passes=239 failures=0）。**默认用户设置下 3 条既有测试会因 AutoCollect 失败，非 R162 回归。** 审计正文保留不改，本报告及 xlsx 总览采用更正口径；1-2 的干净 APPDATA 本条只作同一归因说明，不冒称另已复跑。

### 10组最终签收

| 证据组 | 案数 | pass | fixed | reviewed | reworked | 三图引用 | 唯一PNG |
|---|---:|---:|---:|---:|---:|---:|---:|
| group-01 | 64 | 63 | 1 | 64 | 19 | 192 | 192 |
| group-02 | 231 | 229 | 2 | 231 | 21 | 693 | 492 |
| group-03 | 182 | 182 | 0 | 182 | 44 | 546 | 546 |
| group-04 | 245 | 239 | 6 | 245 | 19 | 735 | 735 |
| group-05 | 71 | 70 | 1 | 71 | 20 | 213 | 213 |
| group-06 | 65 | 65 | 0 | 65 | 52 | 195 | 195 |
| group-07 | 149 | 149 | 0 | 149 | 33 | 447 | 447 |
| group-08 | 168 | 166 | 2 | 168 | 57 | 504 | 504 |
| group-09 | 70 | 70 | 0 | 70 | 70 | 210 | 210 |
| group-10 | 57 | 57 | 0 | 57 | 46 | 171 | 171 |
| **合计** | **1302** | **1290** | **12** | **1302** | **381** | **3906** | **3705** |

> reworked 是各组签收的返工口径，可能含跨轮重做，不等于修复 bug 数，也不等于去重案数；完整原始 hashes 在 TABLE_MANIFEST。

## 2. 全量覆盖统计（原始 manifest 同源）

**全量 case：** 49 株植物均有用例（最少 CATTAIL 6 案、最多 DOOM_SHROOM 63 案）；4 地图；7 个原始地形值；63 种 stack 组合（495 案无套种/前置、807 案有）。对象类型 counterpart_kind：zombie 1031、plant 215、none 10、boundary 11、stack 8、terrain_effect 7、coin 7、terrain 5、mechanic 5、plant+zombie 2、control 1。**1031 是 case 的 kind 计数，含 ALL_33_ZOMBIES 等批量泛化对象，不等于单只僵尸专项数**；逐项计数在 xlsx『分布统计』。

| 地图 | 案数 | pass | fixed |
|---|---:|---:|---:|
| lawn_day（草坪白天） | 759 | 753 | 6 |
| roof_day（屋顶白天） | 244 | 242 | 2 |
| pool_day（泳池白天） | 193 | 189 | 4 |
| fog（浓雾） | 106 | 106 | 0 |

| 地形 / 高差（原始值） | 案数 | pass | fixed |
|---|---:|---:|---:|
| flat | 759 | 753 | 6 |
| water | 299 | 295 | 4 |
| roof_slope-slope | 85 | 85 | 0 |
| roof_high-high | 85 | 85 | 0 |
| roof_slope-high | 50 | 48 | 2 |
| roof_high-slope | 20 | 20 | 0 |
| roof_high | 4 | 4 | 0 |

> terrain 的 roof_high（4案，来自 G03）是 coverage/manifest 原文写法，未擅自并入四向；其它四种屋顶向按 shooter→target 区分。草坪黑夜/夜间屋顶按 README 不测（共享/同源）；fog 是唯一夜间图。

### 覆盖矩阵标准化（coverage.md → xlsx『覆盖矩阵』/『覆盖明细』）

- **49×33=1617 个植物×僵尸格全部有判定，无空格**：有正例 1113 格（其中 fixed 7）+ 仅 N/A 504 格。配对级汇总是“有 fixed→fixed；有 pass→pass；全部记录 N/A→N/A”，可跨地图/条件；条件级原判在明细。
- **3597 条规范化覆盖记录：pass 1940 / fixed 8 / N/A 1649**；来源逐格原文 3297 条，组签收口径补全 300 条（G03 dataOnly 8只×5株×4图=160；G04 7只×5株×4图=140，均明确标「记录来源=组汇总补全」，不冒充逐格实测）。
- 标准化仅作汇总视图：raw 原词（pass/hit/HURT/YUCK/TRIGGER/CASE/✓、N/A*、NOHIT/NOEAT、✗*等）和 coverage 行号、来源case 全部保留。**N/A 不是 pass**：N/A=原版不适用/无交互，或 dataOnly/合成越界/相位不适用；不能拿 N/A 凑通过案数。
- 其它地图 sweep 的逐型读数在 a_manifest 的 sweep observed.hitTypes（如 G06/G09），『全部用例』可筛。完整 49×33 逐格批注（来源case/coverage行/依据）、『覆盖明细』、『场景组合』、『分布统计』见 xlsx。

## 3. 主要修复（节选；完整 31 条修复主题见 xlsx『问题修复』）

| 主题 | 根因 / 原版依据 | 修复与复验 |
|---|---|---|
| G01 土豆雷被空中气球误触发自毁 | point-blank 查询漏 EffectedByDamage(rangeFlags)；Plant.cpp:4827、621-622（矿雷77不含Flying）、Zombie.cpp:8087 | IActorHost/ActorSceneBridge 查询传 rangeFlags 过滤，ProximityMineComponent.cs:162 传 _rangeFlags；A 重拍 G01-POTATO_MINE-BALLOON_ZOMBIE-airborne-pass fixed（气球hp270、雷仍armed），地面回归仍炸。 |
| G02 雪豆减速穿透满护盾 | 投射物命中无条件 ApplyChill；原版 TakeShieldDamage 无 FREEZE，只有 TakeHelm/BodyDamage ApplyChill（Zombie.cpp:7607-7670、7735-7737、7835-7837） | LevelRuntime.Update.cs 仅未被护盾全吸收时 ApplyChill；SNOW/REPEATER 两案 fixed：盾1370→1350/1330、ChilledTicks=0，普通僵尸仍 chill1000×0.4。 |
| 屋顶斜坡直射弹穿坡（roof-projectiles + G02） | 缺 Projectile::CheckForHighGround 的 shadow-delta 地面撞击；屋顶无 HIGH_GROUND 格是原版正确（Projectile.cpp:339-390、737-738、760-774；Board.cpp:1063-1071、1089-1092） | BattleProjectiles.cs 移植两臂/阈值并全弹更新shadow，Update.cs 在碰撞后、坡面交接前调用，Host.cs STAR+15，World3R118.cs fireball null splash计数；RoofProjectileProbe **35 PASS/0 FAIL**、平地Day2 PASS；A 重拍 G02 斜坡/VIS图，PEA跨坡t17消失远僵尸HP270。 |
| G02 ZOMBONI drive-over 漏压 X 抖动植物 | SquishRequest 用 floor(snapshot.X) 反推列，抖动 x115/117/118 的 col1 被误判 col0；原版按种植列 mPlantCol（Zombie.cpp:6570-6575） | ActorSceneBridge.cs 改用 PlantStackRules.CellColumn；full13 SUN×ZOMBONI hostAliveEnd=False，full14五行5/5杀（修前3 pass/2 fail）；manifest pass。 |
| G03 HYPNO 不魅惑 IMP；ICE 误冻 Idle BOSS | Z_25 reanim.eatFrameCount缺失→Walker不触发chew event，原版IMP阈值0.33/0.79（Zombie.cpp:4994-4997）；IceTrapRules缺Boss阶段门，仅87/88/89可冻（8058-8062） | actors.json Z_25 eatFrameCount=27+WalkerComponent阈值；A重拍 fixed读数 mc=True effTick892。NightPlantComponents.cs Boss阶段门；Idle79 chilled0/hp40000，HeadSpit89 frozen hp39980；A重拍 ICE×Z_26 pass。 |
| G04 COFFEE_BEAN 不能种到睡眠植物（COFFEE飞位槽） | CanPlantSeedAt之后落CanPlant(hasNormal=true)false；屋顶睡眠状态硬编码；后续P2漏NotOnGround/抓取拒绝（Board.cpp:2755-2769、2208-2211、2762-2764） | LevelRuntime.Battle.cs early return、真实roof槽、跳PlantFlying；后补Rising/Squished跳过+GettingGrabbed拒绝。**6案 fixed**（DOOM roof×2 + pool4）；slot regression **12 PASS/0 FAIL**。 |
| G05 REDEYE_GARGANTUAR 行为和外观缺失 | Z_33 actors.json dataOnly条目缺gargantuar组件、reanim/walk/idle=null→只会走啃且不建Sprite；本应与Z_24同参数（Zombie.cpp:2085-2153、6483-6502） | actors.json 补gargantuar参数并复制Z_24 walk/idle/reanim；status仍dataOnly。重拍 g05-tallnut-redeye **fixed**：state70@188→Squished@321→vanish@822，REDEYE可见；2个回归案中可见并−1800/−40。 |
| G06 STARFRUIT/BOSS 命中框、行门、行伤害 | STARFRUIT col≥5特判缺（Plant.cpp:875-876）；BOSS body x1400..1490错位（Zombie.cpp:691-695）；直射弹strict row（Projectile.cpp:239）；各索敌/行伤害缺BOSS行差0（Plant.cpp:4783-4786、683） | World4SplitStar.cs加特判；BossComponent.cs设body x700..790；Update.cs加IsBoss豁免；新增ZombieAttackRules.TargetRowMatches并统一多查询+RowAreaDamageFilter。B真窗STAR col6 40000→39920、CACTUS/SPLIT_PEA同/跨行−20。后续继修见下。 |
| G07 CATAPULT 受击无白闪、G08 CATAPULT 所有激活态压碎 | G07 ApplyVisualStateCore早返回绕过ApplyChillColor（原版Zombie::DrawReanim 5725-5731）；G08 CatapultComponent不Squish且Z_23 melee rect=-20/1错（Zombie.cpp:485-486、4250-4256、6376-6387、6562-6589） | G07 return前补ApplyChillColor，两案重拍白闪 hp850→810/830。G08 Tick末尾全激活态Squish+Z_23 rect=10/133+审计补刚转Launching/Launching/Reloading；GARLIC/MARIGOLD两案**fixed** deadTick=1549；B T1–T4 4/4。 |
| G09 甜瓜/冰瓜抛投、BOSS 行与FIRE_PEA跨行 | lob直击缺BOSS豁免（Projectile.cpp:239）；melon/lob碰撞多Y带且内部二次strict row（251-252）；溅射缺BOSS dev0（443-446）；InSplashRect多Y带（Board.cpp:9019-9023）；FIRE_PEA跨行BOSS直击/溅射被丢（Projectile.cpp:428-460） | LevelRuntime.Update.cs lob放行IsBoss；BattleProjectiles.OverlapsZombieLob X-only；MelonSplashRules IsHit加IsBoss、InSplashRect X-only；World3R118.cs改用TargetRowMatches。B真窗：跨行BOSS直击−80/溅射−26、普通异行不误伤；melon行1/2/3=26/80/26全chill；FIREBALL−40直击/−13溅射（修前19发0伤）。 |
| 屋顶蒙版/层序/重开/Award与 Fwoosh 火焰 | 5-10误用bg5 mask且门洞z固定（Board.cpp:6704-6705、6192-6196）；AwardScreen缺MAIN_MENU（AwardScreen.cpp:162-177等）；Fwoosh Y固定坡底（Board.cpp:9281-9306） | LevelScene.cs bg6夜景mask、roof z分支、Award按钮（4:3/16:9可见hover点击→MainMenu并持久化；1-1早关/5-10隐藏按原版）；FuseExplosionComponent/IActorHost 逐焰随坡Y。A/B真窗图见 xlsx『屋顶专项』。 |
| 最终 BOSS行 follow-up + 集成审计补充 | strict row残留：ProximityMine二次门、Spikeweed两轮、Squash两处、RowBurn、Scaredy、legacy Explosion、AreaDamageFilter缺BOSS、BOSS纵向rect按row基线偏移210px（Plant.cpp:683,1314-1327,1414,1437,4235,4783-4786；Board.cpp:9382-9388；Zombie.cpp:691-694、8305-8323） | 见 [boss-row-followup.md](evidence/R162/boss-row-followup.md)；最终 FOLLOWUP_DONE failures=0（22:23 gate exit0）：跨行Mine hitAt0 −1800、Spikeweed −20、Squash −1800、Jalapeno −1800、屋顶row0/row1 col8 Mine/Cherry/Doom→row2 BOSS −1800，普通同行/异行对照不回归。BossComponent.OnSpawn per-instance BodyTopOffset=melee.BodyTop−actor.Y→rectY80..510。 |

完整 31 条修复主题（含全部 roof-projectiles 配套：STAR初影+15/PUFF影子/FIREBALL空溅射；AreaDamageFilter/legacy/Scaredy；每次修复的 exact 文件、原始签收条目、A重拍/B回归/审计复核、截图证据路径）见 [xlsx 问题修复](R162_INTERACTION_MATRIX.xlsx)。

## 4. 屋顶专项：用户点名项与未复现实情

- **重新开始 / 进主菜单：未复现“无法正常 restart/main menu”。** 5-1 的 GameOver TRY_AGAIN/MAIN_MENU 在 4:3 与 16:9 真实窗口均进入 reload/MainMenu；暂停菜单在 Chooser 与 Battle 阶段重开/离开→MainMenu 均日志核对。证据：[roof-nav/README.md](evidence/R162/roof-nav/README.md)、其 logs/截图（4x3_after_tryagain_1.5s.png、ws_after_tryagain_1.8s.png、ws_gameover_mainmenu_result.png、battle_pause_leave_result_5-1.png 等）。
- **Award 主菜单按钮：确认缺口并已修。** 5-1 AwardScreen 原版应显示的 MAIN_MENU 原缺；修复后在4:3/16:9可见、hover为Glow、点击回MainMenu且 completionPersisted=True。按原版门槛 1-1 早关与5-10结算页隐藏（5-10 Esc→primary→1-1，不卡；1-1 Esc→1-2）。见 [award-menu/README.md](evidence/R162/roof-nav/award-menu/README.md)。
- **夜间屋顶进家/结算蒙版与 z层序：确认并已修。** 5-10误把bg5白天橙调mask画到bg6夜景上；修复为独立 background6_gameover_mask.png（仅Roof+bg6时选中，原坐标(-220,81)），门洞z按roof分支。前后图在 roof-nav/before、after；独立审计读4张确认。**风险：** bg6 mask 在 assets_local 被 gitignore（原版资源政策），必须随发布资源包交付，不能提交原版素材。
- **斜坡直射：确认并已修（详见上表 / FX-03）。** 根因是缺shadow-delta高差检查，不是IsHighGround；35/0专项探针、前后真窗图、平地2/0对照；PEA跨坡t17地面splat而远僵尸仍270，同坡近/高台平地正常命中。
- **火爆辣椒“450格全烧”：未复现伤害失效，未改伤害逻辑。** 5-1..5-10逐关5行×9列全扫45格，合计 **450/450 格种植成功、4050/4050只 Z_01 在 t=99 烧掉，rowMismatch=0、clickMismatch=0**；证据 [jalapeno_sweep.csv](evidence/R162/roof-projectiles/logs/jalapeno_sweep.csv) 和 [roof-projectiles/README.md](evidence/R162/roof-projectiles/README.md)。范围限制：每格仅普通 Z_01，不是33型逐型；高血量（BodyHealth≥1800只吃1800）等原版边界可能存活；旧CSV早于后续BOSS行补丁。另确证并修了 **Fwoosh 火焰Y不随坡** 的视觉bug（真窗vis_05；仅改视觉Y，不改RowBurn）。
- **既有未修风险：** 旧5-1中途resume（tick19304/77actions）启动回放到t6191被游戏以select rejected清档、fresh；Chooser阶段save/resume正常，Battle阶段leave-game保存成功但未再完整重载验证。不是本轮菜单/重开回归，详见 roof-nav README §2/§5 与审计§5.1。
- **非bug推定：** G10 GOLD_MAGNET pool/fog的SNORKEL NO-EAT为生成x=350没触发入池窗口（spawn760实测GM 300→296）；roof BUNGEE/CATAPULT NO-EAT为预置25花盆竞争，铲掉其它盆后可啃；G10 bugs_fixed=[]。G07/08等其它项目见 xlsx『屋顶专项』RF-08。

## 5. N/A 与诚实注意事项（请和结论一起读）

1. **N/A 不是 pass；0 GAP 是各组自签口径，不是数学上的全玩法证明。** coverage 标准化中 N/A 1649 条（仅N/A配对504），300条 dataOnly 缺格为签收口径补全并标来源；N/A 多为原版规则/数据不交互或合成越界，而非游戏失败。审计§7.9明确：各组N/A依据/视觉兜底口径可能不同，只做完整性/哈希/尺寸与用户点名项抽查。
2. **个别相位/1 tick 顺序偏差仍保留，不是全部完美。** G08 自记非阻断限制：COFFEE唤醒有 **1 tick tick-order deviation（未修）**；GARLIC首咬伤害时点未裁原版；MARIGOLD产金概率仅统计结论；BOSS process 图与 start 较近；3个负向高坡 sweep 的 process/effect 强制同tick。G01 保留少数 pass/N/A 相位归类意见（Z_14首tick自损、Z_20 yeti、Z_21 bungee、BOSS相位等），raw字段仍保留。G03等部分正例名称（expected-ATE/CLEARED）和 G08/G09 的 NOHIT/NOEAT 已在标准化中按图例处理，raw原文可查。
3. **最终一批修复的独立验证边界。** 审计§3.4/§7.2–7.3：最后 BOSS 跨行/纵向rect、Fireball、Coffee Bungee边界等为审计源码对照 + B06/B09最终签收/自测，审计员未另建新探针逐条独立重跑；roof-projectiles 35 PASS、Jalapeno CSV、Award/屋顶真窗日志生成时间早于最后BOSS/Fireball等改动（普通Z_01主路径此后未变），不是对最终二进制的全量重跑。最后 gate build 0err0warn，但**selftest 必须按本报告更正口径**（干净APPDATA 1-1=239/0；默认用户设置下3条AutoCollect既有失败非R162回归）。
4. **发布/维护风险：** 旧存档中途resume replay失效仍在（未修）；bg6 mask 是 ignored 资源，clean clone/资源包必须带上；REDEYE已可测但 actors status 仍 dataOnly、旧evidence文字滞后（低风险维护债务）；src/Dev 72个未跟踪探针不应混入 runtime commit；最后构建未由审计独立验证“排除src/Dev的clean clone”（证据说团队曾排除property build成功）。
5. **视频时点：** 6个 MP4 于2026-12-26 19:42–19:48（文件mtime）由 --start-phase=battle --demo=house-entry --capture-seconds=18 --mute 录制，各 960×720 H.264 30fps 535帧 17.833s 无音轨；它们是早期基线从入家演示到GameOver的18秒窗口，**早于后续屋顶修复，不作为最终回归证明**。路径：D:\all\项目\DSH工作区\r162_videos\PVZGodotZP_*_house-to-gameover.mp4（6个：1-1、2-1、3-1、4-1、5-1、5-10）；逐条绝对路径/sha256见 xlsx『视频清单』与 manifest。
6. **数据口径注意：** raw terrain roof_high 4案来自G03，未被擅自改名；manifest对象名/多目标聚合值保持原样；fixed案中有修复后复测，而不少修复后回归案最终仍标pass并靠B探针/截图复核，不能只数 fixed=12 判断修复数量。多套计量（case 1302、覆盖记录3597、引用槽3906、唯一PNG3705）不要混用。

## 6. 文件核验与读取路径

- **Excel：** 12 sheets = 使用说明 / 签收记录 / 全部用例（1302行×20列，自动筛选、相对超链接三图）/ 三图索引 / 覆盖矩阵（49×33，1617格有批注）/ 覆盖明细（3597条）/ 场景组合 / 分布统计 / 问题修复（31主题）/ 屋顶专项（8项）/ 视频清单（6MP4）/ 字段说明。已用 openpyxl 回读结构，并用 Office 文档渲染（LibreOffice）目检总览、全部用例、覆盖矩阵等；未见缺字/破字/覆盖。文件约 **1.07 MB**。
- **HTML：** 单文件 **6.90 MB**，Chromium 离线 file:// 实测：1302 案卡、3906个懒加载 img 标签、JS/console 0 error；初载显示1302/1302，首屏图 naturalWidth=1280 实际加载；按植物 PEASHOOTER→26、对象 CATAPULT_ZOMBIE→26、地图roof_day+结果fixed→2（两条G04 fixed）、文字用例ID→1、中文“辣椒”→17、地形water+套种LILY_PAD+COFFEE_BEAN→35；重置恢复1302。筛选维度还有地形/套种/证据组；支持中文植物/僵尸别名搜索与下拉显示。
- **机器清单：** TABLE_MANIFEST.json 含各输入 hash（10组 a_manifest、b_signoff、coverage、b_audit；专项文档）、输出 xlsx/html/md 的 hash/size、六视频 hash、3705张引用PNG逐文件 sha256/size/width/height/decode 与每案引用槽汇总；并明确 passed/cases/refs/unique/missing 校验。
- **质量声明：** 本交付只读汇总，未改游戏源码/已签证据，未 commit。数字均由最终 manifest 与图像文件重新计算；“通过”指各组 B 的最终签收结论，不代表审计员或本表作者独立复跑了全部1302案。
