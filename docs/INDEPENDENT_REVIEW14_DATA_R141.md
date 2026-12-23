# W4 独立验证 #14 — 完整性 / 数据 / 交互 / 预览派（R141）

> 代理：w4-review14-data（fresh 第十四轮、只读）。未改 production/test、未 commit；主仓唯一新增为本报告 `docs/INDEPENDENT_REVIEW14_DATA_R141.md`。开工前 `git status --porcelain` 为空。
> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`。受审快照 `D:\all\项目\PVZGodotZP`，HEAD=`0b0d1f40393a466896c02fa2baa30146bcfe7b23`（0b0d1f4，Round28：Ladder null-walk Rand2、Snorkel mower、Dancer/Backup z 槽）。时间 2026-12-24 07:19 起 +08:00。
> 环境：语言 en、非全屏、HD off、默认 seed=20261213；800×600 与 1280×720 `-Wide`（visible 1066×600）双窗；runner/独立 probe 都传 `--mute`（音频只按 CueLog/状态，不是人耳）。未运行 EN 1.0.0.1051 exe、未新做 [O]。
> 口径：`[S]`=`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`；`[P]`=本席本轮 fresh 真窗实跑/独立复算；`[W]`=只在 work-only 副本 `work/r14data/repo` 新增的独立探针；`[D]`=独立解析本仓数据。证据根 `D:/all/项目/DSH工作区`（下列 `work/…`、`runs/…` 相对此根；仓内路径相对 `D:/all/项目/PVZGodotZP`）。
> 已读：FIDELITY_GATES 全文；USER_BUG_LEDGER 的 §0–§1、§6 V0–V9 全文（其它分类按主题抽读）；前 13 轮 DATA 报告（重点 RL13 全文）；RL13 MECHANISM/VISUAL 的结论及 R13-M01/M02/V01 相关段；W4_REVIEW13_RNG_SNORKEL_DANCERZ_R174.md、W4_REVIEW12_MOWER_CUE_ZORDER_R173.md、W4_GOLDEN_RECORD_R141.md 全文；W4_LEVEL410_R141.md 的结论/残余/§7.3/§8–§10；本轮 `git show HEAD` 的 production/probe/test diff。

## 0. 结论（先给 lead）

**本轮 fresh 基线全绿、Round28 指定的 R13-D01 / R13-M01 与 R13-V01/M02 主方向（Dancer head 高于普通 body/head/植物且低于自身 body）均 PASS；但 Round28 的 Dancer/Backup z 槽改动本身引入 2 个新的源码不等价（本席独立真窗 probe 双窗 21 pass / 5 fail，5 条 FAIL 全部由这 2 条根因产生）。本席 DATA 结论：FAIL，不能把 Round28 签为通过。**

- **R14-D01（新，可复现、双窗同值）Round28 把 Dancer/Backup 本体放到 row*10+4、Dancer 头放到 row*10+3，现已高于同排抛射物层（row*10+2）、小推车（row*10+2）和 grave-rise/raised-squash 粒子带（row*10+3）。源版顺序相反：PROJECTILE 305000、LAWN_MOWER 306000、PARTICLE 307000 全部高于 Dancer body 303008 / DropHead 303007。** 会看到豌豆/小推车/粒子被 Dancer/Backup 本体（及 Dancer 头）盖住。实测 effectiveZ：proj row2=27、mower2=27、graveRise2=28 vs Dancer body 29 / head 28（普通 Z_01 body 26 < proj27 对照正确）。被 2-8/2-9/2-10（allowedZombies 含 DANCING_ZOMBIE）与 4-5（罐中 DANCER）热路径触发，不是 5-x 潜伏项。详见 §4。
- **R14-D02（新）Round28 把 `BackupDancer` 也归入 `IsHighOffsetZombie`（body slot4、head=actor+1=5 层数值 25）；但源版真实召唤路径 `SummonBackupDancer`（Zombie.cpp:2826）会先 `SetRow`（8183-8188）把 `mRenderOrder` 重置为 offset **4** = 303004（普通僵尸槽），DropHead = 303005。** 本席从真实 Dancer 召唤路径（353 tick 后召出 handle 20）实测 summoned Backup body=24、head=25、leader（Dancer）body=24：源应 body21/head22，且源 Backup head 303005 **低于** Dancer body 303008，端口反而 Backup head 25 **高于** Dancer body 24，相对顺序反转。详见 §5。
- **R13-D01 Ladder null-walk RNG — 关闭 PASS。** 独立 `Mt19937.Clone()` 双 draw oracle：mower 后 hash `17668866880123566759` == 2-draw oracle（`NextFloatRange(0.37-0.23)` → `NextBelow(2)`）且 ≠ 1-draw `17668867979635194970`；speed 0.26719 == 0.23+首 draw；eating 分支 hash 不变；T+50 在 / T+51 removed。
- **R13-M01 Snorkel mower — 关闭 PASS。** 真窗 READY mower 命中 Z_12 Snorkel Walking：T = MowerSquashStarted / Dying / hp0 / 未移除 / !ImmediateBodyRemoval / kills+1 / mower Running / 无 head-arm；T+50 ticks50 仍在；T+51 removed ticks51、头 `reanim/Zombie_snorkle_head.png` + 臂 `particles/ZombieArm.png`、`zombie_died`×2、cue 全程 `[mower,mower_splat,zombie_died,zombie_died]`；普通致死对照仍立即 DieNoLoot。
- **R13-V01 / M02 — 主方向 PASS**（Dancer head 23 > 普通 body21 / 普通 head22 / 旧植物20 / 后种植物20；< Dancer body24；Backup head 25 == actor24+1；普通 head 22 未被波及）。**但同一改动的 slot 选择产生 R14-D01；Backup 归类产生 R14-D02。**
- **数据 / 预览 / golden 均未变且 fresh 全绿。** `git show --stat HEAD` 无数据 JSON / golden fixture 改动；fresh `--validate-data`：levels=50 … crossIssues=0；fresh golden **30 pass / 0 fail**（2-5 KNOWN-REJECT 仍 rejected）；fresh 全 50 关 audit 与 RL13 逐字相同（ALLOWED_DIFFS 7 旧账不变，W4 160 波 0 diff，chooser 0，streetCapacity 0）；fresh 全 40 关 × 双窗预览 **80 进程 exit0 / 80 PNG / 39 街景 / 双窗 0 line diff**。

### 本轮换的新方法（相对 RL13）

- 不复用官方 R164 / Core 的断言：在 `git archive HEAD` 的 work-only 真窗副本 `work/r14data/repo` 写全新 `R14DataInteractProbe`（29 个检查，双窗），**量父子链 ZIndex 之和（effective z）**，把 `ProjectileLayerRow_2` / `Mower2` / `GraveRiseParticles_2` 与 Dancer/Backup 的 slot 直接对源版 layer 数序比较——官方 R164 Scene G/I 只断言「Dancer head = 自身 body−1、高于普通/植物」，永不比较抛射物/小推车，所以测不到 D01。
- **走真实 Dancer 召唤路径**（spawn Z_09 后让 DancerComponent 自然演进 353 tick 召出 Z_10），读 summoned Backup 的 Z 并接着致死看头，而不是 `Bridge.Spawn(Z_10)` 假夹具——这直接命中 D02；并复核 `allowedZombies` 确认已路由关里 Z_10 只能来自召唤。
- Ladder 仍用独立 clone-oracle（不是端口 StartWalkAnim 自比），并加 Z_01 正常 walker 的 StartWalkAnim 2-draw/anim 对照（防止「无条件多抽」伤普通行）。
- 80 全量预览 fresh 新 tag（`r14data_prev_*`）重跑 + fresh audit；audit 输出与 RL13 逐字比较（0 diff）。

## 1. fresh 门禁（HEAD 0b0d1f4，全部本席实跑）

| 项 | 实测 | 证据（相对 D:/all/项目/DSH工作区） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.csproj --nologo -v q` | exit0；**108 warnings / 0 errors** | `work/r14data/build.log`、`build-exit.txt` |
| Core 全量（--no-build） | exit0；**1878 passed / 0 failed / 0 skipped** | `work/r14data/core.log`、`core-exit.txt` |
| 隔离 `--headless -- --validate-data` | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `work/r14data/validate-data.log`、`validate-exit.txt` |
| 隔离 1-1 selftest（--mute） | exit0；**passes=239 failures=0** | `work/r14data/selftest.log`、`selftest-exit.txt` |
| headless golden `--golden-saves` | exit0；**GOLDEN SAVE SUMMARY pass=30 fail=0**；`2-5-whack-loot-r55 rejected=true` 仍 KNOWN-REJECT | `work/r14data/save-golden.log`、`golden-exit.txt` |
| `CapabilityReport -- --check` | exit0；capability report is current | `work/r14data/capability.log` |
| CoordinateGate / LevelIdGate | exit0；**PASS 189 files** / **PASS 170 files** | `work/r14data/coordinate-gate.log`、`levelid-gate.log` |
| 官方 R164 800×600 `r14data_burn43` | **79 PASS / 0 FAIL**，exit0，13.5 s | `runs/r14data_burn43/run.log`、`work/r14data/burn43.out` |
| 官方 R164 1280×720 -Wide `r14data_burn169` | **79 PASS / 0 FAIL**，exit0，13.5 s | `runs/r14data_burn169/run.log`、`work/r14data/burn169.out` |
| 独立 `R14DataInteractProbe` 800×600 `r14data_probe43b` | **21 PASS / 5 FAIL**，exit1（5 FAIL = A6/A7/A8/A10/A11 = D01+D02） | `runs/r14data_probe43b/run.log`、`work/r14data/probe43b.out` |
| 独立 `R14DataInteractProbe` 1280×720 -Wide `r14data_probe169w` | **21 PASS / 5 FAIL**，exit1；29 条 R14DATA 行归一后 0 diff | `runs/r14data_probe169w/run.log`、`work/r14data/probe169w.out` |

