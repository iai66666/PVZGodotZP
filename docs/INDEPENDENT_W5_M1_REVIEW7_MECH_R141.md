# W5 M1 第七轮独立验证 — 机制 / 音频（R141）

> 独立只读验证代理：fresh `w5-review7-mech`；Timeline：tree=`tree-e9fc03cd373e4dd5`，task=`w5-review7`。
> 项目：`D:\all\项目\PVZGodotZP`；HEAD=`674c92b8a79c5b663362eaf13d73cc1cd4ae963a`（674c92b，R62「chilled Bungee anim at half rate via mAnimTime; freeze only AtBottom」）。开工 `git status --short` 为空；写报告时仅另有他席未跟踪 `docs/INDEPENDENT_W5_M1_REVIEW7_DATA_R141.md`、`docs/INDEPENDENT_W5_M1_REVIEW7_VISUAL_R141.md`（非本席产出）。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。本席未改 production/test、未 commit；仓库内只新增本报告。外置 scratch 副本与日志在 `work\w5-review7-mech-r141` 与 `runs\w5rev7mech_*`，不属被审仓库。
> 运行环境：Windows 真实窗口（非 headless）、`--mute`、隔离 APPDATA/profile、seed=20261213、en、800×600 / 1280×720 `-Wide`；无 HD。

## 0. 结论（先给 lead）

**FAIL / 第七轮仍须打回：发现 1 个新的低严重度机制 FAIL（REVIEW7-MECH-01，1 tick）；第六轮的 2 项修复（REVIEW6-MECH-01/VIS6-01 chilled Bungee、REVIEW6-VIS6-02 `CanBeFrozen` 仅 AtBottom）均已在本席 fresh 双窗 + 仓库外独立 scratch 探针中独立复现成立。**

| 编号 | 严重度 | 结果 | 摘要 |
| --- | --- | --- | --- |
| **REVIEW7-MECH-01** | 低（G2，1 个 100Hz tick） | **新 FAIL（双窗逐字）** | 源 `Reanimation::mAnimTime` 是 **float**、`SECONDS_PER_UPDATE` 是 **double ((double)0.01f)**（`Reanimator.h:55,195`，`Reanimator.cpp:434`）；项目 `BungeeAnimProgress` 是 **double** 并累加十进精确步长。纯 warm/纯 chilled 碰巧同 tick（63/125），但只要**首次 chill 在 Grabbing 中途**落下（Snow Pea 命中 Grabbing Bungee），且此前已走 k 个 warm update，**k=50..62 时项目的 `LiftTarget`/转 Rising 比源 float 早 1 tick**。实测 k=50 项目 75 步 vs 源 76；k=51 74/75；k=55 70/71；k=60 65/66；k=62 63/64。k≤49、k≥63 一致。

| 复核项（R62） | 本轮判定 | 独立证据 |
| --- | --- | --- |
| REVIEW6-MECH-01 / VIS6-01 chilled Bungee 半速 / 125t | **PASS（关闭）** | §1：chilled idle +.006、grab entry .008→.040、steps=125（warm 63）、Rising .013846/tick speed1.5、Diving .013333/tick、天然落地 .506、chilled expiry 当 tick 恢复 .016、真实 Snow Pea 实弹 450→430 后 +.006/tick |
| REVIEW6-VIS6-02 `CanBeFrozen` 仅 AtBottom | **PASS（关闭）** | §2：真实 `IceBlastComponent.HitIceTrap` 对 Diving/DivingScreaming/Grabbing/Rising 只 chill、不冰不伤；AtBottom 可冻（571∈[400,600)、−20、cue 1）；冻结时 progress/StateTimer 停、blend 4→3→2→1 仍减；解冻 +.006 |

