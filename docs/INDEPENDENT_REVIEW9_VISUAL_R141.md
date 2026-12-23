# W4 独立验证 #9 — 视觉 / 坐标 / 宽屏派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（fresh 第九轮，成员 `w4-review9-visual`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=621306394f1db27eef65ed2e1eb6ae8b87b82646`（6213063 `fix(r141): attached Newspaper surprise follows moving host (raw -11,0; 125 tick lifetime)`），开工 `git status --short` 为空。
> 本席只读：未改 production/test、未 commit；主仓只新增本报告。work-only HEAD 副本、独立探针、截图/日志只在 `D:/all/项目/DSH工作区/work/r9vis/`、`runs/r9vis_*`（不在主仓）。
> 口径：`[S]`=本地 PvZ-Portable 源码 `work/pvz_research/_src/PvZ-Portable/src`；`[P]`=本席本轮 fresh 真窗实跑、独立像素或日志。未运行原版 exe/录像，不把 `[S]` 写成实机录像。

## 0. 结论（先给 lead）

**FAIL（第九轮视觉/坐标席）。** Round19 主修复的 raw 位置、逐 tick 跟随、普通 OneShot 不受影响、125 tick 寿命以及 R131 oracle 新口径均经 fresh 双窗独立验证 PASS；但 **Round19 只实现了 follow-attached 的“跟随/到期”，没有实现源 `PlayDeathAnim` 对已挂 surprise 的“进入死亡时立即销毁”语义**。因此先破报再死的常见路径上，旧惊讶脸会继续贴在濒死/尸体上并真实绘制约 1.13 s。另有同根的第二条路径：一次 `HitsShieldAndBody` 同时破最后一层盾并致死时，端口仍发射并可见地绘制一个源在同 tick 已杀掉的 surprise。

- **R9-V（FAIL，本轮新发现，双窗真窗复现）**：源 `Zombie.cpp:8956` 在 `PlayDeathAnim` 开头、`StopEating`/`DropShield` 之前调用 `AttachmentReanimTypeDie(mAttachmentID, REANIM_ZOMBIE_SURPRISE)`；`Attachment.cpp:771-791` 按 type 对所有匹配 attached reanim 调 `ReanimationDie()`，`Reanimator.cpp:1102-1114,931-934` 置 `mDead` 并禁止再画。端口只在 `ActorSimulation.cs:676-695` 处理死亡时“是否新发一个 DropShield surprise”，没有任何地方在死亡开始移除 `Actor._attachedOneShots` 中已存在的 surprise；它只能等自身 125 tick 到期或 actor QueueFree 才释放。实测：Z_06 正常破盾后 12 tick（cursor=1.344、parts=1）用普通伤害致死，源应 **0 个 surprise 节点**，端口旧节点仍 valid/visible，刚好在 **death start +113 tick** 才消失；此时 actor 仍 `Phase=Dying` 且 `RemoveRequested=false`。隔离显隐的整窗像素差证明它仍被真实绘制：800×600 **29 px**（bbox 653,237–657,245），1280×720 -Wide **42 px**（bbox 944,284–949,294），与死亡前 12 tick 的 surprise 像素完全相同。放大目检可见报纸僵尸头顶的“?”在死亡帧仍在（`montage_43_death.png` / `montage_169_death.png`）。
- **R9-V 同根分项 R9-V2（FAIL，双窗复现）**：先 `BypassShield` 将 Z_06 打到剩 1 HP（盾仍 150），再用一次 `DamageFlags.HitsShieldAndBody` 150 伤害击杀。源 `TakeDamage` 先 `TakeShieldDamage`→`DropShield` 创建 surprise，随后 `TakeBodyDamage`→`PlayDeathAnim:8956` 同调用栈销毁它，从未有 update/draw，故可见 0 帧；端口 `ActorSimulation.cs:562-579` 在 `actor.ApplyDamage` 已返回 `died=true` 后仍 `ReportNewspaperSurprise`，且死亡清理缺失，于是 dying actor 上留下一个源不应显示的节点。实测 tick0 `Phase=Dying, hp=0, shield=0/0, surpriseCount=1`；12 tick 后 valid、cursor=1.344、parts=1，隔离像素差 800×600 **29 px**、16:9 **42 px**。
- **本席核心目标正向复核 PASS**：官方 `R164BurnReview5Probe` fresh 双窗 **56 pass / 0 fail**（exit0），R131 `R131HitFxLayerProbe` fresh 双窗 **103 pass / 0 fail**（exit0）；独立 work-only 真窗探针 `R9VisualAuditProbe` 双窗除 R9-V/R9-V2 外 12 条全 PASS。
- **其余视觉/坐标/宽屏回归**：67 个有效官方配置（800×600 + 1280×720 -Wide，新 tag、独立 profile）全部 exit0、summary fail=0、无 `FAIL` 行；Core **1864 passed / 0 failed**、build 0 error、CoordinateGate/LevelIdGate PASS。唯一 exit1 的 `r9vis_137_43` 是把仅支持 16:9 的 `R137StoreWideProbe`（`mode=wide`）误在 `-Wide` off 的 800×600 跑，属调用配置不适用，不计产品 FAIL；其 1280×720 -Wide 为 61/0。
- **整体仍不能签通过**：本席新 FAIL R9-V/R9-V2 未修前不能宣布第九轮视觉零 FAIL。另一机制席同轮另报 R9-M01（普通 Newspaper READY mower 走向下拉 Puff/双重击杀的既有缺口），不由本报告独立计分，详见其 `INDEPENDENT_REVIEW9_MECHANISM_R141.md`。

