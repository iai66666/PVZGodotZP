# W4 独立验证 #12 — 原版等价 / 机制 / 音频派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（fresh 第十二轮，成员 `w4-review12-mechanism`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=609ac93e7c9e99f36452408e9d86e916b810c8c0`（Round24：全 MowDown 类型表 — Balloon/Pogo T DropHead、13 缺类 mowerSquash、armor 先清、类型头臂图）。开工 `git status --porcelain` 为空。
> 只读边界：本席未改 production/test、未 commit；主仓唯一新增为本报告。work-only 独立探针、隔离 profile、日志只在 `D:/all/项目/DSH工作区/work/r12mech/`、`runs/r12mech_*`、`appdata/r12mech_*`。
> 记号：`[S]`=`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`（PvZ-Portable 口径）；`[P]`=本席本轮 fresh 隔离 profile 真窗实跑（`--mute` 的 CueLog/节点状态，不是人耳/波形）；`[W]`=work-only HEAD 副本 `work/r12mech/repo` 新增的独立探针。未运行原版 exe、未新做反编译。

## 0. 结论（先给 lead）

**Round24 指定的 R11-O1/O2（Balloon/Pogo T DropHead、13 缺类 mowerSquash、armor 先清、类型头/臂图）主链经 fresh 双窗 + 独立探针确认：PASS，O1/O2 的两条旧 FAIL 关闭。未发现 Round24 改动引入的新回归 FAIL。**

**但本席新坐实 1 个旧根、此前未披露的音频 FAIL（`M12-01`），与 Round24 声称的“全 MowDown 表”直接相关，整体全量零缺口仍为 NO：**

**M12-01 [FAIL，旧根首次坐实] Z_07 ScreenDoor 带 1100 盾被普通 READY mower 命中于 T 时，端口 CueLog 多播一个 `shield_hit`。**
- [P] 独立真窗 800×600 与 1280×720 -Wide 完全一致：fresh 1-1 row2，Z_07 `hp270 shield1100/type1`，T 状态 `squash=True, Dying, hp0, shield=0/0, kills+1` 都对；但 T 的 CueLog 增量 = **`[mower, mower_splat, shield_hit]`**，源应 `[mower, mower_splat]` 且无 `shield_hit`。B3 是独立探针唯一的 FAIL（双窗 pass=25 fail=1）。
- [S] `Zombie.cpp:8625-8626 MowDown()` 直接 `DropShield(0U); DropHelm(0U);`；盾/盔的显式 Drop 无 foley（`DropShield` 7546-7605、`DropHelm` 7673-7722 内都没有 PlayFoley）；`LawnMower.cpp:173-176 MowZombie` 在非 pool 分支只 `PlayFoley(FOLEY_SPLAT)` 后 `theZombie->MowDown()`。`FOLEY_SHIELD_HIT` 只在 `TakeShieldDamage 7607-7621`（盾类 DOOR/LADDER 且非 DoesntCauseFlash/HitsShieldAndBody）内播；MowDown **不经过 TakeShieldDamage**。
- 端口根因：`src/Actors/ActorSimulation.cs:538-543` 在调用 `actor.ApplyDamage` **之前**用 pre-hit 的 `ShieldHealth>0 / ShieldType==Door` 走 `ArmorFoley.PlaysShieldHit(shieldType, flags) -> host.PlayCue("shield_hit")`（`ArmorRules.cs:92-95`，DOOR/LADDER flags None 为 true）。Round24 的 pre-clear 在更里面的 `ActorInstance.cs:861-875`，此时还没发生，所以音效已经发出。T 后 shield 被清 0，但 cue 无法撤销。
- 复现：`work/r12mech/repo/src/Dev/R12MechanismAuditProbe.cs` B 场景；日志 `runs/r12mech_probe43b/run.log`、`runs/r12mech_probe169w/run.log` 的 B3 FAIL 行与 B_T 行。
- 定级：`shield_hit` 会实际走 foley（shieldhit.ogg 等，CueLog 可听）；属 G3“漏/错音”类产品差异。**round24 前 Z_07 无 mowerSquash、仍走同一 ActorSimulation.ApplyDamage，所以这个 shield_hit 的 cue 早就存在（旧根，不是新回归）**；但此前各轮未披露，本次 Round24 既声明“23 个正常分支行补齐/armor 先清”，此差异现在是全表路径上的一个真实 FAIL，不能给“全类型 MowDown 无缺口”签 PASS。若只按“指定修复项”签，则 O1/O2 指定项 PASS。
- 最小修复方向（只建议，不动代码）：Mower / MowDown 路径（至少 `kind == DamageKind.Mower && Definition.MowerSquash != null`）不要执行 `ArmorFoley.PlaysShieldHit` 的 TakeShieldDamage foley 前置块。另 `Z_22 Ladder` 同根（shield type 3）静态也在该块上，且源 `DetachShield 8859-8877` 的 ladder 分支会 `StartWalkAnim(0)`（PickRandomSpeed+Rand(2)）；Z_22 目前 dataOnly、只在未迁移的 5-x 出现，本席只静态记，不单列新 FAIL。

