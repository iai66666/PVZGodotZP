# W4 独立验证报告 —— 席位 3【完整性 / 交互 / 数据 / 预览】

> 代理：`w4-review-data`（fresh、只读；未改 production/test、未 commit；本文件是唯一新增）
> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`
> 受审快照：`D:\all\项目\PVZGodotZP`，`HEAD=752aec645285b43ed0fbce39aaf17be6a93d47b5`（=3bdcc78 + 集成门禁报告 + R132LittleTrouble 期望 13→14）。开始与写报告前 `git status --porcelain` 仅本报告。
> 时间：2026-12-24 00:06–00:2x +08:00。

## 0. 结论（先给 lead）

**不通过。** 独立复算/复跑的大部分数据门禁是绿的，但发现 **1 个此前测试未覆盖、可复现的新 FAIL**：**裂荚射手（SPLIT_PEA）的后向豆（`BACK_PEA`）经过 Torchwood 不会转换**；原版 `Plant::UpdateTorchwood` 对所有 `PROJECTILE_PEA`（含 `MOTION_BACKWARDS`）都转换。已在 `D:\all\项目\DSH工作区\work\rvdata-harness` 的 752aec6 源码副本里写了一次性真窗探针复现：同 tick 前向豆正常变 `FIRE_PEA`（对照绿），后向 `BACK_PEA` 穿过左侧 Torchwood 攻击带（x 330..360）仍保持 `BACK_PEA`，直到打到僵尸。

另有多项**实现者已诚实登记、但不能算通过**的缺口（4-10 Yeti 重玩未接运行时、4-10 未做整关 E2E、4-5 RAKE 无美术/时序为近似、Digger 隧道粒子不跟随、4-10 雨 splash/circle 未实现等）；详见 §5。能力表里还有过期文字。**“capability report current / Core 全过 / probe 全绿”并未覆盖上列内容。**

我独立跑过的门禁结果（全部本机实跑，日志见 §8）：
- build 0 warn / 0 error；`dotnet test` **1804 passed / 0 failed**；`capability --check` exit0；CoordinateGate 185 files PASS；LevelIdGate 166 files PASS；validate-data `levels=50 … crossIssues=0`；1-1 selftest **239/0**；save golden **30/0**。
- W4 关卡探针 4-1..4-10 在 800x600 与 1280x720(-Wide) 共 20 次 **exit0 / fail=0**；7 个 W4 角色探针双窗 14 次 fail=0；Audio 67/0；Taco E2E 34/0；旧探针 R132LT 65/0、R140 12/0、R115 7/0、R132KeyReward 58/0、R137 wide 61/0、R127 189/0（详见 §7）。

## 1. 核对范围与方法

- 完整读了 `docs/FIDELITY_GATES.md`（§0–§7）、`docs/USER_BUG_LEDGER_W1_W3.md`（V0–V9 全部）、`docs/W4_INTEGRATION_GATES_R141.md`、`docs/W4_LEVEL41..49,410_R141.md`、`docs/POGO_MAGNET_R141.md`、`PUMPKIN_R141.md`、`BLOWER_BALLOON_R141.md`、`CACTUS_R141.md`、`SPLITSTAR_DIGGER_R141.md`、`VASEBREAKER_R141.md`、`AUDIO_W4_R141.md`、`FOG_R141.md`、`TACO_REWARD_R141.md`、`STREET_DUCKY_R141.md`、`docs/R140_POOL_CONVEYOR.md`、`docs/WORLD4_EVIDENCE_RESOLUTION.md` 关键 §、`docs/CURRENT_CAPABILITIES.md`。
- 原版参照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（PvZ-Portable = community reimplementation，非 exe 反编译；[O]=1.0.0.1051 证据仅引用实现者已有记录，本轮未新做）。
- 只读边界：未改工作区 production/test；所有临时探针/日志均在 DSH 工作区 `work\rvdata-*` / `runs\rvdata_*`（一次性 harness 是 `work\rvdata-harness`，assets_local 用 junction 指向项目，未写产品目录）。

## 2. 数据完整性（独立机械核对，不是复述报告）

### 2.1 全 50 关 / 路由
- 50 个 level 文件都满足 id==area-sub、index==1..50、area/sub 一致（脚本核对 0 issue）。分布：**schema3 + levelScene=true ×40**（1-1..4-10），**schema2 无 capabilities ×9**（5-1..5-9），**schema3 + levelScene=false ×1**（5-10）。与 `CURRENT_CAPABILITIES.md:19-24` 的 40/10、v2×9/v3×41 一致。
- 4-5 数据：`terrain night rows5`、`startingSun=0`、`seedBank.mode=locked capacity=1 CHERRY_BOMB`、`minigameMode=scary_potter`、`hammerAnimation=anim_open_pot`、3 stage pots 15/20/25（`4-5.json:25,36,40`）；4-10：`seedBank.mode=conveyor`、`firstCountdown=200`、`fog.enabled=false`、`stormyNight.enabled=true`、`capacity=18`、`types` 含 Z_20（`4-10.json:29,45,422-424,565`）、reward Cabbage、next 5-1、无 finishesAdventure。

### 2.2 允许表 / 波数（source→data 全量 diff）
- 机械解析 `Challenge.h:263-269 gZombieWaves` 与 `gZombieAllowedLevels`（:271…），按 data index i ↔ source index i−1 对比。**4-1..4-10 的 allowedZombies 与波数 0 差异**（FLAG 生成型除外）。例：4-3 allowed=NORMAL/CONE/BALLOON，10 waves；4-7 含 BUCKET/JACK/DIGGER，20；4-10 allowed 7 类，20 waves。
- 旧 1-1..3-10 不在本轮重点；schema 允许表 diff 有 7 处旧设计差异（2-5 Whack 专用表/8 waves；2-8..2-10 缺 BACKUP_DANCER；5-8..5-10 未迁移的 GARGANTUAR/IMP），均不是 W4 引入；5-x 不可路由。未把它们算通过。

### 2.3 逐波 budgets 独立复算（本轮新方法）
按 `Board.cpp:600-797` 的首轮公式自己写了一遍：base=wave/3+1；flag plain=min(points,8)、int(points*2.5)−plain−1；4-10 ×3；intro 按 startingLevel 表（31 JACK、33 BALLOON、36 DIGGER、38 POGO），BALLOON/DIGGER 只在 index6 或末波，其余在 n/2 或末波；末波按 enum 顺序补 missing；扣分值取 `Zombie.cpp:84-103 gZombieDefs`。对 `waves.points.budgets` 的 **index/isFlag/basePoints/plainNormals/pointsAfterFlag/pointMultiplier/pointsAfterMultiplier/introZombie/forcedZombies/missingZombies/pointsAfterMissing/spendBudget** 全字段对比：

| 关 | budgets | 差异字段数 |
|---|---:|---:|
| 4-1 | 10 | 0 |
| 4-2 | 20 | 0 |
| 4-3 | 10 | 0 |
| 4-4 | 20 | 0 |
| 4-5（carrier） | 20 | 0 |
| 4-6 | 10 | 0 |
| 4-7 | 20 | 0 |
| 4-8 | 10 | 0 |
| 4-9 | 20 | 0 |
| 4-10 | 20 | 0 |

→ 4-3 w6 BALLOON、4-6 w6 DIGGER 的修正已在；4-10 首轮 w10/w19 无 Yeti（spend 12/8）且 w19 missing 6 类按序；4-5 的 20 波仅作 RNG 前置的 carrier 与源公式一致。**没有发现 W4 预算数据错误。**

### 2.4 选卡池 / 奖励 / 链
- 按 `LawnApp.cpp:2242-2272`（GetAwardSeedForLevel/GetSeedsAvailable）推得 4-1..4-4/4-6..4-9 的 chooser 池应是前 25/26/27/28/29/30/31/32 个 seed 的**前缀顺序**。实际 `seedBank.chooser.pool` 逐项相等（0 diff）、required 均 6；不含当关奖励。4-5 无 chooser（locked 1 张隐藏樱桃）；4-10 无 chooser（conveyor 10）。
- 全链 reward：`4-1 PLANTERN → 4-2 CACTUS → 4-3 BLOVER → 4-4 taco → 4-5 SPLIT_PEA → 4-6 STARFRUIT → 4-7 PUMPKIN → 4-8 MAGNET_SHROOM → 4-9 note4（noteTextTexture ZombieNote4.png 等全字段）→ 4-10 seed CABBAGE_PULT → next 5-1`。所有 nextLevel 存在。**数据层**无断链。
- 4-10 conveyor 8 池（LILY_PAD25+ramp0..18→1、SEA_SHROOM10、MAGNET5、BLOVER5、CACTUS15、STARFRUIT25、SPLIT_PEA5、PUMPKIN10）与 `Challenge.cpp:1465-1484` 的 mLevel==40 分支逐值一致；首卡 200 与 `Challenge.cpp:233-238` 的 Stormy 分支一致（不是 IsStormyNightLevel 那条 5 池 30/10/20/15/25 的 challenge 分支，别误读）。
- 现有 50 关 validator/数据门禁通过；validate-data 实际输出 plants=49 zombies=33 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0。

## 3. 真实预览（从独立复跑的 run.log 取值）

独立双窗复跑后从 `runs/rvdata_lvl*_43/run.log` 的 LEVEL street preview actors= / street preview layout 取：

| 关 | preview 数 | 候选 total | 实际 mix（含 forced Ducky） |
|---|---:|---:|---|
| 4-1 | 10 | 19 | Z_01×6, Z_02×2, Z_11×1, Z_16×1 |
| 4-2 | 11 | 60 | Z_01×5, Z_02×3, Z_08×1, Z_11×1, Z_16×1 |
| 4-3 | 10 | 20 | Z_01×6, Z_02×2, Z_11×1, Z_17×1 |
| 4-4 | 10 | 60 | Z_01×5, Z_02×2, Z_11×1, Z_15×1, Z_17×1 |
| 4-5 | 9 | 162 | Z_01×6, Z_02×3（night 无 pool → 无 Ducky） |
| 4-6 | 10 | 17 | Z_01×5, Z_02×3, Z_11×1, Z_18×1 |
| 4-7 | 11 | 52 | Z_01×5, Z_02×2, Z_03×1, Z_11×1, Z_16×1, Z_18×1 |
| 4-8 | 10 | 19 | Z_01×6, Z_02×2, Z_11×1, Z_19×1 |
| 4-9 | 11 | 57 | Z_01×5, Z_02×2, Z_03×1, Z_11×1, Z_17×1, Z_19×1 |
| 4-10 | 18 | 122 | Z_01×7, Z_02×4, Z_03×2, Z_11×1, Z_16×1, Z_17×1, Z_18×1, Z_19×1, **Z_20×0** |

- 用 `StreetPreviewInterpreter.cs:131-151` 的公式手算 4-10：c=54/29/16/5/6/7/5 → floor(c*18/122) 并 min1 → 7+4+2+1+1+1+1=17，+forced Z_11=18；与实跑一致。4-1/4-2 同公式复核也一致。
- 每个 pool 关（4-1..4-4,4-6..4-10）都有 `Z_11×1 DUCKY_TUBE`、CandidateCount=0 但 Count=1；4-5 没有。4-10 capacity 18 且首轮 Z_20 只以 candidate0 的 entry 出现（实际 0 只）；**首轮 4-10 无 Yeti**。
- 预览数/种类在 seed=20261213 两个分辨率与旧 w4int 日志相同；没有用第二个 seed 定点。新方法只到公式手算+双窗实跑，未做多 seed 的 RNG 对照（列为未验）。

## 4. 新 FAIL：SPLIT_PEA 后向豆不被 Torchwood 转换（可复现）

### 4.1 原版证据（[S]）
- `Plant.cpp:1378-1403 UpdateTorchwood`：同 row、mProjectileType==PROJECTILE_PEA || PROJECTILE_SNOWPEA、矩形 overlap≥10 → 转换为 FIREBALL/PEA。**没有 motion 条件；PeaAboutToHitTorchwood 的 MOTION_STRAIGHT 仅是另一处碰撞跳过，不是转换。**
- `Plant.cpp:4744-4747` 的 SPLIT_PEA WEAPON_SECONDARY 只是把普通 PEA 的 mMotionType=MOTION_BACKWARDS（mProjectileType 仍 PROJECTILE_PEA）；`Projectile.cpp:644-647` 每 tick x−3.33。
- `Projectile.cpp:1199-1221 ConvertToFireball`：backwards 还要 OverrideScale(-1,1) 且 offsetX −25→+55（:1211-1215）。

### 4.2 我们的代码（为什么挂）
- `src/Actors/BattleProjectiles.cs:71`：ProjectileId = definition.Id。
- `src/Data/GameData/actors.json:139-152`：BACK_PEA family=pea, motion=backwards, id=BACK_PEA。`actors.json:2731-2741`：Torchwood 参数 peaProjectile=PEA、snowPeaProjectile=SNOW_PEA、fireProjectile=FIRE_PEA。
- `src/Level/LevelRuntime.World3R118.cs:61-76`：isSnow = ProjectileId==snowId、isPea = ProjectileId==peaId；if (!isSnow && !isPea) continue;。**BACK_PEA 与 PEA 不相等 → 永远 continue**。CanConvertAtTorchwood=true（继承 PeaProjectile，BattleProjectiles.cs:267；BackwardsPea :425-435）救不了它。
- `BattleProjectiles.cs:200-201` 的 BackwardsFirePea 转换分支与 `:437-452` 的 BackwardsFirePeaProjectile 现为**无调用者的死路**；全 tests 搜不到 BackwardsFirePea 引用。`BattleProjectiles.cs:437-440` 的注释说“ConvertTo retains backwards”，但门禁在 :74 已把它挡住。
- 视觉侧还有同根残留：`src/Level/LevelScene.World3R118.cs:31-33` 注释自认 backwards 的 mirror+80 “not used by PEA”，`:71-72` 始终用 FireReanimOffsetX=-25，未做 -1,1 翻转或 +80 偏移。即便修了转换判断，后向火豆的 fire reanim 仍会画错位置/方向。

### 4.3 真窗复现（新探针，仅在工作区副本）
- 位置：`D:\all\项目\DSH工作区\work\rvdata-harness`（752aec6 src 的副本；assets_local junction）。一次性 src/Dev/RVBackPeaTorchwoodProbe.cs/.tscn 未进主仓。
- 场景：真 800x600、4-1、真实 LevelScene/LevelRuntime/ActorSceneBridge；清场后 bridge.Spawn：P_29 (x=360,y=165,row1)、P_23 ×2（x=280 左、x=520 右）、Z_01 front x=640 / back x=40；sp.AttackCooldown=1; Step()。
- 关键 log（`work\rvdata-harness-run\probe.log`）：`145` 行 data BACK_PEA.Id=BACK_PEA family=Pea motion=Backwards; torchwood.peaProjectile=PEA；`170` 行 tick30 [PEA:Straight:-:444.91, BACK_PEA:Backwards:-:310.29]；`173` 行 tick60 [FIRE_PEA:Straight:FIRE:544.81, BACK_PEA:Backwards:-:210.39]；`181` 行 PASS CONTROL: front PEA converted … tick=60；`182` 行 FAIL BUG: back … backConverted=False；`183` 行 SUMMARY pass=3 fail=1 frontConverted=True backConverted=False backPeaSeen=True firstBackTick=24。
- 数值：后向豆在 t=24 位于 ~330.27（rect left=315.27、right=370.27 vs attack 330..360，overlap 30≥10），t=24..33 一直与左侧 Torchwood 重叠却全是 BACK_PEA；至 t≈90 命中后向 Z_01，从未 fire。前向 PEA 在 t=60 变 FIRE_PEA，证 Torchwood 本身是好的。
- 复现命令（PowerShell 摘要）：`& 'D:\all\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe' --path '…\work\rvdata-harness' --resolution 800x600 --mute -- --scene=res://src/Dev/RVBackPeaTorchwoodProbe.tscn --out='…\work\rvdata-harness-run' --tag=rv_backpea`（APPDATA/LOCALAPPDATA/TEMP 隔离；PVZ_EN_DIR/CN_DIR 指向原版）。harness exit code=1 即该 FAIL。
- **判定：FAIL（G5 新植物×旧植物 / 原有 Torchwood 机制回归的交叉；原版 PEA/后向同族）。** 修法方向（未由我改）：在 ApplyTorchwoodConversion 按 family/motion 接受后向 PEA（或给 Torchwood 数据加 backPea 等价 id），并补 BackwardsFirePea 的镜像+80 绘制；加 core 与真窗回归。

