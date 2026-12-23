# W4 独立验证 #7 — 完整性 / 数据 / 交互 / 预览派（R141）

> 代理：`w4-review7-data`（fresh 第七轮、只读）。未改 production/test、未 commit；主仓唯一新增为本报告。
> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`。
> 受审快照：`D:/all/项目/PVZGodotZP`，HEAD=`cc0e84f79cb50c7b6593288a6292077f10113dc3`（`cc0e84f`，round14 快照兼容修复）；审计开始/结束时 `git status --short` 无 tracked 改动。
> 时间：2026-12-24 04:12–04:23 +08:00。语言 en；非全屏；除注明 HD/seed 外为默认 seed 20261213、HD off。
> 口径：`[S]`=本地 PvZ-Portable `D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`；`[P]`=本席 fresh 实跑/独立复算。本席未运行 EN 1.0.0.1051 exe、未新做 `[O]` 反编译；[S] 不冒充原版实机。
> 证据根：`D:/all/项目/DSH工作区`；下面 `work/…`、`runs/…` 相对此根，仓内路径相对 `D:/all/项目/PVZGodotZP`。

## 0. 结论（先给 lead）

**本轮指定复核项全部通过；整体仍不能签 PASS。** 数据/快照/预览方面没有找到新增的产品回归；但新增 seed 987654321 打出一条**仅探针**的边界断言失败（R7-P1），另有两条未闭的 mower 源差异（R7-D1 新静态确认，R7-D2 制作方已自列但仍开放）。此外 5-1..5-10 仍未迁移、自然 E2E 与全互动矩阵仍未做，不能把本轮绿色门禁说成发布通过。

1. **golden 30/0 + round14 快照兼容 — PASS（本席 fresh）**：`GOLDEN SAVE SUMMARY pass=30 fail=0` exit0；另用 `--golden-report` 取得 `pass=30 fail=0 cases=30 failures=0` 的 JSON。`git diff 67f53c8..HEAD -- tests/fixtures/saves` 为空，旧 fixture/manifest/expected 未改且 manifest 不含新字段。新快照写 `BattleUpdateOnTransitionTick:true`；legacy 缺省 false，`BattleStartGlobalTick` 对旧/新分别用 `TargetTick-BattleTick` / `+1`。R69 **207/0 ×2**、R70 **83/0 ×2**，F-08/N-02 的 R159 **61/0 ×2**；R109 **35/0**、WhackResumeR55 **48/0** 也 fresh 通过。
2. **R6-V1 / R6-01 / R6-02 / R6-D1 — PASS（数据/事件与本席 fresh 41/0 双窗）**：R164 4:3/16:9 均 **41 pass / 0 fail**；Puff 节点 `children=1`、绑定 `Definition=Puff` / `anim_puff`、非空绘制且 cursor `0→0.36`；`mower_cloud` 节点真实存在并绘制 `DrawnItemCount=9`；dying 掉臂、alive Digger head/arm/helmet、MC 与 TangleKelp gate 均符合新探针断言。
3. **R129 seed 修复 — 主目标 PASS；但“所有 seed 都干净”不成立（R7-P1，仅探针）**：默认 seed 双窗 **404/0**；HD+seed424243 双窗 **412/0**，动态 mix 公式在 10 个 pool 关全部一致。新增 seed=987654321 两窗均 **406 pass / 2 fail, exit1**：10 关的 mix/totals/reopen 全 PASS，只有 3-2 的 Z_08 football 的“轮廓不得碰视口右缘”断言失败。该 actor 位于源合法格 `(4,3)`（`X=1058` 合法），属探针自设边界假设，不是产品预览错位；见 §5。
4. **全 50 关数据 / 全 40 关预览 — PASS（已测范围）**：fresh 80 个真窗进程（40 关 × 800x600/1280x720-Wide）全部 exit0，80 PNG，39 个有街景关的 `layout/actors` 双窗逐字 0 diff，独立按源公式复算 `PREVIEW_* issues=0`。全 50 关身份/路由/波数、W4 160 波预算、chooser、奖励、special、street capacity 均 0 diff；仅保留下方 7 条旧 allowed 差异，未算通过。
5. **仍开放的产品/证据项**：`R7-D1`（源 `LawnMower.cpp:227` 气球 overlap>20，端口仍统一 >0；[S] 静态）以及 `W4_REVIEW6_ONESHOT_MOWER_R166.md:61` 已自列的 `Zamboni/Catapult MowDown` 特判缺失（Z_13 已 implemented）。另外 5-1..5-10 未迁移，4-10 自然 20/30 波→奖励→5-1 的 E2E、全 W4 互动矩阵、1920x1080/zh-Hans 全量仍未证。详见 §6。

### 本轮换的方法

- 不只读 old stdout：用 `--golden-report` 取 30-case machine report，并逐文件检查新 R69/R70 快照的 `BattleUpdateOnTransitionTick`。
- R129 在默认、HD+424243 之外新跑 **987654321** 双窗，验证“去默认 seed 硬编码”的修复没有残余 seed 假设。
- 自写 work-only `r7data-audit.mjs`/`r7data-prev-compare.mjs`（沿用前轮审计骨架，改新 tag 重新实跑）直接从 C++ 表/本轮 80 个日志复算，不引用前轮 PASS 行。
- R69/R70 显式用 `--r69-out`/`--r70-out` 指到 DSH 工作区隔离目录（见 §1 环境说明）；R164 同时读实际 OneShot 节点/粒子节点而不仅数事件。

## 1. 实际实跑（全部 fresh，日志见 §7）

| 项 | 实测 | 证据 |
| --- | --- | --- |
| 构建 | exit0；0 errors / 108 个既有 warning | `work/r7data-build.log` |
| Core 全量 | **1857 passed / 0 failed / 0 skipped**, exit0 | `work/r7data-core-full.log` |
| Capability `--check` | exit0；`capability report is current` | `work/r7data-capability.log` |
| CoordinateGate / LevelIdGate | exit0；PASS **188 files** / PASS **169 files** | `work/r7data-coordinate-gate.log`、`work/r7data-levelid-gate.log` |
| Godot `--validate-data`（隔离 env） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `work/r7data-validate-data.log` |
| 1-1 selftest（隔离 APPDATA） | exit0；`LEVEL SELFTEST done passes=239 failures=0` | `work/r7data-selftest.log` |
| golden 全量 | exit0；`GOLDEN SAVE SUMMARY pass=30 fail=0`（第一轮 56558ms；`--golden-report` 重跑 51826ms） | `work/r7data-save-golden.log`、`work/r7data-golden-report.json`、`work/r7data-save-golden-report.log` |
| R69 `R69DaveResumeProbe` 800x600 / 1280x720 -Wide | **207/0、207/0** exit0；`work/r7data-r69-{43,169}-isolated` | `runs/r7d_r69b_43/run.log:4719`、`runs/r7d_r69b_169/run.log:4719` |
| R70 `R70WalletSyncProbe` 800x600 / 1280x720 -Wide | **83/0、83/0** exit0；`work/r7data-r70-{43,169}-isolated` | `runs/r7d_r70c_43/run.log:1747`、`runs/r7d_r70c_169/run.log:1747` |
| R159 4-10（F-08 / N-02）800x600 / -Wide | **61/0、61/0** exit0 | `runs/r7d_r159_43/run.log:411`、`runs/r7d_r159_169/run.log:411` |
| R164 `R164BurnReview5Probe` 800x600 / -Wide | **41/0、41/0** exit0 | `runs/r7d_r164_43/run.log:432`、`runs/r7d_r164_169/run.log:432` |
| R109WaveStagger / WhackResumeR55 4:3 | 35/0 / 48/0 exit0 | `runs/r7d_r109_43/run.log:764`、`runs/r7d_whack55_43/run.log:1521` |
| R129 default（800x600 / -Wide） | **404/0、404/0** exit0 | `runs/r7d_r129_43/run.log:3190`、`runs/r7d_r129_169/run.log:3190` |
| R129 HD+seed424243（800x600 / -Wide） | **412/0、412/0** exit0 | `runs/r7d_h129_43/run.log:3211`、`runs/r7d_h129_169/run.log:3211` |
| R129 新 seed987654321（800x600 / -Wide） | **406/2、406/2** exit1（仅 R7-P1 探针边界） | `runs/r7d_s129_43/run.log:585,590,3200`、`runs/r7d_s129_169/run.log:585,590,3200` |
| 全 40 关预览 × 双窗 | 80/80 exit0、80 PNG、39 有街景、`PREVIEW_LINE_DIFF=0 PRESENT=39 PNG=80 BAD=0` | `work/r7data-prev-compare.log`、`work/r7data-prev-summary-{43,169}.txt` |

### 1.1 环境说明（不计产品失败）

- `--r70-out`/`--r69-out` 不在通用 `work/r142-chooser-rerun.ps1` 参数内，且两个 probe 默认都写到主仓的 `work/.../final/...`。我第一次把 R69/R70 并发跑时未传隔离目录，profile/fixture 互相覆盖，得到 exit1（例如钱包 525→450、purchases1→2、resume slot 被并发改写）。这是 harness 并发冲突，**不采用为产品证据**；加 `--r69-out=…-isolated`/`--r70-out=…-isolated` 后四个运行全部 exit0，分别 207/0、83/0。后续应继续传这两个参数，或串行运行。`git status --short` 始终无 tracked 变化。

## 2. golden 30/0 与 round14 快照兼容（重点）

### 2.1 golden 未被篡改、全量 fresh 通过

- `work/r7data-golden-report.json`（仓内 `build/r7data-golden-report.json` 复制）实读：**pass=30, fail=0, cases=30, failures=0**，30 个 case 都带 `ok:true/actual`，包含 2-9。
- `git diff --exit-code 67f53c8..HEAD -- tests/fixtures/saves` → exit0、无输出；manifest 仍 30 case + 1 known incompatible，且全文不含 `BattleUpdateOnTransitionTick`。旧 payload/fixture/expected 未为绿灯改写。
- 第一遍 stdout 采集只出现 29 条 `GOLDEN SAVE PASS` 文本（缺 2-9 这一行）但 `SUMMARY pass=30 fail=0`；`SaveGoldenProbe.cs:272-273` 是 `_pass++` 后才 `GD.Print`，且随后 `--golden-report` 重跑明确 30 个 ok case，故这是采集丢行/交错，不是 2-9 回放失败。
- 已知 known-incompatible 2-5 r55 仍 `rejected=true`，不提升为 case，符合冻结约定。

### 2.2 增量字段与双轨语义 `[P]+[S]`

- 新字段 `LevelMidlevelSnapshot.BattleUpdateOnTransitionTick` 为可选 bool，默认 false 并 `WhenWritingDefault` 省略：`src/Core/Level/LevelMidlevelSnapshot.cs:155-169`；`SAVE_COMPATIBILITY.md §9` 记录为 additive v1。新 capture 写当前 `_battleUpdateOnTransitionTick=true`（fresh 初始值，`LevelRuntime.cs:438`；capture `LevelRuntime.Midlevel.cs:95`）。
- `LevelMidlevelCodec.BattleStartGlobalTick`（`src/Core/Level/LevelMidlevelCodec.cs:82-84`）：Battle 且新字段 true 时 `TargetTick-BattleTick+1`；旧/缺省和 Intro/Chooser 为 `TargetTick-BattleTick`。`ReplayMidlevelSnapshot` 在读档时写回 `_battleUpdateOnTransitionTick = snapshot.BattleUpdateOnTransitionTick`（`LevelRuntime.Midlevel.cs:130`），并让 `replayShovelTutorial` 阈值与 `AlignReplayFrozenIntroWait` 都走同一函数（`:227,282`）。
- F-08 实际执行块只在 `_battleUpdateOnTransitionTick` 为真时在进入 Battle 的转场 tick 跑首个完整 `UpdateBattle`（`LevelRuntime.Advance.cs:160-168`）；legacy false 时保留旧转场路径，不能把旧档多算一个 BattleTick。
- 对 `work/r7data-r69-43-isolated/snapshots` 与 `work/r7data-r70-43-isolated/snapshots` 共 **40 个 JSON** 逐文件读：全部含 `BattleUpdateOnTransitionTick:true`（40/40，无 bad），例如 `15_first_tutorial.json` Target613/Battle3、`21_first.json` Target1193/Battle3、`main_yes.json` Target1196/Battle3；与 4:3/16:9 的双窗通过一致。

### 2.3 R69/R70 重放对齐及 F-08/N-02

- R69 4:3 日志（`runs/r7d_r69b_43/run.log:615,629`）：`LEVEL resume replay Dave skip tick=275->278 wait=3 remaining=913 expectedBattleStart=1191` → `LEVEL resume replay ok tick=1193 ... battle=3`。169 同（`:4719` 的 207/0）。这正好是 1193-3+1=1191。
- R70 4:3（`runs/r7d_r70c_43/run.log:226,240`）：`...expectedBattleStart=1194` → `replay ok tick=1196 ... battle=3`；1196-3+1=1194。两窗钱包/packet/chooser/bank/cards/RNG 与 live 相等全 PASS。
- R159 fresh 双窗 61/0：`runs/r7d_r159_43/run.log:257` `F-08 ... BattleTick1, wcd 200->199 (start200), belt 200->199, cards0; stormy 400->399`；同文件 `:150` `N-02 ... Intro ESC pause treePaused=true but music stays playing/not paused, RAIN loop voice keeps Playing ... bypass=True rainPlaying=True anyPausedFlag=False timeline=2000`。N-02 unpause 也清 bypass。`runs/r7d_r159_169/run.log:411` 为 61/0。
- 额外旧重放冒烟：R109WaveStagger **35/0**、WhackResumeR55 **48/0**；未见 F-08 兼容修改破坏既有重放。

## 3. R6-V1 / R6-01 / R6-02 / R6-D1 本轮 fresh 结果（数据/事件角度）

- R164 双窗 **41/0**（`runs/r7d_r164_43/run.log:432`、`runs/r7d_r164_169/run.log:432`），本席读关键原始行：
  - `runs/r7d_r164_43/run.log:324`：`OneShot node exists with bound ReanimPlayer Definition/anim_puff, non-empty draw and advancing cursor detail=children=1 def=Puff anim=anim_puff parts=1 cursor 0->0.36 vis=True`。`runs/r7d_r164_169/run.log:324` 同。
  - `:325`：`mower_cloud particle ... visible=True drawn=9 pos=(0, 0)`；同一路径是 `ActorEventType.Particle`，`src/Level/LevelRuntime.Mowers.cs:397-405` 发在 Puff OneShot 之后、Drop* 之前，位置 `(snapshot.X+110,Y,row*10+1)`，与 `[S] Zombie.cpp:8603-8605` 同序。
  - `:323`：dying 的既有 `HeadDropped` 保留，`ArmDropped false->true`、`ArmDropped` 事件 +2；`:334`：alive Digger 进 puff 立即死亡（`remove=True phase=Dead immediate=True squash=False kills=4 before=3 ... head/arm False->True helm4->0/0`）；`:420`/`:425`：MC 和 TangleKelp 目标在重叠时 mower 保持 `Idle/kills0` 且 actor alive。
  - `:428/:430`：`Digger_rising_dirt`、`Zombie_surprise` 经同 public `Actor.OnActorEvent` 路径生成真实节点，`Definition/timeline bound`，`anim=full`，cursor 分别 0→0.72 / 0→1.44。两窗均未出现 `not found in '<none>'`（只剩“no animations found, adding anim_all”的加载告警，但 `full` 已实际绘制）。
- 源/端口对应：`[S] Zombie.cpp:8586-8617` 的 Puff 表、8607-8613 的 `DropHead/Arm/Helm/Shield(0)` 与 `DieWithLoot`；端口 `Mowers.cs:326-346,392-415`，`ActorSimulation.cs:1087-1125`，`ActorInstance.cs` 的 `Drop*ForMowDownPuff`；`OneShotReanimEffect.cs:30-50` 已 `ConfigureFrameRange`/`player.Configure` 后 `AddChild`。
- 粒子数据：`particles.json` 现 40 个 systems、40 个唯一 name，含 `mower_cloud`（`src/Data/GameData/particles.json:25213`）；diff 只追加该系统与 source 说明，不改既有 39 项。R164 在双窗看到该节点且 `DrawnItemCount=9`。

## 4. R129 seed 与 40 关预览

### 4.1 R129 seed 复验与新增的非产品探针 FAIL（R7-P1）

- **默认 seed 20261213**：800x600/1280x720-Wide 均 **404/0 exit0**（`runs/r7d_r129_43/run.log:3190`、`runs/r7d_r129_169/run.log:3190`）。
- **HD + seed 424243**（`work/r5vis-runner.ps1`，`-Hd -Seed 424243`）：两窗均 **412/0 exit0**（`runs/r7d_h129_43/run.log:3211`、`runs/r7d_h129_169/run.log:3211`）。所有 pool 关 mix 与按当前 `WaveZombiePlan` 的源公式复算逐项一致（例如 3-1 `Z_01x7,Z_02x2,Z_11x1`）。修复的 `ExpectedPoolMixForCurrentSeed`（`src/Dev/R129PoolPreviewProbe.cs:278-305`）在 424243 上确实工作。
- **本席新增 seed 987654321**：两窗均 **406 pass / 2 fail exit1**（`runs/r7d_s129_43/run.log:3200`、`runs/r7d_s129_169/run.log:3200`）。10 个关的 `plan mix equals source-formula ...`/totals/close-reopen 全是 PASS（3-2 例如 mix=`Z_01x6,Z_02x2,Z_03x1,Z_06x1,Z_08x1,Z_11x1`），仅 3-2 的 football Z_08#10 失败：`visible pixels ... bbox=(691,325)-(799,461) boundaryHits=42 rightHits=42`（`:585`，169 为 bbox 到 1279、51 hits）及因此触发的 `no preview silhouette touches viewport edge`（`:590`）。
- **为什么是探针不是产品**：3-2 日志 `R129 PASS 3-2 preview actor Z_08#10 ... cell=(4,3) state=(1058,347)`，layout 同；`[S] CutScene.cpp:130-180,219-264` 允许非 2x2/Zamboni/Bobsled/Pole 在 gridX=4 落位，`PlaceAZombie` 给出 `X=4*56+830=1054` 加 `Rand(15)`（0..14）→ 1054..1068，观测 1058 完全合法；只要 z-order 在最后排，这个宽体边界就可能到达视口右下缘。当前 `PreviewBoundaryAllowed`（`src/Dev/R129PoolPreviewProbe.cs:228-230`）只给 Z_05 右缘 16px 豁免，是探针自设且仍 seed 依赖的假设，源没有“预览轮廓不得触边”规则。测试仍正确要求可见像素≥60。
- 因此 R6-P1 的 mix/重开修复在 424243 上可签 PASS，但 **R7-P1（仅探针，低）**表明“任意 seed 下 R129 全绿”不成立。建议后续让该边界断言按源格位/actor 宽度推导或移除，不应（也不必）改产品预览坐标。

