# W5-M3 第二十轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证日期：2026-12-25。验证者：fresh `w5-m3-review20-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review20`（lead 派工：角度=W5-M3 第二十轮视觉/坐标/宽屏）。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD **`1a18250`**（`1a182503f2f04da010c649bcf38c29a80e5d9a00`，R123 = 第19轮唯一 FAIL 修）。开工 `git status --short` 为空；本席未改 production/test/data、未 commit；仓内只新增本文件。仓外证据根=`D:\all\项目\DSH工作区`，本轮 scratch=`work\w5-m3-review20-visual-r141`；原版对照=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 已读/核对：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` 全文，含 §8.11 finished replay deferred、§8.12 磁力×Z22 Ladder defer 到 M4 前且不阻断 M3；`W5_M3_R105..R120.md` 逐轮标题/最终结论/未修项，`W5_M3_R121.md`–`W5_M3_R123.md` 全文；`INDEPENDENT_W5_M3_REVIEW1..19_*` 结论/新 FAIL 主表的全量检索，其中第 19、18、17 轮 VISUAL 全文。另读源 `Zombie.cpp:53-55,8818-8895,5784-5793`、`Reanimator.h:123`、`Reanimator.cpp:307,959-964,1292`；项目 `ReanimPlayer.cs:50-57,850-920,1072-1104,1660-1695`、`PlantZombieActors.cs:1685-1693`、`ActorInstance.cs:1047-1080,1392-1400`、`LadderComponent.cs:182-201`、`actors.json:13984-13994`。
> 范围：只验 **5-3 / 5-2 / 5-1 / R123 近期改动**，**首通**。W5 finished-adventure replay 与磁力×Z22 Ladder 按 SCOPE **deferred**，未修、不计 PASS/FAIL。未重扫 4-1 之前或第四大关旧全量。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第二十轮 视觉 / 坐标 / 宽屏席（审定 HEAD `1a18250`，首通范围）：新视觉 FAIL = 1。**

| ID | 严重度 / 门 | 新 FAIL |
| --- | --- | --- |
| **W5-M3-R20-VIS-01** | 低（G6 层/绘制顺序；5-3 首通可见） | **R123 只把 `overShieldGroupTracks` 静态配在 Z_22 上，卸盾后未复位。** 源 `Zombie::DetachShield` 在 LADDER 分支执行 `ReanimShowPrefix("Zombie_outerarm", RENDER_GROUP_NORMAL)`；项目 `DetachShield` 的对应逻辑（破盾、搭梯完成）只改 logical carrying/shield 字段，`ReanimPlayer` 的组仍是 `Zombie_outerarm_hand/lower=OVER_SHIELD(2)`。因而持梯时的原版遮挡已修，但**破盾吃中 `anim_eat` / 放梯后 `anim_walk`** 里两臂仍永久在后画的 over 组，盖在 `Zombie_ladder_outerarm_upper`(26) 等 base 轨之上，而源应回到 base 按原 track 序(24→25→26→27)绘。真窗 800×600 / 1280×720-Wide 双窗均复现；与源 base 排序的运行期反事实同帧 RGBA 像素差：破盾 **61 / 87 px**，放梯 **69 / 98 px**（全部 `alphaChanged=0`，静态不透明覆盖顺序差）。 |

- **R123 原目标（持梯 hand/lower over shield）经独立复核成立**：真实 5-3 Battle + 街景预览双窗 `ladder=1, hand=2, lower=2, upper=0`，仅这三条非 base；强制物化层顺序 `upper15 < ladder17 < hand18 < lower19`；持梯当前渲染与临时撤 over 的像素差 **301(800) / 423(1280)**、预览 **267 / 390**（与 R19 独立度量一致，`alphaChanged=0`；恢复后逐像素 identical）。
- **R123 的破盾可见/死亡隐藏也成立**：真桥 `ApplyDamageToActor(500,Normal)` 当 tick `shield=0/type0/carry=false/anim_eat cursor0`，ladder 轨 hidden、hand/lower 仍 visible；再 1,000,000 致死 + 6 Step 后 `hand/lower/ladder` 全 false。**但这两项官方断言只查“可见性”，没查 DetachShield 后 `TrackRenderGroup` 复位，因此 116/0 全绿不覆盖本条。**
- **R121/R122 无回归**：fresh R93 5-2 双窗 **142/0 ×2**（EN 413×308@193,146、YES/NO y374；CN ROOF 413×254@193,173；Bungee preview top-row seed2026121700 arms eff6 < ordinary7；前轮 R19 一过性 hover PUFF 142/0 未复现）；R105 5-3 双窗 **116/0 ×2**；R49 5-1 双窗 **144/0 ×2**。build 0 warning / 0 error，Core **1999/0**，CoordinateGate(205)/LevelIdGate(185) PASS，`git diff --check HEAD~1 HEAD` exit0。
- 已目检 fresh 5-3 chooser 800/1280（35 卡池含 KERNEL_PULT、无 COFFEE_BEAN）与 5-3 battle 1280（15 预置花盆、三列屋顶）；未发现新的 5-3 UI 遮挡/坐标问题。

