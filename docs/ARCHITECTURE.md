# 架构说明

PVZGodotZP 以 Godot 4.8（C# / .NET 10）重制《植物大战僵尸》1 代冒险模式。

- **逻辑画布** 800×600，可扩展到 16:9；**模拟 100Hz**，逻辑与表现分离。
- **数据驱动**：关卡在 `src/Data/Levels/*.json`（schema v3），植物/僵尸/子弹等定义在 `src/Data/GameData/`；运行时消费 `LevelPlan` 与定义数据，不按关卡 id 硬编码。
- **确定性**：核心逻辑使用固定步长和种子化 RNG。

## 代码分层

| 目录 | 作用 |
| --- | --- |
| `src/Boot/` | 启动入口、参数分派、默认场景选择 |
| `src/Core/` | 纯 C# 规则、几何、RNG、时空/波次/经济规则（无 Godot 依赖） |
| `src/Data/` | JSON 定义、加载、校验、`LevelInterpreter` 等 |
| `src/Actors/` | Actor 组件、状态机、模拟宿主接口 |
| `src/Level/` | `LevelScene` / `LevelRuntime`、场景桥、阶段机、HUD |
| `src/Presentation/` | Reanim 播放、Sprite、粒子、阴影等表现 |
| `src/UI/` | 菜单、图鉴、商店、设置等 |
| `src/Scenes/` | 启动场景 |

## 构建

需要 Godot 4.8 stable mono 与 .NET 10 SDK。素材必须先按根目录 README 的说明准备好 `assets_local/generated/`。

```powershell
dotnet build PVZGodotZP.sln -c Debug
```

从仓库运行时设置 `PVZ_STARTUP_ASSET_ROOT` 指向 `assets_local/generated/startup_slice`，再用 Godot 打开/运行本目录。发布包由 Godot 的 Windows Desktop 导出预设生成。

## 约定

- 原版素材不进入 Git（见 `docs/ASSET_POLICY.md` 与根目录 README）。
- 玩法以 EN 1.0.0.1051 为基准；中文版仅作本地化文本/字体来源。
- 冒险 50 关范围外的模式未实现。
