# W5-M1 第二十九轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：fresh `w5-review29-data`（第二十九轮数据/交互/预览只读席；未参与 R49–R92 制作，也未参与前 28 轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review29`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`6431f06baeb72580af0fd2f1b60c1886a9e82bb9`（R92，fade-out target age/fraction 与 target-alpha timeValue 拆分）。开工 `git status --short` 为空；HEAD 未变；本席未改 production/test、未 commit；仓库内只新增本文件。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。`work`=`D:\all\项目\DSH工作区\work`，`runs`=`D:\all\项目\DSH工作区\runs`。
> 已读：FIDELITY_GATES 全文；WORLD5_SCOPE §0–§3；W5_M1_R49..R92 全部轮次标题/修法/残余（R90/R92 全文）；前 28 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..28}_{DATA,MECH,VISUAL}_R141.md` 的结论与 FAIL 摘要（REVIEW28 三份关键段）；`git show 6431f06` 全部。并读 PvZ `PvzpLib/PvzpParticle.cpp:328-470,614-672,726-772,788-842,844-946,1028-1056,1175-1232`、`Lawn/Projectile.cpp:942-975,1154-1166`、`PvzpLib/EffectSystem.cpp:101-114`、`PvzpLib/Attachment.cpp:859-911`。
> 范围：按用户最新指示只验 5-1/W5-M1 与近期 R92 改动；**不重跑 1-1..4-10 旧全量/旧探针**；只保留必要 Core/gates/selftest/golden。本轮结果不得外推为 5-2..5-10 或 50 关全量通过。

## 0. 结论（先给 lead）

**FAIL（数据 / 交互 / 预览席，第二十九轮；审定 HEAD 6431f06）— 1 个新 FAIL：`REVIEW29-DATA-01`（G3 逐帧 FadeOut source 侧；与同轮机制席 `REVIEW29-MECH-01` 同一根因，本席用独立数据/alpha-scale oracle 复现，不另计第二个缺陷）。**

- **R92 的 target 相位修复独立复验成立**（数据/交互/预览席视角）：`ParticleEffects.cs:992` arm 时 `CrossFadeAge=1`；`911-913` `fraction=CrossFadeAge/49`、`targetTimeValue=(CrossFadeAge-1)/49`。本席新 seed 20261229 的仓外双窗探针逐 tick 核对 target 时间表全过：arm `Updates` 不变/age1/alpha 误差 0；hit+1..48 target age=n+1；hit+48 渲染 alpha 全为 0.0204081535(=1/49) 且可见；hit+49 age50、live>0、渲染 0 项；hit+50 Finished/live0/Updates=pre+50、removedAfterHit=50。官方 R49 双窗 fresh 各 **143 pass/0 fail**、VALUES 91/0、digest 同 `9C054AD5209480E2` len1068（§3）。
- **新 FAIL `REVIEW29-DATA-01`（FadeOut 期间 source 粒子被冻结，源亲 alpha/scale 不再随 tick 演化）**：源 `PvzpParticleEmitter::Update()` 对每个粒子继续 `UpdateParticle`；只有 `age>=duration` 的 cross-fading 粒子才 hold 在 duration−1（`PvzpParticle.cpp:637-645`），未到 duration 仍按 `timeValue=age/(duration−1)`→fields→`age++` 演化（`:650-670`），target 渲染经 `GetRenderParams` 逐 tick 混入该真实 source `aCrossFadeParams`（`:916-945`）。项目 `ParticleEffects.cs:617-640` fade 分支无 `p.Age++`，`:628` 用冻结 `p.Age` 重算 `TimeValue`，故 hit+1 尚与源相同、**hit+2 起冻结**；`903-915,925` 的 source alpha/scale 不再演化。本席独立源模型（新 seed 20261229）实测：真实 5-1 SNOW_PEA **46/48 tick alpha 不符、firstBadN=2、maxAlphaDiff=0.628189206；scale mismatch 47/48、maxScaleDiff=0.973068595**；真实 2-7 PUFF **46/48、firstBadN=2、maxAlphaDiff=0.564810038；scale 47/48、maxScaleDiff=0.852640986**；纯态 snowpea_trail **46/48、maxAlphaDiff=0.557513952、maxScaleDiff=0.962432146**；纯态 puff_shroom_trail **46/48、maxAlphaDiff=0.622906566、maxScaleDiff=0.89487946**。800 与 1280-Wide 逐值同。**只影响命中后的拖尾呈现（过亮/过大/位置停住），无 gameplay/RNG/伤害/音频影响；根因早于 R92，不是 R92 目标相位算错。** 证据与修法见 §4.2/§4.3。
- **5-1 数据 PASS**：`src/Data` 在 e5b615c..HEAD 0 改动；`actors.json`、`particles.json`、`5-1.json` SHA-256 与 review28 逐字相同；本席 5-1 focus 审计 `bad=0`（10 预算波、flag[9]、BUNGEE intro@5,9、旗波 forced 算术、33 卡池=SeedType0..32、allowed3、reward FLOWER_POT、music grazetheroof、street[Z_01,Z_02,Z_21]/cap10、house PLAYERS_ROOF、dave1201），且真实 5-1 选卡窗口（新 seed）实测 pool33 精确等于 0..32 顺序、无 FLOWER_POT、required6、pots25、cap=true、waves10、first1800、reward FLOWER_POT（§5）。
- **fresh 基线全绿**：build exit0（0 errors）；Core **1952 passed / 0 failed / 0 skipped**；CoordinateGate **PASS 202 files**；LevelIdGate **PASS 183 files**；capability current；`--validate-data` exit0 **levels=50 … crossIssues=0**；1-1 selftest **239 pass / 0 fail**；save golden **30 pass / 0 fail**（既有 KNOWN-REJECT `2-5-whack-loot-r55` 仍在，同前）。
- 未跑/未证见 §6；不把未跑项写成 PASS。

## 1. 只读边界 / 审定改动（e5b615c..HEAD）

- HEAD=`6431f06`（`fix(w5-m1): round-92 — fade-out hit tick target age1/fraction1/49; split target alpha time; remove hit+50`）；上一提交 `72e4b38` 是 review28 三份文档。开工 `status-before.txt` 0 字节，`head.txt` 同 HEAD。
- `git diff --stat e5b615c..HEAD` 9 文件 551+/31−：docs 5（REVIEW28 DATA/MECH/VISUAL、W5_M1_R90 指针 2 行、W5_M1_R92 新 59 行）；`src\Actors\ParticleEffects.cs`（R92，唯一 production 行为改动）；`src\Dev\R49W5M1Probe.cs`；`tests\PVZGodotZP.Core.Tests\World5M1R87Tests.cs`；`src\Level\LevelRuntime.Particles.cs` 仅注释。**`src/Data` 0 改动**（`git diff e5b615c..HEAD -- src/Data` 空）。
- R92 production：`TriggerCrossFade` 的 `CrossFadeAge` 从 0 改 1（:992）；`FillRenderItems` 拆 `fraction=Clamp(CrossFadeAge/49)` 与 `targetTimeValue=Clamp((CrossFadeAge-1)/49)`（:910-914）；`UpdateParticle` fade 分支未改（仍 :625 `age>=total` 删、:627 `++`、:628 用 `p.Age` 重算 TimeValue、无 Age++）。R90 的 same-tick skip（`LevelRuntime.Particles.cs:242-243`）保留。
- 收工时 `git status --short` 仅显示另两席未跟踪文档 `docs/INDEPENDENT_W5_M1_REVIEW29_MECH_R141.md`、`..._VISUAL_R141.md`（非本席写入；本席只新增本报告）。
- 全部本席脚本/日志/隔离 profile/仓外 scratch 在 `work\w5-review29-data-r141\` 与 `runs\w5rev29data_*`；`scratchproj` 由 HEAD 镜像：`src` 1387 文件逐文件 hash 与主仓相同（加探针前），只另加 `src\Dev\W5Review29DataProbe.cs/.tscn`；主仓无写入。

## 2. 本轮 fresh 基线（`work\w5-review29-data-r141\run-baseline29.ps1`，串行）

| 门禁 | 实测（6431f06） | 日志（相对 `work\w5-review29-data-r141\`） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug` | exit0，0 errors | `build.log`、`baseline-console.out` |
| Core tests | **1952 passed / 0 failed / 0 skipped**（16 s） | `core.log:4` |
| CoordinateGate | **PASS 202 files** | `coordinate-gate.log:1` |
| LevelIdGate | **PASS 183 files** | `levelid-gate.log:1` |
| capability `--check` | `capability report is current` | `capability-check.log:1` |
| `--validate-data` | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=9 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `validate-data.log:11` |
| 1-1 selftest | exit0；`passes=239 failures=0` | `selftest-1-1.log:1379` |
| save golden | exit0；`GOLDEN SAVE SUMMARY pass=30 fail=0`（KNOWN-REJECT 同前） | `save-golden.log:32` |

