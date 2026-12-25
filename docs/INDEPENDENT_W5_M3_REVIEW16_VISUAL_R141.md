# W5-M3 第十六轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m3-review16-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review16`（lead 派工：角度=W5-M3第十六轮视觉/坐标/宽屏）。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD **`f013108f1d2cbbc146c48914bb45634bf1f16a6a`（`f013108`，R120 修第15轮 DATA FAIL）**。开工 `git status --short` 为空；本席未改 production/test/data、未 commit、未 build 主仓源码（runner 的常规增量 build 输出到其 bin 目录）；仓内只新增本报告。开工/落盘间另有并行 DATA 席新增 `docs/INDEPENDENT_W5_M3_REVIEW16_DATA_R141.md`，不是本席改动。
> 证据根=`D:\all\项目\DSH工作区`（下文相对路径默认此根）；本轮 scratch=`work\w5-m3-review16-visual-r141`；原版对照=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 已读/核对：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §0/§2/§8.11/§8.12 及首通边界；`W5_M3_R105..R120.md`（逐轮标题/结论/修法；R117..R120 重点）；`INDEPENDENT_W5_M3_REVIEW1..15_{VISUAL,MECH,DATA}_R141.md` 三席逐轮结论与关键 FAIL；`W5_M2_REVIEW15..17` 三席结论；`git show --stat HEAD` 与 R120 源码/probe/Core diff 全读。
> 范围：只验 **5-3 / 5-2 / 5-1 / R120 近期改动**，**首通**；W5 finished-adventure replay 按 `WORLD5_SCOPE` §8#11 deferred；磁力×Z22 Ladder 按 §8.12 defer 到 M4 前、不阻断 M3、未修未计 PASS/FAIL；未重扫 4-1 前或第四大关旧全量。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第十六轮视觉 / 坐标 / 宽屏席（审定 HEAD `f013108`，首通范围）：新 FAIL = 2 条，`W5-M3-R16-VIS-01`、`W5-M3-R16-VIS-02`（均 G2 动画同 tick 时序；800×600 与 1280×720-Wide 逐字同值复现）。**

- **R120 第15轮唯一 FAIL（黄油同 tick 场景）的修成立**：fresh 官方 `R105W5M3Probe` 800×600 / 1280×720-Wide 各 **104 pass / 0 fail**；本席仓外 scratch 同 seed `2026121510` row3（R15 DATA 原 FAIL seed）与新 seed `2026121601` row2 各双窗复验：先破盾再同 tick 真实桥 `ApplyButterToActor`，立即 `anim_eat cursor0 blend20 ACTIVE / AutoAdvance=false / counter400`，冻结 `k1=19A,k2=18A,k18=2A,k19=1A,k20=0f,k30=0f,k399=0f` 逐 tick 恰一次，k400 解冻 counter0/blend0/仍 anim_eat/时钟恢复、k409 存活。
- **fresh 官方六跑全绿**：M3 5-3 双窗 **104/0**；M2 5-2 双窗 **136/0**；M1 5-1 双窗 **144/0**，两窗 battle digest `9C054AD5209480E2` len1068 相同；Core **1997 / 0 / 0**；CoordinateGate / LevelIdGate PASS；`git diff --check HEAD~1 HEAD` exit0。
- **但换新角度抓出 R120 修复边界外的两条实际产品级视觉时序缺口**：
  1. **R16-VIS-01（中低，G2）**：Z22 携梯吃非梯植物时，**不带 BUTTER 的直射命中（真实 `ApplyDamageToActor`）把 LADDER 盾打空**。命中 tick 末/下一 host tick 前仍真实显示旧 `anim_laddereat`/旧 cursor，而不是源 `DetachShield → PlayZombieReanim("anim_eat",LOOP,20,0)` 的 `anim_eat frame0/cursor0/blend20`；下一 tick 才跳到 `anim_eat cursor.345/blend19`，**blend20/frame0 快照整帧未显示**。R120 官方探针在 `ApplyDamage` 后手动 `SyncVisualFrame` 才看到 pending 生效，实际 `ApplyDamageToActor` 没有 Sync；纯黄油同 tick 之所以生效是因为 `ApplyButterToActor` 自己马上 Sync。
  2. **R16-VIS-02（低，G2，R120 新 flag 残留）**：上述破盾置 `EatRestartPending=true` 后，若当前植物格在同一 tick 内消失（例如另一只僵尸同 tick 已吃完整格或铲子），下一 tick Z22 的 `Walker` 已 `StopEating`→`Walking`，但 `EatRestartPending` 未清；到**下一餐第一次进入 Attacking** 时残留 flag 在普通 Seek 之前强制 `StartBlend20/cursor0`，随后同一 Sync 的普通 `SeekEatFrame(EatAnimTime=.015)` 因 clip 已是 `anim_eat` 且 cursor 变了而立刻 `StepBlendTick` **20→19**；同 seed、同非携梯/无 pending 对照为 **blend20**。
