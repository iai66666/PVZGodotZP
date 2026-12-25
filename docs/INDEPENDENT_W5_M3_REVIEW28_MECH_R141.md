# W5-M3 第二十八轮独立验证 — 机制 / 音频（R141）

> 验证日期：2026-12-25。验证者：fresh `w5-m3-review28-mech`（只读机制/音频席，未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review28`。
> 项目：`D:/all/项目/PVZGodotZP`；审定 HEAD=`8e904b1`（`8e904b16eca473f46988908ebd5805bd7db5e9f1`，R129「Round129 第27轮FAIL修」）。开工 `git status --short` 为空；本席未改 production/test/data、未 commit；仓内只新增本文件。
> 范围：只验 **5-3 / 5-2 / 5-1 首通与 R129 近期改动**；不重扫 4-1 之前或第四大关。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8.11 deferred；磁力吸 Z22 Ladder 按 §8.12 defer 到 W5-M4 前，**未修、不声称已修、不计 PASS/FAIL**。
> 原版：`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`（下称「源」，`Lawn/Zombie.cpp`、`PvzpLib/Reanimator.cpp`）。
> 必读：`FIDELITY_GATES.md`、`WORLD5_SCOPE.md`、`W5_M3_R105..R129.md`（逐份）、`INDEPENDENT_W5_M3_REVIEW1..27_*`（机制席 1–27 全文/关键段）。

## 0. 结论（先给 lead）

**PASS — W5-M3 第二十八轮机制 / 音频席（HEAD `8e904b1`，首通范围）：新 FAIL = 0。**

R129 的四项修复全部经「源行 vs 项目代码」逐项对照成立，并被 fresh 官方双窗真窗 pins、Core 与静态门禁复证：
1. Z22 `fallingSoundTime` **0.62**（Z05 **0.68**）取自源 per-type `UpdateDeath` switch；fresh 实跑 Z22 `zombie_falling` 在 **DeathTicks 91** 落在 `[0.61966914, 0.62663174)`，恰跨 0.62，不再是 0.77 的晚响。
2. **持 LADDER 盾致死**：源 `PlayDeathAnim` 先 `DropShield(1U)`→`DetachShield`→`StartWalkAnim(0)`（PickRandomSpeed 浮点 + Rand(2) 两抽），然后才 death rate + Rand(100)。项目 `BeginDeath` 已在 death rate 之前补上这两抽并清盾/清 carrying；fresh real host 四抽 clone 哈希 exact，实际 BypassShield lethal 真实桥也落入普通 `.23..37` / `anim_walk*`。
3. **爬梯/下落中死亡**：源 `PlayDeathAnim` 把 `HEIGHT_UP_LADDER`→`HEIGHT_FALLING`，`UpdateDeath` 每 tick 先 `UpdateZombieFalling`（altitude −1 到 0）。项目 `BeginDeath` 转 `Falling`、`StepDeath` 在死亡 cue/时间线前 `StepFalling`；fresh 真梯夹具 `Altitude 8.000001→7.000001→…→0`、无悬空、clip 仍 `anim_death`。
4. **hold/fade 起始晚 1 tick**：源 `Zombie::Update` 先 `UpdateDeath` 后 `UpdateReanim`，`mLoopCount` 在末帧 tick 末尾才置位 → 下一 tick `UpdateDeath` 见完整、`mZombieFade=100` 再同 tick 扣到 99 → 源 removable=**clipTicks+100**。项目 `AdvanceDeathTimeline` 以本 tick `AdvanceDeathReanim` 前的 `DeathAnimTime>=1` 判定；fresh removedAt=**244=144+100**，旧 Core duration pins 已按源 +100 同步，全量 Core 2006/0。

附带 OBS（非 FAIL、不阻断）：R129 把 hold/fade 全局 +1 tick 后，旧 W3/W4 **Dev** 探针 `R80NewspaperProbe.cs`、`R87ClipZ07Probe.cs` 中仍写死 `removedAt == animTicks+99` / `DeathTicks == animTicks+99`；Lead 已裁定旧 W3/W4 Dev 探针不属本轮重扫门禁，**不算新 FAIL，记 OBS**；Core 旧测试 expectation 已同步。

## 1. 本轮 fresh 官方执行（本席自跑，全部 exit 0；`--mute`，只证 CueLog/时机/RNG/state，不作听感）

| 项 | 结果 | 日志 / 证据（SHA256） |
| --- | --- | --- |
| fresh Debug solution build | exit 0；0 error（168 warning，未清 bin 的增量构建） | `work/w5-m3-review28-mech/build.out`；86 B；`7B76D45CE5919405E3E5CFA5A3082263794B72260B52F76C9CC27E2EEF6564CB` |
| Core 全量（`--no-build`，fresh build DLL） | **2006 passed / 0 failed / 0 skipped** | `work/w5-m3-review28-mech/core.out`；334 B；`ED181BD1E383332795072461EB70E96A9804181D5D0F629E4CF4748AF381E233` |
| R105 M3 5-3，800×600 | exit0，**161 pass / 0 fail** | `runs/w5m3r28mech_m3_800/run.log`；173427 B；`2E850F741B49BB889FCFEC123F8C72E4C11ADBEE23D9E9A2E0842AC6F2A96FC5` |
| R105 M3 5-3，1280×720 Wide | exit0，**161 pass / 0 fail** | `runs/w5m3r28mech_m3_1280/run.log`；172758 B；`FC2A76649472327C26F06D8E048E6A21BD019A9EDFE7AC965D5680DE8DE469AE` |
| R93 M2 5-2，800×600（r13data 口径） | exit0，**142 pass / 0 fail** | `runs/w5m3r28mech_m2_800/run.log`；636618 B；`99D0F8692867E2AE3B5D2329B6A393FA3A71CE18A325A4CA2181AE59E6C2DDB2` |
| R93 M2 5-2，1280×720 Wide | exit0，**142 pass / 0 fail** | `runs/w5m3r28mech_m2_1280/run.log`；636634 B；`17E41F875641792B5ED7B99EA0F58D64871B75BC0C2C5D3AC76BD621CE47D2EE` |
| R49 M1 5-1，800×600 | exit0，**144 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len1068 | `runs/w5m3r28mech_m1_800/run.log`；429263 B；`F94AF4929FA1F2B835B98F031D8B31E49BF1E9CA2D32694E668F26D8982C7288` |
| R49 M1 5-1，1280×720 Wide | exit0，**144 pass / 0 fail**；VALUES 91/0；digest 同 800 | `runs/w5m3r28mech_m1_1280/run.log`；429276 B；`263326E9F39DBFC9CCC630F45CE802CA0843319ADE669D674D2A8D155CD4A5BB` |
| CoordinateGate / LevelIdGate | PASS 205 files / PASS 185 files（均 exit0） | `work/w5-m3-review28-mech/coord.out`、`.../levelid.out` |
| `git diff --check HEAD` | exit0，空 | — |

六个 `run.log` 中 `^R(105M3|93M2|49) FAIL` 均为 0 行，`Unhandled|FATAL` 均 0 行。命令（DSH工作区）：`work/r142-chooser-rerun.ps1 -Tag <tag> -Locale en -Resolution <800x600|1280x720> [-Wide] -Scene res://src/Dev/{R105W5M3Probe,R49W5M1Probe}.tscn -NoBuild`；M2 用 `work/r142-chooser-rerun-r13data.ps1` + `res://src/Dev/R93W5M2Probe.tscn`。各 summary：`R105M3 … pass=161 fail=0`、`R93M2 … pass=142 fail=0`、`R49 … pass=144 fail=0`。

