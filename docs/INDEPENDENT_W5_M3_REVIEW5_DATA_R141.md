# W5-M3 第五轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m3-review5-data`（只读数据 / 交互 / 预览席，未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review5`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`d73535863961c2765af1b307338477bbd6b33aa3`（`d735358`，R109）。开工 `git status --short` 为空；本席未改 production/test/data、未 commit；仓内只新增本文件。仓外 scratch 全在 `D:\all\项目\DSH工作区\work\w5-m3-review5-data-r141`。
> 范围：只验 **5-3 / 5-2 / 5-1 边界 / R109 近期改动**；**首通**范围；W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8#11 明确 **deferred**；磁力×Z22 Ladder 按 §8#12 的 lead 裁定 **deferred 到 W5-M4 前**，不当作本轮 FAIL、也不声称已修。未重扫 4-1 之前或第四大关旧全量。
> 证据根=`D:\all\项目\DSH工作区`（下文相对路径未写全路径均相对此根）；项目文件相对项目根；原版对照根=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。

## 0. 结论（先给 lead）

**FAIL（W5-M3 第五轮数据 / 交互 / 预览席，审定 HEAD d735358，首通范围）— 新发现 1 条产品级 FAIL（W5-M3-R5-DATA-01）；本席因此不能给 PASS。**

| 新 FAIL | 严重度 | 一句话 |
| --- | --- | --- |
| **W5-M3-R5-DATA-01** | 高（G2 / G5 / G7；5-3 首通可达） | **已经掉头（`HeadDropped=true`，`mHasHead=false`）但仍 `Attacking` 啃食的普通僵尸，在同格后到梯子出现时仍误走 `StopEating→StartWalkAnim(20)→BeginClimb`。** 源 `Zombie::CheckIfPreyCaught` 在 `!mHasHead` 直接 return（`Zombie.cpp:6862`），根本到不了 eat beat / `EatPlant` 的梯子分支；项目 R109 的 ladder 检查 `WalkerComponent.cs:313-320` 仍在 `:325 if (actor.HeadDropped)` 之前，`LadderClimbRules.TryStopForLadder`（`LadderComponent.cs:32-54`）无 `HeadDropped` 门。动态 3/3 新 seed 复现：误停止啃食、变速变走动画、消耗额外共享 RNG 并开始爬梯。 |

- **R109 的非无头路径修复是真的**：fresh 官方双窗 70/0，`:564` 实际 presentation `HasActiveBlend=true/MaxBlendCounter=20`（carrying StopEating），`:574` 普通 Z_01 吃中得到后到梯子时 `AgeTicks=908%4==0`、`speed 0.30850044→0.2502585`、`anim_walk`、真实 Body blend20。本席另用 **8 个新 seed** 做「每一 Step 前后 `Mt19937.StateHash` 差分」：非无头普通 warm 3/3、chilled 2/2、carrying 3/3 均恰在下一个全局 eat beat（4/8/4 周期）消耗 **2 / 2 / 1** 个 draw，速度/变体逐值与原始序列相符，`WalkHardCutPending=false`。见 §4。
- **其余 fresh 官方证据全绿**：R105 M3 双窗各 **70 pass / 0 fail**；R93 M2 双窗各 **136/0**；R49 5-1 双窗各 **144/0**、`VALUES` 91/0、battle digest 同 `9C054AD5209480E2`；fresh solution build 0 warnings / 0 errors；Core 全量 **1972 passed / 0 failed**；5-3 数据独立重算 **20/20**。见 §1、§5。
- **为什么官方 70/0、Core 1972/0 抓不到本条**：R109 探针的普通 “already eating，ladder appears later” 场景（`R105W5M3Probe.cs:453-474` 一带）只覆盖有头、仍活、被正确 StopEating 的 Z_01；没有先伤至 `HeadDropped=true` 再给梯。R109 Core 两测直接构造 `Phase=Attacking` 且不涉及 HeadDropped，也不经过项目 Walker 的 eat-beat 门到 `HeadDropped` 的顺序。全绿数据是真的，不是伪 PASS，但覆盖缺这条可达路径。

## 1. 本轮 fresh 实跑（HEAD d735358，本席实跑）

