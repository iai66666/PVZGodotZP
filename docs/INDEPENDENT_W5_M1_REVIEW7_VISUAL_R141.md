# W5 M1 第七轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review7-visual`（只读独立复验；未参与 R49–R62 制作，也未参与前六轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review7`。
> 项目：`D:\all\项目\PVZGodotZP`；`HEAD=674c92b8a79c5b663362eaf13d73cc1cd4ae963a`（674c92b，R62）。开工/收尾 `git status --short` 均无本席修改；本席未改 production/test、未 commit，仓库内唯一新增为本文档。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。独立副本、探针、日志、截图全在 `D:\all\项目\DSH工作区\work\w5-review7-visual-r141` 与 `runs\w5review7vis_*`、`runs\w5rev7vis_*`，不进入被审仓库。
> 环境：Windows 真窗（非 headless）、`--mute`、隔离 APPDATA/profile、seed=20261213、en，800×600 与 1280×720 `-Wide`（可见 1066×600），无 HD。

## 0. 结论（先给 lead）

**PASS（视觉 / 坐标 / 宽屏席位本轮 0 个新 FAIL）。** R62 两项改动在双窗真窗 + 仓库外独立探针中均独立复验成立：

1. **REVIEW6-VIS6-01 / MECH-01 chilled Bungee**：`BungeeAnimProgress` 按源 `mAnimTime` 推进；AtBottom 冷减速每 tick +.006（24→12fps / 20f），Grabbing 首帧 .008、每 tick .008、**125 tick** 才转 Rising（暖速仍 63）；Rising 半速、`Body.Speed` 1.0/1.5 正确；解冻/到期恢复暖速也对。
2. **REVIEW6-VIS6-02 CanBeFrozen**：真实 `IceBlastComponent.HitIceTrap` 只在 **AtBottom** 冻结并扣 20；Diving（含 Screaming）、Grabbing 只 chill、不写 IceTrap、不扣 20。七相位矩阵 `4:False 5:False 6:True 7:False 8:False 9:False 10:False`，七相位 CanBeChilled 全 True。
3. **之前层序（R60）无回归**：Stage −20 < PoolCaustic −19 < row0 Ice −9 < Crater −7 < Grave −5 < GroundShadow −4 < BungeeShadow −3 < BungeeInitial −2 < Plant 5；真实像素 A/B 两窗均 >0（preview shadow 1557/2238px、row0 Z01 shadow 902/1325px、row0 初始 Bungee 本体 6496/9361px）。

换新角度（真实 Snow Pea 实弹、真实 `IceBlastComponent.HitIceTrap` 逐相位、chill 到期边界 tick、chilled Diving cursor、依据整数/float32 的 exit-tick 反算）没有发现新 FAIL。**本席只对视觉/坐标/宽屏席位负责；全项目是否可发布仍由 lead 综合其他两席与全量门禁。**

## 1. 本轮 fresh 实跑

