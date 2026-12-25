# W5-M3 第十四轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m3-review14-mech`（只读机制 / 音频席；未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review14`。
> 项目：`D:\all\项目\PVZGodotZP`；**审定代码 HEAD=`0de7828c8be1bb325f93d588bbb114f67af2d4c8`（`0de7828`，R118 第十三轮唯一 FAIL 全修）**。开工 `git status --porcelain` 为空；本席未改 production/test/data、未 commit；仓内只新增本文件。
> 范围：只验 **5-3 / 5-2 / 5-1 与 R118 近期改动**；**首通**范围。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8#11 明确 deferred；磁力吸 Z22 Ladder 按 §8#12 defer 到 W5-M4 前、不阻断 M3、不计 PASS/FAIL、不声称已修。未重扫 4-1 之前与第四大关旧全量。
> 原版：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称「源」，行号基于该快照）。证据根：`D:\all\项目\DSH工作区`（下文 `work/`、`runs/` 相对此根）。本轮 scratch=`work\w5-m3-review14-mech-r141`。
> **仓内变动透明记录**：本席约 12:20 把候选 FAIL 报给 lead 后，主仓在 12:22–12:25 出现并行 DATA/VISUAL 席的第十四轮报告（`a304927` 仅新增两份 docs），以及并行制作席的 **R119 WIP**（工作树 `M src/Presentation/Actors/ActorSprite.cs`、`M src/Presentation/Actors/PlantZombieActors.cs`、`?? tests/PVZGodotZP.Core.Tests/W5M3R119Tests.cs`）。这些**不是本席改动、不属于本报告审定对象**，本报告所有判据只对 `0de7828` 的代码/证据成立；R119 WIP 未验收、未在本报告声称已修。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第十四轮机制 / 音频席（审定 HEAD 0de7828，首通范围）：新 FAIL = 1，`W5-M3-R14-MECH-01`（低，G2；5-3 首通可达）。**

- **R118 的目标修（frozen WALK / CLIMB / PLACING blend 每新 host tick 递减一次）经源码对账成立**：冻结分支已从 `State.LadderPlacing` 泛化为任意 `Sprite.Body`（`PlantZombieActors.cs:2192-2196`），并在正常 walk/climb seek（`:2431`）与 PLACING seek（`:2306`）后写 `_lastBodyBlendHostTick = Host.Tick`，同 tick 的 `ApplyButterToActor→SyncVisualFrame` 不会二次扣。并行的 DATA / VISUAL 席各用独立新 seed 真窗（800×600 与 1280×720-Wide 同值）复验：FROZENWALK / FROZENCLIMB 命中 tick 保持 19，冻结 k1=18…k19=0…k399=0，解冻 k400 blend0、时钟/X/alt 正常恢复；PLACING 仍 T0 blend9→k1=8→k9=0、step450。两席**独立**得到同一结论（见 §2.5 引用）。
- **新 FAIL（本席源码推导，与并行 DATA 席 `W5-M3-R14-DATA-01`、VISUAL 席 `W5-M3-R14-VIS-01` 同一根因）**：R118 把冻结 blend 递减泛化到所有状态，但同 tick guard 只在 PLACING 与 walk/climb 两处盖章。`ActorPhase.Attacking` 的 `SeekEatFrame` 每新吃 cursor 自己已调 `Body.StepBlendTick()`（`ActorSprite.cs:1114-1115`），却**不写** `_lastBodyBlendHostTick`。黄油在吃食 blend 活跃期（约 20 tick 窗）经真实 bridge 命中时：`Actor.Tick`（`Actor.cs:741-748`：Step→Sync）内吃 seek 已扣 1 次；随后同 host tick `LevelRuntime.Update.cs:508 → ActorSceneBridge.ApplyButterToActor`（`ActorSceneBridge.cs:1850` 立即 `SyncVisualFrame`）进入冻结分支，见 guard 是旧 tick → 再 `StepBlendTick()` 一次：**同 1 个 100 Hz tick 扣 2 次，eating 20-tick blend 提前 1 tick 结束**。源 `Reanimation::Update` 的 `mBlendCounter--` 每 100Hz tick 只执行一次（`Reanimator.cpp:505-509`），`Zombie::Update` 每 tick 只在末尾 `UpdateReanim()` 一次（`Zombie.cpp:4400,5389`）。**5-3 首通可达**：5-3 chooser pool35 含 `KERNEL_PULT`（1/4 黄油）、allowed 含 Z_01/Z_02/Z_22；吃植物是普通路径，Z_22 携梯吃走同一个 `SeekEatFrame`（`PlantZombieActors.cs:2343` 的 `eatClipOverride=anim_laddereat` 也走这条）。
- **独立真窗证据（并行席，属同一 HEAD 0de7828）**：DATA 席 800/1280 各 `pass=59 fail=2`，A4：pre=16 →Apply→15→k1=14…k15=0（源应 Apply 后 16→k1=15…k16=0）；A1：pre=19 →Apply→18→k1=17…k18=0。VISUAL 席：tick 1584 Attacking blend20→1585 19→1586 `EatingActive=true` 18 →Apply 后 17（Δ−1，counter400）→ 冻结每 tick 16→…→0 在 k17 到 0（应 k18）。两窗逐字相同。**本席也独立从源码推出同一 1-tick 双扣**（§2.2-2.3）。
- **本席本轮未完成 fresh 官方六跑/Core/两 gate**：按 lead「立即落盘、不再扩跑」指令收敛。并行 DATA / VISUAL 席已在同一 HEAD 0de7828 各自实跑并全绿：官方 M3 `98/0`×2、M2 `136/0`×2、M1 `144/0`×2（VALUES 91/0、digest `9C054AD5209480E2` 未变）、Core `1995 passed/0 failed`、两 gate PASS（数据见两席报告 §1）。**这些不是本席实跑，仅作回归背景引用；本席不把未跑写成 PASS。**
- **音频面**：R118 diff 只动 `PlantZombieActors.cs` 的 blend host-tick guard（+ docs/probe/tests），不触 `Audio/PlaySfx/PlayFoley/PlayMusic/PlaySample/Rng/Random` 或资源；官方 M3 98 项（并行席）含 R106 `SOUND_LADDER_ZOMBIE` 放梯完成恰一次 `ladder_zombie` direct sample 仍 PASS；本轮无新音频 FAIL。全部 Godot 跑均 `--mute`，不作实声听感 PASS。

