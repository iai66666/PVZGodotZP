# W5-M3 第十二轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m3-review12-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review12`。
> 项目：`D:\all\项目\PVZGodotZP`；审定基线 **HEAD=`26fbe5476ee26dcbaa66953d09825a322a0d3289`（`26fbe54`，R116 第十一轮复审全修）**。开工 `git status --short` 为空；落盘时仅见并行 DATA/MECH 席的两份未跟踪报告；本席只读 production/test/data、未 commit；仓内只新增本文件。证据根=`D:\all\项目\DSH工作区`（下文相对路径默认相对此根）；原版对照=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。

已读/核对：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §0/§2/§8（首通范围、§8.12 磁力×Z22 defer）；`W5_M3_R105..R116.md`（R116/R115 全文，其余相关段）；`INDEPENDENT_W5_M3_REVIEW1..11_{VISUAL,DATA,MECH}_R141.md` 结论（R11 三席全文）；`W5_M2_REVIEW15..17` 结论；`git show HEAD`（R116 source/probe/tests/docs diff 全读）；源 `Reanimator.cpp:427-464,908-929`、`Reanimator.h:55,195`、`Zombie.cpp:2898-2910,4074-4109,4311-4401,4626-4633,6640-6702,7526-7544`、`Board.cpp:4981-5002`；项目 `LadderComponent.cs`、`ActorSprite.cs:1335-1410`、`PlantZombieActors.cs:2170-2290`、`ActorInstance.cs:431-448,711-726,973-990,1045-1060`、`ActorSimulation.cs:234-470`、`LevelRuntime.Advance.cs:46-235`、`LevelRuntime.Update.cs:11-94`。

范围：只验 5-3 / 5-2 / 5-1 边界与 R116 近期改动；**首通**范围；W5 finished-adventure replay 按 `WORLD5_SCOPE` 明确 deferred；磁力吸 Z22 按 §8.12 lead 裁定 defer 到 M4 前、不阻断 M3、未改、不声称已修；未重扫 4-1 之前与第四大关旧全量。

## 0. 结论（先给 lead）

**PASS（W5-M3 第十二轮 视觉 / 坐标 / 宽屏席，审定 HEAD 26fbe54，首通范围）— 新视觉 / 坐标 / 宽屏产品 FAIL = 0 条。**

