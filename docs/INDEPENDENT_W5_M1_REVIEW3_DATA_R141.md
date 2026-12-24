# W5-M1 第三轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：fresh `w5-review3-data`（只读）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review3`。
> 项目：`D:\all\项目\PVZGodotZP`；HEAD=`29fd5e7239e951810593c5fb48b393be43262968`（29fd5e7，R54 修复提交）。开工 `git status --short` 为空；本席未改 production/test、未 commit，本席在仓库内仅新增本报告。
> 原版证据：`work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。外部探针、日志、profile、截屏全部位于 `D:\all\项目\DSH工作区\work\w5-review3-data` 与 `runs\w5rev3data_*`，不进入被审仓库。

## 0. 结论（给 lead）

**FAIL — 第三轮仍不能判通过。** R54 声称的两项预览 RNG 修复（preview Bungee 补回两次丢弃抖动抽、roof row4 X-only）以及 Bungee 正向层序、影子 X 的已测主路径，本轮 fresh 实跑和源码复核均成立；5-1 数据/能力边界/奖励与旧回归也保持绿。但 R54 把 Grabbing Bungee 升到 `PROJECTILE` 槽时留下一处错误条件及一组未随层级迁移的附着特效，产生 **2 个新的层序 FAIL**（均可定位到 R54 diff，且双窗可复现）。按 FIDELITY_GATES §4，任一 FAIL 即不能判通过。

| 编号 | 严重度 | 新 FAIL | 实测关键值 |
| --- | --- | --- | --- |
| **W5-DATA3-F1** | 高（G1/G6 层序） | 空目标 Bungee 也被无条件升到 `PROJECTILE`；原版仅在确实抓到合法植物时才升级。 | 合法空目标 AtBottom→Grabbing：`targetPlant=0`，项目 `flag=True/Z=250`；原版应为 `flag=False/Z=197<plant=200`。 |
| **W5-DATA3-F2** | 高（G3/G6，可见交互） | Grabbing Bungee 升到槽 50 后，**附着在它身体上的命中/解冻粒子仍画在普通行槽 45/11**，被 Bungee 身体盖在下面；原版附着粒子在 `Zombie::Draw` 身体之后绘制。 | 真实 Cabbage 命中冻结中的 Grabbing Bungee：HP`450→410`，命中粒子实际生成，Bungee Z=`250`，`ProjectileParticlesRow_2` Z=`245`；差 5 档。 |

## 1. 本轮 fresh 基线（不是转述 R54）

| 检查 | 本轮实测 | 证据（`D:\all\项目\DSH工作区\`） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln --nologo` | exit 0，0 errors / 202 warnings | 本会话；`work\w5-review3-data\build.log` |
| Core 全量 `--no-build` | **1926 passed / 0 failed** | `work\w5-review3-data\core.log` |
| Godot headless `--validate-data`（隔离 APPDATA） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=9 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `work\w5-review3-data\validate-data.log` |
| CoordinateGate / LevelIdGate | PASS 202 files / PASS 183 files | `coordinate-gate.log`、`levelid-gate.log` |
| CapabilityReport `--no-build -- --check` | exit0，capability report is current | `capability-check.log` |
| 1-1 LevelScene `--selftest --mute` | **239 pass / 0 fail** | `selftest-1-1.log` |
| `tools\save_golden\run-save-golden.ps1`（设 `GODOT_BIN`） | **pass=30 fail=0** | `save-golden.log` |
| R49W5M1Probe 800×600，fresh tag `w5rev3data_r49_800` | exit0，**61/0**，VALUES pass56/fail0，battle digest `9C054AD5209480E2` | `runs\w5rev3data_r49_800\run.log:402-403,578` |
| R49W5M1Probe 1280×720 `-Wide`，fresh tag `w5rev3data_r49_1280` | exit0，**61/0**，同 digest/同 preview 值 | `runs\w5rev3data_r49_1280\run.log:402-403,578` |
| R175EndToEndProbe 800×600 fresh | **37/0**（4-10 真实 NEXT LEVEL→5-1 Intro） | `runs\w5rev3data_r175_800\run.log` |
| 旧预览/RNG 真窗回归 fresh | `PreviewRngR45` **80/0**；`R129PoolPreview` **405/0**；`R119PreviewHint`（zh-CN）**61/0**；`R159World4Level410` **61/0** | `runs\w5rev3data_previewrng45\run.log:1403`、`...r129pool\run.log:3258`、`...r119hint\run.log:885`、`...r159_410\run.log:412` |

