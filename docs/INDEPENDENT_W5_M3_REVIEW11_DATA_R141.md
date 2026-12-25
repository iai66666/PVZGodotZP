# W5-M3 第十一轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m3-review11-data`（只读数据 / 交互 / 预览席；未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review11`。
> 项目 `D:\all\项目\PVZGodotZP`；审定代码 HEAD=`e1176ba3e4ef1fe70d52f7ba346c482ca1336334`（`e1176ba`，R115 第十轮复审全修）。开工 `git status --porcelain` 为空；本席只读 production/test/data，未 commit；仓内只新增本文件。仓外 scratch / 证据根=`D:\all\项目\DSH工作区`（下文未写全路径的相对此根）；本轮 scratch=`work\w5-m3-review11-data-r141`；原版对照根=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 范围：只验 **5-3 / 5-2 / 5-1 边界 / R115 近期改动**；**首通**范围。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8#11 明确 **deferred**；W5-M3 磁力×Z22 Ladder 按 §8#12 **deferred 到 W5-M4/开放 5-4 前**（不阻断 M3、不计 FAIL、不声称已修）。未重扫 4-1 之前或第四大关旧全量。
> 已读：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §0/§2/§8；`docs\W5_M3_R105..R115.md`（R115/R114 全文，R105–R113 标题/结论与相关段）；`docs\INDEPENDENT_W5_M3_REVIEW1..10_{DATA,MECH,VISUAL}_R141.md` 结论/FAIL 表；`docs\INDEPENDENT_W5_M2_REVIEW15..17_*` 结论；源 `Zombie.cpp` 的 Update/UpdatePlaying/UpdateActions/UpdateLadder/DropHead/UpdateReanim/UpdateAnimSpeed/IsMovingAtChilledSpeed/ApplyAnimRate/ApplyChill/CanBeChilled/ApplyButter 相关段及 `Reanimator.cpp`/`Reanimator.h` 的 Update/字段；项目 `LadderComponent.cs`/`ActorInstance.cs`/`PlantZombieActors.cs`/`ActorDefinitions.cs`/`ActorSimulation.cs`/`LevelRuntime.Update.cs`/`ActorSceneBridge.cs`/`actors.json` 的 R115 相关段。

## 0. 结论（先给 lead）

**FAIL（本席 W5-M3 第十一轮数据 / 交互 / 预览，审定 HEAD e1176ba，首通范围）— 新 FAIL = 2：**

| 新 FAIL | 严重度 | 一句话 |
| --- | --- | --- |
| **W5-M3-R11-DATA-01** | 中（G2 状态/动画时钟、5-3 首通可达） | **Z_22 被寒冰减速（`ChilledTicks>0`）时，项目放梯仍按暖态 24fps / 50 tick 完成：`LadderComponent` 的 `_placementTicks=50` 与 R115 新增的 `LadderPlacingAnimTicks++` 都不看 `ChilledTicks`，presentation 也固定 `PlaceRateFps=24`；源 `ApplyAnimRate` 把 `anim_placeladder` 的 `mAnimRate` 改成 12fps，`UpdateLadder` 等到 `mLoopCount>0`（float32 下第 101 次 UpdateReanim、下一 tick）才 AddALadder。独立 Core：chill-from-start 两 seed 均 **50 steps** 就放梯/开爬（源应 **101**）；chill 中途 **45 steps**（源应 **90**）；R115 断头 chilled 路径断头后 **44 tick** 到 `LadderPlacingAnimTicks=50`/末帧（源应 **95 tick** 才到 mAnimTime≥1 hold）。 |
| **W5-M3-R11-DATA-02** | 低（1 tick；既有，非 R115 新引入） | **暖态正常放梯也比 PvZ-Portable 早 1 tick。** 源 `mAnimTime` 是 float、`SECONDS_PER_UPDATE` 是 `0.01f` 的 double；暖态 24fps/12f 每 tick 加 0.02，**50 次后 0.99999958 < 1（`mLoopCount` 仍 0）**，第 51 次才 1.0199996→clamp 1.0/`mLoopCount=1`；`UpdateLadder` 在 `UpdateReanim` 之前运行，须再下一 tick 才 AddALadder，即 transition 后应 **51 steps**。项目 `PlaceTicks=Ceiling(12*100/24)=50` 每 tick 减一 → 50 steps 就 AddALadder；官方探针也把 `placingTicks=50`/`placedAt=274` 当 PASS 值。 |

