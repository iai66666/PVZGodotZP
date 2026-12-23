# W4 第四轮独立验证报告 — 席位 3【完整性 / 数据 / 交互 / 预览】

> 代理：`w4-review4-data`（fresh、只读；未改 production/test、未 commit；本文件是本席唯一新增产物）。
> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`。
> 受审快照：`D:/all/项目/PVZGodotZP`，`HEAD=d69c54f0d6b8e1070adf3c04b3d66e5009def203`（`d69c54f`，round8 第三轮 review 修复后）。开始时 `git status --short` 为空；报告落盘时另有同轮机制/视觉两席的未跟踪报告，不是本席产物。
> 时间：2026-12-24 02:08–02:23 +08:00。
> 口径：`[S]` = 本地 `work/pvz_research/_src/PvZ-Portable/src`（GOTY 口径社区源码）；`[P]` = 本席本轮实跑/独立复算；本席没有重新反编译 1.0.0.1051 exe。

## 0. 结论（先给 lead）

**不通过（FAIL；本轮新发现 2 组问题）。** round8 针对第三轮数据席的三项修复（mSawYeti one-shot、RAKE stage0、普通关 RAKE）主链均已用 fresh 双窗/第二 seed 复核通过；但把 RAKE 通用化到普通关后暴露出一个原版排除条件未接，另一次全路由预览审计发现 1-10、3-10 的预览容量仍是旧默认 10（原版 18）。

1. **R4-D1（新 FAIL，[S]+[P 方法级]）普通关 RAKE 未排除 `IsBobsledTeamWithSled`**：`LevelRuntime.ScaryPotter.cs:929-941` 的 `FindRakeZombie` 只看 `IsZombie/IsAlive/row/EffectedByDamage(Ground)/水平 overlap`，没有源 `GridItem.cpp:600` 的 `!aZombie->IsBobsledTeamWithSled()` 条件；雪橇队长恰是 `Phase=Walking`、`BodyLeft=-50/Width=275`，会通过 `EffectedByDamage(Ground)`，真实 `FindRakeZombie` 反射 harness 已确认命中队长（`work/r4data-rake-harness.log`）。RAKE 现在会布到 3-6/3-7/3-9/3-10 等允许 Bobsled 的普通关，故这是可达的新 bug。
2. **R4-D2（新 FAIL，既存于 W1/W3 数据，本轮全 50 关审计才暴露）1-10、3-10 街道预览容量未设为 18**：源 `CutScene.cpp:555-569` 给 `IsMiniBossLevel()` 的 10/20/30 关 `aPreviewCapacity=18`（`LawnApp.cpp:2147-2153`）；数据默认 `LevelDefinition.cs:1091` 是 10。两关的 `intro.streetZombies` 块没有 `capacity`，双窗 fresh 日志都少出预览：1-10 应 15 实 8；3-10 应 16 实 10（源含每人一只强制 Ducky）。2-10 已经写 `capacity:18` 且实测 17，正好是同一规则的正对照。

其余全部通过/已复验：`mSawYeti` one-shot 在真实 `LevelScene` 的重开携带路径（R160 47/0 × 两种窗口 × 两个 seed）通过；4-5 stage0 RAKE（R146 54/0、R161 33/0 双窗）与普通关 RAKE 放置/拉行（R162 13/0 双窗、seed 424242 仍 13/0）通过；R151 Digger 60/0 双窗。fresh build/Core/validate/golden/机械门禁全绿；fresh 51 个探针进程全 exit0（40 个 W4 双窗 + 11 个回归/奖励/音频），fresh 80 个全路由预览截图进程全 exit0。

**不能放行**：R4-D1、R4-D2 都是产品差异（不是探针误报）；另有 §7 列出的 4-10 整关 E2E、`Won`/`FLASH_3` 等未证项不得写成 PASS。

## 1. 本轮方法（相对前三轮新增/独立）

1. **全 40 个可路由关的真实 `LevelScene` 预览双窗扫**：自写 `work/r4data-preview-run.ps1`，`--scene=res://src/Scenes/LevelScene.tscn --level=<id>`，每关独立隔离 APPDATA、独立 per-level 全解锁 profile（`AdventureFinished=false, Level=<该关 index>`），800x600 与 1280x720 `-Wide` 各跑 40 个，共 80 次真实窗口；每关取 `LEVEL street preview layout` + `actors=` 日志。这找到了旧轮只逐 W4 看不到的 R4-D2。
2. **重写源数据复算器**：`work/r4data-audit.mjs` 重新读 `Challenge.h` 的 50 项 `gZombieWaves` / 33 行 `gZombieAllowedLevels`、`Zombie.cpp` 的 33 条 `gZombieDefs`、`Board.cpp:600-797` 的预算规则；不读前轮脚本/结论。校验全 50 文件身份/路由/next/奖励引用，逐字段复算 10 个 W4 first-time budgets、chooser 前缀池、奖励 seed index，并从 fresh 800+1280 预览日志按 `CutScene.cpp:555-589` 复算 mix。结果在 `work/r4data-audit.log`（`work/r4data-audit.mjs` 可重复运行）。
3. **真实生产方法的反射 harness 查 RAKE×Bobsled**：`work/r4data-rake-harness`（仓外 console，引用 built `PVZGodotZP.dll` + Core + GodotSharp）按 `BobsledComponent.OnSpawn` 的真实字段造 leader/follower `ActorSnapshot`，反射调用当前 `LevelRuntime.FindRakeZombie`。没有改产品源代码。见 §2.1 和 `work/r4data-rake-harness.log`。
4. **新 tag、fresh build/全量机械门禁**：`dotnet build PVZGodotZP.csproj --nologo -v q`、Core 全量、capability `--check`、Coordinate/LevelId gates、隔离 `--validate-data`、1-1 selftest、save golden 全部本席实跑。随后 `work/r4data-w4-suite.ps1` 跑 20 个 W4/相关场景×双窗 + 11 个奖励/回归/音频探针；再用 `work/rv2data-runner.ps1 -Seed 424242` 跑 R160/R162 双窗与 R161 宽屏的新 seed 复核（内容确随 seed 改变，见 §3.4）。
5. **本轮新证据不靠旧日志**：R160/R146/R161/R162/R159/R151 与所有 W4 关卡均重新 `r4data_*` tag；旧三份报告的日志只作历史线索。

