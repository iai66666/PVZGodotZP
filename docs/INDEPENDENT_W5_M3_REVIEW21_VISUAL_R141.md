# W5-M3 第二十一轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证日期：2026-12-25。验证者：fresh `w5-m3-review21-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review21`（lead 派工：角度=W5-M3 第二十一轮视觉/坐标/宽屏；报告 `docs\INDEPENDENT_W5_M3_REVIEW21_VISUAL_R141.md`）。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD **`5a9c6eb`**（`5a9c6eb0836f31b632d7ae336e721700e486db95`，R124 = 第20轮 FAIL 修）。开工 `git status --short` 为空；本席未改 production/test/data、未 commit；仓内只新增本文件。仓外证据根=`D:\all\项目\DSH工作区`，本轮 scratch=`work\w5-m3-review21-visual-r141`；原版对照=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 已读/核对：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` 结论/§8（§8.11 finished replay deferred、§8.12 磁力×Z22 Ladder defer 到 M4 前且不阻断 M3）；`docs\W5_M3_R123.md`、`W5_M3_R124.md` 全文；`docs\INDEPENDENT_W5_M3_REVIEW1..20_*` 的结论/新 FAIL 主表全量检索，其中第 20 轮 VISUAL 全文（本轮直接对照它列的 R20-VIS-01 入口与数值）；源 `Lawn\Zombie.cpp:8833-8895`、`PvzpLib\Reanimator.cpp:1288-1314`、`PvzpLib\Reanimator.h:248`；项目 `src\Presentation\Actors\Actor.cs:241-349,549-614`、`ActorSprite.cs:505-525`、`PlantZombieActors.cs:1685-1695,3005-3059`、`src\Presentation\Reanim\ReanimPlayer.cs:842-960,1056-1248`、`src\Actors\ActorInstance.cs:1000-1090`、`src\Actors\ActorCatalog.cs`、`src\Data\GameData\actors.json:13909-14040`。
> 范围：只验 **5-3 / 5-2 / 5-1 / 近期改动（R124，回归 R123/R122/R121）**，**首通**。W5 finished-adventure replay 与磁力×Z22 Ladder 按 SCOPE **deferred**，未修、不计 PASS/FAIL。未重扫 4-1 之前或第四大关旧全量。

## 0. 结论（先给 lead）

**PASS — W5-M3 第二十一轮 视觉 / 坐标 / 宽屏席（审定 HEAD 5a9c6eb，首通范围）：新 FAIL = 0。**

| 复验项 | 本轮独立结论 |
| --- | --- |
| **R124 破盾（吃中，500 Normal，真桥）** | **已修**：即时 `shield0/type0/carry=false/anim_eat cursor0`，真实 Body groups **ladder=1, hand=0, lower=0, upper=0**（破盾前 1/2/2/0）；ladder 轨 hidden、hand/lower visible；死亡 6 Step 后三轨全 hidden。两窗同值。 |
| **R124 放梯成功（真实 WALL_NUT(2,0) → AddALadder → DetachShield）** | **已修**：`anim_walk cursor0.1439256, shield0, carry=false, placing=false`；groups **1/0/0/0**；已放梯子可见、身上 ladder 轨 hidden、hand/lower visible；继续真实 climb（LadderClimbActive）group0 不复归。 |
| **R123 持梯 / 街景预览仍正确** | 持梯真实 5-3 战斗 **groups 1/2/2/0**、四轨 visible、强制层序 upper15<ladder17<hand18<lower19；像素 pin **301(800)/423(1280)**, alphaChanged=0, restored 0。街景预览 **1/2/2/0**, 像素 **267/390**, restored 0, 坐标 X=834/Y=316/Row=-2/nodeZ=20 未动。 |
| **R124 像素归零** | 破盾/放梯后 **实际 group0 渲染 vs 源-normal 重绘 = 0 px**；仅运行期强制旧 group2 的反事实为 **61/87**（破盾）与 **69/98**（放梯），全部 alphaChanged=0，和 R20 独立数逐项同值；恢复后 0。官方 R105 探针自有场景为破盾 **87/124**、放梯 **68/98**，actual-vs-sourceNormal **0**（双窗）。 |
| **新反向验证（本席新增）** | ① **行走中** 500 破盾（未吃、未放）：shield0/carryfalse/Phase Walking/`anim_walk`（不是 ladderwalk），groups 1/0/0/0，旧 group2 反事实 **71(800)/99(1280)**；② **PLACING 中** 500 破盾：placing/carry 全清、`anim_walk`、未生成梯子、groups 1/0/0/0、旧 group2 **67/98**，再 80 Step 仍无梯、clip anim_eat、group0；③ 破盾后打 1 点 body 触发 25 tick hit-flash additive 重建：层序按 base 轨号升序（hand24→lower25→upper26）→ 隐藏的盾轨 ladder23 最后；旧 group2 additive 反事实 **63/90**, restored 0；④ 生产 `_Process→SyncVisualFrame` 自动路径（无探针手调 Sync、不冻 process）把强制的旧 group2 在下一帧前复位 group0，帧与 actual 0 diff。全部 PASS，无新 FAIL。 |
| **R123/R122/R121 回归** | fresh 官方双窗：R105 M3 **125/0 ×2**、R93 M2 **142/0 ×2**、R49 M1 **144/0 ×2**；R123 五条（预览/持梯组与层序/pixel pin/破盾 visible/死亡 hide）全 PASS；R121/R122 的 EN/CN ROOF 对话框几何、Bungee 预览 z、R49 digest **9C054AD5209480E2 len=1068** 均未变。 |
| **5-3 UI** | 目检 fresh 800×600 / 1280×720 的 chooser35（含 KERNEL_PULT、无 COFFEE_BEAN）与 battle15pots（3 列×5 行）、R124 放梯/破盾实图：未见新错位/遮挡；chooser/battle/R123 等 **7 张图（每窗）与 R20 逐字节相同**，只有放梯后旧图的 `04_53_ladder_on_wallnut` 因 R124 复位而改变（= 新 04a，期望方向）。 |
| **门禁** | fresh Debug build exit0、**0 error**（255 条既有 nullable 等编译 warning，见 §1 脚注）；Core **1999 pass / 0 fail / 0 skipped**；CoordinateGate **PASS 205 files**、LevelIdGate **PASS 185 files**；`git diff --check HEAD~1 HEAD` exit0。 |

