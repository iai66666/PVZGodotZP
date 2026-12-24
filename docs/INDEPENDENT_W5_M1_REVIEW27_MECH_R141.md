# W5-M1 第二十七轮独立验证 — 机制 / 音频（R141）

> 独立只读验证代理：fresh `w5-review27-mech`（未参与 R49–R89 制作，也未参与前二十六轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review27`（本席 `w5-review27-mech`）。项目 `D:\all\项目\PVZGodotZP`。
> **原审定 HEAD=`1d38975813183b259d42f1b88a151de6104e3aad`（R89，`fix(w5-m1): round-89`）；本报告全部 fresh 门禁/R49/旧探针数字都基于 1d38975。落报告时 lead 已提交 test-only 修复 `299d699dc53182f1e341a912df8eedcebcfebe22`（仅同步两个旧探针 muzzle z 期望）；本席在其上重建并复跑两旧探针均全绿（§5.3）。**
> 本席未改 production/test、未 commit；仓库内只新增本文件。scratch、日志、隔离 profile 全部在仓库外 `D:\all\项目\DSH工作区\work\w5-review27-mech-r141\` 与 `runs\w5rev27mech_*`。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。执行边界：机制/音频静态源码对照 + 真窗官方 R49 双窗 + 旧探针 fresh + 仓外独立 scratch 800×600 探针。未做听感/波形、未跑 HD/中文/全屏/1920、未跑全旧探针矩阵（仅跑与 muzzle z 直接相关的 R60/R61）；未做者不计 PASS。

## 1. 结论（先给 lead）

**对原审定 HEAD 1d38975：FAIL（机制/音频席）— 1 个新 FAIL `REVIEW27-MECH-01`（低；仅 G7 旧探针/oracle，不是 production 行为缺陷）：R89 把 Puff/Scaredy 枪口粒子 z 改为源正确的行相对 slot 61，却只更新了 Core 两个 guard，未同步两个既有真窗探针；fresh 实跑两旧探针均 exit1（Puff 48/49、Scaredy 33/34，唯一 FAIL 都是仍要旧值 `LevelLayerZ.TopParticle=591 && !ZAsRelative`，而实测已是 z=61/361 relative）。已由 lead 的 299d699（仅改两探针断言）修复；本席在 299d699 复跑 Puff 49/0、Scaredy 34/0（§5.3）。**

- **R89 的三项主修在本席独立证据下成立（production 机制面 PASS）**：
  - **Torchwood SNOW_PEA→PEA 立即杀旧 trail（无 FadeOut）**：原版 `Projectile::ConvertToPea` 先 `AttachmentDie(mAttachmentID)` 再改 type 并 `PlayFoley(FOLEY_THROW)`；`AttachmentDie`→`ParticleSystemDie`（`DeleteAll`+dead，不是 `AttachmentCrossFade`）。项目 R89 在 `ConvertTo` 前置 `KillProjectileTrail(projectile.Id)`（`KillImmediately`/移除/重建 view）与源同构。官方 R49 双窗 142/0，R89 TORCH 行逐值相同：`convStep=157 sameIdPea=True trailAliveAtConv=False trailFinishedAtConv=True liveAtConv=0 updatesAtConv=36 totalAtConv=7 frozen=True noReappear=True`。本席独立 scratch 真窗（两个 SNOW_PEA，只有 row1 经 TORCHWOOD）：row1 id2 在 step213 转 PEA 当刻其 trail 已 Finished/live0/frozen/不重现/不增 crossfade；row2 id1 的 trail 同时仍存活继续 follow；转换 tick `throw` cue 恰 +1、此后 30 tick 不再多播。
  - **flags41 `PARTICLE_PARTICLES_DONT_FOLLOW` bit5 与 `RANDOM_START_TIME` bit6**：原版 `ParticleFlags` 索引 5=32 DONT_FOLLOW、6=64 RANDOM_START_TIME；`SystemMove` 只移 emitter center，已有粒子仅当 *没有* DONT_FOLLOW 才平移；`SpawnParticle` 按 bit6 随机年龄；`Projectile::Update` 是先 `UpdateMotion` → `AttachmentUpdateAndMove`（Update→SetPosition→SystemMove），R89 的 `Step()`→`Translate()` 同序。R49 双窗 `age20=[16,11,6,1] sawAge1=True pairs=91 movedWithEmitter=0 notFollowed=91 centerAdvance=303.03033 particleAdvance=108.844986`；本席 scratch `P1..P6` 全 PASS（含 flags1 对照、lantern_shine flag2137 仍随机起始年龄）。
  - **Puff/Scaredy muzzle z 改 row-relative 61**：源 `Plant.cpp:4668-4677` 两者同为 `MakeRenderOrder(RENDER_LAYER_LAWN_MOWER,mRow,1)`；项目数据改 `fireParticleRowZSlot:61`，`ReleaseShot` 按 `RowBandZ.At(row,61)`。真窗实测 Puff row0 node z=61、Scaredy row3 node z=361，均为 relative（puffs 的其余 48/33 项全过）。这修复本身正确，问题只在旧探针期望未同步。
- **音频面**：R89 未改音频代码/数据；本席对转换 tick 的 `CueLog` 核实只在转换当刻新增 1 次 `throw`（源 `FOLEY_THROW`），其后 30 tick 不再增加；未发现 R89 引入的新音频调用/重复/缺失。未做实际听感/波形，不作为 PASS。
- **当前 HEAD 299d699**：唯一新 FAIL 已由 test-only 修复并本席复跑关闭；本席未在 299d699 重跑完整 baseline（只重建 + 两旧探针；生产文件相对 1d38975 未改）。若 lead 接受 299d699，则本轮机制/音频侧无待办新 FAIL。

## 2. 已读范围 / 方法

- `docs/FIDELITY_GATES.md` 全文；`docs/USER_BUG_LEDGER_W1_W3.md` §1、§2 C 音频、§2 F-4 粒子、§6 V0–V9 全文；`docs/WORLD5_SCOPE.md` §0–§2.2/§3 摘要；`W5_M1_R49..R89.md` 各轮标题/主修扫描、R88/R89 全文；前 26 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..26}_{MECH,VISUAL,DATA}_R141.md` 结论/FAIL 扫读，REVIEW26 MECH/DATA/VISUAL 结论全文；REVIEW17-MECH 的 test-only 旧探针 FAIL 先例。
- 原版：`PvzpLib/PvzpParticle.h:43-57`（ParticleFlags 枚举）；`PvzpLib/PvzpParticle.cpp:316-326`（ParticleSystemDie）、`:328-360`（SpawnParticle 随机起始年龄）、`:1077-1101`（SystemMove）；`PvzpLib/Attachment.cpp:105-180,182-237`（Update/SetPosition）、`:592-669`（AttachmentDie）、`:727-743`（AttachmentUpdateAndMove=Update→SetPosition）；`Lawn/Projectile.cpp:942-975`（UpdateMotion→AttachmentUpdateAndMove）、`:1154-1167`（Die 的 PUFF/SNOWPEA FadeOut）、`:1199-1231`（ConvertToFireball/ConvertToPea）；`Lawn/Plant.cpp:4658-4677`（三种 muzzle、row layer）；`Lawn/Board.cpp:477-480`；`ConstEnums.h:987-988`。
- 项目：`src/Actors/ParticleEffects.cs:360-430,497-516,779-875,954-995`；`src/Level/LevelRuntime.Particles.cs:54-108,178-240`；`src/Level/LevelRuntime.World3R118.cs:50-113`；`src/Level/LevelRuntime.Update.cs:462-628`；`src/Actors/ActorSimulation.cs:1507-1566`；`src/Core/RowBandZ.cs:21-95`；`src/Presentation/Actors/Actor.cs:807-849`；`src/Presentation/Combat/ParticleStateLayer.cs`；`src/Dev/PuffFumeR60Probe.cs:338-350`、`src/Dev/ScaredySporeR61Probe.cs:316-331`；HEAD diff `git show 1d38975` 全部；`299d699` diff。
- 新方法（相对 26 轮）：**同一真窗场景放两个 SNOW_PEA（row1 有 TORCHWOOD、row2 无）做选择性对照**（只杀目标 id 的 trail，另一条 trail 必须继续活）；以 `CueLog` 对 `throw` 计数作音频源序核对；对 `ParticleEffectState` 做同 seed 的 DONT_FOLLOW/flags1 对照与 KillImmediately 后多 Step 冻结核对；fresh 重跑因 R89 z 改动而受影响的旧 R60/R61 探针（作者自述未跑）。

