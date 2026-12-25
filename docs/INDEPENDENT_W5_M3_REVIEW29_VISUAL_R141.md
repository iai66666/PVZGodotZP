# W5-M3 第二十九轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证日期：2026-12-25。验证者：fresh `w5-m3-review29-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`；`task=w5-m3-review29`；角度=第二十九轮视觉/坐标/宽屏；报告 `docs/INDEPENDENT_W5_M3_REVIEW29_VISUAL_R141.md`。
> 项目 `D:/all/项目/PVZGodotZP`；审定 HEAD `dd7068e05fec3697172da837cd0e3549425c9dcf`（dd7068e，R130）。开工 `git status --short` 为空；本席未改 production/test/data、未 commit；仓内只新增本报告。仓外 scratch = `work/w5-m3-review29-visual-r141`（相对 `D:/all/项目/DSH工作区`，下同）；原版源 = `work/pvz_research/_src/PvZ-Portable/src`（下称「源」）。
> 范围：只验 **5-3 / 5-2 / 5-1 首通、R130 与 5-3 UI/坐标/宽屏**，不重扫 4-1 之前或第四大关。W5 finished-adventure replay、磁力吸 Z22 Ladder 按 `WORLD5_SCOPE.md` §8.11/§8.12 defer，**不修、不声称、未计 PASS/FAIL**。
> 已读：`docs/FIDELITY_GATES.md` 全文、`docs/WORLD5_SCOPE.md` 全文、`docs/W5_M3_R105.md`..`R130.md`（标题/结论逐份；R128/R129/R130 相关段、R130 diff 全文）、`docs/INDEPENDENT_W5_M3_REVIEW1..28_*_R141.md` 逐轮判定/FAIL 主表（R27、R28 三席重点），并直读 R130 改动、R129/R130 相关项目源码与源 `Zombie.cpp`/`Reanimator.cpp`。

## 0. 结论（先给 lead；最终，含 §8 追补）

**FAIL — W5-M3 第二十九轮视觉 / 坐标 / 宽屏席（审定 HEAD dd7068e，首通范围）：本席独立复现新 FAIL = 2（`W5-M3-R29-MECH-01`、`W5-M3-R29-MECH-02`；并行 MECH 席先报，本席从视觉/G2 角度独立确认，沿用其编号、不另立重复编号）。**

| 新 FAIL（沿用 MECH 编号） | 门禁 / 严重度 | 视觉席一句话（本席双窗复现，§8） |
| --- | --- | --- |
| **W5-M3-R29-MECH-01** | G2 动画衔接；中 | 同一 tick 先非致死破盾（480→盾20，20→盾0）再 1e6 致死、之间不 Sync：R130 flag 只在「同调用且 died」置位；第二击时盾已 0、BeginDeath 的 R129 分支不进 → flag 仍 false → 下一 Sync 的死亡 StartBlend20 仍快照旧 anim_ladderwalk。seed 2026123904 双窗：vs raw walk0 **19 mismatch / maxDiff 57.996662 / active 18 vs 17**；vs 旧 ladderwalk@2.8007412 **0 / 0 / 18/18**。R28-VIS-01 原症状复发。 |
| **W5-M3-R29-MECH-02** | G2 动画衔接；中 | R130 prelude 的 `clearWalkBlend:true` → `ClearBlend()` 抹掉已有活动 blend；源 `PlayReanim(walk, blend0)` 不清旧 blend，随后 `StartBlend(20)` 的 `GetCurrentTransform` 把旧 snapshot 按 counter/time 折叠。seed 2026123905 双窗：lethal 前 body=anim_placeladder cursor .22 blend9 active（18 轨/9/10）；actual==纯 raw walk0（0/0/17/17），vs 源应然折叠值 **16 mismatch / maxDiff 72.69215 / 17/17**。 |

- 官方六跑仍全绿（M3 163/0×2、M2 142/0×2、M1 144/0×2）；但其 R130 pin 与初版本席探针都只覆盖「无活动 blend、单次调用」的基线场景。该基线场景 R130 修复成立：本席 raw anim_walk frame0 oracle 0 mismatch、渲染 tick0 整图 0 像素差、R129 回归与 5-3 UI/宽屏也 PASS（§1–§7 为初版 PASS 证据，保留不改）。
- **§8 为最终复现/复核**（追补探针 `W5Review29M3RecheckProbe`，两窗各 11/0 PASS，新 seeds 2026123904/905）。因此本轮不能按 PASS 合并；需修复这两条触发条件后重新 fresh 复审。

### 0.1 初版 §1–§7 的基线 PASS 证据摘要（仍成立，但不覆盖 §8 的两条 FAIL）

第28轮唯一 FAIL `W5-M3-R28-VIS-01` 的 R130 修经 fresh 双窗真窗独立复验成立：持 LADDER 盾致死同 tick 的 20-tick 死亡 blend 源姿态现在是 **anim_walk frame0**，不再是旧 `anim_ladderwalk`。本席没有只复述 R130 作者 pin，换了新的 oracle：

