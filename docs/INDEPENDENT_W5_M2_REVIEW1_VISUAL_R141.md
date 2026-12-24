# W5-M2 第一轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m2-review1-visual`（W5-M2 第一轮视觉只读席；未参与 R49–R93 制作，也未参与前 32 轮 W5-M1 三审）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review1`。
> 项目：`D:/all/项目/PVZGodotZP`。审定基线 HEAD=`14257f2d127dad515e45469de8a346188950534b`（`14257f2`，W5-M2 首实现）。开工 `git status --short` 为空；本席未改 production/test、未 commit；仓内只新增本文件。
> 仓外探针/日志：`D:/all/项目/DSH工作区/runs/w5rev1vis_m2_800` 与 `runs/w5rev1vis_m2_1280`（下文 `runs/` 相对 `D:/all/项目/DSH工作区/`）；runner 为 `work/r142-chooser-rerun.ps1`。
> 已读：`FIDELITY_GATES.md` 全文；`WORLD5_SCOPE.md` §2.1（5-2 行）/§2.2/§2.3/§2.4 与 M2 表；`W5_M2_R93.md` 全文；`W5_M1_R49..R93.md` 各轮标题与结论（R88–R93 详读）；前 32 轮 W5-M1 三审的标题/最终判定（末三轮已连续 PASS）。原版对照：`work/pvz_research/_src/PvZ-Portable/src/Lawn/Widget/SeedChooserScreen.cpp:556-565,656-662,891-904`。
> 范围：只验 5-2/W5-M2 与 5-1/近期改动；未重扫 1-1..4-10 旧全量、未跑 5-3..5-10。

## 0. 结论（先给 lead）

**FAIL — 第一轮视觉 / 坐标 / 宽屏发现 1 个新的可复现可见 FAIL：`W5M2-VIS-01`（英文 locale 下屋顶推荐/警告文本未加载，tooltip 直接画出原始 key `NOCTURNAL_WARNING`；SPIKEWEED 同理；roof 警告 modal 用非原版的英文 fallback 文案/按钮）。**

除该项外：官方 `R93W5M2Probe` 在 800×600 与 1280×720-Wide **fresh 双窗各 39 pass / 0 fail**，800↔1280 的 PASS 明细逐项相同（仅截图路径不同）；UI/花盆/警告 modal/`FLOWER_POT` tooltip/20 盆 4 列/收尾 auto-pick 的几何与宽屏锚定未见其它新问题。

| 本轮 fresh 检查（HEAD 14257f2） | 结果 | 证据 |
| --- | --- | --- |
| 官方 `R93W5M2Probe` 800×600（含 solution build） | exit0；**39 pass / 0 fail**；visible=800x600 window=(800,600) | `runs/w5rev1vis_m2_800/run.log:15,372` |
| 官方 `R93W5M2Probe` 1280×720 Wide（`-NoBuild`，同一次构建） | exit0；**39 / 0**；visible=1066x600 window=(1280,720)；root offset=133 | `runs/w5rev1vis_m2_1280/run.log:15,27,245,372` |
| 800↔1280 结果逐项比对 | 两边 `R93M2` 行各 40 行；除 9 条截图路径外逐字相同（数值/坐标/选择/警告 key 全同） | 两个 `run.log` 的 `^R93M2 ` 行 |
| build | **0 errors / 238 warnings / 16.30 s**（800 run 内先 build；1280 复用它） | `runs/w5rev1vis_m2_800/build.log`（86 B） |
| 截图目检 | 1280 九张全看；800 看 02/04 等关键张 | `runs/w5rev1vis_m2_{800,1280}/*.png` |
| **新 FAIL** | **1（`W5M2-VIS-01`）** | §1 |

## 1. 新 FAIL — `W5M2-VIS-01`：英文警告文本未加载，tooltip 显示原始 key；modal 用自造 fallback

**严重度：中高（玩家可见文本每次 hover 都错；en 下 5-2 屋顶选卡可达）。范围：en locale，两窗都复现。**

