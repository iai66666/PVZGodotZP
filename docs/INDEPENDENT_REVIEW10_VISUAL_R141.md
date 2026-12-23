# W4 独立验证 #10 — 视觉 / 坐标 / 宽屏派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（fresh 第十轮，成员 `w4-review10-visual`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=e291b6bcd9ec9031680ca3b98f085914a03feadf`（e291b6b `fix(r141): round-9 review — kill attached surprise on death, suppress lethal break surprise, Z06 mowerSquash single-dispatch`）；开工 `git status --short` 为空。
> 本席只读：未改 production/test、未 commit；主仓只新增本报告。work-only HEAD 副本、独立探针、截图/日志只在 `D:/all/项目/DSH工作区/work/r10vis/`、`runs/r10vis_*`（不在主仓）。
> 口径：`[S]`=本地 PvZ-Portable 源码 `work/pvz_research/_src/PvZ-Portable/src`；`[P]`=本席本轮 fresh 真窗实跑、独立状态/像素证据。未运行原版 exe/录像，不把 `[S]` 写成实机录像。

## 0. 结论（先给 lead）

**FAIL（第十轮视觉/坐标/宽屏）。** Round20 的 R9-V / R9-V2 / R9-M01 生命周期与单派发修复经本席 fresh 双窗真窗独立复核 **PASS**；但本轮新增的 Z_06 通用 `mowerSquash` 只做了压扁 overlay，漏了源 `Zombie.cpp:8635-8638` 的 NEWSPAPER 专用 `DropHead(0U)`（mower 命中 tick 立即掉头/隐藏头轨/发报纸头+眼镜双粒子/limbs_pop），并把头、臂两件本应错峰的粒子与音效都拖到 T+51 才用错模板发。双窗独立探针 **12 PASS / 4 FAIL**（4 条同根，即 R10-V1），真窗截图可见压扁中报纸僵尸的头仍完整连在仰倒的身体上约 50 tick。按 FIDELITY_GATES §4 需打回，不能记第十轮视觉通过。

- **R10-V1（新 FAIL，双窗真窗复现，见 §3）**：Z_06 的普通 READY mower 命中已经正确单派发并进入 51 tick LawnMoweredZombie，但 `HeadDropped` 命中当 tick 为 False、`anim_head1` 仍可见、没有 `ZOMBIE_NEWSPAPER_HEAD` 的两个粒子（Head+Glasses），limbs_pop 也是 0 次；到 T+51 才一次发 2 个通用粒子 `particles/ZombieHead.png`+`particles/ZombieArm.png`、2 次 limbs_pop，并同时移除。源在 T 立即 DropHead（报纸头双粒子、1 次 limbs_pop），T+51 只 DropArm（MOWERED arm 参数 + 报纸左臂图 override、1 次 limbs_pop）。
- **Round20 主修复正向 PASS（见 §2）**：官方 R164 fresh 双窗 **63/0**；独立真窗 `R10VisualAuditProbe` 双窗 **12 pass / 4 fail**，A/B 的 7 条与 C 的 5 条正向均 PASS（4 条 FAIL 全为 R10-V1 同根）。R9-V 破盾 12 tick 后致死的旧 surprise 在 death 调用返回时即从场景树摘除（0 节点，不等帧）；R9-V2 同 hit 致死保持 0 节点且保留 rip cue；R9-M01 Z06 READY mower 只派发 1 次（kills+1、mower_splat+1、rip+1），50 tick 仍压扁、surprise 仍在，第 51 tick 移除且 surprise 清零。
- 基线：fresh build exit0/0 error；Core **1867 passed / 0 failed**；CoordinateGate PASS 189 files；LevelIdGate PASS 170 files；capability current。回归矩阵见 §4。

## 1. 方法 / 基线（本席实跑）

