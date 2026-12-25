# W5-M3 第八轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m3-review8-mech`（只读机制 / 音频席，未参与 W5-M3 实现）。
> Timeline：`tree=tree-e9fc03cd373e4dd5`，本席 `task=w5-m3-review8`；项目 `D:\all\项目\PVZGodotZP`。
> 审定 HEAD=`942009e41f090ed9f89f5eef6e75c4e1b97eef2a`（`942009e`，W5-M3 第 7 轮 FAIL 全修 R112）。开工时 `git status --porcelain` 为空；本席未改 production/test、未 commit，仓内只新增本文件。
> 范围：只验 5-3 / 5-2 / 5-1 边界与 R105–R112 近期改动；首通范围；W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8#11 明确 **deferred**，不作 PASS/FAIL 依据；磁力吸 Z22 按 lead 裁定及 `WORLD5_SCOPE.md` §8#12 **defer 到 W5-M4 前，不阻断 M3、未修、不声称已修**；未重扫 4-1 之前或第四大关旧全量。
> 证据根：`D:\all\项目\DSH工作区`（下文无盘符的 `work/...`、`runs/...` 均相对此根）；项目文件相对项目根；原版对照根 `work\pvz_research\_src\PvZ-Portable\src`（下称“源”）。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第八轮机制 / 音频席（HEAD 942009e，首通范围）：新 FAIL = 1（M3-R8-MECH-01，中）。**

R112 的三条机制修复在 fresh 官方日志与本席独立 Core scratch 下成立：爬梯每 tick 补回源 `_ground` 步态 X 并逐 tick 走到 exit/fall/landing 全链 203 tick 对上（5 个新/旧 seed，含 chilled 与中途撤梯）；pre-beat `Attacking && !EatingActive` 梯到 0 draw、游标不清零、无 blend20；已吃→梯后来触发 tick 同 tick 推进（local=perTick、blend 19→15）。R7-DATA-01 断头 rival 门用两个新 seed 复核成立。官方 R105 双窗 75/0（强制重建后 800b/1280b 亦 75/0）、R93 双窗 136/0、R49 双窗 144/0（digest `9C054AD5209480E2` 未变）、Core 1981/0、强制非增量重建 0 error、两道静态门禁 PASS 都是真绿。

**但 R112 只给“开始爬梯”这一条 `StopEating→StartWalkAnim(20)` 分支加了同 tick `UpdateReanim` 追补；普通吃→目标死亡/消失的 `StopEating→StartWalkAnim(20)` 仍把 walk cursor 留在 0，presentation blend 留在 20。** 源 `Zombie::Update` 在 `UpdatePlaying` 之后同 tick 必做 `Animate()`(4375) 与 `UpdateReanim()`(4400)，所以触发 tick 末应已是 cursor≈perTick、blend=19。fresh 官方日志 `runs\w5m3r8mech_800b\run.log:564` 直接记录普通 carrying StopEating 触发后 `blendCounter=20`，且 `R105W5M3Probe.cs:499` 把这个 20 写成了 PASS 条件（错误 oracle 的绿灯）；本席 scratch P4 另证 cursor 为 0（应 perTick）。这是 5-3/5-2/5-1 最普通的“吃完植物恢复走路”路径，属 G2 状态机/动画时序，不是 RNG 错。

| 新 FAIL | 严重度 | 一句话 |
| --- | --- | --- |
| **M3-R8-MECH-01** | 中（G2 同 tick 更新 / blend；普通吃→走每处） | 吃中目标死亡/消失 → `StopEating→StartWalkAnim(20)` 的触发 tick 没有源 `UpdateReanim` 的同 tick 推进：`WalkLocalFrame=0`、presentation `MaxBlendCounter=20`；源应 cursor≈perTick、blend=19。R112 只在 `BeginClimb` 分支追补，普通路径（Z_01 等吃完植物、Z_22 carrying 吃完植物）仍整 tick 滞后。 |

## 1. 本席 fresh 实跑（HEAD 942009e）

