# W5-M3 第七轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m3-review7-data`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review7`。
> 项目 `D:\all\项目\PVZGodotZP`；审定代码 HEAD=`0037cbf6bdcb3dc91471d7dad69e6f1bd0346afc`（`0037cbf`，R111 第六轮复审全修）。开工时 `git status --short` 为空；本席只读 production/test/data，未 commit；仓内只新增本文件。
> 落盘时仓库 HEAD 历经两次并行 docs 提交：`39468f9`（新增并行 MECH/VISUAL 报告）→ `2f7f674b8195502d20453f0363dca6ef17a83c58`（lead 将本报告 v1 入库）；`git diff --name-status 0037cbf 2f7f674` 仅三份 review docs，无 product/test 改动，故全部实跑/代码引用仍为同一代码 0037cbf。本报告当前相对 HEAD 为未提交修订（`git status --short`：`M docs/INDEPENDENT_W5_M3_REVIEW7_DATA_R141.md`；为对上文并行 FAIL/HEAD 的校准，本席未 commit）。
> 范围：只验 **5-3 / 5-2 / 5-1 边界 / R111 近期改动**；**首通**范围；W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8#11 明确 **deferred**；W5-M3 磁力×Z22 Ladder 按 §8#12 lead 裁定 **deferred 到 M4 前**（不计 FAIL、不声称已修）；未重扫 4-1 之前或第四大关旧全量。
> 证据根=`D:\all\项目\DSH工作区`（下文相对路径未写全路径均相对此根）；项目文件相对项目根；原版对照根=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。

## 0. 结论（先给 lead）

**FAIL（W5-M3 第七轮数据 / 交互 / 预览席，审定 HEAD 0037cbf，首通范围）— 新发现 1 条产品级 FAIL（W5-M3-R7-DATA-01）；本席因此不能给 PASS。**

| 新 FAIL | 严重度 | 一句话 |
| --- | --- | --- |
| **W5-M3-R7-DATA-01** | 中（G2 状态 / G7 RNG 流；5-3 首通可达） | **R111 的 rival 吃拍门控写在 `HeadDropped` 早退之前**：被催眠僵尸在首吃拍前断头后，下一吃拍仍把 `EatingActive=true`（2/2 新 seed）；源 `CheckIfPreyCaught` 先因 `!mHasHead` 返回（`Zombie.cpp:6862`，早于 `:6866-6874` 吃拍门、`:6876-6881` rival 查找），`EatZombie→StartEating` 永不发生，`mIsEating` 应一直为 false。结果：此状态再被致死会多 2 个 StopEating draws（实测 4；源应 2）；rival 消失时 StopEating 多掷 Speed/Rand(2)（实测 3 draws 中 2 个多余、Speed .17→.26097/.25894；源只应 1 个 headless bleed draw、Speed 保持 .17）。 |

- **R111 针对第六轮 4 条产品 FAIL 的修复中，本席能独立复验的 RNG/状态/吃拍门控部分成立**：`R6-DATA-01` 走已有梯入口按全局吃拍门控——独立 Core scratch 状态/吃拍 **24/24**（0x5A21 + 10 个新 seed + 10 个新 x + 3 个 chilled seed；全部首个 `LadderClimbActive` 的 age 是「目标已在 CHEW 矩形后首个吃拍」，预爬全 Walking/不 Attacking/不吃/EatingActive=false、0 draw、speed/anim 不变；`+4t` alt=3.2 亦成立）。R111 的 pre-beat 盾破（5/5 新 seed，恰 2 draws、carry 取消、speed 回 .23..37、anim_walk、blend0、随后恢复吃）、pre-beat 致死（5/5 新 seed，恰 2 draws、speed/anim 不变；Walking control 2、真吃 control 4）复验成立；普通 rival 吃拍（2/2 seed，首次 EatingActive 在 `%4==0`）也成立。**注意：R111 新写「爬梯只推进步态时钟、不施加 `_ground` 水平位移（WalkDeltaX=0、X 只 −0.5/t）」被并行 MECH/VISUAL 第七轮判为源不正确（M3-R7-MECH-01 / M3-R7-VIS-01，已提交 docs 39468f9）；本席只把吃拍/状态/0 draw 作为 R6-DATA-01 的通过项，不把该 X 轨迹当源正确 PASS。并行 MECH 另判 MECH-02/03，本轮文档里可见。** 见 §3。
- **fresh 官方六跑全绿**：R105 M3 800/1280 各 **73 pass / 0 fail**；R93 M2 双窗各 **136/0**；R49 M1 双窗各 **144/0**、`VALUES` 各 **91/0**、digest 同 `9C054AD5209480E2` len1068；fresh build **0 errors/0 warnings**；Core **1978 passed / 0 failed**；独立 5-3 数据重算 **20/20**；CoordinateGate/LevelIdGate PASS、`git diff --check HEAD~1 HEAD` exit0。**但官方探针/Core 1978 均覆盖不到 R7-DATA-01 的 rival+断头+首吃拍窗口，故全绿仍漏本条。** 见 §1、§4。
- **5-3 数据 / route / 预览 / Butter / Ladder 官方 fresh 证据未回归**（§4）；磁力×Z22 和 finished replay 继续 deferred，未做 PASS 依据。

