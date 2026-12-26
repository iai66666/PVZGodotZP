# R163 僵王机制与呈现核对报告

- tree: `tree-491bf757b1af1c8b`
- task: `r163-boss-mechanics`
- 工作目录: `D:\all\项目\PVZGodotZP`；未 commit。
- 原版基准：EN 1.0.0.1051，参考 `work/pvz_research/_src/PvZ-Portable/src/Lawn/Zombie.cpp`、`Plant.cpp`、`LawnMower.cpp`、`Board.cpp`（以及 GOTY 反编译 `Reanimator.cpp`、`Zombie.cpp`）。
- 与 `r163-mower` 协调：保留其 `HeadCounter` 死循环修复、`SpawnAttack -> PickRowForNewZombie("Z_01")`、球扫小推车 `BossFireballMowerRequest`；最终重跑其探针仍 53 pass / 0 fail。

## 逐项结论（已修并验证）

| # | 原版依据 | 实现与验证 |
| --- | --- | --- |
| 1 | `Zombie.cpp 6483-6503 SquishAllInSquare`：DRIVE_OVER 跳过 IsSpiky；`Plant.cpp 2321-2359 Plant::Squish`：醒着的 Cherry/Jalapeno/Doom/Ice 与已出土（非 NOTREADY）土豆雷只 DoSpecial，未出土土豆雷/普通植物进入 500 tick mSquished；`Plant.cpp 669-672 IsSpiky` 仅地刺/地刺王。 | `BossComponent.UpdateFireball` 走 `SquishPlantsInCellRequest(..., driveOver:true)`。桥区分 `driveOver`：只在该模式跳过地刺/地刺王，且不触发任何车辆扎爆；其他植物与南瓜逐株 `SquishPlant`。灰烬/寒冰菇只 DoSpecial（`RemoveRequested=true`、`Squished=false`），未出土雷 squish，armed 雷爆炸，地刺/地刺王+南瓜仅南瓜碎；普通植物+南瓜两者都 squish。Boss 踩/RV 调用 `driveOver:false` 的直杀路径（Spikeweed 与 Spikerock 都可被 squish）。探针 17 项此项全过。 |
| 2 | `Zombie.cpp 10035-10073 BossDestroyIceballInRow/BossDestroyFireball`；`Plant.cpp 4227-4257 BurnRow` 仅火爆辣椒，`4204-4225 IceZombies` 仅寒冰菇。 | `ActorSceneBridge.RowBurnRequest` 行燃烧结束后调用 `DestroyIceballByJalapeno(row)`（仅同行活冰球）；`BoardIceTrapRequest` 调用 `DestroyFireballByIceShroom()`（仅活火球，不限行）。两者只清 `BossComponent` 的活动球状态与表现，保留 `FireballDestructionReason` 供证据；樱桃/毁灭等用 `ExplosionRequest`，不会触发这两个钩子。探针 7 项全过。 |
| 3 | `Zombie.cpp 6450-6480 FindZombieTarget` 以正常行匹配 + 实时 GetZombieRect，不经 `EffectedByDamage`；`Zombie.cpp 8117-8135` 俯身阶段可被植物攻击；`Plant.cpp 4783-4786` 植物目标行差对 Boss 置 0；原版 Z_26 body rect x=700..790。 | `ZombieMeleeRules.HorizontalOverlap` 目标体改用 `ZombieBodySpan.From(other)`（读取 Boss OnSpawn 的 per-instance (0,90) override），修掉原先 `Definition.Melee.BodyLeft=700` 再加 mPosX 得 1400、永远啃不到的问题；仍仅同行可啃。实跑：行2魅惑尸在站立 Idle 下走右到 boss 啃咬（hp 40000→39816 左右），行1走到 x>850 被移除、零伤害；俯身时行3食物目标 false、行2 true。第9列(索引8) armed 土豆雷与第8/9列(索引7/8)倭瓜实跑: 站立不触发，俯身后分别 −1800；平顶第6列豌豆在 head-down 活体弹道实际 −40。 |
| 4 | `Zombie.cpp 8117-8135`：仅 87(HEAD_IDLE_BEFORE_SPIT)/88(HEAD_IDLE_AFTER_SPIT)/89(HEAD_SPIT) 可被植物/投掷物伤害，Enter/Idle/技能/HeadEnter/HeadLeave/Defeated 均 false。 | `CombatEligibility.IsBossDamageExposed` 同时接入 live `EffectedByDamage(ActorInstance)` 与 `ActorSnapshot.BossExposed`（含 snapshot cache 失效比较）；14 个 Boss 状态逐项断言只 87/88/89 为真。活体豌豆射手 col6（平屋顶）站立 Idle 300 tick hp=40000；切俯身 400 tick 实际掉到 39960。魅惑直接啃咬绕过该门（原版 FindZombieTarget）；armed 雷爆炸 Standing boss 也因该门 hp 不变。 |
| 5 | `Zombie.cpp 10466-10494 BossDie`：清理自己火球，再对除自身外的非 dead/dying 僵尸 `DieWithLoot`；第二只 Boss 的 DieWithLoot 会走 BossDie 并清自己的球。 | `LevelRuntime.OnBossDefeated -> ActorSceneBridge.KillOtherZombiesForBoss` 对每个活僵尸（含第二只 Z_26）先 `ClearOnBossBoardWipe` 清其球并禁止重复回调，再 `DieNoLoot`；主 Boss `Die` 清自身球。实跑第二只 Z_26（行3，FireballActive=true）与普通僵尸：主 Boss 3 tick 后 Defeated；其余存活僵尸=0；第二只 Boss 移除、第二只火球 `FireballDestructionReason=bossclear` 且球表现节点已释放/隐藏。 |
| 6 | `Zombie.cpp 10263-10439` 仅 Idle / HEAD_IDLE_BEFORE_SPIT / HEAD_IDLE_AFTER_SPIT 检查健康=1并死亡，HEAD_SPIT 不查，等动画结束切入 88 后才死；`8929-8933` 死亡清冰冻。 | `BossComponent.Tick` 顶部门去掉 Enter/HeadEnter，仅保留 Idle/87/88；停在 89 的 HP=1 不死，`Immobilized`（冰封）在 switch 前返回使 `_phaseTicks` 停住；解冻后 239 tick 走完 89→88→91；实跑寒冰菇在 89 阶段把 HP=1 Boss 冻结，连续两次冻结共 200 tick `phase=100`、`state=89`、`hp=1`，解冻后 239 tick 才 Defeated。`Die` 调 `RemoveColdEffects` 后死亡表现 clip=`anim_death`。 |
| 7 | `Zombie.cpp 9712-10464` 各动作的原始 clip 与 fps；`BossSetupReanim 10496-10515` attached driver offset(28,-84)×1.2、Boss_head2、18fps idle；`BossHeadSpitContact 10105-10130` 火/冰球 `anim_form@16 -> anim_role@2`。 | 新增 `ZombieActor` 的 `ApplyBossVisual / SyncBossDriver / SyncBossBall`：Enter anim_enter@12、Idle anim_idle@6、Spawn_1..5@12、Stomp_1..4@12、bungee enter/leave、RV_1@16、head enter@12、head_idle@12、head_attack_1..5@12、head_leave@12/24、death@18；chilled 0.5、冰冻暂停。driver 以 `AttachInline("Boss_head2")` 挂到 body、`OverlayTransform = head2 matrix * T(28,-84)*1.2`；按状态 idle/drive@36/laugh@18/death，parent hidden 时隐藏。两张原版火冰球 reanim 作为 Actor 子节点按 `BossComponent.FireballX`/`Host.GetBoardPosYBasedOnRow(x+75,row)-90` 定位，`anim_form` 播完切 `anim_role`，`FireballActive` 清掉立即隐藏。 |
| 8 | 用户追加：armed 土豆雷被冰火球/僵王砸车/脚踩是炸而非碾压；站立 Boss 不应因此掉血。 | `Plant::Squish` 的 `TriggerSpecial` 路径已覆盖：driveOver true 与 false 下 armed 雷都 `RemoveRequested=true,Squished=false`；同一 tick 的 `ExplosionRequest` 经 `EffectedByDamage` 挡掉站立 Boss（两种测试都 hp=40000）。Probe 2 项加入并过。 |
| 9 | **1051 源：`D:\all\项目\DSH工作区\r163_orig1051\Zombie.cpp 8638`** `if (mBodyHealth >= 1800 || ZOMBIE_BOSS) { TakeDamage(1800,18U); return; }`，没有按类型阈值0/严格>；GOTY/PvZ-Portable 同。`TakeDamage` 7977-8004 的 0x12 = HITS_SHIELD_AND_BODY|DOESNT_LEAVE_BODY；`PlayDeathAnim 8942-8949` 仅普通僵尸被 DOESNT_LEAVE_BODY 立即 DieNoLoot，Boss/Garg/Redeye 仍走 `anim_death`；`<1800` 的 charred 分支不读防具。 | **最终核对：未改 ApplyBurn 条件/防具路由，现状 emergent 正确。** 真跑矩阵（R163BossProbe 12 项）：**普通 Z_01** 1799→charred（`AshDeathStarted=true,DeathStarted=false`）；**1800→HP0 死但 `AshDeathStarted=false,DeathStarted=false,ImmediateBodyRemoval=true,Phase=Dead`（无灰烬、无死亡动画）**；1801→普通 TakeDamage 分支剩 **HP=1 存活**（非charred/无死亡动画）。**巨人 Z_24 / 红眼 Z_33** 1799→charred；**1800→HP0 且 `AshDeathStarted=false,DeathStarted=true,Phase=Dying,ImmediateBodyRemoval=false`（普通 anim_death）**；1801→HP=1 存活。 |
| 10 | 灰烬×防具：同上 `ApplyBurn 8638 -> TakeDamage(1800,18U)`，`TakeShieldDamage` 后 HSAB 把余伤重置回 1800；`TakeHelmDamage` 不重置，头盔先吸收剩余才轮到本体；`<1800` charred 分支不读防具。 | 实跑 `ActorSimulation.ApplyBurn`：1) 本体1800+锥帽盔1000→盔0、本体1000、存活、`AshDeathStarted=false`；2) 本体1800+铁门盾1000→盾0、HSAB 重置完整1800打本体→hp0死、`AshDeathStarted=false`、`DeathStarted=false`、`ImmediateBodyRemoval=true`；3) 本体1799+盔1000→charred 立即死、盔仍1000、`AshDeathStarted=true`。未改核心路由；探针 3 项全过。 |

