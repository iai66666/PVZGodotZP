# 16:9 字幕居中复查（r141 用户追报）

用户报：1-5 的开头字幕在 16:9 下没有居中，要求找一下所有字幕全部适配。

## 根因

- 1-5 开场是 shovel 教学的 Dave advice：`ADVICE_CLICK_SHOVEL`（`DaveShowAdvice` → `DrawDaveAdvice`, HINT_STAY）。r113 当时把“left-anchored HUD”的 `-WsOffsetX` 也套给了这段字幕：文本中心 = 400−O（1280x720 的 O=133，即内容 x=267；屏幕 x=400），而真实可见屏是 1066 宽，中心应该 x=533（内容 x=400）。所以它明显偏左。
- 原版 MessageWidget 文本是整屏居中的，不是左侧 HUD 组。r141 改为与 `DrawBoardAdvice` 同一口径：`visibleSpan = WsSpan(); centreX = visibleSpan.GetCenter().X`（4:3=400,16:9=400 内容坐标 = 屏 x533/400），换行宽同样用 `visibleSpan.Size.X`。这覆盖 `HINT_STAY`、`TUTORIAL_LATER`、`TUTORIAL_LATER_STAY` 所有 Dave advice，EN 与 CN 两种字体路径。
- 「开头字幕」之外逐个审计：
  - `DrawBoardAdvice`（HINT_FAST 临场字幕）r119 已用 `visibleSpan.GetCenter().X`，不用再改。
  - 教程 `presentation.hintBand` 的字：中心是 400 = visibleSpan center，暗带铺满 `[-O,800+O]`，无需改。
  - `DrawHugeWaveWarning`：`WaveWarningAnimation.LocatorX=400`=visibleSpan center，CN 烘焙也是一样居中；无偏移。
  - `HouseLabel`（“玩家的房屋” Intro 标题，不属于字幕）是 data x=385 的原始原版坐标，未动。
  - `Dave` 对话气泡/头像保持 left-anchored 原版构图，未动（不是字幕）。

## 验证

- `R113LevelFeelProbe --mode=dave`（真窗，1280x720 wide）：18/0；`ADVICE_CLICK_SHOVEL` contentRect(177,522,446,54) centerContent=400 centerScreen=533；1-3 MoreSun 同 400/533。
- 同探针 800x600 4:3：18/0；content center400 screen400，未改4:3。
- 改了 probe 的旧断言：r113 原来写“应在内容267形成屏x400”，那其实是800基准坐标，并非16:9可见屏中心；现在以 `visible.X*0.5` 为期望。
- Core 1790/0。
