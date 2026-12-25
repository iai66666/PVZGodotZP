# W5-M3 第九轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m3-review9-data`（只读数据 / 交互 / 预览席；未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review9`。
> 项目 `D:\all\项目\PVZGodotZP`；审定代码 HEAD=`758bcfd92fbb86bc7da94461ee75e41e524452ab`（`758bcfd`，R113 第八轮复审全修）。开工 `git status --porcelain` 为空；本席只读 production/test/data，未 commit；仓内只新增本文件。
> 范围：只验 **5-3 / 5-2 / 5-1 边界 / R113 近期改动**；**首通**范围。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8#11 明确 **deferred**；W5-M3 磁力×Z22 Ladder 按 §8#12 **deferred 到 M4 前**（不阻断 M3、不计 FAIL、不声称已修）。未重扫 4-1 之前或第四大关旧全量。
> 证据根=`D:\all\项目\DSH工作区`（下文未写全路径的相对此根）；本轮 scratch=`work\w5-m3-review9-data-r141`；原版对照根=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 已读：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §2/§8；`W5_M3_R105..R113.md`（R112/R113 全文，R105–R111 标题/结论）；`INDEPENDENT_W5_M3_REVIEW1..8_DATA_R141.md`（逐份结论 + OBS）；`W5_M2_REVIEW15..17` 三席标题/结论；源 `Lawn\Zombie.cpp` 的 Update/UpdatePlaying/UpdateZombieWalking/ZombieNotWalking/StopEating/CheckIfPreyCaught 关键段。

## 0. 结论（先给 lead）

**PASS（本席 W5-M3 第九轮数据 / 交互 / 预览，审定 HEAD 758bcfd，首通范围）— 未发现新的产品级 FAIL（新 FAIL=0）。**

- **fresh 官方六跑全绿**：`R105W5M3Probe` 800×600 / 1280×720-Wide 各 **79 pass / 0 fail**；`R93W5M2Probe` 双窗各 **136 / 0**；`R49W5M1Probe` 5-1 边界双窗各 **144 / 0**、`VALUES` 各 **91 / 0**、digest 同 `9C054AD5209480E2` len1068。六跑均 exit0、timedOut=False，无 `R105M3 FAIL`/`R93M2 FAIL`/`R49 FAIL` 行。
- **Core 全量 1984 passed / 0 failed / 0 skipped**（17 s）；5-3 独立数据重算 **20 / 0**；CoordinateGate PASS（205 files）、LevelIdGate PASS（185 files）。
- **R113 对 W5-M3-R8-DATA-01 的修复，本席用新 seed 的仓外 Core 动态 fixture 独立复验成立（probe9 42 pass / 0 fail）**：Z_01、Z_02、**以及上轮 OBS-R8-02 未单独构造的 Z_22**，在「已在 CHEW 范围且 Walking 时断头」和「远处断头后继续走到范围」两类场景都不再获取目标：始终 Walking、`EatingActive=false`、无 Attacking、wall HP 不变（无咬伤）、每 alive tick 仅 1 个 bleed draw、X 不增且持续下降，直到 bleed 死亡。对照同 seed 不伤害时正常进入 Attacking（9/9）。
- **R113 普通 / carrying StopEating→StartWalkAnim(20) 同 tick UpdateReanim 独立复验成立**：普通与 carrying 的 warm/chilled 双子对照中，断目标当 tick `local==perTick`、X 不变、`WalkDeltaX=0`、draws 2（普通）/1（carrying）、下一 tick 再 +perTick 并恢复 X 位移；chilled 的 rate 与 local 恰为 warm 的 0.5×（新角度，R113 Core 未 pin chilled）。
- **5-3 数据 / route / 预览 / Butter / Ladder 官方 fresh 证据未回归**（§5）；磁力×Z22 与 finished replay 继续 deferred，未作 PASS 依据。
- 仍存在的 pre-beat Attacking pose 近似、`IsEating` 谓词等为前轮已登记 OBS（§6），本轮不把它们重复计为新 FAIL。

