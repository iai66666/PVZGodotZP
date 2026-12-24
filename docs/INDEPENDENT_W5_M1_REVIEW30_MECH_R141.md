# W5-M1 第三十轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-review30-mech`（第三十轮机制/音频只读席；未参与 R49–R93 制作，也未参与前 29 轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review30`。
> 项目：`D:\all\项目\PVZGodotZP`。审定 HEAD=`5cdb7b35a1e05c2f23718386e9e3d9ff16386420`（`fix(w5-m1): round-93 — fade-out source particles keep aging until duration; R92 target timeline kept`）。开工 `git status --short` 无输出。本席未改 production/test、未 commit；仓内只新增本文件。
> 仓外 scratch、日志、隔离 profile：`D:\all\项目\DSH工作区\work\w5-review30-mech-r141\`、`D:\all\项目\DSH工作区\work\runs\w5rev30mech_*`、`D:\all\项目\DSH工作区\runs\w5rev30mech_*`。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。执行边界：静态源码对照 + 官方 R49 双窗 + fresh 基线门禁 + 仓外独立 scratch 探针双窗。按 lead 最新范围只验 5-1/W5-M1 及近期改动；未重跑 1-1..4-10 旧全量/旧探针矩阵，未做听感/波形、HD/中文/全屏/1920、5-2..5-10。

## 0. 结论（先给 lead）

**PASS（第三十轮机制 / 音频席，已执行范围）— 0 个新 FAIL；`REVIEW29-MECH-01` 关闭，R92 target 时间表未回归。**

- **R93 主修成立（source 恢复 aging）**：`src/Actors/ParticleEffects.cs:619-663` 的 fade 分支现在只门控 target 的移除并递增 `CrossFadeAge`，随后落入共享 `UpdateParticle`；`Age>=Duration` 且 `CrossFadeTotal>0` 时按源 `PvzpParticle.cpp:637-642` 到 `Duration-1` hold（循环 flag 仍优先 reset），fields、`Position+=Velocity`、spin、animation、`Age++`、`LastTimeValue=TimeValue` 均按源继续。逐 tick 全链独立 oracle 的 alpha / ScaleX/Y / X,Y / spin / RGB / frame 最大差均为 **0**；内部 `Age/TimeValue/X/Y` 也逐 tick 全等。
- **R92 target 时间表保持**：arm tick `CrossFadeAge=1`、fraction `1/49`、target own timeValue `0`；hit+n `fraction=(n+1)/49`、target timeValue=`n/49`；hit+49 live>0、visible=0、age=50；hit+50 删除/`Finished=true`。整段独立探针和官方 R49 双窗均成立。
- **新增方法实际抓到边界，也通过**：种子 `0x30A105/0x30B105` arm at 24 时恰有 1 个 source 粒子 `Age==Duration==20`（arm 前 `preVis=3`，arm 后 target 混合把它恢复为可见 `armVis=4`）。R93 hold 分支和 arm-tick `fraction=1/49` 在该精确边界均与源模型全通道一致（`atDurationAtArm=1`、`armOk=True`）。另把此前未在机制席逐项验证的第三份 shipped CrossFade 定义 `zamboni_smoke` 纳入，随机 Duration 43..56 均通过。
- **fresh 门禁全绿**：build exit0（0 error）；Core **1953 pass / 0 fail**；CoordinateGate **PASS 202 files**；LevelIdGate **PASS 183 files**；capability current；validate-data `levels=50 ... crossIssues=0`；1-1 selftest **239 pass / 0 fail**；save golden **30 pass / 0 fail**。
- **官方 R49 双窗 fresh**：800×600 与 1280×720-Wide 各 **144 pass / 0 fail**，VALUES 91/0，digest 同 `9C054AD5209480E2`；`R49 R93 SOURCE` 两窗均 `hitSnapCount=4 comparisons=192 sourceAgeAdvanced=True sourceMismatchTicks=0 ... maxAlphaDiff=0 maxScaleDiff=0 maxPosDiff=0`。
- **音频**：R93 父→子 diff 的 production 只有 `src/Actors/ParticleEffects.cs`（再加 `src/Dev/R49W5M1Probe.cs`、Core test、docs）；无任何 `PlayFoley/PlaySample/PlayMusic/StopMusic/Audio.*` 调用点改动。源 `Lawn\Projectile.cpp:1154-1167` 对 PUFF/SNOWPEA 的 `Die()` 只 `AttachmentCrossFade("FadeOut")`+`AttachmentDetach`，无 Foley/PlaySample。R49 全过程日志仍有 AUDIO/music-previews/layers 记录且 144/0。未发现音频回归；本轮不做听感/波形，不把 mute 探针写成听觉 PASS。
- 严重度边界：这是 G3 粒子状态机的低–中严重度 FAIL 的关闭复验；不据此声称所有世界5、其它席位或完整发布已 PASS。

## 1. 已读范围 / 方法（本轮新方法）

已读：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` 全文及 §4–§8；`docs/USER_BUG_LEDGER_W1_W3.md` §2-C 音频、§2-F-4 粒子、§6 V0–V9；`docs/W5_M1_R49..R93.md` 现有 29 份的标题/主修/门禁（R93 全文、R88–R92 关键段）；前 29 轮 87 份三审 `INDEPENDENT_W5_M1_REVIEW{,2..29}_{MECH,VISUAL,DATA}_R141.md` 逐份读入并抽取最终判定/新 FAIL/复核项（29 机制与 29 数据/R28–29 视觉关键结论详读）；`git show 5cdb7b3` 全部。

