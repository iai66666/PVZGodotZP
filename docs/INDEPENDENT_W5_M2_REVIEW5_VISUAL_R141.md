# W5-M2 第五轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m2-review5-visual`（W5-M2 第五轮视觉 / 坐标 / 宽屏只读席；未参与 W5-M1/M2 制作）。
> Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review5`。项目：`D:\all\项目\PVZGodotZP`，审定 HEAD=`00d904fe083a2001dfc6943537e34a607e1776e3`（`00d904f`，R97 第四轮修复）。
> 开工 `git status --short` 为空；本席未改 production/test、未 commit；仓内只新增本文件。仓外产物在 `D:\all\项目\DSH工作区\{work,runs,appdata}\w5rev5vis*`（下文相对 `D:\all\项目\DSH工作区\`）。
> 已读：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` 全文；`docs\W5_M2_R93.md`..`R97.md` 全文；`INDEPENDENT_W5_M2_REVIEW1..4_{VISUAL,DATA,MECH}_R141.md`（REVIEW4 三席全文；前 1–3 轮标题/结论/FAIL 摘要与 VISUAL 相关段）；`W5_M1_R49..R93.md` 逐份标题/结论；原版 `work\pvz_research\_src\PvZ-Portable\src\Lawn\Widget\LawnDialog.cpp:197-234,300-360`、`SexyAppFramework\widget\Dialog.cpp:448-460`、`Lawn\Widget\SeedChooserScreen.cpp:556-566` 相关段。
> 范围：只验 5-2 / 5-1 边界 / R96–R97 近期改动，按首通口径（W5 finished replay 为 deferred，不要求 pool49/全图）。不重扫 pre-4-1 / W4 旧全量。

## 0. 结论（先给 lead）

**PASS（产品级）— 在 HEAD `00d904f`、本轮首通范围内，未发现新的视觉 / 坐标 / 宽屏 FAIL。**

| 本轮 fresh 检查 | 结果 | 证据 |
| --- | --- | --- |
| 官方 `R93W5M2Probe` 800×600（profile 语言，不传 `--locale`） | exit0；**79 pass / 0 fail** | `runs\w5rev5vis_noloc_800\run.log:1183`（1421 行） |
| 官方 `R93W5M2Probe` 1280×720-Wide，同二进制 `-NoBuild` | exit0；**79 / 0**；visible=1066×600 window=(1280,720) | `runs\w5rev5vis_noloc_1280\run.log:1191`、`:15` |
| 800↔1280 明细逐行比对 | 各 80 行 `R93M2`；tag/wide/window 归一化后 **0 行不同** | 两 run.log |
| 官方 `R49W5M1Probe` 5-1 边界 800 / 1280-Wide | 各 exit0；**144 pass / 0 fail**；VALUES 91/0 同值 | `runs\w5rev5vis_m1_{800,1280}\run.log:2413,535` |
| 本席独立真 Viewport pointer 探针 `W5Review5VisualProbe` 800 / 1280-Wide（scratch 镜像） | 各 exit0；**24 pass / 0 fail**；23 行 PASS 明细两窗同值 | `runs\w5rev5vis_probe_{800,1280}\run.log:766,774` |
| fresh 截图 / 作者对照 | 官方 16×2=32 张 PNG 与作者 R97 对应图 **SHA256 全同**；其中 28 张也与 R96 相同 | §2、§7 |
| 任务默认 runner `-Locale en` 800 | 76 / **3**，3 条全是已知 `OBS-01` CN 段被 locale 覆盖（非产品）；见 §5 | `runs\w5rev5vis_def_800\run.log:803,879,888,1176` |
| **新视觉 / 坐标 / 宽屏 FAIL** | **0** | — |

R97 的两项修复（R4-DATA-F01 SHOP→Back 丢失 W5 首通回落；R4-AUDIO-01 警告 modal pointer 语义）在双窗的官方真实引擎探针与本席独立真实 Viewport pointer 探针中都成立；chooser 面板在 SHOP→Back 前后像素零变化（只有右侧街景动画在动），没有 pool49 空白卡或商店残留。

## 1. R97 两项修复的双窗复验

### 1.1 R4-DATA-F01 — SHOP→Back 后仍是首通池 34/33（无 pool49）