- 已读：`docs/FIDELITY_GATES.md`（§0/§2 G1–G7/§4/§7）；`docs/USER_BUG_LEDGER_W1_W3.md` 全 440 行（含 §6 V0–V9/§3 反例）；前九轮 VISUAL 报告（RL9 全文及 1–8 轮首部/FAIL 段）；`docs/W4_REVIEW9_ATTACHED_DEATH_MOWER_R170.md`、`docs/W4_ROUND19_ATTACHED_SURPRISE_R169.md`、`docs/W4_REVIEW8_NEWSPAPER_SURPRISE_R168.md`、`docs/W4_GOLDEN_RECORD_R141.md`、`docs/W4_LEVEL410_R141.md` 相关节；本轮 `git show HEAD` 的 source/test/数据 diff。
- `dotnet build PVZGodotZP.sln -c Debug --nologo -v q` → **exit0 / 0 errors**（185 既有 warning；`work/r10vis/r10vis-build.log`）。
- `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo -v q` → **1867 passed / 0 failed / 0 skipped**（`work/r10vis/r10vis-core.log`）。
- `tools/fidelity/CoordinateGate.ps1` → PASS 189 files；`LevelIdGate.ps1` → PASS 170 files（`work/r10vis/r10vis-coordinate.log`、`r10vis-levelid.log`）；capability `--check` → current（`r10vis-capability.log`）。
- 官方 runner：`work/r142-chooser-rerun.ps1 -Locale en -Resolution 800x600|1280x720 [-Wide] -Scene … -TimeoutSec 300 -NoBuild`，每个 tag 独立 APPDATA/LOCALAPPDATA/TEMP/profile。R164 fresh：`runs/r10vis_burn43/run.log`、`runs/r10vis_burn169/run.log` 均 **63 pass / 0 fail, exit0**。
- 独立探针：`git archive HEAD` 到 work-only `work/r10vis/repo`（`assets_local` junction 指主仓，`.godot` 复制）；只在该副本新增 `src/Dev/R10VisualAuditProbe.cs/.tscn`，work-only runner `work/r10vis/r10vis-runner.ps1`；build 0 error。真实 `LevelScene.tscn` 1-1、`Engine.TimeScale=0`、真实 Windows 展示（非 headless）、`rt.Step()` 逐 100Hz tick；4:3 `window=800x600/visible=800x600`，16:9 `window=1280x720 -Wide/visible=1066x600`。最终结果 `runs/r10vis_probe3_43/run.log`、`runs/r10vis_probe3_169/run.log`（均 exit1，12 pass/4 fail）。
- 新方法相对前九轮：(1) 不只盯 surprise 节点/坐标，而是沿 `Zombie::MowDown` 的 NEWSPAPER 分支追 **DropHead 专属表项** 到状态位/轨道可见性/粒子定义/音效 cue 的 tick；(2) 在真实 READY mower 触发路径逐 tick 采样 T/T+25/T+50/T+51 并抓整窗截图/放大裁切；(3) 对死亡清理在 `ApplyDamage` 返回当下（不 await 任何帧）查节点是否已移出 tree，同时保留 before/after 隔离像素对照；(4) 用 4:3 与 16:9 同 seed 独立 profile 逐字段比对。

## 2. Round20 主修复与 R9-V/V2/M01 正向复核（本席独立 [P]）

### 2.1 R9-V 旧 attached surprise 于 PlayDeathAnim 开始立即销毁 — PASS

- 本席真窗：Z_06 在 raw (620,250) row2，先 `ApplyDamage(ShieldHealth=150)` 正常破盾。12 tick 后独立显隐隔离整窗像素差 **43=29 px bbox(653,237)-(657,245) cursor=1.344 parts=1**；**169=42 px bbox(944,284)-(949,294) cursor=1.344 parts=1**。证明旧节点确实在死亡前被画。
- 随即对同一 actor `ActorSimulation.ApplyDamage(10000, Normal)`；**在调用返回后、任何 `await Frames` 之前**：`died=True phase=Dying atDeathCount=0 oldGoneNow=True oldInsideTree=False`（两窗同值）。之后再过 12 个 dying tick 仍 `count=0 oldValid=False phase=Dying`。对照旧 RL9 的 1 节点/113 tick 残留，已闭环。
- 死前可见/隐藏/死后三格放大：`work/r10vis/mount43_surprise_death.png`、`mount169_surprise_death.png`（左=可见的 `?` 29/42px，中=隐藏对照，右=death tick 已无 `?`）；原始截图 `runs/r10vis_probe3_{43,169}/…_A_pre_death_surprise_{visible,hidden}.png`、`…_A_death_tick_after_cleanup.png`。

### 2.2 R9-V2 同 hit 破盾+致死 — PASS

- Z_06 在 row3 `(560,…)` 先 `ApplyDamage(Health-1=269, BypassShield)` → hp1/shield150；再一次 `ApplyDamage(150, HitsShieldAndBody)`。双窗：`died=True phase=Dying hp=0 shield=0/0 count=0 base=0 rip=0->1`，`await Frames(2)` 后截图无 surprise，再 12 dying tick `count=0`。因此源同调用栈内“先 DropShield 新发、再由 PlayDeathAnim:8956 杀掉”的零可见帧语义已实现，且 RIP 音效未丢。

