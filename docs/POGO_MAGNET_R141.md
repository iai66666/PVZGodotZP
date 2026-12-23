# W4-ACTOR — Z_19 POGO_ZOMBIE + P_32 MAGNET_SHROOM (r155)

- Timeline: `tree-cfd2d76d909797a1` / task=`w4-actor-pogo-magnet`.
- 工作目录：`D:\all\项目\PVZGodotZP`；开工 baseline HEAD=`a878a641`；期间 lead 另提交了不相关的 `5d10e63`（1-5 bowling hitbox），当前 HEAD=`5d10e63`；**本任务未 git commit**，全部改动留在工作区（41 项变更/未跟踪）。
- 状态：**self-audited**（build 0 error；Core **1789/0**，含新增 23 facts；R155 真窗 4:3 **29/0**、16:9 **29/0**，DIGEST 完全一致；validate-data crossIssues=0；1-1 selftest 239/0；save golden 30/0；CoordinateGate PASS 183 files；LevelIdGate PASS 164 files；CURRENT_CAPABILITIES --write）。三遍独立验证留给 lead（§7）。
- 证据卡：`work/w4-research/cards/POGO.md`、`work/w4-research/cards/MAGNET.md`；底稿 `docs/WORLD4_EVIDENCE_RESOLUTION.md` §6(E)、§5(Pumpkin/TallNut)。
- 不改 4-8.json / 关卡数据；4-8 仍 allowed NORMAL,CONE,POGO，reward=MAGNET_SHROOM（未动）。

## 1. 原版证据（PvZ-Portable d8be0dc；EN 1.0.0.1051 静态表/资产交叉）

### Z_19 POGO_ZOMBIE
| 源码函数 | 行 | 关键常量/分支 | 实现 |
| --- | ---: | --- | --- |
| ZombieInitialize POGO | 602-611 | phase 20；counter=Rand(80)+1；HasObject；health500；attack(10,0,30,115)；`anim_pogo` PLAY_ONCE_AND_HOLD @40fps，mAnimTime=1.0 | `PogoComponent.OnSpawn`；Z_19.pogo / melee；`ApplyPogoVisual` |
| PickRandomSpeed | 1199-1203 | ZOMBIE_POGO=.45 固定（无 RNG） | walker speedMin=speedMax=.45；`BounceSpeed` |
| PogoBreak | 1402-1428 | !HasObject return；flag16 无粒子；else PARTICLE_ZOMBIE_POGO（stick+30, order+1）；FALLING；NORMAL；StartWalkAnim(0)；rects (36,17,42,115)/(20,17,50,115)；shield NONE；HasObject=false | `PogoComponent.PogoBreak` / `BreakForMagnet`；`OnDeathStart`；ActorInstance 字段 |
| UpdateZombiePogo | 1430-1525 | height 默认40 / HB1..6=50+20i / FWD2=90 / FWD7=170；`AnimateCurveFloat(80,0,pc,9,height+9,CURVE_BOUNCE_SLOW_MIDDLE)`；pc7 reset anim；pc5 FOLEY_POGO_ZOMBIE；FWD2 && pc70 → VAULT target 若 TallNut → FOLEY_BONK + PARTICLE_TALL_NUT_BLOCK(target+60,-20,order+1) + PogoBreak(0)；pc0：无 target→BOUNCING / PickRandomSpeed /80；HB1→FWD2 vx=(x−plant.x+60)/80；else→HB1 vx=0 | `PogoComponent.UpdatePogo`；`BounceAltitude`；Walker.StartWalkAnim；R155 real TallNut |
| Zombie::Update / UpdateZombieWalking | 4347-4350,4120-4128,4370 | phaseCounter--（Immobilized skip）；walking aSpeed=mVelX×chilled .4；UpdateZombiePogo 在 UpdatePlaying 之后 | `PogoComponent.Tick` |
| CanBeFrozen / CheckIfPreyCaught / DropHead | 8082,6832,3566-3570 | IsBouncingPogo 不可冻（可 chill）；bouncing 不取食；DropHead→PogoBreak(flags)+POGO_HEAD | `IceTrapRules.CanBeFrozen`；`ActorSimulation.ApplyDamage` hook；damageStates |
| PlayDeathAnim / UpdateDeath | 8951-8954,9175-9177 | POGO altitude=0；fall time=.84；rate RandRangeFloat(24,30)+Rand(100)；anim_death 39f | Z_19.death；`OnDeathStart`；`StepDeath` |
| GetPosY / GetDrawPos / DrawIceTrap / DrawShadow | 8025-8028 / 5981-5983 / 6215-6218 / 9538-9551 | mPosY−16；GetDrawPos +16；ice offset−10,+20；IsBouncingPogo|HEIGHT_FALLING 阴影 +altitude | RowYOffset；visualRoot y=8；IceTrapOffsetX/Y；ShadowAddsAltitude；shadow(8,100) |
| SetupReanimForLostArm POGO / DropArm | 3786-3792 / 3885-3909 | upper→POGO_OUTERARM_UPPER2；stickhands→STICKHANDS2；stick→STICKDAMAGE2；stick2→STICK2DAMAGE2；arm particle=Zombie_outerarm_hand | `damageStates.armExtraImageOverrides`；`ApplyArmDrop` |
| Plant::FindTargetZombie | 4839-4842,4850-4856 | CHOMPER skip 仅 phase20；POTATOMINE skip POGO&&HasObject | `PogoComponent.ChomperSkipsTarget/PotatoMineSkipsTarget`；bridge 过滤 |
| MowDown | 8640-8643 | DropHead(0)→PogoBreak(0)；altitude=0 | `BeginMowerSquash`；`StepDeath` mower hook；mowerSquash |

