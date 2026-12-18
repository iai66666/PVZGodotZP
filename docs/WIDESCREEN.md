# 宽屏与多比例布局（r106 现状）

> r106（2026-12-18）：返修 r105 宽屏 UI。用户反馈：更多设置不是可拖动弹窗；16:9 更多设置必须有 4:3 的
> 两层框（外层标题 stone bar + 下方内容面板）；16:9 专属素材只留主菜单原生宽 Selector 图，其它页面全部
> 回退/改用原版资源；更多设置入口移入主菜单 Options 与暂停 Options 内，外观复刻暂停菜单的
> “重新开始/主菜单”原版石三切片按钮。当前行为以本文件与 work/r106-widescreen/REPORT.md 为准。

## 0. 模式与设置入口

| 设置 (\`video/widescreen16x9\`) | Godot stretch | 逻辑可见区 | 800x600 内容根 |
| --- | --- | --- | --- |
| 默认 \`false\`（4:3） | \`canvas_items\` + \`keep\` + \`fractional\` | 800x600 | 原点 (0,0)，ClipContents=true；不读取任何宽屏素材 |
| \`true\`（16:9 扩展） | \`canvas_items\` + \`expand\` + \`fractional\` | 16:9 窗口 = 1066x600（居中偏移 133,0） | 仍 800x600@(133,0)，不缩放/不重排；菜单根允许溢出以显示原生宽画 |

1280x720 = 1.2× 缩放；1920x1080 = 1.8×。完整逻辑画幅在 4:3 下仍是 800x600。
“16:9 屏幕”开关只在 **更多设置** 常规页面（从 Options 内的“更多设置”进入）：立即
\`WidescreenLayout.ApplyDisplayMode\` 并写回 \`user://menu_settings.cfg\` 的 \`video/widescreen16x9\`；
4:3 窗口点 ON 仍自动把客户区扩到 1280x720，ON→OFF 窗口保持不变。主菜单 Options 与关卡暂停自绘 Options
都只有原 4 项（Music/Sound FX 滑条、3D Acceleration、Full Screen）以及各自原有的 OK / 重新开始 / 主菜单 /
返回游戏；16:9 第 5 行已不存在，Options 本身仍是原来的原版可拖动对话框（r87 语义保留）。

## 1. 本地宽屏素材层（白名单只剩主菜单 3 图）

- 目录 \`assets_local/generated/widescreen_16x9/\` 现在 **只保留** \`main_menu/\`：
  - \`selectorscreen_bg.png\`（1066x600，原生宽天空）
  - \`selectorscreen_bg_left.png\`（609x680）
  - \`selectorscreen_bg_right.png\`（863x560）
  以及目录内说明 README.md / Godot 生成的 .import。r105 的 \`almanac/\`、\`award/\`、\`level/\`、
  \`shared_page/\`、\`title/\`、\`data/selector_wide_delta.json\` 已从本地宽屏目录删除；\`startup_slice\` 原版
  资产与 4:3 / 16:9 原版图没有删除或覆盖。目录仍 gitignored，不进 patch / git / 默认导出。
- \`src/UI/WidescreenArt.cs\` 是唯一读取该目录的入口：只提供 \`MainMenuSky/MainMenuLeft/MainMenuRight\` 三个 loader
  （期望尺寸校验，缺失返回 null）与主菜单 S1 变体构建；不再存在 Almanac/Title/Award/SharedPage/Level 的宽图 API。
  启用条件仍是 \`MenuSettings.Widescreen16x9 && 逻辑可见区为 1066x600（16:9）\`；4:3 / 非 16:9 不读宽图（4:3 启动
  \`loaded=0\`），缺失宽图回退 r104 fallback。
- 许可边界：宽屏包的 PopCap EULA / 作者无授权条款只适用于这 3 张主菜单本地文件：不提交 git、不默认进 release。

## 2. 主菜单：S1 宽 SelectorScreen 变体（保留 r105）

- \`WidescreenArt.TryBuildWideSelector(original)\` 从当前实际使用的（本地化）SelectorScreen 定义构建内存变体，原定义不变：
  保留原 **20 fps / 706 timeline frames / 48 tracks / 13 anims**（不采用重编包 12fps）。
- 只改两条背景轨，其余 46 条保持原 instance / keyframe / 原按钮文字 / localize 纹理：
  - \`SelectorScreen_BG\`：所有帧 x=-133，sx=1，sy=1（原生 1066x600 宽 sky）；
  - \`SelectorScreen_BG_Left\`：所有帧 x=-133（宽左层 609 宽）；
  - 仅替换 3 个 symbol（BG / BG_Left / BG_Right）；\`BG_Center\` 仍原版 720x350。
- 绘制顺序保持 reanim z：sky → clouds → BG_Center → BG_Left → BG_Right → 按钮/花/木牌。\`BuildSky\` 宽路径原生
  rect content-local (-133,0)、1066x600（不是 800x600 StretchMode.Scale）。根仍 800x600@(133,0)，
  \`AttachContentRoot(this, allowOverflow:true)\`，宽屏 ClipContents=false；\`_HasPoint\` 覆盖整个 visible span。
- 宽变体激活时 \`WidescreenBackdrop\` 为黑、无 blur/feather；缺失或非 16:9 时走 r104 fallback（合成顺序 Center→Left→Right）。
- 动态切换：Sign/Idle 阶段检测设置，重建 sky/clouds/background/foreground/grass/flowers 到 anim_sign 静止姿态，保留打开
  的常规 MoreSettingsPage 在树顶；不重载场景。4:3 时恢复原 800 selector、clip 与 r104 backend 状态。
- 主菜单其它入口 Almanac/Store/Options/Help/Profile/Quit/Adventure 的坐标/命中/素材不变；**菜单上不再有独立的
  More Settings 按钮**（旧的 MoreSettingsButton.cs / 独立节点 / 4:3 SeedChooser 绿材质 / 16:9 右带按钮全部删除）。

## 3. “更多设置”入口（Options 内原版石按钮）与普通页面

### 3.1 入口按钮（r106 新位置/新造型）

- 新增共享绘制 helper \`src/UI/Menus/StoneButtonArt.cs\`：功能与原 \`LevelScene.DrawStoneButton\` 相同——原版
  \`button_left/middle/right.png\`（36/46/35 x46）三切片、按下 \`button_down_*\` 右移 1px，CN \`cn19\` 原石按钮绿色
  (0,214,0)/(hover 0,255,0) + (-2,-1) 黑影，EN \`DwarvenTodcraft18GreenInset\`/\`BrightGreenInset\`，基线公式不变。
  \`LevelScene.DrawStoneButton\` 现在也调用它，因此入口按钮与暂停菜单“重新开始/主菜单”完全同一尺寸/比例/材质/字色。
- **主菜单 Options（OptionsOverlay，自绘原版面板 188,51,423x498）**：按钮 rect \`(295,378,209,46)\`，在 4 项与
  OK 原石底条 (218,432,360x100) 之间、紧贴底条上方（底 424，留 8px），不挡滑条/4 个勾选项/标题拖动/OK。
  普通/按下随原 Options 的 DialogDrag offset 一起绘制和命中；点下释放于按钮内才触发，不开始拖拽。
- **关卡暂停 Options（LevelScene 自绘）**：\`PauseRestartRect=(295,303,209,46)\`、\`PauseMainMenuRect=(295,342,209,46)\`、
  \`PauseMoreSettingsRect=(295,381,209,46)\`，三枚完全相同的 209x46 原石按钮紧贴成列，紧邻原版“重新开始/主菜单”
  并将其整体上移让位；原 4 行 (到 y302) 与返回游戏 (218,432,360x100) 坐标不变，不挡任何行/返回/重开/主菜单。
  \`LevelScene.Dialogs.cs\` 的拖拽起点排除表已包含新 rect；原暂停对话框 DialogDrag 保留（拖标题移动后按钮仍按 offset 命中）。
- 两处 Options 的按钮文字为 “更多设置”（CN）/ “More Settings”（EN），由原 bitmap 字体绘制；都通过各自 host 的回调
  关闭 Options 并进入普通 MoreSettingsPage，不重载场景。

### 3.2 页面 \`MoreSettingsPage\`（原 MoreSettingsOverlay 已删除）

- 文件 \`src/UI/Menus/MoreSettingsPage.cs\`，名字/类型均为 Page，不再是 Overlay 弹窗：**无 DialogDrag、无 offset、
  无 \`_dialogDrag\`；\`DialogDragOffset/DialogDragging\` API 不存在**。空白/标题/纸面按下滑动不移动页面或根；
  \`Position=(0,0)\` content-local 在整个生命周期不变，Size 800x600，全窗点击由 \`_HasPoint\` + \`_GuiInput\` 消费。
- **4:3（OFF）**：1:1 画原版 800x600 \`images/Challenge_Background.jpg\`（来自用户 EN 原包的 \`startup_slice/images\`；
  缺失最后回退 Almanac_IndexBack.jpg）。原图本身含外边框、顶部 stone 标题条、下方纸面板，不裁不缩。
- **16:9（ON + 真实 1066x600）**：仍只使用**同一张原版 800x600 Challenge_Background.jpg**，运行时做水平 9-slice：
  左右各 180px 原图 cap 1:1（保留原边框圆角、标题条两端碎石、纸边），中间原 440px 带横向拉至 706px；
  三段 rect: x=0/180/886 宽 180/706/180，居中映射 orig x400 → wide x533（=屏幕640@1280）。原图的外框线、
  顶部标题条、下方纸内容面板的“两层框”结构横跨整个 1066x600；标题(400,60)、行 checkbox(471,241,46x45)、
  返回石钮 (218,432,360x100) 仍为原 800 内容坐标，居中根 @133。完全不读取 widescreen_16x9 的 challenge/shared_page 图，
  没有新宽图/假面板/程序绘制假边框；4:3 原样。
- 页面元素不变：原字体标题“更多设置/More Settings”；数据化一行 id=widescreen16x9，原版 options_checkbox0/1.png 42x39
  (同一 46x45 命中 rect)；CN 标签“16:9 屏幕”/EN “16:9 Widescreen”；原版 options_backtogamebutton0/2.png 360x100
  +原绿色“返回/Back”字。press 即切换：\`MenuSettings.Widescreen16x9 = !\` → Save → \`MenuAudio.PlayClick\` →
  \`WidescreenLayout.ApplyDisplayMode(..., resizeWindow:true)\`，同页不重载；根立刻 4:3(0,0)↔16:9(133,0)，页面背景
  立刻 original_800 ↔ original_challenge_9slice_1066，checkbox/Back 按 root offset+local 命中；Esc / Back 关闭页面，
  **返回原 Options**（主菜单回新 Options 弹窗、暂停回原暂停 Options 并保持暂停/原拖动 offset）；主菜单的宽 Selector
  在同一次切换中重建，关闭页面后不再有独立入口。
- 主菜单 Host \`SelectorMenuScreen\`、暂停 Host \`LevelScene\` 使用同一 Page 类；旧 \`MoreSettingsButton\` 独立节点与 \`MoreSettingsOverlay\`
  类型已删除；\`MainMenuScreen\`/\`OptionsMenuScreen\` 旧宿主的 Options 回调也接到同一 Page。

## 4. 图鉴（主菜单 + in-level）16:9：原版 800x600 居中 + 原图柔化侧光

- r105 的宽补丁 \`almanac_indexback/almanac_plantback/almanac_zombieback.png\` 已删除，不再读取；\`WidescreenArt.AlmanacBackground\` 不存在。
- \`AlmanacOverlay\` 的 \`_layerBack\` 在 **所有比例** 都照常画原版 800x600 的 \`Almanac_IndexBack.jpg / Almanac_PlantBack.jpg /
  Almanac_ZombieBack.jpg\` 1:1（DrawIndexBack/DrawPlantsBack/DrawZombiesBack 不再有 skip 分支）。内容根仍 800x600@133：
  标题/网格文字/卡片/按钮/命中 rect 完全按原坐标，没有缩放、重排或新 UI；4:3 完全原样。
- 16:9（设置 ON + 真实 1066x600）只在最底层多一个 \`_layerAmbient\`（AlmanacDrawLayer，Name=AlmanacAmbient，1066x600，
  content-local Position(-133,0) → screen 0,0，始终位于原 back/live/front 层之下）：用 runtime Image 把**当前页同一张
  原版 800x600 位图**先 Bilinear 缩到 40x30 再 Cubic 放大到 1066x600，得到极柔和的同色调侧光并压暗 38%（只填两侧
  133px 边带；中间被原版 800 原图覆盖）。无新增图片文件、无补丁素材、无假面板。缓存 \`_ambientCache\` 按页。
- 原 \`_layerBack\` 在宽屏仍与原 live/front 一起按原 DialogDrag offset 移动（\`ApplyDialogDragOffset\`）；\`_layerAmbient\`
  同时以 \`_ambientBase + offset\` 跟随。\`_Process\`/\`QueueRedrawAll\` 调 \`UpdateAmbientBackdrop\`，4:3/非16:9 隐藏 ambient。
  主菜单（SelectorMenuScreen.Almanac）与 in-level（LevelScene.Almanac/AlmanacLauncher）同一 AlmanacOverlay，均自动适用。

## 5. Title / Award / 关卡背景（回退原版资源）

- **Title**：\`TitleScreen.cs\` 回退到 r104 原版 800x600 \`titlescreen.jpg\` + 原黑底/blur/feather WidescreenBackdrop。
  \`allowOverflow:true\`、widescreen title 分支全删；不再读取 title/titlescreen.jpg 宽补丁图（目录已删）。
- **Award**：\`DrawAwardWideBackdrop\` 回退为 r104 的无返回值原版 800x600 \`AwardScreen_Back.jpg\` 居中 + 同图模糊/边列两侧延展；
  标题/种子包/文字/按钮坐标不变。note 页分支未改。宽 awardscreen_back.png 不再存在/读取。
- **关卡舞台背景**：\`LevelScene.Widescreen.cs\` 回退 r104：原 1400px 的 background1/1unsodded/2 等按原 \`offsetX\` 绘制；
  \`StageBackdrop()\`/1666 宽图映射/1666 offsetX-133 逻辑全部移除。StageCameraX 恢复窗口覆盖 clamp：1280x720 intro
  camera -220→-87、380→247；StageShiftFor(220) 在 Battle 为 220-half=87，在右端 intro 状态可到 220；runtime.CameraX/
  BoardShiftX/JSON 不变。无宽图依赖。
- 其它 Store/Intro10/Zen/Scenery 不变（原 800 / r104 方式）。

## 6. 坐标 / 回归 / 边界（r106）

- O=133（visible=1066x600）；屏幕 = 内容局部 + (133,0)。关卡 HUD 贴边与 800 模态原布局未改；断肢修复（§7）保留。
- 宽素材只用于主菜单 Selector；其它全部原版资源/原版 800 图运行时派生；不覆盖 startup_slice 原版，不增假侧栏/HUD。
- 回归（最终见 work/r106-widescreen/REPORT.md、regression_summary.txt）：R102WidescreenProbe 全部 cases 0 fail；
  R87Menu 88/0、R87Level 62/0、R67Almanac 147/0、R67Dave 215/0、R67Shop 89/0；R105LimbCoords --case=all 宽 51/0、4:3 51/0；
  Core 1195/0；golden 30/0；validate-levels exit0 LEVELS OK；LevelSelftest 239/0；build 0 errors。
- 边界：只真窗验 4:3 800x600、16:9 1280x720/1920x1080；16:10/21:9/竖窗走 r104 fallback 公式，不读主菜单宽图。
  更多设置 16:9 9-slice 只针对原版 Challenge 800x600；缺失该图时仍 1:1 回退原图，不拿其它宽图替代。

---

历史：r101 审计 \`work/r101-widescreen-audit/REPORT.md\`；r102 最小版 \`work/r102-widescreen/REPORT.md\`；
r104 返工 \`work/r104-widescreen/REPORT.md\`；r105 宽屏 UI \`work/r105-widescreen-ui/REPORT.md\`；
r106 返修 \`work/r106-widescreen/REPORT.md\`。

## 7. 任务层粒子 / 掉落坐标（r105 断肢修复，r106 保留）

- **舞台 content world** = Actor 图层的本地坐标（\`Actor.State.X/Y\`、\`Actor.Position\`、\`LimbParticleState.X/Y\`、\`LimbParticleNode.Position\` 同一空间）。它不含宽屏 LevelScene 根在屏幕上的居中偏移 \`(O,0)\`。
- 断肢 / 头盔 / 盾掉落（\`ZombieActor.SpawnLimbParticle\`、\`Actor.SpawnArmorDropParticle\`）：死亡时 reanim track centre 用 \`Actor.SpritePointToStageWorld(local)\` 从 Sprite 局部空间换算到父图层（舞台 world），再写 \`node.Position = world\`。不要用 \`Sprite.ToGlobal()\` 的 viewport-global 值喂 \`LimbParticleState\` 或写 \`node.GlobalPosition\`：16:9 第一次 100 Hz step 后 \`ApplyTransform\` 会把根偏移 133 再加一次（粒子 +133px）。\`LimbParticleNode\` 只做 \`Position = state.X/Y\`（父图层局部）。
- 同空间审计（r105 均无屏幕边距换算）：\`ParticleEffectNode\` / \`ParticleStateLayer\` / \`ProjectileParticleLayer\` / \`AshCorpseNode\` / \`GroundShadowRowLayer\` / \`SunSprite\` / \`CoinSprite\` 坐标均为 stage world（\`_entityLayer\` / \`_entityRoot\` 局部；EntityRoot 的相机/板移只在父级）；\`DrawAward\` 在 LevelScene 本地 content 坐标。\`SunCollectTarget\` / \`CoinCollectTarget\` 为 content 坐标（16:9 = 45−O / 39−O），屏幕位置正好是贴左的 HUD 计数器；只有 UI 绘制/命中用 \`WsOffsetX\`。\`LevelRuntime\` 的 800−50 等是原版棋盘 content 边界，不是窗口宽度。
