# W5-M3 第十一轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m3-review11-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review11`。
> 项目：`D:\all\项目\PVZGodotZP`；审定基线 **HEAD=`e1176ba3e4ef1fe70d52f7ba346c482ca1336334`（`e1176ba`，R115 第十轮复审全修）**。开工 `git status --porcelain` 为空（写报告时仅见并行 DATA 席的 `INDEPENDENT_W5_M3_REVIEW11_DATA_R141.md` 与本文件未跟踪）；本席只读 production/test/data，未 commit；仓内只新增本文件。证据根=`D:\all\项目\DSH工作区`（下文相对路径默认相对此根）；原版对照=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。

已读/核对：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §0/§2/§8（首通范围、§8.12 磁力×Z22 defer）；`W5_M3_R105..R115.md`（R115/R114 全文，其余相关段）；`INDEPENDENT_W5_M3_REVIEW1..10_{VISUAL,DATA,MECH}_R141.md` 结论与 R9/R10 FAIL 全文；`W5_M2_REVIEW15..17` 结论；`git show HEAD`（R115 源码/探针/测试 diff）；源 `Zombie.cpp` 4074-4109 / 4375,4400 / 5284-5390 / 6596-6702 / 7526-7544 / 3961-3995 / 2898-2910 与 `Reanimator.cpp` 427-509 / 908-929 / 1065-1073 / 1335-1345、`Reanimator.h` 55/195；项目 `LadderComponent.cs:149-237`、`ActorInstance.cs:431-438,705-715,960-980,1030-1050`、`PlantZombieActors.cs:2132-2161,2172-2178,2273-2288`、`ActorSprite.cs:1352-1380`、`Actor.cs:732-748`、`ActorSimulation.cs:1140-1145`、`ActorDefinitions.cs:1847-1850`。

范围：只验 5-3 / 5-2 / 5-1 边界 / R115 近期改动；**首通**范围；W5 finished-adventure replay 按 `WORLD5_SCOPE` 明确 deferred；磁力吸 Z22 按 §8.12 lead 裁定 defer 到 M4 前、不阻断 M3、未改、不声称已修；未重扫 4-1 之前或第四大关旧全量。

## 0. 结论（先给 lead）

**FAIL（W5-M3 第十一轮 视觉 / 坐标 / 宽屏席，审定 HEAD e1176ba，首通范围）— 新 FAIL = 2：**

| 新 FAIL | 严重度 | 一句话 |
| --- | --- | --- |
| **W5-M3-R11-VIS-01** | 中（G2 动画速率/状态时序；5-3 首通 Snow Pea 实弹可达） | **Z_22 处在寒冰减速（`ChilledTicks>0`）时 PLACING 仍按暖态 24fps 播 `anim_placeladder` 并在 50 tick 放梯**。源 `UpdateAnimSpeed`→`ApplyAnimRate` 在 `mChilledCounter>0` 时把身体 reanim rate ×0.5（PLACING 在 `ZombieNotWalking` 列表内）：本 clip 从 24→**12fps**，光标每 tick +.11（不是 +.22）；`UpdateLadder` 等 `mLoopCount>0`，float32 oracle：chill-from-start 需 **101 次 update**、chill 在 T0 后施加需 **100 次 update** 才 loop，再下一 tick 才 `AddALadder`；项目固定 `PlaceTicks=50`、presentation 固定 `PlaceRateFps=24` 且不看 `ChilledTicks`，实测 **50 tick 放梯、每 tick +.22**。 |
| **W5-M3-R11-VIS-02** | 低（1 tick；既有，非 R115 新引入） | **暖态正常放梯也比 PvZ-Portable 早 1 tick**：源 `mAnimTime` float + `SECONDS_PER_UPDATE`（`0.01f`→double）下 50 次后为 **0.99999958 < 1**（`mLoopCount` 仍 0），第 **51** 次才到 1.0199996→clamp 1.0；`UpdateLadder` 在 `UpdateReanim` 之前，故须再下一 tick 才 `AddALadder`（transition 后 **51** steps）。项目 `Ceiling(12*100/24)=50` 每 tick 减一 → **50 steps** 就放梯。官方探针把 50/placedAt=274 当 PASS 值，是既有基线。 |

