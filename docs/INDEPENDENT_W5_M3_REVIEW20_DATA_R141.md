# W5-M3 第二十轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m3-review20-data`（只读数据 / 交互 / 预览席，未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review20`。
> 项目 `D:/all/项目/PVZGodotZP`；审定 HEAD=`1a18250`（R123，`fix(w5-m3): round-123 — Ladder zombie hand/lower render over shield; real-window draw order+RGBA pin`）。开工 `git status --short` 为空；本席未改 production/test/data、未 commit，仓内只新增本文件。
> 范围：只验 **5-3 / 5-2 / 5-1 边界 / R121-R123 近期改动**，首通。W5 finished-adventure replay（`WORLD5_SCOPE.md` §8 第11条）与磁力×Z22 Ladder（§8 第12条）按 SCOPE defer，**不阻断 M3、不计 PASS/FAIL、未声称已修**；未重扫 4-1 之前或第四大关旧全量。
> 证据根=`D:/all/项目/DSH工作区`（下文相对路径默认此根）；本轮 scratch=`work/w5-m3-review20-data-r141`；原版源码=`work/pvz_research/_src/PvZ-Portable/src`（下称「源」）。
> 已读：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` §0–§2、§7–§8（含 §8 第11/12条）；`docs/W5_M3_R123.md`、`docs/INDEPENDENT_W5_M3_REVIEW19_DATA_R141.md` 全文；R121/R122 文档及前轮数据报告相关段；源 `Lawn/Zombie.cpp` 的 `AttachShield` 8818-8844、`DetachShield` 8846-8887、`DropShield` 7546-7605、梯子搭完 `DetachShield` 4088-4100 调用点、死亡 `DropShield(0U)` 8625；项目 `PlantZombieActors.cs`、`ActorSprite.cs`、`ReanimPlayer.cs` 的 shield-group 设置与绘制循环、`actors.json` Z_22、`W5_M3_R105W5M3Probe.cs` R123 检查、Zombie_ladder 生成的 reanim JSON。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第二十轮 数据 / 交互 / 预览席（审定 HEAD `1a18250`，首通范围）：确认 1 个新的产品级 FAIL（`W5-M3-R20-DATA-01`），两条触发路径同根因，新 FAIL = 1。**

- **新 FAIL：R123 的 over-shield 分组只覆盖了「仍持梯」阶段，破盾/放梯后没有按源 `DetachShield` 恢复 `RENDER_GROUP_NORMAL`。** 真实 5-3 中，盾伤清空后与自然把梯子搭到 WALL_NUT 后，Z22 的 `Zombie_outerarm_hand` / `Zombie_outerarm_lower` 仍为 `OVER_SHIELD(2)`（源应为 `BASE/NORMAL(0)`），并且真实同帧 RGBA 分别差 69/105 与 67/98 像素（800/1280，全为不透明像素着色差异、`alphaChanged=0`，恢复现场分组后差 0）。这不是只影响内部字段：破盾/放梯后普通手臂仍压在 `Zombie_ladder_outerarm_upper` / `Zombie_ladder_innerarm_hand2` 之上，画序与源相反。详见 §1。
- **R123 的原缺陷本身（持梯时 ladder 盾压住手/下臂）在 preview 与 battle 都修对了**：fresh 5-3 seed `2026122001` 的 Z_22 预览与真实 `anim_ladderwalk` 战兵均 `ladder=SHIELD(1), hand/lower=OVER_SHIELD(2), upper/innerHand2/body=BASE(0)`；预览 inline 顺序 `upper15 < innerHand2 16 < shield17 < hand18 < lower19`；战场持梯像素 pin `changed=301`（800）/`423`（1280），与作者探测数字逐项一致，恢复现场分组/外观后 `changed=0`。问题只在生命周期后段（§2）。
- **R121/R122 未见回归**：fresh 官方 R93 5-2/选卡 **142/0 ×2**（独占重跑）、R49 5-1 **144/0 ×2**，两窗 digest 均 `9C054AD5209480E2` len1068 未变；本席把上轮独立数据探针在 HEAD 新鲜重跑 **26/0**（5-1 仅 SUN 警告直确认、5-3 ROOF/SUN/全队列真引擎键、源式换行/几何、预览子树 z fresh seeds 均通过）。R105 5-3 官方 **116/0 ×2**；Core **1999/0/0**；validate-data exit0 levels50 crossIssues0；capability current；两静态门禁 PASS；dataaudit 20/0（§3–§4）。
- **透明记录**：本席独立探针首跑 `w5r20d_800` 为 36 pass / **3** fail，其中第三条是本席自己把「preview `anim_idle` 清 over 组必须改像素」写成断言；该姿势两组像素恰为 0 差异，但组值/顺序均正确，已改记为 OBS 并重跑 800b/1280，均 **36/2**（剩余两项即同一个产品根因）。另首跑官方 m2_1280 与本席另一真窗并行时 2 条 hover tooltip 失败，独占重跑 142/0，非产品回归（§4）。

## 1. 新 FAIL — W5-M3-R20-DATA-01：Z22 破盾/搭梯后 outerarm hand/lower 未从 OVER_SHIELD 恢复 NORMAL

### 1.1 原版应然（直接源证据）

- `源/Zombie.cpp:8818-8844` `AttachShield`：`SHIELDTYPE_LADDER` 分支执行 `ReanimShowPrefix("Zombie_outerarm", RENDER_GROUP_OVER_SHIELD)`（8833-8834），再把 `Zombie_ladder_1` 放入 `RENDER_GROUP_SHIELD`（8835, 8843）。即持梯时只有以 `Zombie_outerarm` 开头的轨道抬到 over-shield。
- `源/Zombie.cpp:8846-8887` `DetachShield`：`SHIELDTYPE_LADDER` 分支在 8859-8868 **无条件** `ReanimShowPrefix("Zombie_outerarm", RENDER_GROUP_NORMAL)`（`#ifdef PVZP_DO_FIX_BUGS` 内外都是 NORMAL），然后才按吃/走切动画；最后 `mShieldType=NONE; mShieldHealth=0`。
- 两个首通可达入口都会走 `DetachShield`：① 护盾耗尽 `DropShield`（源:7592-7594；末尾 7604 清类型）；② 自然搭梯完成 `AddALadder` 同 tick `DetachShield()`（源:4096-4100）。
- 本席直接解析 `assets_local/generated/startup_slice/reanim/json/Zombie_ladder.json` 的 28 条 track：以 `Zombie_outerarm` 开头的只有 `Zombie_outerarm_hand`、`Zombie_outerarm_lower`；`Zombie_ladder_outerarm_upper`、`Zombie_ladder_innerarm_hand2` 是不同前缀，留在 BASE。因此**持梯分组数据本身正确**；错的是摘盾时未还原。

