# W5-M3 第二十五轮独立验证 — 机制 / 音频（R141）

> 验证日期：2026-12-25。验证者：fresh `w5-m3-review25-mech`（只读机制/音频席，未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review25`。
> 项目：`D:/all/项目/PVZGodotZP`；审定 HEAD=`922ec691252e34359c6e1dfa0116ad2b848d38e1`（`922ec69`，R127）。开工 `git status --short` 为空；本轮期间另外两席新增了 `docs/INDEPENDENT_W5_M3_REVIEW25_DATA_R141.md` / `VISUAL`（非本席）；本席仓内只新增本文件，未改 production/test/data、未 commit。
> 范围：只验 **5-3 / 5-2 / 5-1 与 R124–R127 近期改动**，**首通**。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8.11 deferred；磁力吸 Z22 Ladder 按 §8.12 defer 到 M4 前，未修、不声称已修、不计 PASS/FAIL。未重扫 4-1 之前或第四大关旧全量。
> 原版对照：`work/pvz_research/_src/PvZ-Portable/src`（相对 DSH工作区；下称「源」）。仓外 scratch：`work/w5-m3-review25-mech-r141`（相对 DSH工作区）。

## 0. 结论（先给 lead）

**PASS — W5-M3 第二十五轮机制/音频席（审定 HEAD `922ec69`，首通范围）：未发现新的机制/音频 FAIL。R127 的“实际归零才 DetachShield/StartWalkAnim”修补成立；R126/R125/R124/R120 未回归。**

| fresh 主仓实跑 | 结果 | 日志 SHA256（长度） |
| --- | --- | --- |
| R105 M3 5-3，800×600 | exit0，**150 pass / 0 fail** | `6CF6A378E844B3122433FB198B8DAA1560C581DFBF7C6548879979F196ACB916`（168300 B） |
| R105 M3 5-3，1280×720 wide | exit0，**150/0** | `13CAE5ADA22CEC790A6F4DE43ED791205E331D5E10363A393F81DFCC505B1759`（167570 B） |
| R93 M2 5-2，800×600（locale-neutral，同前口径） | exit0，**142/0** | `3DE5F9C1EBDAA3F0DD6D186B33731B3A01CD2CAC7433C7E63D2F5BBFAA7EC16C`（636386 B） |
| R93 M2 5-2，1280×720 wide（同上） | exit0，**142/0** | `4476C5E4E764B4A881E56BE466684178CD0396442A0304BD1E624BC954E1B373`（636634 B） |
| R49 M1 5-1，800×600 | exit0，**144/0**；battle digest `9C054AD5209480E2` len1068 | `6EE00395D96EAE50B0BA5D98F2C93819FEB8D3BCF79FA37C231D0D12C1B1D744`（428936 B） |
| R49 M1 5-1，1280×720 wide | exit0，**144/0**；digest 同 800 | `15DDE424C7E13D41BF3BA39B7E6D75F686B44D96CA02C1129DEB8263AFF135C4`（429276 B） |
| build（主仓） | exit0，0 warnings / 0 errors | `7FADE9DD63D49DCBA75080250C5BC60531A9A9F46CB5F67B059B66B46B18809D`（471 B） |
| `dotnet test` Core 全量 | exit0，**2001 passed / 0 failed / 0 skipped** | `8D425C77EA74BD771A4EF70EB4DAD8AF120C4AB2F2AEEDA23C385CD202745C8C`（764 B） |
| CoordinateGate / LevelIdGate | PASS 205 files / PASS 185 files | `.../coordinate-gate.out` / `.../levelid-gate.out` |
| `git diff --check HEAD` | exit0，空 | `.../diffcheck.out` |

- 官方日志：`D:/all/项目/DSH工作区/runs/w5m3r25mech_{m3_800,m3_1280,m2_800,m2_1280,m1_800,m1_1280}/run.log`。本次 `work/r142-chooser-rerun.ps1 -Locale en -NoBuild` 跑 M3/M1；M2 按上一轮同口径用 `work/r142-chooser-rerun-r13data.ps1`（仅去掉 `--locale/--lang` 注入，原因见 §4.3）。build 与 Core 输出在 `work/w5-m3-review25-mech-r141/{build.out,core-full-tests.out}`。
- **独立 scratch 探针**（review24 探针克隆 + 新场景 J–O）：800×600 一轮 `runs/w5r25m3_800b/run.log` **124 pass / 2 fail**，两条 fail 均经逐项核对为**本席新增断言的校准错误**（§1.5），不是产品 FAIL；另有 800×600 首轮 `runs/w5r25m3_800a/run.log` 79 pass / 1 fail（仅 review24 的 H1 过严 RNG 断言，校准见 §1.4）。
- 未跑（不冒称）：validate-data / selftest / golden / capability（本轮未执行）；未自然打完整 20 波/奖励/存档；未 HD/全屏第三窗；未实声听感；J–O 只跑 800×600。

## 1. R127 复验（W5-M3-R24-MECH-01 的修复）

### 1.1 源应然（原文行号）

- 源 `Zombie.cpp:7607-7632` `TakeShieldDamage`：7625-7627 `aDamageActual = min(mShieldHealth, theDamage); ... mShieldHealth -= aDamageActual;`；**仅 7628 `if (mShieldHealth == 0) { DropShield(theDamageFlags); return aDamageRemaining; }`**。未归零时只走 7634-7668 的 `GetShieldDamageIndex` 阶段贴图（LADDER 的 DAMAGE1/DAMAGE2）并返回；**不进入 DropShield/DetachShield、不调 StartWalkAnim**。
- 源 `Zombie.cpp:7592-7601` DropShield LADDER → `DetachShield()`；`Zombie.cpp:8859-8877` DetachShield LADDER → `ReanimShowPrefix("Zombie_outerarm", NORMAL)`，`mZombiePhase = PHASE_ZOMBIE_NORMAL`，若 `mIsEating` 则 `PlayZombieReanim("anim_eat", LOOP, 20, 0)`，否则 `StartWalkAnim(0)`。
- 源 `Zombie.cpp:6754-6798` StartWalkAnim：6760 先 `PickRandomSpeed()`；6761-6763 `PHASE_LADDER_CARRYING` 选 `anim_ladderwalk` 并返回（无 Rand(2)）；否则 6779 `Rand(2)` 选 anim_walk2/anim_walk。
- 源 `Zombie.cpp:7977-8004` TakeDamage：7988-7994 shield 路由，其中 `DAMAGE_HITS_SHIELD_AND_BODY` 时 7991-7993 `aDamageRemaining = theDamage`（盾与身体都吃满额）；8000-8002 才走 body。部分盾伤时没有 DropShield 后续。

### 1.2 R127 改动（`file:line`）与分支穷举

- `src/Actors/ActorSimulation.cs:619-621`：把原 `ladderShieldDrop` 资格改名 `ladderShieldWasAttached`（pre-hit：`IsAlive && Definition.Ladder != null && ShieldType == Ladder && ShieldHealth > 0 && (normalMowerDrop || (amount > 0 && !BypassShield))`），与旧条件**逐项相同**。
- `src/Actors/ActorSimulation.cs:628-630`：`var died = actor.ApplyDamage(...)` 之后**新增后置条件** `ladderShieldWasAttached && actor.ShieldHealth <= 0 && actor.ShieldType == 0 && !wasEatingBeforeShieldDrop` 才 `StartWalkAnim(actor, host)`。
- `src/Actors/ActorInstance.cs:1014-1019` 盾伤算术（部分伤只减 `ShieldHealth`，`shieldDepleted = ShieldHealth == 0`）；`:1051-1053` 只有 `shieldDepleted` 才 `ShieldType = 0`；`:1057-1098` 的 LADDER 复位（carrying/placing、climb 保留见 R126、`WalkHardCutPending = true`、吃相 `EatRestartPending` 等）。

新条件 = 旧条件 ∧ 后置 `ShieldHealth <= 0 && ShieldType == 0`，即 **new ⊆ old**，只可能少调用、不可能新增调用。穷举 old=true 而 new=false 的情形：

| old=true 的路径 | 为何 new 也 true / 应 false | 本轮实测 |
| --- | --- | --- |
| 部分盾伤 `0 < absorbed < ShieldHealth`（含 1 点、499 点、HitsShieldAndBody 部分、DoesntCauseFlash 部分） | post `ShieldHealth > 0`，new=false（正是本修复） | 官方 150/0 的 R127 pin；独立 J1/J2/J3、K2、L2、M2、N1 全 PASS |
| 实际归零：`amount >= ShieldHealth`（含 1HP 盾被 1 点打掉） | ActorInstance 置 `ShieldType=0`，post 0/0，new=true，照旧 StartWalkAnim | 官方 500 pin；独立 J5（500→…→1→0，speed .790783→.34408772、anim_walk、pending true→Sync cursor0 blend0、groups1/0/0/0） |
| MowDown `normalMowerDrop`（`DamageKind.Mower` + `MowerSquash`） | ActorInstance.cs:978-1002 先清 ShieldHealth/Type 与 carrying → post 0/0 → new=true，照旧 StartWalkAnim | 独立 O1 PASS：shield0/type0/carryfalse、squash=true、hard=true、Phase Dying、anim_walk、speed .79427063→.2948753、RNG changed |
| 吃相 `EatingActive=true` 归零 | `wasEatingBeforeShieldDrop` true → 不调 StartWalkAnim；ActorInstance 走 `EatRestartPending`（anim_eat blend20） | 官方 R120 pin；独立 K3 视觉/速度/Pending 结果 PASS（见 §1.5 校准） |
| `BypassShield` / `HelmetOnly` / `Burn` / 已死 / DamageImmune | pre 资格本来就不成立或更早 return，R127 未改 | 独立 N2：Bypass 20 → 盾仍480/type3/carry，body 480→460，状态/RNG 不变 |
| 盾已 detach（ShieldType 0）后的再次伤害 | pre 不成立，不会二次 StartWalkAnim | 独立 J7：detach 后再 1 Normal(DoesntCauseFlash) → speed/cursor 不变、RNG same、shield type0 |

**小结**：没有发现 old=true、new=true 以外的语义变化；也没有丢任何非部分伤路径。R127 未改 `ActorInstance.cs` 的复位/吃相/climb 分支，未改音频、未改 probe 以外其他文件。

### 1.3 官方 fresh 双窗

- `w5m3r25mech_m3_800` / `w5m3r25mech_m3_1280`：**150/0** ×2（上一轮 148 条 + R127 新增 2 条 = 150；probe 源码 `src/Dev/R105W5M3Probe.cs:976-987` 的 R127 pin）。
- R127 pin 的实测断言（作者 800/1280 同值；本轮 fresh 同通过）：部分 20/100/200/60/80/17（累计477，剩23），每次只减少 ShieldHealth；type3/LadderCarrying/speed/WalkAnimation/WalkFrame/WalkFrameCursor/WalkLocalFrame/WalkDeltaX/WalkHardCutPending/ClearWalkBlendPending/EatRestartPending 不变；每组普通 partial 的 board RNG 变化**仅**为 `shield_hit` Foley plan（`LastFoleyRngHashBefore == 命中前 hash`、`LastFoleyRngHashAfter == 命中后 hash`）；`DoesntCauseFlash` partial 3（23→20）board RNG hash 完全相同且无 cue；下一 active tick cursor 从 pre 继续（不是 0/.3479）；groups 1/2/2/0。最后 500 pin 与 R126 的 E/unfrozen/frozen、R125 的 frozen 四路、R120/R124 组/pixel pins 全仍 PASS。
- 5-2 / 5-1 回归：R93 142/0 ×2、R49 144/0 ×2，5-1 battle digest 两窗同 `9C054AD5209480E2` len1068（与上一轮一致）。

### 1.4 独立复跑上一轮（review24）H 场景 — 修复前 FAIL 点逐一翻绿

- scratch：`work/w5-m3-review25-mech-r141/scratchproj`，由 review24 scratch 克隆后以 HEAD `922ec69` 的 `src` `/MIR` 镜像（1394 个 HEAD src 文件 SHA256 全同，仅多 review24 probe 3 文件 + 本席 `W5Review25M3MechExtra.cs`）；`assets_local` 为指向主仓的 junction，不写生产。
- `runs/w5r25m3_800a/run.log`（800×600，fresh seed 2026122544，review24 的 H）：**79 pass / 1 fail**。**H0/H2/H3 PASS**：H0 pre clip=anim_ladderwalk shield500 speed=.7981563 frame2 frac.7720704 local2.7720704；20 Normal 后 **H2 Sync：body.Cursor=2.7720704 == state.WalkLocalFrame，pending 已消费，clip 仍 anim_ladderwalk**；**H3 下一 tick：local 2.7720704→3.1185791，speed .7981563 不变，shield480，X 326.03467→325.539**（修复前是硬切回 0 后 .3479）。
- 唯一 fail 是 **H1 的 `br.Rng.StateHash() == preRng` 断言**（review24 写的绝对不变）；该断言未计 `shield_hit` Foley plan 自己从 board RNG 抽数（`src/UI/Audio/AudioDirector.cs:1800-1805` 在 `PlayFoleyCue` 里记 `LastFoleyRngHashBefore/After`）。H1 其余断言全 PASS：speed/frame/frac/delta/pending 全等，`cues=[shield_hit]`。校准（`eqRng := LastFoleyCue=="shield_hit" && Before==preRng && After==当前hash`，读 `LastFoleyCue/拼 Before/After` 只读）后重跑 `w5r25m3_800b`：**H1 PASS**。
- 这条校准也澄清了上一轮的一部分表述：修复前 RNG 差 = 预期 `shield_hit` foley 抽 + 旧 bug 的 StartWalkAnim 额外抽；修复后只剩 foley 抽。R24 的 FAIL 本体（speed/WalkFrame/Cursor/Delta/pending 被重置、画面从 2.7720704 硬切 0）仍然成立。

### 1.5 本席新增独立角度（J–O，800×600，`w5r25m3_800b`，seeds 2026122561–66）

源码：`scratchproj/src/Dev/W5Review25M3MechExtra.cs`（SHA256 `1E1F4A0091993504E3FFD66D5D908DA26F0DAAE54FB511C397826BB1F84469AB`）；runner `work/r142-review25-m3mech-scratch.ps1`（`BCA9D2026313A2A0E1A09AA334A7599E4B4850C8FD5CA6F8332ECA3519F69600`）。**124 pass / 2 fail**，两条 fail 均为本席新增断言的预期错误：K3 的 `kRestart`（bridge 在 capture 前已消费，视觉已是 anim_eat cursor0 blend20）与 O2 的 body clip 预期（MowDown 后 presentation 走 `PlantZombieActors.cs:2156-2169` 的 `SeekMowerSquashFrame` / LawnMoweredZombie overlay 并 return，body.Clip 不是活动姿态）；详见下面。

**J — 边界 partial（1 / 3 no-cue / 495）→ 剩 1HP → 最后 1 点才 detach（新 seed 2026122561，row0 carrying）**
- J0 pre：anim_ladderwalk cursor=2.7464623 shield500/type3 carry、speed .79–.81、groups1/2/2/0、director 在。
- **J1 1 Normal（500→499）PASS**：speed/WalkAnimation/frame/frac/local/delta/pending 全不变；cursor 2.7464623→2.7464623；blend0/false；groups1/2/2/0；cues=[shield_hit]；RNG delta foley-only。
- **J2 3 Normal DoesntCauseFlash（499→496）PASS**：状态/cursor 同；无 cue；board RNG hash 完全相同（无 foley 抽、无 walk 抽）。
- **J3 495 Normal（496→1）PASS**：状态/cursor 仍同；groups1/2/2/0；cues=[shield_hit]；foley-only。
- **J4 下一 active tick PASS**：cursor 从旧游标继续前进（不复位0），speed 不变，X 继续下降，仍 shield1/type3/carry。
- **J5 最后 1 Normal（1→0）PASS —— 只有此时才 DetachShield/StartWalkAnim(0)**：shield0/type0/carryfalse，Phase Walking，`anim_walk`，speed .790783→.34408772，WalkFrame0/delta0，pendingBeforeSync=true，clear=false，Sync 后 cursor0、blend0/false、groups1/0/0/0、cues=[shield_hit]、RNG 在 foley 之后继续变化（StartWalkAnim 抽）；J6 下一 tick cursor .14938106、X 325.5802→325.36652、speed .34408772 保持。
- **J7 detach 后再 1 Normal DoesntCauseFlash PASS**：speed/local 不变、无 cue、RNG same、shield type0、health499。

**K — 真吃相 partial → 剩余 480 归零（R120 eating 分支；seed 2026122562，SUNFLOWER col2 row4）**
- K1 pre：guard224，Attacking/EatingActive，anim_laddereat cursor12.074994，shield500/type3。
- **K2 partial 20 DoesntCauseFlash PASS**：shield480/type3/carry，仍 Attacking/EatingActive；EatAnimTime .52499974 不变、speed .8090447、WalkAnimation/frame/frac 不变、no pending、无 EatRestartPending、RNG 相同；呈现 anim_laddereat cursor 12.074994 不变。
- **K3 剩余 480 归零：功能 PASS，断言校准 fail**。实测：shield0/type0/carryfalse，Phase Attacking，EatingActive，speed .8090447 不变；Sync 后 clip=anim_eat cursor=0 blend=20/true auto=false，groups1/0/0/0（与源 DetachShield eating 分支、R120 一致）。fail 仅因我在 `ApplyDamageToActor` 返回后立刻读 `z.EatRestartPending` 得 false：bridge 已在其中消费该 pending（R105 同款写法也是先 `ApplyDamageToActor` 再显式 `SyncVisualFrame` 后读）；不是产品失败的证据。

**L — pre-beat 假 Attacking（!EatingActive）partial → 剩余 480 归零（R126 ClearWalkBlendPending；seed 2026122563，SUNFLOWER col2 row0）**
- L1 pre：guard222，Attacking/!EatingActive，anim_laddereat cursor .345，speed .8010719，WalkFrame31/frac .20594597。
- **L2 partial 20 DoesntCauseFlash PASS**：shield480/type3/carry，仍 Attacking/!EatingActive，无 pending/EatRestartPending，speed/WalkAnimation/WalkFrame/frac/local 不变，RNG 相同；呈现 anim_laddereat cursor .345 不变。
- **L3 剩余 480 归零 PASS**：Phase Walking，ClearWalkBlendPending=true，pending=true；Sync → anim_walk cursor0 blend0/false，speed .8010719→.3147458，groups1/0/0/0；**L4 下一 tick cursor .13664266、blend0/false、groups0**。

**M — 黄油冻结状态 partial → 剩余 480 归零（R125 frozen 消费；seed 2026122564，row0）**
- M1 butter400 Immobilized，anim_ladderwalk cursor 2.80437，speed .80745614，shield500/type3/carry。
- **M2 buttered partial 20 DoesntCauseFlash PASS**：shield480/type3/carry，speed/WalkAnimation/frame/frac/local/delta 不变，pending=false，RNG 相同；冻结 hold 仍 anim_ladderwalk cursor 2.80437 AutoAdvance=false blend0/false groups1/2/2/0。M3 两个冻结 tick：butter400→398，cursor/X 不动，shield480。
- **M4 剩余 480 归零 PASS**：anim_walk cursor0 冻结（AutoAdvance=false）blend0/false，groups1/0/0/0，speed .80745614→.36195207；M5 两冻结 tick：butter 398→396、cursor0/X 不动、groups0；**M6 解冻**：butter 0，下一 tick cursor .31427324、X 下降、speed .36195207 不变（无二次抽）。

**N — HitsShieldAndBody / BypassShield（seed 2026122565，row0）**
- **N1 HitsShieldAndBody 20 PASS**：shield 500→480 **且** body Health 500→480；speed/anim/frame/frac/local 不变，pending=false；flag 抑制 shield_hit foley → 0 cue、board RNG hash 相同；groups1/2/2/0，呈现 cursor 2.7777038 不变。
- **N2 BypassShield 20 PASS**：shield480/type3/carry，Health 480→460；speed/WalkAnimation/local 不变，RNG 相同、0 cue。
- **N3 再 480 Normal PASS**：盾归零 → detach StartWalkAnim(0)：anim_walk cursor0 blend0、speed .79977816→.3143171、groups1/0/0/0。

**O — MowDown（R107 路径，R127 后置门槛的回归探针；seed 2026122566，row0）**
- **O0/O1 PASS**：`c.ApplyDamageToActor(1800, DamageKind.Mower)`：shield0/type0/carryfalse、MowerSquashStarted=true、WalkHardCutPending=true、Phase Dying、WalkAnimation=anim_walk、speed .79427063→.2948753、RNG changed。说明 R127 的 post-state 门槛**没有**把 MowDown 的 DropShield→DetachShield→StartWalkAnim(0) 误关。
- **O2 断言校准 fail**：我假定 Sync 后 body.Clip 必须不再 anim_ladderwalk；实测 body clip 仍 anim_ladderwalk，而 state.WalkAnimation=anim_walk、squash=true、alive=false。查 `src/Presentation/Actors/PlantZombieActors.cs:2156-2169`：Phase Dying + MowerSquashStarted 时走 `Sprite.SeekMowerSquashFrame(mowerSquash, ...)`（LawnMoweredZombie overlay）并 `return`，不会去 seek walk；body 的旧 clip 不是活动显示姿态。这不是产品 FAIL，且 R127 前该序列相同。

## 2. R126 / R125 / R124 回归

- **R126（pre-beat blend0 + 爬已有梯中途破盾保留 climb）**：官方 fresh R105 双窗 150/0 含 R126 E unfrozen、2-Z22 真梯 unfrozen/buttered pins；上一轮独立 H/I 复跑在 HEAD 也全 PASS（H0/H2/H3，I1–I5：I2 alt88.000046、I5 maxAlt89.60005→Falling→Altitude0 alive）。本席 L3 再次取得 fake pre-beat detach 后 blend0/false（L2 partial 也不再误触该分支）。
- **R125（冻结 DetachShield walk restart / Almanac live groups）**：官方 150/0 含 frozen 四路与 Almanac F1–F8；review24 probe 复跑 F1–F8 全 PASS。本席 M2–M6：冻结下只改盾血，不消费 walk restart；归零后 Sync 立刻 anim_walk cursor0 blend0/false；解冻后继续走。
- **R124（盾离场 outerarm 回 NORMAL）**：独立复跑所有 group 断言仍 1/0/0/0（detach/放梯/吃相/冻结）、持梯仍 1/2/2/0；F 组像素 pins PASS。
- **R120 吃相**：K2 partial 不破坏吃相；K3 剩余归零后的 anim_eat cursor0 blend20/active、Attacking/EatingActive、speed 不变与 R120 一致（pending 被 bridge 消费的时序见 §1.5）。

## 3. 音频

- R127 未改任何音频代码。`ActorSimulation.cs:598-603`：shield_hit（`ArmorFoley.PlaysShieldHit` 仅 DOOR/LADDER 且非 DoesntCauseFlash、非 HitsShieldAndBody）在 ApplyDamage 之前，属 TakeShieldDamage 自带。独立实测：J1/J3 每次部分伤**恰一条** `shield_hit`；J2（DoesntCauseFlash）、N1（HitsShieldAndBody）、N2（BypassShield）**0 cue**；J5 最后 1 点归零仍只一条 shield_hit，无额外 detach/walk cue；M2 冻结 partial 0 cue。
- Foley plan 的 board RNG 抽：`AudioDirector.cs:1800-1805`（`LastFoleyRngHashBefore/After`）。J1/J3 的 hash 变化经 foley-only 记录证为应得；J2/N1/N2 证明无 cue 时 hash 完全相同。这与 R127 作者 probe 的 `foleyOk` 断言一致。
- Mute：所有 Godot 运行均 `--mute`，只证 cue log / 时机 / RNG，不冒称人耳听感。未发现新音频 FAIL。

## 4. 证据、日志与校准记录

### 4.1 主仓官方日志（相对 DSH工作区 `runs/`）

- `w5m3r25mech_m3_800/run.log`：150/0（SHA256 见 §0）；`w5m3r25mech_m3_1280/run.log`：150/0。
- `w5m3r25mech_m2_800/run.log`、`w5m3r25mech_m2_1280/run.log`：142/0。
- `w5m3r25mech_m1_800/run.log`、`w5m3r25mech_m1_1280/run.log`：144/0，digest `9C054AD5209480E2`。
- 命令：`work/r142-chooser-rerun.ps1 -Tag <tag> -Locale en [-Resolution 1280x720 -Wide] -Scene res://src/Dev/{R105W5M3Probe,R49W5M1Probe}.tscn -NoBuild`；M2 用 `work/r142-chooser-rerun-r13data.ps1 -Scene res://src/Dev/R93W5M2Probe.tscn`。先用 `dotnet build PVZGodotZP.csproj --nologo` 产出主机 DLL（exit0），六个 probe 全 `-NoBuild`。

