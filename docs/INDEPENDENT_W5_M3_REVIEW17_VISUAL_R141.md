# W5-M3 第十七轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m3-review17-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review17`（lead 派工：角度=W5-M3第十七轮视觉/坐标/宽屏）。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD **`6346d9c5a11d32f0854f4d069adba53dbef58450`（`6346d9c`，R121 = 第16轮 FAIL + 用户 UI 反馈修）**。开工 `git status --short` 为空；本席未改 production/test/data、未 commit；仓内只新增本报告。仓外证据根=`D:\all\项目\DSH工作区`（下文相对路径默认此根）；本轮 scratch=`work\w5-m3-review17-visual-r141`；原版对照=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 已读/核对：`docs\FIDELITY_GATES.md` 全文；`WORLD5_SCOPE.md` §8.11/§8.12（deferred）；`W5_M3_R121.md`、`W5_M3_R120.md`；`INDEPENDENT_W5_M3_REVIEW16_VISUAL_R141.md` 全文（R16 2 FAIL 的复现夹具）；`W5_M2_REVIEW15..17` 结论段；`git show HEAD` 的 R121 全部 diff；源 `LawnDialog.cpp`（99-155/237-383）、`Dialog.cpp`（56-118/324-343）、`LawnApp.cpp`（690-710/1048-1062/1956-1959）、`GameButton.cpp`（42-76/309-320）、`SeedChooserScreen.cpp`（556-662）、`CutScene.cpp`（130-197）、`Graphics.cpp`（851-1051）与 `LevelSceneMath.cs`（264-322）。
> 范围：只验 **5-3 / 5-2 / 5-1 / R121 近期改动**，**首通**；W5 finished-adventure replay 按 `WORLD5_SCOPE` §8.11 **deferred**；W5-M3 磁力×Z22 Ladder 按 §8.12 defer 到 M4 前、不阻断 M3（未修、未计 PASS/FAIL）；未重扫 4-1 之前或第四大关旧全量。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第十七轮视觉 / 坐标 / 宽屏席（审定 HEAD `6346d9c`，首通范围）：新 FAIL = 2。`W5-M3-R17-VIS-01`（与 DATA 席 `W5-M3-R17-DATA-01` 同根因；本席用真窗几何/日志/截图独立确认）与 `W5-M3-R17-VIS-02`（R121 预览 Bungee 的 z 只在部分 layout 上低于普通预览；合法屋顶 seed 抽到顶行低 Y 普通预览时 z=7 与 Bungee arms 有效 7 打平 → 同 z 后画，仍盖上层）。**

