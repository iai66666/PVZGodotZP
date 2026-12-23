# W4 独立验证 #10 — 原版等价 / 机制 / 音频派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（fresh 第十轮，成员 `w4-review10-mechanism`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=e291b6bcd9ec9031680ca3b98f085914a03feadf`（Round20：死亡清 attached surprise、lethal 比盾 0 帧、Z06 mowerSquash 单派发）。开工 `git status --porcelain` 为空。
> 只读：本席未改 production/test、未 commit。主仓由本席新增的只有本报告；同时另一席新增了 `docs/INDEPENDENT_REVIEW10_VISUAL_R141.md`，本席未触碰。工作副本、独立探针和日志只在 `D:/all/项目/DSH工作区/work/r10mech/`、`runs/r10mech_*`。
> 口径：`[S]`=本地 `work/pvz_research/_src/PvZ-Portable/src`（GOTY 口径）；`[P]`=本席本轮 fresh、隔离 APPDATA 的真窗实跑/独立探针。未做新的 `[O]` 反编译；`[P]` 为 `--mute` 的 CueLog/状态层，不是人耳或波形。

## 0. 结论（先给 lead）

**FAIL（第十轮）。** Round20 点名的三条修复主链均已验证：R9-V（死亡开始立即清旧 surprise）PASS，R9-V2（同一击破盾+致死 0 帧）PASS，R9-M01 的目标症状（Z_06 READY mower 不再双派发、进入 51-tick LawnMoweredZombie squash、kills 只 +1）PASS。但给 Z_06 直接复制通用 Z_01 `mowerSquash` 后，露出并引入了 Newspaper 专属 MowDown 行为错误：**R10-M01（新 FAIL，中高）**。另确认同一 mower 单遍语义仍有旧缺口 **R10-M02（旧，中低）**。故本轮不能签 PASS。

| 项 | 第十轮判定 | 本轮实测/核心证据 |
| --- | --- | --- |
| R9-V 死亡清 attached surprise | **PASS（已关闭）** | 独立双窗：破盾后 12 tick 旧 surprise 仍在；致死调用当 tick 节点数 1→0、old queued/invalid、无新节点；随后 12 dying tick 仍 0。R164 双窗 R20 断言 63/0。 |
| R9-V2 lethal HitsShieldAndBody | **PASS（已关闭）** | 独立双窗：hp1/shield150 + 150 `HitsShieldAndBody` → Dying、hp0/shield0/type0、surprise 0→0、rip cue 0→1；12 tick 后仍 0。 |
| R9-M01 Z_06 READY mower 单派发 + 51-tick squash | **PASS（指定的双派发/缺失 squash 已关闭；但见 R10-M01）** | R164 双窗 + 独立双窗：T 进 `MowerSquashStarted`、Dying、未移除、hp0/shield0、kills+1、无 Puff、raw attached surprise；T+50 仍 `MowerSquashTicks=50`；T+51 只移除一次、kills 仍 +1、surprise 随 actor 消失。 |
| **R10-M01 [新] Z_06 普通 MowDown 漏 Newspaper 起始 DropHead / 错用通用头部粒子与臂图** | **FAIL（本轮新，中高；R20 数据修复不完整）** | 独立 800×600 + 1280×720 -Wide 同值：T 时 `HeadDropped=False`、无 Newspaper head 粒子；T+51 才吐出通用 `particles/ZombieHead.png` + `particles/ZombieArm.png`，没有 T 时的 `Zombie_paper_glasses` 第二 emitter，臂也未用 Newspaper 图 override。源 `Zombie.cpp:8625-8651,9293-9301,3562-3564,3847-3848`。 |
| **R10-M02 [旧] mower READY 触发后仍从表头重扫 Running，早于触发者且被 READY 跳过的无头僵尸被同 tick 二次命中** | **FAIL（旧缺口，R20 的“单遍”修复未覆盖；中低）** | 独立双窗：快照顺序 [early=headless, late=healthy]，1-1 row2 mower Idle 一次 Step → early 与 late 都 `MowerSquashStarted=true`/ticks0、`killsDelta=2`；源 `LawnMower.cpp:208-236` 单次 for-loop 对已经走过的 early 不会回头。 |
| 音频旧回归 | **PASS（状态/Cue 层）** | fresh `AudioRngR45` 33/0；`FoleyLiveProgressR50` 20/0；R10-M01 的 cue 时序错误归入 R10-M01，不另算。 |