## 1. 本轮 fresh 实跑（HEAD 758bcfd，本席实跑）

| 检查 | 结果 | 证据（相对 DSH工作区）及 SHA256 |
| --- | --- | --- |
| 新鲜 `dotnet build PVZGodotZP.sln -c Debug --nologo` | exit0；**0 errors / 255 warnings**（既有 nullable/unused 警告，不阻断）；12.92 s | `work\w5-m3-review9-data-r141\build.out`，110557 B，`CE79B7254CD01AC659F0C5C25D4230036B9FAA9DDD690660904F95125469FE3C` |
| `R105W5M3Probe` 800×600（locale en，--mute，真窗） | exit0；**79 pass / 0 fail**；796 行；118571 B；18.2 s | `runs\w5r9data_r141_m3_800\run.log`，`95CBFA360920C91D1098C758B707919CFD1BE62690030208A854692EA1A9B334` |
| `R105W5M3Probe` 1280×720-Wide（-NoBuild） | exit0；**79 pass / 0 fail**；796 行；118659 B；14.1 s | `runs\w5r9data_r141_m3_1280\run.log`，`CBBC5E034590832F174ABB7AFF46D8A0C282C2AE0B48751B3C8F856CB3AC2A54` |
| `R93W5M2Probe` 5-2 800×600（r13data locale-neutral runner） | exit0；**136 pass / 0 fail**；3947 行；599775 B；41.2 s | `runs\w5r9data_r141_m2_800\run.log`，`180CBA3D7F6978D9A99352BE0A38F8CBD9E4B9741DF5786C4AED48548D73C81F` |
| `R93W5M2Probe` 5-2 1280×720-Wide | exit0；**136 pass / 0 fail**；3953 行；600728 B；48.4 s | `runs\w5r9data_r141_m2_1280\run.log`，`C80E0511AF4DB5460FEC3429EF5F4B28F94CF7BF9BAFCAA952AD87DE15662F2B` |
| `R49W5M1Probe` 5-1 边界 800×600 | exit0；**144 pass / 0 fail**；`VALUES` 91/0；digest `9C054AD5209480E2` len1068；3083 行；429970 B；21.2 s | `runs\w5r9data_r141_m1_800\run.log`，`ACF762DFF859DA1A9B36E42BC8C71BA7E91A1240FFF64E1A9FF38DBB9597724C` |
| `R49W5M1Probe` 5-1 边界 1280×720-Wide | exit0；**144 pass / 0 fail**；`VALUES` 91/0；digest 同值；3080 行；429801 B；30.8 s | `runs\w5r9data_r141_m1_1280\run.log`，`D18C9108D286A5B2E0FD3D5C29D9907513D2A29F5D168A6E74DFA35E902751BF` |
| Core 全量 `dotnet test ... -c Debug --no-build --nologo` | exit0；**1984 passed / 0 failed / 0 skipped**；17 s | `work\w5-m3-review9-data-r141\core-full-tests.out`，334 B，`202FC28C083D06DC3B85613AC0F52189EFA8A9374F26CCD511DD58759EE9BC24` |
| 5-3 独立数据重算（上一轮同源 `dataaudit.ps1` 原样 fresh） | exit0；**good=20 bad=0** | `work\w5-m3-review9-data-r141\dataaudit.out`，1158 B，`D9ED53445A2773BF4D568DA005A48ED3E4D2E9FE19D5EBAC4BC5E5B6728BC15A` |
| 静态门禁 | CoordinateGate PASS（205 files）；LevelIdGate PASS（185 files） | `work\w5-m3-review9-data-r141\coordinategate.out`（`8DBEC905…`）/ `levelidgate.out`（`76579964…`） |
| **本轮新角度** 仓外独立 Core scratch `dataprobe9` | exit0；**42 pass / 0 fail**（15 headwalk + 9 control + 16 StopEating/next + 2 chilled twin） | `work\w5-m3-review9-data-r141\dataprobe9.out`，11713 B，`72C9379B9D78D49BDB99D4876C4104344315C99E47DF33947A632AA67BE63E5F`；`dataprobe9\Program.cs` 13185 B `368C511CC69D52AC39FD66DFC91F40458F793DA4E08BD780C00A22A668D55D19`；csproj 488 B `C423DB506350D47B70F0FF8D135EE503072B22A3050B2A5AA05DD0A90362446E` |