| 检查 | 结果 | 证据（相对 DSH工作区）及 SHA256 |
| --- | --- | --- |
| 官方 runner 内 Debug solution build | exit0；**0 warnings / 0 errors**；5.31 s；84 B | `runs\w5r5data_m3_800\build.log`，`64ADBB621805C78ACFFE575BCED9ED3F8BC88BB736422C1082F6D685C7C41567` |
| `R105W5M3Probe` 800×600（locale en，`--mute`） | exit0；**70 pass / 0 fail**；768 行；`SUMMARY` `:580` | `runs\w5r5data_m3_800\run.log`，113214 B，`EC4CDAFAE07008AF4FC25DCC8B2BA127B4924EB3F25C5834101F86102C8E029D` |
| `R105W5M3Probe` 1280×720-Wide（`-NoBuild -Wide`） | exit0；**70 pass / 0 fail**；765 行；`WIDESCREEN root=(133,0) size=(800,600) visible=(1066,600)`；`SUMMARY` `:580` | `runs\w5r5data_m3_1280\run.log`，112955 B，`582CAC72743A9360D7831C098C03EA3C58230874330DFDB4EF65339A8777E683` |
| `R93W5M2Probe` 5-2 800×600（locale-neutral 副本，仅删 `--locale/--lang`） | exit0；**136 pass / 0 fail**；3947 行；`SUMMARY` `:3160` | `runs\w5r5data_m2_800\run.log`，`3E6D03854F374EAF99C4BE4AE3A3247D136A205E5FCBC7D8DD6540553A96070C` |
| `R93W5M2Probe` 5-2 1280×720-Wide（同上） | exit0；**136 pass / 0 fail**；3953 行；`SUMMARY` `:3168` | `runs\w5r5data_m2_1280\run.log`，`0C7A12BECB67B954C4FB54D64DA1B9E65389B1ED8B901B281CA42604B58B3B96` |
| `R49W5M1Probe` 5-1 边界 800×600 | exit0；**144 pass / 0 fail**；`VALUES` 91/0；3083 行；`VALUES:536 SUMMARY:2414` | `runs\w5r5data_m1_800\run.log`，`8A4FD534A3757C4CE6D13A42B505A450B2E1B4F11D76DA511C22156D04DAEE8E` |
| `R49W5M1Probe` 5-1 边界 1280×720-Wide | exit0；**144 pass / 0 fail**；`VALUES` 91/0；3080 行；`VALUES:536 SUMMARY:2414` | `runs\w5r5data_m1_1280\run.log`，`138C211E79FDFC13F1F8F14B938F99691EB41F925A181BDAB218A1ED8C089D64` |
| Core 全量 `dotnet test ... -c Debug --no-build --nologo` | exit0；**1972 passed / 0 failed / 0 skipped**；15 s | `work\w5-m3-review5-data-r141\core-full-tests.out`，334 B，`CE37BB337164DE59CD497B32B769B4D50030A88568BA362EFFB14B98F5ABB1BC` |
| 5-3 独立数据重算 | exit0；**good=20 bad=0** | `work\w5-m3-review5-data-r141\dataaudit.out`，1158 B，`D9ED53445A2773BF4D568DA005A48ED3E4D2E9FE19D5EBAC4BC5E5B6728BC15A` |
| 仓外 R109/HeadDropped scratch | run exit0；12 行：8 个非无头修复对照 `ok=True`；3 个 HeadDropped 复现误爬 + 1 行表头 | `work\w5-m3-review5-data-r141\eatinterrupt\eatinterrupt.out`，3430 B，`E5A2DE6F4E2A8012C5FDB5874ACCC9315E42CA0A9542FB938A1F64683015479E`；源码 `...\Program.cs`，9482 B，`91A35DF3E71FB2BD746DBB4D9EF7C8FEA89FFB8194FB8C5D1447AA8BC31F8726` |

六跑都是本席 fresh 进程，`exit=0 timedOut=False`；逐份日志 `SUMMARY ... fail=0`，R105/R93 无 `FAIL` 检查行（R49 文本里的 `fail=0` / 历史描述不算 FAIL）。运行命令（cwd `D:\all\项目\DSH工作区`）：

```powershell
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r5data_m3_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r5data_m3_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r5data_m2_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r5data_m2_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r5data_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r5data_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo
```

## 2. 新 FAIL 详证 — W5-M3-R5-DATA-01：无头啃食者仍被后到梯子打断并爬梯

### 2.1 原版（源 `Lawn/Zombie.cpp`）