### 4.2 Scratch 日志（相对 `work/w5-m3-review25-mech-r141`）

- `runs/w5r25m3_800a/run.log`：458000 B，SHA256 `0A4D65331BCB039EEF3F41B90F5303D4B51CA912150765C616FA7439CDAB7C37`；review24 H 在 HEAD 复跑 **79 pass / 1 fail**（仅 H1 的旧绝对 RNG 断言）。
- `runs/w5r25m3_800b/run.log`：740851 B，SHA256 `33BBF8F0707DEF4210C8F81772EB90A6721EAD106A95A5289A661D391A649C1D`；H1 校准后 + 新增 J–O，**124 pass / 2 fail**（K3、O2 校准，见 §1.5）。
- scratch build：`scratch-build*.out` exit0 0 error。scratch src 与主仓 HEAD src 1394 文件 SHA256 相同（只多 probe）。

### 4.3 本轮校准（均不是产品 FAIL）

1. **M2 5-2 首跑 `-Locale en` 4 条 CN 文案 FAIL**：官方 `r142-chooser-rerun.ps1` 会注入 `--locale/--lang`，而 R93 probe 的 CN 本地化断言要求默认 locale。该首跑 tag 已被 locale-neutral 重跑覆盖（日志只余 142/0）。同上一轮，用 `work/r142-chooser-rerun-r13data.ps1`（仅删除这两行注入）后双窗 142/0。非产品问题。
2. **H1 的 `rngSame` 过严**（§1.4）：review24 probe 把“部分伤后 RNG 必须完全不变”当断言，未计 shield_hit foley plan；校准为 foley-only 后 PASS，其余状态断言原本就全 PASS。
3. **K3 的 `EatRestartPending` 捕获时点**：bridge 调用返回前已消费 pending；实测视觉/速度/组正确。不是产品问题。
4. **O2 的 body.Clip 预期**：MowDown 下 presentation 走 LawnMoweredZombie overlay（PlantZombieActors.cs:2156-2169）并 return；body.Clip 非活动姿态。不是产品问题。

