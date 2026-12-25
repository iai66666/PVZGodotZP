# W5-M3 第十轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m3-review10-data`（只读数据 / 交互 / 预览席；未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review10`。
> 项目 `D:\all\项目\PVZGodotZP`；审定代码 HEAD=`a7f0930dc2b72b092aac4fa4ae8dfd4089a0650b`（`a7f0930`，R114 第九轮复审全修）。开工 `git status --porcelain` 为空；本席只读 production/test/data，未 commit；仓内只新增本文件。
> 范围：只验 **5-3 / 5-2 / 5-1 边界 / R114 近期改动**；**首通**范围。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8#11 明确 **deferred**；W5-M3 磁力×Z22 Ladder 按 §8#12 **deferred 到 W5-M4/开放 5-4 前**（不阻断 M3、不计 FAIL、不声称已修）。未重扫 4-1 之前或第四大关旧全量。
> 证据根=`D:\all\项目\DSH工作区`（下文未写全路径的相对此根）；本轮 scratch=`work\w5-m3-review10-data-r141`；原版对照根=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 已读：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §0/§2/§8；`W5_M3_R105..R114.md`（R114 全文、R113 全文、其余标题/结论）；`INDEPENDENT_W5_M3_REVIEW1..9_*_R141.md`（逐份结论；R9 MECH/VISUAL 新 FAIL 全文）；`W5_M2_REVIEW15..17` 结论；源 `Lawn\Zombie.cpp` 的 Update/UpdatePlaying/UpdateActions/UpdateLadder/UpdateZombieWalking/CheckIfPreyCaught/DropHead/UpdateReanim/UpdateAnimSpeed 关键段；项目 `WalkerComponent.cs`/`LadderComponent.cs`/`ActorInstance.cs`/`ActorSprite.cs`/`PlantZombieActors.cs` 的 R114 相关段。

## 0. 结论（先给 lead）

**FAIL（本席 W5-M3 第十轮数据 / 交互 / 预览，审定 HEAD a7f0930，首通范围）— 新 FAIL = 1：`W5-M3-R10-DATA-01`（中；G2 状态被打断后的动画时钟/帧）。**

| 新 FAIL | 严重度 | 一句话 |
| --- | --- | --- |
| **W5-M3-R10-DATA-01** | 中（G2 动画衔接 / 状态被打断；5-3 首通可达） | **Z_22 在 `PHASE_LADDER_PLACING` 中途被断头（HeadDropped，仍活）时，`LadderComponent.Tick` 的 `HeadDropped` 早退抢在 `LadderPlacementTicks--` 之前 → 放梯计数永久冻结 → presentation `placeElapsed = PlaceTicks - LadderPlacementTicks + 1` 恒定 → `anim_placeladder` 定格在中断那一帧。源 `UpdateLadder` 虽因 `!mHasHead` 早退（不放梯，与项目一致），但同 tick `UpdateReanim`（`Zombie.cpp:5389` 无条件 `aBodyReanim->Update()`）仍继续把该 clip 推到 `mLoopCount>0`/末帧并 hold（`mOriginalAnimRate=24` 未被清零）。** |

- **fresh 官方六跑全绿**：`R105W5M3Probe` 800×600 / 1280×720-Wide 各 **82 pass / 0 fail**；`R93W5M2Probe` 双窗各 **136 / 0**；`R49W5M1Probe` 5-1 边界双窗各 **144 / 0**、`VALUES` 各 **91 / 0**、digest 同 `9C054AD5209480E2` len1068；六跑均 exit0、timedOut=False，无 `R105M3 FAIL`/`R93M2 FAIL`/`R49 FAIL` 行。**双窗 82 条 M3 PASS 行归一（tag/path/wide/out/visible/window）后 0 差异。**
- **Core 全量 1985 passed / 0 failed / 0 skipped**（22 s）；5-3 独立数据重算 **20 / 0**（原 `dataaudit.ps1` 原样 fresh）；CoordinateGate PASS（205 files）、LevelIdGate PASS（185 files）。
- **R114 两项修复本席独立复验成立**（§3）：官方 R114 PLACING 行双窗 PASS（T0 cursor .22→T1 .44→末 tick 11.0，blend 9→8→…→0，remaining 50→1，50t / placedAt 274 未变）；pre-beat 假 Attacking 断头→Walking 用 **7 个 fresh seed 独立 Core fixture**（Z_01 warm×2、Z_01 chilled、Z_02 warm、Z_02 chilled、Z_22 carrying×2）逐 tick 通过：断头后首 tick `Phase=Walking`、`EatingActive=false`、`WalkHardCutPending`/`ClearWalkBlendPending`、`Δlocal==perTick`、`ΔX==WalkDeltaX`、speed/animation 不变、每 tick 恰 1 个 bleed draw、无咬伤；30 tick 无回退。
- **5-3 数据 / route / 预览 / Butter / Ladder 官方 fresh 证据未回归**（§4）；磁力×Z22 与 finished replay 继续 deferred，未作 PASS 依据。
- 既有 pre-beat bite/姿态近似 OBS 仍在（§5），不计新 FAIL。

