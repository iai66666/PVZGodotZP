# W5-M3 第十轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m3-review10-mech`（只读机制/音频席）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review10`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD `a7f0930dc2b72b092aac4fa4ae8dfd4089a0650b`（`a7f0930`，W5-M3 第九轮复审全修 R114）。开工时 `git status --short` 为空。未改 production/test、未 commit；本席只新增本文件。
> 范围：只验 5-3 / 5-2 / 5-1 与 R114 近期改动；首通范围。W5 finished replay 与磁力吸 Z22 分别按 `WORLD5_SCOPE.md` §8#11/#12（及 lead 裁定）deferred，不阻断 M3，也未计 PASS/FAIL；未重扫 4-1 前 / 第四大关旧全量。原版路径：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称“源”）。证据根：`D:\all\项目\DSH工作区`（无盘符的 `work/`、`runs/` 相对此根）。

## 0. 结论（先给 lead）

**PASS — W5-M3 第十轮机制 / 音频席（HEAD a7f0930，首通范围）：新 FAIL = 0。**

- R9-MECH-01（pre-beat 假 Attacking 断头冻结）在 R114 下成立：官方 R105 双窗 82/0；本席仓外独立 Core 探针 8 个暖 seed + 3 个 chilled seed 全部恢复源 Walking，时钟/X 逐 tick 延续、只 bleed draw，已吃对照仍停 Attacking。
- R9-VIS-01（PLACING 同 tick UpdateReanim）在 R114 下成立：T0 `anim_placeladder` cursor=0.22、blend=9、remaining=50、dX=0；T1 cursor=0.44/blend=8；末 placing tick cursor=11（末帧）/blend=0/remaining=1；50 个 placing 状态与 AddALadder 时刻未变（双窗同值）。
- 本轮从 HEAD fresh 构建并 fresh 实跑：R105 5-3 双窗各 **82 pass / 0 fail**；R93 5-2 双窗各 **136/0**；R49 5-1 双窗各 **144/0**；Core 全量 **1985 passed / 0 failed / 0 skipped**；CoordinateGate/LevelIdGate PASS。
- 静态核对 R114 diff（只动 `WalkerComponent.cs` / `ActorSprite.cs` / `PlantZombieActors.cs` + probe/tests/docs）：未新增/修改音频、RNG 调用或资源；未见新 FAIL。

## 1. 本轮 fresh 实跑（HEAD a7f0930）