## 5. 未做 / 证据边界

- 未自然打完整 20 波 / 奖励 / 存档；未跑 validate-data / selftest / golden / capability（不冒称作者声明；本轮未自跑）；未 HD/全屏第三窗；未实声听感。
- 800×600 与 1280×720 wide 的官方 probe 均 fresh 跑；本席新增 J–O 只跑 800×600 一轮；K3/O2 校准后**未**再重跑（其失败已逐项定位为断言错误，涉及的功能断言均在其它条 PASS 或落在同一实测值上）。
- W5 finished replay 仍 deferred（§8.11）；磁力吸 Z22 Ladder 仍 deferred 到 W5-M4 前（§8.12），未修、不声称已修、不计 PASS/FAIL。未重扫 4-1 之前、第四大关或旧全量。
- 仓内最终只新增本文件；无 production/test/data 改动、无 commit。`git status --short` 同期的 REVIEW25 DATA/VISUAL 两文件为其他席产物。

## 6. 最终判定

**PASS — W5-M3 第二十五轮机制 / 音频席（审定 HEAD `922ec69`，首通范围）：新 FAIL=0。** R127 只在盾实际归零（`ShieldHealth<=0 && ShieldType==0`）才 StartWalkAnim 的条件经源码对照、官方 fresh 双窗 150/0 与本席独立 seed 的边界/吃相/pre-beat/冻结/HitsShieldAndBody/Bypass/MowDown 复验成立；部分盾伤现在只扣盾血与阶段图档，不再改 speed/WalkAnimation/WalkFrame/Cursor/Delta/pending，也不产生额外 RNG（除应有的 shield_hit Foley 抽）。R126/R125/R124/R120 无回归。建议 lead 按 FIDELITY_GATES §4 计入本次独立验证结论。