- HEAD 代码把构造期 fallback 抽为唯一 `LevelRuntime.BuildEffectiveChooserProfile`（`src\Level\LevelRuntime.cs:401-435`）：`AdventureFinished && Definition.Area==5` → `Unlocks=该关首通池`、`AdventureFinished=false`、记录同一条 `LEVEL W5 finished-adventure replay DISABLED ...` 日志。构造函数（`:216`）、`LevelRuntime.ChooserStore.cs:32-40`、`LevelRuntime.Coins.cs:142-149` 三处都走该 helper（静态核对；非本席主角度）。
- 官方 R97 探针 800 真私有 pointer 流程（`:668`）/1280（`:675`）：`open=False ui=Interactive phase=Chooser pool=34→34 same=True replay=False firstTime=True autoPicked=0 bank=0 cards=34 maxSeedIndex=33`；`storeTicks=125 hatch=0 interactive=True guard=20`。finished 5-1（800 `:1100` /1280 `:1108`）：`pool=33→33 same=True replay=False firstTime=True autoPicked=0 bank=0 cards=33 maxSeedIndex=32`。无购买。双窗同值。
- **本席独立真实 Viewport pointer 复验**（不是直调 handler；`GetViewport().PushInput` 的 MouseMotion/MouseButton，宽屏坐标加 ContentOffset=(133,0)；见 §6）：
  - finished 5-2（Level50/AdventureFinished/全49解锁）：初始 `pool34 cards34 maxIdx33 firstTime=True replay=False autoPicked=0 bank=0 waves20 budgets20`；真点 SHOP → 真点 Back 后：`pool34 cards34 maxIdx33 snapFinished=False firstTime=True replay=False autoPicked=0 bank=2 selection=[SUNFLOWER,FLOWER_POT] waveCount=20 budgets=20`（`w5rev5vis_probe_800\run.log:406`；1280 `:413`）。保留的选择正是进店前的 2 张。随后真 pointer 补 4 张到 6 → Start 无警告 → LawnLay → **Battle waves=20 plan=20**，battle 卡就是这 6 张首通卡（`run.log:477`；1280 `:484`）。
  - finished 5-1：初始 pool33/no POT/cards33；进店前真选 `SUNFLOWER`；真 SHOP→Back 后 `pool33 cards33 maxIdx32 snapFinished=False firstTime=True replay=False autoPicked=0 bank=1 selection=[SUNFLOWER] waveCount=10 budgets=10`（`:683`；1280 `:691`）；补 5 张（无 FLOWER_POT 卡）→ Start 无 ROOF 警告 → **Battle waves=10 plan=10**（`:764`；1280 `:772`）。
- 视觉证据（无需只信字段）：官方 800 `08b_...after_shop_back_pool34.png` 与同窗 fresh `01_chooser34_flowerpot.png` **逐字节同**（SHA256 `390798329E460CCE…`）；1280 两张也相同（`451BF7A6A06AB3C7…`）。`13b_...after_shop_back_pool33.png` 同窗等于 `13_replay_disabled_finished51_fallback_chooser33.png`（800 `EC0F9E3135DF793C…`；1280 `B70EE435E7435257…`）。即回店后的 chooser 就是首通全插画 34/33 卡网格（800 08b 末尾一张 FLOWER_POT 盆；13b 无盆卡）。
- **真实时间 pointer 的像素差分**（本席探针先真选 2/1 张再进店）：5-2 800 前后 diff 43292 px，bbox `(465,62)-(775,537)`，**x<465 的 chooser 面板 diff=0**；5-1 800 diff 34555 px，bbox `(473,120)-(775,560)`，面板 diff=0；5-2 1280 diff 63525 px，bbox `(766,75)-(1250,644)`，**x<560 面板 diff=0**；5-1 1280 diff 49796 px，bbox `(887,145)-(1250,672)`，面板 diff=0。差异全部在右侧街景预览（真时间下动画继续），chooser 面板网格/文字/选中/边框像素完全一致。两窗各 4 组对照见 `work\w5rev5vis\diff_shop.py` 输出。
- 两窗官方 probe 全日志 `SEEDPACKET ... no plant reanim` 计数 **0**（R95 同路径 28 条）；与 08b/13b 为全插画图一致。

