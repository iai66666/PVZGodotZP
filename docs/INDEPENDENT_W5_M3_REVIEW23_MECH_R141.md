# W5-M3 第二十三轮独立验证 — 机制 / 音频（R141）

> 验证日期：2026-12-25。验证者：fresh w5-m3-review23-mech（只读机制/音频席，未参与W5-M3制作）。Timeline：tree=tree-e9fc03cd373e4dd5，task=w5-m3-review23。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`87473d2e5c7fc386c32a83b325abec68cc66ac8c`（87473d2）。相对上一轮审定的代码基线 bfa87cd（review22 的 HEAD）新增 R125 修复、R125 文档与 review22 三份 docs：`src/Presentation/Actors/PlantZombieActors.cs`（+24）、`src/Data/GameData/almanac.json`（+9/-1）、`src/Dev/R105W5M3Probe.cs`（+60）、W5_M3_R125.md 等。开工 `git status --short` 为空。本席未改 production/test/data、未 commit，仓内只新增本文件。
> 范围：只验 5-3/5-2/5-1 与 R125 近期改动，首通。W5 finished-adventure replay 按 WORLD5_SCOPE §8.11 deferred；磁力吸 Z22 Ladder 按 §8.12 defer 到 W5-M4 前，不阻断 M3、未修、不声称已修，不计 PASS/FAIL。未重扫 4-1 之前或第四大关旧全量。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称源）。证据根 `D:\all\项目\DSH工作区`；本轮 work=`work\w5-m3-review23-mech-r141`。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第二十三轮机制/音频席（HEAD 87473d2，首通范围）：新 FAIL=1，`W5-M3-R23-MECH-01`（中，G2 动画衔接/旧 blend 残留）。请打回修复，本轮不能按机制 PASS 合并。**

| 新FAIL | 严重度/门 | 一句话 |
| --- | --- | --- |
| **W5-M3-R23-MECH-01** | 中（G2 动画衔接；不改伤害/X/RNG） | **R125 已让冻结非吃食破盾四路立即切到 `anim_walk*`、cursor0、groups1/0/0/0；但“冻结前是 pre-beat Attacking(!EatingActive) 假 `anim_laddereat` 姿态”的路径（官方 D 路，本席用黄油 G 与 IceTrap B 两法复现）切入 `anim_walk` 后仍 `HasActiveBlend=true`、`MaxBlendCounter=19`，旧假吃姿势的 blend 快照没有清：此后每宿主 tick 减1、到第19个冻结 tick 才归零。新 walk 的前19t 从旧 `anim_laddereat` 快照渐变，不是源/项目 R112/R114 约定的硬切 blend0。** |

- 官方 fresh 六跑全绿（本席自跑）：R105 M3 141/0 ×2、R93 M2 142/0 ×2、R49 M1 144/0 ×2；Core 1999/0；CoordinateGate/LevelIdGate PASS；`git diff --check HEAD` exit0。**全绿不矛盾**：R125 的 D 检查（R105W5M3Probe.cs:943）只断言 `anim_walk/cursor0/AutoAdvance=false/groups/…`，**没有断言 HasActiveBlend / MaxBlendCounter**，141 项没有覆盖本残留 blend。
- R125 其余修复成立（本席独立真窗复验）：反向同 tick `damage→butter` A3 blend0、等待冻结 A5/A6、非冻结 D2/D3 blend0、放置完成 C4 blend0、吃相 R120 E2/E3 `anim_eat cursor0 blend20→19`、R124/R125 groups 复位、Almanac F2–F8 全部 PASS；音频 shield_hit / ladder_zombie 各恰好一次，无新音频 FAIL。

