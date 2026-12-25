# W5-M3 第十一轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m3-review11-mech`（只读机制 / 音频席）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review11`。
> 项目 `D:\all\项目\PVZGodotZP`；审定代码 HEAD=`e1176ba3e4ef1fe70d52f7ba346c482ca1336334`（`e1176ba`，W5-M3 第十轮复审全修 R115）。开工时 `git status --short` 为空（无输出）。未改 production/test、未 commit；仓内只新增本文件（收尾时并行 DATA 席另有未跟踪 `docs/INDEPENDENT_W5_M3_REVIEW11_DATA_R141.md`，非本席创建）。
> 范围：只验 5-3 / 5-2 / 5-1 与 R115 近期改动；**首通**范围。W5 finished-adventure replay 与磁力吸 Z22 按 `WORLD5_SCOPE.md` §8#11/#12（及 lead 裁定）deferred，不阻断 M3，也不计 PASS/FAIL；未重扫 4-1 之前 / 第四大关旧全量。
> 原版路径：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。证据根：`D:\all\项目\DSH工作区`（下文无盘符的 `work/`、`runs/` 相对此根）。本轮 scratch=`work\w5-m3-review11-mech-r141`。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第十一轮机制 / 音频席（HEAD e1176ba，首通范围）：新 FAIL = 1，`W5-M3-R11-MECH-01`（中高，G2 / G5；5-3 首通可达）。**

| 新 FAIL | 严重度 | 一句话 |
| --- | --- | --- |
| **W5-M3-R11-MECH-01** | 中高（G2 动画速率 / 状态机完成时刻；G5 Snow Pea × Z_22 Ladder；首通可达） | **Z_22 在 `PHASE_LADDER_PLACING` 期间处于 chilled（Snow Pea / Ice-shroom 的 chill，`ChilledTicks>0`）时，项目完全忽略源 `ApplyAnimRate` 的 0.5×：`LadderPlacementTicks` 仍固定 50 tick、`anim_placeladder` 仍按 24fps（cursor 每 tick +.22）推进 → 放梯/卸盾/开始爬梯比源早一倍，动画快一倍。** 源 `PlayZombieReanim(...,24)`→`UpdateAnimSpeed`→`ApplyAnimRate` 对 `IsMovingAtChilledSpeed()` 乘 0.5 → `mAnimRate=12`，12 帧需 **100 次 update** 才 `mLoopCount>0`，`UpdateLadder` 下一 tick（T+100）才 `AddALadder`；中间受 chill / chill 到期的 tick 数按源速率积分（实测应为 90 / 60，项目都 50）。 |

- **R115 目标修复本席独立复验成立（warm 路径）**：`HeadDropped` 在 PLACING 任意偏移（fresh 6 seeds：rem 50/49/41/26/2/1）→ 完成倒计时冻结、`anim_placeladder` 独立时钟走到 50 并 hold、无 AddALadder、无 climb、X 不变、只 bleed（每 tick 1 draw），双窗官方 R115 行同为 PASS。
- **fresh 官方六跑全绿**：R105 5-3 800×600 / 1280×720-Wide 各 **84 pass / 0 fail**；R93 5-2 双窗各 **136/0**；R49 5-1 双窗各 **144/0**；Core **1986 passed / 0 failed / 0 skipped**；两个静态 gate PASS。它们都是 warm（无 chill）场景，因此抓不到 §2 的 chilled FAIL。
- 本轮新方法：① 首次沿 `PlayZombieReanim → UpdateAnimSpeed → ApplyAnimRate → IsMovingAtChilledSpeed` 把 **chill × PLACING** 纳入源逐 tick oracle（chilled-at-entry / mid-chill / chill 到期 三种 schedule）；② R115 用 6 个全新 seed × 6 个断头偏移（含 `rem=1 / anim=50` 末帧边界）独立动态复验 + butter 冻结/解冻 399+1 tick 调度；③ 全部 Godot runner `--mute`，不作听感断言。

## 1. 本轮 fresh 实跑（HEAD e1176ba）