## 3. 官方 R49W5M1Probe 双窗 fresh（`-NoBuild`，基线同一构建）

| 窗（tag） | 结果 | 证据 |
| --- | --- | --- |
| 800×600 `w5rev29data_r49_800`（exit0，18.8 s） | VALUES **91/0**；SUMMARY **143/0** | `runs\w5rev29data_r49_800\run.log:535,2411`；digest `:257` |
| 1280×720-Wide `w5rev29data_r49_1280`（exit0，25.1 s） | VALUES **91/0**；SUMMARY **143/0**；同 digest | 同号 `:535,2411`；META `:3077` |

- 双窗 `R49 DIGEST battle=9C054AD5209480E2 len=1068`；VALUES 同：`potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`。
- **R92 HIT 行（双窗同，`:2243`）**：`hitTick=136 preHitUpdates=136 updatesAtHit=136 crossFadeAgeAtHit=1 hitAlphaOk=True preVis=4 hitVis=4 hitAlphaMin=0.5085304 crossFades=1 goneTick=186 removedAfterHit=50 updatesAtGone=186`。即 arm tick 不 Step 且已 age1/fraction1/49；hit+48 末可见、hit+49 不可见、hit+50 删除（review28 的 age0/remove51 已改）。
- R88 行（`:2240`）同步：`trailMaxUpdates=185 trailGoneTick=186 trailUpdatesGone=186 trailFinished=True trailCrossFades=1 trailFollowCount=135 trailAgeAt20=0`（R90 时 186/187；R92 早 1 tick）。R89 TORCH 行（`:2397`）不变：`convStep=157 sameIdPea=True trailFinishedAtConv=True liveAtConv=0 updatesAtConv=36 totalAtConv=7 frozen=True noReappear=True age20=[16,11,6,1] pairs=91`。两窗逐值同。

