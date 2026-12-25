# W5-M3 第九轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m3-review9-mech`（只读机制/音频席）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review9`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`758bcfd92fbb86bc7da94461ee75e41e524452ab`（`758bcfd`，W5-M3 第八轮全修 R113）。开工时工作树 clean。未改 production/test、未 commit；仓内只新增本文件。
> 范围：只验 5-3/5-2/5-1 与 R113 近期改动；首通范围。W5 finished replay 与磁力吸 Z22 分别按 `WORLD5_SCOPE.md` §8#11/#12（及 lead 裁定）deferred，不阻断 M3，也未计 PASS/FAIL；未重扫 4-1 前/第四大关旧全量。原版路径：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src\Lawn\Zombie.cpp`（下称“源”）。证据根：`D:\all\项目\DSH工作区`（无盘符的 `work/`、`runs/` 相对此根）。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第九轮机制/音频席（HEAD 758bcfd，首通范围）：新 FAIL = 1，M3-R9-MECH-01（中高，G2 状态持久冻结/走地位移）。**

R113 的三项修复在官方 fresh 双窗与本席独立复跑下成立（含普通/carrying `StopEating` 同 tick、HeadDropped 仅在 Walking 的获取门、pre-beat ClearBlend 定向）；但 **R113 只堵了“头在 Walking 时被打掉”**。若 Z_01 **已经进入吃相的 pre-beat 假 Attacking 窗口**（`Phase=Attacking, EatingActive=false`）时头被打掉，`WalkerComponent` 的 Attacking `HeadDropped` 早退每 tick 直接返回：它永远不再走回并永远停在 Attacking，`X`、`WalkLocalFrame` 全部冻结，直到仅靠断头 bleed 死亡；源从未进吃相，`mIsEating=false`，应是继续 `_ground` 走路。已用两个 fresh seed 真实 `ActorSimulation.Step` 复现，不是静态猜测。

| 新 FAIL | 严重度 | 一句话 |
| --- | --- | --- |
| **M3-R9-MECH-01** | 中高（G2 状态机、动画/位移；5-3 首通可达） | HeadDropped 落在 pre-beat 假 Attacking 窗口：项目把假吃相变成永久冻结（30 tick 后仍 Attacking、X/local 不变）；源是仍 Walking 的断头走地僵尸，应继续步态。 |

## 1. 本席 fresh 实跑（HEAD 758bcfd）

| 项 | 结果 | fresh 证据（相对 `D:\all\项目\DSH工作区`） |
| --- | --- | --- |
| 官方 R105 5-3 800×600（runner 构建+运行，exit0） | **79 pass / 0 fail** | `runs\w5m3r9mech_800\run.log`，118354 B，SHA256 `A623FB5F405B0984908AB851396E58F8DCB75A1A8C182336D04DFB70CBE68A3A` |
| 官方 R105 5-3 1280×720 Wide（-NoBuild） | **79 pass / 0 fail** | `runs\w5m3r9mech_1280\run.log`，118140 B，SHA256 `E70F6E73CD1104B4EDFBD8631D667C31FE4B50029F63E3EE149743838B2113AB` |
| 官方 R93 5-2 800×600（locale-neutral 重跑） | **136 pass / 0 fail** | `runs\w5m3r9mech_m2n_800\run.log`，599959 B，SHA256 `2974B6405121C884FBA011F7070570C0829EDBDCC17823C2219C77E6D70269B8` |
| 官方 R93 5-2 1280×720 Wide（locale-neutral 重跑） | **136 pass / 0 fail** | `runs\w5m3r9mech_m2n_1280\run.log`，599954 B，SHA256 `23A509C17D9BDC736E94356F642A864EAB408A37642AF36BB9A50254627A4363` |
| 官方 R49 5-1 800×600 | **144 pass / 0 fail** | `runs\w5m3r9mech_m1_800\run.log`，429184 B，SHA256 `DF138B9A243365D3507D5B2359293D241A74F49BCDE5FCB1D6A8720F922650C0` |
| 官方 R49 5-1 1280×720 Wide | **144 pass / 0 fail** | `runs\w5m3r9mech_m1_1280\run.log`，429014 B，SHA256 `6C53D8894F615C9CC36021730C5C0FC426A97B5E61A6703A37B41339DA0ACFD2` |
| Core 全量（HEAD build，`--no-build`） | **1984 passed / 0 failed / 0 skipped** | 本席 fresh 命令输出；`tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo`，16 s |
| 仓外独立 Core scratch（新 FAIL + controls） | **2 OK / 2 BAD；2 个 BAD 都是 M3-R9-MECH-01 的两个 seed** | `work\w5-m3-review9-mech-r141\scratch-probe-run.log`，1739 B，SHA256 `C644ABC50D19333595E76E22D11F6684C8ED26A2B6E87E32109FC1CC780EEFB4`；`...\scratchcore\Program.cs` SHA256 `5AE4BA9D536317C94CCFEF1A447AC4BE4ECE66AB9664D743159892DF15A4790A`；scratch 的 `src/Actors/WalkerComponent.cs` 与主仓同为 `186D1CC2379D5FA51B2D2A207E32D1E25FF9413C59F9C7AE324531573188AB3B`。 |

