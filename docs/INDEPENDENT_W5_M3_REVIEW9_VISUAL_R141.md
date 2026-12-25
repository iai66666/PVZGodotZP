# W5-M3 第九轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m3-review9-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review9`（lead 派工：w5-m3-review9 / 角度=W5-M3第九轮视觉/坐标/宽屏）。
> 项目：`D:\all\项目\PVZGodotZP`；审定基线 **HEAD=`758bcfd92fbb86bc7da94461ee75e41e524452ab`**（`758bcfd`，W5-M3 第八轮复审全修 R113）。开工 `git status --porcelain` 为空；本席只读 production/test/data、未 commit；仓内只新增本文件。
> 仓外证据根=`D:\all\项目\DSH工作区`（下文相对路径默认相对此根）；原版对照=`work\pvz_research\_src\PvZ-Portable\src`（下称“源”，`Zombie.cpp` 在 `src\Lawn\Zombie.cpp`）。

已读/核对：`docs\FIDELITY_GATES.md` 全文；`WORLD5_SCOPE.md` §0/§2/§8（首通范围、§8.12 defer）；`W5_M3_R105..R113.md`（R109–R113 详读）；`INDEPENDENT_W5_M3_REVIEW1..8_VISUAL_R141.md` 结论段（R8 全文）；R8 MECH/DATA 的 FAIL 表；`INDEPENDENT_W5_M2_REVIEW15..17_VISUAL_R141.md` 结论；`git show HEAD --stat` 与 R113 全部源码 diff；源 `Zombie.cpp` 4074-4086 / 4311-4402 / 4435-4456 / 4649-4657 / 5284-5390 / 6649-6702 / 6754-6822 / 6862 / 3961-3995；`PvzpLib\Reanimator.cpp` 427-464 / 505-509 / 1065-1073 / 1083-1100 / 1335-1345；项目 `WalkerComponent.cs` 140-220 / 298-443 / 445-622 / 1102-1183、`LadderComponent.cs` 1-218、`ActorInstance.cs` 415-425 / 697-705 / 1099-1143、`ActorSprite.cs` 842-870 / 1352-1378、`PlantZombieActors.cs` 2267-2415、`ReanimPlayer.cs` 1395-1575。

范围：只验 5-3 / 5-2 / 5-1 / R113 近期改动；**首通**范围；W5 finished-adventure replay 按 `WORLD5_SCOPE` 明确 deferred；磁力吸 Z22 按 §8.12 lead 裁定 defer 到 M4 前、不阻断 M3、不声称已修；未重扫 4-1 之前或第四大关旧全量。

## 0. 结论（先给 lead）

**FAIL（W5-M3 第九轮 视觉 / 坐标 / 宽屏席，审定 HEAD 758bcfd，首通范围）— 新视觉/动画时序产品 FAIL 1 条：`W5-M3-R9-VIS-01`（Z_22 进入 PLACING 的同 tick 少一次源 `UpdateReanim`：`anim_placeladder` 整段 1 tick 滞后，blend 10 停在 10 而源同 tick 已 9；与 R8-VIS-01 同类，作用在 5-3 首通每次放梯的 50 tick 动画）。**

| 新 FAIL | 严重度 | 一句话 |
| --- | --- | --- |
| **W5-M3-R9-VIS-01** | 中（G2 动画衔接/同 tick 时序；5-3 首通必现） | `LadderComponent.Tick` 在 transition tick 置 `LadderPlacing=true; LadderPlacementTicks=PlaceTicks(50)`；presentation 用 `placeElapsed = 50 − 50 = 0` 调 `SeekTimedClipFrame(anim_placeladder, 0, 24, 10)` → 真实 `Body.Cursor=0`，`StartBlend(10)` 首帧未 `StepBlendTick` → `MaxBlendCounter=10`。源同 tick `UpdateActions→UpdateLadder` 已 `PlayZombieReanim("anim_placeladder", PLAY_ONCE_AND_HOLD, 10, 24.0f)`，随后同一次 `Zombie::Update` 末尾仍 `UpdateReanim→aBodyReanim->Update()`：`mAnimTime += .01*24/12=.02` → `localFrame .22`，`mBlendCounter 10→9`。fresh 独立真窗实测（800 与 1280-Wide 同值）：T0 cursor **0**（源应 .22）/ blend **10**（源应 9）；T1..T4 cursor **.22/.44/.66/.88** 而源应 **.44/.66/.88/1.10**，blend **9/8/7/6** 而源应 **8/7/6/5**——整段恒定晚 1 tick。官方 79 项只数 `placingTicks==50`（`R105W5M3Probe.cs:367`），从不读 `anim_placeladder` 的 cursor/blend，79/0 结构上看不到。 |

**R113 对第八轮三条的修复经本席 fresh 官方双窗 + 独立 Core oracle + 独立真窗探针复验成立（§2）**：普通 Z_01 / Z_02 / 携梯 Z_22 / chilled 的 `StopEating→StartWalkAnim(20)` 触发 tick 已 `local==perTick`、`cursor==local`、X 不动、`WalkDeltaX=0`、`hardCut=false`；真窗 `Body.MaxBlendCounter` **19→18→17→16→15**、`Body.Cursor` 逐 tick 跟 `WalkLocalFrame`、下一 tick 起 X 按 `_ground` gait 恢复（R8-VIS-01 已修）。`HeadDropped` Walking 不再获取目标（官方 `:600` + 本席新 seed 动态；含 Z_02 带锥）。OBS-R8-02 的 ClearBlend 范围缩窄：官方 `:592` pre-beat 仍 `activeBlend=False`/clip=anim_walk，静态核对只清 one-shot 标志（未对“活动 blend 中 blend0 切换”做专门动态场景，见 §6）。

