# W5-M1 第二十八轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-review28-mech`（第二十八轮机制/音频只读席；未参与 R49–R90 制作，也未参与前 27 轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review28`。
> 项目：`D:\all\项目\PVZGodotZP`。审定 HEAD=`e5b615c48bdda0c59322ad7785edaecac57ba9d7`（R90，fix(w5-m1): round-90 — detached trail skips its hit tick Step; fade ends hit+51）。开工 `git status --short` 为空；本席未改 production/test、未 commit，仓库内只新增本文件。
> scratch、日志、隔离 profile 全部在仓库外：`D:\all\项目\DSH工作区\work\w5-review28-mech-r141\` 与 `work\runs\w5rev28mech_*`。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。执行边界：机制/音频静态源码对照 + 真窗官方 R49 双窗 + fresh 基线门禁 + 仓外独立 scratch 探针双窗 + 仅 scratch 的 pre-R90 A/B 对照。未做听感/波形、HD/中文/全屏/1920、旧探针全矩阵。

## 0. 结论（先给 lead）

**FAIL（第二十八轮机制/音频席）— 新增 1 个低严重度 FAIL `REVIEW28-MECH-01`（G3 逐帧 FadeOut 时序）：R90 的「命中 tick 不 Step」只对上了「source emitter 不在命中 tick 被更新」，漏掉了源在同一个命中 tick 的 `PvzpParticleSystem::CrossFade("FadeOut")` 内就已经做了的 FadeOut 构造更新 —— `PvzpEmitterInitialize` 末尾 `Update()`，且对每个 source 粒子 `CrossFadeParticle → SpawnParticle → UpdateParticle` 创建 FadeOut target（`mParticleAge` 0→1）。所以源在命中 tick 已经有 target age=1、同一 tick 就以 blend fraction=1/(50−1)=1/49 绘出第一帧；hit+n 的 fraction=(n+1)/49；hit+50 的更新中 `age>=duration` 删除 target。R90 之后项目 arm tick 的 `CrossFadeAge=0` → fraction 0，hit+n 才 n/49；hit+51 才 Finished。fade 的 blend fraction/alpha 相位整体晚 1 tick，粒子删除晚 1 tick。R90 新加的 Core/R49 断言把这个错误前提固化成了 oracle（`updatesAtHit==preHitUpdates` / `crossFadeAgeAtHit==0` / `removedAfterHit==51`；Core `Step51 Finished`）。**

- **R90 所宣称的行为本身，本席 fresh 复验为真（按项目自己的口径）**：官方 R49 双窗各 **143 pass / 0 fail**（VALUES 91/0，digest 均 `9C054AD5209480E2` len1068）；真实 5-1 SNOW_PEA 命中 tick `preU=58 → atU=58、ageAtHit=0、removedAfter=51`；真实夜 2-7 PUFF_SHROOM 命中 tick `preU=31 → atU=31、ageAtHit=0、removedAfter=51`（**Puff 真窗命中 tick 为本席首次实测**）；纯态两份 shipped 定义同。attached Step→Translate、R89 的 flags41/KillImmediately/z61 无回归（R49 143 全量）。
- **本次全量 fresh 门禁全绿**：build 0 warnings/0 errors；Core **1952 pass / 0 fail**；CoordinateGate PASS 202、LevelIdGate PASS 183；capability current；validate-data levels=50 crossIssues=0；1-1 selftest **239 pass / 0 fail**；save golden **30 pass / 0 fail**；R49 800 / 1280-Wide 各 **143 pass / 0 fail**，两窗 digest 相同。
- **音频**：R90 只改粒子状态机（`LevelRuntime.Particles.cs` + Dev probe + tests + docs），未改任何音频调用；源 `Projectile::Die()`（1154-1167）对 SNOW_PEA/PUFF 只 `AttachmentCrossFade`+`AttachmentDetach`，没有 Foley，R49 143 项全过。未发现 R90 的音频回归；未做听感/波形（不写 PASS）。
- **A/B 对照（仅 scratch 副本暂时去掉 R90 的 skip，未动主仓）**：真实 SNOW_PEA 命中 tick 变回 `atU=59 (pre 58)、ageAtHit=1、removedAfter=50、lastVisAfterHit=47`；PUFF 同（`32 vs 31、age1、removed50、lastVis47`）。即 R90 确实把 arm tick 的 age 从 1 改成 0、把粒子删除从 hit+50 改到 hit+51；本 FAIL 的 fraction 相位是 R90 改变的。**但单纯回滚 R90 也不是源等价**（预 R90 的 target 自 alpha timeValue 早一步、可见末帧 hit+47 而源 hit+48）——见 §4.5 修法方向。

## 1. 已读范围 / 方法

已读：`docs/FIDELITY_GATES.md` 全文；`docs/USER_BUG_LEDGER_W1_W3.md` §0–§1、§2 C 音频、§2 F-4 粒子、§6 V0–V9；`docs/WORLD5_SCOPE.md` §0–§3；`docs/W5_M1_R49..R90.md` 标题/主修（R88/R89/R90 全文）；前 27 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..27}_{MECH,VISUAL,DATA}_R141.md` 的最终判定（REVIEW25–27 全文/关键段）；`git show e5b615c` 全部。

