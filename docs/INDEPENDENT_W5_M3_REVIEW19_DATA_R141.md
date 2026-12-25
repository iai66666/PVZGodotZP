# W5-M3 第十九轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m3-review19-data`（只读数据 / 交互 / 预览席；未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review19`。
> 项目 `D:/all/项目/PVZGodotZP`；审定 HEAD=`aeb8842a648c98d7da50681a66589386638450c5`（`aeb8842` 是第18轮三席 PASS 的 docs-only 提交；代码仍为 `c8440bb`，R122）。开工 `git status --short` 为空；本席未改 production/test/data、未 commit，仓内只新增本文件。
> 范围：只验 **5-3 / 5-2 / 5-1 边界 / R122 近期改动**，**首通**。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8.11、W5-M3 磁力 × Z22 Ladder 按 §8.12 继续 deferred，均**不阻断 M3、不计 PASS/FAIL、未声称已修**。未重扫 4-1 之前或第四大关旧全量。
> 仓外证据根=`D:/all/项目/DSH工作区`（下文相对路径默认此根）；本轮 scratch=`work/w5-m3-review19-data-r141`；原版对照=`work/pvz_research/_src/PvZ-Portable/src`（下称「源」）。
> 已读/核对：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` §0–§2、§8.11/§8.12（316–317 行）；`docs/W5_M3_R121.md`、`docs/W5_M3_R122.md` 全文；`docs/W5_M3_R105..R120.md` 的 git log --stat 与提交摘要（未逐篇全文）；`docs/INDEPENDENT_W5_M3_REVIEW18_DATA_R141.md` 全文、`REVIEW17_DATA` 的源式/结论节、`REVIEW1..18_DATA` 的最终判定行；`git show c8440bb` 的 R122 实现 diff；源 `CutScene.cpp:130-330`、`LawnDialog.cpp:30-155/300-383`、`SeedChooserScreen.cpp:530-700`、`Graphics.cpp:839-1051`、`ImageFont.cpp:1345-1425`、`Common.h:218-236`；项目 `LevelScene.SeedChooser.cs:1036-1320`、`SeedChooserAdvisor.cs`、`ActorRenderOrderRules.cs:34-50`、`MenuFont.cs:138-173`、`ActorSceneBridge.cs:380-392`、`PlantZombieActors.cs:2750-2835`、项目 fnt `DwarvenTodcraft15/24` 的 common/char/kerning 行。

## 0. 结论（先给 lead）

**PASS — W5-M3 第十九轮 数据 / 交互 / 预览席（审定 HEAD `aeb8842`，代码 c8440bb，首通范围）：未确认新的产品级 FAIL，新 FAIL = 0。**

- **fresh 官方六跑全绿**：R105W5M3Probe 5-3 **108/0 ×2**；R93W5M2Probe 5-2/选卡 **142/0 ×2**；R49W5M1Probe 5-1 **144/0 ×2**（digest `9C054AD5209480E2` len1068 两窗同）。Core **1999/0/0**；独立 5-3 数据重算 **20/0**；隔离 validate-data exit0 `levels=50 crossIssues=0`；capability current；CoordinateGate/LevelIdGate PASS；`git diff --check HEAD` exit0。
- **R122 的 EN 警告几何 / Bungee 预览 z 在 fresh 官方 pins 全过**（M2 800 `run.log:188/199`、1280 同值）：EN SUN 3行 block72 / ROOF 2行 block48，dialog `(193,146) 413×308`，YES `(224,374) 163×46`，NO `(400,374) 163×46`，`bodyCx=394.5=dialogCx−5`；fresh 5-2 seed2026121984 顶行 ordinary y54 **z7**，Bungee root5 + arms rel1，整棵可见子树复合最大 **6** < ordinary 的复合最小 **7**。
- **本席新角度 scratch 双窗 26/0**（`w5r19d_800b` / `w5r19d_1280` 数值逐项相同，除 tag/wide 行）：
  1. **5-1 fresh 选卡只出 SUN 警告并直接确认**：5-1 首通 roster 33 张无 FLOWER_POT（源 `HasSeedType(FLOWER_POT)==false` ⇒ ROOF 检查不触发）。真实 pointer 选 6 无日无盆 → queue=**1**；按新几何 YES 中心 `(305.5,397)` → 不经 ROOF、直接 `LawnLay`、`ChooserSelected=6`；继续进真 Battle `RoofFlowerPotsPlaced=25`（5列）、`WaveCount=10`。
  2. **5-3 三种警告分支 + 真引擎键盘**：SUNFLOWER 无盆 → 只有 ROOF（queue1，308/y374），真 `InputEventKey Y` 直接确认；FLOWER_POT 无日 → 只有 SUN（queue1），真 `Space` 直接确认；无日无盆 → `Enter` 走 SUN(0/2)→ROOF(1/2 仍未确认)→确认。5-3 roster 35 含 FLOWER_POT+KERNEL_PULT、不含 COFFEE_BEAN。
  3. **逐行源对账（新方法）**：用项目 `MenuFont` 的 glyph advance / kerning 在 C# 里复刻源 `Graphics::WriteWordWrapped`，与真实 `_chooserWarningLines` **逐字逐行全等**：SUN = `You haven't chosen any sun`(243) / `producing plants, are you sure you`(307) / `want to continue?`(161)；ROOF = `Are you sure want to play this`(284) / `level without flower pots?`(238)。字体 cover 全部字符；block 72/48 与源式 `(n−1)*24+24` 相等。
  4. **preview 复合子树 z + fresh seeds**：5-2 10 seed（`2026121910+37i`）、5-1 6 seed（`2026121940+41i`）、5-3 4 seed（`2026121970+43i`）全部通过；5-2/5-1 每 seed 均 Bungee root5、arms rel1、可见子树最大6 < 所有 ordinary 可见层最小≥7，cord rel−1、shadow4 树序更早；5-3 无 Bungee 预览、每 seed 有真 `LADDER_ZOMBIE`（1 只）且 ordinary 公式/minRoot≥7/subtree≥root。
