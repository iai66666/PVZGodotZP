
# W5-M3 第十八轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m3-review18-data`（只读数据 / 交互 / 预览席；未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review18`。
> 项目 `D:/all/项目/PVZGodotZP`；审定 HEAD=`c8440bb625caae6e80fef5efe390950a6897bd51`（`c8440bb`，R122 = 第17轮 FAIL 修；`13b9012` 为第17轮报告）。开工 `git status --short` 为空；本席未改 production/test/data、未 commit，仓内只新增本文件。
> 范围：只验 **5-3 / 5-2 / 5-1 边界 / R122 近期改动**，**首通**。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` `8.11 明确 deferred；W5-M3 磁力×Z22 Ladder 按 `8.12 defer 到 M4 前，均**不阻断 M3、不计 PASS/FAIL、未声称已修**。未重扫 4-1 之前或第四大关旧全量。
> 仓外证据根=`D:/all/项目/DSH工作区`（下文相对路径默认此根）；本轮 scratch=`work/w5-m3-review18-data-r141`；原版对照=`work/pvz_research/_src/PvZ-Portable/src`（下称「源」）。
> 已读/核对：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` 首通 / defer / 5-3 相关节；`docs/W5_M3_R122.md`、`R121.md`；`INDEPENDENT_W5_M3_REVIEW17_{DATA,MECH,VISUAL}_R141.md` 结论与相关节；`git show HEAD` 全部 7 文件 diff；源 `LawnDialog.cpp` 30-155/300-383、`Graphics.cpp` 839-1051、`CutScene.cpp` 120-330、`Dialog.cpp` 相关行、原版 EN `DwarvenTodcraft15/24` 字体描述；项目 fnt 度量与 `LevelScene.SeedChooser.cs` / `ActorRenderOrderRules.cs` / `PlantZombieActors.cs` / `ActorSceneBridge.cs` / `GroundShadowLayer.cs` 相关行。

## 0. 结论（先给 lead）

**PASS — W5-M3 第十八轮数据 / 交互 / 预览席（审定 HEAD `c8440bb`，首通范围）：未确认新的产品级 FAIL，新 FAIL = 0。**

- **R17-DATA-01 / R17-VIS-01（EN 警告框高度、正文中心 −5）已修且成立。** fresh 官方 R93 双窗与自写 scratch（fresh seed）都对上源公式：
  - EN SUN 3 行 block **72**；EN ROOF 2 行 block **48**；二者 dialog **413×308@(193,146)**、YES **224,374 163×46**、NO/Re-pick **400,374 163×46**；`_chooserLastWarningBodyCenterX = 394.5 = dialogCenter 399.5 − 5`。
  - CN ROOF 仍 **413×254@(193,173)**、YES/NO y347、`lines=1 block=20 bodyCx=394.5`。
  - 交互：旧 R121 的 YES 中心 (305.5,370) / NO 中心 (481.5,370) **不再命中**（警告保持、不确认）；新中心 (305.5,397)/(481.5,397) down 进入 WarningYes/WarningNo、up 生效；Re-pick 回 Chooser 同6未确认；再 Start 用新 YES 中心走完 SUN→ROOF→确认（ChooserSelected=6）。官方 142 项也全 PASS。
