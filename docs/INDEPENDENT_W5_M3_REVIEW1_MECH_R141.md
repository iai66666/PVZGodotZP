# W5-M3 第一轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m3-review1-mech`（只读机制/音频席，未参与 W5-M3 实现）。
> Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review1`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD `d0e2307ffd1ba25095c8760b3a8aeffcfbf9e50d`（`d0e2307`，W5-M3 首实现）。开工与落盘前产品工作树 clean；本席未改 production/test、未 commit，仓内只新增本文件。
> 范围：只验 5-3 / 5-2 / 5-1 边界与 R105 近期改动；首通范围；W5 finished-adventure replay 按 `WORLD5_SCOPE.md`/R96 明确 deferred，不作 PASS/FAIL 依据；不重扫 4-1 之前或第四大关旧全量。

## 0. 结论（先给 lead）

**FAIL（本轮机制 / 音频席，W5-M3 首轮）— 新发现 9 条产品级 FAIL，新产品 FAIL = 9，不是 PASS。请打回 M3 修复，不应按“机制 PASS”合并。**

官方 M3 专项探针在本 HEAD fresh 双窗确实各 **42 pass / 0 fail**，Core **1960 / 0**；但这些断言没有覆盖下面任何一条。下列每条均已对照原版 `work\pvz_research\_src\PvZ-Portable\src\Lawn\*.cpp` 与项目源码逐行核实（file:line 见各条），结论不是复述 `W5_M3_R105.md`。

| 本轮 fresh 实跑（HEAD d0e2307） | 结果 | 证据（相对 `D:\all\项目\DSH工作区`） |
| --- | --- | --- |
| 主仓 Debug build（官方 runner 内） | exit0；0 errors / 0 warnings | `runs\w5m3r1mech_off800\build.log`（SHA256 `E8D502B1C448BDB7375B3E72913E10871D96C2A4DC309D26EDB820847EA2EC4C`） |
| 官方 `R105W5M3Probe` 800×600（`--mute`） | exit0；**42 pass / 0 fail** | `runs\w5m3r1mech_off800\run.log`（668 行，SHA256 `A650C374D91B4D4DE6967FE59B8CD536D3C8A39CF2668921BF83AD193DAD825A`） |
| 官方 `R105W5M3Probe` 1280×720-Wide（同 fresh DLL，`-NoBuild`） | exit0；**42 pass / 0 fail** | `runs\w5m3r1mech_off1280\run.log`（SHA256 `AA94427F014DF815A579E9C764EC90B3FD6FE7258253B17D3989404C416B9359`） |
| Core 全量 `dotnet test ... -c Debug --no-build --nologo` | exit0；**1960 passed / 0 failed / 0 skipped** | `work\w5m3r1mech_core.out` |

官方 runner：`work\r142-chooser-rerun-r8mech.ps1`（R2–R17 同一 locale-neutral 副本，只去 `--locale/--lang`，不改产品断言）；本轮传 `-Scene res://src/Dev/R105W5M3Probe.tscn`。官方探针全绿只证明它现有断言；以下为它的盲区与新 FAIL。

## 1. 新 FAIL（每条含原版证据 / 项目位置 / 复现条件）

### M3-MECH-01（高）KERNEL 投掷物照抄 CABBAGE 的旋转数据——玉米粒从出生起就带 -50.4° 旋转和错误转速
- 原版 `Projectile.cpp:102-117`（`ProjectileInitialize`）：`CABBAGE` 与 `BUTTER` 用 `mRotation=-7*PI/25`（=-0.879645943）、`mRotationSpeed=RandRangeFloat(-0.08,-0.02)`；**`KERNEL` 单独是 `mRotation=0.0f; mRotationSpeed=RandRangeFloat(-0.2f,-0.08f)`**。
- 项目 `src/Data/GameData/actors.json:186-212` 的 `KERNEL` 却写成 `lobbedRotationStart: -0.879645943`、`lobbedRotationSpeedMin: -0.08`、`lobbedRotationSpeedMax: -0.02`（`:196-198`，与 `CABBAGE` `:168-170` 完全相同；`BUTTER` `:224-226` 这样写才对）。消费点 `src/Level/LevelRuntime.Host.cs:41-43` 直接 `rotationStart = definition.LobbedRotationStart` 并 `RandRangeFloat(lo,hi)` 作为 `LobbedProjectile.Rotation/RotationSpeed`（`BattleProjectiles.cs:651-663,711`）。
- 复现：5-3 种 KERNEL_PULT，任意一发 `ProjectileId=="KERNEL"` 的弹丸，首帧 `DrawRotationRadians` 约为 `-0.88` 加上一 tick 的负转速，而不是原版 `0`；其转速也落在 `[-.08,-.02]` 而非 `[-.2,-.08]`。该值影响真实 Draw 旋转（非仅数据字段），且用错随机分布。
- 位置：`src/Data/GameData/actors.json:196-198`；`src/Actors/ActorDefinitions.cs:2348-2350` 的默认值同样只对 Cabbage/Butter 正确；`src/Level/LevelRuntime.Host.cs:34-43`。

