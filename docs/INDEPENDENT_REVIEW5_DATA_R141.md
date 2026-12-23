# W4 独立验证 #5 — 完整性 / 数据 / 交互 / 预览派（R141）

> 代理：`w4-review5-data`（fresh、只读；未改 production/test、未 commit；本文件是本席唯一新增产物）。
> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`。
> 受审快照：`D:/all/项目/PVZGodotZP`，HEAD=`80c5956fbce083a5b5cd97b50ee2b230ff153ab4`（round9：第四轮 review 修复后）；开始时 `git status --short` 为空。
> 时间：2026-12-24 02:37–02:54 +08:00。
> 口径：`[S]` = 本地 `work/pvz_research/_src/PvZ-Portable/src`（GOTY 口径社区源码，d8be0dc）；`[P]` = 本席实跑/独立复算；`[O]` = EN 1.0.0.1051 直接证据沿用项目既有，本席未反编译 exe。

## 0. 结论（先给 lead）

**不通过（FAIL；本轮新发现 1 组 gate 级失败 + 1 组探针口径失败）。**

1. **R5-D1（新，FAIL，数据/回归门禁）golden 30/30 被 R4-D2 的数据修正打破：`GOLDEN SAVE SUMMARY pass=30 fail=16`，exit 1。** 4 个 case 共 16 个字段不匹配（1-10-battle、1-8-chooser-six、2-1-chooser-six、2-10-battle）。控制实验确认原因就是 `1-10.json` 新增的 `"capacity": 18`：以 d69c54f 源码+资产做控制副本，golden 为 30/0；只给该副本的 1-10 加同一行 capacity 再构建，得到与 HEAD **完全相同的 16 个失败**。即 R4-D2 的数据本身正确（源 `CutScene.cpp:555-569`），但 `tests/fixtures/saves/golden-manifest.json` 的期望没有按源重新审计/重录，DoD 的 golden 30/30 门禁在 HEAD 不成立。
2. **R5-D2（首次实跑暴露，探针级 FAIL，非新预览数据错）`R129PoolPreviewProbe` 双窗均 exit 1（363 pass / 41 fail）。** 3-5、3-10 是传送带/special 无 chooser 关，探针 `VerifyPoolAsync` 仍要求 `Phase==Chooser && ChooserEnabled && _chooserUiPhase==Interactive`，并在 `LawnLay`（`ui=None`）里做 actor 隐藏掩膜 → 3-5 19 个、3-10 20 个 FAIL；另有 3-4 一个 actor 边界 6 px（仅 43）。计划/data/mix 断言（3-10=16 只）全过。该探针对 conveyor 的假设在 r140 后已过期，本轮 maker 更新了 `ExpectedPoolMix` 却未真正跑过；`d69c54f` 控制副本更早在缺 `Z_11` VisualSpecs 处异常（`KeyNotFoundException`），所以 R129 从来没有给出“更新前/更新后都通过”的证据。**不能把“R129 期望已同步”写成已验通过。**

**R4 四修复复核（本席范围）**：R4-D1 → R163 双窗 **9/0**；R4-D2 → 1-10 预览 15 只 (Z_01x6, Z_02x5, Z_05x2, Z_03x2)、3-10 16 只（含 Z_11 Ducky×1），双窗同值，39 个有街景关的容量/公式/mix **0 issue**；R4-P1 → R162 双窗 **14/0** 且新截图是真 Battle HUD+Z_01+耙（本席目检）；R4-01..03 主线段由机制席另行复核（本席只重建/Core 复跑，未另做 harness）。

其余本席 fresh 实跑均绿：build 0/0 warning/error；Core **1846/0/0**；capability current；CoordinateGate 187 files PASS；LevelIdGate 168 files PASS；validate-data `levels=50 … crossIssues=0`；1-1 selftest **239/0**；45 个探针进程 exit0（另有 R129 两窗 exit1）。

**整体仍不通过**：除 R5-D1 外，机制席本轮 R5-01..03（烧着气球仍 IsAlive / DYING 被 IsAlive 过滤 / 300-tick BURNED 呈示不全）与 F-08、N-02 等仍未关闭（不是本席结论，见其报告）。

## 1. 本轮方法（相对前四轮的新方法）

1. **golden 控制变量（新）**：`git archive d69c54f` 到 `work/r5data-wt-d69c54f`（仅工作区副本），junction 生产 `assets_local`，构建后跑 `tools/save_golden/run-save-golden.ps1` → **30/0**；再只改该副本 `src/Data/Levels/1-10.json` 的 `intro.streetZombies.capacity=18`，重建 → **与 HEAD 完全相同的 16 个字段失败**。这把“R4-D2 数据对不对”和“golden 为何红”分开。
2. **`--golden-only` 单 case 顺序实验**：同一提交上只跑 1-8-chooser-six 时，HEAD 与 d69c54f 都失败（behavior 711031…，manifest 期望 5ab5df…）；完整 manifest 在 d69c54f 30/0。即 golden 期望本身依赖“按 manifest 顺序先跑完前面的 case”（顺序/状态耦合，本席未定位内部状态），所以不能把单 case 重录当修复。
3. **全 40 关 × 双窗重跑（新 tag）**：自写 `work/r5data-preview-run.ps1`，每关独立 APPDATA/profile，`LevelScene.tscn --level=<id> --seed=20261213 --screenshot …`，800×600 与 1280×720-Wide 各 40 次（80 进程，exec 0 失败）；自写 `work/r5data-audit.mjs` 直接读 `CutScene.cpp` 规则与 fresh `run.log` 的 candidateCounts/actors 复算，不读旧日志。
4. **全 50 关数据独立复算**：直接从 `Zombie.cpp` `gZombieDefs`、`Challenge.h` `gZombieWaves`/`gZombieAllowedLevels`、`Board.cpp:600-797`、`Challenge.cpp:1465-1484` 重算，既不读上一轮脚本，也不信旧结论。
5. **首次真正跑 R129 池预览探针两窗**，并用 d69c54f 控制副本跑同一探针作对照。
6. **fresh 探针回归**：24 个场景/模式共 47 个进程（46 在 suite + R129_43 单跑；除 R129 两窗外全部 exit0），新 tag 前缀 `r5data_*`，独立 APPDATA。

## 2. 本轮新发现

### R5-D1（FAIL，新；golden 门禁回归，[S]+[P]）R4-D2 改后 golden-manifest 期望失效：30/30 → 30 case/16 field fail

**实测 [P]**（fresh 输出；`work/r5data-golden-stdout.log` / `r5data-golden-stderr.log` / `r5data-save-golden.log`）：

```text
GOLDEN SAVE SUMMARY pass=30 fail=16
GOLDEN SAVE FAIL id=1-10-battle-r99-head      field=PlantDigest,EventCount,EventDigest,RngStateHash,StateDigest,BehaviorHash
GOLDEN SAVE FAIL id=1-8-chooser-six-r99-head  field=EventDigest,StateDigest,BehaviorHash
GOLDEN SAVE FAIL id=2-1-chooser-six-r99-head  field=EventDigest,StateDigest,BehaviorHash
GOLDEN SAVE FAIL id=2-10-battle-r99-head      field=PlantDigest,EventDigest,StateDigest,BehaviorHash
```

- `pass=30` 是完成回放的 case 数；`fail=16` 是字段级不匹配数，exit=1。具体：1-10 EventCount **19→33**（+14），RngStateHash `F5350ED0556F0DED`→`F5334FD0556C1660`；其余见上。
- 4 case 位于 `tests/fixtures/saves/golden-manifest.json:2802,2872,2946,3020`（基线 802fc35 的 r99 head 快照）；`src/Dev/SaveGoldenProbe.cs:466-630` 用 ActorSnapshot/事件/RNG 等现场值重算 digest。
- **控制 [P]**：`work/r5data-wt-d69c54f-golden2.log` → `GOLDEN SAVE SUMMARY pass=30 fail=0`（d69c54f，复制版正常）。仅把副本 `1-10.json` 的 streetZombies 加上 `"capacity": 18`（与 HEAD `1-10.json:437` 同一行；不动其它文件）重建后 `work/r5data-wt-d69c54f-golden-cap110.log` → `pass=30 fail=16`，失败 id/字段与 HEAD **逐项相同**。
- 机理（源侧，不是产品错）：`CutScene.cpp:555-569` 的 Adventure MiniBoss 容量 18 使 1-10 的预览由 8→15 只（+7 actor、+14 个 ActorEvents），所以 1-10 的 EventCount/RNG/StateDigest 变；manifest 顺序在 1-10 之后的 3 个 case 也全部 digest 变化（后面 3 个本身数据未改）。
- **附带观察 [P]**：`--golden-only=1-8-chooser-six-r99-head` 在 HEAD 和 d69c54f 都失败（`work/r5data-save-golden-only4.log`、`work/r5data-wt-d69c54f-golden-single.log`）：golden 的 expected 是“整个 manifest 顺序跑”的结果，存在跨 case 顺序依赖（原因未定位）。所以只对单 case `--golden-record` 重录不能盲目当修复；至少要按完整 manifest 重新审计 4 个 case 的 diff（源证据是 R4-D2），并考虑让 golden 每 case 隔离/去顺序依赖。
- **修法方向（本席未改）**：按 `golden-manifest.json` 的 updateRule（不得无审计改 hash），对 4 个 case 的期望按“capacity 18 的 1-10 预览”审计后 `--golden-record` 全量重录/合并；或先修 golden 的顺序隔离再逐 case 重录。任何绿色申报必须重新实跑 `run-save-golden.ps1` 到 30/0。本轮 maker 在 `docs/R4D2_STREET_PREVIEW_CAPACITY.md:64` 自己写了“本轮没有重跑其余旧 R-probe/golden”，所以这并不意外，但它是 DoD（FIDELITY_GATES §5）里明列的 30/30 门禁。

### R5-D2（探针级 FAIL，非新数据错；首次实跑暴露，[P]）R129 池预览探针仍 exit1（363/41，双窗同）

- 命令：`r142-chooser-rerun.ps1 -Tag r5data_r129_{43,169} -Scene res://src/Dev/R129PoolPreviewProbe.tscn`；两窗都是 `R129 SUMMARY … pass=363 fail=41`（`runs/r5data_r129_43/run.log`、`runs/r5data_r129_169/run.log`）。
- 失败构成（43；169 同类）：`3-10` 20 个、`3-5` 19 个、`3-4` 2 个。
  - 3-5/3-10：`chooser real+interactive+english detail=display=Windows phase=LawnLay ui=None` + 随后 14/16 个 actor 的可见像素全 0 + union 0 + close/reopen。根因：`src/Dev/R129PoolPreviewProbe.cs:430-431` 把 `3-*` 一律 `chooser:true`，`:287-289` 要求 Chooser/Interactive；但 3-5（LittleTrouble）与 3-10（MiniBoss conveyor）是传送带无 chooser 关（`seedBank.mode=conveyor`），`rt.SeekTo(IntroEndTick); AdvanceChooserForTest(300)` 后已在 LawnLay、预览 actor 已不显示。
  - 3-4：`no preview silhouette touches viewport edge` 的某一个 actor `boundaryHits=6`（43 才有；169 无），其余 3-4 断言通过。未进一步定性（疑似掩膜噪声/真实边缘小差异，未证）。
