# W5-M2 第十轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m2-review10-visual`（W5-M2 第十轮视觉 / 坐标 / 宽屏只读席；未参与 W5-M1/M2 制作）。
> Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review10`。项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`a8604535d972648958ad46ea4bad22d4b4865e98`（`a860453`，第九轮三席 PASS 之后 docs only）。
> 开工 `git status --short` 为空；本席未改 production/test、未 commit；仓内只新增本文件。报告落盘时另见并行席的 `docs/INDEPENDENT_W5_M2_REVIEW10_DATA_R141.md`（untracked，不是本席产物，本席未读/未动）。
> 仓外产物：`D:\all\项目\DSH工作区\work\w5-m2-review10-visual-r141\`、`runs\w5r10vis_*`、`appdata\w5r10vis_*`、`localappdata\w5r10vis_*`、`tmp\runs\w5r10vis_*`（下文相对 `D:\all\项目\DSH工作区\`）。
> 已读：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §0–§2（5-1/5-2、首通/replay deferral、屋顶几何/预置花盆）与 §5–§8；`docs\W5_M2_R98.md`、`R99.md` 全文；`W5_M2_R93..R97.md` 标题/结论；`INDEPENDENT_W5_M2_REVIEW9_VISUAL_R141.md` 全文，`REVIEW1..8_VISUAL` 标题/结论；`W5_M1_R49..R93.md` 29 份标题/结论速览。本轮无代码改动，原版对照锚点沿用 R8/R9 报告。
> 范围：只验 5-2 / 5-1 边界 / 近期改动（`dfc65bb..HEAD` 仅 docs）；首通范围；W5 finished replay 按 W5_SCOPE/R96 明确 deferred，不重开；不重扫 4-1 之前与第四大关旧全量。

## 0. 结论（先给 lead）

**PASS（产品级）— 审定 HEAD `a860453`、W5-M2 第十轮首通范围内，未发现新的视觉 / 坐标 / 宽屏 FAIL；新 FAIL=0。**
**但必须同时看 §3 的口径说明：本轮只有"fresh 复跑 + 跨轮字节确定性对照"，没有成功执行新角度的独立探针（lead 03:58 指示"立即落盘、不再扩跑"，已编译的新探针未运行）。若 lead 要把本轮计为"连续第三轮 clean"，请按 §3/§6 决定续跑或另派 fresh 席。**

| 本轮 fresh 检查（HEAD a860453） | 结果 | 证据 |
| --- | --- | --- |
| 官方 `R93W5M2Probe` 800×600（profile 语言，`-NoBuild`） | exit0；**93 pass / 0 fail**；18 PNG | `runs\w5r10vis_official_800\run.log:1754`（2110 行，SHA16 `9DF2F61D498D9FEC`） |
| 官方 `R93W5M2Probe` 1280×720-Wide（同二进制） | exit0；**93 / 0**；18 PNG | `runs\w5r10vis_official_1280\run.log:1762`（2114 行，`4244AC76C326701C`） |
| 官方 `R49W5M1Probe` 5-1 边界 800×600 | exit0；**144 / 0**；VALUES **91/0**；DIGEST `9C054AD5209480E2` len1068；37 PNG | `runs\w5r10vis_m1_800\run.log:536,:537,:2425`（3094 行，`EDE7906A3174B784`） |
| 官方 `R49W5M1Probe` 1280×720-Wide | exit0；**144 / 0**；VALUES **91/0** 同值；DIGEST 同 `9C054AD5209480E2` len1068；37 PNG | `runs\w5r10vis_m1_1280\run.log:536,:537,:2425`（3091 行，`A31845CAF9F8BD19`） |
| 结果行 vs R9（tag 归一化后） | 93/93 行 ×2、147/147 行 ×2 **0 差异** | 两轮 `R93M2`/`R49` 结果行比对 |
| **跨轮字节确定性**：fresh 官方 18+18 PNG 对 R9 | **36/36 SHA256 相同**；对 R8 亦 **36/36 相同**（R8=R9=R10 三连） | `Get-FileHash` 两两比对 |
| fresh R49 37+37 PNG 对 R9 | **74/74 SHA256 相同** | 同上 |
| **新视觉 / 坐标 / 宽屏 FAIL** | **0** | — |
| 新角度独立探针实跑 | **无（未执行，见 §3）**；不计 PASS、不充当新方法证据 | 仅编译 `scratch-build.log`（0 errors / 248 warnings） |

## 1. HEAD 与基线（只读边界）

- `git rev-parse HEAD` = `a8604535d972648958ad46ea4bad22d4b4865e98`；`git log --oneline dfc65bb..HEAD` 只有一笔 `a860453 docs(w5-m2): ninth review — all three PASS (2nd consecutive clean)`。
- `git diff --stat dfc65bb..HEAD` = **3 files changed, 298 insertions(+)**，全部是 `docs/INDEPENDENT_W5_M2_REVIEW9_{DATA,MECH,VISUAL}_R141.md`（`--name-status` 仅这 3 个 A）。**production / test / 数据 / 资产与 R9 审定为同一棵树**。
- 因此本轮没有新的功能改动可供找新 FAIL；我做的是 fresh 独立复跑官方 5-2 探针（800/1280-Wide）、5-1 边界探针（800/1280-Wide），并把全部截图/结果行与上一轮 PASS 证据逐字节、逐行对照。

## 2. 本轮 fresh 复跑结果（R10）

- `R93W5M2Probe` 800：exit 0，elapsed 25921 ms，2110 行，`R93M2 SUMMARY ... wide=0 pass=93 fail=0`（`:1754`），`WARNING` 15 行（与 R9 同类：Rake/FinalWave/Coin/Zombie_FlagPole 等既有项）。
- `R93W5M2Probe` 1280-Wide：exit 0，elapsed 27963 ms，2114 行，`SUMMARY ... wide=1 pass=93 fail=0`（`:1762`），`WARNING` 15 行。
- `R49W5M1Probe` 800：exit 0，elapsed 20785 ms，3094 行；`:536 R49 VALUES ... pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；`:537 battleHash=9C054AD5209480E2 battleLen=1068`；`:2425 SUMMARY pass=144 fail=0`。
- `R49W5M1Probe` 1280-Wide：exit 0，elapsed 25172 ms，3091 行；`:536` VALUES 同值 91/0；`:537` DIGEST 同 `9C054AD5209480E2` len1068（**800↔1280 非 UI digest 完全一致**）；`:2425` SUMMARY 144/0。
- 与 R9 结果行比较（仅把 tag 子串替换回 R9 tag）：官方两窗各 93 条 `R93M2 PASS/FAIL` 行 **0 差异**；R49 两窗各 147 条 `R49 PASS/FAIL/VALUES/DIGEST` 行 **0 差异**。