- **FAIL（G4/G7，UI 视觉几何）——EN 选卡 ROOF 警告的 LawnDialog 自动高度少算一个 54px center tile**：我 fresh 官方 R93 双窗与独立 scratch 双窗都实测 EN ROOF = dialog **`(193,173) 413×254`**、YES `(224,347) 163×46`、NO `(400,347) 163×46`（`runs\w5m3r17vis_m2_800\run.log:199` / `:1280:199`；scratch `runs\w5r17v_800c\run.log:1040`）。按源 `LawnDialog::CalcSize` + `Graphics::GetWordWrappedHeight` 与原版 `DwarvenTodcraft15` 度量（Ascent 18、AscentPadding 0、无 Height→mHeight=24、lineSpacing 24），2 行正文块高=48，不是实现的 30；`116+46+(48+30)+24=264 → 向上取整 308`，应 **dialog `(193,146) 413×308`，YES `(224,374) 163×46`，NO `(400,374) 163×46`**。现框短 54px、顶边低 27px、两按钮绘制与命中 rect 均高 27px。EN SUN 3 行（54 vs 72）恰好同取整到 308；CN SUN/ROOF 均 1 行（clamp 254）→ 只有 **EN ROOF（2 行）** 暴露。500–600 两窗同值。详见 §2。
- **R121 其余目标经独立复验：无黄油 immediate / EatRestartPending 清理 / 警告皮肤字体按钮无暗幕均成立；Bungee z 仅部分 seed 成立（见下 VIS-02）**：
  - **无黄油破盾 immediate**：真 5-3、真 `ActorSceneBridge.ApplyDamageToActor(500,Normal)`、不手动 Sync → 调用返回时真实 `Actor.Sprite.Body` 已 **`anim_eat` cursor 0 / blend 20 ACTIVE / AutoAdvance=false / pending=false**，仍 Attacking+EatingActive、EatTime0/EatLast−1、shield0/carryfalse；下一 tick k1=19A cur.345、k2=18A、k3=17A（`runs\w5r17v_800c\run.log:226,228`，1280c 同值）。同 tick 随后 `ApplyButterToActor` 仍 20A、counter400，没有二次扣（§3.1）。
  - **EatRestartPending 残留**：真桥破盾后同 tick 整格 SUNFLOWER+POT 移除 → 下一 Step `Walking/EatingActive false/pending false`；种新 SUNFLOWER(col1)→727步后首次 Attacking = **`anim_eat blend20 ACTIVE cursor .345`**（`800c:655,659`；1280c 同）。另用**直接 `ActorSimulation.ApplyDamage`** 故意绕过 bridge Sync 留下 pending=true 后同 tick 清格，下一 Step `pending=false` 且下一餐首拍仍 20A（证明 Walker StopEating 清 flag 路径本身成立；§3.2）。
  - **Bungee 预览层**：5-2 真 chooser（新 seed 2026121707，9 预览/8 普通）：Bungee root **z=5**、`BungeeArmsOverlay` visible rel **+2→7**、`BungeeCord` rel−1→4、`BungeeTarget` hidden；`GroundShadowPreviewLayer` z=4 且树序在 Bungee 前（index55<64），所以缆绳同 z=4 仍画在影层上；普通预览 8 个均 = `5+int(Y/20)`，min=8。State row0/x950/y50/hit 未变（`800c:1357-1358`）。此结果只对这两份 layout（官方 seed20261277、scratch seed2026121707）成立；其它 seed 见 §4 FAIL。
    - **Bungee 预览层（seed 相关 FAIL，VIS-02）**：R121 注释“普通预览 z≥8”不成立：屋顶顶行 `y=40+7*col[+30 odd col]+jitter(0..14)`，col1 可为 47..61 → `5+int(Y/20)=7`。真窗扫 **5-2 40 seed 中 3 hit、5-1 40 seed 中 3 hit**（5-3 街道预览无 Bungee，不涉）；例如 5-2 seed **2026121700** `ZOMBIE:z7@(940,54)#56` 与 `BUNGEE_ZOMBIE:z5@(950,50)#64`（Bungee 树序在后）；Bungee arms rel+2 → 有效 7 与 ordinary z 相等，同 z 后画盖在 ordinary 上（源 GROUND<LAWN）。证据 `work\w5-m3-review17-visual-r141\runs\w5r17scan_b\run.log`（4175195 B，SHA256 `AF08959795C4C90C767031B723D0361AC9531F724D61184B9D9157995CFC0F00`）`:86,231,1958,5777`（5-2）、`:6010,6164,7539,11882`（5-1）。详见 §4。
  - **警告窗口皮肤/字体/按钮/无暗幕**：fresh 官方 R93 139/0 含 EN/CN 新 checks；本席 scratch 四组合全拍（含官方未截的 **EN ROOF**、**CN SUN**）并逐图目检：13 片 dialog_* + dialog_header 原版框、金色标题/正文、EN `DwarvenTodcraft24/15`（无 outline），CN `cn36/cn15` 黑 outline+金 fill；YES 左 / Re-pick 右，163×46 原版石钮（3 切片，绿字）；无旧棕色块、无暗幕（框外两块背景 luma before/after 相同，见 §3.3）。CN SUN 文本单行 maxLineWidth=320≤327（gold ink 实测 bbox x241..553，在文字区内），不溢出。
- **fresh 官方六跑全绿**（不是引用作者数字）：R105 5-3 双窗各 **108/0**；R93 5-2 双窗各 **139/0**；R49 5-1 双窗各 **144/0**（battleHash `9C054AD5209480E2` len1068 同）；Core **1999/0/0**；CoordinateGate/LevelIdGate PASS；`git diff --check HEAD~1 HEAD` exit0。全绿与 FAIL 不矛盾：官方 R121 新断言只验“居中 / >=254 / 413×254+54k / 按钮在框内”的自洽规则，没有对源公式的 308 做数值断言；本席 scratch 的 `geom` 同样只验 tile 自洽，故 §2 的源对账才把它定为 FAIL。
- 另见 §4：**新 FAIL 2 — `W5-M3-R17-VIS-02`**（屋顶顶行普通预览 z=7 与 Bungee arms 有效 7 打平，合法 seed 有 3/40 命中；根因=R121 的“普通预览 always ≥8”假设遗漏了 CutScene 屋顶 y 修正）。

