# W5 M1 第四轮独立验证 — 机制 / 音频（R141）

> 独立只读验证代理：fresh `w5-review4-mech`；Timeline：tree=`tree-e9fc03cd373e4dd5`，task=`w5-review4`。
> 项目：`D:\all\项目\PVZGodotZP`；HEAD=`c50f8ec45bf92951df8ae38f860ed57646adb6a1`（c50f8ec，R56「Bungee shadow below body, conditional steal layer, Bungee hit/thaw particle layers」）。开工 `git status --porcelain` 为空。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。本席未改 production/test、未 commit；仓库内仅新增本报告。写报告时另席新增了未跟踪 `docs/INDEPENDENT_W5_M1_REVIEW4_DATA_R141.md`，不是本席产出。外置副本/日志在 `work\w5-review4-mech-r141` 与 `runs\w5rev4mech_*`，不在被审仓库。
> 运行环境：Windows 真实窗口，`--mute`，隔离 APPDATA/profile，seed=20261213，en，800×600 / 1280×720 -Wide；无 HD。

## 0. 结论（先给 lead）

**FAIL / 第四轮仍须打回。** R56 对第三轮 3 项的主路径修复已在双窗 fresh 实跑中复现（BungeeShadowRow z=196<root197；空目标 StealTarget 保持 flag=false、Grave 层；Grabbing 命中/解冻粒子层 253>root250）。作者 R49 探针本轮 fresh 双窗各 **69 pass / 0 fail**、同 battle digest `9C054AD5209480E2`；Core 1926/0、Coordinate/LevelId 门禁 PASS。

但本席在仓库外副本用独立探针找到 **2 个新 FAIL**（均双窗逐字复现）：

| 编号 | 严重度 | 结果 | 摘要 |
| --- | --- | --- | --- |
| **REVIEW4-MECH-01** | 高（G6 层序、G3 粒子） | 新 FAIL（R56 修复不完整） | R56 只给 **Bungee 自己的影子**开了 196 专属层；普通的 `GroundShadowRow_2` 仍在 200，高于初始 Bungee root 197 / ARMS 199。实测同排普通 Z_01 的 200 层影子矩形上沿 332 压到 Bungee 脚线 334（z 200>197）；初始 Bungee 解冻粒子实际 z199、世界点 (355,346) 就在该普通影子矩形 (303,332)+(86,36) 内，影子后画 → **初始状态仍会被其它行内影子盖住**。初始命中层 z200 与 `GroundShadowRow_2` 同 z 且是更早 sibling（idx30<39）。原版全部地面影在 200003，低于 Bungee 301007。 |
| **REVIEW4-MECH-02** | 中高（G2 动画衔接） | 新 FAIL | Bungee 状态切换 `PlayZombieReanim` 的 blend 未实现：`anim_idle` 入场应 `StartBlend(5)`、`anim_grab` 入场应 `StartBlend(20)`，实测两处切换及下一 tick 的 `Body.MaxBlendCounter` 都是 **0**（应分别 5、20，下一 tick 19）。`SeekSnorkelBodyFrame` 只对 `anim_jumpinpool` 调 `StartBlend(20)`，其余硬切。 |

判定范围：本轮负责 W5-M1 机制/音频。R56 主路径成立不抵消上述新反例；也不把作者未覆盖的坐标/预览席工作算作已验。

## 1. 本轮 fresh 实跑基线