### M3-MECH-02（高）掉头不清除黄油：被黄油后继续受击掉头的 Z_01/CONE 仍僵到 400 tick 结束
- 原版 `Zombie::DropHead`（`Zombie.cpp:3514-3523`）：一旦成功掉头，先 `if (mButteredCounter > 0) { mButteredCounter = 0; UpdateAnimSpeed(); }`，随后才 `mHasHead=false`。即黄油僵直会被“掉头”立即打断。
- 项目 `src/Actors/ActorInstance.cs:1077-1088` 的掉头阈值分支只设 `HeadDropped=true` 与粒子标记；整个 M3 新增 `ButteredCounter` 只在 `ActorInstance.cs:417,692`、`ActorSimulation.cs:317-318,1146` 被赋值/递减（`ActorSimulation.cs` 全文只有这些读写），`ActorInstance.cs:1053-1090` 的掉头路径没有清零。`Immobilized => IceTrapTicks > 0 || ButteredCounter > 0`（`ActorInstance.cs:418`），随后 `WalkerComponent.Tick`、`StepFalling`、`StepZombieRowPosition` 都按 `Immobilized` 跳过。
- 复现（纯逻辑即可）：5-3 真实 Z_01 种出；`ActorSimulation.ApplyButter(z)` → `ButteredCounter=400`；用 `IActorCombatBridge.ApplyDamageToActor(handle, 200, DamageKind.Normal)` 把 270 HP 打到 70（< 270/3=90，`damageStates.headNumerator=1/3`）→ `HeadDropped=true`。项目此时 `ButteredCounter` 仍为 400（下一批 Step 仅逐 tick 减 1），`Immobilized=true`、X 不动约 400 tick；原版此刻应为 0 并立即恢复 UpdateActions/UpdateZombiePosition。5-3 的 CONEHEAD 同理（有 `damageStates`）。
- 位置：`src/Actors/ActorInstance.cs:1053-1088`、`src/Actors/ActorSimulation.cs:1140-1147`（缺 `DropHead` 清黄油）、`src/Actors/ActorSimulation.cs:317-318`。

### M3-MECH-03（高）ApplyButter 用了自写错误门，未复用已有 `IceTrapRules.CanBeFrozen`：5-3 终波 BUNGEE_AT_BOTTOM 黄油完全无效，并误排 CATAPULT 等
- 原版 `Zombie::ApplyButter`（`Zombie.cpp:8524-8532`）：`if (!mHasHead || !CanBeFrozen()) return;` 再排 `ZOMBIE_ZAMBONI || ZOMBIE_BOSS || IsTangleKelpTarget() || IsBobsledTeamWithSled() || IsFlying()`；`CanBeFrozen`（`:8065-8086`）→ `CanBeChilled`（`:8039-8063`）后明确写 `return mZombieType != ZOMBIE_BUNGEE || mZombiePhase == PHASE_BUNGEE_AT_BOTTOM;`。**AT_BOTTOM 的 Bungee 是可被黄油定住的**；原版 ApplyButter 也未排 `ZOMBIE_CATAPULT`。
- 项目 `src/Actors/ActorSimulation.cs:1140-1147` 自己写条件：`… || actor.IsBossZombie || actor.IsCatapultZombie || actor.Definition.HasComponent("bungee")) return false;`。**所有 bungee 一律拒绝，含 AT_BOTTOM**；反而没有 `CanBeChilled` 的 mindControlled、FreezeImmune/DamageImmune、vault/dolphin/snorkel 相位、bouncing pogo 等限制。
- 5-3 的适用性：5-3 allowed 只有 NORMAL/CONE/LADDER，但终波有 roof 天空空投 BUNGEE（`WORLD5_SCOPE.md:87-88`），所以实际可达的 BUNGEE_AT_BOTTOM 被黄油打中时，项目不会设 `ButteredCounter`，原版会设 400。更关键的是，项目**已经**在 `src/Actors/NightPlantComponents.cs:227-273` 有与源逐条同构的 `IceTrapRules.CanBeChilled/CanBeFrozen`（含 `(!zombie.IsBungeeZombie || zombie.BungeePhase == BungeeComponent.AtBottom)`），ApplyButter 却没有调用它而 Repeat 了一个错的版本。
- 附带：`ApplyButter` 源在设 400 后还会清 `mRelatedZombieID`（`:8533-8538`）并就 POGO/BALLOON/Zombotany 做后处理；项目均无（POGO/BALLOON 不在 5-3，不单独计 FAIL，记为同一处不完整）。CATAPULT 误排当前不在 5-3 allowed，但属通用门错误，会在 5-6 起显形。
- 位置：`src/Actors/ActorSimulation.cs:1140-1147`；对照 `src/Actors/NightPlantComponents.cs:232-273`。

