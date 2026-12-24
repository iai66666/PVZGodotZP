# W5-M2 第八轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m2-review8-visual`（W5-M2 第八轮视觉/坐标/宽屏只读席；未参与 W5-M1/M2 制作）。
> Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review8`。项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`dfeb5d92fc021b012cb68bc53ab8c86cb4fd032e`（`dfeb5d9`，R99 Kernel-pult 奖励 Cornpult art）。
> 开工 `git status --short` 为空；本席未改 production/test、未 commit；仓内只新增本文件（另席并行的 `INDEPENDENT_W5_M2_REVIEW8_MECH_R141.md` 不是本席产物）。仓外产物在 `D:\all\项目\DSH工作区\work\w5-m2-review8-visual-r141`、`runs\w5r8vis_*`、`appdata\w5r8vis_*`、`localappdata\w5r8vis_*`、`tmp\runs\w5r8vis_*`（下文相对 `D:\all\项目\DSH工作区\`）。
> 已读：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` 的 5-2 行（L50）、首通/replay deferral（L37 等）与 5-1/5-2 段；`docs\W5_M2_R98.md`、`R99.md` 全文；`R93..R97` 沿用前轮已读的关键结论（本轮不重读全文）；`INDEPENDENT_W5_M2_REVIEW7_VISUAL_R141.md` 全文；`R99` 全量 diff（`git show HEAD`）；`W5_M1_R49..R93` 既结论（本轮只跑 R49 边界探针，不重研 M1）。
> 范围：只验 5-2 / 5-1 边界 / R98–R99 近期改动（本轮改动实质只有 R99 的 P_35 art metadata + 探针/测试）；首通范围；W5 finished replay 按 W5_SCOPE 明确 deferred；不重扫 pre-4-1 与第四大关旧全量。

## 0. 结论（先给 lead）

**PASS（产品级）— 审定 HEAD `dfeb5d9`、W5-M2 第八轮首通范围内，未发现新的视觉 / 坐标 / 宽屏 FAIL；新 FAIL=0。**
上一轮 R7-DATA-01（5-2 首通 AwardScreen Kernel-pult 空包）已由 R99 修复并双窗实图验证：2× 奖励包中央为完整真实 Kernel-pult（Cornpult reanim anim_idle 第一帧，kernal 在投石篮、butter 隐藏），800×600 与 1280×720-Wide 均居中、无裁切、无空包。

| 本轮 fresh 检查 | 结果 | 证据 |
| --- | --- | --- |
| 官方 `R93W5M2Probe` 800×600（profile 语言，不传 `--locale`，`-NoBuild` 前已 build HEAD） | exit0；**93 pass / 0 fail**；18 PNG | `runs\w5r8vis_official_800\run.log:1754`（2106 行） |
| 官方 `R93W5M2Probe` 1280×720-Wide，同二进制 `-NoBuild` | exit0；**93 / 0**；18 PNG | `runs\w5r8vis_official_1280\run.log:1762`（2114 行） |
| 本席新写独立探针 `W5Review8VisualProbe`（新 seed 20261288，38 项 ×2 窗） | 各 exit0；**38 pass / 0 fail** | `runs\w5r8vis_indep_800\run.log:594`；`..._1280\run.log:594` |
| 官方 `R49W5M1Probe` 5-1 边界 800 / 1280-Wide | 各 exit0；**144 / 0**；VALUES **91/0 同值** | `runs\w5r8vis_m1_{800,1280}\run.log:2425`；VALUES `:536` |
| HEAD fresh 官方旧 16+16 张 PNG 对 R7 证据 | **32/32 SHA256 相同** | `Get-FileHash` 两两比对（新 15/16 为本轮 R99 新增，无旧件可比） |
| 新 AwardScreen 800 vs 1280 同一内容缩放/居中 | 宽屏内容区回采 800 后中央面板 MAE≈2.0/255；t220 两窗各自与官方 16 逐字节相同 | `work\w5-m2-review8-visual-r141\measure8.out` |
| **新视觉 / 坐标 / 宽屏 FAIL** | **0** | — |

