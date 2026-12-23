# W4 独立验证 #8 — 原版等价 / 机制 / 音频派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（fresh 第八轮，成员 `w4-review8-mechanism`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=f8f3ec5`（`fix(r141): round-7 review — OneShot frame mapping, READY mower/balloon gates, newspaper rip, catapult MowDown, seed boundary, audio cues`，2026-12-24）。开工 `git status --porcelain` 为空。
> 只读：本席未改 production/test、未 commit；主仓唯一新增为本报告。临时 runner/日志只在 `D:/all/项目/DSH工作区/work/r8mech/`、`runs/r8mech_*`。
> 口径：`[S]` = 本地 `work/pvz_research/_src/PvZ-Portable/src`（GOTY）；`[P]` = 本席本轮全新 tag、隔离 APPDATA 的真窗实跑；`[P]` 日志均为 `--mute`，音频结论是 CueLog/播放器状态层，不是人耳/波形。未做新的 `[O]` 反编译。

## 0. 结论（先给 lead）

**FAIL（第八轮）。** Round16 点名的 OneShot 帧位、R7-01 READY head/Bungee + Balloon>20、R7-02 newspaper rip、R7-D2 catapult/zamboni 立即爆炸、R129 边界、AudioRngR45、FoleyLiveProgressR50 **主链均实测通过**（R164 双窗 48/0，R45 33/0，R50 20/0，R129 seed987654321 双窗 408/0）。但 R7-02 **新加的 Zombie_surprise 世界坐标错了**：把源 `AddAttachedReanim(-11,0)` 相对僵尸原点的偏移又加了 `VisualRootOffset`，对 Z_06 实际是 `actor.X+4, actor.Y-8`，源应为 `actor.X-11, actor.Y`，**偏 (+15,-8) px**（R8-M01，静态 [S]+端口确认；本轮未取得动态浮点采样）。同时发现旧缺口：普通 Newspaper 破盾/死亡 `DropShield` 只补了 rip 音，**从未在同一路径加源有的 Zombie_surprise**（R8-M02，旧问题、本轮新发现，静态确认）。这两条都是产品还原缺陷，按 FIDELITY_GATES 不能判 PASS。

| 项 | 第八轮判定 | 核心证据 |
| --- | --- | --- |
| R7-V1 OneShot PLAY_ONCE 帧位 | **PASS** | R164 双窗 48/0；37/50/60/70/74 = 3.947/5.333/6.4/7.467/7.893，70 parts=1，74 仍在、75 消失；rules/effect 与源 `GetFrameTime` 一致 |
| R7-01 READY headless/Bungee + Balloon>20 | **PASS（动态 3 例）** | 双窗：headless alive hp70 mower 仍 Idle/kills0；Balloon overlap=10 不触发、overlap=25 触发立即 Puff 死；`LevelRuntime.Mowers.cs:336-353` |
| R7-D1 同上 Balloon 阈值 | **PASS** | 同上，bodyLeft=36 与源 flying `mZombieRect=(36,30,42,115)` 相符 |
| R7-02 newspaper rip 音 | **PASS** | 双窗：burning+headless Z_06 被 running mower Puff，shield150→0/type0，rip cue 0→1，事件+node 生成，立即移除无 squash |
| R7-02 Zombie_surprise 位置 | **FAIL（新，R8-M01）** | `ActorSimulation.cs:1124-1126` 多加了 `VisualRootOffset`；源 `Zombie.cpp:7589 + 8371 + 4399` 是 raw mPos 原点；Z_06 vroot=(15,-8) → 偏 (15,-8) |
| R7-D2 Catapult/Zamboni 立即爆炸 | **PASS** | 双窗：Z_13/Z_23 被 running mower 命中→RemoveRequested/Dead/ImmediateBodyRemoval/!MowerSquashStarted/kill+1，particle node drawn3，explosion cue+1 |
| R129 边界（R7-P1） | **PASS** | 默认 20261213 双窗 404/0；987654321 双窗 408/0；3-2 Z_08#10 42/51 boundaryHits 全为 col=4 的右缘 |
| 旧红 AudioRngR45 | **PASS** | fresh 33 checks / 0 failures，exit0（3 cue 已登记 `AudioDirector.Cues:889-898`） |
| 旧红 FoleyLiveProgressR50 | **PASS（20/0）** | fresh 20 checks / 0 failures，exit0；只改探针等待，不改产品断言 |
| 新发现旧缺口：普通 Newspaper DropShield 无 surprise | **FAIL（旧，R8-M02）** | 源 `Zombie.cpp:7586-7590`；端口 `ActorSimulation.cs:576,687,991` 只有 cue，无 OneShotReanim 事件 |