| 本轮 fresh 基线 | 实测 | 证据 |
| --- | --- | --- |
| 作者 `R49W5M1Probe` 800×600 fresh（含 build） | exit0，**90 pass / 0 fail**；VALUES pass=79 fail=0；digest `9C054AD5209480E2` len=1068 | `runs\w5rev7mech_800\run.log:257,295,296,496,680` |
| 同上 1280×720 `-Wide` `-NoBuild` | exit0，**90 pass / 0 fail**；同 VALUES、同 digest；visible=1066x600 window=(1280,720) | `runs\w5rev7mech_1280\run.log:257,295,296,496,680` |
| 全量 Core `dotnet test ...Core.Tests.csproj --no-build --nologo` | **1927 passed / 0 failed** | 本会话命令输出 |
| CoordinateGate / LevelIdGate | **PASS 202 files** / **PASS 183 files** | 本会话命令输出 |
| 本席仓库外独立 scratch `W5Review7MechProbe` 800×600 | exit1（finding 期望门），**25 pass / 1 fail**（唯一 fail = REVIEW7-MECH-01 的期望正确值断言） | `runs\w5rev7mech_scratch800\run.log:160-216,229` |
| 同独立探针 1280×720 `-Wide` | exit1，**25 pass / 1 fail**；除 tag 外逐字同值 | `runs\w5rev7mech_scratch1280\run.log:160-216,229` |

外置副本：`work\w5-review7-mech-r141\scratchproj`（HEAD 整树 + 主仓 `src` /MIR 同步；仅副本内新增 `src\Dev\W5Review7MechProbe.cs/.tscn`，~35 KB），未触碰被审仓库 production/test。

## 1. R62 修复 #1 — REVIEW6-MECH-01 / VIS6-01：chilled Bungee 半速 + Grabbing 125t（复验 PASS）

### 1.1 原版依据（本席重读）

- `Zombie.cpp:6640-6646` `ApplyAnimRate`：`mAnimRate = IsMovingAtChilledSpeed() ? theAnimRate * 0.5f : theAnimRate;`；`6596-6599` chilled 时 true（Bungee 不进 Dancer 分支）。`7526-7544` `ApplyChill` 末尾 `UpdateAnimSpeed()`；`6649-6662` 只有 `IsImmobilizied()` 才给 rate 0。
- `Zombie.cpp:4311-4400` 每 100Hz：`mPhaseCounter--`（仅 !IsImmobilizied）→ `UpdatePlaying()`（`4626-4633` 先减 mChilledCounter，到 0 当 tick `UpdateAnimSpeed()`）→ `UpdateZombieBungee()` → `Animate()` → … → 无条件 `UpdateReanim()`。项目 `ActorSimulation.cs:302-303` 同 tick 先减 `ChilledTicks` 再进组件 → 同序。
- `Reanimator.cpp:427-464`：`mAnimTime += SECONDS_PER_UPDATE * mAnimRate / mFrameCount`；`PLAY_ONCE_AND_HOLD` 在 `mAnimTime>=1.0f` 置 `mLoopCount=1`。`Zombie.cpp:1365-1372` Grabbing 退出 = `mLoopCount>0`。`2898-2910` 换 clip 后 `UpdateAnimSpeed()`：idle/grab/drop 24→12、raise 36→18（帧数 idle20/drop9/grab15/raise13）。
- **类型**（本轮新 FAIL 的根）：`PvzpLib\Reanimator.h:55` `constexpr const double SECONDS_PER_UPDATE = 0.01f;`（double，值 `(double)0.01f=0.009999999776482582`）；`Reanimator.h:195` `float mAnimTime;`。即源每 update 是 `mAnimTime = (float)((double)mAnimTime + SECONDS_PER_UPDATE*mAnimRate/mFrameCount)`。

### 1.2 项目实现（HEAD 674c92b）

`src\Actors\BungeeComponent.cs:34-46`（4 clip 帧常数、`AnimWeight=ChilledTicks>0?.5:1`）；`:221-284` 每非冻 tick 累加 `BungeeAnimProgress`；`:259-266` Grabbing 退出 `progress >= 1−1e−9` → `LiftTarget` → Rising 置 `RaiseStep`；`:232-242` Diving→AtBottom `.5+IdleStep` / Diving→Rising `RaiseStep`；`:310-329` Landing 的 `elapsed=0` setter 清 progress。`src\Actors\ActorInstance.cs:114-130`：`BungeeAnimElapsed=0` 清 `BungeeAnimProgress`；**progress 为 double**。`src\Presentation\Actors\PlantZombieActors.cs:2755-2833`：normalized 读 progress（loop `-floor`），`rate=base*(ChilledTicks>0?.5:1)`，arms 同 rate（`:2722-2726`）；R60 `StepBlendTick` per Host.Tick 保持（`:2825-2830`）。

