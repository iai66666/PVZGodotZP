# W5-M3 第四轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m3-review4-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review4`。
> 项目：`D:\all\项目\PVZGodotZP`；审定基线 **HEAD=`621bdb6ee25feea9b82511f012f79ef0168b7b42`**（`621bdb6`，W5-M3 第三轮 FAIL 全修 / R108）。开工 `git status --porcelain` 为空；本席只读 production/test/data、未 commit；仓内只新增本文件。
> 仓外证据根=`D:\all\项目\DSH工作区`（下文相对此根）；原版对照=`work\pvz_research\_src\PvZ-Portable\src`（下称“源”）。

已读/核对：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §2.0–§2.4、§3.1、§6、§8（首通范围、W5 finished-adventure replay deferred）；`docs\W5_M3_R105.md`–`W5_M3_R108.md` 全文；`INDEPENDENT_W5_M3_REVIEW1..3_{VISUAL,MECH,DATA}_R141.md` 的结论/FAIL 与 VISUAL 全文；`W5_M2_R104.md`；`INDEPENDENT_W5_M2_REVIEW15..17_VISUAL_R141.md` 的结论/方法；R107→R108 生产 diff（`git diff 96e94cc..HEAD -- src`）全部；源 `Lawn/Zombie.cpp` 6748–6838（StartWalkAnim/StopEating/CheckIfPreyCaught）、`Zombie.cpp` 6247–6295（DrawButter）；`src\Actors\WalkerComponent.cs`、`LadderComponent.cs`、`Presentation\Actors\PlantZombieActors.cs`、`ActorSprite.cs`。

范围：只验 **5-3 / 5-2 / 5-1 / R107→R108 近期改动**；**首通**范围；W5 finished-adventure replay 按 WORLD5_SCOPE/R96 明确 deferred，不作判定；未重扫 4-1 之前 / 第四大关旧全量。

## 0. 结论（先给 lead）

**FAIL（W5-M3 第四轮 视觉 / 坐标 / 宽屏席，审定 HEAD 621bdb6，首通范围）— 新视觉产品 FAIL = 1 条：`W5-M3-R4-VIS-01`（低，G2 动画衔接：搬运梯子的 Z_22 吃完非梯目标恢复行走，R108 把原本的 20-tick blend 变成硬切 0）。**

| ID | 严重度 | 一句话 |
| --- | --- | --- |
| **W5-M3-R4-VIS-01** | 低（G2，动画过渡；不影响玩法/坐标/宽屏） | R108 把 `WalkerComponent.TickActions` 的 Attacking→无食物→Walking（carrying）从内联 `PickRandomSpeed+RollWalkAnimation` 改成调用共享 `StartWalkAnim`；该函数在 carrying 分支无条件 `actor.WalkHardCutPending=true`，presentation 因此以 `walkBlend=0` 硬切 `anim_laddereat`→`anim_ladderwalk`，而源 `StopEating → StartWalkAnim(20) → PlayZombieReanim("anim_ladderwalk", LOOP, theBlendTime=20, 0)` 要求 **blend 20**。5-3 中 Z_22 搬运时吃向日葵/非梯植物/空花盆，目标死亡或消失即触发。 |

- **第三轮唯一 VIS FAIL `W5-M3-R3-VIS-01` 的 R108 修复经本席独立像素复核 PASS**：fresh 800 截图全图模板匹配黄油 top-left=**(667,362)**（预期世界坐标 666.9911,361.96518），fresh 1280-Wide 降采样 1066×600 后 top-left=**(800,362)=内容根 133+(667,362)**；第三轮同一法是 (682,354)，本轮正好移回 (−15,+8)=−VisualRootOffset（§3）。
- **官方三探针双窗 fresh 本席实跑全绿**：`R105W5M3Probe` 800/1280 各 **66/0**；`R93W5M2Probe` 800/1280 各 **136/0**；`R49W5M1Probe` 800/1280 各 **144/0**、`VALUES` 91/0、digest 同（§1）。
- 除 `W5-M3-R4-VIS-01` 外，未发现新的视觉/坐标/宽屏产品 FAIL（§4）；R108 其余改动为 RNG 顺序/音频/状态门，无屏幕像素参与玩法。

