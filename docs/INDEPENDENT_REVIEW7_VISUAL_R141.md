# W4 独立验证 #7 — 视觉 / 坐标 / 宽屏派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（本席=视觉/坐标/宽屏，成员 `w4-review7-visual`，fresh 第七轮）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=cc0e84f79cb50c7b6593288a6292077f10113dc3`（cc0e84f；开始与收尾时 `git status --short` 仅 peer 未跟踪 `docs/INDEPENDENT_REVIEW7_DATA_R141.md`，无 production/test 改动）。
> 本席**只读**：未改 production/test、未 commit；主仓只新增本报告。辅助脚本/隔离 HEAD 副本/日志在 `D:/all/项目/DSH工作区/work/r7vis*`，新真窗运行在 `runs/r7vis_*` 与 `work/runs/r7va_*`（不在主仓）。
> 口径：`[S]`=本地 PvZ-Portable `work/pvz_research/_src/PvZ-Portable/src` 源码；`[P]`=本席本轮 fresh 真窗实跑/独立像素或数值。未运行原版 exe/录像；不把 `[S]` 写成原版实机录像。

## 0. 结论（先给 lead）

**FAIL（1 条产品视觉/表现 FAIL）。** Round13 的 OneShot 绑定修复确实生效：Puff / Digger_rising_dirt / Zombie_surprise 在真窗有节点、真绘像素、游标前进；mower Puff、mower_cloud、Drop* 粒子也真实生成并持续。**但 OneShotReanim 的播放帧位置映射与源不相等：把 `elapsed*rate/100` 直接当帧位置，而源 `PLAY_ONCE` 的显示帧位置是 `mAnimTime*(N-1)`。** 因此全部 OneShot（Puff 9 帧、Dirt 25 帧、Surprise 15 帧）比源快 `N/(N-1)`，且提前到达并钳在末帧；总寿命（N*100/rate tick）本身正确。详见 §2 R7-V1。

- **R7-V1（FAIL，新产品视觉，已双窗复现）**：`src/Presentation/Reanim/OneShotReanimEffect.cs:62-73` 的帧位置；Puff N=9：elapsed 37 端口 cursor=4.44（帧 4） vs 源 3.9467（帧 3）；elapsed 50：6 vs 5.3333；elapsed 60：7.2 vs 6.4；elapsed 70 端口已钳到末帧 8（该帧 alpha=0，`LastDrawnPartCount=0`）而源仍在 7.4667→8 的淡出中；75 tick 节点消失（寿命与源一致）。
- **Round13 点名的修复/新视觉：真窗复核 PASS（本席范围）**：`R164BurnReview5Probe` fresh 双窗 **41/0**；本席独立 work-only 真窗探针双窗 **20 PASS / 1 FAIL（唯一 FAIL 即 R7-V1）**。R6-V1 OneShot 实际绘制、MOWER_CLOUD、mower Puff/drop、F-08/N-02 均有实测通过证据，见 §3/§4。
- **没有发现其它新的视觉/坐标/宽屏 FAIL（本席本轮覆盖范围）**：主仓 29 探针×双窗矩阵 **58/58 次 exit=0、0 条 FAIL 行**；W4 十关、角色、Fog、Rake、Preview、R69/R70 都绿。Core **1857 passed/0 failed**；CoordinateGate PASS 188 files；LevelIdGate PASS 169 files。
- **发布判定**：仍有 R7-V1 一条产品视觉不等价；按 FIDELITY_GATES §4 不能宣布“连续三遍零新问题/通过”，请打回修 OneShot 帧位置后 fresh 重验。

## 1. 方法/基线（本席自己跑）