- **OBS（不计 FAIL）**：`OBS-R19-DATA-01` 源 `LawnDialog::Draw` 的整数除法 vs 实现 float `*0.5f`（承 R18-DATA-01）——本席新 scratch 再次量得 SUN baseline **287.5 vs 源288（Δ−0.5）**、ROOF **299.5 vs 源299（Δ+0.5）**；ROOF 两行文字中心各 +0.5px，SUN 三行 0。见 §6（OBS-R19-DATA-01）。
- **透明记录**：scratch 第一次 `w5r19d_800` = **25 pass / 1 fail**，唯一 FAIL 是本席探针自己的断言 bug（把 LADDER 预览的 `LegacyId` 写成 `Z_22`；实际是 `LADDER_ZOMBIE`，日志 `zs=[...,LADDER_ZOMBIE:22@344,...]`、`rosterLadder=0`）。改成 `Contains("LADDER")` 后 `w5r19d_800b`/`w5r19d_1280` 均 **26/0**。非产品 FAIL，不计。

## 1. 本轮 fresh 实跑（本席自跑，不引用作者/前轮数字）

入口：`work/w5-m3-review19-data-r141/run-official.ps1` → `work/r142-chooser-rerun.ps1`（M3/M1）与 `work/r142-chooser-rerun-r13data.ps1`（M2，前轮同款去 CLI locale 覆盖的副本；不加减任何断言）。全部 `--mute`；800 首跑内建 Debug solution build。scratch 入口 `work/w5-m3-review19-data-r141/run-scratch.ps1`（`scratchproj/src` 与主仓 HEAD 逐文件 SHA 比较：手写 `.cs` 源文件全同；差异只有生成的 `Core/obj/...AssemblyInfo.cs` 与 `bin/obj` 构建产物，另缺一个 Core obj sourcelink；仅新增 `src/Dev/W5Review19DataProbe.cs/.tscn`；`assets_local` 为指向主仓的 junction；主仓未动）。