### 1.2 项目实现为何只对了一半

- R123 在 `src/Data/GameData/actors.json:13990-13993` 给 Z_22 `armorAppearance.shield` 加了静态 `overShieldGroupTracks:[hand,lower]`；`R105W5M3Probe.cs:408,479-483` 已验证持梯行为。
- 生产代码在 `src/Presentation/Actors/PlantZombieActors.cs:1685-1692` 的 `OnBound` 只调用一次 `Sprite.ConfigureShieldGroups(shieldData.ShieldGroupTracks, shieldData.OverShieldGroupTracks)`；全 `src` 搜索 `ConfigureShieldGroups|OverShieldGroupTracks|SetShieldGroupTracks`，除该处外只有 `ActorSprite.cs:509-510` 透传、`ReanimPlayer.cs:890-920` 持久赋值（以及 Almanac 独立调用），**没有任何 DetachShield 对应路径把 `_overShieldTracks` 清回 NORMAL**。`TrackRenderGroup`（`ReanimPlayer.cs:858-866`）始终从这两张静态表判组；`_Draw` 与层绘制按 `BASE→SHIELD→OVER_SHIELD` 的组序（`ReanimPlayer.cs:1680-1691` / 1075-1141），所以组不还原就持续改变画序。
- R123 的真窗检查在 `src/Dev/R105W5M3Probe.cs:490-494`：破盾后只断言 `visLadder=false, visHand=true, visLower=true`；死亡只断言 hand/lower/ladder 都不再可见；**没有断言 `TrackRenderGroup(hand/lower)==BASE`**。`R105` 里 411/413/418 的 `SetShieldGroupTracks` 只是临时清/还原做像素 pin 的探针动作，不是产品摘盾路径。因此作者 116/0 与该 FAIL 不矛盾：可见性对了，分组没对。
- 影响范围不是 deferred：磁力×Z22 与 finished replay 是另两条债务；本 FAIL 发生在 **5-3 首通**，用玉米粒/黄油打掉梯盾或在 WALL_NUT 等目标上自然搭梯即可触发，也是每个带 Z22 的常规战局都会遇到的持梯前/后状态切换。**需在 production 的摘盾/进入新阶段时按源恢复 hand/lower 到 NORMAL（或让分组依赖实际持盾态），再重跑三席；本席只读，未改、未声称已修。**