## 4. 本席独立探针（仓外 scratch，新 seed 20261229，800×600 与 1280×720-Wide 各 14 pass / 4 fail）

源码：`work\w5-review29-data-r141\scratchproj\src\Dev\W5Review29DataProbe.cs` + `.tscn`；runner `run-scratch29.ps1`；build `scratch-build2.log`（0 errors，149 warnings）。最终日志：`runs\w5rev29data_p800b\run.log`（exit1，4.6 s，`:310` SUMMARY 14/4）、`runs\w5rev29data_p1280b\run.log`（exit1，同值，`:310`）。窗口：800 `window=800x600 visible=800x600 offset=(0,0)`；wide `window=1280x720 visible=1066x600 offset=(133,0)`。

### 4.1 新角度与源模型

1. **新 seed 20261229** 走真实 `LevelScene→Intro→Chooser→Battle`（真选卡、真 `TryPlant`、真 `rt.Step()`+`Actor.SyncVisualFrame()`）；不是 R49 默认 seed。
2. 独立 oracle 从 PvZ 源逐行推导并写死：target arm `mParticleAge=1`（`SpawnParticle` 末尾 `UpdateParticle:670 age++`）、fraction=`(n+1)/49`（`:922`）、target own alpha timeValue=`n/49`（`:650`）且 shipped FadeOut `particleAlpha` 为线性 1→0、`CrossFadeLerp:844-851`；source 侧按 `UpdateParticle:637-645,650-670` **每 tick 继续 aging**（crossFadeDuration>0 的粒子只在 age>=duration 时 hold 到 duration−1），`SourceTimeValue`/`SourceAlpha`/`SourceScale` 独立实现。
3. **对 50 个 FadeOut tick 全链逐 tick 比较 alpha**（不是只查 arm 或末帧）；其中 n=1..48 逐粒子对 source-faithful oracle；并独立比较 `ScaleX`。覆盖率：纯态 shipped `snowpea_trail`/`puff_shroom_trail`（14 Step 后 arm，2 活粒子 ages=[10,5]、dur=[20,20]）+ 真 5-1 SNOW_PEA HIT + 真夜 2-7 PUFF_SHROOM HIT（两者共用同一 FadeOut 数据）；另加 **零粒子 arm 边界**：fresh state（尚未 spawn）`TriggerCrossFade` 后 hold=50，恰第 50 Step `Finished`、Updates=50、无 spawn（匹配源空 source emitter 的 system mDead=hit+50）。

