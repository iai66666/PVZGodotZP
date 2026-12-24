# W5-M1 第十九轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review19-visual`（独立只读；未参与 R49–R82 制作，也未参与前十八轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review19`。
> 项目：`D:\all\项目\PVZGodotZP`；HEAD=`b70a23bae4b78287d1782d1b769e6d95498895ae`（b70a23b，第十八轮三审 PASS 后的 docs-only 提交）。开工与运行后 `git status --porcelain` 为空（写入本文件前）；本席未改 production/test、未 commit；仓库内只新增本文件。
> 原版对照目录：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ；本轮未重开新机制论证，引用前轮已核的 Coin.cpp 语义作对照）。
> 环境：Windows 真窗（非 headless）、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、en、800×600 / 1024×768 / 1280×720-Wide / 1920×1080-Wide；HD=false、非全屏、auto_collect=false。旧探针回归由 lead 的 run-extra 等价脚本运行（其既有 profile 为 zh-Hans；官方 R49 与新探针为 en）。
> 已读：FIDELITY_GATES 全文；USER_BUG_LEDGER_W1_W3 §1 K01–K07、§6 V0–V9 及相关 A/B/F 条目；WORLD5_SCOPE §0–§2（含 2.0–2.5）与 §3.3；W5_M1_R49..R82 全部轮次报告（结论/修复/残余；R78/R79/R81/R82 正文）；前 18 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..18}_{VISUAL,MECH,DATA}_R141.md` 的结论、FAIL 与复核项（18 轮 DATA/MECH/VISUAL 全文）；R82 diff 与 `src/Dev/R80CoinRenderProbe.cs` oracle。

## 0. 结论（先给 lead）

**PASS（第十九轮视觉 / 坐标 / 宽屏席）— 0 个新 FAIL；未发现可定位的 production 视觉 / 坐标 / 宽屏缺陷。**

`a6b7153..b70a23b` 只有第十八轮三份评审 docs（`git diff --name-only`：三份 `INDEPENDENT_W5_M1_REVIEW18_*_R141.md`），**production 与 test 零改动**（`git show --stat HEAD`：3 files，342 insertions）。本席仍 fresh 重跑了官方 R49 双窗、独立 91 项视觉探针双窗、旧视觉回归和门禁；并首次用新角度——**未测过的 1920×1080 16:9 与 1024×768 4:3 真窗、物理缩放 1.8× / 1.28×、探针不调用 WindowSetSize**——验证逻辑视口、root 偏移、canvas→screen 缩放与金币 gap 帧的物理像素 footprint。四窗全部 24/24 pass，全局 actor digest 四窗逐字相同。

| 本轮 fresh 检查（HEAD b70a23b） | 结果 | 证据（未注明均相对 `D:\all\项目\DSH工作区\`） |
| --- | --- | --- |
| `git diff a6b7153..b70a23b` | 仅 3 份第十八轮评审 docs；**production/test 0 文件** | §1；`git diff --name-only/--stat` |
| sln build（R49 800 runner 内） | exit0；**0 error**（223 warnings） | `runs\w5rev19vis_800\build.log` |
| 官方 `R49W5M1Probe` 800×600 | exit0；**117 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len=1068 | `runs\w5rev19vis_800\run.log:257,536,537,1400`；§4 |
| 官方同探针 1280×720 `-Wide -NoBuild` | exit0；**117 pass / 0 fail**；VALUES 91/0；digest 同 | `runs\w5rev19vis_1280\run.log:257,536,537,1400`；§4 |
| 本轮新探针 `W5Review19VisualProbe` 800×600 | exit0；**24 pass / 0 fail** | `work\runs\w5rev19vis_p800\run.log:205`；§2–§3 |
| 同新探针 **1024×768 4:3（首次）** | exit0；**24 pass / 0 fail**；pxScale 1.28 | `work\runs\w5rev19vis_p1024\run.log:205`；§2 |
| 同新探针 1280×720 `-Wide` | exit0；**24 pass / 0 fail**；pxScale 1.20075047 | `work\runs\w5rev19vis_p1280\run.log:205`；§2 |
| 同新探针 **1920×1080 16:9 `-Wide`（首次）** | exit0；**24 pass / 0 fail**；pxScale 1.80112565 | `work\runs\w5rev19vis_p1920b\run.log:205`；§2；首次探针自纠见 §2.3 |
| 独立 `W5Review17VisualProbe` 800×600 / 1280×720 `-Wide` | 各 exit0；**91 pass / 0 fail** | `work\runs\w5rev19vis_p17_800\run.log:945`、`…p17_1280\run.log:945` |
| 旧 `R105LimbCoordsProbe --case=all` 800 / 1280-Wide / 1920-Wide | exit0；**51/0 ×3** | `work\w5-review19-visual-r141\runs\w5rev19vis_r105_{800,1280,1920}.log:176` |
| 旧 `R74PunctZProbe --case=all` 800 | exit0；**262 checks / 262 pass / 0 fail** | `work\w5-review19-visual-r141\runs\w5rev19vis_r74_800.log:2783` |
| 旧 `R60SunCardProbe` 800 | exit0；**71 checks / 0 fail / 0 skipped** | `work\w5-review19-visual-r141\runs\w5rev19vis_r60_800.log:397` |
| 旧 `R80CoinRenderProbe` 800 | exit0；**47 checks / 47 pass / 0 fail**；`gapSamples=1 preMoveSamples=24` | `work\w5-review19-visual-r141\runs\w5rev19vis_r80_800.log:191,229,232` |
| Core tests（`--no-build`） | exit0；**1935 passed / 0 failed / 0 skipped** | `work\w5-review19-visual-r141\core-test.log` |
| CoordinateGate / LevelIdGate | exit0；**PASS 202 files / PASS 183 files** | `…\coordinate-gate.log`、`…\levelid-gate.log` |
| CapabilityReport `--check` | exit0；`capability report is current` | `…\capability-check.log` |
| headless `--validate-data`（隔离 APPDATA） | exit0；`levels=50 … crossIssues=0` | `…\validate-data.log:11` |
| headless 1-1 `--selftest --mute` | exit0；**passes=239 failures=0** | `…\selftest-1-1.log:1379` |

## 1. 变更边界与输入真实性

- `git show --stat HEAD`：仅 `docs/INDEPENDENT_W5_M1_REVIEW18_{DATA,MECH,VISUAL}_R141.md` 三份（342 insertions），无 `src`、`tests` 或数据文件。R82 的 test-only oracle 对齐（`R80` 括号分支与 synthetic fixture 的 HasCollectionDistance）仍是最后一次非 docs 改动；本席未改任何生产/测试代码。
- 本轮所有新探针/脚本/日志/截图均在仓库外 `D:\all\项目\DSH工作区\work\w5-review19-visual-r141\` 或 `work\runs\w5rev19vis_*`；仓库内只写本报告。
- 独立 scratch：把上一轮仓库外 scratch 复制为本轮 `work\w5-review19-visual-r141\scratchproj`，复制后、添加本轮探针前，非 bin/obj 的 `src` **1309 个文件与主仓 HEAD 逐文件 SHA-256 相同**，仅多前轮仓库外探针 4 文件（W5Review17/18 的 `.cs/.tscn`）；添加本轮 `W5Review19VisualProbe.cs/.tscn` 后 1315 = 1309 + 6 个探针文件。本轮新探针 SHA-256=`29A9C0DDBC2660E46C29CE4F918B4521A79D0D3643FFBCC238C506C7ABA736E6`。
- 所有 5-1 运行使用隔离 APPDATA/LOCALAPPDATA/TEMP 与临时 profile；profile 为 level 41、seeds 0..32 + SHOVEL、无 FLOWER_POT（本轮新探针自写；官方 runner 为引擎 config）。真实窗口由 `DisplayServer.GetName()` 为 `Windows`、窗口/截图尺寸校验确认，不是 headless。
- 除旧探针使用 lead `run-extra` 的既有 zh-Hans bootstrap profile 外，官方 R49 与新探针均 `-Locale en`；HD=false、非全屏、auto_collect=false（专项探针内仅在需要时设置，且本轮新探针不用 AutoCollect）。

## 2. 本轮新方法：未改窗口物理分辨率的 4 窗缩放矩阵

### 2.1 为什么是新角度

前 18 轮始终用 800×600 与 1280×720（1280 是 1.2× 缩放；W5-M1 从未跑过 1920×1080）。FIDELITY_GATES G1/V1 明列 1920×1080 且允许“窗口形状/缩放只属于呈现”。本轮 `W5Review19VisualProbe` **故意不调用 `DisplayServer.WindowSetSize`**（R49 探针第 182 行会强制 1280×720），由 runner 的 `--resolution` 决定物理窗口；只切换 `MenuSettings.Widescreen16x9` 与 `WidescreenLayout.ApplyDisplayMode(…, resizeWindow:false)`，读取真实 `GetViewport().GetVisibleRect().Size`、`GetScreenTransform().Scale`、root offset 和实际截图尺寸。

流程：真实 `LevelScene.tscn` → `_levelId=5-1`、seed=20261213 → `SeekTo` 走完 Intro→Chooser → `ConfirmChooser(6)` → Battle → 把 wave/sky countdown 设大以冻结自然波；`Engine.TimeScale=0` 下手工 `Step`。成功断言 `RoofFlowerPotsPlaced=25`、`SunCollectTarget=(45,30)`、`CoinCollectTarget=(39,558)` 四窗相同。

### 2.2 四窗实测（同一流程同一 seed）

| 物理窗口 | 模式 | 逻辑 visible | rootX | `GetScreenTransform().Scale`（x,y） | 截图尺寸 | digest | 探针 |
| --- | --- | --- | ---: | --- | --- | --- | --- |
| 800×600 | 4:3 | 800×600 | 0 | (1,1) | 800×600 | `9C054AD5209480E2` len1068 | 24/0 |
| 1024×768 | 4:3 | 800×600 | 0 | (1.27999997, 1.27999997) | 1024×768 | `9C054AD5209480E2` len1068 | 24/0 |
| 1280×720 | 16:9 Wide | 1066×600 | 133 | (1.20075047, 1.20000005) | 1280×720 | `9C054AD5209480E2` len1068 | 24/0 |
| 1920×1080 | 16:9 Wide | 1066×600 | 133 | (1.80112565, 1.79999995) | 1920×1080 | `9C054AD5209480E2` len1068 | 24/0 |

- 四窗 `digest` 均为 `R19V DIGEST hash=9C054AD5209480E2 len=1068 actors=25 tick=1 sun=50 coins=0`（`:164`），与官方 R49 的 `R49 DIGEST battle=9C054AD5209480E2 len=1068`（两窗 `:257`）一致；1024/1920 的增加没有改变 actor 状态/位置/tick。
- 四窗逻辑宽屏仍是 1066×600、rootX=133（`WidescreenLayout.ContentOffset` 的 `(1066-800)/2`），**没有按物理窗口宽度重排 `runtime.SunCollectTarget/CoinCollectTarget`**；800/1024 两窗仍是 800×600/root0。
- 截图原始尺寸等于物理窗口（`1920×1080`、`1024×768`），`GetScreenTransform().Scale.X` 等于 `imgW/visible.X`（1.8→1.80112565，1.28）；canvas_items fractional 的缩放只发生在呈现层。
- 屏幕边缘实测（battle 基线截图最左/右 6 列平均亮度，0..1）：800 `0.6729/0.4112`，1024 `0.6828/0.4132`，1280 `0.5272/0.3626`，1920 `0.5263/0.3639`；最左/最右单列也均 >0.02。没有 1920 wide 黑柱/letterbox；已肉眼查看 1024 与 1920 基线：5-1 屋顶、25 盆、6 张已选卡、HUD/Menu/Level 5-1 均正常，宽屏背景铺满到两边（无新增侧栏/假面板）。

### 2.3 探针自纠（不计产品 FAIL）

首次 1920 运行 `work\runs\w5rev19vis_p1920\run.log` 为 23 pass / 1 fail：唯一红是本席 oracle 把 16:9 逻辑宽写成 `1066.667`、root 写成 `133.333`；实测 Godot 读回 `visible=1066×600`、`offset=(133,0)`（**1280 官方日志 `runs\w5rev19vis_1280\run.log:15` 同样读回 `visible=1066×600`**；`WIDESCREEN attach … position=(133,0) … visible=(1066,600)`）。把该条改为 `visible≈1066×600` 且 `rootX==(visible.X-800)/2`（并仍要求 132.9<rootX<133.4）后重建重跑 `w5rev19vis_p1920b`：**24 pass / 0 fail**。这不是 product FAIL；探针未减少检查数（均为 24 条）。800/1024/1280 在第一次运行即 24/0。

## 3. 金币 gap 帧的物理像素 footprint @1.28× / 1.8×（新尺度）

沿用 REVIEW18 的**新像素方法**但首次放到非 1.0/1.2 的物理缩放：真实 5-1 Battle 下清空 coins，`SpawnCoinForTest(kind,400,300,CoinSpawnMotion.Coin)` → `SyncCoinViews` → 截 standing；随后 `CollectCoinAt(token+30,30)` 不 Step（`Collected=true, HasCollectionDistance=false`，源 gap 帧）→ `SyncCoinViews` → 截 gap。每张图与同窗清空基线做 RGB 差（>0.02/255）取 bbox：只保留一个渲染对象变化，bbox 大小/中心是物理像素。Gold 与 Silver 在每个窗口都做，均通过。

| 窗口（pxScale） | 站立 bbox / center | gap bbox / center | 期望 screen center = (token+28+rootX)*pxScale | 宽/高比 | 判定 |
| --- | --- | --- | --- | --- | --- |
| 800 (1.0) | 60×59 / (417.5,320.0) | 57×54 / (417.0,321.5) | (418,320) | .950/.915 | PASS |
| 1024 (1.28) | 77×76 / (535.0,409.5) | 76×70 / (534.5,411.5) | (535,410) | .987/.921 | PASS |
| 1280 (1.20075047) | 73×71 / (661.0,384.0) | 71×65 / (661.0,386.0) | (662,384) | .973/.915 | PASS |
| 1920 (1.80112565) | 109×107 / (992.0,576.0) | 105×98 / (992.0,579.5) | (992,576) | .963/.916 | PASS |

- 四窗数值：gap `AppliedScale=1`（保留旧 mScale，不是 .5）、`AppliedAlpha=.35`（源 GetColor cd0）、`Collected=true/HasCollectionDistance=false`、parent offset 0；`rt.Step()` 后 `Has=true`，`CollectionDistance` 为 pre-move 距离并按 clamp 公式与 `AppliedScale/AppliedAlpha` 相等（每窗 Gold/Silver 各 1 条 PASS）。
- 像素断言：① gap 每轴 ≥85% standing（若缩到 .5 应约 50%，实测 .916–.987）；② gap 与 standing bbox center 差 ≤2.5×pxScale（各窗 Δ 多在 (0,1.5)–(0,3.5) 物理像素，1920 容差 4.5）；③ gap 物理中心对 `(token+28+rootX)*pxScale` 偏差 ≤3×pxScale。
- 证据：四窗日志 `R19V OBS E Gold/Silver pixel diff` 分别在 `work\runs\w5rev19vis_p800\run.log:188,200`、`…p1024\run.log:188,200`、`…p1280\run.log:188,200`、`…p1920b\run.log:188,200`；截图 `…_gap_Gold_zero_tick.png` 等。1024/1920 的 gap 截图中金币可见、半透明、位于原 token 格（肉眼确认）。
- 该结果同时关闭“1920 缩放是否让 gap 帧提前缩/错位、或触发 GUI/物理像素参与收集距离”的疑虑：1920 的 gap 尺寸约 1.8×800 的 60×59→109×107（不是 .5×(109×107)），并按 (token+133)*1.801 映射。

## 4. 双窗全视觉链 fresh 复验

### 4.1 官方 `R49W5M1Probe`（800 / 1280 Wide 各 117/0）

- 两窗均 exit0、`R49 SUMMARY … pass=117 fail=0`（`runs\w5rev19vis_800\run.log:1400`、`…1280\run.log:1400`），`VALUES pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`（`:536`），`R49 DIGEST battle=9C054AD5209480E2 len=1068`（`:257`）。
- R81 相关 gap 行双窗均 PASS（`:1394,1397,1398,1399`）：manual Sun zero-tick `tick 1831→1831 gapScale=1.0000 gapAlpha=.3500 … afterHas=true`；manual coin `tick 1832→1832 gapScale=1 gapAlpha=.35`；AutoCollect Sun/Gold 首帧保留旧 Scale/alpha .35。
- 该探针覆盖已建立的全视觉链：真实 Intro→预览→chooser→Battle→波次→Bungee 空投→奖励（含 preview 像素 on/off、屋顶花盆/25盆、ghost 盆偏移、Cabbage 抛投、Bungee blend/chill/loop、被举植物、RoofCleaner、award 文字/悬浮、R73 快照、层序/宽屏 root 等），全部 PASS；800 与 1280 的 window visible 断言行分别为 `visible=800x600` / `visible=1066x600`（`:15`）。
- 构建：`runs\w5rev19vis_800\build.log` exit0 `已成功生成`、`223 个警告 0 个错误`；1280 `-NoBuild` 用同一构建。

### 4.2 独立 91 项视觉探针（上一轮仓库外 `W5Review17VisualProbe` 在 HEAD fresh 重跑）

- 800×600：`work\runs\w5rev19vis_p17_800\run.log:945` `R17V SUMMARY tag=w5rev19vis_p17_800 wide=0 pass=91 fail=0`。
- 1280×720-Wide：`work\runs\w5rev19vis_p17_1280\run.log:945` `R17V SUMMARY … wide=1 pass=91 fail=0`。
- 覆盖全飞行逐 tick 的 pre-move scale/alpha 重导、手动 zero-tick gap（Sun 15/25/50/123、Gold/Silver/Diamond）、自然/产阳/自动收集首帧、FROM_PRESENT、真实 `_Process` 慢速零 tick、宽屏 presentation offset / runtime target 固定等；均 PASS。

### 4.3 旧视觉/坐标回归（fresh，主仓 HEAD）

| 探针 | 800×600 | 1280×720 Wide | 1920×1080 Wide | 证据 |
| --- | ---: | ---: | ---: | --- |
| `R105LimbCoordsProbe --case=all` | 51/0 | 51/0 | 51/0 | `w5-review19-visual-r141\runs\w5rev19vis_r105_{800,1280,1920}.log:176` |
| `R74PunctZProbe --case=all` | 262/0 | 未跑（800 像素 oracle） | — | `…\runs\w5rev19vis_r74_800.log:2783` |
| `R60SunCardProbe` | 71/0 | 未跑（800 像素 oracle） | — | `…\runs\w5rev19vis_r60_800.log:397` |
| `R80CoinRenderProbe` | 47/0（gap=1/preMove=24） | 未跑（探针无 wide 分支，仅 800 设计；见 REVIEW18 DATA §1.3） | — | `…\runs\w5rev19vis_r80_800.log:191,229,232` |

- R105 1920 日志同时显示 `visible`/`root` 动态一致：`R105 PASS root offset equals WidescreenLayout.ContentOffset(visible) | root=(133,0) helper=(133,0)`（`…r105_1920.log`）。R80 overlay `viewAppliedScale=0.800 expected=0.800 / Alpha=.560 expected=.560`，gap/preMove 两支都实际走到。
- 旧回归 runner 的 profile 为上一轮 lead 的既有 zh-Hans profile；这只影响语言，不改变其几何/数值断言；所有列出的检查 exit0、0 fail。

## 5. 新 FAIL / 残余（诚实边界）

**新 FAIL：0。** 本轮所有 fresh 运行（R49 双窗 117/0 ×2、独立 91 项 91/0 ×2、新探针 24/0 ×4、旧 R105 51/0 ×3、R74 262/0、R60 71/0、R80 47/0、Core 1935/0 及静态门禁）无红；未找到可定位的 production 视觉/坐标/宽屏偏差。上一轮唯一门禁 `REVIEW17-VIS-01` 已于 R82 修复；本轮 R80 800 仍 47/0，production 自 R81 后未改。

**未跑 / 不计 PASS**：
- 5-2..5-10（M1 只开 5-1）；完整冒险 50 关/整段录屏；真实听感/波形；HD=true、全屏、保存 golden 未 fresh 重跑；R102/R108/R113/R114/R122/R129/R139/R175 等其余旧探针未跑；中文的 R49/新探针未跑（旧回归为 zh-Hans）。
- 1920×1080 / 1024×768 只覆盖真实 5-1 Intro→Chooser→Battle 的 Battle 帧、25 盆、HUD、金币 gap/standing/collected 单步；未在 1920 覆盖 chooser/award/preview 每个视觉状态（1280 的 R49 已覆盖这些链）。
- 新探针截图来自 Godot Viewport 真实窗口渲染（非 OS 监视器截屏）；与所有前轮像素 oracle 同法。未做人类观感的主观评价，仅边缘亮度/截图审视。
- 旧 R80 按其设计只跑 800；R74/R60 只跑 800；R105 三窗。探针自身源码在仓库外，不进入产品交付。
- 发布综合判定由 lead 汇合 MECH/DATA 席与所有门禁；本席只裁视觉/坐标/宽屏。

## 6. 复现命令与证据索引

```powershell
# 官方 R49 双窗（800 第一次含 sln build）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev19vis_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1200
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev19vis_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1200 -NoBuild
# 本轮新探针（仓库外 scratch，实际窗口尺寸由 --resolution 决定，探针不改窗口）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review19-visual-r141\run-scratch.ps1 -Tag w5rev19vis_p800 -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review19VisualProbe.tscn -TimeoutSec 900
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review19-visual-r141\run-scratch.ps1 -Tag w5rev19vis_p1024 -Locale en -Resolution 1024x768 -Scene res://src/Dev/W5Review19VisualProbe.tscn -TimeoutSec 900
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review19-visual-r141\run-scratch.ps1 -Tag w5rev19vis_p1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review19VisualProbe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review19-visual-r141\run-scratch.ps1 -Tag w5rev19vis_p1920b -Locale en -Resolution 1920x1080 -Wide -Scene res://src/Dev/W5Review19VisualProbe.tscn -TimeoutSec 900 -NoBuild
# 独立 91 项（默认 W5Review17VisualProbe）
pwsh -NoProfile -File ...\run-scratch.ps1 -Tag w5rev19vis_p17_800 -Locale en -Resolution 800x600 -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File ...\run-scratch.ps1 -Tag w5rev19vis_p17_1280 -Locale en -Resolution 1280x720 -Wide -TimeoutSec 900 -NoBuild
# 旧回归 / 门禁（本轮脚本，均在仓库外）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review19-visual-r141\run-old-probes.ps1
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review19-visual-r141\run-gates.ps1
```

| 证据 | 路径 / 行（相对 `D:\all\项目\DSH工作区\`） |
| --- | --- |
| R49 双窗 summary / VALUES / digest | `runs\w5rev19vis_800\run.log:1400,:536,:257`；`runs\w5rev19vis_1280\run.log:1400,:536,:257` |
| sln build | `runs\w5rev19vis_800\build.log`（223 warnings / 0 error） |
| 新探针四窗 | `work\runs\w5rev19vis_p{800,1024,1280}\run.log:14,164,179,188,200,205`；`work\runs\w5rev19vis_p1920b\run.log:14,164,179,188,200,205` |
| 新探针自纠 | 失败首跑 `work\runs\w5rev19vis_p1920\run.log`（23/1，oracle 1066.667/133.333）；修正后 `…p1920b\run.log` 24/0 |
| 新探针源码/场景（仓库外） | `work\w5-review19-visual-r141\scratchproj\src\Dev\W5Review19VisualProbe.cs`、`.tscn`；scratch 非 bin/obj 与 HEAD 同（仅多 6 个仓库外探针文件） |
| 独立 91 项双窗 | `work\runs\w5rev19vis_p17_800\run.log:945`；`work\runs\w5rev19vis_p17_1280\run.log:945` |
| 旧回归 | `work\w5-review19-visual-r141\runs\w5rev19vis_{r105_800,r105_1280,r105_1920,r74_800,r60_800,r80_800}.log` |
| 门禁 | `work\w5-review19-visual-r141\{core-test,coordinate-gate,levelid-gate,capability-check,validate-data,selftest-1-1}.log` |
| 本轮截图 | `work\runs\w5rev19vis_p1024\w5rev19vis_p1024_A_battle_baseline.png`、`…_gap_Gold_zero_tick.png`；`work\runs\w5rev19vis_p1920b\w5rev19vis_p1920b_A_battle_baseline.png`、`…_gap_Gold_zero_tick.png` 等 |
| HEAD / 范围 | `b70a23bae4b78287d1782d1b769e6d95498895ae`；`git diff --name-only a6b7153..b70a23b` 仅 3 份 docs；开工/运行后 `git status --porcelain` 为空（写本文件前） |

**最终判定（第十九轮视觉 / 坐标 / 宽屏席）：PASS — 0 个新 FAIL；1920×1080 与 1024×768 首次真窗 + 1.28×/1.8× 物理像素 gap oracle 24/0 ×4；官方 R49 双窗 117/0；独立 91 项双窗 91/0；R105 51/0 ×3、R74 262/0、R60 71/0、R80 47/0；Core 1935/0、CoordinateGate/LevelIdGate PASS、validate-data 0 问题、1-1 selftest 239/0。**
