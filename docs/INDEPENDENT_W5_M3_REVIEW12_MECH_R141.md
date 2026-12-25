# W5-M3 第十二轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m3-review12-mech`（只读机制 / 音频席；未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review12`。
> 项目 `D:\all\项目\PVZGodotZP`；审定代码 HEAD=`26fbe5476ee26dcbaa66953d09825a322a0d3289`（`26fbe54`，W5-M3 R116 第十一轮复审全修）。开工 `git status --porcelain` 为空；本席未改 production/test/data、未 commit；仓内只新增本文件。
> 范围：只验 5-3 / 5-2 / 5-1 与近期改动；**首通**范围。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8#11 明确 deferred；W5-M3 磁力×Z22 Ladder 按 §8#12 deferred 到 M4 前（不阻断 M3、不计 PASS/FAIL、不声称已修）。未重扫 4-1 之前或第四大关旧全量。
> 原版路径：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。证据根：`D:\all\项目\DSH工作区`（下文无盘符的 `work/`、`runs/` 相对此根）。本轮 scratch=`work\w5-m3-review12-mech-r141`。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第十二轮机制 / 音频席（HEAD 26fbe54，首通范围）：新 FAIL = 1，`W5-M3-R12-MECH-01`（中低，G2 动画衔接 / blend；5-3 首通可达）。**

| 新 FAIL | 严重度 | 一句话 |
| --- | --- | --- |
| **W5-M3-R12-MECH-01** | 中低（G2 动画衔接：状态被黄油冻结时的 blend 残留；5-3 首通可达） | **Z_22 在 PLACING 的 blend10 尚未衰减完（T0..T8）被 Kernel-pult 黄油命中（`ButteredCounter>0`）时，项目把 `MaxBlendCounter` 冻结在 9 整个 399 tick，解冻后又从 9 继续衰减；源 `Reanimation::Update` 对每条 track 的 `mBlendCounter` 是每 100Hz Update 无条件递减（`mAnimRate=0` 也递减）→ 源 k=1 为 8、k=9 为 0，解冻时早已 0。项目 `HoldBodyForIceTrap()` 只置 `AutoAdvance=false`，不推进 blend；`SeekTimedClipAtTime()` 仅在 `LadderPlacingAnimTime` 变化时才 `StepBlendTick()`。** |

- **第 11 轮两修 + R116 全链独立复验成立**：源 float32 `anim_placeladder` 时钟（warm 51 / chilled 101 / 中途 chill 90 / 20t chill 到期 60）；我另用新 seed、升级边界全扫（post-transition chill n=0..140、pre-transition chill n=1..600+）、48 组随机 chill+butter 调度、10 个 chilled HeadDropped 偏移、loop 当拍 butter 的 400t 延迟、chilled + mid-butter 399t 冻结，全部与独立源 oracle 逐 tick 位精确一致（§2）。
- **fresh 官方六跑全绿**：R105 5-3 800×600 / 1280×720-Wide 各 **90 pass / 0 fail**；R93 5-2 双窗各 **136/0**；R49 5-1 双窗各 **144/0**、`VALUES` 91/0、digest `9C054AD5209480E2` len1068 未变；Core **1992 passed / 0 failed / 0 skipped**；build 0 errors；两个静态 gate PASS（§1）。
- **新 FAIL 有 800×600 与 1280×720-Wide 双窗真实呈现动态证据**（我另建仓外 scratch Godot 项目，只加 `W5Review12MechProbe`；5-3 真 LevelScene/chooser/真种 WALL_NUT(2,0)/`SpawnZombieAtForTest` Z_22；走真桥 `ApplyButterToActor(handle)`）：双窗 `R12M SUMMARY pass=10 fail=2`，正文行相同（§3）。
- 新方法：① 第一次把 **PLACING 的 blend 时钟** 纳入源逐 tick oracle / 真窗 Body 读数（R116 只改了 `LadderPlacingAnimTime` 时钟，没有处理冻结时的 blend）；② 升级边界穷举 + 随机扰动日程 + loop 当拍 butter + 头掉×chilled 组合；③ 独立源 oracle 与官方/Core 断言分开，不复述实现者 oracle。

## 1. 本轮 fresh 实跑（HEAD 26fbe54）