- **fresh 官方六跑全绿**：`R105W5M3Probe` 800×600 / 1280×720-Wide 各 **84 pass / 0 fail**；`R93W5M2Probe` 双窗各 **136 / 0**；`R49W5M1Probe` 双窗各 **144 / 0**、`VALUES` 各 **91 / 0**、digest 同 `9C054AD5209480E2` len1068；六跑 exit0/timedOut=False。84 条 M3 PASS 行归一（tag/wide/out/visible/window）后双窗 **0 差异**。
- **Core 全量 1986 passed / 0 failed / 0 skipped**（16 s）；5-3 独立数据重算 **20 / 0**（review7 `dataaudit.ps1` 原样 fresh）；CoordinateGate PASS（205 files）、LevelIdGate PASS（185 files）；build 0 errors；`git diff --check` exit0。
- **R115 的 R10-DATA-01 暖态修复本席独立复验成立**（§2）：4 个新 seed × 断头时点（transition 后 extra=0/1/48/49）经真实 `ActorSimulation.Step`+`ApplyDamage(BypassShield)`：`LadderPlacementTicks` 冻结 50/49/2/1，`LadderPlacingAnimTicks` 逐 tick→50，无 AddALadder/climb，X 恒定，Phase=Walking，每 tick 恰 1 bleed draw；不是只有官方一条 rem45 用例。**但该修复只在暖态对；见 §3 的 chilled 缺口。**
- 5-3 数据 / route / 预览 / Butter / Ladder 的正常（暖态）官方 fresh 证据未见回归（§5）；磁力×Z22 与 finished replay 继续 deferred，未计 PASS/FAIL。
- **官方六绿不能反证上述两条**：现有官方/Core 断言把 `LadderPlacementTicks==50` / `placingTicks==50` 当 oracle，且没有 chilled PLACING 用例；`W5M3R115Tests` 也只测暖态。§3/§4 用源码公式 + 独立 float32 oracle + 仓外 Core 动态复现给出反证。

## 1. 本轮 fresh 实跑（HEAD e1176ba，本席实跑）

| 检查 | 结果 | 证据（相对 DSH工作区）及 SHA256 / 大小 |
| --- | --- | --- |
| 新鲜构建（runner 执行 `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly`） | exit0；0 errors | `runs\w5r11data_r141_m3_800\build.log`，84 B，`095F5B0ACF222B07E15460673E9B3C7A9981FA2A39C82618F529E51DF7B9113A` |
| `R105W5M3Probe` 800×600（locale en，--mute，真窗） | exit0；**84 pass / 0 fail**；808 行；121012 B；5 PNG | `runs\w5r11data_r141_m3_800\run.log`，`73BFFA642E02965BFC4B18F5F41D846B699CBB02E14B30982F41608F49AF99B6` |
| `R105W5M3Probe` 1280×720-Wide（-NoBuild） | exit0；**84 / 0**；808 行；121008 B；5 PNG | `runs\w5r11data_r141_m3_1280\run.log`，`7A0102FFC8C598B28AFC972FF800C06E3CE101612FDA730078CD5F266F3FCA8D` |
| `R93W5M2Probe` 5-2 800×600（r13data locale-neutral runner） | exit0；**136 / 0**；3945 行；599775 B；24 PNG | `runs\w5r11data_r141_m2_800\run.log`，`63DF41658CFDC4F86739D70539B84C23FC6C3FFDD2A429C529FFD0ED5836C74F` |
| `R93W5M2Probe` 5-2 1280×720-Wide | exit0；**136 / 0**；3949 行；600343 B；24 PNG | `runs\w5r11data_r141_m2_1280\run.log`，`A52F8919A4F75A1975D1D6414347BFF5E4E1B24E41A6E00BDED038104A078891` |
| `R49W5M1Probe` 5-1 边界 800×600 | exit0；**144 / 0**；`VALUES` 91/0；digest `9C054AD5209480E2` len1068；3083 行；430049 B；37 PNG | `runs\w5r11data_r141_m1_800\run.log`，`D2F51A01EFD4B9FC1ED8E70A884248523DDF84CBB6F2411395134EBF06FCF695` |
| `R49W5M1Probe` 5-1 边界 1280×720-Wide | exit0；**144 / 0**；`VALUES` 91/0 同值；digest 同值；3080 行；430062 B；37 PNG | `runs\w5r11data_r141_m1_1280\run.log`，`9CD939D9F964F3563DD1C327134B91A78CDB9388E973886051D3628FED23B9D0` |
| Core 全量 `dotnet test ... -c Debug --no-build --nologo` | exit0；**1986 passed / 0 failed / 0 skipped**；16 s | `work\w5-m3-review11-data-r141\core-full-tests.out`，334 B，`8C7C2151DF36E80C4611F6B7D48998F05AEB78F71FAFDD0A59E4B7154B0D491E` |
| 5-3 独立数据重算（review7 `dataaudit.ps1` 原样 fresh；复制为 scratch `dataaudit.ps1`） | exit0；**good=20 bad=0** | `work\w5-m3-review11-data-r141\dataaudit.out`，1158 B，`D9ED53445A2773BF4D568DA005A48ED3E4D2E9FE19D5EBAC4BC5E5B6728BC15A` |
| 静态门禁 | CoordinateGate PASS（205 files）；LevelIdGate PASS（185 files） | `...\coordinategate.out` 110 B `8DBEC905EE1A9E4B4E4148A561EBEA7942F9AF18B0DE1EA97AFE52043AB8A42F`；`...\levelidgate.out` 148 B `76579964643719C87F33821A6738B909D36AC0159D6234904D00A51D5F59D955` |
| **本轮新角度** 仓外独立 Core scratch `dataprobe11` | exit0；**pass=9 fail=7**（7 条失败归属本报告 2 条根因：warm off-by-one ×2、chilled 放梯 ×5） | `work\w5-m3-review11-data-r141\dataprobe11.out`，5864 B，`B45E5FB50F55D95C7216B4FB12C3502D8B4760CADFB8538962BBD7A478018319`；`dataprobe11\Program.cs` 15752 B `C1E5F801CA9539D130CDE133E32A5159BE22D30F484AAF2960FAA73ED9CC8951`；`dataprobe11.csproj` 489 B `AA1F57AA521BE703BDD7EEDEE17A8FB66A7C994AC3DCB66CF7747B4CC03C07A1` |
| 工具脚本 / diff | `run-official.ps1` 1701 B `8ABDF08FC2E52E48B78AF83EB7F53344D0771271C4324F8D7233BCB60CF8D2D5`；`git diff --check HEAD~1 HEAD` exit0 | `work\w5-m3-review11-data-r141\run-official.ps1` |

