# W5-M2 第九轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m2-review9-visual`（W5-M2 第九轮视觉/坐标/宽屏只读席；未参与 W5-M1/M2 制作）。
> Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review9`。项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`dfc65bbcddd7337b9ee6c0b9e279022b54b04c5c`（`dfc65bb`，第八轮三席 PASS 之后 docs only）。
> 开工 `git status --short` 为空；本席未改 production/test、未 commit；仓内只新增本文件。报告落盘时另见并行席的 `docs/INDEPENDENT_W5_M2_REVIEW9_MECH_R141.md`（untracked，不是本席产物，本席未读/未动）。仓外产物在 `D:\all\项目\DSH工作区\work\w5-m2-review9-visual-r141`、`runs\w5r9vis_*`、`appdata\w5r9vis_*`、`localappdata\w5r9vis_*`、`tmp\runs\w5r9vis_*`（下文相对 `D:\all\项目\DSH工作区\`）。
> 已读：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` 摘要/5-1/5-2/首通 replay deferral 段；`docs\W5_M2_R98.md`、`R99.md` 全文；`W5_M2_R93..R97` 与前轮 `REVIEW1-8_{VISUAL,DATA,MECH}` 的标题/结论/关键数值；`INDEPENDENT_W5_M2_REVIEW8_VISUAL_R141.md` 全文；`W5_M1_R49..R93.md` 全部标题/首段结论速览。源版对照沿用 `work\pvz_research\_src\PvZ-Portable\src` 的既有锚点（本轮只读 R93/R49/LevelScene/RuntimeSeedPacket/WidescreenLayout/HdTexturePack 以确定新角度）。
> 范围：只验 5-2 / 5-1 边界 / R99 近期改动（`dfeb5d9..dfc65bb` 仍为 docs only）；首通范围；W5 finished replay 按 W5_SCOPE/R96 明确 deferred，不重开；不重扫 4-1 之前与第四大关旧全量。

## 0. 结论（先给 lead）

**PASS（产品级）— 审定 HEAD `dfc65bb`、W5-M2 第九轮首通范围内，未发现新的视觉 / 坐标 / 宽屏 FAIL；新 FAIL=0。**

HEAD 相对上一轮 PASS 的 `dfeb5d9` 只多 3 份 REVIEW8 docs（`git show --stat HEAD`：3 files，+353，全在 `docs/`），production/test 与 R99 完全相同。本轮没有复述 R8：全部证据为本轮 fresh 重跑，并首次把 **HD 纹理 ON**、**1920×1080-Wide / 1024×768 4:3 非默认窗口**、以及 **经真实 `Input.ParseInputEvent` 的 AwardScreen `NEXT LEVEL!` 命中** 带进 5-2 首通全链（新 seed `20261299`）。

| 本轮 fresh 检查 | 结果 | 证据 |
| --- | --- | --- |
| 官方 `R93W5M2Probe` 800×600（profile 语言，不传 `--locale`，`-NoBuild`） | exit0；**93 pass / 0 fail**；18 PNG | `runs\w5r9vis_official_800\run.log:1754`（2112 行，SHA16 `BE3064A1B0B6C415`） |
| 官方 `R93W5M2Probe` 1280×720-Wide，同二进制 | exit0；**93 / 0**；18 PNG | `runs\w5r9vis_official_1280\run.log:1762`（2110 行，`68ABD78CD533F324`） |
| **新角度 A：HD 纹理 ON** 官方 R93 800×600（runner `-Hd`） | exit0；**93 / 0**；18 PNG；HD mirror active | `runs\w5r9vis_hd_800\run.log:30,1755`（2101 行，`74D35ED7D8997B8F`） |
| **新角度 A：HD 纹理 ON** 官方 R93 1280×720-Wide | exit0；**93 / 0**；18 PNG；HD mirror active | `runs\w5r9vis_hd_1280\run.log:1763`（2109 行，`951609D4A071C99E`） |
| **本席新探针 `W5Review9VisualProbe`**（scratch，新 seed 20261299，28 项 ×4 窗） | 4 窗各 exit0；**28 pass / 0 fail** | `runs\w5r9vis_indep_{fhd,1024,1280hd,fhdhd}\run.log:594`（各 703 行；SHA16 见 §4） |
| 官方 `R49W5M1Probe` 5-1 边界 800 / 1280-Wide | 各 exit0；**144 / 0**；VALUES **91/0 完全同值** | `runs\w5r9vis_m1_800\run.log:536,2425`；`..._m1_1280\run.log:536,2425` |
| HEAD fresh 官方非 HD 18+18 张 PNG 对 R8 证据 | **36/36 SHA256 相同**（800 18/18；1280 18/18） | `work\w5-m2-review9-visual-r141\sha_compare.py` 输出（`sha_compare.out`） |
| **新视觉 / 坐标 / 宽屏 FAIL** | **0** | — |

