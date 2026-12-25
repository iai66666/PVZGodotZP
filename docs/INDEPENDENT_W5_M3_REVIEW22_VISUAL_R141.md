# W5-M3 第二十二轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证日期：2026-12-25。验证者：fresh `w5-m3-review22-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review22`（lead 派工：角度=W5-M3 第二十二轮视觉/坐标/宽屏；报告 `docs\INDEPENDENT_W5_M3_REVIEW22_VISUAL_R141.md`）。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD **`bfa87cd44fa78bfa947647769c54821aeb4b93eb`**（仅新增 R21 三席 docs；生产代码仍 R124 `5a9c6eb`）。开工 `git status --short` 为空；本席未改 production/test/data、未 commit；仓内只新增本文件。证据根=`D:\all\项目\DSH工作区`，本轮 scratch=`work\w5-m3-review22-visual-r141`；原版对照=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 已读/核对：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` 全文（含 §8.11 finished replay deferred、§8.12 磁力×Z22 Ladder defer 到 M4 前且不阻断 M3）；`docs\W5_M3_R105.md`–`W5_M3_R124.md` 全文；`docs\INDEPENDENT_W5_M3_REVIEW1..21_*` 逐份结论/FAIL 主表，以及 R21/R20 等近期重点段。
> 范围：只验 **5-3 / 5-2 / 5-1 / 近期改动（R124，回归 R123–R121）**，**首通**。W5 finished-adventure replay 与磁力×Z22 Ladder 按 SCOPE **deferred**，未修、不计 PASS/FAIL。未重扫 4-1 之前或第四大关旧全量。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第二十二轮 视觉 / 坐标 / 宽屏席（审定 HEAD `bfa87cd` / code R124 `5a9c6eb`，首通范围）：新视觉/动画产品 FAIL = 1（W5-M3-R22-VIS-01）。**

| 新 FAIL | 严重度 / 门 | 一句话 |
| --- | --- | --- |
| **W5-M3-R22-VIS-01** | 中（G2 动画衔接/状态被冻结）；5-3 首通可达 | **R124 只把 frozen 状态下离场的 arm render groups 复位；Z_22 在已 `Immobilized`（黄油或 IceTrap）且尚未进入真正吃食时被打空 LADDER 盾，simulation 已走 `DetachShield → StartWalkAnim(0)` 并把 `State.WalkAnimation` 选为 `anim_walk`，但 presentation 的 frozen 早退仍 Hold 住离场前旧 clip/cursor**：行走持梯仍是 `anim_ladderwalk`、PLACING 仍是 `anim_placeladder`、首吃拍前假 Attacking 仍是 `anim_laddereat`，直到解冻才切走。源 `DetachShield` 对 `mIsEating=false` **无条件**调用 `StartWalkAnim(0)`；`PlayZombieReanim` 立即切 clip/归零 `mAnimTime`，随后 `UpdateAnimSpeed` 才因 Immobilized 把 rate 设 0。故源此刻应立即是 `anim_walk`/`anim_walk2`、cursor0，并保持到解冻。R120 的 `EatRestartPending` 只覆盖 EatingActive=true，此非吃食窗口未覆盖。 |

- **R124 的 arm group 修复本身在本轮新冻结入口仍成立**：四路真实窗口均实测 `shield0/type0/carry=false` 且 Body groups **ladder=1 hand=0 lower=0 upper=0**（不是上轮 FAIL 的 hand/lower=2）；失败的是 body 仍显示旧 clip（且 cursor 非 0）。因此不是重报 R20，也不是 deferred 磁力。
- **双窗同值**：800×600 与 1280×720-Wide 独立 scratch 各 **90 pass / 6 fail / 36 PNG**，6 条 FAIL 全部由下面同一根因的四路复现（4 条即时源 oracle + 2 条 5-tick 持续性）；两窗逐项同值。
- **官方 fresh 六跑全绿是真的，但盲区可定位**：R105 M3 5-3 125/0×2、R93 M2 5-2 142/0×2、R49 M1 5-1 144/0×2；R124 的既有 pins 覆盖未冻结的 walking/placing 破盾、EatingActive 吃中破盾有黄油专用 pending，但均未在 **Immobilized + !EatingActive + 破盾** 三条件同时成立的帧上读 `Body.CurrentAnimation`/`Cursor`。所以 125/0 不构成反证。
- 其余本次复跑：Core **1999 pass / 0 fail / 0 skipped**；CoordinateGate **PASS 205 files**；LevelIdGate **PASS 185 files**；fresh build 0 error。元数据/全局门禁绿与本条局部动态视觉 FAIL 不矛盾。

