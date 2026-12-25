# W5-M3 第二十四轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m3-review24-data`（未参与 W5-M3 制作；只读数据 / 交互 / 预览席）。Timeline：`tree=tree-e9fc03cd373e4dd5`；`task=w5-m3-review24`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`1d0b72d675523ba88828e5fca51bab7daa12e14b`（`1d0b72d`，R126）。开工 `git status --short` 为空；本席未改 production/test/data、未 commit，仓内只新增本文件。
> 证据根=`D:\all\项目\DSH工作区`（下文相对路径默认此根）；本轮工作目录=`work\w5-m3-review24-data-r141`；原版源=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 范围：只验 **5-3 / 5-2 / 5-1 / R120–R126 近期改动**，**首通**。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8.11、磁力吸 Z22 Ladder 按 §8.12 **deferred 到 M4 前**，不阻断 M3、不计 PASS/FAIL、未声称已修。未重扫 4-1 之前或第四大关旧全量。
> 已读：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` 范围 / §8.11 / §8.12；`docs/W5_M3_R105.md`–`W5_M3_R126.md` 逐轮原文（未找到题述合并文件 `W5_M3_R105-R126.md`）；`INDEPENDENT_W5_M3_REVIEW1..23_{DATA,MECH,VISUAL}_R141.md` 的结论与 FAIL 表（REVIEW23 三席全文及 R22/R23 相关段）。现场重读源 `Zombie.cpp:4404-4433,6722-6739,6754-6797,8846-8887` 及项目 `ActorInstance.cs`、`ActorSimulation.cs`、`WalkerComponent.cs`、`LadderComponent.cs`、`PlantZombieActors.cs`。

## 0. 结论（先给 lead）

**PASS — W5-M3 第二十四轮 数据 / 交互 / 预览席（审定 HEAD `1d0b72d`，首通范围）：未确认新的产品级 FAIL，新 FAIL = 0。**

- R126 两项修正在本席 fresh 官方双窗 **148/0 ×2** 与独立真窗、实际自动 Sync 的 scratch **96/0 ×2**（800×600 / 1280×720-Wide）中成立：
  1. **pre-beat 假吃离场清 blend**：unfrozen 与 butter-frozen 的 fake `anim_laddereat` 均从 pre `blend20/True` 硬切到普通 `anim_walk` cursor0 **`blend0/False`**；R120 真吃食保护未被抢走，仍 `anim_eat` cursor0 **`blend20/True` → 19…0**。
  2. **携盾爬已有梯中途破盾继续爬**：unfrozen 与 butter-frozen 均保持 `LadderClimbActive=true / ComponentOwnsWalk=true / Falling=false`、盾清0、carry 清false；官方完整跑到 `maxAlt=89.60005 → Falling → finalAlt=0 / alive=true`，无悬停走。
- 其它 fresh 回归：R93 5-2 双窗各 **142/0**；R49 5-1 双窗各 **144/0**，VALUES 各 **91/0**（digest 口径同前）。R126 仅改 `src/Actors/ActorInstance.cs` 生产代码与 R105 探针/文档，未改 `src/Data`；5-3 的 route / 35 卡池 / chooser / preview 仍由 R105 148 项覆盖。
- 本席结论只代表数据 / 交互 / 预览角度本轮范围，不代替另两席或发布 DoD。按 lead 收敛要求，未另跑 Core / CoordinateGate / LevelIdGate / validate-data / selftest / save-golden（不算本轮 PASS 证据）；详见 §5。

## 1. R126 改动与源应然

`git show --stat HEAD`：仅 `src/Actors/ActorInstance.cs`（+22/-2 量级）、`src/Dev/R105W5M3Probe.cs`（增 blend 断言与 E/2-Z22 夹）、`docs/W5_M3_R125/126.md`。本席现场读关键点：
- `src/Actors/ActorInstance.cs:1057-1097`：LADDER `shieldDepleted` 先记 `wasClimbingLadder = LadderClimbActive`；仅 `!wasClimbingLadder` 清 `LadderClimbActive/ComponentOwnsWalk`。真实 `EatingActive` 仍走 `EatRestartPending=true`（1079-1086）；仅非吃食的 `Phase==Attacking` fake pose 置 `ClearWalkBlendPending=true` 后回 `Walking`（1088-1096）。
- `src/Presentation/Actors/PlantZombieActors.cs:2201-2212,2589-2597`：R120 `ConsumePendingEatRestart` 仍在 frozen 前；R125/R126 `ConsumePendingDetachWalkRestart` 对 `WalkHardCutPending && Ladder && ShieldHealth<=0 && Phase==Walking && !LadderPlacing && !EatingActive` 用 `SeekWalkFrame(State.WalkAnimation, State.WalkLocalFrame, 0, State.ClearWalkBlendPending)` 消费，非吃 fake pose 现在 clear=true。
- `src/Actors/ActorSimulation.cs:611-626`：捕获 `EatingActive`；LADDER 盾破且非真吃食后调用 `StartWalkAnim(0)`（重掷普通速度 + `Rand(2)` 选 `anim_walk/anim_walk2`）。R126 保留 climbing owning 后，`WalkerComponent.cs:175-183,1131-1138` 的 `AdvanceClimbGait` 继续用新 walk。
- 源 `Lawn/Zombie.cpp:8846-8877` `DetachShield`：LADDER 仅恢复 outerarm group、置 `PHASE_ZOMBIE_NORMAL`，`mIsEating` 才 `PlayZombieReanim("anim_eat", LOOP, 20, 0)`，否则 `StartWalkAnim(0)`；**全文未动 `mZombieHeight/mAltitude/mUseLadderCol`**。
- 源 `Zombie.cpp:4404-4433` `UpdateClimbingLadder`：每 tick `mAltitude += 0.8`、速度<0.5 时 `mPosX -= 0.5`，到 `>=90` 置 `HEIGHT_FALLING`；`4435-4437` `UpdateActions` 先按 `mZombieHeight==HEIGHT_UP_LADDER` 调它。故中途脱盾后仍须爬完/下落，只是 clip 由 `StartWalkAnim(0)` 换成普通 walk、blend0。
- 源 `Zombie.cpp:6722-6735` 只有 `StartEating` 置 `mIsEating=true` 并 Play `anim_laddereat`（20 blend）；`6754-6797` `StartWalkAnim(theBlendTime)` 走 `Rand(2)`/`PlayZombieReanim(...,theBlendTime,0)`，blend0 不新开混合。因此 pre-beat fake pose 离场应硬切到普通 walk、不保留假吃 blend；真实吃食脱盾的 `anim_eat` blend20 必须保留。

## 2. fresh 官方真窗 / 双窗

全部为 2026-12-25 本席自跑（真实 Godot 4.8 mono 窗口，`--mute`）。首个 R105 800 跑含 fresh build：`dotnet build PVZGodotZP.sln -c Debug` exit0，**0 error / 255 warning**；其后五跑 `-NoBuild` 复用同一 Debug DLL。M2 使用 locale-neutral 副本（不传 `--locale`，避免 CN 段假 FAIL），与 R23 同口径。

| 探针 / 窗口 | 结果 | 日志（相对 `D:\all\项目\DSH工作区`） | 字节 / SHA256 |
| --- | --- | --- | --- |
| R105 M3 5-3 800×600（`-Locale en -Scene res://src/Dev/R105W5M3Probe.tscn`） | exit0 **148 pass / 0 fail**，SUMMARY `:882` | `runs\w5r24data_m3_800\run.log` | 161101 / `6335363DC115672D9756A2E735A14AA88177647548AD97EDAF14C78EA854C5A6` |
| R105 M3 5-3 1280×720-Wide（`-Wide -NoBuild`） | exit0 **148/0**，`:882` | `runs\w5r24data_m3_1280\run.log` | 161215 / `0B75D0A41AB5DD9702BD960FC84751A9B1936563B75DF87B25C068B909C4647D` |
| R93 M2 5-2 800×600（locale-neutral） | exit0 **142/0**，`:3318` | `runs\w5r24data_m2_800\run.log` | 634855 / `13AC47AC580B065D4FDAD3E3DF13F22D1C1BEEAD84A786E59A5C0AA84A3488C4` |
| R93 M2 5-2 1280×720-Wide | exit0 **142/0**，`:3326` | `runs\w5r24data_m2_1280\run.log` | 635054 / `C601BD6C211EDB6B9254DAEA31199AAD4A517BC33D93C7BF905A5EB5AF242B0F` |
| R49 M1 5-1 800×600 | exit0 **144/0**，`:2414`；VALUES **91/0** `:536` | `runs\w5r24data_m1_800\run.log` | 428739 / `D7303D9AB2BDDF67079CE5DBAFF4800E918B3D3D89CF469A0D4440EEB2038BF8` |
| R49 M1 5-1 1280×720-Wide | exit0 **144/0**，`:2414`；VALUES **91/0** `:536` | `runs\w5r24data_m1_1280\run.log` | 428750 / `FC868605EF410995FE58C58D5FE52344A7EBBE3AC18898560016C2BEA06A93A2` |

