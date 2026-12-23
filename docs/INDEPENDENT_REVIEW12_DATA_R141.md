# W4 独立验证 #12 — 完整性 / 数据 / 交互 / 预览派（R141）

> 代理：w4-review12-data（fresh 第十二轮、只读）。未改 production/test、未 commit；主仓唯一新增为本报告 `docs/INDEPENDENT_REVIEW12_DATA_R141.md`。开工/落报告前 `git status --porcelain` 为空。
> Timeline：tree=tree-cfd2d76d909797a1；task=independent-review。受审快照 `D:\all\项目\PVZGodotZP`，HEAD=`609ac93e7c9e99f36452408e9d86e916b810c8c0`（609ac93，Round24：MowDown 全类型表 — Balloon/Pogo T 头 + 13 个普通类型 mowerSquash + 类型头臂图）。
> 时间：2026-12-24 06:34–06:51 +08:00。语言 en、非全屏、HD off、默认 seed=20261213；800×600 与 1280×720 `-Wide`（visible 1066×600）双窗；runner/独立 probe 都传 `--mute`（音频只按 CueLog/状态，不是人耳）。
> 口径：`[S]`=`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`；`[P]`=本席本轮新 tag/独立 APPDATA/profile 真窗实跑或独立复算；`[W]`=仅在 work-only 副本 `work/r12data/repo` 新增的独立探针。未运行 EN 1.0.0.1051 exe、未新做 `[O]`。
> 证据根 `D:/all/项目/DSH工作区`（下列 `work/…`、`runs/…` 相对此根；仓内路径相对 `D:/all/项目/PVZGodotZP`）。
> 已读：FIDELITY_GATES 全文；USER_BUG_LEDGER 口径/契约/§3–§6 V0–V9（§2 分类清单按主题抽读）；前 11 轮 DATA 报告结论/未证逐轮抽读，RL11 三席（DATA 全文、MECH/VISUAL 结论与相关项）；W4_REVIEW11_ALLTYPE_MOWER_R172.md、W4_REVIEW10_NEWSPAPER_MOWER_R171.md、W4_GOLDEN_RECORD_R141.md、W4_LEVEL410_R141.md（关键节/末尾残余）全文或关键节。

## 0. 结论（先给 lead）

**Round24 的 R11-O1 / R11-O2 修复在本轮 [P] fresh 双窗下 PASS；数据/交互/预览范围内未发现新的产品 FAIL。整体仍不能签发布 PASS（未证清单见 §7）。**