原版：`PvzpLib\PvzpParticle.cpp:614-672,743-786,788-842,844-946,1028-1056,1175-1232`；`Lawn\Projectile.cpp:1154-1167`。项目：`src\Actors\ParticleEffects.cs:299-308,617-663,874-940,943-996`；`src\Data\GameData\particles.json` 的 `snowpea_trail` / `puff_shroom_trail` / `zamboni_smoke` 源 emitter 与 FadeOut；`src\Dev\R49W5M1Probe.cs` R93 新增段；`tests\PVZGodotZP.Core.Tests\World5M1R87Tests.cs` R93。

**相对前 29 轮的新方法/新对照**：
1. 独立 oracle 不是复用作者的 R93 `R93SourceStep`，而是按 `PvzpParticle.cpp:637-672` 重写：保留多粒子、按每粒子随机 `Duration`，同时建模 `Age/TimeValue/LastTimeValue`、源 field2/6、position、spin 与到 duration 后的每 tick hold，再对照项目 `FillRenderItems`。
2. 枚举 `particles.json` 全部 43 个 systems、唯一 3 个 shipped CrossFade 定义：除前轮两条 trail 外加入 `zamboni_smoke`（`Duration` 43..56 随机），覆盖不同寿命与同一段内多粒子先后 hold。
3. 不只查命中后中段：多 seed / arm 相位（14/16/18/24）+ **arm 时恰 Age==Duration 的边界**；同时检查 arm-tick fraction、每 tick 的 alpha/scale/position/spin/RGB/frame，以及 internal Age/TimeValue，而非只比 alpha 或末帧。
4. 在官方 R49 固定场景之外，真窗用新 seed `20261230u` 重新走 5-1 真实 chooser → 真盆(0,1) → SNOW_PEA 真卡 → Z_01 row1 x300 → 真命中/真 FadeOut，800×600 与 1280×720-Wide 各一遍。

## 2. Fresh 门禁（HEAD 5cdb7b3，主仓 clean）

| 检查 | 本轮实测 | 日志（`work\w5-review30-mech-r141\`） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug` | exit0，0 error（229 warnings） | `build.log`（6 行，SHA256 前16 `13F42162E5FDFB15`） |
| Core tests | **1953 passed / 0 failed / 0 skipped** | `core.log`（`1B1585E82AD2580C`） |
| CoordinateGate / LevelIdGate | **PASS 202 files / PASS 183 files** | `coordinate-gate.log` / `levelid-gate.log` |
| capability --check | exit0，`capability report is current` | `capability-check.log` |
| --validate-data | exit0，`levels=50 plants=49 zombies=33 waveTable=50 actors=82 ... crossIssues=0` | `validate-data.log:61` |
| 1-1 selftest | exit0，**239 pass / 0 fail** | `selftest-1-1.log`（`B99AC414BC674FBC`） |
| save golden | **30 pass / 0 fail** | `save-golden.log:33` |
| `git diff --check a16b10c..HEAD` | exit0，无输出 | 本轮命令 |