- **R17-VIS-02（Bungee 预览 arms 与顶行 ordinary z7 打平）已修且成立。** fresh 官方 R93 seed **2026121700**：previews=9、ordinary=8、`topRowY54=1`、`minOrdZ=7`、全部 ordinary 仍 `5+int(Y/20)`；Bungee `State.Row0/Y50`、root **5**、`BungeeArmsOverlay` visible rel **1** → eff **6 < 7**；`BungeeCord` rel −1 → **4**；`GroundShadowPreviewLayer` z4 index **55 < 64** 且无其它 z4 sibling；`BungeeTarget` preview 隐藏；State.Row/Y/hit 未变。自写 scratch + 新 seed 扫描（5-2×14、5-1×8）全部满足。
- **BattleZ 不变。** 自写 scratch 在 5-2 真 Battle spawn Z_21：目标选到 row2 后 `rootZ=193=RowBandZ.BungeeInitial(2)`、arms rel **2**、cord −1、`IsPreview=false`。fresh 官方 R49 双窗仍是 init root193 / arms195（差2）、Grabbing root250 / arms252、target254。
- **R121 原版警告窗 / 吃食修无回归。** fresh R105 双窗 108/0 中 `:687`/`:702`/`:713`（同 tick 破盾 blend20、stale pending 清、无黄油 immediate20→t1 19）全 PASS；fresh R93 142/0 中 R121 双窗警告（EN/CN 字体/按钮/命中）全 PASS。
- **fresh 官方六跑全绿**：R105 5-3 **108/0 ×2**；R93 5-2/选卡 **142/0 ×2**；R49 5-1 **144/0 ×2**（battle digest `9C054AD5209480E2` len1068 未变）；Core **1999/0/0**；独立 5-3 数据重算 **20/0**；capability current；隔离 validate-data exit0 **levels=50 crossIssues=0**；CoordinateGate/LevelIdGate PASS；`git diff --check HEAD` exit0。
- **2 条不计 FAIL 的 OBS**（详见 `5）：OBS-R18-DATA-01 = R122 实现用 float `*0.5f` 做正文垂直居中（源 `Draw` 是 C++ 整数除法），EN SUN baseline 287.5 vs 源 288、ROOF 299.5 vs 源299，**±0.5px**；OBS-R18-DATA-02 = PreviewLayer z4 装的是 ordinary preview 的阴影，Bungee 自身预览阴影 item（Row0/BungeeShadow）实际画在 `BungeeShadowRow_0` z−8（既有布局，R122 未改）；R122 的 shadow4 树序 pin 只证 ordinary 阴影层早于 Bungee/cord（本次实测成立，且无其它 z4 sibling）。
- **透明记录**：scratch 第一次 `w5r18d_800` = 28 pass / 4 fail，4 条全是本席新探针自己的断言错误（把 seed1700 ordinary 数写死10；扫描硬要求命中 y54 而 y55/57 已给 z7；battle 快照过滤要求 Bungee 仍在 row0，实际 PickTarget 已选 row2）；改断言后 `w5r18d_800b`/`w5r18d_1280` 均 **32/0**。非产品 FAIL，不计。

## 1. 本轮 fresh 实跑（本席自跑，不引用作者/前轮数字）

入口：`work/w5-m3-review18-data-r141/run-official.ps1` → `work/r142-chooser-rerun.ps1`（M3/M1）与 `work/r142-chooser-rerun-r13data.ps1`（M2，前轮同款去 CLI locale 覆盖的副本，R93 内含 CN profile 段；不加减任何断言）。全部 `--mute`；800 首跑内建 Debug solution build。scratch 入口 `work/w5-m3-review18-data-r141/run-scratch.ps1`（`scratchproj` 的 `src` 全量镜像主仓 HEAD，仅多本席自写 `W5Review18DataProbe.cs/.tscn`；主仓未动）。

| 检查 | 结果 | 证据（相对 `D:/all/项目/DSH工作区`）/ 大小 / SHA256 |
| --- | --- | --- |
| R105W5M3Probe 5-3 800×600 | exit0；**108 pass / 0 fail**；5 PNG；9.47s | `runs/w5r18data_r141_m3_800/run.log:717`；132943 B；`343F603585E5A895CA1659373BDEBADEFE70A5996FDBBBA873B8A313F3BEDD11` |
| R105W5M3Probe 5-3 1280×720-Wide | exit0；**108 / 0**；9.16s | `runs/w5r18data_r141_m3_1280/run.log:717`；132573 B；`EA6FF2E0B47E4075FDA5BD64F79D977397B3C8138AC8ACC470034E0104B24F90` |
| R93W5M2Probe 5-2 / 选卡 800×600 | exit0；**142 / 0**；24 PNG；45.58s | `runs/w5r18data_r141_m2_800/run.log:3318`；636870 B；`4D4061250E0370BA52D0F9214310AC8B6766AE00BDF9EF254AF8271187DF7B0C` |
| R93W5M2Probe 5-2 / 选卡 1280×720-Wide | exit0；**142 / 0**；47.79s | `runs/w5r18data_r141_m2_1280/run.log:3326`；637843 B；`CE1DBA4874720B06C80AEBF91AEE0FC3452B1DAF968EF3B0BB552567E386205E` |
| R49W5M1Probe 5-1 边界 800×600 | exit0；**144 / 0**；37 PNG；20.34s；digest `9C054AD5209480E2` len1068 | `runs/w5r18data_r141_m1_800/run.log:2414`（DIGEST :258）；430049 B；`742FDFC0305C96ECFA47EC248C1043078AA0F8B94317DB3F6362E340FE7DF7C1` |
| R49W5M1Probe 5-1 边界 1280×720-Wide | exit0；**144 / 0**；37 PNG；27.95s；同 digest | `runs/w5r18data_r141_m1_1280/run.log:2414`（DIGEST :258）；430062 B；`D3997A21087C01193D20C0D0F6ECEFE8618D94F59CAD496806F7C3BAE17AE744` |
| fresh solution build（800 首跑内） | exit0；0 errors | `runs/w5r18data_r141_m3_800/build.log`；84 B；`1F533DFD373FFC614E3A0C879F678930AB31E4B2C21DF14EFD5BD191BE14FC02` |
| Core 全量 `dotnet test tests/PVZGodotZP.Core.Tests/PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo` | exit0；**通过 1999 / 失败 0 / 跳过 0**；22s | `work/w5-m3-review18-data-r141/core-full-tests.out`；334 B；`119EBD06A54224608319455465A8CD95990891D9F40377A8608981B37FCFF40E` |
| 独立 5-3 数据重算（本席复制 review17 同源校验脚本，不改断言） | exit0；**good=20 bad=0**；1158 B | `work/w5-m3-review18-data-r141/dataaudit.out`；`D9ED53445A2773BF4D568DA005A48ED3E4D2E9FE19D5EBAC4BC5E5B6728BC15A` |
| capability `dotnet run --project tools/capabilities/CapabilityReport.csproj -- --check` | exit0；report is current | `work/w5-m3-review18-data-r141/capability-check.out`；70 B；`C38B88BC34FD2084D876A82CF9EC8EE6F69952106C08BBA9A4FAB8CAB36DF7DB` |
| 隔离 `--headless --validate-data`（APPDATA/LOCALAPPDATA/TEMP 全隔离，PVZ_STARTUP_ASSET_ROOT=startup_slice） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=11 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `work/w5-m3-review18-data-r141/validate-data.log`；13241 B；`9D6013109F1F66241EF6F28C353E326F4252A7FBD19F28A5B63BC189AE9F71C2` |
| CoordinateGate / LevelIdGate / `git diff --check HEAD` | PASS（205 files）/ PASS（185 files）/ exit0（空） | `work/w5-m3-review18-data-r141/{coordinategate.out,levelidgate.out,diffcheck.out}`（`8DBEC905…` / `76579964…` / 0 B） |
| 本席 scratch `W5Review18DataProbe` 800×600 | exit0；**32 pass / 0 fail**；4 PNG；29.54s | `work/w5-m3-review18-data-r141/runs/w5r18d_800b/run.log:3650`；879413 B；`1053C845E1166E8DBC9263BB3F51E8F06041A87EACE9E59328BF7C70A2AC5613` |
| 本席 scratch `W5Review18DataProbe` 1280×720-Wide | exit0；**32 pass / 0 fail**；31.24s | `work/w5-m3-review18-data-r141/runs/w5r18d_1280/run.log:3650`；874252 B；`962E94E74A12C7CF829DE4B3E39BD931162C67FB9CACB4ADA94C1B00412704F3` |
| 透明记录：首跑 scratch `w5r18d_800` | 28 pass / 4 fail（均本席断言 bug，见 `5/`0）；已作废不掩藏 | `work/w5-m3-review18-data-r141/runs/w5r18d_800/run.log`；879569 B；`C6BED73B7CAC0EA4409D887C34738EAA32C164257057C0ADD29F5C09DC38E7F0` |

**与 R122 文档公布截图的交叉核对**：fresh 官方 m2 800 的 `04a_start_sun_warning_modal` SHA `B3312FF925612FCD3E4EA2849C9A95FD0A58D3EAFC76F4640BAF40D5E13E5A25`、`04b_roof_after_sun_yes` `494E36AC15F62232CF6C4EDC0CF1DE9DD0CB97BE8904FBE26219D31C71A89771`、`22b_r122_seed2026121700_preview_toprow_bungee_layers` `DC7F5AA503F09A2DF4F112843A838B9452C5B647380368ACB6BE4FD17E10DB8D` 与 R122 文档所列 **800 前缀逐一相同**；1280 为 `E6BA0CD6BF29BAB2…` / `9A849125D9D97625…` / `7E2480B5EC5D93D0…` 也相同。本席 scratch 800b/1280 的 seed1700 预览截图 SHA 前缀同样 `DC7F5AA503F09A2D` / `7E2480B5EC5D93D0`。

## 2. R122-01 — EN LawnDialog 警告自动尺寸 + 正文中心 −5（源应然 / fresh 实然）

### 2.1 源公式（本次现场读）
- `LawnDialog.cpp:54` `mContentInsets=Insets(36,35,46,36)` → left36 top35 right46 bottom36；`:36` `DIALOG_HEADER_OFFSET=45`；`:123-152` CalcSize；`Dialog.cpp:102` `mButtonHeight=24`（LawnDialog ctor :38-39 传 null 组件图）；`Dialog.cpp:65` `mSpaceAfterHeader=10`。
- header：`-GetAscentPadding()+GetHeight()+10` = 0+36+10=46（DwarvenTodcraft24 fnt lineHeight36/base27；原版 asset-pipeline txt：Ascent27 / AscentPadding0 / 无 LayerSetHeight → mHeight=mDefaultHeight=36）。
- body：`GetWordWrappedHeight(&g, aBasicWidth, mDialogLines, lineSpacing) + 30`；`Graphics.cpp:1029` return `aYOffset + descent − lineSpacing`，起点 `ascent − ascentPadding`（`:863`）→ **`(n−1)*lineSpacing + height − ascentPadding`**。DwarvenTodcraft15：lineSpacing24、height24、ascent18、ascentPadding0 → **n*24**。
- 最小高 254=97+112+45；≥254 时按 54 向上取整（`LawnDialog.cpp:140-152`）。raw = 35+36+45 + 46 + (block+30) + 24。
- body rect：`LawnDialog.cpp:370-371` `aLinesAreaWidth=w−36−46−4=327`、`aRect.x=0+36+2=38` → center = 38 + 327/2 = 201.5（相对）；dialog center=206.5 → **dialogCenter −5**；`Dialog.cpp:63` `mTextAlign=0` → `Graphics.cpp:757-759` `theRect.mX + (theWidth − textWidth)/2` 居中 → 绝对 **394.5**。标题仍 `WriteCenteredLine` 于 dialog center。

| 场景 | n | 源 block | raw | CalcSize 高 | dialog | YES | NO / Re-pick |
| --- | ---: | ---: | ---: | ---: | --- | --- | --- |
| EN SUN（无日/无盆第1条） | 3 | **72** | 288 | 288→+20=**308** | (193,146) 413×308 | (224,374) 163×46 | (400,374) 163×46 |
| EN ROOF（YES 后第2条） | 2 | **48** | 264 | 264→+44=**308** | (193,146) 413×308 | (224,374) 163×46 | (400,374) 163×46 |
| CN ROOF（仅回归） | 1 | 20（项目 cn15 lineHeight20） | 241 | clamp **254** | (193,173) 413×254 | (224,347) 163×46 | (400,347) 163×46 |

CN 说明：项目 fnt `cn36` lineHeight41/base32、`cn15` 20/16；raw=116+(41+10)+(20+30)+24=241→clamp254。CN 字体度量是项目移植自带，**不是 PvZ-Portable 原版源**（源无 CN 字体），本席只证 CN 维持既有 254/20/394.5 与官方 pin，不主张独立 CN 原版。

### 2.2 fresh 官方双窗实测
- 800 `run.log:188` `WARNING_LAYOUT rect=(193,146,413x308) yes=(224,374,163x46) no=(400,374,163x46) lines=3 maxLineWidth=307.00 … body=DwarvenTodcraft15`；`:194` 的 R121 check 含 `block=72 bodyCx=394.5 cxOk=True` → PASS。
- 800 `:199` `rect=(193,146,413x308) yes=(224,374,163x46) no=(400,374,163x46) lines=2 maxLineWidth=284.00`；`:203` R122 check `lines=2 block=48 bodyCx=394.5/dialogCx−5=394.5 … sunBlock=72 sunBodyCx=394.5` → PASS。
- 1280 `:188`、`:199`、`:194`、`:203` 数值与 800 **逐项相同**（同一 BOARD 800×600 逻辑坐标；`:2262` 的 preview 行为对应 800 `:2254`）。
- CN 800 `:909` `rect=(193,173,413x254) yes=(224,347,163x46) no=(400,347,163x46) lines=1 maxLineWidth=192.00 fonts title=cn36 body=cn15`；`:913` `block=20 bodyCx=394.5 cxOk=True` → PASS（1280 `:916/913` 同）。
- 这些数值与本席 `2.1` 的独立源重算完全一致；R17 的 254@y173 / y347 已消失。

### 2.3 本席 scratch：fresh seed 2026121801（5-2，真窗，真 pointer 函数）
- 真 pointer 选 `PEASHOOTER,WALL_NUT,CABBAGE_PULT,SNOW_PEA,CHERRY_BOMB,SQUASH` 6 张（无日/无盆）→ Start：SUN warning，queue2。
- probe 运行时直接读项目 fnt 度量（`ReadFnt`，非依赖实现里的字段）：`DwarvenTodcraft15 lineHeight24/base18`、`DwarvenTodcraft24 lineHeight36/base27`；用源公式重算并断言等于实现。
- 800b `:174` `SUN_EN … lines=3 block=72 srcBlock=72 bodyCx=394.5 dialog=(193,146) (413,308) yes=(224,374)(163,46) no=(400,374)(163,46) …`（:175 PASS）；`:186` `ROOF_EN … lines=2 block=48 srcBlock=48 …`（:187 PASS）。1280 `:174/:186` 相同。
- **交互命中**：旧 SUN YES 中心 `(305.5,370)` 在新 rect 外 → down 后 `pressed=None`、警告不动；up 后仍 SUN index0。新 SUN YES 中心 `(305.5,397)` down→`pressed=WarningYes`，up→ROOF index1/2；ROOF 旧 NO 中心 `(481.5,370)` down/up 均不触发（仍 ROOF、同6），新 NO 中心 `(481.5,397)` down→`WarningNo`，up→警告清、Interactive/Chooser/同6/未确认；再 Start→SUN→新 YES→ROOF→新 YES（中心 y397）→确认（phase LawnLay、ChooserSelected==6==selection）。（800b `:178-211` 全 PASS；1280 同）
- 这补齐了官方 R93 之外对“旧 rect 不再接受、新 rect 的 YES 与 NO 两端、确认 final”的真 pointer 检查。

## 3. R122-02 — Bungee 预览 z：root5 + 预览专属 arms(+1)=6 < ordinary 最小7

### 3.1 源应然与 7 的下界
- `CutScene.cpp:181` 普通预览先得 `RENDER_LAYER_LAWN` row-offset；`:183-189` Bungee 预览被改写为 `RENDER_LAYER_GROUND`、`mRow=0`、`mPosX=gridX*50+950`、`mPosY=50` → 整组必须在所有普通预览下面。
- 普通预览最终 Y：`PlaceAZombie` `:142` `gridY*90+70`，奇数 `gridX` 再 `+30`（:143-146）；roof `:153-157` `−=(gridY*2 − gridX*7 + 30)`；else `:176-180` `+Rand(15)`（0..14）→ **`Y = gridY*88 + 40 + odd*30 + gridX*7 + jitter`**。
- roof 禁 `(x0,y0)`（`:239-242`）、`gridX==4 && gridY==0` 禁（`:219-225`）。`gridY=0` 可放 x=1,2,3 → 77,54,91（+0..14）；**全局最小 = x2,y0 → 54..68 → 5+int(54/20)=7**。`gridY≥1` 最小 x0 → 128；row4 的 no-Y-jitter 分支（:172-175）Y≥392，均不影响下界。故 ordinary 最小可能 z = **7**，arms eff **6** 严格小于它（不是只对一个 seed）。
- 项目 `ActorRenderOrderRules.cs:46-50`：`PreviewBungeeRootZIndex=5`、`PreviewBungeeArmsRelativeZIndex=1`、`PreviewZIndexFor` 普通 `5+clamp(Y/20,0,40)`；`PlantZombieActors.cs:2783-2815` 仅 `State.IsPreview` 时 arms relative=1，否则 2。

### 3.2 fresh 官方 + 独立 scratch
- 官方 800 `run.log:2254`（1280 `:2262`）PASS 原文：`previews=9 ordinary=8 topRowY54=1 topZ=[7] minOrd=7 formula=True bungeeRow=0 y=50 rootZ=5 armsRel=1 armsVisible=True armsEff=6 cordRel=-1 cordVisible=True cordEff=4 shadowZ=4 shadowIndex=55 bungeeIndex=64 shadowTree=True`。
- 本席 scratch 800b `:414-416`：`previews=9 ordinary=8 topRowY54=1 minOrdZ=7 … zs=[ZOMBIE:7@54,BUCKETHEAD_ZOMBIE:9@96,ZOMBIE:13@179,CONEHEAD_ZOMBIE:20@310,ZOMBIE:23@366,ZOMBIE:24@392,POLE_VAULTING_ZOMBIE:25@406,ZOMBIE:27@443]`；`root=5 armsRel=1 armsEff=6 cordRel=-1 cordEff=4 minOrdZ=7 shadowZ=4 shadowIdx=55 bungeeIdx=64 shadowTree=True targetHidden=True`；1280 `:414-416` 相同。`BungeeTarget` 在 preview 隐藏（PlantZombieActors.cs:2826）。
- 独立新 seed 扫描（本席未复用前轮 seed）：5-2 `2026121850 + 29*i, i=0..13`（14 seeds）→ bad=0，`minY=55 minZ=7`；5-1 `2026121880 + 37*i, i=0..7`（8 seeds）→ bad=0，`minY=57 minZ=7`；每 seed 都断言 ordinary 公式、minZ≥7、root5、armsRel1、6<minZ、shadow 树序、cord4。这两组 `at54Seeds=0` 但 minY55/57 仍给 z7（`5+int(55/20)=7`），说明 z7 的低端在 fresh seed 也实际出现；y54 的精确顶行另由 seed1700 覆盖。
- **shadow4/cord4 序**：实测 `shadowIndex=55 < bungeeIndex=64`、`shadowQ.ZIndex=4`、父相同、无其它 z4 sibling（probe 枚举 EntityLayer 直接 child 结果 `[]`）→ cord eff4 在树序上晚于 PreviewLayer 的 ordinary 预览阴影，画在其上；root5/body 也高于 shadow4。R122 的 `shadowTree=True` 成立。
- **BattleZ 不变**：本席 scratch 在 5-2 真 Battle 用 `SpawnZombieAtForTest("Z_21",600,0)` → 快照存活 `Z_21#31@row2`（bungee `PickTarget` 目标选到 row2）；node `IsPreview=false`、`rootZ=193`=`RowBandZ.BungeeInitial(2)`、`armsRel=2 armsVis=True cordRel=-1`（800b `:271` PASS；1280 同）。官方 fresh R49 800 `:369` `initRootZ=193 initArmsAbs=195 …`（差2）、`:366` Grabbing `root250/target254`、`:378` `iceZ=197 > BungeeInitialHit196 > ARMS195 > root193`；1280 同。结论：R122 的 preview-only −1 没有改到 battle +2。

