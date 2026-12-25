# W5-M3 第六轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m3-review6-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review6`。
> 项目：`D:\all\项目\PVZGodotZP`；审定基线 **HEAD=`2d4c8dc9b57b57ed3c26ad777cd65fc467560deb`**（`2d4c8dc`，W5-M3 第五轮复审全修 R110）。开工 `git status --porcelain` 为空；本席只读 production/test/data、未 commit；仓内只新增本文件（落盘时另有并行 DATA/MECH 席的未跟踪报告存在，非本席改动）。
> 仓外证据根=`D:\all\项目\DSH工作区`（下文相对路径默认相对此根）；原版对照=`work\pvz_research\_src\PvZ-Portable\src`（下称“源”）。

已读/核对：`docs\FIDELITY_GATES.md` 全文；`WORLD5_SCOPE.md` 首通范围与 §8.12 defer；`W5_M3_R110.md`、`R109.md`、`R108.md`、`R105.md`；`INDEPENDENT_W5_M3_REVIEW1..5_VISUAL_R141.md`；REVIEW5 MECH/DATA 的 FAIL 表；R110 区间 `git diff 5f840fc..HEAD -- src` 全读；源 `Zombie.cpp` 6722-6822（StartEating/StartWalkAnim/StopEating）、6858-6902（CheckIfPreyCaught）、7044-7057（EatPlant 梯子分支 / StartEating）、4404-4433（UpdateClimbingLadder）、4649-4657（UpdatePlaying）、6649-6702（UpdateAnimSpeed）；`PvzpLib\EffectSystem.cpp:101-114`；`PvzpLib\Reanimator.cpp:427-434`；项目 `WalkerComponent.cs` 171-200 / 259-380 / 415-549、`LadderComponent.cs` 1-85 / 180-210、`PlantZombieActors.cs` 2267-2415、`ActorSprite.cs` 843-866、`ReanimPlayer.cs` 1395-1543。

范围：只验 5-3 / 5-2 / 5-1 / R109→R110 近期改动；**首通**范围；W5 finished-adventure replay 按 `WORLD5_SCOPE` 明确 deferred；磁力吸 Z22 按 §8.12 lead 裁定 defer 到 M4 前、不阻断 M3、不声称已修；未重扫 4-1 之前或第四大关旧全量。

## 0. 结论（先给 lead）

**FAIL（W5-M3 第六轮 视觉 / 坐标 / 宽屏席，审定 HEAD 2d4c8dc，首通范围）— 新视觉产品 FAIL 1 条：`W5-M3-R6-VIS-01`（爬梯期间行走步态游标不前进：整段爬梯步行动画定格）。**

| 新 FAIL | 严重度 | 一句话 |
| --- | --- | --- |
| **W5-M3-R6-VIS-01** | 中（G2 动画/状态呈现；5-3 首通必现） | `LadderClimbRules.BeginClimb` 置 `ComponentOwnsWalk=true` 后 `WalkerComponent.Tick` 在 `:173` 早退，`AdvanceGait` 不再运行 → `WalkFrame/WalkFrameCursor`（→`WalkLocalFrame`）在整个爬梯（0.8/tick 从 0 到 90，约 112 tick=1.12 s）内**一个值都不变**；呈现对 GaitDriven 僵尸每帧 `SeekWalkFrame(anim, State.WalkLocalFrame, …)` 且 `Body.AutoAdvance=false`，于是每帧 seek 同一帧 → 爬梯僵尸在升高/左移时身体与腿完全定格。原版每 tick `EffectSystem::Update→Reanimation::Update` 对所有非 attachment reanim 做 `mAnimTime += 0.01*mAnimRate/mFrameCount`，`UpdateClimbingLadder` 只改 altitude/mPosX，不停动画。Z22 自己放梯后的爬梯与普通 Z_01 走入已有梯子两条路径都中；R109“已在吃→梯后来”路径还叠加 blend20 不递减（§2.4）。 |

