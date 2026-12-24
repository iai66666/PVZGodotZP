# W5-M1 第十八轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：fresh `w5-review18-data`（第十八轮独立只读；未参与 R49–R82 制作，也未参与前十七轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review18`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`a6b7153bb1b1ee00bc0d852abd37584657348481`（a6b7153，R82 test-only oracle 对齐）。开工 `git status --short` 为空；本席**未改 production/test、未 commit**；仓库内只新增本文件。
> 环境：Windows 真窗（非 headless）、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、en（R120 为 zh-CN）、800×600；双窗仅用于 R49/R80/独立探针（1280×720 `-Wide`，可见 1066×600，rootX=133）；HD=false、非全屏、auto_collect=false（AutoCollect 专项临时打开）。
> 已读 / 复核：FIDELITY_GATES 全文；USER_BUG_LEDGER §1 不可变契约、§6 V0–V9；WORLD5_SCOPE §0–§2.1、§3；W5_M1_R49..R82 各轮报告头/结论与 R79/R81/R82 关键正文；REVIEW17 DATA 全文、REVIEW17 MECH/VISUAL 关键段、REVIEW18 MECH 报告；R82 git diff 全文。
> 工作区：`D:\all\项目\DSH工作区\work\w5-review18-data\`（复制上轮 scratch 到本轮目录并把 `src`/`tests` 逐文件同步到 a6b7153；scratch 仅额外含 `W5Review17DataProbe.cs/.tscn`）。所有新日志、scratch 都在仓库外。

## 0. 结论（先给 lead）

**PASS（数据 / 交互 / 预览席，第十八轮）— 未发现由 R82 / R81 / 5-1 引入的新 FAIL。REVIEW17-MECH-01 已关闭。**

R82 只改 `src/Dev/R80CoinRenderProbe.cs`（test-only oracle/fixture）与 docs，**production 零行改动**（`git show --stat a6b7153`：`docs/W5_M1_R81.md` +2、新 `docs/W5_M1_R82.md` +39、`src/Dev/R80CoinRenderProbe.cs` +23/−8）。本席 fresh 实跑 R82 版本 R80CoinRenderProbe 800×600：**47 checks / 47 pass / 0 fail（exit0）**，日志 `COLLECT removedTicks=25 samples=4 gapSamples=1 preMoveSamples=24`，overlay 合成 token `viewAppliedScale=0.800 / viewAppliedAlpha=0.560` 与 expected 相同——gap 与 pre-move 两支都被实际走过，断言数仍是 47，未减测。R49 双窗各 **117/0**；本席独立数据探针（上一轮 `W5Review17DataProbe`，在 a6b7153 上 fresh 重跑）800 与 1280-Wide **各 52 pass / 0 fail**。

| 项目 | 本轮 fresh 实测 | 判定 |
| --- | --- | --- |
| 基线门禁（a6b7153） | sln build exit0；Core **1935 passed / 0 failed / 0 skipped**；validate `levels=50 ... crossIssues=0`；1-1 selftest **239/0**；save golden **30/0**；CoordinateGate PASS 202 files / LevelIdGate PASS 183 files；capability current | PASS |
| 作者 `R49W5M1Probe` 800×600 / 1280×720-Wide | 各 **117 pass / 0 fail**；VALUES 91/0；digest 均 `9C054AD5209480E2` len1068；R81 gap/AutoCollect/full-sweep 全 PASS | PASS |
| **R82 `R80CoinRenderProbe` 800×600** | exit0；**47 checks / 47 pass / 0 fail**；`gapSamples=1 preMoveSamples=24`；overlay `.800/.560` | **PASS（REVIEW17-MECH-01 关闭）** |
| R80CoinRenderProbe 1280-Wide（本席额外尝试） | exit1；47 checks / 18 pass / **29 fail**，**全部是像素 bbox 绝对坐标断言**（探针无 wide 分支，仅 800 设计） | **不计 PASS、不计 W5-M1 新 FAIL**（§1.3） |
| 本席独立 `W5Review17DataProbe` 800 / 1280-Wide | 各 exit0，**52 pass / 0 fail**（A1–A5、B1–B6、D0–D3、E0–E3、F1–F9） | PASS |
| 5-1 数据 / 波次 | 50 关 parse：schema 2×8 / 3×42、cap true41/false1/missing8；5-1 与 actors SHA256 与 REVIEW17 同；波次重算 MISMATCH 0 | PASS |
| 旧回归（fresh，800×600） | R74 262/0、R105 51/0、R60 71/0、R92 19/0、R72 67/67、R66 48/0、R139 160/0、R120zh 50/0、`SunflowerR21LiveProbe`（带文档参数+种子 profile）22/0 | 9 PASS（§5） |
| `R119MowerCoinsProbe`（上轮未跑，本席扩试） | exit1，pass=10 fail=1：`TargetParameterCountException`（`R119MowerCoinsProbe.cs:131` 的 `Invoke(rt, null)` 对已带 optional bool 参数的 `DevSkipDaveToIdle`） | **既有旧探针自伤（d47f292 起），非本轮/W5-M1 回归，不计 PASS**（§5.2） |

**判定边界**：本席只裁 5-1 数据 / 交互 / 预览与 R82（及 R81）相关改动；未发现新 production 缺陷。旧探针既有债务 `R119MowerCoinsProbe` 非 W5-M1 触及面，已列明，发布定论请 lead 结合 MECH/VISUAL 两席。

## 1. R82 test-only 修复复验（REVIEW17-MECH-01 关闭）

### 1.1 范围（只读 git）

- `git show --stat a6b7153`：仅 `docs/W5_M1_R81.md`、`docs/W5_M1_R82.md`、`src/Dev/R80CoinRenderProbe.cs`（+23/−8），无 `src/Actors|Level|Presentation|Core|UI|Data` 改动。
- 当前 `src/Dev/R80CoinRenderProbe.cs` SHA-256=`798140C896DC602AD825D160262DC2C5674988B92B991318B20932469F8681C6`（与 REVIEW18 MECH 同）。
- `R80CoinRenderProbe.cs` 的 oracle 改动：Collected 可见帧按 `HasCollectionDistance` 分支；true 才用 `clamp(CollectionDistance*.05,.5,1)` / `clamp(*.035,.35,1)`，false（gap）期望 `max(.01,c.Scale)` + alpha `.35`；失败日志增 `hasDistance/oldScale`，Check 数仍 47。`ProbeToken(collected:true)` 现在同时写 `CollectionDistance` 与 `HasCollectionDistance: collected`，合成 token 表示「已跑首次 collected Update」的 post-update 态，得到 `.8/.56`。
- 这与 R81 `CoinSprite.Apply:85-92` 的 `hasDistance = coin.Collected && coin.HasCollectionDistance` 一致（gap 用 `coin.Scale`/alpha .35，有距离才走 pre-move 公式）。R82 未降低门槛：本席本轮 fresh 仍看到 gapSamples=1 与 preMoveSamples=24 同时非零。

### 1.2 R80 800×600 fresh（本席实跑）

- 命令：`pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5rev18data_r80_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R80CoinRenderProbe.tscn -TimeoutSec 300 -NoBuild`。
- 结果：`D:\all\项目\DSH工作区\runs\w5rev18data_r80_800\run.log:231` `R80 SUMMARY checks=47 pass=47 fail=0`；`:188` `COLLECT removedTicks=25 samples=4 gapSamples=1 preMoveSamples=24`；`:228` `OVERLAY collected Apply(dist=16): viewAppliedScale=0.800 expected=0.800 | viewAppliedAlpha=0.560 expected=0.560`。META exit=0。
- 结论：R81 后 45/2 的两条 gap/夹具 oracle 失配现已消失，R80 回到 47/0；REVIEW17-MECH-01 关闭（数据/预览侧）。

### 1.3 本席额外的 R80 1280-Wide 尝试（不计 PASS / 不计新 FAIL）

- `runs\w5rev18data_r80_1280\run.log:231` `R80 SUMMARY checks=47 pass=18 fail=29`（exit1）。29 条全部是「pixel bbox center/size ... measured/expected」类像素坐标断言（`R80 CHECK-FAIL` 列表：silver/gold airborne & landed 像素 bbox、collected flight sample 1–4 像素中心、overlay bbox 等）。
- 该探针没有 wide 处理：`R80CoinRenderProbe.cs` 中 `wide|1280|Wide` 检索仅命中 1 处（`:95 GetViewport().GetTexture()`），无 root-shift/1280 分支；R82 §4 也写明「探针原跑法 real 800×600 固定窗口，本轮只重跑800（不扩wide）」。全部旧轮与 REVIEW17 也只跑 R80 800，**1280-wide 从来不是该探针的支持配置**。
- 因此本席**不把这次宽窗 29 条像素 fail 记作 W5-M1 新 FAIL，也不记作 PASS**；它是探针的 800 专用限制（同 R80 无 wide oracle）。R80 800 与双窗 R49/独立属性探针证明 production 在 wide 行为正常。

## 2. a6b7153 上的 fresh 基线（本席自己跑）

工作目录 `D:\all\项目\DSH工作区\work\w5-review18-data\`；脚本 `run-baseline18.ps1`（隔离 APPDATA/LOCALAPPDATA/TMP/profile，en 设置 cfg auto_collect=false/HD=false）。

| 检查 | 实测 | 证据（相对 w5-review18-data） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` | exit0；成功生成 | `build.log:2` |
| `dotnet test tests\PVZGodotZP.Core.Tests\... --no-build --nologo` | **1935 passed / 0 failed / 0 skipped** | `core.log:4` |
| `tools\fidelity\CoordinateGate.ps1` | PASS，202 files scanned | `coordinate-gate.log:1` |
| `tools\fidelity\LevelIdGate.ps1` | PASS，183 files scanned | `levelid-gate.log:1` |
| `CapabilityReport --check` | exit0，capability report is current | `capability-check.log:1` |
| `godot --headless --path . -- --validate-data` | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=9 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `validate-data.log:11` |
| `godot --headless -- ... --scene=res://src/Scenes/LevelScene.tscn --level=1-1 --selftest --mute` | exit0；`LEVEL SELFTEST done passes=239 failures=0` | `selftest-1-1.log:1379` |
| `tools\save_golden\run-save-golden.ps1` | exit0；**GOLDEN SAVE SUMMARY pass=30 fail=0**（KNOWN-REJECT 仅既有 2-5-whack-loot-r55） | `save-golden.log:32` |