| 项 | 结果 | 证据（相对 `D:\all\项目\DSH工作区`）及 SHA256 / 大小 |
| --- | --- | --- |
| 官方 runner 内 Debug solution fresh build（`dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly`） | exit0；**0 warnings / 0 errors**（4.54 s） | `runs\w5m3r11mech_800\build.log`，84 B，`9C9F2C7D36B9FA4572D08CE2C13B112764EED4254AB402B69E2B02B59382C9C2` |
| 官方 R105 5-3 800×600（默认 runner，`--mute`） | exit0；**84 pass / 0 fail** | `runs\w5m3r11mech_800\run.log`，120586 B，`82E527DB627638458175F27EFB4A5050D2C101233BC951DB0FB92FBA262CAC79` |
| 官方 R105 5-3 1280×720 Wide（`-NoBuild`，同 fresh DLL） | exit0；**84 pass / 0 fail** | `runs\w5m3r11mech_1280\run.log`，120582 B，`3320F34014119515F3E592B7F59954ACC732CAB503577D0E38D767E89CC21AF9` |
| 官方 R93 5-2 800×600（locale-neutral runner，`-NoBuild`） | exit0；**136 pass / 0 fail** | `runs\w5m3r11mech_m2n_800\run.log`，599774 B，`0E92BDCB1948DAF8F532131947388A26AFF90DEFCB73E47D4A1893AE13306CD8` |
| 官方 R93 5-2 1280×720 Wide（同 runner，`-NoBuild`） | exit0；**136 pass / 0 fail** | `runs\w5m3r11mech_m2n_1280\run.log`，599955 B，`6A99E7D6983705DB6E214AEA203031E831354827965228E8F177ABCEAB6B7B5F` |
| 官方 R49 5-1 800×600（`-NoBuild`） | exit0；**144 pass / 0 fail** | `runs\w5m3r11mech_m1_800\run.log`，429263 B，`282591500A1E66AE0A6BCEE0451BC3D38BE526C455550B1EB08A87EA234BA6A0` |
| 官方 R49 5-1 1280×720 Wide（`-NoBuild`） | exit0；**144 pass / 0 fail** | `runs\w5m3r11mech_m1_1280\run.log`，429276 B，`FD80B6CD9D0C223F1CDDB99C5A45FBD7AE44404BDA57063D8D8CA14B971BB7C7` |
| Core 全量 `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo` | exit0；**1986 passed / 0 failed / 0 skipped**（15 s） | `work\w5-m3-review11-mech-r141\core-full-tests.out`，334 B，`E07455547B8B759B89BF7FD8458029F745FB0088F71B8681A42A9C7D94EB0840` |
| 仓外独立 Core scratch `W5Review11Probe`（HEAD 源拷贝，见 §2–§3） | exit0；**10 OK / 4 BAD**（4 BAD 均为 `W5-M3-R11-MECH-01`：chilled×2 / mid-chill / chill-expiry） | `work\w5-m3-review11-mech-r141\scratch-probe-run.log`，3448 B，`071A2E8FF99315BF6FB0611B96F65241AF48A211B97FCD8EFD59A2CFF6C68294`；`...\scratchcore\Program.cs` 16538 B，`F647B8C5FD1D880A15459D567A1641D77C4D4BCFE3C6A5A84849DB7E61BA836E` |
| CoordinateGate / LevelIdGate | 各 PASS（205 / 185 files，exit0） | `work\w5-m3-review11-mech-r141\coordgate.log`（110 B，`8DBEC905…8A42F`）；`...\levelidgate.log`（148 B，`76579964…9D955`） |

六份 Godot runner 全部 `exit=0 timedOut=False`，日志无 `^R105M3 FAIL` / `^R93M2 FAIL` / `^R49 FAIL` 行；全部 `--mute`。跑法同前：`work\r142-chooser-rerun.ps1`（R105/R49，`-Locale en`）与 `work\r142-chooser-rerun-r8mech.ps1`（R93，locale-neutral）；R105 800 由官方 runner 现时 fresh build，其余 `-NoBuild` 用同一 DLL。

官方 R105 双窗的 R115 行（800 与 1280 字面相同，`equal=True`）：
`R105M3 PASS R115 Z22 PLACING mid HeadDropped (BypassShield body500→100 at rem45): completion frozen rem45/no AddALadder/no climb/X unchanged; anim_placeladder keeps advancing elapsed→50 final cursor11.0 blend→0 hold; alive bleeding only | entered=True rem0=45 anim0=6 hitState=True bad=False monotone=True remFinal=45 animFinal=50 placing=True hasLadder=False climb=False clipPre=anim_placeladder clipFinal=anim_placeladder cursorPre=1.32 cursorFinal=11 blendPre=4 blendFinal=0 x=270.77237->270.77237 shield0=500 health=43`
（R114 双窗 T0 .22/blend9、T1 .44/blend8、末 tick cursor11/blend0/remaining1 与 T+50 AddALadder 仍绿。）

