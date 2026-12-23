# W4 独立验证 #9 — 原版等价 / 机制 / 音频派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（fresh 第九轮，成员 `w4-review9-mechanism`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=621306394f1db27eef65ed2e1eb6ae8b87b82646`（`6213063 fix(r141): attached Newspaper surprise follows moving host (raw -11,0; 125 tick lifetime)`，2026-12-24）。开工 `git status --porcelain` 为空。
> 只读：本席未改 production/test、未 commit。主仓唯一新增为本报告；工作副本/独立探针/日志只在 `D:/all/项目/DSH工作区/work/r9mech/`、`runs/r9mech_*`、`appdata/r9mech_*`。
> 口径：`[S]`=本地 `work/pvz_research/_src/PvZ-Portable/src`（GOTY）；`[P]`=本席本轮 fresh、隔离 APPDATA 的真窗实跑/独立像素复算。未做新的 `[O]` 反编译。`[P]` 日志是 `--mute` 的音频状态/CueLog，不是人耳或波形。

## 0. 结论（先给 lead）

**FAIL（第九轮；R8-M01/M02/V1/V2/V3 与 R19 attached follow 的指定修复全部 PASS，但独立探针从“正常非-Puff MowDown”路径确认 1 条原有产品机制 FAIL：R9-M01）。** R9-M01 不是 Round18/19 新引入的回归；`docs/ACTOR_RUNTIME.md:371` 已如实写着“无 mowerSquash 数据的僵尸传 Mower 时回落普通死亡”。但按 `FIDELITY_GATES` §0.2/§4，原版普通 Newspaper 被割草机撞时应有 51-tick LawnMoweredZombie 压扁，不应同 tick 变成 Puff 立即消失；因此整体仍不能签 PASS。

| 项 | 第九轮判定 | 本轮实测/核心证据 |
| --- | --- | --- |
| R8-M01 raw mPos 位置 | **PASS** | R164 双窗 56/0；Z_06 state=(1500,350), vroot=(15,-8)，effect=(1489,350)，无 vroot；独立自然断盾 effect=(589,250) 对 actor=(600,250) |
| R8-M02 正常三路径 | **PASS** | 双窗 R164：活体破盾、DropShieldAtDeath、ShieldOnly 均生成 attached surprise + 1 次 rip；独立复核活体/死亡路径的 raw 位置、rip=1、lifetime=125 |
| R8-V2 Puff MowDown 同 tick 不显示 | **PASS** | Puff 分支无 OneShot 事件；R164 双窗 `surpriseNodes 0->0`、`rip 0->1`、ImmediateBodyRemoval、!MowerSquash；代码 `ActorSimulation.cs:1121-1129` 只留 rip |
| R19 attached follow / 125 tick / 源消失清理 | **PASS（本席范围内）** | R164 双窗 56/0；独立自然活体路径 124 个 frame tick 内每步 raw=(X-11,Y)，第125 tick 后失效；源真正 QueueFree 后的下一 frame effect 亦失效，无 orphan；见 §2.4 的时间边界说明 |
| R8-V3 / R131 oracle | **PASS** | fresh R131 双窗 **103/0**；原生产层序未改，仅探针 oracle 修改；本席直接从本轮 PNG 重算 sig/coverage/negative control，数值吻合 |
| 音频旧回归（旁证） | **PASS（状态/Cue 层）** | fresh AudioRngR45 **33/0**；FoleyLiveProgressR50 **20/0**；R164 各路 rip cue 均为 1 次 |
| **R9-M01 正常 Newspaper MowDown** | **FAIL（原有，非本轮提交引入）** | 独立双窗：READY mower 命中满盾满血 Z_06 后 `MowerSquashStarted=false`, `Phase=Dead`, `RemoveRequested=true`, `ImmediateBodyRemoval=true`, `killsDelta=2`；日志同一 tick 先 `mower kill chomp=25` 再 `mower puff kill chomp=50` |

## 1. 本轮 fresh 实跑（不引用作者 PASS 行）