**新 FAIL = 0。** 未发现需要打回的新视觉 / 坐标 / 宽屏 FAIL；R124 复活（R20-VIS-01 两入口）、R123 持梯 pin、R121/R122 回归均在本席 fresh 双窗与自写探针下成立。未发布任何 commit，未改生产代码。

## 1. 本轮 fresh 实跑（本席自跑）

入口：`work\w5-m3-review21-visual-r141\run-official.ps1` → `work\r142-chooser-rerun.ps1`（M3/M1）与 `work\r142-chooser-rerun-r13data.ps1`（M2）；全部 `--mute`。800 首跑内建 Debug build（主仓）。scratch：`work\w5-m3-review21-visual-r141\run-scratch.ps1` → 仓外 `...\scratchproj`（从 clean HEAD 的 `src` 镜像；`git ls-files src` **1316 文件**逐文件 SHA256 与主仓 **0 mismatch**（加本席探针前）；只多本席 `W5Review21VisualProbe.cs/.tscn`），未改主仓源码。scratch 项目从 R20 的 clean 镜像复制后，先按 HEAD 的 `src` 重新 robocopy 同步并删除 R20 探针旧文件（R124 的 4 个改动文件全部同步：`ReanimPlayer.cs`、`Actor.cs`、`ActorSprite.cs`、`R105W5M3Probe.cs`）。

