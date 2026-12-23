# BLOWER_BALLOON_R141 — W4 P_28 BLOVER + Z_17 BALLOON_ZOMBIE 完整还原证据卡

- 卡片 ID：W4-BLOWER-BALLOON-R147
- 对应 Timeline：tree-cfd2d76d909797a1 / task=w4-actor-blower-balloon
- 对象：植物 P_28 / BLOVER（SeedType 27；4-3 奖励；4-4..4-9 + 4-10 传送带）；僵尸 Z_17 / BALLOON_ZOMBIE（ZombieType 16；4-3 首现；4-4/4-9/4-10）
- 状态：self-audited（dotnet build 0 error；Core 1729/0；新增 W4BloverBalloonR147Tests 9/9；R147 真窗 4:3 87/0、16:9 87/0；validate-data crossIssues=0；1-1 selftest 239/0；独立验证留给 lead）
- 证据卡填写人：w4-actor-blower-balloon；复核人：待独立验证
- 基线：HEAD=3ffee89（未 git commit；工作区混有他人并行改动，未覆盖/未回滚；未改关卡 JSON/fog 规则/level scene 关卡行为，未打开 4-3）
- 源码（[S]）：PvZ-Portable `work/pvz_research/_src/PvZ-Portable/src`（d8be0dc）— 注意：本机上该目录实际位于 `D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（PVZGodotZP\work 下没有 _src）
- 二进制：EN 1.0.0.1051 main.pak，pakSha256=437ac2f28f26a40b957360d6a78f4c7c6d29dbbb210c4ddc58156b04d99fbb35；Zombie_balloon.reanim.compiled entrySha256=9e2b5d0c94c32a0faa936d063b0341ce149ad788662a2e4c46ce38188185297c（27844 B, 253765 B uncompressed）；Blover.reanim.compiled entrySha256=c88492b031c7b124c1ae7e2563b62a4114868208a58f0dada442afd55d7f9b1f（4332 B, 38805 B uncompressed）

> 证据等级：[S]=PvZ-Portable 源码；[O]=EN 1.0.0.1051 直接反编译（本机制未做）；[W]=百科/wiki 线索。数值均来自 [S]，在原版 exe 级未直接对照（UNVERIFIED [O]）。

## 1. 原版证据（最高级，[S]）

### BLOVER（P_28）

| 函数 / 文件 | 行号 | 常量 / 分支 / 行为 |
| --- | ---: | --- |
| Plant.cpp gPlantDefs | 77 | SEED_BLOVER = REANIM_BLOVER, packet 18, cost 100, recharge 750, SUBCLASS_NORMAL, launchRate 0, BLOVER |
| Plant.cpp PlantInitialize switch | 202-218 | mDoSpecialCountdown=50；IsInPlay → anim_blow + PLAY_ONCE_AND_HOLD + mAnimRate 20.0f；!IsInPlay → anim_idle + mAnimRate 10.0f |
| Plant.cpp PlantInitialize 通用 | 162-185 | body rate 先 RandRangeFloat(10,15)；mBlinkCountdown=400+Rand(400)；launchRate 0 → 不 roll 发射计数 |
| Plant.cpp UpdateBlover | 1613-1621 | `if (mLoopCount>0 && mLoopType!=REANIM_LOOP) { SetFramesForLayer("anim_loop"); mLoopType=REANIM_LOOP; }`，rate 保持 20 |
| Plant.cpp UpdateAbilities 头/尾 | 2519-2527 / 2576-2590 | DOINGSPECIAL(或 squished) → mDisappearCountdown--，<0 Die（初始 200）；尾：mDoSpecialCountdown--，==0 DoSpecial |
| Plant.cpp BlowAwayFliers | 4259-4277 | 仅 mZombiePhase==PHASE_BALLOON_FLYING 的活僵尸 mBlowingAway=true（不伤血/不杀）；PlaySample(SOUND_BLOVER)；mBoard->mFogBlownCountDown=4000 无条件 |
| Plant.cpp DoSpecial BLOVER | 4300-4307 | 仅当 state!=STATE_DOINGSPECIAL：state=DOINGSPECIAL；BlowAwayFliers() |
| Zombie.cpp Zombie::EatPlant | 7065-7089 | SEED_BLOVER → triggered=true → thePlant->DoSpecial(); return;（无咬伤） |
| Zombie.cpp UpdateZombiePosition | 4267-4275 | mBlowingAway：mPosX+=10；`if (mX>850) DieWithLoot()`；mX 是上一 tick 结束时的 (int)mPosX |
| Zombie.cpp UpdateZombieWalking | 4116-4130 | PHASE_BALLOON_FLYING 用 aSpeed=mVelX（chilled×0.4）；POPPING 走 _ground 分支（anim_pop 31..58 _ground 常量 → 0） |
| Plant.cpp DrawShadow | 3810-3835 | BLOVER 无特例：(-3,51), scale 1；night plantshadow2；PlantDrawHeightOffset 0 |
| Plant.cpp AttachBlinkAnim/DoBlink | 2891-3055 | default anim_blink/anim_face；Blover.json 无 anim_blink track → TrackExists false → nullptr（无 overlay）；但 400+Rand(400) 照耗 |
| Blover.json | - | fps=12 timeline=62 tracks=11：anim_idle 0..32(33f)，anim_blow 33..52(20f)，anim_loop 52..61(10f)；无 anim_blink/anim_face |

### BALLOON_ZOMBIE（Z_17）

| 函数 / 文件 | 行号 | 常量 / 分支 / 行为 |
| --- | ---: | --- |
| Zombie.cpp gZombieDefs | 100 | ZOMBIE_BALLOON = REANIM_BALLOON, value 2, startingLevel 33, firstAllowedWave 10, pickWeight 2000 |
| Zombie.cpp ZombieInitialize 默认 | 241 | mBodyHealth=270（BALLOON switch 不覆盖）；→ 旧 dataOnly 的 20 是 mFlyingHealth 而非体血 |
| Zombie.cpp Initialize BALLOON | 622-649 | on-board：mAltitude=25, PHASE_BALLOON_FLYING, PlayZombieReanim("anim_idle",LOOP,0,当前 mAnimRate)；off-board：aAnimRate=RandRangeFloat(8,10), SetAnimRate；另 AddReanimation(同 definition) → SetFramesForLayer("Propeller") → REANIM_LOOP_FULL_LAST_FRAME → AttachToAnotherReanimation(body,"hat")；mFlyingHealth=20；mZombieRect=(36,30,42,115)；mZombieAttackRect=(20,30,50,115)；mVariant=false |
| Zombie.cpp LoadReanim | 1039-1067 | off-board：Rand(4)>0 && anim_idle2?（无 anim_idle2）→ anim_idle RandRangeFloat(12,18)；mAnimTime=RandRangeFloat(0,0.99) |
| Zombie.cpp StartWalkAnim | 6754-6799 | PickRandomSpeed；inpool 分支此处不走；否则 Rand(2) + anim_walk；UpdateAnimSpeed 给 rate=mVelX*frameCount/distance*47 |
| Zombie.cpp LandFlyer | 1647-1664 | 非 DOESNT_LEAVE_BODY 且 phase==FLYING：PlaySample(SOUND_BALLOON_POP)，phase=POPPING，PlayZombieReanim("anim_pop",PLAY_ONCE_AND_HOLD,20,24.0f)；**然后不论 flags**：pool 行→DieWithLoot()，否则 HEIGHT_FALLING |
| Zombie.cpp UpdateZombieFlyer | 1677-1685 | POPPING 且 body reanim loopCount>0 → phase=BALLOON_WALKING；StartWalkAnim(0) |
| Zombie.cpp TakeFlyingDamage | 7810-7826 | 没有 DoesntCauseFlash → mJustGotShotCounter=25；actual=min(mFlyingHealth,damage)；mFlyingHealth-=actual；==0→LandFlyer(flags)；返回 remaining |
| Zombie.cpp TakeDamage | 7977-8004 | IsFlying()→先 TakeFlyingDamage，余血才走 shield→helmet→body |
| Zombie.cpp IsFlying | 9582-9585 | phase==BALLOON_FLYING || BALLOON_POPPING |
| Zombie.cpp EffectedByDamage | 8088-8181 | 8142-8155 的 off-ground phase 表含 PHASE_BALLOON_POPPING → 只接受 flags&DAMAGES_OFF_GROUND(16)；8175-8180 `flags&DAMAGES_FLYING && IsFlying()`；最终 ground 分支 `&& !IsFlying()` |
| Zombie.cpp CanBeChilled / CanBeFrozen | 8039-8086 | CanBeChilled true；8074 IsFlying()→false；所以冰菇只 ApplyChill(true)=2000 tick ×0.4，不冻结、不扣 20（HitIceTrap 8392-8429 先 chill 再 if(!CanBeFrozen)return） |
| Zombie.cpp ApplyBurn / UpdateBurn | 8668-8816 / 4302-4309 | IsFlying() 分支：SetAnimRate(0)、phase=BURNED、mPhaseCounter=300、mJustGotShotCounter=0、DropLoot()、BalloonPropellerHatSpin(false)；300 后 UpdateBurn→DieWithLoot |
| Zombie.cpp CheckIfPreyCaught | 6861 | IsFlying() 早退（飞行/爆裂中不吃）；walker 的 Falling 也 gate |
| Zombie.cpp HasShadow/DrawShadow/GetDrawPos | 9304-9557 / 5984 | HasShadow 不排除 Balloon；DrawShadow body-reanim 分支 +23（反向 +11）；BALLOON +13；GetDrawPos 5984 mImageOffsetY+=17；+92 → world y = mPosY + 122；IsFlying() 或 HEIGHT_FALLING → `aShadowOffsetY += mAltitude` → +25 at alt25；actor-local offsetY=122+8=130 |
| Zombie.cpp DropHead/SetupReanimForLostArm | 3571-3576 / 3758-3765 / 3872-3880 | DropHead hides anim_hat+hat，用 PARTICLE_ZOMBIE_BALLOON_HEAD；SetupReanimForLostArm BALLOON：SetImageOverride("Zombie_outerarm_upper", IMAGE_REANIM_ZOMBIE_BALLOON_OUTERARM_UPPER2)；arm particle OverrideImage(IMAGE_REANIM_ZOMBIE_OUTERARM_HAND) |
| Zombie.cpp PlayDeathAnim | 9167 | BALLOON aFallTime=0.68；Zombie_balloon.json 只有 anim_death 125..152（28f），无 anim_death2/anim_waterdeath |
| Zombie_balloon.json | - | fps12, timeline155, tracks29：anim_idle 0..12(13f)、anim_swing 13..30(18f)、anim_pop 31..58(28f)、anim_eat 59..83(25f)、anim_walk 84..124(41f)、anim_death 125..152(28f)、_ground 84..124、propeller 153..154 |
| Reanimator.cpp Reanimation ctor | 319 | 默认 mAnimRate=12；PlayReanim(rate 0) 保持 mAnimRate |
| Zombie.cpp UpdateAnimSpeed | 6649-6702 | rate=mVelX*frameCount/distance*47/mScale；eating 20fps（balloon 在 20 列表） |
| Board.cpp RowCanHaveZombieType | 2529-2533 | pool 行只允许 ZombieTypeCanGoInPool 或 BALLOON；Zombie::ZombieTypeCanGoInPool 8284-8298 不含 BALLOON → data poolCapable=true, canGoInPool=false |
| Zombie.cpp UpdateZombiePosition 前 | 4259-4266 | 仅 BUNGEE/BOSS/RISING_FROM_GRAVE/ZOMBIQUARIUM 提前 return → 不影响气球 |

## 2. 植吧 / 轨道读本 / wiki 对照（[W]，仅索引）

- **Blover**：百度百科「三叶草」 https://baike.baidu.com/item/%E4%B8%89%E5%8F%B6%E8%8D%89/5478518 与 360 百科镜像 https://baike.so.com/doc/1273880-1347404.html 摘录“可驱散浓雾24秒后重新蔓延”。[S] 证实：countdown=4000 tick=40s，但 offset 在 countdown<2000（吹后 20s）开始 EASE_OUT 回填，约 22–23s 基本回满 — 与「24秒」接近但非精确；「40 秒看不见」是误读（见 WORLD4_EVIDENCE_RESOLUTION §3 B）。2026-12-23 web_search 还返回中文 Fandom 的“驱雾15~20秒”摘要，与 [S] 不符，以 [S] 为准。
- **Balloon**：英文 PvZ wiki / wiki.gg「Balloon Zombie」只作概念索引（气球 20 血、仙人掌可打、三叶草吹走、落水即死）；所有 flags/时序由 [S] 确认。SCOPE §5.2 的 URL 未当机制证据。
- **贴吧轨道读本**：对 work/pvz_research/tieba_track_reading.txt 检索“三叶草/气球”无独立机制段落（轨道读本主要讲波次轨道）→ 不适用；改用 [S] + 百科概念。

## 3. 冷门特性（已逐项实现并测试）

- Blover 只吹 PHASE_BALLOON_FLYING；不改血不杀；POPPING 与普通僵尸不受影响；全会场只 Cue 一次且 fog=4000 无条件（4-10 无雾也写）。
- Blover 被吃 → `DoSpecial()` 提前触发、**不扣血**（P_28 `awakeChewImmune=true`，Walker 不发 Eaten 请求；否则会 4 tick 扣 4）。
- Blover 触发后仍受 200 tick `mDisappearCountdown`（第 201 tick 到 -1 → 消失）；timer 继续走到 0 再 DoSpecial 被状态门禁挡住。
- Blover 动画：anim_blow 20f @20fps（100 tick）→ 下一 tick UpdateBlover 切 anim_loop（同 rate，LOOP）；无 anim_blink track，但 400+Rand(400) 照耗（clips=[] 的 PlantBlink）。
- 吹走：mBlowingAway 后每 tick 在 UpdateZombiePosition 加 10（同时 FLYING 仍以 mVelX 左移 → 净 +10−vel）；退出条件用上一 tick 的整数 mX>850 → DieWithLoot；mBlowingAway 在落地 Walking 后仍保持（继续推 +10）。
- Balloon 飞血 20 独立于体血 270：TakeFlyingDamage 先，打空才 LandFlyer；`Cactus SPIKE 20` 只把飞血打空 → POPPING、本体 270 不动（land 行）；pool 行 → 立刻 DieWithLoot。
- Popping：off-ground 类，只受 DAMAGES_OFF_GROUND(16)；`flags 2` 打不到；FLYING 只受 Flying(2)（127 等含 2 的也命中）。
- 冰：飞行只 ApplyChill（2000 tick, ×0.4），CanBeFrozen=false（不冻、不扣 20）。
- 烧：IsFlying 分支 → BURNED 300 tick，DropLoot 入口一次；300 tick 后 DieWithLoot；不是焦尸动画。
- 飞行 shadow 加 altitude（不是减）；落地/灼烧后去掉；世界 y=+122、actor-local=130；普通 Z_01 保持 +92。
- Popping 的 _ground 在 anim_pop 31..58 恒 → 速度 0；117 tick（ceil(28*100/24)）后 StartWalkAnim(0)（PickRandomSpeed + Rand(2) + anim_walk；同 tick 补 walker tick）。
- 预览：off-board 的 idle rolls（Rand(4), 范围 12..18, 0..0.99）之后才画 RandRangeFloat(8,10) 并 SetAnimRate；alt=0、FlyingHealth=20、state 仍 NORMAL。

## 4. 实现映射（新增/改动文件）

新增：
- `src/Actors/World4BloverBalloon.cs` — BloverComponent（含 DoSpecial/OnEatAttempt/timer/disappear）、BalloonComponent（State73/74/75/2、MoveFlying、ApplyBlowingAway、EnterWalking、PreTick、AfterIdleChoice）。
- `tests/PVZGodotZP.Core.Tests/W4BloverBalloonR147Tests.cs` — 9 条。
- `src/Dev/R147BloverBalloonProbe.cs` / `.tscn` — 真窗 4:3/16:9 探针（87 checks）。
- `docs/BLOWER_BALLOON_R141.md`（本文）、`work/w4-research/cards/BLOWER_BALLOON.md`。
- `assets_local/generated/startup_slice/sounds/blover.ogg`（44971 B，复制自 EN asset-pipeline en/sounds/blover.ogg）；`assets_local/generated/startup_slice/images/particles/ZombieBalloonHead.png`（6150 B，复制自 EN）。未改已有字节。

改动：
- `src/Actors/ActorDefinitions.cs`：BloverDefinition / BalloonDefinition / ActorDefinition.Blover,Balloon / ActorPhase.BalloonPopping。
- `src/Actors/ActorInstance.cs`（FlyingHealth/FlyingMaxHealth/BlowingAway/BalloonFlyingRateFps/ShadowAddsAltitude + Initialize 重置 + ApplyRuntimeZombieScale 的 mFlyingHealth/=4）；`ActorInstance.Snorkel.cs`（ReleaseWalkPending）。
- `src/Actors/ActorSimulation.cs`：ApplyDamage flying-first 段；LandBalloonFlyer；BeginFlyingBalloonBurn + ApplyBurn flying 分支；preview AfterIdleChoice hook；ReleaseWalkPending 的 walker 补 tick。
- `src/Actors/WalkerComponent.cs`：既有 StartWalkAnim 从 private → public；进入 Attacking 时调 IOnEatAttemptActorComponent。
- `src/Actors/CombatDamage.cs`（BalloonPopping 加入 off-ground 列表）；`src/Actors/NightPlantComponents.cs`（CanBeFrozen 加 !Flying）；`src/Actors/IActorHost.cs`（BloverBlowRequest + NullActorHost 计数）；`src/Actors/ActorCatalog.cs` / `ComponentParameterRules.cs` / `ActorComponentFactory.cs`（blover/balloon 组件注册 + 校验）。
- `src/Level/ActorSceneBridge.cs`（BloverBlowRequest→runtime.BlowFogWithBlover；ground shadow 的 `ShadowAddsAltitude ? -Altitude : Altitude`）；`src/Level/LevelScene.cs`（house shadow 同一行式）。
- `src/Presentation/Actors/PlantZombieActors.cs`：PlantActor.ApplyBloverVisual + 预览10fps + OnSimulationTick anim 推进；ZombieActor.ApplyBalloonVisual + UpdateBalloonPropeller + OnSimulationTick（anim_idle / propeller）。
- `src/UI/Audio/AudioDirector.cs`：新增 direct cue `blover`(blover.ogg) 与 `balloon_pop`(balloon_pop.ogg；不是 FOLEY_TIRE_POP，不耗共享 RNG)。
- `src/Data/GameData/actors.json`：P_28 full（reanim/bodyRate/blink/blover/shadow/awakeChewImmune=true）；Z_17 full（health 270、poolCapable true/canGoInPool false、walk/idle/reanim/death/damageStates/mowerSquash/shadow/balloon）。`zombies.json`：Z_17 bodyHealth 20→270（旧 dataOnly 把 mFlyingHealth 当体血）。
- `docs/CURRENT_CAPABILITIES.{md,json}`（由 tools/capabilities --write 重生成）；计数类测试（implemented 27→28 plants / 15→16 zombies、component types 30→32、shadow 37→39、walk 13→14、dataOnly gate 主体 BLOVER→SPLIT_PEA、BALLOON→DIGGER_ZOMBIE）。

未修改：任何关卡 JSON（4-1..4-10）、fog 规则、LevelScene 关卡行为、4-3 配置、其他角色实现；未 git commit。

## 5. 验证方案与结果

| 命令 | 结果 / 证据 |
| --- | --- |
| `dotnet build src/Core/PVZGodotZP.Core.csproj` | 0 warnings / 0 errors |
| `dotnet build PVZGodotZP.csproj` | 0 errors（100 个既有警告） |
| `dotnet test tests/PVZGodotZP.Core.Tests`（全量） | **1729/0**（`work/r147-core.log`） |
| `dotnet test ... --filter FullyQualifiedName~W4BloverBalloonR147Tests` | 9/9 |
| 真窗 `-- --scene=res://src/Dev/R147BloverBalloonProbe.tscn --out=work/w4-research/r147-blover-balloon-probe --tag=r147_43 --wide=0` | 87 PASS / 0 FAIL（`work/r147-probe-r147_43.log`） |
| 真窗 `... --tag=r147_169 --wide=1` | 87 PASS / 0 FAIL（`work/r147-probe-r147_169.log`） |
| `godot --headless -- --validate-data`（隔离 APPDATA，PVZ_STARTUP_ASSET_ROOT=startup_slice） | exit 0；LEVELS OK levels=50 plants=49 zombies=33 crossIssues=0（`work/r147-validate-data.log`） |
| 1-1 selftest（隔离 APPDATA） | passes=239 failures=0（`work/r147-selftest.log`） |
| `pwsh tools/fidelity/CoordinateGate.ps1` / `LevelIdGate.ps1` | 均 exit0 PASS（`work/r147-coordinate-gate.log` / `work/r147-levelid-gate.log`） |
| `tools/save_golden/run-save-golden.ps1`（--golden-saves, headless） | pass=30 fail=0（`work/r147-golden.log`） |