## 1. 本轮 fresh 实跑（HEAD a7f0930，本席实跑）

| 检查 | 结果 | 证据（相对 DSH工作区）及 SHA256 / 大小 |
| --- | --- | --- |
| 新鲜构建（m3_800 runner 执行 `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly`） | exit0；**0 errors** / 168 warnings（既有 nullable/unused）；21.32 s | `runs\w5r10data_r141_m3_800\build.log`，86 B，`A39D835907804D309AFCC62CA40041409123619006B479B698465F4E463A2B8E` |
| `R105W5M3Probe` 800×600（locale en，--mute，真窗） | exit0；**82 pass / 0 fail**；805 行；120251 B；5 PNG | `runs\w5r10data_r141_m3_800\run.log`，`4EE6B51036D3BD2BEC1E9AB4D57D87503E52858B3C6777E4530760F0D1E5B832` |
| `R105W5M3Probe` 1280×720-Wide（-NoBuild） | exit0；**82 pass / 0 fail**；802 行；120129 B；5 PNG | `runs\w5r10data_r141_m3_1280\run.log`，`FDC80086CD1CF87D7D3E5E4FDDAD889CBBDE4C4151F28654F7B43E32CDB2A340` |
| `R93W5M2Probe` 5-2 800×600（r13data locale-neutral runner） | exit0；**136 pass / 0 fail**；3949 行；600548 B；24 PNG | `runs\w5r10data_r141_m2_800\run.log`，`38FD30BBDF07CEAFD0690AFC78134A726E7EF8649ADF4CC9D7807FB714607D57` |
| `R93W5M2Probe` 5-2 1280×720-Wide | exit0；**136 pass / 0 fail**；3953 行；601115 B | `runs\w5r10data_r141_m2_1280\run.log`，`055F5789F746379A7879A6366E597A75FCEDEFC36A14E1A6C2BDA06F9CCBE6E3` |
| `R49W5M1Probe` 5-1 边界 800×600 | exit0；**144 pass / 0 fail**；`VALUES` 91/0；digest `9C054AD5209480E2` len1068；3083 行；430049 B；37 PNG | `runs\w5r10data_r141_m1_800\run.log`，`A7C9DCA567F52AC16CF67D9BA86E771C604F2E9B107E1E3F5B79B1301F8BE003` |
| `R49W5M1Probe` 5-1 边界 1280×720-Wide | exit0；**144 pass / 0 fail**；`VALUES` 91/0 同值；digest 同值；3080 行；430062 B | `runs\w5r10data_r141_m1_1280\run.log`，`F3C8E331AEF6BA7B9D4E2FE8E2D30C4A8E20250A6526DE230CE641CDAE2859CD` |
| Core 全量 `dotnet test ... -c Debug --no-build --nologo` | exit0；**1985 passed / 0 failed / 0 skipped**；22 s | `work\w5-m3-review10-data-r141\core-full-tests.out`，334 B，`EB43BC253D1E46327138000E6BCD9062B5DCEAA78A46546FDBE887F1947AD060` |
| 5-3 独立数据重算（review7 `dataaudit.ps1` 原样 fresh） | exit0；**good=20 bad=0** | `work\w5-m3-review10-data-r141\dataaudit.out`，1158 B，`D9ED53445A2773BF4D568DA005A48ED3E4D2E9FE19D5EBAC4BC5E5B6728BC15A` |
| 静态门禁 | CoordinateGate PASS（205 files）；LevelIdGate PASS（185 files） | `...\coordinategate.out`（`8DBEC905…8A42F`）/ `...\levelidgate.out`（`76579964…9D955`） |
| **本轮新角度** 仓外独立 Core scratch `dataprobe10` | exit0；**15 pass / 3 fail**（3 fail 均为 `W5-M3-R10-DATA-01` 的 3 个 fresh seed） | `work\w5-m3-review10-data-r141\dataprobe10.out`，17971 B，`8FA0A9A85AF3EDE9294BB678A898C31EB9D724083AFEB7DCD43B94184FA20E76`；`dataprobe10\Program.cs` 12221 B `158A6E56DFD3638668A96F217D4F648E14091C14B42B49CC93E78F9B7EE520E2`；csproj 489 B `CDFA034DA3E25BA29DF69826E6D3E8FF00DFA765EA7E6C0A9AD27E6915228825` |

运行命令（cwd `D:\all\项目\DSH工作区`，驱动 `work\w5-m3-review10-data-r141\run-official.ps1`）：

```powershell
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r10data_r141_m3_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r10data_r141_m3_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r10data_r141_m2_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r10data_r141_m2_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r10data_r141_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r10data_r141_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo
pwsh -NoProfile -File work\w5-m3-review7-data-r141\dataaudit.ps1
dotnet run --project work\w5-m3-review10-data-r141\dataprobe10\dataprobe10.csproj -c Debug --nologo
```

