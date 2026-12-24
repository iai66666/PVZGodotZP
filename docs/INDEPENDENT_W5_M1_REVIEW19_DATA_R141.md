# W5-M1 第十九轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：fresh `w5-review19-data`（第十九轮独立只读；未参与 R49–R82 制作，也未参与前十八轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review19`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`b70a23b`（docs-only：第 18 轮三份 REVIEW 文档）。开工 `git status --short` 为空；本席**未改 production/test、未 commit**；仓库内只新增本文件（运行后见到他席未跟踪的 `docs/INDEPENDENT_W5_M1_REVIEW19_VISUAL_R141.md`，不是本席产出）。
> 环境：Windows 真窗（非 headless）、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、en（R120 用 zh-CN）、800×600；R49 另跑 1280×720 `-Wide`。HD=false、非全屏、auto_collect=false。
> 已读：FIDELITY_GATES 全文；USER_BUG_LEDGER §1 不可变契约、§6 V0–V9；WORLD5_SCOPE §0–§2、§5；W5_M1_R49..R82 关键结论、R81/R82 正文；REVIEW18 三席全文。

## 0. 结论（先给 lead）

**PASS（数据 / 交互 / 预览席，第十九轮）— 0 个新 FAIL。**

HEAD `b70a23b` 相对 `a6b7153`（R82）只有 3 份第 18 轮 REVIEW docs（+342 行），**production/test 零改动**。本轮不引用前轮计分：在 HEAD 上 fresh 重跑 sln build、Core、双静态门禁、capability、validate-data、1-1 selftest、save golden 全绿；官方 `R49W5M1Probe` 800×600 与 1280×720-Wide 各 **117 pass / 0 fail**，`R80CoinRenderProbe` 800×600 **47 checks / 47 pass / 0 fail**；九条旧回归 fresh 全绿（R74/R105/R60/R92/R72/R66/R139/R120zh/Sun21）。50 关 parse/schema/cap 与 5-1 十波重算 `MISMATCH count=0`。未发现可定位的新数据 / 交互 / 预览缺陷。

| 项目 | 本轮 fresh 实测 | 判定 |
| --- | --- | --- |
| 基线门禁（b70a23b） | sln build exit0；Core **1935 passed / 0 failed / 0 skipped**；CoordinateGate PASS 202；LevelIdGate PASS 183；capability current；validate `levels=50 ... crossIssues=0`；1-1 selftest **239/0**；save golden **30/0** | PASS（§2） |
| 官方 `R49W5M1Probe` 800×600 / 1280×720-Wide | 各 **117 pass / 0 fail**；VALUES 91/0；R81 gap/AutoCollect/full-flight sweeps 仍 PASS | PASS（§4.1） |
| 官方 `R80CoinRenderProbe` 800×600 | exit0；**47 checks / 47 pass / 0 fail**；`gapSamples=1 preMoveSamples=24`；overlay `.800/.560` | PASS（§4.2） |
| 旧回归（fresh，800×600，R120 为 zh-CN） | R74 262/0；R105 51/0；R60 71/0；R92 19/0；R72 67/0；R66 48/0；R139 160/0；R120zh 50/0；Sun21 22/0 | 9 PASS（§4.3） |
| 50 关数据 / 5-1 波次 | parse 50 文件：schema 2×8 / 3×42、cap true41/false1/missing8；5-1 与 actors SHA256 与上轮同；十波重算 MISMATCH 0 | PASS（§3） |
| 本席新角度：10 seed 预览扫描 | 探针已写、scratch 构建 exit0；两次试跑未完成即按 lead 收束令叫停，**无 PASS，也无 FAIL** | **UNVERIFIED**（§5） |
| 旧 `R119MowerCoinsProbe`（扩试） | exit1，`TargetParameterCountException`，pass=10 fail=1（与 REVIEW18 同） | 既有探针自伤，非 W5-M1 新 FAIL，不计 PASS（§4.4） |

## 1. 变更边界与工作副本（只读）

