# W5-M3 第十二轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m3-review12-data`（只读数据 / 交互 / 预览席；未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review12`。
> 项目 `D:\all\项目\PVZGodotZP`；审定代码 HEAD=`26fbe5476ee26dcbaa66953d09825a322a0d3289`（`26fbe54`，R116 第十一轮复审全修）。开工/落盘前 `git status --porcelain` 为空；本席只读 production/test/data，未 commit；仓内只新增本文件。仓外 scratch / 证据根=`D:\all\项目\DSH工作区`（下文未写全路径的相对此根）；本轮 scratch=`work\w5-m3-review12-data-r141`；原版对照根=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 范围：只验 **5-3 / 5-2 / 5-1 边界 / R116 近期改动**；**首通**范围。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8#11 明确 **deferred**；W5-M3 磁力×Z22 Ladder 按 §8#12 **deferred 到 W5-M4/开放 5-4 前**（不阻断 M3、不计 FAIL、不声称已修）。未重扫 4-1 之前或第四大关旧全量。
> 已读：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §0/§5/§8（及 §2 相关）；`docs\W5_M3_R105..R116.md`（R116、R115、R114 全文，R105–R113 标题/结论/相关段）；`docs\INDEPENDENT_W5_M3_REVIEW1..11_{DATA,MECH,VISUAL}_R141.md` 结论/FAIL 表（R11 DATA 全文）；`docs\INDEPENDENT_W5_M2_REVIEW15..17_*` 结论；源 `Zombie.cpp` 的 Update/UpdatePlaying/UpdateActions/UpdateLadder/UpdateReanim/UpdateAnimSpeed/ApplyAnimRate/IsMovingAtChilledSpeed/ApplyChill/ApplyButter/RemoveButter/DropHead/PlayZombieReanim 及 `Reanimator.cpp` / `Reanimator.h` Update/字段/帧映射；项目 `LadderComponent.cs` / `ActorInstance.cs` / `ActorSimulation.cs` / `ActorSprite.cs` / `PlantZombieActors.cs` / `PlantStackRules.cs` / `NightPlantComponents.cs` / `actors.json` / `5-3.json` 的 R116 相关段。

## 0. 结论（先给 lead）

**PASS — W5-M3 第十二轮 数据 / 交互 / 预览席（审定 HEAD 26fbe54，首通范围）：新 FAIL = 0。**

