# W5-M3 第十八轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证日期：2026-12-25。验证者：fresh `w5-m3-review18-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review18`（lead 派工：角度=W5-M3第十八轮视觉/坐标/宽屏）。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD **`c8440bb625caae6e80fef5efe390950a6897bd51`（`c8440bb`，R122 = 第17轮两 FAIL 修）**。开工 `git status --short` 为空（落盘前仅见并行 DATA 报告 untracked，不是本席改动）；本席未改 production/test/data、未 commit；仓内只新增本文件。
> 仓外证据根=`D:\all\项目\DSH工作区`（下文相对路径默认此根）；本轮 scratch=`work\w5-m3-review18-visual-r141`；原版对照=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 已读/核对：`docs\FIDELITY_GATES.md` 全文；`WORLD5_SCOPE.md` §8.11/§8.12（deferred，316-317 行）；`W5_M3_R122.md`、`W5_M3_R121.md` 全文；`INDEPENDENT_W5_M3_REVIEW17_VISUAL_R141.md` 全文、`REVIEW17_{DATA,MECH}` 结论段；`git show HEAD` R122 全部 7 文件 diff；源 `LawnDialog.cpp`（36-155/237-383）、`Graphics.cpp`（748-837/839-1050）、`Dialog.cpp`（56-118）、`Widget.cpp`（274-304 `WriteCenteredLine`）、`ImageFont.cpp`（1432-1527 `DrawStringEx`）、`CutScene.cpp` Bungee/预览层段、项目 fnt 度量、`LevelScene.SeedChooser.cs`、`ActorRenderOrderRules.cs`、`PlantZombieActors.cs`（Bungee 段）、`GroundShadowLayer.cs`。题述合并文件 `W5_M3_R105-R122.md` 未在仓内定位到，改读逐轮原文 R122/R121 与 review17 三席报告。
> 范围：只验 **5-3 / 5-2 / 5-1 / R122 近期改动**，**首通**；W5 finished-adventure replay 按 `WORLD5_SCOPE` §8.11 **deferred**；W5-M3 磁力×Z22 Ladder 按 §8.12 defer 到 M4 前、不阻断 M3（未修、未计 PASS/FAIL）。未重扫 4-1 之前或第四大关旧全量。

## 0. 结论（先给 lead）

**PASS — W5-M3 第十八轮 视觉 / 坐标 / 宽屏席（审定 HEAD `c8440bb`，首通范围）：未确认新的产品级 FAIL，新 FAIL = 0。** 第17轮两 FAIL `W5-M3-R17-VIS-01`（同 DATA-01）与 `W5-M3-R17-VIS-02` 的 R122 修均经 fresh 官方双窗 + 本席独立源码对账 + 自写真窗 scratch 双窗 + 截图像素量测复验成立；R121 原版警告窗与吃食修无回归。

