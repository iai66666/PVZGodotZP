# W5-M2 第十轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m2-review10-data`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review10`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`a8604535d972648958ad46ea4bad22d4b4865e98`（`a860453`，仅第九轮三席 PASS 的 docs）。开工 `git status --short` 为空；本席未改 production/test、未 commit，仓内只新增本报告。
> 仓外产物在 `D:\all\项目\DSH工作区\work\w5-m2-review10-data-r141`、`runs\w5r10data_*`、`work\runs\w5r10off*`（下文相对 `D:\all\项目\DSH工作区`）。原版对照 = `work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。
> 已读：`docs\FIDELITY_GATES.md`、`WORLD5_SCOPE.md`（首通/replay deferral/5-2 条款）、`W5_M2_R93`–`R99` 全文、`INDEPENDENT_W5_M2_REVIEW1..9_{DATA,MECH,VISUAL}_R141.md` 的结论/FAIL/关键段、`W5_M1_R49..R93` 各轮标题/结论摘要。范围：只验 5-2 / 5-1 边界 / 近期改动；首通范围；W5 finished-adventure replay 按 W5_SCOPE/R96 明确 deferred；不重扫 pre-4-1 与 W4 旧全量。

## 0. 结论（先给 lead）

**FAIL — 新发现 2 个同属“5-2 街景预览 BUNGEE”的产品级交互/预览缺陷（800×600 与 1280×720-Wide 均复现，首通 5-2 真实可达）：**

| 编号 | 级别 | 摘要 | 证据 |
| --- | --- | --- | --- |
| **R10-DATA-01** | **中（预览 / 交互）** | **BUNGEE 预览错误套用通用 42×115 hit rect，且重叠时按项目子节点先后取“最后命中”，不是原版类型专属 rect + 最大 mY。** 结果：① 原版可点击的 Bungee 左右翅/手臂区域项目无 hover、无图鉴点击；② seed 20261277 的 Bungee/Buckethead 重叠区，项目真点击打开 **Bungee** 图鉴，原版按 `mY` 应打开 **Buckethead**。 | §1；`runs\w5r10data_800c\run.log:168,171,174,242,248-251`；`...1280c\run.log:168,171,248-251` |
| **R10-DATA-02** | **中低（预览悬停）** | **BUNGEE 预览 tooltip 未走源 `Board.cpp:3273-3276` 的 BUNGEE 特判，且水平定位继承了错误 rect。** 真 hover 实测 top=155、x 比源偏右22px；源 `mY=aZombie->mY` 应 top=50（800 x=560/实测582；1280 x=693/实测715）。 | §2；`800c\run.log:253-255`；`1280c\run.log:253-255` |

**新 FAIL=2（根因独立：hit rect/命中顺序；Bungee tooltip 特判），不自称 PASS。** 这两个缺陷此前未被发现：R7 只把该重叠记作“源公式允许的预览排布，不计 FAIL”，R9 在 Bungee 预览测 hover/点击时用项目自己的 `ChooserPreviewZombieAt` 找点（所以只验证了项目内部自洽，且其 y=57 点也不保证在原版 Bungee rect 内——取决于当时的 cutscene altitude）；均未逐类型对原版 `mZombieRect`、`ZombieHitTest` 优先级与 Bungee tooltip 特判。本席换此新角度得到确定性矛盾。

**已 fresh 复跑为绿的既有范围：**官方 `R93W5M2Probe` 800/1280-Wide 各 **93/0**、`R49W5M1Probe` 各 **144/0**（VALUES 91/0，5-1 边界的 25 盆/奖励/路由等保持）。官方固定 seed 探针和 R9 的固定种/夹具不会覆盖上述 seed20261277 重叠区，故这些绿不是对本案的反证。

## 1. R10-DATA-01 — Bungee 预览 hit rect / 重叠命中优先级错误

### 1.1 原版证据（逐行）

- `Zombie.cpp:204` 默认 `mZombieRect = Rect(36, 0, 42, 115)`；**`Zombie.cpp:338` 在 BUNGEE 分支显式覆盖 `mZombieRect = Rect(-20, 22, 110, 94)`**。
- `Zombie.cpp:8305-8322` `GetZombieRect()` 将 rect 偏移 `(mX, mY + aDrawPos.mBodyY)`。对 Bungee，`GetDrawPos` 在 `:6148-6158` 置 `mBodyY=-mAltitude`；切场景预览阶段 `PHASE_BUNGEE_CUTSCENE` 的 `Update` `:1389-1396` 把 altitude 设为 `PvzpAnimateCurve(200,0,mPhaseCounter,40,0,CURVE_SIN_WAVE)`，即 **0..40**。
- 因此 800 的 seed20261277 中 Bungee `State=(950,50)` 的原版 rect 是 **世界 x 930..1040，y=(72-altitude)..(166-altitude)**（所有 altitude 的公共带 x930..1040、y72..126）；而项目打印的 rect 是世界 `[986,50..1028,165]`。
- `Board.cpp:3043-3064` `ZombieHitTest` 对所有含点存活僵尸用 `if (aRecord==nullptr || aZombie->mY > aRecord->mY)` 选 **mY 最大**，不是选择后绘制/后遍历者。
- 调用点 `SeedChooserScreen.cpp:1024-1033`：预览命中（非 REDEYE_GARGANTUAR）→ `SOUND_TAP` → `DoAlmanacDialog(...)->WaitForResult(true)`。所以命中对象和可点区域直接影响真实图鉴入口。

### 1.2 项目根因

- `src\Core\SeedChooserLayout.cs:83-92,371-373`：注释按默认 `Zombie::GetZombieRect (mPosX+36,mPosY,42x115)` 写死一个 **所有 preview 共用** 的 `PreviewZombieScreenRect(actorX,actorY,camera)`，没有按 zombie type 查 rect；BUNGEE 的 (-20,22,110×94) 和 altitude 都没传入。
- `src\Level\LevelScene.SeedChooser.cs:1618-1633` `ChooserPreviewZombieAt` 遍历 `ActivePreviewActors()`（子节点/出生序），每次命中都赋值 `hit=actor`，注释“Later children draw on top; keep the last overlapping preview zombie”。这是 draw order，不是源 `ZombieHitTest` 的 `max mY`。
- 工具提示/点击命中使用同一错误函数（`:843`、`:1603-1615`），故同一个根因同时影响 hover、图鉴、tooltip 锚点。

### 1.3 真窗复现（fresh scratch，seed 20261277，真实 Pointer，双窗）

固定条件：复制真实 post-5-1 形状 profile `R175Win_r2_chain_r175_800.json`（Name=R175Win, Level42, Unlocks35, AdventureFinished=false）到各 run；fresh 5-2 自然 Intro→Chooser；800c `:88,164` / 1280c 同号均到 `at=4250 ui=Interactive bank=0 handles=11`。seed20261277 波表 20 条，11 preview（`:166`）：ZOMBIE×6, CONEHEAD×2, POLE_VAULTING×1, **BUCKETHEAD@(940,62)**, **BUNGEE@(950,50)**。800 StageCameraX=380，1280=247。

| 检查 | 800×600 实测 | 1280×720 Wide 实测 |
| --- | --- | --- |
| 项目 Bungee rect（world） | `[986,50..1028,165]`；宽42 | 同左（相机只平移 x） |
| 原版 Bungee rect（world，alt0） | `[930,72..1040,166]`；宽110；所有 altitude 公共 y72..126 | 同左 |
| 重叠公共点（所有 altitude 都在原版 Bungee 内，且同时在 Bucket rect 与两项目 rect 内） | world **997,99** → local **617,99**，见 `:170-171` | world 997,99 → local **750,99**，见 `:171` |
| 原版 `ZombieHitTest` 命中 | 两点都含：Bucket mY=62 > Bungee mY=50 → **BUCKETHEAD_ZOMBIE** | 同左 |
| 项目 `ChooserPreviewZombieAt` | **BUNGEE_ZOMBIE**（最后子节点）`:171` | **BUNGEE_ZOMBIE** |
| 真实 `Viewport.PushInput` down/up 同点 | `LEVEL chooser ALMANAC preview click type=20 id=BUNGEE_ZOMBIE pos=(617.0,99.0)`；`open=True selected=20 name='Bungee Zombie' expected=4`（Buckethead legacy index 4），`:174,242` | 同 `selected=20`，`:242`（截图见 §4） |
| 源可点而项目漏掉的点 | world **940,95** → local **560,95**；在原版 Bungee x930..1040、y32..166 内部，**不在任何项目 preview rect**（`:248`） | world 940,95 → local **693,95**；同漏（`:248`） |
| 该点真 hover | `_chooserLastTooltipRect = (0,0),(0,0)`，无 tooltip（`:249`） | 同无 tooltip（`:249`） |
| 该点真 click | `IsInLevelAlmanacOpen=False`，无图鉴（`:251`） | 同（`:251`） |
| Bungee 独占控制点 world(1025,100)（不在 Bucket 内，原版/项目均只命中 Bungee） | 真 click `selected=20`，图鉴正常打开（`:252,257,306`）→ 证明确实是 rect/命中错误，不是 Almanac 故障 | 同（`:252,306`） |

截图 01（`w5r10data_800c_01_overlap_click_project_opens_Bungee_Zombie.png`）目检/探针读取：选中的是第21个 Bungee 缩略图，右栏标题 **Bungee Zombie**。不是源 `ZombieHitTest` 应选的 Buckethead。800 与 wide 的截图分别与 R9 的 Bungee Almanac 800/1280 截图 SHA256 完全相同（`3AD67435…` / `3B029961…`），说明 R9 当时“点 Bungee 成功”的点确实进入了同一项目行为；R9 没验证重叠源优先级，故该现象未被记为 FAIL。

### 1.4 影响与定级

首通 5-2 该 seed 可合法出现 11 个 preview（10 只是容量基数不是硬上限；R7 OBS 已说明），重叠是源版允许的布局；问题在于项目如何裁决重叠及 Bungee 边界。用户 hover 到 Bungee 左半（视觉上就是 Bungee 抓手臂）无任何提示；点击该区没反应；点重叠区看到的是 Buckethead 区域却弹出 Bungee 图鉴。不是数值/战斗阻断，但属于可复现的预览交互错误与源行为不等价（FIDELITY_GATES G4/“不能近似”），定 **中**，应打回修复。**不是既有 OBS 重报**：R7 OBS 只说“重叠合法、不计FAIL”，没有声称项目命中选择与源一致；本席给出源优先级决定的新反例。

## 2. R10-DATA-02 — Bungee 预览 tooltip 特判缺失、锚点错位

**源**：`Board.cpp:3270-3276` 先用 `aRect=GetZombieRect()` 算 `mX=aRect.width/2+aRect.x+5`、`mY=aRect.height+aRect.y-10`，随后 **BUNGEE 专属覆盖 `mToolTip->mY = aZombie->mY`**（本 seed Bungee `mY=mPosY=50`）。`ToolTipWidget::Draw`（`Lawn\ToolTipWidget.cpp:175-197`）在 `mCenter=true` 时 x 减宽度一半，y 直接取 `mY`（仅按上下界 clamp），所以源 tooltip 应位于 **top=50**，中心 x 来自 Bungee 真实 rect：`aRect.x=950+(-20)=930`，`930+110/2+5=990`（世界坐标），800 内容屏幕中心 x=990−380=610 → left=610−100/2=**560**；1280 中心=990−247=743 → left=**693**。
**项目**：`LevelScene.SeedChooser.cs:1736-1749` 只看 `SeedChooserLayout.PreviewZombieScreenRect` 的 uniform 输出，`x=zx+zw/2+5−width/2`、`y=zy+zh−10`，**没有 BUNGEE 分支**。因此：
- 800 真 hover（独占控制点 world1025,100，local645,100）实测 `_chooserLastTooltipRect=(582,155),(100,27)`；源 expected (560,50,100,27)，**x+22 / y+105**。
- 1280 wide 真 hover 实测 `(715,155),(100,27)`；源 expected (693,50,100,27)，**x+22 / y+105**（offset=133 下本地坐标；整框仍可见，故不是 clamp 造成）。
- 截图中 800 的 tooltip 位于 Bungee 身下、约压到另一位 preview 的位置，非源顶部特判；见 `runs\w5r10data_800c\..._03_bungee_tooltip_control.png`。文字/框大小（Bungee Zombie / click to view，100×27）正确，仅锚点违背源；定级 **中低**。由于 Bungee 在 5-2/5-1 均为真实可达 preview 类型，不是理论。

## 3. 数据 / 回归 / 本轮没有做的

- **官方回归（scratch 同源构建实跑，非引用作者数）**：
  - `work\runs\w5r10off_800\run.log:1754` → `R93M2 SUMMARY tag=w5r10off_800 wide=0 pass=93 fail=0`，exit0，2108 行，SHA256 `9D1DEFFA…D28E82`。
  - `work\runs\w5r10off_1280\run.log:1762` → `wide=1 pass=93 fail=0`，exit0，2114 行，SHA256 `7A0FF842…6955E6`。
  - `work\runs\w5r10off51_800\run.log:536` VALUES `pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；`:2425` SUMMARY `pass=144 fail=0`，exit0，3094 行，SHA256 `FF070676…5F76A1`。
  - `work\runs\w5r10off51_1280\run.log:536,2425` 同 VALUES / `pass=144 fail=0`，exit0，3091 行，SHA256 `285D11CE…328BA7`。
  - 说明：官方 runner 副本不改主仓，仅路径改到本席 scratch；不带 `--locale=en` 覆盖（沿用 R7–R9 的同一已知工具事实，避免官方 probe 内 CN 段假 FAIL）。故不把默认 `-Locale en` 路径写成通过。