- `Zombie::Update` `:4649-4653` 在 awake 且 alive 时顺序调用 `UpdateActions(); UpdateZombiePosition(); CheckIfPreyCaught();`，无头仍可在这一阶段。
- `CheckIfPreyCaught` `:6824-6864` 的先决门包含 `:6862 !mHasHead` → `return`；它位于 `:6866-6874` 的 `mZombieAge % aTicksBetweenEats` 判定**之前**，更在 `:6885 FindPlantTarget(CHEW)` → `:6888 EatPlant(aPlant)` 之前。
- 因而已 `DropHead`（`Zombie.cpp:3514-3527` 只置 `mHasHead=false`，不把仍活僵尸立刻转成非 Attacking）的啃食者，**整个无头存活期间完全不会进 `EatPlant`**：不会因格内后续出现梯子而 `StopEating()`（`:7044-7055`）或置 `HEIGHT_UP_LADDER`，而是继续原有 `anim_eat` 姿态；其最终死亡由 `:4664-4690` 的 `!mHasHead` bleed roll 决定。
- 这也与源 `StopEating` `:6800-6822 → StartWalkAnim(20)` 的语义一致：该调用根本不应在这条无头路径被触发。

### 2.2 项目 HEAD d735358（R109 后）

- `src\Actors\WalkerComponent.cs:259-320` 的 `Phase==Attacking` 分支中：`:316-318` 算 `eatPeriod/eatAge/onEatBeat`；`:319-320` 在 `onEatBeat` 调 `LadderClimbRules.TryStopForLadder(actor, food, context.Host)` 并 `return`（因为 `TryStopForLadder` 命中即 true）。
- **`if (actor.HeadDropped) { AdvanceEatReanim(actor); return; }` 在 `:322-329`，位于上述梯子检查之后**；`:351-358` 的 `food.CanBeEaten/charm/awake` 等门也都更后面。R109 只加了 `onEatBeat` 门，没有把源 `!mHasHead` 的提前 return 放在它前面。
- `src\Actors\LadderComponent.cs:32-54 TryStopForLadder` 仅排除 `!IsZombie` 与 Digger，查 `HasLadderAt` 后即 `wasEating=true → StartWalkAnim(actor, host, blendTicks:20)`（`:43`），再 `Phase=Walking`/`BeginClimb`。**没有 `HeadDropped`/`mHasHead` 门**。普通分支会 `PickRandomSpeed(.23..37)` + `Rand(2)`（`WalkerComponent.cs:870-907,910-975`），恰好是原版不该发生的 2 次共享 draw，并改变速度/animation。
- 这条不是 R109 才引入的回归（R105 起梯子检查就在 HeadDropped 之前且每 tick 做），但 R109 的 `onEatBeat` 修改使其仍存在且更明确地与源 `CheckIfPreyCaught` 的门序不一致；此前 1–4 轮报告未列。属于本轮 fresh 数据 / 交互席新发现，须在 R109 基础上补修后再复审。

### 2.3 动态复现（仓外 fresh scratch，直接引用本 HEAD 构建的 Core.dll）

夹具：`LadderHost : NullActorHost, IActorHost` 显式重实现 `HasLadderAt`（可切换）与真实 `TryGetPlantTarget`（`PlantStackRules.FindPlantTarget(...Chew, Plants, this)`）；`Terrain=Roof`；先 `ActorSimulation.Spawn` 种 `P_04` WALL_NUT @x=200,row0 并加 `host.Plants`，再 `Spawn` Z_01 @x=330,row0 并加 `host.Zombies`。逐 tick `host.Advance(); ActorSimulation.Step(z,host)` 直到 `Phase=Attacking`；随后 `ActorSimulation.ApplyDamage(z,200,DamageKind.Normal,host)`（真实普通伤害，270→70，`<1/3` 触发 `HeadDropped=true`，但仍 `Attacking`/alive），再打开 host `LadderExists=true`（col=2,row0，等价同格放下梯后 `HasLadderAt` 变真），继续最多 24 个真实 Step。

