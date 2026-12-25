# W5-M3 第十四轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m3-review14-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review14`。
> 项目：`D:\all\项目\PVZGodotZP`；审定代码 **HEAD=`0de7828c8be1bb325f93d588bbb114f67af2d4c8`（`0de7828`，W5-M3 R118 第十三轮唯一 FAIL 全修）**。开工及落盘前 `git status --porcelain` 为空；本席只读 production/test/data、未 commit，仓内只新增本文件。证据根=`D:\all\项目\DSH工作区`（下文无盘符的 `work/`、`runs/` 相对此根）；原版对照=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 已读：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §0/§2/§8（首通、§8.11 finished replay deferred、§8.12 磁力×Z22 defer）；`W5_M3_R105..R118.md`（R116/R117/R118 全文，R105–R115 标题/结论/修复点）；`INDEPENDENT_W5_M3_REVIEW1..13`（各席结论、VISUAL 全文、R13 全文）；`INDEPENDENT_W5_M2_REVIEW15..17` 三席结论；`git show HEAD`（R118 源码/探针/测试 diff 全读）。
> 范围：只验 **5-3 / 5-2 / 5-1 边界与 R118 近期改动**；**首通**范围。W5 finished-adventure replay 按 `WORLD5_SCOPE` §8#11 明确 deferred；磁力×Z22 Ladder 按 §8.12 defer 到 M4 前、不阻断 M3、未改、不声称已修；未重扫 4-1 之前或第四大关旧全量。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第十四轮 视觉 / 坐标 / 宽屏席（审定 HEAD 0de7828，首通范围）：新 FAIL = 1 条（`W5-M3-R14-VIS-01`，低，G2 动画同 tick 时序）。**

| 新 FAIL | 严重度 | 一句话 |
| --- | --- | --- |
| **W5-M3-R14-VIS-01** | 低（G2；1 个 100Hz tick 的 blend 连扣 2 次；5-3 首通可达） | **R118 把 frozen body blend 时钟泛化到所有状态，但同 tick guard `_lastBodyBlendHostTick` 只写在 PLACING（`:2306`）与 walk/climb（`:2431`）分支。** `Attacking` 的 `SeekEatFrame` 每 tick 已在 `ActorSprite.cs:1114-1115` 调 `StepBlendTick()`（消耗本 tick 的一次 `UpdateReanim` 递减），却不写 guard；本 tick 经真实 bridge `ApplyButterToActor` 黄油命中时，`ActorSceneBridge.cs:1850` 的立即 `SyncVisualFrame()` 进 frozen 分支（`:2192-2196`），见 guard(1583) != Host.Tick(1586) → 再 `StepBlendTick()` 一次。真窗：tick 1584 Attacking `blend=20` → 1585 `19` → **1586 `EatingActive=true, blend=18`**；额外普通 Sync 仍 18；真实 `ApplyButterToActor` 后 **`17`（Δ−1，counter=400，guard 1583→1586，tick=1586，clip=anim_eat）**；之后冻结每 tick 16→0，**blend 在 k17 就到 0（不重扣应在 k18）**，整个 eating 20-tick blend 提前 1 tick 结束。800×600 与 1280×720-Wide 逐字相同。 |

