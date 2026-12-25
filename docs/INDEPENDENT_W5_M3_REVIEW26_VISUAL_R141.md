# W5-M3 第二十六轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证日期：2026-12-25。验证者：fresh `w5-m3-review26-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review26`（lead 派工：角度=W5-M3 第二十六轮视觉/坐标/宽屏；报告 `docs/INDEPENDENT_W5_M3_REVIEW26_VISUAL_R141.md`）。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD **`45ed176b709a1efeacb89d2bce4d2f05467646a9`**（`45ed176`，第25轮报告 docs-only；`git diff --stat 922ec69 HEAD` 只有 REVIEW25 三份 docs，413 insertions）。开工 `git status --short` 为空；落盘前只见并行席的 `docs/INDEPENDENT_W5_M3_REVIEW26_{DATA,MECH}_R141.md`（非本席）。本席未改 production/test/data、未 commit；仓内只新增本文件。
> 仓外 scratch=`work/w5-m3-review26-visual-r141`（相对 `D:\all\项目\DSH工作区`；以下证据路径默认相对本根）。原版对照=`work/pvz_research/_src/PvZ-Portable/src`（下称「源」）。
> 已读：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` 范围 / 5-3 配置 / §8.11 finished replay defer / §8.12 磁力×Z22 Ladder defer；`docs/W5_M3_R125.md`–`R127.md` 全文 + `R105`–`R124` 各轮标题/最终门禁；`docs/INDEPENDENT_W5_M3_REVIEW25_VISUAL_R141.md` 全文、`REVIEW24/23_VISUAL` 未覆盖项、REVIEW1–25 视觉席结论行、REVIEW25 MECH/DATA 开头与结论段。lead 提到的合并文件 `W5_M3_R105-R127.md` 仓内不存在，按前轮惯例读逐轮原文。
> 范围：只验 **5-3 / 5-2 / 5-1 与 R127 近期改动**，**首通**。W5 finished-adventure replay 按 SCOPE §8.11 deferred；磁力吸 Z22 Ladder 按 §8.12 defer 到 M4 前。未重扫 4-1 之前或第四大关旧全量。

## 0. 结论（先给 lead）

**PASS — W5-M3 第二十六轮 视觉 / 坐标 / 宽屏席（审定 HEAD `45ed176`，首通范围）：本席新 FAIL = 0。**

- **HEAD 是纯文档提交**：45ed176 只在 922ec69（R127 后）之上增加 REVIEW25 三份报告；无任何生产/测试/数据变化。本轮复核 R127 的运行时观测同前，无回归。
- **fresh 官方双窗六跑全绿（本席自跑）**：R105 M3 5-3 **150/0 ×2**；R93 M2 5-2 **142/0 ×2**；R49 M1 5-1 **144/0 ×2**；M1 双窗 `R49 DIGEST battle=9C054AD5209480E2 len=1068` 相同；800 首跑内建 solution build 0 errors。日志见 §1。
- **本席新 scratch 探针 46/0 ×2（真窗 800×600 与 1280×720-Wide，各 7 PNG）**，覆盖 REVIEW25 明列未单独覆盖的**边界最后一点 via flag**、**冻结 PLACING 中部分伤→解冻→完成放梯**，以及 5-2/5-1 的选卡屏幕映射与 20/25 预置盆 POTMAP。两窗 `CHOOSERMAP`、`POTMAP`、`DIGEST` 逐行完全相同；只有本地坐标因宽屏 root +133 平移。
- **新角度 A — HitsShieldAndBody 正好打空最后 20 盾**：盾 500→20（480 Normal 部分伤，仍持梯 `anim_ladderwalk`、overlay DAMAGE2、groups 1/2/2/0）→ 20 `HitsShieldAndBody`：shield0/type0/carry false、Phase Walking、`anim_walk` cursor0 blend0 auto=false、pending 消费、wfc0、groups 1/0/0/0（ladder hidden，hand/lower visible）；**身体 500→480**（该 flag 源上盾与身体都吃满），speed `0.79674864→0.33773923`、RNG 变、cues 0；sf25/bf25/rc0、白 tint/off0；其后 4 Step cursor 0.5864998。
- **新角度 B — DoesntCauseFlash 正好打空最后 5 盾**：盾 500→100→5（400、95 Normal 部分伤：DAMAGE2、走相不变）→ 5 `DoesntCauseFlash`：仍正确 detach→`anim_walk` cursor0 blend0 auto=false groups1/0/0/0；**sf0/rc0/bf0、tint 白、off0**、health 500 不变、cues 0、speed `0.8078138→0.29359037`、RNG 变；其后 4 Step cursor 0.5098333。**不闪不等于不脱盾**。
- **新角度 C — 黄油冻结 PLACING + 部分伤 200→解冻→完成放梯**：placingAt224，butter 后 `Immobilized` counter400、仍在 `anim_placeladder` cursor2.4199996；冻结中 partial200 后 shield300/type3/carrying/placing true、clip/cursor 全保持；5 frozen Steps：butter395、clip 仍 `anim_placeladder` cursor 不动、sf20/rc7/grey200/off1.75、groups1/2/2/0。thawAt394→placedAt434：真实梯(2,0)落下、shield0/type0/carryfalse/placingfalse、`anim_walk` cursor0.12952697 blend0 auto=false、groups1/0/0/0；4 Step 后 cursor0.64763486、alive、梯仍在。
- **新角度 D — 5-2 / 5-1 选卡与预置盆双窗坐标**：两关选卡 rootPos 800=(0,0)、1280-Wide=(133,0)=`WidescreenLayout.ContentOffset(1066x600)`；startCenter local 232,566 → wide 99,566，屏幕同 232,566；两窗选卡屏幕 map 逐项相同（§3）。真实 pointer 各点 6 卡→bank6、selection 匹配、warningKey 空；pointer Start→Battle，5-2 20 波/20 盆、5-1 10 波/25 盆、music grazetheroof；两窗 `POTMAP` 完全一致。
- **探针自伤已完整披露**：首跑 `w5r26v_800a` 42 pass / 4 fail，4 条全是本席断言/预期写错（5-1 波数写 20 而非 10；盾离场后 tint 应白不是灰250；shield100 的 stage 应 DAMAGE2 不是 DAMAGE1；放梯完成同 tick cursor 已走到 0.1295 不是 0）。逐条修正后 `w5r26v_800b` / `w5r26v_1280a` 各 **46/0**；中间 run 保留。不是产品缺陷。
- **未扩跑 / 不冒称**：按 lead「立即落盘，不再扩跑」未跑 Core/validate/selftest/golden/capability/gates、未自然打完 20 波/存档、未跑 HD/全屏/1366 第三窗、未实声听感（所有 Godot `--mute`）；详见 §5。

## 1. 本轮 fresh 实跑证据

| 检查 | 结果 | 日志 / 证据（相对 DSH工作区） | 字节 | SHA256 |
| --- | --- | --- | ---: | --- |
| 官方 R105 M3 5-3 800×600（`w5r26vis_m3_800`） | exit0；**150/0**；17 PNG；13.40s | `runs\w5r26vis_m3_800\run.log`（:890 SUMMARY） | 168003 | `91C707807924C5DC774251A36DD8364F47C27AF42E3584F42F69BDE6DCE2850B` |
| 官方 R105 M3 5-3 1280×720-Wide（`w5r26vis_m3_1280`） | exit0；**150/0**；17 PNG；13.91s | `runs\w5r26vis_m3_1280\run.log`（:890） | 167271 | `3BE9D2E0E5E80072C0118648F09B0DA0A637762EF691C9D023D649E94297F7D5` |
| 官方 R93 M2 5-2 800×600（`w5r26vis_m2_800`，r13data 同前口径） | exit0；**142/0**；25 PNG；42.07s | `runs\w5r26vis_m2_800\run.log`（:3318） | 635178 | `7CFA95CA6F5000A27BBD93F60B7AAF96177B519D9AE4FEC5049E0DCB81230F6B` |
| 官方 R93 M2 5-2 1280×720-Wide（`w5r26vis_m2_1280`） | exit0；**142/0**；25 PNG；50.52s | `runs\w5r26vis_m2_1280\run.log`（:3326） | 634818 | `363677DB35C84EDDC725D62B32D11EAC543720A5AA331C650702F5584E067EBD` |
| 官方 R49 M1 5-1 800×600（`w5r26vis_m1_800`） | exit0；**144/0**；37 PNG；19.03s；VALUES 91/0 | `runs\w5r26vis_m1_800\run.log`（:2414，digest :258） | 428660 | `4CFA75C0EBAF7E0738CFBB27A75F84E049C5B1AE3C67540012FF45209DC8C617` |
| 官方 R49 M1 5-1 1280×720-Wide（`w5r26vis_m1_1280`） | exit0；**144/0**；37 PNG；24.63s；VALUES 91/0 | `runs\w5r26vis_m1_1280\run.log`（:2414，digest :258） | 428488 | `2ECCA976B70FF38354C360288E8038A190AE7823BEB146E5630BE2C85B2A0F70` |
| fresh solution build（M3 800 首跑内建） | exit0；**0 errors** / 255 warnings | `runs\w5r26vis_m3_800\build.log` | 86 | `FE354E39A1CE7E45C6C7466F0456D3B01DE1C63809718A61C8B03A72655ED6DD` |
| 自写 scratch `W5Review26M3VisualProbe` 800×600（最终 `w5r26v_800b`） | exit0；**46/0**；7 PNG；10.42s；真窗 | `work\w5-m3-review26-visual-r141\runs\w5r26v_800b\run.log`（:1155） | 244750 | `451BCDC5D11E2267CF49F39DE480CB70ADC03624539A3C70195A1C63497E0C74` |
| 同 1280×720-Wide（`w5r26v_1280a`） | exit0；**46/0**；7 PNG；9.63s；真窗 | `work\w5-m3-review26-visual-r141\runs\w5r26v_1280a\run.log`（:1155） | 243572 | `D4EB24F4A37D4F9FF98F4F3826F5E1F0C0BDF13FC5B2F95D73D5C42D62ED9920` |
| 首跑（保留，探针自伤）`w5r26v_800a` | exit0；42 pass / 4 fail（全为本席断言错，§4） | `work\w5-m3-review26-visual-r141\runs\w5r26v_800a\run.log` | 244687 | `8829F06905F9C9797D8F81D24437D4E2913C75FF81DEDEDA2DE7CFE0896254A3` |
| scratch 构建（`scratch-build.log`） | exit0；**0 errors** / 168 warnings；10.5s | `work\w5-m3-review26-visual-r141\scratch-build.log` | 86 | `F1BB4B4CA84226783517E484BF2B14EB0498A67D9FBFB4ADA901D1E921A685C6` |
| scratch 探针源码 `W5Review26M3VisualProbe.cs` | 39580 B；独立新写（helper 由 REVIEW25 探针而来，不是仓内文件） | `work\w5-m3-review26-visual-r141\scratchproj\src\Dev\W5Review26M3VisualProbe.cs` | 39580 | `DAC906F9551CF87934652DD0B19FC52305652AA9022620B90939C1348B223A97` |

- 真窗：800b `visible=800x600 window=800x600 display=Windows`；1280a `visible=1066x600 window=1280x720 display=Windows`；`R26V PASS real window (not headless)` 两窗均 PASS（`800b:14-16` / `1280a:14-16`）。两窗 META 均 `exit=0 timedOut=False`。
- 官方跑：M3 双窗和 M1 双窗用 `work/r142-chooser-rerun.ps1 -Locale en`；M2 双窗按前轮同口径用 `work/r142-chooser-rerun-r13data.ps1 -Locale en`（不注入 `--locale/--lang`）。800 首跑内建 solution build（`255 个警告 / 0 个错误`），其余 5 跑及 scratch 用同一 Debug DLL / `-NoBuild`。
- 官方 M1 双窗 VALUES 同值：`potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`（`w5r26vis_m1_800\run.log` / `w5r26vis_m1_1280\run.log`）。两条 `R49 DIGEST battle=9C054AD5209480E2 len=1068` 在 :258。
- 官方 M3/M2 日志里的 `WARNING: reanim ... adding anim_all` / stack trace 是既有资源告警（非本席新引入，也无 FAIL 行）；摘要行分别为 `R105M3 SUMMARY ... pass=150 fail=0`（:890）与 `R93M2 SUMMARY ... pass=142 fail=0`（:3318/:3326）。
- scratch 镜像：HEAD 文件硬链（排除旧 probe，另链 REVIEW25 scratch 的 `.godot` 缓存），仅新增本席 `W5Review26M3VisualProbe.cs/.tscn`；scratchproj 不在主仓。`git -C 主仓 status --short` 此时只显示并行席与将落的 docs，可跟踪文件 0 修改。

## 2. R127 边界的新角度（补 REVIEW25 明列未测）

### 2.1 源应然（本席独立核对）

- 源 `Lawn/Zombie.cpp:7607-7632` `TakeShieldDamage`：7625-7627 先 `min(mShieldHealth, theDamage); mShieldHealth -= aDamageActual`；**7628 `if (mShieldHealth == 0) { DropShield(theDamageFlags); return ...; }`**。所以「最后一击无论什么 flag，只要实际归零」都 DropShield→DetachShield→（非吃）StartWalkAnim(0)。
- 同函数 7609-7622：`DAMAGE_DOESNT_CAUSE_FLASH` 跳过 shield flash；`DAMAGE_HITS_SHIELD_AND_BODY` 跳过 recoil 且不播 shield_hit foley。源 `TakeDamage` `:7988-8004`：HITS_SHIELD_AND_BODY 在 TakeShieldDamage 后将 `aDamageRemaining = theDamage`，所以**身体仍吃满这一击**。
- 项目 `ActorSimulation.cs:619-630`（R127 条件只在 `ShieldHealth <= 0 && ShieldType == 0 && !wasEatingBeforeShieldDrop` 时 `StartWalkAnim`）；`ActorInstance.cs:1011-1035,1051-1098`（部分伤只减盾；归零才清 ShieldType、carry/placing、pending；吃中→EatRestartPending；pre-beat→ClearWalkBlendPending；保留 climb）。R127 后没有新代码（HEAD docs-only）。

### 2.2 `R26HitsShieldAndBodyFinal`（seed 2026123001；800b `:699-707` / 1280a 同号同值）

- 8 Step 持盾走：`Walking carrying shield500/type3 clip=anim_ladderwalk cursor=2.7671816 blend0 auto=False groups1/2/2/0`。
- 480 Normal 前置部分伤 → `shield20/type3`、still carrying、Phase Walking、clip `anim_ladderwalk`、`ov=IMAGE_REANIM_ZOMBIE_LADDER_1_DAMAGE2`、groups1/2/2/0。等闪白过期（g=25）→ 仍 20/3 carrying，cursor 11.414624，sf0/rc0/tint white/off0；走相连续。
- 紧接着 **20 `DamageFlags.HitsShieldAndBody`**（正好等于剩余盾 20）→ `shield0/type0 carry=false PhaseWalking walk=anim_walk clip=anim_walk cursor=0 blend0 active=False auto=False pending=False wf0 wfc0 delta0 groups ladder=1 hand=0 lower=0 upper=0`。
- 同帧：`health 500→480, alive=True`；`speed 0.79674864→0.33773923`、rngChanged=True、`cues=0`（HITS_SHIELD_AND_BODY 源不播 shield_hit）；`sf=25 rc=0 bf=25 tint=(1,1,1,1) off=0 visLadder=False visHand=True visLower=True`。→ **归零边界也遵循 R127 新条件；该 flag 的满额身体伤害与 flag gating 同源**。
- 4 Step 后：alive、health480、clip==walk、cursor0.5864998、blend0、groups1/0/0/0、shield0/type0。截图 `w5r26v_800b_R26HitsShieldAndBodyFinal_after_hsb_final_detach.png`（及 1280a 同名）。

### 2.3 `R26DcfFinal`（seed 2026123002；800b `:927-935`）

- 500→400 Normal→shield100/type3 carrying（`ov=DAMAGE2`）→ 等闪白（g=24）→ 95 Normal→shield5/type3 carrying（`ov=DAMAGE2`，cursor从11.573147继续到20.340693）→ 等闪白后 `sf0 rc0 tint white off0`。
- **5 `DamageFlags.DoesntCauseFlash`**（正好等于剩余盾 5）→ 仍 `shield0/type0 carry=false walk=anim_walk clip=anim_walk cursor=0 blend0 active=False auto=False pending=False wfc0 groups1/0/0/0`。
- 同帧：`sf0 rc0 bf0 tint=(1,1,1,1) off0 health=500 alive=True cues=0 speed 0.8078138→0.29359037 rngChanged=True`、visLadder=False visHand=True visLower=True。4 Step 后 cursor 0.5098333、clip==walk、groups1/0/0/0。→ **DCF 只抑制闪白/recoil/foley，不抑制归零 detach 的 StartWalkAnim/RNG**。截图 `w5r26v_800b_R26DcfFinal_after_dcf_final_detach.png` 等。

### 2.4 `R26FrozenPlacingPartialThaw`（seed 2026123003；800b `:1143-1154`）

- 真 WALL_NUT (2,0)：`placingAt=224`，`LadderPlacing+carrying shield500/3 clip anim_placeladder cursor=2.4199996 blend0 active=False groups1/2/2/0`。
- 真桥 `ApplyButterToActor` → `Immobilized counter400`、仍 placing/carrying/sheld500/3、clip `anim_placeladder` cursor 2.4199996。**冻结中 partial200**（生产 `_Process` Sync）→ shield300/3 carrying placing、Immobilized 仍 400、clip `anim_placeladder` cursor 2.4199996 不动、blend0、groups1/2/2/0；`sf25 rc12 tint grey250 off3`。
- 5 frozen Steps：butter 395、**clip 仍 `anim_placeladder`、cursor 2.4199996 保持**、shield300/type3/placing/carrying 保持；sf20 rc7 grey200 off1.75；blend0。
- 解冻（thawAt=394）后 placing 自行续完：**placedAt=434**，`rt.HasLadderAt(2,0)=true`；shield0/type0 carryfalse placingfalse、Phase Walking、`anim_walk cursor0.12952697 blend0 active=False auto=False groups1/0/0/0`、visLadder=False；digest 为 `climb=True own=True alt=0`（开始爬刚放的梯，符合既定路径）。4 Step 后 alive、clip `anim_walk`、cursor0.64763486、groups1/0/0/0、梯仍在。截图 `w5r26v_800b_R26FrozenPlacingPartialThaw_after_thaw_ladder_placed.png` 等。
- 双窗逐字同值（`w5r26v_1280a\run.log` 同号）。

## 3. 5-2 / 5-1 双窗选卡与预置盆（`R26Chooser52`, `R26Chooser51`；seed 2026123004 / 2026123005）

- 真实 LevelScene/真实 pointer：两关 `rt.Phase=Chooser`、`ChooserPhase=Interactive`。5-2 pool **34**（有 FLOWER_POT 无 KERNEL_PULT）；5-1 pool **33**（有 CABBAGE_PULT 无 FLOWER_POT/KERNEL_PULT）。
- rootPos：800 `(0,0)=WidescreenLayout.ContentOffset(800x600)`；1280-Wide `(133,0)=ContentOffset(1066x600)`，两关/战斗开始后均保持（800b `:163/:239/:393/:478`，1280a 同号）。
- 选中 6 槽中心 + Start：800 的 local==screen；wide 的 local 全部等 800 的 x−133（如 SUNFLOWER 100→−33、TALL_NUT 418→285、CABBAGE_PULT 47→−86、START232→99），而 `local+scene.Position` 后**屏幕坐标与 800 逐项相同**。两窗 `R26V CHOOSERMAP` 数组由 Node 比较为完全相等：

```
5-2: SUNFLOWER@100.00,163.00 WALL_NUT@206.00,163.00 TALL_NUT@418.00,309.00 PUMPKIN@365.00,382.00 CHOMPER@365.00,163.00 FLOWER_POT@100.00,455.00 START@232.00,566.00
5-1: SUNFLOWER@100.00,163.00 WALL_NUT@206.00,163.00 TALL_NUT@418.00,309.00 PUMPKIN@365.00,382.00 CABBAGE_PULT@47.00,455.00 CHOMPER@365.00,163.00 START@232.00,566.00
```

- 真实 pointer 点选 6 卡：5-2 selection `[SUNFLOWER,WALL_NUT,TALL_NUT,PUMPKIN,CHOMPER,FLOWER_POT]`、5-1 `[SUNFLOWER,WALL_NUT,TALL_NUT,PUMPKIN,CABBAGE_PULT,CHOMPER]`；bank6、warningKey 空（800b :173/:403）。真实 pointer Start→Advance→Battle：5-2 **waves20 / RoofFlowerPotsPlaced20**，5-1 **waves10 / RoofFlowerPotsPlaced25**，music grazetheroof（:238/:477）。
- **POTMAP 两窗完全一致**（800b `:240` / `:479`，1280a 同号；count: 20 / 25，rows 0..4）：
  - 5-2：4 列 ×5 行，x={40,120,200,280}；row0 y=170,150,130,110；row1 y=255,235,215,195；row2 340,320,300,280；row3 425,405,385,365；row4 510,490,470,450。
  - 5-1：5 列 ×5 行，多出 x=360（y=90/175/260/345/430），x={40,120,200,280,360}。
  - 20/25 个存活 `P_34` 快照按 (Row,X) 排序的 `row:x,y` 字符串两窗逐字相等；5-2 与 5-1 分别为 4/5 列坡面坐标。即宽屏只平移根内容，不参与舞台坐标。
- 目检：两窗 5-2 chooser 截图均显示原版棕框选卡/预览；5-1 双窗战斗截图显示 25 盆 5×5 且六张卡（含 CABBAGE_PULT）正确。截图名 `..._R26Chooser52_5-2_chooser6.png` / `..._R26Chooser51_5-1_battle_pots.png` 等（800b/1280a 各 7 张）。
- 对照：REVIEW25 视觉 scratch 仅 5-3 chooser；本轮首次在视觉 scratch 把 **5-2/5-1** 的 chooser 屏幕映射和预置盆 POTMAP 做双窗相等断言；5-3 chooser 由 fresh 官方 R105 M3 150/0 覆盖。

## 4. 新方法 / 探针自伤透明记录

- **新 seed**：本席 scratch 用 2026123001–2026123005（5 个 case），不与 REVIEW25 的 2026122900–2026122942 或更早重叠；两窗同 seed。
- **新角度**：①`HitsShieldAndBody` 恰好归零（REVIEW25 §5 明列「未单独另测」）；②`DoesntCauseFlash` 恰好归零且确认零闪光仍 detach；③冻结 PLACING + partial → 解冻完成放梯（此前只分别测过冻结 PLACING full / partial PLACING 未冻结）；④5-2/5-1 chooser 屏幕映射 + 真实 pointer + POTMAP 双窗相等。
- **首跑 4 条 FAIL 全是本席 expected 写错**（800a 保留不删；改后 800b 同一用例全过、1280a 逐字同值）：
  1. `R26Chooser51 ... waves20`：5-1 首通波数是 **10**，改 expectedWaves=10 后 PASS（真实 observed waves10 pot25）。
  2. `R26HitsShieldAndBodyFinal ... grey250`：盾已离场后 tint 为白 (1,1,1,1)，灰色仅对「仍有盾」的部分伤有意义；改成 white 后 PASS（其它该条 bool 都真）。
  3. `R26DcfFinal prep 400 normal ... override DAMAGE1`：`GetShieldDamageIndex` 阈值 `100<166` 属 **DAMAGE2**；改 DAMAGE2 后 PASS。
  4. `R26FrozenPlacingPartialThaw ... cursor0`：完成放梯的那个 Step 已把新 walk cursor 推到 0.12952697；改成接受 0..1 的已前进 cursor 后 PASS（clip==walk、blend0、groups1/0/0/0 都真）。
- 结论：修的是探针断言不是产品；没有为让它变绿去改产品/测试/数据。

## 5. 未做 / 不冒称 / 限制

- **按 lead 最后指示立即落盘、不再扩跑**：未 fresh 跑 Core full（2001）、`validate-data`、selftest、golden、capability、CoordinateGate / LevelIdGate；这些本轮不引用为「本席 fresh PASS」（fresh solution build 是本席从 M3 800 首跑 build.log 所得，0 errors）。
- 未自然打完整 20 波通关 / 奖励 / 存档；未跑 HD、全屏、1366 第三窗；所有 Godot 均 `--mute`，无实声听感结论。
- 未重开 5-3 关内 Almanac（R127 未动 almanac/overlay；REVIEW25 已核）；未单独重测 5-3 chooser（fresh 官方 R105 已覆盖）。
- 未重扫 4-1 之前 / 第四大关旧全量；W5 finished replay（SCOPE §8.11）与磁力×Z22 Ladder（§8.12）仍 **deferred**，未修、未计 PASS/FAIL、不声称已修。
- 未扩展测：爆炸/火 kind 的 LADDER partial、Mower 等其它 kind 本轮未另跑（REVIEW25 MECH/视觉已覆盖 Mower；R127 只改后置归零条件，不按 kind 分支）。
- 本席未找到新 FAIL；最终「连续三遍」与否以 lead 汇总本轮三席为准。

## 6. 最终判定

**PASS — W5-M3 第二十六轮 视觉 / 坐标 / 宽屏席（审定 HEAD `45ed176`，首通范围）：本席新 FAIL = 0。**

HEAD 45ed176 为 25 轮报告 docs-only，代码仍 R127/922ec69。fresh 官方六跑双窗全绿（M3 150/0×2、M2 142/0×2、M1 144/0×2，M1 digest 两窗同 `9C054AD5209480E2` len1068）；本席新 scratch 46/0×2（真窗 800×600 / 1280×720-Wide，各 7 PNG）补证 R127 的 `HitsShieldAndBody`/`DoesntCauseFlash` 边界归零、冻结 PLACING partial→解冻完成放梯，以及 5-2/5-1 chooser 屏幕映射与 20/25 盆 POTMAP 两窗相同。首跑 4 fail 全为本席预期写错并保留披露；修正后无双窗 fail。