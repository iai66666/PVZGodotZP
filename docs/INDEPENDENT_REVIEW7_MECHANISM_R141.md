# W4 独立验证 #7 — 原版等价 / 机制 / 音频派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（本席 fresh 第七轮，成员 `w4-review7-mechanism`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=cc0e84f`（`fix(r141): F-08 midlevel snapshot compatibility…`，2026-12-24）。
> 日期：2026-12-24（+08:00）。只读：本席未改 production/test、未 commit；开始时 `git status --short` 为空；主仓唯一新增为本报告。临时脚本/隔离副本仅在 `D:/all/项目/DSH工作区/work/r7mech/` 与 `runs/r7mech_*`。
> 口径：`[S]` = 本地 `work/pvz_research/_src/PvZ-Portable/src`（GOTY）；`[P]` = 本席本轮全新 tag、隔离 APPDATA 的真窗实跑；未做新的 `[O]` 反编译。

## 0. 结论（先给 lead）

**FAIL（第七轮）。** Round13 点名的修复主链本轮实测通过：OneShotReanim 真绑定、MowDown Puff 表、mower `EffectedByDamage(127)`/TangleKelp gate、mower_cloud/Drop*、F-08 及 midlevel 兼容、N-02、R129 seed 探针。但把新 mower gate 与原版整段 `LawnMower::Update` 对照后，**目标门仍不完整**：缺源 `LawnMower.cpp:230` 的 READY 状态 head/Bungee 触发排除，以及 `:227` 的 Balloon `overlap > 20` 阈值。前项有正常可达的无头僵尸路径，是真实 mower 行为差异；本席因 lead 要求立即收敛，未完成动态探针，故为 [S]+端口静态确认的 FAIL（非 [P]）。另外新 `DropShieldForMowDownPuff` 对报纸盾只清数值，漏源 Newspaper DropShield 的 `FOLEY_NEWSPAPER_RIP` 等副作用（静态、窄路径，列为 R7-02）。

| 项 | 第七轮判定 | 核心证据 |
| --- | --- | --- |
| R6-V1 OneShotReanim bind | **PASS（本次范围）** | R164 双窗 41/0；Puff/Digger_rising_dirt/Zombie_surprise 节点有 Definition/绘制/光标推进 |
| R6-01 alive special MowDown Puff | **PASS（主链范围）** | R164 双窗；真窗 alive Digger puff/DropHead+Arm+Helm/立即移除；Core 1857/0 |
| R6-02 `EffectedByDamage(127)` + TangleKelp gate | **PASS（仅这两门）** | R164 双窗 MC/Tangle 保持 mower Idle；`LevelRuntime.Mowers.cs:332-334` |
| R6-D1 mower_cloud + Drop* | **PASS（已测项）** | R164 双窗：mower_cloud 节点存在并绘制，dying/burning/Digger DropHead/Arm/Helm 事件；见 §2.3 |
| F-08 transition tick | **PASS** | R159 双窗 61/0：`bt=1 wcd=199/200 belt=199 cards=0 stormy=399` |
| F-08 midlevel 兼容 | **PASS** | golden 30/0；R69 207/207×2；R70 83/83×2；`BattleUpdateOnTransitionTick` 缺省 legacy |
| N-02 Intro ESC pause | **PASS（状态级）** | R159 双窗：music=true/not paused、RAIN Playing、bypass=true、unpause 清除；不是人耳 |
| R129 seeded mix | **PASS** | R129 默认 seed 双窗 404/0；未再跑 424243 HD（留给视觉席） |
| 旧红 FoleyLiveProgressR50 | **仍 FAIL/exit1** | 新 tag 20/4；与 `W4_RESUME_REGRESSION_R141.md:53` 相同 |
| 旧红 AudioRngR45 | **仍 FAIL/exit1** | 新 tag 33/1；`vase_breaking/pogo_zombie/magnetshroom` 仍未登记到 `AudioDirector.Cues` |
| **R7-01** mower 目标门仍缺 READY-head/Bungee 与 Balloon>20 | **FAIL（静态确认，未动态）** | `LevelRuntime.Mowers.cs:332-346`；源 `LawnMower.cpp:227-232` |
| **R7-02** 新 MowDown DropShield 漏 Newspaper DropShield 副作用 | **FAIL（静态，窄路径）** | `ActorInstance.cs:1251-1258`；源 `Zombie.cpp:7564-7590` |