## 1. 本轮 fresh 实跑（不引用作者 PASS 行）

| 检查 | 结果 | 日志（相对 `D:/all/项目/DSH工作区/`） |
| --- | --- | --- |
| 基线 | HEAD `e291b6bcd9ec…`；开工主仓干净（收尾另有 visual 报告，非本席） | 本会话；`work/r10mech/baseline-status.txt` |
| Build | `dotnet build PVZGodotZP.csproj --nologo -v q` → **exit0，0 errors，0 warnings** | `work/r10mech/build.log` |
| Core 全量 | **1867 passed / 0 failed / 0 skipped**，exit0 | `work/r10mech/core.log` |
| R164 burn/mower 800×600 | **63 PASS / 0 FAIL**，exit0；真窗 800×600 | `runs/r10mech_burn43/run.log:564-572` |
| R164 burn/mower 1280×720 -Wide | **63 PASS / 0 FAIL**，exit0；真窗 visible 1066×600 | `runs/r10mech_burn169_wide/run.log:564-572` |
| R131 HitFxLayer 800×600 | **103 pass / 0 fail**，exit0 | `runs/r10mech_131_43/run.log:1430` |
| R131 HitFxLayer 1280×720 -Wide | **103 pass / 0 fail**，exit0 | `runs/r10mech_131169w/run.log:1432` |
| AudioRngR45 | **33 checks / 0 failures**，exit0 | `runs/r10mech_audiorng45/run.log:192` |
| FoleyLiveProgressR50 | **20 checks / 0 failures**，exit0 | `runs/r10mech_foley50/run.log:335` |
| 独立 work-only 探针 `R10MechanismAuditProbe` 800×600 | **5 PASS / 3 FAIL**，exit1（2 条 FAIL 是 R10-M01 两个断言，1 条是 R10-M02） | `runs/r10mech_probe43b/run.log:98-380` |
| 独立 work-only 探针 1280×720 -Wide | **5 PASS / 3 FAIL**，exit1（与 4:3 同值） | `runs/r10mech_probe169/run.log` |

- R164/R131/Audio 用官方 `work/r142-chooser-rerun.ps1 -NoBuild`、新 tag、独立 APPDATA/LOCALAPPDATA/TEMP、locale=en、HD off、非全屏。独立探针在 `work/r10mech/repo`（`git archive HEAD` 隔离副本 + `.godot`/`assets_local` 拷贝）构建；只在副本新增 `src/Dev/R10MechanismAuditProbe.cs/.tscn`，主仓未改。
- 独立探针首跑 `r10mech_probe43` 的场景 D 把“快照较早 index”和“先 spawn”混为一谈；该次仅作探针调试，不作产品结论。最终以 `r10mech_probe43b` / `r10mech_probe169` 为准：先 spawn 两个健康 Z_01，再读取实际快照次序，将次序较早者置为无头，确保测试输入严格是 `[early=headless, late=healthy]`。
- R131 的 `r10mech_131_169` 是额外 1280×720 非宽屏配置（非正式证据）；正式 16:9 为 `r10mech_131169w`。R164 额外 `r10mech_burn169` 亦不计入。

## 2. Round20 指定修复复核

### 2.1 R9-V — PASS（已关闭）

- 端口 `src/Actors/ActorInstance.cs:1299-1307`：`BeginDeath` 在 StopEating/RNG/死亡 clip 之前先 `host.AttachmentReanimTypeDie(Handle, "Zombie_surprise")`；`Actor.cs:202-220` 只从 `_attachedOneShots` 中按 `ReanimName` 杀匹配者；`OneShotReanimEffect.cs:97-104` 立即 `Visible=false; RemoveChild; QueueFree`。
- 源 `[S] Zombie.cpp:8956` 在 `PlayDeathAnim` 的 StopEating 之前 `AttachmentReanimTypeDie(..., REANIM_ZOMBIE_SURPRISE)`；`Zombie.cpp:8959-8962` 之后才 `DropShield(1U)`。端口随后 `ActorSimulation.cs:683-703` 的 DropShieldAtDeath 仍可新建一个源有的 surprise；独立破盾→普通致死路径中盾已 0，无新节点。
- `[P]` 独立双窗：Z_06 state（1500,4）破盾后 12 tick 旧 surprise valid/queued=false；`ApplyDamage(10000,Normal)` 当 tick `oldRemoved=True`、`surprises=0`、`phase=Dying`；再 12 tick old invalid/count0。结果与 R164 两条一致。

