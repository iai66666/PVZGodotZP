# W5-M1 第二十六轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review26-visual`（第二十六轮视觉只读席；未参与 R49–R88 制作，也未参与前二十五轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review26`。
> 项目：`D:\all\项目\PVZGodotZP`。审定 HEAD=`9a20823afa1370aabd5e79ac7c20c0152c4197b4`（`9a20823`，R88 SnowPea puff + trail）。开工 `git status --short` 为空；本席未改 production/test、未 commit，只在仓库内新增本文件。独立探针/日志在仓库外 `D:\all\项目\DSH工作区\work\w5-review26-visual-r141`、`work\runs\w5rev26vis_*`。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。
> 已读：`FIDELITY_GATES.md` 全文；`USER_BUG_LEDGER_W1_W3.md` §1、§6 V0–V9 全文及 A/F 底账；`WORLD5_SCOPE.md` §0–§3.3；`W5_M1_R49..R88.md` 各轮标题/修法/残余，R87–R88 全文；前 25 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..25}_{VISUAL,MECH,DATA}_R141.md` 各份结论/FAIL，精读 R24/R25 VISUAL。
> 执行边界：只做了官方 R49 双窗 fresh、仓外独立探针双窗、真实解码数据/源码核对；未跑 Core/golden/selftest/validate-data/capability/CoordinateGate/LevelIdGate/旧探针/HD/全屏/中文/1920，均不计 PASS。

## 0. 结论（先给 lead）

**FAIL（第二十六轮视觉 / 坐标 / 宽屏席）— R88 的 SnowPea puff/trail 接入在“存在性、锚点、层、寿命”层面复验成立，但发现 2 个新 FAIL（`REVIEW26-VIS-01`、`REVIEW26-VIS-02`，低；G3/G6），都是新加 `SnowPeaTrail` 在真实 5-1 弹体上的逐粒子行为不符合原版 ParticleFlags 语义；同一通用运行时缺陷也命中既有 `PuffShroomTrail`。**

R88 补的两颗系统本身与原版解码 JSON 逐值一致、PNG 与解包源图哈希一致；官方 R49 双窗仍 138 pass/0 fail，独立真窗也能看到 `snowpea_puff` 节点及 `snowpea_trail` 生命周期。但 R49 只测了 trail **System.Center** 每 tick 跟随弹体，没有测 emitter 内每个粒子的位置/年龄：

- **REVIEW26-VIS-01**：`ParticleEffectState.Translate` 无视 `PARTICLE_PARTICLES_DONT_FOLLOW`（bit5=32）。原版 `SnowPeaTrail` 主 emitter `particleFlags=41`，`SystemMove` 必须**只移动 emitter center、不移动已有粒子**，让雪晶留在身后组成拖尾；项目把已有雪晶也每 tick 随弹体搬走（实测每 tick centerΔ=3.33，粒子Δ≈3.73–4.29），拖尾变成黏在弹体上的一团。不是“观感偏好”，是漏用原版 flag/运动函数。
- **REVIEW26-VIS-02**：`ParticleEffectState.SpawnParticle` 把 **bit5** 当 `RANDOM_START_TIME`（注释也这么写）；原版枚举该位是 `PARTICLE_PARTICLES_DONT_FOLLOW`，`RANDOM_START_TIME` 是 **bit6=64**。因此 `flags=41` 的 `SnowPeaTrail` 每个新生雪晶被错误赋 `Age = Rand(0..19)`，而不是从 0 开始。实测 Updates=19 时原本应是按 4/9/14/19 tick 出生的 4 颗 `[16,11,6,1]`，实际只剩 3 颗 `[18,11,9]`：可见寿命、alpha/scale 相位和雪晶密度都被随机化错。

| 本轮 fresh 检查（HEAD 9a20823） | 结果 | 证据（除注明外相对 `D:\all\项目\DSH工作区\`） |
| --- | --- | --- |
| 官方 `R49W5M1Probe` 800×600 | exit0；**138 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len1068 | `runs\w5rev26vis_r49_800\run.log:535,536,2240-2242,2244,2866` |
| 官方 `R49W5M1Probe` 1280×720 Wide | exit0；**138 pass / 0 fail**；同 digest；同 R88 值 | `runs\w5rev26vis_r49_1280\run.log:535,536,2240-2242,2244,2866` |
| 仓外新探针 `W5Review26VisualProbe` 800×600 | exit1；**10 pass / 3 fail**（A1、A2、B4；A1/B4 是同一根因 REVIEW26-VIS-01，故 2 个新 FAIL） | `work\runs\w5rev26vis_p800b\run.log:15-22,169-176,203-207` |
| 同探针 1280×720 Wide | exit1；**10 pass / 3 fail**，与 800 逐值同；visible=1066×600 offset=(133,0) | `work\runs\w5rev26vis_p1280b\run.log` 同号 |
| **新 FAIL** | **2：REVIEW26-VIS-01、REVIEW26-VIS-02** | §3 |

## 1. 官方 R49 双窗与 REVIEW25-VIS-01/02 的存在性复验

- `git rev-parse HEAD`=`9a20823afa1370aabd5e79ac7c20c0152c4197b4`。R88 改 `ActorDefinitions.cs`（新 `FireParticleRowZSlot`）、`ActorSimulation.cs`（row-relative particle event z）、`actors.json`（P_06 枪口/trail 字段）、`particles.json`（新增 2 systems + 2 images）、R49/Core tests。未改 Gameplay/RNG 规则。
- 800×600 fresh 由 runner 内置 solution build（exit0）后运行；1280×720 Wide 用 `-NoBuild` 同一构建。两窗 `R49 SUMMARY … pass=138 fail=0`；`VALUES … pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；battle digest 均 `9C054AD5209480E2 len=1068`。
- R88 两窗逐值完全相同：SnowPea actor `(40,255)`、shot step=121、spawn=`(101.6,265.7)`（=post-pot `base 270.7−5`），puff Center=`(109.6,278.7)`、Z=161、2 emitters duration 20/20、puffDrawn=11/Missing=0、goneTick=20；trail Center at shot=`(112.93,278.7)`（已前进 1 tick 的 pr + (8,13)）、spawn anchor=`(109.6,278.7)`、definition emitters=2、followCount=135、maxUpdates=186、ageAt20=0、crossFades=1、goneTick=186、Finished=true。这些断言仍是真且本轮双窗复现（日志 :2240-2242）。
- 官方 138 项没有任何一项读取 emitter 内 `ParticleRuntime.Position/Age`，所以 138/0 不覆盖本轮两条新 FAIL：它只证明节点存在、Center/层/系统寿命/FadeOut 大体接通。

