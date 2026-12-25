# W5-M3 第二十八轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证日期：2026-12-25。验证者：fresh `w5-m3-review28-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`；`task=w5-m3-review28`；角度=第二十八轮视觉/坐标/宽屏；报告 docs/INDEPENDENT_W5_M3_REVIEW28_VISUAL_R141.md。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD `8e904b16eca473f46988908ebd5805bd7db5e9f1`（8e904b1，R129）。开工 `git status --short` 为空；本席未改 production/test/data、未 commit；仓内只新增本报告。仓外 scratch = `work/w5-m3-review28-visual-r141`（相对 `D:\all\项目\DSH工作区`，下同）；原版源 = `work/pvz_research/_src/PvZ-Portable/src`（下称「源」）。
> 范围：只验 **5-3 / 5-2 / 5-1 首通、近期 R129 与 5-3 UI/坐标/宽屏**，不重扫 4-1 之前或第四大关。W5 finished-adventure replay、磁力吸 Z22 Ladder 分别按 `WORLD5_SCOPE.md` §8.11/§8.12 defer，**不修、不声称、未计 PASS/FAIL**。
> 已读：`docs/FIDELITY_GATES.md` 全文、`docs/WORLD5_SCOPE.md` 全文、`docs/W5_M3_R105.md`..`R129.md` 逐份内容/要点、`docs/INDEPENDENT_W5_M3_REVIEW1..27_{VISUAL,MECH,DATA}_R141.md` 的逐轮判定/FAIL 清单与视觉细节（R27 三席重点、R128/R129 相关段），并直读 R129 diff、相关项目源码与源 `Zombie.cpp`/`Reanimator.cpp`。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第二十八轮视觉 / 坐标 / 宽屏席（审定 HEAD 8e904b1，首通范围）：本席新 FAIL = 1。**

| 新 FAIL | 严重度 / 门禁 | 归属 | 一句话 |
| --- | --- | --- | --- |
| **W5-M3-R28-VIS-01** | **中（G2 动画衔接；不改 RNG/伤害/坐标）** | **R129 持 LADDER 盾致死修复遗漏表现层；R129 前该旧姿态也存在，不是 R129 新回归** | R129 `BeginDeath` 已调 `StartWalkAnim(0)` 改状态并补两抽，但同 tick 的 `SyncVisualFrame` 进 Dying 分支直接 `SeekDeathFrame`；`StartBlend(20)` 快照的 `Body` 仍是旧 `anim_ladderwalk` 姿态，而非源 `DetachShield → StartWalkAnim(0) → PlayDeathAnim` 先硬切到 `anim_walk` frame0 再 StartBlend 的姿态。真实桥 `BypassShield` 致死：实际快照与旧携梯姿态 **18/18 活动 track 完全相同**，与应然 `anim_walk` frame0 控制快照 **19 项不匹配**；双窗相同。死亡前约 20 tick 的过渡画面可见断盾后仍保持携梯/伸臂僵姿。 |

- **R129 的 0.62/0.68、四抽顺序、爬梯死亡逐 tick 下落、hold/fade +100 均经本席 fresh 双窗真窗独立复验成立**（§3）；官方六跑 **161/0×2、142/0×2、144/0×2** 全绿（§1）。新 FAIL 只影响死亡开始 blend 的来源姿态，不抹掉这些结论，也不改死亡总时长/alpha/hit 状态。
- 5-3 选卡/宽屏真实 pointer 6 选→Start→Battle 双窗通过（§5）：screen map 逐项相同，wide 仅 `ContentOffset=(133,0)` 平移；无新坐标/宽屏 FAIL。
- 自写双窗真窗最终 `w5r28v_800c`（800×600）与 `w5r28v_1280c`（1280×720-Wide）各 **49 pass / 1 fail**，两窗各自唯一 FAIL 均为上述 `W5-M3-R28-VIS-01` 的动态快照断言（stdout/stderr 重复打印只算 1 条）；无 EXCEPTION/FATAL/Unhandled。

## 1. 本轮 fresh 官方双窗六跑

命令口径（DSH 工作区）：M3/M1 用 `work/r142-chooser-rerun.ps1 -Locale en`；M2 沿用 locale-neutral `work/r142-chooser-rerun-r13data.ps1`。首跑 M3 800 顺带做主仓 solution Debug build（0 errors/255 warnings，36.93 s）；其余 `-NoBuild`。六跑均 exit0、timedOut=False；每 log 的 `FAIL`/`FATAL`/`Unhandled exception` 行数均 0。