- **R122-A（警告框高度 / 正文 center−5）成立，双窗同值**：EN SUN 3 行 block **72**、EN ROOF 2 行 block **48**（源 `Graphics::GetWordWrappedHeight`，不是 R121 的 54/30），二者 dialog **`(193,146) 413×308`**、YES **`(224,374) 163×46`**、NO/Re-pick **`(400,374) 163×46`**；`_chooserLastWarningBodyCenterX=394.5 = dialogCenter(399.5)−5`。CN SUN/ROOF 仍 1 行 block **20**、**`(193,173) 413×254`**、按钮 y347、bodyCx 394.5。fresh 官方 `m2_800\run.log:188/199/909`（1280 `:188/199/916`）与本席 scratch `w5r18v_800a\run.log:1034/1040/1201/1207` 同值。
- **像素对照（新角度，旧→新）**：R17 官方 800 截图 EN SUN 三行正文金色 ink 带中心 x=**399.0**、EN ROOF x=**399.0**；本轮 fresh 官方 800 同两图实测 **394.0 / 394.0**（−5px）；旧 ROOF 两行带 y=298..308/321..332，新 **289..299/312..323**（上移 9px，块高 30→48 后源向居中）。1280×720-Wide 图像 1.2×+160 偏移后 EN SUN 三行中心 **632.5/632.5/632.0**、ROOF **633.0/632.5**，对上 394.5×1.2+160=633.4。本席目检 800 的 EN SUN、EN ROOF、CN SUN、CN ROOF 四组合图与 1280 的 EN ROOF、CN ROOF 图：原版灰石框/骷髅 header、金标题与金正文、EN 24/15 与 CN cn36/cn15 outline、石头 YES+Re-pick、无暗幕；R121 皮肤未回归。
- **R122-B（Bungee 预览层）成立**：真窗 5-2 **seed=2026121700**（前轮 FAIL seed）：previews=9、ordinary=8、顶行 `ZOMBIE:z7@(940,54)` 等 1 个 y54 z7、**minOrdZ=7**；Bungee `State.Row=0/X=950/Y=50/IsPreview=true`、root **5**、`BungeeArmsOverlay` visible+relative **+1 → 有效 6 < 7**（旧 +2=7 打平并因树序 64>56 盖普通）；`BungeeCord` rel **−1→4**、`GroundShadowPreviewLayer` z4 且 **index 55 < Bungee index 64**（同 z 树序绳在影层之后）；`BungeeTarget` 隐藏。**枚举 Bungee 全部 visible CanvasItem 后代**：Sprite=5、Body=5、BungeeArmsOverlay=6、BungeeCord=4，**max=6**（旧法只看 arms；新法无漏网更高层）。其余 6 seed（5-2 1701/1713/1707、5-1 1701/1702/1711）全同：arms rel1/eff6<minOrd(7,7,8,7,7,7)、cord eff4、shadowIdx 55<64/65、maxDesc 6。
- **BattleZ 未变（真窗验证）**：5-3 真 Battle `rt.Bridge.Spawn(Z_21 row2)` → `IsPreview=false`、root **193**=`RowBandZ.BungeeInitial(2)`、arms visible relative **2**（not preview 1）、eff **195**、cord −1。`PreviewBungeeArmsRelativeZIndex==1` 仅 preview 用。
- **R121 吃食修无回归（本席 scratch 双窗同值）**：无黄油真桥破盾当 tick Body 已 `anim_eat cursor0 blend20 ACTIVE pending=False`（`800a:226`）；同 tick 黄油仍 20 并冻结，counter400；`EatRestartPending` 残留清后新一餐首 Attacking `anim_eat blend20 cursor.345 eat.015 pending=False`（桥 `:659` steps=727；直接 sim `:872` / steps=532）。
- **fresh 官方六跑全绿（本席自跑）**：R105 5-3 双窗 **108/0 ×2**；R93 5-2/选卡双窗 **142/0 ×2**（含 R122 新 pins）；R49 5-1 双窗 **144/0 ×2**、digest 同 `9C054AD5209480E2` len1068；build 0 err；Core **1999/0/0**；CoordinateGate/LevelIdGate PASS；`git diff --check HEAD~1 HEAD` exit0。
- **新观察（不阻断、非新 FAIL）**：`DrawChooserWarningDialog` 垂直居中用 float `(linesAreaHeight-linesHeight)*0.5`，源 `LawnDialog::Draw` `aRect.mY += (aLinesAreaHeight-aLinesHeight)/2` 是整数除法 → EN SUN 源 baseline 288.0 vs 实现 287.5；EN ROOF 源 299.0 vs 实现 299.5（abs 坐标，**±0.5px**；CN 两者整数相同）。同为 R121 起既有写法、非 R122 新引入；不影响源 auto-size/按钮/命中，与并行 DATA 席 `OBS-R18-DATA-01` 独立同数，不计 FAIL。标题/正文 `centerX` 浮点居中亦为既有 0.5px 级对源整除（未量测到肉眼/门禁影响）。

## 1. 本轮 fresh 实跑（本席自跑）

入口：`work\w5-m3-review18-visual-r141\run-official.ps1` → `work\r142-chooser-rerun.ps1`（M3/M1）与 `work\r142-chooser-rerun-r13data.ps1`（M2，含 CN profile 段）；全部 Godot `--mute`；800 首跑内建 Debug solution build。scratch 入口 `work\w5-m3-review18-visual-r141\run-scratch.ps1`；`scratchproj\src` 全量镜像主仓 HEAD，只多本席自写 `W5Review18VisualProbe.cs/.tscn` 与 `W5Review18PreviewScan.cs/.tscn`（仓外）。