## 1. 本轮 fresh 实跑（HEAD 0037cbf，本席实跑）

| 检查 | 结果 | 证据（相对 DSH工作区）及 SHA256 |
| --- | --- | --- |
| 官方 runner 首次 800 自带 fresh `dotnet build PVZGodotZP.sln -c Debug` | exit0；**0 errors / 0 warnings**；4.09 s | `runs\w5r7data_m3_800\build.log`（84 B） |
| `R105W5M3Probe` 800×600（locale en，`--mute`） | exit0；**73 pass / 0 fail**；749 行；`SUMMARY` `:589` | `runs\w5r7data_m3_800\run.log`，110659 B，`E88503E4A2275EA533F73E61B72925F5AD5FCA3BDC9C397443ED2BD46FEC0897` |
| `R105W5M3Probe` 1280×720-Wide（`-NoBuild -Wide`） | exit0；**73 pass / 0 fail**；749 行；`:15 visible=1066x600`；`SUMMARY` `:589` | `runs\w5r7data_m3_1280\run.log`，110748 B，`909A5EEC851A65DAB91D226859621F428276DF54B3C1DC3A527BAE2D5DFD7EF6` |
| `R93W5M2Probe` 5-2 800×600（locale-neutral runner 副本） | exit0；**136 pass / 0 fail**；3951 行；`SUMMARY` `:3160` | `runs\w5r7data_m2_800\run.log`，598320 B，`C99F91512AD05C47669FD2C8093962166C2AED314B527B06E315D93CFE3A65C3` |
| `R93W5M2Probe` 5-2 1280×720-Wide | exit0；**136 pass / 0 fail**；3949 行；`SUMMARY` `:3168` | `runs\w5r7data_m2_1280\run.log`，598021 B，`CF67342C29DFDDB970776B78224AAD5164B5EA9CB50484A50DC69F5AD3AE346D` |
| `R49W5M1Probe` 5-1 边界 800×600 | exit0；**144 pass / 0 fail**；`VALUES` 91/0 `:536`；digest `:258` 同值；3083 行；`SUMMARY` `:2414` | `runs\w5r7data_m1_800\run.log`，428477 B，`3B0BA6A17AA7C0476614520487DB193CBE74E8F2B6AEDA56863A335DF20657C5` |
| `R49W5M1Probe` 5-1 边界 1280×720-Wide | exit0；**144 pass / 0 fail**；`VALUES` 91/0 `:536`；digest `:258` 同值；3080 行；`SUMMARY` `:2414` | `runs\w5r7data_m1_1280\run.log`，428490 B，`511165F68748E842703438690D1AB7CDC80E97F5655DB6E165313622632E39F4` |
| Core 全量 `dotnet test ... -c Debug --no-build --nologo` | exit0；**1978 passed / 0 failed / 0 skipped**；15 s | `work\w5-m3-review7-data-r141\core-full-tests.out`，334 B，`62E75088CDD7191D3AFF07CC579122774475C498FD726B9CE67E2847C02E08B4` |
| 5-3 独立数据重算（同源 R6 脚本 fresh 重跑） | exit0；**good=20 bad=0** | `work\w5-m3-review7-data-r141\dataaudit.out`，1158 B，`D9ED53445A2773BF4D568DA005A48ED3E4D2E9FE19D5EBAC4BC5E5B6728BC15A`（同 R6，输入未变） |
| 静态门禁 | CoordinateGate PASS（205 files）；LevelIdGate PASS（185 files）；`git diff --check HEAD~1 HEAD` exit0 | `work\w5-m3-review7-data-r141\coordinategate.out` / `levelidgate.out` |
| 仓外 R7 独立 Core scratch（§2、§3） | exit0；52 行（含 1 条未用变量 compiler warning） | `work\w5-m3-review7-data-r141\dataprobe.out`，14719 B，`843808985F2FCD1051FD73394D5DDF65E3E207AB6E698D64DCFE8AB7897B1535`；`dataprobe\Program.cs` 18613 B `83E2991FF62C4345A5DBB423D07EF8950205F5FA13047E21013AC8C73FB29447`；csproj 488 B `50554FFE5752AAA2754F1AD373F16D38269F297F83340439039F0E93402AF90A` |