| 检查 | 结果 | 证据（相对 `D:/all/项目/DSH工作区`）/ 大小 / SHA256 |
| --- | --- | --- |
| R105W5M3Probe 5-3 800×600 | exit0；**108 / 0**；5 PNG；9.58s | `runs/w5r19data_r141_m3_800/run.log:717`；132577 B；`DDF54DBA4265F1FCED99E5DB63605423F3E75EC3D34F4CE554B4DEDA7F9931F9` |
| R105W5M3Probe 5-3 1280×720-Wide | exit0；**108 / 0**；9.48s | `runs/w5r19data_r141_m3_1280/run.log:717`；132573 B；`E987C5FFC5FD740FED20F4D14CE2DF10FD7B52F83EA8CF8ED49326A0AD49F617` |
| R93W5M2Probe 5-2 / 选卡 800×600 | exit0；**142 / 0**；63.06s | `runs/w5r19data_r141_m2_800/run.log:3318`；636870 B；`8CBEF3F0114EE89ACC78D565AC608A0DB355DAF3703839E070B8873C4394BA92` |
| R93W5M2Probe 5-2 / 选卡 1280×720-Wide | exit0；**142 / 0**；46.62s | `runs/w5r19data_r141_m2_1280/run.log:3326`；637843 B；`F3DED3E305F990A687EBA70EFAD9636AA659885A78607D6AE222095A013671BA` |
| R49W5M1Probe 5-1 边界 800×600 | exit0；**144 / 0**；19.69s；digest `9C054AD5209480E2` len1068 | `runs/w5r19data_r141_m1_800/run.log:2414`（DIGEST :258/:537）；430232 B；`CE8AF46C8DA870122120FB6377E27B71F8BFF880EFDE01CCBFEF5F948A8134D0` |
| R49W5M1Probe 5-1 边界 1280×720-Wide | exit0；**144 / 0**；26.26s；同 digest | `runs/w5r19data_r141_m1_1280/run.log:2414`；430062 B；`9C6EA65C0BCE2E45FA9CEA60C5735240DAFA91FE34CF31FA464DB34F827D90EB` |
| fresh solution build（M3 800 首跑内） | exit0 | `runs/w5r19data_r141_m3_800/build.log`；84 B |
| Core 全量 `dotnet test tests/PVZGodotZP.Core.Tests/PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo` | exit0；**通过 1999 / 失败 0 / 跳过 0**；16s | `work/w5-m3-review19-data-r141/core-full-tests.out`；334 B；`EC4D672E4F127B3E90B67B28CD33AFC7E075384332A4B98B51A29483EA54AA2E` |
| 独立 5-3 数据重算（复制 review18 同源校验脚本，不改断言） | exit0；**good=20 bad=0** | `work/w5-m3-review19-data-r141/dataaudit.out`；1158 B；`D9ED53445A2773BF4D568DA005A48ED3E4D2E9FE19D5EBAC4BC5E5B6728BC15A` |
| capability `dotnet run --project tools/capabilities/CapabilityReport.csproj -- --check` | exit0；report is current | `work/w5-m3-review19-data-r141/capability-check.out`；70 B；`C38B88BC34FD2084D876A82CF9EC8EE6F69952106C08BBA9A4FAB8CAB36DF7DB` |
| 隔离 `--headless --validate-data`（APPDATA/LOCALAPPDATA/TEMP 全隔离，PVZ_STARTUP_ASSET_ROOT=startup_slice） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=11 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `work/w5-m3-review19-data-r141/validate-data.log`；13241 B；`9D6013109F1F66241EF6F28C353E326F4252A7FBD19F28A5B63BC189AE9F71C2` |
| CoordinateGate / LevelIdGate / `git diff --check HEAD` | PASS（205 files）/ PASS（185 files）/ exit0（空） | `work/w5-m3-review19-data-r141/{coordinategate.out,levelidgate.out,diffcheck.out}`（`8DBEC905…` / `76579964…` / 0 B） |
| 本席 scratch `W5Review19DataProbe` 800×600 | exit0；**26 pass / 0 fail**；4 PNG；29.33s | `work/w5-m3-review19-data-r141/runs/w5r19d_800b/run.log:3700`；888848 B；`85096B24B5F963B5CAE6BDA5B278D4AB87175BC687E43FFC21413BBA8E281A6C` |
| 本席 scratch `W5Review19DataProbe` 1280×720-Wide | exit0；**26 pass / 0 fail**；27.85s | `work/w5-m3-review19-data-r141/runs/w5r19d_1280/run.log:3700`；889102 B；`25CD6693714C4EB2D08E242832AE218305201A1764076C6B71CB7ADB46323ADE` |
| 透明记录：首跑 scratch `w5r19d_800` | 25 pass / 1 fail（本席断言 bug，见 §0/§6）；已作废不掩藏 | `work/w5-m3-review19-data-r141/runs/w5r19d_800/run.log`；889874 B；`4C388A8B94CFDC225F1C6AF77B371698473F8F5A865CC86E78A5F8FAE92159F8` |