- **R118 的 walk/climb 修复经本席独立真窗双窗复验成立**（fresh seeds 2026121403/04/05）：普通 Z_01 与携梯 Z_22 的 `StopEating→StartWalkAnim(20)`：T0 `blend=19`，`ApplyButterToActor` 后仍 19（同 tick 不重扣），冻结 k1=18、k18=1、k19=0、k399=0（每 tick 恰一次；k1 额外两次 Sync 仍 18），399 tick 内 `ButteredCounter=400−k`、local/cursor/X/speed/anim/clip/AutoAdvance 全程不动；k400 解冻 `counter=0, blend=0, Phase Walking, X<x0, local 已动, clip=原走动画`。`eating→AddLadder→BeginClimb`：T0 `LadderClimbActive/PhaseWalking/EatingActive=false/clip=anim_walk/blend=19/alt=0`，Apply 后仍 19；冻结序列同上、alt/X/local/cursor 不动；k400 `alt=0.8, X<x0, local moved, climb=true, blend=0`；k409 `alt=8.000001, blend=0`。R117 PLACING butter + IceTrap 回归也 PASS（total 450、ladder/climb/useCol2/shield0）。
- **fresh 官方六跑全绿**：`R105W5M3Probe` 800×600 / 1280×720-Wide 各 **98 pass / 0 fail**（99 行 PASS+SUMMARY，归一后 diff=0）；`R93W5M2Probe` 各 **136 / 0**；`R49W5M1Probe` 各 **144 / 0**、`VALUES` 各 **91 / 0**、digest `9C054AD5209480E2` len1068 同值。Core **1995 passed / 0 failed / 0 skipped**；CoordinateGate PASS（205 files）、LevelIdGate PASS（185 files）；fresh build **0 errors / 168 warnings**（21.90 s）；`git diff --check HEAD~1 HEAD` exit0。
- **5-3 UI / 宽屏目检无新问题**：fresh 10 PNG；800 与 1280 的 **01–04 与第 13 轮逐字节相同**；仅 05 因 R118 在快照前追加了 FROZENWALK/FROZENCLIMB 场景而变（800 `840CDB2C…C666`，1280 `48EDB064…9C13`）。本席亲自目检两张 05：屋顶/6 卡/预置盆/向日葵与 WALL_NUT/南瓜/斜靠梯子/太阳正常，1280 只多左右街景（root x=133），无白边、缺件、越框或错位。800 `root=(0,0) size=(800,600) visible=(800,600) clip=True`；1280 `root=(133,0) size=(800,600) visible=(1066,600) clip=False`（两窗日志 `:32`、`:270`）。
- **新 FAIL 是 R118 同一修复机制里漏掉的兄弟状态，不是 R118 前就正确的行为回退**：R118 前 Attacking/Eating 冻结时 blend 完全不动（旧 bug 类）；R118 泛化后开始按 host tick 扣，但命中 tick 因缺 guard 多扣一次。按 FIDELITY_GATES G2「状态被打断（冰冻/…）必须检查不会残留旧 clip/旧 blend」与逐 tick 动画时序要求判 **FAIL**，建议打回修复并重做三遍独立验证。

## 1. 本轮 fresh 官方双窗（本席实跑）

Runner=`work\r142-chooser-rerun.ps1`（M2 沿用 locale-neutral 副本 `work\r142-chooser-rerun-r13data.ps1`）；驱动 `work\w5-m3-review14-visual-r141\run-official.ps1`（SHA256 `A35136853F0C3A99095F948E44CC7D887179423F38EB43E28E21DF238D8AF6B7`）；回执 `official-runs.txt`（6 条 rc=0 + `ALL_RUNS_DONE`，SHA256 `44D2821BCFFF9AAFC8B86107AE709C6AFEBC2E5A1E133F9B0697992A0A87B48F`）。全部 Godot `--mute`。800 首跑内 `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` → `runs\w5m3r14vis_800\build.log`（`4D455011E566C60AF6FA2038222DE1D7254C52C88E7E0ACA99B2AF0A520C9B23`；**0 errors / 168 warnings / 21.90 s**）；其余 5 跑 `-NoBuild` 复用同一 fresh DLL。