## 5. 已诚实登记但不能算通过的缺口（我的判定）

这些不是我新发现的隐藏 bug；但依据 FIDELITY_GATES §0.2/§0.7、G2/G3/G5，**未实现/近似/未验只能是 FAIL/UNVERIFIED，不能以“全门禁绿”交差**。

1. **4-10 Yeti 重玩运行时未接** — `WaveReplayRules.BuildFinishedAdventureStormySchedule` 只有 helper/单测（`src/Simulation/WaveReplayRules.cs:143-154` 注释 helper-only … LevelRuntime does not …；全 src 无调用者）；`docs/W4_LEVEL410_R141.md:75`、`docs/W4_INTEGRATION_GATES_R141.md:151`。Z_20 dataOnly。→ **未实现**（不是 PASS）。
2. **4-10 完整通关 E2E 未做** — 未跑第一波→20 波→FINAL_SEED_PACKET 拾取→CABBAGE_PULT AwardScreen→持久化→NextLevel（5-1 待迁移）；`W4_LEVEL410_R141.md:76`、集成门禁 `:152`。R159 47/0 只到专项。→ **UNVERIFIED**。
3. **4-10 天气/传送带/存档残余** — ZOMBIES_WON→FLASH_3 完整 11000ms、Won/Award 后、逐像素雨、UpdateRain 的 splash/circle reanim（源 Challenge.cpp:4826-54）、midlevel 天气/传送带、暂停音频 RAIN MUTE_ON_PAUSE、后续抽卡 crowd/last 规则、rain.png 只在 gitignore 资产：`W4_LEVEL410_R141.md:77-82`、集成门禁 `:153`。→ **UNVERIFIED / 部分未实现**。
4. **4-5 RAKE 是近似且不可见** — `src/Level/LevelRuntime.ScaryPotter.cs:823-871` 注释自认 trigger approximates at counter==40（80% of 2s）；`VASEBREAKER_R141.md:96,117,159`：**reanim 美术/动画未做、rake 贴图未绘、RakeFindZombie 用 snapshot Body span 而非源 63x80 rect、被吃/铲边缘未做**。我在 LevelScene.ScaryPotter/全 src 搜不到任何 rake 绘制；R146 只断言 ScaryPotterRakes.Count/charges，没有画面断言。玩家买过 RAKE（profile StorePurchases[RAKE]=1，R146 同一路径）进入阶段1 会被逻辑放置并伤害（counter==40 时 ApplyDamage 1800），但**你看不见耙**。→ **FAIL（近似顶替还原；违反 §0.2）**。
5. **Digger 隧道粒子不跟随** — `src/Actors/World4Digger.cs:142-144`：spawn 时一次性 ReportParticle 在 actor.X+60 world pos；`SPLITSTAR_DIGGER_R141.md:152` 自认源 AddAttachedParticle 但当前节点无跟随接口，dust 不随隧道移动。G3/F4 要求 attached 轨迹/寿命。→ **未还原（FAIL/未修）**。
6. **Balloon Z_17 的 death/damageStates/mowerSquash 仅数据级**，未真窗验死亡/断肢/MOWERED/头粒子（mower 头粒子图仍是 Z_01 ZombieHead.png）；**竖直 hitbox 全局 top=0**（源 Balloon rect top=30）。`BLOWER_BALLOON_R141.md:125-126`。→ **UNVERIFIED/已知简化**。
7. **交互矩阵不全** — `BLOWER_BALLOON_R141.md:127` 明说未做 N×M 全矩阵。W4 测试方法名全覆盖（W4…R14x/R15xTests.cs）里查不到 SplitPea×Torchwood（本轮发现 bug）、Starfruit×Torchwood 的负例真窗、Cactus/Balloon 以外多种 cross 组合、新植物×寒冰/催眠/灰烬/挖掘物等成对真窗。不能据“角色探针各自 87/0…”声称 G5 通过。
8. **AdventureFinished 重玩只对 4-5 建模** — `VASEBREAKER_R141.md:176` 自认其它关未建模；4-x 首通之外的 +10 波/Yeti/分值变更未做，属全流程/存档边界未验（且 5-10 不可玩，AdventureFinished 正常流程到达不了；但存档可带此标志）。→ **UNVERIFIED**。
9. **4-9 note4 的胜利→note→4-10 E2E 未做**（`W4_LEVEL49_R141.md:25` 只数据层）；4-1..4-8 各关“角色探针+启动探针，不是整关通关”；4-10 Cabbage 新植物页未跑。→ **UNVERIFIED**。

