# W5-M3 第十五轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m3-review15-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review15`。
> 项目：`D:\all\项目\PVZGodotZP`；审定代码 **HEAD=`ac8cc6e34587fc580c248af4ae42ec437d2bc42f`（`ac8cc6e`，W5-M3 R119 第十四轮唯一 FAIL 全修）**。开工 `git status --porcelain` 为空；本席只读 production/test/data，未 commit；仓内只新增本文件。证据根=`D:\all\项目\DSH工作区`（下文无盘符的 `work/`、`runs/` 相对此根）；原版对照=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 已读/核对：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §0/§2/§8（首通、§8.11 finished replay deferred、§8.12 磁力×Z22 defer）；`W5_M3_R105..R118.md`（各轮标题/结论/修法摘要，R118 全文）；`W5_M3_R119.md` 全文；`INDEPENDENT_W5_M3_REVIEW1..14_{VISUAL,DATA,MECH}_R141.md` 结论与 VISUAL 各轮 FAIL 摘要（R14 VISUAL 全文）；`INDEPENDENT_W5_M2_REVIEW15..17` 三席结论；`git show HEAD`（R119 源码/探针/测试 diff 全读）；源 `Zombie.cpp:4311-4402, 4583-4657, 4938-4963, 5284-5390, 6722-6752, 6855-6902, 2898-2910`、`Reanimator.cpp:427-526, 1065-1100, 1335-1345`。
> 范围：只验 **5-3 / 5-2 / 5-1 边界与 R119 近期改动**；**首通**范围。W5 finished-adventure replay 按 `WORLD5_SCOPE` §8#11 明确 deferred；磁力×Z22 Ladder 按 §8.12 defer 到 M4 前、不阻断 M3、未改、不声称已修；未重扫 4-1 之前或第四大关旧全量。

## 0. 结论（先给 lead）

**PASS — W5-M3 第十五轮 视觉 / 坐标 / 宽屏席（审定 HEAD ac8cc6e，首通范围）：未发现新的产品级 FAIL（新 FAIL=0）。**

- **R119 修复经本席独立真窗双窗复验成立**（仓外 scratch，真 5-3 场景，`Engine.TimeScale=0`，读真实 `Sprite.Body`；800×600 与 1280×720-Wide 各 **104 pass / 0 fail**，两窗 109 条 `^R15V ` 行归一后仅 `visible size` 一行与 `SUMMARY` 的 tag/out 不同，其余逐字相同）。
  - **第 14 轮 FAIL 同 seed 逐项复现（seed 2026121406，Z_01 row2，WALL_NUT(2,2)）**：A0 `blend=20` → A1 pre-beat `blend=19`（`EatingActive=false, EatAnimTime=.018, cursor=.702`）→ A2 首个 `EatingActive=true` tick `blend=18, EatAnimTime=.026999999, cursor=1.053, guard=1586=tick`。旧 R118 此处 Apply 后 17；R119 实测 **before=18 → plain extra Sync=18 → bridge `ApplyButterToActor` 后=18（delta=0）**，`ButteredCounter=400, AutoAdvance=false`；冻结 `k1=17A, k16=2A, k17=1A, k18=0f, k19=0f, k20=0f, k399=0f`（旧为 k17 就 0）；k400 thaw counter0/blend0/inactive、EatAnimTime 已恢复推进，k409 仍存活 Attacking。
  - **pre-beat 命中 tick（同 seed A1）**：before=19 → extra Sync 19 → Apply **仍 19**（旧 double 给 18）；`k1=18A, k17=2A, k18=1A, k19=0f, k399=0f`，399 tick 内 `ButteredCounter=400−k`、`EatAnimTime=.018`/cursor/X/EatingActive=false 精确保留，k1 重复两次普通 Sync 不重扣；k400 thaw counter0/blend0/inactive、EatAnimTime 前进（.018→.108），k409 仍 Attacking/alive。
  - **新角度 A0（切换 tick 当 tick 命中，官方 R119 未覆）**：seed 2026121507，A0 `blend20 active, EatAnimTime=.009, cursor=.351, guard=1406 != tick 1407`；plain Sync 仍 20；同 tick bridge Apply **给恰好一次快照扣减 20→19**（counter400、auto=false、guardAfter=1407=tick）；冻结 `k1=18A, k18=1A, k19=0f, k399=0f`；k400 thaw counter0/blend0/inactive、EatAnimTime 前进，k409 alive Attacking。与 R119「switched snapshot 不 mark，由 frozen 分支补一次」一致。
  - **新角度（短 IceTrap 冻结穿越 blend 边界，R119 官方只用 butter）**：seed 2026121509，A1 `blend19`、同 tick `IceTrapTicks=12 + Sync` 后仍 **19**（旧 R118 会重扣成 18）；k1..k11 冻结 `blend18..8 / ice11..1`、EatAnimTime/cursor/X/EatingActive 不动；**k12 解冻当 tick `blend7, ice0`（未丢一 tick 也未重复）**，k13..16 `6,5,4,3`，EatAnimTime 自 k12 起每 tick 前进。
  - **回归**：R117 PLACING butter/Ice、R118 StopEating→StartWalkAnim20（Z_01 与携梯 Z_22）、eating→AddLadder→BeginClimb 在 fresh seeds 2026121501..05 双窗均 PASS（数值与 R14 一致：PLACING T0 blend9→冻结 9−k→k400 time.04/animTicks2/rem49→total450；walk/climb 19→k1=18A/k18=1A/k19=0f→k400 解冻 X 前进/local 恢复）。