### 1.3 双窗独立 scratch 实测（`W5Review7MechProbe`，800/1280 逐字相同）

真实 5-1 `LevelScene`/`LevelRuntime`（chooser 选入 CABBAGE_PULT + SNOW_PEA，`Engine.TimeScale=0`，只走 `rt.Step()` 真实 100Hz）。

| 断言 | 双窗实测值（行号 800/1280 相同） |
| --- | --- |
| A1 warm 自然 Diving(alt=8)→AtBottom T0（无回归） | `clip=anim_idle blend=4 norm=.512 active=True timer=300 progress=.512`（:162） |
| A2 warm Grabbing 仍 63t | `entry=.016/19 → steps=63 → phase Rising riseNorm=.027692 progress=.02769231`（:163） |
| B1 chilled AtBottom（`ActorSimulation.ApplyChill(1000,.4)` 后） | true；10 tick norms `[.518,.524,.530,.536,.542,.548,.554,.560,.566,.572]`（每 tick +.006）；blend `3,2,1,0,0,0,0,0,0,0`；Body.Speed 全 1.0；chilled=990 elapsed=10 timer=300→290 phase=6；progress=.572（:165） |
| B2 chilled Grabbing | entry norm=.008 blend=19 speed=1.0；后 4 tick `[.008,.016,.024,.032,.040]`；entryProgress=.008；preExitProgress=**1.0**；**steps=125**→phase=8；ChilledTicks 989→864 仍>0；IceTrapTicks=0（:166） |
| B3 chilled Rising | entry norm=.013846 speed=1.5；后 4 tick `.027692,.041538,.055385,.069231`；chilled=860（:167） |
| C1 Chilled Diving | 自然 spawn alt0=3143；Sync 后 Body.Speed 1.0；10 tick progress 0→.13333333、norm .133333；alt 3143→3063（:169） |
| C2 chilled 天然落地 | `ceil(3143/8)=393`，实测 landingTicks=**393**；落地 tick phase=6 `anim_idle` norm=**.506** blend=4 chilled=607 progress=.506 timer=300（:171） |
| D1 chilled cargo-drop Diving | `BungeeDropZombie` → related=True clip `anim_raise`；speed **1.5**；5 tick delta=**.06923077**（5×18×.01/13）（:174） |
| E1 Grabbing 中途 chill 到期 | entry ChilledTicks 60→59、norm .008；`zeroTick=59` 当 tick 增量立刻变 **.016**，以后全 .016；92 步后 phase=Rising（:176） |
| G1/G2 真实 Snow Pea 实弹 | slot=5 种在预置盆(0,2)；实弹命中 tick 207：Health 450→**430**、ChilledTicks=994、`frozen` cue 恰 1 次；后 6 tick progress 2.484→2.52（+**.036**=6×.006）、Body.Speed 1.0、phase 仍 6（:199,202） |

**判定：REVIEW6-MECH-01 / VIS6-01 关闭。** 纯 warm 63、纯 chilled 125 均与 float32 源复算一致（见 §3.1 的对照）；R60 的 blend 4→3→2→1→0、timer 300→290 未回归（chill 不把 StateTimer 减半）。

## 2. R62 修复 #2 — REVIEW6-VIS6-02：`CanBeFrozen` 仅 AtBottom + 实际 HitIceTrap（复验 PASS）

原版 `Zombie.cpp:8065-8086` 末行 `return mZombieType != ZOMBIE_BUNGEE || mZombiePhase == PHASE_BUNGEE_AT_BOTTOM;`；`8392-8429` `HitIceTrap`：先 `ApplyChill(true)`（`7531-7534` 仅 `mChilledCounter==0` 播 `FOLEY_FROZEN`），再 `if (!CanBeFrozen()) return;`；非 AtBottom 只 chill，不写 IceTrap、不耗 `RandRangeInt`、不受 `TakeDamage(20,1U)`；AtBottom 首冻 `RandRangeInt(400,600)`、已 cold（`ChilledTicks>0||IceTrapTicks!=0`）`RandRangeInt(300,400)`。

