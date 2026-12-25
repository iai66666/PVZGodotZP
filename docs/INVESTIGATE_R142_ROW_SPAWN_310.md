# R142 调查：3-10 僵尸反复刷同一行（WaveRowPicker 平滑权重）

- Timeline: `tree-e9fc03cd373e4dd5` / `bug-310-row-bias-investigation`
- 调查方式：只读源码对照 + 仓库外纯逻辑确定性重放；**未改产品/测试，未 commit**。
- 仓库快照：接单时实际 `git rev-parse HEAD` 为 `71b86a3`（`7253ad9` 在历史中）；关键文件 `023ae3a..HEAD` 无 diff，故下面的行号同时适用于生产基准 `023ae3a`。
- 本报告只新增本文件。

## 1. 结论（按优先级）

1. **确认根因：`WaveRowPicker.SmoothWeight` 的平滑公式不是指定原版源码的公式，第一项方向写反，导致“刚选过的行”没有被强压低，反而产生连抽。** 现有实现与 `PvZ-Portable` 的 `PvzpCalcSmoothWeight` 不等价（`src/Simulation/WaveRowPicker.cs:147-158` 对 `PvZ-Portable/src/PvzpLib/PvzpCommon.cpp:180-195`）。同 seed、同类型表、同过滤条件配对重放 2,048 局：当前同波内相邻同排率 **13.265%**，按源式重实现为 **1.285%**（约 **10.3 倍**）；同波出现连续三只同排的对局比例 **84.72% vs 1.03%**；整场最长连排 **7 vs 3**。
2. **3-10 的两个“放大器”是原版也有的设计，不是偏差源**：SNORKEL / DOLPHIN 只能落水行 2、3；BOBSLED 不能下地且无冰时 1 只展开成 4 只 NORMAL。这两点让错误的平滑公式更容易被肉眼看到（极端样本是多名不同种僵尸连续落 row 3），但源/ours 的资格表和替换数量一致，不应为了消观感而改它们。
3. **其余候选原因未发现可复现偏差**：composer 类型顺序/权重、forced/missing 顺序、RNG 种类与每只一抽、行资格过滤、推车保护、终波水池冒怪、传送带供卡、雾/3-10 专属脚本均不能解释该现象。详见第 4 节。

## 2. 根因证据：两份 SmoothWeight 不是同一个函数

### 2.1 原版源码（任务指定 PvZ-Portable 1.0.0.1051 基准）

`PvZ-Portable/src/PvzpLib/PvzpCommon.cpp:180-195`：

```cpp
float aExpectedLength1 = 1.0f / aWeight;
float aExpectedLength2 = aExpectedLength1 * 2.0f;
float aAdvancedLength1 = aLastPicked + 1.0f - aExpectedLength1;
float aAdvancedLength2 = aSecondLastPicked + 1.0f - aExpectedLength2;
float aFactor1 = 1.0f + aAdvancedLength1 / aExpectedLength1 * 2.0f;
float aFactor2 = 1.0f + aAdvancedLength2 / aExpectedLength2 * 2.0f;
float aFactorFinal = std::clamp(aFactor1 * 0.75f + aFactor2 * 0.25f, 0.01f, 100.0f);
return aWeight * aFactorFinal;
```

等价简式：`factor1 = 2p(last+1)-1`，`factor2 = p(second+1)-1`（p 为归一化后的权重；源码自己的注释也给出这两个化简式）。`last` 大的行 factor 增大，即很久没抽到的行提高权重；选中的行在 `:230-243` 先被清零 `last=0`，因此会被压低。

### 2.2 我们的实现

`src/Simulation/WaveRowPicker.cs:147-158`：

```csharp
var factor1 = (weight / ((lastPicked + 1f) - weight)) * 2f + 1f;
var factor2 = (((secondLastPicked + 1f) - weight * 2f) / (weight * 2f)) * 2f + 1f;
```

即 `factor1 = 2p/(last+1-p)+1`、`factor2 = (second+1)/p-1`。**第一项把 `last` 放进了分母：`last` 越大因子越小，方向与原版相反；第二项的分子分母/尺度也与源式不同。** 两式不是浮点舍入级差异，而是不同的概率模型。

数值例子（float32，经实际 `WaveRowPicker.SmoothWeight` 和源式对照实现计算，p=1/6）：

