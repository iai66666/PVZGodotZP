# W5-M3 第十四轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m3-review14-data`（只读数据 / 交互 / 预览席；未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review14`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`0de7828c8be1bb325f93d588bbb114f67af2d4c8`（`0de7828`，R118 第十三轮唯一 FAIL 全修）。开工 `git status --porcelain` 为空；本席未改 production/test/data、未 commit，仓内只新增本文件。
> 范围：只验 **5-3 / 5-2 / 5-1 边界 / R118 近期改动**；**首通**范围。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8#11 明确 **deferred**；W5-M3 磁力×Z22 Ladder 按 §8#12 **deferred 到 W5-M4 前**（不阻断 M3、不计 PASS/FAIL、不声称已修）。未重扫 4-1 之前或第四大关旧全量。
> 仓外 scratch / 证据根=`D:\all\项目\DSH工作区`（下文未写全路径的相对此根）；本轮 scratch=`work\w5-m3-review14-data-r141`；原版对照根=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 已读/核对：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §8.11/§8.12；`docs\W5_M3_R118.md` 全文、`W5_M3_R117.md` 相关段；`INDEPENDENT_W5_M3_REVIEW13_{DATA,MECH,VISUAL}_R141.md`（全文/结论）与 1..12 轮结论摘要；`W5_M2_REVIEW15..17` 结论；源 `PvzpLib\Reanimator.cpp:427-527,1083-1100`、`Lawn\Zombie.cpp:4345-4402,4617-4657,6722-6751,6800-6822`；项目 `src\Presentation\Actors\PlantZombieActors.cs:2180-2198,2293-2350,2423-2433`、`src\Presentation\Actors\ActorSprite.cs:1099-1118,1387-1410`、`src\Presentation\Reanim\ReanimPlayer.cs:1396-1410,1425-1554`、`src\Level\LevelRuntime.Advance.cs:110-171`、`src\Level\LevelRuntime.Update.cs:462-508`、`src\Level\ActorSceneBridge.cs:1844-1852`、`src\Presentation\Actors\Actor.cs:741-747`。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第十四轮 数据 / 交互 / 预览席（审定 HEAD 0de7828，首通范围）：新 FAIL = 1，`W5-M3-R14-DATA-01`（低，G2；5-3 首通可达）。**

- **R118 的目标修（frozen WALK / CLIMB blend 每 host tick 递减）经本席 fresh 双窗复验成立**：官方 5-3 双窗各 **98 pass / 0 fail**（含 R118 新增 4 条）；本席仓外新 seed 真窗探针：FROZENWALK 19→k1=18→k18=1→k19=0→k399=0，FROZENCLIMB 同步同值，解冻 k400 blend=0、alt=.8；R117 PLACING 仍 k1=8、k9=0、AddALadder 总步 450。800×600 与 1280×720-Wide 逐字同值。
- **新 FAIL（本轮新角度）**：R118 的冻结分支改为「任何 `Sprite.Body` 且新 host tick → `StepBlendTick()` 一次」。但 **普通吃 `anim_eat` 的 `SeekEatFrame` 路径**在每个新吃 cursor 上自己已调用 `Body.StepBlendTick()`（`ActorSprite.cs:1114-1115`），却**没有**像 walk/climb/PLACING 那样写 `_lastBodyBlendHostTick = Host.Tick`（仅 `PlantZombieActors.cs:2306`（PLACING）与 `:2431`（walk/climb）写）。于是黄油在吃动画 blend 活动期命中：**同一 host tick 内吃 seek 扣一次（Step 内 Actor.Tick→Sync），随后 `ApplyButterToActor` 的立即 `SyncVisualFrame` 让冻结分支再扣一次**，合计 2 次；源 `Reanimation::Update` 每 100Hz tick 只扣 1 次（`Reanimator.cpp:505-509`）。实测（seed 2026121413/14）A4：pre=16 → 立即 15 → k1=14 … k15=0（源应 立即 16 → k1=15 … k16=0）；A1：pre=19 → 立即 18 → k1=17 … k18=0（源应 立即 19 → k1=18 … k19=0）。800×600 与 1280×720-Wide 数值逐字相同；仓外真窗探针 `R14D ... pass=59 fail=2`（2 条 FAIL = 同一根因在两个非切换 tick 的复现）。
- **fresh 官方六跑全绿**：M3 98/0×2、M2 136/0×2、M1 144/0×2（VALUES 91/0、digest `9C054AD5209480E2` 未变）；Core **1995 passed / 0 failed / 0 skipped**；build exit0（0 errors）；5-3 独立数据重算 **20/0**；CoordinateGate / LevelIdGate PASS；`git diff --check HEAD` exit0。
- 5-3 数据 / route / 预览 / Butter / Ladder 的官方正常路径本轮未见新的数据回归（§4）。磁力×Z22 Ladder 与 W5 finished replay 继续 deferred，未计 PASS/FAIL、未声称已修。**本席只对数据/交互/预览席首通范围判定 FAIL（新 FAIL=1）**；最终发布按 FIDELITY_GATES §4 需先修此条并重走三席。

