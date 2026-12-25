> **数据仍有效 / 运行时已迁移**：旧 WaveDirector 已删除；新 LevelRuntime 1-1 直接消费 budgets，
> 其余关卡迁移见 `docs/LEVEL_SCENE.md`。以下是 1.0.0.1051 反编译证据摘要。

# 出怪系统规范（PVZ 1.0.0.1051）

> 本文是从 **1.0.0.1051 可执行文件静态反编译** 得到的事实与公式，用于 `LevelLoader` / `WaveDirector` 的数据驱动实现。
> 不含原版代码、素材或长文本；伪代码为本项目自行整理。

## 1. 证据与版本

| 项 | 值 |
| --- | --- |
| 主分析文件 | `popcapgame1_p1.exe`（EN 1.0.0.1051 解包版，3,007,800 B，SHA-256 `F5D947BB…3388A`） |
| 交叉文件 | 中文 1.0.0.1051 解包版（SHA-256 `678016E4…04F7A`）；两版 `.data` 完全相同，`.text` 仅 1,122 字节差异 |
| 工具 | Ghidra 11.0.3（x86:LE:32）+ capstone 5 |
| 关键函数 | `PickZombieWaves` @ `0x4092E0`、`UpdateZombieSpawning` @ `0x413D00`、`SpawnZombieWave` @ `0x412EE0`、`PickZombieType` @ `0x40D8A0`、`PickRowForNewZombie` @ `0x40DC50`、`AddZombieInRow` @ `0x40DDC0`、`GetIntroducedZombieType` @ `0x40D6F0`、`CanZombieSpawnOnLevel` @ `0x40D660`、`SetTutorialState` @ `0x414E00` |

## 2. 静态数据结构

| 数据 | 位置 | 结构 |
| --- | --- | --- |
| 每关波数 | `0x6A34E8` | `int32[50]` |
| 僵尸定义 | `0x69DA88` | stride 28 B：`value, startingLevel, firstAllowedWave, pickWeight, namePtr, typeTag, reanimId` |
| 允许关卡矩阵 | 类型表 `0x6A35B0`，允许值 `0x6A35B4` | 33 × `{int type; int allowed[50];}`，总 stride 204 B（51 int） |
| 当前关允许表 | `Board+0x54D4` | `bool[33]`（初始化时由矩阵填充） |
| 出怪表 | `Board+0x6B4` | `int32[100][50]`，`-1` 结尾 |
| 波数 | `Board+0x5564` | int |
| 当前波 | `Board+0x557C` | int（已生成的波数） |
| 波倒计时 | `Board+0x559C` | int |
| 倒计时起始 | `Board+0x55A0` | int |
| 大波倒计时 | `Board+0x55A4` | int |
| 下一波血量阈值 | `Board+0x5594` | int（-1 未设） |
| 本波初始血量 | `Board+0x5598` | int |
| 教学状态 | `Board+0x5584` | int |
| 行最近出怪波 | `Board+0x5F0` | `int32[6]`（初始 -100） |
| 行权重数组 | `Board+0x654` | 6 × 16 B（item + weight + 平滑字段） |
| 棋盘随机种子 | `Board+0x561C` | int |

## 3. 每关波数

`gZombieWaves[50]`：

```
1-1..1-10 : 4, 6, 8, 10, 8, 10, 20, 10, 20, 20
2-1..2-10 : 10, 20, 10, 20, 10, 10, 20, 10, 20, 20
3-1..3-10 : 10, 20, 20, 30, 20, 20, 30, 20, 30, 30
4-1..4-10 : 10, 20, 10, 20, 20, 10, 20, 10, 20, 20
5-1..5-10 : 10, 20, 20, 30, 20, 20, 30, 20, 30, 30
```

- 冒险模式二周目（`finishedAdventure>0` 且非首通）：波数 <10 → 20；否则 +10。
- 冒险 2-5/其他特殊模式有独立分支；1-10 范围只需上表。

## 4. 每波点数预算（核心公式）

```
base = wave / 3 + 1                     // 首通冒险；整数除法

if isFlagWave:
    plainNormals = min(base, 8)
    points = int(base * 2.5)
    add plainNormals × ZOMBIE; points -= 1 per normal
    add FLAG_ZOMBIE;           points -= 1

points *= levelPointMultiplier
```