## 3. Fresh 门禁（本席实跑，均基于原 HEAD 1d38975）

| 检查 | 本轮实测 | 日志（`work\w5-review27-mech-r141\`） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug` | **exit0**；0 warnings / 0 errors | `build.log` |
| Core tests | **1951 passed / 0 failed / 0 skipped**（17 s） | `core.log` |
| CoordinateGate / LevelIdGate | **PASS 202 files / PASS 183 files** | `coordinate-gate.log` / `levelid-gate.log` |
| capability `--check` | exit0，`capability report is current` | `capability-check.log` |
| `--validate-data` | exit0，`LEVELS OK levels=50 plants=49 zombies=33 ... crossIssues=0` | `validate-data.log` |
| 1-1 selftest | exit0，**239 pass / 0 failures** | `selftest-1-1.log` |
| save golden | **30 pass / 0 fail**（既有 KNOWN-REJECT `2-5-whack-loot-r55` 仍在） | `save-golden.log` |
| 官方 R49 800×600 | exit0；**142 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len1068 | `runs\w5rev27mech_r49_800\run.log:2395,2409,3078` |
| 官方 R49 1280×720-Wide | exit0；**142 pass / 0 fail**；VALUES 91/0；同 digest | `runs\w5rev27mech_r49_1280\run.log:2395,2409,3075` |
| 本席独立 scratch `W5Review27MechProbe` 800×600 | exit0；**12 pass / 0 fail**（P1–P6 + S1–S2 + T1–T4） | `work\runs\w5rev27mech_scratch800b\run.log:14-19,166-188,267` |
| **旧 R60 `PuffFumeR60Probe` 800**（1d38975） | **exit1；49 checks，48 pass / 1 fail** | `runs\w5rev27mech_puff60_800\run.log:135,184,262` |
| **旧 R61 `ScaredySporeR61Probe` 800**（1d38975） | **exit1；34 checks，33 pass / 1 fail** | `runs\w5rev27mech_scaredy61_800\run.log:139,164,218` |
| **旧 R60 probe @299d699（仅 test fix）** | exit0；**49 pass / 0 fail** | `runs\w5rev27mech_puff60_800_post299\run.log` |
| **旧 R61 probe @299d699（仅 test fix）** | exit0；**34 pass / 0 fail** | `runs\w5rev27mech_scaredy61_800_post299\run.log` |

