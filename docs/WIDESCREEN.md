# 宽屏与多比例布局（r108 现状）

> r113（2026-12-19）：坚果保龄球滚动坚果的 despawn 不再固定 world X>800：`LevelScene.SyncWidescreenStageBounds` 每帧把真实可见舞台右缘（content span [-O,800+O] 去掉实体根 -StageCameraX+StageShift 的偏移）推给 `LevelRuntime.BowlingVisibleWorldRight`，`BowlingRules.DespawnRight` 在宽屏时加实测球半径 `NutRadius=50`（Wallnut anim_face 43..55 连续插值的不透明体包络 98.12px 宽）。实测 16:9 1280x720/1920x1080 逻辑 visible=1066x600、O=133、可见 content/world 右缘 933 → 边界 983；旧值 800 在整颗球仍完全在屏内（体右缘约 1025）时消失，新值在体左缘已越过 1066 屏右（约 1110）后、于 X>983 的首个 tick 移除。4:3（O=0）始终为原 800。只改 `WallnutBowlingMode.Tick` 的 cull；碰撞/伤害/计分/升级/RNG/数据不变，普通僵尸/割草机/弹道边界未动。探针/证据见 `work/r113-walnut-rollout/REPORT.md`。
> r113：16:9 Dave 出现位置按战斗左 HUD 的 −O 规则适配：`_daveActorLayer`（头像/眨眼/手部挂件）每帧 `Position=(-O,0)`；所有对话气泡、文字/点击提示用 `bubbleX=285−O`；Dave advice 文字 ink 平移 −O（两种 band 风格，黑色底条仍全宽）；已左锚的铲子/卡牌指针保持命中；4:3 O=0 原坐标，居中 upsell modal 不动。详见 [LEVEL_FEEL_R113.md](LEVEL_FEEL_R113.md)。

> r108（2026-12-18）：① Title 页恢复宽屏包审计过的专用 1066x600 宽插画 `title/titlescreen.jpg`（纯插画不可 9-slice），仅 16:9 设置 ON + 真实 1066x600 逻辑视口绘制；800x600 内容根居中、允许溢出，logo/加载条/加载特效/文字仍用原坐标；4:3/缺失图仍用原 800x600 图 + r104 blur/feather。② Full Screen 进出统一走 `WidescreenLayout.SetFullscreen`：退出全屏时 16:9 ON 保留已恢复的 16:9 客户区或规范为 1280x720（按桌面可用区等比缩小），并重算 visible/根偏移/宽图/宽 HUD 状态；4:3 OFF 保持引擎恢复的 800x600。修复全屏+16:9 启动后关闭全屏掉回 800x600（4:3窗口/原版素材）与窗口16:9退出后掉回非16:9窗口。详见 §9 与 work/r108-title-fullscreen/REPORT.md。
>

> r108（2026-12-18）：① 16:9 下整个选卡界面一起左贴真屏边：面板/网格/选择植物标题/Start/预览命中与
> tooltip/Almanac/Imitater/飞行卡/已选卡全部 content x−O（与 bank 同一锚点），4:3 O=0 保持原坐标。
> 右上 Menu 石是唯一 +O 右锚控件：content 681+O..798+O，屏幕 947..1064（1066 逻辑宽），与战斗 HUD
> Menu 同坐标/同命中；旧居中位置不再响应。② Continue Game 读档恢复：`ReplayMidlevelSnapshot` 成功
> 重放 Chooser 快照后调用 `StartPreviewMusic`，按原版数据（从曲首/loop offset/Dave override/READY hold）
> 恢复 chooseyourseeds 预览音乐；restored InBank 卡包绘制 `Y + bankOffsetY`，随真实 25 tick 银行滑入
> 一起落下（不再停在 Y=8 空中）。存档 schema / ChooserSelection 字段未动。详见 §5c。

> r107（2026-12-18）：① 16:9 相机/转场不再对已求值的相机做硬 clamp，而是把关键帧 X 重映射到真实背景覆盖区间并保留原关键帧时间/缓动（StageCameraX 的 1-1 标准轨 1500..3500 / 4500..6000 平滑无停顿；ZombiesWon board shift 按可覆盖比例缩放；Intro10 棋盘背景与 actors 共用重映射后的线性 pan；legacy WideHouseCameraX 改为整条 Hermite 值域压缩到覆盖区间）。4:3 返回原 runtime 值，逐点一致。
> ② 16:9 选卡界面：r107 只把已选卡槽 bank 左贴；r108 已把整个 chooser 面板/网格/Start/预览命中/tooltip 也 left-anchor 到 content x−O，仅右上 Menu 是 +O 右锚（屏幕 947..1064 与战斗 HUD 同坐标）。ChooserSelection 存档字段不变。

> r108（2026-12-18）：拖拽策略改为默认关。`DialogDrag` 显式 opt-in（`Enabled` 默认 false，`DialogDragTarget` 白名单只有 MenuOptions/PauseOptions/GamePaused），只有主菜单 OptionsOverlay（原版墓碑/石 Options 面板）、关卡 ESC 暂停 Options、GAME PAUSED 三个对话框可拖（r107 visible-span clamp / 8px overhang 保留）。HelpNote / Almanac / Profile / Store（整屏与 modal）/ GameOver / Dave upsell / Restart?、Leave Game?、Continue Game? 及其内层 Restart 确认都移除 DialogDrag 状态，恢复固定位置点击；`_HasPoint` 仍覆盖 visible span。4:3 与 16:9 同策。证据/回归见 work/r108-drag-policy/REPORT.md。
>
> r107（2026-12-18）：① 16:9 相机/转场不再对已求值的相机做硬 clamp，而是把关键帧 X 重映射到真实背景覆盖区间并保留原关键帧时间/缓动（StageCameraX 的 1-1 标准轨 1500..3500 / 4500..6000 平滑无停顿；ZombiesWon board shift 按可覆盖比例缩放；Intro10 棋盘背景与 actors 共用重映射后的线性 pan；legacy WideHouseCameraX 改为整条 Hermite 值域压缩到覆盖区间）。4:3 返回原 runtime 值，逐点一致。② 16:9 选卡界面已选卡槽 bank 与战斗 HUD 同样左贴屏边：bank/空槽/已选卡/飞行目标/取消后移/命中/tooltip 都用 content x −O（屏幕 x 0 起），确认后 HUD 以同一 −O 坐标无缝接手 0→10 银行滑动动画（无 133px 跳变）。选卡面板/网格/Start/Menu/Almanac 仍居中；ChooserSelection 存档字段不变。
>
> r106（2026-12-18）：返修 r105 宽屏 UI。用户反馈：更多设置不是可拖动弹窗；16:9 更多设置必须有 4:3 的
> 两层框（外层标题 stone bar + 下方内容面板）；16:9 专属素材只留主菜单原生宽 Selector 图，其它页面全部
> 回退/改用原版资源；更多设置入口移入主菜单 Options 与暂停 Options 内，外观复刻暂停菜单的
> “重新开始/主菜单”原版石三切片按钮。当前行为以本文件与 work/r106-widescreen/REPORT.md 为准。