运行命令（cwd `D:\all\项目\DSH工作区`，驱动 `work\w5-m3-review9-data-r141\run-official.ps1`）：

```powershell
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r9data_r141_m3_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r9data_r141_m3_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r9data_r141_m2_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r9data_r141_m2_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r9data_r141_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r9data_r141_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo
pwsh -NoProfile -File work\w5-m3-review7-data-r141\dataaudit.ps1
dotnet run --project work\w5-m3-review9-data-r141\dataprobe9\dataprobe9.csproj -c Debug --no-build
```

M1 双窗 `R49 VALUES ... pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True` 同值；`R49 DIGEST battle=9C054AD5209480E2 len=1068` 双窗相同。`R105M3` 日志中 5 条 `R113` 行（含 carrying StopEating 修改后的 oracle）双窗除 tag 外逐字相同（`Compare-Object` diff=0）。

## 2. R8-DATA-01 修复复验（R113 Walking HeadDropped 门）— 成立

### 2.1 代码 / 原版对照

- `src\Actors\WalkerComponent.cs:511-519`：`hasRivalTarget` 与 `canAcquirePlant` 都新增 `!actor.HeadDropped`；`Attacking` 分支 `:314-318` 的 `HeadDropped → AdvanceEatReanim` 早退未变。Walking 中 `:568` 的 `hasPlantTarget` 因此为 false，`:569-572` 保持 `Phase=Walking` 直接 return，不消费 frameEvent→Attacking；`:582-589` 的已有梯分支也因 `hasPlantTarget=false` 不可达。
- 源 `Zombie.cpp:6824-6864` 的 `CheckIfPreyCaught()` 在 `:6862 !mHasHead` 直接 return（早于 `:6866` 吃拍门、`:6876-6881` rival 查找、`:6883-6891` plant 查找与 `:6898-6900` StopEating）；`ZombieNotWalking()` `:3961-3995` 不含 `mHasHead`，因此无头仍走 `_ground` 步态；`UpdatePlaying` `:4649-4653` 先 `UpdateActions/UpdateZombiePosition` 再 `CheckIfPreyCaught`。R113 的门位置与源一致：只取消目标获取，不停止 AdvanceGait。

### 2.2 官方 fresh 双窗（R113 新断言）

- 800 `run.log:600`（1280 同号同值）：`R105M3 PASS R113 HeadDropped walking Z_01 never acquires plant ... inRangeWalking=True walkTicksToRange=582 headDropped=True phase=Walking eatingActive=False sawAttacking=False bad=False x=230.85275->228.15004 wallHP=3996/3996 health=66`（另有 `:596` setup、`:603` ordinary StopEating setup、`:607` ordinary StopEating 结果）。

### 2.3 本席独立 Core 动态 fixture（probe9，新 seed 前缀 9E，未用过的全部 seed）

夹具：`work\w5-m3-review9-data-r141\dataprobe9\Program.cs`。只引用本轮 fresh build 的 `tests\PVZGodotZP.Core.Tests\bin\Debug\net10.0\PVZGodotZP.Core.dll`；`Host9 : NullActorHost, IActorHost`（Roof、`HasLadderAt=false`；`TryGetPlantTarget` = `PlantStackRules.FindPlantTarget(Chew)`）；`host.Advance(); ActorSimulation.Step(z,host)` 真实 tick。每例同时做**同 seed 不伤害对照**（必须进入 Attacking，证目标确实可获取）。