## 3. 本席独立数据探针（同一轮对 a6b7153 fresh 重跑，双窗各 52/0）

探针沿用上一轮数据席的 scratch（`scratchproj\src\Dev\W5Review17DataProbe.cs/.tscn`，非 production），本轮在复制目录中把 `src`/`tests` 同步到 a6b7153 后重新构建（`scratch-build.log` exit0，0 errors / 147 warnings）并 fresh 运行新 tag：

- 800×600：`work\runs\w5rev18data_p800\run.log:785` `R17D SUMMARY tag=w5rev18data_p800 wide=0 pass=52 fail=0`，exit0。
- 1280×720-Wide：`work\runs\w5rev18data_p1280\run.log:785` `R17D SUMMARY tag=w5rev18data_p1280 wide=1 pass=52 fail=0`，exit0。

覆盖（全部 PASS，详见日志逐条 R17D PASS）：A1–A4 真实 Intro→Chooser（5-1 pool33/req6）→6 选卡→Battle（25 pots、6 cards、target (45,30)/(39,558)、rootShift 800=0/wide=133）；A5 fresh Battle snapshot 往返且 `tests/fixtures/saves` 32 个 JSON 无 `CollectionDistance/HasCollectionDistance` 字段；B1/B2 5 个 Sun 值 × 3 个币种完整飞行逐 tick pre-move 距离→scale/alpha；B3/B4 手动点击 zero-tick gap 帧保留旧 mScale + alpha .35（Has=false）；B5/B6 AutoCollect 首帧同；F1–F9 手动 CollectSunAt、银/金/钻、AutoCollect ON sun/coin、produced sun 旧 .4/.2 scale、FROM_PRESENT age80、LAWNMOWER_COIN、AutoCollectMoneyAfterLevelAward、自然天空阳光生成帧；D0–D3 旧 golden `1-1-reward-landed-r85` 真实 pending-resume 与再捕获；E0–E3 旧 `1-1-card-actions-r14` 被篡改 A=999 的 fail-closed/legacy 回退→重新 capture。