运行命令（cwd `D:\all\项目\DSH工作区`）：

```powershell
pwsh -NoProfile -File work\w5-m3-review11-data-r141\run-official.ps1
# 内部依次：
# r142-chooser-rerun.ps1 -Tag w5r11data_r141_m3_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
# r142-chooser-rerun.ps1 -Tag w5r11data_r141_m3_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
# r142-chooser-rerun-r13data.ps1 -Tag w5r11data_r141_m2_800  -Locale en -Resolution 800x600  -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
# r142-chooser-rerun-r13data.ps1 -Tag w5r11data_r141_m2_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
# r142-chooser-rerun.ps1 -Tag w5r11data_r141_m1_800  -Locale en -Resolution 800x600  -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
# r142-chooser-rerun.ps1 -Tag w5r11data_r141_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo
pwsh -NoProfile -File work\w5-m3-review11-data-r141\dataaudit.ps1
dotnet run --project work\w5-m3-review11-data-r141\dataprobe11\dataprobe11.csproj -c Debug --nologo
pwsh tools\fidelity\CoordinateGate.ps1
pwsh tools\fidelity\LevelIdGate.ps1
```

说明：M1 双窗 `R49 VALUES ... pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True` 同值；`R49 DIGEST battle=9C054AD5209480E2 len=1068` 双窗同。M3 双窗全部 84 条 PASS 行（仅有 `visible=800x600` vs `visible=1066x600`、`wide`、tag/out 路径差异，归一后）逐条相同。R115 官方新增两行双窗同值，见 §2。

## 2. R115 的 R10-DATA-01 修复：**暖态**独立复验成立

R115 把放梯的呈现动画时钟与完成倒计时分开：`ActorInstance.LadderPlacingAnimTicks`（`ActorInstance.cs:434-439`；transition tick 置 1，见 `LadderComponent.cs:230`）。`PlantZombieActors.cs:2276-2287` 改为 `placeElapsed = State.LadderPlacingAnimTicks`、`SeekTimedClipFrame(..., PlaceRateFps, 10)`。`LadderComponent.Tick` 在 `LadderPlacing` 且 `HeadDropped || MindControlled` 时只递增动画 ticks（`:154-162`），不 decrement remaining、不加梯、不 climb → 暖态修正是正确的。

**官方 fresh（双窗同值，例如 `w5r11data_r141_m3_800\run.log`）**：
- `:618` `R105M3 PASS R115 placing-headless setup: live row2 PUMPKIN, no ladder at2,2, spawn fresh Z_22`
- `:620` `... entered=True rem0=45 anim0=6 hitState=True bad=False monotone=True remFinal=45 animFinal=50 placing=True hasLadder=False climb=False clipPre=anim_placeladder clipFinal=anim_placeladder cursorPre=1.32 cursorFinal=11 blendPre=4 blendFinal=0 x=270.77237->270.77237 shield0=500 health=43`

**本席独立 Core（`dataprobe11.out:5-8`；新 seed 前缀 0xB11，非 W5M3R115Tests 的 0xA1010001..3）**：场景为 `Host11 : NullActorHost`，Roof，`P_04 WALL_NUT` x200 row0 + `Z_22` x330 row0，真实 `ActorSimulation.Step` 至 `LadderPlacing`，再走 extra 个真实 placing tick，然后 `ActorSimulation.ApplyDamage(z, z.Health-100=400, Normal, host, DamageFlags.BypassShield)`→body500→100、HeadDropped=true/alive、shield仍500、LadderPlacing仍true。断头后连续 90 个真实 Step，逐 tick 断言（全部 0 违例）：

| tag | seed | hit after extra placing steps | hit 时 rem / anim | 断头后首次 anim=50 | 90tick 末（rem,anim,health） | 结果 |
| --- | --- | ---: | --- | ---: | --- | --- |
| W0 | `0xB1110001` | 0（transition tick 后立刻） | 50 / 1 | 49 | 50 / 50 / 49 | dead=0；bad=0；badDraws=0；无梯、无climb、X 恒 240.4873；alive 90 |
| W1 | `0xB1110002` | 1 | 49 / 2 | 48 | 49 / 50 / 70 | 同上（X 240.8288 恒定） |
| W48 | `0xB1110003` | 48 | 2 / 49 | 1 | 2 / 50 / 52 | 同上（X 240.4724 恒定） |
| W49 | `0xB1110004` | 49（剩 1 tick、anim已50） | 1 / 50 | 1（已50） | 1 / 50 / 37 | 同上（X 240.6515 恒定） |