- **R11-DATA-01（chilled PLACING 忽略 0.5× 时钟）与 R11-DATA-02（暖态 float32 off-by-one）在 HEAD 26fbe54 的修复经本席独立复验成立。** 官方 fresh 双窗 R105 M3 各 **90 pass / 0 fail**（含 R116 新增 chilled-at-entry / mid-chill / chill-expiry 6 条），归一 90 条 PASS 行双窗 **diff=0**；本席独立 C# float32 oracle + 新 seed 动态复现：warm 3/3 都是 transition 后 **51 steps** 才 AddALadder（T0 animTime=.02，第 51 次 UpdateReanim 才 loop，下一 tick 才放梯）；chilled-at-entry 3/3 都是 **101 steps**（T0 .01、每 tick +.01）；逐 tick `LadderPlacingAnimTime/LoopReached/AnimTicks/ChilledTicks/ButteredCounter` 与源公式 oracle **完全相等，0 违例**（`dataprobe12.out:4-9`）。
- **fresh 官方六跑全绿（本席实跑）**：R105 M3 800×600 / 1280×720-Wide 各 **90/0**；R93 5-2 双窗各 **136/0**；R49 5-1 边界双窗各 **144/0**、`VALUES` 各 **91/0**、digest `9C054AD5209480E2` len1068 双窗同值；六跑 exit0/timedOut=False。Core 全量 **1992 passed / 0 failed / 0 skipped**；5-3 独立数据重算 **20 / 0**；build 0 warnings / 0 errors；CoordinateGate PASS（205 files）、LevelIdGate PASS（185 files）；`git diff --check HEAD`1 HEAD` exit0。
- **新角度（R11 与 R116 官方/Core 都未覆盖）本席仓外独立 Core 探针 `dataprobe12`：33 checks / 0 fail**（最终 `dataprobe12.out:36`）。覆盖：**Butter×PLACING**（KERNEL_PULT 黄油，5-3 首通自然可达）冻结 399 tick、第 400 tick 恢复；**Butter 后在 buttered 中施加 chill**（暖/冷/短 chill 到期）与 **Butter 中掉头（DropHead 清 butter）** 后断头时钟继续；**loop 到达 tick 但完成 tick 之前掉头/黄油**（不 AddALadder）；**有限 chill 中途到期**（D=1/20/30/60/100，5 个 schedule）；**loop tick 目标消失** 回 CARRYING；**新 seed 的暖态断头边界**。全部逐 tick 对 oracle `bad=0`。
- 5-3 数据 / route / 预览 / Butter / Ladder 正常路径官方 fresh 证据未见回归（§4）。R116 diff 只在 actors/presentation/probe/tests/docs 9 文件，**无 `src\Data` 改动**；dataaudit 输出确定性同前轮。
- 磁力×Z22 Ladder 与 W5 finished-adventure replay 继续 deferred，未计 PASS/FAIL、未声称已修；未重扫旧全量；未跑项见 §5，**本席只对数据/交互/预览席首通范围给 PASS**。

## 1. 本轮 fresh 实跑（HEAD 26fbe54，本席实跑）

| 检查 | 结果 | 证据（相对 DSH工作区）及 SHA256 / 大小 |
| --- | --- | --- |
| 新鲜构建（runner 内 `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly`，06.02 s） | exit0；0 warnings / 0 errors | `runs\w5r12data_r141_m3_800\build.log`，84 B，`A1C2688EB3CC3449614B7E15DEB73FD7E1FC163CEAECB111C237F6EED2EB43FA` |
| R105W5M3Probe 5-3 800×600（locale en，--mute，真窗） | exit0；**90 pass / 0 fail**；799 行；119864 B；5 PNG；8269 ms | `runs\w5r12data_r141_m3_800\run.log`，`B9B5EDEB47AE9693F4FB28A7E1555758D974837687B249D84EE77F09DEFFAA71`；SUMMARY 行 `:639` |
| R105W5M3Probe 5-3 1280×720-Wide（-NoBuild） | exit0；**90 / 0**；799 行；119860 B；5 PNG；8470 ms | `runs\w5r12data_r141_m3_1280\run.log`，`D2BD8A7A8B579C4C1C18F9345117A3BC66FDC4F576264CC8CBD529CF819D0D33`；SUMMARY `:639` |
| R93W5M2Probe 5-2 800×600（r13data locale-neutral runner） | exit0；**136 / 0**；3947 行；600162 B；24 PNG；46258 ms | `runs\w5r12data_r141_m2_800\run.log`，`1AFA20EABFF75C253D6EAEA196AA86778E48B234C84FB88CA5EC63103B981EE3`；SUMMARY `:3160` |
| R93W5M2Probe 5-2 1280×720-Wide | exit0；**136 / 0**；3953 行；601114 B；24 PNG；49053 ms | `runs\w5r12data_r141_m2_1280\run.log`，`734053F980173F7640A92ECB6266EEF3D5684D34F64AE18963544A3FD21C7E09`；SUMMARY `:3168` |
| R49W5M1Probe 5-1 边界 800×600 | exit0；**144 / 0**；`VALUES` 91/0；digest `9C054AD5209480E2` len1068；3083 行；430049 B；37 PNG；20978 ms | `runs\w5r12data_r141_m1_800\run.log`，`35EE356733E6587DA4540DA9DD2B6E5F3EEA4E934E734B400721DC160D81E7CD`；SUMMARY `:2414`，VALUES `:536`，DIGEST `:258/537` |
| R49W5M1Probe 5-1 边界 1280×720-Wide | exit0；**144 / 0**；`VALUES` 91/0；digest 同值；3080 行；430063 B；37 PNG；30291 ms | `runs\w5r12data_r141_m1_1280\run.log`，`70152D71D44816B6906F6D35434092C077A59D975A0FE64D298B3BC546672FF6`；SUMMARY `:2414`，VALUES `:536`，DIGEST `:258/537` |
| Core 全量 `dotnet test ... -c Debug --no-build --nologo` | exit0；**1992 passed / 0 failed / 0 skipped**；17 s | `work\w5-m3-review12-data-r141\core-full-tests.out`，334 B，`DBB3DA8F3A6D36097277B9C3BDD909C1602D74B665FA609D25FA59DE5B9C1CB0` |
| 5-3 独立数据重算（review7 `dataaudit.ps1` 原样 fresh；scratch 副本 SHA `6413C47FDBAAB3E9F75FE23ECB0BBD46927799BE4B60F72E4724CD63460A2490`） | exit0；**good=20 bad=0** | `work\w5-m3-review12-data-r141\dataaudit.out`，1158 B，`D9ED53445A2773BF4D568DA005A48ED3E4D2E9FE19D5EBAC4BC5E5B6728BC15A`；SUMMARY `:21` |
| 静态门禁 | CoordinateGate PASS（205 files）；LevelIdGate PASS（185 files） | `...\coordinategate.out` 110 B `8DBEC905EE1A9E4B4E4148A561EBEA7942F9AF18B0DE1EA97AFE52043AB8A42F`；`...\levelidgate.out` 148 B `76579964643719C87F33821A6738B909D36AC0159D6234904D00A51D5F59D955` |
| **本轮新角度** 仓外独立 Core scratch `dataprobe12` | exit0；**pass=33 fail=0** | `work\w5-m3-review12-data-r141\dataprobe12.out`，6764 B，`86CCBD9673E03FC0EB0B755527045D4D6082F7F7C876911664B849CFE1280E7A`，36 行；`Program.cs` 29166 B `87F0E46E03EC2A1726F7455FB58275153B1CA2C19E20DB21DF07023A89900848`；`dataprobe12.csproj` 489 B `928AB0D6D9FF45587D8775C0E8E5238312AC663593A13180A20E5DBBF630E675` |
| 工具 / diff | `run-official.ps1` 1701 B `6A9597CF46EB6315736D8E8B4DA17E10A5133AAD61B933C8DB9365C4ACF8C827`；`git diff --check HEAD`1 HEAD` exit0；`git status --porcelain` 空 | `work\w5-m3-review12-data-r141\run-official.ps1` |