### 1.3 真实窗复现与实际数据（独立 scratch，HEAD 源）

探针 `work/w5-m3-review20-data-r141/scratchproj/src/Dev/W5Review20DataProbe.cs`（仅 scratch 新增，未进主仓），入口 `work/w5-m3-review20-data-r141/run-scratch.ps1`。5-3 profile Level43/maxSeedIndex34，fresh seed **2026122001**；真实 800×600 / 1280×720 Wide（视觉 viewport 1066×600）；`--mute`；`Engine.TimeScale=0` 后显式 `Step`。

| 生命周期/复现 | 800×600 实测 | 1280×720 Wide 实测 | 源应然 |
| --- | --- | --- | --- |
| 初始预览（`anim_idle`, `LadderCarrying=true`, Shield500） | `Z_01×6,Z_02×3,Z_22×1`；组 `1/2/2/0`，upper/innerHand2/body=`0`；四条持梯相关轨均 visible | 数值同左 | 持梯组对 |
| 真实战兵刚落（`anim_ladderwalk`, shield500） | 组 `1/2/2/0`；shield/hand/lower/upper visible；清 over 组临时对比 `changed=301,bbox=(358,116)..(398,138),alpha=0`，恢复 `changed=0` | `changed=423,bbox=(589,139)..(640,166),alpha=0`，恢复0 | 持梯组对（R123 原缺陷已修） |
| **A. 盾伤500 打空**（`IActorCombatBridge.ApplyDamageToActor(...,500,Normal)`；未死） | `ShieldHealth=0/Type=0/carry=false/anim_walk`；`ladder=1, hand=2, lower=2, upper=0, innerHand2=0, body=0`；vis `ladder=false, hand=true, lower=true, upper=true, innerHand2=false`。**应 hand/lower=0 实为2** | 组/可见性同左 | hand/lower→NORMAL(0)，ladder 轨隐藏 |
| **B. 自然走至 WALL_NUT(2,1) 搭完梯**（真实种 WALL_NUT + Spawn Z22 row1，Step 至 `HasLadderAt(2,1)`） | `placedAt=271`，`hasLadder=true,useCol=2,climb=true`，`ShieldHealth=0/Type=0/carry=false/anim_walk`；组仍 `ladder=1, hand=2, lower=2, upper=0`，vis `ladder=false, hand/lower/upper=true,innerHand2=false`。**应 hand/lower=0 实为2** | 数值同左 | 同上：DetachShield→NORMAL(0) |

**同帧不透明像素证据**（真实 godot 窗口 `GetViewport().GetTexture().GetImage()` 全帧对比；actual=当前产品 live 组，noOver=仅在运行期把 over 表清空以等价源 `ReanimShowPrefix(...,NORMAL)` 的应然画面，随后恢复并比对 restored）：

| 时刻 | 证据日志 | 800×600 | 1280×720 Wide |
| --- | --- | --- | --- |
| A 破盾后 `anim_walk` | 两日志 `R20D DIFF R20D_53_after_break_walk` / `R20D LIFETIME break` | actual−noOver **changed=69**，bbox `(390,116)..(402,122)`，`alphaChanged=0`；actual−restored=0 | **changed=105**，bbox `(628,139)..(642,147)`，`alphaChanged=0`；restored=0 |
| B 自然搭梯后 `anim_walk` | 两日志 `R20D DIFF R20D_53_after_place_walk` / `R20D LIFETIME placed` | **changed=67**，bbox `(301,223)..(312,229)`，`alphaChanged=0`；restored=0 | **changed=98**，bbox `(521,268)..(535,275)`，`alphaChanged=0`；restored=0 |

- 图像保存于 `work/w5-m3-review20-data-r141/runs/w5r20d_800b/` 与 `runs/w5r20d_1280/`：`*_R20D_53_after_break_walk_{actual,noOver,restored}.png`、`*_R20D_53_after_place_walk_{actual,noOver,restored}.png`、`*_R20D_53_battle_carry_{actual,noOver,restored}.png`。800 差异像素抽查（actual vs 源应然 noOver，均 alpha255）：破盾 `(392,116) RGBA(120,20,20,255) vs (162,30,30,255)`；搭梯 `(302,223) (107,19,19,255) vs (182,40,40,255)`——是真实手臂前景/后景颜色，不是抗锯齿透明边缘或探针帧抖动（restored 与 actual 全等，alphaChanged=0）。
- 日志精确行（工具 1-based 文本行）：`work/w5-m3-review20-data-r141/runs/w5r20d_800b/run.log:242-243,248,263-264,268`；`runs/w5r20d_1280/run.log:242-243,248,263-264,268`。两条 `R20D FAIL` 分别对应同一根因的两个可达触发路径（A/B），**计 1 个产品 FAIL，不是 2 个**。

