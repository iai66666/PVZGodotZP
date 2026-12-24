# W5 M1 第十一轮独立验证 — 机制 / 音频（R141）

> 独立只读验证代理：`w5-review11-mech`（第十一轮 fresh；未参与 R49–R69 制作，也未参与前十轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review11`。
> 项目 `D:\all\项目\PVZGodotZP`；HEAD=`945dea84ad2a5593192296265aa3c8343a4dabe8`（945dea8，R69）。开工 `git status --short` 为空；期间另一席新增未跟踪 `docs/INDEPENDENT_W5_M1_REVIEW11_DATA_R141.md`（非本席）。本席不改 production/test、不 commit，仓库内只新增本报告。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。
> 已读：FIDELITY_GATES、USER_BUG_LEDGER（重点 §1/§6 V0–V9）、WORLD5_SCOPE、W5_M1_R49/R50/R52/R54/R56/R58/R60/R62/R64/R66/R69，前十轮各 REVIEW 的结论/FAIL/复核项；R69 生产/探针/Core 原始 diff。
> 环境：Windows 真窗、`--mute`、隔离 APPDATA/profile、seed=20261213、en、800×600 与 1280×720 `-Wide`（可见 1066×600）、无 HD、非全屏。scratch 与日志全在仓库外：`work\w5-review11-mech-r141`、`runs\w5rev11mech_*`。

## 0. 结论（先给 lead）

**FAIL（第十一轮机制 / 音频席）— 3 个新 FAIL。** R69 的 `UpdateAbilities` gate 在“普通能力、植物先 tick”的主路径成立（本席另有独立实窗 PASS，见 §3）；但 R69 对 REVIEW10-MECH-02 的 Chomper/PotatoMine Bungee 列特判 **在真实卡种植物上没有闭环**；gate 还新引入两个源时序偏差（DOINGSPECIAL 的 pre-gate 倒计时被吞、tick 顺序依赖）。

| 编号 | 严重度 | 结果 | 摘要 |
| --- | --- | --- | --- |
| **REVIEW11-MECH-01** | 高（G5；REVIEW10-MECH-02 未关闭） | **FAIL（双窗逐字）** | R69 helper 用 `plant.Column` 判 Bungee 列，但真实卡种路径 `ActorSceneBridge.cs:350` 永远 `column: 0`，`ActorInstance.Column` 从未按 X 回填（本项目自己的 `SquashComponent.cs:167-169` 注释已写明不传播）。真 5-1 卡种 Chomper (1,2) X=120：`Column=0`；Z_21 targetCol=1 → query **True**，1 Step 后 Chomper State 0→1、TargetHandle=Bungee（**照旧错咬**）；targetCol=0 → query **False**（反向过跳）。卡种 Potato Mine (1,3) 自然武装 1606t、State=2：targetCol=1 query **False**（同列不炸）；x=40/targetCol=0 相邻 query **True**（相邻误触发）。作者 R49 探针 `:816,:840` 与 Core 测试 `:365-366` 都手动设 `Column=1`，掩盖了它。 |
| **REVIEW11-MECH-02** | 中（G2/G5；被 Bungee 抓的 Blover） | **FAIL（双窗逐字）** | 源 `Plant.cpp:2519-2527` 的 `mState==DOINGSPECIAL → mDisappearCountdown-- → <0 Die()` 位于 `:2542-2543` 的 `OnBungeeState` gate **之前**；R69 把整段 `component.Tick` 都跳过，连 `BloverComponent.cs:51-61` 的 DOINGSPECIAL 倒计时也冻结。真 5-1：卡种 BLOVER (1,1) 50t 自然进 DOINGSPECIAL（cd=200），AtBottom Z_21 在 150t 后抓它，抓取当刻 cd=50；之后 +1/+20/+60/+90/+130t 全为 **50**；源模型应在 +51t Die；项目活到 **+138t**（bPhase=8、alt=600、BungeeDie）才死。 |
| **REVIEW11-MECH-03** | 中低（1 个 100Hz tick；R69 gate 序依赖） | **FAIL（双窗逐字）** | 源 `Board.cpp:4981-4995` 固定**所有 plants 先于所有 zombies** 更新；项目 `ActorSceneBridge.cs:518` 按 `_actors` 插入序 tick。Bungee 已存在（idx25）而玩家随后在其目标格卡种 Cabbage（idx26）时，Bungee 先 tick 置 `OnBungeeState=1`，R69 gate 就吞掉 Cabbage 抓取当 tick 的能力：`AttackCooldown` 留在 **10**（源应 10→9；对照 E0：plant idx25 先于 Bungee idx26 时得 9）。 |

**R69 原两项复验**：REVIEW10-MECH-01 的普通 UpdateAbilities 停止主路径 **PASS**（独立新角度：真 P_05 埋地 arm 计时、CherryBomb fuse、释放恢复都成立；作者 R49 Cabbage 也 97/0）；REVIEW10-MECH-02 **仍未关闭**（= REVIEW11-MECH-01，仅 col0 碰巧对，col1–4 仍错并反向）。本轮未发现独立的新音频顺序 FAIL；R69 diff 不含 cue/music 改动，全部实跑为 `--mute`，未做扬声器/波形。

## 1. 本轮 fresh 实测（本席自己跑）

| 检查 | 本轮实测 | 证据 |
| --- | --- | --- |
| 主仓 build + 作者 `R49W5M1Probe` 800×600 | exit0；**97 pass / 0 fail**；VALUES pass=86 fail=0；digest `9C054AD5209480E2` len=1068；R69 三条新断言均 PASS | `runs\w5rev11mech_r49_800\run.log:286,313,318,510,511,694` |
| 同探针 1280×720 `-Wide -NoBuild` | exit0；**97 pass / 0 fail**；同 VALUES 字段/同 digest；visible=1066×600 window=(1280,720) | `runs\w5rev11mech_r49_1280\run.log` |
| Core tests `--no-build` | exit0，**1931 passed / 0 failed**（含 R69 手动 Column=1 的两个新测试） | `work\w5-review11-mech-r141\core.log` |
| 静态门禁 | `CoordinateGate` PASS 202 files；`LevelIdGate` PASS 183 files | 本会话命令输出（随后 `git status` 只有他席 DATA 文档） |
| **本席独立 scratch** `W5Review11MechProbe` 800×600 | exit1（预期 finding gate）；**22 pass / 6 fail**；39 条 R11M 行（含 SUMMARY） | `runs\w5rev11mech_scratch800c\run.log`；`SUMMARY :995` |
| 同独立探针 1280×720 `-Wide -NoBuild` | exit1；**22 pass / 6 fail**；39 条 R11M；两窗 38 条非 SUMMARY R11M 行**逐字相同（Compare-Object = 0）** | `runs\w5rev11mech_scratch1280c\run.log` |

6 条 FAIL = B1、B1b、C1、C1b（全部 REVIEW11-MECH-01）+ D（REVIEW11-MECH-02）+ E1（REVIEW11-MECH-03）。其余为正向观察/对照 PASS：A1–A6、B0/B0c/B2、C0、D0/D1、E00/E0/E10。

scratch 来源：`work\w5-review11-mech-r141\scratchproj`（从上一轮 scratch 复制后，用主仓 HEAD 的 `src` 整体覆盖；`ActorSimulation.cs` SHA-256 前后 12 位 `C2858B2F977D`，与 HEAD 同）。仅 scratch 的 `src\Dev\W5Review11MechProbe.cs/.tscn` 是新写的（约 22KB），**主仓未加探针**。runner：`work\r142-review11-mech-scratch.ps1` 只把 `$project` 指到本轮 scratch，隔离口径与 lead 的 `work\r142-chooser-rerun.ps1` 相同。

## 2. 新 FAIL 逐条（原版证据 → 项目 → 复现）

### 2.1 REVIEW11-MECH-01（高）：R69 列特判拿到的 `plant.Column` 在真实卡种路径恒为 0

**原版**（`PvZ\Lawn\Plant.cpp`）：
- `:4839-4841`（Chomper 分支，在 EffectedByDamage 之后的 zombie 循环内）：
  `if (aZombie->mZombiePhase == PHASE_POGO_BOUNCING || (aZombie->mZombieType == ZOMBIE_BUNGEE && aZombie->mTargetCol == mPlantCol)) continue;`
- `:4864-4867`（Potato Mine 分支）：`if (aZombie->mZombieType == ZOMBIE_BUNGEE && aZombie->mTargetCol != mPlantCol) continue;`
→ 比较量是 **`mPlantCol`：植物实际所在列**。

**项目**（HEAD 945dea8）：
- `src\Actors\World4Pogo.cs:102-105`：`PotatoMineSkipsTarget ... (zombie.IsBungeeZombie && zombie.BungeeTargetCol != plant.Column)`；`:111-114`：`ChomperSkipsTarget ... (zombie.IsBungeeZombie && zombie.BungeeTargetCol == plant.Column)`。逻辑形式与源一致，**但 `plant.Column` 不是 mPlantCol**。
- `src\Level\ActorSceneBridge.cs:343-350`：`Actor.Spawn(..., column: 0, ...)` 写死；卡种调用 `src\Level\LevelRuntime.Battle.cs:603-604` 的 `new ActorSpawnRequest(...)` 没有列字段，走同一个 Spawn；`ActorInstance.cs:569-578 Initialize(..., column, ...)` 把它存进 `Column`（`:22`）。全 `src\Actors` 没有任何按 X 回填 `.Column` 的语句；`src\Actors\SquashComponent.cs:167-169` 的注释直接写明：“ActorInstance.Column is not propagated by the legacy plant spawn path”。
- 作者为何没发现：`src\Dev\R49W5M1Probe.cs:816` `r69Chomp.Column = 1;`、`:840` `r69Mine.Column = 1; ...`；`tests\PVZGodotZP.Core.Tests\FreezeIceR118Tests.cs:365-366` `chomper.Column = 1; ... mine.Column = 1;` —— 两处都把假输入补齐后才断言。作者 R49 双窗 97/0 与本席复跑一致，**不反证真实卡种路径**。

**真 5-1 实跑（独立探针，真实 5-1 LevelScene / 真 card `TryPlantSelected`，未手改 `Column`；800 与 1280 同行同值）**：
- Scene B（log `:335-336`）：真 P_07 Chomper 种在预置盆 (1,2)，`X=120`；`B0c` 观察 `Column=0`、`PixelToGridX((int)X)=1`。真 Z_21 置 AtBottom、row2、x=120、`BungeeTargetCol=1`（真实同列、body 与攻击矩形重叠 10）：`TryGetZombieTargetInAttackRect(chomp, X+80, X+120, 0, 60)` → **True，target=74**；一次 `rt.Step()` 后 Chomper `State=1`(StateBiting)、`TargetHandle=74`（=该 Bungee），Bungee 仍 AtBottom/450hp。源在 `:4839-4841` 应 `continue` → query=false、READY。
- 反向（`:336`）：同一真 Z_21 把 `BungeeTargetCol` 改为 0（不是 Chomper 的真实列 1）。`TryGetZombieTargetInAttackRect` → **False**（项目过跳）。源只对 `== mPlantCol` 跳，targetCol=0 应仍可候选（此几何下重叠 10 满足）。
- Scene C（log `:497-498`）：真 P_05 种在预置盆 (1,3) X=120，走真实 1606 个 `rt.Step()` 至 `State=2` ARMED。真 Z_21 row3 x=120 AtBottom `BungeeTargetCol=1`（真实同列）：`TryGetZombieTargetInRange(mine, X, X+55, 30)` → **False，target=0**；Step 后 mine 仍 alive/State=2、Bungee 450/450 alive、**不引爆**。源 `:4864-4867` 只在 `targetCol != mPlantCol` 跳，同列应被选中并引爆（`ProximityMineComponent.cs:161-167` 会 Explode）。
- 反向（`:498`）：把该 Bungee 改到 x=40、`BungeeTargetCol=0`（相邻左列，仍重叠 10）、`TryGetZombieTargetInRange` → **True，target=110**。源 `targetCol0 != mPlantCol1` 应 skip；项目因 `plant.Column=0` 的 `!=` 为假而放行（相邻误触发卷土重来）。
- 对照 B2（`:pass`）：Chomper (1,2) 对 row2 x=200、targetCol=2 的 Bungee，源/项目都接受，query=True 并咬——这组不是区分点。

**裁定**：REVIEW10-MECH-02 **未关闭**。当前代码的真实行为是“把每株植物的列当成 0”：col0 碰巧正确；col1–4（5-1 预置盆 0..4 中的 80% 格子）两个方向都错——Chomper 仍会咬 targeting 自己列的 Bungee，而且还会跳过 targeting col0 的 Bungee；Potato Mine 会无视 targeting 自己列的 Bungee，却会被 targeting col0 的相邻 Bungee 触爆。修法必须取**实际种植列**（从 `actor.X` 用 `BoardGeometry.PixelToGridX((int)MathF.Floor(X))` 之类的既有列函数推导，或在 Spawn 传播 `Column`），不能用这个恒 0 字段。

### 2.2 REVIEW11-MECH-02（中）：R69 gate 吞掉源 gate 之前的 `DOINGSPECIAL` disappear 倒计时（BLOVER 可达）

**原版**（`PvZ\Lawn\Plant.cpp`）：
- `:2519-2527`：`if (mState == STATE_DOINGSPECIAL || mSquished) { mDisappearCountdown--; if (mDisappearCountdown < 0) { Die(); return; } }`
- `:2529-2540` 的 `mWakeUpCounter` 递减也在同一位置。
- **之后**才是 `:2542-2543`：`if (mIsAsleep || mSquished || mOnBungeeState != NOT_ON_BUNGEE) return;`（`UpdateShooting/mStateCountdown--/UpdateX/UpdateShooter/mDoSpecialCountdown` 在这之后）。
→ 植物被 Bungee 抓/举时，源仍每 tick 递减 DOINGSPECIAL 的 `mDisappearCountdown`（`PlantInitialize :136` 设 200；Blover 的 `mDoSpecialCountdown=50` 在 `:202-218`，`Plant::DoSpecial :4300-4307` 置 `mState=DOINGSPECIAL`）。Blover 的 `UpdateBlover :1613-1621` 不结束它，只有这个 pre-gate 倒计时到 <0 才 `Die()`。

**项目**（HEAD）：
- `src\Actors\ActorSimulation.cs:318`：`var plantAbilitiesSkipped = actor.IsPlant && actor.OnBungeeState != 0;`，`:319-326` 跳过全部 PreTick，`:334-338` 跳过全部 `component.Tick`。
- `src\Actors\World4BloverBalloon.cs:51-61` 本来实现了源 `:2519-2527` 的 DOINGSPECIAL 倒计时（`actor.SquishDisappearCountdown--; ... <0 RequestRemove/Died`）；`:64-68` 才是 gate 之后的 mDoSpecialCountdown→DoSpecial。R69 把整个 Tick 跳过 → 该倒计时在 `OnBungeeState!=0` 期间不再走。

**真 5-1 实跑（Scene D，log `runs\w5rev11mech_scratch800c\run.log:659-661`，1280 同行同值）**：
- D0/D1 pass：真卡 P_28 Blover 种 (1,1) X=120，`State=0 StateTimer=50 SquishDisappearCountdown=200`；50 个 `rt.Step()` 后 `State=2`(DOINGSPECIAL)、`StateTimer=0`、cd=200（自然，无手改）。
- 真 Z_21 row1 x=120，`MakeAtBottom(targetCol=1, StateTimer=150)`（只缩短 AtBottom 等待；Bungee 的 300t 落底等待/抓取都是既有真实状态机）。150 个 Step 后 `OnBungeeState=1`、`BungeePhase=7`(Grabbing)、`BungeeTargetPlantHandle=145`=Blover，**抓取当刻 cd=50**（`OBS D :659`）。
- 之后逐 tick：`+1=50, +20=50, +60=50, +90=50, +130=50`；**+51 仍 alive**（`aliveAtSourceDeath=True`）；直到 **+138** Blover 才 dead，同时 `bAlive=False bPhase=8(Rising) bAlt=600`（BungeeDie，`OBS D2 :660`）。
- **源模型**：抓取当刻 cd=50（抓取 tick 已由 plant-first 扣过一次）；此后每个 plant update 继续 `mDisappearCountdown--`：+1→49，…，+50→0，**+51→−1 → Die()**。项目在 +51 时 plant 仍 alive 且 cd 一直 50，直到 BungeeDie 的 `CleanupOnDeath` 才死。源在 +51 尚处于 Grabbing（63t 才 LiftTarget），Plant 已 Die/移除 → 源 `BungeeLiftTarget` 将找不到目标（不会给死植物置 `RISING_WITH_BUNGEE`、不会 `floop`）；项目在 ~+63 过举、+138 才因 BungeeDie 死。

**可达性与“新”**：5-1 chooser 池 33 张含 BLOVER（本席 5-1 实跑 BattleCards 也列出它）；5-1 allowed 含 Z_21（BUNGEE）。Blover 在 5-1 白天可工作、DoSpecial 后 `NotOnGround()`（Plant.cpp:2880-2889）仍为 false，Bungee `BungeeStealTarget` 的 target 排除只有 COBCANNON/GRAVEBUSTER，故可被在 AtBottom 剩余时间窗内抓走（真 5-1 只需 Bungee 落底后 300t 等待期内往其目标盆种下 Blover；`:1357-1363` + `:1332-1338` 原版）。**R69 之前** Blover 的 Tick 每 tick 都跑，该倒计时在抓取期间仍递减（与源一致）；R69 之后才被冻结，属 R69 新引入的回归。

**同一根因的未单独列 FAIL 的面（修时须一并想清，不另计数）**：源 pre-gate 还包含 `mWakeUpCounter`（`:2529-2540`，Coffee Bean；5-1 池无 COFFEE_BEAN，5-4 才有）；Doom/Ice-shroom 在 5-1 白天是睡眠态不会进 DOINGSPECIAL。不能简单把 gate 回滚（会回退 MECH-01 的正确主路径），应把“源 2542 之前仍执行的两段”留在 skip 之外。

### 2.3 REVIEW11-MECH-03（中低，1 个 100Hz tick）：R69 gate 对 `_actors` 插入序敏感，源固定 plants 先于 zombies

**原版**（`PvZ\Lawn\Board.cpp:4981-4995` `Board::UpdateGameObjects`）：
- 先 `for (Plant* aPlant : mPlants) { if (aPlant->mDead) continue; aPlant->Update(); }`
- 然后 `for (Zombie* aZombie : mZombies) { ... aZombie->Update(); }`（再才是 Projectile/Coin/LawnMower…）。
→ 不管谁先生成，**所有 plant 的 UpdateAbilities 都在本 tick 的 `BungeeStealTarget`（Zombie::Update → UpdateZombieBungee `:1357-1363`，`:1234-1250` 置 `OnBungeeState=GETTING_GRABBED`）之前**。抓取当 tick 植物还会正常 tick 一次，下一 tick 才看到 gate。

**项目**（HEAD）：
- `src\Level\ActorSceneBridge.cs:513-543` `Tick`：先 `foreach (var actor in _actors.Values) if (MindControlled...)` 扫描，然后 `:518 foreach (var (handle, actor) in _actors.ToArray()) actor.Tick(this);` —— **`.NET Dictionary` 插入序**（`_actors` 是 `Dictionary<long, Actor>`；无按 Kind 分区）。`actor.Tick` -> `ActorSimulation.Step` -> `:318` 读 `OnBungeeState`。
- 于是当 Bungee 比目标植物更早进入 `_actors`（自然可达：波次里 Z_21 先出生、玩家之后才在它已选中的目标格种植物）时，Bungee 当 tick 先置 state=1，随后植物 Step 立刻被 gate 跳过。源则植物先跑这最后一 tick。

**真 5-1 实跑（Scene E0/E1，log `runs\w5rev11mech_scratch800c\run.log:821,981-982`，1280 同值）**：
- E0 对照（plant 早于 Bungee）：真 P_33 Cabbage 种 (0,1)，然后才 spawn Z_21；`order` 中 `cabIdx=25 < bIdx=26`；`rt.Step()` → `OnBungeeState=1` 且 `AttackCooldown 10→9`、bPhase=7。源 plant-first 一致（PASS）。
- E1（Bungee 早于 plant）：先在 row3 x=40 放真 Z_21 并置 AtBottom `targetCol=0 StateTimer=0`，再真卡种 P_33 到预置盆 (0,3) X=40；`order bIdx=25 cabIdx=26 cabH=218 bH=217`。一次 `rt.Step()`：**Bungee 先 grabbed（bPhase=7、bTarget=218）→ Cabbage `OnBungeeState=1`、`AttackCooldown` 仍 10（源应 9）、`ShotsFired` 0→0**。
- 影响：抓取当 tick 少一次能力更新。若 cooldown=1，源会走 `ShooterComponent.cs:161-175` 的到 0 分支：重置 cooldown（`Rand(15)` 共享 RNG 抽）、有目标则 `StartShot`；项目两者都没有。对任何依赖 OnBungeeState gate 的能力（SunProducer/Chomper/state countdown 等）同理。
- **新**：R69 之前 no gate，两种顺序下 Cabbage 都会 10→9，差异不出现；R69 的 gate 直接读取当 tick 中可能被较早 Bungee 改写的字段才引入此偏差（要修可能需让 plant/zombie tick 次序源等价，或至少让 gate 取 tick 开始时的快照）。

## 3. R69 原两项复验的正面部分（本席独立）

| 项 | 本席实测 | 判定 |
| --- | --- | --- |
| REVIEW10-MECH-01 普通能力冻结 | Scene A：真卡 P_05 (0,1) 埋地计时 t0=1500→t3=1497；真 Z_21 AtBottom timer0 一步进入 Grabbing（entryState=1）时 plant 已先 tick 一次 t3→1496；接 30 个 Grabbing tick `StateTimer` 恒 1496（`A2`）；`DieNoLoot` Bungee→`OnBungeeState=0`，下一 Step 计时恢复 1495（`A3`）。A6：真 P_03 CherryBomb (1,2) fuse 100→95（5t）→抓取当 tick 94；20t 后仍 94、alive、未爆（源 mDoSpecialCountdown 在 gate 后，理应暂停）。作者 R49 的 Cabbage `cooldown=9` 恒定/`ShotsFired` 不增/`ShotActive=false` 双窗 PASS。 | **主路径成立（PASS）**，但受 REVIEW11-MECH-02/03 限制。 |
| REVIEW10-MECH-02 Chomper/Potato Bungee 列特判 | §2.1：真实卡种 Column=0 → col1 两侧都错。 | **FAIL，未关闭** |
| 作者 R49W5M1Probe 双窗 | fresh 800/1280 各 97/0；R69 三行 PASS（`:286,313,318`）。其 Chomper/Mine 检查在 `:816/:840` 手写 `Column=1`；故绿不能代表真实卡种。 | PASS（限其输入构造） |
| Core | 1931/0（包括把 Column 手动设 1 的 R69 两测试）。 | PASS（限其输入构造） |

**音频**：R69 diff 仅 `ActorSimulation.cs`、`World4Pogo.cs`、probe/docs/tests，不含任何 cue/music/RNG 调用改动；本轮全部真窗 `--mute`，未听感/波形。按机制，REVIEW11-MECH-01 的错咬/误爆会带错 `Chomper biteCue` / `potato mine` 爆炸音；Blover 自身 DoSpecial 的 `blover` cue 在 DoSpecial 已播，倒计时只影响其后下潜的 Die 时点，无新声。未发现本席可独立定位的新音频时序 FAIL。

## 4. 范围与诚实边界

- 只裁决 **5-1（W5-M1 当前唯一可路由关）** 的机制/音频；未验 5-2..5-10 / 5-5 / 5-10。未打完整自然 10 波通关。
- seed 仅 20261213、en、无 HD、非全屏；800×600 与 1280×720 双窗的 R11M 38 条非 SUMMARY 值完全相同。
- 未跑 validate-data、selftest、golden、capability（他席范围）；未重跑前十轮全部旧探针。已跑：作者 R49 双窗、Core、两静态门禁、独立 scratch 双窗。
- scratch 的部分状态用探针直接赋值：`MakeAtBottom`（AtBottom、targetCol、StateTimer；作者/历轮同法）、Z_21 入队位置；植物都为真实 `TryPlantSelected` 卡种，Bungee 都是真 Z_21，Step 都是真实 `rt.Step()`。Blover 的 DOINGSPECIAL/countdown 为自然 Tick 产生，无手改。
- 本席只读主仓；仓库内只新增本报告。所有 scratch/runner/日志在 work/runs 下，不在被审仓库。

## 5. 复现命令 / 证据索引

```powershell
# 作者 R49（主仓；先 800 带 build，再 1280 -NoBuild）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev11mech_r49_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev11mech_r49_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild

