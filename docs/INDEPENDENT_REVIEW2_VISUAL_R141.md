# W4 独立验证 #2 — 视觉 / 坐标 / 宽屏派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（本席=视觉/坐标/宽屏，成员 w4-review2-visual）。
> 项目：`D:/all/项目/PVZGodotZP`；审计快照 `HEAD=48e89b3354f351f4e9735d0f33cbac0913806c75`（48e89b3）；开始审计时工作树仅有一份同轮 peer 的未跟踪报告。**本席只读：未改 production/test、未 commit；只新增本报告。**
> 真实窗口：全部新 tag 的 800x600 / 1280x720（-Wide）实跑，`META ... exit=0 timedOut=False`；日志有 `visible=1066x600 window=(1280, 720)` / `visible=800x600 window=(800, 600)`、`WIDESCREEN ... root=(133,0)`、`R141 DIGEST ... wide=1 rootX=133` 等。
> 时间：2026-12-24 00:41–00:56 +08:00。证据口径同第一轮：`[S]`=PvZ-Portable `src`（GOTY 口径），`[O]`=EN 1.0.0.1051 直接证据（本席未新反编译，沿用）；`[P]`=本席实跑/复算。

## 0. 结论（先给 lead）

**不通过（FAIL）。** 上一轮视觉 F1（16:9 雾右缘）/F2（4-10 intro 雨 boardOffset）都确认已修，雾的硬块也已由 `fog_.jpg` alpha 蒙版变成软云并有真窗截图；但 cc683 新加的 `UpdateRain` 雨滴 reanim 把 `aSplashReanim` 的覆盖写落点做错了（**N-V1，新视觉/粒子 FAIL**）。另上一轮 `F-07`（4-10 重玩 Yeti/30 波未接运行）仍未修，仍为发布阻断，不因本席是视觉席而消失。

- **N-V1（中，新）**：`UpdateRain` 第一张雨滴 splash 应拿到**第 3 组** alpha3/scale3（源里 `aSplashReanim` 自始至终只指向第一张）；第三张 splash 从未被赋值，应保持默认 alpha=255/scale=1。实现把第 2 组给了第一张、第 3 组给了第三张，并把错值写进 Core/R159 断言（§3）。我的 4:3/16:9 新跑日志都是 `serial=1 alpha=64 scale=0.741`、`serial=3 alpha=100 scale=0.708`，源值应为 serial1=100/0.708、serial3=255/1.000。RNG 13 抽/调用点/寿命不受影响。
- **F1 已修**：`fog.jpg` + 原版 `fog_.jpg` 合成 RGBA 后，4:3/16:9 截图均为软云；16:9 `copies=2 coveredRight=995.0166 ≥ visibleRightLocal=933`，4:3 `copies=1=915.0166` 保持原样（§2.1）。
- **F2 已修**：4:3 t0 `−200`、timeline 6000 `+300`（与源公式一致）；16:9 用宽屏重映射后的 StageCameraX 得 `0`/`+200`（§2.2）。
- 除 N-V1 外，本轮重跑的双窗关卡/角色/旧探针未见视觉/坐标/宽屏新增回归（§1、§4）。

## 1. 本轮实跑清单（全部新 tag、独立 APPDATA/存档，runner=`work/r142-chooser-rerun.ps1 -Locale en -NoBuild`）

基线：`git status --porcelain` 仅 peer 报告；`dotnet build PVZGodotZP.csproj --nologo -v q` → 0 warning / 0 error；Core 全量 **1811 passed / 0 failed**；CoordinateGate PASS（185 files）；LevelIdGate PASS（166 files）；capability `--check` current。日志 `work/r2vis-build.log`、`work/r2vis-core.log`。

