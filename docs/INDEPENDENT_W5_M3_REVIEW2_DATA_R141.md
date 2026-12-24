# W5-M3 第二轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m3-review2-data`（未参与 W5-M3 制作；只读数据 / 交互 / 预览席）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review2`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`f2d5bc105caf97876c215f87e1529f5a716328b7`（`f2d5bc1`，R106 修复提交）。开工 `git status --short` 为空（0 行）；本席未改 production/test/data、未 commit、未新增任何测试文件；仓内只新增本报告。落盘时另见并行席 `docs/INDEPENDENT_W5_M3_REVIEW2_MECH_R141.md`（非本席文件）。
> 范围：只验 **5-3 / 5-2 / 5-1 / R106 近期改动**；**首通**范围；W5 finished-adventure replay 按 `WORLD5_SCOPE.md`/R96 明确 deferred，不作 PASS/FAIL 依据；不重扫 4-1 之前或第四大关旧全量。
> 证据根=`D:\all\项目\DSH工作区`（下文相对路径默认相对该根）；原版对照根=`work\pvz_research\_src\PvZ-Portable\src`（下称源，`.cpp` 均在 `Lawn/` 或 `PvzpLib/`）。

## 0. 结论（先给 lead）

**FAIL（W5-M3 第二轮数据 / 交互 / 预览席，审定 HEAD f2d5bc1，首通范围）— R106 的 4 条首轮 DATA FAIL 已逐项复验修复；但本席新发现 1 条本席独有的交互 / 状态 FAIL（W5-M3-R2-DATA-01），并独立确认了并行 MECH 席报告的 2 条 R106 新数据 / 表现缺陷。请继续打回，不应按 PASS 合并。**

| ID | 严重度 | 一句话 | 归属 |
| --- | --- | --- | --- |
| **W5-M3-R2-DATA-01** | 中（G2 状态中断 / 旧 cursor 残留） | Z_22 搬运梯子在吃非搭梯目标（`Attacking`）时被非 Bypass 伤害打掉 LADDER 护盾：R106 只清 `LadderCarrying/WalkOverride`、没有把 `EatAnimTime` 归 0；原版 `DetachShield` 在 `mIsEating` 分支执行 `PlayZombieReanim("anim_eat", LOOP, 20, 0.0f)`，`mAnimTime` 归 0。项目下一绘帧按旧 `EatAnimTime` 直接切 `anim_eat`，吃动画从中段继续。 | **本席新发现，官方探针未覆盖** |
| **M3-R2-DATA-01（并行 MECH 席编号；本席独立确认）** | 高 | R106 新加 Z_22 `damageStates.armUpperImage` 写成普通 `IMAGE_REANIM_ZOMBIE_OUTERARM_UPPER2`，源 `Zombie.cpp:3813-3815` 对 LADDER 是 `IMAGE_REANIM_ZOMBIE_LADDER_OUTERARM_UPPER2`；错误符号不在 `Zombie_ladder.json` images 表，`SetTrackImageOverride` 返回 false（静默），掉臂后上臂仍为原图。并行席另报同块 `headParticle`/`armParticle` 文件与 `armTrack` 也错。 | 与并行 `INDEPENDENT_W5_M3_REVIEW2_MECH_R141.md` 同源，不重复计新 |
| **M3-R2-VIS-01（并行 MECH 席编号；本席独立确认）** | 中 | R106 新 LADDER 破盾粒子放在 `Zombie_ladder_1` 轨道中心（`actor.cs:640-664` 的 generic `SpawnArmorDropParticle`，数据 `particleTrack=Zombie_ladder_1`, `emitterOffsetX/Y=0`）；源 `Zombie.cpp:7592-7601` 的 LADDER 分支是固定 `(mPosX+31, mPosY+80)`，不是轨道中心。 | 与并行席同源，不重复计新 |

官方 R105/R93/R49 本席 fresh 全绿、R106 的 56 项断言通过，**不构成上述缺陷的反证**：R106 探针在盾破取消用例里只断言 `LadderCarrying/LadderPlacing/LadderClimbActive/WalkOverride/WalkAnimation`（`R105W5M3Probe.cs:373-375` 邻域），不碰 `EatAnimTime` / 正在 Attacking 的分支；Z22 damageStates 只检查 `is not null` 与护盾 stage 字段，不检查 armUpperImage 是否存在于 reanim images；破盾粒子只 `HasDescendantNamed` 节点存在，不读位置。

## 1. 本席 fresh 实跑（HEAD f2d5bc1，官方 runner）

