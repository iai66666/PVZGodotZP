# W5-M1 第二十九轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-review29-mech`（第二十九轮机制/音频只读席；未参与 R49–R92 制作，也未参与前 28 轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review29`。
> 项目：`D:\all\项目\PVZGodotZP`。审定 HEAD=`6431f06baeb72580af0fd2f1b60c1886a9e82bb9`（R92，fix(w5-m1): round-92 — fade-out hit tick target age1/fraction1/49; split target alpha time; remove hit+50）。开工 `git status --short` 为空；本席未改 production/test、未 commit，仓库内只新增本文件。
> 仓外 scratch、日志、隔离 profile：`D:\all\项目\DSH工作区\work\w5-review29-mech-r141\`、`D:\all\项目\DSH工作区\work\runs\w5rev29mech_*`、`D:\all\项目\DSH工作区\runs\w5rev29mech_*`。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。执行边界：机制/音频静态源码对照 + 真窗官方 R49 双窗 + fresh 基线门禁 + 仓外独立 scratch 探针双窗。按 lead 新范围只验 5-1/W5-M1 及近期改动；未重跑 1-1..4-10 旧全量/旧探针矩阵，未做听感/波形、HD/中文/全屏/1920、5-2..5-10。

## 0. 结论（先给 lead）

**FAIL（第二十九轮机制 / 音频席）— 新增 1 个低–中严重度 FAIL `REVIEW29-MECH-01`（G3 逐帧 FadeOut 全链）：R92 的 target 相位修复本身全部成立，但 FadeOut 期间源粒子在源版中仍按 `UpdateParticle` 正常变老到 duration−1（只有 `age>=duration` 才 hold 在最后一帧），其每 tick 的 source alpha / scale / position 仍经 `GetRenderParams(target)` 混入画面；项目 fade 分支不递增 `p.Age`，`p.TimeValue` 只在 hit+1 跳一次 `Age/(Duration−1)`（该 tick 恰与源一致）后整段冻结。=> 真实 5-1 SNOW_PEA 的 FadeOut 在 hit+2..hit+48 共 46/48 个 tick 的渲染 alpha 与源模型不符（max |Δalpha| 0.6570；scale 0.8696；位置 12.47px）；真实夜 2-7 PUFF 同（46/48、0.6304、0.8751、16.01px）；两份 shipped `snowpea_trail` / `puff_shroom_trail` 纯态各 46/49 tick 不符（0.6657 / 0.6350）。800×600 与 1280×720-Wide 逐值相同。**

- **R92 主修（REVIEW28-MECH-01）本轮 fresh 复验成立**：官方 R49 双窗各 **143 pass / 0 fail**，`hitTick=136 preHitUpdates=136 updatesAtHit=136 crossFadeAgeAtHit=1 hitAlphaOk=True preVis=4 hitVis=4 hitAlphaMin=0.5085304 crossFades=1 goneTick=186 removedAfterHit=50 updatesAtGone=186` 两窗逐值同；独立双窗探针实测纯态 arm `Updates 14→14 / CrossFadeAge 1 / fraction 1/49`、hit+49 `live>0、vis=0、age=50`、hit+50 `Finished`（`Updates=pre+50`）。即：命中 tick target age1/fraction 1/49/target own timeValue0，hit+49 不可见，hit+50 删 target/Finished —— 与源码时间表一致。
- **fresh 全量门禁全绿**：build exit0（0 error）；Core **1952 pass / 0 fail**；CoordinateGate **PASS 202 files**；LevelIdGate **PASS 183 files**；capability current；validate-data levels=50 crossIssues=0；1-1 selftest **239 pass / 0 fail**；save golden **30 pass / 0 fail**。
- **音频**：R92 diff（`git show 6431f06`）只改 `ParticleEffects.cs` / `LevelRuntime.Particles.cs` / R49 probe / Core tests / docs，**无任何音频调用点改动**；源 `Projectile::Die()`（`PvZ\Lawn\Projectile.cpp:1154-1167`）对 PUFF/SNOWPEA 只 `AttachmentCrossFade("FadeOut")`+`AttachmentDetach`，无 Foley/PlaySample；R49 143 项（含既有 cue 断言）全过。未发现 R92 的音频回归；未做听感/波形（不写 PASS）。
- 严重度低–中、仅 G3 视觉：无 gameplay/RNG/碰撞/伤害/贴图缺失/音频变化；但每次 SNOW_PEA/PUFF trail 命中（或同一 FadeOut 路径 detach）后的 FadeOut 全程（48 个可见 tick 中 46 个）alpha/scale/pos 与源不符（例 hit+16 项目首粒 alpha 0.8019，源模型 0.2337，几乎亮 0.57），属逐帧粒子不等价，按 G3 记 FAIL。该根因由 r60 的 FadeOut 简化模型引入、r88 接入 SNOW_PEA 后 5-1 可达；R92 未引入它，但 R92 的「全链复验」未覆盖它。

## 1. 已读范围 / 方法（本轮新方法）

已读：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` 全文；`docs/W5_M1_R49..R92.md`（全部标题/主修/各报告；R86..R92 全文，前段按段读）；前 28 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..28}_{MECH,VISUAL,DATA}_R141.md` 的最终判定/新 FAIL/复核项（REVIEW25–28 及 19–24 MECH 段较全）；`git show 6431f06` 全部。

原版：`PvzpLib\PvzpParticle.cpp:279-314,328-470,614-672,726-842,844-946,1028-1056,1175-1232`；`PvzpLib\Attachment.cpp:385-401`；`Lawn\Projectile.cpp:1154-1167`。项目：`src\Actors\ParticleEffects.cs:561-671,881-1003`；`src\Level\LevelRuntime.Particles.cs:97-112,185-257`；`src\Dev\R49W5M1Probe.cs:2288-2351`；`tests\PVZGodotZP.Core.Tests\World5M1R87Tests.cs:365-421`；`src\Data\GameData\particles.json` 的 `snowpea_trail`（28434+）/`puff_shroom_trail`（9546+）FadeOut 数据。

**新方法（相对前 28 轮）**：
1. 把 FadeOut 的「target 相位循环」与「source 粒子的 UpdateParticle 生命周期」分开建模：对每个 source 粒子从 hit-tick 快照的 `Age/Duration/TimeValue/Interp/FieldInterp` 独立推演源 `PvzpParticleEmitter::UpdateParticle` 每 tick 的 `mParticleAge→(age>=duration? duration−1)→timeValue→fields→position+=velocity→age++`，并按源 `GetRenderParams(target)` 的 `CrossFadeLerp(source, target, fraction)` 求 source-model alpha/scale/pos。
2. 在仓外 scratch 对真实 shipped 两份 trail 定义（纯状态 14 Step 后 TriggerCrossFade）逐 tick 对照项目 `FillRenderItems`；不仅看 hit tick，而是 hit+1..49 每个 tick 的每个粒子。
3. 真窗双窗×2 场景：真实 5-1 SNOW_PEA 真卡/真盆/Z_01（首弹）与夜 2-7 PUFF_SHROOM（共用同一 FadeOut/`puff_shroom_trail`），逐 tick 与独立源模型比较；800×600 与 1280×720-Wide。

## 2. Fresh 门禁（HEAD 6431f06，主仓 clean）

| 检查 | 本轮实测 | 日志（`work\w5-review29-mech-r141\` 下） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug` | exit0，0 error | `build.log` / `baseline.out` |
| Core tests | **1952 passed / 0 failed / 0 skipped** | `core.log` |
| CoordinateGate / LevelIdGate | **PASS 202 files / PASS 183 files** | `coordinate-gate.log` / `levelid-gate.log` |
| capability --check | exit0，capability report is current | `capability-check.log` |
| --validate-data | exit0，`levels=50 plants=49 zombies=33 ... crossIssues=0` | `validate-data.log` |
| 1-1 selftest | exit0，**239 pass / 0 fail** | `selftest-1-1.log` |
| save golden | **30 pass / 0 fail** | `save-golden.log` |
| 官方 R49 800×600 (`w5rev29mech_r49_800`) | exit0；**143 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len1068 | `D:\all\项目\DSH工作区\runs\w5rev29mech_r49_800\run.log:257,535,536,2243,2411` |
| 官方 R49 1280×720-Wide (`w5rev29mech_r49_1280`) | exit0；**143 pass / 0 fail**；同 digest；同 hit 值 | `D:\all\项目\DSH工作区\runs\w5rev29mech_r49_1280\run.log` 同号 |
| 独立 scratch `W5Review29MechProbe` 800×600 (`w5rev29mech_p800`) | exit1；**12 pass / 4 fail**（4 条全是 §4 同一源-aging断言；R92 项全 PASS） | `work\runs\w5rev29mech_p800\run.log` |
| 同探针 1280×720-Wide (`w5rev29mech_p1280`) | exit1；**12 pass / 4 fail**，逐值同；visible=1066×600 offset=(133,0) | `work\runs\w5rev29mech_p1280\run.log` |