| seed | attackAt | 伤后 Health/Body | 伤后 HeadDropped / Phase | AgeTicks before→at climb | 触发步 | 触发步宿主 RNG draws | 项目实测结果 |
| --- | ---: | ---: | --- | --- | ---: | ---: | --- |
| `5A540001` | 826 | 70 / 70 | true / Attacking | 827→828 (`%4==0`) | +1 | **3** | `Phase=Walking, LadderClimbActive=true, UseCol=2, health70 alive, anim walk→walk2, hardCut=false` |
| `5A540002` | 790 | 70 / 70 | true / Attacking | 791→792 (`%4==0`) | +1 | **3** | 同上，触发后 health69 alive（同 tick/随后 bleed） |
| `5A540003` | 783 | 70 / 70 | true / Attacking | 784→788 (`%4==0`) | +4 | **3** | 同上，触发后 health70 alive |

原文输出节选（`...\eatinterrupt.out`，由 `dotnet run -c Release` fresh 生成）：

```text
[HEADLESS 5A540001] attackAt=826 ApplyDamageReturn=False BodyHealth=70 HeadDropped0=True phase0=Attacking health0=70 age0=827 ageAtClimb=828 stopTick=1 stopStepDraws=3 finalHead=True finalPhase=Walking climb=True useCol=2 health=70 body=70 alive=True anim0=anim_walk->anim_walk2 hardCut=False sourceExpects=no_StopEating_no_climb_because_CheckIfPreyCaught:!mHasHead_returns
[HEADLESS 5A540002] ... age0=791 ageAtClimb=792 stopTick=1 stopStepDraws=3 ... health=69 ... climb=True useCol=2 alive=True anim0=anim_walk->anim_walk2 ...
[HEADLESS 5A540003] ... age0=784 ageAtClimb=788 stopTick=4 stopStepDraws=3 ... health=70 ... climb=True useCol=2 alive=True anim0=anim_walk->anim_walk2 ...
```

（`ApplyDamageReturn=False` 是 `ActorSimulation.ApplyDamage` 的返回布尔语义，不是“伤害未施”；同一行紧邻的 `BodyHealth=70/HeadDropped0=True/Health70` 才是本夹具采用的事后状态。）每个触发步 `stopStepDraws=3` = 项目误入 `StartWalkAnim` 的 2 个共享抽（普通速度 + `Rand(2)`，已被 §4 的非无头同路径逐值证明）+ 该无头 tick 末尾原有 bleed `Rand(5)` 的 1 个抽；原版同 tick 只该有 bleed 的 1 抽，且应继续 Attacking，不应到 3。

### 2.4 5-3 首通可达性 / 影响 / 修法

- **可达**：5-3 的 `allowedZombies` 是 `ZOMBIE, CONEHEAD_ZOMBIE, LADDER_ZOMBIE`；5-3 卡池含新 `KERNEL_PULT`（35 张，见 §5），KERNEL 普通弹 20 / BUTTER 40 都是普通伤害，能打掉 Z_01/Z_02 的 body。对 Z_01 `BodyHealth=270`，例如 5 次 BUTTER 命中合计 200 → 70，或 10 次 KERNEL 20 = 200 → 70：刚好 `HeadDropped=true` 而远未死；`DropHead` 不清 Attacking（只清 butter/设 `HeadDropped`），5-3 又有 Z_22 可将梯放到 Z_01 正在啃的 WALL_NUT / TALL_NUT / PUMPKIN 同格（正式探针 `:480` 已实跑放梯 50t→AddALadder）。在这些 270→70 的合法伤害组合后，存活无头啃食者会在下一 eat beat 被后到梯子误打断并进入爬梯；不是纯篡改状态或仅理论分支。
- **影响**：错误地早停啃食、错误进入爬梯（body 高度/落点与画面改变），并多消耗 2 个共享 MT19937 draw，使后面所有 RNG 序列与同 seed 原版错位；G2（状态/动画转换）、G5（新 Z22×伤害/梯子交互）、G7（RNG/流程）均不允许。严重度按高记。
- **最小修法方向**：把 R109 的梯子 eat-beat 检查移到 `if (actor.HeadDropped)` 分支之后（仍在 `food.CanBeEaten/charm/awake` 之前，保持原 `EatPlant` ladder 早于这些门），或在 `TryStopForLadder` 入口先 `if (actor.HeadDropped) return false;`；并补一条「真实 Step 把 Z_01 伤至 HeadDropped 且仍 Attacking → 同格 HasLadderAt → 再 Step 多 tick：应留 Attacking、不 climb、无额外 speed/Rand2 draw；下一 bleed death 正常」的 Core 动态 pin（最好含 R105 真窗有头对照保持绿）。