## 呈现补全说明（Boss 本体/部件/层）

- 原版二进制 `Zombie_boss.reanim.compiled` 导出的 JSON 在 `anim_idle`(40..54) 只有 9 条腿/下身 image track 的 `f>=0`；`boss_body1`、`Boss_neck`、`Boss_head2`、`Boss_head` 等在该区间为 `f=-1`。所以旧实现只靠 `Zombie_boss.json` 原样采样时，画面只剩腿，`Boss_head` 只是隐藏的定位锚点。
- 新增 `BossReanimRepair`（`ReanimAssetLibrary.LoadDefinition` 对 `Zombie_boss` 自动调用）：对 upright clips（enter/idle/spawn/stomp/bungee/RV，含 HeadEnter 的前 21 帧），将上体/颈/头/天线一组 13 个 track 补为同一原始定义 frame 382（作者版 `anim_head_idle` 首帧，已在屏幕内）的 cel/位姿；腿、臂等其它 track 仍使用当前 clip 的原始动画。`anim_head_idle/attack/leave/death` 保持原样，故俯身表演、受击锚点、死亡序列仍来自原数据。这是按用户要求补全可读本体，不引入新贴图，不改判定帧。
- 结果（真窗 800×600）：Idle 显示头/脸/上体/天线 + 小僵尸 driver，19 个可见 track；head_down 显示原始 11 track 动画（头、颈、嘴、躯干）+ driver；HeadSpit 显示火球/冰球原型动画（新增导入的原版 JSON/PNG 在 startup_slice 的 reanim 本地目录，assets 被 gitignore）。
- 局限：纯视觉修复，仍以原版 frame 382 作为 upright 上体基准；idle 的 torso/head 是静态补位（腿/臂按自身原始 clip 动），不是逐帧重画所有 72 条轨；driver chilled 速度按原版 6fps 取半。