运行命令（cwd `D:\all\项目\DSH工作区`）：

```powershell
pwsh -NoProfile -File work\w5-m3-review12-data-r141\run-official.ps1
# 内部依次：
# r142-chooser-rerun.ps1 -Tag w5r12data_r141_m3_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
# r142-chooser-rerun.ps1 -Tag w5r12data_r141_m3_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
# r142-chooser-rerun-r13data.ps1 -Tag w5r12data_r141_m2_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
# r142-chooser-rerun-r13data.ps1 -Tag w5r12data_r141_m2_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
# r142-chooser-rerun.ps1 -Tag w5r12data_r141_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
# r142-chooser-rerun.ps1 -Tag w5r12data_r141_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo
pwsh -NoProfile -File work\w5-m3-review12-data-r141\dataaudit.ps1
dotnet run --project work\w5-m3-review12-data-r141\dataprobe12\dataprobe12.csproj -c Debug --nologo
pwsh tools\fidelity\CoordinateGate.ps1
pwsh tools\fidelity\LevelIdGate.ps1
```

说明：M3 双窗 90 条 PASS 行按 tag/路径/`visible=800x600` vs `visible=1066x600`/`wide` 归一后 **count 90/90、diff 0**（本席实算）。M1 双窗 `VALUES` 同值：`potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；`DIGEST battle=9C054AD5209480E2 len=1068` 双窗同。5-2 用 locale-neutral 副本 runner（与默认 runner 仅少 `--locale/--lang` 两条 CLI 覆盖，R13–R17 同口径；R93 内含 CN 段）。

## 2. R11-DATA-01 / R11-DATA-02 的 R116 修复：本席独立复验成立

### 2.1 源精确时序（复核，行号基于源快照）

- `Zombie.cpp:4085`：进入 `PHASE_LADDER_PLACING` 时 `PlayZombieReanim("anim_placeladder", REANIM_PLAY_ONCE_AND_HOLD, 10, 24.0f)`；`:2898-2910` 设 `mOriginalAnimRate` 并立刻 `UpdateAnimSpeed()`；`:6649-6702` 对 `ZombieNotWalking()`（包含 PLACING）走 `ApplyAnimRate(mOriginalAnimRate)`；`:6640-6646`：`mAnimRate = IsMovingAtChilledSpeed() ? rate*0.5f : rate`，而 `:6596-6598` 即 `mChilledCounter>0`。故 chilled 进 PLACING 的首次 UpdateReanim 已是 **12fps**。
- `Reanimator.h:55` `constexpr const double SECONDS_PER_UPDATE = 0.01f`；`:195-206` `mAnimTime/mAnimRate` 是 float、`mLoopCount` int32；`Reanimator.cpp:427-463`：`mAnimTime += SECONDS_PER_UPDATE * mAnimRate / mFrameCount`（double 表达式窄化回 float），`PLAY_ONCE_AND_HOLD` 在 `mAnimTime>=1.0f` 时置 `mLoopCount=1` 并 clamp 到 1.0。C# 按同一顺序逐步窄化：**warm #50=0.99999958<1、#51=1.0199996→1；chilled #100=0.99999934<1、#101=1.0099994→1**（本席 `dataprobe12.out:2-3` `FLOAT-ORACLE warmLoop=51 chilledLoop=101`）。
- Update 顺序：`Zombie::Update` `:4363` 先 `UpdatePlaying`（内含 `UpdateActions`→`:4506-4509` `UpdateLadder`；PLACING 分支 `:4088-4107` 先看 `aBodyReanim->mLoopCount > 0`），`:4400` 才 `UpdateReanim`。故 loop 到达的那个 tick 仅完成 `UpdateLadder` 的检查，**下一 tick** 才 AddALadder。`:4626-4633` 在 `UpdatePlaying` 顶端先 `mChilledCounter--`、到 0 时立刻 `UpdateAnimSpeed()` → 该 tick 的 UpdateReanim 已恢复暖速；`:7526-7544` `ApplyChill` 是 `max(aChillTime, mChilledCounter)` 后 `UpdateAnimSpeed()`。
- 源 `:6591-6594` `IsImmobilizied = mIceTrapCounter>0 || mButteredCounter>0`；`:4649-4657` 被削弱时跳过 `UpdateActions`；`:8524-8562` `ApplyButter` 尾 `UpdateAnimSpeed()` → `:6658-6662` `ApplyAnimRate(0)`（时钟冻住）；`:8493-8522` `RemoveButter` 尾 `UpdateAnimSpeed()`（到期 tick 即恢复当前 chill/warm 速率）；`:3514-3523` `DropHead` 若在 butter 中会 `mButteredCounter=0; UpdateAnimSpeed()`；`:4076-4077` `UpdateLadder` 对 `!mHasHead / mMindControlled / IsDeadOrDying` 早退（不消费 loop 完成）。
- 呈现帧：`Reanimator.cpp:916-923` `aAnimPosition = mFrameStart + mAnimTime * (mFrameCount - 1)` → `localFrame = animTime*(count-1)`（12 帧→0..11）。

### 2.2 项目 R116 实现与源逐条对应（读码）

- `src\Actors\LadderComponent.cs:260-273` `AdvancePlacingAnim`：`next = (float)((double)actor.LadderPlacingAnimTime + (double)0.01f * (double)animRate / (double)frames)`，`animRate = _spec.PlaceRateFps * (actor.ChilledTicks > 0 ? 0.5f : 1f)`（spec=24fps/12f，`actors.json:13909-13915`）；`next>=1` 置 `LadderPlacingLoopReached=true` 并 clamp 1.0，`LadderPlacingAnimTicks++` 最多到 loop 那次。`:167-175` 只有 `LadderPlacingLoopReached` 为真才走 AddALadder/DetachShield/BeginClimb（**下一 tick 完成**）；transition tick 在 `:233-250` 立即 `AdvancePlacingAnim(...false)` 一次（同 tick UpdateReanim #1）。`:155-164` `!IsAlive || Immobilized` 早退、HeadDropped/MindControlled 只推时钟不消费 loop。
- `src\Actors\ActorInstance.cs:428` `Immobilized => IceTrapTicks > 0 || ButteredCounter > 0`；`:434-448` 新增 float `LadderPlacingAnimTime`、bool `LadderPlacingLoopReached`；spawn / Mow / 盾破 reset 三处 `:721-725`、`:985-989`、`:1054-1058` 都清零。
- `src\Actors\ActorSimulation.cs:317-329`：先 `ButteredCounter--`、再 `ChilledTicks--`（顺序与源 `:4617-4641` 同为 top-of-UpdatePlaying），随后 `butterFrozen = ButteredCounter > 0` 跳过所有组件 Tick（等价源 `:4649` 的 `!IsImmobilizied()` 门，Immobilized 的 IceTrap 由 LadderComponent `:155` 早退覆盖）。`ApplyChill` `:1140-1145`、`ApplyButter` `:1150-1160` 设 400。
- 呈现：`src\Presentation\Actors\PlantZombieActors.cs:2276-2286` 改用 `Sprite.SeekTimedClipAtTime(ladderVisual.PlaceAnimation, State.LadderPlacingAnimTime, 10)`；`src\Presentation\Actors\ActorSprite.cs:1387-1410`：`localFrame = Math.Clamp(animTime,0,1)*(count-1)`，与源 GetFrameTime 的 (count−1) 区间映射一致；首 tick `.22` / `.11`、blend10→9、逐新 local frame StepBlendTick，loop 后 hold（不再用固定 24fps+elapsedTicks）。

### 2.3 官方 fresh 真窗（800×600 与 1280×720-Wide 同值，800 行号）

- `:481` **warm**：T0 `anim_placeladder cursor≈.22 blend10→9 remaining50 dX0`；T1 `.44/blend8`；loop 到 `update#51`（T50 placing state cursor11.0 blend0，rem0）；**下一 tick AddALadder → 51 placing states / transition+51 steps，placedAt=275**；`:478` carrying 后速度 `.7918842→.23656465`，`:534` shield 500→300→100→detach 仍 PASS。
- `:623` **chilled-at-entry**（bridge `ApplyChillToActor(6000,.4)`）：T0 `cursor=.11(not.22)/blend9/time=.01/animTicks1/rem50`；T1 `.22/blend8`；每 chilled tick ≈+.11；`loop at update#101`（T100 time1 cursor11 blend0 rem0）；**AddALadder at 101 steps**，placing states101，climb/shield0。
- `:628` **mid-chill**：6 次 warm update 后 animTicks6/rem45/time≈.12/cursor1.32/blend4；chill 后首 tick cursor1.43（Δ+.11，不是+.22）/blend3；loop（总 update#95）后 **step90 after chill** Add；last anim95/rem0。
- `:635` **chill20-after-transition expiry**：T0 warm .22/time.02/blend9；ApplyChill(20,.4) 后首 tick cursor.33（Δ.11）/blend8、**恰 19 个 chilled update 后恢复暖速**；loop update#60（pre-add cursor11 blend0 rem0 animTicks60）、**step60 Add**、climb/shield0。
- `:639` `R105M3 SUMMARY ... pass=90 fail=0`（两窗）；M3 双窗 PASS 行归一后 diff 0。