旗帜波判定：

```
level 1: 永不旗帜
firstPlay && numWaves < 10: wavesPerFlag = numWaves
otherwise:                   wavesPerFlag = 10
isFlagWave(w) = (w % wavesPerFlag == wavesPerFlag - 1)
```

### 1-10 允许类型（来自 33×50 矩阵）

| 僵尸 | value | pickWeight | 允许关卡 |
| --- | --- | --- | --- |
| ZOMBIE | 1 | 4000 | 1-10 |
| FLAG_ZOMBIE | 1 | 0 | 仅旗帜波显式加入 |
| CONEHEAD_ZOMBIE | 2 | 4000 | 3-10 |
| POLE_VAULTING_ZOMBIE | 2 | 2000 | 6,7,9,10（**1-8 不出现**） |
| BUCKETHEAD_ZOMBIE | 4 | 3000 | 8-10 |

### 关卡点数倍率（首通冒险）

| 关卡 | 倍率 |
| --- | --- |
| 1-5, 3-5 | ×4 |
| 1-10, 2-10, 3-10, 4-10 | ×3 |
| 5-5 | ×2 |
| 其他（含 1-1..1-4, 1-6..1-9） | ×1 |

> 这一组倍率是 1.0.0.1051 二进制中的关卡索引分支；社区重实现（GOTY 基准）未包含，属于**原版差异**，需在移植中显式保留。

## 5. 固定追加与最终波（严格顺序）

`PickZombieWaves` 对每一波按以下顺序执行，扣点也在同一步发生：

1. 普通波：`points = wave/3 + 1`。
2. 旗帜波：`plain=min(base,8)`；`points=int(base*2.5)`；随后加 `plain` 只普通（每只扣 1），再加 1 只旗帜（扣 1）。
3. `points *= 关卡倍率`。
4. **新僵尸登场**：取 `startingLevel == 当前关` 的第一个类型（1-1/1-2 为无）；在 `wave == numWaves/2` 或最后一波追加 1 只，并扣 value。
5. **5-10**：最后一波额外追加 1 只巨人（类型 23），扣 10 点。
6. **最后一波补齐**（仅冒险）：按类型 0..32 升序，若该类型在本波计数为 0、不满足 `CanZombieSpawnOnLevel` 或为雪人则跳过；否则追加 1 只并扣 value。
7. **迷你游戏 Column**：wave%10==5 加 10 只梯子；wave%10==8 加 10 只小丑；wave 19 加 3 只巨人、wave 29 加 5 只巨人（1-10 不涉及）。
8. 随机补足。

> 注意第 2 步的普通/旗帜成本发生在倍率之前；第 4-6 步的扣点在倍率之后。若顺序颠倒，1-5/1-10 的预算会明显偏移。

## 6. 随机补足（剩余点数）：顺序、权重、上限

```
while points > 0 and waveCount < 50:
    candidates = []
    for type in 0..32 ascending:
        if allowed[type] and firstAllowedWave[type] <= wave+1 and value[type] <= points:
            candidates.append((type, pickWeight[type]))
    roll = Rand(sum(weights))
    cumulative = 0
    for (type, weight) in candidates ascending:
        cumulative += weight
        if roll < cumulative: chosen = type; break
    add chosen; points -= value[chosen]
```

- **选择顺序**：类型索引 0..32 升序；每轮只调用 **1 次** `Rand(sumWeights)`。
- **权重**：冒险模式直接用 `pickWeight`；没有“最近出现过”惩罚，也没有普通/路障的额外上限（这些分支只在生存模式/特殊模式）。
- **上限**：单波最多 50 只；`points` 可因最后一只扣成负数，循环随即停止。
- 若没有候选（所有 value 都大于 points），`PickZombieType` 走 fallback；正常关卡不会进入该分支。

`PickZombieType`（冒险模式）在允许类型中按**原始 pickWeight** 加权：

| 僵尸 | value | 权重 | 起始关 | 最早波 |
| --- | --- | --- | --- | --- |
| ZOMBIE | 1 | 4000 | 1 | 1 |
| FLAG_ZOMBIE | 1 | 0（仅旗帜波显式加入） | 1 | 1 |
| CONEHEAD_ZOMBIE | 2 | 4000 | 3 | 1 |
| POLE_VAULTING_ZOMBIE | 2 | 2000 | 6 | 5 |
| BUCKETHEAD_ZOMBIE | 4 | 3000 | 8 | 1 |