| 检查 | 结果 | 证据（相对 DSH工作区）及 SHA256 |
| --- | --- | --- |
| `R105W5M3Probe` 800×600 | exit0；**98 / 0**；828 行；124489 B；`:32` env；`:668` SUMMARY | `runs\w5m3r14vis_800\run.log`，`DEB9CA6FD7B4AD5F3E9EE8D7C2FCC53EA706E671FFD26E2627EC525FB978A1DA` |
| `R105W5M3Probe` 1280×720-Wide | exit0；**98 / 0**；828 行；124577 B；`:32` env；`:668` SUMMARY | `runs\w5m3r14vis_1280\run.log`，`D99B5A550B9D7F94B796DE39306B5B7AF08D52BCC66157B6737ED77DEFFED075` |
| `R93W5M2Probe` 800×600 | exit0；**136 / 0**；3947 行；598613 B；`:3160` SUMMARY | `runs\w5m3r14vis_m2_800\run.log`，`6B1E654DB2D60E191D06F15D6A84205E111C374D47BE300B4F14720BE53B47BA` |
| `R93W5M2Probe` 1280×720-Wide | exit0；**136 / 0**；3953 行；599567 B；`:3168` SUMMARY | `runs\w5m3r14vis_m2_1280\run.log`，`B89733A36BF9032EEF22AE116AA00F543E502A31368BAF2EC65BC48C94DEAA17` |
| `R49W5M1Probe` 5-1 800×600 | exit0；**144 / 0**；VALUES **91 / 0**；digest `9C054AD5209480E2` len1068；`:2414` SUMMARY | `runs\w5m3r14vis_m1_800\run.log`，`DEEA0A4D2CEF6E49AF39050BEF58CAB8300A56A7C782DBE079E28241BEBD5929` |
| `R49W5M1Probe` 5-1 1280×720-Wide | exit0；**144 / 0**；VALUES **91 / 0**；同 digest `9C054AD5209480E2` len1068；`:2414` SUMMARY | `runs\w5m3r14vis_m1_1280\run.log`，`28B4666BA7C83760CBD21E09C836C69957B601FC419A6992783D0D3A75194BC7` |
| Core 全量 `dotnet test … --no-build --nologo` | exit0；**1995 passed / 0 failed / 0 skipped**；23 s | `work\w5-m3-review14-visual-r141\core-test.log`，`3E697CC19DE6129EC4675207288C80D7125AEDF3E2005CA49D714B5AB12C4D52` |
| CoordinateGate / LevelIdGate | 各 PASS（205 / 185 files，exit0） | `coord-gate.log` `8DBEC905EE1A9E4B4E4148A561EBEA7942F9AF18B0DE1EA97AFE52043AB8A42F`；`levelid-gate.log` `76579964643719C87F33821A6738B909D36AC0159D6234904D00A51D5F59D955` |
| `git diff --check HEAD~1 HEAD` | exit0，0 B | `work\w5-m3-review14-visual-r141\diffcheck.log`，`E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855` |

- 六份 Godot 日志尾 `===== META exit=0 timedOut=False`；无真实 FAIL 行。M3 两窗 99 条 `^R105M3 (PASS|SUMMARY)` 行按位置配对，归一 tag/out/visible 后 **diff=0**（仅 `window visible size | visible=800x600` 与 capture 输出目录两处环境性差异）。R105 两窗 R118 行在 `:650,657,661,664`（双窗同行号）。R49 中 4 条匹配 `^R49 .*FAIL` 的文本均为 `R49 PASS` 标题含 legacy late-fail 字样 + `VALUES fail=0` + `SUMMARY fail=0`，非失败。
- R105 fresh 800 的 R118 官方行：`:657` FROZENWALK PASS（T0 blend19 active，immediate Apply 仍 19，k1=18/k18=1/k19=0/k399=0，thaw k400 blend0，k409 blend0）、`:664` FROZENCLIMB PASS（同序列，k400 alt.8，k409 alt 8.000001）；R117 行 `:640,646` 仍 PASS。

## 2. R118 目标修复的独立真窗复验（本席自写 scratch，真 5-3）

仓外 scratch 副本=`work\w5-m3-review14-visual-r141\scratchproj`（src 与 HEAD `0de7828` 全量同步，只新增 `src\Dev\W5Review14VisualProbe.cs`（`82518050246ED61E9A1A3ACEE3467B4AF83F231DEC4DE1A4870AF3E88FFBCD28`）/.tscn（`F6CCEFE593392B0188A12CC0E996031E3A18BFC50F96CA6A86629BFE3AF8F773`）及 `run-scratch.ps1`（`3D5E6B9C013527F9DAAF88CFE5E05B9F95DBB0E572DE618750500891505D7D31`）；不改主仓）。真实非 headless 窗口、`Engine.TimeScale=0`；每个用例新建真实 5-3 `LevelScene`（真实 chooser 35 张→指针选 6 卡→start→20 波 Battle），真实预置盆上真种植物/杀植物、`rt.Step` 驱动；**hot loop 每步后只读 `Actor.Tick` 自带 Sync 后的真实 `Sprite.Body`，不手动 Sync**（仅专门做同 tick 重复 Sync 断言时调用）。全部新 seed `2026121401..2026121406`。