fresh build 日志：`runs\w5r24data_m3_800\build.log`，86 B，SHA `E11AB2E57C0EF5DC546DDB8F0687B2251F4E294FC4738A0A3CE5B3BA842EB67B`，末行 `0 个错误`。

R49 双窗 VALUES 同值：`potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`。

## 3. 重点复验 A — pre-beat fake blend 清 0，且 R120 真吃 blend 保护仍在

### 3.1 官方双窗读数（800 行号；1280 同号同值）

| 场景 / 位置 | 实测 | 判 |
| --- | --- | --- |
| R126 E unfrozen pre-beat：800 `run.log:855-856`（1280 `:855-856`） | pre `anim_laddereat` **blend=20/True**、EatingActive=false、butter0；`ApplyDamage500` 后 immediate：`clip=anim_walk cursor=0 blend=0/False auto=False nextClip=anim_walk nextBlend=0/False`，Phase Walking、无 EatRestartPending、groups1/0/0/0，guard=224 | **PASS** |
| R125 D butter-frozen pre-beat（R126 增加 blend pin）：`:843` | pre `anim_laddereat cursor=.345`，旧 fake blend20 active → immediate `anim_walk cursor0 blend=0/False auto=False`，5 frozen Step 后仍 0/false，groups1/0/0/0 | **PASS** |
| R120/R121 真吃食 + 同 tick butter：`:778,780`（1280 同号） | pre `anim_laddereat cursor=11.039995 blend=0/False eat=.47999978 preEating=True speed=.7989189`；`ApplyDamage500` immediate Sync 即 `anim_eat cursor0 blend20/True`；同 tick `ApplyButter` 后仍 **blend20/True**（未二次扣）；frozen `k1=19A,k2=18A,k18=2A,k19=1A,k20=0,k30=0,k399=0`；k400 thaw `blend0`、仍 `anim_eat`/counter0；speed 不变 | **PASS** |
| R121 真吃食无 butter：`:806` | damage 当 tick immediate `anim_eat cursor0 blend20/True`；t1 `cursor=.345 EatTime=.015 blend19/True`；t2 `blend18`；speed `.79075897` 前后不变 | **PASS** |