## 1. 本轮 fresh 实跑（HEAD 0de7828，本席实跑）

| 检查 | 结果 | 证据（相对 `D:\all\项目\DSH工作区`）及 SHA256 / 大小 |
| --- | --- | --- |
| fresh build（runner 内 `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly`） | exit0；**0 errors**；18.44 s（build.log 汇总行显示 255 warnings，仅记录，非数据/交互 FAIL） | `runs\w5r14data_r141_m3_800\build.log`，86 B |
| R105W5M3Probe 5-3 800×600（locale en，--mute，真窗） | exit0；**98 pass / 0 fail**；125331 B；5 PNG；12909 ms | `runs\w5r14data_r141_m3_800\run.log`，`83C90EBEFAF71EE34E458E92BE42D9737DACBF0FBF507AA685250039D73F1104`；SUMMARY `:668` |
| R105W5M3Probe 5-3 1280×720-Wide（-NoBuild） | exit0；**98 / 0**；125074 B；11325 ms | `runs\w5r14data_r141_m3_1280\run.log`，`309CB2BFF2767CF4D7545CC8157C0B64806F83F447C1D5D9406BC5EEAD4BF0DE`；SUMMARY `:668` |
| R93W5M2Probe 5-2 800×600 | exit0；**136 / 0**；600502 B；24 PNG；45398 ms | `runs\w5r14data_r141_m2_800\run.log`，`A39AF1E438C2A48B43C3E9001B68E464EA73CA597063BC9516B77460A67BC4EA` |
| R93W5M2Probe 5-2 1280×720-Wide | exit0；**136 / 0**；600729 B；48532 ms | `runs\w5r14data_r141_m2_1280\run.log`，`2DF41EABC2F95566D8EB6CD5B5E6583AD5C5B73C6355ACFB8534D699FEAB9CF9` |
| R49W5M1Probe 5-1 边界 800×600 | exit0；**144 / 0**；VALUES 91/0；digest `9C054AD5209480E2` len1068；430049 B；37 PNG；22337 ms | `runs\w5r14data_r141_m1_800\run.log`，`2DC161B94A8E323618BCC8E68D4A80AC50BADF8A88401872309E5101934DA370` |
| R49W5M1Probe 5-1 边界 1280×720-Wide | exit0；**144 / 0**；VALUES 91/0；digest 同值；430063 B；28464 ms | `runs\w5r14data_r141_m1_1280\run.log`，`1114F1C404B41336BAC3C6E25FC5CAAE5C95C506F3CCDE029072B8F5559AE6DC` |
| Core 全量 `dotnet test ... -c Debug --no-build --nologo` | exit0；**1995 passed / 0 failed / 0 skipped**（16 s） | `work\w5-m3-review14-data-r141\core-full-tests.out` |
| 5-3 独立数据重算（上轮 dataaudit.ps1 原样 fresh） | exit0；**good=20 bad=0** | `work\w5-m3-review14-data-r141\dataaudit.out`，1158 B，`D9ED53445A2773BF4D568DA005A48ED3E4D2E9FE19D5EBAC4BC5E5B6728BC15A`（数据未变，与上轮同 hash） |
| 静态门禁 | CoordinateGate PASS（205 files）；LevelIdGate PASS（185 files）；`git diff --check HEAD` exit0 | `work\w5-m3-review14-data-r141\coordinategate.out` / `levelidgate.out` / `diffcheck.out`（0 B） |
| **本轮新角度** 仓外真窗 Godot scratch 800×600（新 seed 集合） | exit0；**pass=59 fail=2**（2 FAIL = §3 同一新 bug 在 A1 / A4 两个非切换 tick 的复现） | `work\w5-m3-review14-data-r141\runs\w5r14d_800c\run.log`，329850 B，`ECC9D0BB7351C06482794D6D846A41332A7EA7F33086B604323909F61918CBD1`；SUMMARY `:1531` |
| 仓外真窗 Godot scratch 1280×720-Wide（同 DLL / -NoBuild） | exit0；**pass=59 fail=2**；除 visible/tag/SUMMARY 外 79 条 `^R14D ` 行与 800 逐字相同 | `work\w5-m3-review14-data-r141\runs\w5r14d_1280c\run.log`，329633 B，`E277AB990EEFCF3A5E16D66DF8A18E048FF9DB8C02811D7FC2DCA44EB5D208D3`；SUMMARY `:1531` |