### 2.3 R9-M01 Z06 READY mower 单派发 + 51 tick LawnMoweredZombie — PASS（但见 §3 新 FAIL）

- 真窗 fresh 1-1（非手动造状态）：spawn `Z_06` at x=-17 row2（full hp270/shield150/type2，head 轨可见）。`rt.Step()` 真实 mower 循环命中：`MowerSquashStarted=True, Phase=Dying, ticks=0, updates=0, hp=0, shield=0/0, kills 0->1, mower_splat 0->1, newspaper_rip 0->1, surpriseNodes=1`；同时保持 **`HeadDropped=False` 与 `anim_head1 visible=True`**（R10-V1 的 fail 侧）。
- 之后 50 个 `rt.Step()`：`!RemoveRequested, MowerSquashTicks=50, MowerSquashUpdates=100, kills+1 仍只 1, surpriseNodes=1`；第 51 个 Step：`RemoveRequested=True, Phase=Dead, ticks=51, updates=101, kills=1, surpriseNodes=0`。这独立确认单次派发、不是紧急删除、不是早期 T51 缺失；mower_splat 只 1 次亦与 official R164 的 kills==before+1 互证。
- 官方 R164 fresh 双窗均 63/0，包含其 7 条 Round20 checks（`R20/R9-M01 …`、`R20/R9-V …`、`R20/R9-V2 …`）；官方探针未断言 DropHead/粒子/音效的 tick，所以被 R10-V1 绕过。

## 3. R10-V1（新 FAIL，双窗真窗复现）— Z06 mower MowDown 漏 NEWSPAPER 专用 DropHead，粒子/音效也错模板错时机

### 3.1 源证据（[S]）

- `Lawn/Zombie.cpp:8565-8651` `Zombie::MowDown`：先 `DropShield(0U)`（8625）与 `DropHelm(0U)`（8626），然后 `else if (mZombieType == ZOMBIE_NEWSPAPER || BALLOON) DropHead(0U);`（**8635-8638**），之后才 `AddReanimation(…LAWN_MOWERED_ZOMBIE)`、`mZombiePhase = PHASE_ZOMBIE_MOWERED`（8645-8650）。即 Z_06 不是到 UpdateMowered 才掉头，而是 **mower hit 当 tick 立即掉头**。
- `Zombie.cpp:3514-3526,3550-3565,3586,3698` `DropHead(0U)`：Z_06 的 `CanLoseBodyParts()` 为 true（3493-3505 不排除 NEWSPAPER），立即 `mHasHead=false`、`SetupReanimForLostHead()` 隐藏 `anim_head/hair/tongue`（3507-3512）；因为此刻 phase 尚未写 MOWERED，3550-3565 走 `ZOMBIE_NEWSPAPER_HEAD`（不是 `MOWERED_ZOMBIE_HEAD`）。数据契约 `actors.json` Z_06 `damageStates.headParticle` + `headParticleExtras` 证实该粒子是两发射器：Head（`particles/ZombieHead.png`, 180t/3.3 speed/LA 150..185/ground 90）+ Glasses（`reanim/Zombie_paper_glasses.png`, 180t/5.0 speed/LA 150..170/ground 90）；并 `PlayFoley(FOLEY_LIMBS_POP)`（3698 → 工程 `zombie_died`/limbs_pop.ogg）。
- `Zombie.cpp:9293-9301` `UpdateMowered` 到 T+51 才 `DropHead(0U); DropArm(0U); DieWithLoot()`：因 T 已 DropHead，`mHasHead=false` 使 T+51 的 DropHead 为 no-op；Arm 在 phase=MOWERED 下走 `SetupReanimForLostArm`：3831-3833 选 `PARTICLE_MOWERED_ZOMBIE_ARM`，3847-3848 对 NEWSPAPER override 成 `Zombie_paper_leftarm_lower` 图；3885-3909 DropArm 隐藏手臂并 `PlayFoley(LIMBS_POP)`。故源音/粒子时序是 **T：双粒子（头+眼镜）+1 cue；T+51：仅 Arm（报纸臂图 override）+1 cue**。

### 3.2 端口位置与根因（[P]）