- `git show --stat --oneline HEAD`（b70a23b）：`docs/INDEPENDENT_W5_M1_REVIEW18_{DATA,MECH,VISUAL}_R141.md` 三个文件 +342；`git diff --name-only a6b7153..HEAD` 也只列这 3 个 docs。**没有 src/ tests/ 改动**。
- 因此 HEAD 的 production/test 与第 18 轮三席 PASS 时审定的 `a6b7153` 字节相同；本轮仍以 fresh 实跑结果为准，不拿“无 diff”替代运行。
- 仓库外 scratch：`work/w5-review19-data/scratchproj`（自第 18 轮数据席 scratch 复制后在 HEAD 同步校验）。`verify-hashes.ps1` 对 `git ls-files src/* tests/*` 的 1051 个源/配置/资源文件逐个 SHA-256 比较：**compared=1051 mismatch=0 missing=0**；scratch 额外只有仓库外探针 `W5Review17DataProbe.*`（沿用，未改断言）与本轮新增 `W5Review19DataProbe.*`（§5）及 Godot 的 .uid/.godot 缓存。
- 本轮所有自写探针、日志、profile、runner 都在仓库外；主仓只新增本报告。

## 2. HEAD 上 fresh 基线门禁（本席自己跑）

目录 `D:/all/项目/DSH工作区/work/w5-review19-data/`，脚本 `run-baseline19.ps1`（隔离 APPDATA/LOCALAPPDATA/TMP/profile，en，auto_collect=false/HD=false）。

| 检查 | 本轮实测 | 证据（相对 work/w5-review19-data） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` | exit0；0 errors | `build.log`（末行“0 个错误”） |
| `dotnet test tests/PVZGodotZP.Core.Tests/... --no-build --nologo` | **1935 passed / 0 failed / 0 skipped** | `core.log:4` |
| `tools/fidelity/CoordinateGate.ps1` | PASS，202 files scanned | `coordinate-gate.log:1` |
| `tools/fidelity/LevelIdGate.ps1` | PASS，183 files scanned | `levelid-gate.log:1` |
| `CapabilityReport --check` | exit0；capability report is current | `capability-check.log:1` |
| `godot --headless --path . -- --validate-data` | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=9 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `validate-data.log:11` |
| `godot --headless -- ... --scene=res://src/Scenes/LevelScene.tscn --level=1-1 --selftest --mute` | exit0；`LEVEL SELFTEST done passes=239 failures=0` | `selftest-1-1.log:1379` |
| `tools/save_golden/run-save-golden.ps1 -GodotBin <mono console>` | exit0；**GOLDEN SAVE SUMMARY pass=30 fail=0**（KNOWN-REJECT 仅既有 2-5-whack-loot-r55） | `save-golden.log:32` |

## 3. 全 50 关数据与 5-1 复核（fresh）

