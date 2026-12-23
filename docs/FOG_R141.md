# FOG_R141 — 第四大关浓雾基础运行时 + 绘制 + Plantern/Torchwood 清雾

> Timeline：tree=tree-cfd2d76d909797a1 / task=w4-fog-foundation。实现子代理：w4-fog-foundation。
> 证据卡：`work/w4-research/cards/FOG.md`（原版函数/行号、植吧/wiki 检索、冷门清单、测试/自攻）。
> 原版源码基准：`work/pvz_research/_src/PvZ-Portable/src`（下称 PvZ；行号按当前 checkout）。数值/公式来自原版可读源码，未引入任何社区百科近似。

## 0. 范围与明确未做

- 做：`StageHasFog`/`LeftFogColumn` 数据化、`mGridCelFog[9][7]`/`mFogOffset`/`mFogBlownCountDown` 状态与逐 tick 原版公式、intro/playing 两段 offset 曲线、Blover 接口（仅设 4000）、Plantern(size4)/Torchwood(size1) 清雾、DrawFog 逐格绘制（硬件/软件两张 fog 图、颜色/漂移/最右列 +80 副本/y=6 复用 row0 look）、`RENDER_LAYER_FOG` 层序与内容根坐标、素材/manifest。
- 不做（按派工）：4-1..4-10 JSON 的 v3 迁移/capabilities/路由（全部保持 v2 未路由）；Blover 植物本体/气球/音效；4-5 Vasebreaker；4-10 Stormy；pool 水接入；Plant 的新 AI（PLANTERN/P_26 目前 dataOnly，只借它的 ActorSnapshot 做清雾）；`SeedNotRecommendedForLevel` 的 Plantern 推荐规则（Board.cpp:9063-9066，属于选卡/夜推荐，未接）。

## 1. 数据（schema v3，新增）

`LevelDefinition.Fog`（`LevelFogDefinition`，docs/LEVEL_FORMAT.md §11.4）：

```json
"fog": { "enabled": true, "leftColumn": 5, "rollInTick": null }
```

| 字段 | 说明 |
| --- | --- |
| `enabled`（默认 true） | 数据化的 `Board::StageHasFog()`。`true` 仅允许 `terrain.kind=fog`；4-10 Stormy 迁移后保持 fog 地形但写 `enabled:false`；4-5 是 night 地形且无块。 |
| `leftColumn`（必填 0..8，-1=未填） | 数据化的 `Board::LeftFogColumn()`：4-1=6，4-2..4-6=5，4-7..4-9=4。 |
| `rollInTick`（可选 int? 0..10,000,000） | 覆盖 CutScene roll-in 起始 tick；缺省用原版公式 `5950 + sodTicks + graveTicks + daveShiftTicks`（项目值：sod=有 sodRoll 时 `sodEnd−sodStart`，grave=`GraveRevealTicks`，dave=`_daveShiftTicks`）。 |

解释：`LevelPlan.Fog`（`FogPlan { Enabled, LeftColumn, RollInTickOverride }`），null = 无雾。
校验（`LevelValidator.ValidateFog`）：fog 是 v3 字段；enabled=true→terrain kind=fog；leftColumn 必填且 0..8；rollInTick 范围；**schemaVersion>=3 且 terrain.kind=fog 必须显式带 fog 块**（避免把 4-10 当地形自动推导成有雾）。旧 v2 的 4-1..4-10 不新增报错，保持原样且仍被 `LevelSceneRoute` 拒绝（测试 `Embedded4x_RemainsLegacyUnrouted...`）。

## 2. 运行时公式（`src/Core/FogRules.cs` + `src/Level/LevelRuntime.Fog.cs`）

### 2.1 状态与初始化
- `_gridCelFog = new int[9,7]`（Board.h:151 `mGridCelFog[MAX_GRID_SIZE_X][MAX_GRID_SIZE_Y+1]`），行 0..6 含第 7 行；look 仍是 `_gridCelLook[9][6]`（项目已有，Board ctor `Rand(20)` 独立视觉 RNG），绘制时 `y % 6`。
- `LevelRuntime` 构造（等价原版 `Board::InitLevel`，在 intro 之前）：全 0；若 `StageHasFog`：`countdown=200`、`offset=1065−left*80`。roll-in tick 同时算好。
- `InitializeBattle()` **不重置** fog（同一 Board 只 InitLevel 一次；否则把 intro 已滚入的雾打回）。没有 intro 的 runtime 构造即 `Phase==Battle` 时，按 CutScene 快进块（CutScene.cpp 1009-1013）设 `countdown=0; offset=0`，grid 保留 0 → battle 里按 +3 淡入。`SkipIntro()` 同样调用 `SkipIntroFogRollIn()`。

