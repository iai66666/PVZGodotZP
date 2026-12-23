# W4 独立验证 #11 — 完整性 / 数据 / 交互 / 预览派（R141）

> 代理：w4-review11-data（fresh 第十一轮、只读）。未改 production/test、未 commit；受审快照 `D:/all/项目/PVZGodotZP`，HEAD=`cbb8f2415d8d602b436b4b0dcb0d0518c80538bf`（cbb8f24，Round22：Z06 Newspaper MowDown T头粒子/T+51报纸臂、single-pass mower、R129 bottom edge）。开工/收尾前 `git status --short` 为空；主仓唯一新增为本报告。
> Timeline：tree=tree-cfd2d76d909797a1；task=independent-review。时间：2026-12-24 06:07–06:23 +08:00。语言 en、非全屏、HD off、seed=20261213；800×600 与 1280×720 -Wide（visible 1066×600）双窗。
> 口径：[S]=`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`；[P]=本席本轮新 tag、独立 APPDATA/profile 的真窗实跑/独立复算；[W]=仅在 work-only HEAD 副本（`work/r11data/repo`）新增的独立探针。未运行 EN 1.0.0.1051 exe，未新做 [O]。证据根 `D:/all/项目/DSH工作区`（下列 work/、runs/ 相对此根，仓内路径相对 D:/all/项目/PVZGodotZP）。

## 0. 结论（先给 lead）

**Round22 指定修复 PASS；本轮整体仍判 FAIL（只剩已公开的 old-open mower 残项，本席无 Round22 新回归 FAIL）。** Round22 的 Z06 Newspaper T 掉头/双粒子、T+51 仅报纸左臂覆图、单遍 mower 循环、R129 底边边界均经 fresh 双窗实测通过。golden 30/0、Core、validate、selftest、capability、静态门禁、全50数据复算、全40关双窗预览也全绿。

但本席按“完整性/交互”追到 R10-M01 的余项并把 Round22 自列残项动态坐实，当前仍是产品不等价：
1. **R11-O1 [OLD-OPEN，R10-M01 同类残项] Z_19 POGO 普通 MowDown 命中 T 没掉头/没 PogoBreak**。独立双窗：T `MowerSquashStarted=true` 但 `HeadDropped=false, HasObject=true, zombie_died=0, 无粒子`；[S] Zombie.cpp:8639-8642 对 POGO 在 T 调 `DropHead(0)`（内部 3566-3570 调 `PogoBreak`）再置 altitude=0。
2. **R11-O2 [OLD-OPEN，Round22 自列] 已实现 Z_07/Z_08/Z_09/Z_10 缺 `mowerSquash` 数据，普通 MowDown 仍走普通死亡**。动态 Z_08 Football：mower 命中 kills+1 但 `MowerSquashStarted=false, phase=Dying`，T 出现 `particles/ZombieFootballHead.png`+`reanim/Zombie_football_helmet3.png`；[S] 8645-8650 对普通可达行应加 `LawnMoweredZombie` overlay、T 不掉头。`actors.json` 中 Z_07/Z_08/Z_09/Z_10 均 `mowerSquash=null`。

两条均在 `W4_REVIEW10_NEWSPAPER_MOWER_R171.md:59-63` 的 Residuals 明列，**不是 Round22 新引入**；本轮的新增是双窗真窗动态证据。按 FIDELITY_GATES §0.2/§0.7/§4，仍不能把整体签成发布 PASS。本席独立探针 **7 PASS / 2 FAIL，exit1**，两条 FAIL 正是 R11-O1/O2；Round22 正向 7 条全 PASS。

## 1. 本轮快照与换的新方法（实跑）

- 基线：`git rev-parse HEAD`=cbb8f2415d8d602b436b4b0dcb0d0518c80538bf；`git status --porcelain` 空。
- 所有构建/探针/输出/隔离 profile 在 work/r11data、work/runs 及 runs/r11data_*；未写生产/test。
- 不是只复跑第一方 R164：在 `git archive HEAD` work-only 副本新增 `src/Dev/R11DataContinuityProbe.cs/.tscn`，真 Windows 窗、真实 LevelScene 1-1、Engine.TimeScale=0 下 `rt.Step()`。相对 R164 的新观察：(a) T+51 actor 移除后继续 10 tick，查 T 头/眼镜与 T+51 臂是否存活、Age 递增、真实位移；(b) 单遍 mower 用 **两个 later healthy** 目标，验证后续余项均得到 TRIGGERED 派发；(c) 动态追 POGO T 掉头与 Football 普通死亡残项。最终结果 `runs/r11data_cont43b/run.log`、`runs/r11data_cont169b/run.log`（双窗均 7 pass/2 fail，META exit=1）。
- 备注：`r11data_cont43/169` 是 Football 夹具 X=-17 未与 mower attack rect 重叠的初版错误定位（未触发，不能作结论）；已按 Football BodyLeft=50 改 X=-30 重编并新 tag 复跑，只有 b 版计入证据。
- 本席另用 fresh `r11data_*` preview sweep 与独立解析 C++ 表的 `work/r11data-audit.mjs` 复算；未引用第一方 PASS 行代替实跑。