- 四例共同满足：`LadderPlacementTicks` 断头后不变、`LadderPlacingAnimTicks=min(50, animHit+t)`、`LadderPlacing=true`、`HeadDropped=true`、`LadderClimbActive=false`、`HasLadderAt(2,0)=false`、`ComponentOwnsWalk=true`、`Phase=Walking`、每 tick 恰 1 次 host RNG draw（仅 bleed）、X 精确相等；`aliveTicks=90`（循环上限，不是死亡）。`dataprobe11.out:5-8` 四行原文含 `hitOk=True bad=0 badDraws=0 aliveTicks=90 ... hasLadder=False climb=False`。
- 暖态无伤对照：`dataprobe11.out:9` WC0 seed B1110010 transitionAge224 → `stepsAfterTransition=50 placingSteps=50 animEntry=1 animAtLastPlacing=50`，最终 hasLadder=True/climb=True；`:11` WC1 seed B1170001 transitionAge225 同。**这证明项目当前 50t 行为，但 50 对源是错的，见 §4。**

**结论：R115 对 R10-DATA-01 的暖态结构修复成立（HeadDropped 后完成冻结、动画 ticks 到 50、无梯无爬、只 bleed），没有回归 R114 的 normal placing pin。但它把「50 ticks」当作普适常量，未覆盖 `ChilledTicks>0` 的源 0.5× `mAnimRate`（§3）。**

## 3. 新 FAIL 详证 — W5-M3-R11-DATA-01：Z_22 寒冷时放梯时钟仍按暖态 24fps/50t，放梯早 51 tick、动画快 2×、R115 断头 hold 也提前到末帧

### 3.1 可达性（5-3 首通，非 deferred）

- **5-3 池包含 `SNOW_PEA`（index 5），`allowedZombies` 包含 `LADDER_ZOMBIE`**。实测 `src\Data\Levels\5-3.json` `seedBank.chooser.pool` 35 项 `SNOW_PEA=True index=5`、`allowed=ZOMBIE,CONEHEAD_ZOMBIE,LADDER_ZOMBIE`；coffee bean not in pool but not needed（Snow Pea 是 5-1 起已在池植物，屋顶与花盆正常可种）。`run.log:16-19` 官方 fresh 也确认 pool35/allowed/roof15盆/chooser 35候选。
- 命中接线是真实的：`src\Level\LevelRuntime.Update.cs:617-625` 对 `projectile.ChillTicks>0` 调 `combat.ApplyChillToActor(zombie.Handle, projectile.ChillTicks, projectile.ChillSpeedFactor)`；`src\Level\ActorSceneBridge.cs:1854-1864` 调 `ActorSimulation.ApplyChill(actor.State, ...)` 并 `SyncVisualFrame`。`NightPlantComponents.CanBeChilled`（`:232-236`）对 `Z_22` 返回 true（非 zamboni/bobsled、alive、非 GraveRising/Underground/OffGround/MindControlled）。
- 本席动态复现使用同一入口 `ActorSimulation.ApplyChill(z, 5000, 0.4f)`，返回 True；进入 PLACING 时 `z.ChilledTicks` 仍 4550/4559/4555/4551（见 `dataprobe11.out:13-19`），不是夹具伪造的 `ChilledTicks^=0`。
- **这是 5-3 首通内的 Snow Pea×Ladder 交互，不是 §8#12 的 Magnet×Z22 deferred 项**（后者才依赖 Coffee Bean/Hypno 类夜间植物；本项不涉及磁力）。

### 3.2 源：`ApplyAnimRate` 在 `mChilledCounter>0` 时把 `anim_placeladder` 的 mAnimRate 24→12；`UpdateLadder` 等 `mLoopCount>0`

- `Zombie.cpp:4085` 进 PLACING：`PlayZombieReanim("anim_placeladder", REANIM_PLAY_ONCE_AND_HOLD, 10, 24.0f)`。`PlayZombieReanim`（`:2898-2910`）设 `mOriginalAnimRate=24` 后**立即调用 `UpdateAnimSpeed()`**。
- `UpdateAnimSpeed`（`:6649-6702`）：非 immobilizied、非 eating 时，`ZombieNotWalking()`（含 `PHASE_LADDER_PLACING` `:3984`）走 `:6685-6688 ApplyAnimRate(mOriginalAnimRate)`。`ApplyAnimRate`（`:6640-6646`）是 `mAnimRate = IsMovingAtChilledSpeed() ? theAnimRate * 0.5f : theAnimRate`；`IsMovingAtChilledSpeed()`（`:6596-6598`）在 `mChilledCounter>0` 为 true。`ApplyChill`（`:7526-7544`）置 `mChilledCounter=max(1000/2000,...)` 并 `UpdateAnimSpeed()`。
- `UpdateReanim()`（`:5284-5389`）无论无头/PLACING 都 `aBodyReanim->Update()`；`Reanimation::Update()`（`Reanimator.cpp:427-463`）执行 `mAnimTime += SECONDS_PER_UPDATE * mAnimRate / mFrameCount`（`Reanimator.h:55` `constexpr const double SECONDS_PER_UPDATE = 0.01f`；`Reanimator.h:195-206` `mAnimTime/mAnimRate` 为 float、`mLoopCount` int32）。到 `mAnimTime>=1` 的 PLAY_ONCE_AND_HOLD 分支置 `mLoopCount=1` 并 clamp `mAnimTime=1.0`。
- `UpdateLadder` 在 `UpdateActions` 内、`UpdateReanim` **之前**运行（`Zombie::Update:4363-4400`，`UpdateActions:4506-4509`）；PLACING 分支 `:4090-4101` 先查 `aBodyReanim->mLoopCount > 0` 才 FindPlantTarget/AddALadder。**所以放梯发生在 loopCount 被置位的下一个 tick；chill 时 loopCount 需到第 101 次 UpdateReanim（float32）才置位 → transition 后 101 steps 才 AddALadder，不是 50。**

