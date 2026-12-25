# W5-M3 第八轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m3-review8-data`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review8`。
> 项目 `D:\all\项目\PVZGodotZP`；审定代码 HEAD=`942009e41f090ed9f89f5eef6e75c4e1b97eef2a`（`942009e`，R112 第七轮复审全修）。开工时 `git status --short` 为空；本席只读 production/test/data，未 commit；仓内只新增本文件。
> 范围：只验 **5-3 / 5-2 / 5-1 边界 / R112 近期改动**；**首通**范围；W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8#11 明确 **deferred**；W5-M3 磁力×Z22 Ladder 按 §8#12 lead 裁定 **deferred 到 M4 前**（不计 FAIL、不声称已修）；未重扫 4-1 之前或第四大关旧全量。
> 证据根=`D:\all\项目\DSH工作区`（下文相对路径未写全路径均相对此根）；项目文件相对项目根；原版对照根=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。

## 0. 结论（先给 lead）

**FAIL（W5-M3 第八轮数据 / 交互 / 预览席，审定 HEAD 942009e，首通范围）— 新发现 1 条产品级 FAIL（W5-M3-R8-DATA-01）；本席因此不能给 PASS。**

| 新 FAIL | 严重度 | 一句话 |
| --- | --- | --- |
| **W5-M3-R8-DATA-01** | 中（G2 状态机 / G7 行为；5-3 首通可达） | **`HeadDropped` 的无头僵尸在 `Walking` 状态仍被 Walker 的 Walking 目标获取逻辑捕获：走到植物进入攻击矩形的下一个 walk frameEvent 就进入 `Phase=Attacking`，随后每 tick 只走 Attacking 分支的 `HeadDropped` 早退（`AdvanceEatReanim`），X 完全冻结、永不离开攻击态、也不咬（wall HP 4000→4000）。** 源 `CheckIfPreyCaught` 在 `Zombie.cpp:6862 !mHasHead` 直接 return，早于吃拍门与目标查找；`ZombieNotWalking()` 不含 `mHasHead`，所以无头僵尸必须继续行走（`_ground` 步态），永不进入吃相、永不获取目标。 |

- **fresh 官方六跑全绿**：R105 M3 800/1280 各 **75 pass / 0 fail**；R93 M2 双窗各 **136/0**；R49 M1 双窗各 **144/0**、`VALUES` 各 **91/0**、digest 同 `9C054AD5209480E2` len1068；fresh solution build **0 errors/0 warnings**；Core **1981 passed / 0 failed**；5-3 独立数据重算 **20/20**；CoordinateGate/LevelIdGate PASS。**但官方 75 项和 Core 1981 均没有「Walking 时断头 → 仍 Walking 走进植物」这一路径的 pin，故全绿仍漏本条。**
- **R112 / R7 目标修复中本席数据角度能独立复验的部分成立**：R7-DATA-01（rival 吃拍门早于 HeadDropped 早退）已修——原 R7 scratch 原样重跑 `bugSeeds=0/2`、`lethalDraws=2`、rival 消失 `draws=1` 且 Speed 不变；另 4 个新 seed 的独立复核 **4/4**（`everEating=False`、12 tick 内每 tick 仅 1 个 headless bleed draw）。fresh M3 日志 `:575-576,:587,:592` 的 R112 四项修复观测通过。见 §3。
- **5-3 数据 / route / 预览 / Butter / Ladder 官方 fresh 证据未回归**（§3.3）；磁力×Z22 和 finished replay 继续 deferred，未做 PASS 依据。

## 1. 本轮 fresh 实跑（HEAD 942009e，本席实跑）