## 1. 本轮实跑（全部新 tag / 隔离 profile）

| 检查 | 实测 | 日志（相对 `D:/all/项目/DSH工作区/`） |
| --- | --- | --- |
| 基线 | HEAD f8f3ec5；开工 worktree 干净 | 本会话 |
| Build | `dotnet build PVZGodotZP.csproj --nologo -v q` → **exit0，0 errors**（增量 0 warnings） | `work/r8mech-build.log` |
| Core 全量 | **1860 passed / 0 failed / 0 skipped**，exit0（13 s） | `work/r8mech-core.log` |
| R164 burn/mower 800×600 | **48 PASS / 0 FAIL**，exit0 | `runs/r8mech_burn43/run.log:465` |
| R164 burn/mower 1280×720 -Wide | **48 PASS / 0 FAIL**，exit0 | `runs/r8mech_burn169/run.log:465` |
| R159 4-10 800×600 | **61 PASS / 0 FAIL**，exit0 | `runs/r8mech_159_43/run.log`（SUMMARY） |
| R159 4-10 1280×720 -Wide | **61 PASS / 0 FAIL**，exit0 | `runs/r8mech_159_169/run.log`（SUMMARY） |
| R129 默认 seed 4:3 | **404 pass / 0 fail**，exit0 | `runs/r8mech_s129_43/run.log` |
| R129 默认 seed 16:9 | **404 pass / 0 fail**，exit0 | `runs/r8mech_s129_169/run.log` |
| R129 seed 987654321 4:3 | **408 pass / 0 fail**，exit0，visible 800×600 | `runs/r8mech_s129_987_43/run.log` |
| R129 seed 987654321 16:9 | **408 pass / 0 fail**，exit0，visible 1066×600 | `runs/r8mech_s129_987_169/run.log` |
| R69 Dave resume 4:3 / 16:9 | **207/207**、**207/207**，both exit0 | `runs/r8mech_r69_{43,169}/run.log` |
| R70 wallet 4:3 / 16:9 | **83/83**、**83/83**，both exit0 | `runs/r8mech_r70_{43,169}/run.log` |
| AudioRngR45 | **33 checks / 0 failures**，exit0 | `runs/r8mech_audiorng45/run.log:192` |
| FoleyLiveProgressR50 | **20 checks / 0 failures**，exit0 | `runs/r8mech_foley50/run.log:335` |
| validate-data | exit0 `LEVELS OK levels=50 plants=49 zombies=33 … crossIssues=0` | `work/r8mech-validate.log` |
| save golden | **pass=30 fail=0**，exit0 | `work/r8mech-golden.log` |

- runner：官方 `work/r142-chooser-rerun.ps1` 仅用于默认参数；带 `--seed=` 的 R129 用本席 work-only runner `work/r8mech/run-probe.ps1`（同样隔离 APPDATA/LOCALAPPDATA/TEMP，写 `runs/<tag>`）。
- 透明说明：seed987654321 的头两次尝试超时，是本席自己 wrapper 的 PowerShell 数组拼接少了括号导致 `--scene=` 没传进去（游戏停在标题页，不是产品挂起）；同一 runner 修正后两次均 30 s 内正常结束并 408/0。golden 首跑 exit1 仅因未设 `GODOT_BIN`/`PVZ_EN_DIR`/`PVZ_CN_DIR`，设好重跑 30/0，非产品失败。

## 2. Round16 修复复核

### 2.1 R7-V1 OneShot PLAY_ONCE 帧位 — PASS
- 端口 `src/Actors/OneShotReanimRules.cs:10-30`：`mAnimTime=elapsed*rate/(100*N)`，非 loop clamp [0,1]，`framePos=mAnimTime*(N-1)`；`src/Presentation/Reanim/OneShotReanimEffect.cs:53,74-78` 用它并保留 `_totalUpdates=ceil(N*100/rate)`，`elapsed>=total` 时 QueueFree。
- 源 `PvzpLib/Reanimator.cpp:427-434`（`mAnimTime += 0.01*mAnimRate/mFrameCount`）、`:448-455`（PLAY_ONCE `mAnimTime>=1` 时 `mDead=true`）、`:908-929`（非 FULL_LAST_FRAME：`aFrameCount=N-1`，`mAnimTime*(N-1)`）一致；Puff anim_puff 6..14 ⇒ 局部 N=9，rate12，`ceil(900/12)=75`。
- `[P]` 双窗 `runs/r8mech_burn{43,169}/run.log:432`：`c37=3.947 c50=5.333 c60=6.4 c70=7.467 parts70=1 c74=7.893 alive75=False`。与源逐点相等；没有提前到 alpha=0 的末帧。