## 1. 本轮 fresh 实跑

入口：`work\w5-m3-review22-visual-r141\run-official.ps1` → `work\r142-chooser-rerun.ps1` / `work\r142-chooser-rerun-r13data.ps1`（与上轮同款，所有 `--mute`）；scratch=`run-scratch.ps1` → 仓外 `work\w5-m3-review22-visual-r141\scratchproj`（从 R21 的 clean HEAD 镜像复制，只多本席 scratch probe；未改主仓源码）。

| 检查 | 结果 | 证据（相对 `D:\all\项目\DSH工作区`）/ 大小 / SHA256 |
| --- | --- | --- |
| 官方 `R105W5M3Probe` 5-3 800×600 | exit0；**125 / 0**；14 PNG | `runs\w5m3r22vis_m3_800\run.log`；136565 B；`266AF4277BA8C656F64607E995E97350A44F9BFA4693ED31BCADA8F9D27CD7FE` |
| 官方 `R105W5M3Probe` 5-3 1280×720-Wide | exit0；**125 / 0**；14 PNG | `runs\w5m3r22vis_m3_1280\run.log`；136350 B；`2F23A202036C85DE1804EB0F32647AF3C99F92FAD4B7C5D81CEA278EBD11452D` |
| 官方 `R93W5M2Probe` 5-2/chooser 800×600 | exit0；**142 / 0**；25 PNG | `runs\w5m3r22vis_m2_800\run.log`；635643 B；`28DBC8B35C7D0E012FE065775FF2579213295DEDAF502C87985BA4369D53FBCA` |
| 官方 `R93W5M2Probe` 5-2/chooser 1280×720-Wide | exit0；**142 / 0**；25 PNG | `runs\w5m3r22vis_m2_1280\run.log`；635844 B；`7D219DD17F4559F9A8FE82534F2FF336FC1105E5AD9E3FFCB2EB111D3A447542` |
| 官方 `R49W5M1Probe` 5-1 边界 800×600 | exit0；**144 / 0**；37 PNG；digest 同前 | `runs\w5m3r22vis_m1_800\run.log`；429135 B；`CCED897218AD5C3C85E7EC753B734A6C827F7B230F287763EDB9ECD50622B912` |
| 官方 `R49W5M1Probe` 5-1 边界 1280×720-Wide | exit0；**144 / 0**；37 PNG；digest 同前 | `runs\w5m3r22vis_m1_1280\run.log`；429014 B；`2365EE30792CC23B1BD23F7F2D1B3B3EF6FA8D3F8F063DD0593BF73266D1AD66` |
| fresh 主仓 build（800 官方首跑内） | exit0；**0 warning / 0 error** | `runs\w5m3r22vis_m3_800\build.log`；8.01s |
| 自写 scratch `W5Review22VisualProbe` 800×600 | exit0；**90 pass / 6 fail**；36 PNG；18.1s | `work\w5-m3-review22-visual-r141\runs\w5r22v_800b\run.log`；471684 B；`EAF65F9A031AD3EA09E43EA8891DBB7CA429C38295F744F3ECE1781B0962A300` |
| 自写 scratch `W5Review22VisualProbe` 1280×720-Wide | exit0；**90 / 6**；36 PNG；20.6s | `...\runs\w5r22v_1280b\run.log`；471483 B；`ABB0937E85FE2081A8CDB3B06F59406B2F3EE6B32E07652D1417BEC654B09403` |
| Core 全量 `dotnet test ... -c Debug --no-build --nologo` | exit0；**1999 passed / 0 failed / 0 skipped** | `work\w5-m3-review22-visual-r141\core-test.log`（14s） |
| CoordinateGate / LevelIdGate | PASS 205 files / PASS 185 files | `work\w5-m3-review22-visual-r141\coord-gate.log`、`levelid-gate.log` |

scratch 头两行确认真窗口而非 headless：800 `display=Windows visible=800x600`（`run.log:14-15`）；1280 `visible=1066x600`（同一行号）。scratch 首次构建 `work\...\runs\w5r22v_800a\build.log` 为 0 error / 168 既有编译 warning。透明记录：第一次 scratch runner 的 settings 行误把 `$wideText` 放单引号，产生一条 scratch `ConfigFile parse error`；修正后以 `w5r22v_800b/1280b` 完整重跑并在最终证据使用 b；b 日志无该错误（probe 本身同时显式设置窗口/Widescreen，且 visible 断言过）。

