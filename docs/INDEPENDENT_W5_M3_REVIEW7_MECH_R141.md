# W5-M3 第七轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m3-review7-mech`（只读机制 / 音频席，未参与 W5-M3 实现）。
> Timeline：`tree=tree-e9fc03cd373e4dd5`，本席派工 `w5-m3-review7`；项目 `D:\all\项目\PVZGodotZP`。
> 审定 HEAD=`0037cbf6bdcb3dc91471d7dad69e6f1bd0346afc`（`0037cbf`，W5-M3 第 6 轮 FAIL 全修 R111）。开工时 `git status --porcelain` 为空；本席未改 production/test、未 commit，仓内只新增本文件。
> 范围：只验 5-3 / 5-2 / 5-1 边界与 R105–R111 近期改动；首通范围；W5 finished-adventure replay 按 `W5_SCOPE`/R96/`WORLD5_SCOPE.md` 明确 **deferred**，不作 PASS/FAIL 依据；磁力吸 Z22 按 lead 裁定及 `WORLD5_SCOPE.md` §8.12 **defer 到 W5-M4 前，不阻断 M3、未修、不声称已修**；未重扫 4-1 之前或第四大关旧全量。
> 证据根：`D:\all\项目\DSH工作区`（下文无盘符的 `work/...`、`runs/...` 均相对此根）；项目文件相对项目根；原版对照根 `work\pvz_research\_src\PvZ-Portable\src`（下称“源”）。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第七轮机制 / 音频席（HEAD 0037cbf，首通范围）：新 FAIL = 3（M3-R7-MECH-01、M3-R7-MECH-02、M3-R7-MECH-03）。**

R111 的 RNG / 真 mIsEating 主体修复在 fresh 官方日志、Core 全量和仓外独立 scratch 下成立：走入已有梯只在全局吃拍开始且 0 draw；预首吃拍破梯盾走 `StartWalkAnim(0)` 2 draws、回 Walking、普通速域/anim_walk；预首吃拍致死只 2 draws（真吃中对照 4 draws）；断头仍在吃开梯仅 bleed。官方 R105 双窗 73/0、R93 双窗 136/0、R49 双窗 144/0（digest 未变）、Core 1978/0、强制 Debug 重建 0 error、两道静态门禁 PASS 都是真绿；KERNEL / BUTTER / ladder_zombie Cue 与资产哈希未回归。

**但 R111 新写的“爬梯时只推进步态时钟、不走路”与源相反；新 pin 把错误 X 轨迹固化成绿灯。** 源在非 eating 的爬梯中仍执行 `UpdateZombieWalking`，除 `UpdateClimbingLadder` 的 `X-=0.5` 外还逐 tick 叠加 `_ground` 速度位移。R111 在 `AdvanceClimbGaitClock` 里把 `WalkDeltaX=0` 且不移动 X、还规定“Ladder-only X -0.5/tick”；独立 scratch 实测两段完整爬梯分别少走 **6.98362 px / 20.87694 px**。另两条是同一轮梯子状态机修复没收口的真表现偏差：梯子恰在首吃拍前 Attacking 窗到来时仍从 `anim_eat` 以 blend20/reset frame0 起走（源一直在走、无此 blend）；以及 StopEating→StartWalkAnim(20) 的触发 tick 没有像源一样在当 tick `UpdateReanim` 推进一步，blend/cursor 整 tick 滞后。

| 新 FAIL | 严重度 | 一句话 |
| --- | --- | --- |
| **M3-R7-MECH-01** | 高（G2/G7 轨迹；影响所有常规爬梯） | 爬梯只刷步态游标、不施加源 `UpdateZombieWalking` 的 `_ground` 水平位移；两段实测各少 6.98 / 20.88 px，官方 R111 pin `X -2.0/4t` 与 Core `x0-2.0` 固化错值。 |
| **M3-R7-MECH-02** | 中（G2 动画衔接） | 梯子恰在首吃拍前 `Attacking && !EatingActive` 窗口到来：走 `wasEating=false` 分支 0 RNG 正确，但未恢复走路表现；Phase->Walking 后默认从曾显示的 `anim_eat` 以 reset frame0、blend20 切回 `anim_walk`，源从未进吃相、应无中断继续原 `anim_walk`。 |
| **M3-R7-MECH-03** | 中（G2 时序 / blend） | 已吃→梯子后来触发 `StartWalkAnim(20)` 的同一 tick，R111 只重置 frame0 就返回，未执行源当 tick 的 `UpdateReanim`；官方日志在触发态为 blend20/local0、再 4 tick 为 16，源应为 19/local≈0.1539、再 4 tick 为 15/≈0.769。 |