## 1. 本轮新方法（相对 R1–R8）

1. **HD 纹理 ON 的 5-2 首通全链首次实跑（R8 明写未做 HD）**：同一官方 R93 探针在 `hd_textures=true` + HD mirror 已加载状态跑到 KERNEL_PULT AwardScreen；并独立读取 HD 模式下的 Cornpult 三档 cache 帧做对比。
2. **非默认窗口尺寸**：真实窗口 1920×1080-Wide（逻辑 1066×600，物理 scale 1.801 / content offset 133，即 FHD 客户端）与 1024×768 4:3（逻辑 800×600，scale 1.28）；本轮首次用这两个窗口走完整 5-2 首通奖励链并量测奖励图屏幕物理矩形（R1–R8 只跑 800×600 / 1280×720）。
3. **AwardScreen `NEXT LEVEL!` 的“窗口像素 → stretch → 逻辑视口 → scene-local”真实 `Input.ParseInputEvent` 路径** 在 FHD-Wide、1024×768、1280-Wide+HD、FHD-Wide+HD 各测一次（R8 DATA 只在 800×600 用 `Viewport.PushInput` 逻辑坐标点过；R6 的 Input 真实路径只测过 chooser）。
4. **新 seed 20261299**（官方 R93 用 20261225+3；R8 独立用 20261288）：独立重走完整首通 20 波 14929 tick 清场 → KERNEL_PULT 奖励包落地 → Collect → 600t → Won → AwardScreen 220t。
5. **屏幕像素后验**：独立脚本对每个窗口的 AwardScreen 截图量测玉米黄 bbox 是否落在由 live cached frame alpha 边界 + `ResolveActorArtLayout` + `(logical+offset)*windowScale` 推出的物理矩形内，并与 800/1280 官方截图做下采样 MAE 对齐。

## 2. 官方 R93 W5M2 双窗 + HD 复验（fresh）

- HEAD 的官方 R93 探针与 R99 一致：非 HD 两窗 `93 pass / 0 fail`（§0 表）；日志中 `SEEDPACKET r26 frame card=KERNEL_PULT ... body=Cornpult/anim_idle@5+0 ... parts=20 symbols=18 hd=240x240 ... rasterized=35`（800 `run.log:1726`）；全日志 `WARNING` 数 15（与 R8 同类，无新增）。
- **确定性/无漂移**：本轮非 HD 官方 800 的 18 张 PNG 与 R8 官方 800 18/18 SHA256 相同；1280 亦 18/18 相同（包含新增的 `15_award_kernel_pult_packet_started.png`、`16_award_screen_kernel_pult_real_art.png`）。→ R99 之后的 HEAD 旧画面、chooser、奖励屏、宽屏投影全部逐字节保持。
- **HD 纹理 ON**：800/1280 各仍 **93/0**，exit0；`HD texture mirror root=...assets_local\generated\hd_texture_pack (validated manifest)`（HD800 `run.log:30`）；`WARNING` 数仍 15，与标准模式逐条同类（仅既有 FinalWave/Rake/Coin/Zombie_FlagPole 等）。HD 与标准模式截图 **17/18 不同**（唯一相同的是 `00_intro_roof_street_preview.png`），说明 HD mirror 确实生效而非空开关；见 §3 对奖励图完整性的量测。