- **inrange（9 例）**：x=230.9 已在 WALL_NUT / SUNFLOWER 的 CHEW 范围，出生即 Walking；先断头再跑 30 tick。
- **far（6 例）**：远处 Walking 时断头，之后继续走到范围并直到 bleed 死亡（最多 700 tick）。
- Z_01、Z_02 走正常 `ApplyDamage(Normal)`：Z_01 200 → 270→70；Z_02 先 370 打掉头盔（370→0），再 200 → 270→70。**Z_22** 的 ladder shield 500 会先吸收，本席按源 `BypassShield` 420 直接打 body 500→80（<166=floor(500/3)）使其 `HeadDropped` 且仍 `LadderCarrying`；用非梯目标 P_02 SUNFLOWER（WALL_NUT 是 LadderTarget，Z_22 会先放梯而非吃，不能用来测 Walking 目标获取）。

| 类型 | seed / 模式 | 断头时 | 观测（全部 PASS） |
| --- | --- | --- | --- |
| Z_01 | 9E010001 / 9E010002 / 9E010003 inrange | age0，hp70 | 30/30 alive ticks：Walking、EatActive=false、sawAtt=0、sawEat=0、bite=0、wrongPhase=0、increasedX=0、wrongDraw=0、wrongHead=0（每 tick dr1）；x 230.9→225.7850 / 226.9715 / 225.1274，wall 4000→4000。同 seed 不伤害对照在 age8 / 10 / 7 进入 Attacking（Z_02 对照 8/10/10；Z_22 对照 3/3/3）。 |
| Z_01 far | 9E010004 / 9E010005 | age400，x=258.6831 / 273.8098，hp70 | alive 455 / 340 tick 全程 Walking；`reachedRangeWalking` 308 / 71（确实走进范围又走出/死在范围）；sawAtt=0、bite=0、dr1/tick；x 最低 178.5705 / 227.4587；wall 4000→4000；最终 bleed 死亡（tick456/341）。 |
| Z_02 | 9E020001 / 9E020002 / 9E020003 inrange | helmet 370→0，hp70 | 30/30 alive tick：Walking、head=true、sawAtt=0、bite=0、dr1/tick；x 230.9→225.7195 / 226.6856 / 226.6472；wall 4000→4000。同 seed 对照 Attacking。 |
| Z_02 far | 9E020004 / 9E020005 | age400，x=265.4140 / 264.1830，helmet 370→0，hp70 | alive 354 / 378 tick 全程 Walking；reachedRangeWalking 147 / 180；sawAtt=0、bite=0、dr1/tick；x 最低 210.4825 / 207.315；wall 4000→4000；bleed 死亡 tick355/379。 |
| Z_22 | 9E030001 / 9E030002 / 9E030003 inrange | BypassShield 420：hp500→80，仍 LadderCarrying | 30/30 alive tick：Walking、head=true、sawAtt=0、bite=0、dr1/tick；x 230.9→216.1087 / 216.0488 / 216.1737；wall 300→300。同 seed 对照 Attacking（age3）。 |
| Z_22 far | 9E030004 / 9E030005 | x0=262，age2 x≈261.0156 / 261.0179，hp80 | alive 105 / 176 tick 全程 Walking；reachedRangeWalking 57 / 128；sawAtt=0、bite=0、dr1/tick；x 最低 215.5922 / 190.5139；wall 300→300；bleed 死亡 tick106/177。 |