开工 `git status --short` 为空（HEAD 1d38975）；全部 fresh 门禁后主仓仍 clean。全部新 tag 独立 APPDATA/LOCALAPPDATA/TEMP/profile，locale=en，HD off，非全屏。

## 4. R89 主修独立复验（PASS）

### 4.1 Torchwood 转化立即杀 trail（源 `ConvertToPea`/`AttachmentDie`）

源证据：`Projectile.cpp:1223-1231` 首句 `AttachmentDie(mAttachmentID)`，随后才改 `PROJECTILE_PEA` 并 `PlayFoley(FOLEY_THROW)`；`Attachment::AttachmentDie` 对 particle 调 `ParticleSystemDie`（`Attachment.cpp:621-627`）→ 逐 emitter `DeleteAll` + `DataArrayFree` + `mDead=true`（`PvzpParticle.cpp:316-326`）——无 `AttachmentCrossFade`，与 `Projectile::Die` 的 FadeOut 路（`Projectile.cpp:1158-1162`）不同。项目 `World3R118.cs:97` 在 `ConvertTo` 前 `KillProjectileTrail(projectile.Id)`；`LevelRuntime.Particles.cs:75-92` 按 numeric id 找 trail，`KillImmediately` 清粒子/死 emitter/`Finished=true`，从 `_projectileTrails` 删除并重建 `_trailStatesView`（不调用 TriggerCrossFade）；`ParticleEffects.cs:415-426` 幂等短路。

