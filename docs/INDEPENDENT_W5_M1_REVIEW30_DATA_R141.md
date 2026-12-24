# W5-M1 第三十轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：fresh `w5-review30-data`（第三十轮数据 / 交互 / 预览只读席；未参与 R49–R93 制作，也未参与前 29 轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review30`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`5cdb7b35a1e05c2f23718386e9e3d9ff16386420`（R93，`fix(w5-m1): round-93 — fade-out source particles keep aging until duration; R92 target timeline kept`）。开工 `git status --short` 为空；HEAD 未变；本席未改 production/test、未 commit；仓库内只新增本文件。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。`work`=`D:\all\项目\DSH工作区\work`，`runs`=`D:\all\项目\DSH工作区\runs`。
> 已读：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` §0–§3；`docs/W5_M1_R49..R93.md`（各轮标题/修法/残余；R92/R93 全文）；前 29 轮三审 `docs/INDEPENDENT_W5_M1_REVIEW{,2..29}_{DATA,MECH,VISUAL}_R141.md` 的结论/FAIL 摘要（REVIEW29 三份关键段）；`git show 5cdb7b3` 全部（ParticleEffects.cs / R49W5M1Probe.cs / World5M1R87Tests.cs / docs）。
> 范围：按 lead 最新指示只验 5-1/W5-M1 与近期 R92/R93 改动；**不重跑 1-1..4-10 旧全量/旧探针**；只保留必要 Core/gates/selftest/golden。本轮结果不得外推为 5-2..5-10 或 50 关全量通过。

## 0. 结论（先给 lead）

**PASS（第三十轮数据 / 交互 / 预览席，审定 HEAD 5cdb7b3）— 0 个新 FAIL。**

- **R93 修复独立复验成立，上一轮 `REVIEW29-DATA-01`（同根因 `REVIEW29-MECH-01`）关闭**：FadeOut 期间 source 粒子现在与源 `PvzpParticleEmitter::UpdateParticle` 一致地继续 aging，只有 `Age>=Duration` 才 hold 在 `Duration-1`（TimeValue=1），hold 后 fields/velocity 仍每 tick 更新；R92 的 target 时间表（arm age1 / fraction 1/49 / targetTimeValue 0；hit+1..48 age=n+1、fraction=(n+1)/49、targetTimeValue=n/49；hit+48 alpha=1/49 可见；hit+49 live 但不可见；hit+50 删 target/Finished）保持。
- **官方 R49 双窗 fresh**：800×600 与 1280×720-Wide 各 **144 pass / 0 fail**；VALUES 91/0；digest 同 `9C054AD5209480E2` len1068。R93 行双窗同值：`hitSnapCount=4 comparisons=192 sourceAgeAdvanced=True sourceMismatchTicks=0 firstN=-1 maxAlphaDiff=0 scaleMismatchTicks=0 maxScaleDiff=0 posMismatchTicks=0 maxPosDiff=0 countMismatch=False`；R92 HIT 行仍 `hitTick=136 preHitUpdates=136 updatesAtHit=136 crossFadeAgeAtHit=1 hitAlphaOk=True preVis=4 hitVis=4 goneTick=186 removedAfterHit=50`。
- **本席新 seed 20261230 的仓外独立探针双窗各 10 pass / 0 fail**：用独立重写的源模型（不调 production `ParticleTrackDefinition.Evaluate`/`ParticleEffectState.UpdateParticle`）对 `snowpea_trail`、`puff_shroom_trail` 纯态与真实 5-1 SNOW_PEA 命中逐 tick 比较**完整粒子状态**（Age/TimeValue/LastTimeValue/X/Y/VX/VY/Spin/AnimationTime）与**全部渲染字段**（Alpha/ScaleX/ScaleY/X/Y/SpinRadians/Frame/ImageSymbol）：纯态各 98 粒子-tick、真 5-1 196 粒子-tick，**所有最大差=0、mismatch ticks 全 0**。期间实际执行 hold 分支（纯态 holdEvents=73、真窗 162；firstHoldN=11 / 2），证明不是“冻结假通过”。hit+48 alpha 双定义均为 0.0204081535(=1/49)；hit+49 live>0 但无 render item；hit+50 Finished/live0/Updates=base+50/从 `rt.ProjectileTrails` 移除，`TotalSpawned` 冻结；零粒子 arm hold=50 仍成立。
- **5-1 数据 PASS（只审 5-1/W5-M1）**：`src/Data` 在 e5b615c..HEAD 与 a16b10c..HEAD 均 0 改动；`actors.json`、`particles.json`、`5-1.json` SHA-256 与 REVIEW28/29 逐字相同；`audit30.js` 5-1 focus `W5-FOCUS bad=0`。新 seed 真窗（双窗同）实测 chooser pool=33 精确等于 SeedType0..32（无 FLOWER_POT）、required6、pots25、allowed3、street=[Z_01,Z_02,Z_21]/cap10、houseKey PLAYERS_ROOF、waves10/first1800/flag[9]、music grazetheroof、reward FLOWER_POT；真实 SNOW_PEA(0,1) 种植→首弹→命中→FadeOut 全程可达。
- **fresh 基线全绿**：build exit0（0 warnings/0 errors）；Core **1953 passed / 0 failed / 0 skipped**；CoordinateGate **PASS 202 files**；LevelIdGate **PASS 183 files**；capability current；`--validate-data` exit0 `LEVELS OK levels=50 ... crossIssues=0`；1-1 selftest **239 pass / 0 fail**；save golden **30 pass / 0 fail**（既有 KNOWN-REJECT `2-5-whack-loot-r55` 仍在，同前）。

**没有发现新的 production/data FAIL；未跑 / 未证见 §6，不把未跑项写成 PASS。**

## 1. 只读边界 / 审定改动（a16b10c..HEAD）

- HEAD=`5cdb7b3`；上一提交 `a16b10c` 是 REVIEW29 三份 docs-only。`git show --stat HEAD` 5 文件 272+/16−：`src/Actors/ParticleEffects.cs`（唯一 production 行为改动，+9/−16 核心 R93）、`src/Dev/R49W5M1Probe.cs`（+86，R93 source 逐 tick 观测）、`tests/PVZGodotZP.Core.Tests/World5M1R87Tests.cs`（+125，R93 Core 测试，总数 1953）、`docs/W5_M1_R92.md` 指针 2 行、`docs/W5_M1_R93.md` 新 50 行。**`src/Data` 0 改动**（`git diff --name-only a16b10c..HEAD -- src/Data` 空；`e5b615c..HEAD -- src/Data` 也空）。
- R93 production 改法（已逐行读 `ParticleEffects.cs:617-664`）：删除原 fade 分支内“冻结 source”的独立块（原 :628 用不再递增的 `p.Age` 重算 TimeValue、无 `p.Age++`）；`CrossFadeTotal>0` 时只保留 `if (CrossFadeAge>=CrossFadeTotal) return false; CrossFadeAge++`，随后**落入普通 UpdateParticle 主体**：`Age>=Duration` → bit4 loop、否则 `CrossFadeTotal>0 → Age=Duration-1`（只有最后一帧 hold，源 :637-645）、`TimeValue=Age/(Duration-1)`、fields（1/2/6 等）、`X+=VX;Y+=VY`、spin、animation、`Age++`、`LastTimeValue=TimeValue`。
- R92 的 `TriggerCrossFade` arm `CrossFadeAge=1`（:985）、`FillRenderItems` 的 `fraction=Clamp(CrossFadeAge/(total-1))`、`targetTimeValue=Clamp((CrossFadeAge-1)/(total-1))`、target alpha lerp（:900-907）、`LevelRuntime.Particles.cs:232-244` 的 R90 same-tick skip 均未改。
- 收尾 `git status --short` 仅见本席新增的未跟踪报告 `?? docs/INDEPENDENT_W5_M1_REVIEW30_DATA_R141.md`（本席写入时其他席尚未落文档；非本席写入不计入本席产出）。本席全部脚本/日志/隔离 profile/仓外 scratch 在 `work\w5-review30-data-r141\` 与 `runs\w5rev30data_*`；scratchproj 由 HEAD 镜像：`src` 1387 文件逐个 SHA-256 与主仓相同（除 `Core\obj` 3 个构建产物），只另加 `src\Dev\W5Review30DataProbe.cs/.tscn`；主仓无写入（只新增 docs 报告）。

## 2. 本轮 fresh 基线（`work\w5-review30-data-r141\run-baseline30.ps1`，串行，HEAD 5cdb7b3）

| 门禁 | 实测 | 日志（相对 `work\w5-review30-data-r141\`） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug` | exit0；0 warnings，0 errors | `build.log`、`baseline-console.out` |
| Core tests | **1953 passed / 0 failed / 0 skipped**（19 s） | `core.log:4` |
| CoordinateGate | **PASS 202 files** | `coordinate-gate.log:1` |
| LevelIdGate | **PASS 183 files** | `levelid-gate.log:1` |
| capability `--check` | `capability report is current` | `capability-check.log:1` |
| `--validate-data` | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=9 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `validate-data.log:11` |
| 1-1 selftest | exit0；`passes=239 failures=0` | `selftest-1-1.log`（`LEVEL SELFTEST done`） |
| save golden | exit0；`GOLDEN SAVE SUMMARY pass=30 fail=0`；KNOWN-REJECT `2-5-whack-loot-r55` 仍在 | `save-golden.log:31-32` |