| 检查 | 结果 | 证据（相对 DSH工作区）及 SHA256 |
| --- | --- | --- |
| 官方 runner 首次 800 自带 fresh `dotnet build PVZGodotZP.sln -c Debug` | exit0；**0 warnings / 0 errors**；5.58 s | `runs\w5r8data_r141_m3_800\build.log`（84 B） |
| `R105W5M3Probe` 800×600（locale en，`--mute`） | exit0；**75 pass / 0 fail**；781 行；`SUMMARY` `:596` | `runs\w5r8data_r141_m3_800\run.log`，116965 B，`BBA1493B65394AA0F9AC4320D36372D1DE4F8D8A24B2696E83FEADED476BB109` |
| `R105W5M3Probe` 1280×720-Wide（`-NoBuild -Wide`） | exit0；**75 pass / 0 fail**；778 行 | `runs\w5r8data_r141_m3_1280\run.log`，116613 B，`E131978E8D65A2B14F4FDA673D082C27E0CE2583C190648C46B47BF814A88A38` |
| `R93W5M2Probe` 5-2 800×600（locale-neutral runner 副本） | exit0；**136 pass / 0 fail**；3952 行 | `runs\w5r8data_r141_m2_800\run.log`，600761 B，`3B5D8CC6B9409D31A4F370394DCBAD130ECF090BDB819425062E979C3E1F1657` |
| `R93W5M2Probe` 5-2 1280×720-Wide | exit0；**136 pass / 0 fail**；3950 行 | `runs\w5r8data_r141_m2_1280\run.log`，600728 B，`B7C8B2292B51D768C0ED5285642121E74BF606C4D9F83EDF47F1262EE72C0FD7` |
| `R49W5M1Probe` 5-1 边界 800×600 | exit0；**144 pass / 0 fail**；`VALUES` 91/0；digest `9C054AD5209480E2` len1068；3077 行 | `runs\w5r8data_r141_m1_800\run.log`，429460 B，`FACBB01323194A7D55498B658AD9C2D9EFB13E19BFD2BDFFB73A9C870A37A7FA` |
| `R49W5M1Probe` 5-1 边界 1280×720-Wide | exit0；**144 pass / 0 fail**；`VALUES` 91/0；digest 同值；3077 行 | `runs\w5r8data_r141_m1_1280\run.log`，429800 B，`423D2E07B842D95362B3EA618A8AFB5E4F7AB8E7B82E1E949FBF0D0A295B77D6` |
| Core 全量 `dotnet test ... -c Debug --no-build --nologo` | exit0；**1981 passed / 0 failed / 0 skipped**；15 s | `work\w5-m3-review8-data-r141\core-full-tests.out`，334 B，`98A6DFA26E8FE3CAD4C867B9E6957C7E030EE6ADF61DB28D9BDBB11A79290D33` |
| 5-3 独立数据重算（同源 R6/R7 脚本原样 fresh 重跑，输入未变） | exit0；**good=20 bad=0** | `work\w5-m3-review8-data-r141\dataaudit.out`，1158 B，`D9ED53445A2773BF4D568DA005A48ED3E4D2E9FE19D5EBAC4BC5E5B6728BC15A` |
| 静态门禁 | CoordinateGate PASS（205 files）；LevelIdGate PASS（185 files） | `work\w5-m3-review8-data-r141\coordinategate.out` / `levelidgate.out` |
| 仓外 R8 新 Core scratch（§2.3、§3.1） | exit0；`HEADWALKSUM bugCases=13/14`、`RIVALFIXSUM ok=4/4` | `work\w5-m3-review8-data-r141\dataprobe8.out`，32318 B，`24E6EE5D31FD3A02DCCD8E864AEE2B8A82C8D834802EBD5664DFF7B1B0037597`；`dataprobe8\Program.cs` 8895 B `7FD3237CE16F305F5DE08E8748BA202D493C8D4349CD5998C05F891702239EED`；csproj 488 B `4B388C375D2B8254A324AC253A416D6BB0ED7A786AC54CC25F8C0FCD2C04D83E` |
| 原 R7 rival-headless scratch 原样重跑（现在链接同一 fresh Core） | exit0；`RIVALHEADSUM bugSeeds=0/2`；`GONESUM badSeeds=0/2` | `work\w5-m3-review8-data-r141\r7-dataprobe-rerun.out`，18616 B，`152BD54D918BB1635208E51A53D2E6EF04100E024EB1AB9DE357A38F0F1AD8CA` |

六份 Godot runner 均 `exit=0 timedOut=False`、全日志无 `^R105M3 FAIL`/`^R93M2 FAIL`/`^R49 FAIL` 行。运行命令（cwd `D:\all\项目\DSH工作区`）：

```powershell
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r8data_r141_m3_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r8data_r141_m3_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r8data_r141_m2_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r8data_r141_m2_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r8data_r141_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r8data_r141_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo
pwsh -NoProfile -File work\w5-m3-review7-data-r141\dataaudit.ps1
dotnet run --project work\w5-m3-review8-data-r141\dataprobe8\dataprobe8.csproj -c Debug --nologo
```

