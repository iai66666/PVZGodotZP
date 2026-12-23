# W4 独立验证 #6 — 完整性 / 数据 / 交互 / 预览派（R141）

> 代理：`w4-review6-data`（fresh、只读；未改 production/test、未 commit；本文件是本席唯一新增产物）。
> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`。
> 受审快照：`D:/all/项目/PVZGodotZP`，HEAD=`67f53c81a77980c37023f11b5c2234feadfe7963`（`67f53c8`，第五轮 review 修复后）；开始时 `git status --short` 为空；落报告时/后另有并行机制、视觉席的未跟踪报告，不是本席产物。
> 时间：2026-12-24 03:12–03:35 +08:00。
> 口径：`[S]`=本地 `D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`；`[P]`=本席本轮实跑/独立复算；本席未运行 1.0.0.1051 exe，未新做 `[O]` 反编译。未标来源的“源码”均指 `[S]`。
> 证据根：`D:/all/项目/DSH工作区`（下列 `work/…`、`runs/…` 相对此根；仓库内文件相对 `D:/all/项目/PVZGodotZP`）。

## 0. 结论（先给 lead）

**FAIL（数据/预览/门禁维度点名的五轮修项全部通过；但 R6-D1 残项未闭，另有前轮机制 FAIL 未修，不能签 PASS）。**

1. **golden 已恢复 30/0（R5-D1 关闭）**：fresh `GOLDEN SAVE SUMMARY pass=30 fail=0`、exit0、42758 ms；对 9cfb5fb→HEAD 的 manifest 做独立 JSON 递归 diff：**恰好 16 个字段/4 个 case，全部是 `expected`**（1-10-battle 6 字段、1-8-chooser-six 3、2-1-chooser-six 3、2-10-battle 4）；其余 26 case 与所有非 expected 字段逐字未改。fresh 4 case 的 PASS 输出与新期望的 eventCount/rngStateHash/behaviorHash 一致（digests 由同一 golden runner 30 个 PASS 覆盖）。
2. **R129 / R160 / R161 三个探针修复全部 fresh 通过**：R129 双窗 **404/0 exit0**（3-5 改走 Intro conveyor：14 actors tick7000 camera380；3-10 16 actors tick4500）；R160 双窗默认 seed **47/0**、seed424243 双窗 **47/0**（预览 default 19 / new 18 均等于源 per-type clamp 公式和）；R161 默认非HD双窗 **33/0**、HD+seed424243 双窗 **33/0**（HD f20→f40 直接 masked pair diff=577>0）。
3. **全 40 关预览 fresh 双窗 + 全 50 关数据**：80 个真实窗口进程全 exit0（800×600、1280×720 -Wide 各 40）；39 个有街景关的 count/mix 独立复算 **PREVIEW_43 issues=0 / PREVIEW_169 issues=0**，两窗 `layout`/`actors` 行 **0 diff**，80 张 PNG；全 50 关身份/路由/波数、W4 160 波预算、chooser 池、奖励链、special、street capacity 全部 0 diff（仅 7 条 legacy allowed 差异保留，不是本轮新增）。53 个 fresh 回归探针进程全 exit0/fail0。
4. **R6-D1（仍开，制作方已自列，非隐藏新问题；[S]+[P]）R5-02 的 mower puff 分支仍缺源调用**：源 `Zombie.cpp:8586-8616` 在 puff 分支内还调用 `DropHead(0)/DropArm(0)/DropHelm(0)/DropShield(0)` 并 `AddPvzpParticle(MOWER_CLOUD)`；端口 `LevelRuntime.Mowers.cs:385-398` 只 `OneShotReanim Puff` → `KillActorWithLoot`。我已用 work-only Core harness 实测：lethal normal Z_01 进 `Phase=Dying` 时 `HeadDropped=true, ArmDropped=false`，随后调 `ActorSimulation.DieWithLoot`（即 `KillActorWithLoot` 的同一路径）后 `ArmDropped` 仍 false、无新增 limb-drop 事件 ⇒ 源应掉的完整手臂在端口没有掉；`MOWER_CLOUD` 亦未生成（源 `Zombie.cpp:8605`，端口 `particles.json` 无此项，而本地 research 有 `en/compiled/particles/MowerCloud.xml.compiled`）。作者在 `docs/W4_REVIEW5_BURN_R165.md:51-54` 已承认两项；按 FIDELITY_GATES §0.7/§4/§5 仍是可复现差异，不能算 PASS。

并行机制席 `docs/INDEPENDENT_REVIEW6_MECHANISM_R141.md` §0 另列 **R6-01（alive Digger mower puff）/R6-02（mower 目标门）/F-08/N-02** 为 FAIL；本席没有复跑它那两个新的工作区真窗探针，**不把其结论冒充本席实测**，但这些同样是整体不能 PASS 的未闭项。

## 1. 本席 fresh 实跑了什么

| 门禁 | 本轮实测 | 日志 |
|---|---|---|
| 基线 | HEAD=67f53c8…；开始时 `git status --porcelain` 0 行 | 本会话 |
| `dotnet build PVZGodotZP.csproj --nologo -v q` | exit0；**0 errors / 105 warnings**（存量） | `work/r6data-build.log` |
| Core 全量 `dotnet test …Core.Tests.csproj --nologo -v q` | exit0；**1851 passed / 0 failed / 0 skipped** | `work/r6data-core-full.log` |
| capability `--check` | exit0；`capability report is current` | `work/r6data-capability.log` |
| CoordinateGate / LevelIdGate | exit0；PASS **187 files** / PASS **168 files** | `work/r6data-{coordinate,levelid}-gate.log` |
| Godot headless `--validate-data`（隔离 APPDATA/env） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `work/r6data-validate-data.log` |
| 1-1 selftest（隔离 APPDATA，auto_collect=false） | exit0；**passes=239 failures=0** | `work/r6data-selftest.log` |
| `tools/save_golden/run-save-golden.ps1` | exit0；**pass=30 fail=0** | `work/r6data-save-golden.log`、`work/r6data-golden-stdout.log` |

### 1.1 相对前五轮的新/独立方法

- 每条探针都用**新 tag `r6data_*`**、runner 每个 tag 独立 APPDATA/profile，`-NoBuild`；40 关预览 80 进程也是新 profile（每关 fresh 全解锁 profile）与新日志，不引用旧轮 PASS 行。
- golden 不是只看 exit0：另写 `work/r6data-golden-audit.mjs`，以 `git show 9cfb5fb:tests/fixtures/saves/golden-manifest.json` 与 HEAD 递归 diff；再解析 fresh `r6data-golden-stdout.log` 的 30 条 PASS 行核对。
- R160/R161 在默认 seed 之外新跑 **seed=424243**（R161 加 **HD**），复现/关闭第五轮“默认 seed 巧合”“HD 像素计数巧合”两个假阳性。
- R164 新探针双窗 33/0 作为本轮 fresh 状态/呈示证据（本席不是机制席，不替代其逐条源码结论）。
- 对 R5-02 新 mower puff 分支自写 work-only Core harness（`work/r6data-harness`），动态证明 dying Z_01 的未掉手臂在 `DieWithLoot` 后仍未被 drop（见 §4）。
- 源公式复算器 `work/r6data-audit.mjs` 以前轮数据席脚本为骨架（仅改 tag 前缀）但直接读 C++ 表、全部重算；本轮的独立增量是 fresh 80 进程日志 + 新 seed/HD + manifest diff + mower harness。

## 2. 第五轮修项复核（本席数据/预览范围）

### 2.1 R5-D1 golden 审计重录 — **PASS**

- `work/r6data-golden-audit.log` 原文：`TOTAL_DIFFS=16`，分布 `1-10-battle-r99-head expected.{plantDigest,eventCount,eventDigest,rngStateHash,stateDigest,behaviorHash}` 6；`1-8-chooser-six-r99-head expected.{eventDigest,stateDigest,behaviorHash}` 3；`2-1-chooser-six-r99-head` 同 3；`2-10-battle-r99-head expected.{plantDigest,eventDigest,stateDigest,behaviorHash}` 4。`NON_EXPECTED_EQUAL=true`、`CASE_COUNT old=30 new=30`。
- 关键值（fresh PASS）：1-10 `events=33 rng=F5334FD0556C1660 behavior=949724f2…180c3`；1-8 `behavior=d59ca3c7…9a7fa`；2-1 `behavior=d39aaf3c…19be5`；2-10 `events=35 rng=9F227235B539CBCA behavior=663a6e78…2a349`。与 `tests/fixtures/saves/golden-manifest.json:2802,2872,2946,3020` 的新 expected 逐字一致。
- 审计依据文档：`docs/W4_GOLDEN_RECORD_R141.md:1-11`（全量 30 case 按 manifest 顺序录制 actual；16 diff 全部由 1-10 新增 capacity=18 的预览 RNG 链引起；未改 payload/fixture/version/其它 26 case）。
- 未把 `--golden-only` 单 case 纳入 PASS；前轮已观察其顺序耦合（本轮未另跑）。全量 manifest 顺序 30/0 是 DoD 的依据。

### 2.2 R5-D2 R129 池预览探针 — **PASS**

- `runs/r6data_r129_43/run.log`：`R129 SUMMARY … pass=404 fail=0 seed=20261213 window=800x600 visible=800x600`；`runs/r6data_r129_169/run.log`：同 pass=404，`window=1280x720 visible=1066x600`；两次 exit0。
- 3-5：`preview real+conveyor-intro no-chooser+english detail=… phase=Intro chooser=False usesChooser=False conveyor=True ui=None tick=7000 camera=380.0 introEnd=8500`；`plan level=3-5 count=14 kinds=[Z_01,Z_02,Z_08,Z_11,Z_12] candidates=160/160`；14 个 actor 均有可见像素（非旧轮 ui=None 全 0）。
- 3-10：同 no-chooser Intro、tick=4500 camera=380.0 introEnd=6000；`plan count=16 kinds=7 candidates=199/199`；`close/reopen same preview` PASS `oldCount=16 newCount=16 sameSlots=True`。
- 3-4 Z_05：`visible pixels Z_05#7 detail=pixels=5795 bbox=(612,436)-(799,560) boundaryHits=6 rightHits=6`（43；169 同类）。新 `PreviewBoundaryAllowed`（`src/Dev/R129PoolPreviewProbe.cs:245-249,394`）仅对 Z_05 的**右缘杆尖**放宽 ≤16px（源允许其合法 col4）；其它 actor/其它三边仍要求 0，属探针自设假设的收敛，不是产品规则。
- 目检：`runs/r6data_r129_43/r6data_r129_43_3-5_chooser.png` 是真街景+14只预览；`runs/r6data_r129_169/r6data_r129_169_3-10_chooser.png` 是真街景+16只（含雪橇/潜水/海豚等）。
- 修改点：`src/Dev/R129PoolPreviewProbe.cs:169,245-249,364-368,466-467,479-490`（按 `SeedBank.Mode==chooser` 区分、3-5 `4500+daveShift`、jitter `JitterOffsetX/Y`、chooser状态/reopen断言）。

