# W5 M1 第二轮独立验证 — 机制 / 音频（R141）

> 验证代理：fresh `w5-review2-mech`；`tree=tree-e9fc03cd373e4dd5`；`task=w5-review2`。  
> 项目：`D:\all\项目\PVZGodotZP`；开工及收尾 `HEAD=21515827d0f0ab86e4cb7e9ccc7e6f180a59ead4`（2151582），开工工作树 clean。  
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。  
> 权限：未改 production/test、未 commit；本席只新增本报告。附加观测只在仓库外 `work/w5-review2-mech-r141` 与 `work/w5-review2-mech-harness`，不是仓库交付。

## 0. 结论（先给 lead）

**FAIL / 仍需打回。** R52 对首轮 7 个机制/音频项的修复主路径成立，作者探针本体双窗均 **59/0**；但本轮发现 **2 个新的、可定位的 FAIL**（一个是 5-1 当前真实街景可见/耗 RNG 的缺陷，一个是 Bungee 合成体绝对渲染层仍未按源实现）。因此不能把“作者探针 59/0”当成首轮 15 项全关闭。

| 新编号 | 严重度 | 结果 | 摘要 |
| --- | --- | --- | --- |
| **W5R2-MECH-01** | 高（5-1 首通必现） | FAIL | 5-1 街景预览的 row4 正常僵尸仍走普通 Y→X 双抖动；漏了源 `CutScene.cpp:172-180` 的 `CanShowAlmanac()/CanShowStore()` 分支（5-1 的 Level41 必命中）：该分支只抽 X、Y 必须保持基准。实测 row4 两槽 Y 各多 3/2px，并多耗一次共享 RNG。 |
| **W5R2-MECH-02** | 高（层序/ARMS 邻接，交视觉席复核） | FAIL | R52 只做了 Bungee 合成体内部相对 Z，未实现源绝对 RenderOrder：源 carrier 初始 `GRAVE_STONE+7` **低于植物**、Grabbing 起切到 `PROJECTILE`；纸靶在 `PROJECTILE row+1` **高于 carrier**。项目 carrier 每帧仍是普通僵尸槽（row3=310，植物=300），纸靶 `ZIndex=-2` 在 carrier 之下。 |

结论范围：本席负责机制/音频，但按要求复核首轮 15 项（含其视觉/预览修复），也对 ARMS 修复后的层序做了源/项目对照；未对听感、整局旧 40 关全量真窗作背书。

## 1. 本席独立实跑（不是只转述作者报告）

1. `git rev-parse HEAD` -> `2151582...`，`git status --porcelain` 开工无输出；`dotnet build PVZGodotZP.sln -c Debug --nologo` exit 0（0 error）。
2. 全量 Core：`dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo` -> **1926 passed / 0 failed**。
3. 用 lead 的 runner（`work\r142-chooser-rerun.ps1 -Scene res://src/Dev/R49W5M1Probe.tscn -NoBuild -Locale en -TimeoutSec 300`）fresh 跑：
   - 800×600：`runs\mech2-r141-800\run.log`，exit0，**59 pass / 0 fail**，`R49 VALUES ... pass=54 fail=0`，digest `9C054AD5209480E2`。
   - 1280×720 `-Wide`：`runs\mech2-r141-1280\run.log`，exit0，**59 pass / 0 fail**，同 digest `9C054AD5209480E2`。
4. `CoordinateGate.ps1` PASS 202 files；`LevelIdGate.ps1` PASS 183 files；`git diff --check` clean。
5. **新方法**：在仓库外复制当前 HEAD 源码+本地资产，成为 `work\w5-review2-mech-r141\scratchproj`，只给外部副本的 R49 探针加 REVIEW2 日志（不改断言、不改主仓）。收到 isolated AppData 以 800×600 重跑，exit0、仍 **59/0**，并输出 `REVIEW2 ...`。证据 `work\w5-review2-mech-r141\run\review2-800.log:105-106,227`。
6. 另写纯外置 harness `work\w5-review2-mech-harness`（引用 HEAD 已构建 DLL），实测 Cabbage 发射调用序、整数中心、Z_21 矩形与预览高度曲线；输出在 `work\w5-review2-mech-harness\harness.out.txt`。这不是作者 Core 测试。

