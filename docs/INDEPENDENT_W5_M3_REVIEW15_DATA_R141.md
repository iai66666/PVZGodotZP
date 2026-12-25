# W5-M3 第十五轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m3-review15-data`（只读数据 / 交互 / 预览席；未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review15`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`ac8cc6e34587fc580c248af4ae42ec437d2bc42f`（`ac8cc6e`，R119 第十四轮唯一 FAIL 全修）。开工 `git status --short` 为空；本席未改 production/test/data、未 commit，仓内只新增本文件。
> 范围：只验 **5-3 / 5-2 / 5-1 边界 / R119 近期改动**，**首通**。W5 finished-adventure replay 与 W5-M3 磁力×Z22 Ladder 按 `WORLD5_SCOPE.md` §8.11/§8.12 **deferred**，不阻断、不计 PASS/FAIL、未声称已修。未重扫 4-1 之前或第四大关旧全量。
> 仓外证据根=`D:\all\项目\DSH工作区`（下文未写全路径的相对此根）；本轮 scratch=`work\w5-m3-review15-data-r141`；原版对照根=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。
> 已读/核对：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §0/§2/§5/§8；`docs\W5_M3_R105..R119.md` 全文；`INDEPENDENT_W5_M3_REVIEW1..14_DATA_R141.md`（R14 全文，1–13 结论/FAIL 段）及相关 MECH/VISUAL 摘录；`W5_M2_REVIEW15..17_DATA_R141.md` 结论与边界。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第十五轮 数据 / 交互 / 预览席（审定 HEAD `ac8cc6e`，首通范围）：新 FAIL = 1，`W5-M3-R15-DATA-01`（中；G2 状态被打断后的旧 clip / 旧 cursor；5-3 首通可达，需同 tick 命中）。**

- **R119 目标修（统一 body blend-step mark；非切换吃动画 tick 不再同 tick 双扣）经本席 fresh 双窗、新 seed、新冻结入口复验成立。** 不变量成立：非切换 tick 的黄油命中 `postImmediate == pre`，k1=pre−1…k(pre)=0，逐 tick 恰一次；切换 tick A0 仍为 20→19→…→0；冻结期 `EatAnimTime/cursor/X/AutoAdvance` 冻结，解冻 k400 续走；重复 Sync、连续两次 `ApplyButterToActor`、IceTrap 冻结、已 chill 吃相冻结、短冰冻到期同 tick 再黄油均未双扣。纯 R119 新角度 scratch 双窗各 **80 pass / 0 fail**（`w5r15d_800c` / `w5r15d_1280c`）。
- **fresh 官方六跑全绿**：R105 M3（5-3）800×600 / 1280×720-Wide 各 **102 / 0**；R93 M2（5-2）双窗各 **136 / 0**；R49 M1（5-1 边界）双窗各 **144 / 0**、VALUES 各 **91 / 0**。Core **1996/0/0**、独立 5-3 数据重算 **20/0**、CoordinateGate/LevelIdGate PASS、`git diff --check HEAD` exit0。
- **本轮新 FAIL（独立新角度，不是 R119 回归）**：`Z_22` 正携 LADDER 护盾在非搭梯目标（SUNFLOWER）上 `Attacking/EatingActive` 啃食，straight 命中把护盾打到 0 后，**同一 100Hz tick 内** BUTTER 命中（`UpdateProjectiles` 真实伤害→ApplyButter 顺序）。项目 `ActorInstance` 确实把 `EatAnimTime` 归 0、`LadderCarrying=false`，但 `ApplyButterToActor` 的即时 `SyncVisualFrame` 进入 **frozen 分支并在 Attacking 选 clip 之前 return**，因此 body 仍是旧的 `anim_laddereat`、旧 cursor `11.729994`、blend0；源 `DetachShield` 已在命中时 `PlayZombieReanim("anim_eat", LOOP, 20, 0)`，应是 `anim_eat` frame0、cursor0、blend20 active。动态 **800×600 与 1280×720-Wide 逐字同值**；新角度 scratch 各 **87 pass / 1 fail**（唯一 FAIL；后续 30 个冻结 tick 仍旧 clip/cursor，staleClipTicks=31，counter 370）。
- 5-3 数据 / route / 预览 / 正常 Butter / Ladder 官方 fresh 证据未回归；磁力×Z22、finished replay 仍 deferred、未计 PASS/FAIL。本席仅代表数据/交互/预览席；按 FIDELITY_GATES §4 有新 FAIL 就应打回，修后重走三席。