关键点：R126 的 `ClearWalkBlendPending=true` 只在 `else`（`!EatingActive`）里的 `Phase==Attacking` 分支写（`ActorInstance.cs:1088-1096`）；真吃食 `EatingActive=true` 在 1079-1086 走 `EatRestartPending` 后提前结束，不会误清 R120 blend20。官方 fresh 的上述两组相反断言同时通过，是本轮与 R23 的区别。

### 3.2 独立真窗、实际 `_Process` 自动 Sync（本席新角度）

把 R23 视觉席在仓外的 scratch 真窗探针复制到本席目录，重命名 `W5Review24DataProbe`，`src` 从当前 HEAD `1d0b72d` 镜像，只在**仓外探针**改输出前缀并修正其 1280 本地坐标/visible-rect 的已知自测错误（加 `scene.GlobalPosition.X`）；无任何主仓/断言 oracle 改写。真实 `LevelScene` → 真实 pointer 六卡 chooser → Battle，等 `await Frames(2)` 让 `Actor._Process` 自动 `SyncVisualFrame`（**不手调 Sync**）。

| 场景（种子） | 800 日志行（1280 同号同值） | 实测 | 判 |
| --- | --- | --- | --- |
| R23PreBeatUnfrozen（2026122741；fresh HEAD） | `...\w5r24d_scratch_800\run.log:1525-1528` | pre `anim_laddereat cursor.345 blend20/True EatingActive=false` → automatic Sync 后 `clip=anim_walk cursor0 blend0/False auto=False clearPending=false pending=false groups1/0/0/0 shield0 carryfalse PhaseWalking` | **PASS** |
| R23PreBeatButtered（2026122742） | `:1736-1740` | pre blend20/True；黄油冻住后伤害，自动 Sync 即 `anim_walk cursor0 blend0/False auto=False imm=True groups1/0/0/0`；仍 true 的只读旧 oracle 通过 | **PASS** |
| R23 frozen walking / IceTrap walking / butter PLACING / Almanac / 5-3 chooser（R125 旧回归） | 同 log，SUMMARY `:2192` | 96 项全 PASS，无旧 R23 的 8 个 FAIL；R125 真窗自动 Sync 路径也保持 | **PASS** |