- `parse-levels.ps1` → `level-parse.txt` / `parse-levels.out`：`TOTAL files=50 schema counts=2x8,3x42 cap true=41 false=1 missing=8`，与 REVIEW18 记录完全一致（50 个 JSON 均可解析，v3 42 关 + 旧 schema 8 关；cap false 仅 5-10，missing 为旧 8 关）。
- 5-1 关键字段：`schema=3 cap=True terrain=roof rows=5 playable=0..4 bg=background5.jpg/-220 slots=6`；chooser pool=33、required=6、含 `CABBAGE_PULT`、不含 `FLOWER_POT`；reward=`FLOWER_POT`；waves=10、flag=9、first=1800、replay=1800、music=`grazetheroof`。`level-parse.txt` 的 5-1 全量字段行与上轮同。
- 数据 hash 未变：`5-1.json SHA256=3E1D9977BEB6DA832104D85E83B5D6E80DE05F44C5A3448A6C5A8C0C12C048D8`；`actors.json SHA256=1827533A1A4243AB104DFA307866E60945953A2D3EAF0AA2ACFFD6FA528E87DC`（与 REVIEW18 同）。`parse-levels.out` 亦记录 `git diff data since R49: actors.json, LevelSceneMath.cs, StreetPreviewInterpreter.cs, StreetPreviewRules.cs`（即 R49..R82 数据/规则文件面，非本轮改动）。
- `wave-check.ps1` → `wave-check.out`：十波逐波 base/flag/plain/afterFlag/intro/forced 重算 **MISMATCH count=0**；`flagWaves=9`；`start=1800 replay=1800`。关键波：w5 base2 intro/forced `BUNGEE_ZOMBIE`；w9 base4 flag plain4 afterFlag5 intro `BUNGEE_ZOMBIE` forced `ZOMBIE+ZOMBIE+ZOMBIE+ZOMBIE+FLAG_ZOMBIE+BUNGEE_ZOMBIE` missing `CONEHEAD_ZOMBIE` afterMissing0；与 REVIEW18 同。
- 原版数据点再核（本轮新读源码）：`LawnApp.cpp GetAwardSeedForLevel(41)` → aArea=5,aSub=1 ⇒ aSeedsHasGot=(5-1)*8+1=**33** ⇒ SeedType 33 = `FLOWER_POT`，与 `5-1.reward.seeds=[FLOWER_POT]` 一致（不是按 id 分支，源公式）。
- 已知边界（不是本轮新 FAIL，未当作新验收）：5-1 `presentation.gameOverArt` 仍为 legacy `gameover_1_2.png`（实际 roof GameOver 走 terrain/`HouseGameOverArtFor(Roof)`；首轮已记）；5-2..5-10 仍 pending（scope M1 只开 5-1）。

## 4. 官方探针与旧回归（fresh，HEAD b70a23b）

### 4.1 `R49W5M1Probe` 双窗

- 800×600（tag `w5rev19data_r49_800`，`runs/w5rev19data_r49_800/run.log`）：exit0、`R49 SUMMARY ... pass=117 fail=0`（:1400）；`R49 VALUES ... pass=91 fail=0 potCount=25 ... bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`（:536）。
- 1280×720 `-Wide`（tag `w5rev19data_r49_1280`）：exit0、:1400 `pass=117 fail=0`；:536 VALUES 91/0 同；两窗 R78 SUN 末帧 `collectionDistancePre=8.1690 PlayerScale=.5 PlayerOpacity=.35`（:1384）、COIN 末帧 `collectionDistancePre=12.0200968 AppliedScale=.601004839 AppliedAlpha=.420703381`（:1391）逐值相同；wide rootShift=133.0、800 rootShift=0。
- R81 回归仍在：:1382 sky-sun full-flight sweep、:1392 gold coin sweep、:1394/:1397 手动 zero-tick Sun/coin、:1398/:1399 AutoCollect 首帧均 PASS；预览 RNG 位（:106 `postPreviewHash F5348FD0556E3620 nextSky=591`）、preview 预测战斗 SkySunCountdown（:254 `observed=590 expectedNextSky=591`）同前两窗。

### 4.2 `R80CoinRenderProbe` 800×600（R82 版本）

- exit0；`run.log:231` `R80 SUMMARY checks=47 pass=47 fail=0`；`:188` `COLLECT removedTicks=25 samples=4 gapSamples=1 preMoveSamples=24`；`:228` overlay `viewAppliedScale=0.800 expected=0.800 / viewAppliedAlpha=0.560 expected=0.560`。R82 后仍 47/0，gap 与 pre-move 两支都被实际走到，未减测。

### 4.3 旧回归 fresh（800×600，隔离 profile）