| 用例（新 seed） | 实测（800×600 与 1280×720-Wide 逐字相同；800 行号） | 结果 |
| --- | --- | --- |
| `ButterPlacing` 2026121401：5-3 真 chooser→真种 WALL_NUT(2,0)，Z_22 x330；PLACING T0 后真实 bridge 黄油 | `:221` T0 `clip=anim_placeladder cursor=.22 blend=9 active auto=false time=.02 animTicks=1 rem=50`；Apply 后仍 9/counter400/placing；`:229` 冻结 399t `blend 9−k`（k1=8A、k9=0、k399=0；k1 额外两次 Sync 仍 8）且 clock/cursor/X 不动；`:230` k400 `.04/.44/2/rem49/blend0`；`:231` k409 `.22/2.42/11/0/rem40`；total **450** → ladder(2,0)/climb/useCol2/shield0 | **PASS** |
| `IcePlacing` 2026121402：row2 PUMPKIN；T0 后设真实 `IceTrapTicks=400` 再 Sync | T0 blend9/Sync 后仍9；`:443` 冻结 399t blend 9−k（k1=8A/k9=0/k399=0）counter 400−k，clock/cursor/X 不动；k400 `.04/.44/2/rem49/blend0`；total 450 ladder(2,2)/climb | **PASS** |
| `ButterWalk` Z_01 2026121403（row0）：SUNFLOWER(2,0)+FLOWER_POT 被真实 bridge 伤害清空 → StopEating → StartWalkAnim20 | `:660` T0 `Phase Walking/EatingActive=false clip=anim_walk2 blend=19 active local=.100416556 cursor=.100416556 x=230.43509`；`:662` Apply 后 `blend=19/19`（同 tick 不重扣）counter400 auto=false；`:664` k1=18A,k2=17A,k18=1A,k19=0f,k399=0f、k1 重复 Sync 仍 18、`misBlend=0`；`:665` 399t `counter=400−k, local/cursor/X/speed/anim/clip/AutoAdvance` 全不变（frozenBad=0）；`:666` k400 `counter0, x=229.11157<x0, local=1.10458, clip=anim_walk2, blend0`，k409 blend0 | **PASS** |
| `ButterWalk` Z_22 carrying 2026121404（row1） | `:882` T0 `clip=anim_ladderwalk blend=19 local=.34783468 cursor=.34783468 x=240.84424`；`:884` Apply 后仍 19；`:886` k1=18A…k18=1A…k19=0f…k399=0f；`:887` 399t 全冻；`:888` k400 `x=235.79758<x0, local=3.826181, clip=anim_ladderwalk, blend0` | **PASS** |
| `ButterClimb` Z_01 2026121405（row4）：吃 WALL_NUT → AddLadderAt(2,4) → 下一吃拍 BeginClimb（jump=3） → T0 后黄油 | `:1100` T0 `clip=anim_walk, blend=19, local=.10040501, alt=0, LadderClimbActive=true, Phase Walking`；`:1101` Apply 后仍19/counter400；`:1103` k1=18A,k18=1A,k19=0f,k399=0f，k1 重复 Sync 仍18，399t alt/X/local/cursor 全冻；`:1104` k400 `alt=0.8, x=224.33255<x0=230.7687, local=1.10445, climb=true, blend0`；k409 `alt=8.000001, blend0` | **PASS** |
| `ButterEating` Z_01 2026121406（row2，新角度）：吃 WALL_NUT 中 `EatingActive=true` 且 body blend 活跃时，经真实 bridge `ApplyButterToActor` 命中 | `:1315` history `att=20/-/anim_eat → t0=19/- → t1=18/E/anim_eat`；`:1317` pre `blend=18, clip=anim_eat, eating=True, EatAnimTime=.026999999, cursor=1.053, guard=1583, tick=1586`；`:1318` `applied=True, blendBefore=18, afterPlainSync=18, afterApply=17, counter=400, auto=False, guardAfter=1586, tick=1586`；`:1319` FAIL（delta −1）；`:1320` 之后 frozen 每 tick 一次 16→0（k17=0f；命中前每 tick 一次正常节拍，若不重扣应 k18 才 0）；冻结期 EatAnimTime/X/cursor 不动；`:1323` SUMMARY pass=65 fail=1 | **FAIL（新 W5-M3-R14-VIS-01）** |

- `run-scratch.ps1` 以 `--wide=1` 复跑同 6 场景：`runs\w5r14v_800\run.log`（1770 行，281586 B，`38EB2C6416E04E0AB9A4599236A39B25294791CC6A49800B95D66A282523AC7B`）与 `runs\w5r14v_1280\run.log`（1758 行，279956 B，`F18CC7CBB5F3E7E7D236AF02F08412C5A8F6CDE97ABDDCF39EE1740DAEAAC914`）均 **SUMMARY pass=65 fail=1**（FAIL 行因 `GD.Print`+`GD.PrintErr` 各打印一次）；两窗 76 条 `^R14V` 行中仅 `visible size` 行 ENV 不同，其余逐字相同。scratch build `runs\w5r14v_800\build.log` `70B9B930536A388279E56D2C200B798C5677F1539FB4E60787DB6A5F26B80D25`：0 errors / 170 warnings / 10.88 s。