1. **不调用 StartBlend 做控制快照**，直接读 `ReanimPlayer.Definition` 的 `anim_walk` 首帧关键帧（每 track 的 F/Image/texture 可见性 + X/Y/Kx/Ky/Sx/Sy/A），逐项比对真实 `_trackBlends`：**4 条致死路径全部 0 mismatch / maxDiff 0 / active 17 vs 17**；对致死前携梯姿态 19 mismatch / maxDiff 54.7–58.2。
2. **渲染级等值**：实际死亡 tick0 截图与「独立手工重建 walk0→anim_death StartBlend20」控制截图**整张同像素**（800×600 全部 480,000 像素 diff=0；1280×720 全部 921,600 像素 diff=0），与旧 ladderwalk 控制差 4,010 / 5,822 像素（max 246/245）。
3. **覆盖 R130 官方 pin 未覆盖的路径**：普通同击盾破致死（`ActorSimulation` wrapper 路）、`HitsShieldAndBody` 致死（`BeginDeath` 持盾分支）、爬梯中致死（wrapper 路）的死亡快照都等于 raw anim_walk frame0；R127 partial 不置 flag、动画不被打断。

R129 死亡回归（Z22 .62 实际 cue、hold/fade +100、alpha、爬梯死亡逐 tick 下落）与 5-3 选卡 UI / 宽屏坐标亦通过：官方六跑 **M3 163/0×2、M2 142/0×2、M1 144/0×2**；自写双窗真窗 **800b 58 pass/0 fail、1280b 59 pass/0 fail**（1280 多 1 条 wide-only 侧带点击检查）。两窗去窗口特性后 66 条 `R29V` 行逐条比较，18 条差异全部是 visible/offset/像素尺寸/summary 这类预期的宽屏差异。
## 1. 本轮 fresh 官方双窗六跑

命令口径（DSH 工作区）：M3/M1 用 `work/r142-chooser-rerun.ps1 -Locale en`；M2 沿用 locale-neutral `work/r142-chooser-rerun-r13data.ps1`。M3 800 首跑顺带做主仓 solution Debug build（0 errors / 255 warnings，14.95 s）；其余 `-NoBuild`。六跑均 exit0、timedOut=False。

| 检查 | 结果 | 日志（相对 DSH 工作区） / bytes / SHA256 |
| --- | --- | --- |
| R105 M3 5-3 800×600 `w5r29vis_m3_800` | exit0；**163/0**；17 PNG；`:930` SUMMARY | `runs/w5r29vis_m3_800/run.log`；173687；`4CCDBE146DD8FD82C73AF71431146FCBDA03317260FCCA7CD7F19228CC201519` |
| R105 M3 5-3 1280×720-Wide `w5r29vis_m3_1280` | exit0；**163/0**；17 PNG；`:930` | `runs/w5r29vis_m3_1280/run.log`；173943；`38B4107852AC71F406DE538C7AD3264B58C1DE39DF7E83D1F24D28B5B307E48A` |
| R93 M2 5-2 800×600 `w5r29vis_m2_800` | exit0；**142/0**；25 PNG | `runs/w5r29vis_m2_800/run.log`；635177；`12822AB883B4720818E62E61DBB634F3CC6BD491B33B68919B9440B9BD3050C3` |
| R93 M2 5-2 1280×720-Wide `w5r29vis_m2_1280` | exit0；**142/0**；25 PNG | `runs/w5r29vis_m2_1280/run.log`；635425；`C388045CF2CE24367C6E448E995380847C242A900B94BCD199F9FF3CFDAD63AC` |
| R49 M1 5-1 800×600 `w5r29vis_m1_800` | exit0；**144/0**；37 PNG；VALUES 91/0 | `runs/w5r29vis_m1_800/run.log`；428660；`D81DE11868B325318F173B7C233FE11336DD56BD761AF5665CCF331343EA251A` |
| R49 M1 5-1 1280×720-Wide `w5r29vis_m1_1280` | exit0；**144/0**；37 PNG；VALUES 91/0 | `runs/w5r29vis_m1_1280/run.log`；428490；`A411054C9FC5BDA808740BC1DA40F138CF55EBB23933477994093FA41825C696` |
| 主仓 solution build（M3 800 首跑内建） | exit0；**0 errors / 255 warnings**；14.95 s | `runs/w5r29vis_m3_800/build.log`；86 B |

- 六跑 log 的 `FAIL` 行数 0。M3 log 唯一匹配 `EXCEPTION` 的行是 PASS 测试名 `real Z_18 Digger spawn row0 for ladder-exception`（不是异常）。无 Unhandled/FATAL。
- M1 两窗 `R49 DIGEST battle=9C054AD5209480E2 len=1068` 相同（两窗 `:258`）。
- M3 两窗 R130 官方 pin 同为 `:928` PASS：`preClip=anim_ladderwalk preCursor=2.7560709 actualClip=anim_death actualCursor=0 blend=20 activeActual=17 activeWalk0=17 activeOldCarry=18 vsWalk0 mismatches=0 maxDiff=0 vsOldCarry mismatches=19 maxDiff=58.197678`；R129 行 `:898`（actual partial→lethal：rate=25.065268 clipTicks=144 cueAt=91 cueLast=.61966914 cueNow=.62663174 removedAt=244）、`:901`（direct BeginDeath 四抽 clone）、`:908`（actual BypassShield）、`:923`（爬梯死亡）两窗逐字同值。官方 pin 只做同 Body 控制 StartBlend 对比；本席下面另用 raw keyframe 与渲染像素等值独立复证。