## 1. R118 目标修复的源码对账（静态，HEAD 0de7828）

- 源：`PvzpLib\Reanimator.cpp:505-509` 的 `if (aTrack->mBlendCounter > 0) aTrack->mBlendCounter--` 在 `Reanimation::Update` 末尾、**不看 `mAnimRate`**；`Zombie::Update` 每 tick 只在末尾 `:4400 UpdateReanim()`（`UpdateReanim` 仅 body 缺失/dead 早退，`:5389 aBodyReanim->Update()` 无条件）；冻结（`IsImmobilizied`，`:4649-4657`）只跳过 `UpdateActions/UpdateZombiePosition/...`，不跳 `UpdateReanim`。`ApplyButter`（`:8524-8562`）设 counter 400 并经 `UpdateAnimSpeed` 把 rate 置 0——只停 `mAnimTime`，不停 blend。因此**每个 100Hz host tick 对所有活跃 track 的 blendCounter 恰减一次，命中 tick 也只一次**。
- 项目 R118：`PlantZombieActors.cs:1593-1601` 的 guard 从 `_lastPlacingBlendHostTick` 改名为 `_lastBodyBlendHostTick`；`:2180-2198` 冻结分支先 `HoldBodyForIceTrap()`（仅 `AutoAdvance=false`）→ `if (Sprite?.Body is {} frozenBody && Host.Tick != _lastBodyBlendHostTick) { _lastBodyBlendHostTick = Host.Tick; if (frozenBody.HasActiveBlend) frozenBody.StepBlendTick(); } return;`；`:2306`（PLACING seek 后）与 `:2431`（walk/climb `SeekWalkFrame` 后）写 guard；`:2874-2878` Bungee 另有自己的 `_lastBungeeBlendHostTick` guard 并直接 `bungeeBody.StepBlendTick()`（**不写** body guard）。
- 因此 **walk/climb 与 PLACING 三类**（R118 官方新增的 FROZENWALK / FROZENCLIMB / R117 PLACING）的「正常 tick 扣一次→同 tick 冻结不再扣→后续每 tick 扣一次」逻辑成立。**但 guard 不是全局「本 tick 已扣过」标志**：只有两处正常 seek 写它，其余在正常状态也会自己调 `StepBlendTick()` 的路径全部未写（`ActorSprite.cs:1114-1115 SeekEatFrame`；`:895-896 SeekVaultJumpFrame`；`:1168-1170 SeekDeathFrame`；`:1373-1376 SeekTimedClipFrame`；`:1403-1406 SeekTimedClipAtTime` 非 PLACING 调用；`:1217-1223 SeekSnorkelBodyFrame stepBlendOnCursorChange=true`；Bungee 的 `:2874-2878` 自身路径）。这就是新 FAIL 的来源。

