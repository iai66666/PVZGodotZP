# W4 独立验证 #11 — 原版等价 / 机制 / 音频派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（fresh 第十一轮，成员 `w4-review11-mechanism`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=cbb8f2415d8d602b436b4b0dcb0d0518c80538bf`（Round22：R10-M01/D1/V1、R10-M02、R10-P1）。开工 `git status --porcelain` 为空。
> 只读边界：本席未改 production/test、未 commit。主仓本席只新增本报告；期间的 `INDEPENDENT_REVIEW11_DATA_R141.md` 是另一席的未跟踪文件，本席未触碰。独立探针、隔离仓、日志只在 `D:/all/项目/DSH工作区/work/r11mech/`、`runs/r11mech_*`。
> 记号：`[S]`=`work/pvz_research/_src/PvZ-Portable/src`（GOTY 口径）；`[P]`=本席本轮 fresh 隔离 profile 真窗实跑。`[P]` 为 `--mute` 的 CueLog/节点状态，不是人耳/波形；未做新的反编译。

## 0. 结论（先给 lead）

**本轮 cbb8f24 指定修复：PASS。未发现新增 FAIL。**

| 项 | 本轮判定 | fresh 证据 |
| --- | --- | --- |
| R10-M01 / D1 / V1：Z_06 Newspaper 普通 MowDown 在 T 掉报头+眼镜、T+51 仅纸臂 override | **PASS（已关闭）** | 官方 R164 双窗 68/0；独立探针 A 全过：T `HeadDropped=True/ArmDropped=False`，新粒子=`ZombieHead.png`(g90/150..185/v3.3/dur180)+`Zombie_paper_glasses.png`(g90/150..170/v5/dur180)，0 臂；T+51 仅新增一个 `Zombie_paper_leftarm_lower.png`(g0/190..220/v3.4/spinAng-90/emitX30/dur60)，原头/眼镜计数仍 1/1 |
| R10-M01 同根 eating-RNG（上轮 UNVERIFIED） | **PASS（已关闭）** | 同一 live-host 起点 hash，Attacking 共6抽、Walking共4抽，差恰2；静态对应 `RollStopEatingForDeath` 的 PickRandomSpeed(1) + Rand(2)(1) |
| R10-M02：READY 后不回头重扫已跳过的 earlier headless；保留 later 的 TRIGGERED 合法多杀 | **PASS（已关闭）** | 官方 R164 Scene F 双窗；独立 D：snapshot 实测 `[early headless hp70, trigger healthy, later healthy]`，一次 Step→early 仍 Walking/alive/未squash，trig+later 都 squash、kills+2、`mower_splat×2`；下一 Step 才 squash early，kills+1 |
| R10-P1：R129 底边合法接触 | **PASS（已关闭，仅探针）** | seed=`1618033988` 双窗均 404/0；`Z_12#10 col3,row4` 800 bbox底599 `bottomHits=15`、1280 wide bbox底719 `bottomHits=17`，`rightHits=leftHits=topHits=0` |
| 旧关闭项回归（R9-V、R9-V2、R9-M01 原主症状等） | **PASS** | R164 双窗 68/0；R131 双窗 103/0；AudioRngR45 33/0；FoleyLiveProgressR50 20/0 |

**旧残余不计作本轮新 FAIL，但不能写成全量零缺口：** `W4_REVIEW10_NEWSPAPER_MOWER_R171.md` 的 Residuals 已自述，R10-M01 修复只覆盖 `Definition.Newspaper`。源 `Zombie.cpp:8635-8643` 还对 **BALLOON**、**POGO** 在普通 MowDown 的 T 调 `DropHead(0U)`；当前 `ActorInstance.BeginMowerSquash` 只在 Newspaper 分支置 `HeadDropped/HeadDropPending`（`ActorInstance.cs:1472-1477`），BALLOON(Z_17)/POGO(Z_19) 仍到 T+51 `CompleteMowerSquash` 才置掉头。尤其 Z_17 的 `mowerSquash.headParticle` 是通用 `particles/ZombieHead.png`(g0, angle190)，而其 `damageStates.headParticle` 是 `ZombieBalloonHead.png`(g90,angle150) + hat/propeller 两个 extras；这与源 8571-8576 的 Balloon 分支不一致。此为 **旧残余（cbb8f24 前即存在、上轮已披露、不在本轮修复声明内）**，本席仅静态判定，未为该两行另建本轮真窗夹具，不混入本轮 PASS/FAIL 数。若要按整产品 G2/G3 零缺口发布，应另开修复并复验；本报告只对 cbb8f24 的指定修复签 PASS。

## 1. 本轮 fresh 实跑

