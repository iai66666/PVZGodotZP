# W5 M1 第四轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review4-visual`（独立只读，未参与制作/前三轮）。Timeline：tree=`tree-e9fc03cd373e4dd5`，task=`w5-review4`。
> 项目：`D:\all\项目\PVZGodotZP`；HEAD=`c50f8ec`（R56，第3轮3项已修）。开工前 `git status --porcelain` 为空；本席未改 production/test、未 commit，仓库唯一新增为本报告。
> **结论：FAIL（不可判绿）**。第三轮 3 项修复（Bungee 初始影子层、空目标不切 PROJECTILE、Grabbing Bungee 附着命中/解冻粒子高于本体）均已双窗独立复核成立；但 R56 把 Grabbing 解冻事件 `ICE_TRAP_RELEASE` 放到 `ZIndex=253`，与仍可见的 BungeeTarget 纸靶有效 Z=253 相等，事件节点是 actor 之后的兄弟节点 → 同 z 按树序画在纸靶之上。原版纸靶是独立 render item `PROJECTILE,row,1`=305001，高于 Bungee body item 305000（附着粒子在该 item 的 `Zombie::Draw → AttachmentDraw` 内）→ **原版纸靶盖住解冻粒子，现项目相反（新 FAIL VIS4-01）**。800/1280 真窗像素 A/B：解冻粒子有 3 个像素实际画在纸靶白边上（800 坐标 431–432,315–316；1280 677–678,378–379）。

本席独立 scratch 副本/探针/截图/分析脚本全部在仓库外 `D:\all\项目\DSH工作区\work\w5-review4-visual-r141` 或 `...\runs\w5review4vis_*`，不进入被审仓库或测试集。

## 1. 本轮基线 / 实跑（fresh，不是转述 R56）

