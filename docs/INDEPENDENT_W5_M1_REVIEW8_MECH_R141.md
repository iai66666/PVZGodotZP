# W5 M1 第八轮独立验证 — 机制 / 音频（R141）

> 独立只读验证代理：fresh `w5-review8-mech`；Timeline：tree=`tree-e9fc03cd373e4dd5`，task=`w5-review8`。
> 项目：`D:\all\项目\PVZGodotZP`；开工 `git status --short` 为空，HEAD=`4c136ef02fb181fce2e7711e9760fba901cabe2a`（4c136ef，R64 float32 BungeeAnimProgress）。本席未改 production/test、未 commit；仓库内只新增本报告。外置 scratch、探针、日志在 `D:\all\项目\DSH工作区\work\w5-review8-mech-r141` 与 `runs\w5rev8mech_*`，不属被审仓库。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。
> 环境：Windows 真实窗口（非 headless），`--mute`，隔离 APPDATA/profile，seed=20261213，en，800×600 / 1280×720 `-Wide`（visible=1066×600），无 HD。已读 FIDELITY_GATES、USER_BUG_LEDGER、WORLD5_SCOPE、W5_M1_R49/R50/R52/R54/R56/R58/R60/R62/R64 及前七轮三审 21 份报告。

## 0. 结论（先给 lead）

**FAIL（第八轮机制/音频席新增 1 个低严重度 G2 项 REVIEW8-MECH-01）。R64 的 float32 mixed warm→chilled 修复本席已独立复验成立，R62/R60 主路径与 natural Bungee 音频 cue 未发现回归。**

| 编号 | 严重度 | 结果 | 摘要 |
| --- | --- | --- | --- |
| **REVIEW8-MECH-01** | 低（G2，1 个 100Hz tick；非肉眼明显） | **新 FAIL（800/1280 逐字同值）** | R64 使 `BungeeAnimProgress` 成为正确逐 update 舍入的 float，但对 **REANIM_LOOP** 漏了源 `while (mAnimTime >= 1.0f) mAnimTime -= 1.0f` 的每圈约简；项目改为一直无界累加、显示时 `progress - floor(progress)`。真实 Z_21 暖态 AtBottom 入场后第 **124** tick：源 `mAnimTime=1.78813934e-06`、`GetFrameTime` before=**0**；项目 progress=**1.99999809**、norm=**0.999998093**、Cursor=**18.9999008**、`CurrentGlobalFrame=18`。冷态从落地起就 chilled 时，第 **248** tick 反向：源 `mAnimTime=0.999997556`、before=**18**；项目 progress=**2.00000548**、norm=**5.48362732e-06**、Cursor=**0.000104188919**、frame=**0**。每一条路径仅 1 tick，但游标/帧身份不等价。 |

**严重度口径**：`anim_idle` 33 轨逐轨按缺失字段继承上一帧解析后，frame0 与 frame19 的 (x,y,kx,ky,sx,sy,f,a,image) **完全一致**。因此上述边界帧差的实际姿态差极小，本席不声称有肉眼大跳；它是 G2 的 source `mAnimTime`/cursor/rate 逐 tick 对等偏差，与前几轮 1 tick 精度问题同类，按门禁任一处不等价即 FAIL 记为低严重度。

| 本轮实测基线 | 结果 | 证据 |
| --- | --- | --- |
| 作者 `R49W5M1Probe` 800×600 fresh（含 build） | exit0，**91 pass / 0 fail**；VALUES pass80/fail0；battle digest `9C054AD5209480E2` len1068 | `runs\w5rev8mech_800\run.log:15,500,501,684` |
| 作者探针 1280×720 `-Wide -NoBuild` | exit0，**91 pass / 0 fail**；visible=1066×600 window=(1280,720)；同 VALUES、同 digest | `runs\w5rev8mech_1280\run.log` 同行号 |
| Core 全量 `--no-build` | **1928 passed / 0 failed** | `work\w5-review8-mech-r141\core.log` |
| CoordinateGate / LevelIdGate | **PASS 202 files / PASS 183 files** | 同上目录 `coordinate.log`、`levelid.log` |
| 外置独立 `W5Review8MechProbe` 800 / 1280 | 双窗 **7 pass / 2 fail**；2 fail = B1 warm 124 tick 与 B3 chilled 248 tick，**同一根因** | `runs\w5rev8mech_p800c\run.log:224-240,253`；`runs\w5rev8mech_p1280c\run.log` 同位置，逐字同值 |