- **5-3 UI / 宽屏目检无新外观问题**：fresh 10 PNG；01–04 两窗各与第15轮对应文件 SHA256 全同；仅 05 变化（R120 新增场景置于 05 Shot 之前）。本席已看 fresh 05 两窗：屋顶底图、6 卡（SUNFLOWER50 / WALL_NUT50 / TALL_NUT125 / PUMPKIN125 / KERNEL_PULT100 / FLOWER_POT25）、阳光450、盆/向日葵/TALL_NUT/Z22/太阳、Menu 与 LEVEL 5-3 均正常，无白边/缺块/越框/错位；1280 只多左右街景且 root x 居中。

## 1. 本轮 fresh 实跑（本席自跑）

Runner=`work\r142-chooser-rerun.ps1`（M2 沿用同款去 locale 注入的 `work\r142-chooser-rerun-r13data.ps1`）；本席驱动=`work\w5-m3-review16-visual-r141\run-official.ps1`。全部 Godot `--mute`。

| 检查 | 结果 | 证据（相对 DSH工作区）及 SHA256 |
| --- | --- | --- |
| R105 M3 800×600 | exit0；**104 / 0**；848 行；128947 B；`:691` SUMMARY | `runs\w5m3r16vis_m3_800\run.log`，`3107934950858DD2D44C0536B03A1B869EE9A1EA319DFDD8B4B1F3FC947BFE7A` |
| R105 M3 1280×720-Wide | exit0；**104 / 0**；848 行；128943 B；`:691` SUMMARY | `runs\w5m3r16vis_m3_1280\run.log`，`DEE69A5D1B0090BB97E06A4F78A24931939BFDD5DCF7EFC5E7115AE973746077` |
| R93 M2 800×600 | exit0；**136 / 0**；3944 行；598614 B；`:3160` | `runs\w5m3r16vis_m2_800\run.log`，`658ECCEF6387B871871C9721A9122558D27E7B4E6EC6F418E90E48EDE62EFCB5` |
| R93 M2 1280×720-Wide | exit0；**136 / 0**；3950 行；599567 B；`:3168` | `runs\w5m3r16vis_m2_1280\run.log`，`9637DD4483F769DDDFDC1870AF1EC1A58749D1FE11F4C6B85EED4973A0050686` |
| R49 M1 5-1 800×600 | exit0；**144 / 0**；3077 行；428674 B；`:2414`；digest `:537` | `runs\w5m3r16vis_m1_800\run.log`，`5524700E025F3CAF508C4F645EA3E9A5256CDC8CF7E90E42A233547BAFD41844`；battleHash=`9C054AD5209480E2` len1068 |
| R49 M1 5-1 1280×720-Wide | exit0；**144 / 0**；3077 行；429014 B；`:2414`；digest `:537` | `runs\w5m3r16vis_m1_1280\run.log`，`4B308493D1FD0445B17E12C5D6BDFA3001FFB1957DECCF5AEE857638C73DE13B`；同 digest |
| fresh solution build（800 首跑内） | exit0，0 errors / 0 warnings / 4.38 s | `runs\w5m3r16vis_m3_800\build.log`，84 B，`C1DFF9E803E07860B6C851CBC2D5FFD634EF5816592627B204743B9DF64DF250` |
| Core 全量 `dotnet test … -c Debug --no-build --nologo` | exit0；**1997 passed / 0 failed / 0 skipped**，22 s | `work\w5-m3-review16-visual-r141\core-test.log`，334 B，`3576BF72154F2401501438508295053DEC25328DC8A1E0776A9CC03920F444C2` |
| 静态 CoordinateGate / LevelIdGate | PASS（205 files）/ PASS（185 files） | `work\w5-m3-review16-visual-r141\coord-gate.log` `8DBEC905…A42F`；`levelid-gate.log` `76579964…D955` |
| `git diff --check HEAD~1 HEAD` | exit0，无输出 | 本席直接执行 |

