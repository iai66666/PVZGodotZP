# W5-M3 第十三轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m3-review13-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review13`。
> 项目：`D:\all\项目\PVZGodotZP`；审定代码 **HEAD=`8988fe3d7e745f7e4060b550d880d54759bfbc`（`8988fe3`，W5-M3 R117 第十二轮唯一 FAIL 全修）**。开工 `git status --porcelain` 为空；落盘时另见并行 MECH 席的一份未跟踪报告（本席未触碰）；本席只读 production/test/data、未 commit，仓内只新增本文件。证据根=`D:\all\项目\DSH工作区`（下文无盘符的 `work/`、`runs/` 相对此根）；原版对照=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 已读/核对：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §0/§2/§8（首通范围、§8.12 磁力×Z22 defer）；`docs\W5_M3_R105..R117.md`（R105–R117 全部正文）；`docs\INDEPENDENT_W5_M3_REVIEW1..12_{VISUAL,DATA,MECH}_R141.md` 的结论/FAIL 摘要（R11/R12 VISUAL、R12 MECH/DATA 全文）；`docs\INDEPENDENT_W5_M2_REVIEW15..17_{VISUAL,DATA,MECH}_R141.md` 结论；`git show HEAD`（R117 diff 全读）。
> 范围：只验 **5-3 / 5-2 / 5-1 边界与 R117 近期改动**；**首通**范围。W5 finished-adventure replay 按 `WORLD5_SCOPE` §8#11 明确 deferred；磁力×Z22 Ladder 按 §8#12 defer 到 M4 前、不阻断 M3、未改、不声称已修；未重扫 4-1 之前与第四大关旧全量。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第十三轮 视觉 / 坐标 / 宽屏席（审定 HEAD 8988fe3，首通范围）：新 FAIL = 1 条。**

| 新 FAIL | 严重度 | 一句话 |
| --- | --- | --- |
| **W5-M3-R13-VIS-01** | 中低（G2 动画衔接：冻结时 blend 残留；5-3 首通可达） | **R117 的冻结 blend 修复只对 `State.LadderPlacing` 生效。** 普通 Z_01 / 携梯 Z_22 对非梯目标（整格 SUNFLOWER+FLOWER_POT）啃食中该格被清空→ `StopEating`→`StartWalkAnim(20)` 开走路混合窗；此时被 Kernel-pult 黄油命中（`ButteredCounter=400`，真实 `Sprite.Body` 在 T0 已 `MaxBlendCounter=19 / HasActiveBlend=true`），**接下来 399 个冻结 Step 该 blend 一直停在 19（ACTIVE），解冻 k400=18 ACTIVE、k401=17 … k420=0**。源 `Reanimation::Update` 对每条 track 的 `mBlendCounter` 在 mAnimRate=0 时也无条件每 100Hz 递减（`Reanimator.cpp:505-509`）→ 应 k1=18、k19=0、k399=0、解冻时早已 0。项目 `PlantZombieActors.cs:2189` 的门只驱动 `LadderPlacing`，非 PLACING 的冻结混合完全不扣。800×600 与 1280×720-Wide 逐字一致；Z_01、Z_22（携梯）两条路径均复现。 |

