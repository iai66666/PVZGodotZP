# W5-M3 第十九轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证日期：2026-12-25。验证者：fresh `w5-m3-review19-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review19`（lead 派工：角度=W5-M3第十九轮视觉/坐标/宽屏）。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD **`aeb8842`**（第18轮三席 PASS 后的 docs-only；代码仍 R122 `c8440bb`）。开工 `git status --short` 仅见并行席 `docs/INDEPENDENT_W5_M3_REVIEW19_MECH_R141.md` untracked（非本席改动）；本席未改 production/test/data、未 commit；仓内只新增本文件。
> 仓外证据根=`D:\all\项目\DSH工作区`（下文相对路径默认此根）；本轮 scratch=`work\w5-m3-review19-visual-r141`；原版对照=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 已读/核对：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §0/§2.1/§8.11-§8.12（316-317 行，deferred）；`W5_M3_R105`..`W5_M3_R122` 逐轮标题/结论/改动文件（R122/R121 的 geometry/皮肤段与源 `LawnDialog`/`Graphics` 对照）；`INDEPENDENT_W5_M3_REVIEW1..18_VISUAL_R141.md` 标题/结论/新 FAIL 段；源 `Zombie.cpp`（291-302/5784-5794/8818-8887/9304-9341）、`PvzpLib\Reanimator.cpp`（931-951/1296-1314）；项目 `LevelScene.SeedChooser.cs`、`ReanimPlayer.cs`、`ActorDefinitions.cs`、`PlantZombieActors.cs`、`Actor.cs`、`LevelScene.cs:4479-4494`、`actors.json` Z_22。题述合并文件 `W5_M3_R105-R122.md` 未在仓内定位，改读逐轮原文与该合并范围的标题/结论。
> 范围：只验 **5-3 / 5-2 / 5-1 / 近期改动**，**首通**；W5 finished-adventure replay 按 §8.11 **deferred**；W5-M3 磁力×Z22 Ladder 按 §8.12 defer 到 M4 前、不阻断 M3（未修、未计 PASS/FAIL）。未重扫 4-1 之前或第四大关旧全量。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第十九轮 视觉 / 坐标 / 宽屏席（审定 HEAD `aeb8842`，首通范围）：新视觉 FAIL = 1。**

| ID | 严重度 / 门 | 新 FAIL |
| --- | --- | --- |
| **W5-M3-R19-VIS-01** | 低—中（G6 层/遮挡；5-3 首通直接可见） | **Z_22 LADDER_ZOMBIE 持梯时，原版 `AttachShield` 将 `Zombie_outerarm_hand` / `Zombie_outerarm_lower` 放入 `RENDER_GROUP_OVER_SHIELD`，画在梯子盾之后；项目 Z_22 `armorAppearance.shield` 的 `overShieldGroupTracks` 为空（Z_06/Z_07 都有），两轨留在 base 组，被后画的 `Zombie_ladder_1` 盾牌盖住。** 5-3 真实 800×600 / 1280×720-Wide 双窗 live Z_22（`ShieldHealth=500`、`LadderCarrying=true`、`anim_ladderwalk`）复现：现行 group(ladder)=1 / hand=0 / lower=0 → hand/lower 先于 ladder 画；只在 scratch 运行期按源补 `overShield=[Zombie_outerarm_hand,Zombie_outerarm_lower]` 后 group hand/lower=2 > ladder=1 → 手臂出到梯子上方。两窗同一 seed 的 before/after 截图像素差 = **301 px（800，bbox 358,116..398,138） / 423 px（1280，bbox 589,139..640,166）**；chooser 街景 Z_22 预览同样复现（267 / 390 px）。`alphaChanged=0` 表示是同位置不透明像素的覆盖次序反转，不是抖动/压缩噪声。 |