R99 改的是 P_35 `reanim/bodyRate/blink/shadow` 美术 metadata（status 仍 `dataOnly`，无 shooter，5-2 pool 仍 34 不含 KERNEL_PULT，5-3 仍 v2 pending）；除新增的奖励包植物图外，本轮所有旧画面与 R7 逐字节一致。

## 1. 本轮新方法（相对 R1–R7）

1. **导出真实缓存帧并核对 alpha 边界 → 屏幕几何（首次）**：新探针用 `RuntimeSeedPacketRenderer.TryGetPlantArt("KERNEL_PULT")` 拿真实 `NativeFrame(120×120)`/`HalfFrame(60×60)`/`HighResolutionFrame(240×240)`，保存原帧 PNG；用 alpha 通道独立重算 bbox（不引用作者结论），并与 `ResolveActorArtLayout` + `AwardPacketRect` 推出的屏幕矩形对账；再在官方截图上做黄色像素连通/包围盒量测，三层一致。
2. **新 seed 20261288**（官方/前轮用 20261225→+3=20261228）：独立走“真实 5-2 首通 6 选 → 20 波 20 盆 14930 tick 清场 → KERNEL_PULT 奖励包落地 → Collect → 600 tick → Won → AwardScreen”，双窗均 38/0；tick 220 的 AwardScreen 与官方不同 seed 的截图逐字节相同（该屏与 seed 无关）。
3. **AwardScreen 8 个时间点扫描（首次）**：AwardScreenTicks = 1/30/90/150/179/180/220/330 各截 1 帧（双窗 16 张），验白闪淡出层在 179→180 恰好消失，180/220/330 逐字节相同（图不抖、不消失、不再变）；实测全屏平均亮度从 254.7 单调降到 126.34。
4. **奖励包“已落地”截图（首次）**：官方 R99 只在 award 刚激活（出生）时截图；本席另在 `LevelAwardLanded=true` 后截图（800/1280），确认屋顶上的待拾取 50×70 种子包同样显示 Kernel-pult 图 + 黄色拾取箭头，不空包；随后才 CollectLevelAward。
5. **宽屏一致性反投影**：把 1280×720 宽屏截图的 800×600 内容区（x=160..1120，y=0..720）LANCZOS 回采到 800×600 与 800 截图逐区比 MAE；中央面板 mean abs diff=(2.01,1.77,1.53)/255、art rect=(3.81,4.06,2.44)/255、整屏=(4.59,3.91,2.72)/255（整屏差主要来自 R107 宽屏背景横向延展）；证明宽屏是同一 AwardScreen 内容按 (content+133)×1.2 缩放居中而非重排/裁切。
6. **回原版对照预期外观**：从 `work\w5-r99-assets\en\images\packet_plants.png`（650×70）取原版预烘 `SEED_KERNELPULT` cel9（10 格：x=450..500），放大到 8×；与本席 800 奖励屏包内图 4×放大（`work\...\ours_award800_packet_x4.png`）并排目检：同样的黄色玉米身、绿色 husk、棕黄投石篮内是黄色“kernal”而不是方块黄油。

## 2. KERNEL_PULT Award art 双窗实图（R99 主验）

### 2.1 官方新段与渲染实际路径

