# W5-M3 第二十九轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证日期：2026-12-25。验证者：fresh `w5-m3-review29-data`（未参与 W5-M3 制作）。
> Timeline：`tree=tree-e9fc03cd373e4dd5`；`task=w5-m3-review29`。
> 项目：`D:\all\项目\PVZGodotZP`；审定/实跑 HEAD=`dd7068e05fec3697172da837cd0e3549425c9dcf`（`dd7068e`，R130「Round130 第28轮唯一FAIL修」）。开工 `git status --short` 为空；本席未改 production/test/data、未 commit；仓内只新增本文件。**落盘写本文件时仓库 HEAD 已前进到 `0b003e0`，仅追加同轮 MECH/VISUAL 两篇 docs（`git diff --stat dd7068e 0b003e0` 只 2 个 docs 文件，src 未动）；见 §0.1。**
> 证据根=`D:\all\项目\DSH工作区`（下文相对路径默认此根）；本轮 scratch=`work\w5-m3-review29-data-r141`；原版源=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 范围：只验 **5-3 / 5-2 / 5-1 与 R130 近期改动**，**首通**。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8.11、磁力吸 Z22 Ladder 按 §8.12 **deferred 到 M4 前**：未修、不声称已修、不计 PASS/FAIL。未重扫 4-1 之前或第四大关旧全量，未验 5-4..5-10。
> 必读：`FIDELITY_GATES.md`、`WORLD5_SCOPE.md`（§8.11/§8.12）、`W5_M3_R129.md`/`W5_M3_R130.md` 全文、`INDEPENDENT_W5_M3_REVIEW28_{VISUAL,DATA,MECH}_R141.md` 结论与 FAIL 段；`W5_M3_R105..R128.md` 前轮结论按需引用。

## 0. 结论（先给 lead）

**本席（数据 / 交互 / 预览）结论：自身新 FAIL = 0；但本轮整体判定 FAIL，不能按 PASS 合并。**

同轮 MECH 席先发现、VISUAL 席独立复现两条 **G2 动画衔接** 新 FAIL（`W5-M3-R29-MECH-01`、`W5-M3-R29-MECH-02`，详见 §0.1 与其原文报告；本席写毕初版后看到，未再扩跑）。本席的 PASS 仅限数据/交互/预览角度中已实测的场景：**单次 lethal 调用、受击前无活动 blend**（普通同击盾破致死、Hsab、爬梯 Normal/Bypass、已破盾后走再死）。它**不覆盖**同 tick 两次命中不 Sync 的顺序，也不覆盖致死时旧活动 blend 的源折叠语义；这两条是 R130 的覆盖缺口，计入本轮整体 FAIL。

R130 `DeathWalkPreludePending` 在官方 pin 的基线场景经「官方双窗 fresh 163/0 ×2」+「本席独立 scratch 双窗 53/0 ×2」复验成立：

- 官方 R130 pin 仍为 **actual 17 active == anim_walk frame0 control 17 active（逐 track 0 不匹配、maxDiff 0）**，与 lethal 前 `anim_ladderwalk` 旧姿态控制 **19 项不匹配、maxDiff 58.197678**（报告 §1.2，`runs/w5r29dat_m3_800/run.log:928`）。
- 本席新 seed 独立覆盖 **5 类致死路径**（普通同击破盾致死、HitsShieldAndBody 盾余 300、爬梯中普通致死、爬梯中 BypassShield、另一 seed BypassShield）：`_trackBlends` 逐 track（X/Y/Kx/Ky/Sx/Sy/Alpha/Counter/Time）**全部 17/17 等于 anim_walk frame0 控制、0 不匹配、0 exact-float 不匹配、maxDiff 0**；对 lethal 前旧 `anim_ladderwalk` 姿态控制全部 **19 项不匹配**（active 17 vs 18）。
- **不过度触发**：先非致死破盾 → 走 6 tick（anim_walk cursor 0.8614469）→ 普通致死，actual 等于**当前 walk cursor** 控制（0 不匹配/maxDiff 0），不等于 walk0（17 不匹配/maxDiff 3.2734985），`DeathWalkPreludePending=False`，Speed 不变。R127 partial 旧行为仍 PASS。
- prelude 后功能未变：同 tick 重复 `SyncVisualFrame` 不二次快照/不额外扣 blend；首死 tick blend 20→19，clip 全程 anim_death，completeAt=133、removedAt=233=completeAt+100、DeathTicks=removedAt、fade=0；R129 的 0.62 cue、四抽状态、爬梯 Falling/逐 tick 下落、+100 时序官方双窗仍 PASS。
- 5-3 数据/route/Butter/Ladder/preview 与 5-2/5-1 官方六窗全绿（§1）；未发现新 FAIL。