### 2.3 R5-P1 R160 Yeti replay preview seed 断言 — **PASS**

- 默认 seed：`runs/r6data_r160_43/run.log`、`…_169` 各 `R160 YETI REPLAY SUMMARY … pass=47 fail=0 seed=20261213`，exit0。
- seed 424243：`runs/r6data_s160_43/run.log`、`…_s160_169` 各 `pass=47 fail=0 seed=424243`，exit0。
- 日志原文（43）：default `detail=preview=19/18 formulaSum=19 entriesSum=19 totalCandidates=287 yeti=1 ducky=1 entries=[Z_01x6,Z_02x4,Z_03x3,Z_11x1,Z_16x1,Z_17x1,Z_18x1,Z_19x1,Z_20x1]`；seed424243 `preview=18/18 formulaSum=18 entriesSum=18 totalCandidates=303 … entries=[Z_01x6,Z_02x4,Z_03x2,Z_11x1,Z_16x1,Z_17x1,Z_18x1,Z_19x1,Z_20x1]`；169 相同。
- 源 `CutScene.cpp:560-590`：capacity=18、按 per-type `clamp(n*cap/total,1,n)`，**无全局凑满/封顶**；所以 default 19>18 合法，seed 变化→18 也合法。探针 `src/Dev/R160World4YetiReplayProbe.cs:232-250` 已改为逐 entry 对源公式，而不是写死 19。