| 检查 | 结果 | 日志（相对 DSH 工作区） / bytes / SHA256 |
| --- | --- | --- |
| R105 M3 5-3 800×600 `w5r28vis_m3_800` | exit0；**161/0**；17 PNG；log:925 SUMMARY | `runs/w5r28vis_m3_800/run.log`；172868；`CD463698916B75BCE668C01CE44409439F021D67727B54D25B84229E4791CC2C` |
| R105 M3 5-3 1280×720-Wide `w5r28vis_m3_1280` | exit0；**161/0**；17 PNG；log:925 | `runs/w5r28vis_m3_1280/run.log`；172461；`7234652B37A30011CDE47EB7C4C6AE41329B63781550B651B8BC72FFE27E48AD` |
| R93 M2 5-2 800×600 `w5r28vis_m2_800` | exit0；**142/0**；25 PNG；log:3318 | `runs/w5r28vis_m2_800/run.log`；634450；`A39B419F5B8059E41F57A40CAE82314C2179ECC264BA17CF6D42D550BE3D3100` |
| R93 M2 5-2 1280×720-Wide `w5r28vis_m2_1280` | exit0；**142/0**；25 PNG；log:3326 | `runs/w5r28vis_m2_1280/run.log`；635039；`823EEFE898DD2789E0A5E795AB84C97D5597374B439AD5DDC958610C71D38227` |
| R49 M1 5-1 800×600 `w5r28vis_m1_800` | exit0；**144/0**；37 PNG；log:2414；VALUES 91/0 | `runs/w5r28vis_m1_800/run.log`；428477；`C8C300E533B4745A4E664AC9198D34A84720AF67DEDA02252D364F999133038F` |
| R49 M1 5-1 1280×720-Wide `w5r28vis_m1_1280` | exit0；**144/0**；37 PNG；log:2414；VALUES 91/0 | `runs/w5r28vis_m1_1280/run.log`；428490；`F8AAF00978B28DF0463E20FD62684C587CFB1B6ED39B8FA967518E3DDE3175CC` |
| 主仓 solution build（M3 800 首跑内建） | exit0；**0 errors / 255 warnings**；36.93 s | `runs/w5r28vis_m3_800/build.log`；86；`AFBA278DEE589D6697CD43CBE94DBD6A8545F3783162CD99B95B31B4578FB633` |

- M1 两窗 `R49 DIGEST battle=9C054AD5209480E2 len=1068` 相同；`VALUES` 两窗 `potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True` 同值（各 log :258/:536/:537）。
- M3 官方 R129 行（两窗同值）：`:898` actual partial100→lethal 1e6 Normal `rate=25.065268 clipTicks=144 cueAt=91 expCueAt62=91 cueLast=0.61966914 cueNow=0.62663174 cueOk=True removedAt=244 expectedRemoved=244 deathTicks=244 fade=0 fallingCueCount=1`；`:901` direct attached shield `expSpeed=0.36475086 speed=0.36475086 pick=0 walk=anim_walk expRate=27.211845 rate=27.211845 rand100=46 ticks=133`、rng after==expected4；`:908` actual BypassShield `preSpeed=0.80385935 speed=0.31062317 walk=anim_walk rate=25.068665 shield=0/0 carry=False death=True clip=anim_death`；`:923` climb-death `preAlt=8.000001 alt1=7.000001 alt8=9.536743E-07 alt20=0 minAlt=0 midClip=anim_death removedAt=233 expectedRemoved=233`。官方 pin 没有检查死亡 blend 快照来源，故 `161/0` 不覆盖本席新 FAIL。

## 2. 本轮自写 scratch 双窗真窗（新角度，非官方 pin 复述）

仓外工程 `work/w5-m3-review28-visual-r141/scratchproj` 是 HEAD 文件镜像（src hash 与主仓相等；`has R129 tests=True`），仅新增 `src/Dev/W5Review28M3VisualProbe.cs/.tscn`；构建 0 errors/168 warnings；未改主仓任何文件。新 seeds：5-3 UI 2026123200、Z22 普通死亡链 2026123201、持盾致死 2026123202、爬梯死亡 2026123203、Z05/5-2 2026123204。最终 800c 做 build，1280c `-NoBuild` 用同一 DLL；两者均真实 Windows 窗口（非 headless），各 10 PNG。

