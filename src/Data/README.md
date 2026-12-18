# Data

数据定义、加载、schema 校验与解释。

> **当前能力状态**以 [docs/CURRENT_CAPABILITIES.md](../docs/CURRENT_CAPABILITIES.md) 为准（机器可读快照：[docs/CURRENT_CAPABILITIES.json](../docs/CURRENT_CAPABILITIES.json)）。下面只写数据层的当前职责；可路由关卡数、schema 分布和角色 `implemented/dataOnly` 数量不在这里手写。

- `Levels/*.json`：每关一个定义（格式见 [docs/LEVEL_FORMAT.md](../docs/LEVEL_FORMAT.md)）。关卡文件目前是 **schema v2 与 v3 并存**：v3 可以只是元数据（例如 `completion.finishesAdventure`），是否可路由由 `LevelSceneRoute` 同时检查 schema、handler、`capabilities.levelScene` 与解释器结果；没有 ID 白名单。内置关卡作为嵌入式资源编入 Core 程序集，**改内置关卡仍需重新编译**；不重编译的覆盖入口是 `--level-file` / `--level-dir`。50 关的逐波预算来自 wave-re 的 `level_point_budgets.csv` / `allowed_levels_matrix.json` / `wave_counts.json`（886 波，见迁移脚本）。
- `GameData/plants.json`、`zombies.json`、`waves.json`：全局表（植物 / 僵尸 / 波数兼容表）。
  - `plants.json`/`zombies.json` 每条记录带统一 `actorId`（P_01.. / Z_01..）。
  - `GameData/actors.json`：植物/僵尸统一 Actor 配置（生命/伤害/速度/攻击间隔/投射物/muzzle/reanim/attachment/appearance/components）；schema 与证据见 [docs/ACTOR_RUNTIME.md](../docs/ACTOR_RUNTIME.md)，由 `tools/actorforge/generate_actors.py` 生成。每个角色的 `status`（`implemented` / `dataOnly`）是角色能力计数来源。
  - `GameData/almanac.json`、`store.json`、`cards.json`、`particles.json`、`music_schemes.json`：图鉴、商店、卡片身份与表现数据。
  - `GameData/capabilities.json`：**功能状态登记表**（不是游戏运行时数据）：只写功能条目、范围/边界与证据路径，供 `tools/capabilities` 生成文档；不要把关卡或角色数量抄进来。
- `LevelDefinition.cs`：关卡 schema 模型（v2、v3；详见文件头注释）。
- `LevelLoader.cs`：每关一文件的加载、覆盖与合并（嵌入资源 / 目录 / 单文件）。
- `LevelValidator.cs`：结构、目录一致性与 SEED/ZOMBIE 引用校验，错误带文件与 JSON 路径。
- `LevelInterpreter.cs`：把定义解释成模拟层可消费的 `LevelPlan`（行/卡槽/波次预算/教学/模式等）。
- `LevelProjection.cs`：把定义投影成旧的平铺 `LevelDef`（兼容过渡）。
- `GameDataLoader.cs`：启动加载入口；`--level-file` / `--level-dir` 可覆盖，`--validate-levels` 单独校验。
- 迁移工具：`tools/levelmigrate/migrate_levels.py`（旧 `levels.json` → 每关一文件）。
- 测试：`tests/PVZGodotZP.Core.Tests/LevelSchemaTests.cs`、`LevelInterpreterTests.cs`、`WaveBudgetComposerTests.cs`；能力表一致性在 `CapabilityReportTests.cs`。

> 历史说明（已过时，仅保留上下文）：本文件早期写的是“每关一个 schema v2 定义、新增/修改关卡不需要重编译”“LevelDefinition.cs：关卡 schema 模型（v2）”。现状以上面的 v2/v3 双版本、内置资源重编译与覆盖入口说明为准；旧文字保留在版本历史。
