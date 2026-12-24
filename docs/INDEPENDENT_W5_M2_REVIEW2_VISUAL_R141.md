# W5-M2 第二轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m2-review2-visual`（W5-M2 第二轮视觉 / 坐标 / 宽屏只读席；未参与 R49–R94 制作）。
> Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review2`。项目：`D:\all\项目\PVZGodotZP`。
> 审定 HEAD=`61767fb`（W5-M2 首轮三审 FAIL 的 R94 修复提交；前一提交 `94e9c5b` 为首轮 FAIL 报告）。开工 `git status --short` 为空；本席未改 production/test、未 commit；仓内只新增本文件（收尾时并见另一席新增 `docs/INDEPENDENT_W5_M2_REVIEW2_DATA_R141.md`，非本席改动）。
> 仓外证据：`runs\w5rev2vis_*`、`work\w5rev2vis\`（下文 `runs/`、`work/` 均相对 `D:\all\项目\DSH工作区\`）。runner=`work\r142-chooser-rerun.ps1`；另用不改主仓的副本 `work\w5rev2vis\runner-nolocale.ps1`（只删掉向 Godot 传 `--locale/--lang` 两行，其余完全同）做 profile 语言模式对照。
> 已读：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` §2.0–§2.4（含 5-2 行与 M2 表）；`docs/W5_M2_R93.md`、`docs/W5_M2_R94.md` 全文；`docs/INDEPENDENT_W5_M2_REVIEW1_{VISUAL,MECH,DATA}_R141.md`；`docs/W5_M1_R49..R93.md` 逐份标题/结论；原版 `work/pvz_research/_src/PvZ-Portable/src/Lawn/Widget/SeedChooserScreen.cpp:276-307,336-431,610-696,854-909` 与 `ToolTipWidget.cpp` / `MTRand.cpp` 相关段。

## 0. 结论（先给 lead）

**PASS（产品级）— 本轮在 5-2/5-1/近期改动的视觉、坐标、宽屏角度未发现新的产品 FAIL；R94 对首轮 VIS-01 及其它修复经 fresh 双窗复验成立。**

**但有 1 项必须让 lead 知晓的「非产品级证据口径」问题（`OBS-01`，不判产品 FAIL）：用任务指定的 `work\r142-chooser-rerun.ps1 -Locale en` 跑 HEAD 的官方 `R93W5M2Probe` 是 52 pass / 3 FAIL，不是 R94 报告写的 55/0。** 3 条 FAIL 全在探针最后新增的 CN 段：runner 强制传 `--locale=en`，而 `LevelLocalization` 的命令行覆盖优先于 profile 的 `Language=zh-Hans`，该段场景实际仍是英文。用**不传 locale 覆盖**的同 runner 副本重跑同二进制、同 tag：800 与 1280-Wide 均 **55/0**，CN 真实显示「警告 / 你确定这关不使用花盆吗？ / 是 / 重选」。即：这是探针/复验命令口径冲突，不是玩家可见的缺陷；R94 作者 `work\w5-research\m2-r94-probe\r94final_{800,1280}.log` 的 55/0 也是 profile 语言模式下的真实日志。