| 探针 | 实测摘要 | 证据（`D:/all/项目/DSH工作区/runs/.../run.log`） | exit |
| --- | --- | --- | ---: |
| `R74PunctZProbe --case=all` | **262 checks / 262 pass / 0 fail** | `w5rev19data_r74_800/run.log:2768` | 0 |
| `R105LimbCoordsProbe --case=all` | **51 checks / 0 failures** | `w5rev19data_r105_800/run.log:175` | 0 |
| `R60SunCardProbe` | **71 checks / 0 failures / 0 skipped**, windowed=True | `w5rev19data_r60_800/run.log:394` | 0 |
| `R92GraveCoinProbe` | **19 checks / 19 pass / 0 fail** | `w5rev19data_r92_800/run.log:371` | 0 |
| `R72CoinClickProbe` | **67 checks / 67 pass / 0 fail** | `w5rev19data_r72_800/run.log:928` | 0 |
| `R66CoinsProbe` | **48 checks / 48 pass / 0 fail** | `w5rev19data_r66_800/run.log:48798` | 0 |
| `R139HealthOverlayProbe` | **160 pass / 0 fail** | `w5rev19data_r139_800/run.log:873` | 0 |
| `R120ProgressZProbe`（zh-CN） | **50 pass / 0 fail**，locale=zh-Hans | `w5rev19data_r120zh_800/run.log:203` | 0 |
| `SunflowerR21LiveProbe`（文档参数 + SUNFLOWER 解锁 profile） | **22 checks / 0 failures** | `w5rev19data_sun21c_800/run.log:144` | 0 |
| `R80CoinRenderProbe` | **47/0**（§4.2） | `w5rev19data_r80_800/run.log:231` | 0 |

### 4.4 旧 `R119MowerCoinsProbe` 仍为既有 test-only 自伤（不是新 FAIL，也不计 PASS）

- `runs/w5rev19data_r119mower_800/run.log:195` `R119 FAIL probe exception ... TargetParameterCountException: Parameter count mismatch.`；`:203` `R119 SUMMARY pass=10 fail=1`；exit1（与 REVIEW18 相同）。
- 根因未变：`src/Dev/R119MowerCoinsProbe.cs:131` 以 `Invoke(rt, null)` 反射调用 `src/Level/LevelRuntime.Dave.cs:1153` 的 `DevSkipDaveToIdle(bool completeShovelTutorial = true)`（自 d47f292 就有 optional bool）。与 R81/R82/5-1 数据/预览无因果；本轮未改任何代码。

## 5. 本轮新角度（已写探针但未跑完 → UNVERIFIED，不写 PASS）

按 gate §0.6 换了新角度：**10 个不同 seed 的真实 5-1 Intro→Chooser→Battle 预览/RNG 扫描**，写在仓库外 `work/w5-review19-data/scratchproj/src/Dev/W5Review19DataProbe.cs`（+`.tscn`，仅 scratch；`scratch-build.log` / `scratch-build2.log` exit0 0 errors）。设计检查（每 seed）：
- 独立由 `StreetPreview.CandidateCounts` + capacity 10 重算每种 `min(c, max(1, c*10/total))`，必须等于 `plan.Count`、`Entries` 展开的 `ActorIds`、`PreviewHandles.Count`、`StreetSlots.Count`；Entries 恰 3 类，只有 `Z_01/Z_02/Z_21`，Bungee 恰 1；
- 槽位合法性/唯一性：普通 preview 在屋顶 5×5 网格、排除 (0,0)、`Row=-2`、X 在 `bx..bx+14`、非 row4 Y 在 `by..by+14`，**row4 只 X 抖动且 Y==by**；Bungee 固定 (0,0,950,50)、`BungeePhase=Cutscene`；状态 `IsPreview && !AiEnabled`；
- 预览后 `rng.Clone().NextRange(425,701)` 必须等于真实 `ConfirmChooser`→Battle 后 `rt.SkySunCountdown`（±1），Battle 25 盆/6 卡/`grazetheroof`；同一 seed 重开一次必须同 plan/槽位/后预览 RNG hash；10 seed 至少 8 个不同 hash；seed 20261213 必须复现前轮 count=9,total=19,next=591。