### 1.2 R4-AUDIO-01 — 警告 modal：按下 gravebutton、仍同按钮抬起才接受、移出取消、键盘静默

原版 `LawnDialog::ButtonPress`(197-200) 鼠标按下播 `SOUND_GRAVEBUTTON`；`ButtonWidget::MouseDown/Up` 按下记录、仍 over 才 `ButtonDepress`；`LawnDialog::KeyDown`(210-234) 直接 `Dialog::ButtonDepress`，不经 ButtonPress、无音。项目 R97 对应 `src\Level\LevelScene.SeedChooser.cs:776-793,876-894,1021-1082,1134-1139`；`LevelScene.cs:3552-3560` 真实鼠标分派。

| 检查（官方探针，800/1280 同行号） | 结果 | 800 行 |
| --- | --- | --- |
| pointer-down YES on SUN：`pressed=WarningYes`，cues 8→9，新增 `sfx:gravebutton.ogg`（无 tap），仍 SUN idx0/queue2/未确认 | PASS | `:189` |
| down YES 后 **release outside**：pressed→None，cues 9→9，仍 SUN idx0，未接受/重选 | PASS | `:190` |
| down Re-pick on ROOF：cues 10→11 仅一条 gravebutton，warning 仍 ROOF 到抬起 | PASS | `:196` |
| 仍 over Re-pick 抬起：清 warning/queue，回 Interactive/Chooser，同 6 选、未确认；cues 10→11→11 无额外音/tap | PASS | `:198` |
| 真实引擎 `Input.ParseInputEvent` 的 Y/N/Space/Esc/Enter(first)/Enter(final)：CueLog 每次前后不变 | PASS | `:435` 起（6 条） |
| SUN YES 后正确进 ROOF idx1/2；Keyboard 语义与 R96 一致；Esc 不开暂停 | PASS | `:189-198,435+` |

**本席独立真 Viewport pointer 复验（新增角度：官方 R97 用私有 handler 直调；本轮用真实 `PushInput` 路径跑同一状态机，且加了“按 A 松 B”的交叉释放）：** 800 `runs\w5rev5vis_probe_800\run.log:176-195`，1280 同号。
- W1 按下 YES（MoveHover 后真 MouseButton pressed）：`pressed=WarningYes cues=8→9 new=sfx:gravebutton.ogg key=SEED_CHOOSER_SUN_WARNING`，未接受。
- W2 按住 YES 移到 **Re-pick** 松开（按 A 松 B）：`pressed=None`，仍 SUN idx0/queue2、cues 9→9、未确认 —— same-button 规则正确取消（若是旧实现会在 NO 上 Repick）。
- W3 真 YES click：cues 9→10 仅 `sfx:gravebutton.ogg`，无 up 音；SUN→ROOF idx1/2，同 6 选、Interactive/未确认。
- W4 按 Re-pick 后移到按钮外 120px 松开：`pressed=None`、ROOF idx1/2 保留、cues 10→11→11（只 down 一条 gravebutton）。
- W5 真 Re-pick click：清 warning/queue、同 6 选、Interactive/Chooser、未确认/未暂停、cues 11→12 仅一条 gravebutton。
- W6/W7 改指针路径后经真实 `Input.ParseInputEvent`：Y 使 SUN→ROOF 且 cues 14→14 静默；Esc 清 ROOF/queue、同 6、未暂停，cues 14→14。
- **视觉（本席新方法）**：按下 YES 时保存截图 `04_sun_warning_held_yes` 与交叉释放后 `05_...after_cross_release` **SHA256 相同**（800 `A11A66A59C2D2E1A…`；1280 `F6B21F1630A2B8C0…`）→ 按下/抬起期间 modal 几何/文字/按钮无跳动、无残留。按下前 `03_sun_warning_before_press` 与 held 的 diff 只在 `(155,545)-(309,583)`（chooser 的 Let's Rock 按钮），**modal 框内 (169..629 × 204..384) 变化 0 px**；这是鼠标离开 Start 后 hover 高亮消失，不是 modal 的错位。