| 检查 | 结果 | 日志（相对 `D:/all/项目/DSH工作区/`） |
| --- | --- | --- |
| 基线 | HEAD `cbb8f2415d8d...`；开工主仓干净 | 本会话；`work/r11mech/` |
| Build | `dotnet build PVZGodotZP.sln -c Debug --nologo` → **exit0，0 warning，0 error** | `work/r11mech/build.log` |
| Core 全量 | **1869 passed / 0 failed / 0 skipped**，exit0 | `work/r11mech/core.log` |
| R164 burn/mower 800×600 | **68 PASS / 0 FAIL**，exit0；真窗 800×600 | `runs/r11mech_burn43/run.log` |
| R164 burn/mower 1280×720 -Wide | **68 PASS / 0 FAIL**，exit0；1280×720 wide | `runs/r11mech_burn169w/run.log` |
| R131 HitFxLayer 800×600 | **103 pass / 0 fail**，exit0 | `runs/r11mech_hit43/run.log` |
| R131 HitFxLayer 1280×720 -Wide | **103 pass / 0 fail**，exit0 | `runs/r11mech_hit169w/run.log` |
| AudioRngR45 | **33 checks / 0 failures**，exit0 | `runs/r11mech_audio/run.log` |
| FoleyLiveProgressR50 | **20 checks / 0 failures**，exit0 | `runs/r11mech_foley/run.log` |
| R129 pool preview seed1618033988 800×600 | **404 pass / 0 fail**，exit0 | `runs/r11mech_r129_43/run.log` |
| R129 pool preview seed1618033988 1280×720 -Wide | **404 pass / 0 fail**，exit0 | `runs/r11mech_r129_169w/run.log` |
| 独立 work-only `R11MechanismAuditProbe` 800×600 | **15 PASS / 0 FAIL**，exit0 | `runs/r11mech_probe43final/run.log` |
| 隔离探针仓 build | exit0，0 errors（既有 probe warnings） | `work/r11mech/probe-build-final.log` |

- 官方 R164/R131/Audio/Foley 用 `work/r142-chooser-rerun.ps1 -Locale en ... -NoBuild`，新 tag，独立隔离 APPDATA/LOCALAPPDATA/TEMP，locale=en，HD off，非全屏。R129 seed 需要参数，旧 r142 脚本无 `-Seed`，使用既有同配置的 `work/r5vis-runner.ps1 -Seed 1618033988`。
- 独立探针仓：`work/r11mech/repo` 为 work-only 副本，已用 `git archive HEAD` 覆盖 tracked 树（`ActorSimulation.cs` 与主仓 SHA-256 相同），只在副本新增 `src/Dev/R11MechanismAuditProbe.cs/.tscn`，再编译、真窗运行；从未改主仓 production/test。
- core.log：`Failed: 0, Passed: 1869, Skipped: 0, Total: 1869`。R164 官方日志在双窗均含新 R10 断言并 `SUMMARY ... pass=68 fail=0`。

## 2. [S] 原版对照 → 端口实现（R10-M01/D1/V1）

### 2.1 原版调用链 [S]

- `Zombie.cpp:8565-8652 Zombie::MowDown`：普通分支先 `DropShield(0U)` `8625`、`DropHelm(0U)` `8626`；`ZombieType::ZOMBIE_NEWSPAPER || ZOMBIE_BALLOON` 在 `8635-8638` 立即 `DropHead(0U)`；POGO 在 `8639-8643` 立即 `DropHead(0U)` 并清零 altitude；随后 `8645-8650` 添加 PLAY_ONCE_AND_HOLD 的 `LawnMoweredZombie`、置 `PHASE_ZOMBIE_MOWERED`；`8651 DropLoot()`。
- `Zombie.cpp:3514-3525,3549-3589`：`DropHead` 先 `mHasHead=false` + lost-head clip；若阶段 MOWERED 用 `PARTICLE_MOWERED_ZOMBIE_HEAD`，但 `3562-3564` 的 Newspaper override 改选 `PARTICLE_ZOMBIE_NEWSPAPER_HEAD`；`3586` AddParticle 即处理 main + glasses 第二 emitter；`:3698` `FOLEY_LIMBS_POP`（端口 cue `zombie_died`，`FoleyCueTable.cs:236` → `limbs_pop.ogg`）。
- `Zombie.cpp:9293-9301 UpdateMowered`：overlay loop 结束 T+51 调 `DropHead(0U); DropArm(0U); DieWithLoot()`；此时 `mHasHead` 已在 T=false，DropHead no-op，只剩一次 arm 粒子+`FOLEY_LIMBS_POP`。
- `Zombie.cpp:3820-3848 DropArm`：MOWERED 阶段选 `PARTICLE_MOWERED_ZOMBIE_ARM` 参数；Newspaper `3847-3848` 仅 `OverrideImage(IMAGE_REANIM_ZOMBIE_PAPER_LEFTARM_LOWER)`，未改其他发射参数。实际 image=`reanim/Zombie_paper_leftarm_lower.png`。
- `Zombie.cpp:6754-6814 StopEating -> StartWalkAnim(20)`：吃中被打断先 `PickRandomSpeed()` 一抽，再普通分支 `Rand(2)` 一抽；News 仍处于 READING（`7555-7575` DropShield 先 StopEating、之后才置 MADDENING），故用普通速度范围，随后被 mower overlay 接管。
- `LawnMower.cpp:208-236`：一次 `for (Zombie* aZombie : mBoard->mZombies)`；READY 时 `230` 仅 `hasHead` 可触发，之后状态变 TRIGGERED；同循环继续处理后续条目，绝不回头重扫已越过的 earlier。