**float32 精确时序（本席 `dataprobe11` C# 逐次 `(float)((double)t + (double)0.01f*(double)rate/(double)12)`，与 C++ 表达式顺序一致；`dataprobe11.out:2-3`）**：

| 状态 | 首次 `mAnimTime>=1` 的 UpdateReanim 次数 | 值 | 进入 PLACING 后（含 transition tick 的 #1）第几 tick 执行 AddALadder |
| --- | ---: | --- | ---: |
| 暖态 rate24 | 51 | #50=0.99999958<1；#51=1.0199996→clamp1.0 | **51** |
| chill rate12 | 101 | #100=0.99999934<1；#101=1.0099994→clamp1.0 | **101** |
| 先暖 6 update 再 chill | 再加 89 次 | 6 warm mAnimTime=0.11999999；+89×.01 到 1 | **90 steps after chill**（总 6+89 updates 后下一 tick） |
| chill from start，6 update 时断头 | 断头后再 95 次 | 6 chilled=.059999995；+95×.01 到1.0（hold） | 断头后 **95 ticks** 到最终帧（不放梯） |

（C# 用 IEEE-754 float32 逐次窄化；与 `Reanimator.h` 的 float 字段/ double 常量/ `Reanimator.cpp:434` 的赋值一致。未编译运行 C++ 二进制；oracle 仅由源公式/类型逐步计算。）

### 3.3 项目：无 `ChilledTicks` 的固定 50t 时钟

- `src\Data\GameData\actors.json:13909-13915`：`placeFrameCount=12, placeRateFps=24`；`src\Actors\ActorDefinitions.cs:1850` `LadderDefinition.PlaceTicks => Ceiling(PlaceFrameCount*100/PlaceRateFps)=50`。`LadderComponent.cs:101,106` 构造时固定 `_placementTicks=PlaceTicks`。
- `LadderComponent.cs:149-170`：`if (actor.LadderPlacing) { if (!IsAlive || Immobilized) return; if (HeadDropped || MindControlled) { ... anim++ ; return; } ComponentOwnsWalk=true; LadderPlacementTicks--; if (>0) { anim++; return; } /* AddALadder/DetachShield/BeginClimb */ }`。`ChilledTicks` 在这段完全没有参与；`Immobilized` 只含 `IceTrapTicks>0 || ButteredCounter>0`（`ActorInstance.cs:428`），**不含 `ChilledTicks`**。`ActorSimulation.Step` 只在 `:319-320` 递减 `ChilledTicks`，未把它接到梯时钟。
- R115 新增的 `LadderPlacingAnimTicks++`（`:161,168`）也是无条件的每 tick +1，上限 50；`LadderPlacingAnimTicks=1` 在 `:230`。它数的是「UpdateReanim 调用次数」而非源 `mAnimTime` 的 float 累积；**即使按暖态假设有 50 次调用，chilled 的 50 次只到 mAnimTime≈0.50，远未 loopCount=1**。
- presentation `PlantZombieActors.cs:2273-2287`：`var placeElapsed = Max(0, State.LadderPlacingAnimTicks);` 然后 `SeekTimedClipFrame(..., State.Definition.Ladder.PlaceRateFps /*24*/, 10)`。`ActorSprite.SeekTimedClipFrame`（`:1352-1379`）按 `elapsed*rateFps/100*(count-1)/count` 算 localFrame，无 chilled 因子。**warm 官方实测 elapsed6→cursor1.32、elapsed50→11.0；chilled 时 elapsed 仍逐 tick 增1 → cursor 仍 24fps 走，源应 12fps。**
- 正常（warm）路径的例子：`LadderComponent.cs:165` 从 remaining50 每 tick--；项目第 50 次 Step 就把 remaining 由1→0→AddALadder/DetachShield/BeginClimb/清 LadderPlacing；R115 没有改变这一完成路径（§2 对照）。chilled 时它同样 50 步就完成。

### 3.4 本席 fresh 独立 Core 动态复现（`dataprobe11.out:13-19`）

`Host11 : NullActorHost`，Roof，与 §2 同场景，真实 `ActorSimulation.Step`/`ApplyDamage`；仅调用项目公开 `ActorSimulation.ApplyChill(z, 5000, 0.4f)`：