## 2. R129 复验逐项（源 → 项目 → fresh 实测）

### 2.1 R27-MECH-01/03 — Z22 `.62`、Z05 `.68` per-type falling cue
- 源 `Zombie.cpp:9183-9185` `case ZOMBIE_LADDER: aFallTime = 0.62f;`；`9142-9144` `case ZOMBIE_POLEVAULTER: aFallTime = 0.68f;`；`9197-9199` `ShouldTriggerTimedEvent(aFallTime)` → `FOLEY_ZOMBIE_FALLING`。Z22 的 **rate** 仍走普通 else `9013`（24..30）与 `9017` 无条件 Rand(100)，两者不混。
- 项目 `src/Data/GameData/actors.json:14065` Z22 `fallingSoundTime: 0.62`；`:7372` Z05 `fallingSoundTime: 0.68`；`ActorInstance.cs:1634-1657` 按 `[last,current)` 判 timing；`W5M3R128Tests.cs:42` 0.62、`W5M3R129Tests.FallingSoundTimes…` 断言 Z22/Z05。
- fresh M3 800/1280 R128/R129 真窗 pin：`rate=25.065268 clipTicks=144 cueAt=91 expCueAt62=91 cueLast=0.61966914 cueNow=0.62663174 cueOk=True … removedAt=244 expectedRemoved=244 cues=[shield_hit,zombie_died,zombie_falling]`。即 cue 在穿越 0.62 的下一 tick 响、不在 0.77（0.77 会晚约 22 tick）；`zombie_falling` 恰 1 次。
- 探针适配透明记录（probe-only，无产品改动）：R128 的 direct `BeginDeath` setup 现将临时 actor 的 shield/carry 清 0，以隔离「纯 death 两抽」；真实 Z22 上板的 held-shield 四抽路径另有 R129 direct + actual BypassShield + climb-death 三个独立真窗 pin，未被削弱。