### 2.2 端口实现对照

- `ActorInstance.cs:1456-1487 BeginMowerSquash`：`1472-1477` 对 `Definition.Newspaper != null && !HeadDropped` 置 `HeadDropped=true, HeadDropPending=true, HeadDropParticleRequested=true`（在 `Phase=Dying` 前）。`+51` 的 `CompleteMowerSquash` 仅在未掉时置 pending，所以 T 时已清的头使 T+51 只剩 arm。
- `ActorSimulation.cs:558-592`：`died && Mower && MowerSquash` 计算 `mowerSquashWillStart`；`572-576` 允许吃中停食的 `RollStopEatingForDeath` 在正进入 squash 时仍执行（之前 actor 非 Alive 会漏两抽）；`590` 保留可见 attached surprise，不错误抑制。
- `ActorSimulation.cs:627-651`：`BeginMowerSquash` 后立刻 `ConsumeHeadDropPending()` 报告 HeadDropped、播放 `DamageStates.SoundCue`；Pogo 仍走 `PogoBreak(false)`；最后 RequestZombieLoot+Report Died。`ActorSimulation.cs:681-692` 的通用 pending 消费不在本轮 Mower 分支之前抢先。
- `ActorDefinitions.cs:1311-1319 LimbParticleDefinition.WithImage`：MemberwiseClone 仅换 Image，保留全部 MOWERED 参数；`PlantZombieActors.cs:3182-3186` 用 clone 载贴图，使 `LimbParticleState.Definition.Image` 和实际 texture 都正确。
- `PlantZombieActors.cs:3072-3085 ApplyArmDrop`：`mowerDrop && Newspaper` 时仅把普通 `damageStates.ArmParticle.Image` 作为 override 传给 MOWERED `MowerSquash.ArmParticle`；非 Newspaper 通用臂不变。`3097-3121 ApplyHeadDrop`：`newspaperMowerDrop=mowerDrop && Newspaper` 走 `damageStates.HeadParticle` + `HeadParticleExtras`（extras 也 `tickDriven:mowerDrop`），不走通用 `MowerSquash.HeadParticle`；非 Newspaper 仍走原契约。
- `LevelRuntime.Mowers.cs:238-268`：只让 Idle/Running mower 参与；一次 `SnapshotActors()` 有序 foreach；Idle 时 `HeadDropped/MowerSquashStarted/!overlap` 跳过，找到后续触发者后 `StartMower + Chomp=25 + MowZombie + continue`，剩余条目按 Running/TRIGGERED 语义（MowerSquashStarted 跳过）；无二次从 0 重扫。`270-292` 仅 Running 才 RunTicks/移动/chomp 曲线。

## 3. [P] 独立真窗探针（新夹具，不是照抄官方断言）

探针 `work/r11mech/repo/src/Dev/R11MechanismAuditProbe.cs`，真窗 800×600、隔离 profile、`Engine.TimeScale=0` + 显式 `rt.Step`，打开真实 1-1 LevelScene/桥/runtime。最终 `r11mech_probe43final`：**15 PASS / 0 FAIL**。

### A. Fresh full-hp/full-shield Z_06 READY mower（A1-A6）