| 检查 | 结果 | 证据（相对 DSH工作区）/ 大小 / SHA256 |
| --- | --- | --- |
| R105W5M3Probe 5-3 800×600 | exit0；**108 pass / 0 fail**；5 PNG；10.2s | `runs\w5m3r18vis_m3_800\run.log`；132434 B；`74A8F6E0F3DD51299D68176D63EF5D3B72B0CEB9FD39A59954CA0807C251342C` |
| R105W5M3Probe 5-3 1280×720-Wide | exit0；**108 / 0**；5 PNG；9.0s | `runs\w5m3r18vis_m3_1280\run.log`；132289 B；`F8518D0E6E9F27EBF945322CE127E065B5C6C626DF56B600B8204D789D409496` |
| R93W5M2Probe 5-2 / 选卡 800×600 | exit0；**142 / 0**；25 PNG；44.3s | `runs\w5m3r18vis_m2_800\run.log`；635258 B；`07B020FAD577427F2A5AF6C441C4B159C5B5D0054007A5E981DAE9F7DAF38AF8` |
| R93W5M2Probe 5-2 / 选卡 1280×720-Wide | exit0；**142 / 0**；25 PNG；48.5s | `runs\w5m3r18vis_m2_1280\run.log`；635845 B；`0437584340E1197D7EBFF92346E1E8FD0D5352BB8C0EE2EA6F2C3DCF1564EF94` |
| R49W5M1Probe 5-1 边界 800×600 | exit0；**144 / 0**；37 PNG；19.8s；digest `9C054AD5209480E2` len1068 | `runs\w5m3r18vis_m1_800\run.log`；429001 B；`CFF6F3A7C34C3046950DCDF687DB790BD8A4D74338DC6D6F3C89138484B09BEC` |
| R49W5M1Probe 5-1 边界 1280×720-Wide | exit0；**144 / 0**；37 PNG；27.0s；同 digest | `runs\w5m3r18vis_m1_1280\run.log`；429014 B；`7EF48EF329A503A7C1F4EEA235D03EAE481642EFD3D37B44DFA9CECAAD2053BD` |
| fresh solution build（800 首跑内） | exit0；0 errors / 255 warnings | `runs\w5m3r18vis_m3_800\build.log`；86 B；`4A9FDB314035DFCB41B4300ED8465DED6085977E368C676B32091185900C5F4A` |
| Core 全量 `dotnet test …Core.Tests.csproj -c Debug --no-build --nologo` | exit0；**1999 passed / 0 failed / 0 skipped**；17s | `work\w5-m3-review18-visual-r141\core-test.log`；334 B；`22F67765D0F66BD4B2F9072DBED961E85DE46CBAA05FC2DD51C6380E5AE4AA5F` |
| CoordinateGate / LevelIdGate / `git diff --check HEAD~1 HEAD` | PASS（205 files）/ PASS（185 files）/ exit0（空） | `work\w5-m3-review18-visual-r141\coord-gate.log`（110 B，`8DBEC905…`）、`levelid-gate.log`（148 B，`76579964…`）；`git status` 当时只 DATA 报告 |
| 自写 scratch `W5Review18VisualProbe` 800×600 | exit0；**54 pass / 0 fail**；7 PNG；27.4s；build 0 err | `work\w5-m3-review18-visual-r141\runs\w5r18v_800a\run.log`；578321 B；`0697297593EA44A1456F8CA89D1E64A6FD90DFF82A8DF80E1D9CF5DC42669DA1` |
| 自写 scratch `W5Review18VisualProbe` 1280×720-Wide | exit0；**54 / 0**；7 PNG；22.1s | `work\w5-m3-review18-visual-r141\runs\w5r18v_1280a\run.log`；581354 B；`27E1AA180B49DCD0369956732D300F9036D9FBA6C700BF8F83A86338B8A588DD` |

## 2. R122 两 FAIL 修复复验

### 2.1 源公式（本席独立读源重算）