## 2. 仓外独立探针：新角度、新对象与真实路径

- 新 scratch 项目 `work\w5-review26-visual-r141\scratchproj` 从上一轮 scratch 复制后，把当前主仓 `src` 与 `assets_local` 镜像进去；逐文件 hash 核对：**trackedSrc=1387 mismatch=0 missing=0**；新 `assets_local` 的 `SnowPea_puff.png/SnowPea_particles.png` 存在。独立新增 `src\Dev\W5Review26VisualProbe.cs`（SHA256 `587C972575BE00F1EED334F8C5FCDC4CD79207EC0EAD9545670A4AE8630C0441`）与 `.tscn`（SHA256 `DA8282AFF46F20C98F289FA40B7E9B5B4357104DC77DBD9D069F88F61CE3587C`），不改主仓生产/test。
- 新探针走真实 `LevelScene.tscn`：`_levelId=5-1`、`_seed=20261213`、真实 Intro→Chooser→Battle；真实 `ConfirmChooser` 选 8 张（PEASHOOTER, SNOW_PEA, REPEATER, THREEPEATER, CACTUS, SPLIT_PEA, CABBAGE_PULT, STARFRUIT）；真实 `TryPlant` 把 SNOW_PEA 种到 25 个预置花盆的 `(0,1)`；真实 `Bridge.Spawn` 在 row1 x=560 放置 Z_01；不手改粒子的状态或坐标。
- 双窗真窗实测（B0–B4）逐值同：800 `window=800x600 visible=800x600 offset=(0,0)`，1280 `window=1280x720 visible=1066x600 offset=(133,0)`，`sceneRootX=0` vs `133`；actor/shot/spawn/puff/trail 世界 Y 完全相同（`p800b:15,16,169,175,176,203-205`；`p1280b` 同号）。