- 双窗官方 R99 段逐项 PASS（800 `run.log:1725-1752`；1280 同段 `:1734-1760`）：真实 5-2 选卡→Battle 20 波→KERNEL_PULT award→Collect→Won(600)→存档 42→43/unlocks 35→36/KERNEL_PULT 恰 1 次/AdventureFinished=false/next=5-3 v2 pending→AwardScreen at220t。
- 800 日志 `SEEDPACKET r26 frame card=KERNEL_PULT kind=actor actor=P_35 body=Cornpult/anim_idle@5+0 (animTime=0) ... parts=20 symbols=18 hd=240x240 key=0c95fd3aad7a7218 rebuild=first ...`（`:1726`）；1280 同（`:1734`，仅 source key 不同）。`REANIM loaded Cornpult fps=12 frames=77 tracks=26 anims=5`（800 `:1725`）。全日志无 `no plant reanim for card=KERNEL_PULT` / `no-reanim:KERNEL_PULT` / 新 WARNING（两窗 WARNING 仅既有的 Rake/FinalWave/Coin/Zombie_FlagPole 等 15 行，与上轮同类）。
- 奖励屏走的是既有 fallback 路：`cards.json` 对 KERNEL_PULT 有 `actorCardArt` override（scaleX/Y 0.8, offset 8,6, sheetColumn 9, evidence 指原版 SeedPacket.cpp >1x: aScale .4, aOffsetX 13, aOffsetY 14）→ `_awardPlantPose` 按既有通用逻辑保持 null（探针断言 `pose=null`）→ `DrawAwardPacketFallback` → `RuntimeSeedPacketRenderer.Draw(...,350,129,2f)` → 真 Actor cached art。探针在 AwardScreen 画完后读 `LastIllustrationSource="reanim"`（不是 `sheet`、不是 base+price `none`；`RasterizedCount=35`）。
- 原版锚点：`SeedPacket.cpp:289-325`（>1x 用 SeedPacket_Larger + DrawSeedType）、`:401-405`（KERNELPULT aScale .4/off 13,14）、`AwardScreen.cpp:272-286`（`SetScale(2,2,350,129); DrawSeedPacket`）；`ReanimationLawn.cpp:85-97`（cache 帧先 `anim_idle` 再按 track 名隐藏 `Cornpult_butter`）、`:210-262`（`MakeCachedPlantFrame` 对普通植物用 `anim_idle`）；`Plant.cpp:453-455`（PlantInitialize 隐藏 `Cornpult_butter` 前缀）。

### 2.2 缓存帧、隐藏通道与布局（探针原始读数，双窗相同）

| 断言 | 实测值 |
| --- | --- |
| 缓存帧元数据 | `BodyDefinition=Cornpult`, `BodyAnimation=anim_idle`, `BodyStartFrame=5`, `BodyFramePosition=0`, `PartCount=20`, `ImageSymbols=18` |
| 关键符号 | 含 `IMAGE_REANIM_CORNPULT_KERNAL`；**不含** `IMAGE_REANIM_CORNPULT_BUTTER`；18 个符号见 `runs\w5r8vis_indep_800\run.log` 的 `KERNEL_PULT cached art` 行 |
| Native 120×120 | alpha bbox = **`(3,24)-(101,96)`**（宽98高72），与 `ContentLeft..ContentBottom` 同值；探针落盘 `..._kernel_art_native120.png`（10054 B） |
| Half 60×60 | alpha bbox `(1,12)-(51,48)`；3175 B |
| HD 240×240 | alpha>0 bbox `(5,48)-(202,192)`；alpha>0.03 像素 12455 / alpha≥0.9 像素 10253；31976 B；800 与 1280 两窗 **SHA256 相同**（native/half/HD 三份均相同） |
| Cornpult 定义 | textures=21 / MissingImageSymbols=0 / tracks=26 / anims=5；名字以 `Cornpult_butter` 开头的 track **仅 1 条且恰好等于 `Cornpult_butter`**，`p35.Reanim.HiddenTracks` 确含它 → 此资源精确/前缀匹配结果一致 |
| 尺寸/布局 | `ArtScaleX=1, ActorArtScaleX=0.8, ActorArtOffset=(8,6)`；`ResolveActorArtLayout` → `layout=(Left=5, Top=7, W=48, H=48)`, `Fitted=false`, `UseNativeFrame=true`；2× 包（AwardPacketRect=(350,129,100,140)）下 opaque content 屏幕矩形 = **`(362.4,162.2)-(440.8,219.8)`** |
| 宽屏映射 | 同内容物理矩形 = **`(594.48,194.64)-(688.56,263.76)`**，= `((contentX+133)*1.2, contentY*1.2)`，宽 94.08 高 69.12（=94.08×69.12，面积 ×1.44）；完整落于 1280×720 窗内 |
| 包含关系 | `(362.4,162.2)-(440.8,219.8)` 完整落于 `AwardPacketRect 350..450 × 129..269` 与 800×600 内容内 → **包内图无像素越出包框、不被裁切** |

