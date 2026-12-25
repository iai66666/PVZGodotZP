# W5-M3 第二十六轮独立验证 — 机制 / 音频（R141）

> 验证日期：2026-12-25。验证者：fresh `w5-m3-review26-mech`（只读机制/音频席，未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review26`。
> 项目：`D:/all/项目/PVZGodotZP`；审定 HEAD=`45ed176`（第25轮三席 PASS 后 docs only；实际 production/test 代码仍为 `922ec69`，R127）。开工 `git status --short` 为空；本席未改 production/test/data、未 commit；仓内只新增本文件。
> 范围：只验 **5-3 / 5-2 / 5-1 与近期 R124–R127 改动**，**首通**。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8.11 deferred；磁力吸 Z22 Ladder 按 §8.12 defer 到 M4 前，未修、不声称已修、不计 PASS/FAIL。未重扫 4-1 之前或第四大关旧全量。
> 原版：`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`（下称「源」）。仓外 scratch：`work/w5-m3-review26-mech-r141`（相对 DSH工作区）。

## 0. 结论（先给 lead）

**PASS — W5-M3 第二十六轮机制/音频席（审定 HEAD `45ed176`，production `922ec69`，首通范围）：未发现新的机制/音频 FAIL（新 FAIL=0）。** R127「只有 LADDER 盾实际归零才 DetachShield/StartWalkAnim」经源码、fresh 官方双窗和本席独立边界/组合验证成立；R126/R125/R124/R120 无回归。

| fresh 主仓实跑（本席自跑） | 结果 | 日志 SHA256（长度） |
| --- | --- | --- |
| R105 M3 5-3，800×600 | exit0，**150 pass / 0 fail** | `C91716F49A765BD8BFC0CB39FACE44665297A8A27004634B1FEC84D86A9BBA6B`（168300 B） |
| R105 M3 5-3，1280×720 Wide | exit0，**150/0** | `5E291AB5533B06354B17142A4600B577AC4EFC8F408973ADBA93E06D898004CC`（167956 B） |
| R93 M2 5-2，800×600（locale-neutral，同前口径） | exit0，**142/0** | `DD5A3367BE7C6D71A1AFCFF1D2FD73BAB966B0A69126FC95E2B7851355E41D97`（636618 B） |
| R93 M2 5-2，1280×720 Wide（同上） | exit0，**142/0** | `25A124C0C2747A195024EF5A80B31DBA5884FE91DD05D10F1C5088002BAC76BD`（636634 B） |
| R49 M1 5-1，800×600 | exit0，**144/0**；battle digest `9C054AD5209480E2` len1068 | `765B07C95B93D7D3B12620D3FFCE69E5973AE78DF3BF95024814058ECD137FCA`（429070 B） |
| R49 M1 5-1，1280×720 Wide | exit0，**144/0**；digest 同 800 | `1F01A19DDB68FD7C029E5FFD8D627D9071FCEC997F0A61ABB620BD6B75BE5769`（429276 B） |
| fresh Debug solution build | exit0，0 error / 255 warning（既有 nullable 等） | `FC41C7484B95778932028592B6CF0CE7FF392F2A06EC84E71954E027B1BFD38E`（110317 B） |
| `dotnet test` Core 全量 | exit0，**2001 passed / 0 failed / 0 skipped** | `91C0B18F5383B0F00543CB72C4ABDFD1096FF6E833EEE1A33C33A25369147169`（334 B） |
| CoordinateGate / LevelIdGate | PASS 205 files / PASS 185 files | `work/w5-m3-review26-mech-{coord,levelid}.out` |
| `git diff --check HEAD` | exit0，空 | — |
| **独立 scratch 新角度**，800×600 | exit0，**29 pass / 0 fail** | `EC3DF71A6038780D3EDE698333939DB29BEF0DA4173F3D55EE14F8B943329354`（245383 B） |
| **独立 scratch 新角度**，1280×720 Wide | exit0，**29 pass / 0 fail** | `71A0CC9940F1B53C648EDF5EEAE4A534FA836024E6EA1BE2C679E417CAAB3725`（245145 B） |

- 官方日志：`D:/all/项目/DSH工作区/runs/w5m3r26mech_{m3_800,m3_1280,m2_800,m2_1280,m1_800,m1_1280}/run.log`。命令：`work/r142-chooser-rerun.ps1 -Tag <tag> -Locale en -Resolution <...> [-Wide] -Scene res://src/Dev/{R105W5M3Probe,R49W5M1Probe}.tscn -NoBuild`；M2 用上一轮同口径的 `work/r142-chooser-rerun-r13data.ps1`（仅去掉 `--locale/--lang` 注入，见 §4.2）。build 与 Core 原始输出在 `work/w5-m3-review26-mech-{build,core}.out`。
- 独立 scratch：`work/w5-m3-review26-mech-r141/scratchproj`，从 review25 scratch 克隆；`src` 632 个非生成 .cs/.json 与主仓 SHA256 相同，差别仅 `src/Core/obj` 生成文件与 scratch 自带 W5Review24/25/26 探针；`assets_local` 为指向主仓的 junction，不写生产。新探针源码 `src/Dev/W5Review26M3MechExtra.cs` SHA256 `B6287B496BC0AAC2609CAB4C48E792D704E2DDCDF97AF9452EE34F3755F31235`（21284 B）。runner：`work/r142-review26-m3mech-scratch.ps1`。
- 独立 scratch 日志：`work/w5-m3-review26-mech-r141/runs/w5r26m3_800b/run.log`、`.../w5r26m3_1280b/run.log`。两窗各 29 条 `R24M3 PASS/FAIL/OBS` 行中，除 `W0 real window` 的 visible size（800×600 vs 1066.67×600）外，归一 tag 后 **其余 28 行逐字相同**。