| 检查 | 结果 | 证据（相对 `D:\all\项目\DSH工作区`） |
| --- | --- | --- |
| fresh solution build（R105 800 首次触发，官方 runner 内） | exit0；0 errors / 0 warnings | `runs\w5r2data_m3_800\build.log` |
| `R105W5M3Probe` 800×600 | exit0；**56 pass / 0 fail**；704 行；5 PNG | `runs\w5r2data_m3_800\run.log:542` SUMMARY；`:15` visible=800x600；SHA256 `EB8D9957C410AB472538ED4662A09176FECB1C0FFADE1F6A5065FD67A0882DD4` |
| `R105W5M3Probe` 1280×720-Wide（`-NoBuild -Wide`） | exit0；**56 pass / 0 fail**；702 行；5 PNG | `runs\w5r2data_m3_1280\run.log:542` SUMMARY；`:30` `WIDESCREEN ... position=(133,0) size=(800,600) visible=(1066,600)`；SHA256 `C14F96B72ADB40475398C17B2A3E665E4CBCCB6590A5B68770B1D7EB899B9F44` |
| `R93W5M2Probe` 800×600（locale-neutral 脚本 `work\r142-chooser-rerun-r13data.ps1`；与 r8mech 同口径，只删 `--locale/--lang` 覆盖） | exit0；**136 pass / 0 fail**；3949 行 | `runs\w5r2data_m2_800\run.log:3160` SUMMARY；SHA256 `DD712D3F54AE72F19D4FA7C338C8AB509C222450C2AEC40853A300624EF60BCA` |
| `R49W5M1Probe` 800×600 | exit0；**144 pass / 0 fail**；VALUES **91 / 0**；3083 行 | `runs\w5r2data_m1_800\run.log:536` VALUES（25 盆 / FLOWER_POT / savedLevel42）、`:2414` SUMMARY；SHA256 `F90D1A3FB08DA3D97486FC8D528C6F2C1C1CB065CE602A65203A0F6A1E200931` |

实跑命令（cwd `D:\all\项目\DSH工作区`）：

```powershell
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r2data_m3_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r2data_m3_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r2data_m2_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5r2data_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
```

## 2. 本轮 PASS 的复验（仅列本席实跑/直读确认）

- **R106 DATA-01 街景已修**：`5-3.json` `intro.streetZombies.types` 现为 `[Z_01,Z_02,Z_22]`（3 项）。800 与 1280 fresh 真窗均 `LEVEL street preview actors=9 ... types=[Z_01x6(c=41),Z_02x2(c=17),Z_22x1(c=4)]`（800 `run.log:77,92`；1280 `:77,92`），`candidates=62/62 candidateCounts=[0:41,2:17,21:4]`，街景 9 slots；无 Z_05/Z_03/Z_21。计数 6+2+1=9 与源 `PlaceStreetZombies` 的 clamp 公式一致。
- **路由/池**：fresh 800 `run.log:20` `only 5-1+5-2+5-3 routed among5x ... impl5=[5-1,5-2,5-3]`；1280 同。R93/R49 也各 PASS 其路由 pin。5-3 池 35=5-2 池 34+KERNEL_PULT（官方断言）；5-2 池 34 / 5-1 池 33 的 R93/R49 pin 通过；5-1 VALUES=25 盆/FLOWER_POT/42 未变。
- **首轮 DATA-02/03 及 R106 新字段**：fresh `run.log:247` `live KERNEL start=0 speed=-0.105579846 scale=0.95; BUTTER start=-0.87964594 speed=-0.051554598 scale=0.8`；项目数据 `KERNEL.rotationStart=0/speed[-.2,-.08]/minZ-30/drawScale.95`、`BUTTER.speed[-.08,-.02]/minZ-32/drawScale.8` 与源 `Projectile.cpp:102-117,545-561,1013-1023` 对应。`BUTTER` 命中 40、KERNEL 20、flags13、ButterSplat、400t、护盾阶段/破盾节点/多植物清梯等 56 条官方断言的通过日志见 `run.log`。
- **5-2/5-1 近期改动无回归迹象**：fresh R93 136/0（含 R104 5-1 自然首屏 `tl=6500 eff=4000 age=0 offY=516.00`，`run.log:2861`），R49 144/0（VALUES 91/0，25 盆/BUNGEE waves[5,9]/sky2/releasedDrops1/awardSeed=FLOWER_POT）。

## 3. 本席新 FAIL — W5-M3-R2-DATA-01：盾破时正在吃非梯目标，旧 `EatAnimTime` 未归 0

### 3.1 项目路径（HEAD f2d5bc1）

