# W5 M1 第八轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review8-visual`（独立只读；未参与 R49–R64 制作或前七轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review8`。
> 项目：`D:\all\项目\PVZGodotZP`；`HEAD=4c136ef02fb181fce2e7711e9760fba901cabe2a`（4c136ef，R64 float32 BungeeAnimProgress）。开工 `git status --short` 为空；收尾有另两席未跟踪的 `docs/INDEPENDENT_W5_M1_REVIEW8_{MECH,DATA}_R141.md`，非本席写入。本席未改 production/test、未 commit；仓库内唯一新增为本文档。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`。独立 scratch、Python oracle、日志、截图全在 `D:\all\项目\DSH工作区\work\w5-review8-visual-r141`、`runs\w5review8vis_*`，不进入被审仓库。
> 环境：Windows 真实窗口（非 headless）、`--mute`、隔离 APPDATA/profile、seed=20261213、en；800×600 与 1280×720 `-Wide`（可见 1066×600），无 HD。

## 0. 结论（先给 lead）

**FAIL（第八轮视觉 / 坐标 / 宽屏席：1 个新 FAIL `REVIEW8-VIS-01`，低–中，G2 动画循环边界）。**

R64 对非循环 Grabbing 的 **float32 mixed warm→chilled 修正本席独立复验成立**：作者 R49 双窗 91/0，本席外部 scratch 真窗用独立 Python IEEE-754 float32 oracle 全扫 k=1..63，退出 tick 63/63、entry/exit 位型 63/63、Body.Cursor/Speed 63/63 一致。此前行层、纸靶、ARMS/被举植物、阴影、chilled/Bungee 状态机也未见回归。

但 R64 只把累加改成 float32，**没有实现源 `REANIM_LOOP` 每圈 `while (mAnimTime >= 1) mAnimTime -= 1.0f` 的回绕**。项目保留无界 float，显示时才算 `progress - floor(progress)`；这改变了舍入路径。真实 5-1 暖态 Z_21 落地 AtBottom `anim_idle` 后，entry 再 124 个 100Hz tick，源 float32 已回绕到 `0.000001788`（frame 0 起步），项目却为 `1.99999809`（压到 **frame 18**，末帧）；再下一 tick 才回到 frame 0。800/1280 逐值相同，299 个 AtBottom 后继 tick 中恰错 1 个 tick，已用数值游标和相邻真窗截图互证。

| 本轮 fresh 检查 | 实测 | 证据 |
| --- | --- | --- |
| 作者 `R49W5M1Probe` 800×600（lead runner，含 build） | exit0；**91 pass / 0 fail**；VALUES pass80 fail0；battle digest `9C054AD5209480E2` len=1068；`visible=800x600 window=(800, 600)` | `runs\w5review8vis_800\run.log`（SUMMARY :684，R64 :305，DIGEST :501）；26 png |
| 同一作者探针 1280×720 `-Wide -NoBuild` | exit0；**91 pass / 0 fail**；同 VALUES/同 digest；`visible=1066x600 window=(1280, 720)` | `runs\w5review8vis_1280\run.log` 同位置；26 png |
| 本席仓库外独立 scratch `W5Review8VisualProbe` 800×600 | exit1（门禁因 1 条真 FAIL）；**37 pass / 1 fail** | `runs\w5review8vis_p800f\run.log`（SUMMARY :476，FAIL :391，OBS :390）；14 png |
| 同上 1280×720 `-Wide -NoBuild` | exit1；**37 pass / 1 fail** | `runs\w5review8vis_p1280f\run.log` 同行号；14 png |
| 双窗 R8V stdout 对照 | 各 58 条；仅 6 条不同（三组像素 A/B 的 OBS 与对应 PASS 各 2 条，因 1280 缩放而增大），其余 52 条逐字同；游标/层/Z/位型/速度全同 | `work\w5-review8-visual-r141\compare_runs.py` 输出 |
| 静态门禁（主仓 fresh） | `CoordinateGate.ps1` PASS **202 files**；`LevelIdGate.ps1` PASS **183 files** | 本会话命令输出 |
| 构建 | main `runs\w5review8vis_800\build.log` exit0，**0 errors / 0 warnings**；scratch 只多本席 probe 文件，仅编译警告 139、0 errors | 本会话命令输出 |

本席只跑作者双窗 R49、静态两门禁、外置独立双窗探针；未重跑 Core/validate-data/selftest/golden/旧 50 关 R-probe（其他席位范围），不声称那些全绿。

## 1. R64 float 修正独立复验：PASS（REVIEW7-MECH-01 关闭）

### 1.1 源类型与公式（本席重读）

- `PvzpLib\Reanimator.h:55`：`constexpr const double SECONDS_PER_UPDATE = 0.01f;`，double 实体值 `0.0099999997764825821`；`:195-201`：`float mAnimTime, mAnimRate; int mFrameCount`。
- `PvzpLib\Reanimator.cpp:427-469`：每 update 先 `mAnimTime += SECONDS_PER_UPDATE * mAnimRate / mFrameCount`（:433-434）；`mAnimRate>0` 且 `REANIM_LOOP` 时 `while (mAnimTime >= 1.0f) { mLoopCount++; mAnimTime -= 1.0f; }`（:440-446）；ONCE_AND_HOLD 则 `mLoopCount=1; mAnimTime=1.0f`（:457-463）。
- `Lawn\Zombie.cpp:1332-1337`：无 cargo 落地设 `PHASE_BUNGEE_AT_BOTTOM`、`mPhaseCounter=300`、`PlayZombieReanim("anim_idle", REANIM_LOOP, 5, 24.0f)`、`mAnimTime=0.5f`。`Zombie.cpp:1341-1372` 对应每 tick phase 检查；`Zombie.cpp:1234-1250` 的 Grabbing 是 `anim_grab` ONCE_AND_HOLD@24 blend20，退出看 loopCount。
- 项目 R64：`src\Actors\ActorInstance.cs:117-130` 的 `BungeeAnimProgress` 为 `float`；`src\Actors\BungeeComponent.cs:42-56` 的 `SecondsPerUpdate=0.01f`、`AdvanceAnim` 按 `(float)((double)progress + (double)0.01f*floatRate/frames)` 累加；`AnimRate` 冷态减半 24→12、36→18。对应关系正确。

### 1.2 独立 Python oracle 与双窗全扫结果

`work\w5-review8-visual-r141\float32_oracle.py` 不调用项目代码，以 Python `struct.pack('<f')` 实现每个 float32 舍入、double 中间量和源循环/退出：从 entry 0 起每次先加 `SECONDS_PER_UPDATE*rate/15`，`>=1` 即置 loopCount；warm 速率 24fps、chilled 12fps；在真实 `ApplyChillToActor(1000,.4)` 当 tick 切 12。预期退出 tick 表 `k=1..49: 125−k；k=50..63: 126−k`（即 124,123,…,77,76,76,75,74,…,63）；输出存 `float32_oracle.out`。

外部 scratch（仅副本新增 `src\Dev\W5Review8VisualProbe.cs/.tscn`；main src 除本席 probe 外哈希对照一致）在真实 `LevelScene` 5-1、真实 `LevelRuntime.Step()`/`ActorSceneBridge` 上，对每个 k=1..63：真实 Z_21 自然 alt8→AtBottom 落地（`SpawnAtBottom`）→1 Step 暖态进 Grabbing →再 k−1 个真实 rt.Step 暖更新→`bridge.ApplyChillToActor(1000,.4f)`→继续 `rt.Step()` 到 Rising。两窗**逐值相同**（`p800f:474` / `p1280f:474`）：

- `R64_ORACLE_ALL k=1..63 stepsMatch=63/63 bitsMatch=63/63 cursorSpeedMatch=63/63`；边界值 `k49:total76/exp76`、`k50:76/76`、`k51:75/75`、`k55:71/71`、`k60:66/66`、`k62:64/64`、`k63:63/63`（旧 double 早1 tick 的 k50..62 已消失）。
- 每个 k 的 Warm progress bits 与独立 oracle 一致（全63，如 k50 `0x3F4CCCC5`）；entry bits 全 `0x3C83126E`（.0159999989）；exit Rising（仍 chilled）bits 全 `0x3C62DAFA`（.0138461534 = 0.01f*18/13）。Grabbing 最后可见 `Body.Cursor` 在1.0边界、`Body.Speed=1.0`，退出后 `Speed=1.5`，`ChilledTicks>0`。63/63 全部成立。
- 真实 `ApplyChillToActor` 确实调用 `actor.SyncVisualFrame()`（`src\Level\ActorSceneBridge.cs:1808-1818`），拾取到的 Body.Cursor/Speed 是实窗可见值，不只是逻辑字段。

### 1.3 R60/R62 主链回归（独立 scratch 双窗）

- 暖态自然落地 T0：`phase=6 anim_idle counter=4 norm=.512 timer=300 speed=2`（`p800f:350`/`p1280f:350`）。
- 冷 AtBottom 8 tick：`norms=[.518,.524,.530,.536,.542,.548,.554,.560]`，每 tick +.006；`Body.Speed=1.0`；blend counters `[3,2,1,0,0,0,0,0]`；timer 300→292；progress=.560000（`:352`）。
- 冷 Grabbing：entry `.008` counter19→`.016,.024,.032,.040`→**125** tick 转 Rising，raise norm .0138 / Speed1.5，ChilledTicks=866；CanBeFrozen=False，CanBeChilled=True，IceTrap=0（`:356`）。
- 冷到期边界：`ApplyChill(3,.4)` 后 norms `.518,.524,.536,.548`、Speeds `1,1,2,2`、ChilledTicks `2,1,0,0`（`:359`）。
- 真实 `IceBlastComponent.HitIceTrap`：Diving chill-only、AtBottom freeze并−20、Grabbing chill-only；`CANBEFROZEN matrix=[4:F 5:F 6:T 7:F 8:F 9:F 10:F]`、全相位 CanBeChilled=True（`:363-372`）。
- 真实 Snow Pea：`guard=167` 实弹命中 hp450→430、ChilledTicks=1000、phase6、Body.Speed 2→1；progress 每 tick +.006、norm hit .504 与 progress模1一致；截图双窗已看（`:379`；`*_snowpea_hit_chilled_bungee.png`）。

## 2. 新 FAIL：REVIEW8-VIS-01 — REANIM_LOOP 未按源逐圈 float32 回绕，AtBottom idle 在循环边界错画末帧

### 2.1 根因链、file:line

- 源：`Reanimator.cpp:434-446` 加法后立刻 `while (mAnimTime>=1.0f) mAnimTime-=1.0f`，float 值始终约简到 `[0,1)`；`Reanimator.cpp:908-928` `GetFrameTime` 用 `mAnimTime*(mFrameCount-1)`，floor 得 before、next 得 after；`anim_idle` frameCount=20。所以源在 `.9999974` 仍为 frame18→几乎末帧，而 ≥1 被 wrap 后是 frame0 起步。
- 项目：`BungeeComponent.cs:55-56` 的 `AdvanceAnim` **只加不减**；`:264` AtBottom 每 tick `actor.BungeeAnimProgress = AdvanceAnim(...,IdleRate,IdleFrames)`，没有 loop flag；`:238-242` Diving/no-cargo `anim_drop`、`:291-294` Cutscene 同走无 wrap。`ActorInstance.cs:130` progress 是无界 float。`PlantZombieActors.cs:2765-2766,2787-2789` 只在呈现端 `bungeeAnimTime - MathF.Floor(bungeeAnimTime)`；`ActorSprite.cs:1203-1207` 把 normalized*（FrameCount−1）送 `SeekFramePosition`；`ReanimPlayer.cs:511-520,1829-1845` 取 Cursor 与 floor/after 帧。数学上 mod 相同，**float32 舍入路径不同**，正是 R64 未覆盖的一步。
- 对 REANIM_LOOP 应加法后 `while (p >= 1f) p -= 1f`（返回前保持 float）；不可对需要 `>=1` 触发 Rising 的 Grabbing ONCE_AND_HOLD 做 wrap。

### 2.2 真实双窗最小复现与精确值

- 独立 scratch：5-1 seed20261213，真实 `rt.Bridge.Spawn(Z_21)` → 合法 alt=8 Diving 一 Step 自然落 AtBottom（T0 `progress=.512000024`、0x3F03126F、timer300、blend4）；之后仅调用真实 `rt.Step()`。**在不含任何 Snow Pea/其他活植物的隔离阶段复现**，先 shovel 清掉前面用于 Snow Pea 测试的 P_06/目标，再 Spawn 本轮 idle（`p800f:383` shovelKilled=True、livePlants=25）。
- 299 个后续 tick 中 **frameMismatches=1**：`+124: src=0.00000179/f0, act=0.9999948/f18, bits=3FFFFFF0`（`p800f:390` / `p1280f:390` 逐字同；`+124` 为落地 entry 后再 `rt.Step()` 124 次，此时 StateTimer=176，仍 AtBottom）。精确投影：
  - 项目 `BungeeAnimProgress=0x3FFFFFF0=1.9999980926513672`；presentation norm=0.9999948（clamp after Seek 18.9999），`ReanimPlayer.CurrentPair` 由 `Cursor≈18.9999` 得 before=after=**frame18**（末帧）；
  - 源同一 tick 从上一值 `.988001823` 加 `.012` 到 `1.000001823`，经 float32 while 减1后为 `0.000001788139343`（bits `0x35F00000`），乘19=3.397e-5，before=**frame0**、after=frame1、fraction≈.000034；项目上一值为 `.987998127`，加后 `1.99999809` 未到2.0，故仍末帧；
  - 下一 tick 项目 norm=0.01199818/cursor0.228 before=frame0，源 value=0.01200179。即项目仅晚1个100Hz tick回到frame0，却在那一个tick错误显示上一圈末帧。相邻 `+123` 双方都 frame18，`+125` 双方都 frame0，只有 `+124` 错。源 `GetFrameTime` 不是按 `round`，此处 before 帧身份直接可见。
- 该偏差先表现为 float32 尾数差：`+42` 起 `act .016000986` vs 源 `.016001021`（同帧），到 `+124` 恰好跨过2.0的判定翻转；所以不是截图帧率/时间缩放/相机差异，纯 100Hz 确定性状态。

### 2.3 真窗像素佐证

- 同一真实探针在 `+123,+124,+125,+126` 截全窗图：`runs\w5review8vis_p800f\w5review8vis_p800f_idle_loop_tick_123/124/125/126.png`；1280 同名 `w5review8vis_p1280f_...`。已实看800四帧：Bungee 在 x≈520,row2，绳/纸靶/四肢均完整正常；四帧的四肢姿态随帧推进有变化，`+124` 与 `+125` 可辨为不同姿态。
- 只用 Bungee 155×135 区域 (480,180)-(635,315) 做逐像素比较（`work\w5-review8-visual-r141\crop_800_tick{123,124,125,126}.png`）：`123→124` 6352 px 变、`124→125` **5406 px** 变、`125→126` 5412 px 变（alpha不在裁图内，RGB 任一通道变的像素数）。即错误是一帧实际可见姿态的停留，而非常量/日志差；`+124` 截图与源期望的frame0不同。1280全屏截图已看布局/角色无越界；裁剪像素差只报800。

### 2.4 打回要求

1. 对 `anim_idle`/`anim_drop`（以及 Cutscene drop）等 `REANIM_LOOP` 路径，每步 float32 加法后按源 `while (p>=1f) p-=1f`；可在 BungeeComponent 以 loop 专用 helper 或给 `AdvanceAnim` 加 loop 参数。**不要**改变 Grabbing ONCE_AND_HOLD 的 >=1 退出/Rising raise 重置或 blend；R64 混合冷暖退出表必须保持全63通过。
2. 新增回归：从落地 T0 .512 连续299个真实 tick，逐 tick 比较源 float32 wrap后的帧 before/after；至少覆盖 warm `+124`（project 错呈 frame18，源frame0）。并保留 k=1..63 mixed oracle。修后重跑双窗 R49、独立 scratch、Core（修复方负责）；对全部 loop 边界再验。
3. 若要更全，模拟 chilled entry/.506 的后续边界也应与源 `[0,1)` 值一致（本席 Python `loop_rounding_probe.py` 的模型也显示另一个反方向边界；本席本轮只把 warm `+124` 的真实双窗 runtime 证据列为本次判定，不把未跑模型当第二项实测）。

## 3. 之前视觉层/坐标/宽屏回归（全部仍 PASS）

独立双窗日志（`:168,:174,:338,:341,:344,:347`）与作者 fresh R49 图像/日志（`w5review8vis_800`/`1280`）：

- **row0 绝对层链**：`Stage -20/eff-20 < PoolCaustic -19/eff-19 < LowestBoardZ -9 < Ice0 eff-9 < Crater0 -12/eff-7 < Grave0 -10/eff-5 < GroundShadowRow_0 -9/eff-4 < BungeeShadowRow_0 -8/eff-3`，均高于不透明 Stage；row2 常量链 / BungeeInitial root193< cargo194<ARMS195<plant200 仍由作者 R56/R58 实窗数值（`run.log:283,338,344,345`）通过。
- **真窗像素 A/B**（只切对应层/节点 Visible）：800 / 1280 分别——chooser row0 Bungee 预览影 **1557 / 2238 px**；battle row0 真实 Z_01 普通影 **902 / 1325 px**；row0 真实 AtBottom Z_21 初始本体（仅隐藏 Sprite）**6496 / 9361 px**。双窗预览 Bungee body eff=12 > shadow eff=-3；battle row0 Z01 actor eff=15、shadow eff=-4；row0 初始 Bungee root eff=-2、targetEff=59、plantEff=5，均未回落到 Stage 下。
- 作者 R49 fresh 另覆盖：Bungee 预览 CUTSCENE 676采样的 sin 曲线/anim_drop、preview slots 无 roof (0,0)、25 盆/屋顶坡度、Cabbage 飞行纹理非 fallback、Grabbing 纸靶 z=254 > ARMS252 >root250、cargo/被举白菜 z=carrier+1<ARMS、持物随高度/阴影 delta=-144、Bungee 专属影 X=stateX−7/Y+92/scale曲线、初始层 hit196/effect197、Grabbing hit/thaw z253 < target254、RoofCleaner、FLOWER_POT 奖励和 5-1 通关链（`w5review8vis_800\run.log` 相关 PASS；完整 91/0；1280 同值）。
- **宽屏**：800可见800×600；1280窗口可见1066×600，选卡UI/商店/战斗卡槽与两侧扩展画面正常；作者探针 battle digest 双窗同 `9C054AD5209480E2` len1068、VALUES逐字段同。独立探针 52/58 R8V 行逐字同，仅三组像素差随分辨率增大。未发现 screen-pixel 逻辑/越界/新错位。

## 4. 范围、诚实残余与复现索引

- 本席仅负责 W5-M1 5-1 视觉/坐标/宽屏。未验5-2..5-10、5-5/5-7、完整自然通关；未重跑Core/validate/selftest/golden/旧50关（其他席位）；没有HD/中文/全屏切换实跑。
- 作者 R49 的 91/0 只作基线；本席裁决使用外置 scratch 真窗读数与源码/截图。为缩短等待仍用合法状态注入（Diving alt=8 一 Step 自然落 AtBottom；StateTimer=0缩短300t；Spawn/Die缩短等待）；未改产品逻辑，未伪造缓存值。初版 scratch 中 Snow Pea 仍在场导致后续混合k候选受冷豆污染，已清理该真实植物/目标、隔离后重跑；最终 `p800f/p1280f` 为无污染结果（POST_SNOW_CLEANUP livePlants=25, `R64_ORACLE_ALL 63/63`）。
- 新 FAIL 目前只在真实双窗 warm AtBottom idle 的 `+124` 实证一个 tick；Diving/drop/Cutscene 未逐圈达到失配，但共享无 wrap helper 是同一根因面，修复应覆盖全部 loop 路径。不把未实测的其它clip算作第二/第三FAIL。
- 作者探针：`D:\all\项目\DSH工作区\runs\w5review8vis_800\run.log`、`...\w5review8vis_1280\run.log`（91/0双窗，同digest）；截图各26张 `w5review8vis_{800,1280}_*.png`（已看 `01_intro`, `02_battle_25_pots`, `03a_*shadow*`, `03b`, `04b`, `06/07/08`, 800/1280关键差）。
- 本席独立：`work\w5-review8-visual-r141\scratchproj\src\Dev\W5Review8VisualProbe.cs/.tscn`（仅副本）；runner `work\r142-review8-visual-scratch.ps1`；日志 `runs\w5review8vis_p800f\run.log`（476行OUTSUMMARY）/ `runs\w5review8vis_p1280f\run.log`；截图各14张，关键 `*_idle_loop_tick_{123,124,125,126}.png`、`*_chooser_{base,*shadow_on/off}.png`、`*_row0_z01_shadow_on/off.png`、`*_row0_bungee_atbottom_on/off.png`、`*_snowpea_hit_chilled_bungee.png`。
- Oracle/脚本：`work\w5-review8-visual-r141\float32_oracle.py`及`.out`（63行k表）、`loop_rounding_probe.py`及`.out`、`exact_boundary.py`及`.out`、`compare_runs.py`；裁剪 `crop_800_tick123..126.png`。
- 关键主仓行（HEAD）：`src\Actors\BungeeComponent.cs:55-56,238-242,256-264,271-278,291-294`；`src\Actors\ActorInstance.cs:117-130`；`src\Presentation\Actors\PlantZombieActors.cs:2765-2766,2787-2789`；`src\Presentation\Actors\ActorSprite.cs:1181-1220`；`src\Presentation\Reanim\ReanimPlayer.cs:511-520,1829-1845`；`src\Level\ActorSceneBridge.cs:1808-1818`。

**最终判定：第八轮视觉 / 坐标 / 宽屏席 FAIL。R64 的 float32 mixed warm→chilled 目标已修复且双窗独立全扫通过，旧视觉层无回归；但新增/已存在未关闭的 `REVIEW8-VIS-01`（REANIM_LOOP 无源式逐圈回绕，暖态落地第124后继100Hz tick 错显示 frame18 而非 frame0）必须打回。**