外置 harness 原文（关键）：
```text
PLANT P_33 Proj=CABBAGE ...; target X=419.6 body={Left=36,Width=42,Right=78} top=0
LOB velocity=(3.2093287,0,-7.65) acc=0.115 zombieSpeed=0.31761104 zombieY=250 targetX=419.6
ORDER cue:throw:preHash=FDFCC0682314F3F4 > cue_drawn > spawn_lobbed:preHash=FDFCC2682314F75A > rotation_drawn
Z21 span left=-20 width=110 top=22 alt=0 sourceRect=[380,490]x[322,437]
CABBAGE(340,330..370) overlap project=True expected=true; y=281 project=False expected=false
POT s0=False / s1=False / s2=True
CURVE_0_200_mismatches=0
```

整数中心复算：`int(419.6)+36+42/2=476`；源 leadX=`speed*50=15.880552`，x原点=45，则 rangeX=`476-15.880552-45-30=385.119448`，`/120=3.2093287`，与 harness 的 `velocityX` 逐位一致；若保留旧 float 中心 476.6 会得 3.21766。

## 2. 新 FAIL #1 — W5R2-MECH-01：5-1 屋顶街景 row4 仍做非法 Y 抖动（真实预览可见、RNG 多抽）

### 2.1 原版证据

- `CutScene.cpp:172-180`（`PlaceAZombie`）：
  ```cpp
  else if (theGridY == 4 && (mApp->CanShowAlmanac() || mApp->CanShowStore()))
      aZombie->mPosX += Rand(15);
  else { aZombie->mPosY += Rand(15); aZombie->mPosX += Rand(15); }
  ```
- `LawnApp.cpp:2390-2410`：`CanShowAlmanac = HasFinishedAdventure() || mLevel>=15`；`CanShowStore = HasFinishedAdventure() || mHasSeenUpsell || mLevel>=25`。5-1 的存档 Level=41，两个条件必为真，所以 5-1 的 **所有** row4 普通预览只能用 X 单抽分支。
- 屋顶坐标修正 `CutScene.cpp:153-157` 在该分支之前：`y -= row*2 - col*7 + 30; x -=5;`。本席按 5-1 street 参数（origin 830/70, step56/90, odd30）复算修正后基准：槽(2,4) `(937,406)`、槽(4,4) `(1049,420)`。

### 2.2 项目现状 / 复现

- `src/Level/LevelRuntime.Advance.cs:369-370,401-403` 对非 Bungee 正常屋顶预览传入 `roofStage=true` → `LevelSceneMath.ApplyStreetZombieJitter`。
- `src/Data/LevelSceneMath.cs:293-299` 只做屋顶修正；`:308-309` **无条件**先 `rand.NextBelow(jitterY)`（Y），再 `NextBelow(jitterX)`（X）。没有读取 `CanShowAlmanac/CanShowStore`，也没有 row4 只 X 的分支。5-1 street `jitterX=15,jitterY=15`。
- 原始（主仓）R49 runner 的两窗日志都出现：`(2,4)@951,409`、`(4,4)@1057,422`（`runs\mech2-r141-800\run.log:105`、`runs\mech2-r141-1280\run.log:105`）。
- 外部副本加算基准后实测（`work\w5-review2-mech-r141\run\review2-800.log:105-106`）：
  ```text
  REVIEW2 PREVIEW_ROW4 col=2 row=4 observed=(951,409) source_noYJitter=(937,406) observedY-base=3 profileLevel=41
  REVIEW2 PREVIEW_ROW4 col=4 row=4 observed=(1057,422) source_noYJitter=(1049,420) observedY-base=2 profileLevel=41
  ```
  Y 在只允许 X 抖动的源分支中必须等于406/420；实际多出3/2，直接证明走了双抖动。
- 同处还先消耗了一次当前属于 Y 的 Rand(15)（本 seed 此抽为3），源应把**第一次**该抽用于 X（即首槽源期望 (940,406) 而不是当前 (951,409)）；同时多耗一次，导致后续 row4 槽、Bungee preview 初始化及其后同流 RNG 消费者错位。
- 为什么作者 59/0 没抓到：`src/Dev/R49W5M1Probe.cs:234-239` 对普通槽只检查 `pslot.Y >= by && pslot.Y <= by+14`，把非法 Y 抖动当绿；它也未计算 row4 专用基准。

### 2.3 打回要求

在 rooftop `ApplyStreetZombieJitter` 中按存档/通用状态（`CanShowAlmanac/Store` 的等价量，不要写 `"5-1"`）走 `row==4` 只 X 分支；row4 不抽/不加 Y，X 必须使用原第一抽。回归断言：5-1 seed20261213 两 row4 槽 `Y==406/420`、第一槽 X 对应该第一抽，且 800/1280 均成立。