**旧 FAIL / 未证：** RL11 的 O1/O2 两条已由本轮关闭（见 §2–§3）。`W4_REVIEW11_ALLTYPE_MOWER_R172.md` 自述的其它历史残余（Digger aRenderOffset、normal-death 音时序、完整 50 关矩阵等）本轮未重测，不把它们算新 PASS/新 FAIL。`Z_11/Z_22/Z_27..Z_32` 的 dataOnly 边界仍在（有数据、无 DamageStates，`CompleteMowerSquash 1552` 会 gate 掉 T+51 的 Head/Arm 事件与粒子/cue；文档已披露，不计本轮新 FAIL，但不是“全表可视完成”）。

## 1. 本轮 fresh 实跑（全部本席实跑；非引用作者 PASS 行）

| 检查 | 结果 | 证据（相对 `D:/all/项目/DSH工作区/`） |
| --- | --- | --- |
| 基线 | HEAD `609ac93e…`；开工/收尾主仓 tracked clean | `work/r12mech/status-before.txt`；本会话 |
| Build | `dotnet build PVZGodotZP.sln -c Debug --nologo` → **exit0；0 warning / 0 error** | `work/r12mech/build.log` |
| Core 全量 | **1874 passed / 0 failed / 0 skipped**，exit0（含 Round24 新 5 facts） | `work/r12mech/core.log` |
| R164 BurnReview5 800×600 | **71 PASS / 0 FAIL**，exit0；含新 Scene G | `runs/r12mech_burn43/run.log` |
| R164 BurnReview5 1280×720 -Wide | **71 PASS / 0 FAIL**，exit0 | `runs/r12mech_burn169w/run.log` |
| R131 HitFxLayer 800×600 / 1280×720 wide | **103/0 ×2**，exit0 | `runs/r12mech_hit43/run.log`、`runs/r12mech_hit169w/run.log` |
| AudioRngR45 | **checks=33 failures=0**，exit0 | `runs/r12mech_audio/run.log` |
| FoleyLiveProgressR50 | **checks=20 failures=0**，exit0 | `runs/r12mech_foley/run.log` |
| CoordinateGate | PASS 189 files | `work/r12mech/coordinate.log` |
| LevelIdGate | PASS 170 files | `work/r12mech/levelid.log` |
| capability --check | current | `work/r12mech/capability.log` |
| 独立 `R12MechanismAuditProbe` 800×600 | **25 PASS / 1 FAIL**（唯一 FAIL=B3 `shield_hit`），exit1 | `runs/r12mech_probe43b/run.log` |
| 独立 `R12MechanismAuditProbe` 1280×720 -Wide | **25 PASS / 1 FAIL**（同 B3），exit1；与 43 仅 tag/wide 两行不同 | `runs/r12mech_probe169w/run.log` |

说明：`r12mech_probe43`（首版）为 24 pass/2 fail；第二个 FAIL C3 是本席探针误写“Z03 bucket 盔粒 T+51 仍存活”，实际该粒子 durationTicks=50 已按期过期（日志有 C2 捕获的 `dur50`，T+51 本来应释放），修掉这条夹具断言后在 work-only `R12MechanismAuditProbe.cs` 重编复跑 `r12mech_probe43b` 得 25/1；未改主仓、不是产品 FAIL。`AudioRngR45` 的 stderr 有一条既有的 “reanim 'Coin_silver' no animations … adding anim_all” warning 回溯，但进程 exit0、SUMMARY 33/0（不计 FAIL，属既有资源告警，与本轮无关）。
未本轮重跑：validate-data / 1-1 selftest / golden 30 / R129 / 其余旧探针全集 → 不写 PASS。