- **fresh 官方六跑全绿**：`R105W5M3Probe` 800×600 / 1280×720-Wide 各 **102 pass / 0 fail**（103 条 PASS+SUMMARY 归一后仅 SUMMARY 的 tag/wide/out 不同）；`R93W5M2Probe` 各 **136 / 0**；`R49W5M1Probe` 各 **144 / 0**、`VALUES` 各 **91 / 0**、digest `9C054AD5209480E2` len1068 同值。六跑均 exit0/timedOut=False。
- **Core 1996 passed / 0 failed / 0 skipped**（15 s）；CoordinateGate PASS（205 files）、LevelIdGate PASS（185 files）；`git diff --check HEAD~1 HEAD` exit0 / 0 B；fresh build **0 errors / 255 warnings / 25.95 s**。
- **5-3 UI / 宽屏目检无新问题**：fresh 10 PNG；800×600 与 1280×720-Wide 的 **01–04 与第 14 轮逐字节相同**（R14 已目检）；**仅 05 变**（R119 在 `Shot("05_…")` 前追加 FROZENEAT A1/A4 场景）：800 `F8586831…FEC8`、1280 `FCC93C9E…D0D4`。本席目检两张 05（另 4× 放大 800 05 局部）：屋顶底图、6 卡（SUNFLOWER 50 / WALL_NUT 50 / TALL_NUT 125 / PUMPKIN 125 / KERNEL_PULT 100 / FLOWER_POT 25）、阳光 450、向日葵/TALL_NUT/Z_01 吃植、3 个太阳、盆、Menu 与 LEVEL 5-3 标签正常；无白边、缺块、越框、错位。1280 只多左右街景（root x=133），无异常。
- **静态审计**：R119 把 `ActorSprite` 内所有 Body `StepBlendTick()` 调用改走 `StepBodyBlendTickMarked()`（walk 两处、vault、eat、death、snorkel、timed 两函数各两处），`ZombieActor.ApplyVisualState` 现为 Reset→Core→Consume/Stamp 包装（`PlantZombieActors.cs:1920-1934`），frozen 分支与 Bungee 直接 Step 也先 Mark（`:2211, :2894`）；生产代码中不再有未标记的僵尸 Body `StepBlendTick()`（其余 `StepBlendTick()` 为植物 shooting/头部或 Dave UI，非 zombie Body）。本席按源码顺序核对：每 100Hz host tick 的 Body blend 恰一次（切换 tick 的 StartBlend snapshot 口径与 R119 文档一致：同 tick 由 frozen 分支补一次），R119 未改 R117/R118 的既有成功路径数值。

## 1. 本轮 fresh 官方双窗（本席实跑）