| 状态 | ours | 源式 |
|---|---:|---:|
| 初始：last=0, second=0 | 0.383333 | 0.001667 |
| 首次抽中后：选中行 last=0, second=1 | 0.633333 | 0.001667 |
| 同上：未选中行 last=1, second=1 | 0.606061 | 0.001667 |

也就是说首次选中后，ours 的选中行权重（0.6333）**反而略高于**其他行（0.6061）；源式则把选中行压到原始权重 ×0.01 的下限，随后才逐步恢复。ours 仍然不是均匀随机（长跑行边际次数看似均衡），但会把本该“打散”的序列变成**成串/成簇**，正好符合“格外喜欢反复刷同一行”的主观感受。

### 2.3 为什么现有测试没抓住

`tests/PVZGodotZP.Core.Tests/WaveRowPickerR40Tests.cs:19-25` 的 `ReferenceSmoothFactor` 逐字复刻了同一个错误公式，`:92-103` 把 `1/6*2.3` 当正确值；`:208-252` 只要求 5 行相邻同排率落在 `0.08..0.185`，注释还写“measured ~0.148 vs uniform 0.20”当成 spread 证据。这个测试 oracle 与实现同错，且阈值宽到把明显聚簇当通过。这里不是测试失败，而是测试把错误锁住了。既有笔记 `docs/WAVE_SYSTEM_1.0.0.1051.md:208-214` 也抄了同一错误式，修复时需一并更新。

## 3. 确定性重放：确为“同排簇聚”，不是全程偏某一行的边际 bias

### 3.1 方法

仓库外临时 C# 验证程序直接引用产品 `PVZGodotZP.Core.dll`（`WaveRowPicker`、`WaveBudgetComposer`、`GameDataLoader`、`ActorCatalog`、`Mt19937`），使用 3-10 的真实 30 波数据与 7 种 allowed zombies，完整复刻 `LevelRuntime.Waves.SpawnWave` 的行选择分支：

- 阵容种子 `0x31000000 + i`，第 i 局的行 RNG 独立用 `0x71000000 + i`（i=0..2047）；两侧（当前 vs 源式）使用**同一对种子**和同样的实际展开后 spawn 顺序。独立行流是为了隔离算法差异；不代表某一实机存档的逐抽轨迹。
- 每只：先按真实 type 的 PoolCapable/PoolOnly/RequiresIceRow 及 wave<5 水行规则算 eligible；`BOBSLED` 在 3-10 无冰（传送带池没有 ICE_SHROOM）按 runtime 展开成 4 只 NORMAL；每只一次行抽。未触发割草机（无 mower 写入）。终波后 200 tick 的水池冒怪不经过平滑数组，单独在第 4 节检查。
- 源式对照 `SourceRowPicker` 按 `PvzpCommon.cpp:180-243` 原样重写，使用相同的 6 行、相同 wave/filter、相同 raw weight 规则，仍然**每只一次 `NextFloatRange`**。没有换 RNG，两侧每次重放后 `StateHash` 都相等（2048 局 `rngStateMismatch=0`，spawn 数 `countMismatch=0`）。

> 注：本统计不是启动 Godot 800x600，也不包含预览/传送带卡选取/僵尸初始化等其它共享 RNG 消费者；那些只会移动“抽到哪个数”的流位置，不能制造下面这种 10 倍的相邻同排概率差异。若要求某一实机种子逐只完全对齐原版，仍需另做全 RNG 消费者的金标对拍。

### 3.2 结果（2,048 局 / 575,897 只实际 spawn）

| 指标 | 当前 `WaveRowPicker` | 按源式重实现 |
|---|---:|---:|
| 总 spawn（含 4×NORMAL 替换） | 575,897 | 575,897 |
| 行边际次数 row0..5 | 92,695 / 92,637 / 102,815 / 102,546 / 92,459 / 92,745 | 93,624 / 93,395 / 100,948 / 100,863 / 93,470 / 93,597 |
| 行边际占比 | 16.10 / 16.09 / **17.85 / 17.81** / 16.05 / 16.10 % | 16.26 / 16.22 / **17.53 / 17.51** / 16.23 / 16.25 % |
| 整场相邻同排（跨波界也计入） | 76,616 / 573,849 = **13.351%** | 7,334 / 573,849 = **1.278%** |
| 同波内相邻同排（肉眼最容易看到） | 68,244 / 514,457 = **13.265%** | 6,610 / 514,457 = **1.285%** |
| 同波内连续三只同排位置数 | **3,898** | **21** |
| 至少出现一次同波三连同排的对局 | **1,735 / 2,048 = 84.72%** | **21 / 2,048 = 1.03%** |
| 整场最长连续同排 | **7** | **3** |

