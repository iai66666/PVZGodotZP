# W4 独立验证 #13 — 原版等价 / 机制 / 音频派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（fresh 第十三轮，成员 `w4-review13-mechanism`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=6d393c4d5b55b9cbce91679734c5df7f0e9afd8e`（Round26：M12-01 mower shield_hit 跳过、Ladder DetachShield RNG、Dancer head z-order）；开工 `git status --porcelain` 仅见另一席的 `docs/INDEPENDENT_REVIEW13_DATA_R141.md`（非本席所写），本席未改 production/test、未 commit；主仓唯一新增为本报告 `docs/INDEPENDENT_REVIEW13_MECHANISM_R141.md`。
> 只读边界：work-only 独立探针副本、脚本、日志只在 `D:/all/项目/DSH工作区/work/r13mech/`、`runs/r13mech_*`、`appdata/r13mech_*`。未运行原版 exe / 未新反编译。
> 记号：`[S]`=`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`（PvZ-Portable 口径）；`[P]`=本席本轮 fresh 隔离 profile 真窗实跑（runner 带 `--mute`，音频只按 CueLog/状态，不是人耳/波形）；`[W]`=只在 work-only HEAD 副本 `work/r13mech/repo` 新增的独立探针 `R13MechanismAuditProbe`；`[D]`=独立解析本仓数据。

## 0. 结论（先给 lead）

**Round26 指定的三项：M12-01 PASS、Ladder RNG PASS（模型/Core+真窗状态）、Dancer head z 的主方向 PASS；但本轮新坐实 2 个产品 FAIL，整体判 FAIL、全量零缺口 NO。**

1. **R13-M01 [FAIL，旧潜伏根，本轮首次坐实] Z_12 Snorkel 在陆地 Walking 被普通 READY mower 命中时，端口直接 `Dead/RemoveRequested`，没有源版的普通 MowDown 51-tick squash。**
   - [S] `Zombie.cpp:8586-8617` puff 表只含 `PHASE_SNORKEL_INTO_POOL`；`PHASE_SNORKEL_WALKING` 落普通分支 `8625-8651`（DropShield/DropHelm → LawnMoweredZombie overlay → `PHASE_ZOMBIE_MOWERED`），`UpdateMowered 9293-9301` 在 T+51 DropHead/DropArm → DieWithLoot。`PlayDeathAnim 8923-8927` 的 Snorkel(Walking/IntoPool)→DieNoLoot 只属于普通死亡，不适用于 MowDown。
   - 端口 `src/Actors/ActorInstance.cs:1071-1084` 把该 `PlayDeathAnim` 特判放进通用 `ApplyDamage` 的 `Health<=0` 块（`mowerKill` 只 gate `968-972` 的 DamageStates 断肢，不 gate 此块）：Mower 1800 致死 Snorkel Walking → `Phase=Dead, RemoveRequested=true` → 回到 `ActorSimulation.cs:639` 的 `actor.BeginMowerSquash()` 因 `RemoveRequested`（`ActorInstance.cs:1480` 的守卫）返回 false，整段 51-tick 压扁被跳过。
   - [P] 独立真窗（1-1 新档 row2，Z_12 原 hp270、phase=Walking、mowerSquash 数据非空，overlap 10px）T 实测：`phase=Dead, squash=False, ticks=0, removed=True, killsDelta=1, cues=[mower,mower_splat], new=[]`；T+51 无任何 head/arm/cue。D0 夹具 PASS，D1/D3 FAIL；800×600 与 1280×720 -Wide 同值（唯一差异 wide 标志）。
   - 可达性：3-3/3-4/3-5/3-7/3-10 等池关 allowed 含 `SNORKEL_ZOMBIE`；池关有陆地行（0/1/4/5），Snorkel 在陆地行走到左缘时即 Walking，普通 mower 可达。不是只 dataOnly 的虚构。Round24 自述“23 普通分支行全补齐”，Z12 是 23 行之一（且 mowerSquash 是 Round24 前已有的旧数据），但此前各轮只做静态/数据枚举，未动态打过 Z12 mower，因此首次坐实。