## 1. 本轮实跑（全部新 tag / 独立 profile）

| 项 | 实测 | 日志 |
| --- | --- | --- |
| 基线 | `git status --porcelain` 空；HEAD `cc0e84f` | 本会话 |
| Build | `dotnet build PVZGodotZP.csproj --nologo -v q` → **exit0，0 warning / 0 error** | `work/r7mech-build.log` |
| Core 全量 | **1857 passed / 0 failed / 0 skipped**，exit0 | `work/r7mech-core.log` |
| R164 burn/mower 800×600 | **41 PASS / 0 FAIL**，exit0 | `runs/r7mech_burn43/run.log:432` |
| R164 burn/mower 1280×720 -Wide | **41 PASS / 0 FAIL**，exit0 | `runs/r7mech_burn169/run.log:432` |
| R159 4-10 800×600 | **61 PASS / 0 FAIL**，exit0 | `runs/r7mech_159_43/run.log:411` |
| R159 4-10 1280×720 -Wide | **61 PASS / 0 FAIL**，exit0 | `runs/r7mech_159_169/run.log:411` |
| Save golden 全量 | **pass=30 fail=0**，exit0，elapsedMs≈65579 | `work/r7mech-golden.log` |
| R69 4:3 / 16:9 | **207/207**、**207/207**，both exit0 | `runs/r7mech_r69_{43,169}/run.log` |
| R70 4:3 / 16:9 | **83/83**、**83/83**，both exit0 | `runs/r7mech_r70_{43,169}/run.log` |
| R129 4:3 / 16:9 | **404/0**、**404/0**（默认 seed 20261213） | `runs/r7mech_s129_{43,169}/run.log` |
| FoleyLiveProgressR50 | **20 checks / 4 failures**，exit1 | `runs/r7mech_foley50_43/run.log:335` |
| AudioRngR45 | **33 checks / 1 failure**，exit1 | `runs/r7mech_audiorng45_43/run.log:192` |

runner：`work/r142-chooser-rerun.ps1 -Tag r7mech_* -Locale en -Resolution 800x600|1280x720 [-Wide] -Scene <scene> -TimeoutSec 300 -NoBuild`；runner 自带 `--mute` 与隔离 APPDATA。故音频结论是状态/Cue 层，不是人耳。

### 1.1 本轮新方法 / 范围
- 对照 `67f53c8..HEAD` 全 diff，重点逐行审 `MowDown`/`LawnMower::Update` 整段而不是只看 R6 标出的两门；检查的新代码为 `LevelRuntime.Mowers.cs`、`ActorInstance.cs:1196-1259`、`ActorSimulation.cs:1081-1114`、`ActorSceneBridge.cs:1631-1643`、`OneShotReanimEffect.cs`、`PauseAudioRules.cs`、`BattleUpdateOnTransitionTick`。
- 用新 tag 复跑双窗 R164/R159/R69/R70/R129；重跑旧红 R50/R45，不引用旧轮日志。
- 尝试在隔离副本 `work/r7mech/repo`（git archive HEAD + assets_local junction）加新 mower gate 动态探针；因探针进程参数被 PowerShell 拆开（`--out=` 变空路径），未获得 `R7GATE` 数据，按 lead“立即落报告”停止，不把该尝试当 PASS/FAIL 证据。主仓没有该探针。

## 2. Round13 修复复核

### 2.1 OneShotReanim（R6-V1）— PASS
- `OneShotReanimEffect.cs:34` 走 `ConfigureFrameRange`；`:47` 命名 clip 先 `player.Configure(def, anim.Name, loop, 1f)`，definition 已绑定后才 AddChild/Seek。
- `[P]` R164/43 和 169：`OneShotReanim_Puff` 子 ReanimPlayer Definition.Name=Puff、anim_puff、可见、LastDrawnPartCount>0、cursor 0→0.36；Digger_rising_dirt 0→0.72；Zombie_surprise 0→1.44；无 “not found in '<none>'”。证据 `runs/r7mech_burn{43,169}/run.log`（搜索 R6-V1）。