Runner=`work\r142-chooser-rerun.ps1`（M2 沿用 locale-neutral 副本 `work\r142-chooser-rerun-r13data.ps1`，与上轮同口径）；驱动 `work\w5-m3-review15-visual-r141\run-official.ps1`（1831 B，SHA256 `1E3D933F4C05DB611C8700E0A967D632162994E77C84E4A0DF44DF8BFEAF2BC6`）；回执 `official-runs.txt`（1027 B，`20DBC08C35B47E6F898EBA11A248582F4671031119C8E09DE4B39574D35155AA`；6 条 rc=0 + `ALL_RUNS_DONE`）。全部 Godot `--mute`；800 首跑内 `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` → `runs\w5m3r15vis_800\build.log`（`101E18391D195C1D352D995A9DCB03AE2A6CE3DAA3795C8433D1AD48C4D4A1CB`；**0 errors / 255 warnings / 25.95 s**）；其余 5 跑 `-NoBuild` 复用同一 fresh DLL。

| 检查 | 结果 | 证据（相对 DSH工作区）及 SHA256 |
| --- | --- | --- |
| `R105W5M3Probe` 800×600 | exit0；**102 / 0**；842 行；126720 B；`:15` visible=800x600；`:682` SUMMARY | `runs\w5m3r15vis_800\run.log`，`83877F2383754C249350C40CC4267544558A16B4FE115F9B0881F8C1E72C7C13` |
| `R105W5M3Probe` 1280×720-Wide | exit0；**102 / 0**；842 行；126807 B；`:15` visible=1066x600；`:682` SUMMARY | `runs\w5m3r15vis_1280\run.log`，`7AF4947BDA3E4D395D7B40B390C094C13FAD8FBD292D7429D793591CDD231DFF` |
| `R93W5M2Probe` 800×600 | exit0；**136 / 0**；3943 行；598164 B；`:3160` SUMMARY | `runs\w5m3r15vis_m2_800\run.log`，`96CB7F9662D87142E3CD5DA02232C5BD1034C089E448716C13ED151F12C02611` |
| `R93W5M2Probe` 1280×720-Wide | exit0；**136 / 0**；3953 行；599567 B；`:3168` SUMMARY | `runs\w5m3r15vis_m2_1280\run.log`，`9658495A0390C39CEEB7AC9BA00CB198AE1ACC638921AF1DE37D0E3D4B5D9E5C` |
| `R49W5M1Probe` 5-1 800×600 | exit0；**144 / 0**；VALUES **91 / 0**；digest `9C054AD5209480E2` len1068；`:536/:537/:2414` | `runs\w5m3r15vis_m1_800\run.log`，`7942E279C1FD90978ACBF89CB715A949E17F01A5C35B94CEF2AF41FBBBE3954E` |
| `R49W5M1Probe` 5-1 1280×720-Wide | exit0；**144 / 0**；VALUES **91 / 0**；digest 同；`:536/:537/:2414` | `runs\w5m3r15vis_m1_1280\run.log`，`BD35ED5E8BE4EA0DCFA4A4946219C1CCB1A01C39AB66D2A53193FF9743E97BD7` |
| Core 全量 `dotnet test … --no-build --nologo` | exit0；**1996 passed / 0 failed / 0 skipped**；15 s | `work\w5-m3-review15-visual-r141\core-test.log`，`BEC32195DEF061E03559EDC8F79EE5C2F671325AA7D58CF830FB986D36EBD606` |
| CoordinateGate / LevelIdGate | PASS（205 / 185 files，exit0） | `coord-gate.log` `8DBEC905EE1A9E4B4E4148A561EBEA7942F9AF18B0DE1EA97AFE52043AB8A42F`；`levelid-gate.log` `76579964643719C87F33821A6738B909D36AC0159D6234904D00A51D5F59D955` |
| `git diff --check HEAD~1 HEAD` | exit0，0 B | `work\w5-m3-review15-visual-r141\diffcheck.log`，`E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855` |

- R105 fresh R119 官方行（800 与 1280 同行号）：`:668`/`:671` FROZENEAT-A1（pre `blend=19`, `afterApply=19`, `k=[1:18A,2:17A,17:2A,18:1A,19:0,20:0,399:0,400:0,409:0]`, `bad=False`）；`:675`/`:678` FROZENEAT-A4（pre `blend=16`, `afterApply=16`, `k=[1:15A,2:14A,14:2A,15:1A,16:0,17:0,399:0,400:0,409:0]`, `bad=False`）。R117/R118 旧 pins `:639/:640/:644/:646/:650/:657/:661/:664` 全 PASS，`:682` 为 SUMMARY。
- 双窗比较：M3 的 103 条 `^R105M3 ` 行按位置归一（tag/out/visible）后仅 SUMMARY 的 wide/tag/out 不同；其余 102 条 PASS 文本逐字相同。