## 6. 文档/能力表一致性问题（非功能，但会影响证据链）

- `docs/WORLD4_EVIDENCE_RESOLUTION.md:30` 与 `:704` 仍写“4-10 首轮 AwardScreen 是 aLevel=1 银色向日葵”；`docs/W4_LEVEL410_R141.md:7-14` 明确这是原笔误并按 GameConstants.h/LawnApp.cpp 纠正为普通 CABBAGE seed + next 5-1。**旧证据决议文未更新**，两份生效文档互相矛盾，后续审计会误引。
- `docs/CURRENT_CAPABILITIES.md:145` 仍写 4-5 “最终 SPLIT_PEA 元数据奖励（本体未实现，不声明已实现）”，同文件 :100 已把 P_29 列入 implemented；`src/Data/GameData/capabilities.json:523` 同旧文案。capability --check 只比生成产物，因此发现不了这个手工摘要过期。
- `docs/VASEBREAKER_R141.md` 有整段重复且互相矛盾：:94,157 §5b 说 RAKE charge 已从 profile 传入并持久化；:180-186（旧 §6）仍说 `_scaryPotterRakeCharges 目前无来源…本实现目前无耙`、pot hover/fade/30-wave replay 未实现。引用时必须只取 §5b，但读者会被旧段误导。
- `docs/W4_LEVEL47_R141.md:17` 留 “Z01x? count logged in R154 log” 占位；R154 日志可给出真实数字（未补）。
- `docs/W4_INTEGRATION_GATES_R141.md` 的 HEAD 写 3bdcc78（当时）；现 HEAD 752aec6 是同一 production+探针期望更新，gate 数值仍适用（本轮复跑一致），但引用时注意快照不同。