### 2.3 屏幕像素量测（官方 16 PNG，两窗）

黄色判据（玉米粒/玉米身）：R≥185, G≥145, B≤125, R−B≥70, G−B≥45。

| | 800×600（seed 20261228） | 1280×720-Wide |
| --- | --- | --- |
| 期望 art rect（探针布局） | (362,162)-(441,220) | (594,195)-(689,264) |
| 实测黄色像素数 | **758** | **1115**（/758=1.47 ≈ 1.2²=1.44） |
| 实测黄色 bbox | **`(364,164)-(426,212)`** | **`(596,197)-(672,254)`** |
| bbox 是否在期望 rect 内 | 是 | 是（物理坐标恰为 800×1.2 加回采偏移） |
| 期望区 mean RGB | (184.3,199.4,125.5) | (184.2,199.2,124.8) |
| 目检 | 完整 Kernel-pult：黄色玉米身/绿 husk/棕黄投石篮内黄色 kernal/双眉/眼；100 价 + 绿底 `SeedPacket_Larger` 2× 包；非空包 | 同图完整、无遮字、无越窗；标题 `YOU GOT A NEW PLANT!`、名 `Kernel-pult`、说明 `Fling corn kernels and butter at zombies` 两行皆在羊皮纸内 |

- 两窗独立探针同一 seed 的 `award_t220` 与官方 `16_award_screen_kernel_pult_real_art.png` **SHA256 全同**（800：`27c557abe275c4d6…`；1280：`9813adfa7466c3de…`）→ 不依赖 seed / 探针路径一致。
- `work\...\orig_packet_cel9_x8.png`（原版预烘 cel9）与 `ours_award800_packet_x4.png` 并排目检：轮廓、配色、篮子中的 kernal 一致；说明“butter 隐藏、kernal 显示”的 R99 元数据结果与原版 ≤1× 预烘图观感一致（原版 >1× 走 reanim cache，见 §2.1）。

### 2.4 AwardScreen 时间轴（探针，双窗）与落地包

| AwardScreenTicks | layer 可见 | fadeLayer 可见 | 800 meanLuma | 800 黄色N | 1280 meanLuma | 1280 黄色N | 备注 |
| ---: | --- | --- | ---: | ---: | ---: | ---: | --- |
| 1 | true | true | 254.67 | 0（全白覆盖） | 254.71 | 0 | 白闪开头 |
| 30 | true | true | 233.81 | 0 | 234.05 | 0 | 淡出中 |
| 90 | true | true | 190.94 | 0 | 191.60 | 0 | 淡出中 |
| 150 | true | true | 147.80 | 808 | 148.97 | 1183 | art 已穿出，略偏白 |
| 179 | true | true | 127.22 | 759 | 128.57 | 1119 | 最后 1 tick fade 仍可见 |
| 180 | true | **false** | 126.34 | 758 | 127.73 | 1115 | fade 恰在此消失 |
| 220 | true | false | 126.34 | 758 | 127.73 | 1115 | 与官方16/t180/t330 **逐字节相同** |
| 330 | true | false | 126.34 | 758 | 127.73 | 1115 | 不抖/不变 |

- 探针两窗各断言 8 个 tick 的 `Phase=Won`、`_awardScreenLayer.Visible=true`、`_awardScreenFadeLayer.Visible==(tick<180)`；t180=其后完全稳定（t180/t220/t330 三张 SHA256 相同，800 `27c557ab…`、1280 `9813adfa…`）。读数见 `runs\w5r8vis_indep_{800,1280}\run.log` 的 `award screen tick` 行。
- 落地包（新截图 `runs\w5r8vis_indep_{800,1280}\*_award_packet_landed.png`）：屋顶待拾取 50×70 包内同样是 Kernel-pult 图（黄玉米 + 篮内 kernal + 100 价），上方有黄色向下拾取箭头，50 Sun HUD 正常；随后 CollectLevelAward→600 tick→Won。目检 800 与 1280 两窗均正常（无空包、无错位/裁切）。