| 轮次 | 结果 | 日志 / bytes / SHA256 |
| --- | --- | --- |
| **最终 `w5r28v_800c` 800×600** | exit0；**49 pass / 1 fail**；10 PNG；10.8 s；唯一 FAIL=R28-VIS-01 | `work/w5-m3-review28-visual-r141/runs/w5r28v_800c/run.log`；263566；`736945C9234AC723E8E08543FAF8F373948AA81CD903F381A6372BF38C29CCE0` |
| **最终 `w5r28v_1280c` 1280×720-Wide** | exit0；**49 pass / 1 fail**；10 PNG；10.3 s；唯一 FAIL=R28-VIS-01 | `work/w5-m3-review28-visual-r141/runs/w5r28v_1280c/run.log`；260303；`E510E2B511FF685EE70055FBF9A2DE2D83A04C24FFFD48CC2D0AAF0803BFC2F9` |
| scratch build（800c） | exit0；**0 errors / 168 warnings**；14.26 s | `.../runs/w5r28v_800c/build.log`；86；`68ABED750C959142F29803D40C835D02EF8F8770A1C12800A95235A8084A3470` |
| 自写探针源码 / tscn | 新写，非主仓文件 | `scratchproj/src/Dev/W5Review28M3VisualProbe.cs` 54291 B SHA256 `1F562F60C7A34E50DFAD4A39CE67295F36B3B199163BC253F507E17F4730D39B`；tscn 197 B `BBE4C542B181CB70B73B51982019D37F9ABCBD8F76146C25239C7309B40C2C2B` |

- 两窗去窗口特性的 58 条 `R28V` 结果/摘要行中 **53 条逐字相同**，5 条差异只来自预期视口/宽屏：visible 800x600 vs1066.667x600、rootPos(0,0) vs(133,0)、CHOOSERLOCAL 全项 x−133、以及两条包含 visible/offset 的 PASS。全部 50 条 PASS/FAIL 断言结果（含唯一 FAIL）、全部 `CHOOSERMAP/DEATHDIGEST/CLIMBDIGEST/Z05DIGEST/SNAPSHOT` 数值与两个快照 witness 双窗逐字相同。
- 窗口：800c `visible=800x600 window=800x600 display=Windows`；1280c `visible=1066x600 window=1280x720 display=Windows`。
- 目检：800/1280 的 5-3 chooser 均见完整 6 张已选卡与选卡桌，Battle 均 15 盆（3 列×5 行）、卡槽含 KERNEL_PULT/FLOWER_POT，并见 15 个预置花盆；宽屏仅内容根右移，未伸进屏幕空白。climb_before_lethal 与 climb_death_after20 目检：第一张 Z22 在梯子/坚果上方；20 tick 后尸身已经落到原 baseline 高度（与逐 tick Altitude 0 + maxXDrift0 互证），不再悬空。Z22 死亡 t30/fade5 图见倒地帧与半透明尸体。断盾后死亡首帧图见 §4.1 的旧携梯伸臂姿态。

## 3. R129 复验通过项（双窗同值；非仅阅读作者结论）

### 3.1 数据 / cue：Z22 `.62` 与 Z05 `.68` 都是实际时点，不只是字段
- `actors.json:14065` Z22 `fallingSoundTime=0.62`、`:7372` Z05 `0.68`；源 `Zombie.cpp:9183-9185` `ZOMBIE_LADDER aFallTime=0.62f`、`:9142-9144` `ZOMBIE_POLEVAULTER aFallTime=0.68f`；`UpdateDeath:9197-9199` 的 ShouldTriggerTimedEvent→zombie_falling。项目 `ActorInstance.cs:1634-1657` 按 `[last,current)`。
- 源顺序是：上一 tick 尾 `Reanimation::Update` 产生新的 last/current；下一 tick 先 `UpdateDeath` 才 `UpdateReanim`。项目同样在 `AdvanceDeathReanim` 前测试→cue 的观测 tick = 浮点穿越产生 tick +1，不是少算一 tick。本席以实际 rolled rate 的 float32 累加复算，并同时断言 interval 真正跨 per-type 常量、且不跨0.77。
- **Z22 actual normal partial100→lethal 1e6（seed 2026123201）**：rate **26.14472**，clip **anim_death**，`clipTicks=ceil(36/rate*100)=138`；log :464 `actualCueAt=87 crossingProducedAt=86 sourceUpdateDeathObservesAt=87 deathTicks=87 interval=[0.6173053,0.6245677)`；若仍用0.77会明显更晚。cue 恰1次；`zombie_falling` 的常量只看 type，与当前高度无关；普通地面死亡同样触发。
- **Z05 actual on real 5-2 battle（seed 2026123204）**：通过真实 pointer 六选→Battle，`waves20 pots20`；Z05 普通致死 `rate=28.556189`，`frames=27`，`clipTicks=95`；log :1179 `cueAt=66 crossingProducedAt=65 expectedObservedTick=66 interval=[0.67688745,0.6874638)`，恰1次 zombie_falling。**非0.77**。

