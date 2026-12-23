# W4 独立验证 #6 — 视觉 / 坐标 / 宽屏派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（本席视觉/坐标/宽屏，成员 `w4-review6-visual`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=67f53c81a77980c37023f11b5c2234feadfe7963`（67f53c8，第五轮 review 修复后）。开始时 `git status --short` 为空（仅同轮 peer 的未跟踪机制报告在收尾出现，本席未改）。**只读**：未改 production/test、未 commit；主仓只新增本报告；隔离 profile、work-only harness 与日志全在 `D:/all/项目/DSH工作区/work/r6vis*`、`work/runs/r6va*`。
> 口径：`[S]`=本地 PvZ-Portable `work/pvz_research/_src/PvZ-Portable/src` 源码；`[P]`=本席本轮 fresh 实跑/真窗日志。未运行原版 exe/录像，不把 `[S]` 叫作实机录像。
> 已读：`docs/FIDELITY_GATES.md` 全文（§2/§4/§7 重点）；`docs/USER_BUG_LEDGER_W1_W3.md` 全 440 行；前五轮视觉报告全文及前五轮数据/机制报告的结论与关联项；`W4_REVIEW5_BURN_R165.md`、`W4_REVIEW4_BURN_DIENOOT_BOBSLED_R164.md`、`ROUND11_PROBE_FIXES_R141.md`、`W4_GOLDEN_RECORD_R141.md`、`W4_YETI_REPLAY_R160.md`、`DIGGER_YETI_REVIEW3_R153.md`、`VASEBREAKER_R141.md`、`W4_LEVEL410_R141.md`、`FOG_R141.md` 等相关章节。
> 基线：隔离/主仓 `dotnet build PVZGodotZP.csproj --nologo -v q` → exit 0，0 errors；Core 全量 → **1851 passed / 0 failed**；CoordinateGate **PASS 187 files**；LevelIdGate **PASS 168 files**（日志 `work/r6vis-build.log`、`work/r6vis-core.log`、`work/r6vis-coordinate.log`、`work/r6vis-levelid.log`）。

## 0. 结论（先给 lead）

**不通过（FAIL，1 条产品视觉/表现 FAIL）。** R5-V1/V2/V3 的烧灼修复经 fresh 双窗验证确实做了；本轮用新的 work-only 真窗探针直接检查“一次性特效是否真的产生可绘制节点”，发现 **`OneShotReanimEffect` 从 r150 起就没有把 `ReanimDefinition` 绑到它的 `ReanimPlayer`**，所以所有通过 `ActorEventType.OneShotReanim` 发出的效果都静默失败。第五轮新加的 R5-02 mower-puff 分支正好调用了这条坏链路：**R164 探针 33/0、日志却说 `anim_puff not found in '<none>'`，画面上的 Puff 从未画出**；同样原因，既有 Digger 的 `Digger_rising_dirt` 和 `Zombie_surprise` 也从未渲染。

- **R6-V1（产品视觉 FAIL，中/高）**：`src/Presentation/Reanim/OneShotReanimEffect.cs:21-44` 的 `Configure` 只 `new ReanimPlayer`，从未 `player.Configure(def, …)`；`TryPlay`/`PlayFrameRange` 因 `_definition == null` 立即返回 false，`SpawnOneShotReanim` 把节点 `QueueFree()` 后返回 null（`Actor.cs:719-736`）。R164 fresh 双窗各 33/0，但每窗恰有 2 次 `ReanimPlayer: animation 'anim_puff' not found in '<none>'`；独立真窗探针中 Puff 资产/animation 存在且手工 `ReanimPlayer.Configure` 可用，却对 Puff、Digger_rising_dirt、Zombie_surprise 的 OneShot 事件均得到新增特效节点 `0→0`（双窗 6 pass / 3 fail）。
- **R5-V1/V2/V3（上一轮三项产品视觉 FAIL）本轮 PASS**：fresh `R164BurnReview5Probe` 在 800x600 与 1280x720 -Wide 均 **33 pass / 0 fail，exit 0**；真窗截图确认黑体、70/270 血量仍在、头臂粒子继续落。详见 §2。
- **前轮视觉修复回归 PASS（本轮实际跑到的范围）**：4-1..4-10 全部十关、R151/R160/R161/R162/R163/R155/R147/R141Fog/R113 dave/R156/PreviewR45/R129 的新 tag 双窗全部 exit 0、fail=0；R161 HD+seed424243 双窗也 33/0。详见 §3。
- **仅探针/覆盖（不是本轮产品 FAIL）**：R129 HD+seed424243 为 **394/18 exit1**；18 条全是 probe 自己的默认 seed 快照/重开断言，默认 seed 双窗仍是 404/0，见 §4。
- **发布判定**：至少 R6-V1 这条可见特效缺失未清，按 FIDELITY_GATES §4 不能宣布“连续三遍零新问题”；请把 OneShot 绑定修好并补一个真窗“节点存在且绘制帧变化”的回归后，再交 fresh 全量。