## 2. 新 FAIL 详证 — W5-M3-R11-MECH-01：Z_22 PLACING 期间 chilled 时，放梯动画时钟与完成时刻完全忽略源 0.5× anim rate

### 2.1 源：PLACING 的 `PlayZombieReanim` 之后 `UpdateAnimSpeed` 会按 chill 把 `mAnimRate` 减半；`UpdateLadder` 以 `mLoopCount>0` 为完成门

- `Zombie::UpdateLadder` `Zombie.cpp:4074-4086`：`PHASE_LADDER_CARRYING && HEIGHT_ZOMBIE_NORMAL && FindPlantTarget(ATTACKTYPE_LADDER)` → `StopEating(); mZombiePhase=PHASE_LADDER_PLACING; PlayZombieReanim("anim_placeladder", REANIM_PLAY_ONCE_AND_HOLD, 10, 24.0f)`。
- `Zombie::PlayZombieReanim` `:2898-2910`：`aBodyReanim->PlayReanim(theTrackName, theLoopType, theBlendTime, theAnimRate)`（`:1335-1345` 先 `mAnimRate=theAnimRate`）→ `mOriginalAnimRate=theAnimRate` → **`UpdateAnimSpeed()`**。
- `Zombie::UpdateAnimSpeed` `:6649-6702`：不是 `IsImmobilizied()`；`mIsEating` false（`StopEating` 已调）；`ZombieNotWalking()` 对 `PHASE_LADDER_PLACING` 返回 true（`:3984`）→ `ApplyAnimRate(mOriginalAnimRate)`。
- `Zombie::ApplyAnimRate` `:6640-6647`：`aBodyReanim->mAnimRate = IsMovingAtChilledSpeed() ? theAnimRate * 0.5f : theAnimRate;`。`IsMovingAtChilledSpeed` `:6596-6632`：`mChilledCounter > 0` 即 true（LADDER_ZOMBIE 非 DANCER）。**故 chilled 时 `mAnimRate=12fps`，暖时 24fps。**
- `Zombie::ApplyChill` `:7526-7544`：`if (!CanBeChilled()) return;` → `mChilledCounter = max(1000, mChilledCounter)`（IceTrap 为 2000）→ **`UpdateAnimSpeed()`**（立即把当前 clip rate 减半）。`CanBeChilled` `:8039-8063` 不排除 `PHASE_LADDER_PLACING`。`UpdatePlaying` `:4626-4633`：`mChilledCounter--`，归零时 `UpdateAnimSpeed()` 恢复全速。
- `Reanimation::Update` `PvzpLib\Reanimator.cpp:427-469`：`mAnimTime += 0.01f * mAnimRate / mFrameCount;`（`:434`）；`REANIM_PLAY_ONCE_AND_HOLD` 在 `mAnimTime>=1.0f` 时 `mLoopCount=1; mAnimTime=1.0f;`（`:457-463`）。`anim_placeladder` 12 帧 → 暖 24fps 每次 update +.02（**50 次 update** 到 1.0）；chilled 12fps 每次 update **+.01（100 次 update）**。
- `Zombie::UpdateLadder` `:4088-4107`：`else if (PHASE_LADDER_PLACING)` 先看 **`aBodyReanim->mLoopCount > 0`**，才 `FindPlantTarget`/`AddALadder(aPlant->mPlantCol,mRow)`/`PlaySample(SOUND_LADDER_ZOMBIE)`/`mZombieHeight=HEIGHT_UP_LADDER`/`mUseLadderCol=…`/`DetachShield()`。因此 chilled 时 AddALadder/卸盾/开始爬梯在 **T+100**（transitions tick 算第 1 次 update），而非 T+50；动画帧前进速度也恰为暖的一半。

### 2.2 项目：`LadderComponent` 的完成倒计时与 `LadderPlacingAnimTicks` 都是固定 1 tick 步进，没有任何 `ChilledTicks` 因子；presentation 把 elapsed 以固定 24fps 取帧