### 4.2 R92 TARGET 时间表：全部 PASS（双窗同值）

| 组 | 实测（`runs\w5rev29data_p800b\run.log` 行号） | 结果 |
| --- | --- | --- |
| A 纯态 snowpea_trail | 14 Step live2/vis2；arm `Updates` 14→14、age1、armErr=0、armAlphaMin=0.73402518；n=1..48 age=n+1；n=48 alpha 全 0.0204081535；n=49 age50 live2 vis0 finished=False updates63；n=50 updates64 Finished live0 total2→2 | **PASS**（`:16-19`） |
| A 纯态 puff_shroom_trail | 同构：arm age1 armErr0 armAlphaMin=0.721087873；n48 alpha=0.0204081535；n49 age50 live2 vis0；n50 updates64 Finished live0 | **PASS**（`:21-24`） |
| D 零粒子 arm | live0=0 trig=True firstFinishedStep=50 Updates=50 total=0 | PASS（`:26`） |
| B 真 5-1 SNOW_PEA | shot step86，trail=proj+(8,13) updates1；hit stepAfterShot57：preHitUpdates58→updatesAtHit58、ageAtHit1、hitAlphaErr0、preVis4→hitVis4、live4、total11、fades0→1、hits0→1；后续 removedAfterHit=50、finalUpdates108、Finished、live0、total11→11 | **PASS**（`:180-187`） |
| C 真 2-7 PUFF_SHROOM | shot step138，trail=proj+(13,13) updates1；hit stepAfterShot30：pre31→at31、age1、hitAlphaErr0、preVis4→hitVis4、live4、total6、fades0→1 hits0→1；removedAfterHit=50、finalUpdates81、Finished live0 total6→6 | **PASS**（`:292-297`） |

- 这两组都确认：**arm tick 不 Step source**（Updates 不变）、**target 已 age1 且 fraction=1/49、target timeValue=0**（hit tick alpha 逐粒子误差 0）、hit+1..48 alpha 对 target oracle（含 source 正常演化）只在 §4.3 的 source 侧失败；n=48 收敛为 1/49、n=49 不可见、n=50 删除均符合 R92 声明。

### 4.3 新 FAIL `REVIEW29-DATA-01` — FadeOut source 粒子从 hit+2 起被冻结（alpha/scale 失真）