注：`r14data_probe43`（第一版）有 1 条探针自身语义错误（B7 用 Z_01 mower ApplyDamage 后比 2-draw oracle；普通 Z_01 还有 loot 的 RNG 消耗，非产品问题），已改为对 Z_01 直接 `StartWalkAnim` 的 2-draw/anim 对照并重编重跑为 43b/169w；第一版日志保留在 `runs/r14data_probe43`。`probe-build.log`：0 errors。

## 2. Round28 三项收口复核（[P] 双窗同值）

### 2.1 R13-D01 Ladder null-walk Rand2 — PASS（关闭）

fresh 1-1 row2 新 Z_22（shield 500/type3/alive/walk null），AI off，直接用 `ActorSimulation.ApplyDamage(lz,1800,DamageKind.Mower,host)`，mower 前 `host.Rng.Clone()` 独立重放：

```
B1 PASS … sq=True phase=Dying shield=0/0 tail=[] frame=0 rate=0 anim=sentinel_walk speed=0.26719
B2 PASS after=17668866880123566759 twoDraw=17668866880123566759 oneDraw=17668867979635194970 matchTwo=True matchOne=False
B3 PASS speed=0.26719 expected=0.26719 anim=sentinel_walk
B4 PASS removed=False ticks=50 ; B5 PASS removed=True ticks=51
B6 PASS eating: hashSame=True frame=77 rate=123 ; B7 PASS Z_01 StartWalkAnim: after==twoDraw!=oneDraw anim=anim_walk2 roll=0 speed=0.33997
```

