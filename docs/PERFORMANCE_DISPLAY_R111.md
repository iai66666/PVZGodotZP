# r111 — FPS 上限与实时 FPS/TPS 显示

本文件记录 r111 的玩家可见行为、持久化契约、计量口径和字库调查结论。实现不引入任何外部字体或图片资源。

> r113 更新：Tab 时缓的 `Engine.TimeScale` 从 0.1 改为 **0.3**（约 **30 TPS**）；正常仍为 1.0 / 约 100 TPS，暂停仍挂起为 0 / 恢复回 0.3。本文中旧的“≈10 TPS / 0.1”口径已同步替换。
>
> r138 更新：Tab 为三态速度循环——100 → **30**（`TimeScale 0.3`）→ **200**（`TimeScale 2.0`）→ 100 TPS；暂停真实为 0 并保留所选档，恢复回该档（0.3 或 2.0）。`TPS:` 仍只计真实 `LevelRuntime.Advance` ticks，见 `docs/SPEED_CYCLE_R138.md`。

## 1. 更多设置 → FPS 与显示

- 入口：更多设置主页新增原版 3-slice 石按钮 **帧率与显示 / FPS & Display**，位于 r109 快捷键按钮左侧。
  - `FpsDisplayButtonRect = (70,372,209,46)`（内容局部坐标）
  - **未改动** r109 `HotkeysButtonRect = (295,372,209,46)`、`BackButtonRect = (218,432,360,100)` 及四个既有 checkbox 几何。
  - 仍是同一个普通、不可拖页面 `MoreSettingsPage`；4:3 原图 800×600，16:9 用原始 Challenge 图的横向 9-slice。
- 子页 **帧率与显示 / FPS & Display** 只有一个原石循环按钮：
  - `FpsLimitCycleButtonRect = (295,130,209,46)`；没有四按钮布局。
  - 每次真实点击按 **30 → 60 → 120 → 240 → 30** 循环；按钮文字为 `帧率上限: N` / `FPS Limit: N`，始终显示当前档。
  - 持久化键：`[video] max_fps`，合法值仅 30/60/120/240，默认 60。损坏/未知值在加载时归一为 60，不会变成无上限。
- 同一子页的原版 checkbox **显示 FPS/TPS / Show FPS/TPS**：
  - 持久化键：`[video] show_perf_stats`，默认 `false`。
  - 原版 checkbox 素材、原版标题/按钮字体与配色；点击立即显示/隐藏，无需重开页面。

## 2. Engine.MaxFps 的启动/切换契约

- 新 autoload：`PerformanceDisplay`（`src/UI/PerformanceDisplay.tscn`，CanvasLayer 120）。
- 正常窗口启动：读取 `user://menu_settings.cfg` 的 `menu_settings` 值后，`Engine.MaxFps = 当前档`；点击循环按钮立即应用并写 cfg。
- 以下运行**不代管** `Engine.MaxFps`（`PerformancePreferences.ShouldApplyFpsLimit` 唯一闸门）：
  - `--headless` / DisplayServer=headless；
  - `--fixed-fps`（Windows 上 Godot 4.8 的 `OS.GetCmdlineArgs()` 会剔除已识别的引擎参数，所以守卫同时扫描 .NET `Environment.GetCommandLineArgs()`）；
  - 显式 `--max-fps`（Boot 的自动化帧率覆盖）。
- `LevelScene` 与 `Intro10Scene` 不再把 `_maxFps=60` 无条件写入 Engine；只有显式 `-- --max-fps=N` 才写。这样所选 30/120/240 不会在进入关卡/过场时被重置成 60，同时既有 fixed-fps 探针和 `--max-fps` 验收保持原节奏。
- 规则与循环顺序集中在纯 Core 类 `PerformancePreferences`，可脱离 Godot 单元测试。

## 3. 全局 FPS/TPS 读数

- 可见性：顶层 CanvasLayer(120) 高于 StartupTransition 的 fade(100)，自动加载、跨场景常驻；页面/弹层/全屏 fade 之上都绘制同一实例。Control.MouseFilter=Ignore，不阻挡任何输入。
- 文字：两行 `FPS:{n}`、`TPS:{n}`，约每 250ms 重新采样；1 秒滑动窗口，计的是窗口内真实事件。
  - FPS：统计 `_Process` 真正绘制的帧时间戳；用窗口内 `(帧数-1)/(最新-最早)` 的间隔速率，避免两端闭区间造成 30→31 / 60→61 的 +1 偏差。
  - TPS：当存在 `LevelScene`（组 `level_simulation_runtime`）时，`LevelRuntime.Advance` 把 `SimClock.Advance` 真正执行的固定 100Hz tick 数通过 `SimulationTicksAdvanced` 报给 autoload，按同一窗口计算。正常约 100；r138 三态速度循环第 1 档（`Engine.TimeScale=0.3`）约 30、第 2 档（`TimeScale=2.0`）约 200、第 3 档回约 100；暂停/冻结时真实为 0。没有用时间倍率或配置上限去乘/猜结果。
  - 标题、主菜单、图鉴、商店、选项等没有关卡模拟的页面，采样引擎全局物理帧计数（正常约 100）；离开关卡后回到该回退。