## 2. 本轮新发现（必须打回）

### R4-D1（FAIL，新，[S]+[P]）普通关 RAKE 会把 Bobsled 队长当成耙目标；源要求滑行中的整个雪橇队被跳过

**原版 [S]**：`work/.../Lawn/GridItem.cpp:592-611` 的 `GridItem::RakeFindZombie()`：

```cpp
if (!aZombie->IsDeadOrDying() && !aZombie->IsBobsledTeamWithSled() && aZombie->mRow - mGridY == 0 && aZombie->EffectedByDamage(1U))
    if (GetRectOverlap(aRakeRect, aZombie->GetZombieRect()) >= 0) return aZombie;
```

- `IsBobsledTeamWithSled()` 对整支雪橇队（队长也是 `GetBobsledPosition() != -1`）在滑雪橇期间为真，所以原版 `RakeFindZombie` 对整队一律跳过。
- 端口 `src/Actors/BobsledComponent.cs:47-84`：`OnSpawn` 对队长 `BobsledSlot=0`、`BobsledState=Sliding`、**`Phase=ActorPhase.Walking`**、`SetBodySpanOverride(-50,275)`（数据 `actorDefs` 的 `leaderBodyLeft=-50, leaderBodyWidth=275`）；只有 follower（`BobsledSlot>0`）才设 `Phase=SledRiding`。`src/Actors/CombatDamage.cs:90-91` 的 `EffectedByDamage` 只拒绝 `Phase==SledRiding`，队长因 `Walking` 通过。`ActorSnapshot`（`src/Level/ActorSceneContracts.cs:154-226`）没有 `IsBobsledTeamWithSled`/Bobsled 字段，`MakeActorSnapshot`（`ActorSceneBridge.cs:1522-1534`）也没有传该信息。
- 端口 `src/Level/LevelRuntime.ScaryPotter.cs:929-941`：
  ```csharp
  if (!z.IsZombie || !z.IsAlive || z.Row != rake.Row) continue;
  if (!z.EffectedByDamage(DamageRangeFlags.Ground)) continue;
  // GridItem::RakeFindZombie 600 also rejects IsBobsledTeamWithSled(); 4-5 has no
  // bobsled team, and ActorSnapshot.SledRiding already fails EffectedByDamage above.
  if (...) return z;
  ```
  注释的 `4-5 has no bobsled team` 在 round8 把 RAKE 通用到全部关卡后已失效；且队长不是 SledRiding，故注释第二个依据也不成立。

**独立 harness 复现 [P]**：`work/r4data-rake-harness/Program.cs` 用真实 `BobsledComponent.OnSpawn` 的队长字段构造 `ActorSnapshot(Handle=7, ActorId="Z_14", IsZombie=true, IsAlive=true, Row=2, X=GridToPixelX(7)+50, Phase=Walking, BodyLeft=-50, BodyWidth=275)`（`GridToPixelX(7)=600`），再反射调用未改动的 `LevelRuntime.FindRakeZombie(snapshots, rake{Column=7,Row=2})`。实际输出（`work/r4data-rake-harness.log`）：

```text
GridToPixelX(7)=600
leader Phase=Walking EffectedByDamage(Ground)=True Body=-50..225 FindRakeZombie=HIT handle=7
follower Phase=SledRiding EffectedByDamage(Ground)=False FindRakeZombie=null
HARNESS RESULT=BugConfirmedLeaderTargeted
```