## 1. 本轮 fresh 官方双窗证据（本席实跑）

Runner=`work\r142-chooser-rerun.ps1`；R93 的 CN-profile 段需要 profile 自带 zh-Hans，故用前轮同口径 locale-neutral 副本 `work\r142-chooser-rerun-r13data.ps1`（与官方只差删除 `--locale/--lang` 两行，见 §5 OBS-01）。Godot 全部 `--mute`。800 首跑触发 fresh `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly`：**0 errors / 168 warnings / 22.05 s**（`runs\w5m3r4vis_800\build.log`，86 B，SHA256 `5B051AA70783D36ED1DF04E62B7E569B3F24BEA41B05E20CEBFC5D3AF4842FA2`）；其余 5 跑 `-NoBuild` 复用同一 fresh DLL。

| 检查 | 结果 | 证据（相对 DSH工作区） |
| --- | --- | --- |
| `R105W5M3Probe` 800×600 | exit0；**66 pass / 0 fail**；717 行；5 PNG；SHA256 `137867B7B3F9A5AEB1A5EC2383B79870570AA60D557043345055381E785E86DC` | `runs\w5m3r4vis_800\run.log`；SUMMARY `:555`；`:32` root=(0,0) 800×600 visible=800×600 |
| `R105W5M3Probe` 1280×720-Wide | exit0；**66 pass / 0 fail**；715 行；5 PNG；SHA256 `6D0973DA706C46205F02B3555659F97F394E6030C90378622F48BA6FC3D47169` | `runs\w5m3r4vis_1280\run.log`；SUMMARY `:555`；`:32` root=(133,0) 800×600 visible=1066×600 |
| `R93W5M2Probe` 800×600（locale-neutral runner） | exit0；**136 pass / 0 fail**；3947 行；24 PNG；SHA256 `B026AFD1EB1811601598BDE9E85B1577ED34F7C40BEE61438B05E782EE1586DA` | `runs\w5m3r4vis_m2n_800\run.log`；SUMMARY `:3160` |
| `R93W5M2Probe` 1280×720-Wide（同上） | exit0；**136 pass / 0 fail**；3953 行；24 PNG；SHA256 `C2096942975BC30D46A882A2648E50CCFAE65A5D3923FA91683DEB4CB7E73EC1` | `runs\w5m3r4vis_m2n_1280\run.log`；SUMMARY `:3168` |
| `R49W5M1Probe` 800×600 | exit0；**144 pass / 0 fail**；`VALUES` **91/0**（potCount=25、awardSeed=FLOWER_POT、savedLevel=42）；digest `9C054AD5209480E2` len1068；3083 行；37 PNG；SHA256 `AEB638F819F7B69E64F32DA4CFC57D7816BD18E3D9BE6F922046CF46DADE7F73` | `runs\w5m3r4vis_m1_800\run.log`；VALUES `:536`、DIGEST `:537`、SUMMARY `:2414` |
| `R49W5M1Probe` 1280×720-Wide | exit0；**144 pass / 0 fail**；`VALUES` **91/0** 同值；同 digest；3080 行；37 PNG；SHA256 `6A1BDBE0123325A4127AE6EB729E95FCEBC70D6B6F348829773FDDE6332A41B2` | `runs\w5m3r4vis_m1_1280\run.log`；VALUES `:536`、DIGEST `:537`、SUMMARY `:2414` |

复现命令（cwd `D:\all\项目\DSH工作区`）：

```powershell
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r4vis_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r4vis_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5m3r4vis_m2n_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5m3r4vis_m2n_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r4vis_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r4vis_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
```

两窗 M3 日志的 R108 关键实测值逐字一致：`:250` KERNEL/ BUTTER rotation/scale；`:258` DrawButter world oracle；`:478` spawnSpeed=0.7918842 afterDetachSpeed=0.25511795 placedAt=274；`:533` 破盾粒子 pos=(361,477.5)==expected；`:551` 回退 speed=.80144215→.79607934 两窗同。