### 2.2 MowDown Puff 表与 mower gates（R6-01/R6-02）— 主链 PASS，整段门仍有洞
- `[P]` R164 双窗：alive Digger 被 running mower 撞后 `RemoveRequested/Phase=Dead/ImmediateBodyRemoval/!MowerSquashStarted`，Puff 节点存在，Head/Arm 落、Helm 4→0；MC 与 TangleKelp 目标保持 mower Idle、kills 不变。
- 端口 `ActorInstance.cs:530-534` puff type + `CombatDamage.cs:140-143` + `LevelRuntime.Mowers.cs:332-334,392-414`；与源 `Zombie.cpp:8586-8616`、`LawnMower.cpp:211-235` 的已测分支一致。
- 已验证的是 R6 点名两项；**`LawnMower::Update` 同段剩下的源条件没有一起带入**，见 §3 R7-01。

### 2.3 mower_cloud / Drop*（R6-D1）— 已测项 PASS
- `[P]` R164 双窗：`ParticleEffect_mower_cloud_*` 节点 Name=mower_cloud、Visible、DrawnItemCount>0；dying headless/burning 的 ArmDropped false→true 且 ArmDropped 事件+；Digger DropHead/Arm/Helm 全触发、立即移除；puff Puff 节点可见绘制。
- 端口 `LevelRuntime.Mowers.cs:397-410` 按 Puff→Particle→Drop*→KillActorWithLoot；`Audit`: `ActorSimulation.cs:1087-1114` 非水池行 Head→Arm→Helm→Shield；`ActorSceneBridge.cs:1638-1643` Sync 再 kill；`actors` SoundCue=zombie_died 实际映射 limbs_pop.ogg（`FoleyCueTable.cs:236`），不是播错。
- 残余（未动态证明，不计为本次新 FAIL）：源 `Zombie.cpp:8570-8584` Catapult/Zamboni 立即爆炸分支仍未被 Puff 表单列；作者 `W4_REVIEW6_ONESHOT_MOWER_R166.md:60-63` 已自列。

### 2.4 F-08 transition tick + midlevel 兼容 — PASS
- `src/Level/LevelRuntime.Advance.cs:160-167`：进入 Battle 同 tick 再跑一次完整 `UpdateBattle`；R159 日志 :257：`BattleTick1 wcd199/200 belt199 cards0 state=Flash1/399 bt=1`，与源 `Board.cpp:5729,5811-5816` 同 tick 递减一致；双窗同。
- 兼容：`LevelMidlevelSnapshot.cs` 新可选 bool（缺省 false legacy）；`LevelMidlevelCodec.cs:82-84` 新式 `TargetTick-BattleTick+1`；`LevelRuntime.Midlevel.cs:95,130,227,282` 捕获 true/恢复按快照记约定；`Advance.cs:160` 只在新式跑 F-08。
- `[P]` golden 30/0（`work/r7mech-golden.log` 最后 `GOLDEN SAVE SUMMARY pass=30 fail=0`，exit0）；R69 双窗 207/207；R70 双窗 83/83。未发现旧 expected/fixture 被改的迹象（本轮未重做逐字段 diff）。

### 2.5 N-02 Intro ESC pause — PASS（状态级）
- `src/Level/LevelScene.cs:5520-5532` Intro 暂停前设 bypass，unpause 后树先解除再清；`LevelScene.cs:5871-5875` 离树清理；`AudioDirector.cs:1274-1281` 用 `PauseAudioRules` 决定 music/foley 是否套 tree pause。
- `[P]` R159 双窗日志 :145-153：Intro timeline=2000 DaveCanPause=true；ESC 后 `treePaused=True`, `track=crazy_dave music=True/False`, `rainPlaying=True anyPausedFlag=False bypass=True timeline=2000`；unpause 后 bypassFalse、music/rain仍播放。与源 `Board.cpp:4687-4691` 的 Intro 例外相符。
- 未做人耳验证；R159 runner 带 `--mute`，但读的是 AudioDirector/池实际状态。

### 2.6 R129 seed 探针 — PASS（默认 seed 范围）
- `R129PoolPreviewProbe.cs:278-...` 不再硬编码 ExpectedPoolMix，从 `rt.WaveZombiePlan` 按源公式重算；默认 seed 20261213 双窗 404/0。424243 HD 未在本席复跑（视觉席已有记录），不把旧记录算本轮 [P]。

## 3. Findings（file:line → 源证据 → 复现/影响）

