# W5-M1 第十七轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：fresh `w5-review17-data`（第十七轮独立只读；未参与 R49–R81 制作，也未参与前十六轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review17`。
> 项目：`D:\all\项目\PVZGodotZP`；最终 HEAD=`9c01b595ac3a6467598b870f7e1d182988c86c86`（9c01b59，R81 HasCollectionDistance 首帧修复）。开工 `git status --short` 为空；本席未改 production/test、未 commit；仓库内只新增本文件。
> 环境：Windows 真窗（非 headless）、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、en（R119 为 zh-CN）、800×600 与 1280×720 `-Wide`（可见 1066×600，rootX=133）、HD=false、非全屏、auto_collect=false（AutoCollect 专项临时打开）。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。已读 / 复核：FIDELITY_GATES 全文、USER_BUG_LEDGER §1/§6（J08/J16 相关）、WORLD5_SCOPE §2.1/§3、W5_M1_R81 全文、REVIEW16 三席结论与 DATA/VISUAL 关键段、R81 git diff 全文。
> runner：作者 `work\r142-chooser-rerun.ps1`（同前）；独立探针 runner 在仓库外 `work\w5-review17-data\run-scratch.ps1` / `run-oldreg.ps1`。所有新增日志、scratch 均在仓库外。

## 0. 结论（先给 lead）

**PASS（数据 / 交互 / 预览席，第十七轮）— 未发现新 FAIL。** R81 的 `HasCollectionDistance` 首帧修复在本席独立双窗探针上成立：5 个 Sun 值 × 3 个币种的 zero-tick 点击帧、AutoCollect 生成帧都恢复为“保留收集前 mScale + alpha .35”，下一 tick 才写 Has=true 并按 pre-move 公式；并首次实测了 R81 自述“同根未单独断言”的 produced sun / FROM_PRESENT / LAWNMOWER_COIN / AutoCollectMoneyAfterLevelAward / 自然天空阳光 5 条路径，双窗全 PASS（§2）。

| 项目 | 本轮 fresh 实测 | 判定 |
| --- | --- | --- |
| 基线与门禁（9c01b59） | sln build exit0（0 err）；Core **1935 passed / 0 failed**；validate `levels=50 ... crossIssues=0`；1-1 selftest **239/0**；save golden **30/0**；CoordinateGate PASS 202 / LevelIdGate PASS 183；capability current | PASS |
| 作者 `R49W5M1Probe` 800 / 1280-Wide | 各 **117 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len=1068 两窗同；新增 R81 sweeps + 4 条 gap 检查全部 PASS | PASS |
| **本席独立 `W5Review17DataProbe`** 800 / 1280-Wide | 各 exit0，**52 pass / 0 fail**（A1–A5、B1×5、B2×3、B3×5、B4×3、B5/B6、D0–D3、E0–E3、F1×5、F2×3、F3×4、F4×2、F5×3、F6–F9） | PASS |
| 快照 / 旧 golden（独立 A5 + D/E） | fresh Battle snapshot 1042 字节可往返；`tests/fixtures/saves` **32 个 JSON 0 命中** `CollectionDistance`/`HasCollectionDistance`；旧 golden pending-resume D0–D3、E0–E3（含 A=999 fail-closed fallback）全 PASS；save golden 30/0 | PASS |
| 5-1 数据 / 交互 / 预览 | 50 关 parse：schema 2×8 / 3×42、cap true41/false1/missing8；5-1 与 actors SHA256 与 REVIEW16 同；波次重算 MISMATCH0；真实 chooser→Battle：pool33 req6、pots25、6 卡、target 两窗固定、rootShift 0/133 | PASS |
| 旧回归（fresh，800×600） | 取得结果的 7 条全部 exit0、fail=0（§4）；r139 / r92 / r120zh 因 lead 指示立即收束未取得结果，**不记作 PASS** | 7 PASS / 3 未跑 |

**判定边界**：本席只裁 5-1 数据 / 交互 / 预览与 R81 相关改动；release 最终判定仍由 lead 汇合 MECH/VISUAL 两席。未见新 FAIL，不因 3 条未跑旧回归而把已跑项改判。

## 1. 9c01b59 上的 fresh 基线（本席自己跑）