## 2. 新 FAIL — W5-M3-R4-VIS-01：R108 carrying 吃完恢复行走把原版 StartWalkAnim(20) 变成硬切 blend 0

### 2.1 原版（源 `Lawn/Zombie.cpp`）

- `Zombie.cpp:6800-6822 StopEating()`：`mIsEating=false`，有 body reanim 且非 Snorkel → **`StartWalkAnim(20)`**（`:6813`）。`CheckIfPreyCaught` `:6898-6901` 在 `FindPlantTarget(CHEW)` 为空且 `mIsEating` 时调用 `StopEating()`。
- `Zombie.cpp:6754-6764 StartWalkAnim(int theBlendTime)`：先 `PickRandomSpeed()`；`if (mZombiePhase == PHASE_LADDER_CARRYING)` → **`PlayZombieReanim("anim_ladderwalk", REANIM_LOOP, theBlendTime, 0.0f)`**。对 `StopEating` 路径 theBlendTime=**20**，即从当前吃动画姿态 blend 20 tick 到 `anim_ladderwalk`，不是硬切。
- 第三轮 MECH 报告（REVIEW3_MECH §2.1）亦记录“原版总共 1 draw，clip 仍 anim_ladderwalk（blend20）”。

### 2.2 项目 HEAD 621bdb6 的实际路径（R108 引入）

- `src\Actors\WalkerComponent.cs:290-296`（R108 新改）：`if (actor.IsZombie && actor.LadderCarrying) { StartWalkAnim(actor, context.Host); }`（该分支前身 `git show 96e94cc:src/Actors/WalkerComponent.cs` 第 273-278 行是内联 `PickRandomSpeed + RollWalkAnimation`，不触碰 `WalkHardCutPending`，presentation 默认 `walkBlend=20` → 旧行为 blend 正确）。
- `src\Actors\WalkerComponent.cs:865-880 StartWalkAnim` 的 carrying 分支在 `:879` **无条件 `actor.WalkHardCutPending = true;`**（该函数对 StartWalkAnim(0) 的 spawn/放梯回退是正确的；`World4Digger.cs:327` 正是为此在 StartWalkAnim(20) 调用前显式 `WalkHardCutPending=false` 的反例先例）。
- `src\Presentation\Actors\PlantZombieActors.cs:2270-2271`：`if (State.Phase != Walking) State.WalkHardCutPending=false;`（Attacking 同步时清掉）。`:2344`：`var walkBlend = _vaulting || State.WalkHardCutPending ? 0 : 20;`；`:2347` 消费 flag；`:2405`：`Sprite.SeekWalkFrame(visualWalk, State.WalkLocalFrame, walkBlend);`。
- `src\Presentation\Actors\ActorSprite.cs:850-855 SeekWalkFrame`：`switched && blendTicks > 0` 才 `Body.StartBlend(blendTicks)`；R108 后这里 blendTicks=**0**，从吃动画 `anim_laddereat`（`:2312-2319` 的 carrying eat clip；fresh 官方 `runs\w5m3r4vis_800\run.log:519` 实测 `eatAnim=anim_laddereat`）切到 `anim_ladderwalk` **没有 StartBlend** → 硬切。

即：R108 修 RNG（正确，少抽 Rand(2)）时把该路径接到共享 `StartWalkAnim`，但该共享函数 carrying 分支只代表 StartWalkAnim(0) 的“硬切”语义，导致 `WalkHardCutPending=true` 穿透到 presentation；本应 `State.WalkHardCutPending=false`（默认 20）。

### 2.3 动态复现（仓外 Core scratch，不改主仓）

路径 `work\w5-m3-review4-visual-r141\scratchcore`（直接引用主仓 fresh 构建的 `.godot\mono\temp\bin\Debug\PVZGodotZP.Core.dll`；`Program.cs` 与第三轮 MECH 同夹具：seed 0x5A17，Z_22 @x330 row0，SUNFLOWER @x200，走到 Attacking 后 `ApplyDamage(plant,100000)` 令目标消失，`host.Advance(); ActorSimulation.Step(z,host)`；在 Attacking 期间按 `PlantZombieActors.cs:2270-2271` 将 `z.WalkHardCutPending=false` 以模拟 presentation 已清）。输出（`work\w5-m3-review4-visual-r141\scratch-probe-run.log`）：