原版：`PvzpLib/PvzpParticle.cpp:279-314,328-470,614-672,726-772,853-946,1028-1056,1175-1232`；`PvzpLib/Attachment.cpp:105-180,182-237,385-401,524-590,592-670,727-743,859-911`；`Lawn/Projectile.cpp:65-150,266-337,642-760,779-940,942-975,1154-1166,1223-1231`；`PvzpLib/EffectSystem.cpp:82-114`；`Lawn/Board.cpp:5721-5820,6370-6530`。
项目：`src/Level/LevelRuntime.Particles.cs` 全文、`LevelRuntime.Update.cs:462-628`、`LevelRuntime.Advance.cs:27-206`、`LevelRuntime.Battle.cs:14-22`、`src/Actors/ParticleEffects.cs:278-671,881-995`、`src/Dev/R49W5M1Probe.cs:2280-2345`、`tests/PVZGodotZP.Core.Tests/World5M1R87Tests.cs:347-392`、`src/Presentation/Combat/ParticleStateLayer.cs:31-83`。

**新方法（相对前 27 轮）**：
1. 逐行追 `AttachmentCrossFade → Attachment::CrossFade → PvzpParticleSystem::CrossFade → PvzpEmitterInitialize(Update)/CrossFadeEmitter → CrossFadeParticle → SpawnParticle → UpdateParticle(mParticleAge++)` 的构造期更新，而不是只看 `AttachmentUpdateAndMove` 的同 tick 早退。
2. 仓外独立 scratch 探针：对真实 shipped `snowpea_trail` / `puff_shroom_trail` 纯态逐 Step 记录 `CrossFadeAge` 与 `FillRenderItems` alpha；真窗 5-1 SNOW_PEA、夜 2-7 PUFF_SHROOM（首次实测 Puff 真窗命中 tick；R49/前轮只测 SnowPea）；双窗 800×600 与 1280×720-Wide。
3. 在 scratch 副本做 pre-R90 A/B（仅去掉 3 行 skip），同探针同场景对比，确认相位差来自 R90。
4. 独立统计 `FillRenderItems` 的可见帧（alpha>0.001），区分「状态 Finished tick」与「实际可见末帧」。

## 2. Fresh 门禁（HEAD e5b615c，主仓 clean）