## 1. 本轮 fresh 实跑（本席自跑）

入口：`work\w5-m3-review17-visual-r141\run-official.ps1` → `work\r142-chooser-rerun.ps1`（M3/M1）与 `work\r142-chooser-rerun-r13data.ps1`（M2，无 CLI locale 覆盖的副本，R93 内含 CN profile 段）。全部 Godot `--mute`；800 首跑内建 Debug solution build。

| 检查 | 结果 | 证据（相对 DSH工作区）/ 大小 / SHA256 |
| --- | --- | --- |
| R105W5M3Probe 5-3 800×600 | exit0；**108 pass / 0 fail**；5 PNG；12.0 s | `runs\w5m3r17vis_m3_800\run.log`；132294 B；`4DDC7B5683E4EA1A7FDE315E7A264914ABB4FF20A791EAB6617B2C70D6FA860D` |
| R105W5M3Probe 5-3 1280×720-Wide | exit0；**108 / 0**；5 PNG；10.3 s | `runs\w5m3r17vis_m3_1280\run.log`；132522 B；`0C2DBF4DF07ABB52A447F5E15963BBF8F3CE5A8D58230668B458013478B28A02` |
| R93W5M2Probe 5-2 / 选卡 800×600 | exit0；**139 / 0**；24 PNG；45.5 s | `runs\w5m3r17vis_m2_800\run.log`；604162 B；`503462360A9AADA47A09692744AB61B728B1E8620DA0CA76118D1C1AC2B8C32A` |
| R93W5M2Probe 5-2 / 选卡 1280×720-Wide | exit0；**139 / 0**；24 PNG；44.9 s | `runs\w5m3r17vis_m2_1280\run.log`；604729 B；`D836499010CF99907216D4880AF28AF9DEF809F604A2685B31FC640C93DF36C2` |
| R49W5M1Probe 5-1 边界 800×600 | exit0；**144 / 0**；37 PNG；29.0 s；battleHash `9C054AD5209480E2` len1068 | `runs\w5m3r17vis_m1_800\run.log`；429184 B；`C1EA759DB095962DA39BF22A1581262C335D682AAD84CEC37D58186FB6A091FC` |
| R49W5M1Probe 5-1 边界 1280×720-Wide | exit0；**144 / 0**；37 PNG；39.3 s；同 digest | `runs\w5m3r17vis_m1_1280\run.log`；429015 B；`2E6BA6A3FE50642520349059892803C71EC09E9D56D2F93396CAC404F478DC19` |
| fresh solution build（800 首跑内） | exit0，0 errors | `runs\w5m3r17vis_m3_800\build.log`；84 B；`B302408D6884B25B4CF6E7253E969692A4E45206DA9569C871F46F5AE155D174` |
| Core 全量 `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo` | exit0；**1999 passed / 0 failed / 0 skipped**；26 s | `work\w5-m3-review17-visual-r141\core-test.log` |
| CoordinateGate / LevelIdGate / `git diff --check HEAD~1 HEAD` | PASS（205 files）/ PASS（185 files）/ exit0（空） | `work\w5-m3-review17-visual-r141\coord-gate.log`、`levelid-gate.log` |

R93 fresh 的 R121 新 tests：转储 `WARNING_LAYOUT` 在 `m2_800\run.log:188`（EN SUN 308）/`:199`（EN ROOF 254）/`:439`（再一轮 SUN 308）/`:443`（再一轮 ROOF 254），1280 同行号逐字同值；`m2_800\run.log:194` 的 R121 EN check、`:912` 的 CN check（1280 `:194`/`:919`）、`:1911` 的 preview Bungee check（1280 `:1919`）都 PASS。fresh 截图与 R121 作者目录同名的对应 PNG 字节 hash 全同（m3 800 19/19、m2 800 72/72、m3 1280 5/5、m2 1280 48/48 个可比同名项）——说明缺陷来自被审代码，不是本席环境。

## 2. 新 FAIL — `W5-M3-R17-VIS-01`（同 `W5-M3-R17-DATA-01`）：EN ROOF 警告自动尺寸把源 `GetWordWrappedHeight` 少算 18px，框短一个 54px center tile

