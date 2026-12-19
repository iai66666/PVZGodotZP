# PVZGodotZP

用 **Godot 4.8 + C#** 重制《植物大战僵尸》1 代的开源同人工程。

> 目标：以 **PVZ 1.0.0.1051 EN** 的玩法、数值与 UI 为基准，默认简体中文、可切英文；在保持 800×600 经典构图的前提下支持宽屏扩展与 4:3 黑边切换。
>
> 当前范围：**冒险模式 50 关 + 图鉴 + 商店**。1.0.0.1051 原版没有成就/统计页面，按原版不做；迷你游戏、生存、解谜与禅境花园也不在当前范围。

## 重要声明

- 本项目是**非盈利同人项目**，与 PopCap Games / Electronic Arts 无任何关联，也未获其授权。
- 仓库**不包含**任何原版游戏素材（图片、音频、字体、文本、存档等）。游戏必须读取你合法拥有的原版安装。
- 本项目源代码以 **GNU GPL v3.0** 许可证发布（见 `LICENSE`）；《植物大战僵尸》及其素材、商标归其权利人所有。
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

## 可选：高清模式（r107，r108 修复发布包路径与关内即时生效）

默认使用原版 startup_slice 贴图。若你手上有**原版替换式“高清修复”PAK**，先在本地生成（gitignored 的）HD 镜像：

```powershell
python -X utf8 tools/prepare_hd_texture_pack.py --pak "<植物大战僵尸高清修复贴图.pak 的路径>"
```

然后在 **主菜单/暂停 → Options → 更多设置 → “HD Textures / 高清模式”** 勾选（默认关；`video/hd_textures` 持久化）。
主菜单在 Back 关页时即时重建；**暂停中的当前关卡也在点选时立即生效**（r108：同一批 `Texture2D` 对象原地重传 + 种子卡帧缓存失效，不重开、不推进模拟/RNG）。
发布包把 HD 镜像放在 `assets/hd_texture_pack/`（与 `assets/startup_slice/` 同级）或 r107 的 `assets_local/generated/hd_texture_pack/` 都能识别；开发树默认用后者；`PVZ_HD_TEXTURE_ROOT` 可显式覆盖。运行时按候选目录顺序探测，只接受带 `kind=hd_texture_pack`、含 `files{...mirror}` 的有效 `manifest.json`；找不到时安全回退原版。
优先级固定为 **16:9 专属宽图 > 本地化覆盖 > HD 镜像 > 原版**：HD 不改坐标/裁切/逻辑，也不会覆盖 16:9 主菜单 3 张宽图。
r115 起所有有 reanim 的种子卡包（含魅惑菇/大嘴花/土豆雷）在 HD 开/关时都统一用缓存 reanim 首帧（HighResolutionFrame，图鉴/其他卡包同源），不再让旧 packet_plants.png 预烘焙 cel 优先；sheet 仅作卡无可用 reanim 时的最后兜底。
细节与证据见 [docs/HD_TEXTURES.md](docs/HD_TEXTURES.md)；HD pk 的来源/许可提示见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。

## 技术基线

- Godot **4.8 stable mono**，C# / .NET 10（Godot 4.8 的 C# 程序集目标为 net10.0）
- 逻辑画布 **800×600**（4:3），窗口默认 800×600，可全屏
- 模拟固定 **100 Hz**（1 tick = 10 ms）；逻辑与表现分离，当前渲染直接读取最新逻辑位置（位置插值尚未接入；Reanim 动画自身仍插值）
- 数据驱动植物/僵尸/关卡/掉落；已有有限的数据/关卡覆盖入口，完整 Mod API 尚未实装（边界见[当前能力表](docs/CURRENT_CAPABILITIES.md)）
- 首发 Windows x64，代码保持跨平台

## 当前状态