# 本席独立 scratch（src 已与 HEAD 同步；仅 scratch 有 W5Review11MechProbe）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review11-mech-scratch.ps1 -Tag w5rev11mech_scratch800c -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review11MechProbe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review11-mech-scratch.ps1 -Tag w5rev11mech_scratch1280c -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review11MechProbe.tscn -TimeoutSec 600 -NoBuild

cd D:\all\项目\PVZGodotZP; dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo
pwsh tools\fidelity\CoordinateGate.ps1; pwsh tools\fidelity\LevelIdGate.ps1
```

- 主日志：`runs\w5rev11mech_scratch800c\run.log`（800；R11M 行 160–995（含 STDOUT 首次副本）；FAIL 首次出现 `:335,336,497,498,661,982`；SUMMARY `:995`）；`runs\w5rev11mech_scratch1280c\run.log`（同值）。
- R49：`runs\w5rev11mech_r49_800\run.log`（97/0；VALUES `:510`；SUMMARY `:694`）、`runs\w5rev11mech_r49_1280\run.log`（97/0；同 digest）。
- Core：`work\w5-review11-mech-r141\core.log`（1931 passed / 0 failed）。
- scratch 探针源码：`work\w5-review11-mech-r141\scratchproj\src\Dev\W5Review11MechProbe.cs` / `.tscn`；runner：`work\r142-review11-mech-scratch.ps1`（只改 `$project` 到本轮 scratch）。
- 关键源码行（HEAD 945dea8）：`src\Actors\World4Pogo.cs:102-114`；`src\Level\ActorSceneBridge.cs:343-350,518-543`；`src\Actors\ActorSimulation.cs:312-338`；`src\Actors\World4BloverBalloon.cs:45-69`；`src\Actors\SquashComponent.cs:167-169`；`src\Dev\R49W5M1Probe.cs:816,840`；`tests\PVZGodotZP.Core.Tests\FreezeIceR118Tests.cs:365-366`。
- PvZ 源行：`Lawn\Plant.cpp:136,202-218,2519-2527,2542-2543,2880-2889,4300-4307,4839-4841,4864-4867`；`Lawn\Board.cpp:4981-4995`；`Lawn\Zombie.cpp:1234-1250,1332-1338,1357-1363`。

**最终判定（第十一轮机制/音频席）：FAIL。** 新增 REVIEW11-MECH-01（R69 列特判在真实卡种植物上 Column 恒 0 → REVIEW10-MECH-02 未关闭，col1–4 双向错）、REVIEW11-MECH-02（R69 gate 冻结 held Blover 的 DOINGSPECIAL `mDisappearCountdown`，+51 应死却活到 +138）、REVIEW11-MECH-03（R69 gate 对插入序敏感，Bungee 老于新种 Cabbage 时丢失抓取 tick 的 10→9）。R69 的普通 UpdateAbilities gate 主路径与作者 97/0 已 fresh 复验成立，但它们不覆盖上述三处。
