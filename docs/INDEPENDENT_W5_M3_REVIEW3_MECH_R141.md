# W5-M3 第三轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m3-review3-mech`（只读机制 / 音频席，未参与 W5-M3 实现）。
> Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review3`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`96e94cc8cbe73d5c9d252fbe6f9c2a8593aec70e`（`96e94cc`，W5-M3 第 2 轮复审全修）。开工与交卷前 `git status --porcelain` 均为空；本席未改 production/test、未 commit，仓内只新增本文件。
> 范围：仅 5-3 / 5-2 / 5-1 边界与 R105–R107 近期改动；**首通**范围；W5 finished-adventure replay 按 `WORLD5_SCOPE.md` / R96 明确 **deferred**，不作 PASS/FAIL 依据；未重扫 4-1 之前或第四大关旧全量。
> 证据根：`D:\all\项目\DSH工作区`（下文相对路径默认相对此根）；项目文件相对项目根；原版对照根 = `work\pvz_research\_src\PvZ-Portable\src`（下称“源”）。

## 0. 结论（先给 lead）

**FAIL（第三轮机制 / 音频席，W5-M3 首通范围）— 新发现 2 条产品级 FAIL（均为 R105–R107 遗漏点，不是既有文档的复述）；新 FAIL = 2。请继续打回修复。**

官方 `R105W5M3Probe` 本席 fresh 双窗各 **63 pass / 0 fail**，`R93W5M2Probe` 双窗各 **136 / 0**，`R49W5M1Probe` 双窗各 **144 / 0**、`VALUES 91/0`，Core **1964 / 0**；这些全是真的，且 R107 声称的 9 项修复在官方断言与静态复核下基本成立。但官方断言没有涉及下面两条：

| 新 FAIL | 严重度 | 一句话 |
| --- | --- | --- |
| **M3-R3-MECH-01** | 高（G2 状态 / G7 RNG 流） | Z_22 搬运梯子吃完任何非梯目标（向日葵、空花盆、…）恢复行走时，`WalkerComponent` 仍走内联 `PickRandomSpeed + RollWalkAnimation`，**多抽一个 `Rand(2)`**；原版 `StopEating → StartWalkAnim(20)` 的 `PHASE_LADDER_CARRYING` 分支只 `PickRandomSpeed`、不抽 `Rand(2)`。R107 只修了 `StartWalkAnim` 本体，未接这条恢复路径（`RollStopEatingForDeath` 同样漏）。本席仓外 Core scratch 探针实测该 Step 消耗 **2 draws**（应 1）。 |
| **M3-R3-AUDIO-01** | 高（G3 音频，5-3 主要内容） | KERNEL / BUTTER 的**命中音效完全未实现**：`PlayImpactSound` 的 `FOLEY_KERNEL_SPLAT`（仅它，无头盔声无 splat）与 `FOLEY_BUTTER`（+ 按头盔职别，不再播 generic splat）在项目里都没有；`LevelRuntime.Update` 的 lob 命中/落地与普通弹命中统一走 generic `ArmorFoley.AppendProjectileImpactCues`（FOLEY_SPLAT/头盔声）。`ArmorRules.cs:22-23` 自认 “per-projectile foley overrides for kernel/butter/melon are not modelled yet”；`AudioDirector.Cues` / `FoleyCueTable` 连 `kernel_splat`/`butter` cue 行都没有，runtime slice 也没有 `butter.ogg`/`kernelpult.ogg`/`kernelpult2.ogg`（asset-pipeline 源里存在）。 |

两条都不依赖听感结论：FAIL-01 由动态 RNG 计数与源码分支直接证明；FAIL-02 由 source `Projectile::PlayImpactSound/DoImpact`、项目实际命中路径、cue 表与运行时资产清单直接证明。

## 1. 本席 fresh 实跑（HEAD 96e94cc）

| 检查 | 结果 | 证据（相对 `D:\all\项目\DSH工作区`） |
| --- | --- | --- |
| 主仓 Debug solution fresh build（官方 runner 内，`dotnet build PVZGodotZP.sln -c Debug /clp:ErrorsOnly`） | exit0；**0 errors / 254 warnings**；14.95 s | `runs\w5m3r3mech_800\build.log`（86 B，SHA256 `DFAD048D…FD59EFBB`） |
| 官方 `R105W5M3Probe` 800×600（`--mute`） | exit0；**63 pass / 0 fail**；710 行 | `runs\w5m3r3mech_800\run.log:553` SUMMARY；SHA256 `9E3B2F443E51F94A16461692B5CE88CFE13D9BC1E4102F9A0A0E70B660F50A03` |
| 官方 `R105W5M3Probe` 1280×720-Wide（同 fresh DLL，`-NoBuild`） | exit0；**63 pass / 0 fail**；710 行；`WIDESCREEN attach position=(133,0) size=(800,600) visible=(1066,600)` | `runs\w5m3r3mech_1280\run.log:32,553`；SHA256 `36269D1B8DFF15F2D6232B7DD030B463E1CAF246F0076E13C1D2B90B0BF87DCA` |
| 官方 `R93W5M2Probe` 800×600（5-2/5-1 边界，locale-neutral runner 副本，`-NoBuild`） | exit0；**136 pass / 0 fail**；3948 行 | `runs\w5m3r3mech_m2_800\run.log:3160`；SHA256 `584ADE4CBC29F23C80D7227569C6EC8E8C02E32D028F8895A55D3455D2385145` |
| 官方 `R93W5M2Probe` 1280×720-Wide（同上） | exit0；**136 pass / 0 fail**；3950 行 | `runs\w5m3r3mech_m2_1280\run.log:3168`；SHA256 `E30562C0B4463879D3E4BA9F938505AE0542E2ACC36F814C07795DC6BAA8C9EB` |
| 官方 `R49W5M1Probe` 5-1 边界 800×600（`-NoBuild`） | exit0；**144 pass / 0 fail**；`VALUES` **91/0**；25 盆 / `FLOWER_POT` / savedLevel42；3092 行 | `runs\w5m3r3mech_m1_800\run.log:537,2426`；SHA256 `B36209CAD957B9EAAFD97F3100037E2B5747ED0293D68D0EA9184BFC732E7BD7` |
| 官方 `R49W5M1Probe` 1280×720-Wide（`-NoBuild`） | exit0；**144 pass / 0 fail**；`VALUES` **91/0** 同值；3089 行 | `runs\w5m3r3mech_m1_1280\run.log:537,2426`；SHA256 `BFCEA3F7D3515853242446E894B21B194D0BDA12BD94EA631988A797F472438F` |
| Core 全量 `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo` | exit0；**1964 passed / 0 failed / 0 skipped**；17 s | `work\w5m3r3mech_core.out`（334 B，SHA256 `6C1B50899891481914B13535D1AF63CEBD815A04696E790E199C935A95858C3F`） |
| 本席独立仓外 Core scratch（仅用于找新 FAIL；见 §2.1） | exit0；输出见 §2.1 | `work\w5-m3-review3-mech-r141\scratch-probe-run.log`（SHA256 `6CFF51561CE0F44E3EE211E6027C99BEE72AE299C8E2E88947119A749CA4E868`） |

官方 runner：`work\r142-chooser-rerun.ps1`（M3 用，未改）；R93/R49 用 `work\r142-chooser-rerun-r8mech.ps1`（前几轮同口径 locale-neutral 副本，仅删 `--locale/--lang`，未改断言/产品）。所有 Godot runner 均 `--mute`。本席没有跑 validate/golden/selftest/capability/gates（本轮机制席只 fresh 跑官方探针+Core；不把未跑项写成 PASS）。

## 2. 新 FAIL 详证

### 2.1 M3-R3-MECH-01（高，G2 / RNG）— 梯子搬运者吃完非梯目标后“停吃→恢复行走”仍走旧内联路径，多抽一个 Rand(2)

**原版（源）**
- `Zombie.cpp:6898-6901`（`CheckIfPreyCaught`）：`FindPlantTarget(ATTACKTYPE_CHEW)` 为空且 `mIsEating` 为真 → `StopEating()`。
- `Zombie.cpp:6800-6822`（`StopEating`）：清 `mIsEating=false`；有 body reanim 且非 Snorkel → `StartWalkAnim(20)`。
- `Zombie.cpp:6754-6764`（`StartWalkAnim`）：先 `PickRandomSpeed()`；随后 `if (mZombiePhase == PHASE_LADDER_CARRYING) { PlayZombieReanim("anim_ladderwalk", REANIM_LOOP, theBlendTime, 0.0f); } else if (…NEWSPAPER_MAD…) … else if (…mInPool…) … else { int aWalkAnimVariant = Rand(2); … }`。**CARRYING 分支在 Rand(2) 之前返回，不消费 Rand(2)**。
- `Zombie.cpp:1209-1211`（`PickRandomSpeed`）：`PHASE_LADDER_CARRYING` → `RandRangeFloat(0.79f, 0.81f)`（1 个共享 RNG draw）。
- 即：吃完一个非梯目标后恢复行走，原版总共 **1 draw**（PickRandomSpeed），速度重掷 `.79..81`，clip 仍 `anim_ladderwalk`（blend20）。

**项目（HEAD 96e94cc）**
- R107 的新 carrying 分支在 `src\Actors\WalkerComponent.cs:829-845`（`StartWalkAnim`）。
- 但 `WalkerComponent.TickActions` 的 Attacking→无食物→恢复行走是**另一段内联代码**，没有走 `StartWalkAnim`：`src\Actors\WalkerComponent.cs:266-284`，尤其：
  - `:275` `PickRandomSpeed(actor, context.Host);`（1 draw，`.79..81`）
  - `:276` `RollWalkAnimation(actor, context.Host, resumeWalk);` → `:931` `host.Rng.NextBelow(2)`（**第 2 draw**）
  - `:277-283` 只设 `WalkRateFps`、`Phase=Walking`、清 eat cursor。
  只要 `WalkVariantRollDisabled==false`，`RollWalkAnimation` 必抽 `Rand(2)`；Z22 的 `resumeWalk` 是 `_carryWalk`（`AlternativeAnimation=""`），所以视觉仍 `anim_ladderwalk`，**多出的 RNG 不可见但会永久错位后续共享 RNG 流**。
- 同一根因还有第二处：`WalkerComponent.RollStopEatingForDeath`（`WalkerComponent.cs:733-744`，`:738 PickRandomSpeed` + `:739 RollWalkAnimation`）被 `ActorInstance.BeginDeath` 的吃中被打死路径调用（`ActorInstance.cs:1466-1472`）；原版同为 `StopEating → StartWalkAnim(20)` 的 CARRYING 分支（只 1 draw 且不进 Rand2 分支）。这条是静态同源缺口，主动态证据用上一条“吃完恢复行走”。
- 另外，进入放梯（`LadderComponent.Tick` 的 carrying→placing 分支，`LadderComponent.cs:154-168`）在 `Phase==Attacking` 时也未做 `StopEating()` 的 `StartWalkAnim(20)` 语义（只在 `Ladder.Tick` 里改 `Phase=Walking`）；需要外部状态使“吃中才出现梯目标”才触发，列为附注不计为独立 FAIL。

**本席动态复现（新方法；仓外 scratch，不改主仓）**
- scratch 项目：`work\w5-m3-review3-mech-r141\scratchcore`（复制主仓 `src\Core,Data,Actors,Simulation,Level\LevelSceneRoute.cs`，只挂在仓外；`Program.cs` 是自写 Core 探针，非官方探针）。
- 场景：`ActorCatalog.LoadEmbedded()`；`NullActorHost` 派生 host 仅覆写 `IActorHost.TryGetPlantTarget(Chew)`（用 `PlantStackRules.FindPlantTarget(Chew, Plants, this)`）；spawn `Z_22` @x=330 row0（carry=True，实测 speed=0.79564905）+ `P_02` SUNFLOWER @x=200；只 `ActorSimulation.Step` + `host.Advance()`（真实 Z22 自己走/吃，无设 phase 造假）。
- 实测输出（`scratch-probe-run.log` 全文 5 行）：
  - `attackAt=225 z.X=238.83807 phase=Attacking carry=True speed=0.79564905 walkAnim=anim_ladderwalk eatTime=0.015 groan=241`（进入 Attacking，仍搬运梯子）。
  - 随后用 `ActorSimulation.ApplyDamage(plant, 100000, Normal)` 让向日葵死亡（`plantAlive=False health=0 remove=True remain=0`），再 `host.Advance(); ActorSimulation.Step(z, host);`。
  - `afterMealGone: phase=Walking x=238.83807 speed=0.79564905->0.7973997 carry=True walkAnim=anim_ladderwalk groan=241->240 rngDrawsDuringStep=2`。
  - 说明：本 Step 没有 groan draw（241→240 非 0）、没有升级/血闪光/冰/黄油等其它 RNG 源；代码 `:275/:276` 两个调用恰是 2 次：PickRandomSpeed 1 次 + RollWalkAnimation 的 `Rand(2)` 1 次。**按源应为 1 次**。
- 可达性：5-3 预置 15 个花盆（cols0..2）中未盖植物的空盆 `CanBeEaten=true`（`FlowerPotComponent.OnSpawn/Tick`：100t 后），不是 ladderTarget，Z22 搬运时会照常吃（`PlantStackRules.CanTargetPlant` 仅跳过 WALL_NUT/TALL_NUT/PUMPKIN 三类）；玩家种的向日葵/其他非梯植物同样。官方探针自己就用 `Z_22` 对 SUNFLOWER(2,3) 实测到 Attacking 并扣血，只是它在向日葵死前就 `ApplyDamage 500` 破盾并结束，**没跑到“吃完/目标消失”的恢复分支**（`R105W5M3Probe.cs:375-384`）。所以这是 5-3 正常首通即可触发的 RNG 流不等价。
- 影响：每吃完一个非梯目标，shared MT19937 多前进一步（约整个后续波次、发射抖动、其他随机事件全部与同 seed 原版错位）。FIDELITY_GATES G2/G7 + 首轮 RNG 顺序要求；属产品 FAIL。

**修复方向（给制作者）**：把 Attacking→无食物→恢复行走与 `RollStopEatingForDeath` 的 carrying 情况改为与 `StartWalkAnim` 相同的 carrying 分支（`PickRandomSpeed` 后直接 `anim_ladderwalk` / 保留 carry override，不进 `Rand(2)`）；不要把 `RollWalkAnimation` 无条件调用。

### 2.2 M3-R3-AUDIO-01（高，G3）— KERNEL / BUTTER 的命中音效没有实现，运行时资产也缺

**原版（源）**
- `Projectile.cpp:779-823` `Projectile::PlayImpactSound(Zombie*)`：
  - `mProjectileType == PROJECTILE_KERNEL`（`783-788`）：`PlayFoley(FOLEY_KERNEL_SPLAT); aPlayHelmSound=false; aPlaySplatSound=false;` → **只播 kernel splat，不按目标头盔再播，也不播 generic splat**。
  - `mProjectileType == PROJECTILE_BUTTER`（`789-793`）：`PlayFoley(FOLEY_BUTTER); aPlaySplatSound=false;`（`aPlayHelmSound` 仍为 true，因此目标有 PAIL 时还会 `FOLEY_SHIELD_HIT`，有 CONE/FOOTBALL/DIGGER 时还会 `FOLEY_PLASTIC_HIT`，但**不会** generic `FOLEY_SPLAT`）。
  - 其余/默认才是 `FOLEY_SPLAT`（`:819-822`）。
- `Projectile::DoImpact`（`Projectile.cpp:825-842`）**先** `PlayImpactSound(theZombie)`，再 `TakeDamage`；命中植物/落地（`Projectile.cpp:599-638`，`:638 DoImpact(aZombie)` 可为 null）同样经过 `PlayImpactSound(nullptr)` → 落地也播 KERNEL_SPLAT / BUTTER / 其它相应 Foley。
- Foley 定义：`PvzpLib/PvzpFoley.cpp:65` `FOLEY_KERNEL_SPLAT { pitchRange=10, SFX=SOUND_KERNELPULT, SOUND_KERNELPULT2 }`；`:76` `FOLEY_BUTTER { pitchRange=2, SFX=SOUND_BUTTER }`。`Resources.cpp:2166,2232-2233` 对应 `SOUND_BUTTER / SOUND_KERNELPULT / SOUND_KERNELPULT2`。
- 另外源 `Plant::Fire` 开火是 `FOLEY_THROW`（`Plant.cpp:4543`），项目已有 `fireCues:["throw"]`；本条的缺口只在**命中/落地**的 PlayImpactSound。

**项目（HEAD 96e94cc）**
- lob 命中僵尸：`src\Level\LevelRuntime.Update.cs:497-499` 无条件 `ArmorFoley.AppendProjectileImpactCues(lobCues, lobZombie.HelmetType)`，对 KERNEL/BUTTER 没有按 `lob.ProjectileId` 的任何分支。
- lob 落地：`LevelRuntime.Update.cs:517-522` 无条件 `ArmorFoley.ProjectileImpactCues(0)`。
- 普通直线弹命中：`LevelRuntime.Update.cs:604-608` 同样 generic（与 source 的 KERNEL/BUTTER 无关，但说明影响路径没有别处特判）。
- `src\Actors\ArmorRules.cs:22-23` 自己写明：“per-projectile foley overrides for kernel/butter/melon are not modelled yet.”；`AppendProjectileImpactCues`（`:69-77`）只做 helmet→(plastichit/shield_hit)+splat。
- 全 `src`（不含 Dev）grep `FOLEY_KERNEL_SPLAT | FOLEY_BUTTER | kernel_splat | butter` 无命中；`AudioDirector.cs` 的 `Cues` 表（`:815-821` 可见 `plant_placed/shoot/hit/splat/...`）**没有** kernel/butter 两行；`FoleyCueTable.cs` 也没有；两者 grep `(?i)kernelpult|butter|kernel_splat` 均 **0 hit**。
- 运行时资产 `assets_local\generated\startup_slice\sounds`：139 个 .ogg，**无 `butter.ogg` / `kernelpult.ogg` / `kernelpult2.ogg`**（`Test-Path` 全 False）。而 asset-pipeline EN 里存在：`work\pvz_research\asset-pipeline\en\sounds\butter.ogg`（16569 B）、`kernelpult.ogg`（6047 B）、`kernelpult2.ogg`（8295 B）→ 是**从未复制进 runtime slice**，不是原版无资源。

**实际会发生什么（按当前代码的确定路径）**
- 5-3 真窗 fresh log 已实际发生两次命中：`runs\w5m3r3mech_800\run.log:246` `BUTTER damage=40 ... hitX=665 ...`、`:248` `KERNEL damage=20 ...`。当前两条都进 `LevelRuntime.Update.cs:497-499`：
  - KERNEL 打无头盔 Z_01：source 期望 `FOLEY_KERNEL_SPLAT`（1 条 kernel splat 音，pitch10/2 候选）；项目 `ArmorFoley.AppendProjectileImpactCues(0)` → `["hit"]`（FOLEY_SPLAT，pitch10/3 候选）。
  - KERNEL 打 CONEHEAD/BUCKETHEAD：source 仍只有 `FOLEY_KERNEL_SPLAT`（Helm 声被显式抑制）；项目会先 `plastichit`/`shield_hit` 再 `hit`，多出 1–2 条错声、且 Foley 包装器的 pitch/guard/候选 RNG 调用也不同。
  - BUTTER 打无头盔：source `FOLEY_BUTTER`；项目只有 `["hit"]`；BUTTER 打 CONEHEAD：source `FOLEY_BUTTER` 后 `plastichit`（无 splat），项目 `plastichit` 后 `hit`（顺序+多 splat 都错）。
  - 落地（`HitGround`）：source KERNEL/BUTTER 分别 `FOLEY_KERNEL_SPLAT` / `FOLEY_BUTTER`；项目 `ProjectileImpactCues(0)` → `["hit"]`。
- 影响：G3 明令“每个行为逐项列原版声音调用…漏一个都算 bug”；5-3 的 KERNEL_PULT 每粒玉米/每块黄油命中都错音，并且 `AudioDirector` 自己的注释（`:806-810`）说明 Foley 路径会消耗共享 board RNG（pitch draw → guard → candidate），不同 cue/pitchRange/候选数会让 RNG 流进一步与源错位。属于产品级 FAIL，且不是听感主观判断。
- 官方 63 项没有断言 `Audio.PlayCue` 的 impact 内容（只断言弹道/伤害/粒子/旋转等），所以 63/0 不能反证；`R105W5M3Probe` 全文也没有任何 `kernel_splat` / `FOLEY_BUTTER` 字符串。

**修复方向（给制作者）**：在 `PlayImpactSound` 等价处按 projectile 类型分流（KERNEL: 只 kernel splat；BUTTER: butter + 保留 helmet 分支、抑制 generic splat），lob 命中与落地都走同一逻辑；补 `FoleyCueTable` / `AudioDirector.Cues` 的 pitchRange/candidates（KERNEL: 10 / kernelpult+kernelpult2；BUTTER: 2 / butter）并把 3 个 ogg 从 asset-pipeline 字节复制进 runtime slice（同步资产哈希/测试）。

## 3. R107 声称修复的复核结果（本轮 fresh 通过 / 静态对源成立）

- **M3-R2-MECH-01 出生搬运速度**：`runs\w5m3r3mech_800\run.log:473` 在场 Z22 speed=`0.7929`（∈.79..81），`:475` `spawnSpeed=0.79291046` / `afterDetachSpeed=0.30200636` / `placedAt=274`；预览 `:78,:95` 仍 generic `0.36497122`。`WalkerComponent.cs:70-77` 第一次 generic + 第二次 carrying，`:880-884` `.79..81`；对源 `Zombie.cpp:1209-1211,6754-6764,291-302`。**修正成立**（残余路径见 M3-R3-MECH-01）。
- **M3-R2-MECH-02 黄油全局冻结 + StopZombieSound**：`:27` 报告 60 Step 后 Jack/Digger/Newspaper/Dancer/Pogo/Balloon walking/Bungee AT_BOTTOM 的 timer/state 冻结，counter=340/370，StopCues=[jackinthebox,foley_digger]；`:258` 400t 全程 X 不动、0 后恢复移动、overlay at0 隐藏。`ActorSimulation.cs:329,351,366,375,382,400` 与 `:1162`；`StepClimb` 自身 `LadderComponent.cs:49` 已判 `Immobilized`。**主体成立**（未恢复的 Digger loop 见 §4 OBS）。
- **M3-R2-DATA-01 Z22 断肢数据**：JSON 已改 `armUpperTrack=Zombie_ladder_outerarm_upper`、`armUpperImage=IMAGE_REANIM_ZOMBIE_LADDER_OUTERARM_UPPER2`、`armTrack=Zombie_outerarm_hand`、`armParticle=reanim/Zombie_outerarm_hand.png`、`headParticle=particles/ZombieLadderHead.png`（`actors.json:13926-13963`）；本席实查 `startup_slice\reanim\json\Zombie_ladder.json` 有 `IMAGE_REANIM_ZOMBIE_LADDER_OUTERARM_UPPER2 → reanim/Zombie_ladder_outerarm_upper2.png`，`reanim\textures\reanim\Zombie_ladder_outerarm_upper2.png`、`Zombie_outerarm_hand.png`、`images\particles\ZombieLadderHead.png` 均存在（`images\particles` 不是 `reanim\textures\images`；路径解析用前者）。官方 `:21` 断言字段精确值通过。**静态成立**；未另做真窗 Z22 掉肢截图（visual 席范围）。
- **M3-R2-VIS-01 破盾粒子固定点**：`:530` 实测新 LimbParticleNode `Position=(361,477.5)==State+(31,80)`，阶段 500→300 DAMAGE1 →100 DAMAGE2 →0；`Actor.cs:599-601,641-658`，`ActorDefinitions.cs:1167-1171`，JSON `particleActorOffsetX/Y=31/80`。**动态成立**。
- **M3-R2-MECH-03 放置中目标消失回退**：`:549` 进入 placing 后目标消失：`carrying=True placing=False owns=False speed=0.8021319→0.80218166`（新抽，∈.79..81），clip=`anim_ladderwalk`，无 air ladder；`LadderComponent.cs:141-152` 调 `StartWalkAnim` → 新 carrying 分支。**动态成立**。
- **M3-R2-DATA-01（吃中破盾 EatAnim 残留）**：`:518` `EatAnimTime .03→0`、`EatAnimLastTime→-1`、仍 Attacking、speed 未变、clip `anim_eat`；`ActorInstance.cs:1027-1035`。**动态成立**。
- **M3-R2-MECH-04 四种死亡清黄油**：`:28` MowDown→MowerSquashStarted=True/Butter=0；ApplyBurn→AshDeathStarted=True/0；普通致死→DeathStarted=True/0；DieWithLoot→Remove=True/0。`ActorInstance.cs:944,1231,1274,1455,1613`；**动态成立**。
- **M3-R2-VIS-02 / OBS-01 DrawButter 与首帧旋转**：`:255` DrawButter visible、52×49、Centered=False、Z=0、pos=(11.618368,-18.034817)==expected；`:250` KERNEL start0 speed -0.105579846 scale .95 / BUTTER -.87964594 / -.051554598 / .8；`LevelProjectileLayer.cs:158-172` 首帧 rot0+scale.95 走 center 变换。**动态成立**（视觉像素观感不在本席结论内）。
- 其余 `@` 读数与 R107 说明一致：`:27` 的 freeze、`:474` 的一 cue `ladder_zombie`、`:516` `anim_laddereat`、`:528` 盾阶段、`:544..549` 回退等均在 fresh 双窗同一行号重复（1280 log 同值）。本席没有发现这些修复引入新的产品级回归。

## 4. OBS / 不计产品 FAIL 的旁证

1. **ApplyBurn 清黄油位置对高血量分支不等价（当前不可达）**：源 `Zombie.cpp:8668-8690` 先 `if (mBodyHealth >= 1800 || boss) { TakeDamage(1800,18U); return; }`，之后才 `mButteredCounter = min(...,0)`（`:8689`）。项目 `ActorInstance.cs:1226-1234` 在入口就清零（`:1231`）再做阈值分支，所以“残留 >1800 body 的僵尸被火命中且未死”时会比源早清黄油。当前已实现并可在 5-3/5-2/5-1 出现的僵尸没有 body≥1800（Garg/Boss 未实现），故记 OBS，不单独计 FAIL，留给 Garg/Boss 接入前修。
2. **黄油到期没有源 `RemoveButter()`/`StartZombieSound()` 对等物**：源 `Zombie.cpp:4634-4640` 在 `mButteredCounter==0` 调 `RemoveButter()`（`:8493-8522`：Balloon propeller 恢复、Zombotany head rate 恢复、`UpdateAnimSpeed()`、`StartZombieSound()`）。项目 `ActorSimulation.cs:317-318` 只自减，无到期回调；Jack 的 `PreTick` 在下一 tick 会自行 `StartSong`（`:127-131`）所以 Jack 音恢复；**Digger 的 `DiggerComponent.Tick` 无 `StartSong`**，若“tunneling 且 songPlaying”的 Digger 被黄油 → 到期不会再播 `foley_digger`。但 `IceTrapRules.CanBeChilled` 的 `!Underground && !OffGroundOnly`（`NightPlantComponents.cs:232-236`）在一致状态上会拒绝 tunneling 的 Digger 被黄油；现实 5-3 也不含 Digger。因此记为 **OBS（不是已证实可达的产品 FAIL）**；R106/R107 官方 gate 矩阵用人工改 `Underground=false/OffGroundOnly=false` 造出的 “Digger normal” 是该不一致状态，不能作为可达性证据。`UpdateAnimSpeed`/BalloonPropeller 恢复在 presentation 侧每帧重算；本席未做听感/像素验证。
3. **进 PLACING 的 StopEating 路径**（`LadderComponent.cs:154-168`，从 Attacking 切 placing 时未 `PickRandomSpeed`）：只有“吃中目标中途变成可搭梯目标”这种外部状态改变才触发（正常接近同一攻击矩形时 Ladder.Tick 先于 Walker.Tick，会先入 placing）；列为附注，不单独计 FAIL，建议与 M3-R3-MECH-01 一并修。
4. **官方探针盲区（供 lead 记）**：R105W5M3Probe 的 Z22 对 SUNFLOWER 用例在 Attacking/HP 刚下降即 `ApplyDamage 500` 结束（`R105W5M3Probe.cs:379-384`），未跑到恢复；全程没有 KERNEL/BUTTER 命中 cue 断言；`R105W5M3Probe`/R105–R107 文档 grep `KERNEL_SPLAT|FOLEY_BUTTER|butter.ogg|kernelpult.ogg|kernel_splat` 为 0 命中。Core 1964 项也没有这两条。

## 5. 方法（新角度）与边界

- 本轮没有引用作者/前轮数字：从 HEAD 重新 `dotnet build PVZGodotZP.sln -c Debug`，fresh 跑 M3 双窗、R93 双窗、R49 双窗与 Core。
- 新方法①：**仓外独立 Core scratch 探针**（此前各轮未用过的种子 0x5A17、真实 Step 吃向日葵→目标死亡→恢复，不是手工设 Phase），并把 `host.Rng.StateHash()` 前后状态在从 seed 重建的 MT19937 上定位，得出该 Step 的 RNG draw 数=2（与源码应 1 对照）。这既不是官方探针，也没有动主仓。
- 新方法②：**逐条审计 projectile impact Foley**：从 source `PlayImpactSound`/`DoImpact` 逐类对项目 `LevelRuntime.Update` 的命中/落地 cue 分支、`ArmorFoley`、`AudioDirector.Cues`、`FoleyCueTable` 与 runtime slice 实际 .ogg 清单；不是只听/看报告。
- 已读：`FIDELITY_GATES.md` 全文；`WORLD5_SCOPE.md` §0/§2.1-2.5/§3.1-3.3 相关行；`W5_M3_R105.md`、`R106.md`、`R107.md` 全文；`INDEPENDENT_W5_M3_REVIEW1_MECH_R141.md`、`REVIEW2_MECH_R141.md` 全文；`W5_M2_R104.md` 与 `INDEPENDENT_W5_M2_REVIEW15-17_MECH_R141.md` 全文；`R105W5M3Probe.cs` 相关段；`ActorSimulation.cs/ActorInstance.cs/WalkerComponent.cs/LadderComponent.cs/Actor.cs/LevelProjectileLayer.cs/LevelRuntime.Update.cs/ArmorRules.cs/AudioDirector.cs/FoleyCueTable.cs/PlantStackRules.cs/NightPlantComponents.cs` 相关段；源 `Zombie.cpp`（UpdatePlaying/ApplyButter/ApplyBurn/MowDown/PlayDeathAnim/StopZombieSound/RemoveButter/StartWalkAnim/StopEating/CheckIfPreyCaught/UpdateLadder/UpdateActions）、`Projectile.cpp`（PlayImpactSound/DoImpact/check ground）、`PvzpFoley.cpp` 相关行；`actors.json` Z22 damageStates/armorAppearance、KERNEL/BUTTER 定义。未重扫 4-1 前与 W4 旧全量。
- **未做**：听感/录波（全部 `--mute`，仅 CueLog/代码/资产）；全 20 波自然通关到奖励；Z22 掉肢真窗截图/像素级视觉（visual 席）；validate/golden/selftest/capability/gates；finished-adventure replay（deferred）。本席不把这些写成 PASS。

## 6. 复现 / 证据索引

```powershell
# 项目根 D:\all\项目\PVZGodotZP；以下 work/... 相对 D:\all\项目\DSH工作区
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r3mech_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r3mech_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5m3r3mech_m2_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5m3r3mech_m2_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5m3r3mech_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5m3r3mech_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo
# 新 FAIL 01 的独立仓外 Core 探针（不写主仓）
dotnet run --project work\w5-m3-review3-mech-r141\scratchcore\W5Review3Probe.csproj -c Debug --nologo
```

- fresh 官方日志：`runs\w5m3r3mech_800\run.log`、`runs\w5m3r3mech_1280\run.log`、`runs\w5m3r3mech_m2_800\run.log`、`runs\w5m3r3mech_m2_1280\run.log`、`runs\w5m3r3mech_m1_800\run.log`、`runs\w5m3r3mech_m1_1280\run.log`（SHA256 见 §1）；Core `work\w5m3r3mech_core.out`。
- 新 FAIL 01 scratch：`work\w5-m3-review3-mech-r141\scratchcore\Program.cs`（自写探针，仓外）与 `work\w5-m3-review3-mech-r141\scratch-probe-run.log`（SHA256 `6CFF5156…4E868`）；该 scratch 只复制主仓 `src\Core,Data,Actors,Simulation,Level\LevelSceneRoute.cs` 到仓外，未改主仓任何 production/test 文件。
- 新 FAIL 02 静态证据：`src\Level\LevelRuntime.Update.cs:497-499,517-522,604-608`、`src\Actors\ArmorRules.cs:22-23,69-77`、`src\UI\Audio\AudioDirector.cs:815-821`（无 kernel/butter 行）、`src\Actors\FoleyCueTable.cs`（grep 0）、`src\Data\GameData\actors.json:186-242`（KERNEL/BUTTER 只有 fireCues）；`assets_local\generated\startup_slice\sounds`（139 ogg，无 butter/kernelpult*）；源 `Projectile.cpp:779-842`、`PvzpLib\PvzpFoley.cpp:65,76`；asset-pipeline `work\pvz_research\asset-pipeline\en\sounds\{butter,kernelpult,kernelpult2}.ogg`。

## 7. 最终判定

**FAIL — W5-M3 第三轮机制 / 音频席，HEAD `96e94cc`，首通范围：新 FAIL = 2（M3-R3-MECH-01、M3-R3-AUDIO-01）。** 官方双窗 63/0、R93 136/0、R49 144/0、Core 1964/0 均成立；R107 的主要修复也确实成立，但梯子搬运者吃完后多抽 `Rand(2)` 的残余 RNG 路径，以及 KERNEL/BUTTER 命中/落地音效（含 3 个运行时资产）完全缺失，是官方断言未覆盖的产品级缺陷。按 FIDELITY_GATES §4，发现任一问题即打回并重跑全部三遍独立验证，本席判定不可发布。本席未改 production/test、未 commit；仓内只新增本文件。