本席用**真实组件**：bridge 生成 P_15 → 取真实 `IceBlastComponent` → 调 `HitIceTrap(bungee, bridge)`（Detonate 逐 zombie 同一入口；`NightPlantComponents.cs:408-430`）。

| 断言 | 双窗实测（:行号） |
| --- | --- |
| F1 Diving | CanChill=True **CanFreeze=False**；chilled=2000 ice=0 Health 450 不变 frozen cue +1（:182） |
| F2 已 chill Diving 再 HitIceTrap | 仍 ice=0/health 450/chilled 2000；额外 cue 0（:183） |
| F3 DivingScreaming | CanFreeze=False CanChill=True（:184） |
| F4 新鲜 AtBottom | CanChill/CanFreeze=True；chilled=2000；ice=**571**∈[400,600)；Health 450→**430**（−20）；1 cue（:186） |
| F5 冻结中 AtBottom | 4 Step progress 停住（0→0 与冻结前同）、StateTimer 停 300、phase6；ice 571→567；blend 4→3→2→1（StartBlend5 后）（:187） |
| F6 解冻 tick | progress +**.006**、StateTimer 300→299、chilled 1995、ice=0、phase6（:188） |
| F7 已 cold AtBottom 再 HitIceTrap | ice=**332**∈[300,400)（cold 分支）、Health 430→410、无额外 frozen cue（:189） |
| F8 Grabbing | CanChill=True **CanFreeze=False**；chilled=2000 ice=0 Health 450 不变；1 cue（:191） |
| F9 Grabbing chill 后下一 tick | progress .016→.024（+**.008**）、Body.Speed 1.0、ice=0（:192） |
| F10 chilled Grabbing 全程不被冻 | entry 共 **123** 步（entry 当 tick 已 warm .016；合计仍 125t）→ Rising，ice=0 chilled=1876（:193） |
| F11 Rising | CanFreeze=False；chilled=2000 ice=0 Health 450 不变；1 cue（:195） |

**判定：REVIEW6-VIS6-02 关闭。** predicate 层（Diving/DivingScreaming/AtBottom/Grabbing/Rising）与真实 `HitIceTrap` 副作用层（chill/cue/Health/IceTrap/cold 分支）均成立；冻结 AtBottom 的 progress/StateTimer 停表而 blend 仍递减（R60 不回归）。

## 3. 新 FAIL — REVIEW7-MECH-01（低，G2）：首次 chill 在 Grabbing 中途落下时，k=50..62 的举走早 1 tick

### 3.1 原版证据（float mAnimTime + double 步长）

- `PvzpLib\Reanimator.h:55`：`constexpr const double SECONDS_PER_UPDATE = 0.01f;` → double 值 `0.009999999776482582`。
- `PvzpLib\Reanimator.h:195`：`float mAnimTime;`；`Reanimator.cpp:434`：`mAnimTime += SECONDS_PER_UPDATE * mAnimRate / mFrameCount;`。RHS 为 double（double * float / int），`+=` 把结果转回 float。即每次 update：`mAnimTime = (float)((double)mAnimTime + 0.009999999776482582 * mAnimRate / 15)`。`Reanimator.cpp:459-463` 在 `mAnimTime>=1.0f` 置 `mLoopCount=1` 并钳 1.0。
- `Zombie.cpp:1365-1372`：`UpdateZombieBungee` 在 `UpdateReanim` **之前**读 `mLoopCount`；`Reanimator.cpp:434` 的 float 累加决定何时到 1。
- 纯 warm（24fps，15帧）：float 63 次 update 到 1.00799918 → 与项目 double 一致（63 步）。纯 chilled（12fps）：float 125 次 →1.0000006 → 与项目一致（125 步）。**混合 warm→chilled 在 k=50..62 不一致**。

### 3.2 项目缺口

