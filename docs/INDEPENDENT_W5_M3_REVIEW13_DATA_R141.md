# W5-M3 第十三轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m3-review13-data`（只读数据 / 交互 / 预览席；未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review13`。
> 项目 `D:\all\项目\PVZGodotZP`；审定代码 HEAD=`8988fe3d7e745f7e4060b550dba880d54759bfbc`（`8988fe3`，R117 第十二轮唯一 FAIL 全修）。开工 `git status --porcelain` 为空；本席未改 production/test/data、未 commit，仓内只新增本文件（落盘时并行席已有未跟踪 `INDEPENDENT_W5_M3_REVIEW13_MECH_R141.md`，非本席改动，未改）。
> 范围：只验 **5-3 / 5-2 / 5-1 边界 / R117 近期改动**；**首通**范围。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8#11 明确 **deferred**；W5-M3 磁力×Z22 Ladder 按 §8#12 **deferred 到 W5-M4 前**（不阻断 M3、不计 PASS/FAIL、不声称已修）。未重扫 4-1 之前或第四大关旧全量。
> 仓外 scratch / 证据根=`D:\all\项目\DSH工作区`（下文未写全路径的相对此根）；本轮 scratch=`work\w5-m3-review13-data-r141`；原版对照根=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 已读/核对：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §0–§2/§5/§8（含 §8.11、§8.12）；`docs\W5_M3_R105..R117.md`（R115–R117 全文，R105–R114 标题/结论/相关段）；`INDEPENDENT_W5_M3_REVIEW1..12_{DATA,MECH,VISUAL}_R141.md` 逐份结论/FAIL 摘要（R12 三席全文、R6 VISUAL 冻结 blend 段、R10–R11 相关段）；`W5_M2_REVIEW15..17_{MECH,DATA,VISUAL}_R141.md` 逐份结论；源 `Reanimator.cpp:427-527,1083-1100`、`Zombie.cpp:4340-4402,4617-4657,5284-5300,5360-5391,6649-6702,6754-6798,6800-6822,7044-7055,8493-8563`；项目 `PlantZombieActors.cs:2178-2195,2291-2306,2534-2538`、`ReanimPlayer.cs:1395-1415,1508-1550`、`ActorSprite.cs:843-870,1352-1410`、`WalkerComponent.cs:171-220`、`LadderComponent.cs:72-94,151-274`、`ActorSimulation.cs:317-370`、`LevelRuntime.Update.cs:476-520`、`ActorSceneBridge.cs:1844-1852`。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第十三轮 数据 / 交互 / 预览席（审定 HEAD 8988fe3，首通范围）：新 FAIL = 1，`W5-M3-R13-DATA-01`（中低，G2/G5；5-3 首通可达）。**

- **R117 的目标修（PLACING 冻结时 blend 仍按 100Hz 递减）经本席双窗复验成立。** 官方 fresh R105 5-3 双窗各 **94 pass / 0 fail**（含 R117 新增 4 条），归一 PASS 行 94/94 **diff=0**；本席仓外新 seed 真窗探针（2026121301）T0 后黄油：k1=8（active）、k2=7、k9=0（inactive）、k399=0；冻结期 animTime/cursor/animTicks/rem/X 保持，k400 解冻 time .04 / animTicks2 / cursor .44 / blend0 / rem49，**AddALadder 总 step=450**。
- **新 FAIL（本轮新角度）**：R117 的冻结 blend 递减只在 `State.LadderPlacing` 分支执行（`PlantZombieActors.cs:2189-2194`），但源 `Reanimation::Update` 对 **所有** track/blend 每 100Hz 无条件递减（`Reanimator.cpp:505-509`）。5-3 首通真实场景里 **StopEating→StartWalkAnim(20)**（目标死亡，或 Z_01 吃 WALL_NUT 中被另一只 Z_22 的梯子打断→BeginClimb）留下 19t 的活动 walk blend；此时被黄油冻结，项目 **k1..k399 `MaxBlendCounter` 恒 19**，解冻 k400=**18**、k409=9、k419=0（把冻结前的旧姿势 blend 再重放 18t）；源应为 k1=18…k18=1、k19=0、k399=0，解冻时早已 0。800×600 与 1280×720-Wide 数值逐字相同；仓外真窗探针 `R13D ... pass=30 fail=4`（4 条 FAIL = 两个 case × 两条源 oracle）。
- **复验的两个子场景**：① FROZENWALK（种子 2026121302）Z_01 吃 WALL_NUT 中目标死亡 → StopEating 同 tick blend19 → `ApplyButterToActor`；② FROZENCLIMB（种子 2026121303，**Butter×Ladder**）Z_01 吃中 `AddLadderAt(2,0)` → 下一个吃拍 `age%4==0` `BeginClimb(useCol2)` 同 tick blend19 → `ApplyButterToActor`。两者真实 5-3 LevelScene / Chooser(pool35, bank6) / Battle / 真种 WALL_NUT / 真 `SpawnZombieAtForTest("Z_01",330,0)` / `Call(rt,"Step")`；`ApplyButterToActor` 就是真实 BUTTER 抛射命中路径调用的同一桥（`LevelRuntime.Update.cs:508`）。
- **fresh 官方六跑全绿**：M3 94/0×2、M2 136/0×2、M1 144/0×2（VALUES 91/0、digest `9C054AD5209480E2` len1068 未变）；Core **1993 passed / 0 failed / 0 skipped**；build exit0（0 warning / 0 error，5.40 s）；5-3 独立数据重算 **20/0**；CoordinateGate/LevelIdGate PASS；`git diff --check HEAD` exit0。
- 5-3 数据 / route / 预览 / Butter / Ladder 的官方正常路径未见新数据回归（§4）；R117 只改 `PlantZombieActors.cs`（+19 行 guard）与 probe/test/docs，**无 `src\Data` 改动**。磁力×Z22 Ladder 与 W5 finished replay 继续 deferred，未计 PASS/FAIL、未声称已修。**本席只对数据/交互/预览席首通范围判定 FAIL（新 FAIL=1）**；最终发布按 FIDELITY_GATES §4 需先修此条并重走三席。