日志 SHA256 前16：r49_800 `9BDBE918C5092A8C`；r49_1280 `41D3AEF74B3239B7`；p800 `CAFDDD4CE717E349`；p1280 `A7CC0937DE458A8A`。

## 3. R92 主修复验（全部成立，REVIEW28-MECH-01 关闭）

- R49 两窗（`:2243`）逐值同：`R49 R92 HIT ... hitTick=136 preHitUpdates=136 updatesAtHit=136 crossFadeAgeAtHit=1 hitAlphaOk=True preVis=4 hitVis=4 hitAlphaMin=0.5085304 crossFades=1 goneTick=186 removedAfterHit=50 updatesAtGone=186`。R88 行（`:2240` 附近）`trailMaxUpdates=185 trailGoneTick=186 trailUpdatesGone=186 trailFinished=True trailFollowCount=135` 同两窗。
- 独立纯态（`snowpea_trail` / `puff_shroom_trail` 各用 shipped 定义、seed 0x29A001/0x29A002、Step14 后 TriggerCrossFade）：`armed=True preU=14 armU=14 preLive=2 armLive=2 preVis=2 armVis=2 armAge=1`；arm tick 每粒子 `alpha == preAlpha + (1−preAlpha)/49` 通过（例 snowpea pre .87251/.88156 → arm .87511/.88398）；`n=48` alpha 收敛到 1/49=.020408；`n=49` `liveAt49=2 visAt49=0 ageAt49=50`；`finishedAt=50`、`lastVisAfterArm=48`。两定义同。
- 独立真窗 5-1 SNOW_PEA（新 seed 20261213、真卡真盆(0,1)、Z_01 x300 row1）：shot step=121、id=1、proj=(104.93,265.70)、trail Updates=1；**命中 step=57**（shot 后）：`preU=58→atU=58、ageAtHit=1、preVis=4→atVis=4、hitAlphaOk=True`；`removedAfter=50、lastVisAfterHit=48、liveAt49=4、visAt49=0、ageAt49=50`。两窗逐值同。
- 独立真窗夜 2-7 PUFF_SHROOM(2,1)：shot step=103、命中 step=30（shot 后）：`preU=31→atU=31、ageAtHit=1、preVis=4→atVis=4、hitAlphaOk=True`；`removedAfter=50、lastVisAfterHit=48、liveAt49=4、visAt49=0、ageAt49=50`。两窗逐值同（这条本轮首次在独立双窗探针中一并记录 Puff 的 R92 命中 tick）。
- 结论：`REVIEW28-MECH-01` 所指的 arm age、fraction 1/49、target alpha timeValue 拆分、hit+50 删除/Finished 全部在 production 与断言中落地且实测成立。**下节 FAIL 不是 R92 target 相位算错，而是 R92 未改的 source 侧演化缺口。**