- **R117（R12-MECH-01）对 PLACING 的修复经本席独立真窗复验 PASS**（新 seed，800 + 1280）：T0 `blend=9/cursor=.22/time=.02/animTicks=1/rem=50` → bridge `ApplyButterToActor` 后仍 9 → 399 冻结步 `9→0` 每 host tick 恰一次（同 tick 重复 Sync 不重扣）→ k400 `time=.04/animTicks=2/cursor=.44/rem=49/blend=0` → k409 `.22/2.42/11/0/rem40` → 总 step **450** AddALadder、climb、useCol=2、shield=0。IceTrap400 覆盖同（非首通自然，仅覆盖 R117 代码声明）。
- **fresh 官方六跑全绿**：`R105W5M3Probe` 800×600 / 1280×720-Wide 各 **94 pass / 0 fail**（95 条 PASS+SUMMARY 归一 diff=0）；`R93W5M2Probe` 各 **136 / 0**；`R49W5M1Probe` 各 **144 / 0**、`VALUES` 各 **91 / 0**、digest `9C054AD5209480E2` len1068 同值。Core **1993 passed / 0 failed / 0 skipped**；CoordinateGate PASS（205 files）、LevelIdGate PASS（185 files）；fresh build **0 errors / 255 warnings**。
- **5-3 UI / 宽屏目检无新问题**：fresh 10 PNG；800 与 1280 的 01–04 与 R12 fresh 逐字节相同；仅 05 因 R117 在快照前追加两个场景而变化（800 `CBC14FA7…`→`A357464F…`，1280 `218D70A5…`→`B99141A6…`），两张 05 已目检，屋顶/15 盆/6 卡（SUNFLOWER/WALL_NUT/TALL_NUT/PUMPKIN/KERNEL_PULT/FLOWER_POT）/南瓜/WALL_NUT 上斜靠梯子/太阳等正常，1280 只是多左右街景（root x=133），无白边、缺件、越框或错位。
- **新 FAIL 不属于 R117 修改引入的回归，而是同一源码机制在 R117 未覆盖的兄弟状态仍存在**：R117 只把 `LadderPlacing` 的 blend 时钟补回，`StopEating→StartWalkAnim(20)` 的走路混合（非 PLACING）在相同黄油冻结下仍冻结 19 整 399 tick。按 FIDELITY_GATES G2「状态被打断（冰冻/…）必须检查不会残留旧 clip/旧 blend」判 **FAIL**，建议打回修复后按门禁重跑三遍独立验证。

## 1. 本轮 fresh 官方双窗（本席实跑）

Runner=`work\r142-chooser-rerun.ps1`（M2 用既有 locale-neutral 副本 `work\r142-chooser-rerun-r13data.ps1`）；驱动 `work\w5-m3-review13-visual-r141\run-official.ps1`（1810 B，SHA256 `03950380F9F14CFC2F9C8812B219294AAEA855AAE806A51C6CCCA85254162059`）；回执 `official-runs.txt` 1026 B `9D2A03E53B7CCF1E513230D04792E226033F10D5A48B91977DE78659C734B959`（6 条 rc=0 + `ALL_RUNS_DONE`）。全部 Godot `--mute`；800 M3 首跑内 `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` → `w5m3r13vis_800\build.log` 86 B `1B20CC1FF6FA6714D2133B7C7D14733360657DDFC38A8C1E3B972FC6B18F98CB`（**0 个错误 / 255 个警告**，22.52 s）；其余 5 跑 `-NoBuild` 复用同一 fresh DLL。

| 检查 | 结果 | 证据（相对 `D:\all\项目\DSH工作区`）及 SHA256 |
| --- | --- | --- |
| `R105W5M3Probe` 800×600 | exit0；**94 / 0**；810 行；121518 B；`:32` root=(0,0) size=(800,600) visible=(800,600) clip=True；`:650` SUMMARY | `runs\w5m3r13vis_800\run.log`，`DC416EE32DC36A9FC07FEA4A3434E8466A2E4A1C7E17018B3BC8492386EBEB7F` |
| `R105W5M3Probe` 1280×720-Wide | exit0；**94 / 0**；810 行；121606 B；`:32` root=(133,0) size=(800,600) visible=(1066,600) clip=False；`:650` SUMMARY | `runs\w5m3r13vis_1280\run.log`，`D0218C77455B46F4D248F367C9223B3D4F0C57EB4961682FC3516BF7D7C9886C` |
| `R93W5M2Probe` 800×600 | exit0；**136 / 0**；3949 行；599000 B；SUMMARY `:3160` | `runs\w5m3r13vis_m2_800\run.log`，`44CEBE99DA595E5909256297FB3E8162071FF324ABC8F68267964ABDCF0D68B5` |
| `R93W5M2Probe` 1280×720-Wide | exit0；**136 / 0**；3949 行；598795 B；SUMMARY `:3168` | `runs\w5m3r13vis_m2_1280\run.log`，`C955F420ED62E79A1C51802FC74C786ED842C80675EAF87B51E683B9B3423EC3` |
| `R49W5M1Probe` 5-1 边界 800×600 | exit0；**144 / 0**；VALUES **91 / 0**；digest `9C054AD5209480E2` len1068；SUMMARY `:2414` | `runs\w5m3r13vis_m1_800\run.log`，`74E803E0F658193790A09B5EF105AFC435FF41B217A840BC766EFC7C5E4D28F7` |
| `R49W5M1Probe` 5-1 边界 1280×720-Wide | exit0；**144 / 0**；VALUES **91 / 0**；同 digest `9C054AD5209480E2` len1068；SUMMARY `:2414` | `runs\w5m3r13vis_m1_1280\run.log`，`EEAD4DAAECCD0FAA6DBEF8B778A91AE8D4E8D74CBB60787485E551C9B8F3A3C0` |
| Core 全量 `dotnet test … -c Debug --no-build --nologo` | exit0；**1993 passed / 0 failed / 0 skipped**；21 s | `work\w5-m3-review13-visual-r141\core-test.log`，334 B，`AB9D61294BA238D0DD4F44D7A1D8D4B457FA38820AB0A549398C8A75F423CCCD` |
| CoordinateGate / LevelIdGate | 各 PASS（205 / 185 files，exit0） | `coord-gate.log` 110 B `8DBEC905EE1A9E4B4E4148A561EBEA7942F9AF18B0DE1EA97AFE52043AB8A42F`；`levelid-gate.log` 148 B `76579964643719C87F33821A6738B909D36AC0159D6234904D00A51D5F59D955` |
| `git diff --check HEAD~1 HEAD` | exit0，0 B | `diffcheck.log`，`E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855` |