- 必读：`docs/FIDELITY_GATES.md` §0/§2 G1–G7/§4/§7；`docs/USER_BUG_LEDGER_W1_W3.md` 全 440 行；前六轮 `INDEPENDENT_REVIEW{,2,3,4,5,6}_VISUAL_R141.md` 全文；第 6 轮机制/数据报告结论；`W4_REVIEW6_ONESHOT_MOWER_R166.md`、`W4_REVIEW5_BURN_R165.md`、`W4_RESUME_REGRESSION_R141.md`、`W4_LEVEL410_R141.md` §8–10、`SAVE_COMPATIBILITY.md` §9、`W4_GOLDEN_RECORD_R141.md`、`ROUND13_R129_SEEDED_MIX_R141.md`、`DIGGER_TUNNEL_PARTICLE_R152.md`、`DIGGER_YETI_REVIEW3_R153.md`。
- `dotnet build PVZGodotZP.csproj --nologo -v q` → exit 0、0 errors（fresh 首编 108 条既有 warning；收尾增量 `r7vis-main-build.log` 0 warnings/0 errors）。
- `dotnet test tests/PVZGodotZP.Core.Tests/PVZGodotZP.Core.Tests.csproj --nologo -v q` → **1857 passed / 0 failed / 0 skipped**（`work/r7vis-core.log`）。
- `tools/fidelity/CoordinateGate.ps1` → PASS 188 files；`LevelIdGate.ps1` → PASS 169 files（`work/r7vis-coordinate.log`、`work/r7vis-levelid.log`）。
- 真窗 runner：`work/r142-chooser-rerun.ps1 -Locale en -Resolution 800x600|1280x720 [-Wide] -Scene … -TimeoutSec 300 -NoBuild`；每 tag 独立 APPDATA/profile。全矩阵脚本 `work/r7vis-run-all.ps1`，汇总 `work/r7vis-runs/SUMMARY-ALL.txt`。
- 独立探针：用 `git archive HEAD` 在 **work-only 副本** `work/r7vis/repo`（`assets_local` junction 指主仓资产、`.godot` 复制）新增 `src/Dev/R7VisualAuditProbe.cs/.tscn`（**不在主仓**），runner `work/r7vis/r7vis-runner.ps1`。真实 `LevelScene.tscn` 1-1 Battle、`Engine.TimeScale=0` 下 `rt.Step()` 逐 100Hz tick、`DisplayServer` 真 Windows 窗；4:3 `window=(800,600)`，16:9 `window=(1280,720) visible=(1066,600)`。在 `work/runs/r7va_final2_{43,169}` 各 **20 pass / 1 fail**；唯一 FAIL 是 R7-V1，其余为正向控制/验证。
- 像素证据用 PIL 独立差分（`work/r7vis/r7vis_diff_final2.py`）与目检裁切，不拿屏幕像素判逻辑。

## 2. R7-V1（FAIL）— OneShotReanim 帧位置映射比源快 N/(N-1)，提前到末帧/淡出

### 2.1 源与实现逐行

- [S] `PvzpLib/Reanimator.cpp:316-321`：Reanimation 构造默认 `mLoopType = REANIM_PLAY_ONCE`、`mAnimRate = 12`；`ReanimationInitialize` 取 `mFrameCount`。
- [S] `Reanimator.cpp:427-469`：每 100Hz `mAnimTime += 0.01 * mAnimRate / mFrameCount`；`PLAY_ONCE` 在 `mAnimTime >= 1` 时 `mLoopCount=1; mAnimTime=1; mDead=true`。
- [S] `Reanimator.cpp:908-929` `GetFrameTime`：除 `*_FULL_LAST_FRAME` 外 `aFrameCount = mFrameCount - 1`，`aAnimPosition = mFrameStart + mAnimTime * aFrameCount`，并在这两个 authored 帧间按 fraction 混合。即 `PLAY_ONCE` 的显示帧位置是 **`elapsed*rate/100 * (N-1)/N`**，不是 `elapsed*rate/100`。
- [S] `Zombie.cpp:8586-8616`：MowDown puff 分支 `AddReanimation(... REANIM_PUFF)` → `SetFramesForLayer("anim_puff")`（`Reanimator.cpp:1065-1073` 设 `mAnimTime=0` 并按该 track 的首/末可见帧设 `mFrameStart/mFrameCount`；Puff `anim_puff` 6..14 = N=9、fps=12）并 `AddPvzpParticle(MOWER_CLOUD)`。`Digger_rising_dirt` AddReanimation 是全局时间线 N=25、rate 24；`Zombie_surprise` N=15、rate 12（W4 Review6 文档）。
- [P] 实现 `src/Presentation/Reanim/OneShotReanimEffect.cs:62-73`：`var cursor = elapsed * _rateFps / 100f; … _player.SeekFramePosition(Math.Min(_frameCount - 1f, cursor));`；`_totalUpdates = ceil(frameCount*100/rate)`。`ReanimPlayer.CurrentPair`（`ReanimPlayer.cs:1829-1846`）直接以 `_cursor` 的整数/小数作 before/after 帧，所以该 cursor 就是显示帧位置。
- [P] 对照：`ActorSprite.cs:1133-1138` 已按源用 `sourceAnimTime * (count - 1)`（death/PLAY_ONCE_AND_HOLD）；`OneShotReanimEffect` 没乘 `(N-1)/N`。