### 2.2 R27-MECH-02 — 持 LADDER 盾 lethal：先 StartWalkAnim(0) 两抽，再 death rate/Rand100
- 源 `Zombie.cpp:8959-8962` 在 DYING 前 `if (mShieldType != NONE) DropShield(1U)`；LADDER `DropShield 7592-7602` → `DetachShield 8859-8877`：LADDER 非吃分支置 NORMAL 后 **`StartWalkAnim(0)`（8876）**；`StartWalkAnim 6760` 先 `PickRandomSpeed`，非 carrying 分支 `6779` **Rand(2)**；之后才是 `PlayDeathAnim 9013` rate 与 `9017` Rand(100)。
- 项目 `src/Actors/ActorInstance.cs:1555-1569`（R129 新增，位于 `BeginDeath` 的 death rate/Rand100 `:1588-1594` 之前）：`Definition.Ladder != null && ShieldType == ShieldLadder && ShieldHealth > 0` 时清 carrying/placing、DropShieldAtDeath、然后 `WalkerComponent.StartWalkAnim(this, host)`；`ActorSimulation.cs:625-636` 的 R127 actual-zero gate 原样保留（非致死 partial 仍不抽）。
- fresh 真窗 direct real-host `BeginDeath`（fresh Z22 carrying shield500）：期望 `expSpeed=0.36475086`、`pick=0`、`expRate=27.211845`、`rand100=46`、`ticks=133`；实测 `speed=0.36475086 walking=anim_walk frame=0 cursor=0 delta=0 shield=0/0 carry=False rate=27.211845 ticks=133`，RNG after == 四抽 clone hash（`rngBefore≠after`）。
- fresh 真实桥 `ApplyDamageToActor(1_000_000, Normal, BypassShield)`：preSpeed `0.80385935`（携带 `.79..81`、`anim_ladderwalk`）→ 后 `speed=0.31062317`、`walk=anim_walk`、`rate=25.068665`、`shield=0/0 carry=False`、body `anim_death`，证明自然 Cabbage/Kernel（BypassShield）路径也执行四抽而不是只直调。
- 反例边界：R127 非致死 partial 序列（20/100/200/60/80/17 + DoesntCauseFlash3）fresh 两窗仍 150 内旧 pins 全 PASS，shield 逐次只减血、state/cursor/groups 不变；本轮未重新打开 partial 抽 RNG。