- 重要正例：`3-10 plan mix is the source-rule snapshot count=16 mix=[Z_13x1,Z_01x7,Z_02x3,Z_03x2,Z_11x1,Z_15x1,Z_12x1]` 等 data/plan 断言通过；也就是**数据/mix 本身对**，失败在探针的 chooser/像素假设。
- 对照：d69c54f 控制副本跑 R129 → 在 3-1 `Z_11` 缺 VisualSpecs 处 `KeyNotFoundException`（`work/r5data-ctrl-r129.log`，15 pass/2 fail 后异常），说明本轮新增的 `Z_11` VisualSpecs 只是让探针能跑到后面；它自 r140 的 3-5/3-10 传送带化后没有可用的全绿记录。
- 结论：**不当作新预览产品 bug**（1-10/3-10 的 fresh 预览日志全对，见 §6）；但它仍是事实上的失败探针，不能把 maker 的“R129 期望已同步”当已验通过，建议 lead 要求后继修探针（3-5/3-10 的 chooser 断言特判其无 chooser 语义，用合法的前缀状态做像素测量）后重跑。

## 3. R4 修复复核（本席数据/预览范围）

### 3.1 R4-D2（1-10 / 3-10 street preview capacity 18）— 数据/预览 PASS；golden 期望 FAIL（R5-D1）