### 2.2 实测（`[P]`，4:3 与 16:9 逐字相同；`work/runs/r7va_final2_{43,169}/run.log`）

| Puff anim_puff N=9, rate=12（host tick 增量 = elapsed） | 端口 `Cursor`（帧位置；帧索引=floor） | 源 `mAnimTime*(N-1)`（帧索引=floor） |
|---|---:|---:|
| elapsed=1 | 0.12（0） | 0.1067（0） |
| elapsed=3 | 0.36（0） | 0.32（0） |
| elapsed=10 | 1.2（1） | 1.0667（1） |
| elapsed=20 | 2.4（2） | 2.1333（2） |
| elapsed=37 | **4.44（4）** | **3.9467（3）** |
| elapsed=50 | **6.0（6）** | **5.3333（5）** |
| elapsed=60 | **7.2（7）** | **6.4（6）** |
| elapsed=70 | **8.0（8，已钳末帧；该帧 alpha=0，parts=0）** | **7.4667（7→8 淡出中）** |
| elapsed=74 | 8.0（8，parts=0） | 7.8933（7） |
| elapsed=75 | 节点消失（寿命与源一致） | mDead=true（同 tick） |

- 同探针 D：`Digger_rising_dirt` N=25, rate=24：elapsed 3 端口 cursor=**0.72** vs 源 **0.6912**（端口帧 0，源帧 0；但位置已差 0.0288，约 +4.17% 速度）；`Zombie_surprise` N=15, rate=12：elapsed 12 端口 **1.44** vs 源 **1.344**（约 +7.14%）。
- 因此 Puff 9 帧是 **+12.5% 帧速度**；端口在 elapsed≈66.7 就到帧位置 8（末帧 alpha=0，实际已看不见），源要到 elapsed 75 才到 mAnimTime=1/mDead；端口提前约 8 tick 停画并钳住。总寿命 `totalUpdates=75` 正确，不是寿命错误。
- 影响面：这是 Round13 R6-V1 绑定修好之后**新变成可见**的所有 OneShot 路径（Puff / Digger 出土尘土 / 无斧 surprise），不是 RNG/逻辑/伤害差异；R164 的 41/0 也未断言帧位置，所以全绿与偏差并存。按 FIDELITY_GATES §0.2/§2 G2/G3「动画速率/逐帧严格源」应记 FAIL。
- 修复方向（只建议，本席未改代码）：对 `PLAY_ONCE` 用归一化时间 `mAnimTime = elapsed*rate/(N*100)`，帧位置 = `clamp(mAnimTime,0,1) * (N-1)`（即 `cursor *= (N-1)/N`；与 `ActorSprite` 的 `sourceAnimTime*(count-1)` 同式），同时保留 `_totalUpdates=ceil(N*100/rate)`；循环路径另按源 `LOOP` 的 span=count-1 处理。并补 `elapsed` 采样断言（例如 37/50/60/70 的 cursor/绘制帧）到 R164 或后继探针，防回归。

## 3. Round13 新视觉的正向复核（本席真窗独立证据）

### 3.1 R6-V1 OneShot 实际绘制 — PASS（修好了，除 R7-V1 时序）

- **官方 R164 fresh**：`runs/r7vis_burn_43/run.log`、`runs/r7vis_burn_169/run.log` 均 `R164 BURN SUMMARY … pass=41 fail=0 wide=False/True`、exit 0；两窗均出现：
  - `PASS R6-V1 mower Puff OneShot node exists … detail=children=1 def=Puff anim=anim_puff parts=1 cursor 0->0.36 vis=True`
  - `PASS R6-V1 Digger_rising_dirt … def=Digger_rising_dirt anim=full parts=1 cursor 0->0.72`
  - `PASS R6-V1 Zombie_surprise … def=Zombie_surprise anim=full parts=1 cursor 0->1.44`
  - 不再有旧的 `animation 'anim_puff' not found in '<none>'`/`PlayFrameRange` _definition null 警告；R151 fresh 双窗也无该警告（只剩 loading 期的 `no animations found, adding anim_all` 既有提示——Digger_rising_dirt/Zombie_surprise JSON 的 animations 为空、按全局 timeline 使用，与 R13 文档一致）。