## 2. 本席 fresh 门禁（全为本轮实跑）

| 项 | 结果 | 证据（相对 D:/all/项目/DSH工作区） |
| --- | --- | --- |
| dotnet build PVZGodotZP.csproj --nologo -v q | exit0；0 errors / 108 warnings | work/r11data/build.log |
| Core 全量（--no-build） | **1869 passed / 0 failed / 0 skipped**，exit0 | work/r11data/core.log |
| capability --check | exit0；capability report is current | work/r11data/capability.log |
| CoordinateGate / LevelIdGate | exit0；PASS 189 files / PASS 170 files | work/r11data/coordinate-gate.log、levelid-gate.log |
| 隔离 --headless --validate-data | exit0；levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 **crossIssues=0** | work/r11data/validate-data.log |
| 隔离 1-1 selftest（--mute） | exit0；**passes=239 failures=0** | work/r11data/selftest.log |
| save golden（headless，显式 GodotBin） | exit0；**GOLDEN SAVE SUMMARY pass=30 fail=0**；2-5 known-reject 仍 rejected（未被吞） | work/r11data/save-golden.log；仓内 build/save-golden-run/stdout.log |

首次直接调用 golden runner 因无 GODOT_BIN 抛“Set GODOT_BIN…”（exit1，未执行）；按脚本参数显式 `-GodotBin D:/all/Godot_v4.8-stable_mono_win64/Godot_v4.8-stable_mono_win64_console.exe` 后 fresh 全量通过。不是产品失败。

## 3. Round22 指定修复 — PASS（fresh [P]）

### 3.1 官方 R164 BurnReview5：双窗 68/0 exit0

- `work/r142-chooser-rerun.ps1 -NoBuild` 新 tag：`r11data_burn43`（800×600）与 `r11data_burn169`（1280×720 -Wide）；`runs/r11data_burn43/run.log`、`runs/r11data_burn169/run.log` 均 `R164 BURN SUMMARY ... pass=68 fail=0`，META exit=0。
- 双窗关键行（除窗口/像素相关字段外同值）：T `HeadDropped=True ArmDropped=False, zombie_died 0->1`，`reanim/Zombie_paper_glasses.png` + ground90/angle150 的 `particles/ZombieHead.png` 两 emitter 存在，无 generic mower head；T+50 两头粒子仍活、Age/轨迹继续、无臂；T+51 `HeadDropped=True ArmDropped=True`、`zombie_died 0->1->2`、仅 1 个 `reanim/Zombie_paper_leftarm_lower.png`（ground0/angle190/spinAng-90/emitX30）、`genericArm=0`、无第二头，T 粒子仍在。
- R10-M02：Scene F 实际 snapshot 顺序 `[early=headless, late=healthy]` 一次 Step 仅 late 进 squash、early alive/headless/hp70、kills 0->1；下一 Running Step 才让 early 正常进 squash、kills 1->2。

### 3.2 本席独立连续性探针 — 正向 7 条双窗全 PASS

日志 `runs/r11data_cont43b/run.log`、`runs/r11data_cont169b/run.log`。关键原文：
- **T**：`squash=True head=True arm=False h=True g=True cues=1/0`。
- **T+50**：`hAge=1->51 gAge=1->51 arm=False hX=99.788 imgs=[particles/ZombieHead.png,reanim/Zombie_paper_glasses.png]`。
- **T+51**：`removed=True h=True g=True arm=True cues=2/0 imgs=[...head...,...glasses...,reanim/Zombie_paper_leftarm_lower.png]`，恰一臂、无 generic。
- **T+51 后再 10 tick**：`hAge=52->62 gAge=52->62 armAge=1->11 hXY=(101.22,353.962)->(107.52,353.763) armX=130.6->114.179`，三节点全 live。证明 tick-driven 粒子不随 actor 移除而被误释放，继续按 Host tick 运动。
- **三目标单遍**：fixture `alive=True head=True hp=70 order=14,13,12 early=14`；一次 Step 后 `early(alive=True,head=True,hp=70,squash=False) lateSquash=True,True kills=0->2`。两个 later 都获得 TRIGGERED 派发，early 未被回头重扫。