- 数据：`1-10.json:437` 与 `3-10.json:569` 的 `intro.streetZombies.capacity` 均为 18；`LevelDefinition.cs:1091` 默认 10。全 39 个有街景关（2-5 Whack 无 streetZombies）逐关容量规则（10 默认；3-5=15；1-10/2-10/3-10/4-10=18）`STREET_CAPACITY issues=0`。
- fresh 800×600 与 1280×720-Wide 的 run.log（同 seed 20261213，独立 profile）：

| 关 | candidates/candidateCounts | 期望（CutScene.cpp 555-589） | fresh 实际（两窗同值） |
|---|---|---|---|
| 1-10 | 129 = [0:49,2:41,3:18,4:21] | 15 = Z_01×6,Z_02×5,Z_05×2,Z_03×2 | **15**，同 mix ✓ |
| 3-10 | 199 = [0:84,2:36,4:29,11:22,12:17,14:11] | 16 = Z_01×7,Z_02×3,Z_03×2,Z_13×1,Z_15×1,Z_11×1,Z_12×1 | **16**，同 mix ✓ |
| 2-10 正对照 | 115 = [0:60,2:26,6:16,7:5,8:8] | 17 | **17** ✓ |
| 3-5 正对照 | 160 = [0:74,2:49,7:12,11:25] | 14 | **14** ✓ |
| 4-10 正对照 | 122 = [0:54,2:29,4:16,15:5,16:6,17:7,18:5] | 18 | **18** ✓ |