## 3. 官方 R49W5M1Probe 双窗 fresh（`-NoBuild`，同一基线构建）

| 窗（tag） | 结果 | 证据（相对 `D:\all\项目\DSH工作区\`） |
| --- | --- | --- |
| 800×600 `w5rev30data_r49_800`（exit0，18.9 s） | VALUES **91/0**；SUMMARY **144/0** | `runs\w5rev30data_r49_800\run.log:535,2413`；digest `:257,536` |
| 1280×720-Wide `w5rev30data_r49_1280`（exit0，25.8 s） | VALUES **91/0**；SUMMARY **144/0**；同 digest | 同号 `:535,2413`；`:257,536`；META `:3079` |

- 双窗 `R49 DIGEST battle=9C054AD5209480E2 len=1068`；VALUES 同：`potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`。
- **R93 SOURCE（双窗同，`:2245`）**：`hitSnapCount=4 comparisons=192 sourceAgeAdvanced=True sourceMismatchTicks=0 firstN=-1 maxAlphaDiff=0 scaleMismatchTicks=0 maxScaleDiff=0 posMismatchTicks=0 maxPosDiff=0 countMismatch=False`。即真实 5-1 SnowPea 4 粒子 ×48 tick 的独立源模型对比全 0 差。
- **R92 HIT（双窗同，`:2243`）**：`hitTick=136 preHitUpdates=136 updatesAtHit=136 crossFadeAgeAtHit=1 hitAlphaOk=True preVis=4 hitVis=4 hitAlphaMin=0.5085304 crossFades=1 goneTick=186 removedAfterHit=50 updatesAtGone=186`（R92 target 时间表保持）。
- **R88 行（`:2240`）**：`trailMaxUpdates=185 trailGoneTick=186 trailUpdatesGone=186 trailFinished=True trailCrossFades=1 trailFollowCount=135 trailAgeAt20=0 puffZ=161 puffDrawn=11 puffMissing=0 puffGoneTick=20` 两窗同。**R89 TORCH 行（`:2399`）**：`convStep=157 trailFinishedAtConv=True liveAtConv=0 updatesAtConv=36 totalAtConv=7 frozen=True noReappear=True age20=[16,11,6,1] pairs=91` 两窗同。

## 4. 本席独立探针（仓外 scratch，新 seed 20261230，双窗各 10 pass / 0 fail）

源码：`work\w5-review30-data-r141\scratchproj\src\Dev\W5Review30DataProbe.cs` + `.tscn`；runner `run-scratch30.ps1`；build `scratch-build.log`（`dotnet build PVZGodotZP.csproj -c Debug`：0 errors，152 warnings）。最终日志：`runs\w5rev30data_p800a\run.log`（exit0，7.0 s，`:197` SUMMARY 10/0）、`runs\w5rev30data_p1280a\run.log`（exit0，2.8 s，`:197` SUMMARY 10/0）。窗口行：800 `window=800x600 visible=800x600 offset=(0,0)`（`:14`）；wide `window=1280x720 visible=1066x600 offset=(133,0)`（`:14`）。

### 4.1 本轮新角度（相对前 29 轮）

1. **完整状态 + 全部渲染字段**：不只是 alpha/scaleX/pos，而是每 tick 对每个 source 粒子比较 `Age, TimeValue, LastTimeValue, X, Y, VX, VY, Spin, AnimationTime` 与 render item 的 `Alpha, ScaleX, ScaleY, X, Y, SpinRadians, Frame, ImageSymbol`（REVIEW29 只量化 alpha/scale；R93 Core 只比 alpha/scale/pos）。
2. **独立重写 track evaluator**：本席探针按 `PvzpCommon.h:119-140` 的 `PvzpCurveEvaluate` 与 `Definition.h:187-216` 的 `FloatTrackEvaluate` 自己实现 `EvalTrack/Warp/EvaluateFromLast`，**不调用 production `ParticleTrackDefinition.Evaluate`**，以免 oracle 与生产共享同一错误；只从 shipped JSON 取节点数据。
3. **hold 分支覆盖计数**：对每个粒子逐 tick 判定源 `age>=duration` 的 hold 是否实际触发（`holdEvents`/`firstHoldN`），并验证 hold 后 TimeValue=1 且 fields/velocity 继续每 tick 变化（`maxVyDiff=0` 等），证明测试经过真实 aging→hold 全路径且没有“冻结 via 提前 hold”。
4. **新 seed 20261230**（非 R49 自带 seed、也非 REVIEW29 的 20261229）走真实 `LevelScene→Intro→Chooser→Battle`；真卡真盆真 Z_01 首弹命中（shot step=134、hit stepAfterShot=57，与 REVIEW29 seed 的 121/57 不同 alpha 轨道）。
5. 双窗（800 / 1280-Wide）逐值同；另保留 R92 的 zero-particle arm 边界（hold=50）。

### 4.2 独立源模型口径（逐行对源）

- 源 `PvzpParticle.cpp:788-842` 的 emitter `Update()` 每 tick 对每个粒子调用 `UpdateParticle`；`:635-672`：**只有 `age>=duration`** 才 `else if (mCrossFadeDuration>0) age=duration-1` hold；`TimeValue=age/(duration-1)`→fields（本 data 为 fieldType2 y=5 加速度、fieldType6 x 0→20 ease-out 位移）→`position+=velocity`→spin（`particleSpinSpeed` ±600、`spinAngle` 0）→animation（无 rate）→`age++`→`mParticleLastTimeValue=timeValue`。本席 oracle 按此独立实现，含 flags41 bit4=0（非 loop）。
- 源 `GetRenderParams(target)`（`:916-945`）用 `aFraction=targetAge/(crossFadeDuration-1)`、`CrossFadeLerp(source, target, fromIsSet, toIsSet, fraction)`（`:844-851`）：两条 trail 的 FadeOut 定义只有 `crossFadeDuration=50` 与 `particleAlpha` 1→0 两条 authored track（无 fields/scale/stretch/spin/color track），故 source alpha 作为 from 与 target alpha（timeValue=n/49）按 fraction 混合，scale/stretch/spin/pos/frame 取自正在 aging 的 source 值（`FromIsSet=false → return to`，或 source 拥有 track）。`DrawParticle:1028-1056` 不直画 source，target 无 image 时用 source 的 image/frame。
- 项目对应（5cdb7b3）：`ParticleEffects.cs:617-664`（R93 fall-through 完整更新），`:632-643`（只在 age>=duration hold `Duration-1`），`:900-907`（target alpha blend），`:918-938`（scale/spin/frame/clip）。数据：`snowpea_trail`/`puff_shroom_trail` 均 emitter0 flags=41、Duration=20、`particleFields`=[2,6]、interp 独立；FadeOut `crossFadeDuration=50`、alpha [t0=1,t1=0]、particleDuration 未 authored（default100，不生效）、无 fields/scale。

### 4.3 结果（双窗逐值同；`runs\w5rev30data_p800a\run.log` 行号）

| 组 | 实测 | 结果 |
| --- | --- | --- |
| A pure `snowpea_trail`（seed 30001，Step14，ages=[10,5]） | arm：`Updates=14→14`、`ageArm=1`、`armErr=0`、`armAlphaMin=0.726857305`；fade：`comparisons=98 holdEvents=73 firstHoldN=11`，`stateMismatchTicks=0 firstStateBadN=-1 alphaMismatchTicks=0 scaleMismatchTicks=0 posMismatchTicks=0 spinMismatchTicks=0`，`maxAlphaDiff=0 maxScaleDiff=0 maxPosDiff=0 maxSpinDiff=0 maxVxDiff=0 maxVyDiff=0 maxTvDiff=0 maxLastTvDiff=0 maxAnimDiff=0`，`n48min=n48max=0.0204081535`，`lastVisibleN=48`，`at50: finished=True live=0 updates=64 exp=64 present=False total=2 exp=2`（`:16-18`） | **PASS** |
| A pure `puff_shroom_trail`（seed 30002，ages=[10,5]） | arm：`ageArm=1 armErr=0 armAlphaMin=0.82647419`；fade：`comparisons=98 holdEvents=73 firstHoldN=11`，全部 mismatch 0、max diff 全 0、`n48=0.0204081535`、lastVisibleN=48、at50 Finished/live0/updates=64/total2（`:19-21`） | **PASS** |
| D zero-particle arm（fresh，未 spawn） | `live0=0 trig=True firstFinishedStep=50 finalUpdates=50 total=0`（`:22`） | PASS |
| B 真 5-1 SNOW_PEA（seed 20261230） | shot step=134 id=1 proj=(104.93,265.700012) updates=1 delta=(8,13)；hit stepAfterShot=57：`preHitUpdates=58 updatesAtHit=58 crossFadeAgeAtHit=1 fades=0→1 hits=0→1 preVis=4 hitVis=4 hitAlphaMin=0.15974322 liveAtHit=4 totalAtHit=11 hitAlphaErr=0`；fade：`comparisons=196 holdEvents=162 firstHoldN=2`，state/alpha/scale/pos/spin mismatch 全 0、max diff 全 0、`n48=0.0204081535`、lastVisibleN=48、at50 `finished=True live=0 updates=108 exp=108 present=False total=11`（`:170-185`） | **PASS** |

- **状态无差**：纯态 98、真窗 196 粒子-tick 对独立源模型的所有比较字段最大差 0（包括 `VY` 每 tick +0.05 的加速度累积、fieldType6 的 `x−lastX` 位移、spin、TimeValue 与 LastTimeValue）。
- **hold 真实发生**：纯态从 n=11 起（age10 粒子到 D=20）进入 hold；真窗从 n=2 起（命中快照含 age19 粒子）进入 hold，hold 后 `Vy` 仍继续增加且与 oracle 0 差，TimeValue 保持 1、`Age` 每 tick 回到 D（=20）；没有提前删除或冻结。`TotalSpawned` 在两种纯态均 2（不新增）；真窗 11。
- **R92 target 相位保持**：hit tick 不 Step source（`Updates` 不变）、`CrossFadeAge=1`、fraction=1/49、targetTimeValue=0（`hitAlphaErr=0`）；n=1..48 `CrossFadeAge=n+1`；n=48 alpha 全为 1/49 仍可见；n=49 `CrossFadeAge=50`、live>0、render items=0、not Finished、Updates=base+49；n=50 Finished、live=0、Updates=base+50、从 runtime 列表移除。
- **纯态 arm 预览**：`armVis=2`（与 preVis 同），alpha 逐粒子 = `preA+(1−preA)/49`（`armErr=0`）；真窗 hit tick 同 (hitAlphaErr=0)。
- **帧/贴图**：`badFrame=-1 badSymbol=-1 badStretch=-1 badItems=-1`（Frame=source 固定 ImageFrame、ImageSymbol=snowpea_trail 的 IMAGE_SNOWFLAKES / puff_shroom_trail 的 IMAGE_PUFFSHROOM_PUFF2、ScaleY=scale×stretch 全 tick 对源）。

## 5. 5-1 / W5-M1 数据审计（`work\w5-review30-data-r141\audit30.js` → `audit30.txt`）

- 数据 hash（未变，与 REVIEW28/29 逐字同）：`actors.json 59A69D23D612F755C2329CD56CB534552596F776E9720245E93B95D0F9DC1C4F`、`particles.json 62E970C4DA50A87508D5D5621CC9519F4B19CEB5425B5F547AB0AC02A738DE4B`、`5-1.json 3E1D9977BEB6DA832104D85E83B5D6E80DE05F44C5A3448A6C5A8C0C12C048D8`。
- `audit30.js`（由上一轮同口径审计脚本仅改输出路径，仍**只审 5-1/W5-M1**；未重跑 50 关全量）→ `W5-FOCUS bad=0`（budgets=10 flagWaves=1）。5-1：schema3、index41、area5、sub1、cap=true、terrain roof/rows5/playable[0..4]、chooser capacity10/required6/pool33 精确 SeedType0..32 且无 FLOWER_POT/无重复、allowed `[ZOMBIE,CONEHEAD_ZOMBIE,BUNGEE_ZOMBIE]`、startingSun50、nextLevel 5-2、reward.seeds=[FLOWER_POT]、music grazetheroof、background5/offsetX−220、intro houseLabel.textKey PLAYERS_ROOF、street [Z_01,Z_02,Z_21]/capacity10、dave startKey 1201、waves10/firstCountdown1800/flagWaves[9]、10 预算 base=floor(i/3)+1、flag plainNormals=4、pointsAfterFlag=5、mult1、intro BUNGEE @5,9、w9 forced=[ZOMBIE×4,FLAG_ZOMBIE,BUNGEE_ZOMBIE]、missing 仅末波。5-10 仍 schema3 cap=false；5-2..5-9 仍 v2 pending（未审为通过）。
- **真实 5-1 选卡 / 预览 / 场景数据（新 seed 20261230、双窗同，`p800a run.log:170-172`）**：`poolExact=True pool=33 hasFlowerPot=False required=6 pots=25 street=[Z_01,Z_02,Z_21] cap=10 houseKey=PLAYERS_ROOF houseLabel=W5R30DSnow's House cap=True waves=10 first=1800 flags=[9] music=grazetheroof reward=FLOWER_POT`；选择六卡 `[SNOW_PEA,PEASHOOTER,CABBAGE_PULT,CHOMPER,SPIKEWEED,WALL_NUT]`；SNOW_PEA(0,1) 种在预置盆上成功，真实 Z_01@300 row1。
- 既有旧账不重复计新 FAIL：`presentation.gameOverArt=gameover_1_2.png`（旧）、particles 旧引用（旧）、5-2..5-9 pending、5-10 cap=false。

