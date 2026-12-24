# W5-M1 第四轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：fresh `w5-review4-data`（仅只读验证；未参与 R49–R56 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review4`。
> 项目：`D:\all\项目\PVZGodotZP`；`HEAD=c50f8ec45bf92951df8ae38f860ed57646adb6a1`（c50f8ec，R56 三项修复）。开工 `git status --short` 为空；收尾仓库内唯一新增为本报告。未改 production/test、未 commit。
> 原版证据：`work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。独立 scratch、探针、日志、截图全部在仓库外 `D:\all\项目\DSH工作区\work\w5-review4-data` 与 `runs\w5rev4data_*`，不进入被审仓库。

## 0. 结论（给 lead）

**PASS（数据 / 交互 / 预览席位；本轮没有发现应阻断的新 FAIL）。** 本轮无需制作返修即可关闭本席的第四轮：
- R56 三项主修复在 fresh 双窗实跑与仓库外独立探针上都成立：①Bungee 初始体 197 > 专属影子行层 196（普通行影层仍 200）；②空目标/被排除路径不再切 PROJECTILE（flag=false，root 197），有效植物仍切 250；③Grabbing 的命中 splat 与解冻 ICE_TRAP_RELEASE 都在 253 > root 250，且不被普通 245 层重复绘制。
- 额外补上了 R56 报告自己标注“只做代码路径”的 **initial-layer（flag=false）命中/解冻** 真窗：AtBottom→空目标 Grabbing 的 Bungee 被真实 Cabbage 命中后 `hp=410`，7 个 anchored sprites 只被 `BungeeInitialHitParticlesRow_2`(z=200) 接受，root=197；解冻 event z=199 = ARMS199，晚于 actor 树序。全部 PASS。
- 5-1 cap / 数据 / 池 33 / required6 / 25 预置盆 / 奖励 FLOWER_POT / savedLevel42 / hasFlowerPot 与旧回归全部 fresh 通过（见 §1、§3）。
- 现有一条**低危同层树序观察 O1**（仅影响 initial-layer 命中粒子与“其它影子重叠”时的同 z 顺序），已在 §4 给出证据与一行修法；本席未把它计为阻断 FAIL，若 lead 按 G6 最严口径要求零观察，可按低危项顺手返修。它不影响 R56 三修复成立，也不影响 5-1 数据/行为/奖励。

## 1. 本轮 fresh 基线（全部本会话自己跑，不是转述 R56）

| 检查 | 本轮实测 | 证据（`D:\all\项目\DSH工作区\`） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln --nologo` | exit 0，0 errors | `work\w5-review4-data\build.log` |
| Core 全量 `--no-build` | **1926 passed / 0 failed** | `work\w5-review4-data\core.log:4` |
| Godot headless `--validate-data`（隔离 APPDATA） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=9 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `work\w5-review4-data\validate-data.log:11` |
| CoordinateGate / LevelIdGate | PASS 202 files / PASS 183 files | `work\w5-review4-data\coordinate-gate.log`、`levelid-gate.log` |
| CapabilityReport `--check`（dotnet run） | exit0，capability report is current | `work\w5-review4-data\capability-check.log` |
| 1-1 LevelScene `--selftest --mute`（headless 隔离） | **239 pass / 0 fail** | `work\w5-review4-data\selftest-1-1.log:1378` |
| `tools\save_golden\run-save-golden.ps1`（设 GODOT_BIN） | **pass=30 fail=0** | `work\w5-review4-data\save-golden.log:32` |
| 作者 R49W5M1Probe，800×600，fresh tag `w5rev4data_r49_800` | exit0，**69/0**，VALUES pass64/fail0，digest `9C054AD5209480E2 len=1068` | `runs\w5rev4data_r49_800\run.log:180,422,598` |
| 作者 R49W5M1Probe，1280×720 `-Wide`，fresh tag `w5rev4data_r49_1280` | exit0，**69/0**，同 digest/同 VALUES 字段 | `runs\w5rev4data_r49_1280\run.log:180,422,598` |
| R175EndToEndProbe 800×600 fresh | **37/0**（4-10 真实 NEXT LEVEL→5-1） | `runs\w5rev4data_r175_800\run.log:2287` |
| 旧预览/RNG 回归 fresh | `PreviewRngR45` **80/0**；`R129PoolPreview` **405/0**；`R119PreviewHint`（zh-CN）**61/0**；`R159World4Level410` **61/0** | `runs\w5rev4data_previewrng45\run.log:1403`、`...r129pool\run.log:3258`、`...r119hint\run.log:885`、`...r159_410\run.log:412` |
| 本席仓库外独立探针 `W5Review4DataProbe`，800×600 (`r4data_800b`) | exit0，**17 pass / 0 fail**，50 关路由/5-1 数据+3 项修复+initial 层命中/解冻 | `work\w5-review4-data\runs\r4data_800b\run.log:262` |
| 同探针 1280×720 `-Wide` (`r4data_1280`) | exit0，**17 pass / 0 fail**，所有 z/flag/HP/anchored 值与 800 相同 | `work\w5-review4-data\runs\r4data_1280\run.log:262` |

