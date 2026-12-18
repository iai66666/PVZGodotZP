# 宽屏与多比例布局（r104 现状）

> r104（2026-12-18）：按用户“不要新增侧栏UI，要像 TV/同人 16:9 补丁一样看到原 4:3 看不到的地方”的要求重做。
> 当前行为以本文件、`docs/CURRENT_CAPABILITIES.md` 与 `work/r104-widescreen/REPORT.md` 为准。

## 0. 模式一览

| 设置 (`video/widescreen16x9`) | Godot stretch | 逻辑可见区 | 800x600 根 |
| --- | --- | --- | --- |
| 默认 `false`（4:3） | `canvas_items` + `keep` + `fractional` | 800x600 | 居中留黑；原点 (0,0)，ClipContents=true |
| `true`（16:9 扩展） | `canvas_items` + `expand` + `fractional` | 16:9 窗口 = 1066x600（居中偏移 133,0） | 仍 800x600@(133,0)，不缩放、不重排；Level/Intro 的根不裁剪 |

1280x720 = 1.2× 缩放；1920x1080 = 1.8×。完整逻辑画幅在 4:3 下仍是 800x600。
第 5 行选项（主菜单 OptionsOverlay 与关卡暂停 Options 自绘面板）保留、立即生效、写回 `user://menu_settings.cfg`；
窗口化 4:3 时点 ON 自动把窗口客户区扩到 1280x720，ON→OFF 窗口不变。**3D Acceleration 保留**（默认 true，仍门控 Award 的光束/闪光；不切渲染器）。

## 1. 关卡 LevelScene（r104 核心）

r102 的 `WidescreenStage` 侧栏 HUD、重复阳光/金币/关卡/波次/进度面板、渐变色侧带、镜像 mask 全部删除。

- **根**：`WidescreenLayout.AttachContentRoot(this, allowOverflow:true)`：仍 800x600 居中；宽屏时 `ClipContents=false`。
  所有原 800 坐标（棋盘 9x5、草坪、植物/僵尸、暂停/Options/确认框/选关/图鉴/奖励页）不改。
- **真实宽舞台**：`_stageLayer` 继续画原 `background*.jpg`（1400x600，offsetX=-220）：宽屏可见根局部 [-133, 933]。
  camera=0 时图片 natural origin=-220 → 覆盖 [-220,1180]，左右都是原画真实像素；不另绘任何假背景。
  街道/房屋/草坪/割草机/actor 也因不裁剪而铺到真实可见范围（如 1-1 右侧 streetZombies 进入、左侧 house）。
- **相机边界**（`StageCameraX`，只影响显示）：`origin = offsetX - camera` 必须满足 `origin <= -O` 且 `origin+texW >= 800+O`。
  `WidescreenLayout.ClampOriginToCover` 夹到 `[800+O-texW, -O]`（1400 图、O=133 → origin∈[-467,-133]）。
  1-1 intro 原 camera 轨道 -220→380→0 在宽屏显示为 **-87→247→0**（运行时 `CameraX` 本身不变，逻辑/自测不受影响）；
  背景、`_entityRoot`（actor）、割草机/草皮/影子都用同一个 `StageCameraX`，不会彼此错位。Battle 的 camera=0 不变。
  Chooser/Chooser 预览用的 `SeedChooserLayout.PreviewZombieScreenRect` 也改用 `StageCameraX`。