解读：

- **边际分布几乎一样**（水行 2/3 略多是因为 PoolOnly，只差约 0.3 个百分点）。不是“某一行被全局偏置”造成；问题是**序列相关性/连排簇**。
- 同波相邻同排从源式 1.285% 到当前 13.265%（约 10.3×），三连同排位置数约 185.6×。当前 84.72% 的对局至少出现一次同波三连同排；2048 局最坏一串 7 只同一行。
- 规则过滤和刷怪替换两侧完全一致，因此差异只能来自 picker 的权重函数。

### 3.3 隔离验证（不含 3-10 的池过滤/多类型/bobsled）

对 6 行全可用、无 mower、无 filter、同一 `Mt19937(0x71000000)` 连续做 100,000 次配对抽取（当前 `WaveRowPicker.Pick` vs 源式）：

- 当前：相邻同排 `12,201/99,999 = 12.201%`，行次数 `[16705,16691,16666,16671,16607,16559]`；
- 源式：相邻同排 `384/99,999 = 0.384%`，行次数 `[16662,16648,16689,16683,16638,16680]`。

六行无过滤下也差约 31.8×，说明不需要依赖 3-10 的水池/类型规则，公式本身就能解释；3-10 的规则只是把它放大成肉眼明显的连排。

### 3.4 可复现的极端样本

使用 `compSeed=0x31000408`、`rowSeed=0x71000408`（第 1032 组），3-10 的第 23 波（0-based wave 22）：

- 当前 `WaveRowPicker` 从 ordinal 151 起连续 7 只选 **row 3**：`3,3,3,3,3,3,3`；
- 这 7 只类型依次为 `Z_12,Z_02,Z_12,Z_12,Z_12,Z_12,Z_12`（SNORKEL、CONEHEAD、5×SNORKEL），**并非同一 zombie type 特判**，共享的平滑数组把它们全连在一起；
- 同一 types/同一 seed/同一过滤给源式 picker：`3,5,2,3,3,2,3`（仍会有小概率重复，但不会长串）；
- 该样本只是从 2048 中挑出的极端演示；总体量级以 3.2 节全量统计为准。

## 4. 3-10 出怪行选择全路径核对

### 4.1 3-10 数据本身就是普通 30 波点预算，没有专属出怪脚本地

`src/Data/Levels/3-10.json:11-21`：pool 6 行、playableRows=[0..5]；`:32-39` allowed 7 种（ZOMBIE/CONEHEAD/BUCKETHEAD/SNORKEL/ZOMBONI/BOBSLED/DOLPHIN）；`:42-54` mode=points、30 波、flags=[9,19,29]；`:55-507` budgets；`:640-715` conveyor 配置。所有 `introZombie=null`；只有 flag 的 forced、终波的 missing。当前 `src/Level/LevelRuntime.Waves.cs` 无 `3-10` 字面量行选择分支，`LevelRuntime.cs:195` 的 `ComposeSchedule` 对 3-10 与其它 points 关共用同一实现。

原版：`Board::InitZombieWaves` 调 `PickZombieWaves`（`PvZ-Portable/src/Lawn/Board.cpp:600-797,1211-1226`），先 flag 强制普通+旗帜、再 intro/5-10 特判、终波 `PutInMissingZombies`、再按点预算加权选类型；`SpawnZombieWave`（`:4923-4979`）遍历已预生成 `mZombiesInWave[mCurrentWave]` 并调用 `AddZombie`。原版没有 3-10 专属行选择脚本，`PickRowForNewZombie` 对所有关共用（`:2574-2623`）。

### 4.2 波次 composer / forced / missing / 权重次序