- 关键 fresh 行：`runs/r5data_prev_110_43/run.log`：`LEVEL street preview actors=15 … types=[Z_01x6(c=49),Z_02x5(c=41),Z_05x2(c=18),Z_03x2(c=21)]`；`…prev_310_43`：`actors=16 … [Z_13x1(c=17),Z_01x7(c=84),Z_02x3(c=36),Z_03x2(c=29),Z_11x1(c=0),Z_12x1(c=22),Z_14x0(c=0),Z_15x1(c=11)]`；对应 169 日志行完全相同。
- 全 40 关双窗 sweep 见 §6（0 issue）。

### 3.2 R4-D1（RAKE 排除 Bobsled-with-sled）— R163 双窗 9/0 PASS（方法级）

- `R163RakeBobsledProbe` fresh：`runs/r5data_r163_{43,169}/run.log` 末行 `R163 RAKE BOBSLED SUMMARY pass=9 fail=0 seed=20261213`。9 条内含：leader 真形状（Phase=Walking、EffectedByDamage(Ground)=true、body −50..275、flag=true）经真 `LevelRuntime.FindRakeZombie` 返回 null；同形状 flag=false 旧 bug 返回 handle 7（灵敏度）；follower null；混合列表只返回 normal 9；sled 后 flag=false 可再命中；bridge SnapshotActors 填充 flag 并仅在 flag 变化时失效缓存；真实 state snapshot 排除。
- 边界同前轮：合成快照 + 反射 + 对真实 ActorInstance 字段的 live state 接线，**不是** 3-6/3-7/3-9/3-10 的自然 Zomboni 冰道→Bobsled→耙 整段真窗。该限制保留在 §8。

### 3.3 R4-P1（R162 stale 截图）— PASS（双窗 14/0 + 目检）

- `runs/r5data_r162_43/run.log` / `…_169/…`：`R162 ORDINARY RAKE SUMMARY … pass=14 fail=0`。新增 `row-attracted Z_01 walks into view at x<=650 … detail=approach=945 nearX=649.8993 phase=27` 与 `capture ordinary 1-1 RAKE wave attract frame` PASS。
- 本席目检 `runs/r5data_r162_43/r5data_r162_43_ordinary_rake_wave_attract.png`：真实 Battle（顶栏阳光 150/两张卡/Menu、Level 1-1、进度条、草地 row2 上 Z_01 与黄色柄的耙）而非 Intro 裸土。

### 3.4 R4-01 / R4-02 / R4-03 — 仅本席 rebuild/Core 复核（不冒充本席 harness）