**本轮 fresh 官方门禁/探针全绿，5-3 UI 视觉/宽屏 fresh 复核无新问题**：M3 **79/0 ×2**、M2 **136/0 ×2**、M1 **144/0 ×2**（digest `9C054AD5209480E2` len1068 未变）；Core **1984/0**；build **0 errors / 0 warnings**；CoordinateGate PASS(205) / LevelIdGate PASS(185)、`git diff --check` exit0；10 张 fresh 截图目检；fresh 模板匹配与 R8 同（黄油 / 两道梯）；01–04 截图与 R8 逐字节相同，05 因 R113 新增场景状态不同而变；双窗 M3 80 条 PASS/SUMMARY 行归一 diff=0。

## 1. 本轮 fresh 官方双窗证据（本席实跑）

Runner=`work\r142-chooser-rerun.ps1`；M2 用同一口径的 locale-neutral 副本 `work\r142-chooser-rerun-r13data.ps1`（`Compare-Object` 复核：仅少 `--locale`/`--lang` 两行 + 一空行，无断言/产品差异）。全部 Godot `--mute`。800 首跑由 runner 执行 `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly`：**0 warnings / 0 errors / 4.53 s**；其余 5 跑 `-NoBuild` 复用同一 freshly built DLL。驱动 `work\w5-m3-review9-visual-r141\run-official.ps1`，回执 `official-runs.txt`（6 条 `rc=0` + `ALL_RUNS_DONE`，SHA256 `80827C9E…B20B`）。

| 检查 | 结果 | 证据（相对 DSH工作区）及 SHA256 |
| --- | --- | --- |
| `R105W5M3Probe` 800×600 | exit0；**79 pass / 0 fail**；796 行；`:32` root=(0,0) size=(800,600) visible=(800,600) clip=True；SUMMARY `:611` | `runs\w5m3r9vis_800\run.log`，118073 B，`BC4783BDB7898B14402958B0147BFC74519D3B6934CA72E9250B6AA7041A699E`；5 PNG |
| `R105W5M3Probe` 1280×720-Wide | exit0；**79 pass / 0 fail**；796 行；`:32` root=(133,0) size=(800,600) visible=(1066,600) clip=False；SUMMARY `:611` | `runs\w5m3r9vis_1280\run.log`，118069 B，`A8B16A61872C1B96EBCBA74EFB9728F49F299B824649A564CD023ED6683970E6`；5 PNG |
| `R93W5M2Probe` 800×600 | exit0；**136 pass / 0 fail**；3953 行；SUMMARY `:3159` | `runs\w5m3r9vis_m2_800\run.log`，599185 B，`60BA5F2FD2C5D23D8069A9FF23673E88A5655A79A72585C8EFF63707C1A5416B`；24 PNG |
| `R93W5M2Probe` 1280×720-Wide | exit0；**136 pass / 0 fail**；3951 行 | `runs\w5m3r9vis_m2_1280\run.log`，598794 B，`0AB28E7C92E87971D11FB52EB71690B12C902357CD8ED87BE86FECEA9B511A1B`；24 PNG |
| `R49W5M1Probe` 800×600 | exit0；**144 pass / 0 fail**；`VALUES` **91/0** `:536`；digest `9C054AD5209480E2` len1068 `:537`；3083 行；SUMMARY `:2425` | `runs\w5m3r9vis_m1_800\run.log`，428739 B，`7C991973AA2ECFE555796D61F39060DA8FF74580881041E2687CFDDB49F2761B`；37 PNG |
| `R49W5M1Probe` 1280×720-Wide | exit0；**144 pass / 0 fail**；`VALUES` **91/0** 同值；同 digest/len；3080 行 | `runs\w5m3r9vis_m1_1280\run.log`，428752 B，`201B2C6D2FA1735391069059230FBE8819994E76941D02B0AE2979A1506A549E`；37 PNG |
| `dotnet test tests\PVZGodotZP.Core.Tests ... -c Debug --no-build --nologo` | exit0；**通过 1984，失败 0，跳过 0**；15 s | `work\w5-m3-review9-visual-r141\core-test.log`（334 B，`9E0DDB7A7D13E6EE5D4B82C3C3E4DC761D6D0AA85505115F43DD5C3157AA8F95`） |
| 静态门禁 / diff | CoordinateGate PASS（205 files）；LevelIdGate PASS（185 files）；`git diff --check HEAD~1 HEAD` exit0 | `work\w5-m3-review9-visual-r141\coord-gate.log`（`8DBEC905…8A42F`）、`levelid-gate.log`（`76579964…9D955`） |
| 主 build | exit0；0 warnings / 0 errors；4.53 s | `runs\w5m3r9vis_800\build.log` |

六份 Godot runner 全部 `exit=0 timedOut=False`；所有日志无 `^R105M3 FAIL` / `^R93M2 FAIL` / `^R49 FAIL` 行。**双窗逐条归一比较**：把两窗 M3 的 80 条 `^R105M3 (PASS|SUMMARY)` 行按位置配对，仅归一 `tag=/wide=/out=/visible=/window=` 后比较 → **0 条差异**（`work\w5-m3-review9-visual-r141\summary.py` / `.out`）。M1 `R49 VALUES ... pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True` 两窗同值；`R49 DIGEST battle=9C054AD5209480E2 len=1068` 未变。