> **当前能力状态的唯一入口是 [docs/CURRENT_CAPABILITIES.md](docs/CURRENT_CAPABILITIES.md)**（机器可读快照：[docs/CURRENT_CAPABILITIES.json](docs/CURRENT_CAPABILITIES.json)）。
>
> 该表由 [tools/capabilities/CapabilityReport.csproj](tools/capabilities/CapabilityReport.csproj) 生成，并由 `dotnet test` 的 `CapabilityReportTests` 校验：可路由关卡、schema、`capabilities.levelScene`、角色 `implemented/dataOnly` 数量全部实时取自关卡 JSON、`actors.json`、`LevelSceneRoute`、`ActorCatalog`；功能状态只登记在 [src/Data/GameData/capabilities.json](src/Data/GameData/capabilities.json)。**不要在本文件或专题文档里再手写一份“当前可玩到哪”的清单。**
>
> 改了关卡/角色数据、路由或功能登记后，运行：
>
> ```powershell
> dotnet run --project tools/capabilities/CapabilityReport.csproj -- --write
> dotnet run --project tools/capabilities/CapabilityReport.csproj -- --check
> ```

<details>
<summary>历史手工清单（1-1 时期，已过时；仅保留作历史记录）</summary>

- [x] 需求澄清与原始资源侦察
- [x] 工程骨架与仓库初始化
- [x] 原版资源导入 / Reanim 动画管线
- [x] 数据驱动关卡 JSON + LevelInterpreter（每关一文件）
- [x] **1-1 新 LevelScene 可玩**（统一 Intro 街道预览→可选选卡→铺草→可选 READY→P_01/Z_01 战斗；30/60 fps GUI 验收）
- [ ] 1-2 ~ 5-10 迁移到新 LevelScene（入口显示“关卡重建中”，不回到旧 BattleScene）
- [ ] 2-1 ~ 2-10 夜晚区域（进行中）
- [ ] 冒险 50 关
- [ ] 图鉴 / 商店
- [ ] 还原度验收

</details>

当前能力与范围以[当前能力表](docs/CURRENT_CAPABILITIES.md)为准；专题文档里的早期进度段已标注为历史。新关卡架构见 [docs/LEVEL_SCENE.md](docs/LEVEL_SCENE.md)、Actor 运行时见 [docs/ACTOR_RUNTIME.md](docs/ACTOR_RUNTIME.md)。旧 BattleScene/旧 Simulation 已按审计删除；路线图见 [docs/ROADMAP.md](docs/ROADMAP.md)，架构见 [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)。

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
> 发布目录不需要 `.bat`：直接双击 `PVZGodotZP.exe` 会从 exe 同目录 `assets/startup_slice` 读取素材并进入标题/加载流程。
> 资源提取/转换见 [docs/ASSET_PIPELINE.md](docs/ASSET_PIPELINE.md)，导出与启动解包见 [docs/EXPORT.md](docs/EXPORT.md)。（原文“会在 M1 完成”是早期计划，已过时。）

## 目录

```
src/Boot/         启动场景与诊断
src/Core/         纯 C# 常量/几何/RNG/时钟（无 Godot 依赖）
src/Data/         数据定义、加载、校验、schema v2/v3
src/Level/        统一 LevelScene/LevelRuntime、Actor 场景桥、HUD/本地化
src/Actors/       ActorCatalog/组件/纯状态机（无场景依赖）
src/Presentation/ Reanim 运行时、Actor Sprite 等表现层
src/UI/           菜单、HUD、图鉴、商店
src/Modding/      资源覆盖与 Mod API 规划占位（当前只有 README）
assets_local/     本地导入素材（被 .gitignore 忽略）
tools/            资源提取/转换工具
docs/             架构、路线图、决策与素材政策
```

## License

除另有说明外，本项目源代码以 **GNU GPL v3.0** 发布，完整许可证见 [LICENSE](LICENSE)。Godot/.NET 等第三方组件仍按各自许可。原版《植物大战僵尸》素材不在本项目许可范围内（权利归 PopCap/EA）。可选的宽屏补丁主菜单素材来自 HenryJk/PvZWidescreen（GPL-3.0）并可能经 X1aoYuan 打包；可选的 HD 贴图来自用户提供的 `植物大战僵尸高清修复贴图.pak`（本地 gitignored、不提交；包内未发现独立许可/作者说明）。署名、来源与修改说明见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。