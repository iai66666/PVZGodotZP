# W5-M2 第三轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m2-review3-visual`（W5-M2 第三轮视觉 / 坐标 / 宽屏只读席；未参与 R49–R95 制作）。
> Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review3`。项目：`D:\all\项目\PVZGodotZP`，HEAD=`2e717f2`（`2e717f298647b4951d3a2e43548748a4c8abc4e0`，R95 修复提交）。
> 开工 `git status --short` 为空；本席未改 production/test、未 commit；仓内只新增本文件。仓外证据/脚本在 `D:\all\项目\DSH工作区\{runs,work,appdata}\\w5rev3vis*`（下文 `runs/`、`work/` 均相对 `D:\all\项目\DSH工作区\`）。
> 已读：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` 的 5-1/5-2、intro、replay、选卡、范围段（含 :174）；`docs/W5_M2_R95.md` 全文，`docs/W5_M2_R94.md` 的任务相关段，`docs/W5_M2_R93.md` 的 replay/pool49 段；`docs/INDEPENDENT_W5_M2_REVIEW1_{VISUAL,DATA,MECH}_R141.md` 与 `REVIEW2_{VISUAL,DATA,MECH}`（REVIEW2 VISUAL/DATA/MECH 全文）；`W5_M1_R49..R93.md` 逐份标题/结论行；原版 `work/pvz_research/_src/PvZ-Portable/src/Lawn/Widget/SeedChooserScreen.cpp:556-698` 与 `ToolTipWidget.cpp` 相关段（R95 diff 对照）。

## 0. 结论（先给 lead）

**FAIL（第三轮视觉 / 坐标 / 宽屏席）— 新发现 1 项 5-2 可达 UI 视觉缺陷 `W5M2-R3-VIS-01`（中，非 R95 回归）；R95 第二轮修复在 fresh 双窗全部复验通过，未发现 R95 引入的视觉/坐标/宽屏回归。**

| 项 | 结果 | 证据 |
| --- | --- | --- |
| **新 FAIL `W5M2-R3-VIS-01`** | **1 项（中）**：finished-adventure replay 的 pool49 选卡中 **8/49 张卡只有底图+价格、无植物插画**（COFFEE_BEAN / GARLIC / UMBRELLA_LEAF / MARIGOLD / GATLING_PEA / GLOOM_SHROOM / CATTAIL / GOLD_MAGNET）；Dave 选中的 MARIGOLD 在 bank 同样空白。R93 引入 pool49 起即有，R95 未触碰；前两轮 VISUAL 未列。 | §1；`runs/w5rev3vis_noloc_800/w5rev3vis_noloc_800_08_replay_dave_autopicks.png`、`…10a_upgrade_warning_winter_melon.png`；`run.log:930-1112,1216-1398` |
| R95 官方 `R93W5M2Probe` 800×600（profile 语言，无 CLI locale 覆盖） | exit0；**67 pass / 0 fail** | `runs/w5rev3vis_noloc_800/run.log:827`（SUMMARY） |
| R95 官方 `R93W5M2Probe` 1280×720 Wide（同一二进制，-NoBuild） | exit0；**67 / 0**；visible=1066×600 window=(1280,720) | `runs/w5rev3vis_noloc_1280/run.log:827` |
| 800↔1280 探针明细逐行比对 | 68 行 `R93M2` 完全一致，**仅 window visible size 一行不同** | 两个 noloc run.log |
| 截图确定性 | fresh 18 张/窗（共 36 张）与作者 R95 证据 `r95c_800_*` / `r95_final_1280_*` **逐张 SHA256 相同（36/36）** | §4 表 |
| 任务默认 runner `-Locale en`，800 含 build | exit0；**64 pass / 3 fail**；3 FAIL 仍是 REVIEW2 OBS-01 的 CN 段（被 `--locale=en` 覆盖），**非产品 FAIL** | `runs/w5rev3vis_800/run.log:575,651,660,823`；build.log 0 errors/240 warnings/14.25 s |
| 官方 `R49W5M1Probe` 5-1 边界双窗 | 各 exit0；**144 / 0**；VALUES 91/0；25 pots / FLOWER_POT 奖励等不变 | `runs/w5rev3vis_m1_{800,1280}/run.log:535,2413` |
| 仓外 scratch 视觉探针（新角度）双窗 | 各 exit0；**99 / 0**；143 行 `R3V` 逐行仅 window visible size 一行不同 | `runs/w5rev3vis_scratch_{800,1280}/run.log`；§2.3–2.4 |
| **R95 回归 / 其它新 FAIL** | **0**（除 §1 历史池暴露项） | — |

