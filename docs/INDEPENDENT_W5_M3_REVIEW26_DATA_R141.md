# W5-M3 第二十六轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证日期：2026-12-25。验证者：fresh `w5-m3-review26-data`（未参与 W5-M3 制作；只读数据 / 交互 / 预览席）。
> Timeline：`tree=tree-e9fc03cd373e4dd5`；`task=w5-m3-review26`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`45ed176b709a1efeacb89d2bce4d2f05467646a9`（`45ed176`，第 25 轮三席 PASS 后 docs only；代码仍 R127 `922ec69`）。开工 `git status --short` 为空；本席未改 production/test/data、未 commit，仓内只新增本文件（另见同轮 MECH 席产物）。
> 证据根=`D:\all\项目\DSH工作区`（下文相对路径默认此根）；本轮 scratch=`work\w5-m3-review26-data-r141`；原版源=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 范围：只验 **5-3 / 5-2 / 5-1 与 R124–R127 近期改动**，**首通**。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8.11、磁力吸 Z22 Ladder 按 §8.12 **deferred 到 M4 前**，未修、不声称已修、不计 PASS/FAIL。未重扫 4-1 之前或第四大关旧全量。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第二十六轮 数据 / 交互 / 预览席（审定 HEAD `45ed176`，首通范围）：确认 1 个新的产品级 FAIL，新 FAIL = 1（W5-M3-R26-DATA-01）。**

| 新 FAIL | 严重度 | 一句话 |
| --- | --- | --- |
| **W5-M3-R26-DATA-01** | 中–高（G2/G7，数据；5-3 首通可达） | `Z_22 LADDER` 没有 `death` timeline 数据：普通致死不进 `BeginDeath` 的 data-driven 死亡路径，`DeathStarted=false/DeathAnimation=""/DeathRateFps=0`，落到 legacy `Sprite.PlayDeath()` 自动播放，实测 **11.599527 fps**（reanim fps 12 × speed 1），源 `PlayDeathAnim` 应为 `RandRangeFloat(24,30)` fps（36 帧 death 约 1.2–1.5 s，项目约 3.0 s），并缺源无条件的两笔 board RNG（rate 浮点 + `Rand(100)`）。 |

- **R127 本身及相邻跨态复验成立**：fresh 官方六跑全绿（5-3 150/0 ×2、5-2 142/0 ×2、5-1 144/0 ×2 + VALUES 91/0 ×2）。本席独立 scratch 新 seed 的「未冻结 partial 200 → 黄油冻结 → 解冻续走 → 余 300 实际归零」跨态 8+ 条断言全 PASS（`w5r26d_scratch_800b\run.log:3454-3461`）。
- **新 FAIL 不是 R127 的回归**，而是 R105 起 Z_22 数据块缺 `death` timeline 的既有缺口在 25 轮内未被覆盖；用新的「致死同破盾 + 真实时间死亡时钟」角度才暴露。修复前应打回，不能发布 M3。
- 新 FAIL 证据：本席 scratch 真窗 800×600 `w5r26d_scratch_800b\run.log:3674,3676-3677`（两条 FAIL 同根因），最终 SUMMARY `:3678` 为 **158 pass / 2 fail**；主仓生产/test/data 未改。

## 1. 本轮 fresh 主仓官方实跑（本席自跑）

首跑 M3 800 的 runner 内 `dotnet build PVZGodotZP.sln -c Debug` exit0；`runs\w5r26data_m3_800\build.log` 末尾 **0 个警告 / 0 个错误**（84 B，SHA256 `4EB3181568F656636058E2BF82F3D61386CD5ADF597308692AD7FD1725399E26`）。其后五跑 `-NoBuild`。M3/M1 用 `work\r142-chooser-rerun.ps1 -Locale en`；M2 沿用上一轮同口径的 locale-neutral `work\r142-chooser-rerun-r13data.ps1`。