1. `src\Actors\ActorInstance.cs:998-1014`：护盾归零（`shieldDepleted`）且 `Definition.Ladder is not null` 时只清 `LadderCarrying=false / LadderPlacing=false / LadderPlacementTicks=0 / LadderClimbActive=false / ComponentOwnsWalk=false / WalkOverride=null / WalkHardCutPending=true`；当 `Phase == Attacking` 时**保留 Attacking**，没有清 `EatAnimTime` 或 `EatAnimLastTime`。
2. `src\Actors\ActorSimulation.cs:602-617`：`wasEatingBeforeShieldDrop = actor.Phase == ActorPhase.Attacking`；`ladderShieldDrop` 在 `!BypassShield` 的护盾耗尽命中为 true；`actor.ApplyDamage(...)` 之后 `if (ladderShieldDrop && !wasEatingBeforeShieldDrop) StartWalkAnim(...)`。**吃中分支故意不调 `StartWalkAnim`（正确，源无 Rand 抽），但也没有别处把吃动画时间清零。**
3. `src\Actors\WalkerComponent.cs:478-489`：`EatAnimTime=0` 只在进入 Attacking 时设；`AdvanceEatReanim` `:682-699` 每 tick 递增；全文件对 `EatAnimTime` 的赋值只在进入吃/其它切换，没有护盾破重置。
4. `src\Presentation\Actors\PlantZombieActors.cs:2267-2326`：`if (State.Phase != Walking) WalkHardCutPending=false;`（:2270-2271）；Attacking 分支 `ladderEatClip = State.LadderCarrying ? ...CarryEatAnimation : null`（:2312-2313），盾破后 `LadderCarrying=false` → override null → `Sprite.SeekEatFrame(State.EatAnimTime, eatSpeed, null)`（:2319）。`ActorSprite.cs:1095-1113`：`switched` 时只 `Body.StartBlend(20)` + `PlayBody(anim_eat)`，随后 `Body.SeekFramePosition(wrapped(State.EatAnimTime)*…)`，**把旧的归一化吃 cursor 直接用于新 clip**，仅 blend 存在。

### 3.2 原版证据（源）

- `Zombie.cpp:8859-8877 DetachShield`（LADDER 分支）：`ReanimShowPrefix("Zombie_outerarm", RENDER_GROUP_NORMAL); mZombiePhase = PHASE_ZOMBIE_NORMAL; if (mIsEating) PlayZombieReanim("anim_eat", REANIM_LOOP, 20, 0.0f); else StartWalkAnim(0);`。
- `Zombie.cpp:6754-6798` 不含吃分支；`Zombie.cpp:2898-2910 PlayZombieReanim` → `Reanimation::PlayReanim`（`PvzpLib/Reanimator.cpp:1335-1344`）→ `SetFramesForLayer`（`:1065-1073`）在 `mAnimRate>=0` 时 **`mAnimTime=0.0f`**（:1068）。所以原版在 eating 盾破后把 `anim_eat` 的 cursor 重新从 0 开始（并带 blend20），不延续 `anim_laddereat` 的相位。
- `Zombie.cpp:7607-7622 TakeShieldDamage`：任何使 `mShieldHealth` 到 0 的非 Bypass 伤害都走 `DropShield(theDamageFlags)`（LOS 7592-7601 的 LADDER 分支先 `DetachShield()`，然后粒子）。

### 3.3 可达复现（5-3 首通内）

`Z_22` 携 LADDER 护盾（500）在非梯目标（如 SUNFLOWER；官方 R105 已在 `(2,3)` 实测 Z22 对其进入 Attacking 并掉血，fresh `w5r2data_m3_800\run.log` `:516` 有 `anim_laddereat` PASS）旁啃食；此时用任一不绕盾的直射植物（Peashooter/Repeater/Snow Pea 等，5-3 pool 均有）把 `ShieldHealth` 打至 0（可在吃前先削到 1 发即破），且该命中不致死。按项目路径：护盾命中 tick `ActorInstance.cs:998-1014` 清 `LadderCarrying`（Phase 仍 Attacking）→ `ActorSimulation.cs:616` 因 `wasEatingBeforeShieldDrop` 不 StartWalkAnim → 下一次 `SyncVisualFrame` 从 `anim_laddereat` 切 `anim_eat` 且 `SeekEatFrame` 使用非 0 的旧 `State.EatAnimTime`。原版同一时刻 `DetachShield` 已把新 `anim_eat` 的 `mAnimTime` 归 0。若盾破发生在本轮吃动画开始后 T 百 tick（`EatAnimTime>0`），项目和原版从盾破起一直以同一速率但相差 T 的相位循环；下一帧即不是源帧。**这不是“旧 clip 残留”而是旧 cursor 残留**，FIDELITY_GATES G2 明令断防具等打断要检 `cursor/rate` 不残留旧 cursor。