### M3-MECH-04（高，音频）放梯完成时漏掉 `PlaySample(SOUND_LADDER_ZOMBIE)`，且音频/资源链未接
- 原版 `Zombie::UpdateLadder` 在 `aBodyReanim->mLoopCount > 0` 后：`mBoard->AddALadder(...); mApp->PlaySample(SOUND_LADDER_ZOMBIE); mZombieHeight=HEIGHT_UP_LADDER; mUseLadderCol=...; DetachShield();`（`Zombie.cpp:4091-4101`，声音在 **4097**；只有这一处调用 SOUND_LADDER_ZOMBIE）。
- 项目 `src/Actors/LadderComponent.cs:106-131` 的放置完成分支（`actor.LadderPlacementTicks--` → 0 → `Host.AddLadderAt` → `StartWalkAnim` → `BeginClimb`）**没有任何 `PlayCue`/host 音效请求**；`LadderClimbRules.StepClimb`、`WalkerComponent`、`ActorSimulation` 中梯子相关新增也无该 cue。`src/UI/Audio/AudioDirector.cs:812-900` 的 cue 表（`zombie_falling` 等所在表）没有 `ladder_zombie`/`ladder` 行；运行资源 `assets_local\generated\startup_slice\sounds` 内没有 `ladder_zombie.ogg`（只有 `work\pvz_research\rebuild\r6_en\en\sounds\ladder_zombie.ogg` 与 asset-pipeline 源文件存在，长度 9636 B）。
- 复现：官方 5-3 探针 `Z_22` 在 cell(2,0) 放梯完成的那一 tick，读取 CueLog 看不到任何梯子声；源函数在 AddALadder 后恰调用一次 SOUND_LADDER_ZOMBIE。按 `FIDELITY_GATES` G3“漏一个都算 bug”，这是明确音频 FAIL。
- 位置：`src/Actors/LadderComponent.cs:114-131`；`src/UI/Audio/AudioDirector.cs:812-900`；资源缺项见上。

### M3-MECH-05（高）LADDER 搬运阶段吃非搭梯目标用了 `anim_eat`，不是原版 `anim_laddereat`；data 的 `carryEatAnimation` 是死字段
- 原版 `Zombie::StartEating`（`Zombie.cpp:6722-6751`）：`if (mZombiePhase == PHASE_LADDER_CARRYING) PlayZombieReanim("anim_laddereat", REANIM_LOOP, 20, 0.0f);`；`StartWalkAnim`（`:6754-6764`）才用 `anim_ladderwalk`。`anim_laddereat` 是 Ladder 专有 24 帧（data 也记录 `eatFrameCount` 是 anim_eat 的 24f；两者不可互代）。
- 项目 Z22 data 有 `ladder.carryEatAnimation: anim_laddereat`（`actors.json:13909`，`LadderDefinition` 默认 `ActorDefinitions.cs:1842`），但全 `src` grep 只在这两处定义出现，**production 无消费者**。表现层 `src/Presentation/Actors/PlantZombieActors.cs:2288-2318` 的 `case ActorPhase.Attacking` 固定 `SeekEatFrame(State.EatAnimTime, eatSpeed, _paperMad ? paperlessClip : null)` → `ActorSprite.SeekEatFrame` 默认 `_visual.Eat`（`ActorSprite.cs:1095-1103`，Z22 data `reanim.eat="anim_eat"`）；`WalkerComponent` 吃计时也不区分 LadderCarrying。
- 复现：R105 已实证 Z_22 vs SUNFLOWER(2,3) 进 Attacking 并扣血（官方 `run.log` 的 non-target 行）；该 Attacking 段真实绘制 `anim_eat`，不是 `anim_laddereat`。同样适用于 Z_22 在搬运中啃任何非 WALL_NUT/TALL_NUT/PUMPKIN 植物（含 POT 被移除后的目标等）的整个进程。`FIDELITY_GATES` G2 禁止错 clip/缺动画，故计 FAIL。
- 位置：`src/Presentation/Actors/PlantZombieActors.cs:2288-2318`；`src/Presentation/Actors/ActorSprite.cs:1095-1103`；`src/Data/GameData/actors.json:13909`。