| case | seed | 设置 / 进入 PLACING 时 | 项目实际 | 源应（float32 §3.2） |
| --- | --- | --- | --- | --- |
| C1 `CHILL-START-PLACE` | `0xB1170001` | 出生后立即 chill；entryAge450，ChilledTicks4550；entry rem50,anim1 | transition 后 **50 steps** AddALadder + climb=True（`placingSteps=50`、animAtLastPlacing50、remAtLast1、hasLadder=True）；同 seed warm 对照也50 | **101 steps**；项目 add 时源 mAnimTime≈0.50、mLoopCount0、仍 PLACING；早 **51 ticks** |
| C2 `CHILL-START-PLACE` | `0xB1170002` | 出生后立即 chill；entryAge441，ChilledTicks4559；entry rem50,anim1 | **50 steps** AddALadder + climb=True；同 seed warm 对照50 | **101 steps**（同上，早51） |
| C3 `CHILL-MID-PLACE` | `0xB1170003` | 暖态走5个额外 placing tick（rem45,anim6），然后 `ApplyChill` 返回 True | 再 **45 steps** 就 AddALadder + climb=True，animAtLastPlacing50 | 暖6次 mAnimTime=0.11999999；chill 后第一次>=1 在再89次 update → 下一 tick add = **90 steps after chill**；项目 add(45) 时源 mAnimTime=0.56999975、仍 PLACING |
| C4 `CHILL-HEAD-DROP` | `0xB1170004` | 出生即 chill；先到 PLACING，再走5 tick（rem45,anim6,chilled4555），然后 BypassShield 400 → body500→100/HeadDropped/alive | 断头后 **44 tick** `LadderPlacingAnimTicks=50`（末帧），placement 仍 frozen（rem45,placingTrue）、无梯无climb、X 恒 240.6887、alive130、bad=0 badDraws=0；source 同期 mAnimTime≈0.4999998 | chilled 从 start，第6次 update 后 mAnimTime=0.059999995；再 +0.01/tick，**95 tick 后**才>=1.0 hold（此后放梯仍被 !mHasHead 挡住）；项目提前 **51 ticks** 到末帧 |
| C5 `CHILL-HEAD-DROP` | `0xB1170005` | 同 C4；chilled4551；rem45,anim6 | 断头后 **44 tick** anim=50；placement frozen/无梯/无climb、X 恒 240.8898、alive130、bad=0 badDraws=0 | **95 tick** 才 final hold；提前51 |

- 项目输出原文：`dataprobe11.out:13`（C1）`... ACTUAL stepsAfterTransition=50 placingSteps=50 animAtLastPlacing=50 remAtLast=1 hasLadder=True climb=True | SOURCE chilled ApplyAnimRate(24*0.5=12): 12f clip at 12fps needs update #101 for mLoopCount=1 ... expected steps=101 ... project is 51 ticks early ...`；`:17`（C3）`... warmPlaceProgress(rem=45,anim=6) applied=True ACTUAL stepsAfterChillToLadder=45 ... expected 90 steps ...`；`:18-19`（C4/C5）`... firstAnim50AfterHit=44 ... SOURCE ... only after 95 more ticks ... not 44 ...`。
- 同 seed warm 对照 `:14/:16` 仍然 50t，说明差异来自 chill，不是 seed 或场景差异；`W5M3R115Tests` 的 3 个 seed（0xA1010001..3）全部未设 `ChilledTicks`。

### 3.5 影响 / 修复方向

- **交互影响**：5-3 首通任何被 Snow Pea 命中的 Z_22，在 PLACING 的 50 tick 窗口内若仍 chilled，会提前约一倍完成：项目第 50 步 AddALadder/清盾/BeginClimb；源需第 101 步（剩余 50 tick 后源还在 anim_placeladder 中段、仍无梯、未清盾）。`ChilledTicks` 持续 1000 ticks（SnowPea 一次），远长于放梯窗，且 5-3 池 index5 可种 → 不是偶发边界。
- **动画影响**：源 chilled 的 `anim_placeladder` 以 12fps（24×0.5）推进，项目以 24fps 推进；R115 新加的 `LadderPlacingAnimTicks` 仍逐 tick 1 格，所以不仅暖态预期要改成 float 的 101，若直接改完成计时也须让 presentation 使用 chilled 的 `mAnimRate=12`（或等价实际 mAnimTime），否则仍是半程就到末帧。R115 断头 chilled 路径同样受影响（C4/C5）。
- 建议修复方向（仅建议，未改）：把放梯完成与呈现都建立在有符号的源动画时钟上（`ApplyAnimRate`：`ChilledTicks>0 → 24*.5=12`），按 `Reanimation::Update` 的 float32 累积到>=1 再等下一 tick AddALadder；R115 的 headless hold 也用同一 chilled-rate 时钟推进，不能固定每 tick 1 个 warm 帧/上限 50。
- 与 R10-DATA-01 的关系：R115 确实修了暖态「断头后计数冻结导致 anim 永远停在中断帧」；但把 elapsed 定义成「调用次数」后没有对照源 rate 的 0.5×；这是**新角度**（前 10 轮与 R105/R115 官方均无 chilled Ladder 放梯断言），不是对旧 R114 修复的否认。

## 4. 新 FAIL 详证 — W5-M3-R11-DATA-02：暖态放梯完成也早 1 tick（源 float32 累积 51 次，项目 PlaceTicks=50）

### 4.1 源精确序列（无 chill）