先经官方 runner 增量 build 并跑 R105 双窗，再 `dotnet build PVZGodotZP.sln -c Debug --nologo --no-incremental /clp:ErrorsOnly` 强制重建（exit0，0 errors / 255 warnings，14.87 s），在强制重建后的同一 DLL 上重跑 R105 双窗（`*b`）与 Core 全量。R93 / R49 用同一 locale-neutral 副本 `work\r142-chooser-rerun-r8mech.ps1`（与官方只差去掉 `--locale/--lang`，未改断言/产品）。全部 Godot runner `--mute`。

| 检查 | 结果 | fresh 证据（相对 `D:\all\项目\DSH工作区`） |
| --- | --- | --- |
| 官方 R105 800×600（首次，含 runner build 0 warnings/0 errors，6.49 s） | exit0；**75 pass / 0 fail**；779 行 | `runs\w5m3r8mech_800\run.log:596` SUMMARY；115713 B，SHA256 `10B2E5BA62F1841A0227BA2741AA01C4CFB601017A313ACA350E90E40ED3A851`；`:489,:575,:576,:592` 为 R112 新/改断言 |
| 官方 R105 1280×720-Wide | exit0；**75 pass / 0 fail**；781 行；`WIDESCREEN attach … visible=(1066,600)` | `runs\w5m3r8mech_1280\run.log:596`；116187 B，SHA256 `920027CE7680C1BE82BF381C7064510B92A16587E6E50DF51FB31441093260B9` |
| 官方 R93 M2 5-2 800×600 | exit0；**136 pass / 0 fail**；3945 行 | `runs\w5m3r8mech_m2_800\run.log`；598228 B，SHA256 `BFEF43C12F7544BD50280A5D114D6DDFD745B45DDB78F2C87B6EFFB493CA59FC` |
| 官方 R93 M2 5-2 1280×720-Wide | exit0；**136 pass / 0 fail**；3953 行 | `runs\w5m3r8mech_m2_1280\run.log`；599567 B，SHA256 `4632E0D5662CFB94A818A3722EDF9670C19244C5C93B77ADAB3C508E8539867F` |
| 官方 R49 5-1 边界 800×600 | exit0；**144 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len1068 | `runs\w5m3r8mech_m1_800\run.log:258,:536`；429001 B，SHA256 `8E91012D49B2FDE08F4CD7496DB121340E7160496CB74B714106281F296DC151` |
| 官方 R49 5-1 边界 1280×720-Wide | exit0；**144 pass / 0 fail**；digest 同值 | `runs\w5m3r8mech_m1_1280\run.log:537`；429014 B，SHA256 `DD33AC92ED933FEDC42D43BDCC82D6060BE1A8022D90D85D2958595CCAFAD298` |
| 强制非增量 Debug 重建 | exit0；**0 error / 255 warning**；14.87 s | `work\w5-m3-review8-mech-r141\build-force.log`（86 B，SHA256 `F845D61B2F27B87C31E7CD6693D9EA852EF8CBDE2A703BD66C992C470A935313`） |
| 官方 R105 800×600（强制重建后） | exit0；**75 pass / 0 fail**；784 行 | `runs\w5m3r8mech_800b\run.log:596`；116473 B，SHA256 `D4311B3055A31429BB1058F543AE6D71C6733361EAF5C64D9EA1900C2165ACE3` |
| 官方 R105 1280×720-Wide（强制重建后） | exit0；**75 pass / 0 fail**；776 行；`:32 visible=(1066,600)` | `runs\w5m3r8mech_1280b\run.log:596`；115546 B，SHA256 `7ABA515299B5E9DEDAABBDE124C1C7FCA582C22BACF65C16CFA157377347795F` |
| Core 全量（强制重建后） | exit0；**1981 passed / 0 failed / 0 skipped**；22 s | `work\w5-m3-review8-mech-r141\core-test-after-force.out`（334 B，SHA256 `33CDAD6937D556C406E411140FF66A23040B889A3F73F1BEA050400518EA73B3`） |
| 静态门禁 / diff | `CoordinateGate` PASS（205 files）；`LevelIdGate` PASS（185 files）；`git diff --check HEAD~1 HEAD` exit0 | `work\w5-m3-review8-mech-r141\coord-gate.log`（SHA256 `8DBEC905EE1A9E4B4E4148A561EBEA7942F9AF18B0DE1EA97AFE52043AB8A42F`）、`levelid-gate.log`（SHA256 `76579964643719C87F33821A6738B909D36AC0159D6234904D00A51D5F59D955`）；console `COORD_EXIT=0 / LEVELID_EXIT=0 / DIFFCHECK_EXIT=0` |
| 本席仓外 Core scratch（复验 R112 + 新 FAIL 动态证据） | exit0；68 行，**ok=36 / bad=3**（3 个 bad 全是同一条 M3-R8-MECH-01 的三个实例） | `work\w5-m3-review8-mech-r141\scratch-probe-run.log`（12048 B，SHA256 `99E1EB9B04C3E37A844E0990998F7809DB5FD92160962E82ACB0649AF4A07518`）；`scratchcore\Program.cs`（283 行，20527 B，SHA256 `46CB7204037EC9335932C9736FEC2AB33FC076D3ECFA6D8DF88EAE353237A859`）；csproj 502 B `5C2B21AFBF4C15D2BECDFD5BCBEC9F447CA8C813F52CB24E4C7EB6D107BD824E` |