| 探针 / 窗口 | 结果 | 日志（相对 `D:\all\项目\DSH工作区`） / 字节 / SHA256 |
| --- | --- | --- |
| R105 M3 5-3 800×600 | exit0 **150 pass / 0 fail**，SUMMARY `:890` | `runs\w5r26data_m3_800\run.log` / 168102 / `CD0173A0ECE3CB00DD8A0B99B03357CFF9A1D2AD20B307767D209A71B183778F` |
| R105 M3 5-3 1280×720-Wide | exit0 **150/0**，`:890` | `runs\w5r26data_m3_1280\run.log` / 167375 / `7DD5794E8A1C505678F0CE449E44A3C50708A8A685498B953F15FF6CCE2548E5` |
| R93 M2 5-2 800×600 | exit0 **142/0**，`:3318` | `runs\w5r26data_m2_800\run.log` / 634855 / `5635E3510103A90E942BAEBCC8A6BB132A4F5D4D2790625FBFFD4A7F6E1A922B` |
| R93 M2 5-2 1280×720-Wide | exit0 **142/0**，`:3326` | `runs\w5r26data_m2_1280\run.log` / 635827 / `4AE9AD87E19299A5213950D00DEA1E931CBCA90F99EF35EF75F35EE2F448EE8C` |
| R49 M1 5-1 800×600 | exit0 **144/0**，`:2414`；VALUES **91/0** `:536` | `runs\w5r26data_m1_800\run.log` / 428412 / `DC286FBEC210DEC5D576F76562A1CE55E5E8BA63032F564B0DADAFAB1EFC0A78` |
| R49 M1 5-1 1280×720-Wide | exit0 **144/0**，`:2414`；VALUES **91/0** `:536` | `runs\w5r26data_m1_1280\run.log` / 428752 / `107BF20C45D5E10A9C73026F3FC7387202D079DC9AD54B656C4828C23B992004` |

### 1.1 5-3 数据 / 预览 / 选卡（800 行号；与上一轮同一 probe/断言）

- `:16`：`5-3 data v3 roof rows5 playable0..4 cap levelScene index43 area5 sub3 chooser10 required6 pool35`（schema3/capTrue/index43/terrain roof-5/pool35）。
- `:17`：pool35 = 5-2 pool34 + KERNEL_PULT；COFFEE_BEAN 不在 pool；reward COFFEE_BEAN / next 5-4。
- `:18`：allowed 仅 NORMAL/CONE/LADDER；20 波，flag 9,19；LADDER intro 恰为 10,19。
- `:19`：roof intro 8380 / 5 keyframes / house PLAYERS_ROOF / street `[Z_01,Z_02,Z_22]` / capacity10 / chooseyourseeds / noDave；music grazetheroof；background5；slots6；15 预置花盆 cols0..2。
- `:79`：真实 intro street preview **9 只**：`Z_01x6(c=41),Z_02x2(c=17),Z_22x1(c=4)`（含 LADDER 预览，无旧错误类型）。
- `:250`：真实 5-3 首通到达 Chooser，pool35 含 KERNEL_PULT、无 COFFEE_BEAN，required6/cap10、3 列屋顶预置规则。
- `:688/:778/:780/:844/:857` 起：R127 适配后的旧回归（R113/R120/R121/R125/R126）均在 fresh 150/0 内。
- 5-1 双窗 VALUES 同值：`potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`（`w5r26data_m1_800\run.log:536`；1280 同号同值）。

## 2. 本轮新角度：仓外 scratch（新 seed 族，800×600 真窗）