### M3-MECH-06（高）Z_22 标 implemented 但完全缺 `damageStates` 与 LADDER 护盾外观/破盾粒子：不掉头掉手、盾无 damage1/damage2、盾破无 `PARTICLE_ZOMBIE_LADDER`
- 原版可掉肢体判定 `Zombie::CanLoseBodyParts`（`Zombie.cpp:3493-3505`）不含 ZOMBIE_LADDER；`UpdateDamageStates` 对它同样按 `mBodyHealth < 2/3*max` 掉 Arm、`< 1/3*max` 掉 Head（与 Z_01 相同 `damageStates`）。另外 `TakeShieldDamage` 对 SHIELDTYPE_LADDER 在护盾降到 <2/3 时 `SetImageOverride("Zombie_ladder_1", IMAGE_REANIM_ZOMBIE_LADDER_1_DAMAGE1)`、<1/3 时 `..._DAMAGE2`（`Zombie.cpp:7658-7667`）；`DropShield` 的 SHIELDTYPE_LADDER 分支在 `(mPosX+31,mPosY+80)`、`mRenderOrder+1` 加 `PARTICLE_ZOMBIE_LADDER`（`:7592-7601`，`DoesntLeaveBody` 可抑制），并在 `DetachShield` 中 `ReanimShowPrefix("Zombie_outerarm", RENDER_GROUP_NORMAL)`（`:8859-8877`）。
- 项目 `src/Data/GameData/actors.json:13619-13920`（Z_22 整块）**没有 `damageStates`**（Z_01 在 `:5002`、Z_02 在 `:5616` 等有），`appearance` 只有 `variantChance/variantTracks/forcedHiddenTracks`，**没有 `shield` 分层**；`ActorInstance.cs:1053` 的整段掉肢体逻辑是 `if (Definition.DamageStates is { } damageStates …)`，`:1310-1312` 的 `CanLoseBodyPartsForDrop` 也是 null→false。`ActorInstance.cs:1297-1305,1364-1379` 的 DropShieldAtDeath 仅清类型/血量，无梯子图覆盖或粒子请求；全 `src` 无 `PARTICLE_ZOMBIE_LADDER`/`Zombie_ladder_1_damage` 的 production 消费（仅 `Presentation/Actors/PlantZombieActors.World4R155.cs:193-195` 为磁铁道具选图与 `World4Magnet.cs` 用它做磁铁伤害索引）。
- 复现：5-3 spawn Z_22 后把 body 打到 <333（例如一发自损/多次伤害到 300）→ 项目 `ArmDropped=false` 且不掉手；打到 <167（如 160）→ `HeadDropped=false`（无 `damageStates` 则根本不到阈值分支），仍正常继续放梯/爬梯。护盾被豌豆打到 300 或 100 时 `ShieldType`/图不变（无 `appearance.shield.stages`），盾清零时无梯子掉落粒子（只有通用消失 + `shield_hit`）。这些是 M3 把 Z_22 从 dataOnly 升 implemented 后新暴露的还原缺口，G2/G6 明令缺失即 bug。
- 位置：`src/Data/GameData/actors.json:13619-13920`；`src/Actors/ActorInstance.cs:1053-1088,1310-1312,1364-1379`；对照 `ActorDefinitions.cs:1039-1071,1181-1210`。