## 1. 审读范围与「新方法」

- 读 `docs/FIDELITY_GATES.md` 全文、`docs/WORLD5_SCOPE.md` §0/§2/§3/§8（含 §8.11、§8.12）；`docs/W5_M3_R105.md`..`R127.md` 逐份读取（仓内无单一 `W5_M3_R105-R127.md` 合并文件，直接读逐轮原文），并读 REVIEW1..25 三席的结论/FAIL 清单、REVIEW25_MECH 全文及 REVIEW24/23 的目标段。工作树只有 docs；本轮生产相对 `922ec69` 无差异（`45ed176` 只是 review25 docs）。
- 前 25 轮已覆盖主路径（R105/R93/R49 官方探针、部分伤整数阈值外的普通值、冻结/吃相/pre-beat 等）。本席不再重复「官方全绿=通过」，改用**独立源码 oracle 的边界及组合**：
  1. **P**：500 盾的精确 `2/3`、`1/3` 整数阈值（333 vs 332、166 vs 165）逐击验证 stage image、flash/recoil、Foley、RNG 与 carry 状态；最后 1 HP 才归零。
  2. **Q**：`HitsShieldAndBody` 先部分扣盾又扣身体，随后用普通命中令盾实际归零但身体存活；核对 suppressed shield_hit、无 recoil、只一次权威 StartWalkAnim。
  3. **S**：`DoesntLeaveBody` 实际破盾——Foley/StartWalkAnim 仍应发生，但掉落粒子必须被抑制（观察真实 `LimbParticleNode` 未新增）。
  4. **T**：`HitsShieldAndBody` 同一次伤害打空盾并打死身体——核对 StartWalkAnim 仍发生、盾归零后 death clip 接管，不因 death 漏掉/重复 RNG 路径。
  5. **U**：**PLACING 过程中**的 R127 新守卫——部分伤不应打断 float32 放梯时钟、放置倒计时、组件所有权和后续 AddALadder/攀爬。
  这些是此前官方 pin 未直接覆盖的组合（P 的精确阈值与 stage image、Q/T 的 HitsShieldAndBody 真实破盾、S 的死亡抗性标志粒子、U 的 PLACING partial），不是重扫旧全量。