### 4.2 全 50 关数据审计（独立复算 `[S]`）

`node work/r7data-audit.mjs {43,169}` 两窗均 exit0；结果一致：
- `IDENTITY issues=0 schema={"v2":9,"v3":41,"other":0} caps={"true":40,"false":1,"none":9} routed=40 nextBad=0 rewardBad=0`；`WAVE_COUNT_DIFFS 0`。
- `W4_BUDGET_DIFFS 0 wavesChecked=160`；`W4_CHOOSER_DIFFS 0`；`STREET_CAPACITY issues=0`（1-10/2-10/3-10/4-10=18，3-5=15，其余默认10，2-5 无街景）。
- 奖励链逐项与源：4-1 PLANTERN→4-2 CACTUS→4-3 BLOVER→4-4 taco→4-5 SPLIT_PEA→4-6 STARFRUIT→4-7 PUMPKIN→4-8 MAGNET_SHROOM→4-9 note(seeds空)→4-10 CABBAGE_PULT→5-1。
- special：1-5 wallnut_bowling、1-10 conveyor、2-5 whack locked cap3、2-10 conveyor、3-5 little_trouble、3-10 conveyor、4-5 scary_potter locked cap1、4-10 conveyor；4-5 pots `[15,20,25]`/disabled/leaf 检查 OK；4-10 8 项权重 `LILY_PAD25,SEA_SHROOM10,MAGNET_SHROOM5,BLOVER5,CACTUS15,STARFRUIT25,SPLIT_PEA5,PUMPKIN10` 0 diff，start200/slotCap10/initial[]/first200/replay200。
- `ALLOWED_DIFFS 7` 仍明确保留，**不算通过**：2-5 缺 POLE_VAULTING/NEWSPAPER（Whack 表）、2-8/2-9/2-10 缺 BACKUP_DANCER、5-8/5-9/5-10 缺 IMP（未迁移）。和第六轮相同，非本轮新增。