M1 双窗 `R49 DIGEST battle=9C054AD5209480E2 len=1068` 未变；`R49 VALUES ... pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`（两窗同值）。

## 2. 新 FAIL 详证 — W5-M3-R8-DATA-01：HeadDropped 的 Walking 僵尸仍会获取植物并进入 Attacking，随后停步冻结

### 2.1 原版：`!mHasHead` 在 `CheckIfPreyCaught` 入口 return；无头僵尸继续行走、不获取目标

- 源 `Lawn\Zombie.cpp:6824-6864` 的 `CheckIfPreyCaught()` 早退表包含 **`:6862 !mHasHead`** → `return`。它在 `:6866-6874` 的 `aTicksBetweenEats`（4/8）与 `if (mZombieAge % ... != 0) return;` **之前**，也在 `:6876-6881` 的 `FindZombieTarget()/EatZombie()`、`:6883-6891` 的 `FindPlantTarget(CHEW)/EatPlant()` 和 `:6898-6900` 的 `StopEating()` **之前**。因此：**无头僵尸无论仍在 `Walking` 还是已 `mIsEating`，都不再获取 rival/plant、不进入/重入吃相、不造成啃食伤害**。
- 源 `Zombie.cpp:3961-3995` 的 `ZombieNotWalking()` 只在 `mIsEating || IsImmobilizied()` 或特定 phase/height 时返回 true；**列表不含 `mHasHead`/`!mHasHead`**。`Zombie::Update` 的 `UpdatePlaying` 在 `:4649-4653` 依次调用 `UpdateActions()` → `UpdateZombiePosition()`（`:4264` 内调 `UpdateZombieWalking()`）→ `CheckIfPreyCaught()`；所以对 `Walking` 无头僵尸：本 tick 的 `_ground` 步态照常执行，只是随后的 `CheckIfPreyCaught()` 在 `:6862` return。
- 源 `Zombie.cpp:3514-3527` 的 `DropHead()` 只清 butter、置 `mHasHead=false`、隐藏头轨，**不把僵尸转成 Dying、不停止走路**。`UpdateDamageStates()` `:3921-3936` 只在 `mBoard->HasLevelAwardDropped()` 时才 `PlayDeathAnim`；5-3 首通在奖励还没掉时普通 Z_01 被 200 伤害打到 70 只是 `mHasHead=false` 仍活（其后续死亡由 `UpdatePlaying` `:4664-4690` 的 `!mHasHead` bleed roll 决定）。

### 2.2 项目 HEAD 942009e：Walking 目标获取无 HeadDropped 门；先进入 Attacking，再到下一 tick 才被早退拦住

- `src\Actors\WalkerComponent.cs:287-307`，`Phase==Attacking` 分支现在确实**先** `IsTangleKelpTarget` 再 `if (actor.HeadDropped) { AdvanceEatReanim(actor); return; }`（`:300-307`，R112 已把 rival 吃拍门放到其后）。但这段早退只有 **已经进入 Attacking 之后**才运行。
- Walking 分支 `WalkerComponent.cs:495-505`：
  - `hasRivalTarget = !actor.Falling && !actor.ChewBlocked && !actor.IsTangleKelpTarget && context.Host.TryGetZombieFoodTarget(actor, out _)` —— **无 `!actor.HeadDropped`**；
  - `canAcquirePlant = !actor.Falling && !actor.ChewBlocked && !hasRivalTarget && !actor.MindControlled && !actor.IsTangleKelpTarget` —— **也无 `!actor.HeadDropped`**；
  - 随后 `:552` `context.Host.TryGetPlantTarget(actor, out plant)`；`:566-574` 的已有梯分支有 `!actor.HeadDropped`，但只处理 ladder；`:578` `frameEvent = walk is null || actor.WalkFrame != frameBefore`，`:584` **`actor.Phase = ActorPhase.Attacking`**。