- 即 follower 被既有 `EffectedByDamage` 过滤，但队长被误当成可达、横向 overlap 的耙目标。触发后 `ScaryPotterRakeRules.Tick` 会进入 `TRIGGERED`，33 tick 后 `ApplyDamageToActor(handle,1800,Normal)`，而原版不会触发、不会 swing/bonk、不会打 1800。
- **可达性**：`3-6/3-7/3-9/3-10` 的 `allowedZombies` 含 `ZOMBIE_BOBSLED_TEAM`（本轮数据审计逐值确认）。普通关 RAKE 在 intro 已放；第一波会从 ATTRACTING 变 WAITING，但若玩家在它走到耙前把该波僵尸清掉，耙可保持 WAITING 到后续波；随后雪橇队滑到该行即可命中。不是只能改私有状态才出现的死路。
- **证据边界**：本轮没有用实际 Zomboni 造冰+雪橇滑行的整段真窗动画复现；但命中的实际生产方法是经反射真实执行的，队长快照字段由真实 `BobsledComponent.OnSpawn` 代码直接给出。这已是确定性代码/方法级复现；按门禁“静态可达+方法实跑”判 FAIL。
- **修法方向（未由我改）**：在 `ActorSnapshot` 上补 `IsBobsledTeamWithSled`（由 `state.IsBobsledTeamWithSled` 填，或等价的纯数据字段），并在 `FindRakeZombie` 首轮过滤它与 `EffectedByDamage` 并列；补 Core/反射 harness，并在一个可达关（如 3-6，RAKE>0、保留耙到 Bobsled 出现）做真窗回归。只把 `Phase==Walking` 的队长过滤仍可用 `BobsledSlot/BobsledState` 判定，不能靠 `EffectedByDamage` 代替。

### R4-D2（FAIL，新发现；既有 W1/W3 数据，不由 round8 引入）1-10、3-10 街道预览容量沿用默认 10，原版应为 18

**原版 [S]** `CutScene.cpp:555-569`：

```cpp
int aPreviewCapacity = 10;
if (mApp->IsLittleTroubleLevel()) aPreviewCapacity = 15;
else if ((mApp->IsStormyNightLevel() && mApp->IsAdventureMode()) || mApp->IsMiniBossLevel()) aPreviewCapacity = 18;
```

`LawnApp.cpp:2147-2153`：`IsMiniBossLevel() = IsAdventureMode() && (mLevel==10 || 20 || 30)`。`1-10` 的数据是 adventure/空 minigame（`1-10.json:7,380-381`，mLevel10）；`3-10` 同样（`3-10.json:7,638-639`，mLevel30）。按 `CutScene.cpp:572-589`，非 2x2 类型每个 count `clamp(floor(count*capacity/total),1,count)`；`StageHasPool` 另强制 Ducky 1 只。

**端口 [S/P]**：`LevelDefinition.cs:1091` 的 `LevelStreetZombiesDefinition.Capacity` 缺省 10；`1-10.json:429-461` 与 `3-10.json:558-593` 的 `intro.streetZombies` 块都没有 `capacity`，因此拿默认 10。正对照：`2-10.json:87-96` 写了 18；`3-5.json:409-441` 写 15；`4-10.json:412-424` 写 18。

**fresh 双窗实测 [P]**（本轮 800x600 与 1280x720 独立新跑，logs 见 §8；两窗完全同值）：

| 关 | 候选 total | 原版 cap | 按源应出 | 本轮实出 | 结果 |
|---|---:|---:|---|---|---|
| 1-10 | 129 | 18 | 15 = Z_01×6, Z_02×5, Z_05×2, Z_03×2 | 8 = Z_01×3, Z_02×3, Z_05×1, Z_03×1 | **FAIL：少 7 只** |
| 3-10 | 199 | 18（含强制 Ducky×1） | 16 = Z_01×7, Z_02×3, Z_03×2, Z_12×1, Z_13×1, Z_15×1, Z_11×1 | 10 = Z_01×4, Z_02×1, Z_03×1, Z_12×1, Z_13×1, Z_15×1, Z_11×1 | **FAIL：少 6 只** |
| 2-10（同规则正对照） | 115 | 18 | 17 = Z_01×9, Z_02×4, Z_07×2, Z_08×1, Z_09×1 | 17 完全相同 | PASS |
| 3-5（LittleTrouble 正对照） | 160 | 15 | 14 | 14 完全相同 | PASS |
| 4-10（首轮正对照） | 122 | 18 | 18 | 18 完全相同 | PASS |

