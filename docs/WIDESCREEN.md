# 宽屏与多比例布局（r105 现状）

> r105（2026-12-18）：在 r104 宽屏返工之上，接入用户本地提供的 16:9 宽屏补丁素材（仅本地、gitignored），
> 新增“更多设置”页并把 16:9 选项迁移过去。当前行为以本文件、`docs/CURRENT_CAPABILITIES.md` 与
> `work/r105-widescreen-ui/REPORT.md` 为准；r104 的宽舞台/贴边 HUD 方案保留。

## 0. 模式与设置入口

| 设置 (`video/widescreen16x9`) | Godot stretch | 逻辑可见区 | 800x600 内容根 |
| --- | --- | --- | --- |
| 默认 `false`（4:3） | `canvas_items` + `keep` + `fractional` | 800x600 | 原点 (0,0)，ClipContents=true；不读取任何宽屏素材 |
| `true`（16:9 扩展） | `canvas_items` + `expand` + `fractional` | 16:9 窗口 = 1066x600（居中偏移 133,0） | 仍 800x600@(133,0)，不缩放/不重排；菜单根允许溢出以显示原生宽画 |

1280x720 = 1.2× 缩放；1920x1080 = 1.8×。完整逻辑画幅在 4:3 下仍是 800x600。
“16:9 屏幕”开关现在只位于主菜单右下/宽屏右边带的 **更多设置** 页面：立即 `ApplyDisplayMode` 并写回
`user://menu_settings.cfg` 的 `video/widescreen16x9`；4:3 窗口点 ON 仍自动把客户区扩到 1280x720，ON→OFF
窗口保持不变。主菜单 OptionsOverlay 与关卡暂停自绘 Options 都只剩原 4 项（3D Acceleration、Full Screen、
Music/Sound FX 及其 OK/返回/重开/主菜单按钮），16:9 行不再绘制也不再响应。3D Acceleration 默认 true，行为未变。

## 1. 本地宽屏素材层（可选，仅 16:9 且设置 ON 时读取）

- 独立白名单目录：`assets_local/generated/widescreen_16x9/`（在 `assets_local/*` 的 gitignore 下，**不进 git**）。
  它只包含 r105 资产审计选出的 minimal 文件，按页面分目录、不覆盖 startup_slice：
  `main_menu/selectorscreen_bg.png`（1066x600）、`_bg_left.png`（609x680）、`_bg_right.png`（863x560）；
  `almanac/almanac_{index,plant,zombie}back.png`（1066x600）；`shared_page/challenge_background.png`（1066x600）；
  `title/titlescreen.jpg`（1066x600）；`award/awardscreen_back.png`（1066x600）；
  `level/background1.png`、`background1unsodded.png`、`background2.png`（1666x600）。
- `src/UI/WidescreenArt.cs` 是唯一读取该目录的入口：按 manifest 期望尺寸校验（错尺寸/缺失返回 null），
  并集中判断实际启用条件 `MenuSettings.Widescreen16x9 && 逻辑可见区为 1066x600（16:9）`。
  4:3/800x600 或非 16:9 宽窗口（16:10、21:9）都不读宽图，走原图/r104 fallback；4:3 启动时 `loaded=0`。
- fallback：任一宽图缺失或尺寸不对 → 对应页面保持原 800/r104 模糊延展或 r104 宽舞台逻辑，不崩溃。
- 许可边界：宽屏 zip 的 PopCap EULA / 作者无授权条款——只作为用户本地可选层，不提交 git、不默认进 release/导出包。
- 4:3 的更多设置页优先读原版 800x600 `images/Challenge_Background.jpg`（来自用户自己的原版 EN 素材，应放在
  `assets_local/generated/startup_slice/images/Challenge_Background.jpg`）；该文件不存在时可见回退到原 800
  `Almanac_IndexBack.jpg`。绝不能拿宽版 1066 图裁/缩成 800 用于 4:3。

## 2. 主菜单：S1 宽 SelectorScreen 变体（真正宽画，不再模糊延展）