**本轮所有 fresh 官方门禁/探针全绿、第五轮 VIS PASS 复验成立**（§1–§3）：M3 **72/0 ×2**、M2 **136/0 ×2**、M1 **144/0 ×2**（digest 未变）、build 0 warning/0 error、Core **1975/0**、CoordinateGate PASS(205) / LevelIdGate PASS(185)、`git diff --check` exit0；5-3 十张 fresh 截图目检、黄油/梯子模板匹配与 133 偏移复核通过；01–04 与第五轮逐字节相同。**但 72/0 的官方探针从未读过 `WalkLocalFrame` 或爬梯中帧（`R105W5M3Probe.cs` 全文件无 WalkFrame/WalkLocalFrame/WalkRateFps），所以抓不到本条。** 并行 DATA 席另行发现 R6-DATA-01（首次进梯格在非吃拍，非本席发现）；即使修掉它，本条仍独立成立。

## 1. 本轮 fresh 官方双窗证据（本席实跑，不引用作者/前轮）

Runner=`work\r142-chooser-rerun.ps1`；R93 的 CN-profile 段沿用前轮同口径 locale-neutral 副本 `work\r142-chooser-rerun-r13data.ps1`（与官方只差删除 `--locale/--lang` 两行，`fc.exe` 复核）。Godot 全部 `--mute`。800 首跑由 runner 执行 `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly`：**0 个警告 / 0 个错误 / 4.83 s**（`runs\w5m3r6vis_800\build.log`，84 B）；其余 5 跑 `-NoBuild` 复用同一 freshly built DLL。

| 检查 | 结果 | 证据（相对 DSH工作区） |
| --- | --- | --- |
| `R105W5M3Probe` 800×600 | exit0；**72 pass / 0 fail**；750 行；5 PNG；`:15 visible=800x600`；`:32 root=(0,0) size=(800,600) visible=(800,600) clip=True`；SHA256 `C28D22BD0908349C1C2A777815295F25062E455705BB75FFF0AF41C111C79CBD` | `runs\w5m3r6vis_800\run.log`；SUMMARY `:588` |
| `R105W5M3Probe` 1280×720-Wide | exit0；**72 pass / 0 fail**；748 行；5 PNG；`:15 visible=1066x600`；`:32 WIDESCREEN attach root=LevelScene position=(133, 0) size=(800, 600) visible=(1066, 600) clip=False overflow=True`；SHA256 `BB7F4D17784F258BEC6E23F3407E7B071204AB7BC6A6024A8AE5C5D426CD759D` | `runs\w5m3r6vis_1280\run.log`；SUMMARY `:588` |
| `R93W5M2Probe` 800×600（locale-neutral） | exit0；**136 pass / 0 fail**；3951 行；24 PNG；SHA256 `982AC533468335F557509A6ED054B7AFDB1EE259FD3A52B217E0F03B02F5317F` | `runs\w5m3r6vis_m2_800\run.log`；SUMMARY `:3160` |
| `R93W5M2Probe` 1280×720-Wide（同上） | exit0；**136 pass / 0 fail**；3953 行；24 PNG；SHA256 `0BB3DCB88EBAA03FA8327EF2DA8018170C9F5CF0499905D5FD32332CF3C6F39F` | `runs\w5m3r6vis_m2_1280\run.log`；SUMMARY `:3168` |
| `R49W5M1Probe` 800×600 | exit0；**144 pass / 0 fail**；`VALUES` **91/0**（potCount=25、awardSeed=FLOWER_POT、savedLevel=42）；digest `9C054AD5209480E2` len1068；3083 行；37 PNG；SHA256 `6504FC92C795587510BA495A79B46A9B5749F9CBB4733F2615D48F253E6FC732` | `runs\w5m3r6vis_m1_800\run.log`；VALUES `:536`、DIGEST `:258/:537`、SUMMARY `:2414` |
| `R49W5M1Probe` 1280×720-Wide | exit0；**144 pass / 0 fail**；`VALUES` **91/0** 同值；同 digest；3080 行；37 PNG；SHA256 `D1182EE5785CC0CDDE372B61F3564FB07EA92C97188E3B612A98C66F12AE0616` | `runs\w5m3r6vis_m1_1280\run.log`；VALUES `:536`、DIGEST `:258/:537`、SUMMARY `:2414` |
| `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo` | exit0；**通过 1975，失败 0，跳过 0**；15 s | `work\w5-m3-review6-visual-r141\core-test.log`（334 B，SHA256 `E52D0351520C581288D446BB553AB6BF6EE6C4477926A7B72F8B3DCDFE3A38EE`） |
| 静态门禁 | CoordinateGate PASS（205 files）；LevelIdGate PASS（185 files）；`git diff --check` exit0 | 本席 console（`COORD_EXIT=0` / `LEVELID_EXIT=0` / `DIFFCHECK_EXIT=0`） |
| 本席仓外 Core 视觉状态 oracle（§2.3） | exit0；13 行（含 [A]–[D]） | `work\w5-m3-review6-visual-r141\scratch-probe-run.log`（1458 B，SHA256 `EB13733A4C6D2A29600A913574EF18BB5421C7404E350400FCD86B8C60E60363`）；`scratchcore\Program.cs`（6759 B，SHA256 `171495F6FD65983F99034355DF077716A7E003083E12716C1A47B58B72CF55A6`） |