- `LawnDialog.cpp:99-155` `CalcSize(0,0)`：`aHeight = 35+36+45=116`；有 header `+(-AscentPadding+GetHeight()+10)`，EN DwarvenTodcraft24 fnt `lineHeight=36/base=27`（`assets_local\generated\startup_slice\fonts\DwarvenTodcraft24.fnt`），AscentPadding=0（review17 已由源字体数据定位）→ `+46`；有 body `+GetWordWrappedHeight(...)+30`；`+mButtonHeight24`（`Dialog.cpp:102`，LawnDialog 传 nullptr 组件图，`LawnDialog.cpp:38-39`）。最小图高 `97+112+45=254`，超过则按 `IMAGE_DIALOG_CENTERLEFT->mHeight=54` 向上取整（`:140-151`）。
- `Graphics.cpp:1022-1050` + `:851-1015`：`GetWordWrappedHeight = (N-1)*lineSpacing + GetDescent() + GetAscent() - GetAscentPadding()`（`aYOffset` 起 `ascent-ascentPadding`，循环加 N 次 lineSpacing，返回 `aYOffset+descent-lineSpacing`）。项目 fnt：DwarvenTodcraft15 `lineHeight=24 base=18`、cn15 `20/16`、cn36 `41/32`。EN15 N=2 → **48**、N=3 → **72**（不是 R121 的 `(n-1)*LH+(LH-Base)`=30/54）；cn15 1 行 → **20**。
- 独立复算：EN SUN 3 行 `116+46+72+30+24=288 →(288−254)=34 → +20 → 308`；EN ROOF 2 行 `116+46+48+30+24=264 →10→+44→308` → 两者 **413×308@(193,146)**；`Resize`：`areaY=308−36−46+2=228 → abs 374`、面积宽 `413−46−36+8=339`、`buttonExtra=(339−10)/2−46−71+1=48→46×2=92` → 按钮 **163×46**，YES x=193+31=**224**，NO x=193+339−163+31=**400**。CN 1 行 `116+46+20+30+24=236<254→254@173`、按钮 y347。
- 正文矩形：`LawnDialog.cpp:370-382` `aLinesAreaWidth=w−36−46−4=w−86`、`aRect.x=36+2=38` → 中心 `38+(w−86)/2 = w/2−5`；默认 `mTextAlign=0` 在 `Graphics.cpp:755-763` 即居中 justification。故 dialog 中心 399.5 → 正文中心 **394.5**。`Widget.cpp:274-283` `WriteCenteredLine` 标题仍居中于 dialog 全宽（未改）。
- 独立模拟源 `Graphics::WriteWordWrapped`（用真实 fnt xadvance/kerning，327px 宽，Python）：SUN 行宽 **243/307/161，3 行 max307**；ROOF **284/238，2 行 max284** —— 与实现 `WrapChooserDialogText` 的 lines/max 完全一致（`m2_800:188/199`）。所以没有“源会换出不同行数”的第二后果。

### 2.2 实现/双窗实测

- 代码：`LevelScene.SeedChooser.cs:1208` `wrappedHeight = lines * bodyFont.LineHeight`；`:1209` 记录 block；`:1210` `height += Ceil(wrappedHeight)+30`；`:1234-1236` `_chooserLastWarningBodyCenterX = x+38+(width−86)*0.5`；`:1270-1280` 画用 `linesHeight=lines*spacing`、`bodyCenterX=centerX−5`；`ActorRenderOrderRules.cs:46-50`；`PlantZombieActors.cs:2786/2815` preview `arms rel=1`/battle 2。

| 组合 | 官方 WARNING_LAYOUT（800 与 1280 同值） | 本席 scratch（800a/1280a 同值，log 行） |
| --- | --- | --- |
| EN SUN | `m2_800:188` `rect=(193,146,413x308) yes=(224,374,163x46) no=(400,374,163x46) lines=3 maxLineWidth=307.00` | `:1034` same + block **72** bodyCx **394.5** `hSrc=308` |
| EN ROOF | `m2_800:199` same rect/buttons `lines=2 maxLineWidth=284.00` | `:1040` same + block **48** bodyCx **394.5** `hSrc=308` |
| CN SUN | （官方未单拍，scratch 补） | `:1201` `rect=(193,173,413x254) yes=(224,347,163x46) no=(400,347,163x46) lines=1 max=320 block=20 bodyCx=394.5` |
| CN ROOF | `m2_800:909` `rect=(193,173,413x254) yes=(224,347,163x46) no=(400,347,163x46) lines=1 maxLineWidth=192.00` | `:1207` same + block **20** bodyCx 394.5 |