与 R13-D01 的旧 1-draw 值对比：after 现在等于 2-draw oracle，speed 为 0.23+首 draw；`walk==null` 时 sentinel 动画保留（不再被 `walk.Animation` 赋值）而 Rand(2) 照抽。Z_01 对照证明非 null-walk 行未多抽/未改 anim 选择。**D01 关闭。**

### 2.2 R13-M01 Snorkel mower — PASS（关闭）

fresh 1-1 row2 新 Z_12（Walking、ds!=null、mowerSquash!=null、mower Idle）放 x=-17 与 READY mower overlap，`rt.Step()`：

```
C1 PASS sq=True phase=Dying hp=0 removed=False immediate=False kills=1/0 mower=Running head=False arm=False tail=[mower,mower_splat]
C2 PASS T+50 removed=False ticks=50 head=False arm=False
C3 PASS T+51 removed=True ticks=51 diedCues=2 imgs=[reanim/Zombie_snorkle_head.png,particles/ZombieArm.png] tail=[mower,mower_splat,zombie_died,zombie_died]
C4 PASS ordinary lethal Z12: died=True phase=Dead removed=True immediate=True sq=False
C5 PASS CombatEligibility.IsMowDownPuff(EnteringPool)=true
```

C5 的边界复核：源 8590 `PHASE_SNORKEL_INTO_POOL` 走 puff 表；端口 `IsMowDownPuff` 用 `phase is EnteringPool`（SnorkelComponent 进入 IntoPool 时 `Phase=EnteringPool`、`InPool=false`）返回 true，所以真实 mower 在 `MowZombie` 的 puff 分支就分流（不经 ApplyDamage），Round28 的 `!mowerKill` gate 不改变 IntoPool。Core 新 fact 直接对 IntoPool 调 `ApplyDamage(...,Mower)` 期望 51-tick squash 的那条只走不可达路径（不是产品 FAIL，但不要把它当 IntoPool 的行为证据）。普通致死 Snorkel 仍立即 DieNoLoot（C4）。