1. 已读：`docs/FIDELITY_GATES.md`、`docs/USER_BUG_LEDGER_W1_W3.md`（A/B/F/V0–V9 重点）、`docs/WORLD5_SCOPE.md`（2.2–2.5、3.2/3.3）、`docs/W5_M1_R49.md`/`R50`/`R52`/`R54`/`R56.md`，以及前三轮 `docs/INDEPENDENT_W5_M1_REVIEW{,2,3}_{MECH,VISUAL,DATA}_R141.md`。原版证据目录 `work\pvz_research\_src\PvZ-Portable\src`。
2. **作者探针，lead 的 runner，fresh tag/隔离 AppData/真实 Windows 窗口**：
   - `pwsh -NoProfile -File ...\work\r142-chooser-rerun.ps1 -Tag w5review4vis_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600` → exit0，build 0 error/0 warning，**R49 SUMMARY pass=69 fail=0**；`window visible=800x600 window=(800, 600)`；digest `9C054AD5209480E2 len=1068`。日志 `runs\w5review4vis_800\run.log`（第 15/180/422–423/598 行），15 张截图 `w5review4vis_800_*.png`。
   - 同命令 `-Tag w5review4vis_1280 -Resolution 1280x720 -Wide ... -NoBuild` → exit0，**69 pass / 0 fail**；`visible=1066x600 window=(1280, 720)`；同 digest。日志 `runs\w5review4vis_1280\run.log` 同位置；截图同名 `_1280`。
   - 两窗关键输出逐字段相同：`R49 VALUES ... pass=64 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`。
   - 实看 fresh 图：`03a_atbottom_bungee_shadow_on/off`、`03b`、`03d`、`03e`、`04b`（1280 可见红绳/纸靶/吊货 ARMS）、`02`、`06` 等；800/1280 的 `03a` on/off 差分 bbox 见 `2.1。
3. **本席独立 scratch 真窗探针**（不在主仓）：把 HEAD 的 `src`/`assets_local`/顶文件覆盖进 `w5-review4-visual-r141\scratchproj`（`src` 文件列表 1387=main 1387，逐文件对比一致），新增只在副本的 `src\Dev\W5Review4VisualProbe.cs/.tscn`；runner `work\r142-review4-visual-scratch.ps1`（与 lead runner 同参数/隔离，project 指向 scratch）。两窗均 exit0，**R4V SUMMARY pass=26 fail=0**；`w5review4vis_p800\run.log` 与 `w5review4vis_p1280\run.log` 的 26 条 PASS/观测逐字段相同（log 第 327/344/360–361 行等）。
   - 独立流程：真实 LevelScene 5-1，seed 20261213，真 Intro→Chooser（`AdvanceChooserForTest(40)` 后截图 chooser_ui）→新建第二实例→ConfirmChooser→Battle→真 SelectBattleCard/TryPlant/rt.Step()。800 与 1280 用同一命令序列。
4. 静态门禁（本席实跑）：`CoordinateGate.ps1` **PASS 202 files**；`LevelIdGate.ps1` **PASS 183 files**（日志 `work\w5-review4-visual-r141\coordinate-gate.log`、`levelid-gate.log`）。`git diff --check` clean。本席未重复跑 Core/validate（非本席范围；runner 的 build 为 0 error）。

## 2. 第三轮 3 项复验：全部成立（PASS）

### 2.1 REVIEW3-MECH-01 / VIS3-01 Bungee 初始影子层低于本体 — PASS

- 独立 probe 两窗：`R4V OBS ATBOTTOM_INITIAL rootZ=197 bungeeShadowLayerZ=196 normalRowShadowLayerZ=200 plantZ=200 shadowItem=433,302 scale=1.5 alt=0 xExpected=433 yExpected=302`，即 `BungeeShadowRow_2.ZIndex=196 < Bungee root Grave(2)=197 < normal GroundShadowRow_2=200=Plant(2)`；`BungeeRowLayers=6 / RowLayers=6`（不改变既有 RowLayers 数量）。影 X=state.X−7（440−7=433），Y=state.Y+92（300+92=302），alt=0 scale=1.5。
- 作者 probe 两窗同值：`R49 PASS R56 ... | initZ=197 bungeeShadowLayerZ=196 normalRowLayerZ=200 plantZ=200 itemScale=1.5`（`w5review4vis_800/run.log:218`、1280 同）。
- **真窗 A/B（只切 `BungeeRowLayers[2].Visible`）**：800 diff 993 像素 bbox (433,299)-(520,340)；1280 diff 1489 像素 bbox (679,358)-(785,408)。即专属层确有绘制、只影响脚下区域；不在躯干/货物/ARMS 上。
- 新层没有把原版影子弄丢：chooser 中 preview Bungee (`X=950 Y=50 row=0 alt=80 preview=True`) 的 `BungeeShadow=true` item `row0@943,142 s1.5` 由 `BungeeShadowRow_0` (z=−4，RowLayers=6 不变) 画出；切所有 BungeeRowLayers 的 chooser A/B 800 diff 1333 像素（563,139)-(652,178)，1280 1924 像素（995,167)-(1103,213)。两窗 `chooser_ui.png` 已实看：选卡面板/街景预览布局正常。

### 2.2 REVIEW3-MECH-02 / W5-DATA3-F1 只有有效植物才切 PROJECTILE — PASS

- 作者 probe 两窗：`R49 PASS R56 StealTarget on empty col5 row2 ... | phase=7 top=0 flag=False z=197 grave=197 plant=200 shadowZ=196 targetVis=True targetAbs=253`（800 run.log:225 / 1280 同）。
- 本席独立 probe：合法抓取前把 Z_21 放 `AtBottom,targetCol=4,X=360,row2`，`rt.Step()` 一 tick 走真实 StealTarget：`VALID_GRAB phase=7 flag=True rootZ=250 targetHandle=46`，即有效 Cabbage 存在时切到 Projectile(2)=250。随后靶纸 `targetVisible=True`，`targetAbs=253`。空目标 03d 真窗图已在两窗实看：Bungee 在 plant 线下方、纸靶在身体上。
- 本席初始层命中场景（见 2.3）也在 flag=False 下保持 root=197，符合。

### 2.3 W5-DATA3-F2 Grabbing Bungee 附着命中/解冻粒子在 body 之上 — PASS（限“高于 body/ARMS”；纸靶序见 `3 新 FAIL）