## 3. 新 FAIL #2 — W5R2-MECH-02：Bungee 合成体的源绝对层序仍未实现（ARMS 仅修了内部相对序）

### 3.1 原版证据

- `Zombie.cpp:336-337`：Bungee 初始化 `aRenderLayer=RENDER_LAYER_GRAVE_STONE; aRenderOffset=7`；`:898` 把它写成 `mRenderOrder=MakeRenderOrder(aRenderLayer,mRow,aRenderOffset)`。
- `Board.cpp:477-479` `row*10000+layer+offset`；`ConstEnums.h:978-988`：`GRAVE_STONE=301000`、`PLANT=302000`、`ZOMBIE=303000`、`PROJECTILE=305000`。故 Bungee 初始 `row*10000+301007` **低于同排植物/普通僵尸**。
- `Zombie.cpp:1247`：`BungeeStealTarget()` 一开始即把 carrier `mRenderOrder=MakeRenderOrder(RENDER_LAYER_PROJECTILE,mRow,0)`；即 Grabbing 起整个 Bungee 合成体在抛射物层（仍低于 mower），不是普通僵尸层。
- `Zombie.cpp:5543-5585`：`DrawBungeeReanim` 是**一个 render item** 内的 `cord → carrier normal → cargo/plant → DrawRenderGroup(ARMS)`；head/躯干/正常臂不属于 cargo 上方覆盖组。
- 纸靶是独立 render item：`Board.cpp:6210-6215` 给 `RENDER_ITEM_ZOMBIE_BUNGEE_TARGET` 设 `MakeRenderOrder(RENDER_LAYER_PROJECTILE,mRow,1)`，所以纸靶高于 carrier（抢植物后也在其层+1）。

### 3.2 项目实测 / 缺口

- `src/Presentation/Actors/Actor.cs:264` 每帧先 `ZIndex=ActorRenderOrderRules.BattleZIndex(State)`；规则 `ActorRenderOrderRules.cs:70-75` 对 Bungee（非 Squash/非 Dancer 的 zombie）只给 `RowBandZ.ZombieBodySlot(row)=row*100+10`，没有 Bungee 源层，也没有 StealTarget 后切 PROJECTILE。实测 R49 双窗日志 `run.log:349`：`carrierZ=310 cargoZ=311`（row3；同排植物=300）。因此 carrier 从“源低于植物”变成“高于植物”。
- R52 新增 `PlantZombieActors.cs:1925-1926` cargo=`carrier+1`、`:594` held plant=`carrier+1`、`:2698` arms 相对 Sprite `+2`；这使合成体内部 `body<cargo<ARMS` 相对顺序正确，但整体落错了层，不能算源等价。
- `PlantZombieActors.cs:2678-2686` 把 `BungeeTarget` 设 `ZIndex=-2`（carrier 之下）；代码 `:2680-2688` 也未像源一样切到 projectile band。源纸靶在 carrier 之上；在 AtBottom/Grabbing 目标与载体同格重叠时遮挡会反过来，并不只关乎独立目标。
- 第一轮 VIS-05 的显性症状“ARMS 被隐藏/货物盖住手臂”确实由新 overlay 做了相对修复；但源层序是全局的，**绝对层仍未修**。建议视觉席用 AB 消融确认，并在修 ARMS 时把整组 Bungee 子层放进源等价的低层/相位切换，而不是 carrier 仍用普通僵尸层。

## 4. 首轮 15 项复核明细