- T：`squash=True,ticks=0,phase=Dying,removed=False,hp0,shield0/0,killsDelta=1,surprises=1,HeadDropped=True,ArmDropped=False,headPending=False,armPending=False,HeadReq=True,ArmReq=False`。CueLog 增量严格出现顺序 **`[mower, mower_splat, newspaper_rip, zombie_died]`**，即源 `StartMower FOLEY_LAWNMOWER → MowZombie FOLEY_SPLAT → DropShield rip+surprise → DropHead limbs_pop`；`zombie_died` 恰 1。
- T 新粒子 3 个：`ZombieHead.png`(age1,g90,a150-185,v3.3,dur180,manualFalse) + `Zombie_paper_glasses.png`(age1,g90,a150-170,v5,dur180,manualFalse) + 破盾纸质 `Zombie_paper_paper3.png`(dur40)；**0 arm**。这同时排除了误用 `MowerSquash.HeadParticle`（generic g90? Z06 mower data g0/a190）与漏 glasses。
- T+50：`MowerSquashTicks=50,removed=False,ArmDropped=False,kills 仍+1`；主头/眼镜都有效，Age 1→51，节点仍 manualFalse；不再多播 `zombie_died`（Count 6→6 不变）。
- T+51：`removed=True,phase=Dead,ticks=51,kills 仍+1`；CueLog 仅增量 `[zombie_died]`；唯一新粒子 `reanim/Zombie_paper_leftarm_lower.png`(age1,g0,a190-220,v3.4,dur60,manualFalse)；通用 `particles/ZombieArm.png`=0；head g90 仍 1、glasses 仍 1、原两节点仍活，总 3。

### B. 已断头边界（B0-B3，补充上轮未覆盖）

- 先用普通无甲伤害 200（BypassShield）把满盾 Z_06 打成 `hp70,shield150/2,alive,HeadDropped=True,ArmDropped=False`，保留其已生成的头/眼镜节点，再进入 MowDown（READY 源会跳过无头，故用同 ApplyDamage MowDown 入口，不走 READY trigger）。
- 新 T：`squash=True,head=True,arm=False`，新节点只有破盾 `Zombie_paper_paper3.png`；`newHeads=0`；CueLog=`[newspaper_rip]`、**`zombie_died`=0**（未重复播 T 的 limbs-pop）。静态对应 `BeginMowerSquash` 的 `!HeadDropped` gate 与源 `DropHead` `mHasHead` no-op。
- T+50：无新 arm；T+51：只有 1 个 `Zombie_paper_leftarm_lower.png` g0 + 1 次 `zombie_died`，无补发头/眼镜。

### C. 吃中满盾 Z_06 的 StopEating 两抽（补充上轮静态 UNVERIFIED）

- 同一 fresh battle/live host，两次 spawn 同 seed、同一 RNG 起点 `F53472D0556E04D9`，`IsPreview=true` 仅关闭 host 的 DropLoot 请求（不参与 StopEating 逻辑），`AiEnabled=false`，直接调用同一 `ActorSimulation.ApplyDamage(z,1800,DamageKind.Mower,host)` 隔离该路径。
- Attacking 分支：after=`F53474D0556E083F`，用 pre-RNG clone 逐抽计数=**6**，squash=True，Speed=0.297，clip=`anim_walk`；Walking 分支：after=`F53476D0556E0BA5`，逐抽计数=**4**，squash=True。**eat-walk 恰 +2 抽**。`RollStopEatingForDeath` 静态正是 `PickRandomSpeed`（1抽）+`RollWalkAnimation Rand(2)`（1抽）；因此上轮 high-risk 的同根 RNG 缺口关闭。
- 说明：live runtime 本身还有 4 个与该条件分支无关的公共抽（单独 clone 2 抽与 after 不等的第一次尝试 EXPLAINED，不是产品 fail）；早期 `r11mech_probe43/43b/c/d/e` 是探针夹具调试（曾误把 READY 无头当可触发/把公共抽当 0），最终以 `r11mech_probe43final` 的 15/0 为准，未把调试失败计产品结论。

### D. 单有序遍历的更强三僵尸夹具（D0-D2）

- 1-1 row2 mower Idle，spawn 3 只健康 Z_01，读取实际 `SnapshotActors()` 顺序：`Z_01@0,Z_01@1,Z_01@2`；选 index0 普通伤害200→hp70/alive/HeadDropped=True/未 squash，index1、2 仍健康；fixture 断言 `[early headless hp70, trigger, later]` 且 mower Idle。
- Step 一次：`early: squash=False,alive=True,phase=Walking`；`trig: squash=True,phase=Dying`；`later: squash=True,phase=Dying`；`killsDelta=2`；CueDelta=`[mower, mower_splat, mower_splat]`。既证明 READY 跳过的 earlier 不回头，也证明同 tick 后续 healthy 仍按 TRIGGERED 分支合法多杀（没有把整遍循环误删）。
- 下一 Step：`early.squash=True,phase=Dying,kills=3/2`（+1）。

