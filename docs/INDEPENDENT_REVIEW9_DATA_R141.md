# W4 独立验证 #9 — 完整性 / 数据 / 交互 / 预览派（R141）

> 代理：`w4-review9-data`（fresh 第九轮、只读）。未改 production/test、未 commit；主仓唯一新增为本报告。
> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`。
> 受审快照：`D:/all/项目/PVZGodotZP`，HEAD=`621306394f1db27eef65ed2e1eb6ae8b87b82646`（`6213063`，Round19 attached Newspaper surprise）；`a62c8b3`=Round18。开工时 `git status --short` 为空。
> 时间：2026-12-24 05:16–05:35 +08:00。en、非全屏；默认 seed 20261213、HD off；800×600 与 1280×720 -Wide（visible 1066×600）双窗。
> 口径：`[S]`=本地 PvZ-Portable `work/pvz_research/_src/PvZ-Portable/src`；`[P]`=本席本轮全新 tag/隔离 profile 实跑或独立复算；`[W]`=只在 `work/r9data/repo` 的 HEAD 副本上新增的独立探针（不在主仓）。未运行 EN 1.0.0.1051 exe、未做新 `[O]`。
> 证据根：`D:/all/项目/DSH工作区`（下列 `work/…`、`runs/…` 相对此根；仓内路径相对 `D:/all/项目/PVZGodotZP`）。

## 0. 结论（先给 lead）

**本轮数据席范围未发现新的产品 FAIL。** HEAD 6213063 上，Round18/19 的原始坐标、attached follow、125 tick 寿命、MowDown 不显示 surprise、R131 oracle 修复均以 fresh 双窗与独立探针复核通过；golden/全量测试/数据/80 个预览进程也全部通过。

**整体仍不能签发布 PASS**：5-1..5-10 未迁移、4-10 自然全流程 E2E 未做、W4 新角色×全植物/全弹种互动矩阵未全量、W1–W3 全套旧探针未全跑、7 条既有 allowedZombies 差异仍在（详见 §6）。本节不是给整体背书。

关键 fresh 数：
- build exit0（0 errors / 108 既有 warnings）；Core **1864 passed / 0 failed / 0 skipped**；capability current；CoordinateGate PASS 189 files；LevelIdGate PASS 170 files。
- isolated `--validate-data` exit0：`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0`；isolated 1-1 selftest **239 pass / 0 fail**。
- save golden **pass=30 fail=0** exit0（46504 ms）；2-5 known-incompatible 仍 rejected；`tests/fixtures/saves` 自 `f8f3ec5` 至 HEAD 的 diff 为空（未为绿灯改 expected）。
- R164 BurnReview **56/0 ×2**；R131 HitFxLayer **103/0 ×2**；R159 4-10 **61/0 ×2**；R69 **207/0 ×2**；R70 **83/0 ×2**；R160 **47/0 ×2**；R161 **33/0 ×2**；R142ChooserStore **37/0 ×2**；R137StoreWide **61/0（wide）**；AudioRngR45 **33/0**；FoleyLiveProgressR50 **20/0**。
- R129：default **404/0 ×2**；HD+seed424243 **412/0 ×2**；本席新 seed **1357913579**（此前未用）**404/0 ×2**。
- 全 40 关预览 × 两窗：**80/80 exit0、80 PNG、39 街景（2-5 正确无街景）**；`PREVIEW_LINE_DIFF=0 ... BAD=0`；按 [S] 表独立复算两窗 `PREVIEW_43/169 issues=0`；全 50 关身份/路由/波数/160 波 W4 预算/chooser/奖励/39 个有街景关 capacity 全 0 diff。
- 独立 `[W]` natural-walk attached probe：**8/0 ×2**。破盾前自然行走 1500→1498.835；破盾节点精确在 raw `(X−11,Y)`；源 MADDENING gasp 使前 30 tick 自然位移=0、节点逐 tick 不漂；定向 State.X 移位后仍精确；elapsed124 存活 cursor=13.888、elapsed125 释放；跟随源 actor 被 QueueFree 后 effect 同日释放。

### 本轮换的方法（相对前八轮的增量）
- **不只看 R164 的手动改 X**：在 HEAD 的 work-only 副本新增 `R9DataAttachedProbe`，先让 Z_06 在 AiEnabled=true 下真实走 20 tick，再在自然位置破盾；确认端口也进入 Newspaper 的 MADDENING（component state=1）、自然停走，记录这一点与 source `Zombie.cpp:3961-3969` 一致，避免把“破盾后不动”误报成 follow 失败。
- **新 seed 1357913579** 跑 R129 池/全波预览，双窗都 404/0；HD+424243 回归 412/0；不是只复跑文档里的 seed。
- 用 `work/r9data-audit.mjs` 从 C++ 表/Board 公式重新对照**本轮 fresh 80 个预览日志**；与 `f8f3ec5..HEAD` 的 `tests/fixtures/saves`、levels、game data 做 manifest diff（空）。
- R131 不只看 103/0：读本轮日志确认 `nextOpaqueVisible=0`、`nextOpaqueReclassifiedByCoverage=1`、`targetExclusiveSig*` 与 NEGCTRL 仍在（详见 §2）。
- 所有探针新 tag `r9data_*`、每 tag 独立 APPDATA/LOCALAPPDATA/TEMP/profile；`-NoBuild` 用本席刚构建的同一 HEAD；不引用旧轮 PASS 行。

## 1. 本席 fresh 门禁

| 项 | 实测 | 日志（相对 `D:/all/项目/DSH工作区/work/`） |
| --- | --- | --- |
| build | exit0；0 errors / 108 warnings | `r9data-build.log` |
| Core 全量 | **1864 passed / 0 failed / 0 skipped**，17 s | `r9data-core.log` |
| capability | exit0；`capability report is current` | `r9data-capability.log` |
| CoordinateGate / LevelIdGate | exit0；189 files / 170 files PASS | `r9data-coordinate-gate.log`、`r9data-levelid-gate.log` |
| validate-data（隔离 env） | exit0；levels=50 … crossIssues=0 | `r9data-validate-data.log` |
| 1-1 selftest（隔离 APPDATA） | exit0；`passes=239 failures=0` | `r9data-selftest.log` |
| save golden | exit0；`pass=30 fail=0`；`SAVE_GOLDEN exit=0` | `r9data-save-golden.log`（stdout 仓内 `build/save-golden-run/stdout.log`） |

golden 额外核对：`git diff --exit-code f8f3ec5..HEAD -- tests/fixtures/saves` 返回 0（无输出）；`git diff --stat f8f3ec5..HEAD -- tests/fixtures/saves src/Data/Levels src/Data/GameData` 无输出。没有 expected/fixture 被改动。

## 2. Round18/19 的 fresh 复核（数据/事件/交互）

### 2.1 源码→实现映射
- [S] `Zombie.cpp:7564-7590`：Newspaper DropShield flags0，`StopEating()` / phase MADDENING / anim_gasp / DetachShield，flags 不含 DoesntLeaveBody+BypassShield 时 `PlayFoley(NEWSPAPER_RIP); AddAttachedReanim(-11,0,Zombie_surprise);`。
- [S] `Zombie.cpp:8366-8377`：`AddAttachedReanim` 用 `mX+thePosX,mY+thePosY` 创建；`:4386-4399` 每 tick `AttachmentUpdateAndMove(...,mPosX,mPosY)`；相对 raw mPos，非 sprite visual-root（Z_06 vroot=(15,−8)）。
- [S] `Zombie.cpp:8607-8616`：MowDown puff 分支 `DropShield(0)` 后同 call stack/tick `DieWithLoot()`→`DieNoLoot`→`AttachmentDie`→`ReanimationDie`；源 surprise 零可见帧。
- [S] `Zombie.cpp:1693-1709` 与 `:3961-3969`：Newspaper MADDENING 在 gasp loop>0 前不走路；端口 `NewspaperComponent` 计算 GaspTicks=ceil(13×100/8)=163 > surprise 125 tick 寿命。故“自然破盾后走动中跟随”在自然路径不可见；Round19 的可证内容是指向性 attach 关系与寿命。
- 端口 `src/Actors/ActorSimulation.cs:577-579,690-695,997-1000` 三个正常路径调用 `ReportNewspaperSurprise`；`:1125-1143` MowDown 仅保留 rip cue、不发 surprise；helper 用 `actor.X-11, actor.Y` 和 `Attached:true`。`src/Actors/ActorEvents.cs:72` trailing optional bool；`src/Presentation/Actors/Actor.cs:199-212,233-234,724,752-759` 在 SyncVisualFrame 同步；`src/Presentation/Reanim/OneShotReanimEffect.cs:26,73-108` Follow/SyncFollowNow/125-tick 结束。

### 2.2 fresh 官方探针（双窗）
- `R164 BURN SUMMARY ... pass=56 fail=0`（`runs/r9data_burn_43/run.log`、`…_169/run.log`）。关键 PASS 原文（两窗同值）：
  - `R8-V2 ... NO surprise event/node ... shieldAfter=0/0 ... rip 0->1 surpriseNodes 0->0`
  - `R8-M01/M02 normal shield break ... effect=(1489,350) expected=(1489,350) vrootWrong=(1504,342)`
  - `R19 attached normal shield-break ... attached=True moved 1500->1480 node=(1469,350) expected=(1469,350) perTick=True cursor=1.12 parts=1`
  - `R19 ... alive through elapsed 124 ... cursor124=13.888 ... alive125=False`
  - death drop / ShieldOnly：分别 node=(306,450)/expected(306,450)、node=(305,150)/expected(305,150)，`attached=True`；Digger dirt / direct surprise / Puff 的 ordinary OneShot 仍 `!IsFollowAttached`。
- `R131 SUMMARY ... pass=103 fail=0`（`runs/r9data_131_43/run.log`、`…_169/run.log`）。fresh 43 日志 `row4_pea_manual` 等：`nextOpaqueOverlap=30 nextOpaqueVisible=0 nextOpaqueHidden=30 ... nextOpaqueReclassifiedByCoverage=1`，`targetExclusiveSigVisible/Overlap=97/98`；负向控制仍存在。未见阈值删除，双窗检查数同为 103。

### 2.3 本席独立 work-only 真窗探针 [W]（更接近自然状态）
路径：`work/r9data/repo/src/Dev/R9DataAttachedProbe.cs`（`git archive HEAD` 副本，仅加该探针；日志 `runs/r9data_attach_43/run.log`、`runs/r9data_attach_169/run.log`），`R9DATA ATTACHED SUMMARY ... pass=8 fail=0` 两窗。

| 断言 | fresh 结果（43=169，除 visible 外同值） |
| --- | --- |
| 真实 Windows 窗 | display=Windows；visible 800×600 / 1066×600 |
| 破盾前自然行走（不改 State） | Z_06 x 1500→1498.835，moved=1.165，ai=True，alive=True，phase=Walking |
| 自然破盾瞬间 | absorbed=False；alive=True；shield=0；surprise nodes 0→1；attached=True；actor=(1498.835,350)，node=(1487.835,350)=actor.X−11,Y；rip 0→1 |
| 破盾后前 30 tick | port state=1（MADDENING）；自然 X 位移=0；每 tick 节点仍精确 `(actor.X−11,Y)`，无漂移 |
| 定向 raw-mPos 位移（**非自然**；用于覆盖 follow 链接） | AiEnabled=false 后 State.X 1498.835→1493.835；Step 后 node=(1482.835,350)=expected；`IsFollowAttached=True` |
| 寿命/帧位 | elapsed124 仍有效、cursor=13.888、位置匹配；elapsed125 已无效/释放 |
| 源消失清理 | 仅 `QueueFree()` 被 follow 的 actor 节点后 effect 也失效（created=True gone=True） |

透明说明：本席第一版 work-only 探针把“破盾后前 30 tick 必须继续自然移动”当期望，日志因此曾为 6 pass/1 fail；经查 [S] MADDENING 和非破盾前自然移动数据（端口 component state=1、moved=0）证明该断言是探针假设错误，改为验证 MADDENING 不动 + 同步不漂 + 定向位移跟随；修正后 8/0。**这不是产品 FAIL**，也不把定向位移写成自然行走证据。

## 3. golden / 测试
- 见 §1；hunt 无新失败。旧脚本不能 `-Seed` 的 `r7data-runner.ps1` 在第一版 suite 让 4 个 R129 seed/HD run 未落日志（NO_LOG, exit1）；改用 review8 记录的 `work/r5vis-runner.ps1` 重跑四个全部 exit0，结果见 §4，属本席 harness 参数错误不是产品失败。

## 4. 全 50 关数据 / 全 40 关预览独立复算 [P]
`work/r9data-audit.mjs 43/169` 两窗同（`work/r9data-audit-{43,169}.log` / `-console.log`）：
- `TABLE defs=33 allowed=33 waves=50 levels=50 plants=49 zombies=33`；`IDENTITY issues=0 schema={"v2":9,"v3":41,"other":0} caps={"true":40,"false":1,"none":9} routed=40 nextBad=0 rewardBad=0`；`WAVE_COUNT_DIFFS 0`。
- `W4_BUDGET_DIFFS 0 wavesChecked=160`；`W4_CHOOSER_DIFFS 0`；`STREET_CAPACITY issues=0`。
- 奖励链：4-1 PLANTERN→4-2 CACTUS→4-3 BLOVER→4-4 taco→4-5 SPLIT_PEA→4-6 STARFRUIT→4-7 PUMPKIN→4-8 MAGNET_SHROOM→4-9 note(seeds=[])→4-10 CABBAGE_PULT→5-1。
- special：1-5/1-10/2-10/3-5/3-10/4-10 conveyor、2-5 whack locked cap3、4-5 scary_potter locked cap1；4-5 pots `[15,20,25]`、disabled `[[0..5],[0..4],[0..3]]`、leaf `[0,2,3]`；4-10 pool 8 项权重 `LILY_PAD25,SEA_SHROOM10,MAGNET_SHROOM5,BLOVER5,CACTUS15,STARFRUIT25,SPLIT_PEA5,PUMPKIN10`，start=200/slotCap=10/initial=[]/first=200/replay=200 全对。
- `ALLOWED_DIFFS 7`（与前八轮逐字同，**不算通过**）：2-5 miss POLE_VAULTING/NEWSPAPER（Whack 专用表）；2-8/2-9/2-10 miss BACKUP_DANCER（Dancer 生成型）；5-8/5-9/5-10 miss IMP（未迁移）。

**预览 sweep**：`work/r9data-preview-run.ps1` 新 tag `r9data_prev_*`、40 关独立 profile、每窗 40 进程；`work/r9data-prev-43.out` / `-169.out` 各 40 行全 exit0/timedOut=False；`work/r9data-prev-compare.log`：`PREVIEW_LINE_DIFF=0 PRESENT=39 PNG=80 BAD=0 exit_ok=true`；`PREVIEW_43 issues=0 present=39` / `PREVIEW_169 issues=0 present=39`。count 与文档一致：1-10=15、2-10=17、3-5=14、3-10=16、4-10=18；2-5 无街景（正常）；80 PNG 均在各自 `runs/r9data_prev_*`。

R129 三配置 fresh（`work/r5vis-runner.ps1`, `work/r9data-r129-extra-summary.txt` + suite summary）：default 404/0 ×2；HD+seed424243 412/0 ×2；**新 seed 1357913579** 404/0 ×2。所有 tag exit0，visible 分别 800×600 / 1066×600。

## 5. fresh 其他探针/交互（数据相关）

| 探针 | 4:3 | 16:9 -Wide | 备注 |
| --- | ---: | ---: | --- |
| R164 BurnReview5 | 56/0 | 56/0 | Round18/19，§2 |
| R131 HitFxLayer | 103/0 | 103/0 | oracle 覆盖/阈值，§2 |
| R159 Stormy 4-10 | 61/0 | 61/0 | F-08/N-02/雨雷回归 |
| R69 DaveResume | 207/0 | 207/0 | 显式隔离 `--r69-out` |
| R70 WalletSync | 83/0 | 83/0 | 显式隔离 `--r70-out` |
| R160 Yeti replay | 47/0 | 47/0 | 4-10 replay/Yeti |
| R161 RAKE | 33/0 | 33/0 | HD 动画回归 |
| R142 ChooserStore | 37/0 | 37/0 | 选卡/商店交互 |
| R137 StoreWide | — | 61/0 | mode=wide，16:9 only |
| AudioRngR45 | 33/0 | — | `--mute`，Cue/RNG 状态 |
| FoleyLiveProgressR50 | 20/0 | — | `--mute`，非真听 |
| 独立 R9DataAttached | 8/0 | 8/0 | §2.3，仅 work 副本 |

- 这些是 fresh 状态/事件/坐标级结果：R164 还覆盖 burning/headless/balloon、mower READY/gate、Zamboni/Catapult 立即爆炸、newspaper rip/shield clear；R142 覆盖 chooser/store 交互，R137 覆盖宽屏商店。
- 没有把 R160/R161/R159/R69/R70 等写成“全互动矩阵”；它们只证明各探针当轮断言。

## 6. 未证 / 仍不能算 PASS（本轮结束状态，不可省略）
1. **5-1..5-10 未迁移**（只路由 40 关）；4-10 从第 0 波自然打到 20/30 波→FINAL_SEED_PACKET→CABBAGE_PULT→Award→5-1 的完整 UI E2E 未由本席做；R159/R160 是专项窗口/fixture。
2. **W4 新角色×全部旧植物/弹种/冰/催眠/土豆雷/南瓜/香蒲/地刺的完整互动矩阵未全量跑**；本席只跑上表探针与其自带子集，不能把“数据席无新 FAIL”写成互动矩阵通过。
3. **W1–W3 全旧探针未全跑**（R122、R139/R140/R141Fog/R141Audio、R151/R153/R155/R156/R158/R160…；除上表已列者）；不能引用旧轮绿作本轮证据。
4. **环境边界**：en、非全屏、HD off（仅 R129 HD+424243 特例）、800×600 与 1280×720；未跑 1920×1080、zh-Hans、全屏、高倍速长期；预览 sweep 只 default seed（外加 R129 10 关的 seed 测试）。
5. **音频只 CueLog/播放器状态**：runner 全部 `--mute`，未波形/人耳验证。
6. **未运行原版 EN exe/录像**；`[S]` 为本地 PvZ-Portable GOTY，不等同 1.0.0.1051 实机录制；无新 `[O]`。
7. **既有 allowedZombies 7 条差异**（§4）仍在；不算通过，也未冒充本轮新回归。
8. **既有自列残项未重新判 PASS**：Digger `aRenderOffset=7` 压缩；normal-death 停声时序细节；Newspaper DropShield 的 MADDENING/anim_gasp/StopEating 子相位（同 tick DieWithLoot，作者说明，未单独进入）；R7-03 DolphinRider DropArm 按类型 guard（当前不可达 info）；`Zombie_catapult_pole_damage.png` 仅本地 assets_local、未入库；Z_23 CATAPULT dataOnly（非新）。
9. **Round19 follow 的边界**：自然 live 破盾后源/端口进入 MADDENING gasp，实测前 30 tick（且 163>125 tick 寿命）自然不动；本轮只能以定向 State.X 位移验证 follow 链接，R164 真实窗口也用手动移动 fixture；不把“自然走动中持续跟随”写成已观察。此点与源码不构成 FAIL，但后续报告不要过度声称。
10. golden 只做全量 manifest 顺序 30/0，未重测单 case 顺序耦合。

## 7. 证据索引
- 门禁：`work/r9data-{build,core,capability,coordinate-gate,levelid-gate,validate-data,selftest}.log`、`work/r9data-save-golden.log`；仓内 `build/save-golden-run/stdout.log`。
- 探针：`work/r9data-suite.ps1`、`work/r9data-suite.out`、`work/r9data-suite-summary.txt`、`work/r9data-r129-extra.ps1/summary.txt`；日志 `runs/r9data_{burn,131,r129_def,r129_new,h129,159,r69,r70,audiorng45,foley50,r160,r161,r142}_*/run.log`、`runs/r9data_r137store_169/run.log`；R69/R70 隔离产物 `work/r9data-r69-{43,169}-isolated`、`work/r9data-r70-{43,169}-isolated`。
- 独立探针：`work/r9data/repo/src/Dev/R9DataAttachedProbe.cs/.tscn`（work-only，git archive HEAD；不属于主仓）、`work/r9data/r9-runner.ps1`、日志 `runs/r9data_attach_{43,169}/run.log`、build `work/r9data-copy-build{,2}.log`。
- 数据/预览：`work/r9data-audit.mjs`、`work/r9data-audit-{43,169}.log`/`-console.log`、`work/r9data-preview-run.ps1`、`work/r9data-prev-{43,169}.out`、`work/r9data-prev-summary-*.txt`、`work/r9data-prev-compare.mjs/.log`；80 个 `runs/r9data_prev_*`（run.log+PNG）。
- [S]：`PvZ-Portable/src/Lawn/Zombie.cpp:1693-1709,3961-3969,4386-4399,7564-7590,8366-8377,8607-8616`；`PvzpLib/Attachment.cpp`（ReanimationDie/AttachmentDie，见既有文档，本席未新取行号）；`Lawn/Board.cpp`、`Lawn/Challenge.h`、`Lawn/Challenge.cpp`、`Lawn/CutScene.cpp`（数据复算）。
- 端口：`src/Actors/ActorSimulation.cs:577-579,690-695,997-1000,1125-1143`、`src/Actors/ActorEvents.cs:72`、`src/Presentation/Actors/Actor.cs:199-212,233-234,724,752-759`、`src/Presentation/Reanim/OneShotReanimEffect.cs:26,73-108`、`src/Actors/NightZombieComponents.cs:81-175`。
- 已读输入：`docs/FIDELITY_GATES.md` §0/§2/§4/§7 全文、`docs/USER_BUG_LEDGER_W1_W3.md` 全 440 行、前八轮 DATA 报告及 review8 MECHANISM/VISUAL、`W4_REVIEW8_NEWSPAPER_SURPRISE_R168.md`、`W4_ROUND19_ATTACHED_SURPRISE_R169.md`、`ROUND18_R131_HITFX_ORACLE_R141.md`、`W4_REVIEW7_ONESHOT_MOWER_R167.md`、`W4_RESUME_REGRESSION_R141.md`、`W4_GOLDEN_RECORD_R141.md`。

## 8. 给 lead 的最小行动单
1. 数据席本轮可记为 **无新 FAIL**；Round18/19 的三条数据/交互修项 fresh 关闭（R164 56/0×2、R131 103/0×2、独立自然探针 8/0×2），golden/数据/80 预览/回归均 fresh 通过。
2. 保持 §6 未证清单：不要把这轮绿色写成整体发布 PASS；若继续收敛优先处理 5-1..5-10 迁移、4-10 自然 E2E、W4 全互动矩阵与旧探针全量。
3. 无新修复请求。若后续有人引用 R19 “自然移动跟随”，请同时引用本报告 §2.3/§6.9 的 MADDENING 边界，避免把定向 fixture 写成自然路径。
