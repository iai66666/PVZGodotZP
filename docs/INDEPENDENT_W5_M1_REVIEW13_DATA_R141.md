# W5-M1 第十三轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：fresh `w5-review13-data`（第十三轮独立只读；未参与 R49–R73 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review13`。
> 项目：`D:\all\项目\PVZGodotZP`；HEAD=`f20f53bba83f19c9a97be67be2a4064c1ea6e8e2`（f20f53b，R73）。开工 `git status --short` 为空；写本报告前再次为空。本席未改 production/test、未 commit，仓库内只新增本文件。
> 原版：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。runner：`D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1`。
> 已读：`FIDELITY_GATES.md`、`USER_BUG_LEDGER_W1_W3.md`（§1 不可变契约、§6 V0–V9 全文）、`WORLD5_SCOPE.md`（§0–§4.5、§6）、`W5_M1_R49/R50/R52/R54/R56/R58/R60/R62/R64/R66/R69/R71/R73.md`；前 11 轮 DATA 审结论/FAIL/复核项全文、第 12 轮 DATA/MECH/VISUAL 三份全文、前 11 轮 MECH/VISUAL 结论与 FAIL 条目扫描；并核对 `SAVE_COMPATIBILITY.md`、`src\Dev\SaveGoldenProbe.cs`、`src\Level\LevelRuntime.Midlevel.cs`、`src\Level\LevelScene.cs`（resume 入口）与 386c884..f20f53b diff。
> 环境：Windows 真实窗口（非 headless）、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、en、800×600 与 1280×720 `-Wide`（可见 1066×600）、无 HD、非全屏；R119/R120 旧回归为 zh-CN。仓库外 scratch、独立 Core 探针、日志均在 `D:\all\项目\DSH工作区\work\w5-review13-data`、`work\runs\w5rev13data_*`、`\runs\w5rev13data_*`。

## 0. 结论（给 lead）

**PASS（数据 / 交互 / 预览席，第十三轮）— 0 个新 FAIL；上一轮唯一 FAIL `W5-R12-DATA-01` 已关闭。**

R73 把 tick 序兼容从「SaveGoldenProbe 测试专属 flag」移入**快照可选字段 + 生产 Replay 入口**：旧 payload 缺省 false → 生产同一 `ReplayMidlevelSnapshot` 设 legacy 插入序；新 capture 写 true → plants-first。本轮 fresh 实测：**golden 30/0 在 SaveGoldenProbe 无任何 legacy flag 赋值的情况下通过**；仓库外真实 `LevelScene` 走 profile 槽 pending-resume 恢复旧 golden `1-1-reward-landed-r85` 成功（上一轮 false 序在 tick 4440 被拒；本轮恢复到 tick 7163，prompt 打开、树暂停、阶段/战斗 tick/sun 一致、`PlantsFirstTickOrder=false`、bridge legacy=true），Continue 后两次真实 tick、Leave Game 真实 recapture 仍 false 且 JSON 省略字段，重新进场景再次恢复成功；新 5-1 快照走同一真实路径捕获 true → 恢复后 tick/timeline/battle/sun/plants/wave/RNG/cards 全部相同 → Continue 后 recapture 仍 true → 再次链式恢复成功。双窗 R49 各 104/0，5-1 数据/奖励/预览与 10 条旧回归保持通过。