## 1. 本席 fresh 实跑（HEAD 0037cbf）

先跑官方 runner 增量构建与 R105 双窗，再执行 `dotnet build PVZGodotZP.sln -c Debug --nologo --no-incremental /clp:ErrorsOnly` 强制重建；重建后重跑 Core 与 R105 双窗（下表用重建后的 `*b` 日志）。R93/R49 用同一 locale-neutral 副本 `work\r142-chooser-rerun-r8mech.ps1`（与官方只差去掉 `--locale/--lang`，未改断言或产品），均在强制重建前的同一 HEAD Debug 构建上执行。全部 Godot runner `--mute`。

| 检查 | 结果 | fresh 证据（相对 `D:\all\项目\DSH工作区`） |
| --- | --- | --- |
| 强制非增量 Debug 重建 | exit0；0 error / 254 warning；13.78 s | `work\w5-m3-review7-mech-r141\build-force.log`（86 B，SHA256 `965213C676CC34B316CDD5BA7CF112B531FE01FB82D0486AC3AC892459BE2B60`） |
| Core 全量（强制重建后） | exit0；**1978 passed / 0 failed / 0 skipped**；16 s | `work\w5-m3-review7-mech-r141\core-test-after-force.out`（334 B，SHA256 `1F2B77F66A90D616AA7C4965FA4ABF73F55D07A0946FD80C86F0C41817A601DB`）；重建前同数 `core-test.out`（800 B，`407BD78DA18DF05D7DFC5D9ED3D7CA624E434DFA6CBA7B7F4E0DBF2F4F32F240`） |
| 官方 R105 800×600（强制重建后） | exit0；**73 pass / 0 fail**；`WIDESCREEN attach … position=(0,0) visible=(800,600)`；749 行 | `runs\w5m3r7mech_800b\run.log:32,:589`；110660 B，SHA256 `5326662B589E229A59BA2BE94240B053D5562A2492DA58288F3999130FEE1DC8` |
| 官方 R105 1280×720-Wide（强制重建后） | exit0；**73 pass / 0 fail**；`:32 position=(133,0) visible=(1066,600)`；749 行 | `runs\w5m3r7mech_1280b\run.log:32,:589`；110656 B，SHA256 `4604889BCAC28826F9EF2C821CE745FFC85D13ACAD96B2B3BC672241716536D0` |
| 官方 R93 M2 800×600 | exit0；**136 pass / 0 fail**；3947 行 | `runs\w5m3r7mech_m2_800\run.log:3160`；598614 B，SHA256 `B80E87D8970AE03AE11DA681E19A54CA63F4F23BCDD79E528D980044E81302C9` |
| 官方 R93 M2 1280×720-Wide | exit0；**136 pass / 0 fail**；3953 行 | `runs\w5m3r7mech_m2_1280\run.log:3168`；599567 B，SHA256 `D9340738ACA399A48996D1D5E10E206B8F88F24D392E1C806D9045369B5655E3` |
| 官方 R49 5-1 边界 800×600 | exit0；**144 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len1068 未变 | `runs\w5m3r7mech_m1_800\run.log:259,:2426`；431154 B，SHA256 `A838300AFD0CE552F2AF7763FE1340FD72C899C66B2A56E8E6C0D1CFC488343E` |
| 官方 R49 5-1 边界 1280×720-Wide | exit0；**144 pass / 0 fail**；VALUES 91/0；同一 digest/len | `runs\w5m3r7mech_m1_1280\run.log:259,:2426`；431192 B，SHA256 `C7D8298ABE49345313E5CA2BEEFAD9C6DCFEB330C61A592BB8B37E12A9D6E340` |
| 静态门禁 / diff | `CoordinateGate` PASS（205 files）；`LevelIdGate` PASS（185 files）；`git diff --check HEAD~1 HEAD` exit0 | `work\w5-m3-review7-mech-r141\coord-gate.log`、`levelid-gate.log`；console `COORD_EXIT=0` / `LEVELID_EXIT=0` / `DIFFCHECK_EXIT=0` |
| 本席仓外 Core scratch（复验 + 新 FAIL） | exit0；52 行，8827 B | `work\w5-m3-review7-mech-r141\scratch-probe-run.log`（SHA256 `9EB88C133D61D930DD4E44DFBD48D132530BD63E7C0D20AD39777B31888C3BFD`）；`scratchcore\Program.cs`（14001 B，SHA256 `4EAA60F8367EAA3A5861EC0E86FA2A8812AFFF95104CAB250C60A884EA86C1BA`） |