### R7-01 [中][既有 mower gate 残留，非本轮新引入，但属于 R6-02 同一函数] READY mower 仍可被无头/Bungee 触发；Balloon 的 overlap>20 阈值仍缺

- **源 [S]** `LawnMower.cpp:225-233`：在 127/TangleKelp 门之后，只有 `(mMowerState != MOWER_READY) || (mZombieType != BUNGEE && mHasHead)` 才 `MowZombie`；Balloon 还要求 `aOverlap > 20`（`:227`），其它僵尸才 `>0`。这是“目标能不能触发/被碰”的前置条件，不是只影响动画。
- **端口** `src/Level/LevelRuntime.Mowers.cs:332-346`：现有过滤只查 `IsZombie/Phase!=Dead/IsBoss/MowerSquashStarted/Row/IsTangleKelpTarget/!EffectedByDamage(All)`；返回式最后对所有类型都是 `overlapX>0 && overlapY>0`。**没有**读 `mower.Phase == Idle (READY)`、`zombie.HeadDropped`、Bungie 类型；也没有 Balloon 的 20px 阈值。`ActorSnapshot.HeadDropped` 已存在（`ActorSceneContracts.cs:164`），可在该函数直接加，无需新状态。
- **可达性**：无头僵尸是正常对局状态：Z_01 最大 body 270，`ActorInstance.cs:946-982` 在 `BodyHealth<90` 时 `HeadDropped=true` 而 `Health>0`/`IsAlive=true`；它随后走到 READY 小推车时，源因 `mHasHead=false` 不触发小推车，端口在同位置会触发并碾压（或至少触发 mower 音效/速度/丢车标记）。Balloon 在 4-3 等关卡存在，边缘擦过 1..20px 时源不触发、端口触发。
- **本席证据级别**：静态 [S]+端口，`[P]` 未取得（隔离动态探针未跑成，见 §1.1）。按门禁属于真实源不等价，建议不要因为 R164 的 MC/Tangle 两项 PASS 就宣布 mower gate 已完整。**最小修法**：在 `MowerOverlapsZombie` 加 `if (mower.Phase == MowerPhase.Idle && (zombie.Definition.LegacyId == "BUNGEE_ZOMBIE" || zombie.HeadDropped)) return false;`（或快照字段），overlap 判断对 `Z_17` 用 `>20`；补 Core/真窗：headless Z_01 + Z_17 边缘 overlap 各一条正反例。

### R7-02 [低-中][新代码 D1 局部不等价；窄路径] MowDown Puff 的 DropShield 只清 shield 数值，未走 Newspaper DropShield 副作用

- **源 [S]** `Zombie.cpp:7564-7590` 的 DropShield NEWSPAPER 分支：`StopEating`、`mZombiePhase=PHASE_NEWSPAPER_MADDENING`、`PlayZombieReanim("anim_gasp")`、`DetachShield`、粒子 `PARTICLE_ZOMBIE_NEWSPAPER`，当 flags=0 还 `PlayFoley(FOLEY_NEWSPAPER_RIP)` + `AddAttachedReanim(-11,0,REANIM_ZOMBIE_SURPRISE)`。MowDown Puff 分支在 `Zombie.cpp:8607-8612` 明确调用 `DropShield(0U)`。
- **端口** 新 `ActorInstance.cs:1251-1258` 只做 `ShieldHealth=0; ShieldType=0; ShieldDropParticleSuppressed=false`；`ActorSimulation.cs:1112` 调用它后只靠 `Actor.cs:434-490` 的通用 `ApplyArmorDepleted` 产生破盾粒子，没有 `host.PlayCue("newspaper_rip")`，也没有 surprise/gasp（虽然同 tick 马上 DieWithLoot，Reanim 可能不可见，但 **rip 音效是可听的缺失**；`newspaper_rip` 在 `FoleyCueTable.cs:272` / `AudioDirector.cs:863` 已注册）。
- **可达性（窄）**：先让 Newspaper 变成无头且未死（BypassShield 打 body 至 <1/3、盾仍>0），再用火进入 300-tick IsBurnedPhase（`ApplyBurn` 的 !mHasHead 分支），此时盾仍附着；running mower 命中走 Puff 分支，源会 rip，端口只碎盾无声。普通行走 Newspaper 不会走 Puff 分支；Dying newspaper 通常已在 PlayDeathAnim DropShield 时 rip。
- **本席证据级别**：静态 [S]+端口，未做 [P]；因 narrow path 不作为主阻断，但属于 D1 新代码“DropShield(0)”只覆盖了粒子、漏了 Newspaper 声音。修法：在 DropShieldForMowDownPuff 对 Newspaper 类型调 `host.PlayCue(ArmorFoley.NewspaperRipCue)`（或复用正常 DropShield 的完整分支；注意同 tick 删除的 anim 可省）。