| fresh 主仓实跑（相对 DSH工作区） | 结果 | 日志 / SHA256 |
| --- | --- | --- |
| runs\w5m3r23mech_m3_800\run.log | **141 pass / 0 fail**，exit0 | 157201B，D0F32B9B1AD79A302121D0B11441FD335D4FC004F88D2D9AF53DF9E37930A983 |
| runs\w5m3r23mech_m3_1280\run.log | **141/0**，exit0 | 156532B，45002DF567CBD9D94B6D23F1026B3591136CED122C9C2688897556B3EDAACE50 |
| runs\w5m3r23mech_m2_800\run.log | **142/0**，exit0 | 635661B，71ED8E0C028ACA84A0F6BC1D14624EEB8AB02EB6BE53C9D71914A086D87A3B34 |
| runs\w5m3r23mech_m2_1280\run.log | **142/0**，exit0 | 635812B，0A6986DB522BB4C0B43191107A5169053132EE63CD6341B38872A4FD6C31EE96 |
| runs\w5m3r23mech_m1_800\run.log | **144/0**，exit0；digest 9C054AD5209480E2 len1068 | 429263B，CC8B06018ED913F7B50C7A1C868A9ED72F093ED45A88B9D95640F23130F16608 |
| runs\w5m3r23mech_m1_1280\run.log | **144/0**，exit0；digest同 | 429276B，8BB9FD4143903D7FCA07A7B239A50DACA298AE161C18D13342D603615A84B1E0 |
| work\w5-m3-review23-mech-r141\core-full-tests.out | **1999 passed / 0 failed / 0 skipped**，exit0 | 334B，22F67765D0F66BD4B2F9072DBED961E85DE46CBAA05FC2DD51C6380E5AE4AA5F |
| ...\coordinate-gate.out / ...\levelid-gate.out | PASS 205 files / PASS 185 files | 8DBEC905EE1A9E4B4E4148A561EBEA7942F9AF18B0DE1EA97AFE52043AB8A42F / 76579964643719C87F33821A6738B909D36AC0159D6234904D00A51D5F59D955 |
| ...\diffcheck.out | exit0，空文件 | 0B，E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855 |

编排 work\w5-m3-review23-mech-r141\run-official.ps1、run-checks.ps1。首个官方 runner 的 build exit0/0 error；该次全量编译汇总显示了 255 warnings（`/clp:ErrorsOnly` 未列明细），随后同命令缓存构建 0 warning/0 error；未发现与 R125 改动相关的 warning 证据。其余五跑 `-NoBuild` 复用同一 Debug DLL。M3/M2 用 `work\r142-chooser-rerun.ps1`，M2 用 `work\r142-chooser-rerun-r13data.ps1`（与上一轮同）。

## 1. 新FAIL详证 — W5-M3-R23-MECH-01（pre-beat 假吃姿态 → 冻结破盾后残留旧 blend）

### 1.1 原版应然

- 源 `Lawn\Zombie.cpp:6871-6874`：`CheckIfPreyCaught` 在 `mZombieAge % aTicksBetweenEats != 0` 时直接 return；`6888-6889` 才 `EatPlant`，`7057` `StartEating()`，`StartEating` `6722-6751` 才 `mIsEating=true` 并 `PlayZombieReanim("anim_laddereat"/"anim_eat", …, 20, 0)`。所以**进食拍之前的窗口里源仍是 walk 姿态的 `anim_ladderwalk`，没有开启/正在渐变一个吃姿态**。
- 源 `Zombie.cpp:8859-8877` DetachShield 非吃分支 `StartWalkAnim(0)` → `6754-6797`（6789-6796 选 `anim_walk`/`anim_walk2`）→ `PlayZombieReanim(..., REANIM_LOOP, 0, 0)` → `Reanimation::PlayReanim` `PvzpLib\Reanimator.cpp:1335-1345`：`theBlendTime > 0` 才 `StartBlend`。源此刻不存在“旧吃姿态 blend”，结果就是**纯 anim_walk 首帧的硬切，blend0**。
- 项目自己也已把离开“假吃姿态”的硬切约定写死：R112（`WalkerComponent.cs:326-327` / `396-397` 置 `ClearWalkBlendPending=true`）与 R114 的探针断言 `HasActiveBlend=false`（R105W5M3Probe.cs:679、728）；R125 文档 §1 也声称 `SeekWalkFrame(..., 0, State.ClearWalkBlendPending)` 为 blend0（意图对，但 D 路没清掉）。

### 1.2 项目实然（file:line）

