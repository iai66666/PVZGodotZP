# W5 M1 第十轮独立验证 — 机制 / 音频（R141）

> 独立只读验证代理：`w5-review10-mech`（第十轮 fresh）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review10`。
> 项目 `D:\all\项目\PVZGodotZP`；开工 `git status --short` 仅见同期他席未跟踪 `docs/INDEPENDENT_W5_M1_REVIEW10_DATA_R141.md`、`..._VISUAL_R141.md`（非本席产出）；HEAD=`7a9361ffb9448eae6d3e9f29bee0bb74f6d78899`（7a9361f，R66 后仅文档）。本席未改 production/test、未 commit；仓库内只新增本报告。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。
> 已读：FIDELITY_GATES、USER_BUG_LEDGER、WORLD5_SCOPE、W5_M1_R49/R50/R52..R66、前九轮三审结论（MECH 全文）。
> 本轮环境：Windows 真实窗口、`--mute`、隔离 APPDATA/profile、seed=20261213、en、800×600。外部 scratch/日志在 `work\w5-review10-mech-r141` 与 `runs\w5rev10mech_p800`，不属被审仓库。

## 0. 结论（先给 lead）

**FAIL（第十轮机制/音频席）— 2 个新 FAIL，均为源码级漏实现，已在真实 5-1 窗口用独立 scratch 探针逐 tick 复现（800×600 一次实跑；本轮按 lead「不再扩跑」未跑 1280 / 未重跑作者 R49、Core、其他席位门禁）。**

| 编号 | 严重度 | 结果 | 摘要 |
| --- | --- | --- | --- |
| **REVIEW10-MECH-01** | 中高（G2/G5，抓取期间仍行动） | **新 FAIL（实跑逐 tick）** | 源 `Plant.cpp:2542-2543`：`if (mIsAsleep || mSquished || mOnBungeeState != NOT_ON_BUNGEE) return;` —— 植物一旦被 Bungee 抓住(GETTING_GRABBED, 63t)或吊起(RISING)，源**整段跳过 UpdateAbilities**（UpdateShooting / mStateCountdown / 产阳光 / 各种状态机全停）。项目只 gate `Squished`（`ActorSimulation.cs:265-279`），对 OnBungeeState≠0 的植物仍逐 tick 跑全部 component。实测真实 Cabbage-pult 被真实 Z_21 抓住后 AttackCooldown 9→…→1→296 继续倒数，**Grabbing 窗口内 ShotActive=True、ShotsFired 0→1（真的又发射了一枚 Cabbage）**；Rising 75 tick 内也继续倒计时（242→168）。 |
| **REVIEW10-MECH-02** | 中高（G5 新僵尸×旧植物） | **新 FAIL（实跑）** | 源 `Plant::FindTargetZombie` 有两条只针对 Z_21 的规则：① `Plant.cpp:4839-4841` Chomper 跳过 `ZOMBIE_BUNGEE && mTargetCol == mPlantCol`；② `Plant.cpp:4864-4867` Potato Mine 跳过 `ZOMBIE_BUNGEE && mTargetCol != mPlantCol`。项目 `ActorSceneBridge.TryGetZombieTargetInAttackRect`（:1189-1225，仅 Pogo skip :1209）与 `TryGetZombieTargetInRange`（:1142-1175，仅 Pogo skip :1160）都没有 Bungee 条件 → 实测 (1,2) 的 Chomper 立刻对 targetCol=1 的 AtBottom Bungee 进入 StateBiting(1)、TargetHandle=该 Bungee；(1,3) 的已武装 Potato Mine 对 targetCol=0 的 AtBottom Bungee（col0，相邻左侧）query=True 并在 2 tick 内爆炸同归于尽，源都不会发生。 |

**候选 C（上一封信里的第 2 个候选：LobbedProjectile 用当前 tick 的 X/Y 而非源 mX/mY）本轮未证实，不作为 FAIL。** 静态代码差确在（源 `Projectile::GetProjectileRect` 用上一 tick 末写入的 `mX/mY`，项目 `LobbedProjectile.CollisionX/Y` 用当前 `(int)X,(int)(Y+Z)`），但唯一实跑对照点（row4, Bungee x=433）实测命中 age=116，独立源模型也=116，两者相等；详见 §4。

## 1. 本轮实跑（本席 fresh，非转述）

- 独立 scratch：把 R9 的 scratch 副本复制到 `work\w5-review10-mech-r141\scratchproj`（`src` 与 HEAD 一致；只在副本 `src\Dev` 加 `W5Review10MechProbe.cs/.tscn`），`dotnet build` → **0 error**。
- 真窗 1 次：`pwsh -NoProfile -File work\r142-review10-mech-scratch.ps1 -Tag w5rev10mech_p800 -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review10MechProbe.tscn -TimeoutSec 600 -NoBuild` → exit=1（探针失败计数），**R10M SUMMARY pass=8 fail=6**，见 `runs\w5rev10mech_p800\run.log:215`。
- 其中 **真正对产品的 FAIL 断言 4 条 = A1,A2,B1,B2**；`B1-control`、`C1(lag)`、`C2` 三条 FAIL 是**探针自身设计/记账问题**，不是产品 FAIL，本报告 §3、§4 明示，不计入裁决。
- 真实 5-1 boot：`run.log:160` `R10M PASS fresh real 5-1 Battle reached ... phase=Battle tick=1 pots=25 cards=[CABBAGE_PULT,POTATO_MINE,CHOMPER,SUNFLOWER,ICE_SHROOM,CHERRY_BOMB]`。
- 本轮**未**重跑：作者 `R49W5M1Probe`、Core、validate/selftest/golden/capability、1280×720 宽屏。第十轮结论只基于上述独立探针 + 源码对照。

## 2. REVIEW10-MECH-01 — 被 Bungee 抓住/吊起的植物未停 UpdateAbilities（实跑 FAIL）

### 2.1 原版
- `PvZ\Lawn\Plant.cpp:2542-2543`（`Plant::UpdateAbilities`，每 tick 由 `Plant::Update` 先调）：
  `if (mIsAsleep || mSquished || mOnBungeeState != PlantOnBungeeState::NOT_ON_BUNGEE) return;`
  之后的 `UpdateShooting()`（:2545）、`mStateCountdown--`（:2547-2548）、`UpdateSquash/UpdatePotato/UpdateFlowerPot/...`（:2556-2563）全部被跳过。
- `PlantOnBungeeState`：0 NOT、1 GETTING_GRABBED（`Zombie.cpp:1246`）、2 RISING_WITH_BUNGEE（`:1272`）。所以从 Bungee 的 `BungeeStealTarget` 设置 1 的下一 tick 起，到 `BungeeLiftTarget` 设 2、到 `BungeeDie` 杀掉植物为止，该植物的**所有 ability 更新**都停；`Plant::Animate`/`UpdateReanim` 仍在跑（不是全冻结）。
- 同一函数注释还覆盖 `mStateCountdown`：FlowerPot 的 100t 无敌/其它倒计时在被抓/被举期间也不该继续走（`UpdateFlowerPot` 只在 :1623-1627 的 ability 段里）。

### 2.2 项目（HEAD 7a9361f）
- `src\Actors\ActorSimulation.cs:265-279` 只对 `actor.IsPlant && actor.Squished` 提前 return；`:324-325` 对所有存活植物的 `components[i].Tick` 照常执行，**无任何 `OnBungeeState != 0` / `IsNotOnGround` gate**。
- `src\Actors\ShooterComponent.cs:150-175`：每 tick `AttackCooldown--`，到 0 重置并（有目标时）`StartShot`；`:265-323 AdvanceShot` 继续走射击片段并 ReleaseShot。
- `src\Actors\FlowerPotComponent.cs:32-60` 也不看 OnBungeeState（同一根因；本轮未单独实跑该倒计时）。
- `src\Actors\BungeeComponent.cs:372` 设 `top.OnBungeeState = GettingGrabbed`；`:382` 设 `RisingWithBungee` —— 写了状态，但没有任何调用方因它停植物 component。

### 2.3 实跑复现（`runs\w5rev10mech_p800\run.log`）
- `:164` `R10M PASS A0 real Cabbage-pult planted on preplaced pot (0,1) | x=40 y=255`（在真实预置盆上种真实 P_33；只把该次随机的 `AttackCooldown` 从 0..300 中固定为 10 以缩短等待——不涉其它字段）。
- `:168`：`entryState=1 cdEntry=9 cdSeq=[8,7,6,5,4,3,2,1,296,295,...,243] shotActiveDuringGrab=True shots0=0 shotsAfterGrab=1 firedDuringGrab=True phaseAfter63=8 stateAfter63=2 cdAtLift=242 riseTicks=75 risingDec=74 cdLastRise=168 firedDuringRise=True cabAlive=False bPhase=8 bAlive=False`
  - 进入 Grabbing 的 tick：Cabbage 已先 tick 一次（10→9），随后 Bungee AtBottom→StealTarget 置 OnBungeeState=1。之后 62 个 Grabbing tick 内 `AttackCooldown` 从 8 一路降到 1 → 0（脚本输出显示重置到 **296**=300−Rand(15)）→ `ShotActive=True` → `ShotsFired 0→1`；**被抓着时发射了一枚真实 Cabbage**。
  - 63 tick 后 Bungee 进 Rising(8)，植物 state=2；接下来 75 tick 中 `AttackCooldown` 242→168（74 次递减）。作物最终随 BungeeDie 消失。
- `:169` `R10M FAIL A1 ... cdMin=1 cdMax=296 shots=0->1 shotActive=True`；`:170` `R10M FAIL A2 ... state63=2 cdAtLift=242 risingDec=74 cdLastRise=168 riseTicks=75`。

**裁定**：FAIL。源在该窗口 `UpdateShooting()` 根本不执行，`mLaunchCounter`/`mShootingCounter` 均不变；项目却会减少并真的开火。被抓/被举的 Cabbage 多打一轮、任何射手/产阳光植物同理；不是探针私有状态问题（Bungee 用真实 component AtBottom→Grabbing→Rising）。

## 3. REVIEW10-MECH-02 — Z_21 对 Chomper / Potato Mine 的两条源特判缺失（实跑 FAIL）

### 3.1 原版（`PvZ\Lawn\Plant.cpp:4771-4906` `Plant::FindTargetZombie`）
- :4839-4841（`SEED_CHOMPER` 分支）：
  `if (aZombie->mZombiePhase == PHASE_POGO_BOUNCING || (aZombie->mZombieType == ZOMBIE_BUNGEE && aZombie->mTargetCol == mPlantCol)) continue;`
  → Bungee（AtBottom/Grabbing）若正 targeting 这个 Chomper 的列，Chomper 不咬它。
- :4864-4867（`SEED_POTATOMINE` 分支）：
  `if (aZombie->mZombieType == ZOMBIE_BUNGEE && aZombie->mTargetCol != mPlantCol) continue;`
  → Bungee 只有 targeting 该土豆雷所在列时才可被它发现/引爆；相邻列（哪怕身体 rect 重叠）不触发。
- 二者都在 `EffectedByDamage(aDamageRangeFlags)` 之后、逐 zombie 循环内；不依赖关卡、是通用 plant 规则。Chomper / Potato Mine 都在 5-1 的 33 张选择池内（legacy 6 / 4）。

### 3.2 项目（HEAD）
- `src\Actors\World4Pogo.cs:98-108` 只实现了 Pogo 相关的 `PotatoMineSkipsTarget` / `ChomperSkipsTarget`，没有 Bungee 条件。
- `src\Level\ActorSceneBridge.cs:1142-1175`（`TryGetZombieTargetInRange`，Potato Mine 用）唯一目标特判是 `:1160 PogoComponent.PotatoMineSkipsTarget`；`:1189-1225`（`TryGetZombieTargetInAttackRect`，Chomper 用）唯一特判是 `:1209 PogoComponent.ChomperSkipsTarget`。两处都没有检查 `BungeeTargetCol` / `IsBungeeZombie`。

### 3.3 实跑复现
**Chomper**（`run.log:174,176,177`）
- `:174` 真实 P_07 种在预置盆 (1,2)：x=120 y=320 state=0。
- 真实 Z_21 强制到 AtBottom：row2 x=120、`BungeeTargetCol=1`(== Chomper 的 col)、`StateTimer=1000000`（保持）。
- `:176` `R10M OBS B1 queryTrue=True targetHandle=38 bHandle=38 stateBefore=0 stateAfter=1 targetHandleState=38 bPhase=6 bTargetCol=1 chompX=120 bX=120 overlap=10` —— `TryGetZombieTargetInAttackRect(chomp, X+80, X+120, 0, 60)` 返回该 Bungee；一个 `rt.Step()` 后 Chomper `State` 0→1（StateBiting），`TargetHandle=38`=Bungee。源此处应 `continue` → query=false、State=READY。
- `:177` `R10M FAIL B1 ...`。
- `:179` `B1-control` FAIL 是**探针顺序错误**：第一只 Bungee(38) 仍活着且 Chomper 已进 StateBiting，第二条 query 当然先命中 38；不能说明相邻列控制组。**不作为产品证据**。

**Potato Mine**（`run.log:183,185,186,190,191`）
- `:183` 真实 P_05 种在预置盆 (1,3)：x=120 y=405 state=0。
- 真实 Z_21 强制 AtBottom：row3 x=40(col0)、`BungeeTargetCol=0`（≠ mine 的 col1）、`StateTimer=1000000`。
- `:185` `stepsToArmed=1606 armed=True state=2 queryTrue=True targetHandle=41 bHandle=41 mineX=120 bX=40 bTargetCol=0 mineAlive=True bAlive=True` —— 自然等 1500 armTicks+rise 到 STATE_POTATO_ARMED(2)；`TryGetZombieTargetInRange(mine, X, X+55, 30)` 返回该 Bungee（其 body rect [20,130] 与雷 attack rect [120,175] 仅 10px 重叠，靠的就是这条待删）。源应 skip。
- `:190` `after2steps mineAlive=False bAlive=False mineState=2` → 项目真的引爆并炸死 Bungee。`:191` PASS(observable)。
- 可达性：`AtBottom` Bungee 的 `BungeeTargetCol` 与相邻列算出的碰撞重叠为真实 5-1 可达；无需按关卡 id 或改 production。

**裁定**：FAIL。两个方向相反的特判都漏：Chomper 会咬掉正在抓本列作物的 Bungee（源不会），Potato Mine 会被相邻列（非目标列）的 Bungee 引爆（源不会）。

## 4. 候选 C（LobbedProjectile 的 mX/mY 陈旧 / slope 前后）— 本轮**未证实**，不列 FAIL

### 4.1 源码静态差（真实存在，记录给后续）
- `PvZ\Lawn\Projectile.cpp:749-776` `Projectile::UpdateMotion`：`UpdateLobMotion()` 内做碰撞/落地判定；**函数末尾**才 `mX=int(mPosX); mY=int(mPosY+mPosZ)`；`:1169-1197 GetProjectileRect()` 用 `mX/mY`。因此源碰撞矩形用的是**上一 tick 末**的 X/Y（滞后一 tick）。同一 `UpdateLobMotion` 内 `mPosZ<=−30` / `mPosZ>80` 也判定在 `:760-773` 的 slope 修正**之前**（`mPosY+=slope; mPosZ−=slope` 在返回后）。
- 项目 `src\Actors\BattleProjectiles.cs:678-679,704-707,709-722`：`CollisionX=(int)X; CollisionY=(int)(Y+Z)`，`AdvanceLobMotion` 在判定前已应用 slope（:696-699）；`LevelRuntime.Update.cs:471-508` 用当前 tick rect。**代码口径确实不同。**
- 注：同样的「当前 tick X vs 源 mX」差若成立也覆盖全部既有直线弹（`PeaProjectile.OverlapsZombieBody` 用当前 X），属全局旧口径；本轮只把它当 W5-M1 新 `LobbedProjectile` 的候选。

### 4.2 唯一实跑对照：未发现差异（探针记账有误，已纠正）
- `run.log:197` `C-start age=1 x0=45 y0=493 vx=3.2750001 vz0=-7.75833321 acc=0.115000002 bungeeX=433 bungeeY=380 top=22 bodyLeft=-20 bodyWidth=110`。
- 用独立 C# 源模型（float32，逐 tick 复算 `Update()`/`UpdateMotion` 的 add→slope→末写 mX/mY，且把门控放在 slope 前、矩形用旧 mX/mY）与「项目模型（当前 X、slope 后 Z）」对照：`run.log:200` `modelProject=116 modelSource=116`；**两者相等**。
- 探针打印的 `actualHitAge=115` 是**记账少 1**：`lastAge` 在命中前一个 Step 末记录，命中 Step 中 projectile 已被移除，正确值应为 `lastAge+1=116`。因此 `C1(lag)`/`C2` 两条 FAIL 是错误断言，**不能当产品 FAIL**；该点实测 = 项目模型 = 源模型 = 116。
- 先前 Python 参数扫描曾提示部分 x 可能差 1 tick，但该扫描的绝对 row 基线/`mY` 对齐有误（LawnYMin/row 基线），不可作为证据。**候选 C 结论：未证；本轮不列 FAIL。**

## 5. 范围、诚实边界

- 本轮只裁决 5-1 M1 机制/音频；未重跑作者 R49、Core、validate/selftest/golden/capability、未跑 1280×720（lead 叫停）。1 次 800×600 独立 scratch 实跑取得了 A/B 的原始逐 tick 证据。
- A/B 均为**源码规则漏实现**（不是浮点边界）；证据来自真实 `LevelScene` 5-1 战斗、真实组件/真实 Step。未改 production/test；仅在仓库外 scratch 编译探针。
- 未单独实跑但同根因/同源规则（供修复参考）：其他植物 component（产阳光、Pot 100t 倒计时、Squash 等）在 OnBungeeState≠0 时继续 Tick（`ActorSimulation.cs:324` 无 gate）；Chomper 若在相邻列对 Bungee 是否也受影响需按源规则（只有 == 才 skip，<!= 可咬）。
- 未包含：5-2..5-10、5-5/5-10、音频新项（本轮未找到新的可定位音频 FAIL；A 的错发 Cabbage 会带来额外 throw/splat cue，属副作用）。

## 6. 复现命令 / 证据索引

```powershell
# 独立 scratch（只在仓库外副本 src\Dev 加 W5Review10MechProbe.cs/.tscn）
dotnet build D:\all\项目\DSH工作区\work\w5-review10-mech-r141\scratchproj\PVZGodotZP.csproj -c Debug --nologo /clp:ErrorsOnly   # 0 error
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review10-mech-scratch.ps1 -Tag w5rev10mech_p800 -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review10MechProbe.tscn -TimeoutSec 600 -NoBuild
```

- 实跑日志：`D:\all\项目\DSH工作区\runs\w5rev10mech_p800\run.log`
  - boot `:160`；A0 `:164`；A obs `:168`；A FAIL `:169-170`；B10 `:174`；B1 obs `:176`；B1 FAIL `:177`；B1-control(无效) `:179`；B20 `:183`；B2 obs `:185`；B2 FAIL `:186`；B2b `:190`；B2-observable PASS `:191`；C0 `:194`；C1-emitted PASS `:196`；C-start `:197`；C-hit `:200`；C FAIL(无效) `:201-202`；SUMMARY `:215`。
- scratch：`work\w5-review10-mech-r141\scratchproj\src\Dev\W5Review10MechProbe.cs`（`W5Review10MechProbe.tscn` 同目录）；runner `work\r142-review10-mech-scratch.ps1`；Python 草稿 `work\w5-review10-mech-r141\lob_model*.py`（未作证据）。
- 源行：`Lawn\Plant.cpp:2542-2548,4839-4841,4864-4867`；`Lawn\Zombie.cpp:1246,1272,1341-1400`；`Lawn\Projectile.cpp:511-640,749-776,1169-1197`。
- 项目行（HEAD 7a9361f）：`src\Actors\ActorSimulation.cs:265-279,324-325`；`src\Actors\ShooterComponent.cs:150-175,265-323`；`src\Actors\FlowerPotComponent.cs:32-60`；`src\Actors\BungeeComponent.cs:366-385`；`src\Level\ActorSceneBridge.cs:1142-1175,1189-1225`；`src\Actors\World4Pogo.cs:98-108`；`src\Actors\BattleProjectiles.cs:678-679,704-707,709-722`。

**最终判定：第十轮机制/音频席 FAIL — 新增 REVIEW10-MECH-01（被 Bungee 抓/举的植物未按源停 UpdateAbilities，实跑会继续倒计时并在 Grabbing 中再开火）与 REVIEW10-MECH-02（Chomper/Potato Mine 的 Z_21 专属目标跳过规则缺失，实跑分别错咬/错引爆）；候选 Lobbed mX/mY 差本轮未证实，不列 FAIL。**