R105 fresh R120 官方 pin 在 `runs\w5m3r16vis_m3_800\run.log`（1280 同号）`:682` 是 PASS（`R120 … immediate clip=anim_eat … frozen k1=19A…`），`:691` SUMMARY。01–04 PNG 两窗各与第15轮文件哈希全同（800：`9F62792D…1D82` / `60BB2BE1…09C4` / `DF960352…0C0A` / `76306CAE…CFC1`；1280：`3A61D219…B055` / `DFF8D862…BA1C` / `C1C6DE9F…7FC5` / `AE7E9249…1A6E`）；fresh 05 为 800 `8C8E38BCCEC59BA395958A05B700E2EB88BE4F5C879F2EA76A1E17745F628DF7`、1280 `366CB593C4077DB113D5D3F16F2DA2C12E48D9BE63C50EB085F2730D47074AAD`。

## 2. R120 目标修复复验（独立 scratch，真窗，双窗）

本席复制上一轮仓外 scratch（不碰主仓），将 `src` 同步到 HEAD `f013108`；只新增/运行 scratch 内 `src\Dev\W5Review16VisualProbe.cs`（68845 B，SHA256 `1C00E07316249BBF443F40DC68920DCF1FAA1759253F97E3DD52343E74D5BAA4`）+ `.tscn`（193 B，`4547852F…474A`），入口 `work\w5-m3-review16-visual-r141\run-scratch.ps1`（4339 B，`0F620F66…53B0`）。真实非 headless Windows 窗、`Engine.TimeScale=0`；真实 5-3 `LevelScene`、pointer 选6卡→Battle、真实 `rt.Step()`、读真实 `Actor.Sprite.Body.CurrentAnimation/Cursor/MaxBlendCounter/HasActiveBlend/AutoAdvance`。

**最终 scratch 双窗各 45 pass / 2 fail**（唯一2失败=下面两条新 FAIL；不含任何 fixture/控制错误）：
| tag | 结果 | 日志 |
| --- | --- | --- |
| `w5r16v_800d` 800×600 | exit0；**45 / 2**；`SUMMARY :1091` | `work\w5-m3-review16-visual-r141\runs\w5r16v_800d\run.log`，237771 B，1470 行，`9B84E26AC4D9BC4A6B458DE54195ABD14403F21966EF4CFD804DB303D08C778A`；build log 86 B `11B1C23E…669E` |
| `w5r16v_1280d` 1280×720-Wide | exit0；**45 / 2**；`SUMMARY :1091`（-NoBuild 同 DLL） | `work\w5-m3-review16-visual-r141\runs\w5r16v_1280d\run.log`，237904 B，1470 行，`B5D04448333F9535E3885CB9DB0A8E3AAE63B23AC645BAB661CBD1A9B1580200` |

两窗 `^R16V` 行关键业务值/行号完全相同（仅 tag/visible/out 不同）。R120 目标（均为 `R16V PASS`）：
- `R16ButterOriginalSeed` seed `2026121510` row3：`:225` steady `clip=anim_laddereat cursor=11.729994 blend=0/False eat=.50999975 eating=True carrying=True shield500`；`:226` 破盾后 `shield0/type0 carryFalse Attacking EatingActive True EatTime0/Last -1 pendingTrue speed .8049472不变`；`:228` 同tick butter 后 `clip=anim_eat cursor0 blend20/True autoFalse counter400 guard=1092=tick`；`:231` 冻结 `k1=19A,k2=18A,k18=2A,k19=1A,k20=0f,k30=0f,k399=0f`，`bad=0 frozenBad=0`；`:232` k400 `b400=0 advanced=True counter0 blend0/False clip400=anim_eat`，k409 anim_eat/alive。
- `R16ButterFreshSeed` 新 seed `2026121601` row2：`:441` steady `anim_laddereat cursor=12.074994 eat=.52499974`；`:443` 立即 `anim_eat0/blend20 active`；`:445` 同序 `k1=19A…k20=0f/k399=0f bad=0 frozenBad=0`；`:446` thaw 恢复、k409 anim_eat/alive。