因为 R82 相对 R81（9c01b59）只改 test-only 探针 + docs，production 字节等价；本席在 a6b7153 上重新走了一遍上述独立路径，结果与 REVIEW17 DATA 的 52/0 逐字一致。

## 4. 5-1 数据 / 交互 / 预览（fresh）

- **50 关 parse**（`parse-levels.ps1` → `level-parse.txt/.out`，原样重跑）：`TOTAL files=50 schema counts=2x8,3x42 cap true=41 false=1 missing=8`（与 REVIEW17 相同）。
- **5-1 字段/hash**：`5-1.json SHA256=3E1D9977BEB6DA832104D85E83B5D6E80DE05F44C5A3448A6C5A8C0C12C048D8`、`actors.json SHA256=1827533A1A4243AB104DFA307866E60945953A2D3EAF0AA2ACFFD6FA528E87DC`（与 REVIEW17 完全同）。5-1 pool 含 CABBAGE_PULT、不含 FLOWER_POT；R82 diff 无 `src/Data` 文件。
- **波次独立重算**（`wave-check.ps1` → `wave-check.out`）：`MISMATCH count=0`、`flagWaves=9`、`start=1800 replay=1800`；w5/w9 intro=BUNGEE_ZOMBIE；w9 forced=4×ZOMBIE+FLAG_ZOMBIE+BUNGEE_ZOMBIE、missing=CONEHEAD_ZOMBIE。
- **真实交互/预览**：独立探针 A1–A4（§3）双窗证明 5-1 真实 Intro→chooser pool33/req6→6 选卡→Battle pots25/6 cards；R49 VALUES 91/0 含 potCount=25、bungeeWaves=[5,9]、sky=2、releasedDrops=1、awardSeed=FLOWER_POT、savedLevel=42、hasFlowerPot=True。
- 未发现 5-1 数据/交互/预览的新 FAIL。