**截图确定性（SHA256，whole-file）**

| 截图集 | 张数 | 与本席 R10 同窗 fresh 对比（R9 证据） | 与 R8 证据 |
| --- | ---: | ---: | ---: |
| `runs\w5r10vis_official_800\*.png` | 18 | 18/18 相同 | 18/18 相同 |
| `runs\w5r10vis_official_1280\*.png` | 18 | 18/18 相同 | 18/18 相同 |
| `runs\w5r10vis_m1_800\*.png` | 37 | 37/37 相同 | 未比 |
| `runs\w5r10vis_m1_1280\*.png` | 37 | 37/37 相同 | 未比 |

**目检（fresh 文件）**：`w5r10vis_official_800_16_award_screen_kernel_pult_real_art.png` = 完整 2× Kernel-pult 奖励包（玉米身/篮内 kernal/绿 husk，100 价，KERNEL-PULT 名，两行说明，NEXT LEVEL!）；`w5r10vis_official_1280_04a_start_sun_warning_modal.png` = 官方 EN `Warning` / `You haven't chosen any sun producing plants, are you sure you want to continue?`（两行）/ `YES` / `Re-pick`，深色全屏 dim、文字与按钮均在框内、无裁切。这两张与 R9 证据逐字节相同 → R9/R4 已做的像素 bbox 量测（例如 800 警告框 (169,204)-(630,385)、1280 (363,245)-(916,462)）对 fresh 图同样成立（本轮未重做 Python 量测）。

## 3. 新方法口径（如实）—— 本轮未执行新角度探针

按 `FIDELITY_GATES.md` §0.6，每轮"未找到 bug"都要报告换了什么新方法。本轮如实说：