## 2. R123 重点复验 — 持梯修复 PASS，生命周期 FAIL 如上

- **数据/源展开**：`overShieldGroupTracks` 仅 `[Zombie_outerarm_hand,Zombie_outerarm_lower]`；对生成 JSON 独立枚举前缀匹配仅此两条，没有把 `ladder_outerarm_upper` 误抬成组2，也没有漏其它 `Zombie_outerarm*`。`shieldGroupTracks=[Zombie_ladder_1]`。
- **预览**：fresh 5-3 seed `2026122001` 真实 intro 预览含 1 只 `Z_22`；sync 后 live Body `ladder=SHIELD1, hand/lower=OVER2, upper/innerHand2/body=BASE0`；持梯盾/手/下臂/上臂都 visible。临时开启 shield additive 使 ordered layers 物化，`AdditiveLayerTrackOrder` 实测位数 `upper=15, innerHand2=16, ladder=17, hand=18, lower=19`（即 `upper/innerHand2` 先于 ladder 盾，hand/lower 最后）；恢复原 appearance 后色调/加色/offset 均原值。800/1280 同数值。
- **战场持梯**：真实 `SpawnZombieAtForTest("Z_22",330,row0)`，`anim_ladderwalk`、shield500、carry=true，组值同上，四轨 visible；全帧像素 pin 与作者 R123 独立吻合：800 301/bbox `358,116..398,138`、1280 423/bbox `589,139..640,166`，alphaChanged0，恢复0。
- **破盾/死亡隐藏原契约**：A 破盾后 ladder 盾轨 hidden、hand/lower 仍 visible（`visLadder=false visHand=true visLower=true`）；死亡后实际 node 仍在/ sprite visible=true 但 `hand=false lower=false ladder=false`（`upper` 是否 true 无关），无手/下臂残留在尸体。B 搭梯后 ladder 轨也 hidden。**这些可见性检查均通过；但分组复位缺失导致 A/B 的可见像素错序（§1）。**
- **官方 fresh R105**：800/1280 各 **116/0**；`R123` 五行作者断言在 `runs/w5r20data_r141_m3_800/run.log:96,479,483,529,532`（1280 同），只证明持梯/可见性/像素 pin，不覆盖摘盾后 `TrackRenderGroup`。

## 3. 5-3 数据 / route 与 R121/R122 回归

- **5-3 独立数据/route 检查（R20D）**：`schema=3, cap=true, index43, area5, sub3, roof rows5`；5-x 中 `LevelSceneRoute.IsImplemented` 仅 `5-1,5-2,5-3`，5-4/5-10 未实现；chooser first-run pool **35**（含 `KERNEL_PULT`、不含 `COFFEE_BEAN`）、required6/cap10、reward 仅 `COFFEE_BEAN`、预置花盆格 **15**（3列×5行）。
- **5-3 fresh 交互到真实 Battle**：seed `2026122001`，profile Level43/maxSeedIndex34，6张 `[SUNFLOWER,WALL_NUT,KERNEL_PULT,FLOWER_POT,TALL_NUT,PUMPKIN]` 真 pointer 选取→确认→Battle；实测 `WaveCount=20, RoofFlowerPotsPlaced=15, BattleCards=6, music=grazetheroof`；无异常。完整 Butter/Ladder 源机制回归由新鲜官方 R105 **116/0 ×2** 覆盖（含 kernel/butter 真投掷、Rand4、400t、Ladder 放置/爬/植物死清梯等既有项；未重复列全）。
- **R121/R122 回归（fresh 官方）**：R93 5-2/选卡 800 **142/0**、独占 1280 **142/0**；日志 800 `:188/:199/:3318` 仍 `WARNING_LAYOUT rect=(193,146,413x308) yes=(224,374,163x46) no=(400,374,163x46)`，SUN lines3 maxLineWidth307、ROOF lines2 maxLineWidth284；EN 中文/键盘/pointer/音频等旧项均全过。R49 5-1 800/1280 **144/0**；两窗 `R49 DIGEST battle=9C054AD5209480E2 len=1068`（`:258/:537/:2414`）一致。
- **上轮独立 data 探针新鲜重跑（仅 800，HEAD）**：`W5Review19DataProbe`（原断言不改）**26/0**（`runs/w5r20d_r19reg_800/run.log:3700`）：5-1 只 SUN 警告直接确认25盆10波；5-3 ROOF-only/SUN-only/SUN→ROOF真引擎键；源 `WriteWordWrapped` 复刻逐行/块高/geometry；5-2/5-1/5-3 fresh seeds 预览整棵可见子树 z（Bungee≤6 < ordinary≥7；5-3无Bungee有真LADDER）。未扩跑 1280 的 scratch，但 fresh 官方 R93/R49 两窗已绿。