## 4. 新 FAIL：`REVIEW29-MECH-01`（低–中；G3；FadeOut 期间源粒子被冻结，源亲 alpha/scale/pos 不再随 tick 演化）

### 4.1 源：FadeOut 只禁止「直接绘制 source」，没有冻结 source 的 UpdateParticle 变老

1. `PvzpParticle.cpp:788-842 PvzpParticleEmitter::Update()` 每 tick 对每个粒子调用 `UpdateParticle(aParticle)`（822-829）；CrossFadeEmitter 只设 `mEmitterCrossFadeCountDown/CrossFadeEmitterID` 并对每个源粒子 `CrossFadeParticle`（1175-1198），没有改源粒子的 `mParticleAge`。
2. `PvzpParticle.cpp:635-672 PvzpParticleEmitter::UpdateParticle`：
   - 637-645：**只有 `theParticle->mParticleAge >= theParticle->mParticleDuration` 时**才进入 hold：`else if (theParticle->mCrossFadeDuration > 0) theParticle->mParticleAge = theParticle->mParticleDuration - 1;  // hold the particle on its last frame`。未到 duration 时没有 hold；源粒子继续走正常 age 流程。
   - 650 `mParticleTimeValue = mParticleAge / (mParticleDuration−1)`；651-658 用该 timeValue 跑 fields、`position += velocity`、spin；660-668 animationRate；**670 `mParticleAge++`；671 `mParticleLastTimeValue = mParticleTimeValue`**。
   - 所以 hit+n（n≥1）源粒子的 timeValue 继续随 n 增加（到 `age==duration−1` → tv=1 → alpha=0 后被 hold）；源 emitter 的 `mParticleDuration` 对两条 trail 均为 20。