## 3. 新 FAIL 详证 — W5-M3-R14-VIS-01：黄油命中正在 eating blend 的僵尸时，同 tick blend 连扣 2 次

### 3.1 原版：每个 100Hz tick 只有一次 `UpdateReanim → Reanimation::Update` 递减，且在本 tick 的投射物命中之前

- `Lawn\Board.cpp:4981-5002` `Board::UpdateGameObjects()` 顺序：plants `4983-4988` → **zombies `4990-4995`** → **projectiles `4997-5002`**。同一 tick 内僵尸 `Zombie::Update()`（`Zombie.cpp:4311-4402`）先跑完（含 `UpdatePlaying` `4649-4657` 与末尾 `UpdateReanim()` `4400`）；随后弹丸 `Projectile::Update()` 才命中调用 `ApplyButter()`。
- `Zombie::UpdateReanim()`（`Zombie.cpp:5284-5390`）在冻结时仍会执行：`UpdatePlaying` 在 `IsImmobilizied()` 时跳过 actions（`4649-4657`），但 `Update` 的外层结构仍走到 `Animate()` 与 `4400 UpdateReanim()`；`5389 aBodyReanim->Update();`。
- `PvzpLib\Reanimator.cpp:505-509`：`Reanimation::Update()` 末尾对每个 track **无条件** `if (aTrack->mBlendCounter > 0) aTrack->mBlendCounter--;`（不在 `mAnimRate>0` 的 gate 内）。
- `Zombie.cpp:8524-8562` `ApplyButter()`：设 `mButteredCounter=400` → `UpdateAnimSpeed()` → 速率0，但 `ApplyButter()` 内不再调 `Reanimation::Update`。所以命中 tick 的 blends 计数 = 僵尸 `Update` 已扣的 1 次；下一 tick 的 `UpdateReanim` 再扣 1 次。**不存在「命中即再扣一次」的原版行为。**

### 3.2 项目 HEAD 0de7828：guard 只写在 frozen / PLACING / walk 分支，Attacking 分支漏写

- `src\Presentation\Actors\PlantZombieActors.cs:2180-2197`：冻结分支（`IceTrapTicks>0 || ButteredCounter>0`）→ `HoldBodyForIceTrap()` → `:2192-2196` `if (Sprite?.Body is { } frozenBody && Host.Tick != _lastBodyBlendHostTick) { _lastBodyBlendHostTick = Host.Tick; if (frozenBody.HasActiveBlend) frozenBody.StepBlendTick(); }` → `return;`。
- `_lastBodyBlendHostTick = Host.Tick` 全仓仅 3 处赋值：`:2194`（frozen 分支自身）、`:2306`（`LadderPlacing` seek 后，R117）、`:2431`（默认 `GaitDriven && ActiveWalk is not null` 的 `SeekWalkFrame` 后，R118）。**Attacking 分支（`:2312-2350`）无 guard 赋值**：`:2343 if (!canSeek || !Sprite.SeekEatFrame(State.EatAnimTime, eatSpeed, eatClipOverride))`。
- `src\Presentation\Actors\ActorSprite.cs:1099-1116` `SeekEatFrame`：`:1114-1115 if (!switched && (…) normalized changed) Body.StepBlendTick();` —— 每个非切换 tick 用 `EatAnimTime` 变化消耗一次 blend；这正对应本 tick 的 `UpdateReanim`。
- 实际调用顺序：`src\Level\LevelRuntime.Advance.cs:110` `Bridge.Tick(Tick)`（先跑全部 actor，含 `Attacking` 的 `SeekEatFrame→StepBlendTick`，此时 `Host.Tick=1586`）→ `LevelPhase.Battle` 的 `UpdateBattle()` → `LevelRuntime.Update.cs:508` `if (lob.ProjectileId == "BUTTER") combat.ApplyButterToActor(lobZombie.Handle);` → `src\Level\ActorSceneBridge.cs:1844-1852`：`ActorSimulation.ApplyButter(actor.State, this)` 成功后 `actor.SyncVisualFrame();` → `PlantZombieActors.cs:2192` frozen 分支见 `Host.Tick (1586) != guard (1583)` → 又 `StepBlendTick()` 一次。**同 tick（Host.Tick 1586）内 blend 18→17，而本 tick 的正常 SeekEatFrame 已经把它 19→18。**
- 与 R118 自己写在 `:2431` 的注释/`docs/W5_M3_R118.md` 原则（“normal seek already consumed this tick's blend decrement; a same-tick ApplyButter Sync must not double-decrement”）不一致——`Attacking` 的 eating blend 是同一条 `UpdateReanim` 时钟，却没有 stamp。