六份 Godot runner 均 `exit=0 timedOut=False`；全日志无任何 `R105M3/R93M2/R49 FAIL` 行。

**双窗逐条归一比较（新法，重跑）**：把两窗 M3 的标准输出 73 条 `^R105M3 (PASS|SUMMARY)` 行做归一（抹 tag/out/窗口数值）后 `Compare-Object`：仅 2 条不同（`window visible size` 800 vs 1066、SUMMARY `wide=0/1`），**其余 71 条 PASS 的实测数值两窗逐字相同**。

复现命令（cwd `D:\all\项目\DSH工作区`）：

```powershell
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r6vis_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r6vis_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5m3r6vis_m2_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5m3r6vis_m2_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r6vis_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r6vis_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
```

## 2. 新 FAIL 详证 — W5-M3-R6-VIS-01：爬梯期间步行步态游标不前进（整段爬梯动画定格）

### 2.1 原版：爬梯时 body reanim 照常每 tick 前进

- 源 `Zombie.cpp:7044-7055`（EatPlant 梯子分支）：`if (GetLadderAt(col,row) && type != DIGGER) { StopEating(); if (HEIGHT_ZOMBIE_NORMAL && mUseLadderCol != col) { mZombieHeight=HEIGHT_UP_LADDER; mUseLadderCol=col; } return; }` — 只改 height/useCol；不改 `mAnimRate`，也不调 `PlayZombieReanim`。`StartEating()`（`:7057`）不执行（mIsEating 仍 false）。
- 源 `Zombie.cpp:4404-4433`（`UpdateClimbingLadder`）只有 `mAltitude += 0.8f` 与慢速 `mPosX -= 0.5f`（另加 `mAltitude >= 90 → HEIGHT_FALLING`）——不动动画时钟。
- 源 `Zombie.cpp:4649-4657` 的 `UpdatePlaying` 之后 `Zombie::Update` 在同一 tick 顺序执行 `Animate()`（`:4375`）与 `UpdateReanim()`（`:4400`）；`EffectSystem::Update`（`PvzpLib\EffectSystem.cpp:111-113`）对 `mReanimations` 里所有 `!mIsAttachment` 的 Reanimation 调 `aReanim->Update()`；`Reanimation::Update`（`PvzpLib\Reanimator.cpp:427-434`）**无条件** `mAnimTime += SECONDS_PER_UPDATE * mAnimRate / mFrameCount`（LOOP 时回绕）。行走时 `UpdateAnimSpeed`（`:6649-6702`，`_ground` 分支 `:6690-6699`）已把 mAnimRate 设为 `mVelX * oneOverSpeed * 47 / scale` > 0；爬梯不调用 `UpdateAnimSpeed` 改成 0（`ZombieNotWalking` 不含 HEIGHT_UP_LADDER、mIsEating=false）。→ **原版从进 HEIGHT_UP_LADDER 到 Falling 约 112 tick，body 的 anim_walk/anim_walk2 一直在按原 mAnimRate 走帧**（行走动画继续播，只是位置在上升）。