| 项 | 结果 | fresh 证据（相对 `D:\all\项目\DSH工作区`） |
| --- | --- | --- |
| 官方 runner 内 Debug solution fresh build | exit0；**0 warnings / 0 errors**（4.16 s） | `runs\w5m3r10mech_800\build.log`，84 B，SHA256 `2D8C2B06B455FD7CACF2CB7A6FFDC2598C865416FE2DED2D7F6F667596FACE5C` |
| 官方 R105 5-3 800×600（默认 runner，`--mute`） | exit0；**82 pass / 0 fail** | `runs\w5m3r10mech_800\run.log`，119825 B，SHA256 `3B17F0B06D6F39AA6FE7BFE2DF0FE3FEC1FB14040583982749FA955222123DC4` |
| 官方 R105 5-3 1280×720 Wide（`-NoBuild`，同 fresh DLL） | exit0；**82 pass / 0 fail** | `runs\w5m3r10mech_1280\run.log`，119704 B，SHA256 `3D28C88674BF83FC5B4849E869CA1BC8FD40D91E84886A61EAB04D92B5411812` |
| 官方 R93 5-2 800×600（locale-neutral runner，`-NoBuild`） | exit0；**136 pass / 0 fail** | `runs\w5m3r10mech_m2n_800\run.log`，599388 B，SHA256 `664A230F5DEEF66FE76E3B1DCE2D4DD1A94ACFEBC497B99830CCC7D47687A045` |
| 官方 R93 5-2 1280×720 Wide（同 runner，`-NoBuild`） | exit0；**136 pass / 0 fail** | `runs\w5m3r10mech_m2n_1280\run.log`，600340 B，SHA256 `0BC1EF239773AFE4D3DD54D9045851B38EE03704122179B8480A7C96760EF70C` |
| 官方 R49 5-1 800×600（`-NoBuild`） | exit0；**144 pass / 0 fail**；VALUES **91/0**（25 盆、savedLevel 42、FLOWER_POT） | `runs\w5m3r10mech_m1_800\run.log:536,2414`，429263 B，SHA256 `0BC6B0B098165E445C817310D7FBFEEA59901281C045DC980CDF9AA70A741E7F` |
| 官方 R49 5-1 1280×720 Wide（`-NoBuild`） | exit0；**144 pass / 0 fail**；VALUES **91/0**（与 800 同值） | `runs\w5m3r10mech_m1_1280\run.log:536,2414`，429276 B，SHA256 `B261ECC0AA5FB3B9B2A65424DE7AF024E8B326A89A6D9D0177124B41C426EDFC` |
| Core 全量 `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo` | exit0；**1985 passed / 0 failed / 0 skipped**（18 s） | `work\w5m3r10mech_core.out`，334 B，SHA256 `FF71AD7DEEEBE1EA8FD827A91D40C6966DDE785373D49F7882070E2EBFD8217D` |
| 仓外独立 Core scratch（复验 R114 + chilled + 对照，见 §2–§3） | exit0；**15 OK / 0 BAD** | `work\w5-m3-review10-mech-r141\scratch-probe-run.log`，5719 B，SHA256 `66D2D0A0E4BD99DF504830DE020BB1E68FEC8547293B08FDB22B5942A7ACA369`；`...\scratchcore\Program.cs` SHA256 `2F1EE97750EDC812872797547806B8D9A01269E1F755743C6A0BD3FFC740FA13` |
| CoordinateGate / LevelIdGate | 各 PASS（205 / 185 files，exit0） | `work\w5m3r10mech_coordgate.log`（110 B，`8DBEC905…`）；`work\w5m3r10mech_levelidgate.log`（148 B，`76579964…`） |

跑法同前：`work\r142-chooser-rerun.ps1`（R105/R49，`-Locale en`）与 `work\r142-chooser-rerun-r8mech.ps1`（R93，locale-neutral，仅去 `--locale/--lang` 注入）；全部 Godot runner 加 `--mute`。第一次 R105 800 run 的 runner 同时完成 build（4.16 s，0/0）；其后各窗 `-NoBuild` 用同一 fresh DLL。

## 2. 复验第九轮修（R114）

### 2.1 R9-VIS-01 — Ladder PLACING 同 tick UpdateReanim

- 源：`Zombie.cpp:4074-4109` `UpdateLadder` 在 `UpdateActions` 内把 phase 置 `PHASE_LADDER_PLACING` 并 `PlayZombieReanim("anim_placeladder", PLAY_ONCE_AND_HOLD, 10, 24fps)`；`Zombie::Update` 同 tick 末尾（`Zombie.cpp:4375,4400`）还会 `Animate()`/`UpdateReanim()`。源 `Reanimation::Update`（`PvzpLib/Reanimator.cpp:427-509`）先 `mAnimTime += 0.01*mAnimRate/mFrameCount`，再对每 track `mBlendCounter--`；故 transition tick 结束就应是 cursor=0.22、blend=9。
- 项目：`PlantZombieActors.cs:2276-2289` `placeElapsed = Max(0, PlaceTicks - LadderPlacementTicks) + 1`；`ActorSprite.cs:1352-1379` 对 `switched && blendTicks>0 && localFrame>0.0001` 的首次 switch 补 `Body.StepBlendTick()`。状态机 `LadderComponent.cs:148-217` 未被 R114 改动。
- 本席 fresh 双窗实际输出（800 与 1280 同值）：
  - `R105M3 PASS R114 Z22 PLACING … | T0 clip=anim_placeladder cursor=0.22 blend=9 remaining=50 dX=0; T1 cursor=0.44 blend=8; last cursor=11 blend=0 remaining=1; placingTicks=50 placedAt=274`
