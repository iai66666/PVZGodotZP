# W5-M3 第二十九轮独立验证 — 机制 / 音频（R141）

> 验证日期：2026-12-25。验证者：fresh `w5-m3-review29-mech`（只读机制/音频席，未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review29`。
> 项目：`D:/all/项目/PVZGodotZP`；审定 HEAD=`dd7068e05fec3697172da837cd0e3549425c9dcf`（`dd7068e`，R130「round-130 — death blend snapshots fresh anim_walk frame0 after lethal shield drop」）。开工 `git status --short` 为空；本席未改 production/test/data、未 commit；仓内只新增本文件（`docs/INDEPENDENT_W5_M3_REVIEW29_MECH_R141.md`）。
> 范围：只验 **5-3 / 5-2 / 5-1 首通与近期改动（R130 / R129 回归）**，不重扫 4-1 之前或第四大关。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8.11 deferred；磁力吸 Z22 Ladder 按 §8.12 defer 到 W5-M4 前，**未修、不声称、不计 PASS/FAIL**。
> 原版：`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`（下称「源」）。已读：`docs/FIDELITY_GATES.md` 全文、`docs/WORLD5_SCOPE.md`（§0/§2/§5/§8，含 §8.11/§8.12）、`docs/W5_M3_R105.md`..`R130.md` 逐份要点、`docs/INDEPENDENT_W5_M3_REVIEW1..28_*` 的逐轮判定/FAIL 清单、R28 MECH/VISUAL 全文关键段；直读 R130 的 git diff 与相关项目源码/源 `Zombie.cpp`、`Reanimator.cpp`。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第二十九轮机制 / 音频席（HEAD `dd7068e`，首通范围）：新 FAIL = 2。**

| 新 FAIL | 严重度 / 门禁 | 一句话 |
| --- | --- | --- |
| **W5-M3-R29-MECH-01** | **中（G2 动画衔接）** | **同一 host tick 内先「仅破盾、非致死」的伤害，再一个致死伤害**（两次 `ApplyDamageToActor` 之间不 Sync，例如同一 `UpdateProjectiles` 循环里两发直线弹丸同 tick 命中）：第一次调用 `ApplyDamage` 返回 false，`ActorSimulation.cs:641` 的 `if (died) DeathWalkPreludePending=true` 不执行；第二次死于 `BeginDeath`，但它看到的已是 `ShieldType==0/ShieldHealth==0`，`ActorInstance.cs:1564` 的 R129 ladder 分支不进入 → 无 prelude 硬切。下一 tick 的 dying Sync 仍从旧 `anim_ladderwalk` 取 `StartBlend(20)` 快照。**R28-VIS-01 原样复现**：actual == 旧携梯 18/18 track 完全相同，vs 应然 anim_walk frame0 19 项不匹配、maxDiff 58.22716（双窗相同）。 |
| **W5-M3-R29-MECH-02** | **中（G2 动画衔接；源 blend 语义）** | R130 `ConsumeDeathWalkPrelude()` 用 `SeekWalkFrame(..., blendTicks:0, clearWalkBlend:true)` 先 `ClearBlend()` 再切 anim_walk0。**源 `StartWalkAnim(0)` → `PlayReanim(anim_walk, LOOP, blend 0, …)` 并不清各 track 的 `mBlendCounter/mBlendTransform`**（Reanimator.cpp:1335-1345、1065-1073、505-509）；若受击致死时仍有旧活动 blend（例：Z22 刚开始放梯 `anim_placeladder` 的 `StartBlend(10)` 同 tick 扣到 9/10），源在 `PlayDeathAnim` 的 `StartBlend(20)` 里用 `GetCurrentTransform` 把旧 blend 源按 counter/time 折叠进新快照（Reanimator.cpp:557-573、1083-1100）。项目 prelude 却把旧 blend 抹掉 → actual 快照 == 纯 anim_walk frame0（0 mismatch），而源应然（anim_walk0 折叠旧 9/10 snapshot）与 actual **16 项不匹配、maxDiff 72.71067**（双窗相同）。R130 只在「受击前无活动 blend」时正确。 |

- R130 的**官方 pin 场景（fresh Z22 携 500 盾行走 8 步，无活动 blend，BypassShield 致死）确实修好了**：本席 fresh 双窗 official 跑 `actual==walk0`（0 mismatch，17/17），`vs oldCarry` 19 mismatch / max 58.197678（§2）。R129 的 `.62/.68` 下落 cue、四抽顺序、爬梯死亡逐 tick 下落、hold/fade +100 也全保留 PASS。
- 上面两个新 FAIL 都是 **R130 这次修复的覆盖缺口**（不是旧有全量重扫）：官方 pin 只测了「无活动 blend + 单次致死调用」；首通 5-3 的常规多弹同 tick 与「放梯首 10 tick 被 lethal」都能自然走到。它们不改变 R129 的 RNG/伤害/时长/alpha/hit 状态断言。
- 新 FAIL 定位：`ActorSimulation.cs:625-642`（flag 仅 `died` 置位 + 条件依赖 `ladderShieldWasAttached` 的 pre-hit 快照）、`ActorInstance.cs:1564-1580`（BeginDeath 分支要求仍持 LADDER 盾）、`PlantZombieActors.cs:2179` / `2594-2601`（prelude 消费与 `clearWalkBlend:true`）、`ActorSprite.cs:868-895`、`ReanimPlayer.cs:1513-1520`。

## 1. 本轮 fresh 官方执行（本席自跑，全部 exit 0；`--mute`，只证 CueLog/时机/RNG/state，不作听感）

| 项 | 结果 | 日志 / 证据（SHA256） |
| --- | --- | --- |
| fresh 主仓 solution Debug build（runner 首跑 `m3_800` 内建） | exit 0；0 errors / 0 warnings（增量） | `D:/all/项目/DSH工作区/runs/w5m3r29mech_m3_800/build.log`；84 B；`38400609FB1602F0EB40694DEEFA6A899A746D47ABDE085A26C34D9B460F3E06` |
| Core 全量（`--no-build`，fresh build DLL） | **2006 passed / 0 failed / 0 skipped** | `work/w5-m3-review29-mech/core.out`；334 B；`B774397C1C4076F56D47A11EEB3B85A16F64D82289ECABA8CC9DA648C6556B54` |
| R105 M3 5-3，800×600 | exit0，**163 pass / 0 fail** | `D:/all/项目/DSH工作区/runs/w5m3r29mech_m3_800/run.log`；174383 B；`15B641ADE22AB11B5A07F8C220EFB9E9F189E65E98C7FB802925DCA157B772C0` |
| R105 M3 5-3，1280×720 Wide | exit0，**163 pass / 0 fail** | `D:/all/项目/DSH工作区/runs/w5m3r29mech_m3_1280/run.log`；173714 B；`3961D2A15424B357183E3DB5E9EC66F0435EFC44BF572A1222ABB39A81DBF5DE` |
| R93 M2 5-2，800×600（r13data 口径） | exit0，**142 pass / 0 fail** | `D:/all/项目/DSH工作区/runs/w5m3r29mech_m2_800/run.log`；635661 B；`F6C95CA387FE3FCD3758889E10726CF065E6A1767191EECCBA739C756808C51A` |
| R93 M2 5-2，1280×720 Wide | exit0，**142 pass / 0 fail** | `D:/all/项目/DSH工作区/runs/w5m3r29mech_m2_1280/run.log`；636633 B；`B62E78441600D9B703552CBA5184879AEA3C70702CF835EE93E46FB00046D26C` |
| R49 M1 5-1，800×600 | exit0，**144 pass / 0 fail**；digest `9C054AD5209480E2` len1068 | `D:/all/项目/DSH工作区/runs/w5m3r29mech_m1_800/run.log`；429263 B；`04F73437E4B66D92DDA80AF1A8317ACF28456A41DDF78B12F76191826DC02723` |
| R49 M1 5-1，1280×720 Wide | exit0，**144 pass / 0 fail**；digest `9C054AD5209480E2` len1068 | `D:/all/项目/DSH工作区/runs/w5m3r29mech_m1_1280/run.log`；429276 B；`AD6A25BC4BDEF346F8BAD7C62263B046EBF16B95605E9C3204F2CDD763EAA000` |
| CoordinateGate / LevelIdGate | PASS 205 files / PASS 185 files（均 exit0） | `work/w5-m3-review29-mech/coord.out`、`work/w5-m3-review29-mech/levelid.out` |
| `git diff --check HEAD` / `git status --short`（开工/落盘前） | exit0，空 | — |

命令（DSH工作区）：`work/r142-chooser-rerun.ps1 -Tag <tag> -Locale en -Resolution <800x600|1280x720> [-Wide] -Scene res://src/Dev/{R105W5M3Probe,R49W5M1Probe}.tscn [-NoBuild]`；M2 用 `work/r142-chooser-rerun-r13data.ps1` + `res://src/Dev/R93W5M2Probe.tscn`。六份 `run.log` 中 `^R(105M3|93M2|49) FAIL` 均 0 行，`Unhandled|FATAL` 均 0 行。summary：`R105M3 … pass=163 fail=0`（×2）、`R93M2 … pass=142 fail=0`（×2）、`R49 … pass=144 fail=0`（×2，digest 同前）。