启动前 `git status --short` 为空。写完本报告后 `git status` 可见本席新增的本文件；同时段其它席位已产出 `INDEPENDENT_W5_M1_REVIEW30_DATA_R141.md`，非本席文件。本席没有改/提交该文件或任何 production/test。

## 3. 原版对照与 R93 修复审查

### 3.1 源行为与项目实现逐段对齐

- **源 UpdateParticle**：`PvzpParticle.cpp:637-645` 在 `Age>=Duration` 时：PARTICLE_PARTICLE_LOOPS→Age=0；否则仅当 `mCrossFadeDuration>0` 才 `Age=Duration-1`（注释“hold … on its last frame”）；其余删除。`650-668` 每 tick 用 `TimeValue=Age/(Duration-1)` 跑 fields、`Position+=Velocity`、spin、animation；`670-671 Age++; LastTimeValue=TimeValue`。`PvzpParticleEmitter::Update`（`788-829`）每 tick 对每粒子仍调用它；CrossFade 只把 source `mCrossFadeDuration=50`，没有冻结 Age。
- **源渲染**：`GetRenderParams`（`916-944`）递归取 source；alpha 按 `target.mParticleAge/(source.mCrossFadeDuration-1)` 做 `CrossFadeLerp`。target 的 `particleFields` 为空、scale/stretch/spin/position IsSet=false，故这些通道直接使用正在演化的 source 值；source 自身不直接画（`1028-1056`）。target 在被 CrossFadeParticle spawn 时 age=1（`743-771`），自己 duration 后置 50，alpha 时间值用 `(Age…)/49`，与 R92 分离模型一致。
- **项目 R93**：`ParticleEffects.cs:619-631` 先检查 `CrossFadeAge>=CrossFadeTotal` 删除，再 `CrossFadeAge++`；随后不 return，落到 `632-663` 的正常老化主体。`637-640` 仅对 fade 活跃粒子在 `Age>=Duration` 时设 `Age=Duration-1`（loop 分支优先）；`644-662` 跑同一套 fields / position / spin / animation / `Age++` / `LastTimeValue`。R93 同时保留 `FillRenderItems:898-907` 的 target fraction / targetTimeValue 分离实现。
- **删除/lifetime 保留**：`ParticleEffects.cs:628-629` 在 hit+50 的 Step 先删；`977-994` arm 仍设 `CrossFadeTotal=50`、`CrossFadeAge=1` 和 hold ticks。无 source 重新发射（`StopSpawning=true`），与源 target spawnRate=0 的 primary emitter 行为一致。

### 3.2 REVIEW29-MECH-01 关闭

- 前因：R92 修好 target 相位，但 fade 专属分支不 `Age++`，从 hit+2 起 source `TimeValue`/fields 冻结，真实 SnowPea 46/48 tick 的 alpha、scale、pos 与源不符。
- 现因：已删该专属冻结分支，source 在每次 FadeOut Step 走正常 UpdateParticle。R93 的独立探针/`R49 R93 SOURCE` 与我们的仓外 oracle 互相独立且都得到 `sourceMismatchTicks=0/scaleMismatchTicks=0/posMismatchTicks=0/maxDiff=0`，且 `sourceAgeAdvanced=True`（排除“全冻但 oracle 也冻”的假通过）。**该项可关闭；不把它计为本轮新 FAIL。**

## 4. 仓外独立全链探针（`W5Review30MechProbe`）

源码：`work\w5-review30-mech-r141\scratchproj\src\Dev\W5Review30MechProbe.cs`（+`.tscn`）；runner `work\w5-review30-mech-r141\run-scratch.ps1`。scratch 的 `src` 已从 HEAD 同步（`ParticleEffects.cs` SHA256 与主仓相同 `CEF45870…B22EFE20`），只多本席探针。

