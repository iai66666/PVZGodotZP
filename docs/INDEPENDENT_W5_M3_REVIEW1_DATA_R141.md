# W5-M3 第一轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m3-review1-data`（只读数据 / 交互 / 预览席；未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review1`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`d0e2307ffd1ba25095c8760b3a8aeffcfbf9e50d`
> 开工 `git status --short` 为空；本席只读 production/test/data、未 commit；仓内只新增本文件。仓外证据根=`D:\all\项目\DSH工作区`（下文相对路径默认相对该根）；原版对照=`work\pvz_research\_src\PvZ-Portable\src`。

## 0. 结论（先给 lead）

**FAIL（本席 W5-M3 第一轮数据 / 交互 / 预览范围，首通，HEAD d0e2307）— 新 FAIL = 4 项（3 项数据 + 1 项 G5 交互缺口），需要打回修复后再复审。**

| ID | 严重度 | 一句话 |
| --- | --- | --- |
| **W5-M3-R1-DATA-01** | 高（5-3 首通预览） | `5-3.json` 的 `intro.streetZombies.types` 照抄 5-2 的 5 个类型：**缺 5-3 新僵尸 Z_22 LADDER_ZOMBIE**，却带 5-3 不允许的 Z_05 POLE_VAULTING / Z_03 BUCKETHEAD。fresh 真窗日志显示街景 8 只 actor 全是 Z_01/Z_02，4 个 LADDER 候选（candidateCounts 21:4）被完全丢掉；源版该关必 preview ≥1 只 ladder。 |
| **W5-M3-R1-DATA-02** | 中（新投射物数据） | `actors.json` KERNEL 的 `lobbedRotationStart=-0.879645943`、`lobbedRotationSpeedMin/Max=-0.08/-0.02` 是 CABBAGE/BUTTER 的值。源 `Projectile.cpp:114-117` KERNEL 是 **mRotation=0.0f, mRotationSpeed=RandRangeFloat(-0.2f,-0.08f)**。项目 `LevelRuntime.Host.cs:39-45` 直接使用这两字段。 |
| **W5-M3-R1-DATA-03** | 中（黄油飞行碰撞门） | `actors.json` BUTTER 的 `lobbedMinCollisionZ=-30`；源 `Projectile.cpp:545-561` BUTTER 是 **-32.0f**（CABBAGE/KERNEL 才是 -30）。项目 `BattleProjectiles.cs:724` 用它 gate 碰撞；Z∈(-32,-30] 的碰撞资格与原版不同。 |
| **W5-M3-R1-DATA-04** | 中（G5 新植物×旧僵尸） | `ActorSimulation.cs:1140-1148 ApplyButter` 的互斥门与源 `Zombie.cpp:8524-8563` + `CanBeFrozen 8065-8086`/`CanBeChilled 8039-8063` 不符：**所有 BUNGEE 被一律拒绝**（源只拒绝非 `PHASE_BUNGEE_AT_BOTTOM`），且缺 `POLEVAULTER_IN_VAULT/DOLPHIN/SNORKEL/IMP/BOBSLED_CRASHING/JACK_POPPING/SQUASH/IsBouncingPogo` 相位门、缺 POGO 的 altitude 归零/高地基线、BALLOON 停止螺旋桨、Zombotany head rate=0、清 mRelatedZombieID 关系、UpdateAnimSpeed/StopZombieSound。其中 BUNGEE_AT_BOTTOM 在 5-3 最后一波屋顶天降后可达（WORLD5_SCOPE §2.3：所有 roof 关最后一波 200t 后都有 sky drop BUNGEE）。 |

**fresh 官方探针数字（本席实跑）**：R105W5M3Probe 800×600 **42/0**、1280×720-Wide **42/0**（各 5 PNG）；R93W5M2Probe（5-2）800×600 **136/0**；R49W5M1Probe（5-1 边界）800×600 **144/0**、VALUES **91/0**。这些数字全绿，但 **R105 探针本身把错误街景 types 写成了期望（R105W5M3Probe.cs:126），不检查 KERNEL rotation 与 BUTTER minZ，也没有 ApplyButter 的 BUNGEE/pogo 等交互断言**，所以不构成这 4 项的反证。

