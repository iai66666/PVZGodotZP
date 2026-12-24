# W5-M2 第十七轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m2-review17-data`（只读数据 / 交互 / 预览席；未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review17`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`7c34b89a4878ec65883178dd7679ec642932113f`（`7c34b89`，第16轮三席 PASS 后的 docs-only 提交）。开工 `git status --short` 为空；`git diff --name-only 157ca67..HEAD -- src tests tools` 为空，故被审代码仍为 R104 的 `157ca67`，HEAD 只增加第15/16轮 docs。
> 仓外证据根=`D:\all\项目\DSH工作区`（下文未写全路径均相对此根）；原版对照=`work\pvz_research\_src\PvZ-Portable\src`；scratch=`work\w5-m2-review16-data-r141\scratchproj`（只在仓外继续第16轮已写好的新角度探针，R17 仅改 scratch 断言/夹具）。
> 本席只读 production/test/data、未 commit；仓内只新增本文件。落盘前并行席已有未跟踪 `docs\INDEPENDENT_W5_M2_REVIEW17_MECH_R141.md`（非本席改动，未读/未改）。

## 0. 结论（先给 lead）

**PASS（本席数据 / 交互 / 预览范围，首通，HEAD `7c34b89` / 代码=`157ca67`）：未发现新的产品级 FAIL（新 FAIL=0）。**

- **fresh 官方双窗全部 exit0**：`R93W5M2Probe` 800×600 与 1280×720-Wide 各 **136 pass / 0 fail**（各24 PNG）；`R49W5M1Probe` 5-1 边界双窗各 **144 pass / 0 fail**、`R49 VALUES` 各 **91 / 0**（各37 PNG；`potCount=25`, `bungeeWaves=[5,9]`, `awardSeed=FLOWER_POT`, `savedLevel=42`, `hasFlowerPot=True`）。四跑均 `exit=0 timedOut=False`，无 FAIL 行。
- **本轮真正跑完了第16轮因外层预算截断而未取得结果的独立新角度**（仓外 scratch，真窗，seed=20261316）：**最终 800×600 与 1280×720-Wide 各 32 pass / 0 fail**。新角度是：① 5-1 首通先让 Dave 对话停留 90 帧（SimClock 大幅领先 Timeline），再用真实 Intro click handler 逐句清完 1201..1204，验 EffectiveCutsceneTick 播种 / 对齐 / 点击门 / 真选卡到 10波25盆Battle；② 亚 1 倍速自然 `Engine.TimeScale` 从 tick0 起（5-2 0.25×、5-1 0.5×，实产出大量 0-tick 帧与 1-tick 帧）；③ chooser 中途快照→真实 profile resume 槽→新 LevelScene 的 Continue Game?→真实 Continue→重新滑入→补选 3 卡→Battle（5-2 20波20盆、5-1 10波25盆）。
- **透明记录（不是产品 FAIL）**：该 scratch 首次 800 跑得 **26 pass / 6 fail**；6 条唯一 FAIL 全部是 R16 未跑过的探针断言/夹具自误（旧假设 Timeline=0、把项目/源码在 Intro 不接受的直接 `SetPaused`（DaveCanPause=false）当应成功、5-1 仍硬写 Timeline4250、TimeScale=0 时等 InBank、把 5-1 快照 Tick 硬写 675）。逐条核清后**只改仓外 scratch 探针**并整跑重跑两窗，32/0×2；所有产品断言对应的实际状态在首跑日志中已经是正确值。详见 §3.2。**未把这 6 条计作产品 FAIL，也不把未修正前的 800 日志当 PASS 证据。**
- 改动边界：主仓只新增本报告；未改 production/test/data，未 commit。全部构建/运行产物在仓外 work/runs/appdata 与 git-ignored build 目录。

## 1. 已读 / 范围 / 只读边界