| 检查 | 结果 | 证据（相对 `D:\all\项目\DSH工作区`）及 SHA256 / 大小 |
| --- | --- | --- |
| 新鲜 build（runner 内 `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly`） | exit0；**0 errors**（255 warnings，26.42 s） | `work\w5-m3-review12-mech-r141\build.log`，86 B，`B0F8B68E98AB086FE1E3D00209CDD19C24DBE4C6C5DA6C0B0AE585701F24D04F` |
| R105 5-3 800×600（`--mute`，locale en） | exit0；**90 pass / 0 fail**；799 行 | `runs\w5m3r12mech_800\run.log`，119442 B，`7FD70FA7CBEB670F89EFF0BE74B904CAEE83707F623612E0FA7B27D33DACC877` |
| R105 5-3 1280×720-Wide（`-NoBuild`，同 DLL） | exit0；**90 / 0**；799 行 | `runs\w5m3r12mech_1280\run.log`，119434 B，`A4FD724E1AEC8780534D89EC2E6A7FEBC94FC59CBDBE7493DFC3217731E2974B` |
| R93 5-2 800×600（locale-neutral runner） | exit0；**136 / 0**；3943 行 | `runs\w5m3r12mech_m2n_800\run.log`，598772 B，`72EE80244BE8B70B9497FA91B9B92DA76AEB1C1EEACA8CD07872A8C9BFD8FA21` |
| R93 5-2 1280×720-Wide | exit0；**136 / 0**；3947 行 | `runs\w5m3r12mech_m2n_1280\run.log`，599519 B，`ABD671C2C721AC7B99F4C3AABE8EF4FD25D507A4BEFD66EA38549FA13D02E94D` |
| R49 5-1 800×600 | exit0；**144 / 0**；VALUES 91/0；digest 9C054AD5209480E2 len1068；3080 行 | `runs\w5m3r12mech_m1_800\run.log`，428936 B，`0893223B790D65280E4F82AD6568BE4CDFDD73E19E3F8331ED58A808F85EECB3` |
| R49 5-1 1280×720-Wide | exit0；**144 / 0**；VALUES 91/0 同值；digest 同值；3080 行 | `runs\w5m3r12mech_m1_1280\run.log`，429276 B，`70D0FEEEC1E9D2479D6E2B1E7CEE47D7073B492DED2FA59C05AC5B86A4CED54B` |
| Core 全量 `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo` | exit0；**1992 passed / 0 failed / 0 skipped**（18 s） | `work\w5-m3-review12-mech-r141\core-full-tests.out`，334 B，`8CFA02D6F8BD4C6EA71337AFBB457B8B0C33540118624C5471EE7047C1392D1B` |
| CoordinateGate / LevelIdGate | 各 PASS（205 / 185 files，exit0） | `...\coordgate.log` 110 B `8DBEC905EE1A9E4B4E4148A561EBEA7942F9AF18B0DE1EA97AFE52043AB8A42F`；`...\levelidgate.log` 148 B `76579964643719C87F33821A6738B909D36AC0159D6234904D00A51D5F59D955` |
| 本轮官方命令日志 / 装配脚本 | — | `work\w5-m3-review12-mech-r141\official-runs.txt` 1808 B `0AFB19092B5F72AE973845A1982A8AF94153367EEDF66D25796755F84F6D5C05`；`...\run-official.ps1` 2791 B `B3CCA6B69B7E968CDDB3435078230D9398A340F3EEB23614EDE3D57E7A101D66` |