## 1. 本轮 fresh 实跑（HEAD 8988fe3，本席实跑）

| 检查 | 结果 | 证据（相对 `D:\all\项目\DSH工作区`）及 SHA256 / 大小 |
| --- | --- | --- |
| fresh build（runner 内 `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly`） | exit0；0 warnings / 0 errors；5.40 s | `runs\w5r13data_r141_m3_800\build.log`，84 B，`6DC2688472A547498504A8917F6119327507116520E7399013F2B4E298F015D8` |
| R105W5M3Probe 5-3 800×600（locale en，--mute，真窗） | exit0；**94 pass / 0 fail**；812 行；122340 B；5 PNG；11216 ms | `runs\w5r13data_r141_m3_800\run.log`，`BA86E3F821042AB54780E7CEFC4243A36DD08EA2B0E94D27FFB1FD03A528C184`；`R105M3 SUMMARY ... pass=94 fail=0` `:650` |
| R105W5M3Probe 5-3 1280×720-Wide（-NoBuild） | exit0；**94 / 0**；810 行；122104 B；5 PNG；10745 ms | `runs\w5r13data_r141_m3_1280\run.log`，`1D0E58BC79F35AC5EA0E3C3030EEB5C11F408C7C9C18EAC2FB3FFA9404CF7E63`；SUMMARY `:650` |
| R93W5M2Probe 5-2 800×600（r13data locale-neutral runner） | exit0；**136 / 0**；3949 行；600501 B；24 PNG；48436 ms | `runs\w5r13data_r141_m2_800\run.log`，`D62459DA7C4B8743ED6FE57279EC60B0BB7F65D861AC3EB61F7CE9BF088B031E`；SUMMARY `:3160` |
| R93W5M2Probe 5-2 1280×720-Wide | exit0；**136 / 0**；3949 行；600343 B；24 PNG；50977 ms | `runs\w5r13data_r141_m2_1280\run.log`，`48B46F8A7637E05B7E58991675EC52A8983B99A4CC2A38902FF2869078952809`；SUMMARY `:3168` |
| R49W5M1Probe 5-1 边界 800×600 | exit0；**144 / 0**；`VALUES` 91/0；digest `9C054AD5209480E2` len1068；3083 行；430049 B；37 PNG；23075 ms | `runs\w5r13data_r141_m1_800\run.log`，`E9E7B4DA1012046F183A7ECA5EBD87FD6A61C77EA3427D765379A2AEBB8BEE38`；SUMMARY `:2414`，VALUES `:536` |
| R49W5M1Probe 5-1 边界 1280×720-Wide | exit0；**144 / 0**；`VALUES` 91/0；digest 同值；3080 行；430062 B；37 PNG；29192 ms | `runs\w5r13data_r141_m1_1280\run.log`，`FA652D851F8C1279470654A52BF8E066C30A4E6D38B9146D6B3D056AFAEB306B`；SUMMARY `:2414`，VALUES `:536` |
| Core 全量 `dotnet test ... -c Debug --no-build --nologo` | exit0；**1993 passed / 0 failed / 0 skipped**（14 s） | `work\w5-m3-review13-data-r141\core-full-tests.out`，334 B，`33D37A45E29E3B851F07C75E3CB5427FD6C285F6BB4808607CCA857EF174D0F3` |
| 5-3 独立数据重算（原 dataaudit.ps1 原样 fresh） | exit0；**good=20 bad=0** | `work\w5-m3-review13-data-r141\dataaudit.out`，1158 B，`D9ED53445A2773BF4D568DA005A48ED3E4D2E9FE19D5EBAC4BC5E5B6728BC15A`；SUMMARY `:21` |
| 静态门禁 | CoordinateGate PASS（205 files）；LevelIdGate PASS（185 files）；`git diff --check HEAD` exit0 | `...\coordinategate.out` 110 B `8DBEC905EE1A9E4B4E4148A561EBEA7942F9AF18B0DE1EA97AFE52043AB8A42F`；`...\levelidgate.out` 148 B `76579964643719C87F33821A6738B909D36AC0159D6234904D00A51D5F59D955`；`diffcheck.out` 0 B |
| **本轮新角度** 仓外真窗 Godot scratch 800×600（新 seed） | exit0；**pass=30 fail=4**（4 FAIL 全为 §3 新 bug） | `work\w5-m3-review13-data-r141\runs\w5r13d_800\run.log`，143402 B，`AC3A30D21CECA5F708F6BF5B8785711267DC47B199885303DB3ACFC68A2B2DFB` |
| 仓外真窗 Godot scratch 1280×720-Wide（同 DLL） | exit0；**pass=30 fail=4**（与 800 数值逐字同） | `...\runs\w5r13d_1280\run.log`，144010 B，`19562C6124424C80C0DAA8E5A57AA9A53A6B4A6E8993FC544205C835B01DEC3C` |

