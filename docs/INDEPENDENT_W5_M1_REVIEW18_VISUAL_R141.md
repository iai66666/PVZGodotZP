# W5-M1 第十八轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review18-visual`（独立只读；未参与 R49–R82 制作，也未参与前十七轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review18`。
> 项目：`D:\all\项目\PVZGodotZP`；HEAD=`a6b7153bb1b1ee00bc0d852abd37584657348481`（a6b7153，R82）。开工 `git status --porcelain` 仅见他席未跟踪的 `docs/INDEPENDENT_W5_M1_REVIEW18_MECH_R141.md`（不是本席产出）；本席未改 production/test、未 commit；仓库内只新增本文件。
> 原版：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。runner：lead 指定 `work\r142-chooser-rerun.ps1`；本席的仓库外独立探针 runner `work\w5-review18-visual-r141\run-scratch.ps1`（project=`work\w5-review18-visual-r141\scratchproj`，其 `src` 的 1387 个文件与主仓 HEAD 逐文件 SHA-256 相同；仅多两个仓库外探针 `W5Review17VisualProbe.*`、`W5Review18VisualProbe.*`）与 `run-extra.ps1`（旧探针，跑主仓 HEAD 代码）。所有探针、日志、截图均在仓库外。
> 环境：Windows 真窗（非 headless）、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、en、800×600 与 1280×720 `-Wide`（可见 1066.67×600，rootX=133.33）、HD=false、非全屏、auto_collect=false（专项探针内部临时按用例开关）。
> 已读：FIDELITY_GATES 全文；USER_BUG_LEDGER §1、§6 V0–V9（相关条目）；WORLD5_SCOPE §0–§2 摘要/相关段；W5_M1_R49..R82 各报告结论/摘要（R78/R79/R81/R82 全文）；前 17 轮三审的结论/FAIL/复核项；R81/R82 diff 与 PvZ `Lawn\Coin.cpp` 采集/GetColor/Draw 段。

## 0. 结论（先给 lead）

**PASS（第十八轮视觉 / 坐标 / 宽屏席）— 0 个新 FAIL；REVIEW17-VIS-01 已由 R82 关闭，production 自 R81 起零改动。**

R82 只改 `src/Dev/R80CoinRenderProbe.cs`（test-only，+23/−8）和 docs：`TestRuntimeCollection` 对 `HasCollectionDistance=false` 的 gap 帧按 `max(0.01, c.Scale)`/σ.35 验证、`Has=true` 仍按 pre-move `CollectionDistance` 的 clamp 公式；合成 collected fixture 补 `HasCollectionDistance=true`。本席 fresh 跑 R80 800×600 得 **47 checks / 47 pass / 0 fail**，且日志明示 **gapSamples=1 preMoveSamples=24**（两分支都实际走到、pre-move 公式仍逐帧验 24 个样本）→ 上一轮唯一门禁 FAIL 关闭，未发现探针被放水或生产回归。

本轮同时 fresh 复验官方 R49W5M1Probe 双窗 **117/0 ×2**、独立视觉探针 `W5Review17VisualProbe` 双窗 **91/0 ×2**、旧 R74 **262/0**、R105 双窗 **51/0 ×2**、R60 **71/0**，并新增一项从未做过的像素级角度（金币 gap 帧实测截图 footprint，双窗）→ **22/0（800）**、**12/0（1280 wide）**。全部通过。