六份 Godot runner 全部 `exit=0 timedOut=False`；日志无 `^R105M3 FAIL` / `^R93M2 FAIL` / `^R49 FAIL` 行；全部 `--mute`（不作实声听感 PASS）。R105 800 由本席 fresh build；其余 5 跑 `-NoBuild` 复用同一 fresh DLL。R49 VALUES 行：`tag=...m1_800 wide=0 pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；DIGEST `battleHash=9C054AD5209480E2 battleLen=1068`。

官方 R105 的 R116 检查（800/1280 同值，800 行号）：`:480` 51t 放梯；`:481` warm T0 cursor.22/blend9 → T1 .44/8 → update#51 loop/cursor11/blend0 → 下一 tick AddALadder；`:619` R115 断头（R116 改 51/loop true）；`:623` chilled-at-entry（T0 cursor.11/blend9/time.01/animTicks1/rem50，101 步 Add）；`:628` mid-chill（6 warm → chill → 90 后 Add，共95）；`:635` chill20 到期（19 chilled updates → 60 步 Add）。`R105M3 SUMMARY ... pass=90 fail=0`；1280 同。

## 2. 独立源 oracle / 升级边界（新 Core scratch，非官方断言）

夹具：`work\w5-m3-review12-mech-r141\scratchcore`（**从主仓当前 HEAD 复制** `src\Actors|Core|Data|Simulation` + `LevelSceneRoute.cs`，核心文件 SHA256 与主仓相同：`LadderComponent.cs` `811B4438...36DBAE8`、`ActorInstance.cs` `B1CEA12E...5BDBFF`）；`Program.cs` 17727 B `78A2D5B09BE28246213793DD63FC8D4ECED703CA9E041414B85D11D4F99395AB`；日志 `scratch-probe-run.log` 3658 B `B73BE1E14A5BD423B431C26EA402512763F0C303036DB9ED83D4252C266E5FED`（`===== TOTALS ok=19 bad=0 =====`）。

独立 oracle（`Oracle.Update`）只按源公式：`mAnimTime` float32 += `(double)0.01f * rate / 12`，rate 暖 `24.0` / `ChilledTicks>0` `12.0`，`>=1.0f` → `Loop=true, Time=1`；`Immobilized` → rate0（Time 不变）；`ChilledTicks` 由自己维护的模型在每 Step 顶部先减一（另逐 tick 断言 `z.ChilledTicks` 与模型一致）；`wasLoop` 为进入该 tick 时的 oracle 值，非冻结时该 tick 必须完成（AddALadder），否则失败。逐 tick 比较 `LadderPlacingAnimTime` **位精确**、`LoopReached == oracle.Loop`、`AnimTicks == oracle.Updates`，并断言 PLACING 期 `X` 不变、完成后 `HasLadderAt(2,0)/AddCalls==1/LadderClimbActive/ShieldHealth==0`。

| 组 | 场景 / 新 seed | 实测 | 结果 |
| --- | --- | --- | --- |
| F1 warm | 0xC1210001 / 0xC1210002 | entryTime .02；afterStart→Done **51**；loopUpdates **51**；bad=0 | OK ×2 |
| F2 chilled-at-entry | 0xC1220001 / 0xC1220002（`ApplyChill(6000)` 在 spawn） | chillAtStart 5555 / 5560；afterStart→Done **101**；loopUpdates **101**；bad=0 | OK ×2 |
| F3 post-transition chill 全扫 | n=0..140（每 n 新 seed 0xC1230001+n·131；warm 到 PLACING 后 `ApplyChill(n)`） | **141/141 clean**；例 n=0→51，n=1/2→51（已过期），n=20→60，n=100→100，n=101→100，n=140→100；含 loop 所在 tick 前/后到期边界 | OK |
| F4 pre-transition chill 全扫 | n=1..600 全量 + 650,700,800,900,1000,1200,1500,2000,3000,6000（spawn 时 `ApplyChill(n)` 再走） | **610/610 clean**；transition 后 `ChilledTicks>0` 167 例，0 443 例；覆盖 chill 在 transition tick 恰好归0（走暖速率）的边界 | OK |
| F5 随机 chill+butter 日程 | 48 例（新 seed 0xC1300001+i·2654435761；前 160 tick 随机 `SetChill({1,2,3,4,5,8,12,20,35,60,100,250,1000})` / `ApplyButter`，之后停止扰动至完成） | **48/48 clean**，其中 24 例触发过 butter；逐 tick 时钟/loop/计数/X 全对，含冻结→解冻 | OK |
| F6 loop 当拍 butter | 0xC1400001：warm 至 `LoopReached=true` 的那一 tick 后立刻 `ApplyButter` | butter 后 **400** 步才 AddALadder（源：Immobilized 跳 UpdateActions，UpdateLadder 看不到完成；解冻 tick 完成后走） | OK |
| F7 chilled + mid-butter | 0xC1410001：chilled-entry 后 10 步 rem40/anim11 时 butter | 冻结期 **399** 步 `AnimTime` 不变（timeChanged=False），解冻后按 chilled 继续并完成；bad=0 | OK |
| F8 chilled-at-entry HeadDropped ×10 偏移 | extra=0,1,5,12,25,49,50,75,99,100；`ApplyDamage(335, Normal, BypassShield)`（500→165，`HeadDropped=true`、仍活、护盾500未动） | headOk 全 true；全部到 `loopAtTicks=101`/`AnimTime=1` 后 hold 10t，`LadderPlacing=true`、无梯/无 climb；bad=0 | OK ×10 |

```
===== W5-M3 REVIEW12 MECH INDEPENDENT CORE PROBE (HEAD 26fbe54) =====
OK  F1 WARM seed=0xC1210001 ... afterStartToDone=51 loopUpdates=51 ...
OK  F2 CHILLED-ENTRY seed=0xC1220001 chillAtStart=5555 | done=True afterStartToDone=101 loopUpdates=101 ...
OK  F3 POST-TRANSITION CHILL SWEEP n=0..140 | cases=141 clean=141 bad=0 ...
OK  F4 PRE-TRANSITION CHILL SWEEP n=1..600+extras | cases=610 clean=610 ... coldAtTransition=167 zeroAtTransition=443 ...
OK  F5 RANDOM CHILL+BUTTER SCHEDULES | cases=48 clean=48 bad=0 withButter=24 ...
OK  F6 BUTTER ON LOOP-REACHED TICK delays AddALadder | ... delta=400 bad=0 ...
OK  F7 CHILLED PLACING + mid butter ... | frozenSteps=399 timeChanged=False ... bad=0 ...
OK  F8 CHILLED HEAD-DROP extra=0 preLoop=False prePlace=True loopAt=101 ... (×10 偏移)
===== TOTALS ok=19 bad=0 =====
```

（F8 用 335 伤害把 500→165，刚低于 1/3 头阈值 166，保留足够血量走完 hold；不给 Health 写值。F4 的 `zeroAtTransition=443` 包含 walk 期已过期与 transition tick 后归零的边界；此列只是计数，逐 tick oracle 在所有 610 例都相等。）

## 3. 新 FAIL 详证 — W5-M3-R12-MECH-01：PLACING blend 在黄油冻结期间不衰减，解冻后重复 blend

### 3.1 源：blend counter 是每次 `Reanimation::Update` 都减，不看 `mAnimRate`

- 源 `Zombie.cpp:4085` PLACING：`PlayZombieReanim("anim_placeladder", REANIM_PLAY_ONCE_AND_HOLD, 10, 24.0f)`；`PlayReanim` 先 `StartBlend(10)`（源 `Reanimator.cpp:1335-1345`）→ 设 `mAnimRate=24`、`mAnimTime=0`。同 tick `Zombie::Update` 尾部 `:4400 UpdateReanim()` 调 `Reanimation::Update()` → 先 mAnimTime 加一次、再把每轨 `mBlendCounter` 10→9。所以 T0 后 9 正是 source。
- 源 `Zombie.cpp:8524-8562 ApplyButter`：`mButteredCounter=400`、`UpdateAnimSpeed()`；`UpdateAnimSpeed :6658-6662` 因 `IsImmobilizied()`（`6591-6594`: iceTrap>0 || buttered>0）执行 `ApplyAnimRate(0.0f)`；`ApplyAnimRate :6640-6647` 只写 `aBodyReanim->mAnimRate`，**不动 mAnimTime / mBlendCounter**。`UpdatePlaying :4649-4657` 对 immobilized 只跳过 `UpdateActions/UpdateZombiePosition`，但 `:4400` 的 `UpdateReanim()` 仍跑；`Reanimation::Update :434` 加 0（mAnimTime 保持），然后 **`:505-509` for-each track `if (mBlendCounter>0) mBlendCounter--` 无条件执行**（`:436-503` 的 rate 分支完全不影响后面）。
- 源 `RemoveButter :8493-8522` 解冻时调 `UpdateAnimSpeed()` 恢复 mAnimRate=24（chilled 则 12）；但此时 400 tick 里 blend 早已 T9 到 0。**源期望：T0=9、T1=8、T2=7、…、T9=0，T10..T399 保持 0；T400 解冻纯新姿势（blend=0）。** 同理 IceTrap（`mIceTrapCounter>0`）冻结也按同一无条件 decrement。

### 3.2 项目：冻结走 `HoldBodyForIceTrap()` 早退；`SeekTimedClipAtTime` 只在动画时间变化时扣 blend

- `src\Presentation\Actors\PlantZombieActors.cs:2172-2177`：`if (State.IceTrapTicks > 0 || State.ButteredCounter > 0) { HoldBodyForIceTrap(); return; }` —— 早于 `:2276` 的 `State.LadderPlacing` 分支。
- 同文件 `:2515-2518`：`HoldBodyForIceTrap()` 仅 `if (Sprite?.Body is { } body) body.AutoAdvance = false;`，**没有 `StepBlendTick()`**。
- `src\Presentation\Actors\ActorSprite.cs:1387-1409 SeekTimedClipAtTime`：`:1401` `localFrame = clamp(animTime)*(count-1)`；`:1403-1406` 只有 `!switched && |localFrame − _lastTimedClipFrame|>0.0001f`（或 switched）才 `Body.StepBlendTick()`。冻结期间 `LadderPlacingAnimTime` 不变（我 F7 与真窗都确认 time .02 不变）→ localFrame 不变 → **blend 不再扣**；`Body.AutoAdvance=false` 时 `_Process` 也不会自己扣。
- 解冻首个 tick `LadderPlacingAnimTime .02→.04`（localFrame .22→.44）→ 才 `StepBlendTick()`：stale 9→8，然后每 tick 9→8→…→0。`ReanimPlayer.StepBlendTick()` `:1508-1515` 只 `DecrementBlend(1)`，没有按 host tick 补扣。
- 对比：项目在 R60 已为 Bungee 明确处理过「rate0 只停 mAnimTime；blend 仍按 100Hz host tick 扣」——`ActorSprite.cs:1219-1222` 注释与 `PlantZombieActors.cs:2856` 的 host-tick `StepBlendTick`。PLACING 的 R114/R116 路径没有接同款冻结 blend 处理；R116 只换了时钟字段，未改这一点（R114 前同样只按 cursor 变化扣 blend）。

### 3.3 真窗动态复现（我新 scratch Godot 项目；800×600 + 1280×720-Wide）

**夹具**：`work\w5-m3-review12-mech-r141\scratchproj` = 复制上一轮 visual 席 scratch 工程后，仅把 `git diff --name-only e1176ba..HEAD -- src` 的 5 个 R116 改动文件同步到当前 HEAD（`LadderComponent.cs`/`ActorInstance.cs`/`ActorSprite.cs`/`PlantZombieActors.cs`/`R105W5M3Probe.cs` 哈希逐一与主仓同），并新增 `src\Dev\W5Review12MechProbe.cs` + `.tscn`；主仓未改。`W5Review12MechProbe.cs` 43113 B `F8D5D65CA7C9C9A76638745548BCF375628F59E14B85B9A53897F4030BB0C2E6`；runner `run-scratch.ps1` 4335 B `D93604DD6878A90211625AD83CCA76BBDF53E62244FBF8123176F71FBDC4C04B`。

**流程**：真实窗口 5-3 → 真 chooser 选 `SUNFLOWER,WALL_NUT,TALL_NUT,PUMPKIN,KERNEL_PULT,FLOWER_POT`（6 张）→ Battle waves20 → 真种 `WALL_NUT`(2,0) 在预置盆 → `SpawnZombieAtForTest("Z_22",330,0)` → `Call(rt,"Step")` 到 `LadderPlacing`（trans=221；**T0 行读到** `clip=anim_placeladder cursor=0.22 blend=9 active=True time=0.02 animTicks=1 rem=50`）→ **`t.C.ApplyButterToActor(handle)`（与 `LevelRuntime.Update.cs:508` 的 BUTTER 命中同一桥/同一 `ActorSimulation.ApplyButter`，不是直接改字段）** → 再逐 `Call(rt,"Step")`，每步只读 `Actor.Tick` 已同步后的 `Sprite.Body`。seed=2026121201。

800×600 关键原文（`work\w5-m3-review12-mech-r141\runs\w5r12m_butter_800\run.log`，317 行，49278 B，SHA256 `C006F54152A4678272EB6EE676C47C5AADBA1DFECB429B4FC06421B19F89DA7E`）：

```
L14 R12M PASS real window (not headless) | display=Windows
L15 R12M PASS visible size 800x600 | visible=800x600
L226 R12M PASS BUTTER T0 fresh PLACING: clip anim_placeladder cursor.22 blend9 active, time.02 animTicks1 rem50 | trans=221 clip=anim_placeladder cursor=0.22 blend=9 active=True time=0.02 animTicks=1 rem=50
L228 R12M BUTTER-APPLIED applied=True counter=400 placing=True blend=9 cursor=0.22 time=0.02
L229 R12M PASS BUTTER bridge ApplyButterToActor T0 returns true, ButteredCounter=400, LadderPlacing still true; body blend remains 9 ...
L230 R12M BUTTER-STEP k=1 counter=399 blend=9 active=True cursor=0.22 time=0.02 animTicks=1 placing=True clip=anim_placeladder
L233 R12M BUTTER-STEP k=9 counter=391 blend=9 active=True cursor=0.22 time=0.02 animTicks=1 placing=True clip=anim_placeladder
L237 R12M BUTTER-K399 counter=1 blend=9 active=True cursor=0.22 time=0.02 animTicks=1 placing=True clip=anim_placeladder
L238 R12M BUTTER-K400 counter=0 blend=8 active=True cursor=0.44 time=0.04 animTicks=2 placing=True clip=anim_placeladder
L239 R12M PASS BUTTER frozen clock: after k=1..399 state animTime=.02 animTicks=1 rem50 (source rate0 holds mAnimTime) | ...
L240 R12M FAIL BUTTER source oracle: blendCounter must decrement each 100Hz Update even at rate0 -> k=1 maxBlend=8, k=9 maxBlend=0, k=399 maxBlend=0 | observed k1=9 k9=9 k399=9 (project held 9 through freeze); after thaw k400=8 k409=0 (project resumes stale blend 9->8->...; source was already 0)
L241 R12M FAIL BUTTER thaw k=400 resumes clock (animTime .04/animTicks2/cursor.44) and source would show blend0; observed maxBlend=8 | ...
L243 R12M SUMMARY tag=w5r12m_butter_800 wide=0 pass=10 fail=2 out=...
```

1280×720-Wide（`-Wide`，`visible=1066x600`，`run.log` 317 行 49321 B，SHA256 `009DB7D5D8D9D4C3654E2060D4FC0DE8BA2BE5099A9B74C568C34A0A6EB7D0E0`）：real window PASS、`visible size 1280x720-Wide` PASS；`R12M SUMMARY ... wide=1 pass=10 fail=2`，两 FAIL 行数值与上面**逐字同值**（k1=9 k9=9 k399=9；k400 blend=8；k409=0）。双窗除 visible 文案/路径字号外读数一致。

**判读**：源在 k=1 应 `MaxBlendCounter=8`、k=9 应 0，项目整个 399 个冻结 tick 都是 `9` 且 `HasActiveBlend=true`；`AutoAdvance=false` 且 cursor 停 .22（这是对的：rate0 停 mAnimTime），但 **blend 没有按源继续扣**。到 k=400 解冻：状态时钟恢复为源值（time .04、animTicks2、cursor .44 —— 我 F7 也证明完成 tick 未受影响），可 blend 却是 8（源已 0），之后 k=409 才 0。

### 3.4 可达性 / 影响 / 为什么不是已接受 OBS

- **5-3 首通可达**：`src\Data\Levels\5-3.json:64` chooser pool 含 `KERNEL_PULT`（黄油 1/4，R105 官方早已验 KERNEL→BUTTER hit），`:71` allowedZombies 含 `LADDER_ZOMBIE`；5-3 是 20 波，Z_22 从 intro@10,19 起多见。PLACING 暖 51t / chilled 101t；`StartBlend(10)` 的 blend 窗是 T0..T9，仅前 10 tick。黄油飞行命中落在 T0..T8 任一点即中：这是 5-3 新植物 Kernel-pult × 新僵尸 Ladder 的正常交互，**不是 deferred 的磁力×Z22**，也不是 finished replay。
- **影响**：源在冻结期把 T0..T9 的 blend 9→0 自然走完，冻结的姿势应为末段（blend0）；项目整个 400t 却以 `factor=counter/time=9/10` 混着上一 clip 的旧姿势，解冻后前 9 tick 又重复一次 blend（源此时早已纯新姿势）。不改变 mAnimTime/完成 tick/伤害/RNG（我的 Core F7 与 R116 官方 chilled checks 都绿）；属 G2「状态被打断（冰冻）不得残留旧 clip/旧 blend/旧 cursor；按原版停/走」的 blend 残留。严重度按「仅视觉/动画，不影响玩法时刻，但持续 400t 且解冻重复」记中低。
- 这不是既有 OBS：前 11 轮 review 文档 grep `HoldBodyForIceTrap` / frozen blend 未讨论；R115 的 butter 测试是在进入 placing **10 tick 之后**（blend 已 0），恰好避开；R116 的 chilled/断头测试都没有 immobilized 冻结中 blend 的有效值。R114/R115/R116 的 blend 断言全部是「每新 cursor 扣一次」，没有覆盖 rate0 的独立 blend 时钟。**新发现即新 FAIL**。

### 3.5 修复方向（供制作）

- 在冻结分支（`ButteredCounter>0` 或 `IceTrapTicks>0`）中，对 `_bodySeekControlled`/有 `Body.HasActiveBlend` 的玩家，**每个 100Hz host tick 调一次 `Body.StepBlendTick()`**（每个新 simulation tick 只一次；同 tick 多次 `SyncVisualFrame` 不能重复扣）；T0 起始 blend9 → T1→8 … T9→0；之后到解冻保持 0。或由 `Actor.Tick` 记录 host tick 给 Sprite 驱动同款补扣。
- 解冻后恢复现有 cursor-change 扣法时须避免重复扣（冻结期间已扣到 0 的不能解冻又扣一次；也不能在解冻时从 stale 9 重放）。可参照 R60 bungee 的 `Host.Tick` 驱动先例（`ActorSprite.cs:1219-1222`, `PlantZombieActors.cs:2856`）。
- 补真窗/Core oracle：T0 立刻 butter（或 T1..T8 任一）；断言 k=1 blend8、k=9 blend0、k=399 blend0、解冻时 blend0 且 animTime .04/cursor .44；chilled 类似；IceTrap 同。若只是 `HoldBodyForIceTrap` 里 `AutoAdvance=false` 加一次 StepBlendTick 会只扣 1，仍不对。

## 4. R115/R116 目标修与全链的独立复验（成立）

- **源码 formula 对账**：`LadderComponent.cs:260-274` 的 float32 `AdvancePlacingAnim` 与 `Oracle` 位精确一致；`T0` 同 tick 1 update、`mLoopCount` 同 tick 置位、下一 tick 才 AddALadder；`ChilledTicks>0` 时 rate = `PlaceRateFps*0.5f`；`Immobilized` early return；`HeadDropped/MindControlled` 只走时钟不完成。F1..F8 全部验证。
- **R115 头掉 hold**：F8 10 偏移在 chilled 下 `AnimTime` 到 1 后 hold；`LadderPlacing` 仍 true 无梯无 climb；官方 `:619` 暖态 R115 行 R116 更新 51/loop true PASS。
- **R116 新边界发现**：R116 的 `LadderPlacingAnimTime` 在冻结期间不递增（rate0 语义正确）→ 但这也意味着 `SeekTimedClipAtTime` 无 localFrame 变化；见 §3。任务要求「复验第11轮修/全链；找新FAIL」→ 目标修成立，但新的 blend 冻结缺口打回。
- **音频**：R116 diff 无 Audio/资源/调用改动；官方 R105/R93/R49 双窗全绿，放梯 `ladder_zombie` cue/单次 Add 等上轮断言仍在 90 项内。全部 `--mute`，不作实声听感 PASS。未发现新音频 FAIL。

## 5. OBS / 限制 / 未跑项

- **未做**：完整 20 波自然通关、奖励/存档流程、实声听感、像素级 800/1280 对齐（blend 是数字状态，非像素断言；本席真窗读的是真实 Body `MaxBlendCounter/Cursor/AutoAdvance` 与 clip 名）。未重扫 4-1 前/第四大关旧全量，也未把旧探针全部重跑。
- **deferred 未计 PASS/FAIL**：W5 finished-adventure replay（SCOPE §8#11）、磁力吸 Z22（§8#12，M4 前必修）仍 deferred，未声称已修。
- **OBS-R12-01（非 FAIL，仅诊断）**：`LadderPlacingAnimTicks` 注释称「actual UpdateReanim calls」，但冻结（Immobilized）时 `LadderComponent.Tick` 早退不入 `AdvancePlacingAnim`，计数不增；source 同 tick 仍调用 `UpdateReanim` 只是 rate0。它不再用于完成/呈现（R116），只影响诊断计数；未当作 FAIL。
- R105 官方 `R111/R112/R116` 的 Z_01 爬梯 raw draws 断言由 `==0` 放宽为 `0 or 1`：本席读代码确认来自该 composite 场景里另一只 Z22 的一次 meal 抽取，walker `TryStopForLadder` 本路径无 RNG 调用，且 R116 多 1t 改变相位；不是产品回归。独立 Core F1..F8 用新 seed 未见异常。

## 6. 复现 / 证据索引（cwd=`D:\all\项目\DSH工作区`）

```powershell
# 官方六跑 + Core 全量 + 两门禁（脚本内部 fresh build，然后 6 个 runner -NoBuild）
pwsh -NoProfile -File work\w5-m3-review12-mech-r141\run-official.ps1
# 独立源 oracle Core scratch（从 HEAD 复制的 Core，非主仓测试）
dotnet run --project work\w5-m3-review12-mech-r141\scratchcore\W5Review12Probe.csproj -c Debug --nologo
# 新 FAIL 真窗：800x600（scratch Godot 项目，首次会 build） / 1280x720-Wide
pwsh -NoProfile -File work\w5-m3-review12-mech-r141\run-scratch.ps1 -Tag w5r12m_butter_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review12MechProbe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\w5-m3-review12-mech-r141\run-scratch.ps1 -Tag w5r12m_butter_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/W5Review12MechProbe.tscn -TimeoutSec 600
```

- 官方证据：`runs\w5m3r12mech_800\run.log`、`...\w5m3r12mech_1280\run.log`、`...\w5m3r12mech_m2n_800\run.log`、`...\w5m3r12mech_m2n_1280\run.log`、`...\w5m3r12mech_m1_800\run.log`、`...\w5m3r12mech_m1_1280\run.log`；`work\w5-m3-review12-mech-r141\{build.log,core-full-tests.out,coordgate.log,levelidgate.log,official-runs.txt}`。
- 独立 oracle：`work\w5-m3-review12-mech-r141\scratchcore\Program.cs`、`W5Review12Probe.csproj`；`work\w5-m3-review12-mech-r141\scratch-probe-run.log`（`ok=19 bad=0`）。
- 新 FAIL 真窗：`work\w5-m3-review12-mech-r141\runs\w5r12m_butter_800\run.log`（`C006F541...DA7E`，pass=10/fail=2）、`...\w5r12m_butter_1280\run.log`（`009DB7D5...D0E0`，pass=10/fail=2）；`work\w5-m3-review12-mech-r141\scratchproj\src\Dev\W5Review12MechProbe.cs`、`.tscn`；`...\run-scratch.ps1`。
- 引用源：`PvzpLib\Reanimator.cpp:427-527`（`mAnimTime` :434，PLAY_ONCE_AND_HOLD :457-464，**blend decrement :505-509**）、`:1335-1345 StartBlend/PlayReanim`；`Lawn\Zombie.cpp:4074-4109`（UpdateLadder）、`:4400`（UpdateReanim 总调用）、`:4649-4657`（immobilized 只跳 actions）、`:6591-6647`（IsImmobilizied/IsMovingAtChilledSpeed/ApplyAnimRate）、`:6649-6702`（UpdateAnimSpeed）、`:7526-7544`（ApplyChill）、`:8524-8562`（ApplyButter）、`:8493-8522`（RemoveButter）、`:4626-4640`（counters 顶部递减）。
- 引用项目：`src\Actors\LadderComponent.cs:151-274`（R116 clock/next-tick completion）；`src\Presentation\Actors\PlantZombieActors.cs:2172-2177`（frozen early return）、`:2276-2286`（LadderPlacing seek）、`:2515-2518`（HoldBodyForIceTrap）；`src\Presentation\Actors\ActorSprite.cs:1387-1409`（SeekTimedClipAtTime）、`:1219-1222`（Bungee host-tick blend 先例）；`src\Presentation\Reanim\ReanimPlayer.cs:1508-1515`（StepBlendTick）；`src\Data\Levels\5-3.json:64,71`（KERNEL_PULT pool / LADDER_ZOMBIE allowed）；`src\Level\LevelRuntime.Update.cs:508`（BUTTER→ApplyButterToActor）。

## 7. 最终判定

**FAIL — W5-M3 第十二轮机制 / 音频席，HEAD 26fbe54，首通范围：新 FAIL=1（`W5-M3-R12-MECH-01`，中低；G2）。** 第 11 轮的 chilled 0.5× 与 float32 51/101 两修经独立源 oracle（19/19 组、含 141 + 610 边界 + 48 随机调度）+ 官方双窗 90/0 + Core 1992/0 复验成立；R115 暖态断头 hold 亦仍成立。但 **PLACING 期间被黄油（或 IceTrap）冻结时，源 blend counter 仍每 100Hz Update 递减到 0，项目 `HoldBodyForIceTrap` 只 `AutoAdvance=false`，blend 冻结在 9 整个 399t，解冻后又重放 9→0**；5-3 首通 Kernel-pult 黄油 × Z_22 可达，真窗 800/1280 均复现（pass=10 fail=2）。按 FIDELITY_GATES G2（状态被打断不得残留旧 blend）打回修复；修后需重做三遍独立验证。deferred 的磁力×Z22、W5 finished replay 未计 PASS/FAIL、未声称已修。本席只新增本报告，未改 production/test/data、未 commit。