## 2. [S] 原版对照 → Round24 实现（逐项）

### 2.1 全 MowDown 类型表枚举（本席 Node 独立复算；`work/r12mech/data-audit.txt`）

- 33 个 zombie 行：**26 行有 mowerSquash / 7 行 null**；null 恰为 `Z_13 ZOMBONI, Z_21 BUNGEE, Z_23 CATAPULT, Z_24 GARGANTUAR, Z_25 IMP, Z_26 BOSS, Z_33 REDEYE`（= 源 8570-8584 两个爆炸特例、8586-8617 puff-by-type、8567 Boss early return）。
- 正常分支 23 行 = Z_01..Z_12(12) + Z_14,Z_16,Z_17,Z_19,Z_22(5) + Z_27..Z_32(6)；与源 `MowDown 8625-8651` 的 23 条可达行一致。
- `git diff HEAD~1` 的 actors.json：只新增 13 行 mowerSquash：`Z_07,Z_08,Z_09,Z_10,Z_11,Z_14,Z_22,Z_27,Z_28,Z_29,Z_30,Z_31,Z_32`；并修改 Z_12/Z_15/Z_17/Z_18/Z_19 的已有 mowerSquash 头/臂 image。无删除行。
- 13 个新增 payload 除 `image/evidence`（Z_10 还改 `headParticle.scale 0.8→0.84`）外与 Z_01 generic 完全相同：frames 8、updateTicks101、duration51、rate8、MOWERED head g0/angle190..220/speed3.3/dur180、arm g0/190..220/3.4/spin-90/emitX30/dur60。与源通用 MOWERED 粒子一致。
- 类型图映射已逐条与 `DropHead 3549-3639` / `DropArm 3828-3877` 对照（均存在真实资产）：Football `ZombieFootballHead`/`Zombie_football_leftarm_hand`；Dancer `ZombieDancerHead`/`Zombie_Jackson_outerarm_hand`；Backup `ZombieBackupDancerHead`(scale .84)/`Zombie_dancer_innerarm_hand`；Bobsled `ZombieBobsledHead`/`Zombie_bobsled_outerarm_hand`；Ladder `ZombieLadderHead`/`Zombie_outerarm_hand`；Snorkel `reanim/Zombie_snorkle_head`；Dolphin `ZombieDolphinRiderHead`/`Zombie_outerarm_hand`；Balloon `ZombieBalloonHead`/`Zombie_outerarm_hand`；Digger `ZombieDiggerHead`/`ZombieDiggerArm`；Pogo arm `Zombie_outerarm_hand`。JACKBOX/POLE/YETI 既有图保持。

### 2.2 R11-O1 Balloon/Pogo T — 已关闭（[P] 独立 F 场景 + 官方 R164）

- `ActorInstance.cs:1494-1499` gate 从 Newspaper 扩到 `NEWSPAPER||BALLOON||POGO` 且 `!HeadDropped`；在 Phase=Dying 之前置 HeadDropped/Pending/Requested；`1501-1502` Pogo Altitude=0。
- `ActorSimulation.cs:638-651`：consume pending → HeadDropped event → DamageStates.SoundCue `zombie_died`(limbs_pop) → PogoBreak(false) 后 **Phase 恢复 Dying**（否则 PogoBreak 的 Walking 会覆盖 squash）。
- `PlantZombieActors.cs:3104-3122`：`typeSpecificMowerHead` 对 Newspaper/Balloon/Pogo 走 `damageStates.HeadParticle` + 全部 `HeadParticleExtras`（extras 也 tick-driven），不走 `MowerSquash.HeadParticle`；headHidePrefixes 含 Balloon 的 `anim_hat`/`hat`（数据）。
- [P] F：fresh 1-1 把 Z_17 正常放飞到落地的 Walking（118 步 pop，Flying=false/head intact）再与 Z_19 一起重叠 READY row2 mower。T：`bal squash=True,HeadDropped=True,ArmDropped=False,phase=Dying`；`pog squash=True,HeadDropped=True,ArmDropped=False,HasObject=False,Altitude=0,phase=Dying`；kills+2；cue 增量 = `mower,mower_splat,zombie_died,mower_splat,zombie_died`（两记 limbs_pop，只有第一只触发 StartMower 的 mower）。T 新节点 5 个：`particles/ZombieBalloonHead.png` g90 a150..185 + `reanim/Zombie_balloon_hat.png` + `propeller`；`particles/ZombiePogoHead.png` g90 a150..185 + `reanim/Zombie_paper_glasses.png`；无 generic g90 ZombieHead、无臂。
- [P] T+50：两者 ticks50/未 remove、ArmDropped=false、5 个 T 头节点都 valid、无额外 cue；T+51：两者 removed ticks51/ArmDropped=true，cues 只 `zombie_died,zombie_died`；新节点恰 2 个 `reanim/Zombie_outerarm_hand.png`（g0,a190,spin-90,dur60）；旧 T 头仍活、无第二头。与 [S] `DropHead 3566-3576`→`UpdateMowered 9293-9301` 一致。官方 R164 Scene G 同样 71/0 双窗（fresh）。