- 该缺陷在 review1–18 中**未被任何一席记录或覆盖**（全 docs 检索无 `overShieldGroupTracks` / `OVER_SHIELD` 的 W5-M3 复核），为第 19 轮新发现。
- **回归面**：本轮 fresh 官方 R105 5-3 双窗 **108/0 ×2**、R49 5-1 双窗 **144/0 ×2**、R93 5-2 **800 142/0**；**R93 5-2 1280 一跑 141/1**（唯一失败为 R94 hover PUFF、R19 未定性一过性，见 §3，不另计产品 FAIL，不冒称六跑全绿）；build 0 错。R122 两修（警告框 413×308 / Bungee preview 层）及 R121 皮肤在官方断言中无回归。
- 官方 5-3 108/0 仍然全绿，是因为它只断言 Z_22 的 shield 伤害阶段 override / 粒子，从不检查 `TrackRenderGroup` 与绘制先后（见 §2.6）；与 R122 无关。

## 1. 本轮 fresh 实跑（本席自跑）

入口：`work\w5-m3-review19-visual-r141\run-official.ps1` → `work\r142-chooser-rerun.ps1`（M3/M1）与 `work\r142-chooser-rerun-r13data.ps1`（M2）；`work\w5-m3-review19-visual-r141\run-scratch.ps1`。全部 Godot `--mute`；800 首跑内建主仓 Debug solution build（064 输出，0 errors）。**scratchproj 是仓外副本：`src` 1394 文件与主仓逐文件 SHA256 全等（仅多本席 `W5Review19VisualProbe.cs/.tscn`），未改主仓源码。**

| 检查 | 结果 | 证据（相对 DSH工作区）/ 大小 / SHA256 |
| --- | --- | --- |
| R105W5M3Probe 5-3 800×600 | exit0；**108 pass / 0 fail**；5 PNG；14.0s | `runs\w5m3r19vis_m3_800\run.log`；132364 B；`AAFE7FD91D8B19A8053D186001E6C8C630A64D9CF28C1AFA54691741FD9E716D` |
| R105W5M3Probe 5-3 1280×720-Wide | exit0；**108 / 0**；5 PNG；16.4s | `runs\w5m3r19vis_m3_1280\run.log`；132290 B；`660C2C50D2352EBEEA889191493AE9623F4C80E765E065E398323F61A550D444` |
| R93W5M2Probe 5-2 / 选卡 800×600 | exit0；**142 / 0**；25 PNG；48.5s | `runs\w5m3r19vis_m2_800\run.log`；635257 B；`0D4881F732A9E235EF4475CEF443A451931D5FFE3943859ED97686A300D15D6C` |
| R93W5M2Probe 5-2 / 选卡 1280×720-Wide | exit0；**141 / 1**；25 PNG；51.2s | `runs\w5m3r19vis_m2_1280\run.log`；635985 B；`04A427AD215D9F5AA6C39F375F6646E4FD7A61D323D87C45E83C1B1F6A653E28`；失败见 §3 |
| R49W5M1Probe 5-1 边界 800×600 | exit0；**144 / 0**；37 PNG；19.6s | `runs\w5m3r19vis_m1_800\run.log`；428674 B；`CEE155D9638E460AFC25F9299EE163F8FD839340C622D157A12953AE4E3339D2` |
| R49W5M1Probe 5-1 边界 1280×720-Wide | exit0；**144 / 0**；37 PNG；24.9s | `runs\w5m3r19vis_m1_1280\run.log`；429014 B；`280D1D8C8ADF5FCC9CC6DAF92CD8ACED37BFBB30054B129EF71B60A866C17F8A` |
| fresh solution build（800 首跑内） | exit0；0 个警告 / 0 个错误；84 B | `runs\w5m3r19vis_m3_800\build.log`；`3E81A7F0F7B8B830B85286113826B8906DD9E9DEF2BE0A2DD5459A299DC072D6` |
| 自写 scratch `W5Review19VisualProbe` 800×600 | exit0；**12 pass / 0 fail（观察项均成立，含缺陷条件本身，不是产品 PASS；见 §2）**；8 PNG；9.2s | `work\w5-m3-review19-visual-r141\runs\w5r19v_800\run.log`；88096 B；`C14AAA819C5DC0CF632F65669E4209178E0E2EB52C3581363E85428EEF6BC061` |
| 自写 scratch `W5Review19VisualProbe` 1280×720-Wide | exit0；**12 / 0**；8 PNG；5.7s | `...\runs\w5r19v_1280\run.log`；88034 B；`77AEF196EFE8657C4EA3C7884977C8A98FF3C3925D47FAC7B81047E70144FEA4` |
| scratch build | exit0；0 errors | `...\runs\w5r19v_800\build.log`；86 B；`B80484B51C80663AB371390ACFB0361157AD5B9687AD76E06D56118F8CBC3981` |