**源证据**：
- `PvzpParticle.cpp:788-842`：`PvzpParticleEmitter::Update()` 每 tick 遍历 `mParticleList` 对每个粒子 `UpdateParticle`；`CrossFadeEmitter`（`:1175-1198`）只设 countdown/ID 并 `CrossFadeParticle`，不改 source 粒子 age。
- `:635-672`：**:637-645 只有 `mParticleAge >= mParticleDuration`** 才走 `else if (mCrossFadeDuration > 0) mParticleAge = mParticleDuration-1` 的 hold；未到 duration 的源粒子继续 `:650 mParticleTimeValue = mParticleAge/(mParticleDuration-1)` → `:651-668` fields/position/spin → **`:670 mParticleAge++`**。两条 trail 的 source emitter `particleDuration=20`、`particleFlags=41`（bit4 PARTICLE_LOOPS 未置，故到 duration 是 crossFadeDuration hold 而非 loop）；hit 后源 alpha 会继续沿 `particleAlpha`（t0=1 → t.8=0.4..0.8 → t1=0）降到 0；scale 沿 `particleScale`（t0=.3 → … → t1=0）继续变化。
- `:853-946 GetRenderParams`（target 的渲染）：`:916-945` 递归取 source 的 `aCrossFadeParams`；`:922 aFraction=target.mParticleAge/(source.mCrossFadeDuration-1)`；`:923-928` 混源/目标的 RGBA 与 scale，`:930-934` stretch/spin/pos。FadeOut 的 `particleScale`/fields 未设（`FloatTrackIsSet=false`），故 `CrossFadeLerp:846-849` 令 target 最终 **scale/spin/position 直接取 source 当前 tick 的值**，alpha=`sourceAlpha(n)+(targetAlpha-sourceAlpha(n))*fraction`。
- `:1030-1031 DrawParticle` 只禁止“直接画 source”；target 仍用 source 的 `aParticle` 取 image/frame（`:1048-1053`）。即 source 不是被冻结，而是作为每 tick 变化的 blend From 输入。

**项目断点**（6431f06，`src\Actors\ParticleEffects.cs`）：
- `617-640` fade 分支：`:625-627` 是 R92 正确的 `CrossFadeAge` target age；但 **`:628 p.TimeValue = p.Age/(p.Duration-1)` 用从 arm 起不再增加的 `p.Age` 重算**，该分支没有 `p.Age++`（正常分支在 `:668`）。所以 arm 时 TimeValue 还是上一常规 Step 的 `(Age−1)/(Dur−1)`；hit+1 的 fade Step 设为 `Age/(Dur−1)`（恰好等于源 hit+1 的首次 Update，故 n=1 仍同）；**hit+2 起项目 TimeValue 恒定，而源继续 age+1 直到 duration−1→timeValue1**。同时 fieldType6 的 `Evaluate(TimeValue)−EvaluateFromLast(LastTimeValue)` 在 hit+1 后为 0，位移增量停住（本席只逐项量化 alpha/scale；pos 由机制席量化）。
- `FillRenderItems:901-915`：`:903-904` 读 source 的 `ReadParticleTrack(Alpha)`（用冻结 TimeValue）；`:911-913` 的 target 部分本身是 R92 正确实现；`:925` `scale=ReadParticleTrack(Scale)*ScaleOverride` 同样被冻结。项目也未做 source→target 的 RGB/scale/pos 混合，但 FadeOut target 的 scale/pos 未设时源版直接取 source 值，因此本 FAIL 的 alpha/scale 差距不依赖该混合，单由 TimeValue 冻结即可产生。
- 注释 `:621-624` 写“the source particle is held on its current frame … No natural lifetime expiry while fading”是误读：源只在 age>=duration 才 hold。

**本席独立实测（新 seed 20261229；800×600 与 1280-Wide 逐值同；`p800b/p1280b run.log:17-24,187,297,310`）**：

| 场景 | alpha 不符 tick | 首个不符 n | maxAlphaDiff | scale 不符 tick | maxScaleDiff |
| --- | ---: | ---: | ---: | ---: | ---: |
| 纯态 snowpea_trail（ages[10,5] dur20） | **46/48** | **2** | **0.557513952** | 44/48 | 0.962432146 |
| 纯态 puff_shroom_trail（ages[10,5] dur20） | **46/48** | **2** | **0.622906566** | 44/48 | 0.89487946 |
| 真 5-1 SNOW_PEA HIT（hit 后 4 粒子） | **46/48** | **2** | **0.628189206** | 47/48 | 0.973068595 |
| 真 2-7 PUFF_SHROOM HIT（hit 后 4 粒子） | **46/48** | **2** | **0.564810038** | 47/48 | 0.852640986 |