### R7-03 [信息][静态、当前不可达] DropArmForMowDownPuff 对 DolphinRider 按类型一刀切，源按 phase

- `ActorInstance.cs:1227`：`Definition.DolphinRider is not null` 即 block；源 `Zombie.cpp:3895-3898` 只 block `PHASE_DOLPHIN_WALKING/INTO_POOL/RIDING/IN_JUMP`。若统一 phase 已是 `Dying`，源 `DropArm(0)` 可继续。
- 但当前端口 Dolphin 在非 WalkingInPool 的致死会直接 Dead（`ActorInstance.cs:1007-1015`），WalkingInPool 只在池行由 pool cleaner 分支（`LevelRuntime.Mowers.cs:365-379`）处理而不调用 `ApplyMowDownPuffDropParts`；故本席未找到主流程可达差异，只记代码过宽，不作为 FAIL 计数。Snorkel IntoPool 的同样问题也被致死直接 Dead 掩盖。

## 4. 旧红 / 已知未闭（不得算通过）

- **FoleyLiveProgressR50**：`runs/r7mech_foley50_43/run.log:335` = `20 checks failures=4` exit1；M2 两个 voice 同时结束，`posN=0.641/0.645`、`len=0.755`，不是一次 voice 播完/另一次仍播的 split；CHAIN 与 legacy migration 级联。与作者说明 `W4_RESUME_REGRESSION_R141.md:53` 的“墙钟易碎/合成关卡无 Dave”一致但**红灯仍在**，本席没有改它。
- **AudioRngR45**：`runs/r7mech_audiorng45_43/run.log:39` = `bad=[vase_breaking:missing,pogo_zombie:missing,magnetshroom:missing]`，`33 checks failures=1` exit1。三个 cue 在 `FoleyCueTable.cs:185,281,283` 存在，但 `AudioDirector.Cues` 里搜不到登记；和 `W4_RESUME_REGRESSION_R141.md:54` 相同。属于既有目录漂移，不是 Round13 新回归，但需要收口。
- **前轮其它残项未变/本轮未重验**：Digger `aRenderOffset=7` 的行内压缩、normal-death 停 Digger/Jack 音早于源 fade 尾、DIGGER_TUNNEL 逐像素 mask、Zombie_surprise 世界坐标近似；`mSawYeti`/KilledYeti 持久化按上轮重放架构仍为 UNVERIFIED；4-10 30 波完整自然 E2E、4-10通关奖励→5-1 未跑。
- **golden 单 case 顺序耦合**：前轮记录 `--golden-only=1-8-chooser-six-r99-head` 仍 1 pass/3 fail；本轮只跑全量 30/0，未重测单 case，不声称其已修。

## 5. 未验 / 限制

- 没有新的 [O] 1.0.0.1051 反编译；R7-01/R7-02 是 [S] GOTY + 端口静态，未取得动态 [P]；故对 lead 的“新 FAIL”应记为**静态确认待动态补齐**，不是已录到真窗。
- 本席逐行读了 `docs/FIDELITY_GATES.md` §2/§4/§7（及全文）、`docs/USER_BUG_LEDGER_W1_W3.md` 全 440 行、`INDEPENDENT_REVIEW6_MECHANISM_R141.md` 全、`INDEPENDENT_REVIEW5_MECHANISM_R141.md` 全、`INDEPENDENT_REVIEW4_MECHANISM_R141.md` 全，并对 1–3 轮 mechanism 报告扫描标题/FAIL 摘要；**未逐行读** 6 轮全部 DATA/VISUAL 报告，未读 `docs/INDEPENDENT_REVIEW{1..6}_{DATA,VISUAL}` 全文；这由相应席位覆盖。读过 `W4_REVIEW6_ONESHOT_MOWER_R166.md`、`W4_LEVEL410_R141.md`（含 §8-10）、`W4_RESUME_REGRESSION_R141.md`、`SAVE_COMPATIBILITY.md` §9、`W4_GOLDEN_RECORD_R141.md`、`W4_REVIEW5_BURN_R165.md`、`DIGGER_*` 摘要及 `ROUND13_R129_SEEDED_MIX_R141.md`。
- 未跑 validate-data、capability、CoordinateGate/LevelIdGate、1-1 selftest、R141Fog/R140/R151/R160/R161/R162/R163/R147/R155/R156/R158/R164 之外旧 probe、全 50 关窗口 sweep、4-10 全波 E2E；不代表它们过。
- runner 全部 `--mute`；R164/R159 的音频结论是 CueLog/池/音乐状态，不是波形输出。未改用户存档（runner 独立 APPDATA/LOCALAPPDATA/TEMP）。