## 2. R130 复验 — 新 oracle 证明死亡 blend 源是 raw anim_walk frame0

### 2.1 源应然（本席直读源）
- 源 `Lawn/Zombie.cpp:8956-8962`：`AttachmentReanimTypeDie` → `StopEating()` → 若 `mShieldType != NONE` 则 `DropShield(1U)`，然后才设 `PHASE_ZOMBIE_DYING`（:8970）。
- `Zombie.cpp:8859-8877`：LADDER 分支先 `ReanimShowPrefix("Zombie_outerarm", RENDER_GROUP_NORMAL)`；`mIsEating` 则 `PlayZombieReanim("anim_eat", LOOP, 20, 0)`，否则 `StartWalkAnim(0)`。致死前 StopEating 已清 mIsEating，走 else。
- `Zombie.cpp:6760-6796`：StartWalkAnim 先 `PickRandomSpeed()`，普通 phase 再 `Rand(2)`；Z_22 无 `anim_walk2`，选中 `anim_walk`，`PlayZombieReanim("anim_walk", LOOP, 0, 0)`（blendTime=0）。
- `PvzpLib/Reanimator.cpp:1335-1345`：`PlayReanim` 当 `theBlendTime>0` 先 `StartBlend(20)` 才 `SetFramesForLayer`；:1083-1099 `StartBlend` 对每个 track 调 `GetCurrentTransform` 快照。`PlayDeathAnim` 随后 `:9013 RandRangeFloat(24,30)`、`:9017 Rand(100)`、`:9034 PlayZombieReanim("anim_death", PLAY_ONCE_AND_HOLD, 20, rate)`。因此 20-tick 死亡 blend 的源快照必定是刚硬切到的 **anim_walk frame0** 姿态。

### 2.2 项目 R130 代码（只读核对，未改）
- `src/Actors/ActorInstance.cs:238` `DeathWalkPreludePending` 字段；:674 Initialize 清零；:1579 R129 持 LADDER 盾 `BeginDeath` 分支（DropShieldAtDeath→StartWalkAnim 后）置 true。
- `src/Actors/ActorSimulation.cs:635-642`：同一击实际打空 ladder 盾且非吃食 → StartWalkAnim；**only `if (died)`** 置 `DeathWalkPreludePending=true`（R127 partial 永不置）。
- `src/Presentation/Actors/PlantZombieActors.cs:2179`：Dying 且 `DeathStarted` 分支在 `Sprite.SeekDeathFrame` **之前** `if (State.DeathWalkPreludePending) ConsumeDeathWalkPrelude()`。:2594-2601 Consume：清 flag；`Sprite.SeekWalkFrame(State.WalkAnimation, 0f, 0, true)`；清 WalkHardCutPending/ClearWalkBlendPending。
- `src/Presentation/Actors/ActorSprite.cs:868-895` `SeekWalkFrame`：switched(anim_ladderwalk→anim_walk)+blendTicks=0+clearWalkBlend → `Body.ClearBlend()`，`PlayBody(anim_walk,true)`，`AutoAdvance=false`，`SeekFramePosition(0)`。随后 `SeekDeathFrame`（:1166-1175）：switched(anim_walk→anim_death) → `Body.StartBlend(20)` 快照此刻的 walk frame0 → PlayBody(anim_death) → frame0/rate/AutoAdvance=false。源码行与实现一一对应。
- R130 diff 未改任何 RNG 调用/坐标/数据；四个文件的改动均为上述 flag/消费/快照。

### 2.3 新 oracle A — 直接读 Reanimation 关键帧（不经过 StartBlend 控制）
本席探针 `work/w5-m3-review29-visual-r141/scratchproj/src/Dev/W5Review29M3VisualProbe.cs` `RawDiffCore`：对每个 track 取 `Definition.FindAnimation(anim).StartFrame` 的原始 `ReanimFrame`（cel=round(F)≥0 且 Image 非空且 texture 存在才算可见），期望 X/Y/Kx/Ky/Sx/Sy/A（frame0 fraction=0）；与真实 `_trackBlends` 的有效 track 逐项比对，并要求 active 行 Counter=Time=20。**不使用 StartBlend 重建控制**，因此不等同于官方 pin 的「同方法自证」。

| 路径（全部 fresh 5-3 真实选卡→Battle，Z22 row0 走 8 tick 后携盾 500/type3/anim_ladderwalk） | 实际 vs raw `anim_walk@0` | 实际 vs 致死前 `anim_ladderwalk@preCursor`（raw 插值） |
| --- | --- | --- |
| BypassShield 1e6（seed 2026123901；preCursor 2.7976968） | **0 mismatches / maxDiff 0 / active 17/17** | 19 mismatches / maxDiff 58.01036 / active 17/18 |
| Normal 1e6 单击盾破+致死（seed 2026123902 #A；preCursor 2.759855） | **0 / 0 / 17/17** | 19 / 58.18065 / 17/18 |
| HitsShieldAndBody 200（body 先 Bypass 到 100、盾 500→300 仍 attached）（seed 2026123902 #B；preCursor 2.8071787） | **0 / 0 / 17/17** | 19 / 57.967693 / 17/18 |
| 爬梯中 Normal 1e6（seed 2026123903；preAlt 8.000001，ladderwalk cursor 34.80349） | **0 / 0 / 17/17** | 19 / 54.71047 / 17/18 |