复现命令（cwd `D:\all\项目\DSH工作区`）：

```powershell
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r9vis_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r9vis_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5m3r9vis_m2_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5m3r9vis_m2_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r9vis_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r9vis_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo
```

## 2. 第八轮修复复验 — R113 三条（全部在 fresh 双窗 + 独立 oracle 中成立）

### 2.1 R8-VIS-01 / R8-MECH-01（普通/携梯 StopEating→StartWalkAnim(20) 同 tick UpdateReanim）→ 已修 PASS

fresh 官方两窗同值（800 `:564/:575/:576/:592/:600/:607`；1280 同行号逐字同值）：

- `:607` 普通 Z_01（target WALL_NUT 全死，`wasEating=True`）：`phase=Walking eatingActive=False hardCut=False local=0.120230705 perTick=0.120230705 cursor=0.120230705 rate=12.284441 blend=19 activeBlend=True clip=anim_walk2/anim_walk2 x=229.87703->229.87703 dx=0 draws=2`。
- `:564` 携梯 Z_22（吃 SUNFLOWER）：`eatingClip=anim_laddereat goneTicks=1 phase=Walking carrying=True hardCut=False walkAnim=anim_ladderwalk actualClip=anim_ladderwalk activeBlend=True blendCounter=19 local=0.35147014 perTick=0.35147014`。
- `:575` 已吃→梯后来（R112 路径仍绿）：`triggerLocal=0.10864636 triggerPerTick=0.10864636 ... activeBlend=True blendCounter=19`；`:576` 其后 4 tick `blend=19->15`、`local=0.10864636->0.54323184 expectedLocal=0.54323184`、`expectedX=227.52359`。
- `:592` pre-beat 梯到：`local0=39.12981 cursor0=0.35099998 clip0=anim_eat anim0=anim_walk ... localAfter=39.267784 hardCutAtTransition=False hardCutAfterSync=False actualClip=anim_walk activeBlend=False cursor=39.267784`（R113 OBS-R8-02 的 one-shot ClearBlend 仍生效）。

本席独立 **Core 视觉状态 oracle**（仓外 `work\w5-m3-review9-visual-r141\scratchcore`，直接引用 fresh build 的 `PVZGodotZP.Core.dll`，真实 `ActorSimulation.Step`/`ApplyDamage`；`scratch-oracle-run.log` 11981 B，SHA256 `2CB86F36…C102`；`SUMMARY checks=21 bad=0`）——**R113 自带测试之外的新 seed/新组合**：

| 场景（fresh seed） | 转 tick 实测 | 随后 6 tick |
| --- | --- | --- |
| T1a Z_01 0x9C310001 | local==perTick=0.10279651，frame=0，cursor==local，rate=10.503121==expRate，X 230.46306→230.46306，dx=0，hardCut=false，anim_walk2，draws=2 | 每 tick Δlocal==perTick，ΔX==gait(−0.13654059)，WalkDeltaX==gait；x→229.64384 |
| T1b Z_01 0x9C310002 | local==perTick=0.12108073，frame=0，X 230.66219→230.66219，dx=0，hardCut=false，anim_walk，draws=2 | 每 tick Δlocal==perTick，gait −0.17319815；x→229.62297 |
| T1c Z_02 0x9C320001（带锥） | local==perTick=0.14867915，frame=0，X 230.53528→230.53528，dx=0，hardCut=false，anim_walk2，draws=2 | 每 tick Δlocal==perTick，gait −0.19748472；x→229.3504 |
| T1d Z_22 carrying 0x9C330001（吃 P_02 SUNFLOWER） | local==perTick=0.3473861，frame=0，X 240.57085→240.57085，dx=0，hardCut=false，anim_ladderwalk，draws=1 | 每 tick Δlocal==perTick，gait −0.49691337；x→237.58934 |
| T1e Z_01 **chilled** 0x9C310003 | chilled=799，local==perTick=0.05764731，rate=5.8900514==expRate（含×0.5），X 229.3981→229.3981，dx=0，draws=2 | 每 tick Δlocal==perTick，gait −0.08246075；x→228.90335 |
| T1f Z_22 carrying **chilled** 0x9C330002 | chilled=799，local==perTick=0.17178169，rate=17.551607==expRate（含×0.5），X 240.88147→240.88147，dx=0，draws=1 | 每 tick Δlocal==perTick，gait −0.24572259；x→239.4071 |
| T2 **连续两顿饭** Z_01 0x9C310011 / 0x9C310012（两株 P_04，分别杀死当前目标） | 每轮转 tick 均 local==perTick（0x…11：0.15910517→0.13350534；0x…12：0.11193072→0.12816179）、X 不动、ΔX=0 | 无残留时钟/无双推；两 seed 各 cycles=2 |

独立**真窗**探针（仓外 scratch 副本 `…\w5-m3-review9-visual-r141\scratchproj` 新增 `src\Dev\W5Review9VisualProbe.cs/.tscn`，主仓未动；只读真实 `Actor.Sprite.Body`）——fresh 5-3 真窗，两次 800/1280 同值：吃 WALL_NUT 的 Z_01 杀植物后 `gone=1`：