```
== CARRYING Z_22 spawn: speed=0.79139 carry=True phase=Walking walkAnim=anim_ladderwalk hardCut=True
   attackAt=224 phase=Attacking carry=True eat=0.015 walkAnim=anim_ladderwalk hardCut=True
   presentation cleared hardCut while Attacking -> hardCut=False (next presentation sync would see blend20 when walking)
   afterMealGone: phase=Walking carry=True speed=0.7902264 walkAnim=anim_ladderwalk eat=0 hardCut=True -> presentation walkBlend=0
== NORMAL CONTROL Z_01 spawn: speed=0.24607722 carry=False phase=Walking walkAnim=anim_walk hardCut=False
   attackAt=795 phase=Attacking carry=False eat=0.009 walkAnim=anim_walk hardCut=False
   afterMealGone: phase=Walking carry=False speed=0.36242825 walkAnim=anim_walk eat=0 hardCut=False -> presentation walkBlend=20
```

→ carrying 路径吃完目标消失后 `WalkHardCutPending=True` → presentation `walkBlend=0`（硬切）；同 seed 的普通 Z_01 对照仍 False→20。该 flag 在 `WalkerComponent.TickActions` 返回后没有其他生产代码清除（`grep WalkHardCutPending =` 只有 `ActorInstance` 初始化/显式转移、Dolphin/Ladder/World4 等显式设置与 presentation 两处消费）。

### 2.4 为什么官方 66/0 仍绿

- `src\Dev\R105W5M3Probe.cs:519` 只断言 Z_22 vs SUNFLOWER 的 Attacking clip=`anim_laddereat` 与 HP 下降，没有在目标消失后 Step/读 `WalkHardCutPending` 或 `Sprite.Body` 的 blend 状态。
- R108 新 Core 测试 `LadderCarrying_EatingRestore_UsesOneCarrySpeedDraw_NoRand2` 直接调 `WalkerComponent.Tick`，只断言 RNG 状态 Hash、Speed、`Phase=Walking`、`WalkAnimation=anim_ladderwalk`、`EatAnimTime=0/−1`；不查 `WalkHardCutPending`，不查 presentation。
- `grep WalkHardCutPending tests` 仅 W4 Blover/Dolphin 有断言；本路径无覆盖。

### 2.5 计 FAIL / 修法

`FIDELITY_GATES` G2 要求每个转换的 blend 参数照原版 `PlayZombieReanim/StartWalkAnim/StartBlend` 的具体参数，硬切只能是 blend 0 的调用。这里原版是 `PlayZombieReanim(..., theBlendTime=20, ...)`，玩家可见约 0.2 s 的 `anim_laddereat`→`anim_ladderwalk` 姿态过渡变成瞬间跳变。严重度低（不影响 RNG 流/坐标/宽屏/玩法，RNG 顺序修复本身成立），但属产品视觉 FAIL，须修后复审。

建议：在 `WalkerComponent.cs:290-296` 的 carrying 分支调用 `StartWalkAnim` 之后把 `WalkHardCutPending` 置回 false（或给 `StartWalkAnim` 增加 blend 参数，让 StopEating 传 20 时不清硬切且不设 `WalkHardCutPending`；保持 spawn/放梯回退/DetachShield 的 StartWalkAnim(0) 仍硬切）。并把该断言的 oracle 加进 R105 探针（Attacking→杀植物→Step→期望 `WalkHardCutPending=false`/`walkBlend=20`，两窗同）。

## 3. 第三轮 VIS FAIL（W5-M3-R3-VIS-01）的 R108 修复：独立像素复核 PASS

### 3.1 800×600