### 1.1 复现（fresh 官方探针，两窗相同）

- `runs/w5rev1vis_m2_800/w5rev1vis_m2_800_02_tooltip_puff_nocturnal_warning.png`（800×600）与 `runs/w5rev1vis_m2_1280/w5rev1vis_m2_1280_02_tooltip_puff_nocturnal_warning.png`（1280×720 Wide）：hover `PUFF_SHROOM` 时，红色 PICO warning 行实际画的是字面 **`NOCTURNAL_WARNING`**（17 个字符的原始程序 key），不是源文案。
- 同一 run 日志记录的是 key 而非文案：`runs/w5rev1vis_m2_800/run.log:148` `warning=NOCTURNAL_WARNING rect=(137, 51)`；`run.log:150` hover `SPIKEWEED` → `warning=NOT_RECOMMENDED_FOR_LEVEL`（同一条 `_loc.Text(warningKey, warningKey)` 路径 → 同样会画原始 key）。
- `runs/w5rev1vis_m2_800/w5rev1vis_m2_800_04_start_roof_warning_modal.png`（另 1280 同图）：modal 实际显示 **`Warning` / `Are you sure you do not want to use Flower Pots on this level?` / `YES` / `Pick Again`**。
- 源英文表里应有的文本（随包已交付）：`NOCTURNAL_WARNING` = **`Nocturnal - sleeps during day`**；`NOT_RECOMMENDED_FOR_LEVEL` = `Not recommended for level`；`SEED_CHOOSER_ROOF_WARNING` = **`Are you sure want to play this level without flower pots?`**；`REPICK_BUTTON` = **`Re-pick`**；`DIALOG_WARNING` = `Warning`；`DIALOG_BUTTON_YES` = `YES`。

### 1.2 根因（file:line）

- `src/Data/SeedChooserAdvisor.cs:123-127` 返回 `CRAZY_DAVE_WANTS` / `NOCTURNAL_WARNING` / `NOT_RECOMMENDED_FOR_LEVEL`；`:147-155` 返回 `SEED_CHOOSER_*_WARNING` 的 key。数据层正确。
- `src/Level/LevelScene.SeedChooser.cs:1542`：`var warning = warningKey.Length > 0 ? _loc.Text(warningKey, warningKey) : string.Empty;` —— fallback 就是 key 本身，所以英文缺表时原样画出 `NOCTURNAL_WARNING`。
- `src/Level/LevelScene.SeedChooser.cs:1000-1005` + `ChooserWarningFallback`（约 `:979-990`）给 modal 写了一套**非原版**英文 fallback（`Are you sure you do not want to use Flower Pots on this level?`、`Pick Again`、`You have not chosen any sun-producing plants. Continue?` 等），与源英文表不同。
- `src/Level/LevelLocalization.cs:94-111` 的 `EnglishRewardKeys` 不含 M2 新 key；`:248-299` `LoadEnglishRewardStrings()` 对 `LawnStrings_en.json` 用 `isSeedName/isSeedTooltip/isDave/EnglishRewardKeys` 白名单（`:265-271`），对 `LawnStrings_almanac_en.json` 只取 `EnglishRewardKeys`（`:288-293`）。`NOCTURNAL_WARNING`、`NOT_RECOMMENDED_FOR_LEVEL`、`SEED_CHOOSER_ROOF_WARNING`、`SEED_CHOOSER_SUN_WARNING`、`SEED_CHOOSER_NIGHT_SUN_WARNING`、`SEED_CHOOSER_POOL_WARNING`、`SEED_CHOOSER_FLYER_WARNING`、`DIALOG_WARNING`、`REPICK_BUTTON` **都不在白名单/前缀里**，因此 en 永远落到 fallback。
- 反证（为何只错一部分）：`CRAZY_DAVE_WANTS` 与 `DIALOG_BUTTON_YES` 分别被 `CRAZY_DAVE_`、`DIALOG_BUTTON_` 前缀（`LevelLocalization.cs:265-269`）放进 `_lawnStrings`，所以截图 09 的 `Crazy Dave chose this` 与 04 的 `YES` 是对的——说明是这批新 key 的加载遗漏。
- 正确英文串就在已交付的 `assets_local/generated/startup_slice/text/LawnStrings_almanac_en.json`：`:479` DIALOG_WARNING、`:483` DIALOG_BUTTON_YES、`:491` REPICK_BUTTON、`:572-577`（FLYER/SUN/NIGHT_SUN/POOL/ROOF warning）、`:705-707`（CRAZY_DAVE_WANTS/NOCTURNAL_WARNING/NOT_RECOMMENDED_FOR_LEVEL）；被 `LevelLocalization.cs:290` 的 key 过滤跳过。
- 原版行为：`SeedChooserScreen.cpp:556-565` `DisplayRepickWarningDialog` 传 `[DIALOG_WARNING]`/`[REPICK_BUTTON]`/消息 key；`:656-662` roof 传 `[SEED_CHOOSER_ROOF_WARNING]`；`:891-904` tooltip 用 `[CRAZY_DAVE_WANTS]`/`[NOCTURNAL_WARNING]`/`[NOT_RECOMMENDED_FOR_LEVEL]`，均由 LawnStrings 查表得到本地化文本。