### 4.1 纯状态：3 个 shipped CrossFade 定义、多 seed/相位、含精确边界

每定义 seed 与 arm：snowpea `0x30A101..0x30A105` / arms `14,14,16,18,24`；puff `0x30B101..0x30B105` 同 arms；zamboni `0x30C101..0x30C104` / arms `14,14,16,18`。arm tick 也作为 `n=0` 与全通道源模型比较；n=1..48 为可见 fade tick，n=49 计 live/visible/age，n=50 计 Finished/removed。

| definition | trials / particles | 可见全通道比较=particles×48 | internal Age/TV/X/Y 比较=particles×49 | holdEvents | alpha/scale/pos/spin/RGB/frame/count/internal/arm 各类 bad | 最大差（alpha/scale/pos/spin/RGB） |
| --- | ---: | ---: | ---: | ---: | --- | --- |
| `snowpea_trail` | 5 / 14 | **672** | **686** | 534 | **全 0** | **0/0/0/0/0** |
| `puff_shroom_trail` | 5 / 14 | **672** | **686** | 534 | **全 0** | **0/0/0/0/0** |
| `zamboni_smoke` | 4 / 18 | **864** | **882** | 135 | **全 0** | **0/0/0/0/0** |

- 纯状态共 **13 trials / 46 particles / 2208 次可见 tick×particle 全通道对照 + 2254 次内部 age 对照**；三次 `PASS`，各定义的 R92 lifetime 检查也 `PASS`（`sequenceBad=0 armBad=0`）。
- `zamboni_smoke` 4 trials 的 Duration 分别可见 `[54,54,49,55]`、`[56,45,43,43]`、`[50,51,52,56,54]`、`[49,53,43,45,46]`；覆盖 random 寿命长短和同段不同粒子先后 hold，均与源模型全等。
- **arm 边界实测**（800/1280 逐值同）：seed `0x30A105`/`0x30B105` arm=24：`particles=4 preVis=3 armVis=4 atDurationAtArm=1 ages=[20,15,10,5] durs=[20,20,20,20] preTV=[1.000,0.737,0.474,0.211] armOk=True`。即 arm 前 age20 的源粒子 alpha=0 不画，arm tick 由 target 的 alpha1 × fraction1/49 恢复为 0.020408 可见；我们的 arm-tick 全通道比较（含 frame/RGB/spin/pos/alpha）仍全等；随后 n=1 的 `Age>=Duration` 走 R93 hold 且 fields/velocity 继续，未错删/冻结。这是前轮未覆盖的新边界。
- 纯状态枚举确认 `particles.json.systems` 43 项中带 FadeOut `crossFadeDuration` 的恰为 `puff_shroom_trail`、`zamboni_smoke`、`snowpea_trail` 三份，均被本轮 over全部覆盖（只验状态机，不声称 zamboni 在5-1可达）。

### 4.2 真 5-1 新 seed：SNOW_PEA 的整段命中/FadeOut 全链

seed `20261230u`，profile level41，真实 `LevelScene`：chooser 选 `SNOW_PEA,PEASHOOTER,CABBAGE_PULT,CHOMPER,SPIKEWEED,WALL_NUT`，真种 SNOW_PEA `(0,1)` 预置盆上，`Z_01 x300 row1`，逐 `rt.Step()`。真弹 shot step=134, id=1, prog=(104.93,265.700012)，trail Updates=1；hit 在 shot 后第57步。

- **命中 tick**：`preU=58 → atU=58`（不 Step source）、`ageAtHit=1`、`preVis=4→hitVis=4`、`snap=4`；target fraction 等整通道 arm 比较 `allChannelsOk=True`。
- **全部 48 个 fade 可见 tick**：4 粒子×48=`192` 次可见全通道比较；内部 Age/TV/X/Y 4×49=`196`；`holdEvents=162`、`sourceAdvanced=True`；alpha/scale/pos/spin/RGB/frame/count/internal 各类 bad 全 0；最大差 alpha/scale/pos/spin/RGB 全 **0**。
- **寿命时序**：`removedAfter=50 lastVis=48 live49=4 vis49=0 cfa49=50 finished=True`。hit+48 为最后可画（target alpha≈1/49），hit+49 target age50/live但 alpha0不可见，hit+50 trail 从 `rt.ProjectileTrails` 移除且 `Finished=true`。
- 两个窗口的 R30M 全部行除 tag/输出目录/window-state 外逐字相同；window-state：800 可见 800×600 offset(0,0)，1280-Wide 可见 1066×600 offset(133,0)。`R30M SUMMARY ... pass=10 fail=0` 两窗均 exit0。