## 3. R109 声称修复的实际复核（非无头路径 PASS）

| 项 | 本席核对 |
| --- | --- |
| normal Z_01 已吃中后到梯 | fresh 双窗 `:570` setup、`:574` PASS：`noLadderYet=True ladderSeen=True interruptTicks=273 triggerAge=908( %4=0 ) eatClip=anim_eat phase=Walking climb=True useCol=2 speed=0.30850044→0.2502585 walkAnim=anim_walk actualClip=anim_walk hardCut=False activeBlend=True blendCounter=20`（800 与 1280 同值）。本席新 seed 3/3 逐 tick 证明：在 `AgeTicks%4!=0` 的步 draw=0/未转换，到首个 `%4==0` 才转换，恰 2 draw、速度/变体与原始序列一致。**成立（有头）**。 |
| chilled normal eat beat | 本席新 seed 2/2：`ChilledTicks=500`，age 750→752 /759→760（皆 `%8==0`）才转，2 draw，speed `0.2581452→0.2639452` / `0.255013→0.3671757` 与独立原始序列公式相等，`hardCut=False`。R109 `EatIntervalTicks(actor)` 使用实时 chill，符合源 `:6866-6874` 的 8t 全局 beat。**成立**。 |
| carrying Z22 already eating | 本席新 seed 3/3：age221→224/223→224/222→224，首个 `%4==0` 才转；恰 1 draw（.79..81），`anim_ladderwalk`，无 Rand2，`hardCut=False`；fresh `:558/:564`：吃 `anim_laddereat`→`goneTicks=1`→`WalkHardCutPending=false`, `Body.HasActiveBlend=true, MaxBlendCounter=20`, `actualClip=anim_ladderwalk`。**成立**。 |
| 默认 StartWalkAnim(0) 保留硬切；StopEating(20) 清硬切 | 静态 + R109 Core 2 项 fresh（在全量 1972/0 内）+ 官方 `:564,:574` 实际 Body blend 状态。`Walker.StartWalkAnim(...,int blendTicks=0)` 仅 >0 清 hardcut，carrying 分支 `=blendTicks<=0`；默认调用者仍传 0。**成立**。 |
| `LadderComponent.Tick` PLACING 前 StopEating 传 blend20 | `LadderComponent.cs:186-193` 已改传 20；但 `:200` 的 placing 硬切/timed seek 仍由 presentation `:2276-2283` 用 `anim_placeladder blend10/24fps` 接管，未观察到由此产生的行为错误。只作静态/数据侧说明，不代替 VISUAL 像素结论。 |

## 4. 新方法 — 新 seed 的逐 Step RNG 状态差分（仓外 scratch）

位置：`work\w5-m3-review5-data-r141\eatinterrupt\{Program.cs,eatinterrupt.csproj}`（直接 `<Reference>` 主仓 fresh `tests\...\bin\Debug\net10.0\PVZGodotZP.Core.dll`；不引/改源）。所用 seed 均为此前 review 未用过的 `0x5A510001..3`（普通 warm）、`0x5A520001..2`（chilled）、`0x5A530001..3`（Z22 carrying）、`0x5A540001..3`（HeadDropped）。

对每个未伤头对照：完全走 `ActorSimulation.Step`，在 ladder turn-on 后每一步用 `Mt19937.StateHash()` 对应到原始 32-bit draw 序号（`MatchDraws`），统计该 step 的 draws；并在转换前用 `new Mt19937(seed)` 重放到 `drawsBefore`，独立重复 `NextFloatRange(.37-.23)` / 对 carry `.81-.79` 与 `NextBelow(2)`，比较项目 `Speed`、`WalkAnimation`。实测：