- **本席独立真窗探针**（非官方 R164）：直接经 `Actor.OnActorEvent(OneShotReanim…)` 发 Puff（X-73,Y-56,z=row*10+2）→ 两窗：
  - `Puff node binds Definition/anim_puff, visible and draws parts detail=puff=True def=Puff anim=anim_puff parts=1 vis=True/True`；`pos=(347,194) expect=(347,194) z=22`；`node removed at elapsed 75 total=75`；`R7V A timing … hostDelta=elapsed`。
  - **像素**（PIL 对真窗原图）：4:3 `A_puff_before`→`A_puff_t0` changed **212 px**, bbox `(459,310)-(476,327)`；16:9 changed **305 px**, bbox `(711,372)-(731,393)`（×1.2 映射一致）。Puff 的 `Puff` track 美术偏移约 (+88.6,+94.2) 与 bbox 位置相符（root(347,194)→像素区 ~459,310）。t0 是首帧（较小、alpha 可见），后续帧继续扩大/淡出（目检 `work/r7vis/r7va_final2_43_A_puff_t37_crop.png`、`…169_…`；`r7va_final2_43_A_puff_before_crop.png` 对照）。见 `work/r7vis/r7va_final2_*_crop.png`。
  - D 的 dirt/surprise 在独立探针里 `parts=1` 且 cursor 前进（与上面 R7-V1 同数据；证明非空绘）。

### 3.2 MOWER_CLOUD — PASS（R6-D1 新数据）

- `runs/r7vis_burn_{43,169}/run.log`：`PASS R6-D1 mower puff emits decoded mower_cloud particle … detail=name=mower_cloud visible=True drawn=9 pos=(0, 0)`（两窗）。
- 本席独立 B（Dying Z_01 row2，真实跑动 mower puff-kill）：`cloud=True drawn=2 center=(250.0037,250) stateX+110=250.0037 stateY=250 z=21 live=2`（4:3 与 16:9 同值）；节点名 `ParticleEffect_mower_cloud_*`，`State.Center` 即源 `(mPosX+110,mPosY)`、`ZIndex=row*10+1`，`DrawnItemCount>0`。源 `Zombie.cpp:8605` 的调用/坐标/层号与 ports `LevelRuntime.Mowers.cs:402-404` 一致。

### 3.3 mower Puff / DropHead(0)/DropArm(0)/DropHelm(0)/DropShield(0) — PASS（可见节点/粒子持续）

- 本席独立 B（真实 mower，Dying Z_01）：kill tick 后 `Puff OneShot node pos=(67.0037,194)=state-73,-56 z=22 parts=1` 与 `mower_cloud` 都出现；`HeadDropped` 原有的保留、`ArmDropped false→true`；新 LimbParticle 节点出现，5 tick 后 `valid=3 ages=[6,6,0]->[11,11,5] moved=True`（其中 1 个 age 0 是并行 mower-squash trigger 的 Drop*，不是遗漏；`newLimb=3, liveNew=2`）。源码顺序/guard 见 `src/Actors/ActorSimulation.cs:1087-1114`、`ActorInstance.cs:1199-1259`。
- 本席独立 C（alive Z_18 Digger 被真实 running mower 命中）：state `head=True arm=True helm=0/0 immediate=True`；先得到 2 个新 LimbParticle（Godot 因重名自动把新节点命名 `@Node2D@7/@8`——**不是丢节点**；按类型扫描才能看到）与 `ArmorDropParticle_helmet_Zombie_digger_hardhat`；5 tick 后 `limbs=2/2 ages=[0,0]->[5,5] manual=[False,False] moved=True armorValid=True armorAge=6`；`E` 直接 `ApplyMowDownPuffDropParts + SyncVisualFrame` 也立即产生 `LimbParticle_Zombie_outerarm_lower`、`LimbParticle_anim_head1` 与 helmet 粒子（`newLimb=2 newArmor=1`）。说明 R13 的 Drop* 路径**不是只改 flag**，head/arm/helmet 真粒子节点都在并在移除后由 host tick 继续推进。
- 目检：`work/r7vis/r7va_final2_43_C_digger_puff_t0.png`、`…C_digger_puff_t5.png`（以及 169 对应图）可见 Puff 云；`B_dying_puff_t0/t5` 亦见 Puff 与 4:3 B 的真实战场。