### 4.3 40 关预览 fresh 双窗

- `work/r7data-preview-run.ps1` 两进程分别 4:3/16:9 串行 40 次，均完成；逐关 fresh 日志 `runs/r7data_prev_<idx>_43/run.log` 和 `runs/r7data_prevw_<idx>_169/run.log`。`work/r7data-prev-compare.log`：`PREVIEW_LINE_DIFF=0 PRESENT=39 PNG=80 BAD=0`、`exit_ok=true`。
- 39 个有街景关（2-5 Whack 正确无街景）的 count/mix 与 source `CutScene::PlaceStreetZombies` 独立复算全等：`work/r7data-audit-43.log` 末尾 `PREVIEW_43 issues=0 present=39 affected=`，169 同。
- 各关 count（43=169）：1-1..1-10 `5,10,9,9,9,9,8,9,9,15`；2-1..2-10 `9,9,9,9,—,9,10,9,10,17`；3-1..3-10 `10,12,9,12,14,11,11,9,11,16`；4-1..4-10 `10,11,10,10,9,10,11,10,11,18`。重点 1-10=15、2-10=17、3-10=16、4-10=18、4-5=9 均与公式一致。
- 每关双窗的 `LEVEL street preview layout...` 与 `LEVEL street preview actors=...` 行逐字相同（`PREVIEW_LINE_DIFF=0`），没有宽屏多/少预览；80 张 PNG 存在（非零长度见各目录）。