直接解析 50 个 `src/Data/Levels/*.json`：schema **v2×8 / v3×42**；`capabilities.levelScene` **true×41 / false×1 / 缺省×8**；`git diff --name-only 4bab99a..HEAD -- src/Data/Levels` 只有 `src/Data/Levels/5-1.json`。5-1 读值：`schema=3, cap=true, terrain=roof, waves=10, reward=[FLOWER_POT], next=5-2`。`actors.json` SHA256=`1827533A1A4243AB104DFA307866E60945953A2D3EAF0AA2ACFFD6FA528E87DC`（fresh 实跑的是此 HEAD 的 Debug DLL）。

## 2. R54 已确认修复 / 仍通过的部分（限定本席范围）

### 2.1 preview RNG 与 row4：PASS（R54 主修复成立）

- **row4 只 X 抽**：源 `CutScene.cpp:172-180` 的 roof 修正不提前 return，row4 且 CanShowAlmanac/CanShowStore 时只 `mPosX += Rand(15)`，不抽 Y。R54 `LevelSceneMath.cs:309-316` 在通用 jitter 前处理 row4，项目 `LevelRuntime.Advance.cs:349-356` 对 5-1（Index41）打开 `row4XOnly`。fresh 800/1280 实测均只有一个 row4 普通槽：`(2,4)@940,406`，Y 严格等于 roof 修正基准 406，X=首次抽的 937+3=940；旧 R52 的非法 `(4,4)` / Y409 不再出现。
- **Bungee 仍消费两次被丢弃抖动**：源 `CutScene.cpp:139-180` 在 Bungee 覆盖坐标前仍落到 `else { Rand(15) Y; Rand(15) X; }`。R54 `LevelRuntime.Advance.cs:404-418` 在 Initialize 之后消费 `street.JitterY` 再 `street.JitterX`，仍把位置 pin 到 `(950,50),row0`。符合 R54 `W5_M1_R54.md:6-10`。
- **fresh 独立探针的联立结果**（外部副本 `w5-review3-data\scratchproj\src\Dev\W5Review3DataProbe.cs`；不修改主仓）：seed=`20261213`、真实 800×600 / 1280×720 窗口各跑；两窗逐字相同：`slots=[(4,2)@1056,250;(2,3)@951,318;(2,1)@944,151;(2,0)@942,65;(0,3)@834,304;(1,1)@892,165;(2,4)@940,406;(0,1)@827,141;(0,0)@950,50]`，`row4=[c2@940,406]`，post-preview RNG hash=`F5348FD0556E3620`、clone 下一抽 `NextRange(425,701)=591`；进入 Battle tick1 后 `_skySunCountdown=590`，加回本 tick 扣的 1 = `591`，等于同一 post-preview RNG 的下一个消费者。日志：`work\w5-review3-data\runs\r3_800\run.log:85,166,174-181,194`；1280 同名行号完全一致，`SUMMARY ... pass=8 fail=2 wide=1`（两个 fail 是下面新 finding；前半段 8 项 PASS）。
- 作者 R49 fresh 双窗同样打印 `postPreviewHash=F5348FD0556E3620 expectedNextSky=591`、`SkySunCountdown=590`（`runs\w5rev3data_r49_800\run.log:106,177`；1280 同）。此前第二轮 `646→564` 的孤立旧流反例已被 R54 联合修复取代。

### 2.2 正向抓取层序、目标层、影子 X：PASS（限于既有覆盖；反例见 §3）