运行命令（cwd `D:\all\项目\DSH工作区`）：

```powershell
pwsh -NoProfile -File work\w5-m3-review14-data-r141\run-official.ps1
#  内部：r142-chooser-rerun.ps1 M3 800(fresh build) / M3 1280(-NoBuild) /
#  r142-chooser-rerun-r13data.ps1 M2 800 / M2 1280 / r142-chooser-rerun.ps1 M1 800 / M1 1280；
#  Core full --no-build；CoordinateGate；LevelIdGate；git diff --check HEAD
pwsh -NoProfile -File work\w5-m3-review14-data-r141\dataaudit.ps1
pwsh -NoProfile -File work\w5-m3-review14-data-r141\run-scratch.ps1 -Tag w5r14d_800c -Locale en -Resolution 800x600 -TimeoutSec 600
pwsh -NoProfile -File work\w5-m3-review14-data-r141\run-scratch.ps1 -Tag w5r14d_1280c -Locale en -Resolution 1280x720 -Wide -NoBuild -TimeoutSec 600
```

全部 Godot 跑均 `--mute`（不作听感 PASS）。R118 改动仅 `docs/W5_M3_R118.md`、`src/Dev/R105W5M3Probe.cs`、`src/Presentation/Actors/PlantZombieActors.cs`、`tests/PVZGodotZP.Core.Tests/W5M3R118Tests.cs`、`W5_M3_R117.md` 指针——**无 `src/Data` 改动**（`git show --stat HEAD` 实查）。

## 2. R118 目标修复复验成立（frozen WALK / CLIMB / PLACING）

### 2.1 源 rule 与项目实现

- 源 `Reanimation::Update`（`Reanimator.cpp:427-527`）：`:434` 先 `mAnimTime += SECONDS_PER_UPDATE * mAnimRate / mFrameCount`；`:505-509` 对 **每一条 track** `if (mBlendCounter>0) mBlendCounter--`，不看 `mAnimRate`、不看 clip/phase。`StartBlend` `:1083-1100` 置 `mBlendCounter=theBlendTime`。`Zombie::UpdatePlaying` `:4649-4657` 冻结只门住 `UpdateActions/UpdateZombiePosition/...`；`Zombie::Update` `:4400` 仍 `UpdateReanim()`（`UpdateReanim` 仅 body 缺失/dead 早退）。
- 项目 `PlantZombieActors.cs:2180-2198`：frozen 分支 `HoldBodyForIceTrap()` 后，**任意** `Sprite?.Body is {} frozenBody && Host.Tick != _lastBodyBlendHostTick` → 记 guard 并 `if (frozenBody.HasActiveBlend) frozenBody.StepBlendTick()`；`ReanimPlayer.StepBlendTick()`→`DecrementBlend(1)` 每 active track 一次。正常路径 `:2306` PLACING、`:2431` walk/climb 成功后写 guard；R117 旧字段 `_lastPlacingBlendHostTick` 已泛化为 `_lastBodyBlendHostTick`（`:1601`）。

### 2.2 官方 fresh 双窗（800 行号；1280 同号同值）

- `runs\w5r14data_r141_m3_800\run.log:650,657`（1280 同）：R118 FROZENWALK setup / result 全 PASS：T0 `anim_walk` blend19，`ApplyButterToActor` 立即仍 19，k1=18A k2=17 k10=9 k18=1 k19=0 k20=0 k399=0；k400 解冻 blend0、X<X0、local 已动。
- 同 log `:663,665`：R118 FROZENCLIMB result PASS（同 k 序列，k400 alt=.8、climb 仍 active、X<X0、local 已动；k409 alt>0.8）；R117 butter / IceTrap PLACING pins 仍在 **98/0** 内（`BUTTER-RESULT` 见 `work\...\w5r14d_800c\run.log:231`：k1=8 k2=7 k9=0 k399=0 k400=0 k409=0 time400=.04 anim400=2 cursor400=.44 rem400=49 `placedAt=450`）。
- 本席 1280 与 800 的 98 条 PASS 结构一致；`^R105M3 FAIL` 0 行。