| 检查 | 结果 | 日志（相对 `D:/all/项目/DSH工作区/`） |
| --- | --- | --- |
| 基线 | HEAD `621306394f1d…`；开工/收尾主仓 clean（收尾仅本报告） | 本会话；`work/r9mech/baseline-status.txt` |
| Build | `dotnet build PVZGodotZP.csproj --nologo -v q` → **exit0，0 errors，0 warnings** | `work/r9mech/build.log` |
| Core 全量 | **1864 passed / 0 failed / 0 skipped**，exit0 | `work/r9mech/core.log` |
| R164 burn/mower 800×600 | **56 PASS / 0 FAIL**，exit0；Windows 真窗 800×600 | `runs/r9mech_burn43/run.log:476` |
| R164 burn/mower 1280×720 -Wide | **56 PASS / 0 FAIL**，exit0；Windows 真窗 visible 1066×600 | `runs/r9mech_burn169/run.log:476` |
| R131 HitFxLayer 800×600 | **103 pass / 0 fail**，exit0 | `runs/r9mech_131_43/run.log:1430` |
| R131 HitFxLayer 1280×720 -Wide | **103 pass / 0 fail**，exit0 | `runs/r9mech_131_169/run.log:1432` |
| AudioRngR45 | **33 checks / 0 failures**，exit0 | `runs/r9mech_audiorng45/run.log:192` |
| FoleyLiveProgressR50 | **20 checks / 0 failures**，exit0 | `runs/r9mech_foley50/run.log:335` |
| 本席独立探针 R9AttachedAuditProbe（work-only） | 800×600 与 1280×720 -Wide 均 **5 PASS / 1 FAIL**（唯一 FAIL=R9-M01） | `runs/r9mech_attach43d/run.log:299`；`runs/r9mech_attach169b/run.log:299`；探针 `work/r9mech/repo/src/Dev/R9AttachedAuditProbe.cs` |

- R164/R131/Audio 用官方 `work/r142-chooser-rerun.ps1 -NoBuild`，新 tag、独立 APPDATA/LOCALAPPDATA/TEMP、en、HD off、非全屏；独立探针在 `work/r9mech/repo`（`git archive HEAD` 工作副本 + `.godot`/`assets_local` 拷贝）构建，仅向该副本新增探针，主仓未改。
- 本席没有重跑全部 50 关或全部旧探针；只对本次 HEAD 改动相关主链与两个音频旧红做 fresh 复核。其它历史残项（如 Digger `aRenderOffset=7`、normal-death sound stop 时点等）仍在各自报告中，本席不据此判 PASS，也不把它们重列为新 FAIL。
- 独立探针首版有两处测试前置错误（误把 `rt.Step()` 当 AI 行走；误在 `RemoveRequested` 当 tick 就等 QueueFree），均被本席判定为探针问题并纠正；`r9mech_attach43`/`43b` 中间日志只作排查，不作为产品结论。

## 2. Round18/19 修复复核

### 2.1 R8-M01 raw 位置 — PASS

- `src/Actors/ActorSimulation.cs:1140-1144` 的共用 `ReportNewspaperSurprise` 写 `actor.X - 11f, actor.Y`，z=`row*10+1`，Text=`Zombie_surprise||12|0`，`Attached:true`；不读 `VisualRootOffset`。当前三个调用点：`ActorSimulation.cs:562-579`（正常破盾）、`:689-694`（致死 DropShieldAtDeath）、`:985-1000`（ShieldOnly）。
- `[S] Zombie.cpp:7586-7590` DropShield(NEWSPAPER) 在此 flags 条件满足时 AddAttachedReanim(-11,0,Zombie_surprise)；`:8366-8377` 用 raw `mX/mY`；`:4396-4400` 每 tick AttachmentUpdateAndMove raw `mPos`。off-by-vroot 的 R8-M01 已不存在。
- `[P]` R164 双窗：`state=(1500,350) vroot=(15,-8) effect=(1489,350) expected=(1489,350) vrootWrong=(1504,342)`，且 node `IsFollowAttached=True`。独立自然断盾：actor=(600,250)，effect=(589,250)，连续 124 tick 保持。

### 2.2 R8-V2 MowDown Puff 同 tick 不显示 — PASS

- 源 `Zombie.cpp:8603-8616`：Puff 分支 `DropShield(0)` 后同一调用栈 `DieWithLoot → DieNoLoot → AttachmentDie`，新建 attached surprise 无任何 Update/Draw 即死。
- 端口 `ActorSimulation.ApplyMowDownPuffDropParts` 的 `:1121-1129` 只清盾并保留 Newspaper rip cue，已不发 `OneShotReanim`；只有 R164 的 Puff 自身 OneShot 会让“所有 OneShot 事件计数”+1（`:463` 的 `surpriseEvents 1->2` 不是 surprise）。按绑定 `ReanimDefinition.Name=Zombie_surprise` 的节点计数才是 `0->0`。Core `R8_V2_NewspaperMowDownPuff_DropShieldKeepsRipOnly_NoVisibleSurprise` 也断言无 `OneShotReanim` 事件。
- `[P]` R164 双窗：`shieldBefore=150 shieldAfter=0/0 burned=True removed=True rip 0->1 surpriseNodes 0->0`，`ImmediateBodyRemoval`, `!MowerSquashStarted`。