**独立复验成立（存在性/锚点/层/系统寿命）**：

- **SnowPea puff（REVIEW25-VIS-01 关闭）**：`P_06.shoot` 有 `fireParticle=snowpea_puff`、offset (8,13)、rowZSlot=61（`actors.json:767-770`）；真实 shot step=121，`*pvz_particle_effect*` 捕获 snowpea_puff 节点 Center=`(109.599998,278.700012)`=`spawn+(8,13)`、ZIndex=161、2 emitters duration 20/20、TotalSpawned=12（之后到 23）、`Finished=true` at finishedStep=141（shot+20）。两窗同值，B2 PASS。
- **SnowPea trail 存在/附着/脱离（REVIEW25-VIS-02 关闭）**：`SNOW_PEA` projectile 有 `trailParticle=snowpea_trail`、offset (8,13)（`actors.json:49-51`）；真实 shot 时 `ActiveProjectileTrailCount=1`、名称 `snowpea_trail`，Center=`(112.93,278.7)` 与 `projectile+(8,13)` 相符；随后 `follow=136/136` 逐 tick center 跟随；Updates>=20 时 EmitterAge=0（SYSTEM_LOOPS）；命中后 `ProjectileTrailCrossFades=1`，state `Finished=true` at goneStep=307。两窗同值，B3 PASS。
- 数据真实性：`particles.json` 的 `snowpea_puff`/`snowpea_trail` 的 `emitters` 与 `work\pvz_research\asset-pipeline\out\particles\SnowPea{Puff,Trail}.json` 结构逐项相等；新 PNG 与 `work\pvz_research\asset-pipeline\en\particles\` 源图 SHA256 相同：SnowPea_puff.png `26E4FD3E…D308`（9815 B，420x65，alpha 0..255）、SnowPea_particles.png `2611E74A…B531EE`（537 B，33x11，alpha 0..255）、SnowFlakes.png `864E8DDD…1F03`（1630 B，60x20）；实际 puff 绘制 `DrawnItemCount=11, MissingTextureCount=0`（R49 :2240）。

## 3. 新 FAIL 证据

### REVIEW26-VIS-01（新，低；G3/G6）— SnowPeaTrail flags=41 的 `PARTICLE_PARTICLES_DONT_FOLLOW` 被无视，已有雪晶被弹体拖着走

**原版证据（flags 与运动函数）**：
- PvZ `PvzpLib\PvzpParticle.h:43-57`：`ParticleFlags` 从 0 起算，bit0=`RANDOM_LAUNCH_SPIN`，bit3=`SYSTEM_LOOPS`，**bit5=`PARTICLES_DONT_FOLLOW`**，bit6=`RANDOM_START_TIME`。
- PvZ `PvzpLib\PvzpParticle.cpp:1083-1101` `PvzpParticleEmitter::SystemMove(theX,theY)`：先算 delta、更新 `mSystemCenter`；`if (!TestBit(mParticleFlags, PARTICLE_PARTICLES_DONT_FOLLOW))` 才给每个 `mParticle->mPosition += delta`。即 bit5 置位的 emitter，移动时已有粒子位置不动，只移动发射器中心。
- 真实解码 `work\pvz_research\asset-pipeline\out\particles\SnowPeaTrail.json:30-34` 与 `src\Data\GameData\particles.json:28443-28451` 的 SnowPeaTrail 主 emitter（index0、IMAGE_SNOWFLAKES、imageFrames3）`particleFlags=41` = 1+8+32；bit5 set、bit6 clear。`puff_shroom_trail` 同 flags=41（`particles.json:9554-9563`），即既有的 Puff 轨迹也使用同一 flag。

**项目断点（file:line）**：
- `src\Actors\ParticleEffects.cs:378-393` `ParticleEffectState.Translate(dx,dy)`：更新 `CenterX/Y` 与所有 emitter center 后，**无条件** `foreach (var particle in emitter.Particles) { particle.X += dx; particle.Y += dy; }`；完全没有 `Code: particleFlags bit5` 检查，注释还写“Existing particles move with the centre so the trail stays attached to the flying projectile”——与原版 DONT_FOLLOW 语义相反。
- `src\Level\LevelRuntime.Particles.cs:158-203` `AdvanceProjectileTrails`：附着时每 tick 用 `owner.X+TrailOffsetX` 计算目标并 `trail.State.Translate(targetX-State.CenterX, targetY-State.CenterY)`（:185-188），再由 `State.Step()`；因此每 tick 的弹体位移被加进每颗已存在粒子上。
- 另注（同一调用点、次要）：原版 `Projectile::Update` 先 `UpdateMotion` 再 `AttachmentUpdateAndMove`（`Projectile.cpp:942-975` → `Attachment.cpp:727-742`），其中 `Attachment::Update()` 先 step particle，再由 `SetPosition` 把新系统移到新 mPos（`Attachment.cpp:105-237`）。项目先 `Translate` 再 `Step`，新生成粒子的发射原点也比源早 1 tick；主 FAIL 是 DONT_FOLLOW 被完全无视。

**独立双窗实测（纯状态 + 真实弹体）**：
- 纯 `ParticleEffectState`（真实 `ParticleCatalog` 的 snowpea_trail，flags41）构造并 Step×14 后 2 颗活粒子，调用 `Translate(10,0)`：**2/2 颗粒子 X 都 +10**，CenterX 300→310。原版 `SystemMove` 对 flags41 应移动 **0** 颗（应仅 Center 变）。样本：before `(321.71814,202.603821,a13);(311.338165,200.897003,a10)` → after `(331.71814,202.603821,a13);(321.338165,200.897003,a10)`（`p800b:18,19`；`p1280b` 同号）。A1 FAIL。
- 真实 5-1 弹体（两窗逐值同）：shot step121；从 step125 first particle 出现后连续采样，centerX 每 tick +3.33：

| step | Updates | centerX | p0 X | p0 age | particleDx−centerDx | relX |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 125 | 5 | 126.250008 | 136.668152 | 10 | — | 10.4181 |
| 126 | 6 | 129.580017 | 140.955353 | 11 | +0.957 | 11.3753 |
| 127 | 7 | 132.910004 | 145.131729 | 12 | +0.846 | 12.2217 |
| 128 | 8 | 136.240005 | 149.197311 | 13 | +0.736 | 12.9573 |
| 129 | 9 | 139.570007 | 153.152084 | 14 | +0.625 | 13.5821 |
| 130 | 10 | 142.900009 | 156.996063 | 15 | +0.514 | 14.0961 |
| 131 | 11 | 146.230011 | 160.729233 | 16 | +0.403 | 14.4992 |

  - `centerDx≈3.33`、`particleDx≈3.73–4.29`：粒子位移 = 弹体位移 + 自身位置场漂移，`relX=particle.X-centerX` 反而单调**增大**；源 DONT_FOLLOW 应不减 centerDx、仅剩自场漂移，`relX` 应约 −3.33+field ≈ 每 tick 下降 1–2px。这是原版“留在身后的雪晶拖尾”被实现成“随弹体一起飞的粒子团”的直接量化证据。两窗 `samples=118`、`anyCenterDx3.3=True`；`p800b:193-200,205`、`p1280b` 同号，B4 FAIL。
- 同根因旁证 A3：`puff_shroom_trail`（既有 r60 数据，flags41）纯状态 14 Step 后 1 颗活粒子，`Translate(10,0)` 也把它移动 10（`p800b:22`）。本轮没有 fresh 跑 Puff 真窗，故只标为同一通用运行时缺陷命中的既有系统，不另立新 FAIL。

**影响**：新加的 SnowPeaTrail 虽有原版 2 个 emitter、原图、z、20 tick 循环和 FadeOut，但跑出来的轨迹形态不是原版。G3 明确“粒子/轨迹用原版 Particle 数据/发射函数，不许自创运动函数，逐帧测 x/y/alpha/scale”；此条不是可忽略的观感差（影响 5-1 可达的 SnowPea 每次射击的整个飞行段）。不影响伤害/命中/RNG/玩家操作，严重度低。

### REVIEW26-VIS-02（新，低；G3/G6）— SnowPeaTrail flags=41 被错误赋予随机起始年龄（bit5 当成 RANDOM_START_TIME，原版是 bit6）

**原版证据**：
- PvZ `PvzpLib\PvzpParticle.h:43-57`：`PARTICLE_RANDOM_START_TIME` 是枚举第 7 项（index 6，bit 64）；bit5 是 `PARTICLES_DONT_FOLLOW`。
- PvZ `PvzpLib\PvzpParticle.cpp:357-358`：`if (TestBit(mEmitterDef->mParticleFlags, (int)ParticleFlags::PARTICLE_RANDOM_START_TIME)) mParticleAge = Sexy::Rand(mParticleDuration);`，否则新粒子 `mParticleAge=0`，再在 `SpawnParticle` 末尾 `UpdateParticle` 变 1。SnowPeaTrail 主 emitter flags41 的 bit6 **未置位**，所以每个雪晶从年龄 0 开始，完整活 20 tick。

**项目断点**：
- `src\Actors\ParticleEffects.cs:797-803` `SpawnParticle`: `p.Age = 0; … if (Bit(def.ParticleFlags, 5)) // PARTICLE_RANDOM_START_TIME p.Age = _rng.NextBelow(p.Duration);`。项目把 bit5 当作随机起始年龄，因此 flags41 的 SnowPeaTrail（以及 PuffShroomTrail）**每颗新雪晶**被塞入随机 Age 0..19；真正 bit6 的 `lantern_shine`（flags2137，`particles.json` 静态可见）反而走不到该分支（同处误常量，未作为独立 FAIL 实测）。