| 本轮 fresh 检查（HEAD 61767fb） | 结果 | 证据 |
| --- | --- | --- |
| 官方 `R93W5M2Probe` 800×600，profile 语言（EN→CN 同一次运行）；包含先前一次 build | exit0；**55 pass / 0 fail** | `runs/w5rev2vis_noloc_800/run.log:14,15,93,170,172-185,259,337,415-423,430,495,564-651,654`；build.log 0 errors/239 warnings/14.66 s |
| 官方 `R93W5M2Probe` 1280×720 Wide，`-NoBuild`，同一二进制 | exit0；**55 / 0**；visible=1066x600 window=(1280,720) | `runs/w5rev2vis_noloc_1280/run.log:14,15,93,...654` |
| 任务默认 runner `-Locale en`（800 含 build / 1280 Wide -NoBuild） | 各 exit0；各 **52 pass / 3 fail**；3 FAIL 均为 CN 段且 `chinese=False`；**非产品 FAIL（OBS-01）** | `runs/w5rev2vis_800/run.log:561,637,645,651`；`runs/w5rev2vis_1280/run.log:561,637,645,651` |
| 800↔1280 PASS 明细比对（55/0 两窗） | 各 56 行 `R93M2`；逐项仅 2 处不同：窗口可见尺寸行，以及 SUMMARY 的 `wide=0/1` 与路径；所有数值/坐标/文案/选择完全相同 | 两个 `w5rev2vis_noloc_*/run.log` 的 `R93M2` 行 |
| 截图确定性 | `w5rev2vis_noloc_{800,1280}` 各 15 张 PNG 与 R94 作者 `work/w5-research/m2-r94-probe/r94final_{800,1280}_*` **逐张 byte-identical（30/30）** | 本席 SHA256 比对；关键值见 §4 |
| 官方 `R49W5M1Probe` 5-1 边界，800×600 | exit0；**144 pass / 0 fail**；VALUES 91/0；25 pots/FLOWER_POT 奖励等不变 | `runs/w5rev2vis_m1_800/run.log:14,15,535,2413,3082` |
| 官方 `R49W5M1Probe` 5-1 边界，1280×720 Wide | exit0；**144 / 0**；VALUES 91/0；root offset=133 | `runs/w5rev2vis_m1_1280/run.log:14,15,535,2413,3079` |
| **新的产品级 FAIL** | **0** | — |
| 非产品级证据口径 OBS-01 | 1（见 §2） | — |

## 1. R94 修复的 fresh 双窗视觉复验

### 1.1 首轮 VIS-01：EN / CN 警告文本真表加载（已修复）

- EN，800 与 1280 同值（`w5rev2vis_noloc_{800,1280}/run.log:172,174,175,185,430`）：
  - hover `PUFF_SHROOM`：`warning=NOCTURNAL_WARNING text='Nocturnal - sleeps during day' rect=(184, 50)`（不再画原始 key；高度为 R94 修正后的 50）。
  - hover `SPIKEWEED`：`text='Not recommended for level'`；hover `FLOWER_POT`：空 warning、推荐卡，`rect=(111, 39)` 未回归。
  - Start 无 FLOWER_POT：`text='Are you sure want to play this level without flower pots?' title='Warning' yes='YES' repick='Re-pick'`，phase 仍 Chooser/Interactive。
  - replay `WINTER_MELON` 无 `MELON_PULT`：`text='Are you sure you want to use the Winter Melon without the Melon-pult?'`，无原始 key / 无 `{UPGRADE_...}` 占位符。
- CN（profile 语言模式，`w5rev2vis_noloc_{800,1280}/run.log:564,640,648,651`）：`chinese=True`；hover PUFF `text='夜行性的——在白天会睡觉'`，`rect=(166, 40)`；roof modal `text='你确定这关不使用花盆吗？' title='警告' yes='是' repick='重选'`，Re-pick 后回 Interactive、保留 6 选未确认。1280 真图 `w5rev2vis_noloc_1280_12_cn_roof_warning_modal.png`（SHA256 `CE6A2BC3…F76742`）目检确为中文字体与上述文案。
- 静态补证：`LevelLocalization.EnglishRewardKeys` 现有 45 个 key 在 `assets_local/generated/startup_slice/text/LawnStrings_almanac_en.json` 全部存在；advisor/chooser 用到的 18 个 warning/dialog key 在 EN 表与 `locale/cn_shared/strings/LawnStrings.json` 均存在且非空；`SEED_CHOOSER_UPGRADE_WARNING` 的 `{UPGRADE_TO}/{UPGRADE_FROM}` 在 CN 表同样存在。
- 目检：800/1280 的 02、04、10 及 CN 12 无 raw key、非原版 fallback、无占位符；02 的 title/warning/两行 body 全在 cream 框内，无裁切。未把这些结论扩成「所有 warning 变体都逐一实窗验证」（见 §5）。

### 1.2 MECH-01/02 的可见形式（tooltip 高度 / FlashWarning）

