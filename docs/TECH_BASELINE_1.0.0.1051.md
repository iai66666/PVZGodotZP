> **部分历史（pre-level-runtime-rebuild）**：旧 Simulation/BattleScene 已删除；数据与常量仍有效，
> 运行时入口见 `docs/LEVEL_SCENE.md`。

# 1.0.0.1051 技术基线（公开版）

> 本文只记录**事实、公式与数据来源**，不含原版素材、文本或第三方实现代码。
> 适用代码：`src/Core`、`src/Data`、`src/Simulation`（纯 .NET，无 Godot 依赖）。

## 1. 基准版本

| 项 | 值 |
| --- | --- |
| 玩法/数值基准 | Plants vs. Zombies **1.0.0.1051 EN** |
| 中文文本/字体 | 1.0 汉化第二版 图鉴加强（同为 1.0.0.1051 的民间汉化） |
| 逻辑帧率 | **100 Hz**（10 ms/tick） |
| 逻辑画布 | 800×600（4:3） |

本地基准文件的 SHA-256（用于确认数据来源一致）：

- EN `PlantsVsZombies.exe`：`9397CA2DC3A4560EBA5F87AEF40FD800786BA0312716729CCBDBDA185ABEE27D`
- CN `PlantsVsZombies.exe`：`678016E417CD55F1F19D7EABB6F2B7E6B87146BE107DB1179A61985078004F7A`

## 2. 时间模型

- 固定步长：`1 tick = 10 ms`，100 tick/秒。
- 所有玩法计时（卡片冷却、波次、啃食、产阳光）使用**整数 tick**。
- 渲染使用上一 tick 与当前 tick 的插值；动画/帧序列仍按 tick 推进。

实现：`SimClock`（累加器 + `Alpha`），`SimConstants.TickRate = 100`。

## 3. 棋盘几何

9 列 × 5 或 6 行。

| 常量 | 值 |
| --- | --- |
| 第 0 列 x | 40 |
| 列宽 | 80 |
| 第 0 行 y | 80 |
| 行高（白天/夜晚/屋顶） | 100 / 100 / 85 |
| 行高（泳池/浓雾） | 85 |
| 行数 | 白天/夜晚/屋顶 5；泳池/浓雾 6 |
| 屋顶斜坡 | 第 0..4 列，每列 +20 px |
| 屋顶高地 | 第 4..8 列，y −30 |

```
x = 40 + gridX * 80

白天/夜晚: y = 80 + gridY * 100
泳池/浓雾: y = 80 + gridY * 85
屋顶:      y = 70 + gridY * 85 + (gridX < 5 ? (5 - gridX) * 20 : 0)
           高地（gridX >= 4）再 y -= 30
```

僵尸在屋顶的行 y 随 x 变化：

```
y = GridToPixelY(8, row) + (x < 440 ? (440 - x) * 0.25 : 0)
```

1-1 是唯一的单行教学关：逻辑网格仍是 5 行，但只有 **0-based row 2** 可种植/出怪（y = 80 + 2×100 = 280，实测草皮 y=277..377），并且只有该行一个割草机；1-2 起 5 行全开。数据层用 `LevelDef.PlayableRows` 表示，空列表表示全部行。

实现：`BoardGeometry`、`BoardLayout`。像素→格子的屋顶逆变换采用与上式严格互逆的形式；原版参考实现此处存在 20 px 不对称，**待原版实测确认**。

## 4. 渲染排序

单一 z 值，按行分层：

```
z = row * 10000 + layer + offset
```

| 层 | 值 |
| --- | --- |
| Ground | 200000 |
| Plant | 302000 |
| Zombie | 303000 |
| Boss | 304000 |
| Projectile | 305000 |
| LawnMower | 306000 |
| Particle | 307000 |
| Top | 400000 |
| Fog | 500000 |
| UiTop | 700000 |
| AboveUi | 800000 |
| ScreenFade | 900000 |

同 z 时原版按对象指针序；本项目改用稳定的 `EntityId`（Kind → Slot → Generation）排序，保证确定性。

实现：`ZOrder`。

## 5. 核心数值（已核对）

