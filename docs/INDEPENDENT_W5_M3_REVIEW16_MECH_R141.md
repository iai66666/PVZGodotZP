# W5-M3 第十六轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh w5-m3-review16-mech（只读机制 / 音频席；未参与 W5-M3 制作）。Timeline：tree=tree-e9fc03cd373e4dd5，task=w5-m3-review16。
> 项目：D:\all\项目\PVZGodotZP；**审定代码 HEAD=f013108f1d2cbbc146c48914bb45634bf1f16a6a（f013108，R120 第十五轮唯一 FAIL 全修）**。开工 git status --porcelain 为空；本席未改 production/test/data、未 commit，仓内只新增本文件。
> 范围：只验 **5-3 / 5-2 / 5-1 与 R120（及 R119 近期）改动**；**首通**范围。W5 finished-adventure replay 按 WORLD5_SCOPE §8#11 明确 deferred；磁力吸 Z22 Ladder 按 §8#12 defer 到 W5-M4 前、不阻断 M3、不计 PASS/FAIL、不声称已修。未重扫 4-1 之前与第四大关旧全量。
> 原版：D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src（下称「源」，行号基于该快照）。证据根：D:\all\项目\DSH工作区（未写全路径的相对此根）。本轮 scratch=work\w5-m3-review16-mech-r141。
> 已读：docs/FIDELITY_GATES.md 全文；docs/WORLD5_SCOPE.md §0/§2/§8（§8.11/§8.12）；docs/W5_M3_R119.md、W5_M3_R120.md 全文，R105..R118 标题/更正摘要；INDEPENDENT_W5_M3_REVIEW15_{DATA,MECH}_R141.md 全文；REVIEW1..14 结论摘要；W5_M2_REVIEW15..17 结论。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第十六轮 机制 / 音频席（HEAD f013108，首通范围）：新 FAIL = 1，W5-M3-R16-MECH-01（低–中；G2：R120 新增的 EatRestartPending 在「餐被打断」后残留，使下一餐 StartEating 切换 tick 被同一次 Apply 额外 Step 一次，blend A0=19 而非 20，提前 1 tick 归零）。**

- **R120 目标修（R15-DATA-01：Z22 携梯吃非梯植物，同 tick 破盾→BUTTER 冻结）经源码对账与 fresh 真窗复验成立**：官方 R105 M3 800×600 / 1280×720-Wide 各 **104/0**（含 R120 新 pin 全 PASS）；independent scratch 新 seed 2026121611 / 2026121612 复现同一时序：破盾后 pending=true、EatAnimTime=0、carry=false、Attacking/EatingActive/speed 不变；同 tick ApplyButterToActor 立即 Sync 后 **clip=anim_eat、cursor=0、blend=20 active、AutoAdvance=false、counter=400**，重复 Sync 仍 20；冻结 k1=19,k2=18,k18=2,k19=1,k20=0,k30=0,k399=0；k400 解冻 blend=0/counter=0 仍 anim_eat；k409=0；冻结期逐 tick anim_eat/cursor0/time0/counter=400−k、无 bad。旧 FAIL seed 2026121510 复跑也 PASS（staleClipTicks=0）。无黄油路径下一 Tick 正常消费 pending：anim_eat、EatAnimTime=.015、cursor=.345（24f × .015）、blend=19，随后 18..0。
- **新 FAIL（独立新角度，非 R119/R120 目标本身回归）**：破盾命中发生在该 tick 的 Zombie Tick→Sync 之后（LevelRuntime.Update.cs:61 UpdateProjectiles 在 Bridge.Tick 之后），pending 只能在下一次 Sync 消费；若下一次 Sync 之前整格可吃植物已不在（同 tick 别的弹/铲子/另一僵尸；或僵尸本 tick 自己的最后一口咬死当前最后可吃物），则下个 tick 的 Walker 先 StopEating→Phase=Walking（WalkerComponent.cs:354-400），ApplyVisualStateCore 的消费条件 State.Phase==ActorPhase.Attacking（PlantZombieActors.cs:2201-2202）不再成立 → pending 残留（control 已 false / leak 仍 true）。之后僵尸走到下一格植物开始新的一餐，A0 时先 ConsumePendingEatRestart 强行 StartBlend(20)/_lastEatNormalized=0，又继续进入 Attacking 分支 SeekEatFrame(State.EatAnimTime=.015, anim_eat)（同 clip → switched=false，wrapped≠0 → StepBodyBlendTickMarked）→ **同一次 Apply 内 20→19**；于是 A0=19、A1=18…A18=1、A19=0；正常新餐应为 A0=20、A1=19…A19=1、A20=0。**800×600 真窗同 seed 2026121614 的 A/B 逐值复现（control 20 vs leak 19）**，见 §3。
- fresh 官方六跑全绿：R105 M3 双窗各 **104/0**；R93 M2 双窗各 **136/0**（r13data 夹具，同前轮）；R49 M1 双窗各 **144/0**；Core **1997 passed / 0 failed / 0 skipped**；build 0 errors（255 warnings）；CoordinateGate / LevelIdGate PASS（205 /185 files）；git diff --check HEAD exit0。
- **音频面**：R120 production diff 只改 ActorInstance.cs / ActorSprite.cs / PlantZombieActors.cs，无任何 Audio / PlaySfx / PlayFoley / PlaySample / Cue / Rng / Random 调用变化，无 data/assets 改动；fresh M3 104/0 中 R108 KERNEL/BUTTER 命中与目标less落地 cue、R106 SOUND_LADDER_ZOMBIE 恰一次 ladder_zombie.ogg 仍 PASS。本轮无新音频 FAIL。全部 Godot 实跑 --mute，未作实声听感 PASS。
- 无新 FAIL 的其它检查：R119 wrapper/stamp 的 R117/R118/R119 官方 pins 在 fresh 104/0 中全绿；R120 无黄油路径与新角度一致。deferred 项未计 PASS/FAIL。