- 我们的 `WaveBudgetComposer.ComposeSchedule`（`src/Simulation/WaveBudgetComposer.cs:72-90`）在 `LevelRuntime` 构造时一次预生成（`src/Level/LevelRuntime.cs:153-197`）；每波把 `ForcedZombieTypeIndices` 前放、`MissingZombieTypeIndices` 后放，再按 `AllowedZombieTypeIndices` 升序 + `PickWeight` 总权 `NextBelow(totalWeight)` 逐只扣点（`WaveBudgetComposer.cs:225-270`）。
- 原版 `PickZombieType`（`Board.cpp:2427-2511`）也是按 enum 顺序累加 `mPickWeight`，用 `PvzpPickFromWeightedArray` 一次 `Rand(totalWeight)`；3-10 首通无 survival 权重衰减、无 intro；费用/首允许波/权重用 `Zombie.cpp:83-116` 和 `Challenge.h:263-269,271-...` 即可。
- **量化排除**：我独立按原版 `PickZombieWaves` 写了硬编码 3-10 原版权重/费用的 oracle（7 种、`[4000,4000,3000,2000,2000,2000,1500]`、费用 `[1,2,4,3,7,3,3]`、首允许波 `[1,1,1,10,10,10,10]`、flags每10、终波 missing），对 `0x31000000..0x310003FF` 的 **1,024 个 compSeed** 与产品 `ComposeSchedule` 的比较 **0 mismatch**（每 seed 的 30 波完整类型列表一致；覆盖 flags wave9/19/29、终波 missing、intro 无）。因此当前不是 composer ordering/少抽/多抽类型造成。
- 两方每次类型随机补足都是一次 31-bit 抽样并扣 `value`；forced/missing 不消耗随机数。此部分无需改。

### 4.3 行资格与水池限制（3-10 最重要）

原版 `RowCanHaveZombieType`（`Board.cpp:2519-2572`）与 `Zombie::ZombieTypeCanGoInPool`（`Zombie.cpp:8284-8303`）：

- 3-10 是 StageHasPool；水行是 row2、row3。
- `mCurrentWave < 5` 时水行只允许 PoolOnly（SNORKEL/DOLPHIN），其它类型只落 land rows 0,1,4,5；wave>=5 后普通/cone/bucket/flag/snorkel/dolphin 可落全部6行，但 ZOMBONI/BOBSLED 不能落水。
- `BOBSLED` 还要求该行 `mIceTimer[row] !=0`（`:2555-2558`）。3-10 的传送带池只有 LILY_PAD/SQUASH/THREEPEATER/TANGLE_KELP/JALAPENO/SPIKEWEED/TORCHWOOD/TALL_NUT，没有 ICE_SHROOM，开局 `mIceTimer` 全0，所以 bobsled 始终不能真正落行。
- 我们的 `RowCanHaveZombieType`（`src/Level/LevelRuntime.Waves.cs:180-203`）按 `ActorDefinition.PoolCapable/PoolOnly/RequiresIceRow` 和 water = BoardGeometry.IsWaterRow 实现同样规则；3-10 数据检查：ZOMBIE/CONEHEAD/BUCKETHEAD poolCapable=true，SNORKEL/DOLPHIN poolOnly=true，ZOMBONI poolCapable=false，BOBSLED requiresIceRow=true。与源枚举一致。`Plan.PlayableRows=[0..5]`。
- 我们的 `PickWithRowFilter`（`WaveRowPicker.cs:178-186`）把不允许行 raw=0，且只更新 raw>0 行的 last/second，与源 `PickRowForNewZombie` 中 `mRowPickingArray[aRow].mWeight=0` + `PvzpUpdateSmoothArrayPick` 的 `mWeight>0` 更新匹配。
- **结论**：3-10 的水池/前5波限制不是 bug，且两侧相同；它使 wave<5 只有4个 land 行可选、PoolOnly 永远只有2个水行可选，降低“换行空间”，但不解释为何当前 13.3% vs 源式1.3%。

### 4.4 BOBSLED 的 4×NORMAL 回退（放大，不是差异）

- 源 `Board::SpawnZombieWave`（`Board.cpp:4955-4960`）发现 bobsled 且 `CanAddBobSled()` 假时，循环 `MAX_ZOMBIE_FOLLOWERS=4` 次 `AddZombie(ZOMBIE_NORMAL)`，每一次都走普通 `PickRowForNewZombie` + 初始化 RNG。
- ours `LevelRuntime.Waves.cs:257-290` 同样生成 `fallbackCount=4` 只 NORMAL；`ActorCatalog` 给的 Z_14 `requiresIceRow=true, spawnFallbackActorId=Z_01, spawnFallbackCount=4`。无冰时 bobsled 全部走此分支，4倍放大该次错误行分布的机会。
- **附带发现（非本 bug 根因）**：ours fallback 在第274行调用的是无 filter 的 `_rowPicker.Pick`，而源 `AddZombie(NORMAL)` 会先按 NORMAL 的 `RowCanHaveZombieType` 过滤。就 3-10 而言 bobsled 的 `FirstAllowedWave=10`，最早 wave index9，此时 normal 已经允许全部6行，所以两者选行域/结果一致；这条 latent 差异不造成 3-10 偏差，不建议和本修复混改。