- 六份 Godot 日志尾 `===== META exit=0 timedOut=False`；无 `^R105M3 FAIL` / `^R93M2 FAIL` / `^R49.*FAIL` 行。
- R105M3 **95 条 PASS/SUMMARY 行**（94 PASS + SUMMARY）按位置配对，归一 tag/wide/out/visible/window 后 **diff=0**。R105 两窗 R117 行都在 `:639–646`；本席独立探针的复验见 §2。
- R49 两窗 VALUES 同值：`potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`。M2 用 locale-neutral 副本 runner（仅少 `--locale/--lang` 两条 CLI 覆盖，与前几轮同口径）。

## 2. R117（R12-MECH-01）修复独立复验 — 只对 PLACING 成立

R117 diff（`git show HEAD`）：`docs/W5_M3_R117.md`、`src/Dev/R105W5M3Probe.cs`、`src/Presentation/Actors/PlantZombieActors.cs`（+19）、`tests/PVZGodotZP.Core.Tests/W5M3R117Tests.cs`。生产改动只在 `SyncVisualFrame` 冻结分支：`PlantZombieActors.cs:2189-2194` 当 `State.LadderPlacing && Host.Tick != _lastPlacingBlendHostTick` 时 `StepBlendTick()` 一次；正常 PLACING seek 后 `:2304` 记 `_lastPlacingBlendHostTick=Host.Tick`。`HoldBodyForIceTrap` 仍只 `AutoAdvance=false`（`:2534-2538`）。

本席独立 scratch 真窗（`work\w5-m3-review13-visual-r141\scratchproj`，只新增 `src\Dev\W5Review13VisualProbe.cs/.tscn`；非 headless，`Engine.TimeScale=0`，真实 5-3 `LevelScene`/chooser/真种 WALL_NUT/PUMPKIN/真 `rt.Step`；**hot loop 不手动 Sync**，每 Step 后直接读 `Actor.Tick` 自带 Sync 后的真实 `Sprite.Body`）：