- **R115（R10-DATA-01）暖态断头修复在真实呈现层复验成立**（§2）：4 个断头时点 extra=0/5/47/49（animTicks=1/6/48/50；最后一个正是「再一步就会 AddALadder」的边界），断头后 80 个真实 `Step` 中每次只看 `Actor.Tick` 自带的 `SyncVisualFrame` 后 `Sprite.Body`：`clip=anim_placeladder` 恒、`AutoAdvance=false`、cursor 逐 tick == `min(11, animTicks·.24·11/12)`、blend == `max(0,10−animTicks)`、`LadderPlacementTicks` 冻结（50/45/3/1）、`LadderPlacingAnimTicks` 到 50 后 hold、无 AddALadder/climb、X 不动、Phase=Walking、存活只 bleed。末帧 11.0/blend0 分别连续 hold 32/37/79/80 tick；之后 bleed 死亡时 Phase=Dying、实际 clip=**anim_death**（不残留 placeladder）。
- **R114 两项 pin 仍绿**（fresh 双窗：`:481` T0 `.22/9 remaining50 dX0` → T1 `.44/8` → 末 `11.0/0/rem1`，`placingTicks=50`/`placedAt=274` 未变；`:615` pre-beat HeadDropped→Walking 暖态）。
- **fresh 官方六跑全绿**：R105 M3 800/1280 各 **84/0**；R93 5-2 各 **136/0**；R49 5-1 各 **144/0**、VALUES 91/0、digest `9C054AD5209480E2` len1068 未变；双窗 M3 的 85 条 PASS/SUMMARY 行归一 diff=0；Core **1986/0/0**；CoordinateGate PASS(205)、LevelIdGate PASS(185)、`git diff --check HEAD~1 HEAD` exit0。
- **双窗真窗探针**（800×600 与 1280×720-Wide，各 138 条 R11V 行）：归一只差 `visible size` 1 行；800 **91 pass / 5 fail**、1280 **91 pass / 5 fail** —— 5 条 fail 全部是 §3/§4 的 chilled/浮点边界 FAIL，其余 PASS。
- 与并行 DATA 席（`INDEPENDENT_W5_M3_REVIEW11_DATA_R141.md`，R11-DATA-01/02）独立得到同两项；本席是**真窗实际 `Sprite.Body` 呈现证据 + Snow Pea 实弹可达性**，非 Core 重算。

## 1. 本轮 fresh 官方双窗证据（本席实跑）

Runner=`work\r142-chooser-rerun.ps1`；M2 同前用 locale-neutral 副本 `work\r142-chooser-rerun-r13data.ps1`。Godot 全 `--mute`。驱动 `work\w5-m3-review11-visual-r141\run-official.ps1`；回执 `official-runs.txt`（6 条 rc=0 + `ALL_RUNS_DONE`，1026 B，SHA256 `00D560914DD1245C8C39ECAE52F0F2BA24159138B5AE2577AC6AF60B5C0BDF05`）。800 首跑由 runner 执行 `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly`；其余 5 跑复用（-NoBuild）。

| 检查 | 结果 | 证据（相对 DSH工作区）及 SHA256 |
| --- | --- | --- |
| `R105W5M3Probe` 800×600 | exit0；**84 pass / 0 fail**；812 行；120976 B；`:32` root=(0,0) size=(800,600) visible=(800,600) clip=True；`:623` SUMMARY；5 PNG | `runs\w5m3r11vis_800\run.log`，`595C787C063373F1BF8FF397F2F9E5C5A4B1E0EE42815C9B74526739686BD79C` |
| `R105W5M3Probe` 1280×720-Wide | exit0；**84 pass / 0 fail**；808 行；120603 B；`:32` root=(133,0) size=(800,600) visible=(1066,600) clip=False；`:623` SUMMARY；5 PNG | `runs\w5m3r11vis_1280\run.log`，`90E48E73F16800ED93C7BBEEF1879F9B1B5CB5F04CCEEE7E6DA2D5CDE01F759A` |
| `R93W5M2Probe` 800×600 | exit0；**136 pass / 0 fail**；3951 行；599186 B | `runs\w5m3r11vis_m2_800\run.log`，`9EC365B6A4A0B709811AF6A9CB22C9E6B15C76C175B1D4E122BA49C647CC8723` |
| `R93W5M2Probe` 1280×720-Wide | exit0；**136 pass / 0 fail**；3953 行；599566 B | `runs\w5m3r11vis_m2_1280\run.log`，`B52E1204018E637E45C3192754B5D5D4E24F51F35DEFEC931B2EC05892B8B866` |
| `R49W5M1Probe` 800×600 | exit0；**144 pass / 0 fail**；VALUES **91/0**；digest `9C054AD5209480E2` len1068；3083 行；429001 B | `runs\w5m3r11vis_m1_800\run.log`，`DAB026AE3EE74DD5C6A1BDFE864B9C88BD592C2F2B8118C8D5214A795A36CCA9` |
| `R49W5M1Probe` 1280×720-Wide | exit0；**144 pass / 0 fail**；VALUES 91/0 同值；同 digest/len；3080 行；429014 B | `runs\w5m3r11vis_m1_1280\run.log`，`E92E54D65D231D972DC08F3394AEA953D61CFEBA62D8D75BBD1D3DB9C4B651CF` |
| `dotnet test ... -c Debug --no-build --nologo`（Core 全量） | exit0；**通过 1986，失败 0，跳过 0**（15 s） | `work\w5-m3-review11-visual-r141\core-test.log`（334 B，`E07455547B8B759B89BF7FD8458029F745FB0088F71B8681A42A9C7D94EB0840`） |
| 静态门禁 | CoordinateGate PASS（205 files）；LevelIdGate PASS（185 files）；diffcheck exit0 0 B | `coord-gate.log`（`8DBEC905…8A42F`，110 B）、`levelid-gate.log`（`76579964…9D955`，148 B）、`diffcheck.log`（`E3B0C442…B855`） |
| 主 build | exit0；**0 errors**；首跑 255 warnings（见 §6） | `runs\w5m3r11vis_800\build.log` 86 B，`16F5947C456CACCA7E22EFE14A58C8F12A5B1B5D1869D7AC39046E1B3768A1EE` |