- 同 tick X=0 与 50 个 placing 状态、AddALadder 在 274 未变；`R109/R113 carrying Z22 eats SUNFLOWER … blendCounter=19 local==perTick=0.35147014` 与 `R113 ordinary Z_01 target dies … blendCounter=19 local==perTick=0.10864636` 在双窗全绿。
- 静态副作用核对：`SeekTimedClipFrame` 的其他调用点（Spikeweed/JACK pop/newspaper gasp/Dancer snap/Balloon pop/Zamboni spike death）在切换 tick 的 `elapsedTicks` 为 0，走原路径不变；只有 ladder PLACING 首见 elapsed=1。见 §5 OBS-R10-M-01。

### 2.2 R9-MECH-01 — pre-beat 假 Attacking 中断头恢复源 Walking

- 源：`CheckIfPreyCaught`（`Zombie.cpp:6824-6864`）的 `!mHasHead` 在 6862 与 `IsTangleKelpTarget()`/`HEIGHT_FALLING` 等一起最早 return，不再进入吃拍/Find*；`DropHead` 不改走地 phase，`ZombieNotWalking`（`3961-3995`）也不含 `mHasHead`，所以断头时 `mIsEating=false` 的僵尸仍由 `UpdateZombieWalking`（`4111-4154`）用 `_ground` 走、`UpdateReanim`（`4399-4400`）继续时钟。只有 `EatingActive==true` 才停在吃相。
- 项目：`WalkerComponent.cs:311-341`。`actor.HeadDropped && actor.EatingActive` 保持原早退 `AdvanceEatReanim`；`HeadDropped && !EatingActive` 同 tick 置 `Phase=Walking`、`WalkHardCutPending/ClearWalkBlendPending=true`、清 `EatAnimTime/EatAnimLastTime`，随后 `ActiveWalk → ScaleAwareRate*(chilled?0.5:1) → GaitDriven=true → AdvanceGait`；无 `PickRandomSpeed/RollWalkAnimation`、无 RNG 抽取。
- 官方 R105 fresh 双窗（800/1280 同值）的 R114 check：
  - `R105M3 PASS R114 HeadDropped in pre-beat fake Attacking (non-eat-beat) recovers source Walking next tick: … | preAge=545 mod4=1 afterDamagePose=True phaseAfter1=Walking headDropped=True eatingActive=False local0=15.014628->15.126787 x0=259.87534->259.72635 xFinal=258.5115 speed=0.2583491->0.2583491 anim=anim_walk2 clipPre=anim_eat clipAfter=anim_walk2 activeBlendAfter=False draws=[1,1,1,1,1,1,1,1,1,1,1] wallHP=4000/4000 health=69`
  - R113 的 `HeadDropped walking Z_01 never acquires plant … 20 real ticks stay Walking … X continues decreasing` 双窗仍绿；R112/R113 的 ladder→pre-beat hard cut/同 tick StopEating 检查亦仍绿。

