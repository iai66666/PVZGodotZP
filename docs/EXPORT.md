# Windows x64 导出（Godot 4.8 mono / C#）

本文描述主工程 `PVZGodotZP` 的 Windows x64 导出流程、素材排除策略与外部素材根用法。
导出预设见仓库根目录的 `export_presets.cfg`，自动化脚本见 `scripts/export.ps1`。

## 1. 前置条件

| 依赖 | 要求 |
| --- | --- |
| 引擎 | Godot `4.8.stable.mono.official`（C#/.NET 版，**不是**标准版） |
| .NET SDK | `10.0.100`+，`rollForward: latestFeature`（本机实测 10.0.405） |
| 解决方案 | 仓库根目录的 `PVZGodotZP.sln`，必须包含 `ExportDebug|Any CPU` / `ExportRelease|Any CPU` 配置 |
| 导出模板 | `%APPDATA%\Godot\export_templates\4.8.stable.mono\`，含 `version.txt`（`4.8.stable.mono`）、`windows_debug_x86_64.exe`、`windows_release_x86_64.exe` 及 console 包装器 |

模板来自官方 `Godot_v4.8-stable_mono_export_templates.tpz`（约 1.18 GB）。
本机已安装 Windows x64 debug/release 子集；缺失时导出会报 “No export template found”。

**.sln 为什么必需**：Godot 4 的 C# 导出用 `ExportDebug` / `ExportRelease` 解决方案配置构建程序集。
没有 `.sln`（或没有这两个配置）时 Godot 可能仍以退出码 0 结束，但 `data_*` 目录里没有 `PVZGodotZP.dll`，
游戏启动即失败。`scripts/export.ps1` 会显式检查程序集，不能只看退出码。

## 2. 一键导出

```powershell
# Debug（默认输出到 build\）
pwsh ./scripts/export.ps1 -Configuration Debug

# Release（单独目录，保留 Debug 产物）
pwsh ./scripts/export.ps1 -Configuration Release -OutputDir build\release -Verify
```

脚本参数：

| 参数 | 默认值 | 说明 |
| --- | --- | --- |
| `-Configuration` | `Debug` | `Debug` 或 `Release` |
| `-GodotExe` | `$env:GODOT_BIN` → 本机已知路径 → PATH | Godot 4.8 mono 控制台 exe 绝对路径 |
| `-OutputDir` | `build` | 相对仓库根或绝对路径；目录不存在会自动创建 |
| `-Preset` | `Windows Desktop` | 导出预设名 |
| `-SkipPrebuild` | 关 | 跳过 `dotnet build` 预检（Godot 导出时仍会构建 C#） |
| `-Verify` | 关 | 导出后运行 `--headless --quit-after 60` 并检查退出码（Debug 用 console wrapper，Release 用主 exe） |

等价的原生命令（在本机）与导出预设一致：

```powershell
$godot = "D:\all\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe"
& $godot --path . --export-debug   "Windows Desktop" build\PVZGodotZP.exe
& $godot --path . --export-release "Windows Desktop" build\release\PVZGodotZP.exe
```

**不要给导出命令加 `--headless`**：Godot 4.8 mono 对含 `.csproj` 的项目做无头导入会崩溃（见 `docs/GODOT_BUILD_NOTES.md`）。
导出期间会短暂弹出 Godot 窗口，无需人工操作；导出完成后自动退出。

## 3. 导出产物

无论是 Debug 还是 Release，输出目录都包含：

```text
build/
  PVZGodotZP.exe                        # 自包含 Godot 运行时
  PVZGodotZP.pck                        # 独立资源包（binary_format/embed_pck=false）
  PVZGodotZP.console.exe                # 控制台包装器，用于查看日志/无头验证
  data_PVZGodotZP_windows_x86_64/       # C# 程序集 + 自包含 .NET 10 运行时
    PVZGodotZP.dll
    PVZGodotZP.Core.dll
    GodotSharp.dll
    coreclr.dll / hostfxr.dll / ...
```

分发时必须同时带上 `PVZGodotZP.exe`、`PVZGodotZP.pck`、整个 `data_*` 目录，以及 exe 同目录的
`assets/startup_slice/`（唯一一份；`scripts/export.ps1` 只生成上面的运行时产物，发布打包时再把素材放到 exe 旁）；**只拷 exe 无法运行**。
Windows 下直接双击（或命令行无参）`PVZGodotZP.exe` 会从 exe 目录定位 `assets/startup_slice`，
自动进入 `TitleScene` 标题/加载流程，默认窗口 800×600；已保存的 `fullscreen` 设置仍由 `MenuSettings` 应用，
存档默认保持 `user://profile.json`。`Play-PVZ*.bat` 的环境变量与 `--scene` 调用继续兼容，且优先于无参默认值。
目标机不需要另装 .NET 10（运行时已随 `data_*` 自带），但需要 64 位 Windows。