M1 双窗 `R49 VALUES ... pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True` 同值；`R49 DIGEST battle=9C054AD5209480E2 len=1068` 双窗相同。`R105M3` 820/1280 两窗的 82 条 PASS 行按位置归一后差异 0（含 3 条 R114 新行）。`R114` 官方行双窗同值：`T0 clip=anim_placeladder cursor=0.22 blend=9 remaining=50 dX=0; T1 cursor=0.44 blend=8; last cursor=11 blend=0 remaining=1; placingTicks=50 placedAt=274`；`preAge=545 mod4=1 … local0=15.014628->15.126787 x0=259.87534->259.72635 xFinal=258.5115 … draws=[1×11] wallHP=4000/4000 health=69`。

## 2. 新 FAIL 详证 — W5-M3-R10-DATA-01：放梯 PLACING 中途断头 → 放梯动画时钟/帧永久冻结

### 2.1 源：`UpdateLadder` 对 `!mHasHead` 只是「不放梯」，同 tick 的 `UpdateReanim` 不受影响，继续推进 `anim_placeladder` 到末帧

- 源 `Zombie.cpp:4074-4077` `UpdateLadder()` 第一行 `if (mMindControlled || !mHasHead || IsDeadOrDying()) return;` → 断头僵尸**不得放梯**（不会 `AddALadder`、不会 `mZombieHeight=HEIGHT_UP_LADDER`）——这一点项目一致。
- 但 `UpdateLadder` 是 `UpdateActions` 内被调用（`:4506-4509`），它返回并不会让本 tick 的 `Zombie::Update` 停下来：`Animate()` `:4375` → `mX=mPosX` `:4396` → `UpdateReanim()` `:4400` 照旧；`UpdateReanim` `:5284-5389` 除 reanim 为空/已 dead 外**无条件** `aBodyReanim->Update()`（`:5389`），不看 `mHasHead`、不看 phase。
- 该 clip 的速率：`PlayZombieReanim("anim_placeladder", PLAY_ONCE_AND_HOLD, 10, 24.0f)` `:4084-4085` → `mOriginalAnimRate=24`（`:2898-2910`）；`UpdateAnimSpeed` `:6649-6702` 对 `ZombieNotWalking()`（含 `PHASE_LADDER_PLACING` `:3984`）走 `:6685-6688 ApplyAnimRate(mOriginalAnimRate)`=24；断头并不是 `IsImmobilizied()`（`:6591-6593` 只看 `mIceTrapCounter||mButteredCounter`），所以**速率为 24 的 `Reanimation::Update` 继续每 tick 累积 `mAnimTime`**，到 `mLoopCount>0`（50 update）后 PLAY_ONCE_AND_HOLD 停在末帧。`DropHead` `:3514-3530` 只清 butter / 置 `mHasHead=false` / 隐头轨，不改 phase、不置 anim rate 0。
- 即：源在放梯中途断头后，僵尸仍是 PHASE_LADDER_PLACING（`ZombieNotWalking` 挡走地 = 项目一致），**但 `anim_placeladder` 继续播到末帧（50 update：`mAnimTime 1.0` → 帧 11.0）并 hold**；不会放梯。
- 反例边界（证明不是「都冻结」）：`IsImmobilizied()`（黄油/冰冻）时 `UpdatePlaying` 会跳过 `UpdateActions`，且 `UpdateAnimSpeed :6658-6662` 对 `IsImmobilizied()` 明确 `ApplyAnimRate(0)` → 黄油期间动画应冻结、解冻后恢复。**断头不在该分支。**

### 2.2 项目：`LadderComponent.Tick` 的 `HeadDropped` 早退连 `LadderPlacementTicks--` 一起跳过 → presentation elapsed 停住

- `src\Actors\LadderComponent.cs:148-156`：

  ```csharp
  public void Tick(ActorInstance actor, ActorContext context)
  {
      // Zombie::UpdateLadder 4076-4077: dead/no-head/mind-controlled zombies never place.
      if (!actor.IsAlive || actor.Immobilized || actor.HeadDropped || actor.MindControlled) return;
      if (actor.LadderPlacing)
      {
          actor.ComponentOwnsWalk = true;
          actor.LadderPlacementTicks--;
          if (actor.LadderPlacementTicks > 0) return;
          ...
  ```

  断头后 `LadderPlacementTicks` 不再递减（进入 placing 时 `:210-215` 置 `LadderPlacing=true; LadderPlacementTicks=_placementTicks=50`）。`WalkerComponent.Tick :175-184` 因 `ComponentOwnsWalk` 早退（PLACING 且非 `LadderClimbActive`，什么都不推进）；`HeadDropped` 也不清 `LadderPlacing`（`LadderComponent` 自己早退、`ActorInstance.ApplyDamage` 只在破盾（`:1024-1048`）或割草清盾（`:954-975`）分支清 placing）。
