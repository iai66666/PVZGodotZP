# Zamboni（冰车僵尸）原版行为核对（r143）

用户反馈：冰车僵尸没有阴影；速度随着时间推移会越来越慢。

## 1. 阴影：原版没有独立地面影子

- `Zombie::HasShadow()`（PvZ-Portable `src/Lawn/Zombie.cpp` 9304）在 9319–9322 行显式对 `ZOMBIE_ZAMBONI`、`ZOMBIE_CATAPULT`、`ZOMBIE_BOSS` 返回 false。
- `Zombie_zamboni` reanim 的 25 条 track 里没有任何 shadow track；没有别的专用 zamboni shadow。
- 本移植：Z_13 的 `actors.json` 没有 `shadow` 定义，`ActorInstance.ShowsGroundShadow=false`；这是照原版，不是漏画。

## 2. 速度：按 X 的曲线，不是时间计时器

原版 `Zombie::UpdateZamboni()`（Zombie.cpp 4030–4059）只有两层：
- `mPosX > 400 && !mFlatTires`：`mVelX = AnimateCurveFloat(700, 300, mPosX, 0.25, 0.05, LINEAR)`。因为 `mPosX` 随时间向左减少，表现上就是越走越慢。
- `mFlatTires`：每 tick `mVelX = max(0, mVelX - 0.0005)`（被尖刺扎胎后的额外减速）。
- 没有独立的“经过多少时间”计数；因为 `if mPosX > 400`，从 400 往下不再重算，速度停在约 0.10（源码标称 .05 的端点落不到，除非从更低 X 直接用曲线）。

数据（`actors.json` Z_13 zamboni）：speedHighX=700, speedLowX=300, speedHigh=.25, speedLow=.05。`ZamboniComponent.Tick` 自 r116 起已按同式每 tick 设置 `actor.Speed` 后 `actor.X -= Speed`。

本轮审计的自然 tick 测量（NullActorHost，从 X=800 出生，非手改）：
- X=799.75 / speed=0.25
- X=724.75 / speed=0.25
- X=699.75 / speed=0.25（即将进入曲线）
- X=675.37 / speed=0.2378
- X=630.12 / speed=0.2152
- X=589.18 / speed=0.1947
- X=534.96 / speed=0.1676
- 1300 tick 后 X=518.78 / speed=0.15947

这与原版按 X 的曲线一致；r116 真窗也已有 X=600 首 tick speed=.2、200tick 后 X=561.926 的记录。

## 3. 回归测试（本轮新增）

`tests/PVZGodotZP.Core.Tests/ZamboniSpeedCurveR143Tests.cs`：
- `Zamboni_HasNoGroundShadow_PerOriginalHasShadow`：Shadow=null / ShowsGroundShadow=false。
- `Zamboni_SpeedFollowsSourceXCurve_NotAConstant`：Step 1 tick→.25；X=500→.15 且 X=499.85；X=420→.11；X=399不再重算。
- `Zamboni_NaturalRun_SpeedFallsAfterXCrosses700`：从800自然走1300 tick 到 X∈[510,530]、speed∈[.15,.16]。

Core 1588 passed / 0 failed。运行时未改（原实现正确）。

## 4. 16:9 适配核对（r138）

- 速度比较用的是 `actor.X`（原版 `Board::mPosX` 的 800 舞台绝对坐标），不是屏幕像素；`ZamboniComponent` 不读取 viewport、不读 `WsOffsetX`。
- `WidescreenLayout.AttachContentRoot` 只给内容根加居中偏移，呈现层换算屏幕位置；`State.X` 原样不变，所有植物/僵尸/子弹仍用 800 舞台坐标。因此 1280x720 的 16:9 也按同一 X=700..400 曲线走（4:3与16:9是同一绝对坐标）。
- 16:9 只是可见舞台多露出两侧世界（VisibleSpan [-O,800+O]），不是把棋盘改成1066；若把阈值按屏幕像素缩放反而会在同一个游戏位置造成两种速度。结论：无需适配，也不应改阈值。
- 如果以后把棋盘列宽/世界 X 原点整体扩宽，才需要给速度曲线传入同一世界坐标偏移（显式参数），不能直接读屏幕像素。