## 7. 本轮独立实跑（全部我自己跑；不是引用旧日志）

### 7.1 机械门禁
| 项 | 结果 | 日志 |
|---|---|---|
| dotnet build PVZGodotZP.csproj --nologo -v q | 0 warnings / 0 errors | work\rvdata-build.log（控制台） |
| dotnet test tests\PVZGodotZP.Core.Tests\...csproj --nologo | **1804 passed / 0 failed / 0 skipped** | work\rvdata-core-test.log |
| dotnet run --project tools\capabilities\CapabilityReport.csproj -- --check | current, exit0 | 控制台 |
| tools/fidelity/CoordinateGate.ps1 | PASS 185 files | 控制台 |
| tools/fidelity/LevelIdGate.ps1 | PASS 166 files | 控制台 |
| Godot --headless --path . -- --validate-data（隔离） | exit0；levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0 | work\rvdata-validate-data.log |
| LevelScene.tscn --level=1-1 --selftest --mute（隔离） | exit0；LEVEL SELFTEST done passes=239 failures=0 | work\rvdata-selftest.log |
| tools/save_golden/run-save-golden.ps1（隔离） | GOLDEN SAVE SUMMARY pass=30 fail=0，exit0 | work\rvdata-save-golden.log |

### 7.2 W4 关卡探针（runner=work\r142-chooser-rerun.ps1，Locale en，seed 默认 20261213，-NoBuild）
| 关 | 800x600 | 1280x720 -Wide |
|---|---|---|
| 4-1 R143 | exit0 pass=14 fail=0 | exit0 pass=14 fail=0 |
| 4-2 R145 | 14/0 | 14/0 |
| 4-3 R148 | 14/0 | 14/0 |
| 4-4 R149 | 14/0 | 14/0 |
| 4-5 R146 | 50/0 | 50/0 |
| 4-6 R152 | 14/0 | 14/0 |
| 4-7 R154 | 14/0 | 14/0 |
| 4-8 R157 | 14/0 | 14/0 |
| 4-9 R158 | 13/0 | 13/0 |
| 4-10 R159 | 47/0 | 47/0 |
日志：runs\rvdata_lvl{41,42,43,44,45,46,47,48,49,410}_{43,169}\run.log；汇总 work\rvdata-level-summary.txt。