- `Reanimator.h:55` `constexpr const double SECONDS_PER_UPDATE = 0.01f;`（double 值为 0.009999999776482582）；`Reanimator.h:195-206` `mAnimTime`/`mAnimRate` float、`mLoopCount` int32；`Reanimator.cpp:434` `mAnimTime += SECONDS_PER_UPDATE * mAnimRate / mFrameCount;` 为 double 表达式后窄化回 float。`anim_placeladder` 12f、rate24 → 每次 +=0.019999999552965164。
- **50 次（含 transition tick 的 #1）之后 mAnimTime=`0.99999958f`（<1.0f）**，PLAY_ONCE_AND_HOLD 不置 loopCount。**第 51 次**后 `1.0199996≥1` → 分支置 `mLoopCount=1` 并 clamp `mAnimTime=1.0`。
- `Zombie::Update` 的调用顺序：`UpdatePlaying`（内含 `UpdateActions→UpdateLadder`）在 `:4363`，`UpdateReanim` 在 `:4400` 之后。故第 51 次更新所在的 tick（T50，相对 T0 再过50步）`UpdateLadder` 仍见 loopCount0；**再下一 tick T51（transition 后 51 steps）才 AddALadder**。项目现在 T50 就 Add。
- `dataprobe11.out:2-3` 的 FLOAT-ORACLE 原文：`warm24 updatesToLoop=51 t50=0.9999996 t51=1.0199996`；`SOURCE-FLOAT-ORACLE ... warmLoop=51 ...`。C# 使用 `(float)((double)t + (double)0.01f*(double)rate/12)` 逐步窄化；与源类型/运算顺序相同。

### 4.2 项目与官方：把 50 当源真值

- `ActorDefinitions.cs:1850` `PlaceTicks => Ceiling(PlaceFrameCount*100/PlaceRateFps)` = `Ceiling(50)=50`（整数算术忽略 float 累积；项目 `actors.json:13919` evidence 也写 `12 frames=>50 ticks`）。`LadderComponent.cs:165` 每 tick `LadderPlacementTicks--`，从 transition 的50开始，T49 后为1，T50 到0 → AddALadder。`LadderPlacingAnimTicks` 在 `:230` 置1、`:161/168` 上限50；presentation 在 elapsed 50 时到 cursor11.0。
- 官方 fresh 两窗（同值）：`w5r11data_r141_m3_800\run.log:480` `... enters PLACING (anim_placeladder 50t), then AddALadder ... placingTicks=50 placedAt=274 ...`；`:481` `... last placing tick cursor11.0(末帧) ... remaining=1; 50 placing states/AddALadder tick unchanged | ... placingTicks=50 placedAt=274`；`:478` `... placedAt=274`。这些断言把 50 当 PASS 条件，**因此官方 84/0 不是 51 的反证**。
- 本席独立 Core 两 warm 对照：`dataprobe11.out:9-12` WC0（seed 0xB1110010，transitionAge224）与 WC1（0xB1170001，transitionAge225）：`ACTUAL AddALadder 50 steps after transition (50 placing-state ticks); SOURCE float32 Reanimation::Update: warm anim_placeladder reaches mAnimTime>=1 / mLoopCount=1 on update #51 (value=1.0199996), UpdateLadder sees it next tick => AddALadder expected 51 steps after transition; actual 50 is 1 tick early (after 50 updates mAnimTime=0.9999996 < 1)`。同 seed warm 的 `placingStates` 项目 T0..T49 共50，源应按 T0..T50 共51（T50 仍 placing，T51 Add）。
- **这就是为什么 R115 暖态边界复验（§2）只能证明「相对于项目自身50t期望没问题」，不能证明 50 本身是源真值；R115 文档自己写「50 updates to loopCount1」是算术近似，float32 需51次。**
- 严重度：低（1 tick，1/50 的动画/完成偏移，非永久冻结）；但按 FIDELITY_GATES G2「逐 tick 原版常量/函数」属产品级可复现差异，且项目/Source 对比可用明确 float32 公式复现；非 R115 引入，最早 R105 的 `PlaceTicks`/官方 pin 就有，前 10 轮未发现。

## 5. 5-3 数据 / route / 预览 / Butter / Ladder 正常路径回归（官方 fresh）

- **数据重算 20/20**（`dataaudit.out`，原 `dataaudit.ps1` 原样）：schema3/index43/area5/sub3/cap.levelScene=true；roof rows5 playable0..4；allowed `ZOMBIE,CONEHEAD_ZOMBIE,LADDER_ZOMBIE`；pool 5-1=33 / 5-2=34 / 5-3=35、`pool[0..33]==5-2.pool`、`pool[34]=KERNEL_PULT`、distinct35、不含 COFFEE_BEAN；chooser cap10 required6；reward `COFFEE_BEAN`/next5-4；20 波按 `Board.cpp:677-755` 重算 0 mismatch（base/flag/intro LADDER@10,19/final missing CONE after（4,2）/spend3）；intro8380/5kf/house `PLAYERS_ROOF`/street `[Z_01,Z_02,Z_22]` capacity10/chooseyourseeds/noDave；music `grazetheroof`/loopOffset `3.999637188208617`；background5 offsetX−220 offsetY0；seedBankSlots6；readySetPlant1830；mowerEntry550；15 盆 cols0..2 rows0..4（官方 `:19`）。
- **官方 5-3 fresh（800/1280 同号同值，800 行号）**：`:16-19` data v3/pool35/allowed/20waves/flags/intro/15盆；`:24` Z_22 body500 armor LADDER shield500/type3、components `[health,armor,ladder,walker]`、reanim `anim_ladderwalk/anim_walk/anim_placeladder12f`、targets `[WALL_NUT,TALL_NUT,PUMPKIN]`、R106 damageStates；`:23` ButterSplat 30t；`:253` 实际 lobbed 命中 KERNEL20/BUTTER40、both bypass LADDER/armor flags13、ButterSplat particle；`:474` ladder target setup（WALL_NUT/TALL_NUT/PUMPKIN/SUNFLOWER）；`:478` carrying spawn speed .7918842 → afterDetachSpeed .23656465；`:480` carrying 走/PLACING50t/AddALadder(2,0)/shield0/useCol2/climb；`:481` R114 T0 cursor.22→T1 .44→last11.0/blend0/remaining1；`:523-577`（R106–R113 的 shield/carrying/eat/ladder 过渡仍 PASS，84 条内）；`:618/:620` R115 warm 修复如 §2。**这些正常 warm 断言全 PASS，未发现新的数据/Butter/route 回归。**
- M2 双窗136/0、M1双窗144/0+VALUES91/0+digest同值只作 5-2/5-1 边界回归（§1），未重开旧全量。
- R115 diff（`git show --stat`）仅改 `ActorInstance.cs`/`LadderComponent.cs`/`PlantZombieActors.cs`/`src\Dev\R105W5M3Probe.cs`/`tests\...\W5M3R115Tests.cs`/docs；无 `src\Data` 文件；数据面 PASS 不变。