### 2.2 项目：`ComponentOwnsWalk=true` 之后 Walker 的步态游标没人推进 → presentation 每帧 seek 同一帧

- `src\Actors\LadderComponent.cs:15-25` `BeginClimb` 置 `actor.LadderClimbActive=true; actor.ComponentOwnsWalk=true; ...`（`:18`）。
- `src\Actors\WalkerComponent.cs:171-181` `Tick`: `if (actor.Phase is Dying or Dead || actor.ComponentOwnsWalk || actor.Immobilized) return;`（`:173`）；`TickActions` 也在 `:190-191` 对 `ComponentOwnsWalk` 早退。**唯一推进 `WalkFrame/WalkFrameCursor` 的 `AdvanceGait`（`:1029-1070`，调用点 `:407/:425`）完全不再运行。** `LadderClimbRules.StepClimb`（`LadderComponent.cs:63-84`）只改 `Altitude` 与 `X`（`spec.ClimbStep`, `ClimbSlowStepX`），不碰 WalkFrame。全 src 无其它 `WalkFrameCursor +=` / `AdvanceGait` 的爬梯调用（grep：Dolphin/Bobsled 的自己的 AdvanceGait 不适用于 Ladder）。
- 呈现：`src\Presentation\Actors\PlantZombieActors.cs:2399-2406` 默认 Walking 分支 `if (State.GaitDriven && State.ActiveWalk is not null) { ... Sprite.SeekWalkFrame(visualWalk, State.WalkLocalFrame, walkBlend); break; }`；`GaitDriven` 在 `WalkerComponent.OnSpawn :89` 置 true，全 src 只有 `ActorInstance.cs:741`（Spawn reset）、`WalkerComponent.cs:89`、`:157` 三处赋值——**`BeginClimb` 没有清它**，爬梯期 `State.ActiveWalk`/`WalkAnimation` 仍非空，所以走的是 seek 分支。`State.WalkLocalFrame => WalkFrame + WalkFrameCursor`（`ActorInstance.cs:511`）在爬梯期不变。
- `src\Presentation\Actors\ActorSprite.cs:843-866` `SeekWalkFrame`: `if (!switched && Math.Abs(localFrame - _lastWalkSeekFrame) > 0.0001f) Body.StepBlendTick();`（`:862-863`）；随后 `Body.AutoAdvance=false`（`:855`，在 `PlayBody` 之后）并 `Body.SeekFramePosition(localFrame)`（`:859`）。**`localFrame` 恒定 ⇒ 每帧都 seek 同一个 localFrame，AutoAdvance 又关着 ⇒ sprite 就是一张定格。** `ZombieActor.OnSimulationTick`（`PlantZombieActors.cs:3255-3317`）也不为普通 walker 的 body 做 Advance。
- 两条路径同病：**（a）R110 newly direct climb**（走入已有梯子，`TryStopForLadder` 的 `wasEating=false` 分支）不重置游标 → 停在走路中段任意一句（oracle [A]：localFrame 37.90763）；**（b）R109 已吃→梯后来 / Z22 放梯后自己爬 / `StartWalkAnim(0)` 后立即爬** 把 WalkFrame/Cursor 置 0 → 冻结在 0（oracle [B]）。
- **次生（同一冻结的代码级后果）**：R109 “已在吃→梯后来” 的 `StartWalkAnim(20)` 会 `Body.StartBlend(20)`（`ActorSprite.cs:851-852`；fresh `run.log:574` `activeBlend=True blendCounter=20`），但 blend 只在 `SeekWalkFrame` 发现 `localFrame` 变了才 `StepBlendTick()`（`:862-863`）→ 爬梯全程 counter 停在 20/20，`TryApplyBlend` 的 `factor=Counter/Time=1.0` 一直显示快照姿势（`ReanimPlayer.cs:1532-1543`）。即该路径的爬梯不仅是定格，还是停在“吃相快照”。**（这一条是代码路径推论，本席未用它单独计数。）**

### 2.3 本席 fresh Core 视觉状态 oracle（仓外，未改仓内）