| 用例（新 seed） | 实测（800×600 与 1280×720-Wide 逐字同；800 行号） | 结果 |
| --- | --- | --- |
| A. `ButterPlacing` seed 2026121301，5-3 真 chooser 35→bank6→真实卡片种 WALL_NUT(2,0)，Z_22 x330；走到 PLACING T0 后真实 bridge `ApplyButterToActor(handle)`（`ActorSceneBridge.cs:1844-1852`，与 `LevelRuntime.Update.cs:508` BUTTER 命中调同一函数） | `:225` T0 `clip=anim_placeladder cursor=.22 blend=9 active auto=False time=.02 animTicks=1 rem=50`；`:227` apply=True counter400 placing=True clip=placeladder 即时 Sync 仍 blend9；`:235` k1=8/ACTIVE、k9=0/inactive、k399=0、同 tick 两次额外 Sync 后仍 8；399 tick `time/cursor/animTicks/rem/X` 不动、clip 恒 placeladder、AutoAdvance=false、无梯（`:236`）；`:237` k400 counter0 time=.04 cursor=.44 animTicks2 rem49 blend0；`:238` k409 .22/2.42/11/0/rem40；`:239` **total=450**、ladder(2,0)、climb、useCol2、shield0、placing=False | **PASS**（`badBlend=0 badFrozen=0 badCounter=0`） |
| B. `IcePlacing` seed 2026121302，row2 PUMPKIN；T0 后设真实 `IceTrapTicks=400` 再 Sync | `:449` T0 blend9/cursor.22/time.02；Ice 后 blend 仍 9；`:450` k1=8/ACTIVE、k9=0、k399=0、counter 400-k、重复 Sync 不重扣；`:451` 时钟/游标/rem 全冻；`:452` k400 ice0 time.04 animTicks2 cursor.44 rem49 blend0；`:454` total=450、ladder(2,2)、climb、useCol2、shield0 | **PASS**（IceTrap 非首通自然，仅覆盖 R117 IceTrap 分支） |

另：官方 fresh 两窗 R117 行（800 `:639,640,644,646`；1280 同行号且归一 diff=0）全 PASS；两窗 T0 butter 的 `k1=8(active)/k9=0/k399=0/k400 time=.04/animTicks2/cursor=.44/blend0/step450` 与上表一致。**R12-MECH-01 的 PLACING 修复关闭。** 但 §3 的新角度显示同一门未覆盖非 PLACING。

## 3. 新 FAIL — W5-M3-R13-VIS-01：普通/携梯 `StopEating→StartWalkAnim(20)` 的走路混合被黄油冻结 399 tick

### 3.1 原版证据（源逐行）

- `PvzpLib\Reanimator.h:55`：`SECONDS_PER_UPDATE = (double)0.01f`，`:195` `float mAnimTime/mAnimRate`。
- `PvzpLib\Reanimator.cpp:427-434`：`Reanimation::Update()` 每 100Hz 调用 `mAnimTime += SECONDS_PER_UPDATE * mAnimRate / mFrameCount`（rate0 时不变）。
- **`Reanimator.cpp:505-509`：Update 末尾对每条 track `if (aTrack->mBlendCounter > 0) aTrack->mBlendCounter--;` —— 在 rate=0、时间不走时也无条件执行**（不在 `if (mAnimRate>0)` 内）。
- `Lawn\Zombie.cpp:4634-4641`：UpdatePlaying 顶部 `mButteredCounter--`；`:4649-4657`：`IsImmobilizied()`（`:6591-6594` = `mIceTrapCounter>0 || mButteredCounter>0`）时跳过 `UpdateActions` 等，但仍执行 `:4400 UpdateReanim()`；`UpdateReanim`（`:5284-5389`）对 body reanim 只判 `aBodyReanim==nullptr || mDead`，末尾 `:5389 aBodyReanim->Update();` 无条件。
- `Zombie.cpp:8524-8562 ApplyButter`：设 `mButteredCounter=400`，末尾 `UpdateAnimSpeed()` → `:6658-6662` `IsImmobilizied()` → `ApplyAnimRate(0)`（只把 mAnimRate 设 0，不阻止 body Update）。
- `Zombie.cpp:6800-6814 StopEating`：`mIsEating=false` 后 `StartWalkAnim(20)`；`:6754-6763` carrying 走 `PlayZombieReanim("anim_ladderwalk", REANIM_LOOP, 20, 0)`，普通 Z01 同理 `anim_walk/anim_walk2` 20-tick blend。故源在冻结期间 blendCounter 时序应为 **b0=19 → k1=18 → … → k19=0 → k399=0**；解冻 k400 时早已 0。

### 3.2 项目代码（HEAD 8988fe3）