### 4.5 终波水池冒怪 / fog 路径

- 源 `SpawnZombieWave` 末波后置 `mRiseFromGraveCounter=200`（`Board.cpp:4969-4972`），`UpdateZombieSpawning` `:5286-5293` 到0调 `SpawnZombiesFromGraves`；后者 `:4860-4873` 对 StageHasPool 直接 `SpawnZombiesFromPool`。
- 源 `SpawnZombiesFromPool`（`:4738-4791`）对 3-10 取 aCount=3；候选是 x=5..8,y=2..3 的8格各 weight=10000，抽中后 weight=0（不放回），每次 `AddZombieInRow(type, gridY, currentWave)` **不调用 `PickRowForNewZombie`、不计入平滑 last/second**。即终波冒出的3只只可能行2/3，行间独立于平滑数组。
- ours `LevelRuntime.GraveRise.cs:223-240` 的池分支直接走 `SpawnZombiesFromPool`；`LevelRuntime.IceTrap.cs:67-114` 用相同的 x=5..8/y2..3、8格×10000、抽中置0、`PickWeightedIndex` 对应原 `PvzpPickFromWeightedGridArray` 一次 Rand(total) 减法；`SpawnZombieActor` 仍正常消耗初始化 RNG；不更新 `_rowPicker`。3-10 `poolRise.count=3`，`Plan.PoolRiseZombies` 为 NORMAL/CONEHEAD/BUCKETHEAD（原版源码称 PAIL），权重 4000/4000/3000，同源 `PickGraveRisingZombieType` 的 NORMAL/CONE/PAIL 顺序。
- `StageHasFog` 在原版只控制 fog 时间/offset（`Board.cpp:1296-1299,1547-1551`），`PickZombieWaves/SpawnZombieWave/PickRowForNewZombie` 无 fog 分支；3-10 的 `terrain.kind=pool`，所以终波走 pool 不是 sky/roof。ours fog 也只在 `LevelRuntime.Advance` 的视觉计时；未见 fog 专属出怪行逻辑。
- **结论**：池冒怪确实天然容易看到同行（只有2/3行，3只体量小），但原版同样如此，且它根本不碰造成差异的 `mRowPickingArray`；不是本 bug 的 source-vs-ours 原因。

### 4.6 传送带（conveyor）

- 3-10 的 conveyor 只决定供卡：`Challenge::UpdateConveyorBelt`（`Challenge.cpp:1377-1405` 起）调用 `mSeedBank->UpdateConveyorBelt`，随后用 `PvzpWeightedArray` 选 SeedType，并 `AddSeed` 到 seed bank；这条函数没有 `AddZombie`/行选择。
- ours `LevelRuntime.Modes.cs:662-758` 的 `TrySpawn` 同样只算卡权重→ `_host.NextRandom(total)` → `AddCard`，写 `_battleCards`；`LevelRuntime.Waves.cs` 的僵尸 plan 不读卡带状态。传送带会占用/移动共享 RNG 流位置（`NextRandom`），但不会改变每只僵尸行选择的权重；本次统计直接用独立行RNG，故不受卡带流影响。

### 4.7 其它容易怀疑但已排除的项