路径 `work\w5-m3-review6-visual-r141\scratchcore`（直接引用本席 fresh build 的 `.godot\mono\temp\bin\Debug\PVZGodotZP.Core.dll`，只读 `WalkLocalFrame/WalkFrameCursor/WalkRateFps/ComponentOwnsWalk/EatingActive/WalkHardCutPending`——正是 `PlantZombieActors.cs:2399-2405` 呈现读取的字段）。`Program.cs` 自写、`NullActorHost` 子类对 (col2,row0) 返回 HasLadderAt。输出 `work\w5-m3-review6-visual-r141\scratch-probe-run.log`（13 行）：

```
[A] climbStart tick=833 phase=Walking climb=True owns=True age=833 anim=anim_walk2 rate=10.291886 speed=0.23202169 localFrame=37.90763 frame=37 cursor=0.9076309 alt=0 x=230.97514
[A] t+4: localFrame=37.90763 cursor=0.9076309 alt=3.2 x=228.97514 climb=True
[A] t+8: localFrame=37.90763 cursor=0.9076309 alt=6.4000006 x=226.97514 climb=True
[A] t+12: localFrame=37.90763 cursor=0.9076309 alt=9.600001 x=224.97514 climb=True
[A] t+16: localFrame=37.90763 cursor=0.9076309 alt=12.800002 x=222.97514 climb=True
[A] t+20: localFrame=37.90763 cursor=0.9076309 alt=16.000002 x=220.97514 climb=True
[A] frozenAfter20=True ratePositive=True owns=True
[B] atClimb tick=4 climb=True owns=True anim=anim_walk2 rate=13.996317 localFrame=0 cursor=0 hardCut=False alt=0
[B] +20: localFrame=0 frozen=True alt=16.000002 climb=True
```

要点：[A] 是 R110 的“走入已有梯子”→ `ComponentOwnsWalk=true`、alt 从 0 到 16（20 tick，0.8/tick）、X 从 230.975 到 220.975（-0.5/tick）、**`WalkRateFps=10.291886 > 0`（行走率本来在跑）但 `WalkLocalFrame` 一动不动 37.90763**；[B] 是 R109 的“已在吃→梯后来”（fresh seed 0x6A22）：climb 起点 localFrame=0，+20 tick alt=16 但 localFrame 仍 0。即状态机在爬，动画时钟被 `ComponentOwnsWalk` 的早退饿死了。

同一次 oracle 另测了 R110 的 `EatingActive` 新门（供 §3）：

```
[C] pre-beat stop: atEntry age=759 eatingActive=False anim0=anim_walk speed0=0.25798565 | after phase=Walking eatingActive=False anim=anim_walk speed=0.25798565 hardCut=False => walkBlend=20 frame=0 cursor=0
[C] animUnchanged=True speedUnchanged=True phaseWalking=True
[D] post-beat stop: atEntry age=584 eatingActive before=true | after phase=Walking eatingActive=False anim=anim_walk2->anim_walk2 speed=0.33354673->0.36260617 hardCut=False => walkBlend=20 frame=0 cursor=0
```

→ R110 的意图从视觉状态也成立：未吃首拍前目标消失：**不重掷 speed、不改 WalkAnimation、walkBlend=20**（原 R109 会重掷）；已吃 ≥1 拍（EatingActive=true）后消失：速度重掷（.3335→.3626）、walkBlend=20（`StartWalkAnim(20)` 语义保留）。

## 3. 第五轮修复 / R110 新断言双窗复验（fresh）

