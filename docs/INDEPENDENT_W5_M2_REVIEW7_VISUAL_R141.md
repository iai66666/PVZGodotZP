# W5-M2 第七轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m2-review7-visual`（W5-M2 第七轮视觉 / 坐标 / 宽屏只读席；未参与 W5-M1/M2 制作）。
> Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review7`。项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`e3ed07c4fffb1ed0259919a23d5b28c4709e8b35`（`e3ed07c`，第六轮三席 PASS 后的 docs-only 提交；`git diff --stat 31a53f9..HEAD` 仅 REVIEW6 三份 docs）。
> 开工 `git status --short` 为空；本席未改 production/test、未 commit；仓内只新增本文件。仓外产物在 `D:\all\项目\DSH工作区\{work,runs,appdata,localappdata,tmp}\w5r7vis*` 与 `work\w5-m2-review7-visual-r141`（下文相对 `D:\all\项目\DSH工作区\`）。
> 已读：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md`（§0–§2 的 5-1..5-2、首通 / replay deferral、屋顶几何 / 街景预览 / 预置花盆）；`docs\W5_M2_R93.md`..`R98.md` 全文；`INDEPENDENT_W5_M2_REVIEW6_{VISUAL,MECH,DATA}_R141.md` 全文、`REVIEW5/4_VISUAL` 全文、REVIEW1–3 的结论摘要（经 REVIEW6 引述）；`W5_M1_R49..R93.md` 逐份标题与关键结论 / 回修摘要。原版：`work\pvz_research\_src\PvZ-Portable\src\Lawn\CutScene.cpp:496-592`。
> 范围：只验 5-2 / 5-1 边界 / R96–R98 近期改动；首通范围；W5 finished replay 按 R96/W5_SCOPE 明确 deferred，不要求 pool49 全图 / 30 波 replay，不重扫 pre-4-1 与第四大关旧全量。

## 0. 结论（先给 lead）

**PASS（产品级）— 审定 HEAD `e3ed07c`、本轮首通范围内，未发现新的视觉 / 坐标 / 宽屏 FAIL；新 FAIL=0。**

| 本轮 fresh 检查 | 结果 | 证据 |
| --- | --- | --- |
| 官方 `R93W5M2Probe` 800×600（profile 语言，不传 `--locale`） | exit0；**81 pass / 0 fail** | `runs\w5r7vis_official_800\run.log:1185`（1431 行） |
| 官方 `R93W5M2Probe` 1280×720-Wide，同二进制 `-NoBuild` | exit0；**81 / 0**；visible=1066×600, window=(1280,720) | `runs\w5r7vis_official_1280\run.log:1193`（1431 行） |
| 官方 `R49W5M1Probe` 5-1 边界 800 / 1280-Wide | 各 exit0；**144 pass / 0 fail**；VALUES 91/0 同值 | `runs\w5r7vis_m1_800\run.log:2413,536`；`..._m1_1280\run.log:2413,536` |
| 本席新写独立双窗探针 `W5Review7VisualProbe`（scratch；intro 全程扫描 + 34 卡 / 11 预览全量 tooltip） | 各 exit0；**110 pass / 0 fail** | `runs\w5r7vis_indep_800\run.log:347`；`..._1280\run.log:347` |
| 新 HEAD 官方 32 张 PNG 对第六轮 fresh 证据 | **32/32 SHA256 相同**（16+16） | `Get-FileHash` 两两比对；官方目录 16+16 PNG |
| **新视觉 / 坐标 / 宽屏 FAIL** | **0** | — |

R98 之后无功能改动（HEAD 仅 docs），本轮 fresh 官方实跑与第六轮证据逐字节同图；本席另用两个此前未做过的角度（见 §1）独立复验 5-2 的宽屏 intro 相机与全量 tooltip 边界，结果一致。

## 1. 本轮新方法（相对 R1–R6）