```
R9V STOP-T0 gone=1 phase=Walking eatingActive=False hardCut=False local=0.1593604 cursor=0.1593604 rate=16.282475 perTick=0.1593604 anim=anim_walk2 clip=anim_walk2 bodyCursor=0.1593604 activeBlend=True maxBlend=19 x=229.99133->229.99133 dx=0 speed=0.36707434
R9V STOP-T1 local=0.3187208 dl=0.1593604 bodyCursor=0.3187208 clip=anim_walk2 activeBlend=True maxBlend=18 prevBlend=19 x=229.99133->229.77966 dx=-0.2116722 phase=Walking
R9V STOP-T2 local=0.47808117 bodyCursor=0.47808117 blend=17 prevBlend=18 x=229.77966->229.568
R9V STOP-T3 local=0.6374416 bodyCursor=0.6374416 blend=16 prevBlend=17 x=229.568->229.35632
R9V STOP-T4 local=0.796802 bodyCursor=0.796802 blend=15 prevBlend=16 x=229.35632->229.14465
```

→ R113 的普通 StopEating 同 tick 修复在真实呈现层成立，且**整段 20-tick blend 逐 tick 19→18→17→16→15**、游标无滞后、下一 tick X 恢复 gait；R8-VIS-01 关闭。

### 2.2 R8-DATA-01（HeadDropped 的 Walking 僵尸不得再获取目标）→ 已修 PASS

- fresh 官方 `:600`（两窗同）：`inRangeWalking=True walkTicksToRange=582 headDropped=True phase=Walking eatingActive=False sawAttacking=False bad=False x=230.85275->228.15004 wallHP=3996/3996 health=66`（在已进入 CHEW 范围后 apply200，随后 20 真实 tick 始终 Walking、无咬、X 继续减小）；`:596/:603` setup；`:587` 原有的“HeadDropped+Attacking 已有吃态遇梯不爬只 bleed（draws=[1,1,1,1]）”仍绿。
- 本席 Core oracle T3：Z_01 新 seed 0x9C350001 / 0x9C350002，以及 **Z_02 带锥** 0x9C350003（先 `HelmetHealth 370 + Health−70=200` → 断头、body 70）：30 tick 全程 `Phase=Walking, EatingActive=false, HeadDropped=true, wallHP 4000/4000`，`sawAtt=0`、`drawsBad=0`（每 tick 仅 1 个 bleed `Rand(5)`）、`gaitBad=0`（每 tick ΔX==该 tick 前 frame/rate 的源 `_ground` gait：Z_01 −0.1674957/−0.177063；Z_02 −0.1317596；sumGait −2.2611/−2.39038/−2.02025），x 230.83→228.57 / 230.89→228.50 / 230.87→228.85，health 64/67/66（仅 bleed）。
- R113 把旧 `Zombie15110Tests.PoleVaulter_HeadLoss_BlocksVault...` 的期望从 Attacking 改 Walking：已在 fresh Core 1984/0 中通过；本席未另造 polevaulter 新 fixture（源 `UpdateZombiePolevaulter` 需 mHasHead 的注释/静态一致，未动态重证）。

### 2.3 OBS-R8-02（ClearBlend 仅 pre-beat 假 pose 返回）— 静态 + 官方点复核

- `git show HEAD -- src` 读到：`ActorInstance.ClearWalkBlendPending` 新字段（spawn 清零）、`LadderComponent.cs:59` 与 `WalkerComponent.cs:372` 两个 pre-beat 恢复点置 true、`WalkerComponent.cs:393` 真 StartEating 清 false、`PlantZombieActors.cs:2405-2406` 传给 `SeekWalkFrame(..., State.ClearWalkBlendPending)` 并消费；`ActorSprite.cs:853-854` 只有 `switched && clearWalkBlend` 才 `ClearBlend()`（普通 blend0 不再清）。
- fresh 官方 `:592` pre-beat 路径仍 `actualClip=anim_walk activeBlend=False cursor=39.267784`；`:575/:576`、`:564/:607` 的 blend 19→15 未受缩窄影响。**未**另建“活动 blend 中 blend0 切换”的真窗动态场景（静态读代码一致，不单独声称动态 PASS）。

## 3. 新 FAIL 详证 — W5-M3-R9-VIS-01：Z_22 进入 PLACING 同 tick 缺 `UpdateReanim`（`anim_placeladder` 整段晚 1 tick，blend10 停 10）

### 3.1 源：`UpdateLadder` 置 PLACING + `PlayZombieReanim(anim_placeladder, PLAY_ONCE_AND_HOLD, 10, 24f)` 发生在 `UpdateActions` 内；同一次 `Zombie::Update` 末尾仍 `UpdateReanim`，所以 transition tick 末已是 1 个 update（.22 frame、blend 9）