| 检查 | 结果 | 证据（相对 `D:\all\项目\DSH工作区`）/ 大小 / SHA256 |
| --- | --- | --- |
| R105W5M3Probe 5-3 800×600 | exit0；**125 pass / 0 fail**；14 PNG；11.6s | `runs\w5m3r21vis_m3_800\run.log`；136674 B；`BD02183F8CD3CBEED698351A45A2A9015E847375D28275C243AD50FCAD90B504` |
| R105W5M3Probe 5-3 1280×720-Wide | exit0；**125 / 0**；14 PNG；11.7s | `runs\w5m3r21vis_m3_1280\run.log`；136350 B；`3F9C8DC1E33BB6FEE1B383FC6584AA63781FD7011AE9CF149159413FDD001422` |
| R93W5M2Probe 5-2 / chooser 800×600 | exit0；**142 / 0**；25 PNG；42.5s | `runs\w5m3r21vis_m2_800\run.log`；635984 B；`315D857C977E62E25CE6440813DBEC2766A33C339F7BD5A713E891B4B86782C6` |
| R93W5M2Probe 5-2 / chooser 1280×720-Wide | exit0；**142 / 0**；25 PNG；53.0s | `runs\w5m3r21vis_m2_1280\run.log`；636231 B；`0ECADBD914622BF58C9365CCB6C9911D11E6071FE0DE547E83DA4A16D2C1FA52` |
| R49W5M1Probe 5-1 边界 800×600 | exit0；**144 / 0**；37 PNG；27.0s；digest 同前 | `runs\w5m3r21vis_m1_800\run.log`；429001 B；`CDCA9EFAFCDB9F8AC43D3827B3800FC0D2BBA0E8552047CF3BA8C379CC2BC1BF` |
| R49W5M1Probe 5-1 边界 1280×720-Wide | exit0；**144 / 0**；37 PNG；27.9s；digest 同前 | `runs\w5m3r21vis_m1_1280\run.log`；429014 B；`57481F331DBE836887401FCF35F021FC500D735BD35385AC477665FF5CAF131E` |
| fresh Debug build（800 首跑内） | exit0；**0 error**；16.47s；摘要 255 warning | `runs\w5m3r21vis_m3_800\build.log`；86 B；`7DD7D51608D8DD1F163AEC04475FE51650AF657B4F06D4C27233A9FD0C5E5F70`（见脚注） |
| Core 全量 `dotnet test ... -c Debug --no-build --nologo` | exit0；**1999 passed / 0 failed / 0 skipped**；24s | `work\w5-m3-review21-visual-r141\core-test.log`；334 B；`6EF1BEA5426CCD872470BD14A50596A8F1203CE9965522BA890F332CF2505A46` |
| CoordinateGate / LevelIdGate / `git diff --check HEAD~1 HEAD` | PASS（205 files）/ PASS（185 files）/ exit0 | `work\w5-m3-review21-visual-r141\coord-gate.log`（110 B，`8DBEC905…8A42F`）、`levelid-gate.log`（148 B，`76579964…9D955`） |
| 自写 scratch `W5Review21VisualProbe` 800×600 | exit0；**60 pass / 0 fail**；PNG 多张（图/裁图）；13.9s | `work\w5-m3-review21-visual-r141\runs\w5r21v_800a\run.log`；284419 B；`E63F5E5BF8C089545B065131D1CE0FAD283C2135F5D7AF1B479159844139817D` |
| 自写 scratch `W5Review21VisualProbe` 1280×720-Wide | exit0；**60 / 0**；17.2s | `...\runs\w5r21v_1280a\run.log`；283854 B；`411A677C9158BBADAE886A051A7EC72892868C2315841C08B7BDD5A0929581C1` |

脚注（build warning）：本席首次 fresh Debug build 输出摘要 255 warning / 0 error。为此另跑一次 `dotnet build PVZGodotZP.sln -c Debug --nologo --no-incremental -v:q`（exit0）把明细存 `work\w5-m3-review21-visual-r141\build-warning-detail.log`（128790 B，SHA `6793536B25AF871E8607582A6B17C8F0B54C220A35B6A61A105ADDAB9DE10EE8`）：大量为工程既有的 CS8602/CS8600/CS0219 等 nullable/未用变量警告（例如旧文件 `R105W5M3Probe.cs`、`R119ZombieRowYProbe.cs`），也有 MSB3061 文件占用噪声；`FIDELITY_GATES §5` 的 build 门槛是 **0 error**，本轮成立。本席未据 warning 判 PASS/FAIL，也未声称全部警告为 R124 前既有。

## 2. R124 源码 / 数据静态对账（只读）