**独立日志**：
- 800：`D:\all\项目\DSH工作区\work\runs\w5rev30mech_p800b\run.log`（287 行，SHA256 `F9B1D9F0CA79A7FAF5CABBE657C81EEA3937AC50F205ADF6D7C86DF6234D3C4E`）；关键 `:19-21` snowpea、`:26-28` puff、`:29-34` zamboni、`:187-193` 真实5-1、`:205` SUMMARY。
- 1280-Wide：`...\w5rev30mech_p1280b\run.log`（289 行，SHA256 `5100537496CBEBA11F3D498F78E736EBDB372DD742CEDC6603DC739D4167E76F`）；同号 R30M 行，`:14` window-state 为 1066×600 offset(133,0)，`:205` SUMMARY。

## 5. 官方 R49 双窗 fresh 结果

| 序列（唯一 tag） | 窗口 | 结果 | 关键行 |
| --- | --- | --- | --- |
| `w5rev30mech_r49_800` | 800×600，wide=0 | exit0，**144 pass / 0 fail**，VALUES 91/0 | `D:\all\项目\DSH工作区\runs\w5rev30mech_r49_800\run.log:2243,2245,2413` |
| `w5rev30mech_r49_1280` | 1280×720，Wide=1（-NoBuild） | exit0，**144 pass / 0 fail**，VALUES 91/0 | `D:\all\项目\DSH工作区\runs\w5rev30mech_r49_1280\run.log:2243,2245,2413` |

两窗逐值：`R49 DIGEST battle=9C054AD5209480E2 len=1068`；VALUES `pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；R92 `hitTick=136 preHitUpdates=136 updatesAtHit=136 crossFadeAgeAtHit=1 hitAlphaOk=True preVis=4 hitVis=4 hitAlphaMin=0.5085304 crossFades=1 goneTick=186 removedAfterHit=50 updatesAtGone=186`；R93 SOURCE `hitSnapCount=4 comparisons=192 sourceAgeAdvanced=True sourceMismatchTicks=0 firstN=-1 maxAlphaDiff=0 scaleMismatchTicks=0 maxScaleDiff=0 posMismatchTicks=0 maxPosDiff=0 countMismatch=False`。

日志哈希：800 整 log SHA256 `B1792D3B974F8FF39B1F72D72D657ABF0E66479D5AC87C94B678ACF5E6596E7E`；1280 `16C5668CA50397F60A112F5EC57EEDA76DB11A623F80341A1AA674D23696A147`。官方 R49 断言来自作者（其独立 oracle 和我们的不是同一份代码），两者都与源一致；我们的探针额外提供新 seed、边界、全通道和内部字段证据。

## 6. 音频 / 范围边界 / 非阻塞备注

- 音频：`git diff --name-status a16b10c..HEAD` = `docs/W5_M1_R92.md`、`docs/W5_M1_R93.md`、`src/Actors/ParticleEffects.cs`、`src/Dev/R49W5M1Probe.cs`、`tests/...World5M1R87Tests.cs`；`git diff a16b10c..HEAD -- src` 仅 ParticleEffects.cs 与 R49 probe，diff 中新无 PlayFoley/PlaySample/PlayMusic/StopMusic/Audio.*/CueLog 行。Projectile::Die（原版 `Lawn\Projectile.cpp:1154-1167`）对 PUFF/SNOWPEA 只 CrossFade+Detach。R49 两窗日志有 AUDIO music/预览停止/屋顶 layers 的启动行（如800 `run.log:6,100-101,187,190-192,248-251`），144/0；不能由此替代听觉/波形，未做者记 UNVERIFIED，本轮不报音频 FAIL。
- `ParticleEffects.cs:300-301` 仍有旧注释“the source particle is held at its current age”与 R93 实际“继续老化直到 duration-1”不一致；仅注释，**不计 FAIL**，建议作者随下次改动清理。R93 Core 测试只显式比较 alpha/scale/position；本轮我们的探针补了 spin/RGB/frame/arm-tick/internal Age，但产品无缺口。
- 未重跑 1-1..4-10 旧全量/旧探针矩阵（按 lead 最新收束范围）；未重跑真夜 2-7 PUFF 关卡场景（`puff_shroom_trail` shipped 定义纯态多 seed/arm 覆盖，同一 FadeOut 状态机也由真实5-1 SNOW_PEA 覆盖）；未做 HD/中文/全屏/1920、5-2..5-10/Boss、听感或波形、录屏。未做项不能写成 PASS，也不构成本轮已执行范围内新 FAIL。

## 7. 复现命令与索引

```powershell
# fresh 基线（隔离 appdata；本轮实跑日志见上）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review30-mech-r141\run-baseline.ps1