六份 Godot runner 均 `exit=0 timedOut=False`、全日志无 `^R105M3/^R93M2/^R49 FAIL` 行。运行命令（cwd `D:\all\项目\DSH工作区`）：

```powershell
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r7data_m3_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r7data_m3_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r7data_m2_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r7data_m2_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r7data_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r7data_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo
pwsh -NoProfile -File work\w5-m3-review7-data-r141\dataaudit.ps1
dotnet run --project work\w5-m3-review7-data-r141\dataprobe\dataprobe.csproj -c Debug --nologo
```

M1 双窗 `R49 DIGEST battle=9C054AD5209480E2 len=1068`（`run.log:258`，未变）；`R49 VALUES ... pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`（`:536`，两窗同值）。

## 2. 新 FAIL 详证 — W5-M3-R7-DATA-01：rival 吃拍门早于 HeadDropped 早退，断头被催眠僵尸在吃拍被错置 EatingActive=true

### 2.1 原版：`CheckIfPreyCaught` 先 return `!mHasHead`，断头后永不执行 rival 吃拍 / StartEating

- 源 `Lawn\Zombie.cpp:6824-6864` 的 `CheckIfPreyCaught` 早退表列了 `mZombieHeight == HEIGHT_FALLING`、**`!mHasHead`**（`:6862`）、`IsFlying()` 等，然后才是 `:6866-6874` 的 `aTicksBetweenEats = TICKS_BETWEEN_EATS(4)`（`mChilledCounter>0` 时 ×2=8）与 `if (mZombieAge % aTicksBetweenEats != 0) return;`。吃拍后再 `FindZombieTarget()`（`:6876`），有目标则 `EatZombie(aZombie); return;`（`:6879`）。
- `EatZombie`（`:7134-7141`）先 `theZombie->TakeDamage(DAMAGE_PER_EAT, 9U)`，然后 **`StartEating()`**（`:7137`）；`StartEating()` 在 `:6722-6727` 才 `mIsEating = true`。因此断头前从未吃过 rival 的僵尸，`mIsEating` 永远是 false：断头后每个 tick 的 `CheckIfPreyCaught` 都在 `:6862` 返回，不会再 `EatZombie`/`StartEating`，也不会走到 `:6898-6900` 的 `StopEating()`。
- `StopEating()`（`:6800-6813`）在 `!mIsEating` 时 `:6802-6805` 立即 return，不调用 `StartWalkAnim(20)`、不掷 `PickRandomSpeed`/`Rand(2)`。死亡路径 `PlayDeathAnim` 的 `StopEating()`（`:8957`）同理 no-op，只留下 death 的 rate + `Rand(100)` 2 draws。

### 2.2 项目 HEAD 0037cbf：rival 分支先于 `HeadDropped` 早退，R111 新门控仍会置 EatingActive

- `src\Actors\WalkerComponent.cs:270` 进入 `Phase==Attacking`；`:286-292` 首先查 `TryGetZombieFoodTarget`，找到 rival 就执行 R111 新增的 `:289-290`：
  `if (actor.AgeTicks > 0 && actor.AgeTicks % EatIntervalTicks(actor) == 0) actor.EatingActive = true;`，随后 `ChewZombieTarget(...); return;`。