### 2.1 源应然（本席独立读源算）
- `LawnDialog.cpp:99-155` `CalcSize(0,0)`：`aHeight = 35+36+45 =116`；header `+ ( -AscentPadding + GetHeight() + 10)`；body `+ GetWordWrappedHeight(...) +30`；`mButtonHeight=24`（`Dialog.cpp:102` 因 LawnDialog ctor 第2参 `nullptr`，`LawnDialog.cpp:38-39`）；最小图高 `97+112+45=254`，超过则对 `IMAGE_DIALOG_CENTERLEFT->mHeight=54` 向上取整（`:140-151`）。
- `Graphics.cpp:863,995,1029,1044-1050`：n 行 `GetWordWrappedHeight = (n-1)*lineSpacing + GetHeight() - GetAscentPadding()`。原版 `DwarvenTodcraft15` 数据（`work\pvz_research\asset-pipeline\en\data\DwarvenTodcraft15.txt`）：`Ascent 18`、`AscentPadding 0`、`LineSpacingOffset 0`、无 `LayerSetHeight`；`mHeight` 用 `mDefaultHeight`=24（字形图高，`ImageFont.cpp:1318-1327`），fnt 也 `lineHeight=24 base=18`。故 2 行块高 = **48**（不是 30）。
- EN ROOF 正文 2 行（fresh `m2_800\run.log:199 lines=2 maxLineWidth=284.00`）：`aHeight=116+(36+10)+(48+30)+24=264` → `(264-254)%54=10` 补 44 → **308**。`CenterDialog(800×600)` → `(193,146)`。`LawnDialog::Resize`：`areaY=308-36-46+2=228→abs374`；`areaW=413-46-36+8=339`；`buttonExtra=(339-10)/2-46-(36+35)+1=48→46*2=92` → 按钮 **163×46**，YES x=193+31=**224**，NO x=193+339-163+31=**400**。
- （同根第二后果）EN SUN 3 行：源块高 72，实现 54；`116+46+72+30+24=288→308` 与实现 `270→308` 巧合同高，但 `DrawChooserWarningDialog` 的 `linesHeight` 仍按 30/54 居中，源按 48/72 居中 → 正文块垂直位置不同（§2.3）。

### 2.2 项目实然（HEAD 6346d9c）
- `src\Level\LevelScene.SeedChooser.cs:1203-1205` 的 `wrappedHeight = (n-1)*LineHeight + (LineHeight-Base)` = 2 行 **30**，不是源 48。`height=116+46+30+30+24=246` → clamp 最小图高 **254**（不再 +54）→ `y=(600-254)/2=173`，`areaY=254-36-46+2=174→abs 347`。
- **fresh 官方双窗日志原文**（`runs\w5m3r17vis_m2_800\run.log:199` 与 `..._m2_1280\run.log:199` 同行号同值）：
  `LEVEL chooser WARNING_LAYOUT rect=(193,173,413x254) yes=(224,347,163x46) no=(400,347,163x46) lines=2 maxLineWidth=284.00 fonts title=DwarvenTodcraft24 body=DwarvenTodcraft15 ...`
- **本席独立 scratch（新场景、真实 pointer、双窗）**同样得到 EN ROOF `(193,173,413x254)`、YES `(224,347)`、NO `(400,347)`（`work\w5-m3-review17-visual-r141\runs\w5r17v_800c\run.log:1040`、`w5r17v_1280c\run.log:1040`，双窗同值）。截图 `w5r17v_800c_warn_en_roof.png` / `w5r17v_1280c_warn_en_roof.png`（800 SHA256 前16 `3D1F1D6F7911466B`）目检：框为 413×254、按钮位于 347；没有「308 高、374 按钮」的形态。
- 官方 R121 断言 `src\Dev\R93W5M2Probe.cs` 只查 `Size.Y>=254 && (Size.Y-254)%54==0 && centered && buttons inside`；`runs\w5m3r17vis_m2_800\run.log:194` 对此 PASS，证明的是 tile 自洽，不是源 308。

### 2.3 可达性 / 影响 / 判定
- 5-2 fresh R93 用 6 卡（PEASHOOTER,WALL_NUT,CABBAGE_PULT,SNOW_PEA,CHERRY_BOMB,SQUASH）Start → SUN → YES → **EN ROOF**；5-3 首通同队列（本轮 scratch 在 5-3 EN 同样到达 `SEED_CHOOSER_ROOF_WARNING`）。正是用户本轮“原版 LawnDialog 自动尺寸 / 石头按钮”的主路径。
- 影响：EN ROOF 视觉框高少 54px、顶边低 27px、95×49 位置区域少画/多画一个 center tile，按钮和命中 rect 整体高 27px；同时同根 `linesHeight`（`LevelScene.SeedChooser.cs` ~:1262）使 EN SUN（源 72/实现 54）与 EN ROOF（源 48/实现 30）正文垂直居中基线偏（SUN 3 行源首行顶约 142 vs 实现约 150.5，约 9px；DATA 席同算）。不是“外观差一点”：是 `CalcSize` 用错字段在首通可达弹窗上的自动尺寸/定位/命中 rect 偏差，且双窗同错。
- 判定：**FAIL（G4/G7）**；修后按 FIDELITY_GATES §4 重新走三席独立验证。

