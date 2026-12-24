# W5-M2 第十六轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh w5-m2-review16-data（只读数据/交互/预览席；未参与 W5-M1/M2 制作）。Timeline：tree=tree-e9fc03cd373e4dd5，task=w5-m2-review16。
> 项目 D:\all\项目\PVZGodotZP；审定 HEAD=7f5a61a0ed88000ed8642f1efc9d77361dc9ad19（7f5a61a，第15轮三席 PASS 报告提交）。开工 git status --porcelain 为空；git diff --name-only 157ca67..HEAD -- src tests tools 为空，故被审代码与第15轮审定的 157ca67（R104）相同，HEAD 仅多3份 R15 docs（git diff --stat 157ca67..HEAD：3 files，+435）。
> 仓外证据根=D:\all\项目\DSH工作区（下文未注明均相对此根）；原版对照=work\pvz_research\_src\PvZ-Portable\src；scratch=work\w5-m2-review16-data-r141。
> 本席只读 production/test/data、未 commit；仓内只新增本文件。工作期间并行席另有未跟踪 docs\INDEPENDENT_W5_M2_REVIEW16_MECH_R141.md（非本席改动）。

## 0. 结论（先给 lead）

**PASS（本席数据/交互/预览范围，首通，HEAD 7f5a61a / 代码=157ca67）：未发现新 FAIL（新 FAIL=0）。**

**fresh 官方双窗全部实跑通过**：R93W5M2Probe 800×600 与 1280×720-Wide 各 **136 pass / 0 fail**（各24 PNG，含 R104 新增的 5 项检查）；R49W5M1Probe 5-1 边界双窗各 **144 pass / 0 fail**、R49 VALUES 各 **91 / 0**（各37 PNG；potCount=25、bungeeWaves=[5,9]、sky=2、releasedDrops=1、awardSeed=FLOWER_POT、savedLevel=42、hasFlowerPot=True）。四跑 exit0、无 R93M2 FAIL、无 R49 FAIL。

**必须如实说明的证据限度**：本席另写了一个仓外独立 scratch 探针，针对四个 R15 未覆盖的新角度（见 §2），scratch 编译 exit0，但 800×600 首次运行被外层工具 120 秒执行预算截断，随后按 lead「立即落盘最终报告并给结论；不再扩跑」的指示停止，未取得 R16D PASS/FAIL/SUMMARY，也未生成 run.log。**该探针不计入任何 PASS 证据，也不构成产品 FAIL**；本轮没有完成 R15 那种独立双窗新角度实测。因此本席结论的证据基础是：本轮 fresh 官方双窗 136/0×2 + 144/0×2、VALUES 91/0×2，以及只读静态核对；没有把未完成探针、未跑的门禁或 R15 的旧日志算作本轮新证据。

## 1. 已读 / 范围 / 只读边界

- 已读：docs\FIDELITY_GATES.md 全文；docs\WORLD5_SCOPE.md 的 5-1/5-2 逐关表、预置花盆、奖励、首通范围与 R96 finished-adventure replay deferred 条款（grep 102 命中后按相关节读）；docs\W5_M2_R104.md、R103.md 全文；W5_M2_R93–R102.md 各份标题/更正/结论摘要；INDEPENDENT_W5_M2_REVIEW15_{DATA,MECH,VISUAL}_R141.md 的结论与正文；INDEPENDENT_W5_M2_REVIEW1..14_DATA_R141.md 各轮结论/FAIL 摘要；W5_M1_R49..R93.md 各份标题/结论摘要。
- 范围：只验 5-2 / 5-1 / 近期改动（R104 为主）；首通；W5 finished-adventure replay 按 WORLD5_SCOPE/R96 **明确 deferred**，不据此 PASS/FAIL；不重扫 4-1 之前与第四大关旧全量；不扩验 5-3..5-10。
- 开工与结束只读：主仓未改 production/test/data、未 commit；本文件落盘前 git status 仅并行席的 untracked MECH 报告；本席仅新增本报告。所有构建与运行产物在仓外 work/runs/appdata 等。
- 官方 runner：work\r142-chooser-rerun-r13data.ps1（与 work\r142-chooser-rerun.ps1 仅差删去 --locale/--lang 两条 CLI 覆盖，R13–R15 同一 locale-neutral 口径；R93 内含 profile=CN 段，避免 en 覆盖的已知 OBS）；四跑均 --mute -Locale en；M2 800 首跑触发 Debug solution 增量 build，其余三跑 -NoBuild。build.log：0 errors / 242 warnings / 13.98s。

## 2. 本轮做了什么（fresh / 新角度）

### 2.1 fresh 官方双窗（本席实跑，见 §3）