- **ZombiesWon 平移**：`StageShiftFor(raw)` 把视觉 shift 夹到原图覆盖范围（battle camera=0 时 220→87）；runtime 的 `BoardShiftX`/自测仍是 0→220。
- **HUD 贴真屏边**（只动原 HUD 的 draw transform 与指针换算；无新控件/新字体/新面板）：
  - 左组：种子槽 + 阳光 bank + 种子包 + 铲子 + coin bank + 卡片/铲子 tooltip + Dave 卡片/铲子箭头。用 `canvas.DrawSetTransform(-O,0)`；
    HUD 局部坐标 = 根局部 content 坐标 + O；屏幕逻辑坐标正好等于原 HUD 局部坐标（例如种子包仍在屏幕 x=95..145）。
  - 右组：Menu 石头按钮、FlagMeter（Frame/填充/旗/头）、Level 名称、GameOver 的 MAIN MENU 按钮。用 `DrawSetTransform(+O,0)`；
    HUD 局部 = content − O（屏幕 = HUD+2O）。如 Menu 原 681..798 → 屏幕 947..1064（1066 可见），关卡名/旗标同理贴右。
  - Tooltip 层整体用左组 transform；`HoveredCardSlot`/`DrawMenuButton`/`DrawShovelTooltip` 的 `GetLocalMousePosition()` 先映射到对应 HUD 空间。
  - 命中：`HandleBattleClick` 对 Menu 用 right 指针、对 cards/shovel 用 left 指针；棋盘/阳光/金币命中仍用原 content 坐标。
    `HandleLostClick`/`TryBeginGameOverDrag`/`DrawGameOverDialog` 的 GameOver MENU 同样 right 映射。
  - `LevelScene._HasPoint` 在宽屏返回整块可见跨度：GUI/鼠标事件侧带也能到根；4:3 时等价于原矩形。
    打开 in-level Almanac 时 `_GuiInput` 直接 return（居中 AlmanacOverlay 自身消耗 800x600 内点击），侧带不会透传到关卡。
  - Sun/Coin 收集飞行目标改为 (45−O,30)/(39−O,558)，随左侧计数器；4:3 时仍是原常量。
  - 全宽条带：原 hint band / Dave advice band 的 800 宽黑半透明条改画全 visible span（文字中心仍 400=屏幕中心）。
  - 全屏 fade：`DrawAwardFade` / `DrawAwardScreenFade` / `DrawZombiesWonDark` 直接画全 visible span。
  - 其余居中：暂停 GAME PAUSED、暂停 Options（第5行 16:9）、Restart/Leave/Resume 确认框、Drag 边界、SeedChooser 800x600 面板、in-level Almanac、Award 页、GameOverDialog 本体。
    Chooser/Almanac 是居中的 800x600 原生模态，四周直接看到当前真实关卡背景（不再有假渐变）。
- **AwardScreen**：普通 seed/special Award 页仍居中 800x600；宽屏两侧用 `AwardScreen_Back.jpg` 原画的软模糊环境填充（`MakeBlurredCover`，失败才退回边缘列延展）。
  paper-note（如 1-9）的缩放背景 rect (-700,-300,2800,1200) 本身覆盖 wide；白/黑 fade 全宽。
  `LevelScene._Process` 仍逐帧重画 pause/tooltip/timer 各层；顺带在 Lost 阶段逐帧 `_gameOverLayer.QueueRedraw()`，避免 OS cursor warp 与 motion 事件跨帧时 hover 漏刷（R87 实测）。

## 2. Intro10Scene / StartupIntroOverlay

- `Intro10Scene` 根 unclipped（allowOverflow:true）；`_Draw` 黑底铺 visible span。
- `StartupIntroOverlay._Draw`：presents/logo 阶段黑底全宽，文字/Logo 仍以内容中心 400,300；logo 缩放是真实比例动画（原画 700x116，scale 5→1），宽屏不再裁在 800。
- Board 阶段：真实 `background3.jpg` 按 `sourceX = spanX − offsetX − pan` 画整 span（pixel 0 在 content-local offsetX+pan）；`WideBoardPan` 把 pan 夹到原图覆盖（原 ±100，仅起点超过上限 → 约 ≤+87）。
- Street 阶段：`WideHouseCameraX` 夹 `camera` 到 1400 宽 `background1unsodded.jpg` 的覆盖；背景与 `_streetZombies` 用同一个 clamped camera。
- `_logoDarken` 横带、`_flash`、`_fade` 的 rect 每帧同步到 visible span；不再需要 root-canvas 遮罩层。
- 1-1 自己的 street intro 同样由 `StageCameraX` 保持全宽真实背景（见前）。

## 3. 主菜单 / Title / 独立 Options（无宽幅原画时的取舍）