## 1. 本轮方法 / 基线（本席实跑）

- 已读 `FIDELITY_GATES.md` §0/§2 G1–G7/§4/§7、`USER_BUG_LEDGER_W1_W3.md` 全 440 行、前八轮 `INDEPENDENT_REVIEW{,2..8}_*`（八轮 VISUAL 全文与 R8 DATA/MECH 全文等）、`W4_REVIEW7_ONESHOT_MOWER_R167.md`、`W4_REVIEW8_NEWSPAPER_SURPRISE_R168.md`、`W4_ROUND19_ATTACHED_SURPRISE_R169.md`、`ROUND18_R131_HITFX_ORACLE_R141.md`、`W4_RESUME_REGRESSION_R141.md`、`W4_GOLDEN_RECORD_R141.md`。
- fresh `dotnet build PVZGodotZP.sln -c Debug --nologo -v q` → exit0、0 errors（`work/r9vis-build.log`；solution 184 既有 warning）。
- fresh `dotnet test tests/PVZGodotZP.Core.Tests/PVZGodotZP.Core.Tests.csproj --no-build --nologo -v q` → **1864 passed / 0 failed / 0 skipped**（`work/r9vis-core.log`）。
- `tools/fidelity/CoordinateGate.ps1` → PASS 189 files；`LevelIdGate.ps1` → PASS 170 files（`work/r9vis-coordinate.log`、`work/r9vis-levelid.log`）。
- 官方 runner：`work/r142-chooser-rerun.ps1 -Locale en -Resolution 800x600|1280x720 [-Wide] -Scene … -TimeoutSec 300 -NoBuild`；所有 tag 为 `r9vis_*`，各自独立 APPDATA/LOCALAPPDATA/TEMP/profile。
- 独立探针：`git archive HEAD` 到 work-only `work/r9vis/repo`（`assets_local` junction 指主仓，`.godot` 复制）；仅在该副本新增 `src/Dev/R9VisualAuditProbe.cs/.tscn`，构建0 error。真实 `LevelScene.tscn` 1-1、`Engine.TimeScale=0`、真实 Windows 展示（非 headless）；`rta.Step()` 逐 100 Hz tick；4:3 `window=800x600/visible=800x600`，16:9 `window=1280x720/visible=1066x600`。runner `work/r9vis/r9vis-runner.ps1`（复制官方隔离环境的 work-only 工具，未改主仓）。
- 新方法相对前八轮：不再只断言节点/Raw 坐标/计时，而是 **(1)** 用隐藏/显示该 effect 的同机位整窗截图隔离差异，量化该 surprise 像素是否真的移动、是否在死亡帧仍被画；**(2)** 反向追 `PlayDeathAnim` 的 `AttachmentReanimTypeDie` 生命周期，用“先破盾→再死”以及“同 hit 破盾+致死”两条正常可达路径攻击 Round19 未覆盖的清理分支；**(3)** 双窗同时看真实渲染、Node 位置、光标、寿命和 source 期望。

