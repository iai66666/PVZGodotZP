# W5-M1 第五轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：fresh `w5-review5-data`（只读验证；未参与 R49–R58 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review5`。
> 项目：`D:\all\项目\PVZGodotZP`；`HEAD=d630c9a648fa924d17bcc5895f2fc2bbd52d44f7`（d630c9a，R58「第四轮三审 3 项修复」）。开工 `git status --porcelain` 为 0 行；本席未改 production/test、未 commit；仓库内唯一新增为本报告。
> 原版证据：`work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。独立 scratch 副本、探针、日志、截图全部在仓库外 `D:\all\项目\DSH工作区\work\w5-review5-data` 与 `runs\w5rev5data_*`，不进入被审仓库。
> 环境：Windows 真窗（非 headless），`--mute`，隔离 APPDATA/profile，seed=20261213，en，800×600 / 1280×720 -Wide，无 HD。

## 0. 结论（给 lead）

**FAIL（数据 / 交互 / 预览席位）：R58 的负向 z 重排把 row0 压到 StageLayer 之下，产生 1 个新的全局回归 W5-R5-DATA-01（高，G6/G7 + 预览）。** R58 要修的第四轮 3 项在 row2 上双窗独立复核全部 PASS；5-1 data/cap/奖励与旧门禁/旧回归大多通过，但新层号破坏 row0 的绝对层序下界，并在旧关卡 2-7 的 R92 实窗探针中复现失败。

| 编号 | 结果 | 摘要（均 800×600 + 1280×720 双窗逐值复现） |
| --- | --- | --- |
| **W5-R5-DATA-01** | **新 FAIL（高）** | `LevelLayerZ.EntityRoot=5`，而 R58 把 row0 的 local z 压到 0 以下：普通地面影 `GroundShadowRow_0=-9→eff -4`、Bungee 影 `BungeeShadowRow_0=-8→-3`、初始 Bungee root `BungeeInitial(0)=-7→-2`、`GraveLayer_0=-10→-5`（R58 前分别 eff 5/1/2/2）。结果：**5-1 预览 Bungee 影子消失；5-1 战斗 row0 普通僵尸地面影全消失；row0 初始那包 Bungee 本体/ARMS 消失（只剩纸靶浮空）；row0 墓碑消失**。旧 2-7 的 R92 探针 fresh 18/19 FAIL（row0 shadow A/B above=0、below=0），是直接旧回归证据。 |
| 第四轮 3 项 | PASS | row2 链 `Grave190<GroundShadow191<BungeeShadow192<Initial193<ARMS195<InitHit196<InitEffect197<Plant200`；hit253<target254；blend 5→4→3 / 20→19，额外 render Sync 不重复扣；真实 Cabbage 命中/解冻路由正确。 |
| 5-1 data / cap / 奖励 / 旧回归 | PASS（除 W5-R5-DATA-01 波及的 R92） | 作者 R49 探针双窗 76/0；VALUES 一致；50 关 JSON 独立 parse 与 capability 一致；R175 37/0、PreviewRng45 80/0、R129 405/0、R119 61/0、R159 61/0、R131 103/0、R134 101/0、R139 160/0、R120(zh-CN) 50/0。 |

本席只判自己的席位：这个 FAIL 是**数据/交互/预览席可独立复现的新回归**，不依赖作者 76/0 的自测结论；旧 R92 的失败同时说明 R58 改动没有跑过它自己更新过的那条旧探针。

## 1. 本轮 fresh 基线（全部本会话自己跑，不是转述 R58）

| 检查 | 本轮实测 | 证据（`D:\all\项目\DSH工作区\` 下） |
| --- | --- | --- |
| `git rev-parse HEAD` / 开工 status | `d630c9a…` / 0 行 | 本会话首条命令 |
| `r142-chooser-rerun.ps1 … R49W5M1Probe` 800×600（含 build） | exit0，build **0 errors / 0 warnings**，**76 pass / 0 fail**；`VALUES … pass=71 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；digest `9C054AD5209480E2 len=1068` | `runs\w5rev5data_800\run.log:180,431,432,607`；`runs\w5rev5data_800\build.log` |
| 同上 1280×720 `-Wide` `-NoBuild` | exit0，**76 pass / 0 fail**；同 VALUES 字段（只 tag/wide 不同）、同 digest | `runs\w5rev5data_1280\run.log:180,431,432,607` |
| 全量 Core `dotnet test …Core.Tests.csproj --no-build --nologo` | **1926 passed / 0 failed** | `work\w5-review5-data\core.log` |
| Godot headless `--validate-data`（隔离 APPDATA） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=9 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `work\w5-review5-data\validate-data.log` |
| CoordinateGate / LevelIdGate | **PASS 202 files / PASS 183 files** | `work\w5-review5-data\coordinate-gate.log`、`levelid-gate.log` |
| CapabilityReport `--check` | exit0，capability report is current | `work\w5-review5-data\capability-check.log` |
| 1-1 LevelScene `--selftest --mute` | **239 pass / 0 fail** | `work\w5-review5-data\selftest-1-1.log` |
| `tools\save_golden\run-save-golden.ps1`（GODOT_BIN 隔离） | **pass=30 fail=0** | `work\w5-review5-data\save-golden.log` |
| 本席仓库外独立探针 `W5Review5DataProbe` 800×600 (`w5rev5data_p800c`) | exit1（预期：新 FAIL），**35 pass / 8 fail**；8 fail 全部是同一根因（preview shadow ×2、row0 绝对层 ×4、row0 影像素 ×1、row0 Bungee 像素 ×1） | `work\w5-review5-data\runs\w5rev5data_p800c\run.log` |
| 同探针 1280×720 `-Wide` (`w5rev5data_p1280c`) | exit1，**35 pass / 8 fail**；除 tag/像素数外逐行同值 | `work\w5-review5-data\runs\w5rev5data_p1280c\run.log` |

