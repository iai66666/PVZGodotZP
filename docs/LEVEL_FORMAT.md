# 关卡 JSON 格式（schema v2/v3）

> 状态：**格式与解释器已落地**。每关一个 JSON 文件 + 关卡解释器。内置关卡作为资源编入 Core，改内置数据需要重新编译；`--level-file` / `--level-dir` 是无需重编译的覆盖入口（仍需重启进程）。
> 数据来源：`src/Data/Levels/*.json`；字段与 wave-re 的 Ghidra 逆向提案一致（`work/pvz_research/wave-re/data/level_definition_proposal`）。
> **当前状态（r99）**：哪些关可路由、schema 分布与角色实现数以 [docs/CURRENT_CAPABILITIES.md](CURRENT_CAPABILITIES.md) 为准。下文个别逐关迁移进度（如“1-1..1-4 已升 v3”“其余 v2”）是早期阶段记录，已过时。

## 1. 目标与原则

- **每关一文件**：`src/Data/Levels/{id}.json`（当前 50 关，`1-1.json` … `5-10.json`）。
- **一个解释器**：`LevelInterpreter` 把 JSON 翻译成 `LevelPlan`；`World`/`WaveDirector`/表现层只消费 `LevelPlan` 或 `LevelDefinition`。
- **禁止按关卡 id 分支**：任何"1-1 才这样""1-2 首次这样"的规则都必须落在 JSON 字段里。
- **版本化**：加载器当前接受 `schemaVersion` 为 `2` / `3`（最新为 `3`）；其他版本会被拒绝并报出文件与字段路径。`schemaVersion` 只声明 JSON 形状，不单独决定可路由（§10.2）。
- **严格字段**：未知字段、缺失必需字段、非法枚举值、越界数值、悬空引用都会在启动/加载时失败，错误可定位。

## 2. 文件、加载与覆盖

| 来源 | 说明 | 优先级 |
| --- | --- | --- |
| 嵌入资源 | `PVZGodotZP.Data.Levels.{文件名}.json`（Core 项目通配嵌入） | 最低 |
| `--level-dir=<目录>` | 目录下所有 `*.json`，按文件名排序；每关一个文件 | 中 |
| `--level-file=<文件>` | 单个关卡文件 | 最高 |

- 覆盖键是 `index`：后加载的同 `index` 定义整体替换先前定义；合并后 `id` 必须全局唯一。
- 加新关卡：放一个 `index = 51`（或任意未占用序号）的 JSON 即可；关卡序号在最终数据集中必须从 1 连续。
- 命令行（`--` 之后为用户参数）：

```powershell
godot --path . -- --validate-levels                       # 校验全部关卡后退出（0=通过，1=失败）
godot --path . -- --level-file=D:/mods/6-1.json           # 单文件覆盖
godot --path . -- --level-dir=D:/mods/levels              # 目录覆盖
godot --path . -- --level-file=D:/mods/6-1.json --validate-levels
```

- 导出包同样可用：`PVZGodotZP.exe -- --validate-levels`。
- 代码入口：`LevelLoader.Load(new LevelLoadOptions { FilePath = ..., DirectoryPath = ... })`；`GameDataLoader.LoadEmbedded(levelOptions)`。
- `LevelLoader.ConfigureExternalOverrides(file, dir)` 供 Boot 写入进程级覆盖；测试请直接用 `LevelLoadOptions`，避免静态状态串扰。

## 3. 错误格式与校验时机

- 加载/结构校验：`LevelLoader.Load`（JSON 语法、未知/缺失字段、枚举、范围、目录内 id 唯一、`nextLevel` 引用）。
- 跨表引用校验：`GameDataLoader.Validate`（SEED 必须存在于 `plants.json`，ZOMBIE 必须存在于 `zombies.json`，关卡序号连续，`waves.count` 与 `waves.json` 兼容表一致等）。
- 错误行格式：`来源#JSON路径: 描述`，例如：

```text
res://src/Data/Levels/1-8.json#$.waves.points.budgets[5].pointsAfterMissing: pointsAfterMissing -2 outside -1000000..1000000
D:/mods/6-1.json#$.waves.points.zombiePool: pool strategy allowedZombies requires a non-empty allowedZombies list; use "autoByStartingLevel" ...
```

- 未知字段由 `JsonUnmappedMemberHandling.Disallow` 拒绝；缺失必需字段由 `[JsonRequired]` 拒绝（带行号/字节偏移）。
- 必需字段：`schemaVersion`、`index`、`id`、`area`、`sub`、`terrain`、`startingSun`、`seedBank`、`waves`；`terrain.kind`、`seedBank.mode`、`waves.mode/count/firstCountdown` 为语义必填。

## 4. 顶层字段

| 字段 | 类型 | 默认 | 说明 |
| --- | --- | --- | --- |
| `schemaVersion` | int | 必填 | 加载器接受 `2` / `3`；新关卡与携带 v3 字段的关卡写 `3`。它只声明 JSON 形状，不单独决定可路由（见 §10.2） |
| `index` | int | 必填 | 1 起，关卡序号；数据集内连续 |
| `id` | string | 必填 | 稳定 id，推荐 `{area}-{sub}`，全局唯一 |
| `area` / `sub` | int | 必填 | 大关/小关；用于 UI 与存档 |
| `type` | string | `adventure` | 关卡模式：`adventure` / `tutorial`（见 §12） |
| `handler` | string | 空 | 玩法 handler；空 = 与 `type` 相同 |
| `capabilities` | object? | `null` | schema v3 可选的可执行能力声明；`levelScene` 必须显式 `true` 才允许共享 LevelScene 路由执行，缺省/false 表示数据可加载/解释但保持 pending（§10.2） |
| `displayName` | string | 空 | 显示名；空 = 使用 `id` |
| `terrain` | object | 必填 | 地形与行（§5） |
| `fog` | object? | `null` | **r141** schema v3 雾数据块：`enabled`（`Board::StageHasFog`）、`leftColumn`（`Board::LeftFogColumn` 0..8，enabled=true 时必填）、可选 `rollInTick`（CutScene roll-in 起始 tick；缺省按原版公式推导）、可选 `fogTimeTicks`（CutScene mFogTime，缺省 1400 于默认 mower 550 的 fog 关）。`enabled=true` 只允许 `terrain.kind=fog`；schema v3 且 terrain kind=fog 时必须显式写该块（4-10 Stormy Night 写 `enabled:false`）。详见 §11.4 |
| `startingSun` | int | 必填 | 初始阳光（0..9999） |
| `coinDropEnabled` | bool | `true` | 通用掉币数据开关（`LevelDefinition.CoinDropEnabled`，`LevelRuntime.RequestZombieLoot` 入口读取）。`false` 时本关所有 `Zombie::DropLoot` 请求在抽共享随机数之前直接返回：不抽 `Rand(30000)`、不掉银/金币/钻石、不触发 Whack 太阳窗，钱包不变；奖励包掉落不受影响。现数据：`1-1`..`1-10` 为 `false`（原版首轮 1-x 不掉币门槛以数据表达，不按关卡 id 分支），`2-1`..`2-10` 为 `true`，未实装 `3-1`..`5-10` 保持原值 `true`。r119：同一开关也是 `Board::CanDropLoot()` 的通用数据代理，控制关卡结束时未触发小推车→金币（`Board::UpdateLevelEndSequence`，正常奖励关从奖励包收取后的 FadeOutLevel 起算；无奖励数据的关卡仍由 `WinLevel` 起同一 600 tick white fade；3-4 自 r132 起按原版走车钥匙奖励）：自 fade 第 200 tick 起每 40 tick 取最下方未触发 mower（`Running`/`Finished` 不算；PoolCleaner 同规则），在 `(mowerX+40, rowY+23+40)` 生成 `COIN_GOLD`(内部值 5，Collected 立即飞向钱袋、<12px 到账 +5)，`points.ogg` pitch = `1.059463^clamp(6-未触发数,0,6)`，随后该 mower `Finished` 消失；全流程先于 Phase.Won/AwardScreen |
| `coinDropRule` | object? | `null` | 可选掉币变体（仅 `2-1` 配置）：`firstCoinGuaranteeAfterWave`（int?，当前波次大于该值且尚未出首个币时强制命中）、`firstCoinForcedHit`（int，默认 1000）、`firstCoinUpgradeCostCap`（bool，默认 `false`）、`firstCoinBouncyArrow`（bool，默认 `true`） |
| `skySunEnabled` | bool? | 由地形 | 是否实际倒计时并生成天降阳光；`null` = `StageIsNight`（night/fog）关闭，day/pool/roof 开启。传送带/保龄球/Whack 模式即使为 `true` 也不生成天降；不决定初始化是否抽 RNG |
| `rollInitialSkySun` | bool? | 由地形 | `Board::Initialize` 是否抽一次初始天降倒计时 `425+Rand(276)`；`null` = day/pool/roof 抽、night/fog 不抽（显式 `skySunEnabled:true` 时也抽）。与实际是否生成天降独立，非夜 conveyor/bowling 仍抽 |
| `seedBank` | object | 必填 | 开局卡槽（§6） |
| `allowedZombies` | string[] | `[]` | 本关允许的僵尸 id；点数模式的抽怪池 |
| `waves` | object | 必填 | 波次规则（§7） |
| `firstCountdownReplay` | int | `0` | 重玩首波倒计时；`0` = 与 `waves.firstCountdown` 相同 |
| `tutorial` | object? | `null` | 显式教学状态机（§8） |
| `specialEvents` | object[] | `[]` | 关卡内定时事件（§9） |
| `reward` | object? | `null` | 通关奖励（§10） |
| `completion` | object? | `null` | 通关结算语义；schema v3（§10.1） |
| `nextLevel` | string | 空 | 下一关 id；必须存在于同一数据集 |
| `music` | object | `{}` | 音乐（§11） |
| `ui` | object | `{}` | 文案/贴图（§11） |
| `presentation` | object | `{}` | 背景裁剪、草皮行、胜负贴图等（§11） |