## 6. OBS / 限制 / 未跑项（不计新 FAIL 以外）

- **未跑**：validate-data / golden / selftest / capability / 完整 20 波自然通关 / 奖励存档 / 音频听感；不把它们写成 PASS。本轮只跑 §1 表列与命令。
- **未另写 chilled 真窗探针**：本席对 chilled 的判定证据为仓外 Core 状态（完成 tick、anim ticks）＋源码/项目静态公式；presentation cursor 的 24fps 公式由项目代码 `PlantZombieActors.cs:2283-2285` 与官方 warm 关系（elapsed6→1.32、50→11.0）确认。未直接读出 chilled 下真实 `Body.Cursor`；Core 的 50 vs 101 / 90 / 95 已足以判产品级 FAIL。建议制作/视觉席在修复后补 true-window chilled 探针。
- **源 float32 oracle 是逐步模拟，不是编译运行 PvZ-Portable**：用 C# IEEE-754 float32 严格按 `Reanimator.h:55,195-206` 与 `Reanimator.cpp:434` 的运算顺序；未改源。若制作有不同编译语义，需给出实际 C++ 运行证据；但字段类型/表达式顺序是源直接事实。
- **未动态覆盖**：`MindControlled`/黄油/冰冻中的 PLACING（R115 也加了 MindControlled 分支；5-3 首通无咖啡豆/催眠自然可达，磁力×Z22 defer 不计 FAIL）；W5 finished-adventure replay、磁力×Z22 Ladder 继续 deferred，未计 PASS/FAIL、未声称已修。既有 pre-beat pose/IsEating 等 OBS 不重开。
- **未重扫** 4-1 之前 / 第四大关旧全量；未用旧席数字代替本轮 fresh 证据（§1 全部本轮实跑）。
- 本席仅新增本报告；production/test/data 未改、未 commit；仓外 scratch 仅为只读审计探针/输出。

## 7. 最终判定

**FAIL — W5-M3 第十一轮数据 / 交互 / 预览席，审定 HEAD e1176ba，首通范围：新 FAIL = 2（`W5-M3-R11-DATA-01` 中；`W5-M3-R11-DATA-02` 低）。** 官方 fresh 六跑全绿（M3 84/0×2、M2 136/0×2、M1 144/0×2 + VALUES91/0 + digest 同）、Core1986/0、dataaudit20/0、gates PASS、build 0 error 都成立；**R115 对 R10-DATA-01 的暖态断头修复经本席 4 个新 seed×边界 Core 复验成立**，但：

1. **`W5-M3-R11-DATA-01`：5-3 首通 Snow Pea 可自然造成的 chilled Z_22 在 PLACING 仍按暖态 24fps/50t**：源 `ApplyAnimRate` 在 `mChilledCounter>0` 把 `anim_placeladder` 24→12fps，`UpdateLadder` 等 float32 第101次 UpdateReanim 后才在下一 tick AddALadder；项目 `LadderComponent` 的 `_placementTicks=50` 与 R115 `LadderPlacingAnimTicks++` 不看 chill、presentation 固定24fps → 提前51 tick 放梯/开爬，动画快2×，R115 headless hold 也提前51 tick到末帧（44 vs95）。两 chill-from-start seed、一 mid-chill、两 chilled+断头 seed 动态复现；同 seed warm 对照仍50。
2. **`W5-M3-R11-DATA-02`：暖态 AddALadder 也早1 tick**：源 float32 50次 mAnimTime=0.99999958<1、第51次才 loopCount=1、下一 tick 才 AddALadder（transition后51 steps）；项目 `PlaceTicks=Ceiling(12*100/24)=50` 与官方断言把50当源真值。此条为既有低严重度边界、非 R115 引入，前10轮未发现。

按 `FIDELITY_GATES.md` §4，任一产品 FAIL 即打回修复并重做三遍独立验证；本轮不可发布。磁力×Z22 与 W5 finished replay 仍 deferred，未计 PASS/FAIL。本席未改 production/test/data、未 commit；仓内只新增本文件。