### 0.1 同轮其他席发现的新 FAIL（本轮整体判定相关；非本席独立复验）

本席实跑时 HEAD=`dd7068e`。落盘前仓库 HEAD 前进到 `0b003e0`（`docs(w5-m3): twenty-ninth review — same-tick shield break then lethal misses prelude; clearing old blend overreaches`），该 commit **仅新增** `docs/INDEPENDENT_W5_M3_REVIEW29_MECH_R141.md` 与 `docs/INDEPENDENT_W5_M3_REVIEW29_VISUAL_R141.md`（`git diff --stat dd7068e 0b003e0` 只此 2 文件，产品源码未变）。两报告在相同审定 HEAD `dd7068e` 上报告并双窗复现：

| 新 FAIL（沿用 MECH 编号） | 摘要（引自同轮 MECH 报告；VISUAL §8 独立复现） | 本席为何未覆盖 |
| --- | --- | --- |
| **W5-M3-R29-MECH-01** | 同一 host tick 内先「仅破盾、非致死」的 `ApplyDamageToActor`（盾 480→20→0，body 500），**两次调用之间不 Sync**，再同 tick 致死调用：第一次 `died=false` → `DeathWalkPreludePending` 不置；第二击时盾已 0/type0 → BeginDeath 的 R129 分支不进 → 无 prelude。下一 dying Sync 仍从旧 `anim_ladderwalk` 取 `StartBlend(20)` 快照：MECH seed 2026122901 `actual vs anim_walk frame0 19 mismatch / maxDiff 58.22716 / active 18/17`，`vs 旧 anim_ladderwalk@2.7495196 0/0 18/18`；VISUAL seed 2026123904 `19 / 57.996662 / 18 vs 17`，`vs 旧 @2.8007412 0/0 18/18`。R28-VIS-01 原症状复发。可达：5-3 的 lobbed 可先绕盾削 body 而不掉 ladder，再同 tick 两发直线命中（`LevelRuntime.Update.cs` 的 `UpdateProjectiles` 循环内不 Sync）是常规事件。 | 本席 scratch 每次 lethal 都是**单独一次** `ApplyDamageToActor` + 紧随 Sync；未构造「同 tick 先非致死破盾（不 Sync）→ 再致死」。 |
| **W5-M3-R29-MECH-02** | R130 prelude 用 `SeekWalkFrame(..., blendTicks:0, clearWalkBlend:true)` → `ClearBlend()` 抹掉已有活动 blend。源 `PlayReanim(walk, blend0)`（Reanimator.cpp:1335-1345）**不清**旧 `mBlendCounter/mBlendTransform`；随后 `StartBlend(20)` 的 `GetCurrentTransform`（:557-573,1083-1100）把旧 snapshot 按 counter/time 折叠进新快照。MECH 例：Z22 刚放梯 `anim_placeladder` `StartBlend(10)` 同 tick 扣到 9/10 时 lethal → `actual==纯 anim_walk0`（0 mismatch），源应然（walk0 折叠旧 9/10）与 actual **16 mismatch / maxDiff 72.71067**（双窗相同）；VISUAL seed 2026123905 得 16 / 72.69215。 | 本席 scratch 的致死前均为无活动 blend 的 anim_ladderwalk 行走或爬梯状态（`blend=0`），未测「受击时旧 blend 尚活动」。 |

- 官方双窗 163/0 ×2 仍全绿，但其 R130 pin 与初版各席探针均只覆盖「无活动 blend、单次调用」的基线场景；这两条是 **R130 修复的覆盖缺口**，不是旧全量重扫。二者只影响死亡 blend 源姿态，不改 R129 RNG/伤害/时长/alpha 状态断言。
- 因此本轮整体 **FAIL**，须修复这两条后重新 fresh 三席复审；本席下面 §1–§5 的实测 PASS 仅作为「数据/交互/预览角度中单次 lethal / 无活动 blend 基线」的证据保留，不代表整体 PASS。

## 1. 本轮 fresh 主仓官方实跑（本席自跑）

