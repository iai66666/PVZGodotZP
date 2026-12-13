# Data

数据定义、加载、schema 校验与解释。

- `Levels/*.json`：每关一个 schema v2 定义（文档：`docs/LEVEL_FORMAT.md`），新增/修改关卡不需要重编译。50 关的逐波预算来自 wave-re 的 `level_point_budgets.csv` / `allowed_levels_matrix.json` / `wave_counts.json`（886 波，见迁移脚本）。
- `GameData/plants.json`、`zombies.json`、`waves.json`：全局表（植物 / 僵尸 / 波数兼容表）。
- `LevelDefinition.cs`：关卡 schema 模型（v2）。
- `LevelLoader.cs`：每关一文件的加载、覆盖与合并（嵌入资源 / 目录 / 单文件）。
- `LevelValidator.cs`：结构、目录一致性与 SEED/ZOMBIE 引用校验，错误带文件与 JSON 路径。
- `LevelInterpreter.cs`：把定义解释成模拟层可消费的 `LevelPlan`（行/卡槽/波次预算/教学）。
- `LevelProjection.cs`：把定义投影成旧的平铺 `LevelDef`（兼容过渡）。
- `GameDataLoader.cs`：启动加载入口；`--level-file` / `--level-dir` 可覆盖，`--validate-levels` 单独校验。
- 迁移工具：`tools/levelmigrate/migrate_levels.py`（旧 `levels.json` → 每关一文件）。
- 测试：`tests/PVZGodotZP.Core.Tests/LevelSchemaTests.cs`、`LevelInterpreterTests.cs`、`WaveBudgetComposerTests.cs`。