**未跑/不宣称**：本席未跑 validate-data、golden、selftest、capability（机制席只 fresh 跑官方机制探针 + Core + gates）；未做实际听感/录波，音频只验 `--mute` CueLog 与资产 SHA256；未做 1280 视觉像素/听感；未重验 W5 finished replay 或磁力×Ladder（明确 deferred，不计 FAIL/PASS）。

## 2. 新 FAIL 详证

### 2.1 M3-R8-MECH-01（中；G2 同 tick / blend）— 普通 `StopEating→StartWalkAnim(20)`（吃中目标死亡/消失）的触发 tick 仍缺源 `UpdateReanim` 同 tick 推进；R112 只补了爬梯分支

**原版（源）**
- `Zombie::Update` `:4311-4400`：`UpdatePlaying()` 在 `:4363`；之后同 tick `Animate()` `:4375`，末尾无条件 `UpdateReanim()` `:4400`（`mX=static_cast<int>(mPosX)` 之后）。`UpdatePlaying→CheckIfPreyCaught` 的 `StopEating` 就在 `UpdatePlaying` 里。
- `Zombie::StopEating` `:6800-6813`：若 `mIsEating`，置 false；`aBodyReanim && mZombieType != ZOMBIE_SNORKEL` → `StartWalkAnim(20)`；随后 `UpdateAnimSpeed()`。
- `Zombie::StartWalkAnim(20)` `:6754-6798` 走 `PlayZombieReanim("anim_walk"/"anim_walk2", REANIM_LOOP, 20, 0.0f)`；`PlayZombieReanim` `:2898-2910` → `Reanimation::PlayReanim`。`Reanimator.cpp:1335-1345`：`if (theBlendTime > 0) StartBlend(theBlendTime);`；`SetFramesForLayer` 只重置 `mAnimTime=0 / mLastFrameTime=-1`（`:1065-1073`）。`StartBlend(20)` `:1083-1094` 把每轨 `mBlendCounter=20`。
- 同 tick 末尾 `UpdateReanim → Reanimation::Update` `Reanimator.cpp:427-434`：`mAnimTime += 0.01*mAnimRate/mFrameCount`（→ 触发 tick 末帧位置已为 `rate/100*(FrameCount-1)/FrameCount` = 本席下文 perTick）；`:505-509` 每轨 `if (mBlendCounter>0) mBlendCounter--`（→ **19**）。所以触发 tick 的状态是 **cursor≈perTick（不是 0）、blend=19（不是 20）**。