`w5r19d_800b` 与 `w5r19d_1280` 去掉 tag/截图路径/`visible size` 后，48 条 `R19D` 输出逐项相同（仅 SUMMARY 的 wide/tag 不同）。

## 2. 新角度 A — 5-1 fresh 选卡：只 SUN 警告、直接确认、25 盆 10 波（R122 泛型布局 + 数据 gate）

**源应然**（`SeedChooserScreen.cpp:627-662`，本轮现场读）：SUN 检查对任何非 LastStand 模式生效；ROOF 检查是 `mBoard->StageHasRoof() && !PickedPlantType(SEED_FLOWERPOT) && mApp->HasSeedType(SEED_FLOWERPOT)`。5-1 首通 `HasSeedType(FLOWER_POT)` 尚为 false（FLOWER_POT 是 5-1 通关奖励），所以无论选不选盆，5-1 都**不会**弹 ROOF 警告；选 6 张无日卡只弹 SUN，YES 后直接 CloseSeedChooser。

**fresh 实测**（`w5r19d_800b` `:169-260`，1280 同）：profile Level41/maxSeedIndex32，seed **2026121901**：
- `:169` `phase=Chooser ui=Interactive pool=33 roster=33 hasPot=False hasKernel=False`（`CABBAGE_PULT` 在，无 FLOWER_POT/KERNEL_PULT/COFFEE_BEAN）。
- `:176` 真实 pointer `HandleChooserPointerDown` 选 `PEASHOOTER,WALL_NUT,CABBAGE_PULT,SNOW_PEA,CHERRY_BOMB,SQUASH`，bank6/6。
- `:180` 真实 pointer 点 Start → `key=SEED_CHOOSER_SUN_WARNING queue=1 idx=0 phase=Chooser ui=Interactive`、`ChooserSelected=0`、msg 为官方 SUN 文本；**queue=1 证明 5-1 不把 ROOF 加入队列**（与源 HasSeedType 门一致）。
- `:182-184` 逐行源 wrap（见 §3）：3 行 `[243,307,161]`；`block=72`；`dialog=(193,146,413,308)`；`yes=(224,374,163x46)`；`no=(400,374,163x46)`；`bodyCx=394.5`；fonts `DwarvenTodcraft24/15`（`f15=24/18 f24=36/27`、`covers=True`）。
- `:192` YES 中心 `(305.5,397)` down → `pressed=WarningYes`；up → `key=''`、`phase=LawnLay`、`ChooserSelected=6==selection`；**中间没有 ROOF 警告**。
- `:260` 继续（`AdvanceChooser(120)` + 逐 tick 直到 Battle，guard=413）→ `phase=Battle pots=25 waves=10`。25=`5列×5行` 预置花盆，10=5-1 首通波数，和 `5-1.json`/`WORLD5_SCOPE` §2 一致。

这一条在官方 R49（144/0）之外补了“5-1 的警告队列实际由真实 pointer 触发并确认”的路径；此前 R93 只覆盖 5-2 的 SUN→ROOF。未发现新 FAIL。

## 3. 新角度 B — 5-3 选卡警告三分支 + 真引擎键盘（同源判定，不是只测 5-2）