- 800×600：R93W5M2Probe（5-2 选卡/预览/警告/数据/全链）与 R49W5M1Probe（5-1 边界）；
- 1280×720-Wide：同两探针 -Wide（1280 窗，visible=1066×600，offset=(133,0)，日志 WIDESCREEN attach position=(133, 0) size=(800, 600) visible=(1066, 600)）。800 日志对应 visible=(800,600) offset 0。
- 只读静态核对 R104 当前代码（未改）：src\Level\LevelScene.SeedChooser.cs:203-227（naturalBegin：PhaseChooser 用 25+max(0,SimulationClockTick−ChooserEntrySimClockTick)，Intro 用 EffectiveCutsceneTick−4000 clamp[0,25]）；:438-470（UpdateChooserClock 只消费同一 SimulationClockTick，_paused/_resumePrompt/_inLevelAlmanacOpen/IsChooserStoreOpen 早退）；:827-833（pointer-down 同时要求 UI Interactive 且 _runtime.Phase==Chooser）；LevelRuntime.cs:366-369（SimulationClockTick / ChooserEntrySimClockTick 只读属性）；LevelRuntime.Advance.cs:134,279,546（三处自然进入 Chooser 记录 entry clock）。R104 改动与 R15 所审一致，HEAD 无 src/tests/tools 差异。

### 2.2 已设计并启动、但未取得结果的独立 scratch 新角度（不计证据，非产品 FAIL）

scratch=work\w5-m2-review16-data-r141\scratchproj（仓外）；仅新增 src\Dev\W5Review16DataProbe.cs（36624B，SHA256 D644ABD98092531BC96915CC6066EF25FF35F6A62EEE9574BEB13ECA8F99CE0E）与 .tscn，src 其余从主仓 HEAD 同步（旧 W5Review13/14/15 探针保留）。探针 dotnet build PVZGodotZP.csproj exit0（work\w5-m2-review16-data-r141\scratch-build.log）。runner work\w5-m2-review16-data-r141\run-scratch16.ps1（SHA256 70A775F577900F046D0F7C09637365525452B2A049075D353797E39F9BA07452）。四个场景均为本轮首次提出、R15 未测：
1. **5-1 首通延迟 Dave**：从 AddChild 前 TimeScale=1、从 tick0 自然只 await ProcessFrame；先故意 90 帧不点 Dave（DaveDialogueActive 应冻结 Timeline 但 SimClock 继续走），再用真实 Intro click handler（HandleDaveIntroClick）逐行推进 4 句（1201..1204）；验证 R104 Effective-tick 播种在「clock 明显领先 Timeline/10」时仍成立：首个可见 UI Intro/SlidingIn、age=(Eff−4000)/10、全可见样本 age==Clock−slideStartClock、首个 PhaseChooser 时 EntryClock−25==slideStartClock 且 age==25+max(0,Clock−EntryClock)。
2. **5-1 SlidingIn 期间暂停**：在同一自然流程的 Intro/SlidingIn（age≥3）调用与 ESC Intro 分支同一生产方法 SetPaused(true,false)，持 20 帧验证 paused=true 且 clock/age/Timeline/预览 elapsed 全冻结，再 SetPaused(false,false)，继续验证全样本 age==Clock−slideStartClock、entry/6750/4250、无 Intro Interactive、无 SlidingOut，然后真实指针选 6 卡→Start→Battle(10波/25盆/6卡/sun50)。
3. **亚 1 倍速自然起跑**：5-2 用 Engine.TimeScale=0.25、5-1 用 0.5，从 tick0 只 await ProcessFrame（既非 seek/Step 也非 >1 倍粗帧）；要求真实出现「0-tick 帧」与「1-tick 帧」，验证首可见 UI 相位/年龄、全可见样本 age==Clock−slideStartClock、5-2 EntryClock==425、5-1 EntryClock>0 且 slideStart==EntryClock−25、预览 elapsed==SimClock 全样本、Chooser 内 Timeline/Tick 冻结。
4. **chooser 快照 Save→Continue 恢复（5-2 与 5-1）**：TimeScale=20 从 tick0 自然到 PhaseChooser/Interactive，冻结后真实 handler 选 3 卡（5-2: SUNFLOWER,FLOWER_POT,WALL_NUT；5-1: SUNFLOWER,WALL_NUT,PEASHOOTER），用生产 rt.TryCaptureMidlevelSnapshot(…, _chooserSelection) + LevelRuntime.SerializeMidlevelSnapshot + UserProfileStore.SaveMidlevelResume(profile,level,payload) 存真实 resume 槽（期望 5-2 TargetTick425/Timeline4250、5-1 TargetTick675/Timeline6750、BattleTick0、有序 ChooserSelection==3）；新建 LevelScene 同 profile 重启，检查 real Continue Game? prompt、runtime PhaseChooser、RestoredChooserSelection、UI SlidingIn age0（非 Interactive）；调用真实 HandleResumePromptPress(ContinueRect中心)；逐帧采样要求从 age0 真正滑入 ≥5 帧后 Interactive、可见帧 age==SimClock、Bungee 预览 elapsed 与 Clock 差恒定（无双计）；再选 3 卡→Start→Battle 首通 20/10 波、20/25 盆、6卡、sun50、UI None。

