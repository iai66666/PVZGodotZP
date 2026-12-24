# W5-M1 第二十四轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：fresh `w5-review24-data`（第二十四轮独立只读；未参与 R49–R86 制作，也未参与前 23 轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review24`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`4ee55a4fdc095b840bb99bd58e8b967f6ef37328`（4ee55a4）。开工 `git status --porcelain` 为空；收敛时另有他席未跟踪 `docs/INDEPENDENT_W5_M1_REVIEW24_MECH_R141.md`（非本席产物）。本席未改 production/test、未 commit，仓库内只新增本报告。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。下称 `work`=`D:\all\项目\DSH工作区\work`，`runs`=`D:\all\项目\DSH工作区\runs`。
> 已读：FIDELITY_GATES 全文（§0 铁律、G1–G7）；USER_BUG_LEDGER_W1_W3（§1 K01–K07、§6 V0–V9 全文，D/H/J 相关条）；WORLD5_SCOPE（§0–§2.4、§3.3 摘要）；W5_M1_R49..R86 全部轮次标题/修复摘要（R83–R86 全文）；前 23 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..23}_{DATA,MECH,VISUAL}_R141.md` 的结论/FAIL/复核项（DATA 全程、MECH/VISUAL 结论摘要、REVIEW23 DATA 全文）。

## 0. 结论（先给 lead）

**PASS（数据 / 交互 / 预览席，第二十四轮）— 0 个可复现的新 FAIL。**

- `git diff --name-status HEAD~1 HEAD` 只有 3 个文件，全部是第二十三轮三席报告（`docs/INDEPENDENT_W5_M1_REVIEW23_{DATA,MECH,VISUAL}_R141.md`，+404 行）：**production/test 相对 R86（38d3ce2）零改动**。本轮仍在本 HEAD 上 fresh 实跑，不引用前轮计分。
- 本轮 fresh 全绿：build exit0（0 errors / 149 warnings）；Core **1940 passed / 0 failed / 0 skipped**；CoordinateGate PASS **202** files、LevelIdGate PASS **183** files；capability `--check` current；validate-data `levels=50 ... crossIssues=0`；1-1 selftest **239/0**；save golden **30/0**（既有 KNOWN-REJECT `2-5-whack-loot-r55` 仍在，非新问题）。
- 官方 `R49W5M1Probe`（lead runner，fresh）800×600 与 1280×720 Wide 各 **126 pass / 0 fail**，VALUES **91/0**，battle digest 同为 `9C054AD5209480E2` len1068；R86 屋顶 Squash dust 两窗同值：`landStep=185 actorX=447 actorY=248 dustCount=1 center=(487,317) expected=(487,317) oldWrongY=328 dustZ=275`。
- 旧回归 fresh 全 exit0：标准 10 条（含 R80 47/0、R74 262/0、R105 51/0、R60 71/0、R92 19/0、R72 67/0、R66 48/0、R139 160/0、R120 zh-CN 50/0、Sunflower R21 live 22/0）＋ preview/data 扩展 7 条（R175 37/0、PreviewRng45 80/0、R129 405/0、R119 zh-CN 61/0、R131 103/0、R134 101/0、R159 61/0）。
- **本轮新角度（独立脚本，非引用作者/前轮）**：① 全 50 关元数据链独立审计 **BAD=0**（41 routable=1-1..5-1；5-2..5-9 缺 cap；5-10 cap=false）；② 全 49 个有预算的关卡、**876** 条波预算独立重算不变量 **MISMATCH=0**（88 个旗波）。详见 §2.4。
- 边界：只对已执行范围负责；5-2..5-10 仍 pending 不作已验；本轮未跑 HD/CN 5-1、音频/视觉矩阵，也未重跑 R21 数据探针（前轮 10/0 只是历史记录，不算本轮）与其它大批历史探针（见 §5）。

## 1. 改动边界与只读性

- `git show --stat --oneline HEAD`：`4ee55a4 docs(w5-m1): twenty-third review — all three PASS, 0 new FAIL after roof dust fix`，3 files changed、404 insertions(+)；`git diff --name-status HEAD~1 HEAD` 仅新增 `docs/INDEPENDENT_W5_M1_REVIEW23_DATA_R141.md`、`docs/INDEPENDENT_W5_M1_REVIEW23_MECH_R141.md`、`docs/INDEPENDENT_W5_M1_REVIEW23_VISUAL_R141.md`。
- 自写 scratch/探针/日志/隔离 profile 全在仓库外 `work\w5-review24-data-r141\` 与 `runs\w5rev24data_*`；主仓只新增本报告。
- `verify-hashes.out`：scratch 复制后构建前，对 `git ls-files -- src/* tests/*` 的 1051 个源/配置/资源逐个 SHA-256：**`compared=1051 mismatch=0 missing=0`**。
- 数据快照未变：`actors.json` SHA256 `F8E9CE6B1846AEA2248C6E9D269B15AAEC29A71104160F1EA1365719B57FB072`；`5-1.json` SHA256 `3E1D9977BEB6DA832104D85E83B5D6E80DE05F44C5A3448A6C5A8C0C12C048D8`（与第二十三轮相同）。

## 2. 本轮 fresh 实测

### 2.1 基线门禁（`work\w5-review24-data-r141\run-baseline24.ps1`，串行）

| 门禁 | 本轮实测 | 日志 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug` | exit0；0 errors / 149 warnings | [build.log](</D:/all/项目/DSH工作区/work/w5-review24-data-r141/build.log>) |
| Core tests | **1940 passed / 0 failed / 0 skipped**（17 s） | [core.log](</D:/all/项目/DSH工作区/work/w5-review24-data-r141/core.log>) |
| CoordinateGate | **PASS 202 files** | [coordinate-gate.log](</D:/all/项目/DSH工作区/work/w5-review24-data-r141/coordinate-gate.log>) |
| LevelIdGate | **PASS 183 files** | [levelid-gate.log](</D:/all/项目/DSH工作区/work/w5-review24-data-r141/levelid-gate.log>) |
| capability `--check` | `capability report is current` | [capability-check.log](</D:/all/项目/DSH工作区/work/w5-review24-data-r141/capability-check.log>) |
| validate-data | exit0；`LEVELS OK levels=50 plants=49 zombies=33 ... crossIssues=0` | [validate-data.log](</D:/all/项目/DSH工作区/work/w5-review24-data-r141/validate-data.log>) |
| 1-1 selftest | exit0；`LEVEL SELFTEST done passes=239 failures=0` | [selftest-1-1.log](</D:/all/项目/DSH工作区/work/w5-review24-data-r141/selftest-1-1.log>) |
| save golden | exit0；`GOLDEN SAVE SUMMARY pass=30 fail=0`；既有 `KNOWN-REJECT id=2-5-whack-loot-r55` 仍在 | [save-golden.log](</D:/all/项目/DSH工作区/work/w5-review24-data-r141/save-golden.log>) |

### 2.2 官方 R49W5M1Probe 双窗（fresh）

| 窗 | 结果 | digest | R86 屋顶 dust 实测行 | 日志 |
| --- | --- | --- | --- | --- |
| 800×600（`w5rev24data_r49_800`，含 build） | VALUES 91/0；**SUMMARY 126/0**；exit0 | `9C054AD5209480E2` len1068 | `landStep=185 actorX=447 actorY=248 dustFound=True dustCount=1 center=(487,317) expected=(487,317) oldWrongY=328 dustZ=275` | [run.log:1899](</D:/all/项目/DSH工作区/runs/w5rev24data_r49_800/run.log>)（DIGEST :257，VALUES :535，dust :1877） |
| 1280×720 Wide（`w5rev24data_r49_1280`，`-NoBuild`） | VALUES 91/0；**SUMMARY 126/0**；exit0 | 同上 | 与左列逐值相同（`wide=1`） | [run.log:1899](</D:/all/项目/DSH工作区/runs/w5rev24data_r49_1280/run.log>)（同 :257/:535/:1877） |

- R49 `VALUES` 两窗：`pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`。
- R49 的 126 条包含 R84/R85/R86 全链（固定列高度、FlowerPot 冻结、屋顶 Squash 落地尘粒偏移 69 等）；两窗同 digest 与逐值相同，非仅“同一摘要”。

### 2.3 5-1 数据 / 全 50 关解析（fresh 独立脚本）

- [level-parse.txt](</D:/all/项目/DSH工作区/work/w5-review24-data-r141/level-parse.txt>)：`TOTAL files=50`；schema `2x8,3x42`；cap `true=41 false=1 missing=8`；50 JSON 全解析。
- 5-1 行：`schema=3 index=41 area=5 cap=True terrain=roof rows=5 playable=0,1,2,3,4 mode=chooser pool=33 req=6 allowed=[ZOMBIE,CONEHEAD_ZOMBIE,BUNGEE_ZOMBIE] next=5-2 reward=[FLOWER_POT] waves=10 flag=9 first=1800 replay=1800 music=grazetheroof`；`pool contains FLOWER_POT=False CABBAGE_PULT=True`；`w5:intro=BUNGEE_ZOMBIE,forced=BUNGEE_ZOMBIE`；`w9:intro=BUNGEE_ZOMBIE,forced=ZOMBIE ZOMBIE ZOMBIE ZOMBIE FLAG_ZOMBIE BUNGEE_ZOMBIE`。
- 5-1 十波重算（[wave-check.out](</D:/all/项目/DSH工作区/work/w5-review24-data-r141/wave-check.out>)）：`MISMATCH count=0`；`flagWaves=9`；`start=1800 replay=1800`；最终波 `missing=CONEHEAD_ZOMBIE afterMissing=0 spend=0`（既有允许差表，不是新 FAIL）。

### 2.4 本轮新方法：独立全量一致性审计（不依赖作者 R49 / 前轮结论）

① **全 50 关元数据链**（[level-meta-check.out](</D:/all/项目/DSH工作区/work/w5-review24-data-r141/level-meta-check.out>)，脚本 `level-meta-check.ps1`）：逐文件核对文件名与 `index`/`area`、`nextLevel` 到 50 关的链、`capabilities.levelScene` 与路由边界、5-1 的 roof/chooser/33/6 与 5-2..5-10 的 terrain 属性。实测 **`files=50 routable=41 [1-1..5-1] pending5x=8 [5-2..5-9] BAD=0`**（5-10 cap=false 符合边界）。

② **全 49 个有 budget 的关卡（2-5 无 budget；共 876 条、88 条旗波）独立重算**（[wave-all.out](</D:/all/项目/DSH工作区/work/w5-review24-data-r141/wave-all.out>)，脚本 `wave-all.ps1`），对照 PvZ `Board.cpp:645-755` 的确定性规则逐条检查：`index==i`；`isFlag==flagWaves.Contains(i)`；`basePoints==floor(i/3)+1`；旗波 `plainNormals==min(base,8)`、`pointsAfterFlag==trunc(base*2.5f)-plain-1`（非旗 `plain=0, afterFlag=base`）；`pointsAfterMultiplier==pointsAfterFlag*pointMultiplier`；`introZombie` 仅在合法引入波（DIGGER/BALLOON 为 `i+1==7` 或末波；YETI 为半程；其他为半程或末波）且非空；`missingZombies` 仅在末波。实测 **`levelsWithBudgets=49 budgets=876 flagWaves=88 MISMATCH count=0`**。

**探针自纠（非产品 FAIL）**：`wave-all.ps1` 首跑有 34 条全在 w19 的 `afterFlag=9 exp=10`。根因是 PowerShell `[int]17.5` 采用银行家舍入得 18，而源码 `(int)(aZombiePoints * 2.5f)` 是截断 17；改用 `[math]::Truncate` 后 `MISMATCH count=0`。5-1 没有 w19（10 波），故前轮 5-1 脚本未暴露此 oracle 细节；不是数据缺陷。

## 3. 旧 golden / 旧回归（全 fresh、串行、隔离 profile；均 exit0）

### 3.1 标准 10 条（`run-oldreg24.ps1`；[oldreg-console.out](</D:/all/项目/DSH工作区/work/w5-review24-data-r141/oldreg-console.out>)）

| 探针 | 本轮摘要（日志 tag -> `runs/<tag>/run.log`） |
| --- | --- |
| R80CoinRenderProbe | `checks=47 pass=47 fail=0`（`w5rev24data_r80_800`） |
| R74PunctZProbe --case=all | `checks=262 pass=262 fail=0`（`…r74_800`） |
| R105LimbCoordsProbe --case=all | `checks=51 failures=0`（`…r105_800`） |
| R60SunCardProbe | `checks=71 failures=0 skipped=0 windowed=True`（`…r60_800`） |
| R92GraveCoinProbe | `checks=19 pass=19 fail=0`（`…r92_800`） |
| R72CoinClickProbe | `checks=67 pass=67 fail=0`（`…r72_800`） |
| R66CoinsProbe | `checks=48 pass=48 fail=0`（`…r66_800`） |
| R139HealthOverlayProbe（en） | `pass=160 fail=0 seed=20261213`（`…r139_800`） |
| R120ProgressZProbe（zh-CN） | `locale=zh-Hans level=3-1 ... pass=50 fail=0`（`…r120zh_800`） |
| SunflowerR21LiveProbe | `checks=22 failures=0`（`…sun21c_800`） |

### 3.2 preview/data 扩展 7 条（`run-extraprobes24.ps1`；[extraprobes-console.out](</D:/all/项目/DSH工作区/work/w5-review24-data-r141/extraprobes-console.out>)）

| 探针 | 本轮摘要（日志 tag） |
| --- | --- |
| R175EndToEndProbe | `pass=37 fail=0`（`w5rev24data_r175_800`；4-10→真 5-1） |
| PreviewRngR45Probe | `checks=80 failures=0`（`w5rev24data_previewrng45`） |
| R129PoolPreviewProbe | `pass=405 fail=0`（`w5rev24data_r129pool`） |
| R119PreviewHintProbe（zh-CN） | `pass=61 fail=0 locale=zh-Hans`（`w5rev24data_r119hint`） |
| R131HitFxLayerProbe | `pass=103 fail=0`（`w5rev24data_r131`） |
| R134ProjectileRowLayerProbe | `pass=101 fail=0`（`w5rev24data_r134`） |
| R159World4Level410Probe | `pass=61 fail=0`（`w5rev24data_r159_410`） |

以上 17 条全部 exit0（`oldreg-console.out` 尾 `OLDREG DONE exit=0`、`extraprobes-console.out` 尾 `EXTRAPROBES DONE exit=0`）。旧 golden 30/0 的完整输出见 §2.1；golden 的 `KNOWN-REJECT 2-5-whack-loot-r55` 是往轮已有项（探针拒绝该 legacy 录制的最后一个 hammer action），本轮未改期望、未当新 FAIL。

## 4. 前轮 FAIL 收敛核对 / 新 FAIL

- **本轮新 FAIL：0（已执行范围内）**。
- **REVIEW22-MECH-01 / REVIEW22-VIS-01（屋顶 Squash 落地 dust Y 应 69）**：R49 双窗 R86 断言两窗实测 `dustCount=1 center=(487,317)=(447+40,248+69)`，`oldWrongY=328` 被排除，`dustZ=275=RowBandZ.Dust(2)`；且本轮 R49 126/0 全链通过。该修复只在 `SquashComponent` 按 `Host.Terrain==Roof` 选数据 `roofLandParticleOffsetY=69`（非按关卡 id），数据/参数无回归；本席未见新反例。按此前闭链记录继续保持关闭。
- 更早轮次（R83 固定列/FlowerPot、R60 row0 层、R52 预览 RNG 等）由本轮 R49 的 126 链、R80/R74/R105/R60/R92/R72/R66/R139/R120/R21 与 7 条扩展旧回归 fresh 全绿覆盖，未发现数据/交互/预览回归。

## 5. 本轮新方法 / 诚实边界 / 未证

- **新方法**：相对第二十三轮（其独立数据探针只测 5-1 Squash dust，另仅重算 5-1 十波），本轮新增两套跨全量数据审计：全 50 关元数据/路由链（BAD=0）与全 49 关 876 条波预算不变量（MISMATCH=0），并在 HEAD 上 fresh 重跑基线、双窗 R49、17 条旧回归。
- **未跑/不算 PASS**：本轮按 lead 收敛令未重跑 `W5Review21DataProbe`（第二十三轮 10/0 仅作历史，不冒充本轮）；未跑 R102/R108/R113/R114/R119Mower/R127 等其余大批历史/宽屏矩阵；未跑 HD=true、全屏、5-1 zh-CN、真实听感/录屏；未逐帧截图作人眼/像素差分。5-2..5-10 pending 未验。
- **未执行的新设计**：为“5-1 真鼠标 chooser 交互（选 CABBAGE→在银行包上取消→3/6 未满选卡→真 Start→BattleCards=3）”在仓库外 scratch 写了 `W5Review24DataProbe.cs/.tscn` 并 `dotnet build` exit0（0 errors），但 **lead 收敛令后未运行：UNVERIFIED，不计 PASS，不计 FAIL**；它不在主仓。
- 已知边界（不是本轮新 FAIL、未当新增验收）：5-1 `presentation.gameOverArt` 仍为 legacy `gameover_1_2.png`（实际 roof GameOver 走 terrain 分支，前轮已有记录）；非屋顶旧关 row4 冻结兼容仍在。

## 6. 复现 / 证据索引

- 基线：`work\w5-review24-data-r141\{build.log,core.log,coordinate-gate.log,levelid-gate.log,capability-check.log,validate-data.log,selftest-1-1.log,save-golden.log,verify-hashes.out,baseline-console.out}`；脚本 `run-baseline24.ps1`。
- 官方 R49：`runs\w5rev24data_r49_800\run.log`（126/0；:257/:535/:1877/:1899）、`runs\w5rev24data_r49_1280\run.log`（同上）；命令示例：`pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5rev24data_r49_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800`，1280 用 `-Resolution 1280x720 -Wide -NoBuild`。
- 独立数据审计：`work\w5-review24-data-r141\{parse-levels.ps1,level-parse.txt,wave-check.ps1,wave-check.out,wave-all.ps1,wave-all.out,level-meta-check.ps1,level-meta-check.out}`。
- 旧回归：`work\w5-review24-data-r141\{run-oldreg24.ps1,oldreg-console.out,run-extra24.ps1,run-extraprobes24.ps1,extraprobes-console.out}`；各 `run.log` 在 `runs\w5rev24data_*`。
- 原版锚点：PvZ `Lawn\Board.cpp:600-797`（PickZombieWaves 点数/旗波/倍率/intro/missing），`Lawn\Plant.cpp:1569-1570`（Squash dust roof 69）、`Lawn\Board.cpp:8729-8732`（StageHasRoof）；项目 `src\Actors\SquashComponent.cs:313-315`、`src\Data\GameData\actors.json:2224`、`src\Data\Levels\5-1.json`。

**最终判定（第二十四轮数据 / 交互 / 预览席）：PASS — 0 个可复现新 FAIL。**