## 1. R6-V1 — OneShotReanim 全链路不渲染（新发现；R5-02 新分支受影响）

### 1.1 原版/需求证据

- [S] `Zombie.cpp:8586-8616`：`Zombie::MowDown` 对 `PHASE_ZOMBIE_DYING`、`PHASE_ZOMBIE_BURNED` 等分支 `AddReanimation(mPosX-73, mPosY-56, mRenderOrder+2, REANIM_PUFF)`，`SetFramesForLayer("anim_puff")`，并在 `(mPosX+110,mPosY+0,renderOrder+1)` 发 `PARTICLE_MOWER_CLOUD`，然后 `DropHead/Arm/Helm/Shield(0)`、`DieWithLoot()`。这是源画面里死亡/烧灼僵尸被割草机碰时的可见 Puff，不是内部计数。
- [S] `Zombie.cpp:2734-2735,2777-2778`：Digger `PHASE_DIGGER_RISING` / `RISE_WITHOUT_AXE` 都 `AddReanimation(mPosX+13,mPosY+97,mRenderOrder+1,REANIM_DIGGER_DIRT)` 并 `mAnimRate=24`；`:2765` 无斧 PAUSE 的 `PHASE_COUNTER==150` 调 `AddAttachedReanim(23,93,REANIM_ZOMBIE_SURPRISE)`。三者都是源认证过的可见动画。

### 1.2 实现（file:line → 为什么必失败）

- `src/Level/LevelRuntime.Mowers.cs:385-398`（R5-02）在 `!snapshot.IsAlive` 分支只 `ReportActorEvent(OneShotReanim, …, "Puff|anim_puff|12|0")`；`:394` `KillActorWithLoot` 立即移除；注释与 `docs/W4_REVIEW5_BURN_R165.md:21,53` 都称“emits Puff reanim”，但那条 Puff 从未建立绘制节点。
- `src/Presentation/Actors/Actor.cs:719-736` 的 `SpawnOneShotReanim` 解析 spec 后 `var node = new OneShotReanimEffect…; if (!node.Configure(Assets, reanim, animation, rate, loop)) { node.QueueFree(); return null; }`。
- `src/Presentation/Reanim/OneShotReanimEffect.cs:21-44` 的 `Configure`：`:24` 加载 `def`，`:26` `new ReanimPlayer { Name="OneShot", AutoAdvance=false }`；随后 **没有** `player.Configure(def, …)` 或任何给 `_definition` 的赋值。`string.IsNullOrWhiteSpace(animation)` 时走 `:32` `player.PlayFrameRange(...)`；有动画名时走 `:38` `player.TryPlay(...)`。`ReanimPlayer.PlayFrameRange`（`ReanimPlayer.cs:466-469`）第一句 `if (_definition == null) return false;`；`TryPlay`（`:402-409`）因 `_definition?.FindAnimation(...) == null` 打 `not found in '<none>'` 并 false。两条路都到不了 `:42 AddChild(player)`。
- 这不是“资源没打进去”：R164 fresh 已 `REANIM loaded Puff fps=12 frames=15 tracks=2 anims=1`，`assets_local/generated/startup_slice/reanim/json/Puff.json` 有 `animations.anim_puff`（6..14，9 帧）；`Digger_rising_dirt.json`（25 帧）与 `Zombie_surprise.json`（15 帧）也在 slice。根因是 `player` 没绑 `def`；修一处即可恢复三类效果：对命名动画用 `player.Configure(def, animation, loop, 1f)`（或绑 `_definition` 后 `TryPlay`），对空 animation 走 `player.ConfigureFrameRange(def, "full", 0, _frameCount-1, loop, 1f)`。
- 触发面：R164 的 `MowZombie` 测试在 `r6vis_burn_{43,169}` 真实触发了两次 puff-kill；每条 `OneShotReanim` 事件由 bridge 分发给 `Actor.OnActorEvent` 后同 tick 同步调 `Configure`，所以没有任何异步竞争。`World4Digger.cs:252-254,294,300-315` 的三处 Digger OneShot 也全走同一 `SpawnOneShotReanim`。