| 组 | 新 tag（均 800x600 与 1280x720 -Wide 各一次，除非注明） | 实测 SUMMARY |
|---|---|---|
| R141FogProbe | `r2vis_fog_43` / `r2vis_fog_169` | `R141 SUMMARY pass=67 fail=0` ×2；alphaRangeOk=True |
| R159 4-10 | `r2vis_410_43` / `r2vis_410_169` | `R159 STORMY410 SUMMARY ... pass=57 fail=0 ... wide=False/True` ×2 |
| 4-1..4-4 | `r2vis_lvl41/42/43/44_43/169`（R143/R145/R148/R149） | 14/0 ×8 |
| 4-5 | `r2vis_lvl45_43/169`（R146） | 50/0 ×2 |
| 4-6..4-9 | `r2vis_lvl46/47/48/49_43/169`（R152/R154/R157/R158） | 14/0 ×6；4-9 13/0 ×2 |
| 角色 | `r2vis_151_*`39/0、`155_*`29/0、`147_*`87/0、`153_*`51/0、`144_*`41/0、`142_*`37/0 | 各 ×2，均 fail=0 |
| 1-5 / 旧传送带 | `r2vis_156_*` 33/0 ×2（`zs=7,17,27,37,47`）；`r2vis_bowl60_*` 15/0 ×2；`r2vis_bowl40_43` 74/0（43）；`r2vis_140_*` 12/0 ×2；`r2vis_r132lt_*` 65/0 ×2；`r2vis_r127_*` 189/0 ×2 | 全部 exit0 |
| 字幕 | `r2vis_dave_43` / `r2vis_dave_169`（R113 `-Mode dave`） | 18/0 ×2 |

全部 run 的 `run.log` 均有 `META exit=0`、0 条 ` FAIL `。另外做了 3 组**真窗实时捕获**（用 `work/ivis-live-capture.ps1`，LevelScene.tscn，独立 profile）：`r2vis_live410_preview_{43,169}`（`--start-tick=6000`，18 帧，Intro→LawnLay→Ready→Battle，preview 18）；`r2vis_live15_bowl_{43,169}`（`--start-phase=battle --auto-demo`，40 帧 Battle，20s）；`r2vis_live41_fogpan_{43,169}`（4-1 `--start-tick=6200`，Intro 有雾→Chooser）。

## 2. 第一轮两项视觉 FAIL 的复核

### 2.1 F1（16:9 雾右缘 + 用户追报硬块）→ 已修，软云已用真窗确认

- **原版素材/格式** [S/O 资源]：`work/pvz_research/asset-pipeline/en/properties/resources.xml` `<Image id="FOG" path="fog" cols="8" />`；`fog.jpg` 是 1680×190 的 RGB 云噪声（R/G/B 都 156..250），配对 `fog_.jpg` 1680×190 是中性灰 alpha 蒙版。本席用 PIL 独立统计：`fog_.jpg` R=G=B（三通道逐值相同），alpha 最小 0 最大 255，全图 <10 有 124892 像素、>245 有 51250 像素（共 319200）；8 个 210px 宽列的 alpha 均值全为 92.8~92.9。`fog_.jpg` SHA256=`303364ef61209e4e…` 与 `work/pvz_research/asset-pipeline/en/images/fog_.jpg` 完全相同；`assets_local/.../manifest.json` 有 `images/fog_.jpg`。⇒ 不是自绘/近似蒙版。
- **实现**：`src/Level/LevelScene.Fog.cs:64-65` 硬件走 `ComposedHardwareFogTexture()`；`:128-173` 读 `fog.jpg` + `fog_.jpg`，`:168` 取蒙版**红通道**为 alpha（与既有 `PoolWaterEffect.ComposeWithAlphaMask` `:110-154` 的 PopCap 下划线灰度约定一致），`:170-171` 建 RGBA8 纹理并缓存。`R141FogProbe` 新断言 `alphaRangeOk=True`（composed 1680×190）。
- **软云截图**（本席新跑）：`runs/r2vis_fog_43/r2vis_fog_43_02_battle_full_fog.png`、`runs/r2vis_fog_169/r2vis_fog_169_02_battle_full_fog.png`；另有本席拼的 8 关 16:9 `work/r2vis_montage_fog_169.png`（`r2vis_lvl41/42/43/44/46/47/48/49_169` 的 `*_battle_fog_100ticks.png`）与 4:3 `work/r2vis_montage_fog_43.png`。目视均为边缘衰减的云雾，不再是 210×190 不透明棋盘格；**16:9 最右到窗口 x=1280 为连续云层，无上一轮 18.3px 竖缺口**。软件雾 `r2vis_fog_43/r2vis_fog_43_07_software_fog.png` 仍是软云（原 RGBA，未受本次合成影响）。
- **16:9 右缘数值**（`runs/r2vis_fog_169/run.log`）：`wide=True copies=2 coveredRight=995.0166 visibleRightLocal=933 singleCopyRight=915.0166 hwBase=625.0166 rootX=133`；`runs/r2vis_fog_43`：`wide=False copies=1 coveredRight=915.0166 visibleRightLocal=800`。`LevelScene.Fog.cs:86-118` 只在 `WsSpan().End.X > 800.01` 时按 `RightColumnCopyCount` 增加同一 x=8 cel/tint 的 +80 副本；`FogRules.cs:276-300` 为纯呈现数学，不碰 FogRules.Columns=9/opacity/offset/timing。两窗 digest 都 `F4C94990584C30EA`/`680669F1E4DD841E`（`wide`/`tag` 除外）。
- **额外真窗（补第一轮只做纯规则断言的 intro camera≠0）**：`runs/r2vis_live41_fogpan_169/frames/frame_0000.png`（4-1，`--start-tick=6200`，Intro 雾已滚入、camera 非 0）与 `runs/r2vis_live41_fogpan_43/frames/frame_0000.png` 对照，右侧雾仍是软云、贴满 1280 宽、无竖直硬切；下一帧 6750 进入 Chooser 的 `...169/frames/frame_0001.png` 中雾层照旧在 preview 之上、HUD 之下。
- **残余/未证**：原版只有 4:3，16:9 多出的 18px+ 是「重复原 x=8 cel（同 look/tint/alpha）按 +80 外推」的呈现延伸，没有 16:9 原版可逐像素对照；所以能证“无硬边、同原 cel/alpha”，不能证“与原版 16:9 像素一致”。R141 的 copies 断言只覆盖 battle camera0，其它 intro 时刻只有本席这一张 live 捕获。