过滤条件：`allowedLevels[type][level-1] != 0`、`firstAllowedWave <= wave+1`、`value <= points`。生存模式的权重削减/上限分支不适用于 1-10。

## 7. 波次节奏

初始化：

```
countdown = 1800
if 1-2 且首通: 5000
if 生存模式且 stage>0: 600
huge = 0; healthToNext = -1
```

每 tick（仅 Playing、非教学阻塞状态 1/2/3/13）：
if huge > 0:
    huge -= 1
    if huge == 0: NextWaveComing(); countdown = 1  # 原版 fall through 到下面的 countdown--（同tick出波）
    elif huge == 725: 播 hugewave 音效  # 原版也 fall through
    else:
        (huge == 400 时播 music burst)
        return
countdown -= 1
if countdown > 200 and countdownStart-countdown > 400
   and totalHealth(currentWave-1) <= healthToNext:
       countdown = 200
if countdown == 5 and isFlagWave(currentWave):
    huge = 750; return
if countdown == 0:
    SpawnWave()  # 函数内先 mCurrentWave++（本表变量随之为下一波）
    healthWaveStart = totalHealth(currentWave-1)
    if 是最后一波: ...
    else if isFlagWave(currentWave) 且非 WallnutBowling/LastStand: # currentWave已自增，指向即将来的 NEXT wave
        healthToNext = 0; countdown = 4500
    else:
        healthToNext = int(randFloat(0.5,0.65) * healthWaveStart)  # 即使 0 血也照样先抽这一随机数
        countdown = 2500 + rand(600)
        // 小僵尸/Column/LastStand 分支为 750；Wall-nut Bowling(1-5) 走本 else（r139 修复）
    countdownStart = countdown

`NextWaveComing` 只负责音效/最终波提示；真正生成在所有僵尸创建完成后。

## 8. 生成与位置

- **整波同 tick 生成**：遍历 `mZombiesInWave[currentWave][0..49]`，遇 `-1` 停止。
- 每只僵尸：
  - 行：`PickRowForNewZombie` 加权选择；
  - x：`780 + Rand(40)`；若该波为旗帜波再 `+40`；
  - 旗帜波包含显式 `FLAG_ZOMBIE`（权重 0，仅旗帜波加入）。
- 行权重（1-10 全为草地）：

```
delta = currentWave - lastMoweredWave[row]   // 初始 -100
delta < 2  -> 0.01
delta == 2 -> 0.5
delta > 2  -> 1.0
```

> 行选择使用 Board+0x654 的 6 项平滑数组；每项 `{item, weight, a, b}`，初始 `a=b=0`。

```
scale = 1 / sum(weight[i])
s_i = Smooth(weight[i] * scale, a_i, b_i)
roll = RandFloat(sum(s_i))
选第一个累计 s_i > roll 的行（否则行 5）
Smooth(w,a,b):  // PvzpCommon.cpp:180-195 PvzpCalcSmoothWeight（R142 修正）
    if w < 1e-6: return 0
    expected1 = 1/w; expected2 = expected1*2
    advanced1 = a+1-expected1; advanced2 = b+1-expected2
    factor1 = 1 + advanced1/expected1*2   // 等价于 2*w*(a+1)-1
    factor2 = 1 + advanced2/expected2*2   // 等价于 w*(b+1)-1
    t = clamp(factor1*0.75 + factor2*0.25, 0.01, 100)
    return w*t
更新: 所有 weight>0 的行 a+=1,b+=1; 选中行 b=a; a=0

> R142 旧笔记的公式抄成了错误实现：旧式把 a 放分母（刚选行反而更重）。源式是刚选行 a=0 被压到 0.01 下限、久未选行随 a/b 增大而恢复；同 seed 配对的源码式重放源式相邻同排约 1.285%，旧错式约 13.265%。当前测试 oracle 与 float32 操作顺序已与 PvzpCalcSmoothWeight 对齐。
```

每只僵尸只调用 **1 次** `RandFloat`（行选择）；随后 `Rand(5)` 决定 variant、`Rand(40)` 决定 x。原版 `ZombieInitialize` 在 x 之后还会消耗 RNG（groan/速度/动画），完整逐帧复现需一并建模；本文的 test vector 是 WaveDirector 自身 RNG 流。