- **确实抓到合法植物**：fresh R49 日志显示 held Bungee `initial row4 initZ=397 < plant400`，AtBottom→Grabbing 后 `grabZ=250==RowBandZ.Projectile(2)`，`targetAbs=253 == BungeeTargetZIndex(2) > arms252`，held plant `cabZ=carrier+1=251`；sky cargo row4 carrier397/cargo398/arms399/plant400 与 row2 197/198/199/200 均正确。证据 `runs\w5rev3data_r49_800\run.log:215,348`（1280 同）。
- **纸靶绝对层**：R54 将 target 由 `Z=-2` 改为按 `BungeeTargetZIndex(row)-rootZ` 计算，并显式 `ZAsRelative=true`；源 `Board.cpp:6210-6217` 的独立 target 项 `MakeRenderOrder(PROJECTILE,row,1)` 高于 carrier。fresh held 及 sky cargo 两路径实际 `targetAbs=row*100+53`，均高于 arms=+2。
- **Bungee 影子 X**：R54 `actors.json:13386-13395` 的 `shadow.offsetX=-4` 配 `visualRootOffset=-3` 得 world `state.X-7`，对应源 `Zombie::GetDrawPos` 的 `-18` + reanim `+23` + Bungee `-12`（`Zombie.cpp:6148-6151,9506-9516,9537-9539`），不再多 18px。fresh R49 日志 `bshadow r0@193,182` 来自 `X=200`，`itemX=state.X-7`；`r2@834.124...` 等普通影子未受影响。
- 以上 PASS 不覆盖“空目标是否应升级”“升级后的附着粒子如何绘制”，两者正是 R54 新遗漏。

### 2.3 5-1 数据 / cap / 奖励 / 交互（本席范围仍通过）

- 5-1 fresh 实跑：路由总数41、五区仅5-1；Chooser 真进入，池33含CABBAGE_PULT且不含FLOWER_POT；25预置盆；R49 fresh 两窗 `cabbageHitHealth=230 shield=1100`（Cabbage 40伤、绕盾）、`bungeeWaves=[5,9] sky=2 releasedDrops=2`、`awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`。证据 `runs\w5rev3data_r49_{800,1280}\run.log:402-403`、本席 scratch `runs\r3_{800,1280}\run.log:85,166`。
- R49 fresh 的 8 项数据断言（61/0 中的首段）与首二轮独立读值一致：v3/cap=true/roof5/bg5 offset-220/seedbank6、chooser33 required6/allowed3、music graze/loopOffset/Dave1201/reward FLOWER_POT/countdown1800 replay1800/10波 flag9 BUNGEE@5,9、intro roof/dur8380/lawn550/ready1830、仅5-1 implemented。R54 未改关卡 JSON（相对4bab99a只有5-1）。
- 没有把 5-2..5-9 的已知未来风险算作本关通过或本轮 FAIL：非屋顶旧预览 row4 冻结兼容、5-2 起 POLE/BUNGEE 多周目规则等仍是未完成范围，详见前两轮报告 §4。

## 3. 新 FAIL（逐条复现 + 原版/项目证据）

### W5-DATA3-F1（新 FAIL，高）— Bungee 空目标被无条件升级为 PROJECTILE，错误高于植物

**原版精确条件（PvZ `Lawn/Zombie.cpp:1234-1249`）**：
```cpp
void Zombie::BungeeStealTarget()
{
    PlayZombieReanim("anim_grab", ...);
    Plant* aPlant = mBoard->GetTopPlantAt(mTargetCol, mRow, BUNGEE_ORDER);
    if (aPlant && !aPlant->NotOnGround())
    {
        PVZP_ASSERT(aPlant->mSeedType != SEED_GRAVEBUSTER);
        if (aPlant->mSeedType != SEED_COBCANNON && aPlant->mSeedType != SEED_GRAVEBUSTER)
        {
            mTargetPlantID = ...;
            aPlant->mOnBungeeState = GETTING_GRABBED_BY_BUNGEE;
            mRenderOrder = Board::MakeRenderOrder(RENDER_LAYER_PROJECTILE, mRow, 0); // 1247：在此分支内
        }
    }
}
```
若 `GetTopPlantAt` 为 null、顶层植物 `NotOnGround`，或属于 COBCANNON/GRAVEBUSTER，原版不会执行 1247，carrier 保持初始化 `RENDER_LAYER_GRAVE_STONE,offset7`（`Zombie.cpp:336-337,898`），即低于同排植物。