## 5. 本轮新发现/未闭（不要把这些写成 PASS）

### R7-P1（仅探针，低）R129 的边界豁免仍 seed 依赖

已见 §4.1：新 seed 987654321 两窗各 2 FAIL，全部是 Z_08 在源合法 gridX=4 位置触右缘。`PreviewBoundaryAllowed` 把只有 Z_05 的右杆尖可触边写死为豁免（`R129PoolPreviewProbe.cs:228-230`），没有 source 依据；不是新预览错位，而是“R129 全 seed 全绿”证据仍不成立。建议仅修探针断言；不要改产品玩家看到的预览位置。

### R7-D1（[S]+代码静态 FAIL，旧缺口，非本轮改动）mower 的 Balloon overlap>20 阈值仍缺失

- 源 `[S] LawnMower.cpp:219-233`：命中判定是 `aOverlap > (aZombie->mZombieType == ZOMBIE_BALLOON ? 20 : 0)`；`MowZombie` 才会被调用。该条件与 row/EffectedByDamage/Tangle 同层，第六轮报告引用过源行。
- 端口 `src/Level/LevelRuntime.Mowers.cs:339-346` 统一 `return overlapX > 0f && overlapY > 0f`，无 BALLOON 的 20px 下限；`ActorSnapshot` 也无可用于特判的 type 字段在本方法使用。Z_17 是 implemented（CURRENT_CAPABILITIES 19 个 implemented 僵尸之一，4-3/4-10 有），飞行 `Flying=true` 不阻挡 `EffectedByDamage(127)`；气球在水平 overlap 1..20 的阶段会提前触发 mower（`overlapY` 仍为正），随后进入源不会发生的 `MowDown`/splat 路径。
- 本席未另写工作区真窗 probe 动态定位此 case（本轮未做 `[P]` 坐标复现）；但源行与端口行是确定性静态对照，按 FIDELITY_GATES §4 至少为未闭的源不等价，不能算 PASS。方向：给 mower 命中用 Balloon 的 >20（且不要改普通 0 阈值），补 4-3 真窗回归。