- **源应然**：`Zombie.cpp:8846-8887` 的 `Zombie::DetachShield()` 在 `SHIELDTYPE_LADDER` 分支（:8859-8868，默认分支，不启用 PVZP_DO_FIX_BUGS）先 `ReanimShowPrefix("Zombie_outerarm", RENDER_GROUP_NORMAL)`（:8867，NORMAL=0），然后 `mZombiePhase = PHASE_ZOMBIE_NORMAL`；`mIsEating` → `PlayZombieReanim("anim_eat", LOOP, 20, 0.0f)`，否则 `StartWalkAnim(0)`；最后 `mShieldType=NONE; mShieldHealth=0`。也就是说：**任意**盾离场（吃中破盾、行走中破盾、PLACING 中破盾、AddALadder 成功搭梯）后 outerarm 前缀一律回 base，而不是只对「吃中/搭梯成功」两入口。
- **源前缀语义**：`Reanimator.cpp:1306-1314` `AssignRenderGroupToPrefix` 对每个 track 做 `StrStartsWithIgnoreCase(aTrackName, theTrackName)` 全量赋值（不要求完全同名）；`AssignRenderGroupToTrack`（:1296-1304）先精确匹配。项目 R124 的 `ResetShieldRenderGroupPrefixToNormal(prefix)` 用 `t.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)`，同语义。命中 Z22 的 `Zombie_outerarm_hand`、`Zombie_outerarm_lower` 两轨；不含 `Zombie_ladder_outerarm_upper`（名字以 Zombie_ladder_ 起头）也不含 `Zombie_ladder_1`。
- **项目 R124 实现**：`ReanimPlayer.cs:929-938` 从 `_shieldTracks` / `_overShieldTracks` 两个集合 RemoveWhere(prefix)（返回移除数），若 removed>0 则 `SetShieldGroupTracks(_shieldTracks.ToArray(), _overShieldTracks.ToArray())` 重建 active inline 层并 `QueueRedraw()`；`ActorSprite.cs:513-514` 转发；`Actor.cs:291-298` 在 `ApplyArmorAppearance()` 之后 `if (State.Definition.Ladder is not null && State.ShieldHealth <= 0) Sprite?.ResetShieldRenderGroupPrefixToNormal("Zombie_outerarm")`。`SyncVisualFrame` 由 `Actor._Process`（:241-247）每帧调用；故是一个 **状态条件（Ladder 定义 && 盾血≤0）** 而非只挂两入口。
- **复位后剩余组**：shield 集合仍有 `Zombie_ladder_1`（groups=1），over 集合空；该轨在破盾/搭梯后本身 hidden（不可见，不影响像素），与源 AttachShield 起把 `Zombie_ladder_1` 留 RENDER_GROUP_SHIELD 且 DetachShield 只重置 outerarm 前缀一致。上臂 `Zombie_ladder_outerarm_upper` 始终 base0。
- **范围作用域**：数据层枚举（本席探针 L17，双窗）`catalog.All.Where(d => d.Ladder is not null)` 只有 **Z_22 / LADDER_ZOMBIE**；`OverShieldGroupTracks` 非空的定义恰为 **LADDER_ZOMBIE / NEWSPAPER_ZOMBIE / SCREEN_DOOR_ZOMBIE** 三个。因此 `Definition.Ladder is not null` 的 R124 复位**只可能命中 Z22**，不会误改 Z06/Z07（报纸/铁门）既有的 over-shield 组（R123 无回归）。Z_22 的 `shieldGroupTracks=[Zombie_ladder_1]`、`overShieldGroupTracks=[Zombie_outerarm_hand,Zombie_outerarm_lower]` 仍在（`actors.json:13985-13993`）。
- **幂等/开销**：首次 Sync 命中 removed=2 并重建；之后每帧 removed=0 直接 return，无每帧重建。持梯/预览（ShieldHealth=500>0）不进入分支（下节实测 groups 不变）。`ActorInstance.cs:1051-1078` 已把 LadderCarrying/Placing/…清掉、行走/吃动画重排；R124 只补绘制组后置，不改 sim/RNG/坐标。

## 3. R124 双窗实窗复验（本席自写 R21 探针）

探针：`...\scratchproj\src\Dev\W5Review21VisualProbe.cs`（仅 scratch 拷贝；非仓内代码），仓外双窗真窗（DisplayServer=Windows，非 headless；800×600 逻辑 800×600，1280×720 Wide 逻辑 1066×600）。种子：沿用 R20 的 2026121901（持梯）/2026121902（预览）/2026121602（吃中破盾 row3）/2026122003（放梯），本席新增 **2026122501**（行走破盾）与 **2026122502**（PLACING 中破盾）。全部用真实 5-3 `LevelScene` + 真实 `Step` / `SpawnZombieAtForTest` / `IActorCombatBridge.ApplyDamageToActor(…,Normal)`；无改 production/test。

### 3.1 组值 / 可见性（两窗逐项同值）

| 真实状态（入口） | 800×600 Body groups | 1280×720-Wide | 关键状态与可见性（两窗同） |
| --- | --- | --- | --- |
| **持梯**（BattleCarry，seed 2026121901） | **1 / 2 / 2 / 0** | **1 / 2 / 2 / 0** | shield500/type3, carrying=True, clip=anim_ladderwalk cursor0；四轨 visible；全部定义轨中非 base 恰 [ladder_1,outerarm_hand,outerarm_lower]。多次额外 Sync（5 次 + await 2 帧）仍 1/2/2/0。 |
| **5-3 街景预览**（Preview，seed 2026121902） | **1 / 2 / 2 / 0** | **1 / 2 / 2 / 0** | IsPreview=True, clip=anim_idle, 四轨 visible；X=834 Y=316 Row=-2 nodeZ=20；多次 Sync 后仍同。 |
| **吃中破盾**（seed 2026121602 row3；真 SUNFLOWER(2,3)+Z22 x330，reached=227，steady anim_laddereat cursor11.729994 → 500 Normal） | **1 / 0 / 0 / 0** | **1 / 0 / 0 / 0** | 即时 shield0/type0/carryFalse/placingFalse/phase=Attacking；clip=anim_eat cursor0；visLadder=False visHand/Lower/Upper=True。 |
| **搭梯成功**（seed 2026122003；WALL_NUT(2,0)+Z22 x330，placedAt=273, HasLadderAt=True） | **1 / 0 / 0 / 0** | **1 / 0 / 0 / 0** | clip=anim_walk cursor0.1439256；shield0/type0/carryFalse/placingFalse；vis=False/True/True/True。 |
| **行走中破盾**（新，seed 2026122501，空行 Z22 x330 row0，8 Step：Walking/carrying/500/3/anim_ladderwalk → 500 Normal） | **1 / 0 / 0 / 0** | **1 / 0 / 0 / 0** | 破盾前 groups 1/2/2/0；破盾后 shield0/type0/carryFalse/phase=Walking/clip=anim_walk cursor0（非 ladderwalk）；visLadder=False, hand/lower/upper=True。10 Step 后仍 1/0/0/0、anim_walk。 |
| **PLACING 中破盾**（新，seed 2026122502；WALL_NUT(2,0)+Z22 x330，placingAt=221，10 多步后 anim_placeladder cursor2.4199996，shield500/3, groups1/2/2/0 → 500 Normal） | **1 / 0 / 0 / 0** | **1 / 0 / 0 / 0** | 即时 shield0/type0/carryFalse/**LadderPlacing=False**/phase=Walking/clip=anim_walk cursor0；HasLadderAt(2,0)=False；vis=False/True/True/True；80 Step 后仍 HasLadder=False、phase=Attacking、clip=anim_eat cursor1.8399835、group 1/0/0/0（PLACING 真被中止、没生成梯子）。 |