- fresh `dotnet test`：**1846 passed / 0 failed / 0 skipped**（含 `W4BurnDieNoLootBobsledR164Tests` 6 条与 `StreetPreviewCapacityR141Tests` 等）。主线段（300-tick burned、DieNoLoot 停声/BobsledDie、MC 雪橇右移）的独立 harness 由机制席本轮完成（其报告 §2.1-2.3）。本席未另跑真窗火/魅惑交互；见 §8。

## 4. 机械门禁（本席 fresh 实跑）

| 门禁 | 实测 | 日志（work/ 下） |
|---|---|---|
| `dotnet build PVZGodotZP.csproj --nologo -v q` | exit0；0 warning / 0 error（4.05s） | `r5data-build.log` |
| `dotnet test tests/PVZGodotZP.Core.Tests/… --nologo -v q` | exit0；**1846 passed / 0 failed / 0 skipped**（14s） | `r5data-core-full.log` |
| `dotnet run --project tools/capabilities/CapabilityReport.csproj -- --check` | exit0；`capability report is current` | `r5data-capability.log` |
| `tools/fidelity/CoordinateGate.ps1` | exit0；PASS 187 files | `r5data-coordinate-gate.log` |
| `tools/fidelity/LevelIdGate.ps1` | exit0；PASS 168 files | `r5data-levelid-gate.log` |
| Godot `--headless -- --validate-data`（隔离 APPDATA） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `r5data-validate-data.log` |
| `LevelScene.tscn --level=1-1 --selftest --mute`（headless） | exit0；**239 pass / 0 fail** | `r5data-selftest.log` |
| `tools/save_golden/run-save-golden.ps1 -GodotBin …` | **exit1；pass=30 fail=16 → R5-D1** | `r5data-save-golden.log`、`r5data-golden-stdout.log`、`r5data-golden-stderr.log` |

（首次 golden 调用因该 pwsh 进程未带 `PVZ_EN_DIR/CN_DIR` 被脚本拒绝，随后带 env 重跑；非产品失败。）

## 5. 全 50 关 / 全部可路由 40 关数据审计（独立复算）

`work/r5data-audit.mjs` 从 C++ 源重算，结果在 `work/r5data-audit-43.log` 与 `r5data-audit-169.log`：

- **50 个 JSON 全部可解析**；`index` 1..50、`id=area-sub`、area/sub 一致：**0 issue**；schema v2×9 / v3×41；`capabilities.levelScene` true×40 / false×1 / 缺省×9；可路由 **40**（1-1..4-10）；`nextLevel` dangling 0；reward seed 未解析 0。
- 波数：全 50 关 `waves.count` 对 `gZombieWaves` **0 diff**。
- **W4 10 关 first-time 预算**：按 `Board.cpp:600-797` + `Zombie.cpp gZombieDefs` 重算 160 波全部字段（index/isFlag/basePoints/plainNormals/pointsAfterFlag/pointMultiplier/pointsAfterMultiplier/introZombie/forcedZombies/missingZombies/pointsAfterMissing/spendBudget）：**0 diff**。4-10 ×3、最终 missing 等包含在内。
- **W4 chooser 池**（4-1..4-4,4-6..4-9 共 8 关）：前缀公式逐项一致，**0 diff**，均 required6；4-5 locked（1 张 CHERRY_BOMB）、4-10 conveyor 无池。
- **奖励链**：4-1 PLANTERN → 4-2 CACTUS → 4-3 BLOVER → 4-4 taco → 4-5 SPLIT_PEA → 4-6 STARFRUIT → 4-7 PUMPKIN → 4-8 MAGNET_SHROOM → 4-9 note4(seeds 空；kind 类型由前轮证据) → 4-10 CABBAGE_PULT → next 5-1：与源特殊表一致。
- **特殊关**：1-5 wallnut_bowling/conveyor、1-10 conveyor、2-5 whack_a_zombie/locked cap3、2-10 conveyor、3-5 little_trouble/conveyor cap10、3-10 conveyor、4-5 scary_potter/locked cap1、4-10 conveyor —— 全部存在且无普通 chooser；4-5 stages pots **[15,20,25]**，disabledColumns [[0..5],[0..4],[0..3]]，leafDisguises [0,2,3]；4-10 conveyor pool 8 项权重 LILY_PAD25, SEA_SHROOM10, MAGNET_SHROOM5, BLOVER5, CACTUS15, STARFRUIT25, SPLIT_PEA5, PUMPKIN10 对 `Challenge.cpp:1465-1484` 0 diff；startCountdownTicks=200、slotCapacity=10、initialCards=[]、waves.firstCountdown=200、firstCountdownReplay=200、conveyorMode=weighted_pool。
- **allowedZombies 对原表**：W4 10 关 0 diff；全 50 关仍有 7 条 **既有**（非本轮新增）差异：2-5 缺 POLE_VAULTING/NEWSPAPER（Whack 专用表）、2-8/2-9/2-10 缺 BACKUP_DANCER（Dancer 生成型而非 allowed）、5-8/5-9/5-10 缺 IMP（未迁移）。不算通过，也不把它们当本轮回归。