1. **屋顶 intro 相机全程 tick 扫描（新）**：前几轮只截 boot 早期 1 帧或 chooser / 战斗帧；从未逐段检查 intro 相机从 -220→380→0 的 16:9 重映射与背景覆盖。本席用 scratch 新探针 `W5Review7VisualProbe`（`Engine.TimeScale=0` + `rt.SeekTo`）在 tick 10/400/900/1500/2000/2500/3000/3500/3900/4250 各截 1 帧，读取 `Runtime.CameraX` / 真实绘制用 `StageCameraX` / `HouseLabelAlpha`，核对背景5（1400×600、offsetX=-220）始终覆盖整个 1066×600 逻辑可视带；再用 Python/PIL 对 20 张帧的边缘条带做方差量测。
2. **34 张卡 + 11 只预览僵尸的全量 tooltip 边界审计（新）**：前几轮只抽样 PUFF_SHROOM / SPIKEWEED / FLOWER_POT。本席对 5-2 全部 34 张卡（含底部两行、最宽 / 最低者）逐张 hover 读 `_chooserLastTooltipRect` / warning key / warning 文本，断言矩形完整落在可视 span 内；再对全部 live 预览僵尸（11 只，含宽屏多出的列）逐只 hover 读 tooltip；用 Python 对最宽 / 最低两张截图做黄色填色连通域量测，核对实际像素 box 与逻辑 rect 的 1.2 倍映射一致、未被窗口裁切。
3. **新 seed 20261277**（非前几轮的 20261225 / 61 / 69）：产生 59/60 候选、预览 11 只（6+2+1+1+1）与两张预览重叠；核对原版 `PlaceStreetZombies` 公式确认是源行为，不是 new FAIL（§5）。
4. **跨窗同帧对照**：同一探针 / 同一 seed 两窗；100 条 `R7VIS PASS` 逐条独立（非官方探针复述）。

## 2. Intro 相机全程扫描（双窗）

`runs\w5r7vis_indep_{800,1280}\run.log` 的 `R7VIS OBS intro` 行（每 tick 1 行）。`coverL/coverR = 可视左/右边界外仍被 background5 覆盖的余量`，两者均 ≥0 才算整幅可见带无空条。

| 捕获 tick | phase | `CameraX` raw | 800 `StageCameraX` | 1280 `StageCameraX` | 800 coverL/coverR | 1280 coverL/coverR | `HouseLabelAlpha` |
| ---: | --- | ---: | ---: | ---: | --- | --- | ---: |
| 10 | Intro | -220 | -220 | **-87** | 0 / 600 | 0 / 334 | 1 |
| 400 | Intro | -220 | -220 | -87 | 0 / 600 | 0 / 334 | 1 |
| 900 | Intro | -220 | -220 | -87 | 0 / 600 | 0 / 334 | 1 |
| 1500 | Intro | -220 | -220 | -87 | 0 / 600 | 0 / 334 | 1 |
| 2000 | Intro | -126.25 | -126.25 | -34.813 | 93.75 / 506.25 | 52.188 / 281.813 | 1 |
| 2500 | Intro | 80 | 80 | 80 | 300 / 300 | 167 / 167 | 1 |
| 3000 | Intro | 286.25 | 286.25 | 194.813 | 506.25 / 93.75 | 281.813 / 52.188 | 0.957 |
| 3500 | Intro | 380 | 380 | **247** | 600 / 0 | 334 / 0 | 0.156 |
| 3900 | Intro | 380 | 380 | 247 | 600 / 0 | 334 / 0 | 0 |
| 4250 | **Chooser** | 380 | 380 | **247** | 600 / 0 | 334 / 0 | 0 |

- **相机**：800 的 `StageCameraX` 逐 tick == `CameraX`；1280 宽屏始终落在 `WidescreenMotion.CoverCameraRange(-220,1400,133)=[-87,247]` 内，并使用新 smoothstep 重映射值（-220→-87、380→247；区间内 80 / 0 保持原值）。`-87 = -220+133`、`247 = 380-133` 正是 r107 注释的端点；中段 `StageCameraX` 不截平（如 2000: raw -126.25 → -34.813；3000: 286.25 → 194.813）。两窗都不使用屏幕像素做玩法；`CameraX` 始终为原版 4:3 值。
- **背景覆盖**：两窗 10 个抽样 tick 的 `coverL/coverR` 最小值 = 0（仅端点贴合），无负余量 → 1400×600 的 `background5.jpg` 在每个重映射位置都盖满 `[-O,800+O]×[0,600]` 可视带。PIL 实测 20 张帧（800×600 / 1280×720）四边 6px 条带的像素标准差最小 **51.17（800, t3000）/ 55.97（1280, t2500）**，左右上下边缘均为真实画面，无 clear-color 空条 / 未覆盖带（`work\w5-m2-review7-visual-r141\measure7.out`）。
- **House 标签**：`HouseLabelAlpha` 两窗完全同值：tick≤2900 为 1，tick 3000=0.957、3500=0.156、≥3700=0（fadeOut 2900 / duration 800，数据 `houseLabel` scale .85；`LevelRuntime.cs:934-950`）。现场目检 800/1280 t2500（满亮）、t3500（淡出中黑描边同步变淡），无残留 / 无翻白。
- **chooser 预览冻结帧**：tick 4250、Phase=Chooser/Interactive、34 卡池序（末张 FLOWER_POT 仍 InChooser）；800 `CameraX=380, Stage=380`，1280 `CameraX=380, Stage=247=380-133`（预期 `380-WsOffset`）。