### 2.3 R8-M02 正常三路径 — PASS

| 路径 | 端口/源 | `[P]` 实测（双窗相同） |
| --- | --- | --- |
| 正常 Newspaper 盾破（活体） | `ActorSimulation.cs:562-579`；源 DropShield flags 0 | R164: `state=(1500,350) vroot=(15,-8) effect=(1489,350)`；nodes 0→1，rip 0→1→2；独立自然断盾 `nodes=1 ripDelta=1 attached=True` |
| 致死、仍带报（BypassShield）走 DropShieldAtDeath | `:689-694`；源 PlayDeathAnim `DropShield(1U)` | R164: `phase=Dying, state=(320,450)->effect=(309,450)`，nodes 1，rip 2→3；独立: `(520,150)->(509,150)`, rip=1, phase=Dying |
| ShieldOnly 破盾（bowling 路径） | `:985-1000`；源 TakeShieldDamage→DropShield | R164: `absorbed=150 shield=0 state=(320,150) effect=(309,150)`，rip 3→4，attached=True |

- 三处都调用同一 helper，因此坐标/层/Attached/lifetime 一致；正常致死（先破盾再死）不会重复发第二个 surprise，因为 `ActorInstance.ApplyDamage` 在破盾时已清 `ShieldType`，DropShieldAtDeath 返回 0。

### 2.4 R19 attached follow / lifetime / 清理 — PASS（含时间边界澄清）

- `src/Presentation/Actors/Actor.cs:199-214,226-234` 在每次 `SyncVisualFrame` 更新 `Position=State.XY` 后同步 `_attachedOneShots.SyncFollowNow()`；`:737-765` 仅 `evt.Attached` 才 `node.Follow(this, worldX-State.X, worldY-State.Y)`。`OneShotReanimEffect.cs:73-108` 每 `_Process`、每次 actor sync 都按 `followSource.Position + offset` 更新；125 tick lifetime 与 R7-V1 frame mapping 未改。
- `[P]` R164 双窗：10 次手移 Z_06 X 1500→1480，node 每步=(X-11,Y)，cursor=1.12 parts=1；T+124 alive cursor13.8889，T+125 freed；Digger dirt/普通 static Zombie_surprise/Puff 仍 `IsFollowAttached=False`。Death 与 ShieldOnly 手移后也跟到 `(actor.X-11, actor.Y)`。
- `[P]` 独立自然活体（不手改 X）：断盾后 actor X=600 静止，effect=(589,250) 与 raw 始终相等；source Newspaper 的 `anim_gasp` 13f@8fps 使 maddening hold 到 **第164 tick** 才首次移动，而 surprise 已在 **第125 tick** 结束时失效（步进后 124 个 render-frame sample 存活，第125个 sample 前已释放）；确认不是“自然走两步就掉队”，并说明 R19 的手移 follow 是可达性受限于此 hold 的校验，不是自然行走场景伪造。
- `[P]` 真正移除：在 fallback mower 场景，`rt.Step()` 后下一 `rt.Step()` 的 `Bridge.Tick` 才 QueueFree actor（`MOWER_AFTER_REMOVE_STEP actorQueued=True effectValid=True effectQueued=False`）；随后同一帧 `_Process` 中 effect 看到源 queued 并 QueueFree，`Frames(1)` 后两者都 invalid（`MOWER_REMOVE_AFTER1 effectValid=False actorValid=False`）。无 orphan；但源 AttachmentDie 是同步销毁，端口最坏到 actor queued 后的下一次 process 才标记，本席未观察到跨渲染帧残留，记为时间边界注记而非 FAIL。
- 生命期：独立死亡路径（BypassShield）从 Dying 到 host RemoveRequested 共 236 tick，surprise 在 tick125 自动过期；surprise 生存期内 host 的 `CorpseAlpha` 仍=1，所以 `OneShotReanimEffect` 不继承 Sprite 的 death alpha/tint 不在此正常路径产生可见偏差。附注：该 effect 没有 source 的 `PropagateColorToAttachments` 色彩继承（`Zombie.cpp:5390`、`Reanimator.cpp:1316-1321`）；对 hit flash/chill 重叠是否可见本席未作动态量化，列 **UNVERIFIED**，不作 FAIL。