| 首轮编号 | 二轮判定 | 独立证据 / 说明 |
| --- | --- | --- |
| MECH-R141-01 NotOnGround / 抓盆种植 | **PASS** | `PlantStackRules.cs:212-214` 纳入 `OnBungeeState==RisingWithBungee`；`ActorSceneBridge.HasFlowerPotAt` 与 `LevelRuntime.Battle.FindPlantsAtCell` 用真实状态；`LevelRuntime.Battle.cs:470-476,555-558` 的 grabbed 字段不再写死 false。运行日志：Grabbing state1 P33/P34 均拒；Rising state2 P34 可、P33 不可（`mech2-r141-800/run.log:221-222`）。 |
| MECH-R141-02 冰冻 Bungee | **PASS（5-1 可及路径）** | `BungeeComponent.cs:200-204` 冰前 return，不递减 StateTimer/不推 BungeeAnimElapsed；实窗 21 tick 不变、解冻续走并进 Rising（日志222）。**残余**：源 `IsImmobilizied` 还含 `mButteredCounter>0`（`Zombie.cpp:6591-6594`），当前项目连 butter 状态尚未实现；M3 加黄油时必须一并补，不能把 5-1 的 ice 绿当成所有 immobilize 已完整。 |
| MECH-R141-03 Z_21 rect/zTop | **PASS** | `actors.json Z_21.melee` bodyLeft -20/Width110/BodyTop22/AttackWidth0；`ActorInstance.cs:678` 初始化 BodyTopOffset；`ShooterComponent.cs:431-448`、`BattleProjectiles.cs:709-722`、`LevelRuntime.Update.cs:482-484` 全传 BodyTopOffset。外置 harness 实测 alt0：矩形 `[380,490]×[322,437]`；x340..380,y330..370 命中 True、y281..321 False。 |
| MECH-R141-04 Bungee 火烧/清理 | **PASS（烧路径实跑）** | `ActorSimulation.cs:820-880` 在 threshold 后、immediate 前调 `DropPlantOnBurn`，Bungee 走 burned-300 不 charred；真实探针 Burning Grabbing：立刻 potState=1→0、counter300、AshDeath=false、300t 移除；Rising：300t 中仍 state2，DieWithLoot→BungeeDie 清 carrier/杀植物（日志226,234,228,236）。普通致死不再命中 tick 直接清，改由 `ActorSceneBridge.cs:563-577` 实际移除时幂等 Cleanup；本席按源码链确认，未另造自然子弹普通致死时序探针。 |
| MECH-R141-05 Cabbage THROW/rotation RNG | **PASS** | `ActorSimulation.cs:1492-1503` 先 PlayCue 再 ReleaseLobbedShot，`LevelRuntime.Host.cs:34-45` 后抽 rotation。外置 harness 调用序原文：`cue:throw:preHash=...F3F4 > cue_drawn > spawn_lobbed:preHash=...F75A > rotation_drawn`（2次cue抽先、1次rotation抽后），与 `Plant.cpp:4543→4679`/`Projectile.cpp:104-107` 一致。 |
| MECH-R141-06 整数中心 | **PASS** | `ShooterComponent.cs:431-450` 已用 int X + int BodyLeft + int Width/2 与 int(Y-alt)+BodyTop。外置 harness target X=419.6/speed0.31761104，实测 velocityX=3.2093287，等于源 int center476 复算 3.2093287；旧 float 中心会 3.21766。 |
| MECH-R141-07 sky-drop cargo 初始 Y | **PASS（静态逐句）** | `BungeeComponent.cs:360-374` 先按 carrier.X 写 carrier.Y，再 `dropped.Y=carrier.Y`；正是源 `Zombie.cpp:1157-1164` 的 carrier 成员调用（源使用 carrier.X 采样坡面），不再用 dropped.X 造成的3.75px偏差。作者 sky-drop 实窗仍 2 carrier/2 drop 正常。 |
| VIS-01 Cabbage 飞行贴图 | **PASS** | `LevelAssets.cs:93-97` `reanim/` 走 ActorShadow.LoadTexture；R49 双窗均 `UsesFallbackTexture=false`、纹理30×27、飞行帧实拍通过（`mech2-r141-800/run.log:207`），且无 fallback warning。 |
| VIS-02 绳 / 纸靶 | **存在性 PASS；层 FAIL 见 W5R2-MECH-02** | 绳 `BungeeCordNode` 有真实 8×64 纹理、以 body track 为锚向上平铺；纸靶有71×76纹理，相关条件/位置式按源。R49两窗节点/纹理可见；但纸靶绝对层错误（carrier-2 而非 projectile row+1），不能全通过。 |
| VIS-03 Bungee 高度影 | **PASS** | `actors.json Z_21.shadow` + `ActorSceneBridge.BungeeShadowScale` 线性2000→100、0.1→1.5，输入净 altitude 钉地；实窗 ground item row3 X+11/Y+92 高 alt scale0.1（日志360/362）。公式逐项对 `Zombie.cpp:9537-9546`。 |
| VIS-04 被举植物影子随高度 | **PASS** | `ActorSprite.SetDynamicShadowOffset` 进入 UpdateShadowTransform；`PlantZombieActors.ApplyBungeePlantFollow` 同时设 body altitude 与 shadow；实窗 alt144 时 body delta=-144、Shadow world delta=-144（日志215）。 |
| VIS-05 ARMS / 层级 | **相对序 PASS；绝对层 FAIL 见 W5R2-MECH-02** | 4条 `*2` arm track 从 base HiddenTracks 移入 overlay，overlay Z+2、cargo/held plant Z+1；R49日志 `armsZ=2 parentTrue hidden=6 cargoZ=311 carrierZ=310`。但 carrier 用正常僵尸槽、纸靶负 Z，整体与源 GRAVE_STONE+7/PROJECTILE 层不等价（§3）。 |
| DATA-F1 屋顶 street preview | **核心修正 PASS；row4 分支 FAIL = W5R2-MECH-01** | (0,0) 禁用、x-5/y-(row*2-col*7+30)、Bungee固定(950,50)/row0/不抽格不占格、候选cap1/total19 均在两窗通过（日志105）。但 row4 的普通抖动分支漏了，见§2。 |
| DATA-F2 preview Bungee CUTSCENE | **PASS** | `BungeeComponent.CutsceneAltitudeFor/TickPreview`、`ActorSimulation.Step` preview路径、`PlantZombieActors` 把 Bungee 早于 preview idle。实窗676 samples，distinctAlts73、min0/max80、clip anim_drop/phase Cutscene；外置 harness 独立对源 `PvzpAnimateCurve(200,0,counter,40,0,SIN)` 的0..200全枚举 **0 mismatch**。 |
| DATA-F3 裸屋顶提示 | **PASS（5-1）** | `LevelRuntime.Battle.cs:453-488` 从 `FlowerPotRules.CanPlant` reason 映射 `ADVICE_PLANT_NEED_POT1/NEED_POT2/ADVICE_PLANTING_NEEDS_GROUND`，英文/中文默认补齐；800/1280实窗 `You can only plant in flower pots`、Spikeweed ground提示、重选Cabbage恢复均过（`mech2-r141-800/run.log:193-194`）。 |