| 检查 | 本轮实测 | 日志（`work\w5-review28-mech-r141\` 下） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug` | exit0；0 warnings / 0 errors | `build.log` |
| Core tests | **1952 passed / 0 failed / 0 skipped** | `core.log` |
| CoordinateGate / LevelIdGate | **PASS 202 files / PASS 183 files** | `coordinate-gate.log` / `levelid-gate.log` |
| capability --check | exit0，capability report is current | `capability-check.log` |
| --validate-data | exit0，levels=50 plants=49 zombies=33 actors=82 crossIssues=0 | `validate-data.log` |
| 1-1 selftest | exit0，**239 pass / 0 failures** | `selftest-1-1.log` |
| save golden | **30 pass / 0 fail** | `save-golden.log` |
| 官方 R49 800×600 | exit0；**143 pass / 0 fail**；VALUES 91/0；digest 9C054AD5209480E2 len1068 | `runs\w5rev28mech_r49_800\run.log:535,536,2243,2411` |
| 官方 R49 1280×720-Wide | exit0；**143 pass / 0 fail**；同 digest | `runs\w5rev28mech_r49_1280\run.log:535,536,2243,2411` |
| 独立 scratch `W5Review28MechProbe` 800×600 | exit1；**12 pass / 6 fail**（6 条全是 §4 同一 source-order 断言） | `work\runs\w5rev28mech_p800c\run.log:14,16-32,187-192,298-302,315` |
| 同探针 1280×720-Wide | exit1；**12 pass / 6 fail**，逐值同；visible=1066×600 offset=(133,0) | `work\runs\w5rev28mech_p1280b\run.log` 同号 |
| A/B 对照 pre-R90（仅 scratch） | 10 pass / 8 fail：R90-behaviour 项按预期翻负，真实 hit `atU=59、age1、removed50、lastVis47` | `work\runs\w5rev28mech_p800prer90\run.log:187,189,298,299,315` |

开工与收工 `git status --short --branch` 均为 `## main` 无改动；HEAD 未变。

## 3. R90 主修复验（按项目口径全部成立）

- R49 两窗逐值同（`w5rev28mech_r49_800\run.log:2243` / `...1280...:2243`）：`R49 R90 HIT ... hitTick=136 preHitUpdates=136 updatesAtHit=136 crossFadeAgeAtHit=0 crossFades=1 goneTick=187 removedAfterHit=51 updatesAtGone=187`。R88 行（:2240）同前：`trailGoneTick=187 trailUpdatesGone=187 trailFinished=True trailMaxUpdates=186 trailFollowCount=135`；shot 同 step=121、trailCenterShot=(112.93,278.7)。
- 独立纯态（两份 shipped 定义，14 Step 后 arm）：arm 时 `Updates 14→14、maxCrossAge 0、live=2、vis=2`；Step 1..48 可见（n=1 age1 minAlpha .770 snow / .839 puff；n=48 age48 vis2 .036 / .037），n=49 起 vis=0（alpha 0），Step50 crossAge=50、Step51 **Finished=true**、live0。即 R90/ Core 的「Step51 Finished」在项目状态上确为真。
- 独立真窗 5-1 SNOW_PEA（真实卡、真盆、Z_01@300 row1）：shot step=121、proj=(104.93,265.70)、trail Updates=1；**命中 step=57**（shot 后迭代计数）：`preU=58 → atU=58、ageAtHit=0、preVis=4→atVis=4、atAmin=0.19538 / atAmax=0.94768、fadesDelta=1、hitCount=1`；**removedAfter=51、lastVisAfterHit=48**（两窗逐值同）。
- 独立真窗夜 2-7 PUFF_SHROOM(2,1)：shot step=103（proj 239.33,222）、相对命中 step=30：`preU=31 → atU=31、ageAtHit=0、preVis=4→atVis=4`；**removedAfter=51、lastVisAfterHit=48**；hitCount=1（真命中，不是 age75 到期）。
- A/B pre-R90（scratch 仅去掉 skip 3 行后重建运行）：真实 5-1 `atU=59、ageAtHit=1、removedAfter=50、lastVisAfterHit=47`；夜 2-7 PUFF `atU=32、ageAtHit=1、removedAfter=50、lastVisAfterHit=47`。故 R90 改动确实把 arm age 1→0、删除 50→51。
- 音频：R90 diff 只 `LevelRuntime.Particles.cs` / `R49W5M1Probe.cs` / `World5M1R87Tests.cs` / docs；`grep` 无新增 Audio 调用。源 Die(1154-1167) 无 Foley。R49 143 项 + Cue 断言保持通过。

## 4. 新 FAIL：`REVIEW28-MECH-01`（低；G3；R90 引入）

### 4.1 源：CrossFade 在命中 tick 就创建并 Update 了 FadeOut target