### 2.2 F2（4-10 intro 雨 aBoardOffsetX 漏 mX）→ 已修

- **实现**：`src/Level/LevelScene.Stormy.cs:108-112` 现在 `boardMx = StormyNightRules.BoardMx(StageCameraX, _runtime.BoardShiftX)` → `BoardOffsetX(boardMx)`；`src/Core/StormyNightRules.cs:247` `BoardMx = boardShiftX − stageCameraX`，`:238` `((int)boardMx/100)*−100`（与源 `Challenge.cpp:2804` 一致）。`StageCameraX` 是实际绘制 stage 的 4:3 camera 或宽屏 remap（`LevelScene.Widescreen.cs:65-90`），house-entry 的 BoardShiftX 仍加上。
- **本席 20261213 真窗日志**（两 tag 均 126 tiles；`R159 PASS`）：
  - 4:3 `r2vis_410_43/run.log`: `Visual F2 ... detail=stageCam=-220.000 boardMx=220.000 offset=-200 expectedOff=-200 tiles=126`；timeline6000 `detail=stageCam=380.000 boardMx=-380.000 offset=300 expected=300 spawns=39 live=21`。
  - 16:9 `r2vis_410_169/run.log`: `stageCam=-87.000 boardMx=87.000 offset=0 expectedOff=0 tiles=126`；timeline6000 `stageCam=247.000 boardMx=-247.000 offset=200 expected=200 spawns=39 live=21`。
- **截图**：`runs/r2vis_410_43/r2vis_410_43_intro_init_flash2_100.png` / `...169/..._intro_init_flash2_100.png`（t0 雨满屏）；`runs/r2vis_live410_preview_{43,169}/frames/frame_0000.png`（`--start-tick=6000`，真实 preview 18 只，雨随 camera 重定位；16:9 的草坪/街道正常延展，无雨缺口）。
- **说明**：16:9 用的是宽屏 remapped `StageCameraX`（−87→247），不是 4:3 的原始 mX（−220→380），所以 16:9 的 boardOffset 是 0/+200 而 4:3 是 −200/+300。这是呈现层对 16:9 camera 的适配（无原版 16:9 可对）；digest/RNG/事件两窗一致。
- **未证 note（不是已现 FAIL）**：16:9 house-entry（ZombiesWon）里 `BoardShiftX` 被 `StageShiftFor` 重映射（`LevelScene.Widescreen.cs:101-117`，4-10 max 220、wide 端约 87），但 `BoardMx` 仍用**原始** `BoardShiftX` → boardOffset 会按 220 分成 −100/−200，而 board 实际只移到 87。此路径本轮未真窗截屏/对数，且 16:9 无原版参照；列 UNVERIFIED，供 lead 判断是否需按绘制后的 shift 统一。

## 3. 新发现 N-V1（FAIL）：UpdateRain 的 aSplashReanim 覆盖写落点错