- 因而无头行走僵尸的每 tick 路径是：Walking 分支 `AdvanceGait`（仍移动）→ 目标在 CHEW 矩形 → 等下一个 walk frameEvent → `Phase=Attacking` → 下一 tick 起只走 `:303-307` `HeadDropped` 早退（只 `AdvanceEatReanim`）→ **`ActorPhase.Walking` 的移动永不恢复、`EatingActive` 一直 false、无咬伤害**。
- 对照：`Falling` 在 `:495/:502` 两处都被门掉（源 `:6861`），`MindControlled` 也门掉；R112 已把 `HeadDropped` 加到 Attacking 分支和 ladder 分支，但**Walking 目标获取未加**。该缺口在 R105 起就存在（不是 R112 引入），但 5-3 首通可达、当前 HEAD 仍存在，按 G2 状态机计产品级 FAIL。

### 2.3 仓外 fresh Core 动态复现（新 seed 8D…，不改主仓）

夹具 `work\w5-m3-review8-data-r141\dataprobe8\Program.cs`（只引用本 HEAD fresh build 的 `tests\...\bin\Debug\net10.0\PVZGodotZP.Core.dll`）：`Host8 : NullActorHost, IActorHost`（Roof，`HasLadderAt=false`；`TryGetPlantTarget` 用 `PlantStackRules.FindPlantTarget`）。`TestHeadlessWalking`：`P_04 WALL_NUT` 在 x=200 row0；`Z_01` 在 x0 row0（`GroanCounter=1_000_000` 去 ambient groan 噪声）；`host.Advance(); ActorSimulation.Step(z, host)` 循环，直到「Still Walking 且目标已在 CHEW 矩形」时，直接在行走中 `ActorSimulation.ApplyDamage(z, 200, DamageKind.Normal, host)`（**返回值 false 表示未致死，不是未命中**）；之后继续最多 90 tick（`variant=1` 远处 400 tick 断头，最多 600 tick）。全部 seed 为前轮未使用过的新值。

| seed / 变体 | 断头 tick / age；HP、HeadDropped | 断头后事件 | 结果 |
| --- | --- | --- | --- |
| `8D010001`, x0=330, 矩形内断头 | hitAge=645；270→70，head=True，alive=True | 646-649 Walking（x 230.931→230.289，每 tick `dr1`）；**650 起 Attacking，x 冻在 230.129，直到 735 观测结束**；EatingActive 始终 False；wallHP 4000→4000 | **bug=True** |
| `8D010002`, x0=330 | hitAge=815；70，head=True/alive | 下一 tick **816 起 Attacking**，x 冻在 230.657；EatingActive 始终 False；wallHP 4000 | **bug=True** |
| `8D010003`, x0=330 | hitAge=742；70，head=True/alive | 743-747 Walking；**748 起 Attacking**，x 冻在 230.044；wallHP 4000 | **bug=True** |
| `8D010004`, x0=330 | hitAge=571；70，head=True/alive | **572 起 Attacking**，x 冻在 230.738；wallHP 4000 | **bug=True** |
| `8D010005`, x0=330 | hitAge=553；70，head=True/alive | 554-558 Walking；**559 起 Attacking**，x 冻在 229.749；wallHP 4000 | **bug=True** |
| `8D020001`, x0=330，远处 age=400 断头 | hitAge=400, x=268.581，70 | 继续走到 **age620 首次 Attacking，x=230.549 停住**；之后到本次 297 tick 观测结束（bleed 死亡）前不再移动；EatingActive False；wallHP 4000 | **bug=True** |
| `8D020002`, x0=330，远处 age=400 断头 | x=279.594，70 | 未到植物前被 bleed 杀死（断头后 374 tick）；firstAttAge=-1 | 未触发（对照，bug=False） |
| `8D020003`, x0=330，远处 age=400 断头 | x=264.048，70 | **age583 首次 Attacking，x=230.541 停住**；wallHP 4000 | **bug=True** |
| `8D030001`, x0=331/335/340/345/350/360（同 seed 六起点） | 6/6 在 Walking 见目标时断头，hp70 | 6/6 在 4-8 tick 后 Attacking 并冻结；wallHP 4000 | **6/6 bug=True** |

汇总（`dataprobe8.out` 末行）：`HEADWALKSUM bugCases=13/14`；唯一 False 的 `8D020002` 是 bleed 先死（对照，不是没复现）。原文样例（`dataprobe8.out:4-5`）：