## 6. 未跑 / UNVERIFIED / 诚实边界

- 按用户新指示：**未重跑** 1-1..4-10 旧全量/旧探针、前轮 19 条旧回归；未做 HD/全屏/1920×1080、中文、音频听感/波形/录屏/像素差分；本席所有探针 `--mute`。
- 未跑 5-2..5-10 真窗、Boss；未重跑 REVIEW29 的夜 2-7 Puff 真窗（本轮 Puff 只以 shipped `puff_shroom_trail` 纯态 + 独立源模型覆盖，非真窗；5-1 真窗用 SNOW_PEA）。
- 独立探针每窗各 1 次（纯态 seed 30001/30002，真窗 seed 20261230；800×600 与 1280×720-Wide 逐值同）；官方 R49 双窗各 1 次（其自带 seed/场景）；未在 1024×768 等重跑。
- **已披露的模型合并边界（非本轮新 FAIL，不当作 source 全等）**：项目 `Finished`/移除在 hit+50，源 `PvzpParticleSystem::Update` 的 `mDead` 因 emitter 存活标记在 source emitter Update 之后才评估，实际 hit+51 才置位（`PvzpParticle.cpp:726-740`）；hit+49 源 fraction=50/49 不 clamp→alpha 负→`DrawParticle:1036-1042` clamp 到 0，与项目 fraction clamp 1→alpha 0 同为不可见。本轮 R93 未改此边界；探针确认 hit+50 项目 Finished/live0。
- 源 `FadeOut` 的其他用户 `zamboni_smoke.FadeOut`（同形 50 tick 定义，Z_13 用）仍未被项目 `TriggerCrossFade` 调用（全仓仅 `LevelRuntime.Particles.cs:108,208` 两处 projectile trail 调用）；本轮未触达/未审其接线，不算 PASS，也不是新 FAIL。
- 未做独立截图比对/像素级渲染验证；本轮判据是逐 tick 的 state/render item 数值与源公式及 shipped data 的对照。