- warning tooltip 高度：EN PUFF 184×50、FLOWER_POT 111×39（两窗同 `:172,175`）；对比首轮 51，R94 的 `titleAscent+2` 修复在实窗成立；800/1280 截图 `02` 目检 4 行文字均在框内。
- FlashWarning（`:415-423`）：hover Dave-picked 卡 `Crazy Dave chose this` 为纯红；真 click 后保持 InBank/bank3，`counter=70`、red；1×AdvanceChooser 后 69 black，69→60 black、50 red、40 black、0 red。800/1280 的 `09 …flash70_red`（红）、`09b …flash40_black`（黑）、`09c …flash0_red`（红）目检一致；`09b` 800 SHA256 `513BE057…CDB43FEA`，1280 `EBF6427F…377D0C`。
- 新 modal 几何：代码 rect `(170,205,460,180)`、YES `(225,338,150,34)`、NO/Re-pick `(425,338,150,34)`；对 1280 的 `04` PNG 做像素测量，黄边 bbox x=363..915、y=245..461（552×217 px），与 460×180×1.2 的 552×216 相符；水平中心 639 vs 窗中心 640（1px 内）。全屏 dim 覆盖 1280 全宽，无漏边；标题/正文/两按钮均在框内。800 的 04 目检也完整。

### 1.3 完整 intro / replay30 / UI 视觉（R94 新内容）

- 5-2 fresh 真窗 boot（`:93`）：`phase=Intro introEnd=6000 daveShift=0 streetSlots=10 previewHandles=10 house='W5M2Fresh's House' pool=34 req=6 battleTick=0 pots=0`；自然推进到 `phase=Chooser ui=Interactive seeds=34 potState=InChooser`（`:170`）。`00` 图见屋顶背景+屋名；`01` 图见 34 卡（FLOWER_POT 末行）以及右侧的屋顶预览僵尸群。800/1280 同值。
- finished replay boot 也走完整 intro（`:337`：`street=10 house='W5M2Replay's House'`）；自动选卡 `bank=[CHOMPER,MARIGOLD,REPEATER]`、pool49、bank3（`:415-416`）。`08` 图：49 卡为 8 列×6 行=48 格 + 独立 Imitater 按钮（(464,515)），无越界；3 张 Dave 卡置顶且锁。
- upgrade modal 之后 YES 可离 Chooser（`:430` 后 PASS），全套 replay 到 Battle：30 波/30 budgets/30 plan、flags [9,19,29]、`base10=5/base29=12`、首通仍 20 波（`:495`）。`11_replay_battle_30waves` 目检：6 张卡+铲，20 个预置盆在屋顶 4 列斜坡上，无溢出/错位。
- fresh 首通：六卡落定 → Battle `grazetheroof`、20 个真 P_34（`pots=20 base=20 maxX=280 cellsOk=True first=120,490`，`:259`）。`06`（20 盆）与 `07`（买 (4,2) 盆后 P_34 在 x=360/y=260 + 叠种 Cabbage；21 个盆）目检：盆随屋顶斜线 Y 对齐，新盆/叠种无重影、无白边、盆存活。
- 5-1 R49 双窗 144/0、VALUES91/0（`:535,2413`），25 盆、FLOWER_POT 奖励、savedLevel=42、hasFlowerPot=True 等值不变；未发现 R94 改动波及 5-1。

## 2. OBS-01（非产品级）：默认 runner 无法复现官方探针 55/0；CN 段失败源于 locale 覆盖

**事实：** 用任务 runner `work\r142-chooser-rerun.ps1 -Locale en` 的两次 fresh 运行，都是 exit0 但 **52 pass / 3 fail**（`w5rev2vis_800/run.log:561,637,645,651`；`w5rev2vis_1280/run.log:561,637,645,651`）。三条依次是探针 CN 段的 `IsChinese=true`、CN PUFF 文案含「白天」、CN roof modal 的标题/按钮/重选。