```text
HEADWALK seed=8D010001 variant=0 x0=330 hit=False head=True aliveAfterHit=True hp=70 hitAge=645 ageAtTargetSeen=645 wasInRect=True hitDraws=0 xAtHit=230.931 minXAfter=230.129 movedAfter=True stopTick=5 firstAttAge=650 firstEatAge=-1 wallHP=4000->4000 ticks=90 bug=True
   t1:age646:phWalking:eatFalse:headTrue:x230.770:wall4000:inRectTrue:dr1 | ... | t4:age649:phWalking:...x230.289... | t5:age650:phAttacking:eatFalse:headTrue:x230.129:wall4000:inRectTrue:dr1 | t6:age651:phAttacking:...x230.129... | ...
```

另一远处断头样例（`dataprobe8.out`）：`HEADWALK seed=8D020001 variant=1 ... hitAge=400 ... xAtHit=268.581 ... firstAttAge=620 firstEatAge=-1 wallHP=4000->4000 ticks=297 bug=True`。

### 2.4 5-3 首通可达性 / 影响

- **数据可达**：`src\Data\Levels\5-3.json:64` chooser pool 含 `KERNEL_PULT`（最多选 6 张里的常客），`:69` allowedZombies 含 `ZOMBIE`（Z_01）。`src\Data\GameData\actors.json:4693` Z_01 `health=270`；`:5004-5008` `damageStates.headNumerator=1/headDenominator=3` → `BodyHealth<90` 触发 `HeadDropped`（项目 `ActorInstance.cs:1122-1128`）。本 HEAD fresh `run.log:22` KERNEL 20 / BUTTER 40，两者都是普通伤害（`:253` 实测 KERNEL20、BUTTER40 命中）；10 发 KERNEL（10×20=200）或 5 发 BUTTER（5×40=200）把 270 打到 70 即达标且仍活（`ActorInstance.cs:1098-1137`）。5-3 有 KERNEL_PULT 与 WALL_NUT/TALL_NUT/PUMPKIN，所有 5-3 可达元素；无需催眠菇、无需 defer 的磁力交互。
- **实际影响**：本应继续行走（是否被 bleed 耗死是另一随机过程）的无头僵尸在接近同类植物时**永久停在原地**（X 冻结、Attacking 姿势/动画循环），不再移动、不再受伤于植物（本来也不咬）。这会改变其位置、后续 bleed 死点/掉钱/清除时机，以及对「是否到达房子/是否被小推车/后续弹道命中」的后续行为；同时 G2 的「无头」状态转换与源相反（源从不进吃相）。
- **为何 75/0、1981/0 漏**：fresh `run.log:587` 的官方 HeadDropped 场景是「**HeadDropped+Attacking**＋后到梯子」，`W5M3R112Tests.cs` 也只测 `Attacking` 内断头（pre-beat / rival）；官方 75 项没有任何「Walking 中被打掉头、继续走向植物仍 Walking」的断言，Core 1981 亦无。`W5M3R112Tests` 的 rival fix 测例同样从 `Attacking` 开始。全绿是真的，但覆盖不到 Walking 分支。

### 2.5 最小修法方向（不越权，只列给 lead）

- 在 `WalkerComponent.cs` Walking 分支的 `hasRivalTarget` 与 `canAcquirePlant` 两个谓词上都加 `!actor.HeadDropped`（或目标获取之前显式源 `!mHasHead` 早退），**必须在 `AdvanceGait` 之后**（保留本 tick 的 `_ground` 移动）；不要简单在 Tick 顶部 `HeadDropped return`（那会停止走路）。已有 ladder/vault 的 `!actor.HeadDropped` 门保留。
- 建议补 Core/真窗 pin：真实 Step：`Z_01` Walking 进入 `TryGetPlantTarget=true` 的窗口 → `ApplyDamage(200, Normal)` → 断言 `HeadDropped=true`、之后 8-30 tick 始终 `Phase=Walking`、`EatingActive=false`、`X` 按 `_ground` 步态继续、`TryGetPlantTarget` 不导致 Attacking、植物 Health 不变、每 tick 只 `Rand(5)` bleed 1 draw；对照 control（不断头）仍进入 Attacking。并检查 `Z_02`/其他 W5 允许的无头行走角色（本席只动态复现 Z_01）。

## 3. R112 目标修复 / 近期改动的独立复验（PASS 部分）

### 3.1 W5-M3-R7-DATA-01（rival 吃拍门早于 HeadDropped 早退）已修复