## 4. 本轮 fresh 实跑与证据（本席自跑，不引用作者数字）

入口：`work/w5-m3-review20-data-r141/run-official.ps1` → 官方 `work/r142-chooser-rerun.ps1`（M3/M1）与 `work/r142-chooser-rerun-r13data.ps1`（M2，前轮同款副本，不改断言）；`work/w5-m3-review20-data-r141/run-scratch.ps1` 跑 scratch；`run-validate.ps1` 跑隔离 validate/audit/capability。全部 `--mute`。**官方 runner 的日志输出根是 `D:/all/项目/DSH工作区/runs/`，不在 scratch 下。**

| 检查 | 结果 | 证据（相对 `D:/all/项目/DSH工作区`） / 大小 / SHA256 |
| --- | --- | --- |
| R105W5M3Probe 5-3 800×600 | exit0；**116/0**；`runs/w5r20data_r141_m3_800/run.log:725` | 134825 B；`5D7217B0C3ADA1888CF6E5D6EB302D48436121620B77FD18C4A762C1A9455631` |
| R105W5M3Probe 5-3 1280×720-Wide | exit0；**116/0**；`runs/w5r20data_r141_m3_1280/run.log:725` | 134348 B；`EDE84425E9617381670C81771EADA583787C08E487DF81A00740988C3822359B` |
| R93W5M2Probe 5-2/选卡 800×600 | exit0；**142/0**；`runs/w5r20data_r141_m2_800/run.log:3318` | 637442 B；`E895324E79803A1D9DBBF5EB1372B7836E993B66CA221756D28F7990C9B6BEB4` |
| R93W5M2Probe 5-2/选卡 1280×720-Wide（独占重跑） | exit0；**142/0**；`runs/w5r20data_r141_m2_1280b/run.log:3326` | 638246 B；`113BB401BDA5187BED99B464B4E81733D7382A8C7BF3D1BC05A78632DFEB08F7` |
| R49W5M1Probe 5-1 800×600 | exit0；**144/0**；digest `9C054AD5209480E2` len1068；`runs/w5r20data_r141_m1_800/run.log:258,537,2414` | 430049 B；`21DE427298F4C975490E623F556F4D784F64A52F1B79AD57D421DA04766FD1E4` |
| R49W5M1Probe 5-1 1280×720-Wide | exit0；**144/0**；同 digest；`runs/w5r20data_r141_m1_1280/run.log:258,537,2414` | 430062 B；`7209CC124501E63EDF67D01FEAF7045B770200407A4494D105EBAA26F96C3A12` |
| 本席 `W5Review20DataProbe` 800×600 | exit1（因2个产品FAIL）；**36 pass / 2 fail**；`work/w5-m3-review20-data-r141/runs/w5r20d_800b/run.log:271` | 61843 B；`E593123BAA49BAB6EE2449A7338E3C40C97D974527B969F3D7CF36883C88EEAA` |
| 本席 `W5Review20DataProbe` 1280×720-Wide | exit1（因2个产品FAIL）；**36 pass / 2 fail**；`work/w5-m3-review20-data-r141/runs/w5r20d_1280/run.log:271` | 61869 B；`036842FA3CBE15A1CDF08D6D7CF71D46ED03371A12CFC383DB97C33DC9FF795E` |
| 上轮独立 `W5Review19DataProbe` 800（R121/R122 回归） | exit0；**26/0**；`work/w5-m3-review20-data-r141/runs/w5r20d_r19reg_800/run.log:3700` | 890806 B；`708EA8603929D55724F8B109B9BE77B290A5EADE6F0C01B305B1FCA76C45A3E2` |
| Core 全量（build 后 `--no-build`） | exit0；**1999通过 / 0失败 / 0跳过**；`work/w5-m3-review20-data-r141/core-full-tests.out` | 334 B；`6EF1BEA5426CCD872470BD14A50596A8F1203CE9965522BA890F332CF2505A46` |
| 隔离 `--headless --validate-data`（APPDATA/LOCALAPPDATA/TEMP 隔离，PVZ_STARTUP_ASSET_ROOT=startup_slice） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=11 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0`；`work/w5-m3-review20-data-r141/validate-data.log:25` | 13241 B；`9D6013109F1F66241EF6F28C353E326F4252A7FBD19F28A5B63BC189AE9F71C2` |
| 独立 5-3 数据重算（沿用 review18 同一脚本、不改断言） | exit0；**good=20 bad=0**；`work/w5-m3-review20-data-r141/dataaudit.out` | 1158 B；`D9ED53445A2773BF4D568DA005A48ED3E4D2E9FE19D5EBAC4BC5E5B6728BC15A` |
| capability `--check` | exit0；report is current；`work/w5-m3-review20-data-r141/capability-check.out` | 70 B；`C38B88BC34FD2084D876A82CF9EC8EE6F69952106C08BBA9A4FAB8CAB36DF7DB` |
| CoordinateGate / LevelIdGate / `git diff --check HEAD` | PASS（205 files）/ PASS（185 files）/ exit0；`work/w5-m3-review20-data-r141/{coordinategate.out,levelidgate.out,diffcheck.out}` | 110 B `8DBEC905…A42F`；148 B `76579964…D955`；0 B |

**透明记录（均保留原日志，不掩藏）**：
- `work/w5-m3-review20-data-r141/runs/w5r20d_800/run.log` 首跑 **36/3**（SHA256 `B4CD18AF3712ECF658F979B6A16A57A325E07B1374841E9796402AA5458D513E`）。第3条是**本席探针自身期望错**：预览 `anim_idle` 清空 over 组全帧 changed=0（该姿势手/梯像素未重叠）；组值与顺序均对，已改 `OBS` 并重跑 800b/1280 得 36/2。此条不是产品 FAIL。
- `runs/w5r20data_r141_m2_1280/run.log` 首跑 **140/2**（SHA256 `A4133E565DE416E31E959F80C12F82C778A58D301E9EF5302D4119841D3EAC47`）：两条 hover tooltip `rect=(-40.5,417),(121,39) expected=(693,50),(100,27)`，发生时本席并行跑着另一个真实 Godot scratch 窗（非无窗口）。之后**独占**同分辨率/同 runner/同断言重跑 `w5r20data_r141_m2_1280b` **142/0**；同期 800 也 142/0。按并行真窗焦点/指针干扰归类，不记产品回归、不声称产品有问题。后续未再并行真窗；R105/R49 均绿。

## 5. 边界 / 未做

- 未改 production/test/data、未 commit；本席仓内只新增本文件。写后 `git status --short` 只见三份并行 untracked 报告（DATA/MECH/VISUAL），另两份是并行独立席落盘，不是本席改动。scratch 全在仓外 `D:/all/项目/DSH工作区/work/w5-m3-review20-data-r141`；`scratchproj/src` 从 HEAD 源复制，仅额外放入本席的 `W5Review20DataProbe.cs/.tscn` 与上轮自己的 `W5Review19DataProbe.cs/.tscn`。
- 所有 Godot 用 `--mute`，未听感/录波；未做完整自然20波通关/奖励/存档；未重扫4-1之前或第四大关全量；未跑 1-1 selftest/save-golden（作者数字非本席 fresh 证据，不引用为 PASS 依据）。
- deferred（未计 PASS/FAIL、未声称修）：W5 finished-adventure replay（SCOPE §8第11条）、磁力×Z22 Ladder（§8第12条）。新 FAIL 不属于这两项，5-3首通可达，阻断 M3 第二十轮。

## 6. 最终判定

**FAIL — W5-M3 第二十轮 数据 / 交互 / 预览席（审定 HEAD `1a18250`，首通范围）：新 FAIL = 1（`W5-M3-R20-DATA-01`）。** R123 持梯 over-shield 组/顺序/战场像素 pin 与死亡隐藏验证通过；唯一新缺陷是破盾与自然搭梯后 hand/lower 仍停 `OVER_SHIELD(2)` 未按源 `DetachShield` 回 `NORMAL(0)`，双窗真实同帧不透明像素差 69/105、67/98。R121/R122 与其余 fresh 门禁全绿；未将 deferred 或本席并行干扰/探针首跑误报计为产品 FAIL。