### 1.3 影响与修法

- en 下 5-2（及任何 roof）chooser：hover 夜间蘑菇等 → 红字 `NOCTURNAL_WARNING`；hover SPIKEWEED 等 → `NOT_RECOMMENDED_FOR_LEVEL`；no-pot Start → 自造句子 + `Pick Again`。这是正常流程可见的文本错误，不是探针标签。
- 中文路径不受影响（`LevelLocalization` 中文走完整 `LawnStrings.json`，`:705-706` 有 `NOCTURNAL_WARNING`/`NOT_RECOMMENDED_FOR_LEVEL` 等值）。
- 建议修法：把这批 key 加入英文加载白名单（或按源表整体加载这些 warning/dialog key），并删掉/替换 `ChooserWarningFallback` 的自造英文，改用同一 key 表的源文本；修完重跑两窗官方探针并截图确认 02/04。

## 2. 官方 R93W5M2Probe 双窗 fresh 复验（除 §1 外的通过项）

- **800** `runs/w5rev1vis_m2_800/run.log`：`:15` visible 800×600 / window (800,600)；`:145` 5-2 无 intro 直接 Chooser（pool34/req6/Timeline0）；`:146` 34 卡含 FLOWER_POT(index33)；`:148` PUFF warning key；`:150` SPIKEWEED key；`:151` FLOWER_POT 推荐（rect=(111,39)）；`:161` Start 无盆 → `SEED_CHOOSER_ROOF_WARNING` 且 phase 仍 Chooser；`:164` Pick Again 后同 6 选择未确认；`:168` 真选 FLOWER_POT 进 bank；`:230-231` Battle、pots=20、maxX=280、20 base、cellsOk=True、first=(40,170)；`:237` 买盆 (4,2) x=360 y=260、sun 50→25；`:240` 盆上叠 Cabbage P_33、potAlive=True；`:365-370` replay auto `[CHOMPER,MARIGOLD,REPEATER]`、TORCHWOOD weight 0、Dave-locked + `CRAZY_DAVE_WANTS`；`:372` **SUMMARY pass=39 fail=0**。
- **1280 Wide** `runs/w5rev1vis_m2_1280/run.log`：`:15` visible=1066x600 / window=(1280,720)；`:27,245` `WIDESCREEN attach root=LevelScene position=(133,0) size=(800,600) … clip=False overflow=True`；`:148,150` 同 key/rect；`:231` pots=20 maxX=280 first=(40,170)；`:237` x=360 y=260 sun 25；`:240` P_33 top；`:365-370` 同 picks/locked；`:372` **39 / 0**。两窗 PASS 明细逐字相同（只有截图路径不同）。
- 新 1280 九张截图与 lead 早先 `work/w5-research/m2-r93-probe/r93m2_final_1280_*` 逐张 **byte-identical**（SHA256 同）；例如 02 `EEC1E041…75CB92`、04 `43FC45C8…FF81311`、06 `1BCD6ABF…F71FF411`；即内容确定可重现。
- 目检：`01` 34 卡（第 5 行 Cabbage index32 + FLOWER_POT index33）；`02` 见 §1；`03` FLOWER_POT 推荐 tooltip 正常（无红字、“Flower Pot”/“Lets you plant on the roof”）；`04` 见 §1；`05` 6 张含 FLOWER_POT、已选卡变暗；`06` 4 列×5 行 20 盆（无第 5..8 列预置盆）；`07` (4,2) 新盆 + 盆上 Cabbage；`08` replay 3 张 Dave 选卡直接入 bank，其余全解锁 49 卡池；`09` Dave 锁卡 + `Crazy Dave chose this`（`CRAZY_DAVE_WANTS` 正确加载）。