**非阻断观察（历史自绘 modal 的已知近似，R97 未新增绘制）**：`DrawChooserWarningButton`（`LevelScene.SeedChooser.cs:1134-1139`）只画静态 rect/边框/文字，不读 `_chooserPressedButton` 或 hover，因此按下时**没有原版按钮的按下图形反馈**（上面的 held 与 after 图同 SHA 可证）。前几轮视觉审验已把“自绘 LawnMessageBox 风格、不逐像素同官方”接受为非 FAIL，本轮不把它算新 FAIL；若后续要补视觉反馈，可另立条目。

## 2. 5-2 UI 视觉 / 像素几何 / 宽屏（fresh 重跑）

- 官方 profile-locale fresh 双窗各 16 张 PNG；**32/32 与作者 `work\w5-research\m2-r97-probe\` 对应图 SHA256 全同**；除 4 张新增（08b/13b×2窗）外其余 28 张也与上一轮作者 R96 同 → R96/R97 的代码改动未改变任何已审画面。本席逐张计算见 §7；目检范围见 §6。
- `WIDESCREEN attach root=LevelScene position=(133, 0) size=(800, 600) visible=(1066, 600) clip=False overflow=True`（1280 日志）；800 `position=(0,0) visible=(800,600) clip=True`。80 行 `R93M2` 结果归一化后 0 行不同：所有状态、计数、池、坐标、波表、digest 仅窗口行不同。非结果行的差异只有窗口/`wide` 日志、UI 屏幕 X 的 133 偏移（`LEVEL chooser pick ... flight=(... )`）、纹理 cache key、`[AUDIO]` 行序/哈希等；无玩法状态差异。
- **像素几何（本席 `work\w5rev5vis\measure_screens.py`；System.Drawing/PIL 实测）**：

| modal 截图 | border bbox（含） | 尺寸 | 中心 | 缩放对 800 | 文字墨迹四边最小内距 |
| --- | --- | --- | --- | --- | --- |
| 800 `04a_start_sun_warning_modal` | (169,204)-(629,384) | 461×181 | (399,294) | — | 上22/下23/左24/右24 px |
| 800 `04b_roof_after_sun_yes` | (169,204)-(629,384) | 461×181 | (399,294) | — | 上22/下23/左68/右68 |
| 800 `12_cn_roof_warning_modal` | (169,204)-(629,384) | 461×181 | (399,294) | — | 上19/下23/左124/右119 |
| 1280 `04a` | (363,245)-(915,461) | 553×217 | (639,353) | 宽 1.1996 / 高 1.1989 | 上27/下28/左28/右30 |
| 1280 `04b` | (363,245)-(915,461) | 553×217 | (639,353) | 同上 | 上27/下28/左81/右81 |
| 1280 `12` | (363,245)-(915,461) | 553×217 | (639,353) | 同上 | 上23/下28/左151/右143 |

  预测 center（以屏幕中心 640,360 加 (800center−400,300)×1.2）= (638.8,352.8)，实际 (639,353) ≤0.2px。墨迹（标题/正文/按钮文字）全部在框内，最小内距 ≥19px（800）/≥23px（1280），无文字/按钮越框，无裁切；`04a↔04b` 同框（进第 2 条警告不跳布局）。
- **全屏暗幕覆盖**：有 modal 时四角与中点的屏幕像素与无 modal 的 `01` 比亮度比 0.613–0.622（800）与 0.615–0.622（1280）；框外整帧平均亮度比 0.612（800）/0.614（1280）。即 1280 下 dim 也覆盖整个 1280×720 窗口（含两侧 133px 边带），无未压暗条。
- 目检 fresh 800 的 `08b/13b`（回店后 34/33 全插画 chooser）、`04a/04b`（EN SUN 两行与 Roof 单行）、`06_battle_20_pots`（20 个 base 盆按 4 列×5 行、斜坡贴图、无 col4 盆）、`07_bought_pot_with_cabbage`（(4,2) 真买盆 x360,y260，盆上叠 Cabbage）；1280 的 `08b/13b`、`04a`、`12`（CN `警告/你确定这关不使用花盆吗？/是/重选`，全在框内）。其余以 32/32 SHA 同 + 前轮已目检为证，不冒称逐张目检。没有看到新错位、白边、溢出、空卡或商店残留。
- 独立探针 800/1280 的 `12_fin52_battle20_after_shop` / `22_fin51_battle10_after_shop` 与作者 R97 的 11/14（800）及 1280 对应图 **SHA256 也完全一致**（800 `BC1C758E…` / `DE6560D6…`，1280 `833D8138…` / `EBB8D7C0…`），说明真 pointer 回店后再进 Battle 的画面与作者冻结路径同。

## 3. 5-1 边界 / 近期改动无回归

- 官方 `R49W5M1Probe` 800 /1280-Wide 各 144/0（`run.log:2413`），VALUES 91/0 双窗同：`potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；window 800x600 / visible 1066×600。`R49` 的 25 盆、奖励、digest 类值未因 R97 改变（未重扫旧全量；按 lead 仅此边界）。
- 本席独立探针 finished 5-1 SHOP→Back（§1.1）另证 5-1 首通 33 池无 FLOWER_POT、回店后不弹 ROOF 警告、Battle 10 波：`run.log:683,764`。