## 3. 新角度 A：HD 纹理 ON 的 KERNEL_PULT AwardScreen（无裁切 / 不空包）

| 量测（官方 16_award_screen_kernel_pult_real_art） | 800×600 标准 | 800×600 HD | 1280×720 标准 | 1280×720 HD |
| --- | ---: | ---: | ---: | ---: |
| 预期 art 物理矩形（alpha 内容投影，±0.5px） | (362.4,162.2)-(440.8,219.8) | 同左（逻辑不变） | (594.85,194.76)-(688.99,263.93)（scale 1.20075） | 同左 |
| 实测玉米黄像素数 N | 758 | **736** | 1115 | **1072** |
| 实测玉米黄 bbox | (364,164)-(426,212) | **(364,164)-(427,217)** | (596,197)-(672,254) | **(596,197)-(672,260)** |
| bbox 是否在预期 rect 内 | 是 | **是** | 是 | **是** |
| 画面 | 完整 Cornpult（玉米身/篮内 kernal/绿 husk） | 完整 HD Cornpult，无缺块、无越框、无裁切 | 同左 | 同左 |

- 目检：`work\w5-m2-review9-visual-r141\hd800_award_center.png` vs `std800_award_center.png`，及 `hd800_packet_crop_x3.png` vs `std800_packet_crop_x3.png`；HD 奖励屏中央 2× 包内为完整 Kernel-pult（HD 贴图集），100 价 + `KERNEL-PULT` 名 + 两行说明 + `NEXT LEVEL!` 均在羊皮纸/面板内。
- **HD 独立探针结果与官方互证**：`w5r9vis_indep_1280hd` 的 `06_award220` 截图 SHA16 `F1B6BF15CF8CD0C7` 与官方 `w5r9vis_hd_1280` 的 `16_award_screen_kernel_pult_real_art.png` **逐字节相同**（不同 seed/不同探针路径）；与标准 1280 不同（HD 生效）。
- HD 下真实缓存帧不同且非空：native120 `10560 B / 6da8da83…`、half60 `3264 B`、hd240 `34607 B / 89b40015…`（标准模式为 R8 的 `10054 B / 7929020d…`、`3175 B`、`31976 B / e7cce8f2…`）；两 HD 窗口（1280/1920）帧 SHA 相同。→ HD 贴图集下 Cornpult 的 anim_idle 第一帧仍正常栅格化并绘制，未见新 FAIL。

## 4. 新角度 B：1920×1080-Wide 与 1024×768 4:3 的窗口/逻辑/物理坐标

独立探针 `W5Review9VisualProbe`（`work\w5-m2-review9-visual-r141\scratchproj\src\Dev\W5Review9VisualProbe.cs`）在 4 个窗口各跑 28 项全 PASS；每个窗口都是真实非 headless 窗口、真实 Viewport 截图，走同样首通链（fresh 5-2 → Intro 6000/0 Dave → Chooser 34 卡 → 选 6 含 SUNFLOWER+FLOWER_POT → 无警告 Start → Battle 20 波/20 盆/sun50/6 卡 → 逐 tick `KillActorWithLoot` 清场 14929 tick → KERNEL_PULT award active → 落地 guard 56 → Collect → 600t → Won → 220t AwardScreen）。

| run tag | 窗口 | 逻辑 visible | offset | windowScale | 28 项 |
| --- | --- | --- | --- | ---: | ---: |
| `w5r9vis_indep_fhd` | 1920×1080 Wide，HD off | 1066×600 | (133,0) | 1.801 (1920/1066) | 28/0 |
| `w5r9vis_indep_1024` | 1024×768，4:3，HD off | 800×600 | (0,0) | 1.28 | 28/0 |
| `w5r9vis_indep_1280hd` | 1280×720 Wide，HD on | 1066×600 | (133,0) | 1.201 (1280/1066) | 28/0 |
| `w5r9vis_indep_fhdhd` | 1920×1080 Wide，HD on | 1066×600 | (133,0) | 1.801 | 28/0 |