1. **假吃姿态自己先开了 20t blend**：`WalkerComponent.cs:626-637` 在 walk frame event 把 `Phase=ActorPhase.Attacking`（`EatingActive` 仍 false、`EatRestartPending` false），`ApplyVisualStateCore` 的 Attacking 分支 `PlantZombieActors.cs:2345-2383`（2366-2382）走 `Sprite.SeekEatFrame(State.EatAnimTime, eatSpeed, eatClipOverride)`；`ActorSprite.cs:1129-1131` 因 clip 从 `anim_ladderwalk` 切到 `anim_laddereat` 而 `Body.StartBlend(20)`。本席实测进入该窗口时 `MaxBlendCounter=20 / HasActiveBlend=true`（B1/G1）。
2. **破盾时只置 WalkHardCutPending、没置/没清 fake pose blend**：`ActorInstance.cs:1068` 置 `WalkHardCutPending=true`；`1069-1078` 非吃分支仅 `Phase=ActorPhase.Walking`（`ClearWalkBlendPending` 保持 false；该 flag 只在 R112/R114 的其余假姿态出口被置 true）。R125 新条件 `PlantZombieActors.cs:2210-2212` 命中并调 `ConsumePendingDetachWalkRestart`（`2589-2597`）：`SeekWalkFrame(State.WalkAnimation, State.WalkLocalFrame, 0, State.ClearWalkBlendPending)`。
3. **blendTicks=0 且 clear=false ⇒ 旧 blend 原样保留**：`ActorSprite.cs:868-895` 875-879：`switched && blendTicks>0` 否；`switched && clearWalkBlend` 否；既不 `StartBlend` 也不 `ClearBlend`，旧 `MaxBlendCounter=19 / HasActiveBlend=true` 还在。随后 frozen 分支 `PlantZombieActors.cs:2213-2230`（2225-2228）每 Host.Tick `StepBlendTick()` 把它 1/tick 递减。**所以 clip/cursor/groups 都对，但前19个冻结 tick 的新 `anim_walk` 是从旧 `anim_laddereat` 快照按 19/20→… 渐变的，不是硬切。**

### 1.3 复现（仓外独立真窗，实跑）

- scratch：`work\w5-m3-review23-mech-r141\scratchproj` 从 HEAD 逐文件镜像（assets_local 为指向主仓的 junction，不改主仓/不写生产；主仓仅 docs 报告新增）。探针 `src\Dev\W5Review23M3MechProbe.cs`，runner `work\r142-review23-m3mech-scratch.ps1`。全新 5-3 真实 LevelScene、真 pointer 选六卡 → Battle；`Engine.TimeScale=0`，手动 `rt.Step()`（每步 `Actor.Tick` 会 `SyncVisualFrame`），读前再显式 Sync。非 headless：800x600（可见800x600）与 1280x720-Wide（可见1066x600）。
- **G 黄油 D 路**（seed 2026122539，SUNFLOWER 真种在预设盆 col2 row0，真 SpawnZombieAtForTest Z_22 x330 row0）：
  1. 进入 pre-beat：`Phase=Attacking, EatingActive=false, LadderCarrying=true`，clip=`anim_laddereat` cursor **0.345**，**blend=20/true**（log:1274，seed G1）。
  2. `ApplyButterToActor` → 400 冻结（Sync 后 blend 20→19，clip 仍 anim_laddereat）；再 `ApplyDamageToActor(500, Normal)`＋Sync：shield0/type0/carryfalse、PhaseWalking、EatingActivefalse、WalkHardCutPending已清，clip=`anim_walk`、cursor **0**、AutoAdvance=false、groups **1/0/0/0**（ladder 隐藏、hand/lower 可见）——但 **HasActiveBlend=true, MaxBlendCounter=19**（log:1275，G2 FAIL）。
  3. 之后冻结 tick 每 tick 1 递减（G3：到第 **19** 个冻结 tick 才 `MaxBlendCounter=0 / HasActiveBlend=false`；log:1276）。19t 内显示的是 anim_walk 与旧 anim_laddereat 快照的混合。
