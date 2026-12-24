# W5-M1 第十三轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review13-visual`（独立只读；未参与 R49–R73 制作，也未参与前十二轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review13`。
> 项目：`D:\all\项目\PVZGodotZP`；`HEAD=f20f53bba83f19c9a97be67be2a4064c1ea6e8e2`（f20f53b，R73）。开工 `git status --short` 为空；收尾仅有同期 DATA/MECH 席未跟踪报告（非本席）。本席未改 production/test、未 commit；仓库内唯一新增为本文档。
> 原版：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。runner：lead 指定的 `work\r142-chooser-rerun.ps1`；独立探针 runner `work\r142-review13-visual-scratch.ps1`（仓库外）。
> 环境：Windows 真窗（非 headless）、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、en、800×600 与 1280×720 `-Wide`（可见 1066×600）、无 HD、非全屏。
> 已读：FIDELITY_GATES、USER_BUG_LEDGER（§6 V0–V9 与 A/B/F/G）、WORLD5_SCOPE、W5_M1_R49/R50/R52/R54/R56/R58/R60/R62/R64/R66/R69/R71/R73；W5 前十二轮三审 VISUAL 全文与 MECH/DATA 结论；R73 diff 与相关源函数。

## 0. 结论（先给 lead）

**FAIL — 第十三轮视觉 / 坐标 / 宽屏席找到 3 个新 FAIL；R73 主路径（新快照 production resume、legacy 回放、plants-first、Blover pre-gate）双窗独立复验均 PASS。**

| 编号 | 级别 / 门 | 结果 | 摘要 |
| --- | --- | --- | --- |
| **REVIEW13-VIS-01** | 中（G4/G6 种植预览坐标；5-1 每个可种格都有盆 → 必然可见） | **新 FAIL** | 选卡后空盆格的地面半透明种植格 ghost（`_plantGridPreview`）只加静态 `PlantDrawHeightOffset`，没有加 `PlantFlowerPotHeightOffset`。源 `CursorObject.cpp:323` 的 `PlantDrawHeightOffset(mBoard, nullptr, seed, gridX, gridY)` 会读到该格真实的盆并加盆偏移。双窗实测：Cabbage-pult ghost 比真实种下的 ActorSprite 低 **5px**，Chomper 低 **10px**（正是两者盆偏移 −5/−10，符号相反于应有）。 |
| **REVIEW13-VIS-02** | 中高（G7 快照 / G1 tick 序；需要「旧快照 replay 通过早验证、late validation 失败」） | **新 FAIL** | R73 在 `ReplayMidlevelSnapshot` 把**共享** `_bridge.PreserveLegacyInsertionTickOrder` 置为 legacy；若该旧快照随后在 late 状态校验失败，`LevelScene.TryRestorePendingResume` 的 fail-closed `RebuildActorsAndRuntime()` 复用同一 `_bridge`（只 `Clear()`，从不重置该 flag）→ 新的 fresh runtime `PlantsFirstTickOrder=true` 但桥仍是 legacy tick 序。双窗实测：重建后的「fresh」5-1 本局真实 Sunflower 计时器 702→**702**（旧 Bungee 先抓；对照 fresh 702→**701**），且此刻 `TryCaptureMidlevelSnapshot` 还写 `PlantsFirstTickOrder=true`（与实际 legacy 桥相矛盾的错标快照）。 |
| **REVIEW13-VIS-03** | 中（G1 双窗等价；W4 既有宽屏 HUD 设计，非 R73 引入） | **新 FAIL（需 lead 裁决）** | 宽屏为把 HUD 阳光计数器贴屏幕左边，`LevelScene.Widescreen.cs:130` 把 `runtime.SunCollectTarget` 从 (45,30) 改为 (−88,30)；而 `LevelRuntime.Update.cs:177-196` 的 collected 阳光飞行/到账正用这个 target。双窗同一 seed/同一 3 次点阳光动作下：到账延迟 800=[80,85,90] ticks、1280-Wide=[86,90,94] ticks；同一 N 步后 `Sun`/`SunCollectedCount`/`BattleTick` 分叉（800 在 totalSteps 1961 时 125 阳光；wide 需 1965 步，差 4 ticks）。这违反 FIDELITY_GATES G1「同 seed 双窗非 UI 事件/digest 完全相等」的字面。WIDESCREEN.md §7 只记录「SunCollectTarget 为 content 坐标」但未见对其影响玩法到账时序的裁决；该来源是 W4 既有设计。 |