- scratch：`work\w5-m3-review26-data-r141\scratchproj` 从上一轮 DATA scratch 克隆；**891 个非编译产物 `src` 文件逐一 SHA256 与主仓 HEAD 相同**（差异 15 个仅在 `src\Core\bin`、`src\Core\obj` 编译产物；测试源码同 HEAD，另加本席 scratch 测试）。只改 scratch，未改主仓。
- 本席把上一轮 probe 的全部 seed 从 `20261229xx` 平移为 **`2026123000..2026123055` 新 seed 族**，再新增两个 case（seed 2026123061/3062）：A 未冻结 partial→黄油冻结→解冻→余盾实际归零；B partial→同一击破盾+致死。`W5Review25DataProbe.cs`（scratch 中沿用文件名）SHA256 `B3B1DD11DE7BC628AA87F6337DE4C4BBDE7A2887D3C681AC83841D1B053E740B`；runner `work\w5-m3-review26-data-r141\run-scratch.ps1` SHA256 `C7EA90BAAD94E0D500DCD12BE4C665AF81D63C60787DC1AFFF8C4AE48FA4B0D5`。
- 最终日志：`work\w5-m3-review26-data-r141\runs\w5r26d_scratch_800b\run.log`，**822703 B / SHA256 `EC170AD2269A06639E684A6C4CE5952A5246D90AD0E5185E3D0C03C814F5D5B7`**；`:3678` SUMMARY **158 pass / 2 fail**。2 条 fail 全部为同一新 FAIL 的两条断言（`DeathStarted/DeathTimeline` 与 `DeathRate/RNG`），没有其它 fail。仅 800×600 一轮，未跑 1280 scratch（官方双窗已跑）。

### 2.1 通过：R127 跨态（新 seed 2026123061，`R26PartialButterThawFinal`，日志 `:3454-3461`）

- Z22 row0 携梯盾 500、pre speed `0.8005994`，frame/frac/local `2/0.7805557/2.7805557`，delta `-0.49717546`，body cursor `2.7805557`，groups `1/2/2/0`。
- unfrozen partial 200 `DoesntCauseFlash` → shield300/type3/carry；speed/WalkAnimation/WalkFrame/WalkFrameCursor/WalkLocalFrame/WalkDeltaX/pending **全部不变**，body `anim_ladderwalk` cursor 同 pre。
- 随后真实 `ApplyButterToActor` → Immobilized/butter400，speed 与 cursor 保持，auto=False，groups1/2/2/0；3 个冻结 Step 后 butter397、cursor仍 `2.7805557`。
- 解冻（counter=1 → Step）：speed 不变、clip 仍 `anim_ladderwalk`、cursor `2.7805557→3.1281252`（从冻结前游标续走，不回 0），groups1/2/2/0。
- 再打余 300 Normal → 实际归零：shield0/type0/carryfalse、PhaseWalking、`anim_walk` cursor0 blend0/activeFalse、speed→`0.3355101`、groups1/0/0/0；下一 active tick cursor `0.1456572`。**R127 partial 不误触 detach、归零仍正常 StartWalkAnim 的跨态连续性成立。**

### 2.2 FAIL：Z22 普通致死缺 death timeline（seed 2026123062，`R26PartialThenLethalBreak`）

**实测（`w5r26d_scratch_800b\run.log`）**：

- `:3674` FAIL：partial 100 后 shield400/type3/carry、PhaseWalking，`anim_death` 之前状态正常；再 `ApplyDamageToActor(handle, 1_000_000, Normal)` → `died=True alive=False phase=Dying shield=0/0 carrying=False DeathStarted=False DeathAnimation="" DeathTicks=0 DeathAnimationTicks=0 clip=anim_death walkField=anim_walk cursor=0`。
- `:3676` FAIL：`hasDeathDef=False deathStarted=False deathAnimation='' deathRate=0 deathTicks=0 deathAnimTicks=0 clip=anim_death`（`Definition.Death==null`，`DeathRateFps=0`）。
- `:3677` PASS（反证 legacy 自动路径）：`clip=anim_death auto=True reanimFps=12 bodySpeed=1 measuredFps=11.599527 elapsedMs=500 cursor=0->5.7997637 hasDeathDef=False alive=False remove=False`。即 `Engine.TimeScale=1` 运行 30 帧（500 ms）期间 body 仅以 **11.599527 fps** 自动前进；这正是 `ReanimDefinition.Fps=12.0 × body.Speed=1`，不是源 24–30 fps。
- `:3678` SUMMARY `pass=158 fail=2`。

## 3. 新 FAIL 详证 — W5-M3-R26-DATA-01：Z_22 LADDER 缺 `death` timeline，死亡走 12 fps legacy 自动播放且缺源死亡 RNG