- 作者 probe 两窗：`R49 PASS R56 natural Cabbage hit on real GRABBING Bungee ... | ... flag=True rootZ=250 hp=410 fxBefore=1 fxNow=2 anchored=7 bungeeLayerZ=253 normalLayerZ=245 guard=265`；`... ice thaw ... | iceFx=True iceZ=253 expected=253 rootZ=250 iceTicks=0 count=1`（800 run.log:248,254；1280 同）。
- **本席补上作者 R56 `5 自述“只做代码路径、没实跑”的初始层（BungeeProjectileLayer=false）命中**：Cabbage 在 (3,2) x=280，Z_21 在 x=440,row2,AtBottom,StateTimer=600,目标 col5 空；`rt.Step()` 286 tick 后命中：`INITIAL_HIT_LOOP hp0=450 hp=410 alive=True phase=6 flag=False stateTimer=314 guard=286`；`rootZ=197`，`anchored=7`（PeaSplats/PeaParticles，row2），`initLayerZ=200 (BungeeInitialHitParticlesRow_2)` > root197+ARMS2=199，`initAccepts=True normalAccepts=False projLayerAccepts=False`；切 init layer 的 A/B：800 diff 253 像素 bbox (442,246)-(461,269)，1280 369 像素 (690,295)-(714,323)。两窗同值。→ 初始层/抓取层/普通层三种 filter 路由正确且都真实可见。
- 本席独立 Grabbing 命中（有效 Cabbage bait at col4 x=360，root250，IceTrapTicks=10000 保持 Grabbing，shooter at col3 x=280 真实命中）：`hp=410/450 flag=True rootZ=250 anchored=7 projLayerZ=253 normalZ=245 guard=70`；切 projLayer A/B 800 diff 316 像素 (365,267)-(387,288)，1280 448 像素 (598,321)-(624,346)。→ 命中粒子 253 在 root250/ARMS252 之上、普通行层 245 不再画它（source AddAttachedParticle→AttachmentDraw 在 body 后）。
- 解冻事件：`IceTrapTicks=1; rt.Step()` 生成 `ParticleEffect_ice_trap_release_0`，`iceZ=253 > root250`，`iceVisible=True`。满足“高于 body”。**但它与纸靶同 z 的次序错，见 `3。**

## 3. 新 FAIL（VIS4-01，G6 层序，中低但属硬门禁）

### VIS4-01 — Grabbing Bungee 解冻 `ICE_TRAP_RELEASE` 事件画在 BungeeTarget 纸靶之上（原版纸靶在其上）

**原版**
- `Board.cpp:6198` 把 Bungee 本体作为 `RENDER_ITEM_ZOMBIE`；`Board.cpp:6210-6217` 另建 `RENDER_ITEM_ZOMBIE_BUNGEE_TARGET`，`mZPos=MakeRenderOrder(RENDER_LAYER_PROJECTILE,row,1)` = 305001。
- Bungee 抓到有效目标后 `mRenderOrder=MakeRenderOrder(RENDER_LAYER_PROJECTILE,row,0)`（`Zombie.cpp:1234-1248`，305000）。`Board.cpp:6075-6088` 用该 mRenderOrder，故 body item 先于 target item。
- 命中/解冻附着粒子在 `Zombie::Draw` 的 `AttachmentDraw`（`Zombie.cpp:6332-6345`），是 **body item 内部**，所以 305000 < 305001：**原版纸靶盖住附着粒子**。`Zombie.cpp:5543-5585 DrawBungeeReanim` 的 body→cargo/plant→ARMS 全在 body item 内。
- 触发可达：`Zombie.cpp:4617-4625` 冰倒计时到 0 调用 `AddAttachedParticle(..., ICE_TRAP_RELEASE)`；`DrawBungeeTarget`（`Zombie.cpp:5588-5610`）只在 HitOuchy/Rising/有 cargo 时隐藏，**Grabbing 期间纸靶可见**。