### 2.4 R5-P2 R161 HD 动画判定 — **PASS**

- default seed、非HD：`runs/r6data_r161_43`、`runs/r6data_r161_169` 各 `pass=33 fail=0 seed=20261213`，exit0。
- HD+seed424243：`runs/r6data_h161_43`、`runs/r6data_h161_169` 各 `pass=33 fail=0 seed=424243`，exit0（runner 用 `-Hd`）。
- 169 日志：`maskPlace=1247 … maskedVsF0 f1=1160 f20=1245 f32=1245 f33=1245 f40=1245; maskedPairDiff f0→1=1160 1→20=1234 20→32=571 32→33=366 33→40=439 20→40=577`；43：`maskPlace=825 … 20→40=373`。即旧轮“f20 计数==f40 计数”仍出现（1245/1245）但同 mask 内直接逐像素差 577>0，动画确在动。fresh `Get-FileHash` f20/f40 的文件 SHA256 也不同（`C3F76403…` vs `2C599E09…`）。
- 修改：`src/Dev/R161RakeProbe.cs:151-172,394-404` 的 `MaskedPairDiff` 只算 `before→placed` footprint mask 内的 first-vs-second 像素不等，替换旧 count != count 启发式。

### 2.5 R5-01..03 / R5-V1..V3 的 fresh 证据（非本席最终归属）