### R7-D2（制作方已自列，仍开放，非本轮新发现）Zamboni/Catapult MowDown 特判

- `[S] Zombie.cpp:8570-8584` 在 Puff 表之前对 ZOMBIE_CATAPULT / ZOMBIE_ZAMBONI 直接 `AddPvzpParticle(CATAPULT_EXPLOSION/ZAMBONI_EXPLOSION)+PlayFoley(EXPLOSION)+DieWithLoot`；Z_13 ZAMBONI 是 implemented，3-6 等路由可达。
- 端口 `LevelRuntime.Mowers.cs:386-416` 只有 Puff/普通 1800 damage 两支，无此 special；因此 Z_13 会落入普通 mower damage/51-tick squash 路径，而不是源爆炸立即死亡。`docs/W4_REVIEW6_ONESHOT_MOWER_R166.md:61` 明确把它列为未做残项；本轮未改。它不是 R6 新发现的 Puff 表漏项，但仍是可复现产品差异，不能随“R6-01 fixed”一起签过。

## 6. 未证 / 覆盖边界（仍列，不冒充 PASS）

1. **5-1..5-10 未迁移**，只路由 40 关；没有从 4-10 自然打完 20/30 波→FINAL_SEED_PACKET→CABBAGE_PULT 奖励→5-1 的完整 UI E2E（本轮 R159 仍是 4-10 的专项窗口/runtime 断言）。
2. **W4 新角色×全部植物/旧机制交互矩阵**未全跑；本轮只跑 R164 的 mower/OneShot/gate 子集、R129 预览、R160?（未跑）等，不能代替 Yeti/Digger/Starfruit/SplitPea/Balloon/Blover/Pumpkin/Magnet×所有弹/冰/催眠/土豆雷等矩阵。
3. **全 W1–W3 旧探针**未全跑；只跑 R69/R70/R159/R109/Whack55/R164 与机械门禁。R122 全量、R139/R140/R141Audio/R141Fog/R13x 等本轮没重跑。
4. **显示/本地化覆盖**：仅 en、HD off（R129 HD+424243 例外）；未跑 1920x1080、全屏、zh-Hans；40 关预览只扫默认 seed（R129 只覆盖 3-1..3-10 的 424243/987654321），其他 30 关未逐 seed。
5. **音频只状态/日志**：runner 全程 `--mute`；没有实际 wave 听觉证明。
6. **未做新的 [O]/原版 exe 运行**；`[S]` 是 PvZ-Portable GOTY 口径，只能按项目既定证据层级使用。
7. 既有残项未重新判定：Digger `aRenderOffset=7` 压缩、normal-death 停声时序细节（`W4_REVIEW6_ONESHOT_MOWER_R166.md:64`）、`MowerCloud` 已补后的全部视觉参数/配色并非本席重审。
8. **R70/R69 首次并发默认 out 的失败不作为产品**，详见 §1.1；任何复跑请显式 `--r69-out/--r70-out` 隔离。