## 6. 证据索引 / 复现

- 工作区日志（相对 `D:/all/项目/DSH工作区/`）：`runs/r7mech_burn43/run.log:432`、`runs/r7mech_burn169/run.log:432`、`runs/r7mech_159_43/run.log:411`、`runs/r7mech_159_169/run.log:411`、`runs/r7mech_r69_43/run.log:4719`、`runs/r7mech_r69_169/run.log`（`R69 SUMMARY checks=207 pass=207 fail=0`）、`runs/r7mech_r70_43/run.log`、`runs/r7mech_r70_169/run.log`（`R70 SUMMARY checks=83 pass=83 fail=0`）、`runs/r7mech_s129_43/run.log`、`runs/r7mech_s129_169/run.log`（`R129 SUMMARY … pass=404 fail=0`）、`runs/r7mech_foley50_43/run.log:335`、`runs/r7mech_audiorng45_43/run.log:192`。
- 机械日志：`work/r7mech-build.log`、`work/r7mech-core.log`、`work/r7mech-golden.log`（`GOLDEN SAVE SUMMARY pass=30 fail=0`，exit0）。
- 源码 [S]：`Lawn/LawnMower.cpp:208-235`（227 Balloon >20、230 READY 的 Bungee/无头门）；`Lawn/Zombie.cpp:3493-3505,3514-3525,3885-3909,7546-7590,8586-8617,8712-8730,9582-9585,9619-9631`。
- 端口：`src/Level/LevelRuntime.Mowers.cs:324-346,363-419`；`src/Actors/ActorInstance.cs:530-534,1196-1259`；`src/Actors/ActorSimulation.cs:1081-1114`；`src/Actors/CombatDamage.cs:140-143`；`src/Actors/ActorSceneBridge.cs:1631-1643`；`src/Presentation/Reanim/OneShotReanimEffect.cs:30-48`；`src/Level/LevelRuntime.Advance.cs:149-167,183-205`；`src/Level/LevelRuntime.Midlevel.cs:95,126-130,227,282`；`src/Core/Level/LevelMidlevelCodec.cs:82-84`；`src/Core/PauseAudioRules.cs:1-20`；`src/UI/Audio/AudioDirector.cs:1018,1242-1281`；`src/Level/LevelScene.cs:374,5520-5532,5871-5875`；`src/Dev/R129PoolPreviewProbe.cs:278,333`。
- 文档：`docs/FIDELITY_GATES.md`、`docs/USER_BUG_LEDGER_W1_W3.md`、`docs/INDEPENDENT_REVIEW{,4,5,6}_MECHANISM_R141.md`、`docs/W4_REVIEW6_ONESHOT_MOWER_R166.md`、`docs/W4_LEVEL410_R141.md`、`docs/W4_RESUME_REGRESSION_R141.md`、`docs/SAVE_COMPATIBILITY.md`、`docs/W4_GOLDEN_RECORD_R141.md`、`docs/W4_REVIEW5_BURN_R165.md`、`docs/DIGGER_*`、`docs/ROUND13_R129_SEEDED_MIX_R141.md`。
- 本席真实结论：**FAIL**（Round13 主链全部实测 PASS，但 R7-01 的 mower READY-head/Bungee 与 Balloon>20 目标门仍不等价，另有 R7-02 窄路径音效缺口及 R50/R45 旧红仍在）。未修改 production/test、未 commit；唯一主仓新增 `docs/INDEPENDENT_REVIEW7_MECHANISM_R141.md`。