- presentation `src\Presentation\Actors\PlantZombieActors.cs:2276-2288`：

  ```csharp
  if (State.LadderPlacing && State.Definition.Ladder is { } ladderVisual)
  {
      Sprite.EndWalkSeek();
      var placeElapsed = Math.Max(0, ladderVisual.PlaceTicks - State.LadderPlacementTicks) + 1;
      if (!Sprite.SeekTimedClipFrame(ladderVisual.PlaceAnimation, placeElapsed, ladderVisual.PlaceRateFps, 10)) ...
      return;
  }
  ```

  `LadderPlacementTicks` 冻结 ⇒ `placeElapsed` 恒定（本席实测 45 时 = 6） ⇒ `ActorSprite.SeekTimedClipFrame`（`ActorSprite.cs:1352-1378`）每次同 elapsed：首 tick 之后 `switched=false`，`localFrame` 等于 `_lastTimedClipFrame`（`|Δ|<=0.0001` 不 `StepBlendTick`），`Body.AutoAdvance=false`（`:1363`）⇒ **`anim_placeladder` 的 Cursor 定在中断帧（elapsed·0.24·11/12 = 1.32 @elapsed6），不再前进，也不到末帧 11.0**。对比正常（R114 官方）：T0 .22 → T1 .44 → 末 placing tick 11.0 并 hold。
- 与 R114 的 PLACING 同 tick 修复不冲突：非断头路径 R114 仍 PASS（§3.1）；断头路径把它推回「少走更多」的旧冻结形态。

### 2.3 本席 fresh 独立动态复现（仓外 Core `dataprobe10`，真实 `ActorSimulation.Step` + `ApplyDamage`）

夹具 `work\w5-m3-review10-data-r141\dataprobe10\Program.cs`：`Host10 : NullActorHost`，Roof，`HasLadderAt/AddLadderAt` 由 `HashSet<(col,row)>` 提供，`TryGetPlantTarget`=`PlantStackRules.FindPlantTarget(Chew)` + `IActorHost.PlantInstances => Plants`（3 参默认重载对 Ladder 攻击型按源 `FindPlantTarget` 规则作答复，与官方 5-3 的 WALL_NUT 梯目标同源）。场景：`P_04 WALL_NUT` x200 row0 + `Z_22` x330 row0（GroanCounter 置大避免环境 RNG），真实 Step 至 `LadderPlacing`（transAge 221/225），再走 N=5 或 20 个真实 placing tick，然后 `ActorSimulation.ApplyDamage(z, z.Health-100=400, Normal, host, DamageFlags.BypassShield)` → Health 500→100（<500/3=166）→ `HeadDropped=true` 且存活、`LadderPlacing=true`（`ShieldHealth` 仍 500，因为 BypassShield 就是绕过护盾的合法伤害路径，§2.4）。

| seed | transAge | 断头时 rem / elapsed | 断头后 80 tick 结果 | 对照 |
| --- | ---: | --- | --- | --- |
| `0xA1010001` A1 | 225 | rem45 / elapsed6 | `changes=0`：rem 45、elapsed 6 **恒定**；`LadderPlacing=true`；`ladderAdded=0`；80 alive tick；health 100→46（只 bleed）；phase Walking；X≥不计 | 同 seed 无伤对照 C1：**placingTicks=50、ladderAddedAtTick=50、placing=false、climb=true、wallHP4000** |
| `0xA1010002` A2 | 221 | rem45 / elapsed6 | `changes=0`：rem45/elapsed6；health→64 | （未另跑） |
| `0xA1010003` A3（+20t 断头） | 225 | rem30 / elapsed21 | `changes=0`：rem30/elapsed21；health→43 | （未另跑） |

- 关键原文（`dataprobe10.out`）：
  - `:2` `PLACEHEAD A1 seed=A1010001 transAge=225 transRemaining=50 x0=240.4293 hitAfterExtra=5 remHit=45 elapsedAtHit=6 xHit=240.4293 hp 500->100 shield=500->500 died=False head=True alive=True phase=Walking placing=True`
  - `:3` `FAIL PLACEHEAD-ANIM A1 seed=A1010001 head dropped mid-place: did remaining keep counting (source UpdateReanim keeps advancing anim_placeladder to last frame) ? changes=0 elapsedAtHit=6 elapsedAfter80=6 remaining=45 placing=True phase=Walking alive=True health=46 ladderAdded=0 aliveTicks=80`
  - `:4` 轨迹：`t1:rem=45,elapsed=6 … t50:rem=45,elapsed=6 … t80:rem=45,elapsed=6,placing=True … hp=46`（A2/A3 同型，`:6`/`:9`）
  - `:11` `PASS PLACEHEAD-CONTROL C1 … placingTicks=50 ladderAddedAtTick=50 placing=False climb=True wallHP=4000`
  - `:86` `PROBE10-SUMMARY pass=15 fail=3`（3 fail = 同一条 FAIL 的 3 个 seed；其余 12 项为 B1–B7 复验 + C1 对照，全 PASS）
