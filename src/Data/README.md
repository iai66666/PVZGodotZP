# Data

数据定义、加载、schema 校验与解释。

- `Levels/*.json`：50 关定义（schema v3）。内置关卡编译进 Core 程序集，修改后需重新编译。
- `GameData/plants.json` / `zombies.json` / `actors.json`：植物、僵尸与 Actor 配置。
- `GameData/almanac.json` / `store.json` / `cards.json` / `particles.json` / `music_schemes.json`：图鉴、商店、卡片与表现数据。
- `LevelDefinition.cs` / `LevelLoader.cs` / `LevelValidator.cs` / `LevelInterpreter.cs` / `GameDataLoader.cs`：关卡 schema、加载、校验与解释。
- `LevelSceneRoute` / `LevelPlan` 决定关卡是否路由以及模拟层消费的关卡计划。

数据分层和运行方式见根目录 README 与 `docs/ARCHITECTURE.md`。