### 3.3 R129 底边边界（本席只压到 3 个 fresh run）

- `r11data_r129_default_43/169`（tag 同名）均 **404 pass / 0 fail** exit0，`work/runs/.../run.log`。
- 报告 R10-P1 的 seed **1618033988 的 43** fresh **404/0**, exit0：`Z_12#10` cell=(3,4)，`pixels=4275 bbox=(647,474)-(722,599) boundaryHits=15 bottomHits=15 rightHits=0 leftHits=0 topHits=0 col=3 row=4`；修复把合法底边接触放行、保留左/上与非对应边非法。
- **未完成** seed1618033988 的 169 与本席拟跑的新 seed1414213562（本席包装命令超时截断，只保留到上述 3 个）；不能写“R129 双窗所有 seed 全绿”，只记这两项 UNVERIFIED。

## 4. 整体 FAIL：已公开 old-open mower 残项的 fresh 动态证据

### R11-O1 [OLD-OPEN] POGO Z_19 普通 MowDown T 不掉头/不 PogoBreak

- 源 [S]：`Lawn/Zombie.cpp:8639-8642` 普通 MowDown 的 `ZOMBIE_POGO` 分支 `DropHead(0U); mAltitude=0.0f;`；`DropHead` 3566-3570 在 POGO 分支调 `PogoBreak(theDamageFlags)` 并选 POGO head particle；3616-3639 系列 type override 与其他类型分支。
- 端口：`src/Actors/ActorInstance.cs:1472-1477` 的 BeginMowerSquash 只给 `Definition.Newspaper` 置 `HeadDropped/HeadDropPending`，POGO 仅 `Altitude=0`（:1479-1480）；T 的 `ApplyDamage` 仅 `ConsumeHeadDropPending` 为真才发 HeadDropped/PogoBreak（src/Actors/ActorSimulation.cs:638-646），所以 POGO 留到 T+51 才做。
- 独立双窗原值：`R11DATA POGO T squash=True phase=Dying head=False arm=False hasObject=True->True alt=0->0 cues=0->0 imgs=[]`。实际源码期望 T：`HeadDropped=true`、`HasObject=false`、Pogo head 粒子+stick break、limb cue。
- 影响：POGO 被 READY/running mower 普通命中时，约 0.5s 仍带头持竿，T+51 才补做 PogoBreak；行为/音效/粒子均错时点。属 R10-M01 同根的 POGO 分支未搬完，非新回归。

### R11-O2 [OLD-OPEN] 已实现 Z_07/Z_08/Z_09/Z_10 缺 mowerSquash；普通 MowDown 错误落普通死亡

- 数据：直接解析 `src/Data/GameData/actors.json`：implemented 中 `Z_07 SCREEN_DOOR, Z_08 FOOTBALL, Z_09 DANCING, Z_10 BACKUP_DANCER` 的 `mowerSquash` 均 null（`work/r11data/mower-data-audit.mjs` 输出）；`LimbParticleDefinition`/通用 51-tick 路径只有 Z_01..Z_06,Z_12,Z_15..Z_20 一部分有数据。
- 源 [S]：`Zombie.cpp:8586-8617` puff 表不含 Football/Dancer/Backup；到 8625-8651 普通分支对任何非特判可达僵尸先 DropShield/DropHelm，再在 T 加 `REANIM_LAWN_MOWERED_ZOMBIE`、`mAnimRate=8`、非 attachment、PLAY_ONCE_AND_HOLD、phase=MOWERED；T 不是 DropHead，头/臂在 UpdateMowered T+51 才掉。
- 端口：`src/Actors/ActorInstance.cs:946` `mowerKill = kind==Mower && Definition.MowerSquash is not null`；无数据则走普通阈值/PlayDeathAnim 分支；`BeginMowerSquash()` 返回 false，普通 Dying。
- 独立双窗原值（Z_08 Football，mower overlap 夹具 X=-30 row2）：`R11DATA FOOTBALL T squash=False phase=Dying removed=False immediate=False head=True arm=False kills=0->1 imgs=[particles/ZombieFootballHead.png,reanim/Zombie_football_helmet3.png]`。实际期望 T：`MowerSquashStarted=true`、不立即掉头/臂，进入 LawnMowered overlay，kills+1。Z07/Z09/Z10 同一数据缺口与同一通用 fallback；未各写额外动态 run。
- 影响：普通关卡中橄榄球/铁门/舞王/伴舞被割草机撞到不走原版压扁，而是在 T 直接普通死亡、头/防具粒子提前出现。Round22 Residuals 自列“other previously missing mowerSquash rows remain existing fallback (not expanded)”；本轮动态证实，非新回归。