## 2. R119 第十四轮唯一 FAIL（W5-M3-R14-VIS-01）的独立真窗复验

### 2.1 失败基线（第 14 轮，seed 2026121406，Z_01 row2）

第 14 轮报告：tick 1586（A2，`EatingActive=true`）`blend=18`，真实 bridge `ApplyButterToActor` 后 **17（delta −1）**，`k17` 即到 0（应 `k18`）。根因：`Attacking` 分支 `SeekEatFrame` 在非切换 tick 已 `StepBlendTick()` 却未写 `_lastBodyBlendHostTick`，同 tick 后段 `ApplyButterToActor` 的立即 `SyncVisualFrame` 进 frozen 分支见 guard≠tick 又 Step 一次。

### 2.2 R119 改动核对（HEAD ac8cc6e）

- `ActorSprite.cs:33-55`：新增 `_bodyBlendSteppedInCurrentApply`、`ResetBodyBlendStepMark()`、`ConsumeBodyBlendStepMark()`、`MarkBodyBlendStepped()`、`StepBodyBlendTickMarked()`（仅 `Body != null` 时调用 `Body.StepBlendTick()` 并置 mark）。
- 所有 Body seek 的旧 `Body.StepBlendTick()`：`ActorSprite.cs:886,888`（SeekWalkFrame 两条）、`:917`（SeekVaultJumpFrame）、`:1136`（SeekEatFrame）、`:1191`（SeekDeathFrame）、`:1243`（SeekSnorkelBodyFrame cursor 变化）、`:1395,1397`（SeekTimedClipFrame 两条）、`:1425,1427`（SeekTimedClipAtTime 两条）均改为 `StepBodyBlendTickMarked()`。
- `PlantZombieActors.cs:1920-1934`：`ZombieActor.ApplyVisualState()` 先 `Sprite.ResetBodyBlendStepMark()`，调原 `ApplyVisualStateCore()`，结束后若 `ConsumeBodyBlendStepMark()` 为真则 `_lastBodyBlendHostTick = Host.Tick`。`:2208-2212` frozen 分支 Step 后 `Sprite.MarkBodyBlendStepped()`；`:2891-2894` Bungee 直接 Step 后同样 Mark。
- 静态结果：生产代码不再有未标记的僵尸 Body `StepBlendTick()`（`ActorSprite.cs:991,1039` 是 shooting 的 player/head，`PlantZombieActors.World4R150.cs:142` 与 `LevelScene.Dave.cs:171` 也非 zombie body）。切换 tick 的 StartBlend snapshot（`SeekEatFrame` switched A0 等）不调 Step/mark；frozen 分支同 tick 补正好一次（本席 A0 动态确证 20→19，见 §2.3）。

### 2.3 本席独立真窗（仓外 scratch；两窗同值，800 行号）

`work\w5-m3-review15-visual-r141\scratchproj`（src 与 HEAD `ac8cc6e` 全量同步，`src` 44.8 MB；只新增 `src\Dev\W5Review15VisualProbe.cs`（51970 B，SHA256 `7A59DB700DAF76A738A8BA17DB3D6859CED996D16D41948AD1C94E40F7151A0A`）与 `.tscn`（193 B，`19C15C7D5945FE39A1B097C2F67F70B09E99387B74FD7AEF6688B2C36C3CFDA0`）；不改主仓）。真实非 headless 窗口、`Engine.TimeScale=0`；每个场景新建真实 5-3 `LevelScene`（真实 chooser 35 卡 → 指针选 6 卡 → start → 20 波 Battle），真实预置盆上真种 WALL_NUT、真 `rt.Step` 驱动；**读真实 `Sprite.Body` 的 `CurrentAnimation/Cursor/MaxBlendCounter/HasActiveBlend/AutoAdvance`** 与 `ActorInstance` 状态、`_lastBodyBlendHostTick`。除专门做「同 tick 额外普通 Sync」幂等断言外，不在每 Step 后手动 Sync。