**根因（静态，非产品）：**
- `work/r142-chooser-rerun.ps1:48-49` 无条件把 `--locale=$Locale`、`--lang=$Locale` 传给 Godot。
- `src/UI/Startup/StartupLanguage.cs:13-31` 的 `GetCommandLineOverride()` 只认命令行 `--locale`（`--lang` 不在其内），`Normalize` 对空值返回 en；`src/Level/LevelLocalization.cs:129-141` 的命令行 override 优先于 profile 的 `Language`。
- `src/Dev/R93W5M2Probe.cs:295-305` 的 CN 段只把 profile 写成 `language: zh-Hans` 后 new 一个 LevelScene 并断言 `locCn.IsChinese`；在命令行 `--locale=en` 下它必然仍是英文。**真实用户不传该测试参数**（profile/OS 语言路径正常），所以不是 5-2 可见 bug，也不是 VIS-01 回归。
- 证据互证：R94 作者 `work/w5-research/m2-r94-probe/r94final_800.log` 与 `r94final_1280.log` 的 `CN profile boots Intro ... chinese=True` 等检查全部 PASS，日志开头显示 EN 场景 `LEVEL locale English ...` 与随后 CN 场景 `LEVEL locale ... chinese=True`；其 55/0 是真实 profile 语言模式，而非我这条 runner 命令。

**影响 / 建议（供 lead）：** 不影响玩家与产品判定；但若门禁要求「用 runner 同命令复现官方探针 55/0」，则该口径目前不成立。请作者改探针/runner（例如：EN、CN 各自以匹配的 `-Locale` 分两次跑并分别断言；或给 runner 一个不传 locale 的开关并记录无覆盖命令），不要把本次 52/3 当产品失败，也不要把 55/0 写成默认 runner 的结果。本席用的对照脚本只在仓外 `work\w5rev2vis\runner-nolocale.ps1`，未改主仓任何 test/probe。

## 3. 方法（相对首轮与作者自审的新角度）

1. **同 HEAD、同二进制、同 tag 的两种 locale 传参对照**：默认 runner vs 去掉 `--locale/--lang` 的精确副本；由此把 3 条探针 FAIL 从产品行为中剥离，确认 CN 路径真实可用、EN 路径不回归。
2. **PNG 像素级几何测量**：不是只看日志矩形，直接对 1280 的 `04` 图测黄色边框 bbox/中心与 1.2 缩放关系；对 02/04/09 的局部做 2× crop 目检文字是否出框。
3. **30 张 PNG SHA256 与作者 R94 证据逐张对照** + 800↔1280 的 56 行探针明细逐行对照（只允许窗口尺寸/wide/路径差异）。
4. **EN/CN 字符串表全量存在性检查**：45 个 EnglishRewardKeys 与 advisor/chooser 的 18 个 key 均查实际表；补查 R94 未在探针截图覆盖的 CN upgrade 模板占位符确实存在（仅静态，不冒充实窗）。
5. 同席 fresh 重跑 5-1 R49 双窗 144/0，验证 5-1 边界没有视觉/数值回归。

## 4. 关键证据索引（相对 `D:\all\项目\DSH工作区\`）

| 文件 | 说明 / SHA256 |
| --- | --- |
| `runs/w5rev2vis_noloc_800/run.log` | 1004 行；55/0 `:654`；SHA256 `2960BB1C…A494A6`；`run.log` 全文 SHA 见下 |
| `runs/w5rev2vis_noloc_1280/run.log` | 996 行；55/0 `:654`；SHA256 `48C92BFD…32D94` |
| `runs/w5rev2vis_800/run.log`、`runs/w5rev2vis_1280/run.log` | 默认 runner 各 52/3；SHA256 `89BA9DA9…ACB7D` / `39FA0C59…B9FB7` |
| `runs/w5rev2vis_m1_{800,1280}/run.log` | R49 各 144/0、VALUES91/0 |
| `runs/w5rev2vis_800/build.log` | `0 个错误 / 239 个警告 / 14.66 s`；SHA256 `26FAEA60…2F912` |
| `runs/w5rev2vis_noloc_800/w5rev2vis_noloc_800_02_tooltip_puff_nocturnal_warning.png` | 452197 B；SHA256 `6C5B2B7E…AF670F1C` |
| `…noloc_800_04_start_roof_warning_modal.png` | 389002 B；`43AF148B…7E8DF` |
| `…noloc_800_09b_replay_dave_flash40_black.png` | `513BE057…B43FEA`；对比 09 红/09c 红 |
| `…noloc_800_10_upgrade_warning_modal.png` | `0385F803…825CCC` |
| `…noloc_800_11_replay_battle_30waves.png` | `A6137387…729610` |
| `…noloc_1280_00_intro_roof_street_preview.png` | 991744 B；`0AB22374…B9469` |
| `…noloc_1280_02_tooltip_puff_nocturnal_warning.png` | 1006928 B；`195FCD2C…23E008` |
| `…noloc_1280_04_start_roof_warning_modal.png` | 829265 B；`9CE1F181…331C1C`；像素实测见 §1.2 |
| `…noloc_1280_09b_replay_dave_flash40_black.png` | `EBF6427F…377D0C` |
| `…noloc_1280_10_upgrade_warning_modal.png` | 931459 B；`26525E0D…3C4CDB` |
| `…noloc_1280_11_replay_battle_30waves.png` | 1150820 B；`967A5076…1E9B` |
| `…noloc_1280_12_cn_roof_warning_modal.png` | 825317 B；`CE6A2BC3…F76742`；目检中文真表生效 |
| `work/w5rev2vis/crops/measure.py`、`measure2.py`、`measure3.py` | 仓外一次性像素测量脚本（未进主仓） |
| `work/w5rev2vis/runner-nolocale.ps1` | 仓外 runner 精确副本，仅删除向 Godot 传的 `--locale/--lang` 两行 |

