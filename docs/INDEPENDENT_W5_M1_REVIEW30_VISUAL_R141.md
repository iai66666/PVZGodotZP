# W5-M1 第三十轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review30-visual`（第三十轮视觉只读席；未参与 R49–R93 制作，也未参与前二十九轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review30`。
> 项目：`D:/all/项目/PVZGodotZP`。审定基线 HEAD=`5cdb7b35a1e05c2f23718386e9e3d9ff16386420`（`5cdb7b3`，R93 `fix(w5-m1): round-93 — fade-out source particles keep aging until duration; R92 target timeline kept`）。开工 `git status --short` 为空；收尾只见本席新增的 `docs/INDEPENDENT_W5_M1_REVIEW30_VISUAL_R141.md` 与另两席未跟踪的 `docs/INDEPENDENT_W5_M1_REVIEW30_DATA_R141.md`、`docs/INDEPENDENT_W5_M1_REVIEW30_MECH_R141.md`（非本席产出）。本席未改 production/test、未 commit。
> 仓外独立探针/日志/截图：`D:/all/项目/DSH工作区/work/w5-review30-visual-r141/` 与 `work/runs/w5rev30vis_*`；官方 R49 日志：`D:/all/项目/DSH工作区/runs/w5rev30vis_r49_*`。
> 原版对照：`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`（下称 PvZ）。
> 已读：`FIDELITY_GATES.md` 全文；`WORLD5_SCOPE.md` §0–§2.2 及余节标题；`W5_M1_R49..R93.md` 各轮标题/结论摘要（R92、R93 全文）；前 29 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..29}_{VISUAL,MECH,DATA}_R141.md` 共 87 份的标题与最终判定（REVIEW29 VISUAL/MECH 全文）；`git show HEAD` 全 diff。
> 执行边界：只做官方 R49 双窗 fresh、仓外独立 scratch 探针双窗、真实 5-1 窗口逐 tick 状态/源码核对，以及必要 fresh Core/静态 gates。未跑 golden/selftest/validate-data/capability；未跑 HD/中文/全屏/1024×768/1920×1080/音频（runner `--mute`）；未跑 1-1..4-10 旧全量/旧探针；未跑 5-2..5-10。未跑者不计 PASS。

## 0. 结论（先给 lead）

**PASS（第三十轮视觉 / 坐标 / 宽屏席，本轮已执行范围）— 0 个新 FAIL；`REVIEW29-VIS-01`（FadeOut 源粒子冻结）由 R93 关闭。**

R93 的 source 粒子推进修复经独立源码对照、官方 `R49W5M1Probe` 双窗 fresh（各 **144 pass / 0 fail**）、仓外新探针双窗（各 **30 pass / 0 fail**）逐项复验成立：FadeOut 期间源粒子按 `PvzpParticle.cpp:635-673` 正常 `TimeValue=age/(duration−1)`、fields、`position+=velocity`、spin、`Age++`，只有 `Age≥Duration` 才 hold 在 `Duration−1`；渲染项 `alpha/scaleX/scaleY/X/Y/spin` 在 hit+1..48 与独立 source/GetRenderParams 模型逐值相符（最大差全为 0），hit+49 仍 live 但无 render item，hit+50 `Finished`/移除。R92 的 target 侧时间表（arm age1/fraction 1/49/target timeValue 0；hit+48 只剩 target 1/49；hit+50 删除，不再 hit+51）未被破坏。800×600 与 1280×720-Wide 的 5-1 真实 SNOW_PEA hit 所有数值逐值一致，仅呈现偏移（0 vs 133 px）与窗口不同。

| 本轮 fresh 检查（HEAD 5cdb7b3） | 结果 | 证据（相对 `D:/all/项目/DSH工作区/`） |
| --- | --- | --- |
| 官方 `R49W5M1Probe` 800×600（内置 solution build） | exit0；**144 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len1068 | `runs/w5rev30vis_r49_800/run.log:15,535,536,2243,2245,2413`；`build.log` 0 warning/0 error |
| 官方 `R49W5M1Probe` 1280×720 Wide（同构建 `-NoBuild`） | exit0；**144 pass / 0 fail**；同 VALUES/同 digest；visible=1066x600 window=(1280,720) | `runs/w5rev30vis_r49_1280/run.log:15,535,536,2243,2245,2413` |
| 仓外新探针 `W5Review30VisualProbe` 800×600 | exit0；**30 pass / 0 fail** | `work/runs/w5rev30vis_p800a/run.log:14,18-40,199-219` |
| 同探针 1280×720 Wide | exit0；**30 pass / 0 fail**；逐值同 800（仅窗口/root 偏移/截图路径行不同） | `work/runs/w5rev30vis_p1280a/run.log:14,199,215,219` |
| `dotnet test` Core 全 suite（fresh） | **1953 passed / 0 failed / 0 skipped**（18 s） | `work/w5-review30-visual-r141/core.log` |
| CoordinateGate / LevelIdGate（fresh） | PASS 202 files / PASS 183 files；exit0 | `work/w5-review30-visual-r141/gate-coordinate.log`、`gate-levelid.log` |
| **新 FAIL** | **0** | §1–§3 |

## 1. R93 修复独立复验

### 1.1 源与实现逐行对照（不是复述 R93 结论）

源 `PvzpParticle.cpp:635-673` `UpdateParticle`：
- `:637-645` 仅当 `mParticleAge >= mParticleDuration` 才走寿命分支：bit4 `PARTICLE_PARTICLE_LOOPS` → age=0；否则若 `mCrossFadeDuration > 0` → `mParticleAge = mParticleDuration - 1`（hold on last frame），否则 onDuration/删除。**跨渐变开始（mCrossFadeDuration>0）本身不会冻结粒子**。
- `:650` `mParticleTimeValue = age / (duration-1)`；`:651-652` 按当前 timeValue 更新 fields；`:653` `mPosition += mVelocity`；`:654-658` spin；`:660-668` animation；`:670` `mParticleAge++`；`:671` `mParticleLastTimeValue = mParticleTimeValue`。
- `:743-772` CrossFadeParticle：源粒子获 `mCrossFadeDuration=50`；target 在 `SpawnParticle` 末尾 `UpdateParticle`（`:468`）→ hit tick 即 age1；target duration 继承源 50（FadeOut `particleDuration` 为 constant default → `FloatTrackIsSet=false`，见 `Definition.h:180-183`、`PvzpParticle.cpp:174,182-191`）。
- `:916-945` `GetRenderParams(target)` 递归 source 并在 source 的**动态**渲染参数与 target 之间 `CrossFadeLerp`。本两套 shipped trail 的 FadeOut emitter 只 authored 了 `particleAlpha`/`crossFadeDuration`；`particleScale/Stretch/Spin/RGB` 等为 constant default（`IsSet=false`），故这些通道按 `CrossFadeLerp` 的 `!theToIsSet → theFrom` 回到 source 侧；实际被混合的只有 alpha。`DrawParticle:1030-1031` 不直接画 source。

项目 `src/Actors/ParticleEffects.cs`（HEAD）：
- `:617-664` `UpdateParticle`：`:619-631` 若 `CrossFadeTotal>0` 先检查 `CrossFadeAge>=CrossFadeTotal` → return false（target 删除 gate），再 `CrossFadeAge++`，然后**落到共享主体**；`:632-643` age 分支里新增 `else if (p.CrossFadeTotal > 0) p.Age = p.Duration - 1;`（源 637-642 的 hold 条件）；`:644` timeValue、`:646-653` fields+spin、`:648-649` position+=velocity、`:661-662` `Age++` / `LastTimeValue` 与源顺序一致。
- `:898-908` `FillRenderItems`：source alpha = 当前 `p.TimeValue` 的 ParticleAlpha；`fraction=Clamp(CrossFadeAge/49)`，`targetTimeValue=Clamp((CrossFadeAge-1)/49)`；`:918-938` scale（`*ScaleOverride`）、stretch、spin、XY 取当前 source 状态。
- `:955-996` `TriggerCrossFade`：`:985` arm `CrossFadeAge=1`（保持 R92）；hit tick 由 `LevelRuntime.Particles.cs:100-118,208-246` 的 `DetachedAtBattleTick` skip 保证 source 不 Step。
- 只有 `LevelRuntime.Particles.cs:108,208` 两处 `TriggerCrossFade("FadeOut")`（projectile trails）；`zamboni_smoke` 虽也有 FadeOut 定义但项目未调用 TriggerCrossFade，不属本轮可达路径。

### 1.2 官方 R49 双窗 fresh（HEAD 5cdb7b3，同构建）
- 800：`R49 SUMMARY ... pass=144 fail=0`（`run.log:2413`）；`R49 VALUES ... pass=91 fail=0 ... savedLevel=42 hasFlowerPot=True`（:535）；`R49 DIGEST battleHash=9C054AD5209480E2 battleLen=1068`（:536）。
- 1280-Wide：`pass=144 fail=0`（:2413），VALUES/DIGEST 同号同值（:535-536）；`:15` `visible=1066x600 window=(1280, 720)`；800 `:15` `visible=800x600 window=(800, 600)`。除 window/pixel-count/路径等呈现字段外，归一化后 R49 行无 gameplay 数值差异。
- **R93 SOURCE 双窗逐值同**（`:2245`）：`hitSnapCount=4 comparisons=192 sourceAgeAdvanced=True sourceMismatchTicks=0 firstN=-1 maxAlphaDiff=0 scaleMismatchTicks=0 maxScaleDiff=0 posMismatchTicks=0 maxPosDiff=0 countMismatch=False`。
- **R92 HIT 双窗逐值同**（`:2243`）：`hitTick=136 preHitUpdates=136 updatesAtHit=136 crossFadeAgeAtHit=1 hitAlphaOk=True preVis=4 hitVis=4 hitAlphaMin=0.5085304 crossFades=1 goneTick=186 removedAfterHit=50 updatesAtGone=186`。
- R88 SNOWPEA（`:2240`，双窗同）：`step=121 ... puffCenter=(109.6,278.7) puffZ=161 puffDurs=20/20 puffDrawn=11 puffMissing=0 ... trailDur=20 trailFollowCount=135 trailMaxUpdates=185 trailAgeAt20=0 trailGoneTick=186 trailUpdatesGone=186 trailFinished=True trailCrossFades=1`。
- 800 含 solution build：`build.log` 0 warnings / 0 errors（7.40 s）；1280 用同一构建 `-NoBuild`。

### 1.3 仓外新探针：纯态 6 场景（两套 shipped trail，多 seed、多 preStep）
探针仅在 `work/w5-review30-visual-r141/scratchproj`（HEAD src 哈希复核一致，仅额外加入本席 `W5Review30VisualProbe.cs/.tscn`；不改主仓）编译运行。oracle 直接按 `PvzpParticle.cpp:635-673` 写出：每 tick 比较项目真实 `Age/Duration/TimeValue/LastTimeValue/X/Y/VX/VY/Spin` 与独立模型；渲染项比较 `alpha = srcAlpha(tv) + (fadeAlpha(n/49) − srcAlpha(tv))·min(1,(n+1)/49)`、`scaleX = srcScale(tv)·ScaleOverride`、`scaleY = scaleX·srcStretch(tv)`、`X/Y=model`、`SpinRadians=model.Spin`。两窗日志逐值同（§1.4）。

| # | trail | seed | preSteps | 粒子数 | a0 | 结果 |
| --- | --- | --- | ---: | ---: | --- | --- |
| P1 | snowpea_trail | 0x30A1 | 14 | 2 | [10,5] | 3 项全 PASS；alphaTicks/scaleTicks/posTicks/spinTicks=0；maxAlphaDiff/maxScaleDiff/maxPosDiff/maxSpinDiff=0 |
| P2 | puff_shroom_trail | 0x30A2 | 14 | 2 | [10,5] | 同上全 0/PASS |
| P3 | snowpea_trail | 0x30A3 | 17 | 3 | [13,8,3] | 同上全 0/PASS（粒子在 fade 中越过 duration → 覆盖 hold 分支） |
| P4 | puff_shroom_trail | 0x30A4 | 17 | 3 | [13,8,3] | 同上全 0/PASS（hold 分支） |
| P5 | snowpea_trail | 0x30A5 | 5 | 1 | [1] | 同上全 0/PASS（年轻粒子，不触 hold） |
| P6 | puff_shroom_trail | 0x30A6 | 10 | 2 | [6,1] | 同上全 0/PASS（未触 hold） |

每场景逐项：arm `Updates` 不变、`CrossFadeAge=1`/`CrossFadeTotal=50`、source `Age/TimeValue/X/Y` 不变、arm alpha 公式最大差 **0**；hit+1..49 源状态 `particleStateMismatches=0 tvTicks=0 maxTvDiff=0 countOk/liveOk/updatesSeq/cfaSeq/notFinished=True`；hit+1..48 render `alphaTicks=scaleTicks=posTicks=spinTicks=0`，`maxAlphaDiff=maxScaleDiff=maxPosDiff=maxSpinDiff=0`；hit+48 render alpha 逐粒子=target `1/49`；hit+49 `live=pre` 但 render items 0 且未 Finished；hit+50 `Finished=True Updates=pre+50 live=0`。证据：`work/runs/w5rev30vis_p800a/run.log:18-40`（800）与 `.../p1280a/run.log` 同号（逐值同）。

### 1.4 真实 fresh 5-1 SNOW_PEA hit（800×600 与 1280×720-Wide）
Boot：真实 `LevelScene.tscn` + 新 profile（无 FLOWER_POT）→ 真实 Intro→Chooser→Battle；chosen=`SNOW_PEA,PEASHOOTER,CABBAGE_PULT,CHOMPER,SPIKEWEED,WALL_NUT`；真实 `TryPlant` 到预置盆 (0,1)（`RoofFlowerPotsPlaced=25`），真实 `Z_01` row1 x=300；`rt.Step()` + `Actor.SyncVisualFrame()`。
- 首发：`step=134 id=1 proj=(104.93,265.700012) trail=True updates=1`（run.log:198）。命中：`step=57 preHitUpdates=58 updatesAtHit=58 preHitCfa=0 cfaAtHit=1 fadesDelta=1 hits=1 preLive=4 hitLive=4 ... ages=[9,19,14,4]`（:199）。hit tick source 状态与 hit 前相同（`hitStateSame=True`），`hitAlphaDiff=0`（:200）；target age1/fraction1/49 生效。
- hit+1..49 逐 tick：`particleStateMismatches=0 tvTicks=0 maxTvDiff=0`（:217）；hit+1..48 渲染 `alphaTicks=scaleTicks=posTicks=spinTicks=0 maxAlphaDiff=maxScaleDiff=maxPosDiff=maxSpinDiff=0`（:218）。
- hit+10 实测（两窗逐值同，`run.log:215`）：i0 `a0=9 tv=0.947368443 A=0.264984012 S=0.0781444311 xy=(300.031006,281.824158)`；i1 `a0=19 tv=1 A=0.178675547 S=0`；i2 `a0=14 tv=1 A=0.178675547 S=0`；i3 `a0=4 tv=0.684210539 A=0.623870373 S=0.813847423 xy=(313.323883,287.556702)`。与独立 source 模型 max diff 0。
- 时间表（:216）：`removedAfter=50 updAtGone=108 expected=108 finAtGone=True liveAtGone=0 updatesSeq=True cfaSeq=True notFinished=True countOk=True liveOk=True n48target=True n49empty=True`。即 hit+1..49 `Updates=pre+k`/`CrossFadeAge=k+1`/未 Finished/数量不变；hit+48 只剩 target 1/49；hit+49 live 但不可见；hit+50 移除且 Finished，无 hit+51。
- 双窗：800 `window=800x600 visible=800x600 offset=(0,0)`，scene root X=0；1280 `window=1280x720 visible=1066x600 offset=(133,0)`，scene root X=133（仅呈现偏移）。除 window-state/S 行、C0 rootX 和截图路径等呈现字段外，两份 `R30V` 数值行逐行相同（含 hit step=57/preUpdates=58、ages、A/S/xy、各 max diff=0）。
- 截图（只作真窗佐证，判定以逐 tick 数值+源码为据）：已实际查看 1280 `w5rev30vis_p1280a_hit_plus10.png`（1193358 B，1280×720，SHA256 前16 `D98E422CFD43BA27`）：屋顶 5-1 真窗、5 行花盆、Z_01 row1 被命中、命中枪口一带雪晶仍在绘制。800/1280 各有 `hit_tick/hit_plus10/hit_plus48`。

### 1.5 其他 fresh 门禁
- `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --nologo`：**1953 通过 / 0 失败 / 0 跳过**（18 s，含 R93 新 test `World5M1R87Tests.cs:499`）。
- `pwsh tools\fidelity\CoordinateGate.ps1`：`COORDINATE GATE PASS ... 202 files scanned`，exit0；`LevelIdGate.ps1`：`LEVEL-ID GATE PASS ... 183 files scanned`，exit0。
- 本席未跑 golden/selftest/validate-data/capability（不把历史结果或他席结果写成自身 PASS）。

## 2. 新方法 / 边界注记（0 个新 FAIL 的证据说明）

按 FIDELITY_GATES §0.6，本轮相对 REVIEW29 换了方法，而不是复跑上轮结论：
1. **oracle 独立重写**：按 `PvzpParticle.cpp:635-673` 从源伪代码重写 `SourceStep`（不从 R93 Core test/author probe 抄常量），项目真实状态逐字段比较，非仅 alpha。
2. **覆盖面加宽**：两份 shipped trail × 6 场景（新 seed 0x30A1..0x30A6；preSteps 5/10/14/17，既覆盖年轻粒子不触 hold，也覆盖 fade 中越过 duration 触 hold 的粒子；粒子数 1–3）；author Core 只测了 seed0x9301/pre14 两定义。
3. **比较维度加宽**：除 alpha 外比较 `ScaleX/ScaleY(stretch)/X/Y/SpinRadians`，以及内部 `VX/VY/LastTimeValue/Age/TimeValue`；author probe 只列 alpha/scale/pos。
4. **真实 5-1 全链双窗 fresh**：真实 Intro→Chooser→Battle、真实卡/真盆/Z_01，`rt.Step` 逐 tick 比对 hit+1..49；并 fresh 跑官方 R49 双窗、Core 全 suite、两个静态 gate。

边界注记（**非 FAIL**，无可观察差异）：
- hit+49 源 `mParticleAge=50` 时 source 的 `aFraction=50/49>1`，会把 alpha 外推为负再由 `DrawParticle` 的 `aColor.mAlpha>0` 丢弃；项目把 fraction clamp 到 1 → alpha=0 → `FillRenderItems` 丢项。两者该 tick 都**不绘制**、对象都仍 live；hit+50 都消失。项目 `alpha<=0.001f` 的过滤与源 8-bit alpha 取整在边界 tick 同结论。
- hit+50 源在 target 删除前还会对 source 执行一次 `UpdateParticle`（随后 target DeleteParticle 递归删 source）；项目在同 tick 的 gate 删除。该 tick 两者均无 render item、`Updates=pre+50` 且 `Finished`；没有可观察像素/时长差。
- 本两套 trail 的 FadeOut emitter 只有 alpha 与 crossFadeDuration 是 authored 的 track（其余常数 default）；若未来给 FadeOut authored scale/stretch/spin/RGB，则 `FillRenderItems` 目前只混 alpha 的简化会需要扩展。本轮 shipped 数据/可达路径不存在此差异，不计 FAIL。
- `zamboni_smoke` 旧数据也有 FadeOut，但项目当前没有调用 `TriggerCrossFade("FadeOut")`（仅两处 projectile trail），不属 5-1 可达范围，未计 PASS/FAIL。

## 3. 覆盖边界 / 未验证（不得算 PASS）
- 未跑 golden、selftest、validate-data、capability、旧 1-1..4-10 全量/旧探针（按用户新范围以及本席视觉只读席边界不重扫）；未跑 HD=true、全屏、中文、1024×768、1920×1080、其它窗口、录屏、像素 alpha 差分、音频听感（`--mute`）。
- 未跑 5-2..5-10/Boss/5-5 Blitz；本轮只覆盖 5-1/W5-M1 与 R93 近期改动。
- 未做真实 Puff 夜窗 hit：`puff_shroom_trail` 由两份纯态场景（P2/P4/P6，两窗）覆盖 shipped 定义；真实 hit 用 5-1 SNOW_PEA。两者共用同一 `UpdateParticle` fade 分支与同一 `CrossFadeTotal=50` 数据。
- 未对 `ParticleEffects.cs` 之外文件做新源码审计（HEAD 相对 R92 仅 ParticleEffects/R49 probe/Core test/docs diff；R93 未改其它 production）；未重跑 author 的 nightly/其它长期探针。
- 未构造 `owner is null` 的独立 runtime 路径；但该路径与 hit 路径共用 `TriggerCrossFade`/`Step` 同一 fade 分支，纯态逐 tick 已覆盖。

## 4. 复现命令与证据索引

```powershell
# 官方 R49 双窗（800 含 solution build；1280 same build -NoBuild）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev30vis_r49_800  -Locale en -Resolution 800x600  -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev30vis_r49_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800 -NoBuild
# 仓外新探针双窗（p800a 负责 scratch build；p1280a -NoBuild）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review30-visual-r141\run-scratch.ps1 -Tag w5rev30vis_p800a  -Locale en -Resolution 800x600  -Scene res://src/Dev/W5Review30VisualProbe.tscn -TimeoutSec 900
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review30-visual-r141\run-scratch.ps1 -Tag w5rev30vis_p1280a -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review30VisualProbe.tscn -TimeoutSec 900 -NoBuild
# 必要 fresh 门禁
cd D:\all\项目\PVZGodotZP; dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --nologo
pwsh tools\fidelity\CoordinateGate.ps1; pwsh tools\fidelity\LevelIdGate.ps1
```

| 证据 | 路径 / 行 / SHA256（相对 D:/all/项目/DSH工作区/） |
| --- | --- |
| 官方 R49 800 log | `runs/w5rev30vis_r49_800/run.log` SHA256 `DAF57179DE56F6C12DD8391FEB07DC6F23BC8B0A9BA07C30AE7BCE43842EC5E9`（429030 B）；window :15、VALUES :535、DIGEST :536、R88 :2240、R92 :2243、R93 :2245、SUMMARY :2413 |
| 官方 R49 1280 Wide log | `runs/w5rev30vis_r49_1280/run.log` SHA256 `954C31F6AB52E958D8284CF19D8087E9E7AF8D5312D56ED50F96FF6B3607BC9F`（429043 B）；:15 visible=1066x600；:535/:536/:2243/:2245/:2413 同号同值 |
| 官方 build | `runs/w5rev30vis_r49_800/build.log` SHA256 `BC1B93D7A43F9264DFA058FA54412813551074F9CCB947913E4B7161DECEBE6E`；0 warning/0 error |
| 新探针 800 log | `work/runs/w5rev30vis_p800a/run.log` SHA256 `9C4148C7557A953E39FB953FA91DAC98970CD432C4C119757DC4D7C71A9B5CC6`（47030 B）；纯态 :18-40、C2 :200、C3 :216、C4 :217、C5 :218、SUMMARY :219 |
| 新探针 1280 Wide log | `work/runs/w5rev30vis_p1280a/run.log` SHA256 `13166DBE939D54FE523C81398673BE5E513D2EC360CBFD9624E65A2ED4E4ECB5`（47095 B）；:14 window-state、:199 hit、:215 hit+10、:219 SUMMARY；数值同 800 |
| 新探针源码 | `work/w5-review30-visual-r141/scratchproj/src/Dev/W5Review30VisualProbe.cs` SHA256 `16058566675005EB2F6F5899389D35848A67E79A439F650E7F43203F01E4F167`（34758 B）；`.tscn` SHA256 `AEF54E8EBA5C44967435FC78C9F49AD75163B1AB17B65C9CBE31FDAF590B9AC2` |
| 探针 runner / Core / gates | `work/w5-review30-visual-r141/run-scratch.ps1` SHA256 `C5D71C68F90C0EE119BD6471E085B683CF8ECBAFCAF087DBF72A2C03F3C8F2CB`；`core.log` SHA256 `AD0AEF489C3E6C779EE099FEB6DEC95814C9569B29055842226EE89873DF58CA`；`gate-coordinate.log` `B1638EA01B1B7AE7774A35199E1EEA4700FF82AF04FAFB79C387D580CF72D5E5`；`gate-levelid.log` `75864C825064C5E9BF05919AB72D26C607F175345795538CB713008B790CA1A7` |
| 新探针 800 截图 | `work/runs/w5rev30vis_p800a/w5rev30vis_p800a_hit_tick.png`（643569 B，SHA16 `2FAF9BA4631ADE5E`）、`_hit_plus10.png`（643535 B，`B269FC6DE2EBED67`）、`_hit_plus48.png`（642252 B，`B3EF688F7B22336B`） |
| 新探针 1280 截图 | `work/runs/w5rev30vis_p1280a/w5rev30vis_p1280a_hit_tick.png`（1193429 B，`783967EB5871EA16`）、`_hit_plus10.png`（1193358 B，`D98E422CFD43BA27`，已实看）、`_hit_plus48.png`（1191277 B，`DE50213C3EF98C97`） |
| 原版关键行 | `PvzpLib/PvzpParticle.cpp:637-645(hold/delete),650-653(tv/fields/pos),654-668(spin/animation),670-671(age++/last),743-772(CrossFadeParticle),788-842(Update),916-945(GetRenderParams blend),1030-1031(跨渐变 source 不画),1047-1053(无图时取 source 图)`；`PvzpLib/PvzpParticle.cpp:174,182-191` 与 `PvzpLib/Definition.h:180-183`（constant default 不算 IsSet） |
| 项目关键行 | `src/Actors/ParticleEffects.cs:617-664(628-630 gate,632-643 hold,644 tv,646-653 fields+spin,661-662 age++/last),874-941(898-908 blend,918-938 scale),955-996(985 arm age1)`；`src/Level/LevelRuntime.Particles.cs:100-118,208-246`；`tests/PVZGodotZP.Core.Tests/World5M1R87Tests.cs:466-546(499 R93 test)`；`src/Dev/R49W5M1Probe.cs:194-205,2435`；`git show HEAD -- src/Actors/ParticleEffects.cs`（+10/−15 行） |
| 数据 | `src/Data/GameData/particles.json` `snowpea_trail` / `puff_shroom_trail`：主 emitter flags41、systemDuration20、particleDuration20、spawnRate20、ParticleAlpha 1→0.4..0.8→0、FIELD_ACCELERATION y5、FIELD_POSITION x0→20、ParticleScale 0.3→1→0；FadeOut crossFadeDuration50、ParticleAlpha 1→0 linear、其余 track constant default |

**最终判定（第三十轮视觉 / 坐标 / 宽屏席，审定 HEAD 5cdb7b3）：PASS（本轮已执行范围）— 0 个新 FAIL；`REVIEW29-VIS-01` 已关闭。** 依据：官方 R49 双窗各 144/0（同 VALUES 91/0、同 digest `9C054AD5209480E2` len1068、同 R93 SOURCE/R92 HIT/R88 数值）；仓外独立探针双窗各 30/0（两份 shipped trail × 6 个 seed/preStep 纯态场景、真实 5-1 SNOW_PEA hit 全 49 个 fade tick），alpha/scaleX/scaleY/X/Y/spin 及粒子 Age/TimeValue/VX/VY/LastTimeValue 对独立源模型最大差全 0；hit+49 live/不可见、hit+50 Finished/移除，R92 target 时间表保持；800/1280-Wide 全数值逐值同。Core fresh 1953/0、CoordinateGate PASS 202、LevelIdGate PASS 183；未跑项如实列于 §3，不计 PASS。