## 6. 全 40 可路由关街道预览 — fresh 双窗（80 进程）

- 方法见 §1.3；每关 800×600 与 1280×720(-Wide) 各 1 个真实 `LevelScene` 进程，新 tag `r5data_prev_<a><s>_43` / `r5data_prevw_<a><s>_169`。
- **80/80 进程 exit=0、timedOut=False**（meta 逐关检查；记录在 `work/r5data-prev-summary-{43,169}.txt`、`work/r5data-preview-run-{43,169}.log`）。
- 39 个有街道预览的关（2-5 Whack 无街道预览；`r5data_prev_25_43/run.log` 的 `LEVEL street preview` 出现 0 次）在 `work/r5data-audit.mjs` 中按 `CutScene.cpp:555-589` 重新算 count/mix：**PREVIEW_43 issues=0 / PREVIEW_169 issues=0**（含 capacity、Ducky forced 1、candidate 总数、per-type clamp、mix 和 actors 数）。
- 两窗之间：40 关的 `LEVEL street preview layout` 与 `actors=` 行逐字相等（另有独立比较 0 diff）；所有关的 screenshots 存在（80 张）。
- 各关首轮（默认 seed）预览 count：`1-1 5; 1-2 10; 1-3 9; 1-4 9; 1-5 9; 1-6 9; 1-7 8; 1-8 9; 1-9 9; 1-10 15; 2-1 9; 2-2 9; 2-3 9; 2-4 9; 2-5 —(no street); 2-6 9; 2-7 10; 2-8 9; 2-9 10; 2-10 17; 3-1 10; 3-2 12; 3-3 9; 3-4 12; 3-5 14; 3-6 11; 3-7 11; 3-8 9; 3-9 11; 3-10 16; 4-1 10; 4-2 11; 4-3 10; 4-4 10; 4-5 9; 4-6 10; 4-7 11; 4-8 10; 4-9 11; 4-10 18`。
- 限制：仅验证“载入→街道预览停留帧”的 roster/count/mix/布局（screenshot 存在）；**未**在本轮逐关做 chooser 选卡/确认/受击/取消/预览交互；2-5 无预览属正常。

## 7. fresh 探针回归（新 tag；除 R129 两窗外均 exit0）