### 2.4 本席独立 Core 逐 tick oracle（新 seed，全部通过）

`Host12 : NullActorHost, IActorHost`（Roof，P_04 WALL_NUT at (2,0) x200 + Z_22 x330 row0，真实 `ActorSimulation.Step` / `ApplyChill` / `ApplyButter` / `ApplyDamage(BypassShield)`；生成 seed 全部为官方/前轮/官方测试未用的 `0xC12…` 段）。模型 `Model` 独立按源公式 float32 逐步算 `Time/Loop/Ticks/Chilled/Butter`（只在 Chilled>0 用 12fps；Butter>0 当 tick 不推时钟；loop 置位后的下一 tick 才完成）。每 Step 后对实际 `LadderPlacingAnimTime/LoopReached/AnimTicks/ChilledTicks/ButteredCounter` 与模型 **全等**，`bad=0`。

- A1–A3（`0xC12A0001/C12A0002/C12A0BAD`）：entry(anim=1,t=.02,rem=50)→**steps=51**，`bad=0`，ladder/climb true、shield0、LadderUseCol2（`dataprobe12.out:4-6`）。
- B1–B3（`0xC12B0001..3`，离场前 `ApplyChill(5000/6000/3500,.4)`；entry chilledTicks=4558/5551/3059）：entry(anim=1,t=.01,rem=50)→**steps=101**，`bad=0`（`:7-9`）。
- 逐 tick 相等覆盖 transition tick（T0）至 loop tick、loop 后下一 tick 的 AddALadder；说明 R11-DATA-01/02 两处修正确实落地且不是官方 pin 改了就算。

