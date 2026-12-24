# W5-M2 第四轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m2-review4-visual`（W5-M2 第四轮视觉 / 坐标 / 宽屏只读席；未参与 R93–R96 制作）。
> Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review4`。项目：`D:\all\项目\PVZGodotZP`，审验 HEAD=`37d45b17346bc6df34a1b8a463efcbfb58cc0bd3`（`37d45b1`，R96 键盘 modal + W5 finished replay 本轮停用）。
> 开工 `git status --short` 为空；本席未改 production/test、未 commit；仓内只新增本文件。运行证据在仓外 `D:\all\项目\DSH工作区\runs\w5rev4vis_*`，runner 副本在 `work\w5rev4vis\`（下文相对 `D:\all\项目\DSH工作区\`）。
> 已读：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` 全文（含 R96 首通范围 / deferred replay 记录）；`docs\W5_M2_R93.md`..`R96.md` 全文；`INDEPENDENT_W5_M2_REVIEW1..3_{VISUAL,DATA,MECH}_R141.md` 结论与发现（三份 VISUAL 全文，DATA/MECH 结论、FAIL 与关键段）；`W5_M1_R49..R93.md` 各轮标题/修法/结论；原版 `work\pvz_research\_src\PvZ-Portable\src\Lawn\Widget\LawnDialog.cpp:210-234`。

## 0. 结论（先给 lead）

**PASS（产品级）— 在 HEAD `37d45b1`、本轮首通范围内，未发现新的视觉 / 坐标 / 宽屏 FAIL。**

- R96 `W5M2R3-MECH-01` 的 `Y/Space/Enter/KpEnter`=YES、`N/Esc`=NO/Re-pick 键盘路径经官方探针真实引擎按键派发、800×600 与 1280×720-Wide 双窗复验通过；`Esc` 不再把暂停菜单叠到警告框上。
- R96 的 W5 finished replay 停用/首通回退在双窗均成立：finished 5-2 / 5-1 分别回落 34 / 33 卡首通池，0 张自动 Dave 选卡、0 张无插画卡；Battle 为首通 20 / 10 波。第三轮 `W5M2-R3-VIS-01`（pool49 选卡 8 张卡空白）随该入口本轮停用而不再可达；本席不要求 pool49 回放/美术补齐。
- 上轮视觉/坐标修复没有观察到回归：EN/CN 警告文案、50px tooltip、两行 SUN 句、警告框 800/1280 几何、FLOWER_POT 20 盆 4 列斜坡、买盆/叠种均保持；5-1 边界 R49 双窗 **144/0**。

