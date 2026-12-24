# W5 M1 第九轮独立验证 — 机制 / 音频（R141）

> 独立只读验证代理：fresh `w5-review9-mech`；Timeline：tree=`tree-e9fc03cd373e4dd5`，task=`w5-review9`。
> 项目：`D:\all\项目\PVZGodotZP`；开工 `git status --short` 为空，HEAD=`f466c9b3ef4f7b692d592cb88349d6e86a70ffa6`（f466c9b，R66「float32 REANIM_LOOP wrap via while>=1; ONCE_AND_HOLD clamp, 299-tick oracle」）。本席未改 production/test、未 commit；仓库内只新增本报告。外置 scratch、探针、日志在 `D:\all\项目\DSH工作区\work\w5-review9-mech-r141` 与 `runs\w5rev9mech_*`，不属被审仓库。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。
> 环境：Windows 真实窗口（非 headless），`--mute`，隔离 APPDATA/profile，seed=20261213，en，800×600 / 1280×720 `-Wide`（visible=1066×600），无 HD。已读 FIDELITY_GATES、USER_BUG_LEDGER（§6 V0–V9）、WORLD5_SCOPE、W5_M1_R49/R50/R52/R54/R56/R58/R60/R62/R64/R66 及前八轮三审 24 份报告。

## 0. 结论（先给 lead）

**PASS（机制/音频席位）：0 个新 FAIL。R66 关闭 REVIEW8-MECH-01 / REVIEW8-VIS-01（REANIM_LOOP wrap），并进一步验证了 R66 同时补的 ONCE_AND_HOLD clamp 与长跑多次回绕。** 未发现 R66 引入的回归，也未在本次范围找到其它可定位新机制/音频 FAIL。

| 前轮项 | 本轮判定 | 独立证据（非只转述作者） |
| --- | --- | --- |
| **REVIEW8-MECH-01 / REVIEW8-VIS-01** REANIM_LOOP 未按源逐圈 float 减法约简 | **PASS（关闭）** | 外部独立探针真窗：自然落地 warm T0 `.512000024` 后 **1000** 个真实 `rt.Step()` 逐 tick bit-equal 源 float32 add→while(−1.0f) 模型、逐 tick 实际 `CurrentGlobalFrame` 等于源 before 帧，**0/1000** 不匹配；warm t124 `m=1.78813934e-06 (0x35F00000)`、frame0（旧 unbounded 会到 frame18）。chilled-from-landing 再 **1200** tick（含 ChilledTicks 到期）**0/1200** 不匹配；chilled t248 `m=.999997556 (0x3F7FFFD7)`、frame18。完整自然 Diving 380 tick（10 次回绕）**0** 不匹配。作者 R49 双窗 92/0 与独立探针双窗 13/0 一致。 |
| **R66 附带 ONCE_AND_HOLD clamp** | **PASS（正确）** | 抓取 warm 全 tick `min(prev+.016,1.0f)` bits 逐一相等；末尾 `1.0f (0x3F800000)`、last frame14；下一 tick 才 Rising 且 `anim_raise` 首步 `.0276923068 (0x3CE2DAFA)`。Sky-drop cargo 的 Diving `anim_raise` 200 tick 中第 37 tick 起 clamp 1.0f 并保持 164 tick，帧恒 12；没有误 wrap。 |
| R64 float32 mixed warm→chilled / 纯 warm63 / 纯 chilled125 / R62 chilled / R60 blend / CanBeFrozen | 保持通过，未见回归 | Core 全量 **1929 passed / 0 failed**（含 R66 新测试）；作者 R49 双窗 **92 pass / 0 fail** 仍打印 R60/R62/R64 断言；R66 diff 未触 blend、chill、CanBeFrozen、层级、音频。 |
| 音频 | 未发现新 FAIL | 真实自然无 cargo 俯冲 cue 仍仅 `[grassstep,bungee_scream]` 各一次且顺序正确；真实预置花盆被抓后 63 更新起吊 `floop` 恰一次；空目标 Grab→Rise 无 `floop`；cargo 俯冲无 `grassstep`（200 tick 内 alt 3145→1545，未到 <1500 的 scream 阈值，未触发 scream，不是失败）。R66 生产 diff 不含任何 cue/music/RNG/音频改动。 |

**范围声明**：本席只裁决 W5-M1 5-1 的机制/音频与 R66 修复。未重跑 W1–W4 全量旧探针、validate-data、selftest、save golden、capability；未声听感/波形；5-2..5-10、5-5 BungeeBlitz、Umbrella/HitOuchy 不在本轮。