本席换了方法，不是重数作者 pass：用外置 HEAD 副本 + 自写 `W5Review8MechProbe`，以**独立转录的 C++ float32 模型**逐 tick 对照真实 `LevelScene/LevelRuntime/ActorSceneBridge` 的 Z_21（含 `ApplyChillToActor` 实际桥入口、真实 `Cursor/CurrentGlobalFrame`），并新加长于 R64 单测的 REANIM_LOOP 两圈边界、冷态落地与 cue 顺序。源码 hash：`BungeeComponent.cs`=`AF23C68D...9207DC`，`ActorInstance.cs`=`E621F3D9...7C00B0`，`actors.json`=`1827533A...E87DC`，`5-1.json`=`3E1D9977...C048D8`。

## 1. R64 REVIEW7-MECH-01 复验 — PASS（真实 bridge 全扫 k=1..63）

### 1.1 源语义与实现

- PvZ `PvzpLib\Reanimator.h:55`：`constexpr const double SECONDS_PER_UPDATE = 0.01f;`（double 值=(double)0.01f，不是十进制0.01）；`:195` `float mAnimTime;`。
- PvZ `Reanimator.cpp:434`：`mAnimTime += SECONDS_PER_UPDATE * mAnimRate / mFrameCount;`——double RHS 加回 float；`:459-463` ONCE_AND_HOLD 达 >=1 置 loopCount=1 并 clamp1。`Zombie.cpp:1365-1372` 在 UpdateReanim **之前**看 `mLoopCount>0`。
- 项目 HEAD `src\Actors\ActorInstance.cs:114-130` `BungeeAnimProgress` 已 float；`src\Actors\BungeeComponent.cs:42-56` `SecondsPerUpdate=0.01f`、`AnimRate=warmRate*0.5f`、`AdvanceAnim=(float)((double)progress+(double)SecondsPerUpdate*AnimRate/frames)`；`:271` Grabbing 阈值严格 `>=1.0f`。与源单 update 舍入形式一致。

### 1.2 本席实跑（非 Core 单测、非只转述作者）

外置 scratch `work\w5-review8-mech-r141\scratchproj` 从 HEAD 副本同步 `src`/`assets_local`，仅加 `src\Dev\W5Review8MechProbe.cs/.tscn`。真实 5-1 seed20261213 选卡到 Battle，`Bridge.Spawn(Z_21)`，置合法 AtBottom/empty col8，`rt.Step()` 入场 warm；再 k−1 个 Step；调真实 `bridge.ApplyChillToActor(handle,1000,.4f)`；数到 Rising。**k=1..63 全部 applied=true、pre-chill `BungeeAnimProgress` 与 reference 逐位相等、stepsAfterEntry 全等**。两窗同值；日志原文（`p800c:225`）：

```text
R8M PASS A1 R64 exhaustive k=1..63 through real LevelScene/Bridge/ApplyChill:
actual Grabbing exit steps and pre-chill BungeeAnimProgress equal independent float32 source model for every k
| mismatches=none notApplied=[]
```

| k（entry 前 warm updates 含入场） | 实测 / 参考 stepsAfterEntry | 实测 pre-chill progress = srcWarm（float 显示G9） |
| ---: | ---: | --- |
| 49 | 76 / 76 | 0.783999562 |
| **50** | **76 / 76** | **0.799999535** |
| **51** | **75 / 75** | **0.815999508** |
| **55** | **71 / 71** | **0.879999399** |
| **60** | **66 / 66** | **0.959999263** |
| **62** | **64 / 64** | **0.991999209** |
| **63** | **63 / 63** | **1.00799918** |