## 1. R120 目标修 — 源/项目对账与复验

### 1.1 源应然
- 源 Zombie.cpp:8846-8886 DetachShield 的 LADDER eating 分支（:8869-8873）：mZombiePhase=PHASE_ZOMBIE_NORMAL；if (mIsEating) PlayZombieReanim("anim_eat", REANIM_LOOP, 20, 0.0f)；否则 StartWalkAnim(0)。PlayZombieReanim → Reanimation::PlayReanim 的 blend20 → StartBlend(20)（每条 track blendCounter=20），SetFramesForLayer 把 mAnimTime=0、mLastFrameTime=-1。故命中后、下一次 UpdateReanim 前源 body 已是 anim_eat frame0 cursor0 blend20，冻结只是 rate0，blend 每 100Hz tick 照常 19→…。
- 源 Reanimator.cpp:505-509：mBlendCounter>0 无条件 --（rate0/clip 无关）；Zombie.cpp:4400/5389：Immobilized 仍 UpdateReanim。一次 100Hz Update 只扣一次。
- Board/UpdateGame 顺序：zombie Update（含 UpdateReanim）在该 tick 先跑；projectile 命中在后。故同 tick 破盾→BUTTER 时，项目必须在命中后立即 Sync 就给出 anim_eat/cursor0/blend20（R15-DATA-01 的病）；R120 正是补此。