2. **R13-M02 [FAIL(new)，低/窄；Round26 Dancer z 修复的边角回归] Dancer head 的压缩 z=actor-1=row*10 与 plant 槽同数值；head 生成后在同格新种的植物是更晚 sibling（同 z），Godot 同 z 按树序 → 植物画在 Dancer head 之上；源版 Dancer head 恒高于植物层。**
   - [S] `Zombie.cpp:3539,3558-3561` Dancer DropHead：`aRenderOrder = mRenderOrder - 1`；默认僵尸 mRenderOrder=`303004+row*10000`（`898` + `244-245` offset 4），Dancer head=`303003+row*10000`；植物层=`302000+row*10000`（`ConstEnums.h:976-989`、`Board.cpp:477-483`），**不论植物何时创建都低于 head**。
   - 端口 [P]（1-3 battle，新种 SUNFLOWER）：先种 col4,row2（旧 plant z=20，index=32），再生成 Z_09（actor z=21）并正常致死：`ZombieDancerHead.png` z=20（=actor-1，修复主方向正确），index=34 > 旧 plant 32（旧植物在下，正确）。随后 `TryPlant(SUNFLOWER,col3,row2)` 成功：新 plant z=20=同 head，index=35>34，同 parent `EntityLayer` → **同 z 下后绘制，覆盖 Dancer head**。Z_10 Backup Dancer 对照：actor z=11，head z=12=actor+1（正确，源 3558 只对 ZOMBIE_DANCER）。
   - 作者 `W4_REVIEW12...R173.md` Residuals 已披露“actor-1=row*10 与植物同槽，靠插入序在植物之上”；但该说法只对 head 生成前已存在的植物成立，未覆盖生成后新种植物（`TryPlant` 真的可达，head 寿命 180 tick=1.8s）。源顺序 303003>302000 是严格不等，压缩后 tie 带来新差异。修向需让 Dancer head 在 (plant, 僵尸] 之间严格高于**所有** plant，或改绘制排序（不能仅 actor-1+树序）。

指定修复与全表逐项：M12-01 **PASS**（A 组 7/7）；Ladder RNG **PASS**（B 组 4/4，真窗 StateHash=head；仅 dataOnly 模型）；Dancer z 主方向 **PASS** 但 R13-M02 新 FAIL；Round24 mower 表静态 **PASS（163/0；23/23 普通行 mowerSquash，7 null，图/帧全对）**，动态补充 Z16/Z04/Z05/Z02 过、**Z12 失败**。

## 1. 本轮 fresh 实跑（全部本席实跑）

| 检查 | 结果 | 证据（相对 `D:/all/项目/DSH工作区`） |
| --- | --- | --- |
| 基线 | HEAD `6d393c4d…`；受审文件 SHA-256：ActorSimulation `9654002B…`、PlantZombieActors `822988CA…`；work-only 副本 ActorSimulation hash 与主仓同 | `work/r13mech/head.tar`、本会话；`work/r13mech/repo` |
| Build | `dotnet build PVZGodotZP.sln -c Debug --nologo` → exit0，0 errors | `work/r13mech/build.log` |
| Core 全量 | **1876 passed / 0 failed / 0 skipped**，exit0（含 Round26 新 2 facts） | `work/r13mech/core.log` |
| 官方 R164 800×600 | **72 PASS / 0 FAIL**，exit0，12.3s（含 Scene G shield_hit=0/z-order、Scene H 精确 CueLog） | `runs/r13mech_burn43/run.log`（`R164 BURN SUMMARY … pass=72 fail=0 wide=False`） |
| 官方 R164 1280×720 -Wide | **72 PASS / 0 FAIL**，exit0，11.8s | `runs/r13mech_burn169w/run.log`（同 wide=True） |
| 独立 `R13MechanismAuditProbe` 800×600 | **34 PASS / 3 FAIL**，exit1（C6 + D1/D3 Z12） | `runs/r13mech_probe43b/run.log` |
| 独立 `R13MechanismAuditProbe` 1280×720 -Wide | **34 PASS / 3 FAIL**，exit1；38 条 R13MECH 检查行的 PASS/FAIL/detail 与 43b 逐字相同（仅 SUMMARY 的 wide 标志不同） | `runs/r13mech_probe169w/run.log` |
| 静态全 mower 表 audit（Node） | **163 PASS / 0 FAIL**；33 行=26 mowerSquash+7 null；26 行形状/帧表/头臂图/臂 MOWERED 参数/图存在全对 | `work/r13mech/mower-audit.mjs`、`mower-audit.log` |