- `src\Actors\LadderComponent.cs:151-170`（R115 后）：`if (actor.LadderPlacing) { … actor.LadderPlacementTicks--; if (actor.LadderPlacementTicks > 0) { if (actor.LadderPlacingAnimTicks < _placementTicks) actor.LadderPlacingAnimTicks++; return; } … AddLadderAt … }`；`:228-230` 进入 PLACING 时 `LadderPlacementTicks = _placementTicks`（`_spec.PlaceTicks`，来自 `ActorDefinitions.cs:1848-1850` `PlaceFrameCount=12, PlaceRateFps=24 → PlaceTicks=50`）、`LadderPlacingAnimTicks = 1`。全文件 **grep `Chill` = 0 条**。
- `src\Actors\ActorDefinitions.cs:1847-1850`：`PlaceAnimation="anim_placeladder"`, `PlaceFrameCount=12`, `PlaceRateFps=24`, `PlaceTicks = ceil(12*100/24)=50`（只有暖速率常量）。
- `src\Presentation\Actors\PlantZombieActors.cs:2276-2287`：`var placeElapsed = Math.Max(0, State.LadderPlacingAnimTicks); Sprite.SeekTimedClipFrame(ladderVisual.PlaceAnimation, placeElapsed, ladderVisual.PlaceRateFps, 10)`。
- `src\Presentation\Actors\ActorSprite.cs:1352-1379`：`localFrame = Math.Min(count-1, elapsedTicks * rateFps/100 * (count-1)/count)`，`rateFps` 就是传进来的 `PlaceRateFps=24`；没有任何 chill ×0.5。即 `anim_placeladder` 的 cursor 每 tick +0.22（elapsed 1→.22 … 50→11.0），无论 `ChilledTicks`。
- 对照项目自己已知的源规则：`WalkerComponent.cs:1132,1145` 的爬梯/StopEating 同 tick 速率都写 `ScaleAwareRate(...) * (actor.ChilledTicks > 0 ? 0.5f : 1f)`；`NightPlantComponents.cs:232-236` 的 `CanBeChilled` 允许 PLACING（只按 Phase Vaulting/EnteringPool/… 排除，`LadderPlacing` 时项目 `Phase==Walking`）；`ActorSimulation.cs:317-320` 每 tick 先 `ChilledTicks--`。说明 chill 是可达且项目已认的 anim-rate 因子，只是 LadderComponent / PLACING presentation 漏了它。

### 2.3 本席独立 Core 动态复现（仓外 scratch，真实 `ActorSimulation.Step`；参照原版公式独立 oracle）

夹具：`work\w5-m3-review11-mech-r141\scratchcore\Program.cs`（只读取/复制 HEAD 源码到仓外，`WalkerComponent.cs` SHA `B966DEC…C6934A`、`LadderComponent.cs` SHA `F42C82F…95D9349`、`ActorInstance.cs` SHA `C5DE207…A1D0B` 均与主仓 HEAD 相同；Program 用 `Host : NullActorHost, IActorHost`，Roof，P_04 WALL_NUT x=200 row0 + Z_22 x=330 row0，`GroanCounter=1e6`，`AddLadderAt` 用 HashSet；`ActorSimulation.ApplyChill` 对 Z22 返回 True）。
**源 oracle**：`animTime=0`、每次 update `+.01*rate/12`，`rate = ChilledTicks>0 ? 12 : 24`（`ChilledTicks` 按项目/源的 top decrement 后取值）；达到 1.0 的那次 update 数 N = `AddALadder` 的 placing Steps 数（暖 N=50 已由两个 warm seed 控制验证）。

| 场景 | seed | 实测（项目 `LadderPlacing` 状态 Steps 到完成） | 源应为（oracle） | 结论 |
| --- | --- | ---: | ---: | --- |
| **Warm control**（无 chill） | `0xA1100001`（transAge 225）/ `0xA1100002`（221） | **50**（两 seed；ladderAdded、climb、shield0、X 不动、anim→50→reset0） | 50 | OK（control） |
| **Chilled-at-entry**（spawn 时 `ApplyChill(6000,.4)`，trans 时 ChilledTicks 5557 / 5561） | `0xA1110001`（transAge 443）/ `0xA1110002`（439） | **50**（两 seed；50 tick 末 `LadderPlacing=false`、`HasLadderAt(2,0)=true`、`LadderClimbActive=true`、Shield0） | **100** | **BAD ×2** |
| **Chill 中途**（先 9 warm Steps，`animTicks=10, rem=41` 时 `ApplyChill(6000,.4)`） | `0xA1110003` | **总 50**（=9+41） | **90** | **BAD** |
| **Chill 20 tick 后到期**（transition 后 `ApplyChill(20,.4)`） | `0xA1110004` | **50**（chilledUpdates=19、warmUpdates=32 到项目完成时） | **60** | **BAD** |