独立探针只住在仓库外副本 `work\w5-review5-data\scratchproj`（从 HEAD 复制 `.godot`/`assets_local`/`src` + 顶文件；仅新增 `src\Dev\W5Review5DataProbe.cs/.tscn`；构建 `work\w5-review5-data\scratch-build.log` exit0；runner `work\w5-review5-data\run-scratch.ps1`）。

## 2. 新 FAIL W5-R5-DATA-01（高，G6/G7）— R58 重排负向槽后 row0 全在 StageLayer 后面

### 2.1 静态层号（可验证的算术）
- `src\Level\LevelLayerZ.cs:34`：`EntityRoot=5`；`StageLayer.ZIndex=0`（`LevelScene.cs:636-643`，root 级）。Godot `z_as_relative` 默认 true，子 `CanvasItem` 的 effective z = 祖先 ZIndex 之和 + 自身 ZIndex。独立探针实测 `stageEff=0 entityRootEff=5`。
- R58 `src\Core\RowBandZ.cs:26-35,48-52`：`Ice=-14 Crater=-12 Grave=-10 GroundShadow=-9 BungeeShadow=-8 BungeeInitial=-7 BungeeInitialHit=-4 BungeeInitialEffect=-3 Plant=0`。
- `GroundShadowLayer.cs:130,145` 给 `GroundShadowRow_{row}`/`BungeeShadowRow_{row}` 直接用 `RowBandZ.GroundShadow/BungeeShadow(row)`；`ActorRenderOrderRules.cs:72-74,94,97-104` 给初始 Bungee root `RowBandZ.BungeeInitial(row)`、initial effect `BungeeInitialEffect(row)`、target `ProjectileSlot+4=54`；`LevelScene.cs:699` 的 `GraveLayer_row` 用 `Grave(row)`。
- row0 的 effective z：**GroundShadowRow_0 = 5-9 = -4**（<0）；**BungeeShadowRow_0 = 5-8 = -3**；**BungeeInitial root = 5-7 = -2**；**GraveLayer_0 = 5-10 = -5**；Crater_0=5-12=-7；Ice_0=5-14=-9。`BungeeInitialHit(0)=5-4=1`、`BungeeInitialEffect(0)=5-3=2` 反而在 stage 0 之上——所以 row0 会出现“body 不见、命中/解冻粒子还在”的倒挂。
- 对照 R58 前 `c50f8ec`：`Ice=-10 Crater=-6 Grave=-3 BungeeShadowOffset=Grave-1=-4`，普通影行层 `ZIndex=RowBandZ.Plant(row)`，初始 Bungee `Grave(row)`，initial effect `GraveOffset+2=-1`。row0 分别 eff 5 / 1 / 2 / 2——**都 > StageLayer 0，是 R58 这次新压下去的**。