说明：独立探针 800 首次运行 `r13mech_probe43` 为 35/2，因其 C6 写成“观察到现象即 PASS”的观察项；本席把 C6 改成发现 FAIL 语义后重编重跑，得到 43b/169w 的 34/3（探针自身语义修正，非产品改动）。未本轮重跑 validate-data / selftest / golden / capability / 两个静态 gate / 其余旧探针全集，不计 PASS（见 §6）。

## 2. Round26 指定修复逐项

### 2.1 M12-01 Z_07 ScreenDoor READY mower shield_hit — PASS

- [S] `Zombie.cpp:8625-8626` MowDown 直接 `DropShield(0U); DropHelm(0U);`；`DropShield 7546-7605`/`DropHelm 7673-7722` 内无 foley；`LawnMower.cpp:173-176` 只 `PlayFoley(FOLEY_SPLAT)` 后 MowDown；`FOLEY_SHIELD_HIT` 只在 `TakeShieldDamage 7607-7621`。端口 `ActorSimulation.cs:541-547`：`normalMowerDrop = kind==Mower && Definition.MowerSquash != null` 并跳过 shield_hit 预播；`ActorInstance.cs:861-875` 的护甲预清仍在伤害算术前。
- [P] A 组 7/7：A1 新 Z_07 `hp270 shield1100/type1`，`ShieldJustGotShotCounter=0, ShieldRecoilCounter=0`；A2 T（overlap 18px）`squash=True phase=Dying hp0 shield=0/0 helmet=0/0 kills+1 notRemoved，两计数器仍 0`；A3 T CueLog **恰 `[mower,mower_splat]`** 无 shield_hit；A4 新节点仅 `reanim/Zombie_screendoor3.png`（armor drop，g30 a120..180 dur40）；A5 T+50 `ticks=50` 未移除无头臂；A6 T+51 removed 51，head=`particles/ZombieHead.png`(g0 a190 v3.3 dur180)+arm=`particles/ZombieArm.png`(g0 spin-90 dur60)，T..T+51 全部 cue = `[mower,mower_splat,zombie_died,zombie_died]`，**全程零 shield_hit**；A7 普通 100 伤害对照：新 Z_07 `shield 1100→1000/type1 alive`，cue `[shield_hit]`，计数器 `25/12`（普通路径未回归）。
- 与官方 R164 Scene H 独立互证：fresh 双窗 72/0，Scene H detail `newCues=[mower,mower_splat]`、Scene G `shield_hit=0, mower_splat=6`。**上轮唯一 FAIL M12-01 关闭。**

### 2.2 Ladder DropShield → DetachShield StartWalkAnim RNG — PASS（dataOnly 模型）

- [S] `DetachShield 8859-8877`：LADDER 先 `mZombiePhase=PHASE_ZOMBIE_NORMAL`；`mIsEating` → `PlayZombieReanim("anim_eat", LOOP, 20, 0.0f)`（无 RNG）；否则 `StartWalkAnim(0)`（`6754-6798`：先 `PickRandomSpeed`=`RandRangeFloat(0.23,0.37)`；普通分支 `Rand(2)`）。`DropShield LADDER 7592-7602` 只在 `DetachShield` 之后加 `PARTICLE_ZOMBIE_LADDER`，无 foley。
- 端口 `ActorSimulation.cs:555-569`：在 `actor.ApplyDamage` 之前捕获 `wasEatingBeforeShieldDrop = Phase==Attacking` 与 `ladderShieldDrop = normalMowerDrop && IsAlive && ShieldType==Ladder`；ApplyDamage 返回后仅 `!wasEating` 调现有 `WalkerComponent.StartWalkAnim`（先于 639 的 mower squash 块/RequestZombieLoot）。
- [P] B 组 4/4（800×600 与 wide 相同数字）：B1 非吃 Z_22 mower → `died squash=True Dying shield=0/0 hp0`；B2 两个同 seed 新 1-1 战斗在 spawn 后 state **同为 `F5346ED0556DFE0D`**；B3 非吃 mower 后 `F5346DD0556DFC5A` == 对照手动 `walker.StartWalkAnim(z,host)` 的 `F5346DD0556DFC5A`（两次 draw 相同）；B4 eating（Phase=Attacking）mower 前后 hash 均为 `F5346ED0556DFE0D`（零 draw）且仍 squash/Dying/shield0/0。与 Round26 Core 两 facts 独立一致。
- 边界（不计路由产品 FAIL）：Z_22 在 actors.json 是 `reanim:null, damageStates:null` 的 dataOnly 行，且只在未迁移 5-x 的 allowedZombies；源 `StartWalkAnim 6756-6758` 在 `aBodyReanim == nullptr` 时会在 PickRandomSpeed **之前** return（零 RNG），而端口 probe 的 Z_22 无 reanim 仍走 WalkerComponent；因当前无任何已路由关卡能生成 Z_22，这只是“模型/Core 证据”，不能算真实对局 PASS，也不据此计 FAIL。若将来实现 Z_22 reanim，这段顺序才成为可达行为。