### 1.2 项目实然（HEAD f013108）
- src/Actors/ActorInstance.cs:226-230 新增 public bool EatRestartPending；:665 spawn/reset 置 false；:1051-1080 shieldDepleted 且 Definition.Ladder 分支：EatingActive 时 :1074-1075 EatAnimTime=0/EatAnimLastTime=-1，:1076 EatRestartPending=true；不吃时 Phase=Walking（原行为）。全程没有其它置 false 的地方（全仓 grep 仅 :665 与 ConsumePendingEatRestart）。
- src/Presentation/Actors/PlantZombieActors.cs:2196-2202：在 frozen 判断（:2203）之前，if (State.EatRestartPending && State.Phase == ActorPhase.Attacking) ConsumePendingEatRestart()。:2565-2574 helper：清 flag，按 Attacking 同式 eatScale=WalkerComponent.EatAnimationRateScale(ChilledTicks>0)、eatSpeed=EatAnimationRateHz/bodyFps，Sprite.SeekEatFrame(0f, eatSpeed, null, forceRestart:true)。
- src/Presentation/Actors/ActorSprite.cs:1120-1139 SeekEatFrame：switched = forceRestart || clip differs；switched → Body.StartBlend(20)；:1135-1136 仅 !switched 且 normalized 变化才 StepBodyBlendTickMarked()；:1137 _lastEatNormalized=wrapped（强制重启也写 0）。
- 时序：LevelRuntime.Advance.cs:46 Step → :110 Bridge.Tick（plant-first，Actor.Tick=Step→Sync，Actor.cs:732-738）→ LevelRuntime.Update.cs:61 UpdateProjectiles。桥 ApplyDamageToActor（ActorSceneBridge.cs:1707-1722）只 ApplyDamage 不 Sync；ApplyButterToActor（:1844-1853）在 ApplyButter 后立刻 actor.SyncVisualFrame()。
- **官方 104/0 复核**：R120 pin（M3 800 run.log:685-687 PASS；1280 同）与 scratch 新 seed 的实测均在 §2/§3。同 tick 破盾→黄油：tick T 早先正常吃 Seek 已写 _lastBodyBlendHostTick=T（R119 wrapper）；frozen 分支（:2215）见 Host.Tick==guard 不再 Step → 立即保持 20；T+1 起 guard 变化每 tick Step 一次 19→…→0。修复成立。
- **无黄油路径**：T+1 的 Sync 先 Consume（StartBlend20，_lastEatNormalized=0），再进入 case Attacking（:2335）SeekEatFrame(EatAnimTime=.015)（anim_eat 24f、EatAnimationRateFps 36 → .015/tick；Z_01 才是 40f/.009）→ 非切换、wrapped≠0 → 一次 Step → 19，随后每 tick −1；与源 T（DetachShield 后无 UpdateReanim）→T+1（UpdateReanim 后 blend19/time .015）一致。实测见 §3 B。

## 2. 本轮主仓 fresh 实跑（自跑，不是引用并行席）

工作根 D:\all\项目\DSH工作区；本轮 runner 副本 work/w5-m3-review16-mech-r141/run-official.ps1 调用现成 work/r142-chooser-rerun.ps1（M3/M1，-Locale en）与 work/r142-chooser-rerun-r13data.ps1（M2，同前轮夹具，不带 --locale/--lang 两参数）。全部 exit0 timedOut=False；日志 runs/<tag>/run.log。

| 项 | Tag（800 / 1280-Wide） | 结果 | run.log 大小 / SHA256 |
| --- | --- | --- | --- |
| R105 M3 | w5m3r16mech_m3_800 / w5m3r16mech_m3_1280 | **104/0** / **104/0** | 129364 / BAC527AEBE3789CA48C9D9565273EC6A18361F9A3A7873AEFE9AEABB5917B305；129014 / E2E59C8A2AEF6DBFE12601EC21A5B2B44AB7B0BC4D6EC95CB1A9939A193B466F |
| R93 M2 | w5m3r16mech_m2_800 / w5m3r16mech_m2_1280 | **136/0** / **136/0** | 599295 / 81E687A626F180785A8050419DFEBF7B3D4CFEA91F70B306189E257B604DBADD；599568 / EF7F1B4100163389DB20BF9CB9D0DF2235F21D284B10F9681AE00E42BFAB8165 |
| R49 M1 | w5m3r16mech_m1_800 / w5m3r16mech_m1_1280 | **144/0** / **144/0** | 428936 / FE796E5F16D3BEA50470CA6EDFED7E7449547D6CA04C42FED9A21A547C0F3108；429276 / 7E1950BF862C7EE5235F3DFC607ECA8A58A38E1FD38730002C6EFA61934145F3 |
| Core 全量 | work/w5-m3-review16-mech-r141/core-full-tests.out | **1997 passed / 0 failed / 0 skipped**，exit0 | 334 B |
| build（M3 800 run 内） | runs/w5m3r16mech_m3_800/build.log | exit0，**0 errors / 255 warnings**，15.27 s | 86 B |
| 静态门禁 | work/w5-m3-review16-mech-r141/{coordinategate,levelidgate,diffcheck}.out | CoordinateGate PASS 205 files；LevelIdGate PASS 185 files；diff-check 空 exit0 | — |

- M3 800 的 R120 行（:685-687）：pass=104 fail=0；R120 pin 逐项 PASS（preClip=anim_laddereat/preCursor≈11.38/blend0 → hit pending → butter 立即 anim_eat cursor0 blend20/True AutoAdvance=false counter=400；k 序列 19..1,0；k400/k409=0；冻结 399t 无 bad；thaw 仍 anim_eat）。1280-Wide 同值（宽=1）。
- M2 日志 LOCALE requested=en resolved=en、pool/CN profile 段按 r13data 夹具跑（前轮同法）；无 locale 注入导致的 133/3 假 FAIL。
- M1 两窗 R49 SUMMARY pass=144 fail=0（battle digest 未变，与 R120 报告同）。