- 代码：`WalkerComponent.cs:300-307` 现在把 `if (actor.HeadDropped) { AdvanceEatReanim(actor); return; }` 放在 `TryGetZombieFoodTarget`（`:311`）之前、`IsTangleKelpTarget` 之后。
- 原 R7 scratch 原样重跑（引用同一 fresh Debug Core）：`RIVALHEAD seed=7A340001/7A340002 bug=False ... firstEatAge=-1 eatAtBeat=False ... lethalDraws=2 died=True`；`RIVALHEADSUM bugSeeds=0/2`；`GONE ... bugState=False ... drawsAfterRivalGone=1 expectedSourceDraws=1 speed=0.17->0.17 phase=Attacking`；`GONESUM badSeeds=0/2`（`r7-dataprobe-rerun.out`）。
- 新 seed 复核（本席 `dataprobe8` 的 `RivalFixCase`，seed **8D040001..4**，4/4）：`everEating=False`、`everLeftAttacking=False`、12 tick 中每 tick `maxDrawPerTick=1`（只有 bleed）、3 个吃拍无 Eat；再 `ApplyDamage(1000)` 后 `lethalDraws=2`；rival 移除后的下一 Step `goneDraws=1`、`speedSame=True`、`Phase=Attacking`、`HeadDropped=True`。原文：`RIVALFIXSUM ok=4/4`（`dataprobe8.out` 末尾）。

### 3.2 R112 其余官方观测（fresh 日志）

- `runs\w5r8data_r141_m3_800\run.log:489`：ordinary Z_01 走入已有梯只在吃拍（`ageAtClimb%4==0`），0 draw、不 Attacking/不进 eat，`mid-climb +4t` 的 X = slow −0.5 + 每 tick `_ground` gait 源 oracle（非旧 Ladder-only −2.0），`maxAlt=89.60005`、fall/climb 成功。
- `:575`：已吃 Z_01 后到梯：`triggerLocal=0.10864636 == triggerPerTick`、真实 Body blend `20→19`、`entryEatingActive=False`、hardCut=false；`:576`：4 tick 后 `local 0.10864636→0.54323184 == expectedLocal`、`cursor` 一致、blend 19→15、alt+3.2、X=230.14523→227.52359=源 oracle。
- `:592`：pre-beat `Attacking&&!EatingActive` 后到梯：`draws=0`、`local0=39.12981 → localAfter=39.267784` 保留并推进，`speed/anim` 不变，hardCut blend0，实际 Body clip=`anim_walk`、无 active blend。
- `:587`：HeadDropped+Attacking 后到梯仍 Attacking/EatingActive/HeadDropped、不爬、4 tick 每 tick 1 bleed draw。
- 本席的独立数据角度只对 §3.1 的 rival headless 修复做了新的动态验证；§3.2 其余为官方 fresh 日志观测（机制/表现像素归并行席）。

### 3.3 5-3 数据 / route / 预览 / Butter / Ladder（fresh 官方检查，未改断言）