1. **R11-O1（Balloon/Pogo T 头）关闭 — PASS。** fresh 官方 R164 双窗均 **71 pass / 0 fail**。T 时刻 grounded BALLOON 与 POGO 都 `HeadDropped=True/ArmDropped=False`、`Phase=Dying`、`MowerSquashStarted=True`；Balloon 出 `particles/ZombieBalloonHead.png`(g90)+hat+propeller，Pogo 出 `particles/ZombiePogoHead.png`(g90)+paper_glasses；POGO `HasObject=False, Altitude=0` 且 phase 仍 Dying；`zombie_died` 0→2；T+50 无臂/无迟到头；T+51 只出各自的 `reanim/Zombie_outerarm_hand.png` 臂。
2. **R11-O2（13 个普通行补 mowerSquash + 类型图 + 护甲预清）关闭 — PASS（数据全量；dynamic 覆盖见 §3/§4）。** 独立解析 [P]：`actors.json` 33 行中 **23/23 普通分支行 mowerSquash 非空**（Z_01..Z_12, Z_14, Z_16, Z_17, Z_19, Z_22, Z_27..Z_32）；恰 7 行仍 null = `{Z_13, Z_21, Z_23, Z_24, Z_25, Z_26, Z_33}`（Zamboni/Catapult 爆炸特判、Bungee/Gargantuar/Imp/RedEye puff 专属、Boss）。23 行都是 8 帧 / 101 update / 51 tick / 8fps，帧表与 Z_01 基类逐值一致；仅 image 替换，Z_10 Backup 头 scale=0.84（0.8×源 OverrideScale 1.05）。头/臂图与源 DropHead/DropArm override 对应；所有引用图片均存在。
3. **R164 未覆盖的 Round24 新代码：护甲预清 — 本席自写 [W] 真窗探针双窗 11/0 ×2 PASS。** `ActorInstance.ApplyDamage` 的 `kind==Mower && MowerSquash != null` 预清在 T 把 Shield/Helmet 归零：Z_32 Tallnut 头 2200 盔（>1800 mower 伤害）现在也能进 51-tick squash（A1-A3）；实际 READY mower 撞 Z_08 Football（盔 1400）与 Z_07 ScreenDoor（盾 1100）在 T 即清甲并各出源 drop 粒子 `reanim/Zombie_football_helmet3.png` / `reanim/Zombie_screendoor3.png`（B2），T+50 仍在、T+51 完成（B3/B4）；非 mower 500 伤害对照仍由盔吸收 1400→900（C0）。详见 §4。
4. **fresh 门禁全绿。** build 0 errors/108 既有 warnings；Core **1874 passed / 0 failed / 0 skipped**；capability current；隔离 `--validate-data` exit0 `levels=50 … crossIssues=0`；1-1 selftest **239/0**；save golden **30/0**（2-5 KNOWN-REJECT 仍拒绝，未被吞）；CoordinateGate 189 files / LevelIdGate 170 files PASS。
5. **全 50 关数据 + 全 40 关双窗预览 fresh 全绿。** 80 真窗进程 exit0、80 PNG、39 个有街景关（2-5 正确无街景）；两窗 layout/actors 行 0 diff；`PREVIEW_43/169 issues=0`；identity 0、W4 160 波预算 0、chooser 0、streetCapacity 0；4-5 pots [15,20,25]、4-10 8 池权重全对。**7 条既有 allowedZombies 差异仍在**（2-5、2-8..10、5-8..10），不是本轮引入，也不算通过。

**整体仍非发布 PASS。** 5-1..5-10 未迁移（只路由 40/50）、4-10 自然 20 波→FINAL_SEED_PACKET→Cabbage Award→5-1 的完整 E2E 未做、W4 全互动矩阵未全量、W1–W3 全套旧探针本轮未跑、1920×1080/zh-Hans/全屏/HD/多 seed 未证；另有若干历史未证（§7）。本报告只对 609ac93 的 Round24 数据/交互/预览修复签 PASS。

### 本轮换的新方法（相对前 11 轮）

- 没有停在 R164 的 71/0：读新增 Scene G 断言后发现 **护甲预清新代码完全没有被 R164/Core 断言**（R164 只查 squash 标志/时长/kills/头臂粒子；Core 新增 5 facts 也未查 armor）。在 `git archive HEAD` 的 work-only 真窗副本新增 `R12DataInteractProbe`（11 checks）专测这条新路径：Z_32 2200 盔、Z_08/Z_07 实际 READY mower 清甲+落甲粒子、非 mower 对照，双窗 11/0×2。
- 独立逐行对 `HEAD~1` 的 actors.json 做 mowerSquash diff（而不是信提交摘要）：得到 13 行 null→data + 5 行已有行只改 image 的精确变更集（§2.1）。
- 独立解析 [S] MowDown 分支并枚举 33 行、按 override 表逐行核对 image（§2.2），并查源 particles 资源映射 `reanim/Zombie_Jackson_outerarm_hand.png` 等。
- fresh 全 80 预览进程（新 tag） + 全 50 数据重新复算（`work/r12data-audit.mjs` 副本改前缀，不引用前轮 PASS 行）。

## 1. 本席 fresh 门禁（全部本轮实跑，HEAD 609ac93）