工作目录：`D:\all\项目\DSH工作区\work\w5-review17-data\`。

| 检查 | 实测 | 证据 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` | exit0；0 errors | `build.log` |
| `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo` | **1935 passed / 0 failed / 0 skipped** | `core.log` |
| Godot `--headless --validate-data`（隔离 APPDATA） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=9 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `validate-data.log` |
| `tools\fidelity\CoordinateGate.ps1` / `LevelIdGate.ps1` | `COORDINATE GATE PASS ... (202 files scanned)` / `LEVEL-ID GATE PASS ... (183 files scanned)` | `coordinate-gate.log`、`levelid-gate.log` |
| `dotnet run --project tools/capabilities/CapabilityReport.csproj -- --check` | exit0，`capability report is current` | `capability-check.log` |
| `--scene=res://src/Scenes/LevelScene.tscn --level=1-1 --selftest --mute` | exit0，`LEVEL SELFTEST done passes=239 failures=0` | `selftest-1-1.log` |
| `tools\save_golden\run-save-golden.ps1` | exit0，**GOLDEN SAVE SUMMARY pass=30 fail=0**；KNOWN-REJECT 仅既有 `2-5-whack-loot-r55` | `save-golden.log` |

## 2. R81 修复复验（数据 / 呈现口径）

### 2.1 代码口径（HEAD 9c01b59，只读逐行核对）

- `src\Actors\SunCoin.cs:153-157`：`SunToken` 结尾 `CollectionDistance=0f` 后新增 optional `bool HasCollectionDistance=false`；`src\Level\LevelRuntime.Coins.cs:45-50` 对 `CoinToken` 同构。两字段只在 runtime record，旧 JSON 不受影响。
- `src\Level\LevelRuntime.Update.cs:194-200`：collected sun 的 pre-move `distance` 与 `HasCollectionDistance=true` 在同一个 `with` 中写入；`LevelRuntime.Coins.cs:695-698` 对 money 同样。其它入口（`CollectSunAt` Battle.cs:732、`BeginCoinCollection` Coins.cs:527、AutoCollect SettingsR109）只置 `Collected=true`，不写 Has —— 与源 `Coin::Collect()` 只置 `mIsBeingCollected` 一致。
- `src\Presentation\Actors\SunSprite.cs:63-72`：`hasDistance = sun.Collected && sun.HasCollectionDistance`；has=false 的 collected gap 帧 scale=`max(.01, sun.Scale)`（旧 mScale），alpha=`clamp(0*.035,.35,1)=.35`；只有 has=true 才用 `CollectedScaleForValue(value, CollectionDistance)` 与 pre-move alpha。非 collected 路径未变。
- `src\Presentation\Actors\CoinSprite.cs:85-96`：同构；has=false 时 AppliedScale=`max(.01, coin.Scale)`（旧 mScale），AppliedAlpha=`.35`；has=true 才 `clamp(CollectionDistance*.05,.5,1)` / `clamp(*.035,.35,1)`。`Position=visualPosition−coin.XY`、R78 宽屏 displayPosition、R79 pre-move 公式均保留。
- 源依据：PvZ `Lawn\Coin.cpp:58` `mCollectionDistance=0` 初始化、`:1047-1054` `Coin::Collect()` 仅置收集标志（不写 mScale/mCollectionDistance）、`:670-689` 首次 `UpdateCollected` 才写 pre-move mCollectionDistance、`:717-729` 才由此更新 mScale、`:775-780` GetColor 用 distance 给 alpha（gap 帧 cd=0→.35）。因此 R81 的“gap 帧保留旧 mScale + alpha .35、下一 tick 才用公式”方向正确。
- 快照持久化：`LevelRuntime.Midlevel.cs:46-103` 只存 `Sun/PlantsPlaced/.../Actions` 等，不序列化 SunToken/CoinToken；旧 golden 走 action replay，不会因 record 尾字段改变（§2.4 实测）。

### 2.2 作者 R49 双窗（fresh，不是转述）