| 项目 | 本轮 fresh 实测 | 判定 |
| --- | --- | --- |
| **W5-R12-DATA-01 是否关闭** | golden 30/0（无 golden flag）；全树 `PreserveLegacyInsertionTickOrder` 仅在 `LevelRuntime.Midlevel.cs:195` 由快照字段赋值；`SaveGoldenProbe.cs:356` 回到 `new ActorSceneBridge(assets)`；见 §2 | **PASS（已关闭）** |
| 旧 golden fixtures 兼容 | 独立 Core 探针：30/30 parse 为 false、30/30 reserialize 不带新字段；显式 false 归一为省略；true 往返/Validate 通过；无 byte-lock 回归（§2.2） | PASS |
| 生产 Live path 旧快照 | 独立 scratch 真实 `LevelScene` + profile pending-resume：`1-1-reward-landed-r85`（ctx-01 形 profile）恢复到 tick 7163；A0–A5 全 PASS；双窗 15/0×2 | PASS |
| 生产 Live path 新快照 | 新 5-1 Battle 捕获 true；真实 pending-resume 重放同 tick 1119/10880/31、sun50、RNG `F534C4D0556E902F` 同；Continue+Step recapture true；链式再恢复成功；B0–B8 PASS | PASS |
| 作者 `R49W5M1Probe` 800×600 / 1280×720 | 各 **104 pass / 0 fail**；VALUES pass89 fail0、pot25、awardSeed=FLOWER_POT、savedLevel=42、hasFlowerPot=True；digest `9C054AD5209480E2` len1068 两窗同；R73 三条新 Check PASS（§1） | PASS |
| 基线 | build exit0（0 errors，222 warnings）；Core **1933/0**；validate exit0 levels50 crossIssues0；CoordinateGate PASS202 / LevelIdGate PASS183；capability current；1-1 selftest **239/0**；golden **30/0** | PASS |
| 5-1 数据/奖励/预览 | 独立 parse 50 关 schema 2×8/3×42，cap true×41/false×1/missing×8；5-1 SHA256 `3E1D99…48D8`、actors `1827…7DC` 未漂移；波次重算 MISMATCH0；R49 fresh 预览/奖励链断言全 PASS | PASS |
| 旧回归（fresh 800×600；R119/R120 zh-CN） | 10 条全 PASS（§4），另加 R109Wave 35/0、R69Dave 207/0 | PASS |

## 1. 本轮 fresh 基线（本会话自己跑）

工作目录：`D:\all\项目\DSH工作区\work\w5-review13-data\`。

| 检查 | 实测 | 证据 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug` | exit0；0 errors，222 warnings | `build.log` 尾部；11.27 s |
| `dotnet test …Core.Tests --no-build` | exit0，**1933 passed / 0 failed** | `core.log` |
| Godot headless `--validate-data`（隔离 APPDATA） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=9 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `validate-data.log:11` |
| CoordinateGate / LevelIdGate | `PASS 202 files` / `PASS 183 files` | `coordinate-gate.log`、`levelid-gate.log` |
| CapabilityReport `--check` | exit0，capability report is current | `capability-check.log` |
| `LevelScene.tscn --level=1-1 --selftest --mute` | exit0，`SELFTEST done passes=239 failures=0` | `selftest-1-1.log:1379` |
| `tools\save_golden\run-save-golden.ps1`（R73 HEAD，无 flag） | exit0，**GOLDEN SAVE SUMMARY pass=30 fail=0**；30 条 PASS、0 条 FAIL；KNOWN-REJECT 仍是 `2-5-whack-loot-r55`（与 R73 前相同） | `golden-r73-stdout.log:1660-1661`（已从主仓 `build\save-golden-run\stdout.log` 归档） |
| 作者 `R49W5M1Probe` 800×600 (`w5rev13data_r49_800`) | exit0，**104 pass / 0 fail**；`R49 VALUES … pass=89 fail=0 …`；digest `9C054AD5209480E2 len=1068` | `runs\w5rev13data_r49_800\run.log:525,257,1171` |
| 同探针 1280×720 `-Wide -NoBuild` | exit0，**104 pass / 0 fail**；同 VALUES / 同 digest | `runs\w5rev13data_r49_1280\run.log:525,257,1171` |
| 50 关独立 parse（PowerShell，不调产品解释器） | 50 files；schema **2×8 / 3×42**；cap **true×41 / false×1 / missing×8** | `parse-levels.out`、`level-parse.txt` |
| 5-1 波次独立重算 | `MISMATCH count=0`；flagWaves=9；start=1800 replay=1800 | `wave-check.out` |
| 数据哈希 | 5-1.json `3E1D9977BEB6DA832104D85E83B5D6E80DE05F44C5A3448A6C5A8C0C12C048D8`；actors.json `1827533A1A4243AB104DFA307866E60945953A2D3EAF0AA2ACFFD6FA528E87DC` | `parse-levels.out` 末两行；与第 12 轮同值 |

