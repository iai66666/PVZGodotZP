# W5-M3 第二十一轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh **w5-m3-review21-data**（只读数据 / 交互 / 预览席，未参与 W5-M3 制作）。Timeline：tree=tree-e9fc03cd373e4dd5，task=w5-m3-review21。
> 项目 **D:/all/项目/PVZGodotZP**；审定 HEAD=**5a9c6eb**（R124 = round-124 reset over-shield outerarm groups to NORMAL whenever ladder shield leaves）。开工 git status --short 为空；本席未改 production/test/data、未 commit，仓内只新增本文件。
> 范围：只验 **5-3 / 5-2 / 5-1 边界 / R121–R124 近期改动**，首通。W5 finished-adventure replay（WORLD5_SCOPE §8 第11条）与磁力×Z22 Ladder（§8 第12条）按 SCOPE defer，**不阻断 M3、不计 PASS/FAIL、未声称已修**；未重扫4-1之前或第四大关旧全量。
> 证据根=**D:/all/项目/DSH工作区**（下文相对路径默认此根）；本轮 scratch=**work/w5-m3-review21-data-r141**；原版源码=**work/pvz_research/_src/PvZ-Portable/src**（下称「源」）。
> 已读：docs/FIDELITY_GATES.md 全文；docs/WORLD5_SCOPE.md §0–§2、§7–§8；docs/W5_M3_R121.md–W5_M3_R124.md；docs/INDEPENDENT_W5_M3_REVIEW1–20_DATA_R141.md 全部结论/相关章节；REVIEW18–20 的 MECH/VISUAL 结论段；源 Lawn/Zombie.cpp 的 AttachShield(8818–8844)/DetachShield(8846–8887)/DropShield(7546–7605)/ShowDoorArms(973–985)/SetupDoorArms(913–930)；项目 Actor.cs、ActorSprite.cs、ReanimPlayer.cs、PlantZombieActors.cs、LadderComponent.cs、actors.json Z_06/Z_07/Z_22、R105W5M3Probe.cs R123/R124 段、Zombie_ladder.json（28轨）。

## 0. 结论（先给 lead）

**PASS — W5-M3 第二十一轮 数据 / 交互 / 预览席（审定 HEAD 5a9c6eb，首通范围）：新 FAIL = 0。**

- **R124 修复成立（两条路径、双窗、独立真窗）**：fresh seed 2026122516，800×600 与 1280×720-Wide 各 **51 pass / 0 fail**。持梯时仍 ladder=SHIELD(1)、hand/lower=OVER_SHIELD(2)、upper/innerHand2=0；真实 500 破盾后与自然搭梯（AddALadder→DetachShield，placedAt=272）后 **所有 Zombie_outerarm 前缀轨回归 BASE/NORMAL(0)**，梯轨隐藏且 group1 不变。旧 group2 反事实原图差 69/105 与 68/96 px（alphaChanged=0）；**实际 group0 与显式 source-normal 重绘同帧差 0**；分组重置 API 返回 removed=2；8 个后续 Step/爬梯中均未回弹。
- **R123/R122/R121 无回归**：fresh 官方 R105 M3 双窗各 **125/0**（含 R123 持梯 301/423 pin 与 R124 新增 pins）、R93 M2 双窗各 **142/0**（含 R122 对话框几何/预览 Bungee z）、R49 5-1 双窗各 **144/0**（digest 9C054AD5209480E2 len1068 未变）。独立探针补测 R121 同 tick 吃中破盾呈现（未手动 Sync）：同行读真实 Body 为 anim_eat/cursor0/blend20 active，下一 tick blend19，符合 R121。
- R124 守卫只对 ladder 定义（catalog 中仅 Z_22 有 Ladder）生效：独立真窗给 Z_07 (shield1100→0) 与 Z_06 (150→0) 破盾后其 overShieldGroupTracks 仍为2，未被误清；静态 source order / SyncVisualFrame 位置 / ReanimPlayer API 也复核。
- fresh 其余门禁：Core **1999通过/0失败/0跳过**；隔离 validate-data exit0 levels=50 … crossIssues=0；dataaudit **20/0**；capability current；CoordinateGate PASS(205) / LevelIdGate PASS(185)；git diff --check exit0；上轮独立 W5Review19DataProbe 原断言 800 重跑 **26/0**。

## 1. R124 重点复验 — 脱盾/放梯后 outerarm 回0、持梯仍2、像素diff0

### 1.1 源应然与项目实现（已读）