3. `PvzpParticle.cpp:853-946 GetRenderParams()` 在画 target 时（916-945）递归取 source 的 `aCrossFadeParams` 并混入：`:922 aFraction = target.mParticleAge / (source.mCrossFadeDuration−1)`；`:923-928` 对 Red/Green/Blue/**Alpha** 与 particleScale 做 `CrossFadeLerp`；`:929-934` stretch/spin/**PosX/PosY**。`CrossFadeLerp`（844-851）：`if (!theToIsSet) return theFrom;` —— FadeOut 的 `particleFields:[]`、`particleScale` 无 nodes（IsSet=false），所以 target 最终渲染的 **scale / spin / position 直接等于 source 每 tick 演化后的值**，alpha 为 `sourceAlpha + (targetAlpha−sourceAlpha)*fraction`。
4. `PvzpParticle.cpp:1028-1056 DrawParticle`：`1030-1031` 当 `mCrossFadeDuration>0` 跳过 source 自己的直接绘制；target 用 `RenderParticle(g, aParticle(source), aColor, &aParams, ...)`（1048-1053）取 source 的 image/frame。即 source 不直接画，但它的 alpha/scale/pos **作为 target 的 blend 输入**仍然重要。
5. 数据：`particles.json` 两 trail 的源 emitter `particleDuration=20`、`particleAlpha` 节点 `t0→1, t0.8→0.4..0.8, t1→0`、`particleScale` `t0→.3, t0.1→.4..1, t0.7→.4..1, t1→0`、`particleFields` 含 fieldType2（y=5 加速度）与 fieldType6（x:0→20）；FadeOut `crossFadeDuration=50`、`particleAlpha` 线性 1→0、无 fields。故 source timeValue 的演化会同时改变 alpha、scale 与 fieldType6 引起的 x 位移。

### 4.2 项目断点

- `src\Actors\ParticleEffects.cs:617-640` fade 分支（`if (p.CrossFadeTotal > 0)`）：
  - `625-627`：`CrossFadeAge>=CrossFadeTotal` 时删粒子，否则 `p.CrossFadeAge++`（此处 R92 的 target age 相位正确）；
  - `628`：`p.TimeValue = p.Duration > 1 ? p.Age / (float)(p.Duration - 1) : 0f;` —— **该分支没有 `p.Age++`**；`p.Age` 从 arm 起一直不变（正常分支在 `668 p.Age++`）。
  - `630-631` fields、`632-633` position、`634-638` spin 全部用冻结的 `p.TimeValue`；`638 p.LastTimeValue = p.TimeValue`。
  - 因此 arm tick 的 `p.TimeValue` 是上一 tick 常规更新的值（= (Age−1)/(Duration−1)）；hit+1 的 fade Step 把 TimeValue 设为 Age/(Duration−1)（恰好＝源 hit+1 的 timeValue，所以 hit+1 还一致）；**hit+2 起项目 timeValue 恒定，而源继续 age 10→11→…→19**。同时 fieldType6 的 `Evaluate(p.TimeValue)−EvaluateFromLast(p.LastTimeValue)` 在 hit+1 之后差为 0，位置漂移也停；`ReadParticleTrack(..., Slot.Scale)` 等均读冻结 timeValue。
- `src\Actors\ParticleEffects.cs:901-915 FillRenderItems`：`903-904` 用 `ReadParticleTrack(e,p,Alpha)` 取 source 当前 alpha（该 alpha 被冻结）；`905-914` 的 target 侧 `fraction=CrossFadeAge/49`、`targetTimeValue=(CrossFadeAge−1)/49` 是 R92 正确实现（不改）。`925` scale 直接取冻结的 source scale。
- **为什么现断言没抓到**：`tests\...\World5M1R87Tests.cs:399-413` 在 n=1..47 只 `Assert.Equal(preAlphas.Count, alphas.Count)` 并 `previousAlphas = alphas;`（该变量之后不再比较），到 n=48（fraction=1）才比较 alpha 与 target 自身值 .0204 —— n=48 恰好 sourceAlpha 已为 0 且 fraction=1，二者收敛；`src\Dev\R49W5M1Probe.cs:2338-2351` 的 `hitAlphaOk` 只比 hit tick 的 arm fraction。故官方 143/0 与 Core 1952/0 对 46 个中间 tick 是盲区，不能作为「全链」通过。
- 误读根源：`ParticleEffects.cs:621-624` 注释写「the source particle is held on its current frame … No natural lifetime expiry while fading」；源只在 age≥duration 才 hold，不是整段冻结。

### 4.3 独立源模型与实测（800×600 与 1280×720-Wide 逐值相同）

**真实 5-1 SNOW_PEA**（hit tick 快照：4 粒子 `Age=[9,19,14,4]`、`TimeValue=[.4211,.9474,.6842,.1579]`；插值序列保持原 per-particle）：

| hit+n | 项目实际渲染 alpha（4 粒子） | 源模型 alpha（4 粒子） | per-tick max pos/scale Δ |
| ---: | --- | --- | --- |
| 1 | .8746/.0400/.5755/.9323 | .8746/.0400/.5755/.9323 | 0 / 0 |
| 2 | .8755/.0587/.5829/.9320 | .8620/.0587/.5533/.9156 | 1.61px / .077 |
| 4 | .8750/.0937/.5951/.9290 | .8361/.0937/.3397/.8821 | 4.49px / .231 |
| 8 | .8640/.1537/.6095/.9131 | .6567/.1537/.1537/.8134 | 8.92px / .412 |
| 16 | .8019/.2337/.5983/.8412 | .2337/.2337/.2337/.2337 | 12.47px / .870 |
| 24 | .6865/.2603/.5338/.7159 | .2603×4 | 12.47px / .870 |
| 36 | .4134/.2003/.3371/.4281 | .2003×4 | 12.47px / .870 |
| 48 | .0204×4 | .0204×4 | 12.47px / .870（已收敛的 alpha 掩盖了位置/scale差） |

- 全程：`comparisons=192`（4 粒子×48 tick），`sourceMismatchTicks=46/48、firstN=2、maxAlphaDiff=0.657002807、scaleMismatchTicks=47、maxScaleDiff=0.869597316、posMismatchTicks=47、maxPosDiff=12.4653625`（`work\runs\w5rev29mech_p800\run.log` / `p1280` 同值）。
- 真实 **夜 2-7 PUFF_SHROOM**（`hitSnapAges=[12,7,17,2]`）：`sourceMismatchTicks=46/48、firstN=2、maxAlphaDiff=0.630408168、maxScaleDiff=0.875121117、maxPosDiff=16.0110779`；两窗逐值同。
- **纯态**（shipped 定义，14 Step 后 arm，2 粒子 ages=[10,5]）：`snowpea_trail` 96 次 alpha 比较中 46/49 tick 不符、firstN=2、maxAlphaDiff=.665655851、maxScaleDiff=.904018641、maxPosDiff=10.8587036；`puff_shroom_trail` 46/49、firstN=2、maxAlphaDiff=.63498193、maxScaleDiff=.988028169、maxPosDiff=10.8587036。
- 为何 firstN=2 而非 1（明确）：项目 fade 分支 hit+1 会把 `p.TimeValue` 从 arm 时的 `(Age−1)/(Dur−1)` 设为 `Age/(Dur−1)`，与源 hit+1 首次 `UpdateParticle` 的 timeValue 相同；自 hit+2 源再 +1tick 起分叉。hit+48 fraction=1 → alpha 收敛为 target 的 1/49（所以 R92 的末帧断言通过），但位置/scale 仍与源不同（source 已 tv=1 → scale 0）。

### 4.4 判定 / 严重度 / 修法方向（只读建议）

- **判定：FAIL（G3 逐帧粒子；低–中）**。每次 SNOW_PEA/PUFF（或其它走同一 `FadeOut` 的 detach）命中后 48 个可见 tick 中的 46 个，渲染 alpha 与源模型的绝对差可达 0.657；scale 差可达 0.87、位置差可达 12.5px（真实5-1 SNOW_PEA）/16.0px（Puff）。画面表现是拖尾在命中后长期过亮、过大、停在不该停的位置。无 gameplay/RNG/碰撞/伤害/音频影响。R92 只对 target 的两条时间线，未模型化 source 的年龄演化；这是本轮「FadeOut 全链」复验的新 FAIL，不是 R92 新引入的回归（根因早于 R92，r88 后 5-1 可达）。
- **修法方向（不改 production）**：在 `ParticleEffects.cs:617-640` fade 分支按源对齐 source 粒子的年龄演化：每 tick 先判 `p.Age >= p.Duration` → `p.Age = p.Duration - 1` 并 hold；否则正常 `timeValue = p.Age/(p.Duration−1)` → fields/position/spin/animation → `p.Age++`、`LastTimeValue=TimeValue`。`CrossFadeAge` 继续只作 target age（R92 相位），命中+50 的删除仍由 `CrossFadeTotal` 决定（不要把 source 的 age 到 duration 当自然删除）。随后把 Core R92 测试与 R49 的 fade oracle 扩成逐 tick 的 source alpha/scale/pos 对照（当前仅 count 与 n=48 两个点，必然漏掉本 FAIL）；同时修掉 621-624 的误导注释。

## 5. 其他观察 / 边界（不另计新 FAIL）

- 本轮已执行范围未发现 R92 的其它新回归：R49 143 项全过（含 R88 trail/puff、R89 Torchwood 转杀、R86/87/88 旧值），Core 1952/0、golden 30/0。R92 的 `CrossFadeAge=1` 与 `targetTimeValue=(CrossFadeAge−1)/49` 在纯态、真实 5-1 与夜 2-7 均与源 target 时间表一致（§3）。
- R92 diff 无音频；未做听感/波形；不把 `--mute` 探针计作音频听感 PASS。
- 未重跑 1-1..4-10 旧全量/旧探针矩阵、旧 W4 回归、HD/中文/全屏/1920、5-2..5-10、Boss；未录屏。未做者不写 PASS。
- scratch 源码与主仓 HEAD 的 `src` 逐文件同（仅另加仓外 `W5Review29MechProbe.cs/.tscn`）；未改主仓 production/test、未 commit。

## 6. 复现命令与证据索引

```powershell
# fresh 基线（隔离 appdata；全部通过）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review29-mech-r141\run-baseline.ps1

# 官方 R49 双窗（800 含 build；1280 -NoBuild）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev29mech_r49_800  -Locale en -Resolution 800x600  -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev29mech_r49_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800 -NoBuild

# 仓外独立 FadeOut 全链探针（800 含 build；1280 -NoBuild）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review29-mech-r141\run-scratch.ps1 -Tag w5rev29mech_p800  -Locale en -Resolution 800x600  -TimeoutSec 900
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review29-mech-r141\run-scratch.ps1 -Tag w5rev29mech_p1280 -Locale en -Resolution 1280x720 -Wide -TimeoutSec 900 -NoBuild
```

| 证据 | 位置 / 结果 |
| --- | --- |
| Fresh 基线 | `work\w5-review29-mech-r141\{build,core,coordinate-gate,levelid-gate,capability-check,validate-data,selftest-1-1,save-golden}.log`；build exit0；Core 1952/0；golden 30/0；selftest 239/0；validate levels=50 crossIssues=0 |
| 官方 R49 800 / 1280 | `D:\all\项目\DSH工作区\runs\w5rev29mech_r49_800\run.log` / `..._1280\run.log`：`:257` DIGEST `9C054AD5209480E2`；`:535` VALUES 91/0；`:536` battleHash/digest；`:2243` R49 R92 HIT；`:2411` SUMMARY 143/0；两窗逐值同 |
| 独立探针 800 / 1280 | `work\runs\w5rev29mech_p800\run.log` / `...p1280\run.log`：`R29M OBS pure-snowpea_trail-model` / `pure-puff_shroom_trail-model` / `real-model` / `puff-model` / 样本 `real-sample k1..k48`；`R29M FAIL P4`×2、`R3`、`N3`；`R29M SUMMARY ... pass=12 fail=4` |
| 独立探针源码（仓外） | `work\w5-review29-mech-r141\scratchproj\src\Dev\W5Review29MechProbe.cs`（+ `.tscn`）；runner `work\w5-review29-mech-r141\run-scratch.ps1` |
| 原版关键行 | `PvzpLib\PvzpParticle.cpp:635-672`（637-645 hold-only-at-duration、650 timeValue、670 age++）、`:788-842`（每 tick 更新每粒子）、`:844-946`（922 fraction、923-934 lerp source→target）、`:1028-1056`（source 不直画、target 用 source frame）、`:1175-1198`；`Lawn\Projectile.cpp:1154-1167`（Die 无 Foley） |
| 项目关键行 | `src\Actors\ParticleEffects.cs:617-640`（628 冻结 TimeValue、无 Age++）、`:668`（正常 age++）、`:901-915`（source alpha/scale 读取与 alpha blend）、`:962-1003`（TriggerCrossFade：CrossFadeAge=1）、`src\Level\LevelRuntime.Particles.cs:232-244`（same-tick skip）、`tests\PVZGodotZP.Core.Tests\World5M1R87Tests.cs:399-413`（n=1..47只查数量）、`src\Dev\R49W5M1Probe.cs:2338-2351`（仅 hit tick） |

**最终判定（第二十九轮机制 / 音频席）：FAIL — R92 的 target 相位修复（arm age1、fraction 1/49、target alpha timeValue 拆分、hit+49 不可见、hit+50 Finished）经源码、官方 R49 双窗 143/0、仓外独立双窗探针逐值复验成立；fresh 门禁全绿；无音频回归。但新增 `REVIEW29-MECH-01`：FadeOut 期间源粒子仍按源 `UpdateParticle` 继续 aging（只有到 duration 才 hold），其演化后的 alpha/scale/position 经 `GetRenderParams` 混入 target；项目 fade 分支不递增 `p.Age`、`p.TimeValue` 自 hit+2 起冻结 → 真实 5-1 SNOW_PEA 46/48 tick、夜 2-7 PUFF 46/48 tick、两份 shipped trail 纯态各 46/49 tick 与源模型不符（max |Δalpha| 0.657/0.630/0.666/0.635；pos 最多 12.47/16.01/10.86px；scale 最多 0.870/0.875/0.904/0.988），双窗逐值同。需作者按源补齐 source 粒子在 FadeOut 期间的年龄演化并扩充逐 tick oracle，再 fresh 三席复验。**
