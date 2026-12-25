# W5-M3 第十五轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m3-review15-mech`（只读机制 / 音频席；未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review15`。
> 项目：`D:\all\项目\PVZGodotZP`；**审定代码 HEAD=`ac8cc6e34587fc580c248af4ae42ec437d2bc42f`（`ac8cc6e`，R119 第十四轮唯一 FAIL 全修）**。开工 `git status --porcelain` 为空；本席未改 production/test/data、未 commit，仓内只新增本文件。
> 范围：只验 **5-3 / 5-2 / 5-1 与 R119 近期改动**；**首通**范围。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8#11 明确 deferred；磁力吸 Z22 Ladder 按 §8#12 defer 到 W5-M4 前、不阻断 M3、不计 PASS/FAIL、不声称已修。未重扫 4-1 之前与第四大关旧全量。
> 原版：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称「源」，行号基于该快照）。证据根：`D:\all\项目\DSH工作区`（下文未写全路径的相对此根）。本轮 scratch=`work\w5-m3-review15-mech-r141`。
> **仓内并行变动透明记录**：落盘前主仓另有并行 DATA / VISUAL 席的未跟踪报告 `docs/INDEPENDENT_W5_M3_REVIEW15_{DATA,VISUAL}_R141.md`，不是本席改动；本席仓内只新增本文件，未触碰并行文件。
> 已读：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` §0/§2/§8（§8.11、§8.12 与首通范围）；`docs/W5_M3_R105.md`..`R119.md` 全文；`INDEPENDENT_W5_M3_REVIEW1..14_{MECH,VISUAL,DATA}_R141.md` 逐份标题/结论/FAIL 摘要（R14 三席、R13/R12 重点全文）；`W5_M2_REVIEW15..17_{MECH,VISUAL,DATA}_R141.md` 逐份结论。

## 0. 结论（先给 lead）

**PASS — W5-M3 第十五轮机制 / 音频席（HEAD ac8cc6e，首通范围）：新 FAIL = 0。**

- **第 14 轮唯一根因已修，且修法经源码对账与独立真窗复验成立**：R119 不再只给 walk/climb/PLACING 手写 host-tick guard，而是在 `ActorSprite` 把**所有实际消耗本 tick 一次 blend 递减的 body seek**统一打标；`ZombieActor.ApplyVisualState` 在每次视觉应用后消费该标并写 `_lastBodyBlendHostTick=Host.Tick`。因此吃食 `SeekEatFrame` 非切换 tick先扣的 1 次，不会再被同 tick `ApplyButterToActor→SyncVisualFrame` 的冻结分支重复扣；切换 tick 的 `StartBlend(20/10)` 不 mark，仍由冻结分支补全该 tick 唯一的一次（20→19 / 10→9）。
- **fresh 主仓实跑全绿**：build exit0（0 warning/0 error）；R105 M3 800×600 / 1280×720-Wide 各 **102/0**；R93 M2 双窗各 **136/0**；R49 M1 双窗各 **144/0**、VALUES 各 **91/0** 且 battle digest 同为 `9C054AD5209480E2` len1068；Core **1996 passed / 0 failed / 0 skipped**；CoordinateGate / LevelIdGate PASS，`git diff --check HEAD` exit0。
- **独立新角度真窗（仓外 scratch，双方最终同 DLL）800×600 与 1280×720-Wide 各 46/0**：复验 R117 PLACING / R118 FROZENWALK / R118 FROZENCLIMB / R14 eating blend；并补测 R119 官方探针因其 seed 在 A1 已 `EatingActive=true` 而未覆盖的 **pre-beat `EatingActive=false` 非切换 tick**：`blend=19 → Apply 后仍19 → k1=18…k18=1,k19=0,k399=0 → k400 解冻 blend0、时钟继续`，双窗逐字同值。
- **音频面**：R119 diff 不触任何 Audio / PlaySfx / PlayFoley / PlaySample / Rng / 随机调用或资源；fresh M3 102/0 中 R108 KERNEL/BUTTER 命中与落地 cue、R106 `SOUND_LADDER_ZOMBIE` 放梯完成恰一次 `ladder_zombie.ogg` 仍 PASS。本轮无新音频 FAIL。全部实跑 `--mute`，不作实声听感 PASS。

## 1. R119 目标修 — 源/项目逐项对账（静态）

### 1.1 源应然（每 100 Hz host tick 恰一次，rate0 也一样）
- `Reanimator.cpp:427-434` 先在 `Reanimation::Update` 推进 `mAnimTime += .01f*mAnimRate/mFrameCount`；`:436` 起只在 `mAnimRate>0` 时做 loop/clamp。`mAnimRate=0` 只停 `mAnimTime`。
- 同一 `Reanimation::Update` 的 `:505-509` **无条件**遍历每轨，`if (mBlendCounter > 0) mBlendCounter--`；与当前是否 frozen / clip / phase 无关。
- `Zombie.cpp:4649-4657` 的 `IsImmobilizied()` 只跳过 `UpdateActions/UpdateZombiePosition/CheckIfPreyCaught/...`；`Zombie::Update` 在 `:4400` 仍调用 `UpdateReanim()`，其 `:5389` 调 `aBodyReanim->Update()`。`Zombie::ApplyButter`（`:8524-8562`）设 `mButteredCounter=400` 后 `UpdateAnimSpeed()`；`Zombie::ApplyButter` 的 rate0 更新不清 blend。故宿主的每次 100 Hz tick 对 body 的所有 active track blend 恰减一次；命中 tick 不能扣两次，冻结期也不能停扣。
- R14 原始失败形态：吃食 `anim_eat` blend 活动窗内，同一 host tick 的 `Actor.Tick`（Step→Sync）先走 `SeekEatFrame` 非切换分支扣 1，随后真实桥 `ApplyButterToActor` 立即 Sync 再进冻结分支扣 1 → blend 提前 1 tick 归零（A1 19→18→…k18=0；A4 16→15→…k15=0）。

### 1.2 项目实然（R119，ac8cc6e）
- `src/Presentation/Actors/ActorSprite.cs:41-54`：新增 `_bodyBlendSteppedInCurrentApply` 与 `ResetBodyBlendStepMark/MarkBodyBlendStepped/ConsumeBodyBlendStepMark`；`StepBodyBlendTickMarked()` 仅在 `Body` 非空时调 `Body.StepBlendTick()` 并置 mark。全部 body seek 调点已改用 marked 版本：walk `:886,888`、vault `:917`、eat `:1136`、death `:1191`、snorkel `:1243`、timed clip `:1395,1397`、timed-at-time `:1425,1427`。`grep StepBlendTick` 已无遗漏的 ActorSprite body 直调（head/shoot 的其它 player 不属于 body）。
- `src/Presentation/Actors/PlantZombieActors.cs:1920-1934`：`ZombieActor.ApplyVisualState()` 先 `Sprite.ResetBodyBlendStepMark()`，调原 `ApplyVisualStateCore()`，最后若 `Sprite.ConsumeBodyBlendStepMark()` 为真则 `_lastBodyBlendHostTick = Host.Tick`。R119 将原方法体改名为私有 `ApplyVisualStateCore`，原有所有分支保持；`Sprite==null` 行为仍为 no-op。
- `PlantZombieActors.cs:2196-2213`：冻结分支仍先 `HoldBodyForIceTrap()`（仅停 AutoAdvance）；仅当 `Host.Tick != _lastBodyBlendHostTick` 时写 guard，且 `HasActiveBlend` 才 `StepBlendTick()`，再 `Sprite.MarkBodyBlendStepped()`；wrapper 结束消费 mark 写同一 guard。重复 Sync 同 tick 被 guard 挡住。`PlantZombieActors.cs:2888-2895` 的 Bungee 直接 `bungeeBody.StepBlendTick()` 也 Mark，纳入同一 wrapper stamp。
- `PlantZombieActors.cs:2312-2323`（PLACING）与 `:2439-2447`（walk/climb）旧有手写 `_lastBodyBlendHostTick=Host.Tick` 仍保留；与 wrapper 写的是同一个 host tick，值一致，不另扣；切换 tick 的 StartBlend 后无 mark，冻结分支会做本 tick 唯一一次（R117 PLACING T0 9→k1=8…；R119 实窗见 §2）。
- **结论**：R119 把 R14 漏掉的 eat 非切换路径与 vault/death/snorkel/timed 等 sibling 路径统一为「实际每 tick 扣一次」的 guard 语义；R117/R118 的 PLACING/walk/climb 目标修不回归。无静态新偏差。

## 2. 本轮主仓 fresh 实跑（自跑，不是引用并行席）

工作根 `D:\all\项目\DSH工作区`；命令入口 `work/r142-chooser-rerun.ps1`（M2 见下方夹具说明，沿用前轮 M2 兼容版 `r142-chooser-rerun-r13data.ps1`）。所有结果均本人本轮实跑；日志 `runs/<tag>/run.log`，META 均 exit0 timedOut=False。

| 项 | Tag（800 / 1280-Wide） | 结果 |
| --- | --- | --- |
| R105 M3 | `w5m3r15mech_m3_800` / `w5m3r15mech_m3_1280` | **102/0** / **102/0** |
| R93 M2 | `w5m3r15mech_m2b_800` / `w5m3r15mech_m2b_1280` | **136/0** / **136/0** |
| R49 M1 | `w5m3r15mech_m1_800` / `w5m3r15mech_m1_1280` | **144/0** / **144/0**；VALUES 各91/0；digest 同 |
| Core 全量 | `work/w5-m3-review15-mech-r141/core-test.log` | **1996/0/0**，exit0 |
| fresh build | `work/w5-m3-review15-mech-r141/build.log` | exit0，0 warning / 0 error |

- M3 800 日志 SHA256 `144CCEE37355EBFFE8DEC15E27DECD81DA02C3C593376C2345EE2C5A649AE18B`；1280 `8BE690DE422EDE9FA5DBD7C8C75123575846CA9C6894478CEB87674BC7A9599B`。M3 800 的实际 R119 行：A1 `preBlend=19/True … afterApply=19 … k=[1:18A,2:17A,17:2A,18:1A,19:0,20:0,399:0,400:0,409:0] bad=False`；A4 `preBlend=16/True … afterApply=16 … k=[1:15A,2:14A,14:2A,15:1A,16:0,17:0,399:0,400:0,409:0] bad=False`（均 `preEating=True`、`preEat=.018/.044999998`）。1280 与 800 的 R119 数值同。
- M1 两窗 `R49 VALUES ... pass=91 fail=0 potCount=25 CabbageHitHealth=230 ...`，`R49 DIGEST battleHash=9C054AD5209480E2 battleLen=1068`；`R49 SUMMARY ... pass=144 fail=0`。M2 两窗 `R93M2 SUMMARY ... pass=136 fail=0`。
- 静态门禁：`work/w5-m3-review15-mech-r141/coordinate-gate.log` → `PASS: ... (205 files scanned)`；`levelid-gate.log` → `PASS: ... (185 files scanned)`；`diff-check.log` 空且 exit0。
- **M2 夹具透明记录**：首次误用通用 runner 加 `--locale=en --lang=en`，tag `w5m3r15mech_m2_800/1280`，两窗各 `R93M2 SUMMARY pass=133 fail=3`，三条均为 `R94 VIS-01 CN profile...`（EN 覆盖导致 CN 对照片段未进入中文态）；此前各轮官方 M2 使用不带 locale 两参数的同款 `r142-chooser-rerun-r13data.ps1`。按前轮夹具去掉这两个注入参数后重跑 tag `w5m3r15mech_m2b_*` 得 **136/0×2**（日志头 `userArgs=[--scene=... --out=... --tag=...]`）。前两场为**夹具误调用、不计 PASS/FAIL、不是产品 FAIL**，正式结论只取 m2b 两窗。

## 3. 独立新角度真窗边界（仓外 scratch，自建自跑）

- 将 review14 MECH 的 scratch 拷贝到 `work/w5-m3-review15-mech-r141/scratchproj`，把 3 个受 R119 影响的源文件同步为 ac8cc6e 版本（SHA256：ActorSprite `9CC151A47689724C69BF6A06F79B7CD3588DD623E9A69D8EA1439C4E21886F0A`；PlantZombieActors `6F86006C44C8F9BF0A6CAFFE2EF61026614B0715DE8996DD45F8D87EC94E460C`；R105W5M3Probe `7F88B2B62C000EC8428B0B042BB05A933DADD2DE012E63ABF4883E619ACADDD6`）。自建 scratch exit0（195 warnings / 0 errors）。不改主仓。
- 独立 probe `scratchproj/src/Dev/W5Review14MechProbe.cs`（scratch 内修改，SHA256 `541FC15F9DF84F883BA179AE40BBA7238382662AEDD7A7BE80B0AD5C8F6C37BA`）用真实 LevelScene/Chooser35/真种 WALL_NUT(2,0)/真 spawn Z01 x330 与真实 `IActorCombatBridge.ApplyButterToActor`；800 与 1280-Wide 都读真实 Body 的 `MaxBlendCounter/HasActiveBlend/Cursor/EatAnimTime/X` 并逐 tick 对独立 oracle。
- **新增填补 R119 官方未覆盖边界**：review14 DATA 的 seed `2026121414` 在 A1 是非切换 tick 但 `EatingActive=false`（R119 官方 seed 的 A1 已是 true）。实测：A0 switched `anim_eat` blend20；A1 `Phase=Attacking, EatingActive=false, clip=anim_eat, blend=19 active, cursor=.70199996, EatAnimTime=.018, blend=19`；真实桥 Apply 返回 true/counter400 → **afterApply=19（不再 18）**，两次额外 Sync 仍19；冻结 **k1=18,k18=1,k19=0,k399=0**，399 tick `EatAnimTime/cursor/X` 不动（frozenBad=0）；k400 `counter0, blend0, EatAnimTime=.10800001` 时钟恢复（health270），`bad=0`。800 / 1280 数值逐字同。
- 同 probe 的既有 case 全部仍绿：R117 PLACING T0 butter blend9→k1=8…k9=0…k399=0、k400 .04/.44/animTicks2/rem49、AddALadder 第450步；R118 FROZENWALK / FROZENCLIMB blend19→k1=18…k19=0…k399=0，k400 解冻继续 X/local/alt（climb alt>.8）；R14 eating EatingActive（seed 2026121404）before16→正常 Step afterNormal15→真实 Apply afterApply15（guard1581）、k1..30 序列 14,13,…,1,0…，`badAgainstSourceOracle=0`。
- 最终双窗日志：`work/w5-m3-review15-mech-r141/runs/w5r15mech_indep2_800/run.log`（`R14M SUMMARY ... pass=46 fail=0`；SHA256 `27940BC39AD0F1354E8976BB0DC4FF7ABADAD7E7ED45E837B7A9AC1EE1EA9F2A`）与 `.../w5r15mech_indep2_1280/run.log`（**46/0**；SHA256 `78539851EF8D8E9739CBA0E7E7217DD568BBE278F43249360A355EEA602AA722`）。前一轮未加 pre-beat case 的 `w5r15mech_indep_{800,1280}` 各36/0为同结论的早期样本；最终证据取 indep2。

## 4. 音频面

- `git diff a304927..HEAD` 的 R119 production 只改 `ActorSprite.cs`、`PlantZombieActors.cs`，加 probe/test/docs；diff 中无 `Audio|PlaySfx|PlayFoley|PlayMusic|PlaySample|CueLog|Rng|Random` 调用变化，无资源/数据改动。
- 本人 fresh `w5m3r15mech_m3_800/1280` 日志含：`R105M3 PASS R108 real impact audio: KERNEL hit only kernel_splat ... BUTTER hit butter with no generic hit`；`R105M3 PASS R108 targetless ground ... KERNEL→kernel_splat only; BUTTER→butter only`；`R105M3 PASS R106 SOUND_LADDER_ZOMBIE ... exactly one direct sample cue ladder_zombie.ogg on the AddALadder tick`。均随 102/0 通过。
- 本轮不新增音频 FAIL；全部 Godot 实跑 `--mute`，未作实声听感/录波 PASS。

## 5. 本轮实做 / 边界 / 未做

- 已实跑：fresh solution build；fresh 官方 M3/M2/M1 各双窗六跑（M2 取正确夹具的 m2b）；Core 全量1996；CoordinateGate/LevelIdGate/diff-check；仓外独立 scratch build + 双窗 46/0 边界。已做源码逐行核对：源 `Reanimator.cpp:427-527`、`Zombie.cpp:4368-4402,5284/5389,4638-4667,8520-8563`；项目 R119 diff 与上述全部 `StepBlendTick/_lastBodyBlendHostTick` 调用点。
- 未做（不冒称 PASS）：validate-data、golden/selftest、自然20波通关/长时高倍速、HD/全屏、实声试听；这些不属于本轮机制/音频结论的实跑证据。未重扫 pre-4-1 / W4 旧全量。
- 磁力×Z22 Ladder：§8#12 deferred，未修未声称、不计 PASS/FAIL。W5 finished-adventure replay：§8#11 deferred，未修未声称、不计 PASS/FAIL。

## 6. 最终判定

**PASS — W5-M3 第十五轮机制 / 音频席，审定 HEAD ac8cc6e，首通范围：新 FAIL = 0。**

R119 将「实际消耗了一次源 100Hz `Reanimation::Update` 的 blend 递减」统一标记到 host-tick guard，覆盖 `SeekEatFrame` 等全部 ActorSprite body seek；源 `Reanimator.cpp:505-509` 的每 tick 恰一次与 `Zombie.cpp:4400 UpdateReanim` 无条件调用一致。R14 同 tick 双扣由官方 fresh 双窗 102/0（A1 19 保持、A4 16 保持；k1..k18/k16）与本人独立双窗46/0（含官方未覆盖的 pre-beat `EatingActive=false`：Apply后19、k1=18…k18=1,k19=0、k400恢复）关闭；此外源码审计确认 walk/vault/death/snorkel/timed/PLACING/Bungee 各 body 扣点均已纳入同一标记，R117/R118 回归全绿。fresh 六跑、Core 1996/0、build0/0、两静态 gate PASS。音频无新 FAIL。deferred 未计。本席只新增本报告，未改 production/test/data、未 commit。