- **B IceTrap 同类**（seed 2026122534，SUNFLOWER col2 row1；`IceTrapTicks=400` 与 Ice-shroom 命中后同字段，状态隔离）：B1 blend 20/true；B2 冻结后 19；B3 500 Normal 后同样 clip anim_walk cursor0 但 **blend=19/true**（log:438）；5 个冻结步 B4 已有 active blend、X 不动、IceTrap 400→395（log:439）；thaw 当步（共6个宿主tick后）仍 **blend=13/true**（log:440，B5）。两窗逐项同值（1280d 同号 438/439/440/1275）。
- **官方 D 路同一状态**：`R105W5M3Probe.cs:938-943` 是 butter→500 Normal 的 pre-beat 假姿态，它的 Check 仅要求 `clip/cursor0/AutoAdvance=false/Phase/Eating/RNG/ groups`，**没有 HasActiveBlend / MaxBlendCounter 条件**；官方日志 141/0 不能排除本 FAIL。本席 G 的结果即这条路径的可观察实然。
- **非探针专用 / 首通可达**：5-3 池 35 含 KERNEL_PULT（1/4 黄油，命中 ApplyButter 400t），Ice-shroom 也在池；携梯 Z_22 走到非梯目标（SUNFLOWER 等）在“进入 Attacking 假姿态 → 下一吃拍”的窗口（≤3t，本席 guard=224 时进入）被黄油命中，随后在 400t 冻结中由另一发普通伤害把剩余 500 盾打空，即进入本状态。不需要改私有展示字段制造故障（B 的 IceTrapTicks 是状态隔离字段，与 Ice-shroom 命中同字段，和 review22/R125 同样做法）。

### 1.4 影响 / 修复方向（只读，未改）

- **影响**：盾已离场、手已回 NORMAL 层、clip 已是 anim_walk，但新 walk 的前19个冻结 tick 仍把旧 `anim_laddereat` 姿态（假吃姿势）按旧 blend 快照混入（19→0），源本应立刻纯 anim_walk 首帧（无此旧吃 blend）。属 G2 “状态被打断/拔防具/冻结后不得残留旧 clip/旧 blend”；中等（约0.19s 的冻结内姿态渐变；不改变伤害/速度/X/RNG）。比 R22-MECH-01（约400t 错 clip）范围小，但 R125 自己的“blend0”目标在 D 路未达成。
- **最小修复方向**：在非吃相 LADDER 破盾离开“pre-beat 假吃姿态”时，清除该假姿态的 blend，与 R112/R114 同法：例如在 `ActorInstance.ApplyDamage` 的 ladder shieldDepleted、`!EatingActive` 且原 `Phase==Attacking`（假姿态）分支置 `ClearWalkBlendPending=true`（或由 `ConsumePendingDetachWalkRestart` 识别 body 旧 clip 为 eat/laddereat 且 `!State.EatingActive` 后 `Body.ClearBlend()`/`clearWalkBlend:true`）。**不要无条件清所有 detach 的旧 blend**（源 `PlayReanim` blend0 不重置已有 blend；且 R120 真吃相必须保留 `anim_eat blend20→19`）。修后请在 R125 A–D（尤其 D）补 `!HasActiveBlend && MaxBlendCounter==0` 断言，并重跑三席独立验证。

## 2. R125 其余复验（全部 PASS；新角度）