### 1.3 本轮 fresh 复现与证据（不是复述作者）

1. **官方探针 fresh 双窗**：`& .\work\r142-chooser-rerun.ps1 -Tag r6vis_burn_43 -Locale en -Resolution 800x600 -Scene res://src/Dev/R164BurnReview5Probe.tscn -TimeoutSec 300 -NoBuild`，以及 `-Tag r6vis_burn_169 -Resolution 1280x720 -Wide`；两窗 exit 0、`R164 BURN SUMMARY … pass=33 fail=0`（`runs/r6vis_burn_43/run.log:329`，`runs/r6vis_burn_169/run.log:329`）。但同一日志分别在 **`:506` 与 `:530`** 打：
   - `WARNING: ReanimPlayer: animation 'anim_puff' not found in '<none>'`
   - 两窗各 2 次，栈第 [1] 帧为 `OneShotReanimEffect.Configure` 第 38 行、[2] 帧为 `Actor.SpawnOneShotReanim` 第 731 行，接着马上是 mower puff-kill 的 `killed=True`。R164 的断言只数 `rtc.ActorEvents.Count(e => e.Kind == "OneShotReanim")`（`:351,354,358,371`），不检查节点是否建出/是否有绘制，所以 33/0 与缺失并存。
2. **独立 work-only 真窗探针**（隔离副本 `work/r6vis/repo`，`git archive HEAD` 出，不写主仓）：`R6VisualAuditProbe` 在真实 `LevelScene` 1-1 Battle、`display=Windows`：先 `assets.LoadDefinition("Puff")`，断言 `FindAnimation("anim_puff") != null` 且 `new ReanimPlayer().Configure(puffDef,"anim_puff")` 后 `CurrentAnimation.Name == anim_puff`；然后经同一 `Actor.OnActorEvent(ActorEventType.OneShotReanim,…)` 发 `Puff|anim_puff|12|0`、`Digger_rising_dirt||24|0`、`Zombie_surprise||12|0`，检查父节点下 `OneShotReanim_*` 子节点数：三项均 **`children 0->0`**。两窗日志：`work/runs/r6va5_43/run.log:153-160`、`work/runs/r6va5_169/run.log:153-160`，`R6V SUMMARY … pass=6 fail=3`；两窗均 exit 1（该探针只为这三条有效 source-expected 断言）。
3. **既有 R151 fresh 日志旁证**：`runs/r6vis_s151_169/run.log:366,426` 在正常 Digger 流程中读到 `WARNING: reanim 'Digger_rising_dirt': no animations found, adding anim_all`、`WARNING: reanim 'Zombie_surprise': no animations found, adding anim_all`，栈同样经过 `OneShotReanimEffect.Configure:24`；即 R151 的 60/0 只证明事件/状态，不证明这两个原版 dirt/surprise 可见。此前 review3/4 已把“Zombie_surprise 世界位、不 follow-attach、pixel mask 未证”列为残留，但没人发现连 OneShot 节点本身都没有；本次是新的“节点绑定/可见性”角度。

