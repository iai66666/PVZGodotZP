# W4 独立验证 #13 — 完整性 / 数据 / 交互 / 预览派（R141）

> 代理：w4-review13-data（fresh 第十三轮、只读）。未改 production/test、未 commit；主仓唯一新增为本报告 `docs/INDEPENDENT_REVIEW13_DATA_R141.md`。开工前 `git status --porcelain` 为空。
> Timeline：tree=tree-cfd2d76d909797a1；task=independent-review。受审快照 `D:\all\项目\PVZGodotZP`，HEAD=`6d393c4d5b55b9cbce91679734c5df7f0e9afd8e`（6d393c4，Round26：M12-01 mower shield_hit 跳过、Ladder DetachShield RNG、Dancer head z-order）。
> 时间：2026-12-24 06:55–07:03 +08:00。语言 en、非全屏、HD off、默认 seed=20261213；800×600 与 1280×720 `-Wide`（visible 1066×600）双窗；runner/独立 probe 都传 `--mute`（音频只按 CueLog/状态，不是人耳）。
> 口径：`[S]`=`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`；`[P]`=本席本轮新 tag/独立 APPDATA/profile 真窗实跑或独立复算；`[W]`=仅在 work-only 副本 `work/r13data/repo` 新增的独立探针。未运行 EN 1.0.0.1051 exe、未新做 `[O]`。
> 证据根 `D:/all/项目/DSH工作区`（下列 `work/…`、`runs/…` 相对此根；仓内路径相对 `D:/all/项目/PVZGodotZP`）。
> 已读：FIDELITY_GATES 全文；USER_BUG_LEDGER 标题结构 + §6 V0–V9 全文（其它分类按主题抽读）；前 12 轮 DATA 报告结论/未证（重点 RL12 全文）；RL12 MECHANISM/VISUAL 的结论与相关项；W4_REVIEW12_MOWER_CUE_ZORDER_R173.md、W4_REVIEW11_ALLTYPE_MOWER_R172.md、W4_GOLDEN_RECORD_R141.md 全文，W4_LEVEL410_R141.md 标题结构与末尾回归/残余（§9–§10）。

## 0. 结论（先给 lead）

**本轮 fresh 门禁、golden 30/0、全 50 关数据与全 40 关双窗预览全部 [P] 通过；Round26 的 M12-01 shield_hit 跳过与 Dancer head z-order 在本席独立真窗探针下 PASS；但 Round26 的 Ladder DetachShield RNG 修复未达到源码等价 —— 新发现 R13-D01（1 条），本席 DATA 结论为 FAIL，不能把 Round26 整包签为通过。**

- **R13-D01（新、可复现、双窗同）：Z22 Ladder 的 mower StartWalkAnim 只消耗 1 个 RNG draw（PickRandomSpeed），不是报告声称的源码 `PickRandomSpeed + Rand(2)` 2 个 draw。** 根因：`WalkerComponent.RollWalkAnimation`（WalkerComponent.cs:845-849）在 `_walk == null` 时提前 return，而 Z22 的 `actors.json` 中 `walk` 为 null（Ladder 是唯一 `shieldType=3` 的行，且是 dataOnly）。现有 Core 测试 R12_M01_LadderMower… 拿**端口自己的 `StartWalkAnim`** 当对照，所以测不出这个缺口（循环论证）。详见 §1。
- **M12-01（Z07 READY mower 无额外 shield_hit）关闭 — PASS。** fresh R164 双窗 **72 pass / 0 fail**；本席独立 probe 实际 READY mower 在 T 的新 CueLog 恰为 `[mower,mower_splat]`、无 `shield_hit`、`ShieldJustGotShotCounter=0`、squash Dying/shield 0/0/kills+1；非 mower 100 伤害对照仍出 `shield_hit` 且 shield 1100→1000（A1）。
- **Dancer DropHead z-order 关闭 — PASS（含正常死亡路径的新独立证据）。** fresh R164 Scene G 仍 `z dancer=20/21-1 backup=22/21+1 generic=22/21+1`；本席 probe 用**普通死亡**（非 mower）分别验证 Z09 head Z=actor-1、Z10 head=actor+1、Z07 head=actor+1（E1/E3/E4），且无其它 limb 被误移到 actor-1（E2）。
- **数据文件本轮未变。** Round26 的 `git show --stat HEAD` 只含 3 个源文件 + 1 个测试 + 3 个 docs；`src/Data/GameData/actors.json`、`src/Data/Levels/*.json`、golden manifest/fixtures 均不在 diff 中。fresh validate-data：`levels=50 … crossIssues=0`；fresh golden **30 pass / 0 fail**（2-5 KNOWN-REJECT 仍 rejected，未被吞）。
- **全 40 关 × 双窗预览 fresh 全绿。** 80 真窗进程 exit0、80 PNG、39 个有街景关（2-5 正确无街景）；两窗 layout/actors 行 0 diff；`PREVIEW_43/169 issues=0`；identity 0、W4 160 波预算 0、chooser 0、streetCapacity 0；4-5 pots [15,20,25]、4-10 8 池权重全对。**7 条既有 allowedZombies 差异仍在**（2-5、2-8..10、5-8..10），非本轮引入，也不算通过。