### M3-MECH-07（中，粒子）ButterSplat 漏掉 `particleSpinSpeed=-200..200` 随机转速轨道
- 已解码原版 `work\pvz_research\asset-pipeline\out\particles\ButterSplat.json:256-279`：`particleSpinAngle default 0`，但 **`particleSpinSpeed` 有节点 t=0 lo=-200 hi=200 dist=1**（与 Pea/Cabbage/Star bits 相同单位）；不是“spin default 0”。
- 项目 `src/Actors/ProjectileParticles.cs:273-299` 的 Butter profile 注释写“spin default0”，并在 **`:297` `BitsSpinSpeed = ParticleTrack.Empty`**；对比同文件 Pea `:137`、SnowPea `:172`、Puff `:198`、Star `:234`、Cabbage `:269` 都正确写了 `new ParticleTrackNode(0f,-200f,200f,true)`。因此 Butter 的 6..10 个 Star bits 全部不自转，原版每个有小角度随机自转；是粒子运动参数漏项（G3）。
- 位置：`src/Actors/ProjectileParticles.cs:277-298`（`:297`）。

### M3-MECH-08（中，粒子位置）Butter 命中僵尸时被错误套用“-60 X”修正——条件用 `kind != Cabbage` 而不是源 `motion != LOBBED`
- 原版 `Projectile::DoImpact`（`Projectile.cpp:911-936`）：`aPosX = aSplatPosX + 52.0f - theZombie->mX; … if (mPosX > theZombie->mX + 40 && mMotionType != ProjectileMotion::MOTION_LOBBED) aPosX -= 60.0f; … aPosY=clamp(aPosY,20,100);`。LOBBED 的 Cabbage/Kernel/Butter 都**不做**这 -60；Butter 的 `aSplatPosX = aLastPosX-20, aSplatPosY=aLastPosY+63`（`:897-900`）。
- 项目 `src/Actors/ProjectileParticles.cs:653-662` 的 `ZombieAttachedPosition` 保留了旧特例 `if (kind != ProjectileSplatKind.Cabbage && projectileX > zombieX + 40f) localX -= 60f;`。新加 Butter 后 `kind==Butter` 走 `kind != Cabbage` 分支，**只要 `lob.LastX > zombie.X+40` 就被左移 60 px**；源对所有 LOBBED 都禁止此移位，Cabbage 只是碰巧因为例外命名没被套。该函数由 `LevelRuntime.Particles.cs:288-302` 在 Butter 真实命中时调用：对 `LobbedProjectile` 传入的 splat 起点是 `lob.LastX`（`:296-300`）。
- 复现：任意 5-3 Butter 命中，若命中 tick 的 `LastX > zombie.X+40`（Lob 40×40 rect 与僵尸矩形 touch/重叠时的常见情形之一），读 `rt.LastProjectileHit.SplatX` 与 `zombie.X + (lob.LastX-20+52-zombie.X)` 的源公式相差 -60。无论触发频率，代码路径与源不等价，计 FAIL（粒子错误附着到身体更靠左的位置）。
- 位置：`src/Actors/ProjectileParticles.cs:653-662`；`src/Level/LevelRuntime.Particles.cs:296-302`；源 `Projectile.cpp:897-936`。

### M3-MECH-09（中，条件偏差）清梯条件不是 `Plant::Die`：含梯格内其他非飞行植物先死时项目保留梯子，原版立即清掉
- 原版 `Plant::Die`（`Plant.cpp:4932-4953`）：`if (!Plant::IsFlying(mSeedType) && IsOnBoard()) { aLadder=GetLadderAt(mPlantCol,mRow); if(aLadder) aLadder->GridItemDie(); }`——**该格任一非飞行植物死亡都清梯**，不看还有没有活着的 ladderTarget。
- 项目 `src/Level/LevelRuntime.Ladders.cs:76-101` 的 `CleanupLaddersWithoutPlants` 遍历 SnapshotActors，只把 `catalog.Get(snapshot.ActorId).LadderTarget` 的活植物标记为保留来源（`:86-93`），最后 `if(live[i]) continue`（`:97`）不删。结果：只要同格还存在任一活 ladderTarget，梯子就不会因另一植物死亡而清。
- 复现（合法 5-3 布局）：同格允许形成多植物的场景（屋顶预置 POT + 同格 WALL_NUT/TALL_NUT/PUMPKIN，及 PUMPKIN 与内部 WALL_NUT）。若先把梯子搭在 PUMPKIN（或任意梯宿主）上，再以独立伤害/铲子让该格的另一个非梯目标或较低层 POT 死亡（顶部/内部宿主仍活），原版在该 `Plant::Die` tick 调 `GridItemDie` 删除 ladder，项目下一 tick `CleanupLaddersWithoutPlants` 因仍有 live ladderTarget 保留 ladder。此偏差独立于官方仅测“唯一 WALL_NUT 死”的用例；官方该条虽过，不覆盖多植物同格。
- 位置：`src/Level/LevelRuntime.Ladders.cs:76-101`；`src/Level/LevelRuntime.Advance.cs:110-112`（每 tick 后清理）；源 `Plant.cpp:4932-4953`。