- firstAlphaBadN=2 而非 1 的原因：项目 hit+1 的 fade Step 会把 `p.TimeValue` 设为 `Age/(Duration−1)`，与源 hit+1 第一次 `UpdateParticle` 的 timeValue 相同；从 hit+2 源再加 1 tick 才分叉。hit+48 时 fraction=1 → alpha 统一为 target 的 1/49（alpha 误差 0），掩盖了 source 仍冻结的事实；但同 tick 源 scale 已到 0（tv=1），项目仍是冻结的旧 scale（scale mismatch 到 47/48）。故“末帧 alpha 对”不等于 FadeOut 全链正确。
- **为何现断言漏掉**：官方 R49 `R49W5M1Probe.cs:2341-2343` 的 `hitAlphaOk` 只比 hit tick arm 的 1/49；Core R92 测试（`World5M1R87Tests.cs:399-418`）在 n=1..47 只判渲染数量并赋 `previousAlphas=alphas`（:406，其后未用），只在 n=48 比较 alpha（fraction=1 收敛点）与 n=49/50。两者对 n=2..47 的 source 演化是盲区，所以 143/0 与 1952/0 不能作为全链 PASS。
- **判定/严重度**：FAIL（G3 粒子，低–中；仅呈现）。每次 SNOW_PEA/PUFF（及其他共用 FadeOut 的 detach；5-1 可达）命中后 48 个可见 tick 中 46 个 alpha 不符（最大差 0.628 真窗），scale 最大差 0.973；画面表现为拖尾命中后过亮、过大、位置停住；无伤害/RNG/碰撞/音频影响。R92 未引入该回归（根因早于 R92，R88 后 5-1 可触发），但本轮“FadeOut 全链”复验发现，属本轮新 FAIL；与 `REVIEW29-MECH-01` 同根因。
- **修法方向（只读建议）**：`ParticleEffects.cs:617-640` fade 分支按源对齐 source 年龄：每 tick 若 `p.Age>=p.Duration` 则 `p.Age=p.Duration-1` 并 hold；否则用 `p.Age/(p.Duration-1)` 作为 TimeValue→fields/position/spin/animation→`p.Age++`、`LastTimeValue=TimeValue`；`CrossFadeAge` 仍只作 target age（R92 相位），命中+50 的删除仍由 `CrossFadeTotal` 管。随后把 R49 `hitAlphaOk` 与 Core R92 测试扩成逐 tick（不只 n=48/计数）的 source-alpha/scale/pos oracle，并更正 :621-624 注释。

### 4.4 首跑自纠（不是产品 FAIL）

- `runs\w5rev29data_p800\run.log` / `p1280`（首版仓外探针）：9 pass / 5 fail。其中 5 个失败均为本席 oracle 初版假设错误：① 假设 source alpha 恒为 arm 前值（实际 hit+1 起按源继续演化；`MaxAlphaErr` 在 n=1 报 0.033/0.030 即此因）；② 假设 `Finished` 后 `Step()` 还会使 `Updates` 增加（实际 `Step:499` 的 `if (Finished) return`，应为 `Updates==50`）。只改仓外探针 oracle（加入 §4.1 的 source 演化模型、修正 D 断言），**主仓未动**；重编（scratch-build2.log 0 err）后 `p800b`/`p1280b` 各 **14 pass / 4 fail**，4 个 fail 全是 §4.3 的 source-age gap。首跑日志保留可核。

## 5. 5-1 / W5-M1 数据审计（`work\w5-review29-data-r141\audit29.js` → `audit29.txt`）