- 已读：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` 全文（逐关 5-1/5-2、roof 盆/奖励/Dave、首通范围、R96 finished-adventure replay deferred）；`docs\W5_M2_R93.md`–`R104.md` 各全文（含 R94/R95/R96/R100/R101/R103 等顶部更正）；`INDEPENDENT_W5_M2_REVIEW1..16_{DATA,MECH,VISUAL}_R141.md` 逐轮标题/结论/FAIL 摘要（DATA 1–16 的最终判定与关键结果、MECH/VISUAL 1–16 的最终判定及被截断处补读，16 三席结论已读）；`W5_M1_R49..R93.md` 29份标题/结论/修法摘要。原版直读补充：`CutScene.cpp:1123-1144,1333-1346,1353-1415,1652-1694`、`LawnApp.cpp:286-304,554-561`、`Board.cpp:7708-7745`、`SeedChooserScreen.cpp:1090-1121`。
- 范围：只验 **5-2 / 5-1 / 近期改动（R104 为主）**、首通；W5 finished-adventure replay 按 `WORLD5_SCOPE`/R96 **明确 deferred**，不据此 PASS/FAIL；不重扫 4-1 之前与第四大关旧全量，不扩验 5-3..5-10。
- 开工/落盘前只读：`git status --short` 开工为空；落盘前只多出并行席未跟踪的 R17 MECH 报告。本席未改 production/test/data、未 commit，主仓只新增本文件。
- **官方 runner 口径**：使用 `work\r142-chooser-rerun-r13data.ps1`（R13–R16 DATA 同款 locale-neutral 副本，与 `work\r142-chooser-rerun.ps1` 仅差删去 `--locale/--lang` 两条 CLI 覆盖；SHA256 见 §6）。R93 探针内含 CN 段，已知默认 runner 强制 `--locale=en` 会令 CN 段假 FAIL（前期 OBS-01，非产品缺陷）；四跑均 `-Locale en`，default `--mute`、HD off、非全屏、每 tag 独立 APPDATA/LOCALAPPDATA/TEMP/profile。

## 2. fresh 官方双窗实跑（本席实测，不是引用作者/前轮数字）

| 检查 | 结果 | 证据（相对 `D:\all\项目\DSH工作区`） |
| --- | --- | --- |
| R93W5M2Probe 5-2，800×600（首跑触发主仓 Debug solution build） | exit0；**136 pass / 0 fail**；24 PNG；3940行；50.41s | `runs\w5r17data_m2_800\run.log:3159` SUMMARY；SHA256 `5B15309BCB572977A76D884D7D7406753A3C7695F2C888D219AFCE3E81236F78`；`build.log` 0 errors / 242 warnings /14.04s |
| R93W5M2Probe 5-2，1280×720-Wide（`-NoBuild`） | exit0；**136 pass / 0 fail**；24 PNG；3950行；46.34s | `runs\w5r17data_m2_1280\run.log:3167` SUMMARY；SHA256 `9656AFC9F106307888F0921CD0EBE4A735130BF679D5457177C74D84621D81E9` |
| R49W5M1Probe 5-1 边界，800×600（`-NoBuild`） | exit0；**144 pass / 0 fail**；VALUES **91 / 0**；37 PNG；3094行；20.06s | `runs\w5r17data_m1_800\run.log:536` VALUES、`:2425` SUMMARY；SHA256 `AC45ABCB056E108705AC0FBDF6B001F264137BCED00C59D81A6051FCF7F13AA4` |
| R49W5M1Probe 5-1 边界，1280×720-Wide（`-NoBuild`） | exit0；**144 pass / 0 fail**；VALUES **91 / 0**；37 PNG；3091行；26.47s | `runs\w5r17data_m1_1280\run.log:536` VALUES、`:2425` SUMMARY；SHA256 `618FAB8978D8717E659C23CFC981D94D4BF0091CA6E0A57F86CBF560E8D30A03` |

- 四份日志的唯一尾行均为 `META exit=0 timedOut=False ...`；`R93M2 FAIL` / `R49 FAIL` 行数 0。
- 宽屏证据：`m2_800` 与 `m1_800` 的 `run.log:27` 为 `WIDESCREEN attach ... position=(0,0) size=(800,600) visible=(800,600)`；`m2_1280` 与 `m1_1280` 的 `:27` 为 `position=(133,0) size=(800,600) visible=(1066,600)`。
- 两窗 R49 VALUES 同值：`pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`。
- 这两个官方探针的断言集本轮未改、未弱化；R104 的 EffectiveCutsceneTick 播种、entry 后 overshoot、pointer Phase 门检查均在各自 136 项内且日志为 PASS（见 `m2_800` `:2860-2861,2940-2941,3156-3159` 及 wide 同段）。本席未把这些官方断言逐项抄作独立 oracle。

## 3. 独立新角度实窗（仓外 scratch；此前第16轮未取得结果）

### 3.1 最终跑法与结果

scratch = `work\w5-m2-review16-data-r141\scratchproj`（R16 复制自 HEAD；本轮比对 `src` 的 .cs/.tscn 与主仓除 obj 生成物外无差异，只多 R13–R16 旧探针与 `W5Review16DataProbe`）。探针源码 `src\Dev\W5Review16DataProbe.cs`，本轮**仅在仓外**校订断言后 SHA256=`C01D3023520A20334A227050E72D2ECB4F5A4543366020B7747391EE8C13192E`（37401B）；R16 原始版备份 `...cs.r16-orig.txt` SHA256=`D644ABD98092531BC96915CC6066EF25FF35F6A62EEE9574BEB13ECA8F99CE0E`（36683B）；`.tscn` SHA=`FB4BDC403D14BFC83D378049D4DC57A607EA6DE87F4A3F8C9E68185D4653CEA9`。`dotnet build PVZGodotZP.sln`（scratch）exit0，0 errors。实窗非 headless，`DisplayServer.GetName()=Windows`；`TimeScale` 场景真实 `ProcessFrame`，没有 `SeekTo/Step` 等 helper 作弊。

| 新角度 | 800×600 关键实测 | 1280×720-Wide 关键实测 | 判决 |
| --- | --- | --- | --- |
| **A. 5-1 延迟 Dave / R104 Effective-tick**：AddChild 前 `TimeScale=1`，tick0 起只 await ProcessFrame；故意在 Dave 对话停 90 帧；真实 `HandleDaveIntroClick` 清 4 句 | wait clock 276→424，Timeline **2750→2750**，Dave msg1201；首可见 UI `tl6500 eff4000 clock806 age0 SlidingIn offY516`；首个 PhaseChooser `tl6750 eff4250 clock848 entry831 age42 (=25+17) elapsed848`；`Entry-25=806=slideStart`；无 Intro/Interactive、单次进 Interactive、无 SlidingOut/None；随后 6 张真实 pointer 选卡均 InBank（16帧/张）、无警告，真实 Start→Battle `10 waves/plan10/25 pots/sun50/cards6`、UI None、timeline10880、battleTick2 | 同序号同结果：wait clock 275→424、Timeline2750固定；首 UI clock806/tl6500/eff4000/age0；首 chooser clock848/tl6750/eff4250/entry831/age42；同 6 卡→Battle `10/10/25/50/6` | **PASS** `runs\w5r17data_s16b_800\run.log:174-180,261,1357`；1280 同号与 `:1357` SUMMARY |
| **B. 亚1倍速自然时钟**：5-2 `TimeScale=0.25`，5-1 `0.5`，从 tick0 只 ProcessFrame | 5-2: 1049样本，zeroTick=610/oneTick=438；首UI clock400/tl4000/eff4000/age0；首Chooser clock425/tl4250/age25/entry425；5-1: 825样本，zero=136/one=686；首UI clock653/tl6500/eff4000/age0；首Chooser clock678/tl6750/eff4250/age25/entry678。逐样本 `age==SimClock−slideStart` 偏移仅[0]，无 bad UI/Intro Interactive；`preview elapsed==SimClock` 全样本，Chooser Battle0 | 5-2: 1050样本 zero611/one436；首UI/Chooser 数值同上；5-1: 825样本 zero135/one687；首UI/Chooser 数值同上。全部偏移[0]、previewBad=0 | **PASS** `...s16b_800\run.log:405-409,569-573,1357`；1280 同行 |
| **C. Chooser 快照→Continue 恢复**：真实 `TryCaptureMidlevelSnapshot` + `SerializeMidlevelSnapshot` + `UserProfileStore.SaveMidlevelResume`；新 LevelScene 同 profile；真实 `HandleResumePromptPress` 点 Continue 矩形；再真 pointer 补3卡→Start | 5-2 capture `Tick425/TL4250/Battle0/selection=[SUNFLOWER,FLOWER_POT,WALL_NUT]`，prompt=true/treePaused、PhaseChooser、UI SlidingIn age0、bank3；Continue 后 15个 SlidingIn帧、age1→26、`age==Clock` 全样本、单 Enter Interactive、preview `elapsed−Clock=425` 恒定；补3卡 bank6=selection6 无警告；Battle `20 waves/20 pots/sun50/cards6`。5-1 capture `Tick777/TL6750/selection=[SUNFLOWER,WALL_NUT,PEASHOOTER]`；Continue 同型（15帧 age1→26、取景差恒=777）；补3卡后 Battle `10 waves/25 pots/sun50/cards6` | 数值同 800：5-2 capture tick425/tl4250，5-1 tick777/tl6750；两窗 Continue 后 15 SlidingIn帧/minAge1/maxAge26/aligned=true/mono；preview差分别[425]/[777]；同到 Battle 20/20/6/50、10/25/6/50 | **PASS** `...s16b_800\run.log:724,874-887,950,1113,1270-1283,1356-1357`；1280 同行 |

- 两窗 SUMMARY 行：`runs\w5r17data_s16b_800\run.log:1357` `R16D SUMMARY ... wide=0 pass=32 fail=0 completed=True`，SHA256 `8CEED5D75CADED57594D1D295A1A549E52C6A0BABC9762BCB7AB28259D2D4BF2`（1677行）；`runs\w5r17data_s16b_1280\run.log:1357` `... wide=1 pass=32 fail=0 completed=True`，SHA256 `D34399EA10D4F85CACF35B4B4093168ACD49CBC6A4784C5680683BA4B26A9548`（1679行）。两窗 `:14` 均 PASS real window：800 visible800×600/window(800,600)，1280 visible1066×600/window(1280,720)。scratch 不生成 PNG（仅日志证据）。

### 3.2 首跑 26/6 的逐条核清（全部是探针自误，未计产品 FAIL）

首跑 `runs\w5r17data_s16_800\run.log`（1683行，SHA256 `2ED6AF2A5FC265BA8F12B65B9B5C251646ACD746F635F71C4794CEE4B591E557`）`R16D SUMMARY ... pass=26 fail=6 completed=True`。日志各 FAIL 同时写 stdout+stderr，所以 grep 会有 12 行，唯一 FAIL=6（:174,179,572,573,724,1113）。逐条：

1. **`clock runs while Dave dialogue freezes Timeline` 期望 `Timeline==0`（首跑 :174）**：实际 `clock=275→423`、`Timeline=2750→2750`、同 Dave msg1201。首个等待样本（clock275）时 Timeline 已在 2750 并随后保持不变；冻结不变量是相对进入对话后的值不变，不是必为0。原断言错误；改为 `waitLast.Timeline==waitFirst.Timeline && >0`（同时仍要求 clock 增≥40、daveIdx不变）。产品实测值本就对。
2. **直接 `SetPaused(true,false)` during SlidingIn 期望成功（首跑 :179）**：调用后 `_paused` 仍为 false（`worked=False`），因为 `src\Level\LevelScene.cs:5705-5707` 只在 Intro 且 `runtime.DaveCanPause` 时允许暂停，此刻 Dave 已清完（DavePhase Off，DaveCanPause=false）；用户 ESC 分支同源门 `LevelScene.cs:4168`，而源码 `CutScene::KeyDown`（`CutScene.cpp:1686-1693`）在 Intro 只处理 Dave 推进/作弊取消、不调用暂停，`Board::KeyDown:7712-7717` 又把 Intro 的键全部交给 CutScene。故该阶段直接调用私有 `SetPaused` 不是可达 ESC 路径。**改为断言“该请求被拒（paused=false）”，报告不把它算作 pause-freeze 已测**；同时未发现实际 ESC 暂停回归。
3. **5-1 慢速测试把 Timeline 硬写 4250（首跑 :572）**：R104 已裁定 5-1 首通带 DaveShift2500，PhaseChooser 对应 **Timeline6750 / Effective4250**。实测 `tl6750 eff4250 clock678 entry678 age25`，公式 `age=25+max(0,Clock−Entry)=25` 对；是断言忘了 5-1 的 shift。改为 `expectedTimeline=is52?4250:6750`。
4. **同一慢速段 `BattleTick0 in chooser` 断言里硬写 Timeline==4250（首跑 :573）**：`previewBad=0`，唯一失败是 5-1真实 timeline6750；随 #3 改为 expectedTimeline。产品无异常。
5. **快照夹具把 `Engine.TimeScale=0` 留在选卡循环（首跑 :724、:1113 的 `p1=False`）**：真实 pointer 已被接受（日志 `LEVEL chooser pick ... bank=1..3/6`、selection 3张，`snapChooser` 已正确有序三张），但 `PickIds` 还要等飞行结束 `State==InBank`；首跑保留了 `TimeScale=0`，飞行的 chooser tick 不推进（日志显示 `flight ticks=130..155`），所以等到 `InBank` 的循环超时得到 `p1=False`。这是夹具把 TimeScale 留在0所致；把进入 Interactive 后的 TimeScale 恢复1.0 再选，修正后 `p1=True`、`InBank:16`（两窗）。
6. **5-1 快照 TargetTick 硬写675（首跑 :1113）**：自然首通5-1在 Dave 对话上的等待也计入 runtime.Tick（首跑实际790，夹具修正后777，均非675）；快照正确保存当时 live `rt.Tick` 与 TL6750，恢复目标理应等于 live tick，而不是 Timeline/10 的675。5-2仍是425。断言改为 `snap.TargetTick==rt.Tick`（即取快照前的live Tick），并保留 PhaseChooser/BattleTick0/TL6750/有序三张要求；修正后两窗过。

**结论**：首跑 6 条均属于探针旧假设/夹具，不是产品值错误；修正只改仓外 `W5Review16DataProbe.cs`（原件已备份），未改 production/test/data；修正后同一产品代码两窗各32/0完成。对第2条是**把不可达的期望改为有源码依据的拒绝断言**（覆盖弱于原设想），不冒称测过 SlidingIn 暂停冻结；其余是等价或更严的 oracle/夹具修正。

## 4. 数据 / 源码只读核对（不夸大成新实测）

- 代码自 R104（`157ca67`）后 `src/tests/tools` 零 diff，HEAD `7c34b89` 只含 R15/R16 docs，所以上轮 PASS 的 R104 行为未被后续改变；本轮官方双窗与新角度实跑重新覆盖其公开行为。R104 关键锚（只读）：`src\Level\LevelScene.SeedChooser.cs` BeginChooser 的 EffectiveCutsceneTick 播种与 PhaseChooser entry+overshoot、UpdateChooserClock 只消费 `SimulationClockTick`、pointer-down phase 门；`src\Level\LevelRuntime.cs` SimulationClockTick/ChooserEntrySimClockTick；`src\Level\LevelRuntime.Advance.cs` 自然进入 Chooser 记录 entry clock。
- 5-2/5-1 首通数据与 R15/R16 已独立核对一致：5-2 v3 roof、chooser pool34（0..33，末位 FLOWER_POT，不含 KERNEL_PULT）、required6/cap10、allowed5（NORMAL/CONE/POLE/BUCKET/BUNGEE）、20波 flags[9,19]、首倒计时1800、reward KERNEL_PULT、next5-3、4列预置20盆；5-1 pool33不含FLOWER_POT、10波 flags[9]、reward FLOWER_POT、5列预置25盆、Dave first-1201 shift2500。本轮动态实测的 pots/波数/卡数一致（§2-3）。
- **未发现新的数据/交互/预览产品级 FAIL，也没有需要打回的源码级新偏差**。上轮已声明界限（W5 finished replay deferred、5-3..5-10 pending、M3 等）未重开；未将旧失败/旧 OBS 算本轮新 FAIL。

## 5. 未跑 / 未证 / 限制（不写成 PASS）

- 未跑 Core / golden / selftest / validate-data / capability / CoordinateGate / LevelIdGate（本轮数据席只做只读审计+官方/独立真窗；官方首跑只构建 solution：0 errors）。
- 新角度 scratch 只覆盖 800×600 与 1280×720-Wide，seed=20261316；未扩 2560/HD/CN/第三窗，未做像素目检（scratch 无 PNG）、未听音频（官方/scratch 均 mute，仅状态/日志）；未自然打穿 5-2 20波或 5-1 10波到奖励结算；官方探针的现有截图本席未逐张目检。
- 第2条修正后**没有正测 SlidingIn 暂停冻结**：项目 ESC/源码在该阶段不提供暂停路径，故按“请求被拒”记录，不能写成暂停能力已验证。未新测其他暂停/失焦/Almanac/store（官方已有旧段本轮 PASS，不重述为独立新证据）。
- 只验首通；W5 finished-adventure replay 按 WORLD5_SCOPE/R96 明确 deferred，未作 PASS/FAIL 依据；不重扫 4-1 前或第四大关旧全量，不验 5-3..5-10。

## 6. 复现命令 / 证据索引

```powershell
# fresh official (locale-neutral r13data runner, same as R13-R16 DATA; prevents known CN-section runner artifact)
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r13data.ps1 -Tag w5r17data_m2_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r13data.ps1 -Tag w5r17data_m2_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r13data.ps1 -Tag w5r17data_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r13data.ps1 -Tag w5r17data_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
# independent new-angle scratch (first 26/6 is probe oracle/fixture errors, not product FAIL; corrected scratch below)
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review16-data-r141\run-scratch16.ps1 -Tag w5r17data_s16_800 -Res 800x600 -TimeoutSec 420
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review16-data-r141\run-scratch16.ps1 -Tag w5r17data_s16b_800 -Res 800x600 -TimeoutSec 420
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review16-data-r141\run-scratch16.ps1 -Tag w5r17data_s16b_1280 -Res 1280x720 -Wide -TimeoutSec 420
```

| 关键证据（相对 `D:\all\项目\DSH工作区`） | 值 |
| --- | --- |
| 官方5-2 800 / 1280 | `runs\w5r17data_m2_800\run.log:3159`（SHA 5B15309B…36F78，3940行）；`runs\w5r17data_m2_1280\run.log:3167`（SHA 9656AFC9…D81E9，3950行）；各136/0、24 PNG、exit0 |
| 官方5-1 800 / 1280 | `runs\w5r17data_m1_800\run.log:536,2425`（SHA AC45ABCB…13AA4，3094行）；`runs\w5r17data_m1_1280\run.log:536,2425`（SHA 618FAB89…0A03，3091行）；各144/0、VALUES91/0、37 PNG、exit0 |
| 主仓 build | `runs\w5r17data_m2_800\build.log`：0 errors / 242 warnings / 14.04s |
| 修正后新角度 800 / 1280 | `runs\w5r17data_s16b_800\run.log:1357`（SHA 8CEED5D7…D4BF2，1677行）；`runs\w5r17data_s16b_1280\run.log:1357`（SHA D34399EA…A9548，1679行）；各32/0 completed=True；重要行 :14,174-180,261,405-409,569-573,724,874-887,950,1113,1270-1283,1356 |
| 首跑（透明记录，不计 PASS 证据） | `runs\w5r17data_s16_800\run.log:1357`（SHA 2ED6AF2A…1E557，1683行）；26/6 completed=True；6唯一FAIL均探针自误，§3.2 |
| 探针/runner SHA | 修正 `W5Review16DataProbe.cs` C01D3023…3192E（37401B）；R16原件备份 D644ABD9…F99CE0E；run-scratch16.ps1 70A775F5…B07452；r142-chooser-rerun-r13data.ps1 B3A815B8…E84439；默认 r142-chooser-rerun.ps1 5F7C8DB6…54C746 |
| 代码锚 | `git diff --name-only 157ca67..HEAD -- src tests tools` 为空；HEAD=7c34b89a4878ec65883178dd7679ec642932113f；暂停门只读 `src\Level\LevelScene.cs:4168,5705-5707`；原版 `CutScene.cpp:1686-1693`、`Board.cpp:7712-7717` |

**最终判定：W5-M2 第十七轮数据 / 交互 / 预览席，审定 HEAD 7c34b89（代码=157ca67），首通范围：PASS — 新 FAIL=0。** 依据：本席 fresh 官方 R93W5M2Probe 双窗各136/0、R49W5M1Probe 双窗各144/0 + VALUES91/0，以及本轮真正完成的独立新角度 scratch 双窗各32/0（首跑26/6已逐条核清为探针自误，修正仅仓外scratch）。未改主仓 production/test/data、未 commit；仓内仅新增本文件。