运行命令（cwd `D:\all\项目\DSH工作区`）：

```powershell
pwsh -NoProfile -File work\w5-m3-review13-data-r141\run-official.ps1
#  内部依次：r142-chooser-rerun.ps1 M3 800(fresh build) / M3 1280(-NoBuild) /
#  r142-chooser-rerun-r13data.ps1 M2 800 / M2 1280 / r142-chooser-rerun.ps1 M1 800 / M1 1280；
#  Core full --no-build；CoordinateGate；LevelIdGate；git diff --check HEAD
pwsh -NoProfile -File work\w5-m3-review13-data-r141\dataaudit.ps1
pwsh -NoProfile -File work\w5-m3-review13-data-r141\run-scratch.ps1 -Tag w5r13d_800 -Locale en -Resolution 800x600 -TimeoutSec 600
pwsh -NoProfile -File work\w5-m3-review13-data-r141\run-scratch.ps1 -Tag w5r13d_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -TimeoutSec 600
```

说明：全部 Godot 跑均 `--mute`（不作听感 PASS）；M3 双窗 94 条 PASS 行按 tag/wide/visible 归一后 **94/94、diff=0**（`Compare-Object` 实算）；M2/M1 严格 `^R93M2 FAIL`/`^R49 FAIL` 各 0 行（M1 的 3 条 `^R49.* FAIL` 只是标题含 legacy late-fail 的 PASS 行与 VALUES 的 fail=0 字段）。R117 的 `git show --stat HEAD`= docs/R117 + `src/Dev/R105W5M3Probe.cs` + `src/Presentation/Actors/PlantZombieActors.cs` + `tests/PVZGodotZP.Core.Tests/W5M3R117Tests.cs` + R116 指针，**无 src/Data**。

## 2. R117 目标修复验成立（PLACING 冻结 blend）

### 2.1 源 / 项目逐项（只读）