- **汇总（`dataprobe9.out:44`）**：`PROBE9-SUMMARY pass=42 fail=0`；15 个 headwalk 例**全部** `sawAtt=0 sawEat=0 biteTicks=0 wrongPhase=0 increasedX=0 wrongDraw=0 wrongHead=0`。9 个同 seed 不伤害对照全部 Attacking（`HEADWALK-CONTROL A..I`）。
- 这同时关闭 **OBS-R8-02** 的缺口：此前只动态验了 Z_01；本席对 Z_02 与 Z_22 均实测 `!actor.HeadDropped` 门生效（Z_22 是 carrying、BypassShield 断头）。
- 样例原文：`dataprobe9.out:2` `PASS HEADWALK A seed=9E010001 zid=Z_01 ... xHit=230.9000 ... head=True alive=True hp=70 | ticks=30 ... sawAtt=0 ... reachedRangeWalking=30 ... xHit=230.9000->lastAliveX=225.7850 drop=5.115`；`:20` `PASS HEADWALK JA ... mode=far hitAge=400 ... reachedRangeWalking=308 ... lastAliveX=178.5705 drop=80.113`；`:24` Z_22 far `reachedRangeWalking=57 ... drop=45.423`。

## 3. R113 普通 / carrying StopEating→StartWalkAnim(20) 同 tick UpdateReanim — 独立成立

### 3.1 原版时序

源 `Zombie::Update` `:4375 Animate()`→`:4400 UpdateReanim()` 与 `UpdatePlaying` 同 tick；`UpdatePlaying` `:4649-4653` 先 `UpdateActions`（内含 UpdateZombieWalking；该 tick `mIsEating` 仍 true，`ZombieNotWalking :3963` 直接 return → 不位移）→ `CheckIfPreyCaught` → `StopEating :6800-6814`：`mIsEating=false`、`StartWalkAnim(20)`（重置 walk 游标，blend20）→ `UpdateAnimSpeed`。所以断目标当 tick：**新 walk 时钟应按 UpdateReanim 前进一次（cursor=perTick）、X 不动；blend20 该 tick 进 1 → 19**；下一 tick 才恢复走路 X。R113 report 的改法与源一致。

### 3.2 官方 fresh 双窗（R113 行，800 行号；1280 同号同值）

- `:607` ordinary Z_01：`wasEating=True phase=Walking eatingActive=False hardCut=False local=0.120230705 perTick=0.120230705 cursor=0.120230705 rate=12.284441 blend=19 activeBlend=True clip=anim_walk2/anim_walk2 x=229.87703->229.87703 dx=0 draws=2`。
- `:564` carrying Z_22：`eatingClip=anim_laddereat goneTicks=1 phase=Walking carrying=True hardCut=False walkAnim=anim_ladderwalk actualClip=anim_ladderwalk activeBlend=True blendCounter=19 local=0.35147014 perTick=0.35147014`。
- 其余 R109/R112/R110/R111 场景仍在 `:575,:576,:587,:592` 双窗 PASS（本次未改断言）。

### 3.3 本席 probe9：warm/chilled 双子与 Z_02 / carrying（新角度）

- **普通 warm 4 例**：seed 9E040001/2/4 Z_01、9E040003 Z_02。断目标当 tick：`local==perTick` 分别 **0.148034 / 0.100187 / 0.141347（Z_01）/ 0.114469（Z_02）**，`x` 精确不变（`x=230.0864->230.0864` 等）、`dx=0`、draws **2/2**（PickRandomSpeed+Rand2）；下一 tick `local=local+perTick` 且 X 下降（`STOPEAT-NEXT` 4/4 PASS）。clip `anim_walk`/`anim_walk2` 按 seed 变。
- **carrying warm 2 例**：9E050001/9E050002，seed 的 Z_22 吃 P_02 SUNFLOWER：`local==perTick` **0.350393 / 0.343190**、x 不变（239.6500 / 240.4653）、dx0、draws **1/1**、`anim_ladderwalk`、LadderCarrying=true；下一 tick local 0.700786 / 0.686381，X 降为 239.1487 / 239.9744。
- **chilled 双子（新，R113 Core 没有）**：`ActorSimulation.ApplyChill(z,600,0.5f)` 后同 seed 杀目标。普通 9E040001：warm rate 15.12519 / local 0.148034；chilled rate **7.56259** / local **0.074017** = 恰 0.5×（`STOPEAT-CHILL-TWIN`）。carrying 9E050001：warm rate 35.80102 / local 0.350393；chilled rate **17.90051** / local **0.175196** = 恰 0.5×。draws 数、phase、anim 不变；下一 tick 各 +自身 perTick。`dataprobe9.out:28,30,39,41`。
- 这些例全部 `Phase=Walking`、`EatingActive=false`、`HeadDropped=false`、`WalkHardCutPending=false`、`ClearWalkBlendPending=false`（未误触 pre-beat hard-cut 路径）。