### 2.5 R131 oracle（R8-V3）— PASS，且独立复算不弱化

- `src/Dev/R131HitFxLayerProbe.cs:557-604`：新增 c5 `nextPlusParticle`（target 隐藏、particles 可见、next-row zombie 可见）；`nextOpaque` 除了旧的 `noParticle==nextOnly`，还要求 `nextPlus==nextOnly` 的直接覆盖检验；覆盖失败的高-alpha AA 边改记 `NextOpaqueReclassifiedByCoverage`/partial。`AboveOwnZombie`（`:646-649`）只把自身 footprint `MaxDiff(particleOnly,bg)>2` 的像素计入分母，80% 阈值与 `Hidden<Visible` 未放宽。
- `[P]` fresh 双窗：**43 = 103 pass /0 fail**；**169 = 103 pass /0 fail**；`NEGATIVE CONTROL` 仍是反向控制，不是永真：把 row0 hit layer 从 Z2→22 后，4:3 opaque=30 visible=29；16:9 opaque=39 visible=36；其余 row1..4 同样翻红为 visible>0。
- 本席 `work/r9mech/analyze_r131.py` 直接从本轮 c0..c5 PNG 的 RGBA 重算（不读 `_statLines`）：
  - 4:3 sig(visible/overlap)：row0 97/98=.990，row1 97/98=.990，row2 131/131=1，row3 131/131=1，row4 97/98=.990；row5 puff 30/30=1。
  - 16:9：row0 137/140=.979，row1 136/139=.978，row2 184/187=.984，row3 189/192=.984，row4 136/140=.971；row5 puff 46/47=.979。
  - `nextOpaqueVisible=0`：4:3 各 row=30 全遮；16:9 各 row=39 全遮；4:3 重分类覆盖像素=row0/3/4 各1；16:9 row0..4 各1。重算完全对上探针日志（如 4:3 row0 `targetExclusiveOverlap=99,Visible=97,SigOverlap=98,SigVisible=97,nextOpaqueOverlap=30,nextOpaqueVisible=0,reclassified=1`；16:9 row5 puff `47/46/1`）。
- 改动仅在 `src/Dev/R131HitFxLayerProbe.cs`，未改 production 层级/渲染；`nextOpaque` 定义可在真有错序时让 opaque 计数归零并令 `BelowNextRow` 红，不是放宽到永真。

## 3. 唯一 FAIL — R9-M01 [旧有；中-高] 正常 Newspaper 的 MowDown 缺 `mowerSquash` 数据，先普通死亡再同 tick Puff，51-tick 原版压扁缺失且 kills +2

- **复现（本席独立探针，双窗逐字同值）**：1-1 Battle，row2 READY mower，生成满血满盾 `Z_06` 在 mower 判定内（X=-17）；只 `rt.Step()` 一 tick 后：`LEVEL mower triggered … x=-21` → 同 tick `LEVEL mower kill … chomp=25` → 同 tick `LEVEL mower puff kill … chomp=50 killed=True`；`R9AUDIT MOWER_TRIGGER … squash=False squashTicks=0 hp=0 shield=0/0 phase=Dead removed=True immediate=True killsDelta=2 … cueDelta=1 attached=True effect=(-28,250)`。即 surprise 本身有发射（rip=1、raw -11,0 正确），但宿主被双重击杀。日志：`runs/r9mech_attach43d/run.log:190,193,195,199-204`；`runs/r9mech_attach169b/run.log:190,193,195,199-204`（行号同构）。
- **源 `[S]`**：`Zombie.cpp:8565-8617` 的 Puff 分支条件列表不包含清醒普通的 `ZOMBIE_NEWSPAPER`；普通分支 `:8625-8651` 先 `DropShield(0)`、`DropHelm(0)`，Newspaper 再 `DropHead(0)`，然后 `AddReanimation(… REANIM_LAWN_MOWERED_ZOMBIE)`、`mZombiePhase=PHASE_ZOMBIE_MOWERED`、`DropLoot()`，并不 `DieWithLoot()`。后续 `UpdateMowered` 在压扁 overlay 完成（约51 tick）才移除。
- **端口根因**：
  1. `src/Data/GameData/actors.json:7204-7560` 的 Z_06（NEWSPAPER_ZOMBIE）对象没有 `mowerSquash`。独立读 JSON：33 个僵尸中仅 15 个有 `mowerSquash`，Z_06/07/08/09/10/11/14/22 等没有。
  2. `src/Actors/ActorInstance.cs:1451-1454 BeginMowerSquash()`：`Definition.MowerSquash is not { } mower` 就返回 false；`src/Actors/ActorSimulation.cs:613-623` 因此跳过 MowerSquash 分支，落入 `:676-705` 普通死亡。
  3. `src/Level/LevelRuntime.Mowers.cs:235-252` READY 分支调用 `StartMower + MowZombie` 后没有结束本轮遍历，继续进入 `:255-271` Running 分支；此时快照已是刚被普通死亡的 `Phase=Dying`，而 `CombatDamage.IsMowDownPuff :140-143` 对 `!IsAlive` 返回 true（`ActorSceneContracts.cs:245-246`），于是同一 `rt.Step()` 的对同一 Z_06 再次调用 `MowZombie`，走 `:419-441` Puff、再 `KillActorWithLoot`，形成 `Phase=Dead/RemoveRequested/ImmediateBodyRemoval`，并两次 `mower.Kills++`（日志 killsDelta=2）。