### 2.3 Dancer DropHead z-order — 主方向 PASS；R13-M02 新 FAIL

- [S] `Zombie.cpp:3558-3561` 只有 `ZOMBIE_DANCER` 把 head local `aRenderOrder` 从 `mRenderOrder+1` 改为 `mRenderOrder-1`；Backup/普通头仍 +1。端口 `PlantZombieActors.cs:3115` `headZIndexOffset = Definition.Dancer != null ? -1 : 1`，`3244` `node.ZIndex = ZIndex + zIndexOffset`。actors.json 只有 Z_09 有顶层 `dancer`（Z_10 是 `backupDancer`）。
- [P] C3/C4/C7：1-3 Z_09 actor z=21，正常致死 head `particles/ZombieDancerHead.png` z=20（actor-1），g90 a150-185 v3.3 dur180；生成时已存在的 col4 SUNFLOWER（z=20,index32）确实在 head 之下（head index34）。Z_10 actor z=11 → head `particles/ZombieBackupDancerHead.png` z=12（actor+1）。官方 R164 Scene G T+51 也断言 dancer=20/21-1、backup=22/21+1、generic=22/21+1（fresh 72/0）。
- **但** head 生成后新种 SUNFLOWER（z=20,index35）在 head（index34）之后 → R13-M02 FAIL，详见 §0.2/§3.2。

## 3. 新 FAIL 详证

### 3.1 R13-M01 Z_12 Snorkel 陆地 Walking 被 mower 误用 PlayDeathAnim 的 DieNoLoot

| 项 | 内容 |
| --- | --- |
| 源证据 | `[S] Zombie.cpp:8565-8652 MowDown`；puff 表 `8586-8617` 的 Snorkel 只有 `PHASE_SNORKEL_INTO_POOL`；Walking 落 `8625-8651` 普通分支（`8645-8650` AddReanimation(LAWN_MOWERED_ZOMBIE)/`mZombiePhase=PHASE_ZOMBIE_MOWERED`，`8651 DropLoot`）；`9293-9301 UpdateMowered` loopCount>0 → DropHead(0)→DropArm(0)→DieWithLoot；`8923-8927 PlayDeathAnim` 的 Snorkel→DieNoLoot 是另一个函数。 |
| 端口根因 | `ActorInstance.cs:1071-1084`（`if (Definition.HasComponent("snorkel") && SnorkelPhase is Walking or IntoPool)` 设 `Phase=Dead; RemoveRequested=true; ImmediateBodyRemoval=true`）位于通用 `Health<=0` 块，仅 `mowerKill`（`968`）gate 了 `972` 的 DamageStates 断肢；`ActorSimulation.cs:639` `BeginMowerSquash` 因 `RemoveRequested`（`ActorInstance.cs:1480`）返回 false。 |
| 独立真窗 1-1 | 新 1-1 row2，Z_12 原 `hp270, phase=Walking, ds=True, mowerSquash != null, z=21, alive`（D0 PASS）；overlap 10px → `rt.Step()` 后 `D_T Z_12 hp=0 shield=0/0 helmet=0/0 phase=Dead squash=False ticks=0 head=False arm=False removed=True alive=False … killsDelta=1 cues=[mower,mower_splat] new=[]`；T+51 `removed=True ticks=0 cuesEnd=[] new=[]`。`LEVEL mower kill`（非 puff kill）证实走的是普通 MowZombie→ApplyDamage。 |
| 期望 | 应 `squash=True, Phase=Dying, ticks=0, not removed`；T+50 `ticks=50`；T+51 removed 51、`zombie_died ×2`、head=`reanim/Zombie_snorkle_head.png`、arm=`particles/ZombieArm.png`（mowerSquash 数据已是此图，只是代码从未到达）。 |
| 复现 | `work/r13mech/repo/src/Dev/R13MechanismAuditProbe.cs` D 段 cases 的 Z_12；`runs/r13mech_probe43b/run.log`、`runs/r13mech_probe169w/run.log` 的 D_PRE/D_T/D_END Z_12 与 D1/D3 FAIL 行。 |
| 定级/建议 | 真实玩法可达（池关陆地行的 Snorkel）。旧潜伏根（Round24 前 Z12 已有 mowerSquash，非 Round26 新回归），但本轮首次真窗坐实，直接推翻“全普通 mower 行行为完整”。最小修向：Snorkel 即时 DieNoLoot 只应在普通死亡（PlayDeathAnim/BeginDeath）路径；`kind==Mower && MowerSquash != null` 时不得进该块（放行到 BeginMowerSquash）。 |