| 项 | 实测 | 证据（相对 D:/all/项目/DSH工作区） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.csproj --nologo -v q` | exit0；**108 warnings / 0 errors** | `work/r12data/build.log`、`build-exit.txt` |
| Core 全量（--no-build） | exit0；**1874 passed / 0 failed / 0 skipped** | `work/r12data/core.log`、`core-exit.txt` |
| `CapabilityReport -- --check` | exit0；capability report is current | `work/r12data/capability.log` |
| CoordinateGate / LevelIdGate | exit0；**PASS 189 files** / **PASS 170 files** | `work/r12data/coordinate-gate.log`、`levelid-gate.log` |
| 隔离 `--headless -- --validate-data` | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `work/r12data/validate-data.log` |
| 隔离 1-1 selftest（--mute） | exit0；**passes=239 failures=0** | `work/r12data/selftest.log` |
| headless golden `--golden-saves` | exit0；**GOLDEN SAVE SUMMARY pass=30 fail=0**；2-5 KNOWN-REJECT 仍 rejected | `work/r12data/save-golden.log` |

说明：本席先做 build，随后所有 runner 均 `-NoBuild`；golden 由同一个 fresh build 直接以 Godot console 运行（--headless --fixed-fps 60 --mute -- --golden-saves），无旧日志复用。golden manifest/fixtures 本 commit 未改（git show --stat 无 tests/fixtures/saves）。

## 2. Round24 变更范围与数据完整复核（[P]）

### 2.1 actors.json 与 HEAD~1 的逐行 diff（不读摘要）

`work/r12data/mower-diff.mjs` → `mower-diff.out`：以 `git show HEAD~1:src/Data/GameData/actors.json` 与 HEAD 逐 actorId 比对 mowerSquash（忽略 evidence 文本）：
- **13 行 null→data**：Z_07, Z_08, Z_09, Z_10, Z_11, Z_14, Z_22, Z_27, Z_28, Z_29, Z_30, Z_31, Z_32。
- **5 行已有行只改 image**：Z_12 head→reanim/Zombie_snorkle_head.png；Z_15 head→particles/ZombieDolphinRiderHead.png、arm→reanim/Zombie_outerarm_hand.png；Z_17 head→particles/ZombieBalloonHead.png、arm→reanim/Zombie_outerarm_hand.png；Z_18 head→particles/ZombieDiggerHead.png、arm→particles/ZombieDiggerArm.png；Z_19 arm→reanim/Zombie_outerarm_hand.png。
- 其他已有行的 mowerSquash（Z_01..Z_06、Z_16、Z_20 等）除 evidence 文本外无变化；Z_19 的 mowerSquash.headParticle 参数（g90/angle150..185）在 HEAD~1 已如此，不是 Round24 改动；typeSpecificMowerHead 路径取 damageStates.HeadParticle，不取它。
- 本 commit 的 src 改动集中在 ActorInstance.cs（855-875 护甲预清；1478-1510 BeginMowerSquash 的 Newspaper OR Balloon OR Pogo 条件）、ActorSimulation.cs（644-651 PogoBreak 后恢复 Dying）、PlantZombieActors.cs（3098-3124 typeSpecificMowerHead/全 extras），以及 R164 探针新增 Scene G 与 Core 新增 5 facts。

### 2.2 33 行全表 vs [S] MowDown（`work/r12data/mower-audit.mjs` → `mower-audit.log`）

- [S] `Lawn/Zombie.cpp:8565-8652`：先 Catapult/Zamboni 爆炸（8570-8584）→ Boss 返回（8567）→ puff 分支（8586-8617：DYING/POLEVAULT_IN_VAULT/…/GARGANTUAR/REDEYE/BUNGEE/DIGGER/IMP/YETI/DOLPHIN/BobsledWithSled/Flying/InPool）→ 普通分支（8625-8651）。
- **23 个普通可达行**（Z_01..Z_12, Z_14, Z_16, Z_17, Z_19, Z_22, Z_27..Z_32）全部有 mowerSquash（独立枚举 = data 23/23 all present，issues=0）。
- **仍 null 的 7 行** = Z_13 ZOMBONI、Z_21 BUNGEE_ZOMBIE、Z_23 CATAPULT_ZOMBIE、Z_24 GARGANTUAR、Z_25 IMP、Z_26 BOSS、Z_33 REDEYE_GARGANTUAR；与源分支/特判集合完全一致（`NULL_SET_MATCH true`）。
- 另有 3 个 source 无条件 puff 行（Z_15 Dolphin、Z_18 Digger、Z_20 Yeti）保留了 mowerSquash 数据（旧已有），其 MowDown 走 puff Drop 路径（DamageStates），不走 51-tick squash。Z_14 Bobsled 只有 sled 毁后 walker 才进普通分支；Z_11 Ducky 只在陆上走普通分支；Z_17 only grounded（非 Flying）走普通分支——R164 Scene G 用真实落地/行走夹具验证了两者。
- 源 8625-8650 的 type override 逐行对应：Z_08 Football 头 `particles/ZombieFootballHead.png` / 臂 `reanim/Zombie_football_leftarm_hand.png`；Z_09 Dancer `particles/ZombieDancerHead.png` / `reanim/Zombie_Jackson_outerarm_hand.png`；Z_10 Backup `particles/ZombieBackupDancerHead.png`(0.84) / `reanim/Zombie_dancer_innerarm_hand.png`；Z_14 `particles/ZombieBobsledHead.png` / `reanim/Zombie_bobsled_outerarm_hand.png`；Z_22 `particles/ZombieLadderHead.png` / `reanim/Zombie_outerarm_hand.png`；Z_12 Snorkel `reanim/Zombie_snorkle_head.png`；Z_15 Dolphin `particles/ZombieDolphinRiderHead.png`+outerarm_hand；Z_17 Balloon `particles/ZombieBalloonHead.png`+outerarm_hand；Z_18 Digger `particles/ZombieDiggerHead.png`+`particles/ZombieDiggerArm.png`；Z_19 Pogo `particles/ZombiePogoHead.png`+outerarm_hand；Z_16 Jackbox 臂 `particles/ZombieJackboxArm.png`。这些均被独立脚本逐项断言（PAYLOAD_ISSUES 0）。
- **payload 形状**：所有 26 行 `rateFps=8, updateTicks=101, durationTicks=51, frames=8` 且 frames 数组与 Z_01 基类 JSON 全等；除 image 与 Z_10 头 scale 0.84 外所有粒子字段与基类逐值一致；`mowerSquash.headParticle`/`armParticle` 结构 key 集合一致。
- **资产**：26 行全部 headParticle/armParticle image 都在 `assets_local/generated/startup_slice`（particles→images/；reanim→reanim/textures/）找到（MISSING_ASSET 0）。新引用的 `ZombieLadderHead.png`（6705 B）在本地 startup_slice 已存在且等同 research `asset-pipeline/en/particles/ZombieLadderHead.png`；它和所有 assets_local 一样是本地 ignored 资产，随本机交付存在，git clean checkout 需重做本地覆盖（历史同口径）。
- 源 `PvzpParticle.cpp:913`：`mParticleScale = aParticleScale * mScaleOverride`，故 Backup `0.8×1.05=0.84` 正确（不是 1.05 绝对值）。
- Balloon / Pogo damageStates 断言：Z_17 head g90/150..185 + extras [`reanim/Zombie_balloon_hat.png`,`reanim/Zombie_balloon_propeller.png`]，hidePrefixes 含 `anim_hat`/`hat`；Z_19 head g90/150..185 + extras [`reanim/Zombie_paper_glasses.png`]（与源 Zombie.cpp 3571-3576、3566-3570、3549-3589 对应）。PogoBreak 置 `HasObject=false`、Altitude=0 后 `Phase` 回 Dying（ActorSimulation.cs:644-651）。

## 3. 官方 R164 fresh 双窗（[P]）

| 窗口 | 结果 | 证据 |
| --- | --- | --- |
| 800×600（`r12data_burn43`） | **71 pass / 0 fail, exit0** | `runs/r12data_burn43/run.log` |
| 1280×720 -Wide（`r12data_burn169`） | **71 pass / 0 fail, exit0** | `runs/r12data_burn169/run.log` |

新增 Scene G（`src/Dev/R164BurnReview5Probe.cs:912-1034`）在本轮 fresh 日志原文（两窗同值，仅窗口/像素字段异）：
- T: `R11-O1 T: grounded BALLOON + POGO normal MowDown immediately DropHead with own ds head/extras … detail=squash … kills=6/0 cues zombie_died 0->2 balHead=True balArm=False pogHead=True pogState=Dying pobg=False alt=0 sdHead=False fbHead=False dnHead=False bkHead=False`
- T+50: `R11-O1/O2 T+50: all six still 51-tick squash ticks=50; … cues 2->2 headAlive=True/True arms=0`
- T+51: `R11-O2 T+51: Z07/Z08/Z09/Z10 all squash complete 51 with own type head+arm images (Backup scale .84), Balloon/Pogo only arms; 10 limb cues … arms=6 armCounts outer=2/football=1/dancer=1/backup=1/generic=1 … backupScale=0.84 oldHeadsAlive=True/True`

R164 的旧场景（R10-M02 单遍、Z_06 Newspaper 等）在同一个 71/0 中仍绿；说明 Round24 的预清未打破 newspaper 的 T 掉头＋rip/surprise、T+51 报纸左臂 override。

## 4. 独立 work-only 真窗探针 — 护甲预清（[W]，本轮新方法）

`work/r12data/repo` = r11 真窗副本的 .godot 构建缓存 + `git archive HEAD` 全量源码覆盖；仅新增 `src/Dev/R12DataInteractProbe.cs`(+.tscn)，非主仓。双窗日志：
- 800×600 `runs/r12data_probe43/run.log` → `R12DATA INTERACT SUMMARY tag=r12data_probe43 pass=11 fail=0 wide=False`，META exit0。
- 1280×720 -Wide `runs/r12data_probe169/run.log` → `… tag=r12data_probe169 pass=11 fail=0 wide=True`，META exit0。
- 构建 `work/r12data/probe-build.log` 0 errors；runner `work/r12data/r12data-copy-runner.ps1`。

| 检查 | 实测（双窗同值） |
| --- | --- |
| A0 Z_32 fixture | `helmet=2200/9 hp=270 alive=True sq=False`（data-only 行，但 Spawn/ActorSimulation 可运行） |
| A1 Z_32 mower 1800 | `died=True sq=True helmet=0/0 hp=0 phase=Dying removed=False imm=False` — **没有预清时 1800 会被 2200 盔全吸收、squash 不会发生** |
| A2/A3 | T+50 `removed=False ticks=50`；T+51 `removed=True ticks=51 helmet=0/0` |
| B0/B1 | Z08 helmet 1400/type3、Z07 shield 1100/type1；二者 overlap READY mower（mowerX=-21, kills=0, Idle） |
| B2 实际 mower T | `fbSq=True sdSq=True fbHelm=0/0 sdShield=0/0 kills=2 helmParticle=True doorParticle=True imgs=[reanim/Zombie_football_helmet3.png,reanim/Zombie_screendoor3.png]`；`HelmetDropParticleSuppressed=False, ShieldDropParticleSuppressed=False` |
| B3/B4 | T+50 两者 ticks=50 not removed；T+51 removed ticks=51、护甲仍 0 |
| C0 非 mower 对照 | Z08 普通 500 伤害：`died=False helmet=900/3 hp=270 sq=False`（盔仍正常吸收，预清门只在 Mower） |

这同时验证了 Round24 的 `ActorInstance.cs:855-875` 预清会令呈现层按源在 T 生成护甲掉落粒子（源 8625-8626 DropShield(0)/DropHelm(0)），且未破坏非 mower 伤害路径。R164 与 Core 新增断言都没有覆盖这一新代码路径；本 probe 为 fresh 独立证据。

## 5. 全 50 关数据 / 全 40 关 preview（fresh [P]）

- `work/r12data-audit.mjs 43|169`（RL11 审计脚本的 r12data 前缀副本；读取本轮 `runs/r12data_prev_*` 日志，不引用旧轮）→ `work/r12data-audit-43-console.log`、`-169-console.log`（均 exit0）：
  - `IDENTITY issues=0 schema={"v2":9,"v3":41,"other":0} caps={"true":40,"false":1,"none":9} routed=40 nextBad=0 rewardBad=0`
  - `WAVE_COUNT_DIFFS 0`；`W4_BUDGET_DIFFS 0 wavesChecked=160`；`W4_CHOOSER_DIFFS 0`；`STREET_CAPACITY issues=0`
  - `4-5 stages pots=[15,20,25] disabled=[[0..5],[0..4],[0..3]] leaf=[0,2,3] result=OK`；`4-10 conveyor pool=…poolBad=0 start=200 slotCap=10 initial=[] first/replay=200 mode=weighted_pool`；`W4_REWARDS 4-10=["CABBAGE_PULT"]->5-1`
  - `PREVIEW_43 issues=0 present=39` / `PREVIEW_169 issues=0 present=39`
  - **`ALLOWED_DIFFS 7`**：2-5 miss [POLE_VAULTING_ZOMBIE,NEWSPAPER_ZOMBIE]；2-8/2-9/2-10 miss [BACKUP_DANCER]；5-8/5-9/5-10 miss [IMP]（均为既有、未迁移/设计差异，不算通过）。
- 全 40 关 × 双窗 preview（`work/r12data/r12data-preview-run.ps1`，新 tag `r12data_prev_<area><sub>_43|169`，每关独立 APPDATA/profile、`--scene=res://src/Scenes/LevelScene.tscn --seed=20261213`）：**80 进程 exit0、80 PNG、39 街景（2-5 正确无街景）**。逐关双窗 `layout`/`actors` 行 compare → `work/r12data-prev-compare.log`：`PREVIEW_LINE_DIFF=0 PRESENT=39 PNG=80 BAD=0`、`exit_ok=true`。
- count 与 RL11 同：1-10=15, 2-10=17, 3-5=14, 3-10=16, 4-10=18, 4-5=9；其余 39 关计数见 compare 日志。2-5（Whack）无 street preview 正确。