- 1280×720-Wide：官方 `m2_1280\run.log:188/199/916` 与上表 EN/CN 数值逐字一致，scratch 1280a `:1034/:1040/:1201/:1207` 亦与 800a 同值 → 逻辑 rect 未受窗口宽度影响；另 `visible logical size 1066.667x600` 自检 PASS（WidescreenLayout Expand + 1.2×）。
- 像素实测（800 官方 fresh 截图 `runs\w5m3r18vis_m2_800\…04a…png` / `…04b…png`）：金色 ink 带 EN SUN body 3 行中心 **394.0/394.0/394.0**（旧 `runs\w5m3r17vis_m2_800\…04a…png`: 399.0/399.0/399.0），EN ROOF **394.0/394.0**（旧 399.0/398.5）→ 实际向左 5px；EN SUN 行带 y 旧 284/309/333 → 新 **275/300/324**（−9px，实现块 54→72），EN ROOF 旧 298/321 → 新 **289/312**（−9px，30→48）。这与 §2.1 源计算（EN SUN 源 baseline 142、ROOF 153；对应旧实现 150.5/162.5）一致。
- 1280 宽照片量测：EN SUN 三行 center 632.5/632.5/632.0、EN ROOF 633.0/632.5（期望 394.5×1.2+160=**633.4**；均 ≤1px 偏差由字体 ink 不对称所致）；CN SUN/ROOF body band 中心 630.5（1.2×392=470.4+160=630.4 与 800 的 392 一致）。目检 800 四组合 + 1280 EN ROOF/CN ROOF 图：框 413×308 EN、413×254 CN 都居中/贴齐，正文在标题下不压按钮，未溢出（max≤320<327）。

### 2.3 Bungee 预览层（R17-VIS-02）

本席 `W5Review18VisualProbe.R122BungeeTopRow` 真窗 5-2 seed2026121700（800a `:1356-1358` / 1280a 同行）：
- `previews=9 ordinary=8 topRowY54=1 topZ=[7] minOrd=7 formula=True`；`bungState row0/x950/y50/previewTrue/bungeeTrue`；所有 8 ordinary 仍 `5+clamp(Y/20,0,40)`。
- `rootZ=5 arms=1/True/True armsEff=6 minOrd=7`；`cord=-1/visTrue/relTrue/eff4 targetVisible=False shadowZ=4 shadowIndex=55 bungeeIndex=64 maxVisibleDescZ=6 desc=[Sprite=5,Body=5,BungeeArmsOverlay=6,BungeeCord=4]`。**R121 旧值 arms rel2→eff7=minOrd7（树序 64>56）→ 正是 R17-VIS-02；R122 后 6<7。**
- 其余 6 seed（`800a:2257`）：5-2 1701 minOrd7 topY54=False；5-2 1713 minOrd7 topY54=True；5-2 1707 minOrd8；5-1 1701 minOrd7 topY54=True；5-1 1702 minOrd7；5-1 1711 minOrd7 —— 所有 armsRel1/eff6、cordEff4、shadowIdx55<bungeeIdx(64/65)、maxDesc6。
- **BattleZ**：800a `:2463` 5-3 真 Battle `Spawn(Z_21,40,row2)` 后 `IsPreview=False rootZ=193/rowBand=193 armsZrel=2/visible=True/eff=195 cordZ=-1 phase=6 previewConst=1`；确认 `State.IsPreview` 条件只对 preview 生效，战斗 root/arms 未改。
- 源依据：`CutScene.cpp:181-189` Bungee 预览 `RENDER_LAYER_GROUND` (200000)、mRow=0，普通预览 LAWN (300000)；源排序 GROUND<LAWN → 整个 Bungee 必须严格低于所有普通预览。另源 `BungeeCord` 属同 actor 绘制顺序在 body 前（z−1），项目按树序放在 PreviewLayer 之后，不改 z 数值仍 shadow→cord 正确（观察）。