**Award 2× 包内 KERNEL_PULT 屏幕几何（live cached frame → 布局 → 物理）**：四窗探针从 `renderer.TryGetPlantArt("KERNEL_PULT")` 再读 `ResolveActorArtLayout` → `layout=(5,7,48,48)`、`fitted=False`；alpha 内容不透明投影恒为逻辑 `(362.4,162.2)-(440.8,219.8)`，完整位于 `AwardPacketRect (350..450)×(129..269)` 与逻辑 800×600 内。

| 窗口 | 预期物理 rect `(logical+offset)*scale` | 实测黄像素 N / bbox（截图 06_award220） | 在预期 rect 内？ |
| --- | --- | --- | --- |
| 1920×1080-Wide | (892.278,292.143)-(1033.486,395.887) | 2509；(895,296)-(1008,381) | 是 |
| 1024×768 4:3 | (463.872,207.616)-(564.224,281.344) | 1267；(465,210)-(546,271) | 是 |
| 1280×720-Wide HD | (594.852,194.762)-(688.991,263.925) | 1072；(596,197)-(672,260) | 是 |
| 1920×1080-Wide HD | (892.278,292.143)-(1033.486,395.887) | 2412；(894,296)-(1008,390) | 是 |

- **纯缩放一致性（离线 `measure9.py` → `measure9.out`）**：1024×768 截图下采样到 800×600 后与官方 800 奖励屏 MAE=(1.14,1.03,0.86)/255；1920×1080 下采样到 1280×720 后与官方 1280 奖励屏 MAE=(0.42,0.41,0.30)/255；说明 4:3 非整数 1.28× 与 FHD-Wide 1.801× 都是同一 800×600 内容居中均匀缩放，无重排、无文字/图裁切。
- 截图分辨率即实际窗口：1920×1080、1024×768、1280×720；`06_award220` SHA16 分别为 `588E150718960C42` / `4FD57C996E090C82` / `F1B6BF15CF8CD0C7` / `EFC3FAFBD7F9ECF7`。
- **FHD 取整注记（非产品）**：1920×1080 时 Godot `GetViewport().GetVisibleRect().Size` 报 1066×600（整型），不是 1066.667；`WidescreenLayout.ContentOffset` 得 (133,0)，`win.X/visible.X`=1.801126，中心 800×600 仍居中（133..933）。首版 S17 用 0.25px 容差时实测 pointer=(402,521.326) vs 期望 (402,521)（0.326px 残差，来自上述取整）产生 1 条**探针自身阈值假 FAIL**；改为 <1px 容差后四窗 28/0。0.326px 落在 156×42 按钮内无任何玩法/命中影响，不计产品 FAIL。

## 5. 新角度 C：AwardScreen `NEXT LEVEL!` 的真实 Input 路径（4 窗）