## 4. R113 OBS-R8-02 `ClearWalkBlendPending` — 数据/静态面一致（像素/真窗归并行席）

- `ActorInstance.cs:427` 新 bool；spawn 重置 `:704`；只在 `WalkerComponent.cs:372`（pre-beat 无食物 Walking 返回）与 `LadderComponent.cs:59`（pre-beat 梯到）置 true；真正 StartEating `WalkerComponent.cs:393` 与 spawn 清 false。`PlantZombieActors.cs:2405-2406` 仅把该 one-shot 传给 `SeekWalkFrame` 并在消费后清零；`ActorSprite.cs:843,853` 仅 `switched && clearWalkBlend` 调 `ClearBlend()`，`blendTicks>0` 仍走 `StartBlend`。即：只对假 pre-beat pose 回原 walk 清旧 blend，普通 blend0 不再清别的活跃 blend。
- 本席只读核对逻辑，不做像素/activeBlend 时序的独立断言；R113 真窗的 `:607`/`:564` 新 oracle 已 fresh PASS；像素层结论归 VISUAL/MECH 席。

## 5. 5-3 数据 / route / 预览 / Butter / Ladder 复验（数据口径，fresh）

- **独立数据重算 20/20**（`dataaudit.out`，原断言未改）：schema3/index43/area5/sub3/`capabilities.levelScene=true`；roof rows5 playable0..4；allowed `[ZOMBIE,CONEHEAD_ZOMBIE,LADDER_ZOMBIE]`；pool 5-1=33 / 5-2=34 / 5-3=35，`pool[0..33]==5-2.pool`、`pool[34]=KERNEL_PULT`、distinct 35、不含 `COFFEE_BEAN`；chooser cap10 required6；reward `COFFEE_BEAN`/next 5-4；20 波预算按 `Board.cpp:677-755` 重算 0 mismatch；flag `[9,19]`，intro LADDER 仅 wave10/19，wave19 missing CONE、spend3；intro 8380/5kf/house `PLAYERS_ROOF`/street `[Z_01,Z_02,Z_22]` capacity10/chooseyourseeds/noDave；music `grazetheroof` loopOffset 3.999637188208617；background5 offsetX−220；seedBankSlots6；readySetPlant1830；mowerEntry550。
- **R105 官方 fresh（`w5r9data_r141_m3_800\run.log`，800 行号；1280 同号同值）**：`:16-19` 5-3 data v3/pool35/allowed/20 waves/flag/intro/street/music/preplaced15pots；`:23` ButterSplat 源 30t 生命周期（afterSpawn effects=1 particles=7 render=7；afterAdvance 同）；`:240` KERNEL_PULT 真实种植于预置盆 `(0,4)` 且 P_35 alive；`:257` `ApplyButter` ButteredCounter=400；`:474` 梯目标仅 WALL_NUT/TALL_NUT/PUMPKIN；`:489` ordinary 走已有梯只在全局吃拍、0 draw、不 Attacking、爬梯每 tick gait X；`:564,:575,:576` carrying/普通吃后梯与同 tick clock；`:587` 无头 Attacking+后到梯不爬仅 bleed；`:592` pre-beat 梯到硬切无 blend20；`:600/:607` R113 两条。总 **79/0 双窗**。
- `R93W5M2Probe` 双窗 136/0、`R49W5M1Probe` 双窗 144/0，M1 VALUES/digest 未变（§1）——本轮只作 5-2/5-1 边界回归，不重开旧全量。