- `src\Actors\ActorInstance.cs:130`：`public double BungeeAnimProgress { get; set; }`。
- `src\Actors\BungeeComponent.cs:42-46`：`AnimWeight*24.0*0.01/15` 等为 double 十进精确步长（0.016 / 0.008）。`:259-266` 检查 `progress >= 1.0−1e−9`。
- 前 k 个 warm update 后项目 progress = `k*.016` 精确（k=50→0.8）；源 float 为 **0.799999535**（k=50）、0.815999508（k=51）、0.879999399（k=55）、0.959999263（k=60）、0.991999209（k=62）。之后加 chilled .008：源在双边界上略小，需多一次 update 才 ≥1.0f → 下一 tick 才见 loopCount。

### 3.3 双窗独立复现（`W5Review7MechProbe` H 段，`runs\w5rev7mech_scratch{800,1280}\run.log:213-216`，两窗逐字同值）

复现：真实 5-1 Battle（seed 20261213，row4 避开 G 段已种的 Snow Pea）→ spawn 真实 Z_21，置 AtBottom（alt0、StateTimer=0、elapsed=0、targetCol=8 空目标）→ `rt.Step()` 进入 Grabbing（entry tick = 第 1 个 warm update）→ 再 `rt.Step()` k−1 次 → 调**真实 bridge 路径** `bridge.ApplyChillToActor((int)hb.Handle, 1000, 0.4f)`（与 Snow Pea 命中调用同一入口；每次 apply=True 证明仍处可 chill 的 Grabbing）→ 数到 phase=Rising 的步数（entry Step 不计，与 A2 同口径）。源期望 = 以 float32 `mAnimTime` 在 C# 中逐 update 累加 `(double)0.01f*rate/15` 到 ≥1 的步数。

```text
log:214: R7M OBS H mismatches=k=50:project=75:source=76,k=51:project=74:source=75,k=55:project=70:source=71,k=60:project=65:source=66,k=62:project=63:source=64
log:216: R7M FAIL REVIEW7-MECH-01 FINDING: ... | mismatches=k=50:project=75:source=76,...
log:213: R7M OBS H mixed warm->chill: k=19 ... stepsAfterEntry=106 floatSourceSteps=106 | k=49 progAtChill=0.784 stepsAfterEntry=76 floatSourceSteps=76 | k=50 progAtChill=0.8 stepsAfterEntry=75 floatSourceSteps=76 | k=51 progAtChill=0.816 stepsAfterEntry=74 floatSourceSteps=75 | k=55 progAtChill=0.88 stepsAfterEntry=70 floatSourceSteps=71 | k=60 progAtChill=0.96 stepsAfterEntry=65 floatSourceSteps=66 | k=62 progAtChill=0.992 stepsAfterEntry=63 floatSourceSteps=64 | k=63 progAtChill=1.008 stepsAfterEntry=63 floatSourceSteps=63
```

（`R7M OBS` / `FAIL` 实际行号：OBS :213-214，FAIL :216（stderr 重印 :305），SUMMARY :229。）

| k（首次 chill 前的 warm update 数） | 项目 steps（double） | 源 steps（float） | 差 |
| --- | --- | --- | --- |
| 19 / 49 | 106 / 76 | 106 / 76 | 0 |
| **50** | **75** | **76** | **−1** |
| **51** | **74** | **75** | **−1** |
| **55** | **70** | **71** | **−1** |
| **60** | **65** | **66** | **−1** |
| **62** | **63** | **64** | **−1** |
| 63 | 63 | 63 | 0 |

按同一 float 模型全扫 k=1..63：差异恰为 **k=50..62 共 13 个值**（k≤49、k=63 一致）。

### 3.4 5-1 可达性与影响