## 6. 交互 / 老项（本轮范围）

- **mower puff 路径未被预清误伤**：`LevelRuntime.Mowers.cs:371-448` 在 ApplyDamage 之前先判 `snapshot.IsMowDownPuff` → `ApplyMowDownPuffDropParts` + KillActorWithLoot（不经过新预清）；R164 的旧 puff/burn/Digger Scene 在 71/0 中仍绿。
- **Z_06 Newspaper 交互**：预清后 `newspaperRip` 用预清前捕获状态，`ShieldHealth <=0` 仍触发 StopEating/RNG、newspaper_rip、surprise；R164 原 R9/R10 场景 fresh 全绿（71/0）。
- **护甲类交互**：Z_07 ScreenDoor(盾1100)/Z_08 Football(盔1400) 在 T 清甲+落甲粒子两项独立实测（§4 B2）。Z_22 Ladder 盾 500、Z_32 Tallnut 盔 2200、Z_28 Wallnut 盔 1100 等 data-only 行数值由独立审计确认（无自然关卡允许，未跑自然出怪 E2E）。
- **旧已修 MowDown 链**：R10 single-pass、R10-M01 Newspaper T 头/T+51 报纸臂、R11-O1/O2 都在本轮 R164 71/0 内。旧 7 条 allowed 差异 / 未迁移 5-x 不在本轮 PASS。