### 2.3 本席仓外新 seed 真窗（800c / 1280c 同值）

- `work\w5-m3-review14-data-r141\runs\w5r14d_800c\run.log:454` `R14D FROZENWALK-RESULT blendAtButter=19 k1=18 k2=17 k10=9 k18=1 k19=0 k20=0 k399=0 … k400=0 k409=0 k419=0 …`（seed 2026121402）。
- 同 log `:673` `R14D FROZENCLIMB-RESULT … k1=18 … k18=1 k19=0 … k400=0 k409=0 k419=0 alt400=0.8 altAfter=16.800001 climbAfter=True`（seed 2026121403）。
- 同 log `:231` R117 PLACING 新 seed 2026121401：`transition=221 k1=8/True k2=7 k9=0/False k399=0 … k400=0 … placedAt=450`。
- → R13-DATA-01（frozen walk/climb 不递减）与 R12-MECH-01（frozen placing）目标修**成立**；本席没找到这两个目标上的回归。

## 3. 新 FAIL 详证 — W5-M3-R14-DATA-01：冻结分支与吃 `SeekEatFrame` 同 tick 双扣 blend（在切换 tick 之后）

### 3.1 源 rule：每 100Hz tick 只一次，不看 clip

- `Reanimator.cpp:505-509` 的 `mBlendCounter--` 在 `Reanimation::Update` 尾部每调用一次只执行一次；`:434` 同一次 Update 已推进 `mAnimTime`。`Zombie::Update` `:4400` 在 `UpdatePlaying`（其中 `CheckIfPreyCaught→EatPlant→StartEating` `:6722-6751` 设 `anim_eat` blend20）之后同一 tick 调一次 `UpdateReanim`。冻结时（`IsImmobilizied`）`UpdateActions` 跳过但 `:4400` 照调：**每个 100Hz tick 恰 1 次递减**。
- 因此：若在某 tick 的 Update 之后（项目里是 `Step` 内 Actor.Tick 的 `SyncVisualFrame`）blend=pre，则同一 tick 内后续 `ApplyButter` 不得再扣；后续 tick k1=pre−1 … k(pre)=0。

### 3.2 项目：吃路径自己扣了但没记 guard，R118 冻结分支同 tick 再扣

- `PlantZombieActors.cs:2310-2350` `case ActorPhase.Attacking:` → `Sprite.SeekEatFrame(State.EatAnimTime, eatSpeed, eatClipOverride)`（`:2343`，无 cursor 的 fallback 为 `PlayEat…`）。
- `ActorSprite.cs:1099-1118` `SeekEatFrame`：`switched`（从 walk 的 fake pre-beat anim_eat 首次切进）时 `Body.StartBlend(20)`，**switched 分支不 StepBlendTick**（所以切换 tick 的冻结由 R118 冻结分支扣一次，恰好落回源的 19；见 §3.3 的 A0 对照）；`!switched` 且 `wrapped != _lastEatNormalized` 时 `Body.StepBlendTick()`（`:1114-1115`）→ 这一次就是该 tick 的源 Update 递减。**这里没有 `_lastBodyBlendHostTick = Host.Tick`**。
- R118 的 guard 写点仅有三处：frozen 分支自身（`:2194`）、PLACING seek 后（`:2306`）、walk/climb seek 后（`:2431`）。**吃/其它 seek 路径（`SeekEatFrame`、`SeekTimedClipFrame`、`SeekDeathFrame`、`SeekVaultJumpFrame`、`SeekSnorkelBodyFrame`）均没有写 guard**。5-3 首通里吃是最常驻的动画状态之一，因此可达。
- 同一 host tick 的调用顺序：`LevelRuntime.Advance.cs:110` `Bridge.Tick(Tick)`（→ `Actor.Tick(host)` → `SyncVisualFrame`：吃路径扣到 pre）→ `UpdateBattle`（`:171`）→ `UpdateProjectiles`（`LevelRuntime.Update.cs:61,462-508`，`:508` `combat.ApplyButterToActor(lobZombie.Handle)`）→ `ActorSceneBridge.cs:1844-1852` → `actor.SyncVisualFrame()`（同一 `Host.Tick`）→ 冻结分支 `Host.Tick != _lastBodyBlendHostTick` 成立（吃路径没写）→ **再 `StepBlendTick()` 一次**。