## 3. R121 目标独立复验（scratch，真窗，双窗）

探针：`work\w5-m3-review17-visual-r141\scratchproj\src\Dev\W5Review17VisualProbe.cs`（仅仓外 scratch；由 R16 scratch 复制并 `src` 镜像 HEAD）与 `.tscn`；入口 `work\w5-m3-review17-visual-r141\run-scratch.ps1`。真实非 headless Windows 窗、`Engine.TimeScale=0`、真实 5-3/5-2 `LevelScene`、真实 pointer、真实 `rt.Step()`、读真实 `Actor.Sprite.Body`。两窗 **各 49 pass / 0 fail**（全部为 R121 目标与夹具自检；**其 `geom` 只验 tile 自洽，缺源 308 对账**，故不能盖过 §2 的 FAIL）：

| tag | 结果 | 日志 / SHA256 |
| --- | --- | --- |
| `w5r17v_800c` 800×600（-Locale auto，profile 决定 en/zh-Hans） | exit0；**49/0**；7 PNG | `work\w5-m3-review17-visual-r141\runs\w5r17v_800c\run.log`；318121 B；`5DB628269E81948C36852182EE3570C015FC5E855C294C5E8FD16CE8611B65F4`；`:1362 SUMMARY` |
| `w5r17v_1280c` 1280×720-Wide（同 DLL，-NoBuild） | exit0；**49/0**；7 PNG | `work\w5-m3-review17-visual-r141\runs\w5r17v_1280c\run.log`；317309 B；`10BB440C3758EDD6196D33A2F6BF8649016AE79A916F67133B5026242F0D9647` |

（注：首次 scratch 试跑因本席探针脚本把 `--locale=en` CLI 覆盖强行用于进程内 CN profile 段、及 preview 数量写死官方 seed 的 11，出现 5 条失败；均为**探针自误**，修正为 locale-neutral 运行+动态预览计数后双窗 49/0；未计产品 FAIL。`w5r17v_800b` 是修正 locale 的 intermediate，仅作对照。）

### 3.1 无黄油破盾 immediate + 黄油同 tick（R16-DATA-02 修成立）
- `w5r17v_800c\run.log:224-228`（1280c 同值）：5-3 seed `2026121602` row3，真种 SUNFLOWER(2,3) 于 preset POT，真 spawn Z_22 x330；steady `anim_laddereat` cursor `11.729994` blend0/0；同 tick 真 `ApplyDamageToActor(handle,500,Normal)` 返回 false，**调用返回瞬间**真实 Body 已 `clip=anim_eat cursor=0 blend=20/True auto=False`，pending=False、EatingActive=True、Phase=Attacking、EatTime=0、EatLast=-1、shield0/type0、LadderCarrying=false；下一 tick k1 `blend19A cursor.345`、k2 `18A .690`、k3 `17A 1.035` 各恰一次。
- 同 tick `ApplyButterToActor`（seed `2026121510` row3，`:437` 起）：破盾后（尚未黄油）已经 `anim_eat/0/20A/pendingFalse`；黄油后仍 `20A`、`AutoAdvance=false`、counter400，不二次扣；随后 k1=19A、k2=18A、k18=2A、k19=1A、k20=0f、k30=0f、k399=0f，k400 解冻仍 anim_eat/时钟恢复。`bad=0 frozenBad=0`（`:437-...`）。