### 2.3 R27-MECH-03 — 爬梯/下落中致死转 FALLING，每 dying tick altitude −1 到 0
- 源 `Zombie.cpp:8976-8979`：DYING 时 `if (mZombieHeight == HEIGHT_UP_LADDER) mZombieHeight = HEIGHT_FALLING;`；`UpdateDeath 9085-9088`：每个 dying tick 若 FALLING → `UpdateZombieFalling()`；`3327-3345`：`mAltitude--`，≤ground 时 clamp0 并回 NORMAL（死亡 phase 为 DYING，不触发 `PHASE_POLEVAULTER_PRE_VAULT` 的额外 −1）。
- 项目 `ActorInstance.cs:1576-1582`：`if (LadderClimbActive) { Falling=true; LadderClimbActive=false; ComponentOwnsWalk=false; WalkOverride=null; }`（同时保留 Altitude）；`ActorSimulation.cs:530` 在 dying 路径、`TryTakeDeathFallingCue`/`AdvanceDeathTimeline` **之前** 调 `if (actor.Falling) StepFalling(actor)`（`:1487-1504` 每 tick −1、≤0 clamp 并清 Falling）。
- fresh 真梯夹具（第一只 Z22 自然放梯(2,0) 于活 WALL_NUT 上并死亡清场；第二只 500 盾 Z22 走已有梯，`alt=8.000001`、clip=`anim_ladderwalk`、carry+shield500 时 Normal 1e6）：`immediate: Falling=True, LadderClimbActive=False, ComponentOwnsWalk=False, alt=8.000001, shield0, clip=anim_death`；逐 tick `alt1=7.000001`、`alt8=9.536743E-07`、`alt20=0`、`minAlt=0`、`Falling=False`、`midClip=anim_death`、`removedAt=233 == clipTicks133+100`、`DeathTicks=233`、`CorpseFade=0`。无悬空、无残留 climb。

### 2.4 R129 MECH OBS — hold/fade 源顺序：removable = clipTicks + 100
- 源 `Zombie.cpp:4340-4344` DYING 分支先 `UpdateDeath()` 再 `UpdateZombieWalking()`，`UpdateReanim()` 在该 tick 末尾 `:4400`；`Reanimation::Update`（`Reanimator.cpp:427-465`）在 `mAnimTime>=1` 的同一 tick 末尾才 `mLoopCount=1`/clamp1（PLAY_ONCE_AND_HOLD）；故 `UpdateDeath:9287-9290` 要到**下一 tick** 才见 `mLoopCount>0`、置 `mZombieFade=100`，随后同一 `Update:4387-4393` 同 tick 自减到99（到0 `DieNoLoot`）。因此正常 non-exact float 的移除为 **clipTicks+100**（旧项目 +99）。
- 项目 `ActorInstance.cs:1675-1697`：`wasClipComplete = DeathAnimTime >= 1f` 在 `AdvanceDeathReanim()` 之前采样；`if (DeathTicks < DeathAnimationTicks || !wasClipComplete) return false;` → 下一 tick 才置 `CorpseFade=HoldTicks` 并同 tick 减1；`:1689-1697` 到0置 RemoveRequested。`AdvanceDeathReanim`（`:1705-1716`）每 tick 仍推进 `DeathAnimTime`（float32）并记录 `DeathAnimLastTime`。
- fresh：R128 actual partial→lethal `rate=25.065268 clipTicks=144 removedAt=244`；R129 climb-death `removedAt=233=133+100`；R128 Core `total=clipTicks+100` 且范围 220..250；旧 Core `ZombieCriticalDeathTests` 等已以 source 顺序改 `expectedAnimTicks+1` 与 `+100`（本轮 fresh Core 2006/0 全含）。`Z08` 固定 24fps/18帧 仍为实测浮点完成 tick76→landed77、removed176（Core R92 更新）。