## 3. 视觉 / 坐标 / 宽屏静态复核（未见其它新 FAIL）

- **新 modal 几何/命中**：`ChooserWarningDialogRect()=(170,205,460,180)`、Yes `(225,338,150,34)`、No `(425,338,150,34)`（`LevelScene.SeedChooser.cs:937-939`）是 content-root 本地坐标（中心 x=400）。1280 Wide 下 draw 落在屏 364..916、前景窗口居中；全屏 dim `Rect2(-WsOffsetX,…,800+2·WsOffsetX)` 覆盖完整 1066 可见宽（`:997`）。`_GuiInput` 的 `button.Position` 与这些 rect 同一坐标空间（chooser 其他按钮走 `ChooserAnchorX`＝local−O 的同一约定），两窗截图与 probe 的 modal 点击均成立。
- **无新 screen-pixel 玩法**：`SeedChooserAdvisor`（新）是纯数据/Core；`LevelRuntime.ChooserAdventureReplay` 纯状态；M2 UI diff 只做绘制/命中/文案。没有以 viewport 宽、ContentOffset 决定 5-2 种植/花盆/警告数据的新 logic。
- **20 盆/4 列**：`run.log:231` 两窗 `pots=20 base=20 maxX=280 cellsOk=True first=40,170`；`06` 截图 4 列（x=40/120/200/280）各 5 行、随 roof 斜坡 Y。未在 cols4..8 预置盆；买盆 (4,2) 后 `x=360,y=260` 与 slope Y 一致（`:237`）。
- **警告态**：warning key 非空时 tooltip 早退（`LevelScene.SeedChooser.cs:1464` 的 `|| !string.IsNullOrEmpty(_chooserWarningKey)`），modal 叠在最后绘制（`:1226` 调用 `DrawChooserWarningDialog`）；截图 04 无 tooltip 残留、遮罩全屏，符合自述。
- **宽屏 root**：只有呈现根 `position=(133,0)`；800 为 `(0,0)`；`run.log:27`。与 R49/R93 既有约定一致，无新漂移。

## 4. 诚实残余 / 本轮未验（不得算 PASS）

- 本轮只跑官方 `R93W5M2Probe` 双窗；**未** fresh 重跑 `dotnet test` Core、validate-data、selftest、golden、CoordinateGate/LevelIdGate、capability（不在本席限时范围内；本报告不冒充全门禁签字）。未重跑 1-1..4-10 旧全量旧探针。
- 官方探针的“真 pointer”是反射调用 `HandleChooserPointerDown/Up`（中心坐标），不是 OS 级鼠标事件；`YES` 接受 warning 的路径**未**被该探针走过（只走了 Pick Again）；SPIKEWEED 的 warning 只有 key 断言、无截图。本轮未新写独立 scratch probe（按 lead 收束指示）。
- 未跑 zh-Hans / HD / 1920×1080 / 全屏 / 真实键鼠；未验音频（`--mute`）。未验 5-2 自然打通 20 波拿 KERNEL_PULT 的奖励链（只验了 probe 内的数据/边界断言）。
- modal 的配色/字体/按钮外观是自绘 LawnMessageBox 风格，作者已声明不逐像素一致；本席不把它另计新 FAIL，但 §1 未加载源文案必须修。

