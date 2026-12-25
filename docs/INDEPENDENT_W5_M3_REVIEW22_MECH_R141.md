# W5-M3 第二十二轮独立验证 — 机制 / 音频（R141）

> 验证日期：2026-12-25。验证者：fresh w5-m3-review22-mech（只读机制/音频席，未参与W5-M3制作）。Timeline：tree=tree-e9fc03cd373e4dd5，task=w5-m3-review22。
> 项目 D:\all\项目\PVZGodotZP；审定 HEAD=bfa87cd44fa78bfa947647769c54821aeb4b93eb（bfa87cd）。相对代码基线5a9c6eb（R124）到HEAD仅新增review21三份docs，production/test/data未变；开工git status --short为空。本席未改production/test/data、未commit，仓内只新增本文件。
> 范围：只验5-3/5-2/5-1与R124近期改动，首通。W5 finished-adventure replay按WORLD5_SCOPE §8.11 deferred；磁力吸Z22 Ladder按§8.12 defer到W5-M4前，不阻断M3、未修、不声称已修，不计PASS/FAIL。未重扫4-1之前或第四大关旧全量。
> 原版对照：D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src（下称源）。证据根 D:\all\项目\DSH工作区；本轮work=work\w5-m3-review22-mech-r141。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第二十二轮机制/音频席（HEAD bfa87cd，首通范围）：新FAIL=1，W5-M3-R22-MECH-01（中，G2动画状态/冻结期旧clip）。请打回修复，本轮不能按机制PASS合并。**

| 新FAIL | 严重度/门 | 一句话 |
| --- | --- | --- |
| **W5-M3-R22-MECH-01** | 中（G2动画衔接；不改伤害/X/RNG） | **Z_22携梯搬运时先被黄油（或IceTrap）冻结，再在冻结期被500 Normal打空LADDER盾：R124组复位正确（hand/lower回NORMAL0、可见，梯盾轨隐藏），但Body继续播anim_ladderwalk，整个剩余冻结期（约400t）不切回原版anim_walk/anim_walk2；解冻后才变anim_walk。** 源Zombie::DetachShield在非吃分支无论冻结与否立即StartWalkAnim(0)，随后anim rate置0只是冻结住已切好的普通walk首帧。 |

- 这是**新的冻结×防具离场组合**，不是R124组复位失败，也不是前轮吃相重启（R120 EatRestartPending）重复。R124在黄油冻结、IceTrap、真实mower、满盾致死等路径的group结果均正确；但非吃相的冻结分支没有消费“盾离场立刻重选walk clip”，新真窗两窗均复现并给出状态/像素证据。
- **fresh主仓六跑全绿（本席自跑）**：R105 M3 125/0 ×2、R93 M2 142/0 ×2、R49 M1 144/0 ×2（battle digest 9C054AD5209480E2 len1068未变）；fresh solution build 0 warning/0 error；Core 1999 passed/0 failed/0 skipped；CoordinateGate/LevelIdGate PASS；git diff --check HEAD exit0。官方全绿不矛盾：125项未覆盖该冻结离场clip组合。
- **R124持梯修复复验仍成立**：官方双窗 :488/:492,:534/:538（800）及同号（1280）PASS；本席A4在黄油冻结破盾后，实际group0与独立SetShieldGroupTracks([ladder],[])基准0 diff，旧group2反事实差61px(800)/88px(1280)、alphaChanged=0；A5–A7显示10t后group仍0、解冻后不回跳。
- **音频未确认新FAIL**：本席独立补测官方未pin的开火音：真实KERNEL、BUTTER松开时各恰一条FOLEY_THROW（CueLog用等价别名shoot），命中只kernel_splat/butter；数据FireCues=[throw]加载正确。全部Godot跑均--mute，只证明cue/数据/时序，不作实声听感PASS。