## 2. R127 源应然与当前实现复核

### 2.1 源（PvZ-Portable）

- 源 `Lawn/Zombie.cpp:7607-7670` `TakeShieldDamage`：`aDamageActual=min(mShieldHealth,theDamage)`、`mShieldHealth-=aDamageActual`（7624-7627）；**仅 `if (mShieldHealth==0)`（7628）** 才 `DropShield(theDamageFlags)` 并返回。未归零时只做 `GetShieldDamageIndex` 前后比较及 stage image override（7634-7668），不进入 DetachShield/StartWalkAnim。
- 源 `Zombie.cpp:7546-7605` `DropShield`：LADDER 分支调用 `DetachShield()`，非 `DAMAGE_DOESNT_LEAVE_BODY` 时 `AddPvzpParticle(mPosX+31,mPosY+80,PARTICLE_ZOMBIE_LADDER)`。`DetachShield` 8859-8877：outerarm 回 NORMAL、phase NORMAL；`mIsEating` 为 anim_eat LOOP blend20+frame0，否则 `StartWalkAnim(0)`（PickRandomSpeed + Rand(2)，只清零状态不消耗粒子的标志由 DropShield 的 flag 控制）。
- 源 `Zombie.cpp:7977-8004` `TakeDamage`：先 `TakeShieldDamage`；`HitsShieldAndBody` 后把 remaining 恢复为原伤害，继续 Helmet/Body；`DoesntCauseFlash` 抑制 flash/recoil 及 shield_hit Foley（7615-7621）。`GetShieldDamageIndex` 5851-5864：`< max/3`→2，`< max*2/3`→1；500 盾即 <166→2、<333→1。

### 2.2 当前实现（HEAD）

- `src/Actors/ActorSimulation.cs:589-630`：Foley gate 在伤害前（ArmorFoley.PlaysShieldHit），`ladderShieldWasAttached` 捕获 pre-hit 资格（Definition.Ladder、ShieldType=3、ShieldHealth>0、非 Bypass，Mower 特例照旧）；`actor.ApplyDamage` 之后要求 `ShieldHealth<=0 && ShieldType==0 && !wasEatingBeforeShieldDrop` 才调用 `Walker.StartWalkAnim`。即新条件⊆旧条件，只去掉未实际归零的路径，不会新增调用。
- `src/Actors/ActorInstance.cs:1013-1019` 仅做 `min` 减法；`:1051-1098` 只在 `shieldDepleted` 时清 type、清掉 carrying/placing 状态、`WalkHardCutPending=true`；pre-beat fake Attacking(!EatingActive) 才置 `ClearWalkBlendPending`（R126），真 `EatingActive` 才置 `EatRestartPending`（R120）；`:1072-1076` 仅 `wasClimbingLadder` 时保留 climb/ComponentOwnsWalk。`DropShield` 的 shield 归零/掉粒子在 `src/Actors/Actor.cs:556-614` 与 `Actors/ActorSimulation.cs:1096` 等处按数据执行。
- 其他相关近期路径仍在：`src/Presentation/Actors/PlantZombieActors.cs:2196-2212` 在 frozen early return 前消费 EatRestartPending 与 WalkHardCutPending；`:2589-2596` 仅 seek，不抽 RNG；`src/Actors/Actor.cs:289-296` 在 LADDER ShieldHealth<=0 时把 outerarm 前缀从前缀组回 NORMAL（R124）；`src/Actors/LadderComponent.cs:153-255` 的 float32 放梯与 R116 时钟未被 R127 触碰。

### 2.3 官方 fresh 复验