### 3.2 R13-M02 Dancer head z=row*10 与“发生后新种植物”同 z 树序反转

| 项 | 内容 |
| --- | --- |
| 源证据 | `[S] Zombie.cpp:3539` default `aRenderOrder=mRenderOrder+1`，`3558-3561` DANCER 改 `-1`；`898`+`244-245` 默认 mRenderOrder= `row*10000+303004`；`ConstEnums.h:978-989` 植物层 302000、僵尸层 303000；`Board.cpp:477-483`。Dancer head = `row*10000+303003`，恒大于任何该行植物 `row*10000+302000+…`（+squash rising 307000 例外不影响）。 |
| 端口 | `PlantZombieActors.cs:3115,3118,3125-3128`（head+extras 都 -1）→ `3244 node.ZIndex=ZIndex-1`。`ActorRenderOrderRules.cs:47-51`：植物 row*10+0、僵尸 row*10+1。压缩无 (0,1) 间槽，作者选择 tie。 |
| 独立真窗 1-3 | `C_PLANT_OLD ok=True handle=35 z=20 parent=EntityLayer index=32`；`C_HEAD … new=[particles/ZombieDancerHead.png:z20:g90:a150-185:v3.3:dur180:…] headIndex=34`；`C_PLANT_NEW ok=True handle=37 z=20 headValid=True headZ=20 headIndex=34 newIndex=35 sameParent=True` → 同 z 的后续节点。Godot CanvasItem：z 相等按树序绘制，后者（新植物）盖住先者（head）。 |
| 期望/定级 | 低严重度但真实：head 180 tick(1.8s) 内同格新种植物（`rt.TryPlant` 成功、真路径）即现；之前 head=actor+1 不会（新修复带来的窄回归）。修向：让 Dancer head 在植物之上严格排序（例如定义专门 sub-z 槽/以绘制顺序而非同 z tie 实现 actor-1），不能只论证“存在植物在下”。 |
| 复现 | `R13MechanismAuditProbe.cs` C 段（C6）；`runs/r13mech_probe43b/run.log`、`runs/r13mech_probe169w/run.log`。 |

## 4. Round24 “全 mower 表”复核

- 独立 Node 逐字段 audit（`mower-audit.mjs`）：33 行中 26 行有 mowerSquash、7 行 null 恰为 `Z_13,Z_21,Z_23,Z_24,Z_25,Z_26,Z_33`；普通分支 23 行 = `Z_01..Z_12,Z_14,Z_16,Z_17,Z_19,Z_22,Z_27..Z_32`，全部非空；另 3 个 puff-only 行 Z_15/Z_18/Z_20 带未用数据不算错。26 行都 `updateTicks=101,durationTicks=51,rateFps=8,frames=8` 且帧表与 Z_01 逐值相同。
- 头/臂图逐行对源 override（`3549-3639`/`3842-3877`）与 assets 存在：163 PASS / 0 FAIL。包括 Z_05 `ZombiePoleVaulterHead`+`outerarm_hand`、Z_08 Football、Z_09 Dancer、Z_10 Backup、Z_14 Bobsled、Z_22 Ladder、Z_12 `reanim/Zombie_snorkle_head.png`+generic arm、Z_16 `ZombieJackboxArm`、Z_04 全 generic、Z_02/Z_03 全 generic；Z_06 Newspaper 仍由 `typeSpecificMowerHead`/`mowerNewspaperArmOverride` 走 DamageStates 头+paper lower arm。所有 arm 参数 `dur60/spin -90/emitX30/g0/angle190..220`、head MOWERED `g0/angle190..220/v3.3/dur180` 一致；Z_10 head scale .84。
- 本席新增官方 R164 未覆盖实现的独立真窗动态（D 组）：
  - `Z_16 Jackbox` PASS：T squash/Dying/cues [mower,mower_splat]；T+51 head `particles/ZombieHead.png`、arm `particles/ZombieJackboxArm.png`、`zombie_died×2`。
  - `Z_04 Flag` PASS：T `FlagDropped=True` 且新节点 `reanim/Zombie_flag3.png`(g90 a120-160 v2 dur50，源 DropFlag 的 flag particle)；T+51 generic head/arm。
  - `Z_05 PoleVaulter` PASS：T `VaultPoleDropped=True`（源 DropPole）；T+51 `particles/ZombiePoleVaulterHead.png`+`reanim/Zombie_outerarm_hand.png`。
  - `Z_02 Cone` PASS：T helmet 预清 370/1→0/0、新 `reanim/Zombie_cone3.png`(g90 a100-140 v2 dur50 ArmorDropParticle) 与 `[mower,mower_splat]`；T+51 generic head/arm。
  - `Z_12 Snorkel` **D1/D3 FAIL = R13-M01**（上）。
