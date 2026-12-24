# W5-M1 第三十一轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review31-visual`（第三十一轮视觉只读席；未参与 R49–R93 制作，也未参与前三十轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review31`。
> 项目：`D:/all/项目/PVZGodotZP`。审定基线 HEAD=`b827921973f465ae544c72d04a834b0f336a9730`（`b827921`，第 30 轮三席 PASS 后 docs-only；`git diff 5cdb7b3..b827921` 仅新增 `INDEPENDENT_W5_M1_REVIEW30_{DATA,MECH,VISUAL}_R141.md`，production/test 无改动）。开工 `git status --short` 仅见另两席本轮未跟踪的 `INDEPENDENT_W5_M1_REVIEW31_{DATA,MECH}_R141.md`（非本席产出）；本席未改 production/test、未 commit；仓内只新增本文件。
> 仓外独立探针/日志/截图：`D:/all/项目/DSH工作区/work/w5-review31-visual-r141/` 与 `work/runs/w5rev31vis_*`；官方 R49 日志：`D:/all/项目/DSH工作区/runs/w5rev31vis_r49_*`（下称 `work/`、`runs/` 均相对 `D:/all/项目/DSH工作区/`）。
> 原版对照：`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`（下称 PvZ），重点 `PvzpLib/PvzpParticle.cpp:614-673,743-786,853-947,949-1026`。
> 已读：`FIDELITY_GATES.md` 全文；`WORLD5_SCOPE.md` §0–§2.2 及余节标题；`W5_M1_R49..R93.md` 各轮标题/结论/残余，R88–R93 关键段（R88/R93 全文）；前 30 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..30}_{VISUAL,MECH,DATA}_R141.md` 的标题/最终判定（REVIEW30 VISUAL/MECH/DATA 全文，REVIEW29 VISUAL 关键段）；`git show 5cdb7b3` 全 diff（R93 production 仅 `src/Actors/ParticleEffects.cs`，另 R49 probe/Core test/docs）。
> 执行边界：只做官方 R49 双窗 fresh、仓外独立 scratch 探针双窗（真实 5-1）、必要 fresh Core/静态 gates，以及源码/数据核对。按 lead 最新范围只验 5-1/W5-M1 及近期改动；未重跑 1-1..4-10 旧全量/旧探针；未跑 5-2..5-10。未跑项见 §4，不计 PASS。

## 0. 结论（先给 lead）

**PASS（第三十一轮视觉 / 坐标 / 宽屏席，本轮已执行范围）— 0 个新 FAIL；`REVIEW29-VIS-01`（FadeOut 源粒子冻结）由 R93 关闭，本轮双窗复验未回归。**

本轮没有复写 R93 的数值 oracle，而是换了方法：对 production `_projectileTrailLayer` 做 **hide/show 两帧真实视口像素读回差分**（不是状态推断），按源 `RenderParticle` 的旋转/缩放 quad 公式经真实 root offset 与 canvas→screen scale 映射到**屏幕像素**，核对实测像素足迹；并用**两颗真实 SNOW_PEA、两行、各自独立开火/命中相位**的同时轨迹（不是单颗 SNOW_PEA）打通 R93 fade 全段 n=0..70。两窗各 **45 pass / 0 fail**。

| 本轮 fresh 检查（HEAD b827921） | 结果 | 证据（相对 `D:/all/项目/DSH工作区/`） |
| --- | --- | --- |
| 官方 `R49W5M1Probe` 800×600（含 solution build） | exit0；**144 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len1068 | `runs/w5rev31vis_r49_800/run.log:15,535,536,2240,2243,2245,2413`；`build.log` 0 warning/0 error |
| 官方 `R49W5M1Probe` 1280×720 Wide（同构建 `-NoBuild`） | exit0；**144 pass / 0 fail**；VALUES/DIGEST 同号同值；visible=1066x600 window=(1280,720) | `runs/w5rev31vis_r49_1280/run.log:15,535,536,2240,2243,2245,2413` |
| 仓外新探针 `W5Review31VisualProbe` 800×600 | exit0；**45 pass / 0 fail** | `work/runs/w5rev31vis_p800b/run.log:14-263`（SUMMARY :263） |
| 同探针 1280×720 Wide（同构建 `-NoBuild`） | exit0；**45 pass / 0 fail**；状态数值与 800 相同，仅呈现字段/物理像素量不同 | `work/runs/w5rev31vis_p1280b/run.log:14-263`（SUMMARY :263） |
| `dotnet test` Core 全 suite（fresh） | **1953 passed / 0 failed / 0 skipped**（17 s） | `work/w5-review31-visual-r141/core.log` |
| CoordinateGate / LevelIdGate（fresh） | PASS 202 files / PASS 183 files；exit0 | `work/w5-review31-visual-r141/gate-coordinate.log`、`gate-levelid.log` |
| **新 FAIL** | **0** | §1–§3 |

## 1. 本轮新方法（gate §0.6）：真实视口像素差分 + 双 SNOW_PEA 同时轨迹

前 30 轮（尤其 R28–R30）以粒子内部状态/`FillRenderItems` 数值对照为主；REVIEW30 §3 明确「未跑像素 alpha 差分」。本轮换了观察层：不再读数值猜画面，而是读**实际渲染出来的像素**。

### 1.1 方法
- 真实 `LevelScene.tscn` + 新 profile（无 FLOWER_POT）→ 真实 Intro→Chooser→Battle；真实 `TryPlant` 到预置盆 **(0,1) 与 (0,2)** 两颗 `SNOW_PEA`（不是单颗）；`rt.Bridge.Spawn` 在 row1/row2 各放一只 `Z_01` @ x=300。
- 取 production 私有 `_projectileTrailLayer`（`CanvasItem`）。每次测量：`Visible=false` → 等 2 帧 + 2 次 `FramePostDraw` → 读 `GetViewport().GetTexture().GetImage()`；`Visible=true` → 同法读回。两图逐像素 `|ΔR|+|ΔG|+|ΔB| / 255 > 0.008` 才计一个差异像素，得到 count / bbox / centroid / mass。**差分图像即该层实际画出的像素**（另存 `*_diffmask.png`）。
- 同时断言 `rt.ProjectileTrails` 各 state 的 `Updates`、`BattleTick` 在两次抓帧前后完全不变 → 抓帧本身没有推进任何状态（`stable=True`，全样本成立）。
- 期望屏幕范围由源 `PvzpParticle.cpp:1013-1022` 的 quad 语义独立得出：`hw=celW*ScaleX/2, hh=celH*ScaleY/2`，旋转后轴对齐半宽 `|cos|·hw+|sin|·hh` / `|cos|·hh+|sin|·hw`，再 `x_screen=(item.X+rootX)*pxScale`（y 同理）。`SnowFlakes.png` 实测 60×20、网格 3×1 → cel 20×20（探针 `R31V OBS cel` 打印）。

### 1.2 真实 5-1 双 SNOW_PEA（新 seed 20261231，新场景）
两窗逐项数值同（800 log 行号 / 1280 同号）：
- **C0**（:165）：`phase=Battle tick=1 pots=25`；`rootX=0`（800） / `rootX=133`（1280）。
- **Z**（:166）：production `_projectileTrailLayer` `layerZ=586 parentZ=5 effZ=591` == `TopParticle=591` > `HighestBoardZ=590` < `HUD=595`，两窗同。
- **C1**（:172-173）：`plant1=True plant2=True count=2 rows=[1,2] xs=[40,40]`，两颗真 SNOW_PEA 的 Actor 节点均存在。
- **P0**（:189）：开火前 hide/show 轨迹层 → `diff=EMPTY`（0 像素），说明像素差分确实只来自轨迹层。
- **两发独立**（:190-191）：`step=123 id=1 row=1 pos=(104.93,265.700012) updates=1`；`step=134 id=2 row=2 pos=(104.93,350.700012) trailCount=2 updates=12,1`。**两颗植物不是同 tick 开火**（相差 11 tick），命中因此也不同 tick——这纠正了本席探针最初的「同 tick 命中」假设（见 §2 探针自纠）。
- **P1 attached 双轨迹帧**（:194）：`states=2 items=4 pos=4`；实测 800 `count=191 centroid=(141.4,288.5) bbox=(122,270)-(165,366) size=44x97`，期望 `expBBoxPx=(121.8,269.1)-(166.9,368.3)` → `inBox=True stable=True`；1280 `count=288 centroid=(330.0,347.0) bbox=(306,324)-(359,440)`，期望 `(306.0,323.1)-(360.1,442.3)` → `inBox=True`。该帧状态 `s0 live=3 upd=16`, `s1 live=1 upd=5`；见截图 `runs/w5rev31vis_p800b/w5rev31vis_p800b_attached_on.png` 与 diffmask（只有两行雪晶有像素）。
- **C3 首次命中**（:197-200）：`step=181`；s0 `cfa=1/50 live=4`，s1 仍 attached `cfa=0`；`crossFades delta=1`。**C3b**（:259）：`secondArmK=11`（第二次命中=hit0+11，step 192）时第二条 `cfa=1 live=4 crossFades=2`；`armed=2` 两个不同 state 各自 arm；最终 `crossFades=2`。
- **C5**（:260）：到 hit0+70（tick 253）`ProjectileTrails.Count=0, ActiveProjectileTrailCount=0`。两条轨迹各自在自己的 hit+50 移除（hit0+50 时只剩第二条；hit0+61 两者皆无）；无共享状态串扰。

### 1.3 R93 fade 的真实像素轨迹（20 个采样 tick，逐值见 run.log:203-255）
采样 n=0,1,3,6,10,14,17,20,24,30,40,48,49,50,55,60,61,62,66,70（n 从首次命中 tick 起）。`P2` 每次用「当前全部存活 state」预测后比对；两窗各 20/20 PASS。

| n | 800 实测像素 | 800 期望（源 quad 映射） | pos items | 状态（800=1280） |
| ---: | --- | --- | ---: | --- |
| 0 | count 882, bbox (220,273)-(299,382) | (219.8,271.8)-(299.6,383.3) | 8 | cfa=[1,0], live=[4,4], upd=[58,48] |
| 1 | count 782, bbox (241,274)-(299,380) | (237.9,272.6)-(300.8,381.5) | 6 | cfa=[2,0], upd=[59,49] |
| 10 | count 694, bbox (256,279)-(308,382) | (255.7,276.4)-(310.7,383.9) | 6 | cfa=[11,0], upd=[68,58] |
| 17 | count 381, bbox (279,348)-(307,375) | (276.3,347.3)-(310.3,379.1) | 2 | cfa=[18,7], upd=[75,64] |
| 24 | count 84, bbox (297,358)-(307,368) | (296.0,356.4)-(310.1,370.5) | 1 | cfa=[25,14], upd=[82,71] |
| 30 | EMPTY | (pos=0；items=8) | 0 | cfa=[31,20], live=[4,4] |
| 48 | EMPTY | (pos=0；items=8) | 0 | cfa=[49,38], live=[4,4] |
| 49 | EMPTY | (pos=0；items=4) | 0 | cfa=[50,39], live=[4,4] |
| 50 | EMPTY | (pos=0；items=4，states=1) | 0 | s0 已移除；s1 cfa=[40], live=[4] |
| 60 | EMPTY | (items=0，states=1) | 0 | cfa=[50], live=[4], upd=[107] |
| 61 | EMPTY | items=0，states=0 | 0 | 两条皆移除，count=0 |
| 70 | EMPTY | states=0 | 0 | 仍 count=0 |

- **P3**（:225,227）：n=49 有 live（`live=[4,4]`, `upd=[107,96]`, `cfa=[50,39]`）但 `FillRenderItems` 0 项且像素 EMPTY；n=50 s0 删除（states 1）；n=60 s1 `cfa=50 live=4` 仍无项/无像素；n=61 两 state 皆移除。
- **P9**（:262）：所有轨迹移除后 hide/show 再测 → `diff=EMPTY stable=True`（无残留像素）。
- 宽屏 1280（visible=1066x600，offset=(133,0)，screenScale=1.20075047）：同一 tick 的数值状态（shot step 123/134、hit step 181、second arm k=11、各 age/tv/cfa/upd）与 800 逐字相同；物理像素量按面积比增大：n=0 `882→1277`（≈1.448 vs 1.2²=1.44），P1 `191→288`（≈1.508），n=24 `84→117`（≈1.393）。1280 的实测 bbox 全落在映射后的期望 bbox 内（n=0 实测 (424,328)-(518,459)，期望 (423.7,326.4)-(519.5,460.2)；n=24 实测 (517,429)-(529,443)，期望 (515.1,428.0)-(532.0,444.9)）。即 root offset 与 1.2× canvas→screen 放大只改变呈现，逻辑坐标/时序不变。

### 1.4 观察边界：n≥30 无像素不是缺陷（源同样如此）
n=30..48 仍有 `live=[4,4]` 且状态持续 aging，但 `pos items=0` → 实际像素 EMPTY，且探针已按 `pos=0 ⇒ diff=0` 严格比对通过。原因：`snowpea_trail` 主 emitter 的 `particleScale` 轨道在 `t=1` 为 **0**（data: t:0→0.3、0.1→0.4..1、0.7→0.4..1、1→0）；R93 让源粒子在 `Age>=Duration` 后 hold 在 `Duration-1`（tv=1）→ 源 scale=0。FadeOut emitter 没有 authored scale（`mParticleScaleIsSet=false`），源 `CrossFadeLerp(fromSet=true,toSet=false)` 返回 **from = 源当前 scale**，所以原版此时同样不可见；`ParticleEffectNode` 的 `Mathf.Max(0.0001f, ScaleX)` 不会画出可见像素。R92/R93 的 alpha 目标时间表仍成立（R49 `R49 R93 SOURCE` 双窗 `hitSnapCount=4 comparisons=192 sourceMismatchTicks=0 maxAlphaDiff=0 maxScaleDiff=0 maxPosDiff=0`；`R49 R92 HIT removedAfterHit=50`；`:2240` R88 行仍 `puffDrawn=11 puffMissing=0 trailGoneTick=186`）。不是「alpha 衰减没生效」的 FAIL。

## 2. 探针自纠（非产品 FAIL，透明记录）
- 首版探针（tag `w5rev31vis_p800a`）假设两颗同种 SNOW_PEA 同 tick 命中，写了「delta=2 / 同时 cfa=[1,1]」与固定 k≤56 循环 → 实测两发相隔 11 tick（shot step 123/134；第一次 hit step 181，第二次 hit0+11），该次 34 pass / 2 fail 全来自错误假设（C3 `delta=1 trails=2 cfa=[1,0]`、C5 第二条未走完）。
- 按真实观测改为**独立相位**：首命中时只要求一个 cfa=1 另一个 cfa=0；循环到 hit0+70 并记录第二次 arm（secondArmK=11）；样本集扩为 20 个 tick。重跑 `w5rev31vis_p800b` / `w5rev31vis_p1280b` 各 **45/0**。这是探针假设错，不是产品缺陷；`w5rev31vis_p800a` 原始日志留档。

## 3. 官方 R49 双窗 fresh 与源码复核
- 800×600：`runs/w5rev31vis_r49_800/run.log:15` visible=800x600；`:535` VALUES **91/0**（potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True）；`:536` DIGEST `9C054AD5209480E2` len1068；`:2240` R88；`:2243` R92 HIT `hitTick=136 preHitUpdates=136 updatesAtHit=136 crossFadeAgeAtHit=1 hitAlphaOk=True ... removedAfterHit=50`；`:2245` R93 SOURCE `sourceAgeAdvanced=True sourceMismatchTicks=0 maxAlphaDiff=0 scaleMismatchTicks=0 maxScaleDiff=0 posMismatchTicks=0 maxPosDiff=0`；`:2413` **SUMMARY pass=144 fail=0**。`build.log` 0 warning/0 error。
- 1280×720-Wide：`:15` visible=1066x600 window=(1280,720)；`:535/:536` VALUES/DIGEST 同号同值；`:2240/:2243/:2245` R88/R92/R93 与 800 同值；`:2413` **144/0**。
- 源码复核（R93 后未再改）：`src/Actors/ParticleEffects.cs:617-663` fade 分支只 gate `CrossFadeAge` 后落入共享 `UpdateParticle`（`Age>=Duration` 且 CrossFadeTotal>0 → `Age=Duration-1`；fields→`X+=VX`→spin→`Age++`）；`:874-941 FillRenderItems` 的 `fraction=Clamp(CrossFadeAge/49)`, `targetTimeValue=Clamp((CrossFadeAge-1)/49)`, `alpha += (target-alpha)*fraction`，scale=源 track*ScaleOverride（与源 `CrossFadeLerp` 对未 authored 的 FadeOut 通道回退 from 一致）；`:955-996 TriggerCrossFade` arm age=1；`src/Level/LevelRuntime.Particles.cs:185-257 AdvanceProjectileTrails` 同 tick skip、`DetachProjectileTrail` arm；`:54-69 SpawnProjectileTrail` 偏移 `(8,13)`；`src/Presentation/Combat/ParticleStateLayer.cs:31-82` 画 quad/alpha。均与 `PvzpParticle.cpp:614-673,743-786,853-947,1013-1022` 对照无新偏差。

## 4. 诚实残余 / 未验证（不得算 PASS）
- 未跑 golden、selftest、validate-data、capability、旧 1-1..4-10 全量/旧探针（按 lead 新范围与本席视觉只读边界，不重扫）；未跑 HD=true、全屏、中文、1024×768、1920×1080、其它窗口、录屏、音频听感（runner `--mute`）。
- 未跑 5-2..5-10/Boss/5-5 Blitz；结论只覆盖 5-1/W5-M1 与近期 R88–R93 粒子/出膛改动。
- 像素测量是 Godot `GetViewport().GetTexture().GetImage()` 的真实窗口渲染读回，不是 OS 监视器截图；阈值 `0.008` 是总 RGB 差（/255），微小到量化的差异可能不计；以「源 quad 期望 bbox 包含实测 bbox」+「可见期望⇔diff>0」为判据，未做逐像素 alpha 数值拟合。
- 本轮未重跑 1-1..4-10 旧探针；未对 `ParticleEffects.cs` 之外文件做新的一轮全源码审计（近期 production 只改过 `ParticleEffects.cs`，R88–R92 的旧改动由 R49 双窗行与源码对照复核）。

## 5. 复现命令与证据索引

```powershell
# 官方 R49 双窗（800 含 solution build；1280 same build -NoBuild）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev31vis_r49_800  -Locale en -Resolution 800x600  -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev31vis_r49_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800 -NoBuild
# 仓外新探针双窗（先 dotnet build scratchproj/PVZGodotZP.csproj -c Debug 再由 p800b -NoBuild；p1280b -NoBuild）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review31-visual-r141\run-scratch.ps1 -Tag w5rev31vis_p800b  -Locale en -Resolution 800x600  -Scene res://src/Dev/W5Review31VisualProbe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review31-visual-r141\run-scratch.ps1 -Tag w5rev31vis_p1280b -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review31VisualProbe.tscn -TimeoutSec 900 -NoBuild
# fresh 门禁
cd D:\all\项目\PVZGodotZP; dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --nologo --no-build
pwsh tools\fidelity\CoordinateGate.ps1; pwsh tools\fidelity\LevelIdGate.ps1
```

| 证据 | 路径 / 行 / SHA256（相对 `D:/all/项目/DSH工作区/`） |
| --- | --- |
| 官方 R49 800 log | `runs/w5rev31vis_r49_800/run.log` SHA256 `3616D5E3EA817A4C4DA427447CCE299D09686A0EE5D56BA7B0852ABA298FEE99`（429030 B）；:15,535,536,2240,2243,2245,2413 |
| 官方 R49 1280 Wide log | `runs/w5rev31vis_r49_1280/run.log` SHA256 `F9112152B804E2709B2B2F3A5949C49CC440062A7FD9E1F7533E9E6E0DFAF70D`（429043 B） |
| 官方 build | `runs/w5rev31vis_r49_800/build.log` 0 warning / 0 error（4.86 s） |
| 新探针 800 log | `work/runs/w5rev31vis_p800b/run.log` SHA256 `F3C3398184653AF6B0DCE9E5ECFDFC098EE04457C518C6615BE2920590E61F95`（52246 B）；P1 :194、hit :198-200、samples :203-255、C3b :259、C5 :260、P9 :262、SUMMARY :263 |
| 新探针 1280 Wide log | `work/runs/w5rev31vis_p1280b/run.log` SHA256 `76E6D9CAC480C8CFFA9CF552B1619E6450BDFF11DAFB9D1982F1DCD620ECB84B`（52238 B）；数值状态同行号与 800 同 |
| 新探针源码 / 场景 | `work/w5-review31-visual-r141/scratchproj/src/Dev/W5Review31VisualProbe.cs` SHA256 `6B5BE4BFAF38E9306DD3CC5ED1B8FA281B7E8B2BAE3B66060771D9BBB394FB6D`（30537 B）；`.tscn` `D04541B90106162B5CCE8A4253B9A211C619DDB0C114A87F1B31402C330B8123`；runner `19C62C19879A5E48B6F783CA7BC4F14019ED847F8710AD3138C95B53DE573C5E` |
| 新探针 800 截图（实证看过的） | `work/runs/w5rev31vis_p800b/w5rev31vis_p800b_fade_00_on.png`（654028 B，SHA16 `47600576B34C4660`，已实看：5 行花盆、两颗 SnowPea 行1/2、两只 Z_01 被命中）；`attached_diffmask.png` 已实看（仅在两行枪口附近有白色异差像素）；`before_shots.png` 已存 |
| 新探针 1280 截图 | `work/runs/w5rev31vis_p1280b/w5rev31vis_p1280b_attached_on.png`（1200249 B，SHA16 `BA04236CA7734782`）；`..._fade_00_on.png`（1201918 B，`BFB7B404E3A965E1`） |
| Core / gates 日志 | `work/w5-review31-visual-r141/core.log` SHA256 `76487D43359ED8093692AB1325EEBB52843205A77D0AA5E60DE05B4A01E8D513`；`gate-coordinate.log` `B1638EA01B1B7AE7774A35199E1EEA4700FF82AF04FAFB79C387D580CF72D5E5`；`gate-levelid.log` `75864C825064C5E9BF05919AB72D26C607F175345795538CB713008B790CA1A7` |
| 原版关键行 | `PvzpLib/PvzpParticle.cpp:635-673(UpdateParticle: 637-645 hold,650-653 tv/fields/pos,654-668 spin/anim,670-671 age++),743-772(CrossFadeParticle),788-842(Update),853-947(GetRenderParams blend),949-1026(RenderParticle quad 1013-1022),1030-1031(source not drawn)`；`Definition.h` `FloatTrackIsSet` 语义 |
| 项目关键行 | `src/Actors/ParticleEffects.cs:617-663,874-941,955-996`；`src/Level/LevelRuntime.Particles.cs:54-69,97-112,185-257`；`src/Presentation/Combat/ParticleStateLayer.cs:31-82`；`src/Presentation/Actors/ParticleEffectNode.cs:97-140`；`src/Level/LevelScene.cs:860-869`（trail layer TopParticleLocal）；`PvzpParticle.cpp:1013-1022`（quad） |

**最终判定（第三十一轮视觉 / 坐标 / 宽屏席，审定 HEAD b827921）：PASS（本轮已执行范围）— 0 个新 FAIL；`REVIEW29-VIS-01` 已关闭未回归。** 依据：官方 R49 双窗各 144/0（VALUES 91/0、digest `9C054AD5209480E2` len1068；R88/R92/R93 行同值）；仓外新探针双窗各 45/0（真实 5-1 双 SNOW_PEA 两行同时轨迹；production 轨迹层 hide/show 真实视口像素差分；对源 quad 屏幕像素映射 20 个 fade tick 全部 `inside=True`/`stable=True`；n=49 live 但无像素、n=50 第一条移除、n=61 两条皆移除、残留像素 0；1280-Wide 状态数值逐项同 800、物理像素按 1.2² 放大、root offset 133 映射正确）；Core 1953/0；CoordinateGate 202 / LevelIdGate 183 PASS。未跑项如实列于 §4，不计 PASS。