- **独立 5-3 数据重算 20/20**（`dataaudit.out`）：schema3/index43/area5/sub3/`capabilities.levelScene=true`；terrain roof rows5 playable0..4；allowed `[ZOMBIE,CONEHEAD_ZOMBIE,LADDER_ZOMBIE]`；pool 5-1=33 / 5-2=34 / 5-3=35，`pool[0..33]==5-2.pool`、`pool[34]=KERNEL_PULT`、distinct 35、无 `COFFEE_BEAN`；chooser cap10 required6；reward `COFFEE_BEAN` next 5-4；20 波预算按源 `Board.cpp:677-755` 重算 0 mismatch；flag `[9,19]`；intro 8380/5kf/house `PLAYERS_ROOF`/street `[Z_01,Z_02,Z_22]` capacity10/chooseyourseeds/noDave；music `grazetheroof` loopOffset 3.999637188208617；background5 offsetX−220；seedBankSlots6；readySetPlant1830；mowerEntryTicks550。
- **5-3 数据/route/预览**（`w5r8data_r141_m3_800\run.log`，1280 同号同值）：`:16-20` 数据 v3 cap true pool35、allowed/20 waves/intro 10,19/final budgets、全 roof intro/music/background/slots/15 预置盆、`impl5=[5-1,5-2,5-3] impl54=False`；`:79-80,:94` 街景 `Z_01x6+Z_02x2+Z_22x1=9`、候选 62、无其它类型；`:173-180` 真 chooser pool35 含 KERNEL 不含 COFFEE、真 pointer 选 6 卡 bank6/6 无 warning；`:235-236` 真 Battle exact20 waves/15 预置盆 cols0..2 rows0..4/`grazetheroof`/6 卡（含 KERNEL cost100）。
- **Butter**（`:249-261`）：KERNEL/BUTTER 实发、旋转/scale/start/minZ 数据、命中20/40、ButterSplat、影响 cue 分流（KERNEL→kernel_splat only，BUTTER→butter 且无 generic）、ButteredCounter400 完整 400 tick 不动后恢复、DrawButter 世界坐标 oracle 全 PASS；`ApplyButter` 通用冻结/门矩阵见 `:25-28`。
- **Ladder**（`:475-592`）：GridItem layerZ9<zombieBody10；Z_22 搬运/PLACING 50t→放梯→爬梯→Falling；ordinary Z01 已有梯 0 draw/只吃拍；PoleVaulter 遇梯改爬；Digger 忽略；Z22 对非梯目标正常吃；WALL_NUT 死/多植物格清梯；盾阶段/破盾粒子/取消 carrying/放置目标消失 fallback；R109/R110/R111/R112 场景全 PASS。具体行：`:475,:478-480,:489,:500,:511,:521-522,:526,:535-536,:545,:552,:564,:574-576,:586-592`。
- **defer 边界**：磁力×Z22 继续 defer 到 M4 前（`WORLD5_SCOPE.md:317`），未改、未计 FAIL、未声称已修；5-3 首通白天 MagnetShroom 睡眠、pool 含 MAGNET_SHROOM 但 COFFEE_BEAN 仅 reward；finished replay（`WORLD5_SCOPE.md:316`）未作为依据。未重扫 4-1 前/W4 旧全量/5-4..5-10。

## 4. OBS / 限制 / 未跑项

- **OBS-R8-01（与本轮 FAIL 的边界）**：W5-M3-R8-DATA-01 在 R105 起的 Walking 分支就存在，不是 R112 引入的回归。本席把它作为**当前 HEAD 的 5-3 首通可达产品 FAIL** 计；R112 针对第七轮复审的修复本席未发现新回归。
- **OBS-R8-02**：本席只动态复现 Z_01 的 Walking 断头；`Z_02`（CONEHEAD）与 `Z_22` 是否同样受 Walking 分支影响未单独构造。源 `!mHasHead` 门对全部 Zombie 通用，建议修后一起验证。
- **未跑**：本席没跑 validate-data / golden / selftest / capability 全门禁（不把未跑写成 PASS）；未做完整 20 波自然通关/奖励存档；未听感、未截图像素/PNG 模板；R112 的视觉像素结果归并行 VISUAL 席。
- **夹具边界**：新 FAIL 是仓外 Core 动态 fixture（`ActorSimulation.Step` + `ApplyDamage(200,Normal)`），不是完整自然 5-3 录屏；`200` 伤害等于 5×BUTTER40 或 10×KERNEL20；可达性由 5-3 pool/allowed、Z_01 270/<90 阈值和数据重算确认。所有新 seed 均未在前轮使用。
- **未改 production/test/data、未 commit；仓内只新增本文件。**

## 5. 最终判定

**FAIL — W5-M3 第八轮数据 / 交互 / 预览席，审定代码 HEAD 942009e，首通范围。新 FAIL=1：W5-M3-R8-DATA-01（HeadDropped 的无头 Walking 僵尸缺 Walking 目标获取早退门；13/14 新 seed/起点复现进入 Attacking 后 X 冻结、无 EatingActive、无咬伤害；源 `Zombie.cpp:6862 !mHasHead` 早退且 `ZombieNotWalking` 不含 mHasHead，应持续行走）。其余本席复验全绿：R7-DATA-01 rival headless 已修（旧 scratch 0/2 bug、4/4 新 seed），R112 官方 75/0 双窗、M2 136/0 双窗、M1 144/0 双窗（digest 同值）、Core 1981/0、数据重算 20/20、gates PASS。请修 Walking 分支 HeadDropped 门并补动态 pin 后重跑独立复审。**