### 2.2 每 tick 顺序（原版 100 Hz）
- Intro/LawnLay/ReadySetPlant（=原版 SCENE_LEVEL_INTRO）：`TimelineTick += 10`（Dave 冻结时不加）→ 若 `TimelineTick > FogRollInTick`：`if countdown>0 { if countdown>200 countdown=200; countdown-- }`（CutScene.cpp 1248-1260）→ `UpdateFogOffsetStep(isIntro:true)`（UpdateGame 5662-5667）→ `UpdateFogGridStep()`。
- Battle：`BattleTick++` → `UpdateBattle` 顶部 `UpdateFogOffsetStep(false)`（用旧 countdown）→ …→ `DecrementFogBlownCountdown()`（在 `AdvanceBoardIceTrapCounter()` 之后）→ Step 末尾 `UpdateFogGridStep()`（用新 countdown）。即 offset 用旧值、网格速度用新值，与原版 UpdateGame→UpdateFog 相同。
- Chooser：项目 Phase==Chooser 时 Step 直接 return（冻结）。Chooser 入场 tick 4250>255，所以入场前 fog 已饱和（left=200/其他 255）；恢复后延续原 TimelineTick。
- House-entry 败北 cutscene：Step 的提前 return 前同样跑 offset(非 intro) + UpdateFogGrid，只是不递减 countdown（SCENE_ZOMBIES_WON 时原版 UpdateGame 也提前 return）。
- 暂停：项目暂停时不调 Advance → 整态冻结（原版 mPaused 在 UpdateFog 前 return，一致）。

### 2.3 offset 曲线（`FogRules.UpdateFogOffset`，Board.cpp 5662-5677）
```
if (!(StageHasFog && countdown>0)) 不变
aMax = 1065 − leftColumn*80
if (isIntro)        offset = Curve(200, 0, countdown, aMax, 0, EASE_OUT)
else if (cd < 2000) offset = Curve(2000, 0, countdown, aMax, 0, EASE_OUT)
else if (offset<aMax) offset = Curve(−5, aMax, offset*1.1f, 0, aMax, LINEAR)
```
- `Curve` 精确版 PvzpAnimateCurveFloat：`warped=(age−start)/(end−start)`，≤0→posStart，≥1→posEnd；EASE_OUT=`2t−t²`；LINEAR=`t`。第三个调用的实参 `(−5, aMax:float, offset*1.1f:float, ...)` 在 C++ 重载决议选 **float-time** 重载（`PvzpAnimateCurveFloatTime`），所以第三段不做 int 截断；前两段是 int 重载（结果等价）。
- 关键边界：countdown==0 整块跳过（offset 冻结，不再回 0；实际停在 countdown=1 时算出的小残差 ≈0.00015~0.0166）；countdown==2000 仍走第三段（<2000 才进第二段），2001→2000 用旧 2000 也第三段；1999 开始第二段。
- 实际值（left=5, max=665）：init 200→665；intro 199→658.3666；165→452.6156；165→…；9950 到 0（残差 0.0166）。Blover=4000：第 1 tick offset≈4.98（+线性），几十 tick 到 665；到 countdown 2000 前保持 665；1999→664.335；1998→663.67…；到 0 残差≈0.0002。`R141FogProbe` 实际跑出并断言。

### 2.4 UpdateFog（Board.cpp 7356-7398）
- fadeIn：`0<cd<2000 → 1`；`cd>0 且 >=2000 → 20`；否则 3。
- 先对 x=left..8、y=0..6 每格 `min(v+speed, max)`，max= x==left ? 200 : 255。
- 再遍历存活、非 `NotOnGround()` 的 plant：PLANTERN→size4. TORCHWOOD→size1。项目按 ActorId → `Data.Plants` 的 `Id` 判定（P_26=PLANTERN，P_23=TORCHWOOD），未改 actors.json/PlantDefinition。`NotOnGround`：`!snapshot.IsAlive` 跳过；squished 通过 `ActorSceneBridge.TryGetActorState(handle).Squished` 跳过（项目无 bungee 植物状态，W4 无蹦极）。
- ClearFogAroundPlant：fadeOut `0<cd<2000 → 2`；`cd>0 → 40`；否则 6。`aFogOffsetX=(int)((offset+50)/100)`（float→int 截断）；startX=max(plantCol−size−offX,left)，endX=min(plantCol+size−offX,8)，startY=max(row−size,0)，endY=min(row+size,6)。size4：`|dx|<=3 && |dy|<=2 && |dx|+|dy|!=5` → **31 格**（4 个角 (±3,±2) 被排除）；size1：`|dx|+|dy|<=1` → 5 格十字。清雾同样作用于 y=6。
- 清雾窗口随 offset 移动：静态 offset 0 → offX 0（31 格）；offX=2 …；Blover 吹开时 offset=665 → offX=7：Plantern 的清除窗被移到左侧 7 列（正常 5 列的 Plantern 完全移出雾区）→ 吹散期间雾以 +20 回填；雾滑回时 offX 回移，清雾恢复。这是原版行为，探针专门断言（此前我按「清雾一直作用」写错过一次，被探针打回修正）。
- Blover 接口：`LevelRuntime.BlowFogWithBlover()`（设 4000，无条件；不实现气球/音效），另 `SetFogBlownCountDown(int)` 供后续/debug（原版 `'B'` 键=2200）。