## 5. 全50数据 / 全40关双窗预览（fresh 独立复算）

- 全数据解析（`work/r11data-audit.mjs 43/169`，输出 `work/r11data-audit-{43,169}-console.log`，均 exit0）：
  - `TABLE defs=33 allowed=33 waves=50 levels=50 plants=49 zombies=33`；`IDENTITY issues=0 schema={v2:9,v3:41}` caps `{true:40,false:1,none:9}` routed=40 nextBad=0 rewardBad=0。
  - `WAVE_COUNT_DIFFS 0`；`W4_BUDGET_DIFFS 0 wavesChecked=160`；`W4_CHOOSER_DIFFS 0`；`STREET_CAPACITY issues=0`；`PREVIEW_43/169 issues=0 present=39`。
  - 奖励链/4-5/4-10 值全对：4-1 PLANTERN→…→4-10 CABBAGE_PULT→5-1；4-5 pots [15,20,25]，disabled [[0..5],[0..4],[0..3]]，leaf [0,2,3]；4-10 8 池 LILY_PAD25, SEA_SHROOM10, MAGNET5, BLOVER5, CACTUS15, STARFRUIT25, SPLIT_PEA5, PUMPKIN10；start200 slotCap10 initial[] first/replay200 weighted_pool。
  - **ALLOWED_DIFFS 7 仍在（不算通过）**：2-5 miss POLE_VAULTING/NEWSPAPER；2-8/2-9/2-10 miss BACKUP_DANCER；5-8/5-9/5-10 miss IMP（未迁移）。
- 全40关×双窗预览：`work/r11data-preview-run.ps1` 新 tag `r11data_prev_*_43/169`，80 真窗进程 exit0、80 PNG，2-5 正确无街景，其余 39 有街景；`node work/r11data-prev-compare.mjs` → `PREVIEW_LINE_DIFF=0 PRESENT=39 PNG=80 BAD=0 exit_ok=true`。双窗 layout/actors 逐字一致；首轮 count 与上轮同（1-10=15, 2-10=17, 3-5=14, 3-10=16, 4-10=18；4-5=9），全关 count 见 `work/r11data-prev-compare.log`。
- 交互层：本席真实窗口已验证上述邮件/单遍 mower 交互、R129 preview，与 R164 旧断言同跑通过；**未** fresh 跑 R142ChooserStore、R137StoreWide、R159、R160、R69/R70 等（收敛时限截断），不把前轮绿当本轮。

## 6. 未证 / 不能算 PASS（本轮结束状态）

1. **R11-O1/O2 已公开 old-open 残项仍为产品 FAIL**：POGO（及源码同分支的 BALLOON 普通非飞行路径未另动态测）T DropHead/粒子/音效时点；Z_07..Z_10 等已实现普通可达行缺 mowerSquash。Round22 只改 Newspaper 专属路径/单遍循环，没有修这些；整体不能签 PASS。
2. **5-1..5-10 未迁移**（仅路由 40 关）；4-10 从第0波自然打到20/30波→FINAL_SEED_PACKET→CABBAGE_PULT Award→存档→5-1 的完整 UI E2E 未做。
3. **W4 新角色×全部旧植物/弹种/冰/催眠/土豆雷/南瓜/地刺的完整互动矩阵未全量跑**；本轮只测限定的独立探针与 R164。
4. **W1–W3 全套旧探针本轮未全跑**（R69/R70、R122、R139/R140/R141Fog/R141Audio、R151/R153/R155/R156/R158/R160 等）；不能引用前轮绿。
5. **R129 未证面**：默认双窗 404/0、seed1618033988 仅 43 404/0；该 seed 169 及新 seed 1414213562 未完成（本席命令超时截断），不写“所有 seed 双窗全绿”。R129 其余断言沿用其自身；未另排查 R13/R14 探针旧期望。
6. **环境**：en、非全屏、HD off、默认 seed 20261213、800×600/1280×720；未跑 1920×1080、zh-Hans、全屏、高倍速长跑；runner 全部 --mute，音频仅 CueLog/状态不是真听；未运行原版 exe/录屏、未新做 [O]。
7. golden 仅全量 manifest 顺序 30/0；未重测单 case 顺序耦合；2-5 known-reject 仍 rejected。7 条 ALLOWED_DIFFS 仍在。
8. 探针通过不替代正式生产证据；R11 指定项 PASS 仅覆盖其断言；其它历史探针（含 R69/R70、R122、R139/R140、R141Audio/Fog、R151/R153/R155/R156/R158/R160 等）本轮未跑，不把前轮绿当本轮。

