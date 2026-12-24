# W5 M1 第三轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review3-visual`（独立只读，未参与制作/前两轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review3`。
> 项目：`D:\all\项目\PVZGodotZP`；HEAD=`29fd5e7239e951810593c5fb48b393be43262968`（29fd5e7，Round54），开工 `git status --porcelain` 为空。
> 结论：**FAIL（不可判绿）**。第二轮 4 项（VIS2-01 影子 X、VIS2-02/W5R2-MECH-02 Bungee 绝对层/纸靶层、W5R2-MECH-01 row4 X-only 抖动、W5-DATA2-F1 preview Bungee 两次丢弃 jitter RNG）经本轮真窗双窗复核均已修好；但 **R54 的 Bungee 绝对层修复新引入 1 个可见层序回归 VIS3-01：Diving/AtBottom 阶段的 Bungee 本体掉到本行 GroundShadowRowLayer（plant 槽）之下，其随高度影子会先于/压在其脚腿上**。

本代理未改 production/test、未 commit；仓库内唯一新增为本报告。外置 scratch 副本/探针在 `D:\all\项目\DSH工作区\work\w5-review3-visual-r141\`（新 HEAD 的逐文件副本 + 未执行的独立探针），不进入被审仓库或测试集。

## 1. 本轮基线 / 真窗双窗实跑

1. 已读：`docs/FIDELITY_GATES.md`、`docs/USER_BUG_LEDGER_W1_W3.md`、`docs/WORLD5_SCOPE.md`、`docs/W5_M1_R49.md`/`R50`/`R52`/`R54`，第一轮 `docs/INDEPENDENT_W5_M1_REVIEW_{MECH,VISUAL,DATA}_R141.md`、第二轮 `...REVIEW2_*_R141.md`。
2. `git rev-parse HEAD` → `29fd5e7239e951810593c5fb48b393be43262968`；`git status --porcelain=v1` → 空。
3. lead 指定 runner（`work\r142-chooser-rerun.ps1`，root=`D:\all\项目\DSH工作区`）fresh tag / 隔离 AppData：
   - `pwsh -NoProfile -File ...\work\r142-chooser-rerun.ps1 -Tag w5rev3vis_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600`（含 build）→ exit0；`R49 SUMMARY ... pass=61 fail=0`；`window visible=800x600 window=(800, 600)`；battle digest `9C054AD5209480E2 len=1068`。日志 `runs\w5rev3vis_800\run.log`，截图 `w5rev3vis_800_01..08*.png`。
   - `pwsh -NoProfile -File ...\work\r142-chooser-rerun.ps1 -Tag w5rev3vis_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild` → exit0；`R49 SUMMARY ... pass=61 fail=0`；`window visible=1066x600 window=(1280, 720)`；digest 同为 `9C054AD5209480E2 len=1068`。日志/截图 `runs\w5rev3vis_1280\...`。
   - 两窗 `R49 VALUES ... pass=56 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=2 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True` 逐字段相同。
4. 实看截图（800/1280）：`01_intro`、`02_battle_25_pots`、`03a_cabbage_flight`（800：带叶脉 Cabbage 贴图，非豌豆）、`03b_bungee_holding_plant`（ARMS 压白菜、被举阴影可见）、`04b_bungee_descending`（纸靶盖鞋）并做 3× 放大裁图确认。放大图在 `work\w5-review3-visual-r141\c_800_04b_leftbungee.png`、`c_1280_04b_leftbungee.png`、`c_800_03b_left.png`、`c_1280_04b_righttop.png` 等。
5. 新方法（本轮）：直接读两窗 `run.log` 对 R54 各项逐值复核（不只数 pass）+ 对 Bungee 层序/all shadow-row z 做源码级推导（发现 VIS3-01）+ 准备当前 HEAD 的全新 external scratch（`work\w5-review3-visual-r141\scratchproj`，14,402 files/684.9MB），并把独立探针 `src\Dev\IndR141Review3VisualProbe.cs/.tscn` 写入 scratch（计划复核 chooser 实景、自然俯冲/AtBottom 层序与 AtBottom 影子 A/B）。**按 lead 14:10 指令“立即落盘最终报告并给结论；不再扩跑”，该独立探针未执行，不将其算作证据**；本报告裁决只用本轮已实跑日志/截图与仓库源码。

## 2. 第二轮 4 项复验（均 PASS / 关闭）

| 第二轮项 | 本轮复核 | 证据（双窗逐字同） |
| --- | --- | --- |
| **VIS2-01 Bungee 影子 X −18** | **PASS**。`actors.json` Z_21 `shadow.offsetX` 14→−4，`visualRootOffsetX=−3` ⇒ world X=`state.X−7`；source `GetDrawPos` 的 −18 已计入。 | 日志 `R54 Bungee altitude shadow: itemX == state.X-7 ... carriers=[row4 alt3125 X680 Y380; row2 alt3124 X680 Y210] ...`；`bshadow` 中 row4 `@673,472 s0.1`（680−7）、自然 `r0@193,182 s0.1`（200−7），Y=`state.Y+92`、高 alt scale .1。两窗同值。 |
| **VIS2-02 / W5R2-MECH-02 Bungee 绝对层序 + 纸靶层** | **PASS（本轮范围；但见新 VIS3-01）**。sky-drop Diving（未抓取）root=`Grave(row)=row*100−3`：row4 397<400(plant)、cargo 398、ARMS 399；row2 197/198/199<200。Grabbing 切换 flag → `Projectile(2)=250`，纸靶 `253`>arms 252。`04b` 放大图靶纸盖住鞋/手；`03b` ARMS 在大臂/手压在 Cabbage 上；`04b` 1280 的 CONE cargo 被 ARMS 环抱。 | `R49 PASS R52 Bungee aux ... c0: ... armsAbs=399 ... targetAbs=453 carrierZ=397 cargoZ=398 plantZ=400; c1: ... armsAbs=199 ... targetAbs=253 carrierZ=197 cargoZ=198 plantZ=200`；`R49 PASS R50/R52 Bungee-held plant ... initialRow=4 initZ=397 grabZ=250 targetAbs=253 targetRule=253 ...`。 |
| **W5R2-MECH-01 roof row4 X-only** | **PASS**。本轮布局唯一 row4 槽 `(2,4)@940,406`：Y 精确等于 roof 修正基准 406（旧409/第二 row4 槽消失），X 用第一抽（与源 `CutScene.cpp:172-180` 一致）；无普通 (0,0)，8 普通槽 + Bungee 固定 (950,50) row0。 | 日志 `slots=[(4,2)@1056,250;(2,3)@951,318;(2,1)@944,151;(2,0)@942,65;(0,3)@834,304;(1,1)@892,165;(2,4)@940,406;(0,1)@827,141;(0,0)@950,50] row4=[c2 baseY406 @940,406] cand20=1 total=19 ok=True`；`LEVEL street preview layout ... candidates=18/19 candidateCounts=[0:12,2:5,20:1]`。 |
| **W5-DATA2-F1 preview Bungee 两次丢弃 jitter RNG** | **PASS**。R54 在 Bungee 固定 (950,50) 前按源 `else` 分支补 Y/X 共两次 `Rand(15)`（结果丢弃）；叠加 row4 X-only 后 post-preview hash `F5348FD0556E3620`（旧 `F53490D0556E37D3` 不再相等），clone 下一抽 `NextRange(425,701)=591`，实战 `SkySunCountdown=590 @BattleTick=1`。 | 日志 `R54 preview RNG parity ... post hash=F5348FD0556E3620 nextSky=591`；`R54 sky-sun countdown ... observed=590 | SkySunCountdown=590 expectedNextSky=591 BattleTick=1`；`LEVEL sky sun init n=0 countdown=591 seed=20261213`。两窗同。 |

## 3. 新 FAIL（本轮，R54 引入）

### VIS3-01【新 FAIL / G6 层序，中高】Bungee 在 Diving/AtBottom 阶段本体低于本行 GroundShadowRowLayer，其随高度影子将画在本体脚腿之上

- **原始层序/用户规则**：PvZ 中僵尸影是独立 `RENDER_ITEM_ZOMBIE_SHADOW`（`Board.cpp:6423-6430` 调 `Zombie::DrawShadow`），始终在 Bungee 本体之下/先画；本项目更早由用户明确要求“僵尸影子在墓碑之上、在 actors/plants 之下”，并据此把行影层设在 plant 槽（`src/Presentation/Combat/GroundShadowLayer.cs:71-85` 注释、`:108-124` `GroundShadowRowLayer.ZIndex = RowBandZ.Plant(row)`，`:120`）。
- **R54 的改动**：`src/Actors/ActorRenderOrderRules.cs:69-86` 的 `BattleZIndex` 对 Bungee 在 `BungeeProjectileLayer=false` 时返回 `RowBandZ.Grave(row)=row*100−3`（`src/Core/RowBandZ.cs:25-30,53-63`：GraveOffset=−3、PlantSlot=0）。该 flag 只在 `StealTarget` 里置 true（`src/Actors/BungeeComponent.cs:291-296`），而 `StealTarget` 是 AtBottom 300 tick 计时器到 0 才调（同文件 `:214-221`）；所以 **Diving / DivingScreaming / 整个 AtBottom(300t)** 期间 root z=row*100−3。
- **影子仍在画**：`ShowsGroundShadow`（`src/Actors/ActorInstance.cs:531-539`）只排除 GraveRising/InPool/Hide/DropImmune 等，Diving/AtBottom 不排除；`BuildGroundShadowItems` 对 Z_21 有 ground shadow，`BungeeShadowScale(0)=1.5`（`src/Level/ActorSceneBridge.cs:246-253` 附近），Y 参数 `state.Y+92`。
- **同一父节点、z 可直接比**：Actor.Spawn 的 parent 是 `_entityLayer`（`src/Level/ActorSceneBridge.cs:343-357`，`:356`）；GroundShadowRowLayer 的 `RowLayerParent=_entityLayer`（同文件 `:225-243`）。因此同父 ZIndex：**影子行层 = row*100（plant 槽）> Bungee root = row*100−3**，影子后画、压在本体上。R54 之前 Bungee root=row*100+10（ZombieBody），影子确在本体下；这是本轮 R54 才引入的回归。
- **重叠加算**：AtBottom alt=0 时影 `scale=1.5`，参数 Y=`state.Y+92`、以 (itemX+43, itemY+18) 为中心 ⇒ 椭圆纵向约 `state.Y+83 .. state.Y+137`。本轮 `03b` 实窗图（`state.Y` 按 `GetZombiePosYBasedOnRow(40,2,Roof)=300`，alt=144 时脚底约屏 y≈250）反推 alt=0 脚底≈394=`state.Y+94` ⇒ 椭圆上缘 `state.Y+83` 高过脚底约 **11px**，会在 300 tick 的 AtBottom 里压过 Bungee 的鞋/腿下缘（Diving 末段 alt 约 <10px 也短暂如此）。`04b`（阈值 alt<150）时影子还在脚底之下，故该图看似正常、不能排除它——须在 **AtBottom** 才看得到。
- **本轮日志里的 z 数值（800/1280 逐字同）**：`R54 ... carriers=[row4 ... X680 ...; row2 ... X680 ...]` 下 `carrierZ=397 cargoZ=398 armsAbs=399 plantZ=400`、`carrierZ=197 ... plantZ=200`；`R50/R52 Bungee-held ... initZ=397 grabZ=250 ...`。397/197 正是 R54 新设的 Bungee 初层，和同行的 GroundShadowRowLayer（=RowBandZ.Plant(row)=400/200）相比低 3。`GroundShadowLayer.cs:120` 是常量行影层 Z=`RowBandZ.Plant(row)`，与日志 `plantZ` 同值。
- **影响**：5-1 每个无 cargo 的自然俯冲 Bungee（含强制 intro@5,9、天空落点）在 AtBottom 的 300t 停留中把自身随高度影子叠在自己脚腿上；违背 G6“层/阴影位置原版”及本项目“影子在 actor/plant 之下”的明确用户要求。**打回修复**：让 Bungee 在 root=Grave 阶段仍画在本行 shadow layer 之后（或把 grave 级 actor 的 shadow 单独放在更低槽），同时保留 target=53 / Grabbing 后 Projectile 50/51/52。修后请加 AtBottom 实窗 A/B（有/无影子层）确认。
- **判定诚实边界**：本项由同父 z 数值（`BattleZIndex` 代码 + `GroundShadowLayer.cs:120` 常量 + 本轮日志 root 397/197 与 plant 400/200）+ 源/用户层序规则判定；独立 scratch 探针里已写好 AtBottom `shadowon/shadowoff` 的 A/B 截图逻辑但按 lead 14:10 叫停**未执行**，所以没有新的 A/B 像素截图。若 lead 要像素级实证，只需跑该探针的 AtBottom 段（`work\w5-review3-visual-r141\scratchproj\src\Dev\IndR141Review3VisualProbe.cs`，见 §6）。

## 4. 其它本轮确认（非新 FAIL，供参照）

- 5-1 Battle 25 盆、无 RoofCleaner 0 mower、Cabbage 命中 Z_07 hp 270→230 / shield 1100（绕盾）、Bungee waves [5,9]、sky 2 carriers/2 drops、award FLOWER_POT / savedLevel42 / hasFlowerPot=True 双窗同（`R49 VALUES`）。
- 03b held Cabbage：alt=144，cab Sprite delta −144，动态 shadow delta −144，cabZ=251=carrier(250)+1（<ARMS 252<target 253），`OnBungeeState=2`，`NotOnGround=True`；两窗同值；之后 57t 清理释放/杀植物、无残留（`HELD ...` 日志）。
- `R54` 后 `04b` 放大图（800/1280）：纸靶确实盖住 Bungee 鞋/手（不再是鞋压纸靶）；1280 画面 cargo 外圈 ARMS 手可见；`03b` 放大图：Bungee 手/ARMS 位于 Cabbage 之上。
- 800 与 1280 的 preview 布局/哈希/层号/影子位置逐字段相同（仅 visible 尺寸 800x600 vs 1066x600、window 800x600 vs 1280x720）。宽屏未见新错位/拉伸。

## 5. 范围与未做

- 本席仅 W5-M1 5-1 的视觉/坐标/宽屏；未重跑 Core/validate/golden/旧 40 关全真窗（lead 的 runner 800 里的 build 已 exit0）。未验 5-2..5-10、5-5 BungeeBlitz、Umbrella/HitOuchy。
- 未做音频听感、未重跑第一/第二轮全项（只核 R54 4 项）。
- 独立 scratch 探针（`IndR141Review3VisualProbe.cs`）已写、**未执行**（lead 叫停，见 §1.5）。其设计包含：chooser_ui 实景截图、row4/RNG 独立读取、held 轨迹、自然俯冲 8 档 shadow X/scale、AtBottom root vs shadow layer z + `shadowon/shadowoff` A/B、sky drop。它不构成任何 PASS 证据。

## 6. 证据索引 / 复现

- 本轮两条日志：`D:\all\项目\DSH工作区\runs\w5rev3vis_800\run.log`、`...\runs\w5rev3vis_1280\run.log`（各 61 PASS / 0 FAIL；`R49 DIGEST battle=9C054AD5209480E2`）。
- 本轮截图：同目录 `w5rev3vis_{800,1280}_01_intro.png`、`..._02_battle_25_pots.png`、`..._03a_cabbage_flight.png`、`..._03b_bungee_holding_plant.png`、`..._04_bungee_sky_drop.png`、`..._04b_bungee_descending.png`、`..._05_flower_pot_seed_packet.png`、`..._06_award_flower_pot.png`、`..._07_roof_cleaner_idle.png`、`..._08_roof_cleaner_triggered.png`。
- 放大裁图：`work\w5-review3-visual-r141\c_800_04b_leftbungee.png`、`c_1280_04b_leftbungee.png`、`c_800_04b_righttop.png`、`c_1280_04b_righttop.png`、`c_800_03b_left.png`、`c_1280_03b_left.png`。
- 外部 scratch（当前 HEAD 副本，未改仓库）：`work\w5-review3-visual-r141\scratchproj\`；新增仅 `src\Dev\IndR141Review3VisualProbe.cs`/`.tscn`（未执行）。
- 关键源码行：`src\Actors\ActorRenderOrderRules.cs:69-86`；`src\Core\RowBandZ.cs:25-30,41,53-70`；`src\Presentation\Combat\GroundShadowLayer.cs:71-85,108-124`；`src\Level\ActorSceneBridge.cs:225-253,343-357`；`src\Actors\ActorInstance.cs:531-539`；`src\Actors\BungeeComponent.cs:214-221,291-296`；`src\Presentation\Actors\PlantZombieActors.cs:2728-2744`；`src\Data\GameData\actors.json:13386-13395`（Z_21 shadow）。
- 源行：`work\pvz_research\_src\PvZ-Portable\src\Lawn\Board.cpp:6423-6430`（ZOMBIE_SHADOW 独立 render item）；`Lawn\Zombie.cpp:5902-5905,6148-6159,9383+`（DrawPos/DrawShadow）；`Lawn\CutScene.cpp:153-180`（roof/row4 jitter）。
- 本报告是仓库内唯一新增文件；`git status --porcelain` 仅显示 `?? docs/INDEPENDENT_W5_M1_REVIEW3_VISUAL_R141.md`。