说明：两窗组值完全一致（日志行号也一致）；「1 / 2 / 2 / 0」顺序 = ladder_1, outerarm_hand, outerarm_lower, ladder_outerarm_upper。破盾后 ladder 轨仍在 SHIELD 组1但 hidden，不参与像素；「group1」**不是**泄漏。R124 官方 docs 的「隐藏ladder仍group1」在本席读回同样成立。

### 3.2 像素复验（同帧 RGBA 逐像素；两窗）

「实际 vs 旧 group2」= 破盾/放梯/复位完后，**仅在运行期**用 `SetShieldGroupTracks([Ladder],[Hand,Lower])` 强制旧数据，同时把 Actor `SetProcess(false)` 冻结（否则生产 `_Process→SyncVisualFrame` 的 R124 会立刻复位）；截图后调用 `ResetShieldRenderGroupPrefixToNormal("Zombie_outerarm")`（返回 2）并验证 restored 与 actual 0 diff。这是对 R20 发现的旧数据反事实，不是当前生产状态。「actual vs source-normal = 0」指复位后实际画面与「源应然（前缀已回 base）」重绘完全相同。

| 场景 | 800 px / bbox / alpha | 1280 px / bbox / alpha | actual vs 源-normal 重绘 | 恢复 vs actual |
| --- | --- | --- | --- | --- |
| **持梯** 当前 over vs 临时撤 over（R123 pin） | **301**, (358,116)..(398,138), alpha0 | **423**, (589,139)..(640,166), alpha0 | （R123 pin，非本表） | 0 / 0 |
| **预览** 当前 over vs 临时撤 over（R123 pin） | **267**, (481,374)..(522,397), alpha0 | **390**, (897,449)..(947,477), alpha0 | 几何 X/Y/Row/Z 未动 | 0 / 0 |
| **吃中破盾** actual group0 vs 旧 group2 | **61**, (298,392)..(310,400), alpha0 | **87**, (517,470)..(533,479), alpha0 | **0**（两窗） | 0 / 0 |
| **放梯成功** actual group0 vs 旧 group2 | **69**, (301,138)..(313,144), alpha0 | **98**, (521,166)..(535,173), alpha0 | **0**（两窗） | 0 / 0 |
| **行走中破盾**（新） actual group0 vs 旧 group2 | **71**, (386,117)..(398,123), alpha0 | **99**, (624,140)..(638,148), alpha0 | **0**（两窗） | 0 / 0 |
| **PLACING 中破盾**（新） actual group0 vs 旧 group2 | **67**, (301,138)..(312,144), alpha0 | **98**, (521,165)..(535,173), alpha0 | **0**（两窗） | 0 / 0 |
| 破盾后加 1 点 body 伤害 → hit-flash **additive 重建** actual vs 旧 group2（新） | **63**, (298,392)..(311,400), alpha0 | **90**, (517,470)..(532,480), alpha0 | **0**（两窗） | 0 / 0 |