库存实查：主菜单是 `SelectorScreen` reanim 的 4 层 800x600 构图（sky 100x75 放大 8×；BG_Left 476x680 @(0,-80)、BG_Center 720x350 @(80,250)、BG_Right 730x560 @(71,41)）；
Title `title_background.jpg` 800x600；没有官方 TV/同人 HD 的宽幅主菜单/title 原画（仓库只 tracked assets README；assets_local 被 gitignore；其它 16:9 HD 图属第三方付费/改版素材，不能冒充库存）。
尝试过：把 Left/Right 层向外平移、镜像/边缘列延展（会留下天空缺口/镜像人；无法补齐 1067 宽且破坏 reanim 前景对位）→ 不采用。

实现：`WidescreenBackdrop`（Window 子节点、canvas_items 坐标、**只做背景**、MouseFilter=Ignore、无文字/面板/控件）：
- `Under` (z=-1000)：把场景的**原画**做 1/16 降采样再 cubic 放大成 800x600 软模糊图，拉伸到整个 visible 逻辑尺寸、按 (0.80,0.82,0.88) 略压暗；boot/error 为纯黑（无渐变）。
- `Feather` (z=2000)：在原 800 插画左右边缘内侧 64 逻辑px 内，以 96 条紧贴窄条把同一 blurred 图 alpha 1→0 渐变叠加，磨掉硬边；无新美术资产。
- Selector 的 blur 源是运行时用原 Selector reanim 的四张图层在其静止 transform 合成的 800x600 艺术图（不含按钮文字）；Title 用 `_titleBackground`；独立 Options 用其 `menu_background.png`。
- 菜单根仍 `AttachContentRoot()`（clip=true）：原 800x600 插画/控件/命中完全不变；Toggle ON 时 backdrop 立即可见，OFF（O=0）不画任何东西。
- 边界：这是“原画模糊延展”的诚实行货，不是像官方 TV 版那样新增了画宽的场景内容；如以后拿到授权宽幅原画，只需在 `WidescreenBackdrop` 替换 under 图，无需动 layout。

## 4. 还原的坐标公式（16:9，visible 1066）

`O=133`（`ContentOffset=(visible−800)/2`）；屏幕 ≈ 根 local + (133,0)。
- 左 HUD：内容坐标 = 原HUD x − 133；屏幕 x = 原HUD x（bank 10，卡 95，铲 456，coin 57）。
- 右 HUD：内容坐标 = 原HUD x + 133；屏幕 x = 原HUD x + 266（Menu 681..798→947..1064；关卡名中心 750→1016；flag meter 600..758→866..1024）。
- 居中：内容 400 → 屏幕 533（内容中心=屏幕中心）；dialogs 仍用 800 局部坐标/原点。
- Stage 可见内容 [-133, 933]；背景像素 = 内容 x − (offsetX − cam)。

## 5. 证据 / 回归

详见 `work/r104-widescreen/REPORT.md`：真实窗口 raw 截图在 `work/r104-widescreen/shots/`；
R102WidescreenProbe 的 menu/level/hud/cam/almanac 五 case 共 72 项全过；Core 1195/1195；golden 30/0；selftest 239/0；
R87Menu 88/0、R87Level 62/0、R67 Almanac 147/0、Dave 215/0、Shop 89/0。

## 6. 未覆盖 / 边界

- 菜单/Title 无授权宽幅原画，只有模糊延展（不是真正新增宽幅场景）；这是本机素材上限。
- 21:9 时 1400x600 背景不够 800+2O=1400 的极端边界（正好 1400=1400）；更宽比例/16:10 用同一 ClampOriginToCover 通用公式，但只截图并逐项验证 16:9。
- 只做 16:9 的真窗实测；窄于 4:3 的竖窗仍走原 Keep/Expand offset 逻辑（无宽舞台可溢）。
- Shop/Store 等 800x600 弹层仍居中（沿用原坐标），未逐个做 16:9 截图；Selector 的 Options 在宽屏下背景由同一 backdrop 提供。

---
历史：r101 只读审计在 `work/r101-widescreen-audit/REPORT.md`；r102 最小版在 `work/r102-widescreen/REPORT.md`。