## 2. FAIL 明细 — R9-V（新）：死亡开始未销毁已挂 Newspaper surprise

### 2.1 源证据（`[S]`）

- `Lawn/Zombie.cpp:7564-7590` `DropShield(NEWSPAPER)`：满足 flags 条件时 `AddAttachedReanim(-11, 0, REANIM_ZOMBIE_SURPRISE)`（7589），并先 `PlayFoley(FOLEY_NEWSPAPER_RIP)`。普通破盾后该 attached reanim 跟随宿主 raw `mPos`；源 `Zombie.cpp:4396-4400` 每 tick `mX=int(mPosX); mY=int(mPosY); AttachmentUpdateAndMove(...mPosX,mPosY)`。
- `Lawn/Zombie.cpp:8956`：`PlayDeathAnim` 在任何死亡启动/`StopEating`/`DropShield(1U)` 之前，**无条件**调用 `AttachmentReanimTypeDie(mAttachmentID, REANIM_ZOMBIE_SURPRISE)`。
- `PvzpLib/Attachment.cpp:771-791`：`AttachmentReanimTypeDie` 遍历 attachment 的 reanim，若 `mReanimationType == theReanimType` 就 `aReanimation->ReanimationDie()`。`PvzpLib/Reanimator.cpp:1102-1114` 置 `mDead=true`；`DrawRenderGroup` `:931-934` 对 `mDead` 直接 return。故这个销毁是**立即的、不可再画**。
- 若先前已破盾，`mShieldType` 已是 `NONE`，死亡时 `Zombie.cpp:8959-8962` 的 `DropShield(1U)` 不会再来；`8956` 清掉旧 surprise 后，源这一帧就没有任何 `Zombie_surprise`。
- 若同一 `TakeDamage` 先由 `TakeShieldDamage` 破最后一层盾、再由 `TakeBodyDamage` 把 body 打死：`Zombie.cpp:7988-8003` 先 shield 后 body；`DropShield` 在盾分支内创建 attached surprise，随后 `PlayDeathAnim:8956` 在同调用栈清掉；没有 Update/Draw 间隙 → 最终零可见帧。

### 2.2 端口根因（`[P]`）

- `src/Actors/ActorSimulation.cs:562-579` 在任何 `newspaperRip && ShieldHealth<=0` 时（**不判断 `died`**）`ReportNewspaperSurprise`；`:676-695` 在 `died` 后 `BeginDeath` / `DropShieldAtDeath`，仅当此时仍带 Newspaper 盾才发一个新的 surprise。`ReportNewspaperSurprise` 在 `:1140-1144` 发出 `Attached:true` 的 OneShotReanim；`:579`/`:694`/`:1000` 是当前三个调用点。
- `src/Presentation/Actors/Actor.cs:197-214,233-234,737-760`：attached 节点加入 `_attachedOneShots`；`SyncVisualFrame` 每 tick 同步位置，只有 `IsInstanceValid(effect)==false` 或 `effect.IsQueuedForDeletion()` 时从列表移除。**没有**死亡入口或按 reanim type 的 kill；`src/Presentation/Reanim/OneShotReanimEffect.cs:73-108` 只在源对象无效/已 queued 或自身 elapsed>=totalUpdates(125) 时 `QueueFree`。
- 因此 `died=true` 时 `ActorSimulation.cs:562-579` 仍会把“已经于同调用栈死掉”的源中瞬态 surprise 实体化；即使先破盾再死（不在 562 重发）:`_attachedOneShots` 仍保存先前节点，直到其 125 tick 到期或死亡动画把 actor 归档/删除。两者均与源不等价。