- `runs/r6data_r164_43`、`runs/r6data_r164_169`：`R164 BURN SUMMARY … pass=33 fail=0 wide=False/True`，exit0。覆盖气球 burn、DYING RowBurn/AreaDamage/puff、burning black/health/limb particles/Dancer/盾臂/冰清；详见并行机制席报告。
- 本席只补充 §4 的 mower puff 残项动态 harness；未重新判定这些烧灼修项的所有机制/视觉细节。

## 3. 全 50 关数据 / 全 40 关预览（fresh 独立复算）

`work/r6data-audit-43.log` / `-169.log` 原文摘要：
- `IDENTITY issues=0 schema={"v2":9,"v3":41,"other":0} caps={"true":40,"false":1,"none":9} routed=40 nextBad=0 rewardBad=0`；`WAVE_COUNT_DIFFS 0`。
- `W4_BUDGET_DIFFS 0 wavesChecked=160`（4-1..4-10 首轮全预算逐字段对 `Board.cpp:600-797`+`gZombieDefs`）；`W4_CHOOSER_DIFFS 0`；`STREET_CAPACITY issues=0`（第25关15，10/20/30/40关18，其余10，2-5无街景）。
- 奖励链：4-1 PLANTERN→4-2 CACTUS→4-3 BLOVER→4-4 taco→4-5 SPLIT_PEA→4-6 STARFRUIT→4-7 PUMPKIN→4-8 MAGNET_SHROOM→4-9 note4(seeds空)→4-10 CABBAGE_PULT→5-1（与源特殊表一致）；`rewardBad=0`。
- 特殊关：1-5 wallnut_bowling/conveyor、1-10 conveyor、2-5 whack locked cap3、2-10 conveyor、3-5 little_trouble/conveyor、3-10 conveyor、4-5 scary_potter locked cap1、4-10 conveyor；4-5 stages pots `[15,20,25]`/disabled `[[0..5],[0..4],[0..3]]`/leaf `[0,2,3]`，4-10 conveyor 8 项权重逐项 0 diff（`LILY_PAD25,SEA_SHROOM10,MAGNET_SHROOM5,BLOVER5,CACTUS15,STARFRUIT25,SPLIT_PEA5,PUMPKIN10`），start=200/slotCap10/initial=[]/first=200/replay=200/mode=weighted_pool。
- `ALLOWED_DIFFS 7`（既有、非本轮新增）：2-5 缺 POLE_VAULTING/NEWSPAPER（Whack 表）、2-8/2-9/2-10 缺 BACKUP_DANCER（Dancer 生成）、5-8/5-9/5-10 缺 IMP（未迁移）。**不算通过**，仍列未证/差异。