## 1. 本轮 fresh 实跑（本席实跑）

| 检查 | 结果 | 证据（相对 `D:\all\项目\DSH工作区`）及 SHA256 / 大小 |
| --- | --- | --- |
| fresh solution build（runner 内 `dotnet build PVZGodotZP.sln -c Debug ...`） | exit0；0 errors（255 warnings） | `runs\w5r15data_r141_m3_800\build.log`（86 B，`9BFD5FA1C903D55AD582F1E7B8765B0603E20B4445527C45874C57EC7F868D79`） |
| R105W5M3Probe 5-3 800×600（en，--mute，真窗） | exit0；**102 pass / 0 fail**；5 PNG；17.07 s | `runs\w5r15data_r141_m3_800\run.log:682`，127449 B，`D64DC64ABBF72A2588D0E17A09E062EFA9AE306A23A59F734E2C9D987C400D4B` |
| R105W5M3Probe 5-3 1280×720-Wide（-NoBuild） | exit0；**102 / 0**；5 PNG；9.39 s | `runs\w5r15data_r141_m3_1280\run.log:682`，127304 B，`E5CF510783A9FDC62F1FCEF3B22E54F57C3390F8469603AAB6FEE62A08E69325` |
| R93W5M2Probe 5-2 800×600 | exit0；**136 / 0**；24 PNG；44.85 s | `runs\w5r15data_r141_m2_800\run.log:3160`，599929 B，`7F9B1A8C63F283A8A2A7A6FB8FB6AA8046D7BAFB606C87FE5506C46B3077F6A2` |
| R93W5M2Probe 5-2 1280×720-Wide | exit0；**136 / 0**；24 PNG；47.19 s | `runs\w5r15data_r141_m2_1280\run.log:3168`，601115 B，`2E44AE03CE54F34CEB541D6FF53D933FA909D7C83242FF91875BA65E0B0610B0` |
| R49W5M1Probe 5-1 边界 800×600 | exit0；**144 / 0**；VALUES **91 / 0**；37 PNG | `runs\w5r15data_r141_m1_800\run.log:536,2414`，430049 B，`16990B4304E8BF7F42574B71B6BE4B9D1C432D42F97D9D8220076CD8C42EF94E` |
| R49W5M1Probe 5-1 边界 1280×720-Wide | exit0；**144 / 0**；VALUES **91 / 0**；37 PNG | `runs\w5r15data_r141_m1_1280\run.log:536,2414`，430062 B，`626F51152719DABD9ADD9D61C98087529B76343C0958337D7DED83DD6CE39D14` |
| Core 全量 `dotnet test ... -c Debug --no-build --nologo` | exit0；**1996 passed / 0 failed / 0 skipped**（22 s） | `work\w5-m3-review15-data-r141\core-full-tests.out` |
| 5-3 独立数据重算（review7 原脚本原样 fresh，SHA同） | exit0；**good=20 bad=0** | `work\w5-m3-review15-data-r141\dataaudit.out`，`D9ED53445A2773BF4D568DA005A48ED3E4D2E9FE19D5EBAC4BC5E5B6728BC15A` |
| CoordinateGate / LevelIdGate / diff-check | PASS（205 files）/ PASS（185 files）/ exit0 | `work\w5-m3-review15-data-r141\coordinategate.out`、`levelidgate.out`、`diffcheck.out` |
| **R119 新角度 scratch 真窗 800×600**（新 seed 1501–1509） | exit0；**80 / 0** | `work\w5-m3-review15-data-r141\runs\w5r15d_800c\run.log`，417649 B，`14D4F133513EA8B95D523E24599EDEE0DCC4E732A616D5AA4C85AAFF0B1EA747`；SUMMARY `:1949` |
| 同 DLL 1280×720-Wide | exit0；**80 / 0** | `...\runs\w5r15d_1280c\run.log`，421088 B，`E3D241ED15B4236480A2C54A6346C61C3954A1889E2C6D2289FDB10CC2F45AEE` |
| **加测 SHIELDBREAK 新角度的 800×600**（同 9 case + 1 新 case，新 seed 1510） | exit0；**87 / 1**（唯一 FAIL=新 FAIL） | `...\runs\w5r15d_800d\run.log:2157-2161`，463915 B，`26413D279CA85FBC02BAECCE46BCEF031215C0C380213C2451FAB9102D6525AC`；SUMMARY `:2161` |
| 同 DLL 1280×720-Wide | exit0；**87 / 1**（同值） | `...\runs\w5r15d_1280d\run.log:2157-2161`，463237 B，`493275ADEFFDDA1ED11CB452DACE17AD6238EEE11146A2165120B197EABD7D50`；SUMMARY `:2161` |