- 源 `Lawn\Zombie.cpp:4074-4086` `UpdateLadder`（`PHASE_LADDER_CARRYING` 且 `HEIGHT_ZOMBIE_NORMAL`，`FindPlantTarget(ATTACKTYPE_LADDER)`）：`StopEating(); mZombiePhase = PHASE_LADDER_PLACING; PlayZombieReanim("anim_placeladder", REANIM_PLAY_ONCE_AND_HOLD, 10, 24.0f);`。这是 `UpdatePlaying→UpdateActions` 内（`:4361-4364`、`:4435-4456` 的 `UpdateLadder`）。
- 同 tick `Zombie::Update` 仍依序 `Animate()`（`:4375`）→ `mX/mY`（`:4396-4397`）→ `UpdateReanim()`（`:4400`）；`UpdateReanim` 末尾 **`aBodyReanim->Update()`（`:5389`）**（不因 `PHASE_LADDER_PLACING` 跳过；`IsImmobilizied` 才跳过的是 `UpdatePlaying` 的 4649 块，普通放梯不冻结）。
- `Reanimator.cpp:1335-1345` `PlayReanim`：`theBlendTime>0 → StartBlend(theBlendTime=10)`（`:1337-1338`）、`mAnimRate=24`（`:1339-1340`）、`mLoopType=PLAY_ONCE_AND_HOLD`（`:1342`）、`SetFramesForLayer` 把 `mAnimTime=0`（`:1065-1069`）；`StartBlend(10)` 把每轨 `mBlendCounter=10`（`:1083-1100`）。同一 tick 末尾 `Reanimation::Update`（`:427-434`）`mAnimTime += .01*24/frameCount(12) = .02`，`:505-509` 每轨 `mBlendCounter--` → **9**。`GetFrameTime`（PLAY_ONCE_AND_HOLD，项目 `SeekTimedClipFrame` 注释 r122 同式）→ `localFrame = mAnimTime*(12−1) = .22`。
- 数据：`actors.json:13911-13914` `carryEatAnimation=anim_laddereat, placeAnimation=anim_placeladder, placeFrameCount=12, placeRateFps=24`；`LadderDefinition.PlaceTicks=50`（R105 记录/官方 probe 实测 `placingTicks==50`）。`UpdateAnimSpeed`（`Zombie.cpp:6649-6702`）对 PLACING 走 `ZombieNotWalking()`→`ApplyAnimRate(mOriginalAnimRate=24)`，速率仍 24 → 50 个 update 到 1.0（mLoopCount=1）后下一 tick（T+50）`UpdateLadder` `:4088-4100` 才 `AddALadder`/`DetachShield`。
- 注：源同 tick `UpdateZombieWalking` 因 `ZombieNotWalking()` 的 `PHASE_LADDER_PLACING`（`:3984`）跳过 → 不给 X 位移（项目 transition tick 也无 X，正确）。缺的只有同 tick 的**新 clip 时钟/blend**（与 R8 普通 StopEating 的论证逐字同构，只是这次是 `anim_placeladder`，blend 10，24 fps）。

### 3.2 项目：`LadderComponent` 在 tick 内才置 placing（`LadderPlacementTicks=50`），presentation 的 elapsed 由此算成 0；`SeekTimedClipFrame` 对 switched 不递减 blend

- `src\Actors\LadderComponent.cs:150-178` `Tick` 的 placing 入口：`LadderPlacing=true; LadderPlacementTicks=_placementTicks(=_spec.PlaceTicks, :106=50); ComponentOwnsWalk=true; Phase=Walking`（`:210-215`；`_placementTicks` 值来自 `:106`）。之后每次 `Tick` 先 `LadderPlacementTicks--`（`:155`）再 `if (>0) return;`（`:156`），到 0 那 tick `AddLadderAt`/`BeginClimb`。
- 同一 tick `WalkerComponent.Tick` 因 `ComponentOwnsWalk` 在 `:175-184` 早退，只对 `LadderClimbActive` 做 `AdvanceClimbGait`；PLACING 不在此列 → 无任何“新 placeladder 的第一帧”时钟推进。
- `src\Presentation\Actors\PlantZombieActors.cs:2276-2283`：`if (State.LadderPlacing) { … var placeElapsed = Math.Max(0, ladderVisual.PlaceTicks - State.LadderPlacementTicks); Sprite.SeekTimedClipFrame(ladderVisual.PlaceAnimation, placeElapsed, ladderVisual.PlaceRateFps, 10); }` → transition tick 末 `LadderPlacementTicks==50` → `placeElapsed=0`。
- `src\Presentation\Actors\ActorSprite.cs:1352-1378` `SeekTimedClipFrame`：`switched` 时 `Body.StartBlend(10)`（`:1359-1360`）；`localFrame = elapsed * rate/100 * (count−1)/count`（`:1370-1371`）→ elapsed0 → 0；`StepBlendTick` 仅 `!switched && |localFrame−last|>…`（`:1373-1374`）→ switched 且 localFrame=0 **不调**，`MaxBlendCounter` 停 10。
- 结果：T 末项目真窗 `Body` = `anim_placeladder cursor=0 activeBlend=True maxBlend=10 AutoAdvance=false`；而源同 tick 末 = `.22`、blend `9`。T+1..T+4 一直少 1 次 update（各 tick 差 .22 frame / 1 blend tick）。整段 50 个 placing tick 的动画相位晚 1 tick；最后 placing tick（remaining=1）项目 `elapsed=49 → localFrame 10.78`，源已 50 次 update → `11.0`（末帧），且 completion 时刻仍对（T+50）。

### 3.3 本席 fresh 独立动态证据（同一 `ActorSimulation.Step`，未见作者/官方探针覆盖）

**A. Core oracle T4（`scratch-oracle-run.log`，`SUMMARY checks=21 bad=0`；T4 自身只打印状态）**：fresh seed 0x9C400001 / 0x9C400002，Roof、P_04 WALL_NUT x200 + Z_22 x330（`TryGetPlantTarget` 按攻击类型分派、`HasLadderAt/AddLadderAt` 由 host 提供，无 pre-ladder）：

