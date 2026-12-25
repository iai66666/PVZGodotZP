# W5-M3 第二十四轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证日期：2026-12-25。验证者：fresh `w5-m3-review24-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review24`（lead 派工：角度=W5-M3 第二十四轮视觉/坐标/宽屏；报告 `docs\INDEPENDENT_W5_M3_REVIEW24_VISUAL_R141.md`）。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD **`1d0b72d675523ba88828e5fca51bab7daa12e14b`**（`1d0b72d`，R126）。开工 `git status --short` 为空。本席未改 production/test/data、未 commit；仓内只新增本文件。仓外证据根=`D:\all\项目\DSH工作区`；本轮 scratch=`work\w5-m3-review24-visual-r141`；原版对照=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 已读/核对：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` 的范围、5-3 配置与 §8.11 finished replay deferred、§8.12 磁力×Z22 Ladder defer（M4 前，不阻断 M3）；`docs\W5_M3_R126.md` 全文（题述合并文件 `W5_M3_R105-R126.md` 仓内不存在，按前轮惯例读逐轮原文；本轮重点 R126，并回归 R125/R124/R120 相关段）；`docs\INDEPENDENT_W5_M3_REVIEW23_VISUAL_R141.md` 全文；`git show 1d0b72d` 的 `ActorInstance.cs` / `R105W5M3Probe.cs` 改动全文；当前 `ActorInstance.cs:1051-1098`、`LadderComponent.cs:15-95`、`WalkerComponent.cs:171-220,987-1024,1131-1138`、`ActorSimulation.cs:329-365,1475-1493`、`PlantZombieActors.cs:2196-2212,2585-2597`、`ActorSceneBridge.cs:1710-1733,1858-1866`。源：`Zombie.cpp:4404-4433,4437-4440,7044-7055,8846-8887`。
> 范围：只验 **5-3 / 5-2 / 5-1 / R126 近期改动**，**首通**。W5 finished replay 与磁力吸 Z22 按 SCOPE **deferred**，未修、未计 PASS/FAIL。未重扫 4-1 之前或第四大关旧全量。**按 lead 收敛指令本轮不再扩跑**：见 §5「未做」。

## 0. 结论（先给 lead）

**PASS — W5-M3 第二十四轮 视觉 / 坐标 / 宽屏席（审定 HEAD `1d0b72d`，首通范围）：本席新 FAIL = 0。**

- **R126 pre-beat 假吃 blend 清 0 成立**：新 seed 双窗独立复验，unfrozen / butter-prebeat / frozen pre-beat 三条入口在破盾后立即 `anim_walk`（或所选 `anim_walk*`）`cursor=0`、`blend=0/active=False`、`auto=false`、groups1/0/0/0；frozen 5 tick 每 tick 保持 blend0，解冻后 clip 正常继续（cursor>0、blend0）。
- **R120 真吃 blend 保护未被 R126 误伤**：真 `EatingActive` 稳态 `anim_laddereat` → 500 Normal 破 LADDER 盾后立即 `anim_eat cursor0 blend20 active`、`Attacking/EatingActive` 保持、`speed` 不变、`EatRestartPending` 已消费；无黄油下一 tick 19 再 17；同 tick 黄油冻结保持 20 不重复扣，5 frozen tick 为 19→18→17→16→15，解冻后 `anim_eat blend0` 仍 `EatingActive`。
- **R126 爬梯续爬修复成立**：携 500 LADDER 盾 Z22 用**已有真实梯**爬到 alt6.4 被打 500 Normal → 立即 `shield0/carry=false` 但 `LadderClimbActive=true`、`ComponentOwnsWalk=true`、`Falling=false`；随后继续爬到 `maxAlt=89.60005` → `Falling=true` → 落地 `alt=0/Falling=false/climb=false/owns=false/alive=true`，X 继续正常前进。**unfrozen、先黄油、先 IceTrap、先破盾后同 tick 黄油** 四路双窗同值通过。
- **5-3 选卡 UI 双窗通过**：真实 `LevelScene` 5-3 chooser：`pool=35`（有 KERNEL_PULT、无 COFFEE_BEAN）、UI Interactive；6 选（SUNFLOWER/WALL_NUT/TALL_NUT/PUMPKIN/KERNEL_PULT/FLOWER_POT）→ `bank=6`、无 warning；真 pointer Start → `Battle waves=20`。16:9 下本地 slot 中心为负（左移的 chooser 锚点）加 `scene.Position=(133,0)` 后屏幕中心与 4:3 相同且都在 visible 1066x600 内（见 §3，**不是产品 FAIL**）。
- **fresh 双窗探针全绿**：`w5r24v_800b` **148 pass / 0 fail**、`w5r24v_1280b` **148 pass / 0 fail**（exit0，非 headless，真实 Windows 窗；见 §1）。
- **未扩跑项不冒称 fresh**：按 lead「不再扩跑」，本席本轮**未 fresh 跑**官方 R105/R93/R49 六跑、主仓 build/Core、CoordinateGate/LevelIdGate、selftest/golden/validate；作者 R126 文档中的这些数字**不是本席证据**。本席唯一 fresh 构建是 scratch 探针工程（0 errors，169 warnings）。

