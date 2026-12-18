# 菜单 UI（标题 / 主菜单 / 设置）

800×600 逻辑画布下的标题画面、主菜单与 Options 页。本文件对应的启动/菜单保持验收版本；
战斗入口已切到新 `src/Level/LevelScene.cs`（旧 BattleScene 已删除），Reanim 运行时保留。

> **当前状态校正（r99 核对）**：`src/Scenes/MainMenu.tscn` 当前挂载的脚本是 `src/UI/Menus/SelectorMenuScreen.cs`（另有 `SelectorMenuScreen.Almanac.cs` / `SelectorMenuScreen.Store.cs`、`ProfileDialogOverlay`、`AlmanacOverlay`、`StoreScreenOverlay` 等配套文件），不是 `MainMenuScreen.cs`（后者仍留在源码里，但不承载当前主菜单）。当前主菜单有档案/存档、图鉴与商店浮层（按解锁条件显示）并有菜单音乐 `menu_bgm.ogg`；可路由关卡与功能边界统一见 [docs/CURRENT_CAPABILITIES.md](CURRENT_CAPABILITIES.md)。
>
> **下文是早期菜单切片的历史记录**（原文保留）：其中“MainMenuScreen.cs 新档主菜单”“未实现 Almanac/商店”“其他关卡显示重建中”“没有菜单 BGM”等均已过时，不能作为当前状态引用。

## 新增文件

```
src/UI/Menus/MenuAssets.cs      本地素材定位/加载与缺资源告警
src/UI/Menus/MenuFont.cs        BMFont 渲染（无 Godot 导入步骤）
src/UI/Menus/MenuText.cs        单行文字控件
src/UI/Menus/MenuButton.cs      贴图按钮/石牌热区，支持悬停与 locked 着色
src/UI/Menus/MenuSlider.cs      Music / Sound FX 滑条
src/UI/Menus/MenuCheckbox.cs    3D Acceleration / Full Screen 复选框
src/UI/Menus/MenuLevelLabel.cs  关卡数字条（备用实现）
src/UI/Menus/MenuToast.cs       锁定/占位提示条
src/UI/Menus/OptionsOverlay.cs  en_04 的 MENU 石牌选项页（可复用）
src/UI/Menus/TitleScreen.cs     标题画面
src/UI/Menus/MainMenuScreen.cs  早期新档主菜单实现（当前 MainMenu.tscn 挂 SelectorMenuScreen.cs）
src/UI/Menus/OptionsMenuScreen.cs 独立 Options 场景（截图/后续暂停集成）
src/UI/Menus/MenuCapture.cs     --screenshot / --options 命令行自动化
src/UI/Menus/MenuSettings.cs    user:// 设置 + Music/Sfx 总线
src/Scenes/TitleScene.tscn
src/Scenes/MainMenu.tscn
src/Scenes/OptionsMenu.tscn
tools/prepare_menu_assets.py    从本机原版素材生成 assets_local/generated/menu
scripts/run_menu.ps1            菜单启动/截图脚本
```

> r99 当前入口核对：`MainMenu.tscn` 挂 `SelectorMenuScreen.cs`；`MainMenuScreen.cs` 是早期新档主菜单实现，不在当前主菜单场景上。

`project.godot` 主场景未改，仍为 `res://src/Boot/Boot.tscn`；菜单通过 Boot 的
`-- --scene=...` 覆盖参数进入。

## 生成本地素材

```powershell
python tools/prepare_menu_assets.py `
  --source 'D:/work/pvz_research/asset-pipeline/en' `
  --title-reference 'D:/work/pvz_research/reference-capture/final/en_01_title.png'
```

`--source` 必须包含原版的 `images/` 与 `reanim/` 目录（其来源由你合法拥有的原版
安装决定，代码中不写死安装路径）。输出到 `assets_local/generated/menu`，该目录被
.gitignore 忽略。缺失文件会打印 `[menu] missing ...` 告警，界面降级为程序绘制，
不会阻止启动。

- `title_logo.png` = `PvZ_Logo.jpg` + `PvZ_Logo_.png` 遮罩的 alpha 合成。
- `title_sign.png` = 从本地 `en_01_title.png` 参考图中按 titlescreen 背景差分出
  `CLICK TO START!` 木牌的 alpha；原版 1.0.0.1051 图片集中没有单独的木牌贴图，
  缺失时标题页会画一个程序化木牌。
- `menu_background.png` = `SelectorScreen_BG`（天空）+ `BG_Center` + `BG_Left` +
  `BG_Right` + 固定小木牌（`WoodSign3`）的静态合成，位置按像素测量。
- `options_panel.png` = `options_menuback.jpg` + `options_menuback_.png`。

## 运行

```powershell
$env:GODOT_BIN = 'D:\all\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64.exe'

# 标题
.\scripts\run_menu.ps1 -Scene title
# 主菜单
.\scripts\run_menu.ps1 -Scene menu
# 独立 Options 页
.\scripts\run_menu.ps1 -Scene options

# 不带脚本时：
& $env:GODOT_BIN --path . --resolution 800x600 -- --scene=res://src/Scenes/TitleScene.tscn
& $env:GODOT_BIN --path . --resolution 800x600 -- --scene=res://src/Scenes/MainMenu.tscn

# 800×600 截图（窗口会先被设为 800×600，保存后自动退出）
.\scripts\run_menu.ps1 -Scene title  -Screenshot work\title.png
.\scripts\run_menu.ps1 -Scene menu   -Screenshot work\main_menu.png
.\scripts\run_menu.ps1 -Scene menu   -OpenOptions -Screenshot work\options.png

# 进入 Adventure（由新 LevelScene 处理 1-1；其他关卡显示“重建中”）
.\scripts\run_menu.ps1 -Scene menu -Level 3
```