- **`if (actor.HeadDropped)` 的植物路径早退在 `:335-339`，位于 rival 分支之后**；`:335` 的早退因此对 rival 路径永远不会被先执行。`ChewZombieTarget` 内部虽有 `if (actor.HeadDropped) { AdvanceEatReanim; return; }`（`:670-674`）拦伤害，但 `:290` 已在调用前把 `EatingActive` 置 true——正是 bug。
- 对照植物路径：`:335-339` 的 `!mHasHead` 等价早退在 `onEatBeat`/`:351` 的 `EatingActive=true` 与 `:348` 的 `TryStopForLadder` 之前，R110 的断头修复成立（fresh 官方 `run.log:586` 仍 `EatingActive=True headDropped=True` 是「断头前已经吃过」的合法状态）。R111 自己也在 `docs\W5_M3_R111.md:19` 写「rival `ChewZombieTarget` 只有吃拍才置 `EatingActive=true`（不再每 tick 提前置 true）」——本席证明该清理没有覆盖断头早退，仍有洞口。

### 2.3 仓外 fresh Core 动态复现（新 seed 7A340001/7A340002）

夹具 `work\w5-m3-review7-data-r141\dataprobe\Program.cs`（只引用本次 fresh build 的 `PVZGodotZP.Core.dll`，未改主仓）：`ProbeHost : NullActorHost, IActorHost`（Roof，`HasLadderAt` 可由 `LadderExists` 控制；`TryGetPlantTarget` 用 `PlantStackRules.FindPlantTarget`）。`RivalHeadDropBeforeBeat`：不种植物；同一位置 x=300 row0 放两只 `Z_01`（handle 0x7A000011/0x7A000012）；`ActorSimulation.StartMindControlled(ch, host)` 令 ch 为被催眠、Speed=.17（与源 `StartMindControlled` 同）；只 `Step(ch)`（rv 只作为 rival target 保持重叠、不 Step）。`AgeTicks=14` 时达到 `Phase=Attacking && EatingActive=false`（`%4=2`），此时 `ActorSimulation.ApplyDamage(ch, 200, DamageKind.Normal, host)`：`Z_01` 的 Head 阈值是 `BodyMaxHealth/3 = 270/3=90`（`src\Data\GameData\actors.json` Z_01 `damageStates.headNumerator=1/headDenominator=3`），200 后 Health 270→70、`HeadDropped=true`、仍活。随后继续真实 Step：

| seed | pre-hit age / %4 | 断头后 age15 | 下一吃拍 age16 | 结论 |
| --- | --- | --- | --- | --- |
| 7A340001 | 14 / 2 | `phAttacking eatFalse headTrue hp70 dr1` | `eatTrue headTrue`（`%4==0`） | **bug=True** |
| 7A340002 | 14 / 2 | `phAttacking eatFalse headTrue hp69 dr1` | `eatTrue headTrue`（`%4==0`） | **bug=True** |

原文（`dataprobe.out:45-49`，两例同型，`:49` `RIVALHEADSUM bugSeeds=2/2`）：

```text
RIVALHEAD seed=7A340001 bug=True consequence=True preAge=14 preMod4=2 hp=270->70 afterLethalHealth=0 hit=False headAfterHit=True aliveAfterHit=True firstBeatSeen=16 firstEatAge=16 eatAtBeat=True stayedAttacking=True lethalDraws=4 died=True
   age15:phAttacking:eatFalse:headTrue:hp70:dr1 | age16:phAttacking:eatTrue:headTrue:hp70:dr1 | ...
```

**后果 1（致死多 2 draws）**：在 age16 的错误 `EatingActive=true` 状态再 `ApplyDamage(ch,1000,Normal)`：实测 **4 draws**（`PickRandomSpeed`+`Rand(2)` 的 StopEating 2 + death 2），source 因 `StopEating()` no-op 应只 **2**（death rate+Rand100）。两 seed 均 `lethalDraws=4 died=True`（`:45,:47`）；与 R111 Core 新测 `PreBeatAttacking_Z01Lethal...` 相同 4/2 对比形态，但这次是 rival 断头后的 `EatingActive` 被错置而非 pre-beat 窗口。