## 1. 本轮 fresh 实跑（本席自跑）

入口：`work\w5-m3-review20-visual-r141\run-official.ps1` → `work\r142-chooser-rerun.ps1`（M3/M1）与 `work\r142-chooser-rerun-r13data.ps1`（M2）；全部 `--mute`。800 首跑内建 Debug solution build。scratch：`run-scratch.ps1` → 仓外 `scratchproj`（从 clean HEAD 的 `src` 镜像；`git ls-files src` 1316 文件逐文件 SHA256 与主仓 0 mismatch；只多本席 `W5Review20VisualProbe.cs/.tscn`），未改主仓源码。

| 检查 | 结果 | 证据（相对 `D:\all\项目\DSH工作区`）/ 大小 / SHA256 |
| --- | --- | --- |
| R105W5M3Probe 5-3 800×600 | exit0；**116 pass / 0 fail**；8 PNG；10.8s | `runs\w5m3r20vis_m3_800\run.log`；134377 B；`A11A0EDB4BC0D2E2A7035331DA0A237D99D818779AA2EBA7F8C300E2EDF0AFB7` |
| R105W5M3Probe 5-3 1280×720-Wide | exit0；**116 / 0**；8 PNG；13.0s | `runs\w5m3r20vis_m3_1280\run.log`；134040 B；`9DF9044074BC3E92D5A190073A68DA9AAB610BE411D4826D0480291668217534` |
| R93W5M2Probe 5-2 / chooser 800×600 | exit0；**142 / 0**；25 PNG；47.0s | `runs\w5m3r20vis_m2_800\run.log`；635490 B；`2E437DD38AA805FEB7B9D45985969C30B2CEB2AA323EF143C593E42E2A756A59` |
| R93W5M2Probe 5-2 / chooser 1280×720-Wide | exit0；**142 / 0**；25 PNG；54.6s | `runs\w5m3r20vis_m2_1280\run.log`；636232 B；`F65DF227DBAF70524E635BD8B28C076DB21B3A04EFB0E0FFB35119E16338739C` |
| R49W5M1Probe 5-1 边界 800×600 | exit0；**144 / 0**；37 PNG；25.8s；digest 同前 | `runs\w5m3r20vis_m1_800\run.log`；428674 B；`FF3DD0C2E1D75A9A84FC256A85510F92453BB4DA15BEDBA4F45719CC5F36249A` |
| R49W5M1Probe 5-1 边界 1280×720-Wide | exit0；**144 / 0**；37 PNG；34.1s；digest 同前 | `runs\w5m3r20vis_m1_1280\run.log`；429015 B；`19338015719A59BE2595C203D6417857FC3E9539EB177D7E91084D3FE6BB02A3` |
| fresh Debug build（800 首跑内） | exit0；**0 warning / 0 error**；12.45s | `runs\w5m3r20vis_m3_800\build.log`；84 B；`FFE74DAF4744071DC288A24B3E0A764DA8F46A2374C9309A67F0A7F244363A86` |
| Core 全量 `dotnet test ... -c Debug --no-build --nologo` | exit0；**1999 passed / 0 failed / 0 skipped**；21s | `work\w5-m3-review20-visual-r141\core-test.log`；334 B；`6EF1BEA5426CCD872470BD14A50596A8F1203CE9965522BA890F332CF2505A46` |
| CoordinateGate / LevelIdGate / `git diff --check HEAD~1 HEAD` | PASS（205 files）/ PASS（185 files）/ exit0 | `work\w5-m3-review20-visual-r141\coord-gate.log`（110 B，`8DBEC905…8A42F`）、`levelid-gate.log`（148 B，`76579964…9D955`） |
| 自写 scratch `W5Review20VisualProbe` 800×600 | exit0；**26 pass / 2 fail**（2 FAIL 是同一 W5-M3-R20-VIS-01 的破盾、放梯两入口，非 PASS 声称）；18 PNG；16.7s | `work\w5-m3-review20-visual-r141\runs\w5r20v_800a\run.log`；182799 B；`C2CE28127C6BE68BA3C6C2D882FFBF8A75179F62B10CF9886E4E92A11270B82B` |
| 自写 scratch `W5Review20VisualProbe` 1280×720-Wide | exit0；**26 / 2**；18 PNG；12.0s | `...\runs\w5r20v_1280a\run.log`；183338 B；`5695D9C20DD99ABA8909E3B8CF38D8FEA9303827AC6CBEFFF9DA81666877032D` |

