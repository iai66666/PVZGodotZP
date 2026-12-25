# W5-M3 第五轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m3-review5-mech`（只读机制 / 音频席，未参与 W5-M3 实现）。
> Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review5`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`d73535863961c2765af1b307338477bbd6b33aa3`（`d735358`，R109 第四轮复审全修）。
> 开工时 `git status --porcelain` 为空；本席未改 production/test、未 commit；本席在仓内只新增本文件 `docs/INDEPENDENT_W5_M3_REVIEW5_MECH_R141.md`（同轮其它席的 docs 不属本席）。
> 范围：按最新派工只验 5-3 / 5-2 / 5-1 边界与 R105–R109 近期改动；首通范围；W5 finished-adventure replay 按 `WORLD5_SCOPE.md` 明确 **deferred**，不作 PASS/FAIL 依据；磁力吸 Z22 梯子按 lead 裁定 + `WORLD5_SCOPE.md` §8.12 **defer 到 W5-M4 前，不阻断 M3、不声称已修**；未重扫 4-1 之前或第四大关旧全量。
> 证据根：`D:\all\项目\DSH工作区`（下文相对路径默认相对此根）；项目文件相对项目根；原版对照根=`work\pvz_research\_src\PvZ-Portable\src`（下称“源”）。

## 0. 结论（先给 lead）

**FAIL（第五轮机制 / 音频席，W5-M3 首通范围）— 新发现 2 条产品级 FAIL。** 官方探针双窗 70/0、R93 136/0 ×2、R49 144/0 ×2、Core 1972/0 与静态门禁都真绿；R109 对“**已经在吃**的普通僵尸遇新出现的梯子”的 2-draw + blend20 修复在 fresh 官方日志与本人独立 control scratch 下成立。但 R109 用 `Phase == Attacking` 代替原版 `mIsEating`，且 eat-beat 检查仍放在 `HeadDropped` 早退之前，于是同一条 M3 梯子规则在 5-3 首通自然可达的两个状态上额外消耗共享 RNG、重掷速度/走动画：

| 新 FAIL | 严重度 | 一句话 |
| --- | --- | --- |
| **M3-R5-MECH-01** | 高（G2 / G7 RNG 流；5-3 首通可达；R109 回归） | 普通 Z_01 **第一次走入**一个已经有梯子的 WALL_NUT 格：R109 把 `Phase==Attacking` 当 `mIsEating`，于是 `TryStopForLadder` 调用 `StartWalkAnim(20)`，多抽 `NextFloatRange(.14)`+`NextBelow(2)` 共 **2 个共享 RNG draw** 并重掷 speed / `anim_walk|anim_walk2`。源 `EatPlant` 先走梯子分支 → `StopEating()`，此时 `mIsEating==false` → 立即 return，**0 draw、不重掷**（`StartEating()` 在 7057 根本没执行）。R105 官方探针的“先放好梯再 spawn Z_01”旧用例就是这个路径，但只断言爬梯/不减血，没 pin RNG，故 70/0 未拦住。 |
| **M3-R5-MECH-02** | 高（G2 / G7；5-3 首通可达） | **已经断头（HeadDropped）仍在吃**的 Z_01，梯子出现后：`WalkerComponent` 在 eat beat 先调 `TryStopForLadder`（StartWalkAnim(20) → 2 extra draws、离开吃相、BeginClimb），**之后**才 `if (HeadDropped)` 早退。源 `CheckIfPreyCaught` 6862 `!mHasHead` 直接 return，到不了 `EatPlant` 的梯子分支，不应停吃/爬梯/抽这 2 个 draw。动态：断头后无梯每 tick 恰 1 个 headless-bleed `Rand(5)` draw；开梯下一 tick **3 draws**、phase Walking/climb=True/useCol=2、speed .24901→.36615、anim_walk→anim_walk2。 |

两条都由仓外 Core scratch 真实 `ActorSimulation.Step` 的逐 tick RNG 消耗 + 状态读数证明（不依赖听感）：`work\w5-m3-review5-mech-r141\scratch-probe-run.log`（26 行，3147 B，SHA256 `8EA0184E676C05AAF937EEFA10BA84E0F7BB592BBD2A62D454D9AAA95DA86B4B`）。按 FIDELITY_GATES §4，只要有一条即打回修复并重跑三遍独立验证，本轮判定不可发布。

## 1. 本席 fresh 实跑（HEAD d735358）

| 检查 | 结果 | 证据（相对 `D:\all\项目\DSH工作区`） |
| --- | --- | --- |
| 主仓 Debug solution fresh build（官方 runner 内） | exit0；**0 errors / 254 warnings**；13.36 s | `runs\w5m3r5mech_800\build.log`（86 B，SHA256 `8ED3A11C94A4E5E333A3DBDB07B63A26467B19BC9307A170B4745E65CAF1C78F`） |
| 官方 `R105W5M3Probe` 800×600（`--mute`） | exit0；**70 pass / 0 fail**；769 行 | `runs\w5m3r5mech_800\run.log:580` SUMMARY；113164 B；SHA256 `E36A5BB5D3B451694D37953CF81BF914ADF9A1E6CB541A7DA96FDADE8DA57374` |
| 官方 `R105W5M3Probe` 1280×720-Wide（同 fresh DLL，`-NoBuild`） | exit0；**70 pass / 0 fail**；762 行；`:32` `WIDESCREEN attach root=LevelScene position=(133, 0) size=(800, 600) visible=(1066, 600)` | `runs\w5m3r5mech_1280\run.log:580`；112464 B；SHA256 `ED26CD603930178FC63B245B2E241FCFAEBA1653179C408F57759A7D522F53D1` |
| 官方 `R93W5M2Probe` 800×600（locale-neutral runner 副本，`-NoBuild`） | exit0；**136 pass / 0 fail**；3945 行 | `runs\w5m3r5mech_m2_800\run.log:3160`；598228 B；SHA256 `A251E2F0314584B2E87E1B02983E54825E8F9A2E9CEFFE6342D049F5E0131C8A` |
| 官方 `R93W5M2Probe` 1280×720-Wide（同上，`-NoBuild`） | exit0；**136 pass / 0 fail**；3953 行 | `runs\w5m3r5mech_m2_1280\run.log:3168`；599567 B；SHA256 `12F2616D6BD68C2B2BCFFEEA6E042C8E9465C4558C4CEED477463B91F36A96DD` |
| 官方 `R49W5M1Probe` 5-1 边界 800×600（`-NoBuild`） | exit0；**144 pass / 0 fail**；3092 行；`R49 DIGEST battle=9C054AD5209480E2 len=1068`（`:259,538`，未变） | `runs\w5m3r5mech_m1_800\run.log:2426`；430827 B；SHA256 `A2E90D5AE8A0D2F2D70D7AE6A141563A0C53638857475C68B548F3050233B788` |
| 官方 `R49W5M1Probe` 1280×720-Wide（`-NoBuild`） | exit0；**144 pass / 0 fail**；3092 行；`R49 DIGEST battleHash=9C054AD5209480E2 battleLen=1068`（`:538`，未变） | `runs\w5m3r5mech_m1_1280\run.log:2426`；431191 B；SHA256 `32F5F0BDC9D2209DD20BE463869315B9F3286A9587634F6FF0BDEA1DE82C3CE7` |
| Core 全量 `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo` | exit0；**1972 passed / 0 failed / 0 skipped**；19 s | `work\w5m3r5mech_core.out`（334 B，SHA256 `946179851291BFE3DE3249AD43482C55EC6C1E4B0F761EF5D9F4616D933711B3`） |
| 静态门禁 | `CoordinateGate` PASS（205 files）；`LevelIdGate` PASS（185 files）；`git diff --check HEAD~1 HEAD` exit0 | 本席 console（`COORD_EXIT=0` / `LEVELID_EXIT=0` / `DIFFCHECK_EXIT=0`） |
| 本席仓外 Core scratch（找新 FAIL / 复验 R109；见 §2、§3、§5） | exit0；输出见 §2.1 / §2.2 / §3 | `work\w5-m3-review5-mech-r141\scratch-probe-run.log`（26 行，3147B，SHA256 见上）；`scratchcore\Program.cs` SHA256 `B10829F08CCE5C8483406EC6C0361A15EF979C2B29C2D0CBBDFC61F0BEA21081` |

官方 runner：`work\r142-chooser-rerun.ps1`（R105，未改）；R93/R49 用同一 locale-neutral 副本 `work\r142-chooser-rerun-r8mech.ps1`（与主 runner 仅删 `--locale/--lang`，未改断言/产品）。全部 Godot runner 均 `--mute`。本席**没有**跑 validate/golden/selftest/capability（机制席只 fresh 跑官方探针 + Core + gates），不把未跑项写成 PASS。

## 2. 新 FAIL 详证

### 2.1 M3-R5-MECH-01（高，G2 / G7；R109 回归）— “走入已经有梯子的格”被误当 StopEating-after-eating：2 个共享 RNG draw + 重掷 speed/walk 动画

**原版（源）**
- 只有 `Zombie::CheckIfPreyCaught` 的全局吃拍（`mZombieAge % aTicksBetweenEats == 0`，`Zombie.cpp:6866-6874`）才会 `FindPlantTarget(CHEW)` → `EatPlant(aPlant)`（`:6885-6889`）。
- `EatPlant` 先看梯子（`:7044-7055`）：`if (GetLadderAt(col,row) && type != DIGGER) { StopEating(); if (HEIGHT_ZOMBIE_NORMAL && mUseLadderCol != col) { height=HEIGHT_UP_LADDER; useCol=col; } return; }`。**`StartEating()` 在 `:7057`，在梯子分支之后**。
- `StopEating()` `:6800-6805`：`if (!mIsEating) return;` 在 `StartWalkAnim(20)`（`:6813`）之前。一个刚走近、此前没吃过东西的僵尸 `mIsEating == false`（`mIsEating=true` 只在 `StartEating` `:6727` 赋），所以这条路径 `StopEating()` **立即返回**：不调 `StartWalkAnim(20)` → 不 `PickRandomSpeed`（`NextFloatRange(.14)` 1 draw）也不 `Rand(2)`（`:6779` 1 draw）→ **0 共享 RNG draw**，Speed/WalkAnimation 保持走路值。之后 `UpdateClimbingLadder` `:4404-4433` 只改 altitude/mPosX/height，不抽 RNG。
- 因此“先有梯、后走到”与“已在吃、梯子后来”在源里是**不同 RNG 语义**：前者 `mIsEating=false` → 0 draw；后者 `mIsEating=true` → 2 draw。

**项目（HEAD d735358）**
- Walking 分支 `src\Actors\WalkerComponent.cs:503-520`：下一次 `_ground` frame event 就把 `actor.Phase = ActorPhase.Attacking`、`EatAnimTime=0`、`AdvanceEatReanim(actor)`（`eatTime .009`），此处**不查梯子**。
- 下一 tick 进入 Attacking 分支；`:316-320` 计算 `onEatBeat` 后 `if (onEatBeat && LadderClimbRules.TryStopForLadder(...)) return;`。此时 `Phase` 已是 Attacking。
- `src\Actors\LadderComponent.cs:37-47`：`var wasEating = actor.Phase == ActorPhase.Attacking; if (wasEating) { ...StartWalkAnim(actor, host, blendTicks: 20)... }` → `WalkerComponent.cs:872` `PickRandomSpeed`（`NextFloatRange(.14)` 1 draw）→ `:902` `RollWalkAnimation`（`NextBelow(2)` 1 draw）→ **2 draws**，speed 重掷、walk 动画变体重选（并 `WalkHardCutPending=false`/blend20，而源这个状态根本没有 StartWalkAnim/PlayZombieReanim 的 blend 切换）。
- R109 报告 §1 写的“非 Attacking 的普通‘走过已有梯子’路径不额外重抽 RNG（保留现状）”前提不成立：项目把“进入 Attacking”当作 `StartEating` 的等价，但进入 Attacking 在 Walking 的 frame event 就发生，比吃拍早（本例 age819 进 Attacking，age820 吃拍）。所以首次走到梯子格的僵尸必然是 `Phase==Attacking`。
- 官方 R105 探针的旧用例 **“ordinary Z_01 climbs placed ladder instead of eating WALL_NUT”**（fresh `runs\w5m3r5mech_800\run.log:484-489`；Z_22 已把梯放好在 (2,0)，再 spawn Z_01 x=330）正是该路径；它未 pin RNG，所以 70/0 全绿也漏过这次回归。

**本席动态复现（仓外 Core scratch，seed 0x5A21，未改主仓；scratch log `:2-7`）**
- 场景：`LadderHost : NullActorHost` 覆写 `HasLadderAt`（从第 0 tick 起 col=2,row=0 返回 true）与 `TryGetPlantTarget(Chew)`；`Terrain=Roof`；spawn `P_04` WALL_NUT(x=200,row0) + `Z_01`(x=330,row0)，真实 `ActorSimulation.Step`。
- `:3` 起始：`wallX=200 col=2 ladderAtCell=True zX=330.00 speed=0.23640 anim=anim_walk2 age=0`。
- `:4` t+472（age473，Walking）`rngDrawsThisStep=2 cues=1` 是 groan 事件（phase 仍 Walking，x 还在前进），**不是**梯子切换；提醒不要误读。
- `:5` **age819：`phase=Attacking ... x=230.70 speed=0.23640 anim=anim_walk2 eatTime=0.009 ... rngDrawsThisStep=0 cues=0 wallHP=4000`** —— 刚进 Attacking，还没吃一拍；
- `:6` **age820（820%4==0）：`phase=Walking climb=True useCol=2 ... speed=0.31212 anim=anim_walk2 ... rngDrawsThisStep=2 cues=0 wallHP=4000`**。同一 tick 没有伤害、没有 cue，唯一的 2 个 raw draw 就是 `NextFloatRange(.14)` + `NextBelow(2)`；speed 被重掷（.23640→.31212，仍在 .23..37）且走了 Rand(2) 重选（本例两次都选中 anim_walk2）。
- 源应：age819 不是吃拍（819%4=3）只是走路；age820 吃拍 `EatPlant`→梯子分支→`StopEating()` 因 `mIsEating==false` 立即 return → 设 `HEIGHT_UP_LADDER/mUseLadderCol=2`，**0 个 StartWalkAnim draw、Speed/WalkAnimation 不变**；`UpdateClimbingLadder` 不抽 RNG。

**影响与可达性**：每次“普通 Z01（5-3 allowed）走到一个已有梯子的 ladderTarget 格（Z22 把梯放在 WALL_NUT/TALL_NUT/PUMPKIN）都会永久多消耗 2 个共享 MT19937 draw，并重掷 Speed + walk 变体。后续波次、黄油 1/4、groan、Foley pitch、随机选择全部与同 seed 原版错位。该路径 5-3 首通自然可达（官方探针自己就 spawn 普通 Z_01 走已放好的梯；且无任何额外条件）。G2/G7 产品级 FAIL。
**修复方向（给制作者）**：不要把 `Phase==Attacking` 等同于 `mIsEating`。按源在吃拍 `EatPlant` 真正通过梯子检查后才 `StartEating`：可在 Walking 的 target 取得/frame event 处先查 `HasLadderAt`（有梯则直接开始爬、不进 Attacking、不调用 StartWalkAnim）；或引入/保留独立的 mIsEating 状态（只有曾无梯进入吃相才算）。保留 R109 已成立的“已在吃→梯子后来”2-draw 路径。补 Core pin：走入已有梯子格 → **0 个 StartWalkAnim draw、Speed 不变**；以及“已吃 ≥1 拍后梯子出现 → 恰 2 draw”。

### 2.2 M3-R5-MECH-02（高，G2 / G7）— HeadDropped 早退门缺失：断头仍在吃的 Z_01 会被梯子打断、多抽 2 draw 并爬梯

**原版（源）**
- `Zombie::CheckIfPreyCaught` 的早退列表含 `!mHasHead`（`Zombie.cpp:6862`），在吃拍取模 `:6871-6874`、`FindPlantTarget` `:6885`、`EatPlant` `:6888` **之前**。所以断头僵尸根本到不了 `EatPlant` 的梯子分支 `:7044-7055`：不会 `StopEating()`、不会 `StartWalkAnim(20)`、不会 `HEIGHT_UP_LADDER/mUseLadderCol`、不会爬梯；仍保持 `mIsEating=true` 原地（直到 `UpdatePlaying` 的 !mHasHead bleed 将其杀死）。

**项目（HEAD d735358）**
- `WalkerComponent.cs:313-320`：eat beat 上先 `TryStopForLadder(actor, food, context.Host)`；`:325-329` 才 `if (actor.HeadDropped) { AdvanceEatReanim(actor); return; }`。`LadderClimbRules.TryStopForLadder`（`LadderComponent.cs:32-54`）只排除 `!IsZombie` 和 Digger，不检查 HeadDropped。
- 断头时 `ApplyDamage` 阈值只置 `HeadDropped=true`（`ActorInstance.cs:1115-1121`），`Phase` 保持 Attacking（项目自述“headless zombie keeps playing the eating loop until bleed roll”）。R109 新增的 `onEatBeat` + `wasEating` 使该状态在 eat beat 命中有梯的格：`StartWalkAnim(20)`（普通分支：`PickRandomSpeed` + `Rand(2)` = 2 draws）→ `Phase=Walking` → `BeginClimb`（`LadderComponent.cs:43-52`）。
- 这个早退顺序在 R106–R108 的每 tick 检查中就已存在；R109 把它搬成吃拍检查时仍留在 `HeadDropped` 之前，且新加的 `StartWalkAnim(20)` 让这个状态**新增 2 个 RNG draw**。本轮新测出，属于当前 HEAD 的机制 FAIL。

**本席动态复现（仓外 Core scratch，seed 0x5A22；scratch log `:8-21`）**
- 场景：Roof，`P_04` WALL_NUT(x=200,row0)，`Z_01`(x=330,row0)，先真实 Step 到 Attacking（age787；`:9` `health=270 body=270`）。
- `:10` 对 Z_01 `ActorSimulation.ApplyDamage(z, 200, DamageKind.Normal, host)`：`headDropped=True phase=Attacking alive=True health=70 body=70 speed=0.24901`（Z01 270→70 < 1/3，正常断头阈值）；未死。
- `:12-19` 无梯 8 tick baseline：每 tick `draws=1`（只有 headless bleed 的 `NextBelow(5)`），一直 `phase=Attacking head=True`；`body` 70→68（单次 bleed 1 伤），证明仍存活且仍 Attacking。
- `:20-21` 打开 host `HasLadderAt(col=2,row0)` 后再 Step 一 tick（age796，796%4==0）：**`phase=Walking climb=True useCol=2 alt=0.00 x=229.90 head=True body=68 speed=0.36615 anim=anim_walk2 hardCut=False draws=3`**。3 draws = 1 个 headless bleed + 2 个 `StartWalkAnim(20)` draw；speed .24901→.36615，anim_walk→anim_walk2，并离开吃相开始爬梯。源应：仍 Attacking/原地、不爬梯；该 tick 最多只有 1 个 bleed draw。

**可达性**：5-3 allowed=`ZOMBIE,CONEHEAD_ZOMBIE,LADDER_ZOMBIE`；WALL_NUT/TALL_NUT/PUMPKIN 都在 5-3 卡池且 ladderTarget。普通 Z_01 在吃 WALL_NUT 时被任何 200 伤害打到 BodyHealth 70 就断头（这是全关常规伤害阈值，非测试专用状态）。Z22 从 x=330 起放置完成需 **274 tick（含 50t placing）**（fresh 官方 `runs\w5m3r5mech_800\run.log:478`）；断头后约每次 `Rand(5)==0` 才掉 1 血，70 血平均约 **350 tick** 存活窗口，放置窗口（其中 placing 50t）足够落在断头早/中期——两条件可由 5-3 现有出怪自然叠加，非 require 特殊脚本。本席用 host 开关模拟“梯子出现”的精确条件（同 review4 的做法），没有使用任何 5-3 之外 actor / 只读反射改判。
**修复方向（给制作者）**：按源 `CheckIfPreyCaught` 早退门排序，把 `HeadDropped` 的早退（以及其余已建模的源早退条件：`Falling`/Flying 等，若可达）放在 `TryStopForLadder` 之前，或让 `TryStopForLadder` 显式 `if (actor.HeadDropped) return false;`。补 Core pin：断头 Attacking + 有梯 → 不 climb、Phase 保持 Attacking、下一 tick 只消耗 headless bleed 的 1 draw，无 `NextFloatRange(.14)`/`NextBelow(2)`。

## 3. R109 声称修复的复核（本轮 fresh 通过 / 静态对源成立）

- **R109 M3-R4-MECH-01 目标路径（已经在吃，梯子后来）— 成立**：fresh 官方 800/1280 `run.log:574`（同值）`noLadderYet=True ... triggerAge=908 ... speed=0.30850044->0.2502585 walkAnim=anim_walk actualClip=anim_walk hardCut=False activeBlend=True blendCounter=20`；`triggerAge=908 %4==0`，此前 `noLadderYet=True`。本席独立 control scratch（seed 0x5A23，`:22-26`）：先无梯吃 40 tick 到 age673（wallHP=4000 未减血?——见下注）`speed=0.30589 anim=anim_walk2`，开梯后 age674/675 仍 Attacking 0 draw，**age676（%4==0）切 Walking/climb=True/useCol2，speed 0.30589→0.25731，anim_walk2→anim_walk，draws=2，hardCut=False，wallHP=4000**。与源 StopEating→StartWalkAnim(20)（1 speed + 1 Rand2）一致。
  - 注：control 的 `wallHP=4000` 是因为 host 的 `DamageRequest` 只记录不改 `Health`（`NullActorHost` 的 request 记录语义），不代表没吃；`eatTime .369` 且已到 Attacking age673，是真实吃拍状态。
- **R109 carrying StopEating blend20 — 成立**：fresh 官方 `run.log:564`（双窗同）`eatingClip=anim_laddereat goneTicks=1 phase=Walking carrying=True hardCut=False walkAnim=anim_ladderwalk actualClip=anim_ladderwalk activeBlend=True blendCounter=20`（真实 `Body.HasActiveBlend=true/MaxBlendCounter=20`）。R109 新增 `blendTicks` 参数只被 StopEating 路径传 20；默认调用仍 0（`StartWalkAnim` `WalkerComponent.cs:870-907`，carrying 分支 `WalkHardCutPending = blendTicks <= 0`）。Core `W5M3R109Tests` 2 facts 在 1972/0 中通过。
- **R109 eat-beat cadence — 成立（对已在吃路径）**：`WalkerComponent.cs:316-320` 的 `onEatBeat = eatAge>0 && eatAge%eatPeriod==0` 与 bite `:342-358` 同拍同 period（chilled 8 / warm 4）；triggerAge 908 为 4 的倍数。R109 之前的“每 tick 提前”已消失。
- **R108 及更早修复未回归**：fresh 官方 R105 70/70 全过（含 carry 吃完 1 draw、Z22 出生 4-draw、DrawButter、KERNEL/BUTTER 命中/落地音效、ladder 放梯 cue/层/盾/清梯等）；R93 136/136 ×2、R49 144/144 ×2、Core 1972/0。本席未另开新探针重证每条。
- **音频复核（不改写为听感 PASS）**：fresh 800 `run.log:254-256`：KERNEL hit 仅 `[kernel_splat]`、BUTTER hit `[butter]`、ground KERNEL `[kernel_splat]`/BUTTER `[butter]`、矩阵 `Bcone=[butter,plastichit]`、`Bpail=[butter,shield_hit]`、KERNEL 全抑制 helmet+splat；`:479` 放梯完成 `newCues=[ladder_zombie]`；`:564` blend20 preceding clip `anim_laddereat`。3 个 R108 ogg 的 SHA256 本席 Get-FileHash 复核与 R108 报告一致（`butter` `F55D9F...60051D`，`kernelpult` `1C555F...D02AD`，`kernelpult2` `4F152B...D4FC8B`）；`ladder_zombie.ogg` 9636B SHA256 `F76F109142D084139BCEC99773DCC1241FAEC46ED0D33F21E52620422F737991` 与 `work\pvz_research\asset-pipeline\en\sounds\ladder_zombie.ogg` 字节相等（Get-FileHash）。没有运行/新增任何音频回归代码；全部 runner `--mute`，只听 CueLog。

## 4. OBS（不计产品 FAIL；前轮已记或非首通路径）

1. **M3-R4-MECH-02 磁力×Z22**：按 lead 裁定与 `WORLD5_SCOPE.md` §8.12 继续 defer 到 W5-M4 前，本轮未修、未计 FAIL、不算 PASS；没有发现 5-3 白天自然可达的新磁力路径（5-3 pool 的 P_32 `nocturnal` 在屋顶白天睡眠；COFFEE_BEAN 不在 5-3 pool，只是 5-3 奖励）。`src\Actors\World4Magnet.cs`/host `MagnetLadders` 等本轮未改。
2. **R109 报告“走过已有梯子路径不重抽 RNG”的注释/说明与代码不符**，已在 M3-R5-MECH-01 计；`LadderComponent.cs:26-31` 的 XML 注释也只写了“eat beat”，没有源 `!mHasHead` 早退门（M3-R5-MECH-02）。
3. **R109 探针盲区**：`R105W5M3Probe.cs` 新增 R109 两个场景只测“已在吃→梯子后来”，旧普通 Z_01 梯子场景不断言 RNG；建议补上述两条 Core pin 与真窗（至少 800）对 speed/walk/draws 断言。
4. **本席未做**：听感/录波（全部 `--mute`，仅 CueLog/源码/资产）；全 20 波自然通关；1280 视觉像素（归 visual 席）；validate/golden/selftest/capability（本席未跑，不写成 PASS）；finished-adventure replay（deferred）。
5. **未重扫范围**：4-1 之前、W4 旧全量未重扫；磁力×Ladder 之外 W4 互动（Torchwood/冰消等）未重开。

## 5. 本轮方法与边界（换的新角度）

- **不复用作者/前轮数字**：从 HEAD d735358 重新 `dotnet build PVZGodotZP.sln -c Debug`（官方 runner 内）→ fresh R105 双窗 / R93 双窗 / R49 双窗 / Core / gates。
- **新角度 ①（本轮首测）**：把“梯子已在格中”与“梯子后来出现”区分，动态走 **走入已有梯子格** 的未吃僵尸路径（host `HasLadderAt` 从 tick0 为 true）→ 逐 tick 量共享 RNG → 抓出 R109 的 `wasEating = Phase==Attacking` 过度匹配。此前 R1–R4 都只看过“已在吃→梯子后来”（R4 新增）和“先有梯→spawn”（不 pin RNG）。
- **新角度 ②（本轮首测）**：动态把 `Z_01` 吃到 Attacking 并打 200 normal 断头（Body 270→70），先量无梯 baseline 的 headless-bleed RNG，再开梯量下一 tick → 抓出 ladder check 越过源 `!mHasHead` 早退门。
- **新角度 ③**：独立 control 复验 R109 目标路径（已在吃，无梯 40 tick → 开梯）恰在下一吃拍 2 draws + speed/动画变；确认不是假修。
- 已读：`docs\FIDELITY_GATES.md` 全文；`WORLD5_SCOPE.md` §8.12（本轮 diff 新增行）与首通/defer 段；`W5_M3_R105.md`、`R106.md`、`R107.md`、`R108.md`、`R109.md` 全文；`INDEPENDENT_W5_M3_REVIEW4_MECH_R141.md` 全文；`W5_M2_REVIEW15-17` 结论（前轮）；`src\Actors\WalkerComponent.cs`（Attacking/Walking/StartWalkAnim/RollStopEatingForDeath/OnSpawn 相关段）、`LadderComponent.cs`（全）、`ActorInstance.cs`（head 阈值 1115-1121）、`ActorSimulation.cs`（TryHeadlessBleed 1532-1549）、`IActorHost.cs`（NullActorHost）；源 `Lawn\Zombie.cpp`（6754-6822, 6824-6902, 7033-7132, 4380-4445, 1712-1735, 4938-4975）及 R109 diff。
- **未重扫**：4-1 之前 / W4 旧全量 / W5 finished replay；不重跑作者已跑过的历史测试替代本轮证据。

## 6. 复现 / 证据索引

```powershell
# 项目根 D:\all\项目\PVZGodotZP；以下 work/... 相对 D:\all\项目\DSH工作区
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r5mech_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r5mech_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5m3r5mech_m2_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5m3r5mech_m2_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5m3r5mech_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5m3r5mech_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo
# 新 FAIL 的仓外 Core scratch（不写主仓，HEAD d735358 的 src\Core,Data,Actors,Simulation + Level\LevelSceneRoute.cs 副本）
dotnet run --project work\w5-m3-review5-mech-r141\scratchcore\W5Review5Probe.csproj -c Debug --nologo
pwsh -NoProfile -File tools\fidelity\CoordinateGate.ps1
pwsh -NoProfile -File tools\fidelity\LevelIdGate.ps1
```

- fresh 官方日志：`runs\w5m3r5mech_800\run.log`、`runs\w5m3r5mech_1280\run.log`、`runs\w5m3r5mech_m2_800\run.log`、`runs\w5m3r5mech_m2_1280\run.log`、`runs\w5m3r5mech_m1_800\run.log`、`runs\w5m3r5mech_m1_1280\run.log`（SHA256 见 §1）；Core `work\w5m3r5mech_core.out`。
- 新 FAIL scratch：`work\w5-m3-review5-mech-r141\scratchcore\Program.cs`（自写，仓外）与 `work\w5-m3-review5-mech-r141\scratch-probe-run.log`（26 行，3147 B，SHA256 `8EA0184E676C05AAF937EEFA10BA84E0F7BB592BBD2A62D454D9AAA95DA86B4B`）。该 scratch 只复制主仓 `src\Core,Data,Actors,Simulation` 与 `src\Level\LevelSceneRoute.cs` 到仓外（HEAD 副本；robocopy 排除 bin/obj），未改主仓任何 production/test 文件。
- 新 FAIL-01 关键行：scratch log `:2-7`（`:5 age819 Attacking eatTime .009 draws=0`；`:6 age820 climb=True speed .23640→.31212 draws=2 cues=0 wallHP=4000`）；代码 `src\Actors\WalkerComponent.cs:316-320,503-520,872,902`、`src\Actors\LadderComponent.cs:37-47`；源 `Zombie.cpp:6866-6891,7044-7057,6800-6813,6722-6727,6779,4404-4433`；官方探针旧路径 `runs\w5m3r5mech_800\run.log:484-489`；fresh R109 目标控 `runs\…\run.log:574` + scratch `:22-26`。
- 新 FAIL-02 关键行：scratch log `:8-21`（`:10 HeadDropped=True body=70 仍 Attacking`；`:12-19` 无梯每 tick draws=1；`:21 age796 climb=True speed .24901→.36615 anim anim_walk→anim_walk2 draws=3`）；代码 `src\Actors\WalkerComponent.cs:313-329`、`src\Actors\LadderComponent.cs:32-54`、`src\Actors\ActorInstance.cs:1115-1121`、`src\Actors\ActorSimulation.cs:1532-1549`；源 `Zombie.cpp:6824-6864`（6862 !mHasHead）、`6871-6889`、`7044-7055`；Z22 274t 官方 `runs\w5m3r5mech_800\run.log:478`；5-3 allowed/pool 官方 `run.log:18`。
- 音频/其它本轮复核行：`runs\w5m3r5mech_800\run.log:254-256,479,564,574`；`run.log:580` SUMMARY。

## 7. 最终判定

**FAIL — W5-M3 第五轮机制 / 音频席，HEAD d735358，首通范围：新 FAIL = 2（M3-R5-MECH-01、M3-R5-MECH-02）。** 官方双窗 R105 70/0、R93 136/0 ×2、R49 144/0 ×2（digest `9C054AD5209480E2` len1068 未变）、Core 1972/0、gates PASS 均成立；R109 的“已在吃→梯子后来”2-draw + speed/walk 重掷 + blend20、“carrying StopEating blend20” 在 fresh 官方日志与独立 scratch 中成立，KERNEL/BUTTER/ladder 音频 Cue 与资产哈希未回归。但 R109 的 `wasEating = Phase == Attacking` 把“第一次走入已有梯子格”的未吃僵尸误当成 eating：多 2 个共享 RNG draw + 重掷 speed/walk（官方旧普通 Z_01 用例路径，5-3 首通自然可达）；且 eat beat 的 ladder check 位于 `HeadDropped` 早退之前：断头仍在吃的 Z_01 被梯子打断、多 2 draw 并爬梯（5-3 allowed Z01 + WALL_NUT + Z22 自然可达）。磁力×Z22 按 lead/SCOPE§8.12 defer、未计 FAIL、未声称已修。按 FIDELITY_GATES §4 打回修复并重跑全部三遍独立验证。本席未改 production/test、未 commit；仓内只新增本文件。