### 2.2 5-1 预览：Bungee 专属影子从可见变不可见（intro 与 chooser 双态）
独立探针在真实 `LevelScene` 5-1 Intro（`rt.SeekTo(6500)`，`Phase=Intro`）读预览：`bungeeRow=0 phase=10 actorZ=7 actorEff=12 layer=BungeeShadowRow_0 layerZ=-8 layerEff=-3 stageEff=0 itemCount=1 itemX=943 itemY=142 scale=1.5`。影 item 仍在、层内容仍在，但层 effective z 已低于 StageLayer。
- 只切 `BungeeShadowRow_0.Visible` 的 A/B：**intro 800 diff = 0 像素；chooser 800 diff = 0 像素；1280 两者同为 0**。
- **对照（证明层有可画内容）**：临时把同一 `BungeeShadowRow_0.ZIndex` 从 −8 抬到 1 再 Visible A/B → **diff=1678 px，bbox (560,138)-(655,181)@800；diff=2455 px，bbox (991,166)-(1106,217)@1280**。
- **普通预览影没坏**：`GroundShadowPreviewLayer` 固定 z=4（eff 9，未被 R58 改）；intro 只关它的 A/B diff=6773 px@800 / 9928 px@1280；预览 Bungee 本体 actorEff=12 > stage，仍可见。
- 结论：**R58 后 5-1 chooser/intro 的预览 Bungee 没有影子**，而第 4 轮 data 报告里同一 chooser A/B 在旧 z=−4（eff 1）曾确实有影。截图：`w5rev5data_p800c_preview_street_base.png`、`w5rev5data_p800c_chooser_base.png`（两窗同名 `_1280c_`）。

### 2.3 5-1 战斗：row0 普通僵尸地面影全消失（引擎级，旧关同受影响）
真实 5-1 Battle，`rt.Bridge.Spawn(Z_01, x=420, Row0Y(420)=40, row=0, ai=false)` 后 `GroundShadowLayer.Source()` 返回 item `(443,132) scale1`（=stateX+23），证明逻辑 item 存在；`GroundShadowRow_0.ZIndex=-9, eff=-4`。
- 只切 `GroundShadowRow_0.Visible`：先测 baseline 噪点 `noise=0`，**整屏 A/B diff=0 px**（800 与 1280 同为 0）。
- **对照 1**：临时把 `GroundShadowRow_0.ZIndex` 抬到 1（eff 6）→ A/B diff=**1008 px**，bbox (455,136)-(518,163)@800；**1446 px**，bbox (706,163)-(782,196)@1280。
- **对照 2**：同型真 Z_01 放 row1（同 x=420）→ item 存在；`GroundShadowRow_1.ZIndex=91, eff=96`；关它 A/B diff=**955 px**@800 / **1414 px**@1280。
- 结论：row0 普通僵尸影不是 item 生成失败，而是**画在 StageLayer 之下被整幅背景盖掉**。这是 `GroundShadowLayer` 通用行代理，所有地形/旧关的 row0 都适用（不是 5-1 专属）。截图/裁图：`w5rev5data_p800c_row0_z01_shadow_raised_z1.png`、`work\w5-review5-data\crop_row0_z01_shadow_ab_3x.png`。

