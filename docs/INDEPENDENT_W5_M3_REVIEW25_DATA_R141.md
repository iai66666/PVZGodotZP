# W5-M3 第二十五轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证日期：2026-12-25。验证者：fresh `w5-m3-review25-data`（未参与 W5-M3 制作；只读数据 / 交互 / 预览席）。
> Timeline：`tree=tree-e9fc03cd373e4dd5`；`task=w5-m3-review25`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`922ec691252e34359c6e1dfa0116ad2b848d38e1`（`922ec69`，R127）。开工 `git status --short` 为空；本席未改 production/test/data、未 commit，仓内只新增本文件。
> 证据根=`D:\all\项目\DSH工作区`（下文相对路径默认此根）；本轮 scratch=`work\w5-m3-review25-data-r141`；原版源=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 范围：只验 **5-3 / 5-2 / 5-1 与 R124–R127 近期改动**，**首通**。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8 第11项、磁力吸 Z22 Ladder 按 §8 第12项 **deferred 到 M4 前**，不阻断 M3、未声称已修、不计 PASS/FAIL。未重扫 4-1 之前或第四大关旧全量。
> 已读：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` 的范围 / 5-3 数据 / §8 第11、12项；`docs/W5_M3_R124.md`–`W5_M3_R127.md` 全文；`INDEPENDENT_W5_M3_REVIEW24_{DATA,MECH,VISUAL}_R141.md` 全文，及 REVIEW1..24 三席共72份的结论 / FAIL 行全量扫描（仓内无合并文件 `W5_M3_R105-R127.md`，按逐轮原文读）。

## 0. 结论（先给 lead）

**PASS — W5-M3 第二十五轮 数据 / 交互 / 预览席（审定 HEAD `922ec69`，首通范围）：未确认新的产品级 FAIL，新 FAIL = 0。**

- **R127 阈值修正成立**：只有 LADDER 盾实际归零（full 500 或累计恰达 500）才进入 `DetachShield → StartWalkAnim(0)` 的普通 walk 重选；值 1..499 的部分伤害保持 `ShieldHealth>0/ShieldType=3/LadderCarrying=true`，不改 Speed、WalkAnimation、WalkFrame/Cursor/Delta、pending、body cursor、blend 或 groups 1/2/2/0。没有额外 walk RNG；真实带音频路径的普通 part 只剩预期的一次 `shield_hit` Foley 抽取（`DoesntCauseFlash` 的 part 连 board RNG hash 也完全相同）。
- **R126/R125/R124 回归成立**：pre-beat 假吃破盾后硬切普通 walk `blend0/False`；R120 真吃仍 `anim_eat` cursor0 blend20→逐 tick 衰减；冻结非吃 / PLACING / pre-beat 破盾立即显示新 walk；2-Z22 爬已有梯中破盾仍继续爬至 89.6 → Falling → 落地。fresh 双窗自动 `_Process` Sync 探针 **141/0 ×2**，包含完整旧回归 96 项。
- **5-3 数据 / 路由 / 选卡 / 街景预览无回归**：R127 只改 `ActorSimulation.cs` 的伤害后置条件，未改任何数据。新鲜官方双窗：R105 M3 5-3 **150/0 ×2**、R93 M2 5-2 **142/0 ×2**、R49 M1 5-1 **144/0 ×2**（VALUES 91/0 ×2，digest 口径同前）；5-3 仍 v3 roof/pool35/20 波/LADDER intro 10,19/15 预置盆/街景 Z22 预览。

## 1. R127 改动与源应然

`git show --stat HEAD`：仅 `src/Actors/ActorSimulation.cs`（+5/-2 量级）、`src/Dev/R105W5M3Probe.cs`、`tests/PVZGodotZP.Core.Tests/W5M3R127Tests.cs`、`docs/W5_M3_R127.md` / `W5_M3_R126.md` 的文档更新。无 5-x 数据改动。

- `src/Actors/ActorSimulation.cs:619-630`：先用命中前资格 `ladderShieldWasAttached` 捕获 LADDER 盾曾附着（`Definition.Ladder`、`ShieldType==3`、`ShieldHealth>0`、非 bypass），`actor.ApplyDamage(...)` 后追加 `ShieldHealth <= 0 && ShieldType == 0 && !wasEatingBeforeShieldDrop` 才调用 `StartWalkAnim(actor, host)`。
- `src/Actors/ActorInstance.cs:1013-1019,1051-1098`：部分盾伤只扣 `ShieldHealth`、只改 damage-stage 图 / shield recoil；`shieldDepleted` 仅在 `ShieldHealth == 0` 后清 `ShieldType`、carry/placing、设 `WalkHardCutPending` 并在非吃走 `Phase=Walking`。未改 R124 的组复位、R125 的 frozen walk restart 消费、R126 的 pre-beat 清 blend / 保留 climb。
- 源 `Lawn/Zombie.cpp:7607-7632` `TakeShieldDamage`：`aDamageActual=min(mShieldHealth,theDamage); mShieldHealth-=aDamageActual; if (mShieldHealth==0) { DropShield(...); return ...; }`，部分伤直接跳过 DropShield。`7592-7601` LADDER DropShield → `DetachShield()`；`8846-8877` 非吃才 `StartWalkAnim(0)`（PickRandomSpeed → `Rand(2)`）；源 `UpdateClimbingLadder` / `mZombieHeight` 不因 DetachShield 被清。

## 2. fresh 官方真窗 / 双窗

全部为 2026-12-25 本席自跑（真实 Godot 4.8 mono 窗，`--mute`，非 headless）。首跑 M3 800 的 runner 内 `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` exit0，**0 个错误 / 255 个警告**；其后五跑 `-NoBuild` 复用同一 Debug DLL。R93 用 locale-neutral `work\r142-chooser-rerun-r13data.ps1`（`-Locale en` 但该脚本不注入 --locale/--lang，与 R24 同口径）；R105/R49 用 `work\r142-chooser-rerun.ps1 -Locale en`。

| 探针 / 窗口 | 结果 | 日志（相对 `D:\all\项目\DSH工作区`） | 字节 / SHA256 |
| --- | --- | --- | --- |
| R105 M3 5-3 800×600 | exit0 **150 pass / 0 fail**，SUMMARY `:890` | `runs\w5r25data_m3_800\run.log` | 167932 / `6B43B45604F9A207F6D9C49F3ACD0AA55D0E9EBAFAEEA83209C830A8437D1BB0` |
| R105 M3 5-3 1280×720-Wide | exit0 **150/0**，`:890` | `runs\w5r25data_m3_1280\run.log` | 167370 / `93A9B4DAB6C20653E0CC636AD7256DA1B546810326B93A9289A938DFC98B3259` |
| R93 M2 5-2 800×600 | exit0 **142/0**，`:3318` | `runs\w5r25data_m2_800\run.log` | 634857 / `14B62907577247B3DC86F66D416E380B865FBDBBA85119FB49860D38E8864967` |
| R93 M2 5-2 1280×720-Wide | exit0 **142/0**，`:3326` | `runs\w5r25data_m2_1280\run.log` | 635826 / `FB35D909B7078E8D0CC87F0215AE62299ACC91962A75FEEB4BBB04D9AE742E51` |
| R49 M1 5-1 800×600 | exit0 **144/0**，`:2414`；VALUES **91/0** `:536` | `runs\w5r25data_m1_800\run.log` | 428873 / `279B338E6F5CDC7D72CEB1FC2ADB20D9E9968C1E8359354E4899D2C2880C6F2C` |
| R49 M1 5-1 1280×720-Wide | exit0 **144/0**，`:2414`；VALUES **91/0** `:536` | `runs\w5r25data_m1_1280\run.log` | 428750 / `E4148029F0EF82F483E14306DC3B111F8D9CCC50AE623CC95597911690723329` |

fresh build 日志：`runs\w5r25data_m3_800\build.log`，86 B，SHA256 `6BE456E3959EAA0B1909931D3FE14D2F30A5E10AA0BB4C99D3BE3EA97401F086`，末三行 `255 个警告 / 0 个错误`。

R49 双窗 VALUES 同值：`potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`（`runs\w5r25data_m1_800\run.log:536`）。

### 2.1 官方 5-3 数据 / 预览行（800 日志行号，1280 同号同值）

- `:16`：`5-3 data v3 roof rows5 playable0..4 cap levelScene index43 area5 sub3 chooser10 required6 pool35`。
- `:17`：pool35 = 5-2 pool34 + KERNEL_PULT；COFFEE_BEAN 不在 pool；reward COFFEE_BEAN / next5-4。
- `:18`：allowed 仅 NORMAL/CONEHEAD/LADDER；20 波，flag [9,19]，LADDER intro 恰为 waves 10,19，其它无 intro。
- `:19`：roof intro 8380 / 5 kf / house PLAYERS_ROOF / street `[Z_01,Z_02,Z_22]` / capacity10 / chooseyourseeds / 无 Dave；music grazetheroof；background5；slots6；15 预置花盆 cols0..2。
- `:20`：5x 里仅 5-1/5-2/5-3 routed，5-4..5-9 仍未；5-10 cap false；5-1/5-2 未变。
- `:94`：5-3 街景 preview 实有 Z_01×6 + Z_02×2 + Z_22×1 = 9，无 Z_05/Z_03/Z_21。
- `:250/:257/:312`：真实 5-3 chooser Interactive pool35（有 KERNEL_PULT/无 COFFEE_BEAN）；真实 pointer 选六张 `SUNFLOWER/WALL_NUT/TALL_NUT/PUMPKIN/KERNEL_PULT/FLOWER_POT` → bank6 无 warning → Battle waves20、15 pots、music grazetheroof、六卡含 KERNEL_PULT。
- `:857`（R126 E）：unfrozen pre-beat `anim_laddereat blend20/True` 500 后 immediate `anim_walk cursor0 blend0/False auto=False`；`:873/:879` 2-Z22 真梯 unfrozen / butter-frozen body 转 `anim_walk cursor0 blend0` 且 `maxAlt=89.60005 → Falling → finalAlt=0`。
- `:886`：R127 官方部分伤序列 20/100/200/60/80/17 后余 23，再 `DoesntCauseFlash 3` 余20；Speed `0.79432374`、frame/frac/local `2/0.7587602/2.7587602`、delta `-0.4932783`、cursor `2.7587602` 全部不动；body clip `anim_ladderwalk`、groups 1/2/2/0；六次 `shield_hit` 的 `LastFoleyRngHashBefore==before` 且 After==current；`DoesntCauseFlash` hash 完全不变；下一活跃 tick cursor `3.1036053`（从 pre 前进，不是0）。

## 3. 重点复验 A — R127：仅实际归零才 detach / StartWalkAnim；partial 1..499 连续

### 3.1 独立 scratch 真窗、自动 `_Process` Sync（新 seed）

`work\w5-m3-review25-data-r141\scratchproj` 是从 R24-DATA scratch 复制后以 HEAD 的 `src`（906 个非-uid文件逐一SHA256同）/`tests` 镜像的仓外工程；`assets_local`/.godot 为上次 scratch 的本地副本。仅新增/改名仓外探针与测试，无主仓产品/test改动。探针 `src\Dev\W5Review25DataProbe.cs`（131141 B，SHA256 `092AF0D86B0EE8163F3C70879130253ED886FC96EDE7085AAFF41624A2D52861`）把原 R24 自动 Sync 探针重命名并把 seed 族 **2026122700..2742 → 2026122900..2942**（新 seed，不重叠），随后加 R127 新 case；runner `...\work\w5-m3-review25-data-r141\run-scratch.ps1`（4321 B，SHA256 `8B0CFDCA57233802C7E570FE9F7461BB60D774566A574CF1F20870CE83E810F1`）。

最终双窗（真实 Godot 窗，非 headless；`Engine.TimeScale=0` 手动 `rt.Step`；伤害后只 `await Frames` 让生产 `Actor._Process→SyncVisualFrame` 自动运行，**不手调 Sync**）：

| 窗口 | 结果 | 日志 / SHA256 |
| --- | --- | --- |
| 800×600 `w5r25d_scratch_800d` | exit0 **141 pass / 0 fail**（SUMMARY `:3267`） | `work\w5-m3-review25-data-r141\runs\w5r25d_scratch_800d\run.log` 727471 B / `9EC0470B2BB85541FA3F933528A8B47BBEC03A321B852E6B7F68C134FB66D14C` |
| 1280×720-Wide `w5r25d_scratch_1280d` | exit0 **141/0**（`:3267`） | `...\runs\w5r25d_scratch_1280d\run.log` 726491 B / `2B04124A46B18947C6CFF19BBEDBBC253496A7A3333D921AEA5D1F26683143F8` |

两窗逐字同值（仅 viewport/chooser-screen 坐标与 wide/tag 文本按预期不同）。141 项 = 旧 R126/R125/R124 自动 Sync 回归 96 项（seed 平移后先单跑 800 得 96/0） + 本席新增 R127 状态 / 阈值 45 项。

以下行号为 `w5r25d_scratch_800d\run.log`，1280d 同号同值：

| Case（新 seed） | 实测（行号） | 判 |
| --- | --- | --- |
| `R25R127Seq500`（2026122951）：fresh 5-3 chooser 真 pointer 六选 → Battle；Z22 row0 走8步；累计 `1(DoesntCauseFlash)→100→398(DoesntCauseFlash)→1` | `:2407-2413`。pre speed `0.8092281`、frame/frac/local `2/0.8105242/2.8105242`、body cursor `2.8105242`、groups1/2/2/0。`1 DoesntCauseFlash`→shield499，hash 完全不变、state/cursor 全不变；`100`→399，仅 `shield_hit` 一次（Before==pre、After==current），state/cursor 不变；`398 DoesntCauseFlash`→shield1，hash 仍绝对不变、state/cursor 不变；最后 `1`→shield0/type0/carryfalse，PhaseWalking、WalkAnimation `anim_walk`，frame/frac/delta `0/0/0`、pending 自动消费 false、Speed `0.8092281→0.25851464`、body `anim_walk cursor0 blend0`、groups1/0/0/0。Foley RNG 顺序：`LastFoleyRngHashBefore==h4`、afterFoley != h4 且 afterHit != afterFoley（Foley 之后才 StartWalkAnim+choice 抽）；下一 Step cursor `0.11223066`（从0正常前进） | **PASS** |
| `R25R127FrozenButterPartial`（2026122952）：真正 `ApplyButterToActor` 冻结后打 40 Normal | `:2618-2621`。pre freeze：butter400、cursor `2.8078861`、speed `.8084685`。hit 后 shield460/type3/carrytrue **仍Immobilized**，speed/frame/frac/local/delta 不变，pending 全false，body 仍 `anim_ladderwalk` cursor同 pre、groups1/2/2/0、foley哈希相符；5 个冻结 Step 后 butter395/cursor仍 pre；置 counter=1 后 Step 解冻：speed不变、clip仍 anim_ladderwalk、cursor `2.8078861→3.158872`（从原游标继续，不回0）、groups仍1/2/2/0 | **PASS** |
| `R25R127FrozenIcePartial`（2026122953）：`IceTrapTicks=400` 同样角度 | `:2826-2829`。shield460、ice395、speed `.7934192` 不变、cursor `2.7556176` 冻结保持、解冻后 `3.1000698`、clip anim_ladderwalk、groups1/2/2/0 | **PASS** |
| `R25R127PlacingPartial`（2026122954）：真实 WALL_NUT(2,0)，Z22 自然进 PLACING 10 tick 后打 20 | `:3038-3041`。pre `LadderPlacing=true`, shield500/type3, ticks40, animTime .21999997, cursor2.4199996, groups1/2/2/0；hit后shield480/type3, placing true, ticks/time/animTicks/cursor/speed/walk fields **不变**，clip 仍 anim_placeladder。注：`WalkHardCutPending` 在进 PLACING 时本来即 true（`LadderComponent.cs:252`），hit 前后均为 true（log `prePending=True`），不是 partial 新引入。下一 Step：ticks40→39、time .21999997→.23999996、cursor2.4199996→2.6399996、speed不变；39 步后真实完成放置 (2,0)：shield0/type0/carryfalse、climb true、body anim_walk、groups1/0/0/0（完成同 tick cursor 已按原版前进一步 0.14345） | **PASS** |
| `R25R127ClimbPartial`（2026122955）：第一只 Z22 真放梯(2,0)，移除；第二只带500盾自然开始爬已有梯，8步后 alt6.4000006 时打 20 | `:3262-3266`。hit后 shield480/type3/carrytrue、**LadderClimbActive=true、ComponentOwnsWalk=true、Falling=false**、alt/x 精确不变、speed/frame/frac/local/delta 不变、pending全false、body anim_ladderwalk cursor35.075676 不变、groups1/2/2/0。再8活跃 Step alt `6.4000006→12.800002`、cursor→37.87139、仍climb；再打480→shield0/type0/carryfalse，仍 climb/own/Fallingfalse、body `anim_walk cursor0 blend0`、groups1/0/0/0；续跑到 maxAlt `89.60005`→Falling→`finalAlt=0`、climb/own false、alive | **PASS** |

### 3.2 仓外 Core 全枚举（1..499 每一个值）

在 scratch 工程新增 `tests\PVZGodotZP.Core.Tests\W5Review25DataExhaustiveTests.cs`（5221 B，SHA256 `F46C9583689EE0F48178F189D0DAA6D0B84FEF8F242E13201EFC3CBE2016EB3A`，**非主仓**），使用 `NullActorHost` 不同 seed、将 WalkFrame/WalkCursor/WalkDeltaX 设为随 amount 变化的非零值：

- `EveryPartialAmount1Through499_PreservesAllWalkFieldsAndRng`：**对 1..499 每个整数**分别 fresh Z22 500 LADDER 盾打 Normal，断言 ShieldHealth=500-amount、type3、LadderCarrying、Phase Walking、非 climbing/placing/falling、Speed/WalkAnimation/WalkFrame/WalkFrameCursor/WalkDeltaX 全同、`WalkHardCutPending/ClearWalkBlendPending/EatRestartPending` 全false、`host.Rng.StateHash()` 完全不变。**499/499 PASS**。
- `EverySplitOf500_OnlyTheActualZeroCrossingDetachesAndStartsWalk`：`499+1`、`1+499`、`250+249+1`、`1+1+498`、`100×4+99+1`、`20×25`。每次未到0的中间 hit：state 全部保持、RNG hash 保持；最后恰归0：shield0/type0/carryfalse、`anim_walk*` frame/frac/delta 0、WalkHardCutPending true、RNG hash改变（一次 StartWalkAnim）。**PASS**。
- `PartialLadderDamageWithHitsShieldAndBody_StillKeepsCarryWalk`：100 点 `HitsShieldAndBody` → ShieldHealth=400、Health=400、carry/walk state 全保持、RNG hash不变。**PASS**。

命令与结果：`dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --nologo --filter FullyQualifiedName~W5Review25DataExhaustiveTests` → exit0 **3 passed / 0 failed**（`work\w5-m3-review25-data-r141\exhaustive-tests.log` 380 B，SHA256 `94715E2D9A8F891E85261F8071E3BA66BE4E40B75A47FC51E3C960A24A172BBF`）。scratch 全 Core（HEAD 官方 2001 + 本席 3 条）**2004 passed / 0 failed**（`...\scratch-core-full2.log` 378 B，SHA256 `15879932DADC60E7B6DBA25E43B59106F4EA67DA0BEF85065E3879CF5919DD4D`；首次 scratch 全量因进程 TEMP 指向不可写系统临时目录 63 环境失败，设 scratch TEMP 后重跑 2004/0，非产品 FAIL、不冒称官方全量）。

注意口径：Core `NullActorHost` 的 `PlayCue` 不抽 RNG，所以 part 连 Foley 也无 hash 变化；真实真窗带 AudioDirector 时，普通 part 有一次 `shield_hit` Foley RNG 是项目既定且源应然的（与 R24 口径相同），除此之外没有额外 StartWalkAnim RNG。以上两边分别断言，未把 Foley 的预期抽当额外 RNG。

## 4. 重点复验 B — R126 / R125 / R124 与 5-3 数据 / 路由 / Butter / Ladder 回归

- **自动 Sync 回归 96 项**（`w5r25d_scratch_800d\run.log` 中 `R23...` 前缀段，`:160-...`；`:2370` 之前段）：`R23ChooserUi`（5-3 真窗 chooser/pointer）、`R23AlmanacZ22`（live Z22 组/层序 / RGBA counterfactual / 离开无残留）、`R23FrozenButterWalk`/`IceWalk`/`Placing`/`PreBeat`、`R23PreBeatUnfrozen`/`Buttered`、`R23ClimbCarryUnfrozen`/`Buttered` 全 PASS；即 R125 冻结破盾即时新 walk、R126 pre-beat blend0 保护 R120 真吃、R126 爬梯续爬、R124 group 1/0/0/0 与像素 pin 均未回归。
- 官方双窗 R105 的 `:857/:873/:879`（R126）与 `:886`（R127）为 fresh 全绿；R49 M1 digest 与双窗值同前（不做旧全量重扫）；R93 M2 5-2 双窗 142/0 未变；5-3 route/35卡池/20波/街景/15盆见 §2.1。
- **Butter × Ladder**：`R25R127FrozenButterPartial`/`FrozenIcePartial` 以及旧 `R23FrozenButterWalk/IceWalk`、`R23FrozenPlacing/PreBeat` 全通过；R127 只影响部分盾伤，不会触发 `ConsumePendingDetachWalkRestart` 误清，也不改 butter counter/冻结时序。
- **Ladder**：官方 `:886`+scratch §3.1 覆盖 carrying 定位/PLACING/爬已有梯 partial→full、真梯放置、落地；无新失败。磁力 × Z22 与 W5 finished replay 未修、未验、未计 PASS/FAIL（deferred）。

## 5. 新方法 / 透明校准记录 / 未做

- **新方法**：① Core 对 1..499 全部整数而非作者抽样集合枚举，并把 gait fields 随 amount 扰动；② 累计边界（仅最后 1 点归零）与 `HitsShieldAndBody` 交叉；③ 真窗新 seed 族 2026122951..55，全部用真实 `_Process` 自动 Sync 而非手调；④ 覆盖作者 R127 未测的状态：butter/Ice 冻结中 partial、PLACING 中 partial 后完成、爬已有梯中 partial 后满盾、阈值前盾残余1；⑤ 800×600 / 1280×720-Wide 同 seed 双窗复跑；⑥ fresh 官方六跑 + scratch 全 Core。
- **透明校准（均为本席 scratch oracle 错误，不是产品 FAIL）**：加入新 case 的首跑 `w5r25d_scratch_800b` 为 137 pass / 4 fail。逐条对账：（a）exact final 把 `LastFoleyRngHashAfter` 误要求等于 `rngAfterHit`，但源/实现的 StartWalkAnim 在 Foley 之后另抽（实际 Before==pre、AfterFoley!=pre、afterHit!=AfterFoley）；（b）PLACING 进入时 State.WalkHardCutPending 原本即 true（`LadderComponent.cs:252`），误写断言为 false；对账 prePending=True，hit 前后均为 true、未改变；（c）放置成功同 tick 已按源 UpdateReanim 前进一 tick 到 cursor0.14345，误要求 cursor0。修正 oracle 后重编（`-NoBuild` 的 800c 用旧二进制复现旧4项，已弃），最终 `800d`/`1280d` 均 **141/0**。
- **未做 / 不冒称**：没有自然打完整20波/通关奖励存档；没有实声听感（全部 `--mute`）；没有 HD/第三窗；未重扫 4-1 之前、W4 旧全量；未跑主仓 `dotnet test` 全量 / CoordinateGate / LevelIdGate / validate-data / selftest / save-golden / capability（不计为本轮 PASS 证据）；未用 scratch 全量初次环境失败作产品证据。磁力×Z22 Ladder 与 W5 finished replay 是 deferred，未改、未声称已修、不计 PASS/FAIL。
- **只读状态**：主仓复核时 HEAD `922ec69...`，`git status --short` 空；写完本文件后仓内仅新增本报告，未改 production/test/data、未 commit。

## 6. 最终判定

**PASS — W5-M3 第二十五轮 数据 / 交互 / 预览席（审定 HEAD `922ec69`，首通范围）：未确认新的产品级 FAIL，新 FAIL = 0。**

R127 只在实际 LADDER 盾归零后才 DetachShield / StartWalkAnim 的阈值修正经官方 fresh 双窗与独立新 seed 真窗、Core 1..499 全枚举复验成立；partial 1..499 不改 speed / walk state / cursor / 额外 RNG。R126 pre-beat 假吃 blend0、R125 frozen walk restart、R124 group 复位及 R120 真吃 blend 保护均无回归；5-3 数据 / route / chooser / 街景预览及 5-2 / 5-1 官方双窗全绿。仓内只新增本报告。