- **R11 的两条 VIS FAIL（R11-VIS-01 chilled 24fps/50t、R11-VIS-02 暖态早 1 tick）在 R116 下由 fresh 官方双窗 + 本席独立真窗（800×600，新 seed）复验成立**：暖态 T49 `time=0.9999996 cursor=10.999995 blend0 animTicks50 rem1 loop=False` → T50（第 51 个 placing state）`time=1 cursor=11 blend0 animTicks51 rem0 loop=True` 仍 placing → 下一 Step（transition+51）才 AddALadder；`placingTicks=51/placedAt=275`。chilled-entry T0 `.11/blend9/.01/animTicks1/rem50`、T99 `time=.99999934 cursor=10.999992 animTicks100 rem0 loop=False`、T100 `1/11/0/101/rem0/loopTrue`、Step 101 Add（101 placing states）。mid-chill（6 warm updates → bridge chill）首 chilled tick cursor `1.43`（Δ`.110000014`，不是 .22）/blend3，chill 后 90 steps Add（总 update#95）；chill20-after-transition 恰 19 个 chilled updates，loop@update#60、step60 Add。每个 placing tick 的 `LadderPlacingAnimTime` 与独立 float32 oracle **逐位相等**、`Body.Cursor == time*11`、blend 每 tick 减一、clip 恒 `anim_placeladder`、placing 期 X 不动；完成 tick `clip=anim_walk cursor=WalkLocalFrame=0.11145607 blend0`。
- **fresh 官方双窗六跑全绿**：`R105W5M3Probe` 800×600 / 1280×720-Wide 各 **90 pass / 0 fail**（91 条 PASS/SUMMARY 行归一后 0 差异）；`R93W5M2Probe` 各 **136/0**；`R49W5M1Probe` 各 **144/0**、VALUES 91/0、digest `9C054AD5209480E2` len1068 未变。六跑均 exit0、timedOut=False。
- **Core 1992 passed / 0 failed / 0 skipped**；CoordinateGate PASS（205 files）、LevelIdGate PASS（185 files）、`git diff --check HEAD~1 HEAD` exit0；主 build **0 错误 0 警告**。
- **本席独立真窗 scratch（800×600，72 pass / 0 fail，新 seed=2026121201..206/210）新角度全过**：① chilled PLACING + HeadDropped（R116 只有 Core）在真窗到 update#101、time1/cursor11、hold 16 tick、无梯无 climb、rem45 冻结；② butter 冻结新的 float32 clock 399 tick（time/animTicks/cursor 全不动），第 400 Step 同 tick 恢复（`0.13999999/animTicks7/cursor1.5399998/blend3`），再 44 updates→loop、step45 Add；③ **5-3 真窗 Snow Pea 实弹在 PLACING 中途命中**（WALL_NUT(2,1)+SNOW_PEA(1,1)，Z_22 x=312）：placingAt=178，命中 tick 后下一 tick（k=4）起 cursor Δ`.109999955`，一路到完成 k=97 `badTime=0 badCursor=0 badBlend=0 badClip=0`、ladder/climb/shield0。并实测/对照源 `Board::UpdateGameObjects` plants→zombies→projectiles 的次序：**实弹命中那一 tick 的 UpdateReanim 仍是暖速 (+.22)**，从下一 tick 起转 12fps——项目与源一致，非 FAIL。
- **5-3 UI / 宽屏**：fresh 10 PNG；800 与 1280 的 **01–04 与 R11 逐字节相同**；只有 05 变（R116 在快照前追加 3 个 chilled 场景）；已目检两张 05：屋顶/15 盆/6 卡/太阳/探照灯/南瓜/WALL_NUT+梯子/Z_22 正常，无白边/撕裂/越框/缺件。800 `root=(0,0) visible=(800,600) clip=True`；1280 `root=(133,0) visible=(1066,600) clip=False`。全部 R105M3 91 条双窗归一 0 差异。

## 1. 本轮 fresh 官方双窗证据（本席实跑）

Runner=`work\r142-chooser-rerun.ps1`（M2 用 locale-neutral 副本 `work\r142-chooser-rerun-r13data.ps1`）；驱动 `work\w5-m3-review12-visual-r141\run-official.ps1`；回执 `official-runs.txt`（6 条 rc=0 + `ALL_RUNS_DONE`，1027 B，SHA256 `75BD0C42…D1E8150`）。全部 Godot `--mute`。800 首跑由 runner 执行 `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly`（build.log 84 B，`BB43DA4A…5905B1`：「0 个警告 / 0 个错误」）；其余 5 跑 `-NoBuild`。

| 检查 | 结果 | 证据（`runs\…`）SHA256 |
| --- | --- | --- |
| `R105W5M3Probe` 800×600 | exit0；**90/0**；799 行；119276 B；`:32` root=(0,0) size=(800,600) visible=(800,600) clip=True；`:639` SUMMARY；5 PNG | `w5m3r12vis_800\run.log`，`D47F7CD049F0663B…8E93E51BB0` |
| `R105W5M3Probe` 1280×720-Wide | exit0；**90/0**；799 行；119363 B；`:32` root=(133,0) size=(800,600) visible=(1066,600) clip=False；`:639` SUMMARY；5 PNG | `w5m3r12vis_1280\run.log`，`B72FFCFBE2007E5A…826F34194E` |
| `R93W5M2Probe` 800×600 | exit0；**136/0**；3951 行；599094 B | `w5m3r12vis_m2_800\run.log`，`9DCB7782F9032146…A032C798A` |
| `R93W5M2Probe` 1280×720-Wide | exit0；**136/0**；3953 行；599566 B | `w5m3r12vis_m2_1280\run.log`，`888874C345B3A2D3…3DF2672A` |
| `R49W5M1Probe` 800×600 | exit0；**144/0**；VALUES 91/0；digest `9C054AD5209480E2` len1068；3080 行；428674 B | `w5m3r12vis_m1_800\run.log`，`664182FFE3CFA2E9…5B7A35FFC4E0303` |
| `R49W5M1Probe` 1280×720-Wide | exit0；**144/0**；VALUES 91/0 同 digest/len；3080 行；429014 B | `w5m3r12vis_m1_1280\run.log`，`6D6966F3EBDBD7D0…C93A0AEE15E` |
| `dotnet test … -c Debug --no-build --nologo` | exit0；**1992 passed / 0 failed / 0 skipped**（17 s） | `work\w5-m3-review12-visual-r141\core-test.log`（334 B，`DBB3DA8F…B9C1CB0`） |
| 静态门禁 | CoordinateGate PASS 205 files；LevelIdGate PASS 185 files；diffcheck exit0 0 B | `coord-gate.log`（110 B `8DBEC905…8A42F`）、`levelid-gate.log`（148 B `76579964…9D955`）、`diffcheck.log`（`E3B0C442…B855`） |