- 说明：本席另起过 5-2/5-1/5-3 各 40 seed 的追加兼容扫（`W5Review18PreviewScan`，每 seed 还枚举全部可见后代 z），该进程运行约 6.5 分钟仍未结束（远慢于前轮 88.5s 的同类扫），本轮为收敛**主动中止，未产出日志、不当作任何 PASS 证据**；上面的 7 seed 定向已在双窗真窗跑完，并行 DATA 席独立 5-2×14 / 5-1×8 seed 扫也报无冲突，仅作旁证。

### 2.4 R121 原版警告窗 / 吃食修回归（scratch 双窗）

- 警告窗皮肤：四组合均 `fonts` EN `DwarvenTodcraft24/DwarvenTodcraft15`、CN `cn36/cn15`；框架字段13片齐全（官方 R93 142 的 R121 check 检查 `dialog_topleft..dialog_header` 并 PASS）；`no dark modal dim`：800a `:1035/:1202` 两外部区域 luma `0.34→0.34`、`0.50→0.50`（四组合，1280 同）→ 无旧棕框/暗幕；RE-PICK 点新 rect 中心后 `key='' ui=Interactive phase=Chooser bank=6`（`en`/`cn` 均 PASS）。
- 吃食（同 review17 探针夹具、fresh 双窗，`800a` / `1280a` 同行号）：`R18NonButter` reached=227 hit=False pre `anim_laddereat` → 同 tick `anim_eat cursor0 blend20/True auto=False pending=False`（`:226`）；同 tick `ApplyButter` 后仍 20/True counter400（`:439`）；冻结 k1..k399 20→1→0、k400 解冻；`R18StaleBridge` 破盾 immediately consumed，新餐首 Attacking `anim_eat blend20 cursor0.345 eat0.015 pending=False` steps=727（`:659`）；`R18StaleSim` 直接 sim 绕 bridge 置 pending=True，同 tick 清格后下一 Step `Walking/EatingActiveFalse pendingFalse clip=anim_walk blend19`，新餐 532 步后 `anim_eat blend20 cursor.345 pending=False`（`:872`）。
- 官方 R105 双窗 108/0 的 R121 新断言（同 tick 破盾 + stale pending）也全 PASS；R93 142/0 的 R121 EN/CN warning/鼠标链全 PASS；无回归。

## 3. 新角度 / 已做 / 未做

- **本轮换的新方法**：① 对源 `WriteWordWrapped` 逐字符实现并用真实 fnt kerning 独立重算换行（非复用作者 `maxLineWidth` 断言）；② 截图金色 ink 带逐行 bbox 中心对比 review17 旧图，量出 −5px / −9px 与 1280 缩放坐标；③ 枚举 Bungee 全部 `IsVisibleInTree` CanvasItem 后代的有效 z（含中间节点 `Sprite`/`Body`）而非仅 arms；④ 真 Battle spawn Z_21 读 arms rel=2/root193；⑤ 5-2 seed2026121700 + 6 个前轮 hit/控制 seed 的新旧对照（含 5-1 旧 hit seeds 1701/1702/1711）。
- **未做/不冒称**：未跑 validate-data/golden/selftest/capability（视觉席范围，由 DATA 席另报）；未自然打完 20 波/奖励/存档；未跑 HD 贴图 / 全屏 / 1366 第三窗；`--mute` 未听感；未改 production/test/data、未 commit；4-1 前/W4 旧全量未重扫；磁力×Z22 Ladder 与 W5 finished replay 仍 deferred，未修未计 PASS/FAIL。
- **仓内改动**：仅新增本文件 `docs\INDEPENDENT_W5_M3_REVIEW18_VISUAL_R141.md`。所有 scratch/探针/日志/截图都在仓外 `work\w5-m3-review18-visual-r141` 与 `runs\w5m3r18vis_*`。

## 4. 最终判定

**PASS — W5-M3 第十八轮 视觉 / 坐标 / 宽屏席（审定 HEAD `c8440bb`，首通范围），新 FAIL = 0。** R17-VIS-01/DATA-01（EN ROOF 254→308@193,146、按钮 347→374、SUN block72、bodyCx−5）与 R17-VIS-02（Bungee preview arms eff6<ordinary min z7；shadow4/cord4 树序保持）R122 修复经独立双窗真窗/源码/像素量测确认成立；R121 警告窗与吃食修无回归；OBS 仅 ±0.5px 既有多年来 float 垂直居中（非本轮引入、不阻断）。