### 3.3 本席仓外真窗动态复现（真实 Windows 窗口；800×600 与 1280×720-Wide 数值逐字同）

夹具 `work\w5-m3-review14-data-r141\scratchproj`：主仓 HEAD 0de7828 的完整副本（src + assets_local + .godot；仓外，不改主仓）；只新增 `src\Dev\W5Review14DataProbe.cs`（35253 B）与 `.tscn`（203 B）；runner `run-scratch.ps1`（4333 B）。流程全真：`MenuSettings.EnsureLoaded` → 真 `LevelScene` 5-3（profile level43，en）→ 真实 chooser 点选 6 卡（SUNFLOWER/WALL_NUT/TALL_NUT/PUMPKIN/KERNEL_PULT/FLOWER_POT，bank6/6，pool35）→ 真种 `WALL_NUT` 于预置盆 (2,0) → `SpawnZombieAtForTest("Z_01",330,0)` → `rt.Step()` 到 `Phase==Attacking`，读真实 `Sprite.Body`（`ReanimPlayer` 的 `MaxBlendCounter/HasActiveBlend/Cursor`）→ `ApplyButterToActor` 桥（真实 BUTTER 抛射命中同一调用）。全部非 headless。

**4 个新 seed（2026121411/12/13/14），未用前轮种子。**

| case | 构造 / 冻结前（真实 Body） | 黄油后观测（每 tick 仅 `rt.Step()` 自带 Sync） | 源 oracle（应） | 判定 |
| --- | --- | --- | --- | --- |
| **EATSEQ 对照**（seed 2026121411，不施黄油） | 首次 `Phase==Attacking` tick A0：clip=`anim_eat` b20 c=.351（EatingActive=False）；A1 b19 c=.702；A2 b18；A3 b17；**A4 EatingActive=True b16 c=1.755**；… i20 b0；i25 b0。 | （正常吃）A0 切进时 b20，此后每 tick 恰 −1。 | — | **PASS**（正常路径自身一致；参考 `:886`） |
| **A0 切换 tick 冻结**（seed 2026121412，ticksAfterA0=0） | `Phase=Attacking, EatingActive=False, clip=anim_eat, preBlend=20/True, cursor=.351, EatAnimTime=.009`；`ApplyButterToActor`→true counter400 → 立即 19 / True / AutoAdvance=False | post=19，k1=18 k2=17 … k18=1 **k19=0** k20=0 k25=0 k399=0 k400=0 k409=0；positiveTicks=18 | 切换 tick 的 `StartBlend(20)` 同 tick 尾部 Update → 19；k1=18…k19=0 | **PASS**（此 tick 吃 seek 是 switched 未扣，冻结分支的 1 次正好等于源本 tick 的 1 次；不计 FAIL） |
| **A1 非切换 tick 冻结**（seed 2026121414，ticksAfterA0=1） | `Phase=Attacking, EatingActive=False, clip=anim_eat, preBlend=19/True, cursor=.702, EatAnimTime=.018, X=230.53806`；`ApplyButterToActor`→true counter400 → **立即 18** / True / AutoAdvance=False | **post=18**，k1=17 k2=16 … k17=1 **k18=0** … k399=0 k400=0 k409=0；positiveTicks=17 | 立即应 **19**；k1=18 … k18=1 **k19=0**；positiveTicks=18 | **FAIL**（同 tick 双扣 1 次；`:1528`） |
| **A4 EatingActive 冻结**（seed 2026121413，ticksAfterA0=4） | `Phase=Attacking, EatingActive=True, clip=anim_eat, preBlend=16/True, cursor=1.7549999, EatAnimTime=.044999998, X=229.86906`；`ApplyButterToActor`→true counter400 → **立即 15** / True / AutoAdvance=False | **post=15**，k1=14 k2=13 k3=12 k4=11 k13=2 k14=1 **k15=0** k16=0 … k20=0 k25=0 k399=0 k400=0 k409=0；positiveTicks=14 | 立即应 **16**；k1=15 … k15=1 **k16=0**；positiveTicks=15 | **FAIL**（同 tick 双扣 1 次；`:1315`） |

日志原文（`work\w5-m3-review14-data-r141\runs\w5r14d_800c\run.log`；1280c 同号同值）：