六份 Godot 日志尾 `META exit=0 timedOut=False`；无 `^R105M3 FAIL` / `^R93M2 FAIL` / `^R49 FAIL`。**双窗归一**：M3 85 条（84 PASS+SUMMARY）按位置配对，归一 tag/wide/out/visible/window 后 **0 差异**。R115 新增官方检查双窗同值（`:620`）：`entered=True rem0=45 anim0=6 hitState=True bad=False monotone=True remFinal=45 animFinal=50 placing=True hasLadder=False climb=False clipPre=anim_placeladder clipFinal=anim_placeladder cursorPre=1.32 cursorFinal=11 blendPre=4 blendFinal=0 x=270.77237->270.77237`。R114 官方行（`:481`）双窗同值。

复现命令（cwd `D:\all\项目\DSH工作区`）：

```powershell
pwsh -NoProfile -File work\w5-m3-review11-visual-r141\run-official.ps1
pwsh -NoProfile -File work\w5-m3-review11-visual-r141\run-core-gates.ps1
pwsh -NoProfile -File work\w5-m3-review11-visual-r141\run-scratch.ps1 -Tag w5r11v_800 -Locale en -Resolution 800x600 -TimeoutSec 900
pwsh -NoProfile -File work\w5-m3-review11-visual-r141\run-scratch.ps1 -Tag w5r11v_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -TimeoutSec 900
python work\w5-m3-review11-visual-r141\chill_oracle.py
```

## 2. R115 的 R10-DATA-01 修复 — 真窗独立复验成立（暖态）

**源**：`Zombie.cpp:4074-4077` `UpdateLadder` 在 `mMindControlled || !mHasHead || IsDeadOrDying()` 时早退（不放梯）；同 tick 末尾 `UpdateReanim()` `:4400` 无条件 `aBodyReanim->Update()` `:5389`，`anim_placeladder`（12f）以 24fps 继续走到 `mAnimTime≥1` 后 `PLAY_ONCE_AND_HOLD` 停在末帧（`Reanimator.cpp:427-464`）。`DropHead` `:3514-3530` 不动 phase/rate。

**项目 R115**：`LadderComponent.Tick`：`LadderPlacing` 时 alive/Immobilized 早退；`HeadDropped || MindControlled` 只 `LadderPlacingAnimTicks++`（上限 50）后 return，不 decrement `LadderPlacementTicks`、不 AddALadder/DetachShield/BeginClimb；正常路径每 tick `LadderPlacementTicks--` 且 remaining>0 时 `LadderPlacingAnimTicks++`；进入 PLACING（transition tick）置 `LadderPlacingAnimTicks=1`；成功/失败/破盾/割草/Reset 清 0（`ActorInstance.cs:711-715,972-976,1039-1043`）。presentation `PlantZombieActors.cs:2283` `placeElapsed = LadderPlacingAnimTicks` → `SeekTimedClipFrame(placeAnimation, elapsed, PlaceRateFps, 10)`（`ActorSprite.cs:1352-1380`：switched→`StartBlend(10)`；switched && local>0 或 elapsed 前进时 `StepBlendTick` 一次；`AutoAdvance=false`）。

**本席真窗**（800/1280 同值；scratch 副本 `work\w5-m3-review11-visual-r141\scratchproj`，只新增 `src\Dev\W5Review11VisualProbe.cs/.tscn`，主仓未动；5-3 真实 LevelScene/chooser/真实卡片种 WALL_NUT(2,0)/`SpawnZombieAtForTest("Z_22",330,0)`；**每次只看 `Step` 返回后 `Actor.Tick` 已同步的 `Sprite.Body`，不手动补 sync**）：