说明：scratch 的两个 `FAIL` 是本席**期待源正确行为的断言**（DetachShield 后 hand/lower 应 `TrackRenderGroup==0`）实际读到 2；其余 26 条（窗口/几何/数据/持梯over/预览/visible/death 等）PASS。日志尾还各重复打印一次这 2 条 FAIL，`SUMMARY` 只计一次（26/2）。

## 2. R123 原 FAIL（W5-M3-R19-VIS-01）独立复验 — 已修，持梯与预览正确

### 2.1 源与项目静态对账
- 源 `Zombie.cpp:8833-8843` `AttachShield` LADDER 分支：`ReanimShowPrefix("Zombie_outerarm", RENDER_GROUP_OVER_SHIELD)` + `AssignRenderGroupToTrack("Zombie_ladder_1", RENDER_GROUP_SHIELD)`。`Zombie_ladder.json` 外臂轨为 24 `Zombie_outerarm_hand`、25 `Zombie_outerarm_lower`、26 `Zombie_ladder_outerarm_upper`；前缀仅命中 24/25，不含 26（与 R19 源读一致）。源 `RENDER_GROUP_SHIELD=1`、`OVER_SHIELD=3`（`Zombie.cpp:53-55`），项目内部 `RenderGroupBase=0/Shield=1/OverShield=2`（`ReanimPlayer.cs:55-57`）以相同排序表达。
- 项目 `actors.json:13985-13993` Z_22 `armorAppearance.shield` 现为 `shieldGroupTracks=[Zombie_ladder_1]`、`overShieldGroupTracks=[Zombie_outerarm_hand,Zombie_outerarm_lower]`；`PlantZombieActors.cs:1691-1692` 在 `OnBound` 调 `Sprite.ConfigureShieldGroups(shieldData.ShieldGroupTracks, shieldData.OverShieldGroupTracks)`；`ReanimPlayer` 单趟 `_Draw` 按 group 0→1→2 逐 track 绘（`:1680-1687`），材料化子 layer 同序（`:1075-1104`）。`ReanimPlayer.cs:890-920` 的 `SetShieldGroupTracks` 具备动态改组的 API，但生产运行时只在 OnBound 调它（另有 Almanac 路径，不涉本轮）。
- 独立真窗（`R20BattleCarry`，5-3 种子 2026121901，Z22 x330 row0，`SyncVisualFrame` 后）：`clip=anim_ladderwalk cursor0 shield500/3 carryingTrue phaseWalking`；`groups ladder=1 hand=2 lower=2 upper=0`；全部 28 条定义轨里非 base 恰为这三条；四轨 visible=True。force `SetShieldAppearance(... Colors.White ...)` 取得真实 layer 序 `upper=15, ladder=17, hand=18, lower=19`（layerCount20，随后恢复原色彩）。日志 `w5r20v_800a\run.log:223,225`（1280 同号同值）。
- 独立预览（`R20Preview`，5-3 种子 2026121902，真实 `PreviewHandles` Z22）：`IsPreview=True clip=anim_idle`，同组 `1/2/2/0`，四轨 visible；状态 X=834 Y=316 Row=-2、nodeZ=20 未因调组/截图变化。日志 `:375`（两窗同值）。

### 2.2 运行期像素复验（本席自写，与 R19 独立数值相符）
| 场景 | 800×600 当前 over vs 撤 over | 1280×720-Wide 当前 over vs 撤 over | 恢复后 vs 当前 |
| --- | --- | --- | --- |
| Battle 持梯（`R20BattleCarry`） | **301 px**，bbox `(358,116)..(398,138)`，alphaChanged **0** | **423 px**，bbox `(589,139)..(640,166)`，alphaChanged **0** | 两窗 **0** |
| 5-3 chooser 街景（`R20Preview`） | **267 px**，bbox `(481,374)..(522,397)`，alphaChanged **0** | **390 px**，bbox `(897,449)..(947,477)`，alphaChanged **0** | 两窗 **0** |

