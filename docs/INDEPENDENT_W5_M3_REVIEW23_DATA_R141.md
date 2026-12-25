# W5-M3 第二十三轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m3-review23-data`（未参与 W5-M3 制作；只读数据 / 交互 / 预览席）。Timeline：`tree=tree-e9fc03cd373e4dd5`；`task=w5-m3-review23`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`87473d2e5c7fc386c32a83b325abec68cc66ac8c`（`87473d2`，R125）。开工 `git status --short` 为空；本席未改 production/test/data、未 commit，仓内只新增本文件。仓外证据根=`D:\all\项目\DSH工作区`（下文相对路径默认此根）；本轮 scratch=`work\w5-m3-review23-data-r141`；原版源=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 范围：只验 **5-3 / 5-2 / 5-1 / R121–R125 近期改动**，**首通**。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8.11、磁力吸 Z22 Ladder 按 §8.12 **deferred 到 M4 前**，不阻断 M3、不计 PASS/FAIL、未声称已修。未重扫 4-1 之前或第四大关旧全量。
> 已读：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` 关键范围/§8.11/§8.12；`docs/W5_M3_R105.md`–`W5_M3_R125.md` 结论、历史更正与 deferred；`INDEPENDENT_W5_M3_REVIEW1..22_{DATA,MECH,VISUAL}_R141.md` 结论/FAIL 表（R22 DATA 全文、R19–R22 视觉/机制相关段）；本轮现场重读源 `Zombie.cpp:2898-2910,6722-6752,6754-6797,6824-6902,8818-8887`、`Reanimator.cpp:1335-1345`、`ReanimationLawn.cpp:264-335`，项目 `PlantZombieActors.cs`、`ActorSprite.cs`、`ReanimPlayer.cs`、`WalkerComponent.cs`、`LadderComponent.cs`、`AlmanacOverlay.cs`、`almanac.json`。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第二十三轮 数据 / 交互 / 预览席（审定 HEAD `87473d2`，首通范围）：新 FAIL = 1，`W5-M3-R23-DATA-01`（低–中；G2 状态被打断后的旧 blend 残留）。**

| 新 FAIL | 严重度 | 一句话 |
| --- | --- | --- |
| **W5-M3-R23-DATA-01** | **低–中（G2；仅表现层旧 crossfade，不改战斗判定/RNG）** | R125 的 D 路（Z22 携梯在非搭梯目标上的 pre-beat `Attacking && !EatingActive` mock pose，先黄油/冻结再 500 破盾）只切到了 `anim_walk` cursor0，**没有清掉 pre-beat 假吃姿势留下的 19t 活动 blend**。真窗双窗实测立即 `MaxBlendCounter=19/HasActiveBlend=True`，5 个 frozen Step 后仍 `14/True`；A/B/C 三路均 `0/False`。源 `DetachShield` 非吃食分支 `StartWalkAnim(0)` 从此前无 blend 的 walk 切到新 walk，应为 0/False；这是 R125 四路“立即 anim_walk cursor0/blend0”中唯一未达到 `blend0` 的一路。 |

- **R125 的 clip / cursor / mask 部分确实修好，Almanac 数据修也成立**：fresh 官方 R105 5-3 双窗各 **141/0**，R93 5-2 双窗（locale-neutral 同前口径）各 **142/0**，R49 5-1 双窗各 **144/0**；本席独立主菜单 Almanac 真窗双窗各 **23/0**（groups/order/RGBA/关闭无残留/二次重开全 PASS）。**但官方 141 项没有对 A–D 断言 `MaxBlendCounter/HasActiveBlend`；全绿不能排除本条。**
- 其余本轮 fresh 门禁：Core **1999/0/0**；隔离 validate-data exit0 `levels=50 ... crossIssues=0`；独立 5-3 数据重算 **20/0**；CoordinateGate/LevelIdGate PASS；capability current；`git diff --check` exit0。详见 §3。
- 磁力×Z22 与 finished replay 继续 deferred，未改未声称。本席因此只对数据/交互/预览席判 **FAIL（新 FAIL=1）**；按 FIDELITY_GATES §4 须修此条并重走三席。

## 1. 新 FAIL — W5-M3-R23-DATA-01：R125 D 路 pre-beat 假吃姿势的 blend19 残留，未到 blend0

### 1.1 直接实测（fresh 双窗，仓外只加打印、不改断言/时序）

入口：复制当前 HEAD 的 `src` 到本席仓外 scratch `work\w5-m3-review23-data-r141\scratchproj`，只在**仓外副本** `src\Dev\R105W5M3Probe.cs` 的 R125 A–D 段加 `GD.Print($"R23E_IMM ...")` / `R23E_AFTER5 ...`（均为 `Body.MaxBlendCounter/HasActiveBlend` 只读打印），其余断言、调用顺序、步数均保持 R125 原样。真实窗口 `--mute`、800×600 与 1280×720-Wide 各跑一次，两次均 exit0、原探针 **141/0**、无 FAIL：

- 800：`work\w5-m3-review23-data-r141\runs\w5r23e_behavior_800b\run.log`（171514 B，SHA256 `1037C3A5FD8101A4B9AB18AB15644BC8B922909E6D5F13A21433852ED53CC7CA`）。
- 1280：`work\w5-m3-review23-data-r141\runs\w5r23e_behavior_1280\run.log`（170685 B，SHA256 `EC07E1ECC66D92E4AB36014085EF8454B3DD4C687F027C35B4797A387EFF0C58`）。

两窗数值逐字相同（800 log `:817-850`、`:855`；1280 log 同行号）：

| R125 路 | 立即 Body clip / cursor / AutoAdvance（原断言 PASS） | **立即 `MaxBlendCounter/HasActiveBlend`** | 5 个 frozen Step 后 | 源应然 | 判 |
| --- | --- | --- | --- | --- | --- |
| A Walking + 真黄油 + 500 | `anim_walk` / 0 / false（groups1/0/0/0） | **0 / False** | **0 / False** | 0 / False | PASS |
| B Walking + IceTrap400 + 500 | `anim_walk` / 0 / false（groups1/0/0/0） | **0 / False** | **0 / False** | 0 / False | PASS |
| C PLACING+10t 黄油 + 500 | `anim_walk` / 0 / false（groups1/0/0/0） | **0 / False** | **0 / False** | 0 / False | PASS |
| **D pre-beat `Attacking && !EatingActive` 黄油 + 500** | `anim_walk` / 0 / false（groups1/0/0/0） | **19 / True** | **14 / True**（逐 frozen tick 19→14） | **0 / False** | **FAIL** |

摘录（800b）：
```text
R23E_IMM A blend=0/False
R23E_IMM B blend=0/False
R23E_IMM C blend=0/False
R23E_IMM D blend=19/True
R23E_AFTER5 D current=14/True imm=14/True
R105M3 SUMMARY tag=w5r23e_behavior_800b wide=0 pass=141 fail=0
```

R125 官方断言 A–D 的原文只查 clip/cursor/AutoAdvance/groups/状态/RNG（fresh 官方 `runs\w5r23data_m3_800\run.log:843` 的 detail 也无 blend），**从未断言 `MaxBlendCounter==0` 或 `!HasActiveBlend`**；所以官方 141/0 与本条不矛盾。R125 报告把四路总结为 `cursor0/blend0`，实测只有 A/B/C 的 blend 是 0；**D 的 blend0 不成立**。

### 1.2 源应然：此时应是普通 walk 的 hard cut，不应有旧假吃 blend

- `源/Lawn/Zombie.cpp:8846-8877` `Zombie::DetachShield()`：LADDER 先恢复 outerarm group；`mIsEating` 才 `PlayZombieReanim("anim_eat", LOOP, 20, 0)`；非吃食 `StartWalkAnim(0)`。D 的 `State.EatingActive=false`（`mIsEating=false`），走 `StartWalkAnim(0)`。
- `源/Lawn/Zombie.cpp:6754-6797` `StartWalkAnim` → `PlayZombieReanim("...", LOOP, theBlendTime=0, 0)`；`源/PvzpLib/Reanimator.cpp:1335-1345` `PlayReanim` 只有 `theBlendTime>0` 才 `StartBlend`，blend0 不新建 blend。源在此前真实处于携梯步行 `anim_ladderwalk`（spawn 的 `StartWalkAnim(0)` 亦 hard cut，无活动 blend），故 D 后应为 `anim_walk` frame0、**`MaxBlendCounter=0/HasActiveBlend=false`**。
- `源/Lawn/Zombie.cpp:6866-6875,6824-6902` `CheckIfPreyCaught()` 只在全局 eat beat（`mZombieAge % aTicksBetweenEats==0`）才 `EatPlant→StartEating`；beat 之前的窗口源**没有**把身体切到 `anim_laddereat`，身体仍是 `anim_ladderwalk`。所以源在 D 的同一时刻不存在“旧假吃姿势→walk”的合法 20t crossfade。

### 1.3 项目链路（根因）

1. 项目的 pre-beat `Attacking && !EatingActive` 是已登记的 pose 近似：`src\Actors\WalkerComponent.cs:618-637` 在 `_ground` frame event 上提前设 `Phase=Attacking` 并 `AdvanceEatReanim`（注释称“Attacking pose approximation”）。它经 `ActorSprite.SeekEatFrame`（`src\Presentation\Actors\ActorSprite.cs:1124-1132`）对 `anim_laddereat` 执行 `Body.StartBlend(20)`，形成 **D 旧假吃姿势的活动 20t blend**。
2. R125 在 `src\Presentation\Actors\PlantZombieActors.cs:2201-2212` 于 frozen early-return 前新增条件（仅 Z22、shield≤0、Walking、非 PLACING、非 EatingActive）调用 `ConsumePendingDetachWalkRestart()`；`PlantZombieActors.cs:2589-2597` 内是 `Sprite.SeekWalkFrame(State.WalkAnimation, State.WalkLocalFrame, 0, State.ClearWalkBlendPending)`，随后 `State.ClearWalkBlendPending=false`。
3. 但 D 的 `State.ClearWalkBlendPending` 是 **false**：它只在另一条 R112 pre-beat“已有梯子→切回 walk”路径被置 true（`src\Actors\LadderComponent.cs:54-60`）；DetachShield 的非吃食路径（`ActorInstance.cs:1057-1078` 等）没有置它。
4. `ActorSprite.SeekWalkFrame`（`ActorSprite.cs:868-894`）只在 `switched && blendTicks>0` 时 `StartBlend`，或 `switched && clearWalkBlend` 时 `ClearBlend()`；**blendTicks=0 && clearWalkBlend=false 时既不开始也不清零**。`PlayBody→TryPlay→ReanimPlayer.Play`（`ReanimPlayer.cs:402-431`）只重置 cursor/loop/speed，**不动 `_trackBlends/_hasActiveBlend`**。所以旧的假吃 blend 原封不动留到新 `anim_walk` 上。
5. 随后 frozen 分支 `PlantZombieActors.cs:2225-2229`（R117/R118 的通用冻结 blend 时钟）按每个新 Host.Tick 对 `HasActiveBlend` 调 `StepBlendTick()`，于是 D 的 19 在 5 个 frozen Step 中降到 14；`ReanimPlayer.cs:1414-1427,1513-1533` 的 blend 正是 Drawing 插值使用的活动状态，非零 `MaxBlendCounter` 意味着仍从旧的 `anim_laddereat` 假姿势快照向 `anim_walk` crossfade（`ReanimPlayer.cs:745-755` 的 `TryApplyBlend`）。

### 1.4 可达性 / 影响 / 严重度

- **可达且5-3首通自然路径内**：Z22 携梯走向非搭梯目标（OFFICIAL D 用 col2 row3 的 FLOWER_POT+SUNFLOWER，fresh 自然走到 pre-beat，guard=220，旧 fake clip `anim_laddereat` cursor0.345、EatingActive=false）本就会先进入该 fake pose；它可被 BUTTER/ICE 冻住，随后在同一窗口被破盾（官方 D 的 黄油→500 Normal 就是此场景；真实 100Hz tick 还可在伤害同一 tick 后补黄油，presentation 一样走 frozen 前消费）。
- **影响仅表现层**：clip/cursor 已经切到 `anim_walk` cursor0、状态 groups/生命/RNG 不因此错；但玩家会在这 19 个 100Hz 帧窗口看到旧 `anim_laddereat` 假姿势参与插值，随后才纯 `anim_walk`，与源从携梯步行到新 walk hard cut 的 0 blend 不一致。故列 **G2 产品级 FAIL（低–中）**，不是 OBS；不改战斗命中/RNG，不把它夸成高严重度。
- 与 R120/R125 的“真吃食 DetachShield→anim_eat blend20”不同：那是 `EatingActive=true`，应先 `ConsumePendingEatRestart`，R120 的 20t blend 必须保留。本 FAIL 仅指 D 的 `EatingActive=false`“假吃 pose”在 R125 新分支中留下的旧 blend。

### 1.5 修复方向（只读建议，本席未改）

- 在 DetachShield LADDER 非吃食（`wasEating=false`）打断“pre-beat 假 Attacking pose”时，把该 **近似姿势** 的旧 blend 按 hard cut 清掉，例如在 `ActorInstance` 产生 `WalkHardCutPending` / `Walker.StartWalkAnim(blend0)` 的该路径同步置 `ClearWalkBlendPending=true`，或让 `ConsumePendingDetachWalkRestart` 仅在“当前视觉仍是 pre-beat 假 anim_eat/laddereat”这一情形传 `clear=true`；**不可全局 ClearBlend**，否则会误伤源 `PlayReanim(blend0)` 有意保留的真实旧 blend。已有 R112 pre-beat 梯入口的做法（`LadderComponent.cs:54-60`）是现成参照。
- 给官方 R105 的 R125 A–D 各增加两条（或一条组合）pin：立即 `r125XBody.MaxBlendCounter==0 && !HasActiveBlend`，以及 5 个 frozen Step 后仍 `0/false`；并加 R120/R121 真正 EatingActive 的 blend20 正控不能回归。

## 2. R125 Almanac 数据修复与独立主菜单复验（通过）

### 2.1 数据 / 调用链已读到
- `src\Data\GameData\almanac.json:2823-2829`（Z22 LADDER_ZOMBIE）：`liveShieldTrackPrefixes=["Zombie_ladder_1"]`、`liveOverShieldTrackPrefixes=["Zombie_outerarm_hand","Zombie_outerarm_lower"]`；仅 Z06 ScreenDoor 与 Z22 两僵尸条目有这两组 live 字段。
- `src\UI\Menus\AlmanacOverlay.cs:916-934`：detail live `AddLivePlayer` 后在两列表非空时 `SetShieldGroupTracks(Expand(...), Expand(...))`；`AlmanacCatalog.Embedded.GetZombie(21)` 真窗读到 `liveShield=[Zombie_ladder_1] liveOver=[Zombie_outerarm_hand,Zombie_outerarm_lower]`。
- 源 `Zombie.cpp:8818-8844` AttachShield 的 Ladder 分支与轨名：`Zombie_ladder_1`→SHIELD，`Zombie_outerarm_hand/lower`→OVER_SHIELD，其余 `Zombie_ladder_outerarm_upper/innerarm_hand2`→BASE。

### 2.2 fresh 官方真窗（在 5-3 关卡内 Almanac，R125 新增 pins；800/1280）
取自本席 fresh `runs\w5r23data_m3_800\run.log:165,169,172` 与 `..._1280\run.log:165,169,172`（均 PASS）：
- live `type=21`、`clip=anim_idle`、tree paused、全轨 visible；groups `ladder=1 hand=2 lower=2 upper=0 inner=0`；实际 additive 物化序 `upper15 < inner16 < ladder17 < hand18 < lower19`。
- 同帧源组 vs 临时清空缺失组反事实：800 **changed148** bbox `(572,232)..(630,247)`、1280 **changed213** bbox `(847,278)..(916,297)`，均 `alphaChanged=0`；恢复源组后与实际 **0 diff**。
- 关内 Close：`open=False active=False paused=False liveResidue=False previewGroups=(1,2,2,0) preview=True`（两窗），无残留且不污染底层5-3预览。

### 2.3 本席新角度：真实 **MainMenu** Almanac，而非关卡内入口
入口：`work\w5-m3-review23-data-r141\run-scratch.ps1` → 仓外 scratch 工程（镜像主仓 HEAD src，仅额外 `src\Dev\W5Review23DataProbe.cs/.tscn`；不改主仓）；真实 `MainMenu.tscn`、新 profile `Level=43, Language=en, SeenZombies=all, AdventureFinished=false`，调用真实 `OpenAlmanac(false)` → `ShowZombie(21)`，两窗独立。两条新角度：**主菜单入口 + Close 后重开两次**、**在同一 live player 上先实际读、再清组反事实、再恢复源组**（同时保留 profile 自然可见列表 `[0..21]`）。

| 检查（本席 scratch，800×600 与 1280×720-Wide） | 800 实测 | 1280 实测 |
| --- | --- | --- |
| 日志 / SUMMARY | `...\runs\w5r23d_800b\run.log` **23 pass / 0 fail**，exit0，SUMMARY `:170` | `...\runs\w5r23d_1280\run.log` **23 pass / 0 fail**，exit0，SUMMARY `:175` |
| 自然可达 / 真实打开 | MainMenu Idle→OpenAlmanac active=True；VisibleZombies `[0..21]` 含21 | 同 |
| detail live | `_liveClip` 子节点恰1个 ReanimPlayer；clip `anim_idle`；ladder/hand/lower/upper/innerHand2 全 visible | 同 |
| 实际 groups | `ladder=1 hand=2 lower=2 upper=0 innerHand2=0 body=0` | 同 |
| 实际绘制序（临时白 additive，随后恢复 appearance；恢复后 baseline 0 diff） | `upper=15 innerHand2=16 ladder=17 hand=18 lower=19` | 同 |
| 同帧 actual R125 vs 清空两组旧缺失反事实 | **changed=168**，bbox `(573,230)..(631,246)`，alphaChanged=0 | **changed=238**，bbox `(847,277)..(917,296)`，alphaChanged=0 |
| 恢复确切源组 vs actual | **changed=0 / alphaChanged=0**（整帧 RGBA 相同） | 同 |
| Close（真实主菜单） | ActiveAlmanac=null、ladder-name live/queued 计数0、menu in tree、tree unpaused；再等4帧仍0 | 同 |
| Close 后第二次 Open→ShowZombie21 | active=True；detailPlayers=1（非旧 body）；clip=anim_idle；groups=`1/2/2/0`；再 Close 后 liveCount0 | 同 |

截屏：`work\w5-m3-review23-data-r141\runs\w5r23d_800b\` 与 `...\w5r23d_1280\`，各五张（actual_A/actual_B 均同 SHA，actual_source_groups、missing_groups_counterfactual、restored_source_groups；restored 与 actual 同 SHA）：

| 文件（前缀 `w5r23d_800b_`） | 大小 | SHA256 |
| --- | ---: | --- |
| `almanac_z22_actual_A.png` / `actual_B.png` / `actual_source_groups.png` / `restored_source_groups.png` | 403780 | `340697ECA6BA604004266643BA93008882416C34667108A3999281231F2CAE04` |
| `almanac_z22_missing_groups_counterfactual.png` | 403729 | `B7516CC80309571D68628A716FEFE03AD55CE819798786586B7906D52BB2D5B6` |

| 文件（前缀 `w5r23d_1280_`） | 大小 | SHA256 |
| --- | ---: | --- |
| `almanac_z22_actual_A.png` / `actual_B.png` / `actual_source_groups.png` / `restored_source_groups.png` | 720629 | `F9F069DC14AB3FA074DBF82D7B929BCE5B40A7DA37D04A72EF03C6552B1BA6DD` |
| `almanac_z22_missing_groups_counterfactual.png` | 720541 | `4621EBD785C53C9685445756929A14B6FBB1E47E7B1F6D28E0443FA83365BAE8` |

**Almanac 结论：PASS（仅 Almanac 方向）**。R22 的 live Z22 缺失组问题确已修；主菜单和关内两条路径、两窗、实际重绘与反事实控制、关闭与重开均 PASS。注意：800 独立 scratch 的差异 168（vs 官方 R125 148/本席另读 R22 161）来自实际打开后冻结相位不同；组值、顺序、alphaChanged0、restore0diff 与方向一致，不是硬编码同一截图。

### 2.4 非阻塞观察（不是新 FAIL）：Almanac 网格缩略图仍用默认 group0
本席首次独立 probe 把 `GetTree().Root` 下所有名字含 `Zombie_ladder_anim_idle` 的 ReanimPlayer 当 detail，计数为 **2**（detail 1 + Zombies 网格 `ZombieThumb21` 的静态缩略图1），所以首跑 `w5r23d_800` 的 2 条失败是**本席选择器错误**；改为只数 `_liveClip.GetChildren<ReanimPlayer>()` 后 23/0（`runs/w5r23d_800b`）。本席回头读源确认缩略图不是 R125 漏修：`ReanimatorCache::MakeCachedZombieFrame`（`ReanimationLawn.cpp:264-335`）对 `REANIM_LADDER` 走 `DrawReanimatorFrame`，并不调 `Zombie::AttachShield`，默认即 NORMAL(0)；项目 `AlmanacOverlay.cs:1065-1088 AddThumbPlayer` 的静态缓存也不配组，故该路径符合源，不计 FAIL。透明记录保留首跑 `w5r23d_800` log（21 pass/2 fail）供复核。

## 3. 本轮 fresh 门禁与证据

### 3.1 官方真窗六跑（本席自跑；真实 Godot 4.8 Mono 窗口，全 `--mute`）
| 探针 / 口径 | 结果 | 日志（相对 `D:\all\项目\DSH工作区`） / 大小 / SHA256 |
| --- | --- | --- |
| R105 M3 5-3 800×600（`work\r142-chooser-rerun.ps1 -Locale en`） | exit0，**141/0**，SUMMARY `:847`，11.79s | `runs\w5r23data_m3_800\run.log`，157003 B，`98430B51D0931B68CAFB69D5F9403E859EF926CDD08D056C0797EA39A702B76F` |
| R105 M3 5-3 1280×720-Wide（同上 `-Wide -NoBuild`） | exit0，**141/0**，`:847`，16.67s | `runs\w5r23data_m3_1280\run.log`，156334 B，`8ECBDFC644D96015AB5FF45609495B0B88C6DC78DA3C6EAA63788F0447DACCEB` |
| R93 M2 5-2/选卡 800×600（locale-neutral `work\r142-chooser-rerun-r13data.ps1`） | exit0，**142/0**，`:3318`，42.21s | `runs\w5r23data_m2_800_final\run.log`，637999 B，`56ADF7E76D9BDEE3D5173D70C98BAF1283FC4895DD1EEA85DBC276481966C1FD` |
| R93 M2 1280×720-Wide（locale-neutral，`-Wide -NoBuild`） | exit0，**142/0**，`:3326`，48.13s | `runs\w5r23data_m2_1280_final\run.log`，637133 B，`D67D74A527616F3851BEB706AB515EE1EF20EA99AC04A4BDDD05AA8A3C614CF1` |
| R49 M1 5-1 800×600（官方 runner） | exit0，**144/0**，VALUES `:536` **91/0**，SUMMARY `:2414`，23.29s | `runs\w5r23data_m1_800\run.log`，428739 B，`4D2989906E35B517F24D6E0D0BAE0B932139140016C9233B4880C6A7D61D5A90` |
| R49 M1 5-1 1280×720-Wide（`-Wide -NoBuild`） | exit0，**144/0**，VALUES **91/0**，`:2414`，27.51s | `runs\w5r23data_m1_1280\run.log`，428752 B，`45C82F28821B1245A6DEB710244539939A8740DF937DB42356EEE4D54004F84D` |

R49 双窗 VALUES 同值：`potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`。M3 fresh 中 R125 关键 PASS 行：A/B/C/D 的 clip/cursor/auto/groups 等（见 §1.1 限制）；Almanac 三行（§2.2）；R125 A–D 原断言全 PASS 但缺 blend 断言（§1）。

**fresh build**：首次 800 runner 内 `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` exit0；`runs\w5r23data_m3_800\build.log`（84 B，SHA `F123CBE41DBCCCF9B000A28E3E2408F9BD6F1615887CCA1899772F99339F5A4E`）尾部 `0 个警告 / 0 个错误`；其余五跑 `-NoBuild` 复用同一 DLL。

### 3.2 非窗口门禁 / 数据重算
| 项 | 结果 | 证据（`work\w5-m3-review23-data-r141\`） |
| --- | --- | --- |
| Core 全量 `dotnet test ... -c Debug --no-build --nologo` | exit0，**1999 passed / 0 failed / 0 skipped**（16s） | `core-full-tests.out`，334 B，`EC4D672E4F127B3E90B67B28CD33AFC7E075384332A4B98B51A29483EA54AA2E` |
| 隔离 `--headless --validate-data`（APPDATA/LOCALAPPDATA/TEMP 独立，`PVZ_STARTUP_ASSET_ROOT=startup_slice`） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=11 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `validate-data.log`，13241 B，`9D6013109F1F66241EF6F28C353E326F4252A7FBD19F28A5B63BC189AE9F71C2` |
| 5-3 独立数据重算（前轮 dataaudit.ps1 原样 fresh，5-1/5-2/5-3） | exit0，**good=20 bad=0**（schema/index/terrain/allowed/pool35/chooser/reward/waves20/LADDER intro@10,19/street/music/bg/ready/mower） | `dataaudit.out`，1158 B，`D9ED53445A2773BF4D568DA005A48ED3E4D2E9FE19D5EBAC4BC5E5B6728BC15A` |
| CoordinateGate | exit0，PASS no viewport/window APIs（205 files） | `coordinategate.out`，110 B，`8DBEC905EE1A9E4B4E4148A561EBEA7942F9AF18B0DE1EA97AFE52043AB8A42F` |
| LevelIdGate | exit0，PASS no level-id literal（185 files） | `levelidgate.out`，148 B，`76579964643719C87F33821A6738B909D36AC0159D6234904D00A51D5F59D955` |
| capability `--check` | exit0，report is current | `capability-check.out`，70 B，`C38B88BC34FD2084D876A82CF9EC8EE6F69952106C08BBA9A4FAB8CAB36DF7DB` |
| `git diff --check HEAD` | exit0，空 | `diffcheck.out`，0 B，`E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855` |

### 3.3 scratch 独立主菜单结果 / 哈希
`work\w5-m3-review23-data-r141\runs\w5r23d_800b\run.log`（34426 B，SHA `D6DD61D1FFF24BAC72F0710B0229EC1D7372AF95707ED5CC3B0896D9D0DECCFC`，exit0，23/0，8.84s）；`...\runs\w5r23d_1280\run.log`（34859 B，SHA `56FD1065B2697EEF722800E7AAD6DF587DEE9E215C10D34FAB781B74D44EC901`，exit0，23/0，6.25s）。截图大小/SHA 见 §2.3。

## 4. 新方法 / 透明记录 / 本轮边界

- **新角度（不是重跑作者结论）**：① 从真实的 **MainMenu→Almanac** 打开 Z22，而不是只在 5-3 关内打开；Close→重新 Open→再 Close 两次，检验 queued residue 与重开是否重现正确组；② 在同一冻结 live player 上做 actual→清空两组反事实→恢复源组三段对照，量全帧 RGBA/alphaChanged；③ 对官方 R125 A–D 未覆盖的 `MaxBlendCounter/HasActiveBlend` 做只读仪表打印，在 800/1280 两窗抓到 D 的 19→14 残留；④ 读源 `ReanimatorCache::MakeCachedZombieFrame` 排除“网格缩略图同缺组”误报。
- **官方 R125 仍 141/0 的解释**：不是伪 PASS；其断言集确实没有检查 A–D 的 blend counter。本席的仪表只在仓外 scratch 副本添加 `GD.Print`，未改断言/调用序列；原 141 条 PASS 全部继续 PASS，新增只读观测显示 D 的产品状态错误。因此不把 scratch 的 141/0 当产品 PASS，也不把打印误当 official FAIL。
- **透明记录 A（环境口径，非产品 FAIL）**：本席先用官方 `r142-chooser-rerun.ps1 -Locale en` 直接跑 M2，脚本会注入 `--locale=en --lang=en`，使 4 条中文本地化检查按预期失败：`runs\w5r23data_m2_800\run.log` / `..._1280\run.log` 各 138/4（失败为 `CN profile...`、`CN hover PUFF...`、`CN roof modal...`、`CN chooser warning...`；英文回复均正确）。这不是回归，前轮 R22 已记录 M2 应使用 locale-neutral `work\r142-chooser-rerun-r13data.ps1`（只不传 locale 覆盖，不改断言）。用该脚本重跑得到 `_final` 双窗 142/0（§3.1）；错误口径的原始日志保留在 `runs\`，不列入 PASS 证据。
- **透明记录 B（本席探针自身错误，不是产品 FAIL）**：独立主菜单 scratch 首跑 `w5r23d_800` 21 pass/2 fail，因为把缩略图 ReanimPlayer 也计成 detail；改为只数 `_liveClip` 子节点后 `w5r23d_800b` 800 与 `w5r23d_1280` 均 23/0。首跑日志保留；`w5r23d_800` 的失败不计产品 FAIL。仪表首跑 `w5r23e_behavior_800` 打印位置在 5 Step 后，显示 D=14；后补 IMMEDIATE/after5 两处仪表得到最终 `w5r23e_behavior_800b`/`1280`（表中 19→14）。
- **未做 / 不冒称**：未跑完整自然20波通关/奖励存档；未跑 selftest/save-golden（作者旧绿不是本轮证据）；未听感/录波；未重扫4-1之前、W4旧全量、5-4..5-10；磁力×Ladder、finished replay deferred 未做 PASS/FAIL；所有 Godot 运行 `--mute`。未改 production/test/data、未 commit；仓内只新增本报告。

## 5. 最终判定

**FAIL — W5-M3 第二十三轮 数据 / 交互 / 预览席（审定 HEAD `87473d2`，首通范围）：新 FAIL = 1，`W5-M3-R23-DATA-01`。**

R125 已把 A/B/C 三路送到 `anim_walk` cursor0、`MaxBlendCounter=0/HasActiveBlend=False`，Almanac live Z22 的 groups/order/RGBA/关闭无残留/重开均独立复验通过，其他 fresh 门禁也全绿；但 **D pre-beat 假吃姿势→frozen 破盾后立即 `MaxBlendCounter=19/HasActiveBlend=True`，5 frozen Step 后仍 14/True，双窗同值**，未达到源等价（也应与 A/B/C 一样的）`blend0`。这是可复现、有源依据、用户可见的表现层产品级 FAIL；需制作修 pre-beat DetachShield 非吃食的旧假吃 blend 清理、补官方 blend counter 断言，再按 FIDELITY_GATES §4 重走三席。