- 官方 R130 pin 的快照只覆盖真实窗口 BypassShield 一条；上表后三条是本席新增覆盖，均证明 R130 的 flag 在 wrapper 路/`BeginDeath` 持盾分支/爬梯路同样正确生效。
- 截图、日志、探针的 dual-window 数值（raw oracle、blend 序列、digest）800b/1280b 逐字相同。

### 2.4 新 oracle B — 渲染像素等值（本次新方法）
在同一个 Z22 死亡 tick0、同一帧、同一 tick（不再 Step）下：
- 先截图 `w5r29v_800b_R29HeldShield_pixel_t0_actual.png`；
- 用同一 `ReanimPlayer` 手工重建应然控制：`ClearBlend; Play(anim_walk,true); AutoAdvance=false; SeekFramePosition(0); StartBlend(20); Play(anim_death,false,rate/fps); AutoAdvance=false; SeekFramePosition(0)` → 截图 `..._pixel_t0_ctrl_walk0.png`；
- 旧姿态控制：`ClearBlend; Play(anim_ladderwalk,true); SeekFramePosition(preCursor); StartBlend(20); Play(anim_death,...); SeekFramePosition(0)` → `..._pixel_t0_ctrl_oldcarry.png`。

| 窗口 | actual vs walk0 控制（整图 / body 区） | actual vs 旧 ladderwalk 控制（body 区） |
| --- | --- | --- |
| 800×600 | **diffPixels=0 / 480,000；body区 0/118,800；maxChannel=0** | 4,010 / 118,800；maxChannel 246；meanAbs 37.0636；bbox (350,87)-(427,183) |
| 1280×720 Wide | **diffPixels=0 / 921,600；body区 0/171,072；maxChannel=0** | 5,822 / 171,072；maxChannel 245；meanAbs 37.0628；bbox (580,101)-(673,220) |

- 800b 实际文件与 walk0 控制文件 SHA256 同为 `C6DEEF047C8FEECB…`（529860 B）；1280b 两者同为 `7C6449C8A8936BA3…`（1022140 B）。旧控制不同 SHA。
- 3× 放大裁剪目检（本席 scratch `crops/`，仅取证用，非产品文件）：actual 与 walk0 控制裁剪目检一致（其 PNG 字节亦相同），旧控制为携梯姿态、臂/躯干轮廓与 actual 有可见差异，与 bbox (78×97 @800) 一致。宽屏仅 x 平移 + 1.2 scale，姿态一致。
- 因此不仅「blend Counter=20/clip=anim_death」，而且**玩家在致死 tick0 真正看到的像素就是源应然的 walk0→anim_death blend 起点**。

### 2.5 20-tick blend 时序 / one-shot
- BypassShield seed 2026123901：t0..t20 MaxBlendCounter 序列 **20,19,18,…,1,0**（每 Step 恰 −1，不冻结/不跳）；t=10 时 Counter=10；**t20 Counter=0 / HasActiveBlend=false**（t21/22 保持 0）。t1..t19 的 8 字段值行与 t0 快照等价（maxDiff 0）——只减 Counter，不换源不丢行；全程 clip=anim_death、AutoAdvance=false。
- 同 tick 重复 `SyncVisualFrame`：t0 第二次 Sync 后 Counter 仍 20、快照相同；t1 Sync 后 Counter 19，再 Sync 仍 19（不重复扣/不重复快照）。`DeathWalkPreludePending` 在首次 Sync 后=false，以后不再置；`WalkHardCutPending`/`ClearWalkBlendPending` 均=false。
- 官方 R130 pin 与本席 raw/pixel oracle 相互独立一致。

## 3. R129 死亡回归（本席 fresh，另有官方 163/0 的旧 161 pin）

### 3.1 BypassShield 持盾致死（seed 2026123901）
- 状态：DeathStarted/anim_death；shield0/type0、LadderCarrying=false；Speed∈.23..37；**DeathRateFps=24.390366∈24..30**，ticks=ceil(36/24.390366×100)=**148**；WalkAnimation=anim_walk；shared RNG hash 前进。
- cue：`actualCueAt=93 ` = 浮点穿越产生 tick 92 + 1；interval=**[0.6165342,0.62330925)** 穿 0.62 不穿 0.77；恰 1 次 `zombie_falling`（rate=24.390366）。
- hold/fade：`completeAt=148 holdAt=149 holdFade=99 removedAt=248=148+100`，DeathTicks=248、DeathAnimTime=1、CorpseFade=0、RemoveRequested。hold 首观：alpha=1、clip=anim_death、cursor=35；alpha 10→1.0、9→0.9、5→0.5、1→0.1，首次 <1 在 fade9（alpha .9）。X 漂移 max 0。
- 截图 `held_bypass_t0 / held_blend_t10 / held_death_t30 / held_fade5`（800/1280 各 4 张）：t0 行走首帧→t10 半混合→t30 倒地帧→fade5 半透明尸体。

