# W5 Bugfix R143 — 小推车阴影 / 进家Cutscene / 商店SOLD_OUT字体 / 屋顶脚基线核查

> 工作树未commit。此轮改动：`src/Level/LevelScene.cs`（A+B）、`src/UI/Menus/StoreScreenOverlay.cs`（C）、`src/UI/Menus/MenuFont.cs`（C所需通用page override/RGBA修正）；新探针 `R143EntryProbe`、`R143RoofProbe`、`R143StoreStatusProbe`；报告。生成的本地字体页 `assets_local/generated/startup_slice/fonts/HouseofTerror16_fill_page.png` 是 ignored 的本地asset（从原始EN提取的 `_HouseofTerror16.png` 原样复制），运行时EN状态字体依赖它；缺失时已安全回退Dwarven，不会显示黑块。

## A) 泳池 & 屋顶小推车阴影错位 — 已修（只动pool/roof，land分支原样）

源码 `LawnMower::Draw` 277-321 & `PvzpDrawImageCelCenterScaledF` 710-739：
- 基础 `aShadowX=mPosX-7; aShadowY=mPosY-mAltitude+47`；
- POOL: `aShadowX-=17`,`aShadowY-=8` → `mPosX-24`,`mPosY-alt+39`, scale1；
- ROOF: `aShadowX-=9`,`aShadowY-=36`, scaleY1.2；state `MOWER_TRIGGERED` 再 `aShadowY+=36` → idle `mPosY-alt+11`, triggered `+47`；
- center-scaled helper：scale1直接top-left=anchor；scaleY1.2时unscaled 86×36中心固定，top=anchorY + 36*0.5*(1-1.2)=anchorY-3.6。

`LevelScene.DrawMowerShadows` 原pool用静态rowY代理 `mowerY`、没走中心换算；roof用live `_runtime.MowerY(row)`但漏了`-MowerAltitude(row)`。修复：
- pool：`paramX=MowerX-24; paramY=runtime.MowerY(row)-runtime.MowerAltitude(row)+39`，用 `ShadowGeometry.CenterScaledTopLeft(paramX,paramY,86,36,1,1)`，live Y/altitude；
- roof：`paramX=MowerX-16; paramY=runtime.MowerY(row)-runtime.MowerAltitude(row)+11+(Phase==Running?36:0)`；`CenterScaledTopLeft(...,1,1.2)`；`Running`即MOWER_TRIGGERED；
- land `else` 分支/MowerShadowRect/LevelSceneMath.MowerShadowAnchor 原样未改。

真窗验证：`R143EntryProbe --case=roof` 带真实ROOF_CLEANER ownership：log `entry_roof_800.log`/`entry_roof_1280.log`：`roof cleaner mower present ... alt=0 mowerY=233`，截图 `roof_800_t4000.png`,`roof_1280_t4000.png` 可见屋顶清洁器及阴影；`--case=pool`：`pool cleaner mower present ... alt=0 mowerY=273 mowerX=-21`，`pool_800_t0_hidden.png`。未做A的前后像素对照；代码按源逐项核对。

## B) 进家动画全错 — 已按源修pool/roof/type偏移；day/night语义保持

`LevelScene.UpdateHouseEntryZombie`（`Zombie::WalkIntoHouse`9641-9710 / `UpdateZombieChimney`9633-9639）：
- 源mPosY到port Actor原点差40：源290→port250，屋顶源250→port210。
- Day/Night/Pool/Fog：y=250；Gargantuar/RedEye +30→280；Zamboni +15→265；StageHasPool（Pool/Fog）再x−80（Football x−10）；普通x仍走既有gait。
- Roof/Boss：x=-180,y=210固定，不走普通walking到门；Gargantuar y+5=215；Football x−14=-194；Zamboni x−28=-208；row=0、z=`RowBandZ.Grave(0)`（port GRAVE_STONE row0层；log z=-10）。wide t<=1500的旧普通门预览也排除roof，屋顶从cutscene开始即按chimney分支。
- Roof altitude：`UpdateZombieChimney` 4000..5000ms int-return `PvzpAnimateCurve(4000,5000,t,200,0,CURVE_EASE_IN)`：t≤4000→200，t=4500→150，t≥5000→0；实现按progress² + round-half-up，写入State.Altitude，由ActorSprite.SetAltitude产生真实mBodyY=-altitude上升/下钻消失。
- Roof动画：若真实body `HasTrack("anim_idle")` 且类型非Polevaulter，每tick在SyncVisualFrame后确定性播 `anim_idle` 15fps loop（原版PlayZombieReanim(...,LOOP,0,15)的span/count公式）；其他类型/Day/Pool仍原walk。

真窗证据（`R143EntryProbe.cs/.tscn`真实LevelScene回放，真实winner过x<=-100触发WalkIntoHouse）：
- `entry_roof_800.log` **8/0**、`entry_roof_1280.log` **8/0**、`entry_pool_800.log` **5/0**。
- roof t=1510: X=-180.00,Y=210.00,alt=200,row=0,z=-10,anim=anim_idle,cursor=21.87；t=4000同上alt200；t=4500 alt150；t=5000 alt0；t=6000仍anim_idle。目检 `roof_800_t4000.png` zombie在烟囱上空（200），`roof_800_t4500.png`下钻到烟囱口一半；`roof_800_t1510.png`,`roof_800_t5000.png`等全阶段；1280同名 `roof_1280_*`。
- pool t=1510: X=-180.19（原gait约-100.19再−80）,Y=250,row2,z205,anim_walk；t2000 X-191.28,t3500 X-214.88（继续普通进家走）。截图 `pool_800_t1510/t2000/t3500.png`。