| 场景 | 结果 |
| --- | --- |
| 暖态正常 50t（NormalPlacing，`:2026121101`） | T0（Step 后）`clip=anim_placeladder cursor=0.22 blend=9 active=True auto=False animTicks=1 rem=50 x` 未动（`x=240.48732` 全程不变）；T1 `.44/8`；T2 `.66/7`；T9 `2.2/0 active=False`；T49 **rem1 animTicks50 cursor11 blend0**；再 Step：`placedAt=50`、HasLadderAt(2,0)、LadderClimbActive、useCol2；`NORMAL-AFTER placedAt=50 phase=Walking climb=True clip=anim_walk cursor=local=0.113575324 activeBlend=False x=240.32486`。全 50 状态 cursor/blend/active/clip/AnimTicks/rem/X `bad=0`。T0 再手动 SyncVisualFrame×2 → `.22/9` 不变（幂等）。 |
| E0 断头于 animTicks1（extra=0，`:2026121110`） | hit 前 rem50 anim1 cursor.22 blend9；`ApplyDamageToActor(handle,400,Normal,BypassShield)` → `HeadDropped=True health=100 Shield=500 LadderPlacing=True rem50 anim1 X` 不变（hitRet=False）；i=1 `anim2 cursor.44 blend8 active=True`；i=49 `anim50 cursor11 blend0`；80t 全 `clip=anim_placeladder auto=False`、cursor==公式、blend==`max(0,10−anim)`、rem 恒50、无梯/无 climb、Phase Walking、`X=240.68356` 恒定、存活 health67；末帧 hold **32t**；之后 bleed `deathAfter=109 Phase=Dying clip=anim_death`。 |
| E5 断头于 animTicks6（extra=5，`:2026121111`） | 命中前 `rem45 anim6 cursor1.32 blend4`；i=1 `anim7 cursor1.54 blend3`（继续前进、blend 4→3，**未 reset 到 10/9**）；i=44 `anim50 cursor11`；80t 存活 health34、rem 恒45、hold 37t、`X=240.52255`；`deathAfter=63 clip=anim_death`。 |
| E47 断头于 animTicks48（extra=47，`:2026121112`） | `rem3 anim48 cursor10.56 blend0`；i=1 `anim49 cursor10.780001`；i=2 `anim50 cursor11 blend0` 后 hold 79t；80t health70 rem恒3 X=240.86821；`deathAfter=115 clip=anim_death`。 |
| E49 断头于 animTicks50/rem1（extra=49，`:2026121113`，再一步就会放梯的边界） | `rem1 anim50 cursor11 blend0`；此后 80 个 Step 全 `anim50 cursor11 blend0` **hold 80t**、rem 恒1（不放梯）、无 climb、X=240.93282；health52；`deathAfter=108 clip=anim_death`。 |
| EATPLACE（R10 入口复测，`:2026121103`） | SUNFLOWER(2,0)+Z_22；`EatingActive=True Phase=Attacking clip=anim_laddereat cursor=1.725 blend=16`；同格补种 PUMPKIN → 下一 Step `LadderPlacing=True rem50 animTicks1 Walking X` 不动；T0 真实 Body `anim_placeladder .22/9 active`；50 placing states→`placedAt=50`、useCol2/climb，49 个后续 tick cursor/blend/anim 全对（bad=0）。 |

→ **R10-DATA-01 暖态关闭**（官方 `:620` + 本席 4 时机真窗）。**但该修复的 `LadderPlacingAnimTicks` 上限同样是固定 `_placementTicks=50`，未处理 chilled；见 §3。**

## 3. 新 FAIL W5-M3-R11-VIS-01（中）— chilled Z_22 PLACING 仍 24fps / 50 tick 完成（源 12fps，约 101 updates 才放梯）

### 3.1 源：chilled 的 `anim_placeladder` 速率被 `ApplyAnimRate` 减半，完成由 `mLoopCount` 决定