- 运行时由 `WidescreenArt.TryBuildWideSelector(original)` 从当前实际使用的（本地化）SelectorScreen 定义构建内存
  变体，原定义不修改：保留原 **20 fps / 706 timeline frames / 48 tracks / 13 anims**（不采用重编包的 12fps 副作用）。
- 只改两条背景轨，其余 46 条保持原 instance/原 keyframe/原按钮文字/原 localize 纹理：
  - `SelectorScreen_BG`：所有帧 x=-133，sx=1，sy=1（运行时 ReanimDefinition 已 forward-fill 706 帧；宽 sky 原生 1066x600）；
  - `SelectorScreen_BG_Left`：所有帧 x=-133（宽左层 609 宽，多出的 133 列在左）；
  - 仅替换 3 个图像 symbol（BG / BG_Left / BG_Right）到 wide 文件；`BG_Center` 仍是原版 720x350 贴图。
- 绘制顺序保持 reanim z：sky（BuildSky）→ clouds → BG_Center(21) → BG_Left(22) → BG_Right(23) → 按钮/花/木牌。
  `BuildSky` 宽屏路径原生 rect：content-local (-133,0)、1066x600（不再套用 r104 的 800x600 StretchMode.Scale）。
- 菜单根仍 `800x600@(133,0)`，`AttachContentRoot(this, allowOverflow:true)`：宽屏 `ClipContents=false` 让原生宽画/右边带
  按钮可绘制和命中；4:3 offset=0 时 binder 仍把根裁剪为 800x600。`_HasPoint` 在宽屏覆盖整个 visible span。
- 宽变体激活（设置 ON 且实际 16:9 且宽图齐全）时 `WidescreenBackdrop` 为黑且不建 blur/feather；r104 模糊主菜单不再显示。
  宽图缺失或非 16:9 宽窗口仍用 r104 模糊 fallback；其 ComposeSelectorArt 合成顺序已修正为 Center→Left→Right。
- 动态切换：主菜单在 Sign/Idle 阶段检测模式和设置，切换时重建 sky/clouds/background/foreground/grass/flowers 到
  已完成的 anim_sign 静止姿态，保留打开的对话框在树顶；不会重载场景。
- 主菜单的其它既有入口（Almanac/Store/Options/Help/Profile/Quit/Adventure 等）坐标/命中/素材不变。

## 3. “更多设置”按钮与页面（r105 新功能）

- 按钮 `src/UI/Menus/MoreSettingsButton.cs`（独立 Control，不加入 `_buttons`/`_labelButtons`，原按钮清单计数不变）：
  - **16:9**：content-local (808,546,117x46) = screen (941,546)；原版石头按钮三切片 `button_left/middle/right`（按下用
    `button_down_*`），位于 800 内容之外的右侧空带，不挡 Options/Help/Quit 花盆/花/Help；
  - **4:3（含非 16:9 fallback）**：content-local/screen (622,556,156x42)；原版 `SeedChooser_Button.png` + hover `SeedChooser_Button_Glow.png`，
    在 800 内右下，不碰任何原按钮/花盆/花（最低花盆 y=554，本按钮 y=556 起）。
  - 文案“更多设置”（EN `More Settings`）由原版 bitmap 字体绘制（CN cn15 着原石按钮绿；EN DwarvenTodcraft18GreenInset）；
    任一模态 Options/Help/Profile/Almanac/Store 或更多设置页打开时该入口隐藏且不可命中，关闭后恢复。