### 2.3 R13-V01 / M02 — 主方向 PASS，但有新回归（§4/§5）

fresh 1-1 row2：spawn Z_09（520）、Z_10（490）、Z_01（450）、P_01（300）：

```
A1 PASS dancer=24 backup=24 ordinary=21 plant=20 ; A2 PASS dancerEff=29 ordinaryEff=26
A3 PASS Dancer normal DropHead headZ=23 … ordinaryBody=21 ordinaryHeadZ=22 oldPlant=20
A4 PASS later-planted P_01 z=20 < headZ=23 (R13-M02 tie closed)
A5 PASS Dancer head 23 < body 24 ; Backup head 25 == 24+1 ; ordinary head 22 == 21+1
```

官方 R164 fresh 也原文：`R13-V01/M02 normal death Dancer head is above ordinary body/head and both old & later new same-row plants, while below its own high-offset body detail=ordinaryBodyZ=21 ordinaryHeadZ=22 dancerBodyZ=24 dancerHeadZ=23 oldPlantZ=20 newPlantZ=20`。即 RL13 的 V01/M02 两个具体断言已闭合；**但官方断言只比 Dancer 自己与普通 zombie/plant，没有与抛射物/小推车/粒子比，所以测不到下述新 FAIL。**

## 3. 新 FAIL 总览

| 编号 | 严重度 | 根因（Round28 改动） | 触发 | 状态 |
| --- | --- | --- | --- | --- |
| R14-D01 | 中（可见层序；断玩法算/碰撞无关） | `HighOffsetZombieSlot=4` + Dancer head `−1` → body/head 高于 projectile/mower/particle 槽 | 2-8/2-9/2-10 的 Dancer 行、4-5 罐中 Dancer（已路由热路径） | **FAIL 新** |
| R14-D02 | 中（相对层序反转；影响 Dancer 群像） | `IsHighOffsetZombie` 把 BackupDancer 也算 slot4，忽略 `SummonBackupDancer→SetRow` 的 offset4 | 每次 Dancer 召唤 Z_10（353 tick 实测） | **FAIL 新** |

## 4. R14-D01 — Dancer/Backup 高偏移槽现在高于抛射物 / 小推车 / 粒子带（FAIL，新）

### 4.1 源版真序 [S]

- `ConstEnums.h:983-988`：PLANT=302000、ZOMBIE=303000、PROJECTILE=305000、LAWN_MOWER=306000、PARTICLE=307000（`MakeRenderOrder(layer,row,offset)=row*10000+layer+offset`，Board.cpp:477-483）。
- Dancer 本体：`Zombie.cpp:651-667` `aRenderOffset=8` → `Zombie.cpp:898` `mRenderOrder = MakeRenderOrder(ZOMBIE, mRow, 8)` = **303008**。Dancer DropHead：`Zombie.cpp:3558-3561` `aRenderOrder = mRenderOrder - 1` = **303007**。
- 抛射物：`Projectile.cpp:964` `mRenderOrder = MakeRenderOrder(RENDER_LAYER_PROJECTILE, mRow, 0)` = **305000**（严格 > 303008/303007）。
- 小推车：`LawnMower.cpp:38` `mRenderOrder = MakeRenderOrder(RENDER_LAYER_LAWN_MOWER, theRow, 0)` = **306000**（> 303008）。
- 粒子：RENDER_LAYER_PARTICLE=**307000**（> 303008；含 grave-rise / raised Squash 的 307000 带）。
- 即源版同排顺序：普通僵尸 body 303004 / head 303005 < **Dancer head 303007 < Dancer body 303008** < **projectile 305000 < mower 306000 < particle 307000**。