**影响**：R5-02 新分支把本来有 LawnMowered 压扁动画的 Dying/Burned 僵尸改成立即消失（代码是源语义），同时本应出现的 Puff 因绑定缺陷不见，于是 300-tick 烧灼/濒死被割草机碰到时的**瞬时反馈完全缺失**；Digger 正常出土/无斧 surprise 也缺了源画面中的尘土/惊讶动画。两者均是玩家可见的 G2/G3 原版动画缺口，不是仅测试瑕疵。

## 2. R5-V1/V2/V3 与 R5-01/02 的 fresh 复验（本席独立实跑）

`R164BurnReview5Probe` 双窗均 `R164 BURN META display=Windows visible=800x600 / 1066x600`，`SUMMARY pass=33 fail=0 wide=False/True`，exit0。关键实测（169 窗日志，`runs/r6vis_burn_169/run.log`）：

| 项 | fresh 实测 | 判定 |
|---|---|---|
| R5-V1 烧灼黑体 | Z_01 掉头70HP→`ApplyBurn`：`IsBurnedPhase=True counter=300 alive=False`，body `Tint=(0,0,0,1) additive=(0,0,0,1) hasAddPass=False bodyVisible=True`；12 tick 后仍黑 | **PASS**；fresh 图 `runs/r6vis_burn_169/r6vis_burn_169_burned_headless_t12.png` 目检为黑剪影，非绿脸棕衣 |
| R5-V2 断头/断臂粒子 | 烧灼前 ages `6,6→18,18`，positions `(391.826,321.453);(372.9,270) → (396.528,342.985);(400.148,246.289)`；12 tick 后仍动 | **PASS** |
| R5-V3 血量条 | 掉头后`70/270`、烧灼后12 tick `HealthOverlayVisible=True`，截图同位置清楚显示 `70/270`；body仍可见 | **PASS**；启用的是真实 `SetZombieHealthDisplayEnabled(true)` |
| R5-V1/03 Dancer 冻结 | `anim_armraise`、`AutoAdvance=True→False`、cursor `0→0` 保持同 clip，`State=DancingLeft/timer0` 不变；`AgeTicks 122→134`，counter288；spotlight visible 且 modulate=(.980392,.980392,.627451,1) 与 `RgbForAge(134)` 相同 | **PASS**；fresh 图 `…burned_dancer_t12.png` |
| R5-V1 shield 黑体+盾 | Z_07 吃态 `_shieldArmPose=1`，ApplyBurn 后仍是 1，body/shield tint/additive 均黑、`HasShieldExtraAdditivePass=False` | **PASS** |
| R5-01 烧着的气球 | `ApplyBurn` 后 `IsBurnedPhase=True counter=300 State=Burned alive=False Flying=False`，body `Tint=(0,0,0,1) additive=(0,0,0,1)`，HP 270 不变；普通伤害 false、再 burn false、不 charred/不移除；fresh 图 `…burned_balloon_t0.png` 目检身体和气球全黑、`270/270` 仍显示 | **PASS** |
| R5-02 Dying/Row/割草机 | real bridge `ApplyAreaDamage(Burn,127)` hits=1→immediate `Phase=Dead RemoveRequested=true ImmediateBodyRemoval=true !AshDeath`；RowBurn hits=1 清 chilled150/ice80；running mower 对 Dying 与 burned 各 kills+1、RemoveRequested、Puff 事件+1、无 MowerSquash overlay | 状态 **PASS**；Puff 实际未绘见 R6-V1 |
| R5-02 Mower Puff | 两窗日志各 2 次 `anim_puff not found in '<none>'`；独立探针 Puff 子节点0 | **FAIL（R6-V1）** |

**一个容易误判的截图数字（非 bug）**：作者 R164 图 `runs/r6vis_burn_169/r6vis_burn_169_burned_dancer_t12.png` 中掉头 Dancer 的血条显示 `13/500`，而不是日志的 70；本席独立探针在同样跑 `DanceBlocksWalk` 等待循环时也看到 70→28，并记录到 `Damaged actor=7 value=3 text=Z_09`。这由 `ActorSimulation.TryHeadlessBleed`（`ActorSimulation.cs:1321-1337`：普通活着的掉头僵尸，`Rand(5)==0` 时 MaxHealth≥500 掉3）产生，源与实现一致，**不列 R5-V3 回归**。停止在掉头帧（不跑循环）时，独立探针 overlay 始终为 `70/500`。