## 5. `terrain`

| 字段 | 类型 | 默认 | 说明 |
| --- | --- | --- | --- |
| `kind` | string | 必填 | `day` / `night` / `pool` / `fog` / `roof` |
| `rows` | int | `0` | 0 = 按地形推导（day/night/roof=5，pool/fog=6）；显式值 1..6 |
| `playableRows` | int[] | `[]` | 可种植/可出怪行（0 起）；空 = 全部行 |

> 1-1 是**单行教学关**：`playableRows: [2]` 写在 JSON 里（wave-re 的波次提案只覆盖出怪数据，所以它给的是空数组；棋盘布局以本项目文件为准）。
> 草坪像素坐标、行高等仍属于 `BoardGeometry`（全局常量），不在每关 JSON 里。

## 6. `seedBank`

| 字段 | 类型 | 默认 | 说明 |
| --- | --- | --- | --- |
| `mode` | string | 必填 | `locked` / `auto` / `chooser` |
| `capacity` | int | `10` | 卡槽上限 1..10 |
| `seeds` | string[] | `[]` | **明确的 SEED id 列表**（locked/auto）；按顺序进卡槽 |
| `chooser.required` | int | — | chooser 模式必选张数 1..capacity |
| `chooser.pool` | string[] | `[]` | chooser 可选卡池；空 = 全部植物 |

- `locked`：固定卡槽，玩家不能换（1-1..1-7 原版固定；`seeds` 按 SeedType 解锁顺序）。
- 1-8..5-10 原版首通进入 `chooser`（`CHOOSE YOUR PLANTS`）；`capacity=10`，无卡槽升级时 `required=6`，`pool` 为当前已解锁的全部 SeedType。
- `auto`：按数据自动填槽，无选卡界面。
- `chooser`：进入选卡界面；`World` 初始卡槽为空，表现层把玩家选择通过 `World.SetCard` 写入。
- 卡槽里只认 SEED id；`availableSeedCount` 这类"数量"字段已废弃。

## 7. `waves`

| 字段 | 类型 | 默认 | 说明 |
| --- | --- | --- | --- |
| `mode` | string | 必填 | `script`（显式脚本）或 `points`（点数预算） |
| `count` | int | 必填 | 波数 1..100 |
| `firstCountdown` | int | 必填 | 首波倒计时（tick） |
| `hugeWave.warningTicks` | int | `750` | 大波预警时长 |
| `hugeWave.triggerAtCountdown` | int | `5` | 倒计时走到该值时触发预警 |
| `hugeWave.warningTextKey` | string | `"ADVICE_HUGE_WAVE"` | 预警期间 HUD 文案本地化 key；空串 = 不显示文字；校验为 1..64 位 `A-Z0-9_`（字母开头） |
| `healthAdvance.*` | object | 见下 | 血量阈值提前推进（仅 points 模式生效） |
| `script[]` | object[] | `[]` | script 模式必填 |
| `points` | object | `null` | points 模式必填 |

### 7.1 script 模式（显式教学/定制波次）

```json
"waves": {
  "mode": "script",
  "count": 2,
  "firstCountdown": 50,
  "script": [
    { "countdown": 50, "zombies": ["ZOMBIE"] },
    { "countdown": 900, "flag": true, "hugeWave": true, "zombies": ["ZOMBIE", "FLAG_ZOMBIE"] }
  ]
}
```

- `script[i].countdown` 是距上一波出怪（第 0 波为开局）的 tick；`script[0].countdown` 必须等于 `firstCountdown`。
- `flag` 决定旗帜僵尸起点 +40、旗帜 UI、大波；`hugeWave` 省略时跟随 `flag`。
- `zombies` 按顺序生成，每波 ≤ 50；`count` 必须等于 `script` 长度，两种模式不能混用字段。

### 7.2 points 模式（1.0.0.1051 原版算法）

| 字段 | 类型 | 默认 | 说明 |
| --- | --- | --- | --- |
| `pointMultiplier` | number | `1` | 关卡点数倍率（原版分支：1-5/3-5 ×4；1-10/2-10/3-10/4-10 ×3；5-5 ×2） |
| `basePoints` | int | `1` | `wave/pointsEveryWaves*pointsStep + basePoints` |
| `pointsEveryWaves` | int | `3` | 点数增长周期 |
| `pointsStep` | int | `1` | 每次增长量 |
| `pointsByWave` | map | `{}` | 逐波覆盖点数（键为 0 起波号） |
| `maxZombiesPerWave` | int | `50` | 每波上限 |
| `flagWaves` | int[] | `[]` | 显式旗帜波号；非空时忽略 `flagWaveEvery` |
| `flagWaveEvery` | int | `10` | 旗帜周期；波数更少时按波数取模；`0` = 无旗帜 |
| `flagPointMultiplier` | number | `2.5` | 旗帜波点数倍率 |
| `flagPlainZombieCap` | int | `8` | 旗帜波先塞普通僵尸的上限 |
| `flagPlainZombie` | string | `ZOMBIE` | 旗帜波先塞的普通僵尸 |
| `flagZombie` | string | `FLAG_ZOMBIE` | 旗帜僵尸；空 = 不塞 |
| `finalWaveAddAllAllowed` | bool | `true` | 最后一波补齐所有允许类型 |
| `introduction` | object | 见下 | 新僵尸登场 |
| `countdown` | object | 见下 | 波次间隔 |
| `zombiePool` | string | `allowedZombies` | 抽怪池策略：`allowedZombies` / `autoByStartingLevel` |
| `budgets[]` | object[] | `[]` | 逐波逆向预算（见 7.3） |

`countdown`：`normal`=2500、`randomRange`=600、`afterFlag`=4500。
`introduction`：`zombie`（空 = 按 `startingLevel == 关卡序号` 自动识别，1-1/1-2 无）、`addAtHalf`=true、`addAtFinal`=true。
`healthAdvance`：`minFraction`=0.5、`maxFraction`=0.65、`floorCountdown`=200、`minElapsedTicks`=400。

旗帜判定优先级：`budgets[].isFlag`（有 budgets 时权威，校验会与 `flagWaves`/`flagWaveEvery` 对账）→ `flagWaves` → `flagWaveEvery`。
大波判定：points 模式 = 旗帜波；script 模式 = `hugeWave ?? flag`。

大波/旗帜波预警：倒计时到 `triggerAtCountdown` 后进入 `warningTicks`（默认 750）冻结期，期间 HUD 显示 `hugeWave.warningTextKey` 的文案（原版 `ADVICE_HUGE_WAVE`：EN “A HUGE WAVE OF ZOMBIES IS APPROACHING!”，CN 原版烘焙字“一大波僵尸正在接近!”）；`huge` 归 0 即隐藏。样式沿用原版 `MessageWidget` HUGE_WAVE：红色填充、HouseofTerror28、x=400 居中、基线 y=330。文案按原版 `REANIM_TEXT_FADE_ON`（`TextFadeOn.reanim`）逐字播 750 tick：进入 0..19 帧（rate 60，2.003→1.001、alpha 0→1，并随字距向内滑入约 0.34s），`mSlideOffTime=文案 UTF-8 字节数+100`（EN 38 字节→138 tick，第 612 tick 开始离场）；离场 19..39 帧（rate 40，最后 4 帧 alpha 1→0，约 0.53s；末段 alpha0 后不可见但周期未结束）；CN 的 U+0001 烘焙整行图是本地化特例，以同一曲线整行淡入缩放/淡出。与教学/关卡 id 无关；`hugewave.ogg` 仍在 huge==725 播放，`huge==0` 才 SIREN/FinalWave。

### 7.3 `budgets[]`（逐波预算，Ghidra 逆向）

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `index` | int | 波号（0 起；数组长度必须等于 `count`） |
| `isFlag` | bool | 是否旗帜波 |
| `basePoints` | int | 本波公式点数 |
| `plainNormals` | int | 旗帜波额外普通僵尸数 |
| `pointsAfterFlag` | int | 加普通/旗帜后的记账点数 |
| `pointMultiplier` | number | 本波实际倍率 |
| `pointsAfterMultiplier` | int | 乘倍率后的记账点数 |
| `introZombie` | string? | 本波登场僵尸（信息字段；实际已并入 `forcedZombies`） |
| `forcedZombies` | string[] | 按顺序强制写入的僵尸 id |
| `missingZombies` | string[] | 最后一波补齐的僵尸 id |
| `pointsAfterMissing` | int | 补齐后的记账点数（可能为负，见下） |
| `spendBudget` | int | 剩余可用于加权抽取的点数（**运行时以此为准**） |

- **消费顺序**（原版）：`forcedZombies` → `missingZombies` → 按 `spendBudget` 加权补足。
- 候选类型按类型索引 0..32 升序，过滤 `allowed` / `firstAllowedWave <= wave+1` / `value <= points`；每次抽取消耗 **1 次** `Rand(权重和)`，累计权重选第一个超过 roll 的候选；抽中后扣 `value`，直到点数 ≤0 或 50 只。
- `pointsAfterFlag/pointsAfterMultiplier/pointsAfterMissing` 是逆向记账轨迹，**允许为负**（强制成本超过预算时，如 1-8 末波），只校验 −1,000,000..1,000,000；`spendBudget` 必须 ≥0。
- 1-1 真实为 **4 波（1/1/1/2 = 5 只普通僵尸）**，没有旗帜波；1-2 为 6 波，末波 `ZOMBIE,ZOMBIE,FLAG_ZOMBIE` + 2 点补足。
- **数据覆盖**：50 关全部有 `budgets[]`（共 886 波）。1-10 来自最终提案；11-50 来自 `level_point_budgets.csv`（608 只 forced、127 只 missing），`allowedZombies` 来自 33×50 允许矩阵，`waves.count` 来自 `wave_counts.json`，全部由 `tools/levelmigrate/migrate_levels.py` 生成。
- CSV **不含** `plainNormals` / `pointsAfterFlag` / `pointsAfterMultiplier` / `introZombie`：迁移脚本按原版公式与 `forcedZombies` 推导这些**记账/调试字段**；运行时（`WaveBudgetComposer`）只消费 `isFlag/forcedZombies/missingZombies/spendBudget`，判定以 CSV 为准。