- 字体：与 Options/更多设置石按钮一致（见 `StoneButtonArt` / OptionsOverlay）：
  - 中文：原始 `cn19`（font6），19px，正常绿 `RGB(0,214,0)`；
  - 英文：原始 `DwarvenTodcraft18GreenInset`，18px，主绿 `RGB(0,196,0)`；在内存中过滤原图页，仅保留绿色字形/抗锯齿像素，剔除烘焙的黑色 Inset 阴影；随后统一由 `MenuFont.DrawWithOutline` 先画 1 逻辑像素全向黑描边再画原色字形。没有落盘/新增字体文件。
  - 字体随 UI 当前有效语言（命令行 `--locale`，否则当前 profile.Language，否则系统语言）约每 250ms 同步（语言切换就在下一采样生效）；不硬编码某一进程的语言。
- 屏幕锚定：CanvasLayer 的自身坐标/布局不受 canvas_items 自动排版；根 Window 仍会用 `GetFinalTransform()`（canvas_items 缩放，可能含 Keep 居中偏移）绘制它。因此 autoload 每帧读取真实窗口像素大小与逻辑 visible 大小，并在自己的 CanvasLayer 上施加**仅缩放部分**的逆变换，用物理像素直接画在真实窗口左下角（逻辑边距 8px，随 UI 比例缩放；不加上 800×600 内容根的 offset）。
  - 16:9 Expand：真实物理窗口 1280×720 / 1920×1080，直接贴物理左下；
  - 4:3：800×600 原尺寸 / 1024×768 等比放大，均贴可见画布左下；
  - 旧式 4:3 内容放进 16:9 窗口（wide=OFF）：抵消缩放但保留 Keep 居中，读数在可见 4:3 画布左下，不会跑进 letterbox 外或因 offset 右移。

## 4. 原版中文字库缺字调查（时间盒结论，不强行改字）

- 用户截图中的“快捷键”由 r109 的 `MixedCnWidth/MixedCnPass` 渲染：有原字形的字用 `cn19`，缺的字退到本机系统 CJK 字体（Microsoft YaHei 等）。
- 检查本机 CN V2 安装的 `font/font1..6.bin` + 对应 `.dds`（原始六套位图字库）：全部恰好 1543 个 Unicode 码位，且字符集相同。
  - 有 `快` U+5FEB；
  - **六套均无** `捷` U+6377、`键` U+952E，也无 `帧` U+5E27。
  - 库存生成的 `cn12/cn12b/cn13/cn15/cn19/cn24b/cn36` 只是上述六套的导出，码位集合相同；CN 安装中没有 TTF/OTF/TTC/FNT 等可替代的同风格完整字库。
- `.bin/.dds` 字形是 12–36px 像素图，不能从系统字体“补回”而不改变风格；用其他汉字偏旁拼字会有不可控的笔画/字宽/风格差，不是低成本完美修复，因此 r111 不改现有缺字降级，也不引入外部字体。`帧率与显示` 的 `帧` 同样走既有 fallback。

## 5. 自动验证入口（隔离副本内）

```powershell
dotnet test tests/PVZGodotZP.Core.Tests/PVZGodotZP.Core.Tests.csproj --filter FullyQualifiedName~PerformancePreferencesR111Tests
dotnet test tests/PVZGodotZP.Core.Tests/PVZGodotZP.Core.Tests.csproj
```

真窗探针：`src/Dev/R111PerformanceDisplayProbe.tscn`（`--case=ui|battle|pages|persist|guard|smoke`；需要真实窗口）。

- `ui`：新装默认；真实点击 Options → 更多设置 → FPS 子页；单按钮真实循环 60→120→240→30→60→120；逐档检查 cfg/max_fps、Engine.MaxFps、实时显示 FPS、按钮当前值和屏幕锚点；stats 开关两次；返回后 r109 快捷键入口仍可用。
- `battle`：真实 LevelScene 1-1，cfg=120；正常真实 sim TPS~100，第 1 次 Tab 后~30、第 2 次~200、第 3 次回~100（r138），暂停1.25s后0，奖励页~100，离开关卡回退物理~100；全程 stats 可见。
- `pages`：Title / MainMenu / 图鉴弹层 / 商店弹层均 stats 可见且锚点正确。
- `persist`：新进程仅靠 cfg 启动恢复 max_fps=120、show_perf_stats=true、对应 locale 字体，无 More Settings 页面存在。
- `guard`：`--fixed-fps 60` 与 `--max-fps=45` 两种受保护运行中，选择四档均不改写 Engine.MaxFps。

完整实测日志/截图/报告位于交付工作目录 `work/r111-perf-display/REPORT.md`、`shots/`、`runs/`、`reg/`。