- R105 M3 双窗 **150/0**，其中 R127 的 6 次 partial（20/100/200/60/80/17，累计剩23）+ DoesntCauseFlash 3（余20）pin 均 PASS；R126 的 full500、pre-beat blend0、真 EatingActive R120、butter/IceTrap frozen 四路、2×Z22 mid-climb 500 unfrozen/buttered，以及 R124/R125 groups、R123 pixels、Almanac F 组全部保留 PASS。两窗均无 `R105M3 FAIL`。
- R93 M2 双窗 **142/0**、R49 M1 双窗 **144/0**（91 VALUES/0；battle digest 同 `9C054AD5209480E2` len1068）；官方六跑 exit0、无超时。R105 800日志中仅匹配到一行 PASS 文字含 `ladder-exception` 的 Digger 标签和 SUMMARY 的 `fail=0`，不是失败；R49 的 fail 关键字均来自 PASS 文本/既有负例，无 `R49 FAIL`。

## 3. 独立 scratch 新角度实测（29/0 ×2）

入口为 `src/Dev/W5Review24M3MechProbe.cs` 的 `RunAsync`（scratch 已改为只调用 P/Q/S/T/U）；每场景通过真实 5-3 LevelScene、真实桥 `ApplyDamageToActor`、真实 `Actor.SyncVisualFrame` 与 `AudioDirector`。scratch seed P=2026122601、Q=2026122602、S=2026122603、T=2026122604、U=2026122605；800/1280 用相同 seed。

### 3.1 P — 精确阈值与最终归零（800/1280 同值）

- P0：carrying Z22 `anim_ladderwalk cursor=2.7592072`、shield500/type3、无 override、groups1/2/2/0、AudioDirector 存在。
- P1（全部 7 段 PASS）：从 500 顺序受 Normal 伤 `167→333`（**仍 stage0**）、`1→332 DAMAGE1`、`166→166 still DAMAGE1`、`1→165 DAMAGE2`、`65→100 still2`、`1→99 still2`、`98→1 still2`。每一击均保持 speed/anim/frame/frac/local/delta 不变，`WalkHardCutPending/ClearWalkBlendPending/EatRestartPending=false`，cursor 恒 2.7592072，blend0/false，groups1/2/2/0；`ShieldJustGotShotCounter=25/ShieldRecoilCounter=12`；每击恰一条 `shield_hit`，`AudioDirector.LastFoleyRngHashBefore==命中前hash` 且 `After==当前hash`——board RNG 变化只因 Foley plan，无隐藏 StartWalkAnim。
- P2（最后 1 点）：归零才出现普通速度重掷 `0.79445267→0.3625461`、`anim_walk`、frame0/delta0、`WalkHardCutPending=true`；Foley 后 RNG 继续变化。Sync 后 clip=`anim_walk` cursor0、blend0/false、groups1/0/0/0、ladder 轨隐藏；唯一 cue 仍 `shield_hit`。
- P3：下一 tick 正常走，cursor=0.15739451、X `326.05322→325.8281`、speed 不变、无 blend。
- 结论：stage image 与阈值边界符合源 `GetShieldDamageIndex`；R127 的「不误清 walk」在精确阈值处仍成立，没有把 stage 改图误当成 detach。

### 3.2 Q — HitsShieldAndBody 部分后，普通命中实际归零（身体存活）

- Q1：fresh carrying Z22 被 160 `HitsShieldAndBody` 命中：盾500→340、身体500→340、type3、carrying、仍 Walking；speed0.79141223 及 walk frame/frac/local/clip/cursor2.7486477 全不变；`ShieldJustGotShotCounter=25, ShieldRecoilCounter=0`；**没有 shield_hit**（flag 抑制），cue 列表空，board RNG hash **完全相同**；groups1/2/2/0。
- Q2：随后 340 Normal 将 340 盾打空（身体仍340存活）：shield0/type0、carry false、Phase Walking、alive；速度 `0.79141223→0.27755314`（.23-.37），`anim_walk`、frame0/delta0，`pendingBeforeSync=True→Sync 后消费=false`；唯一 cue `shield_hit`，Foley 后 RNG 继续（StartWalkAnim 2 抽）；Sync 后 clip=`anim_walk` cursor0、blend0/false、groups1/0/0/0。
- 结论：`HitsShieldAndBody` 的部分段不被 R127 误当归零，之后正常伤害打空 340 盾仍正确走 DetachShield。三条官方/历史路径不是靠旧值巧合。