- 数据 hash（未变，与 review28 逐字同）：`actors.json 59A69D23D612F755C2329CD56CB534552596F776E9720245E93B95D0F9DC1C4F`、`particles.json 62E970C4DA50A87508D5D5621CC9519F4B19CEB5425B5F547AB0AC02A738DE4B`、`5-1.json 3E1D9977BEB6DA832104D85E83B5D6E80DE05F44C5A3448A6C5A8C0C12C048D8`。
- `audit29.js` **只审 5-1/W5-M1（未重跑 50 关全量）**：`W5-FOCUS bad=0`；5-1 schema3、index41、area5、sub1、cap=true、roof/rows5/playable[0..4]、chooser capacity10/required6/pool33（精确等于 SeedType0..32，无 FLOWER_POT、无重复、全部在 actors.plants）、allowed=`[ZOMBIE,CONEHEAD_ZOMBIE,BUNGEE_ZOMBIE]`、startingSun50、nextLevel5-2、reward.seeds=[FLOWER_POT]、music grazetheroof、background5/offsetX−220、intro houseLabel.textKey PLAYERS_ROOF、streetZombies types[Z_01,Z_02,Z_21]/capacity10、dave startKey1201、waves10/first1800/flagWaves[9]、10 预算 base=floor(i/3)+1、flag plainNormals=4、pointsAfterFlag=5、mult1、intro BUNGEE@5,9、w9 forced=[ZOMBIE×4,FLAG_ZOMBIE,BUNGEE_ZOMBIE]、missing 仅末波。5-10 仍 schema3/cap=false（未动；5-2..5-9 仍 v2 pending，未审为通过）。
- **真实 5-1 选卡/预览数据（新 seed 20261229 真窗口，双窗同）**：`poolExact=True pool=33 hasFlowerPot=False required=6 pots=25 street=[Z_01,Z_02,Z_21] cap=10 houseKey=PLAYERS_ROOF cap=True waves=10 first=1800 flags=[9] music=grazetheroof reward=FLOWER_POT`（`p800b run.log:175`）。`houseLabel=W5R29DSnow's House` 是运行时本地化值，比较用数据 `Intro.HouseLabel.TextKey`。
- 既有旧账不重复计新 FAIL：`presentation.gameOverArt=gameover_1_2.png`（旧）、audit 旧 `tall_nut_block` image 未注册/`digger.headLightParticle` 旧未用引用（review28 原文，本轮数据未变未重跑全量）、5-2..5-9 pending、5-10 cap=false。

## 6. 未跑 / UNVERIFIED / 诚实边界

- 按用户新指示：**未重跑** 1-1..4-10 旧全量/旧探针、review28 的 19 条旧回归、旧 W4 回归；**未做** HD/全屏/1920/1080、中文 5-1、音频听感/波形/录屏/像素差分。本席数据/交互/预览席，全部探针 `--mute`。
- 未跑 5-2..5-10 真窗、Boss；未重跑 review27/28 全部其它独立探针；不把这些写成 PASS。
- 独立探针各窗 1 次（seed 20261229，800×600 与 1280×720-Wide；`p800b`/`p1280b` 同值）；官方 R49 双窗用其自带 seed/场景各 1 次；未在 1024×768 等重跑。
- **已披露的模型合并边界（非本轮新 FAIL，不当作 source 全等）**：R92 把 `Finished`/移除放在 hit+50（target/emitter 在 Update 中 age>=50 删除，`DrawParticle` 已无可画项）；源 `PvzpParticleSystem::Update` 的 `mDead` 因 emitter 存活标记是在 source emitter 先 Update 后评估，实际到 hit+51 才置位（`PvzpParticle.cpp:726-739`）。两者 hit+50 后均无可见像素，故不另计 FAIL，但项目 `Finished` 不等于源 system mDead。源 hit+49 的 fraction=50/49 不 clamp→alpha 为负，被 `DrawParticle:1036-1042` clamp 到 0；项目 `fraction` clamp 1→alpha 0，均不可见（等价可见性）。零粒子 arm 时源 system mDead=hit+50，与项目一致。
- `particles.json` 另有 `zamboni_smoke.FadeOut`（定义同 50 tick，Z_13 用）但 `TriggerCrossFade` 仅被 `LevelRuntime.Particles.cs:108,208` 的 projectile trail 调用；本轮未触达/未审其接线，不算 PASS。

## 7. 证据索引（除注明外相对 `D:\all\项目\DSH工作区\`）