- 正常路径没坏：同 seed 无伤时 `LadderPlacementTicks` 从 50→1 每 tick-1、第 50 步 AddALadder(2,0)/`beginClimb` 全对（C1）；R114 的 elapsed=50-rem+1 在非断头路径实测 .22→11.0 正确（§3.1）。

### 2.4 可达性（5-3 首通，不是探针专用状态）

- 5-3 `allowedZombies=ZOMBIE,CONEHEAD_ZOMBIE,LADDER_ZOMBIE`，Z_22 `Health=500 / ShieldHealth=500 (LADDER) / ShieldType=3`，`damageStates` 断头阈值 `BodyHealth < 500/3=166`（`ActorInstance.cs:1127-1133`）。
- 5-3 卡池（`dataaudit` PASS #4/#5）**含 CABBAGE_PULT（5-1 起）与 5-3 新 KERNEL_PULT**；`actors.json:158-211` `CABBAGE damage40 motion=lobbed`、`KERNEL damage20 motion=lobbed`、`BUTTER damage40 motion=lobbed`；项目 `BattleProjectiles.cs:696` `LobbedProjectile.DamageFlagsOnHit(...) => DamageFlags.BypassShield`（源自 `Projectile.cpp:411-414` `MOTION_LOBBED` → `DAMAGE_BYPASSES_SHIELD`）⇒ **屋顶主力投手（卷心菜/玉米/黄油）的每一发都绕过梯盾直接打 body**（`ActorInstance.cs:987-1007` 的护盾段被跳过）。Z_22 走到 WALL_NUT/TALL_NUT/PUMPKIN 前被卷心菜/玉米/黄油从 500 磨到 <166 的某一发若落在 50-tick 的 PLACING 窗内，就进入本 FAIL；断头后仍存活（约数十 tick 后 bleed 死亡）。
- `SPIKEWEED`（`SpikeweedRules.cs:22` `BypassShield|Spike`）也在池；但**不需要它**——lobbed 三件是 5-3 主武器已足够证明可达。
- 另一条非自然路径的例外（对照，**不算 FAIL**）：破盾（普通伤害走护盾，`ActorInstance.cs:1024-1048`）会取消 placing——与源 `DetachShield/PHASE_ZOMBIE_NORMAL` 同向（R106 已修），本席不重开。

### 2.5 为何不是已接受 OBS / 修复方向

- 既往 9 轮 `INDEPENDENT_W5_M3_REVIEW*_R141.md` 与 `W5_M3_R105..R114.md` 全文检索 `断头`/`mHasHead`/`placing` 均**没有**「放梯中途断头」场景；官方 R105 probe 的 `HeadDropped` 检查只有 R106 黄油清断头（`:185-187`）、R110 已吃断头（`:537-554`）、R113 Walking 断头（`:578-580`）、R114 pre-beat 假 Attacking 断头（`:599-616`），没有任何「HeadDropped 在 PLACING 中」；R114 新加的 elapsed 断言也只在未断头路径。
- 前轮接受的 OBS 是「pre-beat 假 Attacking 的最多几 tick 姿态/不位移近似」「`IsEating` 派生谓词」；本条不是那一个：源自始至终 `mIsEating=false`、phase 也不是 Attacking，而是**一个独立的状态被打断后动画是否继续**的问题，持续到断头僵尸 bleed 死亡（本席 80 tick 仍冻）。按 G2「状态被打断（…掉头/死亡）必须检查不会残留旧 clip/旧 blend/旧 cursor」计产品级 FAIL。
- **修复方向（供制作，供参考）**：让「放梯动画时钟」与「放梯状态完成计数」在断头后分离：断头且在 placing 时，仍需每 tick 让 presentation 的 elapsed 前进（直到 `PlaceTicks` 末帧 hold），但不得走完成分支 `AddALadder/DetachShield/BeginClimb`（源 `!mHasHead` 永不放梯）。例如：在 `LadderComponent.Tick` 的 `HeadDropped` 分支内仅当 `LadderPlacing` 时给一个单独的 `LadderPlacingAnimElapsed++`（或让 presentation 在 `State.HeadDropped && State.LadderPlacing` 时直接用 `PlaceTicks` 满 elapsed → 末帧），**不要**递减 `LadderPlacementTicks` 让流程走到 AddALadder；补 Core/真窗 pin：断头→随后 60 tick `LadderPlacementTicks` 可不动（或计数停止）但 presentation elapsed 必须到 50/帧11.0，且无 AddALadder、phase 仍 placing、只 bleed。

## 3. R114 两项修复的独立复验（均成立）

### 3.1 R9-VIS-01：PLACING transition tick 补一次 `UpdateReanim` — 官方双窗 fresh PASS