## 0. 模式与设置入口

| 设置 (`video/widescreen16x9`) | Godot stretch | 逻辑可见区 | 800x600 内容根 |
| --- | --- | --- | --- |
| 默认 `false`（4:3） | `canvas_items` + `keep` + `fractional` | 800x600 | 原点 (0,0)，ClipContents=true；不读取任何宽屏素材 |
| `true`（16:9 扩展） | `canvas_items` + `expand` + `fractional` | 16:9 窗口 = 1066x600（居中偏移 133,0） | 仍 800x600@(133,0)，不缩放/不重排；菜单根允许溢出以显示原生宽画 |

1280x720 = 1.2× 缩放；1920x1080 = 1.8×。完整逻辑画幅在 4:3 下仍是 800x600。
“16:9 屏幕”开关只在 **更多设置** 常规页面（从 Options 内的“更多设置”进入）：立即
`WidescreenLayout.ApplyDisplayMode` 并写回 `user://menu_settings.cfg` 的 `video/widescreen16x9`；
4:3 窗口点 ON 仍自动把客户区扩到 1280x720，ON→OFF 窗口保持不变。主菜单 Options 与关卡暂停自绘 Options
都只有原 4 项（Music/Sound FX 滑条、3D Acceleration、Full Screen）以及各自原有的 OK / 重新开始 / 主菜单 /
返回游戏；16:9 第 5 行已不存在，Options 本身仍是原来的原版可拖动对话框（r87 语义保留）。

**r108 Full Screen**：`WidescreenLayout.SetFullscreen(enabled, source)` 是唯一全屏开关入口（启动恢复 `MenuSettings.ApplySavedFullScreen`、主菜单 `OptionsOverlay.ApplyFullScreen`、暂停 `LevelScene.ApplyFullscreenSetting`）。退出全屏后同步重设 `canvas_items + fractional + ContentScaleSize 800x600` 与由持久化设置决定的 Expand/Keep；16:9 ON 时若引擎恢复的窗口客户区不是 16:9（全屏启动时 Godot 记录的是初始 800x600；或系统还原出的其它非16:9尺寸），规范为 1280x720（大于桌面可用区则等比缩小）；若已是 16:9（1280x720/1920x1080 等）则保留。4:3 OFF 保留引擎恢复的原窗口（原版路径为 800x600）。不重载场景：root viewport SizeChanged → `WidescreenRootBinder` / `WidescreenBackdrop` / `MoreSettingsPage` / `SelectorMenuScreen.ApplySelectorArtModeIfNeeded` / TitleScreen 每帧宽图分支 / LevelScene 的按需 `WsOffsetX` 都从新的 visible=1066x600 重算，不存在旧材质或 4:3 缓存。`menu_settings.cfg` 的 `fullscreen` 与 `widescreen16x9` 仍由点击即时保存。

## 1. 本地宽屏素材层（白名单：主菜单 3 图 + Title 专用 1 图）

- 目录 `assets_local/generated/widescreen_16x9/` 只保留两个页面子目录（gitignored，不进 patch / git / 默认导出）：
  - `main_menu/`：`selectorscreen_bg.png`（1066x600，原生宽天空）、`selectorscreen_bg_left.png`（609x680）、`selectorscreen_bg_right.png`（863x560）。
  - `title/titlescreen.jpg`（1066x600，r108 恢复）：Title 专用的原版重排宽插画（纯插画不可 9-slice；来源为 r105 审计过的宽屏包 `images/titlescreen.jpg`，逐字节拷贝）。只在设置 ON + 真实 1066x600 逻辑视口由 `TitleScreen` 绘制；4:3 / 缺失回退原版 800x600 + blur。
  其余 r105 的 `almanac/`、`award/`、`level/`、`shared_page/`、`data/selector_wide_delta.json` 仍不在本地宽屏目录；`startup_slice` 原版资产与 4:3 / 16:9 原版图没有删除或覆盖。
- `src/UI/WidescreenArt.cs` 是唯一读取该目录的入口：提供 `MainMenuSky/MainMenuLeft/MainMenuRight` + `TitleBackground` 四个 loader（期望尺寸校验，缺失返回 null）与主菜单 S1 变体构建；仍不存在 Almanac/Award/SharedPage/Level 的宽图 API。启用条件仍是 `MenuSettings.Widescreen16x9 && 逻辑可见区为 1066x600（16:9）`；4:3 / 非 16:9 不读宽图（4:3 启动 `loaded=0`），缺失宽图回退原版 800 / r104 fallback。
- 许可边界：宽屏包的 PopCap EULA / 作者无授权条款只适用于这 3 张主菜单 + Title 宽图本地文件：不提交 git、不默认进 release。

## 2. 主菜单：S1 宽 SelectorScreen 变体（保留 r105）

- `WidescreenArt.TryBuildWideSelector(original)` 从当前实际使用的（本地化）SelectorScreen 定义构建内存变体，原定义不变：
  保留原 **20 fps / 706 timeline frames / 48 tracks / 13 anims**（不采用重编包 12fps）。
- 只改两条背景轨，其余 46 条保持原 instance / keyframe / 原按钮文字 / localize 纹理：
  - `SelectorScreen_BG`：所有帧 x=-133，sx=1，sy=1（原生 1066x600 宽 sky）；
  - `SelectorScreen_BG_Left`：所有帧 x=-133（宽左层 609 宽）；
  - 仅替换 3 个 symbol（BG / BG_Left / BG_Right）；`BG_Center` 仍原版 720x350。
- 绘制顺序保持 reanim z：sky → clouds → BG_Center → BG_Left → BG_Right → 按钮/花/木牌。`BuildSky` 宽路径原生
  rect content-local (-133,0)、1066x600（不是 800x600 StretchMode.Scale）。根仍 800x600@(133,0)，
  `AttachContentRoot(this, allowOverflow:true)`，宽屏 ClipContents=false；`_HasPoint` 覆盖整个 visible span。