### 4.2 端口现状与实测量（[P]，双窗相同）

- `src/Actors/ActorRenderOrderRules.cs:46` `HighOffsetZombieSlot = 4`；`:50-51` `IsHighOffsetZombie = IsZombie && (Dancer != null || BackupDancer != null)`；`:64-69` `BattleZIndex` 对它们返回 `row*10+4`。`src/Presentation/Actors/PlantZombieActors.cs:3115` Dancer head offset `−1` → `row*10+3`。
- 仍在槽 2 的：`LevelProjectileLayer` 行子层 effective `row*10+2`（`EnableRowLayers`，controller 44/EntityRoot 5 ⇒ 5+22=27）；小推车 `LevelScene.cs:1382` `Mower{row}.ZIndex=row*10+2`（`_mowerLayer` z=5，abs 27）；命中粒子/armor-drop 同槽 2。
- 槽 3：`LevelScene.cs:828-840` `GraveRiseParticles_{row}` `row*10+3`（abs 28）；`ActorRenderOrderRules.UsesRaisedRenderOrder` 的跃起 Squash 也是 `row*10+3`。
- 实测（`R14DataInteractProbe`，1-1 row2，同一帧父链求和；EntityRoot=5）：
  - A1：Dancer body=24、Backup body=24（actor 相对槽），ordinary body=21、plant=20。A2：Dancer eff=**29**，ordinary eff=26。
  - A6 **FAIL**：projectile row2 eff=**27**（Dancer body Eff=29、Dancer head Eff=28）→ `305000 > 303008/303007` 要求 proj 在上，端口反之。
  - A7 **FAIL**：Mower2 eff=**27** < Dancer body 29（源 306000 > 303008）。
  - A8 **FAIL**：GraveRiseParticles_2 eff=**28** < Dancer body 29（源 307000 > 303008；Dancer head slot3 与它同 z，仅靠树序）。
  - A9 PASS 对照：ordinary body 26 < proj27 < mower27 ⇒ 压缩行层本身没坏，只有 high-offset 僵尸新槽越界。

### 4.3 最小复现 / 影响

- 复现：`work/r14data/r14data-copy-runner.ps1 -Tag <新名> -Locale en -Resolution 800x600 -Scene res://src/Dev/R14DataInteractProbe.tscn -TimeoutSec 300`（-Wide + 1280x720 为 16:9）；日志 `runs/r14data_probe43b/run.log`、`runs/r14data_probe169w/run.log` 的 A6/A7/A8 行。等价最小：fresh 1-1，spawn Z_09 row2 并同步，读 `ZIndex=24`；`_projectileLayer.RowLayers[2]`/Mower2 的 effective z=27。
- 影响：2-8/2-9/2-10 allowedZombies 含 DANCING_ZOMBIE；4-5 Vasebreaker 的罐中也有 DANCING_ZOMBIE（`src/Data/Levels/4-5.json:156`）→ 已路由关。豌豆/玉米粒/西瓜等所有行抛射物在该行飞过 Dancer/Backup 身体时会被身体（以及 Dancer 头）盖住；小推车推 Dancer 时车体被身体盖住；grave-rise 粒子/跃起 Squash（slot3）低于 Dancer body 29。这些都有源版明确层号，非「压缩极限可不究」：改前 zombie body=1 时 projectile2 在上是对的。
- 建议修向（不代改）：high-offset 槽不能放在 slot2（projectile/mower）之上、也不能高于 307000 的粒子带；要么把 RowStride 扩大/重排槽位，使源次层序可在压缩表内表达（plant < ordinary body < ordinary head < Dancer head < Dancer body < projectile < mower < particle），或改为以「不高于 slot2 的独立绘制子序」实现 Dancer head>普通 body/head/plant、< 自身 body，而不是把 body 抬到 slot4。修后必须重测 A6/A7/A8 与 R164 Scene G/I、Core R13_V01 断言（当前它们写死 24/23 的槽号，会把错序固定下来）。