## 3. 前轮视觉/坐标/宽屏修复 fresh 回归

全部是新 tag、独立 APPDATA/profile、真 Windows 窗口（`display=Windows`，日志有 `visible=800x600` / `window=1280x720`、`visible=1066x600`），runner=`work/r142-chooser-rerun.ps1 -Locale en -NoBuild`。每个日志 `META exit=0` 且 `FAIL` 条数为 0。

### 3.1 W4 十关（4:3 / 1280x720 -Wide 各一次）

| 关/Scene | 800x600 | 1280x720 -Wide |
|---|---:|---:|
| 4-1 R143World4Level41Probe | 14/0 | 14/0 |
| 4-2 R145World4Level42Probe | 14/0 | 14/0 |
| 4-3 R148World4Level43Probe | 14/0 | 14/0 |
| 4-4 R149World4Level44Probe | 14/0 | 14/0 |
| 4-5 R146VasebreakerProbe | 54/0 | 54/0 |
| 4-6 R152World4Level46Probe | 14/0 | 14/0 |
| 4-7 R154World4Level47Probe | 14/0 | 14/0 |
| 4-8 R157World4Level48Probe | 14/0 | 14/0 |
| 4-9 R158World4Level49Probe | 13/0 | 13/0 |
| 4-10 R159World4Level410Probe | 57/0 | 57/0 |

对应 tags `r6vis_w{41,42,43,44,45,46,47,48,49,410}_{43,169}`。`runs/r6vis_w410_169/run.log` 仍有 `STORMY410 SUMMARY pass=57 fail=0 seed=20261213 wide=True`，证明 N-01 修复、4-10 雨/闪数字未回退（本席未独立重做全部雨粒子像素 mask，见 §5）。

### 3.2 视觉/角色/宽屏系统与后续修复

| Scene | 800x600 | 1280x720 -Wide | 关键 fresh 摘要 |
|---|---:|---:|---|
| R151SplitStarDiggerProbe | 60/0 | 60/0 | DIGEST 双窗相同；Digger 影子/镜像/隧道状态保持。**但 dirt/surprise OneShot 从未画，见 R6-V1** |
| R160World4YetiReplayProbe | 47/0 | 47/0 | 默认 seed20261213 的 preview/Yeti 重玩状态全过 |
| R161RakeProbe | 33/0 | 33/0 | 宽屏像素区与 pair-diff 已修；HD+seed424243 下面也过 |
| R162OrdinaryRakeProbe | 14/0 | 14/0 | 不再 stale 截图（本席本轮未逐像素再核该 PNG） |
| R163RakeBobsledProbe | 9/0 | 9/0 | 快照 flag 断言；整段冰面/雪橇 live 仍未证 |
| R155PogoMagnetProbe | 29/0 | 29/0 | 29/0；Pogo/Magnet 位置/状态 |
| R147BloverBalloonProbe | 87/0 | 87/0 | 吹飞/气球正常路径未回退 |
| R141FogProbe | 67/0 | 67/0 | 软雾/16:9 右缘/Plantern/Blover 修复未回退 |
| R113LevelFeelProbe `-Mode dave` | 18/0 | 18/0 | 字幕居中（未在本轮重拍 CN/zh） |
| R156BowlingLayerProbe | 33/0 | 33/0 | `zs=7,17,27,37,47` 两窗同；1-5 行层/影子 |
| PreviewRngR45Probe | 80/0 | 80/0 | 预览 RNG 回归 |
| R129PoolPreviewProbe | 404/0 | 404/0 | 默认 seed 双窗过（含 3-5/3-10 无 chooser 修复）；新 seed 见 §4 |

**HD+新 seed 补测（相对上一轮的新方法）**：用 `work/r5vis-runner.ps1`（仅 work-only，main repo，`--hd=1 --seed=424243`）重跑 `R161RakeProbe`：`r6vis_h161_43` 与 `r6vis_h161_169` 均 **33/0 exit0**，证明 R5-P2 的 MaskedPairDiff 修复在 HD+新 seed 下成立（日志 `runs/r6vis_h161_{43,169}/run.log`）。R151/R160 默认 seed 的旧问题不影响本轮结论。

