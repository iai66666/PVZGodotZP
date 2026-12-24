# W5-M1 第二十六轮独立验证 — 机制 / 音频（R141）

> Timeline：tree=`tree-e9fc03cd373e4dd5`；task=`w5-review26`（本席 w5-review26-mech）。项目 `D:\all\项目\PVZGodotZP`，HEAD=`9a20823afa1370aabd5e79ac7c20c0152c4197b4`（R88「SnowPea Puff/Trail」）。开工与落报告前 `git status --porcelain` 空；本席未改 production/test、未 commit；仓内只新增本文件。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。证据根 `D:\all\项目\DSH工作区\`（下称根）；本席独立日志在 `work\w5-review26-mech-r141\`、`work\runs\w5rev26mech_probe800b\`；官方 runner 日志在 `runs\w5rev26mech_r49_{800,1280}\`。
> 范围：官方 R49 双窗 fresh、仓内全量门禁 fresh、仓外独立 scratch 真窗探针（800×600）与源码/数据对照。未做听感/波形、未跑旧 probe 集、未跑 HD/中文/全屏；未做者不写成 PASS。

## 1. 结论

**FAIL（第二十六轮机制 / 音频席）— 1 个新 FAIL：`REVIEW26-MECH-01`（低–中；G3 粒子 / 机制）：R88 新接入的 SnowPea 拖尾 `snowpea_trail` 在 `TORCHWOOD` 把 `SNOW_PEA` 弹体原位转成 `PEA` 时，没有像原版 `Projectile::ConvertToPea` 的 `AttachmentDie(mAttachmentID)` 那样立即销毁；它继续跟随已变普通豌豆的同一弹体（同 numeric Id），中心偏移从 +8/+13 跳到 +13/+13，并继续发射雪晶，直到该豌豆命中才 FadeOut。**

- **R88 主修（REVIEW25 的 SnowPea Puff + Trail 两项）本轮 fresh 复验成立**：官方 R49 800×600 / 1280×720-Wide 各 **138 pass / 0 fail**，digest 均 `9C054AD5209480E2` len1068；Puff/Trail 的坐标、z、贴图解析、寿命、follow/crossfade 两窗逐值相同；`particles.json` 的 `snowpea_puff`/`snowpea_trail` 两个 system 的 emitters 与提取 JSON **逐字段深度相等（0 diff）**。
- Fresh 门禁全绿：build exit0（0 warnings / 0 errors）；Core **1948 passed / 0 failed / 0 skipped**；save golden **30 pass / 0 fail**；1-1 selftest **239 pass / 0 failures**；validate-data `levels=50 ... crossIssues=0`；CoordinateGate PASS **202**、LevelIdGate PASS **183**；capability current。
- 新 FAIL 是 **R88 引入**（R88 之前 SNOW_PEA 没有任何 trail，故不可能出现本项）。5-1 的 33 张 chooser 池同时含 `SNOW_PEA` 与 `TORCHWOOD`，两者可种在预置屋顶盆上；本轮独立真窗探针 step126 实际触发了同 Id 的 `SNOW_PEA`→`PEA` 转换并取得坏拖尾的逐值证据。官方 R49 的 138 项不含 Torchwood×SnowPea 转换覆盖，故 138/0 不反证本条。
- 未发现 R88 引入的其它机制/音频新 FAIL（R88 无音频改动；音频仅静态/单测，不做听感）。

## 2. 已读范围

- `docs/FIDELITY_GATES.md` 全文；`docs/USER_BUG_LEDGER_W1_W3.md` §1、§2 C、F-4、§6 V0–V9；`docs/WORLD5_SCOPE.md` §0–§3.3。
- `W5_M1_R49..R88.md` 全轮标题/主修；`W5_M1_R88.md` 全文；R88 commit `9a20823` 的完整 diff（ActorDefinitions / ActorSimulation / actors.json / R49W5M1Probe / Core tests）与 particles.json 新增段。
- 前 25 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..25}_{MECH,VISUAL,DATA}_R141.md` 的标题/结论/FAIL 段扫读；REVIEW25 三席全文；最近几轮 MECH 的残余口径。
- 源码：`Lawn/Plant.cpp:4465-4769`（Plant::Fire 全段，含 4658-4660 pot tail、4663-4677 muzzle、4679 AddProjectile）；`Lawn/Projectile.cpp:102-150, 942-975, 977-1072, 1154-1167, 1199-1231`；`PvzpLib/PvzpParticle.cpp:316-326, 797`；`PvzpLib/Attachment.cpp:105-240, 385-401, 592-650, 727-743, 859-870, 950-997`；`ConstEnums.h:976-995`；`Lawn/Board.cpp:477-480`。
- 项目：`src/Actors/ActorSimulation.cs:1500-1570`；`src/Presentation/Actors/Actor.cs:760-850`；`src/Presentation/Actors/ParticleEffectNode.cs`；`src/Actors/ParticleEffects.cs:278-973`；`src/Level/LevelRuntime.Particles.cs:44-203`；`src/Level/LevelRuntime.Update.cs:500-628`；`src/Level/LevelRuntime.World3R118.cs:38-141`；`src/Actors/BattleProjectiles.cs:130-267`；`src/Core/RowBandZ.cs`；`src/Actors/ActorDefinitions.cs:1560-1580, 2240-2260`。