- `Zombie.cpp:4084-4085` `PlayZombieReanim("anim_placeladder", PLAY_ONCE_AND_HOLD, 10, 24.0f)`：`:2904-2909` 先 `PlayReanim`（`mAnimRate=24`）→ `mOriginalAnimRate=24` → **`UpdateAnimSpeed()`**。
- `UpdateAnimSpeed` `:6649-6702`：非 immobilized → `mIsEating` 假 → `ZombieNotWalking()` 为真（`:3984` 列表含 `PHASE_LADDER_PLACING`）→ `ApplyAnimRate(mOriginalAnimRate)`；`ApplyAnimRate :6640-6646`：`mAnimRate = IsMovingAtChilledSpeed() ? theAnimRate*0.5f : theAnimRate`；`IsMovingAtChilledSpeed :6596-6599` 在 `mChilledCounter>0` 为真（Z_22 非 Dancer 分支）。→ **chilled 的 `anim_placeladder` mAnimRate=12fps**。
- `ApplyChill :7526-7543`：`mChilledCounter = max(1000, …)`，末尾 `UpdateAnimSpeed()`（Snow Pea 命中当拍即把 rate 减半）。冷到期 `:4631` 也 `UpdateAnimSpeed()` 恢复 24。
- `UpdateLadder :4090-4107`：完成条件不是固定 tick，而是 `aBodyReanim->mLoopCount > 0`。`Reanimator.cpp:427-434`：`mAnimTime += SECONDS_PER_UPDATE * mAnimRate / mFrameCount`（`mAnimTime` float，`SECONDS_PER_UPDATE` double=`0.01f`，12 帧）；`:457-464` `mAnimTime>=1.0f` → `mLoopCount=1, mAnimTime=1.0f`。`UpdateLadder` 在 `UpdateReanim` 之前（`:4375,4400`）：完成的那次 update 在下一 tick 才被看到 → 再下一 tick `AddALadder`。
- **独立 float32 oracle**（`work\w5-m3-review11-visual-r141\chill_oracle.py`，按源 float/double 字面量实现）：`warm`: 第 **51** 次 update 到 1.0199996→loop（见 §4）；`chilled before entry`（rate 12 从第 1 次起）：第 **101** 次 update 到 1.0099994→loop → AddALadder 在 transition 后 **101 steps**；`warm entry T0 后立即 ApplyChill`（第 2 次 update 起 rate 12）：第 **100** 次 update → **100 steps**。

### 3.2 项目：两条路都不看 `ChilledTicks`

- 状态机：`LadderComponent` 构造 `_placementTicks = _spec.PlaceTicks`（=Ceiling(12*100/24)=**50**）；`Tick` 的 normal/headless 分支都只是 `LadderPlacingAnimTicks++`，没有 chilled 时延或按 mAnimTime 的完成条件 → chilled 仍 **50 steps** 放梯/开爬。
- 呈现：`PlantZombieActors.cs:2283-2286` `Sprite.SeekTimedClipFrame(ladderVisual.PlaceAnimation, State.LadderPlacingAnimTicks, ladderVisual.PlaceRateFps, 10)`，`PlaceRateFps` 数据为 24，无 `ChilledTicks>0 ? 0.5 : 1`；`ActorSprite.SeekTimedClipFrame:1370-1371` 积分同样固定 rate。→ 实际光标每 tick **+.22**（源应 **+.11**）。
- 对照：项目对 walker 已乘 0.5（`WalkerComponent.cs:335,489,1132,1145`），eat 用 `EatAnimationRateScale(ChilledTicks>0)`（`:834`），说明「chill 会减半 reanim」不是未采纳的通用近似；这是 PLACING 这条新路径漏了。

### 3.3 真窗证据（800/1280 同值；`run.log` 中 R11V CHILL-* 行）

**(a) 进入 PLACING 后由真实桥 `ApplyChillToActor(handle,1000,.4f)`（Snow Pea 命中同一路径）减速，`:2026121104`：**

```
R11V PASS CHILL-ENTRY bridge ApplyChillToActor(1000,.4) returns true; ChilledTicks=1000; T0 cursor unchanged 0.22
R11V CHILL-ENTRY-T0 rem=50 animTicks=1 cursor=0.22 blend=9 chilled=1000 clip=anim_placeladder
R11V CHILL-ENTRY-T1 rem=49 animTicks=2 cursor=0.44 delta=0.22 blend=8 clip=anim_placeladder chilled=999
R11V CHILL-ENTRY-T2 rem=48 animTicks=3 cursor=0.66 blend=7 ... chilled=998
R11V CHILL-ENTRY-T3 rem=47 animTicks=4 cursor=0.88 ... chilled=997
R11V CHILL-ENTRY-T4 rem=46 animTicks=5 cursor=1.1 ... chilled=996
R11V CHILL-ENTRY-RESULT placedAt=50 chilledTicksDuringPlacing=49 d1=0.22 warmRateTicks=49 ladder=True climb=True x=240.32301 chilledEnd=950
R11V FAIL CHILL-ENTRY source: while ChilledTicks>0 the placing clip advances at 12fps (delta .11/tick) - observed d1=0.22 warmRateTicks=49/49
R11V FAIL CHILL-ENTRY source: chilled ladder completion waits for mLoopCount (about 100 updates ... project placedAt=50) | placedAt=50 ... ladder=True climb=True
```

- 即：命中寒冰后 49 个 chilled placing tick 的 cursor 增量全部是 **.22**（源应 .11，恰 2×）；`placedAt=50`（源按 float oracle 应约 `k=100`）；而且真的在 T+50 `HasLadderAt(2,0)/climb=True`——提前约 50 tick 搭梯并开始爬。