## 4. R10-P1 / R10-M02 官方实跑回执

- R10-P1 是**仅探针**修正（`src/Dev/R129PoolPreviewProbe.cs:218,240-244`）：`PreviewBoundaryAllowed` 现要求 `LeftHits/TopHits==0`，`RightHits` 只许最右合法列，`BottomHits` 只许最底合法行。源 `CutScene.cpp:130-180` PlaceAZombie baseY=`gridY*90+70`（odd col +30），合法 street row 含 gridY4、col3；`199-264 CanZombieGoInGridSpot` 只禁 `(4,0)` 与 pool `gridX==0`，无“脚不得到舞台底边”规则。故底边接触是合法裁剪，不是产品错位。
- `r11mech_r129_169w/run.log` 与 `r11mech_r129_43/run.log` 的 `Z_12#10` 行：800 `pixels=4275 bbox=(647,474)-(722,599) boundaryHits=15 rightHits=0 bottomHits=15 leftHits=0 topHits=0 col=3 row=4`；wide `pixels=6183 bbox=(1096,568)-(1189,719) boundaryHits=17 rightHits=0 bottomHits=17 leftHits=0 topHits=0 col=3 row=4`。双窗 SUMMARY 404/0。
- R10-M02 官方 R164 双窗 68/0；`r11mech_burn43` 关键行：`snapshotOrder early=0 late=1 early(alive=True,head=True,hp=70,squash=False,phase=Walking,removed=False) late(squash=True,phase=Dying,removed=False) kills=1/0 mower=Running`。fresh 跑通过；独立 D 另加 later 合法同 tick 多杀。

## 5. 旧项回归 / 边界

- R9-V 正常死亡清 attached surprise、R9-V2 lethal HitsShieldAndBody 零帧 surprise、R9-M01 51 tick squash 单 kills 均随 R164 官方 68/0 双窗回归；R10-M01 的 T 前状态/原头仍活等独立 A 断言也吻合。
- R131 HitFxLayer 103/0×2、AudioRngR45 33/0、FoleyLiveProgressR50 20/0 全过，没看到 RNG/Foley/cue 映射回归。News mower T 听觉顺序 `mower→mower_splat→newspaper_rip→zombie_died`，T+51 再 `zombie_died` 共 2 次 limbs_pop，符合 [S]；这是 CueLog 层而非人耳。
- 旧残余 O1 见 §0：Balloon/Pogo 普通 MowDown 的起始 DropHead 仍只有静态缺口，未被本轮断言覆盖，不改写为本轮 PASS。其它前轮未闭项（如 Digger aRenderOffset、normal-death 音时序、其他缺 mowerSquash 行、deferred non-mower effects）本席未重新计分，不能据此宣称全量已通过。

## 6. 方法与限制

1. 不只复述作者结论：逐行读 [S] `Zombie.cpp` 的 DropShield/StopEating、DropHead/DropArm、MowDown/UpdateMowered 与 `LawnMower.cpp` 单遍循环；对端口 diff `cbb8f24` 全部 5 个 production 改动 + R129 probe 逐项映射。
2. 官方探针双窗 fresh（R164、R131、R129 seeded）；加独立 work-only 真窗探针同时枚举场景树 LimbParticleNode、State.Definition 参数、TrackName、Age、ManualStep、CueLog 顺序与 before/after RNG clone。不是仅用作者探针的 `pass` 行。
3. `[P]` 是 `--mute` CueLog/节点状态，不是人耳/波形，也未做新的 1051 反汇编；源口径为本地 PvZ-Portable。独立探针仅 800×600（无另做 16:9 自定义夹具；双窗由官方 R164/R131/R129 覆盖）；未跑完整 50 关、全 60+ 探针或整局波次 E2E。
4. 仅新增本报告；主仓其它未跟踪文件为别的席产出。日志/探针为 work-only 证据，不作为发布物。

**证据根：** `D:/all/项目/DSH工作区/`。官方 fresh：`runs/r11mech_burn43`、`r11mech_burn169w`、`r11mech_hit43`、`r11mech_hit169w`、`r11mech_audio`、`r11mech_foley`、`r11mech_r129_43`、`r11mech_r129_169w`；独立：`runs/r11mech_probe43final/run.log`（15/0），`work/r11mech/probe-build-final.log`、`work/r11mech/repo/src/Dev/R11MechanismAuditProbe.cs`（work-only）、`work/r11mech/core.log`、`work/r11mech/build.log`。

**本席签署：cbb8f24 指定修复 PASS、无新增 FAIL；全量零缺口 NO（旧残余 O1/其它前轮残余未闭，不在本轮补丁范围）。**