### 3.2 爬梯中致死（seed 2026123903；真实 Z22#1 放真梯→完整移除→Z22#2 携 500 盾爬真梯）
- climbAt=223，guard=10，preAlt=8.000001、x=235.47906、preCursor=34.80349、clip=anim_ladderwalk、blend0、groups1/2/2/0。Normal 1e6 后立即：DeathStarted/anim_death、**Falling=true、LadderClimbActive=false、ComponentOwnsWalk=false、Altitude 仍 8.000001**、shield0/carryfalse、Speed .27173117∈.23..37、WalkAnimation=anim_walk。
- 逐 dying tick：t1=7.000001、…、t7=1.000001、t8=9.536743E−07、t9=0、t20=0、minAlt=0；Falling 真到 t8 后 false；X 漂移 max 0。**completeAt=142、removedAt=242=142+100**；rate=25.504713；cueAt=89 = 穿越 tick 88+1，interval **[0.6163641,0.6234488)**，恰 1 次。
- 截图 `climb_before_lethal` / `climb_death_after20`：后者尸身已从梯上降到基线，不再悬空；梯子与 WALL_NUT 仍在，Z22#1 完整 +100 移除后梯/坚果存活（goneAt=221）。
- R130 在该爬梯致死路径的死亡快照亦为 raw anim_walk frame0（§2.3 表第 4 行）。

### 3.3 R127 partial 与两条 wrapper 路
- 部分伤 R127：shield 400/type3 carry=true；DeathWalkPreludePending=false、WalkHardCut=false、ClearWalkBlend=false；Speed 0.7961522 不变、WalkAnimation/frame/cursor 不变（2.7651103）、body 仍 anim_ladderwalk、blend0、groups1/2/2/0；恰 1 条 shield_hit。下一 active Step cursor 2.7651103→3.110749 继续（未 reset/硬切）。
- `HitsShieldAndBody` 致死（body100/shield500、预扣 Bypass400）：四抽 clone 全等（speed .33823365 = expSpeed、rate 25.49885、rand100=87、hash 同），shield0/carryfalse、body anim_death blend20、pending=false；快照 raw walk0 0 mismatch。
- 单击 Normal 1e6（同时破盾+致死）：shield0/carryfalse、Speed .23759188∈.23..37、WalkAnimation=anim_walk、rate=29.46204、ticks=ceil、RNG 前进、body anim_death blend20、pending=false；快照 raw walk0 0 mismatch。
- 没有观测到任何旧 FAIL 复发或新视觉回归。

## 4. 5-3 选卡 UI / 坐标 / 宽屏（双窗，新路径 = 真 viewport GUI 指针管线）

- **新方法**：本轮不用直接反射调 `HandleChooserPointerDown(center)`，而是 `GetViewport().PushInput(InputEventMouseMotion/Button, inLocalCoords:true)` 发送逻辑 viewport 像素的 hover→down→up，走 Godot 的 GUI hit-test 与居中内容根变换，让 LevelScene 的 `_GuiInput` 收到 **local = screen − scene.Position** 的坐标（前轮直接 handler 只测了 local）。点击坐标 = `offset + ChooserSlotCenterForTest`（不是 local center）。
- 新 seed 2026123900（5-3 level43 maxSeed34、profile 0..34 + SHOVEL、EN）：Chooser/Interactive、pool35 含 KERNEL_PULT 不含 COFFEE_BEAN、root Position=ContentOffset：800 **(0,0)**；1280-Wide **(133,0)**，visible 1066.67×600。
- CHOOSERMAP（两窗逐字相同）：SUNFLOWER@100,163 WALL_NUT@206,163 TALL_NUT@418,309 PUMPKIN@365,382 KERNEL_PULT@153,455 FLOWER_POT@100,455 START@232,566。CHOOSERLOCAL wide 全项 x−133：SUNFLOWER@−33,163 … KERNEL_PULT@20,455 FLOWER_POT@−33,455 START@99,566；800 为 0 偏移相同 x。即宽屏选卡整体左锚定到真实屏幕边（与 r107/r108 记录一致），不是被裁切/错位。
- **真 viewport PushInput 6 次点击**（800/1280 均）：每次 bank 递增 1→6、selection 依次为 SUNFLOWER,WALL_NUT,TALL_NUT,PUMPKIN,KERNEL_PULT,FLOWER_POT，6 次都 PASS；最终 bank6、selection 完全相等、warningKey 空。hover 不动选（bank0）；1280 专属右黑边侧带点击 screen (1046,300) → local (913,300) 不改变 bank/selection（宽屏侧带不误触）。
- 真 viewport Start 点击（screen 232,566）→ Battle：waves20、RoofFlowerPotsPlaced 15、music grazetheroof、cards6 含 KERNEL_PULT；root 保持 content offset（800 (0,0) / 1280 (133,0)）。**宽屏仅 +133 平移，无新坐标/宽屏 FAIL**。
- 目检 800/1280 `_R29ChooserUi_5-3_chooser6.png`：bank 六张卡（SUNFLOWER/WALL_NUT/TALL_NUT/PUMPKIN/KERNEL_PULT/FLOWER_POT）均完整在槽内，宽屏右侧屋顶预览延展无白边/无裁切；`_5-3_battle.png`：3 列×5 行 15 盆、卡槽 6 卡+shovel 可见；宽屏 HUD 贴各自屏幕边。
- 其余 3 个 5-3 scratch 场景均经选卡→Battle（bank6、waves20、pots15）进入；5-2 只跑官方 R93 双窗 142/0（未另写 5-2 私有 UI 快照，不冒称）。

