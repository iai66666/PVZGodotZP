# Capability report generator

生成并校验仓库的**当前能力表**：

- `docs/CURRENT_CAPABILITIES.md` — 人读的唯一“现在做到哪里”入口；
- `docs/CURRENT_CAPABILITIES.json` — 同一次计算得到的机器可读快照。

## 命令

```powershell
# 重新生成（改了关卡/角色数据、路由或功能登记表之后）
dotnet run --project tools/capabilities/CapabilityReport.csproj -- --write

# 只检查产物是否与当前工作树一致（不写文件；过期时 exit 1）
dotnet run --project tools/capabilities/CapabilityReport.csproj -- --check

# 在别的目录运行时可显式指定仓库根
dotnet run --project tools/capabilities/CapabilityReport.csproj -- --check --root D:\all\项目\PVZGodotZP
```

## 事实从哪里来（避免两份手写状态）

1. **关卡路由**：`GameDataLoader.LoadEmbedded()` 读当前 `src/Data/Levels/*.json`，逐关调用真实的 `LevelSceneRoute.IsImplemented` / `GetUnsupportedReason`。不是脚本自己重写一套路由条件；`schemaVersion`、handler、`capabilities.levelScene` 与解释器结果都由 C# 运行时给出。每关的 `minigameMode` / `conveyorMode` 也从关卡定义读取。
2. **角色**：`ActorCatalog.LoadEmbedded()` 读当前 `actors.json`，按 `ActorDefinition.Status`（`implemented` / `dataOnly`）统计并列出 ID。
3. **功能与范围**：唯一手工维护的是 `src/Data/GameData/capabilities.json`（功能 id、分组、名称、状态、摘要、源码/数据证据路径、测试/探针路径）。它**不登记关卡或角色数量**。

生成器不读 git、不用时间戳；相同工作树输出相同字节。

## 文件

- `CapabilityReportBuilder.cs` — 共享的构建/渲染逻辑；生成器 exe 与 `tests/PVZGodotZP.Core.Tests/CapabilityReportTests.cs` 通过 csproj 的 `Compile Include ... Link` 使用同一份文件，避免生成器与测试各写一套。
- `Program.cs` — CLI（`--write` / `--check` / `--root`）、找仓库根、无 BOM UTF-8 写入。
- `CapabilityReport.csproj` — net10.0 控制台项目，引用 `src/Core/PVZGodotZP.Core.csproj`。
- 输入登记表：`src/Data/GameData/capabilities.json`。
- 产物：`docs/CURRENT_CAPABILITIES.md`、`docs/CURRENT_CAPABILITIES.json`（请勿手改）。

## 什么时候必须重跑

- 改 `src/Data/Levels/*.json`（schema、capabilities、minigameMode/conveyorMode 等任何影响路由或表格的字段）；
- 改 `src/Data/GameData/actors.json` 的 `status` 或角色清单；
- 改 `LevelSceneRoute.cs` / `LevelInterpreter` / 已实现 handler 等影响路由的代码；
- 改 `src/Data/GameData/capabilities.json` 的功能状态、摘要或证据列表。

## 自动校验

- `dotnet run --project tools/capabilities/CapabilityReport.csproj -- --check`：逐字比较两个产物与当前计算。
- `dotnet test tests/PVZGodotZP.Core.Tests/PVZGodotZP.Core.Tests.csproj --filter FullyQualifiedName~CapabilityReportTests`：
  - 用当前 `GameDataLoader`、`ActorCatalog` 与 `LevelSceneRoute` 重算，逐字比对 `docs/CURRENT_CAPABILITIES.md` / `.json`；
  - 校验 JSON 里每一行的 `routable` / `unsupportedReason` / `declaresLevelScene` 等与真实路由一致；
  - 校验 actors 的 ID 清单和数量与 `ActorCatalog` 一致；
  - 校验功能登记表状态合法、id 唯一、所有证据/测试路径存在，`implemented` 项至少登记一条测试或探针，且关键功能 id（almanac/store/wallnut_bowling/whack_a_zombie/coins/cn_v2）仍被登记。

任何一项改了却没有重跑生成，测试会指出生成文件过期；重跑 `--write` 再提交两个产物即可。