- **可以计入的增量对照源只有"跨轮字节确定性"**：R10 fresh 官方 36/36 张 PNG 与 R8、R9 两轮独立验证的同一图逐字节相同（三连）；R10 fresh 110/110 张 PNG 与 R9 逐字节相同；R10 fresh 的 480 条结果行（93+93+147+147）tag 归一化后与 R9 逐行 0 差异。这证明"同输入同输出、无漂移"，但它**不是**新的观察角度 / 新随机种子 / 新窗口尺寸。
- **准备并已编译、但未执行的新角度**：`work\w5-m2-review10-visual-r141\scratchproj\src\Dev\W5Review10VisualProbe.cs`（scratch 由 R9 scratch 复制；src/tests 与 HEAD 同内容，仅 4 个文件 LF/CRLF 差异；build `scratch-build.log` **0 errors / 248 warnings**）。探针设计覆盖：
  1. **2560×1440 Wide**（桌面即为 2560×1440；逻辑 1066×600、~2.4× 物理缩放，`ContentOffset` 133）与 **2560×1440 Wide + HD**；
  2. **1920×1200 Wide（16:10）**（逻辑 960×600、`ContentOffset` 80、scale 2.0）；
  3. **1024×768 4:3 + HD**；
  4. **真实 `Input.ParseInputEvent` 驱动的 5-2 chooser 全链**：hover PUFF/FLOWER_POT tooltip、真实点选 6 卡（无日光/无花盆 → SUN → ROOF 两条警告）、Start down tap / up 静默、Re-pick、YES→ROOF、YES 确认进 Battle；之后真实 tick 清场至 KERNEL_PULT 奖励 → AwardScreen 2× art 物理矩形 → NEXT LEVEL 真实点击；新 seed **20261310**。
  5. 截图用于离线量测：警告 modal 边框 bbox、奖励黄像素 bbox、各窗截图向下采与官方 800/1280 的 MAE、HD 缓存帧 SHA 对照。

  但 03:58 收到 lead 指示"**请立即落盘最终报告并给结论；不再扩跑**"，**该探针未执行**、未产生截图/日志；它的断言不进入本报告结论，也不充当"新方法 PASS"证据。（续跑命令见 §6。）

**因此本轮结论的准确口径**：**产品级 PASS**（HEAD ≡ R9 审定的产品代码；fresh 双窗官方 M2 93/0 ×2、5-1 边界 144/0 ×2、110/110 PNG 与 R9 逐字节一致；无新 FAIL），但按门禁 §0.6 的"第十轮换了新方法"未以实跑满足。是否把本轮计为连续第三轮 clean，请 lead 依据门禁口径决定：可授权续跑已编译探针（§6）或另派 fresh 席换角度。

## 4. 5-2 / 5-1 边界的具体覆盖（本轮 fresh 官方探针）

- 官方 `R93W5M2Probe` 93 项在 800 与 1280-Wide 两窗全过，明细与 R9 逐项同值（tag 归一化 0 差异）：5-2 数据 v3/roof5/chooser 10 required6 pool34 末位 FLOWER_POT；fresh Intro→Chooser（34 卡、无 KERNEL_PULT）；EN tooltip `Nocturnal - sleeps during day` / `Not recommended for level`；FLOWER_POT 推荐 tooltip 39、PUFF warning tooltip 50；无花盆/无日光两条官方 EN 警告顺序 YES→ROOF、Re-pick、键盘 Y/N/Esc/Enter、真实 pointer 语义；4 列 20 盆、买盆/叠种；finished W5 replay 停用回落 34/33；R99 KERNEL_PULT 首通奖励（Cornpult art）到 AwardScreen。
- 官方 `R49W5M1Probe`：800 与 1280-Wide 各 144/0，VALUES 91/0 同值（25 盆、Cabbage 命中 230、盾 1100、Bungee 波 [5,9]、sky2、releasedDrops1、FLOWER_POT 奖励、savedLevel42、hasFlowerPot=True），DIGEST 两窗同 `9C054AD5209480E2` len1068 → 5-1 边界未受 docs-only 改动影响。
- R99 之后的 HEAD 相对 R9 基线只有 REVIEW9 三份 docs（§1），以上结果与 R9 一致属预期；本轮没有观察到任何新画面/新坐标/宽屏回归。

## 5. 诚实边界 / 未做

- **未执行** `W5Review10VisualProbe`：本轮没有新的窗口尺寸（2560×1440 / 1920×1200 / 1024×768+HD）、没有新 seed、没有真实 Input chooser 全链的新证据。R9 的 HD 800/1280、1920×1080 Wide、1024×768 4:3、AwardScreen 真实 Input 路径仍是上一轮证据，本轮未复跑。
- 未做：Core/golden/selftest/validate-data/CoordinateGate/LevelIdGate（其他席/lead）、音频（runner `--mute`，只看既有 CueLog 结果行）、CN locale（profile 为 EN；R2 OBS-01 的 `-Locale en` 覆盖 CN 段口径未重测）、全屏、真实 OS 鼠标 hover（OBS-9-V-01 沿用）、4-1 之前与第四大关旧全量、W5 finished replay/pool49（W5_SCOPE 明确 deferred）。
- 官方探针仍为确定性清场（`KillActorWithLoot` 等，探针内部），不是玩家自然打穿；本轮只复跑，未改写。
- 本席只写仓外 `DSH工作区` 与仓内本文件；scratch 与 build 产物均在仓外，未触碰主仓 build。落盘时主仓 `git status --short` = 并行席 `docs/INDEPENDENT_W5_M2_REVIEW10_DATA_R141.md` + 本文件（均 untracked）。

## 6. 复现命令与证据索引