### 3.2 hold/fade +100 与 alpha
- `ActorInstance.cs:1675-1697` `wasClipComplete=DeathAnimTime>=1` 采在 `AdvanceDeathReanim` 前；源 `Zombie::Update:4340-4344` 先 UpdateDeath，`UpdateReanim:4400` 末尾才在 `Reanimator.cpp:457-463` 置 `mLoopCount=1/mAnimTime=1`；下一 tick 置 `mZombieFade=100` 同 tick 减到99 → 移除在完成 tick+100。
- **Z22 seed2026123201**：log :461-465 `completeAt=138 holdAt=139 holdFade=99 removedAt=238=138+100`，final DeathTicks=238, DeathAnimTime1, CorpseFade0；alpha 10/t1.0、9/0.9、5/0.5、1/0.1；firstBelowAt=229/fade9/alpha.9；hold 时 corpse cursor=35 alpha1，首死tick blend20→19。
- **Z05 seed2026123204**：`completeAt=95 removedAt=195=95+100`，DeathTicks195, CorpseFade0, DeathAnimTime1。即 +100 的通用改动在5-2也成立（本席对该例记录 removal 终态，未另抄首次 hold 观测行）。

### 3.3 持盾致死的共享 RNG 顺序（fresh clone oracle）
- 源顺序：`PlayDeathAnim:8959-8962` 在 DYING/rate 前 DropShield(1U)；`DropShield:7592-7594`→`DetachShield:8859-8877` LADDER 非吃 → `StartWalkAnim(0):8876`；`StartWalkAnim:6760-6796` 先 PickRandomSpeed，无 anim_walk2 时 `PlayZombieReanim("anim_walk", LOOP,0,0)`；之后才 `PlayDeathAnim:9013/9017` 的 rate float 与无条件 Rand100。
- **direct BeginDeath, fresh Z22 carrying shield500（seed2026123202）**：log :697 `preClip=anim_ladderwalk preCursor=2.7878668 expSpeed=0.2394793 speed=0.2394793 pick=0 walk=anim_walk expRate=25.081482 rate=25.081482 rand100=61 ticks=144`；preHash `7894486411112714572`→after `7894482013066201728` ==四抽 clone expected，且≠before；ShieldHealth0/ShieldType0/LadderCarrying false/WalkFrame0/WalkCursor0/WalkDelta0。
- **actual bridge BypassShield 1e6（seed2026123202）**：log :689 `preClip=anim_ladderwalk preSpeed=0.8050711 → speed=0.2468277；walk=anim_walk；rate=25.947186；shield=0/0 carry=False；body clip=anim_death cursor0 blend20 active=True auto=False`，证自然 Cabbage/Kernel 类绕盾路径不是只测试直调。
- **actual bridge HitsShieldAndBody 200，pre-damage Bypass400 把 body 500→100、盾仍500**：log :705 `preOk=True`（命中前 health100/shield500/carry true）、`preHealth=0` 为死后读数；`expSpeed=0.32921076 speed=0.32921076 walk=anim_walk expRate=29.321804 rate=29.321804 rand100=76 shield=0/0 carry=False`；preHash `7894500704763881315`→`7894531491089471223`==四抽 clone。该案是盾吸收200后仍300、再由死亡 DropShield 补 StartWalk 两抽。
- **实际断盾的掉落表现（R129新分支也正确）**：log :690 首次 Sync 后 `particles=1->1`（重复 Sync 不重复刷），粒子 `Position=(357.0005,138.49988)==actor+(31,80)`；`body.HiddenTracks.Contains(Zombie_ladder_1)=True`；outerarm `hand=0 lower=0`（group table `ladder=1 hand=0 lower=0 upper=0`，ladder通过HiddenTracks隐藏）。未见缺粒子/双粒子。