R49 双窗的 R73 新 Check（两窗同行号同值）：
- `:1002` new capture：`freshDefault=True capChooser=True chooserBool=True chooserHasTrue=True … capBattle=True battleBool=True battleHasTrue=True … freshNewBefore=True replayNew=True … runtimeBool=True bridgeLegacy=False recapture=True recaptureBool=True recaptureHasTrue=True`
- `:1018` 新快照重放后真实 tick 序：`planted=True bH=196 cabH=197 cooldown=9 onBungee=1 bPhase=7 bTarget=197 bridgeLegacy=False`
- `:1096` 旧 Chooser 快照缺省 false：`oldOmitted=True replayOld=True phase=Chooser runtimeBool=False bridgeLegacy=True recapture=True recaptureBool=False oldAgainHasField=False`
- 另有新截图 Check `09_r73_legacy_chooser_snapshot_replayed`（`:1168`）使 pass 计数为 104。两窗 `R49 FAIL` 行数 0。

## 2. W5-R12-DATA-01 闭环验证（本轮重点）

### 2.1 代码事实（HEAD f20f53b）

- 新字段：`src\Core\Level\LevelMidlevelSnapshot.cs:176` `public bool PlantsFirstTickOrder { get; set; }`（前一行 `[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]`），位于 DTO 末尾、在既有 `BattleUpdateOnTransitionTick` 之后；`Version` 仍为 1、未改 expected/fixture。
- 新局默认：`src\Level\LevelRuntime.cs:448-449` `_plantsFirstTickOrder = true` + 只读属性。
- 捕获：`src\Level\LevelRuntime.Midlevel.cs:96` `PlantsFirstTickOrder = _plantsFirstTickOrder`。旧会话恢复后记忆 false → recapture 仍 false。
- 重放：`LevelRuntime.Midlevel.cs:193-195` 在所有 Validate/seed/level/Dave/fresh-runtime/action-tick 校验**之后**设 `_plantsFirstTickOrder = snapshot.PlantsFirstTickOrder`，并对 `ActorSceneBridge` 设 `PreserveLegacyInsertionTickOrder = !_plantsFirstTickOrder`。所以旧缺省 false → legacy；新 true → plants-first；而且只在 live `ReplayMidlevelSnapshot` 里设置。
- `src\Dev\SaveGoldenProbe.cs:356` 恢复为 `var bridge = new ActorSceneBridge(assets);`（R71 的 `{ PreserveLegacyInsertionTickOrder = true }` 已删）；它的 `:327/:429` 调用的就是生产 `ReplayMidlevelSnapshot`。`src\Level\LevelScene.cs:519` 的 live bridge 也是纯 `new ActorSceneBridge(_assets)`；`:563-566` 先 `PrepareResumeAtStartup`（读 profile 槽、设 `_seed`）再 `RebuildActorsAndRuntime` / `TryRestorePendingResume`（`:5717` 调生产 Replay）。
- **全树 grep** `PreserveLegacyInsertionTickOrder`：声明 `ActorSceneBridge.cs:200`、分支 `:528`、赋值仅 `LevelRuntime.Midlevel.cs:195`（grep 无其它 true/赋值/环境变量/测试名）；`SaveGoldenProbe` 内不再出现该名。全 `src` 无其它 tick-order toggle。
- 与第 12 轮基线 `afffb77` 对比（`git diff afffb77..HEAD --stat`）：product 源码仅上述 3 个 Level/Core 文件 + `SaveGoldenProbe.cs` 一行改动；`LevelScene.cs` / `ActorSceneBridge.cs` 未改；tests/fixtures（30 个 golden 与 manifest）无任何字节改动。