### 2.3 R11-O2 13 缺类 + armor 先清 — 已关闭；但见 §0 M12-01

- `ActorInstance.cs:861-875`：在 generic 扣血前，若 `kind==DamageKind.Mower && Definition.MowerSquash!=null` 无条件清 ShieldHealth/ShieldType、HelmetHealth/HelmetType 并把 suppressed 置 false（对应 `Zombie.cpp:8625-8626 DropShield(0U)/DropHelm(0U)`）。`CompleteMowerSquash 1549-1571` 仍在 DamageStates 非空时 T+51 掉 Head+Arm。
- [P] A 高甲：Z_32 fresh `hp270 helmet2200/type9`（> mower 1800）。READY mower T 后 `squash=True,Dying,hp0,helmet=0/0,kills+1`（若没有 pre-clear，1800 只能把 2200 盔打到 400，不会死/不会 squash）；T+50 ticks50 未 remove，T+51 removed ticks51 Dead。T 的 cue 只有 `mower,mower_splat` 无 shield_hit。★ 这条是 pre-clear 的直接正证据。
- [P] C 盔粒子：Z_03 fresh `helmet1100/type2`；T 后 helmet0/0，`reanim/Zombie_bucket3.png`（ArmorDropParticle_helmet_anim_bucket, g90,a120..180,v2,dur50）已生成；T cue 恰 `mower,mower_splat`；T+51 removed、两个 zombie_died、generic MOWERED Head g0+Arm g0 生成。bucket 粒子 dur50 到 51 已过期（正常）。
- [P] D 类型图：Z_08 fresh `helmet1400/type3`；T 后 helmet0/0，`reanim/Zombie_football_helmet3.png`（ArmorDropParticle_helmet_zombie_football_helmet,g90,dur50）已生成，cue 恰 `mower,mower_splat`；T+50 未掉头/臂；T+51 removed，cues `zombie_died,zombie_died`，新节点恰 `particles/ZombieFootballHead.png`（g0,a190..220,speed3.3,dur180）+ `reanim/Zombie_football_leftarm_hand.png`（g0,spin-90,dur60），无 generic zombies。
- [P] ★ B M12-01：Z_07 fresh `shield1100/type1`；T 的 state 与门 particle（`reanim/Zombie_screendoor3.png`, ArmorDropParticle_shield_anim_screendoor, g30,a120..180,dur40）都对，T+51 moved/两 limb cue 也对；**唯一偏差是 T 的 CueLog 多 `shield_hit`**。详见 §0。Z_07 是 Round24 新增 mowerSquash 的 13 行之一。

### 2.4 为什么 `shield_hit` 是明确的 FAIL（不是“mower 打盾拍击音”）