1. `Projectile::Update`（PvZ `Lawn\Projectile.cpp:942-975`）：`UpdateMotion()`(:973) → 内的 `CheckForCollision` 可 `DoImpact → Die()`（:939）→ `UpdateMotion` 返回后 :974 才 `AttachmentUpdateAndMove`。
2. `Projectile::Die`（:1154-1166）对 PUFF/SNOWPEA：:1160 `AttachmentCrossFade(mAttachmentID,"FadeOut")` → :1161 `AttachmentDetach`。`AttachmentDetach`（`Attachment.cpp:899-911`）先把 id 置 NULL 再 `Detach()`（:524-590，mIsAttachment=false）。因此 :974 `AttachmentUpdateAndMove`（:727-738）立即 return —— **source emitter 命中 tick 确实不再 Update（R27 的这一半对）**。
3. **但 :1160 的 `AttachmentCrossFade` 本身不只 arm**：`Attachment::CrossFade`（:385-401）→ `PvzpParticleSystem::CrossFade`（`PvzpParticle.cpp:1200-1232`）→ 对每个 source emitter：:1225 分配 → **:1226 `aCrossFadeEmitter->PvzpEmitterInitialize(..., aEmitterDef)`** → `PvzpEmitterInitialize`（:279-314）**末尾 :313 `Update()`**（fade emitter 立刻 mSystemAge −1→0）→ 回到 :1229 `aEmitter->CrossFadeEmitter(aCrossFadeEmitter)` → `CrossFadeEmitter`（:1175-1198）：:1190 countdown=50（`FadeOut crossFadeDuration`），:1193-1194 若未设 systemDuration 则设 50，:1196-1197 对每个现存粒子 **`CrossFadeParticle(source, fadeEmitter)`** → :757 `theToEmitter->SpawnParticle(0,1)` → `SpawnParticle`（:328-470）：:353 age=0、**末尾 :468 `UpdateParticle(aParticle)`** → :670 `theParticle->mParticleAge++` → **target 在命中 tick 已 mParticleAge=1**；:768-770 才把 target 的 mParticleDuration 覆写为 source.mCrossFadeDuration=50。
4. 同 tick 渲染时 source 粒子因 mCrossFadeDuration=50 不被画（`DrawParticle` :1030-1031 跳过），画的是 target；`GetRenderParams(target)`（:853-946）经 :916-945 取 source 参数混合，**:922 fraction = target.mParticleAge/(source.mCrossFadeDuration−1) = 1/49**；:926 alpha = lerp(sourceAlpha, targetAlpha, fraction)。所以**命中 tick 就已经画出了 fade 的第一帧**，不是「0 更新」。
5. 之后：hit+n 的 target `mParticleAge = n+1`，fraction=(n+1)/49；target 自己的 `mParticleTimeValue` 在每次 UpdateParticle 开头按「age/(duration−1)」先行设置 → hit+n 的 own alpha = fadeAlpha(n/49)=1−n/49（n=0 为 timeValue0→alpha1）。hit+n UpdateParticle 在 n+50 时 age>=50 → target 被删（并 `DeleteParticle` 连带 source，:774-785）。源 emitter countdown 在 hit+50 的 Update 由 1→0 → aDie（:806-811）；fade emitter 也同 tick aDie。**PvzpParticleSystem::mDead 到 hit+51 的 Update 才置位**（fade emitter 已死→source emitter 在该 tick aDie 并 mDead→:730-739 aEmitterAlive=false）。

### 4.2 源时间表（FadeOut 可见 target）与项目 post-R90 对比（hit 记 n=0）