- 页面 `src/UI/Menus/MoreSettingsOverlay.cs` 是 SelectorMenuScreen 的 content-root 子节点（ZIndex 3000），全窗点击/拖拽由它消费：
  - 宽屏 + 设置 ON + 实际 16:9：整窗画 `WidescreenArt.SharedPageBackground()`（1066x600 challenge_background 空白纸页）于
    content-local origin (-133,0)（屏幕 0,0），标题中心仍 content x=400（屏幕 533）；
  - 4:3 / 非 16:9 / 宽图缺失：画原 800x600 `images/Challenge_Background.jpg`（最后回退 Almanac_IndexBack.jpg），原坐标 1:1；
  - 标题“更多设置/More Settings”与原 Options 标签字体；设置行数据化（id=`widescreen16x9`、rect、labelKey、getter、toggle）：
    原版 `options_checkbox0/1.png`（42x39 画在 46x45 命中 rect，x=471,y=241；标签右对齐 x=462，baseline 263，同原 Options 行距），
    CN 标签使用原 `OPTIONS_WIDESCREEN` 值“16:9 屏幕”，EN `16:9 Widescreen`；
  - 返回/关闭按钮为原版 `options_backtogamebutton0/2.png` 360x100 @(218,432)，CN 用 cn36 绿色字形原式绘制“返回”，EN 原绿色 Inset 字体；
  - 点 checkbox（press 即切换）→ `MenuSettings.Widescreen16x9 = !` → `MenuSettings.Save()` → `MenuAudio.PlayClick()` →
    `WidescreenLayout.ApplyDisplayMode(..., resizeWindow:true)`。不重载场景；根 binder 立刻移到 (133,0)/回 (0,0)，
    页面背景即时在 1066 challenge / 原 800 challenge 间切换、标题/行随居中；4:3 下按 screen=content 局部命中，
    宽屏下按 root offset+局部命中；支持原 DialogDrag（全页 800 表面 → 原版最多 8px overhang），拖动后 checkbox/Back 仍按 offset 命中；
  - Esc 或 Back 关闭并再 Save；关闭后入口在对应模式的新位置恢复可见可点。

## 4. 图鉴（主菜单 + in-level）16:9 宽底

- `AlmanacOverlay` 增加最底层的 `_layerWide`（AlmanacDrawLayer，1066x600），按当前页选 `almanac_indexback.png`/
  `almanac_plantback.png`/`almanac_zombieback.png`，仅 `WidescreenArt.IsActive && 宽图存在` 时显示。
- 它挂在 AlmanacOverlay content-local 原点下，`Position=-133` → 屏幕 (0,0) 整窗；始终位于三层原 800 层（back/live/front）之下。
  16:9 激活时 DrawIndexBack/PlantsBack/ZombiesBack 跳过原 800 背景贴图，只保留原坐标的标题/网格/卡片/按钮/命中。
- 原网格/按钮/站位/数据完全不动：内容根仍 800x600@133，屏幕坐标 = 原坐标+133；4:3 时 `_layerWide` 隐藏，原 800 背景照旧。
- DialogDrag 移动三层原有层 + 宽底层同一 offset（宽底本身仍在最下）；视口变化由逐帧 UpdateWideBackdrop 更新宽底层位置/显隐。
- 主菜单打开（SelectorMenuScreen.Almanac）与关卡内打开（LevelScene.Almanac / AlmanacLauncher）使用同一个 AlmanacOverlay，两处都自动适用。

## 5. Title / Award / 关卡背景 / 其它页面

- **Title**：`TitleScreen` root 改 `allowOverflow:true`；实际 16:9 + 宽图存在时 `_Draw` 在 content-local (-133,0) 画原生 1066x600
  `titlescreen.jpg`（重排的宽插画，不拉伸），不画原 800 黑底/标题背景；`UpdateWidescreenBackdrop` 为黑（无 blur/feather）。
  logo/加载条/文字仍原位置居中（屏幕 +133）。4:03/缺失退回原 800 标题画 + r104 blur。
- **Award**：`DrawAwardWideBackdrop` 在宽屏且 wide 图存在时画 1066x600 `awardscreen_back.png` 覆盖整可见 span 并跳过居中 800
  AwardScreen_Back；其余 Award 标题/种子包/文字/按钮坐标不变。缺 wide 图保留 r104 原 800 页+模糊两侧。note 页分支未改。