### 2.3 真窗复现 B（先正常破盾→ 12 tick→普通致死）

探针 `work/r9vis/repo/src/Dev/R9VisualAuditProbe.cs`；日志 `runs/r9vis_probe3_43/run.log`、`runs/r9vis_probe3_169/run.log`；exit1、各 **12 pass / 3 fail**（3 条即 B1/B3/C1，均为本条同根 FAIL；C2 的像素过绘已单独证明）。

| 量 | 800×600 | 1280×720 -Wide visible 1066×600 |
|---|---:|---:|
| `Z_06` 位置 / `VisualRootOffset` | (620,250) / (15,-8) | 同左 |
| 正常 `ApplyDamage(ShieldHealth=150)` 后，node Position | (609,250)=raw X−11,Y | 同左 |
| 节点 `ZIndex` / actor `ZIndex` / 同父 | 21 / 21 / True | 21 / 21 / True |
| 破盾+12 tick 后 cursor/parts | 1.344 / 1 | 1.344 / 1 |
| 此时隐藏/显示隔离像素差 | 29 px，bbox (653,237)-(657,245) | 42 px，bbox (944,284)-(949,294) |
| 普通伤害致死结果 | `Phase=Dying, hp=0, shield=0/0, died=True` | 同左 |
| 死亡开始 tick 的 surprise 节点数（源期望 0） | **1** | **1** |
| 死亡开始 tick 旧节点 valid / cursor / parts | **True / 1.344 / 1** | **True / 1.344 / 1** |
| 死亡开始 tick 的隔离像素差 | **29 px，bbox 同死亡前** | **42 px，bbox 同死亡前** |
| 旧节点继续存活的 tick 数 | **113 ticks** | **113 ticks** |
| 旧节点消失时 actor | `Phase=Dying`, `RemoveRequested=False` | 同左 |
| death+100 tick 时 actor | 仍 `Dying`、未 RemoveRequested | 同左 |

- 关键实测原文（43）：`R9V B MEASURED brk=False aliveBeforeKill=True ageAtKill=12 kill=True phase=Dying hp=0 shield=0/0 surpriseCount=0->1 oldValid=True cursor=1.344 parts=1 nodePos=(609,250) state=(620,250)`；`R9V B PIX_AT_DEATH n=29 bbox=(653,237)-(657,245) centroid=(655.24,240.31) cursor=1.344 parts=1`；`R9V B LINGER deathSteps=113 hostTickAge=113 actorPhase=Dying actorRemoveRequested=False actorGoneAtDisappearance=False`。169 逐字段同值，仅像素坐标/数量按1.2008缩放为42px。
- 目检：`runs/r9vis_probe3_43/r9vis_probe3_43_B1_dying_old_surprise_visible.png` vs `…_hidden.png`；本席放大裁切 `work/r9vis/montage_43_death.png`、`montage_169_death.png`（左=把 effect.Visible=false 的对照，右=正常可见）可见 `?` 仍然在头顶。破盾12 tick 的 `montage_43_pre.png` 与死亡帧是同一 surprise 读数。像素是呈现层复核；运行时根因由 Node/State 数值与 `[S]` 独立定位。

### 2.4 真窗复现 R9-V2（同一 hit `HitsShieldAndBody` 破盾并致死）

- 设置：Z_06 `(560,350)` row3；先 `ApplyDamage(Health-1=269, BypassShield)` → `hp=1, shield=150, surpriseCount=0`；再一次 `ApplyDamage(150, HitsShieldAndBody)`。该 flag 是项目实际伤害路径（Fume/Fireball 等也使用；典型对局需 body 先被别的方式压低或高伤害组合）。
- 实测双窗：`lethalFlags=HitsShieldAndBody dmg=True phase=Dying hp=0 shield=0/0 surpriseCount=1 valid=True cursor=0 parts=0`（0 tick 首帧为空是源 cartoon 首帧本身；节点/事件已错误存在）；12 tick 后 `valid=True cursor=1.344 parts=1`，隐藏/显示隔离差 **43=29 px bbox (593,337)-(597,345)**、**169=42 px bbox (872,404)-(877,414)**（`R9V C PIX`）。
- 源同 `TakeDamage` 调用栈已由 `AttachmentReanimTypeDie` 杀掉，零帧可见；端口 `ActorSimulation.cs:562-579` 在 `died=true` 后仍发事件，且 `BeginDeath` 不发任何清理。