## 4. R121 / 5-3 数据 / route / Butter / Ladder 回归（fresh 官方）

- **5-3 数据**（fresh M3 800 `:16-20`，1280 同）：`schema=3 cap=True index=43 terrain=roof/5 pool=35`；pool=5-2 pool34+KERNEL_PULT、无 COFFEE_BEAN、reward COFFEE_BEAN/next5-4；allowed `[ZOMBIE,CONEHEAD_ZOMBIE,LADDER_ZOMBIE]`；20 waves flags `[9,19]`；LADDER intro 恰 `[10,19]`；intro 8380/5kf/PLAYERS_ROOF/street3types/capacity10/noDave；music grazetheroof；background5/slots6/pots15。本席独立重算 `dataaudit.out` **good=20 bad=0**（逐波按源 Board.cpp:677-755 重算 20 波）。
- **route**：`:20` `impl5=[5-1,5-2,5-3] impl54=False`，5-4..5-9 仍不 routable，5-10 cap false；capability report current（`capability-check.out`）。
- **Butter/KERNEL**：fresh M3 108/0 含 `:21-28`（P_35 实现、KERNEL/BUTTER 数据、ButterSplat、ApplyButter CanBeFrozen、DropHead 清 butter、冻结/死亡清等）。未发现回归。
- **R121 吃食**（fresh M3 800 `:687/:702/:713`，1280 同）：`:687` 稳态吃 SUNFLOWER 同 tick 破盾 500 → `anim_eat cursor0 blend20 active pendingfalse`，同 tick 黄油仍 20，冻结 k1=19A…k20=0、k400 解冻；`:702` stale pending：直接 sim 破盾 → 整格清 → 下一 Step pending false / Walking → 新餐 A0 **20**（非19）、A1=19；`:713` 无黄油 immediate：同 tick `anim_eat cursor0 blend20`、t1 19 cursor.345 eat.015、t2 18、speed 不变。
- **Ladder**：fresh M3 108/0 含 `:474-716` 的 Z_22 携带/PLACING/爬/斜坡/梯子目标门/梯子清格/HeadDropped/chill/butter/IceTrap 各链（R105 probe 全部仍 PASS）；本席未另写 ladder scratch（前轮已逐状态审过；本轮 R122 未改 Ladder/Butter 生产代码）。
- **R121 原版警告窗/按钮/键盘**：fresh R93 142/0 的 `:194/:203/:913/:2254` 及旧 R96-100 键盘/pointer/audio pins 全 PASS（CN 段亦跑）；R49 fresh 144/0 ×2 与 digest 未变。未发现回归。