## 3. 独立新角度真窗（仓外 scratch，自建自跑）

- 仓外 work/w5-m3-review16-mech-r141/scratchproj：拷 review15 DATA scratch（仅 src 副本 47 MB + .editorconfig/project.godot/PVZGodotZP.csproj 等；.godot、assets_local 为 junction 复用既有导入缓存），把 4 个 R120 源码文件（ActorInstance.cs / ActorSprite.cs / PlantZombieActors.cs / R105W5M3Probe.cs）同步为 HEAD f013108 版本；逐文件 SHA 与主仓一致（仅新增 scratch probe）。scratch build exit0，174 warnings / 0 errors，20.78 s。
- scratch probe：scratchproj/src/Dev/W5Review16MechProbe.cs/.tscn（由 review15 DATA probe 复制改名 R16M 前缀；真实 LevelScene 5-3、真 chooser 6 卡、真种 SUNFLOWER 于预置 FLOWER_POT、真 SpawnZombieAtForTest("Z_22",330,0)、真 rt.Step()、真 IActorCombatBridge.ApplyButterToActor/ApplyDamageToActor；800×600，非 headless）。runner：work/w5-m3-review16-mech-r141/run-scratch.ps1。
- 最终 scratch 日志 work/w5-m3-review16-mech-r141/runs/w5m3r16mech_indep3_800/run.log（376759 B，SHA256 CA7F5BE207549FAD1B1CDB917BC3C01FB3EBC5A44919EE84BBFCB701244FA4BE）：**pass=71 fail=3**，其中 2 条为本席探针自身 replant 检查的夹具断言误用（见 §3.4，不属产品），**产品 FAIL 唯一 = R16StaleLeak 的 SOURCE ORACLE 一条**。

### 3.1 R120 目标修（新 seed/新真窗）
- R16ShieldBreakLegacySeed（旧 FAIL seed 2026121510）：破盾前 anim_laddereat/cursor 11.729994/eat .50999975/blend0；ApplyDamage500 → hitDied=False、pending=true、shield0/carryfalse/eatingtrue/eatTime0/phase Attacking；同 tick ApplyButterToActor → true，**postClip=anim_eat、postCursor=0、postBlend=20/True、counter=400**；30 tick 后 staleClipTicks=0、after30Clip=anim_eat、after30Cursor=0、after30Blend=0、counter=370。PASS。
- R16ShieldBreakButterFreshA（新 seed 2026121611）：pre cursor 11.3849945/eat .49499977；hit pending=true、speed .79955757 不变/anim anim_ladderwalk 不变；butter 立即 **anim_eat cursor0 blend20/True AutoAdvance=false counter400**；extra Sync×2 仍 20；k1=19,k2=18,k18=2,k19=1,k20=0,k30=0,k399=0,k400=0,k409=0；frozenBad=False；k400 eat .14999999/counter0/eatingtrue/phase Attacking/clip anim_eat。PASS（逐项断言 2 条 PASS）。
- R16ShieldBreakButterFreshB（新 seed 2026121612）：同值同序列（pre cursor 12.074994/eat .52499974，speed .8063141），PASS。
- R16FreshA0 / R16FreshA1（Z_01 新 seed 2026121601/1602，R119 回归）：A0 切换 tick pre=20 → 冻结同 tick post=19、k1=18…k19=0、k399=0、k400=0、k409=0；A1 pre=19 → post=19、k1=18…k18=1、k19=0、k399=0、k400=0、k409=0、clockBad/counterBad=False。PASS（R119 统一 mark 未回归）。

### 3.2 无黄油路径（source-consistent）
- R16ShieldBreakNoButter（seed 2026121613）：破盾后 pending=true；下一正常 Step/Tick→Sync 后 pendingAfter=False、clip=anim_eat、blend=19/True、EatAnimTime=.015、cursor=.345、frames=24、eating=True、phase Attacking、counter0。之后 seq（k2..k24）=18,17,…,1,0,0,…；eat 每 tick +.015（24 tick 后 .3599999）。PASS（正常，无回归）。