### 2.2 旧 fixtures（独立 Core 控制台探针，不调用产品解释器）

仓库外 `work\w5-review13-data\indep\W5Review13DataIndep.csproj` 只 ProjectReference `src\Core\PVZGodotZP.Core.csproj`；`dotnet run` exit0，`R13D SUMMARY pass=7 fail=0`（`indep\run.log`）：

| 检查 | 实测 |
| --- | --- |
| 30 个 manifest case 全 parse | 30/30 true；`PlantsFirstTickOrder` 全 false；`Validate` 30/30 |
| 原始 payload 是否含新字段 | 0/30（另扫 `tests/fixtures/saves` 全树 0 命中）；manifest 30 个 SHA 与文件全匹配（mismatch 0） |
| 旧 payload reserialize | 30/30 不含新字段（省略）；显式 `"PlantsFirstTickOrder":false` 也 parse false 并归为省略 |
| 旧 payload 字节等价（观察） | **11/30 字节完全相同**；另 19/30 会补出**R73 之前就已存在**的可选字段（`ChooserSelection`、`Dave`、`CoinsCollected`、`Foley*`、`WalletCoinsAtCapture`、`DroppedFirstCoin`、`CoinDrop*` 等 13 个 top-level key）；新增的 `PlantsFirstTickOrder` 从不在补偿字段中，removed=[]。这不是 R73 引入的差异（R73 只加未写出的 bool）；不据此计 FAIL。 |
| 显式 true / 合成 true | 在同一旧 payload 末尾补 `"PlantsFirstTickOrder":true`：parse true、reserialize 以 `,"PlantsFirstTickOrder":true}` 结尾；合成 `new` 快照 true → serialize 带字面量、parse true、Validate、字节往返相同（len 500 vs 旧 472） |
| 合成 legacy | 默认 false：serialize 不含字段、parse false、再 serialize 完全一致 |

### 2.3 golden 30/0（无 golden-only hack）

`tools\save_golden\run-save-golden.ps1 -GodotBin <mono console>`（隔离 APPDATA 由脚本自身处理）exit0；`golden-r73-stdout.log` 中 30 条 `GOLDEN SAVE PASS`、0 条 `GOLDEN SAVE FAIL`、`:1661` `GOLDEN SAVE SUMMARY pass=30 fail=0`。源码事实（§2.1）与 §1 双窗证据说明这 30 条是在 `new ActorSceneBridge(assets)` → `ReplayMidlevelSnapshot` → 快照缺省 false → `PreserveLegacyInsertionTickOrder=true` 的**生产同一条代码路径**上跑的；不再有 R71 的「仅 SaveGoldenProbe 设 true」旁路。stderr 仅既有资源 warning（Coin_silver/Coin_gold reanim、对象泄漏）不含 ERROR/Exception；KNOWN-REJECT 仍是既有的 r55 whack-loot（不是本轮新增）。

### 2.4 真实 `LevelScene` pending-resume 旧 path（仓库外 scratch，双窗 15/0）

scratch：`work\w5-review13-data\scratchproj`（HEAD 的 src/tests/project/.godot/assets 副本，只多 `src\Dev\W5Review13DataProbe.cs/.tscn`；主仓未动）。runner：`work\w5-review13-data\run-scratch.ps1`（只把 `$project` 指向 scratch，其余隔离/窗口口径同 lead runner）。800×600 日志 `work\runs\w5rev13data_scratch_800\run.log`（`:15-882`），1280×720 `-Wide` 日志 `work\runs\w5rev13data_scratch_1280\run.log`；两次 exit0，均 **pass=15 fail=0**（800 关键行号：15,19,204,205,215,397,470,481,548,552,716,717,723,728,880,882）。

