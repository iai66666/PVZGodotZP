# W5-M1 第二十五轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：fresh `w5-review25-data`（第二十五轮独立只读；未参与 R49–R87 制作，未参与前 24 轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review25`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`475280b38c7ed617c81b8be90bc83873abacd03e`（475280b，R87 修复）。开工 `git status --porcelain` 为空。本席未改 production/test、未 commit；仓库内只新增本报告。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。`work`=`D:\all\项目\DSH工作区\work`，`runs`=`D:\all\项目\DSH工作区\runs`。
> 已读：FIDELITY_GATES 全文；USER_BUG_LEDGER_W1_W3 的 D 类（D01–D09）与 J 类（J03 underfilled start）及 §6 V0–V9 全文；WORLD5_SCOPE §0–§2.4；W5_M1_R49..R87 全部轮次标题+修复摘要（R83–R87 及本 HEAD 的 R87 diff 全文）；前 24 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..24}_{DATA,MECH,VISUAL}_R141.md`（REVIEW24 三席全文；REVIEW1–23 标题/结论/FAIL 段摘读）。

## 0. 结论（先给 lead）

**FAIL（数据 / 交互 / 预览席，第二十五轮）— 1 个新 FAIL：`REVIEW25-DATA-01`（低–中；G3 粒子）：5-1 可种的 SNOW_PEA 每次 `Plant::Fire` 应有的枪口粒子 `PARTICLE_SNOWPEA_PUFF` 在项目里完全缺失。**

- HEAD 是 R87（`475280b`）：在 `4ee55a4` 基础上改了 3 个 production 源文件 + R49 探针 + 5 条 Core 测试 + R86/R87 docs；本席未据此免测，全部 fresh 重跑。
- fresh 门禁全绿：build exit0；Core **1945 passed / 0 failed / 0 skipped**；CoordinateGate PASS **202** files；LevelIdGate PASS **183** files；capability `--check` current；validate-data `levels=50 ... crossIssues=0`；1-1 selftest **239/0**；save golden **30/0**（既有 `KNOWN-REJECT 2-5-whack-loot-r55` 仍在，非新问题）。
- 官方 `R49W5M1Probe`（lead runner，fresh）800×600 与 1280×720 Wide 各 **134 pass / 0 fail**，VALUES 91/0，battle digest 同为 `9C054AD5209480E2` len1068；R86 dust、R85 draw、R87 六条新断言两窗逐值相同。
- 独立全量数据审计 fresh：全 50 关元数据链 **BAD=0**（41 routable=1-1..5-1；5-2..5-9 缺 cap=8；5-10 cap=false）；全 49 个有预算的关卡 **876** 条波预算、88 旗波独立重算 **MISMATCH=0**；5-1 十波 `MISMATCH=0`。`actors.json` SHA256 与 5-1.json SHA256 与上一轮相同。
- **本轮新 FAIL（1）**：`REVIEW25-DATA-01` SNOW_PEA 枪口粒子 `PARTICLE_SNOWPEA_PUFF` 缺失（详见 §3；PvZ `Plant.cpp:4663-4666`）。该缺口**不是 R87 新引入**，而是旧植物 SNOW_PEA 在 5-1（33 卡池）屋顶盆上可复现的既有 G3 粒子缺失；前 24 轮 documented 结论未记载。R87 的 `docs/W5_M1_R87.md:7,17` 自称覆盖「SNOWPEA/PUFF/SCAREDY muzzle粒子」，但数据里只有 Puff/Scaredy 有 `fireParticle`，SNOW_PEA 没有粒子出口。
- R87 修复本身在本席的独立补充样本上成立（非 R49 的 6 卡）：SNOW_PEA 盆上首弹 Y=180.7=185.7−5；SPLIT_PEA 前/后头 310.7=315.7−5；**真铲掉盆后** SNOW_PEA 首弹 525.7=525.7（无 −5，证明 `GetFlowerPotAt` 在 Fire tick 动态读，不是种植时缓存）；PEASHOOTER 控制 245.7=250.7−5。见 §4。
- 旧回归 fresh（已完成的 10 条标准 + 5 条扩展）全 exit0（§5）；R134/R159 两条扩展在 lead 收束令后 job 取消，**UNVERIFIED，不计 PASS/FAIL**。

## 1. 改动边界 / 只读性

- `git diff --name-only 4ee55a4..HEAD`：`docs/INDEPENDENT_W5_M1_REVIEW24_{DATA,MECH,VISUAL}_R141.md`、`docs/W5_M1_R86.md`、`docs/W5_M1_R87.md`、`src/Actors/ActorSimulation.cs`、`src/Actors/ShooterComponent.cs`、`src/Actors/World4SplitStar.cs`、`src/Dev/R49W5M1Probe.cs`、`tests/PVZGodotZP.Core.Tests/World5M1R87Tests.cs`。即 R87 的 production 改动只有这 3 个 Actor 文件。
- 我自己的全部脚本/日志/隔离 profile/scratch 均在仓库外 `work\w5-review25-data-r141\` 与 `runs\w5rev25data_*`；仓库内只新增本报告。
- 仓外独立探针工程 `work\w5-review25-data-r141\scratchproj`：由 review24 仓外副本复制；把 HEAD 改过的 4 个 `src` 文件（ActorSimulation/ShooterComponent/World4SplitStar/R49W5M1Probe）覆盖同步后，对主仓 `src` 1309 个非 bin/obj 文件逐个 SHA-256：**diff=0 missing=0**；scratch 仅多 8 个前轮/本轮 Dev 探针文件（含本轮新增 `W5Review25DataProbe.cs/.tscn`）。
- 主仓 `git status --short` 在本席落盘前为空（另一席当时也未留未跟踪文件）。

## 2. 本轮 fresh 基线（`work\w5-review25-data-r141\run-baseline24.ps1`，串行）

| 门禁 | 本轮实测 | 日志（相对 `work\w5-review25-data-r141\`） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug` | exit0；0 errors | `build.log` |
| Core tests | **1945 passed / 0 failed / 0 skipped**（17 s） | `core.log` |
| CoordinateGate | PASS **202** files | `coordinate-gate.log` |
| LevelIdGate | PASS **183** files | `levelid-gate.log` |
| capability `--check` | `capability report is current` | `capability-check.log` |
| validate-data | exit0；`LEVELS OK levels=50 plants=49 zombies=33 ... crossIssues=0` | `validate-data.log` |
| 1-1 selftest | exit0；`passes=239 failures=0` | `selftest-1-1.log` |
| save golden | exit0；`GOLDEN SAVE SUMMARY pass=30 fail=0`（既有 KNOWN-REJECT `2-5-whack-loot-r55`） | `save-golden.log` |

