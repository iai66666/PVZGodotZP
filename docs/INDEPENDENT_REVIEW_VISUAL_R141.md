# 独立验证报告 — 视觉 / 坐标 / 宽屏派（R141 / W4）

> Timeline：`tree=tree-cfd2d76d909797a1`，`task=independent-review`（视觉席位）。
> 只读独立验证：**未改 production/test、未 commit**；只新增本报告。工具脚本/截图/隔离档均在 `D:\all\项目\DSH工作区\work` 或 `runs`（不在主仓）。
> 受审快照：`git rev-parse HEAD = 752aec645285b43ed0fbce39aaf17be6a93d47b5`（752aec6），`git status --porcelain` 0 行。
> 构建：审查时 `dotnet build PVZGodotZP.csproj --nologo -v q` → 0 个错误（103 个既有 warning），BUILD_EXIT=0。
> 时间：2026-12-24 00:06–00:2x +08:00。此文件是**当前进度/阶段性发现**（lead 要求先落盘）；标 UNVERIFIED 的项在本报告末尾仍未计入 PASS。

## 0. 结论速览（当前）

- **发现 2 项视觉/宽屏 FAIL（新问题，均未在实现者/集成门禁报告中登记）**：
  1. **F1（16:9 雾右缘缺口）**：所有 fog 关（4-1..4-9）在 1280x720 宽屏下，最右侧约 18.3 内容 px（窗口约 22 px）没有雾；fog 绘制最远到 stage x=915，而 16:9 可见内容是 [-133.33, 933.33]，形成一条贯穿全高的清晰竖直缺口（`runs/ivis_42_169/ivis_42_169_4-2_battle_fog_100ticks.png` 等）。
  2. **F2（4-10 intro 雨相对原版整体错位 200–300 px）**：`DrawRain` 的 `aBoardOffsetX = mBoard->mX/100*-100` 在移植里只喂了 `BoardShiftX`（只用于 house-entry），没有包含 intro 镜头平移对应的 `mX = -StageCameraX`；4:3 t=0 期望 −200、实际 0，右移结束（t≈3500）期望 +300、实际 0。
- 其余已跑项目（R159/R155/R141Fog/R156/R113 dave、W4 各关探针、保龄球 R60/R40、以及真实窗口取帧的 4-10 Dave 1101 / preview18 / 战斗雨闪、1-5 实机 auto-demo）目前 **未发现其它可复现视觉/宽屏失败**。已验/未验见 §4/§5。
- **发布判定（当前）**：不具备通过三遍独立验证的条件（存在 FAIL）。任何一处 FAIL 按 FIDELITY_GATES §4 应打回修复并全量重验。

## 1. 方法（不是复述实现者自述）

1. 先读 `docs/FIDELITY_GATES.md`（§2 G1–G7、§4、§7）、`docs/USER_BUG_LEDGER_W1_W3.md` 全文 440 行、`docs/W4_INTEGRATION_GATES_R141.md`、`W4_LEVEL41..410_R141.md`、R141 actor 文档（POGO_MAGNET / PUMPKIN / BLOWER_BALLOON / CACTUS / SPLITSTAR_DIGGER / VASEBREAKER / AUDIO_W4 / FOG / TACO_REWARD / STREET_DUCKY / SUBTITLE_WIDESCREEN / BOWLING_HITBOX / BOWLING_LAYER）。
2. 在 HEAD 752aec6 重新 build；每个 tag 都用 `work/r142-chooser-rerun.ps1` 的**新隔离 APPDATA/PVZ_PROFILE_PATH**、`-Locale en -NoBuild`，真窗口运行（非 headless）。800x600 与 1280x720（-Wide）各跑并读取 run.log 的 SUMMARY/FAIL/DIGEST。
3. **补 R159 没覆盖的视觉链路（新方法）**：R159 只做 runtime/手动 tick 数值和 5 张快照，**没有真实走过 Dave→street preview→battle 的镜头 / 18 只预览入镜**。我用只读外部脚本 `work/ivis-live-capture.ps1`（不改仓库），以真实 `LevelScene.tscn --level=4-10`（PVZ_PROFILE_PATH 用隔离的 Level40、全解锁档）加内置 `StartupFrameCapture`：`--start-tick=6000`（跳过 Dave 对话、定位到 street preview）与 `--start-phase=battle`，`--capture-fps=2..3 --window-size=1280x720`。捕获的是**真窗口 viewport 1280x720 / visible 1066x600** 的帧，存 `runs/ivis_live410_preview_169/frames`、`ivis_live410_battle_169/frames` 等（frames.json 有 time/phase）。
4. 同法真实捕获 1-5：`--level=1-5 --start-phase=battle --auto-demo`（真实 LevelScene、自动从传送带选卡并逐行发射 WALL_NUT）20s@2fps，800x600 与 1280x720。
5. 截图检查用放大裁切（`work/ivis_fog_right_crop.png`、`work/ivis_preview_crop*.png`、`work/ivis_bowl_nut_crop.png`），判断玩法只用 `ActorInstance.X/Y、ZIndex/effectiveZ、RenderOrder` 等绝对坐标/数值，不用屏幕像素做判定原则。