- 官方 R49 两窗同值（`run.log:2395`）：`shotStep=121 prId=1 trailAtShot alive=True updates=1 centerX=112.93` → `convStep=157 sameIdPea=True convPrId=PEA trailAliveAtConv=False trailFinishedAtConv=True liveAtConv=0 updatesAtConv=36 totalAtConv=7 frozen=True noReappear=True`；之后 30 tick `Updates/TotalSpawned` 不变。
- 本席 scratch 真窗（800×600；`work\runs\w5rev27mech_scratch800b\run.log:180,184`）：row1 SNOW_PEA id2 `shotStep=177`，`convStep=213`（+36），转换时 `proj=PEA x=224.810059 y=265.700012`，`trailAlive=False trailFinished=True live=0 updates=36 total=7`；30 tick 后 `reappeared=False mutated=False convertedStillPea=True`，`crossFadesAtConv=0`。与 R49 同构（shot/conv 步号差源于两次 SNOW_PEA 的选卡/种植场景，shot→conv 均 36 tick）。
- **选择性对照（新）**：同场景 row2 的 SNOW_PEA id1（无 TORCHWOOD）trail 在 row1 id2 转换时仍 `otherAliveAtConv=True otherUpdatesAtConv=116`，其后其 owner 尚存的 20 tick 内 `follow=20 followBad=0`、`Updates` 继续增长（到 136），说明 `KillProjectileTrail` 只杀同 id。row2 首弹之后自然命中/移除（其 trail 随 owner 离开），非误杀。
- **音频**：R89 diff 未改音频；`World3R118.cs:99-100` 在转换后 `Audio.PlayCue(snowCue)`，TORCHWOOD 组件数据（`actors.json:2778`）的 `snowConvertCue="throw"` 对应 `FoleyCueTable.cs:193`（r118：`FOLEY_THROW`）。本席 scratch `throwBefore=0 atConv=1 after30=1`（`:186`）——恰一次且在转换 tick，之后不再增；未发现重复/漏播。

### 4.2 flags41 DONT_FOLLOW / RANDOM_START_TIME / Step→Translate 源序

源证据：`PvzpParticle.h:45-56` 枚举顺序 → bit5=`PARTICLE_PARTICLES_DONT_FOLLOW`=32、bit6=`PARTICLE_RANDOM_START_TIME`=64；`PvzpParticle.cpp:1083-1101` `SystemMove` 先设 `mSystemCenter=(theX,theY)`，仅 `!TestBit(flags,PARTICLES_DONT_FOLLOW)` 才把所有活着粒子 `+=delta`；`:357-358` 只对 bit6 `mParticleAge = Sexy::Rand(duration)`；`Projectile.cpp:973-974` `UpdateMotion()` 后 `AttachmentUpdateAndMove`，后者 `Attachment.cpp:736-737` 先 `Update()` 后 `SetPosition()`→`SystemMove`。

项目 R89：`ParticleEffects.cs:380-398` `Translate` 在 `Bit(emitter.Def.ParticleFlags,5)` 时跳过搬已有粒子；`:824-825` 用 `Bit(def.ParticleFlags,6)` 决定随机年龄；`LevelRuntime.Particles.cs:212-218` attached trail 先 `Step()` 再 `Translate(owner+offset − center)`，`Finished` 则当 tick 移除。数据扫描（读 `particles.json`）：bit5 仅 5 个 system（`puff_shroom_trail`、`snowpea_trail`、`zamboni_smoke`、`zamboni_tire`、`digger_tunnel`，均 flags 33/41）；bit6 仅 `lantern_shine`（2137×2 emitter）。