- **与 R20 独立数逐项吻合**：R20 VISUAL 报告 §3.2 的破盾 61/87、放梯 69/98（bbox 与 alpha 同）在本席 fresh 重编/重跑中**完全一致**；R123 持梯 301/423、预览 267/390 与 R20/R19/R123 doc 也一致。说明本轮只是把「旧 group2 反事实」与「actual group0」的关系翻转了，旧的 61/87/69/98 仍可重现。
- 证据（800；1280 同号）：`...\runs\w5r21v_800a\run.log` L231-232（持梯）、L383-384（预览）、L603-605（破盾）、L837-839（放梯）、L1058（行走破盾）、L1278（PLACING 破盾）、L616-618（additive）；1280 同号同值。裁图保存在同一 runs 目录（`*_crop_actual.png` / `*_crop_old_over2.png`），本席目检过 800 破盾/放梯的 actual 与旧 group2 裁图（小尺寸 3× nearest）可识别的臂/上臂重叠色差与 alpha 相同，画幅一致。
- 读回说明：R124 的 `SyncVisualFrame` 复位在真实桥 `ApplyDamage500` 返回后**已经生效**（探针记录「postHit preSync=1/0/0/0」；官方 R105 也是同 tick 生效），所以不是只等下一帧/只等下一次手动 Sync 的「纸面复位」。此外，本席在 process 开启状态下再强制旧 group2、**只 await 2 帧不手调 Sync**：`_Process→SyncVisualFrame` 在绘制前把组复位为 1/0/0/0，随后帧与复位实际帧 **0 diff**（日志 L612，两窗；isProcessing=True）。这覆盖了真游戏逐帧路径。

### 3.3 新角度：hit-flash additive 物化层重建（无新 FAIL）

破盾后走正常吃/行/放置状态时默认单趟绘制，不体现层重建。本席在吃中破盾复位后经真实桥再打 1 点 Normal body 伤害（`JustGotShotCounter=25`），在 **additive 层活跃**（`HasExtraAdditivePass=True`, `InlineAdditiveLayerCount=40`＝20 条 drawable 轨×2 pass）时核 `AdditiveLayerTrackOrder`：

- 实际顺序（两窗）`order=[8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,24,25,26,27,23]`：**base 轨按 track index 升序**（…22,24,25,26,27），**最后才是 shield 组隐藏的 ladder(23)**；四轨位次 **hand=15 < lower=16 < upper=17 < ladder=19**（注意：复位后 upper(track 26) 在 hand(24)/lower(25) **之后**按 base 顺序画，这是源 NORMAL 组 index 顺序；持梯时的 over 顺序 upper15<ladder17<hand18<lower19 是另一态，两态不应混）。本席第一版探针曾按持梯的位次误写 upper 先于 hand，核对 AdditiveLayerTrackOrder/轨号后已更正断言——**是探针期望错误，不是产品 FAIL**。
- 在此 additive 活跃状态下再冻结进程强制旧 group2：重建层序（`SetShieldGroupTracks` 内部销毁旧层并 SyncAdditivePass 新建）给出 **63(800)/90(1280)** opaque 像素差（alphaChanged=0）；复位 removing=2 后 restored vs actual **0**、`HasExtraAdditivePass=True` 仍成立、groups 1/0/0/0。30 Step 后 hit-flash 过期：`HasExtraAdditivePass=False`、group0 保持、仍在 Anim_eat Attacking/EatingActive。
- 证据：800 日志 L613-618；1280 同号（ADDDIFF 90）。裁图 `...R21BreakDetach_after_break_additive_crop_{fixed,old}.png`。

### 3.4 官方 R105 探针的 R124/R123 读数（fresh，双窗）