探针检查点（4:3/16:9 各 87 条，详见日志）：真实窗口（非 headless）与 800x600/1066x600 可见区；BLOVER/Z_17 数据；4-1 fog+pool 战场；经 ActorSceneBridge 生成 P_28 Z_17 Z_01 P_27；Blover 状态0、timer50、disappear200、anim_blow@20fps(速度20/12, blend0, tick-driven)；Z_17 状态73、alt25、飞血20/体血270、anim_idle@11.467fps 由 StartWalkAnim 算、propeller 层2帧12fps；真实 shadow 世界 y+147（alt25）、Z_01 +92；第二 Z_17 用 ApplyDamage 20 → POPPING anim_pop 28f seek-driven + cue；Blover 第50 tick 吹、fog 3999（tick 末--）、cue；只有 FLYING 被标记；tick51 fog offset>4、+10−vel；tick100 anim_blow finished、tick101 anim_loop@20；被吹 Z_17 42 tick 后 DieWithLoot（xfhp20、state73）；弹气 117 tick 后 WALKING；P_27 CACTUS 125 tick 到 HIGH、tick22 发 SPIKE flags=2、14 tick 命中→Z_17 POPPING（fhp0、hp270）；pool row2 LandFlyer→POPPING+cue+立即 DieWithLoot，下一 bridge tick node 移除；Blover 之后 200 tick 消失；总 cue blover=1。截图 18 张在 `work/w4-research/r147-blover-balloon-probe/`（9×4:3，9×16:9）。