- R49 双窗逐值（`:2395`）：`age20=[16,11,6,1] sawAge1=True pairs=91 movedWithEmitter=0 notFollowed=91 centerAdvance=303.03033 particleAdvance=108.844986`。即 20-tick 边界雪晶年龄自1起，91对年龄+1的粒子中 0 个随弹体整段位移、91 个只按自身场速度移动。
- 本席 scratch 纯状态（`:14-19`）：P1 `snowpea_trail` 20 Step → ages `[16,11,6,1]`、live4、spawned4；P2 `Translate(10,-5)` center (300,200)→(310,195) 而快照完全不变（snapSame=True）；P3 flags1 `puff_shroom_muzzle` 对照 7 颗粒子全部随 (+10,−5)；P4 `KillImmediately` 前 live2/updates14/total2 → Finished/live0/emitters0/TriggerCrossFade=false/快照空；P5 再 Step Updates14/total2 不变；P6 `lantern_shine` flags2137 30 Step live20 maxAge108（bit6 仍随机起始）。
- **边界/未重跑**：R89 的 bit5 `Translate` 语义是共享函数，还影响 `zamboni_smoke`/`zamboni_tire`/`digger_tunnel`（旧探针 R117/R151 等本轮未重跑，不能写 PASS；按源语义该修是正确方向）。R60/R61 的 trail/粒子项本轮 fresh 实跑除 z 断言外全过。

### 4.3 Puff / Scaredy muzzle z（旧 guard 事故见 §5）

- 源 `Plant.cpp:4668-4677`：Puff `aOriginX+18,aOriginY+13`、Scaredy `+27,+13`，均 `MakeRenderOrder(RENDER_LAYER_LAWN_MOWER,mRow,1)`；`Board.cpp:477-480` 得 `row*10000+306000+1`，在 mower(306000) 与 particle(307000) 之间。项目 `RowBandZ`：`MowerSlot=60,ParticleSlot=70`，slot61→row0=61、row1=161、row2=261、row3=361；`ReleaseShot`（`ActorSimulation.cs:1560-1565`）对 `FireParticleRowZSlot>=0` 用行相对 z。`actors.json` P_09/P_14 已从旧 `fireParticleZIndex:400000` 改为 `fireParticleRowZSlot:61`（P_06 此前已有）。
- 真窗旧探针实测 node（不是读数据推断）：Puff row0 `center=(174,135) z=61 live=6 total=6`；Scaredy row3 `center=(96,414) z=361 live=6 total=6`；均为 relative（299d699 断言 `ZAsRelative` 通过，且 `ParticleCanvasZ(61)=61`、`IsTopCanvasParticleZ(61)=false`）。——这正是源同族正确的值；唯一问题是旧探针仍拿 591/TopParticle 比（§5）。

## 5. 新 FAIL：`REVIEW27-MECH-01`（低，仅旧探针/门禁；R89 引入）

### 5.1 事实与复现（基于 1d38975）

R89 只更新了 Core guard（`PuffFumeR60Tests.cs` 的 400000→row slot、`World5M1R87Tests.cs` 新 R89 用例），但两个既有真窗探针未改：
- `src/Dev/PuffFumeR60Probe.cs:344-348` 仍断言 `muzzleNodes[0].ZIndex == LevelLayerZ.TopParticle && !muzzleNodes[0].ZAsRelative`（旧标题还写 `z=LevelLayerZ.TopParticle=591`）；
- `src/Dev/ScaredySporeR61Probe.cs:322-326` 仍断言 `ZIndex == LevelLayerZ.TopParticle && !ZAsRelative`（旧标题还写 `z45`）。

本席用官方 `r142-chooser-rerun.ps1 -NoBuild` 新 tag / 隔离 profile 在 800×600 fresh 实跑：
- Puff：`exit=1`，`checks=49 pass=48 fail=1`。唯一 FAIL：`PUFFFUME R60 FAIL ... z=LevelLayerZ.TopParticle=591 ... | center=(174,135) z=61 live=6 total=6`（`runs\w5rev27mech_puff60_800\run.log:135,184,262`）。
- Scaredy：`exit=1`，`checks=34 pass=33 fail=1`。唯一 FAIL：`SCAREDYR61 FAIL ... z45 ... | nodes=1 center=(96,414) expect=(96,414) z=361 live=6 total=6`（`runs\w5rev27mech_scaredy61_800\run.log:139,164,218`）。