> 1-10 只有 5 行：row 5 的 `CanSpawn` 为 false、权重恒 0；6 行关卡/隐形食脑者 row5 特判不在本轮数据内。

## 9. 随机数

- 引擎：MT19937，624 字状态；每次输出 `& 0x7fffffff`，返回 31 位无符号数（0..2^31-1）。
- `Rand(n)` = `rand31() % n`（无符号除法余数）。
- `RandFloat(range)` = `rand31() / 2147483647.0 * range`（结果在 0..range）。
- 波次生成与生成位置使用**同一全局 RNG**；种子来自应用启动随机种子（时间）。若要逐 tick 复现，必须保存/恢复 RNG 状态并按相同调用顺序执行。

## 10. 1-1 教学脚本（精确）

- 初始阳光 150；卡槽仅 PEASHOOTER。
- 教学状态 1/2/3 会阻塞 `UpdateZombieSpawning`（状态 13 也阻塞）。
- 第一次种植后进入状态 3：设置**天空阳光倒计时 = 200**。
- 需要种下 **2 个豌豆射手**（`plants >= 2`）才进入状态 4。
- 状态 4：设置 `zombieCountdown = zombieCountdownStart = 100`，解除阻塞。
- 4 波：1 / 1 / 1 / 2 只普通僵尸；无旗帜、无其他类型；最后一波第 2 只由补齐规则加入。
- 教学期间阳光生成在第一次种植前不推进；首次天空阳光为第一次种植后 200 tick。
- **1-2**：首通首波倒计时 5000；重玩 1800（`firstCountdownReplay`）。教学状态 5/6/7 不阻塞出怪。

> 社区 GOTY 重实现使用 400/99；1.0.0.1051 原版为 **200/100**，以本文为准。

## 11. 数据文件与字段（LevelLoader 读取）

数据样例位于本机：`work/pvz_research/wave-re/data/levels/1-5.json`（1-1..1-10 各一份）。

> **这些字段已并入项目 schema v2**：`waves.points.pointMultiplier`、`waves.points.budgets[]`（逐波 base/flag/强制/补齐/spendBudget）、顶层 `firstCountdownReplay`、`tutorial.requiredPlants`/`blockSpawningStates`/`onEnter` 计数。
> 关卡文件位于 `src/Data/Levels/*.json`，加载/校验/解释见 **docs/LEVEL_FORMAT.md**；`WaveDirector` 的最终消费接入仍待办。

```json
{
  "schemaVersion": 1,
  "version": "1.0.0.1051",
  "levelId": "1-5",
  "levelIndex": 5,
  "area": 1,
  "sub": 5,
  "background": "day",
  "rows": 5,
  "startingSun": 50,
  "seedBank": { "availableSeedCount": 4, "seedIds": ["PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT"] },
  "firstWaveCountdownTicks": 1800,
  "firstWaveCountdownTicksReplay": 1800,
  "wavesPerFlag": 8,
  "numWaves": 8,
  "pointMultiplier": 4,
  "allowedZombies": ["ZOMBIE", "CONEHEAD_ZOMBIE"],
  "zombieWeights": { "ZOMBIE": 4000, "CONEHEAD_ZOMBIE": 4000 },
  "pacing": {
    "zombieCountdownNormalTicks": 2500,
    "zombieCountdownRandomTicks": 600,
    "zombieCountdownAfterFlagTicks": 4500,
    "hugeWaveCountdownTicks": 750,
    "healthThresholdMin": 0.5,
    "healthThresholdMax": 0.65,
    "earlyAdvance": { "minElapsedTicks": 400, "minRemainingTicks": 200, "countdownJumpTicks": 200 }
  },
  "spawnRules": { "xBase": 780, "xRandom": 40, "flagWaveXBonus": 40, "maxZombiesPerWave": 50 },
  "waves": [
    {
      "index": 0, "isFlag": false, "basePoints": 1, "plainNormals": 0,
      "pointsAfterFlag": 1, "pointMultiplier": 4, "pointsAfterMultiplier": 4,
      "introZombie": null, "forcedZombies": [], "missingZombies": [],
      "pointsAfterMissing": 4, "spendBudget": 4
    }
  ]
}
```