运行入口：`pwsh -NoProfile -File work\w5-m3-review15-data-r141\run-official.ps1`（调用 `work\r142-chooser-rerun.ps1` 跑 M3/M1；`r142-chooser-rerun-r13data.ps1` 跑含 CN profile 段的 M2）；`pwsh ... work\w5-m3-review15-data-r141\dataaudit.ps1`；scratch `run-scratch.ps1 -Tag ... -Locale en -Resolution ... [-Wide -NoBuild]`。全部 Godot 均 `--mute`。

## 2. R119 目标复验成立（新 seed / 新冻结入口 / 边界）

### 2.1 源规则与实现
- 源 `Reanimator.cpp:505-509`：每次 `Reanimation::Update` 无条件对每条 active track 的 `mBlendCounter--`，不看 rate/clip；`Zombie.cpp:4400/4649-4657` 冻结只停 actions/position，`UpdateReanim` 仍跑。因此一个 100Hz 更新只允许扣一次。
- R119 `ActorSprite.cs:35-55,883-888,1135-1136,...` 同一 `_bodyBlendSteppedInCurrentApply` mark；`ZombieActor.ApplyVisualState()`（`PlantZombieActors.cs:1920-1934`）wrapper 在核心 apply 后据 mark 写 `_lastBodyBlendHostTick=Host.Tick`；frozen 分支自身 Step 后 `MarkBodyBlendStepped()`（`:2208-2212`）。普通 `SeekEatFrame` 非切换 tick 在 `ActorSprite.cs:1135-1136` Step 时现在被 wrapper stamp。

### 2.2 本席仓外 scratch 真窗（非 headless；真实 LevelScene 5-3、真 chooser 6 卡、真种 WALL_NUT、真 `SpawnZombieAtForTest("Z_01",330,0)`、`rt.Step()`；`ApplyButterToActor` 是真实 BUTTER 命中同一桥）

纯 R119 角度（`w5r15d_800c` / `w5r15d_1280c`，各 80/0；数值双窗同）：

| case（新 seed） | 冻结前（真实 Body） | 紧接冻结（同 tick） | k1 … 归零 / 正数 tick | 判定 |
| --- | --- | --- | --- | --- |
| Butter A0 切换 tick（1501） | `anim_eat`、b20 active、EatingActive=false | 19 active，Auto=false | `18,17,…(k18=1),k19=0`，positive18 | **PASS**（frozen 分支补当 tick 唯一一次） |
| Butter A1 非切换 pre-beat（1502） | `anim_eat` b19 active、EatingActive=false | **仍19** active | k1=18,k18=1,k19=0，positive18 | **PASS**（R119 目标） |
| Butter A2 非切换（1503） | b18 active、EatingActive=true | **仍18** | k1=17,k17=1,k18=0，positive17 | **PASS** |
| Butter A4 EatingActive（1504） | b16 active、EatTime .044999998 | **仍16** | k1=15,k15=1,k16=0，positive15 | **PASS**；双窗同值 |
| IceTrap A1（1505） | b19 active | **仍19**、counter0、ice400 | k1=18…k18=1,k19=0 | **PASS**：R119 wrapper 同样覆盖 ice 非切换吃相 |
| IceTrap A4（1506） | b16 active | **仍16**、ice400 | k1=15…k15=1,k16=0 | **PASS** |
| 连两次 `ApplyButterToActor` A2（1507） | b18 active | 两次均true、第二次reset400；body **仍18** | k1=17…k18=0 | **PASS**（同 tick 重复 Apply/Sync 幂等） |
| 先 `ApplyChillToActor(6000,.4)` 后黄油 A2（1508） | b18 active、chilled | **仍18** | k1=17,k2=16,k4=14,k8=10,k14=4,k15=3,k16=2,k17=1,k18=0；positive17；解冻 EatTime .072 与冻结 .027 | **PASS**（chilled 不改变每 tick 一次 blend 扣减） |
| 短 Ice=5 到期再冻结 A2（1509） | b18 active | 仍18、ice5 | k1..k6=`17,16,15,14,13,12`；k4 前 clock/X 全冻结；k5 解冻正常吃 seek；k6 后同 tick 再 `ApplyButter` 仍 **12**；随后 11,10,9,8 | **PASS**（不补扣/不再双扣） |