## 5. 校准 / 探针自伤（全部如实保留）

| 轮次 | 结果 | log / bytes / SHA256 |
| --- | --- | --- |
| `w5r29v_800a`（首跑，自伤） | exit0；**55 pass / 3 fail**；3 条均探针 oracle 错，非产品 FAIL | `work/w5-m3-review29-visual-r141/runs/w5r29v_800a/run.log`；204992；`7A60C3B24587F20457ADD190A73B2921A982148D5D1134802534CD56678CF5E1` |
| **最终 `w5r29v_800b` 800×600** | exit0；**58 pass / 0 fail**；11 PNG | `.../runs/w5r29v_800b/run.log`；205781；`1D504EC92C7DD39230497A4B0DE3DC5C3BAE64635BDD91B9883B323B743CC2D1` |
| **最终 `w5r29v_1280b` 1280×720-Wide** | exit0；**59 pass / 0 fail**；11 PNG | `.../runs/w5r29v_1280b/run.log`；204853；`12BEDEC5C1BD4C1F8D2C488A25BC6A9EF4C554C20FC78E3F85BD9BC6C5128938` |
| scratch build（800a 首次 / 800b 重建） | exit0；**0 errors / 170 then 169 warnings**；17.75 s / 12.07 s | `runs/w5r29v_800a/build.log`、`runs/w5r29v_800b/build.log`（各 86 B） |
| 探针源 / tscn | 新写，非主仓文件 | `scratchproj/src/Dev/W5Review29M3VisualProbe.cs` SHA256 `676A15C561407C5322F327E350D32E087CB8FC3A89815DB921914142863BC8C5`（62,369 B）；tscn `2EC28300A8F0AA0E295B716B07282F2AA989AF496B1C6B68060E24D6474E7516` |

**800a 的 3 条 FAIL 及纠正（探针自伤，非产品）：**
1. 我把 R129 的「连续 4 抽 clone」照搬到**实际 fresh-body 单击致死**（BypassShield 1e6、Normal 1e6）上：期望 speed .3410036/.2567535 与实测 .29936868/.23759188 不符。原因：R129 的 4 抽连续 clone 只对 `direct BeginDeath` / 官方 `:901` 成立；实际单击 fresh 身（头掉阈值已跨）在 wrapper 的 StartWalkAnim 两抽与 BeginDeath 的 rate/Rand100 之间夹了一次 head-drop 的 loot RNG 消耗。证据：先用 Bypass400 把 body 打到 100（头已掉）后再 `HitsShieldAndBody` 200 致死的 case，四抽 clone **全等**（.33823365=expSpeed、rate25.49885、rand100=87、hash 同）。于是对这两条实际路径改判 state 合法区间 + RNG 前进（speed .23..37、anim_walk、rate 24..30、ticks=ceil、hash≠preHash），不再用不成立的连续 clone。**不是新 FAIL，也不影响 R130 快照/状态/pixel 证据**；R129 的 RNG 顺序归 MECH/官方 pin（:901 PASS）。
2. 我在 t=1「重复 Sync 不重复扣」检查里读了 `SnapshotBlends[0].Counter`（track0 是 anim 标记轨/非活动轨，Counter 恒 0），误判 valuesHeldTo19=false。改为 `body.MaxBlendCounter`：t0/t1 重复 Sync 均不二次扣（20、19），之后 800b 全绿。
3. 除这 3 条外 800a 的 55 条（含 raw keyframe oracle、pixel 等值、R129 timeline、UI PushInput）已 PASS；800b 只改探针 oracle/索引，未改任何产品断言期望方向。

## 6. 新方法总结与未做 / 不冒称

- **新方法（对第28轮/r130作者pin 的差别）**：① raw `ReanimDefinition` 关键帧 oracle 取代「同 Body StartBlend 控制」；② 渲染级 pixel 等值（actual vs 独立 walk0→anim_death 控制）并与旧 carry 控制做区分度；③ 覆盖 wrapper 单击、`HitsShieldAndBody`、爬梯致死三条 R130 未 pin 的致死路径；④ 5-3 UI 用 `Viewport.PushInput` 真 GUI 管线（screen = local+offset）替代直接调 handler，且新 seed 2026123900–903；⑤ 20-tick blend 序列、same-tick 幂等。
- **未做 / 不冒称**：未跑 Core 全量、validate-data、selftest、golden、CoordinateGate/LevelIdGate、capability（这些不是本席本轮 fresh PASS；只引官方 M3 首跑的 solution build 0 error/255 warnings）。未自然打完 20 波（用真实选卡/Battle、真实 Step；后续伤害由真实 bridge 施加）；未验通关奖励/存档、Almanac/商店/设置、HD/全屏/1366 第三窗；所有 Godot `--mute`，只证 CueLog/时刻/状态/画面，无实声听感。
- 磁力×Z22 Ladder、W5 finished replay deferred，未改、未计。未重扫 4-1 之前/第四大关。未改 production/test/data，未 commit；仓内只新增本文件，scratch/日志/截图/裁剪图均在 `DSH工作区/work/w5-m3-review29-visual-r141` 与 `DSH工作区/runs/w5r29vis_*`。
- 并行的 MECH/DATA 报告（若已由其他席落盘）不属本席；本席只对视觉/坐标/宽屏席的范围与证据负责。