**该探针的实际运行状态**：仅启动一次 800×600（Tag w5r16d_probe_800，run-scratch16.ps1 -TimeoutSec 420；通过 tools.pwsh 前台调用但未把外层 run_code 的 timeoutMs 调大，默认 120000ms 到期）。到期时 parent pwsh 被截断，runner 只在 Godot 结束后才写 run.log，故 runs\w5r16d_probe_800\run.log 不存在；没有取得 R16D PASS/FAIL/SUMMARY/OBS 任何一行，也没有截图。残留的 Godot 15756/console 34136（启动 06:17:45）已由本席按 lead 指示用 Stop-Process 清理；未再跑 1280/重跑/官方以外的任何新探针。**结论：这四次新角度实测未完成、不能写成通过，也不把它当作本轮产品 FAIL。** 探针源码/SHA 留作下一轮可直接复用的起点（若要复跑，需给整个 run_code 调用至少 300000ms 预算，并先确认第一场景不挂起）。

## 3. fresh 官方双窗实跑（本席测量；相对 D:\all\项目\DSH工作区）

| 检查 | 结果 | 证据 |
| --- | --- | --- |
| 官方 R93W5M2Probe 5-2，800×600（runner 触发 Debug solution build） | exit0；**136 pass / 0 fail**；24 PNG；3947 行；44.55s | runs\w5r16data_m2_800\run.log:3159 SUMMARY；SHA256 08D5F37A9E17ECBA696D4E256641CC9FAE6D8621324F21B0A9CE42D114B90A97；build.log 4行 0 errors/242 warnings |
| 官方 R93W5M2Probe 5-2，1280×720-Wide（-NoBuild） | exit0；**136 pass / 0 fail**；24 PNG；3949 行；46.75s | runs\w5r16data_m2_1280\run.log:3167 SUMMARY；SHA256 F8E0A9699B657A8965892E3DC00B66AD83BE7A564A3DE183963AF567F503335D |
| 官方 R49W5M1Probe 5-1 边界，800×600（-NoBuild） | exit0；**144 pass / 0 fail**；VALUES **91 / 0**；37 PNG；3091 行；20.82s | runs\w5r16data_m1_800\run.log:536 VALUES、:2425 SUMMARY；SHA256 0391E59B04673C76075C27ABFC161A9E260F1801859CEA127C43648D6F847D81 |
| 官方 R49W5M1Probe 5-1 边界，1280×720-Wide（-NoBuild） | exit0；**144 pass / 0 fail**；VALUES **91 / 0**；37 PNG；3088 行；25.63s | runs\w5r16data_m1_1280\run.log:536 VALUES、:2425 SUMMARY；SHA256 78B3B34EAF56C6237A2D29EE6CD5DE4A5DAFC08C66F407BE795E0CAD4E48A1EB |

- 四份日志中 R93M2 FAIL 计数 0 / R49 FAIL 计数 0（SUMMARY fail=0）；R49 VALUES 两窗同值：pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True。
- 宽屏证据：runs\w5r16data_m2_1280\run.log:27 与 runs\w5r16data_m1_1280\run.log:27 的 WIDESCREEN attach 为 position=(133, 0) size=(800, 600) visible=(1066, 600)；800 对应 :27 visible=(800,600) position=(0,0)。
- 这两个官方探针的断言集本轮未改、未弱化（主仓 HEAD 与 R104 代码相同）；R104 新增检查、R93/R49 既有 5-2 数据/route/adv/预览/警告与 5-1 25盆/Bungee/award 断言均包含在各自 136/144 项内。本席没有把这些官方断言逐项抄作自己的 oracle，也没有在本轮重新跑 Core/golden/selftest/validate-data/capability/gates。

## 4. 数据/交互静态核对（只读；不夸大为新实测）