## 7. 未证 / 不能算 PASS（本轮结束时）

1. **5-1..5-10 未迁移，仅 40/50 路由**；4-10 自然首轮 20 波→FINAL_SEED_PACKET→Cabbage Award→5-1 的完整 UI E2E 未做；银向日葵（5-10）未做。
2. **全 23 普通行未逐一行 fresh 真窗双窗动态**。本轮快照 dynamic 直接覆盖：R164 Scene G = Z_17/Z_19/Z_07/Z_08/Z_09/Z_10（另旧场景 Z_06/Z_01/Z_07/Z_09/Z_18 等）；本席探针 = Z_32（actor 级直接 ApplyDamage）+ Z_08/Z_07（实际 READY mower）。**Z_14 Bobsled walker 仅数据/Core 枚举，未单独真窗 fixture；Z_11/Z_22/Z_27..Z_32 只做数据与（Z_32 的）状态级验证，它们无 reanim/DamageStates，视觉不可证**；Z_11/Z_22/Z_27..Z_32 目前不在任何已路由关 allowedZombies 中。
3. **W4 新角色×全部旧植物/弹种/冰/催眠/土豆雷/南瓜/地刺完整互动矩阵未全量跑**；以后 mower 改动仍需回归。
4. **本轮只 fresh 跑了 R164 与自写 probe**；没有 fresh 跑 R159/R160/R142ChooserStore/R137StoreWide/R129/R69/R70/R131/R151/R155/R156 等旧探针（因此不能引用其旧绿当本轮绿）。R129 的新 seed、seed 1618033988 的 169 等本轮未跑。
5. **环境**：en、非全屏、HD off、默认 seed 20261213；未跑 1920×1080、zh-Hans、全屏、高倍速长跑；所有 runner `--mute`，音频只 CueLog 非人耳；未运行原版 exe/未新做 [O]。
6. **历史残余不声明关闭**：7 条 allowedZombies 差异；golden 仍只全量 manifest 顺序（单 case 顺序耦合未重测）；旧报告中的其它残项（如 Digger aRenderOffset、normal-death sound timing、4-10 雨点 splash/circle、midlevel stormy 恢复等）本轮未复核；本席不把它们算 PASS。
7. Z_32/Z_28 等 data-only 行无视觉；本席 probe A 只验证状态/时序，不能证明其“看起来对”。Z_19.mowerSquash.headParticle 的 DS 参数是 HEAD~1 已有（不被 typeSpecific 路径使用）；无新 bug。