- `src\Presentation\Actors\PlantZombieActors.cs:2178-2195`：`if (State.IceTrapTicks > 0 || State.ButteredCounter > 0)` → `HoldBodyForIceTrap()`（只 `AutoAdvance=false`，`:2534-2538`）→ **只有 `if (State.LadderPlacing && …)` 才 `StepBlendTick()`（`:2189-2193`）**→ return。非 PLACING 冻结时 no blend advance。
- `src\Presentation\Reanim\ReanimPlayer.cs:583-588`：`_Process` 仅 `if (AutoAdvance) Advance(delta); else SyncAdditivePass();`；blend 的自然递减只在 `Advance → :532-533 ConsumeBlendTime(delta*100f)`，AutoAdvance=false 时不跑；`StepBlendTick()`（`:1508-1515 → :1527-1535 DecrementBlend`）需外部按 host tick 调。
- `src\Presentation\Actors\ActorSprite.cs:843-868 SeekWalkFrame`：只有 `switched && blendTicks>0` 才 `Body.StartBlend(20)`；之后只在 `!switched && localFrame 变化 >.0001`（`:864-865`）或 switched 的首次非 0 local（`:866-867`）才 `Body.StepBlendTick()`。冻结分支在调 SeekWalkFrame 之前已 return，故没有递减。
- `src\Presentation\Actors\Actor.cs:741-747`：`Tick(host)` = `ActorSimulation.Step` → `SyncVisualFrame()`（每 100Hz）；`ActorSceneBridge.cs:1844-1852 ApplyButterToActor` 在 `ActorSimulation.ApplyButter` 后也立即 `SyncVisualFrame()`；`LevelRuntime.Update.cs:508` 的 BUTTER 命中调用同一 helper。`Bridge.Tick`（`LevelRuntime.Advance.cs:110`）先跑全部 actor，再 `UpdateBattle → UpdateProjectiles`，所以命中 tick 的 `Actor.Tick` 已正常把 `StartWalkAnim(20)` 的 blend 递减为 19。
- 结论：R117 的门只覆盖 `LadderPlacing`，**普通 Z_01 / 携梯 Z_22 的 20-tick 走路 blend 在冻结期间一个 tick 都不扣**。

### 3.3 独立真窗复现（800×600 与 1280×720-Wide）

方法与 A 同 scratchproj：真 5-3 chooser（35 张）→ 真实指针选 SUNFLOWER/WALL_NUT/TALL_NUT/PUMPKIN/KERNEL_PULT/FLOWER_POT → 真卡片种 SUNFLOWER 在 (2,row) 的预置 FLOWER_POT 上 → `SpawnZombieAtForTest("Z_01"/"Z_22",330,row)` → 等真实 `Phase=Attacking && EatingActive=true`（Z01 clip `anim_eat`，Z22 clip `anim_laddereat`）→ 经真实 `ApplyDamageToActor` 杀同格 **SUNFLOWER(P_02)+FLOWER_POT(P_34)**（整格空；只杀 SUNFLOWER 会被下面存活 FLOWER_POT 续吃，见 §6）→ 下一次 `Step` 即 `StopEating→Walking` → 同一 tick bridge `ApplyButterToActor(handle)` → 逐 Step 读真实 `Sprite.Body`（不手动 Sync）。

| 项 | Z_01（row0，seed 2026121303） | Z_22 携梯（row1，seed 2026121304） |
| --- | --- | --- |
| 吃中确认 | `EatingActive=true clip=anim_eat hp270`（`:666`） | `EatingActive=true clip=anim_laddereat hp500`（`:887`） |
| 整格空→停止吃 | 两杀 `sunKilled=True potKilled=True`（`:669`）；`toWalk=1` | 同（`:890`） |
| 走路混合起点（实际） | Phase=Walking/EatingActive=false，clip `anim_walk2`，`HasActiveBlend=true`，**b0=MaxBlendCounter=19**，local=cursor=0.11686466，X=230.16153（`:670`） | clip `anim_ladderwalk`，**b0=19**，local=cursor=0.34938577，X=240.74226（`:891`） |
| 同 tick bridge 黄油 | applied=True，counter=400，blend 仍 19（该 tick UpdateReanim 已先发生、源也同）（`:672`） | 同（`:893`，blend 19） |
| 冻结 k1/k2/…/k19/k399（实际） | 19A/19A/…/**19A**/**19A**（k1..k20 全 19A，k399=19A） | 逐字同 19A…19A |
| 源 oracle（b0=19） | k1=18、k2=17、…、k19=0、k399=0；**实际不匹配 399/399**（`:674` FAIL） | 同；`:894` FAIL |
| 冻结期 cursor/local/X | 全部不变，AutoAdvance=false（`bad=0`，`:675`） | 同（`:895`） |
| k400 解冻（counter=0） | **blend=18 ACTIVE**（源早已 0），k401=17，k420=0（`:676` FAIL） | **blend=18 ACTIVE**，k401=17，k420=0（`:896` FAIL） |
| 汇总 | SUMMARY `pass=46 fail=4`（800 `:898`；1280 `:898`） | 两窗结果逐字一致 |