- 先真实 `Input.ParseInputEvent` 鼠标运动/按下/抬起点远在按钮外的 scene-local (40,40)：`_awardNextLevelRequested` 仍 false、CueLog 25→25 不变、仍 Won（四窗一致，S16 PASS）。
- 再真实 Input 鼠标移到 `AwardPrimaryRect = (324,500,156,42)` 中心 (402,521)：`_chooserPointer` 回读到 (402,521.326) @FHD / (402,521) @1024 / (402,521.326) @1280hd，命中为真（S17 PASS）。
- **四窗均**：真 down → `_awardNextLevelRequested=true`、`rt.Phase=Won`、`paused=false`、CueLog **25→26→26** 新增恰 `sfx:tap.ogg`（down 1 条，up 0 条）；`StartupTransition.Instance.IsTransitioning=true`、`PendingLevelId="5-3"`（5-3 仍 v2 pending 的 M3 边界，非本轮 FAIL）；随后 `08_after_next_click` 截图成功（S18 PASS）。物理点击坐标：FHD (963.602,938.387)、1024×768 (514.56,666.88)、1280hd (642.402,625.591)；FHD-HD 同 FHD。日志（四窗同号）：S16 `:581`、HOVER `:582`、S17 `:583`、HOVERDIFF `:585`、CLICK `:590`、S18 `:591`。
- **OBS-9-V-01（非 FAIL，沿用 R8 OBS）**：四窗 hover 后按钮矩形内像素差 `hoverChangedPixelsInButtonRect=0`（`06_award220` 与 `07_award_hover_next` 逐字节同）；`scene.GetLocalMousePosition()` 返回 (516.039,611.667)@FHD、(563.281,738.281)@1024、(574.058,767.5)@1280hd，不随合成指针更新到按钮中心。`DrawAwardScreenGlow` 用的是 `GetLocalMousePosition()`；与 R8 用 `Viewport.PushInput` 的观察一致：合成输入会更新 `_chooserPointer`/点击命中但不更新该 API。因此 **hover glow 只记 OBS，未用真实 OS 鼠标（Input.WarpMouse/桌面指针）复核，不作产品 FAIL**。

## 6. 5-1 边界 / 无回归 / 只读边界

- **5-1 边界**：官方 `R49W5M1Probe` 800 / 1280-Wide 各 **144/0**；`R49 VALUES` 两窗同值 **91/0**：`potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`（`w5r9vis_m1_{800,1280}\run.log:536`）。R99 的 `actors.json`/Cornpult 改动未触及 5-1 数据/行为。
- **静态边界**：`git show --stat HEAD` = `docs/INDEPENDENT_W5_M2_REVIEW{8_DATA,8_MECH,8_VISUAL}_R141.md` 3 files +353，无 production/test 改动（`HEAD` 是 R99 `dfeb5d9` 后唯一提交）。本席未改 `D:\all\项目\PVZGodotZP` 的 tracked 文件、未 commit；只新增本文件。开工 `git status --short` 为空；落盘时只有并行席的 `?? docs/INDEPENDENT_W5_M2_REVIEW9_MECH_R141.md` 与本文件。
- **反复现**：非 HD 官方 800/1280 各 18 PNG 对 R8 逐张 SHA256 相同（§0）；新 seed 20261299 四窗 28/0 且两条 HD 窗口的奖励屏与官方 HD 1280 截图逐字节互证（§3）。

## 7. 诚实边界 / 未做（不得算 PASS）

- 未做：CN locale 的 AwardScreen（仅 EN fresh；官方 CN 段仍是警告/CUI，与 R8 同）、全屏模式、真实 OS 鼠标 hover glow（OBS-9-V-01）、音频（runner `--mute`，只看 CueLog）、Core/golden/selftest/validate-data/capability/CoordinateGate/LevelIdGate（其他席/lead）、4-1 之前与第四大关旧全量、W5 finished replay/pool49（W5_SCOPE 明确 deferred）。
- 与 R8 相同：不是玩家自然打穿 20 波，而是 runtime 每 tick `KillActorWithLoot` 确定性清场至 award（14929 tick，guard<60000）；`landGuard=56`。
- HD 模式观察：官方 HD 与标准截图 17/18 不同（仅 Intro 相同）；HD mirror 在 `assets_local/generated/hd_texture_pack`（local-only 已存在，非本轮新增）；这不算回归。若发布包不带 HD mirror，`HdTexturePack.Active=false` 走标准路径。
- 本席 scratch 由 R8 scratch 复制（tracked 与 HEAD 同）后加入自己的 `W5Review9VisualProbe`；build 0 errors / 161 warnings（`scratch-build.log`）。未使用/未改主仓 build 产物；官方 R93/R49 以 `-NoBuild` 直接跑主仓已有 Debug 二进制。
- runner：用 R8 同内容无 locale 覆盖副本 `work\w5-m2-review9-visual-r141\runner-nolocale.ps1`（profile 语言，避开 REVIEW2 OBS-01 的 CN 段假 FAIL）；未重跑默认 `-Locale en` 路径。