证据：`w5r20v_800a\run.log:229,379`；`w5r20v_1280a\run.log:229,379`。当前渲染与“仅运行期把 overShield 清空模拟旧数据”的 RGBA 帧差都是非零且 alphaChanged=0（同位置不透明覆盖顺序反转），恢复 data groups 后逐像素 identical；说明 R123 的持梯 over-shield 修复确实把 24/25 提到梯盾 23 之后。裁图 `...\runs\w5r20v_800a\w5r20v_800a_R20BattleCarry_crop_{fixed,disabled}.png`（SHA256 `09A6F97E…`/`18CE24DC…`）目检：fixed 中绿色手/前臂在梯子之上，disabled 被梯斜档遮住。

### 2.3 破盾可见 / 死亡隐藏 — 可见性修复成立
- 真 5-3 seed 2026121602 row3：在预置盆(2,3)种 SUNFLOWER，Z22 x330，真实 `Step` 到 `Attacking+EatingActive+LadderCarrying+Shield500`（reached=227）再 30 tick；`anim_laddereat cursor11.729994`。真桥 `ApplyDamageToActor(...,500,Normal)` 返回后即时：`shield0/type0 carryFalse phaseAttacking clip=anim_eat cursor0`；`visLadder=False visHand=True visLower=True visUpper=True`。两窗同值（800 `:594` / 1280 `:594`）。
- 同场景再真桥 `ApplyDamageToActor(...,1_000_000,Normal)` 后 6 Step：node仍valid、Sprite.Visible=True，但 `IsTrackVisibleNow(Ladder/Hand/Lower)` 全 **False**；没有 over-arm 尸体残留（800 `:604` / 1280 `:604`）。
- **但**同一破盾日志 `:595`（1280同号）`groups hand=2 lower=2 ladder=1 upper=0 ladderVisible=False`；这是下节新 FAIL 的入口。

## 3. 新 FAIL 详证 — W5-M3-R20-VIS-01：DetachShield 后 outerarm 仍留 OVER_SHIELD 组

### 3.1 源应然（本席逐行读源）
- 源 `Lawn\Zombie.cpp:8846-8887` `Zombie::DetachShield()`：LADDER 分支 `:8859-8868` 明确 `ReanimShowPrefix("Zombie_outerarm", RENDER_GROUP_NORMAL)`，然后清 shieldType/health；`Reanimator.h:123` `RENDER_GROUP_NORMAL=0`。该分支只把前缀 `Zombie_outerarm` 的 24/25 两轨放回 base，不改 26（`Zombie_ladder_outerarm_upper` 本留 base）；盾轨 `Zombie_ladder_1` 在脱盾后无可见 cel（实际 `IsTrackVisibleNow=False`）。因此持梯时 hand/lower 必须 over 梯盾，**一旦 DetachShield（破盾或完成搭梯）源就把手臂回到 base，之后按 track 索引 24→25→26→27 绘**。
- 项目破盾路径 `ActorInstance.cs:1051-1079` 只清 `LadderCarrying/LadderPlacing/.../ShieldType=0` 并设置 `anim_eat`/`EatRestartPending`；生产 `LadderComponent.cs:182-200` 的 AddALadder→DetachShield 对应也只清 `LadderCarrying/ShieldHealth/ShieldType` 调 `StartWalkAnim(0)`；两边都没有把 `ReanimPlayer._overShieldTracks` 还原。`ReanimPlayer.SetShieldGroupTracks` 可做到，但只有 `OnBound` 在绑定时传静态 data（`PlantZombieActors.cs:1691-1692`），后续无任何调用；所以 2 组在整个 actor 生命期固定。

### 3.2 双窗真窗复现（`R20BreakDetach` / `R20PlaceDetach`）
| 真实入口 | 800×600 | 1280×720-Wide |
| --- | --- | --- |
| **破盾**：5-3 seed 2026121602 row3，SUNFLOWER+Z22 至 steady ladder eat（reached227, `anim_laddereat cursor11.729994`），真桥 `ApplyDamageToActor(500,Normal)` 后 `anim_eat cursor0` | `shield0 type0 carryFalse visLadderFalse visHand/Lower/UpperTrue`，**组 hand=2 lower=2 ladder=1 upper=0**；`DETACHDIFF currentVsSourceBaseGroups=61 bbox=298,392..310,400 alpha=0` | 同值；**87 px bbox=517,470..533,479 alpha=0**；组仍 hand=2/lower=2 |
| **正常 AddALadder 后**：5-3 seed 2026122003，WALL_NUT 真种(2,0)预置盆，Z22 x330，`Step` 273 次后 `HasLadderAt(2,0)=True`；`carryFalse shield0 clip=anim_walk cursor0.1439256` | **组 hand=2 lower=2 ladder=1 upper=0**；`PLACEDIFF currentVsSourceBaseGroups=69 bbox=301,138..313,144 alpha=0` | 同值；**98 px bbox=521,166..535,173 alpha=0**；组仍 hand=2/lower=2 |