## C) 商店 SOLD_OUT/COMING_SOON 原版字体 — 已修并真窗两种语言截图

- 根因：两者原用 `_fontOverlay`（EN DwarvenTodcraft15 / zh cn15），不是源 `StoreScreen.cpp:430/436 FONT_HOUSEOFTERROR16` 红色wrapped居中。
- 发现 startup_slice `HouseofTerror16_page.png` 是从原 `HouseofTerror16Outline.png` 转的**轮廓剪影页**（asset-pipeline json sourcePage确认）；直接tint会把轮廓填成红块，普通Dwarven才是之前可读原因。
- 修复：从原始EN提取的 `_HouseofTerror16.png` 复制为 ignored本地 `startup_slice/fonts/HouseofTerror16_fill_page.png`。`MenuFont.Load` 新增可选 `pagePathOverride`（旧调用不变），并在pagePixelFilter前把RGB8/压缩页转RGBA8（否则SetPixel alpha被丢弃→整块矩形）。Store EN加载原FNT/metrics：轮廓页做深色底形 + 原fill页以RGB亮度作alpha mask、红`(1,0,0)`tint画出真正HouseofTerror16字形（同metrics/同wrap rect/同中心）；fill页缺失时安全回退 `_fontOverlay`（不画轮廓块）。
- 中文：`_fontStatus=cn19`（dialog title中文face），红字 + 深色outline1px，`DrawCenteredWithOutline`；仍原50×70/60×70 wrap rect/居中wrapped。
- 只改 `DrawItem` 的 ComingSoon/SoldOut 两条；图标、价格、hover、按钮/布局无关。
- 真窗 `R143StoreStatusProbe`（真实StoreScreenOverlay，profile Purchases4+RAKE1生成SOLD_OUT；Level45/page2生成POTTED_MARIGOLD COMING_SOON）：800与1280wide均 **2/0**；log `store_status.log`/`store1280/store_status_1280.log`：EN `_fontStatus.Name=HouseofTerror16`，zh=`cn19`。
- 截图：`store_en_soldout.png`、`store_en_comingsoon.png`、`store_zh-Hans_soldout.png`、`store_zh-Hans_comingsoon.png`；1280同名的 `store1280/` 下。目检：EN红色HouseofTerror16有原字形，带深色描边；zh红字cn19带outline；售出后/未解锁显示正确，无红块/缺字。

## D) 屋顶僵尸脚基线核查 — 当前HEAD已为源真值，本轮未发现漏修/未再改玩法Y

- 核对源：`Zombie::GetDrawPos`(5902-6165，最新upstream main同)无屋顶专用垂直偏移；只有IsOnHighGround的-30，而roof所有plant row=NORMAL → IsOnHighGround=false（M0已修）；`Board::GridToPixelY` roof=`row*85+(col<5?(5-col)*20:0)+70`，`Board::GetPosYBasedOnRow(x,row)` roof=`GridToPixelY(8,row)+(x<440?(440-x)*0.25:0)`，`Zombie::GetPosYBasedOnRow`=`Board::GetPosY...(mPosX+40,row)−30`。
- 当前 `BoardGeometry.GetPosYBasedOnRow/GetZombiePosYBasedOnRow` 与该源式一致；`ActorSimulation`spawn用host.GetZombieRowY(X)，步进 `StepZombieRowPosition`朝同式1px/tick；`ActorSprite`root=(State.X+15,State.Y−8)，无roof额外错位。`RenderPosition/RenderOrder`只控制绘制层序，非脚底Y。
- 真窗 `R143RoofProbe`（真实5-1 rooftop，Z_01@x600,row1；x513,row2；x300,row2；x200,row3；Z_02@x600,row4）：日志每只 `State.Y==BoardGeometry.GetZombiePosYBasedOnRow(X,row,Roof)`：125.00/210.00/235.38/345.35/380.00均符合；截图 `roof_zombies.png` 与 `roof_empty.png`（另crop `roof_zombies_rightcrop.png/leftcrop.png`）可见右侧平段脚底压在row seam、坡段随x斜率走；数值与源公式无差。
- 结论：M0已把roof逻辑Y及像素几何修正，当前HEAD无法因“脚没踩底线”再找出源差异；为避免破坏平/池，不在D做投机性全局Y补偿。若用户截图仍异常，需提供关卡/列/是否有斜段或是否为旧包，以便二次定位。

## 验证 / 边界

| 项 | 结果 |
| --- | --- |
| build | 0 errors |
| Core | 2028/0（未新增Core test；真窗探针为主） |
| LevelScene selftest | 239/0 |
| golden | 30/0 |
| R143EntryProbe roof800/roof1280/pool800 | 8/0、8/0、5/0 |
| R143StoreStatusProbe real800 / real1280wide | 2/0 / 2/0 |
| R143RoofProbe | exit0，5只roof僵尸数值源式全等+截图 |
| R143改动文件 `git diff --check -- src/Level/LevelScene.cs src/UI/Menus/MenuFont.cs src/UI/Menus/StoreScreenOverlay.cs` | exit0 |

限制：A未做before/after像素图对照；D为“源核对+真窗实测一致，不改”，不是实际改代码；C依赖本地ignored生成字体fill页，需随同环境保留（缺失回退Dwarven可读但非原字体）；工作树全量diff-check在 `THIRD_PARTY_NOTICES.md`有他人并发修改的EOF空白警告，非本席改、本席未碰。未commit/release。