## 3. 新角度独立 Core 探针 — `dataprobe12` 33/0（`dataprobe12.out:1-36`）

本席刻意选 **R11 与 R116 官方/Core 未覆盖** 的 5-3 首通可达组合：
- 5-3 池 index5=`SNOW_PEA`（chill 自然可达）、index34=`KERNEL_PULT`（butter 自然可达，官方 `:253` 实弹 KERNEL20/BUTTER40、`:261` 实弹 butter 400t）；
- ladder targets 数据 `actors.json` `ladderTarget=true` 仅 P_04 WALL_NUT（:661）、P_24 TALL_NUT（:3025）、P_31 PUMPKIN（:3822），与源 `Zombie.cpp:6389-6406` 一致；`PlantStackRules.cs:301-310` 仅在 carrying/placing 时按该 flag+无梯过滤，与源同。

| 组 | 新角度 / case | 实跑关键值（全部 `bad=0`、逐 tick == oracle） |
| --- | --- | --- |
| C1–C5 | **有限 chill 在 PLACING 中途到期**（暖后 ApplyChill D=30/20/60/1/100，warm extra=0/1/7/0/20） | 例如 C1 extra0 D30：atChill anim1 t.02 → stepsAfterChill **65**、finalAnim65；C2 D20：→59/60；C3 D60：extra7 at t.15999998 → 73/80；C4 D1：t.02→51/51；C5 extra20 t.42000005 D100→60/80。`out:10-14` |
| D1–D5 | **Butter×PLACING**（暖/冷不同入口；含 extra48 接近 loop 的 t.9799996 anim49 rem2） | `ApplyButter` 返回 true、counter=400；**frozenTicks=399、freezeBad=False、resumedAt=400**（第 400 个 Step 恢复推进，与源 `:8493-8522` / `:6617-6629` 一致）；D1（warm extra4）：atButter t.099999994 anim5 rem46→stepsAfterButter 446；D2（extra0）450；D3（chill5000）493；D4（chill50）447；D5 402。冻结期 animTime/animTicks/rem/X 均不变、无梯、无 climb（`out:15-19`） |
| D6–D8 | **先 Butter 再在 buttered 中 ApplyChill**（D6 5000/D7 20/D8 1；extra2/2/0） | `chillAppliedWhileButtered=True`；D6 到期后仍冷 → stepsAfterChillCall 485；D7（20 在冻结期即到期）→438；D8（1）→440；全部到 ladder/climb/shield0（`out:20-22`）——验证源 ApplyChill/RemoveButter 各自的 UpdateAnimSpeed 顺序（项目每 tick 重读 ChilledTicks 等价） |
| E1–E2 | **loop 已到达（animTime=1）的当 tick 施加 Butter** | 到 loop 后 ApplyButter：**step400 才 AddALadder**（399 frozen + 第400 tick completion），`bad=0`（`out:25-26`）——源 `:4091` loop 分支在 `UpdateActions` 内，被 `:4649` 门挡 399 tick，到期 tick 才消费 |
| F1–F2 | **loop tick 后/完成 tick 前 HeadDropped**（暖/chilled-from-start） | loop at anim=51/101、此时仍 placing 且无梯；ApplyDamage(BypassShield) 后 30 tick：无梯无 climb、anim 恒 1.0、animTicks 恒 51/101、rem 不变（0/0）、X 恒（240.655/240.598）、全 live（hp 82/94）→ 源 `:4076-4077` 早退不消费 loop（`out:27-28`） |
| F3–F4 | **chilled + butter 中 HeadDropped → DropHead 清 butter** | buttered12tick 后 `chilledHit=4988 rem=47`；hit 后 `ButteredCounter==0/HeadDropped/LadderPlacing`（源 `:3519-3523` 清 butter）；此后时钟在 chilled 速率下继续：**firstLoopAfterHit=93、animAtLoop=97、finalAnim=97**、恒 1.0/无梯/placing；X/rem 冻结（`out:29-30`）。这是 R106 butter-clear × R115 断头冻结 × R116 chilled 时钟交叉，前轮未覆盖 |
| F5–F6 | **chilled-at-entry extra=0 立刻掉头**（新 seed `0xC12F0005/6`） | chilledAtHit 4557、rem50；firstLoopAfterHit=100 → **finalAnim=101**、t=1.0、bad0、无梯、placing、hp 52/7（`out:23-24`）——修后 chilled 时钟到 #101 而非 #51 |
| G0/G25/G50 | **暖态断头边界重验**（新 seed `0xC12A0101..3`，extra 0/25/50，含 extra50=loop 已到达 rem0 后断头） | `hitOk=True bad=0 badDraws=0 alive=70`（每 tick 恰 1 bleed draw）；最终 anim51/t1.0/placing true/无梯/climb false/X 恒、rem 冻结 50/25/0（`out:31-33`） |
| H1–H2 | **loop tick 时梯目标消失**（新 seed） | loop 到达 tick `LadderPlacingLoopReached` true 仍无梯；删 WALL_NUT 后下一 Step：placing false、**LadderCarrying true**、climb false、无梯、Phase=Walking（回退，不完成）→ 源 `:4098-4102`（`out:34-35`） |
| — | 汇总 | `PROBE12-SUMMARY pass=33 fail=0`（`out:36`） |