## 3. 5-2 旧画面 / 5-1 边界 / 未变项

- **旧图零漂移**：HEAD fresh 官方 800 的 16 张旧截图与 `runs\w5r7vis_official_800` 逐张 SHA256 **16/16 同**；1280 亦 **16/16 同**（新增仅 `15_award_kernel_pult_packet_started.png` 与 `16_award_screen_kernel_pult_real_art.png`）。→ 本轮 `actors.json` P35 metadata 未改变 5-2 intro/街景预览/chooser/工具提示/开战 20 盆/HUD/宽屏任意旧画面。
- **chooser 仍无 KERNEL_PULT**：独立探针在新 seed 走完真实 intro 后：`phase=Chooser ui=Interactive cards=34 hasKernel=False pool=34`，与官方一致。`_chooserSeeds` 34 张、`ChooserPoolSeedIds` 34、作战卡 6 张均不含 KERNEL_PULT（`runs\w5r8vis_indep_800\run.log` 的 chooser/Battle 行）。
- **5-1 边界**：官方 `R49W5M1Probe` 双窗各 144/0；`R49 VALUES ... pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`，两窗同值（`:536`）。5-2 改动没有触及 5-1 数据/行为。
- **静态**：`git show --stat HEAD` 只含 `actors.json`、`R93W5M2Probe.cs`、7 个 Core test 文件、R98/R99 docs（11 files, 204 insertions/9 deletions）；本席未改 production/test。`assets_local/generated/startup_slice/reanim/json/Cornpult.json` 存在（235680 B、SHA256 `b902aa7f…fa14e8c`），与 R99 声明一致。

## 4. 非阻断观察 / 诚实边界

- **OBS-8-V-01（元数据语义注记，非 FAIL）**：原版 `Plant.cpp:455` 用 `AssignRenderGroupToPrefix("Cornpult_butter", hidden)`；项目 `RuntimeSeedPacket.AppendParts` 的 `hidden.Contains(track.Name)` 是**精确匹配**。本席枚举本轮真实 Cornpult.json 的全部 26 tracks：以 `Cornpult_butter` 开头的只有一条、名字就是 `Cornpult_butter`（无 `Cornpult_butter_*` 变体），故本资源两种语义结果完全一致；若将来此 reanim 增加带后缀的 butter track，精确匹配会漏隐。仅记录，不在本轮计 FAIL。
- **OBS-8-V-02（沿用/非 FAIL）**：R99 只接美术 metadata，`P_35` 仍 `status=dataOnly`、components 仅 `health`、无 shooter，`reanim.shoot=anim_shooting` 只是元数据；5-2 pool34 不含它、5-3 仍 v2 pending，`AwardFinished=false`（官方 R99 断言）。本轮不把奖励 art 当 M3 玩法完成。
- **OBS-8-V-03（打包/本地资产，非视觉 FAIL）**：`assets_local/generated/startup_slice/reanim/json/Cornpult.json` 在 `.gitignore`（`assets_local/*`）之下，是 R99 新落盘的本地生成物（21 textures 已在 startup_slice 原存）。本轮运行依赖此本地文件（主仓/scratch 均存在、SHA 同）；若做干净 checkout/发布包必须把该生成物包含进去（与 W5 其它已接入 reanim 的既有分发方式相同）。
- **沿用 OBS-6-V-01/02**：警告 modal 自绘按钮无 hover/pressed 图反馈（第六轮 pixelcheck 已裁非阻断）；默认 `work\r142-chooser-rerun.ps1 -Locale en` 会传 `--locale=en --lang=en` 覆盖 probe 内 CN 段（已知 3 条 CN 假 FAIL）。本席官方 93/0 用**无 locale 覆盖**的同内容副本 `work\w5-m2-review8-visual-r141\runner-nolocale.ps1`（SHA16 `723659E3C8E97077`，与 R7 同）；本轮未重跑默认 `-Locale en` 路径。
- **探针 harness 初版 1 条假 FAIL（已修）**：首版在新 seed 800 试跑时把确认前的 `rt.ChooserSelected`（确认前为空）当 selected 断言，出现 1 条 `selected=[]`；改为读真实 `_chooserSelection` 后 800/1280 均 **38/0**（最终 log 见证据索引）。非产品问题。
- **本轮未跑**：Core/golden/selftest/validate-data/capability/CoordinateGate/LevelIdGate（其它席/lead）；未扫 pre-4-1 或第四大关旧全量；未做 HD/1920×1080/全屏、CN AwardScreen（EN only）、音频（`--mute`）；未自然打穿 20 波（与官方 R99 同法：真实 runtime 逐 tick `KillActorWithLoot` 清场直到 award；14929 tick，guard<60000）；未验 W5 finished replay/pool49（W5_SCOPE 明确 deferred）。
- **scratch 镜像**：`work\w5-m2-review8-visual-r141\scratchproj` 由 R7 scratch 复制后以 `git archive HEAD` 覆盖 tracked 文件、`robocopy /MIR` 同步 assets_local；HEAD tracked `actors.json` 与主仓 SHA 同（`C25BBB9A…B0C5CF67`）；新增 `src\Dev\W5Review8VisualProbe.cs/.tscn` 为本席独有；build 0 errors / 159 warnings。