运行时应使用 `forcedZombies`（顺序：普通旗帜波补充 → 旗帜 → 登场 → 5-10 巨人）、`missingZombies`、`spendBudget` 与全局权重生成；`spendBudget` 是补齐后的剩余点数，随机补足直到点数 <=0 或 50 只。

## 12. 1-10 预算总表（首通，spendBudget/波）

| 关卡 | 波数 | 旗帜周期 | 倍率 | spendBudget/波 |
| --- | --- | --- | --- | --- |
| 1-1 | 4 | 无旗帜 | 1 | 1,1,1,1 |
| 1-2 | 6 | 6 | 1 | 1,1,1,2,2,2 |
| 1-3 | 8 | 8 | 1 | 1,1,1,2,0,2,3,1 |
| 1-4 | 10 | 10 | 1 | 1,1,1,2,2,2,3,3,3,3 |
| 1-5 | 8 | 8 | 4 | 4,4,4,8,8,8,12,10 |
| 1-6 | 10 | 10 | 1 | 1,1,1,2,2,0,3,3,3,1 |
| 1-7 | 20 | 10 | 1 | 1,1,1,2,2,2,3,3,3,5,4,4,5,5,5,6,6,6,7,5 |
| 1-8 | 10 | 10 | 1 | 1,1,1,2,2,0,3,3,3,0 |
| 1-9 | 20 | 10 | 1 | 1,1,1,2,2,2,3,3,3,5,4,4,5,5,5,6,6,6,7,1 |
| 1-10 | 20 | 10 | 3 | 3,3,3,6,6,6,9,9,9,15,12,12,15,15,15,18,18,18,21,19 |

> 表中已扣除旗帜波普通/旗帜成本、登场僵尸与最终波补齐成本；实际每波数量还取决于随机补足。

### 1-1 / 1-2 精确组成（唯一类型为普通）

| 关 | 波次组成 |
| --- | --- |
| 1-1 | `Z` / `Z` / `Z` / `Z,Z`（共 5 只，无旗帜） |
| 1-2 | `Z` / `Z` / `Z` / `Z,Z` / `Z,Z` / `Z,Z,FLAG,Z,Z`（共 12 只） |

## 13. 可复现测试向量

数据文件：`work/pvz_research/wave-re/data/test_vectors.json`；生成脚本：`work/pvz_research/wave-re/tools/reference_wave.py`。

- 边界：`composition` 的 seed 是 **PickZombieWaves 入口** 的 MT19937 种子；`spawn` 的 seed 是 **SpawnZombieWave 入口** 的种子。
- `composition` 只依赖波次生成：每轮随机补足调用 1 次 `Rand(sumWeights)`；不涉及行/位置。
- `spawn` 是 WaveDirector 组件流：每只僵尸依次调用 `RandFloat`（行）、`Rand(5)`（variant）、`Rand(40)`（x）；不包含原版 `ZombieInitialize` 后续的 groan/速度/动画 RNG。
- 行平滑数组从 `a=b=0` 开始；`lastMoweredWave[row]` 初始 -100。

1-1（类型确定，spawn seed=`0x5EED0101`）：

| 波 | 类型 | 行 | x |
| --- | --- | --- | --- |
| 0 | Z | 0 | 810 |
| 1 | Z | 1 | 806 |
| 2 | Z | 1 | 804 |
| 3 | Z | 3 | 812 |
| 3 | Z | 3 | 784 |

1-3（composition seed=12345）：`[Z] [Z] [Z] [CONE] [CONE] [CONE] [CONE,Z] [Z,Z,Z,FLAG,CONE,Z]`；对应 spawn 见 JSON。

## 14. 未确认/近似

1. 全局 RNG 的种子来源与存档是否保存 RNG 状态（需动态验证）。
2. 点数浮点截断使用 `int()` 截断（MSVC 转换），需原版回放确认边界值。
3. 关卡 11-50 的逐波预算/允许矩阵/波数已并入项目 `src/Data/Levels/*.json`（来源 `level_point_budgets.csv` / `allowed_levels_matrix.json` / `wave_counts.json`，共 886 波）；`plainNormals/pointsAfterFlag/pointsAfterMultiplier/introZombie` 为迁移脚本推导的记账字段。
4. 教学 UI/箭头/提示文本、`ZombieInitialize` 的 groan/速度/动画 RNG 不在本规范内。