- R164 Scene G 已覆盖 Z07/Z08/Z09/Z10/Balloon(Z17)/Pogo(Z19)，本轮 fresh 72/0×2（未改其断言，仅本席重跑）；R164 之前轮里 Z01/Z06 有覆盖。**未本轮动态覆盖**：Z03（R12 有前轮）、Z14 Bobsled（崩溃后 walker 态夹具复杂）、Z11/Z22/Z27..Z32（dataOnly：`DamageStates:null`，`CompleteMowerSquash` gate 掉 T+51 Head/Arm 事件/粒子/cue；源 DropArm 会掉臂，Zombotany DropHead 还是 ReanimationDie 早退；此为已披露 old-open 边界，不计本轮新 FAIL，也不能算通过）、Z15/Z18/Z20（源码类型恒 puff，不走 mowerSquash）。

## 5. 已关闭/未复测

- 上轮唯一 FAIL **M12-01 关闭**（§2.1）；Round24 两条 old-open O1/O2 仍为关闭。
- 旧残项本轮**未复测、不算 PASS**：dataOnly Z11/Z22/Z27..Z32 的 mower T+51 视觉缺口；Digger aRenderOffset；normal-death 音时序；50 关互动矩阵；旧红/目录漂移（如 AudioRngR45/FoleyLiveProgress 历史上曾红过）；未迁移 5-1..5-10 等。仅引用前轮报告，不背书。
- 15 个实现 normal 行中，已动态覆盖：Z01/Z06（前轮）、Z07-10/Z17/Z19（R164 fresh）、Z16/Z04/Z05/Z02（本轮）、Z12（本轮 FAIL）；Z14 未动态，Z03 仅前轮。

## 6. 新方法 / 限制

**新方法（相对 RL12）**：
1. 从 `git archive HEAD` 重置的 work-only 独立副本（ActorSimulation hash 与主仓一致）写全新 `R13MechanismAuditProbe`（37 个检查），不是复用官方断言或前轮探针；A 场景用 overlap 18px、并加普通伤害对照与 hit counters。
2. 首次动态验证 Round26 的两个只有 Core 的修复：Ladder 用“同 seed 三个 fresh 战斗 + StateHash”真窗比对（非吃==对照 StartWalkAnim、吃==不变）；Dancer 用 1-3 真种 SUNFLOWER（TryPlant，不是伪造节点）做“已有 plant 在下 / head 后新 plant 在上”的双向树序实验，并加 Z_10 Backup +1 对照。
3. 把 Round24 “全表”从 data 枚举推进到独立动态：新增 Z16/Z04/Z05/Z02 四类 mower T/T+51（含 flag/pole/helmet 副作用），从而打到 Z12 Snorkel 的 actual branch（D0 从预状态确认 phase=Walking、mowerSquash data 非空，T 只有 Dead/removed）。
4. 独立 Node 数据 audit（163 checks）逐行对 [S] override 表/资产/帧表，不引用作者结论。