- 基线：`work\w5-review29-data-r141\run-baseline29.ps1`、`baseline-console.out`、`build.log`、`core.log`、`coordinate-gate.log`、`levelid-gate.log`、`capability-check.log`、`validate-data.log`、`selftest-1-1.log`、`save-golden.log`、`head.txt`、`status-before.txt`。
- 官方 R49：`work\w5-review29-data-r141\run-r49-29.ps1`、`r49-console.out`；`runs\w5rev29data_r49_800\run.log`（`:257,535,2240,2243,2397,2411`）、`runs\w5rev29data_r49_1280\run.log`（同号，META `:3077`）。
- 独立探针：`work\w5-review29-data-r141\scratchproj\src\Dev\W5Review29DataProbe.cs/.tscn`、`run-scratch29.ps1`、`run-probe-pair29.ps1`、`scratch-build.log`、`scratch-build2.log`；最终 `runs\w5rev29data_p800b\run.log`（`:16-26,174-187,285-297,310`）、`runs\w5rev29data_p1280b\run.log`（同号）；首跑自纠 `runs\w5rev29data_p800\run.log`、`runs\w5rev29data_p1280\run.log`。
- 数据：`work\w5-review29-data-r141\audit29.js`、`audit29.txt`。
- 原版锚点：PvZ `PvzpLib\PvzpParticle.cpp:328-470`（SpawnParticle 末尾 UpdateParticle→age++）、`:614-672`（UpdateParticle：637-645 hold 条件、650 timeValue、670 age++）、`:726-772`（system/emitter Update、CrossFadeParticle 由 `SpawnParticle` 创建 target、mCrossFadeDuration 继承）、`:844-946`（CrossFadeLerp 与 GetRenderParams 922-944）、`:1028-1056`（source 不直画、target 用 source frame、alpha clamp）、`:1175-1232`（CrossFadeEmitter/CrossFade 创建 target）、`Lawn\Projectile.cpp:942-975,1154-1166`（UpdateMotion→Die→AttachmentCrossFade→AttachmentDetach→AttachmentUpdateAndMove early return）、`PvzpLib\EffectSystem.cpp:101-114`（attachment 不在此处 Update）、`PvzpLib\Attachment.cpp:859-911`（CrossFade/Detach）。
- 项目锚点（6431f06）：`src\Actors\ParticleEffects.cs:617-640`（fade 分支，`:625-628`）、`:668`（正常 age++）、`:901-915`（FillRenderItems alpha/source blend，`:903-904` 读冻结 TimeValue、`:911-914` R92 target 公式）、`:925`（scale）、`:962-1003`（TriggerCrossFade，`:992` age=1）；`src\Level\LevelRuntime.Particles.cs:232-244`（R90 same-tick skip）、`:108,208`（TriggerCrossFade 调用）；`src\Dev\R49W5M1Probe.cs:2292-2351`（R92 hitAlphaOk 仅 hit tick）；`tests\PVZGodotZP.Core.Tests\World5M1R87Tests.cs:370-418`（R92 测试；`:406` previousAlphas 未再比，`:407-413` 仅 n=48）。
- 文档：`docs\W5_M1_R92.md`、`docs\INDEPENDENT_W5_M1_REVIEW28_{DATA,MECH,VISUAL}_R141.md`、`docs\INDEPENDENT_W5_M1_REVIEW29_MECH_R141.md`（同根因 `REVIEW29-MECH-01`，本席独立复现）。

**最终判定（第二十九轮数据 / 交互 / 预览席，审定 HEAD 6431f06）：FAIL — 1 个新 FAIL（`REVIEW29-DATA-01`，与 `REVIEW29-MECH-01` 同根因：FadeOut 期间 source 粒子冻结，hit+2 起 alpha/scale 偏离源，46/48 tick；无 gameplay 影响）。R92 的 target age1/fraction1-49/targetTimeValue 拆分、hit+48 末可见、hit+49 不可见、hit+50 删除经官方 R49 双窗 143/0 ×2 与本席新 seed 独立双窗 14/4 逐 tick 复验成立；5-1 数据 fresh 审计 bad=0；fresh 基线全绿。未跑项见 §6，不写成 PASS。**