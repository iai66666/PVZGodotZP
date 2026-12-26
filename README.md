# PVZGodotZP

用 **Godot 4.8 + C#** 重制《植物大战僵尸》1 代的开源同人工程。

> 基准：**PVZ 1.0.0.1051 EN** 的玩法、数值与 UI；默认简体中文（可切英文），逻辑画布 800×600，可切 16:9 宽屏扩展。
> 当前范围：**冒险模式 1-1..5-10（50 关）+ 图鉴 + 商店**；不包含小游戏、生存、解谜和禅境花园。

## 重要声明

- 本项目是**非盈利同人项目**，与 PopCap Games / Electronic Arts 无任何关联，也未获其授权。
- 本项目的所有代码均为AI产物，开发者仅进行纠错和方向上的引导。
- 本仓库**不包含**任何《植物大战僵尸》原版素材（图片、音频、字体、文本等）。从源码运行需要另行下载下面的资源文件包。
- 本项目源代码以 **GNU GPL v3.0** 发布（见 [LICENSE](LICENSE)）；《植物大战僵尸》及其素材、商标归其权利人所有。
- 严禁将资源用于商业用途，或把资源重新提交到 GitHub 等公开托管平台。

## 资源文件下载（源码运行必需）

GitHub 官方可能对含疑似版权游戏素材的仓库执行 DMCA 下架。为避免整个源代码仓库被误封，**原版素材不放在本仓库中**，改为单独的网盘资源包提供。

**资源文件下载链接：** [百度网盘](https://pan.baidu.com/s/1ul-fdpLkumLJNazqtEdN2Q?pwd=dvxn)　提取码：`dvxn`  
文件名：`PVZGodotZP-resources.zip`

下载后请把 zip **解压到本仓库根目录**，解压后的目录应为：

```text
PVZGodotZP/
├─ assets_local/
│  ├─ README.md
│  └─ generated/
│     ├─ startup_slice/       # 主要原版素材：图、音频、reanim、字体、本地化等
│     ├─ widescreen_16x9/     # 16:9 主菜单/标题宽屏扩展图
│     └─ hd_texture_pack/     # 仅商店页使用的 29 张高分辨率贴图
```

也就是让 `assets_local/generated/startup_slice/` 与本仓库的 `README.md` 同级。**不要把 `assets_local` 提交、push 或上传到 GitHub。**

> 该资源包只含运行时素材，不含游戏代码。Windows 发布包（单独文件）已经带好所需素材，无需再从网盘下载。资源包内素材的权利归 PopCap/EA 所有；仅用于你合法拥有原版游戏后的本地同人运行。

素材政策见 [docs/ASSET_POLICY.md](docs/ASSET_POLICY.md)。

## 从源码运行

需要 **.NET 10 SDK** 和 **Godot 4.8 stable mono**，以及上面下载并解压好的资源文件包。

```powershell
dotnet build PVZGodotZP.sln -c Debug
$env:PVZ_STARTUP_ASSET_ROOT = "D:\all\项目\PVZGodotZP\assets_local\generated\startup_slice"
& "D:\all\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64.exe" --path .
```

请把示例路径换成你自己的仓库/Godot 路径。Godot 4.8 mono 的 `--headless --import` 可能崩溃；资源导入应使用窗口化编辑器。源码中已不包含开发期 probes/tests/tools/SavePresets。

## 当前内容

- 冒险模式 1-1..5-10，schema v3、可路由；5-10 最终 Boss 通关后回到 1-1；5-5 Bungee Blitz 与 5-10 Boss 传送带均在内。
- 原版 **49 种植物**主体功能，包括商店 8 种紫卡升级植物与 Imitater；以及原版僵尸、Boss、投手、冰车、蹦极、咖啡豆、蒜、叶子保护伞、金盏花、西瓜投手、巨人/小鬼和 Zomboss。
- 图鉴、商店（翻页/购买/确认弹窗）、各关卡奖励/解锁、宽屏 16:9 与 4:3、原版动画/音效/粒子/层级/冷却/内存卡槽等。
- 宽屏主菜单/标题部分贴图来自 **[HenryJk / PvZWidescreen](https://github.com/HenryJk/PvZWidescreen)**（GPL-3.0，经 X1aoYuan 打包），署名与修改详见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。

## 目录

```text
src/Boot/          启动入口
src/Core/          纯 C# 规则、几何、RNG、时钟（无 Godot 依赖）
src/Data/          数据定义、加载、校验、模式与关卡 JSON
src/Actors/        Actor 组件与纯状态机
src/Level/         LevelScene / LevelRuntime / 场景桥 / HUD / 本地化
src/Presentation/  Reanim、Actor Sprite 等表现层
src/UI/            菜单、图鉴、商店等界面
src/Scenes/        启动场景
assets_local/      原版素材（Git 忽略；从网盘资源包获得）
docs/              架构与素材政策
```

## 许可与第三方

- 源代码：**GNU GPL v3.0**（[LICENSE](LICENSE)）。
- 第三方组件、宽屏贴图署名：见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。
- 架构说明：[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)；素材政策：[docs/ASSET_POLICY.md](docs/ASSET_POLICY.md)。
- 《植物大战僵尸》原版素材、角色、名称与商标归 PopCap/EA 所有；本项目不使用原版素材来授予任何权利，也不以任何方式暗示官方认可。

[![](https://img.shields.io/badge/powered_by-dsh-4D6BFE?style=flat-square&logo=deepseek&logoColor=white)](https://github.com/deepseek-ai/deepseek-harness)