| hit+n | 源 target mParticleAge | 源 fraction (age/49) | 源 target 自 alpha (timeValue=n/49) | 项目 CrossFadeAge | 项目 fraction | 项目 targetAlpha |
| --- | --- | --- | --- | --- | --- | --- |
| 0（命中 tick） | **1** | **1/49 = .02041** | 1 | **0** | **0** | 1 |
| 1 | 2 | 2/49 | 48/49 | 1 | 1/49 | 48/49 |
| … | n+1 | (n+1)/49 | 1−n/49 | n | n/49 | 1−n/49 |
| 48 | 49 | 49/49 = 1 | 1/49 | 48 | 48/49 | 1/49 |
| 49 | 50 | 50/49 | 0 | 49 | 1 | 0 |
| 50 | 更新中 age>=50 → **删 target**；发射器 aDie | — | — | 50 | 1（clamp） | 0（粒子仍 live 但 FillRenderItems 跳过） |
| 51 | 源 system 此时 mDead | — | — | **50→删 → Finished** | — | — |

结论：项目 post-R90 的 `CrossFadeAge` 刚好等于源 target 的 `timeValue 分子`（n），所以 **target 自 alpha 的 timeValue 对上了、首末可见帧也一致（hit..hit+48，共49帧）**；但 **blend 的 fraction 分子应为 target.mParticleAge=n+1，项目用 n** —— fade 全程 blend fraction 相位晚 1 tick（最多约 (1−B)/49 的 alpha/混合量差，≤0.0204）。同时 **项目粒子删除/Finished 在 hit+51，源 target 在 hit+50 的更新里已删**（源 `PvzpParticleSystem::mDead` 在 hit+51，故「系统释放 tick」不算矛盾；差的是粒子/发射器存活与 fraction）。

### 4.3 项目断点

- `src\Level\LevelRuntime.Particles.cs:97-112` `DetachProjectileTrail`：:107 `trail.DetachedAtBattleTick = BattleTick`；`:204-210` owner-null arm 同；`:229-241` `if (trail.DetachedAtBattleTick == BattleTick) continue;` 后 :241 `State.Step()`（R90 的 skip）。
- `src\Actors\ParticleEffects.cs:954-995` `TriggerCrossFade`：只设 `CrossFadeTotal=duration(50)、CrossFadeAge=0`，**没有把源的「CrossFade 构造即 target age=1 / fade emitter 已 init Update」计入**。
- `ParticleEffects.cs:617-640` fade 分支：:625 `if (p.CrossFadeAge >= p.CrossFadeTotal) return false;` :627 `p.CrossFadeAge++`；`:905-912` `fraction = Clamp(CrossFadeAge/(CrossFadeTotal−1))` 同时用作 render blend 与 targetAlpha=`fadeEmitter.ParticleAlpha.Evaluate(fraction)` 的采样参数。一个 `CrossFadeAge` 同时驱动源的两个量（target.mParticleAge 分子 与 target timeValue），后 R90 只对齐了后者。
- 固化该前提的断言：`tests\PVZGodotZP.Core.Tests\World5M1R87Tests.cs:366-390`（:379 age==0、:388 Step51 Finished、:389 updates pre+51）；`src\Dev\R49W5M1Probe.cs:2332` `r88HitOk = ... updatesAtHit==preHitUpdates && ageAtHit==0 && removedAfterHit==51`。

### 4.4 本轮实测（800×600 与 1280×720-Wide 逐值同）

- 纯态 snowpea_trail / puff_shroom_trail（14 Step 后 TriggerCrossFade）：`armAge=0`（应 1）、`armAmin/Amax` 分别为 .78896/.84937 与 .85224/.89819（fraction0 未混合）；Step 序列 n1 `age1 vis2 .770` … n48 `age48 vis2 .036`，n49 起 vis0，**Step51 Finished**（`p800c run.log:16-32`）。
- 真实 5-1 SNOW_PEA 命中 tick（`:187,189,190-192`）：`preU=58 atU=58 ageAtHit=0 preVis=4 atVis=4 atAmin=0.19538 atAmax=0.94768 fadesDelta=1 hitCount=1`、removedAfter=51、lastVisAfterHit=48。源同刻 fraction 应 1/49，项目 0。
- 真实 2-7 PUFF：`:298-302` `preU=31 atU=31 ageAtHit=0 preVis=4 atVis=4`、removedAfter=51、lastVisAfterHit=48。
- 官方 R49 双窗 :2243 也是 `ageAtHit=0 / removedAfterHit=51`（即 R49 通过的是 R90 的模型，不是源时间表）。
- pre-R90 A/B（scratch；`p800prer90 run.log:187,189,298,299`）：真实 5-1 `atU=59 ageAtHit=1 removedAfter=50 lastVisAfterHit=47`、夜 2-7 PUFF `atU=32 ageAtHit=1 removedAfter=50 lastVisAfterHit=47`。

