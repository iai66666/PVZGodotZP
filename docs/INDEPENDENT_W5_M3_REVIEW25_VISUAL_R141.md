# W5-M3 第二十五轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证日期：2026-12-25。验证者：fresh `w5-m3-review25-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review25`（lead 派工：角度=W5-M3 第二十五轮视觉/坐标/宽屏；报告 `docs/INDEPENDENT_W5_M3_REVIEW25_VISUAL_R141.md`）。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD **`922ec691252e34359c6e1dfa0116ad2b848d38e1`**（`922ec69`，R127）。开工 `git status --short` 为空（落盘前只多出另一席的 `docs/INDEPENDENT_W5_M3_REVIEW25_DATA_R141.md`，本席未触碰）。本席未改 production/test/data、未 commit；仓内只新增本文件。仓外 scratch=`work/w5-m3-review25-visual-r141`（位于 `D:\all\项目\DSH工作区`）；原版对照=`work/pvz_research/_src/PvZ-Portable/src`（下称「源」，真实文件在 `.../src/Lawn/Zombie.cpp`）。
> 已读/核对：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` 的范围 / 5-3 配置 / §8.11 finished replay defer / §8.12 磁力×Z22 Ladder defer；`docs/W5_M3_R127.md`、`W5_M3_R126.md`、`W5_M3_R125.md`、`W5_M3_R124.md` 全文（lead 提到的合并文件 `W5_M3_R105-R127.md` 仓内不存在，按前轮惯例读了逐轮原文）；`docs/INDEPENDENT_W5_M3_REVIEW24_VISUAL_R141.md` 全文；`git show 922ec69` 的 `ActorSimulation.cs` / `R105W5M3Probe.cs` diff 与 `W5M3R127Tests.cs`；当前 `ActorSimulation.cs:589-633`、`ActorInstance.cs:1011-1100`、`PlantZombieActors.cs:2196-2230,2323-2341,2589-2597`、`LadderComponent.cs:153-256`；源 `Lawn/Zombie.cpp:7607-7671,8846-8887`（TakeShieldDamage / DetachShield）。
> 范围：只验 **5-3 / 5-2 / 5-1 / R127 近期改动（R124–R127 回归）**，**首通**。W5 finished replay 与磁力×Z22 Ladder 按 SCOPE defer，未修、未计 PASS/FAIL。未重扫 4-1 之前或第四大关旧全量。

## 0. 结论（先给 lead）

**PASS — W5-M3 第二十五轮 视觉 / 坐标 / 宽屏席（审定 HEAD `922ec69`，首通范围）：本席新 FAIL = 0。**

- **R127 成立（双窗 fresh 新 seed）**：持盾 LADDER Z22 行走时连续 8 次普通部分伤 `1/2/13/20/87/100/175/100`（sum 498，盾 500→2），每次只有 `ShieldHealth` 变；`Speed / WalkAnimation / WalkFrame / WalkFrameCursor / WalkLocalFrame / WalkDeltaX / WalkHardCutPending / ClearWalkBlendPending / EatRestartPending` 全不变；body 仍 `anim_ladderwalk`、cursor 仍 2.7813718 不重置、blend0；groups 仍 1/2/2/0；盾闪 sf25+recoil12（tint 250/255、offset3）与阶段图覆写（277→DAMAGE1、102→DAMAGE2）照旧。普通部分伤每次恰 1 条 `shield_hit`，board RNG 变化恰等 AudioDirector 记录的那一次 Foley 抽（`LastFoleyRngHashBefore==命中前`，`After==命中后当前 hash`）——**没有额外 StartWalkAnim 抽**；`DoesntCauseFlash` 部分伤（2→1）board RNG hash 逐位相同、无 cue。
- **只有实际归零才 detach**：同一条 Z22 最后 1 点（盾1→0）仍立即 `StartWalkAnim`：`shield0/type0/carryfalse`、Phase Walking、`anim_walk` cursor0 blend0 auto=false、pending 消费、wfc0、speed `0.8008344→0.30455312`、RNG 变、groups 1/0/0/0、ladder 隐藏 hand/lower 可见。fresh 500 单次亦同（speed `0.7945648→0.27294743`）。
- **新角度（作者 pin 未覆盖）全过**：持盾部分伤在 **pre-beat fake Attacking**（EatingActive=false，anim_laddereat blend20）、**真 EatingActive**、**PLACING**、**butter / IceTrap 冻结**、**爬已有梯 mid-climb** 下均不 detach、不改 speed/cursor/blend/状态；`HitsShieldAndBody` / `BypassShield` / `DoesntCauseFlash` 三种 flag 部分伤也都不 detach。
- **R126 / R125 / R124 / R120 回归通过**：pre-beat full 500 清假吃 blend→anim_walk cursor0 blend0；冻结 full 立即 `anim_walk cursor0 blend0 auto=false`（5 frozen ticks 保持，解冻前进）；mid-climb full 继续爬→89.60005→Falling→alt0 落地；eating full→`anim_eat cursor0 blend20`→19；持盾部分伤 groups 1/2/2/0，脱盾后 1/0/0/0。
- **5-3 选卡 UI 双窗通过**：真实 LevelScene / 真实 pointer：pool35 含 KERNEL_PULT 无 COFFEE_BEAN，6 选 bank6/no warning，Start→Battle waves20。800 与 1280-Wide 的 chooser 屏幕坐标逐项相同（SUNFLOWER@100,163、WALL_NUT@206,163、TALL_NUT@418,309、PUMPKIN@365,382、KERNEL_PULT@153,455、FLOWER_POT@100,455、START@232,566）；wide rootPos=133、`ContentOffset(1066x600)=133`；两窗 11 条 DIGEST 完全一致。
- **fresh 双窗最终探针全绿**：`w5r25v_800c` **103 pass / 0 fail**、`w5r25v_1280c` **103 pass / 0 fail**（exit0，非 headless，Windows 真窗），各 9 PNG；首跑 `w5r25v_800a` 的 5 FAIL 全是本席探针自身断言错误（§4 已逐条披露并修正），不是产品缺陷。
- **未扩跑项不冒称**：按 lead 收敛指令，本席**未 fresh 跑**官方 R105/R93/R49 六跑、主仓 dotnet build/Core、CoordinateGate/LevelIdGate、selftest/golden/validate/capability（见 §5）。

## 1. 本轮 fresh 实跑（最终证据 800c / 1280c）

| 检查 | 结果 | 证据（相对 `D:\all\项目\DSH工作区\work\w5-m3-review25-visual-r141`）/ 大小 / SHA256 |
| --- | --- | --- |
| 自写 scratch `W5Review25M3VisualProbe` 800×600（`w5r25v_800c`，最终） | exit0；**103 pass / 0 fail**；17.80s；9 PNG | `runs/w5r25v_800c/run.log`；528587 B；`0F356A679E4E7F1CA25FF7DD1872FEB9523A5AED53252C1C875F338F25E7AF01` |
| 同 1280×720-Wide（`w5r25v_1280c`，最终） | exit0；**103 pass / 0 fail**；17.06s；9 PNG | `runs/w5r25v_1280c/run.log`；527406 B；`AD7FFC8850D4F99D92EBD77240C7EDC51248B7DCA81CE3633B9C3EE028F63369` |
| scratch 构建（`dotnet build PVZGodotZP.csproj -c Debug --nologo /clp:ErrorsOnly`） | exit0；**0 errors**，168 warnings；10.39s | `scratch-build.log`；86 B；`4D5FD79B2F96EF71E6645819B4F8F251CA27A525170F8A0CAF668A415D77760C` |
| scratch 探针源码 | 80049 B；`26E66ED13965588B2CF80F1B942233EDF2AEA1238BCC17A43F25C1E23E46B901`；`.tscn` 同目录 | `scratchproj/src/Dev/W5Review25M3VisualProbe.cs` |
| 中间 runs（保留不删） | 800a 92/5（探针自伤）、800b 95/0、1280b 95/0（补 R126 pre-beat full 用例前）；c 前一次 95/0 与最终 103/0 的差=8 条新用例断言 | `runs/w5r25v_800a` / `..._800b` / `..._1280b` |

真窗确认（800c / 1280c 各一行）：`R25V PASS real window (not headless) | display=Windows`；`visible=800x600 / window=800x600` 与 `visible=1066x600 / window=1280x720`；`R25V WINDOW wide=0 visible=800x600 window=800x600 display=Windows` / `wide=1 visible=1066x600 window=1280x720 display=Windows`。两窗最终 META：`exit=0 timedOut=False`（`w5r25v_800c` 17802ms / `w5r25v_1280c` 17061ms）。

- **双窗同 seed 同值**：两窗各 11 条 `R25V DIGEST`（覆盖 shield/type、phase、carrying/placing/climb/own、altitude、x/y、speed、WalkAnimation、WalkFrame、WalkFrameCursor、WalkDeltaX、pending flags、EatingActive、clip、cursor、blend/active、auto、groups、override、`Rng.StateHash()`）逐条字符串**完全相同**（本席用 Node 对比数组，`JSON.stringify` 相等）。
- **UI 屏幕映射**：两窗 `R25V CHOOSERMAP` 一行相同（见 §3）；800c 的 `CHOOSERMAP`/`MAP` 与 1280c 相同，仅 1280c 多 rootPos=133 的屏幕平移（下一节）。
- 运行方式：`run-scratch.ps1` 与 lead 的 `work/r142-chooser-rerun.ps1` 同构（每人 tag 隔离 APPDATA/LOCALAPPDATA/TMP/PVZ_PROFILE_PATH、`--mute`、`--resolution 800x600` 或 `1280x720 --wide=1`），只是 `--path` 指向 scratch 镜像，**不 build 主仓**。scratch 镜像为 HEAD 文件硬链（`src/tests/tools/assets_local` 等）+ 上一轮 visual scratch 的 `.godot` 缓存，另加 `W5Review25M3VisualProbe.{cs,tscn}`；不是主仓变更。

## 2. R127 复验（主项）

### 2.1 源对照与实现

- 源 `Zombie.cpp:7607-7671` `TakeShieldDamage`：先减 `mShieldHealth`；只有 `if (mShieldHealth == 0) { DropShield(theDamageFlags); return aDamageRemaining; }` 才进入 `DropShield` → `DetachShield`（`8846-8887`）；`DetachShield` 的 LADDER 分支设 `PHASE_ZOMBIE_NORMAL`，然后 `if (mIsEating) PlayZombieReanim("anim_eat", LOOP, 20, 0); else StartWalkAnim(0);`。未归零时只做 flash/recoil/foley 与阶段图（DAMAGE1/DAMAGE2）覆写，不改 phase、不动走速/走帧。`DoesntCauseFlash` 跳过 flash 与 recoil/foley；`HitsShieldAndBody` 仍设 flash 但不设 recoil、不播 shield_hit。
- 现实现 `src/Actors/ActorSimulation.cs:619-630`：命中前记 `ladderShieldWasAttached` 资格；`actor.ApplyDamage(...)` 后仅当 `actor.ShieldHealth <= 0 && actor.ShieldType == 0 && !wasEatingBeforeShieldDrop` 才 `WalkerComponent.StartWalkAnim(actor, host)`。`ActorInstance.cs:1013-1052` 只有 `ShieldHealth == 0` 才置 `shieldDepleted` / `ShieldType=0` 并走脱梯分支（`1057-1098`）；部分伤只扣 `ShieldHealth` + `ShieldJustGotShotCounter=25` / `ShieldRecoilCounter=12`（`DoesntCauseFlash` 跳过；`HitsShieldAndBody` 不设 recoil）。
- 本轮全部断言读真实 `ActorInstance` 与 `ReanimPlayer`（clip / cursor / blend / groups / 可见轨 / ShieldTint / ShieldOffsetX / TrackImageOverrides），不只读 state；真窗走真实 `LevelScene` + `SpawnZombieAtForTest` + `IActorCombatBridge.ApplyDamageToActor` + `Actor._Process → SyncVisualFrame` 路径。

### 2.2 持盾行走连续部分伤（`R25PartialWalking`，seed 2026122911，两窗逐字相同）

8 Step 后 pre：`shield=500/3 phase=Walking carry=True placing=False climb=False own=False alt=0 x=326.02148 y=58.49463 speed=0.8008344 walk=anim_ladderwalk wf=2 wfc=0.78137183 wdelta=-0.49732143 hard=False clear=False eatPend=False eating=False clip=anim_ladderwalk cursor=2.7813718 blend=0/False auto=False grp=ladder=1 hand=2 lower=2 upper=0`；四轨全可见。

| 普通部分伤 | 盾 → | 阶段图 override | 逐笔断言 |
| --- | --- | --- | --- |
| 1 | 499 | 空 | ok=True；foley=True |
| 2 | 497 | 空 | ok=True；foley=True |
| 13 | 484 | 空 | ok=True；foley=True |
| 20 | 464 | 空 | ok=True；foley=True |
| 87 | 377 | 空 | ok=True；foley=True |
| 100 | 277 | `IMAGE_REANIM_ZOMBIE_LADDER_1_DAMAGE1` | ok=True；foley=True |
| 175 | 102 | `IMAGE_REANIM_ZOMBIE_LADDER_1_DAMAGE2` | ok=True；foley=True |
| 100 | 2 | `IMAGE_REANIM_ZOMBIE_LADDER_1_DAMAGE2` | ok=True；foley=True |

- 逐笔 ok 条件全满足：`ShieldHealth==500-cum`、`ShieldType==3`、carrying true、placing/climb false、Phase Walking、`!EatingActive`、`Speed==0.8008344`、`WalkAnimation==anim_ladderwalk`、`WalkFrame==2`、`WalkFrameCursor==0.78137183`、`WalkLocalFrame==2.78137183`、`WalkDeltaX==-0.49732143`、`WalkHardCutPending/ClearWalkBlendPending/EatRestartPending==false`、body clip `anim_ladderwalk`、`Cursor==2.7813718`、blend0、active false、auto 同 pre、groups 1/2/2/0 且四轨 visible、x/y 不变、`ShieldJustGotShotCounter==25`、`ShieldRecoilCounter==12`、`JustGotShotCounter==0`、`ShieldOffsetX==3`、`ShieldTint==(0.98039216,0.98039216,0.98039216,1)`、`ShieldAdditiveColor==White`、override 如上表。
- 逐笔 Foley：`AudioDirector.LastFoleyCue=="shield_hit"`、`LastFoleyRngHashBefore==命中前 board hash`、`LastFoleyRngHashAfter==命中后 board hash`、每次 `rt.Audio.CueLog` 恰 +1 且最后一条 `shield_hit`；`cueBefore=8 cueAfter=16 foleyOnly=True`。**即 board RNG 的两笔 delta 全部归属那次 Foley 计划；没有 walk RNG**。
- 闪白过期（真实 Step 时钟，guard=25）：`sf=0 rc=0 tint=(1,1,1,1) off=0`；clip 仍 `anim_ladderwalk`、cursor 已自然前进到 `11.473159`（从 2.7813718 继续，不是 0）。
- `DoesntCauseFlash` 部分伤 1（2→1）：`shield=1/3 sf=0 rc=0 rngSame=True cues=0 cursor=11.473159` 原样、`WalkFrameCursor` / frame / delta 不变、clip 仍 `anim_ladderwalk`、blend0、pending flags false、groups 1/2/2/0。
- **边界最后一击（普通 1，盾1→0）**：`shield=0/0 carry=False phase=Walking walk=anim_walk clip=anim_walk cursor=0 blend=0 active=False auto=False pending=False wfc=0 frame=0 delta=0`；`speed 0.8008344→0.30455312`、`rngChanged=True`、`cues=1`、groups 1/0/0/0、`visLadder=False visHand=True visLower=True`。之后 4 Step：alive、clip==selected `anim_walk`、cursor 0.5288706、blend0、groups 1/0/0/0、无 reattach。→ **实际归零仍完整走 StartWalkAnim(0) 的 detach / RNG / R124 group 复位**。
- 截图 `...R25PartialWalking_01_carrying_pre_partial.png` / `..._02_after_partial_then_full_detach.png`：前者持完整梯；后者 ladder 已离手（可见的是 DropShield 的 ladder 粒子，非附着梯）。

### 2.3 新角度 1 — 三种 routing flag 的部分伤（`R25Flags`，seed 2026122912）

- `HitsShieldAndBody` 20：`shield=480/3 health=480`（盾+身体同时掉）、carrying、Phase Walking、speed `0.8072561`、clip `anim_ladderwalk` cursor `2.803675` 不变、无 pending、groups1/2/2/0；`sf=25 rc=0 bf=25`（源：有 flash、无 recoil）、`tint=0.98039216 off=0`、`cues=0`、`rngSame=True`（HITS_SHIELD_AND_BODY 源不播 foley）。→ **不 detach**。
- 等闪白过期后 `BypassShield` 20：`shield=480/3`（未动）、`health 480→460`、`sf=0 rc=0 bf=25`、`cues=0`、`rngSame=True`、clip `anim_ladderwalk` cursor `11.565159` 不变、speed 不变、groups1/2/2/0。→ **不 detach**。
- 再过闪白后 `DoesntCauseFlash` 20：`shield=460/3 health=460 sf=0 rc=0 bf=0 tint=(1,1,1,1) off=0 cues=0 rngSame=True`、clip `anim_ladderwalk` cursor `20.326649` 不变。→ **不 detach**。

### 2.4 新角度 2 — pre-beat fake Attacking（`R25PartialPreBeat` seed 2026122921 / `R25PreBeatFullDetach` seed 2026122924）

- 在 SUNFLOWER (2,3) 真吃食流程里，`preAt=223` 时 `phase=Attacking eat=False carry=True shield=500 clip=anim_laddereat cursor=0.345 blend=20 active=True auto=False clearPending=False`（假吃，`EatingActive=false`，假吃 blend 仍活跃）。
- **部分伤 25**：`shield=475/3`、`phase=Attacking eat=False`、speed `0.79211044` 不变、`WalkAnimation/WalkFrame/WalkFrameCursor/WalkLocalFrame/WalkDeltaX` 不变、pending 三旗 false；body 仍 `anim_laddereat cursor=0.345 blend=20/True`（**逐位不变**）、groups 1/2/2/0、`shield_hit` cue 1 条。→ **不再像 R127 前那样错切 anim_walk / 清假吃 blend**。
- 随后 4 Step 正常进入真吃：`EatingActive true Phase Attacking shield475/3 carrying clip anim_laddereat`；再 30 Step 仍 steady eating `clip anim_laddereat cursor=12.074994 blend=0/False`。再打完整 475：`anim_eat cursor0 blend20 active auto=false`、`EatRestartPending=False`、`EatAnimTime=0 EatAnimLastTime=-1`、speed 不变、groups1/0/0/0（R120 路径）。
- **R126 回归（不先部分伤）**：`preAt=221` 的 `anim_laddereat cursor=0.345 blend=20/True` 直接 full 500 → `shield0/0 carry=False phase=Walking eat=False walk=anim_walk clip=anim_walk cursor=0 blend=0 active=False auto=False clear=False hard=False`、`speed 0.79984725→0.3115777`、`rngChanged=True`、`cues=1`、groups 1/0/0/0、ladder hidden；3 Step 后 cursor 0.40580177。→ **假吃 blend 清 0 仍成立**。

### 2.5 新角度 3 — 真 EatingActive（`R25PartialEating`，seed 2026122922）

- steady pre：`clip=anim_laddereat cursor=11.729994 eat=0.50999975 blend=0/False eating=True phase=Attacking shield=500/3`。
- 部分伤 20：`shield=480/3 eat=True clip=anim_laddereat cursor=11.729994 eatTime=0.50999975 pend=False speed=0.8052105` 全不变、groups 1/2/2/0、`shield_hit` cue。下一 Step：`clip=anim_laddereat cursor=12.074994 eat=0.52499974 blend=0/False`（吃时钟继续，**不重启 anim_eat / 不出 blend20**）。
- 再打完整 480：`clip=anim_eat cursor=0 blend=20 active=True auto=False`、`EatingActive=true Phase=Attacking`、shield0/0 carryfalse、speed 不变、groups1/0/0/0；下一 Step `blend=19 cursor=0.345`。

### 2.6 新角度 4 — PLACING（`R25PartialPlacing`，seed 2026122923）

- 真 WALL_NUT (2,0) 诱发放梯：`placingAt=224`；+10 Step 后 `placing=True carry=True shield=500/3 clip=anim_placeladder cursor=2.4199996 blend=0 active=False auto=False`、尚未有梯、groups1/2/2/0。
- **部分伤 200**：`shield=300/3 placing=True phase=Walking clip=anim_placeladder cursor=2.4199996 blend=0/False ov=IMAGE_REANIM_ZOMBIE_LADDER_1_DAMAGE1 speed=0.79284644`；speed/WalkAnimation/WalkFrame/WalkFrameCursor/WalkLocalFrame/WalkDeltaX 不变，blend/active 不变，groups1/2/2/0，`shield_hit` cue。`WalkHardCutPending` 在 PLACING 入口置 true 且直到离轨前不被消费（`PlantZombieActors.cs:2329-2341` 先 return），本席按 pre 值相等断言，**不是新增 pending**。→ 不 detach、不打断 placing。
- 继续走到 `placedAt=40` Step 后：`hasLadder=True shield=0/0 carry=False placing=False clip=anim_walk phase=Walking groups=1/0/0/0`。→ 部分伤后照常完成 AddALadder/DetachShield。

### 2.7 新角度 5 — 冻结（butter `R25PartialButterFrozen` seed 2026122931 / IceTrap `R25PartialIceFrozen` seed 2026122932）

- 8 Step 持盾行走 clip `anim_ladderwalk` cursor `2.745041`（butter）/ `2.749535`（Ice）；冻结 counter400、`auto=False`、cursor held。
- **冻结中部分伤 100（不手 Sync，只 `Frames(2)` 的生产 `_Process` Sync）**：`shield=400/3 carry=True Immobilized counter=400 clip=anim_ladderwalk cursor==frozen（2.745041 / 2.749535）auto=False`；speed / WalkAnimation / WalkFrame* / WalkDelta* 不变；pending 三旗 false；groups1/2/2/0 四轨可见；`sf25 rc12 tint=(0.98039216,...) off=3`。
- 5 个 frozen Step：clip/cursor 保持，counter395，shield400 carrying，`sf20 rc7 tint=(0.78431374,...) off=1.75`，**Sync 不改 RNG**。→ 冻结中部分伤不改走路、不打断冻结。
- **冻结中完整 400（盾→0）**：立即 `imm=True shield0/type0 carryfalse clip=anim_walk cursor=0 blend=0 active=False auto=False pending=False wfc=0`、groups1/0/0/0、ladder hidden hand/lower visible、speed `0.7903736→0.26996255`（butter）/ `0.79166776→0.32450372`（Ice）。再 5 frozen Step：clip 保持 `anim_walk` cursor0、counter 390（部分伤阶段已 400→395，再 5 → 390）。解冻（thawGuard=390）后：`alive=True imm=False clip=anim_walk walk=anim_walk cursor=0.11720061 wfc=0.11720061`（butter）/ `0.14087892`（Ice）、groups1/0/0/0、blend0。→ **R125 冻结 detach 立即清 clip 仍成立，且与 R127 部分伤串联成立**。

### 2.8 新角度 6 — 爬已有梯 mid-climb（`R25MidClimbPartial`，seed 2026122942）

- 真 WALL_NUT (2,0) → Z22#1 放梯 `placedAt=275` → 杀 #1（梯与 WALL_NUT 仍活）→ Z22#2 带 500 盾爬已有梯 `climbAt=219` → `alt=6.4000006 cursor=34.171577 clip=anim_ladderwalk speed=0.80995154 shield=500/3 climb=True own=True`。
- **mid-climb 部分伤 200**：`shield=300/3 climb=True own=True falling=False alt=6.4000006→6.4000006`（不变）；clip/cursor/`speed/WalkAnimation/WalkFrame/WalkFrameCursor/WalkDeltaX` 全不变、pending 三旗 false、groups1/2/2/0、`shield_hit` cue。
- 3 Step 后：`alt=8.800001`（继续爬）、climb/own true、shield300/3 carrying、clip `anim_ladderwalk`、未 falling。
- **再完整 300（R126 回归）**：`shield0/0 carry=False climb=True own=True falling=False alt=8.800001→8.800001 clip=anim_walk cursor=0 blend=0 active=False auto=False`、groups1/0/0/0；继续 101 Step 到 `maxAlt=89.60005 sawFalling=True`；fall 90 Step → `alt=0 climb/own=False alive=True x=236.2659→162.55048`；落地 40 Step 后 `phase=Attacking eating=True clip=anim_eat`（正常进食，无悬空 walk）。

### 2.9 其余回归（同批探针，双窗 103 条均含）

| 项 | 结果（800c=1280c） | 证据 |
| --- | --- | --- |
| fresh full 500（`R25FullDetach` seed 2026122941） | `anim_walk cursor0 blend0 auto=False`、wfc0、pending 消费、`speed 0.7945648→0.27294743`、rngChanged、cue1、groups1/0/0/0、visLadder=False/visHand=True/visLower=True；4 Step 后 cursor 0.47398582 | R25FullDetach 行；截图 `..._after_fresh_full_500_detach.png` |
| R124 group reset | 部分伤全程 groups 1/2/2/0；脱盾后 1/0/0/0 且 ladder 隐藏 hand/lower visible | §2.2–2.8 各段；DIGEST |
| R125 frozen detach | 冻结 full 立即 `anim_walk cursor0 blend0 auto=false`、5 frozen tick 保持、解冻后 cursor 前进 | §2.7；DIGEST |
| R126 pre-beat blend 清 0 / mid-climb 续爬 | §2.4 full 500 结果 / §2.8 到顶落地结果 | 同上 |
| R120 eating detach | full → `anim_eat cursor0 blend20 active auto=false`，Next Step blend19；EatingActive/Attacking 保持，speed 不变 | §2.4 尾 / §2.5 |
| Almanac / 其它 5-3 UI | 本轮未重开 Almanac（前轮已核，本轮无相关代码改动）；未重扫全量 | §5 |

## 3. 5-3 选卡 UI 双窗（`R25ChooserUi`，seed 2026122900）

- 真实 `LevelScene` 5-3（profile level43 maxSeed34）：`phase=Chooser ui=Interactive pool=35 hasKernel=True hasCoffee=False`。
- `scene.Position`：800 = (0,0)，`WidescreenLayout.ContentOffset(visible)=（0,0）`；1280-Wide = (133,0)，`ContentOffset(1066x600)=（133,0）`，断言差 <1.01px 通过；battle 开始后 root 仍同值。
- 6 个选卡槽中心 + Start 中心（local + scene.Position → 屏幕逻辑坐标）全在 visible 内：800 `visible=800x600 rootPos=(0,0) startLocal=(232,566) startScreen=(232,566)`；wide `visible=1066x600 rootPos=(133,0) startLocal=(99,566) startScreen=(232,566)`。
- **两窗 `R25V CHOOSERMAP` 逐项相同**：`SUNFLOWER@100.00,163.00 WALL_NUT@206.00,163.00 TALL_NUT@418.00,309.00 PUMPKIN@365.00,382.00 KERNEL_PULT@153.00,455.00 FLOWER_POT@100.00,455.00 START@232.00,566.00`。→ 16:9 未改玩法/UI 屏幕锚点（只有 local 因左移锚点变化）。
- 6 次真实 pointer 点选：`bank=6 selection=[SUNFLOWER,WALL_NUT,TALL_NUT,PUMPKIN,KERNEL_PULT,FLOWER_POT] warningKey=`；真 pointer Start → `phase=Battle waves=20`。截图 `...R25ChooserUi_53_chooser6.png`（800×600 / 1280×720）。
- 附注（不是 FAIL）：chooser preview Z22 的 `node.Position=1056,255` 在两窗相同，`GlobalPosition@800=(676,255)`、`@1280=(942,255)`（差 266=2×133）。这与 `LevelScene.Widescreen.cs:61` 明写「chooser-preview hold 380 → 247 = 380−O」一致：800 相机 380 → 1056−380=676；wide 相机 247 + root 133 → 1056−247+133=942。是 wide 预览镜头重映射，不是玩法坐标漂移。两窗全部 GAME 状态 DIGEST 相同已另行证明。

## 4. 新方法 / 覆盖与证据质量

- **新 seed**：2026122900–2026122942（11 个 case seed），不与 R24 的 2026122800–2852、R23 的 2026122700–2742 或作者 probe seed 重叠；两窗同 seed 同值。
- **新状态角度**（作者 R127 pin 只覆盖 ground walking）：① pre-beat fake Attacking（EatingActive=false，blend20 活跃）部分伤；② 真 EatingActive 部分伤；③ PLACING 部分伤；④ butter 与 IceTrap 冻结部分伤（用生产 `_Process` 同步而非手 Sync）；⑤ 携盾爬已有梯 mid-climb 部分伤再完整 300 到顶落地；⑥ flag 路由矩阵 `HitsShieldAndBody / BypassShield / DoesntCauseFlash`；⑦ 边界 499→1→0、以及 fresh 500 单次。全部通过。
- **视觉逐项**：clip、Cursor、MaxBlendCounter/HasActiveBlend、AutoAdvance、四轨 RenderGroup、IsTrackVisibleNow、ShieldTint/ShieldAdditiveColor/ShieldOffsetX（闪白+recoil 衰减序列 25/12→20/7）、TrackImageOverrides（DAMAGE1/DAMAGE2）与 RNG Foley-attribution（AudioDirector LastFoley*Hash），都是实际真窗读数，不只是 state 断言。
- **对照源**：`Zombie.cpp:7607-7671 / 8846-8887` 逐行确认「只有 mShieldHealth==0 → DropShield → DetachShield → StartWalkAnim/anim_eat」以及 flag 对 flash/recoil/foley 的 gating；项目实现与源一致。
- **探针自伤（完整披露，保留中间 run）**：`w5r25v_800a` = 92 pass / 5 fail，5 条全是本席断言/预期写错，非产品问题：
  1. `R25ChooserUi preview Z22 global == node.Position + rootPos`：我把 `node.Position` 当 stage 坐标；chooser 预览在相机平移下（见 §3 附注），global=676（800）/942（wide），实为 1056−380 / 1056−247+133。删除该假断言，改为只记 `R25V MAP`；屏幕几何由 CHOOSERMAP 与 root 偏移断言承担。
  2. `R25Flags focus: no drift`：把等待闪白过期的 Step 循环后 x/y（308.44）与命中前（325.99）比；位移来自我自己调的 Step，不是伤害。删除该 Check，改 `R25V OBS`。
  3. `R25PartialPlacing` 曾要求 `!WalkHardCutPending`：PLACING 入口 `LadderComponent.cs:252` 置 true，`PlantZombieActors.cs:2329-2341` 在 PLACING 分支 return 前不消费——属既定状态。改与 pre 相等（preHard 保持 true）。
  4. 冻结 complete 后第二个 5 tick 的 counter 我写成 395：其实部分伤阶段已 400→395，再 5 tick → 390；改 390。
  5. 修完上面 4 条得到 `w5r25v_800b` / `w5r25v_1280b` 各 95/0（当时 10 个 case）。随后补了 **R126 pre-beat full 500** 新 case（seed 2026122924，8 条断言）并以新 tag `w5r25v_800c` / `w5r25v_1280c` 重跑最终两窗 **103/0**。
- **只读**：主仓 `git status --short` 开工为空；未改 production/test/data；未 commit。仓内只新增本文件（落盘前另一席的 `docs/INDEPENDENT_W5_M3_REVIEW25_DATA_R141.md` 不是本席写入）。scratch 是 HEAD 的硬链镜像，不是主仓变更。

## 5. 未做 / 不冒称 / 限制

- 按 lead「新范围尽快收敛」，**未 fresh 跑**官方 R105 M3 (`r127c_800` / `r127_final_1280` 150/0)、R93 M2、R49 M1 六跑；未跑主仓 `dotnet build` / Core 2001 / CoordinateGate / LevelIdGate / selftest / golden / validate / capability。作者 `W5_M3_R127.md` 中的这些数字**不是本席证据**，本席唯一 fresh 构建是 scratch 探针工程（0 errors，168 warnings）。
- 未跑自然 20 波完整通关 / 奖励 / 存档；未跑 HD、全屏或 1366 第三窗；全部 Godot 运行带 `--mute`，无实声听感；未重扫 4-1 之前与第四大关旧全量。
- W5 finished replay 与磁力×Z22 Ladder 按 SCOPE §8.11 / §8.12 **deferred**，未修、未计 PASS/FAIL；未声称其已修。
- 未重开 5-3 关内 Almanac（本轮 R127 未改 almanac/overlay 代码；R125 旧轮已核）；未重测非 5-3 关的 UI。
- 未覆盖但非缺陷的空白：`HitsShieldAndBody` / `DoesntCauseFlash` 在「刚好最后一击打空盾」时的 detach 分支未单独另测（普通部分伤→最后一击、fresh 500、冻结/爬梯 full 已覆盖实际归零路径）；`Mower` kill 路径、`Explosion` kind 的 LADDER 部分伤未单独跑（R127 只改条件，不改 kind 分支；源对照该条件同适用于这两条）。
- 本席**没有找到新 FAIL**；按 FIDELITY_GATES §4，最终「连续三遍零问题」仍以 lead 汇总 DATA/MECH/VIS 三席与本轮后续为准。

## 6. 最终判定

**PASS — W5-M3 第二十五轮 视觉 / 坐标 / 宽屏席（审定 HEAD `922ec69`，首通范围）：本席新 FAIL = 0。**

R127「只有实际 full 归零才 DetachShield / StartWalkAnim」经本席 fresh 双窗独立复验成立：普通部分伤 1..499 不 change speed/state/cursor/blend/groups，board RNG 只走预期的那笔 `shield_hit` Foley 计划、`DoesntCauseFlash` 部分伤 RNG hash 逐位相同；最后一击归零仍走完整 `StartWalkAnim(0)` + RNG + R124 group 复位。R126 / R125 / R124 / R120 回归以及 pre-beat / eating / placing / frozen / mid-climb / flag 新角度全过；5-3 chooser UI 双窗（含 16:9 `local+scene.Position → screen`）通过。最终 fresh 证据：`w5r25v_800c` **103/0**、`w5r25v_1280c` **103/0**（exit0，Windows 真窗，各 9 PNG，11 条 DIGEST 两窗完全一致；SHA256 见 §1）。未扩跑项已在 §5 逐条列出，不冒称。