## 5. OBS / 透明记录 / 边界

- **OBS-R18-DATA-01（±0.5px，亚像素，不计 FAIL）**：`LevelScene.SeedChooser.cs:1272-1274` `linesHeight=count*spacing`（R122 已与源块高一致），但垂直居中仍用 float `linesAreaHeight − linesHeight) * 0.5f`；源 `LawnDialog.cpp:380` 是 C++ 整数除法 `(aLinesAreaHeight − aLinesHeight) / 2`（向零截断）。EN：`areaH=308−36−24−126−55=67`；SUN 67−72=−5 → 源 −2，实现 −2.5 ⇒ baseline 源 **288** / 实 **287.5**（Δ−0.5）；ROOF 67−48=19 → 源 9，实现 9.5 ⇒ 源 **299** / 实 **299.5**（Δ+0.5）。CN ROOF 20 行亦同量级。数值取自 800b `:177/:189` 与 R122 源式；仅基线半像素、按钮/框/命中不受影响。按 REVIEW2 先例（0.525/0.55px OBS），不独计 FAIL；建议顺手改 `(int)((areaH−linesHeight)/2f)` 或 `Mathf.Truncate` 更贴近源，交 VISUAL 席裁定。
- **OBS-R18-DATA-02（既有布局，非 R122 引入，未计 FAIL）**：本席读 `GroundShadowLayer.cs:226-235` 并调 `GroundShadowLayer.Source()`：preview Bungee 的 `BungeeShadow` item 存在 1 条、`Row=0`（Bungee State.Row=0），因 `if (item.BungeeShadow) continue` 不进 `PreviewLayer`，实际由 `BungeeShadowRow_0` 绘制（z=`RowBandZ.BungeeShadow(0)=−8`），而 `GroundShadowPreviewLayer` z4 只画 row−2 的 ordinary preview 阴影。因此 R122 pin 的 `shadowQ` 是共享 PreviewLayer（ordinary 阴影），不是 Bungee 自身阴影；两者都低于 Bungee/cord（−8 < 4 < 5），不影响 arms 6<7 的结论。此项是 R56/R108 既有布局，R122 未改，本席未据此判新 FAIL，仅请 lead/VISUAL 知悉。
- **探针透明记录**：初跑 `w5r18d_800` 4 条 FAIL 均为本席断言错误：① seed1700 把 ordinary 数量硬编码官方另一 seed 的 10（实际 8）；② 扫描将 `hits54>0` 当必要条件（`minY=55/57` 仍给 `minZ=7`，下界由 `3.1` 的原版公式给）；③④ battle 快照过滤要求 Bungee 仍 row0，实际 `PickTarget` 已选 row2。修正后 800b/1280 32/0。另 800b 日志 detail 里 `expectedRoot=-7` 是未随修正更新的静态标签，真实断言用 `RowBandZ.BungeeInitial(node.State.Row)=193`（`rootZ=193` 已打印）。
- **未做 / 不冒称 PASS**：未跑 1-1 `selftest`、`save_golden`（作者 R122 所记 239/0 与 30/0 非本席 fresh 证据）；未做完整自然 20 波通关/奖励/存档；未单独跑 CN 的 scratch（官方 R93 CN 段已走）；所有 Godot `--mute`，未听感/录波；未重扫 4-1 之前或第四大关旧全量；只读未改主仓 production/test/data、未 commit。

## 6. 最终判定

**PASS — W5-M3 第十八轮 数据 / 交互 / 预览席（审定 HEAD `c8440bb`，首通范围）：新 FAIL = 0（OBS 2 条不计 FAIL）。**

依据：R122 的 EN 警告源高度（SUN block72、ROOF block48、dialog 413×308@193,146、YES/NO y374 163×46、bodyCx 394.5=dialogCx−5）与真相位命中（旧 370 不接受、新 397 YES/NO 均生效）已在 fresh 双窗官方 142/0 与自写 scratch 双窗 32/0 双重证实；Bungee 预览 root5+arms1=6 严格 < ordinary 理论/实测最小 z7（seed1700 顶行 y54；本席另扫 22 个 fresh seed 全部成立），shadow4/cord4 树序及无其它 z4 sibling 成立，Battle arms 仍 +2；R121 吃食/警告回归全绿；5-3 数据独立重算 20/0、route 只 5-1..5-3、fresh M3 108/0 ×2、Core 1999/0、validate-data crossIssues=0、capability current、两静态门禁 PASS。deferred 项未计 PASS/FAIL。