### 3.4 爬梯中致死：立即 Falling、每 dying tick −1、X 冻结、仍按 +100 收尾
- 源 `PlayDeathAnim:8976-8979` HEIGHT_UP_LADDER→HEIGHT_FALLING；`UpdateDeath:9085-9088`→`UpdateZombieFalling:3327-3345` 每 tick altitude−1，≤0 clamp0 并回 NORMAL。
- 真实双 Z22 夹具（fixture；seed2026123203）：Z22#1 自然在活 WALL_NUT(2,0) 上放真梯 `placedAt=274`，等到 +100 完整死亡移除 `goneAt=246` 后梯/坚果仍活；Z22#2 500盾/type3 carrying，`climbAt=223`，爬到 log :926 `guard10 alt=8.000001 x=233.80746 clip=anim_ladderwalk cursor=35.59381`。
- `Normal 1e6` 致死（盾先被命中打空后死亡）立即 log :929 `DeathStarted anim_death Falling=True climb=False own=False alt=8.000001/pre=8.000001 shield=0/0 speed=0.80318487→0.35711792 walk=anim_walk`。逐 dying tick :932：`alt t1=7.000001,t2=6.000001,...,t7=1.000001,t8=9.536743E-07,t9=0,t10=0,t20=0,minAlt=0`；`Falling=True t1..t8` 后 t9=False；`maxXDrift=0`（不横向滑）。
- 同一爬梯 path :933 `rate=29.207752 clipTicks=124 completeAt=124 removedAt=224=124+100 cueAt=78 crossingProducedAt=77 interval=[0.6166081,0.62472135)`，death clip 全程 anim_death、CorpseFade0、移除后 Falling/climb/ownsWalk 全 false。截图 before/after20 目检落地到 baseline，无悬空。

### 3.5 R127 partial 回归
- seed2026123201 pre `shield500/type3 carry=true anim_ladderwalk cursor2.8090436 groups1/2/2/0`；partial100 Normal→`shield400/type3 carry=true speed .8088018不变, WalkAnimation/frame/cursor/local/delta全不变, cursor仍2.8090436, blend0, groups1/2/2/0, 仅1 shield_hit`；下一步活跃 Step cursor**2.8090436→3.1601741** 继续，不reset。双窗同值。

## 4. 新 FAIL 详证 — W5-M3-R28-VIS-01（中；G2）

### 4.1 源应然：20-tick 死亡 blend 的源姿态必须是 `anim_walk` 首帧，不是旧携梯姿态
1. 源 `Zombie.cpp:8959-8962`：PlayDeathAnim 在给 DYING/rate 抽取前，若 shield attached 则 `DropShield(1U)`。
2. `Zombie.cpp:7592-7594` LADDER→`DetachShield`；`:8869-8877`：`mZombiePhase=NORMAL`，`mIsEating` 时重播 anim_eat，否则 **`:8876 StartWalkAnim(0)`**。
3. `StartWalkAnim:6760-6796`：PickRandomSpeed/Rand2 之后 `PlayZombieReanim("anim_walk", LOOP, 0, 0)`（或 walk2；Z22 只有 anim_walk）。`PlayReanim` `Reanimator.cpp:1335-1345` 当 blendTime=0 不调用 StartBlend、直接 `mAnimRate`/`mLoopType`/`SetFramesForLayer`；`:1065-1073` 重置 `mAnimTime=0`、last=-1，所以当前 body 已经是 anim_walk 的起点姿态。
4. 然后 `PlayDeathAnim:9034` `PlayZombieReanim("anim_death", REANIM_PLAY_ONCE_AND_HOLD, 20, aDeathAnimRate)`。`PlayReanim:1337-1338` 先 `StartBlend(20)` **再** SetFramesForLayer；`StartBlend:1083-1099` 对每个 track 调 `GetCurrentTransform` 存 `mBlendTransform`。所以这20 tick的 blend source 是**刚硬切到 anim_walk frame0 的变换**，死亡 clip 从它淡入。