R64 的 k50..62 早1 tick 已消失；k1..49/63 也无不一致。结论：**REVIEW7-MECH-01 关闭**。

## 2. 新 FAIL — REVIEW8-MECH-01：REANIM_LOOP 漏源每圈 float 减法，边界游标/帧身份差1tick

### 2.1 原版证据

PvZ `Reanimator.cpp:433-447`：
```cpp
mLastFrameTime = mAnimTime;
mAnimTime += SECONDS_PER_UPDATE * mAnimRate / mFrameCount;
if (mAnimRate > 0) switch (mLoopType) {
 case REANIM_LOOP:
 case REANIM_LOOP_FULL_LAST_FRAME:
   while (mAnimTime >= 1.0f) { mLoopCount++; mAnimTime -= 1.0f; }
   break;
 ...
}
```
即源 mAnimTime 是 [0,1) 的 float，每圈以 float 减法约简，误差路径是「先加→比较→逐圈减1.0f」；不是保留总圈数后显示时再取小数。`GetFrameTime`（`Reanimator.cpp:908-928`）：`aAnimPosition = mFrameStart + mAnimTime*(mFrameCount-1)`，`floor` 为 before 帧。Bungee 真正用 REANIM_LOOP 的 clip：`anim_drop`（Initialize `Zombie.cpp:328` 24fps）、`anim_idle`（BungeeLanding `:1336` blend5/24fps，`mAnimTime=.5f` at `:1337`）；Grabbing/Rising 以及 cargo Diving 的 anim_raise 是 ONCE_AND_HOLD，所以 R64 的 k 单圈测试覆盖不到 LOOP 约简。

### 2.2 项目缺口

- `src\Actors\BungeeComponent.cs:54-56` `AdvanceAnim` 只做 float32 加法，**无 while 减法**；`:215,240-242,248,264,292` 的 Cutscene/Diving drop、AtBottom idle 路径均把不断增长的整数圈数留在 `BungeeAnimProgress`。
- `src\Presentation\Actors\PlantZombieActors.cs:2761-2785`：`bungeeLoopNorm = bungeeAnimTime - MathF.Floor(bungeeAnimTime)`，然后交给 `SeekSnorkelBodyFrame` → `ReanimPlayer.SeekFramePosition`（`ReanimPlayer.cs:511-520`）→ `Cursor`/CurrentGlobalFrame(`:598-606`)。无界进度的小数部分通常在数值上接近源已约简值，但在圈末边界由于两条 float 运算路径的舍入不同，会落到错误的整数帧一侧。
- 另 `Reanimator.cpp:459-463` ONCE_AND_HOLD 达>=1会把 `mAnimTime` clamp 到1.0f；项目在 Rising/`anim_raise` 等完成后的 progress 仍继续增长（presentation clamp 到1，所以本席不单列其可见 FAIL）。这同属「属性不是源 mAnimTime 语义」；主阻断证据是上一段的 LOOP 帧身份差。

### 2.3 双窗真实运行复现（800×600 /1280×720 逐字同值）

探针是真实 5-1 Battle、真实 Bridge.Spawn(Z21)、Engine.TimeScale=0、真实 `rt.Step()`；自然落入 AtBottom 的 T0 实读 `progress=0.512000024, blend=4`；源模型从 `mAnimTime=.5f` 入场同 tick UpdateReanim 开始，按每步 `(float)((double)t+(double)0.01f*rate/frames)` 累加并**每步 while(t>=1)t-=1f**。

**A. warm AtBottom（没有任何 chill，5-1 每个无 cargo 的自然 Bungee 都走）**：T0 后把 StateTimer 只作保持仍处在 AtBottom，再连续 124 个 100Hz Step。原始日志 `runs\w5rev8mech_p800c\run.log:227-228`（1280 同）：