## 7. 最终判定（以 §8 追补为准）

**FAIL — W5-M3 第二十九轮视觉 / 坐标 / 宽屏席（HEAD dd7068e，首通范围）：新 FAIL = 2（`W5-M3-R29-MECH-01`、`W5-M3-R29-MECH-02`，本席独立复现）。**

在官方 R130 pin 的基线场景（无活动 blend、单次致死调用），R130 的 `DeathWalkPreludePending` one-shot 修在真实双窗、四条致死路径上把死亡 StartBlend20 的源快照精确还原为 raw anim_walk frame0（track 0 mismatch、整图 0 像素差），20-tick blend 序列/幂等与 R129 cue(.62)/hold/fade(+100)/alpha/爬梯落地、5-3 选卡 6 选→Start→Battle 双窗及宽屏坐标/侧带均 PASS；官方六跑 M3 163/0×2、M2 142/0×2、M1 144/0×2。**但 §8 的两条 fresh 双窗复现（同 tick 非致死破盾→致死 flag 未置；prelude ClearBlend 抹旧活动 blend）都是 R130 修复的未覆盖触发条件、5-3 首通可达，按 G2 判新 FAIL 2 条 → 本轮不能合并，请打回修复后 fresh 复审。**

## 8. 追补（初版落盘后）：并行 MECH 席两项新 FAIL 的视觉席独立复现 → 最终 FAIL

> 初版 §1–§7 写毕时并行 MECH 报告尚未出现，故其 §0/§7 原为 PASS。看到 `docs/INDEPENDENT_W5_M3_REVIEW29_MECH_R141.md` 后，本席按视觉/G2 重开 fresh 追补探针（新 seeds **2026123904 / 2026123905**，800×600 + 1280×720-Wide 双窗真窗）并复核源语义，两条均在视觉角度独立复现。**§8 覆盖初版 verdict**；§1–§7 的基线 PASS 证据仍成立但不覆盖这两条。

### 8.1 追补探针 / 日志 / 双窗一致性
- 新探针：`work/w5-m3-review29-visual-r141/scratchproj/src/Dev/W5Review29M3RecheckProbe.cs`（22635 B，SHA256 `333804473E2DFD2469BC5DFFD080220FCF783D562EAE0C990B201517BB035A23`）+ `.tscn`（199 B，`BC2B0572C5BC9FF6BBA18623E9740E246125764711BDB19104FE8DE296866B71`），仅 scratch；真实 `LevelScene` 5-3 → 真实选卡 → Battle、`Engine.TimeScale=0`、真实 `Step` / 真实 bridge。scratch build 0 errors/170 warnings/11.72 s。
- `runs/w5r29r_800/run.log`：**100062 B**，SHA256 `608EE16955628AE0D3AFD0C758304AC54C229C537D7A459486126298A4C1F8BD`；`R29R SUMMARY ... pass=11 fail=0`。
- `runs/w5r29r_1280/run.log`：**100137 B**，SHA256 `5B8CCB4997341A38254523B0DA44B132845287AE067B55EBDB07F3799A4E0B0E`；`R29R SUMMARY ... pass=11 fail=0`。
- 两窗的 SAMETICKDIGEST / ACTIVEBLENDDIGEST 数值逐字相同。探针 PASS 是「缺陷复现的断言成立」，产品结论是 FAIL。
- 截图（两窗各 3）：`w5r29r_*_R29RecheckSameTick_sametick_after_lethal.png`、`..._R29RecheckActiveBlend_placing_blend9_before_lethal.png`、`..._activeblend_after_lethal.png`（800 的 SHA 前缀 57F4D626… / 7F3EE1F4… / AF886B84…）。

### 8.2 W5-M3-R29-MECH-01（同 tick 非致死破盾→致死，flag 未置，死亡 blend 仍取旧 ladderwalk）— 双窗复现
- seed 2026123904：fresh 5-3、清场、Z22 x330 row0 走 8 Step、Sync。preClip=`anim_ladderwalk`、preCursor=**2.8007412**、blend=0、shield500/type3、carry=true。
  1. 同 tick `ApplyDamageToActor(480, Normal)` → alive=true、health=500、shield=20/type3、carry=true。
  2. **同 tick（其间不 Sync）** `ApplyDamageToActor(20, Normal)` → alive=true、health=500、**shield=0/type0**、carry=false、Phase=Walking；**WalkHardCutPending=true、DeathWalkPreludePending=false**；state WalkAnimation=anim_walk，但 **Body 仍 anim_ladderwalk cursor 2.8007412**（硬切未呈现）。
  3. **同 tick** `ApplyDamageToActor(1_000_000, Normal)` → died、DeathStarted、Phase=Dying、DeathAnimation=anim_death；**DeathWalkPreludePending 仍 false**、WalkHardCutPending=true；state WalkAnimation=anim_walk，Body 仍旧 clip。
  4. 之后唯一一次 `node.SyncVisualFrame()`：Body anim_death cursor0 blend20；**vs raw anim_walk frame0：19 mismatch / maxDiff 57.996662 / active 18 vs 17**；**vs raw anim_ladderwalk@2.8007412：0 mismatch / maxDiff 0 / active 18/18**（800 与 1280 相同）。→ R28-VIS-01 原症状复发：死亡 blend 源仍是旧携梯姿态，不是 source 硬切后的 walk0。