### 3.4 为何现有 56/0 抓不到 / 建议

- R106 的破盾取消用例从 `Z_22` 行走搬运途中打盾（`R105W5M3Probe.cs` 的 `shieldSnap`/`carry` 测试，日志 `:528-530` 显示 `carryingBefore=True ...` 时 Phase 非 Attacking），只断言属性/`WalkAnimation`；没有“吃中盾破”场景，也没断言 `EatAnimTime==0`。官方 `anim_laddereat` 断言仅在盾未破的 Z22b vs SUNFLOWER 段（`:516`），不覆盖随后盾破。
- 修法：`ActorInstance.ApplyDamage` 的 Ladder shieldDepleted 分支（或 `ActorSimulation.ApplyDamage` 的 `wasEatingBeforeShieldDrop` 分支）在保留 Attacking 时把 `EatAnimTime=0f; EatAnimLastTime=-1f;`（对齐 `PlayZombieReanim(...,0.0f)` 的 mAnimTime=0 / mLastFrameTime=-1）；并可把 `EatAnimTime` 纳入 R106 测试。不要给 eating 分支增加 StartWalkAnim（会多一次 PickRandomSpeed + Rand(2)）。

## 4. 本席独立确认的 R106 新数据缺陷（与并行 MECH 席重叠，不重复编号）

### 4.1 Z22 `damageStates.armUpperImage` 错用普通僵尸符号（并行 M3-R2-DATA-01）

- **数据**：`src\Data\GameData\actors.json:13931-13932`：`armUpperTrack="Zombie_ladder_outerarm_upper"`、`armUpperImage="IMAGE_REANIM_ZOMBIE_OUTERARM_UPPER2"`（无 `armUpperImageFile`）。
- **源**：`Zombie.cpp:3813-3815`（`SetupReanimForLostArm` 的 `ZOMBIE_LADDER` 分支）：`GetTrackPosition("Zombie_outerarm_hand", ...); SetImageOverride("Zombie_ladder_outerarm_upper", IMAGE_REANIM_ZOMBIE_LADDER_OUTERARM_UPPER2);`。
- **证据/效果**：`assets_local/generated/startup_slice/reanim/json/Zombie_ladder.json` 的 `images` 含 `IMAGE_REANIM_ZOMBIE_LADDER_OUTERARM_UPPER2`=`reanim/Zombie_ladder_outerarm_upper2.png`（slice 中 1816 B），**不含** `IMAGE_REANIM_ZOMBIE_OUTERARM_UPPER2`（我以 JSON 属性枚举实测 False/True）；`PlantZombieActors.cs:3319-3331` 的 `ApplyArmDrop` 调 `SetTrackImageOverride(armUpperTrack, armUpperImage)`，而 `ReanimPlayer.cs:611-614` 要求 `_definition.GetTexture(imageSymbol) != null` 否则直接返回 false（无警告）。因此掉臂后下臂/手已隐，上臂 override 不生效，仍画原 `Zombie_ladder_outerarm_upper.png`，而非源的 `..._upper2` 断臂骨图；源正确图已在 slice。
- **可复现**：5-3 Z22 先破盾（或 BypassShield），再把 body 打到 `<500*2/3=333` 且 >0（如 body 300）：`ArmDropped=true`，但 `Body.TrackImageOverrides` 无 `Zombie_ladder_outerarm_upper` 键；`ApplyArmDrop` 内 `SetTrackImageOverride` 返回 false。修复只需改为 `IMAGE_REANIM_ZOMBIE_LADDER_OUTERARM_UPPER2`（无需额外 file）。并行 MECH 报告还列了同块 `headParticle`/`armParticle` 文件与 `armTrack`，本席也独立确认 `armTrack`：
- **同源子项 `armTrack`**：数据 `actors.json:13926` `armTrack="Zombie_outerarm_lower"`；`PlantZombieActors.cs:3363` 的 `SpawnLimbParticle(particle, damageStates.ArmTrack, ...)` 用它当作臂粒子发射轨道；源 `Zombie.cpp:3814` 对 LADDER 用 `GetTrackPosition("Zombie_outerarm_hand", ...)`，不是 lower。仅把它改 `Zombie_outerarm_hand` 会动 `ArmTrack` 的双重用途（`ArmHideTracks` 独立，无碍）；但若只改 armTrack，需确认 arm 粒子锚点数据语义。

### 4.2 破盾粒子固定偏移被轨道中心替代（并行 M3-R2-VIS-01）