- 源 `Zombie.cpp:4400` 在 `UpdatePlaying` 之后无条件 `UpdateReanim()`；`UpdateReanim` 仅 `aBodyReanim==null` 或 `mDead` 早退（`:5284-5288`），`:5389` 无条件 `aBodyReanim->Update()`。`UpdatePlaying` 的冻结门只包住 `UpdateActions/UpdateZombiePosition/...`（`:4649-4657`），顶部仍递减 ice/chill/butter counter（`:4617-4641`）。`Reanimation::Update`（`Reanimator.cpp:505-509`）在 rate0 时只是 `mAnimTime` 不再增加，**每条 track 的 `mBlendCounter` 仍 `if (>0) --`**；`StartBlend` 置 `mBlendCounter=mBlendTime`（`:1083-1100`）。
- 项目 `PlantZombieActors.cs:2178-2195`：frozen 分支 `HoldBodyForIceTrap()` 后，仅当 `State.LadderPlacing && Sprite.Body is {} && Host.Tick != _lastPlacingBlendHostTick` 时 `StepBlendTick()` 一次；`:2304` 正常 PLACING seek 同 tick 记 guard。`ReanimPlayer.StepBlendTick()`（`:1508-1515`）→ `DecrementBlend(1)`（`:1527-1540`）对每个 active track 减 1。`SeekTimedClipAtTime`（`ActorSprite.cs:1387-1410`）仍在 localFrame 变化时减 1；两者由 host-tick guard 防同 tick 双扣。
- 与源时序一致：真窗 PLACING T0 `.22/.02/animTicks1/rem50/blend9`；T0 后立即 `ApplyButterToActor`（末尾 `SyncVisualFrame`，`ActorSceneBridge.cs:1844-1852`）guard 已等于当前 Host.Tick → 不扣；下一 host tick 9→8。

### 2.2 fresh 官方双窗（800 行号；1280 同值）

- `runs\w5r13data_r141_m3_800\run.log:639-640`：**R117 butter frozen PLACING setup / result**：`afterApply blend=9 counter=400 placing=True`；`k1=8/True k2=7 k9=0/False k399=0/False k400=0/False k409=0/False`；`k400 time=0.04 cursor=0.44 anim=2 rem=49 counter=0`；`k409 time=0.21999997 cursor=2.4199996 anim=11`；`steps=450 ladder=True climb=True shield=0`。
- `:644-646`：**IceTrap400 during PLACING T0..T9**：`afterSet blend=9 ice=400`；k1=8、k9=0、k399=0；k400 time.04/anim2/cursor.44/rem49/ice0/blend0；k409 blend0；steps=450。
- `:650` `R105M3 SUMMARY ... pass=94 fail=0`（双窗）；94 PASS 行归一 diff 0。上轮 R115/R116 的 warm/chilled/headless 等 90 项仍全在 94 内绿。

### 2.3 本席仓外新 seed 真窗（800 + 1280 同值）

- `runs\w5r13d_800\run.log:230` `R13D BUTTER-RESULT transition=224 k1=8/True k2=7 k9=0/False k399=0/False k400=0/False k409=0 time400=0.04 anim400=2 cursor400=0.44 rem400=49 placedAt=450`（1280 同）。
- 同探针额外断言通过：T0 新 seed `anim_placeladder .22/blend9/time.02/anim1/rem50`；bridge 后 `counter=400 placing=True blend仍9`；k1..k399 `time/cursor/animTicks/rem/X` 全不变（`frozenClockBad=False`）；thaw k400/k409 无补扣、blend=0；Add step 450。→ **R12-MECH-01 关闭，R117 目标修成立。**

## 3. 新 FAIL 详证 — W5-M3-R13-DATA-01：冻结期非 PLACING 的 WALK / CLIMB blend 仍不递减

### 3.1 源：blend 时钟对所有动画 track 无条件按 100Hz 递减，不只 anim_placeladder

- 源 `Reanimation::Update`（`Reanimator.cpp:427-527`）的 `mBlendCounter--` 循环（`:505-509`）在函数尾部，**不区分 clip、不依赖 `mAnimRate`、不依赖 `IsImmobilizied`**。`Zombie::UpdateReanim` 只在 body 缺失/已 dead 时早退（`Zombie.cpp:5284-5288`），`:5389` 照常 `aBodyReanim->Update()`；冻结只挡 `UpdateActions/UpdateZombiePosition`（`:4649-4657`）。`ApplyButter` 设 `mButteredCounter=400` 并 `UpdateAnimSpeed()`（`:8524-8562`）；`UpdateAnimSpeed` 对 `IsImmobilizied()` 仅 `ApplyAnimRate(0)`（`:6649-6662`）——只停 `mAnimTime`，**不停 blend**。
- 20-tick walk blend 的真实来源：`Zombie::StopEating` 调 `StartWalkAnim(20)`（`:6800-6814`）；`StartWalkAnim`→`PlayZombieReanim(..., theBlendTime=20, ...)` 设各 visible track blendCounter=20（`:6754-6797`）；同 tick 尾部 `UpdateReanim` 减到 19。梯子打断吃时 `EatPlant` 的 ladder 分支先 `StopEating()`、随即进入 HEIGHT_UP_LADDER（`:7044-7055`），所以 **ordinary Z_01 吃中→梯到→BeginClimb 也带 blend19**（项目 R109/R112 已证）。源在冻结 k=1..k19 应 18,17,…,0；k20..k399 保持 0；解冻纯新姿势，不再混合旧 eat/旧 walk 快照。