## 5. 复核中排除的误报 / 尚未判 FAIL 的风险

- **释放后植物 Z 残留（已实跑排除）**：本席曾怀疑 R52 给 held plant 加 `ZIndex=carrier+1` 后没有恢复；外部副本日志 `REVIEW2 BURN_GRABBING_Z ... zBefore=400 zDuringGrab=411 zAfterBurnReset=400 expectedPlantZ=400 potStateNow=0 potAlive=True`。因 `Actor.SyncVisualFrame` 每帧先重写默认 `BattleZIndex`，复位后回到400，不是 FAIL（当前 GL 下）。这条只记录方法，不列缺陷。
- **黄油 immobilize**：见 MECH-02 行；当前5-1无KERNEL_PULT且全项目无 butter counters，属未来M3必须补，不把它列本轮当前 FAIL。
- **POT1 判定泛化**：新条件 `!_daveAdventureFinished && Definition.Type=="adventure"` 对将来首通5-2..5-9也会返回 POT1；源只有 `IsFirstTimeAdventureMode() && mLevel==41` 才用 POT1，其它首通屋顶关用 POT2（Board.cpp:3720-3729）。当前仅5-1可路由所以本轮5-1提示实跑正确；**开5-2前必须改成通用数据/首关区分**，否则立即错。列后续闸门风险。
- R49 作者探针没有直接断言 THROW/rotation RNG 顺序、整数中心或 cargo 初始Y；本席的 harness/静态逐句补了证据，但建议把这三项加入仓库回归探针/Core，防再回退。
- 本席用 `--mute` 真窗，未做扬声器听感/波形验证；只验证 cue 调用顺序、素材解析/节点存在与源映射。全40旧关只跑 Core/两静态门禁，没有逐条重跑旧 R-probe，不宣称那些全部通过。

## 6. 复现命令 / 证据索引

- 主仓 HEAD/基线：`21515827d0f0ab86e4cb7e9ccc7e6f180a59ead4`；开工 clean。
- 作者探针双窗（本席 fresh tag）：`D:\all\项目\DSH工作区\runs\mech2-r141-800\run.log`、`...\mech2-r141-1280\run.log`（各59/0；同 hash）。
- 外部 scratch REVIEW2：`D:\all\项目\DSH工作区\work\w5-review2-mech-r141\run\review2-800.log`（105-106 row4；227 Z排除），副本在 `...\scratchproj`，未提交。
- 外置纯 harness：`D:\all\项目\DSH工作区\work\w5-review2-mech-harness\harness.out.txt`（输出见§1）。
- 源码位置均相对仓库根；原版路径均相对 `work/pvz_research/_src/PvZ-Portable/src`。

**退回结论**：修 W5R2-MECH-01（row4 只X RNG）与 W5R2-MECH-02（Bungee 绝对层/纸靶层），并补回归；修后按 FIDELITY_GATES §4 三席全部 fresh 重跑，不能只重跑作者探针。