**预览双窗 sweep**：`work/r6data-preview-run-43.log`、`-169.log`、`work/r6data-prev-summary-{43,169}.txt`、`work/r6data-prev-compare.mjs/.log`；各 40 关新进程 exit0/timedOut=False，共 **80 PNG**。`work/r6data-prev-compare.log`：`PREVIEW_LINE_DIFF=0 PRESENT=39 PNG=80 BAD=0`、`exit_ok=true`；`PREVIEW_43 issues=0`、`PREVIEW_169 issues=0`（39 个有街景关的 count/per-type clamps/candidate 总数/mix 全等）；2-5 无 street 预览（正常）。首轮 count 列表（43=169）：1-1 5;1-2 10;1-3 9;1-4 9;1-5 9;1-6 9;1-7 8;1-8 9;1-9 9;**1-10 15**;2-1..2-4 9;2-5 —;2-6 9;2-7 10;2-8 9;2-9 10;**2-10 17**;3-1 10;3-2 12;3-3 9;3-4 12;**3-5 14**;3-6 11;3-7 11;3-8 9;3-9 11;**3-10 16**;4-1 10;4-2 11;4-3 10;4-4 10;4-5 9;4-6 10;4-7 11;4-8 10;4-9 11;**4-10 18**。

**53 个 fresh 回归探针进程全 exit0 / fail0**（`work/r6data-probes-summary.txt`，逐 tag 日志 `runs/r6data_*/run.log`）：4-1..4-10 关卡探针（R143/R145/R148/R149/R146/R152/R154/R157/R158/R159）双窗；R151 60/0、R150 34/0、R132Key 58/0、R132LittleTrouble 65/0、R140 12/0、R127 189/0、R141Fog 67/0、R156 33/0、R144 41/0、R147 87/0、R153 51/0、R155 29/0、R162 14/0、R163 9/0 双窗；R141Audio 67/0、PreviewRng45 80/0、R115 7/0、R113 dave 18/0、R137 store wide 61/0（仅宽屏）。另 §2 的 R129/R160/R161/R164 fresh 日志不在该 summary 内。

## 4. 仍开问题 R6-D1（FAIL，制作方自列；[S]+[P]）

**R5-02 的 mower puff 分支漏了源 `DropHead/DropArm/DropHelm/DropShield` 与 `MOWER_CLOUD`。**