## 3. Fresh 门禁（本席实跑）

| 项 | 本轮结果 | 日志（根下） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug` | exit0；0 warnings / 0 errors | `work\w5-review26-mech-r141\build.log` |
| Core tests | **1948 passed / 0 failed / 0 skipped**（15 s） | `work\w5-review26-mech-r141\core.log` |
| 官方 R49 800×600 | exit0；**138 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len1068 | `runs\w5rev26mech_r49_800\run.log:535,2240,2244` |
| 官方 R49 1280×720-Wide | exit0；**138 pass / 0 fail**；VALUES 91/0；同 digest | `runs\w5rev26mech_r49_1280\run.log:535,2240,2244` |
| save golden | **30 pass / 0 fail**；既有 KNOWN-REJECT `2-5-whack-loot-r55` 仍在（非新） | `work\w5-review26-mech-r141\save-golden.log` |
| 1-1 selftest | exit0；**239 pass / 0 failures** | `work\w5-review26-mech-r141\selftest-1-1.log` |
| validate-data | exit0；`levels=50 plants=49 zombies=33 waveTable=50 actors=82 ... projectiles=9 ... crossIssues=0` | `work\w5-review26-mech-r141\validate-data.log` |
| CoordinateGate / LevelIdGate | PASS **202** files / PASS **183** files | `work\w5-review26-mech-r141\{coordinate,levelid}-gate.log` |
| capability `--check` | current | `work\w5-review26-mech-r141\capability-check.log` |

共用 R49 VALUES：`potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`。

## 4. R88 主修复复验（PASS）

### 4.1 数据与源对照（静态）

- `src\Data\GameData\particles.json`：systems 41→**43**；新增 `snowpea_puff` / `snowpea_trail`；images 新增 `IMAGE_SNOWPEA_PUFF`（`particles/SnowPea_puff.png` 6×1）、`IMAGE_SNOWPEA_PARTICLES`（`particles/SnowPea_particles.png` 3×1），`IMAGE_SNOWFLAKES` 3×1 已存在。
- 用 Node 对 `work\pvz_research\asset-pipeline\out\particles\SnowPeaPuff.json`、`SnowPeaTrail.json` 的 `emitters` 与项目两 system 的 `emitters` 做递归全字段 diff（含 imageFile / tracks / fields / flags）→ **0 diff**；sourceEntryShas 分别为 `0d463864...df17` / `56fdeef6...a9f1`；Puff 2 emitters 均 dur20；Trail 主 emitter IMAGE_SNOWFLAKES flags41、dur20、spawnRate20，第二 emitter `FadeOut` crossFadeDuration50；两 system sourceName 正确。
- 新字段：`actors.json:49-51` SNOW_PEA `trailParticle: snowpea_trail` + offsets 8/13；`:767,770` P_06 shoot `fireParticle: snowpea_puff`、offset 8/13、`fireParticleRowZSlot: 61`。
- z 源语义：源 `Board.cpp:477-480` `MakeRenderOrder(layer,row,off)=row*10000+layer+off`，`ConstEnums.h:987-988` LAWN_MOWER=306000、PARTICLE=307000 ⇒ SNOWPEA 枪口 `row*10000+306001`，位于 mower 与 particle 之间；项目 `RowBandZ.At(row, MowerSlot(60)+1)=row*100+61`（row1=161）是同一行带相对序。`ActorSimulation.cs:1560-1565` 仅 `FireParticleRowZSlot>=0` 时用该行带，否则保持旧 `FireParticleZIndex`，Puff/Scaredy 旧数据不被本次改动。
- 坐标源语义：`Plant.cpp:4658-4660` pot −5 后 `:4663-4667` pill `aOrigin+(8,13)`；R87 的 `ReleaseShot` 粒子 Y 已用 post-pot `(OriginY ?? muzzleY)+PlantFirePotOffsetY`（`ActorSimulation.cs:1558-1566`）；`Actor.cs:760-763` 按 event.A→ZIndex 生成 `ParticleEffectNode`，`ParticleCanvasZ(161)` 通过 clamp 且行带 z 为 relative。
- Trail 附：源 `Projectile.cpp:118-123` `AddPvzpParticle(mPosX+8,mPosY+13,400000,TRAIL)` + `AttachParticle(...,8,13)`；源 `Projectile::Update:974` `AttachmentUpdateAndMove(...,mPosX,mPosY+mPosZ)` 与 `Attachment::SetPosition`（Attachment.cpp:182-237）把 offset(8,13) 加到父位置；项目 `LevelRuntime.Particles.cs:54-69` 在 `SpawnProjectile` 后立刻 `SpawnProjectileTrail`，`AdvanceProjectileTrails` 185-188 用 owner pos+definition off，两边同构。源 `Projectile::Die:1154-1167` 对 PUFF/SNOWPEA 先 `AttachmentCrossFade(...,"FadeOut")` 再 `AttachmentDetach`，项目 `DetachProjectileTrail`→`TriggerCrossFade("FadeOut")` 同向。

### 4.2 官方 R49 双窗（同一新鲜构建；两窗逐值相同）

`R49 R88 SNOWPEA tag=… wide=0/1 captured=True step=121 actor=(40,255) muzzleLocal=(61.6,15.700001) projShot=(104.93,265.7) spawn=(101.6,265.7) puffNode=True puffCenter=(109.6,278.7) puffZ=161 puffEmitters=2 puffDurs=20/20 puffDrawn=11 puffMissing=0 snowNames=[ParticleEffect_snowpea_puff_0] puffGoneTick=20 puffMaxSpawned=23 puffFreed=True trailSpawned=1 trailCenterShot=(112.93,278.7) trailDur=20 trailDefEmitters=2 trailFollowCount=135 trailMaxUpdates=186 trailAgeAt20=0 trailGoneTick=186 trailUpdatesGone=187 trailFinished=True trailCrossFades=1`

即：真实 5-1 选卡 SNOW_PEA 种在预置盆 (0,1) 的首发（step121）：spawn=(101.6,265.7)（=actorY255+muzzleY15.7−5），puff Center=(109.6,278.7)=spawn+(8,13)，z161，2 emitter，dur20/20，实画 11 项、缺贴图 0，step+20 Finished 并释放；trail 在 shot 时已 spawn1，Center=(112.93,278.7)（=已前进1tick的 projectile 104.93+8/+13），dur20/def2，20 tick 时 EmitterAge0（flags41 循环），followCount135，step186 gone、updates187、crossFade1、Finished；两窗同值。

### 4.3 本席独立 scratch 探针的附加复验（PASS，仅 800×600）

`work\w5-review26-mech-r141\scratchproj\src\Dev\W5Review26MechProbe.cs`（SHA256 `65EE57977CAD1D2EDD04F33EAA81F8055B7837CD1782F04EFE582C4E9F3EEB2C`，仓外）走真实 `LevelScene`：5-1、seed=20261226、Intro→真实 Chooser（`SNOW_PEA,TORCHWOOD,PEASHOOTER,CABBAGE_PULT,SUNFLOWER,WALL_NUT`）→Battle（25 盆）、真实 `TryPlant`：SNOW_PEA(0,1) at x40、TORCHWOOD(2,1) at x200、真实 Z_01@560 row1。log `:170-175`：step90 首发 SNOW_PEA id1=(104.93,265.70)，trail center=(112.93,278.70) updates1 dur20（A1 PASS）；至转换前 36 个 tick trail 每 tick = projectile+(8,13)（A2 PASS）。即 R88 的 Puff/Trail 初始接入与源式跟随成立。

## 5. 新 FAIL：`REVIEW26-MECH-01` — SnowPea→Pea 由 TORCHWOOD 转换时未按源立即杀 trail

### 5.1 原版证据（不是近似理解）

- PvZ `Lawn/Projectile.cpp:1223-1231`：
  ```cpp
  void Projectile::ConvertToPea(int theGridX)
  {
      if (mHitTorchwoodGridX == theGridX) return;
      AttachmentDie(mAttachmentID);
      mProjectileType = ProjectileType::PROJECTILE_PEA;
      mHitTorchwoodGridX = theGridX;
      mApp->PlayFoley(FoleyType::FOLEY_THROW);
  }
  ```
  第一句 **`AttachmentDie(mAttachmentID)`** 在改 type 前执行。
- `PvzpLib/Attachment.cpp:592-650`：`Attachment::AttachmentDie` 对 `EFFECT_PARTICLE` 调 `aParticleSystem->ParticleSystemDie()`（621-627）；`PvzpLib/PvzpParticle.cpp:316-326` 的 `ParticleSystemDie` 逐 emitter `DeleteAll()`、`DataArrayFree` 并 `mDead=true`。**不是 `AttachmentCrossFade`**——对比 `Projectile::Die`（`Projectile.cpp:1154-1167`）对 PUFF/SNOWPEA 才用 `AttachmentCrossFade(...,"FadeOut")` + `AttachmentDetach`。故源在 SNOW_PEA→PEA 转换当刻，SnowPeaTrail 的发射器与现有雪晶全部立即消失，不能跟到后面的普通豌豆身上，也没有 50tick FadeOut。
- 源 `Plant.cpp:1378-1403`（Torchwood Update）对 SNOW_PEA 走 ConvertToPea；`Plant.cpp:4663-4667` 的 Puff 是每次 Fire 独立加的（不在 mAttachmentID 上），不受本转换影响；本条只针对 SNOWPEA_TRAIL。

### 5.2 项目代码（file:line）

- `src\Level\LevelRuntime.World3R118.cs:89-96`：isSnow 分支只做 `_projectiles[i] = projectile.ConvertTo(peaDefinition, column); Audio.PlayCue(snowCue);` —— **没有杀死或 detach trail**；`ApplyTorchwoodConversion` 全文（50-108）无 `DetachProjectileTrail`/清理。
- `src\Actors\BattleProjectiles.cs:205-222` `ConvertTo`：`Create(Id, definition, ...)` 使用**同一个 numeric Id**（215），只把 Definition 换为 PEA（注释 204 还写着 trail/chill fields follow the new definition）。
- `src\Level\LevelRuntime.Particles.cs:158-203` `AdvanceProjectileTrails`：按 numeric Id 在 `_projectiles` 找 owner（169-183），找到就 `owner.X + owner.Definition.TrailOffsetX` / `...TrailOffsetY`（185-188）并继续 `Step()`；`DetachProjectileTrail` 仅由命中/过期/火球路径调用（`LevelRuntime.Update.cs:533,587,619`），转换路径从不调用。
- `src\Actors\ActorDefinitions.cs:2257-2258`：`TrailOffsetX/TrailOffsetY` 的默认值是 **13f/13f**（非 0）。所以 ConvertTo 换成 PEA definition（无 trailOffset 数据）后，`AdvanceProjectileTrails` 用 PEA 的默认 13/13；trail 中心从 +8/+13 **跳**到 +13/+13。这正是探针实测 offset=(13,13) 的来源（不是相对坐标误差）。
- `src\Data\GameData\actors.json:41-56` SNOW_PEA 的 `trailParticle` 现在有值；`PEA` 无 trailParticle（`ConvertTo` 后新 projectile 的 ProjectileId=PEA，但 trail 是对旧 numeric Id 挂着的 state，不在新 projectile 定义上）。

### 5.3 本轮独立真窗实测（800×600，仓外 scratch；log `work\runs\w5rev26mech_probe800b\run.log`）

| log 行 | 事件/字段 | 实测 |
| --- | --- | --- |
| :160,167 | S1/S2 | 真实 5-1 Chooser 含 SNOW_PEA 与 TORCHWOOD；25 预置盆；`TryPlant(SNOW_PEA,0,1)=True`（x40）、`TryPlant(TORCHWOOD,2,1)=True`（x200,P_23 handle36） |
| :170 | step90 首发 | SNOW_PEA id1 at (104.93,265.70)，trail center=(112.93,278.70)（=+8/+13），updates=1、dur=20 |
| :174,175 | step90→126 | 36 个 tick trail 每 tick = projectile+(8,13)（A2）；step126 同一 numeric id1 变 `PEA`（sameId=True），x=224.81，原 SNOW_PEA→PEA 转换真实发生（`ApplyTorchwoodConversion`） |
| **:171,176** | **转换当刻** | **trailAlive=True，trailOffsetAfter=(13,13)，updates=37，TotalSpawned=7，Live=1，Finished=False** —— 源 `AttachmentDie` 应此处 trail 不存在 |
| :173,177 | 转换后 | trail 继续活 **149 tick**（到 step276），`TotalSpawned` 再 +20，到命中后才 `ProjectileTrailCrossFades=1`、`trailUpdates=187`（=20 循环 + FadeOut50 + 末步）；`ticksAfterConversion=150` 才从列表消失 |
| :179 | SUMMARY | `pass=6 fail=1`；唯一 FAIL=B1（即本条） |

- 复现（仓外 scratch；不触碰主仓）：`pwsh -NoProfile -File work\w5-review26-mech-r141\run-scratch.ps1 -Tag w5rev26mech_probe800b -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review26MechProbe.tscn -TimeoutSec 600 -NoBuild`（scratch 由 review25 visual scratch 复制后同步 R88 的 4 个 src 文件 + R49 probe + 两张新 PNG；scratch build exit0）。`R26M FAIL B1 … trailAliveImmediately=True offset=(13,13) updates=37 totalSpawned=7 live=1 finished=False`。
- 探针自纠（非产品）：首跑 `w5rev26mech_probe800` 用“首个名为 snowpea_trail 的 state”会在后续连发时看到新 shot 的 trail，误计 alive 673 tick；已改为 `ReferenceEquals` 固定跟踪首发那一个 trail 后重跑 `probe800b`，仅采信最终值（转换为 149 tick / 到 step276；fadefrom命中）。
- 严重度：**低–中**。只影响粒子（不改命中、伤害、RNG、通关）；但雪豆经火炬树后变成普通豌豆却继续挂着雪晶拖尾，且中心偏移错 5px，是玩家在 5-1 可达的可见 G3/机制差异。按 FIDELITY_GATES §4「发现任何一处 → 打回修复」，立 FAIL。

### 5.4 修法方向（只读建议）

- 在 `LevelRuntime.World3R118.cs` 的 isSnow 分支、`ConvertTo(peaDefinition,...)` 当点，对齐源 `AttachmentDie`：**立即销毁**（无 FadeOut）该 `projectile.Id` 的 trail（`Finished=true` 并从 `_projectileTrails` 移除；不能用会 `TriggerCrossFade` 的 `DetachProjectileTrail`）。若当前 trail 还有别的 SnowPea 弹体共享 numeric Id 不可能（Id 唯一）；但注意当前 `_projectileTrails` 是 List，需按 ProjectileId 找。
- 补回归：2窗真窗 Torchwood 同行+SNOW_PEA 盆→首弹转换后即 `ProjectileTrails.Count==0`、之后不再 `TotalSpawned`，与源 `ConvertToPea` 的立即 kill 一致；同时保留现有 138 项与 Puff/Trail 生命周期断言。
- 也顺带核对 `ConvertTo` 的注释（`BattleProjectiles.cs:204` 的 trail/chill fields follow the new definition 与源 `AttachmentDie` 语义冲突）。

## 6. 其他观察 / 边界（不计本轮 FAIL）

- **Puff/Scaredy 旧 `fireParticleZIndex=400000`（既有，不属 R88）**：源 `Plant.cpp:4670,4675` 对 P_09/P_14 同样用 `MakeRenderOrder(RENDER_LAYER_LAWN_MOWER,mRow,1)`（row 带内 306001+row*10000），而项目 `actors.json:1120,1726` 仍是 legacy 400000→TopParticle。它在本轮之前就存在，且 5-1 是白昼（蘑菇睡着，无 COFFEE_BEAN），本轮不能动态到达；故只记静态观察，**不作为轮 26 的 W5-M1 FAIL**，建议另开跟进（不要拿 R88 的 rowZSlot 只修 SNOW_PEA 而长期留 Puff/Scaredy 的旧 z）。
- 本轮未重跑 R74/R80/R105/R139/R60/R134 等旧 probe、未做可听音频/波形/HD/中文/全屏/1920；这些不是 PASS。R88 只改粒子、未改音频；静态未见 R88 新增音频调用，Core 的 R88 用例仍断言 `shoot`/`snow_pea_sparkles` 各 1 次（无重复 cue）。
- 首次 scratch 跑的 673 tick alive 是探针按名取 trail 的仪器错误，已修正，不作为产品证据（见 §5.3 自纠）。官方 R49 138/0 不覆盖 Torchwood×SnowPea。

## 7. 证据索引（均相对 `D:\all\项目\DSH工作区\`，另注明者除外）

| 证据 | 位置/结果 |
| --- | --- |
| 官方 R49 800/1280 | `runs\w5rev26mech_r49_800\run.log`（:535,:2240,:2244）、`runs\w5rev26mech_r49_1280\run.log` 同号；各 138/0，VALUES91/0，digest `9C054AD5209480E2` |
| 本轮 fresh 基线 | `work\w5-review26-mech-r141\{build,core,coordinate-gate,levelid-gate,capability-check,validate-data,selftest-1-1,save-golden}.log`、`run-baseline.ps1` |
| 独立探针源码/runner | `work\w5-review26-mech-r141\scratchproj\src\Dev\W5Review26MechProbe.cs`（SHA256 `65EE5797…EEB2C`）+ `.tscn`；`work\w5-review26-mech-r141\run-scratch.ps1`；scratch build `scratch-build2.log` exit0 |
| 独立探针日志 | `work\runs\w5rev26mech_probe800b\run.log:160-179`（:171,:176,:177 是 FAIL 核心）；首跑（已弃用证据）`work\runs\w5rev26mech_probe800\run.log` |
| 源 ConvertToPea | PvZ `Lawn\Projectile.cpp:1223-1231`；`PvzpLib\Attachment.cpp:592-650`；`PvzpLib\PvzpParticle.cpp:316-326`；对照 `Projectile.cpp:1154-1167`（Die 的 FadeOut 路） |
| 源 SnowPea muzzle/trail | PvZ `Lawn\Plant.cpp:4658-4660,4663-4677`；`Lawn\Projectile.cpp:118-123,942-975`；`ConstEnums.h:976-995`；`Lawn\Board.cpp:477-480` |
| 项目断点 | `src\Level\LevelRuntime.World3R118.cs:89-96`；`src\Actors\BattleProjectiles.cs:205-222`（:215 同 Id）；`src\Level\LevelRuntime.Particles.cs:54-85,158-203`（:185-188 用 owner.Definition offset）；`src\Actors\ActorDefinitions.cs:2257-2258`（默认 13/13）；`src\Level\LevelRuntime.Update.cs:533,587,619`（仅这些路径 detach） |
| R88 数据 | `src\Data\GameData\particles.json` systems=43、`snowpea_puff`/`snowpea_trail`（与 out JSON 0 diff）；`src\Data\GameData\actors.json:49-51,767,770`；`src\Core\RowBandZ.cs:54-66` |
| 其它既有观察 | `src\Data\GameData\actors.json:1120,1726` vs PvZ `Plant.cpp:4670,4675`（Puff/Scaredy legacy 400000，未计本轮 FAIL） |

**最终判定（第二十六轮机制 / 音频席）：FAIL — R88 的 SnowPea Puff + Trail 主修经官方 R49 双窗 138/0、数据 0 diff、独立探针逐值复验成立（Core 1948/0、golden 30/0、selftest 239/0、validate/CoordinateGate/LevelIdGate/capability 全绿）；但新增 1 个由 R88 引入、5-1 可复现的 `REVIEW26-MECH-01`：TORCHWOOD 将 SNOW_PEA 转成 PEA 时没有按源 `ConvertToPea` 的 `AttachmentDie` 立即销毁 `snowpea_trail`，坏拖尾以错偏移 (+13/+13) 继续跟随并再发射，至命中才 FadeOut（独立 800×600 真窗探针实测转换后仍存活 149 tick）。**