| 项 | 值 |
| --- | --- |
| 植物基础生命 | 300 |
| 坚果 / 高坚果 / 南瓜头 | 4000 / 8000 / 4000 |
| 大蒜 / 地刺王 | 400 / 450 |
| 豌豆 / 卷心菜 / 西瓜 / 冰西瓜 | 20 / 40 / 80 / 80 |
| 普通僵尸生命 | 270 |
| 路障护甲 | +370 |
| 铁桶护甲 | +1100 |
| 撑杆僵尸生命 | 500 |
| 巨人僵尸生命 | 3000 |
| 僵尸啃食 | 4 HP / 4 tick = 100 DPS |
| 寒冰减速 | 速度 ×0.4 |
| 初始阳光 | 50；1-1 为 150 |
| 阳光产出 | 向日葵 25 / 小阳光 15 / 大阳光 50 |
| 卡片冷却档位 | 750 / 3000 / 5000 tick（7.5 / 30 / 50 s） |

植物与僵尸的完整表见 `src/Data/GameData/*.json`。

## 6. 波次数据

- 50 关波数表（4/6/8/10/…）存放于 `waves.json`，仅用于兼容校验。
- 每关完整定义（地形/行、初始阳光、首波、卡槽 SEED id、允许僵尸、点数预算、教学状态机）存放于 `src/Data/Levels/{id}.json`，格式见 **docs/LEVEL_FORMAT.md**（schema v2）。
- 首波倒计时：一般 1800 tick；1-2 首次游玩 5000 tick、重玩 1800 tick（`firstCountdownReplay`）。
- 出怪算法已逆向并数据化：每波基础点数 `wave/3+1`；旗帜波先塞普通/旗帜再乘关卡倍率；登场、最后一波补齐与剩余点数写入 `budgets[]`（见 `docs/WAVE_SYSTEM_1.0.0.1051.md`）。
- 1-1 为 **4 波（1/1/1/2 只普通僵尸，无旗帜）**；1-2 为 6 波，末波含旗帜僵尸。

## 7. 植物解锁

冒险模式可用种子数：

```
n = (area - 1) * 8 + sub
sub >= 10 -> n -= 2
else sub >= 5 -> n -= 1
n = min(n, 40)
可用种子 = SeedType 枚举前 n 个
```

1-1..1-10 的结果已写入 `src/Data/Levels/*.json` 的 `seedBank.seeds`（显式 SEED id；当前按 seedIndex 顺序取前 N 个，原版解锁/选卡顺序待进度系统）。

## 8. 随机数

- 原版使用 624 字 Mersenne Twister（MT19937），每次输出后 `& 0x7fffffff`（31 位）。
- 本项目 `Mt19937.NextUInt32()` 保持标准 32 位序列（公开参考向量校验）；游戏内 `NextBelow`/`NextFloatRange` 使用 31 位掩码：`Rand(n)=rand31()%n`，`RandFloat(r)=rand31()/2147483647.0*r`。
- 波次/行/x/类型/阳光共用同一序列；ZombieInitialize 的随机（叫声、速度、动画）需与波次序列分离，才能与 wave-re 的 spawn 测试向量逐项对齐。
- 关卡种子（原版）：玩家 ID + 棋盘随机种子 + 通关次数×101 + 关卡号；用于关卡级 RNG。

## 9. 数据文件与校验

| 文件 | 内容 | 数量 |
| --- | --- | --- |
| `plants.json` | 种子索引、成本、冷却、子类、出手间隔、生命、伤害、弹道 | 49 |
| `zombies.json` | 类型索引、出怪点数、解锁关、最早波、权重、生命/护甲 | 33 |
| `waves.json` | 50 关波数（兼容校验） | 50 |
| `Levels/*.json` | 每关完整定义（schema v2，见 `docs/LEVEL_FORMAT.md`） | 50 |

加载入口：`GameDataLoader.LoadEmbedded()`（嵌入资源，可用 `--level-file` / `--level-dir` 覆盖）；`--validate-levels` 单独校验后退出。启动时校验结构/枚举/范围、SEED 与 ZOMBIE 引用、关卡序号连续性、`waves.count` 与兼容表一致性。

数据来源：对本地合法持有的 1.0.0.1051 安装做**只读静态提取**，并经社区资料交叉验证；未使用或分发任何原版素材。

## 10. 战斗模拟（vertical-sim）