**(b) 走近前就已 chilled（先 `ApplyChillToActor(2000,.4)` 再走，`:2026121105`）：**

```
R11V CHILL-BEFORE-T0 trans=447 rem=50 animTicks=1 chilled=1552 clip=anim_placeladder cursor=0.22 blend=9 active=True (source first update at 12fps => cursor .11)
R11V CHILL-BEFORE-T1 rem=49 animTicks=2 cursor=0.44 delta=0.22 blend=8 chilled=1551
R11V CHILL-BEFORE-RESULT placedAt=50 chilledPlacingTicks=49 d1=0.22 warmRateTicks=49 ladder=True climb=True x=240.72905 chilledEnd=1502
```

- 进入时已 chilled（1552 tick 余量）：源第一拍就 12fps → T0 cursor 应 **.11**，项目是 **.22**；全部 49 个后续 chilled tick 仍 +.22；placedAt=50（源 float32 oracle：**101 steps**）。

### 3.4 可达性（5-3 首通，不是直改 state）— Snow Pea 实弹真窗命中

`SnowPeaReachability`（`:2026121106`）：5-3 真实 chooser 选 `SUNFLOWER, SNOW_PEA, WALL_NUT, PUMPKIN, KERNEL_PULT, FLOWER_POT`；真实卡片 `PlantOnPreset("SNOW_PEA",1,1)` + `PlantOnPreset("WALL_NUT",2,1)`（都在预置花盆列 0..2 内）；`SpawnZombieAtForTest("Z_22",330,1)`。结果：

```
R11V PASS SNOWPEA planted SNOW_PEA(1,1) + WALL_NUT(2,1) | snow=True wall=True
R11V SNOWPEA-RESULT firstChillTick=92 chillX=290.30212 placingAt=390 placingChilledTicks=972 alive=True health=500 age=390 x=240.79706
R11V SNOWPEA-PLACE-T0 chilled=972 clip=anim_placeladder cursor=0.22 blend=9
```

→ 实弹在第 92 tick 命中并 chill（chillX 290.30）；第 390 tick 进入 PLACING 时仍 `ChilledTicks=972`，T0 的 `Body.Cursor` 已是 **.22**（源应 .11），之后按 §3.3 的暖速跑完 50t。**5-3 首通自然可达，无需任何测试后门**。池：`WORLD5_SCOPE.md:66,72` 5-3 池 35 张含 `SNOW_PEA`（#5），白天可用。

### 3.5 影响 / 返修方向（只描述，不改码）

- 视觉：chilled 的放梯动画整体快一倍（源 12fps，项目 24fps）；状态：`LadderPlacementTicks` 50→0、AddALadder/DetachShield/climb 起始都提前约 50 tick（源 100/101）。与 R115 的 HeadDropped 分支交叉时：chilled 断头后的 `LadderPlacingAnimTicks` 也应在约 100 ticks 才到 50/末帧，项目 50。任何「chilled 放梯」的官方/Core 断言目前都不存在（`W5M3R115Tests` 只测暖态），所以官方 84/0 与 Core 1986 不能反证本条。
- 方向：PLACING 的 rate/完成应由「实际累计 mAnimTime / 速率（含 chilled ×0.5、到期恢复）」派生（与 M1 Bungee 的 mAnimTime 修复同向），而非固定 50 tick；注意 §4 的 float32 边界。

## 4. 新 FAIL W5-M3-R11-VIS-02（低，1 tick，既有边界）— 暖态正常放梯比源早 1 tick

- 源 `Reanimator.h:55` `constexpr const double SECONDS_PER_UPDATE = 0.01f;`（double 值 0.009999999776482582），`:195` `float mAnimTime`，`Reanimator.cpp:434` `mAnimTime += SECONDS_PER_UPDATE * mAnimRate / mFrameCount`（double 乘积，加到 float 每步舍入）。`work\...\chill_oracle.py` 独立 float32 oracle：warm 24fps/12 帧 每 tick +.01999999955；**第 50 次后 = 0.99999958 < 1.0**；第 **51** 次 = 1.0199996 ≥1 → `mLoopCount=1`、mAnimTime clamp 1.0；`UpdateLadder` 在下一次 tick 的 `UpdateReanim` 之前运行，故 **AddALadder 在 T0 之后第 51 个 Step**。
- 项目 `ActorDefinitions.cs:1850` `PlaceTicks = Ceiling(12*100/24) = 50`；`LadderComponent.Tick` 每 tick 减一 → 第 **50** 个 Step 就 AddALadder（本席 Normal T49 rem1 → 第 50 Step `placedAt=50`）；官方 pin `placingTicks=50/placedAt=274` 也是同一假设。R9/R10 文档的「50 次 update 到 1.0」是 double 算术近似，未做 float32 舍入。
- 可见影响极小（cursor 在 50 次后 10.999995，项目 11.0；差 10ms 的过渡/放梯）；但按 G2 逐 tick 原版常量/函数属 1-tick 偏差。**本轮我把它记新 FAIL（低）并与并行 DATA 的 R11-DATA-02 同项**；它非 R115 引入，修不修由 lead 裁定。