## 4. 非阻断观察 / 范围说明

- **`OBS-01` 仍在（非产品，证据口径）**：任务默认 `work\r142-chooser-rerun.ps1 -Locale en` 800 给 `R93M2 SUMMARY ... pass=76 fail=3`（`runs\w5rev5vis_def_800\run.log:1176`）；3 条 FAIL 全为 CN 段（`:803,879,888`）：`chinese=False`、CN PUFF 返回英文、CN roof modal 返回 EN。原因仍是 runner 无条件传 `--locale=en --lang=en`，命令行覆盖优先于 profile 的 zh-Hans。同一 HEAD 用本席仓外 runner 副本（只删这两行；`work\w5rev5vis\runner-nolocale.ps1`，SHA256 `723659E3…`）得 79/0 且 `12_cn_*` 是真实中文。**不是 5-2 产品缺陷，也不把它写成 79/0 的默认 runner 结果。** 任务 runner 未改。
- **范围切换/Dave**：finished profile 仍走 `InitializeDave(raw profile)`（`LevelRuntime.cs:253`，MECH 第四轮观察）；本席未把它当视觉 FAIL，仅说明 W5 finished replay 不会恢复（Area5 gate / 无 opt-in）；本轮不要求 pool49 全图或自动选卡。
- **代码卫生观察（非视觉）**：`LevelRuntime.cs:218-223` 构造函数对 `_chooserDecision` 连续赋值两次（R97 合并遗留；第二次覆盖第一次同值结果，无行为差异；MECH4 也提过）。不阻断，建议清理。
- 不在本席结论：Core/golden/selftest/validate/CoordinateGate/LevelIdGate/capability（其它席/lead 自跑，本席未跑）；未做 HD/1920×1080/全屏、未听音频（`--mute`，只 CueLog）、未自然打穿 20/10 波结算；未重扫 pre-4-1/W4 旧全量；不验证 pool49 replay 美术（按 R96 裁定本轮不可达/deferred）。

## 5. 本轮新方法（相对前四轮）

1. **R97 新改动的真实 Viewport pointer 双窗验证**：官方 R97 探针新增的 modal 按下/抬起检查是直调私有 `HandleChooserPointerDown/Up`；本席在仓外 scratchproj 写 `W5Review5VisualProbe`，用 `GetViewport().PushInput(MouseMotion/MouseButton)`（宽屏坐标加 offset=(133,0)；`--wide=1`）从 fresh 选卡到警告 modal，走按下/按住/移到另一按钮松开/移出松开/正常 click，并断言 cue 日志与状态机；两窗各 24/0。新增 **按 A 松 B 取消** 这一原版 same-button 边界的正向用例（W2）。
2. **SHOP→Back 用真实 Viewport pointer（含先选卡）+ 像素差分**：先真选 2/1 张 → 真点 SHOP 打开真 StoreScreenOverlay → 等 interactive → 真点 Back → 断言 pool/firstTime/选择保留 → 再真 pointer 补卡→Start→Battle。对同一窗前/后截图做像素 diff：只右側街景动画动、chooser 面板 0 px 变化（4 组）——不是只看两张不同图。
3. **按下态像素核查**：`03/04/05` 截图的 SHA 与 bbox 差分证明按下/交叉释放不改 modal 框内像素；识别出历史自绘 modal 无按下图形的观察（未计 FAIL）。
4. **独立像素量测**：`measure_screens.py` 自动对 EN/CN 3 种 modal × 双窗的边框 bbox/中心/缩放/墨迹内距/暗幕亮度比；`diff_shop.py` 量 chooser 面板 diff 为 0。
5. **完整 80 行逐项 800↔1280 归一化比对**（官方）+ **24 行独立 PASS 明细跨窗比对**（仅 S0 窗口尺寸行按设计不同）。