**透明记录（非产品 FAIL）**：`dataprobe12` 首跑 21/7；7 条全为本席探针断言错误——5 条把被 RunToCompletion 变异过的 `m.Chilled` / 在完成后才读的 z 字段与 D 比较，2 条把 chill 中间有 4 次 warm update 的 loop 总 ticks 硬写成 101（实际 97）。修正的是 scratch 的断言/日志，不是产品；之后 28/0，再加入 D6–D8/F5–F6 后最终 **33/0**。首跑 7 条对应的产品实际值（steps、bad=0、ladder/climb）当时已是正确。未把中间错误日志当证据。

## 4. 5-3 数据 / route / 预览 / Butter / Ladder 正常路径回归（fresh 官方）

- **数据重算 20/20**（`dataaudit.out`，原 dataaudit 原样）：schema3/index43/area5/sub3/cap.levelScene=true；roof rows5 playable0..4；allowed `ZOMBIE,CONEHEAD_ZOMBIE,LADDER_ZOMBIE`；pool 5-1=33 / 5-2=34 / 5-3=35、`pool[0..33]==5-2.pool`、`pool[34]=KERNEL_PULT`、distinct35、不含 COFFEE_BEAN；chooser cap10 required6；reward `COFFEE_BEAN` / next 5-4；20 波按 `Board.cpp:677-755` 重算 0 mismatch（base/flag/intro LADDER@10,19/final missing CONE after（4,2）/spend3）；intro8380/5kf/house `PLAYERS_ROOF` / street `[Z_01,Z_02,Z_22]` capacity10/chooseyourseeds/noDave；music `grazetheroof` / loopOffset3.999637188208617；background5 offsetX−220 offsetY0；seedBankSlots6；readySetPlant1830；mowerEntry550；15 盆 cols0..2 rows0..4。
- **官方 5-3 fresh（双窗同值，800 行号）**：`:16-20` data v3/pool35/allowed/20waves/flags/intro/15盆；only5-1/5-2/5-3 routed；`:94` **真实 intro street 预览**=`[Z_01x6,Z_02x2,Z_22x1] slots=9`（含 LADDER Z_22，仅真实 allowed/candidate 类型，无 Z_05/Z_03/Z_21）；`:173` 首次 5-3 真达 Chooser（pool35 有 KERNEL_PULT 无 COFFEE_BEAN、required6/cap10、3列屋顶预置规则）；`:180` 真实指针选 6（SUNFLOWER,WALL_NUT,TALL_NUT,PUMPKIN,KERNEL_PULT,FLOWER_POT）bank6/6 无 warning；`:249-261` 真实 KERNEL/BUTTER 弹道、命中 20/40、bypass LADDER/armor flags13、ButterSplat、音效 kernel_splat/butter、ApplyButter 400 冻结 399 tick X 不动到 0 后 Walker 恢复、DrawButter；`:478` / `:534` / `:623` / `:628` / `:635` ladder carry speed→placing 51 or chilled 101→climb/shield/断头等。
- **M2/M1 边界回归**：R93 双窗各 136/0（24 PNG）；R49 双窗各 144/0 + VALUES 91/0 + digest 同值（37 PNG）——只作 5-2/5-1 边界回归，未重开旧全量。
- **R116 diff 无数据改动**：`git diff --stat HEAD`1 HEAD` 9 files（ActorInstance.cs/LadderComponent.cs/ActorSprite.cs/PlantZombieActors.cs/R105W5M3Probe.cs/W5M3R115Tests.cs/W5M3R116Tests.cs + 2 docs；+451/−29）；无 `src\Data` 文件；`actors.json` ladder spec 仍 12f/24fps（`:13909-13915`）。

## 5. 未跑 / 限制 / 未证（不写成 PASS）

- **未跑**：validate-data、golden、selftest、capability --check、完整 20 波自然通关、奖励/存档、音频听感；不把它们写成 PASS。本轮只跑 §1 表列与命令；Godot runner 均 `--mute`，不作听感断言。
- **本席未另写真窗（Godot）新探针**：本轮新角度（butter×placing 等）证据为仓外 Core 状态（真实 ActorSimulation.Step/ApplyButter/ApplyDamage）+ 源公式/项目读码；真窗呈现仅用官方 fresh 的 R116 chilled/mid-chill/expiry 6 条 + warm 90/0 证据。没有直接读 chilled/butter 下的真实 `Sprite.Body.Cursor`；Core 时钟与官方真窗的 warm/chilled 光标映射（.22/.11 per tick、blend9→8…、末帧11）一致，故本席认为足以判定修复成立；若制作/视觉席还要更多真实窗口新角度，可另做。
- **源 float32 oracle 是逐步公式模拟（C# 窄化），不是编译运行 PvZ-Portable**；字段类型/表达式顺序来自 `Reanimator.h:55,195-206` 与 `Reanimator.cpp:434`。未改源。
- **未动态覆盖**：MindControlled×PLACING（Hypno_shroom 虽在 5-3 pool，但屋顶白天睡眠且 COFFEE_BEAN 不在 5-3 pool，首通不可自然唤醒；按 SCOPE 磁力×Z22 defer，不声称已修）；Ice-shroom `IceTrapTicks`×PLACING（同理 ICE_SHROOM 在池但首通白天不可用，本席只按源 `HitIceTrap/ApplyChill` 静态核对，未动态加 case）。两者都**不计 PASS/FAIL**。
- **deferred 未计**：W5 finished-adventure replay（WORLD5_SCOPE §8#11）、磁力×Z22 Ladder（§8#12 到 M4 前），未重扫 4-1 之前 / 第四大关旧全量；既有 pre-beat/IsEating 等旧 OBS 不重开。
- 本席仅新增本报告；production/test/data 未改、未 commit（`git status` 开工空；落盘前仍空；写本文件后仅新增本文件）。

## 6. 最终判定

**PASS — W5-M3 第十二轮 数据 / 交互 / 预览席，审定 HEAD 26fbe54，首通范围：新 FAIL = 0。** 依据：fresh 官方六跑全绿（M3 90/0×2、M2 136/0×2、M1 144/0×2 + VALUES91/0×2 + digest 同值）；Core 1992/0/0；dataaudit 20/0；gates PASS；build 0 warning/0 error；R11 两 DATA FAIL 的 R116 修复经独立 float32 oracle + 新 seed 逐 tick 复验成立（warm 51 / chilled 101 / mid-chill 90 / expiry 60 / headless hold 与官方真窗同值）；本席新角度 `dataprobe12` **33/0**（Butter×PLACING 399+1、butter→chill、loop tick 断头/黄油/目标消失、有限 chill 到期、新 seed 断头边界）。磁力×Z22 与 finished replay 继续 deferred，未计 PASS/FAIL、未声称已修；限制见 §5。本席只代表数据/交互/预览一审；最终发布仍按 FIDELITY_GATES §4 走三席独立验证。