首跑 M3 800 内建 `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` exit0（`runs/w5r29dat_m3_800/build.log`，84 B，SHA256 `3194F041232D5019754779A5A549A022F91DB0CA7FDEE44FEDC9391612E5E786`，0 warnings / 0 errors）；其余五跑 `-NoBuild` 复用同一 Debug DLL。M3/M1 用 `work\r142-chooser-rerun.ps1 -Locale en -Scene ...`（显式传官方 tscn）；M2 用 locale-neutral `work\r142-chooser-rerun-r13data.ps1 -Locale en -Scene res://src/Dev/R93W5M2Probe.tscn`。六跑均 exit0、timedOut=False、日志都 0 条 `R105M3 FAIL` / `R93M2 FAIL` / `R49 FAIL`。

| 探针 / 窗口 | 结果（SUMMARY） | 日志（相对 `D:\all\项目\DSH工作区`） / 字节 / SHA256 |
| --- | --- | --- |
| R105 M3 5-3 800×600 `w5r29dat_m3_800` | **163 pass / 0 fail**；SUMMARY `:930` | `runs/w5r29dat_m3_800/run.log` / 174086 / `69AD6C7D325FFCAC065D35C950C72D7D81FEDF59D85A02493DF0594443108007` |
| R105 M3 5-3 1280×720-Wide `w5r29dat_m3_1280` | **163/0**；SUMMARY `:930` | `runs/w5r29dat_m3_1280/run.log` / 173417 / `275233BD385C35091D498788C7B4D5275A497B890D927EB0E7823A46AC9C539A` |
| R93 M2 5-2 800×600 `w5r29dat_m2_800` | **142/0**；SUMMARY `:3318` | `runs/w5r29dat_m2_800/run.log` / 635178 / `F6D8CA3B05D8B469FE331CCA4B4CFAFC9215142C1991A1DB66C45BD1BA3A4985` |
| R93 M2 5-2 1280×720-Wide `w5r29dat_m2_1280` | **142/0**；SUMMARY `:3326` | `runs/w5r29dat_m2_1280/run.log` / 635425 / `C15383F1358906C1B5A489D126B70D2C173337BF112FFD503F8626FE124CE683` |
| R49 M1 5-1 800×600 `w5r29dat_m1_800` | **144/0**；SUMMARY `:2414`；VALUES 91/0 `:536` | `runs/w5r29dat_m1_800/run.log` / 428477 / `E345E5E31056EF18D644798ED2AD02F7E670143F7803F15EE39C81C34E520353` |
| R49 M1 5-1 1280×720-Wide `w5r29dat_m1_1280` | **144/0**；SUMMARY `:2414`；VALUES 91/0 `:536` | `runs/w5r29dat_m1_1280/run.log` / 428490 / `375C11A0EEED0DA76F02EABCDF00B14C33A0088934B8524D25A1DE2E7211E78A` |

5-1 双窗同值：`R49 DIGEST battle=9C054AD5209480E2 len=1068`（`:258`）；VALUES `:536` `potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`（两窗逐字相同）。

### 1.1 5-3 数据 / route / Butter / Ladder / preview（800 行号；1280 同号同值）

- `:16` `5-3 data v3 roof rows5 playable0..4 cap levelScene index43 area5 sub3 chooser10 required6 pool35`。
- `:17` pool35 = 5-2 pool34 + `KERNEL_PULT`，无 `COFFEE_BEAN`；reward `COFFEE_BEAN`、next `5-4`；尾三 `[CABBAGE_PULT,FLOWER_POT,KERNEL_PULT]`。
- `:18` allowed 仅 `ZOMBIE,CONEHEAD_ZOMBIE,LADDER_ZOMBIE`；20 波，flag `[9,19]`；intro `[10,19]`；b10 forced `[LADDER_ZOMBIE]`；b19 missing `[CONEHEAD_ZOMBIE]`。
- `:19` roof intro 8380 / 5 keyframes / house `PLAYERS_ROOF` / street `[Z_01,Z_02,Z_22]` / capacity10 / chooseyourseeds / noDave；music `grazetheroof`；background5 / slots6；**15 预置花盆 cols0..2**。
- `:20` 5x 中只 `5-1,5-2,5-3` routed；5-4..5-9 未路由；5-10 cap false。
- `:21-:23` KERNEL_PULT `P_35`（health300、shoot anim_shooting 24..57/34f、rate35 counter30、kernel/butter origins）；KERNEL20 / BUTTER40 flags13（LOBBED）等；ButterSplat 6..10 source bits、30t lifetime。3-5 其余 163 pin 全过，preview/route/Butter/Ladder 数据未见变化。