| 项 | 双窗一致实测（800 行号 / 1280 同行号） | 判定 |
| --- | --- | --- |
| R109 carrying Z22 吃完 → StopEating StartWalkAnim(20) | `:563` `eatingClip=anim_laddereat goneTicks=1 phase=Walking carrying=True hardCut=False walkAnim=anim_ladderwalk actualClip=anim_ladderwalk activeBlend=True blendCounter=20` | PASS（第五轮 VIS FAIL 的修复仍在） |
| R109 normal Z_01 已吃 WALL_NUT → 梯后来 | `:574` `entryT=791 entryPhase=Attacking entryEatingActive=False entryEatTime=0.009 noLadderYet=True placerSpawned=True ladderSeen=True interruptTicks=273 triggerAge=1064 eatClip=anim_eat phase=Walking climb=True useCol=2 speed=0.24486816->0.35263067 walkAnim=anim_walk actualClip=anim_walk hardCut=False activeBlend=True blendCounter=20` | PASS（但见 §2.4 的 blend 冻结） |
| R110 pre-placed ladder 直爬 | `:489` `climb=True maxAlt=89.60005 useCol=2 falling=True wallHP=4000/4000 climbStepDraws=0 sawAttacking=False ateFlag=False speed=0.31975013->0.31975013 anim=anim_walk->anim_walk` | RNG/状态门 PASS；其落到的爬梯表现即本条 VIS FAIL |
| R110 headless+Attacking + 梯后来 | `:585` `eatingBefore=True headAfter=True ladderAdded=True badState=False draws=[1,1,1,1] phase=Attacking eatingActive=True headDropped=True climb=False useCol=-1 speed=0.3124522->0.3124522 anim=anim_walk->anim_walk wallHP=3996/3996 health=70` | PASS |
| R106 梯子层/贴图/抛体尺度/黄油世界坐标 | `:475 layerZ=9 zombieBodyZ=10`；`:250 KERNEL scale .95 / BUTTER scale .8`（start/speed 同 R5 值） | PASS（01–04 图与 R5 逐字节相同亦证） |

## 4. 5-3 UI 视觉 / 宽屏 / 像素复核

- **10 张 fresh 截图目检**（800/1280 各 5，文件名 `w5m3r6vis_{800,1280}_{01..05}_*.png`）：`01_53_chooser35_kernel` = 35 卡（8 列×4 整行+末行 3 张）6 槽含 KERNEL_PULT(100)；`02_53_battle15pots` = 15 盆只占 cols0..2×rows0..4、6 卡、sun 50；`03_kernel_butter_hit` 黄油头顶可见；`04_53_ladder_on_wallnut` 梯子在 WALL_NUT 前；`05` 是 R110 两个新场景（断头 Attacking Z_01 + 梯；含爬梯/散落态）之后的新画面，目检无白边/撕裂/越框。宽屏构图与 800 一致，多出两侧街景（visible 1066×600，root=(133,0)）。
- **跨轮确定性**：fresh 800 的 01..04 SHA256 与 `w5m3r5vis_800` 与 `w5m3r4vis_800` 逐字节相同（01 `9F62792D…CBB01D82`、02 `60BB2BE1…6CC72609C4`、03 `DF960352…5FC0A5C0A`、04 `4BDF2A1A…66CA0C35`）；fresh 1280 的 01..04 与 `w5m3r5vis_1280` 相同。**只有 05 变**（800 `34A72FA6…93BBCE`，1280 `B592192B…D6DBBB`）——因 R110 在 `Shot("05")` 之前新增了 R110 场景并改场景状态，非渲染回归。
- **fresh 模板匹配**（`work\w5-m3-review6-visual-r141\tm_fresh.py`，原贴图 + 新截图，非复用前轮）：黄油 52×49 alpha≥128 全图匹配 800 top-left **(667,362)** err 3.200；1280 bilinear 降 1066×600 后 **(800,362)** err 8.733 = 133+(667,362)；梯子 `Zombie_ladder_5.png`×0.8: 800 **(225,126)** err 39.77、wide 降采样 **(358,126)** err 32.9 = 133+225。与 R5 完全一致（世界坐标 666.9911,361.96518 四舍五入及 GridToPixelX(2)+25/GridToPixelY(2,0)−4）。
- **宽屏几何**：800 root (0,0) 800×600 visible 800×600 clip=True；1280 root (133,0) 800×600 visible 1066×600 clip=False（`run.log:32,270`）。R110 只改 Actor/EatingActive 状态与 Walker/Ladder 条件（`git diff 5f840fc..HEAD --stat`: 3 个 src actor + probe + tests + docs），无 viewport/widescreen/ContentOffset 进入玩法；CoordinateGate PASS 205 files、LevelIdGate PASS 185 files。