### 2.5 影响与修复方向（仅建议，本席不改）

- 影响：玩家在撕报后 1.25s 内打死 Newspaper 是最常见路径之一；源在倒下瞬间不再显示“?”，端口在约 1.13s 的死亡动画中仍显示头顶问号，是明显、重复可见的动画衔接/残留错误（G2/G3）。不改变伤害/RNG/存档，属于视觉表现 FAIL，不是数值推测。
- 建议修复闭环：给 attached surprise 明确的生命周期所有权；在死亡路径入口（含 `BeginDeath`/`PlayDeathAnim` 的 port 对应处）同步销毁该 actor 已存在的 surprise attached 节点，而 `DropShieldAtDeath` 若还要 new 则要在旧清掉之后只保留新的那一个（源顺序 8956 kill-old → 8959-8962 DropShield(1) new）。对 `ActorSimulation.cs:562-579` 的“破盾事件”必须考虑 `died==true`：源在同一调用栈里由 `PlayDeathAnim` 清掉刚创建的，不能把该事件延后为对 dying actor 的可见节点（可在 died 时抑制、或事件派发后立刻统一清理；仅清一次在事件前仍会漏，因端口是在 `actor.ApplyDamage` 返回后才发 event）。补双窗真窗断言：破盾→12tick→致死→death tick `SurpriseNodes==0`、像素隔离 0；以及 1HP+150盾+HitsShieldAndBody 死亡同样0节点。

## 3. Round19 主修复逐项正向复核 PASS（本席独立 [P]）

### 3.1 官方 R164 fresh 双窗：56/0

日志 `runs/r9vis_burn43/run.log:432-476`、`runs/r9vis_burn169/run.log` 同构：
- `R164 BURN SUMMARY … pass=56 fail=0 wide=False/True`，exit0，真窗 Windows。
- R8-M01/M02 raw 位置：`state=(1500,350) vroot=(15,-8) effect=(1489,350) expected=(1489,350) vrootWrong=(1504,342)`；死亡路径 state=(320,450)→effect=(309,450)；ShieldOnly state=(320,150)→effect=(309,150)，均 attached。
- R8-V2 MowDown puff：`surpriseNodes 0->0`, `rip 0->1`, immediate death；未回退成可见 surprise。
- R7-V1 帧位、R7-01/R7-D1 mower gate、R7-D2 立即爆炸等 R164 其余断言全 PASS。

### 3.2 独立 R9VisualAuditProbe 的跟随/像素证据（除 R9-V 外 12 PASS）

| 检查 | 800×600 | 1280×720 -Wide | 判定 |
|---|---:|---:|---|
| 破盾后节点 raw pos / vroot排除 / attached / 同父同Z | (609,250), vroot=(15,-8), z=21/21, True | 同左 | PASS |
| 第12tick 前 cursor/parts / 显隐像素差 | 1.344/1, 29px, centroid(655.24,240.31) | 1.344/1, 42px, centroid(946.67,288) | PASS |
| 设置 `State.X -=72`、调用一次 `rta.Step()`（**未等 render frame**）后节点 X | 548→node 537=548-11；immediateAfterStep=True | 同左（stateX 620→548, node 537） | PASS |
| Step 后首帧可见性（cursor=1.456） | 43px bbox (581,236)-(586,246), centroid583.53 | 61px bbox(857,283)-(864,295), centroid860.51 | PASS |
| 像素随宿主位移（centroid差 / 源 dx×pixelScale） | −71.7065 / −72.0；bbox左缘差−72 | −86.1585 / −86.454；bbox左缘差−87 | PASS |
| 寿命 | elapsed124 alive cursor13.888 parts1；elapsed125 gone | 同左 | PASS |
| 普通 AddReanimation OneShot（Puff）在 actor 移动后 | attached=False, pos 静态 (387,−6) 不动 | 同左 | PASS |