**项目（HEAD 942009e）**
- `src/Actors/WalkerComponent.cs:287-430` 的 `Attacking` 分支：无 rival/无植物/心控分支 `:320-366` 在 `EatingActive==true`（`wasEating`）时调用 `PickRandomSpeed`/`RollWalkAnimation`（`:331-346`，即 `StartWalkAnim(20)` 的等价物，hardCut=false），然后 `:352-353` `WalkFrame=0; WalkFrameCursor=0`，`:349` Phase=Walking，return。**本 tick 后续没有 walk 时钟推进。**
- `WalkerComponent.Tick` `:171-209` 唯一新增的同 tick 追补在 `:200-206`，条件为 `!climbingBefore && LadderClimbActive && ComponentOwnsWalk && phaseBefore == Attacking`（即只在 `TryStopForLadder→BeginClimb` 分支）。普通吃→目标消失不会满足 `LadderClimbActive`，故不进该追补。R112 报告 §3 自己也把范围限定为“若本 tick 在 TickActions 内开始爬”。
- 表现层 `src/Presentation/Actors/ActorSprite.cs:843-870` `SeekWalkFrame`：`switched && blendTicks>0` 时 `StartBlend(20)`（`:846-847`）；`StepBlendTick` 只在 `!switched && localFrame 变了`（`:864-865`）或 R112 新增的 `switched && blendTicks>0 && |localFrame|>0.0001`（`:866-867`）。普通 StopEating 触发 tick 的 `localFrame==0`，故不走第二条 → **blend 停在 20**；下一 tick `localFrame=perTick` 才 19。整条 blend/游标序列滞后一个 100Hz Update。
- **错误 oracle 绿灯**：`src/Dev/R105W5M3Probe.cs:499` 的 R109 carrying StopEating 断言写死 `r109CarryBody?.MaxBlendCounter == 20`（`r109GoneT < 12` 的 gone tick 后同 tick `SyncVisualFrame` 读到）。fresh 官方 `runs\w5m3r8mech_800b\run.log:564`（1280b 同）因此记录 `activeBlend=True blendCounter=20` 并 PASS。按源此处应为 19；`75/0` 结构上抓不到本条。

**本席独立动态复现（仓外 scratch P4，真实 `ActorSimulation.Step` / `ApplyDamage`，未写主仓）**
- 场景：无梯，P_04 x200 + Z_01 x330（0x5A23、0xA881）或 P_02 x200 + Z_22 x330 carrying（0xA882）→ 真实 Step 到 `EatingActive==true` → 再吃 5 tick → `ActorSimulation.ApplyDamage(植物, 1_000_000, Normal, host)` 使其死亡 → 下一 tick 即 `CheckIfPreyCaught` 无目标 → `StopEating→StartWalkAnim(20)`。
- `scratch-probe-run.log:41-58` 三例触发 tick 末（Step 返回后）：`phase=Walking eatingActive=False hardCut=False`，**`WalkLocalFrame=0.000000`**，`perTick=0.153861`（Z_01 0x5A23，rate 15.72058）/ `0.156418`（Z_01 0xA881，rate 15.98179）/ `0.349019`（Z_22 carrying 0xA882，rate 35.66061）；`dX=0.00000`（源此 tick `UpdateZombieWalking` 仍见 mIsEating=true，X 不动——这点正确）；`draws=2/2/1`（Z_01 重掷 Speed+Rand2，carrying 只重掷 Speed，RNG 正确）。
- 随后每 tick：`+1t local=perTick`、`+2t local=2*perTick`、`+3t 3*perTick`…，即从触发 tick 起**永远比源少一次 Update**（源触发 tick 末即 perTick，+1t 应 2*perTick）。Z_01 0x5A23：`0.000000 → 0.153861 → 0.307722 → 0.461583 → 0.615444`，源应 `0.153861 → 0.307722 → 0.461583 → 0.615444 → 0.769305`；另两例同型。`scratch-probe-run.log:42,48,54` 三条 BAD。
- 与官方日志互证：同一触发 tick 的 presentation `blendCounter=20`（`runs\w5m3r8mech_800b\run.log:564`），即表现层也停在 20；本席 Core 只需读 `WalkLocalFrame` 即可证明同 tick 更新缺位。