### 2.2 R9-V2 — PASS（已关闭）

- 端口 `src/Actors/ActorSimulation.cs:558-586`：`died=true` 的普通致死不再 `ReportNewspaperSurprise`；但保留 `newspaper_rip` cue；`DamageKind.Mower && MowerSquash != null` 例外是正常 51-tick MowDown（`DropShield(0)` 新建的 surprise 应可见），本席独立 Mower 场景确认 surprise=1、attached、rip=1。
- `[S] Zombie.cpp:7586-7590` 的 DropShield 新建 surprise 与随后 `TakeBodyDamage→PlayDeathAnim:8956` 清掉在同一调用栈；端口等价地用“不创建这个 0 帧节点”近似结果，其他 source 副作用（rip）保留。
- `[P]` 独立双窗：Z_06 先 BypassShield 打到 hp1、盾仍150；再 `ApplyDamage(150, Normal, HitsShieldAndBody)` → Dying、hp0、shield0/type0、surprise count 0→0、rip 0→1；12 dying tick 后 count 仍0。R164 同断言 63/0。

### 2.3 R9-M01 的“单派发 + 51-tick squash”主症状 — PASS（但见 §3 R10-M01）

- 端口 `LevelRuntime.Mowers.cs:240-281` 记住 READY 刚命中的 handle，Running 回合直接跳过该 handle；`ActorSimulation.cs:623-629` 进入 `BeginMowerSquash`；`ActorInstance.cs:1490-1538` 以 101 updates/51 ticks 计时。
- `[P]` R164 双窗：T `squash=True, phase=Dying, removed=False, hp0/shield0, kills+1, puffNodes=0, surprise attached raw=(-28.058,250)`；T+50 `ticks=50, removed=False, surpriseValid=True`；T+51 `removed=True, phase=Dead,ticks=51,kills+1,surpriseNodes=0`。独立探针也 PASS `R10-M01 fixed part`。原 R9 报告的“正常 Newspaper MowDown 深进 fallback/双重 kill”不再复现。

## 3. FAIL R10-M01 [新，中高] — Z_06 虽进 51-tick 压扁，但普通 MowDown 的 Newspaper 专属 DropHead/粒子/音频不在原版位置

### 源依据 [S]

- `Zombie.cpp:8625-8651` `Zombie::MowDown` 的普通分支：先 `DropShield(0U)`（`:8625`）、`DropHelm(0U)`（`:8626`），随后 `else if (mZombieType == ZOMBIE_NEWSPAPER || ... ) DropHead(0U)`（`:8635-8638`），再 `AddReanimation(REANIM_LAWN_MOWERED_ZOMBIE)`（`:8645-8649`）并置 `PHASE_ZOMBIE_MOWERED`。即 **Newspaper 的头是在压扁开始的 T 就 DropHead(0U)**，不是等 51 tick。
- `DropHead`：`Zombie.cpp:3514-3525` 设 `mHasHead=false` 并 `SetupReanimForLostHead`；`3549-3565` 选粒子，`3562-3564` 对 Newspaper 覆写为 `PARTICLE_ZOMBIE_NEWSPAPER_HEAD`（不是 MOWERED 头）；`3586` 发主粒子+glasses 第二 emitter（本地 DAMAGE_STATES `headParticle`/`headParticleExtras` 已写：`particles/ZombieHead.png` 与 `reanim/Zombie_paper_glasses.png`）；`:3698` `FOLEY_LIMBS_POP`。本席实测端口 cue 名称 `zombie_died` 映射 `limbs_pop.ogg`（`FoleyCueTable.cs:236`）。
- `UpdateMowered`：`Zombie.cpp:9293-9301` 到 `mLoopCount>0` 时 `DropHead(0U); DropArm(0U); DieWithLoot()`。因为 mHasHead 已在 T 清 false，T+51 的 `DropHead(0U)` 是 no-op；本次只新出 **1 个 arm particle**。`DropArm` 在 `Zombie.cpp:3831-3833` 选 `PARTICLE_MOWERED_ZOMBIE_ARM`，但 `:3847-3848` 对 Newspaper 覆写图片为 `IMAGE_REANIM_ZOMBIE_PAPER_LEFTARM_LOWER`（即 `reanim/Zombie_paper_leftarm_lower.png`）。