```text
L886  R14D EATSEQ guard=720 phase=Attacking age=745  i0:-/anim_eat/b20/c0.35099998 i1:-/anim_eat/b19/c0.70199996 i2:-/anim_eat/b18/c1.053 i3:-/anim_eat/b17/c1.4039999 i4:E/anim_eat/b16/c1.7549999 i5:E/anim_eat/b15/c2.106 ... i20:E/anim_eat/b0/c7.3710017 ... i25:E/anim_eat/b0/c9.126002
L1312 R14D FROZENEAT-PRE W5R14DFrozenEatActive ticksAfterA0=4 phase=Attacking eatingActive=True clip=anim_eat preBlend=16/True preCursor=1.7549999 preEatTime=0.044999998 x=229.86906 applied=True postApplyBlend=15/True counter=400 auto=False
L1314 R14D FROZENEAT-RESULT W5R14DFrozenEatActive pre=16 postImmediate=15 k1=14 k2=13 k3=12 k4=11 k13=2 k14=1 k15=0 k16=0 k17=0 k18=0 k19=0 k20=0 k25=0 k399=0 k400=0 k409=0 positiveTicks=14 frozenClockBad=False
L1315 R14D FAIL W5R14DFrozenEatActive SOURCE ORACLE (non-switch tick): same-tick ApplyButter after Step must keep blend at pre value; then k1=pre-1, k(pre)=0 (one Reanimation::Update decrement per 100Hz tick) | pre=16 observed postImmediate=15 k1=14 k(pre)=0 k(pre+1)=0 positiveTicks=14
L1525 R14D FROZENEAT-PRE W5R14DFrozenEatA1 ticksAfterA0=1 phase=Attacking eatingActive=False clip=anim_eat preBlend=19/True preCursor=0.70199996 preEatTime=0.018 x=230.53806 applied=True postApplyBlend=18/True counter=400 auto=False
L1527 R14D FROZENEAT-RESULT W5R14DFrozenEatA1 pre=19 postImmediate=18 k1=17 k2=16 k3=15 k4=14 k13=5 k14=4 k15=3 k16=2 k17=1 k18=0 k19=0 k20=0 k25=0 k399=0 k400=0 k409=0 positiveTicks=17 frozenClockBad=False
L1528 R14D FAIL W5R14DFrozenEatA1 SOURCE ORACLE (non-switch tick): same-tick ApplyButter after Step must keep blend at pre value; then k1=pre-1, k(pre)=0 (one Reanimation::Update decrement per 100Hz tick) | pre=19 observed postImmediate=18 k1=17 k(pre)=0 k(pre+1)=0 positiveTicks=17
L1531 R14D SUMMARY tag=w5r14d_800c wide=0 pass=59 fail=2 out=D:\all\项目\DSH工作区\work\w5-m3-review14-data-r141\runs\w5r14d_800c
```

（注：探针 check 里的 `positiveTicks==preBlend` 子句是探针的一处宽松写法；按 pre 值手工推导源预期应为 `preBlend−1`：pre=16 → k1..k15 为正共 15，实测 14。报告的 oracle 判定以明确列出的 `post==pre` 与 `k1==pre−1`、`k(pre)==0`/`k(pre+1)==0` 数值为准——`post` 与 `k1` 均差 1。）

两窗对照：`w5r14d_800c` 与 `w5r14d_1280c` 的 79 条 `^R14D ` 行除 visible/tag/SUMMARY 外 **逐字相同**（`Compare-Object` 实算仅 4 行差异，均属窗口/tag 标识）。

### 3.4 可达性 / 影响 / 为何是新 FAIL