- **关卡舞台背景**：`StageBackdrop()` 按关卡数据的 background.texture 名（无 levelID 特判）查 `level/background1.png`、
  `background1unsodded.png`、`background2.png`（1666x600）。命中时绘制原点 `original.offsetX - O(-133) - camera = -353-camera`，
  原 1400 内容与草坪/植物/割草机在居中 800 坐标中 1:1 对齐，JSON offset 不改。未命中时原 1400 图/r104 相机 clamp 完全照旧。
  1666 图比 r104 的 1400 多左右各 133 列 → 原 intro camera -220..380 仍完全覆盖可见 span [-133,933]，因此
  `StageCameraX` 不再把 -220→-87 / 380→247（即原轨道可在宽屏直接显示），ZombiesWon 的 220 板移也不再被截成 87；
  runtime.CameraX/BoardShiftX/JSON 逻辑仍原值。若宽图缺失自动回到 r104 的 clamp 行为。
- 其余页面（Store、Intro10、Zen/Tree、Scenery 树丛等非 minimal 素材）本轮未接宽图；按 r104 原有 800/r104 方式。

## 6. 坐标 / 回归 / 边界（r105）

- O=133（visible=1066x600）；屏幕 = 内容局部 + (133,0)。关卡 HUD 贴边与所有 800 模态的原布局未改。
- 宽屏素材只用于 16:9 适配；不覆盖 startup_slice 旧素材、不改原 4:3 图；除上述新页面/新素材层外不增假侧栏/新 HUD。
- 回归：Core 1195/1195；golden saves 30/0；Level selftest 239/0；validate-levels exit0；R87Menu 88/0、R87Level 62/0、
  R67Almanac 147/0、R67Dave 215/0、R67Shop 89/0；R102WidescreenProbe 的 menu(off/on1280/on1920)/more/more1920/level(off/on)/
  hud/cam/almanac(1280/1920)/almanacmenu(1280/1920)/chooser 全部 0 fail（真实窗口 raw 截图在 work/r105-widescreen-ui/）。
- 边界：16:10、21:9、竖窗不读 1066 宽图，走 r104 的 800/宽舞台 fallback 公式；本轮只真窗验证 4:3 800x600 与 16:9 1280x720/1920x1080。
  Store、Intro10 宽背景、extended 的 background3..6boss/greenhouse/mushroom garden、灌木/电线杆均未接。

---

历史：r101 审计 `work/r101-widescreen-audit/REPORT.md`；r102 最小版 `work/r102-widescreen/REPORT.md`；r104 返工 `work/r104-widescreen/REPORT.md`；r105 宽屏 UI `work/r105-widescreen-ui/REPORT.md`。

## 7. 任务层粒子 / 掉落坐标（r105 断肢修复）

- **舞台 content world** = Actor 图层的本地坐标（`Actor.State.X/Y`、`Actor.Position`、`LimbParticleState.X/Y`、`LimbParticleNode.Position` 同一空间）。它不含宽屏 LevelScene 根在屏幕上的居中偏移 `(O,0)`。
- 断肢 / 头盔 / 盾掉落（`ZombieActor.SpawnLimbParticle`、`Actor.SpawnArmorDropParticle`）：死亡时 reanim track centre 用 `Actor.SpritePointToStageWorld(local)` 从 Sprite 局部空间换算到父图层（舞台 world），再写 `node.Position = world`。不要用 `Sprite.ToGlobal()` 的 viewport-global 值喂 `LimbParticleState` 或写 `node.GlobalPosition`：16:9 第一次 100 Hz step 后 `ApplyTransform` 会把根偏移 133 再加一次（粒子 +133px）。`LimbParticleNode` 只做 `Position = state.X/Y`（父图层局部）。
- 同空间审计（r105 均无屏幕边距换算）：`ParticleEffectNode` / `ParticleStateLayer` / `ProjectileParticleLayer` / `AshCorpseNode` / `GroundShadowRowLayer` / `SunSprite` / `CoinSprite` 坐标均为 stage world（`_entityLayer` / `_entityRoot` 局部；EntityRoot 的相机/板移只在父级）；`DrawAward` 在 LevelScene 本地 content 坐标。`SunCollectTarget` / `CoinCollectTarget` 为 content 坐标（16:9 = 45−O / 39−O），屏幕位置正好是贴左的 HUD 计数器；只有 UI 绘制/命中用 `WsOffsetX`。`LevelRuntime` 的 800−50 等是原版棋盘 content 边界，不是窗口宽度。