### 4.5 判定 / 严重度 / 修法方向

- **严重度低**：无 gameplay / RNG / 碰撞 / 伤害 / 音频变化；影响是每次 SNOW_PEA/PUFF trail 命中（及 owner-null detach）后 50 tick 的 **blend fraction 相位晚 1 tick**（n/49 vs (n+1)/49；alpha 混合量差约 ≤0.0204），以及 **粒子/发射器存活与 Finished 晚 1 tick**（hit+51 vs 源 target 删除 hit+50）。G3 要求粒子逐帧 x/y/alpha/scale、停止/残留与源一致，故记 FAIL。**注意：项目 post-R90 的首末可见帧（hit..hit+48）与源一致；pre-R90 的末帧 hit+47 反而早 1——这不是简单的「R90 全错」。**
- **根因模型**：源有 target 的 `mParticleAge`（fraction 分子，命中 tick=1）与「UpdateParticle 开头先设的 mParticleTimeValue」（own alpha，命中 tick=0）；项目的单一 `CrossFadeAge` 不可能同时对两者。pre-R90 对上 fraction（1/49…1）但 target alpha 早 1 步、可见末帧早 1；post-R90 对上 target alpha timeValue 与可见末帧，但 fraction 晚 1、粒子删除晚 1。**所以不应简单回滚 R90**。
- **修法方向（只读建议）**：按源把 FadeOut target 的初始化显式建模进 `TriggerCrossFade`（arm tick 即 target.mParticleAge=1、timeValue=0 → fraction=age/49，own alpha 用 (age−1)/49），或至少把「fraction 用的 age」与「fade alpha 的 timeValue」拆成两个量；同时把 R90 的 Core/R49 断言改成源时间表（arm tick age 1 / fraction 1/49，hit+50 粒子删除；hit+51 只是源 system mDead 的 tick，不要把 Finished 对齐它）。若 lead 认为「以 target 自 alpha 为锚、fraction 晚 1 tick 可接受」则本轮可降为残余观察；本席按 G3 逐帧口径记新 FAIL。

## 5. 其他观察 / 边界（不另计新 FAIL）

- R49 的 R90 检查与 Core 的 R90 测试是 test-only oracle 与生产同一个错误前提（§4.3）；改 production 时需同步改这两处。
- R90 diff 无音频调用；源 Die 无 Foley；本席未做听感/波形（不作为 PASS）。
- 本轮未重跑旧探针矩阵（R60/R61/R74/R80/R92/R105/R120/R139/R151 等）；未跑 HD/中文/全屏/1920、5-2..5-10、Boss、其他大关；未录屏。未做者不写 PASS。
- scratch 源码与主仓 HEAD 逐文件 SHA256 相同（仅多 4 个探针文件）；pre-R90 A/B 临时改的 scratch `LevelRuntime.Particles.cs` 已在同一脚本末尾从主仓复制恢复（SHA256 前16 均 `B3F013B8468AAF81`）。

## 6. 复现命令与证据索引

```powershell
# fresh 基线（隔离 appdata，本次全部通过）
pwsh -NoProfile -File work\w5-review28-mech-r141\run-baseline.ps1

# 官方 R49 双窗（800 含 runner build；1280 -NoBuild）
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5rev28mech_r49_800  -Locale en -Resolution 800x600  -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5rev28mech_r49_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800 -NoBuild

# 独立 scratch（当前 HEAD + 探针；800 含 build，1280 -NoBuild）
pwsh -NoProfile -File work\w5-review28-mech-r141\run-scratch.ps1 -Tag w5rev28mech_p800c  -Locale en -Resolution 800x600  -TimeoutSec 900
pwsh -NoProfile -File work\w5-review28-mech-r141\run-scratch.ps1 -Tag w5rev28mech_p1280b -Locale en -Resolution 1280x720 -Wide -TimeoutSec 900 -NoBuild
# A/B pre-R90：仅 scratch 注释掉 LevelRuntime.Particles.cs 的 3 行 skip 后重建跑 w5rev28mech_p800prer90（随后恢复）
```

