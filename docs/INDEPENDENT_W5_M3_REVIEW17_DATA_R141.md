# W5-M3 第十七轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m3-review17-data`（只读数据 / 交互 / 预览席；未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review17`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`6346d9c5a11d32f0854f4d069adba53dbef58450`（`6346d9c`，R121 = 第16轮 FAIL + 用户UI反馈修）。开工 `git status --short` 为空；本席未改 production/test/data、未 commit，仓内只新增本文件。
> 范围：只验 **5-3 / 5-2 / 5-1 边界 / R121 近期改动**；**首通**。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8.11 明确 deferred；W5-M3 磁力×Z22 Ladder 按 §8.12 defer 到 M4 前，均**不阻断 M3、不计 PASS/FAIL、未声称已修**。未重扫 4-1 之前或第四大关旧全量。
> 仓外证据根=`D:\all\项目\DSH工作区`（下文相对路径默认此根）；本轮 scratch=`work\w5-m3-review17-data-r141`；原版对照=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 已读/核对：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` 首通/defer/5-3 相关节；`docs\W5_M3_R121.md`、`R120.md` 全文；`INDEPENDENT_W5_M3_REVIEW16_{DATA,MECH,VISUAL}_R141.md` 全文；REVIEW15 DATA 结论；`W5_M2_REVIEW15..17` 三席各轮结论；`git show HEAD` 生产/探针 diff；源 LawnDialog/Dialog/SeedChooserScreen/CutScene/Graphics/Font/ImageFont 相关行；原版 DwarvenTodcraft15/24 字体描述。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第十七轮 数据 / 交互 / 预览席（审定 HEAD `6346d9c`，首通范围）：新 FAIL = 1，`W5-M3-R17-DATA-01`（低–中，G4/G7：R121 原生 LawnDialog 自动尺寸的 EN 选卡 ROOF 警告对话框少算一个 54px center tile）。**

- **R121 的 EN 选卡 ROOF 警告（2 行正文）几何与源 `LawnDialog::CalcSize` 不一致（双窗同值）**：fresh 官方 R93 日志实测 EN ROOF = **dialog `(193,173) 413×254`，YES `(224,347) 163×46`，NO `(400,347) 163×46`**（800 `run.log:199`、1280 `run.log:199`）。源公式（`LawnDialog.cpp:99-155` + `Graphics.cpp:1029`；原版 `DwarvenTodcraft15.txt` 的 `LayerSetAscentPadding 0`、`LayerSetAscent 18`、无 `LayerSetHeight` → `mHeight=mDefaultHeight=24`）对同一 2 行正文算得 **dialog `(193,146) 413×308`，YES `(224,374) 163×46`，NO `(400,374) 163×46`**。即：对话框短 **54px（恰一个 center 行砖）**、顶边低 27px、两个按钮的绘制与命中 rect 均比源高 27px。R121 官方断言只查“居中 / 最小 254 / 413×254+54k / 按钮在框内”，把错误的 254 判成 PASS，故 139/0 不能证明源还原。
- **根因**：`src\Level\LevelScene.SeedChooser.cs:1203-1205` 用 `(n-1)*LineHeight + (LineHeight - Base)`（把 descent=6 当作块尾，少算 `Base=18`）作为 `GetWordWrappedHeight`；源 `Graphics::WriteWordWrapped` 返回 `(n-1)*lineSpacing + height - ascentPadding` = `2*24 = 48`，不是 30。`DrawChooserWarningDialog` 的正文垂直居中（`linesHeight`，约 :1262）同根偏小。
- **为什么 SUN/CN 没暴露**：EN SUN 3 行——错误块高 54 vs 源 72，但 `270→取整 308`、`288→取整 308` 恰好落到同一高度（错因被取整掩盖）；CN ROOF 是 **1 行**（800 `run.log:908` `lines=1 maxLineWidth=192`），两套公式都低于最小图高 254 → 都 clamp 成 254（CN 本轮未错）。因此这不是“只是外观差一点”：是源自动尺寸公式用错字段，在 5-2/5-3 首通可达的 EN ROOF 警告上直接给出错误高度/位置/真实命中 rect。
- **R121 其余目标经 fresh 复验成立**：`EatRestartPending` 清除 + 无黄油破盾 immediate Sync（官方 R105 800/1280 各 **108/0**，新 pin 在 `run.log:687/702/713`；本席 scratch 新 seed 800×600 真窗另验稳态破盾→黄油仍 blend20、首次 EatingActive beat 破盾→黄油 blend20/k1=19A…k20=0、仅破盾 immediate20→t1 19→t2 18；**未发现该方向新 FAIL**，见 §3/§4）；Bungee 预览层级（官方 R93 `:1911`：rootZ=5、arms rel+2 有效 7 < 普通预览 min 8，State row0/y50/hit 未变；源 CutScene.cpp:181-189 GROUND<LAWN 对得上；**未发现新 FAIL**）。
- **fresh 官方六跑全绿**：R105 5-3 双窗 **108/0**×2；R93 5-2 双窗 **139/0**×2；R49 5-1 边界双窗 **144/0**×2；Core **1999/0/0**；独立 5-3 数据重算 **20/0**；CoordinateGate/LevelIdGate PASS、`git diff --check HEAD` exit0。全绿与本条 FAIL 不矛盾：官方新断言只验证自洽 tile 规则，不验证源公式值。
- 本席 scratch 800×600 真窗（新 seed 2026121701–704）最终 **31 pass / 0 fail**（`w5r17d_800b`）。前一次 `w5r17d_800a` 的 30 pass / 1 fail 唯一失败是**本席探针自己的错误假设**（把“首次 EatingActive”误当动画 A0），已改正断言重跑；非产品问题，详见 §4。

## 1. 本轮 fresh 实跑（本席自跑，不是引用作者/前轮数字）

入口：`work\w5-m3-review17-data-r141\run-official.ps1`；调用 `work\r142-chooser-rerun.ps1`（M3/M1）与 `work\r142-chooser-rerun-r13data.ps1`（M2，与上轮同款去 `--locale/--lang` CLI 覆盖的 locale-neutral 副本，R93 内含 CN profile 段；不加减任何断言）。全部 `--mute`；800 首跑内建 Debug solution build。

| 检查 | 结果 | 证据（相对 `D:\all\项目\DSH工作区`）/ 大小 / SHA256 |
| --- | --- | --- |
| R105W5M3Probe 5-3 800×600 | exit0；**108 pass / 0 fail**；5 PNG；9.93s | `runs\w5r17data_r141_m3_800\run.log:717`；132922 B；`2325CD5C2390C9645484713DBA3CBEF5CE203DA55AD8C75A806D0F584DE2CC7A` |
| R105W5M3Probe 5-3 1280×720-Wide | exit0；**108 / 0**；5 PNG；8.66s | `runs\w5r17data_r141_m3_1280\run.log:717`；132573 B；`81763416A0FEBEC48068C142EE73713B8386E18B09BDDF2D1B4DEE642FEC98E8` |
| R93W5M2Probe 5-2 / 选卡 800×600 | exit0；**139 / 0**；24 PNG；42.92s | `runs\w5r17data_r141_m2_800\run.log:3172`；605896 B；`CF0BBB24FF16DF7CAE402DCD7100534F141DD3611B1FC78DEEBE7F8CF22F0E97` |
| R93W5M2Probe 5-2 / 选卡 1280×720-Wide | exit0；**139 / 0**；24 PNG；46.32s | `runs\w5r17data_r141_m2_1280\run.log:3180`；606277 B；`707711EEAAB338C6AB573929A519D8D31667A595D1A0A9E04DC8472FDE6FA5F8` |
| R49W5M1Probe 5-1 边界 800×600 | exit0；**144 / 0**；37 PNG；19.91s | `runs\w5r17data_r141_m1_800\run.log:2414`；430049 B；`A685BA01CDE0B937A73812F37F292167E54B893E871C67ABBCB3522452915545` |
| R49W5M1Probe 5-1 边界 1280×720-Wide | exit0；**144 / 0**；37 PNG；29.16s | `runs\w5r17data_r141_m1_1280\run.log:2414`；430062 B；`D9274A096B5FB921DCD6481954EADE4DC71BEE0C19FE7A7AA904F0BF574DE29F` |
| fresh solution build（800 首跑内） | exit0；**0 errors / 255 warnings**；14.44s | `runs\w5r17data_r141_m3_800\build.log`（86 B，`46FEC8CE27A4EDA8D588D24559097B41AA3838ACA5636855336E75E3ADF23E18`） |
| Core 全量 `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo` | exit0；**已通过 1999 / 失败 0 / 跳过 0**；17s | `work\w5-m3-review17-data-r141\core-full-tests.out`（334 B，`22F67765D0F66BD4B2F9072DBED961E85DE46CBAA05FC2DD51C6380E5AE4AA5F`） |
| 独立 5-3 数据重算（review7/review16 同脚本 fresh） | exit0；**good=20 bad=0**；1158 B | `work\w5-m3-review17-data-r141\dataaudit.out`，`D9ED53445A2773BF4D568DA005A48ED3E4D2E9FE19D5EBAC4BC5E5B6728BC15A` |
| CoordinateGate / LevelIdGate / diff-check | PASS（205 files）/ PASS（185 files）/ exit0（空） | `work\w5-m3-review17-data-r141\coordinategate.out`、`levelidgate.out`、`diffcheck.out` |

## 2. 新 FAIL — `W5-M3-R17-DATA-01`：EN ROOF 警告自动尺寸把 `GetHeight` 误用为 `descent`，短一个 54px center tile

### 2.1 源应然（本席现场读，不引用 R121 的描述）

1. **`LawnDialog::CalcSize(0,0)`**（`work\pvz_research\_src\PvZ-Portable\src\Lawn\Widget\LawnDialog.cpp:99-155`）：
   - `aHeight = mBackgroundInsets.Top + .Bottom + mContentInsets.Top + .Bottom + extraY + DIALOG_HEADER_OFFSET`（背景 insets 0；`mContentInsets=(36,35,46,36)` 见 :54；`DIALOG_HEADER_OFFSET=45` 见 :36）→ `35+36+45=116`。
   - header 存在：`aHeight += -mHeaderFont->GetAscentPadding() + mHeaderFont->GetHeight() + mSpaceAfterHeader`（:127；`mSpaceAfterHeader=10`，`Dialog.cpp:65`）。`DwarvenTodcraft24`：Ascent 27、AscentPadding 0，fnt `lineHeight=36 base=27`，无 `LayerSetHeight` → `GetHeight()=mDefaultHeight=36` → +46。
   - body 存在：`aHeight += GetWordWrappedHeight(&g, aBasicWidth, mDialogLines, mLinesFont->GetLineSpacing() + mLineSpacingOffset) + 30`（:136）；`mLineSpacingOffset=0`。
   - `aHeight += mButtonHeight`（:138）；`Dialog.cpp:102`：`mButtonHeight = (theButtonComponentImage == nullptr) ? 24 : ...`；LawnDialog ctor 传 `nullptr` 按钮图（`LawnDialog.cpp:38-39` 的 `Dialog(nullptr,nullptr,...,BUTTONS_NONE)`），故 +24。
   - 最小图高 = `IMAGE_DIALOG_TOPLEFT->mHeight + IMAGE_DIALOG_BOTTOMLEFT->mHeight + 45 = 97+112+45 = 254`（:140-141，实际 startup_slice 资产尺寸 `dialog_topleft 107x97`、`dialog_bottomleft 107x112`）；超过则按 `IMAGE_DIALOG_CENTERLEFT->mHeight = 54` 向上取整（:149-151）。
2. **`Graphics::WriteWordWrapped` / `GetWordWrappedHeight`**（`...\SexyAppFramework\graphics\Graphics.cpp:851-1030,1044-1051`）：`aYOffset` 初值 `GetAscent()-GetAscentPadding()`（:863），每多一行 `+= theLineSpacing`（:995），收尾返回 `aYOffset + GetDescent() - theLineSpacing`（:1029）。n 行时 = **`(n-1)*lineSpacing + height - ascentPadding`**（`GetDescent()=height-ascent`，`Font.cpp:59-67`）。
3. **原版字体真实度量**：`work\pvz_research\asset-pipeline\en\data\DwarvenTodcraft15.txt`：`LayerSetAscent Main 18`、`LayerSetAscentPadding Main 0`、`LayerSetLineSpacingOffset Main 0`（无 `LayerSetHeight`）。`ImageFont.cpp:1318-1327`：无 `mHeight` 时用 `mDefaultHeight`（字形图高 24）。因此 `mHeight=24`、`mAscent=18`、`padding=0`、descent=6；fnt 也写 `lineHeight=24 base=18`。`DwarvenTodcraft24.txt` 同查：Ascent 27、Padding 0、无 Height；fnt `lineHeight=36 base=27`。
4. **EN ROOF 实测正文 2 行**（fresh `m2_800\run.log:199`：`lines=2 maxLineWidth=284.00`）。源块高 = `(2-1)*24 + 24 - 0 = 48`。于是
   - `aHeight = 116 + ( -0+36+10 ) + (48+30) + 24 = 264`；
   - `264 > 254`，`(264-254)%54 = 10` → 补 `54-10=44` → **`aHeight = 308`**；
   - `CenterDialog`（`LawnApp.cpp:1956-1959`，BOARD 800×600）：`x=(800-413)/2=193`，`y=(600-308)/2=146` → **dialog (193,146) 413×308**；
   - `LawnDialog::Resize`（`LawnDialog.cpp:237-273`）：`areaY = h-36-0-46+2 = 228` → 绝对 `374`；按钮宽按 `(areaW-10)/2 - 46 - (36+35)+1 = 48 → 向上取整 92` → `163`；x：YES=193+31=224，NO=193+339-163+31=400 → **YES (224,374) 163×46、NO (400,374) 163×46**。
   - 独立重算输出：`work\w5-m3-review17-data-r141\geometry-recompute.out`（656 B，`B96280969E95F995D099AFAC9D484CB13D5D8AABD4879052124B575623A0D6FB`）第 1 行 `EN ROOF: lines=2 wrappedHeight=48 rawHeight=264 => CalcSize height=308 dialog=(193,146,413x308) YES=(224,374,163x46) NO=(400,374,163x46)`。

### 2.2 项目实然（HEAD `6346d9c`）

- `src\Level\LevelScene.SeedChooser.cs:1203-1205`：
  `var wrappedHeight = count==0 ? 0 : (count-1)*bodyFont.LineHeight + MathF.Max(0f, bodyFont.LineHeight - bodyFont.Base); height += ceil(wrappedHeight)+30;`
  对 DwarvenTodcraft15（LineHeight 24、Base 18）→ 2 行 `(2-1)*24 + (24-18) = 30`，而源为 48，少 18。
- 于是 `height = 116 + 46 + (30+30) + 24 = 246 → clamp 最小 254 → 254`（不再向上取整）；`y=(600-254)/2=173`；`areaY=254-36-46+2=174 → 绝对 347`。
- **fresh 双窗实测日志原文**：800 `runs\w5r17data_r141_m2_800\run.log:199` 与 1280 `..._m2_1280\run.log:199` 同为：
  `LEVEL chooser WARNING_LAYOUT rect=(193,173,413x254) yes=(224,347,163x46) no=(400,347,163x46) lines=2 maxLineWidth=284.00 fonts title=DwarvenTodcraft24 body=DwarvenTodcraft15 ...`
  （同一日志 :188 的 EN SUN 3 行是 `rect=(193,146,413x308) yes=(224,374,...) no=(400,374,...)`——看起来对，但源/实现块高 72 vs 54，只是取整后都落在 308，属巧合。）
- 官方 R121 断言（`src\Dev\R93W5M2Probe.cs` 新增，fresh `m2_800\run.log:194` PASS）只要求 `Size.Y>=254 && (Size.Y-254)%54==0 && centered && buttons inside`，**没有用源数值 308 检查**，所以 254 通过。
- 同根：`DrawChooserWarningDialog` 的 `linesHeight`（`LevelScene.SeedChooser.cs` 约 :1262）也用 `(n-1)*spacing + (LineHeight-Base)` → SUN 3 行块高 54（源 72）、ROOF 2 行 30（源 48）；源按 `(aLinesAreaHeight - aLinesHeight)/2` 居中，因此正文基线还会比源低约 9px（SUN 308 高时源首行 top 142、实现约 150.5）。这是同一处高度公式错误的第二个可见后果，不另计 FAIL。

### 2.3 可达性 / 影响 / 判定

- 5-2（fresh R93 的 EN SUN 场景，选 `PEASHOOTER,WALL_NUT,CABBAGE_PULT,SNOW_PEA,CHERRY_BOMB,SQUASH`，800/1280 同）点 Start → SUN 警告 → YES → **EN ROOF 警告**；5-3 首通同样有 SUN→ROOF 队列（R105/R121 文档与实现一致，5-3 pool 含 FLOWER_POT）。这是用户本轮明确要求“原版 LawnDialog 自动尺寸 / 石头按钮”的主路径，不是边角输入。
- 该 Layout 的 `_chooserWarningDialogRect/_chooserWarningYesRect/_chooserWarningNoRect` 同时是 Draw 和真实 pointer down/up/kb 命中 rect（`ChooserWarningYesRect/NoRect` 返回它）。当前 EN ROOF：YES 在 y=347..393；源应 y=374..420。例如指针在源 YES 中心 `(305,397)` 会被当前 YES 拒绝（落到框外），而在当前 NO 中心 `(481,370)` 命中；命中与绘制自洽，但整体比源上移 27px、dialog 顶边下移 27px。是“原版自动尺寸/位置”不还原，非逻辑崩坏。
- 判定 **FAIL（低–中，G4 预览/选卡/交互 + G7 原版数值）**。FIDELITY_GATES §0.2/§4：“不能近似/任何一处→打回”；R121 的修复目标就是消除手绘近似按源自动尺寸，因此这是该目标内的新缺陷（不是 deferred、不是 replay、不是磁力）。

### 2.4 修复方向（未改产品）

- `LayoutChooserWarningDialog` 的正文块高改为源 `GetWordWrappedHeight`：`(n-1)*LineHeight + (height - ascentPadding)`（EN 两种字体 ascentPadding=0、height=LineHeight）；如要保留 CN，可按现有 cn36/cn15 的实测源度量给 per-font 的 ascentPadding/height，并确保 EN ROOF=2 行得 48。`DrawChooserWarningDialog` 的 `linesHeight` 同步用该块高。
- 补 pin：EN ROOF 2 行 → dialog `(193,146) 413×308`、YES `(224,374) 163×46`、NO `(400,374) 163×46`（800/1280）；SUN 3 行仍 308 但块高应为 72；CN ROOF 1 行仍 254/347；并回归真实命中（新 YES 中心、旧 347 区域不再接受、旧 397 应接受）。

## 3. R121 其余目标复验（本席 fresh / 新 seed）

### 3.1 EatRestartPending 清理 + 无黄油破盾立即呈现
- 官方 fresh R105 双窗 **108/0**（`m3_800\run.log:687,702,713` 同 1280 对应行）包含：
  - `:687` R120/R121 Z22 稳态吃非梯 SUNFLOWER 同 tick `ApplyDamage500`：bridge immediate **`anim_eat` cursor0 blend20 active**、pending 已被 damage Sync 消费；随后 same-tick `ApplyButter` 仍 `anim_eat cursor0 blend20 active/counter400`；冻结 `k1=19A,k2=18A,k18=2A,k19=1A,k20=0,k30=0,k399=0`，k400 解冻仍 anim_eat/counter0，k409=0。
  - `:702` R16-MECH-01：direct sim 破盾置 pending → 整格 SUNFLOWER+POT 清 → 下一 Step StopEating 清 pending（false）/PhaseWalking/EatingActive false/EatTime0/EatLast-1 → 新种 col0 SUNFLOWER 新餐 **A0 blend20 active**（非19）、A1=19。
  - `:713` R16-DATA-02 无黄油：bridge `ApplyDamage500` immediate clip anim_eat/cursor0/blend20 active/pending false；t1 cursor .345 / EatTime .015 / blend19；t2 blend18；speed 不变。
- 本席 scratch（§4）用新 seed 2026121703/1704 复验稳态破盾→黄油仍 20、首次 EatingActive beat 破盾→黄油仍 20（k1=19A…k20=0），仅破盾 immediate20→t1 19/.345→t2 18。未发现此方向新 FAIL。

### 3.2 Bungee 预览 Z 层级（源 GROUND < 普通 LAWN）
- 源 `CutScene.cpp:181-189`：普通街景预览 `mRenderOrder=MakeRenderOrder(RENDER_LAYER_LAWN,0,(gridX%2)*2+gridY*4)`；Bungee 预览强制 `RENDER_LAYER_GROUND,0,0`、`mRow=0`、`mPosX=gridX*50+950`、`mPosY=50`。项目普通预览 root = `5+clamp(State.Y/20,0,40)`（final jitter Y ≥70 → min 8），Bungee root 由 7 改为 **5**、可见 `BungeeArmsOverlay` 相对 +2 → 有效 **7 < 8**。
- fresh R93 800 `run.log:1911`（1280 `:1919`）PASS 原文：`bungeeStateRow=0 y=50 rootZ=5 armsZrel=2 armsVisible=True armsEff=7 minOrdZ=8 ordinary=10 formula=True zs=[BUCKETHEAD_ZOMBIE:8,CONEHEAD_ZOMBIE:10,POLE_VAULTING_ZOMBIE:12,ZOMBIE:17,... ]`；R100 的 overlap `(997,99)` 选 BUCKETHEAD、Bungee liveRect/tooltip rect 断言在同套 139 中仍 PASS。State.Row/mY/X/Y/hit 未变；普通预览公式/相对序未变；非预览战斗 Bungee 走 `BattleZIndex` 不变。未发现新 FAIL。

### 3.3 选卡警告交互 / EN/CN native dialog
- 原版 13 片 `dialog_*` + `dialog_header` frame、gold `224/187/98`、EN DwarvenTodcraft24/15、CN cn36/cn15 outline、46px 高石头按钮、YES 左/Re-pick 右、modal 吞其它输入、down-same-button up 接受/repick、键盘 Y/Space/Enter/Esc/N、队列 SUN→ROOF 在官方 R93 fresh 139/0 中全 PASS（`:194` EN、`:908/:912` CN；旧 R96-100 probes 未删）。
- 除 §2 的 EN ROOF 自动尺寸外，本席未确认其它 R121 UI 交互 FAIL。CN 实测 `lines=1`、`rect=(193,173,413x254)`、`yes=(224,347)`/`no=(400,347)`；源同按 min 254 clamp（1 行源块高 20，raw 241<254）→ CN 254 正确，不列入 FAIL。

## 4. 本席独立新角度 scratch（800×600 真窗，新 seed）

- 仓外 `work\w5-m3-review17-data-r141\scratchproj`：从 review16 data scratch 复制后 `src` 全量镜像主仓 HEAD `6346d9c`（仅 `.godot` 复制、`assets_local` 为既有 scratch junction；未改主仓），仅新增 `src\Dev\W5Review17DataProbe.cs` + `.tscn`（本席自写）。真 `LevelScene` 5-3、真实 pointer 选6卡（SUNFLOWER/WALL_NUT/TALL_NUT/PUMPKIN/KERNEL_PULT/FLOWER_POT）→ Battle；真 `PlantOnPreset(SUNFLOWER,2,0)`、`SpawnZombieAtForTest("Z_22",330,0)`、`rt.Step()`、真实 `IActorCombatBridge.ApplyDamageToActor/ApplyButterToActor`；读真实 `Actor.Sprite.Body.CurrentAnimation/Cursor/MaxBlendCounter/HasActiveBlend/AutoAdvance`。
- runner `work\w5-m3-review17-data-r141\run-scratch.ps1`（由 review16 同型脚本改路径/场景；`-Tag w5r17d_800b -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review17DataProbe.tscn`），Godot `--mute`，非 headless Windows 窗（`display=Windows`、`visible=800x600`）。
- **最终 `w5r17d_800b`：exit0；31 pass / 0 fail**。日志 `work\w5-m3-review17-data-r141\runs\w5r17d_800b\run.log`（186795 B，1179 行，`813DD592CAFA2D7EE45DA89ACEF8348618BA83099F53BA9CF108230C40A04169`），SUMMARY `:867`；scratch build log 86 B `A812765A21294DBB7D2FED91F3E9C84788B3BF95C396F6385B63A3968CF75678`（0 errors）。
- 关键观测原文（800b）：
  - 稳态破盾→黄油（seed 2026121703）：`:649` `STEADYBUTTER … butter=True clip=anim_eat cursor=0 blend=20/True counter=400 tick=1092 guard=1092`。
  - 首次 EatingActive beat 破盾→黄油（seed 2026121704）：`:859` `A0PRE … clip=anim_laddereat blend=17/True cursor=1.38 eat=0.06 tick=1066 guard=1066 eating=True carry=True shield=500`；`:860` 破盾 immediate `clip=anim_eat cursor=0 blend=20/True pending=False`；`:862` 黄油后 `blend=20/True auto=False counter=400 tick=1066 guard=1066`；`:865` `A0SEQ k=[1:19A,2:18A,18:2A,19:1A,20:0,30:0,399:0,400:0,409:0]/anim_eat bad=False finalCounter=0 finalEat=0.14999999`。
  - 首次 EatingActive beat 仅破盾（seed 2026121701）：`:227` `A0BREAKONLY postClip=anim_eat t1Blend=19 t1Cursor=.345 t1Eat=.015 t2Blend=18 t2Clip=anim_eat shield=0 carrying=False eating=True`。
  - 首次 EatingActive beat 仅黄油（seed 2026121702，无破盾）：`:438` `A0BUTTERONLY preClip=anim_laddereat preBlend=16/True guard=1062 tick=1062 butter=True clip=anim_laddereat cursor=1.7249999 blend=16/True counter=400 guardAfter=1062 shield=500 carry=True eating=True`。
- **透明记录（非产品 FAIL）**：首次 attempt `w5r17d_800a`（`runs\w5r17d_800a\run.log`，186563 B，1176 行，`26D06ED7A9FB3AECF43C995DD92D60341F3DDEDBE285190D6D95CA78C0E4D83E`）为 30 pass / 1 fail。唯一 FAIL 是本席在 `A0ButterOnly` 硬写“preBlend 应为 20、黄油后 19”；实际 `preBlend=16/True, guard=1062==tick`，黄油后仍 16。原因：我把“首次 EatingActive=true”误当动画 A0；读 `WalkerComponent.cs:620-637` 后确认 **Attacking pre-beat 在至少早 4 tick 的 walk frame event 已进入**（`Phase=Attacking; EatAnimTime=0; AdvanceEatReanim`），到真正首次 EatingActive beat 时 body 已是 anim_laddereat 且 guard 每 tick 被普通 Sync 盖章（=tick）。所以黄油不再额外扣，正确。改正断言（`postBlend==preBlend`、preBlend 1..19）重跑得 31/0；未把该 1 条计作产品 FAIL。
- 该 scratch 也否证了我原先提出的候选“首次吃 beat 破盾→同 tick 黄油会不会再扣一次 blend”：因 pre-beat 已从 `anim_laddereat` 起 step，破盾 Sync 时 `_lastBodyBlendHostTick==Host.Tick`，黄油 frozen 分支不再扣，实测 20；**此候选不成立，不计 FAIL**。

## 5. 未跑 / 限制（不写成 PASS）

- 未跑：`validate-data`、`selftest`、`golden`、`capability --check`（这些只有作者 R121 数字，不是本席证据）；未做完整自然 20 波通关/奖励/存档；未独立复跑 5-2 CN profile 全段（官方 R93 fresh 已含）；所有 Godot 均 `--mute`，未听感/录波；未做视觉像素目检（由 VISUAL 席负责）；scratch 只跑 800×600（未跑 1280 独立 scratch）；未重扫 4-1 之前或 W4 旧全量。
- 磁力×Z22 Ladder（§8.12）、W5 finished-adventure replay（§8.11）继续 deferred，未改未声称、不计 PASS/FAIL。
- 只读：主仓未改 production/test/data、未 commit；仓内只新增本报告。全部构建/运行/scratch 在仓外 work/runs。

## 6. 最终判定

**FAIL — W5-M3 第十七轮 数据 / 交互 / 预览席（审定 HEAD `6346d9c`，首通范围）：新 FAIL = 1（`W5-M3-R17-DATA-01`，低–中，G4/G7）。**

依据：R121 的 EN 选卡 ROOF 警告（2 行正文）实测 dialog 413×254 @(193,173)、YES/NO @y347；源 `LawnDialog::CalcSize` + `Graphics::WriteWordWrapped`（原版 DwarvenTodcraft15 ascent18 / ascentPadding0 / height24）算得 413×308 @(193,146)、YES/NO @y374。`LevelScene.SeedChooser.cs:1203-1205` 用 `LineHeight-Base`（descent）当块尾而不是 height，少算 18 → 短一个 54px center tile；官方 139/0 的断言只查自洽取整没查源值。R121 其余目标（pending 清理/无黄油 immediate Sync、Bungee 预览 GROUND 层级）经 fresh 官方与独立新 seed 真窗复验成立；fresh 官方六跑 108/0×2、139/0×2、144/0×2，Core 1999/0，数据重算 20/0，静态门禁 PASS。deferred 项未计 PASS/FAIL。按 FIDELITY_GATES §4 打回修复并重走三席独立复审。