**复现命令（按原 runner；55/0 需用无 locale 覆盖副本）：**
```powershell
# 800 含 solution build；默认 runner 下为 52/3（CN 段被 --locale=en 覆盖），不是产品 FAIL
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev2vis_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
# 1280 Wide -NoBuild（同一次构建）；默认 runner 同为 52/3
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev2vis_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900 -NoBuild
# profile 语言模式（实际 55/0）：副本不向 Godot 传 --locale/--lang，-Locale 仅作文档标签不参与运行
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5rev2vis\runner-nolocale.ps1 -Tag w5rev2vis_noloc_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5rev2vis\runner-nolocale.ps1 -Tag w5rev2vis_noloc_1280 -Locale profile -Resolution 1280x720 -Wide -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900 -NoBuild
# 5-1 边界 R49 双窗 fresh
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev2vis_m1_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev2vis_m1_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
```

## 5. 诚实残余 / 未验（不计 PASS）

- 本席只 fresh 跑了 build（0 error）+ 官方 `R93W5M2Probe`（默认/无 locale 覆盖两模式）双窗 + `R49W5M1Probe` 双窗；**未**重跑 Core tests、validate-data、selftest、save golden、capability、CoordinateGate/LevelIdGate（其他席有各自日志；本报告不冒充全门禁签字）。
- 目检覆盖：1280 的 noloc/EN `00,01,02,04,06,07,08,09,09b,10,11`（部分来自默认 EN run，但对应 PNG 与 noloc 15/15 byte-identical）与 CN `12`；800 的 `00,02,04,11`。其余图未逐张人工目检，仅由 30 张哈希与作者证据全同、日志逐项对照佐证。
- 未做独立 scratch probe（lead 收尾要求后未扩跑）；官方探针对 chooser 的指针输入是反射调私有 handler，不是 OS 级真实鼠标。未跑 HD、1920×1080、全屏、音频（`--mute`）。
- 未逐一实窗触发 Sun/NightSun/PuffShroom/Lily/Pool/Flyer 等其它 warning 变体；它们的 modal 长文案换行只做了表/源码静态存在性检查，未逐张目检或截图。CN upgrade modal 同样只静态确认模板/占位符 key 存在，未实窗画面。
- 未自然打完 20/30 波验证奖励结算；未自行构造其它 seed（使用作者 seed 20261225）；未重扫 1-1..4-10 旧全量真窗。
- 仓库只新增本文件；未 commit。

**最终判定（W5-M2 第二轮视觉 / 坐标 / 宽屏席，HEAD `61767fb`）：PASS（产品级，未发现新的视觉/坐标/宽屏 FAIL）。** 官方探针 55/0 仅在 profile 语言模式（不传 `--locale` 覆盖）下成立；默认 runner 的 52/3 是 `OBS-01` 探针/命令口径问题，不是产品缺陷，但其可复现性需 lead/作者在口径上处理。
