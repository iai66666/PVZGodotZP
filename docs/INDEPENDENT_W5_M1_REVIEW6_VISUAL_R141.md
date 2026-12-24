# W5 M1 第六轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review6-visual`（仅只读独立复验；未参与 R49–R60 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review6`。
> 项目：`D:\all\项目\PVZGodotZP`；`HEAD=3c2fba2d9cc450d4bc8e467f8d5c3b6777865892`（3c2fba2，R60）。开工 `git status --short` 为空。本席未改 production/test、未 commit；仓库内唯一新增为本文档。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`。所有外置副本、探针、日志、截图均在 `D:\all\项目\DSH工作区\work\w5-review6-visual-r141` 与 `runs\w5review6vis_*`，不进入被审仓库。

## 0. 结论（先给 lead）

**FAIL（不可判绿）。** R60 对第五轮 3 项（row0 负槽落到 StageLayer 后、Bungee blend 同 tick 少减一、冰冻时 blend 停表）的修复，本席在 fresh 双窗真窗和仓库外独立探针中均复验成立：row0 影/预览 Bungee 影/初始 Bungee 恢复可见，old 2-7 row0 墓碑也恢复，blend/cursor 与 source end-of-tick 一致。作者 R49 probe 双窗 88/0、旧 R92 19/0。

但换新角度（**冷减速状态**）发现当前 HEAD 仍有一个 **5-1 首通选卡池可达的新 FAIL**，以及一个同根因的潜伏冻结门控问题：

| 编号 | 级别/可达性 | 结果 | 摘要 |
| --- | --- | --- | --- |
| **VIS6-01** | 高（G2 动画/状态时序；5-1 首通 Snow-Pea 可达） | **新 FAIL**（三轮子症状同一根因） | Bungee 被 Snow Pea 冷减速（`ChilledTicks=1000`）后，源 `UpdateAnimSpeed/ApplyAnimRate` 把身体 reanim rate 从 24 降到 12；项目 `BungeeComponent` 仍按 24fps 推进 `elapsed/normalized`，`Body.Speed` 仍 2.0。8 个 chilled tick 后实测 cursor `.608`，源应为 `.560`； chilled 进入 Grabbing 首帧 `.016`，源应 `.008`；随后 **63 tick** 就起吊，源半速约需 **125** tick（约 2×）。 |
| **VIS6-02** | 中低（潜伏合同偏差；5-1 首通白天 Ice-shroom 睡眠，不单独作为首通阻断） | **新 FAIL（代码门）** | 源 `CanBeFrozen` 明确 Bungee 仅 `PHASE_BUNGEE_AT_BOTTOM` 可冻；项目 `IceTrapRules.CanBeFrozen` 对 Bungee 无 phase clause，实测对 Grabbing 返回 `True`（AtBottom 才应为 true）。Ice-shroom `HitIceTrap` 因此会在 Grabbing/Diving 错设 IceTrap 并造成 20 伤害；源此时只 chill、不 freeze/不伤害。 |

VIS6-01 是 R60 之前就存在的 W5-M1 遗漏（前五轮没有把“冷减速 × Bungee”作为角度），不是 R60 diff 新引入的回归。按 `FIDELITY_GATES` §4「发现任何一处即打回」，本轮仍判 FAIL。

## 1. 本轮 fresh 实跑（主仓，HEAD 3c2fba2，真实 Windows 窗口，en，非 HD/非全屏/隔离 profile）

| 检查 | 实测 | 证据 |
| --- | --- | --- |
| 作者 `R49W5M1Probe` 800×600（lead `work\r142-chooser-rerun.ps1`，含 build） | exit0；**88 pass / 0 fail**；`window visible=800x600 window=(800, 600)`；VALUES pass77 fail0, potCount=25, cabbageHitHealth=230, shield=1100, bungeeWaves=[5,9], sky=2, releasedDrops=1, awardSeed=FLOWER_POT, savedLevel=42, hasFlowerPot=True；digest `9C054AD5209480E2 len=1068` | `runs\w5review6vis_800\run.log`，`build.log`；26 张截图 `runs\w5review6vis_800\w5review6vis_800_*.png` |
| 同上 1280×720 `-Wide -NoBuild` | exit0；**88 pass / 0 fail**；`window visible=1066x600 window=(1280, 720)`；VALUES 字段同值；同 digest | `runs\w5review6vis_1280\run.log`；26 张截图 |
| 旧 `R92GraveCoinProbe` 800×600（fresh，`-NoBuild`） | exit0；**checks=19 pass=19 fail=0**；真实 2-7 row0 墓碑影 A/B `above=664 below=582`；`row0 shadow composited over tombstone` PASS | `runs\w5review6vis_r92_800\run.log:349-365`；`w5review6vis_r92_800_tomb_centered_2-7.png`（已实看，顶行两座墓碑重新可见） |
| 静态门禁（主仓 fresh） | `CoordinateGate.ps1` PASS **202 files**；`LevelIdGate.ps1` PASS **183 files** | 本会话命令输出（见 §5） |

本席实看 fresh 截图：800/1280 `07b_row0_z01_shadow_on/off` 确有影差；`07c_row0_bungee_atbottom_body_on` 右上完整 Bungee 本体+绳+纸靶，`off` 只剩绳/纸靶；`02_battle_25_pots` 正常、16:9 左右扩展无黑边；`04b` 的载体/货物/ARMS/绳正常。作者 probe 88/0 只作基准，不代替下面的独立读数。

## 2. 第五轮 3 项复验（独立 scratch，双窗 PASS）

方法：把 HEAD 当前工程复制到 `work\w5-review6-visual-r141\scratchproj`（不含 .git/docs/work/release/shots；产品源码来自 3c2fba2），只在副本新增 `src\Dev\W5Review6VisualProbe.cs/.tscn`；runner `work\r142-review6-visual-scratch.ps1`（同 lead runner 的隔离 APPDATA/LOCALAPPDATA/TEMP、窗口、mute 口径）。`dotnet build` 0 errors。两窗：
- 800×600：tag `w5review6vis_p800`，exit1 是 `findings>0` 的主动否定门禁，**pass=22 fail=0 findings=4**；日志 `runs\w5review6vis_p800\run.log`。
- 1280×720 `-Wide`：tag `w5review6vis_p1280`，**pass=22 fail=0 findings=4**；日志 `runs\w5review6vis_p1280\run.log`；可见 `1066x600`。
- 两窗除 tag/path/像素计数外，R6V 行逐字段同值；`findings=4` = VIS6-01/01b/01c 同一根因的 3 条现象 + VIS6-02 1 条。

### 2.1 R60 VIS5-01 / W5-R5-DATA-01 层序：PASS

- 独立探针实际读 CanvasItem 父链：`stage=-20/eff -20`，`PoolCausticLayer=-19/eff -19`，`LowestBoardZ=-9`；真实 row0 `GraveLayer_0=-10/eff -5`、`CraterLayer_0=-12/eff -7`、`GroundShadowRow_0=-9/eff -4`、`BungeeShadowRow_0=-8/eff -3`。均严格 `Stage(-20) < Caustic(-19) < LowestBoardZ(-9)`，且 `Crater0 < Grave0 < GroundShadow0 < BungeeShadow0(-3) < preview body eff12`。
- **chooser**：真实预览含 Z_21 row0；BungeeShadow item `(943,142) s1.5` 1 个；仅切 `BungeeRowLayers[0].Visible` 的 A/B：**800 diffPixels=1557，1280 diffPixels=2238**（>0，实际画出），body eff12 > shadow eff-3 > stage eff-20。
- **battle row0 普通 Z_01 影**：item `(463,132)`，layer eff-4 > stage eff-20 且 > grave eff-5，< Z01 actor eff15；仅切 `GroundShadowRow_0.Visible` A/B：**800 diff=902，1280 diff=1325**（>0）。
- **battle row0 初始 Bungee AtBottom**（flag=false）：`root=-7/eff -2`，sprite eff-2，target eff59，plant eff5；`rootEff(-2) > stageEff(-20)`、`< plantEff(5)`。隐藏 Sprite 的 A/B：**800 diff=6516，1280 diff=9388**（>0，非仅 Visible=true）。
- **旧关墓碑**：fresh R92 800×600 19/19，见 §1；2-7 顶行两座 row0 墓碑在 fresh 截图可见。R60 未把旧关 row0 墓/影压回去。

### 2.2 R60 REVIEW5-MECH-01/02 blend 时序：PASS（AtBottom/Grabbing 主路径）

真实 Battle 5-1、真实 `Bridge.Spawn(Z_21)`、`Engine.TimeScale=0`+`rt.Step()`；进入前用合法 `Diving, Altitude=8, Row2, X440, targetCol5 空`，让一次 Step 自然落入 AtBottom。读真实 `Sprite.Body`（`ReanimPlayer.CurrentAnimation/Cursor/MaxBlendCounter/HasActiveBlend`）：

```text
R60_IDLE_ENTRY phase=6 clip=anim_idle counter=4 norm=0.512
R60_FREEZE counters=[3,2,1,0,0,0] norms=[0.512,...six] elapsed=[0,...six] phase=6 timer=300 ice=294
R60_THAW counter=0 norm=0.524 elapsed=1
R60 empty-target Grabbing: counter=19 norm=0.016 flag=False root=193 clip=anim_grab
next ticks counter=18/0.032, 17/0.048; repeated Sync same tick unchanged
```

- 切换 tick 已消费同 tick `UpdateReanim`：AtBottom 首帧 4/.512（5→4），不是 5/.5；Grab 首帧 19/.016（20→19），不是20/0。重复 `SyncVisualFrame()` 不额外扣。
- 立刻 `IceTrapTicks=300` 冻 6 个 100Hz tick：blend counter 仍 `3,2,1,0,0,0`（含 T0 为 `4,3,2,1,0,0`），而 `elapsed=0`、cursor 恒 `.512`、timer恒300、ice294（294→… =300-6）；解冻下一 tick cursor `.524`，无残留 blend。与 `Zombie.cpp:4311-4402` 的 `UpdateZombieBungee`→`Animate`→`UpdateReanim` 尾部顺序及 `Reanimator.cpp:427-434,505-509` 一致。
- 两窗逐字段同值；本席未把作者 88/0 当作该项证明，以上为 scratch 读数。

## 3. 新 FAIL #1 — VIS6-01（高，G2）：Bungee 冷减速时动画仍按暖速 24fps，Grabbing 提前约一倍起吊

### 3.1 原版证据（work\pvz_research\_src\PvZ-Portable\src）

- `Lawn\Zombie.cpp:6596-6599` `IsMovingAtChilledSpeed(): if (mChilledCounter > 0) return true;`
- `Lawn\Zombie.cpp:6640-6646` `ApplyAnimRate(theAnimRate): mAnimRate = IsMovingAtChilledSpeed() ? theAnimRate * 0.5f : theAnimRate;`
- `Lawn\Zombie.cpp:6649-6666` `UpdateAnimSpeed()`：非 immobilize 时，`ZombieNotWalking()` 为真 → `ApplyAnimRate(mOriginalAnimRate)`；`Zombie.cpp:3988` Bungee 恒在 `ZombieNotWalking` 列表。因此 chilled Bungee 的 rate 从 `PlayZombieReanim` 设置的 24 变 12（`anim_raise` 36→18）。
- `Lawn\Zombie.cpp:7526-7543` `ApplyChill`: 置 `mChilledCounter=max(...)` 后立刻 `UpdateAnimSpeed()`；`Lawn\Zombie.cpp:2898-2909` `PlayZombieReanim` 设置 `mOriginalAnimRate` 后立刻 `UpdateAnimSpeed()`（所以 chilled 进入 `anim_grab` 的 rate 先是 PlayReanim 的 24，随后 UpdateAnimSpeed 改12）。
- `Lawn\Zombie.cpp:4400` 每 tick 末尾 `UpdateReanim()`；`PvzpLib\Reanimator.cpp:427-434` `mAnimTime += .01*mAnimRate/mFrameCount`。`Zombie_bungi.json`：`anim_idle frame_count=20`，`anim_grab frame_count=15`。
- `Lawn\Zombie.cpp:1365-1372` Grabbing 的退出条件是 `aBodyReanim->mLoopCount > 0`（不是固定 tick 数）。chilled rate12、frameCount15 时每 tick 只进 `.008`，从 Grab entry 的 `.008` 到 loop 需约 **125 个 100Hz update**；暖速 24 才约63。
- Snow Pea 在 5-1 首通选卡池内（seed #5，actor `P_06`，projectile `SNOW_PEA`/ChillTicks=1000）；Bungee 在 AtBottom/Grabbing 是 `EffectedByDamage` 允许的目标。项目真实 Snow Pea 命中路径 `src\Level\LevelRuntime.Update.cs:602-609` → `ActorSceneBridge.ApplyChillToActor:1808-1818` → `ActorSimulation.ApplyChill:1090-1097`，与探针直接调用的是同一个 `ActorSimulation.ApplyChill(actor,1000,.4f)`。

### 3.2 项目缺口

- `src\Actors\ActorInstance.cs:818-825 ApplyChill` 仅写 `ChilledTicks/ChillSpeedFactor`，不改 Bungee 动画。`ActorSceneBridge.ApplyChillToActor:1815-1817` 注释声称“reflect the new countdown on the live reanim now”，实际只 `SyncVisualFrame()`。
- `src\Actors\BungeeComponent.cs:196-243 Tick`：除 ice/immobilize 外，每个 tick 无条件 `BungeeAnimElapsed++`（`:207`），全程不读 `ChilledTicks`；`:222-228` Grabbing 到点 `BungeeAnimElapsed >= _grabTicks(63)` 就 `LiftTarget`→Rising。
- `src\Presentation\Actors\PlantZombieActors.cs:2778-2789 ApplyBungeeVisual`：AtBottom/Grabbing 的 normalized 公式固定按 `rate=24`，没有任何 `.5` chilled factor；`bungeeBody.Speed` 由 `SeekSnorkelBodyFrame` 设成 `24/fps`。故 cursor 推进、Grabbing 时长均不同源。

### 3.3 双窗独立实跑（同一 scratch 探针，R6V 原文）

在 5-1 真 Battle 选中 6 张：`CABBAGE_PULT,SNOW_PEA,PEASHOOTER,SUNFLOWER,CHERRY_BOMB,WALL_NUT`（SnowPea slot=1，Cabbage slot=0）。`Bridge.Spawn(Z_21)` row2 X440，置合法 `Diving,Altitude=8` → `rt.Step()` 自然落 AtBottom（counter4/norm.512）。随后 `ActorSimulation.ApplyChill(cold,1000,0.4f)` 返回 **True**，`ChilledTicks=1000`。两窗逐字同值：

```text
CHILL_ATBOTTOM applied=True chilledTicks=1000 phase=6 stateTimer=292 elapsed=8 entryCounter=4 entryNorm=0.512 after8Norm=0.608 sourceExpectedAfter8=0.56 BodySpeed=2
CHILL_GRAB_ENTRY phase=7 clip=anim_grab counter=19 norm=0.016 expectedSourceNorm=.008 chilledTicks=991 CanBeFrozenAtBottom=True CanBeFrozenGrabbing=True
CHILL_GRAB_LIFT stepsAfterEntry=63 endPhase=8 elapsed=0 chilled=928
```

- **AtBottom**：接冷后 8 个 tick，项目 cursor `.512→.608`（增 `.096＝8×.012`，仍24fps）；源 rate12/frameCount20 应只增 `.048` → **`.560`**。`BungeeAnimElapsed=8`，`ChilledTicks=992` 仍有效；`Body.Speed=2.0`（24/fps12；源应1.0）。
- **进入 Grabbing**：chilled 仍有效（991），项目 entry norm `.016`（24/15×.01），源 `PlayZombieReanim→UpdateAnimSpeed` 后 rate12 应 **`.008`**。
- **Grabbing 完成**：项目 entry 后仅 **63 tick** 转入 Rising（`endPhase=8`, `BungeeAnimElapsed` 被 reset0）；源半速从 `.008` 到 loop≈**125 update**，约两倍。这不是单帧观感差，是 Snow-Pea 命中就会导致的动画速率、Grabbing/Lift 时机偏差；且 Snow Pea 在首通池内，不需 Coffee Bean/Ice-shroom。
- 证据日志：`runs\w5review6vis_p800\run.log:357-363,365`、`runs\w5review6vis_p1280\run.log:357-363,365`。两窗数值逐字相同。

**返修方向（只描述，不改码）**：Bungee 的视觉 cursor 与 Grabbing loop 判定需由 chilled 速率派生（不能只把 `BungeeAnimElapsed++` 换得更慢——AtBottom phase timer 300 在源里不受 chill 减速；Grabbing 的退出读 reanim loop 而非固定63），并补 SnowPea 实弹或共享 `ApplyChill` 路径的双窗回归：chilled AtBottom cursor 每 tick `.006`、chilled `anim_grab` 首帧 `.008`、Lift 约125 update、解冻后恢复暖速。

## 4. 新 FAIL #2 — VIS6-02（中低/潜伏，G2 状态门）：Bungee 冻结合同漏了“仅 AtBottom”

- **源**：`Lawn\Zombie.cpp:8065-8086 CanBeFrozen()` 在通用排除后，最后一行 `return mZombieType != ZombieType::ZOMBIE_BUNGEE || mZombiePhase == ZombiePhase::PHASE_BUNGEE_AT_BOTTOM;`。即 Bungee 仅 AtBottom 可被 Ice-shroom 真冻结；Diving/Grabbing 仍 `CanBeChilled`（只减速、无 ice block），且 `HitIceTrap` 的 `TakeDamage(20)` 在 `if (!CanBeFrozen()) return;` 之后（`Zombie.cpp:8400-8427`），不会让未被冻结的 Bungee 吃到这20。`Plant::IceZombies` 对全 mZombies 调用 `HitIceTrap`（`Lawn\Plant.cpp:4204-4211`）。
- **项目**：`src\Actors\NightPlantComponents.cs:260-271 IceTrapRules.CanBeFrozen` = CanBeChilled && !FreezeImmune && !DamageImmune && !Flying && !PogoBouncing && phase not(...)，**无 Bungee/AtBottom clause**。全 src grep 无 Bungee freeze gate；`ActorInstance.cs:630-631` 初始 FreezeImmune/DamageImmune=false，`Flying` 只由 World4 balloon 设置。`NightPlantComponents.cs:405-426 IceBlastComponent.HitIceTrap` 先 `ApplyChill(true)`，随后只要项目 CanBeFrozen 为 true 就写 IceTrap并 `ApplyDamage(20)`。
- **独立 runtime（双窗）**：chilled Grabbing 的 `cold` 状态调用真实 `IceTrapRules.CanBeFrozen(cold)` 返回 **True**（日志 `CHILL_GRAB_ENTRY ... CanBeFrozenAtBottom=True CanBeFrozenGrabbing=True`）；按代码，Diving 同理（无任何 phase veto）。源应 AtBottom=true、Grabbing/Diving=false。
- **可达性诚实说明**：5-1 首通白天屋顶 `Ice-shroom` 在池内但默认睡眠，Coffee Bean 不在首通池/尚未解锁，故 VIS6-02 **不是首通正常流程必现**；本席未实跑 Ice-shroom 全链，只以项目真实 `CanBeFrozen` 返回值+源分支+HitIceTrap 代码证明门控错。它应在修 VIS6-01 时顺手补上（`zombie.Definition.HasComponent("bungee")` 时仅 `BungeePhase==AtBottom` 放行），否则 replay/咖啡豆/后续屋顶关会错冻并多20伤。VIS6-01 单独已足以判本轮 FAIL。

## 5. 范围、限制、复现索引

- 本席只负责 W5-M1 5-1 的视觉/坐标/宽屏。未重跑 Core/validate/golden/selftest/R123；只 fresh 跑官方双窗 R49、R92(800 only)、静态两门禁和独立 scratch 双窗。未验 5-2..5-10/5-5/5-7/声听感；未对所有历史探针作全量背书。
- 独立探针用合法可达状态注入（Diving altitude=8→真实 Step 落 AtBottom；然后真实组件/Timer/rt.Step；`ApplyChill` 用项目生产共享函数而非改字段）以缩短自然等待；未直接发 Snow Pea 实弹/种 Ice-shroom，但 Snow Pea slot 实存且调用链逐行同函数；VIS6-02 的 Ice-shroom 可达性已有上述限定。未改 production/test 或任何产品文件。
- **作者探针 fresh 日志**：`D:\all\项目\DSH工作区\runs\w5review6vis_800\run.log`、`...\w5review6vis_1280\run.log`（各88/0，同digest；`run.log` 内 R60 PASS 行与 VALUES/DIGEST）。截图：各目录 `w5review6vis_{800,1280}_*.png`（已实看 01c、07b、07c、02、04b）。
- **旧 R92 fresh**：`runs\w5review6vis_r92_800\run.log`（19/19，349-365 行）、`w5review6vis_r92_800_tomb_centered_2-7.png`。
- **独立 scratch**：`work\w5-review6-visual-r141\scratchproj\src\Dev\W5Review6VisualProbe.cs/.tscn`（只在副本；产品源码来自 HEAD 复制，另两个文件不在主仓）；runner `work\r142-review6-visual-scratch.ps1`；日志 `runs\w5review6vis_p800\run.log`、`runs\w5review6vis_p1280\run.log`（R6V: pass22 fail0 findings4，exit1为主动否定门禁）；截图 `...p800\w5review6vis_p800_{chooser_bungee_shadow_on/off,row0_z01_shadow_on/off,row0_bungee_atbottom_on/off}.png` 及 1280 同名（已实看官方；独立图仅数值 diff 用于本席结论）。
- **关键项目行（HEAD 3c2fba2）**：`src\Level\LevelLayerZ.cs:34-41`（Stage=-20/PoolCaustic=-19/EntityRoot=5/LowestBoardZ=-9）；`src\Level\LevelScene.cs:636-650`；`src\Core\RowBandZ.cs:26-35,48-52`；`src\Presentation\Actors\ActorSprite.cs:1181-1221`；`src\Presentation\Actors\PlantZombieActors.cs:2778-2825`；`src\Actors\BungeeComponent.cs:196-243,291-306`；`src\Actors\NightPlantComponents.cs:232-271,405-426`；`src\Actors\ActorInstance.cs:818-825,630-631`；`src\Actors\ActorSimulation.cs:1090-1097`；`src\Level\ActorSceneBridge.cs:1808-1818`；`src\Level\LevelRuntime.Update.cs:602-609`。
- **关键原版行（PvZ-Portable）**：`Lawn\Zombie.cpp:1234-1236,1292-1338,1341-1400,2898-2909,3988,4311-4402,5284-5391,6596-6666,7526-7543,8065-8086,8388-8429`；`Lawn\Plant.cpp:4204-4211`；`PvzpLib\Reanimator.cpp:427-434,505-509,1335-1345`；`Zombie_bungi.json` animation frame_count（idle20/grab15，fps12）。

**最终判定：第六轮视觉/坐标/宽屏 FAIL。** R60 第五轮三项关闭；新 FAIL VIS6-01（可达，Snow-Pea chilled Bungee 动画/Grabbing 时序）必须打回修复并做 fresh 三席复验；VIS6-02 同根因门控一并处理。