- 源 `Zombie.cpp:8586-8616`：`PHASE_ZOMBIE_DYING`/`PHASE_ZOMBIE_BURNED`（以及其它列出的状态）进入 `REANIM_PUFF` + `PARTICLE_MOWER_CLOUD` 分支；非 Pool 行还依次 `DropHead(0U); DropArm(0U); DropHelm(0U); DropShield(0U);` 再 `DieWithLoot()`。
- 端口 `src/Level/LevelRuntime.Mowers.cs:382-398`：只发 `Puff|anim_puff|12|0` OneShotReanim，然后 `combat.KillActorWithLoot(snapshot.Handle)`；`src/Level/ActorSceneBridge.cs:1619-1628` → `ActorSimulation.DieWithLoot`（`src/Actors/ActorSimulation.cs:1087-1107`）只 Stop sound/DieWithLoot/Drop Loot，**不调用任何 Drop***。
- **独立动态证据 [P]**（`work/r6data-harness/Program.cs`，仅引用构建好的 Core DLL，未改仓）：`Z_01` 经 `ActorSimulation.ApplyDamage(z,10000,DamageKind.Normal,host)` → `phase=Dying alive=False HeadDropped=True ArmDropped=False`；随后 `ActorSimulation.DieWithLoot(z,host)` → `ret=True remove=True phase=Dead ArmDropped=False`，`limbDropEvents before=1 after=1`（事件类型 `Spawned,Damaged,HeadDropped,Died`，无新增 ArmDropped 事件）。输出 `work/r6data-harness.log`。即**普通 Z_01 被普通伤害打死后还剩一条完整手臂**（`BodyHealth=0` 时仅 head 阈值触发、`ArmDropped` 仍 false），源 mower puff 会 `DropArm(0)` 掉臂+`FOLEY_LIMBS_POP`；端口不会。
- `MOWER_CLOUD`：源 `Zombie.cpp:8605` 的 `AddPvzpParticle(mPosX+110,mPosY,mRenderOrder+1,PARTICLE_MOWER_CLOUD)` 未生成；`src/Data/GameData/particles.json` 无 MowerCloud 项（grep 无 `MowerCloud`/`MOWER_CLOUD`）；本地 research 实际存在 `work/pvz_research/asset-pipeline/en/compiled/particles/MowerCloud.xml.compiled`（440B），并非没有原始资料。
- 可达性：DYING 或 300-tick BURNED 的僵尸被 running mower 碰到即可（普通对局；R164 的 `runs/r6data_r164_43/run.log` 已显示真实 mower puff `kills=2/3`、`removed=True immediate=True` 的路径；其测试只断言 Puff/移除/无 squash，未断言掉臂）。
- 作者已诚实自列：`docs/W4_REVIEW5_BURN_R165.md:51-54`（两条均列）。所以**不是你问的“没找到”型新发现，但按门禁它是未闭的可见差异**：修法需在 `Mowers.cs` 的 puff 分支按源顺序补 Drop*（非 Pool 行；DropHelm/DropShield 的现有逻辑）并补 MOWER_CLOUD（或明确走 blocked）；随后补 R164/真窗断言和全量重验。

## 5. 未证 / 不能算 PASS（本轮结束状态）

1. **F-08 / N-02**：第五轮机制席仍报 FAIL；本席核对 `git diff 80c5956..67f53c8 --stat` 未触及 `LevelRuntime.Advance.cs`/pause相关文件；并行第六轮机制报告已用真窗再次 FAIL。本席未自己复跑这两项。
2. **4-10 完整自然 E2E 未做**：未从第0波自然打到20/30波→FINAL_SEED_PACKET→CABBAGE_PULT→Award→5-1；R159/R160 都只是专项窗口/profile fixture/手动推进。**5-1..5-10 仍未迁移**（只路由 40 关），故“用户真实可达 Yeti 重玩/4-10 通关链”仍未 E2E。
3. **Won/FLASH_3、midlevel 续局**（stormy/rain counter、conveyor 剩余、pause Foley、KilledYeti 恢复）均未本轮真窗；沿用前轮未证，不因 Core 1851/0 算 PASS。
4. **W4 新角色×全植物互动矩阵**未全跑（我跑的是关卡/奖励/预览/RAKE/Vasebreaker 等现有探针）；Yeti×全部植物/冰/催眠/土豆雷等、全部 W1–W3 旧探针（R122 全量、R139Health、R116 系列等）未在本轮重跑。
5. **预览覆盖边界**：80 关 sweep 只验证载入→预览 hold 帧的 roster/count/mix/layout；逐关 chooser 选卡/确认/取消/悬停/预览受击并未在 40 关全量做（R129 只 3-1..3-10 + 默认 seed；R115/R127 是针对性探针）。
6. **环境限制**：全 en、HD off 除了 R161 HD；非全屏；800×600/1280×720(visible1066×600)；未测 1920×1080、zh-Hans、HD+宽屏组合全量；runner 全 `--mute`，音频只 CueLog/状态。未做 1.0.0.1051 新 `[O]`。
7. **golden 单 case 顺序耦合**仍未被本席重测；全量 30/0 已恢复。另 7 条 legacy allowed 差异、R6-D1（§4）及并行机制 R6-01/R6-02 未闭。