- 4 条 FAIL 全为这两只僵尸各自的 **oracle 断言** 与 **解冻断言**；setup/真实吃/真实杀格/真实黄油 等其余 46 条 PASS。1280 仅第 14/15 行 ENV（`visible=1066x600`）与 tag/out 不同，R13V 数值行一致。
- **可见影响**：黄油冻结 4 s（400 tick）期间，body 处于 `anim_walk` 新 clip 与旧 `anim_eat`/走路姿态的 20-tick 交叉混合起点并被钉在 blend=19；源应在前 19 tick 内淡入纯走路姿态后冻结。解冻后项目又额外重放剩余 fade（k400=18→k420=0，约 21 tick），而源解冻时早已纯走路。类同 R12-MECH-01（同为源 Reanimation::Update 无条件 blend 递减在冻结时被漏），仅换为 `StopEating→StartWalkAnim(20)` 的走路混合，发生在 **Walking 非 PLACING**。
- 200 tick 的 chilled/雪豆不改变此结论（雪豆只 Chilled，不 Immobilized；本路径用黄油）；Z_22 carrying 与普通 Z01 都被 5-3 首通允许（5-3 allowedZombies=`ZOMBIE,CONEHEAD_ZOMBIE,LADDER_ZOMBIE`）。

### 3.4 5-3 首通可达性与判定

- `src\Data\Levels\5-3.json`：chooser pool 35 含 `KERNEL_PULT`（黄油 1/4）、`SUNFLOWER`；屋顶 15 预置盆；allowed 含 Z_01/Z_22；Z_01/Z_22 会吃 SUNFLOWER/FLOWER_POT 等非梯目标；玩家可先 KERNEL_PULT 造黄油、再让 Z_01/Z_22 在吃完目标后的 20 tick 走路混合窗内被命中。**5-3 首通可达，不是仅 Core/后门**（本席用真实 bridge 伤害造整格空，黄油用与真实 BUTTER 弹命中完全相同的 `ApplyButterToActor` 入口；并未直接写 `ButteredCounter`）。
- 按 `FIDELITY_GATES.md` G2「状态被打断（冰冻/催眠/吃中打死/掉头/…）必须检查不会残留旧 clip/旧 blend」→ **FAIL，需修复并重新做三遍独立验证**。**建议修法（本席未改任何代码）**：`PlantZombieActors.cs:2189` 冻结分支的 `StepBlendTick` 不应以 `State.LadderPlacing` 为唯一条件——对所有存活僵尸冻结且 `Body.HasActiveBlend` 者按新 `Host.Tick` 恰一次（保留 R117 同 tick guard；不改 AutoAdvance/游标/时钟），并补 StartWalkAnim(20)/其它活跃 blend 的冻结动态断言。

## 4. 5-3 UI 视觉 / 宽屏 / 截图（均 fresh）