## 6. OBS / 限制 / 未跑项（不计新 FAIL）

- **OBS-9-01（既有，非新）**：pre-beat `Phase=Attacking && !EatingActive` 的假 pose 入点近似（R6-DATA `:122`、R7 OBS-R7-01 已登记）仍在：Walking 目标获取在 walk frameEvent 才进 Attacking，个别 seed 的首次 EatingActive 晚于源首拍；本席首版「走到 in-range 再断头」fixture 中有些 seed 在「进入范围的那一 Step」同时进 Attacking（随后无法取得 Walking+in-range 的命中前态，fixture 报 SETUPFAIL），与已知近似一致；**不算新 FAIL**。相关：已 Attacking 但 pre-beat 时断头的僵尸仍停在 Attacking 只 AdvanceEatReanim（R112 已接受、R8 报告未计；源此时应仍 Walking，属同一 pose 近似范围），建议后续若要完全对源一并重做 pose 入点。
- **OBS-9-02（既有 OBS-R7-02 未变）**：`ActorInstance.Snorkel.cs:52-53` 的 `IsEating` 仍由 `Phase==Attacking || Snorkel eat phase` 派生，被 SquashTargetRules/Melee 等使用；pre-beat Attacking 会被这些 helper 当成 mIsEating。R113 未改它，本轮不重复计 FAIL。
- **未跑 / 未证**：本席没重跑 validate-data / golden / selftest / capability / 完整 20 波自然通关 / 奖励存档 / 像素模板 / 音频听感；不把它们写成 PASS。R113 的视觉像素归并行 VISUAL/MECH 席。
- **夹具边界**：新证据是仓外 Core `ActorSimulation.Step` + `ApplyDamage`（Z_01/Z_02 Normal 200、Z_02 先 370 去头盔；Z_22 BypassShield 420）动态 fixture，不是自然 5-3 录屏；伤害量与源 `ApplyDamage` 管线合法，5-3 pool/allowed 可自然达（R8 §2.4 已述，本轮数据重算确认）。Z_22 用 P_02 SUNFLOWER 是非梯目标；未用完整 ladder-placing 场景测 Walking 门。未改 production/test/data、未 commit。
- **透明记录（探针自误，不计产品 FAIL）**：probe9 首版 9 个 FAIL 全是本席 fixture 自误——① 把「X 每 tick 必须严格下降」当 oracle，而源 `_ground` 有 0-delta 帧（改为 X 不增 + 总下降>0.2 且至少一帧移动）；② 对照 guard 只跑 700 tick，个别 seed 需要到 age964 才 Attacking（换成 in-range 同 seed 对照）；③ 首版等到 in-range 才断头的赛道，部分 seed 在该 Step 同拍已进 Attacking 导致 SETUPFAIL（改 in-range 出生与 far 两型）。只改仓外 scratch 断言/fixture，最终 `dataprobe9.out` 42/0；未改任何产品断言。

## 7. 最终判定

**PASS — W5-M3 第九轮数据 / 交互 / 预览席，审定代码 HEAD 758bcfd，首通范围。新 FAIL=0。** R113 对 R8-DATA-01 的 Walking `!HeadDropped` 门与普通/carrying `StopEating→StartWalkAnim(20)` 同 tick `UpdateReanim` 的修复，本席用 fresh 官方双窗 + 仓外独立 Core fixture（42/0，新 seed，含 Z_02/Z_22 与 chilled 双子）验证成立；5-3 数据 / route / 预览 / Butter / Ladder 与 5-2 / 5-1 边界回归未变。没有把磁力×Z22 Ladder（deferred 到 M4 前）或 finished-adventure replay（deferred）计作 PASS；未重扫 4-1 之前或第四大关旧全量。