## 2. 其他静态观察（不单独计产品 FAIL，但建议随修）

- `LadderClimbRules.StepClimb`（`src/Actors/LadderComponent.cs:46-63`）里 0.8、0.5 阈值、90、0.5 都是字面量，完全没读 `actor.Definition.Ladder.ClimbStep/ClimbSlowSpeedThreshold/ClimbExitAltitude/ClimbSlowStepX`（data 在 `actors.json:13908-13916` 已定义）。5-3 数值碰巧一致，所以不另计 FAIL；属“数据不是唯一来源”的维护风险。
- `LadderComponent.Tick`（`:106-155`）无源的 `!mHasHead` / `mMindControlled` 早退（源 `UpdateLadder` `Zombie.cpp:4076-4077`）。因现状 Z_22 无 `damageStates`（M3-MECH-06）掉不了头、5-3 又无自然催眠，目前不可独立复现；修好 06 后这条会成为下一层可见 bug。
- 项目 Ladder 读 data 的 `LadderComponent.CarryEatAnimation` 已定义（`ActorDefinitions.cs:1842`）但没用，见 M3-MECH-05；`LadderDefinition` 的 `Climb*` 属性同样完全未消费。
- 本轮未做：听感/录波（所有 Godot runner `--mute`；仅 CueLog 层面审计）、完整 20 波自然通关到奖励、replay（deferred）、PvZ 帧级截图视觉全量（属 visual 席）。本席不把这些声称为 PASS。

## 3. 本轮方法 / 范围说明

- 方法（非复用作者结论）：(a) 以 HEAD d0e2307 重新由官方 runner 构建并 fresh 跑 M3 800/1280 双窗 + Core；(b) 对新改 `src/Actors/*`、`Level/*`、`Presentation/*` 逐 hunk 对照原版 `Zombie.cpp / Plant.cpp / Projectile.cpp / Plant.cpp::Die` 与 `WORLD5_SCOPE` 数值；(c) 对 `actors.json` 用 JSON 语义归一 diff（浮点/整数归一化后只有 12 处真实变化：P04/P24/P31 ladderTarget、P35 components/shoot、2 个 projectile、Z22 components/idle/reanim/walk/melee/ladder），确认无夹带旧角色改动，随后逐字段对源；(d) 查 audio cue 表与 runtime 资源，而非只看代码是否调用了 `PlayCue`；(e) 读解码后的 `ButterSplat.json` 配置（asset-pipeline）逐轨与 profile 对照。
- 本轮已读：`docs/FIDELITY_GATES.md` 全文、`docs/WORLD5_SCOPE.md` §2 / §3.1 / §3.3、`docs/W5_M3_R105.md` 全文；`docs/CURRENT_CAPABILITIES` 与 5-3 实际 JSON 关键字段抽验；`W5_M2_R104.md`、`INDEPENDENT_W5_M2_REVIEW15-17/MECH` 摘要、`W5_M1_R49..R93.md` 范围与标题；未重扫 4-1 之前/W4 旧全量。
- 读数边界：官方 42 项（其中静态 pin 与真实 5-3 chooser/battle/shot/ladder 场景）全过，说明 M3 的已声明主线（池 35、20 波/两旗/intro@10,19、15 预置盆、KERNEL/BUTTER 20/40、30-tick 发射、400t 僵直自洽、Z22 放梯/爬梯/三目标等）在官方场景成立；上面 9 条是官方未断言处新发现的偏差，不改变官方 42/0 这个事实，但按 `FIDELITY_GATES` §4“发现任何一处→打回修复→三遍全部重验”，本轮结论为 **FAIL / 不可发布**。