六份 Godot 日志尾 `META exit=0 timedOut=False`，无 `^R105M3 FAIL` / `^R93M2 FAIL` / `^R49 FAIL`。**双窗归一**：R105M3 91 条（90 PASS+SUMMARY）按位置配对，归一 tag/wide/out/visible/window 后 **0 差异**。

## 2. R116 → R11-VIS-01/02 修复复验

### 2.1 源码/实现逐项对照（只读）

- **源时钟**：`Reanimator.h:55` `SECONDS_PER_UPDATE` 是 `(double)0.01f`，`:195` `float mAnimTime`；`Reanimator.cpp:434` 每 update `mAnimTime += SECONDS_PER_UPDATE*mAnimRate/mFrameCount`（float 存回）；`:457-464` PLAY_ONCE_AND_HOLD 达 `>=1.0f` 时 `mLoopCount=1` 并 clamp `mAnimTime=1.0f`；`GetFrameTime:911-917` 对非 FULL_LAST_FRAME 用 `mFrameCount-1` → 帧位置=`mAnimTime*11`（12 帧）。`Zombie.cpp:4088-4107` `UpdateLadder` 在 `UpdateReanim`（`:4400`）之前读 `mLoopCount`，故 loop 后下一 tick 才 `AddALadder`。
- **源速率**：`ApplyAnimRate:6640-6646` 在 `IsMovingAtChilledSpeed()`（`:6596-6599` `mChilledCounter>0` 对 Z_22）时 `theAnimRate*0.5f`，24→12fps；`UpdateAnimSpeed:6649-6702` 对 LADDER_PLACING 走 `ZombieNotWalking()`→`mOriginalAnimRate`；`ApplyChill:7526-7543` 立即 `UpdateAnimSpeed`；`UpdatePlaying:4626-4633` 在 `UpdateActions`（`:4649-4651`）**之前** top-decrement `mChilledCounter--` 并在归零当 tick 恢复；`IsImmobilizied`（`6591-6594`）时 `ApplyAnimRate(0)`（rate0 → mAnimTime 停）。
- **项目**：`LadderComponent.cs:260-274 AdvancePlacingAnim` 使用 `_spec.PlaceRateFps * (ChilledTicks>0 ? 0.5f : 1f)`、`(double)0.01f * animRate / frames`，float 存回，`>=1.0f` clamp 1 并置 `LadderPlacingLoopReached`、`LadderPlacingAnimTicks++`（诊断，到 loop 停止）；transition tick 调一次（`:250`），后续 placing tick 先看 loop 标志（`:167-175`）未 loop 才 advance，loop 后下一 tick 才进 AddALadder/DetachShield/BeginClimb（`:176-200`）；`HeadDropped||MindControlled` 只 advance、不 decrement `LadderPlacementTicks`（`:156-165`）；`AdvancePlacingAnim` 在 `LadderPlacingLoopReached` 时提前 return。top-decrement 在 `ActorSimulation.cs:319-320`（早于组件 Tick），与源顺序同向。presentation `PlantZombieActors.cs:2284` 传 `State.LadderPlacingAnimTime` → `ActorSprite.cs:1387-1410 SeekTimedClipAtTime`：`localFrame = clamp(animTime,0,1)*max(0,count-1)`，切换 blend10 同 tick StepBlendTick，之后仅 localFrame 变化时 StepBlendTick，末尾 `AutoAdvance=false`。
- 状态 reset：spawn/Reset/Mower/破盾三处 `ActorInstance.cs:721-725,985-989,1054-1058` 与 `LadderComponent.cs:126-129,186-189,206-209` 均清 `AnimTime` + `LoopReached`；未发现 `LadderPlacementTicks` 被其它逻辑当完成 oracle（grep 全 src 只 probe/诊断用）。
- 编译期发现 `ActorInstance.cs:724-725` 等新增行有缩进错位，纯格式非行为（OBS，不计 FAIL）。