### 3.4 F-08（转场 tick 跑完整 UpdateBattle）与 N-02（Intro ESC 暂停不暂停音乐/RAIN）— PASS

- fresh `r7vis_159_43` / `r7vis_159_169`：`R159 STORMY410 SUMMARY pass=61 fail=0 seed=20261213 wide=False/True`，exit0。日志关键行（169，43 同）：
  - `PASS F-08 review6: StartLevel same tick runs full UpdateGame/waves/conveyor: BattleTick1, wcd 200->199 (start200), belt 200->199, cards0; stormy 400->399; no BGM detail=state=Flash1/399 wcd=199/200 cards=0 belt=199 bt=1 stopCount=2 lastMusic=crazy_dave`
  - `PASS BattleTick100 … wcd100 belt100 …`；`PASS F-03 BattleTick200 with WAVES LIVE … cards1 belt400 … trace=[rain@10,…,wave0@200,conveyor:LILY_PAD@200]`；`PASS BattleTick400 … next=Flash1/662 thunder=4 …`
  - `PASS N-02 Source Board::Pause 4687-4691: Intro ESC pause treePaused=true but music stays playing/not paused, RAIN loop voice keeps Playing, no PausedForGamePause flag, audio bypass held detail=paused=True treePaused=True track=crazy_dave music=True/False bypass=True rainPlaying=True anyPausedFlag=False timeline=2000`；随后 unpause `treePaused=False bypass=False music=True/False rainPlaying=True` 且未消耗 game tick。
- F-08 改动全局影响进入 Battle 的转场 tick：本席 fresh 29 探针矩阵的 10 关、R141Fog、R155、R153、R140、R132LT 等均 exit0/0 FAIL，无视觉回退（见 §4）。
- F-08 快照兼容：`R69DaveResumeProbe` 双窗 **207/207**、`R70WalletSyncProbe` 双窗 **83/83**（`r7vis_69_*`、`r7vis_70_*` run.log），无 resume 回归证据。

## 4. 本轮 fresh 真窗矩阵（全部 exit0、无 FAIL 行）

统一 runner：800x600 默认，1280x720 加 `-Wide`；`META exit=0 timedOut=False`。58 次全部见 `work/r7vis-runs/SUMMARY-ALL.txt`（58 行，均 exit0、0 条 FAIL 行）。

| Probe（tag 前缀 `r7vis_`） | 800x600 | 1280x720 -Wide |
|---|---:|---:|
| R159 4-10（F-08/N-02 + 雨/雷） | 61/0 | 61/0 |
| R141Fog | 67/0 | 67/0 |
| R151 SplitStar/Digger | 60/0 | 60/0 |
| R155 Pogo/Magnet | 29/0 | 29/0 |
| R153 Pumpkin | 51/0 | 51/0 |
| R147 Blover/Balloon | 87/0 | 87/0 |
| R144 Cactus | 41/0 | 41/0 |
| R156 BowlingLayer | 33 checks/0 | 33 checks/0 |
| R160 Yeti replay | 47/0 | 47/0 |
| R161 Rake | 33/0 | 33/0 |
| R162 OrdinaryRake | 14/0 | 14/0 |
| R163 RakeBobsled | 9/0 | 9/0 |
| R143 4-1 | 14/0 | 14/0 |
| R145 4-2 | 14/0 | 14/0 |
| R148 4-3 | 14/0 | 14/0 |
| R149 4-4 | 14/0 | 14/0 |
| R146 4-5 Vasebreaker | 54/0 | 54/0 |
| R152 4-6 | 14/0 | 14/0 |
| R154 4-7 | 14/0 | 14/0 |
| R157 4-8 | 14/0 | 14/0 |
| R158 4-9 | 13/0 | 13/0 |
| R113 `-Mode dave` | 18 checks/0 | 18 checks/0 |
| R129 PoolPreview（默认 seed 20261213） | 404/0 | 404/0 |
| R140 PoolConveyor | 12/0 | 12/0 |
| R132 LittleTrouble | 65/0 | 65/0 |
| R150 Taco E2E | 34/0 | 34/0 |
| R69 Dave resume | 207/207 | 207/207 |
| R70 WalletSync | 83/83 | 83/83 |
| PreviewRngR45 | PASS（93 previews） | PASS（93 previews） |