**R93 透明记录**：首次用带 `--locale en/--lang=en` 的官方 runner 跑 R93，两窗各 `133/3`；3 条均是 CN profile 应中文而 runner 强制 en 的探针输入冲突。按第8轮同一 `work\r142-chooser-rerun-r8mech.ps1`（仅去 locale/lang 注入）重跑得上表 `136/0`；第一次日志不当作产品 FAIL，也不当作通过证据。全部 Godot runner 均 `--mute`。

## 2. 新 FAIL 详证

### M3-R9-MECH-01（中高，G2）— 断头发生在 pre-beat 假 Attacking 窗口：永久停在吃相/位移冻结，而非源 Walking

**原版（源）**
- `Zombie::CheckIfPreyCaught` `6824-6864`：`!mHasHead` 在 `6862` 与 `mZombieHeight==HEIGHT_FALLING` 等一起**最早返回**。所以断头后该函数每 tick 立即返回，不会再取目标、不会改状态。
- 同函数 `6866-6874`：先过全局吃拍门 `mZombieAge % aTicksBetweenEats != 0 return`；`6876-6889` 才找 rival/植物，`EatPlant` `7033-7057` 才 `StartEating()`。源里普通 Z_01 在吃拍前**一直是正常走地 phase**，不会先摆出持久 `Attacking`。
- `Zombie::ZombieNotWalking` `3961-3995` 的早退不含 `mHasHead`，只含 `mIsEating`/immobilized/特殊 phase。头在未吃时掉落后 `mIsEating=false`，故 `UpdateZombieWalking` `4111-4154` 仍每 tick 以 `_ground` 位移 X；末尾 `UpdateReanim` `4400` 仍推进 walk 时钟。`DropHead(3514)` 不改走地 phase，也不置 `mIsEating=true`。
- 仅头已掉但**已经真吃过**（`mIsEating=true`）才是留在当前吃相：那里 `CheckIfPreyCaught` 虽早退，`mIsEating` 仍 true，`ZombieNotWalking` 继续挡走地。

**项目（HEAD 758bcfd）**
- `src\Actors\WalkerComponent.cs:594-611`：Walking 的 `frameEvent` 提前把 `Phase=Attacking`（这是本席已知/前轮 OBS 的 pre-beat 假吃相近似）；真正 `EatingActive=true` 到 `:386-397` 的吃拍才设置。故在首吃拍前存在 `Attacking && !EatingActive` 窗口。
- `src\Actors\WalkerComponent.cs:314-318`：Attacking 分支看到 `actor.HeadDropped` 就 `AdvanceEatReanim(actor); return;`。它在 `:322` 的 rival/植物/吃拍判断与 `:359-365` 的 StopEating→Walking **之前**。因此断头落在假 Attacking 窗口后，每 tick 都走此早退：`Phase` 不再回 Walking、`X` 不走、`WalkLocalFrame` 不推进，`EatingActive` 永远 false，仅 `:423` 的每 tick 断头 bleed 继续。
- R113 新增的 `!actor.HeadDropped` 只加在 Walking 的 `hasRivalTarget` `:511` 与 `canAcquirePlant` `:518`。已经 `Phase==Attacking` 的僵尸根本不执行这两个 Walking 门；它们不会把假吃相恢复为 Walking。
- **探针盲区**：`tests\PVZGodotZP.Core.Tests\W5M3R113Tests.cs:109-137` 的 `HeadDroppedWalkingZ01_...` 明确先在 Walking（`:115-118`）再掉头；官方 R105 R113 新检查也在 `Phase==Walking` 时伤 200。两者都未覆盖“已在该 pre-beat Attacking 窗口时才掉头”。所以 Core 1984/0 与官方 79/0 抓不到。