- 5-3 首通池含 `KERNEL_PULT`（pool[34]，官方 `run.log:17,173,180`）；KERNEL_PULT 真实发射 `BUTTER` 抛射（1/4，冷却 30t）命中同排僵尸即 `LevelRuntime.Update.cs:508 combat.ApplyButterToActor`。`Z_01`、`Z_02` 是 5-3 allowed，且吃植物（WALL_NUT 等）是首通常驻状态——本席 A0 首次 Attacking 即 `EatingActive=False` 的 pre-beat，A4 起 `EatingActive=True` 且 blend 仍 16 活动（`EATSEQ` 对照：blend 活动覆盖 A0..A19 约 20 tick）。任一 `KERNEL_PULT` 的 BUTTER 在这段窗口命中该僵尸，即触发同 tick 双扣。不是 debug / 非首通 / 数据外状态。
- 触发条件精确化为 **非切换 tick**（A1..A19 的任一 tick 冻结）：`SeekEatFrame` 自己已 `StepBlendTick` 的同一 tick 又被 frozen 分支扣一次。A0（switched）不双扣（见上）。
- 影响：blend 提前 1 tick 耗尽（16-tick 的剩余 blend 只用 15 tick 走完：多一档跨步、少 1 个中间混合帧），且源「每 100Hz tick 恰一次、不依赖 clip/phase」的 rule 被破坏。**不改变** X / EatAnimTime / cursor / 伤害 / 冻结长度：本席 probe 在 k1..k399 断言 `EatAnimTime`/cursor/X/AutoAdvance/counter 全部冻结（`frozenClockBad=False`）；属 G2 动画时序的低度 FAIL（与 R11 的 1-tick 偏差同等级别）。
- 不是 R13 两席 FAIL 的重复：R13 报的是 frozen WALK/CLIMB 完全**不**递减（R118 已修且本席复验成立）。本条是 R118 **推广到所有 active blend** 后新暴露的 **同 tick 双扣**，在 R117 之前不存在的路径（R117 frozen 只处理 PLACING）。是 R118 引入/放大的新瑕疵。
- 同源未单独跑：`SeekDeathFrame`/`SeekVaultJumpFrame`/`SeekSnorkelBodyFrame`/`SeekTimedClipFrame`（非 PLACING）等非 walk seek 路径同样不写 guard，理论上冻结时也会同 tick 双扣；其中 5-3 可自然发生的主要是吃（`SeekEatFrame`，含 Z_22 carrying `anim_laddereat` 的 override 也走它）。本席只以 `Z_01` 的 `SeekEatFrame` 动态证明，不把未跑路径计为独立 FAIL。

### 3.5 修复方向（供制作，未改代码）

- 在 `ActorSprite.SeekEatFrame` 确认本 tick 已 `Body.StepBlendTick()` 后（含 switched-with-localFrame 的情况），同样把该 tick 写进 `_lastBodyBlendHostTick`（与 `:2306` / `:2431` 同法）；或把 guard 做成 ActorSprite 的「本 host tick 已步进 blend」统一标记，让所有 seek 路径（eat / timed / death / vault / snorkel）都能 stamp。
- 回归：黄油在 eating 动画 blend 活动期（A1 与 A4 两处，pre=19 / pre=16）命中后，**立即 post 仍等于 pre**，k1=pre−1、k(pre)=0；同一 host tick 多次 Sync 幂等；冻结时钟/EatAnimTime/X 不变；解冻 k400 正常续吃。

## 4. 5-3 数据 / route / 预览 / Butter / Ladder 正常路径回归（fresh 官方）

- **数据重算 20/20**（`dataaudit.out`）：schema3/index43/area5/sub3/cap.levelScene=true；roof rows5 playable0..4；allowed=`ZOMBIE,CONEHEAD_ZOMBIE,LADDER_ZOMBIE`；pool 5-1 33 / 5-2 34 / 5-3 35、`5-3.pool[0..33]==5-2.pool`、`pool[34]=KERNEL_PULT`、distinct35、不含 COFFEE_BEAN；chooser cap10/required6；reward COFFEE_BEAN / next 5-4；20 波 budget 按 Board.cpp:677-755 重算 0 mismatch；intro 8380/5 kf/house PLAYERS_ROOF/street `[Z_01,Z_02,Z_22]` capacity10/chooseyourseeds/noDave；music grazetheroof loopOffset 3.999637188208617；background5 offsetX−220 offsetY0；seedBankSlots6；readySetPlant1830；mowerEntry550；15 盆 cols0..2 rows0..4。
- **官方 5-3 fresh 双窗同值（800 行号）**：`:16` data v3/pool35；`:17` pool35=5-2 pool+KERNEL_PULT / 无 COFFEE_BEAN / reward COFFEE_BEAN next5-4；`:18` allowed 仅三种 / 20 waves / flag9,19 / LADDER intro 10,19；`:19` intro 8380/5kf/PLAYERS_ROOF/street[Z_01,Z_02,Z_22]/capacity10/chooseyourseeds/noDave / music grazetheroof / background5 / 15 pots；`:20` 仅 5-1..5-3 routed；`:94` 真实 intro street 预览 `Z_01x6+Z_02x2+Z_22x1=9`；`:173` 真实到 Chooser（pool35 hasKernel，required6/cap10）；`:180` 真实指针选 6 卡 bank6/6 warning=''；`:235` Battle exact20 waves / 15 pots / music / six cards incl KERNEL_PULT。
- **官方 5-3 Butter/Ladder pins**：`:21-28` KERNEL/BUTTER 参数/ButterSplat 30t/ApplyButter 规则/DropHead clears butter/冻结共用 IsImmobilizied；`:231` 本席 R14D BUTTER-RESULT；`:454/:673` 本席 FROZENWALK/CLIMB（§2.3）。官方 `R105M3 SUMMARY ... pass=98 fail=0`（`:668`，800 与 1280 同）。
- **M2/M1 边界回归**：R93 双窗 136/0（24 PNG）、R49 双窗 144/0 + VALUES 91/0 + digest `9C054AD5209480E2` len1068 同值（37 PNG）——只作 5-2/5-1 边界回归，未重扫旧全量。
- **R118 diff 无 src/Data 改动**（§1 末）。因此 5-3 数据 / route / preview / Butter / Ladder 的正常路径本轮未见新的数据级 FAIL；**本轮唯一新 FAIL 是 §3 的 frozen 吃 blend 同 tick 双扣**。