**影响 / 可达性**：5-3（以及 5-2/5-1）里每一次“正在吃的僵尸，其目标植物先死亡/被其他僵尸吃完/被铲掉”都会走该 `wasEating=true` 的普通无食物分支：Z_01/Z_02/Z_22 carrying 等；不是冷门边界。后果是恢复走路后的 walk 动画从 frame0 多停 1 tick、20 tick 的 blend 时序整条后移一 tick（起手两 tick 的混合系数与源不同），属 G2 动画衔接/时序产品级 FAIL；RNG 计数本身是对的，故不是 G7。它正是 R7-MECH-03 同一源规则 `Zombie::Update` 尾 `UpdateReanim` 在**另一入口**的未修版本。

**修复方向**：在 `WalkerComponent.Tick` 的 `TickActions` 之后，对“本 tick 由 Attacking 经无食物 `StopEating` 回 Walking 且 `wasEating=true`”再加一次 walk 时钟推进（`AdvanceGaitClockOnly`，**不要 X**：源此 tick `UpdateZombieWalking` 仍见 mIsEating=true）；`WalkRateFps` 已由重掷后的值给出。表现层因 `localFrame=perTick≠0` 会自动走 R112 已加的 `switched && blendTicks>0` 分支 `StepBlendTick()` 得 19。同步把 `R105W5M3Probe.cs:499` 的 `MaxBlendCounter==20` 改为 19 并 pin `WalkLocalFrame==perTick`；补 Core + official 对普通（Z_01）与 carrying（Z_22）目标死亡的回归。

## 3. R112 目标修复复验（通过的部分）与音频

以下均为本席 fresh `work\w5-m3-review8-mech-r141\scratch-probe-run.log`（下称 scratch）与 fresh 官方 `runs\w5m3r8mech_800b\run.log`（下称 800b）交叉证据。scratch 的 `gait` 是项目自身的源公式：`-(ground[frame+1]-ground[frame])*PixelsPerUnit*(WalkRateFps/100)*ZombieScale*方向`（`WalkFrame/WalkRateFps` 取 Step 前）；`perTick=rate/100*(FrameCount-1)/FrameCount`；`slow` 仅在 `LadderClimbActive && Speed<.5` 时取 `.5`（`LadderDefinition` 默认）。