## 交互（早期菜单切片历史；当前以 SelectorMenuScreen 为准）

- 标题页：鼠标左键 / Enter / Space → MainMenu；Esc 退出。
- 主菜单：
  - Adventure → `res://src/Scenes/LevelScene.tscn`，默认 1-1；未迁移关卡显示“关卡重建中”。
  - Mini-Games / Puzzle / Survival：保留原版锁定灰度，可点击，弹出
    `... locked — progress further in Adventure.` 提示，不切换场景。
  - Options：打开 en_04 的 MENU 石牌选项页；Esc 也可打开。
  - Help：占位提示；Quit：退出进程。
  - 新档只在 welcome 木牌上显示 `!!!`，没有 Almanac/Shop/Zen Garden。
    `--profile=unlocked` 目前只在日志中说明未实现。
- Options：
  - Music/Sound FX：0..1，实时写入 `Music`/`Sfx` 音频总线（`AudioServer`）。
  - 按钮点击音走 `Sfx` 总线（`buttonclick.ogg`）。
  - 3D Acceleration：仅保存占位值；项目固定使用 gl_compatibility 渲染器，
    不做实际 3D 切换。
  - Full Screen：`DisplayServer.WindowSetMode()` 切换全屏/窗口化并持久化；
    截图模式下不实际切换以免破坏 800×600 截图。
  - OK：保存 `user://menu_settings.cfg` 并关闭（独立场景里返回 MainMenu）。
  - 没有菜单 BGM：原版菜单音乐是 MO3（Godot 不支持），提取出的 OGG 只有
    音效；Music 总线已建好，后续给 BGM 播放器指定该总线即可被滑条控制。

## 布局（与参考截图一致的屏幕坐标）

| 元素 | 位置/尺寸 |
| --- | --- |
| 标题 logo | (50, 10) 700×116 |
| 标题木牌 | (245, 455) 320×145 |
| 主菜单背景 | (0, 0) 800×600 |
| Adventure | (405, 79)，热区 330×120 |
| Mini-Games / Puzzle / Survival | (406,173)/(410,257)/(413,328) |
| Options / Help / Quit 热区 | (548,440)/(636,460)/(714,440) |
| LEVEL 数字 | (559,168)，DwarvenTodcraft12 |
| Options 石牌 | (188, 51) 423×498 |
| Music/SFX 滑条 | (387,177)/(386,209)，槽 135×10 |
| 3D / Full Screen 复选框 | (471,241)/(472,277)，42×39 |
| OK | (218,432) 360×100 |

## 验证（早期菜单切片历史记录）

- `dotnet build`：0 warnings / 0 errors。
- 截图（均为 800×600，保存在 `work/pvz_research/menu-ui/`）：
  `01_title.png`、`02_main_menu.png`、`03_options.png`、`04_options_standalone.png`、
  `05_battle_from_menu.png`；对照图 `compare_title.png`、`compare_main_menu.png`、
  `compare_options.png`。
- 与最终参考图（800×600）的平均绝对误差 / 16 级内像素占比：
  标题 0.20 / 99.1%；主菜单 8.59 / 86.2%；Options 10.36 / 82.2%。
  主菜单与 Options 的误差主要来自未实现的云/草/叶动画、新档 1-1 对 1-2、
  参考 Options 背景是解锁档（START ADVENTURE）以及滑条初值不同。
- Adventure 自动化：`--auto-adventure` / `--startup-auto-adventure` 运行日志显示 `STARTUP RequestBattle(1-1)`，
  随后 1-0 overlay → LevelScene 启动 `level=1-1` 并输出 800×600 截图。
- 音频：`MENU audio buses music=1 sfx=2 click=True`。
- 截图日志：`MENU SCREENSHOT raw=800x600 window=(800, 600) viewport=(800, 600)`，
  没有经过缩放。
- 缺资源降级：把 `PVZ_MENU_ASSET_ROOT` 指向不存在的目录后启动主菜单，进程 exit=0，
  记录 21 条 `MENU asset warning`，界面降级为程序绘制的色块/热区；
  证据 `work/pvz_research/menu-ui/06_fallback_main_menu.png`。

## 与参考的差异 / 占位（早期菜单切片历史）

- 标题：静态背景 + logo + 木牌，未做原版标题动画（僵尸手、云等）。
- 主菜单：静态合成背景；未做云、草、花、僵尸手的逐帧动画；
  新档 level 显示 1-1（参考 en_03 是 1-2）；未实现解锁档的 Almanac/商店/禅境花园。
- Options：滑条初值 0.55/0.70（参考截图因采集静音接近 0）；标签使用
  DwarvenTodcraft24 按 0.7/0.72 缩小（转换后的 18px/HouseofTerror16 页面
  在本机不可用），颜色按像素取样近似；3D Acceleration 是占位；截图模式下
  全屏切换被抑制。全屏设置会被持久化并在下次非截图启动时恢复。
  Music 总线已建好，但原版菜单音乐是 MO3，没有可播放的 OGG，因此当前没有 BGM；
  点击音走 Sfx 总线。
- 暂停菜单集成：`OptionsMenu.tscn`/`OptionsOverlay` 可在新 LevelScene 里实例化作为后续 Esc 暂停页；当前只作为独立场景验证。
- 原版素材不进入 Git；仓库仅包含生成脚本与 UI 代码。