## 7. 证据索引

- 机械：`work/r7data-{build,core-full,capability,coordinate-gate,levelid-gate,validate-data,selftest}.log`；golden：`work/r7data-save-golden.log`、`work/r7data-golden-report.json`、`work/r7data-save-golden-report.log`。
- 快照/R69/R70/R159/R164/R109/Whack：`runs/r7d_r69b_{43,169}/run.log`、`runs/r7d_r70c_{43,169}/run.log`、`runs/r7d_r159_{43,169}/run.log`、`runs/r7d_r164_{43,169}/run.log`、`runs/r7d_r109_43/run.log`、`runs/r7d_whack55_43/run.log`；R69/R70 隔离产物：`work/r7data-r69-{43,169}-isolated/snapshots`、`work/r7data-r70-{43,169}-isolated/snapshots`。
- R129：`runs/r7d_r129_{43,169}/run.log`、`runs/r7d_h129_{43,169}/run.log`、`runs/r7d_s129_{43,169}/run.log`；探针改动 `src/Dev/R129PoolPreviewProbe.cs` 与 `docs/ROUND13_R129_SEEDED_MIX_R141.md`。
- 数据/预览：`work/r7data-audit.mjs`、`work/r7data-audit-{43,169}.log`、`work/r7data-prev-compare.mjs`、`work/r7data-prev-compare.log`、`work/r7data-prev-summary-{43,169}.txt`、`work/r7data-preview-run.ps1`、`runs/r7data_prev_*_43/`、`runs/r7data_prevw_*_169/`。
- 端口：`src/Core/Level/LevelMidlevelSnapshot.cs:155-169`、`src/Core/Level/LevelMidlevelCodec.cs:79-84`、`src/Level/LevelRuntime.Advance.cs:137-169`、`src/Level/LevelRuntime.Midlevel.cs:86-95,125-130,221-227,270-282`、`src/Presentation/Reanim/OneShotReanimEffect.cs:21-52`、`src/Level/LevelRuntime.Mowers.cs:324-346,384-416`、`src/Actors/ActorSimulation.cs:1087-1125`、`src/Data/GameData/particles.json:25213`（新 40 系统）。
- 原版：`work/pvz_research/_src/PvZ-Portable/src/Lawn/Zombie.cpp:8565-8617`、`Lawn/LawnMower.cpp:208-235`、`Lawn/CutScene.cpp:130-197,219-264,305-327,505-591`。
- 已读输入：`docs/FIDELITY_GATES.md` 全文（§2/§4/§7 重点）、`docs/USER_BUG_LEDGER_W1_W3.md` 全 440 行、前六轮 `docs/INDEPENDENT_REVIEW{,2,3,4,5,6}_*_R141.md` 的结论/残余及相关章节、`docs/W4_LEVEL410_R141.md` §8-10、`docs/W4_REVIEW6_ONESHOT_MOWER_R166.md` 全文、`docs/W4_RESUME_REGRESSION_R141.md` 全文、`docs/SAVE_COMPATIBILITY.md` §9、`docs/W4_GOLDEN_RECORD_R141.md`、`docs/W4_REVIEW5_BURN_R165.md`、`docs/ROUND13_R129_SEEDED_MIX_R141.md`、`docs/SPLITSTAR_DIGGER_R141.md` 与 `DIGGER_*` 相关章节。

## 8. 给 lead 的最小行动单

1. 可记录本轮已关闭：golden 30/0、round14 legacy/new 快照兼容、R69/R70、F-08/N-02、R6-V1/R6-01/R6-02/R6-D1（R164 41/0 双窗）、R129 424243 目标、40 关预览 + 数据门禁。
2. **R7-P1** 只改 work-only/探针边界断言，不要为它改产品预览；如要求“R129 任意 seed”可再跑修后探针确认 987654321。
3. **R7-D1** 的 source overlap>20 与 **R7-D2** 的 Zamboni/Catapult MowDown 特判仍须决定是否在发布前修；至少不能把它们写成 PASS。
4. 不宣称已完整交付：5-1..5-10、4-10 自然奖励 E2E、全互动矩阵、全 W1–W3 回归、zh/1080/全屏/音频等仍未证。