**未跑/不宣称**：本席未跑 validate-data、golden、selftest、capability（机制席只 fresh 跑官方机制探针 + Core + gates）；未做实际听感/录波，音频只验 `--mute` CueLog 与资产哈希；未做 1280 视觉像素、掌读全 20 波自然通关；未重验 W5 finished replay 或磁力×Ladder（明确 deferred，不计 FAIL/PASS）。

## 2. 新 FAIL 详证

### 2.1 M3-R7-MECH-01（高；G2/G7）— 爬梯时只推进 `_ground` 步态游标而不施加源必须的水平位移；官方与 Core pin 固化错值

**原版（源）**
- 源 `Lawn/Zombie.cpp:4649-4654` `UpdatePlaying` 每 tick 的顺序是 `UpdateActions()` → `UpdateZombiePosition()` → `CheckIfPreyCaught()`；`:4435-4439` `UpdateActions` 在 `HEIGHT_UP_LADDER` 时调 `UpdateClimbingLadder()`。
- `Zombie::UpdateClimbingLadder` `:4404-4433`：找到梯子后 `mAltitude += 0.8f`；`mVelX < 0.5f` 才 `mPosX -= 0.5f`；达到 90 转 FALLING。这是**额外**位移，不是全部水平位移。
- 紧接着 `UpdateZombiePosition` `:4258-4264` **仍调用** `UpdateZombieWalking()`（只对 Bungee/Boss、RISING_FROM_GRAVE、ZOMBIQUARIUM 早退，未因 UP_LADDER 早退）。`ZombieNotWalking` `:3961-4027` 的受阻清单也没有 `HEIGHT_UP_LADDER`。爬梯者已 `StopEating`，或首次走入者本来 `mIsEating=false`，所以不命中 `:3963` 的 `mIsEating || IsImmobilizied()` 早退。
- `UpdateZombieWalking` `:4111-4154`：有 `_ground` 轨时 `aSpeed = aBodyReanim->GetTrackVelocity("_ground") * mScaleZombie`，普通非后退者在 `:4153` `mPosX -= aSpeed`。`PvzpLib/Reanimator.cpp:1266-1273` `GetTrackVelocity = (ground[after]-ground[before]) * 0.01 * mAnimRate`。故每 tick 源 X 位移 = `UpdateClimbingLadder` 的 `-0.5` **加** `_ground` 步态位移，而不是其中任一个。

**项目（HEAD 0037cbf）**
- `src/Actors/WalkerComponent.cs:175-184`：`ComponentOwnsWalk` 时只调 `AdvanceClimbGaitClock(actor)` 后 `return`，不调用 `AdvanceGait`，没有任何 X 位移。`:1052-1071` 的 `AdvanceClimbGaitClock` `WalkDeltaX=0`，只更新 `WalkRateFps/WalkFrame/WalkFrameCursor`。
- `ActorSimulation.cs:331-332` 在同一 tick 的组件前先 `LadderClimbRules.StepClimb`；`LadderComponent.cs:63-83` 只做 altitude、可选 `X-=0.5`、退出，未补 `_ground` 位移。R111 新加的回归 pin 把这个遗漏写成规范：`tests/PVZGodotZP.Core.Tests/W5M3R111Tests.cs:50-66`，尤其 `:66` `Assert.Equal(x0 - 2.0f, z.X, 3); // slow speed (<.5) Ladder X -0.5/tick only`。
- fresh 官方 R105 双窗 `runs\w5m3r7mech_800b\run.log:489,575`（1280b 同行号同值）还把它们写成 PASS 条件：`:489` `midX=230.75815→228.75815` 恰 -2.0；`:575` `X -2.0 from Ladder rules only` / “X/Y not gait-moved”。因此 73/0 不能反证，反而是错误 oracle 的绿灯。