### 端口根因（file:line）

1. `src/Data/GameData/actors.json:7204,7456-7600` 给 Z_06 复制了 Z_01 的整个 `mowerSquash`，包括通用的 `particles/ZombieHead.png` 头粒子（`:7526`）和 `particles/ZombieArm.png` 臂粒子（`:7547`）。数据本身不携带 Newspaper 起始 DropHead 或 newspaper 粒子 override。
2. `src/Actors/ActorInstance.cs:1456-1476` `BeginMowerSquash` 没有设置 Newspaper 的 `HeadDropped`/head pending（只处理 Pogo altitude、Vault pole）。`:1517-1538` `CompleteMowerSquash` 到 T+51 才把 HeadDropped+ArmDropped 都置 true 并请求粒子。
3. `src/Presentation/Actors/PlantZombieActors.cs:3072-3075,3090-3103`：`mowerDrop` 时选 `Definition.MowerSquash.HeadParticle/ArmParticle`；`ApplyHeadDrop` 在 mowerDrop 时明确跳过 `DamageStates.HeadParticleExtras` 的 glasses emitter（`:3100-3107`）。所以 T+51 出的是 generic ZombieHead 单 emitter + ZombieArm 图（而非纸臂图）。
4. 音频同根：`ActorSimulation.cs:438-464` 只在 `AdvanceMowerSquash()` 完成时对 HeadDropped/ArmDropped 发 cue；独立 T 时 CueLog 只有 `mower=1,mower_splat=1,newspaper_rip=1`，没有 limb-pop（`zombie_died`）cue。源 T 的 `DropHead(0U)` 会调用 `FOLEY_LIMBS_POP`。

### 独立真窗复现 [P]（双窗同值，非作者探针）

探针：`work/r10mech/repo/src/Dev/R10MechanismAuditProbe.cs`；日志 `runs/r10mech_probe43b/run.log:279-284,380`、`runs/r10mech_probe169/run.log`；两次都 exit1、5 PASS /3 FAIL。场景 C：1-1 战斗 row2 READY mower，生成满血满盾 Z_06 在 mower 前，`AiEnabled=false`；一次 `rt.Step()` 触发。

| 时刻 | 端口实测 | 原版应然（源） |
| --- | --- | --- |
| T（READY 命中、进入 squash） | `squash=True,ticks=0,phase=Dying,hp0,shield0/0,killsDelta=1,headDropped=False,armDropped=False`；仅有的新 limb 是破盾的 `reanim/Zombie_paper_paper3.png:ArmorDropParticle_shield_Zombie_paper_paper:age1`；cues `{mower=1,mower_splat=1,newspaper_rip=1}` | `DropShield(0)` 破盾/rip 后 `DropHead(0)`：`HeadDropped=true`；发 `PARTICLE_ZOMBIE_NEWSPAPER_HEAD` 两 emitter `particles/ZombieHead.png` + `reanim/Zombie_paper_glasses.png`；`FOLEY_LIMBS_POP`；arm 仍未掉 |
| T+50 | `ticks=50,removed=False,headDropped=False,armDropped=False`；场景 limb 列表 0（破盾 armor particle 已过 lifetime） | head/glasses 两个头粒子已存在（180 tick duration，应该还活着） |
| T+51（squash 完成、移除 actor） | `removed=True,phase=Dead,ticks=51,totalLimbs=2,newAtEnd=2`：`particles/ZombieHead.png:LimbParticle_anim_head1:age1` + `particles/ZombieArm.png:LimbParticle_Zombie_paper_leftarm_lower:age1` | `DropHead(0)` no-op；只 `DropArm(0)` 一次：1 个新粒子，参数=MOWERED_ARM，图片 override=`reanim/Zombie_paper_leftarm_lower.png`；总 limb 应为 T 的 2 头 + 此 1 臂=3 |