### P_32 MAGNET_SHROOM
| 源码函数 | 行 | 关键常量/分支 | 实现 |
| --- | ---: | --- | --- |
| PlantDefinition | 81 | cost100/recharge750/NORMAL/launchRate0/REANIM_MAGNETSHROOM | P_32 data；GameData |
| PlantInitialize | 110-200,457-460 | state0；rate10..15；blink 400+Rand(400)；launch0；nocturnal；MD only SetTruncateDisappearingFrames | 既有 PlantAnimationRates/Blink/Sleep；reanim |
| MagnetShroomAttactItem | 1858-1970 | state SUCKING / countdown1500 / anim_shooting blend20@12fps；FOLEY_MAGNETSHROOM；PAIL/FOOTBALL/DOOR/LADDER/POGO/JACK_RUNNING/DIGGER 全分支（位置、图像、dest roll、type） | `MagnetShroomComponent.AttackItem`；MagnetItemType；Suppress*DropParticle |
| UpdateMagnetShroom | 2008-2159 | item 5% 归位 dist>20；CHARGING==0→READY + Rand(10,15) + anim_idle blend30 + item0 none；SUCKING loopCount>0→anim_nonactive_idle2 blend20@2→CHARGING；target predicate；radius 270/320，center mY+20，row±2；score=Distance2D+80|dy|；GridItem ladder | `MagnetShroomRules`；`MagnetShroomComponent.UpdateMagnet`；`TryFindClosestLadder`+host hook |
| Plant::DoBlink | 3015-3027 | SUCKING/CHARGING 在 pre-roll 后 return | `PlantBlink` blocked |
| DrawMagnetItems | 3693-3802 | 5 slots；scale .8；bucket/football/screendoor/ladder 1..3；pogo 3列 sheet；plated ladder；pickaxe | `UpdateMagnetItemVisuals`/`ResolveMagnetItemSprite` |
| DrawShadow | 3830-3919（无磁力分支） | default−3,51 scale1 | P_32.shadow |

外网/wiki 检索只作线索（蹦蹦：Tall-nut 挡、寒冰菇不可冻；磁力菇：范围与时长各站说法不一）。**以源码为准**：半径 270/eating320、row±2、1500 tick countdown（15s@100Hz）、not 10s。详见卡片。

## 2. 关键实现

- 新文件：`src/Actors/World4Pogo.cs`、`src/Actors/World4Magnet.cs`、`src/Presentation/Actors/PlantZombieActors.World4R155.cs`、`src/Dev/R155PogoMagnetProbe.cs/.tscn`、`tests/PVZGodotZP.Core.Tests/W4PogoMagnetR155Tests.cs`。
- 数据：`actors.json` P_32/Z_19 从 dataOnly→implemented（P_32: reanim/bodyRate/blink/shadow/magnetShroom；Z_19: walk/idle/reanim/damageStates/death/mowerSquash/shadow/pogo/visualRoot y8）；`particles.json` +zombie_pogo(1 emitter)/+zombie_pogo_head(2 emitters)；FoleyCueTable id26/42；音频 pogo_zombie.ogg / magnetshroom.ogg；资产补 6 张 pogo damage2 图、ladder damage1/2 图、ZombiePogo(.png sheet 3 cols)/ZombiePogoHead.png。
- 通用系统接线：ActorCatalog/ComponentParameterRules/ActorComponentFactory `pogo` + `magnetShroom`（工厂键 lowercase 防坑）；`ActorInstance.HasObject/RowYOffset/BodyTopOffset/PogoAnimationResetPending/Suppress*DropParticle`；`ActorSimulation` death/head-drop/mower hooks & StepZombieRowPosition+RowYOffset；`NightPlantComponents.IceTrapRules.CanBeFrozen` Pogo bounce exclusion；`World4Digger` HasObject维护（Digger pickaxe 被磁力吸所需）；IActorHost `TryGetActorTrackCenter`/`MagnetLadders`/`TryFindMagnetLadder`/`MagnetLadderRequest`；bridge + Actor track centre world（GetTrackPosition=GetTrackMatrix中心点）。
- 定位：任何逻辑不使用屏幕像素/视口宽；只用 BoardGeometry/Actor X/Y/row band；见 CoordinateGate PASS。

## 3. 完整表现/交互要点