| 检查 | 实测 | 证据 |
| --- | --- | --- |
| 作者 `R49W5M1Probe` 800×600（lead runner，含 build） | exit0；**90 pass / 0 fail**；`R49 VALUES pass=79 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；window visible 800×600 | `runs\w5review7vis_800\run.log`（SUMMARY :680，VALUES :496，DIGEST :257；26 张 png） |
| 同上 1280×720 `-Wide -NoBuild` | exit0；**90 pass / 0 fail**；VALUES 同字段同值；window `visible=1066x600 window=(1280,720)`；battle digest 两窗同 `9C054AD5209480E2` len=1068 | `runs\w5review7vis_1280\run.log`（同上行号；26 张 png） |
| 本席仓库外独立探针 `W5Review7VisualProbe` 800×600 | exit0；**32 pass / 0 fail**；R7V 49 行；R7V SUMMARY :382 | `runs\w5rev7vis_p800\run.log`；10 张 png |
| 同上 1280×720 `-Wide -NoBuild` | exit0；**32 pass / 0 fail**；除第 2 行可见窗口尺寸按预期不同外，去掉 tag / 路径并把像素计数归一后 **48/49 行逐字相同**（唯一差异 `visible=800x600` vs `1066x600`） | `runs\w5rev7vis_p1280\run.log`；10 张 png |
| 静态门禁（主仓 fresh） | `CoordinateGate.ps1` PASS **202 files**；`LevelIdGate.ps1` PASS **183 files**；`git diff --check` clean | 本会话命令输出 |

作者探针 R49 的 R62 两行（fresh 读值，800/1280 同）：`:295` AtBottom chilled、`:296` chilled Grabbing；本报告不把作者 90/0 当作独立证明，以下均用本席 scratch 读数。

## 2. 独立 scratch 的构建/来源

- 把上一轮 scratch 副本复制到 `work\w5-review7-visual-r141\scratchproj`，再用 `robocopy /MIR` 将 `D:\all\项目\PVZGodotZP\src` 全量同步到 674c92b（scratch 的 `src` 与主仓一致，不含旧 review6 探针）；`assets_local` 同步；只在副本新增 `src\Dev\W5Review7VisualProbe.cs/.tscn`。runner：`work\r142-review7-visual-scratch.ps1`（同 lead runner 的隔离 APPDATA/profile/窗口/mute）。
- 真实 `LevelScene` 5-1、seed 20261213、`Engine.TimeScale=0` + 手动 `rt.Step()/SyncVisualFrame()`；真实 Intro→Chooser→`ConfirmChooser`（CABBAGE_PULT,SNOW_PEA,PEASHOOTER,SUNFLOWER,CHERRY_BOMB,WALL_NUT）→Battle；两窗用同一命令序列。
- 强制状态只用于缩短自然等待（如 Diving altitude=8 让一 tick 自然落 AtBottom），未改产品文件；真实 Snow Pea 命中是**自然种植+真实弹道**，没有代理调用。

## 3. R62 chilled 复验（双窗 PASS）

### 3.1 原版锚点与实现
- 源：`Lawn\Zombie.cpp:6596-6599` `IsMovingAtChilledSpeed()`（mChilledCounter>0）；`:6640-6646` `ApplyAnimRate` 减半；`:6649-6666` `UpdateAnimSpeed`；`:4311-4401` `Update`：`UpdatePlaying` 内先 decrement chilled（`:4626-4633`）和 ice（`:4617-4625`），之后 `UpdateZombieBungee`（`:1341-1400`），末尾 `UpdateReanim`（`:4400`）；`:1292-1338` BungeeLanding 的 `anim_idle LOOP blend5 24` 与 `mAnimTime=0.5`；`:1234-1250` play `anim_grab ONCE_AND_HOLD blend20 24`；`:1252-1290` LiftTarget play `anim_raise 36`；`:1365-1372` Grabbing 退出看 `mLoopCount>0`；`PvzpLib\Reanimator.cpp:427-469` `mAnimTime += .01*rate/frameCount`，`ONCE_AND_HOLD` 到 `>=1` 置 loopCount；`Zombie_bungi.json` frameCount idle20/drop9/grab15/raise13。
- 项目（HEAD）：`src\Actors\BungeeComponent.cs:42-46` AnimWeight/Drop/Raise/Idle/Grab step；`:210-285` Tick：Diving/AtBottom/Grabbing/Rising/过期边界按 remaining `ChilledTicks` 定权重；`:225-280`；`src\Actors\ActorInstance.cs:117-130` `BungeeAnimProgress`；`src\Presentation\Actors\PlantZombieActors.cs:2764-2799,2814-2830` 从 progress 取 normalized、`rate=base*chillScale`、blend 每 Host.Tick 一次。
- `ActorSimulation.Step` 在组件前 decrement ice/chilled（`src\Actors\ActorSimulation.cs:288-303`），与源 UpdatePlaying 的顺序一致。`ApplyChill` 公共入口 `:1092-1097`。

### 3.2 双窗独立读数（R7V，800 与 1280 逐字相同，仅像素差）
- **暖态 landing T0**（`p800:350-351`）：`phase=6 clip=anim_idle counter=4 norm=.512 timer=300 elapsed=0 prog=.512 speed=2` → R60 的 blend5→4 与 .512 未回归。
- **chilled AtBottom**（`:352-354`）：`ActorSimulation.ApplyChill(1000,.4)=True`；8 个 Tick：`norms=[.518,.524,.530,.536,.542,.548,.554,.560]`，每 tick delta 全 `.006`（12fps/20f，源暖速应为 .012）；`Body.Speed=1.0`；blend counters `[3,2,1,0,0,0,0,0]`；`ChilledTicks=992`、`elapsed=8`、`StateTimer=292`（**计时器不减速**）、`phase=6`、`ice=0`。
- **chilled Grabbing**（`:356-357`）：进入同 tick `norm=.008 counter=19`；后续 `[.016,.024,.032,.040]`、counters `[19,18,17,16,15]`；`stepsFromEntry=125` 转 Rising（`phase=8`，仍有 chilled=866）；Rising 首帧 `.0138=0.5*36*.01/13`，`Speed=1.5`；`CanBeFrozen=False CanBeChilled=True IceTrap=0`。
- **暖速 Grabbing 时长**：本席用源码 float32 累加单独模拟：`24*.01/15` 需 **63** 次 update 才 `>=1`；chilled `12*.01/15` 为 **125** 次（float32 第125次 1.0000006），与项目 double 的 125 一致，不存在提前/滞后 1 tick。

### 3.3 新角度 A：真实 Snow Pea 实弹命中（不是只调 ApplyChill）
- 真实 Chooser 选 `SNOW_PEA`；`rt.TryPlant(slotSnow,0,2)` 在预置盆（0,2）种下 `P_06`；自然 Step 167 tick 后实弹命中：`hp 450→430`（−20）、`ChilledTicks=1000`、`phase=AtBottom`。命中后 `SyncVisualFrame`：`Body.Speed 2→1.0`，`normHit=.504` 恰等于 `BungeeAnimProgress=2.504` 取模 1 的 cursor（body 光标与内部进度一致）。
- 命中后 6 个 tick：`progress deltas=[.006000,.006000,.006000,.006000,.006000,.006000]`；`Body.Speed` 全程 1.0；`normsAfter=[.510,.516,.522,.528,.534,.540]`（每 tick +.006）。
- 日志 `p800:379-380`、1280 同；截图 `runs\w5rev7vis_p800\w5rev7vis_p800_snowpea_hit_chilled_bungee.png`（已实看：Snow Pea 在 (0,2) 花盆开火，目标 Bungee 在 (5,2) 落点完整显示）及 1280 同名（宽屏左屋/右扩背景、HUD 卡片正常）。

### 3.4 新角度 B：真实 `IceBlastComponent.HitIceTrap` 逐相位与冻结/解冻
使用产品真实 `IceBlastComponent`（来自 catalog 的 `iceBlast` definition）+ 真实 `ActorSceneBridge` host；不是只查 `CanBeFrozen`：

- **Diving**（`p800:363-364`）：`CanBeFrozen=False CanBeChilled=True`；`HitIceTrap` 后 `ChilledTicks=2000`、`IceTrapTicks=0`、`hp 450→450`（不扣 20）、仍 Diving；`Sync` 后 `Body.Speed=1`；8 tick `norms=[.0133,.0267,.040,.0533,.0667,.080,.0933,.1067]` = 8×(.5*24*.01/9)，逐 tick +.013333。**chilled Diving 的 anim_drop 也减半，此路径 R62 之前从未测过。**
- **AtBottom**（`:366-367`）：`HitIceTrap` 后 `ChilledTicks=2000`、`IceTrapTicks=565`（400..599 合法）、`hp 450→430`、`CanBeFrozen(After)=True`；冻住 6 tick：cursor 恒 `.512`、`elapsed=[0,..]`、`StateTimer=[300,..]`、blend counters `[3,2,1,0,0,0]`、`ChilledTicks 2000→1994`、`IceTrap 565→559`；`IceTrapTicks=1; Step()` 解冻 tick：`norm=.518`（ chilled .006）、`Body.Speed=1.0`、`ChilledTicks=1993`、`Timer=299`。
- **Grabbing**（`:369-370`）：`HitIceTrap` 后 `ChilledTicks=2000`、`IceTrapTicks=0`、`hp 450→450`（不扣 20）、`phase=7` 仍 Grabbing；暖态 .016 起后 `norm .024→.032`（chilled +.008），`CanBeFrozen=False`。
- **七相位矩阵**（`:372-373`）：`BungeePhase 4..10` → `CanBeFrozen=[4:False,5:False,6:True,7:False,8:False,9:False,10:False]`；`CanBeChilled` 全 True；`actorPhase=Idle`。与 `Zombie.cpp:8065-8086` 最后一行 + `:8392-8429` 顺序一致。
- `src\Actors\NightPlantComponents.cs:260-273` 的 Bungee clause、`:408-430` HitIceTrap；项目 AtBottom 已允许冻、Grabbing/Diving 已拒绝，实际扣血也遵守门。

### 3.5 新角度 C：chill 到期边界 tick
- 用 `ApplyChill(3,.4)` 构造正常到期：`norms=[.518,.524,.536,.548]`，`Speeds=[1,1,2,2]`，`ChilledTicks=[2,1,0,0]`（`p800:359-360`）。即进入 tick 时 `ChilledTicks 1→0` 后，**同一 tick 就按暖速 +.012**（.524→.536），与源 `UpdatePlaying`decrement 后 `UpdateAnimSpeed`→Animate 的顺序一致；此前 R60/R62 未覆盖“到期同 tick”。
- 同时 R60 的冻结 blend 递减与 AtBottom 暖态 4/.512 均在本轮 scratch 独立重现，未回归。

## 4. R60 之前层序复验（双窗 PASS）

- 独立运行时 EffectiveZ（`p800:168-169`）：`Stage −20/eff−20; PoolCaustic −19/eff−19; LowestBoardZ −9; Ice0 eff−9; Crater0 −12/eff−7; Grave0 −10/eff−5; GroundShadowRow_0 −9/eff−4; BungeeShadowRow_0 −8/eff−3`；chooser row0 预览 Bungee body eff=12；row0 初始 Bungee root eff=−2、sprite eff=−2、target eff=59、plant eff=5。
- **真实像素 A/B**：只切 `BungeeRowLayers[0].Visible`：800 **1557 px** / 1280 **2238 px**；只切 `GroundShadowRow_0.Visible`（真实 row0 Z_01）：800 **902** / 1280 **1325 px**；隐藏 row0 初始 AtBottom Bungee Sprite：800 **6496** / 1280 **9361 px**（可见而非仅 Visible 旗标）。对应 `runs\w5rev7vis_{p800,p1280}\*_chooser_bungee_shadow_on/off.png`、`*_row0_z01_shadow_on/off.png`、`*_row0_bungee_atbottom_on/off.png`。
- 相关实现：`src\Level\LevelLayerZ.cs:39` Stage=−20；`src\Level\LevelScene.cs:637,650`；`src\Core\RowBandZ.cs:31-35` 负槽不变。**R62 没有动这些文件。**

## 5. 范围、限制、复现索引

- 本席只负责 W5-M1 5-1 的视觉/坐标/宽屏。未重跑 Core / validate-data / selftest / save golden / 旧 50 关 R-probe（其他席位）；未验 5-2..5-10、5-5/5-7、全关卡完整自然通关。只 fresh 跑作者双窗 R49、静态两门禁、独立 scratch 双窗。
- 未真种植 Ice-shroom（首通 5-1 睡眠且 Coffee Bean 不在首通池）；用产品真实 `IceBlastComponent` definition + 真实 host 调 `HitIceTrap`，是实际执行路径。真实 Snow Pea 已用自然发射验证，未手工调 `ChilledTicks` 得到该结果。
- 独立探针通过合法可达状态注入（Diving altitude=8 一 Step 自然落 AtBottom；然后组件/计时器/rt.Step）缩短等待，和上一轮同类方法一致；未改 production/test 或任何被审仓库文件。
- **作者 R49 fresh**：`D:\all\项目\DSH工作区\runs\w5review7vis_800\run.log` / `...\w5review7vis_1280\run.log`（各 90/0，同 digest `9C054AD5209480E2`）；截图各 26 张 `w5review7vis_{800,1280}_*.png`（已实看 02/04b/03b 等关键帧）。
- **独立 scratch**：`work\w5-review7-visual-r141\scratchproj\src\Dev\W5Review7VisualProbe.cs/.tscn`（只在副本）；runner `work\r142-review7-visual-scratch.ps1`；日志 `runs\w5rev7vis_p800\run.log`、`runs\w5rev7vis_p1280\run.log`（R7V pass=32 fail=0）；截图各 10 张 `w5rev7vis_{p800,p1280}_*.png`（已实看 `snowpea_hit_chilled_bungee` 双窗；`battle_25_pots`、`chilled_atbottom` 等）。
- **关键项目行（HEAD 674c92b）**：`src\Actors\BungeeComponent.cs:42-46,210-285`；`src\Actors\ActorInstance.cs:117-130`；`src\Actors\NightPlantComponents.cs:260-274,408-430`；`src\Actors\ActorSimulation.cs:288-303,1092-1097`；`src\Presentation\Actors\PlantZombieActors.cs:2755-2833`；`src\Level\LevelLayerZ.cs:39-41`；`src\Level\LevelScene.cs:637,650`；`src\Core\RowBandZ.cs:31-35,48-52`。
- **关键原版行**：`Lawn\Zombie.cpp:1234-1250,1252-1290,1292-1338,1341-1400,4311-4401,4617-4633,6596-6666,7526-7544,8039-8086,8380-8429`；`PvzpLib\Reanimator.cpp:427-469,1065-1073,1335-1345`；`Zombie_bungi.json` frameCount（idle20/drop9/grab15/raise13）。

**最终判定：第七轮视觉/坐标/宽屏席位 PASS，0 个新 FAIL。** R62 的 chilled 动画/Grabbing 时长与 CanBeFrozen-only-AtBottom 及 R60 层序均被双窗独立复现；此前 R60/R58 的 blend/freeze 亦未见回归。
