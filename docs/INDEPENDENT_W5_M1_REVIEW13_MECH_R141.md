# W5 M1 第十三轮独立验证 — 机制 / 音频（R141）

> 独立只读验证代理：w5-review13-mech（第十三轮 fresh；未参与 R49–R73 制作）。Timeline：tree=tree-e9fc03cd373e4dd5，task=w5-review13。
> 项目 D:\all\项目\PVZGodotZP；HEAD=f20f53bba83f19c9a97be67be2a4064c1ea6e8e2（f20f53b，R73）。开工 git status --short 为空；本席未改 production/test、未 commit，仓库内只新增本报告。scratch、探针与日志全部在仓库外 work\w5-review13-mech-r141 与 runs\w5rev13mech_*。
> 原版对照：D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src（下称 PvZ）。
> 已读：FIDELITY_GATES.md、USER_BUG_LEDGER_W1_W3.md、WORLD5_SCOPE.md、W5_M1_R49/R50/R52/R54/R56/R58/R60/R62/R64/R66/R69/R71/R73.md，前 12 轮三审 REVIEW{,2..12}_{DATA,MECH,VISUAL}_R141.md（各卷结论/FAIL/复核项，最后一轮 MECH 全文），并对照 R73 的 git diff、ActorSceneBridge.cs、LevelRuntime.Midlevel.cs、LevelRuntime.cs、LevelScene.cs、LevelMidlevelSnapshot.cs、SaveGoldenProbe.cs 与源 Board.cpp/DataArray.h。
> 环境：Windows 真窗、--mute、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、en、800×600 与 1280×720 -Wide、无 HD、非全屏。

## 0. 结论（先给 lead）

**FAIL（第十三轮机制 / 音频席）— 1 个新 FAIL：REVIEW13-MECH-01（中高，G2/G7 状态重置与快照 tick 序标记）。**

R73 对正常路径的修复本席独立复验成立：**旧快照（缺 PlantsFirstTickOrder→false→legacy 插入序）与 fresh/新快照（true→plants-first）的 live 恢复、重捕获、再链式恢复均 PASS；旧 golden 30/30 无需任何 probe flag。** 但 R73 新状态只在 ReplayMidlevelSnapshot 里写入 bridge，失败回退路径没有复位：

- 一张 legacy（旧/缺字段）快照通过 Validate，却在重放途中失败（例如旧不兼容存档或损坏 action）；
- LevelScene.TryRestorePendingResume 清槽后调用 RebuildActorsAndRuntime，**复用同一个 _bridge**，而 ActorSceneBridge.Clear() 不重置 PreserveLegacyInsertionTickOrder；
- 新 LevelRuntime 的 _plantsFirstTickOrder 默认 true → **runtime 说 true，bridge 实际仍走 legacy 插入序**；
- 该 fallback 新局继续捕获/保存时写 PlantsFirstTickOrder=true，标记与实际 tick 序相反；fresh 回归中旧 Bungee 先于新 Cabbage 时 cooldown 仍停在 10，而源 plants-first / 正常 fresh 对照是 10→9。

触发条件是“legacy 快照进入重放后失败”的 fallback 路径；正常旧/新快照不触发。按 FIDELITY_GATES「发现任何一处即打回」，本轮判 **FAIL**。