## 2. 新 FAIL — W5-M3-R14-MECH-01：吃食 blend 活动期黄油命中，同 tick 连扣 2 次

### 2.1 源（应然）
- 吃食起手 `Zombie::StartEating`→`PlayZombieReanim(anim_eat, …, blend 20, …)`（`Zombie.cpp:6722-6751`）设各 track blendCounter=20；**同一 tick** 末尾 `UpdateReanim` 扣为 19；之后每 100Hz tick 各扣一次。黄油命中发生在本 tick 的 `UpdateReanim` 之后时（source Board 更新顺序），命中**不再**额外扣；下一 tick 起才 19→18→…。黄油期间 `mAnimRate=0` 但 blend 照扣（`Reanimator.cpp:505-509`）。源 oracle：命中时（本 tick 已扣完）为 B，则后续冻结第 k tick 应 `max(0,B-k)`。

### 2.2 项目（实然，按 0de7828 代码）
1. 僵尸 Walking 时 `:2431` 每 tick 写 guard=Host.Tick；转入 Attacking 后不再写（Attacking 分支走 `Sprite.SeekEatFrame(State.EatAnimTime, eatSpeed, eatClipOverride)`，`PlantZombieActors.cs:2343`）。guard 停在最后一次 walk/climb/PLACING tick。
2. `Actor.Tick`（`Actor.cs:741-748`）`ActorSimulation.Step → SyncVisualFrame`。命中 tick 的 Sync 走 Attacking 分支→`SeekEatFrame`；`normalized` 每 tick 前进→`ActorSprite.cs:1114-1115` 调 `Body.StepBlendTick()` 一次（**这一步对的**）。
3. 同 host tick 稍后（`LevelRuntime.Update.cs:508`）BUTTER 命中调 `combat.ApplyButterToActor(lobZombie.Handle)`（`ActorSceneBridge.cs:1844-1852`：`ActorSimulation.ApplyButter` 后**立即** `actor.SyncVisualFrame()`）。
4. 该 Sync 进 `PlantZombieActors.cs:2180-2197` 冻结分支：guard(旧) != Host.Tick → 写 guard=Host.Tick → `HasActiveBlend` → `StepBlendTick()` **第二次**。之后同 tick 再 Sync 幂等（guard 已=本 tick），后续冻结每 tick 恰一次——即**只在命中 tick 多扣 1**，整个 blend 早 1 tick 归零。

### 2.3 逐 tick 轨迹（攻击态吃食，EatingActive 窗口内任意非切换 tick）
```text
最后 Walking tick T0:       guard=T0, blend=0
进入 Attacking（pose 切换）T: SeekEatFrame switched → StartBlend(20)，无 decrement，无 guard
后续正常 tick T+1..:       Actor.Tick 正常 SeekEatFrame 扣 1（guard 仍=T0）
黄油命中 tick H:           Step→Sync 正常扣 1：blend B-1（例 19→18 或 16→15）
                           ApplyButterToActor→Sync: guard T0 != H → 再扣 1：B-2（例 18→17 / 15→14）  ← 错
                           （原版此时应为 B-1；下一 tick 才 B-2）
k=1.. frozen:             每 tick 恰一次：B-2-k（例 16→…）；源应 B-1-k（例 17→…），早 1 tick 到 0
```