### 本轮换的新方法（相对前 12 轮）

- 不复用 R164 的 71/0 或 Core 的新增断言：在 `git archive HEAD` 的 work-only 真窗副本写 `R13DataInteractProbe`（14 checks，双窗）——**用 `Mt19937.Clone()` 在 mower 前克隆 RNG，按源码顺序独立重放 1-draw / 2-draw 两种 oracle 并对比实际 StateHash**，而不是拿端口自己的 StartWalkAnim 作对照。这直接命中并量化了 R13-D01。
- 把 Dancer z-order 从 R164 的 mower T+51 扩到**普通死亡 DropHead**（Z09/Z10/Z07 三类对照），确认偏移只在 Dancer head、不是所有 limb/所有路径。
- fresh 重跑全部 80 预览（新 tag `r13data_prev_*`）与 `work/r13data-audit.mjs`（r12data-audit 的 r13 前缀副本，不引用旧 PASS 行）；fresh 全量 gates 新目录 `work/r13data`。

## 1. R13-D01 — Ladder DetachShield 的 StartWalkAnim RNG 少 1 个 draw（FAIL，新）

### 1.1 原版证据 [S]

- `Lawn/Zombie.cpp:6754-6798` `Zombie::StartWalkAnim`：6756-6758 若 `aBodyReanim == nullptr` 提前 return（原版真实僵尸都有 body reanim，Ladder 也有）；6760 `PickRandomSpeed()`；Ladder 走普通分支（6761/6765/6769/6773 都不成立）→ **6779 `int aWalkAnimVariant = Rand(2);`** 再 6789 TrackExists(anim_walk2)/6793 anim_walk。
- 所以一次真实的「非进食 Ladder → DropShield(LADDER) → DetachShield → 8869 `mZombiePhase=PHASE_ZOMBIE_NORMAL` → 8876 `StartWalkAnim(0)`」= **PickRandomSpeed 的 1 个 `NextFloatRange` + `Rand(2)` 的 1 个 draw = 2 draw**。进食分支（8870-8873 `PlayZombieReanim(anim_eat…)`）不调 StartWalkAnim → 0 draw。
- MowDown 的调用顺序 [S] `Zombie.cpp:8625-8626`：`DropShield(0U); DropHelm(0U);` 在任何 overlay/DropLoot 之前；MowDown 本身不走 TakeShieldDamage（所以 R12-M01 的 shield_hit 跳过有依据）。

### 1.2 端口现状（HEAD 6d393c4）