| 检查 | 本轮实测 | 证据 |
| --- | --- | --- |
| `git rev-parse HEAD` / 开工 status | c50f8ec45bf92951df8ae38f860ed57646adb6a1 / 空 | 本会话首个命令 |
| 作者 R49W5M1Probe 800×600 fresh（`work\r142-chooser-rerun.ps1 ... -Tag w5rev4mech_800 -Scene res://src/Dev/R49W5M1Probe.tscn`，含 build） | exit0，**69 pass / 0 fail**；`R49 VALUES ... pass=64 fail=0 ... potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；battle digest `9C054AD5209480E2 len=1068`；window visible=800x600 | `D:\all\项目\DSH工作区\runs\w5rev4mech_800\run.log:422-423,598`（window 14-15） |
| 同上 1280×720 -Wide，`-NoBuild` | exit0，**69 pass / 0 fail**，VALUES 同字段（只 tag/wide 不同），digest 同 `9C054AD5209480E2`；visible=1066x600 window=(1280,720) | `...\runs\w5rev4mech_1280\run.log:422-423,598` |
| 全量 Core `dotnet test ...Core.Tests.csproj --no-build --nologo` | **1926 passed / 0 failed** | `work\w5-review4-mech-core.log` |
| CoordinateGate / LevelIdGate | **PASS 202 files** / **PASS 183 files** | `work\w5-review4-mech-coord.log`、`work\w5-review4-mech-id.log` |
| 外置独立 scratch 探针 `W5Review4MechProbe.tscn` 800/1280 | 双窗 **14 pass / 3 fail**；3 个 fail 是下面 blend 的 3 条 expected-correct 断言，其余 finding 以「现象存在」Check 打印；除 tag/wide 外逐行同值 | `runs\w5rev4mech_scratch800d\run.log`、`runs\w5rev4mech_scratch1280d\run.log` |

说明：`releasedDrops=1` 是本轮两窗共同实测值；探针在发现第一只 cargo 释放的同一 tick 即 break（Check 只要求 ≥1），日志 `guard=377`。R56 报告写的 2 是更早/不同时点记录；不是本席判定 FAIL 的依据。

## 2. 第三轮 3 项复验（主路径 PASS）

| 第三轮项 | 本轮判定 | 独立证据 |
| --- | --- | --- |
| **REVIEW3-MECH-01 / VIS3-01 BungeeShadowRow z=Grave−1** | **PASS（Bungee 自身影子）**，但见 §3.1 新遗漏 | 作者 fresh 双窗日志 `runs\w5rev4mech_800\run.log:218`：`initZ=197 bungeeShadowLayerZ=196 normalRowLayerZ=200 plantZ=200 itemScale=1.5`；本席 scratch：`ownShadowZ=196 rootZ=197 rowShadowZ=200 flag=False`；`BungeeRowLayers` 只在 `BungeeOnly` 层画 `BungeeShadow` 物品，普通 `RowLayers` 排除；z 196<197<200。 |
| **REVIEW3-MECH-02 / DATA3-F1 只有有效植物才切层** | **PASS** | 代码 `src\Actors\BungeeComponent.cs:291-306` 的 `BungeeProjectileLayer=true` 已移到 `top null / IsNotOnGround / BungeeTargetExcluded` 三个早退之后，与写 `BungeeTargetPlantHandle`、`OnBungeeState=GettingGrabbed` 同分支；fresh 日志 `...800\run.log:225`：空目标 col5 row2 真实 Step 后 `phase=7 top=0 flag=False z=197 grave=197 plant=200 shadowZ=196 targetVis=True targetAbs=253`。本席 scratch 复跑同样得到 `phase=7 flag=False top=0`。NotOnGround/排除类由同一早退静态逐句核对，未另造 5-1 可达排除植物（COBCANON 不在 5-1 池）。 |
| **DATA3-F2 Grabbing 命中/解冻粒子 53** | **PASS（Grabbing）**；初始层另见 §3.1 | fresh 双窗 `...800\run.log:248,254`：真实 Cabbage 命中被冻结的 Grabbing Bungee `hp=410 fxNow=2 anchored=7 rootZ=250 bungeeLayerZ=253 normalLayerZ=245`；解冻 `iceZ=253 expected=253 rootZ=250 iceTicks=0`。代码 `LevelScene.cs:797-831` 建 `BungeeHitParticlesRow_*` z=53（row2=253）、`BungeeInitialHitParticlesRow_*` z=200；`ProjectileParticles.cs` 新增 `AnchorHandle`，`ProjectileParticleLayer.SpriteFilter` 路由；`ActorRenderOrderRules.ZombieEffectZ` 对旗标 true 给 53+offset。 |

## 3. 新 FAIL（逐条原版 → 项目 → 复现）

### 3.1 REVIEW4-MECH-01（高，G6/G3）R56 只修了 Bungee 自身影子；其它普通行影仍画在初始 Bungee 本体/解冻粒子之上

**原版顺序**
- `Board.cpp:6200-6205,6423-6431`：僵尸影是独立 `RENDER_ITEM_ZOMBIE_SHADOW`，层 `RENDER_LAYER_GROUND=200000 + row*10000 + 3`（200003），`Draw` 时先画影子后画 body。
- `Zombie.cpp:304-340,898`：Bungee 初始 `RENDER_LAYER_GRAVE_STONE=301000 + offset7`，即 301007；`Zombie.cpp:1234-1248` 抓到有效植物后才是 `PROJECTILE=305000`。`Zombie.cpp:6332-6345` 的附着粒子和 body 一样在这个 render item 里、画在 body 之后，仍高于 200003 的地面影。`Zombie.cpp:4617-4624,8349-8363` 的 ICE_TRAP_RELEASE 同样是 AddAttachedParticle → 在 Bungee body 内画。
- 因此不论 Bungee 自己还是别的僵尸的影子，**所有 ground shadow 都必须先于/低于初始 Bungee body 及其附着粒子**；项目更早的用户规则也是「shadow above gravestone, below actors/plants」。

**项目缺口**
- `src\Actors\ActorRenderOrderRules.cs:61-75,91-101`：`BungeeProjectileLayer=false` → Bungee root=`RowBandZ.Grave(row)`（row2=197）；ARMS overlay = root+2=199；普通僵尸 body=row*100+10=210、植物=200。
- `src\Presentation\Combat\GroundShadowLayer.cs:116-147`：R56 新 `BungeeShadowRow_*` z=row*100−4=196，只画 `BungeeShadow=true` 的 Bungee 自己影子；**原普通 `GroundShadowRow_*` 仍在 row*100=200**，画所有其它 zombie/projectile 影（`DrawSource` 只跳过 `item.BungeeShadow`，`GroundShadowLayer.cs:224-231`）。于是普通行影 200 仍 > 初始 Bungee root 197 / ARMS 199 且后画。
- `src\Level\LevelScene.cs:797-831`：R56 新建的 `BungeeInitialHitParticlesRow_*` 放在 `RowBandZ.Plant(row)`=200（row2）；它是在 `EnsureLayers` 中创建（更早 sibling idx30），而 `GroundShadowRow_2` 在随后 `ActorSceneBridge.InstallGroundShadows`/`_Ready` 才 AddChild（更晚 sibling idx39）。同 z 200 时树序后者后画 → **普通行影盖在初始附着命中层之上**。`ActorRenderOrderRules.ZombieEffectZ(actor,0/1)` 对初始 Bungee 返 199（=`GraveOffset+2`，`src\Actors\ActorRenderOrderRules.cs:72-74`），也低于普通行影 200。
- `src\Actors\ActorSimulation.cs:288-300` 的初始 Bungee 解冻粒子事件在 `(actor.X+75, actor.Y+106)` 发 `ICE_TRAP_RELEASE`；`src\Actors\NightPlantComponents.cs:217-218` 的偏移 75/106。

**本轮独立实窗复现（800×600 /1280×720 逐字相同）**
```text
R4MECH PASS R56 Bungee own shadow layer dedup: own=196<root197<plant200 ... | ownShadowZ=196 rootZ=197 rowShadowZ=200 flag=False
R4MECH PASS R56 initial-layer anchored splat routes to BungeeInitialHitParticlesRow_2 ... | initZ=200 normalHitZ=245 bungeeHitZ=253 anchored=7
R4MECH PASS REVIEW4 FINDING MECH4-INITIAL-FX-SHADOW ... | initHitZ=200 initHitIdx=30 rowShadowZ=200 rowShadowIdx=39 rootZ=197 ZombieEffectZ0=199 ZombieEffectZ1=199
R4MECH INFO anchored=(296.333,300) 24x24 s0.546 rot3.888; ... (7 sprites bbox max y≈307)
R4MECH PASS REVIEW4 FINDING MECH4-OTHER-SHADOW-ABOVE-BUNGEE ... | zShadow=(303,332 s1) tl=(303,332) bungeeY=240 foot=334 footOverlap=True fxOverlap=False rowShadowZ=200 bungeeRootZ=197 ownShadowZ=196 bungeeArmsZ=199 zombieEffectZ1=199
R4MECH PASS REVIEW4 FINDING MECH4-INITIAL-THAW-BELOW-SHADOW ... | iceZ=199 expected=199 rowShadowZ=200 rootZ=197 icePoint=(355,346) shadowRect=(303,332)+(86,36) iceInside=True iceTicks=0
```
原始行：`runs\w5rev4mech_scratch800d\run.log:173,177-181,195`；1280 同名行号同文本（`runs\w5rev4mech_scratch1280d\run.log`）。外置探针 `work\w5-review4-mech-r141\scratchproj\src\Dev\W5Review4MechProbe.cs`（只在该副本，不属于仓库/测试）。

**触发/覆盖**
- 真实 5-1 Battle，种 Cabbage-pult 于预置盆 (2,2)，spawn Z_21 置合法 `AtBottom(6), targetCol=5 空格, X=280,row2,alt=0,StateTimer=10000` 并 `IceTrapTicks=10000`；真实 Cabbage 在第 284 tick 命中，Bungee `hp=450→410`, `phase=6`, `flag=false`，7 个 anchored sprite 走 `BungeeInitialHitParticlesRow_2` z200。
- 再 spawn 同一 X 的静止真实 `Z_01`（AiEnabled=false）→ `_groundShadowItems` 生成普通影子 `(303,332) s1`（86×36，rowShadow 层 z200）；Bungee `state.Y=240`，既约脚线 334 落在其 332..368 内 → 200 层后画，直接覆盖 Bungee 脚；再 Step 一 tick 让初始 Bungee 冰解冻：实际 `ICE_TRAP_RELEASE` 节点 z=199，位置 (355,346) 在该普通影子矩形内且影子 z200>199；实际截图 `runs\w5rev4mech_scratch800d\w5rev4mech_scratch800d_initial_thaw_below_shadow.png` 与 `..._initial_hit_other_shadow_on/off.png`（800/1280 同名）。
- 诚实边界：本几何下同一 X 的 Z_01 影子与 7 个 Cabbage 溅射 sprite bbox **不相交**（`fxOverlap=False`，溅射 bbox 最高约 y307、影子 top 332）；所以本 FAIL 的实证不是「溅射点被盖」，而是 **① 普通行影 z200 高于初始 Bungee root197/ARMS199 并压到脚线 334；② 初始解冻粒子点 (355,346) 实际落在普通影子矩形内、z199<200**。初始命中层 z200 同 z、idx30<idx39 的 draw 顺序也仍错，但是否有其它普通影子与本次溅射 bbox 相交未证，不夸大。
- 可达性：5-1 的 allowed 为 NORMAL/CONE/BUNGEE，普通僵尸与 Bungee 同行并在 x 上交错是自然局面；`ShowsGroundShadow` 对生还普通僵尸为真，故 200 层影子在 Bungee 整个 Diving/AtBottom（`flag=false`）期间都画。初始 Bungee 合法可被 Cabbage 命中（AT_BOTTOM 在 `CombatEligibility` 的 6/7 内），冰解冻也在合法状态发生。

**打回要求**：不能只给 Bungee 自身影子开 196 层。必须使初始 Bungee 的所有可见/附着层（root197、cargo198、ARMS199、初始命中200、`ZombieEffectZ` 199）都高于 **本行所有 ground shadow**（其它普通僵尸影、豌豆/SnowPea 影）。至少把普通 `GroundShadowRow_*` 对本行 Bungee 初始区的绘制移到 196 以下 / 专属低层，并让初始命中层/初始事件排在普通影之后；同时保持普通僵尸影子在墓碑上、植物/普通僵尸下的原用户契约。补双窗实窗断言：初始 Bungee 被 Cabbage 命中 + 冰解冻，检查真实 CanvasItem z 和至少一个同排 Z_01 影子矩形重叠。

### 3.2 REVIEW4-MECH-02（中高，G2）Bungee 进入 AtBottom / Grabbing 的 reanimation blend 缺失

**原版**
- `Zombie.cpp:1292-1338` `BungeeLanding` 无 cargo 时：`:1336` `PlayZombieReanim("anim_idle", REANIM_LOOP, 5, 24.0f)`（第 3 参 blendCounter=5）→ `Reanimator.cpp:1335-1344` 的 `PlayReanim` 在 `theBlendTime>0` 先 `StartBlend(5)`；`:1337` `mAnimTime=0.5f`。
- `Zombie.cpp:1234-1248` `BungeeStealTarget` 首句 `PlayZombieReanim("anim_grab", REANIM_PLAY_ONCE_AND_HOLD, 20, 24.0f)`（blendCounter=20）；即便目标为空/被排除，该行也先执行。
- `Reanimator.cpp:1083-1100` `StartBlend` 对全部可见 track 记录旧 transform、`mBlendCounter=blendTime`；`:508-509` 每个 100Hz 更新减 1；`:568+` 绘制期间按 counter/time 混合。

**项目**
- `src\Presentation\Actors\PlantZombieActors.cs:2751-2797` `ApplyBungeeVisual`：AtBottom → 直接 `SeekSnorkelBodyFrame("anim_idle", 0.5+elapsed*24/100/20, 24, true,false)`；Grabbing → 直接 `SeekSnorkelBodyFrame("anim_grab", …,24,false,false)`；两处未调用 `StartBlend`。
- `src\Presentation\Actors\ActorSprite.cs:1181-1219` `SeekSnorkelBodyFrame`：`if (switched && animation=="anim_jumpinpool") Body.StartBlend(20);` 只有这一种 clip 会启动 blend；其它 `switched` 直接 `TryPlay` 硬切。`ApplyBungeeVisual` 的注释 2748 自己写了 `anim_grab ONCE_AND_HOLD blend20@24`/`anim_idle …`，实现未落。

**本轮独立实窗复现（双窗逐字相同）**
```text
R4MECH PASS Bungee dive->landing reaches AtBottom(6), clip anim_idle | phase=6 clip=anim_idle alt=0
R4MECH FAIL REVIEW4 FINDING MECH4-BLEND-IDLE: ... observed MaxBlendCounter=0 (expected 5 at switch tick) | observedBlend=0 sourceExpected=5 clip=anim_idle phase=6
R4MECH PASS Bungee AtBottom(empty col5)->Grabbing(7), clip anim_grab, empty target keeps flag=false | phase=7 clip=anim_grab flag=False top=0
R4MECH FAIL REVIEW4 FINDING MECH4-BLEND-GRAB: ... observed MaxBlendCounter=0 at switch (expected 20) | observedBlend=0 sourceExpected=20 clip=anim_grab phase=7
R4MECH FAIL REVIEW4 BLEND-GRAB next tick: ... observed still 0 | observedBlend=0 expectedAfterOneTick=19 clip=anim_grab
```
原始行：`runs\w5rev4mech_scratch800d\run.log:167-171` 与 1280 同名行。复现方式：真实 5-1 Battle，`Bridge.Spawn(Z_21)` 后置 `Altitude=8 → rt.Step()`（自然 Diving→DivingScreaming→AtBottom，读 `Sprite.Body.CurrentAnimation.Name=anim_idle`, `MaxBlendCounter=0`）；再 `StateTimer=0 → rt.Step()`（AtBottom→Grabbing，真实 `BungeeTargetCol=5` 空格，clip=anim_grab，`MaxBlendCounter=0`）；下一 tick 仍 0（源应 19）。`MaxBlendCounter` 是 `ReanimPlayer.cs:1399-1409` 的公共探针属性。

**影响/修法**：AtBottom/Grabbing 两处切换均为硬切而非原版 blend，属于 G2「每个转换 caller 参数逐项」红线，5-1 每个 Bungee（自然/强制的波 5、9 与 sky-drop）都经过。修法：在 `ApplyBungeeVisual` 检测到 clip 切换时对 `Body` 调 `StartBlend(5)`（idle）/`StartBlend(20)`（grab），并保证每个新的 100Hz cursor 样本只消耗一次 blend tick（不要每个渲染帧都 StepBlendTick）；补实窗双窗 counter 序列（切换 tick 为 5/20，其后逐 tick 递减）与空目标也走 grab 的回归。

## 4. 范围 / 限制

- 本席仅 W5-M1 5-1 机制/音频；未重跑全部旧 R-probe、旧存档 golden、视觉逐帧/预览动画/完整 5-2..5-10、5-5 BungeeBlitz/Umbrella/HitOuchy。作者双窗 R49 与 Core/两门禁是主仓 fresh；scratch 只用于独立反例。
- 音频：本席未做扬声器听感/波形验证，全部是 `--mute` 真窗。R56 diff 未改 any foley/音乐 cue；R56 前 3 回合已核 `bungee_scream`/`grassstep`/`floop`/`throw` 名称/素材/cue 表，本轮未发现新音频顺序错误；本报告的 FAIL 是层序与 reanim blend，不是音频听感。
- `W5Review4MechProbe` 的 3 个 `fail` 全部是上面 blend 的 expected-correct 断言；其它两项 FAIL 以「finding 存在」Check 打成 PASS 仅为日志方便，均为本席判定 FAIL 的依据（§3.1）。
- 未修改仓库 production/test；外置副本 `work\w5-review4-mech-r141\scratchproj` 不属于交付。

## 5. 证据索引 / 复现命令

```powershell
# 作者探针双窗（本席 fresh）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev4mech_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev4mech_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild
# 全量 Core / 门禁
dotnet test D:\all\项目\PVZGodotZP\tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo
pwsh D:\all\项目\PVZGodotZP\tools\fidelity\CoordinateGate.ps1
pwsh D:\all\项目\PVZGodotZP\tools\fidelity\LevelIdGate.ps1
# 外置独立 scratch（仅副本内新增 W5Review4MechProbe.cs/.tscn；先 dotnet build 副本 csproj）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review4-mech-scratch.ps1 -Tag w5rev4mech_scratch800d -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review4MechProbe.tscn -TimeoutSec 300 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review4-mech-scratch.ps1 -Tag w5rev4mech_scratch1280d -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review4MechProbe.tscn -TimeoutSec 300 -NoBuild
```

- 主仓 fresh：`D:\all\项目\DSH工作区\runs\w5rev4mech_800\run.log`、`...\runs\w5rev4mech_1280\run.log`；`work\w5-review4-mech-core.log`、`...-coord.log`、`...-id.log`。
- 独立 scratch：`...\runs\w5rev4mech_scratch800d\run.log`、`...\runs\w5rev4mech_scratch1280d\run.log`；截图 `...\w5rev4mech_scratch800d_initial_hit_other_shadow_on.png` / `_off.png` / `..._initial_thaw_below_shadow.png`（1280 同名）；构建日志 `work\w5-review4-mech-r141\scratch-build.log`。
- 外置探针/副本：`work\w5-review4-mech-r141\scratchproj\src\Dev\W5Review4MechProbe.cs` 与 `.tscn`（未执行于被审仓库）；runner `work\r142-review4-mech-scratch.ps1`。
- 原版引用相对 `work\pvz_research\_src\PvZ-Portable\src\Lawn\`：`Zombie.cpp:304-340,898,1234-1250,1292-1338,1341-1400,4617-4624,6332-6345,8349-8363`；`Board.cpp:477-483,477-479,6200-6215,6423-6431`；`PvzpLib\Reanimator.cpp:427-434,508-509,1083-1100,1335-1344`；`ConstEnums.h` 层枚举。
- 项目行号按 HEAD c50f8ec：`src\Actors\ActorRenderOrderRules.cs:61-75,91-101`；`src\Actors\BungeeComponent.cs:291-306`；`src\Presentation\Combat\GroundShadowLayer.cs:116-147,224-231`；`src\Level\LevelScene.cs:797-831`；`src\Presentation\Actors\PlantZombieActors.cs:2751-2797`；`src\Presentation\Actors\ActorSprite.cs:1181-1219`；`src\Actors\ActorSimulation.cs:288-300`；`src\Actors\NightPlantComponents.cs:217-218`。

**退回结论**：REVIEW4-MECH-01 与 REVIEW4-MECH-02 未修前不判通过；按 FIDELITY_GATES §4 修复后重新自审并重新安排三席 fresh 验证，不能仅以作者 69/0 放行。