### 3.2 项目：R117 只补了 PLACING 分支，frozen early-return 前没有通用 blend 时钟

- `src\Presentation\Actors\PlantZombieActors.cs:2178-2196`：`if (State.IceTrapTicks>0 || State.ButteredCounter>0) { HoldBodyForIceTrap(); if (State.LadderPlacing && Sprite?.Body is {} frozenBody && Host.Tick != _lastPlacingBlendHostTick) {...StepBlendTick();} return; }` —— **非 `LadderPlacing` 的 frozen 走/爬 body 直接 return，完全不走 StepBlendTick**。`HoldBodyForIceTrap`（`:2534-2538`）只 `body.AutoAdvance=false`。
- `src\Presentation\Actors\WalkerComponent.cs:171-184`：`Immobilized` 时 Walker.Tick 立即 return（不推进 gait/SeekWalkFrame）；`StepClimb` 也 `Immobilized` return（`LadderComponent.cs:72-74`）。所以冻结中 `SeekWalkFrame` 不再被调、没有 cursor 变化去扣 blend。`SeekWalkFrame` 只在 localFrame 变化时 `Body.StepBlendTick()`（`ActorSprite.cs:843-870`）。
- 结果：一个 19 的 stale blend 被冻结 399 tick，期间 `MaxBlendCounter=19`、`HasActiveBlend=true`（源应为 0）；解冻后第一 tick walker 恢复、local 变化 → `StepBlendTick` 才 19→18，之后每 tick 18→…→0。**冻结期姿态一直按 factor=19/20 ≈0.95 混着冻结前旧姿势，解冻后 18 tick 又重放这段混合；源此时早已纯新 pose。** 与 R12-MECH-01 同一根因，但在 R117 的 PLACING-only 补丁之外、5-3 首通新的可达状态。

### 3.3 本席仓外真窗动态复现（真实 Windows 窗口；800×600 与 1280×720-Wide 同值）

夹具 `work\w5-m3-review13-data-r141\scratchproj`：主仓 HEAD 8988fe3 的完整副本（src + assets_local + .godot；仓外，不改主仓）；只新增 `src\Dev\W5Review13DataProbe.cs`（27587 B，`3939A9CDBE098E6B2A862E8D76AA92A18A53352FA2160E0C36AC9C521666055A`）与 `.tscn`（203 B，`321C8B58D6883865635D46AD46726D11877B441358429AF561D26AE4C222C929`）；runner `run-scratch.ps1`（4333 B，`3DA58C11FBF5F91A8EAB5FCBC9FDABB0D811084DD3C2B29F892FAE98F287AC35`）。流程全部真实：`MenuSettings.EnsureLoaded` → 真 `LevelScene` 5-3 → 真实 chooser 点选 6 卡（SUNFLOWER/WALL_NUT/TALL_NUT/PUMPKIN/KERNEL_PULT/FLOWER_POT，bank6/6，pool35 不含 COFFEE_BEAN）→ 真种 `WALL_NUT` 于预置盆 (2,0) → `SpawnZombieAtForTest("Z_01",330,0)` → `rt.Step()` 到 `EatingActive/Attacking`（+5t）→ `node.SyncVisualFrame()` 读 `Sprite.Body`；**无 headless**（display=Windows；800 visible=800×600 / 1280 visible=1066.667×600）。

**共有 3 个新 seed（2026121301/1302/1303），未用前轮种子。**