**仓外独立 Core scratch（本席新写，只复制 HEAD sources，不写主仓）**：
- 11 个 pre-beat 断头场景全部 OK：暖 seed `0x6C330001/0002/0011..0016`（8 个，entryAge%4 ∈ {3,2,0}）、chilled seed `0x6C330101..0103`（3 个，%4 ∈ {3,2,0}）。
- 每个场景：`ApplyDamage(z,200,Normal)` → HP 270→70、`HeadDropped=true`、`IsAlive`、仍在 Attacking 且 `EatingActive=false`（0 RNG draw）。下一 `Step`：`Phase=Walking`、`EatingActive=false`、`dX<0`、`dLocal==expLocalDelta`（到打印精度）、`Speed/WalkAnimation/WalkRateFps` 均不变、`WalkDeltaX==实际 dX`、`GaitDriven=true`、`WalkHardCutPending=true`、`ClearWalkBlendPending=true`、`draws=1`、plant HP 4000 不变。随后 29 tick：无状态回退、无多吃、`draws=1/tick`、每 tick `X变更==WalkDeltaX`、`WalkLocalFrame` 期望累加误差 0（`badTicks=badDraws=xMismatch=localBad=0`）、30 tick 后仍存活、`X` 明显减小、plant HP 仍 4000。
  - 例（暖）：`seed=0x6C330001 entryAge=567%4=3 … X=229.8472->228.3748 local=39.1114->43.6146 dX(第1tick)=-0.184052 dLocal=0.150108=expLocalDelta draws1=1 damageDraws=0 hardCut=True clearBlend=True nonMono=0 localBad=0 plantHP=4000/4000`。
  - 例（%4==0 入口，覆盖到吃拍当口进假 Attacking 的窗口）：`seed=0x6C330016 entryAge=832%4=0 … rate0=10.32639->10.32639 anim=anim_walk2 nonMono=10 xMismatch=0 localBad=0 plantHP=4000/4000`。`nonMono=10` 是 `_ground` 有零增量帧（源步态本就不是每 tick X 严格递减）；每 tick `X变化==WalkDeltaX`、`WalkLocalFrame` 期望累加一致。
  - 例（chilled）：`seed=0x6C330101 chilled=True … rate0=5.44716 (约暖态半速) dX=-0.065369 dLocal=0.053314 expLocalDelta=0.053314 draws1=1 plantHP=4000/4000`；3 个 chilled 全 OK。
- 对照：`alreadyEatingHeadDrop seed=0x6C330004` 断头后 8 tick 仍 `Phase=Attacking, EatingActive=True`，X/local 冻结、`draws=1`、plant HP 4000，符合源 `mIsEating` 仍 true；`walkingHeadDrop seed=0x6C330005` 在 Walking 被伤 200 后 20 tick 仍 Walking、`sawAttacking=False`、X/local 继续、plant HP 不变。
- 回归重验 R113 StopEating 同 tick：暖 `seed=0x6C330006` / chilled `seed=0x6C330007` 均 `draws=2`、`local==perTick`、`WalkRateFps==expected`（chilled 为一半）、`X==x0`、`hardCut=False`。
- scratch 的 `src/Actors/WalkerComponent.cs` 与主仓 HEAD 同为 SHA256 `B966DECDEAE1FA5C957C475E28186177896495D06D5507B887F15E81F7C6934A`（其余 src 从 HEAD 复制；`LadderComponent.cs` 42B387…）。

## 3. 全链 / 静态复验要点

- R114 commit 8 files：production 仅 `src\Actors\WalkerComponent.cs`、`src\Presentation\Actors\ActorSprite.cs`、`src\Presentation\Actors\PlantZombieActors.cs`；`R105W5M3Probe.cs`、`W5M3R112Tests.cs` 兼容更新、新 `W5M3R114Tests.cs`、docs。R114 **无** 音频/资源/RNG 新调用（`git show --stat a7f0930`；行级 diff 复核）。
- 音频面：官方 R105 双窗 82/0 含 R106–R108 的 KERNEL/BUTTER 命中/落地音（`kernel_splat`、`butter`、无 generic hit）、Z22 完成时 `ladder_zombie.ogg` 恰一 cue、R109–R113 的 chew/StopEating 链；R114 不动音频，未发现新音频 FAIL。全部 runner 为 `--mute`（无听感/录波证据，不作听感 PASS；属于范围外）。
- 5-2（R93）与 5-1（R49）双窗重新实跑分别 136/0、144/0（含 chooser/entry age、pre-beat、R114 相关机制），未见被 R114 破坏；5-1 VALUES 双窗同为 91/0，25 盆、savedLevel 42、FLOWER_POT。
- 本轮未重跑 validate-data / golden / selftest / capability（机制席范围：fresh 官方机制探针 + Core + 独立 Core scratch；另跑了两个静态 gate PASS）。未做 1280 像素对比、未重扫旧全量、未验 replay / 磁力×Z22（deferred，不计 PASS/FAIL）。

## 4. 探针自校（非产品 FAIL；如实记录）