- 800/1280 同行同值（`w5r10data_r141_m3_800\run.log:481`）：`R105M3 PASS R114 Z22 PLACING transition tick UpdateReanim: T0 anim_placeladder cursor≈.22 blend10→9 remaining50 & X delta0; T1 cursor≈.44 blend8; last placing tick cursor11.0(末帧) blend0 remaining1; 50 placing states/AddALadder tick unchanged | T0 clip=anim_placeladder cursor=0.22 blend=9 remaining=50 dX=0; T1 cursor=0.44 blend=8; last cursor=11 blend=0 remaining=1; placingTicks=50 placedAt=274`。
- 本席独立 Core 同 seed 对照：C1 未伤放梯 50 tick 完成、`ladderAddedAtTick=50`、climb=true（与官方 274 偏移只因官方战斗时钟此前已走了一段的绝对 tick 号不同，窗口内相对 50t 一致）；`dataprobe10.out:11`。
- 代码：`PlantZombieActors.cs:2284` `+1` 仅给 presentation elapsed；`LadderComponent` 状态机（50t / AddALadder tick / X）未变；`ActorSprite.cs:1375-1376` 的 `switched && blendTicks>0 && localFrame>0 → StepBlendTick` 只在 switch 且 elapsed>0 时触发（PLACING 的 T0 elapsed=1）。本席静态读过其它调用点（Jack Popping `:2199-2207`、Newspaper gasp `:2245-2254`、Dancer snap `:2357-2367`、Balloon pop `:2467-2474`）的状态转移：它们在切换 tick 都先置 `StateTimer=满值`（elapsed=0），新分支不触发 → **5-1/5-2/5-3 范围内唯一会触发的是 PLACING**；这些 W4/W3 timed clip 本轮未逐一动态复验（不在范围，§5）。
- **结论：R9-VIS-01 修复成立；但见 §2：断头路径的 elapsed 由冻结的 `LadderPlacementTicks` 决定，R114 的 +1 帮不到它。**

### 3.2 R9-MECH-01：pre-beat 假 Attacking 断头 → 回 Walking 步态 — 主仓官方 + 7 个 fresh seed 独立 Core 通过

- 官方 800/1280（`w5r10data_r141_m3_800\run.log:615`，1280 同值）：`preAge=545 mod4=1 afterDamagePose=True phaseAfter1=Walking headDropped=True eatingActive=False local0=15.014628->15.126787 x0=259.87534->259.72635 xFinal=258.5115 speed=0.2583491->0.2583491 anim=anim_walk2 clipPre=anim_eat clipAfter=anim_walk2 activeBlendAfter=False draws=[1,1,1,1,1,1,1,1,1,1,1] wallHP=4000/4000 health=69`（`:612` setup PASS）。
- 本席独立 Core `dataprobe10` 的 B1–B7（**全新 seed 前缀 0xA1**；R114 官方只测了 Z_01+P_31 一个点）：

| tag | seed | zid | 目标 | chilled | preAge | t1：local→ / perTick / x→ | 30t 结果 |
| --- | --- | --- | --- | --- | ---: | --- | --- |
| B1 | A1020001 | Z_01 | P_04 WALL_NUT | 否 | 583 (%4=3) | 38.009605→38.153706 / .144099 / 230.5611→230.2960 | badPhase0 badLocal0 badX0 badGait0 drawsBad0 eaten0；health→63 |
| B2 | A1020002 | Z_01 | P_04 | 否 | 650 (%4=2) | 39.004974→39.135750 / .130777 / 230.1713→230.0109 | 全 0；→65 |
| B3 | A1020003 | Z_01 | P_04 | **是** | 701 (%4=1) | 39.081173→39.141857 / .060686 / 230.0982→230.0238 | 全 0（rate 6.2005=warm 半）；→66 |
| B4 | A1030001 | Z_02（先 370 去盔） | P_04 | 否 | 745 (%4=1) | 39.045361→39.159515 / .114155 / 229.8780→229.7380 | 全 0；→64 |
| B5 | A1030002 | Z_02 | P_04 | **是** | 589 (%4=1) | 38.027992→38.099445 / .071452 / 230.6555→230.5240 | 全 0；→65 |
| B6 | A1040001 | **Z_22 carrying** | P_02 SUNFLOWER（非梯目标） | 否 | 221 (%4=1) | 31.022066→31.372166 / .350100 / 240.4294→239.6067；anim=anim_ladderwalk | 全 0；→82；carrying=True |
| B7 | A1040002 | Z_22 carrying | P_02 | 否 | 225 (%4=1) | 31.258448→31.601818 / .343371 / 239.6589→238.8520；anim_ladderwalk | 全 0；→73 |

  - 每例断头手法：Z_01/Z_02 走正常 `ApplyDamage(200, Normal)`（Z_02 先 `ApplyDamage(HelmetHealth, Normal)` 去盔 → 270→70 断头）；Z_22 用 `BypassShield` 400 → 500→100 断头且仍 `LadderCarrying=true`。断头当 tick 断言 `Phase==Attacking && !EatingActive`（pre-beat 窗口）；下一 tick 断言 `Phase==Walking, EatingActive=false, WalkHardCutPending=true, ClearWalkBlendPending=true, Δlocal==perTick, ΔX==WalkDeltaX<0, Speed/WalkAnimation 不变, draws==1（仅 bleed）`；之后 30 tick 用逐 tick oracle（wrap 用 `span=FrameCount-1`；ΔX 允许 0-delta 帧，只查不回增/ΔX==WalkDeltaX；逐 tick `|Δlocal−perTick|<3e-4`）→ 全部 0 违例；`badPhase0 badLocal0 badX0 badGait0 drawsBad0 eaten0`（`dataprobe10.out:43,45,47,49,81,83,85`）。
  - `dataprobe10.out:12` B1 原文：`PASS PREBEAT-RECOVER B1 seed=A1020001 zid=Z_01 plant=P_04 chilled=False preAge=583 mod4=3 preAttackingNotEating=True | afterHit: head=True alive=True | t1: phase=Walking eating=False local 38.009605->38.153706 perTick=0.144099 x 230.5611->230.2960 rate=14.7231 speed 0.33191997->0.33191997 anim=anim_walk2/anim_walk2 draws=1 hardCut=True clearBlend=True carrying=False placing=False climb=False`。
  - `B6`（新角度：carrying Z_22 的 pre-beat 断头，R114/官方均未构造）`:82`：`… zid=Z_22 plant=P_02 … local 31.022066->31.372166 perTick=0.350100 x 240.4294->239.6067 rate=35.7711 speed=0.8064294->0.8064294 anim=anim_ladderwalk/anim_ladderwalk draws=1 hardCut=True clearBlend=True carrying=True placing=False climb=False`；`:83` 后续 30t 全 0。→ R114 分支对 carrying 也用 `ActiveWalk`（`anim_ladderwalk`）恢复，正确；断头后不再放梯（`placing=False`，`LadderComponent:151` 门与源 `!mHasHead` 一致）。
  - B1 逐 tick 证据（`dataprobe10.out:13-42`）：local 每 tick 恰 +.144099；帧 38→42 的零位移帧（t13–t19：dx=0.000000、wdx=−0.000000）与正常步态段（−.265015/−.014725/−.029449）交替，ΔX==WalkDeltaX（±2e−6）；说明无「断头后双推/重复步态」；每 tick draws=1。

