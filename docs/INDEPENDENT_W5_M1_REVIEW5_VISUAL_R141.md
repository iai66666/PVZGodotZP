# W5 M1 第五轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review5-visual`（仅只读验证；未参与制作与 R49–R58）。Timeline：tree=`tree-e9fc03cd373e4dd5`，task=`w5-review5`。
> 项目：`D:\all\项目\PVZGodotZP`；HEAD=`d630c9a648fa924d17bcc5895f2fc2bbd52d44f7`（R58）。开工 `git status --porcelain` 为空。本席未改 production/test、未 commit；唯一新增为本文档。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`。所有外置副本、探针、日志、截图均在 `D:\all\项目\DSH工作区\work\w5-review5-visual-r141` 与 `runs\w5rev5vis_*`，不进入被审仓库。

## 0. 结论（先给 lead）

**FAIL — 第五轮仍不能判绿。** R58 对第四轮 3 项（初始 Bungee 普通影/附着特效层、AtBottom/Grabbing StartBlend、Grabbing 纸靶盖解冻粒子）的修复，本席用真窗双窗 + 仓库外独立探针复验均成立（PASS）。但 R58 把 row0 的若干负槽压到了不透明 `StageLayer` 之后，造成 **新 FAIL VIS5-01**：

| 编号 | 严重度 | 结果 | 摘要 |
| --- | --- | --- | --- |
| **VIS5-01** | 高（G6 层序 / G1 可见性，5-1 必然命中） | 新 FAIL | R58 的负槽重排只检查了同行相对顺序，未检查 `EntityRoot(+5) + local` 后的绝对 z。row0 普通地面影 `-4`、墓碑 `-5` 现低于 `StageLayer(0)`；**row0 初始 Bungee 身体有效 z=-2 被屋顶背景完全盖住**（对象仍 `Visible=true`），只剩有效 z=59 的纸靶悬空。预览 Bungee 位于 row0，`BungeeShadowRow_0(eff -3)` 一并消失（每关 chooser 可见）。 |

“findings=2” 是同一根因的两个可见症状：**VIS5-01a** row0 普通影（含 chooser preview Bungee 影）；**VIS5-01b** row0 Bungee 初始体/绳被背景遮住、纸靶单独可见。

## 1. 本轮 fresh 实跑基线

1. `git rev-parse HEAD` → `d630c9a648fa924d17bcc5895f2fc2bbd52d44f7`；开工 `git status --short --branch` 仅 `## main`。
2. 作者 R49 探针（lead runner，fresh tag/隔离 profile/真实 Windows 窗口）：
   - `pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev5vis_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600` → exit0，`window visible=800x600 window=(800,600)`；日志 781 行，**76 条 `R49 PASS` / 0 条 `R49 FAIL`**，`R49 VALUES ... pass=71 fail=0 potCount=25 ... bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；battle digest `9C054AD5209480E2 len=1068`。
   - 同命令 1280×720 `-Wide -NoBuild`，tag `w5rev5vis_1280` → exit0；`window visible=1066x600 window=(1280,720)`；**76 PASS / 0 FAIL**，VALUES 与 digest 同字段同值。
3. 本席实跑静态/单元门禁（主仓，未改文件）：`CoordinateGate.ps1` **PASS 202 files**；`LevelIdGate.ps1` **PASS 183 files**；`dotnet test ...Core.Tests.csproj --no-build` → **1926 passed / 0 failed**。本轮未重跑 validate/golden/selftest，不冒认。
4. **仓库外独立真窗探针**（新方法）：将 HEAD 当前工程复制到 `work\w5-review5-visual-r141\scratchproj`（不复制 .git/release/work/shots/build/docs；产品源码与主树一致），只在该副本新增 `src\Dev\W5Review5VisualProbe.cs/.tscn`；runner `work\r142-review5-visual-scratch.ps1`。真实 `LevelScene` 5-1、seed 20261213、`Engine.TimeScale=0`、手动 `rt.Step()/SyncVisualFrame()`。
   - 最终 800：tag `w5rev5vis_p800e`，exit=1（**为 findings=2 的约定退出码，不是构建/测试失败**）；`R5V SUMMARY ... pass=39 fail=0 findings=2`。
   - 最终 1280 `-Wide`：tag `w5rev5vis_p1280e`，同 pass=39 fail=0 findings=2；窗口可见 `1066x600`。两日志去掉 tag/path/window 后 **44 行 R5V 非截图输出逐字相同**；值域误差 0。
5. 读证据：`docs/FIDELITY_GATES.md`、`docs/USER_BUG_LEDGER_W1_W3.md`（A/B/F/J、V0–V9）、`docs/WORLD5_SCOPE.md`（2.1–2.5、3.1–3.3）、`docs/W5_M1_R49/R50/R52/R54/R56/R58.md`、前四轮 `INDEPENDENT_W5_M1_REVIEW{,2,3,4}_*`。

## 2. 第四轮 3 项复验：全部 PASS（可关闭）

### 2.1 REVIEW4-MECH-01 / DATA O1 — 普通影、初始图层重排 — PASS（row2 主路径）

R58 常量链 row2：`Ice186 < Crater188 < Grave190 < GroundShadow191 < BungeeShadow192 < BungeeInitial root193 < cargo194 < ARMS195 < BungeeInitialHit196 < BungeeInitialEffect197 < Plant200`。

- 本席独立双窗：真实 `Z_21` row2 `AtBottom,alt0,flag=false`，节点本地 `rootZ=193`（有效198）、`ARMS=195`（有效200）、`GroundShadowRow_2.ZIndex=191`（有效196）、`BungeeShadowRow_2.ZIndex=192`（有效197）、`Grave(2)=190`、`Plant(2)=200`、`StageLayer eff=0`；Bungee 影 item `(433,302)+86×36, scale1.5`、`X=state.X-7,Y=state.Y+92`。同排真实 `Z_01` 普通影矩形 `(468,302)+86×36` 与 Bungee body `(420,232)+110×94` `intersects=True`；层有效196 < root198 < ARMS200。独立截图 A/B（只切 `GroundShadowRow_2.Visible`）：800 差355px bbox(514,306)-(543,333)；1280 差524px bbox(776,367)-(811,400)。
- 初始层真实 Cabbage 命中：`hp450→410`（−40），`phase=6,flag=false,root=193,anchored=7`；`BungeeInitialHitParticlesRow_2.ZIndex=196` > 影191/192、ARMS195、root193，且 < plant200；普通245层和 Bungee-Hit253层 filter 皆拒收这7个 anchor，只有 initial层收。A/B 截图差：800 263px bbox(442,245)-(462,269)；1280 388px bbox(690,294)-(714,323)。
- 初始层解冻：`IceTrapTicks=1;rt.Step()` 新子节点 `ParticleEffect_ice_trap_release_0` `Z=197`，`iceTicks=0`，`phase=6,flag=false,root=193`；`197 > initialHit196 > ARMS195 > 影191/192 > root193`，`< plant200/target254`。两窗完全同值。（`initial_thaw_above_shadows.png`）
- 行号：`src\Core\RowBandZ.cs:26-35,48-52`；`src\Level\LevelScene.cs:818-832`；`src\Presentation\Combat\GroundShadowLayer.cs:123-148`；`src\Actors\ActorRenderOrderRules.cs:61-104`。

### 2.2 REVIEW4-MECH-02 — Bungee AtBottom/Grabbing reanim StartBlend — PASS

独立方法：真实 `Z_21` 从 `Diving,Altitude=8` 经一次 `rt.Step()` 自然落入 AtBottom；相机窗口手动 Sync（与 100Hz 解耦），读实际 `Sprite.Body`（ReanimPlayer）。

- 切换前 `preClip=anim_drop`；转 AtBottom 同帧 `phase=6,clip=anim_idle,MaxBlendCounter=5,HasActiveBlend=True`；**不 Step、只重复 SyncVisualFrame 两次仍=5**；之后两个 100Hz tick：`4 → 3`。
- 设 `StateTimer=0;rt.Step()` 自然转 Grabbing（目标列空，`flag=False,target=0`）：同帧 `phase=7,clip=anim_grab,MaxBlendCounter=20,active=True`；重复渲染 Sync 两次仍20；下一 100Hz tick `19`。两窗逐字相同。
- 这对应源 `Zombie.cpp:1234-1248`（grab blend20）与 `1292-1338`（idle blend5）、`Reanimator.cpp:1083-1100` / `:508-509`。R58 新增 `PlantZombieActors.cs:2797-2814` 通过 phase-entry 判定，**不是仅比对 clip 名**，因为 fresh Bungee body 初始已是 anim_idle 也能起5。
- 结论：第四轮 blend 缺口修复成立；未发现重复重置或渲染帧多吃 tick（仅覆盖本席观察的 AtBottom/Grabbing 两次转移）。

### 2.3 VIS4-01 — Grabbing thaw ICE_TRAP_RELEASE 低于纸靶 — PASS（可关闭）

- 独立流程：真实预置盆种 shooter Cabbage(3,2) + bait Cabbage(4,2)，真实 Spawn `Z_21@X360,row2,AtBottom,targetCol4` → `rt.Step()` 后真实 `Grabbing,flag=true,root=250,ARMS=252,targetAbs=254,targetVisible=True`。
- `IceTrapTicks=1;rt.Step()` 新 `ParticleEffect_ice_trap_release`（同父自动名 `@Node2D@26`）`Z=253`、`iceTicks=0,iceVisible=True`；`253 > root250/ARMS252` 且 **严格 < target254**（有效加 EntityRoot5 后为258 vs259，关系同）。两窗同值。`ActorRenderOrderRules.BungeeTargetZIndex(row)=ProjectileSlot+4=254`，`LevelScene.cs:821-826` initial hit z=196。
- **像素复核**：冰开/关截图差值 800 98px bbox(415,265)-(434,314)，1280 149px bbox(658,317)-(681,377)。对每个差值像素取“冰关”底色，按上一轮同样阈值（RGB均底阈值 195/175/165）筛亮色纸靶白边：**新=0/0**；同一脚本打上一轮失败图 `runs\w5review4vis_p800\w5review4vis_p800_grabbing_thaw_target_on.png` 对 `..._ice_off.png` 命中 **4px**（(431,315),(432,315),(431,316),(432,316)），证明检测器能复现旧 bug，不是阈值漂移。旧3-4px的重叠已消失。

## 3. 新 FAIL — VIS5-01（高，G6/G1）：R58 负槽落到 StageLayer 之后，row0 影/墓碑/Bungee 初态不可见

### 3.1 直接因果（HEAD d630c9a）

- `src\Core\RowBandZ.cs:26-35,48-52` 本轮把 `IceOffset -10→-14`、`CraterOffset -6→-12`、`GraveOffset -3→-10`；新增/改动 `GroundShadowOffset=-9`、`BungeeShadowOffset=-8`、`BungeeInitialOffset=-7`。
- `src\Level\LevelScene.cs:636-643`：`StageLayer.ZIndex=0` 是根级、绘整张屋顶/背景的层；`:675-707`：`EntityRoot.ZIndex=5`， Grave/Crater 行层是 `_entityLayer`（`EntityRoot` 的子级）直接孩子，`ZIndex=RowBandZ.Grave/Crater(row)`。Godot CanvasItem 默认 `ZAsRelative=true`，实际有效 z = 5 + local。**StageLayer 背景不透明且覆盖全屏；任何有效 z<0 的 board item 都先于 StageLayer 绘制，必定被其盖住。**
- `GroundShadowLayer.cs:123-148` 新 `GroundShadowRow_0.ZIndex=-9`（有效-4）、`BungeeShadowRow_0.ZIndex=-8`（有效-3）；`ActorSceneBridge.cs:376-386` 非预览 actor 用 `BattleZIndex`，Bungee initial = `RowBandZ.BungeeInitial(0)=-7`（有效-2），**预览 actor 另有 `ZIndex=5+clamp(Y/20,..)=7` 所以预览 Bungee 本体仍可见，只有它的 row0 影丢失**。
- 旧 HEAD c232 对比：旧 `GroundShadowRow_0=Plant(0)=0` eff+5；旧 `BungeeInitial=Bungee root=Grave(0)=-3` eff+2；旧 `BungeeShadowRow_0=-4` eff+1；旧 `GraveLayer_0=-3` eff+2。**这些是 R58 新压到0以下的。** 注：旧 Ice0=-10/ Crater0=-6 的有效 z 已经是 -5/-1（低于0）；R58 进一步把有效 z 降到 -9/-7。它们是同类既有问题，不另计为本轮新增量，但说明本层口径从未自洽。

### 3.2 双窗独立实测（最终 p800e / p1280e 日志逐字同值；仅 visible/window 不同）

```text
R5V OBS ROW0_Z_SURVEY stageEff=0 entityRootEff=5 row0GraveLocal=-10 eff=-5 row0CraterLocal=-12 eff=-7 iceConstLocal=-14 iceConstEff=-9 groundShadowLocal=-9 eff=-4 bungeeShadowLocal=-8 eff=-3 bungeeInitialLocal=-7 eff=-2
R5V OBS ROW0_Z01 x=440 y=40 row=0 shadowItem=463,132 layerLocal=-9 layerEff=-4 layerVisible=True stageEff=0
R5V OBS PREVIEW_SHADOW ... row0LocalZ=-8 row0EffectiveZ=-3 normalRow0LocalZ=-9 normalRow0EffectiveZ=-4 item=row0@943,142 s1.5
R5V OBS ROW0_BUNGEE x=680 y=40 phase=6 alt=0 flag=False localRootZ=-7 effRootZ=-2 effSpriteZ=-2 effTargetZ=59 targetVisible=True effCordZ=-3 nodeVisible=True stageEff=0
R5V OBS ROW0_BUNGEE_LIFTED localRootZ=0 effRootZ=5 effSpriteZ=5 effTargetZ=59 targetRelativeZ=54 targetLocalAbs=54 targetVisible=True effCordZ=4
```

**真窗像素 A/B（只改 scratch 内存层/节点，不动仓库；双窗同结论）：**

| 场景 | 默认（可见性关层） | 把同一层/节点临时抬到 StageLayer 之上（诊断） |
| --- | --- | --- |
| 5-1 chooser 预览 Bungee 影（row0，item@943,142 s1.5） | 默认 vs `BungeeRowLayers[0].Visible=false`：**0px差/双窗**（层虽 Enabled 但根本画不出来） | 层 Z 临时设 `Plant(0)`（eff5）：800 **1678px** bbox(560,138)-(655,181)；1280 **2455px** bbox(991,166)-(1106,217) |
| Battle row0 静止 Z_01 普通影（item@463,132） | 默认 vs `RowLayers[0].Visible=false`：**0px差/双窗** | `RowLayers[0].ZIndex=Plant(0)`：800 **983px** bbox(475,136)-(538,163)；1280 **1408px** bbox(730,163)-(805,196) |
| Battle row0 真实 Z_21 AtBottom（x680,y40，本地/有效 root -7/-2；target visible eff59；cord eff-3；`node.Visible=true`） | 截图`row0_bungee_default_hidden`：**无 Bungee 身体/绳，右上只有一张 floating 纸靶**（800/1280 实图已看） | 冻结视觉后 root Z 临时设 `Plant(0)=0`（eff5，保持 target local abs54/eff59不变）：800 **7133px** bbox(645,0)-(789,160)；1280 **10745px** bbox(934,0)-(1107,193)；`row0_bungee_lifted_above_stage` 两窗可见完整 Bungee 身体/绳，证明同一活节点、纹理、Visible、位置都正确，单纯被 z 压到背景后。 |

诊断 A/B 不是建议改法，只证明可见性由 z 决定；测试结束后已恢复真实的 R58 Z 并重截 `row0_bungee_restored_hidden`（默认 vs restored：0px diff/双窗）。

### 3.3 原版与可达性

- 原版 `Board.cpp:6200-6205,6423-6431` 地面影是独立 `RENDER_LAYER_GROUND+row*10000+3>0`；`Zombie.cpp:304-340,898` Bungee 初态 `GRAVE_STONE+row*10000+7>0`；整张屋顶背景远在其下。原版 row0 没有“影/初始 Bungee 被背景遮住”的分支。项目自己的压缩约定也要求 board item 在 StageLayer 上方：`LevelLayerZ.cs:19-24,34-44`（EntityRoot=5 是压缩之一部分）。
- **5-1 preview 必然**：R52–R58 把 preview Bungee 固定在 row0（`(950,50)`），R58 `BungeeShadowRow_0` eff-3 → 每关 intro/chooser 的 Bungee 影都丢（作者 R49 fresh 只验了 preview 可见/位置/alt，不验 effective z；其 03? 图 800 也看不到该影）。
- **5-1 战斗可达**：`BungeeComponent.cs:132-148` 选落点 loop `y=0..host.RowCount-1`，没有排除 row0（屋顶5行全选）；普通波 Z_01/Z_02 可走 row0，`ShowsGroundShadow` 会为它们生成 row0 影；天空 4..8列×0..4行也含row0。故 row0 的 Bungee 初态（Diving/AtBottom 的整个 300t 等待期，flag=false）身体消失直到抓到合法植物切到PROJECTILE 50；若目标空/被排除则一直消失；sky-drop carrier在row0同样无body（只target/若带cargo，cargo= -6→eff -1也隐藏，ARMS= -5→eff0 与Stage同z但 _entityLayer在Stage之后？需按实际；本席只对无cargo AtBottom做实证，不夸大cargo）。
- **旧关回归**：`GraveLayer_0` 从旧 eff+2 掉到 -5（主仓 runtime 实测 `row0GraveLocal=-10 eff=-5`），所有有 row0 墓碑的旧关将不再画墓碑（本席未额外跑旧关画面，仅源码+本场景层 z；不另立阻断项）。Craters/Ice旧已负，本轮更低；同根源值得修时一并处理。
- 严重度：对 5-1 自然 Bungee row0 是整只敌人不可见，且 chooser 必然丢影；符合 FIDELITY_GATES §2 G1/G6 的可见/层序硬门禁，不能当低危 polish。

### 3.4 打回要求

1. 负槽重排必须同时满足 **有效 z = EntityRoot(5)+local > opaque StageLayer(0)**（或同步调整 StageLayer/EntityRoot/全部根层的相对层级），至少保证 row0 的普通影、墓碑、Bungee 初态 root/ARMS 在背景之上；不能仅凭本行相对常量。
2. 保留 R58 的 row2 链：`GroundShadow191 < BungeeShadow192 < BungeeInitial193 < cargo194 < ARMS195 < initialHit196 < initialEffect197 < Plant200` 与 Grabbing `root250<ARMS252<hit/thaw253<target254`。
3. 给作者 R49W5M1Probe 加 **row0 有效 z/真窗 A/B**：至少 (a) chooser preview Bungee shadow 在 Stage 之上（或用 `CanvasItem.GetEffectiveZIndex`/父链求和断言），(b) 手动在 row0 的 Z_01 普通影 on/off 实际像素差>0，(c) row0 Z_21 AtBottom 身体可见不是仅 `Visible=true`。现 76 条断言全在 row2/4，负槽只比值不验 absolute/Stage，故 76/0 没拦住。

## 4. 范围 / 诚实边界

- 本席只做 W5-M1 5-1 第五轮视觉/坐标/宽屏；未做听感、音频、全 5-2..5-10、5-5 BungeeBlitz、Umbrella/HitOuchy、成就/Boss；未重跑 validate/golden/selftest，只跑作者 R49 双窗、Core 1926/0、两静态门禁。
- 独立探针的 blend/抓取/初始命中/解冻使用“真实 LevelScene+Bridge.Spawn/ActorSimulation+真实 rt.Step/Cabbage 弹道”路径；为定位把 Bungee 的 Phase/StateTimer/IceTrapTicks 写入合法可到达状态，与前三轮同样属于测试构造，不是自然整局通关。row0 的 Bungee/Z_01 是真实 Spawn 节点后设置状态；chooser preview 是自然生成的 row0。
- 除 VIS5-01 外，本席用新方法（fresh 克隆 + 独立探针 + 父链有效z + 真窗 A/B + 纸靶亮像素重叠检测）未发现其它新 FAIL。R58 三项在 row2 主路径均 PASS；不能以一个 row0 新 FAIL 抹掉其余结论。
- 仓库唯一新增本文档；工作树另有别席未跟踪的 `docs/INDEPENDENT_W5_M1_REVIEW5_MECH_R141.md`，非本席产出。

## 5. 证据索引 / 复现

**作者探针（fresh，主仓 HEAD）**
- `D:\all\项目\DSH工作区\runs\w5rev5vis_800\run.log`：76 PASS/0 FAIL；行15 window、180 digest、228/255/258/263/264 R58、431 VALUES、432 digest。
- `D:\all\项目\DSH工作区\runs\w5rev5vis_1280\run.log`：同 76/0、同 digest、visible1066x600；同截图目录。
- 门禁/单测：`work\w5-review5-visual-r141\coordinate-gate.log`、`levelid-gate.log`、`core-tests.log`。

**独立探针（外置克隆，只新增该 Dev probe）**
- 克隆：`work\w5-review5-visual-r141\scratchproj`；探针 `src\Dev\W5Review5VisualProbe.cs/.tscn`；runner `work\r142-review5-visual-scratch.ps1`。
- 最终日志：`runs\w5rev5vis_p800e\run.log`、`runs\w5rev5vis_p1280e\run.log`（各 `R5V SUMMARY pass=39 fail=0 findings=2`，44 行 R5V 非截图输出同值）。关键：`BLEND_IDLE`/`BLEND_GRAB`、`INITIAL_ATBOTTOM/HIT/THAW`、`VALID_GRAB/GRABBING_THAW`、`ROW0_Z_SURVEY`、`ROW0_Z01`、`ROW0_BUNGEE/_LIFTED`、`PREVIEW_SHADOW`（见 §2/§3 原文）。
- 最终截图：两窗 `w5rev5vis_p{800e,1280e}_chooser_shadow_{default,off,lifted_above_stage}.png`、`..._row0_z01_shadow_{default,off,lifted}.png`、`..._row0_bungee_{default_hidden,lifted_above_stage,restored_hidden}.png`、`..._initial_{z01_shadow_on/off,hit_fx_on/off,thaw_above_shadows}.png`、`..._grabbing_thaw_{target_on,ice_off}.png`。
- A/B 脚本（本席）：`work\w5-review5-visual-r141\analyze_diff.py`（阈值0像素差/bbox）；`analyze_thaw.py`（亮底阈值195/175/165重叠计数，已对上一轮失败图验证命中4px）。数值见 §2.3/§3.2。

**一次性复现**
```powershell
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev5vis_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev5vis_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review5-visual-scratch.ps1 -Tag w5rev5vis_p800e -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review5VisualProbe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review5-visual-scratch.ps1 -Tag w5rev5vis_p1280e -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review5VisualProbe.tscn -TimeoutSec 600 -NoBuild
python D:\all\项目\DSH工作区\work\w5-review5-visual-r141\analyze_diff.py D:\all\项目\DSH工作区\runs\w5rev5vis_p800e w5rev5vis_p800e
python D:\all\项目\DSH工作区\work\w5-review5-visual-r141\analyze_thaw.py D:\all\项目\DSH工作区\runs\w5rev5vis_p800e w5rev5vis_p800e
```
（独立探针 exit=1 是 findings>0 的主动否定门禁；`pass=39 fail=0 findings=2` 已明示。）

**原版/项目源码（HEAD d630c9a）**
- 源：`work\pvz_research\_src\PvZ-Portable\src\Lawn\Board.cpp:6200-6215,6423-6431`；`Zombie.cpp:304-340,898,1234-1250,1292-1338,6332-6345`；`PvzpLib\Reanimator.cpp:1083-1100,1335-1344,508-509`。
- 项目：`src\Core\RowBandZ.cs:26-35,48-52`；`src\Level\LevelScene.cs:636-643,675-707,818-826`；`src\Level\ActorSceneBridge.cs:376-386`；`src\Presentation\Combat\GroundShadowLayer.cs:123-148`；`src\Actors\ActorRenderOrderRules.cs:61-104`；`src\Actors\BungeeComponent.cs:132-148`；`src\Presentation\Actors\PlantZombieActors.cs:2670-2745,2797-2814`；`src\Level\LevelLayerZ.cs:19-24,34-44`。