**范围判定提示（请 lead 决定是否按门禁打回）：** §1 的 8 张卡来自 pool49（finished-adventure replay）中的 **dataOnly** 植物（P_35..P_48，`reanim:null`，非 W5 必需范围）。`WORLD5_SCOPE.md:174` 写「P_41..P_49 不在 W5 必需范围…5-1..5-9 chooser 池最大是 0..39」；但 R93/R94/R95 都把「finished replay 实际 pool49」作为已做功能并实测（`W5_M2_R95.md:23`、R94 §2），本轮也是 5-2 视觉范围。因此：**按已宣称的 pool49 replay 选卡 UI 口径＝可见的产品级视觉缺陷（应为 FAIL）；即便 lead 认定 dataOnly 卡属范围外未实现角色，它也必须被显式记录，不能写成「0 新问题」。**

## 1. 新 FAIL `W5M2-R3-VIS-01` — finished replay pool49 选卡 8 张卡无植物插画（仅底图+价格）

### 1.1 现象（fresh 双窗，非猜测）

对 finished profile 的 5-2 replay 选卡（`rt.ChooserAdventureReplay=true`、`ChooserPoolSeedIds.Count==49`；与 R93/R94/R95 的同一 replay 状态）截图：

- `…_08_replay_dave_autopicks.png` 的 49 卡网格（8 列×6 行+独立 Imitater）：`pool49` 的 seedIndex 35–38（COFFEE_BEAN→MARIGOLD）与 40/42/43/45（GATLING_PEA/GLOOM_SHROOM/CATTAIL/GOLD_MAGNET）共 **8 格只有浅色 packet 底图与价格数字，没有任何植物插画**。
- 同一张图的顶部 seed bank 第 2 格（Dave 自动选入的 **MARIGOLD**，50）也为空白底图，无万寿菊图；`…_10a_upgrade_warning_winter_melon.png` 顶栏同一格仍空白。故不只是网格绘制，选中入 bank 后同样缺图。
- 对照：同图里 KERNEL_PULT / MELON_PULT / TWIN_SUNFLOWER / WINTER_MELON / SPIKEROCK / COB_CANNON 有原版 sheet 插画（从 pre-baked `packet_plants.png` 回退）；**fresh 5-2 的 34 池（`…_01_chooser34_flowerpot.png` / 04a 背景）全部有图**，5-1 R49 探针 144/0 也不涉及这 8 张。
- 800 与 1280-Wide 的 08 截图为同一作者 R95 证据（SHA256 逐张相同）→ 双窗都成立。

### 1.2 直接证据（本轮 fresh 日志）