- 宽变体激活时 `WidescreenBackdrop` 为黑、无 blur/feather；缺失或非 16:9 时走 r104 fallback（合成顺序 Center→Left→Right）。
- 动态切换：Sign/Idle 阶段检测设置，重建 sky/clouds/background/foreground/grass/flowers 到 anim_sign 静止姿态，保留打开
  的常规 MoreSettingsPage 在树顶；不重载场景。4:3 时恢复原 800 selector、clip 与 r104 backend 状态。
- 主菜单其它入口 Almanac/Store/Options/Help/Profile/Quit/Adventure 的坐标/命中/素材不变；**菜单上不再有独立的
  More Settings 按钮**（旧的 MoreSettingsButton.cs / 独立节点 / 4:3 SeedChooser 绿材质 / 16:9 右带按钮全部删除）。

## 3. “更多设置”入口（Options 内原版石按钮）与普通页面

### 3.1 入口按钮（r106 新位置/新造型）

- 新增共享绘制 helper `src/UI/Menus/StoneButtonArt.cs`：功能与原 `LevelScene.DrawStoneButton` 相同——原版
  `button_left/middle/right.png`（36/46/35 x46）三切片、按下 `button_down_*` 右移 1px，CN `cn19` 原石按钮绿色
  (0,214,0)/(hover 0,255,0) + (-2,-1) 黑影，EN `DwarvenTodcraft18GreenInset`/`BrightGreenInset`，基线公式不变。
  `LevelScene.DrawStoneButton` 现在也调用它，因此入口按钮与暂停菜单“重新开始/主菜单”完全同一尺寸/比例/材质/字色。
- **主菜单 Options（OptionsOverlay，自绘原版面板 188,51,423x498）**：按钮 rect `(295,378,209,46)`，在 4 项与
  OK 原石底条 (218,432,360x100) 之间、紧贴底条上方（底 424，留 8px），不挡滑条/4 个勾选项/标题拖动/OK。
  普通/按下随原 Options 的 DialogDrag offset 一起绘制和命中；点下释放于按钮内才触发，不开始拖拽。
- **关卡暂停 Options（LevelScene 自绘）**：`PauseRestartRect=(295,303,209,46)`、`PauseMainMenuRect=(295,342,209,46)`、
  `PauseMoreSettingsRect=(295,381,209,46)`，三枚完全相同的 209x46 原石按钮紧贴成列，紧邻原版“重新开始/主菜单”
  并将其整体上移让位；原 4 行 (到 y302) 与返回游戏 (218,432,360x100) 坐标不变，不挡任何行/返回/重开/主菜单。
  `LevelScene.Dialogs.cs` 的拖拽起点排除表已包含新 rect；原暂停对话框 DialogDrag 保留（拖标题移动后按钮仍按 offset 命中）。
- 两处 Options 的按钮文字为 “更多设置”（CN）/ “More Settings”（EN），由原 bitmap 字体绘制；都通过各自 host 的回调
  关闭 Options 并进入普通 MoreSettingsPage，不重载场景。

### 3.2 页面 `MoreSettingsPage`（原 MoreSettingsOverlay 已删除）

- 文件 `src/UI/Menus/MoreSettingsPage.cs`，名字/类型均为 Page，不再是 Overlay 弹窗：**无 DialogDrag、无 offset、
  无 `_dialogDrag`；`DialogDragOffset/DialogDragging` API 不存在**。空白/标题/纸面按下滑动不移动页面或根；
  `Position=(0,0)` content-local 在整个生命周期不变，Size 800x600，全窗点击由 `_HasPoint` + `_GuiInput` 消费。
- **4:3（OFF）**：1:1 画原版 800x600 `images/Challenge_Background.jpg`（来自用户 EN 原包的 `startup_slice/images`；
  缺失最后回退 Almanac_IndexBack.jpg）。原图本身含外边框、顶部 stone 标题条、下方纸面板，不裁不缩。
- **16:9（ON + 真实 1066x600）**：仍只使用**同一张原版 800x600 Challenge_Background.jpg**，运行时做水平 9-slice：
  左右各 180px 原图 cap 1:1（保留原边框圆角、标题条两端碎石、纸边），中间原 440px 带横向拉至 706px；
  三段 rect: x=0/180/886 宽 180/706/180，居中映射 orig x400 → wide x533（=屏幕640@1280）。原图的外框线、
  顶部标题条、下方纸内容面板的“两层框”结构横跨整个 1066x600；标题(400,60)、行 checkbox(471,241,46x45)、
  返回石钮 (218,432,360x100) 仍为原 800 内容坐标，居中根 @133。完全不读取 widescreen_16x9 的 challenge/shared_page 图，
  没有新宽图/假面板/程序绘制假边框；4:3 原样。
- 页面元素不变：原字体标题“更多设置/More Settings”；数据化一行 id=widescreen16x9，原版 options_checkbox0/1.png 42x39
  (同一 46x45 命中 rect)；CN 标签“16:9 屏幕”/EN “16:9 Widescreen”；原版 options_backtogamebutton0/2.png 360x100
  +原绿色“返回/Back”字。press 即切换：`MenuSettings.Widescreen16x9 = !` → Save → `MenuAudio.PlayClick` →
  `WidescreenLayout.ApplyDisplayMode(..., resizeWindow:true)`，同页不重载；根立刻 4:3(0,0)↔16:9(133,0)，页面背景
  立刻 original_800 ↔ original_challenge_9slice_1066，checkbox/Back 按 root offset+local 命中；Esc / Back 关闭页面，
  **返回原 Options**（主菜单回新 Options 弹窗、暂停回原暂停 Options 并保持暂停/原拖动 offset）；主菜单的宽 Selector
  在同一次切换中重建，关闭页面后不再有独立入口。
- 主菜单 Host `SelectorMenuScreen`、暂停 Host `LevelScene` 使用同一 Page 类；旧 `MoreSettingsButton` 独立节点与 `MoreSettingsOverlay`
  类型已删除；`MainMenuScreen`/`OptionsMenuScreen` 旧宿主的 Options 回调也接到同一 Page。

## 4. 图鉴（主菜单 + in-level）16:9：原版 800 三页背景按内容对齐水平切片扩到 1066（r107）