- 探针 `work/r9vis/repo/src/Dev/R9VisualAuditProbe.cs`；日志 `runs/r9vis_probe3_43/run.log`、`runs/r9vis_probe3_169/run.log`。截图 `runs/r9vis_probe3_*/*_A0_break_effect_{visible,hidden}.png`、`*_A1_moved_effect_{visible,hidden}.png`；放大 `work/r9vis/montage_*_{pre,move,death}.png`；差分脚本 `work/r9vis/crop_evidence.py`。
- 说明：surprise 的 source 首帧为空（elapsed0 `parts=0`）；最终探针在 elapsed12(cursor1.344) 才采样显隐截图，故不是拿空首帧误判。原始中间误采样日志 `r9vis_probe2_*` 已由本席识别为探针时序错误，不计入任何产品结论。

### 3.3 R131 oracle 复核 — PASS（103/0 ×2，负控仍有牙）

- fresh 官方 `r9vis_131_43` / `r9vis_131_169` 均 `R131 SUMMARY … pass=103 fail=0 seed=20261213 resolution=(800,600)/(1280,720)`、exit0（`runs/r9vis_131_{43,169}/run.log:1430/1432`）。
- 改动只改为 `src/Dev/R131HitFxLayerProbe.cs`：新增 c5 `nextPlusParticle`（target 隐、粒子 visible、next-row zombie visible）直接对 `nextOpaque` 做覆盖判定；旧 `noParticle==nextOnly` 的 AA 边改记 partial。`COVERAGE` 实测：4:3 row0/3/4 各重分类1，row1/2=0；16:9 row0..4 各1。`nextOpaqueVisible` 全0，opaque overlap 4:3 row0..4 为 30/29/30/30/30，16:9全39。
- `AboveOwnZombie` 的显著 footprint 分母口径（`MaxDiff(particleOnly,bg)>2`）实测：4:3 row0..4 sig可见/总数=97/98,97/98,131/131,131/131,97/98；16:9=137/140,136/139,184/187,189/192,136/140；4:3 row5 Puff=30/30；16:9 row5 Puff=46/47（旧49/67，纯1–2级AA噪声剔除后97.9%），80%阈值未放宽。
- 负控仍能翻红：提高 hit 层到 next-row zombie 之上时，4:3 row0 `opaqueNextOverlap=30 opaqueVisible=29 partial=63 partialVisible=59`，16:9 row0 `39/36 partial=100 partialVisible=94`；row1..4同样`opaqueVisible>0`。说明新覆盖分类没有把 oracle 变永真；production 层代码自 ed18fd4 未动。完整 raw RGBA→统计重算另由同轮机制席的 `work/r9mech/analyze_r131.py`独立复算吻合（本席实跑日志/TSV原文与负控一致）。

## 4. 其余视觉/坐标/宽屏 fresh 回归矩阵（本席新 tag，全部 `-NoBuild`）

67 个有效官方配置均 `META exit=0`、summary `fail=0/failures=0`、整个 run.log 无 `FAIL` 行。摘要来自各 `runs/<tag>/run.log`（相对 `D:/all/项目/DSH工作区`）；本席另用 Node 读取全文件（不是截断日志）核对 exit/summary。