- 5-2 首通数据与 R15 复核一致（R15 fresh 独立 R13 数据/route/advisor 审计 24/0）：5-2 v3、roof5、chooser池34（SeedType0..33，末位 FLOWER_POT，不含 KERNEL_PULT）、required6/cap10、allowed 5型（ZOMBIE/CONEHEAD/POLE_VAULTING/BUCKETHEAD/BUNGEE）、20波 flags[9,19]、首倒计时1800、reward KERNEL_PULT、next 5-3、4列预置20盆；5-1池33（不含 FLOWER_POT）、首倒计时1800、10波 flags[9]、reward FLOWER_POT、5列预置25盆。本轮没有新发现与源不同的 data/route/advisor 项；但注意这是基于上一轮独立审计与 R104 代码未改的上下文，而非本席本轮新的 oracle 实测。
- R104 当前代码与 R15 报告所列一致（§2.1 行号）；本轮无 src/tests/tools diff，所以上一轮已验证的 R104 行为（5-1 EffectiveCutsceneTick 播种、5-2/5-1 entry+overshoot、pointer phase gate）未被后续提交改变；本轮 fresh 官方双窗仍全绿亦不支持任何回归假设。
- W5 finished-adventure replay 按 WORLD5_SCOPE/R96 deferred：本席没有把它算 PASS/FAIL；5-3..5-10、4-1 之前与 W4 旧全量未重扫。

## 5. 未做 / 限制（不写成 PASS）

- 未取得新的独立 scratch 实测结果（§2.2 已详述：探针因外层 120s 预算被截断、runner 未落 run.log；未重跑）；因此本轮的新角度验证不完整，不能把「新方法」作为充分证据，只能以 fresh 官方双窗复跑 + 只读核对作结论。
- 未跑 Core/golden/selftest/validate-data/capability/CoordinateGate/LevelIdGate；未听感（--mute）；未 CN/HD；未完成 5-2 20波通关/奖励自然流程；未在独立探针中重测 pause/store/almanac（官方/R15 旧项不作本轮新证据）。
- 未用 OS 真实鼠标/键盘（官方探针内部；本席未取得新的独立输入结果）；未测 1280 以上第三窗；未测 5-1 快照恢复结果（探针未完成）。
- 以上限制不产生新 FAIL；本席没有发现需打回的产品级新问题。本报告落盘时并行席 MECH 文件可能仍为 untracked，非本席。

## 6. 复现命令 / 证据索引

~~~powershell
# fresh official (locale-neutral r13data runner, same as R13-R15 DATA)
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r13data.ps1 -Tag w5r16data_m2_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r13data.ps1 -Tag w5r16data_m2_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r13data.ps1 -Tag w5r16data_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r13data.ps1 -Tag w5r16data_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
# round16 scratch probe (NOT completed; build only exit0; requires >120s outer budget)
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review16-data-r141\run-scratch16.ps1 -Tag w5r16d_probe_800 -Res 800x600 -TimeoutSec 420
~~~

| 关键证据（相对 D:\all\项目\DSH工作区） | 值 |
| --- | --- |
| 官方 5-2 800 / 1280 | 136/0 ×2；runs\w5r16data_m2_800\run.log:3159（SHA 08D5F37A…B90A97，3947行）；runs\w5r16data_m2_1280\run.log:3167（SHA F8E0A969…F503335D，3949行）；各24 PNG |
| 官方 5-1 800 / 1280 | 144/0 ×2、VALUES91/0 ×2；runs\w5r16data_m1_800\run.log:536,2425（SHA 0391E59B…F847D81，3091行）；runs\w5r16data_m1_1280\run.log:536,2425（SHA 78B3B34E…4E48A1EB，3088行）；各37 PNG |
| fresh build（M2 800 runner） | runs\w5r16data_m2_800\build.log：0 errors / 242 warnings /13.98s（4行） |
| 代码锚 | src\Level\LevelScene.SeedChooser.cs:203-227,438-470,827-833；src\Level\LevelRuntime.cs:366-369；src\Level\LevelRuntime.Advance.cs:134,279,546；git diff 157ca67..HEAD -- src tests tools 为空 |
| scratch（未完成、不计证据） | work\w5-m2-review16-data-r141\scratch-build.log（exit0）；src\Dev\W5Review16DataProbe.cs SHA D644ABD9…F99CE0E；run-scratch16.ps1 SHA 70A775F5…B07452；runs\w5r16d_probe_800\run.log 不存在（已中止并清理 orphan Godot） |

**最终判定：W5-M2 第十六轮数据 / 交互 / 预览席，审定 HEAD 7f5a61a（代码=157ca67），首通范围：PASS — 新 FAIL=0。** 依据为本席 fresh 官方 R93W5M2Probe 双窗各136/0、R49W5M1Probe 双窗各144/0 + VALUES91/0 与只读静态核对；本席独立新角度 scratch 探针未完成、未计 PASS 证据。未改主仓 production/test/data、未 commit；本席仓内仅新增本文件。