**后果 2（rival 消失时多 StopEating 重掷并改速）**：`RivalHeadDropRivalGone` 在同一错误状态（`bugState=True`）把 rv 从 `host.Zombies` 移除，再 Step 一次：**`drawsAfterRivalGone=3`**（2 个 StopEating `PickRandomSpeed`+`Rand(2)` 重掷 + 1 个 `ActorSimulation.TryHeadlessBleed` 的 `Rand(5)`），`Speed 0.17 -> 0.26097387`（seed 7A340001）/ `0.25894126`（7A340002），`phase=Walking`。source 在同状态 `CheckIfPreyCaught` 于 `!mHasHead` 返回，`mIsEating=false`，**只应有 1 个 headless bleed draw，Speed 保持 .17**。原文（`dataprobe.out:50-52`）：

```text
GONE seed=7A340001 bugState=True bad=True preAge=14 head=True eatBefore=True drawsAfterRivalGone=3 expectedSourceDraws=1 phase=Walking speed=0.17->0.26097387 anim=anim_walk->anim_walk
GONE seed=7A340002 bugState=True bad=True preAge=14 head=True eatBefore=True drawsAfterRivalGone=3 expectedSourceDraws=1 phase=Walking speed=0.17->0.25894126 anim=anim_walk->anim_walk2
GONESUM badSeeds=2/2
```

### 2.4 5-3 首通可达性 / 严重度 / 盲区 / 最小修法方向

- **可达**：`src\Data\Levels\5-3.json:42` 的 chooser pool 含 **`HYPNO_SHROOM`**，`:68-72` allowedZombies 含 **`ZOMBIE`**（Z_01）。5-3 白天催眠菇可能被种下并催眠普通僵尸；被催眠 Z_01 遇到未被催眠 Z_01 会走 rival 吃（本席 fresh `RIVALSUM ok=2/2`：同型两 Z_01 正常 rival 吃拍首次 `EatingActive` 为 age16 `%4==0`、rival 270→258，证明 rival 路径不是死分支）。**首吃拍前的 Attacking 窗口**（本例 age14→16 共 2 tick）里用合法伤害把 Body 打到 70（≤90）：例如 5 次 BUTTER 40 或 10 次 KERNEL 20 同时/近时命中；是可达状态，不是不可能 fixture。
- **影响**：不是新的全局 RNG 偏移（只在断头后的两个后续场景产生额外 draw），但直接违反 G2（EatingActive/mIsEating 状态）与 G7（RNG 流）；断头后本不该再触发 StopEating reroll，现会改 Speed/walk clip、偷换动画锚点，并影响后续 bleed/死亡随机序列。严重度中；因为需要 rival+断头+首吃拍时间窗，首通中概率低但 5-3 可达。
- **为什么 73/0、1978/0 仍漏**：R105 官方探针的 headless 场景是 **植物 WALL_NUT 路径**（`R105W5M3Probe.cs`，断头前已 `EatingActive=true`，`run.log:586`）；R111 3 个新 Core 测（`W5M3R111Tests.cs`）只测 plant ladder/climb、Z_22 pre-beat 盾破、Z_01 pre-beat 致死，**均未构造被催眠 rival 吃**；`Rival` 路径没有 HeadDropped 后的 EatingActive pin。R112..? 本轮未新增其他 rival 测。
- **最小修法方向**：在 `WalkerComponent.cs` 的 `Phase==Attacking` 分支，把 `if (actor.HeadDropped) { AdvanceEatReanim(actor); return; }` 从 `:335-339` 提到 `TryGetZombieFoodTarget`（`:286`）之前（在 `IsTangleKelpTarget` 早退之后），或在 rival 分支把 `EatingActive=true` 与 `ChewZombieTarget` 都加上 `!actor.HeadDropped` 门。补 Core pin：`Rival` 夹具（两 Z_01、StartMindControlled、overlap>=20）到 `Attacking && !EatingActive`，`ApplyDamage(200)` 断头，继续到下一吃拍断言 `EatingActive==false`；再 `Remove(rv)`→下一 Step 仅 1 个 bleed draw 且 Speed=.17 不变；或再 `ApplyDamage(1000)`→仅 2 death draws。修后按 FIDELITY_GATES §4 三席复审必须重跑。

## 3. R111 目标修复 / 近期改动的独立动态复验（PASS 部分）