## 验证命令与证据

```powershell
dotnet build PVZGodotZP.sln -c Debug --no-restore
$env:PVZ_STARTUP_ASSET_ROOT="D:\all\项目\PVZGodotZP\assets_local\generated\startup_slice"
& "D:\all\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe" --path . res://src/Dev/R163BossProbe.tscn
& "D:\all\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe" --headless --path . res://src/Dev/R163MowerProbe.tscn --out="D:\all\项目\PVZGodotZP\work\r163_boss\mower_final"
```

- `R163BossProbe`：**66 pass / 0 fail**（真窗 800×600；`work/r163_boss/out/r163_boss_probe.log`）。
- `R163MowerProbe`（mower 所有 53 项回归）：**53 pass / 0 fail**（`work/r163_boss/mower_final_console.log`）。
- 真窗截图：`work/r163_boss/out/boss_idle.png`（Idle 头/身/driver）、`boss_head_idle.png`（HeadIdleBefore 原始俯身动画）、`boss_spit_ball.png`（HeadSpit + 火球 anim_form 正在飞出）；800×600。
- 证据探针：`src/Dev/R163BossProbe.cs/.tscn`。

## 本线涉及文件

- `src/Actors/CombatDamage.cs`（Boss 仅 87/88/89 damage-exposed helper/live gate）
- `src/Level/ActorSceneContracts.cs`、`src/Level/ActorSceneBridge.cs`（snapshot 携带 BossExposed + cache 比较；driveOver 标记；行火/寒冰菇消球；第二 Boss 清场清球）
- `src/Actors/IActorHost.cs`（SquishPlantsInCellRequest 新增可选 driveOver）
- `src/Actors/BossComponent.cs`（仅增量，保留 mower 三条；冻结 1HP lock、BossDie 清冷/球、消球方法、armed雷原路径、driveOver）
- `src/Actors/NightPlantComponents.cs`（仅 HorizontalOverlap 目标身体用 ZombieBodySpan.From）
- `src/Presentation/Actors/PlantZombieActors.Boss.cs`、`PlantZombieActors.cs`（Boss clips/driver/球/冻结/death 呈现钩子）
- `src/Presentation/Reanim/BossReanimRepair.cs`、`ReanimAssetLibrary.cs`（Boss upright 上体补全）
- `src/Dev/R163BossProbe.cs/.tscn`；汇报 `docs/R163_BOSS_MECHANICS.md`。
- 灰烬×防具/临界值核对结论：现有 `ActorSimulation.ApplyBurn` / `ActorInstance.ApplyDamage` / `BeginDeath` 路由符合 1051 原版，本线未改核心；仅新增真跑回归断言与证据（r163-rules 同步）。普通1800 的无灰烬/无死亡动画来自 DoesntLeaveBody 的 immediate removal；巨人/红眼1800 的 anim_death 来自 PlayDeathAnim 对 Garg/Redeye 的豁免，不是阈值差异。1801 打完后剩 1 HP 存活（原版计算），不是死亡。
- 本地素材（gitignored）`assets_local/generated/startup_slice/reanim/json/Zombie_boss_fireball.json`、`Zombie_boss_iceball.json`，及 `reanim/textures/reanim/Zombie_boss_*ball*.png`、`Zombie_boss_icefire_shadow.png`（来自原版 `asset-pipeline/out/reanim_all` + `en/reanim`；无新绘制素材）。

## 未做/说明

- 未 commit；无真实视频录制（按要求交 lead 统一录）。
- 本线未改巨人；南瓜套全植物系统测试由 r163-garg 线负责。
- 已知非阻断呈现近似：火/冰球使用原版 `anim_form/anim_role` 及绘制顺序，但 `ReanimPlayer` 仅内置 shield 分组，原版 `additive/superglow/superhilite` 专属叠加层未接专用 additive 材质；主球体/角色/层级正常。