## 4. 仅探针 / 覆盖层失败（R6-P1；不计产品 FAIL）

- **R6-P1（probe 证据，低）**：用 `work/r5vis-runner.ps1 -Tag r6vis_h129_169 -Locale en -Resolution 1280x720 -Wide -Hd -Seed 424243 -Scene res://src/Dev/R129PoolPreviewProbe.tscn -TimeoutSec 300 -NoBuild` → **exit1，`R129 SUMMARY … pass=394 fail=18 seed=424243`**。18 条由 9 条 `plan mix is the source-rule snapshot` 与 9 条 `close/reopen same preview` 组成；例如 3-1 实际 `mix=[Z_01x7,Z_02x2,Z_11x1] expected=[Z_01x5,Z_02x4,Z_11x1]`，而 `3-1 close/reopen… oldCount=10 newCount=10 actors=10 ui=Interactive sameSlots=True` 仍未通过。
  - `R129PoolPreviewProbe.cs:287-318` 的 `ExpectedIds/ExpectedPoolMix` 是默认 seed20261213 的固定快照，`-Seed 424243` 已实际改变出怪配比；`docs/ROUND11_PROBE_FIXES_R141.md` 自列限制“未对其它 chooser level/随机种子逐一重跑 R129”。因此这不是 3-1 mix 的产品回归（default seed 双窗 404/0；source公式此前独立数据席已验证）。`close/reopen` 失败的确切子条件该日志未打印，本席只标 UNVERIFIED/探针泛化不足，不据此宣称产品重开预览错误。
- **R164 自证盲点（证据层，非独立第二 FAIL）**：R164 只比较 `ActorEvents` 的事件次数，不检查 `OneShotReanimEffect` 是否存在；所以会把 R6-V1 记成 33/0。修 R6-V1 后需把真窗断言加到“节点存在 + 子 ReanimPlayer 非空 + 帧变化”，并覆盖 4:3/16:9。
- R129 default 双窗虽 404/0，未再跑 1920x1080；R164 没跑 HD/CN；本轮没重跑 `R122` 等 W1–W3 全量视觉探针。"unverified" 不等同 PASS（见 §5）。

## 5. 未验/限制（不计 PASS）

- 未运行原版 1.0.0.1051 exe/原版录屏；`[S]` 是本地 PvZ-Portable source + 原 EN 资源解析，不是 [O] 反编译。
- 未跑全量 30/20 波自然进程、奖励、存档、全屏、CN、1920x1080、HD 的 R151/R160/R164（R161 HD 新 seed 例外）；未重做全部 W1–W3 历史视觉矩阵（R122/R139/R131/R134 等）；未跑 golden/validate/selftest（机制/数据席/集成门禁范围）。因此不能把本轮写成整项目全量通过。
- R163 仍是反射/快照方法级；R4-03 bobsled MC 的移动渲染、GATE 的 `aRenderOffset=7` 行压缩、Zombie_surprise 的 follow-attach 语义不是本轮新验。`DIGGER_TUNNEL` 像素 mask 仍未证（前轮已披露）。
- R129 HD+seed 的新失败如上；R164 的截图是 art `ActorSimulation.Apply*` 在真实 LevelScene Battle 内触发，不是用鼠标走到自然爆炸/割草输入；但节点、Sprite、渲染都在真实窗口。
- 本席没有改 production/test、没有 commit；隔离副本 `work/r6vis/repo` 是 `git archive HEAD` 的 work-only 树，带 `assets_local` junction，辅助探针只在该副本。

## 6. 本轮换了什么新方法