本轮只裁 5-1 的视觉 / 坐标 / 宽屏与 R73 直接回归；全项目发布仍由 lead 综合其他两席与全量门禁。

## 1. 本轮 fresh 实跑基线

| 检查 | 本轮实测 | 证据 |
| --- | --- | --- |
| 主仓构建 + `R49W5M1Probe` 800×600（lead runner，首次带 build） | runner exit0；**1479 行**；**104 PASS / 0 FAIL**；`R49 VALUES pass=89 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=2 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；battle digest `9C054AD5209480E2 len=1068`；visible=800×600 window=(800,600) | `runs\w5rev13vis_800\run.log:15,525,526,1171`；30 png |
| 同探针 1280×720 `-Wide -NoBuild` | exit0；1476 行；**104 PASS / 0 FAIL**；VALUES 同字段同值；同 digest；visible=1066×600 window=(1280,720) | `runs\w5rev13vis_1280\run.log:15,525,526,1171`；30 png |
| 本席独立探针 `W5Review13VisualProbe` 800×600 | exit1（门禁因真 FAIL）；2361 行；**33 PASS / 4 FAIL** | `runs\w5rev13vis_p800_final\run.log:1684`；7 png |
| 同独立探针 1280×720 `-Wide` | exit1；2341 行；**32 PASS / 5 FAIL**（多出的 1 条 = VIS-03 宽屏专属） | `runs\w5rev13vis_p1280_final\run.log:1684`；7 png |
| 静态门禁（主仓 fresh） | `CoordinateGate.ps1` **PASS 202 files**；`LevelIdGate.ps1` **PASS 183 files** | `work\w5-review13-visual-r141\coordinate-gate.log`、`levelid-gate.log` |
| 工作树 | 主仓只有同期 DATA/MECH 两份未跟踪报告 + 本报告（`git status --short`）；`git diff --check` 无输出；HEAD f20f53b… | 本会话命令 |

**实看截图（fresh）**：800/1280 各 `01_intro`（屋顶、砖房烟囱、天空）、`01c_chooser_preview_bungee_shadow_on`（天空 9 只 preview + Bungee 在 row0 上沿可见）、`02_battle_25_pots`（25 盆 5×5）、`03a_cabbage_flight`（真实叶脉 Cabbage 在飞）、`03b_bungee_holding_plant`（ARMS 压着被举 Cabbage、脚下有阴影、绳索/吊线）、`03l_held_blover...`（Blover 已在抓取中消失，Bungee 仍在 Grabbing 且纸靶留在左下）、`04b_bungee_descending`（天空 Bungee + 红绳 + 纸靶 + 吊货）。宽屏可见左侧砖房/绿树扩展与顶部 HUD 贴左、Menu 贴右；`V wide presentation` 实测 `scenePos=133,0 == wsOffset`（800 为 0,0），`W sun collect target` 实测 wide `SunCollectTarget=-88`。

## 2. R73 复核（独立探针，双窗 PASS）

### 2.1 新快照 live 路径（含真实 `LevelScene._Ready` production resume）

本轮没有用状态注入做快照：真实 5-1 chooser（选中 `CABBAGE_PULT,SUNFLOWER,CHOMPER,POTATO_MINE,BLOVER,CHERRY_BOMB`）→ 进入自然 Battle → 每个 Step 用生产 `rt.CollectSunAt(new Vector2(s.X,s.Y))` 点真实天空阳光，直到 `Sun=125`（`collected=3`，`battleTick=1962/1966`，800/1280）→ 真实 `SelectBattleCard(CABBAGE_PULT)` + `TryPlantSelected(0,2)`（`sun 25, resumeActions=6`）→ 12 tick → `TryCaptureMidlevelSnapshot`。

- 800：`tick=3062 phase=Battle actions=6 sun=25 plants=1 wave=1 jsonLen=1674 flag=True jsonHasTrue=True`（`…p800_final\run.log:501,507`）；1280：`tick=3066 … jsonLen=1672`（`…p1280_final\run.log:508`）。 **R73 新快照对象/JSON 含 `"PlantsFirstTickOrder":true`**。
- 用生产 `UserProfileStore.SaveMidlevelResume(UserProfileStore.LoadOrCreate(),"5-1",json)` 写入 profile → 新建 `LevelScene`（只设 `_levelId`，seed 由 `PrepareResumeAtStartup` 从 snapshot 读回）→ `_Ready` 调 `TryRestorePendingResume` → 实际出现 `LEVEL resume prompt OPEN … treePaused=True` 与 `_resumePrompt=True`，`Tick=3062/3062`（1280=3066/3066），`PlantsFirstTickOrder=True, bridge legacy=False`（`…p800_final\run.log:557,667,682`）。
- **状态归一化 digest 完全相等**（原 captured run vs production-resumed 新场景；去 handle 编号后按 ActorId/Row/X/Y 排序；含每个 actor 的 Row/X/Y/Health/IsAlive/State/AttackCooldown/OnBungeeState/ShotActive/BungeePhase/BungeeAnimProgress/Altitude/SquishDisappearCountdown/StateTimer/Chilled/IceTrap + rt.Tick/Timeline/Battle/Sun/Wave/Plants/SunCollected/SkySunsFallen）：`equal=True lenOrig=1229 lenReplay=1229`（`…:683`，两窗）。
- **整屏像素 A/B**：capture 截图 vs production-resumed「Continue」后截图，`changedPixels=0`（800: total=480000；1280: total=921600；`…:691-693`）。实图 `…p800_final_snapshot_new_midbattle_original.png` 与 `…_resumed.png` 同。
- `ContinueFromResumePrompt("r13v")`（生产 handler）关闭 prompt、解除 tree pause；`_resumePrompt=False`，tick/flag 不变；再 `Step()` 20 次后，与**全新直接 `ReplayMidlevelSnapshot(snap)` 再走 20 tick** 的归一化 digest 仍相等（`…:841`）。`LoadMidlevelResume` 清空（`…:854` PASS）。
- 说明：800 与 1280 的 tick 差 4（3062 vs 3066）来自 §3.3 的 W 节宽屏 sun-to-HUD 到账差，不是 R73 snapshot 逻辑的窗口差；**同窗内**原 run vs replay 的 equality/像素=0 成立。

### 2.2 legacy（旧/缺字段=false）回放实际生效

- 在 fresh 5-1 runtime 上设 `_plantsFirstTickOrder=false` 且 `bridge.PreserveLegacyInsertionTickOrder=true`（模拟旧 runtime）→ 自然走到 Chooser tick 676，`TryCaptureMidlevelSnapshot` → **`PlantsFirstTickOrder=false`，JSON 不含该字段**（`…p800_final\run.log:932`；1280 同行号）。
- 新 fresh `LevelScene` 调 `ReplayMidlevelSnapshot(oldChooserSnap)` → 成功 `phase=Chooser tick=676 flag=False legacy=True`（`:1083`；两窗）。
- **真正证明 legacy tick 序（作者 R73 只验了 plumbing/Chooser 记忆）**：在该 resumed-false 会话里 `ConfirmChooser`→Battle，先 bridge.Spawn 旧 Z_21 AtBottom(row0,x360,targetCol4,timer0)，再用真实 CARD 在 pot(4,0) 种 Cabbage 并把 `AttackCooldown=1`；`Step()` 后：旧 Bungee 先抓 → **`ShotActive=false, cd=1, OnBungeeState=1, phase=7`**（若 plants-first 则 ShotActive=true/cd 286..300）→ `shot=False cd=1` PASS（`:1154`；1280 同行号）。随后 recapture 仍 false/omit（`:1155`）。对照 §3.2 的 fresh 控制 702→701。

### 2.3 Blover pre-gate / plants-first / 既有回归

- 真卡 BLOVER(2,4)：自然 50 tick 到 DOINGSPECIAL(cd200)；150-tick AtBottom Bungee 抓取后 cd=50；50 tick 逐值 `49…0`、随后 `−1` 在 **grab+51** Die，`StateTimer` 恒 0、Bungee 仍 Grabbing（无双重扣减）→ PASS（`…p800_final\run.log:329,337`；1280 同行）。
- fresh live 5-1 plants-first：旧 Z_21 Bungee 先 Spawn（handle 73）→ 真卡 Cabbage（handle 74）`AttackCooldown=1` → 一 Step 后 `ShotActive=True, cd=291, OnBungeeState=1, phase=7`（`:342`；1280 同行）。
- 主仓 R49 双窗 104/0 与 VALUES/digest 同值（§1）；前十二轮既有视觉断言（层序、影子、Bungee、chooser preview 等）仍全过。

## 3. 新 FAIL（本轮实证）

### 3.1 REVIEW13-VIS-01 — 空盆格种植格 ghost 漏 `PlantFlowerPotHeightOffset`

**证据（双窗同值，800 行号 / 1280 同行）**

1. 真 5-1 real chooser→Battle，25 盆；`SelectBattleCard(CABBAGE_PULT)`，`_demoPointer=(40,375)`（实测 `PixelToGridY(40,375,Roof,5)=2`，即空盆格(0,2)）；等 2 帧。`_plantGridPreview.Visible=True, _plantCursorGhost.Visible=True, gridPos=40,340, gridY=340`（`…p800_final\run.log:176`；failing 断言 `:181`）。
2. `TryPlantSelected(0,2)` 真实种下（真卡、真实盆）。同一格：**`_plantGridPreview.GlobalPosition.Y=340.000`**；真实种下 `P_33` 的 `ActorSprite.GlobalPosition.Y=335.000`（`cabStateY=340, sprite.Position.Y=-5, def.PlantDrawHeightOffset=0, def.FlowerPotHeightOffsetY=-5`）→ **预览比真实低 5px**（`…:180` OBS，`:181` FAIL；1280 同 `340 vs 335`，x 带 root 133：previewGlobal=(173,340)）。
3. Chomper：`_demoPointer=(120,300)` → grid(1,1) `previewGlobalY=235.000`；真实种下 `P_07` sprite `GlobalPosition.Y=225.000`，`def.FlowerPotHeightOffsetY=-10` → **预览低 10px**（`…:187,188`；1280 同）。
4. 实看截图（两窗）：`…p800_final_cursor_grid_preview_cabbage_on_pot.png` / `…_chomper_on_pot.png`（半透明格 ghost 与鼠标 held ghost 都在）；`…p1280_final…` 同。

**原版对照 / 根因**

- PvZ `Lawn\CursorObject.cpp:279-327` `CursorPreview::Draw`：`:323 aOffsetY = PlantDrawHeightOffset(mBoard, nullptr, aSeedType, mGridX, mGridY)`；`Plant.cpp:3538-3580` 从 `theBoard->GetFlowerPotAt(theCol, theRow)` 找到空盆 → 当 seed != FLOWERPOT 时 `aHeightOffset += PlantFlowerPotHeightOffset(theSeedType,1.0f)`。`:3486-3536` 表：Chomper/Plantern −10，Cabbage-pult 等默认 −5（scale 1 时 aScaleOffsetFix 项抵消）。
- 项目 `src\Level\LevelScene.cs:2429-2435`：`var cell = new Vector2(GridToPixelX(gridX), GridToPixelY(gridX,gridY,Terrain)+plantHeightOffset); _plantGridPreview.SetPosePosition(cell);`；`plantHeightOffset` 来自 `:2321-2326 PlantCursorHeightOffset` = `definition.PlantDrawHeightOffset`（不含盆）。`LevelPlantPoseView.SetPosePosition`（`src\Level\LevelPlantPoseView.cs:261`）只加 cache origin delta `_visualOffset`。真实 live actor 则走 `src\Presentation\Actors\Actor.cs:454-463 PlantDrawHeightOffsetFor`，`if (host.HasFlowerPotAt(column,state.Row)) height += state.Definition.FlowerPotHeightOffsetY` ——所以**只有预览 ghost 丢了这一项**（鼠标 held ghost 源也用 board=null/col−1，不用改）。
- 只是 preview 的绘制原点，不改 State.Y/碰撞/命中；但 5-1 所有合法种植格都是预置空盆，所以每次选卡 hover 都能看到 ghost 比真实低 5/10px（G4/G6）。

**返修方向（不改代码，仅描述）**：在 `UpdatePlantCursorPreview` 计算 `cell.Y` 时，当目标格 `gridX,gridY` 的可种判定为 OK 且存在活 FlowerPot（或 owner 查询）时，给 `plantHeightOffset` 加 `identity` 对应的 `FlowerPotHeightOffsetY`（FLOWERPOT 自己不要加）；或复用一个「board 感知」的 `PlantDrawHeightOffset` 纯函数。补两窗 CursorPreview 断言：空盆 Cabbage −5 / Chomper −10、无盆/无盆偏移 seed 为 0。

### 3.2 REVIEW13-VIS-02 — 旧快照 late-fail 后 `RebuildActorsAndRuntime` 不重置共享 bridge 的 legacy tick 序（R73 新引入）

**复现（production 路径，双窗同值）**

1. 取 §2.2 的合法 legacy Chooser snapshot（JSON omit `PlantsFirstTickOrder`，`Sun=0`、Tick 676）；`LevelMidlevelCodec.TryParse` 后仅 `tampered.Sun += 1`（→1）再 `Serialize`；`UserProfileStore.SaveMidlevelResume(profile,"5-1",tamperedJson)`；新建 `LevelScene`（`_levelId=5-1`）AddChild→`_Ready` 的 `PrepareResumeAtStartup`（`resume found level=5-1 tick=676 … sun=1`）→ `TryRestorePendingResume`。
2. 日志实测：`WARNING: LEVEL resume replay failed: resume replay state mismatch: phase=Chooser/Chooser … sun=0/1 …; clearing slot and starting fresh`（`…p800_final\run.log:2211`）。之后 `_resumePrompt=false, phase=Intro, tick=0, resume slot cleared`（fail-closed 行为本身 PASS，`:1262,1272`）。
3. **但**此时：`rtF.PlantsFirstTickOrder=True` 且 `bridgeF.PreserveLegacyInsertionTickOrder=True`（OBS `:1270`；FAIL `:1271`）。**两条都成立**，等于 runtime 的「source plants-first」标志与实际桥行为不一致。
4. 继续该 fresh 重建的 5-1：Intro→Chooser（自然，tick 676 左右）→ConfirmChooser→Battle：`Sun=50`（未注入）；`bridge.Spawn Z_21 AtBottom row0 x360 targetCol4 timer0`（旧 handle 271，探针夹具只作现场见证）；真实 CARD **SUNFLOWER (4,0)**（cost 50，未注入，handle 272；`StateTimer=702`）；`rtF.Step()`：**`timer 702→702`，`OnBungeeState=1`，`phase=7(Grabbing)`，`sun=0`**（OBS `:1353-1355`）。
   - A/B 对照：同一 seed/同一 Chosen/同样从不注入的自然 50 阳光种 SUNFLOWER 的**全新 untouched** 5-1：**`timer 702→701`，`OnBungeeState=1`，`phase=7`，bridge legacy=False**（OBS/PASS `:1515-1517`）。R12V 的 Cabbage 见证与 §2.3 的 fresh 也一致。→ 说明重建后的「fresh」会话实际按 **legacy 插入序**（旧 zombie 先 tick）在跑，较原版 plants-first 少了植物在抓取 tick 的更新。
5. 错标：在该重建 runtime 上 `TryCaptureMidlevelSnapshot` 得到 `snapshotFlag=True` 且 JSON 含 `"PlantsFirstTickOrder":true`，而 `bridgeLegacy=True`（OBS `:1356-1357`；PASS `:1356`（NEW FAIL evidence））。后续如果再被当作新快照按 plants-first 回放，会与捕获时的 legacy 路径不一致（潜在复现/读档分叉）。

**原版 / 根因**

- `src\Level\LevelRuntime.Midlevel.cs:189-195`：在早期 Validate/level/seed/chooser/Dave/fresh-guards 之后、**重放循环之前**执行 `_plantsFirstTickOrder = snapshot.PlantsFirstTickOrder; orderBridge.PreserveLegacyInsertionTickOrder = !_plantsFirstTickOrder;`；但 replay 后半段 `:324-375` 的状态比对/ScaryPotter/Dave 等仍可 `return false`（或抛异常 `:389-393`），**失败不恢复**该字段/桥 flag。
- `src\Level\LevelScene.cs:5739-5742`：replay 失败 → `ClearCurrentLevelResume("invalid-resume"); RebuildActorsAndRuntime();`。
- `LevelScene.cs:1189-1246` `RebuildActorsAndRuntime`：`_bridge.Clear()`（`:1225`）后 `new LevelRuntime(… _bridge …)`（`:1246`）；`_bridge` 是 `_Ready` `:519` 创建的**同一个实例**，全仓对 `PreserveLegacyInsertionTickOrder` 的赋值只有 `LevelRuntime.Midlevel.cs:195`（以及其他席读/断言），**Rebuild 从不复位**。
- `src\Level\LevelRuntime.cs:445-449`：新 runtime `private bool _plantsFirstTickOrder = true`。所以 Rebuild 后新 runtime 认为 true，桥仍是上次失败 replay 留下的 true(legacy)。完整 R73 头文件注释宣称的「拒绝的 replay 不污染当前 bridge / fresh session 默认 source」在这条 late-fail 路径上不成立。
- 触发面：旧/缺字段（false）快照**通过早验证但在 late 摘要/动作/异常处失败**（例如旧构造器版本、损坏/被改过的旧存档、未来不兼容字段）；正常合法旧快照（golden 30 + 本席 legacy 回放）不触发。这是 R73 新引入的状态泄漏（R71 之前桥从不因 replay 改变）。

**返修方向（仅描述）**：在 `RebuildActorsAndRuntime` 建立新 runtime 前/后把 `_bridge.PreserveLegacyInsertionTickOrder` 重置为 `!_plantsFirstTickOrder`（新 runtime 默认 true → false），或让 bridge 的 tick 序由 runtime 的 `PlantsFirstTickOrder` 唯一驱动（例如每次 Tick 读 runtime 标志），并在 `ReplayMidlevelSnapshot` 失败时回滚 `_plantsFirstTickOrder`/bridge flag；另在 `TryCaptureMidlevelSnapshot` 直接由同一份状态写字段。补一条 late-fail → fresh rebuild → tick 序/捕获字段 的回归（可用本报告的 Sun+1 chooser 快照）。

### 3.3 REVIEW13-VIS-03 — 宽屏 HUD 锚定改了 `SunCollectTarget`，collected 阳光到账 tick 随窗口不同（G1）

**实测（最终探针 W 节，双窗同 seed 20261213、同 Chosen、同「出现即点」3 次天空阳光，无任何注入）**

| 观测 | 800×600 | 1280×720 Wide |
| --- | --- | --- |
| visible / LevelScene rootX | 800×600 / 0 | 1066×600 / 133 |
| `rt.SunCollectTarget` | `(45,30)` | **`(−88,30)`** |
| 三次天空阳光 spawn 的 BattleTick（完全相同） | 591 / 1187 / 1872 | 591 / 1187 / 1872 |
| 三次 `CollectSunAt` 的 pos（相同） | (411,60) / (522,60) / (646,60) | 同 |
| 采集→到账的 BattleTicks（`_battleSun += value` 实际发生） | **80 / 85 / 90** | **86 / 90 / 94** |
| 同策略到 Sun=125 所需总 Step（`totalSteps`） | **1961**，battleTick=1962 | **1965**，battleTick=1966 |
| `W G1 SunCollectTarget stays (45,30)` 断言 | PASS | **FAIL**（`:1672`；1280 专属） |

证据行（两窗）：`…p800_final\run.log:1671-1684`、`…p1280_final\run.log:1671-1684`（OBS target / collect #1-3 / latencies / summary）。同一 seed、同一 tick、同一点击位置下，宽屏的 sky-sun 到账晚 4–6 ticks；在相同 Step 数时 `rt.Sun`/`SunCollectedCount`/`BattleTick` 不同（同 1961 步 800 已 125，wide 仍差最后一枚在飞）。本轮 §2.1 的自然 play 快照 tick 也因它 800=3062 vs wide=3066（5-1 正常玩家点阳光即发生，不需特殊机关）。

**根因 / 原版对照**

- `src\Level\LevelScene.Widescreen.cs:120-132` `SyncHudCollectTargets`：`var half=WsOffsetX; _runtime.SunCollectTarget = new Vector2(45f - half, 30f); _runtime.CoinCollectTarget = new Vector2(CoinRules.CoinBankTargetX - half, ...)`——把 HUD 贴屏幕左后的 content 位置写进**同一 runtime**（wide half=133 → −88；800 half=0 → 45）。
- `src\Level\LevelRuntime.Update.cs:177-196` `UpdateSuns` 的 `if (sun.Collected)`：用 `dx = SunCollectTarget.X - sun.X; dy=…; distance=sqrt(dx²+dy²); if (distance < SunCoinRules.CollectArriveDistance) { _battleSun += sun.Value; SunCollectedCount++; remove; continue; } X += dx / CollectStepDivisor; Y += dy / …;`——**到账时间与 `SunCollectedCount` 是玩法状态**，不是纯绘制。宽屏 target 更左 → 到账更晚。
- 源 `PvZ\Lawn\Coin.cpp` 的 `UpdateCollected` 以原版 SeedBank 阳光图标 content 坐标 (原 45,30) 为目标；4:3 分支 `SunCollectTarget=(45,30)` 与其一致。实现为把 HUD 贴屏幕边而改 runtime target，导致 `CoinCollectTarget` 同理（钱币到账也可能受影响，本席只测了阳光）。
- FIDELITY_GATES G1：「同一场景同一 seed 在 800x600 与 1280x720 执行 N tick，比较 actor/tick/X/Y、生成队列、伤害、快照 digest（非 UI 部分全等）」「宽屏只允许改变渲染内容根的显示偏移与 UI 的屏幕锚定」。`WIDESCREEN.md:247` 只说明 SunCollectTarget 是 content 坐标、屏幕落点贴左 HUD；`WIDESCREEN.md` 未见「允许改阳光到账 tick」的豁免。**这是 W4 既有设计（r104/r105）而非 R73 引入**；是否作为本轮返修/记录豁免，请 lead 裁决。若按门禁字面，属于新 FAIL。

**返修方向（仅描述）**：把到账时序与视觉飞行分开：`_battleSun`/`SunCollectedCount` 按原版 content 目标 (45,30) 的距离/到账 tick 记（玩法等价），呈现节点仅把飞行动画的目标屏幕位置挪到贴左 HUD（或用屏幕空间 target 画但把 credit tick 按原版公式驱动）；或让宽屏不走移动 target 的收集飞行路径。补双窗同一 click 序列的 `Sun` 到达 tick/Step 等值断言（本轮 W 节可直接用）。

## 4. 本轮用的新方法/换角度（前 12 轮未覆盖）

1. **真实选卡 hover 空盆→读 `_plantGridPreview.GlobalPosition` 与真实种下 ActorSprite 同一格比较**（Cabbage −5 / Chomper −10）：前十二轮 VISUAL 搜索没有 cursor/grid ghost 测试（grep「光标/cursor/ghost/种植预览」无此内容）。本轮这就是新 FAIL 01。
2. **完全自然的 mid-battle 快照**：无反射注入，只用真实 chooser + Step + 生产 `CollectSunAt` + 真卡种植，写 profile → `LevelScene._Ready` production `TryRestorePendingResume` → `ContinueFromResumePrompt` → **整屏 0 像素差**、归一化 actor 全字段 digest 相等、继续 20 tick 与直接 replay 相等。
3. **让 legacy 模式真正跑起来**：在 resumed-false 的 Chooser 之后真卡 Cabbage cd=1 见证 legacy 插入序 (ShotActive=false/cd=1)，补上作者只验 Chooser plumbing 的空缺；golden 之外为 live legacy 提供真窗证据。
4. **故意制造 mid-replay 的 late validation 失败**（旧 Chooser 快照 Sun+1 → production fail-closed Rebuild）→ 发现共享 bridge flag 泄漏；并用**不注入阳光**的 Sunflower 70→70/70→71 A/B 与错标捕获证明 → 新 FAIL 02。
5. **双窗同策略自然点 3 枚天空阳光，量到账延迟/同 Step 数 Sun** → 新 FAIL 03（G1）。
6. 静态门禁双跑；R49 双窗 104/0 实跑+实看截图；独立探针两窗 33/32 pass（相同核心断言逐条同值，见 §1）。

**探针自纠（不计产品 FAIL）**：初版 `w5rev13vis_p800a` 有 8 FAIL / `p800b` 4 FAIL，其中 `SelectBattleCard` 在 battle 之前的注入被开局重置 sun、`_demoPointer=(40,420)` 属于 roof row3 非 row2、digest 误含 handle 编号（各场景 handle 基数不同）——均为本席探针夹具/断言问题，已修为最终 `p800c`→`p800_final` / `p1280_final`。旧版 `p800a` 的 G 回放失败是注入了 sun 的伪证，已弃用不写入本报告结论。

## 5. 残余 / 未证（不写成 PASS）

- 本席只裁 **5-1**（W5-M1 当前唯一 route 的关）；5-2..5-10 未验（5-5 Bungee Blitz、5-7 Umbrella、5-10 Boss 等后续里程碑）。未验 HD / 中文 / 全屏 / 听感 / 自然通关（其他席/后续）。
- **VIS-02 触发条件**是「旧/缺字段快照通过早验证、在 late 状态/动作校验失败」；正常合法旧快照（golden 30/本席 legacy 回放）不触发。本席未证明任何真实旧存档必然触发，但 R73 明言 rejected replay 不污染 bridge/fresh session 的工程不变量已被该路径打破，且留下错标快照。
- **VIS-03** 仅测 3 次天空阳光采集与 5-1；`CoinCollectTarget` 同类风险未单独量。它是 W4 既有宽屏设计（WIDESCREEN.md §7 已记录 target 值但未记到账 tick 影响），需 lead 决定是否按 G1 判本轮新 FAIL 并返修或正式豁免；本席按门禁字面列 FAIL。
- 本席未重复跑 Core / validate-data / save golden / selftest / 旧回归（其他席范围）；只跑 build 经 lead runner（两轮首次 800 build 成功，最终 scratch 两次 build 成功）与 CoordinateGate/LevelIdGate。
- 快照 parity 的整屏像素比较在「同窗」内为 0 差；800 vs 1280 因 §3.3 的合法时间差，tick 不同（3062 vs 3066），未声称两者 capture 字节/tick 相同。

## 6. 复现命令与证据索引

```powershell
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev13vis_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev13vis_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review13-visual-scratch.ps1 -Tag w5rev13vis_p800_final -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review13VisualProbe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review13-visual-scratch.ps1 -Tag w5rev13vis_p1280_final -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review13VisualProbe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:\all\项目\PVZGodotZP\tools\fidelity\CoordinateGate.ps1
pwsh -NoProfile -File D:\all\项目\PVZGodotZP\tools\fidelity\LevelIdGate.ps1
```

- 主仓 R49 双窗：`D:\all\项目\DSH工作区\runs\w5rev13vis_800\run.log`（1479 行，30 png）、`…\w5rev13vis_1280\run.log`（1476 行，30 png）；关键 `:15,525,526,1171`。
- 独立 R13V 双窗：`…\runs\w5rev13vis_p800_final\run.log`（2361 行，7 png）、`…\runs\w5rev13vis_p1280_final\run.log`（2341 行，7 png；`SUMMARY` 各 `:1684`）。
  - VIS-01：PASS `:176`（ghost 可见），OBS `:180,187`，FAIL `:181,188`（两窗同行号）；截屏 `w5rev13vis_p800_final_cursor_grid_preview_cabbage_on_pot.png`、`…_chomper_on_pot.png`、`…_cursor_planted_cabbage_on_pot.png`（1280 同名 `_p1280_final_`）。
  - VIS-02：OBS `:1270,1354,1357`，FAIL `:1271,1355`，control PASS `:1517`，fail-closed PASS `:1272`（两窗）；日志 `…:2211`（800）为 `LEVEL resume replay failed: resume replay state mismatch … sun=0/1 … clearing slot and starting fresh`；截图 `…p800_final_leak_failed_resume_fresh_rebuilt_legacy_tick.png`。
  - PASS 复核：`:337`（Blover）、`:342`（fresh plants-first）、`:507`（new snapshot）、`:682-693`（production resume/pixel parity）、`:841`（+20t）、`:932,1083,1154,1155`（legacy）。
  - VIS-03：`:1671-1684`（两窗 W 节）；wide 专属 FAIL 在 1280 `:1672`。
- 独立探针源（仓库外、scratch-only）：`work\w5-review13-visual-r141\scratchproj\src\Dev\W5Review13VisualProbe.cs` / `.tscn`；runner `work\r142-review13-visual-scratch.ps1`（与 lead runner 隔离口径相同，只把 project 指向本轮 HEAD 源逐文件镜像的 scratchproj；`src\Level\LevelRuntime.Midlevel.cs` 等 SHA 与主仓一致）。scratch 源清单 = 主仓 `src` 1387 文件 + 本席 `W5Review13VisualProbe.*`。
- 关键源码：`src\Level\LevelScene.cs:519,1189-1246,2321-2326,2429-2435,5739-5742`；`src\Level\LevelRuntime.Midlevel.cs:189-195,324-375,389-393`；`src\Level\LevelRuntime.cs:441-449`；`src\Presentation\Actors\Actor.cs:450-463`；`src\Level\LevelPlantPoseView.cs:261`；`src\Level\LevelScene.Widescreen.cs:120-132`；`src\Level\LevelRuntime.Update.cs:177-196`。
- 原版：`PvZ\Lawn\CursorObject.cpp:279-327`（:323）；`PvZ\Lawn\Plant.cpp:3486-3536,3538-3581`；`PvZ\Lawn\Board.cpp:4981-4995`；`PvZ\Lawn\Plant.cpp:2519-2543`。
- 静态门禁：`work\w5-review13-visual-r141\coordinate-gate.log`、`levelid-gate.log`。

**最终判定：第十三轮视觉 / 坐标 / 宽屏席 FAIL（3 个新 FAIL：REVIEW13-VIS-01 种植格 ghost 盆偏移缺失、REVIEW13-VIS-02 R73 late-fail 后 bridge legacy tick 泄漏、REVIEW13-VIS-03 宽屏 SunCollectTarget 改到账 tick；R73 三个主修复本身双窗独立复验 PASS）。**