## 8. `tutorial`（显式教学状态机）

| 字段 | 类型 | 默认 | 说明 |
| --- | --- | --- | --- |
| `enabled` | bool | `true` | 是否启用 |
| `requiredPlants` | int | `0` | 需要种下多少株才进入完成状态（1-1 = 2） |
| `blockSpawningStates` | int[] | `[]` | 这些教学状态下暂停出怪倒计时（1-1 = [1,2,3]） |
| `steps[]` | object[] | `[]` | 状态步骤 |

`steps[]` 字段：

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `state` | int | 进入的状态号（0..255） |
| `trigger` | string | `levelStart` / `firstZombie` / `zombieSpawned` / `waveStarted` / `plantSelected` / `plantPlaced` / `cardReady` / `sunSpawned` / `sunCollected` / `tick` |
| `action` | string | `hint` / `none` / `hideHintBand` / `showHintBand` |
| `highlight` | string | 空 / `seedbank` / `lawn` / `sun` / `shovel` |
| `text` | string | 可选提示文案（原版文案不在数据内） |
| `atTick` / `atWave` | int | `tick` / `waveStarted` 触发时的参数；-1 = 不使用 |
| `onEnter.sunCountdownTicks` | int? | 进入状态时写天空阳光倒计时（1-1 状态 3 = 200） |
| `onEnter.zombieCountdownTicks` | int? | 进入状态时写出怪倒计时（1-1 状态 4 = 100） |
| `onEnter.zombieCountdownStartTicks` | int? | 出怪倒计时起点 |

> 1-1：状态 1/2/3 阻塞出怪；第一次种植 → 阳光倒计时 200；种满 2 株 → 状态 4，出怪倒计时 100/起点 100；教学结束后 4 波、无旗帜。
> 教学阻塞目前只暴露在 `LevelPlan.Tutorial` / `TutorialPlan.BlocksSpawning(state)`；`WaveDirector` 的接入属于下一步（见 §15）。

## 9. `specialEvents[]`

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `type` | string | `spawnZombie` / `hint` / `grantSun` / `playSound` / `hugeWave` |
| `atTick` | int | 绝对 tick（≥0）；与 `atWave` 至少填一个 |
| `atWave` | int | 该波开始时触发（0 起） |
| `zombie` | string | spawnZombie 的 ZOMBIE id |
| `row` | int | spawnZombie 的行；-1 = 随机可玩行 |
| `count` | int | spawnZombie 数量 1..50（默认 1） |
| `value` | int | grantSun 的阳光数 1..10000 |
| `text` | string | hint 文本 |
| `sound` | string | playSound 的音效名 |

> 执行器（表现/模拟侧）尚未接入；数据已校验并被 `LevelPlan` 暴露。

## 10. `reward` / `nextLevel`

```json
"reward": {
  "kind": "seed",
  "seedId": "SUNFLOWER",
  "seeds": ["SUNFLOWER"], "money": 0, "text": ""
},
"nextLevel": "1-2"
```

`reward` 是掉落、AwardScreen、解锁与下一关共用的通用定义（代码不按关卡序号或植物 id 分支）：

| 字段 | 类型 | 默认 | 说明 |
| --- | --- | --- | --- |
| `kind` | string | `seed` | `seed` 新植物卡包 / `trophy` 奖杯 / `note` 便条（paper，黑场、无 Zen Garden）/ `shovel` 铁铲道具（zen_garden、白场）/ `almanac` 郊区图鉴 / `carkeys` 3-4 疯狂戴夫车钥匙（AwardScreen 三行道具页）/ `taco` 4-4 magic taco（COIN_TACO + 三行 AwardScreen + 下一关商店 601→603 换 1 钻石） |
| `seedId` | string | `seeds[0]` | 掉落卡包与 AwardScreen 展示的主 SeedId；若填写必须也在 `seeds` 里 |
| `seeds` | string[] | `[]` | 结算写入存档 Unlocks 的全部 SEED id（必须存在且不重复；seed 类至少一个） |
| `unlockIds` | string[] | `[]` | 额外写入 `profile.Unlocks` 的非植物奖励 token / profile 能力（去空白、大写、大小写不敏感去重）；`shovel` 默认补 `SHOVEL`，与显式写出的 `SHOVEL` 不重复 |
| `money` | int | `0` | 0..999999 |
| `text` | string | 空 | 旧非 seed 通用页的 Award 描述原文；命名道具页的本地化 key 缺失时也回退到它 |
| `dropTexture` | string | 空 | 非 seed 落物贴图（相对 `images/` 目录）；`trophy` 默认 `trophy_hi_res.png`、`shovel` 默认 `Shovel_hi_res.png`、`carkeys` 默认 `CarKeys.png`、`taco` 默认 `Taco.png`（原版 EN `IMAGE_TACO` 80×80）；`note` 必须显式给出 |
| `dropScale` | number | seed 1 / trophy 0.5 / shovel 0.5 / almanac、carkeys、taco 1 | 落物绘制缩放，>0 且 <=4 |
| `dropOffsetX` / `dropOffsetY` | number? | shovel 38/42.5；almanac、carkeys、taco 40/40；其余 25/35 | 非 seed 最终绘制贴图的**视觉中心**相对 coin 原点（mPos）的偏移。原版 COIN_SHOVEL 用 `Shovel_hi_res.png` 116×125 ×0.5，未缩放锚点 `coin+(−20,−20)`（`PvzpDrawImageCelCenterScaledF` 的 pos 是未缩放左上锚点，可见 rect=coin+(9,11.25)..(67,73.75)），故可见中心为 coin+(38,42.5)，而非 +20,+20；glow 中心 coin+(40,42) 与其对齐（仅 +2,−0.5）。COIN_TACO 在 coin 原点画 80×80 `Taco.png`（`aOffsetX/Y=0`）→ 中心 +40,+40 |
| `dropPickupEffect` | string | seed→`seed_packet`；shovel、note、almanac、carkeys、taco→`award_pickup_arrow`；其余无 | 落地后附着在掉落物上的原版 pickup 粒子系统：`seed_packet` = `SeedPacket.xml`（DownArrow + SeedPacketGlow 120×145）；`award_pickup_arrow` = `AwardPickupArrow.xml`（AwardPickupGlow 176×176 + DownArrow）；`none` 可显式禁用 |
| `dropPickupOffsetX` / `dropPickupOffsetY` | number? | seed 25/−25；shovel、almanac、carkeys、taco 40/−20 | pickup 粒子系统中心相对掉落原点的偏移；原版 Coin_Update 用 `(mWidth/2, mHeight/2−60)`：COIN_SHOVEL 的 mWidth/mHeight=80 → `(40,−20)`（glow emitter 再 +62） |
| `fade` | string | note→`black`，其余 `white` | 拾取后 Board 淡出填充色（原版便条关卡为黑） |
| `awardMusic` | string? | paper→静音，其余 `zen_garden` | AwardScreen 入场循环音乐 track id；空串可显式静音 |
| `awardTitleKey` | string | seed→`NEW_PLANT` / trophy→`GOT_TROPHY` / note→`FOUND_NOTE` / shovel→`GOT_SHOVEL` / carkeys→`FOUND_KEYS` / taco→`FOUND_TACO` | AwardScreen 标题本地化 key（baseline 58） |
| `awardNameKey` | string | shovel→`SHOVEL` / almanac→`SUBURBAN_ALMANAC` / carkeys→`KEYS` / taco→`TACO`，其余空 | DrawBottom 第二行道具名本地化 key（baseline 326）；非 seed 且非空时启用三行命名道具页 |
| `awardDescriptionKey` | string | shovel→`SHOVEL_DESCRIPTION` / almanac→`SUBURBAN_ALMANAC_DESCRIPTION` / carkeys→`KEYS_DESCRIPTION` / taco→`TACO_DESCRIPTION`，其余空 | DrawBottom 第三行说明本地化 key（矩形 285,360,230×90）；空/缺失时回退 `text` |
| `awardArt` | string | shovel→`Shovel_hi_res.png`，其余回退 `dropTexture` | AwardScreen 展示图（相对 `images/`；优先 CN overlay） |
| `awardArtX` / `awardArtY` | number? | X 缺省居中；Y 缺省 137（almanac、carkeys、taco 160） | 展示图左上角（800×600 画布）；shovel 原版 116×125 图左上角 `(342,137)`；carkeys/taco 80×80 图 x 居中（360）、y 160 |
| `awardArtScale` | number? | 1 | 展示图缩放，>0 且 <=4 |
| `awardButtonLabelKey` | string | carkeys、taco→`CONTINUE_BUTTON`，其余 `NEXT_LEVEL_BUTTON` | AwardScreen 主按钮本地化 key（如 almanac 用 `VIEW_ALMANAC_BUTTON`）；原版 aLevel 25/35/45 都是 CONTINUE |
| `awardAction` | string | 空 | 空=直接下一关；`openAlmanac`=先开图鉴；`openStore`（carkeys、taco 默认）=先开商店，关闭后下一关 |
| `awardStoreIntro` | int? | carkeys→301；taco→601；其余→301 | `awardAction=openStore` 时传给 `StoreScreenOverlay.IntroDialogIndex`（原版 `StoreScreen::SetupForIntro(theDialogIndex)`）；taco 必须是 601（`CRAZY_DAVE_601..606`），carkeys 沿用 301（`301..304`） |

