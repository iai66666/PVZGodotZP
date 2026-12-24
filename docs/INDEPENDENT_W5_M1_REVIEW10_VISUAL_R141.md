# W5 M1 第十轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review10-visual`（独立只读；未参与 R49–R66 制作，也未参与前九轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review10`。
> 项目：`D:\all\项目\PVZGodotZP`；`HEAD=7a9361ffb9448eae6d3e9f29bee0bb74f6d78899`（7a9361f，第九轮三审文档提交）。开工 `git status --short` 为空；本席未改 production/test、未 commit，仓库内唯一新增为本文档。
> 原版：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`。runner：lead 指定的 `work\r142-chooser-rerun.ps1`；扩展探针的隔离 runner 为本次新建的 `work\r142-review10-visual-scratch.ps1`（只改 project 指向本轮 scratch 副本）。
> 环境：Windows 真实窗口（非 headless）、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP 与 profile、seed=20261213、en、800×600 与 1280×720 `-Wide`（可见 1066×600）、无 HD、非全屏。
> 已读：FIDELITY_GATES、USER_BUG_LEDGER（§1/A/F/V0–V9 重点）、WORLD5_SCOPE、W5_M1_R49/R50/R52/R54/R56/R58/R60/R62/R64/R66；前九轮 VISUAL 全文，MECH/DATA 18 份的结论、FAIL 与复核项。并实读本轮所用 R66 代码。

## 0. 结论（先给 lead）

**PASS（第十轮视觉 / 坐标 / 宽屏席位：0 个新 FAIL；第九轮未执行的扩展探针已补齐，并在 800×600 / 1280×720 双窗通过）。**

R66 之后到 HEAD 只有 3 份第九轮审阅文档（`git diff --stat f466c9b..HEAD` = 3 files, +318 lines），产品源码未再改。本轮 fresh：主仓 `R49W5M1Probe` 双窗各 **92 pass / 0 fail**；第九轮已写但因 scratch `.tscn` 字面量 `\n` 而未能启动的 `W5Review9VisualProbe`，本轮在仓库外 scratch 副本中只把该 scene 文件重写为合法多行 `gd_scene` 后，双窗各 **44 pass / 0 fail**（77 行 R9V 输出；双窗除 tag/路径/可见尺寸/像素计数外逐字同值）。该扩展覆盖了上一轮未跑成的 **AtBottom warm / pre-chilled / warm→chilled 299 tick、Diving warm/chilled 多圈、cargo `anim_raise` ONCE_AND_HOLD clamp、preview CUTSCENE 400 tick、R64 mixed k=1..63**，给出 0 bit / 0 frame mismatch。另新跑独立 Python IEEE-754 float32 oracle 复核关键边界值与位型，和实窗日志一致。

**证据强度边界**：额外路径的 PASS 来自本席本轮 fresh 的双窗真窗 scratch 运行（不是转述上一轮模型预期），并独立核了其 oracle 数值；主链 PASS 来自本轮 fresh R49 双窗、真实截图与静态门禁。**未**重跑 Core / validate-data / selftest / golden（他席范围）；未验 5-2..5-10、HD/中文/全屏、听感与完整自然通关（见 §5）。

## 1. 本轮 fresh 实跑基线

| 检查 | 实测 | 证据 |
| --- | --- | --- |
| 主仓构建 + `R49W5M1Probe` 800×600 | exit0；build 0 error / 216 warnings（完整输出，`build.log`）；**92 pass / 0 fail**；VALUES pass81 fail0；window visible=800×600 window=(800,600)；digest `9C054AD5209480E2` len=1068 | `runs\w5rev10vis_800\run.log:15,257,503,504,687`；26 png |
| 同探针 1280×720 `-Wide -NoBuild` | exit0；**92 pass / 0 fail**；VALUES 同字段同值；window visible=1066×600 window=(1280,720)；同 digest | `runs\w5rev10vis_1280\run.log:15,257,503,504,687`；26 png |
| 双窗 R49 值对照 | 以 `^R49 ` 过滤各 96 行；35 行不同，全部是 capture 路径 / tag / visible 或像素 A/B 计数；**non-pixel value diff = 0** | 本会话 PowerShell 对照；`run.log` 两目录 |
| 仓库外扩展 `W5Review9VisualProbe` 800×600（含 build） | exit0；scratch build 0 error / 217 warnings；**44 pass / 0 fail**；77 行 R9V；elapsedMs=23480；14 png | `runs\w5rev10vis_p800\run.log:508`（SUMMARY）；`build.log` |
| 同扩展 1280×720 `-Wide -NoBuild` | exit0；**44 pass / 0 fail**；77 行 R9V；elapsedMs=11685；14 png | `runs\w5rev10vis_p1280\run.log:508`；同目录 png |
| 双窗 R9V 对照 | 各 77 行；22 行不同 = 15 条 capture/tag 路径 + 1 条 visible size + 6 条像素 A/B（3 组 OBS/PASS）；**全部非像素数值/位型/层级/cursor 值逐字相同** | 本会话 PowerShell 对照 |
| 静态门禁（主仓 fresh） | `CoordinateGate.ps1` **PASS 202 files**；`LevelIdGate.ps1` **PASS 183 files**；收尾前 `git status --short` 为空 | 本会话命令输出 |
| 独立 Python float32 oracle | `loop_oracle.py` → `loop_oracle.out`：Diving warm wraps [38,76,113,151,188,226]；chilled [76,151]；prechilled T0 0x3F018937、+249 0x3F7FFFD5；preview T1 0x3CDA740D；warm T0 0x3F03126F、after-chill +248 0x3F7FFFD7；cargo t36 0x3F7F365E、t37 0x3F800000 | `work\w5-review10-visual-r141\loop_oracle.py,.out` |

`R49 VALUES ... pass=81 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`（双窗逐字段同）。主仓 800 stderr 只有既有 `FinalWave`/`Rake` “no animations found, adding anim_all” warning；scratch 运行也只见这两类（各 2 次）；无 fallback texture / 无脚本异常。

## 2. 第九轮未跑扩展：本轮补齐（双窗 PASS）

### 2.1 scratch 来源与上一轮 harness 错误的修复（仅 scratch）

- 把 `work\w5-review9-visual-r141\scratchproj` 整树复制到 `work\w5-review10-visual-r141\scratchproj`（15002 files / 791,472,111 bytes）。对比主仓 `src`：排除 `bin/obj` 与新增 probe 后 **1309 files 全部 SHA-256 相同，0 diff / 0 missing / 0 main-only**；仅 `src\Core\bin`、`src\Core\obj` 14 个既有构建产物不同（构建会重建）。
- 上一轮失败根因是 scratch-only `W5Review9VisualProbe.tscn` 首行把换行写成了字面量 `\n`（205 B，Godot 报 `Unexpected end of file`），不是产品问题。本轮在**本轮副本**重写为合法 6 行 `gd_scene`（`load_steps=2`、`ext_resource`、`node name="W5Review9VisualProbe" type="Node2D"`）；probe 源码未改（SHA-256 `DAD0D15B…BC06`，与第九轮副本一致），新 `.tscn` SHA-256 `C14B24DF…B3AC`。第九轮 scratch 原件未动。
- runner：`work\r142-review10-visual-scratch.ps1` 为第九轮 visual scratch runner 的副本，唯一语义改动是 `$project = ...\w5-review10-visual-r141\scratchproj`；其余隔离 APPDATA/profile、窗口、`--mute` 与 lead runner 同口径。
- 两张窗口的 build/launch：800 含 build（exit0，0 error / 217 warnings），1280 `-NoBuild`；两窗日志末 `exit=0`。

### 2.2 R66 REANIM_LOOP wrap / ONCE clamp 的扩展路径（800 与 1280 同值）

| 路径（本轮首次真窗覆盖） | 实测 | 日志（800；1280 同行号同值） |
| --- | --- | --- |
| AtBottom warm idle，T0 后 299 tick | entry 0x3F03126F (.512)；`bitMismatches=0 frameMismatches=0`；**t124 p=1.7881393e-6=0x35F00000 / cursor 0 / frame0**；t123=.9880018 f18，t125=.01200179 f0，t299=.1000035 0x3DCCCEA6 f1；timer 到 1 仍在 phase6 | `run.log:391-392` |
| pre-chilled landing（T0 产生即 chilled） | applied=True，beforeLandingChilled=1000，**entry=.506 0x3F018937**，entryChilled=700；299 tick **0 bit / 0 frame mismatch**；**t249=0x3F7FFFD5 / 实际 CurrentGlobalFrame 18**，t250=0x3BC48600；endChilled=700 timer=1 phase6 | `run.log:395-396` |
| warm T0 后真实 `bridge.ApplyChillToActor(1000,.4)` | applied=True，entry 0x3F03126F；299 tick **0 bit / 0 frame mismatch**；**t248=0x3F7FFFD7 / 实际 frame18**，t249=0x3BC48700；endChilled=701 | `run.log:401-402` |
| Diving 无 cargo warm `anim_drop`（24/9），250 tick | 0 bit / 0 frame；wraps **38,76,113,151,188,226**；first 0x3CDA740D；end phase5 alt1000 | `run.log:405-406` |
| Diving 无 cargo chilled（12/9），180 tick | applied=True；0 bit / 0 frame；wraps **76,151**；first 0x3C5A740D；end phase4 alt1560 ChilledTicks=820 | `run.log:410-411` |
| cargo Diving `anim_raise` ONCE_AND_HOLD（36/13），55 tick | 真实 `BungeeDropZombie` relation=60；0 bit / 0 frame；wrapCount=0；**t36=0x3F7F365E，t37..t55=0x3F800000**（到 1 即 clamp 并保持 19 tick）；phase4 alt2560 | `run.log:415-416` |
| preview CUTSCENE `anim_drop`，400 tick（ActorSimulation.Step 真实预览路径） | isPreview=True；phase 10→10；0 bit / 0 frame；wraps **38,76,113,151,188,226,263,301,338,376**（10 圈）；first 0x3CDA740D；endChilled=0 | `run.log:419-420` |
| R64 mixed warm→chilled Grabbing k=1..63 | **steps 63/63、bits 63/63、cursor/speed 63/63**；k49..63=76,76,75,71,66,64,63；entry 0x3C83126E；exit Rising 0x3C62DAFA | `run.log:506-507` |

对应只读代码仍是 R66 的 `BungeeComponent.cs:55-71`（`AdvanceLoopAnim` 的 `while (p>=1f) p-=1f`、`AdvanceOnceAnim` 的 `>=1 → 1f`）与 `PlantZombieActors.cs:2764-2799`（LOOP 直接用已约简的 float、ONCE clamp 到 1）；`ActorInstance.cs:117-130` progress 为 float、`BungeeAnimElapsed=0` 清 progress。`Reanimator.cpp:433-446,459-463` 的源 add→while subtract / ONCE clamp 与这些数值一致。

### 2.3 同一扩展里上一轮已写的新角度（本轮首度双窗跑出，亦全 PASS）

- 真实 `IceBlastComponent.HitIceTrap`：Diving/chilling-only（`ChilledTicks=2000, IceTrap=0, hp 450→450`，alt3032→2968，8 tick 每 tick +.01333，`Body.Speed=1`）；AtBottom（`hp 450→430, IceTrap 565, Chilled 2000`，6 个冻结 tick cursor 恒 .512 / elapsed0 / timer300 / blend counters 3,2,1,0,0,0；解冻 tick .518 / speed1 / timer299）；Grabbing（chilled 2000、IceTrap0、hp不变；.016→.024→.032，仍 phase7）。`run.log:363-370`；对应 PASS 364/367/370。
- 七相位 `CanBeFrozen=[4:False,5:False,6:True,7:False,8:False,9:False,10:False]`，七相位 `CanBeChilled` 全 True（`:373`）。
- **真实 Snow Pea 实弹**命中 AtBottom Bungee：planted=true、guard=167、hp450→430、ChilledTicks=1000、phase6、`Body.Speed 2→1`；命中后 6 tick progress 每 tick +.006，norms .510→.540，`cursorMatchesProgress=True`（`:379-380`）。随后清理真实 Snow Pea 与目标：`shovelKilled=True`、livePlants=25、`bt=381`（`:383`）。
- 冻结 blend/层级/预览等新老 checkpoint 也在 44 条中：如 R60 row0 chain eff `stage -20 < caustic -19 < ... < grave0 -5 < groundShadow -4 < bungeeShadow -3 < bungeeInitial root -2 < plant 5`；像素 A/B 1557/2238、902/1325、6496/9361 双窗均 >0（`run.log:169,175,342,348`）；warm T0 .512 counter4 timer300（`:351`）、R62 chilled AtBottom / Grabbing（`:353,357`）。

## 3. 全视觉主链 fresh 复核（R49 双窗仍 PASS，无回归）

以下均来自本轮 fresh `runs\w5rev10vis_800\run.log`；1280 同字段同值（除像素数/visible）：

- **层序/阴影**：`:181` chooser preview Bungee row0 shadow eff-3 > Stage -20、body eff12 > shadow，A/B 1557 px（1280 2238）；`:184` preview body A/B 3410 px（1280 4923）；`:283` AtBottom alt0：`initZ=193 bungeeShadowLayerZ=192 normalRowLayerZ=191 graveZ=190 plantZ=200 itemScale=1.5`（BungeeShadow192 < root193 < plant200，均高于 Stage）；`:682` battle row0 Z_01 shadow eff-4 / actor eff15 / A/B 1058；`:686` row0 initial Bungee body rootEff -2 / stage -20 / plant 5 / A/B 6496（1280 9361）；`:343,351,352` initial 层 hit196/effect197 < plant200/target254 仍过。
- **被举植物 / ARMS / 纸靶 / 影子**：`:286` 真实 AtBottom→Grabbing→Rising，`state=2 notGround=True phase=8 alt=144`、held delta −144==expected；`:290` 空目标 Grabbing `flag=False z=193`、targetAbs254；`:334,340` Grabbing hit/thaw 253 > root250/ARMS252 且 < target254；`:465` Bungee altitude shadow `itemX=state.X−7`、Y+92、scale 0.1→1.5；`:456-458` sky drop 2 carriers / cargo / cord / target hidden / ARMS。
- **Bungee 动画/寒冻门**：`:293` blend T0 4/.512、冻结 counters [3,2,1,0,0,0]、thaw .524；`:295` chilled AtBottom norms .518→.560 每 tick .006、Body.Speed 1.0、timer300→292；`:296` chilled Grabbing entry .008→.040、125 tick 转 Rising、raiseSpeed1.5、CanBeFrozen false / CanBeChilled true / IceTrap0；`:305` real-bridge mixed k=49..63 =76,76,75,71,66,64,63；`:309` R66 warm & chilled 299-tick逐tick bits/帧全等。
- **预览 / 坐标 / 宽屏**：`:105` 9 slots（8 普通 + Bungee 固定 (950,50) row0），无 roof 禁用 (0,0)，唯一 row4 `(2,4)@940,406`；`:106` post-preview hash `F5348FD0556E3620`、nextSky591；`:107` 真实 preview CUTSCENE 676 samples / distinctAlts73 / min0 max80 / curveOk / anim_drop；`:253-256` 25 preplaced pots、真实 battle、SkySunCountdown590；`:274` Cabbage 真 30×27 非 fallback；`:480-501` FLOWER_POT seed packet→Won→Level42→hasFlowerPot=True / AdventureFinished false→AwardScreen；`:655,674` RoofCleaner owned 5 个真实 RoofCleaner reanim 节点、触发 frame3.733。
- **坐标门禁**：CoordinateGate 202 / LevelIdGate 183 PASS；宽屏仅可见 1066×600 / 窗 1280×720，所有世界值两窗同；没有新的屏幕像素逻辑。

## 4. 新 FAIL / 新方法

- **新 FAIL：无。** 本轮换了的方法：①把第九轮遗留的独立 scratch 扩展真正首次双窗跑出（此前只有模型预期，不能算 PASS）；②独立 Python float32 add→while subtract oracle 复核边界位型；③双窗全 R9V/R49 值行机器对比（区分允许差异的 pixel/path 与不允许差异的数值）；④fresh 静态门禁与 fresh 截图观感复核（chooser/25盆/Cabbage flight/held plant/cargo+target/Snow Pea chilled/loop 边界/奖励）。
- 没有发现新的层级、坐标、阴影、贴图 fallback、宽屏偏移、动画位型或状态门失败；此前轮次的所有视觉项在本轮 fresh 日志与截图中保持通过（见 §3）。

## 5. 范围、诚实残余与未做

- 本席只负责 W5-M1 **5-1** 的视觉 / 坐标 / 宽屏。未验 5-2..5-10、5-5 BungeeBlitz、5-7 Umbrella、5-10 Boss；未做 HD/中文/全屏切换实跑；未做音频听感；未重跑 Core / validate-data / selftest / golden（其他席位负责，本报告不冒认）。
- 未做的视觉边界：5-1 整个 intro 镜头曲线未逐像素对原版、Game Over 画面未实拍、完整自然通关（无状态注入）未由本席独立跑、RoofCleaner `DrawCachedMower` cache 像素同一性仍是前轮已披露的既有残余。`HitOuchy` 等 5-7 Umbrella 路径不在 5-1 范围，未作为本席 PASS 依据。
- 状态注入口径与上轮相同：Diving alt=8 一 Step 自然落 AtBottom、StateTimer=0 提前抓取、Spawn 后设置合法 phase/altitude 以缩短等待；真实场景/真实 `rt.Step`、生产组件/真实 reanim Body；没有改产品文件，没有伪造缓存值。Snow Pea 为真实种植+真实弹道。
- 构建 log 有 216/217 warnings（完整构建输出量级，非本席判定门）；0 error。没有把“warning 少”当 PASS；本席依据是实际断言/日志。
- 仓库仅新增本文档（写前 `git status --short` 为空）；scratch、runner、oracle、日志、截图均在仓库外 `D:\all\项目\DSH工作区\...`。

## 6. 复现与证据索引

**复现命令（本轮实际执行）**
```powershell
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev10vis_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev10vis_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review10-visual-scratch.ps1 -Tag w5rev10vis_p800 -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review9VisualProbe.tscn -TimeoutSec 900
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review10-visual-scratch.ps1 -Tag w5rev10vis_p1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review9VisualProbe.tscn -TimeoutSec 900 -NoBuild
python D:\all\项目\DSH工作区\work\w5-review10-visual-r141\loop_oracle.py
pwsh -NoProfile -File D:\all\项目\PVZGodotZP\tools\fidelity\CoordinateGate.ps1
pwsh -NoProfile -File D:\all\项目\PVZGodotZP\tools\fidelity\LevelIdGate.ps1
```

- **主仓 fresh 证据**：`D:\all\项目\DSH工作区\runs\w5rev10vis_800\run.log`、`...\runs\w5rev10vis_1280\run.log`（各 92/0；VALUES :503 / DIGEST :504 / SUMMARY :687；26 png/窗，文件名前缀 `w5rev10vis_{800,1280}_`）。`build.log` 显示 0 error。
- **扩展 fresh 证据**：`D:\all\项目\DSH工作区\runs\w5rev10vis_p800\run.log`、`D:\all\项目\DSH工作区\runs\w5rev10vis_p1280\run.log`（各 44/0，SUMMARY :508；77 行 R9V；各 14 png，前缀 `w5rev10vis_p{800,1280}_`，含 `chooser_base`、`chooser_bungee_shadow_on/off`、`row0_z01_shadow_on/off`、`row0_bungee_atbottom_on/off`、`chilled_atbottom`、`snowpea_hit_chilled_bungee`、`idle_loop_tick_123..126`）。
- **扩展 scratch**：`work\w5-review10-visual-r141\scratchproj\src\Dev\W5Review9VisualProbe.cs`（沿用第九轮 62,308 B 源码；sha256 `DAD0D15B1431F15F7D3B338A900CAB7EE9C84CD84CF455EA66CA87332A21BC06`）与 `.tscn`（本轮仅修换行；sha `C14B24DFA5FDFFAA006B486233A73F219F2C85BA6A79DD7324185B5B1635B3AC`）。
- **runner/oracle**：`work\r142-review10-visual-scratch.ps1`；`work\w5-review10-visual-r141\loop_oracle.py`、`.out`。
- **关键源码行（HEAD）**：`src\Actors\BungeeComponent.cs:48-71,235-311`；`src\Actors\ActorInstance.cs:117-130`；`src\Presentation\Actors\PlantZombieActors.cs:2755-2833`；原版 `PvzpLib\Reanimator.cpp:427-469,908-928`、`Lawn\Zombie.cpp:1153-1168,1234-1250,1252-1290,1292-1339,1341-1400`。

**最终判定：第十轮视觉 / 坐标 / 宽屏 PASS，0 个新 FAIL。** 第九轮遗留的扩展探针现已双窗真实跑通（44/0 ×2），R66 loop wrap / ONCE clamp 的扩展边界与独立 float32 oracle 逐位一致；此前全部视觉/坐标/宽屏 fresh 复验未回归。