```text
R8M FAIL B1 ... phase=6 progress=1.99999809 sourceWrapped=1.78813934E-06
  projectNorm=0.999998093 cursor=18.9999008 actualFrame=18 sourceFrame=0
  t0=0.512000024 t0Blend=4
R8M OBS warm-loop tickAfterEntry=124:srcM=1.78813934E-06:projP=1.99999809:
  projNorm=0.999998093:srcFrame=0:actualFrame=18:cursor=18.9999008:clip=anim_idle
```

即：源 `GetFrameTime` 的 before=0（`floor(.000001788*19)=0`）；项目实际 `CurrentGlobalFrame=18`（`CurrentAnimation.StartFrame=0`，从实际 Body 读），Cursor 18.9999008（被 Seek 的19−0.0001上限钳到18.9999）。项目 frame18→19 的插值权重几乎全在19，源 frame0→1 几乎全在0；由于 `anim_idle` frame19 与 frame0 解析后同姿，插值差异极小，**因此严重度低**；但帧身份、cursor、mAnimTime 三个 state 都差一 tick，非只字段命名。

**B. chilled-from-landing AtBottom（5-1 真有 Snow Pea/Ice Shroom 可及；本席用生产共享 ApplyChill，与 R7 验证同一入口）**：另一只真实 Z21 自然落地 T0=.512000024；`ActorSimulation.ApplyChill(1000,.4f)=true`；再248个Step（期间 chilled 仍>0，实际 Body.Speed=1）。原始日志 `p800c:232`：

```text
R8M FAIL B3 ... applied=True mismatchingFrameTicks=1
  tickAfterEntry=248:srcM=0.999997556
  projP=2.00000548:projNorm=5.48362732E-06
  srcFrame=18:actualFrame=0:cursor=0.000104188919:clip=anim_idle:speed=1
```

源 before=18（19×.999997556=18.9999536）；项目 before=0（19×.00000548≈.000104）。与 warm 的边界方向相反；同样只有这1 tick，frame0==frame19 使实际姿态差很小。

**结论/打回要求**：`BungeeAnimProgress` 不只是要 float32 步长，还要在 **REANIM_LOOP** 每条 Update 路径复刻源的 while 约简（float 逐圈 `-=1.0f`）；不能只靠 presentation 的 `-floor` 取小数，因为舍入路径不同。建议抽 `AdvanceLoopAnim`：float 加法后 `while (p >= 1f) p -= 1f`，仅 Diving/no-cargo anim_drop、AtBottom anim_idle、Cutscene preview anim_drop 使用；ONCE_AND_HOLD 按源 `>=1→=1f` clamp。补回归：真实 bridge warm AtBottom 第124 tick `CurrentGlobalFrame==0/Cursor≈3.6e-5`；chilled-from-landing 第248 tick frame18；纯 warm63、纯 chilled125、R64 k1..63 全部保持。修后仍按 FIDELITY_GATES §4 三席 fresh 复验。

## 3. chilled / blend / 层序主链复验