## 6. 新探针与复现

- 官方（同二进制，先 800 含 build → 1280 `-NoBuild`）：
```powershell
pwsh -NoProfile -File work\w5rev5vis\runner-nolocale.ps1 -Tag w5rev5vis_noloc_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\w5rev5vis\runner-nolocale.ps1 -Tag w5rev5vis_noloc_1280 -Locale profile -Resolution 1280x720 -Wide -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5rev5vis_m1_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5rev5vis_m1_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5rev5vis_def_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900 -NoBuild   # OBS-01 76/3
```
- 本席独立 scratch 探针（仓外 `work\w5rev5vis\scratchproj`；由第四轮 DATA 席的 37d45b1 镜像复制，随后把 HEAD 的 `LevelRuntime.cs`/`LevelRuntime.ChooserStore.cs`/`LevelRuntime.Coins.cs`/`LevelScene.SeedChooser.cs` 覆盖并逐文件 SHA256 核对相等；再加 `src\Dev\W5Review5VisualProbe.cs/.tscn`）：
```powershell
dotnet build work\w5rev5vis\scratchproj\PVZGodotZP.sln -c Debug --nologo   # 0 errors, 157 warnings, 11.07 s（scratch）
pwsh -NoProfile -File work\w5rev5vis\run-scratch.ps1 -Tag w5rev5vis_probe_800 -Resolution 800x600 -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File work\w5rev5vis\run-scratch.ps1 -Tag w5rev5vis_probe_1280 -Resolution 1280x720 -Wide -TimeoutSec 600 -NoBuild
python work\w5rev5vis\measure_screens.py
python work\w5rev5vis\diff_shop.py
```
- 官方 800 build：`runs\w5rev5vis_noloc_800\build.log` = **0 errors / 239 warnings / 16.84 s**。本席未再跑 Core 等（见 §4）。

## 7. 证据索引（相对 `D:\all\项目\DSH工作区`）