### 4.2 项目现状：状态已按 R129 改对，但表现层从未先呈现 anim_walk frame0
- R129 `ActorInstance.cs:1555-1569`：持 LADDER 盾 lethal 分支先清 carrying、`_ = DropShieldAtDeath()`、`GetComponent<WalkerComponent>()?.StartWalkAnim(this, host)`，再 `DeathStarted/rate/Rand100`。`WalkerComponent.cs:987-1024` 的 StartWalkAnim 只写 Actor.state（WalkAnimation/WalkFrame/WalkCursor/…），不碰 `Actor` 的 Sprite/Body。
- 同 tick 真实桥返回后，`PlantZombieActors.cs:2156-2177` 的 `if (State.Phase is Dying or Dead)` 分支只 `Sprite.EndWalkSeek()` 然后 `Sprite.SeekDeathFrame(...)`，直接 `return`（:2184）；正常 Walking 路径里消费 `WalkHardCutPending` 的代码（`:2203-2412`）不会执行。
- `ActorSprite.cs:1170-1178`：`switched = Body.CurrentAnimation?.Name != "anim_death"`；`if (switched) Body.StartBlend(20);` 此时 Body 仍是旧 `anim_ladderwalk` 的旧 cursor（未曾在 anim_walk frame0 Sync 过），然后才 `PlayBody(animation,false,speed)`。`ReanimPlayer.cs:1443-1497` StartBlend 快照的就是这个旧姿态。
- 结果不是“没有 blend/没有死亡clip”这种低级问题，而是**视觉融合源错**：`State.WalkAnimation==anim_walk` 与 Body clip=anim_death/blend20看似通过，但前20 tick从携梯抬臂姿态淡入，源须从普通步行frame0淡入。这与 R23 曾判的旧 blend 残留同属 G2“状态被打断不得残留旧姿态参与过渡”；不改 RNG/伤害/死亡长度/坐标，故严重度中而非高。

### 4.3 双窗真窗复现与量化
- 真实桥自然路径（seed2026123202，5-3 真实选卡→Battle，Z22 row0行走8t后携盾500/type3/anim_ladderwalk，`ApplyDamageToActor(handle,1_000_000,DamageKind.Normal,DamageFlags.BypassShield)`；Cabbage/Kernel 的 LOBBED 亦走 BypassShield，5-3 首通可达）：死后状态 log :689 已是 `speed .2468277 / walk anim_walk / shield0 / carryfalse / body anim_death cursor0 blend20 active=True`。
- **快照实测**（直接读 `ReanimPlayer._trackBlends` 每个活动 track 的 X/Y/Kx/Ky/Sx/Sy/Alpha/Counter/Time，非靠截图猜）：在死后首次 Sync 立刻保存 actual；再用同一 Body 的公开 `ClearBlend/Play/SeekFramePosition/StartBlend(20)` 在相同采样器内生成两个控制快照（只动仓外 scratch 的已捕获探针 body，不再用于产品状态；control 顺序先 walk0 后 oldCarry，各前 `ClearBlend`）。
  - 实际 vs `anim_walk` frame0：`mismatches=19 maxDiff=58.01761 active=18/17`（真实Bypass），`mismatches=19 maxDiff=58.054596 active=18/17`（direct） → 明确不等。
  - 实际 vs 旧 `anim_ladderwalk` 在 lethal 前 cursor：`mismatches=0 maxDiff=0 active=18/18`（两者都逐字精确相等） → 证明快照来自旧携梯姿态。
  - 仓外 log 行：800c/1280c 各自 `:694`（actualBypass）与 `:699`（directHeld）两行；两窗数值逐字相同。