## 1. 本轮 fresh 实跑（唯一最终证据 800b / 1280b）

| 检查 | 结果 | 证据（相对 `D:\all\项目\DSH工作区`） / 大小 / SHA256 |
| --- | --- | --- |
| 自写 scratch `W5Review24M3VisualProbe` 800×600（`w5r24v_800b`） | exit0；**148 pass / 0 fail**；24.92s；SUMMARY `:3074`；15 PNG | `work\w5-m3-review24-visual-r141\runs\w5r24v_800b\run.log`；680467 B；`32B7DE1F5AE587E75DE914FC683DD4E42876B538BC223BEDA9C994BA99F14C65` |
| 自写 scratch 同上 1280×720-Wide（`w5r24v_1280b`） | exit0；**148 pass / 0 fail**；27.79s；SUMMARY `:3074`；15 PNG | `...\runs\w5r24v_1280b\run.log`；679995 B；`B91465003F210AE93D18866713FAEE292267FB6EC290E75E1F2A8503CDB27D4D` |
| scratch 构建（`dotnet build PVZGodotZP.csproj -c Debug --nologo /clp:ErrorsOnly`） | exit0；**0 errors**，169 warnings；14.19s | `work\w5-m3-review24-visual-r141\scratch-build.log` |
| scratch 探针源码 | `W5Review24M3VisualProbe.cs`；127619 B；SHA256 `7E4031736E0EC7ECD0C1A467B07FC2BC3EF5F147BF98C329B101D18883E6757D` | `work\w5-m3-review24-visual-r141\scratchproj\src\Dev\W5Review24M3VisualProbe.cs`（`.tscn` 同目录，class/资源改名） |

真窗确认（800b / 1280b 各一行）：`R24V PASS real window (not headless) | display=Windows`；`visible=800x600` / `visible=1066x600`；`WIDESCREEN attach root=LevelScene position=(0, 0) ... visible=(800, 600) clip=True` / `position=(133, 0) ... visible=(1066, 600) clip=False`。两窗最终 META：`exit=0 timedOut=False`（`w5r24v_800b` 24920ms / `w5r24v_1280b` 27793ms）。**同一 seed 在两窗逐项同值**（两窗 log 的 148 条 PASS 范围与关键数值一致，下述引用 800b 行号，1280b 同号）。

### 1.1 本轮探针实际覆盖的 case（新 seeds 2026122800–2852）

`R24ChooserUi`(2800) → `R24AlmanacZ22`(2810) → `R24FrozenButterWalk`(2821) → `R24FrozenIceWalk`(2822) → `R24FrozenButterPlacing`(2823) → `R24FrozenButterPreBeat`(2824) → `R24PreBeatUnfrozen`(2841) → `R24PreBeatButtered`(2842) → **`R24EatNoButter`(2851) → `R24EatButter`(2852) → `R24ClimbUnfrozen`(2831) → `R24ClimbButterBefore`(2832) → `R24ClimbIceBefore`(2833) → `R24ClimbButterAfter`(2834)**。前 8 个是 R125/R124/R120 回归（其中 pre-beat 加严 blend 断言），后 6 个是本轮新增（R120 真吃保护、R126 完整续爬轨迹）。

## 2. R126 复验

### 2.1 pre-beat 假吃 blend 清 0（R23-MECH-01）

改后 `ActorInstance.cs:1095`（离开 fake Attacking 且非 EatingActive 时 `ClearWalkBlendPending=true`）经 `PlantZombieActors.cs:2593-2595` 的 `SeekWalkFrame(...,0,ClearWalkBlendPending)` 清旧 `anim_laddereat` blend；`ConsumePendingDetachWalkRestart` 在 frozen 分支之前消费。本轮双窗实测：