### 3.3 独立真窗复现（800×600 与 1280×720-Wide 逐字相同；新 seed 2026121406）

真 5-3：真实 chooser 35 张 → 选 6 卡（含 KERNEL_PULT）→ 预设花盆上 `WALL_NUT(2,2)` → `SpawnZombieAtForTest("Z_01", 330, 2)` → 真吃到 `EatingActive=true`；不手写 ButteredCounter。

| 时刻 | 真实 `Sprite.Body` / State（两窗同值） |
| --- | --- |
| tick 1584 Attacking pose 首 tick | clip=`anim_eat`, blend=**20**, `EatingActive=false`, `EatAnimTime` 已开始 |
| tick 1585（pre-beat） | blend=**19**, `EatingActive=false`, clip=`anim_eat` |
| **tick 1586（命中 tick，Step 已返回）** | `EatingActive=true`, clip=`anim_eat`, **blend=18**, `EatAnimTime=0.026999999`, `Body.Cursor=1.053`, `X` 冻结前值；`_lastBodyBlendHostTick=1583`（≠ tick 1586） |
| 同一 tick 再调普通 `node.SyncVisualFrame()`（未冻结） | blend 仍 **18**（幂等；SeekEatFrame 的 normalized 未变 → 不再 StepBlendTick） |
| 随后同 tick 调真实 bridge `c.ApplyButterToActor(handle)`（`LevelRuntime.Update.cs:508` 的同一函数） | applied=**true**, `ButteredCounter=400`, `AutoAdvance=false`, **blend=17（−1）**, `_lastBodyBlendHostTick=1586`, tick=1586, clip=`anim_eat` |
| 之后冻结 k=1..25 | blend 每 tick 恰 1 次：k1=16A, k2=15A, k3=14A, k4=13A, k18=0f；`hitZeroAtK=17`（若不重扣，从 18 起应 k18 才 0）；`counter=400−k`、`EatAnimTime=.026999999`、`X`、`cursor` 全程不变（frozenBad=0） |

关键日志（800 `runs\w5r14v_800\run.log`；1280 同号同值 `:1315/:1317/:1318/:1319/:1320`）：

```
:1315 R14V W5R14VEatZ01-HIST att=20 eat=False ph=Attacking t0=19/-/anim_eat t1=18/E/anim_eat
:1317 R14V W5R14VEatZ01-STATE pre: blend=18 active=True clip=anim_eat eating=True EatAnimTime=0.026999999 cursor=1.053 guard=1583 tick=1586 guardEqTick=False
:1318 R14V W5R14VEatZ01-APPLY: applied=True blendBefore=18 afterPlainSync=18 afterApply=17 counter=400 auto=False guardAfter=1586 tick=1586
:1319 R14V FAIL W5R14VEatZ01 EAT-NEW: ApplyButterToActor's immediate Sync in the hit tick must NOT decrement the body blend again ... | before=18 afterPlainSync=18 afterApply=17 (delta=-1) counter=400 guardBefore=1583 guardAfter=1586 tick=1586 clip=anim_eat
:1320 R14V PASS ... EAT frozen steps k1..k25 | bad=0 frozenBad=0 after=17 hitZeroAtK=17 seq=k1=16A,k2=15A,k3=14A,k4=13A,k18=0f,k19=0f,k20=0f
```

### 3.4 5-3 首通可达性 / 严重度 / 修法方向