两者其余所有断言（初态/中心/粒子数6/live/寿命/cue/层外的 trail 全链等）均 PASS。可见并非产品行为回归，而是**旧 oracle 固化了旧错误期望**。`docs/W5_M1_R89.md §6` 自认「本轮未逐这些旧probe重跑」；REVIEW26-DATA §3.5/§5.4 已明确建议同步 `PuffFumeR60Probe`/`ScaredySporeR61Probe`。

复现（原 HEAD 1d38975 构建后）：
```powershell
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag <new> -Locale en -Resolution 800x600 -Scene res://src/Dev/PuffFumeR60Probe.tscn -TimeoutSec 300 -NoBuild
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag <new> -Locale en -Resolution 800x600 -Scene res://src/Dev/ScaredySporeR61Probe.tscn -TimeoutSec 300 -NoBuild
```

### 5.2 判定与严重度

按 FIDELITY_GATES §4「发现任何一处→打回」、§2 G7（旧探针/旧 bug 回归不能回归）与 REVIEW17-MECH 先例（旧探针 oracle 过期也计低严重度 FAIL）：本席对 1d38975 不能给「全绿」。该 FAIL 仅测试探针层；生产 Puff/Scaredy z 已是源正确值（且 R89 主修正确），**未发现任何新的 production/玩法/RNG/音频缺陷**。修法只需把两处旧断言更新为 `RowBandZ.At(row,61)` 且 `ZAsRelative` 为真（已由 lead 在 299d699 做）。

### 5.3 lead 的 299d699 test-only 修复与本席确认

`299d699dc53182f1e341a912df8eedcebcfebe22` 只改 `src/Dev/PuffFumeR60Probe.cs`（4 行）与 `src/Dev/ScaredySporeR61Probe.cs`（2 行）：期望改为 `ZIndex == RowBandZ.At(row,61) && ZAsRelative`。本席在 299d699 重新 `dotnet build PVZGodotZP.sln`（exit0）后，用官方 runner 新 tag 复跑：
- `w5rev27mech_puff60_800_post299`：exit0；`PUFFFUME R60 SUMMARY checks=49 pass=49 fail=0`（elapsed 5912ms）。
- `w5rev27mech_scaredy61_800_post299`：exit0；`SCAREDYR61 SUMMARY checks=34 pass=34 fail=0`（elapsed 3782ms）。

故：**对原 HEAD 1d38975 原判 FAIL（仅 REVIEW27-MECH-01，低/旧探针）；在 299d699 该 FAIL 已关闭，本席机制/音频侧当前无已知新 FAIL。** 注意本席完整 baseline/R49 双窗在 1d38975；299d699 相对 1d38975 仅 2 个 Dev 探针文件，生产未变。

## 6. 其他观察 / 边界（不计本轮新 FAIL）

- 听感/波形、HD/中文/全屏/1920 未做；旧 R117/R151/R122 等未重跑（DONT_FOLLOW 共享语义影响 zamboni_smoke/zamboni_tire/digger_tunnel，虽有源证据但未逐一实跑）；这些均 UNVERIFIED，不写成 PASS。
- R49 与作者文档仍按 `Updates19=[15,10,5]`/`Updates20=[16,11,6,1]` 的浮点 SpawnAccum 节奏；本席独立纯状态 P1 观察到 20 Step 后 `[16,11,6,1]` live4 spawned4，一致；不把「update4/9/14/19 出生」当事实。
- R89 的 Step→Translate 顺序修正影响所有 attached trail（含 PuffShroomTrail flags41）；本次 R60 真窗除旧 z 断言外仍过，说明中心 follow 等未回归。
- PuffFumeR60Probe 旧标题仍写 `z=LevelLayerZ.TopParticle=591`/Scaredy 旧标题仍写 `z45`；299d699 只改了 Puff 的标题（`RowBandZ.At(row,61)`），Scaredy 的 Check 标题仍含 `z45`。这是文案小疵、不影响断言/结果；本席不据此另计 FAIL。