| 项 | 本轮 fresh 证据 |
| --- | --- |
| **R7-MECH-01** 爬梯 `_ground` X：走入已有梯（P0，5 seed 0x5A21 + 新 0xA801..A804） | 首爬 age 820/684/680/580/656 均 `%4==0`、0 draw、`sawAttacking=False`、speed/anim 不变；随后**整段 203 tick（爬梯→exit→fall→落地）逐 tick** X、WalkLocalFrame、WalkDeltaX 全部对上：如 0x5A21 `actualDX=-75.5844 = gaitSum -19.0844 + slowSum -56.5`，`endX=154.9232=expX`；0xA801 -79.3628=−22.8620−56.5；0xA802 −80.3017；0xA803 −79.9528；0xA804 −79.9310；`badX=badL=badD=0`。官方 800b `:489` `midX=230.75815→228.07736 == expectedMidX`、`expectedMidGaitTotal=-.68079853`、`finalExpectedX=160.10303 finalGaitTotal=-14.154927`。旧 `-2.0 Ladder-only` 错 pin 已删、改为源 oracle。 |
| 爬梯 exit / 中途撤梯 / chilled（P6、P7） | 爬 3 tick 后撤梯的当 tick：`climb=False falling=True alt 2.4→1.4 dX=-0.28235==gait`、`local 38.5922→38.7458==+perTick`，随后 2 tick 落地对上（无 slow）。chilled（`ApplyChill(3000,.4)`，speed .36616）`rate=8.12097==baseRate 16.24193*.5`，203 tick 全程对上：`actualDX=-71.3450=gaitSum -14.8451 + slowSum -56.5`。 |
| **R7-MECH-02** pre-beat `Attacking&&!EatingActive` 梯到（P2，4 seed 0x5A51 + 新 0xA821..A823） | 0 draw；Phase Walking、EatingActive false、speed/anim 不变、`WalkHardCutPending=true`（hardCut/blend0）；`altAfter=0`；保留游标并前进一次：0x5A51 `local0=39.0407→39.14669=expLocal`、`dX=-0.13==expGait`；A821 38.0324→38.13889 dX -.19588；A822 38.0298→38.15056 dX -.14803；A823 39.0113→39.15110 dX -.17143；随后 203 tick tail 全部对上。官方 800b `:592` `local0=39.12981→39.267784`、`actualClip=anim_walk activeBlend=False`、`draws=0`、`hardCutAfterSync=False`（同步时已消费）。 |
| **R7-MECH-03** 已吃→梯后来（P1，4 seed 0x5A23 + 新 0xA811..A813） | 触发 tick：draws=2、`dX=0`（源此 tick 仍 mIsEating→无 X，正确）、alt=0、`localAfter==perTick`（.15386/.12693/.14763/.14151）、hardCut=false。之后 203 tick tail 逐 tick X=gait−slow、local+=perTick、alt+0.8、exit/fall 全对上。官方 800b `:575-576` `triggerLocal=.10864636==triggerPerTick`、`blendCounter=19`，+4t `local .54323184==expectedLocal`、`blend 19→15`、`X 230.14523→227.52359==expectedX`。**仅此冒梯入口；见 M3-R8-MECH-01。** |
| **R7-DATA-01** 断头 rival 门（P5，新 seed 0x6D448801/02） | 到 Attacking&&!EatingActive 后 200 Normal→HeadDropped：随后 8 tick 每 tick 仅 1 draw（bleed），始终 Attacking/EatingActive false，speed/anim 不变；再 1000 Normal：`DeathStarted`、`deathDraws=2`、speed/anim 不变。源 `CheckIfPreyCaught 6862 !mHasHead` 先于吃拍门/查询。与 `W5M3R112Tests.cs:148-214` 一致。 |
| **P3 Z_22 自然放梯完成→BeginClimb 同 tick**（新 seed 0xA841/0xA842，之前轮官方未单独 pin 此完成 tick） | `LadderComponent` 在 Walker 前（actors.json components health,armor,ladder,walker）：0xA841 placeTick=222 → climbTick=272 age273：`AddCalls=1`、`dX=-0.20274==frame0 gait`、`localAfter=.14174==perTick`、`alt=0`、`Phase=Walking carrying=False shield=0 anim=anim_walk speed .80132→.32648`、`draws=2`、`newCues=1 ladder_zombie`；随后 203 tick tail 对上（−89.2289=−32.7287−56.5）。0xA842 同型（climbTick=274 dX −.19952 local .13948）。 |
| KERNEL / BUTTER 命中 Cue | 800b `:254` `kernelHitCues=[kernel_splat] butterHitCues=[butter]`，无 generic hit/plastichit/shield_hit；R112 未改音频代码/资产。 |
| ladder_zombie 放置 Cue | 800b `:479` 放置完成 tick 恰一次 `newCues=[ladder_zombie]`；本席 P3 亦 `cue=ladder_zombie` 一次。 |
| 音频资产 SHA256（主仓 vs rebuild r6_en 各四份逐一同值） | butter 16569 B `F55D9FAF0C35247EBEB67C0C4081DB95A4CC8FA4AF4C63A4B07342AE7960051D`；kernelpult 6047 B `1C555F280B60985DF802EC676C455ABA2B2A82F2E8EF15754F53FC49EEFD02AD`；kernelpult2 8295 B `4F152B11EC89EC766BC728FBF36C7C64DCF0ADE7AC6160C7B922519367D4FC8B`；ladder_zombie 9636 B `F76F109142D084139BCEC99773DCC1241FAEC46ED0D33F21E52620422F737991`。 |

**音频结论**：R112 `git diff 39468f9..942009e --stat` 只改 `LadderComponent.cs`、`WalkerComponent.cs`、`ActorSprite.cs`、`ReanimPlayer.cs`、`R105W5M3Probe.cs`、两份 test 与 docs，无音频代码/资产改动；fresh CueLog 与哈希未回归，未发现新音频 FAIL。`--mute` 下不作听感/真实声卡延迟断言。