**本席独立动态复现（仓外 scratch，真实 `ActorSimulation.Step/ApplyDamage`，未写主仓）**
- 场景：`ActorCatalog.LoadEmbedded()`，Roof 行0，`P_04 WALL_NUT` x=200、`Z_01` x=330（GroanCounter 置大避免环境 RNG 干扰），真实 Step 到 `Phase==Attacking && !EatingActive`，再 `ApplyDamage(z,200,Normal,host)`，然后 30 个真实 `host.Advance(); ActorSimulation.Step(z,host);`。
- seed `0x6C330001`：进 Attacking age=567(`%4=3`)；伤后 HP `270→63`、`HeadDropped=True`、仍存活；30 tick 后 **phase=Attacking、EatingActive=False、X=229.84717→229.84717（dX=0）、WalkLocalFrame=39.1114→39.1114（dLocal=0）、从未回到 Walking、plant HP 4000 不变、每 tick 只 1 个 bleed draw**。
- seed `0x6C330002`：age=647(`%4=3`)；伤后 HP `270→63`；30 tick 后 **phase=Attacking、EatingActive=False、X=229.98746→229.98746（dX=0）、local=39.1127→39.1127、从未 Walking、plant HP 4000、每 tick 1 bleed draw**。
- 对照（同一 scratch 日志）：`0x6C330004` **已真吃**（EatingActive=true）后伤 200 → 保持 Attacking、X/local 不动，合源 `mIsEating` 仍 true；`0x6C330005` chilled Z_01 普通 StopEating → 2 draws、Walking、local==perTick=`0.061152`、rate `.5` 正确，证 R113 同 tick 修在冷速也成立。

**为何不是已接受的短暂 pose 近似**：前轮 OBS-R8-01 接受的是“从假吃相到下一吃拍最多几 tick 的短暂提前摆姿/不走”。这里 `HeadDropped` 分支抢先每 tick 返回，令 `onEatBeat` 永不执行、`EatingActive` 永不置 true，假姿态无法在下一吃拍关闭；它会持续到断头 bleed 把人耗死（约 60+ HP，按 mean 5tick/HP 可数百 tick）。这是可观察的持续走地缺失/吃相冻结，源从始至终是 Walking；非 RNG 误抽（bleed draws 数对，故不列 G7）。

**修复方向（供制作）**：在 `WalkerComponent` Attacking 的 `actor.HeadDropped` 早退前区分 `actor.EatingActive`。若 `!EatingActive`（本案 pre-beat 假吃相），按源“仍走地、断头只早退查询”回到 Walking 并恢复 `_ground` 步态/时钟（还应在该 tick 将 `WalkHardCutPending=true`/清假吃相 blend，与本轮 pre-beat 恢复一致）；若已 `EatingActive=true` 则保持现有吃相早退。补 Core+官方：Walking→假 Attacking（!EatingActive）→伤 200 掉头→逐 tick X/local 继续、Phase 回 Walking、只 bleed draws；另留已真吃掉落对照保持原状。

## 3. R113 目标修复 / 音频复核（通过部分）