- `seed`：最后一只僵尸在死亡点掉落 `SeedId` 对应的卡包（SeedPacketRenderer 与场上/选卡同一合成器），点击后飞向 (375,165)、600 tick 后进入 AwardScreen；Award 显示标题、植物名（`[<SEED>]`）、说明（`[<SEED>_TOOLTIP]`）与 2× 卡包/植物姿态。英文名/说明数据在 `assets_local/generated/startup_slice/text/LawnStrings_en.json`，中文在 CN `LawnStrings.json`，代码无 seed 分支。
- `shovel`：通用铁铲道具奖励（不是植物，不写 `seedId`，`seeds` 为空）。逻辑 coin 尺寸取 `Shovel.png` 80×80（mWidth/mHeight 只用于运动与 pickup anchor）；**实际绘制**按本地原版为 0.5× `Shovel_hi_res.png`，可见 rect=coin+(9,11.25)..(67,73.75)、视觉中心 +38,+42.5。Award 仍为 116×125 `Shovel_hi_res.png` @ `(342,137)`、`GOT_SHOVEL` / `SHOVEL` / `SHOVEL_DESCRIPTION` 三行，Zen Garden、白淡出，结算写 `profile.Unlocks` 的 `SHOVEL` profile 能力 token（`GetUnlockIds()`），不会解锁 `POTATO_MINE` 或任何植物。示例字段见下；`tests/.../RewardR24Tests.cs` 覆盖默认值/几何对齐、加载与文本/图片资产。
- 落地 pickup（本地 1.0.0.1051 `Coin::Update 0x430ac0`）：非钱非 COIN_FINAL_SEED_PACKET 的奖励在落地 tick 发 `PARTICLE_AWARD_PICKUP_ARROW (0x5c)`，所以 shovel(type 9) 用 `AwardPickupArrow.xml` 而不是 seed 的 `SeedPacket.xml`。该 XML 两个 emitter 都 flags=24 循环、spawnMinActive=1：emitter 0 `AwardPickupGlow.png` 176×176 在系统原点 +(0,62)、白色 alpha1、100 tick 循环且无脉动/淡出；emitter 1 `DownArrow.png` 32×26 在系统原点、tint(1,.9,.4)、40 tick 内 y 0→10→0。系统建在 `coin+(40,−20)`（shovel mWidth/mHeight=80），即 glow 中心 `coin+(40,+42)`；`AttachParticle` 后随落物移动，`Coin::Draw` 先画 attachment 再画落物，故 glow 在铲子后景，arrow 画在 glow 之上（emitter 顺序 0→1）但仍在铲子后景。`Coin::Collect` 一开始 detach 0x5c，收集飞行/AwardScreen 不画。`Reward.DropPickupEffect` / `EffectiveDropPickupOffsetX/Y` 对所有 kind 通用，无 level-id 分支。
- `carkeys`：3-4（mLevel 24）原版 `COIN_CARKEYS`。`CarKeys.png` 80×80 不缩放，掉物顶左在 coin 原点（视觉/逻辑中心 +40,+40）；落地 pickup 为 `AwardPickupArrow.xml` @ coin+(40,−20)，收集飞行目标 top-left (360,160)（center 固定到 400,200，即 AwardScreen 图左上 360,160 的 80×80 图），拾取只播 `tap2.ogg`；AwardScreen 白场/Zen Garden，`FOUND_KEYS`/`KEYS`/`KEYS_DESCRIPTION` 与 `CONTINUE_BUTTON`；Continue 打开真实商店，关闭后进入 nextLevel 3-5，并已写 profile.Level=25。
 - `taco`：4-4（mLevel 34）原版 `COIN_TACO`。`Taco.png`（EN 1.0.0.1051 原生 80×80，8080 B，sha256 `90C625B6…46EF`）在 coin 原点不缩放绘制，pickup +40,−20、收集中心 +40,+40（同 carkeys 80×80 几何）；拾取只播 `tap2.ogg`（Coin.cpp 1203-1206 first-time 24/34/44），白场/Zen Garden。AwardScreen 显示 `FOUND_TACO`/`TACO`/`TACO_DESCRIPTION` + `Taco.png` @ (360,160)，`CONTINUE_BUTTON`。**不是 seed**：`seeds` 必须为空、`GetUnlockIds()` 为空；通关结算（未完成冒险时）只把 `profile.NeedsMagicTacoReward=true` 并记 `profile.MagicTacoRewardLevel=下一关 ordinal(35)`。Continue 打开商店 `SetupForIntro(601)`（原版 AwardScreen.cpp 547-552；退出/重进时 GameSelector.cpp 775-782 的 Adventure start 450 tick 后同入口）；`CRAZY_DAVE_603` 清 flag（落盘）+ `SOUND_DIAMOND` + `AddCoin(80,520,COIN_DIAMOND,FROM_PRESENT)`，vel=(0,−5)，age 80 自动 Collect，飞向店铺钱槽 (662,546)，`ScoreCoin` 加 `Coin::GetCoinValue(DIAMOND)=100` 内部币（$1000）；606 开 hatch。重放 603 在 flag=false 时不发币（防重复）。
- `trophy`：落物画 `dropTexture`（默认原版 `trophy_hi_res.png` 0.5×），AwardScreen 显示 `GOT_TROPHY` 标题、奖杯图与 `text`。原版仅非冒险模式掉 COIN_TROPHY；本定义供未来 challenge 内容直接使用，1-1/1-2 不使用。
- `note`：黑场、无 Zen Garden；`dropTexture` 必填，标题默认 `FOUND_NOTE`。
- 解锁统一来自 `Reward.GetUnlockIds()`：`seeds`（`GetUnlockSeedIds` 去空白/大写/去重）+ `unlockIds` + shovel 默认 `SHOVEL`；该 token 是非植物项，选卡策略会忽略它。下一关统一来自 `nextLevel`，LevelScene 写存档 Level 时取下一关定义在数据集中的 `index`（不再从字符串截数字/clamp；`UserProfileStore.Normalize` 的 1..50 夹取属后续存量逻辑）。
- `nextLevel` 链覆盖 50 关；1-1..1-4 以及 3-4 已升 v3/奖励数据并由上面的通用 Reward 定义驱动（1-1 `SUNFLOWER` / 1-2 `CHERRY_BOMB` / 1-3 `WALL_NUT` / 1-4 `shovel` / 3-4 `carkeys`）。其余关的旧 `seeds` 列表仍是 v2 兼容输入，待逐关迁移。

### 10.1 `completion`（schema v3）

```json
"completion": { "finishesAdventure": true }
```

| 字段 | 类型 | 默认 | 说明 |
| --- | --- | --- | --- |
| `finishesAdventure` | bool | `false` | 通关本关是否完成一轮冒险（原版 `LawnApp::UpdatePlayerProfileForFinishingLevel` 的 `mFinishedAdventure++`） |

- 通用数据字段，代码不按关卡 id 分支；缺省 `completion: null` 的关卡结算行为不变（只写 `Level` / `Unlocks`）。
- `PersistLevelCompletion` 在 `Won` 结算时若 `completion.finishesAdventure=true`，在 `UserProfileStore.Save(profile)` 前把 `profile.AdventureFinished` 置为 `true`（与 `Level` / `Unlocks` 同一次原子落盘）；当前唯一启用该字段的是终关 5-10（序号 50）；1-10 通关只把 Level 推进到 11，不置 AdventureFinished。5-10 为携带 completion 升为 v3（其余旧关不改），但其 Roof/Boss 运行时尚未实作：`capabilities.levelScene=false` 让它继续 pending，completion 元数据仍保留并可由直接结算写入 `AdventureFinished`。
- 读取方策略不变：`SeedChooserPolicy` 默认仍为产品规则 `unlock-count`（候选池仍是 `PEASHOOTER ∪ Unlocks` 中的有效植物），`RetailSeedsAvailable` 在 `AdventureFinished=true` 时按原版返回 49；仅显式选择 `first-time` 时，已通关档重玩低关也进入选卡。`SelectorMenuScreen` 的完成态/模式锁读取 `AdventureFinished`。
- schema v2 文件携带 `completion` 会被 `LevelValidator` 以 `$.completion: completion requires schemaVersion >= 3` 拒绝；`completion` 内的未知子字段由严格 JSON（`JsonUnmappedMemberHandling.Disallow`）拒绝。

### 10.2 `capabilities`（schema v3，可执行能力与 schema 分离）

```json
// 已实现完整 LevelScene 运行时的关卡：显式声明能力
"capabilities": { "levelScene": true }
// 仅借 v3 携带元数据、运行时未完成的关卡：保持 pending
"capabilities": { "levelScene": false }
```

| 字段 | 类型 | 默认 | 说明 |
| --- | --- | --- | --- |
| `capabilities.levelScene` | bool | `false` | 共享 LevelScene/LevelRuntime 是否已实现并允许真实启动本关；必须显式 `true`。缺省或 `false` 时 `LevelSceneRoute.IsImplemented` 为 false，直接进入 LevelScene 会显示“关卡重建中” pending 画面，不会创建 LevelRuntime/Battle |

- `schemaVersion` 只表示数据形状版本（`completion` 等 v3 字段需要 v3），不自动授予执行资格；`handler` 只选玩法，`capabilities.levelScene` 才声明当前运行时是否交付了该关。
- 路由顺序（`LevelSceneRoute.GetUnsupportedReason`）：已加载定义 → `schemaVersion >= 3` → handler 已实现（当前 `adventure`）→ `capabilities.levelScene == true` → `LevelInterpreter.Interpret` 可编译。全部通过才可路由；不按关卡 id 设 allowlist/特判。
- 内置数据：1-1..2-10（序号 1..20）显式 `levelScene:true`；5-10（序号 50）为 schema v3 + `completion.finishesAdventure:true` + `levelScene:false`，保持 pending；3-1..5-9 仍是 legacy v2（pending）。
- 通用完成结算仍只读 `completion.finishesAdventure`；5-10 的真实启动被 pending 拦截，不代表删除了终关完成置 `profile.AdventureFinished=true` 的能力（`PersistLevelCompletion` 为共享路径）。