```
R9C [T4a 0x9C400001 Z_22 placing] PLACE-T0 steps=223 phase=Walking placing=True remaining=50 placeTicks=50 presentationElapsed=0 presentationLocalFrame=0 SOURCE-after-this-tick elapsed=1 localFrame=0.22 sourceBlendAfter=9 (StartBlend10 then same-tick Update) projectStartBlend=10; x=240.91722->240.91722 deltaXThisTick=0 ownswalk=True speed=0.8017188
R9C [T4a] PLACE-T1 remaining=49 presentationElapsed=1 presentationLocalFrame=0.22 sourceElapsed(should be 2) local=0.44 dX=240.91722
R9C [T4a] PLACE-T2 remaining=48 … presentationLocalFrame=0.44 … source 3 local=0.66
R9C [T4a] PLACE-T3 remaining=47 … 0.66 … source 4 local=0.88
R9C [T4a] PLACE-T4 remaining=46 … 0.88 … source 5 local=1.1
R9C [T4a] PLACE-DONE transitionStep=223 furtherStepsFromT4=46 totalObservedPlacingStates=50 placed=True climb=True useCol=2 remaining=0 phase=Walking speed=0.3171404 anim=anim_walk alt=0
```
（T4b 0x9C400002 同：steps=222，x=240.54973，其余逐项同。T0 的 `dX=0` 也与源 `ZombieNotWalking` 含 PLACING 一致。`totalObservedPlacingStates=50`、AddALadder 仍按 50 tick：状态机计时正确，问题只在同 tick 的呈现时钟/blend。）

**B. 独立真窗探针（scratch 副本，非官方探针；真实 `LevelScene` 5-3/chooser/真实卡片种 WALL_NUT(2,0)/`SpawnZombieAtForTest("Z_22",330,0)`；`node.SyncVisualFrame()` 后读 `node.Sprite.Body`）：** `runs\w5r9v_800\run.log`（613 行，95792 B，SHA256 `30E10AA6…D8199`）与 `runs\w5r9v_1280\run.log`（615 行，96241 B，SHA256 `287FF3C0…F19`）——**两窗数值逐字相同**；`R9V SUMMARY … pass=23 fail=5`，5 条 FAIL 全是本条 T0..T4 同一缺陷（其余 23 条：窗口、5-3 chooser35/battle20、WALL_NUT 种植、Z_22 生成、ladder spec、state remaining==50、transition tick dX=0、50 placing states + placed + climb、R113 StopEating T0..T4 全 PASS）：

```
R9V PLACE-T0 transStep=220 phase=Walking placing=True remaining=50 placeTicks=50 elapsed=0 clip=anim_placeladder cursor=0 activeBlend=True maxBlend=10 autoAdvance=False x=240.28613->240.28613 dX=0 ownsWalk=True SOURCE-after-this-tick: local=0.22 blend=9
R9V PLACE-T1 remaining=49 elapsed=1 clip=anim_placeladder cursor=0.22 expectedCursor(source elapsed 2)=0.44 activeBlend=True maxBlend=9 expectedBlend=8 x=240.28613
R9V PLACE-T2 remaining=48 elapsed=2 … cursor=0.44 expected=0.66 … maxBlend=8 expectedBlend=7
R9V PLACE-T3 remaining=47 elapsed=3 … cursor=0.66 expected=0.88 … maxBlend=7 expectedBlend=6
R9V PLACE-T4 remaining=46 elapsed=4 … cursor=0.88 expected=1.1 … maxBlend=6 expectedBlend=5
R9V PLACE-DONE transStep=220 placingStatesAfterTransPlus4=50 more=46 placed=True ladderClimb=True useCol=2 phase=Walking anim=anim_walk speed=0.35888922 x=240.06326 alt=0
R9V PLACE-CLIMB-START tick=T+50 after place: clip=anim_walk cursor=0.15580693 activeBlend=False maxBlend=0 walkAnim=anim_walk WalkLocalFrame=0.15580693 alt=0
```

→ **W5-M3-R9-VIS-01 成立**：5-3 首通中 Z_22 每次走到 WALL_NUT/TALL_NUT/PUMPKIN 放梯（正常路径；非探针专用状态）都会经历；800/1280 同值，不是宽屏/坐标常量问题，属 G2 同 tick 动画时序。

### 3.4 可达性 / 影响 / 修复方向

- **可达性**：5-3 首通 allowed 含 LADDER_ZOMBIE；Z_22 由 wave 10/19 intro + 随机波出现；其对 WALL_NUT/TALL_NUT/PUMPKIN 的正常 `PHASE_LADDER_CARRYING→PLACING`（`LadderComponent.cs:193-216`）在每局都会走到。本席 scratch 真窗 `transStep=220`（从 spawn 到 placing）即普通玩法。
- **影响**：`anim_placeladder`（12 帧@24fps，50 tick）的整段 Cursor 比源晚 1 tick（0.22 frame），StartBlend(10) 的首 tick 因子停在 1.0（旧姿势），blend 计数 10→9→…→0 的整段也晚 1 tick；最后一个 placing tick 只到 10.78 而非末帧 11.0。非冻结/非永久（状态机 50 tick 与 T+50 放梯/爬梯起点均正确：`PLACE-CLIMB-START` 实测 `anim_walk cursor=0.15580693 == WalkLocalFrame`，`activeBlend=False`）。与 R8-VIS-01 同类同严重度（中）。
- **修复方向（给制作者，供参考）**：把 PLACING 的新 clip 也补上 transition tick 的那一次 `UpdateReanim`：例如 presentation 的 `placeElapsed` 用 `+1`（`placeElapsed+1`，参照同文件 bobsled 的 `BobsledAnimTicks + 1` 先例 `PlantZombieActors.World3R116.cs:159-164`），并在 `SeekTimedClipFrame` 的 switched 分支当 `blendTicks>0 && localFrame>0.0001f` 时 `StepBlendTick()` 一次（对应 `ActorSprite.SeekWalkFrame` 的 R112 做法 `:866-867`）/或改为把该 tick 的 elapsed=1 状态显式传出。须保持 placing 状态计数仍 50、AddALadder tick 仍 T+50、T 末 X 不动；修后更新官方 oracle：`R105W5M3Probe` 的 placing 只数 50 tick（`:367`）应加读 `anim_placeladder` 的 cursor/blend（或 `LadderPlacementTicks` 推算的 elapsed）同 tick 断言，防回退。**“吃中转放梯”入口**（`LadderComponent.cs:203-215`，`StopEating→StartWalkAnim(20)` 后同 tick 进 PLACING，且源会再次 `StartBlend(10)`）走同一 presentation 分支，预计同样晚 1 tick；该入口本席未动态构造（稀有，仅静态同路径）。未改任何产品/测试，未 commit。