直接解析 50 个 `src/Data/Levels/*.json`（本席 PowerShell fresh parse）：schema **v2×8 / v3×42**；`capabilities.levelScene` **true×41 / false×1 / 缺省×8**；`5-1`: schema3, cap=true, terrain=roof/rows5/playable0..4, next=5-2, reward=[FLOWER_POT], seedBank chooser capacity10 required6 pool33（含 CABBAGE_PULT、不含 FLOWER_POT）, waves10 flags[9], firstCountdown1800, replay1800, allowed=`ZOMBIE,CONEHEAD_ZOMBIE,BUNGEE_ZOMBIE`, intro 8380/PLAYERS_ROOF/types `Z_01,Z_02,Z_21`, music `grazetheroof`, loop 3.99963718820862。`git diff --name-only 4bab99a..HEAD -- src/Data/Levels` 只有 `src/Data/Levels/5-1.json`；`src/Data/GameData/actors.json` SHA256=`1827533A1A4243AB104DFA307866E60945953A2D3EAF0AA2ACFFD6FA528E87DC`。

作者探针 fresh VALUES（800/1280 逐字段相同，只是 tag/wide 不同）：`potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`。`releasedDrops` 只是取样瞬间值（断言是 `>=1 && carrierRising`）；R56 探针加了步骤后作者 R56 日志同为 `releasedDrops=1`，不是替换失败；`sky=2` 保持。

## 2. R56 三项复验（fresh 证据 + 独立反例）

### 2.1 Bungee 初始 Root 之下的专属影子行层：PASS
- 源 `Board.cpp:6200-6205,6412-6431`：僵尸影是独立 `RENDER_ITEM_ZOMBIE_SHADOW`（GROUND+3），先于 body；本项目按用户要求把普通僵尸影行层放在 plant 槽（`GroundShadowLayer.cs:108-147`）。R56 新 `RowBandZ.BungeeShadow(row)=row*100−4`（`RowBandZ.cs:40-42`），`GroundShadowLayer.cs:134-147,224-233` 把 BungeeShadow 物件从普通行层/PreviewLayer 排除，只由 `BungeeShadowRow_*` 画；`ActorSceneBridge.cs:293-306` 给每个 Bungee item 置 flag。
- fresh R49 800/1280：`initZ=197 bungeeShadowLayerZ=196 normalRowLayerZ=200 plantZ=200 itemScale=1.5`（`runs\w5rev4data_r49_800\run.log:218`，1280 同）。独立探针双窗实测 layer constants `normal245/bungeeHit253/initial200/bshadow196/rowShadow200`（`r4data_800b\run.log:246`）。
- **新角度：预览 Bungee 是否因新过滤丢影**。预览状态 `pb.Row=0`（不是普通预览僵尸的 −2）、`BungeePhase=10`；`BungeeShadow=true` item 恰 1 个、`itemX=943=950−7`、`itemY=142`，被分到 `BungeeShadowRow_0`(z=−4)，低于预览 actor `Z=7`（`r4data_800b\run.log:86-87`）。普通 `GroundShadowPreviewLayer`(Row=−2,z=4) 会跳过 BungeeShadow，但 row0 专属层接住了它——**没有丢影**；第 6500 tick 的真实 intro 街景截图 `work\w5-review4-data\runs\r4data_800b\r4data_800b_preview_street_t3000.png`（文件名沿用旧标签，实际 tick=6500）也已落盘。