- 源 Zombie.cpp:8833-8843 AttachShield LADDER：ReanimShowPrefix("Zombie_outerarm", RENDER_GROUP_OVER_SHIELD)，再把 Zombie_ladder_1 放 SHIELD。源 8859-8868 DetachShield LADDER（默认分支，无 PVZP_DO_FIX_BUGS）：ReanimShowPrefix("Zombie_outerarm", RENDER_GROUP_NORMAL)。可达入口：DropShield(7546-7605，LADDER 7592-7601→DetachShield) 与放梯成功 AddALadder 的 DetachShield（R105 已证 placedAt=272）。即 **持梯 hand/lower=2；离场后所有 Zombie_outerarm* = NORMAL(0)**；梯轨仍属 SHIELD 但被 depleted 隐藏（源不改其 group）。
- R124 实现：Actor.cs:291 ApplyArmorAppearance() 之后，Actor.cs:297-298 if (State.Definition.Ladder is not null && State.ShieldHealth <= 0) Sprite?.ResetShieldRenderGroupPrefixToNormal("Zombie_outerarm");；ActorSprite.cs:512-514 转发；ReanimPlayer.cs:929-938 从 _shieldTracks 与 _overShieldTracks 用 StartsWith(prefix, OrdinalIgnoreCase) RemoveWhere，removed==0 早退，否则用拷贝 SetShieldGroupTracks 重建。
- 静态独立核（探针 R21D，800 日志 :16-22）：5-3 schema3/cap=true/index43/area5/sub3/roof5；5-x 仅 5-1/5-2/5-3 implemented；pool35/required6/cap10/KERNEL_PULT 在池、COFFEE_BEAN 仅 reward/15 pots；Z22 overShieldGroupTracks 恰 [Zombie_outerarm_hand,Zombie_outerarm_lower]；Zombie_ladder.json 28 轨中 Zombie_outerarm 前缀匹配恰这两条；catalog 里 Ladder 非空仅 Z_22，有 overShield 的仅 Z_06/Z_07/Z_22；Actor.cs 文本 index 顺序 ApplyArmorAppearance()(12356) < guard(12866) < reset(12950)。

### 1.2 独立真窗实测（W5Review21DataProbe，fresh 2026122516，profile Level43/maxSeedIndex34）

800×600 / 1280×720 Wide（viewport1066×600），真窗口 Windows，非 headless，--mute，Engine.TimeScale=0 后显式 Step；**两窗逐项同值**（除像素/坐标）：

| 时刻 | 800×600 实测 | 1280×720 Wide 实测 | 源应然 |
| --- | --- | --- | --- |
| 预览 intro（anim_idle, Shield500, LadderCarrying） | Z_01×6,Z_02×2,Z_22×1；组 ladder1/hand2/lower2/upper0/innerHand2 0/body0；四轨 visible；inline 顺序 upper15<innerHand2 16<ladder17<hand18<lower19 | 同左 | R123 持梯组对 |
| 真实战兵 carrying（anim_ladderwalk, shield500） | 组 1/2/2/0；shield+hand+lower+upper visible；清 over 组前后同帧差 **changed=301** bbox (358,116)..(398,138) alphaChanged=0；恢复 restored 0 | **changed=423** bbox (589,139)..(640,166) alphaChanged=0；restored 0 | R123 pin 不变 |
| 真实 500 破盾（walking Z22；未死） | shield=0/0 carry=False clip=anim_walk；组 **ladder=1, hand=0, lower=0, upper=0, innerHand2=0**；vis ladder=False, hand/lower=True | 同左 | hand/lower→NORMAL0；梯轨 hidden |
| 破盾同帧反事实 | actual(group0) vs **旧 group2 反事实 changed=69** bbox (390,116)..(402,122) alpha0；actual vs **显式 source-normal changed=0**；手调 API removed=2 | 旧 group2 **105** bbox (628,139)..(642,147) alpha0；source-normal 0；removed=2 | 无 over 组差异 |
| 自然搭梯成功（WALL_NUT(2,1)，Z_22 row1 330，真实 Step） | **placedAt=272**, hasLadder=true, useCol=2, climb=true; shield=0/0 carry=False clip=anim_walk；组 **hand=0 lower=0 upper=0**（ladder=1 hidden, hand/lower visible） | 同左 | AddALadder→DetachShield→NORMAL0 |
| 搭梯同帧反事实 | actual vs **旧 group2 68** bbox (301,223)..(312,229) alpha0；actual vs **source-normal 0**；removed=2 | 旧 group2 **96** bbox (521,268)..(535,275) alpha0；source-normal 0；removed=2 | 无 over 组差异 |
| 持续/爬梯 | 破盾后再 8 次 Step+SyncFrame 仍 hand/lower0 ladder1 hidden；搭梯后进入爬梯（alt=16, climb=true）仍 0 | 同左 | DetachShield 后应一直 NORMAL |