**结论：R114 两项修复成立，无回归。**

## 4. 5-3 数据 / route / 预览 / Butter / Ladder 复验（fresh 官方 = 数据口径）

- **数据重算 20/20**（`dataaudit.out` 原断言未改）：schema3/index43/area5/sub3/cap.levelScene=true；roof rows5 playable0..4；allowed `[ZOMBIE,CONEHEAD_ZOMBIE,LADDER_ZOMBIE]`；pool 5-1=33 / 5-2=34 / 5-3=35、`pool[0..33]==5-2.pool`、`pool[34]=KERNEL_PULT`、distinct35、不含 COFFEE_BEAN；chooser cap10 required6；reward COFFEE_BEAN / next 5-4；20 波按 `Board.cpp:677-755` 重算 0 mismatch；flag [9,19]、intro LADDER 仅 10/19、final wave missing CONE、spend 3；intro 8380/5kf/house PLAYERS_ROOF/street [Z_01,Z_02,Z_22] capacity10/chooseyourseeds/noDave；music grazetheroof loopOffset 3.999637188208617；background5 offsetX−220；seedBankSlots6；readySetPlant1830；mowerEntry550。
- **R105 官方 fresh（800 行号；1280 同号同值）**：`:16-19` data v3/pool35/allowed/20 waves/flag/intro/street/music/preplaced15pots；`:21-22` P_35 KERNEL/BUTTER LOBBED flags13；`:23` ButterSplat 30t；`:24` Z_22 body500 armor LADDER shield500/type3、components ladder 在 walker 前；`:25-26` ApplyButter 400、DropHead clears butter；`:240` KERNEL_PULT 真实种植(0,4)；`:257` ApplyButter 400；`:474` ladder target；`:475` ladder layer Z9<僵尸10；`:478-481` carrying .79..81→PLACING 50t→AddALadder(2,0)、护盾清0、cue ladder_zombie 1 次、R114 T0/T1/last 断点、爬梯；`:490` 已有梯只在吃拍；`:521` 非梯目标正常吃；`:535-537` 盾阶段/破盾取消 carrying；`:554` 放置中目标消失回退；`:565` carrying StopEating blend20 同 tick；`:576-577` 吃中→梯后来/R112 mid-climb；`:588` 已吃断头；`:593` pre-beat 梯到硬切；`:600` R113 Walking 断头；`:615` R114 pre-beat 断头→Walking。**82/0 双窗。**
- `R93W5M2Probe` 双窗 136/0、`R49W5M1Probe` 双窗 144/0，M1 VALUES/digest 未变（§1）——只作 5-2/5-1 边界回归，不重开旧全量。
- 本轮未改数据；R114 diff 只含 `WalkerComponent`/`ActorSprite`/`PlantZombieActors`/R105 probe/tests/docs（无 `src\Data` 文件）。数据面 PASS 不变。

