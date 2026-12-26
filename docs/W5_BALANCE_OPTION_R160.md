# W5 · R160 额外平衡性调整（三线射手边路补偿开关）

- 项目：`D:\all\项目\PVZGodotZP`，基线 HEAD `1e70b69`（2026-12-26）。**未 commit**。
- 结论：已实现并在真实窗口（非 headless）验证：菜单行在 16:9 下方的原 HD 行；中英文标签；切换/持久化/重启重载；三线射手边路补偿 ON/OFF 的真实 volley 效果。最终 `dotnet build PVZGodotZP.sln -c Debug` **0 错误**（13 个既有警告）。

## 1. 选项语义与位置

- 菜单：更多设置（More Settings）主页面的设置行，**紧随「16:9 屏幕」之后**，即 r107 HD 模式所在、r144 删除 HD 后空出的那一行。
  - 矩形：`ExtraBalanceCheckboxRect = (471, 212, 46, 45)`（原 `HdTexturesCheckboxRect` 的同一位置；行距 50px，与上一行 `16:9` 的底边 207 间隔 5px、下一行大阳光顶 262）。
  - 页面行顺序：`widescreen16x9 → extraBalance → bigSun → autoCollect`（共 4 行）。
- 标签：中文 **额外平衡性调整**；英文 **Extra Balance Adjustments**（`LabelKey = OPTIONS_EXTRA_BALANCE_ADJUSTMENTS`，英文回退即英文标题）。
- 意义：本版本加入的非原版**平衡性**特性总开关；目前仅包含「三线射手边路补偿」。
  - **开（默认）** = 有边路补偿：顶/底行三线射手的最外偏头仍开火，额外一颗直射豌豆落在射手本行，因此边行一轮 3 颗独立豌豆（本行 2 直射 + 相邻有效行 1 颗弧线），且 3 个头都播放射击动画。
  - **关** = 原版：越界行的头被跳过（不开火、无弹、无 Shot 事件/音效、不播 shooting 片段），边行一轮只有 2 颗（本行 1 颗直射 + 相邻有效行 1 颗弧线）；内部行仍为 3 颗。
- **默认开**：开关加入前 r127 边路补偿一直生效（无任何设置），所以默认 ON 保持此前实际行为；旧 `menu_settings.cfg` 无该键 → ON。
- 说明文本（可选）未新增到画面上，以保持原版页面布局不被挤压；语义写在本文件与代码注释里。

## 2. 现有边路补偿代码调查（接入前）

- 来源：r127 commit `7bd47ae` 「edge-lane compensation: out-of-bound head now fires second straight pea on own row…」；r135/r136 又加了补偿直射豆的嘴部原点与贴图中心修正。
- 纯规则：`src/Actors/MultiRowFireRules.cs`：`ProjectileRow` / `HeadFires` / `IsCompensatedLane` / `PlanVolley` / `ProjectileRows`。改动前：越界 head 的 row 直接 `return actorRow`（始终补偿），`HeadFires` 永远 true（只要射手行有效）。
- 全部消费点（改动前，全仓 grep 确认）：
  1. `src/Actors/ShooterComponent.cs` `FireMultiRow`：`PlanVolley(...)` 决定每轮发射的弹道；`shot.Compensated` 为真时向 host 取 `TryGetHeadMouthPoint`（head 嘴部）与 `TryGetProjectileDrawCenterOffset`（r135/r136 原点修正），再 `FireMultiRowShot` → 本行 `SpawnProjectileRequest`（直射）或邻行 `SpawnThreepeaterProjectileRequest`（MOTION_THREEPEATER）。
  2. `src/Presentation/Actors/Actor.cs` `MultiHeadRowAllowed`：逐个 attached head 调 `MultiRowFireRules.HeadFires`，交给 `ActorSprite.SeekShootFrame` / `SeekMultiHeadShootFrame` 决定哪个头播 `anim_shootingN`。
- 默认行为（改动前）：`ExtraBalanceOptions` 不存在；以上两处无条件走补偿，无法关闭。目标选择 `HasMultiRowTarget` 原本就只看在界内的行，两种模式都不变。

## 3. 实现（4 个文件）

### 3.1 新增 `src/Actors/ExtraBalanceOptions.cs`（Core，无 Godot 依赖）

- `ExtraBalanceOptions.Enabled { get; set; } = true`：实时主开关，纯模拟规则唯一读取点。
- `ThreepeaterEdgeLaneCompensation => Enabled`：当前唯一语义命名。
- 为什么要这层：`ShooterComponent`/`MultiRowFireRules` 在 `PVZGodotZP.Core` 编译（该项目不引用 Godot），不能直接调 `MenuSettings`；所以设置层持有/持久化，Core 规则读同一个实时布尔，无第二份判断逻辑。

### 3.2 `src/Actors/MultiRowFireRules.cs`（所有补偿分支统一门控）