**影响**：玩家割草 Newspaper 时约 0.51 s 的压扁帧里头还挂在身体上（应已飞成 Newspaper 头+glasses 两个粒子）；压扁结束瞬间又凭空多出一个普通 Mower 头（且没有眼镜），纸臂素材也被替换成通用臂图。该问题属于动画/粒子/音效的可见可听偏差（G2/G3），不是仅代码风格；新数据让 Z_06 第一次走 51-tick 路径后暴露。整改时需在“进入 PHASE_ZOMBIE_MOWERED 之前”执行 Newspaper 专用 DropHead(0)，保留 damageStates 的 newspaper head/extra 参数，并把 MOWERED arm 的 Newspaper image override 做进通用数据/解释器，而不是删回 fallback。

### 3.1 同根静态风险（未单独计 FAIL，修 R10-M01 时务必复核）

Newspaper 正在吃植物时被普通 mower 命中且盾仍完整：源 `DropShield(0)` 先 `StopEating()`（`Zombie.cpp:7566,6800-6814`）→ `StartWalkAnim(20)`（`6754-6796`）→ `PickRandomSpeed()` 一抽 + `Rand(2)` 一抽，共 **2 个共享 RNG**。端口 `ActorSimulation.cs:567-575` 的 StopEating 重抽却以 `actor.IsAlive` 为条件；R20 走 `died=true` MowerSquash 路径后 actor 已 Dying 故 false；`ActorInstance.BeginMowerSquash` `:1466` 又把 `_eatingWhenKilled=false`，`BeginDeath` 永远不会进。`[S]+端口` 静态显示这 2 抽在 mowerSquash 路径会丢失（旧无 mowerSquash 的 fallback 会经 BeginDeath 重抽）。本席本轮未加该态的 RNG 动态计数，故只列 **UNVERIFIED（高风险同根）**，不混入已计分 FAIL；修复者应以 eating + full shield + Mower 夹具对比 `Rng.StateHash`/克隆两次 draw 验证。

## 4. FAIL R10-M02 [旧缺口，中低] — READY 触发后仍从表头二次扫描，早先被 READY 跳过的无头僵尸同 tick 被误命中

- 源 `[S] LawnMower.cpp:208-236` 是一次 `for (Zombie* aZombie : mBoard->mZombies)`：`mMowerState==MOWER_READY` 时 `:230` 跳过无头/Bungee（`aZombie->mHasHead`），遇到后续可触发者 `MowZombie(aZombie)`→`StartMower()`（`:384-406`）把状态改 TRIGGERED（`:405`），当前循环继续到表尾，不会回头重扫已经跳过的 earlier 无头。后一个可触发者会走 TRIGGERED 的 chomp=50，这是原版同 tick 多杀的正常来源；但已越过的 earlier 不能同 tick 被 Running 分支补杀。
- 端口 `src/Level/LevelRuntime.Mowers.cs:242-262` READY pass 找到一个触发者便 `break`；随后 `:264-281` 的 Running pass 无条件 `foreach (SnapshotActors())` 从第 0 项重扫，只在 `:276` 排除 `readiedHandle`。早先被 READY gate 跳过的无头僵尸已不在 Idle 阶段，`MowerOverlapsZombie` 的 `:348` Ready gate不再挡住它，于是被同 tick `MowZombie`。R20 新加的 `hasReadiedTarget/readiedHandle` 只修了“同一只触发者双派发”，没有恢复真正的单次有序遍历。
- 独立真窗复现（`R10MechanismAuditProbe` 场景 D；`runs/r10mech_probe43b/run.log:364-378` 与 `r10mech_probe169` 同值）：1-1 row2 mower Idle；spawn 两只 Z_01 后读取**实际** snapshot 顺序，选定 `earlyIndex=0` 为 headless（`ApplyDamage 200` 后 hp70、`HeadDropped=true`、仍 alive、未 squash），`lateIndex=1` 为健康；`mowerPhase=Idle` 时一次 `rt.Step()`。实测 `early.alive=False,phase=Dying,early.squash=True,early.ticks=0; late.alive=False,late.squash=True,late.ticks=0; killsDelta=2; mowerPhase=Running`。源语义按同一输入序：early 在 READY 被跳过，late 在 `:230-232` 触发后状态变 TRIGGERED，循环已过 early；结果应 early 仍 alive/未 squash、late squash、killsDelta=1。
- 性质与影响：本条在 HEAD 之前就存在（非 e291b6b 引入）；但它是 R9-M01 所在函数“源单遍”语义的相邻残留。无头僵尸较早于触发者时，会被提前 1 tick 杀掉并让 `MowerKills`/chomp 计数不符；后续波/RNG/连锁判定可能受影响。修复方向是把 READY/Running 两段合成一次按 snapshot 有序遍历（或记录已扫描游标，只对后续项用新状态）。