- `src/Actors/ActorSimulation.cs:556-569`：`ladderShieldDrop = normalMowerDrop && actor.IsAlive && actor.ShieldType == ArmorFoley.ShieldLadder`；`actor.ApplyDamage(...)` 之后 `if (ladderShieldDrop && !wasEatingBeforeShieldDrop) actor.GetComponent<WalkerComponent>()?.StartWalkAnim(actor, host);`。
- `src/Actors/WalkerComponent.cs:777-799` `StartWalkAnim`：779 `PickRandomSpeed(actor, host)` → 794 `RollWalkAnimation(actor, host)` → 795 `actor.WalkRateFps = _walk is null ? 0f : ScaleAwareRate(...)`。`PickRandomSpeed` 833-834 对 Z22（无 Yeti/vault override）是 `min + (float)host.Rng.NextFloatRange(max - min)`，范围 0.23..0.37。
- `src/Actors/WalkerComponent.cs:845-857` `RollWalkAnimation`：`walk ??= _walk; if (walk is null) return;` —— 提前 return 在 853-854 的 `host.Rng.NextBelow(2)` **之前**。注释 853 仍写「StartWalkAnim always consumes Rand(2) before checking TrackExists(anim_walk2)」，实现与注释相反。
- `src/Data/GameData/actors.json`：Z_22 `walk` 缺失/为 null、`reanim` 为 null、`damageStates` 为 null（dataOnly）；全部 33 个 zombies 中 `shieldType=3` 只有 Z_22。`Z_22` 只出现在 5-3、5-4、5-5、5-7、5-9、5-10 的 allowedZombies（这些关 schema=2/levelScene=false，**未路由**；1-1..4-10 无 Z22）。
- 因此 6d393c4 新增的这条 RNG 修复实际只消耗 **1 个** `NextFloatRange(0.14)`；源码对真实 Ladder 的预期是 **2 个** draw。若严格按「端口 dataOnly 无 body reanim」套 6756-6758 则应是 **0 个** —— 现在的 1 个与两种源码模型都不等（并且 6756-6758 的对象是原版有 reanim 的 Ladder）。

### 1.3 复现与 [P] 证据（work-only 独立 probe，双窗同值）

`work/r13data/R13DataInteractProbe.cs`（仅 `work/r13data/repo` 的 `src/Dev` 中，不是主仓）+ `work/r13data/r13data-copy-runner.ps1`；构建 `work/r13data/probe-build.log` 0 errors；日志 `runs/r13data_probe43/run.log`、`runs/r13data_probe169/run.log`：`R13DATA INTERACT SUMMARY tag=r13data_probe43 pass=14 fail=1 wide=False` / `tag=r13data_probe169 pass=14 fail=1 wide=True`。

场景 C（1-1，seed 20261213，row2，Z_22 x=520，`AiEnabled=false`，直接 `ActorSimulation.ApplyDamage(lz,1800,DamageKind.Mower,host)`）：

```
C0 Z22 ladder fixture: shield 500/type3 alive walkNull=True
C1 non-eating Z22 mower: died=True sq=True phase=Dying shield=0/0 tail=[] frame=0 cursor=0 rate=0 anim=sentinel_walk speed=0.26719
C2 FAIL after=17668867979635194970 twoDraw=17668866880123566759 twoMatch=False oneDraw=17668867979635194970 oneMatch=True speed=0.26719
C3 removed=False ticks=50 sq=True ; C4 removed=True ticks=51
D1 eating Z22 mower: died=True sq=True phase=Dying shield=0/0 hashSame=True tail=[] frame=77 rate=123 anim=sentinel_walk
```