## 2. 源应然与项目缺口（静态对账）

### 2.1 源：冻结并不阻止 DetachShield 立即换 clip，只让新 clip 的 rate=0

- 源 `Lawn\Zombie.cpp:7592-7601`：LADDER 盾归零走 `DropShield → DetachShield()`。`DetachShield` 的 LADDER 分支 `:8859-8877`（默认分支，不启 `PVZP_DO_FIX_BUGS`）先 `ReanimShowPrefix("Zombie_outerarm", NORMAL)`，然后 `mZombiePhase=PHASE_ZOMBIE_NORMAL`；**若 `mIsEating` 则 `PlayZombieReanim("anim_eat", LOOP, 20, 0)`，否则 `StartWalkAnim(0)`**。代码没有任何 `IsImmobilizied()` 门。
- `StartWalkAnim(0)` `:6754-6797`：先 `PickRandomSpeed()`；carrying 已清，走普通分支 `Rand(2)` 选 `anim_walk` 或 `anim_walk2`，再 `PlayZombieReanim(theAnim, LOOP, theBlendTime=0, 0.0f)`。
- `PlayZombieReanim` `:2898-2910` → `Reanimation::PlayReanim` `PvzpLib\Reanimator.cpp:1335-1345`：设 loop、`SetFramesForLayer(track)` 并立刻切到新 animation；`SetFramesForLayer` `:1065-1072` 在 `mAnimRate>=0` 时把 `mAnimTime=0.0f`、`mLastFrameTime=-1`。`theBlendTime=0` 不开始新 blend。
- 随后同函数 `UpdateAnimSpeed` `:6649-6661`：`IsImmobilizied()` 为真则 `ApplyAnimRate(0)`；所以源结果不是“不换 clip”，而是 **立刻换成新选中 walk clip、从 frame0/cursor0 开始并因 rate0 停在首帧，直到冻结归零**。
- 三个非吃食入口的 `mIsEating` 都是 false：常态 Walking；`PHASE_LADDER_PLACING`（尚未 StartEating）；以及项目/源共有的 pre-beat 假 Attacking pose（项目 `EatingActive=false`）。故都应走上述 `StartWalkAnim(0)` 分支。

### 2.2 项目：simulation 已选对，但 frozen presentation 在选 clip 之前 return

- `src\Actors\ActorSimulation.cs:611-626` 在伤害前记录 `wasEatingBeforeShieldDrop=actor.EatingActive`；LADDER 盾归零且 `!wasEatingBeforeShieldDrop` 时调用 `WalkerComponent.StartWalkAnim(actor, host)`；`WalkerComponent.cs:987-1024` 已设置 `actor.WalkAnimation=anim_walk`、`WalkFrame=0`、`WalkFrameCursor=0`（与源一致）。
- `ActorInstance.cs:1051-1078`：盾归零仅当 `EatingActive` 时置 `EatRestartPending=true`（供 R120 消费）；Walking / PLACING / `EatingActive=false` 的 pre-beat 一律不置此 pending，只清 carrying/placing、Phase→Walking。
- `Actor.cs:291-298` 的 R124 复位在 `ApplyVisualState()` 之后执行，且只要 `Ladder!=null && ShieldHealth<=0` 就复位 groups；说明它能在 frozen 状态运行并确实复位手臂组（本轮实测 1/0/0/0）。
- 但 `PlantZombieActors.cs:2201-2220`：`EatRestartPending && Phase==Attacking` 的专门消费只覆盖真正吃食；随后 `if (IceTrapTicks>0 || ButteredCounter>0) { HoldBodyForIceTrap(); …blend 计数…; return; }`。`HoldBodyForIceTrap()` `:2575-2579` 仅 `body.AutoAdvance=false`，既不选 `State.WalkAnimation` 也不重置 cursor。真正按 `State.WalkAnimation` 执行的 `Sprite.SeekWalkFrame(visualWalk, State.WalkLocalFrame, walkBlend, …)` 在 `:2446-2452`，被 early return 跳过。
- 因此这是 **冻结分支盲区**（R120 的 EatingActive 专用 pending 的兄弟缺口），不是 R124 group 回归；R124 代码没有改 `ApplyVisualStateCore` 的 frozen 分支。

## 3. 本轮新角度真窗复现（双窗）