| fresh主仓实跑（相对DSH工作区） | 结果 | 日志/SHA256 |
| --- | --- | --- |
| runs\w5m3r22mech_m3_800\run.log | **125 pass/0 fail**，exit0 | 136654B，3585CB698F5139708C4CD1239014F536EB79FD3A127ABA3BE23696235624E15A |
| runs\w5m3r22mech_m3_1280\run.log | **125/0**，exit0 | 136053B，5BACC89273CB9223D2DCDACC052CE881AB85571C3D088852168145A0ED69F624 |
| runs\w5m3r22mech_m2_800\run.log | **142/0**，exit0 | 635427B，58AF88FEA1B2F39E151214712F3204867A8A7E6A179652D8C89F12855B6BFFAF |
| runs\w5m3r22mech_m2_1280\run.log | **142/0**，exit0 | 636633B，7BC28429C5AD79A6383F02F9774DEBE49E45F904303341C6F472F5C8C8F553A8 |
| runs\w5m3r22mech_m1_800\run.log | **144/0**，exit0；digest 9C054AD5209480E2 len1068 | 428936B，161A271B9740A885AFFD8830AB17105D00553595FC473829215D588EAEB38814 |
| runs\w5m3r22mech_m1_1280\run.log | **144/0**，exit0；digest同 | 429276B，033E4E030A63EACA4634A1B917649070E4F536300CE883F97F9F3D7DC435563A |
| work\w5-m3-review22-mech-r141\core-full-tests.out | **1999/0/0**，exit0 | 334B，B70C8E7A20B0AF6350436D4ED4C3F83F901E57CBE119E2858A76365690EA312B |
| ...\coordinate-gate.out / ...\levelid-gate.out | PASS 205 files / PASS 185 files | 8DBEC905EE1A9E4B4E4148A561EBEA7942F9AF18B0DE1EA97AFE52043AB8A42F / 76579964643719C87F33821A6738B909D36AC0159D6234904D00A51D5F59D955 |
| ...\diffcheck.out | exit0，空文件 | 0B，E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855 |

编排 work\w5-m3-review22-mech-r141\run-official.ps1、run-checks.ps1。首个官方runner内fresh build 0 warning/0 error；其余五跑-NoBuild复用该Debug DLL。

## 1. 新FAIL详证 — W5-M3-R22-MECH-01

### 1.1 原版应然

- 源 Lawn\Zombie.cpp:8859-8877 Zombie::DetachShield的LADDER分支：先恢复NORMAL组，随后 **mZombiePhase = PHASE_ZOMBIE_NORMAL**；**if (mIsEating) PlayZombieReanim("anim_eat", ..., 20, 0); else StartWalkAnim(0);**。无 mButteredCounter/mIceTrapCounter 检查。盾被打空经DropShield同步调用它，非吃相时普通walk clip的切换是立即的。
- 源 Zombie.cpp:6754-6763,6777-6797 StartWalkAnim(0)：PickRandomSpeed()后用phase NORMAL的Rand(2)选anim_walk/anim_walk2，PlayZombieReanim(..., blend 0)。冻结只让后续 UpdateAnimSpeed 在 Zombie.cpp:6658-6661 对 IsImmobilizied() ApplyAnimRate(0)，即**停在刚选好的普通walk首帧**，不是保留旧anim_ladderwalk。
- 对照：吃相分支的 PlayZombieReanim("anim_eat", LOOP, 20, 0) 已由R120/R121 EatRestartPending处理并前轮PASS；本条是 **else StartWalkAnim(0) 非吃相分支**，同一DetachShield的并列分支。

### 1.2 项目实然（file:line）

1. 破盾逻辑 src\Actors\ActorInstance.cs:1051-1079 已把 LadderCarrying=false、LadderPlacing=false、WalkOverride=null、WalkHardCutPending=true、Phase=Walking；**只有EatingActive才置EatRestartPending（:1069-1077）**，非吃相仅 :1078 改Phase。src\Actors\ActorSimulation.cs:611-626 捕获破盾前状态，actor.ApplyDamage(...)后在 !wasEatingBeforeShieldDrop 调 WalkerComponent.StartWalkAnim(actor, host)。
2. 但 src\Actors\WalkerComponent.cs:987-1023 的 StartWalkAnim 只改 **state**（Speed/WalkAnimation/WalkFrame=0/WalkRateFps/WalkDeltaX），不直接改Godot ReanimPlayer的当前clip。
3. 可视化 src\Presentation\Actors\PlantZombieActors.cs:2201-2220：任何普通walk seek之前只消费 if (State.EatRestartPending && State.Phase == ActorPhase.Attacking) ConsumePendingEatRestart();（:2201-2202，吃相专用）。随后 if (State.IceTrapTicks>0 || State.ButteredCounter>0)（:2203）调HoldBodyForIceTrap()并 :2220 return;。HoldBodyForIceTrap（:2575-2579）只是 body.AutoAdvance=false，**没有依据已改的State.WalkAnimation重选clip**。故仍显示冻结前anim_ladderwalk，解冻走回普通walker分支才选新clip。
4. R124 group reset 在 src\Presentation\Actors\Actor.cs:291-298 于 ApplyVisualState()之后独立运行，ReanimPlayer.cs:929-937改组成功，所以“组已对，clip仍旧”。非吃相冻结重选不是R124组复位的反例，而是其邻近遗漏路径。