### 3.2 EatRestartPending 清理（R16-MECH-01 修成立）
- 真桥路径（800c `:655,659` /1280c 同行号）：steady 后真桥 `ApplyDamageToActor(500)` → pending 已被 immediate Sync 消费=false；同 tick 对同 X 所有真植物（P_02 SUNFLOWER + P_34 POT）`ApplyDamageToActor(1_000_000)` → 下一 `Step`：`left=1`，`Phase=Walking/EatingActive=false/pending=false`，clip anim_walk blend19/True；真种新 SUNFLOWER col1 → **727 步**后首次 Attacking：`clip=anim_eat blend=20/True cursor=0.345 eat=0.015 pending=False`（不是 R16 的 19）。
- **StopEating 清 flag 本身**（故意绕过 bridge Sync）：直接 `ActorSimulation.ApplyDamage(z,500,Normal,bridge)` → pending=True；同 tick 清格 → 下一 Step `left=1 Walking/EatingActive=false/pending=false`，clip anim_walk blend19；再种 SUNFLOWER col1 → **532 步**后首次 Attacking `anim_eat blend20/True cursor .345 eat .015 pending=false`（`800c:872,876`；1280c 同值）。证明即使不靠 immediate Sync，Walker StopEating 的 R121 清 flag 也成立。

### 3.3 EN/CN × SUN/ROOF 四组合弹窗（皮肤/字体/按钮/无暗幕）
- fresh 官方 R93 的 EN SUN（`:188`）/EN ROOF（`:199`，**FAIL §2**）/CN ROOF（`:908`）经官方 139/0 断言与截图；本席 scratch 又补了 **CN SUN** 与独立 fresh seed 的 EN SUN/EN ROOF/CN ROOF（`800c:1034,1040,1201,1207`、`1280c` 同值），四组合均拍：`runs\w5r17v_800c\w5r17v_800c_warn_{en,cn}_{sun,roof}.png` + `…_pre.png`，及 1280c 同名。
- 实测（800 与 1280 reference 逻辑坐标相同，宽屏由 WidescreenLayout 居中缩放）：EN SUN rect `(193,146) 413×308`，YES `(224,374) 163×46`，NO `(400,374)` — lines3 max307 fonts DwarvenTodcraft24/15（此尺寸与源凑巧一致，外观 PASS）；**EN ROOF (193,173) 413×254**（FAIL §2）；CN SUN `(193,173) 413×254` lines1 max320 fonts cn36/cn15；CN ROOF `(193,173) 413×254` lines1 max192 cn36/cn15。四组合按钮都 163×46，YES 左 NO 右。
- 目检 800/1280 四图：原版灰岩 dialog 13 片拼框（top 107/93N/120、center 54 行、bottom 112/114）+ skull `dialog_header` 187×64；金 `224,187,98` 标题居中基线 y+107；EN 正文无 outline，CN 正文/标题黑 outline；按钮原版石头 3 片 + 绿色内嵌字（EN `DwarvenTodcraft18GreenInset/BrightGreen`，CN cn19 green black-inset）；没有任何旧 `DrawChooserWarningButton` 棕块或全屏暗幕。像素实测框外两块背景 fg（0,40,28×28 / 右下 30×30）modal 前后 luma 差 <0.01（`800c:1035,1202` 的 `no dark modal dim` PASS 行）。CN SUN 单行 text 的 gold ink bbox x241..553 落在 dialog 文字区 x231..558 内，宽 320≤327，不溢出；1280c 目检同样居中在 1280×720 正中。
- 说明：上述只证明“皮肤/字体/按钮/无暗幕/文字不溢出”；**自动尺寸是否符合源由 §2 负责，EN ROOF 已 FAIL**。

### 3.4 Bungee 预览层（R121 用户追加修成立，就本轮两样本 seed）
- 5-2 真 chooser，**新 seed 2026121707**（profile 43/33）：`ActivePreviewActors` 9 个（Bungee+8 ordinary）——和官方 seed20261277 的 11 个不同，说明街道预览数量随 seed 变，官方“固定 10 ordinary/11”不能外推。实测：`bungee.State.IsBungeeZombie=true, Row=0, X=950, Y=50, ZIndex=5`；`BungeeArmsOverlay` exists visible=true ZAsRelative=true rel Z=2 → 有效 **7**；`BungeeCord` rel −1 → 有效 4；`BungeeTarget` Visible=false；`GroundShadowPreviewLayer.ZIndex=4` 且它在 `_entityLayer` 的 child index 55 < Bungee index 64（同 z=4 时按树序影层先画、缆绳在其上）；ordinary 8 个全 =`5+int(clamp(Y/20))`，minOrdZ=8，7<8。普通序 `ZOMBIE:8,ZOMBIE:9,CONEHEAD:14,ZOMBIE:15,BUCKETHEAD:17,ZOMBIE:20,POLEVAULTING:26,ZOMBIE:27`（`800c:1357-1358`；1280c 同）。
- 状态 row0/x950/y50/hit 未因 z 修改而变（旧 R100 hit/tooltip 断言仍在官方 R93 139 内 PASS）。截图 `runs\w5r17v_800c\w5r17v_800c_bungee_preview_BungeePreview.png`（452882 B）等。官方 seed20261277 的 10 ordinary/min8 由 fresh 官方 `runs\w5m3r17vis_m2_800\run.log:1911` R121 check 证实。