- **文档先例/性质**：`docs/ACTOR_RUNTIME.md:357-371` 明写“无 mowerSquash 数据的僵尸传 Mower 时回落普通死亡”，因此它是已文档化的旧简化，不是 6213063/a62c8b3 引入的回归。但用户门禁 §0.2/§4 不接受近似/回落；`Z_06` 的正常割草机会是普通关常见路径，症状为原本应可见 51-tick 压扁变成同 tick 消失，且 kills 计数跳2。**建议修复方向（未由本席改）**：给 Z_06 补齐原版通用 `LawnMoweredZombie` mowerSquash 并确保 READY 触发后本轮不被 Running 分支对同一僵尸二次派发；把“健康 Z_06 在 READY mower 前”的断言纳入真窗/Core。
- **对本轮修复结论的边界**：R9-M01 与 Newspaper surprise 的 raw-pos / attached 修复无冲突；在 fallback 触发期间，Round19 的 attached surprise 仍正确出在 raw -11,0、rip=1、没有 orphan（`MOWER_AFTER...` 日志）。但它说明“正常 Newspaper MowDown”并非原版 51-tick 行为，不能把本轮签成全门禁 PASS。

## 4. 本轮新方法与证据索引

1. 所有 fresh tag 重新跑，不引用前八轮日志：R164 56/0 双窗、R131 103/0 双窗、R45 33/0、R50 20/0；R164 的 56 条包含 R8-M01/M02、R8-V2、R19 全部新断言，R131 的 103 条逐条负控。
2. 自写 work-only `R9AttachedAuditProbe`，从自然 `LevelScene` 真实窗口走：活体破盾→maddening hold 全生命期、死亡→DropShieldAtDeath/过期、健康满盾满血→READY mower；把 R164 没覆盖的“READY 正常 Z_06”打破，发现 R9-M01。
3. 从 fresh R131 保存的 c0..c5 PNG 用独立 Python RGBA 脚本复算 `TargetExclusiveSig*`、`nextOpaque*`、`reclassified` 和 sig 比例，不读探针 `_statLines`；结果与日志逐项相等。
4. 对照 `git diff f8f3ec5..HEAD -- src tests`：production 改动仅 `ActorEvents.cs`/`ActorSimulation.cs`/`Actor.cs`/`OneShotReanimEffect.cs` 的 attached 支持、`R131HitFxLayerProbe.cs` oracle、`R164BurnReview5Probe.cs` 与 Core 断言；未发现 Round18/19 引入非目标生产变化。

**证据根**：`D:/all/项目/DSH工作区/`。本轮 fresh：`runs/r9mech_burn{43,169}/run.log`、`runs/r9mech_131_{43,169}/run.log`、`runs/r9mech_audiorng45/run.log`、`runs/r9mech_foley50/run.log`、`runs/r9mech_attach43d/run.log`、`runs/r9mech_attach169b/run.log`；`work/r9mech/{build,core,audit-build4}.log`、`work/r9mech/analyze_r131.py`、`work/r9mech/r131-independent-counts.txt`、`work/r9mech/repo/src/Dev/R9AttachedAuditProbe.cs`（work-only 副本）。

**本席结论：目标修复本身 PASS；因 R9-M01（旧有、非本轮引入）仍在，按门禁整体 FAIL。未改 production/test、未 commit；主仓唯一新增为本报告。**