### 3.3 S — DoesntLeaveBody 实际破盾只抑制粒子（800/1280 同值）

- fresh carrying Z22 受 `500 Normal|DoesntLeaveBody`：shield0/type0、carry false；speed `0.8011045→0.33018047`、`anim_walk`、`WalkHardCutPending` preSync=true→postSync=false；`ShieldDropParticleSuppressed=true`；唯一 cue `shield_hit`，RNG 在 Foley 之后变化。
- 记录 Sync 前的所有 `LimbParticleNode` 集合并对照 Sync+1 frame：**newParticles=0**（没有掉落粒子）；clip=`anim_walk` cursor0 blend0/false groups1/0/0/0。即标志只抑制 DropShield 粒子，不抑制 shield_hit Foley 或 DetachShield 的 StartWalkAnim，与源 7592-7601 的 `if (!DoesntLeaveBody)` 仅包住 AddPvzpParticle 一致。

### 3.4 T — HitsShieldAndBody 同时打空盾并致死（death 接管）

- first `160 HitsShieldAndBody` 后 shield340/body340/carrying/alive；
- second `340 HitsShieldAndBody`：shield0/type0/carry false、Health0、`died=true`、Phase Dying、`WalkAnimation=anim_walk`、speed `0.7963807→0.3648405`、`WalkHardCutPending=true`；说明即使本击致死，StartWalkAnim 仍发生（源是在 TakeShieldDamage 内先做，项目在 ApplyDamage 后但 BeginDeath 前做）；伤害 flag 抑制 shield_hit，cue 仅 `[zombie_died, spawn_sun]`（无 shield_hit）；Sync 后 clip=`anim_death`；数值组 ladder=1 hand=0 lower=0 upper=0。T 的死亡呈现 arm tracks 可视=false，**不是 group 回到2**；本席初始把死亡可见性套用了存活 GroupsDetached0，校准后通过（非产品 FAIL）。
- 结论：致死的 full depletion 没有漏掉 DetachShield 的 walk/RNG 语义，也没有在已死亡后重复 detach。

### 3.5 U — PLACING 中途 partial 不打断放梯

- U0：新 Z22 在真实 5-3 对 `(2,0) WALL_NUT` 进入 PLACING：placing=true carrying=true shield500/type3，clip `anim_placeladder` cursor0.22、animTime0.02、animTicks1、rem50、alt0、WalkLocalFrame31.24745、speed0.79790765。
- U1：PLACING 第1 tick 受 100 Normal：shield400/type3、carrying/placing/ComponentOwnsWalk 保持 true、LadderClimbActive false；animTime0.02、animTicks1、rem50、loop false、alt0、speed、WalkLocalFrame、WalkHardCutPending（true→true）全不变；clip 仍 `anim_placeladder` cursor0.22、groups1/2/2/0；唯一 cue shield_hit，且 Foley-only RNG。**没有重新开始 walking，也没有结算放梯**。初始断言误要求 `WalkHardCutPending=false`（placing 起点本来就为 true），改为比较前后相等后通过，非产品 FAIL。
- U2：之后 51 步内 AddALadder(2,0) 成功，LadderClimbActive true、alive、shield0/type0、carry false、已 sawClimb；总 steps=51（与未受伤源时钟一致），未打断/重放或超时。

### 3.6 校准透明记录