- r106 的 ambient 柔化侧光/`_layerAmbient`/`_ambientCache`/`SoftAmbientFromOriginal` 已全部删除；不再有任何 blur 侧带。
- 16:9（设置 ON + 真实 1066x600）新增底层 `_layerWideBack`（Name=AlmanacWideBack，1066x600，content-local Position(-133,0)，
  在 `_layerBack/_liveClip/_layerFront` 之下）。它用**当前页同一张原版 800x600 位图**（IndexBack / PlantBack / ZombieBack）
  按平铺 knot 表水平切片绘制（`WidescreenArt.AlmanacIndexWideSlices / AlmanacPlantWideSlices / AlmanacZombieWideSlices`）：
  外框圆角/边框/内框线 1:1 留在两侧真屏边，只有纸面窄带被横向拉宽（每侧 +133）；所有面板、种子格、卡片、
  标题条、花/僵尸素描、内框线仍映射到原 x+133（= 屏幕 = 原坐标 + 居中根 133），与原坐标内容严格对齐。
  `MapWideSliceX(knots, 400) = 533`（原中心仍是屏幕中心），(0→0, 800→1066)。无宽补丁图、无 runtime Image blur、无新 UI。
- `DrawIndexBack/DrawPlantsBack/DrawZombiesBack` 在 16:9 active 时跳过 1:1 位图（由 `_layerWideBack` 负责整张 1066 背景），
  但标题/文字/种子格包/插画/卡框/按钮/命中 rect 全部仍按原 800x600 坐标画在居中根里（0,0,800x600 未动）。
  4:3 时 `_layerWideBack` 隐藏，`_layerBack` 仍按页 DrawOriginal 1:1，完全同 r106/原版。
- `_layerWideBack` 与 `_layerBack/_liveClip/_layerFront` 共用同一个 DialogDrag offset（同步移动）；
  `_Process`/`QueueRedrawAll` 调 `UpdateWideBackdrop`。主菜单与 in-level 共用 AlmanacOverlay，均自动适用。
- 坐标 knot（srcX,dstX 交替）：Index `0,0 14,14 21,154 776,909 784,1050 800,1066`；
  Plant `0,0 16,16 24,157 776,909 784,1050 800,1066`；Zombie `0,0 16,16 32,165 776,909 784,1050 800,1066`。
  拉宽只发生在测得无结构边的纸面带（例如 Plant 24..776 全部 1:1 原样），因此种子格/面板不拉伸也不移位。

## 5. Title / Award / 关卡背景（r108：Title 专用宽图；Award/关卡用原版素材）

- **Title（r108）**：用户“开始界面的16:9…两侧模糊延展”反馈。`TitleScreen` 在 16:9 ON + 真实 1066x600 逻辑视口且 `WidescreenArt.TitleBackground()`（`title/titlescreen.jpg` 1066x600）存在时：根 `AttachContentRoot(allowOverflow:true)`（宽屏 ClipContents=false、4:3 clip=true），在根内 `WidescreenArt.Origin1066(this)` = (-133,0) 处画整张 1066x600 插画覆盖整窗；WidescreenBackdrop 置纯黑（无 blur/feather/source）。加载 dirt+grass / SodRoll / logo / LOADING… / CLICK TO START! 仍用原 800x600 内容坐标（BarX=239、BarWidth=314、logo 与按钮 Y 动效、文字中心不变）→ 随根 offset 133 始终居中。4:3 / 非16:9 / 宽图缺失或尺寸不对：仍走 r104 原版 800x600 `_titleBackground` + `SetBlurredExtension` 模糊扩展 fallback；`TitleScreen.BackgroundKind` 可观测（`pack_titlescreen_1066x600` / `original_800_blur_fallback` / boot/error）。

- **Award（r107）**：`DrawAwardWideBackdrop` 现在是 bool。16:9（ON+真实1066x600）用原版 800x600 `AwardScreen_Back.jpg`
  按 `WidescreenArt.AwardWideSlices`（`0,0 40,40 70,203 690,823 760,1026 800,1066`）做内容对齐水平切片扩到 1066x600：
  外框圆角 1:1 留在 0/1066 真屏边，两侧纯纸带拉宽；标题条（130..670→263..803，中心533）、中央卡框
  （231..568→364..701，中心532.5）、文字、100x140 2x种子包、高光/按钮等等仍按原 800 坐标居中。无 blur 覆盖、
  无宽补丁图、无 runtime blur 缓存（`_awardWideBlur/_awardWideBlurSource` 已删）。4:3 / 非16:9 直接原图 1:1。
  note 奖励页（`DrawAwardNoteScreen`）保持原样：其 background1/2 本就画 (-700,-300,2800,1200) 覆盖全屏，
  纸/字/标题/按钮仍按原坐标居中。
- **关卡舞台背景**：原 1400px 的 background1/1unsodded/2 等按原 `offsetX` 绘制；无宽图依赖（与 r106 相同）。
- **r107 16:9 相机重映射（WidescreenMotion，纯 C# / Core 有单测）**：
  - `StageCameraX`：不再把已求值的 raw 相机值 clamp 到 `[-220+O, 380-O]`（1280x720：`[-87,247]`）。runtime 的 `CameraX` 仍按原 `CameraTrack` 求值；16:9 显示相机再把**关键帧 X 值**重映射进覆盖区间后用同一关键帧时间与 smoothstep 求值。1-1 标准轨：`0..1500` 保持 -87；`1500..3500` 完整 smoothstep -87→247（峰值 0.2505 px/ms，无停顿、无速度跳；旧 clamp 前 ~0.59 s 静止后在中速突入、峰值 0.45 px/ms 再突停）；`3500..4500` 保持 247（选卡冻结的预览相机与原 clamp 同值 247）；确认后 `4500..6000` 完整 smoothstep 247→0，结束即战斗相机 0。runtime.CameraX 保持原轨（-220→380→0）不动；4:3（O=0）直接返回 runtime.CameraX，逐点 byte-identical。
  - `StageShiftFor`：ZombiesWon 的 raw `BoardShiftX` 0→220 的 S(S(u)) 曲线按可用比例缩放（战斗相机 0、base origin -220 时可用 87/220），终点仍为 87 而不是在 87 处硬截停；右端 intro 相机下 0..220 完整可用。runtime.BoardShiftX / JSON 不变。
  - `StartupIntroOverlay.WideBoardPan` 与 `Intro10Scene.DisplayPanXForMs`：1-0 board 的线性 pan 100→-100 在 16:9 线性重映射到 [-100,87]（背景 `BackgroundOffsetX=-220`），同一 5890..11890ms 窗口从第一帧连续移动（不再前 ~0.4 s 静止）；**diorama actor root 与背景使用同一个 display pan**（r104 只 clamp 背景导致 16:9 前 0.4 s actors 与背景错位）。
  - `WideHouseCameraX`（legacy 1-1 street 分支；当前主流程在 14.1s 交给 LevelScene，不走它）：C1 Hermite 0→-214→-600→-220 的行值域 [-600,0] 仿射映射到 16:9 覆盖区间 [-467,-133]，保持 C1/速度形状按比例缩放，不再有 r104 clamp 造成的 ~55% 静止平台。
  - 16:9 证据：1-1 camera 1820/2150/2500/3000/3490/4750/5000/5250/5750 tick 真窗抽帧，另覆盖 1920x1080 与 4:3 800x600；曲线采样见 work/r107-wide-motion/out/r107_motion_*/motion_*.csv。