**项目现状（HEAD c50f8ec，R56 引入）**
- `src\Actors\ActorRenderOrderRules.cs:61-91`：对 Bungee 且 `BungeeProjectileLayer=true` 的 `ZombieEffectZ(actor, offset)` 返回 `RowBandZ.At(row, ProjectileSlot+3+offset)` = 253（offset0）；而 `BungeeTargetZIndex(row)=ProjectileSlot+3` = **253**。两者相等。
- `src\Actors\ActorSimulation.cs:288-300`：解冻事件 `ActorEventType.Particle` 传入 `ZombieEffectZ(actor, 0)`、坐标为 `actor.X+75, actor.Y+106`、particle `ice_trap_release`。
- `src\Presentation\Actors\PlantZombieActors.cs:2728-2743`：Grabbing 时 `_bungeeTargetNode.Visible=true`（`IsPreview=false, Related=0, phase=Grabbing != HitOuchy/Rising`），且 `_bungeeTargetNode.ZIndex = BungeeTargetZIndex(State.Row) - actor.ZIndex` = 3 → 有效 250+3=253。
- `src\Presentation\Actors\Actor.cs:803-828 SpawnActorParticle`：事件节点 `AddChild` 到 actor 的父节点（`_entityLayer`），`ZAsRelative=true`、`ZIndex=ParticleCanvasZ(253)=253`。它在 actor root 之后被 add 为兄弟；Godot 同 z 按场景树顺序（父→子树→后续兄弟），所以 **actor 的子树（含 target 子节点）先画，后添加的 ice 事件后画→盖在纸靶上**。actor root（77）< ice node（78）已实测。

**双窗实测（本席 scratch probe 原文）**
```text
w5review4vis_p800:360  R4V OBS THAW_ROOT vZ=250 iceZ=253 targetAbs=253 targetVisible=True iceVisible=True actorIdx=77 iceIdx=78 targetParent=actor node=ParticleEffect_ice_trap_release_0
w5review4vis_p800:361  R4V OBS THAW_TARGET_VS_ICE sameEffectiveZ=True iceIsLaterSiblingThanActor=True => at equal z, tree preorder draws ice AFTER actor subtree (incl. target child)=True
w5review4vis_p1280:360/361 同值（逐字相同）
```
```text
w5review4vis_p800:362  R4V PASS Grabbing thaw event uses source-attached z=253 above root/ARMS (not below body) | iceZ=253 root=250 expected=253
```

**像素级实证（真窗，非合成）**：隐藏 `ParticleEffect_ice_trap_release_0` 后截图对比（`grabbing_thaw_target_on.png` vs `grabbing_thaw_ice_off.png`）；解冻粒子可见像素 800 为 74 个（bbox 418,254–436,316），1280 为 116 个（661,305–684,379）。其中底色（target 仍显示、冰隐藏时）为纸靶白边的像素：**800 有 3 个（431,315）（432,315）（432,316）；1280 有 3 个（677,378）（678,378）（678,379）**（`overlap2.py`，阈值 RGB 底 >195/175/165）。800 纸靶白区首行 y=315（`targetbbox.py`），故这 3 像素正是冰粒子压在纸靶上缘，而原版应是纸靶盖住它。属肉眼极小但由于同 z tie 的确定层序错误。
- 说明：尝试把 `targetNode.Visible=false` 截图做反向 A/B，得到 `target_on` 与 `target_off` 完全同图（diff 0），原因是 `LevelScene` 每帧重同步 `SyncBungeeAux` 会重写 Visible；该 target_off 截图 **不作证据**，本项以 z 相等 + actor/ice 树序 + 冰层 A/B 像素为准。