## 2. 新 FAIL 详证 — W5-M3-R19-VIS-01

### 2.1 原版（本席逐行读源）

- 源 `Lawn\Zombie.cpp:53-55`：`RENDER_GROUP_SHIELD = 1`、`RENDER_GROUP_ARMS = 2`、`RENDER_GROUP_OVER_SHIELD = 3`。
- 源 `Zombie.cpp:291-302` ZOMBIE_LADDER 初始化：`mShieldType = SHIELDTYPE_LADDER; mShieldHealth = 500; ... AttachShield();`（:301，**预览/在板都走**）。
- 源 `Zombie.cpp:8833-8843` `Zombie::AttachShield` 的 LADDER 分支：
  - :8834 `ReanimShowPrefix("Zombie_outerarm", RENDER_GROUP_OVER_SHIELD);`
  - :8835 `aTrackName = "Zombie_ladder_1";`，:8843 `AssignRenderGroupToTrack(aTrackName, RENDER_GROUP_SHIELD);`
  - `Reanimator.cpp:1306-1313` `AssignRenderGroupToPrefix` 用 `StrStartsWithIgnoreCase`，故 `Zombie_outerarm` 恰好命中 `Zombie_ladder.json` track24 `Zombie_outerarm_hand` 与 track25 `Zombie_outerarm_lower`（不命中 track26 `Zombie_ladder_outerarm_upper`，其留在 base）。