- **r107 选卡 bank 左贴屏边（r108 已把同一锚点扩展到整个 chooser；见 §5c）**：`LevelScene.SeedChooser.cs` 的 bank 坐标全部按 content x −O 计算（1280/1920：O=133，slot0 = 85−133=−48 → 屏幕 85；bank 背景 content −133.. → 屏幕 0 起）。确认 Let's Rock 后 HUD 的 `DrawSetTransform(-O)` + `bankX=SeedBankOffsetX(0→10)` 以同一坐标无缝接手：card0 屏幕 x 85→95，逐帧最大步长 0.315px(60fps)，无 133px 跳变。r108 起面板/网格/Start/Almanac/Imitater/标题/飞行卡/tooltip 也同用 content x−O，Menu 石改 +O 右贴（见 §5c）；4:3 O=0 完全原坐标。`ChooserSelection` 只存 seed id 列表，存档字段不受影响。
- 其它 Store/Intro10/Zen/Scenery 不变（原 800 / r104 方式）。

## 5b. r107：浮层/游标/音效返修

- **Help 字条开场淡入**：`HelpNoteOverlay._Draw` 的 180-tick 黑淡入矩形改用 `WidescreenLayout.VisibleSpanInContent(this)`：
  16:9 为 content-local (-133,0,1066,600)（整窗 1280x720/1920x1080），4:3 仍 (0,0,800,600)；背景 fallback 同步全span。
  不再只有中央 800x600 黑块、左右边带明亮。
- **DialogDrag clamp 到真实 visible span**：`DialogDrag.Move` 新增可选 `viewportOrigin` 与 `Rect2 visibleSpan` 重载；
  上下左右 8px overhang 仍按 Dialog.cpp:361-372 公式，但相对于真实 visible span（16:9 = (-133,0,1066,600) in content-local，
  即 1066x600 逻辑范围；4:3 = (0,0,800,600) 原值）。
  OptionsOverlay / HelpNoteOverlay / ProfileDialogOverlay / AlmanacOverlay / StoreScreenOverlay（dialog 与 screen drag）/
  LevelScene 暂停 Options / 重开确认 / 离开确认 / GAME PAUSED / Resume prompt / Resume restart / GameOver / Dave upsell
  全部改传 `DialogDrag.VisibleSpan(this)` 或 `WsSpan()`，共享同一 helper。
  同时 HelpNoteOverlay / OptionsOverlay / AlmanacOverlay / ProfileDialogOverlay 增加 `_HasPoint` 覆盖整个 visible span
  （MoreSettingsPage 已有；Store 本就 true），这样对话框拖到 16:9 侧带后 shift 后的按钮仍能收到点击（4:3 恰好是原矩形）。
- **GameOver 16:9 居中**：真窗 house-entry cutscene 证实对话框架本来居中(533,300)，真正偏左的是 “僵尸吃掉了你的脑子！”
  green ZombiesWon reanim：r104 为覆盖 1400px 背景把棋盘视觉 shift 由 220 clamp 到 87，但 reanim 仍固定 x=-220，
  layer+reanim 合计 -133 → 文字左移了 133px。`UpdateZombiesWonCutscene` 改为 `position.X = -_zombiesWonLayer.Position.X`
  （4:3 仍 -220 原值；16:9 = -87），使 layer+reanim 合计 0 = 原 4:3 屏幕居中；50% 暗层仍 WsFullView 全屏。
  GameOverDialog 320x254 居中屏心；MAIN MENU 石仍贴右屏边（901..1064）；TRY AGAIN 随对话框偏移。真点击命中已验。
- **植物卡包 hover 幽灵**：`UpdatePlantCursorPreview`（以及同类的铲子/锤子 cursor）范围判断 0..800x0..600 改为
  `WsSpan().HasPoint(mouse)`：16:9 时 content-local -133..933 均允许画，4:3 同一矩形原样。幽灵根仍是 LevelScene 的
  `_plantCursorLayer` Node2D（非 clip 子节点），hover 卡片本身仍左锚不变。
- **Options 内“更多设置”按钮音效**：主菜单 Options→更多设置只播一次 OptionsOverlay 的 `MenuAudio.PlayClick()`
  （SelectorMenuScreen.OpenMoreSettingsPage 里重复的 `PlaySound(_tap)` 已删除）；暂停 Options 点击更多设置新增
  `_audio.PlaySfx("buttonclick.ogg", -6f)`，与暂停 Restart/Main Menu 同款。MoreSettingsPage Toggle/Back/Esc
  各只播一次 `MenuAudio.PlayClick()`；Back 回 Options 不再有额外 click（旧 MainMenuScreen 回开 Options 也改 playClick:false）。
- 回归（r107，work/r107-wide-overlays）：见 REPORT.md。

## 5c. r108：选卡整体左贴 / 右上 Menu / Continue Game 恢复

- **一处锚点 helper（SeedChooser）**：`ChooserShiftX = -WsOffsetX`（16:9 = −O，4:3 = 0），
  `ChooserAnchorX/Xi(localX)` 用于 panel/Start/Almanac/Imitater/add-on/标题中心/grid 坐标/飞行起点终点/
  cancel 回家坐标/Cancel 后左移 EndX/Restore 银行槽 X；`ChooserSeed.X` 现在一律是 content x−O
  （初始 InChooser 也如此），命中测试与种子 tooltip 直接沿用 seed.X。`ChooserSeedBankRect`（−O..）、
  `ChooserSeedSlotRect`、`ChooserSlotCenterForTest`、`ChooserPanelOffsetY` 语义不变（y 仍按原 slide）。
  `ChooserMenuRect` 单独用 `ChooserMenuShiftX = +WsOffsetX`：内容 (681+O, −10, 117x46)（16:9 = 814,−10，
  屏幕 947..1064 = 1066−2，与战斗 HUD 的 `DrawSetTransform(+O)`+TopRightMenuButtonRect 同屏 rect），
  悬停/按下/命中全用这一 rect；4:3 = 681,−10 原值。预览僵尸命中仍按舞台 camera/content（10/10 命中），
  预览 zombie tooltip 的 `minLeft`/Imitater 阈值也随 panel 平移 −O（screen 465 起）。