| 前轮项 | 本轮结果 | 独立证据（非只转述作者） |
| --- | --- | --- |
| R64 float32 k49..63 | **PASS** | §1，真实 bridge 全1..63；不是只跑仓库Core。 |
| R62 chilled AtBottom 速率 / Grabbing125 | **无回归** | 本席 scratch C1 真实自然落地后 ApplyChill：6个Step progress=[.518000007,.523999989,.529999971,.535999954,.541999936,.547999918]，与 float32参考逐位相等；blend[3,2,1,0,0,0]；Body.Speed全1；timer294，phase6。A全扫同时证 warm→chill 路径正确。作者 fresh R49 line295-296 双窗也仍过（125t/暖63、Rising Speed1.5）。 |
| R60 blend 入场同 tick & 冰冻仍扣 | **无回归** | 本席 scratch B warm T0实际 progress .512000024/blend4；C2另只真实Z21落地后置IceTrapTicks300：6次Step progress恒.512000024、timer300、phase6、blend[3,2,1,0,0,0]；作者 fresh R49 line293 双窗仍打印 frozen[3,2,1,0,0,0]、thaw .524、Grab entry19/.016、next18/.032,17/.048。 |
| R62 CanBeFrozen只AtBottom | **无回归** | HEAD R64 diff 未改 NightPlantComponents/CanBeFrozen；作者 fresh R49 line295-296 双窗 CanChillD/A/B=True/True; CanFreezeD/A/B=False/True 与 Grabbing False仍过。本席本轮未另写 HitIceTrap 全相位矩阵（R7已有；本轮低严重度新项不依赖它）。 |
| R58/R60 层序/row0/纸靶/粒子 | **未见新回归** | R64 仅改 ActorInstance.cs/BungeeComponent.cs + probe/CoreTest/docs，未触 RowBandZ/ActorRenderOrderRules/LevelLayerZ/GroundShadowLayer/LevelScene。作者 fresh R49 line181,184,293,335,338,344,345,679,683 双窗仍过；关键值 stageEff−20、row0 preview shadow diff1557/2238、row0 body diff3410/4923、row0 Z01 shadow diff1058/1550、initial Bungee sprite diff6496/9388、grab iceZ253<target254、init hit196/init thaw197 等。**本席未写独立层序探针；这里只确认原断言fresh通过且R64 diff无层代码变更，不宣称重做了像素级独立层审。** |
| 5-1 data/cap/reward/宽屏 | **保持** | 作者 fresh R49 双窗同VALUES：potCount25、cabbageHit230、shield1100、bungeeWaves[5,9]、sky2、releasedDrops1、awardSeedFLOWER_POT、savedLevel42、hasFlowerPotTrue；battle digest同`9C054AD5209480E2`。Core/两门禁fresh过。 |

## 4. 音频复验（真实 cue 路径，--mute）

本席 scratch 在未改任何生产文件下读取真实 LevelRuntime.Audio.CueLog：

1. **自然 Z_21 俯冲至 AtBottom**（无 cargo，diveSteps=377）cue log 原文只有 `[grassstep,bungee_scream]`：`grassstep`索引0一次，`bungee_scream`索引1一次；Diving→DivingScreaming后未重复scream（CueLog原文 `runs\w5rev8mech_p800c\run.log:238-239`）。对照 `Zombie.cpp:1348-1355,1294-1298` 与项目 `BungeeComponent.cs:299-320`，未发现顺序/次数新偏差。
2. **真实预置花盆的 AtBottom→Grabbing→Rising**：把一只已自然俯冲的 Z21 有效目标对准 col0,row2 的真实预置 FlowerPot，`rt.Step()` 进入Grabbing、`grabbed=true`；等待实际 warm63步到Rising，cue log 仅 `[floop]`一次，无额外scream/grassstep（`p800c:240`）。对照 `Zombie.cpp:1252-1273` BungeeLiftTarget Play anim_raise → 有植物才 FOLEY_FLOOP；一致。
3. R64 diff 无 cue/音频/RNG改动；双窗 `--mute` 未做扬声器听感/波形，不宣称全量音频全扫通过。本轮**未发现新音频 FAIL**。

## 5. 非阻断观察 / 诚实边界

- **冻结时 Body.Speed 字段**：C2实读冻结6 tick `Body.Speed=2.0`（暖态 base24/12fps），源 `UpdateAnimSpeed` 在 immobilized 时会将 mAnimRate设0。但项目 `AutoAdvance=false` 且Bungee visual由已停住的progress seek驱动，实测progress/cursor/timer均不动（有效推进率0，R60语义正确）。这是表示层倍率字段未随冻结归零，当前无可达的推进/渲染后果，不另列FAIL；若返修可顺手在视觉 rate 计算对 `IceTrapTicks>0` 给0。
- 前轮 residual：`ZombieEffectZ(validGrabbing, offset=1)=254` 与 paper target254同band、initial effect忽略offset；本席未发现5-1可达新caller，仍非本轮FAIL。
- 5-2..5-10、5-5 BungeeBlitz、5-7 Umbrella/HitOuchy、butter immobilize、RoofCleaner cache像素、全W1–W4逐帧/全部旧probe不在本轮范围，未冒称通过。未重跑validate-data/selftest/golden/CapabilityReport（本轮只跑Core/两gate/R49双窗/独立scratch双窗；不把未跑写成绿）。
- 本席新增问题范围严格：R64修复本身PASS；新FAIL是R64/前轮未覆盖的REANIM_LOOP约简，不是把已经过项的PASS翻案。