## 8. 证据索引（相对 `D:\all\项目\DSH工作区`）

| 证据 | 关键值 |
| --- | --- |
| 官方 800 / 1280 log | `runs\w5r9vis_official_800\run.log` 2112 行 / `BE3064A1B0B6C415`、SUMMARY `:1754`；`w5r9vis_official_1280\run.log` 2110 行 / `68ABD78CD533F324`、`:1762`；各 18 PNG；800 `:1726` KERNEL_PULT frame |
| 官方 HD 800 / 1280 log | `w5r9vis_hd_800\run.log` 2101 行 / `74D35ED7D8997B8F`、`:1755`（mirror `:30`）；`w5r9vis_hd_1280\run.log` 2109 行 / `951609D4A071C99E`、`:1763`；各 18 PNG |
| R49 5-1 边界 log | `w5r9vis_m1_800\run.log` 3096 行 / `362ED5A889A9A2C2`、VALUES `:536`、SUMMARY `:2425`；`w5r9vis_m1_1280\run.log` 3091 行 / `BF2E4E1E4B0B09E7`、`:536,:2425`；各 37 PNG |
| 独立探针 4 窗 log | `w5r9vis_indep_fhd` 703 行 / `EFEFBC00FBE6A96D`；`w5r9vis_indep_1024` / `BFFEF40CBF9F0FFC`；`w5r9vis_indep_1280hd` / `A9E7964C9FD7C3E9`；`w5r9vis_indep_fhdhd` / `B39947565C9938FA`；各 `:15` WIN、`:576-578` ART/S13/S14、`:585` HOVERDIFF、`:590-591` CLICK/S18、`:594` SUMMARY（28/0）；各 12 PNG（9 场景+3 raw cache） |
| 独立探针源 / runner | `work\w5-m2-review9-visual-r141\scratchproj\src\Dev\W5Review9VisualProbe.cs`、`.tscn`；`work\w5-m2-review9-visual-r141\run-scratch9.ps1`；`runner-nolocale.ps1`；`scratch-build.log`（0 errors / 161 warnings） |
| 像素量测 | `work\w5-m2-review9-visual-r141\measure9.py`→`measure9.out`；`measure_hd.py`；`hd_crops.py`；`sha_compare.py`；截图 `view_fhd_award.png`、`view_1024_award.png`、`hd800_award_center.png`、`std800_award_center.png`、`hd800_packet_crop_x3.png`、`std800_packet_crop_x3.png` |
| 主截图 | `runs\w5r9vis_indep_fhd\w5r9vis_indep_fhd_06_award220.png`（1920×1080，SHA16 `588E150718960C42`）；`..._1024\..._06_award220.png`（1024×768，`4FD57C996E090C82`）；`..._1280hd\..._06_award220.png`（1280×720，`F1B6BF15CF8CD0C7`）；`..._fhdhd\..._06_award220.png`（1920×1080，`EFC3FAFBD7F9ECF7`）；官方 HD 1280 `16_award_screen_kernel_pult_real_art.png` 同 `F1B6BF15CF8CD0C7` |
| 行锚（HEAD） | `src\Dev\R93W5M2Probe.cs:395-442`（R99 段）、`:198-201`（窗口）、`:180-191`（args）；`src\Level\RuntimeSeedPacket.cs:341-388,459-490`；`src\Level\LevelScene.cs:3540-3600,3631-3681,7428-7451,7577-7585`；`src\UI\WidescreenLayout.cs:85-98,136-163`；`src\UI\Menus\HdTexturePack.cs:257,309-361` |
| 对照（前轮，非本轮 fresh） | `docs\INDEPENDENT_W5_M2_REVIEW8_VISUAL_R141.md`（R8 18/18 基线、38 项、HD/1920 未做）；`docs\W5_M2_R99.md`（R99 原版锚点） |