| 证据 | 位置 / 结果 |
| --- | --- |
| Fresh 基线 | `work\w5-review28-mech-r141\{build,core,coordinate-gate,levelid-gate,capability-check,validate-data,selftest-1-1,save-golden,run-baseline}.{log,ps1}`；build 0/0；Core 1952/0；golden 30/0；selftest 239/0 |
| 官方 R49 800/1280 | `runs\w5rev28mech_r49_800\run.log` / `runs\w5rev28mech_r49_1280\run.log`：:535 VALUES 91/0、:536 digest `9C054AD5209480E2` len1068、:2240 R88、:2243 R90 HIT、:2411 SUMMARY 143/0 |
| 独立探针 800/1280 | `work\runs\w5rev28mech_p800c\run.log`（469行）/ `...p1280b\run.log`（469行）：:14 window、:16-32 纯态、:187-192 真 5-1、:298-302 真 2-7 PUFF、:315 SUMMARY 12/6；两窗逐值同 |
| A/B pre-R90（仅 scratch） | `work\runs\w5rev28mech_p800prer90\run.log`（:187,189,298,299,315）：atU=59/32 age1 removed50 lastVis47 |
| 探针源码（仓外） | `work\w5-review28-mech-r141\scratchproj\src\Dev\W5Review28MechProbe.cs` SHA256 前16 `33503F17A0C3557E`；`.tscn` `B35125DE2177BF32`；runner `work\w5-review28-mech-r141\run-scratch.ps1` |
| 日志 SHA256 前16 | p800c `924BE13C8DEF136E`；p1280b `A38A31075F8364C9`；p800prer90 `FCBACA70FF9302EC` |
| 原版关键行 | `PvzpLib\PvzpParticle.cpp:279-314(313 Update),328-470(468 UpdateParticle,670 age++),743-772(757 Spawn),853-946(922 fraction),1028-1056,1175-1232(1190 countdown,1226 init)`；`PvzpLib\Attachment.cpp:385-401,727-743,859-911`；`Lawn\Projectile.cpp:942-975,1154-1166` |
| 项目关键行 | `src\Level\LevelRuntime.Particles.cs:97-112,204-210,229-241`；`src\Actors\ParticleEffects.cs:617-640,905-912,954-995`；`src\Dev\R49W5M1Probe.cs:2332,2338-2340`；`tests\PVZGodotZP.Core.Tests\World5M1R87Tests.cs:366-390` |
| 本次提交 | `git show --stat e5b615c`：docs/W5_M1_R90.md、R49W5M1Probe.cs、LevelRuntime.Particles.cs(+16)、World5M1R87Tests.cs(+46)… 5 files 145+/0− |

**最终判定（第二十八轮机制 / 音频席）：FAIL — R90 的 hit-tick skip 行为在官方 R49 双窗 143/0、Core 1952/0、独立双窗探针（真实 SNOW_PEA + 夜 2-7 PUFF）上按项目口径均成立；fresh 门禁全绿；无音频回归。但发现 1 个低严重度新 FAIL `REVIEW28-MECH-01`：源在命中 tick 的 `AttachmentCrossFade("FadeOut")` 已经 `PvzpEmitterInitialize(Update)` 并 `CrossFadeParticle→SpawnParticle→UpdateParticle` 生成 age=1 的 FadeOut target，同 tick blend fraction 即 1/49、hit+50 删 target；R90 把 arm tick 的 CrossFadeAge 留在 0（fraction 0），hit+n 才 n/49、hit+51 才 Finished —— fade blend 相位与粒子删除各晚 1 tick，且 R90 的 Core/R49 断言固化了这一前提。需作者按源时间表修正（不是简单回滚：pre-R90 也只对 fraction 而对不上 target alpha/末帧）后再 fresh 三席重验。**