1. **从“事件条数”转为“实际绘制节点”检查**：写独立真窗 `R6VisualAuditProbe`，读取真实 asset library 定义并手工构造 `ReanimPlayer.Configure` 作正对照，然后发 OneShot 事件检查父节点子节点；首次抓到 `OneShotReanimEffect` 绑定缺失（R6-V1）。这是前五轮探针没有的观察面。
2. **对 R5-V1/V2/V3 不只看 PASS**：读 4:3/16:9 的 fresh `R164` 全部关键行 + 直接目检三张 fresh PNG；并追查截图上 `13/500` 的差异，确认是源 `TryHeadlessBleed` 而非血显回归（避免误报）。
3. **fresh 全 W4 十关 + 12 个系统探针双窗**（新 tag、独立 profile）；另做 `R161` HD+seed424243、`R129` HD+seed424243 扩展，分别得到 33/0 PASS 与 394/18 的 probe-only FAIL。
4. **代码路径反证**：按 `MowZombie → ReportActorEvent → Actor.OnActorEvent → SpawnOneShotReanim → OneShotReanimEffect.Configure` 逐层核实，并与 `ReanimPlayer.TryPlay/PlayFrameRange` 的 `_definition==null` 失败分支逐行匹配。

## 7. 证据索引

- 基线：`work/r6vis-build.log`、`work/r6vis-core.log`、`work/r6vis-coordinate.log`、`work/r6vis-levelid.log`；HEAD=67f53c8。
- R5 fresh：`runs/r6vis_burn_{43,169}/run.log`（33/0；`:506,:530` 两窗各 2 条 anim_puff warning）；截图 `runs/r6vis_burn_169/r6vis_burn_169_{burned_headless_t12,burned_balloon_t0,burned_dancer_t12}.png`。
- 独立探针：隔离源码 `work/r6vis/repo/src/Dev/R6VisualAuditProbe.cs`、`.tscn`；runner `work/r6vis/r6vis-runner.ps1`；日志 `work/runs/r6va5_43/run.log:153-160`、`work/runs/r6va5_169/run.log:153-160`（均 `pass=6 fail=3`，Puff/Digger_rising_dirt/Zombie_surprise 子节点 0→0）；中间对照（未用于判定）`work/runs/r6va2_*` 等。
- 本轮 W4 矩阵：`runs/r6vis_w{41,42,43,44,45,46,47,48,49,410}_{43,169}/run.log`；系统矩阵：`runs/r6vis_s{151,160,161,162,163,155,147,fog,dave,156,45,129}_{43,169}/run.log`；HD/seed：`runs/r6vis_h161_{43,169}/run.log`、`runs/r6vis_h129_169/run.log`（失败细节与 R129 代码 `src/Dev/R129PoolPreviewProbe.cs:287-318,487-491`）。
- 源码：`src/Presentation/Reanim/OneShotReanimEffect.cs:21-44`；`src/Presentation/Actors/Actor.cs:719-736,703-706`；`src/Level/LevelRuntime.Mowers.cs:382-398`；`src/Actors/World4Digger.cs:252-254,294-315`；`src/Presentation/Reanim/ReanimPlayer.cs:402-409,466-469`；`src/Actors/ActorSimulation.cs:1321-1337`；[S] `Zombie.cpp:8586-8616,2734-2735,2765,2777-2778`；资产 `assets_local/generated/startup_slice/reanim/json/{Puff,Digger_rising_dirt,Zombie_surprise}.json`。
- 文档：`docs/W4_REVIEW5_BURN_R165.md:21,25-34,53`；`docs/ROUND11_PROBE_FIXES_R141.md`；`docs/FIDELITY_GATES.md` §2 G2/G3/G6、§4、§7；`docs/USER_BUG_LEDGER_W1_W3.md` F30–F33/B 类。

## 8. 给 lead 的最小行动单

1. 修 `OneShotReanimEffect.Configure` 的 definition 绑定（有名字 `player.Configure(def,animation,loop,1f)`；空 animation 先 `ConfigureFrameRange`），在 R164 以及 Digger R151/普通关卡验证 `OneShotReanim_*` 节点真实存在且截图/帧变化。
2. 给 `R164BurnReview5Probe`（或后继）增加上述可见性断言，避免 33/0 把 Puff 缺失藏过去；`MOWER_CLOUD` 仍为已知未做残留。
3. R6-V1 修后交 fresh 全量三席重验；R129 新 seed 只属 probe 覆盖，修改快照/重开断言前不要把 `r6vis_h129_169` 当产品绿，也不能把它当产品 FAIL。