- **16:9 数字（1280x720 / 1920x1080 都是 logical 1066x600，O=133）**：panel content (−133,87,465,513)
  → screen x 0；title 中心 content 98 → screen 231；Start content x 21..177 → screen 154..310；
  Almanac content 427..538 → screen 560..671；Imitater content 331..381 → screen 464..514；
  grid seed0 content X −111（原 22）→ screen 22；bank 仍 content −133 → screen 0；Menu screen 947..1064。
  结果：0..800 屏幕范围内与原 4:3 的 chooser UI **同屏坐标**，右侧多出的 266 宽度全是原生街景预览；
  `PreviewZombieScreenRect` hits 仍在 panel 右侧（minRectX 622 content > panel right 332）。4:3 O=0 逐项等值。
- **live 4:3↔16:9 切换**：`SyncChooserAnchor` 取代 r107 `SyncChooserBankAnchor`：land 全部飞行后按当前
  O 重放所有 seed（InBank → BankPosition−O，InChooser → ChooserPosition−O；取消途中已落回 InChooser 的也重锚）。
- **Continue Game 音频**：`LevelRuntime.Midlevel.cs` 的 `ReplayMidlevelSnapshot` 在成功后（audio silent 已
  clear）若是 Chooser 快照则 `StartPreviewMusic()`（走与 fresh run 相同的 Definition.Intro.Music：
  fromStart=0, loopOffset=3.598844（1-2 data）、Dave override/Fade/Ready-hold 规则）。修复前重放全程 silent
  且只有 `_battleMusicStarted` 才 PlayLevelMusic → 重新进入选卡无预览音乐。无存档字段更改。
- **Continue Game 卡包归属**：`DrawChooser` 的 InBank 包绘制 Y 改为 `seed.Y + bankOffsetY`
  （`ChooserInBankPacketDrawY`；与 bank/空槽 silhouette 同一 `by+bankOffsetY`）。修复前 restored InBank
  seed.Y=8 但不加 bankOffsetY：Continue prompt 时 bank 在 −87（离屏）卡却停 y=8 空中；Continue 后 bank
  25 tick 滑入（−87→0）卡也不跟随。现在 age0 drawY=−79，逐帧与 bank 同 Y，Interactive 时 8。
- **真实流程/探针（R108ChooserPanelProbe/R108ChooserPanelHarness）**：StartupTransition.RequestBattle
  →交互选卡→真实点击 3 张（PEASHOOTER/SUNFLOWER/CHERRY_BOMB）→真实点右上 Menu→暂停 MAIN MENU→
  LEAVE GAME YES 存盘→真 MainMenu→RequestBattle→Continue Game?→真实点继续→逐帧采样 slide-in→
  Let's Rock→Battle。运行 16:9 1280x720 **59/0**、16:9 1920x1080 **59/0**、4:3 800x600 **58/0**；
  证据/CSV/日志在 work/r108-chooser-panel/{shots,out,runs}。
- **回归（r108）**：R107WideMotionProbe --case=chooser 20/20（1280、1920、4:3，4:3 tooltip 首跑
  1 次旧有时序 flake 后复跑 20/0）；R102WidescreenProbe 全 14 runs 252/0；SeedChooserR40Probe 5 case
  103/0；Core 1202/0；golden 30/0；LevelScene --selftest --level=1-1 239/0；build 0 errors。

## 5d. r108：拖拽策略（默认禁拖，仅暂停/菜单可拖）

> 用户反馈图鉴、字条等悬浮窗可以拖动；原版大概只有暂停与菜单可拖，Options 弹窗可拖。r108 把策略翻回默认禁拖。

- **默认关的显式 opt-in**：`DialogDrag.Enabled` 默认 false（`Target=Default`）；禁用实例 `Begin` 返回 false、`Move` 返回 false、Offset 恒 0。`DialogDragPolicy.Allows(target)` 白名单只有三项：
  `MenuOptions`（主菜单 `OptionsOverlay`，原版墓碑/石 Options 面板）、`PauseOptions`（关卡 ESC 暂停 Options）、`GamePaused`（GAME PAUSED）。
  三个宿主用 `new DialogDrag(DialogDragTarget.X)` 显式 opt-in；r107 的 `VisibleSpan`（4:3 `(0,0,800,600)` / 16:9 `(-133,0,1066,600)`）、8px overhang、拖后按钮命中原样保留。
- **禁拖（移除 `_dialogDrag` 字段、offset API 及全部 transform/offset 写法）**：`HelpNoteOverlay`、`AlmanacOverlay`（含 r107 `_layerWideBack` 的偏移；仍画固定 1066 宽原版切片）、`ProfileDialogOverlay`、`StoreScreenOverlay`（`_screenDrag` 整屏 + modal `_dialogDrag`）、LevelScene 的 Restart? / Leave Game? 确认、Continue Game? 及其内层 Restart 确认、GameOverDialog（TRY AGAIN 回固定 rect；MAIN MENU 仍贴右屏边）、Dave upsell。选卡 / MoreSettings 页面原本就没有 DialogDrag。
- **命中不坏**：`_HasPoint`（HelpNote / Options / Almanac / Profile 的 VisibleSpan；Store 恒 true）保留，禁拖项仍作为 modal 吃整屏点击；按钮 / 关闭 / 切页 / 选植物 / 选僵尸 / 店铺翻页 / 购买 modal 等都在固定坐标按原有 MouseUp / press 逻辑工作。
- **探针**：`R107WideOverlaysProbe --case=widepolicy`（新增，16:9 1280x720 与 1920x1080：Profile、Store 整屏+modal、Restart? / Leave Game? / Continue / 内层 Restart 确认禁拖，验状态 + 对话框静态 ROI 像素；拖后固定坐标按钮仍命中）；R87Menu / R87Level 改为 r108 期望（Options、暂停 Options、GAME PAUSED 仍可拖，其余禁拖并验证点击）；R102WidescreenProbe 未改（Options / 暂停 Options 拖拽断言仍成立并绿）。
- **回归（work/r108-drag-policy）**：Core 1202/0、golden 30/0、selftest 239/0、R102 252/0、R107 20-run 全部 0 fail、R87Menu 90/0、R87Level 57/0、R67Almanac 147/0、R67Dave 215/0、R67Shop 89/0、validate-levels exit0。