| 本轮 fresh 检查 | 结果 | 证据 |
| --- | --- | --- |
| 官方 `R93W5M2Probe` 800×600，profile 语言（不传 `--locale`） | exit0；**61 pass / 0 fail** | `runs\w5rev4vis_noloc_800\run.log:1055` |
| 官方 `R93W5M2Probe` 1280×720-Wide，同二进制 `-NoBuild` | exit0；**61 / 0**；visible=1066×600 window=(1280,720) | `runs\w5rev4vis_noloc_1280\run.log:15,1055` |
| 800↔1280 明细逐行比对 | 各 62 行 `R93M2`；tag 归一化后仅 **2 行**不同（window visible size、SUMMARY 的 wide/out），所有状态/坐标/文案/波表同值 | 两 run.log `^R93M2 ` 行 |
| 任务默认 runner `-Locale en`，800 含 build | exit0；**58 pass / 3 fail**；3 FAIL 全是已知 `OBS-01` CN 段被 `--locale=en` 覆盖（非产品） | `runs\w5rev4vis_def_800\run.log:735,811,820,1050`；build.log 0 errors / 239 warnings / 14.31 s |
| 官方 `R49W5M1Probe` 5-1 边界，800×600 / 1280×720-Wide | exit0；各 **144 pass / 0 fail**；VALUES 91/0；25 盆、奖励 FLOWER_POT 等不变 | `runs\w5rev4vis_m1_{800,1280}\run.log:535,2413` |
| 截图确定性 & 双窗 | 每窗 14 张，共 28 张 PNG 与作者 R96 `work\w5-research\m2-r96-probe\` 对应证据逐张 **SHA256 全同（28/28）** | 本席脚本比较 `runs\w5rev4vis_noloc_*\*.png` |
| **新视觉/坐标/宽屏 FAIL** | **0** | — |

## 1. 第三轮两个 FAIL 的本轮状态

### 1.1 `W5M2-R3-VIS-01` — 入口已按 R96 裁定停用，当前首通路径不再可达

- R96 在 `LevelRuntime` 的 chooser-profile snapshot 处对 `AdventureFinished && definition.Area == 5` 回退：Chooser 池用该关定义的首通池，snapshot `AdventureFinished=false`；`ChooserAdventureReplay` 另加 `Plan.Area != 5`。HEAD 行锚：`src\Level\LevelRuntime.cs:216-234,408`。
- fresh 800 与 1280 的 `R96 scope gate` 实测（`run.log:599,972`）：finished 5-2 `replay=False firstTime=True pool=34 maxSeedIndex=33 cards=34 autoPicked=0 bank=0`；finished 5-1 `replay=False firstTime=True pool=33 maxSeedIndex=32 cards=33 autoPicked=0 bank=0`。
- **像素证据**：800 的 `08_replay_disabled_finished52_fallback_chooser34.png` 与同窗 fresh `01_chooser34_flowerpot.png` 字节完全相同（SHA256 `390798329e460cce…`）；1280 两张也完全相同（`451bf7a6a06ab3c7…`）。即 finished 5-2 的 chooser 就是有完整插画的 34 卡首通网格（8 列×4 行+2 张），没有 pool49、没有空白卡或 Dave 锁定卡。800 的 `13_replay_disabled_finished51_fallback_chooser33.png` 目检为完整 33 卡（8×4+1，全插画，无 FLOWER_POT 卡）。
- 两窗 `run.log` 中 `SEEDPACKET … no plant reanim` 警告数 **0**（第三轮 R95 同路径为 28 条）；与截图对应，8 张空白 dataOnly 卡不再出现。
- 首通回退后的 Battle：`08` 后的真选 6 卡（含 SUNFLOWER+FLOWER_POT）无警告确认；finished 5-2 为 `actualWaves=20 planWaves=20 budgets=20 flags=[9,19] base9=4`（非 30 波/flags29/base10=5，`run.log:670`），`11_replay_disabled_finished52_first_run20waves.png`；finished 5-1 为 `actualWaves=10 planWaves=10 budgets=10 flags=[9]`（`run.log:1053`），`14_replay_disabled_finished51_first_run10waves.png`。双窗同值。
- **不把 pool49 美术当 PASS 条件**：本轮范围明确只要求首通；上述结论是“按裁定入口不可达”，不是声称 8 张 dataOnly 植物插画已补齐。R96 的 `WORLD5_SCOPE.md:37,316` 保留 M9 后 replay 债务记录。

### 1.2 `W5M2-R3-MECH-01` — 警告 modal 键盘路径（视觉/状态复验）

- 原版 `LawnDialog.cpp:219-228`：`SPACE/RETURN/'y'/'Y'` → `ID_YES`；`ESCAPE/'n'/'N'`（有 NO 按钮）→ `ID_NO`。R96 在 `_UnhandledKeyInput` 的 `_resumePrompt` / `_paused` / chooser ESC 分支**之前**优先把活动警告框的键交给 `HandleChooserWarningKey`，并吞掉事件（HEAD `src\Level\LevelScene.cs:4083-4100`）；`AcceptChooserWarning` / `RepickChooserWarning` 复用 R95 队列逻辑（`src\Level\LevelScene.SeedChooser.cs:1009-1058`，绘制 `:1061-1079` 未改动）。
- 官方探针用 `Input.ParseInputEvent` 做真实按键 press/release。800/1280 同值（800 `run.log` 行号，1280 同行号）：
  - `:428` fresh 无日照无盆队列 2：SUN warning，Chooser/Interactive/unpaused/unconfirmed。
  - `:431` `Y` → ROOF，`index=1`（2/2），仍 Chooser/Interactive/unpaused，6 选未确认；`:433` `N` → 清 warning/queue，回 Interactive，保留同 6 选，未确认。
  - `:438` 再次 Start → `Space` → ROOF index1，仍未确认；`:440` `Esc` → 清 warning/queue，回 Interactive/Chooser，`paused=False`（未开暂停菜单），同 6 选未确认。
  - `:445` 再次 Start → `Enter` → ROOF index1；`:452` 第二次 `Enter`（队列耗尽）→ 才确认 6 卡进 LawnLay/Ready，`key=''`。7 项 R96 键盘检查在两窗全 PASS，未出现输入穿透/旧警告残留。
- **画面证据**：本席对 fresh 的 `04a_start_sun_warning_modal`、`04b_roof_after_sun_yes`、`12_cn_roof_warning_modal` 六张图做像素边框测量：800 全部 `bbox=(169,204)-(630,385)`（461×181，中心 399.5,294.5）；1280 全部 `bbox=(363,245)-(916,462)`（553×217，中心 639.5,353.5）。1280/800 宽高比≈1.200，缩放一致（294.5×1.2≈353.5）；水平中心 399.5/639.5 与窗中心 400/640 相差 0.5px；与 460×180 的 2px 黄边取整一致；全屏 dim/文字/按钮不越框。`04b` 与 `04a` 同一坐标框，说明队列进入第 2 条后重绘沿用同一模态几何，无布局跳动。`12` CN 为官方中文标题/正文/按钮（`警告`/`你确定这关不使用花盆吗？`/`是`/`重选`）。
- `04a`/`04b` 与上一轮改动前的 R95 证据尺寸/哈希亦一致（本席 800 `04a` = `AAE72250…`，`04b` = `6D86B072…`；1280 `12` = `CE6A2BC3…`），即 R96 未碰绘制导致视觉回归。

## 2. 本轮双窗复验的其它视觉 / 坐标 / 宽屏项

- **宽屏呈现根**：1280×720-Wide 实测 `window visible size | visible=1066x600 window=(1280, 720)`（`:15`），800 为 `visible=800x600 window=(800,600)`。除这行与 SUMMARY 的 tag/wide/out，62 行探针明细逐字相同。没有用窗口宽/可见宽参与玩法判定；R96 新增逻辑只是键盘 UI 分发与 profile snapshot，不涉及 `GetViewport`/`WidescreenLayout` 坐标推导。
- **5-2 fresh**：800/1280 均完整 roof intro（IntroEnd6000、street10/house live）→ 34 卡选卡（FLOWER_POT 末位，全插画）→ EN PUFF `Nocturnal - sleeps during day` tooltip 184×50、SPIKEWEED 文案、FLOWER_POT 推荐 111×39 → 无盆无日照 SUN→ROOF 双警告 → 真点 Re-pick 保留 6 选 → 加 FLOWER_POT/SUNFLOWER 后确认 → Battle `grazetheroof`、20 个 base FLOWER_POT 仅占 col0..3×row0..4、斜坡 Y；`(4,2)` 买盆 `x360,y260` 扣 25 sun、Cabbage 叠种盆存活为顶层。本席新目检了 800 的 01/04a/04b/06/07/08/12/13 与 1280 的 04a/06/08；其余以探针字段/作者同哈希为证，不冒称逐张目检。未见新错位/白边/溢出。
- **5-1 边界**：R49 双窗各 144/0（VALUES 91/0）：`potCount=25`、`bungeeWaves=[5,9]`、`sky=2`、`releasedDrops=1`、`awardSeed=FLOWER_POT`、`savedLevel=42`、`hasFlowerPot=True`。`r50` 之后已连续通过，不再重扫 pre-4-1/W4 旧全量。
- 对照上轮 R49 的 144/0，R96 的键位入口改动未改变 chooser 鼠标路径、结算/奖励、5-1 数值；官方 probe 已把 R95 的 replay 场景更新为 R96 负面 gate，本席按 R96 版实际结果 61/0 双窗记 PASS。

## 3. `OBS-01`（非产品，仍存在）

任务默认 runner `work\r142-chooser-rerun.ps1` 仍无条件传 `--locale=$Locale --lang=$Locale`。本轮用 `-Locale en` 800 得 **58/3**：3 条均为 CN profile 段被强制英文覆盖（`run.log:735,811,820`；`chinese=False`，PUFF 返回英文，CN roof modal 返回 EN）。改用本席仓外 runner 副本 `work\w5rev4vis\runner-nolocale.ps1`（不向 Godot 传 `--locale/--lang`；任务 runner 未改）后，同一 HEAD/二进制 800 与 1280 各 **61/0**，CN 断言 `chinese=True` 且中文文案真表通过。**不是 5-2 产品缺陷，但官方 61/0 只应在 profile 语言模式引用，不能写成默认 runner 的结果。**

## 4. 方法（相对第三轮的新角度）与诚实边界

本席采用的新增/独立角度：
1. **对 R96 新键盘图的完整 800↔1280 明细对齐**：用官方真实引擎 `Input.ParseInputEvent` 的 Y/N/Space/Esc/Enter 双键序列重跑，不读取作者 LOG 作结论；再逐行比较两窗与截图。
2. **像素几何**：对 `04a/04b/12` 六张新跑截图测黄边 bbox/中心/缩放（上表 §1.2），并检查 `04a↔04b` 同框。此前只测了 R95 的帧。
3. **回退后的空白卡交叉证据**：`08` 与 fresh `01` 的 800/1280 四张图逐对 SHA256 同；同时查 `run.log` 的 `no plant reanim` 计数 = 0（R95 为 28），证明“没有空白卡”不只是主观看图。
4. **5-1 官方 R49 双窗**再次确认 25 盆、奖励、digest 不回归；两窗 VALUES/SUMMARY 的通过数与核心字段一致。

**未验 / 不得算 PASS**：
- 本席未重跑 Core / `validate-data` / selftest / save golden / CoordinateGate / LevelIdGate / capability（其它席各自）；未做独立 scratch probe。未做 1920×1080/HD/全屏，未做音频听感（`--mute`），未用 OS 级真实键盘（官方探针为引擎 `ParseInputEvent`），未自然打穿 20 波/10 波结算。
- `R93W5M2Probe` 的 800/1280 主结果在 02:05–02:06 完成；R49 双窗在 02:12（`-NoBuild`，加载 02:05:24 构建的 dll）。**02:12:22–02:13:05 期间工作树被其它并行工作改动**：`src\Dev\R93W5M2Probe.cs`、`src\Level\LevelRuntime.ChooserStore.cs`、`src\Level\LevelRuntime.Coins.cs`、`src\Level\LevelRuntime.cs`（本席未改；非本报告的 HEAD 结论）；02:13:30 后该树重新构建。**本报告只对 `37d45b1` commit 负责；最终交付前请 lead 决定是否用干净树复跑/提交。**
- 范围：只验 5-2 / 5-1 边界 / R96 近期改动在首通路径的视觉/坐标/宽屏；不重扫 4-1 之前及 W4 旧全量；不要求/不验证 pool49 finished replay 的 8 张 dataOnly 美术。

## 5. 证据索引（相对 `D:\all\项目\DSH工作区`）

| 证据 | 路径 / 关键值 |
| --- | --- |
| 本席 profile 800 log（195575 B，1299 行） | `runs\w5rev4vis_noloc_800\run.log`；SUMMARY `:1055`；R96 键盘 `:428-452`；fallback `:523-670,972-1053`；0 fail / 0 no-reanim |
| 本席 profile 1280 Wide log（194023 B，1289 行） | `runs\w5rev4vis_noloc_1280\run.log`；SUMMARY `:1055`；`window visible size :15`；0 fail / 0 no-reanim |
| 默认 runner 800 log（194791 B） | `runs\w5rev4vis_def_800\run.log`；58/3 `:1050`；3 FAIL `:735,811,820`；`build.log` 0 errors / 239 warnings / 14.31 s |
| 5-1 R49 800 / 1280 | `runs\w5rev4vis_m1_800\run.log`、`runs\w5rev4vis_m1_1280\run.log`；各 144/0 `:2413`、VALUES 91/0 `:535` |
| fresh 关键 PNG（800；1280 同名换 tag） | `runs\w5rev4vis_noloc_800\w5rev4vis_noloc_800_{01_chooser34_flowerpot,04a_start_sun_warning_modal,04b_roof_after_sun_yes,06_battle_20_pots,07_bought_pot_with_cabbage,08_replay_disabled_finished52_fallback_chooser34,12_cn_roof_warning_modal,13_replay_disabled_finished51_fallback_chooser33,11_replay_disabled_finished52_first_run20waves,14_replay_disabled_finished51_first_run10waves}.png` |
| 作者 R96 对照 | `work\w5-research\m2-r96-probe\r96a_800_*`、`r96_final_1280_*`；28/28 与上表本席 fresh PNG 逐张 byte-identical |
| 本席无 locale runner 副本（仓外） | `work\w5rev4vis\runner-nolocale.ps1`（任务 runner 未改） |
| 原版键盘证据 | `work\pvz_research\_src\PvZ-Portable\src\Lawn\Widget\LawnDialog.cpp:210-234`（KEYCODE_SPACE/RETURN/Y/ESCAPE/N） |
| HEAD 行锚（`37d45b1`） | `src\Level\LevelScene.cs:4083-4100`；`src\Level\LevelScene.SeedChooser.cs:1009-1079`；`src\Level\LevelRuntime.cs:216-234,408` |

复现命令（任务 runner 默认 800，得 58/3 仅 CN 段）：
```powershell
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5rev4vis_def_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\w5rev4vis\runner-nolocale.ps1 -Tag w5rev4vis_noloc_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File work\w5rev4vis\runner-nolocale.ps1 -Tag w5rev4vis_noloc_1280 -Locale profile -Resolution 1280x720 -Wide -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5rev4vis_m1_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5rev4vis_m1_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
```

**最终判定（W5-M2 第四轮视觉 / 坐标 / 宽屏席，HEAD `37d45b1`）：PASS（产品级）；新 FAIL=0。** R96 键盘路径在真实双窗引擎按键序列下全部通过；W5 finished profile 已按 R96 范围裁定回退到 34/33 首通池，8 张空白卡不再可达，20/10 波首通 schedule 成立；R95 的 UI/几何/坐标无回归。`OBS-01`（默认 runner 的 CN 3 FAIL）仍是非产品证据口径。**注意**：其它并行工作在 02:12+ 污染工作树，本报告结论只合用于 37d45b1。