- `Zombie.cpp:7607-7621 TakeShieldDamage` 的 `PlayFoley(FOLEY_SHIELD_HIT)` gate 只在 **shield 伤害函数** 内；`MowDown` 的 entry 是 `LawnMower::MowZombie` 的直接调用（`LawnMower.cpp:175-176`），无 TakeDamage / TakeShieldDamage，不走该 gate。
- `Zombie.cpp:8625 DropShield(0U)` 的 DOOR 分支 7553-7562 只 `DetachShield() + AddPvzpParticle(PARTICLE_ZOMBIE_DOOR)`；无 foley。`DropHelm` 也无 foley。`FOLEY_SPLAT` 已在 LawnMower::MowZombie 175 播过；`limbs_pop` 只在 T+51 DropHead/DropArm。
- 端口实际值 `[mower,mower_splat,shield_hit]` vs 期望 `[mower,mower_splat]`；对真正走 projectile 的 `TakeShieldDamage` 而言这个 cue 是对的（既有 R131/AudioRng 仍全绿），所以修复不能删 ArmorFoley 函数，只能让 Mower 路径绕过它。`G3` 是“错音/多播一个都算 bug”。

## 3. [P] 独立真窗探针明细（新方法，非照抄官方断言）

- 独立副本：`work/r12mech/repo` 由 `git archive HEAD` 覆盖（`ActorSimulation.cs` SHA-256 与主仓同 4D534548…F79C），只在副本新增 `src/Dev/R12MechanismAuditProbe.cs/.tscn`；runner `work/r12mech/r12probe-rerun.ps1`（project 指向该副本，隔离 APPDATA/LOCALAPPDATA/TEMP/profile，locale en、HD off、非全屏、`Engine.TimeScale=0` + 显式 `rt.Step()`，真实 `LevelScene.tscn 1-1`）。`--mute` 口径下只记录 CueLog / 节点状态。
- 相对作者官方 Scene G 的新增覆盖：高甲 Z_32 2200 的“无 pre-clear 就杀不死”门；Z_03 盔 1100、Z_08 盔 1400 的 armor 先清+盔掉粒子；Z_07 的 T CueLog 精确顺序（作者只数 `zombie_died`，没有检查 shield_hit）；并独立重做 Balloon 落地 fixture（118 tick pop）+ Pogo 同 tick T/T+50/T+51（不引用官方 pass 行）。
- 双重窗结果逐行除 tag/wide 外完全一致（本席 diff 43b vs 169w 的 45 行 R12MECH 日志：仅 DONE/SUMMARY 两行 tag/wide 不同）。
- 结果分布（43b=169w）：25 PASS / 1 FAIL；唯一 FAIL 是 B3（`shield_hit`）。A/B/C/D/F 的核心 state 检查全过。所有日志在 `runs/r12mech_probe43b/run.log` 与 `runs/r12mech_probe169w/run.log`。

## 4. 与官方/作者报告的交叉核对

- `W4_REVIEW11_ALLTYPE_MOWER_R172.md` 枚举/图像表/验证数字与本次 Node 复算一致；官方 R164 新增 Scene G 的断言在本席 fresh 双窗 **71/0 ×2** 也全过（本席未见其断言缺漏之外的问题，见 M12-01）。
- 作者报告未提 M12-01 的 shield_hit；其“所有正常分支行完备”只在 data+state 层面成立，音频仍有此差异。
- RL11-MECH机制轮说 O1/O2 PASS；RL11-DATA 归为 old-open 两条；本轮关闭这两条，新坐实 M12-01（旧根）。
- 既有 R11 文档中 dataOnly/测试残项不是本轮新问题：`Z_11/Z_22/Z_27..Z_32` 的 DamageStates null 导致 `CompleteMowerSquash 1552` 不给 T+51 Head/Arm 事件/粒子/cue（已由上轮 W4_REVIEW11 文档披露），本文只记边界，不混入 Round24 FAIL 计数；Z_22 ladder 的 DetachShield RNG 同属 dataOnly 且未在当前已路由关卡出现。

## 5. 限制 / 未证

1. 音频证据是 `--mute` 的 CueLog / foley 调用路径，不是人耳或波形；未运行 EN 1.0.0.1051 exe、未新反编译。`[S]` 是本地 PvZ-Portable 源。
2. 独立探针只有 en、非全屏、HD off、seed=20261213；43 800×600、169 1280×720 -Wide（visible1066×600）。未跑 1920×1080、zh、全屏、高倍速、PvZ 全 50 关 / 完整自然波次 E2E。R164/R131/Audio/Foley fresh 是用既有 runner 的 en/HD off 配置。
3. 未本轮复跑 validate-data、selftest、golden-30、R129、其余历史探针全集；不把前轮绿当本轮绿。已知旧残余（Digger aRenderOffset、normal-death 音时序、50 关矩阵等）未重测，仍按 open 看待。
4. 本席未改 production/test、未 commit；本席在主仓只新增本文档（另有其他席的 untracked INDEPENDENT_REVIEW12_DATA_R141.md，非本席所写）。work-only 探针调试（初版 C3 夹具误断言）已记录且未进主仓。