**本席独立动态复现（仓外 scratch，真实 `ActorSimulation.Step`，未写主仓）**
- **A 走入已有梯（seed 0x5A21，Roof，P_04 WALL_NUT x200 + Z_01 x330，host HasLadderAt(2,0) 自 tick0）**：scratch `:5` 首爬 tick=819、**age820 %4=0**、当时 Walking、`sawAttacking=False`、`draws=0`、speed `.236396→.236396`、anim `anim_walk2→anim_walk2`。说明 R111 的吃拍门控/0 RNG 修复成立。
  - `:6-17` 爬梯内部（Step 前后都仍 `LadderClimbActive` 的 112 ticks）**每 tick 实际 dX 都 -0.50000**；例 n=1（age821，frame38，rate10.48592，groundDelta1.80000）源步态还应 `-0.18875`，故源应 `-0.68875`。n=20 到 frame40 groundDelta=0 的落脚段两者才暂同。合计 **projectActualDX=-56.00000；missingSourceGaitDX=-6.98362；sourceExpectedDX=-62.98362**，平均实际 -0.50000 vs 源应 -0.56235。
- **B 已在吃→梯后来（seed 0x5A23，先无梯真实吃到 `EatingActive=true` at age636，再 host 放梯）**：`:19-21` 首爬 age640 %4=0，Walking、`EatingActive=False`、2 draws、speed `.305891→.354407`、anim/actual应有 anim_walk（官方 `:574` 实际 Body clip `anim_walk`），alt0、local0、rate15.72058。即 R109/R111 的 StopEating 2-draw、重掷、blend20/hardCut=false 主体成立。
  - `:21-32` 完整 112 个内部 tick：**实际每 tick -0.50000**；n=1（frame0，groundDelta1.30000）源步态还 `-0.20437`，应 `-0.70437`；合计 **actual -56.00000；missing -20.87694；sourceExpected -76.87694**，实际均值 -0.50000 vs 源应 -0.68640。
- 计算口径不是本席自拟：`sourceGaitDX = -(ground[frame+1]-ground[frame]) * PixelsPerUnit * (WalkRateFps/100) * ZombieScale`，正是项目自己的 `AdvanceGait`（`WalkerComponent.cs:1090-1098`）对源 `GetTrackVelocity` 的逐 tick 公式；scratch 读取的是项目从原版解出的 `GroundFor(WalkAnimation)` 与 R111 自己刷新出的 `WalkRateFps`。源侧 `UpdateZombieWalking` 的 `GetTrackVelocity * mScaleZombie` 与 `AdvanceGait` 同式。没有猜常数。

**影响 / 可达性**：5-3 host allowed Z22 放梯后，普通/路障/梯子及后续被梯影响者爬梯都自然走这条路径（我们的 A/B 正是官方原本两场景的独立控制）。整段爬梯的 X 轨迹较源少走约 7.0 px（走入已有梯）或 20.9 px（已在吃后到梯），closing/落点/后续行走起始 X 均偏；这是绝对坐标逻辑不是纯视觉。G2/G7 产品级 FAIL。修复方向：给 `ComponentOwnsWalk` 的爬梯分支补回源 `UpdateZombieWalking` 在 `_ground` 上有速度时的 X 位移（`StepClimb` 之外），并同步修 R111 Core/official oracle；不要把 `Ladder-only X` 继续 pin 成 -0.5/tick。

### 2.2 M3-R7-MECH-02（中；G2）— 梯子恰在首吃拍前 Attacking 窗口到来：状态走 0-RNG 分支但呈现仍从 anim_eat 以 blend20/reset0 切回 walk，源应无中断走路

**原版（源）**
- `Zombie::CheckIfPreyCaught` `:6866-6874` 先以 `mZombieAge % aTicksBetweenEats` 门控，非吃拍 `return` 于 `:6871-6874`，根本不到 `FindPlantTarget`/`EatPlant`/`StartEating`。`StartEating` 只在 `EatPlant` `:7057` 之后的正常吃分支被调用；首吃拍前 `mIsEating==false`，不会 `PlayZombieReanim("anim_eat",…)`、不会 reset 走动画，也不存在 walk 起点的 StopEating blend。
- 若梯子在首吃拍前已在格：首个吃拍进 `EatPlant` `:7044-7055`；`StopEating` `:6802-6803` 因 `!mIsEating` 立即 return（无 RNG、无 StartWalkAnim），然后只置 `HEIGHT_UP_LADDER/useCol` 并 return。原本一直播放的 `anim_walk/_ground` 继续，完全不经过 `anim_eat`。