### 7.3 W4 角色/系统 & 旧回归
| 探针 | 800x600 | 1280x720 -Wide |
|---|---|---|
| R141FogProbe | 63/0 | 63/0 |
| R142World4ActorsProbe | 37/0 | 37/0 |
| R144CactusProbe | 41/0 | 41/0 |
| R147BloverBalloonProbe | 87/0 | 87/0 |
| R151SplitStarDiggerProbe | 32/0 | 32/0 |
| R153PumpkinProbe | 51/0 | 51/0 |
| R155PogoMagnetProbe | 29/0 | 29/0 |
| R141AudioProbe（仅 800，按探针设计） | 67/0 | 未跑 |
| R150TacoEndToEndProbe（仅 800，探针固定） | 34/0 | 未跑 |
| R132LittleTroubleProbe（HEAD 修正后的 14 只期望） | 65/0 | 65/0 |
| R140PoolConveyorProbe | 12/0 | 12/0 |
| R115SeedPacketVisualProbe | 7/0 | 7/0 |
| R132KeyRewardProbe（lang=en） | 58/0 | 未跑（探针固定 800） |
| R137StoreWideProbe（-Mode wide） | 未跑 | 61/0 |
| R127ThreepeaterPreviewEdgeProbe | 189/0 | 189/0 |
日志：runs\rvdata_role*, runs\rvdata_r132lt_*, runs\rvdata_r140_*, runs\rvdata_r115_*, runs\rvdata_r132kr_43, runs\rvdata_r137_wide, runs\rvdata_r127_*, runs\rvdata_r150_e2e_43, runs\rvdata_r141_audio；汇总 work\rvdata-role-summary.txt, work\rvdata-old-summary.txt。全部 exit0、SUMMARY fail=0。