### 3.1 数据 / 项目链（file:line）

- `src\Data\GameData\actors.json:13621` 起的 `Z_22` 定义有 `reanim.death="anim_death"`（`:13731`，Zombie_ladder 含 anim_death 96..131 = 36 帧），但整个 Z_22 对象**没有顶层 `death` 对象**（对象 keys 实测：`actorId, kind, visualRootOffset, legacyId, legacyIndex, displayNameKey, health, damage, speed, speedMin, speedMax, attackInterval, projectile, muzzle, walk, idle, reanim, attachment, appearance, components, status, evidence, mowerSquash, melee, ladder, damageStates, armorAppearance`）。同文件已实现的 `Z_01`/`Z_02` 均有 `death` 对象（`animation/alternativeAnimation/waterAnimation/rateMin 24/rateMax 30/...` 等）。
- `src\Actors\ActorDefinitions.cs:370`：`public DeathDefinition? Death { get; set; }`（可空）；`ActorInstance.cs:411` `HasOriginalDeathTimeline => Definition?.Death is not null`。
- `src\Actors\ActorInstance.cs:1520-1547` `BeginDeath`：`if (Definition.Death is not { } death) return;` 在 `DeathStarted=true`（`:1549`）、速率 roll（`:1553-1555`）、`Rand(100)`（`:1559`）、`DeathAnimation`/`DeathTicks` 初始化（`:1567-1572`）之前直接返回。于是 Z22 的 `DeathStarted=false/DeathAnimation=""/DeathRateFps=0/DeathTicks=0`。
- `src\Presentation\Actors\PlantZombieActors.cs:2171-2182`：`if (State.Definition.Death is not null && State.DeathStarted) SeekDeathFrame(...)` 否则 **`Sprite.PlayDeath()`** legacy 分支。
- `src\Presentation\Actors\ActorSprite.cs:1145-1156` `PlayDeath(speed=1)`：`PlayBody(_visual.Death, false, speed)`；`ActorSprite.cs:773-793` `PlayBody` 置 `Body.AutoAdvance=true`、`TryPlay(animation, loop=false, speed=1)`。`assets_local\generated\startup_slice\reanim\json\Zombie_ladder.json:16` `"fps": 12.0`；`anim_death` 36 帧 ⇒ 36/12 = **3.0 s**（源 36/24..30 = **1.2–1.5 s**）。
- 动态实测与上述链逐项吻合（§2.2）：`DeathStarted=false/deathRate=0`、`body.AutoAdvance=true`、`reanimFps=12/bodySpeed=1`、500 ms 真实时间 cursor `0→5.7997637`（11.599527 fps）。

### 3.2 源应然（`PvZ-Portable/src/Lawn/Zombie.cpp`）

- `Zombie.cpp:8908-8916` `PlayDeathAnim` 只先排除 DYING/BURNED/MOWERED 及无 `anim_death` 轨；LADDER（ZOMBIE_LADDER）没有专属特例。
- `:8981-9014` 普通分支（LADDER 走 else）：`aDeathAnimRate = RandRangeFloat(24.0f, 30.0f);`。`:9016-9017` 无条件 `int aDeathAnimHit = Rand(100);`（即使无 `anim_death2` 也抽）。`:9034` `PlayZombieReanim("anim_death", REANIM_PLAY_ONCE_AND_HOLD, 20, aDeathAnimRate);`。
- `:8957` 先 `StopEating()`、`:8959-8962` 仍带盾时 `DropShield(1U)`（R127 的 DetachShield/StartWalkAnim 顺序在 `TakeShieldDamage→DropShield` 已对齐，非本条问题）。
- 因此 Z22 普通致死（5-3 首通：allowed Z_22、intro 10/19，持盾/破盾后普通伤害致死均可自然到达）源应：死亡速率 **24–30 fps 随机**、耗时约 **1.2–1.5 s**，并消耗 **rate 浮点 + Rand(100)** 两笔共享 board RNG。项目：固定 12 fps、约 3.0 s、**0 笔死亡 RNG**。
- 影响：① 可见死亡动画比原版慢约 2–2.5 倍；② 共享 RNG 流少抽 2 笔，会改变之后同帧/后续的随机（如其它植物/僵尸抽速、黄油等），是玩法级偏差非纯观感；③ `DeathStarted/DeathTicks/DeathRateFps` 未建立，源 data-driven 死亡时间线的下落音效等副产也未启用。