**影响 / 修法建议**：Grabbing Bungee 被冰冻（Ice-shroom 可达）→ 解冻首帧的 ICE_TRAP_RELEASE 冰屑会画在仍可见的纸靶上（而非纸靶之下）。最小修：让 Grabbing Bungee 的 offset0 附着特效用 `ProjectileSlot+2`（252，与 ARMS 同 z；事件节点是 actor 之后兄弟，同 z 仍画在 ARMS 上）而不是 +3；或让该特效进入一个建立早于 actor 的 253 子层 / 把 target 抬到 254 并重新核对 hit layer。保持目标 253 的契约、hit 粒子层 253 在 target 下（当前因 layer 节点早于 actor 是正确的）、解冻事件不能 > target。修后请同时断言 `iceZ < targetAbs`（不能只断 `iceZ>root+2`）并保留双窗/像素 A/B。

## 4. 宽屏 / 坐标 / 其它本轮确认（未发现新 FAIL）

- 800×600 vs 1280×720（visible 1066×600，window 1280×720）：本席 probe 的 26 项 PASS 与全部 OBS（preview X/Y/row/alt/nodeZ、AtBottom 数值、initial hit 数值、valid grab root/target/ice 数值）逐字段相同。两者同 seed 20261213、同真实 Scene/Step 路径。
- 作者探针两窗 69/0、同 battle digest；本席真窗图两窗呈现一致（1280 左右补景不拉伸）。R56 新代码只用 `RowBandZ`/世界坐标，无 screen-pixel 参与玩法；CoordinateGate/LevelIdGate 均 PASS。
- 首轮/二轮/三轮的视觉主修复在本轮 fresh 图/值中保持：Cabbage 叶脉贴图 30×27 非 fallback（03a）、25 盆与屋顶坡坐标、Bungee 绳/纸靶/ARMS/影子 X=state.X−7、RoofCleaner 未购 0/已购 5、奖励 FLOWER_POT 卡画面。未见新宽屏错位/白边/拉伸。
- `03a_atbottom` 的 on/off 像素 diff 与预览 Bungee 影 A/B 均证明新层真实生效；`BungeeShadowRow_0`(z=−4) 在 EntityRoot(5) 下有效 1，仍高于 StageLayer(0)，实际截到影子（非不可见）。

## 5. 范围 / 未做 / 诚实边界

- 本席只做 W5-M1 5-1 第四轮视觉/坐标/宽屏；未做听感/音频、未重跑 Core/validate/golden/旧40关全真窗；5-2..5-10、5-5 BungeeBlitz、Umbrella/HitOuchy 不在本轮。作者/lead 报告中的全量门禁不是本席重跑结论。
- 未用多 seed；本席独立 probe 的抓取/命中路径用强制 Phase/StateTimer/IceTrapTicks 构造合法状态（真实 `rt.Step()` 推进、真实射手/弹道/粒子系统，读数均为真实 CanvasItem 节点/渲染）；这不是产品改码，scratch 全在仓库外。
- `grabbing_thaw_target_off.png` 因每帧重同步而无效（diff 0），不引用为证据（见 `3）。
- 除 VIS4-01 外，本席以新方法（自建独立双窗真窗探针 + CanvasItem z/树序/像素 A/B + 初始层命中实跑 + chooser 实拍）未发现其它新 FAIL。若 lead 认为 VIS4-01 的 3 像素重叠属可接受，则其余三项与宽屏/坐标均可关闭；按 FIDELITY_GATES `4/G6“发现任何一处即打回”，本报告仍判 **FAIL**。

## 6. 证据索引 / 复现

**作者探针（本轮 fresh，lead runner）**
- `D:\all\项目\DSH工作区\runs\w5review4vis_800\run.log`（69/0，第 15/180/218/225/248/254/422–423/598 行）及同目录 15 张 `w5review4vis_800_*.png`（含 `03a_atbottom_bungee_shadow_on/off`、`03d`、`03e`、`04b`）。
- `D:\all\项目\DSH工作区\runs\w5review4vis_1280\run.log` 与 `w5review4vis_1280_*.png`（同 69/0、同 digest）。

