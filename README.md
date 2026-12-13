# PVZGodotZP

用 **Godot 4.8 + C#** 重制《植物大战僵尸》1 代的开源同人工程。

> 目标：以 **PVZ 1.0.0.1051 EN** 的玩法、数值与 UI 为基准，默认简体中文、可切英文；在保持 800×600 经典构图的前提下支持宽屏扩展与 4:3 黑边切换。
>
> 当前范围：**冒险模式 50 关 + 图鉴 + 商店**。1.0.0.1051 原版没有成就/统计页面，按原版不做；迷你游戏、生存、解谜与禅境花园也不在当前范围。

## 重要声明

- 本项目是**非盈利同人项目**，与 PopCap Games / Electronic Arts 无任何关联，也未获其授权。
- 仓库**不包含**任何原版游戏素材（图片、音频、字体、文本、存档等）。游戏必须读取你合法拥有的原版安装。
- 代码以 MIT 许可证发布；《植物大战僵尸》及其素材、商标归其权利人所有。
- 请勿将本项目用于商业用途，也不要分发从原版提取的素材。

详细素材政策见 [docs/ASSET_POLICY.md](docs/ASSET_POLICY.md)。

## 需要的原版安装

开发与运行需要以下两份合法安装（默认中文文本与字体来自中文版，数值/UI 基准来自英文版）：

1. **Plants vs. Zombies 1.0.0.1051 EN**
   - 目录中应有 `main.pak` 与 `PlantsVsZombies.exe`
2. **1.0 汉化第二版 图鉴加强**
   - 目录中应有 `reanim/`、`images/`、`sounds/`、`data/`、`font/`、`properties/LawnStrings.txt`

运行时通过环境变量或首次启动向导指定路径：

```powershell
$env:PVZ_EN_DIR = 'D:\all\Plants_Vs_Zombies_V1.0.0.1051_EN'
$env:PVZ_CN_DIR = 'D:\all\1.0汉化第二版图鉴加强'
```

## 技术基线

- Godot **4.8 stable mono**，C# / .NET 10（Godot 4.8 的 C# 程序集目标为 net10.0）
- 逻辑画布 **800×600**（4:3），窗口默认 1600×1200，可全屏
- 模拟固定 **100 Hz**，渲染插值；逻辑与表现分离
- 数据驱动植物/僵尸/关卡/掉落，预留资源覆盖与 Mod API
- 首发 Windows x64，代码保持跨平台

## 当前状态

- [x] 需求澄清与原始资源侦察
- [x] 工程骨架与仓库初始化
- [x] 原版资源导入 / Reanim 动画管线
- [x] 数据驱动关卡 JSON + LevelInterpreter（每关一文件）
- [x] 1-1 ~ 1-10 可玩（本地素材；1-8 起选卡；原版点数/步态/音效/动态音乐）
- [ ] 2-1 ~ 2-10 夜晚区域（进行中）
- [ ] 冒险 50 关
- [ ] 图鉴 / 商店
- [ ] 还原度验收

路线图见 [docs/ROADMAP.md](docs/ROADMAP.md)，架构见 [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)。

## 开发

需要 **.NET 10 SDK**（`dotnet --list-sdks` 应包含 10.x）。Godot 4.8 的 C# 程序集目标为 `net10.0`。

```powershell
# 1. 还原 NuGet 包并编译
dotnet restore
dotnet build

# 2. 用 Godot 导入并运行（路径按本机安装调整）
& 'D:\all\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64.exe' --path .

# 3. Godot 资源导入（4.8 mono 的 --headless --import 会崩溃，需窗口化）
& 'D:\all\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64.exe' --path . --import
```

> 也可以使用 `scripts/build.ps1` 与 `scripts/run.ps1`（先设置 `GODOT_BIN`）。
> Windows x64 导出见 [docs/EXPORT.md](docs/EXPORT.md)（`scripts/export.ps1`，需要 Godot 4.8 mono 导出模板）。
> 具体的资源提取、转换与首次启动向导会在 M1 完成。

## 目录

```
src/Boot/         启动场景与诊断
src/Core/         纯 C# 模拟核心（无 Godot 依赖）
src/Data/         数据定义、加载与校验
src/Presentation/ 动画、场景、音效等表现层
src/UI/           菜单、HUD、图鉴、商店
src/Modding/      资源覆盖与 Mod API
assets_local/     本地导入素材（被 .gitignore 忽略）
tools/            资源提取/转换工具
docs/             架构、路线图、决策与素材政策
```

## License

代码：[MIT](LICENSE)。原版素材不在许可范围内。