## 4. 新 FAIL 2 — `W5-M3-R17-VIS-02`：屋顶顶行普通预览 z=7 与 Bungee arms 有效 z=7 打平（seed 相关；R121 “普通预览≥8”假设不成立）

### 4.1 静态依据 + 真窗 seed 扫描
- `LevelSceneMath.cs:296-300` 在屋顶先做 CutScene.cpp:153-157 的修正：`y = originY(70)+90*row+oddCol*30 − (row*2−col*7+30) + jitter(0..14) = 40+88*row+7*col [+30 odd col]+jitter`；顶行 `row0,col1` 基础 **47**，抖动后 47..61（`col2` 54..68，`col3` 61..75）。Y≤59 时普通预览 `PreviewZIndexFor(false,Y)=5+int(Y/20)=7`，与重新钉为 root5 的 Bungee 的 `BungeeArmsOverlay`（rel+2）有效 z **7 相等**，不再是“严格 <”。
- 真窗 seed 扫描（仓外 scratch：`work\w5-m3-review17-visual-r141\scratchproj\src\Dev\W5Review17PreviewScan.cs`；真实 5-2/5-1/5-3 `LevelScene`、level data 未改、只换 `_seed`，Intro→Chooser 后从真实 `ActivePreviewActors()` 读 `Actor.State.Y` / `Actor.ZIndex` / `Node.GetIndex()`）：**5-2 40 seed 中 3 hit、5-1 40 seed 中 3 hit**。日志 `work\w5-m3-review17-visual-r141\runs\w5r17scan_b\run.log`（4175195 B；SHA256 `AF08959795C4C90C767031B723D0361AC9531F724D61184B9D9157995CFC0F00`）：
  - **5-2 `seed=2026121700`（`:86`）**：`ZOMBIE:7@940,54#56` … `BUCKETHEAD_ZOMBIE:9@997,96#63, BUNGEE_ZOMBIE:5@950,50#64` → **minOrdZ=7 minY=54**；Bungee 在 ordinary 之后 AddChild（index 64>56）。`seed=2026121701`（`:231`）`ZOMBIE:7@938,58#57` + `BUNGEE:5@950,50#65`；`seed=2026121713`（`:1958`）`ZOMBIE:7@944,54#59` + `BUNGEE:5@950,50#65`。5-2 SUMMARY `:5777`：`scanned=40 hits=3 minOrdZ=7 minY=54`。
  - **5-1 `seed=2026121701`（`:6010`）**：`ZOMBIE:7@949,54#59` … `BUNGEE_ZOMBIE:5@950,50#64`；`seed=2026121702`（`:6164`）`ZOMBIE:7@947,55#58` + Bungee；`seed=2026121711`（`:7539`）`ZOMBIE:7@949,57#57` + Bungee。5-1 SUMMARY `:11882`：`scanned=40 hits=3 minOrdZ=7 minY=54`。
  - **5-3 不在本条**：`5-3.json intro.streetZombies.types=[Z_01,Z_02,Z_22]`，40 seed 扫描 0 行含 `BUNGEE_ZOMBIE`（5-3 街道预览没有 Bungee，故无 arms overlay 冲突）。