**fresh 实测**（`w5r19d_800b` `:402-751`，1280 同；profile Level43/maxSeedIndex34，seed **2026121902**）：
- `:402` `pool=35 roster=35 pot=True kernel=True coffee=False`（5-3 首通池=5-2 池+KERNEL_PULT，COFFEE_BEAN 是奖励不可选）。
- **B1 只 ROOF**（选 `SUNFLOWER,WALL_NUT,CABBAGE_PULT,SNOW_PEA,CHERRY_BOMB,SQUASH`）：`:412` `key=SEED_CHOOSER_ROOF_WARNING queue=1 idx=0`（SUN 检查因 SUNFLOWER 通过）；`:414-415` 逐行源 wrap 2 行 `[284,238]`、`block=48`、dialog 413×308@(193,146)、y374；`:424` 真引擎 `Input.ParseInputEvent(Y)`（经 `_UnhandledKeyInput` → `HandleChooserWarningKey`）→ warning 清、`phase=LawnLay`、`ChooserSelected=6`。
- **B2 只 SUN**（选 `PEASHOOTER,WALL_NUT,CABBAGE_PULT,SNOW_PEA,CHERRY_BOMB,FLOWER_POT`）：`:577` `key=SEED_CHOOSER_SUN_WARNING queue=1 idx=0`（ROOF 检查因盆通过）；`:579-580` 3 行 `[243,307,161]` block72 同几何；`:589` 真引擎 `Space` → warning 清、`phase=LawnLay`、`ChooserSelected=6`。
- **B3 全队列**（选 6 无日无盆）：`:751` `Enter` 第1次 SUN(0/2) → ROOF(1/2) 仍 `Chooser`/`Interactive`/`ChooserSelected=0`、ROOF YES=(224,374,163×46)；第2次 `Enter` → warning 清、`phase=LawnLay`、`ChooserSelected=6==selection`。

结论：5-3 的警告队列随“是否已选 SUN 产日 / 是否已选 FLOWER_POT”正确收窄为 1 或 2；键盘 Y/Space/Enter 走真实引擎键事件（不是直接调 handler）均按源 LawnDialog `KeyDown` 语义工作；R122 的 308/y374 几何在这三条路径全部成立。未发现新 FAIL。

## 4. 新角度 C — 源 `Graphics::WriteWordWrapped` 逐行对账（精确文本，而非只比行数）

- 源 `Graphics.cpp:851-1030`：逐 code point 累加 `CharWidthKern`，遇空格记录 break，`aCurWidth > rect.mWidth` 才换行；`GetWordWrappedHeight`（`:1044-1050`）返回 `aYOffset + descent − lineSpacing` → `(n−1)*lineSpacing + height − ascentPadding`。`ImageFont::CharWidthKern`（`ImageFont.cpp:1360-1419`）是字形宽+间距+prev kerning，对应项目 `MenuFont.TryGetGlyph().XAdvance`+`GetKerning(prev,cur)`。`IsAutoBreakChar` 对 ASCII 恒 false（`Common.h:219-222`），所以 EN 文本只需空格 break。
- 本席在 scratch 的 `SourceWrap()` 里按源循环复刻（不调项目 `WrapChooserDialogText`），以项目 fnt 度量喂入；再与真实 `_chooserWarningLines`（layout 产物）比对。实测（800b/1280 相同，`:181` / `:413` / B2 同类）：
  - SUN：`0:"You haven't chosen any sun" w=243 | 1:"producing plants, are you sure you" w=307 | 2:"want to continue?" w=161`；`maxLine=307 ≤ 327=aLinesAreaWidth(w−86)`。
  - ROOF：`0:"Are you sure want to play this" w=284 | 1:"level without flower pots?" w=238`；`maxLine=284`。
  - 3 次警告布局（5-1 SUN、5-3 B1 ROOF、5-3 B2 SUN）均 **逐行全等**源复刻（C# `SequenceEqual`）；SUN block 72 / ROOF block 48 = 源式；`f15=24/18 f24=36/27 covers=True`。
- 由此 R122 的 `wrappedHeight = lines*LineHeight` 与几何 `413×308@(193,146)`、buttons y374、`bodyCx=394.5` 是源式应然（不是只对探针自洽）。未发现新 FAIL。

## 5. 新角度 D — 预览 z：整棵可见子树复合 z + fresh seeds（5-2 / 5-1 / 5-3）