- 对照 oracle（在 mower 前取 `var rng0 = hostC.Rng.Clone()`）：`one = rng0.Clone(); one.NextFloatRange(0.37-0.23)` → `oneHash=17668867979635194970`；`two = one.Clone(); two.NextBelow(2)` → `twoHash=17668866880123566759`。实测 `afterHash == oneHash` 且 ≠ twoHash → **恰 1 draw**。Speed=0.26719 也等于 `0.23 + NextFloatRange(0.14)` 的结果（`PickRandomSpeed` 那 1 draw）；`WalkAnimation` 的 sentinel 未被覆盖、`WalkRateFps=0`（因 `_walk=null`），也印证走的是「只有 PickRandomSpeed」的短路。
- 进食对照 D1：hash 不变、sentinel 全保留 → 与源码「eating 只播 anim_eat、不 StartWalkAnim、不抽 RNG」一致（这一半 PASS）。
- 非进食 C1 的 squash 状态/护盾清零/无 shield_hit/T+50/T+51 时序都 PASS（1→51 tick）；**只有 RNG draw 数不匹配**。
- 对照 Core 测试 `tests/PVZGodotZP.Core.Tests/W4BurnDieNoLootBobsledR164Tests.cs` 新增 `R12_M01_LadderMower_DetachShieldStartWalkAnimRng_NonEatingMatchesControl_EatingDrawsNone`：它用 `zControl.GetComponent<WalkerComponent>()!.StartWalkAnim(zControl, hostControl)` 产生 expectedHash。该对照在 `_walk == null` 时同样只抽 1 个 draw，所以必然 pass；它证明的是「mower 路径 == 端口 StartWalkAnim」，不是「== 源码 StartWalkAnim」。

### 1.4 影响与最小修复方向

- 当前 40 个已路由关不刷 Ladder（Z22 仅 5-x allowed），所以本席 fresh golden 30/0 / 全 80 预览没有回归；**这是潜伏的 RNG 序列缺陷，不是当前 1-1..4-10 的现网崩坏**。但 5-x 迁移、或 Z22 补完数据/进入正式关后，非进食 Ladder 被 mower 后共享 RNG 会少一个 draw，后续出怪/掉落等随机序列对不上原版；Round26 报告把「StartWalkAnim RNG」列为已修复，应撤回该结论。
- 修复点（建议，不代改）：`StartWalkAnim` 在 body reanim 存在的语义下，`RollWalkAnimation` 应在 `walk is null` 前（或 StartWalkAnim 内）仍抽 `host.Rng.NextBelow(2)`；或为 Ladder 这条路径补这个 draw。需同时检查所有 walk=null 的 walker（Z11、Z13、Z14、Z21、Z23..Z33 等）的既有 StartWalkAnim 调用，确认不会无意改变 3-x 已路由 Bobsled 等 RNG（Z14 crash 是手工 `NextBelow(2)`，见 BobsledComponent.cs:179/204）。
- 修好后的 Core oracle 应换成独立重放（例如本席 probe 的 `Mt19937.Clone()` + `NextFloatRange` + `NextBelow(2)`），而不是端口自身 StartWalkAnim 的输出；并 fresh 重跑三席（门禁要求任何一处失败要全量重验）。

## 2. 本席 fresh 门禁（全部本轮实跑，HEAD 6d393c4）