| Probe（tag前缀 `r9vis_`） | 800×600 | 1280×720 -Wide | 关键实测 |
|---|---:|---:|---|
| R164 BurnReview5 | 56/0 | 56/0 | 本文目标；R19 回归见 §3.1 |
| R131 HitFxLayer | 103/0 | 103/0 | 本文 §3.3 |
| R143/145/148/149 4-1..4-4 | 各14/0 | 各14/0 | W4 levels，fog/caps、vase 以外关卡路由 |
| R146 4-5 Vasebreaker | 54/0 | 54/0 | 双窗 |
| R152/154/157/158 4-6..4-9 | 各14/0；R158 各13/0 | 同左 | W4 levels |
| R159 4-10 | 61/0 | 61/0 | F-08/N-02、雨/雷/传送带/风暴 state 全绿 |
| R151 SplitStar/Digger | 60/0 | 60/0 | 镜像/shadow/隧道/OneShot 回归 |
| R155 Pogo/Magnet | 29/0 | 29/0 | 绝对坐标/高度 |
| R153 Pumpkin | 51/0 | 51/0 | 叠层/遮挡 |
| R147 Blover/Balloon | 87/0 | 87/0 | 气球/吹飞 |
| R144 Cactus | 41/0 | 41/0 | 视觉/命中 |
| R156 BowlingLayer | 33 checks/0 | 33 checks/0 | `zs=7,17,27,37,47` 双窗同 |
| R141 Fog | 67/0 | 67/0 | 软云/16:9 右缘覆盖 |
| R160 Yeti replay | 47/0 | 47/0 | 预览/重玩/走跑镜像 |
| R161 Rake | 33/0 | 33/0 | 宽屏物理 pixel mask/动画 |
| R162 OrdinaryRake | 14/0 | 14/0 | 真 Battle 截图/动画 |
| R163 RakeBobsled | 9/0 | 9/0 | 快照 guard |
| R134 ProjectileRowLayer | 101/0 | 101/0 | 同行/跨行层 |
| R139 HealthOverlay | 160/0 | **160/0** | 补齐 review8 未回的16:9；行层血量读数 |
| R142 ChooserStore | 37/0 | 37/0 | 补 review8 未回 |
| R127 ThreepeaterPreviewEdge | 189/0 | 189/0 | 补 review8 未回；preview edge |
| R128 DuckyLandDeath | 138/0 | 138/0 | 补 review8 未回；陆亡保留泳圈 |
| R113 LevelFeel `-Mode dave` | 18/0 | 18/0 | 字幕/宽居中（en） |
| R129 PoolPreview default seed | 404/0 | 404/0 | 池预览回归，双窗 |
| R140 PoolConveyor | 12/0 | 12/0 | 传送带/3-10 |
| R132 LittleTrouble | 65/0 | 65/0 | 3-5 小游戏 |
| R150 Taco E2E | 34/0 | 34/0 | 奖励 E2E |

**仅配置不适用（不计产品 FAIL）**：`r9vis_137_43` 用默认 `-Wide` off + 800×600 运行 `R137StoreWideProbe` 报 `SUMMARY pass=48 fail=13 mode=wide`，其中自检 “real 16:9 window drives Expand…with widescreen ON” 等因 `wide=False/visible=800x600` 失败。该探针文件头明确 `Modes: --mode=wide (real MainMenu + Store at 1280x720 or 2560x1440, widescreen16x9 ON)`，官方前轮也仅16:9跑；本席 `r9vis_137_169` 真 16:9 为 **61/0 exit0**。因此 4:3 无有效结论（不写成 PASS），不是产品回归。

## 5. 未验 / 限制（不计 PASS）

- 未运行原版 exe/录屏；`[S]` 是本地 PvZ-Portable 源，1.0.0.1051 与原版实机差异未新反编译。16:9 无原版逐像素对照。
- 只 en、HD off、非全屏、默认 seed=20261213、800×600/1280×720；未 cn/zh、HD、1920×1080、全屏、高倍速长跑、整关20/30波自然通关。
- R9-V 复现从真实 `LevelScene`、真实运行时 damage pipeline 进入，但为冻结确定性把 `State.AiEnabled=false` 后手调 `ApplyDamage`/`Step`/`State.X`；没有从真实鼠标发射子弹点完一条完整自然对局。源 `DropShield`→`PlayDeathAnim` 的调用顺序由 `[S]` 直接确定；端口节点/像素为 `[P]`。
- 未重扫全部 W1–W3 旧探针（R122/R116系列等）；本轮覆盖上表与已读前八轮。R9-V 修复后需 fresh 双窗重验 + 回归；本席未改 production/test。
- R9-M01 是并发机制席同轮独立发现，本席未自跑该 mower 复现、不把其证据冒充本席结果；本报告独立计分的产品 FAIL 只有 R9-V/R9-V2（同根）。