**独立双窗实测**：
- 纯状态，真实 `snowpea_trail` 定义，`Updates=19`（经构造函数首 Update + 19 次 Step）应恰好 4 颗（spawnRate=20→SpawnAccum +0.2/update，出生在 update 4/9/14/19；出生 Update 后 age=1；20 tick 寿命，19 时无人死）：**期望 ages=[16,11,6,1]，实际 ages=[18,11,9]、liveCount=3、Updates=19**。两颗被随机起始 Age 直接提前耗掉，一颗年龄偏大；对非随机起始的源不可能出现（此期望不依赖 RNG 序列，只依赖 flags bit6=false 与常量 spawnRate/duration）。两窗同值（`p800b:20,21`；`p1280b` 同号），A2 FAIL。
- 真实 trail 也有旁证：在 shot 后 Updates=5 时第一颗才出现就已经是 `age10/dur20`（不是从 age1 开始），紧接着 Updates 6→age11…；说明 runtime 真实 spawn 路径确实走了错误 bit5 随机年龄，不只是纯状态单测。`p800b:193`、`p1280b:193`。

**影响**：每颗 SnowFlakes 雪晶从一开始就可能处在中后期（小 scale、低 alpha，甚至立即到期），可见雪花数量/亮度/相位和整个 trail 的拖尾密度都偏离原版；两窗相同，不是分辨率问题或探针随机。严重度低，但属于“粒子逐帧 x/y/alpha/scale、发射次数”门禁内的明确原版语义错误。