- Pogo 动画：spawn `anim_pogo` once-hold @40fps 且 mAnimTime=1.0（preview 同）；pc7 重置；每 tick 只调用一次 Reanimation::Update（AutoAdvance=false）；弹跳中 IS 不可冻/chill 仍可；冰罩偏移 (−10,+20)。PogoBreak→hard cut anim_walk（47f _ground）；死亡清 altitude；DropHead→PogoBreak+ZombiePogoHead(两 emitter：head + glasses)；arm drop 四个图像 override；高坚果+Pumpkin 仍被 VAULT 命中（normal 槽）。
- Magnet：READY/NOTREADY→SUCKING→(217 update)→CHARGING→1500 tick→READY(+idle re-roll/blend30/item0 清空)；blink 在 26/27 block；item 5 槽、5% 归位、>20 停止；各铁件分支与源 RNG 顺序；真实窗 bridge 提供 GetTrackPosition 起点；fallback 用于无视觉 host。
- 省略/边界：Yellow butter 系统全项目无（未引入）；Ladder Zombie dataOnly、GridItem ladder 无 live 存储 → host hook + pure rule（Chebyshev≤2 & row bias .05）+ Core test，无真窗实物；[O] 本轮没有新增 exe 反编译函数，逻辑为 [S] PvZ-Portable + [O] 1.0.0.1051 manifest/reanim/static 交叉。

## 4. 测试 / 门禁（最终工作区）

| 命令 | 结果 | 日志 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.csproj --nologo -v q` | 0 error | — |
| `dotnet test tests/PVZGodotZP.Core.Tests/...` | **1789/0**（含 W4PogoMagnetR155Tests 23：Pogo 10 + data/magnet 13） | — |
| R155 真窗 4:3（800×600） | **pass=29 fail=0**；截图 `r155_43_pogo_bouncing_start.png` 等 | `work/r155-probe-43.log`；`work/w4-research/r155-pogo-magnet-probe/` |
| R155 真窗 16:9（1280×720，visible1066.667×600） | **pass=29 fail=0**；截图 r155_169_* | `work/r155-probe-169.log` |
| 4:3 vs 16:9 DIGEST | 完全相同：`magState=27 magTimer=999580 magRate=12.682 mcompItem=10 magX=360 magY=165 p2X=391.14 p2Y=34 p2State=0 p2Alt=21.375 p2MaxAlt=59 p2Has=False p4Hp=480 p4Alt=30.775 p3Hp=480 hTall=8000` | 两日志 R155 DIGEST 行 |
| validate-data (`godot --headless --path . -- --validate-data`) | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 ... crossIssues=0` | `work/r155-validate-data.log` |
| 1-1 selftest（LevelScene --level=1-1 --selftest --mute） | **passes=239 failures=0** | `work/r155-selftest.log` |
| save golden（tools/save_golden/run-save-golden.ps1） | **pass=30 fail=0** | `work/r155-save-golden.log` |
| CoordinateGate.ps1 | PASS（183 files） | `work/r155-coordinate-gate.log` |
| LevelIdGate.ps1 | PASS（164 files） | `work/r155-levelid-gate.log` |
| capabilities `dotnet run --project tools/capabilities/CapabilityReport.csproj -- --write` | wrote md/json（implemented 32 plants / 18 zombies） | docs/CURRENT_CAPABILITIES.* |

R155 真窗覆盖：真实 4-1 fog 战局，真 TryPlant MAGNET_SHROOM、真 ActorSceneBridge.Spawn Z_03/Z_19、真 SpawnProjectileRequest PEA(Ground) 命中空中 Pogo（−20）、真 Spikeweed 在 altitude>0 命中 Pogo −20（自身 300 未损）、真 Tall-nut 被 Pogo 撞（8000 未损）并 PogoBreak、磁力吸 bucket/pogo 状态与 items、体渲染 clip (`anim_shooting`→`anim_nonactive_idle2`→`anim_idle`, AutoAdvance off)。

测试最小更新（不是行为放宽）：已实现计数更新（components 36→38、zombies implemented17→18、plants31→32、shadows42→44、bodyReanim31→32、blink19→20、walking15→16）；dataOnly gate 示例 MAGNET_SHROOM/POGO→CABBAGE_PULT(P_33)/ZOMBIE_YETI(Z_20)；PUMPKIN 留下的 P_32 sleep 示例改 P_43；Pogo visualRoot/shadow 期望；ZombieCriticalDeath/Capability counts。

## 5. 未证 / 边界（如实）

- 在 W4 可玩范围内未发现未解项；三遍独立验证未做（待 lead）。
- GridItem ladder（W4 无 LADDER_ZOMBIE dataOnly 且无 grid item store）：实现了 host hook + 原版纯选择规则单测；未在真窗生成实物。
- 黄油（mButteredCounter）与 Player 相关原本就不在本项目 actor runtime 中，未新增；不影响 W4 允许表。
- [O] 1.0.0.1051 逐条反编译本轮未新增；以 [S] PvZ-Portable 源码与 EN 1.0.0.1051 静态表/资产(reanim/json/pak sha)交叉为证据等级口径。

## 6. 三遍独立验证结果

未做（本轮仅实现 + 制作自审）。待 lead 指派 fresh 只读审计：原版等价/机制/音频、视觉/坐标/宽屏、完整性/交互/数据/预览。