**限制**：
- 音频是 `--mute` 的 CueLog/状态，不是人耳或波形；未运行 EN 1.0.0.1051 exe、未新反编译，[S] 为本地 PvZ-Portable。
- 独立探针只 en、HD off、非全屏、seed=20261213，800×600 与 1280×720 -Wide（visible 1066×600）；两窗检查逐字一致。未跑 zh/1920×1080/HD/全屏/高倍速/自然 20 波 E2E。
- 未跑 validate-data、selftest、golden、capability、CoordinateGate/LevelIdGate，也未跑 R164 之外官方旧探针全集；不能把前轮绿当本轮绿。
- 本轮只新增本报告；`INDEPENDENT_REVIEW13_DATA_R141.md` 为另一席、本席未读未改。work-only 探针初版 r13mech_probe43（35/2）为 C6 观察项语义计数错误，已由 43b/169w 取代。

## 7. 判定

**整体 FAIL（2 个新坐实产品 FAIL）。** Round26 指定三项：M12-01 **PASS**、Ladder RNG **PASS（dataOnly 模型）**、Dancer head actor-1/Backup +1 **PASS**，但 Dancer z 修复产生 **R13-M02** 窄回归；Round24 全 mower 表静态完备、新增动态 Z16/Z04/Z05/Z02 过的同时，**R13-M01** 证实 Z_12 Snorkel 普通 MowDown 仍被旧 Snorkel 即时 DieNoLoot 特判吞掉，全量零缺口 NO。

## 8. 证据索引（相对 `D:/all/项目/DSH工作区`）

- 基线/构建/Core：`work/r13mech/build.log`、`core.log`；`work/r13mech/head.tar`。
- 官方 R164：`runs/r13mech_burn43/run.log`、`runs/r13mech_burn169w/run.log`（各 72/0；Scene H/G 行可检索 `R12-M01`/`z dancer=`）；runner `work/r142-chooser-rerun.ps1`（`-Scene res://src/Dev/R164BurnReview5Probe.tscn -NoBuild`）。
- 独立探针：`work/r13mech/repo/src/Dev/R13MechanismAuditProbe.cs`/`.tscn`（D 段 Z_12、C 段 C6；头 z 在 C3、RNG 在 B）；`work/r13mech/r13probe-rerun.ps1`；`work/r13mech/probe-build.log`、`probe-build2.log`；`runs/r13mech_probe43b/run.log`、`runs/r13mech_probe169w/run.log`（34/3×2，FAIL=C6/D1/D3，Z_12 三行见 `D_PRE/D_T/D_END Z_12`）。
- 数据 audit：`work/r13mech/mower-audit.mjs`、`mower-audit.log`（163 PASS / 0 FAIL / SUMMARY fail=0 ms=26 normal=23）。
- 源码锚点（主仓）：`src/Actors/ActorSimulation.cs:541,543,559-569,572,639`；`src/Actors/ActorInstance.cs:861-875,968-972,1071-1084,1478-1509`；`src/Actors/SnorkelComponent.cs:164-197`；`src/Actors/CombatDamage.cs:140-143`；`src/Level/LevelRuntime.Mowers.cs:420-444`；`src/Presentation/Actors/PlantZombieActors.cs:3115-3128,3186-3244`；`src/Actors/ActorRenderOrderRules.cs:47-51`。
- [S] 锚点：`Lawn/Zombie.cpp:244-245,898,1170-1232,6754-6798,7546-7722,8565-8652,8859-8877,8907-8927,9293-9301,3507-3699,3828-3883`；`src/ConstEnums.h:976-989`；`Lawn/Board.cpp:477-483`；`Lawn/LawnMower.cpp:145-178,208-236`。
- 已读：`docs/FIDELITY_GATES.md` 全文；`docs/USER_BUG_LEDGER_W1_W3.md` 全文（含 §6 V0–V9）；`docs/INDEPENDENT_REVIEW12_MECHANISM_R141.md` 全文，RL12 VISUAL/DATA §0–§3；前 1–12 轮机制报告 §0 结论全抽取 + 12 份 DATA/VISUAL §0 结论抽取；`docs/W4_REVIEW12_MOWER_CUE_ZORDER_R173.md`、`docs/W4_REVIEW11_ALLTYPE_MOWER_R172.md`、`docs/W4_GOLDEN_RECORD_R141.md` 全文；`docs/W4_LEVEL410_R141.md` 开头与末尾 §8–§10 重点节；本轮 `git show HEAD` production/probe/test diff。