- Round20 给 Z_06 新增的 `mowerSquash` 在 `src/Data/GameData/actors.json:7456` 起，`headParticle`/`armParticle` 照抄 Z_01 通用值（`particles/ZombieHead.png`、`particles/ZombieArm.png`；无 newspaper head extras/arm image override）。
- `src/Actors/ActorInstance.cs:946-950`：`mowerKill = kind == DamageKind.Mower && Definition.MowerSquash is not null` 时 **整段 `DamageStates` 阈值掉落被跳过**；`BeginMowerSquash()`（1456-1477）没有 T 时刻的 DropHead；`CompleteMowerSquash()`（1517-1538）只在 T+51 才置 `HeadDropped=true`, `ArmDropped=true`, `HeadDropPending=true`, `ArmDropPending=true` 并移除。
- `src/Presentation/Actors/PlantZombieActors.cs:3081-3108` `ApplyHeadDrop`：`mowerDrop = State.MowerSquashStarted` 时选 `Definition.MowerSquash.HeadParticle`，且 `if (!mowerDrop)` 才生成 `HeadParticleExtras`（3102-3107）——所以 Z06 的报纸头+眼镜双发射器被完全压制，改用 MOWERED 通用单头；`ApplyArmDrop`（3072-3078）在 mowerDrop 时选 `MowerSquash.ArmParticle`，丢掉了 `DamageStates.ArmParticle` 里报纸左臂图 override。实际调用把它们都延至 T+51。

### 3.3 双窗实测（独立探针 `r10vis_probe3_{43,169}`）

| 量 | 800×600 | 1280×720 -Wide (visible 1066×600) | 源期望 |
|---|---:|---:|---|
| READY mower hit tick | `mower=True Phase=Dying ticks=0 updates=0` | 同左 | 同（进入 MOWERED） |
| 命中 tick `HeadDropped` / `ArmDropped` | **False / False** | **False / False** | **True / False** |
| 命中 tick `anim_head1` 可见 / HiddenTracks | **True** / `[anim_tongue,Zombie_mustache]` | **True** 同 | False；应新增 anim_head/hair/tongue 隐藏 |
| 命中后（2 渲染帧）新增 limb 定义 | **1 个**：`reanim/Zombie_paper_paper3.png`（旧报纸掉盾粒子） | 同 | 2 个报纸头+眼镜粒子 + 旧报纸粒子 |
| 命中 tick limbs_pop(`zombie_died`) cue | **0→0** | **0→0** | **0→1**（DropHead） |
| T+25 状态 | ticks25/updates50，**headDrop=False headVisible=True**，limbs 仅 `Zombie_paper_paper3.png`，surprise=1 | 同左 | 头已离体；头/眼镜粒子应在飞 |
| T+50 | ticks50/updates100，未 Remove，surprise=1，仍 headVisible=True | 同左 | 同（仍压扁），但头不应在身体 |
| T+51 新粒子 | **2 个**：`particles/ZombieHead.png`、`particles/ZombieArm.png`；`HeadDropped=True ArmDropped=True`；cum limbs_pop **0→2** | 同左 | 只应有 1 个带报纸左臂图 override 的 arm（T 的 2 个头部粒子早已生成） |
| T+51 完成 | remove=True, phase=Dead, ticks51/updates101, kills=1, surpriseNodes=0 | 同左 | 单次完成，同左 |

- 关键实测原文（43；169 除截图像素坐标/宽外逐字段同）：`R10V C HIT state=mower:True phase=Dying sTicks=0 sUpdates=0 headDrop=False armDrop=False headTrackVisible=True kills=1/0 cues(splat=1/0,rip=1/0,limbs=0/0) limbsBefore=0 limbsAfter=[] surpriseNodes=1`；`R10V C T25 sTicks=25 sUpdates=50 headDrop=False armDrop=False headVisible=True limbs=[reanim/Zombie_paper_paper3.png] surprise=1`；`R10V C T51 remove=True phase=Dead ticks=51 updates=101 headDrop=True armDrop=True kills=1 limbsTotal=2 newImages=[particles/ZombieHead.png,particles/ZombieArm.png] limbsCue 0->2 surpriseNodes=0`。
- 其中 C2/C3/C4/C7 四条 FAIL 均同根：`headDrop=False`、`headVisible=True`、无报纸双粒子+无 cue、T+51 通用双粒子错模板。`runs/r10vis_probe3_43/run.log`、`…169/run.log` 均有完整 PASS/FAIL 行，`R10V SUMMARY … pass=12 fail=4 wide=False/True`，exit1。

### 3.4 真窗目检（不是只断言字段）