## 5. 5-3 UI 视觉 / 宽屏 / 共享 helper 影响面

- **fresh 截图 10 张**：`runs\w5m3r11vis_800\*.png` 与 `runs\w5m3r11vis_1280\*.png`。**01–04 与 R10 逐字节相同**（800 01 `9F62792D…1D82`、02 `60BB2BE1…09C4`、03 `DF960352…0C0A`、04 `76306CAE…CFC1`；1280 01 `3A61D219…B055`、02 `DFF8D862…BA1C`、03 `C1C6DE9F…7FC5`、04 `AE7E9249…1A6E`）；**只有 05 变**：800 `ABBFCA8753C2BA07E884F9F06510885B9F8C9F86B1E8039709BD7FF0C803C465`（598495 B；R10=`299B7185…B7F6`）、1280 `40C1482315D0EF17B7402DB1763AB0C127BA95FBA5F2F8E662094D7A84735C88`（1111925 B；R10=`C20B41E1…9DF4`）——R115 在 `05_53_after_ladder_scenarios` 截图前又追加 headless-placing 场景（官方 `R105W5M3Probe.cs` diff），状态不同所致，非渲染回归。已目检两张 05：屋顶网格/15 盆/6 卡/太阳/探照灯/南瓜/WALL_NUT/斜靠梯子/头掉落物与无头 Z_22 都在位，wide 仅左右多街景（root x=133），无白边/撕裂/越框/元素缺失；01–04 哈希未变也排除了无场景改动像素回归。本轮未重做模板匹配（R9/R10 已对相同 01–04 做过，fresh 字节一致）。
- 800 `root=(0,0) size=(800,600) visible=(800,600) clip=True`；1280 `root=(133,0) size=(800,600) visible=(1066,600) clip=False`；两窗官方 85 条同值、R11V 138 条仅 1 行（visible size）差。`R11V` 的坐标相关值（x、X fix、placedAt、useCol 等）双窗逐字相同。没有新增屏幕像素参与玩法：R115 只改状态计数与呈现 elapsed 选择。
- **共享 helper 影响面**：R115 未改 `ActorSprite.SeekTimedClipFrame`，只把 PLACING 的 elapsed 来源从 `PlaceTicks−LadderPlacementTicks+1` 换成 `LadderPlacingAnimTicks`。暖态正常路径与原公式逐 tick 相同（T0..T49 elapsed 1..50；§2 bad=0）；其他调用者（Newspaper/Jack/Dancer/Bobsled/Spikeweed/Zamboni/Balloon）不受影响。R115 新 `LadderPlacingAnimTicks` 的 reset 点：OnSpawn、Reset、Mower 清盾、破盾清零、成功/目标消失；未查见泄漏。

## 6. Gate / build 透明说明

- Core 全量 1986 passed / 0 failed / 0 skipped（15 s，`--no-build`，runner 刚构建的 Debug 输出；含 `W5M3R115Tests`）。CoordinateGate PASS 205 files；LevelIdGate PASS 185 files；`git diff --check HEAD~1 HEAD` exit0。
- **build warnings**：800 首跑全量 `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` 的 `build.log`（86 B）显示「已成功生成 / 255 个警告 / 0 个错误」；同 R10 的既有多见 nullable/CS0108/CS0109 等，非 R115 新错（官方六跑与 Core 全通过）。其余 5 跑 -NoBuild（scratch 首次 build 只 `ErrorsOnly`，同样 exit0）。

## 7. 已做 / 未做 / 边界

- 未重扫 4-1 之前与第四大关旧全量；未跑 validate-data/golden/selftest/capability（视觉席只 fresh 三探针双窗 + Core + gates + 独立 scratch 真窗）；全部 `--mute`（未听感/录波）；未跑 CN/HD/全屏/第三窗；未验 finished-adventure replay（deferred）；磁力×Z22 按 §8.12 defer，未碰、不计 FAIL、不声称已修。
- 本轮新方法：① 不手动补 sync，逐 tick 只读 `Step` 返回后 `Actor.Tick` 自带 `SyncVisualFrame` 的真实 `Sprite.Body`（含 AutoAdvance），验证 R115 正常 + 4 个断头时机（含 rem1「下一步就会放梯」边界）+ 断头后 bleed 死亡切 `anim_death`；② **首次在真窗对 PLACING 构造 chilled**（进 PLACING 后 ApplyChill、进入前已 chilled 两种）并读实际 `Body.Cursor` 增量；③ **首次用真实 Snow Pea 实弹在 5-3 屋顶打出 chilled→PLACING 的自然路径**；④ float32 oracle 独立按源公式模拟 warm/chilled 的 `mAnimTime` 与 `mLoopCount` 时序。
- 未改 production/test/data，未 commit；仓内只新增本文件。并行 DATA/MECH 席若另有 FAIL，非本席发现；DATA 报告已见 R11-DATA-01/02 与本席同项，本席证据为独立真窗呈现。