**项目现状**：`src/Actors/BungeeComponent.cs:291-305` 的 `StealTarget` 第 296 行在调用 `GetTopPlantAt` **之前**无条件 `actor.BungeeProjectileLayer = true;`（注释 293-295 还误写“happens even if no plant is found”）。因此即使 `top is null` 早退，`src/Actors/ActorRenderOrderRules.cs:79-86` 的 `BattleZIndex` 已从 `RowBandZ.Grave(row)` 切到 `RowBandZ.Projectile(row)`。这与 R54 报告 `docs/W5_M1_R54.md:20-24` 的推断相反，是直接误读 C++ 花括号。

**可达性**：`src/Actors/BungeeComponent.cs:122-170` 的 `PickTarget` 把全部无墓碑可种格加入 picks（空/无植物 weight=1，有植物 weight=10000）；5-1 预置盆只占 col0..4，col5..8 的空屋顶格正常可选。因此“Bungee 落到空列、AtBottom 后找不到植物”是游戏自然可达的分支，不是探针构造的非法状态。

**fresh 独立实窗复现（800×600 与 1280×720 `-Wide` 同值）**：真实 5-1 Battle，Bridge 里一个自然 Z_21；把它置于合法 `BungeePhase=AtBottom(6), targetCol=5, row=2, X=440`（实查 `plantsAtTarget=0`、目标格无盆/植物），只 `rt.Step()` 一 tick。输出：
```text
W5R3 NOTARGET_BUNGEE phaseBefore=6 phaseAfter=7 targetCol=5 row=2 X=440 plantsAtTarget=0 flagBefore=False flagAfter=True targetPlant=0 zBefore=97 zAfter=250 expectedSourceFlag=false expectedSourceZ=197 plantZ=200 hitLayerZ=245 targetAbs=253
W5R3 FINDING NOTARGET_LAYER actualFlag=True actualZ=250 sourceFlag=false sourceZ=197
```
`phaseAfter=7`(Grabbing)、`targetPlant=0` 证明没有抓到任何植物；项目却把 root Z 从 Grave 提到 **250**（row2 projectile）；原版此时应 **197**，低于 row2 植物200。800 日志 `work\w5-review3-data\runs\r3_800\run.log:174-176`，1280 `runs\r3_1280\run.log:174-176`（逐字同；截图 `...\runs\r3_800\r3_800_grabbing_bungee_hit.png`）。`zBefore=97` 是该探针覆盖 Row 后 Step 前尚未 sync 的旧节点值，不作结论；判定用 Step 后的 `zAfter=250` 与纯字段 `flag=true,targetPlant=0`。

**影响/修法**：空目标 Grabbing 的 Bungee 被画到同排植物之上（且高于 slot45 命中粒子），违反 G1/G6“绝对层序与原版一致”；虽然空目标权重低，但所有预置盆/植物被清除后列5..8及被吊走/铲除位置都会增大命中。应删掉 `StealTarget` 开头的无条件置位，只在 `top is not null && !NotOnGround && !BungeeTargetExcluded` 通过后、与 `OnBungeeState=GettingGrabbed` 同一分支内置 `BungeeProjectileLayer=true`；补回归：空目标/NotOnGround/被排除植物保持 Grave，真正抓到时才 Projectile。

### W5-DATA3-F2（新 FAIL，高）— Grabbing Bungee 升到槽50后，附着命中/解冻粒子仍画在它下面