- 所有上述长冻结都逐 tick 断言 k1..k399：`ButteredCounter=400−k`（Ice 时 `IceTrapTicks=400−k` 且 counter0）、`EatAnimTime`/`Body.Cursor`/`X`/`Phase=Attacking`/`EatingActive` 保持、`AutoAdvance=false`；k19/k20/k399=0；k400 解冻 `EatAnimTime` 增长、counter/ice=0、blend0，k409=0。`clockBad=False counterBad=False`（1507 的第二次 Apply 把400重设，随后依正常递减，无额外 body 扣减；1508 在冻结前先 chill，同样无额外扣减）。
- 因此 R14-DATA-01 的同 tick 双扣已消失；R119 新角度中，**非切换 tick 的 butter / ice / 重复 butter / chilled-butter / 短冻结后重冻结**均无回归。切换 tick A0 仍按既有 source oracle `20→19`。
- 透明记录：首版 scratch 曾因本席探针断言笔误（把结冰 thaw 后已重设的400与后续 Step 后的 counter混比）得到假 FAIL；只改仓外 scratch 探针后重跑，`800c/1280c` 80/0。未将未修正日志计作产品 FAIL。

## 3. 新 FAIL 详证 — W5-M3-R15-DATA-01：破盾吃相 + 同 tick 黄油冻结仍持旧 `anim_laddereat` / 旧 cursor

### 3.1 源版 oracle（逐行）
- `Board.cpp:4981-5002` `UpdateGameObjects` 顺序：plants → **zombies（含 `Zombie::Update`→`UpdateReanim`）** → **projectiles**。命中发生在该 tick zombie 更新之后；后续 projectile 更新内无第二次 `UpdateReanim`。
- `Zombie.cpp:7592-7601` `DropShield` 对 `SHIELDTYPE_LADDER` 先 `DetachShield()`；`Zombie.cpp:8846-8886` `DetachShield` 对 LADDER 的 eating 分支（`:8869-8873`）：`mZombiePhase = PHASE_ZOMBIE_NORMAL; if (mIsEating) PlayZombieReanim("anim_eat", ReanimLoopType::REANIM_LOOP, 20, 0.0f);`；否则才 `StartWalkAnim(0)`。
- `Zombie.cpp:2898-2910 PlayZombieReanim → Reanimation::PlayReanim`（`Reanimator.cpp:1335-1345`）：`theBlendTime=20>0` 立即 `StartBlend(20)`（`:1083-1100` 设每条 track `mBlendCounter=20`）；`SetFramesForLayer`（`:1065-1073`）把 `mAnimTime=0.0f / mLastFrameTime=-1.0f`；`anim_eat` 当帧从 frame0 起。
- 所以：若本 tick 一颗**不绕盾的直射弹**把 Z22 LADDER 从 >0 打到 0，随后本 tick 一颗 BUTTER（`ApplyButter` 不改变 clip、仅 counter400/rate0）命中，则命中后、下一次 UpdateReanim 前源版 body 已为 **`anim_eat`、cursor0、blend20 active**；随后冻结的每 tick 从19递减，绝不继续旧的 `anim_laddereat`。