- 代码链（只读）：`ActorSimulation.cs:625-642` 的 `ladderShieldWasAttached` 每次进函数按当前盾值捕获，第二击时 ShieldType/Health=0 → false；`:641 if (died)` 根本没机会置 flag；`ActorInstance.cs:1564-1580` BeginDeath 的 R129 分支要求 `ShieldType==Ladder && ShieldHealth>0` → 不进；`PlantZombieActors.cs:2179` 无 prelude 可消费；`ActorSprite.cs:1170-1175` `SeekDeathFrame` 见 Body!=anim_death → `Body.StartBlend(20)` 先快照旧 clip。
- 可达性（复核 MECH 给出的运行链）：`LevelRuntime.Update.cs:61` 同一 100Hz Step 内先 `Bridge.Tick` 后 `UpdateProjectiles`；`ActorSceneBridge.cs:551-577` 每 actor 每 tick 仅 `actor.Tick→SyncVisualFrame` 一次；`LevelRuntime.Update.cs:462-637` 投射物循环里逐个 `ApplyDamageToActor` 且不 Sync。5-3 卡池有直线射手（先 480+20 把盾打空保留 body）＋可同 tick 第二发致死；多株同节奏同列命中即可自然到达，不是仅人工直调。
- 修复方向（本席只读建议，未改）：死亡前若同 tick 已有未消费的 `WalkHardCutPending`（盾已耗尽，此后致死）也要补 prelude；或把 flag 置位扩为「盾耗尽的 StartWalkAnim(0) 硬切在死亡前未被 Walking 路消费」；死亡时清 stale `WalkHardCutPending`。

### 8.3 W5-M3-R29-MECH-02（R130 prelude 的 ClearBlend 抹掉旧活动 blend；源应折叠进新快照）— 双窗复现
- seed 2026123905：5-3 预置盆上种 WALL_NUT(2,0)，spawn Z22 x330 row0，Step 至 `LadderPlacing=true`（placingAt=220，真实放梯 transition 首 tick）：**Body=anim_placeladder cursor 0.22 blend 9 active=true**，旧 `_trackBlends` 18 条 active、maxCounter=9/time=10（放梯前 anim_ladderwalk 姿态）；shield500/3 carry=true。
- 立即 `ApplyDamageToActor(1_000_000, Normal, BypassShield)` + `SyncVisualFrame()`：actual=anim_death cursor0 blend20。**vs raw anim_walk frame0：0 mismatch / maxDiff 0 / active 17/17**（R130 ClearBlend 之后的纯 walk0）；**vs 源应然（walk0 以旧 counter/time=9/10 折叠旧 snapshot）：16 mismatch / maxDiff 72.69215 / active 17/17**（双窗相同）。
- 源依据（本席直读 `Reanimator.cpp`）：`:1335-1345` PlayReanim 只在 blendTime>0 时 StartBlend，没有清旧 blend；`:1065-1073` SetFramesForLayer 只设 mAnimTime/mLastFrameTime/frame range；`:557-573` GetCurrentTransform：当前帧可见且 `mBlendCounter>0` → `BlendTransform(base, old mBlendTransform, mBlendCounter/mBlendTime)`；`:1083-1100` StartBlend 把 GetCurrentTransform 记为新的 snapshot（因此折叠旧 blend）。项目 `ActorSprite.cs:868-895` 仅 `clearWalkBlend=true` 才 `Body.ClearBlend()`，而 R130 `PlantZombieActors.cs:2598` 固定传 true → `ReanimPlayer.cs:1513-1520` 清 `_trackBlends=null`，丢掉了源应保留的旧 snapshot。
- 同类触发：任何旧 blend 活动时 lethal 的携盾 Z22（放梯 transition `anim_placeladder` blend10 首 10 tick；StopEating→StartWalkAnim(20) 行走 blend 的 20 tick 等）。官方 pin 的 `preBlend=0` 场景测不到。
- 修复方向（只读建议）：prelude 的硬切应像 `PlayReanim(walk, blend 0)` 那样只切 clip→State.WalkAnimation、cursor0，**不要清**既有 `_trackBlends`，让随后 `SeekDeathFrame` 的 `StartBlend(20)` 自己折叠；仅 R113/R126 的假 anim_eat pose 合成 blend 保留 ClearWalkBlendPending 语义。

### 8.4 最终判定（覆盖初版）
- 两条均按 FIDELITY_GATES **G2「状态被打断不得残留旧姿态；blend 参数/来源须同源」** 判 **中严重度**；均在 R130 改动面内、5-3 首通可达（MECH-01 自然多弹同 tick；MECH-02 放梯首 10 tick 被 lethal）。官方六跑 163/163/142/142/144/144 全绿不覆盖这两条（pin 仅无活动 blend 的单次 Bypass）。
- **最终：FAIL — W5-M3 第二十九轮视觉/坐标/宽屏席（HEAD dd7068e，首通范围），新 FAIL = 2（沿用 W5-M3-R29-MECH-01 / W5-M3-R29-MECH-02；本席视觉角度独立复现）。请打回修复后 fresh 复审，本轮不可合并。**