### 3.3 新 FAIL — W5-M3-R16-MECH-01：EatRestartPending 在餐被打断后残留 → 下一餐 A0 blend 19（应 20）

**复现（800×600 真窗，seed 2026121614，同一场景 A/B，唯一差异是 control 在破盾后立刻 Sync 消费了 pending）**

1. Z_22 携 LADDER 盾 500 吃 SUNFLOWER（非梯目标）至稳态：EatingActive/Attacking/LadderCarrying/ShieldHealth=500/clip=anim_laddereat/blend0/eat .52499974。
2. 破盾同 tick（桥 ApplyDamageToActor(handle,500,Normal)，不 Sync）：pending=true、EatAnimTime=0、carry=false、Attacking/EatingActive、speed/anim 不变。
3. 同 tick 把该格整叠可吃植物清掉：P_34 花盆@200 + P_02 向日葵@200 都 ApplyDamage 1e6 Normal → killed=2、targetAfterKill=False。等价于：这一 tick 破盾后、僵尸下一次 Tick 前，本格最后的可食物被别的伤害/铲子/另一僵尸拿走；或僵尸自己这一 tick 的最后一口咬死了最后可吃的花盆/向日葵（自己咬死不经过桥，效果相同：pending 已置、下个 Tick StopEating）。
4. 下一 rt.Step()（T+1，Bridge.Tick）：Z22 的 Walker 在 Attacking 分支 TryGetPlantTarget=false → StopEating（WalkerComponent.cs:354-400）→ Phase=Walking、EatingActive=false、clip=anim_walk blend19、x=240.49905。
   - control（破盾后我们插了一次 Sync，相当于这一餐继续时任何一帧普通 Sync）：pendingAfterHit=true → pendingBeforeKill=false → StopEating 后 **pendingAfterStop=False**。
   - leak（真实游戏里 T 的 Sync 已在命中前发生，之后不再有 Sync）：pendingAfterHit=true → pendingBeforeKill=true → StopEating 后 **pendingAfterStop=True（残留）**。
5. 僵尸继续向左走，g=494 步后到下一格植物（P_34 等）重新进入 Attacking（首次 Attacking tick：EatingActive=false、EatAnimTime=.015、cursor=.345、clip=anim_eat）：
   - **control**（run.log:1520-1521）：STALEA0 **A0 blend=20/True**、cursor .345、eat .015；seq = **20,19,18,…,2,1,0,0,0**（A19=1,A20=0）。CONTROL 断言 PASS。
   - **leak**（run.log:1741-1743）：STALEA0 **A0 blend=19/True**、cursor .345、eat .015、pendingA0=False；seq = **19,18,17,…,2,1,0,0,0,0**（A18=1,A19=0）。SOURCE ORACLE 断言 **FAIL**。
- 两种运行的仿真/RNG/位置/时钟逐值相同（同 seed、同 x=240.49905、同 eat .015、同 cursor .345，仅 body 的 blendCounter 差 1）。说明差异唯一来自残留的 pending 在下一餐 A0 的同一 Apply 内：Consume 的强制 StartBlend(20) 已把 clip 变为 anim_eat、_lastEatNormalized=0；随后 Attacking 分支 SeekEatFrame(.015) 同 clip → switched=false、wrapped≠0 → 调用 StepBodyBlendTickMarked → 20→19，且 wrapper 写 _lastBodyBlendHostTick=Host.Tick。正常新餐（control）是 clip 从 anim_walk→anim_eat 的切换 tick，switched=true → StartBlend(20) 后不 Step → A0=20。

**根因（静态定位）**
- 唯一清 flag 的地方是 PlantZombieActors.cs:2565-2574 ConsumePendingEatRestart，调用条件 PlantZombieActors.cs:2201-2202 要求 Phase==Attacking。StopEating（WalkerComponent.cs:382-399）只清 EatingActive/EatAnimTime/EatAnimLastTime/Phase，**不清 EatRestartPending**；ActorInstance.cs 只有 :665（spawn Init 置 false）与 :1076（置 true）。所以只要 EatingActive 变 false 的那个 tick 之前 flag 未被 Attacking 的 Sync 消费，flag 就会一直留到下一次 Phase==Attacking 的 Sync。
- 下一餐 A0 的额外 Step 在 ActorSprite.cs:1125/1127/1135-1136（forceRestart 的 switched 分支不 Step，但同一次 Apply 的第二次 SeekEatFrame 从 anim_eat 同 clip 进入 !switched 且 normalized .015≠0 → Step）。