## 5. 证据索引（相对 `D:\all\项目\DSH工作区`）

| 证据 | 关键值 |
| --- | --- |
| 官方 800/1280 log | `runs\w5r8vis_official_800\run.log` 2106 行 / 302956 B / SHA16 `4D9BAB5635F1AF3A`，SUMMARY `:1754`；`w5r8vis_official_1280\run.log` 2114 行 / 303943 B / `C4D6D19539497915`，SUMMARY `:1762`；各 18 PNG |
| 官方 log R99 关键行 | 800：`:1725` REANIM loaded Cornpult；`:1726` SEEDPACKET KERNEL_PULT；`:1752` AwardScreen PASS；`:1754` SUMMARY（1280 同段 `:1733-1762`） |
| 独立 800/1280 log | `runs\w5r8vis_indep_800\run.log` 699 行 / 94059 B / `B4E86547D750C7C6`；`_1280` 699 行 / 94160 B / `7B537721F9B939F2`；各 SUMMARY `:594`（38/0），13 PNG+3 raw art PNG |
| R49 800/1280 log | `runs\w5r8vis_m1_800\run.log` 3094 行 / 430371 B / `4451811564517B8A`；`_1280` 3091 行 / 430225 B / `AEDAFF6B5089C3CA`；SUMMARY `:2425`（144/0），VALUES `:536`；各 37 PNG |
| 官方新截图 | `runs\w5r8vis_official_800\w5r8vis_official_800_16_award_screen_kernel_pult_real_art.png`（211129 B / SHA16 `27C557ABE275C4D6`）；1280 同名 `9813ADFA7466C3DE`；`..._15_award_kernel_pult_packet_started.png` 800/1280 |
| 独立新截图 | `runs\w5r8vis_indep_{800,1280}\..._award_t{001,030,090,150,179,180,220,330}.png`；`..._award_packet_landed.png`；`..._chooser34_before_completion.png`；`..._kernel_art_{native120,half60,hd240}.png` |
| 探针源码/场景/runner | `work\w5-m2-review8-visual-r141\scratchproj\src\Dev\W5Review8VisualProbe.cs` 23308 B / `95699DC9F341DB06`；`.tscn` 203 B / `AF275D293ECD1C9D`；`run-scratch8.ps1` 3845 B / `96A5B0AE4B61CACC`；`runner-nolocale.ps1` `723659E3C8E97077`；`scratch-build.log` 0 errors |
| 像素量测 | `work\w5-m2-review8-visual-r141\measure8.py` → `measure8.out` 3047 B / `02E2CB77683AC2F6`；`measure8b.py` → `measure8b.out` 701 B / `580CA7029A87BD05`；`crop8.py` → `crop16_800_x2.png`、`crop16_1280_x2.png`、`crop15_800_x5.png`、`crop15_1280_x5.png`；`compare_packet.py` → `orig_packet_cel9_x8.png`、`ours_award800_packet_x4.png` |
| 原版对照 | `work\w5-r99-assets\en\images\packet_plants.png`（650×70 RGBA，cel9=列9的50×70）；`work\pvz_research\_src\PvZ-Portable\src\Lawn\SeedPacket.cpp:264-267,289-325,401-405`；`Lawn\Widget\AwardScreen.cpp:272-286`；`Lawn\System\ReanimationLawn.cpp:85-97,210-262`；`Lawn\Plant.cpp:168,184,453-455,2891-3012,3044-3049,3871-3875` |
| HEAD 行锚 | `src\Level\RuntimeSeedPacket.cs:176-185,341-388,390-490`；`src\Level\LevelScene.cs:142,7382-7400,7571-7574`；`src\Data\GameData\actors.json`（P_35 R99 段）；`src\Dev\R93W5M2Probe.cs:394-443`（R99 段） |