- **unfrozen**（`:1531` PASS）：pre `anim_laddereat cursor=11.04` 的 fake pose 破盾后 → `walk=anim_walk clip=anim_walk cursor=0`、**`blend=0 active=False`**、auto=false、`clearPending=False`（已消费）、groups ladder1/hand0/lower0/upper0。
- **butter-prebeat**（`:1314` PASS）：同样立即 `anim_walk cursor0 blend0 active=False auto=False imm=True`；`R126 after 5 frozen ticks`（`:1318` 附近）：`cursor=0 auto=False blend=0/False butter=395 rngSame=True groups1/0/0/0`；`after thaw`（`:1320` 附近）：`imm=False phase=Walking shown=anim_walk cursor=0.13535914 blend=0 active=False groups1/0/0/0`。
- **R125 原 C 等 frozen placing detach** 仍 `shown=anim_walk cursor0 blend0 active=False groups 1/0/0/0`；**R125 A/B frozen walking detach** 仍 `blend0 active=False auto=False pending=False wfc=0 rngSame=True`（两窗 PASS，见 `run.log` 的 `R24Frozen*` PASS 行）。

### 2.2 R120 真吃 blend 保护（防止 R126 过清）

新增 `R24EatBlendProtectionCase`（`W5Review24M3VisualProbe.cs`，真实 5-3 预设花盆 (2,3) 种 SUNFLOWER → 真 `EatingActive`）。双窗结果：

- pre：`clip=anim_laddereat cursor=11.039995 blend=0/False eat=0.47999978 eating=True phase=Attacking carry=True shield=500/3`（确认真吃，不是 fake）。
- 500 Normal 破盾 immediate：`clip=anim_eat cursor=0 blend=20/True auto=False`，`phase=Attacking eating=True pend=False eat=0 last=-1 speed=0.79760665->0.79760665`（`speed` 不变，`EatRestartPending` 已由桥的同 tick Sync 消费）。
- **无黄油**：下一 tick `clip=anim_eat blend=19/True cursor=0.345 eat=0.015`；再 2 tick `blend=17/True cursor=1.035 eat=0.044999998`，`eating=True`。blend 没有被归 0。
- **同 tick 黄油**：冻结后立即 `anim_eat cursor0 blend=20/True auto=False`（未重复扣），counter400；5 frozen tick：`blends=[19,18,17,16,15]`、`butter=395`、`clip=anim_eat`、`eating=True`、`phase=Attacking`；解冻后 `alive=True imm=False eating=True phase=Attacking clip=anim_eat blend=0/False butter=0 cursor=2.07`。

→ R126 的 `if (Phase == Attacking) ClearWalkBlendPending = true;` 只在 `else`（EatingActive=false）分支，真吃路径保持源 `PlayZombieReanim("anim_eat", LOOP, blend20, 0)` 语义；**未回归**。

### 2.3 携盾爬已有梯 mid-climb 破盾 → 继续到顶/下落/落地（R23-VIS-01）

改后 `ActorInstance.cs:1065-1076` 用 `wasClimbingLadder=LadderClimbActive` 保留 `LadderClimbActive/ComponentOwnsWalk`；`ActorInstance.cs:1077-1096` 仍清 carrying/placing、`WalkOverride=null`、`WalkHardCutPending=true` 并由 wrappers 的 `StartWalkAnim(0)` 走普通 walk。源 `DetachShield 8846-8887` 不动 `mZombieHeight`，源 `UpdateActions 4437-4440` 下一 tick 仍 `UpdateClimbingLadder`。本轮 fresh 双窗 4 个模式：