- `runs/w5rev3vis_noloc_800/run.log:930-1112` 与 `:1216-1398` 出现 **28 条** `WARNING: SEEDPACKET r26: no plant reanim for card=<ID>; base+price only`：14 个 id × 2 次（5-2 replay 的 chooser + 5-1 replay 的 chooser；后者 R95 §3 的 finished5-1 replay 也会建 pool49 chooser）。
- 14 个缺 reanim 的 id：`KERNEL_PULT, COFFEE_BEAN, GARLIC, UMBRELLA_LEAF, MARIGOLD, MELON_PULT, GATLING_PEA, TWIN_SUNFLOWER, GLOOM_SHROOM, CATTAIL, WINTER_MELON, GOLD_MAGNET, SPIKEROCK, COB_CANNON`。其中 6 个在 `cards.json.actorCardArt` 有 `sheetTexture=packet_plants.png`（KERNEL_PULT/MELON_PULT/TWIN_SUNFLOWER/WINTER_MELON/SPIKEROCK/COB_CANNON）→ 走 sheet 回退仍有图；**没有 actorCardArt/sheet 的 8 个才是像素上的空白**（与 3× 放大目检逐格一致）：`COFFEE_BEAN, GARLIC, UMBRELLA_LEAF, MARIGOLD, GATLING_PEA, GLOOM_SHROOM, CATTAIL, GOLD_MAGNET`。
- 复现命令（同一 HEAD、同一 runner，无需新 seed）：`pwsh -NoProfile -File work\w5rev2vis\runner-nolocale.ps1 -Tag <t> -Locale profile -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900 -NoBuild`（或 1280x720 -Wide）；看 `08_replay_dave_autopicks.png`（也可 3× 裁 (`work\w5rev3vis\crops\08_row0_zoom3x.png`、`08_row1_zoom3x.png`、`08_bank_zoom.png`、`10a_bank_zoom.png`））。scratch 的 `08` 同样存在。

### 1.3 根因（静态，HEAD 2e717f2）

- `src/Data/GameData/actors.json` 的 P_35..P_48 全是 `status: dataOnly, reanim: null`（`P_35 KERNEL_PULT` … `P_48 COB_CANNON`；P_34 FLOWER_POT 为 implemented 有 reanim）。`RuntimeSeedPacket.TryResolveParts`（`src/Level/RuntimeSeedPacket.cs:819-823`）因此 `WarnOnce("no-reanim:…")` 并 return false。
- `RuntimeSeedPacket.DrawCore`（`src/Level/RuntimeSeedPacket.cs:459-503`）：`TryGetCardArt` 失败后，只有当 `identity.HasSheetArt`（`HasSheetArt => ArtKind == Actor && !string.IsNullOrWhiteSpace(SheetTexture)`，`src/Data/CardIdentity.cs:207`）才画 `packet_plants.png` 的 pre-baked cel；这 8 张没有 `actorCardArt` 条目 → `allowOriginalSheet=false` → 不画插图，只剩 packet 底图 + 价格（`DrawCore` 步骤 3 后）。
- 波及面：finished-adventure replay（`ChooserAdventureReplay`，`LevelRuntime`）的 chooser 用 profile 全解锁 pool49（R93 起），因此 5-1/5-2 replay 都包含这 8 张 dataOnly 卡；**首次通关路径**（5-2 fresh pool34 / 5-1 fresh pool33）不含它们，未受影响。
- 不是 R95 改动：`git diff 4a4f2aa..2e717f2` 没有 `RuntimeSeedPacket.cs`/`actors.json`/`cards.json`；R94/R95 的 pool49 是既有实现。它是「前两轮 VISUAL 漏列、本轮新发现」。

## 2. R95 第 2 轮修复的 fresh 双窗复验（全部 PASS）

### 2.1 locale 口径（REVIEW2 OBS-01 仍在，非产品）

- 任务 runner `work\r142-chooser-rerun.ps1` 仍无条件传 `--locale=$Locale --lang=$Locale`（:48-49）。fresh 800 用 `-Locale en` 实跑 **64 pass / 3 fail**：`run.log:575` CN profile `chinese=False`、`:651` CN PUFF 文案、`:660` CN roof modal——与第二轮完全相同的 3 条 CN 段检查，属探针/命令口径，不是产品缺陷。
- 用仓外精确副本 `work\w5rev3vis\runner-nolocale.ps1`（与 `work\w5rev2vis\runner-nolocale.ps1` 相同：只去掉向 Godot 传 `--locale/--lang` 两行、硬编码 `$root`、META 显示 locale=profile）跑同 HEAD、同二进制：**800 67/0、1280 Wide 67/0**。CN 段 `chinese=True`、CN 文案/「警告/是/重选」通过。作者 R95 55→67 的新增检查全部 PASS（`run.log` 中 `R95` 段）。
- 未跑默认 runner 1280（第二轮已双窗复现同一 OBS；本轮只复验 800 默认 runner + 双窗 profile 模式）。

### 2.2 R95 新截图：像素级 modal 几何 / 文本换行 / 居中（新角度）

对 fresh 的 `04a_start_sun_warning_modal`、`04b_roof_after_sun_yes`、`10a_upgrade_warning_winter_melon`、`10b_upgrade_warning_twin_sunflower_after_yes`、`13_replay51_roof_warning_actual_pool49`、`12_cn_roof_warning_modal` 做 PIL 像素测量（`work\w5rev3vis\_measure_tmp.py`、`_measure_1280.py`）：

- **1280-Wide** 六张图的黄色边框 bbox 全为 `x=363..915, y=245..461`（553×217 px 含 1px 取整；= 460×180 参考坐标 ×1.2），中心 `(639,353)` ≈ 窗宽中心 640（±1px）。800 的 CN12 bbox `x=169..629, y=204..384`，中心 (399,294)（参考框 (170,205,460,180) 的 1px 取整）。
- **04a 两行 SUN 句**：800 title `y226..234`、正文行1 `y258..266 x193..605`、行2 `y270..276 x372..427`；行中心 399.0 / 399.5（框中心 400），两行均居中、互不重叠；1280 对应 `y271..281`、`y310..319 x391..886`、`y324..331 x606..673`，中心 638.5/639.5。**所有正文都在框内，文字底 276 远在按钮顶 338 之上**；`R95 modal … lines=2 maxLineWidth=415`（≤420）在 800 与 1280 日志同值（`run.log` R95 行）。
- **10a/10b 升级警示**：均 1 行，宽 407 / 416；文字中心 639；YES/Re-pick 按钮与 04a 同 rect；文案正确（Winter Melon/Melon-pult → Twin Sunflower/Sunflower，无 `{}` 占位符）。
- **12 CN roof**：1 行 `你确定这关不使用花盆吗？`，1280 x546..725 中心 635.5（字宽取整）、在框内；标题/按钮中文真表。
- 所有六张 `04a/04b/10a/10b/13/12` 的 800/1280 fresh PNG 与作者 R95 证据 byte-identical（SHA256 见 §4）。

### 2.3 新角度 A：3 条警告队列（官方探针只到 2 条）— scratch 真指针双窗

仓外镜像 `work\w5rev3vis\scratchproj`（由 R94 review2 scratch 镜像 copy，`src/tests/tools/docs` 用 robocopy /MIR 同步到 HEAD；`src\Dev\W5Review3VisualProbe.cs/.tscn` 仅在此副本新增，**主仓未动**）；runner `work\w5rev3vis\run-scratch-r3v.ps1`（不传 `--locale`，所以 CN 场景按 profile 语言）。构建 0 errors；双窗 `runs\w5rev3vis_scratch_{800,1280}` **99/0**。

- finished 5-2 replay（seed 20261225，auto `[CHOMPER,MARIGOLD,REPEATER]`）+ 真指针选 `TWIN_SUNFLOWER, WINTER_MELON, CHERRY_BOMB` → 6 张、无 FLOWER_POT / 无 SUNFLOWER / 无 MELON_PULT。
- Start → `_chooserWarningQueue.Count=3`，keys `[SEED_CHOOSER_ROOF_WARNING, SEED_CHOOSER_UPGRADE_WARNING, SEED_CHOOSER_UPGRADE_WARNING]`，UpgradeTo `[WINTER_MELON, TWIN_SUNFLOWER]`（源序）；仍 Chooser / Interactive / confirmed=0（截图 `30_en_queue3_roof_first`）。
- 真点 YES#1 → 2/3 文案 `Are you sure you want to use the Winter Melon without the Melon-pult?`（`31_en_queue3_winter_melon_after_yes1`），仍 Chooser/Interactive、同 6 卡、queue=3、index=1、confirmed=0。
- 真点 YES#2 → 3/3 `…Twin Sunflower without the Sunflower?`（`32_en_queue3_twin_sunflower_after_yes2`），仍未确认。
- 真点 YES#3 → 清 queue/index/modal，才 `LawnLay`、`ChooserSelected`=6 张（`33_en_queue3_all_yes_confirmed`）。800 与 1280 `R3V` 行除窗口尺寸外逐行同。

### 2.4 新角度 B：EN/CN 全部警告句子的实际换行/宽度矩阵（R95 只量过 SUN 句）— scratch draw-only

在 scratch 中用真实 `_loc.Text`（CN 场景 `IsChinese=True`，profile zh-Hans，无 CLI locale）、真实 `CardDisplayName` 替换与真实 `DrawChooserWarningDialog` 绘制路径，逐条设 `_chooserWarningKey/_chooserWarningMessageText` 后 await 重绘，读 `_chooserLastWarningLineCount/_chooserLastWarningMaxLineWidth`：10 个 warning key + 8 对 Upgrade 模板，EN+CN 共 36 条。

- **EN**：最长 2 行；最大宽 `SEED_CHOOSER_ART_2_WARNING` **417**（≤420）；SUN 415、PUFF 411、WINTER 407、TWIN 416、FLYER 400、NIGHT_SUN 396；GOLD_MAGNET/GLOOM_SHROOM upgrade 也 2 行（333/345）。全部 2 行项 `lastBaseline=277`（ascent 10），`yesTop=338` → 不压按钮。截图 `40_longest_EN_SEED_CHOOSER_ART_2_WARNING` 目检两行在框内。
- **CN**：全部 1 行；最大 `SEED_CHOOSER_NIGHT_SUN_WARNING` **416**；Puff 377、Cobra/COB upgrade 319、GATLING/WINTER/TWIN upgrade 306、SUN 260 等。截图 `41_longest_CN_SEED_CHOOSER_NIGHT_SUN_WARNING` 目检一行在框内。CN upgrade 模板无占位符残留。
- 36 条全部 `lines>0 && maxW<=420.01` 与 `lastBaseline < yesTop-4`；两窗 143 行 `R3V` 逐行仅 window size 行不同。
- 说明：这是 draw-only 的**文本布局**验证（不能证明 Puff/NightSun/Lily/Art/Flyer 等全部对应的**可达触发**——其中多条在 5-2 首通/重玩路径不可达，属既有范围）；未把 draw-only 说成实窗触发。

### 2.5 5-1 边界（R49 官方探针）

- `runs/w5rev3vis_m1_800/run.log` 与 `…_m1_1280/run.log` 各 **144 / 0**、`R49 VALUES … pass=91 fail=0 potCount=25 … awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`（`:535`）。两窗结果未发现 R95 的 actual-pool/警告队列改动对 5-1 fresh 边界有回归。
- R95 声称的 finished5-1 replay 实际 pool49 ROOF 警告（`13_replay51_roof_warning_actual_pool49`）官方探针双窗 PASS（`run.log` R95 mechanism 行）；本轮未另做 5-1 replay 选卡独立复走（官方探针已覆盖）。

## 3. 方法（相对前两轮的新角度）

1. **R95 两行句/升级句的像素级测量**：不只看探针字段，直接对 6 张新 modal 做 PIL 黄边 bbox、文字 ink bbox/中心/行距、按钮顶 y；确认 1280 缩放 1.2 后居中与 800 同逻辑。
2. **3 条警告链真指针**（Roof→Upgrade(Winter)→Upgrade(Twin)）：官方 R95 只测 2 条（SUN→ROOF、UPGRADE→UPGRADE）；补足 queue 满耗尽才 Confirm 的第 3 级。
3. **全部 warning 变体 EN/CN 布局矩阵**：R95 只量 SUN；本轮量 10 key + 8 upgrade pairs × 2 语言。
4. **对 R95 截图做 3× 放大 + 日志 WARNING 交集**：发现 `SEEDPACKET r26 no plant reanim` 与画面空白的对应（§1 新 FAIL）——前两轮只看了 08 的整体布局没有放大。
5. 其余照旧：locale 两种传参对照、800↔1280 逐行、36 张 fresh PNG SHA256 对作者证据、R49 双窗回归。

## 4. 关键证据索引（相对 `D:\all\项目\DSH工作区\`）

| 文件 | 说明 / SHA256 |
| --- | --- |
| `runs/w5rev3vis_noloc_800/run.log` | 236382 B；67/0（:827）；SHA256 `227AE355…0114216` |
| `runs/w5rev3vis_noloc_1280/run.log` | 235920 B；67/0（:827）；SHA256 `B4F8C410…21B736` |
| `runs/w5rev3vis_800/run.log` | 235726 B；64/3（:823；3 FAIL :575,651,660）；SHA256 `B6030B2A…2142C26BC`；`build.log` 0 errors / 240 warnings / 14.25 s |
| `runs/w5rev3vis_m1_{800,1280}/run.log` | 428299 / 428639 B；各 144/0（:2413）、VALUES 91/0（:535）；SHA256 `F6E8E0B1…` / `44763BC5…` |
| `runs/w5rev3vis_scratch_800/run.log` | 167554 B；**99/0**；SHA256 `6E6E90B8…188E0C3` |
| `runs/w5rev3vis_scratch_1280/run.log` | 167337 B；**99/0**；SHA256 `260BAB52…B8DC95A4` |
| `runs/w5rev3vis_noloc_800/w5rev3vis_noloc_800_04a_start_sun_warning_modal.png` | 391628 B；SHA256 `AAE72250…4AA1847AC` |
| `…_04b_roof_after_sun_yes.png` | 388533 B；`6D86B072…E7A59D136` |
| `…_10a_upgrade_warning_winter_melon.png` | 409143 B；`96C7781A…29336291CEF` |
| `…_10b_upgrade_warning_twin_sunflower_after_yes.png` | 406504 B；`8F668EE9…DA01270C` |
| `…_13_replay51_roof_warning_actual_pool49.png` | 399366 B；`6C50BA34…66B2ED` |
| `…_12_cn_roof_warning_modal.png` | 385566 B；`C4669D92…EFFD4FB9` |
| `…_08_replay_dave_autopicks.png`（**新 FAIL 证据**） | 502461 B；`73530233…E1391BA64`；3× 裁 `work/w5rev3vis/crops/08_row0_zoom3x.png`、`08_row1_zoom3x.png`、`08_bank_zoom.png`、`10a_bank_zoom.png` |
| scratch 截图（800；1280 同名换 tag） | `30_en_queue3_roof_first`、`31_en_queue3_winter_melon_after_yes1`、`32_en_queue3_twin_sunflower_after_yes2`、`33_en_queue3_all_yes_confirmed`、`40_longest_EN_SEED_CHOOSER_ART_2_WARNING`、`41_longest_CN_SEED_CHOOSER_NIGHT_SUN_WARNING` |
| scratch 源码（**仓外**，仅副本） | `work/w5rev3vis/scratchproj/src/Dev/W5Review3VisualProbe.cs`、`.tscn`；runner `work/w5rev3vis/run-scratch-r3v.ps1` |
| 对照 runner | `work/w5rev3vis/runner-nolocale.ps1`（= review2 同款精确副本；对 reviewer 原 runner 只去掉 `--locale/--lang` 两行） |
| 像素测量脚本 | `work/w5rev3vis/_measure_tmp.py`、`_measure_1280.py`、`_croprows.py`；crops 在 `work/w5rev3vis/crops/` |

**复现命令：**
```powershell
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev3vis_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5rev3vis\runner-nolocale.ps1 -Tag w5rev3vis_noloc_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5rev3vis\runner-nolocale.ps1 -Tag w5rev3vis_noloc_1280 -Locale profile -Resolution 1280x720 -Wide -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev3vis_m1_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev3vis_m1_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5rev3vis\run-scratch-r3v.ps1 -Tag w5rev3vis_scratch_800 -Res 800x600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5rev3vis\run-scratch-r3v.ps1 -Tag w5rev3vis_scratch_1280 -Res 1280x720 -Wide
```
（scratch runner 在 `work\w5rev3vis\scratchproj` 里 dotnet build 后运行；主仓 `src/Dev` 未新增探针。）

## 5. 诚实残余 / 未验（不计 PASS）

- 未重跑 Core tests / validate-data / selftest / save golden / CoordinateGate / LevelIdGate / capability（其他席各自日志；本报告不冒称全门禁签字）。本席只 fresh 跑了 solution build（0 error/240 warnings）、官方 R93W5M2Probe（默认 800 + 无 locale 双窗）与 R49 双窗。
- 未跑 1920×1080、HD、全屏、真实 OS 鼠标（探针是 Viewport 真实 PushInput/私有 pointer handler；官方 probe 是 handler 级真实指针）、音频听感（全 `--mute`）、自然打穿 30 波结算/奖励。
- §2.4 的 36 条 warning 布局是 draw-only（真实表/真实绘制路径）；未逐一构造它们的真实触发场景（NightSun/Puff/Lily/Art/Flyer 等本就不在 5-2 fresh/replay 可达路径内）。
- 未逐份全文阅读 `W5_M1_R49..R93`（只逐份读标题并抽查与 R95 相关条目；第二轮报告声称全文读过）。未重扫 pre-4-1/W4 旧全量真窗。
- §1 新 FAIL 的「是否阻断」取决于 lead 对 `WORLD5_SCOPE.md:174`（P_41..P_49 不在 W5 必需范围）与 R93–R95「finished replay pool49 已宣称」的口径取舍；本席的事实证据是确定的：fresh 双窗 08/10a 像素、28 条 warning、静态缺 reanim/sheet。未修代码、未 commit、未扩跑。

## 6. 最终判定

**W5-M2 第三轮视觉/坐标/宽屏席（HEAD 2e717f2）：FAIL — 新发现 `W5M2-R3-VIS-01`（finished-adventure replay pool49 选卡中 8/49 张 dataOnly 卡无植物插画，仅底图+价格；R93 起存在、R95 未触碰）；R95 第二轮全部修复在 fresh 双窗复验 PASS（官方探针 67/0 双窗、R49 144/0 双窗、scratch 99/0 双窗、36/36 截图与作者证据逐字节同、像素几何/排版通过）。OBS-01（默认 runner 的 CN 3 FAIL）仍为非产品证据口径问题。**