### 7.4 新 FAIL 的独立复现
work\rvdata-harness\src\Dev\RVBackPeaTorchwoodProbe.cs + work\rvdata-harness-run\probe.log → **fail=1**（§4）。

## 8. 未验 / 局限（如实）
- 4-10 完整整关 E2E、Yeti 重玩、Won/Award 后、ZOMBIES_WON 全时序、雨逐像素、splash/circle 未跑（实现者也没跑）。
- 4-9 胜利→note4→4-10 未跑；4-1..4-8 未从第一波真打到结算（只跑专项探针）。
- 未做多 seed / 多语言 / HD 全组合；本轮 seed 20261213、en、HD 关。
- 未重跑 R122ZombieAnimAudit、R139HealthOverlay、R116 系列旧探针、R138SpeedHotkeys、R156BowlingLayer 等（上一份集成报告也说明 R122 的 16:9 只是窗口不是宽屏、R116 历史红未复验）；因此不能宣称旧 W1–W3 全量无回归，只证明本轮跑过的。
- 未做原版 exe 新反编译/录屏；[S] 作为主计算依据，[O] 只沿用已记录。
- 未验证 4-5 RAKE 的真实画面/完整被吃边缘；只静态+现有 R146 断言范围。
- 未验证 3 个独立席位之外其它两份审计的结论；本报告只是我这一席。