| 怀疑项 | 核对结果 |
|---|---|
| 不同 RNG / 行抽多抽少 | 两侧同一 31-bit MT19937 输出；原 `MTRand::Next()` 就返回 `&0x7fffffff`，`Rand(float)`=`(float)((double)next/0x7fffffff*range)`（`PvZ-Portable/src/SexyAppFramework/misc/MTRand.cpp:142-193`），ours `Mt19937.cs:54-87` 同；源 `PickRowForNewZombie` 每次恰好1次 `RandFloat`，ours `PickCore`/`PickWithRowFilter` 每次恰好1次 `NextFloatRange`。配对重放每次状态一致。**不是 RNG 不同/多抽少抽**。 |
| x>=240 限制行后重选 / rows eligible 重试 | 指定源与 ours 的 `PickRowForNewZombie`/`WaveRowPicker.Pick*` 都无 x 参数，也没有 x 条件重抽或 rejection loop；先按类型过滤出 weights，再一次加权抽。全源搜索 `ChooseZombieSpawnRow` 无此函数；`PickRowForNewZombie` 另一次调用是 `Zombie.cpp:9813` 的 BossSpawnAttack，3-10 无 Boss。 |
| 未加权 / 全均匀 | 常规 wave 类型加权（`NextBelow(totalWeight)`）和行加权（`NextFloatRange(totalSmooth)`）都在；只有 rake 强吸（无随机）和池冒怪等权格（原版也等权）不使用平滑数组。当前问题不是退化为均匀，而是权重函数错误。 |
| 同类型 special case / 一个 type 固定行 | 源、ours 都是所有类型共享同一个 6 项 `mRowPickingArray`，无“同 type 连续重置/同 type 同行”分支；极端7连样本类型混合（5只 SNORKEL、1 CONE、1 DOLPHIN），排除 type-specific 原因。 |
| 推车后的0.01/0.5保护 | 源 `Board.cpp:2599-2619` 与 ours `WaveRowPicker.cs:129-139,212-224` 阈值/`lastMoweredWave`均对齐；普通冒险不触发 continuous final 的 bypass。本统计为未推车基线；推车只会压低该行权重，不会制造当前这种短程成串。 |
| 预设/3-10 特殊脚本/fog wave | 3-10 无额外脚本；数据是通用 points。fog 无生成分支。`Board.cpp:600-797` 的关卡分支只有通用 flag/intro/5-10；源3-10无 intro。compose oracle 1024 seed 零差异。 |

## 5. 修复建议（本次没有实施）

1. 把 `WaveRowPicker.SmoothWeight` 的两个 factor 改成上方 `PvzpCalcSmoothWeight` 的原始运算次序（最好保留 float32），并删掉注释里错误公式。最小改动示意：

```csharp
if (weight < SmoothWeightEpsilon) return 0f;
var expected1 = 1f / weight;
var expected2 = expected1 * 2f;
var advanced1 = lastPicked + 1f - expected1;
var advanced2 = secondLastPicked + 1f - expected2;
var factor1 = 1f + advanced1 / expected1 * 2f;
var factor2 = 1f + advanced2 / expected2 * 2f;
var t = Math.Clamp(factor1 * 0.75f + factor2 * 0.25f, 0.01f, 100f);
return weight * t;
```
2. 同步修正 `WaveRowPickerR40Tests.ReferenceSmoothFactor` 及 `1/6*2.3` 预期，否则改实现会被当前同错 oracle 判失败。测试应断言源式的数值向量、初始权重近下限、首次抽中后选中行明显低于未选中行；不要保留 `0.08..0.185` 这种把聚簇当 spread 的验收区间。
3. 加一条逻辑回归（无需 Godot）：`WaveRowPicker(6,[0..5])` 同 seed 连续抽 N≥数万次，相邻同排率应落源式量级（本机 100,000 次 0.384%，不是当前12.2%）；再用 3-10 配对重放断言同波相邻同排率≈1.3%、而非≈13.3%。
4. 保持每只一次 `NextFloatRange`、保持 filter 更新规则、composer/终波池冒怪/bobsled 资格不动；上述单项改动不会改变任何 RNG 状态位置（仅改变累计权重）。修复后重新跑 3-10 全量统计确认而非只看一个 seed。
5. 若要完全忠于指定源码，另可记录/评估两个非主因的边界差异：源 `PvzpPickFromSmoothArray` 累计循环为 `k<count-1`，无break时回 k=5；ours 多走了 `smooth>0` 判断和 `lastPositive` 兜底。3-10 的 eligible 集（普通全6/land全4/pool-only2）在正常非零 roll 下等价，Rand31 恰好0的边界概率约 1/2^31，不是本问题。

## 6. 验证物料与限制

- 仓库外临时验证程序：`D:/all/项目/DSH工作区/work/r142_row_investigation/`（未改项目；它引用的是产品编译 DLL 的当前代码）。
- 关键可复现实验参数：行统计 2048 局，`compSeed=0x31000000+i`, `rowSeed=0x71000000+i`；composer oracle 1024 seed `0x31000000+i`；隔离6行 100000 picks seed `0x71000000`；极端7连 `compSeed=0x31000408`,`rowSeed=0x71000408`, wave22, ordinal151。
- 未做：Godot 实机 800x600 画面统计、整局所有共享 RNG 消费者（预览、传送带卡选、僵尸 Initialize、天气/卡池）逐位金标、割草机触发后的全流程。它们不影响上述“公式差异→连排概率”的受控对照，但若负责人要给出特定存档原版逐只完全一致，需要在该专用基准上再对全 RNG 流。
- 产品/测试未修改；本次只写入此研究文档。