## 5. 已做 / 未做 / 边界（诚实）

- **未重扫**：4-1 之前、第四大关旧全量；**未跑** validate-data / golden / selftest / capability（视觉席只 fresh 三探针双窗 + Core + gates）。**未听感/录波**（全部 `--mute`，只读 CueLog/状态）。**未**自然打通 20 波到奖励；**未**跑 CN/HD/全屏/第三窗；**未**验 finished-adventure replay（deferred）。
- **magnet×Ladder**：按 §8.12 defer 到 M4 前，不计 FAIL、不声称已修；本轮未碰。
- **关于 R6-VIS-01 的真窗读数**：lead 在发现后要求“立即落盘、不再扩跑”，故本席**没有**完成“复制工程+给官方探针加 2 行 print 读 `WalkLocalFrame`/`MaxBlendCounter` 中段”的真窗补测（scratch 副本 `work\w5-m3-review6-visual-r141\gcopy` 已拷好但**未跑**）。本条证据 = fresh Core 动态 oracle（同一 Core.dll、读的是呈现接口的字段）+ 只读源码路径（`ComponentOwnsWalk` 早退 ⇒ 无 AdvanceGait；`SeekWalkFrame` AutoAdvance=false 每帧 seek 同一 localFrame）。非猜测。
- 并行 DATA 席的 **W5-M3-R6-DATA-01**（Walking 分支每 tick 触发梯子检查 → 首次进梯格早于源吃拍 2 tick）是本轮另席发现，不属于本席计数；本席的 VIS-01 与之独立（就算把触发改回吃拍，爬梯时的 `WalkLocalFrame` 仍会冻结）。
- OBS（非 FAIL）：`w5m3r6vis_*` 日志中 `WARNING: reanim 'FinalWave': no animations found, adding anim_all` 仍存在（R5 同，非新增）。

## 6. 本轮新方法 & 判定

- 新角度 ①：把“动画时钟（`WalkLocalFrame`）”而不是只把“阈值/速度/WalkHardCutPending”当被测对象——此前 R1–R5 的视觉断言与 Core oracle 都没在**爬梯中**读过游标；`R105W5M3Probe.cs` 全文没有 WalkFrame/WalkLocalFrame/WalkRateFps 字段 → 72/0 结构上抓不到。
- 新角度 ②：同一 Core.dll 的 fresh scratch 分别驱动 R110 的两条新路径（pre-placed 直爬 / 已吃→梯后来），逐 4 tick 记录 `WalkLocalFrame/Altitude/X/Rate`，并对照 [C]/[D] 的 R110 `EatingActive` 门。
- 新角度 ③：fresh 重跑双窗 73 条 PASS 行归一 diff（只剩 2 条窗口/wide 行不同）；fresh 模板匹配（不是复用上轮图）；跨轮 SHA256 对账（01–04 同 / 05 变）。
- 判定：**FAIL — W5-M3 第六轮视觉 / 坐标 / 宽屏席，审定 HEAD 2d4c8dc（clean），首通范围：新 VIS 产品 FAIL=1（W5-M3-R6-VIS-01）；官方三探针双窗、Core 1975/0、gates 全绿，第五轮 VIS 修复复验成立。** 本席未改 production/test/data、未 commit，仓内只新增本文件。

## 7. 证据索引

- 官方 fresh：`runs\w5m3r6vis_800\run.log`（`:489/:563/:574/:585`、`:588` SUMMARY、`:32` root）、`runs\w5m3r6vis_1280\run.log`（同 4 行、`:588`）、`runs\w5m3r6vis_{m2,m1}_{800,1280}\run.log` 六份 SUMMARY。
- 本席仓外：`work\w5-m3-review6-visual-r141\scratch-probe-run.log`、`...\scratchcore\Program.cs`、`...\tm_fresh.py`、`...\core-test.log`、`...\zoom05.py` + `zoom05_*_top/bl.png`、`...\gcopy\`（未跑的 scratch 工程副本）。