| case | 构造 / 冻结前（真实 Body） | 黄油后观测（每 tick 仅 `rt.Step()` 自带 Sync，读 `Sprite.Body`） | 源 oracle（应） | 判定 |
| --- | --- | --- | --- | --- |
| **A R117 PLACING**（对照，seed 2026121301） | `Z_22`×`WALL_NUT(2,0)` 走到 PLACING trans=224：`anim_placeladder cursor.22 blend9 active time.02 animTicks1 rem50` → `ApplyButterToActor` true/counter400/placing true/立即 blend9 | k1=**8**/True，k2=**7**，k9=**0**/False，k399=**0**/False；冻结 clock 全保持；k400 `time.04/anim2/cursor.44/rem49/blend0`，k409=0；AddALadder step=**450** | k1=8…k9=0；解冻 blend0 不补扣；step450 | **PASS**（R117 目标修成立） |
| **B FROZENWALK**（新，seed 2026121302） | Z_01 吃 WALL_NUT（`EatingActive=True` +5t）；杀死 row0 全植物（WALL_NUT+POT）→ Step1：`StopEating→StartWalkAnim(20)`，`Walking hardCut=False clip=anim_walk local=0.1309206`，Body **`blend=19 active=True`**（X=230.92409）→ 同 tick `ApplyButterToActor` true/counter400/Immobilized/AutoAdvance=false/立即仍19。 | k1=**19** k2=**19** k10=19 k18=19 k19=19 k20=19 k399=**19**（`HasActiveBlend=True`，`ButteredCounter=1`，cursor=local=0.1309206，X=230.92409 全 399t 不动）；解冻 k400 `blend=18`、local=0.2618412、X=230.73682；k409=**9**，k419=0；localAfter=2.8802538 → 冻结后 stale blend 继续 18t。 | k1=18 k18=1 k19=0 k20=0 k399=0；解冻已 0（k400/k409/k419=0） | **FAIL**（2 条 oracle fail） |
| **C FROZENCLIMB / Butter×Ladder**（新，seed 2026121303） | 同上吃到 `EatingActive`+5t；`rt.AddLadderAt(2,0)` → 下一个吃拍（trig=4，`age=796 mod4==0`）`LadderClimbActive=True, useCol=2`，`clip=anim_walk2 local=0.13477421`，Body **`blend=19 active=True`**（alt=0,X=230.16153）→ `ApplyButterToActor` true/counter400/Immobilized/仍有 `LadderClimbActive=True`/立即仍19。 | k1=**19** … k18=19 k19=19 k20=19 k399=**19**（`HasActiveBlend=True`；alt=0、X=230.16153、cursor/local=0.13477421 全 399t 不动）；解冻 k400 `blend=18`、`alt=0.8`（StepClimb 恢复）、x=229.48251；k409=**9**、k419=0；altAfter=16.800001、climbAfter=True、x=215.99864。 | k1=18 k18=1 k19=0 k20=0 k399=0；解冻已 0 | **FAIL**（2 条 oracle fail） |

日志原文（800 行号；1280 同号数值同）：

```text
L230 R13D BUTTER-RESULT transition=224 k1=8/True k2=7 k9=0/False k399=0/False k400=0/False k409=0 time400=0.04 anim400=2 cursor400=0.44 rem400=49 placedAt=450
L453 R13D FROZENWALK-RESULT blendAtButter=19 k1=19 k2=19 k10=19 k18=19 k19=19 k20=19 k399=19 minFrozen=19 k400=18 k409=9 k419=0 xFrozen=230.92409 xAfter=226.9914 localFrozen=0.1309206 localAfter=2.8802538 alt=0
L455 R13D FAIL FROZENWALK SOURCE Reanimation::Update blend decrements each 100Hz tick at rate0: k1=18 k18=1 k19=0 k20=0 k399=0 | observed k1=19 k2=19 k10=19 k18=19 k19=19 k20=19 k399=19 minFrozen=19
L456 R13D FAIL FROZENWALK thaw k400: source blend already 0 and stays 0; observed k400=18 k409=9 k419=0 | observed k400=18 k409=9 k419=0 (stale blend resumes after thaw)
L671 R13D FROZENCLIMB-RESULT blendAtButter=19 k1=19 k2=19 k10=19 k18=19 k19=19 k20=19 k399=19 minFrozen=19 k400=18 k409=9 k419=0 alt0=0 altFrozen=0 alt400=0.8 altAfter=16.800001 climbAfter=True x=215.99864
L673 R13D FAIL FROZENCLIMB SOURCE Reanimation::Update blend decrements each 100Hz tick at rate0: k1=18 k18=1 k19=0 k20=0 k399=0 | observed k1=19 k2=19 k10=19 k18=19 k19=19 k20=19 k399=19 minFrozen=19
L674 R13D FAIL FROZENCLIMB thaw k400: source blend already 0 and stays 0; observed k400=18 k409=9 k419=0 | observed k400=18 k409=9 k419=0 (stale blend resumes after thaw)
L676 R13D SUMMARY tag=w5r13d_800 wide=0 pass=30 fail=4 ...
```

1280×720-Wide `runs\w5r13d_1280\run.log` 同号（230/453/455/456/671/673/674/676）逐字同值；`SUMMARY ... wide=1 pass=30 fail=4`。两窗共同 PASS 的对照：`FROZENWALK clock/pose logically frozen while buttered: X and WalkLocalFrame unchanged k1..k399`、`FROZENCLIMB ... altitude and X unchanged k1..k399`——**冻结停时钟/停位移是对的，唯一错的是 blend 未按源递减**。