### 2.2 只有有效植物才切 PROJECTILE 层：PASS
- 代码 `BungeeComponent.cs:291-306`：`top is null || IsNotOnGround(top)` 直接 return；`BungeeTargetExcluded(top)` 直接 return；只有通过之后才 `actor.BungeeProjectileLayer = true` 并设置 target。对应源 `Zombie.cpp:1234-1250` 的内层花括号。
- fresh R49 双窗：空 col5,row2 `phase=7 top=0 flag=False z=197 grave=197 plant=200 shadowZ=196 targetVis=True targetAbs=253`（`runs\w5rev4data_r49_800\run.log:225`）。独立探针：空目标 `Grabbing, flag=False, target=0, z=197, plantsAtTarget=0, bshadow=196`；有效抓取 `zInit=197 → zGrab=250, flag=True, target=36, targetAbs=253, targetVis=true`（`r4data_800b\run.log:248,255`）。
- 反例边界：`NotOnGround`/排除类型同样在 flag 写入之前 return，保持 Grave；fresh 探针只对“空目标”做了真窗反例，另两条是逐行源/代码对照（不冒充实窗）。

### 2.3 Grabbing Bungee 的附着命中 / 解冻粒子在 body 之后：PASS
- 源：`Projectile.cpp:911-931` `AddAttachedParticle`；`Zombie.cpp:8349-8363,6332-6345` 在 body 之后 `AttachmentDraw`。R56：`LevelScene.cs:795-832` 给普通 hit 行层加 `SpriteFilter=!IsBungeeAttached...`，新建 `BungeeHitParticlesRow_*`(z=row*100+53) / `BungeeInitialHitParticlesRow_*`(z=row*100+0)；`ProjectileParticleLayer.cs:34,56-57,72-73` 同时按 RowFilter+SpriteFilter 过滤；`ProjectileParticles.cs:316-319,574-590` 给每个 splat/bit 写 `AnchorHandle`；`ActorRenderOrderRules.cs:61-76` 对 Bungee 的 `ZombieEffectZ` 动态取 53/54 或 −1。
- **Grabbing（有效抓取）双窗独立实跑**：真实 Cabbage shooters 种在 (2,2)+(bait)(3,2)，真实 Spawn Z_21 @X280 row2 AtBottom→1 Step 进入 Grabbing（flag=true,root=250,target=36/targetAbs=253）；IceTrapTicks 仅用于把合法 Grabbing 窗口拉长。真实 Cabbage 命中后 `hp=410`（450−40）、`spawnedBefore=0 → now=1`、`anchored=7`，这 7 个 sprite 只被 `BungeeHitParticlesRow_2`(253) 接受，normal245/initial200 的过滤器都为 false；root 保持 250（`r4data_800b\run.log:251`）。解冻 event 节点 `iceZ=253 == ZombieEffectZ(b,0) > root250`，iceTicks→0（同文件 :253）。截图 `...runs\r4data_800b\r4data_800b_grabbing_bungee_hit_fx.png`。
- **R56 作者未跑 runtime 的 initial-layer**：空目标 Grabbing 的 Bungee（flag=false,root=197）被真实 Cabbage 命中后 `hp=410, spawned 1→2, anchored=7`，这 7 个 sprite 只被 `BungeeInitialHitParticlesRow_2`(200) 接受，bungeeHit253/normal245 的过滤器为 false；200>root197 且 >ARMS199、≤plant200（`r4data_800b\run.log:258`）。其解冻 event `iceZ=199 == ZombieEffectZ(b2,0) == arms199 ≤ plant200`，节点晚于 actor 树序→在 ARMS 之上（同文件 :260）。截图 `...\r4data_800b\r4data_800b_empty_target_initial_hit_fx.png` 的 4× 裁图 `work\w5-review4-data\initial_hit_crop_4x.png` 可见蓝色 splat 在 Bungee 手/身体之上。
- fresh R49 双窗同样输出该两项作者断言：`...runs\w5rev4data_r49_800\run.log:248,254`（1280 同）。

