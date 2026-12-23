# W4 独立验证 #8 — 完整性 / 数据 / 交互 / 预览派（R141）

> 代理：`w4-review8-data`（fresh 第八轮、只读）。未改 production/test、未 commit；主仓唯一新增为本报告。
> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`。
> 受审快照：`D:/all/项目/PVZGodotZP`，HEAD=`f8f3ec5756d2ca817ecfce91cbcac03b9d91c8cc`（`f8f3ec5`，round16 r167：第七轮 review 修复后）。开始/收尾 `git status --porcelain` 均空（主仓随后只有本报告新增）。
> 时间：2026-12-24 04:41–04:57 +08:00。语言 en；非全屏；除注明 HD/seed 外为默认 seed 20261213、HD off。
> 口径：`[S]`=本地 PvZ-Portable `work/pvz_research/_src/PvZ-Portable/src`（GOTY）；`[P]`=本席本轮 fresh 真窗实跑/独立复算。本席未运行 EN 1.0.0.1051 exe，未新做 `[O]` 反编译。
> 证据根：`D:/all/项目/DSH工作区`（`work/…`、`runs/…` 相对此根；仓内路径相对 `D:/all/项目/PVZGodotZP`）。

## 0. 结论（先给 lead）

**本轮指定范围无新 FAIL；第七轮数据/机制/视觉席列的修复项已在本快照以 fresh 证据关闭。整体仍不能签发布 PASS（未证清单见 §5，另有 7 条既有 allowedZombies 差异不算通过）。**

1. **门禁全部 fresh 通过**：`git status` 空、HEAD=f8f3ec5；build exit0（0 errors / 108 既有 warnings）；Core **1860 passed / 0 failed / 0 skipped**；capability current；CoordinateGate PASS **189 files**、LevelIdGate PASS **170 files**；isolated `--validate-data` exit0（levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 **crossIssues=0**）；isolated 1-1 selftest **239 pass / 0 fail**；save golden **pass=30 fail=0** exit0（42983 ms；2-5 known-reject 仍 rejected）。
2. **回放链 fresh 双窗**：R69 **207/0、207/0**；R70 **83/0、83/0**；R159 4-10 **61/0、61/0**。均 exit0（800×600 / 1280×720 -Wide）。
3. **R129 seed（R7-P1 关闭）**：default **404/0 ×2**；HD+seed 424243 **412/0 ×2**；seed **987654321 408/0 ×2**（修前为 406/2，两条均 Z_08#10 边界断言）。3-2 Z_08#10 在源合法格 `(4,3)`，col=4 纯右缘接触被新 source-derived 规则放行（43 `pixels=7683 bbox=(691,325)-(799,461) boundaryHits=42 rightHits=42 col=4`；169 `pixels=11095 bbox=(1149,390)-(1279,554) boundaryHits=51 rightHits=51 col=4`），`pixels>=60` 保留。
4. **全 40 关预览 × 双窗 fresh**：80/80 进程 exit0、80 PNG；39 个有街景关（2-5 Whack 正确无街景）；`PREVIEW_LINE_DIFF=0 PRESENT=39 PNG=80 BAD=0 exit_ok=true`；独立源公式复算 **PREVIEW_43 issues=0 / PREVIEW_169 issues=0**。全 50 关数据：identity 0、W4 160 波预算 0、chooser 0、streetCapacity 0、next/reward 0；4-5 pots `[15,20,25]`、4-10 conveyor 8 项权重 0 diff（仅 7 条既有 allowed 差异保留，见 §3）。
5. **第七轮修复复核（本席 [P]）**：R7-V1 OneShot 帧位置、R7-01 READY mower 无头/Bungee gate、R7-D1 Balloon overlap>20、R7-D2 Zamboni/Catapult MowDown 爆炸、R7-02 Newspaper DropShield rip+surprise、R7-P1 边界断言——全部由 fresh **R164 48/0 ×2**（新增断言逐条 PASS）与 Core 新 3 facts 支持。R164 日志原文见 §2.2。
6. **两条音频旧红本轮 fresh 也转绿**：AudioRngR45 **33 checks / 0 fail**；FoleyLiveProgressR50 **20 checks / 0 fail**（runner `--mute`，状态/Cue 层；非人耳）。R45 覆盖 73 cue 目录；R50 修的是探针墙钟假设而不是产品断言（见 `docs/ROUND16_AUDIO_REDFIX_R141.md`）。

### 本轮换的方法（相对前七轮的增量）

- 所有探针/预览都用新 tag `r8data_*`、独立 APPDATA/profile、`-NoBuild`；本轮共 **96 个新进程**（80 预览 + 16 探针）全部 exit0。不引用前轮 PASS 行。
- R129 以 **987654321 重跑双窗**（R7-P1 的直接复验），并以 HD+424243、default 各双窗回归；三者都读了实际像素行（col=4）。
- 自写/复制 `work/r8data-audit.mjs`（沿用前轮骨架，只改 tag 前缀）直接从 C++ `gZombieDefs`/`gZombieWaves`/`gZombieAllowedLevels` 与 Board 预算公式重算，不读旧审计日志；对本轮 fresh 80 个预览日志逐关重算 count/mix。
- **新数据完整性核对**：独立解析 `src/Data/GameData/particles.json` 与 research `CatapultExplosion.json`：systems=41（名称 41 个唯一）、catapult_explosion emitterCount=6 且 6/6 emitter 逐字段 JSON 相等；其引用的 5 个 image mapping 全部有定义，3 个新 mapping 及 2 个旧 mapping 的 PNG 均存在于本地 startup_slice（其中 `Zombie_catapult_pole_damage.png` 本次新补）。[P]
- R164 由上一轮 41 项增为 **48 项**并双窗重跑（包含 R7-V1/01/D1/D2/02 的时点、坐标、事件、cue、粒子节点/绘制数断言）；Core 由 1857 增为 **1860**（3 个 R7 纯函数/状态 fact）。
- R129 新边界断言按 **slotColumn == gridColumns-1 且只在右缘** 推导（不再按 actor id 或 16px 魔数），保留 left/top/bottom 与非最右列右缘的 0 容忍（`src/Dev/R129PoolPreviewProbe.cs:233`）。

## 1. 本席 fresh 实跑（[P]）

| 项 | 实测 | 日志 |
| --- | --- | --- |
| 基线 | `git status --porcelain` 空；HEAD=`f8f3ec5…` | 本会话 |
| Build | exit0；0 errors / 108 warnings | `work/r8data-build.log` |
| Core 全量 | **1860 passed / 0 failed / 0 skipped**（13 s） | `work/r8data-core.log` |
| Capacity `--check` | exit0；`capability report is current` | `work/r8data-capability.log` |
| CoordinateGate / LevelIdGate | exit0；PASS 189 files / PASS 170 files | `work/r8data-coordinate-gate.log`、`work/r8data-levelid-gate.log` |
| Godot `--validate-data`（隔离 APPDATA） | exit0；`LEVELS OK levels=50 … crossIssues=0` | `work/r8data-validate-data.log` |
| 1-1 selftest（隔离 APPDATA） | exit0；`LEVEL SELFTEST done passes=239 failures=0` | `work/r8data-selftest.log` |
| golden 全量 | exit0；`GOLDEN SAVE SUMMARY pass=30 fail=0`（42983 ms） | `work/r8data-save-golden.log` |
| 40 关预览 ×2 | 80/80 exit0、80 PNG、39 街景、line diff 0 | `work/r8data-prev-run-{43,169}.out`、`work/r8data-prev-compare.log` |
| 源数据/预览复算 | 两窗 `FINAL identity=0 w4Budget=0 w4Chooser=0 streetCap=0 previews=0 nextBad=0 rewardBad=0` | `work/r8data-audit-{43,169}.log` |
| R164 burn review 48 | 48/0、48/0；exit0 | `runs/r8data_burn_{43,169}/run.log` |
| R159 4-10 | 61/0、61/0；exit0 | `runs/r8data_159_{43,169}/run.log` |
| R69 Dave resume | 207/207、207/207；exit0 | `runs/r8data_r69_{43,169}/run.log`（隔离产物 `work/r8data-r69-{43,169}-isolated`） |
| R70 WalletSync | 83/83、83/83；exit0 | `runs/r8data_r70_{43,169}/run.log`（隔离产物 `work/r8data-r70-{43,169}-isolated`） |
| R129 default seed | 404/0、404/0；exit0 | `runs/r8data_r129_def_{43,169}/run.log` |
| R129 HD+seed424243 | 412/0、412/0；exit0 | `runs/r8data_h129_{43,169}/run.log` |
| R129 seed987654321 | 408/0、408/0；exit0 | `runs/r8data_s129_{43,169}/run.log` |
| AudioRngR45 | 33 checks / 0 fail；exit0 | `runs/r8data_audiorng45_43/run.log` |
| FoleyLiveProgressR50 | 20 checks / 0 fail；exit0 | `runs/r8data_foley50_43/run.log` |

runner：`work/r5vis-runner.ps1`（R129 带 `-Seed/-Hd`）与 `work/r142-chooser-rerun.ps1`；均 `--mute`、每 tag 隔离 APPDATA/profile；R69/R70 经 `R7_EXTRA_ARG` 显式 `--r69-out=`/`--r70-out=` 隔离（避免上一轮 author 的并发默认 out 互写，本席未复现该环境问题）。全套脚本 `work/r8data-suite.ps1`、输出 `work/r8data-suite.out`（16 个 tag 全 exit0）。

## 2. 第七轮修复的 fresh 复核（R7-V1 / R7-01 / R7-D1 / R7-D2 / R7-02 / R7-P1）

### 2.1 源与实现逐条（[S]+端口）

- **R7-V1**：`[S] Reanimator.cpp:434` 每 100Hz `mAnimTime += 0.01*mAnimRate/mFrameCount`；`:908-928` `GetFrameTime` 对非 `*_FULL_LAST_FRAME` 用 `mFrameCount-1`，即 framePos=`mAnimTime*(N-1)`，`PLAY_ONCE` 在 mAnimTime>=1 时 mDead。端口新增 `src/Actors/OneShotReanimRules.cs:15` `FramePosition`（loop 取小数、非 loop clamp），`src/Presentation/Reanim/OneShotReanimEffect.cs:74` 改为调用；`TotalUpdates=ceil(N*100/rate)` 不变。与源公式逐项一致。
- **R7-01 / R7-D1**：`[S] LawnMower.cpp:225-233`：overlap>`0`（Balloon `>20`）后，只有 `mMowerState != MOWER_READY || (type != BUNGEE && mHasHead)` 才 MowZombie。端口 `src/Level/LevelRuntime.Mowers.cs:338-353` 在既有过滤后加 `if (mower.Phase==Idle && !MowerReadyCanTrigger(HeadDropped, IsBungee)) return false;`，并用 `overlapX > MowerOverlapThreshold(IsBalloon)`（`src/Actors/CombatDamage.cs:147,151`）。`MowerPhase.Idle` 即 READY（`LevelRuntime.cs:25-32`）；`IsBalloon = Definition.Balloon is not null` 在 actors.json 仅 Z_17 为真（本席独立查）。Running 分支仍允许无头/Bungee（源语义），Idle 分支原 `HeadDropped` 预过滤保留。
- **R7-D2**：`[S] Zombie.cpp:8570-8584` 在 Puff 表前对 CATAPULT/ZAMBONI 做 `AddPvzpParticle(X+80,Y+60,mRenderOrder+1,CATAPULT_EXPLOSION/ZAMBONI_EXPLOSION)+PlayFoley(EXPLOSION)+DieWithLoot`。端口 `src/Level/LevelRuntime.Mowers.cs:399-414` 在 `mower_splat` 后、Puff 前按 `snapshot.IsCatapult||IsZamboni`（`ActorInstance.cs:537`，CATAPULT 额外按 LegacyId，因 Z_23 数据无 catapult 组件）发 Particle 事件 + `explosion` cue + `KillActorWithLoot`，不设 MowerSquash。particles.json 新增 `catapult_explosion`（6 emitters，与 research JSON 6/6 相等）并把 3 个缺失 image mapping 补进 `images` 表。
- **R7-02**：`[S] Zombie.cpp:7564-7590` NEWSPAPER `DropShield(0)` 会 PlayFoley(`FOLEY_NEWSPAPER_RIP`) 且 flags=0 时 AddAttachedReanim(`REANIM_ZOMBIE_SURPRISE`)；`MowDown` 的 `DropShield(0U)`（`:8612`）调用它。端口 `src/Actors/ActorSimulation.cs:1123-1129` 对 `droppedShield == ArmorFoley.ShieldNewspaper` 发 `newspaper_rip` cue 与 `OneShotReanim` 事件 `Zombie_surprise||12|0`（坐标 `X+VisualRootOffsetX-11, Y+VisualRootOffsetY, z=row*10+2`）。
- **R7-P1**：`src/Dev/R129PoolPreviewProbe.cs:233` 改为 `PreviewBoundaryAllowed(slotColumn,gridColumns,mask)`：仅 `mask.BoundaryHits==0`，或 `slotColumn==gridColumns-1 && RightHits==BoundaryHits`；调用方传 `rt.StreetSlots[i].Column` 与 `rt.Definition.Intro.StreetZombies.GridColumns`，`pixels>=60` 未动。是探针口径修正，未改产品预览坐标。

### 2.2 [P] 实测原文（R164 双窗 48/0；43 与 169 的 detail 数值相同）

- `R164 BURN PASS R7-V1 Puff PLAY_ONCE frame positions at 37/50/60/70/74 ticks match source mAnimTime*(N-1) (N9 rate12), alive through 74, gone at 75 detail=c37=3.947 c50=5.333 c60=6.4 c70=7.467 parts70=1 c74=7.893 alive75=False`
- `R164 BURN PASS R7-01 READY mower does not trigger on headless alive Z_01 overlap: stays Idle/kills0, zombie alive detail=head=True alive=True hp=70 removed=False kills=0/0 mower=Idle x=-20`
- `R164 BURN PASS R7-D1 Balloon overlap=10 (<20) at READY mower does not trigger: stays Idle/kills0, balloon alive detail=flying=True alive=True removed=False x=-17 bodyLeft=36 kills=0/0 mower=Idle`；`PASS R7-D1 Balloon overlap=25 (>20) triggers READY mower: balloon Puff-immediate removed, kills+1 detail=removed=True phase=Dead immediate=True squash=False kills=1/0 guard=1 x=-32`
- `R164 BURN PASS R7-D2 Zamboni mower hit takes special zamboni_explosion+explosion+DieWithLoot immediately (no MowerSquash), particle drawn detail=removed=True phase=Dead immediate=True squash=False kills=2/1 events 2->3 cue 0->1 cloud=zamboni_explosion/drawn3 guard=42`
- `R164 BURN PASS R7-D2 Catapult mower hit takes special catapult_explosion+explosion+DieWithLoot immediately (no MowerSquash), imported particle drawn detail=removed=True phase=Dead immediate=True squash=False kills=3/2 events 3->4 cloud=catapult_explosion/drawn3 guard=64`
- `R164 BURN PASS R7-02 headless burning newspaper mower puff DropShield(0): shield cleared, rip cue played, Zombie_surprise event+node spawned, immediate death detail=shieldBefore=150 shieldAfter=0/0 burned=True removed=True rip 0->1 surprise 1->3 node=True guard=69`

Core 新 3 facts（同一 build 全量 1860/0 内）：`R7_V1_OneShotFramePosition_UsesSourcePlayOnceMapping`（Puff 9@12：1→.106667、37→3.946667、70→7.466667、74→7.893333、75→8；Dirt 25@24 total105、Surprise15@12 total125；LOOP 75→0/76→.106667）、`R7_01_MowerReadyAndBalloonOverlapRules`、`R7_02_NewspaperHeadlessBurnPuff_DropShieldEmitsRipAndSurprise`。

R7-03（信息，不是 FAIL）仍保留：`DropArmForMowDownPuff` 对 DolphinRider 按类型一刀切而源按 phase；上一轮认定当前主流程不可达，本轮未找到可达反例，不升 PASS/FAIL。

### 2.3 数据文件独立核对（新方法）

- `src/Data/GameData/particles.json`：`systems` 为 41 个键（41 个唯一名，含新增 `catapult_explosion`）；读其 `emitterCount=6`、`emitters.length=6`，与 `work/pvz_research/asset-pipeline/out/particles/CatapultExplosion.json` 的 6 个 emitter **逐个 JSON 相等（0 diff）**，image 序列 `IMAGE_EXPLOSIONCLOUD, IMAGE_REANIM_ZOMBIE_CATAPULT_MANHOLE, IMAGE_ZOMBOSS_PARTICLES, IMAGE_REANIM_ZOMBIE_CATAPULT_POLE_DAMAGE, IMAGE_REANIM_ZOMBIE_CATAPULT_BASKETBALL, IMAGE_EXPLOSIONCLOUD`。
- 新增 mapping（在 particles.json 的 `images`）：`IMAGE_REANIM_ZOMBIE_CATAPULT_MANHOLE → reanim/Zombie_catapult_manhole.png`、`…POLE_DAMAGE → reanim/Zombie_catapult_pole_damage.png`、`…BASKETBALL → reanim/Zombie_catapult_basketball.png`；旧 `IMAGE_EXPLOSIONCLOUD`、`IMAGE_ZOMBOSS_PARTICLES` 均有定义。本席在本机 `assets_local/generated/startup_slice` 找到 5 个对应 PNG（非零长度）。
- 注意：`assets_local/*` 被 gitignore，`Zombie_catapult_pole_damage.png` 只在本机资产根，未入库；从旧 manifest 重建资产根必须能再次从 research 复制（作者 `W4_REVIEW7_ONESHOT_MOWER_R167.md:57` 已列）。`Z_23 CATAPULT_ZOMBIE` 仍是 `CURRENT_CAPABILITIES.md:104` 的 dataOnly（无 catapult 组件，非本轮新增），本轮仅用其 LegacyId 支路验证 mower 特殊分支；不宣称它是可玩角色。

## 3. 全 50 关数据 / 全 40 关预览独立复算（r8data-audit.mjs，[P]）

`node work/r8data-audit.mjs 43/169` 两窗一致（直接读 C++ 表与 fresh runs 日志）：

- `TABLE defs=33 allowed=33 waves=50 levels=50 plants=49 zombies=33`；`IDENTITY issues=0 schema={"v2":9,"v3":41,"other":0} caps={"true":40,"false":1,"none":9} routed=40 nextBad=0 rewardBad=0`；`WAVE_COUNT_DIFFS 0`。
- `W4_BUDGET_DIFFS 0 wavesChecked=160`（4-1..4-10 10 关 × 16 波/关，对 Board 预算逐字段）；`W4_CHOOSER_DIFFS 0`；`STREET_CAPACITY issues=0`（10/20/30/40 关 18，3-5=15，其余默认 10，2-5 无街景）。
- 奖励链：`4-1 PLANTERN→4-2 CACTUS→4-3 BLOVER→4-4 taco→4-5 SPLIT_PEA→4-6 STARFRUIT→4-7 PUMPKIN→4-8 MAGNET_SHROOM→4-9 []→4-10 CABBAGE_PULT→5-1`。
- special：1-5 wallnut_bowling/conveyor、1-10 conveyor、2-5 whack locked cap3、2-10 conveyor、3-5 little_trouble/conveyor、3-10 conveyor、4-5 scary_potter locked cap1、4-10 conveyor；4-5 pots `[15,20,25]`、disabled `[[0..5],[0..4],[0..3]]`、leaf `[0,2,3]`；4-10 conveyor `LILY_PAD25,SEA_SHROOM10,MAGNET_SHROOM5,BLOVER5,CACTUS15,STARFRUIT25,SPLIT_PEA5,PUMPKIN10` 8 项 0 diff，`start=200 slotCap=10 initial=[] firstCountdown=200 replay=200 mode=weighted_pool`。
- `ALLOWED_DIFFS 7` **仍不算通过**（与前七轮逐字相同，非本轮新增）：2-5 miss POLE_VAULTING/NEWSPAPER（Whack 专用表）；2-8/2-9/2-10 miss BACKUP_DANCER（源 `mPickWeight=0`，Dancer 生成型非波次可选；本席读 `Zombie.cpp:93` 确认）；5-8/5-9/5-10 miss IMP（未迁移）。
- `PREVIEW_43 issues=0 present=39`、`PREVIEW_169 issues=0 present=39`（39 个有街景关的 count、per-type clamp、candidate 总数、mix 全等；2-5 无街景正确）。

**预览 sweep**：`work/r8data-preview-run.ps1` 以 40 关 × 2 窗、每关独立 profile（全解锁、该关 Level）新跑；`work/r8data-prev-compare.log` 原文 `PREVIEW_LINE_DIFF=0 PRESENT=39 PNG=80 BAD=0`、`exit_ok=true`。各关 count（43=169）：1-1..1-10 `5,10,9,9,9,9,8,9,9,15`；2-1..2-10 `9,9,9,9,—,9,10,9,10,17`；3-1..3-10 `10,12,9,12,14,11,11,9,11,16`；4-1..4-10 `10,11,10,10,9,10,11,10,11,18`。重点 1-10=15、2-10=17、3-10=16、4-10=18、4-5=9；双窗 `LEVEL street preview layout/actors` 行逐字相同。

## 4. 交互/预览已覆盖与未覆盖的界限

- 本轮真实交互证据（[P]）：R164 的 mower × headless Z_01 / Balloon Z_17 边缘重叠 / burning Newspaper Z_06 / Zamboni Z_13 / Catapult Z_23 / Digger puff 等；R159 的 4-10 stormy/rain/conveyor/Intro pause；R129 的 3-1..3-10 池预览 actor/像素/重开；40 关全部街景预览。
- **没有全量跑的**：W4 新角色×全部旧植物/弹种/冰/催眠/土豆雷/南瓜/香蒲/地刺等的完整互动矩阵（§5）。不能把上面子集写成矩阵已过。

## 5. 未证 / 仍不能算 PASS（本轮结束状态）

1. **5-1..5-10 未迁移**：只路由 40 关；没有从 4-10 自然打完 20/30 波→FINAL_SEED_PACKET→CABBAGE_PULT 奖励→5-1 的完整 UI E2E（R159 是专项窗口/运行时断言，R70 是钱包/快照）。
2. **W4 新角色×全部植物/旧机制的完整互动矩阵未跑**（Yeti/Digger/Starfruit/SplitPea/Balloon/Blover/Pumpkin/Magnet×全部弹/冰/催眠/土豆雷等）；本轮仅 §4 子集 + Core 1860。
3. **全 W1–W3 旧探针未全跑**：本轮只 R69/R70/R159/R164/R45/R50 + R129（及机械门禁）；R122 全量、R139/R140/R141Fog/R141Audio/R151/R153/R155/R156/R158/R160… 未在本轮复跑，不能引用旧轮算本轮。
4. **显示/本地化覆盖**：仅 en、非全屏、HD off（R129 HD+424243 例外）；未跑 1920×1080、zh-Hans、全屏、高倍速；40 关预览只 default seed（R129 池 3-1..3-10 另测 424243/987654321），未逐关测所有 seed。R129 新边界规则是探针口径，未声称“任意 seed 全绿”。
5. **音频只状态/CueLog**：runner 全程 `--mute`；R45/R50 只是目录/生命周期状态证明，没有波形或人耳验证。
6. **未做新 [O]/原版 exe 实跑**；`[S]` 为 PvZ-Portable GOTY，不冒充 1.0.0.1051 实机录像。
7. **既有自列残项未重新判 PASS**：Digger `aRenderOffset=7` 压缩；normal-death 停声时序细节；Newspaper DropShield 的 MADDENING/anim_gasp/StopEating 子相位（同 tick DieWithLoot，作者说明，未单独进入）；R7-03 DolphinRider 按类型 DropArm guard（不可达 info）；`Zombie_catapult_pole_damage.png` 仅本地 assets_local、未入库；Z_23 CATAPULT dataOnly 无 catapult 组件（非新）。
8. golden 只做全量 30/0，**未重测单 case 顺序耦合**；7 条 allowedZombies 差异见 §3 仍保留。
9. W4 关卡专项探针全矩阵（R143..R160 等）本轮未复跑（不在数据席分工）；不据此宣称全部 W4 机制/视觉本轮通过。

## 6. 证据索引

- 机械门禁：`work/r8data-{build,core,capability,coordinate-gate,levelid-gate,validate-data,selftest}.log`；golden `work/r8data-save-golden.log`。
- 探针：`work/r8data-suite.ps1`、`work/r8data-suite.out`；`runs/r8data_r129_def_{43,169}/run.log`、`runs/r8data_h129_{43,169}/run.log`、`runs/r8data_s129_{43,169}/run.log`、`runs/r8data_burn_{43,169}/run.log`、`runs/r8data_159_{43,169}/run.log`、`runs/r8data_r69_{43,169}/run.log`、`runs/r8data_r70_{43,169}/run.log`、`runs/r8data_audiorng45_43/run.log`、`runs/r8data_foley50_43/run.log`；隔离快照 `work/r8data-r69-{43,169}-isolated/snapshots`、`work/r8data-r70-{43,169}-isolated/snapshots`。
- 数据/预览：`work/r8data-audit.mjs`、`work/r8data-audit-{43,169}.log`（console 版本 `-console.log`）、`work/r8data-preview-run.ps1`、`work/r8data-prev-run-{43,169}.out`、`work/r8data-prev-summary-{43,169}.txt`、`work/r8data-prev-compare.mjs/.log`、80 个 `runs/r8data_prev*_*/run.log`+PNG。
- 粒子数据核对：`work/r8data-peek.cjs`、`work/r8data-catcompare.cjs`（输出：41 systems / 6 emitters / 0 diff / 5 images 存在）。
- 源 [S]：`PvzpLib/Reanimator.cpp:427-469,908-929`；`Lawn/LawnMower.cpp:204-235`；`Lawn/Zombie.cpp:93,7564-7590,8565-8617`；`Lawn/Challenge.h` gZombieAllowedLevels；`Lawn/CutScene.cpp:130-180,219-264,555-569`；`Lawn/Board.cpp:600-797`。
- 端口：`src/Actors/OneShotReanimRules.cs:15`、`src/Presentation/Reanim/OneShotReanimEffect.cs:74`、`src/Actors/CombatDamage.cs:147-151`、`src/Level/LevelRuntime.Mowers.cs:336-353,399-414`、`src/Actors/ActorInstance.cs:535-538,1255-1266`、`src/Actors/ActorSimulation.cs:1112-1130`、`src/Level/ActorSceneContracts.cs:232-239`、`src/Dev/R129PoolPreviewProbe.cs:233`、`src/Data/GameData/particles.json`（systems 41）。
- 已读输入：`docs/FIDELITY_GATES.md` §0/§2/§4/§7（全文）、`docs/USER_BUG_LEDGER_W1_W3.md` 全 440 行、前七轮 DATA 报告（1–7）及 review7 的 MECHANISM/VISUAL 全文、`docs/W4_REVIEW7_ONESHOT_MOWER_R167.md`、`docs/W4_REVIEW6_ONESHOT_MOWER_R166.md`、`docs/W4_RESUME_REGRESSION_R141.md`、`docs/ROUND16_R129_SOURCE_BOUNDARY_R141.md`、`docs/ROUND16_AUDIO_REDFIX_R141.md`、`docs/W4_GOLDEN_RECORD_R141.md`、`docs/W4_LEVEL410_R141.md` §8-10。

## 7. 给 lead 的最小行动单

1. 可把本轮数据席范围记为：**无新 FAIL**；golden 30/0、Core 1860/0、R69/R70、R129 三 seed、40 关预览、§2 第七轮修复项 fresh 通过；R45/R50 旧红也转绿。
2. 仍需决定是否接受 §5 的未证清单与 7 条 allowedZombies 差异作为“不能发布 PASS”的残项；本席没有新修复请求。
3. 若继续收敛：优先补 4-10 自然通关→5-1 E2E、W4 互动矩阵、全 W1–W3 探针、zh/1920/全屏与听觉验证；不要让“本轮全绿”被写成整体发布通过。