### 2.2 R7-01 / R7-D1 READY mower gate + Balloon>20 — PASS（动态）
- 端口 `src/Actors/CombatDamage.cs:147-153` 新增 `MowerReadyCanTrigger(headDropped,isBungee)` 与 `MowerOverlapThreshold(isBalloon)=20`；`src/Level/LevelRuntime.Mowers.cs:336-339` 只在 `mower.Phase==Idle`（=源 MOWER_READY）时应用 head/Bungee 排除，Running 仍可撞无头/Bungee；`:350-353` 用 `overlapX > minOverlap`。新增快照字段 `IsBungee/IsBalloon/IsCatapult/IsZamboni` 走 `ActorSceneBridge.cs:1532-1586` 缓存比较。
- 源 `Lawn/LawnMower.cpp:225-233`：`aOverlap > (ZOMBIE_BALLOON ? 20 : 0)`，`state != READY || (type != BUNGEE && mHasHead)`；`Board.cpp:9019-9023` 的 GetRectOverlap 仅水平。Balloon 源 `Zombie.cpp:644-646` 的 body rect 是 `(36,30,42,115)`，端口 `bodyLeft=36` 相符。
- `[P]` 双窗日志 :434/437/440：Z_01 BypassShield 打到 hp70/HeadDropped=true（alive）放在 READY mower overlap，6 tick 仍 `mower=Idle kills=0/0`；Z_17 overlap=10 时 5 tick 仍 Idle/alive，改 overlap=25 后 1 tick 即 Puff 立即移除、kills 0→1、`ImmediateBodyRemoval=True !MowerSquashStarted`。

### 2.3 R7-02 Newspaper DropShield(0) rip + surprise — 音 PASS / 位置 FAIL
- 端口 `ActorInstance.DropShieldForMowDownPuff() :1255-1264` 返回旧 shield type；`ActorSimulation.ApplyMowDownPuffDropParts :1112-1127` 对 Newspaper 走 `host.PlayCue("newspaper_rip")`（经 LevelAudioBridge 的 board-RNG PlayCueWithBoardRandom、与源 PlayFoley 同一共享 RNG 入口），并发 `OneShotReanim` 事件 `Zombie_surprise||12|0`。
- `[P]` 双窗 :463：burning+headless Z_06（BypassShield 后盾150仍在）被 running mower 命中 → shieldAfter=0/0，burned=True，removed=True，rip 0→1，surprise 事件 1→3，真实 OneShot 节点存在且有 bound ReanimPlayer。
- **但坐标错**（R8-M01，详 §3）。`R164BurnReview5Probe.cs:625-635` 只断言 node 存在/Definition 非空，不断言节点/事件 X/Y，因此 48/0 没有覆盖此点。

### 2.4 R7-D2 Catapult / Zamboni 立即爆炸 — PASS（动态）
- 源 `Zombie.cpp:8565-8584`：MowDown 首段（在 Puff 表之前）对 ZOMBIE_CATAPULT/ZAMBONI `AddPvzpParticle(X+80,Y+60,mRenderOrder+1, …_EXPLOSION) → PlayFoley(FOLEY_EXPLOSION) → DieWithLoot(); return`。
- 端口 `LevelRuntime.Mowers.cs:399-414`：`IsCatapult||IsZamboni` 分支在 `Audio.PlayCue("mower_splat")` 之后、Puff 表之前；发 Particle `(X+80,Y+60,row*10+1)` + `PlayCue("explosion")` + `KillActorWithLoot`，`mower.Kills++`。`IsZamboniZombie` 用 LegacyId `ZOMBONI`/component；`IsCatapultZombie` 用 `CATAPULT_ZOMBIE`/component（`actors.json:9383,12533` 确有 Z_13/Z_23 legacyId）。
- `[P]` 双窗 :450 / :457：Z_13、Z_23 removed/Dead/ImmediateBodyRemoval，!MowerSquashStarted，kills 2→3、3→4；Particle 事件 2→3、3→4，explosion cue 0→1，真实 `ParticleEffect_{zamboni,catapult}_explosion_*` DrawnItemCount=3。