探针做法：不绕过入口；把旧 golden payload **真正写进隔离 profile 的 pending-resume 槽**（`UserProfileStore.SaveMidlevelResume`），用 ctx-01 形 profile（Name/Lv1/Unlocks[]/AdventureFinished=false/Purchases0/Coins0）与 `PVZ_PROFILE_PATH`，实例化真实 `res://src/Scenes/LevelScene.tscn`、`_levelId=1-1`、`_seed=snapshot.Seed` → 等 `_Ready` 的 `PrepareResumeAtStartup` → runtime 构建 → `TryRestorePendingResume` → 生产 `ReplayMidlevelSnapshot`。

| 检查 | 实测（800 与 1280 同值） |
| --- | --- |
| A0 | `1-1-reward-landed-r85` parse ok，field=false，tick=7163，phase=Battle（`Dave` 字面为 null，与本 payload 一致） |
| A1 | 隔离 profile slot = 1-1，payload 1650 bytes 原样；level=1 unlocks=0 |
| A2 | **真实 LevelScene TryRestorePendingResume 成功**：`_resumePrompt=True`、`GetTree().Paused=True`、`_pendingResume=null`、`tick=7163/7163`、`battleTick=6125/6125`、`sun=150/150`、`plants=2/2`、phase=Battle。**对照上一轮**：同一 payload 在 R71 false（plants-first）序下于 tick 4440 的 `'sun'` 被拒 → 清槽重建；本轮同一 payload 走到 TargetTick 并打开恢复 prompt。 |
| A3 | 旧快照重放后 `rt.PlantsFirstTickOrder=False`、`bridge.PreserveLegacyInsertionTickOrder=True`、`IsReplayingResume=False`、tick=7163 |
| A4 | 反射调用真实 `ContinueFromResumePrompt("review13-probe")` → prompt 关、树继续；真实 `rt.Step()`×2 → tick=7165；真实私有 `SaveCurrentLevelResume("review13-probe")` 返回 True；槽 payload parse ok、`PlantsFirstTickOrder=false`、**payload 不含该字段**、recapture tick=7165/7165、runtime flag 仍 false、bridge legacy 仍 true |
| A5 | 用 A4 的 recaptured payload 再走一次真实 `LevelScene` pending-resume：`_resumePrompt=True`、tick=7165/7165、flag=false、bridge legacy=true（legacy 记忆跨「存→再读」保持） |

### 2.5 真实 `LevelScene` pending-resume 新 path（同上 scratch，B0–B8）

| 检查 | 实测 |
| --- | --- |
| B0/B1 | 新 5-1 真实 LevelScene（隔离 Lv41、unlocks 0..32+SHOVEL、无 FLOWER_POT）：Intro → `PlantsFirstTickOrder=True`、bridge legacy=False；自然 `SeekTo` 到 Chooser（guard=675）；真实选 6 卡后进 Battle |
| B2/B3 | 真实 `rt.Step()`×30 后 capture 成功：tick=1119、`PlantsFirstTickOrder=True`、JSON 含 `"PlantsFirstTickOrder":true`（len1040）；该 JSON 写入真实 pending-resume 槽（level=5-1） |
| B4 | 新实例 `LevelScene` 真实 pending-resume 重放成功：prompt=True、treePaused=True、phase=Battle、`tick=1119/1119`、`timeline=10880/10880`、`battle=31/31`、`sun=50/50`、`plants=0`、`wave=0`、`cards=6/6`、**RNG hash `F534C4D0556E902F` 双侧相同** |
| B5 | 重放后 runtimeFlag=True、bridge legacy=False（plants-first 保持） |
| B6 | 真实 Continue + 1 个 `rt.Step()` → tick=1120 recapture 成功：field=True、JSON 含 true 字面量、runtimeFlag=True |
| B7 | 真实 `SaveCurrentLevelResume` 成功后读槽：parse true、payload 含 `"PlantsFirstTickOrder":true`（未把旧 legacy 记忆漏给新快照）、tick=1120/1120 |
| B8 | 用 B7 recapture 再走真实 pending-resume：prompt=True、tick=1120/1120、flag=True、bridgeLegacy=False |