- **Step 顺序**：plants → zombies → projectiles → coins → mowers → cards → wave director → 胜负判定 → 清理死亡实体。
- **阳光**：1-1 初始 150；天空首次 `rand(425,700)`，之后 `min(950,425+n*10)+rand(275)`；天空阳光 x∈[100,649]、落点 y∈[300,549]、下落 0.67 px/tick；落地后 750 tick 消失；点击收集 +25。向日葵 `rand(2350,2500)` tick 产 25。
- **种植**：卡片成本/冷却/选中、格子占用、铲子、白天 5 行、扣阳光；卡片冷却按 `rechargeTicks` 起算。
- **植物**：豌豆/寒冰/双发（150 tick，20 伤；双发第二颗延迟 15 tick）、向日葵、坚果（仅血量）、樱桃（1200 tick，1800 伤，3×3）、土豆雷（1500 tick 武装，接触爆炸）、大嘴花（咬 30 tick，消化 4200 tick）。未实现植物走 no-op 接口。
- **僵尸**：普通/旗帜/路障/撑杆/铁桶；速度 0.23–0.37（旗帜 0.45、撑杆 0.66–0.68）；护甲先于本体扣血；啃食 4 HP/4 tick；撑杆跳 60 tick、落点 `plant.X-100`。
- **子弹**：3.33 px/tick，同 lane 命中；寒冰附加 1000 tick 减速（×0.4）。
- **波次**：首波 1800（1-2 首次 5000）；普通 2500+rand(600)；旗帜后 4500；大波 750；血量阈值 `rand(0.5,0.65)`；同 tick 生成；x=780+rand(40)（旗帜波 +40）；随机行；≤50；最后一波补齐；1-1 为 4 波、无旗帜。逐波预算/强制/补齐由 `LevelPlan.Waves.Points.Budgets` 提供（`WaveDirector` 最终接入待办，见 `docs/LEVEL_FORMAT.md` §18）。
- **胜负**：最后一批僵尸清空 → 胜；僵尸越过 x=-40 且该行无推车 → 负；推车在 x<40 触发，3.33 px/tick 碾压。
- **表现层事件**（`SimEventType`，`SimEvent.Source/A/B/C`）：

| 事件 | Source | A | B | C |
| --- | --- | --- | --- | --- |
| SunSpawned | 阳光实体 | x | y | 价值 |
| SunCollected | 阳光实体 | 价值 | — | — |
| PlantPlaced | 植物 | 种子索引 | 列 | 行 |
| PlantRemoved | 植物 | 被吃 0/1 | 种子索引 | — |
| ZombieSpawned | 僵尸 | 类型 | 行 | 来自波次 |
| Shoot | 植物 | 子弹类型 | — | — |
| Hit | 僵尸 | 伤害 | 剩余本体血 | 伤害来源 |
| ZombieDied | 僵尸 | 类型 | 行 | — |
| MowerTriggered | 推车 | 行 | — | — |
| WaveStarted | — | 波次 | 数量 | 是否旗帜 |
| HugeWave | — | 波次 | — | — |
| Explosion | 植物 | 中心 x | 行 | — |
| Chomp | 大嘴花 | 僵尸类型 | 行 | — |
| LevelWon | — | 关卡 | — | — |
| LevelLost | — | 僵尸类型 | 行 | — |

- **未实现/待确认**：断头（掉头）视觉与无头行走未建模（表现层 TODO，行为不变）；魅惑掉头未实现（1-10 无催眠菇）。
- **近似值/TODO**：双发第二颗 15 tick、大嘴花 30/4200、撑杆 60 tick 与落点均为估算；原版随机行使用平滑权重（当前均匀）；旗帜后 4500 与大波 750 尚未与原版逐帧对拍；魅惑“掉头”未实现（1-10 无催眠菇）。

## 11. 未确认项（实现前需原版对拍）

1. 屋顶像素→格子的逆变换（见 §3）。
2. 关卡种子公式（`playerId + boardRandSeed + finishedAdventure*101 + level`）的动态确认；MT19937 的 31 位掩码与取模已确认。
3. 气球僵尸 20 点生命、Boss 40000/60000 的模式区分，以及部分非射手植物的伤害。
4. 图标/图鉴排序索引字段的语义。
5. 每关“允许僵尸矩阵”（33×50）与逐波预算已全部写入关卡 JSON（1-10 最终提案，11-50 来自 CSV/矩阵/波数，共 886 波）；仍需用原版 golden 继续对拍 spawn 行/偏移。
6. 波次逐波预算已数据化（1-10）；`WaveDirector` 最终消费 `budgets/forced/missing`、行平滑权重与 spawn RNG 分离仍需与原版 golden 对拍。
7. 大嘴花/双发/撑杆的时序为社区常识估算，未逐帧确认。

## 12. 参考来源

- PvZ Wiki（中文）：<https://wiki.pvz1.com/>
- 植僵工具箱·数据结构：<https://pvz.tools/memory/>
- PvZ-Portable（LGPL，仅参考公开事实）：<https://github.com/wszqkzqk/PvZ-Portable>
- PvZ Toolkit（GPL，仅参考公开偏移/API 文档）：<https://github.com/lmintlcx/pvztoolkit>

本项目代码为 MIT；上述项目代码未复制进本仓库。