### 2.4 5-3 首通可达面
- `5-3.json` chooser pool35 含 `KERNEL_PULT`（`BUTTER` 1/4，dmg40，`ApplyButter` 400t）；allowed `Z_01/Z_02/Z_22`；屋顶预置盆上种 SUNFLOWER/WALL_NUT 等后被吃是普通流程。黄油在吃食 blend 的约 20 tick 窗口命中→触发；不是后门/非首通。
- Z_22 carrying 吃（`anim_laddereat`）、Z_02（同走 Walker 分支）同样走 `SeekEatFrame`；**同一 bug 覆盖所有吃东西的僵尸**。
- 同类未盖章路径里：Bungee `ApplyBungeeVisual` 自己每 host tick `StepBlendTick`（`:2874-2878`）却不写 body guard，故 Bungee 的 5/20 blend 活动期黄油命中同一 tick 也会多扣（5-3 最后一波 200t 后的天空空投会产生 Z_21 承载体，首通可达；此条为**静态推导，未独立真窗复现**）。Vault/TimedClip/Death/Snorkel 等其余路径本轮未动态复验、5-3 首通不典型，仅记录同族风险，不作额外 FAIL 计数。

### 2.5 独立真窗复现（并行席，同一 HEAD 0de7828）
- `docs\INDEPENDENT_W5_M3_REVIEW14_DATA_R141.md` §3：仓外 scratch 真窗 800×600 与 1280×720-Wide 各 `pass=59 fail=2`（新 seed 2026121413/14 等，`R14D SUMMARY` `:1531`，`work\w5-m3-review14-data-r141\runs\w5r14d_800c\run.log` / `…1280c\run.log`）。A4 pre=16 →`ApplyButterToActor`→15→k1=14…k15=0（源应 after apply16→k1=15…k16=0）；A1 pre=19→after apply18→k1=17…k18=0。两条 FAIL 均同一根因。
- `docs\INDEPENDENT_W5_M3_REVIEW14_VISUAL_R141.md` §3：真窗 tick1584 Attacking blend20→1585 19→1586 `EatingActive=true` 18→Apply 后 17，guard 1583→1586，counter400，clip `anim_eat`；之后冻结 16→…→0，k17 到 0（不重扣应 k18 到 0）；800/1280 逐字同。
- 本席的源码推导（§2.2-2.3）与两席真窗结果一致；本席自己的 scratch 真窗探针在 lead 叫停前未跑完（§4），**不把未完成日志当 PASS/FAIL 证据**。

### 2.6 影响 / 严重度
低（G2 动画时序）：不是位移/伤害/RNG/完成 tick 错，只是吃食 20-tick blend 在命中 tick 多扣 1 次 → 整段 blend 早 1 tick 到纯新姿态。但 `FIDELITY_GATES` G2 要求状态被打断（冰冻/黄油）不得残留旧 blend 且逐 tick 对源；前 13 轮同类 blend 时钟问题（R12/R13）均判 FAIL。**建议修法（本席未改任何代码）**：把「本 tick 已消费 blend 递减」做成所有 body seek 路径的统一标记（例如 `ActorSprite` 在每次真实 `StepBlendTick` 时置 mark，`ZombieActor.ApplyVisualState` 开头 reset、末尾若 mark 则 `_lastBodyBlendHostTick = Host.Tick`，冻结分支与 Bungee 的 host-tick guard 也走同一 mark），而不是只在 walk/climb/PLACING 手写 guard。并补控件：吃食非切换 tick 命中不重扣、吃食切换 tick（StartBlend20 未扣）由冻结分支扣为 19、Z_22 carrying eat、Bungee blur。

## 3. 音频面

- R118 `git show --stat HEAD`：仅 `docs/W5_M3_R118.md`、`docs/W5_M3_R117.md`（指针）、`src/Dev/R105W5M3Probe.cs`、`src/Presentation/Actors/PlantZombieActors.cs`、`tests/PVZGodotZP.Core.Tests/W5M3R118Tests.cs`。生产改动只在 `PlantZombieActors.cs` 的 blend guard（+`_lastBodyBlendHostTick`），**无音频调用/资源/RNG 改动**（diff 中 `Audio|PlaySfx|PlayFoley|PlayMusic|PlaySample|Rng|Random` 仅出现在注释无调用变化）。
- 并行席 fresh 官方 M3 98/0（含 R106 `SOUND_LADDER_ZOMBIE` 放梯完成恰一次 `ladder_zombie` direct sample）仍绿；M2/M1 136/0、144/0 无 FAIL。全部 `--mute`，不作实声听感/录波 PASS；本席未新发现音频 FAIL。