### 3.4 可达性与范围（为什么 5-3 首通可达、为什么是新 FAIL）

- **5-3 首通植物池含 `KERNEL_PULT`（pool[34]）；`BUTTER` 真实命中路径** `LevelRuntime.Update.cs:508` 执行 `combat.ApplyButterToActor(lobZombie.Handle)`（本席 scratch 调用的同一 API，`ActorSceneBridge.cs:1844-1852`）。`WALL_NUT`、`Z_01`、`Z_22` 均为 5-3 allowed/预置/真实对象；R109/R112 已证「ordinary Z_01 吃 WALL_NUT 中、另一只 Z_22 放梯 → StopEating→StartWalkAnim(20)→BeginClimb」首通自然路径（项目官方 R105 M3 也在 94 项里复验它）。
- 可自然到达的触发：普通 Z_01 正在吃 WALL_NUT/其他植物，目标死亡或吃中被另一只 Z_22 的梯子打断后，`StartWalkAnim(20)` 有约 **19 tick 的活动 walk/climb blend 窗口**；同一窗口内任一 KERNEL_PULT 的 BUTTER 抛射命中该僵尸（冷却 30t，1/4 出黄油）→ 立即 400t 冻结。黄油投掷时序随机但完全在首通机制范围（不是 debug/非首通/非数据外状态）；本席用工程桥施加黄油与 R12-MECH-01 复现的方法相同。
- **不是 R12-MECH-01 已接受 OBS**：前 12 轮 review 文档没有此条；并行 VIS13 席也独立记了同一根因（W5-M3-R13-VIS-01，非本席输入）；R12 mech 的修复方向曾写「对 `_bodySeekControlled`/有 `Body.HasActiveBlend` 的玩家每 100Hz host tick 调一次」——R117 只实现了 `State.LadderPlacing` 子集，**非 PLACING 的冻结 blend 是新的、未修的缺口**。R117 官方/Core 只断言 PLACING，R109/R113 的 blend 断言都不带 butter。
- **影响**：G2「状态被打断（冰冻）不得残留旧 blend」；源在 400t 冻结期间早已 9→0（对 20-blend 是 19t 内→0），项目冻结 end 仍把 `factor=19/20` 的旧 eat→walk/pose 混入 399 tick，解冻后再重放 18 tick 的渐变。不改 X/alt/伤害/RNG/完成 tick（本席实测这些正确），属动画/姿态保真 FAIL（中低）。

### 3.5 修复方向（供制作，未改代码）

- 把 R117 的 host-tick `StepBlendTick` guard 从 `State.LadderPlacing` 推广到 **frozen 分支里任何 seek-controlled、仍有 `Body.HasActiveBlend` 的 body**（walk / climb / 其它 rate0 冻结状态）；每新 Host.Tick 只扣一次，同 tick 多次 `SyncVisualFrame` 幂等。
- 注意同 tick 不双扣：正常 walk/climb `SeekWalkFrame` 已在新 localFrame 上减 1（`ActorSprite.cs:862-867`），冻结才在之后同 tick 被施加时（`ApplyButterToActor` 末尾 Sync 在同一 host tick）应不重复扣；可用与 PLACING 同样的 guard 在正常 walk/climb seek 成功后记 `Host.Tick`。建议加源 oracle / 真窗回归：StopEating/梯打断后立即黄油，k1=18…k19=0、k399=0；解冻 k400 blend0 且 walk/climb 时钟、X、alt 正常恢复。

## 4. 5-3 数据 / route / 预览 / Butter / Ladder 正常路径回归（fresh 官方）