### 2.2 fresh 官方真窗（800/1280 同值，`:481/:619/:623/:628/:635`）

- `:481` 暖态：`T0 clip=anim_placeladder cursor=0.22 blend=9 remaining=50 dX=0; T1 cursor=0.44 blend=8; last cursor=11 blend=0 remaining=0; placingTicks=51 placedAt=275`。
- `:619` R115 断头（rem45/anim0=6）：`animFinal=51 … remFinal=45 … placing=True hasLadder=False climb=False clipFinal=anim_placeladder cursorFinal=11 blendFinal=0 x=270.5371->270.5371`。
- `:623` chilled-entry：`T0 cursor=0.11 blend=9 time=0.01 animTicks=1 rem=50; T1 cursor=0.22 blend=8; … steps=101 placingTicks=101 lastCursor=11 lastBlend=0 lastAnim=101 lastRem=0 ladder=True climb=True shield=0`。
- `:628` mid-chill：`anim=6 rem=45 cursor=1.3199999 blend=4 time=0.11999999; firstAfterChill cursor=1.43 blend=3 delta=0.110000014; stepsAfterChill=90 lastAnim=95 lastRem=0 … ladder=True climb=True shield=0`。
- `:635` chill20：`T0cursor=0.22 T0blend=9 T0time=0.02 firstChilledCursor=0.32999998 firstChilledBlend=8 chilledUpdates=19 steps=60 lastAnim=60 lastCursor=11 lastBlend=0 lastRem=0 ladder=True climb=True shield=0`。

### 2.3 本席独立真窗 scratch（800×600；新 seed；只读 `Step` 返回后真实 `Sprite.Body`，不在热循环补 Sync）

scratch 副本=`work\w5-m3-review12-visual-r141\scratchproj`（仅新增 `src\Dev\W5Review12VisualProbe.cs/.tscn`，主仓未动）；`run.log`=2368 行 / 377547 B / SHA256 `E5B36EFA3FEF3F4233AE2CAA1BD6AFF1DEFF113F94023FF9C250B94073BC0CC3`；`R12V SUMMARY tag=w5r12v_800 wide=0 pass=72 fail=0`（`:1748`）。

| 用例（新 seed） | 实测（`run.log` 行） | 对源码 oracle |
| --- | --- | --- |
| WARM 2026121201 | `:226` T0 `cursor=.22 blend9 active auto=false time=.02 animTicks1 rem50 dX0`；`:230` T49 `time=.9999996 cursor=10.999995 animTicks50 rem1 loop=False`；`:231` T50 `time1 cursor11 blend0 animTicks51 rem0 loopTrue`；`:235` 完成后 `clip=anim_walk cursor=local=.11145607 blend0` | 每 tick `AnimTime` 逐位==oracle；Cursor==time*11；blend 9→0/tick；animTicks2..51；rem49..0；X 不动；loop 仅 #51；Step51 Add（51 placing states）/climb useCol2/shield0 |
| CHILLENTRY 2026121202（bridge 6000） | `:445` T0 `.11/9/.01/1/50`；`:448` T99 `time=.99999934 cursor=10.999992 animTicks100 rem0 loopFalse`；`:449` T100 `1/11/0/101/rem0/loopTrue` | 100 个 chilled tick 全对；101 placing states、Step101 Add、climb/shield0 |
| MIDCHILL 2026121203 | `:662` 首 chilled tick `cursor1.43 delta.110000014 blend3 time.13 animTicks7 rem44`；`:663` loop@k89 `time1 cursor11 blend0 animTicks95 rem0` | 90 steps after chill → Add（step90）；逐 tick bit==oracle |
| CHILLEXP 2026121204（chill20） | `:874` T1 `cursor.32999998 delta.109999985 blend8`；`:875-876` T19 `chilled=1`→T20 `chilled=0`；`:877` T59 `time1 cursor11 blend0 animTicks60 rem0 loopTrue` | 恰 19 chilled updates；step60 Add；逐 tick bit==oracle |
| 暖态 X / clip 不变 | `x=240.56223->240.56223`（T0）；WARM 全 51 states X 不变、`clip=anim_placeladder`、AutoAdvance false（bad 计 0） | 与源 PLACING 不走路一致 |