## 4. 本席本轮实做 / 未完成（透明）

- 已读：`docs\FIDELITY_GATES.md` 全文；`WORLD5_SCOPE.md` §8（§8.11/§8.12）；`W5_M3_R114..R118` 全文、R105–R113 相关/标题；`INDEPENDENT_W5_M3_REVIEW13_{MECH,VISUAL,DATA}_R141.md` 全文（含 R13-VIS-01 / R13-DATA-01 新 FAIL 原文）；`W5_M2_REVIEW15..17` 结论摘要；`git show HEAD`（R118 diff 全读）与 0de7828 的 `ActorSprite.cs:1099-1118,1352-1410,843-899`、`PlantZombieActors.cs:2110-2450,2800-2882`；源 `Reanimator.cpp:427-527`、`Zombie.cpp:4360-4402,5284-5392`。
- 建仓外 scratch `work\w5-m3-review14-mech-r141\scratchproj`（复制 review13 MECH scratch，src 与 HEAD 0de7828 逐文件哈希比对：除 obj/bin 与本轮同步的 `PlantZombieActors.cs`/`R105W5M3Probe.cs` 外无差异；assets_local diff=0；已把两文件同步为 0de7828 版本，`PlantZombieActors.cs` SHA256 `80FA927C3DFDC6945F681D228A068C4A64914B88A0D0D79D7EE030959771B9AD`）。scratch build **exit0，0 warnings / 0 errors，2.43 s**（`work\w5-m3-review14-mech-r141\runs\w5r14m_indep_800\build.log`，84 B）。新增 `scratchproj\src\Dev\W5Review14MechProbe.cs`（64562 B）/.tscn；设计四案：R117 PLACING 回归、R118 FROZENWALK、FROZENCLIMB、以及新角度 **EatingBlendButterCase**（吃食非切换 tick 经真实 bridge 黄油，断言 Apply 后 blend 仍=正常 tick 后值、随后 k1..30 逐 tick 源 oracle）。**该探针在 lead 12:26 叫停前未产生 run.log**，进程已清理，**结果不计 PASS/FAIL、不作本报告证据**；其源码仅作可复跑线索保留在仓外。 
- 未做（本轮）：fresh 官方六跑、Core 全量、两静态门禁、natural 20 波通关、HD/全屏、实声试听。上述并行 DATA/VISUAL 席已在 0de7828 实跑，数字引用见 §0/§2.5；本席不冒充 own run。未重扫 4-1 前/W4 旧全量；未改 production/test/data；未 commit。

## 5. deferred / 不计 PASS-FAIL

- W5 finished-adventure replay：`WORLD5_SCOPE` §8#11，未修、未声称已修、不计。
- W5-M3 磁力×Z22 Ladder：`WORLD5_SCOPE` §8#12（Lead R109 裁定），defer 到 W5-M4 前，未修、未声称已修、不计。
- 0de7828 之后并行制作席的 R119 WIP：本研究范围外，未验收。

## 6. 最终判定

**FAIL — W5-M3 第十四轮机制 / 音频席，审定 HEAD 0de7828，首通范围：新 FAIL=1，`W5-M3-R14-MECH-01`（低，G2；5-3 首通可达）。**
R118 对 FROZENWALK / FROZENCLIMB / PLACING 的目标修经源/项目对账与两并行席独立真窗复验成立；但 R118 的泛化冻结 blend 时钟只给 walk/climb 与 PLACING 两处正常 seek 盖 `_lastBodyBlendHostTick`，吃食 `SeekEatFrame`（以及 Bungee 自己的 host-tick blend 路径）未盖：黄油在吃食 blend 活动期命中时，同 host tick 正常吃 seek 扣 1 次后，`ApplyButterToActor` 的立即 `SyncVisualFrame` 又在冻结分支扣 1 次（源每 100Hz tick 只一次）→ 20-tick blend 提前 1 tick 归零。并行 DATA/VISUAL 席在 800×600 与 1280×720-Wide 的同 HEAD 真窗已复现（`R14D pass=59 fail=2`；VISUAL 逐 tick 20→19→18→Apply17→16→0@k17）。建议打回修复后按 `FIDELITY_GATES` §4 重走三席独立验证。deferred 未计。本席只新增本文件，未改 production/test/data、未 commit。