## 2. R130 复验（官方 pin 场景 = 通过）

- 源链（`Zombie.cpp`）：`PlayDeathAnim` 8957 `StopEating()`；8959-8962 `DropShield(1U)`；`DropShield` 7592-7601 LADDER → `DetachShield` 8869-8877：非吃分支 `StartWalkAnim(0)`；`StartWalkAnim` 6754-6798 `PickRandomSpeed`（.23..37）→ `Rand(2)` → `PlayZombieReanim("anim_walk", REANIM_LOOP, 0, 0)`；之后才是 death rate 9013、`Rand(100)` 9017、`PlayZombieReanim(anim_death, PLAY_ONCE_AND_HOLD, 20, rate)` 9034。`PlayReanim` 1335-1345 只有在 blendTime>0 才 `StartBlend`；`SetFramesForLayer` 1065-1073 把 `mAnimTime=0`，**不清旧 blend**（后者是 FAIL-02 的源依据）。
- 项目 R130 改动：`ActorInstance.cs:1579` 在 R129 ladder-shield lethal 分支置 `DeathWalkPreludePending=true`；`ActorSimulation.cs:641` 在 `died` 时置 true；`PlantZombieActors.cs:2179` 在 Dying 分支 `SeekDeathFrame` 之前消费：`ConsumeDeathWalkPrelude()`（`:2594-2601`）→ `Sprite.SeekWalkFrame(State.WalkAnimation, 0f, 0, true)` → 随后 `SeekDeathFrame` 的 `StartBlend(20)` 快照。
- fresh official 双窗 R130 pin（`m3_800` / `m3_1280` 数字相同）：`preClip=anim_ladderwalk preCursor=2.7560709 actualClip=anim_death actualCursor=0 blend=20 activeActual=17 activeWalk0=17 activeOldCarry=18 vsWalk0 mismatches=0 maxDiff=0 vsOldCarry mismatches=19 maxDiff=58.197678 actualEqOldCarry=False`。即：**官方 pin 路径（无活动 blend 的 fresh 携梯行走 Z22，BypassShield 致死）已从新 anim_walk frame0 取死亡 blend 源，不是旧 ladderwalk**。
- R129 死亡回归（同两份 163/0 fresh 日志内，未删旧 pin）：`R128/R129 actual partial100→lethal1000000 … rate=25.065268 clipTicks=144 …`（0.62 穿越 cue、removedAt=clipTicks+100、zombie_falling 恰 1 次）；BypassShield 四抽：`preSpeed=0.80385935 speed=0.31062317 walk=anim_walk rate=25.068665 shield=0/0 carry=False death=True clip=anim_death`，RNG clone hash 一致；爬梯致死：`preAlt=8.000001 rate=27.216963 ticks=133 alt1=7.000001 alt8=9.536743E-07 alt20=0 minAlt=0 midClip=anim_death removedAt=233 expectedRemoved=233`。M2 142/0、M1 144/0（digest 未变）说明 5-2/5-1 未回归。

