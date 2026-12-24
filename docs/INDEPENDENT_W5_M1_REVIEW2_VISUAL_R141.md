# W5 M1 第二轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review2-visual`（独立于制作与首轮；只读复验）  
> Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review2`  
> 项目：`D:\all\项目\PVZGodotZP`；HEAD=`2151582`（W5-M1 R52：首轮 15 FAIL 修复），开工 `git status --short` 为空。  
> 结论：**FAIL（不可判绿）**。首轮 VIS-01..05 的修复已逐项实窗/源码复核，但 R52 在修 Bungee 影子/纸靶时新引入 **2 处可见视觉/坐标缺陷**：**VIS2-01 Bungee 影子 X 偏原版 +18px**、**VIS2-02 Bungee 纸靶 z 层低于 carrier（原版在 projectile 层、在 carrier 之上）**。

本代理未改 production/test、未 commit；仓库内唯一新增为本报告。独立探针与截图全部在仓库外 `D:\all\项目\DSH工作区\work\w5-research\ind-review-visual-r142\`（`scratchproj` 为 HEAD 的外部逐文件副本，加入 `IndR142VisualProbe.cs/.tscn` 只为取证；不进入被审仓库/测试集）。

## 1. 实跑基线与新方法

1. 已读 `docs/FIDELITY_GATES.md`、`docs/USER_BUG_LEDGER_W1_W3.md`、`docs/WORLD5_SCOPE.md`、`docs/W5_M1_R49.md`、`W5_M1_R50.md`、`W5_M1_R52.md`、首轮 `docs/INDEPENDENT_W5_M1_REVIEW_{MECH,VISUAL,DATA}_R141.md`。
2. **作者探针双窗**（lead 的 runner；本轮 R52 后未提交）：
   - `pwsh work\r142-chooser-rerun.ps1 -Tag w5r2_vis_800 -Locale en -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600`（含 build）→ exit0，`R49 SUMMARY … pass=59 fail=0`；`window visible=800x600 window=(800,600)`；`battleHash=9C054AD5209480E2 len=1068`。日志 `D:\all\项目\DSH工作区\runs\w5r2_vis_800\run.log`，截图 `w5r2_vis_800_01..08*.png`。
   - `pwsh … -Tag w5r2_vis_1280 -Locale en -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -Wide -NoBuild` → exit0，**59 pass / 0 fail**；`window visible=1066x600 window=(1280,720)`；digest 同为 `9C054AD5209480E2 len=1068`。日志/截图 `runs\w5r2_vis_1280\…`。
   - 逐张实看：`03a_cabbage_flight` 是带叶脉的白菜（非绿豌豆）；`03b_bungee_holding_plant` 里 Bungee 的绿色手/第二对手臂压在白菜上、脚下屋顶有随高度阴影；`04b_bungee_descending` 1280 图可见天空落下的 CONE cargo + 红绳 + ARMS；800/1280 `04b` 的地面纸靶可见；`02` 25 盆齐、背景/坡度正常。
3. **独立新方法（不依赖作者 59 条的结论）**：在仓库外 HEAD 副本用 `IndR142VisualProbe`（直接实例化真实 `LevelScene` 5-1、seed 20261213、真实窗口、`Engine.TimeScale=0` + 手动 `rt.Step()/SeekTo`）重放并读取 runtime 数值：
   - 800 跑 `run-probe.ps1 -Tag ivis142_800`；1280 跑 `-Tag ivis142_1280 -Wide`；两条日志 `work\w5-research\ind-review-visual-r142\runenv\ivis142_{800,1280}\run.log`，均 `DONE`、`IVIS EXCEPTION` 0 次。可见尺寸与作者一致（800×600 / 1066×600 logical @ 1280×720 窗口，pixelScale=1.2008，wsOffset=133）。
   - 独立场景：chooser（9 只 preview 含 Z_21）→ ConfirmChooser → Battle（25 盆）→ 种 Cabbage 打 x=650 的 Z_01（真实抛物，逐帧读）→ 自然无 cargo 的 Z_21 俯冲（逐高度读 target/cord/shadow）→ 反射调用 `SpawnZombiesFromSky()` 走真实 cargo 绑定（载货 Z_21 俯冲→释放）→ 用真实 AtBottom→Grabbing→Rising 抬走 Cabbage（alt=144 停帧读）。两窗同一 seed 的数值逐项一致。
   - 说明：scratch 探针为截 chooser 面板调用过 `AdvanceChooserForTest(40)`，之后部分 scratch 战斗截屏被仍显示的 chooser 面板遮挡（scratch harness 残留，**不是产品问题**，不影响 runtime 日志）。故本报告的实窗视觉截图引用作者 probe 的干净截图 + 本席在干净阶段实看过的截帧；新 FAIL 的决定性证据是 runtime 数值 + 原版源码。

## 2. 新发现 FAIL（本轮 R52 引入）

### VIS2-01【新 FAIL / G6，高】Bungee 影子 X 仍偏原版 +18px（R52 把 −18 的 draw offset 漏算）

- **原版公式（源码逐项）**：`Zombie::DrawShadow`：
  - `Zombie.cpp:9383-9384` 起点 `aShadowOffsetX = aDrawPos.mImageOffsetX`、`aShadowOffsetY = aDrawPos.mImageOffsetY + aDrawPos.mBodyY`；
  - Bungee 的 `GetDrawPos`（`Zombie.cpp:6148-6151`）专门 `mImageOffsetX -= 18.0f`（且 `mBodyY=-mAltitude`）；
  - `9386` 无额外 X（scale=1）；普通 reanim body 分支 `9506-9516` 再加 `+23`；Bungee 分支 `9537-9541` 再 `-12`；`9543-9551` 把 `+mAltitude` 加回 Y；`9559` 画在 `aShadowOffsetX, aShadowOffsetY+92`。
  - `GameObject::BeginDraw`（`GameObject.cpp:39-46`）`g->Translate(mX,mY)`，所以世界 X = `mX + (mPosX−mX−18) + 23 − 12 = mPosX−7`；Z_21 `visualRootOffset=(−3,−8)`（`actors.json:13373-13377`），故 actor-local spec 应为 **−4**。
- **R52 现状**：`src/Data/GameData/actors.json:13386-13395` 写 `shadow.offsetX=14.0`，evidence（13394 行）写 “world X = mPosX+11 … 漏掉了 GetDrawPos 的 −18”。`src/Level/ActorSceneBridge.cs:294-304` 直接用 `GroundShadowWorldX(state.X)=state.X+VisualRootOffsetX+offsetX = state.X−3+14 = state.X+11`。`ActorDefinitions.cs:512-525`。
- **独立 runtime 复现（两窗逐字相同）**：自然俯冲 Z_21 `X=200 Y=90`、`TargetCol=2 row=0`。`ivis142_*\run.log`：
  - `IVIS DIVE_SHADOW phase=4 alt=2950 itemX=211 itemY=182 scale=0.1 center=(254,200) … srcParamX=193 srcCenterX=236 srcScale=0.1`
  - `alt=2494 itemX=211 … scale=0.1`；`alt=1998 scale=0.101`；`alt=1494 scale=0.473`；`alt=894 scale=0.915`；`alt=398 scale=1.28`；`alt=150 scale=1.463`；`alt=54 scale=1.5`。
  - 即 **Y=182=state.Y+92 正确、scale 曲线 8 档全对**，但 `itemX=211` 比原版 `srcParamX=193` 多 **18px**（itemX−state.X=+11，应为 −7）；阴影椭圆中心 = item+（43,18）=254，原版应 236。
- **实窗像素佐证**：干净 800 作者截帧 `runs\w5r2_vis_800\w5r2_vis_800_03b_bungee_holding_plant.png`（held alt=144，同场景 Bungee state.X=40,Y=300）。放大裁图 `work\…\ind-review-visual-r142\c_author800_03b_shadow.png` 中椭圆阴影中心约 **(93,407)**，正好落在 R52 预测 (94,410) 而非原版 (76,410)。故这是看得见的 18px 右偏，不是纯数据叫法。
- **影响/要求**：Bungee 每次俯冲/落点/被举/预瞄的随高度影子都整体右移 18px（G6「阴影位置原版」硬门禁）。修复：Z_21 的 `shadow.offsetX` 改为 **−4**（world −7），同步改 evidence；探针应断言 `itemX == state.X − 7`（而非自证 +11）。

### VIS2-02【新 FAIL / G1+G6 层级，高】Bungee 纸靶画在 carrier 之下，原版在 projectile 层（在 carrier 之上）

- **原版层级**：`Board.cpp:6210-6217`：`RENDER_ITEM_ZOMBIE_BUNGEE_TARGET` 的 `mZPos = MakeRenderOrder(RenderLayer::RENDER_LAYER_PROJECTILE, aZombie->mRow, 1)`；`ConstEnums.h:986` `RENDER_LAYER_PROJECTILE=305000`，而普通 zombie body 是 `RENDER_LAYER_ZOMBIE` 级（明显更低）；`Zombie.cpp:5588-5610 DrawBungeeTarget` 是完整纸靶。即原版纸靶**盖在同行 carrier/其它僵尸/植物之上**（同层只在真正的 projectile 之下），也盖在自己绳索之上。
- **R52 现状**：`src/Presentation/Actors/PlantZombieActors.cs:2678-2689` 把 `_bungeeTargetNode` 作为 ZombieActor root 的子 Sprite2D 并设 `ZIndex=-2`（`2685`）。carrier root z = `ActorRenderOrderRules.BattleZIndex(state)` = `row*100+10`（`ActorRenderOrderRules.cs:70-75`，`RowBandZ.cs:34`）；故目标有效 z 相对 EntityLayer = `row*100+8`，**低于 carrier body（10）、ARMS overlay（+2=12）、cargo（+1=11）**。而项目的投影/粒子槽在 `RowBandZ.cs:41 ProjectileSlot=50`。
- **独立 runtime 复现（两窗）**：`IVIS DIVE_ATBOTTOM phase=6 alt=0 X=200 Y=90 targetVis=True targetPos=(10/60) actorZ=10 targetZ=-2 targetAbsZ=8`；`DIVE1` 各档均 `targetZ=-2`；同段 `IVIS DIVE1 … targetPos=(36.25/-465)` at alt2950 与源码线性公式一致（位置已修对，问题只在 z）。作者探针 59 条只测了 target.Visible/节点存在，未测层序。
- **实窗证据**：干净 800 作者图 `runs\w5r2_vis_800\w5r2_vis_800_04b_bungee_descending.png` 放大 `c_800_04b_bottom.png`：底左 Grabbing 的 Bungee 双腿/鞋压在纸靶顶部之上（同图 target 盖住花盆，说明它在 plant 层之上但低于 carrier）；1280 同名图同样可见靶+绳。原版在同位置应是纸靶盖住鞋。我方的独立 at-bottom 截帧（干净阶段）同样看到鞋压纸靶。
- **影响/要求**：这是 5-1 必经的 Bungee 落点预警；层序与原版相反属 G6 可见错误（也应视为 G1 的层序/宽屏无关的绝对层级）。修复方向：把 target 放到与源一致的 **projectile 行层**（例如行带 `ProjectileSlot+1` 级别的 CanvasItem 层/子层，位于 carrier body、ARMS、cord 之上），而不是当前 `actorZ−2`。修后应加一条实际的 CanvasItem z 断言（relative→absolute）而不是只查 Visible。

## 3. 首轮 VIS-01..VIS-05 复核（已关闭的部分）

| 首轮项 | 本轮独立结论 | 实跑证据 |
|---|---|---|
| VIS-01 Cabbage 贴图 | **PASS（修复）** | 两窗 `IVIS CABBAGE_VISUAL fallback=False tex=30x27 hit=True`；`CABBAGE_HIT tick=235 hp=230`；逐帧 `LOB age10..110`（x从147→556，z=-109→-189→…真抛物线）。作者图 `03a` 两窗均叶脉白菜（30×27），不再绿豌豆；弹药仍 40 伤。 |
| VIS-02 绳+纸靶 | **PASS（可见）**，但纸靶 z 另见 VIS2-02 | 自然无 cargo Z_21：`DIVE1` alt2950→54 每档 `targetVis=True`、targetPos 从 (36.25,−465) 到 (10,60) 与源码 `DrawBungeeTarget` 曲线一致；`cord=True cordZ=-1 cordAnchorY` 随 alt 递减（2950→−2941；54→−45），`cordOwnerY=90`。作者 1280 `04b` 可见红绳、800/1280 `04b` 可见纸靶。有 cargo/preview 时 target 隐藏（preview log `PV_BUNGEE … targetVisible=False`）。 |
| VIS-03 Bungee 影子 | **部分 PASS / X 新 FAIL（VIS2-01）** | 影子已生成：两窗 `scale` 8 档曲线与 `PvzpAnimateCurveFloat(2000,100,alt,0.1,1.5,LINEAR)` 逐档吻合（0.1→1.5），Y 固定 state.Y+92；但 X=state.X+11（应 state.X−7），见 VIS2-01。 |
| VIS-04 被举植物影子 | **PASS（修复）** | 真实 AtBottom→Grabbing→Rising；`HELD_RISING alt=144 cabOnBungee=2 cabSpritePos=(0,−149) cabZ=211 carrierZ=210 dynShadow=(0,−144) shadowVisible=True shadowWorld=−93`（sprite 本地）→ 世界阴影 Y=340+(−93)=247 = 原基线391−144（`expectedLiftedWorld=247`）；`HELD_GRAB` 时 `cabOnBungee=1`、`dynamic=(0,0)`。两窗相同。作者 1280 `03b` 可见白菜下方随高度的暗影。 |
| VIS-05 ARMS | **PASS（修复）** | 两窗一致：`CARGO phase=… alt=2398/1494/798/198/54 arms=True armsZ=2 armsVis=True armsClip=anim_raise`；`baseHiddenArms=True/True/True/True baseHiddenCount` 4 个全隐藏；`armsHiddenCount=29`（33 轨只剩 4 个 `*2` 手臂轨）；`carrierZ=110 cargoZ=111` ⇒ arms 绝对 112 在 cargo 111 之上；`HELD_RISING cabZ=211 carrierZ=210`、`arms=True`。作者 1280 `03b` 绿色手压在白菜上、`04b` 1280 的 CONE cargo 外环抱手臂可见。 |

其他回归（同 seed 20261213）：`BATTLE tick=1 pots=25`、两窗相同；Cabbage 目标 Z_01 `spawn x650 y210 hp270` 命中 230；自然 Z_21 被击落后 `plants=26`；强制 `SpawnZombiesFromSky` 两窗都 `SKY count=2 carriers=2 drops=2`（`carrierX=600 Y=125 row=1 alt=3006 related=39 dropX=585 dropY=125 dropImmune=True`），cargo 五档 alt 读取 `cargoImmune=True cargoPhase=Idle cargoSpriteVisible=True`，最后 `cargoImmune=False cargoPhase=Walking`；`sky` 与 `CARGO_END` 两窗一致。

**Preview（R52 DATA 项）独立补充**：chooser 进入时 `PREVIEW count=9`；`Z_21 X=950 Y=50 row=0 alt=36 phase=10 preview=True vis=True inTree=True nodeZ=7 clip=anim_drop spriteVisible=True`，两窗 `PV_BUNGEE cord=True cordVisible=True cordZ=-1 targetVisible=False arms=True`。屏幕投影：800 `screenX=570,Y=50`；1280 `screenX=1003.8,Y=60`（wsOffset133×1.2008）。调用 `AdvanceChooserForTest(40)` 让 chooser 面板完整滑入后，`preserved\chooser_ui_800.png` 与 `chooser_ui_1280.png` 可见：面板在左、右边原版街景预览，Z_21 在最右上（800/1280 均可见）且 `anim_drop`；16:9 面板按 WIDESCREEN r108 左锚（screen x=0），未见新错位。

## 4. 结论与移交

- **W5-M1 第二轮独立视觉验证：FAIL。** 首轮 5 个视觉项的核心修复（白菜纹理、绳/靶、影子缩放/高度、被举影子、ARMS 组）确实完成，作者 59/0 + 双窗同 digest 不假；但 R52 自己新增的两处问题 (VIS2-01/02) 都是实窗可见且违背 G6（影子位置/层序）与 G1（绝对坐标一致），必须修复并再走 fresh 复核，不能以本轮判绿。
- **返修关闭建议**：① `actors.json` Z_21 shadow.offsetX −4，删掉 evidence 的 “world X=mPosX+11”，并加断言 `shadowItem.X == state.X − 7`；② target 改到 projectile 行层并在测试中断言 absolute z 大于 carrier root/arms，并用 800/1280 的 at-bottom 截帧人工看「靶在鞋上」；③ 作者 R49 probe 的 59 条目前没有覆盖这两处（仅节点存在/位置），加断言。
- **未做/边界**：本席只做视觉/坐标/宽屏；未重跑 Core/构建/validate/gates（lead/其余席负责），未复核 15 项中的非视觉项，也未做 5-2..5-10、5-5 BungeeBlitz。全 10 波自然流程与赏金/存档以作者 59 条 + 两窗真实运行作旁证；本席独立探针的 sky drop 是反射强制调用 `SpawnZombiesFromSky()`（真实组件绑定）。
- **本席产物**：`D:\all\项目\DSH工作区\work\w5-research\ind-review-visual-r142\`：`scratchproj\src\Dev\IndR142VisualProbe.cs/.tscn`（外部副本）、`run-probe.ps1`、`runenv\ivis142_{800,1280}\run.log`、`out\ivis142_*`（部分带 chooser 残留）、`preserved\chooser_ui_{800,1280}.png`、`c_author800_03b_shadow.png`、`c_800_04b_bottom.png`、`c_800_atbottom.png`。仓库内仅本文件新增。