- **独立 direct 对照**：fresh Z22#2 先走8t，body=`anim_ladderwalk` cursor=2.7878668；直接 `BeginDeath`（随后按真实 ApplyDamage 的等价状态置 `Phase=Dying` 后 Sync）四抽已全等通过（§3.3），同次的 actual 快照与旧 carry **18/18 完全相等**、vs walk0 **19 mismatches/maxDiff58.054596**，排除“只有真实桥的其它命中副作用导致”。
- **截图目检（双窗）**：`work/w5-m3-review28-visual-r141/runs/w5r28v_800c/w5r28v_800c_R28HeldShield_bypass_after_lethal.png` 与 `.../w5r28v_1280c/w5r28v_1280c_R28HeldShield_bypass_after_lethal.png`（同 tick，SHA256 分别 `7BF5803CEBF711A1F009F98A6504DD7C96A1796BC2E67CD741FE9BBB7848A445`、`A1D1CEAB23AD739A251B64EB798D2CC21BABBF9950D146F5F0653CDA86EE6F94`）可见盾已从身体上消失（只剩掉落粒子），但僵尸命中后的首个画面仍维持携梯时抬起/伸出的长臂姿态；`R28DeathTimeline_death_after_lethal`（普通先破盾后致死同上）也是旧姿态。源应在此 tick 从步行首帧 blended。两窗截图仅渲染分辨率/平移差，姿态同错。
- 注：本席的判定是可机读的 transform-track 快照相等性，不是主观“看起来怪”。截图是附加证据；即便没有视觉观感争议，`StartBlend` 来源姿态与源 20-tick blend 不一致本身已违反 G2。

### 4.4 修复方向（本席只读，未改任何代码/测试）
- 在 `SyncVisualFrame` 进 Dying 分支前/内，识别 R129 `StartWalkAnim(0)` 后同一次命中已使 Body 必须硬切（尤其 `WalkHardCutPending` 仍为 true、ShieldHealth 已0、Phase Dying 的路径），先用 `ClearBlend`/无 blend 的普通走路首帧把呈现 Body 切到 `State.WalkAnimation` cursor0（并同步 ActorSprite 的 `_bodyAnimation` 缓存），然后才调用 `SeekDeathFrame` 做 StartBlend(20)。或等价地在模拟层为“致死前刚硬切的 walk 首帧”保留一个一次性的呈现快照并于 SeekDeathFrame 前消费。注意不要影响 R120/R125 的吃相/冻结语义或 R127 partial。
- 补一条**姿态来源** pin，不只断言 `MaxBlendCounter==20/active=true`：在真实 Bypass/HitsShieldAndBody lethal（以及 Normal先破盾后致死、爬梯中致死）后立即保存 `_trackBlends` 当前快照，与同一 ReanimPlayer 的 anim_walk frame0 控制 StartBlend 快照逐 track 对比应相等，且与 lethal 前 anim_ladderwalk 快照不等。只数 blend counter 的现官方 pin（`W5M3R129Tests` 与真窗）抓不到本条。

## 5. 5-3 选卡 UI / 宽屏 / 坐标（双窗 PASS 部分）
- `R28ChooserUi` seed2026123200，真实 LevelScene/profile level43 maxSeed34：`Chooser/Interactive pool35 contains KERNEL_PULT no COFFEE_BEAN`，phase Chooser。800 rootPos=(0,0)=ContentOffset(800,600)；1280 rootPos=(133,0)=ContentOffset(1066.67,600)。
- **CHOOSERMAP（两窗逐字相同）**：SUNFLOWER@100.00,163.00 WALL_NUT@206.00,163.00 TALL_NUT@418.00,309.00 PUMPKIN@365.00,382.00 KERNEL_PULT@153.00,455.00 FLOWER_POT@100.00,455.00 START@232.00,566.00。两窗 local+scene.Position 后的屏幕锚点逐项相同且全部在 visible rect 内。
- CHOOSERLOCAL wide=SUNFLOWER@-33,163 WALL_NUT@73,163 TALL_NUT@285,309 PUMPKIN@232,382 KERNEL_PULT@20,455 FLOWER_POT@-33,455 START@99,566（均 x−133）；800 是正坐标。真实 pointer 逐张选6：bank6、`_chooserSelection`顺序匹配、`_chooserWarningKey`空；真实 pointer Start→Battle `waves20 pots15 music grazetheroof cards6 incl KERNEL_PULT`，scene root保持同一 offset。
- 另 `R28ClimbDeath/R28HeldShield/R28DeathTimeline` 每场都重走真实 pointer 六选 bank6→进入 Battle（waves20/pots15）；`R28Z05Cue` 5-2 真实 pointer 六选（SUNFLOWER/WALL_NUT/TALL_NUT/PUMPKIN/FLOWER_POT/CABBAGE_PULT）→Battle **waves20 pots20**，均 PASS。没有把 screen 像素/ContentOffset 用作玩法坐标。
- 5-1 本轮只跑官方 R49 双窗144/0+VALUES/digest；未另做5-1私有UI快照/自然通关，不冒称。

## 6. 新方法 / 探针自伤透明记录 / 未做