## 5. 方法、旧红与证据边界

1. **不引用前九轮 PASS 行**：所有官方 tag 重新跑（R164×2、R131×2、AudioRngR45、FoleyLiveProgressR50），再做 2 个窗口的独立探针；R164 的 63 条包含 R20 新增 R9-M01/R9-V/R9-V2 6 条，全部 PASS 却不能覆盖 §3：它没断言 T 的 `HeadDropped`、head/glasses 粒子，也没断言 T+51 仅有 arm。
2. **换了新方法**：独立真窗探针不再只看 `MowerSquashStarted/ticks`，而是从场景树枚举 `LimbParticleNode` 的 `State.Definition.Image`/Name/age 和 CueLog 增量；同一问题由 800×600 与 1280×720 -Wide 两窗复现同值。另用双 Z_01 构造“实际 snapshot 顺序 [earlier headless, later healthy]”验证单遍语义，而不是作者的“Z06 单只双派发”夹具。
3. **旧 FAIL 已关闭的信号**：R9-V/R9-V2 的独立复现均 PASS（§2）；R9-M01 的原症状关闭（§2.3）。R8-M01/M02/R8-V2/R19 follow 的旧断言随本轮 fresh R164 63/0 仍绿；R8-V3/R131 oracle fresh 103/0×2；R45/R50 fresh 通过。前轮未闭的既有非本轮项（如 Digger aRenderOffset=7、normal-death 停 Digger/Jack 音时序、其它无 mowerSquash 数据行的通用 squash 缺口等）本席未逐项重新计分，不能据此写成已 PASS。
4. **限制**：本席只聚焦机制/音频与 R20 改动及其直接调用链；没有重跑 50 关、全部 60+ 旧探针或整局 30 波 E2E。`[P]` 是 `--mute` 的 CueLog/节点状态，不是人耳/波形。R10-M01 的“视觉外观”由数据/节点类型/源公式确认，本席没有另做截图像素差（同轮 visual 席可独立确认）；R10-M02 的源单遍结论基于 `[S]` 代码逐行，非 1051 反编译。R10-M01 同根 eating-RNG 仅静态，标 UNVERIFIED。

**证据根**：`D:/all/项目/DSH工作区/`。本轮 fresh：`runs/r10mech_burn43/run.log`、`runs/r10mech_burn169_wide/run.log`、`runs/r10mech_131_43/run.log`、`runs/r10mech_131169w/run.log`、`runs/r10mech_audiorng45/run.log`、`runs/r10mech_foley50/run.log`、`runs/r10mech_probe43b/run.log`、`runs/r10mech_probe169/run.log`；`work/r10mech/{build,core,probe-build2}.log`、`work/r10mech/r10-runner.ps1`、`work/r10mech/repo/src/Dev/R10MechanismAuditProbe.cs`（work-only）。

**本席结论：FAIL（第十轮；R10-M01 新 + R10-M02 旧；R9-V/V2 与 R9-M01 原主症状已关闭）。未改 production/test、未 commit；主仓本席只新增本报告。**