## 3. 新 FAIL 1 — `W5-M3-R16-VIS-01`：不带黄油的真实破盾命中 tick 不应用待重启，旧 `anim_laddereat`/旧 cursor 残留到下一 tick

### 3.1 源 oracle
- `Board.cpp:4981-5002` `UpdateGameObjects` 顺序：plants → zombies（含 `UpdateReanim`）→ projectiles；命中在当 tick zombie 更新后、Draw 前，后续 projectile 内没有第二次 `UpdateReanim`。
- `Zombie.cpp:8846-8886` `DetachShield`：LADDER 且 `mIsEating` 时 `PlayZombieReanim("anim_eat", REANIM_LOOP, 20, 0.0f)`。`Reanimator::PlayReanim`（`Reanimator.cpp:1335-1345`）→ `StartBlend(20)` 立即置 blendCounter20、`SetFramesForLayer` 置 mAnimTime0（`:1065-1073,1083-1100`）。因此**命中 tick 的 Draw 已是 `anim_eat` frame0/cursor0/blend20 active**，即使同 tick 没有 BUTTER；下一 tick 才 19。
### 3.2 项目路径（HEAD f013108）
- `src\Level\LevelRuntime.Update.cs:61,626-628`：`UpdateBattle` 先（经 `Advance` :110）`Bridge.Tick`（其中 `Actor.Tick` `src\Presentation\Actors\Actor.cs:741-748` 先 simulation 再 Sync），然后 `UpdateProjectiles` 才 `combat.ApplyDamageToActor(...)`；直射非 butter 命中后**没有**任何 Sync。
- `src\Level\ActorSceneBridge.cs:1707-1722` `ApplyDamageToActor` 只 `ActorSimulation.ApplyDamage`+死亡日志，不调 `actor.SyncVisualFrame()`。新增 pending 只在 `src\Presentation\Actors\PlantZombieActors.cs:2201-2202` 的 `ApplyVisualStateCore` 里消费；`ActorInstance.cs:1069-1076` 仅置 `EatRestartPending=true`。所以实际无黄油路径只能等下一 tick 的 `Actor.Tick`。
- 官方 R120 pin 的 `src\Dev\R105W5M3Probe.cs:755-758` 在 `ApplyDamageToActor` 后**手动** `r120Node.SyncVisualFrame()` / `ApplyButterToActor`（黄油桥自己 `ActorSceneBridge.cs:1844-1852` Sync）才看到立即生效；这不代表无黄油真实命中路径。
### 3.3 双窗动态复现（800/1280 行号同为 `runs\w5r16v_{800d,1280d}\run.log:656-657`）
夹具 seed `2026121602`：真实 5-3，5-3 选卡6卡→Battle，真种 SUNFLOWER(2,3) on preset pot，真 spawn Z22 x330 row3，真 Step 到 steady（`anim_laddereat`, EatingActive, LadderCarrying, shield500），再30 tick。只调真实 `IActorCombatBridge.ApplyDamageToActor(handle,500,DamageKind.Normal)`（与直射命中同一桥，不调用手动 Sync；**无 BUTTER**）。
```text
:655 R16V PASS … hit=False shield=0/0 carry=False eating=True phase=Attacking eat=0 last=-1 pending=True tick=1096
:656 R16V FAIL R16NonButterDirect SOURCE ORACLE no-butter shield-break hit tick: live Body must already be anim_eat cursor0 blend20 active … | tick=1096 preClip=anim_laddereat preCursor=11.729994 preBlend=0/False afterBridgeClip=anim_laddereat afterBridgeCursor=11.729994 afterBridgeBlend=0/False auto=False pending=True
:657 R16V PASS R16NonButterDirect next host tick catches up … | nextTick=1097 clip=anim_eat cursor=0.345 blend=19/True pending=False eat=0.015 eating=True counter=0
```
**影响**：Z22 正常携梯吃 SUNFLOWER 被直射弹（PEASHOOTER/SNOW_PEA/REPEATER/THREEPEATER等 5-3 卡池有）把盾打空，是本轮5-3首通可达常态；此处不是 defer 的磁力。源当 tick 立即从旧 `anim_laddereat` cursor≈11.73 过渡到 `anim_eat` frame0/cursor0 并做20 tick blend；项目命中帧仍停在旧 `anim_laddereat`/旧 cursor，下一 tick 才以 `anim_eat cursor=.345/blend19` 补上，既晚1个100Hz tick又永久少了 blend20/首帧快照（不是只少1次递减：渲染时间线从未出现该新 clip 的T0）。R120 仅覆盖 `ApplyButterToActor` 有 Sync 的同tick场景，未覆盖实际无黄油破盾路径，故计新 FAIL。
### 3.4 供修复方向（未改产品）
在真实伤害桥使 `EatRestartPending` 于存活 Attacking 僵尸上置位后立即做一次呈现同步（例如 `ApplyDamageToActor` 检测 pending 后 `actor.SyncVisualFrame()`；同 tick guard 已等于 Host.Tick，不会因后续 butter Sync 再扣），或在 UpdateProjectiles 后统一对 pending 的存活僵尸 Sync。不要仅改官方探针回手动 Sync。补 pin：无 butter 的真实桥/真实弹命中后立即 `anim_eat cursor0 blend20 active`，k1=19…；并回归黄油场景维持本次 PASS。