一句话证据：`runs\w5r1data_m3_800\run.log:73-74` 明写 `street preview actors=8 ... Z_05x0(c=0),Z_03x0(c=0),Z_21x0(c=0)`、`candidateCounts=[0:41,2:17,21:4]`；`src\Data\GameData\actors.json:196-198,222` 可直接读出错值；原版锚 `Projectile.cpp:104-117,545-561`、`CutScene.cpp:496-591`、`Zombie.cpp:8039-8086,8524-8563`。

## 1. 范围 / 已读 / 只读边界

- 已读：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §2（5-1..5-10 逐关表、种子池、屋顶差异、legacy 核对）、§3.1 KERNEL_PULT/LADDER_ZOMBIE 行、§3.3 系统机制行；`docs\W5_M3_R105.md` 全文；`docs\W5_M2_R104.md` 全文；`INDEPENDENT_W5_M2_REVIEW15/16/17_DATA_R141.md`（结论与复验方法/边界）；`W5_M1_R49..R93.md` 29 份的标题/结论/修法摘要；原版 `CutScene.cpp`、`Plant.cpp`、`Projectile.cpp`、`Zombie.cpp` 的相关函数原文。
- 范围：只验 **5-3 / 5-2 / 5-1 / 本轮 M3 近期改动**；**首通范围**。W5 finished-adventure replay 按 `WORLD5_SCOPE`/R96 **明确 deferred**，不据此 PASS/FAIL。不重扫 4-1 之前与第四大关旧全量，不扩验 5-4..5-10。
- 只读：未改 production/test/data、未 commit；主仓只新增本报告（落盘前 `git status --short` 为空）。构建/日志/PNG 全部在仓外 `runs\`、`work\`、`appdata\`。
- 本席方法/新角度（相对 R105 作者）：① 直接拿 R105 真窗街景日志的候选计数（candidateCounts）按源 `PlaceStreetZombies` 的 count=clamp(floor(c*capacity/total),1,c) 自行重算应有的 preview 组成，发现 Z_22 缺失；② 把 `actors.json` 的新 projectile 字段逐项回对 `ProjectileInitialize`/`UpdateLobMotion` 的按类型 switch（不是只复述作者断言）；③ 把 `ApplyButter` 与 `CanBeFrozen`/`CanBeChilled` 相位门逐项对照（新植物×旧僵尸）；④ 本轮独立 fresh 跑 4 次官方探针（R105 双窗 + R93/R49 800）。

## 2. fresh 官方探针（本席实跑）

| 检查 | 结果 | 证据（相对 `D:\all\项目\DSH工作区`） |
| --- | --- | --- |
| `R105W5M3Probe` 800×600（fresh solution build，exit0） | **42 pass / 0 fail**；5 PNG；20.26s | `runs\w5r1data_m3_800\run.log:513` SUMMARY；669 行；SHA256 `BF7371C3E5A8AFFD9A9F2A531552C109D7DA75671CCAD42E464F63D170F3BBB5`；`:28` `visible=(800,600) position=(0,0)`；`:73-74` street preview 8 / types / candidateCounts |
| `R105W5M3Probe` 1280×720-Wide（`-NoBuild`） | **42 pass / 0 fail**；5 PNG；6.9s | `runs\w5r1data_m3_1280\run.log:513` SUMMARY；673 行；SHA256 `CA2F6FE430C36765CF689530660378109F393AA5206DC5B10FC5E39E8A1A1A4A`；`:28` `WIDESCREEN ... position=(133,0) size=(800,600) visible=(1066,600)`；`:73-74` 同 800 的 8 只街景/0 ladder |
| `R93W5M2Probe`（5-2 + 5-1 边界）800×600，用 locale-neutral `r142-chooser-rerun-r13data.ps1`（`-NoBuild`） | **136 pass / 0 fail**；45.46s | `runs\w5r1data_m2_800b\run.log:3160` SUMMARY；3947 行；SHA256 `03BA2431EA25FA294A857B0CA5BDE2E48BCBB8DC16C61A88054A6370F3375AA3` |
| `R49W5M1Probe`（5-1）800×600（`-NoBuild`） | **144 pass / 0 fail**；VALUES **91/0**（`potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`）；22.04s | `runs\w5r1data_m1_800\run.log:536` VALUES、`:2414` SUMMARY；3083 行；SHA256 `A436F0D15DB3938FF381D67993553DB5B590689B7B420824DF8B114187F0E42F` |

- 说明 1：本轮先按题面 `r142-chooser-rerun.ps1` 跑 R93 800 得 **133/3**（exit0），3 条 FAIL 全是已知 runner 假 FAIL：该脚本额外传 `--locale=en --lang=en`，把 R93 内含的 CN 段强制成英文（`R94 VIS-01 CN ...` 三条，日志 `runs\w5r1data_m2_800\run.log:895,3336-3338`）。按 R13–R17 DATA 同款 `r142-chooser-rerun-r13data.ps1`（仅删去这两条 CLI 覆盖）重跑 → **136/0**（上表）。**非产品 FAIL，不计入**。
- 说明 2：本席只 fresh 跑了 800×600 的 R93/R49；1280 只 fresh 跑了 R105。R93/R49 1280 本轮未重跑（不把作者/上一轮的 1280 数字当本席新证据）。
- 说明 3：未跑 Core / golden / selftest / validate-data / capability / gates（本轮只做只读审计 + 官方探针；未取得新的全量门禁结果）。

## 3. 5-3 数据核对（PASS 的部分，逐项来自 5-3.json + fresh 日志）

以下字段经数据直读 + fresh R105 双窗日志一致，**未发现问题**：

- v3：`schemaVersion=3`、`capabilities.levelScene=true`、`index=43`、`area=5`、`sub=3`、`terrain={kind:roof,rows:5,playableRows:[0,1,2,3,4]}`；路由只把 5-1/5-2/5-3 列为 implemented（5-4..5-9 仍 v2 pending，5-10 cap=false）；官方 fresh `R105` `:128` PASS。
- chooser：`seedBank.mode=chooser capacity=10 required=6`，`pool` 长 **35**；`pool == 5-2 pool(34) + [KERNEL_PULT]` 逐项相等（末四项 `[MAGNET_SHROOM,CABBAGE_PULT,FLOWER_POT,KERNEL_PULT]`），**不含 COFFEE_BEAN**；fresh 日志 `:63,165,170` 真 pointer 选 6 卡含 KERNEL_PULT cost100。
- `allowedZombies = [ZOMBIE, CONEHEAD_ZOMBIE, LADDER_ZOMBIE]`（`5-3.json:68-71`）；20 波、`flagWaves=[9,19]`、`firstCountdown=1800`、`firstCountdownReplay=1800`；`introZombie` 只在 budgets index 10/19 为 LADDER_ZOMBIE（`5-3.json:241,369`），wave10 forced=[LADDER_ZOMBIE]，wave19 forced 7 normal+FLAG+LADDER、missing=[CONEHEAD_ZOMBIE]、spendBudget3；budgets 其余 key（base/flag 公式、plainNormals 等）与 legacy/scope §2.4(b) 的已核骨架一致（本轮只读，未重算全部 20 波算术）。
- reward：`seeds=[COFFEE_BEAN]`（`5-3.json:510`）、`nextLevel=5-4`；COFFEE_BEAN 仍 dataOnly、不进本关 pool。
- intro：`durationTicks=8380`（`:411`）、camera 5 keyframes（最后 tick6000 x0）、`houseLabel.textKey=PLAYERS_ROOF`、`streetZombies.capacity=10`、`music.track=chooseyourseeds`、无 `dave`；`readySetPlant.durationTicks=1830`、`lawn.mowerEntryTicks=550`、`background5.jpg`、`backgroundOffsetX=-220`、`presentation.seedBankSlots=6`；正片 `music=grazetheroof`、`loopOffsetSeconds=3.999637188208617`；官方 fresh `:126` PASS（**但 streetZombies.types 的断言本身写错，见 F1**）。
- 5-3 真窗：15 个预置 FLOWER_POT 仅 cols0..2 × rows0..4，maxX200；6 卡含 KERNEL_PULT cost100；Battle 20 waves/15 pots/music grazetheroof；官方 fresh `:227-229`。
- P35 数据（除 F2/F3 投掷字段外）：implemented health300、shoot anim_shooting 24..57（34f）rate35 counter30、primary origin(19,-37)、secondary origin(12,-56)、shooter launchRate300 jitter15 attackOffsetX60 attackWidth800 flags13 secondaryProjectile BUTTER butterRollModulus4；素材 `Cornpult_kernal.png`/`Cornpult_butter.png` 存在。Z22 数据：implemented body500、armor shieldHealth500 shieldType3、components 顺序 [health,armor,ladder,walker]、`Zombie_ladder` reanim（anim_idle/anim_ladderwalk/anim_laddereat/anim_death/anim_walk/anim_eat/anim_placeladder 12f）、walk anim_walk 47f、ladderTarget 只 WALL_NUT/TALL_NUT/PUMPKIN（数据 marker）、melee attackLeft10/attackWidth50/bodyLeft36/bodyWidth42。`anim_ladderwalk(25..71)` 与 `anim_walk(132..178)` 的 `_ground` 关键帧逐点同型（偏移107帧），LadderComponent 复用 walk 的 groundX 无数据偏差。

## 4. 新 FAIL 详述

### 4.1 W5-M3-R1-DATA-01（高，5-3 首通 intro 街景预览）— `5-3.json intro.streetZombies.types` 抄了 5-2，LADDER_ZOMBIE 永远不进预览

- **数据**：`src\Data\Levels\5-3.json:437-445` 的 `streetZombies.types = ["Z_01","Z_02","Z_05","Z_03","Z_21"]`，与 5-2 的 `types` 完全相同（我逐项比较 `5-2.json` 与 `5-3.json` 这一数组，完全相同）。
- **原版**：`CutScene.cpp:496-591 PlaceStreetZombies()` 是扫描 **实际 mZombiesInWave** 的每种类型计数，再在 `:583-588` 对每种 `count*capacity/total` 取 `clamp(...,1,count)` 放置；不是用 allowed 矩阵循环。5-3 allowed（源矩阵/范围 §2.1）只有 NORMAL/CONE/LADDER，5-3 `budgets` 的 forcedZombies 只含 ZOMBIE/CONEHEAD_ZOMBIE/LADDER_ZOMBIE/FLAG，LADDER 在 wave10/19 由 intro 强制（scope §2.0 intro 规则）。所以 5-3 的真实波表候选类型只有 Z_01、Z_02、Z_22（flag 排除）。
- **项目执行**：`src\Data\StreetPreviewInterpreter.cs:90-188` 的 multi-type 路径**只对 data.types 里的 identifier 逐个建 entry**（`:103-109` sort by TypeIndex，`:138-171` 由 candidate count 算 entryCount；candidateCount=0 → `entryCount=0`），所以 types 缺 Z_22 时，即使 composed wave plan 有 4 只 LADDER 候选也不会生成任何 ladder preview。
- **fresh 真窗证据（800 与 1280 同值）**：`runs\w5r1data_m3_800\run.log:73-74`（1280 `:73-74` 同）
  - `LEVEL street preview actors=8 type=Z_01 types=[Z_01x6(c=41),Z_02x2(c=17),Z_05x0(c=0),Z_03x0(c=0),Z_21x0(c=0)] ...`
  - `LEVEL street preview layout seed=20261277 count=8 source=waves candidates=58/62 candidateCounts=[0:41,2:17,21:4] ...`
  - 即 **candidateCounts 21:4 真实存在 4 个 LADDER 候选，但被 types 遗漏；同时 types 里 Z_05/Z_03/Z_21 的 candidate 0 永不显示（纯 5-2 抄写残留）**。
- **应有的值（源公式）**：total=62，capacity=10 → Z_01: min(41,max(1,floor(41*10/62)=6))=6；Z_02: floor(170/62)=2→2；Z_22: floor(40/62)=0→clamp 1 → **至少 1 只 ladder preview，总数 9（不是 8）**。
- **为何 42/0 没抓到**：`src\Dev\R105W5M3Probe.cs:126` 把 `street53.Types.SequenceEqual(new[] { "Z_01", "Z_02", "Z_05", "Z_03", "Z_21" })` 当作 PASS 条件（把 bug 写成了期望），且未检查 preview actor 集合包含 Z_22。
- **影响**：5-3 首通 intro 街景预览永远看不到本关首个新僵尸 LADDER_ZOMBIE；与 G4「每关预览僵尸来自该关真实 allowedZombies/原始出怪表、数量/种类/比例对」直接冲突。
- **建议修法**：`types` 改为 `["Z_01","Z_02","Z_22"]`（TypeIndex 升序 0,2,21；源 `:572-590` 升序）；R105/R129 预览断言改为 types==该关 allowed actor ids 且 preview 集合必须含 Z_22，并断言 city 候选数/放置数与源公式一致。

### 4.2 W5-M3-R1-DATA-02（中，新投射物 KERNEL 旋转数据）— 套用了 CABBAGE/BUTTER 的旋转常量与转速范围

- **数据**：`src\Data\GameData\actors.json:186-211` KERNEL 条目，`:196 lobbedRotationStart: -0.879645943`、`:197 SpeedMin -0.08`、`:198 SpeedMax -0.02`。同文件 `:224-226` BUTTER 的这三个值也是 -0.879645943/-0.08/-0.02（**BUTTER 这组是对的**）。
- **原版**：`Projectile.cpp:102-117 ProjectileInitialize` switch：
  - `:104-108 CABBAGE/BUTTER: mRotation=-7*PI/25 (=-0.8796459), mRotationSpeed=RandRangeFloat(-0.08f,-0.02f)`
  - `:114-117 KERNEL: mRotation=0.0f, mRotationSpeed=RandRangeFloat(-0.2f,-0.08f)`
- **项目使用点**：`src\Level\LevelRuntime.Host.cs:39-45`（Lobbed：`rotationStart = definition.LobbedRotationStart`，`rotation = lo + (float)_rng.NextFloatRange(hi - lo)`）→ `BattleProjectile.Create(... rotationStart)`；所以错误直接进入真窗绘制角度与每 tick 转速。
- **影响**：玉米粒出生即被画成 -50.4°（应为 0°），转速 [-.08,-.02]（应 [-.2,-.08]），每 tick 视觉旋转与原版不符；RNG 仍只消耗 1 个 31-bit draw，所以不造成序列位移，是数值/表现 bug（不会表现为其它数据错位）。
- **建议修法**：KERNEL 条目改为 `lobbedRotationStart: 0`、`lobbedRotationSpeedMin: -0.2`、`lobbedRotationSpeedMax: -0.08`；BUTTER 保持现值；R105 加 rotation 三字段的按类型断言。

### 4.3 W5-M3-R1-DATA-03（中，BUTTER 的 lobbed 碰撞下限）— `lobbedMinCollisionZ` 写成 -30，源为 -32

- **数据**：`src\Data\GameData\actors.json:222` BUTTER `lobbedMinCollisionZ: -30`。KERNEL `:194` -30 正确（CABBAGE/KERNEL 是 -30）。
- **原版**：`Projectile.cpp:538-575 UpdateLobMotion`：`if (mProjectileAge > 20) { if (isRising) return; ... if (mProjectileType == PROJECTILE_BUTTER) aMinCollisionZ = -32.0f; else if ... BASKETBALL 60; MELON/WINTERMELON -35; CABBAGE/KERNEL -30; COBBIG -60; ... if (mPosZ <= aMinCollisionZ) return; }`（`:546-549` 明确 BUTTER=-32.0f，`:558-561` CABBAGE/KERNEL=-30）。
- **项目使用点**：`src\Actors\BattleProjectiles.cs:724`（`!(AgeTicks > 20 && (VelocityZ < 0f || PreSlopeZ <= Definition.LobbedMinCollisionZ))` gating）→ `Definition.LobbedMinCollisionZ` 直接参与黄油碰撞/落地判断。
- **影响**：黄油在 age>20 且非上升段、`mPosZ ∈ (-32, -30]` 时，源版已允许 `FindCollisionTarget/FindCollisionTargetPlant` 与 `hitGround`，项目仍 return；会改变黄油在该高度窗口内对僵尸/植物/落地的命中时机（2px Z 差），属玩法时序差异（对任何有装甲/多血的僵尸，可能提前或推迟一次命中 tick，并影响后续 RNG/击杀顺序）。
- **建议修法**：BUTTER 的 `lobbedMinCollisionZ` 改 `-32`，KERNEL 保持 `-30`；R105 的 `:131` 只断言 `kdef.LobbedMinCollisionZ == -30f`，应补 `bdef.LobbedMinCollisionZ == -32f`（当前该断言对 BUTTER minZ 完全没覆盖）。

### 4.4 W5-M3-R1-DATA-04（中，G5 新植物 KERNEL_PULT × 旧僵尸）— `ApplyButter` 的 `CanBeFrozen` 门不完整、BUNGEE_AT_BOTTOM 被误拒

- **项目**：`src\Actors\ActorSimulation.cs:1140-1148`：
  - `if (actor is null || !actor.IsZombie || !actor.IsAlive || actor.HeadDropped || actor.Flying || actor.IsBobsledTeamWithSled || actor.IsTangleKelpTarget || actor.IsBossZombie || actor.IsCatapultZombie || actor.Definition.HasComponent("bungee")) return false;`
  - 然后仅 `actor.ButteredCounter = 400; return true;`
- **原版** `Zombie.cpp:8524-8563`：先 `if (!mHasHead || !CanBeFrozen()) return;`，再 `ZAMBONI/BOSS/IsTangleKelpTarget()/IsBobsledTeamWithSled()/IsFlying()` 拒绝（BOSS/ZAMBONI 也已被 CanBeChilled 阻止）；`CanBeFrozen()` `:8065-8086` 额外按相位拒绝 `PHASE_POLEVAULTER_IN_VAULT`、`DOLPHIN_INTO_POOL/IN_JUMP`、`SNORKEL_INTO_POOL`、`IMP_GETTING_THROWN/LANDING`、`BOBSLED_CRASHING`、`JACK_IN_THE_BOX_POPPING`、`SQUASH_RISING/FALLING/DONE_FALLING`、`IsBouncingPogo()`；`:8085` `return mZombieType != ZOMBIE_BUNGEE || mZombiePhase == PHASE_BUNGEE_AT_BOTTOM;`。`CanBeChilled()` `:8039-8063` 也拒绝 DIGGER 隧道相位等、并允许特定 BOSS head 相位（但 ApplyButter 后置仍拒 BOSS，所以最终 BOSS 全拒——这点项目结论对）。
- **原版成功应用后的额外行为（项目全缺）**：`:8533-8538` 清除 `mRelatedZombieID` 双向关系（被 bungee 吊着的 related zombie 会解绑）；`:8540-8547` POGO：`mAltitude=0.0f`（若 high ground 加 HIGH_GROUND_HEIGHT）；`:8548-8551` BALLOON：`BalloonPropellerHatSpin(false)`；`:8552-8559` Zombotany：special head reanim rate=0；`:8561-8562` `UpdateAnimSpeed(); StopZombieSound();`（后两项含音频）。
- **可达性（5-3 内）**：5-3 的 allowed 只有 NORMAL/CONE/LADDER，POGO/POLEVAULT 等不在 5-3 的常规波表（**但 5-3 街景预览现在错误地含 Z_05，见 F1**）；**BUNGEE 是可达的**：`WORLD5_SCOPE §2.3`（`:87-88`）「所有 roof 关最后一波后 200 tick 都会出现 BUNGEE（即使 allowed 没写）」，`SpawnZombiesFromSky` 先 Add BUNGEE 再吊被吊者；源 BUNGEE 在 `PHASE_BUNGEE_AT_BOTTOM` 时 `CanBeFrozen()` 为 true，黄油命中后应设 400 并被 Immobilizied 定住，项目在 `:1144` 一律拒（`HasComponent("bungee")` 与相位无关）。5-4 起 POGO 也可达（scope 表），届时 POGO altitude 归零缺失也会成为实际差异。
- **G5 判定**：FIDELITY_GATES G5「新植物必须查它和全部已实现植物/僵尸的互动；只自测新内容不算完成」+「新内容肯定有错」：P35 KERNEL_PULT 是新植物，本席未在 R105 探针/Core 中看到上述互动的任何断言（R105 只测普通 Z_01 的 butter 命中+400t，未测 bungee/POGO/PoleVault 等）。因此列为 G5 **新 FAIL**（不是既有旧关债务）。若 lead 裁定 G5 仅对 5-3 可达类型要求，则 **BUNGEE_AT_BOTTOM 拒绝**这一条仍在 5-3 首通内可达，至少这一子项应算 FAIL；其余为 M3 新植物与后续关卡（5-4 POGO 等）前必须补齐的 G5 缺口。
- **建议修法**：把 `ApplyButter` 改为 source 同构的 `CanBeFrozen`（按 phase 布尔，数据/组件字段驱动，别按 level id）；BUNGEE 用现有 BungeeComponent phase 判 `AT_BOTTOM` 才允许；补 POGO altitude 归零/高地基线、BALLOON propeller、relatedZombie 清绑、UpdateAnimSpeed/声音状态；补 Core/R105 对 Z_21（bottom）、Z_05（vaulting 中）、Z_19 POGO、Z_17 BALLOON、Z_18 DIGGER、Z_16 JACK_POPPING 等的拒绝/接受矩阵断言。

## 5. OBS / 证据限度（不计入新 FAIL，但不能当 PASS 引用）

1. **R93 探针在 M3 commit 被放宽（test-only）**：`src\Dev\R93W5M2Probe.cs:729` 原 R104 断言 `firstUiTlN == 6500 && firstUiEffN == 4000 && firstUiAgeN == 0` 被改为 `firstUiTlN >= 6500 && firstUiEffN >= 4000 && firstUiAgeN == clamp((firstUiEffN-4000)/10,0,24)`；理由见 W5_M3_R105 注「避免 OS 调度跳 6500→6510 的假 FAIL」。本轮 fresh 实跑该行实际仍是 `tl=6500 eff=4000 clock=655 ui=SlidingIn age=0 offY=516.00` → 产品行为暂时没问题；但**断言比 R104 弱**（少了「首个可见 UI 恰在 6500/age0」的强 pin），若以后回归成 6501+ 或 age>0 不会被这条抓到。建议保留原强 pin 或新增独立「确定性夹具」断言，别与自然帧调度混在一起。
2. **R105 的“origin=(59,473)/(52,454)”是探针推导值，不是真子弹 spawn 坐标**：`R105W5M3Probe.cs:182,192` 用 `kernelState.X + 19 / Y - 37` 与 `X + 12 / Y - 56` 计算并打印，没有从 `SpawnLobbedProjectileRequest`/`BattleProjectile` 读实际出生点。而本次 P35 种在 (0,4) 预置 FLOWER_POT 上（fresh 日志 `:228-232`），`ActorSimulation.ReleaseShot` `:1546-1550` 会调用 `AdjustPlantFireOriginY` 加花盆 −5（`:1523-1528`），静态推算真 spawn 应为 **(59,468) 与 (52,449)**（Y=510 时）。本席未实测 spawn 坐标，只指出 R105 报告 §4.2 的数值不能当作「带花盆枪口已验证」；探针应断言真实 spawn request 的 y 并加 pot −5。
3. **R105 的 42/0 不能反证 F1–F4**：F1 的错误 types 已被 `R105W5M3Probe.cs:126` 写成期望；F2/F3 没断言（`:131` 只查 KERNEL `-30`，未查 BUTTER `-32`，未查 rotation）；F4 完全无 bungee/pogo 矩阵断言。
4. 本轮未测 1280 的 R93/R49；未跑 Core/golden/selftest/validate-data/capability/gates；未听音；未做自然整关通关/奖励；未测 5-4..5-10。以上均不作 PASS 依据。
5. 5-3 的 legacy budgets 我读了全部 20 个结构并核对 intro/flag 关键锚；未重新逐波算 base/flag 算术（scope §2.4(b) 已核过，且本 commit 除 v3/intro/music 等字段外未改 budgets）。

## 6. 复现命令 / 证据索引（相对 `D:\all\项目\DSH工作区`）

```powershell
# fresh R105 800/1280 (M3)
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r1data_m3_800  -Locale en -Resolution 800x600  -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r1data_m3_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 600
# fresh R93 5-2 boundary (locale-neutral → 136/0; 默认 runner 会因 CN 段假 FAIL 133/3，已知)
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r1data_m2_800b -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
# fresh R49 5-1 boundary
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r1data_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
```

| 关键证据 | 值 |
| --- | --- |
| R105 800 日志 | `runs\w5r1data_m3_800\run.log:73-74`（F1 街景 8/0 ladder + candidateCounts 21:4）、`:513` SUMMARY 42/0；SHA256 `BF7371C3…70F3BBB5`；669 行；5 PNG |
| R105 1280 日志 | `runs\w5r1data_m3_1280\run.log:73-74` 同 F1；`:513` SUMMARY 42/0；SHA256 `CA2F6FE4…A1A1A4A`；673 行；5 PNG |
| R93 800 日志 | `runs\w5r1data_m2_800b\run.log:3160` SUMMARY 136/0；SHA256 `03BA2431…F3375AA3`；3947 行；`:729` 放宽 pin 的实际样本 tl6500 eff4000 age0 |
| R49 800 日志 | `runs\w5r1data_m1_800\run.log:536` VALUES 91/0、`:2414` SUMMARY 144/0；SHA256 `A436F0D1…F0E42F`；3083 行 |
| F1 数据/代码锚 | `src\Data\Levels\5-3.json:437-445`；`src\Data\Levels\5-2.json` 同 types；`src\Data\StreetPreviewInterpreter.cs:90-188`；`src\Dev\R105W5M3Probe.cs:126`；源 `CutScene.cpp:496-591`、`Board.cpp` mZombiesInWave 组成；`docs\WORLD5_SCOPE.md:49-58,68-79,87-88` |
| F2 数据/代码锚 | `src\Data\GameData\actors.json:186-211`（KERNEL，`:196-198`）；`src\Level\LevelRuntime.Host.cs:39-45`；源 `Projectile.cpp:102-117`；`src\Actors\ActorDefinitions.cs:2347-2350` |
| F3 数据/代码锚 | `src\Data\GameData\actors.json:214-233`（BUTTER，`:222`）；`src\Actors\BattleProjectiles.cs:724`；源 `Projectile.cpp:538-575`（`:546-549,558-561`）；`src\Dev\R105W5M3Probe.cs:131`（未查 BUTTER minZ） |
| F4 代码锚 | `src\Actors\ActorSimulation.cs:1140-1148`；`src\Level\LevelRuntime.Update.cs:506`；源 `Zombie.cpp:8039-8086,8524-8563`；`docs\WORLD5_SCOPE.md:87-88`（所有 roof 关 sky drop BUNGEE） |

**最终判定：W5-M3 第一轮数据 / 交互 / 预览席，审定 HEAD d0e2307，首通范围：FAIL — 新 FAIL 4 项（W5-M3-R1-DATA-01..04），打回修复后重新三遍独立验证。** 主仓只新增本报告，未改 production/test/data、未 commit。