## 4. 5-3 UI 视觉 / 宽屏 / 像素 fresh 复核（无新问题）

- **10 张 fresh 截图目检**（800/1280 各 5，`runs\w5m3r9vis_{800,1280}_*.png`）：800 `01_53_chooser35_kernel`=35 卡（8 列×4 整行+末行 3 张）6 槽含 KERNEL_PULT 100、右侧街景；`02_53_battle15pots`=15 盆（cols0..2×rows0..4）、6 卡、sun 50；`03_kernel_butter_hit`=黄油头顶可见、Z_01 被黄油（sun 400）；`04_53_ladder_on_wallnut`=梯子在 WALL_NUT 前、Z_01 在上方爬姿（Z_22 在顶）；`05_53_after_ladder_scenarios`=R113 新增场景后的收尾状态（下排梯 + 太阳，无双梯——R8 05 的双梯来自旧场景序列末尾，R113 追加的 headless/ordinary 场景杀掉行0植物后状态不同，非渲染回归）。1280-Wide 构图与 800 内容一致，左右多出街景（visible 1066×600、root=(133,0)；800 root=(0,0) clip=True）；无白边/撕裂/越框/元素缺失。
- **fresh 模板匹配**（`work\w5-m3-review9-visual-r141\tm_fresh.py` / `tm_fresh.out`，618 B，SHA256 `ECEE4BFE…C078`；原贴图+本轮新截图）：黄油 52×49 alpha≥128 → 800 top-left **(667,362)** err 3.200；1280 bilinear 降 1066×600 后 **(800,362)** err 8.733 =133+(667,362)；梯子 `Zombie_ladder_5.png`×0.8 → 04 800 **(225,126)** err 39.77 / wide 降采样 **(358,126)** err 32.90 =133+225；05 下排梯 800 **(225,466)** err 29.32 / wide **(358,466)** err 20.87。与 R7/R8 完全一致。
- **跨轮确定性**：fresh 800 01–04 SHA256 与 R8 `w5m3r8vis_800` 逐字节相同（01 `9F62792D…1D82`、02 `60BB2BE1…09C4`、03 `DF960352…0C0A`、04 `76306CAE…CFC1`）；1280 01–04 也与 R8 同（`3A61D219…B055`/`DFF8D862…BA1C`/`C1C6DE9F…7FC5`/`AE7E9249…1A6E`）。**只有 05 变**：800 `FA1783BC…AA69`（R8 `BE4513CA…76E`）、1280 `63EA048D…1FAD`（R8 `18EEF4BA…` 邻域），因 R113 在 05 截图前追加了新场景（headless/ordinary），状态不同；01–04（非新增场景）逐字节不变说明无渲染/定位回归。
- **静态门禁/宽屏**：R113 只改 4 个 src actor/presentation 文件 + probe/tests/docs（`git show --stat`：10 files，253 insertions/13 deletions；无 viewport/widescreen/ContentOffset 进入玩法）；CoordinateGate PASS 205 files、LevelIdGate PASS 185 files；双窗 M3 80 行归一 diff=0。

## 5. 已做 / 未做 / 边界（诚实）

- **未重扫**：4-1 之前、第四大关旧全量；**未跑** validate-data / golden / selftest / capability（视觉席只 fresh 三探针双窗 + Core + gates）；**未听感/录波**（全 `--mute`，只读 CueLog/状态）；**未**自然打通 20 波到奖励；**未**跑 CN/HD/全屏/第三窗；**未**验 finished-adventure replay（deferred）。磁力×Z22 按 §8.12 defer，本轮未碰、不计 FAIL、不声称已修。
- **W5-M3-R9-VIS-01 证据层级**：源逐行（§3.1：UpdateLadder→UpdatePlaying 末尾 UpdateReanim→aBodyReanim->Update，`mAnimTime=.02`、blend 10→9）+ fresh Core 状态（T4a/T4b：`remaining=50 → elapsed 0`，对照源 elapsed 1）+ **fresh 独立真窗双窗真实 `Body.Cursor`/`MaxBlendCounter`**（T0 cursor0/blend10 vs 源 .22/9；T1..T4 恒定差 1；`AutoAdvance=False`、clip=anim_placeladder）。`sourceExpectedLocal=.22/.44/…` 是用源 `Reanimation::Update` 同一公式（`elapsed * rate/100 * (count−1)/count`，项目 `SeekTimedClipFrame` 自身 r122 注释同式）算出的期望，不是跑了原版；未改 probe 写回主仓。
- **未动态**：吃中→PLACING 入口的 placing 同 tick 表现（静态同分支，见 §3.4）；活动 blend 中普通 blend0 切换的 ClearBlend 行为（静态 one-shot 核对 + 官方 :592 仍绿，§2.3）；Z_05 断头 pole-vault 新期望仅 Core 1984 通过（未另建同 seed 真窗）。
- **OBS（非新 FAIL，不计条）**：① pre-beat `Attacking` pose 入点近似（源 eat beat 前仍 Walking，项目 walk frameEvent 先摆 anim_eat，≤3 tick 窗内不走 `_ground` 步态）仍是既有记录 OBS（R6-DATA `:122`/R7-DATA `OBS-R7-01`/R8 §5），R113 未改，本席不据此另开 FAIL。② `w5m3r9vis_*` 日志里的既有 `WARNING: reanim 'FinalWave': no animations found, adding anim_all` 等警告非新增。③ R113 报告称 OBS-R8-02 由 Core 新测试覆盖；本席未重复其全部 Core 断言，只做上述静态+官方点。
- 并行 MECH/DATA 席如另有 FAIL，非本席发现、不计入本席数字；本席只新增本文件。

