# 宽屏与多比例布局（r107 现状）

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

## 1. 本地宽屏素材层（白名单只剩主菜单 3 图）

- 目录 `assets_local/generated/widescreen_16x9/` 现在 **只保留** `main_menu/`：
  - `selectorscreen_bg.png`（1066x600，原生宽天空）
  - `selectorscreen_bg_left.png`（609x680）
  - `selectorscreen_bg_right.png`（863x560）
  以及目录内说明 README.md / Godot 生成的 .import。r105 的 `almanac/`、`award/`、`level/`、
  `shared_page/`、`title/`、`data/selector_wide_delta.json` 已从本地宽屏目录删除；`startup_slice` 原版
  资产与 4:3 / 16:9 原版图没有删除或覆盖。目录仍 gitignored，不进 patch / git / 默认导出。
- `src/UI/WidescreenArt.cs` 是唯一读取该目录的入口：只提供 `MainMenuSky/MainMenuLeft/MainMenuRight` 三个 loader
  （期望尺寸校验，缺失返回 null）与主菜单 S1 变体构建；不再存在 Almanac/Title/Award/SharedPage/Level 的宽图 API。
  启用条件仍是 `MenuSettings.Widescreen16x9 && 逻辑可见区为 1066x600（16:9）`；4:3 / 非 16:9 不读宽图（4:3 启动
  `loaded=0`），缺失宽图回退 r104 fallback。
- 许可边界：宽屏包的 PopCap EULA / 作者无授权条款只适用于这 3 张主菜单本地文件：不提交 git、不默认进 release。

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

## 5. Title / Award / 关卡背景（回退原版资源）

- **Title**：\`TitleScreen.cs\` 回退到 r104 原版 800x600 \`titlescreen.jpg\` + 原黑底/blur/feather WidescreenBackdrop。
  \`allowOverflow:true\`、widescreen title 分支全删；不再读取 title/titlescreen.jpg 宽补丁图（目录已删）。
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
- **r107 选卡 bank 左贴屏边**：`LevelScene.SeedChooser.cs` 的 `ChooserBankShiftX = WsOffsetX`。16:9 下 `DrawChooserSeedBank`（原 SeedBank/太阳数字）、空槽 silhouette、已选 InBank card、`ChooserPickSeed` 的飞行 EndX、`ChooserCancelSeed` 的 back-shift EndX、`RestoreChooserSelection` 的落槽 X、`ChooserSeedBankRect` 命中、tooltip 边界与种子 tooltip x clamp 全部按 content x −O 计算（1280/1920：O=133，slot0 = 85−133=−48 → 屏幕 85；bank 背景 content −133.. → 屏幕 0 起）。确认 Let's Rock 后 HUD 的 `DrawSetTransform(-O)` + `bankX=SeedBankOffsetX(0→10)` 以同一坐标无缝接手：card0 屏幕 x 85→95，逐帧最大步长 0.315px(60fps)，无 133px 跳变。网格/面板/Start/Menu/Almanac/Imitater 仍居中；4:3 O=0 完全原坐标。选卡中若经暂停 Options 切 4:3↔16:9，`SyncChooserBankAnchor` 会 land 飞行并重新锚定已选槽。`ChooserSelection` 仍只存 seed id 列表，存档字段不受影响。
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