### 2.5 R129 边界（R7-P1） — PASS
- 端口 `src/Dev/R129PoolPreviewProbe.cs:222-235` 新 helper：只允许 `slotColumn == gridColumns-1` 且 `RightHits==BoundaryHits` 的全右缘接触（不再 Z_05/16px 特例）；`:251-256` per-actor 用真实 `rt.StreetSlots[i].Column` 与 `GridColumns`；`:413-423` 全关边界同 helper。slot/plan/actor 顺序与数量另有断言（:364-367,370-413）。
- `[P]` 默认 seed 双窗 404/0（`runs/r8mech_s129_{43,169}`）；seed987654321 双窗 408/0（`runs/r8mech_s129_987_{43,169}`）。3-2 Z_08#10：4:3 `pixels=7683 bbox=(691,325)-(799,461) boundaryHits=42 rightHits=42 col=4`；16:9 `pixels=11095 bbox=(1149,390)-(1279,554) boundaryHits=51 rightHits=51 col=4`；两窗全关边界均 `violations=[]`，其余列/左/上/下仍为 0 命中。

### 2.6 AudioRngR45 + FoleyLiveProgressR50 — 两个旧红均 PASS
- `src/UI/Audio/AudioDirector.cs:889-898` 补 `Cues["vase_breaking"|"pogo_zombie"|"magnetshroom"] = Foley(...)`（读取 `FoleyCueTable` 精确元数据）；fresh `[P]` 33/0（原 33/1）。
- `src/Dev/FoleyLiveProgressR50Probe.cs:286-295` 把 M2 第二次 pause 固定 300 ms 改为有界等 `np2.Voices[0].Playing || rp2.Voices[0].Playing` 变 false（上限 1200 ms，>0.755 s clip）；`:401-406` legacy 自愈前等 120 ms 让真实 audio clock 把 measured position 推过 0.05 s。只改探针等待，未改产品断言/产品代码；若 voice 被错误冻结会超时并 fail。fresh `[P]` 20/0；M2 仍记录 replayMs 短、posDelta<0.18、candidates/pending 相同，CHAIN/legacy 通过。

## 3. Findings（FAIL；file:line → 源证据 → 复现）

### R8-M01 [低-中][本轮新增；静态 [S]+端口，动态未跑] MowDown→DropShield(0) 的 Zombie_surprise 世界坐标多加了 VisualRootOffset，偏 (+15,-8)
- **端口** `src/Actors/ActorSimulation.cs:1124-1126`：
  `X = actor.X + actor.Definition.VisualRootOffsetX - 11f`，`Y = actor.Y + actor.Definition.VisualRootOffsetY`，z=row*10+2，Text=`Zombie_surprise||12|0`。
- **数据/状态** `src/Data/GameData/actors.json:7204-7210`（Z_06）：`visualRootOffset={x:15,y:-8}`，同字段 evidence 明写 “Actor state stays raw mPos; sprite/ground shadow/corpse follow state+visualRootOffset”。`src/Actors/ActorInstance.cs:546-547` Initialize 直接 `X=x;Y=y`；`ActorDefinitions.cs:308,447,608` 注释 State.X/Y 是 raw mPos。
- **源 [S]** `Lawn/Zombie.cpp:7589`：`AddAttachedReanim(-11, 0, REANIM_ZOMBIE_SURPRISE)`；`:8366-8377` `AddAttachedReanim` → `AddReanimation(mX + thePosX, mY + thePosY, 0, type)`，`AttachReanim(mAttachmentID, aReanim, thePosX, thePosY)`；attachment 每 tick `AttachmentUpdateAndMove(mAttachmentID, mPosX, mPosY)`（`:4396-4400`；实作 `PvzpLib/Attachment.cpp:727-743,974-982`）。因此源世界位置 = `(mPosX-11, mPosY)`，**没有** body reanim 的 (15,-8) overlay 偏移。
- **同项目既有实现对照** `src/Actors/World4Digger.cs:297-303`（EmitSurprise）用 `actor.X + _spec.SurpriseOffsetX`/`actor.Y + _spec.SurpriseOffsetY`，默认值 `:57-58` 为 (23,93)，正对应源 `Zombie.cpp:2765 AddAttachedReanim(23,93,…)`——按 raw 原点、不加 vroot。Round16 新行与该约定自相矛盾。
- **实际→期望（Z_06）**：`actor.X + 15 - 11 = actor.X + 4`，`actor.Y - 8`；源 `actor.X - 11`，`actor.Y` ⇒ **漂移 (+15, -8) px**（若对照渲染体则另论，但 [S] 是 raw mPos）。
- **最小复现（尚未运行）**：Core TestHost 生成 `Z_06`（任意 x,y）→ `ApplyDamage(z, z.Health-70, Normal, host, BypassShield)` → `ApplyBurn(z, host)` → 清 `host.Events` → `ApplyMowDownPuffDropParts(z, host)` → 取 `Events.Single(e=>e.Type==OneShotReanim && e.Text.StartsWith("Zombie_surprise"))`。按现码 `ev.X == z.X+4, ev.Y == z.Y-8`；源公式为 `ev.X == z.X-11, ev.Y == z.Y`。R164 只查 node 存在所以双窗 48/0 未发现。
- **建议修**：改用 `actor.X - 11f, actor.Y`；z 可与既有 Digger surprise 的 row*10+1/源 attached 层一致重核；在 Core/R164 加坐标断言（两窗）。