## 6. 坐标 / 回归 / 边界（r106）

- O=133（visible=1066x600）；屏幕 = 内容局部 + (133,0)。关卡 HUD 贴边与 800 模态原布局未改；断肢修复（§7）保留。
- 宽素材只用于主菜单 Selector；其它全部原版资源/原版 800 图运行时派生；不覆盖 startup_slice 原版，不增假侧栏/HUD。
- 回归（最终见 work/r106-widescreen/REPORT.md、regression_summary.txt）：R102WidescreenProbe 全部 cases 0 fail；
  R87Menu 88/0、R87Level 62/0、R67Almanac 147/0、R67Dave 215/0、R67Shop 89/0；R105LimbCoords --case=all 宽 51/0、4:3 51/0；
  Core 1195/0；golden 30/0；validate-levels exit0 LEVELS OK；LevelSelftest 239/0；build 0 errors。
- 边界：只真窗验 4:3 800x600、16:9 1280x720/1920x1080；16:10/21:9/竖窗走 r104 fallback 公式，不读主菜单宽图。
  更多设置 16:9 9-slice 只针对原版 Challenge 800x600；缺失该图时仍 1:1 回退原图，不拿其它宽图替代。

---

历史：r101 审计 `work/r101-widescreen-audit/REPORT.md`；r102 最小版 `work/r102-widescreen/REPORT.md`；
r104 返工 `work/r104-widescreen/REPORT.md`；r105 宽屏 UI `work/r105-widescreen-ui/REPORT.md`；
r106 返修 `work/r106-widescreen/REPORT.md`。

## 7. 任务层粒子 / 掉落坐标（r105 断肢修复，r106 保留）

- **舞台 content world** = Actor 图层的本地坐标（`Actor.State.X/Y`、`Actor.Position`、`LimbParticleState.X/Y`、`LimbParticleNode.Position` 同一空间）。它不含宽屏 LevelScene 根在屏幕上的居中偏移 `(O,0)`。
- 断肢 / 头盔 / 盾掉落（`ZombieActor.SpawnLimbParticle`、`Actor.SpawnArmorDropParticle`）：死亡时 reanim track centre 用 `Actor.SpritePointToStageWorld(local)` 从 Sprite 局部空间换算到父图层（舞台 world），再写 `node.Position = world`。不要用 `Sprite.ToGlobal()` 的 viewport-global 值喂 `LimbParticleState` 或写 `node.GlobalPosition`：16:9 第一次 100 Hz step 后 `ApplyTransform` 会把根偏移 133 再加一次（粒子 +133px）。`LimbParticleNode` 只做 `Position = state.X/Y`（父图层局部）。
- 同空间审计（r105 均无屏幕边距换算）：`ParticleEffectNode` / `ParticleStateLayer` / `ProjectileParticleLayer` / `AshCorpseNode` / `GroundShadowRowLayer` / `SunSprite` / `CoinSprite` 坐标均为 stage world（`_entityLayer` / `_entityRoot` 局部；EntityRoot 的相机/板移只在父级）；`DrawAward` 在 LevelScene 本地 content 坐标。`SunCollectTarget` / `CoinCollectTarget` 为 content 坐标（16:9 = 45−O / 39−O），屏幕位置正好是贴左的 HUD 计数器；只有 UI 绘制/命中用 `WsOffsetX`。`LevelRuntime` 的 800−50 等是原版棋盘 content 边界，不是窗口宽度。

## 8. r107 高清模式与 16:9 的优先级

- 更多设置新增第 2 行 `hdTextures`（HD Textures / 高清模式，rect (471,296,46,45)，默认 OFF，持久化 `video/hd_textures`）；
  16:9 行、Back、原 Options 四项都不动。`MoreSettingsPage.SettingRowCount == 2`。
- **优先级：16:9 专属宽图 > locale 覆盖 > HD 镜像 > 原版**。16:9 主菜单三张宽图（1066×600 / 609×680 / 863×560）
  在 `WidescreenArt.TryBuildWideSelector` 最后强制覆盖三个符号，HD 永远不能替换它们；宽 variant 的其它非专属符号
  仍来自（HD 的）原定义。宽屏 9-slice / Almanac 柔化等运行时派生的 16:9 画面自然用 HD 的同一张原版 800 图作为输入。
- HD 只换贴图来源：不改 `WidescreenLayout`、坐标、裁切、9-slice、相机/舞台或 r106 的所有宽屏逻辑。
  主菜单 HD 切换在 Back 时重建资产；关卡内当前关保持快照，重进生效。详见 [HD_TEXTURES.md](HD_TEXTURES.md)。

## 9. r108：Title 专属 16:9 宽图 + Full Screen 退出恢复客户区

### 9.1 Title 宽图（用户“开始界面16:9两侧模糊延展”）

- 原版 Title 是纯 800x600 插画，无法 9-slice；用户提供的宽屏包里有已审计的 `images/titlescreen.jpg` 1066x600（r105 §4：按16:9重排的整幅插画，不是+133拼边/放大）。它只复制到 gitignored 的 `assets_local/generated/widescreen_16x9/title/titlescreen.jpg`（sha256 C2C1F47CE61CC6B3ACAC66CEFD9B4F041B40069CFED55D5B9343791DCF177A94，151623 bytes），不改 `startup_slice`、不提交、不默认导出。
- `WidescreenArt.TitleWideKind="pack_titlescreen_1066x600"`、`TitleBackground()` 读取 `title/titlescreen.jpg` 并校验 1066x600（使用 `Load()` 静态缓存，缺文件/尺寸不对返回 null 并 NoteOnce）。其它页面的宽图 loader 仍不存在（R102 白名单只允许 `main_menu/` 3 图 + `title/` 1 图）。
- `TitleScreen._Ready` 的 `AttachContentRoot(this, allowOverflow:true)`：16:9 根 800x600@(133,0) 且不 clip；4:3 根@(0,0) 仍 clip 800x600。`_Draw` 在 `WidescreenArt.IsActive(this)`（ON + 真实 1066x600）且宽图存在时用 `DrawTextureRect(wide, Rect2(Origin1066=(-133,0),1066,600))` 画满整窗；否则原 800x600 `_titleBackground` 1:1。logo `(50,TitleLogoY,700,116)`、加载 dirt `(239,grassY+18,321,53)`、grass/进度条 `(239,grassY,314,33)`、SodRoll、文字中心 `(239+157,StartButtonY+27)` 等原坐标和动效全部未改。
- `_Process → UpdateWidescreenBackdrop`：Title 宽图 active 时 `WidescreenBackdrop.SetBlack()`（清掉 r104 blur texture/source/feather，整窗由宽插画覆盖）；4:3/non-16:9/宽图缺失 → `SetBlurredExtension(_titleBackground)` 原 r104 blur/feather。`TitleScreen.BackgroundKind` 供探针/日志判断。
- 证据：`work/r108-title-fullscreen/shots/title_wide_1280x720.png`、`title_wide_1920x1080.png`（两侧是清晰原生插画，无模糊/接缝；logo/加载条居中）、`title_4x3_800x600.png`（原版800）、`title_wide_missing_art_fallback_1280x720.png`（宽图缺失仍模糊扩展）、`title_savedfull_start_wide_2560x1440.png` / `title_after_fullscreen_exit_wide_1280x720.png`。探针像素：1280 raw 与宽插画两侧条 meanAbsDiffRGB 1.63/255（1920 为 0.93），旧 fallback 远离阈值。