- **原版 [S]** `work/pvz_research/_src/PvZ-Portable/src/Lawn/Challenge.cpp:4833`：`Reanimation* aSplashReanim = ... REANIM_RAIN_SPLASH` 是**函数内唯一一次给该指针赋值**。`:4840` 的 `mApp->AddReanimation(...REANIM_RAIN_CIRCLE)` 返回值被丢弃；`:4847` 的第三张 splash 同样被丢弃。所以 `:4841-4843`（alpha2/scale2）和 `:4848-4850`（alpha3/scale3）的 `aSplashReanim->mColorOverride / OverrideScale(...)` 都写回**第一张 splash**。退出时第一张=alpha3/scale3；circle 与第三张都没有覆盖，保持 `Reanimation` 默认 `mColorOverride=Color::White`（`Reanimator.cpp:328`）与 scale=1（`OverrideScale` 只写 overlay matrix，`Reanimator.cpp:1128-1132`）。alpha1/scale1、alpha2/scale2 只消耗 RNG，不落到任何 reanim。
- **实现**：`src/Core/StormyNightRules.cs:303-305` 的注释误写「group 1 ends up alpha2/scale2」，`:322-328` 返回 `[0]=(x1,y1,alpha2,scale2)`、`[1]=circle 255/1`、`[2]=(x3,y3,alpha3,scale3)`。`src/Level/LevelRuntime.Stormy.cs:119-133` 原样把 Three 个值建成 RainEffect。**正确应为 `[0]=(x1,y1,alpha3,scale3)`、`[1]=255/1`、`[2]=(x3,y3,255,1)`**。
- **错值被写进回归**（所以门禁绿不证明对）：`tests/PVZGodotZP.Core.Tests/W4Level410R141Tests.cs:282-287` 断言 `[0]==alpha2/scale2`、`[2]==alpha3/scale3`；`src/Dev/R159World4Level410Probe.cs:199-202` 与 `:417-422` 同样声称“splash1=alpha2/scale2”。`docs/W4_LEVEL410_R141.md:109` 也写错了。
- **本席复现（20261213，4:3 与 16:9 日志三行相同）** `runs/r2vis_410_43/run.log`：
  - `LEVEL rain reanim add Rain_splash serial=1 x=670.19 y=94.88 alpha=64 scale=0.741 frames=8`
  - `LEVEL rain reanim add Rain_circle serial=2 x=367.91 y=331.85 alpha=255 scale=1.000 frames=19`
  - `LEVEL rain reanim add Rain_splash serial=3 x=695.00 y=498.15 alpha=100 scale=0.708 frames=8`
  - 按 [S] 的正确结果：serial1=100/0.708，circle=255/1，serial3=255/1（当前把 serial3 的 alpha3/scale3 当成它自己的值，但它本应保持默认）。即每个 10..20 tick 的雨滴周期里，第一张 splash 更淡/更大（64/.741 而非 100/.708），第三张从 255/1 变成 100/.708（半透明+缩小）。
- **影响**：G3「粒子/视效逐项原版」FAIL（视觉保真）；**不是** RNG/玩法分叉（13 次 draw 的顺序/次数未变，counter/寿命/调用点本席也看过是合理的）。R159 57/0 与 Core 1811/0 都因断言锁了错值。机制席同轮独立报告同一项（N-01），本席从 `Challenge.cpp` 指针语义 + 自己的日志独立复核确认。
- **修复方向**：只改 `RollRainSpawn` 返回值的落点：`[0]=(x1,y1,alpha3,scale3)`、`[1]=circle 255/1`、`[2]=(x3,y3,255,1)`；保留 alpha1/scale1/alpha2/scale2 的 RNG 消耗；同步改 `W4Level410R141Tests.cs:282-287`、`R159World4Level410Probe.cs:199-202/417-422` 与 `docs/W4_LEVEL410_R141.md:109` 并重跑 R159 双窗/Core。`[S]` 的该覆盖写法本身未获 `[O]` 反编译证实（沿项目口径）。

## 4. 其它已验（本轮真窗/截图）