- 800 日志：`runs/r4data_prev_110_43/run.log:63-64` 为 1-10 的 `actors=8` / `candidateCounts=[0:49,2:41,3:18,4:21]`；`runs/r4data_prev_310_43/run.log:67-68` 为 3-10 的 `actors=10` / `candidateCounts=[0:84,2:36,4:29,11:22,12:17,14:11]`。1280 文件为 `runs/r4data_prevw_110_169/run.log`、`runs/r4data_prevw_310_169/run.log`，同样 count/mix；`work/r4data-audit.log` 的两条 `PREVIEW_43/PREVIEW_169 issues=2` 逐项记录。
- 独立 R140 回归探针的 fresh 3-10 log 也打印完全相同的 10 只（`runs/r4data_poolconv_43/run.log:67-68`），证明不是 generic preview runner 的 profile/参数假象，而是真实 3-10 路径也这样出。
- 其余 37 个产生街道预览的关（40 路由 − 2-5 Whack 无街道预览 − 这 2 关）全部与源容量/比例/mix 相符；W4 的 10 关全部相符（4-1/2/3/4/6/7/8/9 普通容量；4-5 10；4-10 18）。`2-10` 的 18 也相符，说明不是统一的规则误算，而是这两份数据漏写 `capacity:18`。
- **修法方向（未由我改）**：在 `1-10.json`、`3-10.json` 的 `intro.streetZombies` 各补 `"capacity": 18`（纯数据，不要写关卡 id 分支）；同时更新旧探针中按旧 cap10 写死的期望：`R129PoolPreviewProbe.cs:52` 的 3-10 mix 还是旧表（也缺 Ducky），需要按源重算为上面的 16 只；给 1-10 预览补一条容量断言。

## 3. round8 / 第三轮数据席修复复核

### 3.1 mSawYeti one-shot carry — PASS（已跑范围）

- 源顺序复核：[S] `Board.cpp:1222` 先 `PickZombieWaves()`（:728-733 的 `!mSawYeti`），`:1227` 后才 `false`；`LawnApp.cpp:1000-1008`、`NewOptionsDialog.cpp:374-381` 在重开前 `mSawYeti=mBoard->mKilledYeti`；Yeti `DropLoot` 设 `KilledYeti`，逃跑 `DieNoLoot` 不设。端口 `LevelScene.cs:5672-5700` 的 `QueueRestartCarryForNextBoard` 从真实 `RestartLevel` 调用；`_Ready` 只在 pending level 完全相同时消费一次，`RebuildActorsAndRuntime` 把 `sawYeti` 传给 `LevelRuntime`，构造后立即清实例位。
- 独立复算 [P]：`work/r4data-audit.mjs` 按 `Board.cpp` 公式重算 4-10 首轮 20 波（全部字段 0 diff）；重玩 30 波（flags 9/19/29、×3、w15 强制 Yeti spend17；sawYeti=true 时同一 30 波、w15 spend21、无 intro、w29 missing 六类 spend44）与端口 R160 断言/日志一致。
- **fresh R160 默认 seed 20261213**：800x600 与 1280x720 均 **47 pass / 0 fail，exit0**（`runs/r4data_r160yetireplay_43` / `_169`）。关键：首轮 `WaveCount20`、`preview18/18` 无 Z_20；重玩 `30 waves flags=9,19,29`、`w15 yeti=1 spend17`、`preview19/18`（Yeti×1+Ducky×1）；kill 后 `KilledYeti=true`→`QueueRestartCarryForNextBoard`→新真 `LevelScene` `SawYetiBeforePick=true, YetiReplaySuppressed=true, introduced=-1, w15spend=21, yetiWaves=[]`, preview `18/18` 无 Z20/无 actor；该 board KilledYeti=false 再 restart → `saw=False`、w15 Yeti 恢复、preview 19/18 Z20×1（`run.log` 的 R3-D1 PASS 行，见 §8）。
- **fresh 第二 seed 424242**：R160 双窗仍 **47/0**；实际 replay counts 变为 `[3,3,2,4,2,8,9,5,4,10,7,6,6,7,8,7,9,11,10,24,12,11,10,11,10,13,13,20,14,31]`（与默认不同），preview 仍 Capacity18/Count19、suppressed 18/18无Yeti。见 `runs/r4data_s2_r160_{43,169}/run.log`。
- 限制：R160 调用生产 `QueueRestartCarryForNextBoard` 后新建真 `LevelScene`，不点暂停/确认 UI、不实际 `ReloadCurrentScene`，也没有真实“从第0波打到第15波”。UI 点击与自然 30 波仍属未证（§7）。

### 3.2 RAKE 4-5 stage0 / 三阶段 / 宽屏像素 — PASS；新通用路径边界见 R4-D1

- R146（RAKE=3）双窗 **54/0**：`runs/r4data_r146vasebreaker_43` / `_169`。fresh 43 log：tick0 Intro/Stage0/15 pots 时已有 1 耙，`charges=2 used=1 col=5`（`LEVEL rake placed ... tick=0 phase=Intro`）；2702 `grid=(4,3) chargesLeft=1`、2801 `grid=(3,3) chargesLeft=0`；profile 3→2→1→0。stage 清理后 rakes=0，再 2702/2801 重建，符合 stage0 自然放置、后两阶段在 2702/2801 补。
- R161（RAKE=1，4-5）双窗 **33/0**，不再反射手调：800/1280 均在真实 `LevelScene` 构造后 before sim 断言 Intro/stage0/15 pots/rakes1/charges0/used1/Anim0；16:9 映射 region=`(567,528),(289,192)`，`changedPixels=1243 bbox=(658,643),(124,40)`；clean 帧 `f0→f1/20/32/33/40 = 1162/1242/1240/1242/1239`，确认 R3-V4 的宽屏探针坐标 bug 已修；tick32 false/counter168、tick33 HIT/counter167、tick200 DIE 的精确时序也仍过（`runs/r4data_r161rake_{43,169}/run.log`）。
- 第二 seed 424242 的 R161 1280 `33/0`，自然耙 `(5,0)`、trigger tick513，说明不是默认 seed/默认格子写死（`runs/r4data_s2_r161_169/run.log`）。