## 6. 证据索引（相对 `D:/all/项目/DSH工作区`）

- 基线/构建：`work/r12mech/status-before.txt`、`build.log`、`core.log`、`coordinate.log`、`levelid.log`、`capability.log`。
- 官方 fresh：`runs/r12mech_burn43/run.log`、`runs/r12mech_burn169w/run.log`（71/0×2）；`runs/r12mech_hit43/run.log`、`runs/r12mech_hit169w/run.log`（103/0×2）；`runs/r12mech_audio/run.log`（33/0）；`runs/r12mech_foley/run.log`（20/0）。
- 独立探针：`work/r12mech/repo/src/Dev/R12MechanismAuditProbe.cs/.tscn`（B 151-193、C 194-228、D 229-268、F 269-340、A 341-…；B3 在 line 174）；`work/r12mech/r12probe-rerun.ps1`；`work/r12mech/probe-build.log`、`probe-build2.log`；`runs/r12mech_probe43b/run.log`（25/1，唯一 FAIL B3）、`runs/r12mech_probe169w/run.log`（25/1，B3）。
- 数据复算：`work/r12mech/data-audit.txt`（33 rows, 26 ms / 7 null；ADDED 13；CHANGED 图列表；BASE-DIFF 只 image/scale）。
- [S] 锚点：`Lawn/Zombie.cpp:8565-8652 MowDown`（8625-8626 DropShield/DropHelm、8627-8643 flag/pole/Newspaper/Balloon/Pogo、8645-8651 overlay+DropLoot）、`3514-3699 DropHead`（3550-3576 类型 aEffect，3586-3640 OverrideImage，3698 limbs_pop）、`3828-3883 DropArm`（3830-3877 MOWERED arm+类型图）、`9293-9301 UpdateMowered`、`7546-7605 DropShield`、`7673-7722 DropHelm`、`7607-7621 TakeShieldDamage foley gate`、`Lawn/LawnMower.cpp:145-178 MowZombie / 208-236 ordered loop`。
- 端口锚点：`src/Actors/ActorInstance.cs:861-875`（pre-clear）、`1490-1502`（O1 gate/alt）、`1522-1571`（51 tick complete/DamageStates gate）；`src/Actors/ActorSimulation.cs:538-543`（★M12-01）、`628-658`（mower squash T）、`644-651`（Pogo phase restore）；`src/Actors/ArmorRules.cs:87-95`；`src/Presentation/Actors/PlantZombieActors.cs:3097-3124`（typeSpecificMowerHead/extras）；`src/Presentation/Actors/Actor.cs:475-531`（armor depleted presentation）。
- 输入已读：`docs/FIDELITY_GATES.md`、`docs/USER_BUG_LEDGER_W1_W3.md`（含 §6 V0-V9）、RL11 三份独立报告、`docs/W4_REVIEW11_ALLTYPE_MOWER_R172.md`、`docs/W4_REVIEW10_NEWSPAPER_MOWER_R171.md`、`docs/W4_GOLDEN_RECORD_R141.md`、`docs/W4_LEVEL410_R141.md`（重点章节/尾）、`docs/W4_REVIEW9_ATTACHED_DEATH_MOWER_R170.md`、`docs/W4_REVIEW11_ALLTYPE_MOWER_R172.md` 相关源行。

## 7. 判定

**Round24 指定修复项 R11-O1/O2：PASS（两条 old-open 关闭；官方 R164 71/0×2、独立探针 25/1×2 中除 M12-01 外全 PASS）。本轮 overall：FAIL（1 个旧根、首次坐实的音频 FAIL `M12-01`：Z_07 MowDown T 多播 `shield_hit`），全量零缺口 NO。** 未发现 Round24 代码新引入回归；其他历史残余未复测仍 open。