| 用例（seed；800 行号） | 实测（800×600 与 1280×720-Wide 逐字相同） | 结果 |
| --- | --- | --- |
| `EatButterA0` Z_01 row2，**新 seed 2026121507**（新角度，官方 R119 只打 A1/A4） | `:1315` A0 `clip=anim_eat blend=20 active time=.009 cursor=.35099998 eating=False guard=1406 tick=1407`；`:1316` plain Sync 后 20，bridge Apply 后 **19**（counter400 auto=false guardAfter=1407=tick）；`:1317` 冻结 `k1=18A,k18=1A,k19=0f,k20=0f,k399=0f`，`bad=0 frozenBad=0`；`:1318` k400 `b400=0 advanced400=True counter=0 blend=0 time=.09900001/ .009 phase=Attacking alive=True`；k409 仍 blend0 | **PASS** |
| `EatButterPreBeat` Z_01 row2，seed 2026121406（A1 pre-beat） | `:1528` 首个 pre-beat tick `preAt=1 phase=Attacking eating=False blend=19`；`:1529` `blend=19 active clip=anim_eat time=.018 cursor=.70199996 guard=1585=tick`；`:1530` `afterPlain=19 afterApply=19 delta=0 counter=400 auto=False`；`:1531` 冻结 `k1=18A,k17=2A,k18=1A,k19=0f,k20=0f,k399=0f` `bad=0 frozenBad=0`；`:1532` k400 `b400=0 advanced400=True counter=0 blend=0 time=.10800001/.018`；k409 alive/Attacking/blend0 | **PASS** |
| `EatButterActive` **同 seed 2026121406 的 A2 原 FAIL 复现**（Z_01 row2） | `:1742` 首 `EatingActive` tick `tAct=2 a0blend=20 clip=anim_eat active=True`；`:1743` `EatingActive=true blend=18 active time=.026999999 cursor=1.053 guard=1586=tick`；`:1744` `before=18 afterPlain=18 afterApply=18 delta=0 counter=400 auto=False guardAfter=1586=tick`（R14 旧值 after=17）；`:1745` 冻结 `k1=17A,k16=2A,k17=1A,k18=0f,k19=0f,k20=0f,k399=0f`（旧 k17=0）；`:1746` k400 `b400=0 advanced400=True counter=0 blend=0 time=.11700001/.026999999`；k409 alive | **PASS** |
| `EatButterActive` **新 seed 2026121508**（A4，blend16） | `:1955` `tAct=4 a0blend=20 clip=anim_eat active=True`；`:1956` `EatingActive=true blend=16 active time=.044999998 cursor=1.7549999 guard=1382=tick`；`:1957` `before=16 afterPlain=16 afterApply=16 delta=0 counter=400 auto=False guardAfter=1382=tick`；`:1959` `k1=15A,k16=0f,k17=0f,k399=0f`；`:1960` k400 counter0/blend0/active false/time .13500002/.044999998；k409 alive | **PASS** |
| `IceEatingShortThaw` Z_01 row2，**新 seed 2026121509**（新角度：短 IceTrap 穿越 blend 边界） | `:2171` A1 `blend=19 active clip=anim_eat eating=False time=.018 guard=1533=tick`；`:2172` 同 tick `IceTrapTicks=12 + Sync` 后 `ice=12 blend=19 auto=false time=.018/.018 cursor=.70199996`；`:2173` `k1=18A/ice11, k11=8A/ice1, k12=7A/ice0, k13=6A/ice0, k16=3A/ice0`，`badBlend=0 badFrozen=0 badClip=0 badAfter=0`（k<12 的 EatAnimTime/cursor/X/EatingActive 全冻；k12 起每 tick 时钟前进） | **PASS** |