### 3.3 普通关 RAKE — PASS（常规路径）；Bobsled 边界 FAIL 见 R4-D1

- R162 双窗 **13/0**：800 与 1280 各一；`runs/r4data_r162ordinaryrake_{43,169}`。1-1（2 unlocks/无 chooser）真实构造即 `Intro/rakes=1/charges=0/used=1/col7,row2/reanim Rake anim_all 8f pos=(620,280) z=19`；profile RAKE1→0；与 RAKE=0 baseline 比仅多一次 `NextBelow(1)`（RNG state hash=oracle）；到 Battle tick10380 同耙仍在；首自然波 `wave=1 steps=1600` 后 `rakePhase=27 (WAITING)`，僵尸 `Z_01@row2`，charges/used 不再动。
- 4-1 chooser：全解锁时 `ChooserEnabled=true`，确认前0耙/charge1；`placedAtConfirm=False`，实际 `placedTimeline=7000`（4500+DaveShift2500），phase=LawnLay时放置，到 Battle12280 仅1耙、charges0/used1、col7 row∈{0,1,4,5}。第二 seed 424242 时 4-1 row 由0 变1，双窗一致且 13/0（`runs/r4data_s2_r162_{43,169}/run.log`）。
- 局限：R162 的 1-1 第一波验证了 ATTRACTING→WAITING/拉行，但未把普通关的完整 1800 伤害/200-tick死亡另做真窗；该状态机与 4-5 共用且 Core 已测。普通关 rake 半途 save/resume 无真窗。

### 3.4 同轮其它数据/角色回归 — PASS（fresh 双窗）

| 场景/探针 | 800×600 | 1280×720 | 说明 |
|---|---:|---:|---|
| R160World4YetiReplayProbe | **47/0** | **47/0** | + seed424242 47/0 ×2 |
| R159World4Level410Probe | 57/0 | 57/0 | 首轮 4-10 |
| R146VasebreakerProbe | 54/0 | 54/0 | stage0/2702/2801 |
| R161RakeProbe | 33/0 | 33/0 | 宽屏像素恢复；seed424242 169 33/0 |
| R162OrdinaryRakeProbe | 13/0 | 13/0 | seed424242 13/0 ×2 |
| R151SplitStarDiggerProbe | 60/0 | 60/0 | Digger shadow/clip/mirror/dying tunnel 等 round8 更新后口径 |
| R141FogProbe | 67/0 | 67/0 | |
| R142World4ActorsProbe | 37/0 | 37/0 | |
| R144CactusProbe | 41/0 | 41/0 | |
| R147BloverBalloonProbe | 87/0 | 87/0 | |
| R153PumpkinProbe | 51/0 | 51/0 | |
| R155PogoMagnetProbe | 29/0 | 29/0 | |
| 4-1/4-2/4-3/4-4/4-6/4-7/4-8/4-9 R143/145/148/149/152/154/157/158 | 各 14/0（4-9 13/0） | 各同值 | 8 关 ×2 |

R151 fresh 关键日志仍在：`r152` tunnel `(X+60,Y+100)` 同节点跟随40 tick（center 657.962→630.792）、RISING 后释放并 world rise `(69.5,508) z42`；Digger STUNNED/WALKING shadow +14/+97 与 `BodyLeft42/Width28`；第二只 LoseAxe→PAUSE、RISE_WITHOUT_AXE；TUNNELING 中 normal death 保留到 death end（本轮 R151 60/0 含这些）。这是数据/状态席读数，视觉像素结论仍以视觉席为准。

**其它恢复/奖励/音频回归（fresh 单窗，均 exit0）**：

| 探针 | 结果 | 覆盖/备注 |
|---|---:|---|
| R150TacoEndToEndProbe | 34/0 | 4-4 taco→4-5 真流程/存档 |
| R132KeyRewardProbe | 58/0 | 3-4 车钥匙→商店链 |
| R132LittleTroubleProbe | 65/0 | 3-5 特殊关 |
| R140PoolConveyorProbe | 12/0 | 旧 3-10 传送带（其日志同时复现 R4-D2 的 3-10 预览10） |
| R137StoreWideProbe `-Mode wide` | 61/0 | 宽商店 |
| R127ThreepeaterPreviewEdgeProbe | 189/0 | 三线/旧预览交互回归（43） |
| R156BowlingLayerProbe | 33/0 | 保龄球层 43 |
| BowlingOriginalR60Probe | 15/0 | 保龄球命中 43 |
| R115SeedPacketVisualProbe | 7/0 | 卡包 43 |
| R113LevelFeelProbe `-Mode dave` | 18/0 | 字幕 43 |
| R141AudioProbe | checks67/fails0 | 43；34.5s，仅 CueLog/状态非真听 |