日志行（800/1280同号）：破盾 `:594-599`，放梯 `:816-820`（两窗 `SUMMARY` 在 `:823`）。说明：`currentVsSourceBaseGroups` 的对照是在捕获当前帧后**仅运行期**执行 `SetShieldGroupTracks([Zombie_ladder_1], [])` 再截图——这与源 DetachShield 把 24/25 回 `RENDER_GROUP_NORMAL` 相同；盾轨仍留在不可见 1 组，不影响任何像素。`alphaChanged=0` 证明差是同一位置不透明重排（而非透明/边缘/抗锯齿），与 R123 持梯 pin 同一像素判据。裁图：`...\runs\w5r20v_800a\w5r20v_800a_R20BreakDetach_after_break_crop_{current,source_base}.png`（SHA256 `63C4923A…`/`0769C54D…`）、`...R20PlaceDetach_after_place_crop_{current,source_base}.png`（`391154DE…`/`13A68075…`）；1280 同对亦保留在工作目录。目检可见手臂重叠处色调/轮廓随绘制先后改变（非新贴图/非噪声）。

### 3.3 可达性 / 影响 / 判定
- 两个入口均为 5-3 首通真实路径：`Z_22` 是 allowed、intro@10/19；在(2,0)等 WALL_NUT/TALL_NUT/PUMPKIN 处会自然进入 PLACING→AddALadder→DetachShield；破盾由一段 500 Normal 伤害触发（真桥 API，非改状态），在盾耐久 500 下任何命中皆可。不是 deferred 的磁力触发，也不是旧 W4 全量重扫。
- 影响：**仅 G6 绘制顺序/遮挡**，不改变命中、伤害、X/Y、RNG 或可见性。源在脱盾后 24/25 应回 base，26/27 后画；项目 R123 后 hand/lower 在 base 全部画完后才画，因而 *upper 与手/下臂重叠的像素* 顺序反转。此问题在 R123 之前不存在（当时 hand/lower 一直在 base，脱盾后正确；持梯则错了见 R19）；R123 为修持梯而行静态 over 组，未同步实现 DetachShield 回 normal，所以是**本次修复引入/遗留的回归**，此前 1–19 未记录。按 `FIDELITY_GATES §4` 任一产品 FAIL 即打回；严重度低但不可略过。
- 建议修向（未改码）：在 LADDER 的 DetachShield 对应两路径（ShieldDepleted 分支与 AddALadder 完成分支）里，对真实 `Actor.Sprite.Body` 把 `Zombie_outerarm_hand/lower` 调回 Base（例如调用既有 `SetShieldGroupTracks([Zombie_ladder_1], [])`；保留盾轨/上臂）并在 OnBound 的静态 data 只作初始 carrying 状态；增加真窗 pin：破盾吃中与放梯后 `hand/lower TrackRenderGroup==0`，且与 base 反事实帧差0；持梯 continue 保持 group2 与 301/423 像素 pin。

### 3.4 为什么官方 116/0 仍全绿
官方 fresh R105 双窗（见 §1）`R123` 5 条均 PASS：preview group 行 `:96`、battle group/order `:479`、pixel pin `:483`（800 301 / 1280 423）、shield-depleted visibility `:529`（`visLadder=False visHand=True visLower=True`）、death `:532`（hand/lower false）。其中 `:529` 只断言 `anim_eat/vis`，不查 `TrackRenderGroup(hand/lower)`；`DetachShield` 后 group 没记录，因此全绿与 §3 的 FAIL 不矛盾。官方所有新断言都只覆盖持梯 show 或脱盾后 hide，不覆盖回 Base。