- **fresh seed 回归**（新 seeds 2026121501..05，两窗同值）：`BPLACE` T0 `blend9 cursor.22 time.02 animTicks1 rem50` → Apply 仍 9 → 冻结 399t `9−k`（k1=8A,k9=0,k399=0）→ k400 `.04/.44/2/rem49/blend0` → k409 `.22/2.42/11/0/rem40` → total **450** AddALadder(2,0)/climb/useCol2/shield0（`:226,:228,:230,:231,:232,:233`）；`IPLACE` 同序 ice400 → total450（`:442,:443,:444,:446`）；`WalkZ01` 2026121503 row0 `blend19` T0→Apply仍19→`k1=18A..k18=1A,k19=0f,k399=0f`→k400 `x=228.98<x0=230.88, local=1.458, clip=anim_walk, blend0`（`:663,:665,:666,:667,:668`）；`WalkZ22` 2026121504 row1 同序 `anim_ladderwalk`（`:884,:886,:888,:889,:890`）；`Climb` 2026121505 row4 `alt0→blend19→Apply19→k1=18A..k18=1A,k19=0f→k400 alt .8/X<X0/local moved/climb true/blend0→k409 alt 8.000001`（`:1100,:1101,:1103,:1104`）。
- scratch 两窗：`work\w5-m3-review15-visual-r141\runs\w5r15v_800\run.log`（2895 行，463219 B，SHA256 `BF9EE2977C927B38E03BBC0AA0CB6EB4A0679048486A54F7C5C6535382C3AF58`；`:15` visible=800x600；`:2175` `R15V SUMMARY … pass=104 fail=0`；META exit=0 elapsed 23295 ms）；`runs\w5r15v_1280\run.log`（2911 行，465619 B，`99B93D74FEAB25F0CC20E0AD2A32336031FA3FE5229812F5AB0F4CD03C360ED8`；`:15` visible=1066x600；`:2175` pass=104 fail=0；META exit=0 elapsed 20692 ms）。scratch build `work\w5-m3-review15-visual-r141\scratch-build.log`（86 B，`F4F296DB57395F50D05402C76F165A303BE04D4F845714C588A76D588C504C8A`，0 errors / 175 warnings / 13.95 s）。runner `run-scratch.ps1`（4339 B，`9D8DA318F4C97BE6646D49A80879B67714462DE75D6A0648E314F352F7CDB689`）。

## 3. 5-3 UI / 宽屏（fresh）

- 10 张 PNG：`runs\w5m3r15vis_800\*.png`、`runs\w5m3r15vis_1280\*.png`。800 01–04 与 1280 01–04 各与第 14 轮对应文件 **SHA256 全同**（800：01 `9F62792D…1D82`、02 `60BB2BE1…09C4`、03 `DF960352…0C0A`、04 `76306CAE…CFC1`；1280：01 `3A61D219…B055`、02 `DFF8D862…BA1C`、03 `C1C6DE9F…7FC5`、04 `AE7E9249…1A6E`）→ R119 未改这些画面像素。
- **仅 05 变**：800 `F85868313906E5070842382037225AA8AF0972DDC6B6421F5CA2D0AFC5B9FEC8`（原 R14 `840CDB2C…C666`）；1280 `FCC93C9EA49F0D93D65556ED54078BDEA901DF668CEC7BA91D6DBA5A7D9CF0D4`（原 R14 `48EDB064…9C13`）。原因：R119 在 `R105W5M3Probe.cs:722-742` 于 `Shot("05_53_after_ladder_scenarios")`（`:745`）前追加 FROZENEAT A1/A4 场景；本席已目检两张 05（并另做 `crop05_800_2x.png` 局部 4× 最近邻放大）：6 卡、阳光 450、屋顶、盆、向日葵、TALL_NUT、Z_01 吃植、3 太阳、Menu/LEVEL 5-3 正常；1280 只多左右街景（root x=133），无白边/缺块/越框/错位。
- ENV：800 `WIDESCREEN attach root=LevelScene position=(0, 0) size=(800, 600) visible=(800, 600) clip=True`（`:32`），1280 `position=(133, 0) size=(800, 600) visible=(1066, 600) clip=False`（`:32`、`:270`）。`R105M3` 102 PASS+SUMMARY 两窗归一仅 SUMMARY wide=0/1 不同；`R15V` 104 PASS+SUMMARY 两窗归一仅 visible-size 标签与 SUMMARY tag/out 不同 → 无 screen-pixel 玩法证据、双窗数值一致。

## 4. 已做 / 未做 / 边界（诚实记录）