## 3. 新 FAIL-01 详证 — W5-M3-R29-MECH-01（同 tick 非致死破盾 + 致死：prelude 未置位，死亡 blend 仍取旧 ladderwalk）

### 3.1 因果链 / 代码

1. `LevelRuntime.Update.cs:61` 同一 100Hz Step 内先 `Bridge.Tick(Tick)`，后 `UpdateProjectiles()`；`ActorSceneBridge.cs:551-577` 对每个 actor `actor.Tick(this)` → `Actor.cs:739-746` 做 `ActorSimulation.Step(...)` 然后 `SyncVisualFrame()`。**每个 actor 每 tick 只 Sync 一次**。
2. `LevelRuntime.Update.cs:462-637` 的 `for` 循环把所有投射物逐个结算：直线命中 `:626`、lobbed `:504` 都调用 `combat.ApplyDamageToActor(...)`；循环里**不调用 Sync**。`ActorSceneBridge.cs:1710-1732` 的 `ApplyDamageToActor` 仅在 `actor.State.EatRestartPending` 时（`:1730-1731`）同 tick Sync；本场景不置 EatRestartPending → 两次命中之间没有 Sync。
3. 第一击（仅破盾）：`ActorInstance.ApplyDamage`（盾 20→0、body 未掉血、`died=false`）→ `ActorSimulation.cs:635-641` 进 wrapper（`ladderShieldWasAttached=true`）→ `StartWalkAnim(actor,host)` 把 State 改成 `WalkAnimation=anim_walk`、`WalkFrame=0`、`WalkFrameCursor=0`、`WalkHardCutPending=true`；但 `if (died)` 为 false → **`DeathWalkPreludePending` 保持 false**。此时没有任何 Sync，Body 仍停在旧 `anim_ladderwalk`（本席实测 cursor 2.7495196）。
4. 第二击（同 tick 致死）：`ActorSimulation.cs:625-627` 在进入时捕获 `ladderShieldWasAttached = … ShieldType==Ladder && ShieldHealth>0 …` → 现已是 false；`:634 actor.ApplyDamage(...)` → `Phase=Dying` 返回 true → `:800 BeginDeath`。`ActorInstance.cs:1564` 的 R129 分支要求 `ShieldType == ShieldLadder && ShieldHealth > 0` → false → 不会置 `DeathWalkPreludePending`；`Walker`/`WalkHardCutPending` 也没人清。
5. 下一 tick 的 dying Sync（或探针同 tick 直接调一次 `SyncVisualFrame`）：`PlantZombieActors.cs:2171-2182` `if (State.DeathWalkPreludePending) ConsumeDeathWalkPrelude()` 跳过；`Sprite.SeekDeathFrame`（`ActorSprite.cs:1166-1198`）看到 Body 仍是 `anim_ladderwalk` ≠ `anim_death` → `:1174-1175 Body.StartBlend(20)` **先快照旧携梯姿态**，才 `PlayBody(anim_death)`。→ 与 review28 修复前完全同型的失败。