全部用 `work\w5-m3-review7-data-r141\dataprobe.out` 的 fresh Core scratch，新 seed 不复用前轮结果；同时以 fresh 官方 R105 日志 `:489,:575,:586` 对读。

| 套件（`dataprobe.out` 行） | 结果 | 关键实测 |
| --- | --- | --- |
| **R6-DATA-01** 走已有梯全局吃拍门，24 例（`:3-27`） | **24/24 PASS（仅吃拍门控/状态/0 draw）** | 0x5A21 x=330：`climbAge=820 mod0 firstBeatWithTargetIdx=819 climbIdx=819`，预爬 none Attacking/Eat、全 0 draw，`climbDraws=0`、speed/anim 不变、climbAlt=0、climbX=230.508；+4t alt=3.20、x=228.508（−2.0）、local 38.155→38.565、delta4=0。10 新 seed x=330 ages `564,832,524,620,720,660,556,668,752,604` 全 `%4==0`；x=331..355 十个值 ages `584,632,644,652,656,668,676,692,716,800` 全 `%4==0`；3 chilled ages `1240,1376,1536` 全 `%8==0`。每例都 `firstBeatWithTargetIdx==climbIdx`，即无更早「目标在 CHEW 矩形且吃拍」的 tick。 **X 列（−2.0/4t、delta4=0）只是 R111 的错误 pin，已由并行 MECH-01/VIS-01 判错，本席不把它计入 PASS 依据。** |
| R111 fresh 官方 ordinary ladder（`runs\w5r7data_m3_800\run.log:489` 及 1280 同号） | 官方 pin 通过；X-only 已被并行 MECH/VIS 判错（本席不采信为源正确） | `ageAtClimb=608 mod4=0 ... climbStepDraws=0 sawAttacking=False ateFlag=False speed .31975013→.31975013 anim_walk→anim_walk ... midLocal 38.3998→38.955067 midCursor同值 midAlt0→3.2 midX230.75815→228.75815 midRate14.183293`；两窗同数值。 |
| R111 fresh 官方 mid-climb blend20（`:575`） | 官方观测一致；触发 tick 时序归并行 MECH-03，本席不判源正确 PASS | `local 0→0.55205524 cursor 0.55205524 rate=14.101411 blend=20→16 activeBlend=True clip=anim_walk/anim_walk alt0→3.2 x230.111→228.111`；两窗同值。 |
| R111 pre-beat Z_22 梯盾破 500 normal，5 新 seed（`:28-33`） | **5/5 PASS** | preAge 226/224/223/220/223（含 `%4=0` 但仍 EatingActive=false 的合法「pose 已进、未吃拍」）；每例恰 `draws=2`、`died=False`、shield0/type0、`LadderCarrying=false`、Phase 回 Walking、`EatingActive=false`、`WalkHardCutPending=true`、speed .79..81→.23..37（如 .7964133→.25878388）、anim_ladderwalk→anim_walk；继续 Step 9–12t 后恢复正常吃（`resumesEat=True`）。 |
| R111 pre-beat Z_01 致死 1000 normal，5 新 seed（`:34-39`） | **5/5 PASS** | preAge 600/588/546/661/666；每例恰 `preDraws=2`、died、speed/anim 不变；同 seed age−1 Walking control `walkDraws=2 walkSpeedSame=True`；真吃（EatingActive=true）control `eatDraws=4 eatSpeedChanged=True`（e.g. 604/604）. |
| rival 正常吃拍基线 2 seed（`:40-44`） | **2/2 PASS** | 始终 overlap；first `Phase=Attacking` age14，first `EatingActive=true` age16（`%4==0`），此前 rival HP 270 不变，首拍后 270→258 每吃拍 −4；`damageBeforeEat=False`。 |

**并行第七轮（已提交 docs 39468f9；本席落盘前出现）**：MECH 席判 M3-R7-MECH-01/02/03、VISUAL 席判 M3-R7-VIS-01（爬梯 `_ground` X 位移缺失 / 首吃拍前梯子才到的 blend 表现 / StopEating 触发 tick 未同 tick UpdateReanim）；MECH 报告 `:113` 亦已静态指出本席 R7-DATA-01 的 rival 断头洞口，但未构造 fixture、未计 FAIL（称旧互吃边界、需 Hypno charm）。本席用新 seed 动态证据将该洞列为 DATA-01。**本席接受/不推翻并行 MECH/VIS 的 FAIL；本席的 24/24 只验证 R6-DATA-01 吃拍门控/状态/0 draw，不验证/不背书 R111 新 pin 的「Ladder-only X」数值。** 补充：本席未做听觉/像素/PNG 模板判定；`AdvanceClimbGaitClock` 的视觉像素结果归 VISUAL 席。