## 6. 证据索引（相对 D:/all/项目/DSH工作区）

- 主仓基线：`git -C D:/all/项目/PVZGodotZP rev-parse HEAD` → `621306394f1db27eef65ed2e1eb6ae8b87b82646`；收尾 `git status --short` 仅三份第九轮独立报告未跟踪（本席仅新增本文件），`git diff --stat` 空（无 tracked 改动）。
- 门禁/构建：`work/r9vis-build.log`、`work/r9vis-core.log`、`work/r9vis-coordinate.log`、`work/r9vis-levelid.log`。
- 官方目标 probe：`runs/r9vis_burn43/run.log`、`runs/r9vis_burn169/run.log`（56/0）；`runs/r9vis_131_43/run.log`、`runs/r9vis_131_169/run.log`（103/0）；各自 `run.log` 内含 `META exit=0`、截图与 `*_pixel_stats.tsv`。
- 独立探针（仅work副本）：`work/r9vis/repo/src/Dev/R9VisualAuditProbe.cs`、`.tscn`；runner `work/r9vis/r9vis-runner.ps1`；构建 `work/r9vis/build.log`；最终结果 `runs/r9vis_probe3_43/run.log`、`runs/r9vis_probe3_169/run.log`（均 exit1，12 pass/3 fail，FAIL=B1/B3/C1；C2 正向像素证据另 PASS）；本席用于留痕的中间探针 `runs/r9vis_probe2_*` 的错误 A2/A4 是 elapsed0 空白首帧采样晚点，不作为结论（见 §3.2）。
- 证据定格（整窗原图 + 隐藏/显示对照 + 放大 montage）：`runs/r9vis_probe3_{43,169}/r9vis_probe3_*_{A0_break_effect,A1_moved_effect,B1_dying_old_surprise,C1_combined_lethal_surprise}_{visible,hidden}.png`；`work/r9vis/montage_{43,169}_{pre,move,death}.png`；`work/r9vis/crop_evidence.py`。
- 本轮 67 个有效回归配置：`runs/r9vis_w{41..49,410}_{43,169}/`、`runs/r9vis_{151,155,153,147,144,156,fog,160,161,162,163,134,139,142,127,128,dave,s129,140,132,150}_{43,169}/`、`runs/r9vis_137_169/`；运行清单/工具 `work/r9vis/matrix_{g1..g6}.txt`、`work/r9vis/matrix_run.ps1`。`runs/r9vis_137_43` 仅为16:9 probe错误配置，不是产品结论。
- 源码 `[S]`：`work/pvz_research/_src/PvZ-Portable/src/Lawn/Zombie.cpp:7564-7590,7988-8003,8956-8967,4396-4400`；`PvzpLib/Attachment.cpp:771-791`；`PvzpLib/Reanimator.cpp:931-934,1102-1114`。
- 端口：`src/Actors/ActorSimulation.cs:562-579,676-695,1140-1144`；`src/Presentation/Actors/Actor.cs:197-214,233-234,737-760`；`src/Presentation/Reanim/OneShotReanimEffect.cs:73-108`；`src/Dev/R164BurnReview5Probe.cs:476,662-749`；`src/Dev/R131HitFxLayerProbe.cs` Round18 覆盖/显著统计改动（diff a62c8b3）。

## 7. 判定

**FAIL — R9-V（含同根 R9-V2）产品视觉/生命周期缺陷，需修复后再交 fresh 全量重验；第九轮不能记零新问题/通过。** Round19 的“看起来会跟、位置 raw、125tick到期”均已证正确，但不是完整源生命周期：死亡开始的 `AttachmentReanimTypeDie(SURPRISE)` 缺失，使常见“撕报后立即击杀”在死亡动画上残留亲眼可见的问号约113 tick。R131 修复与其余本轮视觉矩阵通过。