**实跑状态（诚实）**：首轮尝试（tag `w5rev19data_p800`）因本席探针自身顺序 bug（未先 Seek 到 Chooser 就 ConfirmChooser）在 guard 里空转；修正为“Intro→Chooser 再 Confirm”后重建 exit0，二次尝试（tag `w5rev19data_p800b`）在 lead 的“不再扩跑、立即落盘”指示时仍未产生 progress（无 `run.log`/`progress.txt`）。两次进程均已叫停并确认无残留 Godot。**因此此新角度本轮没有 PASS 结果，也没有从它得到任何 FAIL；记为 UNVERIFIED，不拿来抬高结论。** 探针只存在于仓库外 scratch，未进主仓。

## 6. 诚实边界 / 未证

- 本轮只裁 5-1 数据 / 交互 / 预览与 HEAD docs-only 变更；未跑 5-2..5-10、Boss/Bungee Blitz、自然完整 10 波通关/奖励结算、完整 50 关 golden（golden 是既有 30 条）。
- 旧回归只 fresh 跑 800×600（R120 为 zh-CN）；wide 仅 R49 与 scratch 构建；未跑 1920×1080 / HD 开 / 全屏 / 真实 120–240 FPS 整帧循环 / 人耳听感 / 录屏。
- 本轮**没有完成**新的独立 scratch 探针实跑（§5 UNVERIFIED）；“新方法”仅做到新探针设计+编译与候选差分/哈希校验，不能冒认新 PASS。
- R119MowerCoinsProbe 的 10/1 是既有旧探针 harness 债务（同 REVIEW18 §5.2a），不是本轮/W5-M1 新 FAIL，也不能算 PASS。
- 主仓证据仅本文件；跑到中途时见到他席未跟踪 `docs/INDEPENDENT_W5_M1_REVIEW19_VISUAL_R141.md`，不是本席产出，也未修改。

## 7. 证据索引

- 仓库内唯一新增：`docs/INDEPENDENT_W5_M1_REVIEW19_DATA_R141.md`（本文件）。
- 基线（`work/w5-review19-data/`）：`build.log`、`core.log:4`、`coordinate-gate.log:1`、`levelid-gate.log:1`、`capability-check.log:1`、`validate-data.log:11`、`selftest-1-1.log:1379`、`save-golden.log:32`、`parse-levels.out` + `level-parse.txt`、`wave-check.out`、`verify-hashes.ps1`（compared=1051 mismatch=0 missing=0）。
- 官方探针：`D:/all/项目/DSH工作区/runs/w5rev19data_r49_{800,1280}/run.log`（各 :1400 `117/0`；:536 VALUES 91/0；:1382,:1392,:1394,:1397,:1398,:1399 R81；:106 preview RNG；:254 sky-sun）；`.../w5rev19data_r80_800/run.log`（:188,:228,:231）。
- 旧回归：`.../runs/w5rev19data_{r74_800,r105_800,r60_800,r92_800,r72_800,r66_800,r139_800,r120zh_800,sun21c_800,r119mower_800}/run.log`（摘要行见 §4.3/4.4）。
- 新角度探针（未完成）：`work/w5-review19-data/scratchproj/src/Dev/W5Review19DataProbe.cs/.tscn`；`work/w5-review19-data/scratch-build.log` / `scratch-build2.log`（exit0）；失败尝试日志无完整 run.log（已叫停），不引用为证据。
- 环境/env 细节：`work/w5-review19-data/run-baseline19.ps1`、`run-probes19.ps1`、`run-extra19.ps1`、`run-sun21.ps1`、`run-scratch.ps1`；正式 runner 为 `work/r142-chooser-rerun.ps1`。

**最终判定（数据 / 交互 / 预览席，第十九轮）：PASS — 0 个新 FAIL。** HEAD b70a23b 为 docs-only（仅 REVIEW18 三文档），fresh 基线全绿、R49 双窗 117/0、R80 47/0、九条旧回归全绿、50 关数据与 5-1 十波重算无差异。受 lead 收束令未完成的新多 seed 预览探针记 UNVERIFIED；旧 R119 自伤（10/1）记既有债务，非 W5-M1 新 FAIL。