## 8. 证据索引

- 官方 fresh：`runs\w5m3r11vis_800\run.log`（`:32,:481,:615,:620,:623`）、`runs\w5m3r11vis_1280\run.log`（同）；`runs\w5m3r11vis_{m2,m1}_{800,1280}\run.log`；`runs\w5m3r11vis_800\build.log`；截图 `runs\w5m3r11vis_{800,1280}\*.png`（各 5 张）。
- 本席仓外 `work\w5-m3-review11-visual-r141\`：`run-official.ps1`（1809 B，`E93C23B2…14CE`）、`run-core-gates.ps1`（921 B，`3DDD2248…BAFF`）、`run-scratch.ps1`（4339 B，`EE8B1CC4…B94A`）、`summary.py`、`chill_oracle.py`、`official-runs.txt`、`core-test.log`、`coord-gate.log`、`levelid-gate.log`、`diffcheck.log`。
- scratch：`work\w5-m3-review11-visual-r141\scratchproj\src\Dev\W5Review11VisualProbe.cs`（38438 B，SHA256 `A441943FD7CFFCB8D4EED81D1634DC5F605B359117D19FA7E934E5B93A276C94`）及 `.tscn`（207 B，`2E5B89D9…A7F2`）；`runs\w5r11v_800\run.log`（2679 行，427318 B，`72997CBC43FAC3CE4404A798AF2F4030DA577C20EE9988932552983BEC4E96E3`；`R11V SUMMARY tag=w5r11v_800 wide=0 pass=91 fail=5`）；`runs\w5r11v_1280\run.log`（2681 行，427691 B，`E04BEFF4054F998EC4B5F7C07EC54647082E305E6D993BC6FBC5947BBD881548`；`pass=91 fail=5`）。两窗 138 条 R11V 行归一仅 `visible size` 行差 1。
- 关键源码定位：`src\Actors\LadderComponent.cs:149-237`（151-170 normal/headless 计数；152-162 headless 只加 AnimTicks；228-234 进入置 1）；`src\Actors\ActorInstance.cs:431-438`（LadderPlacingAnimTicks）、`:711-715,972-976,1039-1043`（清 0）；`src\Presentation\Actors\PlantZombieActors.cs:2276-2288`（placeElapsed=AnimTicks，固定 PlaceRateFps）；`src\Presentation\Actors\ActorSprite.cs:1352-1380`（SeekTimedClipFrame）；`src\Actors\ActorDefinitions.cs:1847-1850`（PlaceRateFps=24、PlaceTicks=Ceiling(frames×100/rate)）；`src\Actors\ActorSimulation.cs:1140-1145`（ApplyChill）；`src\Actors\WalkerComponent.cs:335,489,834,1132,1145`（chill ×0.5 的既有用法）。
- 源定位：`Lawn\Zombie.cpp:4074-4109`（UpdateLadder）、`:4375,4400`（UpdateReanim 在 UpdateActions 后）、`:5284-5390`（UpdateReanim→`aBodyReanim->Update()`）、`:2904-2909`（PlayZombieReanim→UpdateAnimSpeed）、`:6596-6599,6640-6646,6649-6702`（chill 0.5 / ApplyAnimRate / UpdateAnimSpeed）、`:3984`（ZombieNotWalking 含 PLACING）、`:7526-7544`（ApplyChill→UpdateAnimSpeed）、`:4631`（冷到期 UpdateAnimSpeed）；`PvzpLib\Reanimator.cpp:427-464`（mAnimTime 增量与 ONCE_AND_HOLD loop）、`:908-929`（GetFrameTime）、`:1065-1073`（SetFramesForLayer）、`:1335-1345`（PlayReanim）、`PvzpLib\Reanimator.h:55,195`（常量类型 / float mAnimTime）；`assets_local\generated\startup_slice\reanim\json\Zombie_ladder.json`（anim_placeladder start203 end214 frame_count12）。
- 前轮对照：`docs\INDEPENDENT_W5_M3_REVIEW10_{VISUAL,DATA,MECH}_R141.md`（R10-DATA-01 与 R114 pin）、`docs\W5_M3_R115.md`；`docs\INDEPENDENT_W5_M3_REVIEW11_DATA_R141.md`（并行 DATA，R11-DATA-01/02 同项）。