- `ProjectileRow`：越界 head 在 ON 时 `actorRow`（原补偿），OFF 时返回 `NoRow`（原版跳过）。`HeadFires`（派生）、`IsCompensatedLane`（加 `ExtraBalanceOptions.ThreepeaterEdgeLaneCompensation &&`）随之变化。
- `PlanVolley`：ON 时保持每头一 shot（含 Compensated 标记）；OFF 时 `row == NoRow` 的越界 head **不加入**计划，因此 `ShooterComponent.FireMultiRow` 不会为它请求嘴部/发弹/报 Shot/播音效，`Actor.MultiHeadRowAllowed` 也为 false → 那个头保持待机动画。未改动 `ShooterComponent.cs`/`Actor.cs`：它们已完全走这两个出口，无补偿的第二套实现。
- 内部行（如 row4，offsets [1,0,-1]）两种模式都返回 `[5,4,3]` 且 Compensated 全 false；无效射手行两种模式都空。

### 3.3 `src/UI/Menus/MenuSettings.cs`

- 新属性 `ExtraBalanceAdjustments`（get/set 直接代理 `ExtraBalanceOptions.Enabled`，实时同源）。
- `EnsureLoaded()`：读 `gameplay/extra_balance_adjustments`，缺省用当前默认（true）。旧 cfg 没有此键 → ON。
- `Save()`：写 `gameplay/extra_balance_adjustments`。
- 「Reset」：现存代码只有 `ResetHotkeysToDefaults()`（只重置热键，不涉及本选项）；没有通用设置 Reset。未新增无关 Reset。

### 3.4 `src/UI/Menus/MoreSettingsPage.cs`

- `HdTexturesCheckboxRect` → `ExtraBalanceCheckboxRect = (471,212,46,45)`（同一行）。
- `_rows` 中在 `widescreen16x9` 之后、`bigSun` 之前插入 `Id="extraBalance"` 行；`Read = () => MenuSettings.ExtraBalanceAdjustments`，`Toggle = ToggleExtraBalanceAdjustments`。
- `ToggleExtraBalanceAdjustments()`：翻转 `MenuSettings.ExtraBalanceAdjustments` → `SaveSettingsQuiet("extraBalance")` → `MenuAudio.PlayClick()` → 打印日志 → `QueueRedraw()`（与原页面其它布尔行同一模式；下次 volley 立即生效，无需重载/重进关卡）。
- 新增只读 `ExtraBalanceAdjustmentsSetting`；打开页面日志带 `extraBalance=...`；通用 `_rows` 命中测试自动覆盖新行。

## 4. 验证（真实窗口、非 headless）

环境：Godot `D:\all\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe`（4.8 mono），`PVZ_STARTUP_ASSET_ROOT=assets_local/generated/startup_slice`，窗口 800×600，zh-Hans / en。临时探针 `src/Dev/R160BalanceOptionProbe.cs/.tscn` 仅在验证期间存在，验证后已删除（源码副本在 `docs/evidence/W5_BALANCE_OPTION_R160/probe_sources/`，该目录被 .gitignore 忽略）。

探针方式：加载真实 `res://src/Scenes/MainMenu.tscn`（SelectorMenuScreen）→ 等 Sign/Idle → 调用与 OptionsOverlay 回调相同的 `OpenMoreSettingsPage(false)` → 读取真实 `MoreSettingsPage._rows` → `GetViewport().PushInput(InputEventMouseButton 左键 press+release，坐标=行中心 (494,234.5))` 走真实 GUI 输入路由 → 从 viewport texture 取 PNG 截图 → 用 ConfigFile 重读 `user://menu_settings.cfg`。

| 运行 | 内容 | 结果 | 证据 |
|---|---|---|---|
| UI run2（zh-Hans，基线旧 cfg 无键） | 默认 ON；真实页面 4 行；行序/矩形/中文标签；ON→点击→OFF；点击后 cfg=`false`；复选框区域像素差 273 | **15 PASS / 0 FAIL** | `probe_ui_run2.log`; `run2_ui_zh-Hans_on.png`; `run2_ui_zh-Hans_off_after_click.png` |
| reload run3（新进程，cfg 为 false） | 新进程重载后 MenuSettings=False、core=False；页面复选框 OFF 截图；点击→ON，cfg=`true` | **15 PASS / 0 FAIL** | `probe_reload_run3.log`; `run3_ui_zh-Hans_off.png`; `run3_ui_zh-Hans_on_after_click.png` |
| UI run4（en） | 英文标签 **Extra Balance Adjustments** 截图；点击 ON→OFF | 14 PASS / 1 FAIL（唯一 FAIL 是 run4 自身「旧 cfg 无键」前置断言不适用于已含键的 cfg；该断言 run2 已 PASS） | `probe_ui_en_run4.log`; `run4_ui_en_on.png`; `run4_ui_en_off_after_click.png` |
| effect fx1（真实 3-3 关卡、真实 LevelScene/LevelRuntime） | 规则表 + 真实三线射手 3 连 volley（ON→OFF→ON 同一局内直接切 MenuSettings） | **35 PASS / 0 FAIL** | `probe_effect_fx1.log` |

