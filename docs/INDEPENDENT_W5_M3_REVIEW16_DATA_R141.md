# W5-M3 第十六轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m3-review16-data`（只读数据 / 交互 / 预览席；未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review16`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`f013108f1d2cbbc146c48914bb45634bf1f16a6a`（`f013108`，R120 第十五轮唯一 FAIL 全修）。开工 `git status --short` 为空；本席未改 production/test/data、未 commit，仓内只新增本文件。
> 范围：只验 **5-3 / 5-2 / 5-1 边界 / R120 近期改动**，**首通**。W5 finished replay 按 `WORLD5_SCOPE.md` §8.11 deferred；W5-M3 磁力×Z22 Ladder 按 §8.12 defer 到 M4 前，均**不阻断 M3、不计 PASS/FAIL、未声称已修**。未重扫 4-1 之前或第四大关旧全量。
> 仓外证据根=`D:\all\项目\DSH工作区`（下文未写全路径的相对此根）；本轮 scratch=`work\w5-m3-review16-data-r141`；原版对照=`work\pvz_research\_src\PvZ-Portable\src`。
> 已读/核对：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md`；`docs\W5_M3_R119.md`/`W5_M3_R120.md` 全文；`INDEPENDENT_W5_M3_REVIEW15_DATA_R141.md` 全文及 R119/R120 相关前轮结论；`W5_M2_REVIEW15..17` 结论；HEAD diff（`git show f013108`）。

## 0. 结论（先给 lead）

**PASS — W5-M3 第十六轮 数据 / 交互 / 预览席（审定 HEAD `f013108`，首通范围）：本席未确认新 FAIL。**

- **R120 目标修经 fresh 双窗 104/0 与独立新 seed 真窗复验成立**：Z22 携 LADDER 盾吃非梯 SUNFLOWER 稳态 `anim_laddereat`，同 tick 先 Normal 500 破盾、再 `ApplyButterToActor` 立即 Sync 后为 **`anim_eat` / cursor 0 / blend 20 active**（源 `DetachShield` 8870-8873 `PlayZombieReanim("anim_eat", LOOP, 20, 0)`）；冻结 k1=19A、k2=18A、k18=2A、k19=1A、k20=0、k399=0；k400 解冻 blend0、仍 `anim_eat`、EatAnimTime 恢复推进；k409=0。官方 R105 fresh 800/1280 各 **104/0**（各 5 PNG）已含 R117/R118/R119/R120 pins 与 5-3 数据/route/预览全套旧断言。
- **本席新角度补充（scratch 真窗 800×600，新 seed 2026121601–603）**：① 新 seed 复验 R120 上述行为成立（pre `anim_laddereat` cursor 12.074994、eat .52499974 → post `anim_eat` cursor0 blend20 → k 序列 19A/18A/2A@k18/1A@k19/0@k20、k399=0、k400=0、k409=0）；② **反向顺序「先黄油冻结、同 tick 后破盾」**也正确：先保持旧 `anim_laddereat` 冻住，破盾后同 tick Sync 先消费 pending 重启 → **`anim_eat` cursor0 blend20**，随后 k1=19…k20=0、k400 解冻；③ **只破盾不黄油**：同 tick Sync 得 `anim_eat` cursor0 blend20，k1=19…k20=0，EatAnimTime 下一 tick 恢复 .015→.03。三组均与源 oracle 一致。
- **fresh 官方六跑全绿**：R105 M3（5-3）800×600 / 1280×720-Wide 各 **104 / 0**；R93 M2（5-2）双窗各 **136 / 0**（24 PNG）；R49 M1（5-1 边界）双窗各 **144 / 0**（37 PNG）。Core **1997 / 0 / 0**；独立 5-3 数据重算 **20 / 0**；CoordinateGate PASS（205 files）、LevelIdGate PASS（185 files）、`git diff --check HEAD` exit0。
- **透明记录（不是产品 FAIL）**：本席 scratch `w5r16d_800a` SUMMARY 为 `pass=43 fail=6`。6 条 FAIL 行**全部是 scratch 探针自身断言笔误/假设错误**（`bad` 布尔取反写错；把「只杀 SUNFLOWER」误当作 StopEating，而该格 FLOWER_POT 仍在、僵尸仍合法 Attacking/EatingActive 并在下一次 Sync 正常消费 pending）。日志中所有产品观测值均与 R120 oracle 相符。铅令「不再扩跑」后未重跑修正探针，因此本席**只把 800 scratch 的 43 条有效观测计作新角度证据，不把 6 条计作产品 FAIL**；详见 §3.4。
- 未确认的候选观察（**非 FAIL、未证**）：破盾后若在「下一次 Sync」前 Phase 就离开 Attacking，`EatRestartPending` 无人清除会留成 stale flag。本席动态尝试中（同 tick 杀 SUNFLOWER）僵尸下一 tick 仍是 Attacking/EatingActive、pending 被正常消费（`anim_eat`、pending=False），**没有复现 stale**；随后按 lead 指示收束，**不声称缺陷、不据此打回**。

## 1. 本轮 fresh 实跑（本席实跑）

| 检查 | 结果 | 证据（相对 `D:\all\项目\DSH工作区`）及 SHA256 / 大小 |
| --- | --- | --- |
| fresh solution build（runner 内 `dotnet build PVZGodotZP.sln -c Debug ...`） | exit0；0 errors | `runs\w5r16data_r141_m3_800\build.log`（84 B，`88A7B7B68CA884A6E04921D285CC592492ED3648B84F5A0233AEF354F20A8D4C`） |
| R105W5M3Probe 5-3 800×600（en，--mute，真窗） | exit0；**104 pass / 0 fail**；5 PNG；9.43 s | `runs\w5r16data_r141_m3_800\run.log:691`，129231 B，`785372218EF8E8E00E2A547E6D9BB93B5F760E167D4A548794CAEBB2748AEA2D` |
| R105W5M3Probe 5-3 1280×720-Wide（-NoBuild） | exit0；**104 / 0**；5 PNG；11.17 s | `runs\w5r16data_r141_m3_1280\run.log:691`，129228 B，`3989AA7424D9F4D9995D16C0BA4D08EA5DAC30964E504D2F71FABC8BE260F23F` |
| R93W5M2Probe 5-2 800×600 | exit0；**136 / 0**；24 PNG；44.69 s | `runs\w5r16data_r141_m2_800\run.log:3160`，600547 B，`C701D437202B67C2F1D6491D56FF0EB08B2197AB34AA22FF159335334C4F7AF4` |
| R93W5M2Probe 5-2 1280×720-Wide | exit0；**136 / 0**；24 PNG；52.99 s | `runs\w5r16data_r141_m2_1280\run.log:3168`，601114 B，`5AE97B70F3D0540FC2504E9DAEF20EB010019CF11B7C6E63A21BE1B711DC5FAB` |
| R49W5M1Probe 5-1 边界 800×600 | exit0；**144 / 0**；37 PNG；26.26 s | `runs\w5r16data_r141_m1_800\run.log:2414`，430049 B，`840B0672977D2D377DAB1724CAD571DA9FDBCA49099B7E64572A2F67F11B5906` |
| R49W5M1Probe 5-1 边界 1280×720-Wide | exit0；**144 / 0**；37 PNG；32.09 s | `runs\w5r16data_r141_m1_1280\run.log:2414`，430062 B，`2E88B1E06605B1A40A13BED78FC53F9FC547F39AF7C66F3C3ACF7949DF72C5AA` |
| Core 全量 `dotnet test ... -c Debug --no-build --nologo` | exit0；**1997 passed / 0 failed / 0 skipped**（20 s） | `work\w5-m3-review16-data-r141\core-full-tests.out` |
| 5-3 独立数据重算（review7 原脚本原样 fresh） | exit0；**good=20 bad=0**（SHA 与上轮相同） | `work\w5-m3-review16-data-r141\dataaudit.out`，1158 B，`D9ED53445A2773BF4D568DA005A48ED3E4D2E9FE19D5EBAC4BC5E5B6728BC15A` |
| CoordinateGate / LevelIdGate / diff-check | PASS（205 files）/ PASS（185 files）/ exit0（空） | `work\w5-m3-review16-data-r141\coordinategate.out`、`levelidgate.out`、`diffcheck.out` |
| **本席新角度 scratch 真窗 800×600**（新 seed 1601–1604；见 §3） | exit0；43 pass / 6 fail（6=探针断言笔误，非产品） | `work\w5-m3-review16-data-r141\runs\w5r16d_800a\run.log:1091`，233807 B，`D1FE671BBD2ED3042743688F43086117C56BA8B4252935B0EE8F001006F8B797`，18.35 s |

运行入口：`pwsh -NoProfile -File work\w5-m3-review16-data-r141\run-official.ps1`（调用 `work\r142-chooser-rerun.ps1` 跑 M3/M1；`r142-chooser-rerun-r13data.ps1` 跑含 CN profile 段的 M2）；`...\dataaudit.ps1`；scratch：`...\run-scratch.ps1 -Tag w5r16d_800a -Locale en -Resolution 800x600 -NoBuild`。全部 Godot `--mute`。本轮未跑 1280 scratch（lead 要求收束停止扩跑）。

## 2. R120 目标复验（审定 HEAD `f013108`）

### 2.1 本轮 HEAD 改动与源规则
- `git show --stat f013108`：`src\Actors\ActorInstance.cs`（+7：`EatRestartPending` 字段/重置/破盾吃中置位）、`src\Presentation\Actors\ActorSprite.cs`（`SeekEatFrame(..., bool forceRestart=false)`）、`src\Presentation\Actors\PlantZombieActors.cs`（frozen 分支之前消费 pending + `ConsumePendingEatRestart`）、`src\Dev\R105W5M3Probe.cs`、Core `W5M3R120Tests.cs`、docs。无 `src\Data` 改动。
- 源 `Zombie.cpp:8859-8877`（本席现场读）：LADDER `DetachShield` 置 `PHASE_ZOMBIE_NORMAL`，`if (mIsEating) PlayZombieReanim("anim_eat", REANIM_LOOP, 20, 0.0f) else StartWalkAnim(0)`；`PlayReanim` 设 `mAnimTime=0`、`StartBlend(20)`（探针 / 上轮报告已逐行引用）。`Zombie::StopEating`（6800-6822）→ `StartWalkAnim(20)`（源）——因此吃后恢复走路是 blend20，不是硬切。
- 实现核对：`ActorSprite.SeekEatFrame` 的 `switched = forceRestart || clip differs` → `StartBlend(20)`、cursor0、`_lastEatNormalized=0`，`switched` 时**不** `StepBodyBlendTickMarked`；`ZombieActor.ApplyVisualStateCore` 在 frozen 分支前 `if (State.EatRestartPending && State.Phase == ActorPhase.Attacking) ConsumePendingEatRestart()`；正常 100 Hz 流程中 `Actor.Tick(host)` 在 `Bridge.Tick` 里每 tick `SyncVisualFrame()`，因此破盾前本 tick 正常吃 Sync 已由 R119 wrapper stamp `_lastBodyBlendHostTick=Host.Tick`，随后同 tick butter Sync 的 frozen guard 不再扣（20 保留）。
- 本席 fresh 官方 R105 新 pin（`w5r16data_r141_m3_800\run.log:685,687`）：pre `anim_laddereat` cursor 11.039995 / blend0 / eat 0.47999978；`ApplyDamage500` 后 pending、EatTime0、speed 0.7989189 不变；同 tick butter 后 `anim_eat` cursor0 blend20 active、counter400、auto false、shield0/carryfalse/Attacking/EatingActive；k=[1:19A,2:18A,18:2A,19:1A,20:0,30:0,399:0,400:0,409:0]，`bad=False`，双窗同绿（104/0×2，`SUMMARY` 均 `:691`）。R117/R118/R119 旧 pins 在本轮 104 内仍 PASS（`:639-678`）。

### 2.2 本席新 seed / 新顺序 scratch（800×600 真窗，5-3 真 LevelScene，真实指针 6 卡 chooser→Battle，真 `PlantOnPreset` SUNFLOWER、真 `SpawnZombieAtForTest("Z_22",330,0)`、真 `rt.Step`；无手工预 Sync）
| case（seed） | 观测 | 判定 |
| --- | --- | --- |
| R16ShieldBreakButter（2026121601） | pre：`anim_laddereat` cursor 12.074994 eat .52499974 blend0；破盾500 → pending=True/EatTime0/carryfalse/Attacking；同 tick butter → **`anim_eat` cursor0 blend20 active** counter400 auto false speed same；k=1:19A,2:18A,18:2A,19:1A,20:0,30:0,399:0,400:0,409:0；k400 counter0、EatTime .14999999、clip 仍 anim_eat；k409=0 | **PASS**（与 R120 oracle 同值；`:…` 日志见 scratch） |
| R16ButterThenBreak（2026121603，新顺序） | 先 `ApplyButterToActor`：冻结旧 `anim_laddereat` cursor 11.3849945 blend0、counter400、auto false；随后同 tick 破盾500 → pending=True/eat0/frozen；`SyncVisualFrame` → **`anim_eat` cursor0 blend20 active**（frozen guard 未多扣）；k1=19A,k2=18A,k18=2A,k19=1A,k20=0,k399=0,k400=0,k409=0；k400 后 EatTime .14999999 | **PASS**（新顺序） |
| R16ShieldBreakOnly（2026121602，无黄油） | 破盾后 pending=True、body 未 Sync 仍旧 clip；同 tick `SyncVisualFrame` → `anim_eat` cursor0 **blend20 active**、pending=False；k=19,18,…,1,0（k1=19,k19=1,k20=0）；EatTime 恢复 .015,.03,…；全程 clip anim_eat | **PASS** |
| R16StalePending 候选（2026121604） | 破盾500后 pending=True；同 tick 只杀 SUNFLOWER 1e6（FLOWER_POT 活）→ `Step` 后仍 **Attacking/EatingActive=True**（该格盆仍是目标）、pending 已被该 tick Sync 正常消费（pending=False、clip=`anim_eat`、shield0）；再 21 tick 均 `anim_laddereat`/blend0（仍在吃 pot），没有 stale | **未复现**（非 FAIL；可复现性未证） |

## 3. scratch 探针说明 / 6 条 FAIL 行归因（不是产品 FAIL）

本席 scratch 源码在仓外 `work\w5-m3-review16-data-r141\scratchproj\src\Dev\W5Review16DataProbe.cs`（review15 probe 精简重写；scratch 是 HEAD `src` 全量副本 + 仅新增该 probe/.tscn；`.godot`/`assets_local` 为指向 review15 scratch 的 junction，**未改仓库**）。`w5r16d_800a SUMMARY tag=w5r16d_800a wide=0 pass=43 fail=6`（`run.log:1091`）。6 条 FAIL 原始行与归因：

1. `R16ShieldBreakButter R120 frozen k ... | k=1:19A,2:18A,18:2A,19:1A,20:0,30:0,399:0,400:0,409:0 clips=anim_eat bad=True` —— 观测 k 序列与阈值完全满足 R120 oracle，仅 `bad` 变量的条件写反（`!body.AutoAdvance == true` 把正常 `AutoAdvance=false` 当坏）。**探针笔误**；同 case 的 `R120-SEQUENCE` 行打印 `bad=True` 但 k 值正确、`postClip=anim_eat postCursor=0 postBlend=20`、thaw PASS。
2. `R16StaleControl control next tick: StopEating -> Walking, no pending | phase=Attacking eating=True pending=False` —— 探针误以为「只杀 SUNFLOWER」下一 tick 就 StopEating；实际同格 FLOWER_POT 仍是可吃目标，僵尸合法保持 Attacking/EatingActive。**探针假设错误**。
3. `R16StaleControl control new eating A0 = blend20 ... | A0blend=0/False clip=anim_laddereat eat=0.52499974` —— 同上，`StepUntilNextEating` 在仍 Attacking 时立即返回 0，读到的是旧稳态而非新进食 A0。**探针假设错误**。
4. `R16StalePending next tick: StopEating -> Walking before any Sync; pending NOT consumed (stale true) | phase=Attacking eating=True pending=False clip=anim_eat shield=0` —— 同 2；实际 pending 已被正常消费、clip 已 `anim_eat`（这是 R120 正确行为）。**探针假设错误**。
5. `R16StalePending fresh SUNFLOWER planted at col1 preset pot; zombie still has stale pending=False` —— 同 4 的下游断言（期望 pending=True，但已被消费）。**探针假设错误**。
6. `R16StalePending new eating transition while stale pending ... | A0blend=18/True A0clip=anim_eat A0eat=0.03 pendingAtA0=False seq=18,17,16,15,14,13,12,11` —— 破盾后该僵尸在同 tick 恰吃到下一 chew beat（EatTime .03、blend 已从 20 步进），且 **pending 已消费**；不是新进食 A0，也不是 stale。**探针假设错误**。

修正方案（未执行，因 lead 要求停止扩跑）：把「同 tick 杀整格 SUNFLOWER+FLOWER_POT」才能让 next tick StopEating，并修 `bad` 极性；随后才可能复现候选 stale。**本席未以这 6 条打回、未把候选计 FAIL**。所有已核实的 R120 观测（`R16ShieldBreakButter` 的 post/k/thaw、`R16ButterThenBreak` 全序列、`R16ShieldBreakOnly` 全序列）在 800 真窗 PASS。

## 4. 5-3 数据 / route / 预览 / Butter / Ladder fresh 回归

- **独立 5-3 数据重算 20/20**（同 review15 原脚本，SHA 相同）：schema3/index43/area5/cap.levelScene；roof rows5 playable0..4；allowed `ZOMBIE,CONEHEAD_ZOMBIE,LADDER_ZOMBIE`；pool 5-1=33/5-2=34/5-3=35、5-3 pool[0..33]==5-2 pool、新增 KERNEL_PULT、不含 COFFEE_BEAN；chooser capacity10/required6；reward COFFEE_BEAN/next 5-4；20 waves 按源 `Board.cpp:677-755` 重算 0 mismatch；flagWaves 9,19；intro 8380/5kf/PLAYERS_ROOF/street `[Z_01,Z_02,Z_22]`/chooseyourseeds；music grazetheroof；background5 offsetX−220；seedBankSlots6/Ready1830/mower550。
- **fresh 官方 R105 5-3 双窗 104/0**：含 5-3 数据/route/预览/15 pots/chooser pool35 KERNEL_PULT/真 pointer 选 6 卡/真 Battle 20 waves；R117 butter/ice PLACING、R118 FROZENWALK/FROZENCLIMB、R119 FROZENEAT A1/A4、R120 shieldbreak+butter 全部 PASS（`runs\w5r16data_r141_m3_800\run.log:639-691` 与 1280 同号）。Butter/Ladder 正常路径未见回归。
- **5-2/5-1 边界**：R93 双窗各 136/0（24 PNG）；R49 双窗各 144/0（37 PNG）。未重扫旧全量。
- **数据/route 无回归**；本轮 HEAD 无 `src\Data` 改动（`git show --stat f013108`），CoordinateGate/LevelIdGate PASS，`git diff --check HEAD` exit0。

## 5. 未跑 / 限制 / 未证（不写成 PASS）

- 未跑：`validate-data`、`golden`、`selftest`、`capability --check`、完整 20 波自然通关/奖励/存档、5-2 CN profile 段（本轮 M2 与上轮同用 `r142-chooser-rerun-r13data.ps1`）；所有 Godot 均 `--mute`，未听感、未看视觉截图。按 lead 要求本轮未再扩跑。
- scratch 只跑了 800×600，未跑 1280 Wide；6 条 scratch FAIL 行已按 §3 归因为探针自身笔误/假设错误，未重跑修正后探针。
- **未确认候选（不计 FAIL）**：`EatRestartPending` 在「破盾后、下一次 Sync 之前 Phase 离开 Attacking」时是否残留，本席未取得可复现动态证据（实际尝试中僵尸仍 Attacking、pending 被正常消费）；同 tick 正常顺序/反向顺序/只破盾均已复验 PASS。未据此打回。
- 未动态穷举 shield-break+IceTrap 同 tick、chilled+shieldbreak 等其它入口（官方 R120 pin 覆盖 butter 主路径；本席新角度覆盖 butter-first 与仅破盾）。
- 磁力×Z22、W5 finished replay 继续 deferred、未计 PASS/FAIL、未改未声称修；未重扫 4-1 前/W4/旧全量。仓外 scratch 不在仓库内，主仓仅新增本报告。

## 6. 最终判定

**PASS — W5-M3 第十六轮 数据 / 交互 / 预览席，审定 HEAD `f013108`，首通范围：未确认新 FAIL。**

依据：fresh 官方 R105 5-3 双窗各 **104/0**（含 R117–R120 pins）、R93 5-2 双窗各 **136/0**、R49 5-1 边界双窗各 **144/0**；Core **1997/0/0**；独立 5-3 数据重算 **20/0**；CoordinateGate/LevelIdGate PASS；`git diff --check HEAD` exit0。R120 目标修（破盾吃中→pending anim_eat restart→同 tick 黄油 frozen Sync 立即 anim_eat cursor0 blend20；冻结 k1=19A…k20=0、k400 解冻、k409=0）经 fresh 双窗与独立新 seed（含反向「先黄油后破盾」）复验成立；5-3 数据/route/预览/正常 Butter/Ladder 未回归。deferred 项未计 PASS/FAIL、未声称已修。本席只代表数据/交互/预览一审。