## 5. R14-D02 — summoned Backup Dancer 被错误当作 high-offset（源 SetRow→offset 4）（FAIL，新）

### 5.1 源版 [S]

- `Zombie.cpp:2815-2848 SummonBackupDancer`：2820 `mBoard->AddZombie(ZOMBIE_BACKUP_DANCER, …)` 后 **2826 `aZombie->SetRow(theRow)`**。
- `Zombie.cpp:8183-8189 SetRow`：`mRenderOrder = MakeRenderOrder(RENDER_LAYER_ZOMBIE, mRow, 4)` = **303004**（与普通僵尸 body 同 offset）。
- 所以真实召唤的 Backup：body=303004，DropHead（:3539 默认 `mRenderOrder+1`；3558 仅 ZOMBIE_DANCER 例外）→ **303005**；与「初始化 switch 里的 `aRenderOffset=8`（:669-671、:898）」不同——`SummonBackupDancer` 的 SetRow 在其后覆盖。普通波次 `Board::AddZombieInRow` 走 `ZombieInitialize`（Board.cpp:2637-2661）不调 SetRow，才会有 offset8；而本仓当前 2-8..2-10 的 allowedZombies **没有** BACKUP_DANCER（ALLOWED_DIFFS 2-8/2-9/2-10 miss=[BACKUP_DANCER] 旧账，数据本身注释「summon-only」），故端口已路由玩法里 Z_10 只来自召唤。
- 旁注（同一 SetRow 语义，未单列 FAIL）：`RiseFromGrave`（8197）、butter/换行路径（4813-4821）、bungee drop（1156-1163）也在源里调 SetRow → 这些路径命中的 Dancer 会被重置 offset4。按 Definition 静态判定 high-offset 同样覆盖不了这些路径。

### 5.2 端口现状与实测 [P]

- `ActorRenderOrderRules.cs:50-51` `IsHighOffsetZombie = … || Definition.BackupDancer is not null` → 所有 Z_10 都 row*10+4；`src/Level/ActorSceneBridge.cs:788-823 SpawnSummonedZombie` 没有对应的 SetRow 层序重置。
- `R14DataInteractProbe` 1-1 row2：spawn Z_09（AI true，leader Z=24），`rt.Step()` 循环至 `IActorHost.ZombieInstances` 出现 `Definition.BackupDancer != null && RelatedLeaderHandle == leader.Handle`（实测 **353 tick**，handle=20）→ sync 后读 Z：

```
A10 FAIL summonedBackupZ=24 leaderZ=24 stepsToSummon=353 summonedHandle=20   (源应 21)
A11 FAIL summonedBackupHeadZ=25 leaderZ=24                                  (源应 22，且 303005 < 303008)
```

- 相对层序反转：源 Dancer body 303008 > Backup head 303005（lead 本体永远盖在 backup 之上）；端口 Backup head 25 > Dancer body 24，且 Backup body 24 == Dancer body 24 同槽。
- 影响：2-8/2-9/2-10 的 Dancer 每次成功召唤 4 个 Backup（`dancer.followerSlots` 行−1/行+1/同行±100）；Backup 也会吃到 §4 的 projectile/mower/particle 越层。建议修向：`IsHighOffsetZombie` 只对 `Definition.Dancer`（Z_09）为真，Backup 用普通槽（body1/head2），并在数据/注释记录「若将来把 BACKUP_DANCER 迁入 allowedZombies，需按 wave-init(offset8) vs summon-SetRow(offset4) 区分」；修后重测 A10/A11 与 R164 Scene G 的 backup=22。

## 6. 全 50 关数据 / 全 40 关双窗预览（fresh [P]，与 RL13 逐字同）