## 1. 本轮 fresh 实跑基线（不是转述作者）

| 检查 | 本轮实测 | 证据（`D:\all\项目\DSH工作区\`） |
| --- | --- | --- |
| 作者 `R49W5M1Probe` 800×600（含 build） | exit0，**92 pass / 0 fail**；VALUES pass=81 fail=0；digest `9C054AD5209480E2` len1068 | `runs\w5rev9mech_800\run.log:15,309,503-504,687`；tag `w5rev9mech_800` |
| 同上 1280×720 `-Wide -NoBuild` | exit0，**92 pass / 0 fail**；同 VALUES、同 digest | `runs\w5rev9mech_1280\run.log` 同行号；tag `w5rev9mech_1280` |
| Core 全量（`--no-build --nologo`） | **1929 passed / 0 failed**（15 s） | 本会话命令输出 |
| `tools\fidelity\CoordinateGate.ps1` / `LevelIdGate.ps1` | **PASS 202 files** / **PASS 183 files** | 本会话命令输出；`git diff --check` clean |
| 外部独立 `W5Review9MechProbe` 800×600 | exit0，**13 pass / 0 fail**（只住 scratch） | `runs\w5rev9mech_p800\run.log:160,162-164,166-168,170-172,174-176,179-182,184,197` |
| 同探针 1280×720 `-Wide` | exit0，**13 pass / 0 fail**；19 条 `R9M` 行去掉 tag/wide/out 后与 800 **逐字相同** | `runs\w5rev9mech_p1280\run.log` 同位置；SUMMARY :197 |

作者 R49 的 R66 行（双窗逐字同；`w5rev9mech_800/run.log:309`）：
```text
R49 PASS R66 REANIM_LOOP: real Z21 warm AtBottom 299 ticks & chilled-from-landing 299 ticks: every-tick BungeeAnimProgress == float32 add→while subtract1 source model and CurrentGlobalFrame matches model; ... | warm[p=0.100003526/src=0.100003526 timer=1 phase=6] t124:p=1.7881393E-06/src=1.7881393E-06 norm=1.7881393E-06 cursor=3.3974648E-05 frame=0 expectedFrame=0 clip=anim_idle; chilled[p=0.30599758/src=0.30599758 chilled=701 phase=6] t248:p=0.99999756/src=0.99999756 norm=0.99999475 cursor=18.9999 frame=18 expectedFrame=18 clip=anim_idle
```
`R49 DIGEST battle=9C054AD5209480E2 len=1068`（:257）与 `R49 SUMMARY tag=w5rev9mech_800 pass=92 fail=0`（:687）同实跑；1280 同。

## 2. 原版语义 → R66 实现逐点核对

### 2.1 源（PvZ）
- `PvzpLib\Reanimator.h:55` `constexpr const double SECONDS_PER_UPDATE = 0.01f;`（float 字面量拓宽为 double，值 `0.009999999776482582`）；`:195` `float mAnimTime;`。
- `PvzpLib\Reanimator.cpp:427-447` `Update()`：`mLastFrameTime = mAnimTime;` `:433`；`:434` `mAnimTime += SECONDS_PER_UPDATE * mAnimRate / mFrameCount;`（double RHS 加回 float）；`:440-446` `REANIM_LOOP / LOOP_FULL_LAST_FRAME: while (mAnimTime >= 1.0f) { mLoopCount++; mAnimTime -= 1.0f; }`，即每圈以 float 减法约简。
- `Reanimator.cpp:457-463` `REANIM_PLAY_ONCE_AND_HOLD`：`if (mAnimTime >= 1.0f) { mLoopCount = 1; mAnimTime = 1.0f; }`（不 wrap）。
- `Reanimator.cpp:908-928` `GetFrameTime`：`aAnimPosition = mFrameStart + mAnimTime * aFrameCount`，`floor` 为 before 帧；非 FULL_LAST_FRAME 的 aFrameCount = mFrameCount−1。
- `Lawn\Zombie.cpp` Bungee clip：`:328` spawn `anim_drop` LOOP@24；`:1159` cargo carrier `anim_raise` ONCE_AND_HOLD@36；`:1236` `anim_grab` ONCE_AND_HOLD blend20@24；`:1254` lift `anim_raise` ONCE_AND_HOLD@36；`:1330` cargo release `anim_raise` ONCE_AND_HOLD@36；`:1336-1337` AtBottom `anim_idle` LOOP blend5@24，`mAnimTime=0.5f`。`anim_drop/idle/grab/raise` 的 JSON frame_count 实测为 9/20/15/13（`Zombie_bungi.json`），与 R62/R66 的常量一致。
- Chilled 到期顺序（核对 R66 只读 Clock 时也验证）：`Zombie.cpp:4626-4632` 先 `mChilledCounter--`，到 0 马上 `UpdateAnimSpeed()`；`ApplyAnimRate:6640-6646` 冷速 ×0.5。项目 `ActorSimulation.Step` 先 `ChilledTicks--`（:302-303）再 `BungeeComponent.Tick`，与本轮 B1 的独立“到期 tick 用 warm 24”模型吻合。

### 2.2 R66 项目（HEAD f466c9b）
- `src\Actors\BungeeComponent.cs:55-56` `AdvanceAnim = (float)((double)progress + (double)SecondsPerUpdate * AnimRate(a, warmRate) / frames)`，`SecondsPerUpdate = 0.01f`（:48）。
- `:60-64` `AdvanceLoopAnim`：`var p = AdvanceAnim(...); while (p >= 1.0f) p -= 1.0f; return p;`。
- `:67-70` `AdvanceOnceAnim`：`p >= 1.0f ? 1.0f : p`。
- `src\Presentation\Actors\PlantZombieActors.cs:2765-2798` 删除了展示层 `progress - MathF.Floor(progress)`；LOOP 直接传 `bungeeAnimTime`（已被组件约简到 [0,1)），ONCE 读 clamp 后的 float。`SyncBungeeAux` 的 ARMS 也读同一 `normalized`（:2726）。

### 2.3 每条 Bungee 更新路径的分类（源码 loopType → 项目 helper）

| 路径（项目行） | 源 clip / loopType | R66 helper | 判定 |
| --- | --- | --- | --- |
| `TickPreview`（:224-233）Cutscene preview | anim_drop / LOOP @24 | `AdvanceLoopAnim` :230 | 代码逐句正确；独立探针本轮未单独测其 progress 回绕（作者 R49 的 chooser preview alt/clip 曲线仍 PASS，未将之冒充新实测） |
| Diving/DivingScreaming 无 cargo（:255-257） | anim_drop / LOOP @24 | `AdvanceLoopAnim` | 独立 C1 全 380 tick PASS |
| Diving/DivingScreaming cargo（:255-257） | anim_raise / ONCE_AND_HOLD @36 | `AdvanceOnceAnim` | 独立 E1 200 tick PASS |
| Diving 落地 AtBottom（:259-264） | anim_idle / LOOP blend5@24，.5 起 + 同 tick 1 update | `AdvanceLoopAnim` from 0.5f | 独立 A/B/C1 T0=.512000024 PASS |
| Diving 落地 cargo→Rising（:265-269） | anim_raise / ONCE_AND_HOLD @36 | `AdvanceOnceAnim` from 0 | 代码逐句；未另造 cargo 落地探针（R50/R66 范围外也不属新 FAIL） |
| AtBottom 等待（:279） | anim_idle / LOOP @24 | `AdvanceLoopAnim` | 独立 A1/B1 1000/1200 tick PASS |
| AtBottom→Grabbing entry（:272-278） | anim_grab / ONCE_AND_HOLD blend20@24 | `AdvanceOnceAnim` from 0 | 独立 D1 entry `.0159999989`，逐 tick PASS |
| Grabbing 等待（:286-293） | anim_grab / ONCE_AND_HOLD @24 | `AdvanceOnceAnim` | 独立 D1 逐 tick clamp PASS |
| Grabbing→Rising entry（:286-292） | anim_raise / ONCE_AND_HOLD @36 | `AdvanceOnceAnim` from 0 | 独立 D1 Rising entry `.0276923068` PASS |
| Rising（:295-300） | anim_raise / ONCE_AND_HOLD @36 | `AdvanceOnceAnim` | 代码逐句（ONCE clamp）；未单独跑完整 Rising 尾部（不阻断） |
| HitOuchy（:301-305） | anim_raise / ONCE_AND_HOLD? （源全树未找到写入该 phase 的位置，5-1 不可达） | `AdvanceOnceAnim` | 非 5-1 可达；仅代码核对 |
| Cutscene live（:306-310） | anim_drop / LOOP @24 | `AdvanceLoopAnim` | 非 5-1 可达（on-board 不进 CUTSCENE）；代码核对 |

`git grep\|diff`: R66 production 变更只有 `BungeeComponent.cs` 与 `PlantZombieActors.cs`；`AdvanceAnim` 只被上述三个 helper 调用，无其它 Bungee 进度写入遗留。R66 另改探针/Core test/docs。

## 3. 外部独立探针的新角度与原始证据（`W5Review9MechProbe`，只住 scratch）

外部复制 HEAD（`src` 全量同步），只在副本 `src\Dev` 加 `W5Review9MechProbe.cs/.tscn`；真实 `LevelScene` 5-1、真实 `LevelRuntime.Step()/Bridge`、seed 20261213、真窗；无 production 改动。探针自己转录 C++ 两层算术（float`mAnimTime`；double`SECONDS_PER_UPDATE=0.01f`；float add→while−1.0f；ONCE clamp 1.0f），不调用作者模型。另用 **Python 3.12 `struct` IEEE-754 float32 oracle** 复算同一算式，关键 bit 与 C# 探针逐位一致（`work\w5-review9-mech-r141\float32_oracle.txt`）。

### A. warm AtBottom 长跑到 1000 tick（12 次回绕）
自然 Diving（alt=8）→ `rt.Step()` 落地 T0=`0.512000024 (0x3F03126F)`；只把 `StateTimer=10000` 保持 AtBottom 以延长采样（不改动画/速率）。之后 1000 个真实 `rt.Step()` 每 tick：
- `BungeeAnimProgress` 的 float32 bits 与 oracle **0/1000 不等**；实际 `CurrentGlobalFrame−StartFrame` 与源 `floor(m*19)` **0/1000 不等**；
- t124 `p=1.78813934E-06 0x35F00000 frame=0 srcFrame=0 cursor=3.39746475E-05 clip=anim_idle`；
- t248 `0.488002479 0x3EF9DB76 frame=9`；t299 `0.100003526 0x3DCCCEA6 frame=1`；t1000 `0.512010038 0x3F031317 frame=9`，timer=9000、phase=6、wraps=12；
- 同一批数据上用旧“unbounded float + 展示 floor”模型复算，**恰有 1 个 tick（124）帧身份错**，与本轮修复后 0 错相对照，证明复验确实打到 REVIEW8 的原反例而非只数 pass。
原始：`runs\w5rev9mech_p800\run.log:162-164`（1280 同）。

### B. chilled-from-landing 1200 tick（含 ChilledTicks 到期的第 1000 tick）
自然落地 T0=`.512000024` 后真实 `Bridge.ApplyChillToActor(handle,1000,.4f)` 返回 true；保持 `StateTimer=10000`，连续 1200 个真实 `rt.Step()`。oracle 每 tick 按“落步后的 `ChilledTicks>0 ? 12 : 24`”选 rate（源 UpdatePlaying 同序，见 §2.1）：
- 每 tick progress bits 与 oracle **0/1200 不等**，实际帧 **0/1200 不等**；wraps=8；
- t248（仍在冷态）`p=.999997556 0x3F7FFFD7 frame=18 srcFrame=18 cursor=18.9999008 clip=anim_idle`；
- t299 `.30599758 0x3E9CABB7 frame=5`；
- 第 1000 tick（`ChilledTicks` 刚减到 0，warm 24）`p=.517993867 0x3F049B3F frame=9`；最终 t1200 `.917996407 0x3F6B01D0`、chilled=0、timer=8800、phase6；
- Python oracle 独算：chilled t999 `.505993843 0x3F0188D0` → warm t1000 `.517993867 0x3F049B3F`，与探针逐位同。
原始：`...p800\run.log:166-168`（1280 同）。

### C. 完整自然无 cargo Diving（不是 150 tick 截断）
真 `Bridge.Spawn(Z_21)` 随机初始 alt=3039、Diving → 380 个真实 `rt.Step()` 到 AtBottom；逐 tick：
- 每个 Diving tick 的 `BungeeAnimProgress` bits = `SourceAdvanceWrapped(m,24,9)`（**0** 不匹配）；`CurrentGlobalFrame−StartFrame = floor(m*8)`（**0** 不匹配）；`clip=anim_drop` 全程（**0** 不匹配）；跨 10 次回绕（t180 oracle `.799998164 0x3F4CCCAE frame=6` 等）；
- 落地 tick 直接等于 `AdvanceLoopAnim(0.5,24,20)=.512000024` 且 `clip=anim_idle`；
- 原始采样：step1 `p=.0266666654 0x3CDA740D frame0/0`；step75 `.999999225 0x3F7FFFF3 frame7/7`；step150 `.999998391 0x3F7FFFE5`；step300 `.999996722 0x3F7FFFC9`（此时 phase=5 DivingScreaming、clip 仍 anim_drop）；step374 `.973329246 0x3F792C1B`、alt47；landing phase6 alt0 exp=.512000024。
原始：`...p800\run.log:170-171`（1280 同）。

### D. Grabbing ONCE_AND_HOLD clamp（warm，逐 tick）
AtBottom(空目标 col8,row2,timer0) 真实 Step 进入 Grabbing：
- entry `p=.0159999989 0x3C83126E clip=anim_grab`；
- 逐 tick `p = min(prev+.016,1.0f)` bits 全等（0 不匹配），`CurrentGlobalFrame−StartFrame = floor(p*14)`、clip=anim_grab 全等（0 不匹配）；
- 第 62 个后继 tick：`p=1.0 0x3F800000 frame=14 srcFrame=14 cursor=14 clip=anim_grab`（源 ONCE_AND_HOLD 的 mAnimTime=1.0，before=14 最后帧）；
- 下一 tick（stepsToRising=63）phase=Rising，entry `p=.0276923068 0x3CE2DAFA clip=anim_raise frame=0`；空目标全程 cues=[]（无 floop）。
原始：`...p800\run.log:174-176`。

### E. cargo Diving 的 anim_raise ONCE_AND_HOLD 长保持（新角度）
真 `Bridge.Spawn(Z_21)` + 真 `Bridge.Spawn(Z_01)`，调用生产 `BungeeComponent.BungeeDropZombie(carrier,dropped,4,2,bridge)`（carrier alt=3145；与 sky-drop 同一绑定函数），200 个真实 `rt.Step()`：
- 逐 tick progress bits = `SourceAdvanceClamped(p,36,13)`（**0 不匹配**），clip 恒 anim_raise、实际帧 = `floor(p*12)`（**0 不匹配**）；
- **第 37 tick 首次达到 `1.0 0x3F800000 frame=12 cursor=12`**，此后到 200 tick 一直保持 `1.0`（heldAtOne=164/200），**没有误 wrap**；阶段仍 Diving、alt=1545；
- cargo（dropped Z_01）真实视觉：`clip=anim_idle`、`Body.Speed=0`、`Sprite.Visible=True`（源 Zombie.cpp:1166 `PlayZombieReanim("anim_idle",REANIM_LOOP,0,0.0f)`）；
- 音频窗口内 cues=[]：无 `grassstep`（related!=0 条件正确）；alt 从 3145 到 1545 **未跨 <1500**，所以未触发 `bungee_scream`（符合阈值；本轮未继续跑到 cargo scream 阈值，不宣称该具体事件）。自然无 cargo 的 scream 由 C2 独立验证。
原始：`...p800\run.log:179-182`。

### F. 真实预置花盆抓取与音频
真 5-1 preplaced FlowerPot col0,row2；真实 Step AtBottom→Grabbing `BungeeTargetPlantHandle!=0`；继续真实 Step 到 Rising：`stepsAfterEntry=63`、`cues=[floop]`（仅一次）、无额外 scream/grassstep。原始：`...p800\run.log:184`。自然俯冲 C2 cue 仅 `[grassstep,bungee_scream]` 各一次（`:170,172`）。

## 4. 非阻断观察 / 诚实边界

- **冻结时 `Body.Speed` 字段**（第八轮 §5 已记）：仍显示 warm base 2.0/1.5，不随 IceTrap 归零；但 `AutoAdvance=false`，冻结时 progress/elapsed 不推进，有效速率 0。本轮未把它升级为新 FAIL（与第八轮同口径）。
- **Preview CUTSCENE 的 progress 回绕**：R66 代码把 `TickPreview` 改为 `AdvanceLoopAnim`（`:230`）；作者 R49 双窗 676 样本的 alt/clip=anim_drop 仍 PASS，但本席未另写 preview 的逐 tick progress/frame 对照探针，不把“代码正确”写成“独立实测 PASS”。非 FAIL，仅覆盖边界。
- **cargo 阈值以下**：E 只跑到 alt=1545，未到 <1500 的 cargo scream 事件；自然无 cargo 的 scream/顺序已独立过。R66 diff 不含音频。
- **未重跑**：validate-data / 1-1 selftest / save golden / CapabilityReport / W1–W4 旧探针；5-2..5-10/5-5/5-10、Umbrella/HitOuchy、butter immobilize、RoofCleaner cached idle 像素不在本轮。**不把作者 R49 92/0 或本席 13/0 当作全项目发布通过。**
- **R66 改动范围**：`git diff --stat 4c136ef..HEAD` = 9 files（仅 `BungeeComponent.cs`、`PlantZombieActors.cs` 为 production，另 probe/Core test/R64/R66 docs 与前轮 review docs）。本席未改 production/test，未 commit；仓库唯一新增 `docs\INDEPENDENT_W5_M1_REVIEW9_MECH_R141.md`。

## 5. 复现命令 / 证据索引

```powershell
# 作者探针（主仓 HEAD f466c9b，fresh tag，隔离 APPDATA/profile；800 含 build）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev9mech_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev9mech_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild
# Core / 门禁（本席 fresh）
dotnet test D:\all\项目\PVZGodotZP\tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo
pwsh D:\all\项目\PVZGodotZP\tools\fidelity\CoordinateGate.ps1
pwsh D:\all\项目\PVZGodotZP\tools\fidelity\LevelIdGate.ps1
# 外部独立 scratch（仅副本 src\Dev 加 W5Review9MechProbe.cs/.tscn，不属被审仓库）
dotnet build D:\all\项目\DSH工作区\work\w5-review9-mech-r141\scratchproj\PVZGodotZP.csproj -c Debug --nologo /clp:ErrorsOnly
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review9-mech-scratch.ps1 -Tag w5rev9mech_p800 -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review9MechProbe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review9-mech-scratch.ps1 -Tag w5rev9mech_p1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review9MechProbe.tscn -TimeoutSec 600 -NoBuild
# Python 独立 float32 bit oracle
python D:\all\项目\DSH工作区\work\w5-review9-mech-r141\float32_oracle.py
```

- 作者双窗：`D:\all\项目\DSH工作区\runs\w5rev9mech_800\run.log`（92/0；R66 :309，VALUES :503，DIGEST :504，SUMMARY :687）、`runs\w5rev9mech_1280\run.log`（同）。
- 本席双窗独立：`runs\w5rev9mech_p800\run.log`（13/0；:160,162-164,166-168,170-172,174-176,179-182,184,197）、`runs\w5rev9mech_p1280\run.log`（13/0，同位置，19 条 R9M 行去除 tag/wide/out 后逐字同）。
- 本席 scratch：`work\w5-review9-mech-r141\scratchproj\src\Dev\W5Review9MechProbe.cs/.tscn`（仅副本）；runner `work\r142-review9-mech-scratch.ps1`；oracle `work\w5-review9-mech-r141\float32_oracle.py/.txt`（warm T0 `0x3F03126F`、warm124 `0x35F00000` frame0、chilled248 `0x3F7FFFD7` frame18、dry expiry `0x3F049B3F`、grab1 `0x3C83126E`、grab63 `0x3F800000` frame14、raise step `0x3CE2DAFA`）。
- 源（相对 `work\pvz_research\_src\PvZ-Portable\src\`）：`PvzpLib\Reanimator.h:55,195`；`PvzpLib\Reanimator.cpp:427-463,908-928`；`Lawn\Zombie.cpp:328,1159,1236,1254,1291-1338,1341-1400,4626-4632,6640-6662`；`Lawn\Projectile.cpp:779-823,825-940`（音频复核背景）。
- 项目（HEAD f466c9b）：`src\Actors\BungeeComponent.cs:48,54-70,224-233,235-310`；`src\Presentation\Actors\PlantZombieActors.cs:2755-2832`；`src\Actors\ActorInstance.cs:117-130`；`tests\PVZGodotZP.Core.Tests\FreezeIceR118Tests.cs:200-331`；`src\Dev\R49W5M1Probe.cs:757-794`。SHA256 前16：`BungeeComponent.cs=0B86453455F9EBBF`、`PlantZombieActors.cs=C2CF320A085D9182`、`ActorInstance.cs=E621F3D98782CD8F`、`FreezeIceR118Tests.cs=6766956768EDB1C6`、`Zombie_bungi.json=100C3E7F7A70536A`。

**最终判定：第九轮机制/音频席位 PASS — 0 个新 FAIL；REVIEW8-MECH-01（REANIM_LOOP wrap）与 REVIEW8-VIS-01 关闭；R66 的 ONCE_AND_HOLD clamp 经独立长持有验证正确；未发现新回归或新 FAIL。**