- 初始独立 scratch 把“30 tick 每 tick X 严格下降”当作断言：3 个暖 seed 触发；查明是 `_ground` 本身有零增量帧（`nonMono=10` 而 `xMismatch=0`、`dX==WalkDeltaX` 每 tick 成立、`localBad=0`）。改为校验 `dX==WalkDeltaX` 与 `WalkLocalFrame` 期望累加后全部 OK；这不是产品 FAIL。
- 初始 scratch 要求断头后第 1 tick `Health==hpAfterHit`；`0x6C330001` 恰在第 1 tick 有一次 `Rand(5)==0` 的源 bleed（70→69），造成一次探针假 BAD；改为允许 ≤1 的源 bleed（并核对 plant HP 不变）后 OK。
- walking 对照最初想在 Core host 中“等到 in-range 且仍 Walking”再伤；12 个 seed 都在 in-range 同时进入 Attacking（host 查询/时序差异，非产品）。改为沿用官方 R113 的 20-tick Walking→断头→仍 Walking 对照。最终 scratch `TOTALS ok=15 bad=0`。

## 5. 不阻断的观察（OBS，非 FAIL）

- **OBS-R10-M-01**：R114 新增的 `SeekTimedClipFrame` switch-tick `StepBlendTick` 是通用分支。若其它 timed clip 的首次 visual sync 已经是 `elapsed>0`（延迟 sync 或状态在同步前已推进），其 blend 也会在同 tick 多降 1；这符合源 `Reanimation::Update` 先推进 `mAnimTime` 再 `mBlendCounter--` 的事实（`Reanimator.cpp:434-509`）。M3 内只有 ladder PLACING 命中；其余调用点常规切换 tick elapsed=0，R105/R93/R49 双窗全绿。仅作记录，不判 FAIL。
- **OBS-R10-M-02**：R114 的 `HeadDropped && !EatingActive && Attacking` 恢复分支理论上也可能被范围外的 path 触发（例如把 `EatingActive` 清掉而 phase 仍 Attacking 的 HP≥1800 的 ApplyBurn 精英分支）；5-3 首通 allowed（Z_01/Z_02/Z_22）无此对象/路径，不是本轮 FAIL；留待相应 milestone 再核。

## 6. 复现 / 证据索引

```powershell
# cwd = D:\all\项目\DSH工作区；项目根 D:\all\项目\PVZGodotZP（HEAD a7f0930）
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r10mech_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r10mech_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5m3r10mech_m2n_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5m3r10mech_m2n_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r10mech_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r10mech_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo
# 仓外独立 Core scratch（仅复制 HEAD 的 Core/Data/Actors/Simulation + LevelSceneRoute，不写主仓）
dotnet run --project work\w5-m3-review10-mech-r141\scratchcore\W5Review10Probe.csproj -c Debug --nologo
```

- 关键行：`runs\w5m3r10mech_800\run.log` 的 `R105M3 PASS R114 …`（PLACING、pre-beat HeadDropped）与同文件 R109–R113 段；1280 同值行在 `runs\w5m3r10mech_1280\run.log`。
- 独立 scratch 输出：`work\w5-m3-review10-mech-r141\scratch-probe-run.log`（`TOTALS ok=15 bad=0`，SHA256 `66D2D0A0…`）；Program.cs SHA256 `2F1EE977…`。
- 静态 gate：`work\w5m3r10mech_coordgate.log`（PASS 205 files）、`work\w5m3r10mech_levelidgate.log`（PASS 185 files）。
- 本轮只新增本报告；未改 production/test、未 commit。收尾时工作树仅见 DATA 席的未跟踪 `docs/INDEPENDENT_W5_M3_REVIEW10_DATA_R141.md`（非本席创建）与本报告。

## 7. 最终判定

**PASS — W5-M3 第十轮机制 / 音频席，HEAD a7f0930，首通范围：新 FAIL = 0。** R114 的 R9-VIS-01、R9-MECH-01 双窗与独立 Core 动态复验成立，官方 R105 82/0×2、R93 136/0×2、R49 144/0×2、Core 1985/0、独立 scratch 15/0、两静态 gate PASS；未发现新的产品级机制/音频 FAIL。磁力×Z22 与 W5 finished replay 仍 deferred，未计 PASS/FAIL；本席只新增本报告。