## 3. 全链回归与旧 pins（本轮 fresh）
- R105 M3 双窗 **161/0**：含 R128/R129 新 pins 及 R107/R109/R112/R114–R127 旧 pins（黄油/frozen blend/PLACING/HeadDropped/2-Z22 climb/partial shield/R124 group/像素等）；无 FAIL 行。
- R93 M2 双窗 **142/0**：EN/CN native 警告窗、seed preview/Bungee 层、tooltip/hit 等旧 pins 全保留。R49 5-1 双窗 **144/0**，VALUES pass=91 fail=0，digest 双窗均 `9C054AD5209480E2` len1068（与 R128 前相同）→ 5-2/5-1 未回归。
- Core **2006/0**：含 `W5M3R129Tests` 3 facts（falling times、climb death 逐 tick、held shield 4-row BypassShield + HitsShieldAndBody 两 case）、更新后的 `W5M3R128Tests`（0.62/0.68、+100）与旧死亡时长 pins；未放宽其它断言。
- 静态：CoordinateGate PASS205、LevelIdGate PASS185；`git diff --check HEAD` exit0；`git status --short` 仅本文件（见 §5）。

## 4. 方法与边界 / 未做
- **新方法（Gates §0.6）**：本轮是 fresh 子代理；重新从源 `Zombie.cpp` 的 `PlayDeathAnim`/`UpdateDeath`/`UpdateZombieFalling`/`Update`/`Reanimation::Update` 逐行复核 R129 四条因果链，并独立 fresh build + 六份双窗真窗重跑（不引用制作席旧日志）；从日志实际抽 `cueAt=91/cueLast/cueNow`、`removedAt`、四抽 clone 哈希与逐 tick altitude 作为证据，而不是只看 pass 计数。
- **未做 / 不计**：未跑 natural 20 波、未跑 validate-data/selftest/golden/capability（非本机制席必需）；未做真实听感（探针 `--mute`，仅 CueLog/时机/RNG/state）；未另建仓外 scratch 场景（lead 本轮要求尽快收敛）；未重扫 4-1 之前或第四大关旧全量，未扩跑旧 W3/W4 Dev 探针（Lead 裁定）。
- **deferred 不变**：磁力×Z22 Ladder（5-3 首通不可自然达，SCOPE §8.12）与 W5 finished replay（§8.11）未改、未声称已修，不进入本轮 PASS/FAIL。
- **附注（非本轮 FAIL）**：源 `UpdateZombieFalling:3330-3332` 在 `PHASE_POLEVAULTER_PRE_VAULT` 对 FALLING 多减 1；项目 `StepFalling:1487-1504` 无此相位分支。DYING 的 phase 为 DYING 不会触发；W5 的 POLE_VAULTING allowed（5-2）不含 Ladder、含 Ladder 的 allowed 关不含 POLE_VAULTING，5-3 首通不达；仅记录静态观察，未计新 FAIL。
- 旧 W3/W4 Dev 探针 OBS 细目：`src/Dev/R80NewspaperProbe.cs:478-482,619-623` 仍断言 `removedAt == animTicks+99` / `state.DeathTicks == animTicks+99`；`src/Dev/R87ClipZ07Probe.cs:851-856,928-929` 同样以 `animTicks+99` 与 `DeathTicks=animTicks+99` 为期待。它们不在 Lead 本轮规定的重扫门禁内，**不算新 FAIL**；若后续重跑需按源 +100 同步。

## 5. 工作树 / 最终判定
- 本席仅新增 `docs/INDEPENDENT_W5_M3_REVIEW28_MECH_R141.md`；未改 `src/`、`tests/`、`docs/W5_M3_R129.md` 或任何生产/测试数据；无 commit。工作区日志在 `D:/all/项目/DSH工作区/work/w5-m3-review28-mech/` 与 `.../runs/w5m3r28mech_*`。
- **最终判定：PASS — W5-M3 第二十八轮机制 / 音频席（HEAD `8e904b1`，首通范围），新 FAIL=0。** R129 的四项（per-type 0.62/0.68、持盾致死四抽顺序、爬梯死亡 Falling、hold/fade +100）成立；官方 fresh 六跑、Core 2006/0、双窗 161/142/144 与静态门禁全绿。