- `work/r14data/r14data-preview-run.ps1 -TagPrefix r14data_prev`（800×600）与 `… -Wide`（1280×720）：**80 进程 exit0、80 PNG、39 街景（2-5 正确无街景）**；`work/r14data/r14data-prev-compare.mjs` → `work/r14data/prev-compare.log`：`PREVIEW_LINE_DIFF=0 PRESENT=39 PNG=80 BAD=0`、`exit_ok=true`。count 例：1-10=15、2-10=17、3-5=14、3-10=16、4-10=18、4-5=9（`prev-compare.log` 全表）。
- `work/r14data-audit.mjs 43|169` → `work/r14data-audit-43.log`、`-169.log`（console 同名 `-console.log`）：
  - `IDENTITY issues=0 schema={"v2":9,"v3":41,"other":0} caps={"true":40,"false":1,"none":9} routed=40 nextBad=0 rewardBad=0`；`WAVE_COUNT_DIFFS 0`；`W4_BUDGET_DIFFS 0 wavesChecked=160`；`W4_CHOOSER_DIFFS 0`；`STREET_CAPACITY issues=0`；`4-5 stages pots=[15,20,25] … result=OK`；`4-10 conveyor pool=LILY_PAD:25,SEA_SHROOM:10,MAGNET_SHROOM:5,BLOVER:5,CACTUS:15,STARFRUIT:25,SPLIT_PEA:5,PUMPKIN:10 poolBad=0` / start=200 slotCap=10 firstCountdown=200 replay=200 mode=weighted_pool；`W4_REWARDS` 4-10=…→5-1；`PREVIEW_43/169 issues=0 present=39`。
  - **`ALLOWED_DIFFS 7`（既有旧账，不算通过）**：2-5 miss [POLE_VAULTING_ZOMBIE,NEWSPAPER_ZOMBIE]；2-8/2-9/2-10 miss [BACKUP_DANCER]；5-8/5-9/5-10 miss [IMP]。
  - `FINAL identity=0 w4Budget=0 w4Chooser=0 streetCap=0 previews=0 nextBad=0 rewardBad=0`（两窗同）。
  - 与 RL13 的 `work/r13data-audit-43.log` 逐行 Compare-Object = **0 diff**；`git show --stat HEAD` 本轮无 `src/Data` 改动 ⇒ Round28 未引入数据面回归。
- 数据面未变 ⇒ Round28 的 LD 无关；RL13 报告 §6 的 7 条 allowed 差异、5-x 未迁移、4-10 自然 20 波 E2E 等旧未证继续保留（见 §7）。

## 7. 未证 / 不能算 PASS（本轮结束时，继承 + 本轮新增）

1. **R14-D01 / R14-D02 未修**（§4/§5）：Round28 的 Dancer/Backup z 改动需返修并重测三席。
2. **本轮未跑旧官方探针全集**：fresh 只跑 R164 双窗、Core、golden、validate、selftest、capability 两 gate；R131/R134/R120/R139/R122 等未跑（它们原本不比较 Dancer 的 projectile/mower 层，但不足以据此声称「未受影响」）。R164/Core 的 Dancer 断言写死 24/23，是故障映射的自洽断言，不能当 PASS 判据。
3. **5-1..5-10 未迁移，仅 40/50 路由**；4-10 自然 20 波→Cabbage Award→5-1 全 UI E2E 未做；银向日葵（5-10）未做。
4. **数据 allowedZombies 旧差异 7 条**（含 BACKUP_DANCER 在 2-8..2-10 的源表缺失）不是本轮引入、不是 PASS；若未来迁移 BACKUP_DANCER 进 allowedZombies，还要按 §5 的 wave-init vs summon-SetRow 区分。
5. **23 普通 mower 行未逐一行 fresh 真窗动态**：RL13 列出的未动态行（Z14、dataOnly Z11/Z22/Z27..Z32 等的视觉/DropShield 粒子缺口）本轮未补；Z22 仍 dataOnly，RNG 仅模型/Core+真窗 RNG 证据。
6. **W4 新角色×全部旧植物/弹种/冰/催眠/土豆雷/南瓜/地刺完整互动矩阵未全量**；本轮只做了 Round28 改动直接相关的交互（Dancer 召唤、Dancer vs projectile/mower/plant、Snorkel mower/normal、Ladder RNG）。
7. **环境**：en、非全屏、HD off、default seed 20261213；未跑 1920×1080、zh-Hans、全屏、高倍速长跑；runner 均 `--mute`，音频只 CueLog 状态非人耳；未运行原版 exe/未新做 [O]；未做逐像素视觉截图（层序用 effective z 数字）。
8. **历史残余不声明关闭**：golden 仍只全量 manifest 顺序（单 case 顺序耦合未重测）；旧报告的其他残余（Digger aRenderOffset、normal-death sound timing、4-10 splash/circle 等）本轮未复核。
9. 另记未单列 FAIL 的观察（修 D01 时应一起考虑）：Dancer head slot3 与 raised-Squash/grave-rise slot3 同 z（仅靠树序），Dancer body slot4 与 dust 带同 z；这些是源 307000 > 303007/303008 被压缩后未表达的部分，D01 修槽时需一并重新对照。