- 幂等/不误伤：破盾后再次 ResetShieldRenderGroupPrefixToNormal("Zombie_outerarm") 返回 0，不存在前缀 ("Zombie_no_such_prefix_") 返回 0，组仍 0/1（日志 :247）。
- R123 正式 pin 数值与上轮一致：800 301 / 1280 423（R20 为 301/423）；破盾旧 group2 反事实 69/105 与上轮 69/105 逐项一致（bbox 也相同）；自然搭梯旧 group2 68/96（上轮 67/98；本席 fresh seed 姿态略不同，方向与 alpha0 一致）。
- 死亡隐藏沿用：破盾后 lethal+6 Step，sprite visible=true 但 hand/lower/ladder 三轨 visibility=false（:256）。没有 corpse 残留，组复位未被重新加回。

### 1.3 新角度 / 辅助攻击（本轮新方法）

- **不只看 hand/lower**：断言所有名字以 Zombie_outerarm 开头的轨 TrackRenderGroup==BASE(0)（兼顾 upper/innerHand2 等不同前缀轨道保持 0）。
- **idempotent + 无关前缀**：复位 API 第二次为 0、无关 prefix 不改变组。
- **跨生命周期**：破盾后 8 个 Step+Sync 仍 0；自然搭梯后继续爬梯（altitude 16）仍 0。
- **非 ladder 守卫**：spawn Z_07（盾1100）ApplyDamage 1100 → Shield0 仍 alive clip=anim_walk2，Zombie_outerarm_screendoor 组 2→2；spawn Z_06（盾150）→ Shield0 仍 alive anim_walk，Zombie_paper_hands 组 2→2（:286/:294）。R124 只排除 Ladder-definition，不扫非 ladder 盾。
- **R121 同 tick 不手动 Sync**：真 SUNFLOWER(2,3) + Z_22 row3，EatingActive/anim_laddereat at ateAt=223；bridge.ApplyDamageToActor(handle,500) 调用后**不调用** SyncVisualFrame 直接读真实 Body：clip=anim_eat cursor=0 blend=20 active、pending false、shield0/0 carryfalse、Phase Attacking/EatingActive、EatAnimTime0/EatLast-1、speed .79908895 未变；下一 Step+Sync clip anim_eat cursor.345 EatTime.015 blend19；同时组已 hand/lower0（:279-282）。R121 无回归。

## 2. R123 / R122 / R121 回归（fresh 官方 + 独立）

- **R105 M3 双窗 125/0**：800 runs/w5r21data_r141_m3_800/run.log:734；1280 :734。R123 持梯行 479（组 1/2/2/0，order upper15<shield17<hand18<lower19，四 visible）；R124 放梯行 488 与像素行 492（旧 group2 68/98，actual vs source-normal 0，removed2）；吃中破盾组行 534、像素行 538（旧 group2 87/124，actual vs source-normal 0）。**与 R124 文档两条路径 / 数字一致**。
- **R93 M2 双窗 142/0**：800 runs/w5r21data_r141_m2_800/run.log:3318；1280 :3326。EN WARNING_LAYOUT 在 :199（rect 193,146,413×308；YES 224,374,163×46；NO 400,374,163×46；lines2 maxWidth284；SUN lines3 maxWidth307 block72）；CN warning :913（1280 :920）；R122 Bungee preview top-row pin :2254/:2262 与 seed20261277 pin :1912/:1920 均 PASS。
- **R49 5-1 双窗 144/0**：800 runs/w5r21data_r141_m1_800/run.log:2414、1280 :2414；digest 两窗 :258/:537 均 battle=9C054AD5209480E2 len=1068，未变。
- **上轮独立 data 探针回归（scratch 原文件/原断言不改）**：W5Review19DataProbe 800 单窗重跑 **26/0**，work/w5-m3-review21-data-r141/runs/w5r21d_r19reg_800/run.log:3700（len 891256，SHA256 24AE5B71…）。覆盖 5-1 SUN 警告直确认、5-3 ROOF/SUN 全队列真引擎键、源换行几何、5-1/5-2/5-3 fresh seeds 预览可见子树 z。

## 3. 5-3 数据 / route / Butter / Ladder / 预览