## 5. 旧回归 fresh（800×600，隔离 profile，HEAD a6b7153）

### 5.1 本轮实跑结果（除特别注明均有本轮新 tag run.log）

| 探针 | 实测摘要 | 证据（DSH工作区\runs\...） | exit |
| --- | --- | --- | ---: |
| R74PunctZProbe `--case=all` | **262 checks / 262 pass / 0 fail** | `w5rev18data_r74_800\run.log:2768` | 0 |
| R105LimbCoordsProbe `--case=all` | **51 checks / 0 fail** | `w5rev18data_r105_800\run.log:175` | 0 |
| R60SunCardProbe | **71 checks / 0 fail / 0 skipped**, windowed=True | `w5rev18data_r60_800\run.log:394` | 0 |
| R92GraveCoinProbe | **19 checks / 19 pass / 0 fail** | `w5rev18data_r92_800\run.log:371` | 0 |
| R72CoinClickProbe | **67 checks / 67 pass / 0 fail** | `w5rev18data_r72_800\run.log:928` | 0 |
| R66CoinsProbe | **48 checks / 48 pass / 0 fail** | `w5rev18data_r66_800\run.log:48798` | 0 |
| R139HealthOverlayProbe | **160 pass / 0 fail**（上轮未取得） | `w5rev18data_r139_800\run.log:873` | 0 |
| R120ProgressZProbe（zh-CN） | **50 pass / 0 fail**（上轮未取得） | `w5rev18data_r120zh_800\run.log:203` | 0 |
| SunflowerR21LiveProbe（带文档参数 + SUNFLOWER 解锁 profile） | **22 checks / 0 fail** | `w5rev18data_sun21c_800\run.log:144` | 0 |
| R80CoinRenderProbe（见 §1.2） | **47/0** | `w5rev18data_r80_800\run.log:231` | 0 |

### 5.2 两条“看起来红”的旧探针，均不是 W5-M1 新 FAIL

**a) `R119MowerCoinsProbe`（上轮未跑；本席扩试 → exit1，既有 test-only 自伤）**
- `runs\w5rev18data_r119mower_800\run.log:195` `R119 FAIL probe exception detail=System.Reflection.TargetParameterCountException: Parameter count mismatch.`；`:203` `R119 SUMMARY pass=10 fail=1`。堆栈到 `R119MowerCoinsProbe.cs:131`。
- 根因（只读）：该探针用 `typeof(LevelRuntime).GetMethod("DevSkipDaveToIdle", Flags)?.Invoke(rt, null)` 反射调用；但 `LevelRuntime.Dave.cs:1153` 的 `public void DevSkipDaveToIdle(bool completeShovelTutorial = true)` 早在 **d47f292（r68-r70，2026-12-17）** 就带有 optional bool 参数，`Invoke(rt,null)` 参数个数不匹配（同文件 R122ApproxFollowupProbe.cs:152 已改为 `new object[]{true}`）。R119MowerCoinsProbe 最后一次改动 46e5648（r132）；R49..R82 未改该探针也未改该签名。
- 结论：**既有旧探针 harness 债务，与 R81/R82/5-1 数据/预览无因果关系，不是本轮新引入的 W5-M1 FAIL，也不能记作 PASS**。同模式反射旧探针还有 `R132KeyRewardProbe.cs:190`、`R141TacoRewardProbe.cs:215`（本轮未跑）。是否另开 test-only 清理单请 lead 决定。

**b) `SunflowerR21LiveProbe`（第一次跑红是调用参数/存档前置不满足，非产品 bug）**
- 用 runner 默认参数直接跑：`w5rev18data_sun21_800` / `_sun21b_800` 红（1-2 空 profile 仅 PEASHOOTER，无 SUNFLOWER 槽→后续 nullref）。
- 按探针文件头文档加 `--level=1-2 --start-phase=battle --seed=20261215 --r21-live=numeric --r21-out=...` 并在隔离 appdata 的 `profiles\bootstrap.json` 预置 `Unlocks:[SUNFLOWER], Level:2` 后 fresh 跑：exit0，**22 checks / 0 fail**（`w5rev18data_sun21c_800\run.log:144`）。这两次红仅是本席调用方式（缺 profile 解锁），不记 FAIL。

