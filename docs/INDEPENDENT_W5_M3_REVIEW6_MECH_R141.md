# W5-M3 第六轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m3-review6-mech`（只读机制 / 音频席，未参与 W5-M3 实现）。
> Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review6`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`2d4c8dc9b57b57ed3c26ad777cd65fc467560deb`（`2d4c8dc`，W5-M3 第5轮 FAIL 全修 R110）。
> 开工时 `git status --porcelain` 为空（落盘时仅并行 DATA 席未跟踪报告）；本席未改 production/test、未 commit；仓内只新增本文件 `docs/INDEPENDENT_W5_M3_REVIEW6_MECH_R141.md`。
> 范围：按最新派工只验 5-3 / 5-2 / 5-1 边界与 R105–R110 近期改动；首通范围；W5 finished-adventure replay 按 `WORLD5_SCOPE.md` 明确 **deferred**，不作 PASS/FAIL 依据；磁力吸 Z22 梯子按 lead 裁定 + `WORLD5_SCOPE.md` §8.12 **defer 到 W5-M4 前，不阻断 M3、不声称已修**；未重扫 4-1 之前或第四大关旧全量。
> 证据根：`D:\all\项目\DSH工作区`（下文相对路径默认相对此根）；项目文件相对项目根；原版对照根=`work\pvz_research\_src\PvZ-Portable\src`（下称“源”）。

## 0. 结论（先给 lead）

**FAIL（第六轮机制 / 音频席，W5-M3 首通范围）— 新发现 3 条产品级 FAIL。** 官方探针双窗 72/0、R93 双窗 136/0、R49 双窗 144/0、Core 1975/0 与静态门禁本轮都真绿；R110 的三条目标修复（走入已有梯 0 draw 且不进 Attacking；已在吃→梯后来 2 draw + blend20；断头仍在吃开梯只留 bleed draw、不爬梯）在 fresh 官方日志与本席独立 control scratch 下成立。**但 R110 的 `EatingActive` 只接进了 3 条路径，仍有多处 `Phase == Attacking` 被当作 `mIsEating`；且 R110 新增的 Walking 梯子入口检查没有按原版吃拍门控，造成 R110 的新时序回归。**

| 新 FAIL | 严重度 | 一句话 |
| --- | --- | --- |
| **M3-R6-MECH-01** | 中高（G2 时序；R110 新回归） | R110 把 `TryStopForLadder` 放进 Walker 的 Walking 分支、`frameEvent` 门之前，于是**每个 Walking tick** 都查梯；源只在 `mZombieAge % aTicksBetweenEats == 0` 的 `CheckIfPreyCaught → EatPlant` 里查。Z_01(x=330) 走向已放梯 WALL_NUT：age **818 (%4=2)** 就开始爬（0 draw 正确，但太早），比同 seed 无梯 twin 的 Attacking/frameEvent 入口 age819 早 1t、比源首个吃拍 age820 早 2t；x=330..345 sweep 最多早 **3t vs 源吃拍**、早 **8t vs 项目自身 frameEvent**。 |
| **M3-R6-MECH-02** | 高（G2 / G7 RNG 流；5-3 首通可达） | Z_22 **刚进 Attacking 但首吃拍尚未到（EatingActive=false）**时梯子盾被 500 normal 打空：项目仍用 `Phase == Attacking` 当 eating，留在 Attacking、**0 draw**、Speed 仍 `.79941`（carrying 专属 .79..81）、WalkAnimation 仍 `anim_ladderwalk`、hardCut 仍 true，下一吃拍直接 `EatingActive=true` 继续吃；源 `DetachShield` 8869-8877 看 `mIsEating==false` → `StartWalkAnim(0)`：**2 draws**（.23..37 速度 + Rand(2)）、`anim_walk`、blend0、回 walking。 |
| **M3-R6-MECH-03** | 高（G2 / G7；5-3 首通可达） | Z_01 在 **Attacking 首吃拍之前（EatingActive=false，实测 age802）** 被致命 1000 normal 击杀：`ActorInstance.ApplyDamage` 仍以 `Phase == Attacking` 置 `_eatingWhenKilled=true` → `BeginDeath → RollStopEatingForDeath` **多 2 draws**（该次共 4 draws；同 seed 一 tick 前 Walking 击杀 control=2），Speed `.24424→.29965` 被多掷；源 `PlayDeathAnim` 8957 `StopEating()` 见 `mIsEating==false` 立即 return，只做 rate + Rand(100)=2 draws。 |

三条都由仓外 Core scratch 的真实 `ActorSimulation.Step` / `ActorSimulation.ApplyDamage` 的逐 tick RNG 计数 + 状态读数证明（不依赖听感）：`work\w5-m3-review6-mech-r141\scratch-probe-run.log`（51 行，7467 B，SHA256 `ABDB78C848F8CB9A9AD0364AED194E1334EDA27E5092D2471F0D7F5320FE3B7A`）。按 FIDELITY_GATES §4，只要有一条即打回修复并重跑三遍独立验证，本轮判定不可发布。

## 1. 本席 fresh 实跑（HEAD 2d4c8dc）

主仓 Debug solution 先经官方 runner 增量 build（已最新，0 错误）；随后本席在无 Godot 运行时强制 `dotnet build PVZGodotZP.sln -c Debug --nologo --no-incremental /clp:ErrorsOnly` 重建：**exit0，0 errors / 254 warnings，13.82 s**，并在此强制重建后的 DLL 上重跑 R105 双窗（tag 后缀 `b`）。

| 检查 | 结果 | 证据（相对 `D:\all\项目\DSH工作区`） |
| --- | --- | --- |
| 强制非增量 Debug 重建 | exit0；0 errors / 254 warnings；13.82 s | `work\w5-m3-review6-mech-r141\build-force.log`（86 B，SHA256 `BE81DE01FFA33B91071598CFCBC03B683EC873D75BFDA2E35C67780D218126A8`） |
| 官方 `R105W5M3Probe` 800×600（强制重建后） | exit0；**72 pass / 0 fail**；748 行 | `runs\w5m3r6mech_800b\run.log:588` SUMMARY；110305 B；SHA256 `DAE5EEBC8DBFDF5F0341387FE8D539F09110F7B5D1CAC29341A2476D0DB27FFC` |
| 官方 `R105W5M3Probe` 1280×720-Wide（强制重建后，`-NoBuild`） | exit0；**72 pass / 0 fail**；745 行；`:32` `WIDESCREEN attach root=LevelScene position=(133,0) size=(800,600) visible=(1066,600)` | `runs\w5m3r6mech_1280b\run.log:588` SUMMARY；109956 B；SHA256 `7623D23868D27677B22365D652F32292345C7E60897A47A741F391293866B29B` |
| 官方 `R93W5M2Probe` 800×600（locale-neutral runner 副本，`-NoBuild`） | exit0；**136 pass / 0 fail**；3942 行 | `runs\w5m3r6mech_m2_800\run.log`；598274 B；SHA256 `45C600A43D6B63668D5FA69E9A2B0CB44C445439ACD089B3FA9088B63ED36020` |
| 官方 `R93W5M2Probe` 1280×720-Wide（同上） | exit0；**136 pass / 0 fail**；3950 行 | `runs\w5m3r6mech_m2_1280\run.log`；599566 B；SHA256 `E3D289E052D090F9B4F1F378497C5C0E35E5D2C46298311D0B313E56C128DDB4` |
| 官方 `R49W5M1Probe` 5-1 边界 800×600（`-NoBuild`） | exit0；**144 pass / 0 fail**；`VALUES 91/0`；`R49 DIGEST battle=9C054AD5209480E2 len=1068`（`:259,:538`，未变）；3092 行 | `runs\w5m3r6mech_m1_800\run.log:2426` SUMMARY；431154 B；SHA256 `3B28A13F7DAE2A7A4E0A8E96B81AFE884454AD843620BA60CFE675DB18CD1B9D` |
| 官方 `R49W5M1Probe` 5-1 边界 1280×720-Wide（`-NoBuild`） | exit0；**144 pass / 0 fail**；`VALUES 91/0`；`R49 DIGEST battle=9C054AD5209480E2 len=1068`（`:259,:538`，未变）；3089 行 | `runs\w5m3r6mech_m1_1280\run.log:2426` SUMMARY；431191 B；SHA256 `0F16CF1E460BEC73059C35D9B8D2FD4657631C7D4FCB5FF2601590FA28749E3A` |
| Core 全量 `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --nologo` | exit0；**1975 passed / 0 failed / 0 skipped**；16 s | `work\w5-m3-review6-mech-r141\core-test.out`（800 B，SHA256 `C7680F3D35E950F3282625B7F11A0F137C97995E4D8B13CEB24966A60073F6C8`） |
| 静态门禁 | `CoordinateGate` PASS（205 files）；`LevelIdGate` PASS（185 files）；`git diff --check HEAD~1 HEAD` exit0 | 本席 console（`COORD_EXIT=0` / `LEVELID_EXIT=0` / `DIFFCHECK_EXIT=0`） |
| 本席仓外 Core scratch（新 FAIL 复现 + R110 control；见 §2、§3、§5） | exit0；输出见 §2 / §3 | `work\w5-m3-review6-mech-r141\scratch-probe-run.log`（51 行，7467 B，SHA256 见 §0）；`scratchcore\Program.cs` SHA256 `02934471087574F0A6C16E184CD8E63E7F16902B95018D10B5397224D88A9ED6`；csproj SHA256 `9BB3B955E3F56B6E596F709CA2E9222B0A0704D707F3EB8BBFF02E32EBCF3DEB` |

官方 runner：`work\r142-chooser-rerun.ps1`（R105，未改）；R93/R49 用同一 locale-neutral 副本 `work\r142-chooser-rerun-r8mech.ps1`（与官方仅删 `--locale/--lang` 两行，未改断言/产品）。全部 Godot runner 均 `--mute`。第一次（强制重建前）R105 双窗同样各 72/0：`runs\w5m3r6mech_800\run.log`（747 行；SHA256 `4FD0E9EC0541E55BCEFE6D0023BA43EC5738038F58B9E29BA32896166497B0CD`）、`runs\w5m3r6mech_1280\run.log`（745 行；SHA256 `687A4916613BE61180F18696C74C06308FBBC9AF0580DA30963AFA5505827A6C`）。本席**没有**跑 validate/golden/selftest/capability（机制席只 fresh 跑官方探针 + Core + gates），不把未跑项写成 PASS。

## 2. 新 FAIL 详证

### 2.1 M3-R6-MECH-01（中高，G2 时序；R110 回归）— Walking 梯子入口未按吃拍门控：Z_01 在首个吃拍前 2t（x=330）就开始爬梯

**原版（源）**
- `Zombie::UpdatePlaying` 4649-4657 的顺序是 `UpdateActions()` → `UpdateZombiePosition()`（4264 调 `UpdateZombieWalking`，每 tick 位移）→ `CheckIfPreyCaught()`。`ZombieNotWalking()` 3963 开头就是 `if (mIsEating || IsImmobilizied()) return true`；**只要还没 `StartEating()`（mIsEating=false），普通僵尸每 tick 继续走**。
- `CheckIfPreyCaught` 6866-6874：先算 `aTicksBetweenEats = TICKS_BETWEEN_EATS`（chilled ×2），`if (mZombieAge % aTicksBetweenEats != 0) return;`；只有吃拍才 `FindZombieTarget()` 6876 → 非心控 `FindPlantTarget(ATTACKTYPE_CHEW)` 6885 → `EatPlant(aPlant)` 6888。
- `EatPlant` 7044-7055 的梯子分支：`if (GetLadderAt(col,row) && type != DIGGER) { StopEating(); if (HEIGHT_ZOMBIE_NORMAL && mUseLadderCol != col) { height=HEIGHT_UP_LADDER; useCol=col; } return; }`。`StartEating()` 在 7057、且在梯子分支之后。`UpdateClimbingLadder` 由 `UpdateActions` 4437-4439 只在后续 tick 才做 altitude += .8 等。

**项目（HEAD 2d4c8dc）**
- R110 在 `src\Actors\WalkerComponent.cs:510-517`（Walking 分支、普通移动完成之后）新增：`if (!hasRivalTarget && hasPlantTarget && LadderClimbRules.TryStopForLadder(actor, plant, context.Host)) return;`。它位于 `:521-524` 的 `var frameEvent = ...; if (!frameEvent) return;` **之前**，且**没有 `age % eatPeriod == 0` 条件**：每个 Walking tick 只要 `TryGetPlantTarget(CHEW)` 有目标就查梯并 `BeginClimb`。
- 这与该段自己的注释“from the walking frame event when the target cell already has a ladder”（`LadderComponent.cs:27-33`）也不符：实际连 frame event 都不等。R110 前（R109）的检查只在 Attacking 分支的 `onEatBeat`（现 `WalkerComponent.cs:334-338`）；R110 保留了该处，又额外加了这条无门控的 Walking 入口。

**本席动态复现（仓外 Core scratch，seed 0x5A21；scratch log `:1-8, :35-51`）**
- 场景：Roof；`P_04 WALL_NUT`(x=200,row0,col2) + `Z_01`(x=330,row0)；`LadderHost.NullActorHost` 覆写 `HasLadderAt(2,0)=true` 自 tick0；`GroanCounter=1_000_000`；真实 `ActorSimulation.Step`。
- `:2` **age818（818%4=2）`phase=Walking climb=True alt=0.0 x=231.05→230.87 speed=.23640 anim=anim_walk2 eatTime=0.000 draws=0`——首个爬梯 tick 不是吃拍、也不是 Attacking。`:3` age819 alt=.8、`:4` age820 alt=1.6。`sawAttacking=false`、speed/anim 全程不变（0 draw 的 R110 目标成立）。
- `:6-8` 同 seed/同初始 x 的无梯 twin：**首个 `Phase=Attacking` 在 age819（819%4=3）**，x=230.70。即梯子存在时项目在**自己原本的 Attacking/frame-event 入口前 1 tick** 就停止走路开始爬。
- 源里 age818/819 都不是吃拍（`%4`=2/3），mIsEating 仍 false：僵尸应继续 `UpdateZombieWalking` 走路，直到 **age820** 的 eat beat → `EatPlant` 梯子分支才设 `HEIGHT_UP_LADDER/useCol`；下一 tick 才首次 +0.8 alt。本项目 at age818/819 已分别 alt0/0.8，**位置/altitude 轨迹最早 2 tick 偏离（x=330 标准情形）**。
- `:35-51` x=330..345 的 16 个起始 X sweep（同 seed）：15/16 在项目的无梯 twin Attacking 入口之前就开始爬，最大早 **8t**（x=333: age899 vs twin age907；x=342: age967 vs age975）；13/16 的爬梯 age 不是 4 的倍数（不是源吃拍）；对“源在目标进入攻击矩形后的首个 age%4==0”最大早 **3t**（x=337: 项目 age929（929%4=1）vs 源首个吃拍 932）。仅 x=338 的爬梯 age 恰好等于 twin 入口(936)，但 twin 入口本身比源吃拍晚 2t。

**影响与可达性**：R110 前只有 eat beat 才切爬；本改动令普通 Z_01 在“格子已有 Z22 放的梯 + 走到 WALL_NUT/TALL_NUT/PUMPKIN”时提前开始攀爬（x=330 标准官方探针位置早 2t；典型随机 X 最多早 3t 相对源、8t 相对项目自己的 pose 入口），`BeginClimb` 后 `ComponentOwnsWalk` 停走、`StepClimb` 以 `.8/t` 升 alt、speed<.5 时 `X-=.5`，由此走向、altitude 与落点时间线全偏。**RNG 不错（0 draw）、动画不错**，所以是时序/位置 FAIL，不是 RNG FAIL。5-3 首通自然可达（R110 官方探针的 ordinary Z01 用例路径本身）。
**修复方向（给制作者）**：把 Walking 入口的 `TryStopForLadder` 用源的吃拍门控：`var period = EatIntervalTicks(actor); var eatBeat = actor.AgeTicks > 0 && actor.AgeTicks % period == 0;` 仅 `eatBeat && !hasRivalTarget && hasPlantTarget && ...` 才调；或删掉这条 Walking 入口，继续只在 Attacking 分支 `onEatBeat` 调（`EatingActive` 已是 false，不会再重掷）。补 Core pin：x=330 梯子已在格，`LadderClimbActive` 首次为 true 的 `AgeTicks` 必须是 **820**（首个 `%4==0`），不是 818；并 pin twin 的 frame event age819 仍应是 Attacking 而非已爬。

### 2.2 M3-R6-MECH-02（高，G2 / G7；5-3 首通可达）— 首吃拍前盾被打空：项目当“在吃”，留在 Attacking、0 draw、保留 carrying 的 speed/anim；源是 StopEating 已返、从 walking 起步

**原版（源）**
- `Zombie::DropShield` LADDER 7592-7601：先 `DetachShield()` 再做 LADDER 破盾粒子；`DetachShield` 8859-8877：`mZombiePhase = PHASE_ZOMBIE_NORMAL; if (mIsEating) PlayZombieReanim("anim_eat", REANIM_LOOP, 20, 0.0f); else StartWalkAnim(0);`。
- **此状态的 `mIsEating == false`**：`StartEating()` 只在吃拍 `EatPlant` 7057 执行；项目“走 frame event 先摆出 Attacking 吃相”是 port 自有的提前姿态。`StartWalkAnim(0)` 6760 `PickRandomSpeed()`（此时 phase 已 NORMAL → `.23..37`）+ `Rand(2)` 6779 选 `anim_walk/anim_walk2`，blend=0（硬切）；共 **2 个共享 RNG draw**，并离开吃相、回到走路。

**项目（HEAD 2d4c8dc）**
- `src\Actors\ActorInstance.cs:1019-1043` 的 `shieldDepleted` LADDER 分支仍写 `if (Phase == ActorPhase.Attacking) { /* 保持 Attacking，仅 EatAnimTime=0/EatAnimLastTime=-1 */ } else Phase = ActorPhase.Walking;`（`:1034-1042`）。
- `src\Actors\ActorSimulation.cs:611` `var wasEatingBeforeShieldDrop = actor.Phase == ActorPhase.Attacking;` → `:625-626` `if (ladderShieldDrop && !wasEatingBeforeShieldDrop) actor.GetComponent<WalkerComponent>()?.StartWalkAnim(actor, host);`。Phase 是 Attacking 就跳过 `StartWalkAnim(0)`，于是没有 2 draws，也不把 Phase 改回 Walking。
- 同型 `Phase==Attacking` 还留在 mower 破盾 `ActorInstance.cs:968`（`if (Phase != ActorPhase.Attacking) Phase = ActorPhase.Walking;`，配合 `ActorSimulation.cs:611/625`）与 `ApplyShieldOnlyDamage` 的 `ActorSimulation.cs:1091`（Wall-nut Bowling 路径，非 5-3 首通）；本轮未分别单独计 FAIL，修 MECH-02 时应一并扫。

**本席动态复现（仓外 Core scratch，seed 0x5A41；scratch log `:15-26`）**
- 场景：Roof；非梯目标 `P_34 FLOWER_POT`(x=200,row0,col2，300 HP) + `Z_22`(x=330,row0)。Z_22 起手：`ShieldType=3 ShieldHealth=500 carrying=True Speed=.79941 WalkAnimation=anim_ladderwalk hardCut=True`。
- `:18` **age222（222%4=2）首入 `Phase=Attacking`，`EatingActive=false`，carrying=True，shield500/3，speed=.79941，anim=anim_ladderwalk**（这是 R110 自己的定义下的“Attacking 吃相但 mIsEating=false”合法状态）。
- `:19` 立即 `ActorSimulation.ApplyDamage(z, 500, DamageKind.Normal, host)`（清空 500 梯盾，未伤 body）：`died=False phase=Attacking eatingActive=False carrying=False shield=0/0 speed=.79941→.79941 anim=anim_ladderwalk→anim_ladderwalk hardCut=True→True drawsThisCall=0`。源应：2 draws（`NextFloatRange(.14)` + `NextBelow(2)`）、Speed∈.23..37、`anim_walk`、Phase=NORMAL/Walking。
- `:21-26` 后续 6 个真实 Step：一直 `phase=Attacking`，age223 仍 eatingActive=False；**age224（%4==0）直接 `EatingActive=true`** 继续吃，speed 仍 `.79941`、anim 仍 `anim_ladderwalk`、hardCut=true，plantHP 一直 300（未咬出伤害是因为该拍恰是 StartEating，未伤植物）。项目从未出现走路/StartWalkAnim(0) 的 2 draws；`anim_ladderwalk + .79941` 这种 carrying-only 状态被永久留在普通吃相上。

**影响与可达性**：5-3 pool 有 KERNEL_PULT（KERNEL 20 / BUTTER 40，R105 全部可种）、WALL_NUT/TALL_NUT/PUMPKIN 等 ladderTarget 与普通植物；Z_22 进 5-3 allowed。Z22 shield 500 可被若干发 KERNEL/BUTTER 打到仅剩 ≤40，在其走到普通植物（非 ladderTarget：向日葵/花盆/投手…）进入 Attacking 吃相而**还没到首个吃拍**的 ≤3 tick 窗口内，下一发命中打空盾即触发。每次触发少 2 个共享 MT19937 draw（后续黄油 1/4、groan、Foley pitch、波次随机全部错位），并保留 carrying 速度/走动画与错误状态机。G2/G7 产品级 FAIL。
**修复方向**：`DetachShield` 的 eating 判据改 `actor.EatingActive`（不是 Phase）：`ActorInstance.ApplyDamage` 的 `if (Phase == ActorPhase.Attacking)` 用 `EatingActive`；`ActorSimulation.cs:611` 的 `wasEatingBeforeShieldDrop` 改读 `EatingActive`，并在非 eating 分支确保 `Phase=Walking` + `LadderCarrying=false` 已先清，再由既有 `:625-626 StartWalkAnim(0)` 做 `.23..37 + Rand(2)`、anim_walk、blend0。补 Core pin：首吃拍前 Attacking + 清空 500 盾 → 2 draws、Speed∈.23..37、anim_walk、Phase Walking，下一吃拍正常 re-enter eating。

### 2.3 M3-R6-MECH-03（高，G2 / G7；5-3 首通可达）— 首吃拍前被击杀：`_eatingWhenKilled=Phase==Attacking` 多消耗 StopEating 的 2 个 draw 并重掷 speed/walk

**原版（源）**
- `Zombie::PlayDeathAnim` 8957 `StopEating();` 在死亡 rate/Rand(100) 等读取之前；`StopEating` 6800-6813 `if (!mIsEating) return;` 在 6805 清标志、6813 `StartWalkAnim(20)` 之前。`mIsEating` 只在吃拍 `EatPlant → StartEating` 7072 区之前；**首吃拍前为 false** → StopEating 立即返回：不 `PickRandomSpeed`、不 `Rand(2)`，然后只有死亡 rate 抽 + `Rand(100)`=**2 draws**（普通 Z_01）。

**项目（HEAD 2d4c8dc）**
- `src\Actors\ActorInstance.cs:1172-1184`：`var wasEating = Phase == ActorPhase.Attacking; if (wasEating) { _eatingWhenKilled = true; ... }`；`BeginDeath` `:1472-1482` `if (stoppedEating ...) GetComponent<WalkerComponent>()?.RollStopEatingForDeath(this, host);`；`RollStopEatingForDeath`（`WalkerComponent.cs:779-803`）`PickRandomSpeed` + `RollWalkAnimation`（各 1 raw draw）。
- 于是“刚进 Attacking、首吃拍未到、EatingActive=false”的僵尸被击杀时会多 2 draws 并把 speed/walk 重掷；同 R110 已承认 Attacking pose ≠ mIsEating（见 `ActorInstance.cs:418-423` 注释）。

**本席动态复现（仓外 Core scratch，seed 0x5A51；scratch log `:27-34`）**
- Roof；`P_04`(x=200,row0) + `Z_01`(x=330,row0)；`:29` 首入 Attacking **age802（802%4=2）**：`eatingActive=False health=270 speed=.24424 anim=anim_walk`。
- `:30` 致命 `1000 Normal`：`died=True phase=Dying deathStarted=True deathAnim=anim_death speed=.24424→.29965 anim=anim_walk→anim_walk drawsThisCall=4`。源应 2 draws（rate+Rand(100)），多 2 = StopEating 的 `NextFloatRange(.14)` + `NextBelow(2)`。
- `:31-32` 同 seed 同场景、一 tick 前 age800 仍 Walking 的 control 击杀：`draws=2`，speed/anim 不变（与源同）。`:33-34` control：真的吃过 ≥1 拍（`EatingActive=true`）后击杀 = 4 draws（正确，源 mIsEating true 时 StopEating→StartWalkAnim(20) 2 draws + rate + Rand100）。

**影响与可达性**：5-3 首通 allowed Z_01/Z_02/Z_22，KERNEL 20/BUTTER 40 等致命命中落在“frame-event 进 Attacking 之后、首个 4t 吃拍之前”的窗口（实测 age802，窗口 2-3t）时触发；每次多 2 个共享 RNG draw 且 Speed/WalkAnimation 值被多掷（死亡前保存的走值/动画也会被观察/被未来逻辑引用）。概率低于 MECH-02 但在 5-3 正常战斗可发生，G2/G7 产品级 FAIL。
**修复方向**：把 `_eatingWhenKilled` 的判据从 `Phase == ActorPhase.Attacking` 改为 `actor.EatingActive`（并保留 HeadDropped+EatingActive=true 的正确 2-draw 路径，因源 mIsEating 仍 true）；`BeginDeath` 的 `stoppedEating` 分支继续由该 flag 控制。补 Core pin：首吃拍前 Attacking 击杀 = 2 draws（与同 seed Walking control 相同），真吃后击杀 = 4 draws。

## 3. R110 声称修复的复核（本轮 fresh 通过 / 静态对源成立）

- **R110 真正 `EatingActive` 状态本身成立**：`WalkerComponent.cs:334-338` 在 Attacking 分支、`!HeadDropped` 早退之后、`onEatBeat` 上才 `EatingActive=true`；`:292-309` 的无食物 StopEating 分支只在 `EatingActive` 时重掷；`:277` rival 路径另行置 true（见 OBS）。fresh 官方 `runs\w5m3r6mech_800b\run.log:574`：`entryEatingActive=False entryEatTime=0.009 ... triggerAge=1064 (%4==0)`，后续 `phase=Walking climb=True useCol=2 ... speed=.24486816→.35263067 walkAnim=anim_walk actualClip=anim_walk hardCut=False activeBlend=True blendCounter=20` → “已在吃→梯后来”2 draws + blend20 成立（本席 scratch `:9-14` 独立 control：age636 EatingActive=true，开梯后 0/0/0 draws 到 age640（%4==0）切 Walking/climb，speed .30589→.35441，draws=2，hardCut=false）。
- **走入已有梯 0 draw / 不进 Attacking / speed+anim 不变**：fresh 800/1280 `run.log:489` 同值 `climb=True maxAlt=89.60005 useCol=2 falling=True wallHP=4000/4000 climbStepDraws=0 sawAttacking=False ateFlag=False speed=.31975013→.31975013 anim=anim_walk→anim_walk`。**但时序错，见 MECH-01**。
- **HeadDropped 仍在吃 + 梯出现**：fresh 双窗 `:582,:585`：`draws=[1,1,1,1]`、`phase=Attacking eatingActive=True headDropped=True climb=False useCol=-1 speed=.3124522→.3124522 anim=anim_walk→anim_walk wallHP=3996/3996` → 每 tick 仅 1 个 headless bleed `Rand(5)`，无 StopEating 2 extra draws、不爬梯。成立（本席未另重写该 control；官方 fresh 双窗日志+Core `W5M3R110Tests` 3 facts 均过）。
- **R109 的 carrying StopEating blend20 / carrying 吃完恢复 / KERNEL-BUTTER 音效 / ladder cue**：fresh R105 800b 全 72 项中相应项全过（`:574` `actualClip=anim_walk activeBlend=True blendCounter=20`；`:479 newCues=[ladder_zombie]`；`:254 kernelHitCues=[kernel_splat] butterHitCues=[butter]`）。R110 未改 Audio/Foley 代码。
- **音频资产复核（不改写听感 PASS）**：`Get-FileHash` 复核 4 个 ogg 与 R108/之前报告一致：`butter.ogg` 16569B `F55D9FAF0C35247EBEB67C0C4081DB95A4CC8FA4AF4C63A4B07342AE7960051D`；`kernelpult.ogg` 6047B `1C555F280B60985DF802EC676C455ABA2B2A82F2E8EF15754F53FC49EEFD02AD`；`kernelpult2.ogg` 8295B `4F152B11EC89EC766BC728FBF36C7C64DCF0ADE7AC6160C7B922519367D4FC8B`；`ladder_zombie.ogg` 9636B `F76F109142D084139BCEC99773DCC1241FAEC46ED0D33F21E52620422F737991`。本轮无音频新 FAIL；全部 `--mute`，只听 CueLog + 源码/资产，不做听感结论。

## 4. OBS（不计产品 FAIL）

1. **M3-R4-MECH-02 磁力×Z22**：按 lead 裁定 + `WORLD5_SCOPE.md` §8.12 继续 defer 到 W5-M4 前，本轮未修、未计 FAIL、不声称已修；未发现 5-3 白天自然可达的新磁力路径。
2. **同型残留（代码级，未单列 FAIL）**：`WalkerComponent.cs:275-279` 只要 Attacking 且 `TryGetZombieFoodTarget` 有 rival 就每 tick `EatingActive=true`（放在 `ChewZombieTarget` 前），而源 `EatZombie→StartEating` 也只在 eat beat；被催眠 Z（5-3 pool 含 HYPNO_SHROOM；allowed 没被催眠者除非被 charm）若 rival 在首吃拍前消失，项目 `:292` 会走 active 的 StopEating 分支多 2 draws，源 `mIsEating=false` 应 0 draw。本轮未构造 charm/rival fixture 动态证，不把它计入 3 条 FAIL，仅建议随 `EatingActive` 清扫一起对源（rival 路径也只有吃拍才 StartEating）。
3. **同型残留 `ActorInstance.cs:968`（mower 破盾）与 `ActorSimulation.cs:1091`（ApplyShieldOnlyDamage）仍用 `Phase==Attacking`**：与 MECH-02 同谓词；5-3 首通常规路径是 MECH-02 的动态证据，这两处未另行动态计条，修 MECH-02 时一并改为 `EatingActive`。
4. **R110 探针/测试盲区**：`W5M3R110Tests.WalkingIntoExistingLadder...` 与官方 `:489` 只 pin 0 draw / 未 Attacking / speed+anim 不变 / climb 成功，**没有 pin 首个 `LadderClimbActive` 的 AgeTicks/吃拍**；新增的“R110 headless”只测 HeadDropped 路径，没有覆盖“首吃拍前 Attacking 的盾破/击杀”。所以 72/0、1975/0 全绿漏过本轮 3 条。
5. **本席未做**：validate/golden/selftest/capability（未跑，不写成 PASS）；听感/录波（全 `--mute`）；全 20 波自然通关；1280 视觉像素（归 visual 席）；finished-adventure replay（deferred）。未重扫 4-1 之前 / W4 旧全量 / 磁力×Ladder 之外 W4 互动。

## 5. 本轮方法与边界（换的新角度）

- **不复用作者/前轮数字**：从 HEAD 2d4c8dc fresh 强制非增量 build（0 errors）→ fresh R105 双窗（强制重建后重跑 800b/1280b）→ R93 双窗 → R49 双窗 → Core 全量 → gates。
- **新角度 ①（本轮首测）**：同 seed **有梯 / 无梯 twin 逐 tick 对照**，读取首个 `LadderClimbActive` 的 `AgeTicks` 与 `%4`，再 sweep Z_01 起始 X=330..345，量化“项目开始爬 vs 源吃拍 vs 项目 frame-event Attacking 入口”的 tick 差 → 抓出 R110 的 Walking 门控回归（MECH-01）。此前 R1–R5 只看过爬梯时 draw/状态，未 pin 起始 age。
- **新角度 ②（本轮首测）**：真实 Step 让 **Z_22** 走到“刚进 Attacking、`EatingActive` 尚为 false”的精确 tick（age222），再以一次 500 normal 破梯盾，读 draws/Phase/Speed/WalkAnimation/hardCut 与后续 6 tick → 抓出 MECH-02（旧的 `Phase==Attacking` shield-drop 判据未随 R110 的 `EatingActive` 更新）。
- **新角度 ③（本轮首测）**：在同一“首吃拍前 Attacking”窗口对 Z_01 打致命 1000 normal，和同 seed 一 tick 前 Walking 击杀 control、以及真吃过（EatingActive=true）击杀 control 对比 draws 与 speed/anim → 抓出 MECH-03（`_eatingWhenKilled` 仍用 Phase）。
- **已读/核对**：`docs\FIDELITY_GATES.md` 全文；`WORLD5_SCOPE.md` 首通/defer 段与 §8.12；`W5_M3_R105.md`–`R110.md`（R110 全文、其余重点）；`INDEPENDENT_W5_M3_REVIEW1..5_MECH_R141.md`（R4/R5 full、R1–R3 结论/FAIL 摘要）；REVIEW1–5 DATA/VISUAL 结论摘要；`W5_M2_REVIEW15-17` 结论；项目 `src\Actors\WalkerComponent.cs`、`LadderComponent.cs`、`ActorInstance.cs`、`ActorSimulation.cs` 相关段；源 `Lawn\Zombie.cpp`：3961-3995、4111-4255、4435-4660、6649-6813、6824-6910、7033-7132、7546-7620、8846-8887、8951-8960 等，及 R110 diff。
- **未重扫**：4-1 之前 / W4 旧全量 / W5 finished replay；不重跑作者历史测试替代本轮证据。

## 6. 复现 / 证据索引

```powershell
# 项目根 D:\all\项目\PVZGodotZP；以下 work/... 相对 D:\all\项目\DSH工作区
# 强制 fresh Debug build
dotnet build PVZGodotZP.sln -c Debug --nologo --no-incremental /clp:ErrorsOnly
# 官方 R105 双窗（强制重建后 tag 后缀 b；R93/R49 用 h8mech runner 副本，见 §1）
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r6mech_800b -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r6mech_1280b -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5m3r6mech_m2_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5m3r6mech_m2_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5m3r6mech_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5m3r6mech_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --nologo
# 新 FAIL 的仓外 Core scratch（不写主仓，HEAD 2d4c8dc 的 src\Core,Data,Actors,Simulation + src\Level\LevelSceneRoute.cs 副本）
dotnet run --project work\w5-m3-review6-mech-r141\scratchcore\W5Review6Probe.csproj -c Debug --nologo
pwsh -NoProfile -File tools\fidelity\CoordinateGate.ps1
pwsh -NoProfile -File tools\fidelity\LevelIdGate.ps1
```

- fresh 官方日志：`runs\w5m3r6mech_800b\run.log`、`runs\w5m3r6mech_1280b\run.log`、`runs\w5m3r6mech_m2_800\run.log`、`runs\w5m3r6mech_m2_1280\run.log`、`runs\w5m3r6mech_m1_800\run.log`、`runs\w5m3r6mech_m1_1280\run.log`（SHA256 见 §1）；Core `work\w5-m3-review6-mech-r141\core-test.out`；强制重建 `work\w5-m3-review6-mech-r141\build-force.log`。
- 新 FAIL scratch：`work\w5-m3-review6-mech-r141\scratchcore\Program.cs`（自写，仓外）与 `work\w5-m3-review6-mech-r141\scratch-probe-run.log`（51 行，7467 B，SHA256 `ABDB78C848F8CB9A9AD0364AED194E1334EDA27E5092D2471F0D7F5320FE3B7A`）。该 scratch 只复制主仓 `src\Core,Data,Actors,Simulation` 与 `src\Level\LevelSceneRoute.cs` 到仓外（HEAD 副本；robocopy 排除 bin/obj），未改主仓任何 production/test 文件。
- MECH-01 关键行：scratch `:2-8`（`:2 age818 %4=2 climb=True 0 draw`；`:6-7` 无梯 twin 首 Attacking age819 %4=3）；`:35-51` sweep；代码 `src\Actors\WalkerComponent.cs:510-524`（Walking 入口在 521 的 frameEvent 前、无吃拍门控），`:334-338`（Attacking eat beat 正确）；源 `Zombie.cpp:3961-3966,4111-4155,4258-4264,4435-4439,4649-4657,6866-6891,7044-7057,4404-4433`。
- MECH-02 关键行：scratch `:18-26`（`:18 age222 Attacking EatingActive=False`；`:19` 500 normal 后 `draws=0 speed=.79941 anim=anim_ladderwalk`；`:22` age224 起 `EatingActive=True` 仍 Attacking）；代码 `src\Actors\ActorInstance.cs:1034-1042`（及 968）、`src\Actors\ActorSimulation.cs:611,625-626`（及 1091）；源 `Zombie.cpp:7546-7605,8846-8887,6722-6727,6754-6797,6800-6813,7044-7057`。
- MECH-03 关键行：scratch `:29-34`（`:29 age802 Attacking EatingActive=False`；`:30` 致死 1000 normal `draws=4 speed .24424→.29965`；`:31-32` Walking control `draws=2`；`:33-34` EatingActive=true control `draws=4`）；代码 `src\Actors\ActorInstance.cs:1172-1184,1459-1482`、`src\Actors\WalkerComponent.cs:779-803`；源 `Zombie.cpp:8951-8960,6800-6813,6722-6727`。
- 音频/其它本轮复核行：`runs\w5m3r6mech_800b\run.log:254,479,574,585,588`；`runs\w5m3r6mech_1280b\run.log:32,588`。

## 7. 最终判定

**FAIL — W5-M3 第六轮机制 / 音频席，HEAD 2d4c8dc，首通范围：新 FAIL = 3（M3-R6-MECH-01、M3-R6-MECH-02、M3-R6-MECH-03）。** 官方双窗 R105 72/0、R93 136/0 ×2、R49 144/0 ×2（digest `9C054AD5209480E2` len1068 未变）、Core 1975/0、gates PASS 均成立；R110 的三条目标修复在 fresh 官方日志与独立 control scratch 下成立（走入已有梯 0 draw；已在吃→梯后来 2 draws+blend20；断头仍在吃开梯只留 1 bleed draw/不爬梯），KERNEL/BUTTER/ladder_zombie 音频与资产哈希未回归。但 R110 的 `EatingActive` 未被盾破/死亡分支采用，且它新加的 Walking 梯子检查不按吃拍门控：首吃拍前的 Attacking 窗口里盾破仍当在吃（0 draw、保留 `.79..81`/anim_ladderwalk，源应 2 draws + anim_walk）、致死仍多 2 draws（4 vs 2），走入已有梯还会提前 2~3t（标准 x=330 2t；sweep 最多 3t vs 源 / 8t vs frameEvent）开始爬。磁力×Z22 按 lead/SCOPE §8.12 defer、未计 FAIL、未声称已修。按 FIDELITY_GATES §4 打回修复并重跑三遍独立验证。本席未改 production/test、未 commit；仓内只新增本文件。
