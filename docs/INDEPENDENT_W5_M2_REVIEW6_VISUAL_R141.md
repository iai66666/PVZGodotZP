# W5-M2 第六轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m2-review6-visual`（W5-M2 第六轮视觉 / 坐标 / 宽屏只读席；未参与 W5-M1/M2 制作）。
> Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review6`。项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`31a53f98e41493559011e140db4be6f99a882c5c`（`31a53f9`，W5-M2 R98 / 第五轮修复）。
> 开工 `git status --short` 为空；本席未改 production/test、未 commit，仓内只新增本文件。仓外产物在 `D:\all\项目\DSH工作区\{work,runs,appdata}\w5r6vis*` 与 `work\w5-m2-review6-visual-r141`（下文相对 `D:\all\项目\DSH工作区\`）。
> 已读：`docs\FIDELITY_GATES.md`、`docs\WORLD5_SCOPE.md`（5-2/5-1、首通与 replay deferral 段）、`W5_M2_R93.md`..`R98.md` 全文；`INDEPENDENT_W5_M2_REVIEW1..5_{VISUAL,DATA,MECH}_R141.md`（第一至四轮重点结论/FAIL 摘要，第五轮三席全文/相关段）；`W5_M1_R49..R93.md` 逐份标题/结论与视觉相关回修摘要。
> 范围：只验 5-2 / 5-1 边界 / R96–R98 近期改动；首通范围；W5 finished replay 按 R96/W5_SCOPE 明确 deferred（`w5-replay-deferred`），不要求 pool49 回放/全图，不重扫 pre-4-1 或第四大关旧全量。

## 0. 结论（先给 lead）

**PASS（产品级）— 审定 HEAD `31a53f9`、本轮首通范围内，未发现新的视觉 / 坐标 / 宽屏 FAIL；新 FAIL=0。**

| 本轮 fresh 检查 | 结果 | 证据 |
| --- | --- | --- |
| 官方 `R93W5M2Probe` 800×600（profile 语言，不传 `--locale`） | exit0；**81 pass / 0 fail** | `runs\w5r6vis_official_800\run.log:1185`（1425 行） |
| 官方 `R93W5M2Probe` 1280×720-Wide，同二进制 `-NoBuild` | exit0；**81 / 0**；visible=1066×600, window=(1280,720) | `runs\w5r6vis_official_1280\run.log:1193`、`:15` |
| 官方 `R49W5M1Probe` 5-1 边界 800 / 1280-Wide | 各 exit0；**144 pass / 0 fail**；VALUES 91/0 同值 | `runs\w5r6vis_m1_800\run.log:2425,536`；`..._1280\run.log:2425,536` |
| 本席独立真窗探针 `W5Review6VisualProbe` 800 / 1280-Wide（正常时钟 + `Input.ParseInputEvent`） | 各 exit0；**31 pass / 0 fail** | `runs\w5r6vis_indep_800c\run.log:291`；`runs\w5r6vis_indep_1280b\run.log:291` |
| R98 HEAD 官方截图与第五轮 HEAD `00d904f` 证据逐字节对比 | **32/32 SHA256 全同**（16×2 窗） | `work\w5-m2-review6-visual-r141\pixelcheck.out`；`runs\w5r6vis_official_{800,1280}\*.png` |
| 任务默认 runner `-Locale en` 800 | 78 / **3**，3 条全是已知 `OBS-01` CN 段被命令行 locale 覆盖（非产品） | `runs\w5r6vis_default_800\run.log:1178,805,881,890` |
| **新视觉 / 坐标 / 宽屏 FAIL** | **0** | — |

R98 的可见面与第五轮 HEAD `00d904f` **逐像素相同**（32 张官方 PNG SHA256 全部相同）；官方新探针的 R98 两条断言（Start down 唯一 `tap.ogg`、up 警告出现 `upNew=[]`）双窗通过（`run.log:187`），R97 的 SHOP→Back 首通回落、警告 modal 语义和其余旧回归同样双窗 81/0。本席另用“正常时钟 + 真实 Input 单例鼠标”独立路径复验 R98/R97/R96，并实走到 Battle；未见新错位、白边、文字越框、空卡或宽屏边带未压暗。

## 1. R98 修复与 R96/R97 的双窗独立复验（新路径）

### 1.1 独立探针（不是作者官方探针的复述）

- 仓外 `work\w5-m2-review6-visual-r141\scratchproj` 是从第五轮 scratch 复制后按当前 HEAD 覆盖同步的镜像；关键两文件 SHA256 与主仓逐项相等：`LevelScene.SeedChooser.cs=0EE72E70…480B5F`，`LevelRuntime.cs=68007317…A7349`（最后两文件在主仓/scratch 逐对相等）。本席新写 `src\Dev\W5Review6VisualProbe.cs/.tscn`，源码 SHA256 `2790F754…490EA`（仅仓外，不入主仓）。构建 0 errors / 157 warnings（`scratch-build.log`）。
- **新方法相对前五轮**：(a) 正常 `Engine.TimeScale=1`、`Engine.MaxFps=60`，全程**不 `SeekTo`、不 `AdvanceChooserForTest`、不把 `TimeScale` 设 0**，让真实 `_Process` 从 Intro 自然跑到 Interactive chooser 再到 Battle；(b) 鼠标全部走 `Input.ParseInputEvent`（Input 单例，窗口像素→stretch→Control 局部坐标完整管线），不直调 `HandleChooserPointer*`、不 `GetViewport().PushInput`；(c) 新 seed `20261269`、新选卡顺序；两窗同探针/同输入；再由独立 Python 做像素量测/差分（`pixelcheck.py`/`buttoncheck.py`）。
- 新 seed 的 6 张：**[REPEATER,SQUASH,SNOW_PEA,JALAPENO,CABBAGE_PULT,WALL_NUT]**（无 SUNFLOWER/SUN_SHROOM/TWIN_SUNFLOWER、无 FLOWER_POT；与作者 probe 的集合/顺序不同）。

### 1.2 双窗数值（800 行号；1280 同号）

| 观测 | 800×600 | 1280×720-Wide | 行 |
| --- | --- | --- | --- |
| 真实窗口/逻辑 viewport/根偏移 | 800×600 / 800×600 / (0,0) | 1280×720 / 1066×600 / **(133,0)** | 14,87 |
| fresh 5-2 启动 | Phase=Intro, tick=120, IntroEnd=6000, DaveShift=0, pool34/req6 | Phase=Intro, tick=110（仅帧相位）, IntroEnd=6000, DaveShift=0, pool34/req6 | 86-87 |
| 正常时钟 Intro→Interactive chooser | **4550 ms**，timelineTick **4250** | **4569 ms**，timelineTick **4250** | 166-167 |
| chooser34 顺序 | 34 == pool，首 PEASHOOTER、末 FLOWER_POT，bank0/req6 | 同值 | 168 |
| 真实 Input 坐标映射 | 送逻辑/物理(418,163)→scenePointer(418,163) | 送逻辑(418,163)=(物理501.913696,195.722321)→scenePointer(285.000031,163.101944)，对应 scene-local 期望(285,163)，误差 ≤0.102 px | 171-172 |
| 六卡真实 Input 点选 | 6 次均到达 bank：bank6、selection 精确=list、34 卡保持、未暂停/无警告 | 同值 | 174-191 |
| R98.1 Start pointer-down | CueLog 6→7 **仅 [sfx:tap.ogg]**，warning key='' | 同值 | 194 |
| **R98.2 Start pointer-up 警告出现** | CueLog **7→7，upNew=[]**；SUN warning queue2 idx0；Chooser/Interactive/未确认/同6 | 同值 | **197** |
| R97.1 pointer-down YES | cues 7→8 仅 **sfx:gravebutton.ogg**；pressed=WarningYes；SUN idx0 仍开、未确认 | 同值 | 202 |
| R97.2 按 YES 拖到 Re-pick 松开 | pressed=None；仍 SUN idx0/q2；**cues 8→8**；同6/Interactive/未确认 | 同值 | 205 |
| R97.3 真点 YES | cues 8→9 一条 gravebutton；SUN→ROOF idx1/2；仍 Interactive/未确认 | 同值 | 210 |
| R97.4 真实键 N | cues 9→9 静默；warning/queue 清空；same6、未暂停/未确认 | 同值 | 214 |
| **R98.3 第二次 Start** | cues 9→10 **仅 [sfx:tap.ogg] on down**，up 无新增；SUN queue2 重开 | 同值 | 219 |
| R96/R97 Y→Y | cues 10→10→10 **全静默**；SUN→ROOF idx1→confirm selected==六卡；phase LawnLay | 同值 | 228 |
| 正常时钟 confirm→Battle | **4177 ms**，timelineTick8380，battleTick2；waves=20/plan20/budgets20；battle cards==六卡；preplaced pots=20 | **4177 ms**，timelineTick8380，battleTick2；其余同值 | 287-288 |

这些结果独立复验成立：**R98 删除 Start 警告出现时的 buzzer 后，真正鼠标 up 路径静默（down 的唯一 `tap.ogg` 保留）；R98 未破坏 R97 modal 的按下 gravebutton / 同按钮抬起才动作 / 跨按钮取消 / 键盘静默，以及 R96/R97 的 warning queue/首通回落**。R98 清理重复 `Evaluate` 未造成可观察差异（81 条官方与 31 条独立双窗均绿；见 §3 的跨窗等值比对）。

## 2. 视觉 / 像素 / 宽屏几何（fresh）

### 2.1 官方双窗截图与第五轮基线逐字节相同（新回归面最强证据）

- 新 HEAD `31a53f9` 跑官方 `R93W5M2Probe`（profile 语言）产生 **16 张/窗、共 32 张** PNG；与第五轮 HEAD `00d904f` 的 `runs\w5rev5vis_noloc_{800,1280}\*.png` 同名逐张 SHA256 **32/32 相同**（800/1280 各 16；`pixelcheck.out` 第 1-3 行）。其中含：`00_intro_roof_street_preview、01_chooser34_flowerpot、02_tooltip_puff_nocturnal_warning、03_tooltip_flowerpot_recommended、04a_start_sun_warning_modal、04b_roof_after_sun_yes、05_chooser_selected_flowerpot、06_battle_20_pots、07_bought_pot_with_cabbage、08/08b/11 replay-disabled、12_cn_roof_warning_modal、13/13b/14`。
- 结论：R98 的 production 改动（删 buzzer、删重复 Evaluate）在已审 5-2 UI 可见面上**没有改变任何像素**；前轮已验证的34卡全插画、4列20盆、买盆叠 Cabbage、EN/CN 文本与回店后 chooser 全部保持。不是只比 SHA：本席还目检了 800 的 intro/chooser/EN tooltip/SUN+ROOF modal/CN modal/battle/pot叠种及 1280 的 chooser/SUN modal/20盆战斗帧，无新错位/白边/越框/空卡。

### 2.2 modal 几何 / 文字内距 / 暗幕 / 缩放

`pixelcheck.py`（独立 System/PIL/numpy 量测，输出 `work\w5-m2-review6-visual-r141\pixelcheck.out`）对官方 EN SUN、EN ROOF、CN ROOF 及本席正常时钟真实输入的 SUN/ROOF 帧测得：

| 场景 / 窗口 | 边界 bbox 尺寸 | 中心 | 文字墨迹最小内距(上/下/左/右 px) |
| --- | --- | --- | --- |
| 800 EN SUN / ROOF / CN ROOF | **461×181**，bbox (169,204)-(629,384) | (399,294) | 22/23/24/24；22/23/68/68；19/23/124/119 |
| 1280 EN SUN / ROOF / CN ROOF | **553×217**，bbox (363,245)-(915,461) | (639,353) | 27/28/28/30；27/28/81/81；23/28/151/143 |
| 独立正常时钟 03_sun_warning / 07_roof_warning 800 | 461×181，(169,204)-(629,384) | (399,294) | 22/23/24/24；22/23/68/68 |
| 独立正常时钟 03_sun_warning / 07_roof_warning 1280 | 553×217，(363,245)-(915,461) | (639,353) | 27/28/28/30；27/28/81/81 |

- 1280/800 边框宽比 **1.1996**、高比 **1.1989**（≈1.2）；中心由 (399,294) 到 (639,353)（预测约 (638.8,352.8)）。全部墨迹在边框内部，最小内距 800≥19 px、1280≥23 px；无标题/正文/按钮越框或裁切；不同警告条目的框不跳。
- 全屏暗幕：独立帧 `02_chooser_selected6→03_sun_warning` 同屏同选中，800 四角/中边亮度比 **0.613–0.622**、1280 同法（含 x=1274 / y=714 的 1280×720 边带角）**0.615–0.622**；固定左上 150×100 面板均值比 800 **0.618**、1280 **0.619**。1280 的暗幕覆盖整个 1280×720（含超出 4:3 的横向边带），未见未压暗条。
- 按下/悬停按钮内部像素（新法正常时钟，不冻结动画）：YES 与 Re-pick 的不透明内部在 `03_sun_warning / 04_hover_yes / 05_held_yes / 06_after_cross_release` 间逐字节 **diff=0**（800 内部144×28，1280 内部174×35；`pixelcheck.out` 末段）。这是**历史自绘 LawnMessageBox 风格按钮无 hover/press 图像反馈的已知非阻断观察**（第五轮 VISUAL 已记录），R98 未新增绘制也无回归，**不计新 FAIL**（见 §5 OBS-6-V-01）。

## 3. 坐标 / 宽屏等值 / 5-1 边界

- **真实窗口**（独立探针 `runs\w5r6vis_indep_800c/run.log:14,87` 与 `1280b:14,87`）：800 `window=800x600 visible=800x600 offset=(0,0) winScale=1`，`scenePos=(0,0)`；1280 `window=1280x720 visible=1066x600 offset=(133,0) winScale=1.20075047`，`scenePos=(133,0)`。可见逻辑宽 1280 为 1066（引擎取整），根偏移与 `WidescreenLayout.ContentOffset` 一致；逻辑高始终 600。
- **真实 Input 坐标**：800 送逻辑 (418,163)=物理 (418,163)→scene-local pointer (418,163)；1280 送逻辑 (418,163)=物理 (501.913696,195.722321)→viewport logical 约(418,163.1)、scene-local pointer **(285.000031,163.101944)**，相对 scene-local 期望(285,163) 误差≤0.102 px（`indep_800c:171-172`、`1280b:171-172`）。即 stretch + 133px 宽屏偏移的物理鼠标坐标映射正确；随后六卡点选、Start、YES/Re-pick 均按设计命中。
- **跨窗状态等值**：官方两窗各 **81 PASS**，81 条 PASS 明细归一化窗口标签/像素尺寸后仅 **1 条**“window visible size”按设计不同（800×600 vs visible1066×600/window1280×720），其余 **80/80 条逐行完全相同**；无状态或坐标数值差异。独立探针两窗各 **31 PASS**，归一化后只有 F1 启动帧相位/根偏移、F2 实测 elapsedMs（4550 vs4569 ms，均同达 timeline 4250）、I1 物理坐标映射三行按窗口/实际时间不同；所有卡池/选卡/警告 cue/按钮状态/战斗波数与20盆状态行**同值**。R49 两窗各 144/0、VALUES 各 91/0 同值：potCount=25, cabbageHitHealth=230, shield=1100, bungeeWaves=[5,9], sky=2, releasedDrops=1, awardSeed=FLOWER_POT, savedLevel=42, hasFlowerPot=True（`..._m1_{800,1280}\run.log:536`）。
- **静态坐标/关卡门禁** fresh：`tools\fidelity\CoordinateGate.ps1` PASS 203 files；`LevelIdGate.ps1` PASS 183 files（均 exit0）。本席未改任何 production/test 文件。

## 4. 本轮新方法 / 相对前五轮的变化

1. **正常时钟端到端**：全新独立探针不 `SeekTo`/不手动推进 chooser tick；确实由真实 `_Process` 在约 4.55–4.57 s、timeline 4250 进入 Interactive 34 卡 chooser，再经真鼠标/键盘进入 LawnLay，并继续正常到 Battle（confirm→Battle 约4.18 s、tick8380、20 pots/20 waves）。此前官方探针用 `Engine.TimeScale=0`+手动 `AdvanceChooserForTest` 到 Ready。
2. **真实 `Input.ParseInputEvent` 鼠标路径**：不是私有 handler 直调，也不是 `GetViewport().PushInput`；覆盖窗口物理像素→stretch/宽屏 offset→scene-local 的完整管线，并实测了 1280 下 1.20075047 缩放。
3. **R98 专项双窗差分**：把 Start down/up 的 `CueLog` 分开，并在真实 up 警告出现后同时读状态与截图；官方 probe 的两条新增断言 + 本席独立新的 seed/选卡顺序/时间路径双窗各31项一致；再以 32 张 HEAD-vs-第五轮 PNG SHA256 全同作为“可见面无回归”的硬证据。
4. **独立像素几何 + 状态帧**：边框 bbox/居中/墨迹内距/缩放比、全屏与宽屏边带暗幕比、按钮内部的 hover/held/cross-release 差分；全部由新脚本量测，不照抄前轮数值（结果与第五轮一致）。
5. **官方 81 条与独立 31 条逐行归一化跨窗比对**：明确列出唯一按设计不同的行，而非只报“两窗都 pass”。

## 5. 非阻断观察 / 夹具记录（均不计产品 FAIL）

- **OBS-6-V-01（沿用第五轮已知观察，非新问题）**：警告 modal 的 YES/Re-pick 为自绘静态按钮，无 hover/pressed 图像反馈；正常时钟下按钮内部四态逐像素0差分再次证实（`pixelcheck.out` 末段 / `buttoncheck.out`）。第五轮 VISUAL 已裁定为非 FAIL 的“自绘 LawnMessageBox 风格不逐像素同官方”；本轮未新增/回归，不升级。所有键盘/指针状态语义、声音时序仍正确。
- **OBS-6-V-02（仍是非产品，证据口径）**：任务默认 `work\r142-chooser-rerun.ps1 -Locale en` 800 实测 **78/3**（`runs\w5r6vis_default_800\run.log:1178,805,881,890`），3 条 FAIL 全在官方探针 CN profile 段：`chinese=False`、CN PUFF 返回英文、CN modal 返回 EN。原因是 runner 无条件传 `--locale=en --lang=en` 覆盖 profile `Language=zh-Hans`；用不传 locale 的 runner 副本（`work\w5rev5vis\runner-nolocale.ps1`，本轮未改）同 HEAD 的 800/1280 都是 **81/0** 且 `12_cn_roof_warning_modal.png` 真实中文（“警告/你确定这关不使用花盆吗？/是/重选”，已目检）。不是 5-2 产品缺陷，默认 runner 结果不冒称 81/0。任务 runner 未改。
- **夹具调整（非产品）**：(a) 首次独立运行用仓外 scratch 复制体仍残留 `00d904f` 的旧 `LevelScene.SeedChooser.cs`（旧 buzzer 行），产生 `w5r6vis_indep_800/run.log` 的假阳性 28/3；强制同步 R98 两源文件并核 SHA256 相等、重建后，最终 `800c/1280b` 双窗 31/0，**旧 scratch 运行作废**。(b) 首次 1280 独立运行 `w5r6vis_indep_1280/run.log` 仅 I1 断言把 `_chooserPointer`（Godot 传入 Control 后为 scene-local）误与 viewport logical 比较而 30/1；实际指针 (285.000031,163.101944) 与 scene-local 期望 (285,163) ≤0.102px；改断言为 scene-local 并重建后最终 31/0。均为本席探针夹具错误，不是产品 FAIL。

## 6. 证据索引（相对 `D:\all\项目\DSH工作区`）

| 证据 | 关键值 / 行 |
| --- | --- |
| 官方 800 log | `runs\w5r6vis_official_800\run.log`，1425 行，214345 B，SHA256 `909A0262B0F4CDD5265187E938E42B44469362AF9BB611C0DA8AD4DF66123298`；SUMMARY `:1185`；window `:15`；R98 `:187`；R97 SHOP 5-2 `:670`、5-1 `:1102` |
| 官方 1280 log | `runs\w5r6vis_official_1280\run.log`，1427 行，214252 B，SHA256 `7CF212FC311573F18BB0D251AD26CD2EB8C36F951C4EBAE305F8E4D7E5B4D303`；SUMMARY `:1193`；window `:15`；R98 `:187`；R97 SHOP 5-2 `:677`、5-1 `:1110` |
| R49 800 / 1280 | `runs\w5r6vis_m1_800\run.log`（3094 行，430371 B，SHA256 `D9E01FF12C39EAE3F20F9514D8F500369C56B10451704CF0580C7F692F2559AE`）；`..._1280\run.log`（3091 行，430225 B，SHA256 `D8547CD4D26EC5AB147F98C04DFB02B6740B78E991E3C275AC25200F04742A2B`）；各 SUMMARY `:2425`、VALUES `:536` |
| 独立最终 800 / 1280 | `runs\w5r6vis_indep_800c\run.log`（353 行，54043 B，SHA256 `B4406C8EE74ECA9DAD0961E6061AC574FE78941F48518B148D5945D814D43936`）；`runs\w5r6vis_indep_1280b\run.log`（353 行，54202 B，SHA256 `AB334B713B7E5F1E3C193A9E16BA10175306E9662EAFC518A1BD35A1B5FBCA87`）；各 SUMMARY `:291` |
| 独立探针源码/场景/runner | `work\w5-m2-review6-visual-r141\scratchproj\src\Dev\W5Review6VisualProbe.cs`（SHA256 `2790F754FD7AEA52AEF223129001533B449F55E4B3196D0EC9B442504E9490EA`）+ `.tscn`；`work\w5-m2-review6-visual-r141\run-scratch6.ps1`（SHA256 `7F284465785A25A3AF6C108889CB95908B3AF31D07CFC8FBEF3978DBCA8FD078`）；仓外 `scratch-build.log` 0 errors/157 warnings |
| 截图像素量测 | `work\w5-m2-review6-visual-r141\pixelcheck.py` → `pixelcheck.out`（3485 B，SHA256 `A85B5BB69BBE3A01EB10A7F711B19A1EE300D6EE1861F64971F0518E1C0873BA`）；`buttoncheck.py` → `buttoncheck.out`（1457 B，SHA256 `4A4755F5EE9D338108908C9E4D8804CCF565532CBC8AE2F7D4940D2538DE02F2`） |
| fresh 官方 PNG | `runs\w5r6vis_official_800\w5r6vis_official_800_*.png` 16 张（800×600）；`..._1280\..._1280_*.png` 16 张（1280×720）；`pixelcheck.out`：32/32 与 `runs\w5rev5vis_noloc_{800,1280}` 同名 SHA256 相同 |
| fresh 独立 PNG | 800：`runs\w5r6vis_indep_800c\w5r6vis_indep_800c_{00_wallclock_intro,01_wallclock_chooser34,02_chooser_selected6,03_sun_warning,04_sun_warning_hover_yes,05_sun_warning_held_yes,06_after_cross_release,07_roof_warning,08_after_repick,09_wallclock_battle20pots}.png`；1280b 同名 10 张（尺寸各 800×600 / 1280×720）。00_wallclock_intro SHA256：800=B845276F…D2E19，1280=3FF42F01…D9AF7 |
| 默认 runner OBS | `runs\w5r6vis_default_800\run.log`（213602 B，SHA256 `D566772714ADE0D52749F2A3CC62A3F0F6FCF869A2DCAFBF5FB887E020578923`）：78/3 `:1178`、FAIL `:805,881,890`；不传 locale 的两窗 81/0 |
| HEAD 行锚 | `src\Level\LevelScene.SeedChooser.cs:776-932`（pointer down/up）、`:968-1105`（modal/队列/绘制）、`:1111-1142`（wrap/按钮）；`src\Level\LevelRuntime.cs:214-222`（R98 单次 Evaluate）；`tools\fidelity\CoordinateGate.ps1`/`LevelIdGate.ps1` |
| 原版锚点 | `work\pvz_research\_src\PvZ-Portable\src\Lawn\Widget\SeedChooserScreen.cpp:556-566,610-698,1059-1063`；`Lawn\Widget\LawnDialog.cpp:197-234`；`SexyAppFramework\widget\ButtonWidget.cpp`（MouseUp 仍 over） |

复现命令（要点；scratch 为仓外，故只读主仓）：
```powershell
# 主仓官方双窗（同一个 main 构建；不传 --locale 以保留 probe 内 CN profile 段）
pwsh -NoProfile -File work\w5rev5vis\runner-nolocale.ps1 -Tag w5r6vis_official_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\w5rev5vis\runner-nolocale.ps1 -Tag w5r6vis_official_1280 -Locale profile -Resolution 1280x720 -Wide -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File work\w5rev5vis\runner-nolocale.ps1 -Tag w5r6vis_m1_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File work\w5rev5vis\runner-nolocale.ps1 -Tag w5r6vis_m1_1280 -Locale profile -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
# 本席独立探针（先对仓外 scratch 建一次；两次运行共用二进制）
dotnet build work\w5-m2-review6-visual-r141\scratchproj\PVZGodotZP.sln -c Debug --nologo
pwsh -NoProfile -File work\w5-m2-review6-visual-r141\run-scratch6.ps1 -Tag w5r6vis_indep_800c -Resolution 800x600 -TimeoutSec 240 -NoBuild
pwsh -NoProfile -File work\w5-m2-review6-visual-r141\run-scratch6.ps1 -Tag w5r6vis_indep_1280b -Resolution 1280x720 -Wide -TimeoutSec 240 -NoBuild
python work\w5-m2-review6-visual-r141\pixelcheck.py
```

## 7. 诚实边界 / 未做

- 未跑 Core/golden/selftest/validate-data/capability（其它席/lead；本席仅跑两静态坐标/ID门禁并 PASS）；未重扫 pre-4-1 或第四大关旧全量；只验 5-2 / 5-1 边界 / R96–R98 近期。
- 自然时钟跑到 **Battle、tick8380、20 pots/20 waves** 即止，未自然打穿 20 波/奖励结算；R98 是 audio 修复，本席只以 `CueLog` 证明声音时序（`--mute`，不听感/录波）。不把“到 Battle”写成“通关”。
- 未验 HD/1920×1080/全屏；只做指定的 800×600 与 1280×720-Wide。未验 W5 finished replay/pool49 全部图（R96 已明确首通范围 deferred；finished profile 仅验首通回落33/34、20/10波，无 pool49）。
- 仓内只新增本文件；未改 production/test、未 commit。审定对象仅 HEAD `31a53f9`。

**最终判定（W5-M2 第六轮视觉 / 坐标 / 宽屏席，HEAD `31a53f9`，首通范围）：PASS（产品级）；新视觉/坐标/宽屏 FAIL=0。** R98 Start 警告出现静默在双窗官方 81/0 与本席正常时钟真实 Input 31/0 路径成立，R97/R96 modal/首通 fallback 保持；official fresh 32 张 PNG 与第五轮 HEAD 逐张 SHA256 全同；modal 几何/暗幕/坐标映射和跨窗状态等值均通过。OBS-6-V-01（已知自绘按钮无按下反馈）与 OBS-6-V-02（默认 runner locale 的3条 CN假FAIL）非产品新问题，不计 FAIL。