**方法（新）**：不只看 actor root 的 `ZIndex`。对 `ActivePreviewActors()` 的每个 preview actor 递归整棵节点树，按 Godot `ZAsRelative` 累加 `ZIndex`（`CanvasItem` 才计入；非 CanvasItem 透传），只统计当前可见节点（`IsVisibleInTree()`），得到该 preview 的可见复合 `minEff/maxEff` 及极值节点路径。Bungee 的“整组必须低于所有 ordinary”要求 `maxEff(Bungee visible subtree) < minEff(每个 ordinary visible subtree)`，比 R122 仅比 root 更严。

**结果**（`w5r19d_800b`/`w5r19d_1280` 同值；摘要 `:2204/:3120/:3699`）：

| 关 | fresh seeds (`first + stride*i`) | 结果 | 数值 |
| --- | --- | --- | --- |
| 5-2 | 10 seeds `2026121910+37i` | bad=0；10/10 有 Bungee 预览 | minY=54 minRootZ=7 minCompositeEff=7 at54Seeds=1 maxBungeeComposite=6 |
| 5-1 | 6 seeds `2026121940+41i` | bad=0；6/6 有 Bungee 预览 | minY=57 minRootZ=7 minCompositeEff=7 at54Seeds=0 maxBungeeComposite=6 |
| 5-3 | 4 seeds `2026121970+43i` | bad=0；无 Bungee 预览；每 seed 有 1 只 `LADDER_ZOMBIE` 预览 | minY=60 minRootZ=8 minCompositeEff=8 at54Seeds=0 |

- **新 seed 2026121984（5-2，未在之前任何轮次/官方探针用过）** `:1187`：`ordinary=9 minY=54 minRootZ=7 minCompositeEff=7 maxEff=26 at54=1 bungee=True root=5 armsRel=1 bungeeMaxEff=6 path=Actor_Z_21_92/Sprite/BungeeArmsOverlay bungeeMinEff=4 cordRel=-1 shadowTree=True formula=True zs=[ZOMBIE:7@54, ZOMBIE:13@166, BUCKETHEAD_ZOMBIE:13@169, CONEHEAD_ZOMBIE:18@271, …]`。即 fresh seed 也实际出现顶行 y54 → ordinary z7，而 Bungee 整棵可见子树最大仅 6（来自 `BungeeArmsOverlay`），严格小于 7；Bungee 可见最小层为 cord 4（`bungeeMinEff=4`），它与 `GroundShadowPreviewLayer` z4 打平时靠树序（`shadowTree=True`：同父、z4、shadow index < bungee index）仍在阴影之后。
- 每个 scan 的 ordinary 全部满足 root z=`5+int(clamp(Y/20,0,40))`、`minRootZ≥7`、可见子树 `minEff≥rootZ`（无低于 root 的可见子层）；5-2/5-1 Bungee `State.IsPreview=true`、root5、arms visible rel1（有效6）、cord visible rel−1（有效4）、`BungeeMaxEff>=root`；`bungeeMaxEff(6) < minOrdinaryCompositeEff(7/7/8)` 全部成立。
- **5-3 不涉 R122 Bungee 分支**：4 个 fresh seed 均无 Bungee 预览（5-3 allowed 无 BUNGEE），但均有真 `LADDER_ZOMBIE`（zs 例：`LADDER_ZOMBIE:22@344`、`…:25@406`、`…:14@193`、`…:9@86`），全部 ordinary 公式/最小根 z≥7/子树≥root 通过。即 5-3 街道预览不因 R122 的 preview-only arms 逻辑受影响。
- **BattleZ 不变**（官方 R105 108/0 的 Ladder 全链与 R49 144/0 仍全过；本轮未改机制代码）。

## 6. 回归 / OBS / 透明记录 / 边界