## 3. 5-1 cap / 数据 / 奖励与旧回归（本席范围）
1. **路由/能力**：独立探针用真实 `LevelSceneRoute.IsImplemented` 计数 `routed=41，area5=[5-1]`；5-1 `cap=True next=5-2 reward=[FLOWER_POT] terrain=roof/5`（`r4data_800b\run.log:14-15`）；50 关 direct parse 与 docs/CURRENT_CAPABILITIES 一致，CapabilityReport current。5-2..5-10 仍不可路由（不因本轮而变）。
2. **5-1 真窗**：intro→Chooser：phase Chooser、pool=33（含 CABBAGE_PULT、不含 FLOWER_POT）、req=6；选卡后真实 Battle：pots=25、music=grazetheroof（`r4data_800b\run.log:172,240`）。R49 fresh VALUES：`cabbageHitHealth=230 shield=1100`（绕盾）、`bungeeWaves=[5,9] sky=2`、`awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`（`runs\w5rev4data_r49_800\run.log:422`，1280 同）。
3. **奖励链**：R49 fresh 真实通关→奖励 FLOWER_POT 收集→Level41→42、hasFlowerPot=true 且其它 future seeds 未解锁（VALUES + P 断言）；首二轮已建立的真实解锁史 profile 链在 R56 之后未改：R49 的 profile 仍是 `SeedIndex<=32 + SHOVEL`（34 unlocks），R175 37/0 仍从 4-10 请求 5-1。
4. **旧回归**：build/Core/validate/gates/capability/selftest/golden 以及 R175 + 四个旧 preview/RNG/hint/4-10 探针全部 fresh 通过（§1 表）。R56 diff 仅 9 个 src 文件（含 1 个作者探针 `R49W5M1Probe.cs`）+ 2 个 docs；数据/奖励未动。

## 4. 观察 / 残余（不列为本轮阻断 FAIL）

### O1（低，同 z 树序）— initial-layer 命中层位于 GroundShadowRow 之前，同行普通/弹丸影子会画在该命中 splat 之上
- 本席 800/1280 的实际 EntityLayer 子序（`r4data_800b\run.log:261`，1280 同）：`BungeeHitParticlesRow_2 z=253` 在 idx29、`BungeeInitialHitParticlesRow_2 z=200` 在 **idx30**、`GroundShadowRow_2 z=200` 在 **idx39**、`BungeeShadowRow_2 z=196` 在 idx45。即 initial hit 层与普通行影层同 z 且先插入；Godot 同 z 后插者后画，故 `GroundShadowRow_2` 里的 ordinary zombie shadows 与 pea/projectile shadows 会盖在 initial-layer 命中 splat 上。
- 源顺序：`Board.cpp:6200-6205` 僵尸影固定 GROUND+3（**低于** body），`Zombie.cpp:6332-6345` 命中 splat 画在 body 之后（同 body render item），因此源是 shadow < splat。R56 前所有 hit 在 245 也高于普通影；所以这是 R56 只落在 `flag=false` 这条 initial-layer 路径上的新同层逆序（Grabbing 253 不受影响；Bungee 自己的 196 影也不遮它）。
- 可达触发：5-1 AtBottom / 空目标 Grabbing 的 Bungee 被 Cabbage 命中时，若同行另一僵尸或另一发投掷物的地面影子与该 splat 重叠。影响是短暂命中粒子被半透明影子先压暗一层；不会让 splat 消失（splat 仍 > Bungee root197 / ARMS199，本席实窗已见蓝色 splat）。
- 建议（如顺手修）：把 `_bungeeInitialHitParticleRowLayers` 的插入挪到 `GroundShadowRow_*` 之后（仍同一 Plant z，且必须在 plant actors 之前），或把该层 z 设为 row*100+eps 且不影响植物；仅影响 flag=false。
- **为何不单独判 FAIL**：属低危、需与另一影子重叠才可见的同 z 次序；R56 三项原缺陷、预览、数据/奖励与既有说明的通过范围均不受影响。若 lead 对 G6 “任何层序偏差即 FAIL” 取最严口径，可把本条当低危返修项，本席不反对。