```json
"reward": {
  "kind": "shovel", "seeds": [], "money": 0,
  "dropTexture": "Shovel_hi_res.png", "dropScale": 0.5,
  "dropOffsetX": 38, "dropOffsetY": 42.5,
  "dropPickupEffect": "award_pickup_arrow",
  "awardTitleKey": "GOT_SHOVEL", "awardNameKey": "SHOVEL",
  "awardDescriptionKey": "SHOVEL_DESCRIPTION",
  "awardArt": "Shovel_hi_res.png", "awardArtX": 342, "awardArtY": 137, "awardArtScale": 1.0,
  "awardMusic": "zen_garden", "fade": "white", "unlockIds": ["SHOVEL"]
}
```

> 以上为 shovel 的完整数据形态；同名字段由所有 kind 共用，运行时代码只读 Reward/kind 的通用派生属性，不按关卡 ID 分支。英文 `SHOVEL_DESCRIPTION` 已并入运行时 `text/LawnStrings_en.json`（与 `LawnStrings_en_cn_1_3_1_4.json` 摘录一致）。

## 11. `music` / `ui` / `presentation`

| 字段 | 类型 | 默认 | 说明 |
| --- | --- | --- | --- |
| `music.track` | string | `mainmusic` | 音乐资源名（不含扩展名） |
| `music.loopOffsetSeconds` | number | `50.050635` | 循环起点（秒） |
| `music.volumeDb` | number | `-6` | 目标音量 |
| `ui.label` | string | 空 | 关卡标签文案（如 `Level 1-1`）；空 = `Level {id}` |
| `ui.labelArt` | string | 空 | 无旗帜进度条时的标签贴图 |
| `ui.labelArtMeter` | string | 空 | 有旗帜进度条时的标签贴图 |
| `ui.cardPackets` | map | `{}` | SEED id → 卡面贴图覆盖（1-2 的豌豆射手） |
| `presentation.background` | string | 空 | 背景贴图文件名；空 = 表现层按地形选 |
| `presentation.backgroundOffsetX/Y` | int | `0` | 背景绘制偏移（逻辑像素，1-1 为 -220） |
| `presentation.sodRows[]` | object[] | `[]` | 草皮行：`row` / `texture` / `x` / `y` |
| `presentation.hintBand` | object? | `null` | 提示条：`y`=400、`height`=105、`hideAfterFirstZombie` |
| `presentation.flagMeter` | string | `auto` | `auto`（首波后显示）/ `always`（1-1）/ `never` |
| `presentation.showShovel` | bool | `false` | 通用铲子开关：本关启用铲子；默认 HUD 显示/交互还要求 profile.Unlocks 含 `SHOVEL`（1-4 奖励写入），不按关卡 id 特判 |
| `presentation.shovelAccess` | string | `unlock` | 通用铲子可用规则：`unlock`=需存档 `SHOVEL`；`always`=只看 `showShovel` 开关（任意关卡可设；1-5 首通按原版 StartLevelIntro 显式显示）；未知值回退 `unlock` |
| `presentation.waveStartedSound` | bool | `true` | 波次开始音效（1-1 为 false） |
| `presentation.victoryArt` | string | 空 | 胜利贴图；空 = 程序化面板 |
| `presentation.gameOverArt` | string | 空 | 失败贴图；空 = 程序化面板 |

### 11.1 schema v3：`background` / `intro` / `lawn` / `chooser` / `readySetPlant`

v2 字段全部继续有效；v3 只增加可选的开局描述。加载器接受 `schemaVersion` 2 或 3，
新关卡建议写 3。是否允许共享 LevelScene 执行由独立的 `capabilities.levelScene` 决定（§10.2），
不是 schemaVersion 的副作用。运行时入口见 `docs/LEVEL_SCENE.md`。

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `background` | object? | `texture` / `offsetX` / `offsetY` / `cameraX`；缺省回落 `presentation` |
| `intro.camera.easing` | string | `linear` / `easeInOut`（原版 AnimateCurve EASE_IN_OUT） |
| `intro.camera.keyframes[]` | object[] | `tick` + `x`；tick 严格递增、首帧为 0；单位为原版 CutScene 时间（100 Hz 每步 +10，等价 ms） |
| `intro.durationTicks` | int | 0 = 由相机/铺草/READY 推导；1-1 = 8550（source 时间轴；Intro camera 6000，SOD 6000-8000） |
| `intro.streetZombies` | object? | `type`（ActorId，如 Z_01）/`types`（多类型派生；按实际波表各类型候选数的 `capacity` 比例，缺省 capacity=10，小 Boss 类流程可为 18。池景 `types` 应与 `allowedZombies` 对齐，r129 起解释器按原版跳过 Bobsled、Zamboni 只放一次并限最右列，Pole Vaulter 池景不走前排；详见 `StreetPreviewRules`）/`count`/`gridColumns`/`gridRows`/`originX`/`originY`/`stepX`/`stepY`/`oddColumnYOffset`/`jitterX`/`jitterY`/`idleAnimation`/`aiEnabled`/`removeWhenIntroEnds`/`hideTracks` |
| `intro.houseLabel` | object? | `textKey`（PLAYERS_HOUSE）/`x`/`y`/`fadeOutTick`/`fadeDurationTicks`/`scale` |
| `intro.music` | object? | `track`（AudioDirector 曲 id）/`fromStart`/`loopOffsetSeconds`/`volumeDb`/`fadeInTicks`/`fadeOutStartTick`/`fadeOutTicks` |
| `intro.hugeWaveSound` / `intro.sirenSound` | string | 跨阶段 cutscene 音效（持久槽） |
| `lawn.unsoddedRows[]` | int[] | 保持泥土的行；1-1 = [0,1,3,4] |
| `lawn.sodRows[]` | object[] | `row`/`texture`/`x`/`y`/`width`/`height`；playableRows 必须都有草皮 |
| `lawn.sodRoll` | object? | `startTick`/`endTick`/`reanim`/`x`/`y`/`layer`/`order`/`foley`/`foleyVolumeDb` |
| `lawn.particles[]` | object[] | `effect`/`x`/`y`/`layer`/`order`；同层 order 必须大于 SodRoll（原版 0/1） |
| `chooser` | object? | `enabled`/`required`/`pool`/`music`；enabled=true 时 seedBank.mode 必须为 chooser；1-1 enabled=false |
| `readySetPlant` | object? | `enabled`/`durationTicks`/`cue`/`reanim`/`x`/`y`/`bannerReady`/`bannerSet`/`bannerPlant`/`textZh`/`textEn`/`subtitleY`；1-1 与 1-2 都 enabled=true（产品规则：所有教学不做→统一启用；source 原版首通 level<=2 无 Ready、冒险通关后重玩与 level>=3 才有，记为设计覆盖）。时长/横幅/cue 全由该块驱动，Ready 阶段仅在 `enabled=true` 时插入时间线；预览音乐延迟由数据里的 `cue` 释放 |

校验（`LevelValidator.ValidateV3`）：相机首帧 0/严格递增/范围、街道 5x5 去重与容量、
铺草行范围/playableRows 覆盖/同层粒子 order、chooser 与 seedBank 一致性、READY 时长/音效。

### 11.2 r40：`wallnutBowling` 与音乐曲目

| 字段 | 类型 | 默认 | 说明 |
| --- | --- | --- | --- |
| `wallnutBowling.showStripe` | bool | `true` | 静态红色车道界线资源开关（背景层，不是种植预览） |
| `wallnutBowling.showStripeFromIntro` | bool | `false` | 冒险入口 `StartLevelIntro` 语义：过场/Ready 阶段即显示红线；任意 bowling 进入 Battle 时也会置显示。挑战型数据不设则仅 Battle 起显示 |
| `wallnutBowling.stripeTexture/stripeX/stripeY` | string/int | `Wallnut_bowlingstripe.png` / 268 / 77 | 背景层静态图（22×502） |
| `wallnutBowling.rollReanim/rollLayer` | string | `Wallnut` / `_ground` | 滚动用 reanim 与 `SetFramesForLayer` 层；可见帧范围决定全局时间线循环段（Wallnut.json 为 43..55，13 帧） |
| `wallnutBowling.minAnimRate/maxAnimRate` | float | 12 / 18 | `RandRangeFloat` 闭区间（0.01 步进）；决定 `mAnimTime += rate*0.01/frameCount` 与 `GetTrackVelocity(layer)` |
| `wallnutBowling.shadowTexture/shadowOffsetX/shadowOffsetY` | string/float | `plantshadow.png` / -3 / 51 | 普通植物地面影子（86×36，top-left，不随 anim_face 旋转） |

音乐 `music.track` / `intro.music.track` 是 AudioDirector 曲目 id。r40 从 `mainmusic.mo3` 渲染并安装到 `assets_local/generated/startup_slice/sounds/bgm/`：`loonboon.ogg`（tune10，order 0xA6，loop-only，1-5 Battle）、`crazy_dave.ogg`（tune7，order 0x98，loop-only，1-5 入场）、`conveyer.ogg`（tune11，order 0xD4 起，0..15.998549 s 为 intro、其后循环，1-10 Battle 用 `loopOffsetSeconds: 15.998549`）。单流曲目不参与 MusicBurst 白天鼓点分层。1-5 的 `readySetPlant.enabled` 依产品规则保留 `true`（不随原版无 Ready 改数据）。

> **r52 无教学产品覆盖（仅数据，无关卡 id 代码）**：1-5 入场不再使用只在 Dave 教学场景选用的主题，`intro.music.track` 改为普通关的 `chooseyourseeds`、`fromStart:true`、`loopOffsetSeconds:3.598844`（与 1-6 相同；`crazy_dave.ogg` 仍可解析）；战斗 `music.track` 仍为 `loonboon`。1-1/1-2 保留首通铺草/推车/Ready 的全部原时序（BattleStart=10380ms 过场单位），将 `waves.firstCountdown` 调为 `1600`（16s），让从开局起的首波实际进场都为 1038+1600=2638 个 100Hz tick=26.38s，与普通关 1-6 的 838+1800=2638 一致；`firstCountdownReplay` 仍为 1800。

### 11.3 r132：LittleTrouble（3-5）数据块与通用传送带权重曲线