### 4.2 为什么是视觉 FAIL（而非仅仅相等 z）
- 本席 R121 主探针已实测（`runs\w5r17v_800c\run.log:1357-1358`，1280c 同）：Bungee 预览 `BungeeArmsOverlay` 可见、`ZAsRelative=true`、`ZIndex=2`；root z=5 → 有效 **7**。该 overlay 是 Bungee 的 Sprite 子节点，随 Bungee 树序；overlay 可见性与 seed 无关。
- 对 §4.1 的 hit seed：ordinary 在 `_entityLayer` child index 56..59，Bungee 在 64/65（后 AddChild），**同有效 z=7 时 Godot 按树序后画 Bungee arms → arms 盖到该 ordinary 之上**；同时 ordinary 仍在 Bungee root5 之上，所以只有 arms 这层反了。源 `CutScene.cpp:181-189` 把 Bungee 整体放 `RENDER_LAYER_GROUND=200000`，普通预览是 `RENDER_LAYER_LAWN=300000`，GH 方向应是**整个** Bungee 在所有普通预览之下（用户反馈的正是这个层级）。现在该 seed 下 arms（有效7）与 ordinary（7）平级，至少破坏“Bungee 全部低于普通预览”的不变式；在 (940,54) 的 ordinary 与 (950,50) 的 Bungee 空间相邻重叠，arms 位于上层即可见。
- 可达性：5-2/5-1 首通 chooser 的街道预览；3/40 随机 seed 命中（不是官方单一 seed20261277 的 0 hit），从普通选卡界面即可见。属 G4 预览 / G6 层级 FAIL。
- 修复方向（不改产品，仅建议）：R121 只按官方 seed 的 minOrd=8 布线；需保证 Bungee 复合最高有效 z < 普通预览最小可能 z（7）——例如让 Bungee root 4 / arms 6（需同时核对 PreviewLayer z4 同 z 的树序）或把普通预览的 z 也按源层级/较低 bound 处理；并补一个顶行低 Y ordinary 的 seed pin（5-2 seed2026121700 即可）。修后回归官方 139 与双窗截图。

## 5. 已做 / 未做 / 边界
- **已做**：读必读文档（FIDELITY_GATES/R121/R120/R16 VISUAL/W5-M2 15-17 结论）与 R121 全 diff、源 LawnDialog/Dialog/LawnApp/GameButton/SeedChooserScreen/CutScene/Graphics/字体数据；fresh 官方六跑双窗、Core 1999、两静态 gate、diff-check；独立 scratch 双窗 49/0（R121 四个视觉目标 + 四组合弹窗 + Bungee z/cord/arms/影层 + 真窗截图 7×2）；源公式独立对账（EN ROOF 308）→ FAIL 1；真窗 seed 扫描 5-2/5-1/5-3 各 40 seed → FAIL 2（5-2 3 hit、5-1 3 hit）；gold 像素 bbox 自测 CN SUN。
- **未做/不冒称 PASS**：未跑 validate-data/golden/selftest/capability（视觉席范围）；未自然打完20波/奖励/存档；未跑 CN/HD/全屏/1366 第三窗；`--mute` 未听感；未改任何产品/测试、未 commit；4-1 前/W4 旧全量未重扫；磁力×Z22 Ladder 与 W5 finished replay 仍 deferred，未修未声称、未计 PASS/FAIL。
- **主仓改动**：仅新增本文件 `docs\INDEPENDENT_W5_M3_REVIEW17_VISUAL_R141.md`（并行 DATA 席的 `INDEPENDENT_W5_M3_REVIEW17_DATA_R141.md` 非本席改动；本席开工 `git status --short` 为空、落盘前仅见该 DATA 文件 untracked）。所有 scratch/探针/日志/截图在仓外 `work\w5-m3-review17-visual-r141` 与 `runs\w5m3r17vis_*`。

## 6. 最终判定

**FAIL — W5-M3 第十七轮视觉 / 坐标 / 宽屏席（审定 HEAD `6346d9c`，首通范围）：新 FAIL = 2。**
1. **`W5-M3-R17-VIS-01`（同 DATA 席 `W5-M3-R17-DATA-01`，双窗同值）**：EN ROOF 警告自动尺寸少算 54px center tile（实测 413×254 @193,173 / 按钮 @347；源应 413×308 @193,146 / 按钮 @374），按钮与命中 rect 高 27px，正文垂直居中同根偏移。
2. **`W5-M3-R17-VIS-02`（seed 相关，5-2/5-1 首通 chooser 可达）**：R121 的 Bungee 预览仅 root5→arms 有效 7，未覆盖屋顶顶行普通预览 z=7；5-2 seed 2026121700/2026121701/2026121713 与 5-1 seed 2026121701/2026121702/2026121711（各 3/40）中 ordinary z=7 与 Bungee arms 7 相等，Bungee 树序在后 → arms 盖到 ordinary，违反源 GROUND<LAWN 的严格低于要求。

R121 的无黄油 immediate、EatRestartPending 清理、原版警告皮肤/字体/按钮/无暗幕、以及“官方单 seed 下”的 Bungee z 修正均经独立双窗真窗复验成立；fresh 官方六跑/Core1999/两 gate 全绿，但官方新断言只证 tile 自洽不证源 308、且 Bungee 只查了 seed20261277 的 minOrd=8。按 FIDELITY_GATES §4 打回修复（两处同修）后重走三席独立复审。