### 2.4 5-1 战斗：row0 初始 Bungee **本体/ARMS 消失，纸靶浮空**
真实 5-1 Battle（25 盆里 **row0 有 5 个 FlowerPot**，`BATTLE_ROW0_POTS plantsRow0=5 totalPots=25`；`BungeeComponent.PickTarget` 循环 `for y < host.RowCount` 且对植物给 weight 10000，`BungeeComponent.cs:132-148,167-170`；天空空投 y 也 0..4——row0 是 5-1 自然可达的 Bungee 目标行）。
- 真实 spawn `Z_21` x=280 row0，置真实 `BungeePhase=AtBottom, targetCol=3, Altitude=0, StateTimer=10000` 并 `SyncVisualFrame`：`phase=6 rootZ=-7 rootEff=-2 stageEff=0 targetCol=3`；其 row0 的 col3 是预置 FlowerPot。
- **像素 A/B**：`b0node.Visible=true→false`（actor root，`Sync` 不会重写 root Visible，探针实测 afterHide=False）→ **stage 可见时整屏 diff=3004 px@800 / 4525 px@1280**；**仅隐藏 StageLayer 后同一 toggle diff=7396 px@800 / 11940 px@1280**。**多出的 4392 px@800 / 7415 px@1280 正是被 StageLayer 盖掉的 Bungee body/ARMS**；stage 可见时那 3004/4525 px 是仍能越过 stage 的子节点（纸靶 z 绝对 254 → actor root -7 + 子相对 261 = eff 259）。
- **真窗图**：800 baseline `w5rev5data_p800c_row0_bungee_baseline_stage_visible.png` 只有 (≈300,170) 的红白纸靶，没有 Bungee；同状态仅 `StageLayer.Visible=false` 的 `..._row0_bungee_stage_hidden.png` 可见完整 Bungee（顶部 ~ (250..390,87..205)）。1280 同名 `_p1280c_` 复现。裁图 `work\w5-review5-data\crop_row0_bungee_baseline_vs_stagehidden_2x.png`。
- 之后真实 `StateTimer=0; rt.Step()`：row0 Bungee 确实抓走 col3 的预置 FlowerPot（`phase=7 flag=True targetHandle=25`），root 变成 `Projectile(0)=50`（eff 55）→ **只有 Diving/AtBottom 初始层隐藏，Grabbing 后可见**；`targetAbs=54 == BungeeTargetZIndex(0)=54` 也随规则正确。两窗相同。
- 同源倒挂：row0 `BungeeInitialHit(0)=-4→eff1`、`BungeeInitialEffect(0)=-3→eff2` 仍 > stage，命中的 splat/解冻冰屑会在没有身体的 row0 上空浮。

### 2.5 旧关同根复现（R92 fresh 失败）+ 4-5 风险
- 旧探针 `src\Dev\R92GraveCoinProbe.cs` 本轮 fresh 800×600：**checks=19 pass=18 fail=1**，唯一 FAIL 正是 R58 改过的 A/B：`row0 shadow is composited over the tombstone … above=0 below=0`；日志 `SHADOW A/B row0 z=-9 (above GraveLayer -10): diffPixels=0`，再抬/压 z `-11 (below GraveLayer): diffPixels=0 delta=0`。`runs\w5rev5data_r92\run.log:365`。
- 同一 R92 日志 `LEVEL graves init count=11 positions=[(4,0)…;(8,0)…]`（`run.log:52`）：2-7 的 row0 有 (4,0)、(8,0) 两个真墓碑；`w5rev5data_r92_tomb_centered_2-7.png` 中这两格是空草地、下一行墓碑仍可见（裁图 `work\w5-review5-data\crop_2-7_row0_graves_missing_2x.png`）。`GraveLayer_0.ZIndex=-10 eff=-5`，R58 前 eff 2。
- 4-5 静态同根（本席未另起 4-5 真窗）：`LevelScene.ScaryPotter.cs:69,79,97` 的 `ScaryPotLayer_row`/`ScaryPotHighlightLayer_row` 用 `RowBandZ.Grave(row)`，`:240` rake `player.ZIndex=RowBandZ.Grave(rake.Row)`；row0 对应层现 eff −5。规则 `GravePlacementRules.cs:54-68` 的 `NextBelow(BoardGeometry.MaxRows)` 确实允许 row0。**建议修后同时补 2-7/4-5 row0 的旧关真窗/或者把 row0 整体抬回 stage 之上。**