## 8. 证据索引（相对 D:/all/项目/DSH工作区 与 仓内）

- 门禁：`work/r12data/{build.log, core.log, capability.log, coordinate-gate.log, levelid-gate.log, validate-data.log, selftest.log, save-golden.log}` 及各 `*-exit.txt`；`work/r12data/gates.ps1`。
- 官方 R164：`runs/r12data_burn43/run.log`、`runs/r12data_burn169/run.log`（各 71/0）；`work/r12data/burn43.out`、`burn169.out`。
- 独立 probe：`work/r12data/repo/src/Dev/R12DataInteractProbe.cs`（work-only）、`work/r12data/r12data-copy-runner.ps1`、`work/r12data/probe-build.log`、`runs/r12data_probe43/run.log`、`runs/r12data_probe169/run.log`（各 11/0）。
- 数据审计：`work/r12data/mower-audit.mjs/.log`；`work/r12data/mower-diff.mjs/.out`；`work/r12data/actors-prev.json`（HEAD~1 dump）；`work/r12data/mower-extras.out`。
- 全 50/预览：`work/r12data-audit.mjs`；`work/r12data-audit-43-console.log`、`-169-console.log`（同时写同名 .log）；`work/r12data/r12data-preview-run.ps1`、`work/r12data/preview43.out`、`preview169.out`；`work/r12data-prev-compare.mjs/.log`；`runs/r12data_prev_*_{43,169}/run.log` + 80 PNG。
- 源锚点 [S]：`Lawn/Zombie.cpp:8565-8652`（MowDown 全表）、`:3549-3589`（DropHead override/extras）、`:3828-3882`（DropArm）、`:9293-9302`（UpdateMowered）；`Lawn/LawnMower.cpp:208-236`；`PvzpLib/PvzpParticle.cpp:913`（scale override）。
- 端口锚点：`src/Actors/ActorInstance.cs:855-875,1478-1510`；`src/Actors/ActorSimulation.cs:638-652`；`src/Presentation/Actors/PlantZombieActors.cs:3098-3124`；`src/Data/GameData/actors.json`（mowerSquash 26 行）；`src/Dev/R164BurnReview5Probe.cs:912-1034`；`tests/…/W4BurnDieNoLootBobsledR164Tests.cs`（W4Burn 32 facts / Core 总 1874）。

## 9. 给 lead 的最小行动单

1. 可将 Round24 的 R11-O1 / R11-O2 记为 **关闭（PASS）**：数据 23 行全、双窗 R164 71/0、自写 probe 11/0×2、门禁与 80 预览全绿；本轮数据/交互/预览未发现新的产品 FAIL。
2. 不要写“整体发布 PASS”，保留 §7：5-x 未迁移、4-10 自然 E2E、其余 23 行未逐行真窗动态、W4 全互动矩阵、旧探针全集、1920/zh/全屏/HD/多 seed/[O]。
3. 若继续下一轮，最值得新测的是 Z_14 Bobsled walker 的 fresh 正常分支 mower fixture，以及 data-only 行在以后真正实现后的视觉验证；本轮它们只能算数据/Core 通过。