汇总：`baseline-console.out`（BUILD/CORE/COORD/LEVELID/CAP/VALIDATE/SELFTEST/GOLDEN 全 exit=0）。

### 2.1 官方 R49W5M1Probe 双窗（fresh）

| 窗 | 结果 | digest | 日志 |
| --- | --- | --- | --- |
| 800×600（`w5rev25data_r49_800`，含 fresh build） | VALUES 91/0；**SUMMARY 134/0**；exit0 | `9C054AD5209480E2` len1068 | [run.log](/D:/all/项目/DSH工作区/runs/w5rev25data_r49_800/run.log) |
| 1280×720 Wide（`w5rev25data_r49_1280`，-NoBuild） | VALUES 91/0；**SUMMARY 134/0**；exit0 | 同上 | [run.log](/D:/all/项目/DSH工作区/runs/w5rev25data_r49_1280/run.log) |

- 800 `VALUES pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；1280 同。
- 两窗 `R49 R86 ROOF DUST ... center=(487,317) expected=(487,317) oldWrongY=328 dustZ=275` 逐值同；`R49 R85 DRAW ... drawHeight=-5 ... dynamicDrawDelta=0 ... drawHeightLand=-5 ... dynamicDrawDeltaLand=0` 同。
- 两窗 134 条包含 R87 的 7 新增项（setup+6 checks）：`PEASHOOTER 180.7 / REPEATER 245.7 / THREEPEATER 305 / CACTUS 383 / CABBAGE 413 / STARFRUIT 175`，均 PASS；均 `wide=0/1` 同值。
- 命令：`pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5rev25data_r49_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800`；1280 用 `-Resolution 1280x720 -Wide -NoBuild`。

### 2.2 全量数据独立审计（fresh，不引用作者/前轮结论）

- [level-parse.txt](/D:/all/项目/DSH工作区/work/w5-review25-data-r141/level-parse.txt)：`TOTAL files=50`；schema `2x8,3x42`；cap `true=41 false=1 missing=8`；5-1 `schema=3 index=41 area=5 cap=True terrain=roof rows=5 playable=0,1,2,3,4 mode=chooser pool=33 req=6 allowed=[ZOMBIE,CONEHEAD_ZOMBIE,BUNGEE_ZOMBIE] next=5-2 reward=[FLOWER_POT] waves=10 flag=9 first=1800 replay=1800 music=grazetheroof`；`pool contains FLOWER_POT=False CABBAGE_PULT=True`；w5/w9 BUNGEE intro/forced。
- [level-meta-check.out](/D:/all/项目/DSH工作区/work/w5-review25-data-r141/level-meta-check.out)：`files=50 routable=41 [1-1..5-1] pending5x=8 [5-2..5-9] BAD=0`（5-10 cap=false）。
- [wave-all.out](/D:/all/项目/DSH工作区/work/w5-review25-data-r141/wave-all.out)：`levelsWithBudgets=49 budgets=876 flagWaves=88 MISMATCH count=0`；[wave-check.out](/D:/all/项目/DSH工作区/work/w5-review25-data-r141/wave-check.out)：5-1 `MISMATCH count=0 flagWaves=9 start=1800 replay=1800`。
- `actors.json` SHA256 `F8E9CE6B1846AEA2248C6E9D269B15AAEC29A71104160F1EA1365719B57FB072`、`5-1.json` SHA256 `3E1D9977BEB6DA832104D85E83B5D6E80DE05F44C5A3448A6C5A8C0C12C048D8`（与 review24 相同，本轮数据零改动）。

## 3. 新 FAIL：`REVIEW25-DATA-01` — SNOW_PEA 的 `Plant::Fire` 枪口粒子 `PARTICLE_SNOWPEA_PUFF` 缺失（G3）

### 3.1 原版证据

- PvZ `Lawn\Plant.cpp:4663-4666`（在 **4658-4660** 的花盆 `aOriginY -= 5` 尾段之后、**4679** `AddProjectile(aOriginX,aOriginY,...)` 之前）：
  - `if (mSeedType == SeedType::SEED_SNOWPEA) { int aRenderPosition = Board::MakeRenderOrder(RenderLayer::RENDER_LAYER_LAWN_MOWER, mRow, 1); mApp->AddPvzpParticle(aOriginX + 8, aOriginY + 13, aRenderPosition, ParticleEffect::PARTICLE_SNOWPEA_PUFF); }`
- `PvzpLib\PvzpParticle.cpp:85`：`PARTICLE_SNOWPEA_PUFF → "particles/SnowPeaPuff.xml"`。提取文件确实存在：`work\pvz_research\asset-pipeline\out\particles\SnowPeaPuff.json`（2 emitters；`IMAGE_SNOWPEA_PUFF`）与 `asset-pipeline\en\compiled\particles\SnowPeaPuff.xml.compiled`（419 bytes）。
- 相邻的 Puff / Scaredy 分支 `Plant.cpp:4668-4672` / `4673-4677` 项目已实现（P_09/P_14 的 `fireParticle`=`puff_shroom_muzzle`，offset 18/13、27/13）；**只有 SNOW_PEA 分支没有对应的数据/系统**。
- 这不是可选项：源函数对每次 SNOW_PEA 的 `Plant::Fire` 无条件加该粒子（无随机门控）；花盆 −5 尾段发生在它之前，所以粒子坐标也应是减去 5 后的 `(aOriginX+8, aOriginY+13)`。

### 3.2 项目断点

- `src\Data\GameData\actors.json:723-826` 的 P_06 SNOW_PEA；`shoot` 块 `:756-765` 只有 layer/animation/startFrame/endFrame/frameCount/rate/counter/evidence，**没有 `fireParticle`、`fireParticleOffsetX/Y`、`fireParticleZIndex`**。对照 `:1110-1113`（P_09 PUFF_SHROOM）与 `:1716-1719`（P_14 SCAREDY_SHROOM）都有。
- `src\Data\GameData\particles.json`：41 个 systems 中没有任何 snow 相关 key（真窗探针 `R25D OBS particlecatalog | systems=41 snowKeys=[] PuffHasMuzzle=True`，`work\runs\w5rev25data_p800b\run.log:15`）；没有 `SnowPeaPuff.xml` 对应的粒子系统/`IMAGE_SNOWPEA_PUFF`。
- `src\Actors\ActorSimulation.cs:1507-1563` 的 `ReleaseShot` 只在 `shoot is { FireParticle.Length: > 0 }`（:1555）时发 `ActorEventType.Particle`（:1560），并且 `particleOriginY = (shoot.OriginY ?? muzzleY) + PlantFirePotOffsetY(...)`（:1559）。P_06 的 `FireParticle` 为空字符串，所以这条路径**从不触发**。`ShooterComponent` 无其它粒子出口（grep `Particle` 只命中 `CuesFor` 提示）；`Presentation\Actors\Actor.cs:760-764` 只按事件 `evt.Text` 调 `SpawnActorParticle`。
- `docs\W5_M1_R87.md:7,17` 写着「随后的 SNOWPEA/PUFF/SCAREDY muzzle粒子(4663-4677)…均使用调整后的 origin」、「FireParticle 的 originY也按 offset调整」——这只对已带 `fireParticle` 的 Puff/Scaredy 成立；**SNOW_PEA 的源粒子根本没有被搬进项目**。

### 3.3 真窗实测（fresh 独立 scratch，5-1，seed=20261225，800×600，非 headless）

- 探针：`work\w5-review25-data-r141\scratchproj\src\Dev\W5Review25DataProbe.cs`（只在仓外）；通过真实 `LevelScene.tscn` → 5-1 → Intro → 真实 `ConfirmChooser`（SNOW_PEA, SPLIT_PEA, PUFF_SHROOM, PEASHOOTER, CHERRY_BOMB, SUNFLOWER）→ 真实 25 预置盆 Battle → `rt.TryPlant` 真实种下 SNOW_PEA(0,0) 等 → 真 `rt.Step()`+`SyncVisualFrame`。
- 真实 SNOW_PEA 在 (0,0) 盆上首发（capStep=168）：actor=(40,170)，`muzzleY=15.700001`，base=(101.6,185.7)，**actual spawn Y=180.7=185.7−5**（B1 PASS，log:270,:276）→ R87 的 −5 覆盖 SNOW_PEA。
- 但同一发：`newParticles=[]`（log:270），且全场景 `ParticleEffect_*snow*` 节点数 **0**；P_06 的 `Shoot.FireParticle=''`（log:14）。
- 断言 B7 原文（log:282）：`R25D FAIL B7 SNOW_PEA Plant::Fire source 4663-4666 muzzle PARTICLE_SNOWPEA_PUFF must be emitted at (originX+8, originY+13) [source post-tail]: project FireParticle data + live particle node | snowFired=True P_06.Shoot.FireParticle='' particles.systems.snowKeys=[] snowNamedNodes=0 newParticlesAtSnowShot=[] expectedAt=(109.6,193.7)`。
- 即源应值：X=baseX(101.6)+8=**109.6**，Y=shotY(180.7)+13=**193.7**，`PARTICLE_SNOWPEA_PUFF`（SnowPeaPuff 双 emitter），z=MakeRenderOrder(LAWN_MOWER,row,1)。实测：**无数据、无粒子系统、无事件、无节点**。
- 本席探针 SUMMARY：`pass=6 fail=2`（log:295）。其中 fail 之一就是上面的 B7（产品 FAIL）；另一个 B6 是**探针自身的对照设计问题**（Puff 的目标放在 x=300，超出其 230px attack span，没开火；未计入产品 FAIL，见 §4）。

### 3.4 影响、可达性、为何是新一轮新 FAIL

- **可达**：SNOW_PEA 是 5-1 33 张 chooser 池中的卡（index 5），在 5-1 的 25 个预置花盆上可种；本轮真窗 B1 已实测其真实首弹在盆上 180.7。玩家每次用 SNOW_PEA 射击都缺源枪口雪花 puff。
- **影响**：仅呈现粒子（不改变伤害/RNG/命中——`ShooterComponent` 无随机调用，`ReleaseShot` 粒子部分也没 RNG）；属 G3「粒子/轨迹全扫」的漏项，判定低–中。音频的 `snow_pea_sparkles` cue 已有（`FoleyCueTable.cs:272`，SnowPeaR40 旧探针覆盖），不是音频缺口。
- **为何是 new**：此前 24 轮 `INDEPENDENT_W5_M1_REVIEW*` 与全部 docs 中没有任何 SnowPeaPuff/4663-4666 的记录（本席对 docs 全文 grep `SNOWPEA_PUFF|snowpea_puff|SnowPeaPuff|4663|雪豆.*粒子` 无中靶；`docs/W5_M1_R87.md` 只用文字提到 SNOWPEA muzzle 粒子，没有对应实现/测试）；`World5M1R87Tests` 的 5 条测试只查 `Shoot.FireParticle.Length>0` 的 Puff/Scaredy 语义，未查 SNOW_PEA。R87 修好 −5 后该缺失仍在，并在本轮数据/交互视角被首次复现。
- **性质**：不是 R87 新引入的 regression，是旧植物 SNOW_PEA 的既有 G3 缺口在 W5-M1 5-1 可达路径上暴露。是否作为 W5-M1 放行阻断项由 lead 裁定；本席按「复验全数据/旧 golden/旧回归；找新 FAIL」如实列 **FAIL**。

### 3.5 修法方向（只读建议，不实现）

- 把 `work\pvz_research\asset-pipeline\out\particles\SnowPeaPuff.json` 的 2 个 emitter 忠实接进 `particles.json`（需要 `IMAGE_SNOWPEA_PUFF` 贴图，asset 提取链路已有）；给 `actors.json` P_06 的 shoot 加 `fireParticle` 键（参考 P_09 的写法），`fireParticleOffsetX=8`、`fireParticleOffsetY=13`；z 取项目现有 `fireParticleZIndex` 约定要核对源 `MakeRenderOrder(RENDER_LAYER_LAWN_MOWER, mRow, 1)` 的语义（Puff/Scaredy 现在用 400000；不要只照抄而忘了源 renderOrder 是行相对）。`ReleaseShot` 现有的 `(shoot.OriginY ?? muzzleY) + PlantFirePotOffsetY` 与 `actor.X + particleOriginX + offsetX` 会自动得到 (baseX+8, baseY−5+13) 的源坐标。
- 回归建议：真窗 5-1 预置盆种 SNOW_PEA→首弹时断言 ParticleEffect 节点/State.Center=(baseX+8, shotY+13)；Core 静态断言 P_06 Shoot.FireParticle 非空；并把它加进 R49/R87 的粒子家族检查（SnowPea 不受 `PlantFirePotOffsetY` 的 `IsPreview` 分支误伤）。

## 4. R87 修复的 fresh 独立补充复验（本席新样本，非引用 R49 的 6 卡）

| 检 | 对象 / 场景 | 实测 | 结果 |
| --- | --- | --- | --- |
| B1 | SNOW_PEA P_06 盆(0,0)，真 5-1 首弹 | actorY=170 base=185.7 → **180.7** | PASS（−5 一次） |
| B2 | 真 `combat.ApplyDamageToActor(pot(0,4),999999,Shovel)` 后 SNOW_PEA 仍在；首弹 | base=525.7 → **525.7**（非 520.7） | PASS（动态 pot 语义） |
| B3 | SPLIT_PEA P_29 盆(2,2) 前头 PEA | base=315.7 → **310.7** | PASS |
| B4 | 同株后头 BACK_PEA | base=315.7 → **310.7** | PASS |
| B5 | PEASHOOTER 盆(1,1) 控制 | base=250.7 → **245.7** | PASS |
| B6 | PUFF_SHROOM on pot 的 `puff_shroom_muzzle` 对照 | 目标 x=300 超出其 attack span（x+60..x+290，且 target body 左缘≈336）未开火 | **UNVERIFIED（探针设计缺陷，非产品 FAIL）** |
| B7 | SNOW_PEA 枪口粒子 | 数据空 + 0 系统 + 0 节点 | **FAIL：REVIEW25-DATA-01** |

- 证据：`work\runs\w5rev25data_p800b\run.log`：:14（defs）、:15（catalog）、:180（B0）、:270-275（capture）、:276-280（B1–B5 PASS）、:282（B7 FAIL）、:295（SUMMARY pass=6 fail=2）。
- 复现：先 `dotnet build` scratchproj（`work\w5-review25-data-r141\scratch-build.log`：0 errors / 226 warnings），再 `pwsh -NoProfile -File work\w5-review25-data-r141\run-scratch.ps1 -Tag w5rev25data_p800b -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review25DataProbe.tscn -TimeoutSec 900 -NoBuild`（scratchproj 非主仓）。
- 首跑 `w5rev25data_p800`（:log 见 `work\runs\w5rev25data_p800\run.log`）的 B0/B6 为探针自身问题（同株 SplitPea 重复 TryPlant、Puff X 抖动未用 ActorId+Row 找状态）：已修正为 B0 PASS；不计产品 FAIL。

## 5. 旧 golden / 旧回归（fresh，隔离 profile，串行；均 exit0）

### 5.1 标准 10 条（`run-oldreg25.ps1`；`oldreg-console.out`）

| 探针 | 本轮摘要（tag） |
| --- | --- |
| R80CoinRenderProbe | `checks=47 pass=47 fail=0`（w5rev25data_r80_800） |
| R74PunctZProbe --case=all | `checks=262 pass=262 fail=0`（…r74_800） |
| R105LimbCoordsProbe --case=all | `checks=51 failures=0`（…r105_800） |
| R60SunCardProbe | `checks=71 failures=0 skipped=0 windowed=True`（…r60_800） |
| R92GraveCoinProbe | `checks=19 pass=19 fail=0`（…r92_800） |
| R72CoinClickProbe | `checks=67 pass=67 fail=0`（…r72_800） |
| R66CoinsProbe | `checks=48 pass=48 fail=0`（…r66_800） |
| R139HealthOverlayProbe | `pass=160 fail=0 seed=20261213`（…r139_800） |
| R120ProgressZProbe（zh-CN） | `locale=zh-Hans level=3-1 ... pass=50 fail=0`（…r120zh_800） |
| SunflowerR21LiveProbe | `checks=22 failures=0`（…sun21c_800） |

### 5.2 preview/data 扩展（`run-extraprobes25.ps1`；`extraprobes-console.out`，到收束时）

| 探针 | 结果 |
| --- | --- |
| R175EndToEndProbe | `pass=37 fail=0`（w5rev25data_r175_800） |
| PreviewRngR45Probe | `checks=80 failures=0`（w5rev25data_previewrng45） |
| R129PoolPreviewProbe | `pass=405 fail=0 seed=20261213 window=800x600`（w5rev25data_r129pool） |
| R119PreviewHintProbe（zh-CN） | `pass=61 fail=0 locale=zh-Hans`（w5rev25data_r119hint） |
| R131HitFxLayerProbe | `pass=103 fail=0 seed=20261213 resolution=(800, 600)`（w5rev25data_r131） |
| R134ProjectileRowLayerProbe / R159World4Level410Probe | **收束令后 job 取消：R134 刚启动即被终止（无 SUMMARY），R159 未启动 → UNVERIFIED（不计 PASS/FAIL）** |

（`oldreg-console.out` 全部 10 条 exit=0；`extraprobes-console.out` 前 5 条 exit=0；R134 启动后被 lead 收束令取消的 job 终止，R159 未启动。）

## 6. 未跑 / UNVERIFIED / 诚实边界

- 遵循 lead「立即落盘不再扩跑」：未跑 HD=true/全屏/1920、未跑 5-1 zh-CN、未跑音频真实听感（所有 runner `--mute`）；未跑完 R134/R159 两条扩展旧探针（§5.2，R134 被取消、R159 未启动）；未跑 R102/R108/R113/R114/R119Mower/R127 等其余大批历史/宽屏矩阵；5-2..5-10 pending 不作已验。
- B6 的 Puff 枪口粒子坐标对照因目标位置出 range 没开火 → **UNVERIFIED**（不写 PASS）；但 `P_09/P_14` 有 `fireParticle`、P_06 没有是数据静态事实（log:14）与 B7 真窗实测直接得到。
- 未做真窗截图/像素差分；本轮是数据/交互/预览角度，不裁动画/视觉/音频。
- 前轮已记的边界不全新报：5-1 `presentation.gameOverArt` 仍 legacy `gameover_1_2.png` 等；`REVIEW24-VIS-01` 已由 R87 修复并本轮双窗/fresh 独立样本复验通过（§4 B1–B5）。

## 7. 复现 / 证据索引（均相对 `D:\all\项目\DSH工作区\`）

- 基线：`work\w5-review25-data-r141\{run-baseline24.ps1,build.log,core.log,coordinate-gate.log,levelid-gate.log,capability-check.log,validate-data.log,selftest-1-1.log,save-golden.log,baseline-console.out}`。
- 官方 R49：`runs\w5rev25data_r49_800\run.log`（134/0；VALUES 91/0）、`runs\w5rev25data_r49_1280\run.log`（同）；console `work\w5-review25-data-r141\r49-{800,1280}-console.out`。
- 数据审计：`work\w5-review25-data-r141\{parse-levels.ps1,level-meta-check.ps1,wave-check.ps1,wave-all.ps1}` 及 `.out/.txt`；`level-parse.txt`、`level-meta-check.out`、`wave-check.out`、`wave-all.out`。
- 新探针：`work\w5-review25-data-r141\scratchproj\src\Dev\W5Review25DataProbe.cs/.tscn`；runner `work\w5-review25-data-r141\run-scratch.ps1`；日志 `work\runs\w5rev25data_p800b\run.log`（:14,:15,:270-282,:295），首跑 `work\runs\w5rev25data_p800\run.log`；编译 `work\w5-review25-data-r141\scratch-build.log`。
- 旧回归：`work\w5-review25-data-r141\{run-oldreg25.ps1,oldreg-console.out,run-extraprobes25.ps1,extraprobes-console.out,run-extra25.ps1,run-sun21.ps1}`；各 run.log 在 `runs\w5rev25data_*`。
- 原版锚点：PvZ `Lawn\Plant.cpp:4658-4660,4663-4666,4668-4677,4679`；`PvzpLib\PvzpParticle.cpp:85`；提取资产 `work\pvz_research\asset-pipeline\out\particles\SnowPeaPuff.json`、`...\en\compiled\particles\SnowPeaPuff.xml.compiled`。
- 项目锚点：`src\Data\GameData\actors.json:756-765`（P_06 shoot 无 fireParticle）、`:1110-1113`（P_09 有）、`:1716-1719`（P_14 有）；`src\Data\GameData\particles.json`（41 systems，无 snow）；`src\Actors\ActorSimulation.cs:1507-1563`（ReleaseShot、:1555-1562 粒子门控与 originY）、`src\Actors\ShooterComponent.cs`；`docs\W5_M1_R87.md:7,17`。
- scripts（仓外 scratch 工程由 review24 副本复制，src 1309 文件与 HEAD SHA-256 全同，diff=0 missing=0）。

**最终判定（第二十五轮数据 / 交互 / 预览席）：FAIL — 1 个新 FAIL `REVIEW25-DATA-01`：SNOW_PEA 的 `Plant::Fire` 枪口粒子 `PARTICLE_SNOWPEA_PUFF`（源 `Plant.cpp:4663-4666`，坐标 `(aOriginX+8, aOriginY+13)`，post-pot-tail）在项目数据/粒子系统/真窗事件中完全缺失；5-1 33 卡池可种 SNOW_PEA 于预置盆，B1 已实测其真实首弹在盆上 180.7。R87 的 −5 修复本身经本席独立补充样本（SNOW_PEA/SPLIT_PEA 前+后/真铲盆后无 −5/Peashooter 控制）与 R49 双窗 134/0 复验成立；fresh 门禁/全量数据/已完成旧回归全绿。**