## 4. 5-3 数据 / route / 预览 / Butter / Ladder（fresh 官方检查结果，未改断言）

- **独立 5-3 数据重算 20/20**（`work\w5-m3-review7-data-r141\dataaudit.out`，同源脚本 fresh 重跑）：schema3/index43/area5/sub3/`capabilities.levelScene=true`；roof rows5 playable0..4；allowed `[ZOMBIE,CONEHEAD_ZOMBIE,LADDER_ZOMBIE]`；pool 5-1=33 / 5-2=34 / 5-3=35，`pool[0..33]==5-2.pool`、`pool[34]=KERNEL_PULT`、distinct 35、无 `COFFEE_BEAN`；chooser cap10 required6；reward `[COFFEE_BEAN]` next5-4；5-1 含 CABBAGE_PULT 不含 FLOWER_POT、5-2 末项 FLOWER_POT；20 波 budgets 按源重算 0 mismatch；flagWaves `[9,19]`、pointMultiplier1；intro 8380/5kf/house PLAYERS_ROOF/street `[Z_01,Z_02,Z_22]` capacity10/chooseyourseeds/noDave；music grazetheroof loopOffset 3.999637188208617；background5 offsetX−220；seedBankSlots6；readySetPlant1830；mowerEntryTicks550。
- **fresh 官方数据/route/预览行**（`runs\w5r7data_m3_800\run.log`，1280 同号同值）：`:16` data v3 cap true pool35；`:17` pool=5-2+KERNEL_PULT/no COFFEE_BEAN/reward COFFEE_BEAN；`:18` allowed only NORMAL/CONE/LADDER，20 waves flag9,19 intro LADDER waves10,19，final-wave missing CONE budgets；`:19` intro full roof/music/background/slots/pots；`:20` `impl5=[5-1,5-2,5-3] impl54=False`（未越权开 5-4）；`:94` street preview `Z_01x6+Z_02x2+Z_22x1=9` 无其它类型；`:95` off-board Z22 preview speed=.36497122 单次 generic roll；`:173` 真 chooser pool35 含 KERNEL 不含 COFFEE；`:180` 真 pointer 选 6 张入 bank6/6 无 warning；`:235-236` 真 Battle exact20 waves/15 预置盆 cols0..2×rows0..4/grazetheroof/6 卡。仅数据/预览口径，不代视觉像素席。
- **Butter**（`:249-261` fresh 全 PASS，未受 R111 改动影响）：`:250` live KERNEL start0 speed−.105579846 scale.95 / BUTTER start−.87964594 speed−.051554598 scale.8；`:251-252` 1/4 Rand(4) 实发双方、butter pending 隐藏 kernel/显示 butter 后恢复；`:253` 实命中 KERNEL20/BUTTER40、ButterSplat 产生；`:254-256` 命中/落地 cue 分流（KERNEL→kernel_splat，BUTTER→butter+按 helmet，无 generic）；`:257` ButteredCounter=400；`:258` overlay world oracle；`:261` 400t immobile 结束恢复隐藏。仅数据/事件口径，未听感/未 PNG。
- **Ladder**（`:474-586` fresh 全 PASS）：`:475` GridItem layerZ9<ZombieBody10；`:478-480` Z22 carrying spawn speed .79..81 →真实 PLACING 50t→AddALadder(2,0)、shield0/type0、`ladder_zombie` cue、随后爬；`:483` Z22 爬梯 alt+.8/t 至≥90→Falling；`:489` ordinary Z01 走已有梯（见 §3）；`:500` PoleVaulter 遇梯改爬；`:511` Digger 忽略；`:521-522` Z22 对 SUNFLOWER 不搭梯/盾破吃中 cursor 清0；`:526,:545` WALL_NUT 死/多植物格清除梯；`:535-536` 盾阶段/破盾粒子/取消 carrying 不空气梯；`:552` 放置中目标消失 fallback；`:564,:574,:575,:586` R109/R110/R111 场景仍全 PASS。
- **defer 边界**：磁力×Z22 继续 defer 到 M4 前（`WORLD5_SCOPE.md:317`），未改、未计 FAIL、未声称已修；5-3 首通白天 MagnetShroom 睡眠、pool 含 MAGNET_SHROOM 但 COFFEE_BEAN 仅 reward；finished replay（`WORLD5_SCOPE.md:316`）未作为依据。未重扫 4-1 前/W4 旧全量/5-4..5-10。