## 6. 未证 / 未解

1. **[O] 级直接原版对照未做**：所有数值来自 PvZ-Portable 源码 [S]，未在 EN 1.0.0.1051 exe 上直接反编译 BlowAwayFliers / LandFlyer / TakeFlyingDamage / Balloon Initialize / 4000 常量；exe 级 UNVERIFIED。
2. **竖直 hitbox 的既有全局简化**：源码 Balloon rect top=30；port 的 ZombieMeleeRectDefinition / ExplosionGeometry / AreaDamageFilter 用 top=0，本轮未逐角色实现 BodyTop（已写进 Z_17 melee evidence）。
3. **Z_17 的 death / damageStates / mowerSquash 只数据级**：按 Z_01 模板 + 气球差异填（anim_death 28f、arm upper image、balloon head particles、falling 0.68）；未在真窗逐项验证 Walking 时被打死的 death/limb、MOWERED、mower 头粒子图（mowerSquash 的 headParticle 仍是 Z_01 ZombieHead.png，未换）。
4. **其它角色交互矩阵不全**：Digger/Pogo/Bungee/Magnet/Pumpkin 等尚未实现；Squash 13 / Chomper 9 / lobbed 13 / 127 / 16 在 CombatEligibility 单测覆盖；未做 N×M 全矩阵。
5. **双窗没有逐 actor digest 对比**：两窗各自 87/0 + 截图成对，未做象 Cactus 里那样的 4:3/16:9 tick-level snapshot digest 比较。
6. **声音只验证 CueLog**：`blover` / `balloon_pop` 出现在 AudioDirector.CueLog；未做真声/Mix/时值验证。
7. **4-10 无雾的 Blover**：host 永远调 BlowFogWithBlover（无条件写），4-10 无雾时是否无视觉取决于既有的 StageHasFog gate（r141 已实现；本轮未真窗打开 4-10）。

## 7. 三遍独立验证

未做（本轮只交付实现 + 自审）。待 lead 指派 fresh 只读复核。