- **雾关 4-1..4-9（8 个）**：16 次关卡探针（4-1..4-4、4-6..4-9 14/0；4-9 13/0；4-5 单独 50/0）全绿；4:3 与 16:9 的 `battle_fog_100ticks` 截图均已看：软雾、HUD（seed bank 左、Menu 右、Level/进度右下）未被雾遮；16:9 无右缘缺口（见 §2.1 montage）。4-1 的 16:9 截图草坪+池塘+6 mower 位置正常；Menu 按钮未裁切（本席裁切放大 `work/r2vis_menu_crop_r2vis_lvl41_169.png`）；4-5 16:9 的 15 个坛子与铲子/铲位正常。
- **4-10 真窗**：`r2vis_410_{43,169}` 57/0；`battle_tick100_flash1_time149_rain.png`、`battle_tick200_flash1_time49_rain_wave.png`、`battle_tick249_flash1_150_max92.png`、`battle_tick200_flash_software_norain.png` 等看：HUD 在闪暗层之上、雨覆盖 full span、4-10 无雾层。cc683 新增 `SyncRainEffectNodes` 后，**Rain_circle 环纹确已出现**：`runs/r2vis_live410_preview_169/frames/frame_0000.png` 的池塘有多组圆环，而第一轮同点旧帧 `runs/ivis_live410_preview_169/frames/frame_0000.png` 完全没有；z=`_entityRoot` 子 `-3`（有效 2，row0 ground 带），在 stage 之上/actors 之下。Rain_splash 的逐节点 part 数/逐像素未单独断言（只确认 `RainEffects` 有 splash、节点存在与日志 alpha 值），列未证。
- **cc683 其它视觉改动**：`BACK_PEA`→Torchwood 后新 fireball 视觉已在 R151 真窗出现：`runs/r2vis_151_169/r2vis_151_169_splitpea_backwards_fireball.png`（`Scale(-1,1)`、`Position=X+55`，39/0 ×2）；Digger 镜像后 `digger_rising` 截图正常（39/0 ×2）。直向火球 offset 仍 −25。`FirePeaProjectile` 的这些变化不改变其它直向火球。
- **传送带 tick 顺序调整回归**：R140 12/0 ×2、R132LT 65/0 ×2、R156 33/0 ×2、R60 15/0 ×2、R127 189/0 ×2 全过；未在截图中发现 3-5/4-10 卡片/预览/波的视觉回归。
- **1-5 保龄球 Z/影子**：R156 两窗 `checks=33 failures=0 zs=7,17,27,37,47`、`RenderOrder=305685/315685/.../345685`、shadow 与 nut 同 effective Z、`RenderOrder` 按 Calc 排序；R60 15/0 ×2；R40 74/0（43）。真窗 `r2vis_live15_bowl_{43,169}` 40 帧 Battle：`frame_0012` 有红 Explode-o-Nut 与脚下阴影（本席放大 `work/r2vis_bowling_nut_shadow_crop.png` 可见）；无新层/影问题。
- **字幕**：`R113 -Mode dave` 18/0 ×2；16:9 `ADVICE_CLICK_SHOVEL` `centerContent=400.00 centerScreen=533.00 expectedScreen=533`（4:3 400）；MoreSun 同；截图 `runs/r2vis_dave_169/dave_r2vis_dave_169_advice_shovel.png` 文本在 1280 宽正中（band 贯穿整幅宽）。
- **4-8 Pogo/Magnet、4-7 Pumpkin、4-4 Cactus、4-3 Blover/Balloon、4-1 Plantern 等**：R155 29/0、R153 51/0、R144 41/0、R147 87/0、R142 37/0（均双窗）；抽查 `r2vis_155_169_*`、`r2vis_153_169_*` 等截图（Pogo 空中被尖刺命中、Pumpkin 堆叠）位置/层正常。

## 5. 本轮换的方法（不是复述实现者/上一轮）

1. 全部关键对象用**新的 r2vis_* tag、独立 appdata/存档**重跑 800x600 与 1280x720（含 4-1..4-10 关卡、10 个 W4 角色/系统、1-5、旧传送带/预览/字幕）；未复用 lead/上一轮 log 作为本轮通过依据。
2. 对 `fog_.jpg` 做**原素材像素统计/哈希对照**（`work/r2vis_fog_img_check.py`）而非只读实现者 alphaRange 断言；把 8 个雾关 16:9 截图拼成 montage 全量目视，找右缘/接缝；软件雾截图复核。
3. 用真窗 live-capture 新增 **4-1 `--start-tick=6200` intro 有雾 pan** 的 16:9/4:3 帧（第一轮只做规则断言没截到）；新增 4-10 preview `--start-tick=6000` 18 只与 1-5 live 20s 帧。
4. 将新 4-10 preview 与第一轮旧 preview 同点帧对照，确认 Rain_circle 是新加的可见效果（旧帧无环→新帧有环）；并把 rain/no-rain 同 tick 截图做差（`work/r2vis_rain_norain_diff.png`）找漏画/层。
5. 从 `Challenge.cpp:4826-4854` 手工读指针作用域（不只看文字描述/测试），对照本轮 R159 日志中 serial=1/3 的 alpha/scale 实值，抓出 N-V1；并回查 `Reanimator.cpp:328,1128-1132` 的默认值。
6. 1-5 用 R156 数值 + live 帧裁切看影子；subtitles 用 R113 新跑 16:9 实际 rect/screenshot；都非引用旧结论。