## 4. 新 FAIL 2 — `W5-M3-R16-VIS-02`：`EatRestartPending` 跨离 Attacking 不清，下一餐首拍强制重启造成 blend20→19

### 4.1 根因/静态证据
- R120 新增 `ActorInstance.cs:230` flag；写入只在 `:1076`（shieldDepleted LADDER && EatingActive）；清 flag 只在 spawn reset `:665` 与 `ZombieActor.ConsumePendingEatRestart`（`PlantZombieActors.cs:2567`）；`WalkerComponent` 的 StopEating/无食物分支（`WalkerComponent.cs:354-400`）不改它，`ApplyVisualStateCore` 只在 `State.Phase==ActorPhase.Attacking` 才消费（`PlantZombieActors.cs:2201-2202`）。所以破盾后同 tick 目标格死亡→下一 tick simulation `Phase=Walking` 时，Sync 跳过 pending，flag 残留。
- 下一次进入 Attacking 的首个 Sync：`PlantZombieActors.cs:2201-2202` 残留 flag 先 `ConsumePendingEatRestart()`→`ActorSprite.SeekEatFrame(0, eatSpeed, null, forceRestart:true)`（`:2565-2572`）→ `ActorSprite.cs:1125-1127` `StartBlend(20)`、`switched=true` 设 cursor0且不 Step、`_lastEatNormalized=0`；**仍非 frozen**，同一次 Sync 继续走 `switch Attacking` `:2335-2366`，此时 simulation 已 `AdvanceEatReanim` 使 `State.EatAnimTime=.015`，普通 `SeekEatFrame(.015, …)` 见 clip 已是 `anim_eat`（switched=false）且 normalized 变了→`:1135-1136` `StepBodyBlendTickMarked()` 把这个刚建立的 blendCounter 从20扣成19。
- 正常（无残留 flag）同 tick 只有普通 `SeekEatFrame(.015)` 且 clip 从 walk 改变→`switched=true`→StartBlend20且不 Step，应保持20；本席同 seed 非携梯/无 pending 对照动态确认20。
### 4.2 双窗动态复现（800/1280 同行号 `runs\w5r16v_{800d,1280d}\run.log:868,872,1084,1088`；seed `2026121603` row3）
夹具：真实5-3，真种 SUNFLOWER(2,3)（P_02@200）于 preset FLOWER_POT(P_34@200)，真 spawn Z22 x330 row3；steady后同tick先真实桥 `ApplyDamageToActor(Z22,500,Normal)`，再对同格所有真植物（P_34 pot + P_02 sunflower）`ApplyDamageToActor(...,1_000_000,Normal)`（模拟目标格在下一 zombie simulation 前消失；两调用间不 Step，不同步）。下一真 Step→Z22 StopEating→Walking；再在 col1 row3 真种新 SUNFLOWER，真 Step 到下一次 Attacking。
- **对照（先破盾但显式 Sync 消费 pending，再清格；同 seed/场景/非携梯）**：`:868` tick1097 Walking/EatingActive false/pending false/clip anim_walk blend19；`:872` 727 Steps 后 tick1824 首次 Attacking：`clip=anim_eat blend=20/True cursor=0.345 eat=0.015 eating=False pending=False`。
- **残留场景（不显式 Sync）**：`:1084` tick1097 `phase=Walking eating=False pending=True clip=anim_walk blend=19/True`（已离 Attacking，flag 未清）；`:1088` tick1824 首次 Attacking：`clip=anim_eat blend=19/True cursor=0.345 eat=0.015 eating=False pending=False controlBlend=20 controlCursor=0.345 controlEat=0.015`。双窗业务值逐字相同；`R16StalePending` 的 NUANCE setup PASS、只有下一餐首拍 blend 断言 FAIL。
**影响/可达性**：在5-3首通范围（Z_01/Z_02/Z_22、SUNFLOWER/WALL_NUT等、PEASHOOTER/SNOW_PEA 等直射）内，Z22被直射打空盾时仍 Attacking/EatingActive；同 tick 目标格若被另一只僵尸啃完（或铲子/其他移除）在本 tick 边界前消失，下一 tick 离 Eating 时 flag 残留；下一餐首个 Attacking 画面 blend 20→19 提前1tick（正常应刚建立20快照）。需两个事件同tick且随后再吃下一口，频率低，但 G2 明列状态打断不得残留旧 clip/blend/cursor 类错误，属 R120 新 flag 的生命周期缺口。判定低但 blocking（FIDELITY_GATES §4 任一产品 FAIL 打回）。
**修复方向**：`EatRestartPending` 属于单次 presentation 重启动，离 Attacking/StopEating/Death/Burn 等取消吃相时同步清；或在 `ConsumePendingEatRestart` 消费后标记本次 Sync 已做 forced seek，使同 Sync 的后续普通 Seek 不再 Step/不要重复选 clip（更简单：在 `Walker` StopEating/Phase 退出处 `State.EatRestartPending=false`）。补 pin：破盾→同tick目标格消失→Walking pendingFalse→下一餐首拍 blend20（对照），并回归 R120 原场景。