- **本席独立探针**：`work\w5-m2-review10-data-r141\scratchproj\src\Dev\W5Review10DataR141Probe.cs`（新增，未动 production），`.tscn`；scratch 由 R9 scratch 复制并加本席 probe；`dotnet build PVZGodotZP.sln -c Debug` → **0 errors / 160 warnings**（`scratch-build3.log`；probe cs SHA256 `8C06FB0D…A3B2`）。`run-scratch10.ps1` 用真实窗口 800×600/1280×720、`Engine.TimeScale=0`、真实 `Viewport.PushInput` pointer。
  - `runs\w5r10data_800c\run.log`：exit1（本席探针按源比较，7 条应失败），12 PASS / 7 FAIL，443 行，SHA256 `BC210C64…C5B2`，`:312 R10D SUMMARY tag=w5r10data_800c wide=0 pass=12 fail=7`。
  - `runs\w5r10data_1280c\run.log`：exit1（同上），12 PASS / 7 FAIL，442 行，SHA256 `2F303905…811C`，`:312 ... wide=1 pass=12 fail=7`。
  - 7 条 FAIL 全部归因于上述 2 个根因：P2 静态 rect 不合；01a/01a-real 重叠候选/真实图鉴；01b/01b-real 源可点区缺 hover/click；01c×2 Bungee tooltip Y/X。**不是 7 个独立产品 bug，也不把探针检测到 bug 的 exit1 记为测试基建失败。** 12 PASS 包含 W0/R1/R2/R3、P1/P3/P4/P5/P6 与 3 次截图。