## 4. R121 / R122 回归（fresh 官方，双窗）
- `runs\w5m3r20vis_m2_800\run.log:194,203,913,1912,2254`（1280 `:194,203,920,1920,2262`）均 PASS：EN native warning `(193,146) 413×308` YES/NO y374、block72、bodyCx394.5；EN ROOF 2 行 block48（同框）/CN ROOF 1 行 `(193,173) 413×254`、block20；Bungee preview seed20261277 root5/arms rel+1/eff6<minOrd8，seed2026121700 top-row ordinary z7，arms eff6<7、cord eff4+shadow tree order、hit/tooltip unchanged。R93 双窗 **142/0**（`...:3318/3326`），上一轮记录的一次性 R93 1280 hover PUFF 失败未复现。
- `runs\w5m3r20vis_m3_800\run.log:96,479,483,529,532`（1280 同号同值）R123 五条全部 PASS；`R49` 双窗 **144/0** 与 `R49 DIGEST battle=9C054AD5209480E2 len=1068` 未变。fresh `R49` VALUES 双窗 `potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`。
- 5-3 UI 实图已目检（非仅读断言）：`runs\w5m3r20vis_m3_800\w5m3r20vis_m3_800_01_53_chooser35_kernel.png`、`..._m3_1280\..._01_53_chooser35_kernel.png`、`..._m3_1280\..._02_53_battle15pots.png`：35 卡池（含 KERNEL_PULT 100、无 COFFEE_BEAN）、屋顶街景 Z22 位置/宽屏居中缩放、15 盆（3 列×5）正常，未见新遮挡/错位。

## 5. 新方法 / 已做 / 未做 / 边界
- **本轮换的新方法**：①把 R123 新增数据按 `DetachShield` 的**生命周期**核对（不止 carry 状态）：读源 LADDER 分支 reset 与项目调用点，发现 `OnBound` 静态组是永久态；②自写仓外双窗真窗探针，真实 `LevelScene` 5-3、真实 `Step`：破盾走 `IActorCombatBridge.ApplyDamageToActor(500,Normal)` + 吃中 steady，放梯真实 `WALL_NUT(2,0)+Z22` 路径至 `HasLadderAt(2,0)`；③捕获破盾 `anim_eat`、放梯 `anim_walk` 的真窗帧，做“当前 over 组 vs 仅运行期设 base 的源基准”同帧 RGBA 逐像素差（61/87、69/98，alpha0），与持梯 301/423、预览 267/390 既有缺陷的反向 pin 成套；④用**新 seed 2026122003** 的放梯生命周期与 R121 seed2026121602 的破盾生命周期，双窗一致。
- **已做**：fresh 官方六跑 + Core + 两 gate + diffcheck；自写 scratch 双窗 26/2（2 条同一新 FAIL 的两入口）；目检 5-3 三张 UI 图及关键裁图；source/project 静态对账。未改 production/test/data；未 commit；仓内只新增本文件；scratch/日志/截图全部在仓外 `work\w5-m3-review20-visual-r141` 与 `runs\w5m3r20vis_*`。
- **未做/不冒称**：未跑 validate-data、selftest、golden、capability（视觉席范围；本轮只跑 Core/gates）；未自然打完 20 波及奖励/存档，未跑 CN/HD/全屏/1366 第三窗，`--mute` 无听感结论；未重扫 4-1 之前或 W4 旧全量；W5 finished replay、磁力×Z22 Ladder 按 SCOPE §8.11/§8.12 deferred，未修、不计 PASS/FAIL。

## 6. 最终判定

**FAIL — W5-M3 第二十轮视觉 / 坐标 / 宽屏席（审定 HEAD `1a18250`，首通范围）：新 FAIL = 1，`W5-M3-R20-VIS-01`（低，G6；Z_22 持梯 overShield 数据未随 DetachShield 恢复 base，破盾吃中与放梯后 hand/lower 仍组2；800/1280 同帧像素差 61/87 与 69/98，alphaChanged=0）。**

R123 的持梯 over-shield 修复（真窗 battle/preview group、强制 layer17/18/19、像素 301/423 与预览 267/390、恢复 identical）、破盾可见与死亡隐藏均在本席 fresh 双窗成立；R121/R122 与 5-3 UI 无回归；fresh 官方六跑全绿、Core1999/0、两门禁 PASS 都成立。但 R123 只在 `OnBound` 静态配置 overShield，源 `DetachShield 8859-8868` 的 outerarm→NORMAL reset 在项目破盾/放梯路径缺失，官方断言未覆盖，故本轮仍有新视觉 FAIL、不能发布。按 `FIDELITY_GATES §4` 打回修复后需重新三席独立验证。