- 源 `Zombie.cpp:5784-5794` 的绘制顺序：先 `DrawRenderGroup(theBaseRenderGroup=0)`（:5752）→ `DrawRenderGroup(RENDER_GROUP_SHIELD)`（:5784）→ 对 NEWSPAPER/DOOR/**LADDER** `DrawRenderGroup(RENDER_GROUP_OVER_SHIELD)`（:5788-5793，恢复 body 颜色）。`Reanimator.cpp:931-951` `DrawRenderGroup` 是**严格相等**过滤该组的 track 后按 track 序画。结论：原版持梯 Z_22 的 hand/lower 必须画在 `Zombie_ladder_1` 梯子盾之后（在盾上方可见）；`Zombie_ladder_outerarm_upper` 仍留 base、被梯子盖住是对的。
- 对照：源 `Zombie.cpp:8826/8830` 对 DOOR/NEWSPAPER 也用 OVER_SHIELD；项目数据 Z_06 `overShieldGroupTracks=[Zombie_paper_hands]`、Z_07 `[Zombie_outerarm_screendoor]`，可见这套 over-shield 模型本已存在，仅 Z_22 漏配。

### 2.2 项目（HEAD aeb8842 / c8440bb）

- `src\Data\GameData\actors.json:13984-13990` Z_22 `armorAppearance.shield` 只有 `track: Zombie_ladder_1` 与 `shieldGroupTracks:[Zombie_ladder_1]`，**没有 `overShieldGroupTracks`**（全文件 `overShieldGroupTracks` 仅在 :7903 Z_06、:8343 Z_07 两处；Z_06/Z_07 的该列表非空，Z_22 为 0 项）。
- `src\Presentation\Actors\PlantZombieActors.cs:1691-1692`：`ConfigureShieldGroups(shieldData.ShieldGroupTracks, shieldData.OverShieldGroupTracks)` —— 直接读上述两份数据，故 Z_22 没有任何 over-shield 轨。
- `src\Presentation\Reanim\ReanimPlayer.cs:55-57,858-867` 把 track 分为 base(0)/shield(1)/overShield(2)；`:1680-1687`（未启用子 layer 时的单趟 `_Draw`）与 `:1075-1080`（layer 路径）都是 **按 group 0→1→2、组内按 track 索引** 画。`ActorDefinitions.cs:1073-1078` 也写明 over-shield 轨“Drawn after the shield group”。
- 本席 live 探针 `layers=0`（`AdditiveLayerTrackOrder` 空）表明本路径走的是 `_Draw` 单趟（`ReanimPlayer.cs:1672-1691`），group 次序仍是唯一依据；`AdditiveLayerTrackOrder` 的 pos=-1 不是缺陷，只是未建 layer 子节点（已按 group 序作 oracle，见 §2.3）。
- 项目 `Zombie_ladder.json` track 序：23 `Zombie_ladder_1`、24 `Zombie_outerarm_hand`、25 `Zombie_outerarm_lower`、26 `Zombie_ladder_outerarm_upper`（均有可画 cel）。当前分组：ladder=1 → 先画全部 group0（含 24/25/26）→ 再画 group1 的 23 → **梯子盾后画，盖住 hand/lower**；原版应为 group1(23) → group3(24/25)，hand/lower 在梯子上可见。**与 R1-VIS-01 的 ladder GridItem z、R1-VIS-04 的破盾后 clip 是不同项。**

### 2.3 真窗复现（fresh 双窗，本席自写 scratch 探针）

`src\Dev\W5Review19VisualProbe.cs`（仅仓外 scratchproj；`W5Review19VisualProbe.tscn`）：真实 `LevelScene` 5-3 种子 `2026121901` 走完整 Intro→真实 pointer 选 6 卡→Battle；`SpawnZombieAtForTest("Z_22",330,row0)`，读真实 `Actor.Sprite.Body` 的 `TrackRenderGroup`。第二场景同法走到 5-3 真实 chooser（种子 2026121902）取街景预览 `Z_22`。800 与 1280-Wide 两跑的关键日志行号一致：

- `:222` `R19V DATA ... overShieldGroupTracks.Count=0 shieldGroupTracks=[Zombie_ladder_1] overShield=[]`。
- `:225`（现行，800/1280 同）：`clip=anim_ladderwalk cursor=0 carrying=True shield=500/3 phase=Walking group(Zombie_ladder_1)=1 group(Zombie_outerarm_hand)=0 group(Zombie_outerarm_lower)=0 group(Zombie_ladder_outerarm_upper)=0 vis(...)=True ...`。
- `:231` **像素实测（同一 live 场景、仅运行期给 `SetShieldGroupTracks` 补源 overShield 列表的前后对比）**：800 `changedPixels=301 bbox=358,116..398,138 alphaChanged=0`；1280 `changedPixels=423 bbox=589,139..640,166 alphaChanged=0`。
- `:228` 补后（scratch 运行期反事实，不是修改产品数据）：`group(hand)=2 group(lower)=2 group(ladder)=1 group(upper)=0` → 2>1，hand/lower 改画在梯子之上。800 图 `runs\w5r19v_800\w5r19v_800_crop_current.png` vs `..._crop_sourceorder.png`（bbox 外扩3×，`65×47` 源区）目检：**current 中梯子斜档完全盖住绿色手/前臂；sourceorder 中绿色手+前臂在梯子之上**。1280 同对 crop `runs\w5r19v_1280\w5r19v_1280_crop_current.png` / `..._crop_sourceorder.png` 也见同差（`76×52` 源区）。全窗 PNG 对应 `..._R19LadderGroups_z22_current.png` / `..._z22_sourceorder.png`。
- `:376` 真实 chooser 街景预览（5-3 的 `rt.PreviewHandles` 中 `Z_22`，`isPreview=True clip=anim_idle`）：`groupLadder=1 groupHand=0 groupLower=0` → `:380` `PREVIEWDIFF 800 changedPixels=267 bbox=481,374..522,397 alphaChanged=0`；1280 `changedPixels=390 bbox=897,449..947,477`。**初始选卡画面即见**，不仅是第 10 波以后。
- 两窗 `SUMMARY ... pass=12 fail=0`：本轮探针的 PASS 是对“所记录的观察/缺陷条件成立”的确认（如 group 数值、diff>0），**不是把产品判 PASS**；同理 5-3 官方 108/0 也不能覆盖本项。
- 100% 可重：`Seed` 固定；只需在真实 5-3 Battle 生成 Z_22 后读一次 `TrackRenderGroup("Zombie_outerarm_hand")`（=0，期望 3/映射2），无需任何战斗操作；或看 chooser 街景 Z_22 的梯子挡手。

### 2.4 影响 / 可达性 / 修复方向（只读，未改）

- **可达性 100%（5-3 首通）**：5-3 intro 街景 `preview` 有 1 只 Z_22；Battle 的 LADDER_ZOMBIE 由 wave10/19 intro 及 allowed 必然出现；从出生到放梯前 `LadderCarrying=true` 的 `anim_ladderwalk/laddereat/placeladder` 全程持盾（持梯吃时 `anim_laddereat` 也持盾）。因此选卡预览 + 首次 LADDER 波都有可见画面差。
- **影响**：原版是“手/前臂抓在梯子上（在梯子上方）”，当前是“梯子压在手臂/手上”，属于 G6 层/贴图遮挡错误、非数值门禁问题；不改变命中/判定/伤害/RNG，故归 低—中 视觉 FAIL。
- **修法方向（供 R123，未改码）**：在 `actors.json` Z_22 `armorAppearance.shield` 补 `overShieldGroupTracks: ["Zombie_outerarm_hand","Zombie_outerarm_lower"]`（严格对应源 `ReanimShowPrefix("Zombie_outerarm", RENDER_GROUP_OVER_SHIELD)`；不含 `Zombie_ladder_outerarm_upper`）；或把前缀改为数据字段（现在数据模型按名单，不是前缀）。`ConfigureShieldGroups` 已在 OnBound 调用，无需改渲染循环。修后补一个真窗断言：Z_22 持盾 `TrackRenderGroup(hand/lower)==over` 且截图手在梯子上，并复验破盾后/死亡隐藏不变。
- 非本轮引入的其它 over-shield 轨（Z_06/Z_07）未受影响（数据已配）；不要顺手重扫旧关。

### 2.5 为什么前 18 轮 / 官方 108 没抓到

- 19 份 review（含 DATA/MECH）全文检索不到 `overShield`/`OVER_SHIELD`；R1 只查了 ladder GridItem 的 z 和 Butter 贴图等，之后 18 轮聚焦状态机/blend/clock/警告框。
- R105 官方探针 Z_22 段只验证 shield 阶段(500→300 DAMAGE1、300→100 DAMAGE2、100→0 粒子)、`shieldGroupTracks` 的有无；没有断言 `TrackRenderGroup` / over-shield / 绘制先后，故 108/0 不矛盾。
- 本席的新方法：**首次以源码 `AttachShield` 的 render-group 为 oracle，对 live `ReanimPlayer` 逐轨读 `TrackRenderGroup` 并做运行期“补源 overShield 前后”的同像素 diff（不合成/不截图猜）**；并覆盖 chooser 预览与真实 5-3 Battle 两条入口、4:3 与 16:9 双窗。

## 3. 官方 fresh 结果 / 回归 / 一过性记录（如实，不冒称全绿）

- **R122 两修 + R121 皮肤**：官方 R93 M2 800 142/0 含 R121 EN/CN 警告框、R122 EN ROOF 308@193,146 / bodyCx−5、Bungee preview 顶层 pin 全 PASS；R105 108/0、R49 144/0（digest 同前）双窗 PASS；未见回归。5-3/R49/R93 的断言行都在 fresh run.log 中。
- **一过性（OBS-R19-VIS-01，未定性，不另计产品 FAIL）**：`runs\w5m3r19vis_m2_1280\run.log:174`（及错误流重复 :3379）`R93M2 FAIL R94 VIS-01/MECH-01 EN hover PUFF ... warning= text='' rect=(121, 39)`——即 hover PUFF 时 tooltip 矩形有内容(121×39)但 warning key/text 都空（期望 NOCTURNAL_WARNING + “Nocturnal - sleeps during day” + 高50）。同一跑紧接的 `:176` SPIKEWEED、`:177` FLOWER_POT hover 及余下 141 项全 PASS，M2 800 同二进制 142/0，此前 review18 两窗 142/0。**本席只跑一次、按 lead “不再扩跑” 未复跑，无法定性是探针帧时序一过性还是真实偶发状态**；它不影响 5-3 新 FAIL 的判定与证据。若 lead 要收口六跑全绿，建议单独复跑一次 `w5m3r19vis_m2_1280` 同命令（同 seed 日志会写明）。
- 未跑（受 lead 即时落盘指示/视觉席范围）：Core tests、validate/golden/selftest、CoordinateGate/LevelIdGate、HD 贴图/全屏/1366 第三窗、自然打完 20 波/存档。官方 build 0 error 是本轮 fresh；不引用它们当本轮 PASS。

## 4. 已做 / 未做 / 边界

- **已做**：上述 fresh 官方 6 跑 + 自写 scratch 双窗（12 项×2）；逐行读源 AttachShield/Draw/DrawRenderGroup/AssignRenderGroupToPrefix；核对 `actors.json` Z_22 vs Z_06/Z_07 shield group 数据；live `TrackRenderGroup` 数值 + before/after 像素差 + crop 目检（800、1280 宽）。
- **未改**：未改 production/test/data、未 commit；仓内只新增本文件；全部探针/日志/截图在仓外 `work\w5-m3-review19-visual-r141`（scratchproj 是 `review18-visual` 的 `/MIR` 副本再同步 HEAD 的 src/tests，非主仓）。
- **未做/不冒称**：未重扫 4-1 之前或第四大关或旧全量；W5 finished replay 与磁力×Z22 Ladder 按 SCOPE §8.11/§8.12 **deferred，未修未计**；未跑 HD/全屏/第三窗；未测听感；未复跑一过性 M2 1280。R122/R121 的通过是官方 fresh 断言结果，不是本席重新逐像素量测。

## 5. 最终判定

**FAIL — W5-M3 第十九轮 视觉 / 坐标 / 宽屏席（审定 HEAD `aeb8842`，首通范围）：新 FAIL = 1，`W5-M3-R19-VIS-01`（Z_22 持梯 `Zombie_outerarm_hand`/`Zombie_outerarm_lower` 缺 `overShieldGroupTracks`，被后画梯盾遮挡；5-3 chooser 预览与 Battle 首通可见，800×600 / 1280×720-Wide 双窗 live 复现，像素差 301/423 px）。** 建议 R123 在 Z_22 `armorAppearance.shield` 补两轨 overShield 并加真窗 group/像素回归后复审；R122 两修与 R121 皮肤官方双窗无回归；R93 M2 1280 一跑 141/1 的 hover PUFF 一过性已如实记录、未定性、未扩跑。