- **数据/route 静态**：见 §1.1；另 5-3 allowedZombies 原数据/重算见 dataaudit 20/0（20 个 budget 全部从 Board.cpp 公式重算无 mismatch，含 LADDER intro@10,19、final missing CONE、spend）。
- **5-3 真实交互到 Battle**：fresh seed 2026122516，6 个真 pointer 选中 [SUNFLOWER,WALL_NUT,KERNEL_PULT,FLOWER_POT,TALL_NUT,PUMPKIN] → 确认 → phase=Battle，WaveCount=20，RoofFlowerPotsPlaced=15，BattleCards=6，music=grazetheroof（800 :233，1280 同）。预览集合 Z_01×6,Z_02×2,Z_22×1（:88），与 allowed 一致、含 LADDER。
- **Butter/KERNEL/Ladder**：fresh 官方 R105 全过（37 条含 R121/Butter 关键词）：KERNEL/BUTTER 真实发射、Rand(4)、伤害20/40、ButterSplat、ApplyButter400、400t 冻结、R117 PLACING 黄油冻结、R121 同 tick 等均在 125/0 内（如 :250-258, :262, :656-657）。Ladder 放置/爬梯/清梯/黄油冻结等旧断言全过。
- **预览**：Z_22 预览持梯仍组 1/2/2/0，四 visible；inline order upper15<inner2 16<ladder17<hand18<lower19；Bungee preview top-row pins 由 R93 验证。

## 4. 本轮 fresh 实跑与证据（本席自跑，不引用作者数字）