**项目（HEAD 0037cbf）**
- 项目在走动画 frame event 先进入 Attacking 姿态：`WalkerComponent.cs:540-559`（`Phase=Attacking`、`WalkFrame=0`、`WalkFrameCursor=0`、`EatAnimTime=0/-1`、`AdvanceEatReanim` 立即到 .009）；呈现层 `PlantZombieActors.cs:2288-2325` 在 Attacking 下 `SeekEatFrame` 选 `anim_eat`（fresh 官方 `:574` `entryPhase=Attacking entryEatingActive=False entryEatTime=0.009 … eatClip=anim_eat` 实证）。
- R111 新 Walking 入口只在“**此刻已有梯**”时绕过进 Attacking（`WalkerComponent.cs:530-537`）。如果 frameEvent 时无梯，稍后在 `Attacking && !EatingActive` 的 ≤3 tick 窗内梯子才被 Z22 `AddALadder`，则下一吃拍走 Attacking 分支 `:345-349` → `LadderClimbRules.TryStopForLadder`。`LadderComponent.cs:41-54` 的 `wasEating=actor.EatingActive` 为 false，故**不**调 StartWalkAnim（无 RNG 正确），清 phase/吃 cursor 后 `BeginClimb`（`:15-25` Phase Walking）。
- 接着同一项目 tick 的表现层 fallback：`PlantZombieActors.cs:2344` `walkBlend = _vaulting || State.WalkHardCutPending ? 0 : 20`，此状态 `WalkHardCutPending=false` → 20；`:2399-2405` `SeekWalkFrame(anim_walk, WalkLocalFrame=0, 20)`；`ActorSprite.cs:850-853` 发现当前 `anim_eat` → `anim_walk` 是 switched → `Body.StartBlend(20)`、`PlayBody(anim_walk)`，再 seek 0。源应仍在原来已推进的 anim_walk 游标上继续、没有从 anim_eat 的 blend。

**本席独立动态复现（scratch `:33-38`；Roof，P_04 WALL_NUT x200 + Z_01 x330，seed 0x5A51，host 在窗口内置梯等价于 Z22 此时 AddALadder）**
- `:35` 正常真实 Step 到首吃拍前：age802（%4=2）、Phase Attacking、EatingActive=False、health仍270/墙HP4000、speed `.244244`、`WalkAnimation` 字段仍 anim_walk（但 Phase Attacking 使实际 Body 选 anim_eat，`.009`）、`WalkFrame/Cursor=0`、`WalkHardCutPending=False`。
- 置 `HasLadderAt(2,0)=true`：`:36` age803 仍 Attacking 非吃拍、0 draw；`:37` age804（%4=0）**`Attacking→Walking, climb=True, alt=0, local 0→0, hardCut=false, speed .244244→.244244, draws=0`**；`:38` age805 alt0.8、local→.10604。即 RNG/Phase 的 wasEating=false 分支正确，但 presentation 必走上面的 anim_eat→anim_walk blend20/reset0 路径。
**影响**：5-3 首通 Z22 放梯与 Z01 首吃拍前姿态可同帧/近帧发生；这是 R111 为“梯已在格”新增的 Walking 门控未覆盖的同类中间窗。无 RNG 错，但 G2 状态被打断后的 clip/blend/首帧与源不符（原本连续步态被无端从 anim_eat 过渡且 cursor 归零）。计产品级动画衔接 FAIL；仅调 RNG 判据不算全修。

### 2.3 M3-R7-MECH-03（中；G2 同 tick 更新）— 触发 tick 的 StartWalkAnim(20)/游标未像源 `UpdateReanim` 同 tick 前进一步，官方 pin 20→16 是整 tick 滞后

**原版（源）**
- `Zombie::Update` `:4311` 在 `UpdatePlaying`（`:4363`；其中 `CheckIfPreyCaught→EatPlant→StopEating→StartWalkAnim(20)`）之后同 tick 仍执行 `Animate` `:4375` 与 `UpdateReanim` `:4400`。`UpdateReanim` `:5389` 调 `aBodyReanim->Update()`。
- `PvzpLib/Reanimator.cpp:427-434` 每次 `Update` 先 `mAnimTime += 0.01*mAnimRate/mFrameCount`；`:505-509` 再对每条 track `if(mBlendCounter>0) mBlendCounter--`。`StartBlend(20)` `:1083-1094` 把 counter 置20、保存当前 transform。所以 StopEating→StartWalkAnim(20) 在触发 tick 的 Update 之前发生：**同 tick 末尾已推进第一帧并把 BlendCounter 20→19**，不是等下个 tick。