**本席独立 scratch 真窗 probe（HEAD 副本；仅新增该 Dev probe，产品源码与 main 一致）**
- 副本：`D:\all\项目\DSH工作区\work\w5-review4-visual-r141\scratchproj`；探针 `src\Dev\W5Review4VisualProbe.cs/.tscn`；runner `D:\all\项目\DSH工作区\work\r142-review4-visual-scratch.ps1`。
- 日志：`runs\w5review4vis_p800\run.log`（366 行、26/0）、`runs\w5review4vis_p1280\run.log`（同为 26/0；两文件 R4V 行逐字相同）；关键 327/344/345/353/357/360–362 行。
- 截图（800/1280 两套）：`w5review4vis_p{800,1280}_chooser_ui.png`、`..._chooser_ui_bungeeshadow_off.png`、`..._initial_atbottom_shadow_on/off.png`、`..._initial_hit_fx_on/off.png`、`..._grabbing_hit_fx_on/off.png`、`..._grabbing_thaw_target_on.png`、`..._grabbing_thaw_ice_off.png`。
- 分析脚本/结果（本席）：`work\w5-review4-visual-r141\diff_ab_summary.py`（A/B 像素统计）、`overlap2.py`（3 像素压纸靶）、`targetbbox.py`、`diff_thaw.py`、`diff_chooser_shadow.py`、`crop_*.py`；放大裁图 `c_p800_thaw_target_on_2x.png`、`c_p1280_thaw_target_on_2x.png`、`c_p1280_chooser_bungshadow_on_2x.png` 等。
- 门禁日志：`work\w5-review4-visual-r141\coordinate-gate.log`、`levelid-gate.log`。

**源码行（HEAD c50f8ec）**
- `src\Actors\ActorRenderOrderRules.cs:61-77`（ZombieEffectZ 253）、`:84-91`（BungeeTargetZIndex 253）。
- `src\Actors\ActorSimulation.cs:288-300`（ICE_TRAP_RELEASE 事件 z=ZombieEffectZ(actor,0)=253）。
- `src\Presentation\Actors\PlantZombieActors.cs:2728-2743`（Grabbing 时 target.Visible=true；targetZ=3 相对→253）。
- `src\Presentation\Actors\Actor.cs:803-828`（事件节点 add 到 actor 父层、ZIndex=ParticleCanvasZ(z)）。
- `src\Level\LevelScene.cs:797-830`（R56 BungeeHit/Initial 层）；`src\Presentation\Combat\GroundShadowLayer.cs:116-159,208-233`（BungeeRowLayers z=-4；normal层跳过BungeeShadow）；`src\Level\ActorSceneBridge.cs:293-306`（BungeeShadow flag）；`src\Actors\BungeeComponent.cs:291-306`（条件置 ProjectileLayer）；`src\Core\RowBandZ.cs`（BungeeShadowOffset=-4）。

**原版（work\pvz_research\_src\PvZ-Portable\src\Lawn\）**
- `Board.cpp:6075-6088, 6198-6217, 6412-6439`（body item 305000、target item 305001，target 在 body 后单独绘制）；`Zombie.cpp:1228-1250, 1234-1248`（有效抓取置 PROJECTILE row,0）；`Zombie.cpp:5543-5586`（DrawBungeeReanim body→cargo/plant→ARMS）；`:5588-5610`（DrawBungeeTarget 仅 HitOuchy/Rising/cargo 隐藏）；`:6332-6345`（AttachmentDraw 在 body 之后、同一 item 内）；`:4617-4625`（ICE_TRAP_RELEASE 走 AddAttachedParticle）。

**复现命令**
```powershell
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5review4vis_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5review4vis_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review4-visual-scratch.ps1 -Tag w5review4vis_p800 -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review4VisualProbe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review4-visual-scratch.ps1 -Tag w5review4vis_p1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review4VisualProbe.tscn -TimeoutSec 600 -NoBuild
python D:\all\项目\DSH工作区\work\w5-review4-visual-r141\diff_ab_summary.py
python D:\all\项目\DSH工作区\work\w5-review4-visual-r141\overlap2.py
```

**仓库状态**：本报告为本席唯一新增：`docs/INDEPENDENT_W5_M1_REVIEW4_VISUAL_R141.md`（`git status --porcelain` 仅此 `??`）；未改 production/test、未 commit。