| 字段 | 类型 | 默认 | 说明 |
| --- | --- | --- | --- |
| `isMinigame` / `minigameMode` | bool / string | `false` / 空 | 3-5：`true` + `little_trouble`（`LevelVocab.MinigameModes` 白名单；与 `wallnut_bowling`/`whack_a_zombie` 并列，仍按 adventure 结算与存档） |
| `littleTrouble.enabled` | bool | `true` | `minigameMode=little_trouble` 时必须为 true；其他模式不得带该块 |
| `littleTrouble.zombieScale` | float | `0.5` | 原版 `Zombie::Initialize 876-883 mScaleZombie`：所有上板/预览僵尸的视觉总缩放、walk 动画速率 ÷ s（`UpdateAnimSpeed 6697`）且 `_ground` 位移 × s（`UpdateZombieWalking 4136`，世界速度不变）；阴影/charred/水线 clip 按原版 DrawShadow/GetDrawPos |
| `littleTrouble.healthDivisor` | int | `4` | 同一分支对 body/helmet/shield(/flying) 的整数除法；Allowed 四类：Z_01/Z_02/Z_08/Z_12 的 body 67、cone helm 92、football helm 350。**命中/啃食矩形按原版不缩放**（GetZombieRect/GetZombieAttackRect 不引用 mScaleZombie） |
| `littleTrouble.interWaveCountdownTicks` | int | `750` | 原版 `Board.cpp 5396-5399`：非“下一波为旗”的普通出怪后固定 750 tick，不抽 `Rand(600)`（血量阈值 RandRangeFloat 仍抽）；旗后下一波仍用 `waves.points.countdown.afterFlag`(4500) |
| `littleTrouble.lootSkipDenominator` | int | `4` | 原版 `Zombie::DropLoot 7301`：普通掉落抽前先 `Rand(4)`，非 0 跳过（1/4 概率可掉）；0 = 关闭该抽签 |
| `littleTrouble.groanPitchMin` / `groanPitchMax` | float | `40` / `50` | 原版 `Zombie::UpdatePlaying 4592-4595`：LittleTrouble 小僵尸 groan 的 `RandRangeFloat(40,50)` 显式音高（共享 RNG 抽一次；`PlayFoleyPitch` 带 caller pitch） |
| `conveyor.pool[].countWeightRamp` | object? | `null` | `minCount`/`maxCount`/`endWeight`：原版 `Challenge::UpdateConveyorBelt 1631-1634` 的 `PvzpAnimateCurve(0,18,total,weight,1,LINEAR)`；`total = 带上同卡 + 已种同卡`。3-5 LILY_PAD: weight25→1 over 0..18。先算曲线，再套 crowdWeightRule/lastCardHalfWeight（两者仍只看带上同卡数） |
| `conveyor.startCountdownTicks` / `initialCards` | int / string[] | `200` / `[]` | 3-5：belt 空开局、200 tick 后首张；`slotCapacity=10`、`free=true`、间隔 `byOnBeltCount` 400/425/500/1000（按**加卡前**在带张数选间隔）；池 LILY_PAD25、WALL_NUT15、PEASHOOTER25、CHERRY_BOMB35；`crowdWeightRule{minCountFor5:3,minCountFor1:4}`、`lastCardHalfWeight:true` |
| `intro.streetZombies.capacity` | int | `10` | 原版 `CutScene.cpp 560-569`：默认 10；`IsLittleTroubleLevel()` → 15（3-5，`LawnApp.cpp 2112-2115` adventure level 25）；否则 `(IsStormyNightLevel() && IsAdventureMode()) \|\| IsMiniBossLevel()` → **18**：1-10/2-10/3-10（`LawnApp.cpp 2147-2153` adventure level 10/20/30）与 4-10（stormy night，`2125-2134`）。r149/R4-D2 给 1-10、3-10 补 `capacity:18`（此前误用默认 10：1-10 应 15 实 8、3-10 应 16 实 10，seed 20261213）。3-5 = 15 时按冒险首通 20 波预算候选 74/49/12/25=160 → 预览 Z_01x6/Z_02x4/Z_08x1/Z_12x2=13 只，加 r144 StageHasPool forced Ducky 1 = 14 只，全部 scale .5/HP67；`tests/.../StreetPreviewCapacityR141Tests.cs` 全 40 路由关审计 |
| `intro.streetZombies.jitterOffsetX` / `jitterOffsetY` | int | `0` | 3-5：`jitterX=jitterY=50`、offset -25 → `Rand(50)-25`，仍先 Y 后 X（`CutScene.cpp 163-167`）；其余关默认 0 保持旧 `Rand(15)` |
| `music.track` | string | — | 3-5 battle = `loonboon`（原版 `Music::StartGameMusic 578-580` 小游戏曲）；`intro.music` 保持 chooseyourseeds，Dave 701 生效时由既有 Dave 主题覆盖管线播 crazy_dave |

校验：`LevelValidator.ValidateModes` 对 `littleTrouble` 存在/启用、scale/divisor/countdown/loot/pitch 范围、seedBank.mode=conveyor、conveyorMode=weighted_pool、waves.mode=points 与 `countWeightRamp` 边界报 `LevelProblem`；`LevelInterpreter` 解析成 `LevelPlan.LittleTrouble`（`LittleTroublePlan`）。运行时由 `LevelRuntime.LittleTroubleMode` + `SpawnZombieActor` 统一注入，无 level-id 分支。证据：`LittleTroubleR132Tests` / `R132LittleTroubleProbe`。

### 11.4 r141：`fog` 浓雾数据块（W4 基础）

原版 `Board::StageHasFog` (8760-8763) / `Board::LeftFogColumn` (8773-8783) 在项目里都变成数据，不按关卡 id 分支。

| 字段 | 类型 | 默认 | 说明 |
| --- | --- | --- | --- |
| `fog.enabled` | bool | `true` | 该关是否有雾（对应 `Board::StageHasFog`：`!IsStormyNightLevel() && gameMode!=INVISIGHOUL && mBackground==BACKGROUND_4_FOG`）。`true` 只允许 `terrain.kind=fog`；4-5 迁移后应是 night + 无 fog 块；4-10 迁移后仍是 fog terrain 但必须写 `enabled:false`（Stormy 由模式/后续机制决定，不能只看地形） |
| `fog.leftColumn` | int | `-1` | `Board::LeftFogColumn`，0 基 0..8；`enabled=true` 时必填（-1/缺省 → validator `$.fog.leftColumn`）；4-1=6，4-2..4-6=5，4-7..4-9=4（4-5/4-10 无雾） |
| `fog.rollInTick` | int? | `null` | 可选：CutScene roll-in 倒计时开始递减的 tick（ms，项目 `TimelineTick`）；`null` 用原版公式 `5950 + mSodTime + mGraveStoneTime + mCrazyDaveTime`（项目用 `HasSod ? sodEnd-sodStart : 0`、`GraveRevealTicks`、`_daveShiftTicks` 推导）。**fog 关没有 sod roll**：原版 `CutScene::StartLevelIntro 679-688` 只给首通 aLevel 1/2/4 设 `mSodTime=2000`；4-1..4-9 的迁移数据 `lawn` 不应写 `sodRoll`（写 `mowerEntryTicks:550` 即可）。范围 0..10,000,000 |
| `fog.fogTimeTicks` | int? | `null` | 可选，r141 follow-up：覆盖 CutScene `mFogTime`（`CutScene.cpp 837-844`：`TimeFogRollIn − mSodTime − mLawnMowerTime − TimeReadySetPlantStart + 2000`）。`null` = `FogRules.FogTimeTicks(sodTicks, lawn.mowerEntryTicks)` = `1950 − sod − mower`；fog 关 sod=0、mower=550 → **1400**。它只加到 `aTimeReadySetPlant(1286)` / `aTimeStart(1419)` / 快进终点(985)，**不加到** `aTimeFogRollIn(1251)`。fog 关：ReadySetPlantStart = 6000+550+1400 = **7950**，BattleStart = 7950+1830 = **9780**；4-1 首通再有 `mCrazyDaveTime` 2500 → roll-in 8450 / ready 10450 / battle 12280。范围 −10,000,000..10,000,000 |

校验（`LevelValidator.ValidateFog`）：v3 字段（v2 带 fog 报错）；`enabled=true` 必须 terrain kind=fog；`leftColumn` 必填 0..8；`rollInTick` 0..Max；`fogTimeTicks` −Max..Max；**schemaVersion>=3 且 terrain.kind=fog 的关卡必须显式写 `fog` 块**（否则 `$.fog` 报错，避免把 4-10 当成有雾）。旧 v2 的 4-1..4-10（本轮未迁移/未路由）不会因此新增报错，`LevelPlan.Fog` 为 null。

解释（`LevelInterpreter.ResolveFog`）：`LevelPlan.Fog`（`FogPlan { Enabled, LeftColumn, RollInTickOverride, FogTimeTicksOverride }`）；null = `StageHasFog==false`。

**r141 follow-up（StageHasPool 通用水行）**：`BoardGeometry.IsWaterRow` 现在 = `BoardGeometry.HasPool(terrain) && gridY is 2 or 3`（`HasPool = Pool | Fog`），与 `Board::StageHasPool`(8734-8737) / `PickBackground` 1054-1062 一致；因此 fog 行 2/3 可种 LilyPad/SeaShroom、受水面规则/池水路径/池僵尸/推车规则管辖（4-5 迁移成 night 后自然无）。`LevelScene` 的池水绘制门改为 `BoardGeometry.HasPool(_plan.Terrain)`，并把 `BoardGeometry.StageIsNight(_plan.Terrain)` 传给 `PoolWaterEffect`：fog（night）用 `pool_base_night.jpg`/`pool_shading_night.jpg` 与 0x30 caustic alpha（`PoolEffect::PoolEffectDraw` 262-271/235-238）。`PARTICLE_POOL_SPARKLY` 仍只 Pool（原版 5804 仅 BACKGROUND_3_POOL，本次未改）。`HouseGameOverArtFor(TerrainKind.Fog)` 已补 bg4 overlay/mask：`background4_gameover_interior_overlay.png` (−172,246) / `background4_gameover_mask.png` (−173,133)（Board.cpp 6693/6705）。