### 2.6 一句话修法方向（供 lead 派工；非本席改码）
`EntityRoot=5` 只留了 5 个正槽；R58 把 10+ 个预植物槽压进负数，却没有同步抬高 `EntityRoot`（以及 root 级固定层、`LevelLayerZ.*` 基准）或为 row0 增加保底。修法不能只改某个层：要让**所有 row0 board 层（Ice/Crater/Grave/GroundShadow/BungeeShadow/BungeeInitial/cargo/ARMS/initial hit/effect、普通影、墓碑、ScaryPot/rake）的 effective z > StageLayer(0)**，同时保持 5 行/6 行、`HighestBoardZ`/TopUi seam 与 row r<row r+1 跨行序不变；并补 row0 双窗断言（preview/chooser Bungee shadow、row0 普通影 A/B、row0 initial Bungee、2-7 墓碑与 R92 A/B）。

## 3. 第四轮 3 项复验 — 独立双窗 PASS（不是仅引用作者日志）

本席探针在 5-1 真 Battle 中先种真 Cabbage (2,2)+(3,2)；以下数值 800 与 1280 逐字段相同（仅像素数/宽屏缩放变）。

### 3.1 REVIEW4-MECH-01 / DATA O1（普通影压初始 Bungee；初始 hit/thaw 同 z）— 修好，PASS
- row2 实测常数：`Grave(2)=190 < GroundShadowRow_2=191 < BungeeShadowRow_2=192 < BungeeInitial(2)=193 < ARMS=195 < BungeeInitialHit(2)=196 < BungeeInitialEffect(2)=197 < Plant(2)=200`；`normalHit=245, bungeeHit=253, target=254`。
- 真 Z_21@440,row2 AtBottom(flag=false)、冻结 IceTrapTicks=10000；Cabbage 自然命中 → `hp=410（450−40），fx 0→1, anchored=7`，7 个 anchored sprite 全部只被 `BungeeInitialHitParticlesRow_2`(196) 的 SpriteFilter 接受，normal245/bungeeHit253 都拒绝；root 仍 193、flag=false。
- 真同排 static Z_01@440,row2 的 ordinary shadow item `(463,302)`，top-left 同值，Bungee foot=304 → `footOverlap=True`（影矩形确实叠到脚）但层 z=191 < root193（正常树序不会反画）。
- 初始解冻：`IceTrapTicks=1; rt.Step()` 新 `ParticleEffect_ice_trap_release_*` 节点 `iceZ=197 == ZombieEffectZ(ih,0)`，`197>InitHit196>ARMS195>root193>shadows191/192`，且 `< Plant200`、`< targetAbs254`、`iceTicks=0`。

### 3.2 REVIEW4-MECH-02（Bungee AtBottom/Grabbing reanim StartBlend）— 修好，PASS
- 真实 `Altitude=8 → rt.Step(); SyncVisualFrame`：`phase=6 clip=anim_idle MaxBlendCounter=5`。
- 不加 `rt.Step()`、只额外 `SyncVisualFrame()` ×3（模拟多个渲染帧）：blend 仍 **5**（不重复扣/不重启）；逐 100Hz `rt.Step(); Sync`：**5→4→3**。
- `StateTimer=0 → rt.Step(); Sync`（空 col5 路径）：`phase=7 clip=anim_grab MaxBlendCounter=20`，`flag=false`；同 tick 额外 Sync ×2 仍 **20**，下一 tick **19**。

### 3.3 VIS4-01（Grabbing thaw 253 == paper target 253）— 修好，PASS
- 真 Grabbing（bait Cabbage@(3,2)，`rt.Step` 真实进入）：`phase=7 flag=True root=250 targetAbs=254 == BungeeTargetZIndex(2)`，target Visible=true；`hitZ=253 = zombieEffectZ0`，`253>root250/ARMS252` 且 `253<target254`。
- 真 Cabbage 命中冻结的 Grabbing Bungee：`hp=410, fx 1→3, anchored=10`，全部只进 `BungeeHitParticlesRow_2`(253)，normal245/initial196 不接受；root 保持 250。
- 解冻 event：`iceZ=253 == ZombieEffectZ(bg,0)`，`253>root250/ARMS252` 且 `253 < targetAbs254`；`iceTicks=0`。
- 因此第四轮 data 报告 O1（initial-hit 层与 GroundShadowRow 同 z 先插）随 191<196 正式消失；本轮不再是“同 z 靠树序”。