另：`r7vis_burn_43/169` R164 双窗 41/0；本席独立 `r7va_final2_43/169` 双窗 20 pass/1 fail（唯一 FAIL=R7-V1）。

## 5. 未验/限制（不计 PASS）

- 未运行原版 1.0.0.1051 exe/录屏；源侧是本地 PvZ-Portable `[S]`，没有新 `[O]` 反编译。16:9 专属部分无原版逐像素对照。
- 只 en、HD off、非全屏、800x600/1280x720；未 CN/zh-Hans、HD、1920x1080、全屏；未跑整关 20/30 波自然通关、奖励/存档 E2E、长期高倍速；未逐关重扫全部 W1–W3 旧探针（R122/R139/R131 等）。
- R129 只跑默认 seed 非 HD（404/0 双窗）；Round13 的 seed=424243 HD 泛化本席未重跑。
- Round13 文档自列的其它残项（Zamboni/Catapult MowDown 特殊分支、Newspaper DropShield 的 MADDENING 子相位、Digger aRenderOffset=7 压缩、Zombie_surprise 世界位非 follow-attached、R164 探针自身没有 Puff/cloud 截图）本席未另行把它们升为 PASS；其中 Puff/cloud 截图由本席独立探针补证。
- 本席只作视觉/坐标/宽屏结论，不代替机制/数据席与音频结论。

## 6. 证据索引（均可复现）

- 主仓基线/构建：`work/r7vis-main-build.log`、`work/r7vis-core.log`、`work/r7vis-coordinate.log`、`work/r7vis-levelid.log`。
- 官方 fresh R164：`runs/r7vis_burn_43/run.log`、`runs/r7vis_burn_169/run.log`（41/0，双窗）；其截图 `r7vis_burn_*_burned_*.png`。
- 官方 fresh 矩阵：`runs/r7vis_*/run.log`（58 个 tag：159/fog/151/155/153/147/144/156/160/161/162/163/143/145/148/149/146/152/154/157/158/dave/129/140/132lt/150/69/70/45 × `_43`/`_169`）；汇总 `work/r7vis-runs/SUMMARY-ALL.txt`。
- 独立 work-only 真窗探针：源码 `work/r7vis/repo/src/Dev/R7VisualAuditProbe.cs` + `.tscn`（**只在 work 副本**），runner `work/r7vis/r7vis-runner.ps1`；最终日志/图 `work/runs/r7va_final2_43/`、`work/runs/r7va_final2_169/`（各 `run.log` + `*.png`；`R7V A timing …` 表见 §2.2）；中间诊断 `work/runs/r7va_43b/`、`r7va_43c/` 等仅过程，不用作最终判定。
- 独立像素/裁切：`work/r7vis/r7vis_diff_final2.py`（212 px/305 px）、`work/r7vis/r7va_final2_43_A_puff_{before,t0,t37}_crop.png`、`work/r7vis/r7va_final2_169_A_puff_{before,t0,t37}_crop.png`。
- 源码：`[S]` `work/pvz_research/_src/PvZ-Portable/src/PvzpLib/Reanimator.cpp:316-321,427-469,908-929,1040-1073`；`.../src/Lawn/Zombie.cpp:8586-8616`；端口 `src/Presentation/Reanim/OneShotReanimEffect.cs:21-74`、`src/Presentation/Reanim/ReanimPlayer.cs:511-521,1829-1846`、`src/Presentation/Actors/Actor.cs:209-230,434-490,719-736`、`src/Presentation/Actors/PlantZombieActors.cs:1949-2019,3040-3109,3163-3223`、`src/Actors/ActorSimulation.cs:1087-1114`、`src/Actors/ActorInstance.cs:1199-1259`、`src/Level/LevelRuntime.Mowers.cs:386-415`、`src/Level/LevelRuntime.Advance.cs:160`、`src/Level/LevelScene.cs:5515-5535`。
- 相关文档：`docs/W4_REVIEW6_ONESHOT_MOWER_R166.md`、`docs/W4_REVIEW5_BURN_R165.md`、`docs/W4_RESUME_REGRESSION_R141.md`、`docs/W4_LEVEL410_R141.md` §8–10、`docs/SAVE_COMPATIBILITY.md` §9、`docs/W4_GOLDEN_RECORD_R141.md`、`docs/ROUND13_R129_SEEDED_MIX_R141.md`。