### 1.2 fresh R130 / R129 官方 pin（800；1280 逐字同值）

- `:898` R128/R129 actual partial100→lethal1000000：`rate=25.065268 clipTicks=144 … cueAt=91 expCueAt62=91 cueLast=0.61966914 cueNow=0.62663174 cueOk=True removedAt=244 expectedRemoved=244 deathTicks=244 fade=0`。
- `:901` R129 held-LADDER-shield direct real-host `BeginDeath`：`expSpeed=0.36475086 speed=0.36475086 pick=0 walk=anim_walk … expRate=27.211845 rate=27.211845 rand100=46 ticks=133 rngBefore=… rngAfter=… expectedAfter4=…`（4 抽 hash exact）。
- `:908` R129 actual BypassShield lethal：`preSpeed=0.80385935 speed=0.31062317 walk=anim_walk rate=25.068665 shield=0/0 carry=False death=True clip=anim_death`。
- `:923` R129 climbing Z22 lethal1e6：`rate=27.216963 ticks=133 immediate=True falling=False climb=False owns=False alt1=7.000001 alt8=9.536743E-07 alt20=0 minAlt=0 midClip=anim_death removedAt=233 expectedRemoved=233 deathTicks=233 fade=0`。
- `:925` R130 setup `fresh Z22 carrying row0` PASS；**`:928`** R130 主 pin：`preClip=anim_ladderwalk preCursor=2.7560709 actualClip=anim_death actualCursor=0 blend=20 activeActual=17 activeWalk0=17 activeOldCarry=18 vsWalk0 mismatches=0 maxDiff=0 vsOldCarry mismatches=19 maxDiff=58.197678 actualEqOldCarry=False`。
- SUMMARY `:930`：`R105M3 SUMMARY … pass=163 fail=0`（两窗）。

## 2. R130 修复核验（源码 → 项目 → 独立 scratch）

### 2.1 源应然与项目实现

- 源 `Zombie.cpp:8959-8962`：`PlayDeathAnim` 在 death rate/Rand100 前对仍 attached 的 shield 调 `DropShield(1U)`；LADDER → `DetachShield:8859-8877` 非吃 → `StartWalkAnim(0):8876` → `PlayZombieReanim("anim_walk", LOOP, 0, 0)`（blend 0，重置 `mAnimTime=0`，硬切 frame0）；随后 `PlayDeathAnim:9034` → `PlayZombieReanim("anim_death", PLAY_ONCE_AND_HOLD, 20, rate)`，`PlayReanim:1337-1338` 先 `StartBlend(20)`（`Reanimator.cpp:1083-1100` 快照每 track 当前 transform）**再**切新 clip。因此 20t death blend 的源姿态必须是刚硬切的 anim_walk frame0。
- 项目 R130：`ActorInstance.cs:238` 新一次性 `DeathWalkPreludePending`（`:674` Initialize 清零）；`:1579`（BeginDeath 持 LADDER 盾 lethal 分支）与 `ActorSimulation.cs:635-641`（同击实际盾破且非 eating 的 StartWalkAnim 后，仅 died 置位）置位；`PlantZombieActors.cs:2179` 在 Dying→SeekDeathFrame **之前** `ConsumeDeathWalkPrelude`（`:2594-2602`）：清 flag、`SeekWalkFrame(State.WalkAnimation, 0f, blendTicks:0, clearWalkBlend:true)` 硬切 anim_walk frame0，清 `WalkHardCutPending/ClearWalkBlendPending`，随后 `SeekDeathFrame` 的 `StartBlend(20)` 快照 walk0。
- 未改 death clip/rate/DeathTicks/RNG/cue/时长；R120/R121/R125 吃相/冻结与 R127 partial 的 flag 不置。

### 2.2 本轮独立 scratch（新角度，非复述官方 pin）