| probe | 800×600 | 1280×720 wide | 备注 |
|---|---:|---:|---|
| R163RakeBobsledProbe | 9/0 | 9/0 | R4-D1；方法级 |
| R162OrdinaryRakeProbe | 14/0 | 14/0 | R4-P1；新截图已目检 |
| R160World4YetiReplayProbe | 47/0 | 47/0 | 4-10 replay/Yeti |
| R146VasebreakerProbe | 54/0 | 54/0 | 4-5 三阶段/RAKE/奖励 |
| R161RakeProbe | 33/0 | 33/0 | 4-5 RAKE 精确时序/像素 |
| R159World4Level410Probe | 57/0 | 57/0 | 首轮 4-10 天气/传送带专项 |
| R151SplitStarDiggerProbe | 60/0 | 60/0 | SplitPea/Starfruit/Digger |
| R140PoolConveyorProbe | 12/0 | 12/0 | 旧 3-10 传送带 |
| R150TacoEndToEndProbe | 34/0 | 34/0 | 4-4 taco→4-5 E2E |
| R132KeyRewardProbe | 58/0 | 58/0 | 3-4 车钥匙链 |
| R132LittleTroubleProbe | 65/0 | 65/0 | 3-5 特殊关 |
| R127ThreepeaterPreviewEdgeProbe | 189/0 | 189/0 | 三线/旧预览 |
| R141FogProbe | 67/0 | 67/0 | fog |
| R156BowlingLayerProbe | 33/0 | 33/0 | 保龄球层 |
| PreviewRngR45Probe | 80 checks/0 fail | 80 checks/0 fail | 7 seeds 1-1..1-10，661 previews |
| R141AudioProbe | 67/0 | 67/0 | `--mute`；只 CueLog/状态，不是真听 |
| R115SeedPacketVisualProbe | 7/0 | 7/0 | − |
| R113LevelFeelProbe -Mode dave | 18/0 | 18/0 | 字幕 |
| R137StoreWideProbe -Mode wide | — | 61/0 | 仅宽屏 |
| R144CactusProbe | 41/0 | 41/0 | − |
| R147BloverBalloonProbe | 87/0 | 87/0 | − |
| R153PumpkinProbe | 51/0 | 51/0 | − |
| R155PogoMagnetProbe | 29/0 | 29/0 | − |
| **R129PoolPreviewProbe** | **363/41 exit1** | **363/41 exit1** | R5-D2；探针 stale（非新数据错） |

日志：`D:/all/项目/DSH工作区/runs/r5data_<name>_{43,169}/run.log`；汇总 `work/r5data-probes-summary.txt`、`work/r5data-probes43-summary.txt`。

## 8. 仍未证 / 不能算 PASS

1. **4-10 完整自然 E2E**：未从第 0 波自然打到 20/30 波 → FINAL_SEED_PACKET → CABBAGE_PULT 奖励 → Level41 / 5-1；R159/R160 只做专项 tick 窗口/手动 SpawnWave(15)。4-9 note4→4-10 全文字链也未本轮 E2E。
2. **Won / house-entry / FLASH_3**：11000ms `ZOMBIES_WON→FLASH_3`、Award 后天气/雨、BattleTick 首 tick 的 `UpdateGame/waves/conveyor` 晚 1 tick（F-08，机制席仍报 FAIL）、time-stop 冻雨、paused-for-gamepause 存档恢复均未新测。
3. **midlevel 续局**：stormy/rain counter、conveyor 剩余、pause Foley、KilledYeti/mSawYeti 的 save/resume 真窗未做；机制席 §4.3 对前轮“mKilledYeti 不进 snapshot”推断有保留（本席未独立验证）。
4. **4-10 重玩真实可达性**：40 路由中没有 `finishesAdventure=true`（5-10 未路由）；`AdventureFinished=true` 的 R160 证据是 fixture profile。
5. **R4-01..03 真窗交互**：本席未做 Cherry/Jalapeno/Doom 对无头僵尸的真实 LevelScene 交互；R4-01 只 Core/机制席 harness；R163 非自然 Zomboni→Bobsled→耙；Dancer 组 stop 未动态断言；普通死亡时 Digger/Jack 停声时序残项、烧着/濒死被 IsAlive 过滤与 BURNED 呈示等由机制席 R5-01..03 另行报告。
6. **W4 新角色×全植物矩阵**：Yeti×植物（Cactus/Starfruit/SplitPea、Magnet 等）、催眠/冰/土豆雷/Chomper/火对 Yeti、4-10 coin 掉落路径均未本席实测。
7. **全 40 预览交互**：只到 preview hold 帧；未逐关点选/确认/悬停/预览僵尸受击/死亡/预览音乐等；R129 的 41 个失败未修。
8. **旧 W1–W3 全回归未跑**：未重跑 R122 全套、R139Health、R116 系列、R118 等；ALLOWED 的 7 条 legacy 差异仍在；5-1..5-10 未迁移，不作可玩/预览通过。
9. **环境**：只 en、HD off、非全屏、800×600 与 1280×720（visible 1066×600）；未测 1920×1080、全屏、zh-Hans、HD+宽屏组合；runner 全 `--mute`，音频仅 CueLog/状态；未新反编译 1.0.0.1051（`[O]` 未重证）。
10. **R5-D1 golden FAIL 本身**：在期望按源重录/重跑 30/0 前，DoD 不满足；R5-D2 R129 探针仍 exit1。