## 7. 证据索引

- 门禁：`work/r11data/{build.log,core.log,capability.log,coordinate-gate.log,levelid-gate.log,validate-data.log,selftest.log,save-golden.log}`；仓内 `build/save-golden-run/stdout.log`。
- 官方 R164：`runs/r11data_burn43/run.log`、`runs/r11data_burn169/run.log`（68/0×2）。
- 独立探针（work-only，仅本席副本新增，非主仓）：`work/r11data/repo/src/Dev/R11DataContinuityProbe.{cs,tscn}`；runner `work/r11data/r11data-copy-runner.ps1`；build `work/r11data/probe-build.log`、`probe-build2.log`；结果 `runs/r11data_cont43b/run.log`、`runs/r11data_cont169b/run.log`（7/2×2；S3 POGO、S4 Football 为两条 FAIL）。
- R129：`work/runs/r11data_r129_default_43/run.log`、`…default_169/run.log`、`…1618033988_43/run.log`（404/0）；未完成者不列证据。
- 数据/预览：`work/r11data-audit.mjs` + `work/r11data-audit-{43,169}-console.log`；`work/r11data-preview-run.ps1`、`work/r11data-prev-run-{43,169}.out`、`work/r11data-prev-compare.mjs/.log`；`runs/r11data_prev_*_{43,169}/run.log`+PNG。
- 源锚点 [S]：`Lawn/Zombie.cpp:8635-8651`（BALLOON/NEWSPAPER/POGO DropHead、LawnMoweredZombie）、`:3566-3570`（POGO DropHead→PogoBreak）、`:8639-8642`（POGO DropHead 后 mAltitude=0）、`:8625-8651` 普通 MowDown、`:8586-8617` Puff 表；`Lawn/LawnMower.cpp:208-236` 单遍、`:145-155` chomp=25/50。
- 端口：`src/Actors/ActorInstance.cs:944-950,1456-1480,1527-1548`；`src/Actors/ActorSimulation.cs:558-592,628-651,438-467`；`src/Level/LevelRuntime.Mowers.cs:231-268,325-355`；`src/Presentation/Actors/PlantZombieActors.cs:3040-3122,3177-3240`；`src/Data/GameData/actors.json`（Z06 mowerSquash/ damageStates 行 7413-7663；Z07-10 无 mowerSquash）；`src/Dev/R164BurnReview5Probe.cs:754-910`；`src/Dev/R129PoolPreviewProbe.cs:215-244`。
- 必读已核：`docs/FIDELITY_GATES.md`、`docs/USER_BUG_LEDGER_W1_W3.md` 全 440 行、前 10 轮 30 份独立报告（本席逐轮读 DATA 全文/结论，MECH、VISUAL 读结论与关键 FAIL；RL10 三席全文）、`W4_REVIEW10_NEWSPAPER_MOWER_R171.md`、`W4_REVIEW9_ATTACHED_DEATH_MOWER_R170.md`、`ROUND22_R129_SOURCE_BOTTOM_BOUNDARY_R141.md`、`W4_GOLDEN_RECORD_R141.md`、`W4_LEVEL410_R141.md` 全文。

## 8. 给 lead 的最小行动单

1. **按范围记录**：Round22 指定三链（Z06 T头/T+51报纸臂、single-pass、R129 bottom edge 的43与default双窗）PASS；本轮未发现它们的新回归 FAIL。若只汇报修项可写“指定修项 PASS”。
2. **整体状态仍不能签发布 PASS**：R11-O1/O2 是可复现 old-open 产品差异。若继续收敛，最小修复面为：POGO 的普通 MowDown T 走 DropHead(0)（含 PogoBreak/hasObject/粒子/cue）与 BALLOON 同分支；给 Z_07/Z_08/Z_09/Z_10 等全部已实现普通行补通用 LawnMoweredZombie 数据/解释器路径并补真窗回归。
3. **保留未证清单**：5-x 未迁移、4-10 自然E2E、W4全互动矩阵、W1–W3全套旧探针、R129 seed169 与新 seed、1920/zh/全屏/音频/实机 [O]。不要以本轮绿签整体通过。