### 1.3 复现（仓外独立真窗，实跑）

- scratch从HEAD逐文件镜像到 work\w5-m3-review22-mech-r141\scratchproj（仅新增本席W5Review22M3MechProbe.cs/.tscn，assets_local为指向主仓junction，不改主仓/不写生产）。runner=work\r142-review22-m3mech-scratch.ps1。
- 全新5-3真实LevelScene/真pointer选六卡（SUNFLOWER、WALL_NUT、TALL_NUT、PUMPKIN、KERNEL_PULT、FLOWER_POT）→Battle；Engine.TimeScale=0，手动100Hz host Step，读前SyncVisualFrame。seed **2026122528**，真实 rt.SpawnZombieAtForTest("Z_22",330,0)（两窗同seed/坐标）。非headless；800可见800×600，1280-Wide可见1066×600。
- **A黄油冻结路径（真桥）**：
  1. 初始 shield=500、LadderCarrying=true、clip=anim_ladderwalk、groups ladder=1 hand=2 lower=2 upper=0、四轨visible。
  2. IActorCombatBridge.ApplyButterToActor(handle)返回true → ButteredCounter=400、Immobilized=true；shield仍500、clip仍anim_ladderwalk（800d run.log:225）。
  3. ApplyDamageToActor(handle,500,DamageKind.Normal)（返回bool只表body是否死，false正常）→ ShieldHealth=0/ShieldType=0/LadderCarrying=false/HP=500/ButteredCounter=400；groups已回 **hand=0 lower=0 upper=0、ladder=1隐藏、hand/lower可见**；但 Sprite.Body.CurrentAnimation.Name **仍是anim_ladderwalk**（两窗 run.log:226）。源此时应是anim_walk/anim_walk2普通首帧（已冻结不推进，但clip已换）。
  4. 跑真实host rt.Step() 10次：counter400→390，X330不动，groups仍0，clip仍旧（:231）。继续到counter0（共390t）：clip才变anim_walk，groups仍0；随后10步X329.775→327.53正常行走（:232）。故非永久卡死，而是**整个约400t冻结期错播持梯搬运clip/姿态**。
  5. **像素pin**：破盾冻结当帧截actual(group0)→临时停Actor._Process后只改运行期组：SetShieldGroupTracks([ladder_1],[])截独立源基准，SetShieldGroupTracks([ladder_1],[hand,lower])截旧group2反事实；恢复处理与Sync后group0不回跳。actual vs base0 **0px diff**；actual vs旧group2 **61px(800)/88px(1280)**、均alphaChanged=0。说明clip错不是组残留造成，R124组修本身正确；截图里仍可见黄油splat与持梯搬运姿态而无盾。
- **B IceTrap冻结（同类补证）**：新seed2026122529，Z_22携梯row1，置IceTrapTicks=400（与Ice-shroom命中后的同字段状态），再500 Normal：Immobilized=true、shield0/type0/carryfalse、groups hand0/lower0/ladder1隐藏可见正确，clip同样仍anim_ladderwalk（两窗 :437）。同一根因，不另计第二条。
- **可达性（5-3首通，不是探针专用）**：5-3 pool35含KERNEL_PULT（每次发射1/4黄油），allowed含Z_22；黄油命中设置400t冻结，是真正的 LevelRuntime.Update.cs:508 → ApplyButterToActor入口。真实对局中黄油命中携梯Z_22后，在400t内其他普通伤害把剩余500盾打空，就进入本状态；Ice-shroom也在5-3池。无需同tick两发。为隔离时序直接用公开bridge方法，未直接改ReanimPlayer或私有展示字段制造故障。