- **R8-MECH-01 普通/carrying StopEating 同 tick**：官方 R105 双窗 `79/0`（新增 4 checks 含普通目标死亡和断头走地），Core `1984/0` 包含 `W5M3R113Tests`。本席把第8轮仓外 Core 探针原样更新到 HEAD 源码重放，P4 从旧 BAD 转全 OK：Z_01 两 seed 触发 tick `WalkLocalFrame=perTick=0.153861/0.156418`（旧 0），carrying Z_22 `0.349019=perTick`、draws=1；后续逐 tick 累加正确。冷速 fresh 另测 `perTick=.061152`、rate=.5 正确（上式日志 `0x6C330005`）。
- **R8-DATA-01 Walking 断头 gate**：官方 R105 `:489` 附近新增真实场景 Walking WALL_NUT 前伤 200→20 tick 始终 Walking、无咬、X 继续减、仅 bleed；本席官方双窗日志全绿。它只覆盖 Walking 起手，见 §2 的 pre-beat Attacking 洞。
- **OBS-R8-02 ClearBlend 定向**：静态核对 HEAD diff：`ActorSprite.SeekWalkFrame` 只有 `switched && clearWalkBlend` 才 `ClearBlend`，`ActorInstance.ClearWalkBlendPending` spawn 重置、只在两处 pre-beat 假 pose 返回（`WalkerComponent.cs:371-373` / `LadderComponent.cs:53-59`）置位，`PlantZombieActors.cs:2405-2406` 传入后一次消费；普通 StopEating blend20 路径不再清旧 blend。本席未做额外真窗像素复验，不把它单独写成视觉 PASS（本轮只凭源码 diff + 官方79/0回归）。
- **音频**：R113 `758bcfd` diff 仅 `ActorInstance/LadderComponent/WalkerComponent/ActorSprite/PlantZombieActors/R105Probe/tests/docs`，无音频调用或资源变更；fresh R105 79/0 未报 Cue 回归。未做实际听感/实声卡延迟，`--mute` 下不作听感断言。

## 4. 复现 / 证据索引

```powershell
# cwd = D:\all\项目\DSH工作区；项目根 D:\all\项目\PVZGodotZP
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r9mech_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r9mech_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r9mech_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r9mech_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
# R93 用 locale-neutral 的 work\r142-chooser-rerun-r8mech.ps1；tag w5m3r9mech_m2n_800 / _1280，-NoBuild，1280 加 -Wide
dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo
# 仓外新 FAIL 探针（仅复制 HEAD 的 Core/Data/Actors/Simulation+LevelSceneRoute.cs，不写主仓）
dotnet run --project work\w5-m3-review9-mech-r141\scratchcore\W5Review9Probe.csproj -c Debug --nologo
```

- 新 FAIL 关键行：scratch 日志 `P9-Q seed=0x6C330001` / `0x6C330002` 两条 BAD 原文（30 tick 后仍 Attacking、dX=0、dLocal=0）；scratch `Program.cs` 的 `ProbeHeadDropDuringPrebeatAttacking`；项目 `src\Actors\WalkerComponent.cs:314-318, 386-397, 511, 518, 594-611`；测试 `tests\PVZGodotZP.Core.Tests\W5M3R113Tests.cs:109-137`；源 `Zombie.cpp:3961-3995, 4111-4154, 4311-4400, 6824-6890, 7033-7057, 3514(DropHead)`。
- 本轮未另跑 validate/golden/selftest/静态 gate/capability（机制席收敛范围仅 fresh 机制探针+Core+仓外独立探针）；不宣称那些门禁在本轮复跑。未重扫旧全量，未改 production/test，未 commit。

## 5. 最终判定

**FAIL — W5-M3 第九轮机制/音频席，HEAD 758bcfd，首通范围：新 FAIL=1（M3-R9-MECH-01，中高；G2）。** R113 目标修在官方双窗 79/0、Core 1984/0 与仓外复跑下成立，但“头在 pre-beat 假 Attacking 时掉落”仍被永久困在 Attacking：X/local 全冻、仅 bleed，源应继续 Walking 步态。按 `FIDELITY_GATES` §4，任一产品 FAIL 即打回并重做三遍独立验证，本轮不可发布。磁力×Z22 与 W5 finished replay 仍 deferred，未计 PASS/FAIL；本席只新增本报告。