## 3. 新角度（R116 未覆盖，本席新增真窗证据）

### 3.1 chilled PLACING + HeadDropped（R116 仅 Core）— 真窗成立

新 seed 2026121205：先 bridge `ApplyChillToActor(6000,.4)`（ChilledTicks>0），携梯走到 PLACING，T0+5 extra → `animTicks6 rem45 time≈.06 cursor.66 blend4`（`:1089`），`ApplyDamage(400,Normal,BypassShield)` 后 `HeadDropped/health100/shield500`、rem45/anim6/time 不变；之后 110 个 Step：仍 alive/HeadDropped/Walking/LadderPlacing、rem45 冻结、X 固定、无梯无 climb；`:1094` i94 `time=.99999934 cursor=10.999992 animTicks100 rem45 loopFalse`；`:1095` i95 `time1 cursor11 blend0 animTicks101 rem45 loopTrue`；`:1096` i110 `time1 cursor11 animTicks101 rem45 health46`；`:1099` 最后 16 tick hold、`ladder=False`。— **R116 的 chilled-headless hold 在真实呈现层成立；没有提前到 50t 放梯/末帧。**

### 3.2 butter 冻结 / 解冻新的 float32 clock — 真窗成立

新 seed 2026121206：`animTicks6 rem45 time=.11999999 cursor1.3199999 blend4`（`:1310`）→ `ActorSimulation.ApplyButter` 置 400（`:1311`）→ 399 个 Step `time/animTicks6/cursor/blend4/rem45` 全冻结、`ButteredCounter=1`（`:1314`）→ 第 400 Step 归零当 tick 恢复：`time=.13999999 animTicks7 cursor1.5399998 blend3`（`:1315`）→ 再 44 updates 到 loop（update#51）后 step45 Add，`ladder/climb/shield0`（`:1316`）。与源 `IsImmobilizied→ApplyAnimRate(0)`（rate0）、`RemoveButter→UpdateAnimSpeed` 同向，时钟并未被冻结吞掉份额。

### 3.3 5-3 首通自然 Snow Pea 实弹在 PLACING 中途命中 — 首次实测

5-3 真实 chooser（`SNOW_PEA` 为 5-3 池内卡；picks `SUNFLOWER,SNOW_PEA,WALL_NUT,PUMPKIN,KERNEL_PULT,FLOWER_POT`）+ 真实卡片 `SNOW_PEA(1,1)`、`WALL_NUT(2,1)`、`SpawnZombieAtForTest("Z_22",312,1)`；new seed=2026121210。`:1741` `firstChill=-1 placingAt=178`（进 PLACING 时暖态）；`:1742` T0 `time=.02 cursor=.22 blend9 clip=anim_placeladder`；`:1744` 自然命中后首个 chilled tick **k=4** `cursor=.98999995 delta=.109999955 blend5 time=.089999996 animTicks5 rem46 chilled=999`；`:1745` `placedAt=97 hitAt=4 stepsWithChill=93 badTime=0 badCursor=0 badBlend=0 badClip=0 ladder=True climb=True shield=0`；`:1746` PASS。