探针：仓外 scratch `W5Review22VisualProbe.cs`，在 R21 已验证过的同套窗口绑定/真实 5-3 LevelScene/chooser→battle 基建上，新增四个 `Immobilized + !EatingActive + shield0` 入口。种子 `2026122601..604`（此前轮次未用）。冻结路径：Walking 用真实桥 `ApplyButterToActor`（KERNEL/BUTTER 命中同一桥）或设 `IceTrapTicks=400` 的对照；PLACING 用真 WALL_NUT(2,0) 实际走到 `LadderPlacing` 后真实 `ApplyButterToActor`；pre-beat 用真 SUNFLOWER(2,3) 实际走到 `Phase=Attacking && !EatingActive` 后黄油。随后均用真实桥 `ApplyDamageToActor(handle,500,Normal)` 恰打掉 500 LADDER 盾，**不手调 `SyncVisualFrame`，只 await 2 个真实 `ProcessFrame` 让生产 `_Process→SyncVisualFrame` 自动运行**再读真实 `Actor.Sprite.Body`。

| 入口（双窗逐项同值） | 破盾后的 simulation 状态 | 实际展示 Body（source 应然） | 判定 |
| --- | --- | --- | --- |
| **黄油中行走持梯** seed 2026122601，空行 Z22 x330 row0；8 Step → 真桥黄油 c=400 → 500 Normal | hit=False；shield0/type0；carry=False；placing=False；phase=Walking；**WalkAnimation=anim_walk**；ButteredCounter=400 | body **shown=anim_ladderwalk，cursor=2.7592072**；AutoAdvance=False；blend0；groups **1/0/0/0**；shot=25 | **FAIL**：源应 `anim_walk` cursor0；下一 tick 同旧 clip（butter395）。|
| **IceTrap 中行走持梯** seed 2026122602，同场景，`IceTrapTicks=400`（仅状态隔离对照）→500 Normal | 同上；IceTrapTicks=400；WalkAnimation=anim_walk | body **shown=anim_ladderwalk，cursor=2.7486477**；AutoAdvance=False；groups1/0/0/0 | **FAIL**：源应 `anim_walk` cursor0；下一 tick 同旧 clip（ice395）。|
| **黄油中 PLACING 被破盾** seed 2026122603，真 WALL_NUT(2,0) 到 placing+10t →真桥黄油 →500 Normal | hit=False；shield0/type0；carry=False；placing=False；phase=Walking；WalkAnimation=anim_walk；HasLadderAt=false | body **shown=anim_placeladder，cursor=2.4199996**；AutoAdvance=False；groups1/0/0/0 | **FAIL**：源应新 walk clip cursor0；不是残留放梯动画。|
| **黄油中 pre-beat Attacking 被破盾** seed 2026122604，真 SUNFLOWER(2,3) 到首次 Attacking 前假 pose →真桥黄油→500 Normal | hit=False；shield0/type0；carry=False；phase=Walking；EatingActive=false；**EatRestartPending=false**；WalkAnimation=anim_walk | body **shown=anim_laddereat，cursor=0.345**；AutoAdvance=False；groups1/0/0/0 | **FAIL**：源 `mIsEating=false` 应 walk clip cursor0；pending 不置位也无消费。|

- 800 证据：`runs\w5r22v_800b\run.log` **L1491/1494/1495/1496**（butter walk；`:1496` 400 Step 解冻后 shown=anim_walk 才追平）、**L1703/1706/1707/1708**（ice walk+解冻）、**L1918/1920**（placing）、**L2129/2131**（prebeat）、**L2132** SUMMARY `tag=w5r22v_800b wide=0 pass=90 fail=6`。
- 1280-Wide 同号同值：`runs\w5r22v_1280b\run.log` 同行 **1491,1494,1495,1496,1703,1706,1707,1708,1918,1920,2129,2131,2132**；SUMMARY `wide=1 pass=90 fail=6`。visible=1066×600。两窗落盘 36 PNG/窗（scratch 证据图；结论用同帧真实 `Sprite.Body` 读数与源 oracle，不以模糊截图猜动画）。
- 六个 FAIL 的构成：四路的即时 source-oracle clip/cursor 断言（4） + Butter/Ice 两路“5 个冻结 tick 后仍应显示新 clip”的持续性断言（2）。同根一个产品 FAIL（W5-M3-R22-VIS-01），不按 6 条另计。
- 最终 b 日志无 `ConfigFile parse error`；A/B 的 fail 值相同，所以即使取前轮 a 结论也一致；b 是修正 runner 后的干净最终证据。