## 4. 新角度、旁证 OBS 与边界

- **新角度 ①（本轮首次）**：把 R7-MECH-03 的“同 tick `UpdateReanim`”规则从“已吃→梯子后来”的爬梯入口，扩到**所有** `StopEating→StartWalkAnim(20)` 入口（普通吃→目标死亡/消失、carrying 吃完植物），逐例量 `WalkLocalFrame` 对源 perTick；因此发现 R112 的追补只覆盖 `BeginClimb` 分支、普通路径仍整 tick 滞后（M3-R8-MECH-01）。
- **新角度 ②（本轮首次）**：对爬梯不止看 +4t，而是从首爬一路逐 tick 校验到 exit（alt≥90→FALLING，同 tick 还走 UpdateZombieFalling）、坠落到 alt=0 落地共 203 tick，覆盖 5 个 seed、chilled、中途撤梯、以及 Z22 自然放梯完成 tick；全部对上，证明 R112 没引入双时钟/双 X/边界漏步。
- **新角度 ③**：Z22 自然放梯完成 tick（`LadderComponent.Tick→AddLadder→DetachShield→StartWalkAnim(0)→BeginClimb`）因组件顺序（ladder 在 walker 前）在同 tick 得到 `AdvanceClimbGait`：draws=2、X gait frame0、local=perTick 全对（P3），与源 `UpdateLadder` 在 `UpdateActions` 内、`UpdateZombiePosition` 之后仍 `UpdateZombieWalking` 相符。
- **OBS-R8-01（既有 frameEvent pose 近似，不计新 FAIL）**：R112 修好 pre-beat 后，walk 游标从冻结时的值继续并在 transition tick 前进 +perTick；但进入 Attacking pose（walk frame event）到真实吃拍之间项目不走步（源一直走）。P2 测得 `extraPoseTicks` = 1/2/3/3（0x5A51 802→804、A821 789→792、A822 696→700、A823 608→612），即项目 local/X 比源少 these ticks 的 perTick/gait。此即 R6-DATA `:122`、R7-DATA `OBS-R7-01` 已记录、历轮未计的同型 pose 入点近似（且 R112 报告 §2 已明示接受），本轮沿用不计新 FAIL，只记录其残留量。
- **OBS-R8-02（静态风险，未动态复现，不计新 FAIL）**：R112 在 `ActorSprite.SeekWalkFrame` 对**所有** `switched && blendTicks==0` 调 `Body.ClearBlend()`（`ActorSprite.cs:853-854`）。源 `Reanimation::PlayReanim` 只在 `theBlendTime>0` 才 `StartBlend`；blend=0 时**不清**已有 `mBlendCounter`（`Reanimator.cpp:1335-1345`，递减 `:505-509`），旧 blend 会继续到耗尽。可及例：Z22 carrying 刚 `StopEating→StartWalkAnim(20)` 恢复走路（blend counter 20 刚起）后 <20 tick 内梯盾被打空 → `DetachShield 8859-8877` 在非吃时 `StartWalkAnim(0)`（`ActorSimulation.cs:625-626`）；源旧 StopEating blend 应继续，项目 R112 的 ClearBlend 会立刻清掉。R112 加 ClearBlend 是为 pre-beat（源从未进 eat/blend）；建议下一轮用 presentation probe 把“blend0 时源是否保留旧 blend”逐 case 对齐，或只在明确由 pose 近似产生的假 blend 上清。本席未做该 presentation 动态复现，故不改本轮 FAIL 计数。
- **deferred / 未重扫**：W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8#11 deferred；磁力×Z22 Ladder 按 §8#12 lead 裁定 defer 到 M4 前、不阻断 M3、未修、不声称已修；未重扫 pre-4-1、第四大关旧全量、其它 W4 互动矩阵；不把它们写成 PASS/FAIL。5-3/5-2/5-1 数据/预览/交互的 fresh 数据席证据见并行报告，本席未重跑数据审计。