| 场景 | seeds / 实测 | 判定 |
| --- | --- | --- |
| warm normal Z01 有头 | 3 seeds：`attackAt 691/820/660`, `ageStart 692/821/661` → 停在 `696/824/664`（步数 4/3/3，全部 `%4==0`）；每例在停前 0 draw、停步仅 2 draw；speed `0.27975085→0.275035` / `0.23570268→0.3628528` / `0.2965523→0.33348468` 等于 exp；variant=0/1/0 → anim `anim_walk2/anim_walk/anim_walk2` 等于 exp；`climb=True,useCol=2,hardCut=False,eatT=0,eatLast=-1,rngEqAfter2=True` | **3/3 PASS** |
| chilled normal Z01 有头 | 2 seeds：ageStart `750/759` → 停 `752/760`（step 2/1，全部 `%8==0`），仅 2 draw；speed 分别等于 `.2639452/.3671757`，variant=1 → anim_walk；flag/useCol 同绿 | **2/2 PASS** |
| carrying Z22 已吃非梯 SUNFLOWER | 3 seeds：attackAt `220/222/221`，ageStart `221/223/222` → 停 `224/224/224`（step3/1/2，%4==0），仅 **1 draw**（.79..81），speed 等于 exp `.8004521/.8024523/.80073065`，`anim=anim_ladderwalk`、`LadderCarrying=True`、无 Rand2、`hardCut=False` | **3/3 PASS** |
| HeadDropped 仍 Attacking | 见 §2：3/3 被错误 StopEating + climb，停步含 2 个误加 draw；原版应无此转换 | **3/3 产品 FAIL 复现** |

这比 R109 官方断言的新增点：官方只检查有头场景最终 `Age%4==0`（单一真窗 fate）且 `Speed!=before` 等**最终值**；本席把 “哪一步才该动 / 用多少 raw draw / 速度变体是否来自同一原始序列” 做成逐步 pin，并把 chill 8t 与 HeadDropped 门纳进同一台架。

## 5. 5-3 数据 / route / 预览 / Butter / Ladder 复验（数据口径）

- **5-3 结构/卡池**（独立 `dataaudit.ps1` 复跑 20/20；官方 fresh `:16-20` 同）：schema3/index43/area5/sub3/`capabilities.levelScene=true`；roof rows5 playable0..4；allowed `[ZOMBIE,CONEHEAD_ZOMBIE,LADDER_ZOMBIE]`；pool 5-1=33 /5-2=34 /5-3=35，`pool[0..33]==5-2.pool`，`pool[34]=KERNEL_PULT`，无 `COFFEE_BEAN`；chooser cap10 required6；reward `[COFFEE_BEAN]`、next5-4；5-1 含 CABBAGE_PULT 不含 FLOWER_POT、5-2 末项 FLOWER_POT。
- **5-3 波次**：points count20/budgets20，firstCountdown(replay)=1800，pointMultiplier1，zombiePool=allowedZombies，flagWaves `[9,19]`，flagWaveEvery0；逐波按源 `Board.cpp:677-755` 重算 20/20 零 mismatch：base=floor(w/3)+1；旗波 plain=min(base,8)、afterFlag=C++截断 int(base*2.5)-plain-1；intro `LADDER_ZOMBIE` 仅 w10/w19；w19 missing `CONEHEAD_ZOMBIE` 后预算 3、spend3。
- **5-3 intro/呈现**：intro duration8380/5 keyframes/house PLAYERS_ROOF；street types `[Z_01,Z_02,Z_22]` capacity10；intro music `chooseyourseeds`、无 dave；正片 `grazetheroof` loopOffset3.999637188208617；background5.jpg offsetX-220 offsetY0；presentation seedBankSlots6；readySetPlant enabled1830；lawn mowerEntryTicks550；15 个 roof 预置盆 cols0..2×rows0..4（fresh `:19,:235-236`）。
- **route**：fresh `:20` `only 5-1+5-2+5-3 routed among5x; 5-4..5-9 still not; 5-10 cap false; 5-1/5-2 caps unchanged | impl5=[5-1,5-2,5-3] impl54=False`；没有越过 M3 路由开 5-4。
- **真实预览**：fresh `:94` street 9 actors = `Z_01×6 + Z_02×2 + Z_22×1`、capacity10、仅真实 wave candidate types（无 Z_05/Z_03/Z_21）；`:95` off-board 预览 Z22 speed `.36497122 ∈ .23..37`、单 generic 抽（不进入 on-board carrying reroll）；`:78-84` preview actor handles/positions、music chooseyourseeds、idle 混合。fresh `:173,:180` 真 chooser 到达，pool35 含 KERNEL 不含 COFFEE，真实 pointer 选6张（含 Kernel+三种 ladder 目标+sun+pot）入 bank 6/6 无 warning。此为数据/预览证据；像素截图的视觉结论归 VISUAL 席。
- **Butter**：fresh `:25-28` 是既有门矩阵；`:249-254` KERNEL 实发20 / BUTTER 实发40、release/lob 实际命中、KERNEL 命中只 `[kernel_splat]`、BUTTER 只 `[butter]`（无 generic hit）、ButterSplat 真命中原图/粒子出现；`:255-256` ground 只对应 cue、helmet 矩阵；`:257` BUTTER 实际 applied=400；`:258` overlay 世界 oracle；`:261` 400t immobilization 结束恢复且 overlay 隐藏。仅数据/路由口径复核，未听感、未 PNG 模板。
- **Ladder**：fresh `:474-483` 三种 ladder target + 非目标；`:475` layerZ9<zombieBody10；`:477-480` Z22 on-board spawn carry、走、PLACING 50t→AddALadder cell(2,0)、shield0/type0、`ladder_zombie` cue 一次、真实爬梯；`:489` 普通 Z01 遇已放梯爬不啃；`:499` PoleVaulter 遇梯改爬；`:511` Digger 忽略；`:519-520` Z22 对非梯 SUNFLOWER 只吃、不搭、破盾吃中 cursor/RNG 正确；`:533-536` shield damage1/2、破盾固定粒子位置、清 carrying/无 air ladder；`:545-546` 多植物格内 WALL_NUT 死即清梯（POT/PUMPKIN仍活）；`:552` 放置中目标消失 fallback 与 speed；`:558-574` R109 两个 StopEating 场景。唯一新缺口为 §2 的无头门。
- **defer 边界**：磁力×Z22（LADDER 护盾吸走后的 carry/override/speed/walk、及已放梯 `MagnetLadders` host 交互）继续按 `WORLD5_SCOPE.md:317` 债务 `w5-m4-magnet-ladder-debt` 到 W5-M4 前；5-3 首通白天 MagnetShroom 睡眠且无 COFFEE_BEAN 入池，不计本轮 FAIL；本席未声称已修。finished replay（§8#11）不作依据。