**修法方向（只读建议，不实现）**：给 `ParticleEffectState` 增加真正的 flag 常量/位语义：`PARTICLES_DONT_FOLLOW=bit5` 在 `Translate` 里按 emitter 判断（该 emitter 的已有粒子不位移），`RANDOM_START_TIME=bit6` 才随机起始 Age；最好同时把 `AdvanceProjectileTrails` 改为原版 `Update()`→`SetPosition()` 顺序；补 R49/Core 双窗逐粒子位置/年龄断言（新 spawn 应从 age1 开始；flags41 emitter 在弹体前进后旧粒子 relX 应按源下降）；复跑所有已用 flags41 的 PuffShroomTrail/SnowPeaTrail。

## 4. 旧 FAIL/历史视觉门禁复验范围（不计本轮额外 PASS 的项）

- 官方 R49 双窗 138/0 已覆盖其内部全部既存检查（R87 pot originY −5、R86 Squash dust、R85 draw height 等均保持通过；`R49 VALUES` 与 digest 双窗同值）。本轮独立探针只新增 SNOW_PEA 真实 5-1 路径 + 粒子 flags 语义；未独立重跑前 25 轮各专项探针，不把作者自报的 Core 等数字写成本轮结果。
- 本轮没有发现 R88 的 puff 坐标/层/寿命或 trail 的 20 tick loop/脱离 FadeOut 的存在性回归（B2/B3 PASS，两窗一致）。新 FAIL 均在既有通用粒子运行时里，由 R88 新数据首次把 flags41 + 逐粒子 DONT_FOLLOW 的关键路径带进必验范围。