## 5. 复现 / 证据索引

```powershell
# 项目根 D:\all\项目\PVZGodotZP；下面 work/...、runs/... 相对 D:\all\项目\DSH工作区
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r8mech_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r8mech_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5m3r8mech_m2_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5m3r8mech_m2_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r8mech_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r8mech_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
dotnet build PVZGodotZP.sln -c Debug --nologo --no-incremental /clp:ErrorsOnly
# 重建后：R105 800b/1280b（-NoBuild）、dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo
dotnet run --project work\w5-m3-review8-mech-r141\scratchcore\W5Review8Probe.csproj -c Debug --nologo
pwsh -NoProfile -File tools\fidelity\CoordinateGate.ps1; pwsh -NoProfile -File tools\fidelity\LevelIdGate.ps1
```

- 仓外 scratch 仅把主仓 `src/Core,Data,Actors,Simulation` 与 `src/Level/LevelSceneRoute.cs` 复制到 `work\w5-m3-review8-mech-r141\scratchcore`（未带 bin/obj；`WalkerComponent.cs` 与主仓 SHA256 同为 `7DEED4524EE7CB1ECE8E10B980A11D278E5AE8C0C1758700BA199BCFB7B85070`），自写 `Program.cs` 真实调用主仓 Core 类型 `ActorSimulation.Step/ApplyDamage`；未改主仓 production/test。
- **M3-R8-MECH-01 关键行**：scratch `:41-58`（P4 三例，`WalkLocalFrame=0` vs perTick .153861/.156418/.349019）与 `:42,48,54` 的 BAD；官方 `runs\w5m3r8mech_800b\run.log:564` `blendCounter=20`；项目 `WalkerComponent.cs:320-366,349-353,200-206`、`ActorSprite.cs:843-870`、`R105W5M3Probe.cs:499`、`W5M3R112Tests.cs:103-146`；源 `Zombie.cpp:4311-4400,4363,4375,4400,6754-6813,2898-2910`、`Reanimator.cpp:427-434,505-509,1065-1073,1083-1094,1335-1345`。
- **R112 目标修复关键行**：scratch `:6-15`（P0 五 seed 203 tick）、`:17-24`（P1）、`:26-33`（P2）、`:35-38`（P3）、`:63-67`（P6/P7）；官方 800b `:489`（P0）、`:575-576`（P1）、`:592`（P2）、`:479`（placement cue）、`:254`（kernel/butter）；项目 `WalkerComponent.cs:175-209,331-387,1086-1124,1126-1167`、`LadderComponent.cs:41-67,71-92,147-217`、`ActorSprite.cs:843-870`。
- **证据哈希**：见 §1 表；原始日志/程序/日志哈希均以本机 `Get-FileHash -Algorithm SHA256` 现算。`git status --short` 落盘时仅本报告未跟踪（本席只新增本文件）。

## 6. 最终判定

**FAIL — W5-M3 第八轮机制 / 音频席，HEAD 942009e，首通范围：新 FAIL = 1（M3-R8-MECH-01，中；G2 同 tick / blend）。** R112 三条目标修复（爬梯 `_ground` X / pre-beat hardcut 保游标 / 已吃→梯同 tick 推进）与 R7-DATA-01 断头 rival 门在 fresh 官方双窗 + 独立 scratch 下成立，官方 75/0 / 136/0 / 144/0、Core 1981/0、强重建 0 error、gates PASS 都是真绿；但相同源规则 `Zombie::Update` 尾 `UpdateReanim` 在**普通 `StopEating→StartWalkAnim(20)`**（吃中目标死亡/消失，5-3 常见）仍未同 tick 推进，官方 `R105W5M3Probe.cs:499` 把错误的 `blendCounter==20` 写成 PASS 条件（fresh 日志 :564）。按 `FIDELITY_GATES` §4，任一即打回修复并重跑三遍独立验证；本轮判定不可发布。磁力×Z22 与 W5 finished replay 仍按 SCOPE deferred，未计 FAIL/PASS；本席未改 production/test、未 commit，仓内只新增本文件。