运行时（`LevelRuntime.Fog.cs` + `Core/FogRules.cs`）：`Board::InitLevel` 的 countdown=200 / offset=1065−leftColumn*80 在构造时（intro 之前）落一次；`UpdateGame` 的 offset 曲线、`UpdateFog` 的 +3/+1/+20 与 −6/−2/−40、left 列 cap 200、Plantern(31 格,size4)/Torchwood(5 格,size1) 清雾、`(mFogOffset+50)/100` 列偏移、以及 `BlowFogWithBlover()`（设 4000，接口留给后续 Blover 实现）都在 `LevelRuntime.Fog.cs`。绘制在 `LevelScene.Fog.cs`（`LevelLayerZ.Fog`）。完整公式/原版行号见 `work/w4-research/cards/FOG.md` 与 `docs/FOG_R141.md`。

## 12. `type` / `handler` 扩展点

- 已实现：`adventure`（普通关卡）、`tutorial`（教学状态机关卡，玩法同 adventure + `tutorial`）。
- `handler` 为空时等于 `type`；`LevelPlan.Handler` 暴露最终值，表现/模拟层按它分派。
- 新增玩法（传送带、坚果保龄球等）：在 `LevelVocab.LevelTypes` 注册 type/handler，并实现对应 handler；加载器会明确拒绝未注册的值，而不是静默忽略。
- 迁入共享 LevelScene：除 v3 数据与已实现 handler 外，关卡 JSON 必须显式声明 `capabilities.levelScene:true`；只升 `schemaVersion` 或只加 `completion` 元数据不会获得可执行路由（`LevelSceneRoute`，§10.2）。

## 13. 示例一：1-1 教学关（完整）

```json
{
  "schemaVersion": 2,
  "index": 1,
  "id": "1-1",
  "area": 1,
  "sub": 1,
  "type": "tutorial",
  "terrain": { "kind": "day", "rows": 5, "playableRows": [2] },
  "startingSun": 150,
  "seedBank": { "mode": "locked", "seeds": ["PEASHOOTER"] },
  "allowedZombies": ["ZOMBIE"],
  "waves": {
    "mode": "points",
    "count": 4,
    "firstCountdown": 1800,
    "points": {
      "zombiePool": "allowedZombies",
      "flagWaveEvery": 0,
      "pointMultiplier": 1,
      "budgets": [
        { "index": 0, "isFlag": false, "basePoints": 1, "plainNormals": 0, "pointsAfterFlag": 1, "pointMultiplier": 1, "pointsAfterMultiplier": 1, "introZombie": null, "forcedZombies": [], "missingZombies": [], "pointsAfterMissing": 1, "spendBudget": 1 },
        { "index": 1, "isFlag": false, "basePoints": 1, "plainNormals": 0, "pointsAfterFlag": 1, "pointMultiplier": 1, "pointsAfterMultiplier": 1, "introZombie": null, "forcedZombies": [], "missingZombies": [], "pointsAfterMissing": 1, "spendBudget": 1 },
        { "index": 2, "isFlag": false, "basePoints": 1, "plainNormals": 0, "pointsAfterFlag": 1, "pointMultiplier": 1, "pointsAfterMultiplier": 1, "introZombie": null, "forcedZombies": [], "missingZombies": [], "pointsAfterMissing": 1, "spendBudget": 1 },
        { "index": 3, "isFlag": false, "basePoints": 2, "plainNormals": 0, "pointsAfterFlag": 2, "pointMultiplier": 1, "pointsAfterMultiplier": 2, "introZombie": null, "forcedZombies": [], "missingZombies": ["ZOMBIE"], "pointsAfterMissing": 1, "spendBudget": 1 }
      ]
    }
  },
  "firstCountdownReplay": 1800,
  "tutorial": {
    "enabled": true,
    "requiredPlants": 2,
    "blockSpawningStates": [1, 2, 3],
    "steps": [
      { "state": 1, "trigger": "levelStart", "action": "hint", "highlight": "seedbank" },
      { "state": 2, "trigger": "plantSelected", "action": "hint", "highlight": "lawn" },
      { "state": 3, "trigger": "plantPlaced", "action": "none", "onEnter": { "sunCountdownTicks": 200 } },
      { "state": 1, "trigger": "cardReady", "action": "hint", "highlight": "seedbank" },
      { "state": 4, "trigger": "plantPlaced", "action": "none", "onEnter": { "zombieCountdownTicks": 100, "zombieCountdownStartTicks": 100 } }
    ]
  },
  "music": { "track": "mainmusic" },
  "ui": { "label": "Level 1-1", "labelArt": "level_label_1_1.png", "labelArtMeter": "level_label_1_1_meter.png" },
  "presentation": {
    "background": "background1unsodded.jpg",
    "backgroundOffsetX": -220,
    "sodRows": [ { "row": 2, "texture": "sod1row_masked.png", "x": 19, "y": 265 } ],
    "hintBand": { "y": 400, "height": 105, "hideAfterFirstZombie": true },
    "flagMeter": "always",
    "waveStartedSound": false,
    "victoryArt": "victory_1_1.png",
    "gameOverArt": "gameover_1_2.png"
  },
  "nextLevel": "1-2"
}
```

## 14. 示例二：1-2 普通关（完整 waves）

```json
{
  "schemaVersion": 2,
  "index": 2,
  "id": "1-2",
  "area": 1,
  "sub": 2,
  "type": "adventure",
  "terrain": { "kind": "day", "rows": 5 },
  "startingSun": 50,
  "seedBank": { "mode": "locked", "capacity": 10, "seeds": ["PEASHOOTER", "SUNFLOWER"] },
  "allowedZombies": ["ZOMBIE"],
  "waves": {
    "mode": "points",
    "count": 6,
    "firstCountdown": 5000,
    "points": {
      "flagWaves": [5],
      "flagWaveEvery": 0,
      "zombiePool": "allowedZombies",
      "pointMultiplier": 1,
      "budgets": [
        { "index": 0, "isFlag": false, "basePoints": 1, "plainNormals": 0, "pointsAfterFlag": 1, "pointMultiplier": 1, "pointsAfterMultiplier": 1, "introZombie": null, "forcedZombies": [], "missingZombies": [], "pointsAfterMissing": 1, "spendBudget": 1 },
        { "index": 1, "isFlag": false, "basePoints": 1, "plainNormals": 0, "pointsAfterFlag": 1, "pointMultiplier": 1, "pointsAfterMultiplier": 1, "introZombie": null, "forcedZombies": [], "missingZombies": [], "pointsAfterMissing": 1, "spendBudget": 1 },
        { "index": 2, "isFlag": false, "basePoints": 1, "plainNormals": 0, "pointsAfterFlag": 1, "pointMultiplier": 1, "pointsAfterMultiplier": 1, "introZombie": null, "forcedZombies": [], "missingZombies": [], "pointsAfterMissing": 1, "spendBudget": 1 },
        { "index": 3, "isFlag": false, "basePoints": 2, "plainNormals": 0, "pointsAfterFlag": 2, "pointMultiplier": 1, "pointsAfterMultiplier": 2, "introZombie": null, "forcedZombies": [], "missingZombies": [], "pointsAfterMissing": 2, "spendBudget": 2 },
        { "index": 4, "isFlag": false, "basePoints": 2, "plainNormals": 0, "pointsAfterFlag": 2, "pointMultiplier": 1, "pointsAfterMultiplier": 2, "introZombie": null, "forcedZombies": [], "missingZombies": [], "pointsAfterMissing": 2, "spendBudget": 2 },
        { "index": 5, "isFlag": true, "basePoints": 2, "plainNormals": 2, "pointsAfterFlag": 2, "pointMultiplier": 1, "pointsAfterMultiplier": 2, "introZombie": null, "forcedZombies": ["ZOMBIE", "ZOMBIE", "FLAG_ZOMBIE"], "missingZombies": [], "pointsAfterMissing": 2, "spendBudget": 2 }
      ]
    }
  },
  "firstCountdownReplay": 1800,
  "ui": { "label": "Level 1-2", "labelArt": "level_label_1_2.png", "cardPackets": { "PEASHOOTER": "packet_peashooter_1_2.png" } },
  "presentation": { "victoryArt": "victory_1_2.png", "gameOverArt": "gameover_1_2.png" },
  "nextLevel": "1-3"
}
```

## 15. 示例三：未来新关卡 6-1（选卡 + 预算 + 特殊事件 + 奖励）