- 5-1 chooser 池含 SNOW_PEA（本席真实选入并种在预置盆(0,2)，G1/G2 真弹命中成立；`src\Data\Levels\5-1.json` pool 33）。
- 弹丸可达性：`ActorInstance.cs:879-881` / `CombatDamage.cs:126`：Bungee 只在 `BungeePhase is 6 or 7`（AtBottom/Grabbing）受击；Grabbing(7) 可被 Snow Pea 命中。`LevelRuntime.Update.cs:604-610` 对 ChillTicks>0 的弹丸命中调 `combat.ApplyChillToActor(handle,1000,.4)`，随后 `ApplyChill` 使后续 tick `ChilledTicks>0` → 半速。
- 因此「AtBottom 全程没被 Snow Pea 打中，进入 Grabbing 后才首次命中」是可达状态（例如射手刚种下/冷却刚恢复、弹丸在 Grabbing 窗口内到达）。k=50..62 即进入 Grabbing 后 **第 50–62 个 warm update**命中（约 0.50–0.62 s，窗口 0.12 s）。
- 影响：`BungeeComponent.cs:259-266` 提前 1 tick `LiftTarget` → `FOLEY_FLOOP`（`:349-358`）、植物 `OnBungeeState=RisingWithBungee`、Bungee 转 Rising 不可再被击、Rising/DieNoLoot 时间线全部提前 1 tick（0.01 s）。是 100Hz 可观测的 G2 时序差，不是单纯渲染/精度噪声。

### 3.5 修复方向（打回要求）

把 `BungeeAnimProgress` 改为 `float`（或每次赋值时显式 `(float)`），步长照源用 double 计算再转回 float：`progress = (float)((double)progress + (double)0.01f * rate / frames)`（或 `progress += (float)((double)0.01f*rate/frames)` 在 float 语义下等价；关键是每一步按源 float→round→float 累加与阈值 1.0f）。并加回归：真实 Grabbing 进入后第 k−1 个 warm Step 后 `bridge.ApplyChillToActor(handle,1000,.4)==true`（k=50/51/55/60/62），数到 Rising 的步数应为源值（76/75/71/66/64）；纯 warm 63、纯 chilled 125、k=49 76、k=63 63 也应保持。

## 4. 本轮新方法 / 零其它新问题

1. chilled × Diving（anim_drop）、chilled cargo-drop Diving（anim_raise 36→18）、chilled 自然落地 393 tick 首帧 `.506`（C1/C2/D1）。
2. chill 在 Grabbing 中途到期（E1）：到 0 当 tick 增量 .008→.016，无残留。
3. 真实 Snow Pea 实弹（不是只调 `ActorSimulation.ApplyChill`）：选卡/种盆/真实 Projectile 命中/后续 cursor（G1/G2）。项目 tick 顺序 `Bridge.Tick`（`LevelRuntime.Advance.cs:83`）→ `UpdateBattle→UpdateProjectiles`（`LevelRuntime.Update.cs:61,604-610`）与源 `Board.cpp:4981-5025` plant→zombie→projectile 同序。
4. 真实 `IceBlastComponent.HitIceTrap` 相位矩阵（F1–F11）及冻结中 progress/StateTimer/blend/解冻 rate。
5. **float32 源精度逐 update 复算**（本节新 FAIL）；纯 warm/chilled 与项目 double 相同，混合窗口不同。
6. 全量 Core 1927/0、R49 双窗 90/0 同 digest `9C054AD5209480E2` len1068、两静态门禁 PASS；warm blend/timer 无回归。

**除 REVIEW7-MECH-01 外未发现其它新 FAIL。**

## 5. 非阻断观察 / 残余

- **default offset tie 仍在（历轮 residual）**：`ZombieEffectZ(validGrabbing, offset=1)` 仍与 `BungeeTargetZIndex(row)` 同带宽（row2 均 254）；5-1 可达调用未走该默认 offset，无变化。
- **音频**：双窗 `--mute` 真窗，未做扬声器听感/波形；R62 diff 不涉及 foley/音乐 cue 名称、样本、调度、共享 RNG 或限流代码。本席实测音频/RNG 相关：真实 Snow Pea 首 hit 后 `frozen` cue 恰 1 次（再次不重复）、AtBottom 新冻 1 次、已 chill Diving 再 HitIceTrap 额外 cue 0、非 AtBottom 不再错误 `TakeDamage(20)`。未发现新音频顺序问题；不宣称全量音频逐项重扫。
- **范围**：只验 W5-M1 / 5-1；5-5 BungeeBlitz、Umbrella/HitOuchy、RoofCleaner owned path、5-2..5-10 不在本席范围。`validate-data` / 1-1 selftest / golden / CapabilityReport 本轮未由本席重跑（数据席负责），不写成绿。
- **已复跑**：`git diff --check` exit0；写本文前 `git status --short` 仅三个他席/本席未跟踪 docs 报告；HEAD 未动。
- **H 段首试（row2）被 G 段已种的 Snow Pea 实弹污染**（apply=False/progress 被提前 chill），已改 row4 重跑——本报告只引用 row4 的干净 H 行（k=19/49/50/51/55/60/62/63 全部 apply=True、progAtChill=k*.016）。