两窗 scratch：800 `work\w5-m3-review24-data-r141\runs\w5r24d_scratch_800\run.log` 489418 B SHA `DFACFA1A94DDFC60EEE5C2E3F8AB7102A69CD1D7B9969A3B7A65314F31BF4F6E`；1280 同名 `_1280\run.log` 490255 B SHA `5FCEE861C7FD8E42D9389E7D24836B30E499F3FDB5AB70C634D0D0615F1BD674`；各 **96 pass / 0 fail**（SUMMARY `:2192`）。探针源 `...\scratchproj\src\Dev\W5Review24DataProbe.cs` 105803 B SHA `78FB110601FDFE039225251111327CD5EAF7FD93C4A1DBC57FF54C01DED88324`。这比官方 R105 在伤害后主动 `SyncVisualFrame()` 更接近真实渲染路径。

## 4. 重点复验 B — 携盾 Z22 爬已有梯，中途破盾继续爬到 90 / Falling / 落地

### 4.1 官方双窗（800 行号；1280 同号同值）

- `run.log:867-878` R126 2-Z22 真梯夹具先由第一只 Z22 自然在 `(2,0)` 放置真梯（WALL_NUT 活）；移除第一只隔离；第二只携 LADDER 盾500 走已有梯，**不放置**，到 `alt=6.4000006` 才 500 Normal 破盾。
- **unfrozen** `:872`：immediate `shield=0/carry=false`，`LadderClimbActive=true ComponentOwnsWalk=true Falling=false alt0=6.4000006`；真实 Body `anim_walk cursor0 blend0/False`，groups1/0/0/0；续跑到 **`maxAlt=89.60005 sawFalling=True finalAlt=0 finalFalling=False finalClimb=False finalAlive=True finalX=143.66612`**；preX234.55069。
- **butter-frozen** `:878`：butter400 后 `alt6.4`，破盾 immediate 同样 `anim_walk cursor0 auto=False blend0/False groups1/0/0/0`，同时 `climb=true/ownsWalk=true/Falling=false`；5 个冻结 tick 后 `alt=6.4000006`、butter395、clip保持 walk0/blend0；解冻续爬 **`maxAlt=89.60005 → sawFalling=True → finalAlt=0`、`LadderClimbActive=False`、alive=True**，未悬停走。

### 4.2 独立真窗自动 Sync + 自动 RNG/动画（同 §3.2 scratch）