## 5. 未跑 / 限制 / 未证（不写成 PASS）

- **未跑**：validate-data、golden、selftest、capability --check、完整 20 波自然通关、奖励/存档、音频听感；不把它们写成 PASS。Godot 全部 `--mute`。
- 新 FAIL 证据为仓外 scratch 真窗（主仓 HEAD 的完整副本 + 独立 probe；不改主仓）。黄油通过生产同一 `IActorCombatBridge.ApplyButterToActor` 工程桥施加（与真实 BUTTER 抛射命中同一调用、同一 tick 后段 `UpdateProjectiles`）；未等一颗自然出膛的 BUTTER 在 20-tick 窗口命中（时序随机）；自然可达性由 5-3 池含 KERNEL_PULT + Z_01 真实吃 WALL_NUT + 真实命中路径给出。
- 未动态穷举其它 frozen 状态（IceTrap 走同一冻结分支；`SeekEatFrame` 的其它调用者/其它非 walk seek 路径未单独跑）；未重扫 4-1 前 / 第四大关旧全量；未动态覆盖 MindControlled×PLACING 等非首通路径。磁力×Z22、W5 finished replay 继续 deferred，未计 PASS/FAIL、未声称已修。
- 源 oracle 是按 `Reanimator.cpp:505-509` 的每 100Hz tick 一次、`Zombie.cpp:4400/4649-4657` 的 UpdateReanim 仍运行规则逐 tick 断言（观测项目真实 `ReanimPlayer.MaxBlendCounter/HasActiveBlend/Cursor`），不是编译运行 PvZ-Portable。
- 本席只新增本报告；未改 production/test/data、未 commit。

## 6. 最终判定

**FAIL — W5-M3 第十四轮 数据 / 交互 / 预览席，审定 HEAD 0de7828，首通范围：新 FAIL = 1（`W5-M3-R14-DATA-01`，低；G2），并已双窗真窗复现。**

依据：R118 目标修（frozen WALK/CLIMB blend 每 host tick 递减，k1=18…k19=0，解冻 blend0）经官方 98/0×2 与本席新 seed 双窗真窗复验成立；fresh 官方六跑全绿（M3 98/0×2、M2 136/0×2、M1 144/0×2 + VALUES91/0×2 + digest 同值）、Core 1995/0/0、dataaudit 20/0、gates PASS、build 0 errors；但 R118 的 frozen 通用 StepBlendTick 只在 PLACING / walk / climb 写 `_lastBodyBlendHostTick`，**普通吃 `SeekEatFrame` 在非切换 tick 已自行扣一次却无 guard，同一 host tick 的 `ApplyButterToActor→SyncVisualFrame` 冻结分支再扣一次**：A4 pre=16 → 立即 15 → k1=14 … k15=0（源应 立即16 → k1=15 … k16=0）；A1 pre=19 → 立即 18 → … k18=0（源应 k19=0）。800×600 与 1280×720-Wide 逐字同（`R14D pass=59 fail=2`）。按 FIDELITY_GATES G2 打回修复；修后需重走三席独立验证。deferred 的磁力×Z22、W5 finished replay 未计 PASS/FAIL、未声称已修。本席只代表数据/交互/预览一审。