## 2. 实际运行结果（全部是本代理新跑的 tag）

| 探针 | 800x600 | 1280x720 -Wide | 关键结果原文/摘要 |
|---|---|---|---|
| R159World4Level410Probe | `ivis_410_43` exit0 | `ivis_410_169` exit0 | `R159 STORMY410 SUMMARY tag=ivis_410_43 pass=47 fail=0 seed=20261213 wide=False`；169 `pass=47 fail=0 ... wide=True`；`stormyResets=2 thunder=4` |
| R155PogoMagnetProbe | `ivis_155_43` exit0 | `ivis_155_169` exit0 | `R155 SUMMARY pass=29 fail=0` 两窗；DIGEST 除 wide 外逐字段相同（magState=27 magTimer=999580 … p2Alt=21.375 p2MaxAlt=59 p4Hp=480 p3Hp=480 hTall=8000） |
| R141FogProbe | `ivis_fog_43` exit0 | `ivis_fog_169` exit0 | `R141 SUMMARY pass=63 fail=0` 两窗；digest battle `F4C94990584C30EA`, after `680669F1E4DD841E`, offsetBits=1015545856 left=5，scene-battle 16:9 `rootX=133` |
| R156BowlingLayerProbe | `ivis_156_43` exit0 | `ivis_156_169` exit0 | `R156 SUMMARY ... checks=33 failures=0 zs=7,17,27,37,47`（两窗均输出此串；探针以数值 Z 为主，无截图） |
| R113LevelFeelProbe -Mode dave | `ivis_dave_43` exit0 | `ivis_dave_169` exit0 | `R113 SUMMARY case=dave ... checks=18 failures=0` 两窗；169 `ADVICE_CLICK_SHOVEL contentRect=(177,522),(446,54) centerContent=400.00 centerScreen=533.00 expectedScreen=533`；MoreSun `centerContent=400 centerScreen=533`；4:3 center=400 |
| R143 4-1 | `ivis_41_43/169` | exit0 | `R143 LEVEL41 SUMMARY ... pass=14 fail=0 seed=20261213` 两窗 |
| R145 4-2 | `ivis_42_43/169` | exit0 | `R145 LEVEL41 SUMMARY ... pass=14 fail=0` |
| R148 4-3 | `ivis_43_43/169` | exit0 | `R148 ... pass=14 fail=0` |
| R149 4-4 | `ivis_44_43/169` | exit0 | `R149 ... pass=14 fail=0` |
| R146 4-5 Vasebreaker | `ivis_45_43/169` | exit0 | `R146 VASEBREAKER SUMMARY ... pass=50 fail=0` |
| R152 4-6 | `ivis_46_43/169` | exit0 | `R152 ... pass=14 fail=0` |
| R154 4-7 | `ivis_47_43/169` | exit0 | `R154 ... pass=14 fail=0` |
| R157 4-8 | `ivis_48_43/169` | exit0 | `R157 LEVEL48 SUMMARY ... pass=14 fail=0` |
| R158 4-9 | `ivis_49_43/169` | exit0 | `R158 LEVEL49 SUMMARY ... pass=13 fail=0` |
| BowlingOriginalR60Probe（1-5 命中边界/原版） | `ivis_bowl60_43` exit0 | `ivis_bowl60_169` exit0 | `BOWLING60 INFO SUMMARY checks=15 failures=0` 两窗；`firstHitTick=153`、hit 后 `bodyAfter=270`（原版数值断言） |
| BowlingR40Probe（1-5 视觉/shadow/ghost） | `ivis_bowl40_43` exit0 | 未跑 | `R40 BOWLING PROBE DONE checks=74 pass=74 fail=0 skipped=0 captures=7`；含 `_bowlingShadowLayer is the first child ... before every nut body` |