- fresh 日志 `runs\w5m3r4vis_800\run.log:258`：`spritePos=(15,-8) overlayLocal=(-3.3816319,-10.034817) actualWorld=(666.9911,361.96518) trackWorld=(695.9911,397.96518) expectedWorld=(666.9911,361.96518)`，`visible=True size=52x49 centered=False z=0 counter=101`。
- 对 fresh `w5m3r4vis_800_03_kernel_butter_hit.png` 做**全图模板匹配**（原图 `assets_local\generated\startup_slice\reanim\textures\reanim\Cornpult_butter_splat.png` 52×49，alpha≥128 共 1498 采样点，ROI 550..790 × 280..500，脚本 `work\w5-m3-review4-visual-r141\tm.py`）：**best top-left=(667,362)，err=3.200**；次优 (668,362)=17.30。与独立世界 oracle 的 (666.9911,361.96518) 一致（像素取整 667,362）。

### 3.2 1280×720-Wide

- fresh 日志 `runs\w5m3r4vis_1280\run.log:258` 的 4 个数值与 800 逐字相同（`:250/:478/:533/:551` 亦同）。
- 把 fresh `w5m3r4vis_1280_03_kernel_butter_hit.png`（1280×720）bilinear 降到 1066×600（宽屏 visible 1066×600）后再全图匹配（脚本 `tm_wide.py`）：**best top-left=(800,362)，err=8.73**，次优 (801,362)=17.55。`800−133(内容根X)=667`、Y=362 → **与 800 内容坐标完全一致**。→ R107 的“把 VisualRootOffset 又加一次”已按 R108 去掉，宽屏没有多/漏偏移。
- 对照第三轮：同法当时 800 得 (682,354)、1280 得 (815,354)，本轮正好回到 (667,362)=(-15,+8)，差值恰为 Z_01 `visualRootOffset=(15,-8)`。

## 4. 其余视觉 / 坐标 / 宽屏复核（未发现新 FAIL）

- **梯子绘制落点（新像素法，双窗）**：`LevelScene.cs:4482-4494 DrawLadders` 用 `Zombie_ladder_5.png`(77×121) scale0.8 → 62×97，`(GridToPixelX(col)+25, GridToPixelY(col,row,Roof)-4)`。col2 row0：BoardGeometry `40+2*80+25=225`、`((5−2)*20+80−10)−4=126`。对 fresh 800 `..._04_53_ladder_on_wallnut.png` 用 0.8 缩放后的梯子贴图做 alpha≥128 模板匹配（`tm_ladder.py`）：**best=(225,126)**，与公式一致（因梯子被 WALL_NUT/Z_22 大幅遮挡，err 高 39.77；位置仍是唯一最佳）。fresh 1280 降采样 1066×600 同法（`tm_ladder_wide.py`）：**best=(358,126)=133+225** → 两窗内容坐标一致。`..._05` 两张的同一最佳候选 800=(312,214) / wide 内容=445−133=312、214 亦一致（`tm_ladder05.py`）。目检 3× 裁图 `work\w5-m3-review4-visual-r141\crop_04_ladder_3x.png`：梯子在 WALL_NUT/TALL_NUT 前方、Z_22 身体旁边，无白边。
- **宽屏坐标**：`:32/:270 WIDESCREEN attach root=LevelScene position=(0,0) size=(800,600) visible=(800,600)`（800）与 `position=(133,0) size=(800,600) visible=(1066,600)`（1280）。两窗 `:250` 旋转/scale、`:258` butter world、`:478` spawnSpeed/afterDetachSpeed/placedAt、`:533` 破盾粒子固定点、`:551` 回退 speed 全部同值；R108 改动只在 RNG/音频/状态 flag，无 `GetViewport/Widescreen/ContentOffset` 参与玩法（未新引 screen-pixel）。
- **5-3 UI 视觉（fresh 目检）**：`w5m3r4vis_800_01_53_chooser35_kernel.png`：35 卡=8 列×4 整行+末行 3 张，KERNEL_PULT(100) 在末行，顶栏 6 槽含 KERNEL_PULT(100) 与 FLOWER_POT(25)，右侧街景有 Z_22 持梯预览；`..._02_53_battle15pots.png`：15 个预置盆恰为 cols0..2×row0..4，6 卡，sun50。1280 版本同画面内容：chooser 左锚 35 卡、6 槽、街景/屋顶完整无越框/拉伸，battle 15 盆与 6 卡齐全。`..._04` 梯子/`..._05` 后续场景在 1280 无新增裁切。
- **跨轮确定性（截图 SHA256）**：fresh 800 的 01=`9F62792D…CBB01D82`、02=`60BB2BE1…6CC72609C4` 与第三轮 800 逐字节相同；fresh 1280 的 01=`3A61D219…1EB055`、02=`DFF8D862…54DBBA1C` 与第三轮 1280 同。03 因 DrawButter 位置修复而变化（800 `DF960352…F0A5C0A`；1280 `C1C6DE9F…527BFC5`），04=`4BDF2A1A…66CA0C35`/`D0F7E669…E8E8C3C`，05=`F38159FC…2EA7984B`/`3ED8A1BA…E1FE27C1`。
- 其余 R108 R3 修复项（MECH-01 RNG 顺序、AUDIO-01 KERNEL/BUTTER 命中/落地 cue、DATA-01 Z22 出生 4 draw）属机制/数据/音频范畴：本轮 fresh M3 66/0 里已含 `:254-256` impact cue 实测 `[kernel_splat]`/`[butter]` 与 ground/matrix；`runs\w5m3r4vis_800\run.log:476` Z22 spawn speed=0.7918842（.79..81）等，未见它们对视觉/宽屏的回归（机制结论以并行 MECH/DATA 席为准）。