## 6. 复现命令 / 证据索引

```powershell
# 作者探针双窗（本席 fresh tag）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev7mech_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev7mech_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild
# Core / 静态门禁
dotnet test D:\all\项目\PVZGodotZP\tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo
pwsh D:\all\项目\PVZGodotZP\tools\fidelity\CoordinateGate.ps1
pwsh D:\all\项目\PVZGodotZP\tools\fidelity\LevelIdGate.ps1
# 外置独立 scratch（只在 work\w5-review7-mech-r141\scratchproj 新增 W5Review7MechProbe.cs/.tscn；不属被审仓库）
dotnet build D:\all\项目\DSH工作区\work\w5-review7-mech-r141\scratchproj\PVZGodotZP.csproj -c Debug --nologo /clp:ErrorsOnly
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review7-mech-scratch.ps1 -Tag w5rev7mech_scratch800 -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review7MechProbe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review7-mech-scratch.ps1 -Tag w5rev7mech_scratch1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review7MechProbe.tscn -TimeoutSec 600 -NoBuild
```

- 主仓 fresh：`D:\all\项目\DSH工作区\runs\w5rev7mech_800\run.log`、`...\w5rev7mech_1280\run.log`（均 90/0；R62 新断言 :295-296；VALUES :496；digest :257/:497；SUMMARY :680）。
- 独立 scratch：`D:\all\项目\DSH工作区\runs\w5rev7mech_scratch800\run.log`、`...\w5rev7mech_scratch1280\run.log`（双窗 25 pass / 1 fail，exit1 是 finding 期望门；R7M 行 :160-216；H 段 :213-216；SUMMARY :229）。
- 外置副本与探针：`D:\all\项目\DSH工作区\work\w5-review7-mech-r141\scratchproj\src\Dev\W5Review7MechProbe.cs`（.tscn 同目录；未执行于被审仓库）；runner `work\r142-review7-mech-scratch.ps1`。
- 原版引用（相对 `work\pvz_research\_src\PvZ-Portable\src\`）：`Lawn\Zombie.cpp:1153-1168,1234-1250,1252-1290,1292-1339,1341-1400,2898-2910,4311-4402,4583-4633,6596-6702,7526-7544,8065-8086,8380-8429,8107`；`Lawn\Projectile.cpp:239,283,459`；`Lawn\Plant.cpp:4204-4225`；`Lawn\Board.cpp:4981-5025,5659-5719`；`PvzpLib\Reanimator.h:55,195`；`PvzpLib\Reanimator.cpp:427-464`。
- 项目行号（HEAD 674c92b）：`src\Actors\BungeeComponent.cs:34-46,196-284,310-329,349-358`；`src\Actors\ActorInstance.cs:114-130,879-881`；`src\Actors\CombatDamage.cs:122-130`；`src\Presentation\Actors\PlantZombieActors.cs:2722-2726,2755-2833`；`src\Actors\NightPlantComponents.cs:232-274,288-430`；`src\Actors\ActorSimulation.cs:284-303,1090-1097`；`src\Level\LevelRuntime.Advance.cs:83`；`src\Level\LevelRuntime.Update.cs:61,604-610`；`src\Dev\R49W5M1Probe.cs:638-711`；`tests\PVZGodotZP.Core.Tests\FreezeIceR118Tests.cs:167-183`。

**本轮判定：机制 / 音频席位 FAIL（1 个新的低严重度 FAIL = REVIEW7-MECH-01；R62 两项修复独立复现通过）。**