### R8-M02 [低][旧缺口，本轮新发现；静态 [S]+端口，动态未跑] 普通 Newspaper 破盾/死亡 DropShield 只播 rip，没有源同步的 Zombie_surprise
- **源 [S]** `Zombie.cpp:7564-7590` DropShield(NEWSPAPER) 在 `!DAMAGE_DOESNT_LEAVE_BODY && !DAMAGE_BYPASSES_SHIELD` 时 `PlayFoley(FOLEY_NEWSPAPER_RIP); AddAttachedReanim(-11,0,REANIM_ZOMBIE_SURPRISE)`。该函数被 `TakeShieldDamage` 破盾（`:7628-7631` `DropShield(theDamageFlags)`）与 `PlayDeathAnim` 死亡（`DropShield(1U)`，1=HITS_SHIELD_AND_BODY，不抑制）正常调用。
- **端口** 普通破盾 `src/Actors/ActorSimulation.cs:562-577` 只 `host.PlayCue(ArmorFoley.NewspaperRipCue)`（:576），无 OneShotReanim；死亡 `:680-688` 只 `PlayCue`（:687）；ShieldOnly `:977-992` 只 `PlayCue`（:991）。`:545` 注释自己写了 “(and the attached surprise)” 但代码没有做。全仓 `Zombie_surprise` 唯一普通生成点是本轮 MowDown 新行 `:1124-1126`（另一处是 Digger）。
- **最小复现（尚未运行）**：正常对 Z_06 用普通（非 BypassShield）伤害把 shield 打到 0 → `host.Cues` 有 newspaper_rip 但 `host.Events` 无 `OneShotReanim/Zombie_surprise`，真窗无 `OneShotReanim_Zombie_surprise_*` 节点；死亡 `DropShieldAtDeath` 同样只有 cue。源在这两个路径都 AddAttachedReanim(-11,0)。
- **影响**：每次正常 newspaper 破盾（撕报）与死亡丢盾都缺一个 15 帧/12fps 的 `Zombie_surprise` 可见 one-shot（音已对）。**建议**：把 R7-02 的 surprise 发事件抽成共用 helper，三处 DropShield 路径在 flags 条件满足时发同一 `Zombie_surprise`（事件位置用 `actor.X-11, actor.Y`）；补 Core + 真窗。

## 4. 旧红 / 前轮残项 / 限制

- 前轮两个音频旧红 **R45（33/1→33/0）与 R50（20/4→20/0）本轮已用新 tag 复跑通过**；不是只引用作者日志。
- 前轮其它残项本轮未重验、不据此判通过/失败：Digger `aRenderOffset=7` 行级压缩、normal-death 停 Digger/Jack 音早于源 fade 尾、`DIGGER_TUNNEL` 逐像素 mask、`mSawYeti`/KilledYeti 持久化、4-10 30 波完整自然 E2E 等。
- 未重跑全部 50 关窗口 sweep 或其它旁支旧 probe；代表集为 R164/R159/R129/R69/R70/validate/golden/Core。这不影响本轮对 Round16 代码与旧红的直接结论。
- **限制**：R8-M01、R8-M02 没有动态像素/浮点采样（lead 要求立即收敛）；两者是 [S] 源码逐行 + 端口代码/数据静态确认，建议下一轮用 Core host 事件坐标和真窗节点 global_position/像素 bbox 双窗复核。`[P]` 全程 `--mute`；未做新 `[O]` 反编译，GOTY 与 1.0.0.1051 的具体差异未在本席重证。