- `...\w5r24d_scratch_800\run.log:1948-1963` unfrozen（seed 2026122731）：第一只 placedAt271；第二只 climbAt223 时 `carrying=True shield=500/3 useCol=2 placing=False`；爬中 `alt6.4000006 clip anim_ladderwalk cursor34.141106 blend0`；`ApplyDamage500` 后仅两帧自动 `_Process` 即 `anim_walk cursor0 blend0/False auto=False groups1/0/0/0 shield0/0 carryFalse climbActive=True owningWalk=True falling=False useCol=2`；再 12 Step 后 `alt16.000002 climb=True owningWalk=True falling=False x228.26749`（仍爬，不悬停）。
- `:2171-2190` butter-frozen（seed 2026122732）：第一只 placedAt275；第二只同样带盾爬 `alt6.4000006`；真实 bridge `ApplyButterToActor` 返回 true 冻住（imm=True），破盾后 immediate 同前且 `auto=False`；按真实帧+5 Step 后 `alt=6.4000006`、`butter=395`、clip walk0/blend0不变；400 Step 解冻后 `alt=11.200002 climb=True owningWalk=True falling=False x=231.08234 alive=True`（继续爬）。
- 1280 scratch 同号行（1526/1738/1960-62/2183-89）逐值一致；1280 日志 SUMMARY `:2192` **96/0**。

这一 scratch 路径在 R23 HEAD 曾精确复现原 `W5-M3-R23-VIS-01`（被清 climb 悬停）；在 R126 HEAD 同一 oracle 现转为 PASS，且未用作者新探针的 148 项手工 Sync 口径。

## 5. 方法、未跑项与诚实边界

- **新方法 / 不是复述作者**：① 用本席仓外真实窗口 `W5Review24DataProbe`，让实际 `_Process` 自动 Sync（不手调），在 800×600 / 1280×720-Wide 两窗重跑 R23 曾失败的全部路径与 R125 旧回归；② 将 R23 曾出现的 8 个真实失败路径在同一套独立断言下转为 96/0；③ 逐行重读源 `UpdateClimbingLadder/UpdateActions/StartEating/StartWalkAnim/DetachShield` 并与 HEAD 新分支（`wasClimbingLadder`、ClearWalkBlendPending only !EatingActive）对账；④ fresh 官方六跑，检查新增 blend 断言与 R120 真吃对照双窗同值。
- **未做 / 不冒称**：按 lead 收敛指令，未另跑 Core 全量、CoordinateGate、LevelIdGate、validate-data、selftest、save-golden、capability-check；本轮只以 fresh build（0 error）与官方六跑 + 独立真窗为证；没有完整自然 20 波通关/奖励存档；没有实声听感（全部 `--mute`）；没有 IceTrap 中段爬梯专用夹（本席做了 unfrozen 与 butter；R125 的 IceTrap 地面行走旧回归在 scratch 中）；未做 HD / 第三窗；未重扫 4-1 之前或 W4 旧全量；磁力×Z22 与 W5 finished replay deferred，未改、未声称已修。
- **透明记录**：scratch 复用 R23 视觉席仓外工程并从 HEAD 镜像 `src`；仅仓外新文件/重命名/1280 断言修正，主仓未改 production/test/data。首次复制探针的 PowerShell 行重建曾截断长行导致编译错误（仓外 scratch 自身问题），随即改用原始字节复制并重新 build/run；不计产品 FAIL。全部最终日志为修正后 96/0 的 `_800/_1280` 版本。
- **主仓状态**：审定时 `HEAD=1d0b72d...`、工作树 clean（本席写入前）；本席只新增本文件。未 commit。

## 6. 最终判定

**PASS — W5-M3 第二十四轮 数据 / 交互 / 预览席（审定 HEAD `1d0b72d`，首通范围）：新 FAIL = 0。**

R126 的 pre-beat fake blend 清理与 R120 真吃 blend20 保护在 fresh 官方双窗及实际自动 Sync 的独立真窗均成立；携盾爬已有梯中途破盾的 unfrozen / butter-frozen 两路均保持 climb，继续到 90 / Falling / 落地。5-3 / 5-2 / 5-1 官方 fresh 回归全绿，未发现新的数据 / 交互 / 预览产品级 FAIL。deferred 项目不在此 PASS 内。