新 FAIL：**0**（10 个 tick × 双窗 cover/alpha/camera 断言全 PASS，计入独立探针 110 条）。

## 3. 全量 tooltip 边界审计（双窗，EN fresh 5-2）

- 34/34 种子 tooltip 在 800 与 1280 都产生非空 `_chooserLastTooltipRect`，且 rect 完整位于当前可视 span（800: x 0..800 / 1280: x -133..933；y 0..600）。warning 分组两窗同：**none 20 / NOCTURNAL_WARNING 9 / NOT_RECOMMENDED_FOR_LEVEL 5**；14 条 warning 文本均为本地化真文案（非 raw key）。
- 极值：**最宽 DOOM_SHROOM** rect 800=(324,271 188×50)、1280=(191,271 188×50)（宽屏内容坐标整体 -133）；**最低 CABBAGE_PULT** rect 800=(0,490 116×39)、1280=(-133,490 116×39)（宽屏贴在可视左缘 minX=-O，未越界）。其余 32 张均介于两者之间。
- 像素复核（`tooltip7.out`）：DOOM_SHROOM 黄色内域 800=(324,271)-(510,319)、1280=(390,326)-(613,383)，完整包含于逻辑 rect×scale 的物理映射框（1280 预期 (389.2,325.2)-(614.8,385.2)）；CABBAGE_PULT 内域 800=(0,490)-(114,527)、1280=(1,589)-(137,633)，物理框底 634.8 < 720，**无文字/边框越窗、无裁切**。
- 预览僵尸 tooltip：`ActivePreviewActors()` 本轮共 **11** 只（新 seed；见 §5 源公式），11/11 中心均落在可视 span 内、均命中且 tooltip rect（80/100/114/138×27）完整在 span 内；宽屏 hit rect 的 x 恰为 800 值 +133（如 idx0 (606,406)→(739,406)，StageCameraX 差 380-247=133），y 不变。
- 两窗 tooltip 宽度/高度/位置分布和 warning 文本逐项同值（仅内容坐标 x 的宽屏 -O 偏移）。**无 FAIL**。

## 4. 官方探针 / 确定性 / 5-1 边界

- 官方 R93W5M2 双窗 81/0（profile 语言；800 `run.log:1185`，1280 `:1193`）；其新跑 **16+16 张 PNG 与 `runs\w5r6vis_official_{800,1280}` 对应图 SHA256 32/32 全同** → 本轮 HEAD（docs-only）与第六轮审定状态在官方截图上逐字节一致，未新增可见面漂移。
- 官方 R49 双窗各 144/0、VALUES 91/0 同值：`potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`（`..._m1_800\run.log:536`、`..._m1_1280\run.log:536`）。5-2 无改动触及 5-1 行为。
- 窗口/根偏移（探针日志）：800 window=800×600 visible=800×600 offset=(0,0)；1280 window=1280×720 visible=1066×600 offset=(133,0)、root scenePos=(133,0)。`StageCameraX` 只是呈现层值，`CameraX` 两窗相同（§2）。
- 静态观察（不跑额外门禁）：`git diff --stat 31a53f9..HEAD` 仅 `docs\INDEPENDENT_W5_M2_REVIEW6_{DATA,MECH,VISUAL}_R141.md` 三份；HEAD 与第六轮审定的 production/test 完全同。

## 5. 非阻断观察 / 诚实边界