**裁定**：上一轮 `W5-R12-DATA-01` 的两个控告点（golden-only flag 掩盖 live 默认序；旧存档 live 恢复失败/清槽）本轮均被关闭，且不只 golden：真实 `LevelScene` profile 槽的旧恢复、旧存档 continue/leave-game/save/reload 链、新 5-1 同路径链都实测。不是「再换一个测试旁路」——`PreserveLegacyInsertionTickOrder` 全树仅生产 Replay 按快照字段赋值一处；golden 与 live 的 bridge 创建均为默认。**不计新 FAIL。**

## 3. 5-1 数据 / 能力 / 奖励 / 预览（fresh）

- 独立 parse（`parse-levels.out` → `level-parse.txt`）：50 关；schema **v2×8（5-2..5-9）/ v3×42（含 5-1、5-10）**、cap true×41 / false×1 / missing×8；5-1：schema 3、index 41、area 5、cap=True、terrain roof、rows 5、playable 0..4、mode chooser、pool 33、required 6、allowed `ZOMBIE,CONEHEAD_ZOMBIE,BUNGEE_ZOMBIE`、next 5-2、reward `FLOWER_POT`、waves 10、flag 9、first 1800、replay 1800、music `grazetheroof`。5-1 池含 CABBAGE_PULT、不含 FLOWER_POT；presentation seedBankSlots 6、background5 -220、intro house PLAYERS_ROOF/types Z_01,Z_02,Z_21/duration 8380、lawn mowerEntryTicks 550、readySetPlant 1830、dave 1201。
- 波次重算（`wave-check.ps1`）：10 波 base 1,1,1,2,2,2,3,3,3,4；flagWaves=9；w9 plain4 afterFlag5 intro BUNGEE forced 4NORMAL+FLAG+BUNGEE missing CONEHEAD afterMissing0 spend0；**MISMATCH count=0**；start=1800 replay=1800。哈希未变（§1）。
- 作者 `R49W5M1Probe` fresh 双窗（§1）：`R49 VALUES … pass=89 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=2 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；预览/种植提示/奖励断言随 104 条全 PASS。两窗同 digest。
- R73 未动 `src/Data/Levels/5-1.json`、`actors.json` 或预览解释器（`git diff afffb77..HEAD -- src/Data` 为空；§1 哈希与 round12 一致）。本轮未再单写 Wave/预览外部探针；以 fresh R49 双窗 + 独立 parse/wave 重算覆盖。

## 4. 旧回归 fresh（本轮自己跑，800×600 -NoBuild，隔离 profile）

| tag | 探针 | 实测摘要 | META |
| --- | --- | --- | --- |
| `w5rev13data_r175_800` | R175EndToEndProbe | 37 pass / 0 fail | exit0 |
| `w5rev13data_previewrng45` | PreviewRngR45Probe | `PREVIEWRNG45 DONE checks=80 failures=0` | exit0 |
| `w5rev13data_r129pool` | R129PoolPreviewProbe | 405 pass / 0 fail | exit0 |
| `w5rev13data_r119hint` | R119PreviewHintProbe（zh-CN） | 61 pass / 0 fail locale=zh-Hans | exit0 |
| `w5rev13data_r159_410` | R159World4Level410Probe | 61 pass / 0 fail | exit0 |
| `w5rev13data_r131` | R131HitFxLayerProbe | 103 pass / 0 fail | exit0 |
| `w5rev13data_r134` | R134ProjectileRowLayerProbe | 101 pass / 0 fail | exit0 |
| `w5rev13data_r139` | R139HealthOverlayProbe | 160 pass / 0 fail | exit0 |
| `w5rev13data_r92` | R92GraveCoinProbe | checks=19 pass=19 fail=0 | exit0 |
| `w5rev13data_r120zh` | R120ProgressZProbe（zh-CN） | 50 pass / 0 fail locale=zh-Hans | exit0 |
| `w5rev13data_r109wave`（附加） | R109WaveStaggerProbe | `R109WAVE SUMMARY mode=timing checks=35 failures=0` | exit0 |
| `w5rev13data_r69dave`（附加） | R69DaveResumeProbe | `R69 SUMMARY checks=207 pass=207 fail=0` | exit0 |

10 条数据席常规旧回归 + 2 条与快照/旧 payload 兼容最相关的附加旧探针全过；日志均在 `\runs\w5rev13data_*\run.log`，扫描无 FAIL 行（R69 的 `FAIL` 计数 0、exit0）。附加 R109 覆盖 synthetic 旧 `WaveSpawnStaggerTicks=0` 快照（现在也自然走 legacy 序）仍 35/0；R69 覆盖 no-Dave 旧 payload 等 207 项仍 0 fail。

## 5. 本轮新方法 / 对抗角度

1. **独立 Core 探针**不是转述作者：直接对 30 个历史 payload 做 parse→field→serialize，并检查 11/30 byte-identical 与其余 19 个新增 top-level key 集合，证明没有 R73 新增字节/字段进入旧格式。
2. **绕过 R49 直接调用，走真实生产入口**：仓库外 scratch 中把旧 golden 写入 profile 的 pending-resume 槽，真实 `LevelScene._Ready` → `PrepareResumeAtStartup` → `TryRestorePendingResume` → `ReplayMidlevelSnapshot`；这正是 round 12 说「golden 没覆盖」的 live 路径，双窗 15/0。它专门选了上一轮 **tick 4440 被拒的 `1-1-reward-landed-r85`**，并要求 prompt/树暂停/tick/battleTick/sun/plants 全同。
3. **双向闭环链**：旧 false 快照 → Continue → 2 真实 tick → 真实 Leave Game 私有保存 → 读槽（不含字段）→ 再真实恢复（tick 7165）；新 true → Continue+Step → recapture → 真实保存 → 再恢复（tick 1120）。既防「恢复一次就丢模式」，也防「新局被旧记忆污染」。
4. **静态旁路扫描**：全树 grep 排序 flag 的所有出现（只有声明/分支/两处生产赋值），确认 `SaveGoldenProbe` 无 flag；对 `ActorSceneBridge` 默认值、`LevelScene` bridge 构造、`SaveGoldenProbe` bridge 构造逐点核对；看 diff 确认没改 fixture/expected（只有 3 个 Level/Core 生产文件 + probe/test）。
5. **换新观察物**：旧 payload 的「字节」差异（非只比摘要）、`Foley*`/DTO 历史字段集合、recapture 的 JSON 是否含字面量；新 5-1 用 RNG state hash（`F534C4D0556E902F`）+ timeline/battle/sun/wave/cards 七个不变量做恢复相等性。
6. **旧回归新增** R109WaveStagger、R69DaveResume（上轮数据席 10 条之外，直接涉及快照旧字段/旧 payload 路径）。

这些方法**没有**发现新的数据/交互/预览 FAIL。

## 6. 诚实边界 / 非阻断观察

- **旧 payload 字节并非 30/30 往返**：11/30 byte-identical；19/30 补出 R73 前已存在的可选 DTO 字段（名见 §2.2）。R73 文档「旧 recapture 字节/hash 不变」只能理解为相对 R73 前序列化器；历史原始字节早已被早期加法字段改变。不是 R73 引入、不是新 FAIL；golden 比较的是摘要而非 payload 字节。
- **陈旧注释（非阻断）**：`ActorSceneBridge.cs:197-199,530-533,543-544` 仍写「frozen r99 golden rig sets/only golden opts into legacy」；R73 后实际由 `LevelRuntime.ReplayMidlevelSnapshot` 按快照字段设置。运行时语义与 `W5_M1_R73.md` 正确，仅注释文案未同步，建议后续顺手改（未计 FAIL）。
- **R71 未发布中间态**：afffb77（R71）当时 live 默认 plants-first 但尚无该字段；若在那个单独提交的 dev build 里留下过 mid-level 快照，R73 会因缺字段按 legacy 回放。该窗口是未发布开发态，仓库内 30 个 golden/fixtures 全早于 R71，本轮未发现现实受影响存档；列为边界说明，不计 FAIL。
- 本轮只裁 W5-M1 数据/交互/预览与 R73 快照兼容；未重跑 5-2..5-9/5-10/Boss/BungeeBlitz；未做完整自然 10 波通关、HD/全屏、音频听感；seed 只 20261213 en（旧回归 R119/R120 为 zh-CN）；未跑全部 W1–W4 视觉/机制探针（只上述数据席 10 条 + R109/R69 两条附加）。不把未执行项冒名 PASS。
- scratch 的探针用反射调用 `ContinueFromResumePrompt`/`SaveCurrentLevelResume`（真实私有生产方法）及读私有字段；`Init`/选卡/战斗 step 是真实 `LevelRuntime`。ctx-01 profile 是手工按 manifest context 写出的隔离档（Unlocks 空），不是玩家真实档；不属于伪造生产输入——它只是重现 golden manifest 的 ctx-01 条件。

## 7. 证据索引

- 仓库内唯一新增：`docs\INDEPENDENT_W5_M1_REVIEW13_DATA_R141.md`（本文件）。
- 基线：`work\w5-review13-data\{build.log,core.log,validate-data.log,coordinate-gate.log,levelid-gate.log,capability-check.log,selftest-1-1.log,save-golden.log,baseline-validate.out,baseline-selftest.out,parse-levels.out,level-parse.txt,wave-check.out,start-git.txt}`；golden stdout：`golden-r73-stdout.log`（30 PASS 行、:1660 KNOWN-REJECT、:1661 SUMMARY）。
- 独立 Core：`work\w5-review13-data\indep\{W5Review13DataIndep.csproj,Program.cs,run.log}`（exit0，`R13D SUMMARY pass=7 fail=0`）。
- 独立 scratch：`work\w5-review13-data\scratchproj\src\Dev\W5Review13DataProbe.cs/.tscn`、`run-scratch.ps1`、`scratch-build.log`、`run-scratch-800.out`、`run-scratch-1280.out`；日志 `work\runs\w5rev13data_scratch_800\run.log:15-882`、`work\runs\w5rev13data_scratch_1280\run.log`（均 15/0，exit0）。
- 作者 R49 双窗：`runs\w5rev13data_r49_800\run.log`、`runs\w5rev13data_r49_1280\run.log`（:257 DIGEST、:525 VALUES、:1002/:1018/:1096 R73 三条、:1171 SUMMARY 104/0）。
- 旧回归：`runs\w5rev13data_{r175_800,previewrng45,r129pool,r119hint,r159_410,r131,r134,r139,r92,r120zh,r109wave,r69dave}\run.log`；汇总 `work\w5-review13-data\run-oldreg.out`、`run-r109wave.out`、`run-r69dave.out`。
- 源码（HEAD f20f53b）：`src\Core\Level\LevelMidlevelSnapshot.cs:167-176`；`src\Level\LevelRuntime.cs:441-449`；`src\Level\LevelRuntime.Midlevel.cs:93-96,189-195`；`src\Dev\SaveGoldenProbe.cs:356,327,429`；`src\Level\LevelScene.cs:519,563-566,5709-5743`；`src\Level\ActorSceneBridge.cs:197-200,526-547`；`tests\PVZGodotZP.Core.Tests\LevelMidlevelCodecR100Tests.cs:117-149`。
- 原版/契约：`PvZ\Lawn\Board.cpp:4981-4995`；`docs\SAVE_COMPATIBILITY.md:3,84-108`；`docs\W5_M1_R73.md`。

**最终判定（数据 / 交互 / 预览席，第十三轮）：PASS — 0 个新 FAIL；`W5-R12-DATA-01` 已关闭（golden 30/0 走无 flag 的同一生产 Replay；真实 LevelScene 旧/新 pending-resume 链双窗实测成立）。**