### 3.2 fresh 双窗复现（仓外 scratch，非官方 pin 复述）

仓外工程 `D:/all/项目/DSH工作区/work/w5-m3-review29-mech/scratchproj` 是 HEAD `dd7068e` 的 hardlink 镜像（`srcActorsActorSimulation.cs` 哈希与主仓相等、`DeathWalkPreludePending` 存在），只新增 `src/Dev/W5Review29M3MechProbe.cs/.tscn`；主仓未改。探针走真实 `LevelScene` 5-3（真窗口 800×600 / 1280×720-Wide；`seed=2026122901`；`Engine.TimeScale=0`），用真实桥与真实 `ActorSprite.Body` 读 `_trackBlends` 每 track 的 `X/Y/Kx/Ky/Sx/Sy/Alpha/Counter/Time`。

| 步骤 | 实测（两窗逐字相同） |
| --- | --- |
| 5-3 开局（15 盆/20 波）、清场、spawn Z22 x330 row0、8 Step、Sync | pre `clip=anim_ladderwalk cursor=2.7495196 blend=0 auto=false` |
| `ApplyDamageToActor(h, 480, Normal)`（等价把盾打到 20；body 500） | alive=true, health=500, shield=20/type3, clip=anim_ladderwalk, blend=0 |
| **同 tick** `ApplyDamageToActor(h, 20, Normal)` | died1=false, alive=true, Phase=Walking, shield=0/type0, carry=false, **WalkHardCutPending=true, DeathWalkPreludePending=false**, body `anim_ladderwalk` cursor 不变 2.7495196 |
| **紧接着同 tick** `ApplyDamageToActor(h, 1_000_000, Normal)` | died2=true, DeathStarted=true, Phase=Dying, **DeathWalkPreludePending=false**, WalkHardCutPending=true, DeathAnimation=anim_death, WalkAnimation=anim_walk |
| 其后唯一一次 `node.SyncVisualFrame()`（= 下一 Actor.Tick 的 Sync） | body `anim_death cursor=0 blend=20`；**actual vs anim_walk frame0：mismatches=19, maxDiff=58.22716, active 18/17**；**actual vs 旧 anim_ladderwalk@2.7495196：mismatches=0, maxDiff=0, 18/18** |