**可达性 / 影响 / 分级**
- 5-3 首通可达：5-3 allowed 有 Z_22（携 LADDER 盾 500 吃非梯 SUNFLOWER 是常态，R105/R106/R15 已真窗）；花盆 P_34 是 SUNFLOWER 下面的可吃物，僵尸会先吃向日葵再吃花盆（本席 STALEDBG 实测 TryGetPlantTarget 从 P_02 转 P_34）。触发窗口：破盾命中（projectile phase，T）到 T+1 的 zombie Tick→Sync 前，需要本格可吃叠层全部消失——可由玩家铲子/另一发投弹/另一僵尸吃光/僵尸自己 T+1 前的最后一口咬掉最后一层（咬每 4 tick）造成；T 命中落在最后一次咬的同 tick 概率量级约 1/4。不是 deferred、不是 replay、不是磁力。
- 影响：仅下一餐 A0 的 body blend 从 20 变 19（及以后每 tick 仍依次 −1，故 blend 提前 1 tick 到 0）；clip/cursor/EatAnimTime/Phase/speed/伤害/RNG 全对；flag 消费后清掉，只影响一餐。属 G2「状态被打断（…拔防具…）不得残留旧 clip/旧 blend/旧 cursor」的同族状态残留；一 tick 的动画混合偏差仍按 FIDELITY_GATES §4「发现任何一处→打回修复」。定低–中（G2）。
- 修复方向（本席未改代码）：在 StopEating（WalkerComponent.cs:382-399）以及所有让 EatingActive 变 false / Phase 离开 Attacking 的打断路径（BeginDeath/ApplyBurn/DropShield/StartWalkAnim 等）清 EatRestartPending；或把消费条件收紧为「flag 置位后未曾 StopEating」，并加 Core/真窗 pin：本 seed 双窗 A0=20。修后按 §4 三席重走。
- 证据边界：本条动态 A/B 仅 800×600（lead 要求收敛停跑，未再跑 1280）；但差异在 ActorSprite.Body.MaxBlendCounter 的纯 100Hz 状态机（无任何分辨率/UI 输入），且有静态根因与 control 同窗对照。

### 3.4 探针夹具自身失误（非产品，透明记录）
- indep3_800 的 2 条 FAIL R16StaleCtl/Leak replanted FLOWER_POT + SUNFLOWER in same cell after StopEating | [a0 cannotPlant ...]：本席在判定里先调 rt.CanPlantSelectedAt(2,0) 但当时选中的卡还是 SUNFLOWER（屋顶空地无花盆所以返回 false），没有先 Select FLOWER_POT；属探针夹具错，不是产品。实际僵尸在 g=494 步自然走到下一格花盆（P_34）开始新一餐，正好提供了所需 A0 样本；control/leak 的判定仍成立。
- 更早两次 scratch：indep_800（pass=67 fail=7，SHA BF70DF…）、indep2_800（pass=69 fail=5，SHA 2B07B9…）均被 indep3 取代：原因是本席第一版 oracle 把 Z_22 的 anim_eat 误按 Z_01 的 40f/.009 来断言（实际 24f、36fps → .015/tick、cursor .015×23=.345），以及第一次只杀了 SUNFLOWER、没杀下面 P_34（僵尸转吃花盆继续 Attacking，未 StopEating）→ 断言前提错。两者均为探针错误，未计作产品 FAIL，产品结论只取 indep3_800。

## 4. 其它已核对但不计 FAIL 的观察
- ApplyShieldOnlyDamage（ActorInstance.cs:1360-1380；ActorSimulation.cs:1076-1116）不走 R120 pending；其唯一调用 LevelRuntime.Modes.cs:476 是 Wall-nut Bowling（非 5-3 首通范围），不计本轮 PASS/FAIL，未声称修。
- MowDown/DropShield LADDER 的顶块（ActorInstance.cs:978-1002）不清 EatAnimTime/不置 pending；但 kind==DamageKind.Mower && Definition.MowerSquash 的路径立即进入 MowerSquash（BeginMowerSquash：EatingActive=false、Phase=Dying、随后 body 用 LawnMoweredZombie overlay 显示，不再以 anim_eat 展示）→ 无可观测 clip 偏差，未计 FAIL。
- 未重扫 pre-4-1 / W4 旧全量；未验证 4-1 之前；未改数据/测试。