- **OBS-7-V-01（新发现但非产品 FAIL，源行为）**：seed 20261277 的 5-2 街景预览为 **11** 只（Z_01×6 / Z_02×2 / Z_05×1 / Z_03×1 / Z_21×1；候选 59/60，类型计数 37/12/5/4/1）。原版 `CutScene.cpp:579-590` 的 `aZombiePreviewNum=clamp(n*10/total,1,n)` 逐类 floor 且每类至少 1，求和可超 `aPreviewCapacity=10`（10 只是缩放基数，不是硬上限）：`6+2+1+1+1=11` 与源公式一致；其中 Bungee 预览按源固定钉在 (950,50)（`CutScene.cpp:183-189`，项目 `LevelRuntime.Advance.cs:370-389`），与另一只 preview 的 hit rect 在屏幕上重叠（800 idx9/10=(596,62)/(606,50)，1280 同时 +133）。这是源版允许的预览排布，**不计新 FAIL**；前几轮 seed 是 10 只并不矛盾。
- **OBS-7-V-02（设计约定，非 FAIL）**：House 标签绘制在内容根 (385,500)（`LevelScene.cs:7197-7202`），1280 下物理中心 (133+385)*1.2≈622，窗中心 640 有约 18px 偏左；与 r104 的宽屏约定一致（居中 UI 仍按 4:3 内容根居中，弹窗/暂停等同样约定），800/1280 的标签淡出与相对内容根位置同源；W5-M1 r104 以来既有，不属本轮新回归。
- **OBS-6-V-01（沿用，不重测）**：警告 modal 自绘按钮无 hover/pressed 图像反馈，第六轮 pixelcheck 证明、先前裁定非阻断；本轮未新增绘制，未重新量测。
- **OBS-6-V-02（沿用，本轮未重跑）**：任务默认 `work\r142-chooser-rerun.ps1 -Locale en` 会向 Godot 传 `--locale=en --lang=en` 覆盖 probe 内 CN profile 段（已知 3 条 CN 假 FAIL，非产品）。本席官方 81/0 用的是仓外无 locale 副本 `work\w5-m2-review7-visual-r141\runner-nolocale.ps1`（与 `work\w5rev5vis\runner-nolocale.ps1` SHA256 同，任务 runner 未改）；**本轮未重跑默认 `-Locale en` 路径**，不把它写成 81/0。
- **本轮未跑**：Core / golden / selftest / validate-data / capability / CoordinateGate / LevelIdGate（其它席 / lead）；未扫 pre-4-1 或第四大关旧全量；未做 HD / 1920×1080 / 全屏、未做 CN tooltip（仅 EN）或 CN modal（沿用第六轮）、未做音频听感（`--mute`，本席不判音频）；未自然打穿 20 波 / 奖励结算；未验 W5 finished replay / pool49（R96 明确首轮 deferred）。本轮独立探针到 Chooser 冻结帧 / tooltip，两窗各 14 张 PNG，未做本轮 normal-clock 播放（第六轮已做）。
- **scratch 镜像**：`work\w5-m2-review7-visual-r141\scratchproj` 由第六轮 scratch 复制；非 Dev 的 production `src` 411 个 .cs/.json/.tscn 对主仓逐文件 SHA 相同（仅 4 个 obj 构建产物不同）；新增 `src\Dev\W5Review7VisualProbe.cs/.tscn` 为本席独有。scratch 内旧 `R93W5M2Probe.cs` 与主仓版本不同（旧轮残留，本席未使用、未改），无影响。

## 6. 证据索引（相对 `D:\all\项目\DSH工作区`）