- 探针检查行（原文）：`R29M SAMETICK actualClip=anim_death cursor=0 blend=20 walk=anim_walk preCursor=2.7495196 preClip=anim_ladderwalk preBlend=0 vsWalk0=[mismatches=19 maxDiff=58.22716 active=18/17] vsOldCarry=[mismatches=0 maxDiff=0 active=18/18]`。
- 800×600 日志：`work/w5-m3-review29-mech/runs/w5r29mech_800/run.log`（101149 B，`9699612E4EBEBCB2DE893D7B8C493148E307A3981C7923A0B3AEF863616F8D1D`）；1280×720 日志：`.../runs/w5r29mech_1280/run.log`（101222 B，`742B95F97497D2DE38A9D266FCFAB3DD876F6FCE502A414C29338AFBC071C701`）。两 window 两场景数字完全相同。
- 可达性（首通 5-3）：5-3 卡池有 CABBAGE_PULT / KERNEL_PULT（lobbed，源 `GetDamageFlags` 对 MOTION_LOBBED 设 DAMAGE_BYPASSES_SHIELD，项目 `LevelRuntime.Update.cs:502-505`）可先绕盾把 500 body 削到 ≤20 而保留 ladder；直线 PEA/SNOW_PEA（pool 亦有）把 ladder 从 500 打到 20，再同 tick 两发直线命中：第一发只破 20 盾（非致死），第二发杀 body。两发同 tick 命中在 `UpdateProjectiles` 同一循环内是常规事件（多株同列同节奏射手 / 同时命中即可；任何同 tick 两次 `ApplyDamageToActor` 顺序都是一样）。这是正常游玩可达的路径，不是只有人工直调才有的状态。
- 修复方向（仅建议，本席不改）：死亡前同 tick 已经发生过 `DetachShield→StartWalkAnim(0)` 的 `WalkHardCutPending` 硬切请求，不能只靠 `died` 那一帧的 flag。可让 `BeginDeath`（Dying 首 Sync 前）在 `WalkHardCutPending` 尚未被 Walking 路径消费且 ladder 盾已不在时也置 prelude；或把 flag 的置位从「died 同调用」扩到「本次 shield-depleted StartWalkAnim(0) 产生的硬切在死亡前未被消费」。同时死亡时清掉 stale `WalkHardCutPending`。

## 4. 新 FAIL-02 详证 — W5-M3-R29-MECH-02（prelude 的 ClearBlend 抹掉旧活动 blend；源会把它折叠进 StartBlend(20) 快照）