- **官方 fresh 回归**：R105 5-3 108/0 ×2；R93 5-2 142/0 ×2 含 EN/CN 警告 308/254、键盘/pointer/音频旧 pins 与 seed2026121700 top-row pin；R49 5-1 144/0 ×2，digest `9C054AD5209480E2` len1068 未变。`R93` 800 `:188` `WARNING_LAYOUT rect=(193,146,413x308)` lines3 maxLineWidth307.00；`:199` lines2 maxLineWidth284.00 —— 与 §4 本席源复刻一致。
- **静态/数据回归**：Core **1999/0/0**；5-3 dataaudit **20/0**（5-1/5-2 池/波次/奖励由 R49/官方 fresh 144/142 pins 与本席 roster 校验覆盖，本轮未另写 5-1/5-2 波表重算）；validate-data exit0 levels50 crossIssues0；capability current；CoordinateGate PASS 205 files；LevelIdGate PASS 185 files；diffcheck exit0。
- **OBS-R19-DATA-01（承 R18-DATA-01，不计 FAIL）**：scratch `:184` `areaH=67 block=72 sourceBase=288 implBase=287.5 delta=-0.5 textCenterDeltas=[0,0,0]`；`:416` `sourceBase=299 implBase=299.5 delta=0.5 textCenterDeltas=[0.5,0.5]`（ROOF 两行偶/奇宽度导致源整数居中比 float 偏 0.5px）。源 `LawnDialog.cpp:380` 是 C++ 整数除法，实现 `LevelScene.SeedChooser.cs:1274` 仍 float `*0.5f`；源 `WriteString` 整数居中 vs 实现 float 居中。仅亚像素，按钮/框/命中/文本内容不受影响；按 R18 先例列 OBS，**不计 FAIL、不声称已修**。
- **OBS/边界（非本轮引入，不重开旧案）**：项目 ordinary preview z 自 r7b 起一直是 final-Y bucket `5+int(Y/20)`（R122 只把 preview Bungee 改 root5+arms rel1）；它并非源 `CutScene.cpp:181` 的 `(gridX%2)*2+gridY*4` 原表达式。本轮只证明 R122 修订后的 **Bungee < 所有 ordinary（含顶行 y54）** 下界和 5-3 无 Bungee 预览；未主张 Y-bucket 与原版 renderOrder 全等价，也未把它计为本轮新 FAIL（历史轮次已按既有规则验收）。
- **透明记录（本席探针 bug，不计产品 FAIL）**：首跑 `w5r19d_800` 25/1：5-3 scan 4 seeds 全报 `rosterLadder=0`，但同一行 `zs=[ZOMBIE:11@137,...,LADDER_ZOMBIE:22@344,...]` 已显示 LADDER。原因本席自己写 `LegacyId == "Z_22"`（实际 `LegacyId="LADDER_ZOMBIE"`）；`SCANBAD` 行亦 `rosterLadder=0 ... layersAboveRoot=True formula=True`。把判定改为 `LegacyId.Contains("LADDER")` 后 `w5r19d_800b`/`w5r19d_1280` 均 26/0（首跑日志保留为 `runs/w5r19d_800/run.log`，不掩藏）。
- **未做 / 不冒称 PASS**：未跑 1-1 selftest / save_golden（作者 R122 所记 239/0、30/0 非本席 fresh 证据）；未做完整自然 20 波通关/奖励/存档；未跑 CN 的 scratch（官方 R93 CN 段已走）；所有 Godot `--mute`，未听感/录波；未重扫 4-1 之前或第四大关旧全量。只读未改主仓 production/test/data、未 commit。
- 工作树说明：开工 `git status --short` 为空；工作期间并行 MECH 席落盘 `docs/INDEPENDENT_W5_M3_REVIEW19_MECH_R141.md`（不是本席改动）。本席只新增本文件。

## 7. 最终判定

**PASS — W5-M3 第十九轮 数据 / 交互 / 预览席（审定 HEAD `aeb8842`，代码 c8440bb，首通范围）：新 FAIL = 0（OBS 1 条承前，不计 FAIL）。**

依据：fresh 官方六跑全绿（R105 108/0 ×2、R93 142/0 ×2、R49 144/0 ×2 + digest 两窗同 `9C054AD5209480E2`）；Core 1999/0/0；dataaudit 20/0；validate-data levels50 crossIssues0；capability current；三静态门禁 PASS。R122 的 EN 警告 308/48/72/-5 几何经源 `WriteWordWrapped` 逐行复刻 + 5-1/5-3 新交互路径证明；preview Bungee 复合子树 6 在 5-2/5-1 fresh 16 seeds（含新 seed 2026121984 顶行 y54 z7）全部严格低于 ordinary 最小 7，5-3 无 Bungee 预览、真 LADDER 预览正常。deferred §8.11/§8.12 未计 PASS/FAIL。