**重要口径**：命中当 tick k=3 仍为暖速（前一输出 `cursor=.88 delta=.22 time=.08 animTicks4 rem47 chilled=1000`），下一 tick 起才 .11。源 `Board::UpdateGameObjects`（`Board.cpp:4983-5002`）次序 plants→zombies→projectiles：`ApplyChill→UpdateAnimSpeed` 发生在该 tick 的 `Zombie::Update→UpdateReanim` 之后，故下一 tick 才减半；项目 `Bridge.Tick`（`LevelRuntime.Advance.cs:110`，全部 actor）早于 `UpdateBattle→UpdateProjectiles`（`LevelRuntime.Update.cs:61`），实测完全同序。**这是本席独立 oracle 首版用 post-Step `ChilledTicks>0` 判当 tick rate 导致 94 条误红的原因；改成「上一 Step 末计数 >1 才判当 tick chilled」后逐 tick 全等（只改仓外 scratch）。** 不是产品 FAIL。

### 3.4 另一路 chilled-before / 绝迹对照（同 probe）

同 seed x=330 → `firstChill=186 < placingAt=255`（进 PLACING 已 chilled 931t，非中途命中；`SNOWMID-CHILLBEFORE` 记录，未计 FAIL）；x=290 → placingAt=114 且 placement 期内无 chill（normal warm 51t 完成）。说明中途命中对 x 敏感，本席用新 seed 在 x=312 找到自然可达点；不是直改 state 后门。

## 4. 5-3 UI 视觉 / 宽屏 / 截图

- fresh 截图 10 张：`runs\w5m3r12vis_800\*.png`、`runs\w5m3r12vis_1280\*.png`。**01–04 与 R11 逐字节相同**（800 01 `9F62792D…1D82`、02 `60BB2BE1…09C4`、03 `DF960352…0C0A`、04 `76306CAE…CFC1`；1280 01 `3A61D219…B055`、02 `DFF8D862…BA1C`、03 `C1C6DE9F…7FC5`、04 `AE7E9249…1A6E`）→ R116 未改这些画面像素。
- **只有 05 变**：800 `CBC14FA7249CB877…0F592829`（596769 B，R11 `ABBFCA87…`）、1280 `218D70A5B27D93D7…BEACFC4EAD`（1107480 B，R11 `40C14823…`）；原因是 R116 在 `05_53_after_ladder_scenarios` 前又追加 chilled-entry/mid-chill/chill-expiry 场景（官方 probe diff 中 `ce/cm/cx`）。已目检两张 05：屋顶/15 盆/6 卡（SUNFLOWER/WALL_NUT/TALL_NUT/PUMPKIN/KERNEL_PULT/FLOWER_POT）/太阳/探照灯/南瓜/WALL_NUT 上斜靠梯子/无头+盾 Z_22 均在位；1280 只左右多街景（root x=133），**无白边、撕裂、越框、贴图缺失或错位**。
- 800 `root=(0,0) size=(800,600) visible=(800,600) clip=True`；1280 `root=(133,0) size=(800,600) visible=(1066,600) clip=False`（两窗 `:32`）。R116 只改 sim 时钟 + `ActorSprite.SeekTimedClipAtTime` + `PlantZombieActors` 的 Z_22 PLACING 分支，无 screen pixel / viewport / WidescreenLayout 参与玩法；CoordinateGate PASS 205 files。
- R105M3 两窗 91 条 PASS/SUMMARY 归一 0 差异；`R93/R49` 双窗全绿且 R49 digest 未变。5-3 首通池 35 张/15 盆/6 卡等行（官方 90 项）全部同值。

## 5. 透明说明 / 观察（非本席产品 FAIL）