Release 导出**没有** `PVZGodotZP.console.exe`：Godot 的 `debug/export_console_wrapper` 只在 debug 导出生成包装器，
release 模板不生成。Release 验证直接运行 `PVZGodotZP.exe --headless ...`（退出码可用，日志输出到启动它的控制台）。

## 4. 素材排除策略（公开构建不含原版素材）

`export_presets.cfg` 使用：

```ini
export_filter="all_resources"
exclude_filter="assets_local/*, docs/evidence/*, docs/*, tools/*, work/*, tests/*, scripts/*, build/*, .github/*, .git/*, */obj/*, */bin/*, global.json, *.md, *.ps1, *.py, *.sln, *.csproj, *.user, *.pck, *.exe"
```

- `assets_local/**`：从用户自己的原版安装提取/转换的素材（Git 忽略），**永不进入 PCK**。
- `docs/evidence/**`、`tools/**`、`work/**`、`tests/**`：本地研究、工具与测试，不发布。
- `build/**`：避免把上一次导出产物再次打包。
- `*/obj/**`、`*/bin/**`、`global.json`：C# 构建中间文件与 SDK 配置不是运行时资源。
- `*.pck` / `*.exe`：防止递归包含。

验证 PCK 内容（不会解包，只读目录表）：

```powershell
# 期望输出 “0 matching entries”
pwsh ./scripts/pck-list.ps1 build\PVZGodotZP.pck -Filter "assets_local*"

# 按顶层目录汇总；应只有 src、.godot 等代码/场景资源（PCK v4 路径不带 res:// 前缀）
pwsh ./scripts/pck-list.ps1 build\PVZGodotZP.pck -Summary
```

`assets_local/` 已在 `.gitignore` 中，仓库与发布包都不应包含原版图片、音频、reanim、字体或文本。

## 5. 外部素材根（标题 / 菜单 / LevelScene）

标题、菜单与 LevelScene 共用已验收的 `startup_slice` 素材根（`MenuAssets`/`ReanimAssetLibrary`）。
公开构建不把该目录打进 PCK；运行时按以下优先级解析：

1. 显式传入的 root（`LevelAssets` / `StartupAssets` 的测试入口）
2. 环境变量 `PVZ_STARTUP_ASSET_ROOT`（`Play-PVZ*.bat`、`SavePresets` 沿用）
3. exe 同目录 `assets/startup_slice`（发布包直接运行；只保留这一份，不要复制到多处）
4. `res://assets_local/generated/startup_slice`（编辑器 / 源码运行）

路径接受 `res://`、`user://`、绝对路径和相对路径（源码运行相对仓库根，发布包相对 exe 目录）。
运行时通过 `Image.LoadFromFile` 直接读磁盘，所以**导出后的游戏可以用绝对路径加载外部素材**，
不要求素材被导入进 PCK。

注意：官方导出的游戏二进制使用 `disable_path_overrides=yes` 编译，直接传场景路径（`game.exe res://...`）
或 `--path` 会报 “compiled without support for path overrides” 并退出。主工程的 `Boot.cs` 提供了
开发/自动化钩子 `--scene=res://...`，在 Boot 启动后切换到指定场景，因此导出后的自测命令写成：

```powershell
$root = "D:\all\项目\PVZGodotZP\assets_local\generated\startup_slice"

# 方式一：命令行参数
.\build\PVZGodotZP.console.exe --headless -- --scene=res://src/Scenes/LevelScene.tscn --selftest

# 方式二：环境变量
$env:PVZ_STARTUP_ASSET_ROOT = $root
.\build\PVZGodotZP.console.exe --headless -- --scene=res://src/Scenes/LevelScene.tscn --selftest
```

`--selftest` 会驱动 LevelScene 相机/街道/铺草/1-1 战斗路径，最后打印
`LEVEL SELFTEST done passes=N failures=0` 并以退出码 0 结束；失败时退出码为 1。
Reanim 调试场景另有 `PVZ_REANIM_ASSET_ROOT`（见 `src/Presentation/Reanim/README.md`）。

## 6. 验证清单

```powershell
# 1) Boot 场景 C# _Ready（默认主场景）
.\build\PVZGodotZP.console.exe --headless --quit-after 40
# 期望退出码 0，日志含 “PVZGodotZP — 工程骨架已启动”
# （无头无参 smoke 保留 Boot 状态页；窗口无参启动才自动进入 TitleScene）

# 2) 1-1 外部素材自测（见上一节）
# 期望退出码 0 且 SELFTEST SUMMARY ... failed=0

# 3) PCK 不含本地素材
pwsh ./scripts/pck-list.ps1 build\PVZGodotZP.pck -Filter "assets_local*"

# 4) Release 产物启动（没有 console wrapper，直接跑主 exe）
.\build\release\PVZGodotZP.exe --headless --quit-after 40
```