## 5. 复现命令与证据索引（相对 `D:/all/项目/DSH工作区/`）

```powershell
# 800×600 含 solution build → exit0
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev1vis_m2_800  -Locale en -Resolution 800x600  -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
# 1280×720 Wide -NoBuild（复用同一次构建）→ exit0
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev1vis_m2_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900 -NoBuild
```

| 证据 | 路径 / SHA256（相对 `D:/all/项目/DSH工作区/`） |
| --- | --- |
| 800 run log（111806 B） | `runs/w5rev1vis_m2_800/run.log`，SHA256 `F5386B2CD3DFFC05BF69767DBAAAA1078BCDBBE8D7254CE7CE5F74204A8E4572`；`:14,15,145-152,159-169,230-241,365-372` |
| 1280 Wide run log（111654 B） | `runs/w5rev1vis_m2_1280/run.log`，SHA256 `A63272207E2101E829D0B431889486E44016A8EB879D398998BBAB4D0875624D`；`:15,27,148,150,231,237,240,365-372` |
| build | `runs/w5rev1vis_m2_800/build.log`（86 B，SHA256 `317F1E58EE7ABA1E3248407F5C2C492F525924C3856D2F397F0383FB6AD5066F`；0 errors / 238 warnings / 16.30 s） |
| **FAIL 截图 800** | `runs/w5rev1vis_m2_800/w5rev1vis_m2_800_02_tooltip_puff_nocturnal_warning.png`（356904 B，SHA256 `0B8BD762E9D9A5A6D520B968DAC42B035A5509A2D45DEDEF1DF2504BB536DED7`）；`…_04_start_roof_warning_modal.png`（313695 B，`C69AF14E82ABBE7D0DC098E69D43077DF33ECA799163ADE38E9FAF8E26AE1F6D`） |
| **FAIL 截图 1280** | `runs/w5rev1vis_m2_1280/w5rev1vis_m2_1280_02_tooltip_puff_nocturnal_warning.png`（894890 B，`EEC1E0413824D95408CD3092629A05992ED86944291AA1C5E6E44DD84575CB92`）；`…_04_start_roof_warning_modal.png`（722233 B，`43FC45C871360F8E0330FBBB15E4BB211F9E2B7BDA80559229B8FB664FF81311`）；`…_06_battle_20_pots.png`（1149858 B，`1BCD6ABF9A9F8E6D52F8C5B9490A44E0323358452BC79526AF90CB57F71FF411`） |
| 原版/文案表 | `work/pvz_research/_src/PvZ-Portable/src/Lawn/Widget/SeedChooserScreen.cpp:556-565,656-662,891-904`；`PVZGodotZP/assets_local/generated/startup_slice/text/LawnStrings_almanac_en.json:479,483,491,572-577,705-707` |
| 根因代码 | `PVZGodotZP/src/Level/LevelScene.SeedChooser.cs:937-939,979-1005,1542`；`PVZGodotZP/src/Level/LevelLocalization.cs:94-111,248-299`；`PVZGodotZP/src/Data/SeedChooserAdvisor.cs:123-155` |

**最终判定（W5-M2 第一轮视觉 / 坐标 / 宽屏席，HEAD `14257f2`）：FAIL — 1 个新 FAIL `W5M2-VIS-01`（英文 warning 文本未加载，tooltip 显示原始 key `NOCTURNAL_WARNING`；modal 用非源 fallback）。** 其余本轮已执行范围（官方 R93W5M2Probe 双窗各 39/0、34 卡/FLOWER_POT/20 盆 4 列/买盆叠种/replay auto/Dave lock、宽屏 root offset 133、新 modal 几何与命中）通过。未执行项见 §4，不计 PASS。