**原版**：命中僵尸的弹片不是独立的低层世界粒子，而是 `theZombie->AddAttachedParticle(aPosX,aPosY,aEffect)`（`PvZ/Lawn/Projectile.cpp:911-931`）。`Zombie::AddAttachedParticle`（`Zombie.cpp:8349-8363`）把粒子挂到 zombie；`Zombie::Draw` 在画完 body 后在同一个 render item 后段 `AttachmentDraw(...)`（`Zombie.cpp:6332-6345`，另见 `Zombie.cpp:4608-4624` 的 ICE_TRAP_RELEASE 也走 AddAttachedParticle）。因此无论 Bungee 自身层是 GRAVE 还是 PROJECTILE，**附着粒子都跟在该 Bungee body 之后、在其上**；它不会掉到 Bungee 后面的普通僵尸命中槽。

**项目现状**：R54 `ActorRenderOrderRules.cs:82-83` 让 `BungeeProjectileLayer=true` 时 root Z=`RowBandZ.Projectile(row)`=row*100+50（row2=250）。但附着命中粒子仍由 `LevelRuntime.Particles.cs:234-248` 的 `SpawnProjectileHitParticles(projectile,...,zombie)` 调 `_projectileParticles.Spawn(kind,...,projectile.Row,zombie.Handle,zombie.X,zombie.Y)`；渲染层是按行固定 `ProjectileParticlesRow_{row}`，Z=`RowBandZ.HitParticle(row)=row*100+45`（`RowBandZ.cs:46,65`，`ProjectileParticleLayerRules.cs:71-84`；代码内 `HighestActorSlot=14` 的“above every same-row actor”假设已被 R54 Bungee=50 打破）。row2：hit layer **245 < Bungee250**，即命中特效先画、Bungee后画覆盖它。
同根因的关联静态点：`ActorSimulation.cs:288-300` 的冰冻到期附着 `ICE_TRAP_RELEASE` 事件用 `ActorRenderOrderRules.ZombieEffectZ(actor,0)`；该 helper `ActorRenderOrderRules.cs:61-63` 对非 Dancer 一律 row*100+10（row2=210），现也低于 Bungee250。源 `Zombie.cpp:4617-4624` 的释放粒子是 AddAttachedParticle，在 body 后画；故解冻特效会成为同类的背后绘制。

**fresh 独立实窗复现（800×600 /1280×720 同值）**：5-1 Battle，用真实选卡/`SelectBattleCard`+`TryPlantSelected(0,2)`把 Cabbage-pult 种在预置盆(0,2)；spawn Z_21，置合法 `AtBottom,targetCol=5,row2,X440` 并 `rt.Step()`，实际经 `StealTarget` 进入 Grabbing 且 rootZ=250（此路径当前由 F1 误升级；正向抓到植物同样会到槽50）。随后把该 Bungee 的 `IceTrapTicks=10000`，仅用于在合法的 Grabbing 窗口内保持状态不升空；让 Cabbage-pult 按真实 Shooter/Projectile 流程自然瞄准并发射。285 tick 内 Bungee HP **450→410**（Cabbage 40伤），`ProjectileParticles.SpawnedEffects 0→1`、`ActiveEffects=1`、`ActiveParticles=7`、`RenderItems(Row=2)=7`；同一时刻 `actorZ=250`，`ProjectileParticlesRow_2.ZIndex=245`，gap=5。原文：
```text
W5R3 HIT_BUNGEE guard=285 alive=True hp=410/450 phase=7 ice=9715 actorZ=250 hitLayerZ=245 hitLayerName=ProjectileParticlesRow_2 spawnedBefore=0 spawnedNow=1 active=1 activeParticles=7 hitRenderItemsRow2=7
W5R3 FINDING HIT_LAYER health=410 hitLayerZ=245 bungeeZ=250 gap=5
```
证据：`work\w5-review3-data\runs\r3_800\run.log:179-181`、`r3_1280\run.log:179-181`；截图 `r3_800_grabbing_bungee_hit.png`（真窗，目标纸靶/绳/被命中Bungee）。该实跑用真实弹道和实际粒子系统；`IceTrapTicks` 仅保持一个 R52 已验证可冻结的合法 Grabbing 状态以延长弹道观察窗，未改 RNG/血量/粒子坐标或绘制层（层序从实际节点读）。