复现命令（要点）：
```powershell
# 官方双窗（无 locale 覆盖，HEAD fresh build 后第二次 -NoBuild）
pwsh -NoProfile -File work\w5-m2-review8-visual-r141\runner-nolocale.ps1 -Tag w5r8vis_official_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\w5-m2-review8-visual-r141\runner-nolocale.ps1 -Tag w5r8vis_official_1280 -Locale profile -Resolution 1280x720 -Wide -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900 -NoBuild
# 5-1 边界
pwsh -NoProfile -File work\w5-m2-review8-visual-r141\runner-nolocale.ps1 -Tag w5r8vis_m1_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 400 -NoBuild
pwsh -NoProfile -File work\w5-m2-review8-visual-r141\runner-nolocale.ps1 -Tag w5r8vis_m1_1280 -Locale profile -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 400 -NoBuild
# 独立探针（先 build 一次，两窗共用二进制）
dotnet build work\w5-m2-review8-visual-r141\scratchproj\PVZGodotZP.sln -c Debug --nologo
pwsh -NoProfile -File work\w5-m2-review8-visual-r141\run-scratch8.ps1 -Tag w5r8vis_indep_800 -Resolution 800x600 -TimeoutSec 400 -NoBuild
pwsh -NoProfile -File work\w5-m2-review8-visual-r141\run-scratch8.ps1 -Tag w5r8vis_indep_1280 -Resolution 1280x720 -Wide -TimeoutSec 400 -NoBuild
python work\w5-m2-review8-visual-r141\measure8.py
python work\w5-m2-review8-visual-r141\measure8b.py
```

## 6. 最终判定

**W5-M2 第八轮视觉 / 坐标 / 宽屏席，审定 HEAD `dfeb5d9`，首通范围：PASS（产品级）；新视觉 / 坐标 / 宽屏 FAIL=0。** 官方 R93W5M2 双窗 93/0、R49 双窗 144/0（VALUES 91/0 同值）、独立新探针双窗 38/0。R99 的 Kernel-pult 奖励 art 经双窗新截图 + 缓存帧 alpha 边界 + 布局数学 + 屏幕黄色像素 + 8 tick 淡化时序 + 落地包截图六路互证：2× 包内为完整真实 Cornpult 植物图（kernal 显示、butter 隐藏），800/1280 居中、无裁切、tick 180 后稳定。旧 16+16 官方 PNG 与 R7 逐字节同 → 无旧画面回归。OBS-8-V-01/02/03 均不计 FAIL。仓内只新增本文件；未改 production/test、未 commit。