## 6. 本轮新方法 & 判定

- 新角度 ①：**把 R8-VIS-01 的“同 tick UpdateReanim”断言扩展为多类型/新状态**——R113 自带测试之外，本席 fresh Core oracle 用 6 个新 seed 覆盖 Z_01×2、Z_02（带锥）、Z_22 carrying（吃 SUNFLOWER）、Z_01 chilled、Z_22 carrying chilled；除转 tick 外逐 tick 校验 6 个后续 tick 的 `Δlocal==perTick`、`ΔX==源 gait`、`WalkDeltaX==gait`、`cursor==local`、速率公式（含 chill .5），并新增“**连续两顿饭**”两 seed（两次 StopEating 都同 tick，无残留时钟）；再用独立真窗探针连续 4 tick 读真实 `Body.Cursor`/`MaxBlendCounter`（19→18→17→16→15）。
- 新角度 ②：**对 5-3 另一个“新播放 timed clip”套同一源时序标准**——`Z_22` 的 `anim_placeladder`（PLAY_ONCE_AND_HOLD/24fps/12f/blend10，50 tick）此前 8 轮只被数过 tick 数（`placingTicks==50`），从未有人读它的 cursor/blend。本席写独立 Core（`remaining=PlaceTicks→elapsed0` vs 源 elapsed1）和独立 scratch Godot 真窗探针（读真实 `Body.CurrentAnimation/Cursor/HasActiveBlend/MaxBlendCounter/AutoAdvance`，T0..T4 双窗）→ 发现并证实 **W5-M3-R9-VIS-01**。
- 新角度 ③：fresh 双窗 80 条 M3 PASS/SUMMARY 行按位归一 diff=0；fresh 模板匹配（黄油/两道梯）；R8→R9 截图 SHA256 对账（01–04 同 / 05 变且原因是 R113 新场景）；10 张截图全目检。
- 判定：**FAIL — W5-M3 第九轮视觉 / 坐标 / 宽屏席，审定 HEAD 758bcfd（clean），首通范围：新 VIS/时序产品 FAIL=1（W5-M3-R9-VIS-01）；第八轮 VIS FAIL（R8-VIS-01）R113 修复经三类独立证据复验成立；官方六跑双窗、Core 1984/0、gates、build 全绿。** 本席未改 production/test/data、未 commit，仓内只新增本文件；按 FIDELITY_GATES §4 任一 FAIL 打回修复并重跑三遍独立验证。

## 7. 证据索引

- 官方 fresh：`runs\w5m3r9vis_800\run.log`（`:32,:564,:575,:576,:592,:600,:607,:611`）、`runs\w5m3r9vis_1280\run.log`（同）、`runs\w5m3r9vis_{m2,m1}_{800,1280}\run.log`；`runs\w5m3r9vis_800\build.log`；截图 `runs\w5m3r9vis_{800,1280}\*.png`（10 张）。
- 本席仓外：`work\w5-m3-review9-visual-r141\scratch-oracle-run.log`（11981 B，`2CB86F36…C102`）、`scratchcore\Program.cs`（17872 B，`732B767D…5B07`）、`scratchcore\W5Review9VisualProbe.csproj`（568 B，`28396631…B17A`）；`runs\w5r9v_800\run.log`（`30E10AA6…D8199`）、`runs\w5r9v_1280\run.log`（`287FF3C0…F19`）、`scratchproj\src\Dev\W5Review9VisualProbe.cs`（19918 B，`F50FADDE…F29D`）；`tm_fresh.py`/`tm_fresh.out`（`ECEE4BFE…C078`）；`summary.py`/`summary.out`；`official-runs.txt`（`80827C9E…B20B`）；`core-test.log`（`9E0DDB7A…8F95`）；`coord-gate.log`（`8DBEC905…8A42F`）/`levelid-gate.log`（`76579964…9D955`）。
- 项目源码定位：`src\Actors\LadderComponent.cs:106,150-178,203-215`；`src\Presentation\Actors\PlantZombieActors.cs:2276-2283`；`src\Presentation\Actors\ActorSprite.cs:1352-1378`（switched 1358-1360，localFrame 1370-1371，StepBlendTick 1373-1374）；`src\Actors\WalkerComponent.cs:175-184`；`src\Actors\ActorInstance.cs:421-424,697-705`；`src\Data\GameData\actors.json:13911-13914`；`src\Dev\R105W5M3Probe.cs:367`（只数 placingTicks==50）、`:564,:607`（R113 断言）。
- 源定位：`Lawn\Zombie.cpp:4074-4086,4361-4375,4396-4400,4435-4456,4649-4657,5284-5390,5389,6649-6702,3961-3995,3984`；`PvzpLib\Reanimator.cpp:427-434,457-464,505-509,1065-1069,1083-1100,1335-1345`。