## 5. OBS / 限制 / 未跑项

- **OBS-R7-01（既有 pose 入点近似，未计新 FAIL）**：rival 基线 2 seed 中，rival 从 age1 起就重叠且 age4 是 `AgeTicks%4==0` 吃拍，但项目直到 age14 的 walk frameEvent 才 `Phase=Attacking`，age16 才 `EatingActive=true` 并首次伤害 270→258；源 `CheckIfPreyCaught` 没有 pose 门，age4 就会 `EatZombie→StartEating`。这是 R6-DATA 报告 `:122` 已记录、前轮未计的同型「Attacking pose 于 walk frameEvent 才进」近似（且它使 rival 路径可能迟多个 tick）。本席沿用不另计 FAIL，但它是 rival 路径下一处对源偏差，建议修 R7-DATA-01 时一并对源。
- **OBS-R7-02（代码级，未单独计条）**：`ActorInstance.IsEating`（`ActorInstance.Snorkel.cs:52-53`）仍为 `Phase==Attacking || Snorkel...`，被 `ZombieMeleeRules` overlap≥0（`NightPlantComponents.cs:618`）与 shooter/mine 等使用；因此 R111 之后 pre-beat Attacking pose 仍被这些查询当成 mIsEating=true（与 R111 的 EatingActive 语义不一致）。本席未为它构造额外动态 FAIL；建议与 R7-DATA-01 一起审视（同源 `mIsEating`）。
- **未跑**：本席没跑 validate-data / golden / selftest / capability 全门禁，不把未跑写成 PASS；未全 20 波自然通关/奖励存档；未听感、未截图像素/PNG 模板；R111 的 visual 像素结果归并行 VISUAL 席。
- **夹具边界**：R7-DATA-01 是仓外 Core 动态 fixture（`ActorSimulation.Step` + `StartMindControlled` + `ApplyDamage`），不是完整自然 5-3 录屏；可达性由 5-3 数据 pool/allowed 与普通 rival 基线 2/2 确认。伤害 200 是源管线合法的 `ApplyDamage(Normal)` 模拟（5×BUTTER 或 10×KERNEL 等价）。**未改 production/test/data、未 commit；仓内只新增本文件。**

## 6. 最终判定

**FAIL — W5-M3 第七轮数据 / 交互 / 预览席，审定代码 HEAD 0037cbf（落盘 docs HEAD 39468f9，仅并行 docs 提交），首通范围。数据席新 FAIL=1：W5-M3-R7-DATA-01（R111 rival 吃拍 `EatingActive=true` 位于 `HeadDropped` 早退之前；首吃拍前断头的被催眠 Z_01 到吃拍被错置 EatingActive=true，2/2 新 seed；随后致死 4 draws 源应 2，rival 消失 3 draws/速度 .17→.26 源应 1 bleed/Speed .17）。并行 MECH/VISUAL 第七轮另有 4 条 FAIL（MECH-01/02/03、VIS-01），见其已提交 docs；三席均为 FAIL。** 其余本席复验全绿：R6-DATA-01 走已有梯的全局吃拍门控 24/24（0x5A21 age820，10 新 seed + 10 x + 3 chilled）；R111 pre-beat 盾破 5/5、pre-beat 致死 5/5、rival 正常吃拍 2/2；fresh 官方六跑 M3 73/0×2、M2 136/0×2、M1 144/0×2（VALUES91/0×2、digest 同值）；Core 1978/0；数据重算 20/20；gates PASS。请修 rival 分支 HeadDropped 早退顺序并补 Core/真窗 pin 后重跑三遍独立复审。**