| 模式 | pre（alt6.4） | 破盾 immediate | frozen 5 tick / 解冻后 | 到顶 → 落地 |
| --- | --- | --- | --- | --- |
| **unfrozen** `R24ClimbUnfrozen` | `alt=6.4000006 clip=anim_ladderwalk carry=True shield=500/3 climb=True own=True` | `shield=0/0 carry=False climb=True own=True falling=False alt 6.4000006->6.4000006 phase=Walking clip=anim_walk=walk cursor0 blend=0/False auto=False hardcut=False wfc=0 groups1/0/0/0` | 6 Step `alt=11.200002 climb=True clip=anim_walk` → 继续 | `maxAlt=89.60005 sawFalling=True upSteps=98` → 落地 `alt=0 falling=False climb=False own=False alive=True x=236.22766->160.78587 fallSteps=90 clip=anim_walk blend0/False`；落地后 40 Step `phase=Attacking eating=True clip=anim_eat`（正常走向屋顶花盆） |
| **先黄油** `R24ClimbButterBefore` | 冻结前 `imm=True butter=400 climb=True shield500 clip=anim_ladderwalk` | 同上 `imm=True` immediate（`clip=anim_walk cursor0 blend0/False auto=False`） | 5 tick：`alt=6.4000006 climb=True own=True falling=False clip=anim_walk cursor0 blend0/False auto=False butter=395 groups1/0/0/0`；解冻 `alt=7.200001 climb=True` | `maxAlt=89.60005 upSteps=103` → `alt=0 x=235.67743->161.50595 fallSteps=90 alive` |
| **先 IceTrap** `R24ClimbIceBefore` | `IceTrapTicks=400 imm=True climb=True shield500 clip=anim_ladderwalk` | 同上 `imm=True` | 5 tick：`alt=6.4000006 ice=395 butter=0 climb=True clip=anim_walk cursor0 blend0/False`；解冻 `alt=7.200001 climb=True` | `maxAlt=89.60005 upSteps=103` → `alt=0 x=235.24876->160.56009 fallSteps=90 alive` |
| **先破盾再同 tick 黄油** `R24ClimbButterAfter` | pre `alt=6.4000006`（未冻） | 先破盾同 §2.3 immediate，随后 ApplyButter：`counter=400 imm=True climb=True own=True clip=anim_walk cursor0 blend0/False` | 5 tick 同上 `butter=395`；解冻 `alt=7.200001 climb=True` | `maxAlt=89.60005 upSteps=103` → `alt=0 x=235.86832->146.96227 fallSteps=90 alive` |

关键点：破盾 immediate 及 frozen 5 tick 中 **`LadderClimbActive`、`ComponentOwnsWalk` 一直 true**，`Falling=false`，altitude 冻结在 6.4000006；解冻后第一步 alt7.200001；到 90 后 `StepClimb` 自清 climb/owns 并置 `Falling=true`；`StepFalling` 90 tick 后 alt0、Falling=false。**无 hover-walk、无永久 6.4、无残留 blend**；落地后正常进入 Attacking/eating 或继续走（不同 seed/路径）。

### 2.4 其它回归（同批探针）

- `R24AlmanacZ22`（5-3 关内 Almanac live Z22，groups 1/2/2/0、additive 物化序、源组 vs 缺组 RGBA 反事实、ShowZombie 重建、真 Escape 两次关闭无残留）双窗 PASS（`run.log` 中 `R24AlmanacZ22` 各行，未改断言）。
- `R24FrozenButterWalk/IceWalk/ButterPlacing/ButterPreBeat`、`R24PreBeatUnfrozen/Buttered` 双窗 PASS（148 条中含这些）。

## 3. 5-3 选卡 UI 双窗（含 16:9 坐标澄清）

`R24ChooserUi` 双窗真实 `LevelScene`（level 5-3, seed 2026122800, profile level43 maxSeed34）：

- 800：`phase=Chooser ui=Interactive pool=35 hasKernel=True hasCoffee=False`；`rootPos=(0,0)`；6 选 + Start 都在 visible 800x600 内；真 pointer 选 6 → `bank=6 selection=[SUNFLOWER,WALL_NUT,TALL_NUT,PUMPKIN,KERNEL_PULT,FLOWER_POT] warningKey=`；`Start -> Battle waves=20`。`..._R24ChooserUi_53_chooser6.png` 等 15 PNG。
- 1280：`rootPos=(133,0) visible=1066x600`；`startLocal=(99,566) startScreen=(232,566)`；slot `SUNFLOWER local(-33,163)→screen(100,163)`、`WALL_NUT (73,163)→(206,163)`、`TALL_NUT (285,309)→(418,309)`、`PUMPKIN (232,382)→(365,382)`、`KERNEL_PULT (20,455)→(153,455)`、`FLOWER_POT (-33,455)→(100,455)`。屏幕坐标全在 visible 1066x600 内，且与 800 的 screen 值逐项相同；真 pointer 6 选/Start/Battle waves20 均 PASS。
- **透明记录**：R23 的 1280 断言失败（`w5r23v_1280b`）是 R23 探针拿 local 坐标与 1066 宽比，不是产品缺陷；本轮首跑 `w5r24v_1280a` 我先错误加了 `allInsideLocal`（要求 local 也在 0..800）得 **147/1**，同 run 的 6 选/Start 指针全 PASS；该断言与产品无关（wide chooser 锚点左移、`LevelScene.ClipContents=false`，local 可为负，screen=local+133 可见）。修正为仅 screen 后，重编并重跑最终 `w5r24v_800b`/`w5r24v_1280b` 均 **148/0**（中间 run `w5r24v_800a` 148/0、`w5r24v_1280a` 147/1 保留不删）。

