# r138 — 三态速度循环 + 植物/僵尸血量热键槽位/设置 UI

用户要求：默认 Tab 第一次切到约 30 TPS，第二次约 200 TPS，第三次回 100 TPS；同时把新增的“植物血量”(默认 A) 与“僵尸血量”(默认 S) 两项加入快捷键设置界面。r140 已完成 A/S 到 r139 血量显示开关的接线。

## 1. 三态速度循环（Core 纯状态机 + LevelScene 接线）

- 纯状态机：`src/Core/SpeedCycle.cs` (`SpeedStage`: Normal / Slow / Fast)。
- `LevelScene.SettingsR109.cs` 用 `SpeedCycle` 作为唯一状态源（保留 `HotkeySlowIndex=11` / config key `slow`，默认 Tab）。

| 按下 | 选中档位 | Engine.TimeScale | 期望模拟 TPS（固定 100 Hz） | 属性 |
|---|---|---:|---:|---|
| 初始 | Normal | 1.0 | 100 | `BattleSpeedStage=Normal`, `SpeedTimeScaleApplied=false` |
| 第 1 次 Tab | Slow | 0.3 | 30 | `SlowModeActive=true`, `SlowTimeScaleApplied=true` |
| 第 2 次 Tab | Fast | 2.0 | 200 | `FastModeActive=true`, `FastTimeScaleApplied=true` |
| 第 3 次 Tab | Normal | 1.0 | 100 | 全部档位标志复位/无残留 |

- 实际 TPS 来自 `LevelRuntime.Advance` 把受 `Engine.TimeScale` 缩放的 `_Process(delta)` 交给固定 100 Hz `SimClock` 后真实执行的 tick 数；`PerformanceDisplay` 的 `TPS:` 读它（不乘倍率、不伪造）。
- 暂停菜单 / GAME PAUSED 对话框：`SetPaused(true)` 把当前选中档挂起为 1.0（`SpeedCycleSuspended=true`、对应 `*TimeScaleApplied=false`），暂停期间 Tab 被忽略且档位保留；`SetPaused(false)` 恢复原档（0.3 或 2.0）。
- 离开 Battle 阶段（含 Won/Lost）、`RestartLevel`、`QueueFree`/`_ExitTree` 都把档位清回 Normal 1.0。模态（关内图鉴 / resume prompt）打开时只把时标降回 1.0 并保留档位，关闭后 `TickSlowModePhaseGuard` 自动重施；该逻辑只在本场景拥有非 1.0 时标时写回 1.0，不影响手动 `Engine.TimeScale=0` 的旧探针。
- 兼容属性：`SlowModeActive` 仅表示 30 TPS 档（暂停时仍为 true）；新增 `BattleSpeedStage`、`SpeedCycleTargetTimeScale`、`SpeedCycleAppliedTimeScale`、`SpeedCycleSuspended`、`SpeedCycleTargetTps`、`FastModeActive`、`FastTimeScaleApplied`、`SpeedTimeScaleApplied`。

## 2. 热键表（`MenuSettings`，15 项）

| index | 名称 | config key | 默认 | 中文显示 | English |
|---:|---|---|---|---|---|
| 0..9 | 植物槽 1..10 | slot1..slot10 | Key1..Key9, Key0 | 植物槽 n | Seed Slot n |
| 10 | 铲子 | shovel | Q | 铲子 | Shovel |
| 11 | 速度循环 | slow（沿用旧 key） | Tab | 速度循环 | Speed Cycle |
| 12 | 全屏（r113） | fullscreen | F11 | 全屏 | Fullscreen |
| 13 | 植物血量（r138 槽位） | planthealth | A | 植物血量 | Plant HP |
| 14 | 僵尸血量（r138 槽位） | zombiehealth | S | 僵尸血量 | Zombie HP |

- `HotkeyPlantHealthIndex=13`、`HotkeyZombieHealthIndex=14`、`HotkeyActionCount=15`。
- 所有重绑/冲突交换/清空/Reset/保存/加载都按 `HotkeyActionCount` 工作。BindHotkey 冲突仍然交换旧键；`ResetHotkeysToDefaults` 恢复 15 个默认（含 A/S）。
- 旧 `menu_settings.cfg`（没有 `planthealth`/`zombiehealth` 字段）：旧 `slow` 等字段照旧加载；新字段默认只在键位空闲时采用 A/S，若旧配置已经占用（例如旧 `slot1=A`, `slow=S`）则新动作加载为 `Key.None`，不会静默生成重复绑定；Reset 显式恢复 A/S。显式 `0` 永远按 `Key.None` 加载。
- 速率热键行为由 `LevelScene.HandleBattleHotkey` 中 `HotkeySlowIndex` 分支负责（调 `PressSpeedCycleHotkey`）。r140 已接 13/14：`HotkeyPlantHealthIndex` → `TogglePlantHealthDisplay()`，`HotkeyZombieHealthIndex` → `ToggleZombieHealthDisplay()`（r139；Battle-only、默认 OFF、相互独立）；真实 PushInput 的 A 开/关、S 开/关、改绑 P 后旧 A 失效/新 P 生效由 `R139HealthOverlayProbe.HealthHotkeyAsync` 验证。

## 3. 快捷键设置页布局（15 行 = 3 列 × 5 行）

- `HotkeyRowTop=124`, `HotkeyRowStep=50`, 列 x=68/295/522，按钮仍为 209×46 原石三切片。行 y：124,174,224,274,324（最后一行 324..370）。
- `HotkeyResetRect=(295,376,209,46)`、`HotkeyClearRect=(522,376,209,46)`：位于第 15 行下方，结束 422，距 y=432 起、未改动的 `BackButtonRect=(218,432,360,100)` 有 10px 间隙。
- 仍为同一个 800×600 普通不可拖 `MoreSettingsPage`（背景/原版 9-slice 不变）。提示文字上移 6px（CN cellTop 94 / EN baseline 110）以保持和第一行的间距。
- 新增 `MoreSettingsPage.HotkeyGridRows=5`、`HotkeyRowIndexAt(localPoint)`、`HotkeyHoverRow`、绘制与命中（左键开始等待、右键单清、Clear/Reset/Back 命中）共用同一组 Rect；鼠标移动在 `_GuiInput` 里记下局部坐标用于悬停（推入输入与真实指针同一路径）。

## 4. 测试 / 证据

- Core 单测：`tests/PVZGodotZP.Core.Tests/SpeedCycleR138Tests.cs` — 100→30→200→100 循环/多轮无残留、Slow 与 Fast 的暂停挂起/恢复、Reset/exit、以及用真实 `SimClock` 证明 60 帧一秒时 1.0→100、0.3→30、2.0→200 tick。
- 真窗探针：`src/Dev/R138SpeedHotkeysProbe.cs/.tscn` — `speed` (800×600，真实 Tab 三次 + 可见 `FPS:/TPS:` + 暂停/恢复 + Won + exit)、`ui` (真实主菜单→Options→More Settings→Hotkeys：15 行几何/不重叠/悬停/命中/等待/改绑/冲突/自动保存/Back/Esc/Reset/改回 A、S 再留 P/Z 给持久化)、`persist`、`oldcfg`、`oldconflict`。
- 既有真窗探针按新语义更新：`R109SettingsFeaturesProbe`、`R111PerformanceDisplayProbe`、`R113LevelFeelProbe`、`R113FullscreenHotkeyProbe`；`R109*`/`R111*`/`R113*` 探针的 15 行/三态断言见 REPORT 的回归表。
- 证据：`work/r138-speed-hotkeys/REPORT.md`、`runs/`、`out/`。