- 整窗原始截图为 800×600 与 1280×720 真窗；裁切并放大 3×/2× 的拼图：`work/r10vis/mount43_mower.png`（4 列：C0 before → C_hit_tick_actual → C_t25_squash → C_t50_squash）及 `mount169_mower.png`。
- **目检**：C_t25_squash 中 Z06 身体已明显被 LawnMoweredZombie 压扁/后仰，但**完整眼睛、眼镜、头发和整颗头仍连在脖子上**，头上方仍挂 `?`（surprise 在飞）；C_t50 还能看到头在车下，直到 T+51 整 actor 移除。16:9 同帧同形（位置按宽屏映射，世界逻辑同值）。源应在 T 的 DropHead 后无头，飞出 Head+Glasses 两个粒子；端口却头留近 0.5s 并在消失 tick 才发一个通用 MOWERED 头。
- 证据图：`runs/r10vis_probe3_43/r10vis_probe3_43_C_hit_tick_actual.png`、`…_C_t25_squash.png`、`…_C_t50_squash.png`、`…_C_t51_complete.png`；169 同名在 `runs/r10vis_probe3_169/`。

### 3.5 影响与建议（仅建议，本席不改）

- 影响：这是 1-1 普通 READY mower 对满血白纸僵尸的正常可达路径（本席未用任何手动 Damage 或私有状态造假，只真实 spawn Z06 后 `rt.Step()` 触发 mower）；错误可见约 50 tick（0.5s）：整个头部未按源离体、无报纸头/眼镜粒子，随后的死亡还发通用头+臂；limbs_pop 两次从 T 移到 T+51，并使 limb 粒子 RNG/生成顺序与源错位（定时/数量从 T 的双发射器改为 T+51 单头）。这是 G2 动画衔接/G3 粒子音效/G6 层与表现、[S] 直接确定的 FAIL。
- 建议闭环：把这个行为做成数据驱动（MowDown 时特殊 DropHead 表/字段，不写关卡号），Z_06 在 mower hit 当 tick 置 HeadDropped 并隐藏头轨、按 `damageStates.headParticle`+`headParticleExtras`（ZOMBIE_NEWSPAPER_HEAD，2 粒子）发射、播 1 次 limbs_pop；T+51 只 DropArm（mower arm 参数，但 image 用 `DamageState.armParticle` 的 newspaper override），不得再发 HeadDropped/通用 MowerHead；T+51 只 1 次 limbs_pop。补双窗真窗断言 HeadDropped@T、anim_head1 不可见、2 个粒子含 glasses、cue 计数 T=1/T+51=2、T+51 粒子定义/图 override；官方 R164 现有 7 条 R20 检查不足以覆盖。

## 4. 回归 / 基线实跑

- 官方 R164 fresh 双窗 **63/0 ×2**；独立探针双窗 **12 pass / 4 fail**（唯一根因 R10-V1；A/B 共 7 条全部 PASS，C 中 C1/C5/C6 正向 PASS）。
- 本轮在后台新 tag 跑的既有官方视觉回归（`-NoBuild`，独立 profile）见下表/矩阵结果；全部完成的 run 均 `META exit=0`、无 `FAIL` 行。

| Probe（新 tag 前缀 `r10vis_`） | 800×600 | 1280×720 -Wide | 关键结论 |
|---|---:|---:|---|
| R164BurnReview5（`burn43/169`） | 63/0 exit0 | 63/0 exit0 | Round20 官方探针全绿；但未覆盖本报告 R10-V1 的头部/粒子/音效 tick |
| R151 SplitStarDigger | 60/0 | 60/0 | Digger OneShot 回归绿 |
| R160 World4YetiReplay | 47/0 | 47/0 | 重玩/镜像/预览回归绿 |
| R161 Rake | 33/0 | 33/0 | 宽屏/动画回归绿 |
| R162 OrdinaryRake | 14/0 | 14/0 | 普关真窗回归绿 |
| R163 RakeBobsled | 9/0 | 9/0 | 快照 guard 绿 |
| R159 World4Level410 | 61/0 | 61/0 | 4-10 雨/闪/传送带/转场回归绿 |
| R141 Fog | 67/0 | 67/0 | 软雾/右缘/offset 回归绿 |
| R131 HitFxLayer | 103/0 | 103/0 | 命中层 oracle 回归绿 |
| R142 ChooserStore | 37/0 | 37/0 | 选卡/商店 16:9 回归绿 |