- **OBS-12-V-01（官方 probe 放宽）**：R116 把 `src\Dev\R105W5M3Probe.cs:412` 的 `z01DrawsAtClimb == 0` 改为 `==0 || ==1`，理由为 R116 完成 +1t 让全局 RNG 相位前移，普通 Z_01 走入已有梯的 Step 与无关 Z_22 进餐 Rand 重合；fresh 双窗实测 `climbStepDraws=1`，speed/anim/age%4 等其余断言不变。隔离 Core `W5M3R110Tests.WalkingIntoExistingLadder_FirstEntry_ZeroStartWalkDraws_NoReroll_NoAttacking`（`tests\…\W5M3R110Tests.cs:73`）仍 pin 0，Core 1992/0 通过。视觉席无产品级反证，但请 DATA/MECH 席核这一 predicate 放宽是否有隐藏的额外抽取。
- **OBS-12-V-02（格式）**：`ActorInstance.cs:724-725,988-989,1057-1058` 新增两行的缩进错位（仅空白，编译无错）。
- **证据限度**：全 `--mute`（未听感/录波）；未跑 CN/HD/全屏/第三窗；未跑 validate-data/golden/selftest/capability（视觉席只 three fresh probes×2 + Core + gates + 独立 scratch 真窗 800）。按 lead「立即落盘、不再扩跑」要求，本席独立 scratch **只跑了 800×600**（72/0）；双窗（800×600 + 1280×720-Wide）由 fresh 官方六跑覆盖（R116 官方 chilled 断言双窗同值），未把 scratch 未跑的 1280 计作证据。前轮 R11 旧日志未复用为本轮绿证。
- scratch 首版曾有 4 条断言自误（loop 后读 `LadderPlacing/HasLadder`、`ApplyDamageToActor` 返回值当命中条件、natural 命中 tick 用 post-Step 计数当同 tick rate），只改仓外 `W5Review12VisualProbe.cs` 后重跑 **72/0**；未计产品 FAIL，未改主仓。
- 磁力×Z22 按 §8.12 defer 未碰、不计 FAIL、不声称已修；W5 finished replay deferred；未重扫 4-1 前或第四大关旧全量。

## 6. 证据索引

- 官方：`runs\w5m3r12vis_{800,1280}\run.log`（M3，`:32,:481,:619,:623,:628,:635,:639`）、`runs\w5m3r12vis_800\build.log`；`runs\w5m3r12vis_m2_{800,1280}\run.log`、`runs\w5m3r12vis_m1_{800,1280}\run.log`；截图 `runs\w5m3r12vis_{800,1280}\[01..05]*.png`。
- 本席仓外 `work\w5-m3-review12-visual-r141\`：`run-official.ps1`（`97504728…1183D9`）、`run-core-gates.ps1`（`F217776B…AC634`）、`run-scratch.ps1`（`DA35E8FF…BEDB597`）、`summary12.py`、`core-test.log`、`coord-gate.log`、`levelid-gate.log`、`diffcheck.log`、`official-runs.txt`（`75BD0C42…D1E8150`）。
- scratch：`work\w5-m3-review12-visual-r141\scratchproj\src\Dev\W5Review12VisualProbe.cs`（SHA256 `08B2ADE2D1ACC8F4B3F66BFDC2989F6784A8E6C20D9052D7BC15DD45E340D2F0`）、`.tscn`（`02330A06…94EF56`）；`runs\w5r12v_800\run.log`（2368 行，377547 B，`E5B36EFA…3BC0CC3`）；`runs\w5r12v_800\build.log`（0 错误 174 警告，scratch 副本）；`runs\w5r12v_800\profiles\*`。
- 关键源码：`src\Actors\LadderComponent.cs:151-274`、`src\Actors\ActorInstance.cs:431-448,721-725,985-989,1054-1058`、`src\Presentation\Actors\PlantZombieActors.cs:2273-2287`、`src\Presentation\Actors\ActorSprite.cs:1352-1410`、`src\Actors\ActorSimulation.cs:319-320,331-370`、`src\Level\LevelRuntime.Advance.cs:110`、`src\Level\LevelRuntime.Update.cs:61`。
- 源：`PvzpLib\Reanimator.cpp:427-464,908-929`、`Reanimator.h:55,195`；`Lawn\Zombie.cpp:2898-2910,4074-4109,4311-4401,4626-4657,6591-6702,7526-7544`；`Lawn\Board.cpp:4981-5002`。
- 前轮对照：`docs\INDEPENDENT_W5_M3_REVIEW11_VISUAL_R141.md`、`docs\W5_M3_R116.md`；并行 `docs\INDEPENDENT_W5_M3_REVIEW12_{DATA,MECH}_R141.md`（本席未改）。