- 10 张 PNG：`runs\w5m3r13vis_800\w5m3r13vis_800_[01..05]*.png`、`runs\w5m3r13vis_1280\...`。800/1280 的 **01–04 与 R12 fresh 逐字节相同**（800：`9F62792D…`、`60BB2BE1…`、`DF960352…`、`76306CAE…`；1280：`3A61D219…`、`DFF8D862…`、`C1C6DE9F…`、`AE7E9249…`）→ R117 未改这些画面像素。**仅 05 变**：800 `A357464F4B77F4D6…0389`（596830 B；R12 `CBC14FA7…`）、1280 `B99141A67227007E…D671`（1108522 B；R12 `218D70A5…`），因 R117 在 `Shot("05_...") ` 前追加 butter/IceTrap PLACING 场景（`R105W5M3Probe.cs:672-694`）。
- 本席实际目检：800 的 01–05、1280 的 01/04/05。01 chooser：35 张真池（含 KERNEL_PULT 100、FLOWER_POT 25、CABBAGE_PULT 等）、屋顶街景 Z_01/CONE/Z_22；02 战斗：屋顶斜坡 3×5=15 预置盆、6 卡（SUNFLOWER 50/WALL_NUT 50/TALL_NUT 125/PUMPKIN 125/KERNEL_PULT 100/FLOWER_POT 25）、15 盆落位正常；03 含玉米投手与黄油命中（黄头顶 splat）；04 含 TALL_NUT 上的斜靠梯子、南瓜、向日葵；05 为 R117 追加场景后，仍见 15 盆/6 卡/南瓜/WALL_NUT+梯子/太阳/探照灯等，无白边、撕裂、越框、贴图缺失或错位；1280 只左右多街景（root x=133），画面与 800 内容根一致。
- 宽屏 ENV：800 `root=(0,0) size=(800,600) visible=(800,600) clip=True`；1280 `root=(133,0) size=(800,600) visible=(1066,600) clip=False`（两窗日志 `:32`、`:270`）。无 screen-pixel 玩法证据；CoordinateGate PASS。

## 5. OBS / 限制 / 透明记录

- **首版 scratch 自身错误（非产品 FAIL）**：首跑 800 因 `SnapshotActors()` 的 plant ActorId 是通用 `P_02`/`P_34`（不是 legacy 名 SUNFLOWER/FLOWER_POT），找不到手动选定的 target，导致 8 条 setup FAIL、b0 未进入；只改仓外 scratch 过滤为 P_02/P_34 后重跑 **46 pass / 4 fail**（两窗同）。仅保留最终日志为证据，首跑日志已覆盖。
- 本席只跑 800×600 与 1280×720-Wide，**未跑 HD/全屏/第三窗**；全部 `--mute`，不作听感 PASS；未跑 validate-data/golden/selftest/capability（本席为视觉席，只跑上列 fresh 官方六跑 + Core + 两 gate + diffcheck）。未做完整 20 波自然通关、未逐像素模板匹配新的混合帧（证据是真实 `Sprite.Body.MaxBlendCounter/HasActiveBlend/Cursor/CurrentAnimation` 动态值，沿用前轮方法）。未验证所有旧 W5 OBS，不重开。
- 新 FAIL 的黄油入口：用真实 `IActorCombatBridge.ApplyButterToActor`（`ActorSceneBridge.cs:1844-1852`，`LevelRuntime.Update.cs:508` 打 BUTTER 弹时调同一函数），不是在状态里直接写 `ButteredCounter`；杀整格是真实 `ApplyDamageToActor`。**未另造一发自然 KERNEL_PULT 黄油弹恰落在 20-tick 窗**（弹道排期未穷举）；触发路径已由真实 bridge 伤害+真实黄油 helper 走通，足以证明状态机缺陷；若制作席需要，可再补自然弹道命中。
- 冻结下 IceTrap 用例只覆盖 R117 的 `State.IceTrapTicks>0` 分支（5-3 白天屋顶 Ice-shroom 睡眠、COFFEE_BEAN 不在池，非首通自然）；本席仅把它记覆盖，不计首通 PASS。
- deferred：W5 finished-adventure replay（`WORLD5_SCOPE` §8#11）、磁力×Z22 Ladder（§8#12 到 M4 前）。本席未碰、未声称已修；未重扫 4-1 前或 W4 旧全量。并行 MECH 报告只在 `git status` 见到，未读改。
- 本轮**只新增本文件**；production/test/data 未改、未 commit。开工/落盘前 `git status --porcelain` 空（落盘时仅并行 MECH 报告未跟踪）。Core、两 gate、diffcheck 均 fresh。

## 6. 证据索引