## 6. 证据索引

- 机械门禁：`work/r6data-{build,core-full,capability,coordinate-gate,levelid-gate,validate-data,selftest}.log`。
- golden：`work/r6data-save-golden.log`、`work/r6data-golden-stdout.log`、`work/r6data-golden-stderr.log`、`work/r6data-golden-audit.mjs/.log`；仓内 `tests/fixtures/saves/golden-manifest.json:2802,2872,2946,3020`、`docs/W4_GOLDEN_RECORD_R141.md`。
- R129/R160/R161/R164：`runs/r6data_r129_{43,169}/run.log`，`runs/r6data_r160_{43,169}/run.log`、`runs/r6data_s160_{43,169}/run.log`，`runs/r6data_r161_{43,169}/run.log`、`runs/r6data_h161_{43,169}/run.log`，`runs/r6data_r164_{43,169}/run.log`；关键 PNG `runs/r6data_r129_43/r6data_r129_43_3-5_chooser.png`、`runs/r6data_r129_169/r6data_r129_169_3-10_chooser.png`、`runs/r6data_h161_169/r6data_h161_169_rake_anim_f{0,1,20,32,33,40}.png`。
- 数据/预览：`work/r6data-audit.mjs`、`work/r6data-audit-{43,169}.log`、`work/r6data-preview-run.ps1`、`work/r6data-preview-run-{43,169}.log`、`work/r6data-prev-summary-{43,169}.txt`、`work/r6data-prev-compare.mjs/.log`；80 个 `runs/r6data_prev*_*/`（run.log+PNG）。
- 53 探针：`work/r6data-probes.ps1`、`work/r6data-probes-summary.txt`、`work/r6data-probes-console.log`、`runs/r6data_*/run.log`。
- R6-D1：`work/r6data-harness/Program.cs`、`work/r6data-harness.log`；源 `Zombie.cpp:3493-3505,3514-3517,3885-3909,7546-7610,7673-7700,8586-8616`；端口 `src/Level/LevelRuntime.Mowers.cs:382-398`、`src/Level/ActorSceneBridge.cs:1619-1628`、`src/Actors/ActorSimulation.cs:1087-1107`、`src/Actors/ActorInstance.cs:937-974,976-1049`；作者自列 `docs/W4_REVIEW5_BURN_R165.md:51-54`。
- 来源对照：`work/pvz_research/_src/PvZ-Portable/src/Lawn/CutScene.cpp:505-591`、`Zombie.cpp:8586-8616` 等；前轮 `docs/INDEPENDENT_REVIEW5_DATA_R141.md`、`docs/W4_LEVEL410_R141.md`、`docs/W4_YETI_REPLAY_R160.md`、`docs/VASEBREAKER_R141.md`、`docs/FOG_R141.md`、`docs/ROUND11_PROBE_FIXES_R141.md`。
- 本席唯一仓内新增：本文件；work-only 临时文件均在 DSH 工作区 `work/r6data-*`、`tmp/r6data-harness`，未改 production/test、未 commit。