| 项 | 实测 | 证据（相对 D:/all/项目/DSH工作区） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.csproj --nologo -v q` | exit0；**108 warnings / 0 errors** | `work/r13data/build.log`、`build-exit.txt` |
| Core 全量（--no-build） | exit0；**1876 passed / 0 failed / 0 skipped**（比 RL12 的 1874 多 2 条新 fact） | `work/r13data/core.log`、`core-exit.txt` |
| `CapabilityReport -- --check` | exit0；capability report is current | `work/r13data/capability.log` |
| CoordinateGate / LevelIdGate | exit0；**PASS 189 files** / **PASS 170 files** | `work/r13data/coordinate-gate.log`、`levelid-gate.log` |
| 隔离 `--headless -- --validate-data` | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `work/r13data/validate-data.log` |
| 隔离 1-1 selftest（--mute） | exit0；**passes=239 failures=0** | `work/r13data/selftest.log` |
| headless golden `--golden-saves` | exit0；**GOLDEN SAVE SUMMARY pass=30 fail=0**；2-5 KNOWN-REJECT 仍 rejected | `work/r13data/save-golden.log` |

说明：本席先做 build，随后 runner/probe 均 `-NoBuild`；golden 用同一 fresh build 以 Godot console 运行（`--headless --fixed-fps 60 --mute -- --golden-saves`），没有复用旧日志；golden manifest/fixtures 在本 commit 未改。

## 3. Round26 变更范围与数据完整复核（[P]）

- `git show --stat HEAD`（6d393c4）：`src/Actors/ActorSimulation.cs`、`src/Presentation/Actors/PlantZombieActors.cs`、`src/Dev/R164BurnReview5Probe.cs`、`tests/…/W4BurnDieNoLootBobsledR164Tests.cs` + 3 个 docs；**无数据 JSON / golden fixture 改动**。
- 数据面本轮不重新做全表 diff（RL12 已核 33 行/23 普通行）；fresh `validate-data` + audit（§5）复算整份 actors/levels，结果与 RL12 相同：`ALLOWED_DIFFS 7`（原样）、`W4_BUDGET_DIFFS 0 wavesChecked=160`、`W4_CHOOSER_DIFFS 0`、`STREET_CAPACITY issues=0`、`IDENTITY issues=0`。
- 代码面本席复读：`ActorSimulation.ApplyDamage` 的 `normalMowerDrop`（541）与 `ladderShieldDrop`（559-569）；`ActorInstance.ApplyDamage` 护盾/头盔预清（861-875）；`BeginMowerSquash`（1478-1509）；`PlantZombieActors.ApplyHeadDrop/SpawnLimbParticle`（约 3108-3130、3184-3241）；`LevelRuntime.Mowers.cs:371-448`（puff 先于 444 行的普通 Mower 伤害）。
- `normalMowerDrop` 以 `Definition.MowerSquash != null` 为门；仓库内唯一给 Mower 伤害的非 probe 调用是 `LevelRuntime.Mowers.cs:444`（puff 已在 420-442 分流），所以 Z07 door 的 shield_hit 跳过范围正确；非 mower 伤害仍走原 block（probe A1）。

## 4. 官方 R164 fresh 双窗（[P]）

| 窗口 | 结果 | 证据 |
| --- | --- | --- |
| 800×600（`r13data_burn43`） | **72 pass / 0 fail, exit0**，16.0 s | `runs/r13data_burn43/run.log`（+3 PNG） |
| 1280×720 -Wide（`r13data_burn169`） | **72 pass / 0 fail, exit0**，20.5 s | `runs/r13data_burn169/run.log`（+3 PNG） |

本轮 fresh 日志关键原文（两窗同值，仅窗口/像素字段异）：

- Scene G T：`… kills=6/0 cues zombie_died 0->2 shield_hit=0 newCueLog=[mower,mower_splat,mower_splat,mower_splat,mower_splat,zombie_died,mower_splat,zombie_died,mower_splat] …` → 6 个目标一次 mower 通过，只有 1 个 `mower`+6 个 `mower_splat`（+T 的 2 个 head zombie_died），**无 shield_hit**。
- Scene G T+51：`… z dancer=20/21-1 backup=22/21+1 generic=22/21+1 … backupScale=0.84 oldHeadsAlive=True/True/True/True/True`。
- Scene H：`R12-M01 Z07 ScreenDoor READY mower T CueLog exactly [mower,mower_splat] (NO shield_hit from TakeShieldDamage), enters squash Dying shield0/0 kills+1 detail=… shield=0/0 kills=1/0 cueLogBefore=2 newCues=[mower,mower_splat]`。
- stderr 只有既有 `reanim 'FinalWave': no animations found` 警告（RL12 日志同有；本轮多 Scene H battle 所以条数 34→38），无其它 FAIL；`R164 BURN SUMMARY … pass=72 fail=0`。

## 5. 独立 work-only 真窗探针（[W]，本轮新方法）

`work/r13data/repo` = r12 真窗副本 + `git archive HEAD` 全量源码覆盖（保留 `.godot` 缓存）；仅新增 `src/Dev/R13DataInteractProbe.cs`(+.tscn)，非主仓。双窗：`runs/r13data_probe43/run.log`（14 pass/1 fail，exit1）、`runs/r13data_probe169/run.log`（14 pass/1 fail，exit1）。**唯一的 fail 是 C2 = R13-D01**；probe 退出码 1 正是该 fail 的如实反映。

| 检查 | 实测（两窗同值） |
| --- | --- |
| A1 非 mower Z07 100 伤害 | shield 1100→1000、type1、alive、无 squash；新 CueLog=`[shield_hit]` → 新门只影响 Mower |
| B1 实际 READY mower vs Z07 | T 新 CueLog **恰为** `[mower,mower_splat]`；squash=True、phase=Dying、shield=0/0、ShieldJustGotShotCounter=0、kills 0→1 |
| C0/C1/C3/C4 Z22 非进食 mower | shield 500/type3；T squash/Dying/shield0/0/无 shield_hit；WalkFrame 77→0、rate 123→0（StartWalkAnim 确实跑了）；T+50 ticks=50 仍在、T+51 removed ticks=51 |
| **C2 Z22 mower RNG draw 数** | **FAIL**：after == 1-draw oracle，≠ 2-draw 源码 oracle（§1.3） |
| D1 Z22 进食 mower | hash 不变（0 draw）、WalkFrame 77/rate 123/sentinel 保留、squash 正常、shield0/0、无 shield_hit |
| E1 Dancer 普通死亡 | Z09 `ActorZ=21`；`particles/ZombieDancerHead.png@20` → head Z=actor-1 |
| E2 Dancer 致命 overshoot | 只有 head limb（源码 arm drop 要 BodyHealth>0）；没有其它 limb 被放到 actor-1 |
| E3 Backup Dancer 普通死亡 | Z10 `ActorZ=21`；`particles/ZombieBackupDancerHead.png@22` → actor+1 |
| E4 普通 Z07 普通死亡 | Z07 `ActorZ=21`；`particles/ZombieHead.png@22`（另有 screendoor3@22）→ actor+1 |

注：E2 第一版曾误以为致命一击也应掉手臂；读 `ActorInstance.cs:985`（arm 需 `BodyHealth > 0`）后按源码改为「无 arm、无其它 actor-1 limb」的判定（重编重跑）；这不是产品问题。

## 6. 全 50 关数据 / 全 40 关双窗 preview（fresh [P]）

- `work/r13data/r13data-preview-run.ps1`（RL12 preview runner 的 r13 副本，新 tag `r13data_prev_<area><sub>_43|169`）：**80 进程 exit0、80 PNG、39 街景（2-5 正确无街景）**；逐关双窗 compare → `work/r13data/prev-compare.log`：`PREVIEW_LINE_DIFF=0 PRESENT=39 PNG=80 BAD=0`、`exit_ok=true`。count 例：1-10=15、2-10=17、3-5=14、3-10=16、4-10=18、4-5=9。
- `work/r13data-audit.mjs 43|169` → `work/r13data-audit-43-console.log`、`-169-console.log`（均 exit0，写同名 .log）；关键行：
  - `IDENTITY issues=0 schema={"v2":9,"v3":41,"other":0} caps={"true":40,"false":1,"none":9} routed=40 nextBad=0 rewardBad=0`
  - `WAVE_COUNT_DIFFS 0`；`W4_BUDGET_DIFFS 0 wavesChecked=160`；`W4_CHOOSER_DIFFS 0`；`STREET_CAPACITY issues=0`
  - `4-5 stages pots=[15,20,25] disabled=[[0..5],[0..4],[0..3]] leaf=[0,2,3] result=OK`；`4-10 conveyor pool=LILY_PAD:25,SEA_SHROOM:10,MAGNET_SHROOM:5,BLOVER:5,CACTUS:15,STARFRUIT:25,SPLIT_PEA:5,PUMPKIN:10 poolBad=0 start=200 slotCap=10 initial=[] firstCountdown=200 replay=200 mode=weighted_pool`
  - `W4_REWARDS … 4-10=["CABBAGE_PULT"]->5-1`；`PREVIEW_43/169 issues=0 present=39`
  - **`ALLOWED_DIFFS 7`**（既有、未迁移/设计差异，不算通过）：2-5 miss [POLE_VAULTING_ZOMBIE,NEWSPAPER_ZOMBIE]；2-8/2-9/2-10 miss [BACKUP_DANCER]；5-8/5-9/5-10 miss [IMP]。
  - `FINAL identity=0 w4Budget=0 w4Chooser=0 streetCap=0 previews=0 nextBad=0 rewardBad=0`（两窗同）。

## 7. 交互 / 老项（本轮范围）

- **M12-01 两个方向都对**：mower 的 Z07 无 shield_hit（R164 Scene H + probe B1）；非 mower 的 Z07 仍出 shield_hit（probe A1，Core 原有断言也保留）。puff 分支在 `LevelRuntime.Mowers.cs:420-442` 先于 444 行走，未经过 ApplyDamage，所以 `normalMowerDrop` 不会改变 Dolphin/Digger/Yeti/Balloon 飞行等 puff 的掉落/cue 路径；R164 的旧 puff/burn/Digger 场景在 72/0 中仍绿。
- **Dancer z-order**：新偏移只作用于 head（含 head extras 调用传同 offset），arm/其它 limb 仍 actor+1；Z10 Backup 与 Z07 普通死亡都 actor+1；Z09 Dancer 普通死亡 actor-1。`Definition.Dancer != null` 仅 Z_09（actors.json 核查）。
- **Z22 Ladder**：squash 时序、护甲清零、无 shield_hit、进食不抽 RNG 都正确；**RNG draw 数错（R13-D01）**。Z22 仍 dataOnly（无 reanim/damageStates），其 DropShield(LADDER) 的视觉粒子/头臂图本轮没有 dynamic 覆盖（RL12 已披露，仍不能算视觉 PASS）。
- **旧已修 mower 链**：R164 71/0 的 R10/R11 场景在 72/0 中仍绿；7 条 allowed 差异 / 5-x 未迁移不在 PASS 内。

## 8. 未证 / 不能算 PASS（本轮结束时）

1. **R13-D01 未修**：Ladder mower 的 StartWalkAnim RNG 仍少 `Rand(2)` 1 draw（仅 5-x 关受影响，未路由，故本轮 gate 仍全绿）。
2. **5-1..5-10 未迁移，仅 40/50 路由**；4-10 自然首轮 20 波→FINAL_SEED_PACKET→Cabbage Award→5-1 的完整 UI E2E 未做；银向日葵（5-10）未做。Z22 的全部视觉/DropShield 粒子也只在 dataOnly 状态。
3. **23 普通 mower 行未逐一行 fresh 真窗动态**：本轮动态直接覆盖仍为 R164 Scene G（Z_17/Z_19/Z_07/Z_08/Z_09/Z_10）+ 本席 probe（Z_07/Z_22/Z_09/Z_10/Z_07）+ R164 旧场景的其它类型；Z_14 Bobsled walker 只有数据/Core 枚举，**未做新的真窗 fixture**；Z_11/Z_27..Z_32 等 data-only 行无视觉可证。
4. **W4 新角色×全部旧植物/弹种/冰/催眠/土豆雷/南瓜/地刺完整互动矩阵未全量**；旧探针本轮只 fresh 跑 R164、Core、golden、validate、selftest，未 fresh 跑 R159/R160/R142ChooserStore/R137StoreWide/R129/R69/R70/R131/R151/R155/R156 等。
5. **环境**：en、非全屏、HD off、默认 seed 20261213；未跑 1920×1080、zh-Hans、全屏、高倍速长跑；所有 runner `--mute`，音频只 CueLog 非人耳；未运行原版 exe/未新做 [O]。
6. **历史残余不声明关闭**：7 条 allowedZombies 差异；golden 仍只全量 manifest 顺序（单 case 顺序耦合未重测）；旧报告其它残余（Digger aRenderOffset、normal-death sound timing、4-10 雨点 splash/circle、midlevel stormy 恢复等）本轮未复核。
7. **Z22 dataOnly**：`R12-M01` 的 RNG 修复即使在修补 draw 数后，也仍没有 R164 视觉 actor fixture；其 Ladder shield drop 粒子/头臂数据未实现（本轮未当场判为新 FAIL，但不是 PASS）。

## 9. 证据索引（相对 D:/all/项目/DSH工作区 与 仓内）

- 门禁：`work/r13data/{build.log, core.log, capability.log, coordinate-gate.log, levelid-gate.log, validate-data.log, selftest.log, save-golden.log}` 及各 `*-exit.txt`；`work/r13data/gates.ps1`。
- 官方 R164：`runs/r13data_burn43/run.log`、`runs/r13data_burn169/run.log`（各 72/0，exit0）；`work/r13data/burn43.out`、`burn169.out`。
- 独立 probe：`work/r13data/repo/src/Dev/R13DataInteractProbe.cs`（work-only）、`work/r13data/R13DataInteractProbe.cs`/`.tscn` 源件、`work/r13data/r13data-copy-runner.ps1`、`work/r13data/probe-build.log`、`runs/r13data_probe43/run.log`、`runs/r13data_probe169/run.log`（各 14 pass / 1 fail，exit1）。
- 数据/预览：`work/r13data-audit.mjs`、`work/r13data-audit-43-console.log`、`-169-console.log`（及同名 .log）；`work/r13data/r13data-preview-run.ps1`、`preview43.out`、`preview169.out`；`work/r13data/r13data-prev-compare.mjs`、`work/r13data/prev-compare.log`；`runs/r13data_prev_*_{43,169}/run.log` + 80 PNG；`work/r13data/route-check.cjs`（Z22 所在 5-x 未路由/levelScene=false 核查）。
- 源锚点 [S]：`Lawn/Zombie.cpp:6754-6798`（StartWalkAnim/Rand(2)）、`:8846-8887`（DetachShield LADDER 8869-8877）、`:7546-7605`（DropShield LADDER 7592-7602）、`:8565-8652`（MowDown 全表）、`:3558-3561`（Dancer DropHead mRenderOrder-1）；port 锚点：`src/Actors/ActorSimulation.cs:538-569`；`src/Actors/WalkerComponent.cs:777-799,845-857`；`src/Actors/ActorInstance.cs:855-875,972-1008,1478-1509`；`src/Presentation/Actors/PlantZombieActors.cs:3108-3130,3184-3241`；`src/Data/GameData/actors.json`（Z_22 walk null / shieldType3 唯一）；`tests/…/W4BurnDieNoLootBobsledR164Tests.cs`（R12_M01 两条新 fact）。

## 10. 给 lead 的最小行动单

1. **不要把 Round26 记为整包 PASS**：R13-D01 需要修（Ladder mower StartWalkAnim 少 `Rand(2)`），修后 fresh 重跑三席（门禁规则：任何一处失败要全量重验）。
2. 可把 M12-01（Z07 READY mower 无 shield_hit + 非 mower 原样）、Dancer DropHead z-order（mower 与普通死亡）记为 **关闭 PASS**；数据/预览/golden 本轮 fresh 全绿（golden 30/0、Core 1876/0、R164 72/0×2、80 预览）。
3. 在 D01 修复前，5-x 迁移时它会是真实的 RNG 偏差；同时保留 §8 的未证清单（尤其 5-x 未迁移、Z14 walker 未动态、Z22 dataOnly 视觉未证、W4 全矩阵未全量）。