**项目（HEAD 0037cbf）**
- `WalkerComponent.Tick` `:175-184` 的 `ComponentOwnsWalk` 快路径在 Tick 入口判定；已吃→梯子后来触发时入口仍 false，在后面的 `TickActions`→`TryStopForLadder` `LadderComponent.cs:47-57` 调 `StartWalkAnim`（`WalkerComponent.cs:909-945` 重置 WalkFrame/Cursor0）并 `BeginClimb` 置 ComponentOwnsWalk；函数随即 return，**同一 tick 不再进入快路径调 `AdvanceClimbGaitClock`**，项目也没有尾调用 AdvanceEatReanim，故新 walk frame0、blend20 留在原值。表现层 `ActorSprite.SeekWalkFrame` `:850-864` 在 switched 时只 `StartBlend(20)`/seek0、明确跳过 `StepBlendTick`（只有 `!switched && localFrame变化` 才 `:862-863` 递减），下一 tick 才第一次走 gait / blend。
- fresh 官方 R105 双窗（`runs\w5m3r7mech_800b\run.log:574-575`，1280b 同）实测该路径：触发态 `triggerAge=1032 … speed .25872046→.31790414 … hardCut=False, activeBlend=True, **blendCounter=20**`；从触发态再走4个真实 Step 后 `**local=0→0.55205524, cursor=0.55205524, rate=14.101411, blend=20→16**`。R111 新 pin `src/Dev/R105W5M3Probe.cs:502-505` 强制 `r111Blend0 == 20 && r111Blend4 == 16`，Core `W5M3R111Tests.cs:50-66` 也按从0起算，说明改的是“冻结后能推进”，但没对源校准触发 tick。
- 本席 scratch B `:20-21` 独立复核同状态：first climb age640（%4=0）时 `local=0.00000, rate=15.72058`、2 draws；下个 tick local才→0.1539。按源同 tick 的 `UpdateReanim`，触发态 walk cursor 应已约为 `rate*0.01*(FrameCount-1)/FrameCount = 15.72058*.01*46/47 ≈ 0.1539`，blend 19；再4 tick（共5次 Update）应约0.769、blend15，而项目是0.552055、16。
**影响**：StopEating→StartWalkAnim(20) 的梯子/吃中过渡每一处都晚一轮源动画；此处是 R111 本轮宣称已修的 mid-climb blend20 序列，故按 G2 计独立时序 FAIL。它也是 MECH-01 爬梯期间 1 tick 的低估之外另一笔误差，不靠 MECH-01 单独成立；若修 MECH-01 的位移仍需修本 tick 推进。

## 3. R111 目标修复复验（通过的部分）与音频

| 项 | 本轮 fresh 证据 |
| --- | --- |
| 走入已有梯仅在全局吃拍，0 RNG、无 Attacking | scratch `:5` age820%4=0、Walking进入、`sawAttacking=False`、0 draw、speed/anim不变；双窗官方 `:489` `ageAtClimb=608 mod4=0 climbStepDraws=0 sawAttacking=False ateFlag=False`、speed .31975013不变、最终maxAlt89.60005/useCol2/falling/Wall HP4000。R6-MECH-01 目标成立。 |
| 预首吃拍 Z22 梯盾 500 Normal 打空 | scratch `:41-46` 起点 age222%4=2 Attacking/EatingActiveFalse/carrying/Speed `.799412`/anim_ladderwalk/hardCutTrue；500后 **2 draws**、Phase Walking、carrying=false、shield0/0、speed `.281933`(.23-.37)、anim_walk、hardCutTrue(即表现硬切0)、EatingActiveFalse；随后5 tick保持Walking、0 draw。源 `DetachShield` 8859-8877 `mIsEating=false→StartWalkAnim(0)` 相符。R6-MECH-02 目标成立。Core `W5M3R111Tests.cs:70-100` 也过。 |
| 预首吃拍致死 vs 真吃中 | scratch `:49-52`：预首吃拍 age675%4=3 Attacking/EatingActiveFalse，1000 Normal→Dying/DeathStarted，**2 draws**、speed .286690不变/anim_walk2不变；真吃中 control EatingActive=true 同伤→**4 draws**（StopEating reroll2+death2）、speed→.320296、anim→anim_walk。源 PlayDeathAnim 8957 StopEating→mIsEating=false 立即返回相符。R6-MECH-03 目标成立。Core `:102-145` 过。 |
| 断头仍在吃 + 梯出现 | 双窗官方 `:586` `draws=[1,1,1,1] phase=Attacking eatingActive=True headDropped=True climb=False useCol=-1 speed/anim不变 wallHP3996/4000 health69`。R110 目标仍成立。 |
| KERNEL/BUTTER 命中 Cue | 双窗官方 `:254` `kernelHitCues=[kernel_splat] butterHitCues=[butter]`，无 generic hit/plastichit/shield_hit；R111 未改音频代码。 |
| ladder_zombie 放置 Cue | 双窗官方 `:479` 放置完成 tick 恰一次 `newCues=[ladder_zombie]`；R111 未改 LadderComponent/Audio。 |
| 音频资产 | 主仓和 rebuild 的 4 ogg 哈希与 R108~R6 报告一致：butter 16569 B `F55D9FAF0C35247EBEB67C0C4081DB95A4CC8FA4AF4C63A4B07342AE7960051D`；kernelpult 6047 B `1C555F280B60985DF802EC676C455ABA2B2A82F2E8EF15754F53FC49EEFD02AD`；kernelpult2 8295 B `4F152B11EC89EC766BC728FBF36C7C64DCF0ADE7AC6160C7B922519367D4FC8B`；ladder_zombie 9636 B `F76F109142D084139BCEC99773DCC1241FAEC46ED0D33F21E52620422F737991`。 |