关键原文（`work\w5-m3-review11-mech-r141\scratch-probe-run.log`）：
- `BAD  P11 CHILLED-SPAWN placing seed=0xA1110001 transAge=443 | applied=True chillAtTrans=5557 speed=0.804690 trans rem=50 anim=1; actualStepsToComplete=50 sourceExpectedSteps=100 sourceAnimTimeReached=0.510 firstAnimMismatchStep=4 [animTicks=5 projCursor=1.100000 srcFrame=0.550000 srcAnimTime=0.050] ladder=True adds=1 climb=True shield=0 hp=500 chilledEnd=5507`
- `BAD  P11 CHILLED-SPAWN placing seed=0xA1110002 transAge=439 | applied=True chillAtTrans=5561 speed=0.809168 trans rem=50 anim=1; actualStepsToComplete=50 sourceExpectedSteps=100 sourceAnimTimeReached=0.510 firstAnimMismatchStep=4 [animTicks=5 projCursor=1.100000 srcFrame=0.550000 srcAnimTime=0.050] ladder=True adds=1 climb=True shield=0 hp=500 chilledEnd=5511`
- `BAD  P11 CHILL-MID placing seed=0xA1110003 afterWarmSteps=9 | applied=True animAtChill=10 remAtChill=41 speed=0.805662; actualTotalSteps=50 sourceExpectedSteps=90 sourceAnimTimeReached=0.610 ladder=True climb=True hp=500`
- `BAD  P11 CHILL-EXPIRE placing seed=0xA1110004 | applied=True; actualSteps=50 sourceExpectedSteps=60 (chilledUpdates=19,warmUpdates=32) sourceAnimTimeReached=0.830 chilledEnd=0 ladder=True climb=True hp=500`
- `===== TOTALS ok=10 bad=4 =====`

含义：chilled-at-entry 下，项目在 50 步时 `LadderPlacingAnimTicks=50` → 呈现 cursor=11.0（末帧）、blend 已到 0；同一时刻源只完成 50 次 update、`mAnimTime≈0.51`（frame≈5.5，远未到 11），`UpdateLadder` 读到 `mLoopCount=0` 因而 **还未 AddALadder / 未 DetachShield / 未开始爬梯**。第 4 个后续 tick（第 5 次 update）项目 cursor 1.10 vs 源 0.55，正是 2× 速率。mid-chill（T+10 后降温）应为 90 步，项目 50 步；20 tick chill 到期应为 60 步，项目 50 步 —— 说明不是「把 50 简单乘 2」就完，必须按源逐 tick 的 rate（24/12，`ApplyChill` 立即修速、到期 `UpdateAnimSpeed` 恢复、`Immobilized` 归零）积分。

### 2.4 可达性（5-3 首通，不是探针专用状态）

- 5-3 `allowedZombies = [ZOMBIE, CONEHEAD_ZOMBIE, LADDER_ZOMBIE]`；chooser pool 含 **`SNOW_PEA`**（`src\Data\Levels\5-3.json:35`）与 `ICE_SHROOM`（`:44`），5-1 起就在池。雪豆（Snow Pea）是直线单体弹：`LevelRuntime.Update.cs:617-628` 在 `DoImpact` 先对 `zombie` 调 `ApplyChillToActor(zombie.Handle, projectile.ChillTicks, projectile.ChillSpeedFactor)`，**再** `ApplyDamageToActor`；不检查目标当前是否正在 PLACING，也不要求伤害穿透梯盾（chill 先于伤害/护盾吸收）。`projectile.ChillTicks=1000` > 源所需 100 tick。
- 项目 `ActorSimulation.ApplyChill(z,6000,.4f)` 在本席 Z22 场景返回 **True**（`chilledAtTrans=5557/5561`），说明门可过；源 `CanBeChilled`（`:8039-8063`）也不排除 `PHASE_LADDER_PLACING`（只排 ZAMBONI/Bobsled/Digger/Rising/Dancer/mind-controlled 等），`ApplyChill` 调 `UpdateAnimSpeed` 直接作用在 `anim_placeladder`。
- 自然路径：Z_22 携梯走到 WALL_NUT/TALL_NUT/PUMPKIN 前，在 50-tick（源 100-tick）PLACING 窗内被一颗 Snow Pea（或 Ice-shroom 的 `ApplyChill(true)` → 冰期 `Immobilized` 结束后的 chill 剩余期）命中即可；`chilled` 是 5-3 高频情况，不是冷门边界。