## 5. OBS / 未做边界

- **OBS-01（runner 入参，不是产品 FAIL）**：若用默认 `r142-chooser-rerun.ps1` 且 `-Locale en` 跑 R93，会传 `--locale=en --lang=en` 覆盖 probe 自己写入的 zh-Hans profile，导致 `R93M2 FAIL R94 VIS-01 CN profile…` 3 条（133/3），`IsChinese=false`。这与第三轮同口径：R93 用 `work\r142-chooser-rerun-r13data.ps1`（删 `--locale/--lang` 的 locale-neutral 副本）即 **136/0**（`runs\w5m3r4vis_m2n_*`）。不把该 133/3 计为产品 FAIL。
- **未做/未冒称**：未跑 Core 全量 / golden / selftest / validate-data / capability --check / CoordinateGate / LevelIdGate（本轮视觉席只 fresh 跑官方三探针双窗 + 仓外 Core scratch + 截图模板匹配/目检）；未自然打 20 波/奖励；未跑 CN/HD/全屏/第三窗；未重扫 4-1 之前与 W4 旧全量；未验 W5 finished replay（deferred）。
- **已用新方法**：第三轮后 fresh 双窗全量读取官方三探针；独立模板匹配黄油贴图（800/1280）复核 R3-VIS-01 修复；模板匹配梯子绘制落点（800/1280）与 05 两窗一致性；R108 的 `StartWalkAnim` 调用链逐行对源，并用仓外 Core scratch 动态复现 `WalkHardCutPending` 的 blend 回归（新角度：此前三轮只验 RNG 抽取数/最终 clip 名，未验 presentation blend 状态）。

## 6. 最终判定

**FAIL — W5-M3 第四轮视觉 / 坐标 / 宽屏席，审定 HEAD 621bdb6（clean），首通范围：新视觉产品 FAIL = 1 条 `W5-M3-R4-VIS-01`（R108 `WalkerComponent.TickActions` carrying 吃完恢复行走走共享 `StartWalkAnim` → `WalkHardCutPending=true` → presentation `walkBlend=0` 硬切 `anim_laddereat`→`anim_ladderwalk`，源为 `StopEating → StartWalkAnim(20) → PlayZombieReanim(anim_ladderwalk, LOOP, 20, 0)`；800/1280 同状态逻辑，仓外 scratch 实测 carrying hardCut=True/walkBlend=0，普通对照 False/20）。第三轮 `W5-M3-R3-VIS-01` 的 DrawButter 定位修复已由 fresh 800/1280 模板匹配独立确认 PASS（667,362 / 800,362=133+667）；官方三探针双窗全绿（M3 66/0、M2 136/0、M1 144/0+VALUES 91/0）。请修 §2.5 并同步探针 oracle 后进入下一轮复审。** 本席未改 production/test/data、未 commit，仓内仅新增本文件。