## 7. 已知限制与注意事项

- **无头导入崩溃**：Godot 4.8 mono + C# 项目 `--headless --import` 会以 `0xC0000005` 退出；
  导出与导入均使用窗口化命令。CI 若必须无头，需另做临时重命名 csproj 的 workaround。
- **导出二进制不支持路径覆盖**：官方模板以 `disable_path_overrides=yes` 编译，`--path` 和位置参数场景路径会直接中止；
  自动化请用 Boot 的 `--scene=res://...` 钩子（只在该参数存在时生效，正常启动不受影响）。
- **无代码签名**：未启用 `codesign`，Windows SmartScreen 可能提示未知发布者。
- **PCK 独立**：`binary_format/embed_pck=false`，`.pck` 必须与 exe 同目录；改名/移动时要一起移动。
- **C# 源码**：`dotnet/include_scripts_content=false` 不把 `.cs` 源码打进 PCK；但 `data_*\PVZGodotZP.dll`
  是托管程序集，仍可被反编译，不能当作源码保护。
- **公开构建无素材**：窗口无参启动会进入 TitleScene，缺少 startup_slice 时显示 `startup_slice validation failed` 错误屏；无头无参 smoke 仍停在 Boot 状态页。发布包按第 3/5 节在 exe 旁带唯一一份 `assets/startup_slice/`。
- **测试工程不参与导出**：`.sln` 的 `ExportDebug`/`ExportRelease` 只映射主工程与 Core，
  `dotnet build PVZGodotZP.sln -c ExportRelease` 会出现 MSB4121（测试工程未映射）警告，属预期。
- **构建产物不提交**：`build/`、`exports/`、`*.pck`、`*.zip`、`docs/evidence/` 均已在 `.gitignore`。

## 8. 实测记录（2026-12-13，本机）

> 历史记录：下表为旧 `BattleScene --self-test` 时期的导出实测；旧场景已按审计删除。
> 新 LevelScene 的 1-1 自测见 `docs/LEVEL_SCENE.md`（40 PASS/0 FAIL）。

环境：Godot `4.8.stable.mono.official.6b1d9928d`、.NET SDK `10.0.405`、Windows x64；
模板目录 `%APPDATA%\Godot\export_templates\4.8.stable.mono`。

| 项目 | Debug | Release |
| --- | --- | --- |
| 命令 | `scripts/export.ps1 -Configuration Debug -Verify` | `scripts/export.ps1 -Configuration Release -OutputDir build\release -Verify` |
| 输出目录 | `build\` | `build\release\` |
| `PVZGodotZP.exe` | 98,671,616 B | 104,656,896 B |
| `PVZGodotZP.pck` | 43,100 B | 43,100 B |
| console wrapper | `PVZGodotZP.console.exe` 54,473 B | 不生成（debug-only 选项） |
| `data_*` 目录 | 194 files / 83.07 MiB | 194 files / 83.04 MiB |
| PCK 条目 / 数据 | 44 files / 39,175 B | 44 files / 39,175 B |
| Boot `--headless --quit-after` | exit 0，C# `_Ready` 输出正常 | exit 0，C# `_Ready` 输出正常 |
| 1-1 `--self-test` + 外部素材 | passed=11 failed=0，exit 0 | passed=11 failed=0，exit 0 |

排除证据（两种构建相同）：`pck-list.ps1` 的 `-Filter "assets_local*"`、`"*obj*"`、`"*docs*"`、`"*tools*"`
均为 `0 matching entries`；`-Summary` 只列出 `.godot`（5）、`project.binary`（1）、`src`（38）。
对两种 PCK 的原始字节再扫描 `assets_local`、`battle_1_1`、`PeaShooterSingle`、`.reanim`、`docs/evidence`、
`tools/assetforge`，出现次数均为 0（日志 `pck-strings.log`），即路径表和文件内容都不含原版素材痕迹。
1-1 自测日志包含 `REANIM loaded ... from D:\all\项目\PVZGodotZP\assets_local\generated\battle_1_1\...`，
证明导出运行时用绝对路径读取外部素材并完成全部自测。

原始日志保存在 `build\export-evidence\`（`export-debug.log`、`export-release.log`、`boot-run.log`、
`selftest.log`、`selftest-release.log`、`pck-*.log`），该目录被 `.gitignore` 忽略。