### 2.5 为何不是已接受 OBS / 前轮已覆盖项

- 前 10 轮 `INDEPENDENT_W5_M3_REVIEW*_R141.md` / `W5_M3_R105..R115.md` 全文检索 `chill`（含 冷）无任何关于 PLACING 的条目；`placeladder` 的 10 条命中也全部只是暖 24fps 的 R114/R115 修正 / 视觉计数。R114/R115 的官方 check 与 Core `W5M3R115Tests`（3 seeds）都在暖态（BypassShield 断头，无 chill），未构造 `ChilledTicks>0` 的 PLACING。
- 不是已接受的 OBS：这不是 pre-beat 假 Attacking 的短窗姿态近似（R6/R7/R8/R9），不是 `IsEating` 派生谓词，也不是 deferred 的磁力×Z22 或 finished replay。它是源 `ApplyAnimRate` 明文的 0.5× 因子在 PLACING clip 与完成门上的遗漏，持续整个 50–100 tick 放梯阶段，并改变玩法完成时刻（AddALadder / DetachShield / HEIGHT_UP_LADDER 提前约 50 tick）。
- 按 G2（动画速率/衔接/状态机时序）与 G5（新僵尸×全部植物的互动：Snow Pea chill × Ladder）计产品级 FAIL；不是 RNG 计数问题（chilled 的吃拍 8t 等前轮已修，不在本条）。

### 2.6 影响 / 修复方向（供制作）

- 影响：chilled Z_22 的 `anim_placeladder` 以 24fps（应 12fps）播放，50 tick 就到末帧；放梯完成、`ladder_zombie` 音效、卸盾、开始爬梯约提前一倍；对 5-3 的塔防线/Tall-nut 时间窗有玩法后果（雪豆流是常用打法）。
- 修复方向：让 PLACING 的完成门与 animation 时钟按源 `mAnimRate` 累积，而不是 1 tick 固定步：`rateFps = PlaceRateFps * (chilled ? 0.5f : 1f)`（`Immobilized` 时 rate 0），`animTime += 0.01*rateFps/PlaceFrameCount`；`mLoopCount>0`（`animTime>=1`）后的下一 tick 才 AddALadder/DetachShield/BeginClimb；受 mid-chill / chill 到期时每 tick 重取 `ChilledTicks>0`（`ApplyChill` 立即生效、到期恢复）。R115 的 `LadderPlacingAnimTicks` 独立计数（用于断头后继续）也应改为 rate-aware（或存 `animTime`），断头后 chilled 时同样应按 12fps 到末帧。补 Core/官方：warm 50；chilled-at-entry 100（cursor 每 tick +.11、末帧 11.0 在 100 次 update）；mid-chill 90；20-tick chill 到期 60；可加断头后 chilled 的 hold 帧时机。

## 3. R115 目标修复的独立复验（warm 路径成立）与全链

### 3.1 `HeadDropped` 落在 PLACING：独立 6 seed × 6 偏移（含末帧边界）

夹具/命令同 §2.3。每例：RunToPlacing（`rem=50, anim=1`）→ 再跑 `extra` 个真实 Step → `ApplyDamage(400, Normal, host, DamageFlags.BypassShield)`（Z22 body 500→100，`HeadDropped=true`、shield 仍 500、`LadderPlacing` 仍 true、`rem/anim` 当场不变）→ 80 个真实 Step（每步 `host.Advance(); ActorSimulation.Step`），断言：存活 80 tick、每 tick 恰 1 个 bleed draw（RNG clone 差分）、`LadderPlacing` 仍 true、`LadderPlacementTicks==remHit` 冻结、`LadderPlacingAnimTicks==min(50,animHit+i+1)`、无 AddLadder（`HasLadderAt(2,0)=false`）、无 climb、`ComponentOwnsWalk=true`、`Phase=Walking`、`X==xHit`、末 `animTicks=50` 并 hold。