### 3.2 项目路径（HEAD `ac8cc6e`）
- `src\Level\LevelRuntime.Update.cs:503-508`：真实 BUTTER lob 命中先 `combat.ApplyDamageToActor(...)` 再 `if (lob.ProjectileId=="BUTTER") combat.ApplyButterToActor(...)`；直射子弹命中在 `:626` 走同一 `ApplyDamageToActor`。
- `src\Level\ActorSceneBridge.cs:1718-1721` `ApplyDamageToActor` 只调 `ActorSimulation.ApplyDamage`，不 Sync；`:1844-1852` `ApplyButterToActor` 成功后立即 `actor.SyncVisualFrame()`。
- `src\Actors\ActorInstance.cs:1045-1071` shieldDepleted LADDER 分支：置 `LadderCarrying=false` 等、`if (EatingActive) { EatAnimTime=0; EatAnimLastTime=-1; }`、保留 `Phase=Attacking`；**没有在此处启动 anim_eat clip/blend**，依赖后续 `ApplyVisualState` 的 Attacking seek。
- `src\Presentation\Actors\PlantZombieActors.cs:2196-2213`：frozen 分支 `HoldBodyForIceTrap();`，仅对旧 body 做 guard Step，随后 `return`，**在 `:2326-2359` 的 `case Attacking` clip 选择之前**。`:2352-2357` 的 `ladderEatClip` 仅在 `State.LadderCarrying` 时使用；现在 carry已false，若走到 Attacking 会选择普通 `anim_eat`，但 frozen 提前返回令其永远走不到。
- `src\Presentation\Actors\ActorSprite.cs:1120-1138 SeekEatFrame` 的 `switched → StartBlend(20)` / cursor=`normalized*(count−1)` 只会在 thaw 后重新选 clip 时才发生；在 400 tick 冻结内不执行。
- 因而同 tick shield hit + BUTTER 的即时 Sync 只做 frozen hold（旧 `anim_laddereat`），不切换；这不是 R119 双扣，而是**冻结状态未在命中时启动源 `DetachShield` 的 clip 切换**。旧 cursor/旧 clip 残留到解冻。

### 3.3 动态复现（真窗，双窗同值）
夹具（仓外 scratch）：完整 HEAD src 副本（robocopy，`src` 1394 files）+ 仅新增 `src\Dev\W5Review15DataProbe.cs/.tscn`；真 `LevelScene` 5-3（profile 43）、真 6 卡 chooser→Battle、真 `PlantOnPreset` 种 SUNFLOWER(2,0)+预置盆、真 `SpawnZombieAtForTest("Z_22",330,0)`；`GroanCounter` 调大隔离噪音；不调 Step/同步伪造。

1. 新 seed `2026121510`。Z22 走到 `Attacking && EatingActive`（真实吃 SUNFLOWER 非搭梯目标，`LadderCarrying=true, ShieldHealth=500`）后继续 30 tick，读真实 `Sprite.Body`：`clip=anim_laddereat, cursor=11.729994, EatAnimTime=0.50999975, MaxBlendCounter=0/HasActiveBlend=false`。正常吃相已稳定，旧 blend 已耗尽。
2. 同一 host tick 调真实桥 `ApplyDamageToActor(handle, 500, DamageKind.Normal)`（等值一颗非绕盾直射弹命中护盾；返回 hitDied=false）：日志/状态 `shield=0, carry=False, eating=True, eatTime=0, phase=Attacking`；Body 仍 `anim_laddereat`（桥不 Sync）。
3. **同 tick** 调 `ApplyButterToActor(handle)`（等值 BUTTER 随后命中；返回true/counter400）：立即 body **`anim_laddereat`、cursor11.729994、blend0/False**，`AutoAdvance=false`。源 oracle 应立即 `anim_eat`、cursor0、blend20/True。
4. 随后连续 30 个真实 `Step`：frozen 分支每 tick 让旧 `anim_laddereat` 同样停帧，`staleClipTicks=31`（含命中后立即的1次 +30tick）；末态 `after30Clip=anim_laddereat, after30Cursor=11.729994, after30Blend=0/False, counter=370`。与源从命中起显示 `anim_eat` frame0 并 blend19..0 不符。

日志原文（800 与 1280 同号同值）：

```text
R15D SHIELDBREAK label=R15ShieldBreakButter seed=2026121510 hitDied=False preClip=anim_laddereat preCursor=11.729994 preEat=0.50999975 afterHitNoSyncClip=anim_laddereat shield=0 carry=False eating=True eatTime=0 phase=Attacking butter=True postClip=anim_laddereat postCursor=11.729994 postBlend=0/False counter=400
R15D FAIL R15ShieldBreakButter SOURCE ORACLE: same-tick shield break + butter => frozen body must already be switched to anim_eat frame0 (DetachShield PlayZombieReanim blend20,mAnimTime0) not old anim_laddereat cursor | postClip=anim_laddereat postCursor=11.729994 postBlend=0/False butter=True oldClip=anim_laddereat
R15D SHIELDBREAK-FROZEN label=R15ShieldBreakButter staleClipTicks=31 after30Clip=anim_laddereat after30Cursor=11.729994 after30Blend=0/False counter=370
R15D SUMMARY tag=w5r15d_800d wide=0 pass=87 fail=1 ...
```