### 4.1 源语义（Reanimator.cpp）

- `PlayReanim` 1335-1345：`if (theBlendTime > 0) StartBlend(theBlendTime);` 然后 `SetFramesForLayer(theTrackName)`；blend 0 **不** StartBlend，**也没有**清 `mBlendCounter/mBlendTime/mBlendTransform`。`SetFramesForLayer` 1065-1073 只设 `mAnimTime/mLastFrameTime` 与 frame range。
- `Reanimation::Update` 505-509：每 100Hz update 对每个 `mBlendCounter>0` 的 track `mBlendCounter--`。全文只有 `ReanimatorTrackInstance` 构造 `:299-314` 与 `StartBlend:1083-1100` 会写 `mBlendCounter=theBlendTime`。
- `GetCurrentTransform` 557-573：先取 base 新帧，再 `if (FloatRoundToInt(frame)>=0 && mBlendCounter>0) BlendTransform(current, base=current, blendTransform, factor=mBlendCounter/mBlendTime)`。
- `StartBlend` 1083-1100：每条可见 track 存 `GetCurrentTransform` 为新的 `mBlendTransform` 并把 `mBlendCounter=mBlendTime`。因此旧 blend 还活着时（counter>0），新的 snapshot = `Lerp(新 clip 当前帧, 旧 snapshot, oldCounter/oldTime)`。

### 4.2 项目 R130 prelude 与其差异

- `ConsumeDeathWalkPrelude`（`PlantZombieActors.cs:2594-2601`）→ `Sprite.SeekWalkFrame(State.WalkAnimation, 0f, 0, true)`。
- `ActorSprite.cs:868-895` `SeekWalkFrame`：`switched && blendTicks==0` 时只有传入 `clearWalkBlend=true` 才 `Body.ClearBlend()`（`:878-879`）；其原注释亦写明「ordinary blend0 PlayReanim keeps old blending as source」。R130 的调用把 `clearWalkBlend` 固定为 **true**，于是 `ReanimPlayer.ClearBlend`（`:1513-1520`）把 `_trackBlends=null`。紧接着 `SeekDeathFrame` 的 `StartBlend(20)` 看不到任何旧 blend → snapshot 是纯 anim_walk frame0。与源（保留旧 blend 并折叠）不同。

### 4.3 fresh 双窗复现（同 scratch 工程，`seed=2026122902`）

真实 5-3：`PlantOnPreset(rt, "WALL_NUT", 2, 0)`（预置盆上种 WALL_NUT）→ spawn Z22 x330 row0 → 循环 Step 至 `LadderPlacing=true`（`placingAt=220`）；这一步 `Actor.Tick` 内已 Sync：body `anim_placeladder cursor=0.22 blend=9 active=true auto=false`（进入时 `StartBlend(10)`，同 tick 源式扣 1 → 9/10，snapshot 是放梯前的 anim_ladderwalk 姿态）。

| 步骤 | 实测（两窗逐字相同） |
| --- | --- |
| 放梯 transition tick 后（尚未 lethal） | `placingAt=220 placing=True shield=500/3 clip=anim_placeladder cursor=0.22 blend=9 active=True auto=False`；`_trackBlends` 仍有活动旧 snapshot |
| 立刻 `ApplyDamageToActor(h, 1_000_000, Normal, BypassShield)` + `node.SyncVisualFrame()` | actual：`anim_death`, blend20；**vs 纯 anim_walk0：mismatches=0 maxDiff=0 active 17/17**（=R130 的 ClearBlend 结果） |
| 源应然控制（同一 Body，保存 actual 后再做：`ClearBlend; Play(anim_walk); SeekFramePosition(0);` 恢复 lethal 前捕获的旧 `_trackBlends` 数组（9/10）；`StartBlend(20)` → `GetCurrentTransform` 把旧 snapshot 以 9/10 折叠） | **vs actual：mismatches=16, maxDiff=72.71067, active 17/17** |