日志路径均为 `D:\all\项目\DSH工作区\runs\<tag>\run.log`；截图在 `runs\<tag>\`。

### 2.1 真实窗口 4-10 链路（补 R159 的视觉空白）

- `ivis_live410_preview_169`：frames=15，5.01s；frame_0000 phase=Intro，`LEVEL start-tick=6000 -> phase=Intro timeline=6000`；日志 `LEVEL street preview actors=18 type=Z_01 types=[Z_01x7(c=54),Z_02x4(c=29),Z_03x2(c=16),Z_11x1(c=0),Z_16x1(c=5),Z_17x1(c=6),Z_18x1(c=7),Z_19x1(c=5),Z_20x0(c=0)]`；`frame_0000.png` 实际看见 **18 只** 街道预览（含鸭圈 Z_11、气球、Pogo、桶帽、撑杆等；Z_20/YETI 为 0）。随后 LawnLay→Ready→Battle 帧均出现（frames.json phase）。**源算术核对**（不是只看移植日志）：CutScene.cpp:561-569 Stormy Night adventure 的 cap=18；本关候选计数 54/29/16/5/6/7/5，total=122；逐类 `num*18/122` clamp[1,num] = 7,4,2,1,1,1,1 合计 17，再 CutScene.cpp:555-558 StageHasPool 强制 DUCKY_TUBE 1 只 → 18（与日志 `Z_01x7,Z_02x4,Z_03x2,Z_16x1,Z_17x1,Z_18x1,Z_19x1,Z_11x1` 逐项吻合；首轮无 Yeti 波表 → Z_20 0）。
- `ivis_live410_preview_43`：6 帧/3s，`LEVEL start-tick=6000 -> phase=Intro timeline=6000`（4:3 对照）。
- `ivis_live410_169`（从 timeline 0 一直跑的真实 Dave 流程，不 seek）：15.9s 仍停在 Dave 1101 对话（因为没人点）；`frame_0050.png` 为真 16:9 的 Dave 1101 对话框（文本 “Why'd it get so dark all of a sudden?” + click to continue），黑色雷雨背景无损；`LEVEL dave msg=1101 ... voice=crazydavelong3.ogg`。证明 Dave1101 在 4-10 真正显示且 16:9 没破版。
- `ivis_live410_battle_43 / _169`：`--start-phase=battle`，20 帧/10s。日志 `LEVEL stormy startLevel state=Flash1 counter=400`；BattleTick100/250 两次 thunder；BattleTick570 再次进入 Flash2；16:9 帧可见传送带首卡在第 200 tick 出现（frame_0010≈t6s 第二张卡；frame_0015 两张卡在带内；frame_0019 黑幕只露 HUD）。
- HUD/黑幕：`frame_0010.png`（全黑 else 分支）中 seed bank、传送带、铲子、Menu、关卡标、右下 progress meter 都在黑罩之上；`frame_0004.png` 的闪光暗层覆盖草地和僵尸（只留 HUD）——与源 `Board::DrawStormNight` 在 RENDER_LAYER_FOG 内重画 DrawUIBottom/DrawTopRightUI 的层级关系一致。

### 2.2 1-5 真窗（1-5 近期修复的用户视角）

- `ivis_live15_bowl_169` / `_43`：各 40 帧/20s，`LEVEL phase=Battle tick=581 timeline=9050 battle=0 reason=battle start`。两窗 2:6/10/22/30/38 帧均见 1-5 真实草坪（红线、传送带）；auto-demo 逐行发射（红变体 Explode-o-Nut / 普通 WALL_NUT）；`frame_0012.png` 的滚动坚果裁切 `work/ivis_bowl_nut_crop.png` 可见脚下阴影（阴影位置未丢）。
- 数值：R156 33/0 两窗，`zs=7,17,27,37,47`（5 行）与 `RenderOrder=305685/315685/325685/335685/345685`，shadow layer 与 nut 同有效 Z；R60 15/0 两窗（int mX Rect 命中）与 R40 74/0。未复现“1-5 边界/行 Z/影子”回归。

## 3. FAIL 明细

### FAIL F1 — 16:9 下雾层右边缘未覆盖可见区（约 18.3 内容 px / 22 窗口 px）

- **复现**：新跑 `ivis_42_169`（1280x720 -Wide）：`runs/ivis_42_169/ivis_42_169_4-2_battle_fog_100ticks.png`；同样出现在 `ivis_41_169`、`ivis_43_169`、`ivis_44_169`、`ivis_46..49_169` 的 `_battle_fog_100ticks.png`（8 个 fog 关全部）。裁切图 `work/ivis_fog_right_crop.png`（原图 1280x720 的 x=1180..1280 全高）：雾在窗口 x≈1258 处戛然而止，右侧 1258..1280 露出未雾背景/fence。观感是一条贯穿全高的竖直“亮边”。
- **数值/证据**：在 1280x720 -Wide，`WidescreenLayout` 把 800 内容根居中：visible=1066x600，root offsetX=133.33 → 内容可见范围 [-133.33, 933.33]（R141FogProbe 日志也打 `wide=1 rootX=133 visible=1066x600`）。fog 绘制（Board::DrawFog 7408-7442 的忠实移植）：for x=left..8，`aPosX=x*80+offset−15`，cel 210 宽，x==8 再 +80 副本 → 最右端 x = 8*80−15+210+80 = **915**（offset=0, 3D 图）/ 软件图更窄。915 < 933.33，**18.33 内容 px ≈ 22.0 窗口 px 缺口**。
- **文件:行**：`src/Level/LevelScene.Fog.cs:72-86`（`for (var x = left; x < FogRules.Columns; x++)` + `HasExtraRightCopy` 只对最后一列 +80）；`src/Core/FogRules.cs:24`（Columns=9）；`:264,269`（duplicate +80）；原始依据 `src/Lawn/Board.cpp:7408-7442`。4:3 不缺口（800<915），所以仅宽屏可见，**属宽屏适配缺陷**。
- **期望**：16:9 是用户明确要求的首要差异；宽屏背景下 133 px 可见世界不能有一列没被雾遮的硬边。后续修复方向（只给意见）：不是去改 logic/视口，而是给雾层在宽屏时补足最右 18.3 px 的内容（例如延续最后雾 cel/重采样/补一条内容坐标的延伸），不得按屏幕像素做逻辑判定。

### FAIL F2 — 4-10 intro 雨的 aBoardOffsetX 漏掉镜头平移 mX（4:3 偏差 200→300 px）

- **代码**：`src/Level/LevelScene.Stormy.cs:96`：`var boardOffsetX = StormyNightRules.BoardOffsetX(_runtime.BoardShiftX);`；`src/Core/StormyNightRules.cs:220`：`BoardOffsetX(float boardShiftX) => ((int)boardShiftX / 100) * -100`。但 `LevelRuntime.BoardShiftX` 只在 house-entry 写（`src/Level/LevelRuntime.Awards.cs:19,48,52`，初始 `LevelRuntime.cs:458` 为 0）；intro 的板子平移在 `CameraX`（`LevelRuntime.cs:688-701`，4-10 来自 `intro.camera` keyframes −220→380→0），画面上由 `StageCameraX`（`LevelScene.Widescreen.cs:65-90`）取负作为 entityOffset（`LevelScene.cs:2848`）——唯独 rain 的 `aBoardOffsetX` 没喂它。
- **原版证据**：`PvZ-Portable/src/Lawn/Challenge.cpp:2804`：`aBoardOffsetX = mBoard->mX / 100 * -100;`；`CutScene.cpp:1113-1121,1147-1151`：mBoard->Move(...) 设置的就是 mX（pan right 到 −380、pan left 回 0）；`Board::Draw` 的 widget 平移会把 mX 叠加到画面。所以原版雨位置 = `tile + mX + trunc(mX/100)*(-100)`。
- **数值**（4:3，offset=0；下面 t 是有效 cutscene 时间 = TimelineTick−2500，4-10 对应 Timeline 0 / 6000）：`4-10.json` intro.camera 初始 x=−220 → mX=+220（CutScene.cpp:1112-1115 时 Set 220）；原版 aBoardOffsetX=+220/100*(−100)=**−200**，port 传 0 → **126 个雨 tile 全与原版相差 200 px**。右移结束（有效 t=3500；Timeline 6000）keyframe x=380 → mX=−380；原版 aBoardOffsetX=(−380/100)*(−100)=**+300**，port 仍 0 → **300 px**。16:9 同一路径（StageCameraX 重映射后）同样漏掉整项。
- **复现/证据**：`ivis_410_43` 的 `runs/ivis_410_43/ivis_410_43_intro_init_flash2_100.png`（timeline0 的 intro 雨，R159 实际走过 126 tile：run.log `DrawRain real draw in 3D acceleration at BattleTick0: 126 tiles`；`DrawRain pure phases` 只验证 phases，没有验证 boardOffset）。我另外真窗捕获 `ivis_live410_preview_169/frames/frame_0000..0003.png`（timeline≈6000，camera max，可见雨以实体根位移平移、没有额外汇移补偿）与 `ivis_live410_preview_43` 同理。
- **影响**：这是纯视觉、只在 intro 的雨相位位置（4:3 intro 在 4.3s 内和重玩再出现）。不是玩法/碰撞问题；按 FIDELITY_GATES「视觉也不能近似」应记录并打回。

## 4. 已验的其它重点（本次真窗/逐帧）

- **4-10 雨/闪（R159）**：47/0 双窗；DrawRain 126 tile（3D on）/0（off）；`stormy init Flash2/100`，t=5000/8500 重置 Flash2/310（post309），t=6000 不触发；StartLevel Flash1/400；BattleTick100/250 的 FOLEY_THUNDER，200(50,max255)/150(max92) 的 DrawStormFlash 分支；暂停下 400→390（BattleTick/Tick 冻结）、150→1 hold、unpause 后新 state。R159 还断言 FlashNoise/FlashDarkAlpha/WhiteAlpha（seed0→4357 等）。这些数值我采信其**实测日志**而非自述，见 `runs/ivis_410_43/run.log` / `ivis_410_169/run.log`。
- **4-10 黑幕/HUD 层级**：真窗帧（见 §2.1）中黑幕只盖场地，HUD（seed bank/传送带卡/铲子/Menu/Level 标/右下 progress）保持亮；16:9 时 HUD 左右锚位正常（Menu 右上贴边，bank 贴左）；无雾（`StageHasFog=false`，`_fogLayer.Visible=false`）。
- **preview18 / Dave1101 / camera**：见 §2.1；frame_0000 的预览状态为 `Intro`，可见 18 只、seed 20261213；camera 用真实 `--start-tick` 走到 street 侧（4:3 画面左侧草坪被裁，说明 pan 生效）。没有发现 18 只被裁/错位/漏模型。**注意**：这轮 proof 的 preview 是跳过对话进入的；自然点击 Dave→preview 的路径没有用真鼠标走（CUA 审批在本任务不可用），标 UNVERIFIED（见 §5）。
- **4-1 fog/Plantern**：R141FogProbe 63/0 双窗（合成 v3 关）：31 格清雾（含角格排除）、TORCHWOOD 5 格、Blover 吹散/恢复、软件雾/硬件雾、层 Position==entityRoot、FogLayer 在 preview 之后 Hud 之前；digest 双窗相同。截图 `ivis_fog_169_03_plantern_clearing.png` / `04_blover_fog_open.png` / `06_fog_restored_plantern_cleared.png` 我逐张看过（16:9 除 F1 右缘缺口）。4-1 真实关（R143/R142World4Actors w4int 旧）只做启动/时间线；**Plantern 在 4-1 尚不可选**（奖励在 4-2 才进池）符合数据。
- **4-8 Pogo/Magnet**：R155 29/0 双窗 DIGEST 完全一致（除 wide/tag）；真窗截图 `ivis_155_169_*.png` 检查：pogo 起始/空中命中/tallnut bonk、magnet ready/sucking bucket/pulled pogo stick 均在 root 绝对坐标位置；Pogo 阴影/高度、Magnet items 子节点位置与 State.X/Y 差。数值：`magX=360 magY=165`、`p2X=391.14 p2Y=34 p2State=0 p2Alt=21.375 p2MaxAlt=59 p2Has=False p4Alt=30.775 p3Hp=480 hTall=8000` 双窗相同。
- **4-2 etc 的 layer/影子/边缘**：16:9 各关图见上；除 F1 外未发现 z/影/错位。`ivis_155_169` 与 `ivis_fog_*` 的真窗截图所见 fog 遮在预览/背景之上、HUD 之上无遮挡问题。
- **近期用户修复**：
  - **1-5 保龄球 int mX 边界**：R60 15/0 ×2（`firstHitTick=153`）。Core 未复跑全量（本轮不做 headless 结论）。`BowlingRules.AdvanceNutMx`/`OverlapsAttackX` 整数截断代码核对：`(int)nut.X` 与 `(int)zombieX+bodyLeft` 用 `MathF.Truncate` 朝零 → 与原版 `mX -= aSpeed` int 截断一致；未发现再次用 float 直接比较。
  - **1-5 行 Z / 影子**：R156 33/0 ×2 `zs=7,17,27,37,47`，RenderOrder 305685..345685，shadow 与 nut 同 z；真窗 auto-demo 帧（`ivis_live15_bowl_169/frame_0012.png` 等）看到滚动坚果的脚下阴影。没有数值/视觉回归。
  - **16:9 Dave advice 字幕**：R113 dave 18/0 ×2，Shovel CLICK_SHOVEL/Sunflower MoreSun 的 text rect 中心都=400 content（screen 533），与可见屏中心一致；截图 `runs/ivis_dave_169/dave_ivis_dave_169_advice_shovel.png` 目视文字居中。4:3 仍 400。
  - **其它字幕**：`BoardAdvice`（HINT_FAST）与 `DaveAdvice` 现在共用 `WsSpan().GetCenter`.X；hint band 文字中心 400（可见中心对称 =400）；大波警告 `WaveWarningAnimation.LocatorX` 就是 400（对称中心），未发现仍留 `-WsOffsetX` 的字幕中心（grep）。

## 5. UNVERIFIED / 未覆盖（不计 PASS）

- **原版实机逐像素/逐帧对照**：未运行 PvZ 原版；原版对照依据是 PvZ-Portable 源码 + EN 1.0.1051 解包文本/数据。F2 的偏差是把源公式套到本移植数值算出的（非原版实机录像）。
- **4-10 真实输入链路**：未用鼠标点击走完 Dave 1101 的三条对话框→Let's Rock→18 preview→LawnLay→Ready→Battle；preview 帧用 `--start-tick=6000`（DevSkipDaveToIdle）快进取得。缺这段 CUA 交互证据（CUA 在本任务被 `APP_APPROVAL_UNAVAILABLE` 拒绝；未绕过）。自然对话帧（timeline0→停留 Dave1101）另用真实启动捕获到 `ivis_live410_169/frame_0050.png`。
- **4-10 整关 E2E**：未从第 1 波打到第 20 波/奖励/存档/5-1 路由；Yeti 重玩、ZombiesWon→FLASH_3 house-entry、AwardScreen、midlevel resume、雨 splash/circle 粒子（未实现）未验。R159 只是 runtime+snapshot。
- **HD 纹理 / CN / 其它语言 / 全屏**：本轮仅 en、HD off、非全屏 1280x720 与 800x600。CN V2 的 Dave advice 居中代码有同中心逻辑，但未真窗截图。
- **真窗 1-5** 未验证真实鼠标点击命中（用的是 auto-demo 的运行时调用 + R60 探针的真实 runtime 命中）；`R156` 自身无截图，分层证据为数值，实机截图为辅助（未做逐球对层）。
- **所有历史视觉 bug 的完整回归**：未重跑全部旧探针（例如 R108/R122 真 16:9、R129、R131、R134、R139、R137 store 等）；仅是本轮范围所列探针。R122 真 16:9 的旧 UNVERIFIED 仍未验证。
- 4-10 `DrawRain` 的 `IsBeforePreloading` 前置未建模（仅第一 tick；未在本轮判定严重度），雨 splash/circle reanim 未实现（FIDELITY 文档 §5 已自认）。
- **未做** Core 全量/validate/save golden/1-1 selftest（集成门禁已跑，我作为视觉席位只做真窗与源码核对，不把它们当本人通过）。

## 6. 结论与建议

- 目前 **2 FAIL + 多项 UNVERIFIED**：F1 16:9 雾右缘缺口、F2 4-10 intro rain boardOffset 缺 pan。建议 lead 把这两项当真实回归：F1 修宽屏雾覆盖（视觉层），F2 把 rain 的 boardOffset 改用完整 board mX（`BoardShiftX - StageCameraX` 的等价，但不要用视口像素）并补一条真窗验证：4:3/16:9 intro 期间比较 DrawRain tile 的期望 boardOffset。
- 除这两项，本轮真窗双分辨率未发现新的视觉/宽屏/坐标失败；1-5 近期三个修复（int mX 命中、行 Z、影子）与 16:9 Dave advice 字幕的独立复跑结果均通过。

## 7. 证据索引（均可复现）

- 新跑日志：`D:\all\项目\DSH工作区\runs\ivis_*\run.log`（`ivis_410_{43,169}`、`ivis_155_{43,169}`、`ivis_fog_{43,169}`、`ivis_156_{43,169}`、`ivis_dave_{43,169}`、`ivis_41..49_{43,169}`、`ivis_bowl60_{43,169}`、`ivis_bowl40_43`）。
- 真窗实时捕获：`runs\ivis_live410_169\frames\frame_0050.png`（Dave1101）、`runs\ivis_live410_preview_169\frames\frame_0000..0003.png`（preview18；frames.json）、`runs\ivis_live410_battle_*\frames\`（雨闪/HUD）、`runs\ivis_live15_bowl_*\frames\`（保龄球 auto-demo）。
- 裁切：`work\ivis_fog_right_crop.png`（F1）、`work\ivis_preview_crop.png`/`ivis_preview_crop_bright.png`、`work\ivis_bowl_nut_crop.png`。
- 外部只读脚本：`work\ivis-live-capture.ps1`（只调用真实 LevelScene + StartupFrameCapture，未改仓库任何文件）。
- 引用源：`work\pvz_research\_src\PvZ-Portable\src\Lawn\Challenge.cpp:2766-2865`（DrawStormFlash/DrawRain/DrawStormNight）、`CutScene.cpp:1112-1121,1147-1151`、`Board.cpp:7400-7446`（DrawFog）、`Plant.cpp:504-530,2362-2512`（bowling render order）。