- 根：`work\w5-m3-review29-data-r141`；`scratchproj` 为 HEAD `dd7068e` 源码镜像（自跑前对主仓 `src` 1316 个非 bin/obj 文件逐一 SHA256：differing=0/missing=0，之后再加入本席 probe 2 文件）。未改主仓任何文件。
- 新 probe：`scratchproj\src\Dev\W5Review29DataProbe.cs` 40449 B / SHA256 `A07CE0599BE5215893695D25A24B7EC60AE9D0D113FE7DD80A7AF096C8D0020A`；`.tscn` 189 B / `7749FAC2D8AA6ED453879CB1B1C66F10C98CE3EFC3D0FE395F388DD45B5EC503`；runner `run-scratch.ps1` 4321 B / `84ED6BCFF0BC5BD9807AF396F2E863AA112FB3B4E73E81BB3826A6387C4EB56C`。
- 真窗 800×600 `w5r29d_800b` 与 1280×720-Wide `w5r29d_1280` 各 **53 pass / 0 fail**（`runs\w5r29d_800b\run.log` 453128 B SHA256 `F27649FBF8A20792A6423BFDBE28BE6A5C4B446371DAC04F67E94D0B5F997129`；`runs\w5r29d_1280\run.log` 450526 B SHA256 `433259204C3DB5C679EC7F5F2225B644759C09DAE4BFB59D6C147ECDD5351AE7`；SUMMARY 各 `:1391`）；两窗 **6 条 SNAP 行逐字相同**（diff=0）；每窗 4 张首帧 PNG。
- 每案都走真实 5-3 LevelScene + 真实 pointer 六选→Start→Battle（waves20 pots15）新 seed `2026122901..2906`；Z22 row0 走 8 tick，`Body` 由 bridge 取真实节点，读取 ReanimPlayer 私有 `_trackBlends` 每个活动 track 的 X/Y/Kx/Ky/Sx/Sy/Alpha/Counter/Time 作 actual；同 Body 公开 `ClearBlend/Play/SeekFramePosition/StartBlend(20)` 生成 walk0/旧 carry 控制快照（取完 actual 后才动）。

| 路径（seed） | actual vs anim_walk0 控制 | actual vs 旧 anim_ladderwalk 控制 | 端到端结果 |
| --- | --- | --- | --- |
| 普通同击盾500→0 Normal lethal（2901，preCursor=2.7495196） | **0 mismatch, 0 exact-float mismatch, maxDiff=0, active 17/17** | 19 mismatch, maxDiff **58.22716**, active 17/18 | **PASS**：death started/anim_death/shield0/carryfalse；speed=0.27654046∈.23..37、rate=25.431974、ticks=142；首 Sync `anim_death cursor0 blend20 active True auto False`，flag 已清、hardcut/clearBlend 已清；同 tick 再 Sync×2 仍同快照且 blend20 |
| HitsShieldAndBody lethal：预 Bypass400→body100，200 吸收后盾余300（2902，preCursor=2.7852266） | **0/0/0, 17/17** | 19 mismatch, maxDiff **58.06648**, active 17/18 | **PASS**：四抽 clone **逐值 exact**（expSpeed=speed=0.36953864、pick=1、expRate=rate=24.789648、hit=83、hash=1600776745683058005→1600728367171416721 等于 exp）；shield0/carryfalse；flag consumed |
| 爬梯中 Normal lethal：full shield500→0 同击（2904，preAlt=8.000001，preCursor=35.08941） | **0/0/0, 17/17** | 19 mismatch, maxDiff **55.568226**, active 17/18 | **PASS**：Falling=True 立即、climb/owns=False、alt=8.000001 保留、shield0/anim_walk/speed .32799223/rate 25.146166/ticks=ceil；首死 tick alt=7.000001、clip=anim_death、cursor=0.24447662、blend19 |
| 爬梯中 BypassShield lethal：full shield500 仍 attached 进 BeginDeath（2905，preAlt=8.000001，preCursor=34.59398） | **0/0/0, 17/17** | 19 mismatch, maxDiff **55.466965**, active 17/18 | **PASS**：Falling=True、alt 保留、shield0/carryfalse、climb/owns=False、speed .30747363/rate 25.071905/ticks=ceil、clip anim_death blend20、flag consumed |
| 另一 seed BypassShield lethal（2906，preCursor=2.7759185） | **0/0/0, 17/17** | 19 mismatch, maxDiff **58.108364**, active 17/18 | **PASS**：speed .2902049∈.23..37、rate 26.915417、ticks=134、clip anim_death cursor0 blend20、flag consumed、RNG advanced |
| **不过度触发**：partial100→非致死破盾→走6t→普通致死（2903） | actual == **当前 walk cursor 0.8614469** 控制：**0/0/0, 17/17**；actual vs walk0：**17 mismatch, maxDiff 3.2734985** | — | **PASS**：partial100 盾400/type3/carrytrue/速度/走动画/cursor 不动、flag false、下一 tick cursor 2.7869→3.1352625；破盾后仍活、shield0/type0/carryfalse、speed→0.33071277∈.23..37、flag false、body anim_walk cursor0 blend0；6t 后 walk cursor0.8614469；致死时 **speed 仍0.33071277不变**、flag false、rate24.195564、ticks=ceil、clip anim_death blend20 |