## 7. 证据索引（除注明外相对 `D:\all\项目\DSH工作区\`）

- 基线：`work\w5-review30-data-r141\run-baseline30.ps1`、`baseline-console.out`、`build.log`、`core.log`、`coordinate-gate.log`、`levelid-gate.log`、`capability-check.log`、`validate-data.log`、`selftest-1-1.log`、`save-golden.log`、`head.txt`、`status-before.txt`。
- 官方 R49：`work\w5-review30-data-r141\run-r49-30.ps1`、`r49-console.out`；`runs\w5rev30data_r49_800\run.log`（`:257,535,536,2240,2243,2245,2399,2413`）、`runs\w5rev30data_r49_1280\run.log`（同号，META `:3079`）。
- 独立探针：`work\w5-review30-data-r141\scratchproj\src\Dev\W5Review30DataProbe.cs/.tscn`、`run-scratch30.ps1`、`scratch-build.log`、`p800a-console.out`、`p1280a-console.out`；`runs\w5rev30data_p800a\run.log`（`:14-22,170-185,197,273`）、`runs\w5rev30data_p1280a\run.log`（同号）。
- 数据：`work\w5-review30-data-r141\audit30.js`、`audit30.txt`（SHA256 前16 `C9C88CAEE7ED9723`）。
- 原版锚点：PvZ `PvzpLib\PvzpParticle.cpp:328-470`（SpawnParticle 末尾 UpdateParticle→age++）、`:614-672`（UpdateParticle：637-645 hold 条件、650 timeValue、670 age++）、`:726-772`（system/emitter Update、CrossFadeParticle）、`:844-946`（CrossFadeLerp 与 GetRenderParams 916-945）、`:1028-1056`（source 不直画、target 用 source frame、alpha clamp）、`:1175-1232`（CrossFadeEmitter/CrossFade）、`PvzpLib\Definition.h:180-216`、`PvzpLib\PvzpCommon.h:119-140`（track/curve 评估）。
- 项目锚点（5cdb7b3）：`src\Actors\ParticleEffects.cs:617-664`（R93 fade 分支 fall-through；`:628-630` CrossFadeAge 门控；`:632-643` age>=duration hold；`:644-662` timeValue/fields/pos/spin/age++）、`:900-907`（R92 target alpha）、`:918-938`（scale/stretch/spin/frame/clip）、`:955-996`（TriggerCrossFade，`:985` CrossFadeAge=1）；`src\Level\LevelRuntime.Particles.cs:185-257`（R90 same-tick skip）；`src\Dev\R49W5M1Probe.cs:2347-2460`（R93 source 观测）；`tests\PVZGodotZP.Core.Tests\World5M1R87Tests.cs:424-547`（R93 Core test）；`src\Data\GameData\particles.json` 的 `snowpea_trail`/`puff_shroom_trail`（emitter0 flags41/D20/fields2,6；FadeOut crossFadeDuration50/alpha1→0）。
- 文档：`docs\W5_M1_R93.md`、`docs\W5_M1_R92.md`、`docs\INDEPENDENT_W5_M1_REVIEW29_{DATA,MECH,VISUAL}_R141.md`（上一轮同根因 FAIL，本轮关闭）。

**最终判定（第三十轮数据 / 交互 / 预览席，审定 HEAD 5cdb7b3）：PASS — 0 个新 FAIL。R93 的 FadeOut source 继续 aging / 仅 duration-1 hold 经独立源模型（新 seed 20261230，纯态两份 shipped 定义 + 真 5-1 SNOW_PEA，800 与 1280-Wide 逐值同）逐 tick 全字段 0 差复验成立，R92 target 时间表保持；5-1 数据 fresh bad=0；fresh 基线全绿。未跑项见 §6，不写成 PASS。**