## 4. 5-1 data / cap / 奖励 / 旧回归（fresh，本席范围）

1. **50 关 JSON 独立 parse**（`work\w5-review5-data\parse-levels.ps1` → `level-parse.txt`）：schema **2×8 / 3×42**；`capabilities.levelScene` **true×41 / false×1 / 缺省×8**；5-1：schema3 index41 cap=true terrain roof rows5 playable0..4 **next=5-2** **reward=[FLOWER_POT]** seedBank chooser capacity10 required6 **pool33（含 CABBAGE_PULT、不含 FLOWER_POT）** allowed `[ZOMBIE,CONEHEAD_ZOMBIE,BUNGEE_ZOMBIE]`；waves10 flagWaves[9] w5/w9 intro+forced BUNGEE；firstCountdown1800（waves）、firstCountdownReplay1800；music `grazetheroof` loopOffset `3.999637188208617`；dave `first-1201`；intro duration8380 house `PLAYERS_ROOF` types `[Z_01,Z_02,Z_21]`；presentation `background5.jpg -220 slots6`；lawn mowerEntryTicks550；readySetPlant duration1830。
2. **数据范围/哈希**：`git diff --name-only 4bab99a..HEAD -- src/Data/Levels` 只有 `src/Data/Levels/5-1.json`；`actors.json SHA256=1827533A1A4243AB104DFA307866E60945953A2D3EAF0AA2ACFFD6FA528E87DC`；`5-1.json SHA256=3E1D9977BEB6DA832104D85E83B5D6E80DE05F44C5A3448A6C5A8C0C12C048D8`。
3. **路由/能力**：独立探针 `routed=41 area5=[5-1]`；5-2..5-10 均不可路由；CapabilityReport current。
4. **真窗数据/奖励**：fresh R49 双窗 `VALUES pass=71 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`，同 battle digest `9C054AD5209480E2 len=1068`；真实 Intro→Chooser(pool33/req6)→ConfirmChooser→Battle(25 预置盆、grazetheroof)→…→奖励卡收集→Won→persist 42+FLOWER_POT。
5. **本轮旧回归实跑**（800×600，lead runner，`-NoBuild`；`work\w5-review5-data\regressions-summary.txt`）：`R175EndToEndProbe` **37/0**；`PreviewRngR45` checks=80 fail0；`R129PoolPreview` **405/0**；`R119PreviewHint`(zh-CN) **61/0**；`R159World4Level410` **61/0**；`R131HitFxLayerProbe` **103/0**；`R134ProjectileRowLayerProbe` **101/0**；`R139HealthOverlayProbe` **160/0**；`R120ProgressZProbe`(zh-CN) **50/0**（第一次用 −Locale en 得 49/1，那条是探针自身 zh 本地化前置，重跑 zh-CN 全过，**不计** W5 回归）；**`R92GraveCoinProbe` 18/19 FAIL = W5-R5-DATA-01 的直接旧回归证据**。
6. **未变**：5-2..5-10 / 5-5 BungeeBlitz / 5-7 Umbrella / HitOuchy 仍 pending（不是本轮交付）；本席没有把 76/0 当全绿背书，上面的 PASS 只限本席列出的 checks + 文件:行。

## 5. 观察 / 边界（不单独计 FAIL）
- **O1（低，潜在）**：`ZombieEffectZ(actor, offset=1)` 默认值对 Grabbing Bungee 仍给 `50+3+1=254`，现在与 `BungeeTargetZIndex=254` 同 z；本轮在 5-1 未找到会对 Grabbing Bungee 走默认 offset 的可达 caller（ICE_TRAP_RELEASE 显式 offset0 →253）。若以后新增附着效果仍用默认 offset，同 z + 后加 event 会落回“event 盖纸靶”。建议顺手把 Bungee 默认 offset 调回不高于 0 或加显式说明；**不是本轮 FAIL 依据**。
- `RowBandZ.cs` 顶部旧注释仍写 `ice(-10)<crater(-6)<grave(-3)`（与 R58 新常数不符，纯文档）。
- 本席未在 4-5 起真窗验证 ScaryPot 花瓶/rake 的 row0 消失（仅按同一 `RowBandZ.Grave(row)` 层号+Stage floor 静态外推）；**实测确认的是 5-1 row0 影/预览/Bungee，以及 2-7 R92 的实际失败和截图**。
- 本席没有做：全部 W1–W4 视觉/音频逐帧、全部旧 R-probe、5-2..5-10、存档更多 seed；本轮仅数据/交互/预览席。