### 3.5 机械门禁（全部本席 fresh 实跑）

| 门禁 | 实测 | 日志 |
|---|---|---|
| `dotnet build PVZGodotZP.csproj --nologo -v q` | exit0；0 warning / 0 error | `work/r4data-build.log` |
| `dotnet test tests/PVZGodotZP.Core.Tests/... --nologo -v q` | exit0；**1836 passed / 0 failed / 0 skipped** | `work/r4data-core-full.log` |
| `dotnet run --project tools/capabilities/CapabilityReport.csproj -- --check` | exit0；current | `work/r4data-capability.log` |
| `tools/fidelity/CoordinateGate.ps1` | exit0；PASS 187 files | `work/r4data-coordinate.log` |
| `tools/fidelity/LevelIdGate.ps1` | exit0；PASS 168 files | `work/r4data-levelid.log` |
| Godot `--headless -- --validate-data`（隔离 APPDATA/PVZ_STARTUP_ASSET_ROOT） | exit0；`levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `work/r4data-validate-data.log` |
| `LevelScene.tscn --level=1-1 --selftest --mute`（隔离） | exit0；**239/0** | `work/r4data-selftest.log` |
| `tools/save_golden/run-save-golden.ps1 -GodotBin <exe>` | exit0；**GOLDEN SAVE SUMMARY pass=30 fail=0** | `work/r4data-save-golden2.log` |

（首次后台调用 golden 未传 `GODOT_BIN`，脚本按设计报缺参；显式 `-GodotBin` 重跑为 30/0，不是产品失败。）

## 4. 全 50 关 / 数据 / 奖励 / 选择审计

`work/r4data-audit.log` 的独立结果（从 Original C++ 表/公式重算，不是复述 W4 文档）：

- **50 个 JSON 全部可解析**；`index/id/area/sub` 全对（0 issue）；`nextLevel` 全部指向存在文件（0 dangling）；reward 里出现的所有 seed 均在 `plants.json` 49 项中（0 unresolved）。
- schema/cap：**v2×9、v3×41**；`capabilities.levelScene` true×40 / false×1 / 缺省×9；由数据/路由口径可路由 **40**（1-1..4-10），待迁移 **10**（5-1..5-10）；5-10 是 v3/false、其余5-x是 v2。没有把 5-x 当可玩通过。
- **W4 allowedZombies** 对 `gZombieAllowedLevels` 1..40 区间重算：4-1..4-10 **0 diff**。全50原表比较仍有 7 条既有差异（2-5 的 Whack 专用表缺 POLE/NEWSPAPER、2-8..2-10 的 BACKUP_DANCER 属 Dancer 生成非 allowed、5-8..5-10 未迁移 IMP）——都不是本轮 W4 新增，本席没有当作全 50 allowed 验证通过。
- **W4 10 关 first-time 预算** 用 `Board.cpp:600-797` 重算（base、flag 的 2.5 截断、plain normals/FLAG 扣点、×1/×3、intro 类型按 startingLevel+DIGGER/BALLOON 第7波或末波、final missing 按 enum+allowed 跳过 YETI、spend=remaining/clamp0）：全部 10 关逐字段 **0 diff**。首轮 4-10 counts `[3,3,3,6,6,6,9,9,9,15,12,12,15,15,15,18,18,18,21,8]`，无 Yeti（intro 无效）；4-3 w6=Balloon、4-6 w6=Digger、4-8 half=Pogo 等均在。
- **重玩预算独立复算**：4-10 30 波 flags[9,19,29]、w15 Yeti/spend17、w29 missing 6/spend44；sawYeti=true 同30波但 w15 spend21 无intro；4-5 replay 30波 w29 missing [CONE]/spend19；均与 R160/R146 日志的 30 波/预算断言一致。
- **W4 chooser 池**：按 `LawnApp.cpp:2242-2272 GetAwardSeedForLevel/GetSeedsAvailable` 前缀复算，4-1..4-4、4-6..4-9 的 `seedBank.chooser.pool` 长度 25/26/27/28/29/30/31/32 逐项相等（0 diff，均 required6、不含当关新奖励）；4-5 `locked CHERRY_BOMB`、4-10 `conveyor cap10` 不选卡。
- **W4 奖励链**（对应源 `GetAwardSeedForLevel`/特殊表）：4-1 PLANTERN(25)→4-2 CACTUS(26)→4-3 BLOVER(27)→4-4 taco(特殊源 mLevel34)→4-5 SPLIT_PEA(28)→4-6 STARFRUIT(29)→4-7 PUMPKIN(30)→4-8 MAGNET_SHROOM(31)→4-9 note4(源 mLevel39)→4-10 CABBAGE_PULT(32)→next 5-1。数据全对；4-4→4-5 真 E2E 由 R150 34/0 复验，4-5 自己到 SPLIT_PEA/Won 由 R146 54/0 路径覆盖。4-10 奖励运行链未 E2E（§7）。

## 5. 全 40 可路由关街道预览审计

- 方法：fresh 独立 `LevelScene` 跑 800×600 与 1280×720-Wide 各 40 次（80 进程），读取每关 `actors=` / `layout`（slots、candidateCounts、count、type list）；按 `CutScene.cpp:510-589` 独立从 candidateCounts 重算（去掉 FLAG；Bobsled 对 preview 的排除沿用运行时日志的实际候选表；`StageHasPool` 强制 Ducky；capacity：3-5=15、1-10/2-10/3-10/4-10=18、其余=10）。
- **结果**：40 个路由关中 2-5（Whack）无街道预览 log（豁免）；其他 39 关：**37 关公式/实际 mix 双窗全等，2 关 FAIL（1-10、3-10，共 R4-D2）**。W4 10 关全对，4-10 首轮 18/18 无 Z20、with Ducky one、candidate122；4-5 9/10 无 Ducky（night/无池）；3-5 14/15 正确；2-10 17/18 正确（同规则正对照）。两窗每关 mix 与 count 一致，且各运行 exit0。
- 逐关实际 mix（首轮、默认 seed 20261213，800 与1280同）可核对 `work/r4data-preview-audit.log` / `work/r4data-audit.log`；W4 数据与上轮一致：4-1 10/10, 4-2 11/10, 4-3 10/10, 4-4 10/10, 4-5 9/10, 4-6 10/10, 4-7 11/10, 4-8 10/10, 4-9 11/10, 4-10 18/18。这里 `count/capacity` 可>1 是源 per-type clamp 没全局上限，之前已确认不是 bug。
- 该审计使用的是全解锁 profile、`AdventureFinished=false, Level=<id>`；它验证的是首轮 roster/ratio/capacity，不替代 4-10 重玩 R160（§3.1）或交互预览。

## 6. 交互与覆盖结论

- 通过（本席 fresh）：R160 Yeti 走/跑/吃/受伤钻石/死亡/DieNoLoot/KilledYeti 的回归；R146 4-5 三阶段、hammer/usable/Jack/RAKE/奖励；R161 RAKE 精确 0.8s/200/1800 与像素；R162 RAKE 普通关 1-1/chooser 4-1 与拉行；R151 SplitPea/Starfruit/Digger（包含 round7/8 hitbox、shadow、clip、mirror）60/0 双窗；R147 Blover/Balloon、R144 Cactus、R155 Pogo/Magnet、R153 Pumpkin 各双窗；R159 4-10 首轮时序/天气/ conveyors；R141 Fog；奖励 R150/R132KeyReward；旧 R127/R156/R140/R115 等。
- 本轮**没有**重跑全旧 W1–W3 探针（R122 全套、R139Health、R129PoolPreview、R116 系列、R118 等）。R129 的 3-10 旧 `ExpectedPoolMix` 就仍写成旧 cap10/无 Ducky 的表（`src/Dev/R129PoolPreviewProbe.cs:41-53`），修 R4-D2 时必须一起按源更新，不能拿它当前的旧期望当通过。
- W4 的新角色×旧/新全植物矩阵、Yeti ApplyBurn/MowDown、催眠/冰/土豆雷/Chomper 等未实测（下一节）。4-10 `coinDropEnabled=true` 的财币路径也未本轮重测。

## 7. 仍未证 / 不能算 PASS 的项

1. **4-10 完整自然 E2E**：未从第0波自然打到20波或重玩30波→最后 seed packet 掉落/拾取→CABBAGE_PULT Award→存档 Level41→5-1。R159 只到约 BT400 的专项；R160 只手动 `SpawnWave(15)` 验证 Yeti。4-10 award 运行链、4-9 note4→4-10 全文链也未被本席 E2E 重跑。
2. **Won / house-entry 的完整 11000ms `ZOMBIES_WON→FLASH_3`、Award 后天气/雨、`BattleTick` 转场 tick 的 UpdateGame/conveyor 晚 1 tick（F-08 残余）、time-stop 冻雨、paused-for-gamepause 存档恢复**：未新测；R159 的 57/0 不覆盖它们。
3. **midlevel 续局**：stormy/rain counter、传送带剩余、pause Foley 状态、`KilledYeti`/`mSawYeti` 的 save/resume（源 Board::SaveGame 有 KILLED_YETI；`LevelMidlevelSnapshot` 无该字段，端口靠从头重放模拟，未做真窗验证会否重建正确）均未本席证明。
4. **4-10 重玩真实可达路径**：当前 40 路由里没有 `completion.finishesAdventure=true`（5-10 未路由），`AdventureFinished=true` 的 R160 证据是 fixture profile；正常 1-1..4-10 不能自然把该布尔置真。F-07 重玩方向不等于用户现在能自然打到。
5. **Yeti 交互边界**：ApplyBurn 300-tick 分支、MowDown puff、催眠/冰/薯雷/Chomper/PotatoMine 等 4-10 传送带不可得来源未实测；`Zombologist` 仅内存 flag、无成就存档/UI。
6. **RAKE 边界**：被吃/被铲、多 charge 同屏（实际跨阶段）、普通关 save/resume 真窗、普通关完整 hit/death 真窗未归本席完成；**R4-D1 的 Bobsled 完整真窗（冰道）也未做**，但方法级命中已确定。
7. **范围/环境限制**：只 en、HD off、非全屏、800×600 与 1280×720；未做 CN/HD/1920×1080/全屏；`--mute`（音频只是 CueLog/状态，不是听感）；没有新版 1.0.0.1051 exe 反编译；全旧 W1–W3 回归未全套。
8. **未路由 5-x**：10 关仍是 legacy/未迁移，不能报告为可玩/预览通过；5-8..5-10 的 IMP 既有数据差异仍留档。

### 文档 / 断言残留（非新功能 FAIL，供修复时同步）

- `docs/W4_LEVEL410_R141.md:133,136` 的 §7.3 仍写“F-07 仍未修 / alpha0=alpha2”，被同文 §8/§9 和第三轮报告 R3-05 已指出但 HEAD 仍保留；后续不要引这两行作现状。
- `docs/W4_YETI_REPLAY_R160.md` 的 §8 新段已把 mSawYeti 顺序写对；本轮对 `mSawYeti` 的 PASS 只到 R160 的 production-queue + 重建 LevelScene 路径，不等于点击/自然30波 E2E。
- R161/R146/R162 都是探针，探针通过不代表全局数据/规则无盲点：R4-D1 是 R162 未覆盖的 Bobsled 条件，R4-D2 是 R161/R146 不涉及旧 W1/W3 `1-10/3-10`；r141 之前各轮未跑此全 40 预览扫。

## 8. 证据索引（均为本轮新 tag/日志，路径相对 `D:/all/项目/DSH工作区`）

- 机械：`work/r4data-{build,core-full,capability,coordinate,levelid,validate-data,selftest,save-golden2}.log`。
- 数据/预览复算：`work/r4data-audit.mjs` + `work/r4data-audit.log`；`work/r4data-preview-audit.log`、`work/r4data-preview-audit-wide.log`；`work/r4data-preview-run.ps1`、`work/r4data-preview-run-{43,169}.log`、`work/r4data-prev-summary-{43,169}.txt`。
- 全预览 logs：`runs/r4data_prev_<a><s>_43/run.log`、`runs/r4data_prevw_<a><s>_169/run.log`（每目录 PNG 为 `--screenshot` 真窗帧）；R4-D2 关键：`r4data_prev_110_43`、`r4data_prevw_110_169`、`r4data_prev_310_43`、`r4data_prevw_310_169`；正对照 `r4data_prev_210_43` / `r4data_prev_410_43`。
- 51-probe 套件：`work/r4data-w4-suite.ps1`、`work/r4data-suite-summary.txt`、`work/r4data-w4-suite-console.log`；tags `runs/r4data_*`。
- 第二 seed：`work/rv2data-runner.ps1 -Seed 424242`、`work/r4data-s2-output.log`、`runs/r4data_s2_r160_{43,169}/run.log`、`runs/r4data_s2_r162_{43,169}/run.log`、`runs/r4data_s2_r161_169/run.log`。
- R4-D1 harness：`work/r4data-rake-harness/{Program.cs,r4data-rake-harness.csproj}`、`work/r4data-rake-harness.log`；源代码证据 `src/Level/LevelRuntime.ScaryPotter.cs:929-941`、`src/Actors/BobsledComponent.cs:47-84`、`src/Actors/CombatDamage.cs:90-91`、`src/Level/ActorSceneContracts.cs:154-226`、`src/Level/ActorSceneBridge.cs:1522-1534`；原版 `Lawn/GridItem.cpp:592-611`（600 行）、`Lawn/Board.cpp:1564-1614,2574-2583`。
- R4-D2 证据：`src/Data/Levels/1-10.json:429-461`、`src/Data/Levels/3-10.json:558-593`（无 capacity）；正对照 `2-10.json:87-96`、`3-5.json:409-441`、`4-10.json:412-424`；`src/Data/LevelDefinition.cs:1088-1091` 默认10；原版 `Lawn/CutScene.cpp:496-592`（esp.555-589）、`LawnApp.cpp:2147-2153`；fresh 日志 `runs/r4data_prev_110_43/run.log:63-64`、`runs/r4data_prev_310_43/run.log:67-68`、`runs/r4data_prev_210_43/run.log:74-75`、`runs/r4data_poolconv_43/run.log:67-68`。
- 关键通过日志：`runs/r4data_r160yetireplay_43/run.log`（R3-D1 PASS、首轮/重玩 preview、47/0）、`runs/r4data_r146vasebreaker_43/run.log`（tick0 stage0 place）、`runs/r4data_r161rake_169/run.log`（REGION/像素/33）、`runs/r4data_r162ordinaryrake_43/run.log`（natural 1-1/4-1）、`runs/r4data_r151splitstardigger_43/run.log`（r153/follow/death）。
- 原版源码根：`work/pvz_research/_src/PvZ-Portable/src/`。