| 编号 | 严重度 / 门 | 结果 | 摘要 |
| --- | --- | --- | --- |
| **REVIEW13-MECH-01** | 中高（G2/G7；拒绝旧存档后的 fallback 状态） | **新 FAIL（双窗逐字）** | ReplayMidlevelSnapshot 失败不清 PreserveLegacyInsertionTickOrder；TryRestorePendingResume→RebuildActorsAndRuntime 复用 _bridge；新 runtime PlantsFirstTickOrder=true 与 bridge legacy=true 矛盾，新捕获仍写 true。实跑 fallback 老 Bungee/新 Cabbage：cooldown 10 不降（legacy），正常 fresh 对照 9（plants-first）。 |
| R73 snapshot 三态 | — | PASS（双窗） | 30 个旧 fixture：缺字段→false→Serialize 不写字段；fresh/live 新 capture：true + JSON 字面 true；重放/重捕获/链式保持。 |
| 旧存档 live 回放 | — | PASS（双窗） | 4 个 pre-R73 1-1 golden（0/6/12/13 actions）经真实 LevelScene profile 槽恢复成功，tick 精确、false/legacy、重捕获仍 false 且省略字段、再存再启仍成功；主仓 golden 30/0（SaveGoldenProbe 已无 flag hack）。 |
| 新快照 live 回放 | — | PASS（双窗） | fresh 5-1 自然打至 BattleTick=2300/Tick=3388 捕获（含 1 个 chooser action）→ 真 LevelScene 恢复，tick/sun/wave/RNG/actor 归一化签名完全相等；重捕获仍 true。 |
| 全部已跑主链 | — | PASS | build 0err；Core 1933/0；CoordinateGate PASS202；LevelIdGate PASS183；capability current；validate-data exit0 crossIssues=0；1-1 selftest 239/0；golden 30/0；R49 双窗各 104/0；R175 37/0。 |

## 1. 本轮 fresh 实跑

| 检查 | 本轮实测 | 证据 |
| --- | --- | --- |
| dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly | exit0，0 warnings / 0 errors | 本会话命令输出 |
| Core tests --no-build | exit0，**1933 passed / 0 failed** | 本会话命令输出 |
| CoordinateGate | **PASS 202 files** | 本会话命令输出 |
| LevelIdGate | **PASS 183 files** | 本会话命令输出 |
| CapabilityReport --check | current | 本会话命令输出 |
| Godot --headless --validate-data | exit0；LEVELS OK levels=50 plants=49 zombies=33 ... crossIssues=0 | work\w5-review13-mech-r141\validate-data.log |
| 1-1 LevelScene --selftest --mute | exit0；**passes=239 failures=0** | work\w5-review13-mech-r141\selftest-1-1.log |
| tools\save_golden\run-save-golden.ps1 | exit0；**pass=30 fail=0**（旧 fixture/expected 未改） | 本会话输出；work\w5-review13-mech-r141\save-golden.console.log；build\save-golden-run\stdout.log |
| 作者 R49W5M1Probe 800×600 | exit0；**104 pass / 0 fail**；VALUES pass=89 fail=0；digest 9C054AD5209480E2 len=1068 | runs\w5rev13mech_r49_800\run.log:525,1002,1018,1096,1171 |
| 作者 R49W5M1Probe 1280×720 -Wide | exit0；**104 pass / 0 fail**；同 VALUES/digest | runs\w5rev13mech_r49_1280\run.log:525,1002,1018,1096,1171 |
| R175EndToEndProbe 800×600（4-10→5-1 主链） | exit0；**37 pass / 0 fail** | runs\w5rev13mech_r175_800\run.log:2287 |
| 独立 scratch 真窗探针 800×600 | 12 checks PASS（其中 D2–D4 是断言缺陷成立）；R13M SUMMARY pass=12 fail=0 | runs\w5rev13mech_p800b\run.log:14,1100,1265-1266,1429-1432,1529-1557,1643-1644 |
| 同独立探针 1280×720 -Wide | 同上，12 checks PASS；12 条 PASS 行与 800 逐字相同（Compare-Object=0） | runs\w5rev13mech_p1280\run.log:1644 |

R49 双窗 104 条 PASS 行中，除窗口相关行（VisibleSize/像素计数等 10 条）外逐字一致；关键 R73 三条两窗同值：
- run.log:1002：freshDefault=True capChooser=True chooserBool=True chooserHasTrue=True；capBattle=True battleBool=True battleHasTrue=True；freshNewBefore=True replayNew=True runtimeBool=True bridgeLegacy=False recapture=True recaptureBool=True。
- run.log:1018：replay 后旧 Bungee 先于新 Cabbage，cooldown=9 onBungee=1 bPhase=7 bTarget=197；bridgeLegacy=False。
- run.log:1096：legacy snapshot parsedOld=True oldOmitted=True replayOld=True runtimeBool=False bridgeLegacy=True recapture=True recaptureBool=False oldAgainHasField=False。