## 5. 音频面
- git diff a304927..f013108（R119→HEAD）stat：仅 docs/W5_M3_R119.md、W5_M3_R120.md、src/Actors/ActorInstance.cs、src/Dev/R105W5M3Probe.cs、src/Presentation/Actors/ActorSprite.cs、src/Presentation/Actors/PlantZombieActors.cs、tests/.../W5M3R120Tests.cs；production 三文件 diff 中无 Audio|PlaySfx|PlayFoley|PlaySample|Cue|Rng|Random 变化，无资源/data 改动（R119 的 R119 diff 已由 R15 MECH 核对过无音频变化；R120 同样）。
- fresh M3 800/1280 104/0 日志含 R108 real impact audio：KERNEL hit only kernel_splat、BUTTER hit butter with no generic hit；targetless ground KERNEL→kernel_splat only; BUTTER→butter only；R106 SOUND_LADDER_ZOMBIE exactly one direct sample ladder_zombie.ogg on the AddALadder tick（各 PASS）。
- 本轮无新音频 FAIL。全部实跑 --mute，未作实声听感/录波 PASS。

## 6. 本轮实做 / 边界 / 未做
- 已实跑：fresh build（runner 内）、官方 M3/M2/M1 各双窗六跑、Core 全量 1997、CoordinateGate、LevelIdGate、git diff --check HEAD、git status；仓外 scratch build + 800×600 真窗（indep/indep2/indep3，最终取 indep3）。已做静态逐行：源 DetachShield 8869-8873 / Reanimation Blend 505-509 / Zombie UpdateReanim 4400,5389；项目 ActorInstance.cs 945-1080、PlantZombieActors.cs 1920-1934,2196-2220,2565-2574、ActorSprite.cs 1120-1139、WalkerComponent.cs 298-465,827-867、LevelRuntime.Advance.cs 46-110、LevelRuntime.Update.cs 11-94、Actor.cs 241-247,732-738、ActorSceneBridge.cs 505-620,1258-1275,1357-1365,1707-1722,1844-1853。
- 未做（不冒称 PASS）：validate-data、golden/selftest、capability --check（非本席本轮实跑；R120 报告数字不算本席证据）；自然 20 波完整通关/存档/奖励长时；1280×720-Wide 的独立新角度 scratch（lead 要求收敛停跑）；实声试听；HD/全屏。
- deferred：磁力×Z22 Ladder（SCOPE §8.12）、W5 finished-adventure replay（§8.11）未修未声称、不计 PASS/FAIL。
- 本席未改 production/test/data、未 commit；仓内只新增本报告 docs/INDEPENDENT_W5_M3_REVIEW16_MECH_R141.md（并行 DATA/VISUAL 席若另增报告不是本席改动）。

## 7. 最终判定

**FAIL — W5-M3 第十六轮 机制 / 音频席，审定 HEAD f013108，首通范围：新 FAIL = 1（W5-M3-R16-MECH-01，低–中，G2）。**

R120 目标修成立：官方 fresh 双窗各 104/0；新 seed 2026121611/1612 同 tick 破盾→黄油立即 anim_eat/cursor0/blend20 active、重复 Sync 仍20、冻结 k1=19…k20=0、k400 解冻仍 anim_eat；旧 seed 2026121510 复跑 PASS；无黄油下一 Tick 得 blend19/.015/cursor .345 并逐 tick −1；R117/R118/R119 回归全绿；fresh M2 136/0×2、M1 144/0×2、Core 1997/0、build0、两门禁 PASS、diff-check exit0；音频无新 FAIL。**但 R120 的 EatRestartPending 只在 Phase==Attacking 的 Sync 消费，StopEating/打断路径不清零**：破盾命中后、下一 Sync 前本格可吃叠层消失（可达：铲子/别的弹/另一僵尸/自己最后一口）→ StopEating 后 flag 残留；下一餐 A0 由正常 20 变 19（A19=0 vs A20=0），提前 1 tick。800×600 真窗同 seed A/B 已动态复现（control 20 vs leak 19）。按 FIDELITY_GATES G2/§4 打回；修后按 §4 三席重走独立验证。deferred 项未计 PASS/FAIL、未声称已修。本席只新增本报告，未改代码、未 commit。