- **可达**：`src\Data\Levels\5-3.json` pool 35 含 `KERNEL_PULT`（黄油 1/4）、allowed `ZOMBIE,CONEHEAD_ZOMBIE,LADDER_ZOMBIE`；KERNEL_PULT 的黄油弹可命中任何正在吃植物的僵尸，进食 blend 窗口是 `StartEating` 后约 20 个 100Hz tick（此例 `EatingActive` 首 tick 即命中即复现）；无后门、无直接写 State 字段；触发入口正是 `LevelRuntime.Update.cs:508` BUTTER 分支所用的 `ApplyButterToActor`。
- **严重度 低**：不影响玩法/RNG/坐标；只在命中 tick 的 20-tick eating blend 把 factor 多推进一档（此真窗 tick 1586 的 blend 从 18 变 17，之后 blend 提前 1 tick 归零）。但 FIDELITY_GATES G2 要求逐 tick 衔接精确，前轮同类「1 tick 早/晚」也判 FAIL，因此本席计 **新 FAIL = 1**，建议修复后重做三遍独立验证。
- **建议修法（未改任何代码）**：在 `PlantZombieActors.cs` Attacking 分支 `Sprite.SeekEatFrame(...)` 成功之后（与 `:2431` walk 分支同一语义）stamp `_lastBodyBlendHostTick = Host.Tick;`，使 `ApplyButterToActor` 的同 tick 立即 Sync 幂等；并顺带审计其它会 `Body.StepBlendTick()` 的 body seek 分支（`SeekVaultJumpFrame`、`SeekTimedClipFrame/AtTime`、`SeekSnorkelBodyFrame` 等）是否同样缺 stamp（本席只对 Attacking eating 做了动态确证，其余未计 FAIL）。

## 4. 5-3 UI 视觉 / 宽屏（均为 fresh）

- 10 张 PNG：`runs\w5m3r14vis_800\w5m3r14vis_800_[01..05]*.png`、`runs\w5m3r14vis_1280\...`。800/1280 的 **01–04 与第 13 轮逐字节相同**（800：`9F62792D…1D82`、`60BB2BE1…09C4`、`DF960352…5C0A`、`76306CAE…CFC1`；1280：`3A61D219…B055`、`DFF8D862…BA1C`、`C1C6DE9F…7FC5`、`AE7E9249…1A6E`）→ R118 未改这些画面像素；R13 已目检通过。**仅 05 变**：800 `840CDB2CA9315D09E7D924B12AE4F833C1F2FF0FAD2E69ADFEFB1338BF1AC666`（564364 B），1280 `48EDB0647FE8D8CDC473737C67691D2F9FAA792C1CBF0BD1D8CFDCC3BCD79C13`；因 R118 在 `Shot("05_...")` 前追加 FROZENWALK/FROZENCLIMB 场景（R105W5M3Probe.cs 新增）。
- 本席亲自目检 800 与 1280 的 05：屋顶斜坡/15 盆、6 卡（SUNFLOWER 50/WALL_NUT 50/TALL_NUT 125/PUMPKIN 125/KERNEL_PULT 100/FLOWER_POT 25）、卡槽外阳光 450、向日葵/WALL_NUT/南瓜/斜靠梯子/太阳可见，1280 左右多街景（root x=133），无白边、撕裂、越框或贴图缺失。01–04 未重复目检（与 R13 逐字节同）。
- 宽屏 ENV：800 `root=(0,0) size=(800,600) visible=(800,600) clip=True`；1280 `root=(133,0) size=(800,600) visible=(1066,600) clip=False`（两窗日志 `:32`、`:270`）。无 screen-pixel 玩法证据；CoordinateGate PASS；M3 双窗 99 行归一 diff=0。

## 5. OBS / 限制 / 透明记录

- **本席 scratch 首跑自身 bug（非产品 FAIL）**：Climb 用例最初把 `k400Alt` 在 k=1..409 整个循环结束后才读（拿到 k409 的 8.000001），误报 k400 alt 期望 .8 的 FAIL；改为在 k==400 时立即读 `z.Altitude` 后复跑，两窗均 **k400 alt=0.8 PASS**（最终日志已覆盖首跑，只保留最终日志；seed 未变）。
- 本席只跑 800×600 与 1280×720-Wide，未跑 HD/全屏/第三窗；未跑 validate-data/golden/selftest/capability（视觉席范围）；未自然打完整 20 波；未做听感/录波；未逐像素模板匹配 blend 渲染结果（证据为真实 `Sprite.Body.MaxBlendCounter/HasActiveBlend/Cursor/CurrentAnimation`、`EatAnimTime`、`ButteredCounter`、`_lastBodyBlendHostTick` 动态值）。
- 未对其它非 walk/非 PLACING 的 body-blend 状态（Vaulting/Snorkel/TimedClip 等）做动态断言；静态读码显示它们也走 `StepBlendTick` 而仅在 frozen 分支/PLACING/walk 处 stamp guard，建议修复时一并审计（不计新 FAIL）。
- 未另造自然 KERNEL_PULT 黄油弹恰落在 eating blend tick 的弹道；触发使用与真实 BUTTER lob 命中完全相同的 `ApplyButterToActor` 入口（`LevelRuntime.Update.cs:508`）及真实 5-3 场景；EatingActive 状态与 blend 为真实模拟。
- deferred（W5 finished-adventure replay §8#11、磁力×Z22 Ladder §8.12）未改、未计 PASS/FAIL、未声称已修。未重扫 4-1 之前与 W4 旧全量。
- 本轮只新增本文件；production/test/data 未改、未 commit。