## 5. 已做 / 未做 / 边界
- **已做**：读必读文档/R120 diff/源 oracle；fresh官方六跑、Core全量、双静态gate、diffcheck；独立 scratch 双窗 45/2（R120 两seed+同tick butter复验、新FAIL1、新FAIL2同seed对照）；fresh5-3 10 PNG哈希对账并看05两窗。
- **未做/不冒称 PASS**：未跑 validate-data/golden/selftest/capability（视觉席范围）；未自然打完20波/奖励/存档；未跑 CN/HD/全屏/1366第三窗；所有 Godot `--mute` 未听感。新FAIL动态均由真实5-3 LevelScene/真实Bridge/真实Body/真实Step构成：FAIL1为与更新单一致的单一真实 `ApplyDamageToActor` 调用、未手Sync；FAIL2由两条真实bridge调用于同一tick模拟「破盾且当前格消失」，未等另一只僵尸自然啃完，但状态等价、同seed对照已排除夹具差异。
- 磁力×Z22 Ladder、W5 finished replay 继续 deferred；未修未声称、未计 PASS/FAIL。4-1之前/W4旧全量未重扫。主仓仅新增本文件；并行 DATA 报告非本席。

## 6. 最终判定

**FAIL — W5-M3 第十六轮视觉 / 坐标 / 宽屏席（审定 HEAD `f013108`，首通范围）：新 FAIL=2（`W5-M3-R16-VIS-01` 中低 G2、`W5-M3-R16-VIS-02` 低 G2），双窗真实窗口+真 Body 证据确认。** R120 同tick黄油目标修独立复验 PASS；fresh官方六跑/Core1997/两gate全绿、5-3 UI无新外观问题；但 R120 pending restart 在真实无黄油破盾路径缺少当tick呈现同步，且 flag 跨离 Attacking 不清会污染下一餐首拍 blend。按 FIDELITY_GATES §4 打回修复并重走三席独立复审。