| 证据 | 关键值 / 行 |
| --- | --- |
| 官方 800 log | `runs\w5rev5vis_noloc_800\run.log`，1421 行，213408 B，SHA256 `E6EDA2A38EAC1097804B0001…`；SUMMARY `:1183`；window `:15`；R97 modal `:189-198`；键盘 `:435+`；R97 SHOP 5-2 `:668`、5-1 `:1100` |
| 官方 1280 log | `runs\w5rev5vis_noloc_1280\run.log`，1425 行，213992 B，SHA256 `A842D960615F2D5CE4D144C3…`；SUMMARY `:1191`；window `:15`；R97 modal `:189-198`；键盘 `:435+`；R97 SHOP 5-2 `:675`、5-1 `:1108` |
| R49 5-1 800 / 1280 | `runs\w5rev5vis_m1_800\run.log`（3082 行，428626 B）、`runs\w5rev5vis_m1_1280\run.log`（3079 行，428639 B）；各 SUMMARY `:2413`，VALUES `:535`（91/0 同字段） |
| 默认 runner OBS-01 | `runs\w5rev5vis_def_800\run.log`；76/3 `:1176`，FAIL `:803,879,888`；SHA256 `8F11F80308DD98C3852803B2…` |
| 独立探针 800 /1280 | `runs\w5rev5vis_probe_800\run.log`（950 行，149519 B；SUMMARY `:766`；W1 `:176`、W2 `:179`、W3 `:183`、W4 `:185`、W5 `:187`、W6 `:193`、W7 `:195`；E52-3 `:406`、E52-6 `:477`；E51-3 `:683`、E51-6 `:764`）；`runs\w5rev5vis_probe_1280\run.log`（960 行，150703 B；SUMMARY `:774`；对应 `:176,183,185,413,484,691,772`） |
| 独立探针源码/场景 | `work\w5rev5vis\scratchproj\src\Dev\W5Review5VisualProbe.cs`、`.tscn`；runner `work\w5rev5vis\run-scratch.ps1` |
| 量测脚本 | `work\w5rev5vis\measure_screens.py`、`work\w5rev5vis\diff_shop.py`、仓外 runner `work\w5rev5vis\runner-nolocale.ps1`（SHA256 `723659E3…`） |
| fresh 关键 PNG（800；1280 同名换 tag） | `runs\w5rev5vis_noloc_800\w5rev5vis_noloc_800_{00_intro_roof_street_preview,01_chooser34_flowerpot,04a_start_sun_warning_modal,04b_roof_after_sun_yes,06_battle_20_pots,07_bought_pot_with_cabbage,08_replay_disabled_finished52_fallback_chooser34,08b_replay_disabled_finished52_after_shop_back_pool34,12_cn_roof_warning_modal,13_replay_disabled_finished51_fallback_chooser33,13b_replay_disabled_finished51_after_shop_back_pool33,11_replay_disabled_finished52_first_run20waves,14_replay_disabled_finished51_first_run10waves}.png` |
| 回店后像素同 SHA | 08b 800 `390798329E460CCE50B67783F159D8EA3071F43B2C140FEE4385FCCDD9A3E006`（= fresh 01 800）；13b 800 `EC0F9E3135DF793C8B57013486155CBB216EB2A9ED7E7EF87DEA77756AC324A2`（= 13）；08b 1280 `451BF7A6A06AB3C75634A41FDCCA56F59BEF7D98B3C5D95B4982E73DD6D907A0`（= 01 1280）；13b 1280 `B70EE435E7435257C9D65D86EC652F9BD5C519B51A8561C2389B28B1051282F2`（= 13） |
| 作者对照 | `work\w5-research\m2-r97-probe\r97a_800_*`、`r97b_800_*`、`r97_final_1280_*`：本席 32/32 逐张 SHA256 同；上一轮 `m2-r96-probe` 28/28 同 |
| 探针按下态截图（800） | `runs\w5rev5vis_probe_800\..._{03_sun_warning_before_press,04_sun_warning_held_yes,05_sun_warning_after_cross_release}.png`；04 与 05 SHA 同 `A11A66A59C2D2E1A…`；03↔04 diff 仅 `(155,545)-(309,583)`，modal 框内 0 |
| 探针 SHOP 前/后图（800） | `..._{10_fin52_before_shop,11_fin52_after_shop_back,20_fin51_before_shop,21_fin51_after_shop_back}.png`；chooser 面板（x<465）diff=0；1280 对应图 x<560 diff=0（§1.1） |
| HEAD 行锚 | `src\Level\LevelRuntime.cs:216-223,401-435`；`LevelRuntime.ChooserStore.cs:29-40`；`LevelRuntime.Coins.cs:140-149`；`LevelScene.SeedChooser.cs:776-793,876-894,1021-1082,1084-1101,1134-1139`；`LevelScene.cs:3552-3560` |
| 原版证据 | `LawnDialog.cpp:197-234`（ButtonPress SOURCE_GRAVEBUTTON / KeyDown 静默）、`:300-360`（dialog Draw 图像按钮）、`Dialog.cpp:448-460`；`SeedChooserScreen.cpp:556-566`（DisplayRepickWarningDialog） |

**最终判定（W5-M2 第五轮视觉 / 坐标 / 宽屏席，HEAD `00d904f`，首通范围）：PASS（产品级）；新 FAIL=0。** R97 的 SHOP→Back 首通回落与警告 modal 按下/抬起语义经双窗 fresh 官方探针（各 79/0）和独立真实 Viewport pointer 探针（各 24/0）复验成立；回店后 chooser 面板像素与 fresh 同、无 pool49 空白卡；5-2 警告 modal 双窗几何/文字/暗幕通过；5-1 边界各 144/0。`OBS-01`（默认 runner 强制 locale 的 3 CN FAIL）仍是非产品证据口径，不计产品 FAIL。