### 9.2 Full Screen 进入/退出客户区（用户两条全屏反馈）

- **根因（基线复现）**：`DisplayServer.WindowSetMode(Fullscreen/Windowed)` 是唯一路径，退出时完全依赖 Godot 恢复进入前记录的窗口客户区。若以已保存的 `video/fullscreen=true, widescreen16x9=true` 启动，初始窗口是 project.godot 的 800x600 → Godot 记录 800x600 → 退出全屏还原 800x600；内容缩放 Expand 在 visible 800x600 下不产生 16:9 逻辑视口（`WidescreenArt.IsActive=false`），于是窗口变成4:3、原版素材+blur重新出现。若窗口 16:9 的客户区被引擎/系统恢复成非16:9（用户截图约1018宽，内容根居中仅800版图+模糊侧带），同样 `IsWideViewport=false`。基线真窗实测：wide+full 启动〔800x600〕→ 全屏 2560x1440/visible 1066x600 → 关闭全屏 = 800x600/visible 800x600；wide窗口1280x720 路径则能回1280x720但未防非16:9还原。
- **修**：`WidescreenLayout.SetFullscreen(bool enabled, string source)` 统一入口：进入前记录日志（真实窗口状态）；退出时先 `WindowSetMode(Windowed)` 后立刻读取引擎恢复的客户区 `DisplayServer.WindowGetSize()`，同步重设 `ContentScaleMode=CanvasItems / Stretch=Fractional / Size=800x600 / Aspect=settings?Expand:Keep`。若 16:9 ON：已是16:9（`IsWidescreenWindowSize`：|w/h-16/9|<=0.02，如1280x720/1920x1080）则保留；否则 `WindowSetSize(PreferredWidescreenWindowSize())` = 1280x720（`ScreenGetUsableRect` 不足时按可用宽/高等比缩小）。4:3 OFF：不改引擎恢复的窗口（原版800x600）。调用方：`MenuSettings.ApplySavedFullScreen`（source=startup-saved）、`OptionsOverlay.ApplyFullScreen`（menu-options）、`LevelScene.ApplyFullscreenSetting`（level-pause-options）。保存/读取仍由原 `MenuSettings.FullScreen` + `MenuSettings.Save` 处理，`wide=true` 不会被全屏开关改写。
- **重算宽状态**：无场景重载、无缓存替换逻辑——同步改窗口后 root viewport 触发 `SizeChanged` → `WidescreenRootBinder.Relayout`（根@133、size800x600、clip=false）→ `WidescreenBackdrop._Process` 检查 visible 重绘并保持 wide 时黑底/无 blur → `SelectorMenuScreen.ApplySelectorArtModeIfNeeded` 保持/切回 wide variant → `TitleScreen` 每帧宽图分支 → `LevelScene` 的 `WsOffsetX/SyncHudCollectTargets` 按新 visible 重算（SunCollectTarget=-88,CoinCollectTarget=-94）、`WidescreenArt.IsActive` 重新 true。`MoreSettingsPage` 注册 SizeChanged→QueueRedraw。
- **真窗证据（2560x1440 桌面；OS GetClientRect/GetWindowRect 独立量测）**：
  - 窗口16:9（1280x720 client，OS outer 1296x759）→ 检查/Options 实际点击 Full Screen → Fullscreen 2560x1440（OS client 2560x1442 覆盖整屏，outer=client 无标题栏）→ 再点 → Windowed：DisplayServer/Window.Size/OS client 全 1280x720，outer 1296x759（标题栏39px 在16:9客户区外），visible 1066x600 Expand，根133，SelectorArtIsWide=true，backdrop black/no blur，cfg fullscreen=false+widescreen16x9=true。见 `shots/menu_wide_*`、`menu_savedfull_*`。
  - 以 16:9+全屏 启动（cfg fullscreen=true, wide=true, 初始800x600）→ 真全屏 visible1066x600，wide selector/title 正常；实际点击 Full Screen 退出 → 引擎恢复800x600，被规范为1280x720：OS client 1280x720/outer1296x759，visible1066x600 Expand，root133，wide selector active（无旧4:3材质），cfg 持久化 fullscreen=false+widescreen16x9=true。
  - 关卡 1-1 16:9 1280x720 → 暂停 Options 实际点击 Full Screen 进/出：退出后 Windowed 1280x720，paused 保持，root133，SunCollectTarget=-88/CoinCollectTarget=-94，宽舞台/宽HUD/菜单仍在（`shots/level_*`）。
  - 4:3 对照：OFF+800x600 进全屏（2560x1440 Keep → 逻辑仍800x600，原版素材居中、两侧黑柱）再退出 → 800x600 Windowed（OS client 800x600/outer816x639），visible800x600 Keep，根0，SelectorArtIsWide=false，loaded=0；OFF+全屏启动退出亦为800x600。见 `shots/menu43_*`。
- **回归/探针**：`src/Dev/R108TitleFullscreenProbe.cs/.tscn`（真实窗口/像素/OS窗口 API）；r108 10-case matrix 全通过见 REPORT.md。`R102WidescreenProbe.R105.cs` 白名单/反射断言更新为 3 主菜单+Title 1 图，其它原断言未放松；R102 全14、R107四套、R87/R67、R105Limb、Core1202、golden30、selftest239 见 REPORT.md 回归表。