- 800：「runs\w5m3r21vis_m3_800\run.log」**L488** 放梯 R124 PASS：`clip=anim_walk carry=False placing=False shield=0/0/0 groups ladder=1 hand=0 lower=0 upper=0 visLadder=False visHand=True visLower=True`；**L492**：`removed=2; actualSourceGroup0 vs oldGroup2 changed=68 bbox=301,138..312,144 alphaChanged=0; actual vs sourceNormal changed=0`；**L534** 破盾：`clip=anim_eat visLadder=False visHand=True visLower=True carrying=False shield=0 groups hand=0 lower=0 upper=0 ladder=1`；**L538**：`removed=2; … changed=87 bbox=299,386..311,397 alphaChanged=0; actual vs sourceNormal changed=0`；**L483** R123 持梯 pixel pin：`fixedVsBefore changed=301 bbox=358,116..398,138 alphaChanged=0; fixedVsRestored changed=0`；**L96** 预览 groups 1/2/2/0；**L479** 持梯 groups 1/2/2/0 order shield17 hand18 lower19 upper15；**L541** 死亡 hand/lower False。
- 1280：同行号 **L488/L492/L534/L538/L483/L96/L479/L541**；R124 旧 group2 反事实 **98**（放梯 bbox 521,166..535,173）与 **124**（破盾 bbox 518,462..532,476），actual vs sourceNormal 均 0；R123 持梯 pin **423**。
- 官方 R124 场景与本席仓外探针场景姿态不同（官方 R105 既有 seed 的 R107/R114 场景）故 68/98、87/124 与本席 69/98、61/87 数值不同属正常；**actual-vs-sourceNormal=0 与旧 group2 正差方向两套都成立**。
- 截图哈希（fresh 重跑与 R124 doc 声称逐字节相同）：800 放梯 04a/04c `76306CAE21695D6EC8A059646E680FD2C29DDE700E6391A61623A7C2E12ACFC1`、旧 group2 04b `B844CE1134383FDF9ADF75C9F71F5C8B840D7D5C8111400AB1F77AFC129C613C`、破盾 05a/05c `A542E291AD875471C6ED92719AEC7C8E763CC94A0B8EC9D46710ED65CDCAFD99`、05b `87BC9F31C90578BA2931F35FA849E6D860FDA121EDE2CCCE1C2D8A43A87EDEDD`；1280 放梯 04a/04c `AE7E924972A873479759D91CCB0A398E9C75518FB94BAF7DF99334FE473C1A6E`、04b `8367F655F3552396199DCD038C55E0909C5F42E7FA20192DA24C30B95FE0E3ED`、破盾 05a/05c `8D665D10D743C7BCCDC9CC2039DC0C9AC6512AFBA2A97E28DF6B8E75F3DBB86C`、05b `0DC0AE789A8C4E116877AB66C28E7DE84EE8667768B6EFD8FD55E928351EA2F9`。04c=04a、05c=05a（两窗）。

## 4. R121 / R122 / R123 回归（fresh 官方双窗）

- **R123**（同 §3.4）：预览 groups 1/2/2/0 + 四轨 visible（L96），持梯 order 17/18/19/15 与 301/423（L479/L483），破盾/死亡可见性（L534/L541）全部 PASS；本席 scratch 中持梯/预览组值与像素 pin 与 R19/R20 独立数一致，且持梯在额外多次 Sync 后 still 1/2/2/0（不误复位）。
- **R121**：M3 800 L704/R121 吃中 500 破盾即时 anim_eat cursor0 blend20，后续同 tick 不双扣；L712/L719 stale-pending；L729/L730 无黄油即时 eating 破盾 speed 不变、后续 anim_eat cursor≈.345。双窗 125/0。
- **R122**：M2 800 L203 EN ROOF 2 行 block48 → dialog (193,146) 413×308、YES/NO y374 163×46、CN ROOF 413×254@193,173（L913 dialog=(193,173,413x254), YES/Re-pick 163x46 y347，bodyCx394.5）；L194 R121 EN chooser warning（dialog 193,146 413×308，YES/Re-pick）；L911 CN 文案一致；L1912 Bungee 预览 GROUND z：root5 + arms relative+1 = eff6 < minOrd8（seed20261277）；L2254 seed2026121700 top-row ordinary z7 而 bungee arms eff6 < 7，cord eff4 与 shadow 同位但 shadow 先；hit mY/tooltip 未变。双窗 142/0。上轮 R19 的「一次 R93 1280 hover PUFF 142/0 未复现」本轮未出现。
- **R49 5-1**：双窗 144/0；`R49 DIGEST battle=9C054AD5209480E2 len=1068`（800 L258/L537、1280 L258/L537）未变；M1 其它 VALUES/pots 等均 PASS。
- 未重扫 4-1 之前 / 第四大关旧全量（仅由官方 R93/R49 间接回归）。

## 5. 5-3 UI / 宽屏目检（fresh 实图，非只读断言）

- 逐张目检 fresh `runs\w5m3r21vis_m3_800\w5m3r21vis_m3_800_01_53_chooser35_kernel.png`（800×600，35 张卡池，含 KERNEL_PULT 100、无 COFFEE_BEAN；6 槽已选 SUNFLOWER/WALL_NUT/TALL_NUT/PUMPKIN/KERNEL_PULT/FLOWER_POT；右侧屋顶街景 Z22 持梯预览），与 1280×720 对应图（内容按 16:9 居中/缩放，屋顶与卡池无越界，Z22 预览在屋顶右上、持梯可见）；`..._02_53_battle15pots.png` 双窗（15 预置花盆 3 列×5 行、屋顶三列倾角/花盆位置正常，1280 右侧屋顶延伸无可见错位；本次未见新遮挡/坐标问题）。SHA（800 chooser `631E43E9…86795B` / 800 battle `60BB2BE1…2609C4`；1280 chooser `639D6086…79BB04B4` / 1280 battle `DFF8D862…54DBBA1C`）。
- 与 R20 逐字节比对：两窗 **01 chooser、02 battle、02_r123_z22_overshield_arms_fixed、02b disabled、02c restored、03 kernel_butter_hit、05 after_ladder_scenarios 共 7 张/窗全部 sameAsR20=True**（说明 R124 只改脱盾后的 arm 组，持梯/预览/UI 画面没变）；**仅 04_53_ladder_on_wallnut 变了**（800 613624 B = 新 04a，与放梯 group0 同；1280 对应；R20 旧图是旧 group2，已按预期修掉）。此外目检 fresh `05_53_after_ladder_scenarios` 与 04a 放梯/破盾实图无新错位；Z22 的梯子贴图/手臂轮廓在复位后与源 base 顺序相同（像素 0）。
- 宽屏逻辑：探针 1280 窗口 GetVisibleRect=(1066,600)（Wide 16:9 内容根偏移），两窗组值/像素差/动画状态/行高/坐标一致；未用屏幕像素参与逻辑（本轮改动是绘制组集合与 SyncVisualFrame 呈现层）。CoordinateGate 205 文件 PASS。