## 5. 本轮新方法（相对前七轮）

1. 不看作者 `W4_REVIEW7_*` 的通过结论，自己重读 `Reanimator.cpp` 的 Update/GetFrameTime 与 `LawnMower.cpp:208-236` 整段，并用新 tag 双窗重跑 R164（含 37/50/60/70/74 新帧位）；不是只看最终 pass 数。
2. 用**新 seed 987654321** 双窗（408/0）重探 R129 边界，检查新放宽（任意 actor 型 col=4 纯右缘）没有把左/上/下/非最右列吞掉。
3. 对 R7-02 不满足于 “rip 0→1 + node 存在”：把新增 `OneShotReanim` 事件坐标逐项代回源 `AddAttachedReanim` 公式，并检查 `VisualRootOffset`/raw mPos 契约，发现 R8-M01；再反向检查同一 DropShield 分支的其它调用点，发现 R8-M02。
4. 重跑 R45/R50 旧红与 R69/R70/golden 做交叉回归；R50 独立读修正后的等待是否仍保留“冻结即 fail”的断言。

## 6. 证据索引

- 日志（相对 `D:/all/项目/DSH工作区/`）：`runs/r8mech_burn43/run.log:432-465`、`runs/r8mech_burn169/run.log:432-465`、`runs/r8mech_159_{43,169}/run.log`、`runs/r8mech_s129_43/run.log`、`runs/r8mech_s129_169/run.log`、`runs/r8mech_s129_987_{43,169}/run.log`、`runs/r8mech_r69_{43,169}/run.log`、`runs/r8mech_r70_{43,169}/run.log`、`runs/r8mech_audiorng45/run.log:192`、`runs/r8mech_foley50/run.log:335`、`work/r8mech-{build,core,validate,golden}.log`。
- 源 [S]（`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src/`）：`PvzpLib/Reanimator.cpp:427-469,908-929`；`PvzpLib/Attachment.cpp:727-743,974-982`；`Lawn/LawnMower.cpp:145-177,208-235`；`Lawn/Zombie.cpp:644-646,7564-7590,7607-7631,8366-8377,4396-4400,2765,8565-8617`；`Lawn/Board.cpp:9019-9023`。
- 端口：`src/Actors/ActorSimulation.cs:545,562-576,680-688,977-992,1087-1130`；`src/Actors/OneShotReanimRules.cs:1-31`；`src/Presentation/Reanim/OneShotReanimEffect.cs:53,74-78`；`src/Actors/CombatDamage.cs:147-153`；`src/Level/LevelRuntime.Mowers.cs:326-353,387-442`；`src/Level/ActorSceneBridge.cs:1522-1536,1576-1588`；`src/Actors/ActorInstance.cs:546-547,1183-1198,1255-1264`；`src/Actors/World4Digger.cs:57-58,297-303`；`src/Data/GameData/actors.json:7204-7210,9383,12533`；`src/Dev/R129PoolPreviewProbe.cs:175-183,222-256,364-423`；`src/Dev/FoleyLiveProgressR50Probe.cs:286-302,398-406`；`src/UI/Audio/AudioDirector.cs:886-898`；`src/Dev/R164BurnReview5Probe.cs:472-635`。
- 文档：`docs/FIDELITY_GATES.md` 全文（§0/§2 G1-G7/§4/§7）、`docs/USER_BUG_LEDGER_W1_W3.md` 全 440 行、`docs/INDEPENDENT_REVIEW7_MECHANISM_R141.md`、`docs/INDEPENDENT_REVIEW7_VISUAL_R141.md`、`docs/INDEPENDENT_REVIEW7_DATA_R141.md`（边界结论）、`docs/W4_REVIEW7_ONESHOT_MOWER_R167.md`、`docs/W4_REVIEW6_ONESHOT_MOWER_R166.md`、`docs/ROUND16_R129_SOURCE_BOUNDARY_R141.md`、`docs/ROUND16_AUDIO_REDFIX_R141.md`、`docs/W4_RESUME_REGRESSION_R141.md`、`docs/W4_GOLDEN_RECORD_R141.md`。

**本席结论：FAIL（R8-M01 新坐标缺陷 + R8-M02 旧缺口新发现）；Round16 点名的其余修复 fresh 实测 PASS。未改 production/test、未 commit；唯一主仓新增 `docs/INDEPENDENT_REVIEW8_MECHANISM_R141.md`。**