## 7. 证据索引（前缀 `D:\all\项目\DSH工作区\`）

| 证据 | 位置/结果 |
| --- | --- |
| 本席 fresh baseline（1d38975） | `work\w5-review27-mech-r141\{build,core,coordinate-gate,levelid-gate,capability-check,validate-data,selftest-1-1,save-golden}.log`，`run-baseline.ps1` |
| 官方 R49 800 / 1280-Wide | `runs\w5rev27mech_r49_800\run.log`、`runs\w5rev27mech_r49_1280\run.log`（各 :2395 R89 TORCH、:2409 SUMMARY、:3078/:3075 META）；142/0；VALUES 91/0；digest `9C054AD5209480E2` |
| 新 FAIL 证据（1d38975） | `runs\w5rev27mech_puff60_800\run.log:135,184,262`（48/49 fail1，z=61）；`runs\w5rev27mech_scaredy61_800\run.log:139,164,218`（33/34 fail1，z=361） |
| 299d699 复跑 | `runs\w5rev27mech_puff60_800_post299\run.log`（49/49/0）；`runs\w5rev27mech_scaredy61_800_post299\run.log`（34/34/0）；`work\w5-review27-mech-r141\build-post299.log` |
| 独立 scratch 源码 | `work\w5-review27-mech-r141\scratchproj\src\Dev\W5Review27MechProbe.cs` + `.tscn`（基于 HEAD 全量 copy；build `scratch-build2.log` exit0）；runner `work\w5-review27-mech-r141\run-scratch.ps1` |
| 独立 scratch 结果 | `work\runs\w5rev27mech_scratch800b\run.log:14-19`（P1–P6）、`:166-188`（S/T 及 SUMMARY 12/0）、`:267`（META exit0）；首跑 `w5rev27mech_scratch800` 的 T3 失败是本席探针把「owner 已命中后的20 tick」超严断言（已修为 owner 存活期间 20/20 follow、updates116→136 增长），日志保留可核对 |
| 源证据行 | PvZ `PvzpLib/PvzpParticle.h:43-57`；`PvzpParticle.cpp:316-326,357-358,1083-1101`；`Attachment.cpp:592-650,727-743`；`Projectile.cpp:942-975,1154-1167,1223-1231`；`Plant.cpp:4668-4677`；`ConstEnums.h:987-988`；`Board.cpp:477-480` |
| 项目断点 | `src/Level/LevelRuntime.World3R118.cs:89-100`；`src/Level/LevelRuntime.Particles.cs:75-108,181-240`；`src/Actors/ParticleEffects.cs:380-398,415-426,824-825`；`src/Actors/ActorSimulation.cs:1514-1566`；`src/Data/GameData/actors.json:767-770,1117-1120,1723-1726`；`src/Dev/PuffFumeR60Probe.cs:344-348`；`src/Dev/ScaredySporeR61Probe.cs:322-326` |
| 299d699 diff | `git show 299d699`：仅 `PuffFumeR60Probe.cs`/`ScaredySporeR61Probe.cs` 两旧探针期望/z 标题 |

**最终判定（第二十七轮机制 / 音频席）：对原审定 HEAD 1d38975 = FAIL（1 个新 FAIL `REVIEW27-MECH-01`，低；仅两个旧真窗探针的 muzzle z 期望未随 R89 源正确 row-relative 61 同步，旧探针 exit1：Puff 48/49、Scaredy 33/34）；R89 的 Torchwood trail 立即清除 / flags41 DONT_FOLLOW+bit6 / Puff/Scaredy z61 三项主修经源码、fresh 官方 R49 双窗 142/0 与仓外独立 scratch 12/0 逐值复验成立，未发现新的 production/玩法/RNG/音频缺陷。lead 的 299d699（仅 test-only 同步两旧探针）已关闭该唯一 FAIL；本席在其上复跑 Puff 49/0、Scaredy 34/0。当前 HEAD 若接受 299d699，则本轮机制/音频侧无待办新 FAIL。**