- 800×600：exit0，`R49 SUMMARY ... pass=117 fail=0`（`runs\w5rev17data_r49_800\run.log:1400`）；1280×720 `-Wide`：exit0，`pass=117 fail=0`（`...\w5rev17data_r49_1280\run.log:1400`）。
- 两窗 VALUES 91/0（`:536`）：potCount=25、bungeeWaves=[5,9]、sky=2、releasedDrops=1、awardSeed=FLOWER_POT、savedLevel=42、hasFlowerPot=True。digest battle `9C054AD5209480E2` len=1068（`:257,:537`）。
- R81 新 sweeps：`:1382` `samples=79 sweepOk=True lastPre=8.1690`；`:1392` `samples=71 sweepOk=True lastPre=12.0200968`；`:1384` SUN `PlayerScale=.5000 PlayerOpacity=.3500`（wide viewX=−80.246）；`:1391` Gold `AppliedScale=.601004839 AppliedAlpha=.420703381`（wide parentOffsetX=−133）。
- R81 4 条 gap 检查 `:1394-1399` 全 PASS：manual Sun / manual coin zero-tick：`tick 1831/1832→同 tick, Has=false, gapScale=1.0000 gapAlpha=.3500 afterHas=true`；AutoCollect Sun/Gold 首帧 `firstScale=1.0000 firstAlpha=.3500 afterHas=true`。

### 2.3 本席独立 `W5Review17DataProbe`（仓库外 scratch；双窗各 52/0）

探针：`work\w5-review17-data\scratchproj\src\Dev\W5Review17DataProbe.cs` / `.tscn`（从 REVIEW16 scratch 复制基座后把 `src`/`tests` 同步到 HEAD 9c01b59，再改写并新增 R17 检查；无生产/测试改动）。日志：`work\runs\w5rev17data_p800\run.log:785` `R17D SUMMARY ... pass=52 fail=0`；`...p1280\run.log:785` 同 52/0（wide=1）。两窗逐值相同。

**A1–A5 / B1–B6（回归 + 旧问题复核）**：真实 Intro→Chooser（pool33/req6）→6 选卡→Battle（25 pots、6 cards、SunCollectTarget=(45,30)、CoinCollectTarget=(39,558)、rootShift 800=0/wide=133）。B1 5 个 Sun 值、B2 3 个币种全飞行逐 tick：`CollectionDistance==上一 token 位置到 target 的 pre-move 距离`、scale/alpha==pre-move 公式、最后可见 pre>post、到账==value；B3×5/B4×3：点击零 tick 帧不再缩半（10→.357143、15→.5、25→1、50→2、123→4.92；银/金/钻=1，alpha 均 .35）；B5/B6 AutoCollect 首帧=1/.35。**REVIEW16 的 10 个 gap FAIL 现全部 PASS。**

**F1–F9（R17 新增独立覆盖；总数 21 条）**：