入口：work/w5-m3-review21-data-r141/run-official.ps1 → 官方 work/r142-chooser-rerun.ps1（M3/M1）与 work/r142-chooser-rerun-r13data.ps1（M2，前轮同款副本）；run-scratch.ps1 跑独立 scratch 探针；run-validate.ps1 跑隔离 validate/audit/capability。全部 --mute；**官方 runner 日志输出根是 D:/all/项目/DSH工作区/runs/**。官方六跑串行执行，期间无并行真窗。

| 检查 | 结果 | 证据（相对 D:/all/项目/DSH工作区） / 大小 / SHA256 |
| --- | --- | --- |
| R105W5M3Probe 5-3 800×600 | exit0；**125/0**；runs/w5r21data_r141_m3_800/run.log:734 | 136921 B；A56AEF6F4179EB48DBB4006D3EDE66C87E1B36120B7CE575664F9DF1D7C0A16A |
| R105W5M3Probe 5-3 1280×720-Wide | exit0；**125/0**；runs/w5r21data_r141_m3_1280/run.log:734 | 136706 B；9C013A2C638B92FFB6D4D9A2D0A22FDEC441866051AF9D9A727844BF7EA5C6DF |
| R93W5M2Probe 5-2/选卡 800×600 | exit0；**142/0**；runs/w5r21data_r141_m2_800/run.log:3318 | 637441 B；A25378D3047A445F7DF5D054511FCE34F694D7F6295A293245A6541F3B5BDB5F |
| R93W5M2Probe 5-2/选卡 1280×720-Wide | exit0；**142/0**；runs/w5r21data_r141_m2_1280/run.log:3326 | 637843 B；A1E9EA7022DC36B54588E5D706E2AF10ED6FF6324E9C3089F2C616B01FC217ED |
| R49W5M1Probe 5-1 800×600 | exit0；**144/0**；digest 9C054AD5209480E2 len1068；runs/w5r21data_r141_m1_800/run.log:258,537,2414 | 430049 B；DD242B34853618596A879BABC4C4CF9D35403C88B0F43B66FA4511AF48C7E65A |
| R49W5M1Probe 5-1 1280×720-Wide | exit0；**144/0**；同 digest；runs/w5r21data_r141_m1_1280/run.log:258,537,2414 | 430062 B；2F4A7A5F0CD95F6FA0369A1F5038565A5A364B0E15CC15F9876B847F45F54762 |
| 本席 W5Review21DataProbe 800×600 | exit0；**51/0**；work/w5-m3-review21-data-r141/runs/w5r21d_800/run.log:300 | 63601 B；A88D1ADBBDEBFB9B66EE58ED01923718CEDCD2C38DB212839539493C59404109 |
| 本席 W5Review21DataProbe 1280×720-Wide | exit0；**51/0**；.../runs/w5r21d_1280/run.log:300 | 63688 B；89B51B834E878EB5503CA76CA86A50C969D5B21A09B4C5530FF934D57BC800DC |
| 上轮独立 W5Review19DataProbe 800（回归） | exit0；**26/0**；.../runs/w5r21d_r19reg_800/run.log:3700 | 891256 B；24AE5B717B526246EEBCFCD6F7A312E633D2A140E769932933A8D6570FA9462A |
| Core 全量（build 后 --no-build） | exit0；**1999通过 / 0失败 / 0跳过**；work/w5-m3-review21-data-r141/core-full-tests.out:4 | 334 B；EC4D672E4F127B3E90B67B28CD33AFC7E075384332A4B98B51A29483EA54AA2E |
| 隔离 --headless --validate-data | exit0；LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=11 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0；:25 | 13241 B；9D6013109F1F66241EF6F28C353E326F4252A7FBD19F28A5B63BC189AE9F71C2 |
| 独立 5-3 数据重算（前轮同脚本不改断言） | exit0；**good=20 bad=0**；dataaudit.out:21 | 1158 B；D9ED53445A2773BF4D568DA005A48ED3E4D2E9FE19D5EBAC4BC5E5B6728BC15A |
| capability --check | exit0；report is current；capability-check.out:1 | 70 B；C38B88BC34FD2084D876A82CF9EC8EE6F69952106C08BBA9A4FAB8CAB36DF7DB |
| CoordinateGate / LevelIdGate / git diff --check HEAD | PASS（205 files）/ PASS（185 files）/ exit0（空） | coordinategate.out 110 B 8DBEC905…A42F；levelidgate.out 148 B 76579964…D955；diffcheck.out 0 B |

**scratch 探针源** work/w5-m3-review21-data-r141/scratchproj/src/Dev/W5Review21DataProbe.cs（仅 scratch，不进主仓；SHA256 ECA29182…），从 HEAD src 全量复制后仅额外放入本席探针 + 上轮 W5Review19DataProbe 原文件；assets_local 为指向主仓的 junction。800/1280 各 13 张 PNG（battle fresh、preview/carry actual/noOver/restored、after_break actual/old2/source-normal、after_place actual/old2/source-normal）。

## 5. 方法、透明记录与边界

- **新方法**：①全新 seed 2026122516；②新自写探针 W5Review21DataProbe（不沿用作者 R105 的 seed/断言），双窗 51 项；③对 DetachShield 做正向控制（旧 group2 反事实）和应然对照（source-normal 重绘）双向 pin；④prefix 全体枚举 + idempotent/无关前缀；⑤生命周期延长到后续 Step 和爬梯，确认 Sync 不回落；⑥非 ladder over-shield 守卫（Z06/Z07）实测；⑦R121 吃中破盾不手动 Sync 的同 tick/下一 tick 真实 Body 读取；⑧上轮独立探针原断言重跑；⑨fresh 官方六跑 + Core + validate/audit + 两静态门。
- **透明记录（非产品 FAIL）**：预览 anim_idle 清空 over 组产生同帧差 0（与 R20 的 OBS 相同；idle 姿态无手臂/梯子重叠；组/顺序正确，真窗持梯 pin 由战场 anim_ladderwalk 301/423 作正向）。800/1280 两轮探针首跑即 51/0；无首跑探针失败。编译前仅把 scratch 探针中 ActorDefinition 的标识属性由 ActorId 改为 Id（scratch 自身错误，已修后构建 0 error，不涉产品）。官方六跑串行，未并行真窗；无并行焦点/指针干扰重跑。全部 scratch/日志在仓外 D:/all/项目/DSH工作区；仓内只新增本报告（并行 MECH/VISUAL 报告为他人新增，不属本席）。
- **边界/未做**：未改 production/test/data、未 commit；未做完整自然 20 波通关/奖励/存档，未跑 selftest/save-golden；所有 Godot 用 --mute，未听感/录波；未重扫 4-1 之前或第四大关全量；未声称 deferred（§8 第11/12条）已修。

## 6. 最终判定

**PASS — W5-M3 第二十一轮 数据 / 交互 / 预览席（审定 HEAD 5a9c6eb，首通范围）：新 FAIL = 0。** R124 的脱盾（伤害清空）与自然搭梯（AddALadder→DetachShield）两条路径在 800×600 / 1280×720-Wide 真窗独立复验成立：outerarm hand/lower 从 OVER_SHIELD(2) 回到 NORMAL(0)，持梯仍为2，实际 group0 与 source-normal 同帧 0 px diff，旧 group2 反事实 69/105、68/96 px（alphaChanged=0）。R121/R122/R123 无回归，所有 fresh 门禁绿；未发现可计为本轮的新 FAIL，OBS 仅既有 preview idle 且不计。