## 4. 新方法 / 覆盖与证据质量

- **新 seed 全量**：2026122800–2852，不与 R23（2026122700–2742）或作者官方 seed 重叠；双窗同 seed 同值。
- **R126 不只是复跑作者 pin**：新增 (a) frozen pre-beat 5 tick 逐 tick blend0/activefalse 断言与解冻后 blend0 断言；(b) R120 真吃 `anim_laddereat` → `anim_eat` 20t blend 保护的双路（无黄油 / 同 tick 黄油）新夹具；(c) 爬梯续爬不仅验“还在爬”，而是一路读到 **maxAlt≈89.6 → Falling → 落地 alt0 → 落地后 40 Step 正常动作**；(d) 新增 **IceTrap 中爬梯破盾**、**破盾后同 tick 黄油** 两个作者 R126 pin 没有的状态组合，均通过；(e) 读 production diff 对照源 `Zombie.cpp:4404-4433,8846-8887` 确认保留 `ComponentOwnsWalk` 的必要性。
- **新角度**：用 `scene.Position` 映射 local→screen 验证 16:9 chooser；确认 wide chooser 的负 local 是锚点左移+`ClipContents=false` 的设计，不是越界。
- **只读**：主仓 `git status --short` 开工为空；未改 production/test/data；未 commit。主仓仅新增本文件（落盘后核验见 §5）。scratch 工程是 HEAD 的 hardlink 镜像（主仓 src/tests/tools/docs/assets_local 文件 + `.godot` 缓存从 R23 scratch 补全，另加 `W5Review24M3VisualProbe.{cs,tscn}` 与旧 R23 probe 副本），**不是主仓变更**。

## 5. 未做 / 不冒称 / 限制

- 按 lead「立即落盘最终报告并给结论；不再扩跑」：**未 fresh 跑**官方 R105 M3 / R93 M2 / R49 M1 的六跑、主仓 `dotnet build`/Core、CoordinateGate/LevelIdGate、selftest/golden/validate/capability。作者 `W5_M3_R126.md` 的 Core1999/R105 148/R93 142/R49 144 等数字未被本席复核，不作为本席证据。
- 未跑自然 20 波完整通关/奖励/存档；未跑 HD/全屏/1366 第三窗；全部 Godot `--mute`，无实声听感；未重扫 4-1 之前与 W4 全量；磁力×Z22 Ladder、finished replay 按 SCOPE defer，未计 PASS/FAIL。
- 探针自写，存在自身断言错误风险；本轮出现过一次 wide `allInsideLocal` 自伤（147/1→修正后 148/0），已在 §3 完整披露并保留中间 run。
- 本席**没有找到新 FAIL**；但这不是「未用新方法」的重复通过：新 seed、新 Ice/破盾后黄油组合、完整续爬轨迹与真吃 blend 保护均已实跑（§4）。按 FIDELITY_GATES §4，最终三轮全 PASS 仍以 lead 汇总 DATA/MECH/VIS 三席与本轮后续为准。

## 6. 最终判定

**PASS — W5-M3 第二十四轮 视觉 / 坐标 / 宽屏席（审定 HEAD `1d0b72d`，首通范围）：本席新 FAIL = 0。**

R126 两项（pre-beat 假吃 blend 清 0、携盾爬已有梯 mid-climb 破盾继续爬至 90/落地）经本席 fresh 双窗独立复验成立，且 R120 真吃 20t blend 保护未被误伤；R125/R124 既有 frozen detach 回归保持；5-3 选卡 UI 双窗（含 16:9 `local+scene.Position→screen`）通过。最终 fresh 证据：`w5r24v_800b` **148/0**、`w5r24v_1280b` **148/0**（exit0，Windows 真窗，SHA256 见 §1）。未扩跑项已在 §5 逐条列出，不冒称。