（`w5r15d_1280d` 同号同值；两窗所有 `^R15D` 行归一后只有 tag/wide/visible 与 SUMMARY 行不同，实际业务值与 FAIL 完全一致。本次 `Check` 失败由 `GD.Print` + `GD.PrintErr` 各打一遍，所以 log 中 FAIL 字样成对出现；SUMMARY 的 `fail=1` 与探针 `_failed=1` 是唯一一条产品 FAIL，其余 87 PASS = 前9个R119 case 的80项 + 新 case 的3项 EnterBattle setup + 4项状态检查。）

### 3.4 可达性 / 影响 / 分级
- **5-3 首通内**：allowed 有 `Z_01/Z_02/Z_22`；chooser pool35 已有 PEASHOOTER/SNOW_PEA/REPEATER/THREEPEATER/... 直射（不绕盾）与 KERNEL_PULT；KERNEL/BUTTER 1/4 黄油。Z22 对非搭梯植物（SUNFLOWER 等）携梯吃是首通常态（R105/R106 已以 SUNFLOWER 真窗实测 `anim_laddereat`）。因此「直射弹破护盾」+「同 tick BUTTER 命中」是首通可达组合（必须是同 tick 内顺序：先破盾、后BUTTER；本席动态按真实 `UpdateProjectiles` 的调用顺序复现）。不是 replay、不是磁力、不是 5-4+。
- 影响：从破盾命中起，源已切 `anim_eat` frame0 并做 20t 混合；项目却在冻结期间继续显示旧 `anim_laddereat` 的旧 cursor（本 seed 约 11.73/旧帧），且冻结 `AutoAdvance=false`，至少错误保持 31 个观察 tick；结构上 frozen 分支每 tick 提前返回，直到 400 tick 解冻/其它解冻才会重新选 clip。G2 明列“拔防具/状态被打断不得残留旧 clip/旧 blend/旧 cursor”，属真实动画状态错误；因为要求同 tick 两发命中，频率低，定**中（G2）**。
- 非 R119 引入：R119 之前 frozen 分支也在 Attacking 前返回；本轮混合 rule 只让旧 blend 的扣减幂等，不启动 shield-break 后的新 clip。R119 自身目标修在 §2 全成立；本条是 R15 新换角度发现的 HEAD 残余缺口。

### 3.5 修复方向（供制作，本席未改代码）
- 对齐源 `DetachShield` 的 eating 分支：`shieldDepleted && Ladder && EatingActive` 时不能只重置状态字后等下一常规 seek；需要在命中同 tick 启动 `anim_eat` 的“重启/StartBlend20/cursor0”呈现（或让 frozen 分支在处理 hold 前消费本次 pending clip restart 再 hold）；同时保持 `Phase=Attacking/EatingActive`、不额外 `StartWalkAnim`、不重掷 RNG、不生成错误 ladder。
- 回归建议：seed 2026121510 场景，破盾 + 同 tick `ApplyButterToActor` 后立即断言 `clip=anim_eat, cursor=0, blend20`，随后 frozen k1=19…k19=1,k20=0、解冻 k400 继续正常吃；双窗；另测只破盾不黄油在下一 normal Sync 也切 `anim_eat`，避免修法破坏 R107 已 pin 的吃中盾破 cursor0/不重掷。