**音频结论**：本轮 R111 `git diff efb3760..0037cbf --stat` 只改 `ActorInstance.cs`、`ActorSimulation.cs`、`WalkerComponent.cs`、`R105W5M3Probe.cs`、tests/docs，无音频代码/资产改动；fresh CueLog 与哈希未回归，未发现新的音频 FAIL。`--mute` 下不作听感/真实声卡延迟断言。

## 4. 方法（本轮换的新角度）、旁证与边界

- **新角度 ①（首次）**：不再只看爬梯开始 age 和 RNG，而把源 `UpdateActions→UpdateClimbingLadder` 与同一 tick `UpdateZombiePosition→UpdateZombieWalking` 两步对齐，量化 `_ground` 的水平贡献，并用项目自身 `GroundFor/AnimRateFps/AdvanceGait` 公式独立求和。此前各轮（含 R6）只接受了“Ladder-only X”注释，未与 `ZombieNotWalking` 清单核对，故遗漏。
- **新角度 ②（首次）**：构造“首吃拍前 Attacking 窗口内梯子才到”的中间时序：此前官方/核心只测“梯已在格才走入”和“已真吃→梯后来”，未测该窗口。由真实 Step 到 age802 状态，再 host 置梯并逐 tick读 Phase/EatingActive/Frame/HardCut/draw。
- **新角度 ③（首次）**：把 `StartWalkAnim(20)` 触发 tick 纳入比对，沿 `Zombie::Update` 同 tick `UpdateReanim`→`Reanimation::Update` 的 mAnimTime/blendCounter 顺序，发现 R111 只 pin 了“下个 tick 起不冻结”，没 pin 触发 tick 本身。
- **旁证/OBS（不另计 FAIL）**：R111 将 rival 的 `EatingActive=true` 改为只在全局吃拍执行（`WalkerComponent.cs:285-291`），不再每 tick 提前 true；本席未另建自然 Hypno 互吃逐 tick fixture，只做静态复核，不把它声称为新动态 PASS。断头 rival 仍先于 HeadDropped 分支查 `TryGetZombieFoodTarget`（`:286` 早于 `:335`），源 `!mHasHead` 在 `:6862` 对 rival/plant/StopEating 全部早退；属 R6 已提示的互吃边界、5-3 首通需 Hypno charm 且非本轮新改动，本轮不计新 FAIL，留作后继观察。磁力×Z22 按裁定/SCOPE§8.12 defer，未计 FAIL、未修。
- **已读/核对**：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` 首通/replay/§8.12；`W5_M3_R105..R111.md` 全文或关键结论（R110/R111 全文）；`INDEPENDENT_W5_M3_REVIEW1..6_{MECH,DATA,VISUAL}_R141.md` 逐轮结论与 R6 MECH 全文；`INDEPENDENT_W5_M2_REVIEW15..17_MECH_R141.md` 结论；`W5_M2_R96` replay deferred。原版直读 `Zombie.cpp:3961-4027,4111-4154,4258-4264,4311-4400,4404-4433,4649-4657,4938-4960,5284-5389,6649-6688,6722-6822,6866-6901,7033-7057,8846-8887,8935-9036`，`Reanimator.cpp:427-434,505-509,1083-1094,1266-1273`。项目 `WalkerComponent.cs`、`LadderComponent.cs`、`ActorInstance.cs:940-1080,1140-1210,1450-1505`、`ActorSimulation.cs:300-390,540-675,1080-1115,1185-1232`、`ActorSprite.cs:843-865`、`PlantZombieActors.cs:2270-2415`、测试 R111。
- **未重扫**：pre-4-1、第四大关旧全量、W5 finished replay、M4 debt、其它 W4 互动矩阵；未宣称这些 PASS/FAIL。

## 5. 复现 / 证据索引

```powershell
# 项目根 D:\all\项目\PVZGodotZP；下面 work/...、runs/... 相对 D:\all\项目\DSH工作区
dotnet build PVZGodotZP.sln -c Debug --nologo --no-incremental /clp:ErrorsOnly
dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r7mech_800b -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r7mech_1280b -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5m3r7mech_m2_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5m3r7mech_m2_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5m3r7mech_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5m3r7mech_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
dotnet run --project work\w5-m3-review7-mech-r141\scratchcore\W5Review7Probe.csproj -c Debug --nologo
pwsh -NoProfile -File tools\fidelity\CoordinateGate.ps1; pwsh -NoProfile -File tools\fidelity\LevelIdGate.ps1
```

- 仓外 scratch 仅把主仓 `src/Core,Data,Actors,Simulation` 与 `src/Level/LevelSceneRoute.cs` 复制到 `work\w5-m3-review7-mech-r141\scratchcore`（未带 bin/obj；哈希已证 WalkerComponent 与主仓相同），自写 `Program.cs` 真实调用主仓 Core 类型 `ActorSimulation.Step/ApplyDamage`；未改主仓 production/test。
- **MECH-01 关键行**：scratch `:5-17`（A：首爬 age820，112t actual -56 vs source -62.98362）、`:19-32`（B：age640/2draw，112t actual -56 vs source -76.87694）；项目 `WalkerComponent.cs:175-184,1052-1071`、`LadderComponent.cs:63-83`、`W5M3R111Tests.cs:66`；官方 `runs\w5m3r7mech_800b\run.log:489,575`；源 `Zombie.cpp:3961-4027,4111-4154,4258-4264,4418-4421,4437-4439,4649-4657`、`Reanimator.cpp:1266-1273`。
- **MECH-02 关键行**：scratch `:35-38`（age802 Attacking/EatingActiveFalse/local0/hardCutFalse → 放梯 → age804 Attacking→Walking climb=True local0 draws0）；项目 `WalkerComponent.cs:345-349,530-559`、`LadderComponent.cs:15-25,41-58`、`PlantZombieActors.cs:2288-2325,2344,2399-2405`、`ActorSprite.cs:850-853`；官方 `:574` 的 Attacking entry `eatClip=anim_eat`；源 `Zombie.cpp:6866-6874,7044-7057,6800-6813`。
- **MECH-03 关键行**：官方 `:574-575`（blend20→16、local0→.55205524、x-2）；scratch `:20-21`（触发态 local0/rate15.72058）；项目 `WalkerComponent.cs:175-184,909-945`、`ActorSprite.cs:843-864`、`R105W5M3Probe.cs:502-505`；源 `Zombie.cpp:4311-4400,5389`、`Reanimator.cpp:427-434,505-509,1083-1094`。
- 仓外 `work\w5-m3-review7-mech-r141\scratch-probe-run.log` 52 行、8827 B、SHA256 `9EB88C133D61D930DD4E44DFBD48D132530BD63E7C0D20AD39777B31888C3BFD`；构建/测试/各窗日志 SHA256 已在 §1。

## 6. 最终判定

**FAIL — W5-M3 第七轮机制 / 音频席，HEAD 0037cbf，首通范围：新 FAIL = 3（M3-R7-MECH-01 高，M3-R7-MECH-02 中，M3-R7-MECH-03 中）。** R111 对 R6 三条的 G/RNG/状态主体修正在 fresh 日志与独立 scratch 成立，官方双窗 R105 73/0、R93 136/0、R49 144/0（digest 未变）、Core 1978/0、强制重建 0 error、gates PASS；但爬梯 X 漏掉源 `UpdateZombieWalking` 的 `_ground` 位移且新 pin 把错值写到绿灯，另加两个该轮梯子过渡/同 tick 更新未尽项。按 `FIDELITY_GATES` §4，任一即打回修复并重跑三遍独立验证；本轮判定不可发布。磁力×Z22 与 W5 finished replay 仍按 SCOPE deferred，未计 FAIL/PASS；本席未改 production/test、未 commit，仓内只新增本文件。