- **源**：`Zombie.cpp:7592-7601` LADDER：`float aPosX=mPosX+31.0f; float aPosY=mPosY+80.0f; AddPvzpParticle(aPosX,aPosY,mRenderOrder+1,PARTICLE_ZOMBIE_LADDER)`；这是固定相对僵尸位置，不是 GetTrackPosition。
- **项目**：`Actor.cs:587-601` 的 `ApplyArmorDepleted` 调 `SpawnArmorDropParticle(depleted.Particle, track, slot)`；`:640-664` 取 `Sprite.Body.GetTrackCenterLocal(track)`（数据 `actors.json:14013` `particleTrack="Zombie_ladder_1"`，`:14037-14038` `emitterOffsetX/Y=0`）为粒子世界起点，没有任何 LADDER 固定 `(31,80)` 偏移。`Zombie_ladder_1` 轨道是动画轨道（JSON `tracks` 的 x/y 随手动画变动），所以项目起点随动画/帧变化，一定不是源的固定点。R106 探针只查 `ArmorDropParticle_shield_Zombie_ladder_1` 节点存在（`:371-372`），没查 Position。
- **影响**：破盾碎梯粒子离源位置，且随帧变化；属数据/表现小项，建议为 `ArmorDepletedDefinition` 增加固定偏移（或 `particleOffsetX/Y`）并断言节点位置。

## 5. 边界与未做 / 诚实限制

- 本席只 fresh 跑：R105 双窗、R93 800、R49 800。未跑 R93/R49 的 1280、未跑 Core/golden/selftest/validate-data/capability/gate（前轮/制作席/并行席数字不当作本席新证据）；不冒称它们 PASS。所有 Godot 进程 `--mute`，未做听感/录波；未自然打通 20 波/奖励全流程；未测 5-4..5-10 或旧全量。
- W5-M3-R2-DATA-01 为当前 HEAD 源码/数据与原版逐行对照的可复算结论（未新建临时 probe、未改仓内 test）；其余重叠项有数据/资产 JSON/源行号独立证据。`git diff --check` exit0；`git status --short` 在本席落盘时为未跟踪的本报告（另有并行席报告，非本席）。
- 本席未把 `WORLD5_SCOPE`/R96 明确 deferred 的 W5 finished-adventure replay 计入任何结果。

## 6. 证据索引

| 主题 | 关键位置 |
| --- | --- |
| fresh R105 800（56/0） | `runs\w5r2data_m3_800\run.log:542`；街景 `:77,92`；划值 `:247`；SHA256 见 §1 |
| fresh R105 1280-Wide（56/0） | `runs\w5r2data_m3_1280\run.log:542`；WIDESCREEN `:30`；SHA256 见 §1 |
| fresh R93 5-2 800（136/0） | `runs\w5r2data_m2_800\run.log:3160`；首屏 `:2861` |
| fresh R49 5-1 800（144/0, VALUES91/0） | `runs\w5r2data_m1_800\run.log:536,2414` |
| R2-DATA-01 项目锚 | `src\Actors\ActorInstance.cs:998-1014`；`ActorSimulation.cs:602-617`；`PlantZombieActors.cs:2267-2326`；`ActorSprite.cs:1095-1113`；`WalkerComponent.cs:478-489,682-699` |
| R2-DATA-01 源锚 | `Zombie.cpp:8859-8877`（尤其 8869-8877）、`:7607-7622`、`:2898-2910`；`PvzpLib/Reanimator.cpp:1335-1344,1065-1073`（1068 mAnimTime=0） |
| R106 失臂数据错 | `actors.json:13926,13931-13932`；源 `Zombie.cpp:3813-3815`；`PlantZombieActors.cs:3319-3331,3363`；`ReanimPlayer.cs:611-614`；`Zombie_ladder.json` images `IMAGE_REANIM_ZOMBIE_LADDER_OUTERARM_UPPER2→reanim/Zombie_ladder_outerarm_upper2.png`（无普通 OUTERARM_UPPER2） |
| 破盾粒子位置 | `actors.json:14013,14037-14038`；`Actor.cs:587-601,640-664`；源 `Zombie.cpp:7592-7601` |

**最终判定：W5-M3 第二轮数据 / 交互 / 预览席，审定 HEAD f2d5bc1，首通范围 FAIL。** 首轮 4 条 DATA 项已修复、3 份 fresh 官方探针全绿；但 R106 新引入的 Z22 失臂数据（与并行 MECH 同源）与本席新发现的“吃中破盾旧 EatAnimTime 残留”仍为产品级新 FAIL，按 FIDELITY_GATES §4 打回修复后重新三审。