## 6. 证据索引（均在 `D:\all\项目\DSH工作区\`，除本报告）
- 本报告（仓库内唯一新增）：`docs/INDEPENDENT_W5_M1_REVIEW5_DATA_R141.md`。
- 基线：`work\w5-review5-data\{core.log,validate-data.log,coordinate-gate.log,levelid-gate.log,capability-check.log,selftest-1-1.log,save-golden.log}`；`work\w5-review5-data\level-parse.txt`；`work\w5-review5-data\scratch-build.log`。
- 作者探针 fresh：`runs\w5rev5data_800\run.log`、`runs\w5rev5data_1280\run.log`；`runs\w5rev5data_800\build.log`。
- 独立探针：`work\w5-review5-data\scratchproj\src\Dev\W5Review5DataProbe.cs/.tscn`；runner `work\w5-review5-data\run-scratch.ps1`；日志 **`work\w5-review5-data\runs\w5rev5data_p800c\run.log`（35/8）**、**`…\w5rev5data_p1280c\run.log`（35/8）**。
- 独立探针截图（`work\w5-review5-data\runs\w5rev5data_p800c\` 与 `…p1280c\`）：`w5rev5data_p800c_row0_bungee_baseline_stage_visible.png`、`…_row0_bungee_stage_hidden.png`、`…_row0_z01_shadow_raised_z1.png`、`…_preview_street_base.png`、`…_chooser_base.png`、`…_initial_hit_after_r58.png`、`…_initial_thaw_after_r58.png`、`…_grabbing_hit_after_r58.png`、`…_grabbing_thaw_after_r58.png`（1280 对应 `_p1280c_`）。
- 裁图：`work\w5-review5-data\crop_row0_bungee_baseline_vs_stagehidden_2x.png`、`crop_row0_z01_shadow_ab_3x.png`、`crop_2-7_row0_graves_missing_2x.png`。
- 旧回归：`work\w5-review5-data\regressions-summary.txt`；`runs\w5rev5data_{r175_800,previewrng45,r129pool,r119hint,r159_410,r131,r134,r139,r120zh,r92}\run.log`；**R92 失败** `runs\w5rev5data_r92\run.log:52,365`，截图 `runs\w5rev5data_r92\w5rev5data_r92_tomb_centered_2-7.png`、`…_shadow_over_grave.png`。
- HEAD 源码行：`src\Level\LevelLayerZ.cs:34`；`src\Core\RowBandZ.cs:26-35,48-52`；`src\Presentation\Combat\GroundShadowLayer.cs:128-131,145`；`src\Actors\ActorRenderOrderRules.cs:72-74,94,97-104`；`src\Level\LevelScene.cs:636-643,699,715`；`src\Level\LevelScene.ScaryPotter.cs:69,79,97,240`；`src\Actors\BungeeComponent.cs:132-148,167-170`；`src\Core\GravePlacementRules.cs:54-68`。R58 前对照：`git show c50f8ec:src/Core/RowBandZ.cs`、`:src/Presentation/Combat/GroundShadowLayer.cs`、`:src/Actors/ActorRenderOrderRules.cs`。
- 原版相对 `work\pvz_research\_src\PvZ-Portable\src\Lawn\`（前轮已引，未改）：`Board.cpp:6200-6205,6412-6431`（ground shadow item 在 body 前，GROUND 200003）、`Zombie.cpp:301-340,898`（Bungee 初始 GRAVE_STONE 301007）、`Zombie.cpp:1234-1250,1292-1338`（有效抓取/落地/StartBlend 5/20）、`Projectile.cpp:911-931`、`Zombie.cpp:6332-6345,8349-8363`（附着粒子在 body item 内）、`Board.cpp:6210-6217`（纸靶是独立 PROJECTILE+1=305001，>body 305000）。