共 **18 条矩阵 run（9 个 probe ×2 window）全部 exit0、summary fail=0、无 FAIL 行**（`work/r10vis/matrix-results.txt`；日志在 `runs/r10vis_{151,160,161,162,163,159,fog,131,142}_{43,169}/run.log`）。加上 R164 两侧共 **20 个有效官方配置全部绿**；其余可选矩阵探针未继续/未计 PASS（见 §5）。

## 5. 未验 / 限制（不计 PASS）

- 未运行原版 exe/实机录像；`[S]` 是本地 PvZ-Portable 源码，与 EN 1.0.0.1051 的二进制映射未新反编译（沿用项目已归档的 reanim/particle/evidence 契约）。
- 仅 en、HD off、非全屏、默认 seed=20261213、800×600/1280×720；未做 HD/cn/1920×1080/高倍速长跑/完整自然 20 波通关；R10-V1 已在真实 LevelScene/真实 READY mower 循环命中路径复现，但非完整自然对局。
- 本轮重点是对 Round20 改动/视觉生命周期与代表性的旧视觉回归（§4）做 fresh 复跑；没有重跑前九轮全部 67 个有效配置，也不把未跑项算 PASS。A/B 的 damage 仍为确定性测试（AiEnabled=false / 直接 ApplyDamage）以锁 tick 与像素对照；R9-V2 源行为由 [S] 调用栈确定。
- R10-V1 只报视觉/坐标/宽屏席本轮独立观察；机制/数据席若有同根发现请合并处理。未改生产/test；未提交。

## 6. 证据索引（相对 D:/all/项目/DSH工作区）

- 主仓：`git rev-parse HEAD` → `e291b6bcd9ec9031680ca3b98f085914a03feadf`；开工 status 空；本席唯一新增 `docs/INDEPENDENT_REVIEW10_VISUAL_R141.md`。
- 构建/门禁：`work/r10vis/r10vis-build.log`、`r10vis-core.log`、`r10vis-coordinate.log`、`r10vis-levelid.log`、`r10vis-capability.log`。
- 官方 R164：`runs/r10vis_burn43/run.log`、`runs/r10vis_burn169/run.log`（均 63 pass/0 fail, exit0）。
- 独立探针：`work/r10vis/repo/src/Dev/R10VisualAuditProbe.cs/.tscn`（work-only）；runner `work/r10vis/r10vis-runner.ps1`；build `work/r10vis/probe-build3.log`；结果 `runs/r10vis_probe3_43/run.log`、`runs/r10vis_probe3_169/run.log`（12/4）。
- 截图/裁切：`runs/r10vis_probe3_{43,169}/r10vis_probe3_*_{C0_before_mower_hit,C_hit_tick_actual,C_t25_squash,C_t50_squash,C_t51_complete,A_pre_death_surprise_visible,A_pre_death_surprise_hidden,A_death_tick_after_cleanup,B_same_hit_lethal_death_tick}.png`；放大 `work/r10vis/mount43_mower.png`、`mount169_mower.png`、`mount43_surprise_death.png`、`mount169_surprise_death.png`；裁切脚本 `work/r10vis/make_montage3.py`。
- 源码 [S]：`work/pvz_research/_src/PvZ-Portable/src/Lawn/Zombie.cpp:8565-8651`（MowDown 8625-8651，8635-8638 newspaper DropHead，8645-8650 overlay/MOWERED）、`9293-9301`（UpdateMowered）、`3507-3526,3550-3565,3586,3698`（DropHead、hide、NEWSPAPER_HEAD、limbs_pop）、`3828-3848`（MOWERED arm 与 newspaper image override）。
- 端口：`src/Data/GameData/actors.json:7456-…`（Z_06 mowerSquash）；`src/Actors/ActorInstance.cs:946-950,1456-1477,1517-1538`；`src/Actors/ActorSimulation.cs:544-586,620-629,683-712`；`src/Presentation/Actors/PlantZombieActors.cs:3040-3108`；Round20 官方补丁 `src/Dev/R164BurnReview5Probe.cs:752-840`。

## 7. 判定

**FAIL — R10-V1 产品视觉/动画/粒子生命周期缺陷（双窗真窗复现），本轮不能签通过。** Round20 的 R9-V/R9-V2 死亡 surprise 清理、R9-M01 Z06 READY mower 单派发/51 tick 压扁已 fresh 正向 PASS；但 Z06 mower 压扁仍保留本应 T 时刻飞出的完整头部约 50 tick，并缺失/错发源 NEWSPAPER DropHead 双粒子、错时 limbs_pop 和 T+51 报纸臂图 override。修复并补真窗覆盖后需 fresh 再验；本席只读，未改生产/test。