## 6. 证据索引

- 官方：`work\w5-m3-review14-visual-r141\` 下 `run-official.ps1`、`official-runs.txt`、`core-test.log`、`coord-gate.log`、`levelid-gate.log`、`diffcheck.log`；日志与截图 `D:\all\项目\DSH工作区\runs\w5m3r14vis_{800,1280,m2_800,m2_1280,m1_800,m1_1280}`；`runs\w5m3r14vis_800\build.log`。
- 独立 scratch：`work\w5-m3-review14-visual-r141\scratchproj\src\Dev\W5Review14VisualProbe.cs`（hash 见 §2）、`.tscn`；`run-scratch.ps1`；`runs\w5r14v_800\run.log`、`runs\w5r14v_1280\run.log`、`runs\w5r14v_800\build.log`。
- 新 FAIL 关键日志行：800/1280 同号 `:1315,1317,1318,1319,1320,1321,1323`；R118 复验 PASS 行：800 `:660,662,664,665,666`（WalkZ01）、`:882,884,886,887,888`（WalkZ22）、`:1100,1101,1103,1104`（Climb）、`:229,443`（PLACING/Ice k1..k399）。
- 关键源：`Lawn\Board.cpp:4981-5002`；`Lawn\Zombie.cpp:4311-4402,4400,4649-4657,5284-5390,5389,8524-8562`；`PvzpLib\Reanimator.cpp:505-509`；`PvzpLib\Reanimator.h:55`。
- 关键项目（HEAD 0de7828）：`src\Presentation\Actors\PlantZombieActors.cs:1601,2180-2197,2306,2312-2350,2343,2431`；`src\Presentation\Actors\ActorSprite.cs:1099-1116,1114-1115`；`src\Level\LevelRuntime.Advance.cs:110`；`src\Level\LevelRuntime.Update.cs:508`；`src\Level\ActorSceneBridge.cs:1844-1852`；`src\Data\Levels\5-3.json` pool 含 KERNEL_PULT / allowed 含 Z_01,Z_02,Z_22；`docs\W5_M3_R118.md`、`docs\W5_M3_R117.md`。
- 前轮对照：`docs\INDEPENDENT_W5_M3_REVIEW13_VISUAL_R141.md`（R13-VIS-01 修复对象）、`docs\W5_M3_R118.md`；`runs\w5m3r13vis_{800,1280}` 的 01–05 用于跨轮截图 SHA 对比。

## 7. 最终判定

**FAIL — W5-M3 第十四轮 视觉 / 坐标 / 宽屏席（审定 HEAD 0de7828，首通范围）：新 FAIL=1（`W5-M3-R14-VIS-01`，低，G2；5-3 首通可达，800×600 与 1280×720-Wide 实测一致）。** R118 的 walk/climb 冻结 blend 修复（StopEating→StartWalkAnim20 的 Z_01/Z_22、eating→BeginClimb）与 R117 的 PLACING/Ice 回归经本席独立真窗双窗复验 PASS；fresh 官方六跑、Core 1995/0、gates、fresh build 全绿；5-3 UI/宽屏截图无新问题。但 **R118 的同 tick guard 漏写 Attacking（SeekEatFrame）分支**：黄油经真实 `ApplyButterToActor` 命中正在 eating blend 的僵尸时，命中 tick 的 blend 连扣两次（18→17，而源本 tick 只一次；随后 k17 就归零而非 k18），违反源 `Board::UpdateGameObjects` 的 zombies→projectiles 顺序与每 100Hz 一次 `Reanimation::Update` 的递减。请打回修复并重做三遍独立验证。deferred（W5 finished replay、磁力×Z22）未计 PASS/FAIL、未声称已修；本席只新增本报告，未改 production/test/data、未 commit。