## 5. 诚实残余（未跑/未计 PASS）

- 未跑 Core/golden/validate-data/selftest/capability/CoordinateGate/LevelIdGate/旧 R74/R80/R105/R139 等、未跑 HD=true/全屏/中文/1024×768/1920×1080；不把这些算本轮 PASS。
- 未独立跑雪豆 Puff 的真实种植以外的 5-1 长波/多行/多弹同时存在的轨迹，也未跑 PuffShroom 的真窗；PuffShroomTrail 只做了纯状态 flags/Translate 与静态数据旁证，不冒充它的完整视觉复核。
- 未扫 5-2..5-10、Boss、其他大关；本轮“全视觉”指官方 R49 双窗全量 138 项 fresh + 独立 SnowPea 真窗全链路 + 与 R88 新增粒子相关的逐粒子语义，不等于全游戏全视觉。
- 未改 production/test、未 commit；主仓仅新增本报告。探针源代码/日志/截图在仓库外。

## 6. 复现命令与证据索引

```powershell
# 官方 R49，双窗 fresh（800 含 runner 内置 solution build；1280 用同一构建 -NoBuild）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev26vis_r49_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev26vis_r49_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800 -NoBuild
# 本席仓外探针（最终：两窗各 10 pass / 3 fail；A1/B4 同根因→2 个新 FAIL）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review26-visual-r141\run-scratch.ps1 -Tag w5rev26vis_p800b -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review26VisualProbe.tscn -TimeoutSec 900
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review26-visual-r141\run-scratch.ps1 -Tag w5rev26vis_p1280b -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review26VisualProbe.tscn -TimeoutSec 900 -NoBuild
```