## 6. 复现命令 / 证据索引

```powershell
# 作者探针双窗（本席 fresh，主仓HEAD 4c136ef；800含build）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev8mech_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev8mech_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild
# Core/门禁（本席 fresh）
dotnet test D:\all\项目\PVZGodotZP\tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo
pwsh D:\all\项目\PVZGodotZP\tools\fidelity\CoordinateGate.ps1
pwsh D:\all\项目\PVZGodotZP\tools\fidelity\LevelIdGate.ps1
# 外置独立 scratch（只在副本 src\Dev 加 W5Review8MechProbe.cs/.tscn，不属被审仓库）
dotnet build D:\all\项目\DSH工作区\work\w5-review8-mech-r141\scratchproj\PVZGodotZP.csproj -c Debug --nologo /clp:ErrorsOnly
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review8-mech-scratch.ps1 -Tag w5rev8mech_p800c -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review8MechProbe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review8-mech-scratch.ps1 -Tag w5rev8mech_p1280c -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review8MechProbe.tscn -TimeoutSec 600 -NoBuild
```

- 主仓 fresh 作者探针：`D:\all\项目\DSH工作区\runs\w5rev8mech_800\run.log`（91/0；15 window，500 VALUES，501 digest，684 SUMMARY；build在同目录）、`...\runs\w5rev8mech_1280\run.log`（同值）。
- 本席外置独立探针：`work\w5-review8-mech-r141\scratchproj\src\Dev\W5Review8MechProbe.cs/.tscn`（只在该副本）；runner `work\r142-review8-mech-scratch.ps1`；最终日志 `runs\w5rev8mech_p800c\run.log` 与 `runs\w5rev8mech_p1280c\run.log`（各7 pass/2 fail=同根B1/B3；R8M行第160/224/225/227-240/253；1280同位置逐字同值；scratch构建0error）。
- 基线日志：`work\w5-review8-mech-r141\core.log`（1928/0）、`coordinate.log`（PASS202）、`levelid.log`（PASS183）。
- 原版引用相对 `work\pvz_research\_src\PvZ-Portable\src\`：`PvzpLib\Reanimator.h:55,195`；`PvzpLib\Reanimator.cpp:427-463,908-928`；`Lawn\Zombie.cpp:304-342,1153-1168,1234-1290,1292-1400,4311-4402,4560-4641,6591-6702,7384-7424,8065-8086,8380-8429`。项目引用（HEAD4c136ef）：`src\Actors\ActorInstance.cs:114-130`；`src\Actors\BungeeComponent.cs:34-56,209-297,299-320`；`src\Presentation\Actors\PlantZombieActors.cs:2755-2833`；`src\Presentation\Reanim\ReanimPlayer.cs:511-520,598-606,1829-1846`。
- `anim_idle` frame0==frame19 证据：`assets_local/generated/startup_slice/reanim/json/Zombie_bungi.json`，按 `src\Presentation\Reanim\ReanimDefinitionLoader.cs:65-104` 的 sparse 继承解析后33轨逐属性相等；该 JSON `animations.anim_idle.frame_count=20`。

**最终判定：第八轮机制/音频席 FAIL — 新增低严重度 REVIEW8-MECH-01（REANIM_LOOP 约简漏实现，暖/冷两个边界各1tick游标/帧身份差），R64 float32 mixed warm→chilled 修复与其余已检主链成立。**