| extra（断头前额外 placing tick） | seed | remHit / animHit | 80 tick 后 | hp（100→…） | x |
| ---: | --- | --- | --- | --- | --- |
| 0（transition 当拍断头） | `0xA1120001` | 50 / 1 | anim50、rem50、placing、无梯/无 climb、bad=0、badDraws=0 | 58 | 240.3327 不变 |
| 1 | `0xA1120002` | 49 / 2 | anim50、rem49、同上 | 43 | 240.3214 不变 |
| 9 | `0xA1120003` | 41 / 10 | anim50、rem41、同上 | 55 | 240.4998 不变 |
| 24 | `0xA1120004` | 26 / 25 | anim50、rem26、同上 | 37 | 240.5254 不变 |
| 48 | `0xA1120005` | 2 / 49 | anim50、rem2、同上（heldAt50=80） | 79 | 240.7814 不变 |
| 49（**rem=1, anim=50 已到末帧**） | `0xA1120006` | 1 / 50 | anim50、rem1、placing、无梯/无 climb、bad=0 | 34 | 240.4392 不变 |

六例全部 `OK`（原文见 `scratch-probe-run.log` 的 `P11 R115 headdrop …` 行）；证明 R115 在 rem 50→1 各偏移（含「动画已到末帧、只剩最后一 tick 完成」）都阻止 AddALadder/DetachShield/BeginClimb，而 `LadderPlacingAnimTicks` 继续到 50 并 hold，仅 bleed。
同 seed 无伤对照与 completion control：`0xA1140001` `steps=50 ladder=True adds=1 climb=True shield=0 animAfter=0 hp=500 speed=0.261272` → 正常 50t 完成未被 R115 改变；warm 两 seed 亦 50 steps。

### 3.2 butter 冻结 / 解冻时的 placing 时钟（R115 后回归，额外新调度）

`0xA1130001`：进入 PLACING 后 10 tick（`rem=40, anim=11`）→ `ActorSimulation.ApplyButter(z,host)=True`（`ButteredCounter=400`）→ 实际观测：**399 个 Step 中 rem/anim 均冻结**（`badFrozen=0`）、第 **400** 个 Step 解冻并 `rem=39`，随后正常完成（ladder、climb、hp500、`LadderPlacing=false`）。与源 `IsImmobilizied()` 时 `UpdateAnimSpeed` 置 rate0、`mButteredCounter--` 归零的 `RemoveButter→UpdateAnimSpeed` 同向；R115 的 `if (!IsAlive || Immobilized) return` 未破坏 butter 路径。

### 3.3 R114/R115 官方回归与音频

- 官方双窗 R114 正常 placing 行仍绿（warm：T0 cursor .22/blend9/rem50/dX0；T1 .44/8；last 11.0/0/rem1；placingTicks=50 placedAt=274 未变）；R115 断头行双窗 84/0（§1）。
- 官方双窗 84/0 仍包含此前各轮（R106–R113）的全部 checks；R115 commit 只改 `ActorInstance.cs` / `LadderComponent.cs` / `PlantZombieActors.cs` + R105 probe + tests/docs（`git show --stat e1176ba`），**无音频调用 / 资源 / RNG 新改动**；未发现新的音频/漏调用 FAIL。全部 runner `--mute`，不作实声听感/声卡延迟 PASS。
- 5-2（R93）与 5-1（R49）双窗重新实跑 136/0、144/0，未见 R115 破坏；未重开 4-1 前/第四大关旧全量（范围外）。

## 4. 探针自校 / 透明记录（非产品 FAIL）

- 独立 scratch 的源 oracle 首版把「项目完成那一 Step」也算进源 update，导致 `sourceExpectedSteps=9999`（`at` 永远到不了 1.0，因为项目 50 步就停）；这是 **oracle 自误**，不是产品。改为纯源时间线 helper `SourcePlacingStepsChilled(animTime, steps, chillLeftAfterStep)`（逐 tick 先减 `mChilledCounter`、再按 12/24 累加，达到 1.0 的 update 数即完成步数），warm control 得 50 与两个 warm seed 实测一致后才采信；重跑得到 `10 OK / 4 BAD`。
- 初版 CHILL-EXPIRE 手算 59 与 helper 60 有 1 tick 出入，按源顺序（`mChilledCounter--` 到 0 的那一 tick 已恢复 24fps）复核为 **60**（19 个 chilled update + 之后 warm），与 helper 一致。
- 本轮未改 production/test/data，未 commit；只在仓内新增本报告。临时 scratch 与日志在仓外 `work\w5-m3-review11-mech-r141`。

## 5. OBS / 限制