### 3.3 可达性 / 为何前 25 轮没抓到

- 5-3 首通 allowed 为 Z_01/Z_02/Z_22，intro LADDER 10/19，Z_22 health500 + 盾500，任何普通/爆炸/小推车致死都会走 `PlayDeathAnim` 等价路径；不是 deferred 的磁力×Ladder，也不是需要非首通/改数据的 fixture。本次动态由真实 5-3 Battle、真实 `rt.Step`、真实 `ApplyDamageToActor` 触发，属于首通可达。
- R105W5M3Probe 对 Z22 的死亡只检查过「死后再 6 Step hand/lower/ladder 轨隐藏」和组复位/死亡清除（前轮 README），没有 `anim_death`/`DeathStarted`/速率/RNG 任一断言（本席 grep `R105W5M3Probe.cs` 的 `anim_death` 为 0 命中）。前 25 轮 DATA 的新角度集中在 R127 partial、冻结 blend、吃相、断头/爬梯等，未检查 Z22 普通致死的 death timeline 数据。

### 3.4 修法方向（供 R128，本席未改码）

- 给 `actors.json` Z_22 补 `death` timeline（仿 Z_01 的 data-driven death：`animation=anim_death`、`animationFrames=36`、`rateMin=24`、`rateMax=30`、`alternativeAnimation` 按 Z22 reanim 实有轨（无 anim_death2 则空）、`alternativeThreshold`、`fallingSoundCue/fallingSoundTime` 等源字段）；不要把 `reanim.death` 当成已足够。
- 补动态 pin：fresh Z22 carrying（未吃/持盾或已破盾）被 Normal 致死 → `DeathStarted=true`、`DeathAnimation=anim_death`、`DeathRateFps∈[24,30]`、`DeathTicks` 在真实时间推动、`DeathStarted` 后释放期轨、死亡 RNG 抽数（rate + Rand100）与源同序；并回归本条 R127 partial→lethal 路径。

## 4. 未做 / 限制（不写成 PASS）

- 未自然打完整 20 波/通关奖励/存档；未跑主仓 `dotnet test` 全量、validate-data、selftest、golden、capability、CoordinateGate/LevelIdGate（本轮不计这些为 PASS 证据）；未 HD/全屏第三窗；未实声听感（全部 `--mute`）。
- scratch 新角度只跑 800×600 一轮（不冒称双窗）；官方 6 跑双窗全绿。scratch 新 Core 边界测试文件已写但**未运行**，不计 PASS。
- R127 的官方 150/0 fresh（含 R120/R121/R125/R126 回归）和 scratch 跨态 PASS 均不能抵消新 FAIL：按 FIDELITY_GATES §4 有新 FAIL 即打回，需修后重走三遍独立验证。
- W5 finished-adventure replay（§8.11）与磁力吸 Z22 Ladder（§8.12）继续 deferred，未修、未声称已修、不计 PASS/FAIL。

## 5. 最终判定

**FAIL — W5-M3 第二十六轮 数据 / 交互 / 预览席（审定 HEAD `45ed176`，首通范围）：新 FAIL = 1（W5-M3-R26-DATA-01，中–高，G2/G7）。** R127 的「仅实际归零才 DetachShield/StartWalkAnim」及 partial→butter→thaw→归零跨态复验成立，官方六窗 fresh 全绿、数据/预览/选卡行正常；但 Z22 LADDER 普通致死缺 `death` timeline，项目以 legacy 12 fps 自动播放（实测 11.599527 fps / 500 ms）而非源 `RandRangeFloat(24,30)` fps + `Rand(100)`，应补数据并加动态 pin 后重走三遍独立验证。主仓只新增本报告，未改 production/test/data、未 commit。