- 官方：`work\w5-m3-review13-visual-r141` 下 `official-runs.txt`、`run-official.ps1`、`core-test.log`、`coord-gate.log`、`levelid-gate.log`、`diffcheck.log`；日志与截图 `D:\all\项目\DSH工作区\runs\w5m3r13vis_{800,1280,m2_800,m2_1280,m1_800,m1_1280}`（M3 800 `build.log`）。
- 独立 scratch：`work\w5-m3-review13-visual-r141\scratchproj\src\Dev\W5Review13VisualProbe.cs`（30176 B，SHA256 `F847BE2C09FFDE29FD7A4DFF0EFFB37157C8E39EB22AC4862B753831EA7C4C71`）、`.tscn`（207 B，`0B13810D3C5B6214B5253121FAD94F279AE38762FD7FD61720E4B2F90ADCCFAB`）；`run-scratch.ps1`（4339 B，`739A15D35328F11F062627C45D43D552C9A183E75E057669217EF07FEB03B446`）；`runs\w5r13v_800\run.log`（192609 B，`276FEA6C126267EA38D5F0F23A5340DD6116CBEFA98D12A6FBC03D3926C92776`，1208 行）、`runs\w5r13v_1280\run.log`（192577 B，`6927146180C0164C0B5AAC45B6A01DCD0EBD050EF991C6F36F44648B58EE8816`，1208 行）、`runs\w5r13v_800\build.log`（86 B，`7E8A9E398046E35D130546DAF363B9EDC96356FC5385C946A01D792A96290C29`，0 错误 / 171 警告，12.69 s）。
- 新 FAIL 关键日志行（800 与 1280 同行号）：`:670` 走路混合起点、`:672` 同 tick bridge 黄油、`:674` oracle FAIL、`:675` 冻结游标/X 保持、`:676` 解冻 FAIL（Z01）；`:891,893,894,895,896`（Z22）；SUMMARY `:898`。R117 复验：`:225,227,235,236,237,238,239`（butter PLACING）、`:449–452,454`（Ice PLACING）。
- 关键源：`PvzpLib\Reanimator.h:55,195`；`PvzpLib\Reanimator.cpp:427-434,505-509,1335-1345`；`Lawn\Zombie.cpp:4400,4634-4657,5284-5389,6591-6594,6658-6662,6754-6763,6800-6814,8524-8562`。
- 关键项目：`src\Presentation\Actors\PlantZombieActors.cs:2178-2195,2302-2305,2534-2538`；`src\Presentation\Reanim\ReanimPlayer.cs:524-537,583-588,1508-1535`；`src\Presentation\Actors\ActorSprite.cs:843-868`；`src\Presentation\Actors\Actor.cs:241-247,741-747`；`src\Level\ActorSceneBridge.cs:1609-1647,1844-1852`；`src\Level\LevelRuntime.Update.cs:508`；`src\Level\LevelRuntime.Advance.cs:110`；`src\Data\Levels\5-3.json:64,71`（pool KERNEL_PULT / allowed LADDER_ZOMBIE）。
- 前轮对照：`docs\INDEPENDENT_W5_M3_REVIEW12_{VISUAL,MECH,DATA}_R141.md`、`docs\W5_M3_R117.md`、`docs\FIDELITY_GATES.md`；`runs\w5m3r12vis_{800,1280}` 的 01–05 用于截图跨轮 SHA 对比。

## 7. 最终判定

**FAIL — W5-M3 第十三轮 视觉 / 坐标 / 宽屏席（审定 HEAD 8988fe3，首通范围）：新 FAIL=1（`W5-M3-R13-VIS-01`，中低，G2；5-3 首通可达，800×600 与 1280×720-Wide 双窗实测一致）。** R117 的 PLACING 冻结 blend 修复经本席独立真窗双窗复验成立（butter + IceTrap）；官方 fresh 六跑、Core 1993/0、gates、fresh build 全绿；5-3 UI/宽屏截图无新问题。但 **非 PLACING 的 `StopEating→StartWalkAnim(20)` 走路混合在黄油冻结期仍把 blend=19 钉住 399 tick，解冻后才从 18 递减到 0**（Z01 与携梯 Z22 双路径、双窗），违反源 `Reanimation::Update` 的无条件 blend 递减与 G2。请打回修复并重做三遍独立验证。deferred（W5 finished replay、磁力×Z22）未计 PASS/FAIL、未声称已修；本席只新增本报告，未改 production/test/data、未 commit。