- **A 反向同 tick 顺序（R125 未测：先 damage 后 butter，中间无 Sync）**：非冻结携梯走 anim_ladderwalk cursor2.777、speed0.79963；`ApplyDamageToActor(500,Normal)` 后（sim）shield0/type0/carryfalse/PhaseWalking，State.WalkAnimation=`anim_walk`、speed0.27388、WalkFrame0/pending=true，CueLog 仅 `shield_hit`；**未停顿立即** `ApplyButterToActor` 同 tick→冻结 Sync：clip `anim_walk` cursor0、AutoAdvance=false、**blend0/false**、groups 1/0/0/0（ladder隐藏 hand/lower可见），Sync 前后 RNG hash 不变（A2/A3，800d:225，1280d:225）。5 冻结步 cursor0/X不动/butter395（A4）；400→0 全 thaw：clip仍 anim_walk、cursor=WalkLocalFrame=.11890、speed不变无二次抽、blend0（A5）；10t 后 X 325.857→324.157、仍 group0（A6）。
- **C 新角度：放置完成本身触发 DetachShield（不是再吃 500 伤害）**：WALL_NUT col2 row2（预设盆）→ Z22 放梯 guard225、10t 后 anim_placeladder cursor2.42；再 step 40 完成：ladder在盘、shield0/type0、LadderClimbActive、carryfalse、WalkAnimation=anim_walk；`rt.Step` 内的 `Actor.Tick` auto-Sync 已消费 pending 并呈现 clip anim_walk、cursor=.11298=WalkLocalFrame、blend0/false、groups1/0/0/0 (C3/C4)；同 tick 后置黄油 400，5 冻结步固定 cursor=.11298、X/Altitude(0)不动、butter395、无旧 anim_placeladder 残留（C5）；thaw 当步 altitude 0→0.8、cursor→.22597、clip 仍 anim_walk、speed不变、无 active blend（C6）。CueLog 在完成 tick 恰一次 `ladder_zombie`。
- **D 非冻结 500 Normal 破盾**（走地、无黄油）：pending 已被 `Actor.Tick` auto-Sync 消费；clip anim_walk cursor0、AutoAdvance=false、**blend0/false**、groups1/0/0/0、speed.32699（普通 .23-.37）；5 awake 步 cursor 跟 WalkLocalFrame、X 326.06→325.04、speed 稳、无任何 blend 重启（D2/D3；800d:857）。
- **E R120 吃相未被 R125 抢走**：真 SUNFLOWER col2 row4、EatingActive=true 后黄油→500 Normal：EatRestartPending 路径得 clip `anim_eat` cursor0 **blend20 active**，仍 Phase Attacking/EatingActive、speed0.79350不变、groups1/0/0/0（E2；800d:1066）；下一步冻结 tick blend19 active、cursor0、butter399（E3:1067）。
- **R124/R125 group 复位**：上述 A/B/C/D/E 全部 `ladder=1(hidden), hand=0, lower=0, upper=0`, hand/lower visible；无回到 group2。
- **Almanac live Z22（独立入口：先开 Index，再 ShowZombie(21)）**：F1 正常打开 Index/tree paused；F2 live `Zombie_ladder_anim_idle`、clip anim_idle、groups **ladder=1 hand=2 lower=2 upper=0 inner=0**、六轨 visible；F3 临时白 additive 物化后 `InlineAdditiveLayerCount=40`，实际 inline draw order **upper=15 < inner=16 < ladder=17 < hand=18 < lower=19**；F4 RGBA：actual vs 清空两组反事实 800 changed **148** bbox 572,232..630,247 alphaChanged0；1280 changed **213** bbox 847,278..916,297 alpha0；套回 R125 source groups 恢复图与实际 **diff0**（两个窗）；截图哈希与 R125 自己 pinned 的 actual/missing 图完全一致（800 `DCAF3F16…`/`73D6BED3…`，1280 `7F238E31…`/`8FBC3D05…`）。F5 切到僵尸0再回21：新 live 重建 groups1/2/2/0 全可见、additive layers0；F6 关闭后 flags false、ActiveInLevelAlmanac null、不暂停、Zombie_ladder ReanimPlayer 计数回 pre-open baseline(0)（强于只查一个名字）；F7 重开→21 又得 groups1/2/2/0 anim_idle；F8 二关又无残留。

## 3. 音频面（独立补测；无新 FAIL）

- 500 Normal 打空携梯盾当步 `rt.Audio.CueLog` 增量为 **恰 `[shield_hit]`**（A2，两窗）：对齐源 `Zombie::TakeShieldDamage` 7615-7621 对 LADDER 的 `FOLEY_SHIELD_HIT`；源 `DropShield` LADDER 分支 7592-7602 只加 Particle、不再 PlayFoley，项目该步也无多余 cue。R125 visual Sync 无额外 cue、RNG hash不变。
- 放置完成步新 cues=**恰一次 `[ladder_zombie]`**（C3，两窗），对齐源 AddALadder 的 `PlaySample(SOUND_LADDER_ZOMBIE)` 直出 sample；之前步不提前响。
- 未确认新音频 FAIL；全部 Godot 跑 `--mute`，仅证 cue 表/时序/数据，不作实声听感 PASS。R125 未改音频；前轮独立 KERNEL/BUTTER FOLEY_THROW 结论本轮未重写。

## 4. 证据索引 / 探针哈希 / 边界