| 本轮 fresh 检查（a6b7153） | 结果 | 证据（未注明均相对 `D:\all\项目\DSH工作区\`） |
| --- | --- | --- |
| `git diff 9c01b59..a6b7153` | 仅 docs（3 份评审 + R81/R82 文档）与 `src/Dev/R80CoinRenderProbe.cs`；**production 文件 0 改动** | 本席 `git diff --name-only/--numstat`；§1 |
| sln build（R49 800 runner 内） | exit0；**0 warning / 0 error** | `runs\w5rev18vis_800\build.log` |
| 官方 `R49W5M1Probe` 800×600 | exit0；**117 pass / 0 fail**；VALUES 91/0 | `runs\w5rev18vis_800\run.log:1400`（VALUES :536；digest :537） |
| 同探针 1280×720 `-Wide -NoBuild` | exit0；**117 pass / 0 fail**；VALUES 91/0；digest 与 800 同 | `runs\w5rev18vis_1280\run.log:1400`（:257,:536,:537） |
| 独立 `W5Review17VisualProbe` 800×600 | exit0；**91 pass / 0 fail** | `work\runs\w5rev18vis_p800\run.log:945` |
| 独立 `W5Review17VisualProbe` 1280×720 `-Wide` | exit0；**91 pass / 0 fail** | `work\runs\w5rev18vis_p1280\run.log:945` |
| **本轮新独立探针 `W5Review18VisualProbe` 800×600** | exit0；**22 pass / 0 fail**（金币 gap 帧像素 footprint + 宽/800 屏幕锚点） | `work\runs\w5rev18vis_px800c\run.log:200`；§2 |
| **同新探针 1280×720 `-Wide`** | exit0；**12 pass / 0 fail** | `work\runs\w5rev18vis_px1280b\run.log:187`；§2 |
| **旧 `R80CoinRenderProbe` 800×600** | exit0；**47 checks / 47 pass / 0 fail**（上轮 45/2；`COLLECT removedTicks=25 samples=4 gapSamples=1 preMoveSamples=24`） | `work\w5-review18-visual-r141\runs\w5rev18vis_r80_800.log:189,191,232` |
| 旧 `R74PunctZProbe --case=all` 800×600 | exit0；**262 checks / 262 pass / 0 fail** | `work\w5-review18-visual-r141\runs\w5rev18vis_r74_800.log:2783` |
| 旧 `R105LimbCoordsProbe --case=all` 800×600 | exit0；**51 checks / 0 fail** | `work\w5-review18-visual-r141\runs\w5rev18vis_r105_800.log:176` |
| 同 R105 1280×720 `-Wide` | exit0；**51 checks / 0 fail** | `work\w5-review18-visual-r141\runs\w5rev18vis_r105_1280.log:176` |
| 旧 `R60SunCardProbe` 800×600 | exit0；**71 checks / 0 fail / 0 skipped** | `work\w5-review18-visual-r141\runs\w5rev18vis_r60_800.log:397` |
| Core tests（`--no-build`） | exit0；**1935 passed / 0 failed / 0 skipped** | `work\w5-review18-visual-r141\core-test.log` |
| CoordinateGate / LevelIdGate | exit0；**PASS 202 files / PASS 183 files** | `work\w5-review18-visual-r141\coordinate-gate.log`、`levelid-gate.log` |
| CapabilityReport `--check` | exit0；`capability report is current` | `work\w5-review18-visual-r141\capability-check.log` |
| headless `--validate-data`（隔离 APPDATA） | exit0；`levels=50 ... crossIssues=0` | `work\w5-review18-visual-r141\validate-data.log` |
| headless 1-1 `--selftest --mute` | exit0；**passes=239 failures=0** | `work\w5-review18-visual-r141\selftest-1-1.log` |

## 1. R82 / REVIEW17-VIS-01 关闭复验

### 1.1 变更边界（只读）

- `git diff --name-only 9c01b59..a6b7153`：`docs/INDEPENDENT_W5_M1_REVIEW17_{DATA,MECH,VISUAL}_R141.md`、`docs/W5_M1_R81.md`、`docs/W5_M1_R82.md`、`src/Dev/R80CoinRenderProbe.cs`。没有任何 `src/Actors`、`src/Level`、`src/Presentation`、`src/Core` 等 production 文件；`git diff --numstat` 对 R80 为 `23 8`。
- 因此上一轮视觉席 R81 生产结论（HasCollectionDistance gap 帧）不受 R82 影响；本轮仍 fresh 跑 R49/独立探针验证生产行为（§3）。

### 1.2 R82 的 test-only 改动逐行核对

- `src/Dev/R80CoinRenderProbe.cs:385-407`：`if (c.Collected && v is not null)` 内先取 `hasDistance = c.HasCollectionDistance`；`true` 分支仍算 `clamp(dist*.05,.5,1)` / `clamp(dist*.035,.35,1)` 并计 `preMoveSamples`；`false` 分支计 `gapSamples`，期望 `expScale = max(0.01, c.Scale)`、`expAlpha=0.35f`，mismatch log 加 `hasDistance/oldScale`。
- `src/Dev/R80CoinRenderProbe.cs:438`：Check 文本加说明但 Check 数量未增；`src/Dev/R80CoinRenderProbe.cs:444-450`：`ProbeToken(...collected)` 末尾补 `HasCollectionDistance: collected`，合成 collected fixture 表 post-first-Update（distance 16 → .8/.56）。
- 原版语义对照：PvZ `Lawn/Coin.cpp:1047-1055` `Coin::Collect()` 只置 `mIsBeingCollected` 等，不写 mScale/mCollectionDistance；`:670-689` 首次 `UpdateCollected` 才写 pre-move `mCollectionDistance`；`:728-729` 由它写 mScale；`:775-780` GetColor 在 cd=0 时 alpha=.35。故 gap 分支期望「旧 Scale + .35」与源一致，而不是 oracle 放水。

### 1.3 fresh 实测（HEAD a6b7153，800×600 真窗）

- `R80 SUMMARY checks=47 pass=47 fail=0`（exit0；`work\w5-review18-visual-r141\runs\w5rev18vis_r80_800.log:232`）。
- `COLLECT removedTicks=25 samples=4 gapSamples=1 preMoveSamples=24`（同日志 :189）；`gapSamples=1` 证明新 gap 分支被实际走到，`preMoveSamples=24` 证明 R79 的 pre-move 公式仍在每个 collected 后帧被验证（:191 CHECK-OK）。
- overlay collected fixture：`viewAppliedScale=0.800 expected=0.800`、`viewAppliedAlpha=0.560 expected=0.560`、`usesFace=True reanimVisible=False`；像素 bbox center delta=(0.00,1.50)≤2（:230-231 CHECK-OK）。
- 上一轮同一探针为 45/2（`INDEPENDENT_W5_M1_REVIEW17_VISUAL_R141.md` §3）；本轮同 tag 基线已转 47/0 → **REVIEW17-VIS-01 关闭**。

## 2. 本轮新方法：金币 gap 帧的像素 footprint + 宽屏屏幕空间锚点

前 17 轮里：R80 的 800 像素 oracle 从未对 tick0 gap 帧截图（它只在第一 Step 之后采 shrinking samples）；第十七轮视觉只对 **Sun25** 做过 standing→gap 像素差。本轮用仓库外新探针 `W5Review18VisualProbe`（前轮基础设施上新增 E 段，非产品代码）在真实 5-1 Battle 对 **Gold/Silver** 的 `Collected=true, HasCollectionDistance=false` 零 tick 帧做真截图 footprint 验证，并首次在 **1280 wide** 检验 gap 帧的屏幕坐标仍为 token 位置、没有提前吃 HUD 偏移。

方法：`Engine.TimeScale=0` 下 Boot 5-1→Battle（真实 chooser）→ `SpawnCoinForTest(kind,400,300,CoinSpawnMotion.Coin)` → `SyncCoinViews` → `Shot` 取 baseline/standing → 真实 `CollectCoinAt(tk+30,30)`（不 Step，Collected=true/Has=false）→ `SyncCoinViews` → `Shot` gap。用与 R80 同阈值的 RGB 差（>0.02/255）量 bbox：standing/gap 相对 baseline 的 diff bbox 必须同尺寸级（不是 .5）且中心不变，并等于屏幕空间 `(token+28+rootOffset)*pixelScale`。

| 实测（两边窗同 token=(390,292)，standing=1/1，gap AppliedScale=1、Alpha=.349999994、cd=0、parentOffset=0） | standing bbox / center | gap bbox / center | 结论 |
| --- | --- | --- | --- |
| 800×600 Gold | (388,291)-(447,349) **60×59** / (417.5,320) | (389,295)-(445,348) **57×54** / (417,321.5) | 宽比 .95、高比 .915（非 .5 的 ~30×30）；中心差 (−0.5,1.5)≤2.5；期望屏幕中心 (418,320)，实测 (417,321.5)≤3 |
| 800×600 Silver | 同上 60×59 / (417.5,320) | 57×54 / (417,321.5) | 同通过 |
| 1280×720 wide Gold（pxScale=1.20075，rootX=133） | (625,349)-(697,419) **73×71** / (661,384) | (626,354)-(696,418) **71×65** / (661,386) | 宽比 .973、高比 .915；中心差 (0,2)≤3.0；期望 `(token+28+133)*1.2=(662,384)`，实测 (661,386)≤3 → gap 帧仍在 token 屏幕位置，没有提前出现 HUD 偏移 |

- 两窗 gap 之后第一 Step：`Has=true`、`CollectionDistance==pre=440.405487`（从 token 到 runtime target 的独立距离）、`AppliedScale=1`、`AppliedAlpha=1` 按 pre-move 公式 → 首帧不再缩半，下一 tick 恢复采集公式。
- gap 帧像素比 standing 小几个边缘像素只是 alpha .35 把最淡边像素压到 diff 阈值以下，不是尺寸缩放；`.5` 会是约 30×30（800）/约 36×36（wide），实测远大于。
- **探针自纠（不计产品 FAIL）**：首版判据要求 gap bbox 与 standing 完全相同（800 得 20/2、wide 得 11/1），原因是上述 alpha 边缘修剪 + wide 像素阈值需按 pxScale 缩放。把判据改为「各轴 ≥85% standing」与「中心 ≤2.5×pxScale」后重跑：`px800c` **22 pass / 0 fail**、`px1280b` **12 pass / 0 fail**（final；更早的 px800/px1280 日志留作自纠留痕）。

## 3. 双窗“全视觉”复验明细（R49 与独立 91 项）

- 官方 `R49W5M1Probe`：800×600 与 1280×720 `-Wide` 均 exit0；**各 117 pass / 0 fail**；VALUES 均 91/0；两窗战斗 digest 均 `9C054AD5209480E2` len=1068（`runs\w5rev18vis_800\run.log:257,536,537,1400`；1280 同行号）。覆盖真实 Intro/预览/chooser→Battle→波次→Bungee 空投→奖励，含 Bungee 影子/层、preview 像素 on/off、屋顶花盆、ghost 偏移、Cabbage 抛投、Bungee blend/chill/loop、被举植物、RoofCleaner、award、R73 快照等既有断言（全 PASS）。
- R81 四条 gap 断言双窗 PASS：manual Sun zero-tick `tick 1831→1831, gapScale=1.0000, gapAlpha=.3500, afterHas=true`；manual coin `tick 1832→1832, gapScale=1, gapAlpha=.35`；AutoCollect Sun/Gold 生成帧 `firstScale=1, firstAlpha=.35, afterHas=true`（`...run.log:1394,1397,1398,1399`）。
- R81 full-flight sweeps 双窗 PASS：sun **79 样本** `sweepOk=True lastPre=8.1690`；gold **71 样本** `sweepOk=True lastPre=12.0200968`（:1382,:1392）。
- 独立 `W5Review17VisualProbe` 双窗各 91/0（`work\runs\w5rev18vis_p{800,1280}\run.log:945`）：A 自然首枚 sky sun 79 帧逐 tick pre-move 重导；B Gold/Silver/Diamond 逐 tick；C 全 Sun 值/SpawnProducedSun/自动收集/FROM_PRESENT gap；D 真实 `_Process` 慢速零 tick 4/4；E 自然 sky-sun 自动收集生成 gap 3/3。
- 双窗锚点：A 末可见帧 `pre=8.16901684, post=7.78001785, scale=.5, alpha=.35`，800 viewX 52.754；1280 viewX=−80.2459869（=token−133.33，rootX=133）；B Gold/Silver `pre=12.0200968, post=11.4476995, scale=.601004839, alpha=.420703381`，800 parentX=0、1280 parentX=−133、可见距离 11.4476976==post；Diamond `pre=12.077774, post=11.5026512, scale=.60388869, alpha=.422722101`（`…p800\run.log:184,354,370,386`；p1280 同）。
- 旧视觉探针 fresh 复跑：R74 `--case=all` 800 **262/0**（R16 曾 260/1，R17 已 262/0，本轮保持）；R105 `--case=all` 双窗 **51/0**（含非采集 SunSprite 位置/R76 回归）；R60 800 **71/0**。R80 **47/0**（§1）。

## 4. 新 FAIL / 残余

**新 FAIL：0。** 本轮没有发现可定位的 production 视觉/坐标/宽屏偏差；上一轮唯一 `REVIEW17-VIS-01`（旧 R80 oracle 夹具未同步）已由 R82 关闭。

**未跑 / 不计 PASS（诚实边界）**：
- 未 fresh 跑 save golden；未跑 1920×1080、HD 开、中文、全屏；未跑 5-2..5-10（M1 只开 5-1）；未跑自然 10 波完整通关录屏/人耳；未跑 R102/R108/R113/R114 等其余旧宽屏探针。
- R80、R74、R60 按设计只在 800×600 跑（800 像素 oracle；其坐标/ROI 是非宽屏量）；R105、R49、两个独立探针双窗。
- 本轮只裁 5-1 视觉/坐标/宽屏与 R82 相关回归；发布综合判定由 lead 汇合 MECH/DATA 席与他席门禁。

## 5. 复现命令与证据索引

```powershell
# 官方 R49 双窗（800 那一次内含 sln build）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev18vis_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1200
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev18vis_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1200 -NoBuild
# 旧探针（主仓 HEAD；extra runner）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review18-visual-r141\run-extra.ps1 -Tag w5rev18vis_r80_800 -Scene res://src/Dev/R80CoinRenderProbe.tscn -Res 800x600 -Wide 0 -TimeoutSec 600
pwsh -NoProfile -File ...\run-extra.ps1 -Tag w5rev18vis_r74_800 -Scene res://src/Dev/R74PunctZProbe.tscn -Res 800x600 -Wide 0 -Extra '--case=all' -TimeoutSec 600
pwsh -NoProfile -File ...\run-extra.ps1 -Tag w5rev18vis_r105_800 -Scene res://src/Dev/R105LimbCoordsProbe.tscn -Res 800x600 -Wide 0 -Extra '--case=all' -TimeoutSec 600
pwsh -NoProfile -File ...\run-extra.ps1 -Tag w5rev18vis_r105_1280 -Scene res://src/Dev/R105LimbCoordsProbe.tscn -Res 1280x720 -Wide 1 -Extra '--case=all' -TimeoutSec 600
pwsh -NoProfile -File ...\run-extra.ps1 -Tag w5rev18vis_r60_800 -Scene res://src/Dev/R60SunCardProbe.tscn -Res 800x600 -Wide 0 -TimeoutSec 600
# 独立双窗 91 项（仓库外 scratch；HEAD src 逐文件 SHA-256 同）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review18-visual-r141\run-scratch.ps1 -Tag w5rev18vis_p800 -Locale en -Resolution 800x600 -TimeoutSec 900
pwsh -NoProfile -File ...\run-scratch.ps1 -Tag w5rev18vis_p1280 -Locale en -Resolution 1280x720 -Wide -TimeoutSec 900 -NoBuild
# 本轮新像素探针
pwsh -NoProfile -File ...\run-scratch.ps1 -Tag w5rev18vis_px800c -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review18VisualProbe.tscn -TimeoutSec 900
pwsh -NoProfile -File ...\run-scratch.ps1 -Tag w5rev18vis_px1280b -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review18VisualProbe.tscn -TimeoutSec 900 -NoBuild
# 基线门禁（主仓；隔离 APPDATA 见 work\w5-review18-visual-r141\* log）
dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo
pwsh -File tools\fidelity\CoordinateGate.ps1 ; pwsh -File tools\fidelity\LevelIdGate.ps1
dotnet run --project tools\capabilities\CapabilityReport.csproj -- --check
```

| 证据 | 路径 / 行 |
| --- | --- |
| R49 800 / 1280（117/0） | `runs\w5rev18vis_800\run.log:1400`；`runs\w5rev18vis_1280\run.log:1400`；build `runs\w5rev18vis_800\build.log` |
| 独立 91 项双窗 | `work\runs\w5rev18vis_p800\run.log:945`；`work\runs\w5rev18vis_p1280\run.log:945`（A/B/C/D/E 关键行 :184,:354,:370,:386,:555,:780,:781,:944） |
| 本轮新像素探针 | `work\runs\w5rev18vis_px800c\run.log:182,195,200`；`work\runs\w5rev18vis_px1280b\run.log:182,187`；截图同名 png；源码 `work\w5-review18-visual-r141\scratchproj\src\Dev\W5Review18VisualProbe.cs` |
| R80 47/0 / gap+preMove 样本 | `work\w5-review18-visual-r141\runs\w5rev18vis_r80_800.log:189,191,230,231,232` |
| R74 / R105×2 / R60 | `work\w5-review18-visual-r141\runs\w5rev18vis_r74_800.log:2783`；`…r105_{800,1280}.log:176`；`…r60_800.log:397` |
| 基线门禁 | `work\w5-review18-visual-r141\{core-test,coordinate-gate,levelid-gate,capability-check,validate-data,selftest-1-1}.log` |
| R82 生产零改动 + R80 diff | `git diff --name-only 9c01b59..a6b7153`；`src\Dev\R80CoinRenderProbe.cs:385-407,438,444-450` |
| 原版证据 | PvZ `Lawn\Coin.cpp:58,670-689,717-729,775-780,802-804,1047-1055` |
| 生产代码（未改） | `src\Actors\SunCoin.cs`（HasCollectionDistance）；`src\Level\LevelRuntime.Update.cs:194-200`；`src\Level\LevelRuntime.Coins.cs:695-698`；`src\Presentation\Actors\SunSprite.cs:63-70`；`CoinSprite.cs:85-94`；`LevelScene.cs:3182-3329` |

**最终判定（第十八轮视觉 / 坐标 / 宽屏席）：PASS — 0 个新 FAIL；REVIEW17-VIS-01 关闭（R80CoinRenderProbe 47/0，gapSamples=1 preMoveSamples=24）；双窗 R49 117/0、独立视觉 91/0、新像素探针 22/0+12/0、R74 262/0、R105 51/0×2、R60 71/0、R80 47/0；build 0 err，Core 1935/0，CoordinateGate/LevelIdGate PASS，validate-data 0 问题，1-1 selftest 239/0。**