- **未跑/不宣称**：Core/golden/selftest/validate-data/capability/CoordinateGate/LevelIdGate（本席聚焦数据/交互/预览，未取得本轮这些 fresh 绿，不引用作者数字充当自测）；未做 HD/1920×1080/CN/听感；未自然打完 20 波（新增问题在 Intro→Chooser 的预览交互即可复现，不需战斗）；未重扫 pre-4-1/W4 旧全量；W5 finished-adventure replay 按 R96/W5_SCOPE deferred，不以此 fail 或 PASS；未验 5-3+。

## 4. 证据索引 / 复现

- **核心代码锚（HEAD）**：`src\Core\SeedChooserLayout.cs:83-92,370-373`（uniform hit rect 常量/公式）；`src\Level\LevelScene.SeedChooser.cs:835-852,1600-1633,1705-1750`（图鉴点击、hover、命中 keep-last、tooltip anchor）；`src\Core\SeedChooserLayout.cs:96-110`。
- **原版锚**：`Lawn\Zombie.cpp:204,338,1389-1396,5902-6165（6148-6158）,8305-8322`；`Lawn\Board.cpp:3043-3064,3223-3276`；`Lawn\Widget\SeedChooserScreen.cpp:1024-1033`；`Lawn\ToolTipWidget.cpp:175-197`。行号基于 `work\pvz_research\_src\PvZ-Portable\src`。
- **截图（均本席 fresh 截图，800/wide 目录）**：
  - `runs\w5r10data_800c\w5r10data_800c_01_overlap_click_project_opens_Bungee_Zombie.png` SHA256 `3AD6743535754C9A95B573CE70FFDE67CA423D1BD88CE306DC29DA1FD7127B54`；1280 `..._01_overlap_click_project_opens_Bungee_Zombie.png` `3B0299617F78B6D14BD044C1E2DA1B22E27F93373DD0B9009D7503785F55E5B3`（目检右栏 Bungee Zombie，非 Buckethead）。
  - `..._02_source_bungee_hit_area_project_no_tooltip.png` 800 `E757573F…66EC7`、1280 `5AE61EB3…26543`（世界(940,95)无 tooltip）。
  - `..._03_bungee_tooltip_control.png` 800 `46D05BAF…27CA`、1280 `EA6ECDAD…E124`（独占控制点世界(1025,100)，tooltip 位于项目 y155；源 top50/x560）。
- **复现命令**（仓外 scratch；本席未改主仓产品）：
```powershell
pwsh -NoProfile -File work\w5-m2-review10-data-r141\run-scratch10.ps1 -Tag w5r10data_800c -Res 800x600 -Seed 20261277 -TimeoutSec 300
pwsh -NoProfile -File work\w5-m2-review10-data-r141\run-scratch10.ps1 -Tag w5r10data_1280c -Res 1280x720 -Wide -Seed 20261277 -TimeoutSec 300
pwsh -NoProfile -File work\w5-m2-review10-data-r141\r10-official-nolocale.ps1 -Tag w5r10off_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 300 -NoBuild
# ...其余三窗同 R9/R10 runner 用法；见 work\runs\w5r10off*
```
- 主仓边界：未改 production/test、未 commit；本报告落盘后收尾 `git status --short` 应该仅本文件（若并行席新增其它报告则一并存在，本席未读/未改并行文件）。**最终判定：W5-M2 第十轮数据 / 交互 / 预览，审定 HEAD a860453，首通范围：FAIL；新 FAIL=2（R10-DATA-01 hit-test/Bungee rect；R10-DATA-02 Bungee tooltip 特判），800×600 与 1280×720-Wide 双窗均复现。**