- **OBS-11-01（既有，未变）**：R115 未动 `MindControlled` 的 PLACING 路径（`LadderComponent.cs:154` 把 `MindControlled` 归入「时钟继续但完成冻结」）；源 `StartMindControlled` 只置 flag，`UpdateLadder` 因 `mMindControlled` 早退、`UpdateReanim` 继续 —— 静态同向，5-3 首通未构造自然 mind-control placing；不计 FAIL。
- 本席对 `W5-M3-R11-MECH-01` 的动态证据是 **Core `ActorSimulation.Step` 状态/计数**（4 个 chilled 场景 + 2 个 warm 控制）＋源公式；呈现层 `Body.Cursor` 的 24fps 换算由已读 `SeekTimedClipFrame` 公式（`elapsed*PlaceRateFps/100*11/12`）得出，prior R114 官方已实测 elapsed↔cursor 对应；**本席未另写 Godot 真窗 chilled 探针**（视觉像素/真窗归 VISUAL 席），未做 800/1280 像素对比。
- 未跑 validate-data / golden / selftest / capability / 完整 20 波自然通关 / 奖励存档 / 实声听感；不把它们写成 PASS。机制席本轮范围 = fresh 官方六跑 + Core + 静态 gate + 独立 Core scratch。
- 未重扫 4-1 之前或第四大关旧全量；W5 finished replay 与磁力×Z22 仍 deferred（§8#11/#12），未计 PASS/FAIL；未声称已修。

## 6. 复现 / 证据索引

```powershell
# cwd = D:\all\项目\DSH工作区；项目根 D:\all\项目\PVZGodotZP（HEAD e1176ba）
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r11mech_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r11mech_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5m3r11mech_m2n_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5m3r11mech_m2n_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r11mech_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r11mech_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
dotnet test "D:\all\项目\PVZGodotZP\tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj" -c Debug --no-build --nologo
# 仓外独立 Core scratch（复制 HEAD 的 Core/Data/Actors/Simulation + LevelSceneRoute，不写主仓）
dotnet run --project work\w5-m3-review11-mech-r141\scratchcore\W5Review11Probe.csproj -c Debug --nologo
pwsh -NoProfile -File D:\all\项目\PVZGodotZP\tools\fidelity\CoordinateGate.ps1
pwsh -NoProfile -File D:\all\项目\PVZGodotZP\tools\fidelity\LevelIdGate.ps1
```

- 新 FAIL 关键行：`work\w5-m3-review11-mech-r141\scratch-probe-run.log` 的 4 条 `BAD P11 CHILLED-*` / `CHILL-MID` / `CHILL-EXPIRE`；`scratchcore\Program.cs` 的 `ProbeChilledFromSpawn` / `ProbeChillMidPlacing` / `ProbeChillExpiresMidPlacing` 与 `SourcePlacingStepsChilled`；项目 `src\Actors\LadderComponent.cs:151-170,228-230`、`src\Presentation\Actors\PlantZombieActors.cs:2276-2287`、`src\Presentation\Actors\ActorSprite.cs:1352-1379`、`src\Actors\ActorDefinitions.cs:1847-1850`、`src\Level\LevelRuntime.Update.cs:617-628`；源 `Lawn\Zombie.cpp:2898-2910,4074-4109,4626-4633,6591-6647,6649-6702,7526-7544,8039-8063`、`PvzpLib\Reanimator.cpp:427-469,1335-1345`。
- 静态 gate：`work\w5-m3-review11-mech-r141\coordgate.log`（PASS 205 files）、`...\levelidgate.log`（PASS 185 files）。
- 本轮只新增本文件；未改 production/test、未 commit。

## 7. 最终判定

**FAIL — W5-M3 第十一轮机制 / 音频席，HEAD e1176ba，首通范围：新 FAIL=1（`W5-M3-R11-MECH-01`，中高；G2/G5）。** R115 对 PLACING 中途断头（含 rem=1/anim=50 末帧、butter 冻结/解冻与 warm 正常完成）的修复经独立 fresh 6 seed + 官方双窗 84/0 复验成立；官方六跑、Core 1986/0、两静态 gate 全绿。但 **Z_22 PLACING 期间 `ChilledTicks>0` 时，项目 `LadderComponent`/presentation 完全忽略源 `ApplyAnimRate` 的 0.5× 因子：`anim_placeladder` 与完成倒计时仍 24fps/50t（应 12fps/100t；mid-chill 90、到期 60），AddALadder/卸盾/爬梯提前约一倍**；5-3 pool 的 SNOW_PEA/ICE_SHROOM chill 可达。按 FIDELITY_GATES §4 任一产品 FAIL 即打回修复并重做三遍独立验证，本轮不可发布。磁力×Z22 与 W5 finished replay 仍 deferred，未计 PASS/FAIL；本席只新增本报告。