## 5. OBS / 限制 / 未跑项（不计新 FAIL）

- **OBS-10-01（既有，非新）**：pre-beat `Phase=Attacking && !EatingActive` 的假 pose/不位移近似（OBS-R6/R7/R8/R9 已登记）仍在；R114 只把它从「断头后永远冻在 Attacking」改为「断头后回 Walking」（本席 §3.2 证实）；未断头时该窗口的 pose/位移近似未变。**不计新 FAIL。**
- **OBS-10-02（既有）**：`ActorInstance` 的 `IsEating` 派生谓词等 OBS-R9-02 未变。
- **未做真窗像素复验**：本席对 `W5-M3-R10-DATA-01` 的动态证据是 Core `ActorSimulation.Step`（3 fresh seed）+ 代码路径；「真窗 Body.Cursor 实际定格」由公式 `placeElapsed=50-rem+1`（R114 官方已实测 elapsed↔cursor 对应：1→.22、2→.44、50→11.0）推出，**未另写 scratchproj 真窗探针**（像素/真窗归 VISUAL/MECH 席；建议下一轮真窗补：断头后 `Body.Cursor` 不再增、`MaxBlendCounter=0`、clip 仍 anim_placeladder）。
- **未跑**：validate-data / golden / selftest / capability / 完整 20 波自然通关 / 奖励存档 / 音频听感；不把它们写成 PASS。本轮只跑上表与 §1 命令。
- **R114 `SeekTimedClipFrame` 新分支**的其它 timed-clip 调用点（Jack Popping、Newspaper gasp、Dancer snap、Balloon pop、W5以外 W3/W4 的 Zamboni/Spikeweed 等）只在静态上读过「切换 tick elapsed 是否为 0」的部分（W4/W3 不在本轮范围）；未逐一动态验证其对 W4/W3 blend 的影响。M3 范围内唯一触发的是 PLACING（§3.1）。
- **透明记录（探针自误）**：`dataprobe10` 第一次运行有 6 个 FAIL：3 个 `PLACEHEAD-ANIM`（真实，即本 FAIL 的 3 seed）+ 1 个 `PLACEHEAD-CONTROL`（夹具自误：`Host10` 未实现 `AddLadderAt`，默认返回 false 让 50t 完成后走「目标消失」回退并重入 placing，374t 循环）+ 2 个 `PREBEAT-CONTINUE`（夹具自误：把「X 每 tick 必须严格下降」当 oracle，`_ground` 有 0-delta 帧；以及 wrap 未按 `FrameCount-1` 处理）。只改仓外 scratch 的 host/oracle，重跑 `dataprobe10.out` = 15 pass / 3 fail；**未改任何产品断言、未改主仓**。另：`dataprobe10` 首版编译错误（`Host10.HasLadderAt` 显式实现不可直接调用）亦仅改 scratch。
- **夹具边界**：`W5-M3-R10-DATA-01` 用 `BypassShield`（`ApplyDamage`）模拟 lobbed 的一发；`LobbedProjectile.DamageFlagsOnHit == BypassShield` 是项目真实路径（`BattleProjectiles.cs:696`），可达性论证见 §2.4，未跑完整自然 5-3 录屏。`Z_22` 断头后项目 `LadderCarrying` 仍 true、`LadderPlacing` 仍 true、`Phase=Walking`；本席只断言「放置不完成、不放梯、无 climb」与源一致，**不**声称已核项目内部标志与源 `mZombieHeight` 的逐字段对应。
- 未重扫 4-1 之前或第四大关旧全量；W5 finished replay 与磁力×Z22 继续 deferred（§8#11/#12），未计 PASS/FAIL。未改 production/test/data、未 commit；仓内只新增本文件。

## 6. 最终判定

**FAIL — W5-M3 第十轮数据 / 交互 / 预览席，审定代码 HEAD a7f0930，首通范围：新 FAIL = 1（`W5-M3-R10-DATA-01`，中；G2）。** 官方 fresh 六跑 82/0×2、136/0×2、144/0×2、Core 1985/0、dataaudit 20/0、gates PASS 全部成立，R114 的两项修复（PLACING 同 tick、pre-beat 断头回 Walking）本席独立复验成立；但 **放梯 PLACING 中途 HeadDropped 时 `LadderComponent.Tick` 的 `HeadDropped` 早退跳过 `LadderPlacementTicks--`，使放梯动画时钟/帧永久停在中断帧，源 `UpdateReanim` 仍会推进 `anim_placeladder` 到末帧并 hold**。3 个 fresh seed 动态复现，同 seed 无伤对照 50t/AddALadder/climb 正常。按 `FIDELITY_GATES` §4，任一产品 FAIL 即打回修复并重做三遍独立验证，本轮不可发布。磁力×Z22 与 W5 finished replay 仍 deferred，未计 PASS/FAIL；本席只新增本报告。