# 官方 R49 双窗（800 含 build；1280 -NoBuild）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev30mech_r49_800  -Locale en -Resolution 800x600  -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev30mech_r49_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800 -NoBuild

# 仓外独立边界增强探针（800 含 scratch build；1280 -NoBuild）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review30-mech-r141\run-scratch.ps1 -Tag w5rev30mech_p800b  -Locale en -Resolution 800x600  -TimeoutSec 900
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review30-mech-r141\run-scratch.ps1 -Tag w5rev30mech_p1280b -Locale en -Resolution 1280x720 -Wide -TimeoutSec 900 -NoBuild
```

| 证据 | 位置 / 摘要 |
| --- | --- |
| R93 diff | `git show 5cdb7b3`；production 仅 `src/Actors/ParticleEffects.cs:618-640`（+16/-9 净变化），probe/tests/docs 同 commit；`git diff --check` 0 |
| 源关键行 | `PvzpParticle.cpp:637-645` hold 条件、`650-672` 正常 aging、`788-829` 每 tick UpdateParticle、`916-944` render source 混合、`1028-1056` source不直画、`743-771` target spawn、`774-786` source递归删除 |
| 项目关键行 | `src\Actors\ParticleEffects.cs:619-663`（R93 fall-through）、`:898-907`（target fraction/timeValue）、`:955-995`（arm age1）、`:300-301`（仅旧注释）；`tests\...\World5M1R87Tests.cs` R93；`src\Dev\R49W5M1Probe.cs` R93 |
| Fresh基线 | `work\w5-review30-mech-r141\{build,core,coordinate-gate,levelid-gate,capability-check,validate-data,selftest-1-1,save-golden}.log`；Core 1953/0，golden30/0，selftest239/0，validate crossIssues0，gates PASS |
| 官方 R49 | `runs\w5rev30mech_r49_800\run.log:2243,2245,2413` / `..._1280\run.log` 同号；双窗144/0，同 digest；哈希见 §5 |
| 独立探针 | `work\runs\w5rev30mech_p800b\run.log:15-34,187-193,205`；`..._p1280b\run.log` 同；两窗10/0，纯态2208全通道比较+真实192，最大差0 |
| 原版音频锚 | `Lawn\Projectile.cpp:1154-1167`（无缝音效调用）；R93 src diff无音频 callsite |

**最终判定（第三十轮机制 / 音频席，HEAD 5cdb7b3）：在 lead 指定的 5-1/W5-M1＋近期改动范围内 PASS，0 个新 FAIL。`REVIEW29-MECH-01` 已关闭：R93 使 FadeOut source 粒子在 duration-1 前正常老化、到 duration 才 hold，且 R92 target 时间表/寿命保持不变；三份 shipped CrossFade 定义纯态多 seed/arm 与精确 Age==Duration arm 边界、真实新 seed 5-1 SNOW_PEA 全链、官方 R49 双窗 144/0、fresh 全门禁均支持。无音频回归；未执行项已列 UNVERIFIED，不能把本报告当作全游戏或完整发布签字。**