| 证据 | 路径 / 行（相对 `D:\all\项目\DSH工作区\`，另注明者除外） |
| --- | --- |
| 官方 R49 800/1280 log | `runs\w5rev26vis_r49_800\run.log`、`runs\w5rev26vis_r49_1280\run.log`；VALUES :535、DIGEST :536、R88 :2240-2242、SUMMARY :2244、META :2866 |
| 独立最终探针 800 log / 1280 log | `work\runs\w5rev26vis_p800b\run.log`（:15-22,169-176,193-207）、`work\runs\w5rev26vis_p1280b\run.log` 同号（:15-16 visible1066x600 offset133,0） |
| 独立探针源码（仓外） | `work\w5-review26-visual-r141\scratchproj\src\Dev\W5Review26VisualProbe.cs` SHA256 `587C972575BE00F1EED334F8C5FCDC4CD79207EC0EAD9545670A4AE8630C0441`；`.tscn` `DA8282…587C`；runner `work\w5-review26-visual-r141\run-scratch.ps1` |
| 真窗截图（800） | `work\runs\w5rev26vis_p800b\w5rev26vis_p800b_trail_{0,6,12}ticks_after_shot.png`（800×600；SHA256 分别 `BF47DD67…1362` / `30E9757D…C7EE` / `636A57E6…488B`） |
| 真窗截图（1280 Wide） | `work\runs\w5rev26vis_p1280b\w5rev26vis_p1280b_trail_{0,6,12}ticks_after_shot.png`（1280×720；SHA256 分别 `5917EFDF…5DFF` / `7C7E453D…F215` / `05662B43…5C08`） |
| 原版 flag 枚举/随机起始/系统移动 | PvZ `PvzpLib\PvzpParticle.h:43-57`；`PvzpLib\PvzpParticle.cpp:357-358`（RANDOM_START_TIME bit6），`:1083-1101`（SystemMove 仅 bit5 clear 时移动粒子）；`Lawn\Projectile.cpp:942-975`（UpdateMotion→AttachmentUpdateAndMove）；`PvzpLib\Attachment.cpp:727-742`（Update 后 SetPosition） |
| 原版 SnowPea 粒子 | `work\pvz_research\asset-pipeline\out\particles\SnowPeaTrail.json:30-34`（flags41, IMAGE_SNOWFLAKES 3 cels）；`SnowPeaPuff.json`；`work\pvz_research\_src\PvZ-Portable\src\Lawn\Plant.cpp:4658-4667`；`Lawn\Projectile.cpp:118-122` |
| 项目断点 | `src\Actors\ParticleEffects.cs:378-393`（Translate 无条件搬粒子）、`:797-803`（bit5 误当 RANDOM_START_TIME）；`src\Level\LevelRuntime.Particles.cs:158-203`（每 tick Translate，:185-188）；`src\Data\GameData\particles.json:28443-28451`（snowpea_trail flags41），`:9554-9563`（puff_shroom_trail flags41）；`src\Data\GameData\actors.json:49-51`（SNOW_PEA trail + offsets），`:756-770`（P_06 fireParticle/offset/rowZSlot） |
| 数据/资产核对 | `particles.json` 的 `snowpea_puff` / `snowpea_trail` 的 emitters 与两 raw decoded JSON 逐项相等；项目 `assets_local\generated\startup_slice\images\particles\SnowPea_{puff,particles}.png` 与 `work\pvz_research\asset-pipeline\en\particles\` 同 SHA256；`SnowFlakes.png` 同 `864E8DDD…1F03` |
| 旧结论索引 | `docs\INDEPENDENT_W5_M1_REVIEW25_VISUAL_R141.md` §0/§3（REVIEW25-VIS-01/02 缺失）；`docs\W5_M1_R88.md` §2–§3（R88 修法/声明） |

**最终判定（第二十六轮视觉 / 坐标 / 宽屏席）：FAIL — R88 对 REVIEW25-VIS-01（SnowPea puff 节点 Center/Z/20tick）与 REVIEW25-VIS-02（SnowPeaTrail 存在/attach/20tick loop/FadeOut）的接入经官方 R49 双窗 138/0 与本席独立双窗复验成立，资产/数据 source-faithful；但发现 2 个新 FAIL：REVIEW26-VIS-01 flags41 的 DONT_FOLLOW 被无视（已有雪晶被拖随弹体，纯状态 2/2 粒子 +10；真窗 relX 反而增大）、REVIEW26-VIS-02 bit5 被误当 RANDOM_START_TIME（真实 SnowPeaTrail flags41 雪晶年龄随机，Updates=19 期望 [16,11,6,1] 实得 [18,11,9]，live3）；两窗逐值同，均属 G3/G6 粒子语义，需修后重跑三席。**