- **数据重算 20/20**：schema3/index43/area5/sub3/cap.levelScene=true；terrain roof rows5 playable0..4；allowed=`ZOMBIE,CONEHEAD_ZOMBIE,LADDER_ZOMBIE`；pool 5-1 33 / 5-2 34 / 5-3 35、`5-3.pool[0..33]==5-2.pool`、`pool[34]=KERNEL_PULT`、distinct35、不含 COFFEE_BEAN；chooser cap10/required6；reward COFFEE_BEAN / next 5-4；20 波按 Board.cpp:677-755 重算 0 mismatch（base/flag/intro LADDER@10,19/final missing CONE after(4,2)/spend3）；intro 8380/5kf/house PLAYERS_ROOF/street `[Z_01,Z_02,Z_22]` capacity10/chooseyourseeds/noDave；music grazetheroof loopOffset 3.999637188208617；background5 offsetX-220 offsetY0；seedBankSlots6；readySetPlant1830；mowerEntry550；15 盆 cols0..2 rows0..4（`dataaudit.out`）。
- **官方 5-3 fresh 双窗同值（800 行号）**：`:16-20` data v3/pool35/allowed/20waves/flags/intro/15盆；`:94` 真实 intro street 预览=`[Z_01x6, Z_02x2, Z_22x1] slots=9`（无 Z_05/Z_03/Z_21）；`:173` 到达 Chooser（pool35 含 KERNEL_PULT、无 COFFEE_BEAN、required6/cap10、3 列屋顶预置规则）；`:180` 真实指针选 6 卡（SUNFLOWER,WALL_NUT,TALL_NUT,PUMPKIN,KERNEL_PULT,FLOWER_POT）bank6/6 无 warning；`:249-314` 真实 KERNEL/BUTTER 抛射/命中 20/40/BYPASS flags13/ButterSplat/音效/`ApplyButter=400`/DrawButter；`:478/:534/:623/:628/:635` ladder carry→PLACING 51 或 chilled101→climb/shield/断头；`:639-646` R117 PLACING butter/IceTrap 目标修；`:650` SUMMARY。
- **M2/M1 边界回归**：R93 双窗 136/0（24 PNG）、R49 双窗 144/0 + VALUES 91/0 + digest `9C054AD5209480E2` len1068 同值（37 PNG）——只作 5-2/5-1 边界回归，未重开旧全量。
- **R117 diff 无数据改动**（§1 末）；因此 5-3 数据 / route / preview / Butter / Ladder 的正常路径本轮未见新的数据级 FAIL。**本轮唯一新 FAIL 是 §3 的冻结非 PLACING blend。**

## 5. 未跑 / 限制 / 未证（不写成 PASS）

- **未跑**：validate-data、golden、selftest、capability --check、完整 20 波自然通关、奖励/存档、音频听感；不把它们写成 PASS。Godot 全部 `--mute`。
- **新 FAIL 证据为仓外 scratch 真窗**（主仓 HEAD 的完整副本 + 独立 probe；不改主仓）。黄油通过生产同一 `IActorCombatBridge.ApplyButterToActor` 工程桥施加（与真实 BUTTER 抛射命中走同一个调用），**未在探针里等一颗自然 KERNEL 抛射落在 19t 窗口**；自然时序可达性由 5-3 池 + 真实路径 + R109/R112 的吃→梯路径给出。若 lead 要求，可在修后用自然 KERNEL 时序补强。
- 未动态穷举其它 frozen 状态（ice trap 走同源无条件 blend；本席用黄油即已证明类问题）；未重扫 4-1 前 / 第四大关旧全量；未动态覆盖 MindControlled×PLACING 等非首通路径。磁力×Z22、W5 finished replay 继续 deferred，未计 PASS/FAIL、未声称已修。
- 源 oracle 是逐 tick 按 `Reanimator.cpp:505-509` 的公式/时序断言（观测项目真实 `ReanimPlayer.MaxBlendCounter`、`HasActiveBlend`、`Cursor`、`AutoAdvance`），不是编译运行 PvZ-Portable。
- 本席只新增本报告；未改 production/test/data、未 commit（落盘时状态：并行席 MECH13 文件 `??`，本席新增本文件）。

## 6. 最终判定

**FAIL — W5-M3 第十三轮 数据 / 交互 / 预览席，审定 HEAD 8988fe3，首通范围：新 FAIL = 1（`W5-M3-R13-DATA-01`，中低；G2/G5），并已双窗真窗复现。**

依据：R117 目标修（PLACING 冻结 blend）经官方 94/0×2 + 归一 diff 0 + 本席新 seed 双窗真窗（k1=8…k9=0/k400=0/step450）复验成立；fresh 官方六跑全绿（M3 94/0×2、M2 136/0×2、M1 144/0×2 + VALUES91/0×2 + digest 同值）、Core 1993/0/0、dataaudit 20/0、gates PASS、build 0 warning/0 error；但 R117 的冻结 blend 补丁只覆盖 `State.LadderPlacing`，**冻结中的 WALK（StopEating→StartWalkAnim20）与 CLIMB（吃中梯到→BeginClimb）blend 仍 399t 停在19、解冻后重放18t**，源应每 100Hz 递减到 0（800×600 / 1280×720-Wide 逐字同，`R13D pass=30 fail=4`）。按 FIDELITY_GATES G2 打回修复；修后需重走三席独立验证。deferred 的磁力×Z22、W5 finished replay 未计 PASS/FAIL、未声称已修。本席只代表数据/交互/预览一审。