## 4. 可达性 / 影响 / 为什么是首通新 FAIL

- **5-3 首通可达**：5-3 chooser pool35 含 `KERNEL_PULT`（1/4 黄油，`BUTTER` 实际命中后调用同一桥 `ApplyButterToActor`），allowed 含 Z_22，LADDER 盾500。黄油命中使 `ButteredCounter=400` 并立即冻结；冻结期间普通非黄油伤害仍可流入 `ApplyDamage`（`BypassShield` 的 corn/butter 本体不打盾，但普通 PEA/SNOW_PEA、其他 Normal 伤害可以）。在 400 tick 内把 500 盾耗到0的最后一击到来时即进入本状态。本席为隔离终点，用同一真桥一次性 500 Normal；不是不可能的单发机制，**无需磁力/睡眠 Coffee Bean、也无需 finished replay**。
- **可见持续时间**：不是单帧/亚像素。只要冻结窗口剩余，错误旧 clip 与旧 cursor 一直显示；行走两例在额外 5 frozen ticks 仍 `anim_ladderwalk`（butter/ice 395），直到 400 tick 解冻后 `Actor._Process` 才自动切到 `anim_walk` 并追平。黄油实际最长约400 tick（4秒@100Hz），影响明显且玩家可见：盾/梯轨已隐藏（R124 groups复位），身体却仍摆持梯走路/放梯/啃食姿势，状态与不显示梯子的外观相互矛盾。
- **为何不属于已接受 OBS**：R18/R19 的 ±0.5px 文字取整、preview idle 无像素差、诊断字段卫生均非此状态；FIDELITY_GATES G2 明确要求“状态被打断（冰冻/…）…不会残留旧 clip/旧 blend”，本处是旧 clip 残留，且本席首次在 Immobilized 非吃食 DetachShield 三入口复现。R20/R124 仅处理 render group；R20/R21 的 walking/placing 破盾场景没有黄油/ice 冻结，R16/R20/R121 的冻结破盾只覆盖 EatingActive=true，所以不是重开旧 FAIL。
- 未将 §8.11/§8.12 deferred 计为 PASS/FAIL；也未把 scratch runner 的临时 quoting 噪声计产品问题。

## 5. 新方法 / 已做 / 未做 / 最终判定

- **本轮换的新方法**：① 把 R124 修复放回 `DetachShield` 完整生命周期，在 `Immobilized` 非吃食状态（butter、IceTrap；Walking、PLACING、pre-beat Attacking）打断盾，检查 presentation 而非只看 state；② 不手调 Sync，使用真实 `_Process` 两帧验证生产自动路径；③ 源 `PlayReanim/SetFramesForLayer/UpdateAnimSpeed` 与项目 frozen 早退/正常 SeekWalkFrame 逐段对账；④ fresh 官方六跑、Core/gates、新 seed 双窗 scratch 并排证伪。
- **已做**：fresh 官方 M3/M2/M1 双窗六跑；fresh 主仓 build；Core 1999/0；两静态门禁；scratch 800/1280 双窗各 90/6；collect line evidence/SHA256；仓外只改 scratch，主仓未改 production/test/data。
- **未做 / 不冒称**：未改 product/test（按只读）；未修此 FAIL、未 commit；未自然打完整 20 波/奖励/存档；未跑 HD/全屏/1366 第三窗；所有 Godot 用 `--mute`，无实声听感；未重扫 4-1 之前或 W4 全量；deferred 未计。

## 6. 最终判定

**FAIL — W5-M3 第二十二轮 视觉 / 坐标 / 宽屏席（审定 HEAD `bfa87cd`、code R124 `5a9c6eb`，首通范围）：新 FAIL = 1，`W5-M3-R22-VIS-01`。**

R124 的 arm groups 在 new frozen 入口也复位为 1/0/0/0，但 Z_22 在黄油/ice 冻结且 `EatingActive=false` 的 walking / PLACING / pre-beat 状态被清空 LADDER 盾后，Body 仍 Hold 旧 `anim_ladderwalk`/`anim_placeladder`/`anim_laddereat` 与旧 cursor，违反源 `DetachShield → StartWalkAnim(0)` 立即切新 walk clip、cursor0、仅 rate=0 的语义；双窗四路各复现并持续到解冻。R124 现有官方全绿/Core1999/gates 不能覆盖此入口。按 FIDELITY_GATES §4，有新 FAIL 应打回修复后重走三遍独立验证，**本轮视觉席不能按 PASS 合并**。