### 2.3 时间线 / 多次 Sync 回归

- 普通同击破盾 lethal 第 2 只（seed 2901，#27）：`rate=27.086988 clipTicks=133 blend0=20 blend1=19 completeAt=133 removedAt=233 DeathTicks=233 fade=0 midClip=anim_death minFade=1` → completeAt+100 移除，prelude 未改死亡节奏。
- 首 Sync 后同 tick 再调 `SyncVisualFrame` ×2：`MaxBlendCounter` 仍 20，`_trackBlends` 快照不变（无二次快照/无额外 blend tick）。
- 爬梯致死首死 tick 同时下降 alt 8.000001→7.000001 且 blend19，证 prelude 未阻挡 R129 Falling/时间线。

## 3. 校准 / 自伤（均非产品 FAIL）

- 本轮第一次 scratch `w5r29d_800` 为 47 pass / 6 fail：6 个失败全是本席在同一真实 bridge 路径上误加的「取 clone 后 4 抽 hash exact / speed==expSpeed」oracle。原因是真实 5-3 场景的 `PlayCue`（先 `shield_hit`、HeadDropped 的 limbs-pop cue 等）会按源经共享 RNG 抽音频 pitch/variant，落在 clone 与 BeginDeath 抽数之间（普通 lethal、Bypass、climb 都命中；只有 Hsab 的盾-hit 被 flags 抑制且 head 已掉，四抽 clone 才吻合）。去掉这 6 条仅属本席 scratch 的错误 oracle、改为状态范围/官方 direct pin 后，重新 build 的 `w5r29d_800b` 与 `w5r29d_1280` 均 53/0。**未修改主仓产品或官方探针**；四抽顺序的 exact 验证继续以官方 R129 direct real-host pin（`:901`）为准。
- 首次调用官方 runner 未显式传 `-Scene`，误跑默认 `R142ChooserStoreProbe`（`w5r29data_m3_800`，36/1，phase Chooser→Chooser selection=[]）。该探针不是 W5-M3 官方探针、与本轮 5-3/5-2/5-1 范围无关，未用它作任何证据、未追查、不计 FAIL；随后已显式带 `-Scene=res://src/Dev/R105W5M3Probe.tscn` 重跑（`w5r29dat_*` 六窗）。

## 4. 未做 / 限制（不写成 PASS）

- 本席**未跑** Core 全量、validate-data、selftest、golden、capability、CoordinateGate/LevelIdGate（同轮其他席归他们）；本席证据 = fresh 官方六窗 + 独立 scratch 双窗 + 源码行。
- 未做 HD/全屏第三窗、真实整 20 波自然通关、实声听感（全部 `--mute`）；未重扫 4-1 之前/第四大关旧全量；未验 5-4..5-10。
- 未用真窗像素判定新旧姿态主观观感（本席为逐 track 数值相等性；同轮 VISUAL 席负责目检）。
- 本席未构造同 tick「先非致死破盾、不 Sync、再致死」序列，未构造致死时仍有活动 blend 的 `anim_placeladder 9/10` 场景；这两条由同轮 MECH/VISUAL 发现并复现（§0.1），本席不声称 PASS，也未在 lead 叫停后扩跑。
- W5 finished-adventure replay（§8.11）与磁力吸 Z22 Ladder（§8.12）**deferred 到 M4 前**：未修、未声称已修、不计 PASS/FAIL。

## 5. 最终判定

**本席（数据 / 交互 / 预览）新 FAIL = 0；本轮整体 FAIL（同轮 MECH-01、MECH-02，VISUAL 独立复现）。**

R130 的 `DeathWalkPreludePending` 在官方双窗及本席独立双窗的 5 类单次 lethal 路径上均使 20t death blend 来源精确等于 anim_walk frame0（17/17 active，0 mismatch，maxDiff 0），与旧携梯姿态 19 项不匹配；已破盾后走再死不硬切 walk0（仍按当前 walk cursor 混合）；R129 死亡回归与 5-3/5-2/5-1 官方 163/0、142/0、144/0 全绿。但同 tick 非致死破盾（不 Sync）→致死 漏置 prelude（R29-MECH-01）与 prelude 的 ClearBlend 清理旧活动 blend 过度（R29-MECH-02）是 R130 的 G2 覆盖缺口，本轮整体不得 PASS。主仓只新增本报告，未改 production/test/data、未 commit。