## 9. 我换了哪些新方法（不是在旧结论上签字）
1. 重新手写原版 PickZombieWaves 首轮公式并从 Challenge.h/Zombie.cpp 解表，全字段复算 **10 关 budgets → 0 diff**（并把旧票的 0x4092e0 结论只当来源，不拿来代替计算）。
2. 全 50 关 index/id/area/schema/capabilities 机械核对；source allowed/wave 表全量 diff（W4 0 mismatch）。
3. 从 GetAwardSeedForLevel/GetSeedsAvailable 重新推 chooser 前缀并与每关池逐项比（0 diff）；conveyor 8 池逐值对源 Challenge.cpp:1465-1484。
4. 新写**仓外真窗探针**测了所有既有测试未覆盖的 SplitPea 后向豆 × Torchwood → 抓到 FAIL（并以前向豆为同一探针对照，排除 Torchwood 失效）。
5. 对 projectile-id 字符串判定做静态全扫（ProjectileId / PEA / SNOW_PEA 等），发现 BackwardsFirePeaProjectile 死路 + 视觉镜像未接；核对测试名字确认无该组合测试。
6. 全部 W4 探针在 800x600 与 1280x720 由我重新起进程跑（非复用旧 log），并重跑 8 项旧回归探针。

## 10. 日志/证据索引
- 本轮机械日志：`D:\all\项目\DSH工作区\work\rvdata-{build,core-test,validate-data,selftest,save-golden}.log`；汇总 rvdata-level-summary.txt, rvdata-role-summary.txt, rvdata-old-summary.txt。
- 本轮真窗：`D:\all\项目\DSH工作区\runs\rvdata_*\run.log`（20 关卡双窗、14 角色双窗、audio、taco e2e、r115/r127/r132kr/r132lt/r137/r140）。
- 复现 harness：`D:\all\项目\DSH工作区\work\rvdata-harness`（副本；src/Dev/RVBackPeaTorchwoodProbe.cs），运行日志 work\rvdata-harness-run\probe.log。
- 既有证词：docs/W4_INTEGRATION_GATES_R141.md §6；docs/W4_LEVEL410_R141.md §5；docs/VASEBREAKER_R141.md §5b/§6；docs/SPLITSTAR_DIGGER_R141.md §8；docs/BLOWER_BALLOON_R141.md §6。