### 1.4 影响/修复方向（只读，未改）

- **影响**：盾已离场、手已回NORMAL层，但角色仍按anim_ladderwalk的搬运姿势/逐帧形态播放约400t，视觉上像还随身携梯；解冻后才突然切普通walk。属G2明确的“状态被打断/拔防具/冻结后不得残留旧clip/旧pose”，中等级；无伤害、速度、RNG或X差异，不夸成玩法级高。
- **供制作的最小方向**：在非吃相LADDER破盾状态加“普通walk立即重启”pending（R120吃相EatRestartPending先例），在 PlantZombieActors.ApplyVisualStateCore 的 **frozen早退之前**消费：用已由StartWalkAnim(0)选出的普通WalkAnimation/frame0/WalkHardCutPending做一次body seek，然后仍保持AutoAdvance=false与正确冻结blend单减；不得再调一次simulation StartWalkAnim（否则重复抽PickRandomSpeed+Rand2），也不得让body在冻结期自动推进。清pending覆盖中断/下一状态；补黄油与IceTrap双窗状态/像素断言后重交三席。

## 2. R124独立复核（主体正确，缺陷是相邻冻结clip）

- 源 Zombie.cpp:8833-8844 AttachShield：prefix Zombie_outerarm→OVER_SHIELD、Zombie_ladder_1→SHIELD；DetachShield 8859-8867默认分支把Zombie_outerarm前缀→NORMAL。项目 actors.json Z_22 armorAppearance.shield的shield/over集合、ReanimPlayer.ResetShieldRenderGroupPrefixToNormal大小写不敏感前缀，以及 Actor.SyncVisualFrame Ladder-only+ShieldHealth<=0门，与源一致。
- **官方fresh双窗**：800 run.log:488（真实放梯后clip=anim_walk, groups ladder1/hand0/lower0/upper0）与 :534（吃中破盾clip=anim_eat同groups）；:492 place像素 actual vs sourceNormal=0，oldgroup2=68px；:538 break像素 actual vs sourceNormal=0，oldgroup2=87px；1280同号值98px/124px。均PASS。
- **新角度的其他离场路径**：
  - 黄油冻结、先冻结后破盾：组复位仍正确（§1）；旧clip是唯一失败；再Sync/10 host ticks group不回跳。
  - **真实mower**从满盾携梯开始（seed2026122530，ApplyDamageToActor(handle,1800,DamageKind.Mower)）：MowerSquashStarted=true、shield0/type0，hand/lower/upper回NORMAL0，Zombie_ladder_1仍group1（R124只复位outerarm，未错清盾轨）；R124成立于mower路径（两窗C1 PASS）。
  - **满盾普通致死**（seed2026122531，1,000,000 Normal）：HP0、shield0，hand/lower/upper NORMAL0，死亡肢体轨隐藏（D1 PASS）；说明DropShield-at-death也不是漏网。
  - chilled inline additive（Review21重点）未在本席重写；本席复验butter/IceTrap/mower/death新路径，不引用上轮作为本轮实跑。

## 3. 音频面（独立补测；无新FAIL）

- ActorCatalog.LoadEmbedded的KERNEL、BUTTER FireCues均实际反序列化为[throw]（D2）；真实5-3 Kernel-pult种在预置花盆(0,4) atop pot，Z_01放row4 x700，boost HP保活，逐步读rt.Audio.CueLog和新ProjectileRequests：KERNEL launch step273、BUTTER launch step568，两步都恰[shoot]；命中step387=[kernel_splat]、step682=[butter]，松开步外无重复throw。
- [shoot]不是fallback假绿：LevelRuntime.Host.cs:90-96明确把component原型cue "throw"→"shoot"（"snow_pea"类似），FoleyCueTable.cs:202,205的shoot/throw两个键都用同一个Throw Foley类型（FOLEY_THROW，候选throw.ogg,throw.ogg,throw.ogg,throw2.ogg，pitchRange=10），实际CueLog记的是重命名后的验收别名。首版探针误按字面期待throw报红，已只改仓外探针期待为等价alias后两窗K2 PASS；不是产品FAIL。
- fresh官方M3双窗仍PASS：:255 KERNEL实际命中只有kernel_splat、BUTTER只有butter；:485真实放梯完成newCues=[ladder_zombie]恰一次direct sample。未作实声听感；音乐/音量限流/全流程长跑不属本席本轮新增证据，不冒称PASS。