- 探针原文：`R29M ACTIVEBLEND actualClip=anim_death actualBlend=20 walk=anim_walk oldCounter=9 vsExpected=[mismatches=16 maxDiff=72.71067 active=17/17] vsWalk0=[mismatches=0 maxDiff=0 active=17/17]`。
- 该差异是 R130 的 `clearWalkBlend:true` 直接造成：若只把 clip 硬切到 anim_walk0 而保留旧 `_trackBlends`，`StartBlend` 内既有的「旧 blend 折叠」代码（`ReanimPlayer.cs:1481-1497`）就会得到源应然值。任何有旧活动 blend 时被 lethal 的携盾 Z22 都会中招（放梯 transition 首 10 tick 的 `anim_placeladder` blend10→…；或吃完/StopEating 的 StartWalkAnim(20) 行走 blend 期间被 lethal 等）。官方 pin 的 `preBlend=0` 场景测不到。
- 修复方向（仅建议）：prelude 的硬切应模拟 `PlayReanim(…, blend 0, …)`：切 clip 到 `State.WalkAnimation`/cursor0 但**不要清**既有 `_trackBlends`；只在 R113/R126 的「pre-beat 假 anim_eat pose」合成 blend 的 `ClearWalkBlendPending` 语义下清。之后让 `SeekDeathFrame` 的 `StartBlend(20)` 自行折叠。

## 5. 新方法 / 边界 / 未做

- **本轮换了的新角度**：没有停在「official pin 的 163/0」。从源 `PlayReanim`/`StartBlend`/`GetCurrentTransform` 重新推 R130 语义后，自写「同 tick 多命中」与「旧活动 blend 下 lethal」两个真窗场景；用真实 `LevelRuntime`/`ActorSceneBridge` 与真窗口 800×600、1280×720-Wide（非 headless），读真实 ReanimPlayer `_trackBlends` 做逐 track snapshot 对照（不是只看 pass 计数），新 seeds 2026122901/2026122902。两场景在两 window 的数字完全一致。
- **未做/不计**：未跑 natural 20 波（时间用于新面复验）；未跑 validate-data/selftest/golden/capability 报告（本席机制/音频，非必需，且 lead 只要求尽快收敛）；未做真实听感（`--mute`，只证 CueLog/时机/RNG/state）；未重扫 4-1 之前或第四大关。
- **deferred 不变**：W5 finished-adventure replay（§8.11）与磁力吸 Z22 Ladder（§8.12，W5-M4 前不阻断 M3）未改、未声称、不计 PASS/FAIL。
- 本轮 scratch 探针无自伤/无返工；两次 window 执行均 exit0（`run-scratch.ps1 -Tag w5r29mech_800|w5r29mech_1280 -Locale en -Resolution 800x600|1280x720 -Wide -NoBuild`）。

## 6. 工作树 / 最终判定

- 本席仅新增 `docs/INDEPENDENT_W5_M3_REVIEW29_MECH_R141.md`；未改 `src/`、`tests/`、`docs/W5_M3_R130.md` 或任何生产/测试数据；无 commit。仓外 scratch 与日志在 `D:/all/项目/DSH工作区/work/w5-m3-review29-mech/`、`D:/all/项目/DSH工作区/runs/w5m3r29mech_*`。
- **最终判定：FAIL — W5-M3 第二十九轮机制 / 音频席（HEAD `dd7068e`，首通范围），新 FAIL=2：W5-M3-R29-MECH-01（同 tick 非致死破盾→致死，prelude 未置位，仍从旧 anim_ladderwalk 取死亡 blend 源；actual==oldCarry 18/18、vs walk0 19 mismatch/max58.22716）；W5-M3-R29-MECH-02（R130 prelude 的 ClearBlend 抹掉旧活动 blend；源应然折叠旧 9/10 snapshot，actual 纯 walk0 0 mismatch、vs 应然 16 mismatch/max72.71067）。** 官方 fresh 六跑 163/163/142/142/144/144 与 Core 2006/0、gates 全绿，但它们的 pin 未覆盖这两条路径。