## 3. 绘制（`src/Level/LevelScene.Fog.cs` + `LevelLayerZ.Fog`）
- `FogLayer`：`LevelDrawLayer`, `ZIndex=LevelLayerZ.Fog = CursorPreview = 64`，在 `PlantPreviewLayer` 之后 `AddChild`（同 z 后绘）→ 盖住 cursor preview/ghost，低于 `HudLayer` 65。原版 RENDER_LAYER_FOG=500000 > TOP=400000（含 preview TOP−1）、< COIN_BANK/UI_TOP=700000/…；Godot z 限 4096 的压缩栈下没有 64/65 之间的整数，用同 z+兄弟顺序表达。`LevelLayerZ` 其它常量/旧 probe 断言不变。
- 层 `Position = entityOffset`（与 `_entityRoot` 相同：`−StageCameraX + StageShiftFor(BoardShiftX) + shake`）；绘制在 content-root 的 stage 绝对坐标。16:9 由 `WidescreenLayout` 把 800 根居中（root.Position.X=133.33, visible 1066x600）后溢出显示；fog 不用 viewport 像素/WindowGetSize。
- `DrawFog`（原版 7400-7446）：读 `MenuSettings.Acceleration3D`（项目对应 `mApp->Is3DAccelerated` 的 Options 开关，默认 true）：硬件 `images/fog.jpg`（8 列，cel 210×190）；软件 `images/fog_software.png`（3 列，cel 189×144）。对 x=left..8,y=0..6 且 opacity!=0：`look=GridCelLookAt(x,y)`（y%6）；Core `FogRules.DrawCel` 算 `aPosX=x*80+offset−15`、`aPosY=y*85+20`、`phaseX=6πx/9`、`phaseY=6πy/7`、`motion=13+4sin(t/900+phaseY)+8sin(t/500+phaseX)`、`t=(BattleTick %4500)*2π`（BattleTick≡原 mMainCounter：intro 0，battle 每 100Hz +1）、`colorVariant=(int)(255−look*1.5−motion*1.5)`、`lightnessVariant=(int)(255−look−motion)`；软件 `+10,+3`、`col=look%3`、纯白。`DrawTextureRectRegion(tex, dst, srcCol, modulate(CV,CV,LV,opacity/255))`；x==8 同 cel 再画 `+80` 副本。
- `QueueFogRedraw` 在 `_Process` 每帧与其它 board 层一起（仅 StageHasFog 时 Visible/QueueRedraw）。`EnsureLayers` 已创建 FogLayer（在 preview 之后）。

## 4. 素材 / manifest
- `assets_local/generated/startup_slice/images/fog.jpg` ← `work/pvz_research/asset-pipeline/en/images/fog.jpg`（原样复制，SHA `78d56873…e727d9`，1680×190，PIL 实测；`resources.xml:620` cols=8）；
- `.../images/fog_software.png` ← 原样（SHA `5b4b4bf5…ba618`，567×144，`resources.xml:621` cols=3）；
- 顺手 `background4.jpg`（1400×600，199263 B，SHA `856edc08…3cd`）→ probe 真实画 bg4；若 lead 不想本轮带入可删（需同步删 manifest 对应条目）。
- `startup_slice/manifest.json` runtimeAssets 740 → 743（新增 `{kind:"battle_image", path:"images/fog.jpg"}`, `…fog_software.png`, `…background4.jpg`），其他字段未动。`validation.json` 是旧的（原本 passed=false、missing=images/victory_1_1.png、runtimeAssets=740），未重建；如需更新请用原 builder。

> **注**：§5 中旧一轮的时间线数字（sod 2000、roll-in 7950、Battle 10380、headless 33 pass、真窗 59 pass、digest …）已被文末 §6「r141 follow-up」取代：fog 关原版 `mSodTime=0`、`mFogTime=1400` → roll-in 5950、Ready 7950、Battle 9780。其余 fog 公式断言仍成立。

## 5. 测试 / 命令 / 证据路径