- **已做**：开工 HEAD ac8cc6e、`git status --porcelain` 为空；fresh 官方六跑、Core 全量 1996/0、两静态 gate、diffcheck；完整读 R119 diff；仓外 scratch 双窗 104/0×2（含原 FAIL 同 seed 复现、A0 新角度、短 Ice 新角度、R117/R118 回归）；10 张 PNG 哈希对账 + 05 双窗目检 + 800 01–04 目检。
- **未做/不冒称 PASS**：未跑 validate-data/golden/selftest/capability（视觉席范围；前轮数字不引用为本席证据）；未跑 CN/HD/全屏/第三窗（含 1366×768）；未自然打完 20 波到奖励；未做听感/录波；未对 Vaulting/Snorkel/TimedClip/Bungee 等 5-3 首通不可自然达的 body blend 路径做动态断言（静态审计显示均统一走 mark，但本席只对其做读码，不计动态 PASS）；未重扫 4-1 之前或第四大关旧全量。
- **非 FAIL 的既有约定观察（透明）**：A0 普通（未冻结）路径仍为 switched StartBlend `blend=20` 而 `EatAnimTime=.009`，下一 tick A1 才 19；这是 R114–R119 沿用的 switched snapshot 口径（R119 文档亦明确「A0 20→19 由同 tick 冻结分支补」），非 R119 引入；本席按该口径验证 A0 冻结分支只补一次（实测 20→19），未将历史约定另计新 FAIL。
- 本席只新增本文件；production/test/data 未改、未 commit。

## 5. 证据索引 / 最终判定

- 官方：`work\w5-m3-review15-visual-r141\run-official.ps1`、`official-runs.txt`、`core-test.log`、`coord-gate.log`、`levelid-gate.log`、`diffcheck.log`；`runs\w5m3r15vis_{800,1280,m2_800,m2_1280,m1_800,m1_1280}\run.log`、`runs\w5m3r15vis_800\build.log`；截图 `runs\w5m3r15vis_{800,1280}\*.png`。
- 独立 scratch：`work\w5-m3-review15-visual-r141\scratchproj\src\Dev\W5Review15VisualProbe.cs`（`7A59DB70…1A0A`）、`.tscn`（`19C15C7D…FDA0`）、`run-scratch.ps1`、`scratch-build.log`、`runs\w5r15v_800\run.log`、`runs\w5r15v_1280\run.log`、`crop05_800_2x.png`。
- 新 FAIL 关键行：无（0 fail）。R119 复验 PASS 关键行（800 与 1280 同号）：`:1315-1318`（A0）、`:1528-1532`（pre-beat）、`:1742-1746`（A2 原 FAIL 复现）、`:1955-1960`（A4 新 seed）、`:2171-2173`（短 Ice 边界）；R117/R118 回归 `:226-233,:442-446,:663-668,:884-890,:1100-1104`；SUMMARY `:2175`。
- 项目源码定位（HEAD ac8cc6e）：`src\Presentation\Actors\ActorSprite.cs:33-55,886,888,917,1136,1191,1243,1395,1397,1425,1427`；`src\Presentation\Actors\PlantZombieActors.cs:1920-1934,2208-2212,2322,2447,2891-2894`；`src\Presentation\Reanim\ReanimPlayer.cs:1396-1409,1508-1515,1527-1545`；`src\Dev\R105W5M3Probe.cs:722-745`；`src\Level\LevelRuntime.Advance.cs:110`；`src\Level\LevelRuntime.Update.cs:508`。
- 源定位：`Lawn\Zombie.cpp:4311-4402,4583-4657,4938-4963,5284-5390,6722-6752,6855-6902,2898-2910`；`PvzpLib\Reanimator.cpp:427-526,1065-1100,1335-1345`。

**PASS — W5-M3 第十五轮 视觉 / 坐标 / 宽屏席（审定 HEAD ac8cc6e，首通范围）：新视觉 / 坐标 / 宽屏产品 FAIL=0。** 第 14 轮唯一 VIS FAIL（W5-M3-R14-VIS-01，Attacking 吃中同 tick blend 连扣 2 次）已由 R119 统一 body blend-step mark/wrapper stamp 修复；本席独立真窗双窗以原 FAIL seed 复现确认 after 18（旧 17）/冻结 k18=0（旧 k17）、pre-beat 19 保持、A4 16 保持，并新测 A0 切换 tick 20→19 与短 Ice 冻结穿越边界 19→…→7→6→…→3；R117/R118 回归、fresh 官方六跑、Core 1996/0、gates、5-3 UI/宽屏均无新问题。deferred（W5 finished replay、磁力×Z22）未计 PASS/FAIL、未声称已修；本席只新增本报告，未改 production/test/data、未 commit。
