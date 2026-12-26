# PVZGodotZP

用 **Godot 4.8 + C#** 重制《植物大战僵尸》1 代的开源同人工程。

> 目标：以 **PVZ 1.0.0.1051 EN** 的玩法、数值与 UI 为基准，默认简体中文（可切英文），保持原版 800×600 构图并支持 16:9 宽屏扩展。
> 当前范围：**冒险模式 1-1..5-10（50 关） + 图鉴 + 商店**；不包含小游戏、生存、解谜和禅境花园。

## 重要声明

- 本项目是**非盈利同人项目**，与 PopCap Games / Electronic Arts 无任何关联，也未获其授权。
- 仓库**不包含**任何原版游戏素材（图片、音频、字体、文本、存档等）。游戏运行时必须读取你合法拥有的原版安装；发布用的纯运行包也不公开分发这些素材。
- 本项目源代码以 **GNU GPL v3.0** 发布（见 [LICENSE](LICENSE)）；《植物大战僵尸》及其素材、商标归其权利人所有。
- 请勿将本项目用于商业用途，也不要分发从原版提取的素材。

署名、第三方来源、许可和修改说明统一见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。

## 运行

### Windows x64 发布包

保持以下文件在同一目录，直接运行 `PVZGodotZP.exe`：

```text
PVZGodotZP.exe
PVZGodotZP.pck
data_PVZGodotZP_windows_x86_64/
assets/startup_slice/
assets_local/generated/widescreen_16x9/
```

目标机不需要另装 .NET 10（运行时随 `data_*` 自带），需要 64 位 Windows。Windows SmartScreen 可能提示未知发布者。发布包不包含截图、视频、测试工具或脚本。

### 源码运行

需要 **.NET 10 SDK**（`dotnet --list-sdks` 包含 10.x）和 Godot 4.8 stable mono。先准备自己的合法原版安装素材：

```powershell
$env:PVZ_STARTUP_ASSET_ROOT = 'D:\all\项目\PVZGodotZP\assets_local\generated\startup_slice'
dotnet build
& 'D:\all\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64.exe' --path .
```

素材导入/转换见 [docs/ASSET_PIPELINE.md](docs/ASSET_PIPELINE.md)。Godot 4.8 mono 的 `--headless --import` 会崩溃，资源导入必须窗口化。

## 当前内容

- 冒险模式 1-1..5-10 全部 schema v3、可路由；从 5-10 最终 Boss 通关后回到 1-1。
- 原版 **49 种植物**主体功能均已实现（包含商店 8 种紫卡升级植物与 Imitater），以及投手/抛投、玉米黄油、梯子僵尸、冰车、蹦极、咖啡豆、蒜、叶子保护伞、金盏花、西瓜投手、巨人/小鬼和 Zomboss。
- 5-5 Bungee Blitz 传送带特殊关、5-10 最终 Boss 传送带、图鉴、商店与各关卡奖励/解锁。
- 原版动画/音效/粒子/层级/冷却/内存卡槽与部分原版行为细节；测试与独立审计记录见 `docs/`。
- 宽屏：默认 4:3 800×600，可在设置中切 16:9（额外场景/主菜单宽图，不改逻辑坐标）。

当前能力与证据入口是 [docs/CURRENT_CAPABILITIES.md](docs/CURRENT_CAPABILITIES.md) 和该表链接的专题文档；历史进度段有标注。

## 宽屏美术来源

16:9 主菜单与标题的扩展贴图使用了 **[HenryJk / PvZWidescreen](https://github.com/HenryJk/PvZWidescreen)** 的宽屏版贴图（GPL-3.0）；相关素材由 X1aoYuan 重新打包为 `Plants_Vs_Zombies_V1.0.0.1051_CN_Widescreen_FixByX1aoYuan.zip`，本项目只改用其中的三张主菜单宽图和一张标题宽图（文件名规范化；以本地 gitignored 的 `assets_local/generated/widescreen_16x9/` 形式存在，不进入仓库）。底图仍是原版素材权利人的作品；详细署名、修改和许可见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。

## 开发

```powershell
dotnet restore
dotnet build
# 测试
dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj
```

- 引擎：Godot 4.8 stable mono；C# / .NET 10；逻辑画布 800×600，模拟 100 Hz。
- 逻辑与表现分离：输入/模拟在 `src/Actors` 与 `src/Level` 的 runtime，表现层在 `src/Presentation` 与 `src/UI`。
- 关卡数据在 `src/Data/Levels/*.json`（schema v3），游戏数据在 `src/Data/GameData/`；新增内容走统一数据驱动解释器。
- 测试/Core：`tests/PVZGodotZP.Core.Tests`；素材、能力、关卡校验及 golden 命令见 `docs/`。
- 导出：`scripts/export.ps1 -Configuration Release -OutputDir <dir> -Verify`，说明见 [docs/EXPORT.md](docs/EXPORT.md)。发布目录只保留运行所需文件（exe、pck、data_*、素材），不放截图/视频/测试报告/脚本。

## 目录

```text
src/Boot/          启动场景与诊断
src/Core/          纯 C# 常量、几何、RNG、时钟（无 Godot 依赖）
src/Data/          数据定义、加载、校验、schema v3
src/Level/         统一 LevelScene/LevelRuntime、Actor 场景桥、HUD、本地化
src/Actors/        ActorCatalog、组件、纯状态机
src/Presentation/  Reanim 运行时、Actor Sprite 等表现层
src/UI/            菜单、HUD、图鉴、商店
src/Modding/       资源覆盖 / Mod 数据入口（当前边界见能力表）
assets_local/      本地导入素材（gitignored，不提交）
tools/             资源提取/转换工具
docs/              架构、参考/审计记录与素材政策
tests/             Core 测试与证据
```

## 已知边界

- 当前只覆盖冒险模式；小游戏、生存、解谜、禅境花园不在范围。
- 尚未无辅助自然逐关清完 50 关；5-10 未从 40000 血自然完整打到死。主线验收见 [docs/W5_FINAL_ACCEPTANCE_R138.md](docs/W5_FINAL_ACCEPTANCE_R138.md)。
- 通关后 W5 重玩变体（+10 波、完成 1-5 后全卡池等）按范围延期。
- 若干表现/音效/边界 polish debt 在 Timeline 与 docs 留存，不阻断当前主线验收。

## License

除另有说明外，本项目源代码以 **GNU GPL v3.0** 发布，完整许可证见 [LICENSE](LICENSE)。Godot Engine 4.8 与 .NET 等第三方组件仍按各自许可。原版《植物大战僵尸》素材不在本项目许可范围内（权利归 PopCap/EA）。宽屏版贴图来自 HenryJk/PvZWidescreen（GPL-3.0）并经 X1aoYuan 打包；详细署名、来源、修改与许可说明见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。