### 4.1 效果证据（`probe_effect_fx1.log`）

- 规则表：
  - 顶行 row0：ON `PlanVolley` rows `[1,0,0]` comp `[0,0,1]` heads `[0,1,2]`；OFF rows `[1,0]` comp `[0,0]` heads `[0,1]`（head3 不 fire）。
  - 底行 row5：ON rows `[5,5,4]` comp `[1,0,0]`；OFF rows `[5,4]` heads `[1,2]`（head1 跳过）。
  - 内部 row4：ON/OFF 都是 `[5,4,3]` comp 全 0；无效行两种模式都空。
- 真实 3-3 战斗（THREEPEATER 种在 col1 row0；行0/行1 各放冻结 Z_01，Health 1000）：
  - **ON_1**：3 个 `ProjectileRequests`：`r1:TP; r0:STRAIGHT; r0:STRAIGHT`；3 个 Shot 事件同在 tick 34；3 次 `shoot` cue；三个头分别 `anim_shooting1, anim_shooting2, anim_shooting3`；两个本行直射请求同字段（两颗独立豆，不是一颗双倍伤害）。
  - **OFF（同局原位实时切换，无重载）**：2 个请求 `r1:TP; r0:STRAIGHT`；2 个 Shot 事件；2 次 cue；头动画 `anim_shooting1, anim_shooting2, anim_head_idle3`（越界头3保持待机，无射击）。
  - **ON_2（再次实时切回）**：又恢复 3 个请求/3 事件/3 cue/3 个 shooting 动画。
  - 真实弹道命中：行0 目标 HP 1000→960，行1 目标 1000→980（截至断言时首轮弹已命中）。
- 注：补偿关闭时顶行 2 颗弹的**行**与 `ThreepeaterMotion` 标记完全回到 r127 前的原版语义；内部行与瞄准起射判定（`HasMultiRowTarget`）未改。

### 4.2 构建与清理

- 最终构建：`dotnet build PVZGodotZP.sln -c Debug` → exit 0，0 错误，13 个既有警告（`docs/evidence/W5_BALANCE_OPTION_R160/final_build.log`）。
- 曾出现的 2 个临时错误（把历史探针 `.cs` 解到 `work/` 被 SDK 通配编译）已把文件移出项目目录；与本功能源码无关。
- 验证后恢复 `%APPDATA%\Godot\app_userdata\PVZGodotZP\menu_settings.cfg` 到测试前基线（无 `extra_balance_adjustments` 键 → 默认 ON）；测试中产生的 cfg 快照：`menu_settings.after_ui_off.cfg`（false）、`menu_settings.after_effect_on.cfg`（true）、`menu_settings.before.cfg`。
- 本次启动的 Godot 探针/菜单进程（29964、14988、29960、41192、424、31848）均已退出；未动其它进程。
- 临时探针 `src/Dev/` 已删除；未 commit、未改 tests（仓库已无 tests 目录）。
- 早期失败的窗口尝试（run1：未加 MenuCapture windowed guard 导致 1066×600/全屏、PushInput 坐标不匹配）已移入 `docs/evidence/W5_BALANCE_OPTION_R160/superseded/`，不属最终证据。

## 5. 变更列表（工作区未提交）

- `M src/Actors/MultiRowFireRules.cs`
- `M src/UI/Menus/MenuSettings.cs`
- `M src/UI/Menus/MoreSettingsPage.cs`
- `A src/Actors/ExtraBalanceOptions.cs`

## 6. 证据索引（`docs/evidence/W5_BALANCE_OPTION_R160/`，被 .gitignore 忽略）

- 截图：`run2_ui_zh-Hans_on.png` / `run2_ui_zh-Hans_off_after_click.png`（中文 ON/OFF）、`run3_ui_zh-Hans_off.png` / `run3_ui_zh-Hans_on_after_click.png`（重启后 OFF→ON）、`run4_ui_en_on.png` / `run4_ui_en_off_after_click.png`（英文 ON/OFF）。
- 日志：`probe_ui_run2.log`、`probe_reload_run3.log`、`probe_ui_en_run4.log`、`probe_effect_fx1.log`（含全部 R160 PASS 行与 SUMMARY）、`final_build.log`。
- cfg 快照：`menu_settings.before.cfg`、`menu_settings.after_ui_off.cfg`、`menu_settings.after_effect_on.cfg`。
- 探针源码副本：`probe_sources/R160BalanceOptionProbe.cs.txt`、`probe_sources/R160BalanceOptionProbe.tscn.txt`。