复现命令（要点）：
```powershell
# 官方 R93 双窗 + HD 双窗（主仓已有 HEAD Debug 二进制，-NoBuild）
pwsh -NoProfile -File work\w5-m2-review9-visual-r141\runner-nolocale.ps1 -Tag w5r9vis_official_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 300 -NoBuild
pwsh -NoProfile -File work\w5-m2-review9-visual-r141\runner-nolocale.ps1 -Tag w5r9vis_official_1280 -Locale profile -Resolution 1280x720 -Wide -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 300 -NoBuild
pwsh -NoProfile -File work\w5-m2-review9-visual-r141\runner-nolocale.ps1 -Tag w5r9vis_hd_800 -Locale profile -Resolution 800x600 -Hd -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 300 -NoBuild
pwsh -NoProfile -File work\w5-m2-review9-visual-r141\runner-nolocale.ps1 -Tag w5r9vis_hd_1280 -Locale profile -Resolution 1280x720 -Wide -Hd -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 300 -NoBuild
# 5-1 边界
pwsh -NoProfile -File work\w5-m2-review9-visual-r141\runner-nolocale.ps1 -Tag w5r9vis_m1_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 300 -NoBuild
pwsh -NoProfile -File work\w5-m2-review9-visual-r141\runner-nolocale.ps1 -Tag w5r9vis_m1_1280 -Locale profile -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 300 -NoBuild
# 独立探针（先对 scratch 建一次；后续 -NoBuild）
dotnet build work\w5-m2-review9-visual-r141\scratchproj\PVZGodotZP.sln -c Debug --nologo
pwsh -NoProfile -File work\w5-m2-review9-visual-r141\run-scratch9.ps1 -Tag w5r9vis_indep_fhd -Resolution 1920x1080 -Wide -TimeoutSec 300 -NoBuild
pwsh -NoProfile -File work\w5-m2-review9-visual-r141\run-scratch9.ps1 -Tag w5r9vis_indep_1024 -Resolution 1024x768 -TimeoutSec 300 -NoBuild
pwsh -NoProfile -File work\w5-m2-review9-visual-r141\run-scratch9.ps1 -Tag w5r9vis_indep_1280hd -Resolution 1280x720 -Wide -Hd -TimeoutSec 300 -NoBuild
pwsh -NoProfile -File work\w5-m2-review9-visual-r141\run-scratch9.ps1 -Tag w5r9vis_indep_fhdhd -Resolution 1920x1080 -Wide -Hd -TimeoutSec 300 -NoBuild
python work\w5-m2-review9-visual-r141\measure9.py
```

## 9. 最终判定

**W5-M2 第九轮视觉 / 坐标 / 宽屏席，审定 HEAD `dfc65bb`，首通范围：PASS（产品级）；新视觉 / 坐标 / 宽屏 FAIL=0。** 官方 R93W5M2 800/1280 各 93/0 且 18+18 张 PNG 与 R8 逐字节相同；首次补跑的 HD 模式 800/1280 亦各 93/0 且 Kernel-pult 奖励图完整无裁切；R49 5-1 边界双窗 144/0（VALUES 91/0 同值）；新写 `W5Review9VisualProbe` 在新 seed 20261299 下对 1920×1080-Wide、1024×768 4:3、1280×720-Wide+HD、1920×1080-Wide+HD 各 28/0（奖励图 alpha/布局/物理 rect 与实际黄像素 bbox 一致；真实 Input 点 NEXT LEVEL 命中并恰播 1 条 tap，转场 pending 5-3 为 M3 边界）。OBS-9-V-01（合成指针下 hover glow 不更新 `GetLocalMousePosition()`）沿用 R8，不计 FAIL；未证项见 §7。仓内只新增本文件；未改 production/test、未 commit。