## 4. 证据索引/独立探针哈希/边界

- 独立真窗800×600：work\w5-m3-review22-mech-r141\runs\w5r22m3_800d\run.log，221330B，SHA256 E3551768332C26727B53D9DDDA6E94CEA8C1BD45BB10334EF067FADDADEDE8FD；SUMMARY tag=w5r22m3_800d pass=31 fail=2（两条失败=A3/B1同一根因；run.log:226,232,437,1071）。
- 独立真窗1280×720-Wide：...\runs\w5r22m3_1280d\run.log，220536B，SHA256 785D6E75586D32E508F867E99FE1A8B1DC594F50E8EF6BC0EAF53011D8647057；pass=31 fail=2；同号行 :226,232,437,1071，两窗逐项同值。
- 800d失败当帧截图 ...\runs\w5r22m3_800d\w5r22m3_800d_A_butter_break_actual_group0.png（609337B，SHA256 5FDE59C3BFBA5A21E4374B32C2C85F4D882308D0A503938681421D99A70579D9）；1280d同tag图（1126790B，SHA256 693B7C99BD8DC2248271200779B399936D85DBA0C6D4D78308E15C389594C8D6）。800同目录A_butter_break_independent_base0.png/A_butter_break_old_overgroup2.png为0 diff/旧组反事实对照。
- 探针源码（仓外）：work\w5-m3-review22-mech-r141\scratchproj\src\Dev\W5Review22M3MechProbe.cs；runner work\r142-review22-m3mech-scratch.ps1。初版w5r22m3_800a的K2是探针期待错误，已记录，最终采信800d/1280d。
- 官方日志关键行（800）：runs\w5m3r22mech_m3_800\run.log:255,485,488,492,534,538,704,712,719,730；1280同号。M2/M1全绿见§0；M1两窗digest相同。官方runner=work\r142-chooser-rerun.ps1、M2用work\r142-chooser-rerun-r13data.ps1。
- **已读**：docs/FIDELITY_GATES.md全文；docs/WORLD5_SCOPE.md §0/§2/§8（含§8.11/§8.12）与相关首通表；docs/USER_BUG_LEDGER_W1_W3.md §B（动画/冻结/旧clip）+§6 V0–V9；W5_M3_R105..R124逐轮原文的标题/修法/结论（R124重点全文、R120/R121吃相/冻结链重点）；INDEPENDENT_W5_M3_REVIEW1..21_{MECH,DATA,VISUAL}_R141轮次标题/结论/FAIL摘要（R20/R21 MECH全文）。**仓内及常用work未找到题述合并文件 docs/W5_M3_R105-R124.md，本席读逐轮原文，不伪称读过合并文件。**
- **未做/不冒称PASS**：未跑validate-data/selftest/save-golden/capability check（其他席覆盖）；未实声听感、未HD/全屏第三窗；未自然打完整20波或奖励存档；未重扫旧全量。全部仓外scratch操作不写production/test/data；主仓落盘前只出现并行DATA席未跟踪report（非本席改动）。

## 5. 最终判定

**FAIL — W5-M3第二十二轮机制/音频席（HEAD bfa87cd，首通范围）：新FAIL=1（W5-M3-R22-MECH-01，中，G2）。** R124 group复位在黄油冻结/IceTrap/mower/满盾死亡新路径上正确；但非吃相LADDER破盾在冻结早退里未立即呈递普通walk clip，导致约400t错播旧anim_ladderwalk，源是StartWalkAnim(0)立即切anim_walk/anim_walk2。请打回修复并重跑三席独立验证；本轮不能发布。