## 6. 限制 / OBS / 未跑项

- 本席仅 fresh 跑了六份 Godot 官方探针（`--mute`）、Core 全量、独立 5-3 数据重算、及仓外 Core scratch；**没有**跑 validate-data / golden / selftest / capability / CoordinateGate / LevelIdGate（不把未跑写成 PASS）；未做听感、PNG 像素匹配（归并行 MECH/VISUAL 席）；未自然打通 20 波或奖励存档流程。
- 新 FAIL 的动态复现是机制级 `HeadDropped` 注入 + host `HasLadderAt` 切换，等价于正式探针已证实的 A 路径（Z22→PLACING 50t→AddALadder），不是完整自然 5-3 通关录屏；可达性依据为 5-3 allowed/pool、KERNEL/BUTTER 20/40 普通伤害可使 270→70 而不死、同格 Z22 正式探针放梯 3/3真实。*原版* 期望来自 `CheckIfPreyCaught` 的 `!mHasHead` 早退，不是本席自设 oracle。
- OBS：R109 的 `LadderComponent.Tick` PLACING 入口虽传 blend20，但随后 `:200` 置 `WalkHardCutPending=true`；该值在 LadderPlacing 的 presentation 分支（`PlantZombieActors.cs:2276-2283`）不消费，实际 `anim_placeladder` 用 timed seek/blend10（对应源 `:4085`），且成功后 `StartWalkAnim(0)` 应硬切。未发现由本 R109 行改动引出的可见新行为差异，记静态观察，不另计 FAIL。
- 本席未重扫 4-1 前 / W4 / 5-4..5-10 / finished replay；不评价并行机制/视觉席是否另有发现。

## 7. 最终判定

**FAIL — W5-M3 第五轮数据 / 交互 / 预览席，审定 HEAD d735358，首通范围。新 FAIL=1：W5-M3-R5-DATA-01（无头仍 Attacking 的啃食者被后到梯子误 StopEating→StartWalkAnim→爬梯，5-3 首通可达；R109 非无头 RNG/blend 修复全部成立，官方六跑/Core/数据重算全绿但无此覆盖）。** 请打回修复（把 `!mHasHead/HeadDropped` 早退置于 eat-beat 梯子检查之前）并补动态 pin 后重跑独立复审。本席未改 production/test/data、未 commit，仓内只新增本报告。