```powershell
# runner = R9 同款副本（仅 --locale/--lang 固定 profile，避开 R2 OBS-01 的 CN 段覆盖）
pwsh -NoProfile -File work\w5-m2-review10-visual-r141\runner-nolocale.ps1 -Tag w5r10vis_official_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 420 -NoBuild
pwsh -NoProfile -File work\w5-m2-review10-visual-r141\runner-nolocale.ps1 -Tag w5r10vis_official_1280 -Locale profile -Resolution 1280x720 -Wide -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 420 -NoBuild
pwsh -NoProfile -File work\w5-m2-review10-visual-r141\runner-nolocale.ps1 -Tag w5r10vis_m1_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 420 -NoBuild
pwsh -NoProfile -File work\w5-m2-review10-visual-r141\runner-nolocale.ps1 -Tag w5r10vis_m1_1280 -Locale profile -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 420 -NoBuild

# 已编译但【未执行】的新角度探针（若 lead 授权续跑；首次运行未经调试，可能需按结果微调）
pwsh -NoProfile -File work\w5-m2-review10-visual-r141\run-scratch10.ps1 -Tag w5r10vis_indep_2560 -Resolution 2560x1440 -Wide -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File work\w5-m2-review10-visual-r141\run-scratch10.ps1 -Tag w5r10vis_indep_2560hd -Resolution 2560x1440 -Wide -Hd -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File work\w5-m2-review10-visual-r141\run-scratch10.ps1 -Tag w5r10vis_indep_1920x1200 -Resolution 1920x1200 -Wide -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File work\w5-m2-review10-visual-r141\run-scratch10.ps1 -Tag w5r10vis_indep_1024hd -Resolution 1024x768 -Hd -TimeoutSec 600 -NoBuild
```

| 证据（相对 `D:\all\项目\DSH工作区`） | 关键值 |
| --- | --- |
| `runs\w5r10vis_official_800\run.log` | 2110 行 / SHA16 `9DF2F61D498D9FEC`；SUMMARY `:1754` 93/0；WARNING 15；18 PNG 同 R9 且同 R8 |
| `runs\w5r10vis_official_1280\run.log` | 2114 行 / `4244AC76C326701C`；SUMMARY `:1762` 93/0；WARNING 15；18 PNG 同 R9 且同 R8 |
| `runs\w5r10vis_m1_800\run.log` | 3094 行 / `EDE7906A3174B784`；VALUES `:536` 91/0；DIGEST `:537` 9C05… len1068；SUMMARY `:2425` 144/0；37 PNG 同 R9 |
| `runs\w5r10vis_m1_1280\run.log` | 3091 行 / `A31845CAF9F8BD19`；`:536,:537,:2425` 同值；37 PNG 同 R9 |
| 对照基线（R9） | `runs\w5r9vis_official_{800,1280}\*.png`（18+18）、`w5r9vis_m1_{800,1280}\*.png`（37+37）；`runs\w5r8vis_official_{800,1280}\*.png`（18+18） |
| runner / scratch | `work\w5-m2-review10-visual-r141\runner-nolocale.ps1`（R9 副本）、`run-scratch10.ps1`、`scratch-build.log`（0 errors / 248 warnings）、`scratchproj\src\Dev\W5Review10VisualProbe.cs/.tscn`（**未执行**） |
| fresh 目检图 | `runs\w5r10vis_official_800\w5r10vis_official_800_16_award_screen_kernel_pult_real_art.png`、`runs\w5r10vis_official_1280\w5r10vis_official_1280_04a_start_sun_warning_modal.png` |
| 行锚（HEAD） | `src\Dev\R93W5M2Probe.cs:198`（官方探针自设 800×600 / 1280×720）、`:30` Seed 20261225；`src\Dev\R49W5M1Probe.cs:285`（自设窗口）；`src\UI\WidescreenLayout.cs:86-98,136-163`（内容偏移/显示模式） |

## 7. 最终判定

**W5-M2 第十轮视觉 / 坐标 / 宽屏席，审定 HEAD `a860453`，首通范围：产品级 PASS；新视觉 / 坐标 / 宽屏 FAIL=0。** 依据：HEAD 相对 R9 PASS（`dfc65bb`）仅新增 3 份 review docs；fresh 官方 R93W5M2Probe 800/1280-Wide 各 **93/0**、官方 R49W5M1Probe 800/1280-Wide 各 **144/0**（VALUES 91/0、DIGEST 两窗同 `9C054AD5209480E2`）；fresh 截图 110/110 对 R9 逐字节相同（官方 36/36 对 R8 亦同），结果行 480 条逐行 0 差异；未见新 FAIL。**口径保留**：本轮没有成功执行新角度探针（lead 停令），按 `FIDELITY_GATES` §0.6 的"新方法"要求，本轮只能算 fresh 复验 + 字节确定性确认；是否计为连续第三轮 clean 请 lead 决定（可续跑 §6 的已编译探针或另派 fresh 席）。