## 4. 5-3 数据 / route / 预览 / 正常 Butter / Ladder 回归（fresh 官方）
- **独立数据重算 20/20**：schema3/index43/area5/cap.levelScene；roof rows5 playable0..4；allowed `ZOMBIE,CONEHEAD_ZOMBIE,LADDER_ZOMBIE`；pool 5-1=33/5-2=34/5-3=35、5-3 pool[0..33]==5-2 pool、新增 KERNEL_PULT、不含 COFFEE_BEAN；chooser cap10/required6；reward COFFEE_BEAN/next5-4；20 waves 按源 `Board.cpp:677-755` 重算 0 mismatch（flag9,19、LADDER intro@10,19、缺 CONE 等）；intro 8380/5kf/PLAYERS_ROOF/street `[Z_01,Z_02,Z_22]` cap10/chooseyourseeds；music grazetheroof；background5 offsetX−220；seedBankSlots6/Ready1830/mower550；15 预置盆 3×5。
- **官方 5-3 fresh 双窗**：`:16-20` data v3/pool35/allowed/20waves/intro/music/15pots/route仅5-1..5-3；`:79-80,94` 实际街景预览 `Z_01x6+Z_02x2+Z_22x1=9`、无 Z_05/Z_03/Z_21；`:173` 到 Chooser pool35 hasKernel；`:174-180` 真实 pointer选6卡 bank6；`:235-236` 真Battle exact20 waves/15 pots cols0..2 rows0..4；R119 新 pins `:668-681` 全 PASS（A1 pre19→immediate19→k1=18…k19=0；A4 pre16→immediate16→k1=15…k16=0；399t clock frozen；k400/409 0）。
- **5-2/5-1 边界**：R93 双窗各 136/0（24 PNG）；R49 双窗各 144/0、VALUES91/0 同值（potCount25、cabbageHitHealth230、shield1100、bungeeWaves[5,9]、sky2、releasedDrops1、awardSeed FLOWER_POT、savedLevel42、hasFlowerPotTrue；37 PNG）。未重扫旧全量。
- **R119 diff 仅** `src\Presentation\Actors\ActorSprite.cs`、`PlantZombieActors.cs`、R105 probe、Core `W5M3R119Tests.cs`、docs；**无 `src\Data`** 改动（`git show --stat HEAD` 实查）。本轮新 FAIL 与数据/route/预览无关，数据/route/预览 fresh 官方未见回归。

## 5. 未跑 / 限制 / 未证（不写成 PASS）
- 未跑：`validate-data`、`golden`、`selftest`（239/0 旧数字不算本席证据）、`capability --check`、完整 20 波自然通关/奖励/存档；所有 Godot 均 `--mute`，未听感。
- 新 FAIL 使用真实 5-3 LevelScene/真实指针选卡/真实植物与僵尸/真实 `rt.Step` 与真实 bridge 入口，但同一 tick 的 shield 命中+butter 由两次真实 bridge 调用按 `UpdateProjectiles` 同顺序组成，未等一粒自然豌豆与自然黄油弹偶然同 tick 相撞；触发条件与可达组合按源/项目真实调用路径给出，属于确定性交互时序，不计概率为 PASS。
- 未动态穷举 shield-break + IceTrap 同 tick 的其它解冻入口；同一 frozen 早退结构意味着机制相同，但只以上述双窗动态场景计 FAIL。
- 磁力×Z22、finished replay 继续 deferred、未计 PASS/FAIL、未改未声称修；未重扫 4-1 前/W4/旧全部 50 关；未改 production/test/data、未 commit。仓外 scratch 目录不在仓库内，主仓仅新增本报告。

## 6. 最终判定

**FAIL — W5-M3 第十五轮 数据 / 交互 / 预览席，审定 HEAD `ac8cc6e`，首通范围：新 FAIL = 1（`W5-M3-R15-DATA-01`，中；G2），双窗真窗已复现。**

依据：R119 目标修（统一 body blend-step mark、吃相非切换 tick 不双扣、冻结每 tick 恰一次）经 fresh 官方 102/0×2 与本席新 seed scratch 80/0×2 复验成立；fresh 官方 M2 136/0×2、M1 144/0×2+VALUES91/0、Core1996/0、dataaudit20/0、gates PASS。**但** Z22 携梯吃非搭梯目标时护盾归零且同 tick 后续 BUTTER 命中，项目 `ApplyButterToActor` 的即时 Sync 在 frozen 早退，未启动源 `DetachShield` 的 `anim_eat` clip+blend20+frame0；实测双窗同为旧 `anim_laddereat`/旧 cursor `11.729994`/blend0，持续观察31 tick仍旧（源应已 `anim_eat` frame0/blend20→19）。按 FIDELITY_GATES G2 打回修复；修后按 FIDELITY_GATES §4 重走三席独立验证。deferred 项未计 PASS/FAIL、未声称已修。本席只代表数据/交互/预览一审。