## 6. 新方法 / 已做 / 未做 / 边界

- **本轮换的新方法**：① 把 R124 修法按 **DetachShield 生命周期全枚举**校验，补了 R124 官方未直接测的「**行走中破盾**」「**PLACING 中破盾**」两个 5-3 首通可自然达的状态（前者可直接被 500 伤害打掉 Ladder 盾，后者 WALL_NUT 搭梯 50 tick 动画中被打掉），再加「搭梯后真实 climb 持续 group0」；② 在 **additive hit-flash 物化层活跃**时调用 R124 复位/重建，读回 AdditiveLayerTrackOrder（base 升序→隐藏盾轨最后）并做 additive 帧的旧 group2 反事实，检查重建不丢 pass/顺序（63/90 px, restored 0）；③ 用 **process 开启 + 只 await 帧** 强制旧 group2 验证生产 `_Process→SyncVisualFrame` 在绘制前自动复位（帧 0 diff），不依赖探针手调 Sync；④ 同帧 RGBA 像素归零判据（actual group0 vs 源-normal 重绘=0；旧 group2 反事实为正向 alpha0 差）双窗 + 与 R20 独立数 61/87、69/98 对账；⑤ 数据层枚举证明 R124 条件只命中唯一 Ladder 定义 Z_22，不误伤 newspaper/screen-door 的 over 组；⑥ fresh 官方 6 跑 + Core/gates + 与 R20 截图逐字节比对。全是本席自跑，不是复述 R124 doc。
- **已做**：fresh 官方六跑；Core 1999/0；两 gate；`git diff --check HEAD~1 HEAD`；自写 scratch 双窗 **60/0 ×2**；目检 5-3 chooser/battle/R124 实图与裁图；source/project 静态对账；数据枚举。未改 production/test/data；未 commit；仓内只新增本文件；scratch/日志/截图全部在仓外 `work\w5-m3-review21-visual-r141` 与 `runs\w5m3r21vis_*`。
- **未做 / 不冒称**：未跑 validate-data、selftest、golden、capability（视觉席范围；本轮只跑 Core/gates/build）；未自然打完 20 波/奖励/存档，未跑 CN/HD/全屏/1366 第三窗，`--mute` 无听感结论；未重扫 4-1 之前或 W4 旧全量；W5 finished replay、磁力×Z22 Ladder 按 SCOPE §8.11/§8.12 deferred，未修、不计 PASS/FAIL。probe 的「源-normal 重绘/旧 group2」对照均为**仅运行期**改 Scratch 拷贝内存里的组并恢复，不属于生产代码改动与声称；主仓源码 0 改动（收尾 `git status --short` 的未跟踪文档为本席 VISUAL 报告与并行席 MECH 报告；前者本席新增，后者非本席文件；已跟踪生产/测试/数据 0 改动）。

## 7. 最终判定

**PASS — W5-M3 第二十一轮视觉 / 坐标 / 宽屏席（审定 HEAD `5a9c6eb`，首通范围）：新 FAIL = 0。**

R124 的 DetachShield 后置复位在 fresh 双窗成立：吃中破盾、AddALadder 搭梯成功、本席新增的行走中与 PLACING 中破盾四种真实入口，hand/lower/upper 均回 group0（隐藏 ladder 轨留 group1 不影响像素），实际 group0 与源-normal 重绘同帧 0 px、恢复 0；持梯/预览仍 1/2/2/0（301/423、267/390），R124 只对 ShieldHealth≤0 且唯一 Ladder 定义的 Z_22 生效，未误伤其它装甲组。additive 重建与生产 `_Process` 自动帧路径也通过。R123/R122/R121、5-3 UI、R49 digest、Core 1999/0、两门禁均无回归；build 0 error。**本轮无新 FAIL，视觉 / 坐标 / 宽屏席通过。**