- 独立真窗 **800x600**：`work\w5-m3-review23-mech-r141\runs\w5r23m3_800d\run.log`，364133B，SHA256 `18091AE627384E791BF3DEAE4EDB54FBB16F6ADBDA0D19ADB2CFCF271261F6F4`；`R23M3 SUMMARY tag=w5r23m3_800d pass=61 fail=4`；stdout 失败行 :438-440 (B3/B4/B5)、:1275 (G2)；同文在 stderr 重复于 :1780-1782、:2145。
- 独立真窗 **1280x720-Wide**：`...\runs\w5r23m3_1280d\run.log`，364311B，SHA256 `1EAA5B223B091708305F1623CB172E7E5E94CA269056685055E2D479CD46C09E`；`SUMMARY tag=w5r23m3_1280d pass=61 fail=4`，同号行 :438-440、:1275；两窗数值逐项一致（W0 visible 1066x600, window1280x720）。
- 4 条失败同根：B3（IceTrap pre-beat 破盾后 blend19/true）、B4（5冻结步仍 active blend）、B5（thaw 步 blend13/true），G2（黄油 pre-beat 破盾后 blend19/true）。其余 61 条均 PASS（含 F2–F8、A3–A6、C4–C6、D2–D3、E2–E3、R125 Almanac data）。
- 独立探针源码：`work\w5-m3-review23-mech-r141\scratchproj\src\Dev\W5Review23M3MechProbe.cs` / `.tscn`；runner `work\r142-review23-m3mech-scratch.ps1`。Almanac 截图：`...\runs\w5r23m3_800d\w5r23m3_800d_F_almanac_z22_{actual_source_groups,missing_groups_counterfactual,restored_source_groups}.png` 与 1280d 同名（尺寸/哈希见 §2 F4）。
- **探针校准记录（不采信初版失败为产品）**：800a 首版有 6 FAIL，其中 F1/F6 是探针假设“Battle 后仍有街景 preview”错误（`State(preview)==null`、ReanimPlayer baseline0；preview 进入 Battle 后已退役）；B3-B5/G2 根因初版即存在。800b/800c 的 C3 是漏看 `rt.Step→Actor.Tick→SyncVisualFrame` 已消费 `WalkHardCutPending`（auto-Sync），非产品问题；把 C3 改成断言 clip 已呈 anim_walk 后 800d 只剩上述 4 条同根 FAIL。F 的 NullRef 是 detail 字符串解引用 null preview 的探针错，已去掉。最终只采信 800d/1280d 的 pass61/fail4。
- **已读**：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` §0/§2/§5/§6/§7/§8（含§8.11/§8.12）；`docs/W5_M3_R125.md` 全文 + R105..R124 各轮标题/最终门禁摘要；`docs/INDEPENDENT_W5_M3_REVIEW1..22_MECH_R141.md` 的结论行（1–22 轮 verdict；REVIEW22 全文；REVIEW21 等历史 FAIL 主题）；仓内及常用 work 未找到题述合并文件 `docs/W5_M3_R105-R125.md`，读的是逐轮原文，不伪称读过合并文件。
- **未做/不冒称 PASS**：本席未跑 validate-data / selftest / save-golden / capability（其他席覆盖，官方 runner 的六跑与 Core/gates 是自跑）；未实声听感、未 HD/全屏第三窗；未自然打完整20波或奖励存档；未重扫 4-1 之前 / 第四大关旧全量。W5 finished replay 与磁力×Z22 Ladder 继续 deferred、未修、不计 PASS/FAIL。

## 5. 最终判定

**FAIL — W5-M3 第二十三轮机制/音频席（HEAD 87473d2，首通范围）：新 FAIL=1（W5-M3-R23-MECH-01，中，G2 动画衔接）。** R125 的 clip/cursor/groups/Almanac/音频修复与其余新增路径均复验通过；但 pre-beat 假吃姿态路径冻结破盾后仍残留 `HasActiveBlend=true / MaxBlendCounter=19` 的旧 `anim_laddereat` blend（19 个冻结 tick 才衰减完），不是源/目标的硬切 blend0。请打回修复（清 fake pose blend）并重跑三席独立验证；本轮不能按机制 PASS 合并。