### 其他范围声明
- 本席是数据/交互/预览席；没有逐项重审机制/音频/所有 W1–W4 逐帧视觉；未把作者 69/0 当全绿背书，上面的 PASS 只到本席实跑+源码对照列出的值。
- 非屋顶旧关 row4 仍按 R54 冻结；5-2..5-10、5-5 BungeeBlitz、5-7 Umbrella/HitOuchy、成就/Boss 仍 pending，未冒认。
- `releasedDrops=1`（本轮 R49 VALUES）与第 3 轮报告的 2 不同，原因见 §1 末；不影响断言或 sky=2 的生成数。

## 5. 证据索引（均在 `D:\all\项目\DSH工作区\`，除本报告）
- 本报告（仓库内唯一新增）：`docs/INDEPENDENT_W5_M1_REVIEW4_DATA_R141.md`。
- 基线：`work\w5-review4-data\` 下 `build.log`、`core.log`、`validate-data.log`、`coordinate-gate.log`、`levelid-gate.log`、`capability-check.log`、`selftest-1-1.log`、`save-golden.log`。
- 作者探针 fresh：`runs\w5rev4data_r49_800\run.log`、`runs\w5rev4data_r49_1280\run.log`、`runs\w5rev4data_r175_800\run.log`、`runs\w5rev4data_{previewrng45,r129pool,r119hint,r159_410}\run.log`。日志 sha256（800/1280 R49）：`C6C57E58…A479A` / `A7CDAD74…9B50`。
- 独立 scratch（HEAD c50f8ec 全量复制，仅加 `src/Dev/W5Review4DataProbe.cs/.tscn`，不进入主仓）：`work\w5-review4-data\scratchproj`；构建 `work\w5-review4-data\scratch-build2.log`；runner `work\w5-review4-data\run-scratch.ps1`。
- 独立探针日志/截图：`work\w5-review4-data\runs\r4data_800b\run.log`（17/0）、`...\r4data_1280\run.log`（17/0）；截图 `...\r4data_800b\r4data_800b_{preview_street_t3000,grabbing_bungee_hit_fx,empty_target_initial_hit_fx}.png`（1280 同名）；裁图 `work\w5-review4-data\preview_bungee_crop_3x.png`、`initial_hit_crop_4x.png`。
- 源码权威引用（仓库相对）：`src\Actors\ActorRenderOrderRules.cs:61-76,91-101`；`src\Actors\BungeeComponent.cs:291-306`；`src\Level\LevelScene.cs:795-832,3033-3045`；`src\Presentation\Combat\GroundShadowLayer.cs:108-147,224-233`；`src\Presentation\Combat\ProjectileParticleLayer.cs:34,56-57,72-73`；`src\Actors\ProjectileParticles.cs:316-319,574-590`；`src\Core\RowBandZ.cs:40-42`；`src\Level\ActorSceneBridge.cs:293-306`。原版相对 `work\pvz_research\_src\PvZ-Portable\src\Lawn\`：`Zombie.cpp:1234-1250,6332-6345,8349-8363`、`Board.cpp:6200-6205,6412-6431`、`Projectile.cpp:911-931`。