## 8. 证据索引（相对 D:/all/项目/DSH工作区 与 仓内）

- 门禁：`work/r14data/{gates.ps1,build.log,core.log,validate-data.log,selftest.log,save-golden.log,capability.log,coordinate-gate.log,levelid-gate.log,*exit.txt}`；隔离 `work/r14data/isolate`。
- 官方 R164：`runs/r14data_burn43/run.log`、`runs/r14data_burn169/run.log`（各 79 pass / 0 fail，exit0）；`work/r14data/burn43.out`、`burn169.out`。
- 独立 probe：`work/r14data/R14DataInteractProbe.cs`、`.tscn`（work-only 副本的 `work/r14data/repo/src/Dev/R14DataInteractProbe.cs` 同内容）、`work/r14data/r14data-copy-runner.ps1`、`probe-build.log`、`probe43b.out`、`probe169w.out`；`runs/r14data_probe43b/run.log`、`runs/r14data_probe169w/run.log`（21/5 ×2，exit1）；第一版无效 control 日志 `runs/r14data_probe43`。
- 数据/预览：`work/r14data-audit.mjs`、`work/r14data-audit-43.log` / `-43-console.log` / `-169.log` / `-169-console.log`；`work/r14data/r14data-preview-run.ps1`、`work/r14data/preview43.out`、`preview169.out`、`work/r14data-prev-summary-r14data_prev-43.txt`、`…-169.txt`；`work/r14data/r14data-prev-compare.mjs`、`work/r14data/prev-compare.log`；`runs/r14data_prev_*`（80 目录+PNG）；与 `work/r13data-audit-43.log` Compare-Object 0 diff。
- [S] 锚点：`ConstEnums.h:983-988`；`Lawn/Projectile.cpp:964`；`Lawn/LawnMower.cpp:38`；`Lawn/Zombie.cpp:651-667 / 669-678 / 898 / 3558-3561 / 2815-2848（2826）/ 8183-8189 / 8590 / 8603-8615`；`Lawn/Board.cpp:2637-2661`；`Lawn/Challenge.h:353-361`。
- 端口锚点：`src/Actors/ActorRenderOrderRules.cs:46,50-51,56,64-69`；`src/Presentation/Actors/PlantZombieActors.cs:2946,3115`；`src/Level/LevelProjectileLayer.cs`（RowLayers）；`src/Level/LevelScene.cs:738-740,828-840,1382`；`src/Level/ActorSceneBridge.cs:788-823`；`src/Actors/NightZombieComponents.cs:385-419`（SummonBackups）；`src/Actors/ActorInstance.cs:968,1011-1088`（Snorkel gate）；`src/Actors/WalkerComponent.cs:845-861`；`src/Actors/CombatDamage.cs:140-143`（IsMowDownPuff）。

## 9. 给 lead 的最小行动单

1. **不要把 Round28 记成整包 PASS**：R14-D01（high-offset slot 高于 projectile/mower/particle）与 R14-D02（BackupDancer 应走 SetRow offset4 而非 slot4）需修；修后 fresh 重跑三席（门禁：发现任一 FAIL 要全量重验）。
2. 可把 **R13-D01、R13-M01 记关闭 PASS**；R13-V01/M02 的「Dancer head > 普通 body/head 与所有 plant、< 自身 body」方向 PASS，但实现槽位要按 D01/D02 重做。
3. 数据/预览/golden 本轮 fresh 全绿（golden 30/0、Core 1878/0、R164 79/0×2、80 预览、audit 与 RL13 0 diff）可记；§7 的未证继续保留。
4. 返修自审时建议把本次 probe 的 A6/A7/A8/A10/A11 五条断言直接纳入回归（独立 source-layer oracle），避免只跑 R164/Core 的「24/23 自洽」断言。