| 项 | 结果 | 证据 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.csproj --nologo` | 0 errors | — |
| `dotnet test tests/PVZGodotZP.Core.Tests/…csproj --nologo` | **1630 passed / 0 failed**（含 World4FogR141Tests 37） | — |
| `Godot … -- --validate-data` | exit 0（LEVELS OK, crossIssues=0） | `work/w4-research/r141-fog-probe/validate-data.log` |
| `pwsh tools/fidelity/CoordinateGate.ps1` | PASS 171 files | — |
| `pwsh tools/fidelity/LevelIdGate.ps1` | PASS 152 files | — |
| `R141FogProbe` headless（runtime） | **33 pass / 0 fail** | `work/w4-research/r141-fog-probe/headless.log` |
| `R141FogProbe` real 800×600（runtime+LevelScene） | **59 pass / 0 fail** | `work/w4-research/r141-fog-probe/window-r141-4x3.log`，截图 `runs/r141-4x3_*.png` |
| `R141FogProbe` real 1280×720 (--wide=1) | **59 pass / 0 fail** | `work/w4-research/r141-fog-probe/window-r141-16x9.log`，截图 `runs/r141-16x9_*.png` |
| 跨窗 digest | 4:3 / 16:9 / headless 全等：battle `1EEADC2D5D6561B2`；after `7F4069A2E1BCE9F6`；offsetBits=1015545856；left=5；scene battle 两窗同 | 各 log 的 `R141 DIGEST` |
| `LevelScene --level=1-1 --selftest` | **237 pass / 2 fail**（不是 fog 相关；见下） | `work/w4-research/r141-fog-probe/selftest-1-1.log` |

### selftest 说明
- 失败：`sun click starts flight without adding`、`r14 snapshot captures Battle tick/sun/plant/actions and JSON round-trips`。不在 fog 范围；当前工作区同时被其他代理大量改动（actors/*、ActorSimulation、AudioDirector、capabilities 等）。fog 在 1-1 的 `StageHasFog=false`，新增调用全为 early-return（`DecrementFogBlownCountdown` 在 countdown 恒 0 时无操作，无 RNG 变化）。本代理未改 1-1 相关逻辑；请 lead 在集成态复跑 selftest。

### 探针覆盖（`src/Dev/R141FogProbe.cs`，合成 v3 关卡 `r141-fog-probe`：terrain fog 6行、fog{leftColumn:5}、intro 0..6000、sod 6000..8000、mowerEntry 550、ready 1830（Battle=10380），locked 卡 PLANTERN+TORCHWOOD；Scene 部分通过 `LevelLoader` 外部 override 替换 index 1 并启动真实 LevelScene.tscn）
- 构造 init / intro +1 淡入 / 饱和 cap / 7950 严格 > 才递减 / 7960=199+曲线值 / 8300=165+452.6 / 10000=0 / Battle 10380 countdown0 offset0.0166；
- battle 无事件 offset 冻结；Blover=4000 → 线性 4.98 → max 665；2000/1999/1998 边界；1000 时 offset=166.58、offX=2、清雾恢复；0 时残差；
- 真实 PLANTERN（P_26）在 (6,5)：31 格形状、y=6 清雾、left cap 扣减、连续 −6/回填 +3；第二株直接 spawn 在 (5,2) 验证角格排除（(8,0) 255）；kill 后回填 +3；TORCHWOOD（P_23）在 (7,1) 5 格十字 + 连续 −6；
- Scene：FogLayer 名称/z/树顺序（after preview, below Hud）/Position==EntityRoot.Position/global==root offset；4:3 rootX0、16:9 rootX133.33 visible1066x600，左列 fog stageX=385 两窗相同（screenX=rootX+385）；实际截图：before rollin / rolling in(8300) / rolled in(10000) / battle full fog / Plantern clearing / Blover open / returning(1000) / restored / software 图。
- 软件模式：`MenuSettings.Acceleration3D=false` 时截图 `07_software_fog.png` 显示 fog_software 云；硬件 `fog.jpg` 为原版 8 列 cel 拼贴（与原版一样按 80px 步进重叠，边缘由 look 调色不同形成块状观感——不自行平滑/自绘）。

## 6. 自攻（三法）发现与修复

**A 原版逐函数对照**
1. C++ 重载：第三段 linear 是 float-time 重载 → `FogRules.Curve` 用 float 参数；前两段同式。
2. `UpdateFog` 用递减后的 countdown，offset 用递减前的旧 countdown；`1999` 次 tick 时 offset 仍为 max、下一 tick 才 664.335。探针/单测固定。
3. Blover 期间 `aFogOffsetX=(offset+50)/100=7` 将清雾窗移出 → +20 回填到 255；slide-in 后恢复清雾。最初探针按「清雾一直有效」预计 0，被实际结果打回；核对 7318-7320 后改为按原版行为断言（发现+修正）。
4. roll-in 200 次×10ms=2000ms（不是 200ms）；7950→9950 结束，Battle 10380。初版我误算成 8150，已按 CutScene 每 100Hz −1 修正。
5. `StageHasFog` 不能只看 terrain：4-10 terrain=fog 但 Stormy 无雾；用显式 fog.enabled 数据 + v3 fog-terrain 必填校验解决；未改 4-x 数据/能力。
6. 31 格 vs wiki 57 格：按源码 dx≤3 & |dy|≤2 排除 |dx|+|dy|==5 的 4 角 =31；5 格十字；清雾作用 y=6；left 列 cap 200 后清雾也按 200 起扣。
7. 不门控 `NotOnGround`：squished 通过 ActorSceneBridge.ActorInstance.Squished 跳过；bungee 状态项目暂无（W4 无蹦极）——记录为残余。
8. 源无音效/粒子：DrawFog/UpdateFog/Clear 全函数无 PlayFoley/PlaySample/粒子调用 → 未添加任何自造音效/粒子。

**B 双窗/双速**
1. 800×600 与 1280×720 各跑真实 runtime+LevelScene，同一合成关同一 seed；fog digest / timeline / countdown / offsetBits 全部一致（见上）。
2. 层 Position 随 `entityOffset`（`−StageCameraX + StageShift + shake`），16:9 时 `root.Position.X=133.33`、可见宽 1066；stage fog x 不变、屏幕 x=root+stage。没有 viewport/window API 进入 runtime。
3. 软件/硬件两图切换、截图确认；`Acceleration3D` 默认 true 时用 fog.jpg（8列）。

**C 红队（换法找错）**
- 直接把 countdown 从 4000 走到 0（4000 次 Step 长跑）验证分段无 off-by-one；4500 周期（`Motion(c)==Motion(c+4500)`）；20 个 look 全在 8/3 列内；
- 杀 Plantern 后清雾停止→+3 回填到 255；第二株临时 Plantern 验证角格；plant 放在 left 列左侧（col4）时 opacity 恒 0 的踩坑（已弃用该布局）；
- Blover 后雾恢复 + 再 Plant/J 交互；软件/硬件两资源加载；
- 仅有的残余风险见 §7。

## 7. 残余未证 / 未做（独立验证者请逐项）
- 真实 4-1..4-9 迁移数据未接（按派工），所以没有对真实 4-x 数据跑过 fog；仅合成 `r141-fog-probe`（override index 1）和 Core 合成定义。
- 未与原版 GOTY 实机截图逐像素比对；数值按 PvZ-Portable 可读源码（W4_SCOPE §7 提醒 PvZ-Portable 与 GOTY 可能差异，需真机抽帧二次确认）。
- Bungee 的 `NotOnGround` 分支（项目无 bungee 植物状态）；W4 4-1..4-10 无蹦极。
- `Phase==Won` 的 AwardScreen 期间 project `Step` 早 return，未更新 fog；未核对原版此时场景（不影响玩法）。
- 全量旧 R-probe 未跑（只跑 Core 全套 + 1-1 selftest + 两个静态门禁 + validate-data）；lead 集成时请跑既有门禁。
- `validation.json`/`CURRENT_CAPABILITIES.*` 未由本轮重建（其他代理在改）；`background4.jpg` 是我为 probe 顺手加的，可移除。
- 未 commit（按派工，改动留工作区）。

## 6. r141 follow-up（lead review 三项硬修；覆盖 §5 中旧时间线数值）

### 6.1 StageHasPool 通用水行（fog 行 2/3）
- 原版：`Board::StageHasPool` (8734-8737) = `BACKGROUND_3_POOL || BACKGROUND_4_FOG`；`PickBackground` 1054-1062 对 `BACKGROUND_3_POOL || ZOMBIQUARIUM || BACKGROUND_4_FOG` 给 rows 2/3 `PLANTROW_POOL`；`DrawBackdrop` 5935-5937 用 `StageHasPool()` 调 `PoolEffectDraw(g, StageIsNight())`。故 4-1 fog 行 2/3 是水行（可种 LilyPad/SeaShroom/泳池规则），4-5 迁移为 night 后无。
- 改 `src/Core/BoardGeometry.cs`：`IsWaterRow(terrain,gridY) = HasPool(terrain) && gridY is 2 or 3`（`HasPool` 本就 Pool|Fog）。所有调用方（Battle CanPlant/plantedInPool/水花、Mowers、Waves row filter、Crater、LevelScene 等）自动共享。`LevelScene.DrawPoolWater/DrawPoolCaustic` 门改为 `BoardGeometry.HasPool(_plan.Terrain)`。
- PoolWaterEffect 补 **night** 支持（`PoolEffect::PoolEffectDraw 133-147,235-238,262-271`）：新增 `pool_base_night.jpg`/`pool_shading_night.jpg`（同 alpha mask 合成）与 `pool_night.jpg`；`DrawBaseAndShading/DrawCaustic/Draw` 增可选 `bool isNight=false`（旧调用不变），night → base/shading 夜间图、caustic 顶点 alpha 0x30（day 仍 0xC0/0x80，边界 0x20）。`LevelScene` 传 `BoardGeometry.StageIsNight(_plan.Terrain)`（fog=true，pool=false）。新增公开 `NightReady/LastDrawNight` 供断言。
- 未改 `PARTICLE_POOL_SPARKLY`（`LevelRuntime.Particles.cs` 仍 `TerrainKind.Pool`）：原版 5804 明确只 `BACKGROUND_3_POOL`，不是 StageHasPool。
- 旧测试 `World3PoolR116Tests.WaterRows_ArePoolOnly_Rows2And3` 是错误的 legacy-shortcut 期望（旧断言 `Fog` 无 water row）→ 按原版证据改为 `WaterRows_FollowStageHasPool_PoolAndFog_Rows2And3`（Pool/Fog 2/3 true，其余地形 false；未掩盖，注释引 8734-8737/1054-1062/5935-5937）。Core `World4FogR141Tests.FogWaterRows_FollowStageHasPool_And4xNightTerrainHasNoWater` 也钉住。
- 探针（真实 LevelRuntime + 真窗 LevelScene）：`IsWaterRow(Fog,2/3)=true` 其余 false、`rt.Layout.IsWaterRow(2)=true`；非水生 PLANTERN 种在空水格 (7,3) 被拒；LILY_PAD (6,2) 成 P_17@2；SEA_SHROOM 种在 LilyPad 上被拒（原版 `CanPlantAt 2801-2808` 要求 `aNormalPlant || aUnderPlant` 为空），种在空水格 (7,3) 成 P_25@3；scene `_poolWaterEffect.Ready/NightReady/LastDrawNight=true/FramesDrawn>0/LastDrawnTriangles>0`。截图 `runs/r141-4x3_02_battle_full_fog.png` 可见池水已渲染（蓝），16:9 同。

### 6.2 CutScene mFogTime 1400 → ReadySetPlantStart/BattleStart 后移（通用 fog shift）
- 原版：`CutScene::StartLevelIntro 679-688` 只对首通 adventure aLevel 1/2/4 设 `mSodTime=2000`，其它 `mSodTime=0`（**fog 关无 sod roll**；上一轮合成关写 sod 2000 是错的，已删）。`mLawnMowerTime=550` (725-729)，`mCrazyDaveTime=2500` 当有 Dave 脚本 (828-835)。`mFogTime = TimeFogRollIn − mSodTime − mLawnMowerTime − TimeReadySetPlantStart + 2000` 仅 StageHasFog (837-844) = `1950 − sod − mower`；fog 关 = **1400**。
- `aTimeReadySetPlant = TimeReadySetPlantStart + mLawnMowerTime + mSodTime + mGraveStoneTime + mCrazyDaveTime + mFogTime + mBossTime` (1286)；`aTimeStart` (1419) 同理；快进终点 (985) 同理。`aTimeFogRollIn = TimeFogRollIn + mSodTime + mGraveStoneTime + mCrazyDaveTime` (1251) **不含 mFogTime**。
- 数值：fog 关 (sod0,mower550,Dave0): roll-in 5950 → 200 次−1 → **7950 = ReadySetPlantStart**；BattleStart = 7950+1830 = **9780**（旧代码 8380，+1400）。4-1 首通 DaveShift 2500：roll-in 8450，ReadySetPlantStart **10450**，BattleStart **12280**。
- `Core/FogRules.cs`：新增 `ReadySetPlantStartTick=6000`、`FogTimeTicks(sodTicks, mowerTicks) = 5950 − sod − mower − 6000 + 2000`。`LevelDefinition.Fog.FogTimeTicks`（可选 int?，−10M..10M）→ `LevelPlan.Fog.FogTimeTicksOverride`；validator/interpreter 校验。`LevelRuntime` 构造：`_fogShiftTicks = StageHasFog ? override ?? FogRules.FogTimeTicks(sodTicks, mowerEntryTicks) : 0`；`_lawnEndTick = 原值 + _fogShiftTicks`（`_readyStartTick=_lawnEndTick`，`_battleStartTick=readyStart+readyDur` 自动后移），fog roll-in 公式仍 `5950+sod+grave+dave`（不含 shift）。`FogShiftTicks/LawnEndTick/BattleStartTick` 暴露给探针。`SkipIntro` 快进 reset 不变。
- 探针新时间线：5950 仍 count200/offset665（严格 > 才递减）；5960=199；6100=185+intro曲线；**7950 count0 offset≈0.0166 Phase=ReadySetPlant LawnEndTick=7950 BattleStartTick=9780 FogShiftTicks=1400**；**Battle 到达 TimelineTick=9780 BattleTick=0**；场景部分同样 5950/6100/8000(Ready)/9780(Battle) 断言。
- 新 digest（headless/4:3/16:9 全等）：battle `F4C94990584C30EA` timeline=9780 battleTick=0 offsetBits=1015545856；after `680669F1E4DD841E` battleTick=4144 timeline=9780。

### 6.3 Fog house game-over art（进家/丢脑子）
- 原版 `Board::DrawHouseDoorBottom 6686-6695`：`BACKGROUND_4_FOG → IMAGE_BACKGROUND4_GAMEOVER_INTERIOR_OVERLAY, (-172,246)`；`DrawHouseDoorTop 6698-6709`：`BACKGROUND_4_FOG → IMAGE_BACKGROUND4_GAMEOVER_MASK, (-173,133)`。
- `LevelScene.HouseGameOverArtFor` 增 `TerrainKind.Fog => background4_gameover_interior_overlay.png @(-172,246) / background4_gameover_mask.png @(-173,133)`（同一 helper 被 DrawStage 的 interior overlay 与 DrawHouseDoorTop mask 用）。
- 新素材原样拷贝：overlay 11,906 B 50×200 SHA `588ff266…cf1a`；mask 39,484 B 184×341 SHA `c13373bc…6b46`；另 night pool 3 张：pool_base_night.jpg 31,230 B 721×162 `03718cd2…b2f2`；pool_shading_night.jpg 1,740 B 721×162 `3c79ab59…72ca`；pool_night.jpg 36,964 B 720×159 `6e6db61d…8087`。manifest runtimeAssets 743→**748**。
- 探针反射 `HouseGameOverArtFor(TerrainKind.Fog)`：InteriorOverlay/Mask 名、InteriorPosition=(-172,246)、MaskPosition=(-173,133)、两纹理加载 (50,200)/(184,341)。

### 6.4 follow-up 验证（本轮重跑）
| 项 | 结果 |
| --- | --- |
| `dotnet build PVZGodotZP.csproj --nologo` | 0 errors |
| `dotnet test tests/PVZGodotZP.Core.Tests/... --nologo` | **1653 passed / 0 failed**（含新 fogTimeTicks/water tests；改了 World3PoolR116 旧错误期望并注明证据） |
| `godot --headless --path . -- --validate-data` | exit 0：LEVELS OK levels=50 … crossIssues=0 |
| CoordinateGate / LevelIdGate | PASS 171 / PASS 152 |
| R141FogProbe headless | **35 pass / 0 fail**（`work/w4-research/r141-fog-probe/headless.log`） |
| R141FogProbe real 800×600 | **63 pass / 0 fail**（`window-r141-4x3.log`；截图 `runs/r141-4x3_*.png`） |
| R141FogProbe real 1280×720 `--wide=1` | **63 pass / 0 fail**（`window-r141-16x9.log`；截图 `runs/r141-16x9_*.png`） |
| 跨窗 digest | battle `F4C94990584C30EA` / after `680669F1E4DD841E`，headless/4:3/16:9 全等 |

### 6.5 follow-up 自攻 / 残留
- **自攻发现并修**：① fog 关原版无 sod（初轮合成关误写 SodRoll 2000，导致 roll-in 错到 7950；删掉后 5950）；② 我最初让 SeaShroom 种在 LilyPad 上 → TryPlant false，回查 Board::CanPlantAt 2801-2808（SEASHROOM 要求无任何 under/normal plant）确认原版就是拒绝，改为「LilyPad 上拒绝、空水格接受」；③ Chooser 确认后 Phase 已是 LawnLay（不是 Intro）—— roll-in 断言放宽为 `Intro or LawnLay`（两者在原版同属 SCENE_LEVEL_INTRO，offset 用同一 intro 分支）；④ 原版 `mFogTime` 可为负（sod>1950 时），FogRules 保留负值能力并测 −600。
- **未做/未证（follow-up）**：① 4-1 首通 DaveShift 2500 的整条 runtime 只做纯公式断言（6000+2500+550+1400+1830=12280），未用真实 Dave 数据跑（Dave 数据/迁移由他人负责）；② `PoolWaterEffect` 的软件渲染路径（原版 135-146 `!Is3DAccelerated` 用 `IMAGE_POOL_NIGHT`/`IMAGE_POOL`）仍未实现（项目池水本来就只有 3D mesh；`pool_night.jpg` 已备素材）；③ `intro.music.fadeOutStartTick` 等数据 tick 是否含 fog shift 由迁移数据决定（原版 ready 处 fade 在 aTimeReadySetPlant=7950；数据须写 7950 或相应值），本轮不改数据；④ 未重跑全量旧 R-probe/golden；1-1 selftest 上轮 237/2 失败仍未归因到 fog（未在本轮重跑）。

## 7. r141 F1 修复（独立视觉验证：16:9 雾右缘 18.3px 缺口）

- 复核 `docs/INDEPENDENT_REVIEW_VISUAL_R141.md` F1：原版 4:3 `Board::DrawFog` 对 x==8 格画一份 +80 副本 → 3D 最右 8*80−15+210+80=**915**（软件 904）；1280x720 项目内容可见 span 右缘=800+133=**933**（逻辑 visible=1066×600，root offset 133），915<933 留缺口。
- 修复（纯呈现，不改网格/玩法/时序）：`Core/FogRules.cs` 新增 `RightColumnCopyCount(lastColumnBaseX, celWidth, visibleRightEdge)` + `RightColumnCoveredRight(...)`，`DrawCel(..., rightCopyIndex=1)` 支持第 n 份副本 `posX += 80*n`（同 cel/同 tint/同 alpha；旧 `duplicate:true` 默认 n=1 不变）。`LevelScene.Fog.DrawFog` 仅在宽屏溢出时（`WsSpan().End.X > ReferenceWidth+0.01`）以雾层本地坐标 `visibleRightLocal = WsSpan().End.X − fogLayer.Position.X` 计算副本数：拷贝 1 仍是原版 x==8 +80；拷贝 2(+160)、3(+240)… 直到覆盖可见右缘。**4:3 永远 copies=1、公式/绘制列表逐像素不变**；额外副本只用原 x=8 的 look/cel/tint，不读 viewport 参与任何玩法（仅呈现 cover；`FogRules.Columns` 仍=9）。
- 16:9 战斗（camera0, offset≈0.0166）：hardware base=625.0166 → copies **2** → covered 995.0166 ≥ visibleRightLocal 933；software base=635.0166(+10) → copies **2** → covered 984.0166 ≥ 933；单副本仅 915.0166/904.0166 均 < 933（证明 F1 缺口与修复）。16:9 intro camera=380 时 visibleRightLocal=1313 → hardware 6 / software 7 份（纯规则断言）；Blover offset 665 → 1 份已覆盖。
- 探针 instrumentation（private，仅用于断言的呈现量）：`LevelScene._lastFogRightCopyCount` / `_lastFogCoveredRightX`；`R141FogProbe` 双窗断言 4:3 copies=1 covered=915.0166（原样），16:9 copies=2 covered=995.0166≥933、单副本 915.0166<933；software 16:9 copies=2/984.0166、4:3 copies=1/904.0166。
- 核心测试新增：`WideVisibleRight_933_33_NeedsSecondLastColumnCopy_While4x3StaysOriginalOneCopy`（含 4:3 800/16:9 933.33 与 933 实际值、intro/camera、Blover offset、1920x1080 同逻辑 span）与 `RightCopyIndex_RepeatsLastCelAt80Step_WithSameColourAndCel_LogicColumnsUnchanged`。
- 验证重跑：build 0 errors；Core 全量 **1806 passed / 0 failed**；`--validate-data` exit0（LEVELS OK crossIssues=0）；CoordinateGate PASS（185 files）/ LevelIdGate PASS（166 files）；R141FogProbe headless **35/0**、真窗 800×600 **66/0**、1280×720 wide **66/0**；digest 三态全等 battle `F4C94990584C30EA` / after `680669F1E4DD841E`；截图 `runs/r141-16x9_02_battle_full_fog.png` 目视右缘已由第 2 份 x=8 副本覆盖（右侧原亮边消失）。
- 注：项目实测 `visible.X=1066`（非 1066.667 的浮点理论值）→ rootX=133、visibleRightLocal=933.0；证明里同时用 933 与 933.3333 两种边界，修复均覆盖。
- 残留：只验证 16:9 战斗 camera0 截图；16:9 intro camera≠0 的副本数只做纯规则断言，未逐帧截图；此延伸不改 4:3 主战斗绘制。


## r141 用户追报修复：硬件雾漏用 fog_.jpg alpha 蒙版（“边缘太生硬/又犯了泳池的错”）

- 用户指出测试中的雾边缘是生硬矩形格块，原版并非如此。对照原版资源表 `resources.xml` `<Image id="FOG" path="fog" cols="8"/>`：PopCap 的 32-bit 图像使用 **RGB jpg + 同名`_`灰度蒙版** 约定（与 pool_base/pool_base_ / pool_shading/pool_shading_ 同族，见 PoolWaterEffect 的 r118 修复）。`asset-pipeline/en/images/fog_.jpg` 1680×190，白色云雾形状/黑色背景；`fog.jpg` 只是 RGB 云噪声；软件 `fog_software.png` 本身就是 RGBA（alpha0..255）。
- 我们之前只加载 fog.jpg 直接画 → 整块 210×190 不透明矩形，形成硬边棋盘格。**§上文“块状观感即原版，不自行平滑”的判断错误，收回。**
- 修复：`assets_local/generated/startup_slice/images/fog_.jpg` 从研究包原样复制并在 manifest.runtimeAssets 登记；`LevelScene.Fog.ComposedHardwareFogTexture()` 一次合成 RGBA：R,G,B=fog.jpg；A=fog_.jpg 的灰度；缓存。`DrawFog` 的 hardware 路径使用合成纹理（software 直接用原 RGBA png）。宽屏右缘副本逻辑不变（现在延伸的是带 alpha 的云朵，不是硬块）。
- 回归：R141FogProbe 新增 comp 纹理 alphaRangeOk检测（1680×190，min<40,max>240）；800x600/1280x720 均 **66/0**；截图 `runs/lead_fogalpha_43/lead_fogalpha_43_02_battle_full_fog.png` 与 `...169` 确认云朵软边。Core 1811→（若加测）保持；其它数值/digest 不变。