## 9. 证据索引（本席本轮新建，根 D:/all/项目/DSH工作区）

- 机械：`work/r5data-{build,core-full,capability,coordinate-gate,levelid-gate,validate-data,selftest}.log`。
- golden：`work/r5data-save-golden.log`、`r5data-golden-wrapper.log`、`r5data-golden-stdout.log`、`r5data-golden-stderr.log`；控制：`work/r5data-wt-d69c54f/`（git archive 副本 + assets junction）、`r5data-wt-d69c54f-build.log`、`r5data-wt-d69c54f-golden2.log`、`r5data-wt-d69c54f-golden-cap110.log`、`r5data-wt-d69c54f-golden-single.log`、`r5data-save-golden-only4.log`。
- 数据/预览：`work/r5data-audit.mjs` + `r5data-audit-43.log`/`r5data-audit-169.log`；`work/r5data-preview-run.ps1`、`r5data-preview-run-43.log`、`r5data-preview-run-169.log`、`r5data-prev-summary-43.txt`/`-169.txt`；80 个 `runs/r5data_prev_*_43`/`r5data_prevw_*_169`（含 run.log + PNG）。
- 关键预览行：`runs/r5data_prev_110_43/run.log`（15）、`runs/r5data_prevw_110_169/run.log`（15）、`runs/r5data_prev_310_43/run.log`（16）、`runs/r5data_prevw_310_169/run.log`（16）、`runs/r5data_prev_210_43/run.log`（17）、`runs/r5data_prev_410_43/run.log`（18）、`runs/r5data_prev_35_43/run.log`（14）。
- 探针：`work/r5data-probes.ps1`、`work/r5data-probes43.ps1`、`r5data-probes-summary.txt`、`r5data-probes43-summary.txt`；`runs/r5data_<probe>_{43,169}/run.log`（R163/R162/R160/R146/R161/R159/R151/R140/R150/R132k/R132lt/R127/R141fog/R156/R144/R147/R153/R155/R141audio/pr45/R115/r113dave/r137storew）。
- R129：`runs/r5data_r129_43/run.log`、`runs/r5data_r129_169/run.log`、`work/r5data-ctrl-r129.log`。
- R4-P1 图：`runs/r5data_r162_43/r5data_r162_43_ordinary_rake_wave_attract.png`。
- 源码锚点：`src/Data/Levels/1-10.json:437`、`3-10.json:569`；`tests/fixtures/saves/golden-manifest.json:2802,2872,2946,3020`；`src/Dev/SaveGoldenProbe.cs:466-630`；`src/Dev/R129PoolPreviewProbe.cs:287-289,430-431`；`src/Dev/R163RakeBobsledProbe.cs`；`src/Dev/R162OrdinaryRakeProbe.cs:172-195`；`[S] CutScene.cpp:555-569`、`Board.cpp:600-797`、`Challenge.h gZombieWaves/gZombieAllowedLevels`、`Challenge.cpp:1465-1484`、`Zombie.cpp:7484-7524,8712-8730,4147-4154`、`GridItem.cpp:592-611`。
- 相关必读：`docs/FIDELITY_GATES.md`、`docs/USER_BUG_LEDGER_W1_W3.md`、`docs/INDEPENDENT_REVIEW{,2,3,4}_{DATA,MECHANISM,VISUAL}_R141.md`、`docs/W4_REVIEW4_BURN_DIENOOT_BOBSLED_R164.md`、`docs/R4D2_STREET_PREVIEW_CAPACITY.md`、`docs/W4_LEVEL410_R141.md`、`docs/W4_YETI_REPLAY_R160.md`、`docs/DIGGER_TUNNEL_PARTICLE_R152.md`、`docs/DIGGER_YETI_REVIEW3_R153.md`、`docs/VASEBREAKER_R141.md`、`docs/FOG_R141.md`、`docs/SPLITSTAR_DIGGER_REVIEW_FIX_R151.md`；本轮并行报告 `docs/INDEPENDENT_REVIEW5_MECHANISM_R141.md`。