**独立性/影响/修法**：F2 不依赖 F1 的空目标错误：正向抓取由 fresh R49 日志 `grabZ=250` 已证，只要 Bungee 真正抓到植物也会进入 slot50；Cabbage 在 Grabbing 可合法命中（实跑 HP 变化），因此命中粒子必然落在245。Bungee 是 5-1 allowed/强制 intro 敌人，Grabbing 又是其可受伤窗口，故这是可见的正式交互层问题，应按 G3/G6 FAIL。修法需让 Bungee 的附着特效（至少 projectile splat、ICE_TRAP_RELEASE 及其他 `ZombieEffectZ` 附着特效）随其当前 Bungee 层重新定位/在 body 之上（同时不压过下一行/更高层），并更新 `ProjectileParticleLayerRules` 的“above all actor”旧假设；回归必须覆盖 Grabbing Bungee 命中后真实粒子层>Bungee root、解冻后释放粒子层>root，而不仅是作者探针现有 Z_07 命中。

## 4. 范围 / 未证（本席不打绿的部分）

1. 本席是数据/预览席；未逐项重审视觉/音频/机制全部行为。对 R54 的已测 preview/row4/RNG/正向层/影子X结论仅限上面列出的值；另两席的独立结论由 lead 汇总。
2. 未重建整条 1.0.0.1051 启动 RNG 到绝对原始 baseline；R54 的 RNG PASS 是“相对项目预览流，补回/去除正确的分支抽后与作者预期和下一消费者一致”，源分支逐行已核。前第二轮已记录项目旧式启动顺序差异，不将591宣称为所有原版启动函数的绝对种子输出。
3. 非屋顶旧预览的 row4 源规则被 R54 明确冻结未改（`LevelRuntime.Advance.cs:353-356`）；这是 old golden 兼容取舍，非本轮 5-1 FAIL，也不视为旧40关已全量通过。5-2..5-10仍 pending，未冒认。
4. 未重跑所有 W1–W4 逐帧视觉/音频探针；本席已跑 build/Core/validate/gates/capability/selftest/golden、双窗R49、R175、四个旧预览/RNG/提示/4-10真窗回归，结果见 §1。

## 5. 证据索引

- 仓库内本报告：`docs/INDEPENDENT_W5_M1_REVIEW3_DATA_R141.md`（唯一新增）。
- 主仓基线日志：`D:\all\项目\DSH工作区\work\w5-review3-data\build.log`、`core.log`、`validate-data.log`、`coordinate-gate.log`、`levelid-gate.log`、`capability-check.log`、`selftest-1-1.log`、`save-golden.log`、`levels-sha256.txt`。
- 作者 R49 fresh：`D:\all\项目\DSH工作区\runs\w5rev3data_r49_800\run.log`、`...\runs\w5rev3data_r49_1280\run.log`（61/0、same digest）。
- 旧回归：`runs\w5rev3data_previewrng45\run.log`、`...r129pool\run.log`、`...r119hint\run.log`、`...r159_410\run.log`、`...r175_800\run.log`。
- 独立 scratch 探针（仓库外、基于 HEAD 全量复制，仅添加 `src/Dev/W5Review3DataProbe.cs/.tscn`）：`D:\all\项目\DSH工作区\work\w5-review3-data\scratchproj`；脚本 `work\w5-review3-data\run-scratch.ps1`；构建 `work\w5-review3-data\scratch-build.log`。探针退出1是 §3 两个 source-expectation FAIL（其 8 项预检/预览 PASS，2 FAIL 即这两个新 finding），不是脚本/崩溃失败。
- 关键实跑：`work\w5-review3-data\runs\r3_800\run.log:85,166,174-181,194` 与 `runs\r3_1280\run.log` 同位置；截图 `work\w5-review3-data\runs\r3_800\r3_800_grabbing_bungee_hit.png`、`...\r3_1280\r3_1280_grabbing_bungee_hit.png`。