**新方法**：① 从“blend counter/clip名对了”升级到直接读 R129 后的 `Reanimation` 20t blend **逐 track snapshot来源**，用同引擎控制快照对照旧 carry 与应然 walk frame0，双窗同seed精确重复；② 把 R129 字段重验扩到 5-2 Z05 实际 Battle 的死亡并量真实 cue tick（不只是读 JSON）；③ climb death量每tick Altitude、Falling真假、X漂移、cue跨区间、+100终点及两张图；④ 同seed新族2026123200-204与真实 Bypass/HitsShieldAndBody 桥路径，而非仅作者pin。

**校准 / 自伤（全部保留、非产品FAIL）**：
- `w5r28v_800a`（build 后的首跑）21 PASS/2 FAIL 后异常中止。原因：① 我把 cue 期待为穿越产生同 tick，少算源 `UpdateDeath` 读上一tick结尾的 +1 tick，后以 `crossingProducedAt+1` 校正；② 死亡 timeline 已移除 Actor 后还试图对已释放 ReanimPlayer做控制快照，`ObjectDisposedException`。均探针问题。保留 log：`work/w5-m3-review28-visual-r141/runs/w5r28v_800a/run.log` 98992 B SHA256 `C14E70A2BF24F941230928EAE664F0E483FEB1903EE817C416DCD3354931D5D0`。
- `w5r28v_800b` 48 PASS/2 FAIL。原因：① 我在 DeathTimeline 中做了早-控制快照后 `SyncVisualFrame` 想恢复，但 `ActorSprite._bodyAnimation` 缓存仍为 anim_death，实际 Body 停在 anim_ladderwalk，导致同场后续 hold/blend1 断言失败（探针自伤，不是产品；最终版完全删去对进程内正在播放 actor 的控制性改写）；② direct BeginDeath 控制忘了在 Sync 前置 `Phase=Dying`（真实 ApplyDamage wrapper 会先设），Sync走了 Walking hard-cut 路，快照为空，后修正；修正后 direct 与真实Bypass一致地显示产品FAIL。保留 log：`.../runs/w5r28v_800b/run.log` 263407 B SHA256 `29B8007EEB3022C0D930B83D110CC1A33AC13BCDF9512D67E2DC80C537FA7BB8`。
- 最终 **800c/1280c** 两者均仅1条 `R28V FAIL`（stdout+stderr 重复打印）。它对应真实产品快照缺陷；不改“期望”为迁就产品。

**未做 / 不冒称**：
- 未运行 Core全量、validate-data、selftest、golden、CoordinateGate/LevelIdGate、capability（这些不是本席本轮 fresh PASS；只引官方M3首跑的 solution build 0 error）。未自然打完20波（用真实选卡/Battle、真实 Step，但后续伤害由真实桥施加），未验通关奖励/存档、Almanac/商店/设置、HD/全屏/1366第三窗；所有 Godot `--mute`，只证 CueLog/时刻/状态/画面，无实声听感。
- 磁力×Z22 Ladder、W5 finished replay deferred，未改、未计。未重扫4-1之前/第四大关。未改 production/test/data，未commit。
- 落盘前仓内除本文件外只见并行席 `docs/INDEPENDENT_W5_M3_REVIEW28_MECH_R141.md`（untracked，非本席），未见 DATA；主仓 `git diff --stat`空、HEAD仍8e904b1。并行 MECH 报告判 PASS 且没有覆盖此处 blend 快照来源；不冲突，本席独立判 FAIL。

## 7. 最终判定

**FAIL — W5-M3 第二十八轮视觉 / 坐标 / 宽屏席（HEAD 8e904b1，首通范围）：新 FAIL = 1（W5-M3-R28-VIS-01，中，G2）。**

R129 的 per-type cue（Z22 .62/Z05 .68 实测 tick）、持盾四抽/清盾、爬梯死亡逐tick落地、hold/fade +100 与 alpha 均成立，官六跑与5-3 UI双窗映射全绿。但断盾致死后的前20 tick死亡 blend 从旧携梯姿态而非源硬切后的 anim_walk frame0 采样：真实Bypass与direct同证，双窗 exact。请打回补“先呈现硬切 walk 首帧，再 StartBlend20 进 anim_death”的表现层衔接，并补快照来源 pin，再走 fresh 复审；在此之前不能按三席全 PASS 合并。