```json
{
  "schemaVersion": 2,
  "index": 51,
  "id": "6-1",
  "area": 6,
  "sub": 1,
  "type": "adventure",
  "displayName": "6-1",
  "terrain": { "kind": "fog", "rows": 6, "playableRows": [0, 1, 2, 3, 4, 5] },
  "startingSun": 50,
  "seedBank": {
    "mode": "chooser",
    "capacity": 10,
    "chooser": {
      "required": 10,
      "pool": ["PEASHOOTER", "SUNFLOWER", "WALL_NUT", "SNOW_PEA", "REPEATER", "CHERRY_BOMB", "POTATO_MINE", "CHOMPER", "LILY_PAD", "SQUASH"]
    }
  },
  "allowedZombies": ["ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE"],
  "waves": {
    "mode": "points",
    "count": 3,
    "firstCountdown": 1800,
    "points": {
      "pointMultiplier": 2,
      "flagWaves": [2],
      "zombiePool": "allowedZombies",
      "budgets": [
        { "index": 0, "isFlag": false, "basePoints": 1, "plainNormals": 0, "pointsAfterFlag": 1, "pointMultiplier": 2, "pointsAfterMultiplier": 2, "introZombie": null, "forcedZombies": [], "missingZombies": [], "pointsAfterMissing": 2, "spendBudget": 2 },
        { "index": 1, "isFlag": false, "basePoints": 1, "plainNormals": 0, "pointsAfterFlag": 1, "pointMultiplier": 2, "pointsAfterMultiplier": 2, "introZombie": "CONEHEAD_ZOMBIE", "forcedZombies": ["CONEHEAD_ZOMBIE"], "missingZombies": [], "pointsAfterMissing": 0, "spendBudget": 0 },
        { "index": 2, "isFlag": true, "basePoints": 2, "plainNormals": 2, "pointsAfterFlag": 2, "pointMultiplier": 2, "pointsAfterMultiplier": 4, "introZombie": null, "forcedZombies": ["ZOMBIE", "ZOMBIE", "FLAG_ZOMBIE"], "missingZombies": ["CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE"], "pointsAfterMissing": 0, "spendBudget": 0 }
      ]
    }
  },
  "tutorial": null,
  "specialEvents": [
    { "type": "grantSun", "atTick": 1500, "value": 25 },
    { "type": "hint", "atWave": 1, "text": "A new zombie appears!" },
    { "type": "spawnZombie", "atWave": 2, "zombie": "CONEHEAD_ZOMBIE", "row": -1, "count": 1 }
  ],
  "reward": { "seeds": ["JALAPENO"], "money": 0, "text": "New plant unlocked!" },
  "nextLevel": "6-2",
  "music": { "track": "mainmusic" },
  "ui": { "label": "Level 6-1" },
  "presentation": { "background": "background6.jpg", "flagMeter": "auto", "showShovel": true, "gameOverArt": "gameover_1_2.png" }
}
```

> 该示例要能加载，必须同时提供 `6-2.json`（否则 `nextLevel` 校验失败）；新建关卡时把 `nextLevel` 留空即可。

## 16. C# 运行时 API

```csharp
// 数据模型（src/Data/LevelDefinition.cs）
LevelDefinition { SchemaVersion, Index, Id, Area, Sub, Type, Handler, Terrain, StartingSun, SeedBank,
                  AllowedZombies, Waves, FirstCountdownReplay, Tutorial, SpecialEvents, Reward,
                  NextLevel, Music, Ui, Presentation }

// 加载（src/Data/LevelLoader.cs）
LevelCatalog LevelLoader.Load(LevelLoadOptions? options = null);
bool LevelLoader.TryLoad(LevelLoadOptions?, out LevelCatalog, out IReadOnlyList<LevelProblem>);
LevelCatalog LevelLoader.LoadDirectory(string dir);
LevelCatalog LevelLoader.LoadFile(string file);
void LevelLoader.ConfigureExternalOverrides(string? file, string? dir);

// 解释（src/Data/LevelInterpreter.cs）
LevelPlan LevelInterpreter.Interpret(LevelDefinition definition, GameData data);
LevelPlan LevelInterpreter.Interpret(LevelDef legacyLevel, GameData data);   // 旧 levels.json 兼容
LevelDefinition LevelInterpreter.FromLegacy(LevelDef legacyLevel, GameData data);

// 运行时计划
LevelPlan { Definition, Index, Id, DisplayName, Handler, Terrain, Rows, PlayableRows, StartingSun,
            CardSelection, Cards, ChooserRequired, ChooserPoolSeedIndices, Waves, Tutorial,
            IsSingleLane, PrimaryRow }
LevelWaveSchedule { Mode, WaveCount, FirstCountdownTicks, FirstCountdownReplayTicks,
                    ScriptWaves, Points, Flags, HugeWaves, HugeWaveWarningTicks,
                    HugeWaveTriggerCountdown, Health*..., IsScript, IsFlagWave(i), IsHugeWave(i) }
ResolvedPointRules { PointMultiplier, Budgets, BasePoints, ..., AllowedZombieTypeIndices }
PlannedWaveBudget { Index, IsFlag, BasePoints, PlainNormals, PointsAfterFlag, PointMultiplier,
                    PointsAfterMultiplier, IntroZombieTypeIndex, ForcedZombieTypeIndices,
                    MissingZombieTypeIndices, PointsAfterMissing, SpendBudget }
TutorialPlan { Enabled, RequiredPlants, BlockSpawningStates, Steps, BlocksSpawning(state) }

// LevelScene（src/Level/LevelRuntime.cs）
LevelRuntime.Definition // 完整 schema 定义
LevelRuntime.Plan       // 解释器输出：行/卡槽/波次/教学
LevelRuntime.CameraX / SodProgress / SeedBankSlideOffsetY / BattleCards / Sun / Suns / Projectiles

// 波次预算合成器（src/Simulation/WaveBudgetComposer.cs）——wave-re 测试向量回归；LevelScene 1-1 直接消费 budgets[]
IReadOnlyList<IReadOnlyList<int>> WaveBudgetComposer.Compose(ResolvedPointRules rules,
    IReadOnlyDictionary<int, ZombieDef> zombiesByTypeIndex, Mt19937 rng);
```

> `LevelDef` 的平铺字段（`WaveCount`/`AvailableSeedCount`/`Waves` 等）只是兼容投影；新代码应读 `LevelRuntime.Plan` / `LevelDefinition`。

## 17. 从旧 `levels.json` 迁移

迁移脚本：`tools/levelmigrate/migrate_levels.py`（一次性工具，可重放）。

```powershell
# 旧文件已从仓库移除，可从历史版本恢复：
git show HEAD:src/Data/GameData/levels.json > $env:TEMP\legacy-levels.json
python tools/levelmigrate/migrate_levels.py \
  --legacy $env:TEMP\legacy-levels.json \
  --data src/Data/GameData \
  --proposal-dir <wave-re>/data/level_definition_proposal \
  --budget-csv <wave-re>/data/level_point_budgets.csv \
  --allowed-matrix <wave-re>/data/allowed_levels_matrix.json \
  --wave-counts <wave-re>/data/wave_counts.json \
  --out src/Data/Levels --force

# 只重写 11-50（保留已手工打磨的 1-10）：追加 --min-index 11 --max-index 50
```

| 旧 `levels.json` | 新 schema v2 |
| --- | --- |
| `index` / `id` / `area` / `sub` | 同名 |
| `background` | `terrain.kind` |
| `rows` | `terrain.rows` |
| `playableRows` | `terrain.playableRows` |
| `startingSun` | `startingSun` |
| `firstWaveCountdownTicks` | `waves.firstCountdown` |
| `waveCount` | `waves.count` |
| `availableSeedCount` + 植物序号顺序 | `seedBank.seeds`（locked）或 `seedBank.chooser.pool`（chooser） |
| `allowedZombies` | `allowedZombies`（11-50 由 33×50 允许矩阵覆盖） |
| —（新增） | `points.budgets[]`（11-50 由 `level_point_budgets.csv` 覆盖） |
| `waves[]`（显式） | `waves.mode = "script"` + `script[]` |
| —（新增） | `firstCountdownReplay`、`points.*`、`budgets[]`、`tutorial` |

- `GameData.Waves` / `waves.json` 仍保留，仅用于兼容校验：`waves.json[i]` 必须等于对应关卡的 `waves.count`；新代码不要再写它。
- 旧聚合 `levels.json` 仍可作为 Mod overlay 被 `GameDataLoader.LoadFromDirectory` 读取（无定义时由 `LevelInterpreter.FromLegacy` 合成），但新关卡请用一关一文件。

## 18. 未决项 / 下一步

1. **波次生成**：旧 WaveDirector 已删除；新 LevelRuntime 1-1 按 `forcedZombies → missingZombies → spendBudget` 消费 budgets。其余关卡的逐波/行平滑/生成顺序迁移到新运行时仍需后续对拍。
2. **逐波预算数据**：已齐（50 关 / 886 波，1-10 最终提案 + 11-50 CSV/矩阵/波数）。`plainNormals/pointsAfterFlag/pointsAfterMultiplier/introZombie` 为推导记账值（19 关有登场僵尸），不是 CSV 直接字段。
3. **选卡/解锁进度**：1-1..1-7 `locked`；1-8..5-10 `chooser`，`pool` 为 `GetAwardSeedForLevel` 的“前 N 个 SeedType”，`required=6`（无卡槽升级）。卡槽升级后的 `required=10` 仍需按存档进度在运行时覆盖。
4. **1-1 单行**：wave-re 波次提案的 `terrain.playableRows` 为空；本项目在 1-1 JSON 里显式写 `[2]`，没有代码特例。
5. **奖励**：1-1..1-4 已由 v3 通用 Reward 定义驱动（1-1 Sunflower、1-2 Cherry Bomb、1-3 Wall-nut、1-4 Shovel：`kind:"shovel"`、无新植物、不是 POTATO_MINE）；5 关以后的旧 v2 `reward.seeds` 仍是存量数据，待逐关迁移。
6. **表现素材**：2-1…5-10 没有 `presentation.background/victoryArt`（只有 `gameOverArt` 占位）；1-x 的背景/胜利贴图也多为本地临时帧；教学箭头/文案不在数据内。
7. **specialEvents 执行器**：数据已校验并暴露，尚无消费者；当前 50 关都没有 `specialEvents` 数据。
8. **MT19937**：`NextUInt32` 保持标准 32 位参考向量；游戏内 `NextBelow`/`NextFloatRange` 已按原版 31 位掩码实现。`NextDouble` 仅保留给非波次用途。
9. **CSV 派生字段**：`plainNormals` 依 `forcedZombies` 中普通僵尸计数、`pointsAfterFlag` 按原版公式、`introZombie` 按 `startingLevel` 与 forced 出现位置推导；如需逐位对拍可让 wave-re 直接输出这四列。

## 19. 表现层（旧清单已随 BattleScene 删除）

旧 `src/Presentation/Battle/BattleScene.cs` 已按 legacy-audit 删除；关卡表现由 `src/Level/LevelScene.cs` 消费
`LevelDefinition`/`LevelPlan`（背景、sodRows、hintBand、flagMeter、seedBankSlots 等），不再有 World 平铺字段或按关卡 id 的分支。