首跑 `w5r26m3_800a` 为 25 pass / 4 fail；四条均经逐值核对归为**本席探针断言校准错误**，非产品 FAIL：Q2/S 在 `SyncVisualFrame` **之后**还要求 `WalkHardCutPending=true`，但 R125 契约正是 Sync 消费后清 false（改读 pre-sync 值后 PASS）；T 在死亡后误用存活的 `GroupsDetached0` 可见性要求（死亡 clip 隐藏 hand/lower，数值组仍是0，改为只断言 group 数值后 PASS）；U1 误要求 PLACING 的 `WalkHardCutPending=false`（实际进入 placing 时为 true，部分伤前后相等，修正断言后 PASS）。修正探针后 `800b`/`1280b` 均 **29/0**；原始 `800a` 日志保留作透明记录，不作为产品 FAIL 或 PASS 总量。首轮临时 build error 仅 scratch 新探针缺 `using PVZGodotZP.Presentation.Reanim`，已加 using；不改生产。

## 4. 音频 / RNG 复核

- `TakeShieldDamage` 的 Foley 仍只在 `!DoesntCauseFlash && !HitsShieldAndBody` 且 DOOR/LADDER（`src/Actors/ArmorRules.cs:129-132`）；P（每 partial 都正常）恰一条 `shield_hit`；P1/P2 的 foley hash before/after 逐击吻合；Q1（HitsShieldAndBody）/Q2后遗部分 0 cue、RNG 相同或只余应得 walk 抽；S（DoesntLeaveBody）仍恰一条 shield_hit；T lethal HitsShieldAndBody 不出现 shield_hit，只有死亡/掉阳光系统 cue。U1 PLACING partial 仍 only shield_hit，Foley-only。
- R127 未新增/修改任何音频代码或 cue table；正常/负面 flag 的 shield_hit 顺序（ApplyDamage 之前）未变。独立 scratch 与官方探针均 `--mute`，这里只证 CueLog/时机/RNG，不冒称人耳听感。**未发现新音频 FAIL。**

## 5. 5-2 / 5-1 与历史回归

- 5-2（R93）双窗各 142/0；5-1（R49）双窗各144/0、VALUES 91/0、digest 同前 `9C054AD5209480E2` len1068。R105 5-3 双窗各150/0且 R120/R124/R125/R126 的官方 pins 全保留 PASS。故 R127 对 R124–R126 无回归，5-2/5-1 官方根数据/已验路径无回归。未做5-2/5-1新增机制试探（本轮新法集中在R127边界；5-2/5-1未改动区域只回归）。
- 未重扫4-1之前/第四大关旧全量；未把旧席的 DATA/VISUAL 结论重复计本席新证据。

## 6. 未做 / 证据边界

- 未跑 validate-data / selftest / golden / capability（本轮机制席未自跑，不冒称）；未自然打完整20波/奖励/存档/通关（官方探针已有通关片段但本轮不重新声称完整流程）；未做 HD/全屏第三窗、未做真实听感。
- 独立 scratch 只跑 800×600 与 1280×720 Wide 各一轮；Q/S/T/U 是探针直接调用真实 actor 桥与真实节点，不是自然出波20波的全程录像。P1的7段 partial 与 U2后续51步为真实 runtime Step；结论只覆盖可观测状态/真实呈现 Sync 字段，不代替最终发布 DoD。
- W5 finished-adventure replay 与磁力吸 Z22 Ladder 继续按 SCOPE §8.11/§8.12 deferred，未修、不声称已修、不计 PASS/FAIL。
- 仓内只新增本文件；本席收尾时 `git status --short` 仅显示该未跟踪 docs 文件（若并行 DATA/VISUAL 席新增文件，不属本席）。无 production/test/data 改动、无 commit。

## 7. 最终判定

**PASS — W5-M3 第二十六轮机制 / 音频席（审定 HEAD `45ed176` / production `922ec69`，首通范围）：新 FAIL=0。** 源码对照、fresh 官方双窗/三关探针、fresh build/Core/两静态门和独立 scratch 的阈值/组合新角度（P/Q/S/T/U）均未发现新的机制或音频缺陷；R127 修复成立，无回归。建议 lead 按 FIDELITY_GATES §4 将本席结论纳入本轮三席独立验证。