| 检查 | 双窗实测（800 与 wide 同值） | 判定 |
| --- | --- | --- |
| F1 ×5：手动 CollectSunAt→真实 Sync（0 tick）→Step | gap：`Has=false, cd=0, gapScale=S(value)=.357143/.5/1/2/4.92, gapAlpha=.35, rt.Sun 未变`；首 Step：`Has=true`、scale 与 pre-move 公式一致（首步 .357143/.5/1/2/4.92），之后 76~79 tick 每 tick Has=true 且公式成立；到账 == value（如 25：Sun 323→348；lastPre 8.34544） | PASS |
| F2 ×3：Silver/Gold/Diamond 手动点击后零 tick + 全飞行 | gap：AppliedScale=1（旧 standing）、AppliedAlpha=.35、`Has=false, cd=0`、未到账；首 Step：Has=true 且 scale=1=pre-move 公式；全飞行 72 样本每 tick Has=true、公式成立、无 credit；到账 1/5/100；lastPre 12.020097 / 12.020097 / 12.077774 | PASS |
| F3 ×4：AutoCollect ON `SpawnSun` value 15/25/50/123 | gapScale=tokenScale=.5/1/2/4.92、gapAlpha=.35、Has=false；下一 Step Has=true、nextScale=.5/1/2/4.92、cd=617.1912；90 tick drain | PASS |
| F4 ×2：AutoCollect ON **produced sun** value25/15（startScale .4） | gapScale=旧 mScale **.4**（value25）/** .2**（value15），gapAlpha=.35、Has=false；下一 Step Has=true，scale=1.0/.5（pre-move 公式），cd=385.3894；80 tick drain。**非 1.0 也非 .5×S 地板** | PASS |
| F5 ×3：AutoCollect ON Silver/Gold/Diamond | gap AppliedScale=1、Alpha=.35、Has=false；下一 Step Has=true、formula、cd=523.6/523.6/522.9197；78 tick drain | PASS |
| F6：FROM_PRESENT Silver，真实 Step 到 age 80 由 UpdateCoins 触发 Collect | 同 Step gap：AppliedScale=1=tokenScale、Alpha=.35、`Has=false, cd=0`；下一 Step Has=true；71 tick drain（stepsToCollect=80） | PASS |
| F7：LAWNMOWER_COIN Gold（AddCoin 内 Collect） | gap AppliedScale=1、Alpha=.35、Has=false、未到账；下一 Step Has=true、formula；71 tick drain，CoinsCollected 324→329 | PASS |
| F8：`AutoCollectMoneyAfterLevelAward` 真实反射调用 | count=1；同 tick gap AppliedScale=1、Alpha=.35、Has=false、未到账；下一 Step Has=true；71 tick drain，CoinsCollected 329→334 | PASS |
| F9：**自然天空阳光**（AutoCollect ON，真实 UpdateSuns 末尾 Add；设 `_skySunCountdown=1` 后真实 Step） | 首 Sync gapScale=1=tokenScale=S(25)、Alpha=.35、`Has=false, cd=0`；下一 Step Has=true、nextScale=1、cd=255.7655；72 tick drain（覆盖 R81 自述 A1 未跑的 natural spawn 路径） | PASS |

**关于“新方法”**：R49 的 4 条 gap 检查只覆盖 Sun25/Gold 的 SpawnSun/SpawnCoinForTest；本席用全新探针把 **全部 5 个 Sun 值、3 个币种** 的 zero-tick 帧都按“旧 standing scale 是否保持 + alpha .35 + Has 状态 + 下一 tick 公式 + 到账”逐项断言，并额外实测 R81 报告明确写成 read-only 的 produced sun / FROM_PRESENT / LAWNMOWER_COIN / LevelAward / 自然天空阳光 5 条同根路径（F4/F6/F7/F8/F9）——这是本轮相对 REVIEW16 的新角度，全部 PASS。

### 2.4 快照 / 旧 golden / 旧 fixture（独立 A5、D/E + save golden）

- **A5**：`rt.TryCaptureMidlevelSnapshot` fresh Battle 成功，`SerializeMidlevelSnapshot` 长度 **1042**；`tests/fixtures/saves/**/*.json` 共 **32** 个文件，`CollectionDistance` 命中 **0**、`HasCollectionDistance` 命中 **0**（本席自己遍历；见 `w5rev17data_p800\run.log` A5 行）。R81 只新增 runtime record 尾字段，未污染任何旧快照/旧 golden。
- **D0–D3**：旧 `1-1-reward-landed-r85` 解析（PlantsFirstTickOrder=false、tick 7163、Battle）→真实 LevelScene pending-resume（prompt 打开、树暂停、tick/BattleTick/Sun/Plants 精确）→ContinueFromResumePrompt + 2 步真实 Step → SaveCurrentLevelResume 重捕获（JSON 无 PlantsFirstTickOrder、仍 legacy）→再次真实恢复成功。全 PASS。
- **E0–E3**：旧 `1-1-card-actions-r14` 最后 plant action A=999 →真实 LevelScene 回放被拒→fail-closed（prompt=false、slot 清空、Intro/tick0）→fallback runtime PlantsFirstTickOrder=true/bridge legacy=false→寻路到 Battle 重新 capture（JSON 含 `"PlantsFirstTickOrder":true`）。全 PASS。
- **save golden 30/0**（§1）；R49 digest 两窗与 REVIEW16 同 `9C054AD5209480E2` len=1068。旧 fixture/snapshot 无新增字段命中。

## 3. 5-1 数据 / 交互 / 预览（fresh）

- **50 关 parse**（`parse-levels.ps1`→`level-parse.txt`）：`TOTAL files=50 schema counts=2x8,3x42 cap true=41 false=1 missing=8`（与 REVIEW16 相同）。
- **5-1 字段/hash 未变**：5-1 `schema=3 index=41 area=5 cap=True terrain=roof rows=5 playable=0,1,2,3,4 mode=chooser pool=33 req=6 allowed=[ZOMBIE,CONEHEAD_ZOMBIE,BUNGEE_ZOMBIE] next=5-2 reward=[FLOWER_POT] waves=10 flag=9 first=1800 replay=1800 music=grazetheroof`；pool 含 CABBAGE_PULT、不含 FLOWER_POT；intro dave first-1201、presentation background5/seedBankSlots6。SHA256：`5-1.json=3E1D9977BEB6DA832104D85E83B5D6E80DE05F44C5A3448A6C5A8C0C12C048D8`、`actors.json=1827533A1A4243AB104DFA307866E60945953A2D3EAF0AA2ACFFD6FA528E87DC`（与 REVIEW16 完全同）。`git diff --name-only f38ca99..HEAD -- src/Data` 为空（R81 未改数据）。
- **波次独立重算**（`wave-check.out`）：`MISMATCH count=0`、`flagWaves=9`、`start=1800 replay=1800`；w5/w9 intro=BUNGEE_ZOMBIE，w9 forced=4×ZOMBIE+FLAG_ZOMBIE+BUNGEE_ZOMBIE，missing=CONEHEAD_ZOMBIE。
- **真实交互**（独立探针 A1–A4，双窗）：真实 Intro 到 Chooser（pool33/req6）→ 6 个已选 seed 全在池内→ConfirmChooser→Battle：`RoofFlowerPotsPlaced=25`、6 张 BattleCards、SunCollectTarget=(45,30)、CoinCollectTarget=(39,558)、rootShift 800=0/wide=133。R49 VALUES 的 91/0 另含 bungeeWaves=[5,9]、sky=2、awardSeed=FLOWER_POT、savedLevel=42、hasFlowerPot=True。
- 未发现 5-1 数据/交互/预览的新 FAIL。

## 4. 旧回归 fresh（800×600，隔离 profile，-NoBuild；HEAD 9c01b59）

| tag | 探针 | 实测摘要 | exit |
| --- | --- | --- | ---: |
| `w5rev17data_r175_800` | R175EndToEndProbe | **37 pass / 0 fail** | 0 |
| `w5rev17data_previewrng45` | PreviewRngR45Probe | `checks=80 failures=0` | 0 |
| `w5rev17data_r129pool` | R129PoolPreviewProbe | **405 pass / 0 fail** | 0 |
| `w5rev17data_r119hint`（zh-CN） | R119PreviewHintProbe | **61 pass / 0 fail** locale=zh-Hans | 0 |
| `w5rev17data_r159_410` | R159World4Level410Probe | **61 pass / 0 fail** | 0 |
| `w5rev17data_r131` | R131HitFxLayerProbe | **103 pass / 0 fail** | 0 |
| `w5rev17data_r134` | R134ProjectileRowLayerProbe | **101 pass / 0 fail** | 0 |

以上 7 条：`work\w5-review17-data\run-oldreg.out` 逐条 `exit=0`，各日志 summary 均 fail=0。**r139（R139HealthOverlayProbe）、r92（R92GraveCoinProbe）、r120zh（R120ProgressZProbe，zh-CN）未取得结果**：runner 启动 r139 后本席外层命令按计划被 120 s 总时限中断，接着 lead 指示“立即落盘、不再扩跑”，故未继续；`work\runs\w5rev17data_r139` 无 run.log。**这三条不记作 PASS、也不当作新 FAIL**，请 lead 在合卷时以其他席或后续轮结果补足。

## 5. 诚实边界 / 未证

- 本轮只裁 5-1 与 R81 相关回归；未跑 5-2..5-10、Boss/Bungee Blitz、自然完整 10 波通关/奖励结算，未跑完整 50 关 golden（只跑 save golden 30/0）。
- 未跑 R74PunctZProbe / R105LimbCoordsProbe / R60SunCardProbe / R80CoinRenderProbe（R81 波及的呈现旧探针；REVIEW16 VISUAL 已跑过 R74 262/0 与 R105 51/0，本席未 fresh 重跑，不记作本席 PASS）。
- 旧回归只跑了 800×600（R119 为 zh-CN），wide 未跑；未做 1920×1080 / HD / 全屏 / 人耳听感 / 120–240 FPS 真实整帧循环。gap 帧通过真实 `rt.Advance(0.004)` 无 tick 与真实 Sync 验证，以及真实 Step 到 age80/自然天空生成；未录屏。
- 未回滚旧 commit 实跑对比；R81 gap 修复的“旧 mScale 保留”由 PvZ Coin.cpp:1047-1054 + 当前探针的旧 standing scale 值交叉证明。
- scratch = `work\w5-review17-data\scratchproj`（从 REVIEW16 scratch 复制基座后 `src`/`tests` 同步到 9c01b59；仅新增 `src\Dev\W5Review17DataProbe.cs/.tscn`，无生产/测试改动；主仓只新增本文件）。

## 6. 证据索引

- 仓库内唯一新增：`docs\INDEPENDENT_W5_M1_REVIEW17_DATA_R141.md`（本文件）。
- 基线（`work\w5-review17-data\`）：`build.log`、`core.log`、`validate-data.log`、`selftest-1-1.log`、`save-golden.log`、`coordinate-gate.log`、`levelid-gate.log`、`capability-check.log`、`head.txt`、`start-git.txt`、`level-parse.txt`、`parse-levels.out`、`wave-check.out`、`scratch-build.log`、`run-oldreg.out`。
- 作者 R49 双窗：`D:\all\项目\DSH工作区\runs\w5rev17data_r49_800\run.log`、`...\w5rev17data_r49_1280\run.log`（各 117/0 `:1400`；sweeps `:1382,:1392`；gap `:1394-1399`；anchors `:1384,:1391`；VALUES `:536`；DIGEST `:257,:537`）。
- 独立探针日志：`D:\all\项目\DSH工作区\work\runs\w5rev17data_p800\run.log`、`...\w5rev17data_p1280\run.log`（各 `:785` `R17D SUMMARY ... pass=52 fail=0`；逐条 `R17D PASS A5/B3/B4/B5/B6/D*/E*/F1..F9` 均在日志内）。
- 独立探针源码（仓库外）：`work\w5-review17-data\scratchproj\src\Dev\W5Review17DataProbe.cs` / `.tscn`；runner：`work\w5-review17-data\run-scratch.ps1`。
- 旧回归日志：`D:\all\项目\DSH工作区\runs\w5rev17data_{r175_800,previewrng45,r129pool,r119hint,r159_410,r131,r134}\run.log`。
- 关键源码（HEAD 9c01b59）：`src\Actors\SunCoin.cs:146-157`；`src\Level\LevelRuntime.Coins.cs:44-50,464-485,523-538,681-706,708-721`；`src\Level\LevelRuntime.Update.cs:177-200,250-288,325-328`；`src\Level\LevelRuntime.Battle.cs:724-750,753-771`；`src\Level\LevelRuntime.SettingsR109.cs:29-49`；`src\Presentation\Actors\SunSprite.cs:54-76`；`src\Presentation\Actors\CoinSprite.cs:77-105`；`src\Level\LevelRuntime.Midlevel.cs:46-103`；原版 `PvZ\Lawn\Coin.cpp:58,670-689,717-729,775-780,1047-1054`。

**最终判定（数据 / 交互 / 预览席，第十七轮）：PASS — 未发现新 FAIL。** REVIEW16-DATA-01 / MECH-01 / VIS-01 的根因（Collected 但未首次 Update 时把默认 CollectionDistance=0 当真实距离）在 R81 9c01b59 上已由独立双窗探针证实修复：全部 10 个旧 gap FAIL 转 PASS；5 个 Sun 值 × 3 币种 zero-tick、AutoCollect（含 produced/from-present/lawnmower/LevelAward/自然天空）首帧均保持旧 mScale + alpha .35，下一 tick Has=true 后恢复 pre-move 公式；快照/旧 golden/fixture 无字段污染；5-1 数据 hash/波次/真实 chooser→Battle 一致；已取结果的 7 条旧回归全绿。3 条旧回归（r139/r92/r120zh）因立即收束未跑，不计 PASS；请 lead 结合 MECH/VISUAL 席位与完整门禁作发布定论。