| 证据 | 关键值 |
| --- | --- |
| 官方 800 log | `runs\w5r7vis_official_800\run.log` 1431 行 / 215303 B / SHA16 `073D2046E64A7181`；SUMMARY `:1185`；PNG 16 |
| 官方 1280 log | `runs\w5r7vis_official_1280\run.log` 1431 行 / 215024 B / SHA16 `F59765160B6951E1`；SUMMARY `:1193`；PNG 16 |
| R49 800 / 1280 log | `runs\w5r7vis_m1_800\run.log` 3082 行 / 428102 B / SHA16 `C198D8AB6D1BB65C`；`..._m1_1280\run.log` 3079 行 / 428115 B / SHA16 `8D4BA16481BB3730`；各 SUMMARY `:2413`、VALUES `:536`；PNG 37/37 |
| 独立探针 800 log | `runs\w5r7vis_indep_800\run.log` 409 行 / 59937 B / SHA16 `A891CFF849F52EEE`；SUMMARY `:347`；W0 `:15`、W1 `:88`、C0 `:224`、C1 `:226`、T.count `:312`、T.warn `:313`、P.count `:342`；PNG 14 |
| 独立探针 1280 log | `runs\w5r7vis_indep_1280\run.log` 409 行 / 60638 B / SHA16 `1C5D4CE3A6A90D4F`；SUMMARY `:347`；同号 W0/W1/C0/C1/T/P 行；PNG 14 |
| 独立探针源码 / 场景 / runner | `work\w5-m2-review7-visual-r141\scratchproj\src\Dev\W5Review7VisualProbe.cs`（20500 B / SHA16 `F96AE5D1380EF91F`）；`.tscn`（203 B / `A65D2AFDB6446950`）；`work\w5-m2-review7-visual-r141\run-scratch7.ps1`（3847 B / `F8E1EB0B9FE34158`）；`runner-nolocale.ps1`（`723659E3C8E97077`）；`scratch-build.log` 0 errors / 157 warnings |
| 像素量测 | `work\w5-m2-review7-visual-r141\measure7.py` → `measure7.out`（3115 B / SHA16 `35FDD0B8CC2DD3B0`：20 帧边缘 std + 800 tooltip bbox）；`tooltip7.py` → `tooltip7.out`（916 B / SHA16 `F06D732CF752251C`：双窗黄色连通域包含性 4/4 containedInside=True） |
| fresh 独立 PNG | `runs\w5r7vis_indep_800\w5r7vis_indep_800_{intro_t0010,t0400,t0900,t1500,t2000,t2500,t3000,t3500,t3900,t4250,chooser34,tooltip_widest_DOOM_SHROOM,tooltip_lowest_CABBAGE_PULT,preview_tooltip_Z_01}.png`；1280 同名 14 张 |
| HEAD 行锚 | `src\Level\LevelScene.Widescreen.cs:65-91`（StageCameraX 重映射）、`:101-118`；`src\Core\WidescreenMotion.cs:56-94`；`src\Level\LevelRuntime.cs:934-950`（HouseLabelAlpha）；`src\Level\LevelScene.cs:7191-7203`；`src\Level\LevelScene.SeedChooser.cs:1589-1616,1658-1703,1705-1751`；`src\Level\LevelRuntime.Advance.cs:341-441` |
| 原版锚点 | `work\pvz_research\_src\PvZ-Portable\src\Lawn\CutScene.cpp:496-592`（PlaceStreetZombies 公式 / 10 为缩放基数）、同 `:183-189`（Bungee 固定 950,50，经项目注释引述）；`Lawn\Widget\SeedChooserScreen.cpp:854-945`（ShowToolTip） |

复现命令（要点）：
```powershell
# 官方双窗（无 locale 覆盖，保留 probe 内 CN profile 段）
pwsh -NoProfile -File work\w5-m2-review7-visual-r141\runner-nolocale.ps1 -Tag w5r7vis_official_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\w5-m2-review7-visual-r141\runner-nolocale.ps1 -Tag w5r7vis_official_1280 -Locale profile -Resolution 1280x720 -Wide -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900 -NoBuild
# 5-1 边界（任务默认 runner，locale 不影响 R49）
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r7vis_m1_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r7vis_m1_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
# 本席独立探针（先 build 一次，两次共用二进制）
dotnet build work\w5-m2-review7-visual-r141\scratchproj\PVZGodotZP.sln -c Debug --nologo
pwsh -NoProfile -File work\w5-m2-review7-visual-r141\run-scratch7.ps1 -Tag w5r7vis_indep_800 -Resolution 800x600 -TimeoutSec 300 -NoBuild
pwsh -NoProfile -File work\w5-m2-review7-visual-r141\run-scratch7.ps1 -Tag w5r7vis_indep_1280 -Resolution 1280x720 -Wide -TimeoutSec 300 -NoBuild
python work\w5-m2-review7-visual-r141\measure7.py
python work\w5-m2-review7-visual-r141\tooltip7.py
```

## 7. 最终判定

**W5-M2 第七轮视觉 / 坐标 / 宽屏席，审定 HEAD `e3ed07c`，首通范围：PASS（产品级）；新视觉 / 坐标 / 宽屏 FAIL=0。** 官方 R93W5M2 双窗 81/0、R49 双窗 144/0（VALUES 91/0 同值）、fresh 官方 32 张 PNG 与第六轮逐字节相同；本席独立双窗 110/0 的 intro 全程相机扫描证明宽屏重映射全程 cover、标签淡出同源、chooser 预览 380−O 正确，34 卡 + 11 预览 tooltip 全部在可视 span 内且像素框无越窗。`OBS-7-V-01`（11 预览 / Bungee 重叠）为源版公式允许的既有排布，不计新 FAIL；既有 OBS-6 不升级。仓内只新增本文件；未改 production/test、未 commit。