## 2. R73 目标修复独立复验（正常路径均 PASS）

### 2.1 快照字段三态 / 旧 30 fixture（独立真窗 A1）
- 代码：LevelMidlevelSnapshot.cs:169-176 新可选 bool PlantsFirstTickOrder；JsonIgnore(WhenWritingDefault) 让 false 省略。Runtime 默认 _plantsFirstTickOrder=true（LevelRuntime.cs:444-449）；TryCaptureMidlevelSnapshot 写入（LevelRuntime.Midlevel.cs:93-96）；Replay 在校验/新 runtime guard 后写入 _plantsFirstTickOrder 并设 bridge.PreserveLegacyInsertionTickOrder=!值（LevelRuntime.Midlevel.cs:178-195）。
- 独立 scratch 探针 A1（真 Godot runtime，不只看 Core）：30 个 tests/fixtures/saves/payloads/*.json 均不含 PlantsFirstTickOrder；TryParse 全成功、全 false、Validate 全 true；Serialize(parsed) 全不含字段。输出 files=30 parsed=30 false=30 noField=30 validate=30。对应 runs\w5rev13mech_p800b\run.log:14。
- Core 新测试 1933/0；旧 fixture 字节/hash 锁定测试仍过；golden 30/0。

### 2.2 旧存档经真实 live LevelScene 路径回放（B1）
以前 review12 的“golden 只在 SaveGoldenProbe opt-out”缺口现在已无：SaveGoldenProbe.cs:356 恢复纯 new ActorSceneBridge(assets)，golden 的 Replay 仍走 Runtime.ReplayMidlevelSnapshot（:327/:429）。本轮不是只信 golden：独立探针 B1 在隔离 profile 写真实 MidlevelResume 槽，再实例化真实 LevelScene/LevelScene._Ready→PrepareResumeAtStartup→TryRestorePendingResume。

四个 pre-R73 golden（ctx-01：level1、无 unlock、无 coin）均从真实槽恢复成功：
- 1-1-battle-oldest-r14：tick=1103/1103 Phase=Battle rtFlag=False legacy=True slot=True；recap=True；chain=True tick2=1103。
- 1-1-card-actions-r14（6 actions）：tick=1197/1197；recap=True；chain=True。
- 1-1-reward-landed-r85（之前 legacy 错误序会在 tick4440 sun 拒绝）：tick=7163/7163；recap=True；chain=True。
- 1-1-reward-close-r85（之前会在 tick5282 拒绝）：tick=7173/7173；recap=True；chain=True。
每案还确认 _resumePrompt=true、_pendingResume==null、resume 槽仍在；重捕获仍 false 且 Serialize 不含字段；把重捕获 payload 再 SaveMidlevelResume→新 LevelScene 再次成功且 false/legacy。证据：runs\w5rev13mech_p800b\run.log:1100（1280 同值 :1100）。

### 2.3 fresh 新快照 / 深战斗 live 恢复（C1–C4）
- C1：fresh 5-1（seed 20261213、33 张池、无 FLOWER_POT、预置 25 盆）自然 Intro→Chooser→Battle，不设任何计时器、不手动 spawn；Step 到 **Tick=3388，BattleTick=2300，WaveIndex=1，aliveZombies=1**，Phase=Battle。runs\...\p800b\run.log:1265。
- C2：该深战斗快照 PlantsFirstTickOrder=true，JSON 含字面 "PlantsFirstTickOrder":true；Actions=1（kinds=[chooser]），非人工 action。run.log:1266。
- C3：把该 snapshot 写入真实 profile 槽，清掉旧 scene，以真实 LevelScene（不注 _seed，由 PrepareResumeAtStartup 从 payload 取）重建：prompt=True tick=3388/3388 Phase=Battle rtFlag=True legacy=False；归一化状态签名（tick/BattleTick/TimelineTick/Sun/PlantsPlaced/Wave/RNG StateHash/按顺序的 actor 逻辑字段，不含易变 handle）前后**完全相等**。run.log:1429。
- C4：恢复后 rtc.TryCaptureMidlevelSnapshot 成功、仍 true 且 JSON 含 true、TargetTick=3388；再链式保存亦成功。run.log:1430。
- 原版顺序依据：PvZ/Board.cpp:4981-4995 先遍历 mPlants 全 Update 再 mZombies；R71 的两相 stable snapshot（ActorSceneBridge.cs:526-547）在正常 fresh 和 true 快照路径上成立。

### 2.4 双窗 / 分辨率
独立探针 800×600 与 1280×720 的 12 条 R13M PASS/FAIL 行 Compare-Object=0；1280 的 D4 同样 idxB=0 idxP=1 cd=10。与 FIDELITY_GATES 非 UI 逻辑不受宽屏影响一致。

## 3. 新 FAIL REVIEW13-MECH-01 — 失败 legacy 重放后 bridge legacy 标志泄漏到 fallback fresh 局

### 3.1 独立实跑复现（真实 LevelScene、双窗）
独立 scratch 探针位于 work\w5-review13-mech-r141\scratchproj\src\Dev\W5Review13MechProbe.cs（scratch 的 src 为 HEAD 的逐文件镜像；唯一新增是该探针与 .tscn；未在项目仓改任何文件）。步骤：
1. **D0** 取旧 golden 1-1-card-actions-r14（payload 无 PlantsFirstTickOrder，6 actions），解析后仅把最后一个 plant action 的 A 改成 999，再 Serialize 成旧格式 payload。TryParse 仍成功（Validate 对 plant 的 A/B/C 不做范围检查），字段缺失保持 false。输出：parsed=True err=，Actions@1138 仍为 plant，run.log:1432。
2. 写 ctx-01 profile，SaveMidlevelResume(profile,"1-1",tampered)，实例化真实 LevelScene _levelId="1-1"（不直接调 runtime）。Replay 在 tick1154 的 plant action 拒绝，TryRestorePendingResume 走失败分支：ClearCurrentLevelResume + RebuildActorsAndRuntime。
3. **D1** 失败回退确实发生：prompt=False、_pendingResume==null、slot 已清、Tick=0、Phase=Intro。run.log:1529。
4. **D2** 回退后的 fresh runtime 与复用的 bridge 状态相反：**runtime PlantsFirstTickOrder=True；bridge.PreserveLegacyInsertionTickOrder=True**。run.log:1530。
5. **D3** 把 fallback 局正常推进到 Battle（tick=1038）后 TryCaptureMidlevelSnapshot：snapshot 的 PlantsFirstTickOrder=true，Serialize JSON 含字面 "PlantsFirstTickOrder":true；同时 bridge 仍 legacy=True。run.log:1550。
6. **D4 行为后果 A/B**：在 fallback 的 Battle 中，先 spawn 老 Z_21（AtBottom、row0、x40、targetCol0），再 spawn 新 P_33（row0 col0），令 Cabbage AttackCooldown=10，查真实 bridge 字典枚举顺序为 idxB=0 < idxP=1（必要时用 bridge.Remove 后重 spawn 让顺序确定为 b<p；否则 intro 留下的 free slot 可让 p 反而在前）。rt.Step 一次后：**AttackCooldown 仍为 10**、OnBungeeState=1、bTarget=pH=154、bPhase=7。若按源 plants-first，Cabbage 应先 tick → 10→9 再被 Bungee 抓。run.log:1557。
7. **D5 正常 fresh 对照**（同一 1-1、同 profile 结构、无失败回退，bridgeLegacy=False）：先 spawn Z_21 再 spawn P_33、cd=10，一次 Step 后 **cd=9**、OnBungeeState=1、bTarget=pH=161。run.log:1643。
8. 1280×720 同一探针复现同值（D4 idxB=0 idxP=1 cd=10）。1280 run.log:1557。

### 3.2 根因（当前 HEAD 代码路径）
- LevelRuntime 新字段默认 true：src\Level\LevelRuntime.cs:444-449（private bool _plantsFirstTickOrder = true;）。
- ReplayMidlevelSnapshot 在 guard 后执行：_plantsFirstTickOrder = snapshot.PlantsFirstTickOrder; if (Bridge is ActorSceneBridge orderBridge) orderBridge.PreserveLegacyInsertionTickOrder = !_plantsFirstTickOrder;（src\Level\LevelRuntime.Midlevel.cs:189-195）。此后 ApplyResumeActions / 逐 tick 状态校验 / 异常 / 最终 state mismatch 的 return false（同文件 :222-225, :307-310, :318-344 等）都不回滚 bridge flag；只有 finally 恢复 _resumeActions/_replay 状态，未碰 order flag。
- LevelScene 失败恢复：TryRestorePendingResume 在 :5739-5742 清槽并 RebuildActorsAndRuntime。
- RebuildActorsAndRuntime（src\Level\LevelScene.cs:1189 起）：:1225 只调用 _bridge.Clear()，:1246 new LevelRuntime(...)；**_bridge 仍是 _Ready 时 :519 new 的那一个**（整个 LevelScene.cs 只有 :519 给 _bridge 赋值，Rebuild 不换 bridge）。新 runtime 默认 true，bridge 旧 flag 未重置。
- ActorSceneBridge.Clear()（src\Level\ActorSceneBridge.cs:683-710）清除 actors/缓存/health 等，**没有重置 PreserveLegacyInsertionTickOrder**（property 在 :200；Tick 在 :526-547 决定两相 vs 旧插入序）。全仓生产赋值只有 Runtime.Replay 这一处，因此失败回退后无法自愈。
- 因而 D2/D3：capture 从 runtime._plantsFirstTickOrder 写 true（LevelRuntime.Midlevel.cs:96），但实际 Tick 走 legacy 循环；F08/存档契约要求 marker 描述捕获时的真实 tick 序，故标记错误。

### 3.3 触发范围 / 影响 / 判定
- 正常路径：旧 golden 30/30 与 B1 四个 live restore 都 **不触发**；它们是 R73 修复的目标，确实成立。触发限定于 legacy 快照通过 Validate 后重放失败的回退。
- 该路径不是虚构：仓内 tests\fixtures\saves\known-incompatible\2-5-whack-loot-r55.json 是已审计的旧不兼容快照，重放会被拒绝（golden 输出 GOLDEN SAVE KNOWN-REJECT id=2-5-whack-loot-r55）；任何类似的旧不兼容/损坏 action 存档都会清槽后进入 Rebuild。用户即使接受了“不兼容旧档清槽重开”，重开后的 fresh 场景也不应按 legacy 序跑并写出错误的 true 标记。
- 影响：该 LevelScene 实例余下全部 gameplay 的 plants 更新仍不是源 plants-first（所有植物先于僵尸这一 R71 根因在回退局重新失效）；此间新产生并保存的 resume 被写 true，下一次恢复会按 plants-first 重放，而捕获实际是 legacy → 捕获回放契约不再成立（可能再造成状态不同/清槽）。至少要重进场景或重启进程才有新 bridge。
- 判定：**FAIL**（G2 逐 tick 行为/状态重置；G7 存档 fallback 与标记真实性）。严重度中高（只影响失败回退后的局内状态，但进入门槛是玩家可遇的不兼容旧存档/损坏存档，表现有确定性 A/B）。
- 修复方向（未由本席改码）：在 Clear()/Rebuild 位置重置 PreserveLegacyInsertionTickOrder=false（或让 bridge flag 由 runtime 单一所有并在重建时重新绑定旧 flag；每次 Replay fail 也要回滚）。补一条 Core/真窗回归：legacy 重放失败→fallback fresh→Runtime.PlantsFirstTickOrder==true 且 bridge.PreserveLegacy==false→新 capture 的 marker 与实际旧 Bungee/新 Cabbage cooldown 10→9 一致。

## 4. 音频 / 其它观察

- f20f53b 生产 diff 仅 LevelMidlevelSnapshot.cs、LevelRuntime*.cs、SaveGoldenProbe.cs；其余是 R49 探针与 Core test。未见新增/修改 Foley cue、PlayMusic/StopMusic、RNG 消耗点在正常路径；本轮全部 --mute 真窗，未做听感/波形，不能独立证明音量类问题。
- 正常旧/新路径复验中未见新的音频顺序 FAIL；R49 的既有 cue/RNG 断言仍随全探针 104/0 通过。
- 自选新角度（R73 派生状态机）：未只重跑作者 104 条；独立真窗 12 条里用真实 LevelScene profile 槽 + 深战斗捕获 + 失败回退三态 A/B，定位了 REVIEW13-MECH-01。
- 未把 R12 已留的“单字典 free slot 相对源 per-kind DataArray 序”另计新 FAIL：本轮 D4 为暴露 flag 的影响已主动把 b<p 顺序固定；该候选是否另有自然可达差异未另证。
- 未跑W5-2..5-10、5-5、5-10；未做完整十条旧回归（只 fresh 重跑 R175 800、golden、Core、selftest、gates）；未做 HD/全屏/听感。这些不影响本轮对 R73 快照目标的 FAIL 结论。

## 5. 复现命令与证据索引

作者探针双窗（主仓；800 带 build，1280 -NoBuild）：

    pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev13mech_r49_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
    pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev13mech_r49_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild

独立 scratch（src 为 HEAD 镜像；新增 W5Review13MechProbe.cs/.tscn；不写主仓）：

    pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review13-mech-scratch.ps1 -Tag w5rev13mech_p800b -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review13MechProbe.tscn -TimeoutSec 900
    pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review13-mech-scratch.ps1 -Tag w5rev13mech_p1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review13MechProbe.tscn -TimeoutSec 900 -NoBuild

其他：dotnet build PVZGodotZP.sln -c Debug；dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build；pwsh tools\save_golden\run-save-golden.ps1（GODOT_BIN/PVZ_EN_DIR/PVZ_CN_DIR）；CoordinateGate.ps1；LevelIdGate.ps1；CapabilityReport --check；godot --headless --path . -- --validate-data；godot --headless --path . --scene=res://src/Scenes/LevelScene.tscn --level=1-1 --selftest --mute。

证据索引：
- 独立：runs\w5rev13mech_p800b\run.log:14(A1),1100(B1),1265(C1),1266(C2),1429(C3),1430(C4),1432(D0),1529(D1),1530(D2),1550(D3),1557(D4),1643(D5),1644(SUMMARY)；p1280 同号同值。
- 作者：runs\w5rev13mech_r49_800\run.log:525,1002,1018,1096,1171；r49_1280 同号；r175_800\run.log:2287。
- 工作日志：work\w5-review13-mech-r141\{validate-data.log,selftest-1-1.log,save-golden.console.log,r49_800.console.log,r49_1280.console.log,r175.console.log,p800b.console.log,p1280.console.log}。
- 独立探针：work\w5-review13-mech-r141\scratchproj\src\Dev\W5Review13MechProbe.cs/.tscn；runner work\r142-review13-mech-scratch.ps1。
- 主仓 golden stdout：D:\all\项目\PVZGodotZP\build\save-golden-run\stdout.log（GOLDEN SAVE SUMMARY pass=30 fail=0；KNOWN-REJECT id=2-5-whack-loot-r55 预期）。

**最终判定（第十三轮机制 / 音频席）：FAIL。** R73 的 PlantsFirstTickOrder 快照 additive field、legacy 旧档 live 恢复、新档 true/plants-first 深战斗恢复均经独立双窗 PASS；但 REVIEW13-MECH-01：legacy 重放失败后的 fallback 复用 bridge 未复位 PreserveLegacyInsertionTickOrder，新 runtime 虽记 true 却仍按 legacy 插入序 tick（旧 Bungee 先于新 Cabbage 时 cooldown 10 不降，正常 fresh 为 9），且新捕获继续写 true，需打回修复。