## 6. 未验 / 限制（不计 PASS）

- 未运行原版 1051 exe/录屏；没有 `[O]` 新反编译。全部原版结论为 `[S]`（PvZ-Portable）；16:9 的雾右缘延伸没有原版 16:9 可逐像素对照。
- 只跑 en、HD off、非全屏、800x600/1280x720；未跑 CN、HD、其它分辨率/全屏。未用真实鼠标点完 Dave→preview→chooser→battle 全流程（R113/auto-demo 走内部路径；live 用 `--start-tick/--start-phase`）。
- 4-10 仍然没有整关 20 波→最后一僵尸→CABBAGE_PULT→Award→5-1 的 E2E；ZOMBIES_WON→FLASH_3 11000ms、house-entry wide rain、midlevel resume、Yeti 重玩（F-07 仍未接运行时）未验/未修。4-1..4-9 非全关通关。
- Rain_splash 的“节点建成后确实逐 parts 画出”未单独计数；Rain_circle 的截图可见已确认。雨 splash/circle 的 alpha/scale 正确性除 N-V1 外未逐帧对原版；`UpdateRain` 的 `IsBeforePreloading` draw 前置、雨寿命等按机制席的检查为准。
- 未重跑全部旧 W1–W3 探针（R122、R139、R116 系列等）；只跑了 §1 列出的。旧 R122 的“真 16:9 宽屏”历史 UNVERIFIED 仍在（沿第一轮）。
- `git status` 结束时含本报告与同轮机制席未跟踪报告（peer 的 `docs/INDEPENDENT_REVIEW2_MECHANISM_R141.md`）；没有 production/test 变更。

## 7. 证据索引

- 本轮新日志：`D:/all/项目/DSH工作区/runs/r2vis_*/run.log`（`r2vis_fog_*`、`r2vis_410_*`、`r2vis_lvl*`、`r2vis_151/155/147/153/144/142/156/140/r127/r132lt/dave/bowl60/bowl40_*`）；均 `META exit=0`。
- 新截图：`runs/r2vis_fog_{43,169}/*.png`、`runs/r2vis_410_{43,169}/*.png`、`runs/r2vis_lvl{41..49}_{43,169}/*.png`、`runs/r2vis_151_*/*.png`、`runs/r2vis_155/153/147/144/142/dave_*/*.png`。
- 真窗 live：`runs/r2vis_live410_preview_{43,169}/frames/`、`runs/r2vis_live15_bowl_{43,169}/frames/`、`runs/r2vis_live41_fogpan_{43,169}/frames/` 及各自 `run.log`。
- 辅助分析（只在 work，不在仓库）：`work/r2vis_fog_img_check.py`、`work/r2vis_make_montages.py` + `work/r2vis_montage_fog_{43,169}.png`、`work/r2vis_rain_norain_diff.png`、`work/r2vis_rain_splash_crop.png`、`work/r2vis_circle_region_crop.png`、`work/r2vis_bowling_nut_shadow_crop.png`、`work/r2vis_menu_crop_*.png`；构建/core 日志 `work/r2vis-build.log`、`work/r2vis-core.log`。
- 原版 [S]：`work/pvz_research/_src/PvZ-Portable/src/Lawn/Challenge.cpp:4826-4854`（UpdateRain）、`:2804`（aBoardOffsetX）、`:1890-1908`（UpdateRain 调用点）；`src/PvzpLib/Reanimator.cpp:328,1128-1132`；`work/pvz_research/asset-pipeline/en/properties/resources.xml` FOG 行；`work/pvz_research/asset-pipeline/en/images/fog_.jpg`。