**c) 未在本轮 fresh 重跑**：REVIEW17 DATA 已跑的 R175EndToEndProbe、PreviewRngR45Probe、R129PoolPreviewProbe、R119PreviewHintProbe、R159World4Level410Probe、R131HitFxLayerProbe、R134ProjectileRowLayerProbe（当时 production 同为 9c01b59、7 条全绿）。按 lead 收束指示本轮未再跑，**不记作本轮 PASS**；R82 后 production 无改动。

## 6. 诚实边界 / 未证

- 本轮只裁 5-1 数据/交互/预览与 R82（含 R81）相关回归；未跑 5-2..5-10、Boss/Bungee Blitz、完整 10 波通关/奖励结算、完整 50 关 golden（只跑 save golden 30/0）。
- 旧回归只在 800×600 fresh（R120 为 zh-CN）；wide 只跑了 R49、R80（额外，探针不支持）、独立数据探针。未做 1920×1080 / HD / 全屏 / 120–240 FPS 真实整帧循环 / 人耳听感。
- R80 的 wide 结果（18/29）是探针 800 专用限制，不当作 PASS 也不当作新 FAIL；没有 R80 wide 的旧对照基线。
- 没有改 production/test、没有做 mutation/回滚对照（同轮 MECH 席已做旧 oracle 45/2 A/B）；scratch 只读副本位于仓库外；主仓只新增本文件。

## 7. 证据索引

- 仓库内唯一新增：`docs\INDEPENDENT_W5_M1_REVIEW18_DATA_R141.md`（本文件）。
- 基线（`work\w5-review18-data\`）：`build.log`、`core.log`、`coordinate-gate.log`、`levelid-gate.log`、`capability-check.log`、`validate-data.log:11`、`selftest-1-1.log:1379`、`save-golden.log:32`、`parse-levels.out`、`level-parse.txt`、`wave-check.out`、`scratch-build.log`。
- 官方探针：`D:\all\项目\DSH工作区\runs\w5rev18data_r49_{800,1280}\run.log`（各 117/0 `:1400`；VALUES `:536`；digest `:257/:537`；R81 sweeps `:1382,:1392`；gap `:1394-1399`）；`runs\w5rev18data_r80_800\run.log`（47/47/0 `:231`；gap/preMove `:188`；overlay `:228`）；`runs\w5rev18data_r80_1280\run.log:231`（18/29，探针不支持 wide）。
- 独立探针：`work\runs\w5rev18data_p800\run.log:785`、`work\runs\w5rev18data_p1280\run.log:785`（各 `R17D SUMMARY ... pass=52 fail=0`）；源码（仓库外）`work\w5-review18-data\scratchproj\src\Dev\W5Review17DataProbe.cs/.tscn`；runner `work\w5-review18-data\run-scratch.ps1`。
- 旧回归日志：`runs\w5rev18data_{r74_800,r105_800,r60_800,r92_800,r72_800,r66_800,r139_800,r120zh_800,sun21c_800,r119mower_800}\run.log`（摘要见 §5.1/5.2 行号）。
- 源码（HEAD a6b7153）：`src\Dev\R80CoinRenderProbe.cs:388-403,448-450`；`src\Presentation\Actors\CoinSprite.cs:85-92`；`src\Presentation\Actors\SunSprite.cs:63-67`；`src\Level\LevelRuntime.Dave.cs:1153`；`src\Dev\R119MowerCoinsProbe.cs:131`。

**最终判定（数据 / 交互 / 预览席，第十八轮）：PASS — 未发现 R82/R81/5-1 引入的新 FAIL。** R82 test-only oracle 对齐在 a6b7153 上 fresh 成立（R80 800 47/0、gapSamples=1 preMoveSamples=24、overlay .800/.560），REVIEW17-MECH-01 关闭；fresh 基线全绿；R49 双窗 117/0；独立数据探针双窗 52/0；5-1 数据 hash/波次/真实 chooser→Battle 未变；已跑旧回归 9 条全绿（含上轮缺的 R139 160/0、R120zh 50/0）。另报告两条既有旧探针/调用层事项：R119MowerCoinsProbe 自伤（d47f292 起，非 W5-M1 回归，不计 PASS）；R80 wide 为 800 专用限制（不计 PASS/新 FAIL）。