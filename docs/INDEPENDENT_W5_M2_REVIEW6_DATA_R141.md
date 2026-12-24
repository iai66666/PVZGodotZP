# W5-M2 第六轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m2-review6-data`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review6`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`31a53f98e41493559011e140db4be6f99a882c5c`（`31a53f9`，W5-M2 R98：删除 Start 警告出现瞬间的多余 buzzer、清掉重复 Evaluate）。
> 开工 `git status --short` 为空；本席未改 production/test、未 commit；仓内只新增本报告。原版对照：`work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）；`work`/`runs` 相对 `D:\all\项目\DSH工作区`。
> 已读：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md`（§0–§2 与 W5 首通 / replay deferral 条款）；`docs/W5_M2_R93`–`R98` 全文；`INDEPENDENT_W5_M2_REVIEW1-4` 的 DATA 结论、REVIEW5 DATA 全文；`W5_M1_R49..R93` 各轮标题/结论摘要。范围按 lead：只验 5-2 / 5-1 边界 / 最近改动；不重扫 pre-4-1 与 W4 旧全量。

## 0. 结论（先给 lead）

**PASS（本席数据/交互/预览范围，HEAD 31a53f9）— 未发现新 FAIL（新发现 0）。**

R98 的唯二 production 改动经源码对照 + 双窗真实输入独立复核成立：

- **W5M2R5-AUDIO-01（已修）**：Start pointer-down 恰播 1 条 `sfx:tap.ogg`（源 `SeedChooserScreen::MouseDown` 1007-1010 的 SOUND_TAP）；pointer-up 弹出 SUN 警告时 **0 cue**（无 buzzer/tap）；YES → 下一条 ROOF 警告出现也 **0 cue**；整个 fresh 5-2 真指针链 CueLog 恰为 `[tap, grave, grave, tap, grave, grave]`（2 次 Start down 的 tap + 4 次 modal down 的 gravebutton；**零 buzzer**；up 与键盘 0 cue）。独立键盘会话全程 CueLog 只有 3 条 tap（3 次真实指针 Start），Y/Escape/Space/N/Space/Enter 全部 0 cue。
- **保留项**：Dave-locked 银行卡点击仍 `buzzer.ogg` 一次 + FlashWarning 70/69/0（状态夹具 `CrazyDavePicked=true`、真实 viewport pointer 点 landed bank 卡，不改 production）；R97 的 modal down=gravebutton / up same-button 才触发保持；R96 键盘 Y/N/Space/Esc/Enter 语义保持。
- **R98 cleanup（已做）**：`LevelRuntime.cs:216-220` 构造段现在每个 chooser 构造只 `SeedChooserPolicy.Evaluate(...)` 一次；R97 草稿的重复赋值已删。fresh / finished-fallback / SHOP→Back 行为独立复验正常。
- **5-2 数据/route/replay deferral/advisor**：5-2 全 20 条预算逐字段独立公式 oracle **0 mismatch**；预览按 **实际 20 波 plan**（非 data types）独立重算：57 候选（36/7/4/5/5，BUNGEE 计数帽 1）→ 期望 6/1/1/1/1 = 10 槽，与 `StreetPreview.Entries`/`StreetSlots`/`PreviewHandles` 全同；advisor 34 卡 flags/tooltip 全量 oracle 0 差、5-2 与 5-1 的警告队列顺序/可用池门控正确；全 Area5 replay opt-in=false，finished 5-2/5-1 仍走首通 fallback（pool34/33、20/10 波、无 auto-pick），真实 SHOP→Back 后不回 pool49。

| 轮次证据 | 800×600 | 1280×720-Wide |
| --- | --- | --- |
| 本席新探针 `W5Review6DataR141Probe`（真实窗口、真 `GetViewport().PushInput` 指针、真引擎 `Input.ParseInputEvent` 键盘） | exit0；**47 pass / 0 fail**；`runs/w5r6data_800b/run.log`（1296 行，SHA256 `901245DC…813B`） | exit0；**47 pass / 0 fail**；`runs/w5r6data_1280/run.log`（1301 行，SHA256 `F33BBF2D…EF98`） |
| 窗口行 | `:14` window=800x600 visible=800x600 offset=(0,0) | `:14` window=1280x720 visible=1066x600 offset=(133,0) |
| 两窗 PASS 行逐字比较 | 47 行中仅 S0 的 window= 值不同（diff=1），其余 46 条 detail 完全相同 | |

**新方法亮点（相对 R98 作者探针 / 前五轮 DATA）**：R98 作者只断言 Start down/up 处 SUN 出现静默；本席把 **YES→ROOF 第二条警告出现**、Re-pick 后再 Start、整链逐条 cue 顺序、键盘整会话、以及 Dave-locked 分支也逐条钉住。5-2 预览第一次用**实际 `WaveZombiePlan` 候选**按源 `PlaceStreetZombies` 公式独立重算并逐类型/槽位比对；5-2 20 条预算第一次做**全部 13 字段 + forced/missing 序列**的独立 oracle；advisor 第一次对 pool34 **全 34 卡**做 source-set flags/tooltip oracle。新 seed 20261261，双窗同号。首跑夹具失败透明记录见 §1。

## 1. 只读边界 / fresh 镜像 / 基线

- **主仓只读**：未改 production/test、未 commit；本报告是唯一由本席写入主仓的文件。开工 `git status --short` 为空；落盘前再查见 `## main`（无其他改动）。
- **仓外冻结镜像**：`work/w5-m2-review6-data-r141/scratchproj`，由上一轮镜像复制后以 `git -C 主仓 archive HEAD`（31a53f9，`head-31a53f9.tar` 25,835,520 B）解包覆盖；旧轮探针文件已删，只新增本席 `src/Dev/W5Review6DataR141Probe.cs/.tscn`。
- **镜像一致性**：主仓 tracked 2065 文件在镜像 missing=0；shaDiff=11 全部是 `git archive` 的 LF blob 与主仓 worktree CRLF 的行尾差异（normalized 后相同，含 PVZGodotZP.sln / plants.json / 3-5.json / R69DaveResumeProbe.cs 等）；关键 `LevelRuntime.cs`/`LevelScene.SeedChooser.cs`/`5-2.json`/`R93W5M2Probe.cs` 的 SHA256 与主仓一致。`src/Data`、tests、advisor 在 00d904f..HEAD 间无 diff（HEAD 相对 R97 的 src diff 仅 R93W5M2Probe.cs +6/-1、LevelRuntime.cs +1/-4、LevelScene.SeedChooser.cs +4/-1）。
- **冻结基线**（`work/w5-m2-review6-data-r141/run-baseline6.ps1`，全部在镜像）：

| 门禁 | 实测 | 日志（同目录） |
| --- | --- | --- |
| solution build | exit0；**0 errors**（baseline 增量 0 warnings；含 probe 的 `probe-build.log` 为 0 errors / 240 warnings，既有） | `build.log` / `probe-build.log` |
| Core tests | **1957 passed / 0 failed / 0 skipped** | `core.log` |
| CoordinateGate | **PASS 203 files** | `coordinate-gate.log` |
| LevelIdGate | **PASS 183 files** | `levelid-gate.log` |
| capability `--check` | **current** | `capability-check.log` |
| `--validate-data` | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 ... crossIssues=0` | `validate-data.log` |
| 1-1 selftest | **239 passes / 0 failures** | `selftest-1-1.log` |
| save golden | **pass=30 fail=0**；exit0；KNOWN-REJECT 同前 | `save-golden.log` |

- **本席新探针**：`work/w5-m2-review6-data-r141/scratchproj/src/Dev/W5Review6DataR141Probe.cs`（682 行；SHA256 `E70FCD33DA0CA39C786F5C352D85FF074CC97D117BDF43E5FCD0EE1CC8072E05`）+ `.tscn`（`ABB51C9E886EACF008D746D4150D441DA1FDE0894396FA42F8884DDA7FF9177E`）；runner `work/w5-m2-review6-data-r141/run-scratch6.ps1`（与任务 `work\r142-chooser-rerun.ps1` 同构，仅 `--path`/scene 指向冻结镜像与前景探针；`--locale=en --lang=en`）。`Engine.TimeScale=0`；Intro/Chooser/Battle 用 `rt.SeekTo` 确定性推进；鼠标全走真实 `GetViewport().PushInput(InputEventMouseMotion/…MouseButton)`（坐标=Widescreen ContentOffset + 舞台逻辑坐标），键盘全走 `Input.ParseInputEvent`。
- **首跑透明记录（非产品 FAIL）**：`runs/w5r6data_800/run.log` 为 **46 pass / 1 fail**，唯一 FAIL 是 L1（Dave-locked 分支测试）里**本席夹具点错位置**——`CenterOfSeedId` 返回 chooser 网格中心，而卡已飞入 bank；改为点该 seed 落库后的 `X+25/Y+35`（与 REVIEW2 同法）后 `w5r6data_800b` 47/0。该次失败不是产品断言失败，未计入结论；首跑日志与 SHA256 `38B189BC…B73B13` 保留。

## 2. R98 复核（audio + duplicate Evaluate）

### 2.1 原版证据（本轮重新读）

- PvZ `Lawn/Widget/SeedChooserScreen.cpp:977-1071` MouseDown：Start/Almanac/Store 命中只 `PlaySample(SOUND_TAP)`（1007-1010）；普通卡在 MouseDown 处理；Dave-locked 银行卡 `PlaySample(SOUND_BUZZER)` + `mToolTip->FlashWarning()`（1059-1063）。
- `SeedChooserScreen.cpp:952-960` MouseUp 只 `ButtonDepress`；`OnStartButton()` 610-698 → `DisplayRepickWarningDialog`（556-566）→ `LawnApp::LawnMessageBox`（`LawnApp.cpp:690-710`：DoDialog + WaitForResult）→ `SexyAppBase::DoDialog`/`LawnDialog` 构造**无任何 PlaySample/PlayFoley**；`LawnDialog.cpp:197-199` `ButtonPress`（MouseDown）`SOUND_GRAVEBUTTON`；`LawnDialog.cpp:210-234` `KeyDown` 直接 `Dialog::ButtonDepress`（静默）；`Dialog.cpp:448-460` ButtonPress/ButtonDepress 仅回调 listener。→ R98 删掉 `TryStartChooserCheckingWarnings` 里那一条 buzzer 是正确方向。
- 项目锚（HEAD）：`src/Level/LevelScene.SeedChooser.cs:1006-1017` 不再有 PlaySfx（仅加入队列 + ShowChooserStartWarning）；`:1024-1056` Accept/Repick 共享动作已静默（R97）；`:1061-1074` 仅 pointer-down 命中 YES/NO 播 `gravebutton.ogg(-6f)`；`:863` Dave-locked `buzzer.ogg(-8f)` + flash70 保留；`:876-894` up 仅同按钮才触发。`LevelRuntime.cs:216-220` 现只有一次 Evaluate。`git diff 00d904f..HEAD -- src` 只有上述两处 production 改动 + R93W5M2Probe 断言。

### 2.2 双窗真窗实测（800b 行号；1280 的 PASS detail 逐字同，行号同至 E52-1）

| 步 | 真输入 | 800b 行 | 实测（两窗同值） |
| --- | --- | ---: | --- |
| A4 | Start **pointer-down**（不松） | 187 | cues 6→7，new=`sfx:tap.ogg`；key='' queue0；pressed=Start；Interactive/未确认 |
| A5 | Start pointer-up | 190 | cues 7→7 **upNew=[]**；key=SEED_CHOOSER_SUN_WARNING、队列2 idx0、官方 EN 文案；无 buzzer；unpaused bank6 |
| A6 | SUN 警告 YES **down** | 191 | 7→8=`sfx:gravebutton.ogg`；pressed=WarningYes；仍 SUN idx0 未确认 |
| A7 | YES up | 194 | 8→8；SUN→**ROOF idx1/2，第二条警告出现也无 buzzer**；Interactive/bank6 |
| A8 | ROOF 警告 NO **down+up** | 196 | 8→9→9（down 1 gravebutton、up 0）；pressed=WarningNo；清 warning/queue；同6 未确认未暂停 |
| A9 | 再次 Start down+up | 199 | 9→10→10（仅 down 1 tap）；SUN idx0 队列2 再现，无 buzzer |
| A10 | YES down+up | 202 | 10→11→11；ROOF idx1，未确认 |
| A11 | 最终 YES down+up | 209 | 11→12→12；队列耗尽→ConfirmChooser 同6、phase=LawnLay；warning 空 |
| A12 | 整链 CueLog | 210 | **恰为 [tap, grave, grave, tap, grave, grave]**（6 条），无 buzzer、up 无 cue |
| F5 | 真指针确认→Battle | 268 | phase=Battle waves=20/plan20 cards=6 pots=20 sun=50 |

**独立键盘会话**（另一 fresh 5-2 场景，同 seed+1；B1–B11）：`:418` B1 真指针 Start→SUN，cues 6→7 只有 1 tap；`:421` B2 真 `Y` SUN→ROOF cueDelta0；`:423` B3 `Escape` 清警告回 Interactive 且 `paused=False` delta0；`:424` B4 无警告 `Space` 不确认不暂停 delta0；`:427` B5 Start→SUN cues7→8 只 1 tap；`:429` B6 `N` 清警告 delta0；`:432` B7 Start→SUN cues8→9 只 1 tap；`:435` B8 `Space` SUN→ROOF delta0；`:442` B9 `Enter` 最终确认同6 离 Chooser delta0；`:443` B10 整会话 CueLog 只有 3 条 `sfx:tap.ogg`；`:500` B11 Battle 20 波/6 卡/20 盆/sun50。→ R96/R97 键盘语义在 R98 后保持。

**Dave-locked 保留项**（`:999` L1）：这是**状态夹具**（取一张真实指针选入 bank 的 PEASHOOTER，反射置 `CrazyDavePicked=true`，再真实 viewport pointer 点它落库后的 X/Y+25/+35；W5 replay 已 deferred，本席不声称这是 W5 fresh 的可达路径）。实测 `cues 1→2 new=[sfx:buzzer.ogg]`、flash=70→（Advance 1）69→（Advance 69）0、bank=1、selection=[PEASHOOTER]、未被取消。→ R98 只删了警告出现处的 buzzer，没有误删 Dave-locked buzzer/FlashWarning。

**重复 Evaluate 清理**：`LevelRuntime.cs:216-220` 单次 `SeedChooserPolicy.Evaluate`；`git diff 00d904f..HEAD` 删掉 3 行旧草稿。行为面：fresh 5-2 `:170`（34 卡==pool、required6、firstTime true、replay false、wave20）；finished5-2 `:645-646`（snapFinished=False snapUnlocks=34 firstTime=True replay=False req=6 autoPicked=0 wave20 budgets20）；E52-2 SHOP→Back 后仍同（`:704-705`）→ 单次 Evaluate 无行为回归。

## 3. 5-2 数据 / route / replay deferral / advisor / 预览

### 3.1 数据（D1–D5，`:16-20`）

- **D1**（`:16`）：schema3 / levelScene=true / terrain roof rows5 playable[0..4] / startingSun50 / chooser pool **34** 末位 FLOWER_POT（无 KERNEL_PULT）/ allowed 5（ZOMBIE,CONEHEAD_ZOMBIE,POLE_VAULTING_ZOMBIE,BUCKETHEAD_ZOMBIE,BUNGEE_ZOMBIE）/ reward KERNEL_PULT / next 5-3 / music grazettheroof / firstCountdown1800 / firstCountdownReplay1800 / waves.count20。
- **D2**（`:17`）**全 20 条预算 × 全字段独立 source oracle，0 mismatch**（issues=none）。oracle：`isFlag=(i%10==9)`；`base=i/3+1`；旗波 `plain=min(base,8)`、`afterFlag=int(base*2.5)-plain*Value(ZOMBIE)-Value(FLAG_ZOMBIE)`（Value ZOMBIE=1、FLAG=1）；forced = plain×ZOMBIE + FLAG_ZOMBIE；`PointsAfterMultiplier=afterFlag*1`；`introZombie=null`；仅 w19 missing=allowed 去掉 ZOMBIE（CONEHEAD,POLE_VAULTING,BUCKETHEAD,BUNGEE，次序同 allowed/TypeIndex）；`afterMissing=afterFlag-ΣValue(missing)`（w19=**-2**）；`spend=max(0,afterMissing)`（w19=0）。bases=`[1,1,1,2,2,2,3,3,3,4,4,4,5,5,5,6,6,6,7,7]`、flags=[9,19]、flagWaveEvery0、pointMultiplier1、FlagPlainZombieCap8、FlagPlainZombie ZOMBIE、FlagZombie FLAG_ZOMBIE、ZombiePool allowedZombies。
- **D3**（`:18`）：intro duration8380、camera 5 keyframes 最后 tick6000、houseLabel textKey PLAYERS_ROOF、streetZombies types=`[Z_01,Z_02,Z_05,Z_03,Z_21]`（allowed 次序）、grid5×5、capacity10、removeWhenIntroEnds true、aiEnabled false、music chooseyourseeds/fadeOutStartTick6550、seedBankSlots6、background5.jpg/offsetX -220、无 Dave block。
- **D4**（`:19`）：全部 Area5 `FinishedAdventureReplaySchedule=false`（optIn=[]）；`LevelSceneRoute.IsImplemented("5-2")=true`、5-3/5-10 false；5-x 仅 [5-1,5-2] implemented。**replay 仍明确 deferred，本席未要求 pool49/30波回放/全部图**，也未把 R98 当成 replay 功能。
- **D5**（`:20`）：5-1 pool33（无 POT）、10 waves flags[9]、无 opt-in、reward FLOWER_POT、next5-2；`src/Data` 在 00d904f..HEAD 无 diff。

### 3.2 fresh 5-2 预览 / intro（F1, F1b；新 oracle）

- **F1**（`:90-91`）：boot `phase=Intro tick=0 introEnd=6000 daveShift=0 StreetSlots=10 PreviewHandles=10 house='R6Fresh52''s House' pool=34`；`StreetSlots.Count==StreetPreview.Count==PreviewHandles.Count=10`。
- **F1b**（`:92-93`）**按实际 20 波 `WaveZombiePlan` 重算** `PlaceStreetZombies` 比例：候选总数 57、raw counts `[type0:36, type2:7, type3:4, type4:5, type20:5]`（FLAG 已剔；BUNGEE 原始出现 5 次但源计数帽=1）；`count=min(c,max(1,floor(c*10/total)))` → 期望 `[0:6/36, 2:1/7, 3:1/4, 4:1/5, 20:1/1]`，**与 StreetPreview.Entries 全等**；sum=10==Count==ActorIds.Count==StreetSlots.Count==PreviewHandles.Count；10 个 `(Column,Row)` 唯一且都在 5×5 内；Capacity10、IsDataOverride=false、TotalCandidateCount=57、CandidateTypeIndices.Count=57、无 BALLOON。→ 5-2 街景预览不是固定10、也不是只显示路障铁桶，而是来自该关真实波表。
- **D9**（`:94`）：实际 runtime 20 波 plan 非空，波内数 `[1,1,1,2,1,1,3,2,2,9,1,2,2,2,2,3,2,4,6,12]`；旗波仅 9/19 各恰 1 个 FLAG_ZOMBIE 且 ZOMBIE ≥ plain（4/7）；非旗波无 FLAG；w19 含全部 5 个 allowed 类型。
- **F2**（`:170`）：自然 `SeekTo` 首次 Chooser 在 tick **4250**；Interactive、34 卡（与 `ChooserPoolSeedIds` 逐项同）、required6、firstTime=true、replay=false、waveCount20。

### 3.3 advisor oracle（D6–D10、A1–A3）

- **D6**（`:171`）：5-2 pool34：无日照无 POT 六卡 → `[Sun,Roof]`（source 顺序，key 为 SEED_CHOOSER_SUN_WARNING/ROOF_WARNING，官方 EN 文本非空）；含 SUNFLOWER 无 POT → `[Roof]`；含 POT 无日照 → `[Sun]`；两者都有 → `[]`；实际 wave ids 无 BALLOON_ZOMBIE；**5-1 pool33（显式 available=pool33 或 null 回落 definition pool）→ 仅 [Sun]，ROOF 被 available 门控正确抑制**。
- **D7**（`:172`）**pool34 全 34 卡** `NotRecommendedForLevel` 对源集合 oracle：0 差（bad=none）。PUFF=Nocturnal、SEA_SHROOM=Nocturnal|NeedsPool、FLOWER_POT=None（屋顶不再 NeedsRoof）、SPIKEWEED=OnRoof（+ GRAVE_BUSTER=NeedsGraves、PLANTERN=NeedsFog、其他 aquatic=NeedsPool）；`TooltipWarningKey` 对 34 卡与期望（Nocturnal 优先 → NOCTURNAL_WARNING，其余非零 → NOT_RECOMMENDED_FOR_LEVEL）全同。**D7b**（`:173`）picked COFFEE_BEAN 只清 Nocturnal（PUFF→None），SPIKEWEED 的 OnRoof 保留。
- **D8**（`:174`）advisor 8 对升级纯 API：每对单独→(to,from)、带 base→null；全选 8 upgrade→8 条 Upgrade 按 source 精确顺序（ups=8 orderOk=True）。**注明：这是纯 API 断言，不是 W5 可达 replay 路径（replay deferred）。**
- **D10**（`:175`）tutorial 边界：2-1 首通无日照→含 NightSun；2-2→Sun 不含 NightSun。
- 真实视口 hover：**A1**（`:176`）PUFF_SHROOM→NOCTURNAL_WARNING，official EN "Nocturnal - sleeps during day"，tooltip rect 184×50；**A1b**（`:177`）SEA_SHROOM→NOCTURNAL_WARNING；**A2**（`:178`）SPIKEWEED→NOT_RECOMMENDED_FOR_LEVEL；**A3**（`:179`）FLOWER_POT→无 warning、rect 111×39。**F4**（`:186`）六个真指针选卡 bank6=[PEASHOOTER,WALL_NUT,CABBAGE_PULT,SNOW_PEA,CHERRY_BOMB,TORCHWOOD]（无日照无 POT，随后 A4–A12 用它）。

### 3.4 replay deferral runtime（finished fallback）与 SHOP→Back

- **E52-0**（`:569`）：finished profile（Level50/finished=true/unlocks49）boot 5-2 仍 real roof Intro：`phase=Intro introEnd=6000 daveShift=0 street=9`，无 Dave auto picks。
- **E52-1**（`:645-646`）：Chooser Interactive：`pool=34 cards=34 maxIdx=33 snapFinished=False snapUnlocks=34 snapLevel=50 firstTime=True replay=False decisionShow=True req=6 autoPicked=0 bank=0 waveCount=20 budgets=20`，flags[9,19]；无 GATLING_PEA/WINTER_MELON/COFFEE_BEAN/MARIGOLD；snapshot `AdventureFinished=false`。
- **E52-2**（`:704-705`，1280 `:711-712`）：真指针选 SUNFLOWER+FLOWER_POT → 真 SHOP → 真时间到 overlay interactive（800 waited=118）→ 真 Back：仍 Interactive、bank2 保留、**pool34/cards34 不回49**、snapFinished=False/unlocks34、firstTime=True/replay=False、waveCount20/budgets20。R97 的 effective-profile SHOP→Back 修在 R98 后仍成立。
- **E51-1**（`:852`）：finished 5-1 fallback：`pool=33 cards=33 maxIdx=32 snapFinished=False snapUnlocks=33 snapLevel=50 firstTime=True replay=False autoPicked=0 bank=0 waveCount=10 budgets=10`，flags[9]，无 POT。
- **E51-2**（`:853`）：实际 `ChooserPoolSeedIds=33` 下 advisor 对无日照六卡仅 [Sun]（无 POT → 不出 ROOF warning）。**未宣称 replay**：finished 5-1 boot 仍 `introEnd=6000 daveShift=0`（见 §4，继承 R5/R97 观察）。

## 4. 非 FAIL 观察 / 诚实边界

1. **继承观察（非 FAIL）**：finished 5-1 的 `InitializeDave` 仍用 raw finished profile → `daveShift=0,introEnd=6000`（R97 报告已列、R5 OBS-05-DATA-03）；本席两窗实测同值，未把它计新 FAIL（W5 replay deferred，fallback 不是完整 replay 语义）。fallback snapshot 仍 `snapLevel=50`（诊断半归一化，R5 OBS-05-DATA-02 的对象；本席只读 snapLevel，未另行测 retail）。
2. R98 **未** 恢复 W5 replay；本席未要求/未检查 pool49 图像完整度或 30/20 波 replay。advisor D8 的 Upgrade 仅纯 API。
3. 未重跑作者官方 `R93W5M2Probe` / `R49W5M1Probe`（本席用自建探针 + 冻结镜像，没复述作者通过数）；未重扫 pre-4-1/W4 旧全量真窗（4-1 之前与第四大关按 lead 范围不重扫）。
4. 未做 CN/HD、像素目检、听感（`--mute`，只读 CueLog 计数/序列，不是音频设备实测）、1920×1080、OS 级键鼠；未自然打穿 20/10 波与奖励结算（SeekTo 到 Battle 即止）。
5. 首跑夹具失败透明记录见 §1，不计产品 FAIL。

## 5. 新方法（相对 R98 作者探针 / 前五轮 DATA）

1. **整链逐条 CueLog 顺序**（真实视口 pointer）：用 fresh 5-2 无日照无 POT 六卡，走 Start→SUN→YES→ROOF→NO(Repick)→Start→SUN→YES→ROOF→YES→confirm，断言每步 delta 与**最终恰好 6 条顺序 [tap,grave,grave,tap,grave,grave]**；特别覆盖 **第二条警告 ROOF 出现也静默**（R98 作者只测了首条 SUN 的出现）。
2. **独立键盘会话整会话 CueLog**：Y/Escape/Space/N/Space/Enter 全走真 `Input.ParseInputEvent`，同时断言语义状态；整会话仅 3 条 tap（3 次真指针 Start）。
3. **Dave-locked 分支状态夹具**：以真实指针选卡入 bank 后反射置 `CrazyDavePicked=true`，真实 viewport pointer 点 landed bank 坐标；断言保留 buzzer.ogg 1 次 + FlashWarning 70/69/0 + 不取消。首跑点错 chooser 网格中心已修正（§1）。
4. **预览 oracle 从实际 WaveZombiePlan 重算**：57 候选逐类型计数 → BUNGEE 帽1 → `min(c,max(1,floor(c*10/total)))` → 与 Entries/StreetSlots/PreviewHandles/ActorIds/CandidateCounts 全字段比对 + 10 槽唯一且 5×5。
5. **20 条预算 × 13 字段全量独立 oracle**：base/flag/plain/forced 序列/afterFlag/pointMultiplier/afterMultiplier/intro/missing 序列/afterMissing/spend 逐项；同时 D9 检查 runtime 实际 plan（旗仅9/19、w19 全 5 类）。
6. **advisor 全池 flags/tooltip oracle（34 卡）+ 5-2/5-1 队列组合 + 可用池门控**；检查 8 对 upgrade 纯 API 与 2-1/2-2 tutorial 边界。
7. **新 seed 20261261**（非前几轮 20261225/41/49/52…）；两窗同 seed；双窗全部 47 PASS 行逐字相同（仅 S0 window 行不同）。
8. **R98 后重跑 finished fallback + SHOP→Back**：在 HEAD 31a53f9 与 cleanup 后确认 fallback 未回归（R97 修保留）。

## 6. 证据索引（除注明外相对 `D:\all\项目\DSH工作区`）

- 主仓 HEAD `31a53f98e41493559011e140db4be6f99a882c5c`；开工/落盘前 `git status --short` 空；本报告落盘后主仓仅见本席 `?? docs/INDEPENDENT_W5_M2_REVIEW6_DATA_R141.md` 与另两席并发文件 `INDEPENDENT_W5_M2_REVIEW6_MECH_R141.md`/`INDEPENDENT_W5_M2_REVIEW6_VISUAL_R141.md`（他人所写，本席未触碰、未纳入引证）。
- 镜像：`work/w5-m2-review6-data-r141/scratchproj`；`head-31a53f9.tar`；`run-scratch6.ps1`；`run-baseline6.ps1`；基线日志 `work/w5-m2-review6-data-r141/{build.log,probe-build.log,core.log,coordinate-gate.log,levelid-gate.log,capability-check.log,validate-data.log,selftest-1-1.log,save-golden.log}`。
- 本席探针：`work/w5-m2-review6-data-r141/scratchproj/src/Dev/W5Review6DataR141Probe.cs`（SHA256 `E70FCD33DA0CA39C786F5C352D85FF074CC97D117BDF43E5FCD0EE1CC8072E05`，682 行）+ `.tscn`（`ABB51C9E…FF9177E`）。
- **800×600**：`runs/w5r6data_800b/run.log`（1296 行，219,016 B，SHA256 `901245DC124CF10A1D2BC823F5B2F56AA88A481082D229CE598E18085A6D813B`；SUMMARY `:1002`）。关键行：window `:14`；D1–D5 `:16-20`；F1 `:90-91`；preview oracle `:92-93`；D9 `:94`；F2 `:170`；D6 `:171`；D7 `:172`；D7b `:173`；D8 `:174`；D10 `:175`；A1–A3 `:176-179`；F4 `:186`；A4 `:187`；A5 `:190`；A6 `:191`；A7 `:194`；A8 `:196`；A9 `:199`；A10 `:202`；A11 `:209`；A12 `:210`；F5 `:268`；B1 `:418`；B2 `:421`；B3 `:423`；B4 `:424`；B5 `:427`；B6 `:429`；B7 `:432`；B8 `:435`；B9 `:442`；B10 `:443`；B11 `:500`；E52-0 `:569`；E52-1 `:645-646`；E52-2 `:704-705`；E51-1 `:852`；E51-2 `:853`；L1 `:999`。
- **1280×720-Wide**：`runs/w5r6data_1280/run.log`（1301 行，219,356 B，SHA256 `F33BBF2D8A7B1EA0E813E21C3F5123EA28D91889F905BEB177157C7469FDEF98`；SUMMARY `:1009`）。window `:14`=1280x720 visible1066x600 offset(133,0)；B 组与 800b 同号行；E52-2 `:711-712`；E51-1 `:859`；E51-2 `:860`；L1 `:1006`。**两窗 47 条 PASS detail 逐字相同，仅 S0 的 window= 不同。**
- 首跑夹具记录（不计产品 FAIL）：`runs/w5r6data_800/run.log`（46 pass/1 fail L1；点错 bank 坐标；217,677 B，SHA256 `38B189BC71181F18599F145A36D9192422283CDEB35B77A48FB12D11F4B73B13`）。
- 原版证据：`work/pvz_research/_src/PvZ-Portable/src/Lawn/Widget/SeedChooserScreen.cpp:556-566,610-698,952-960,977-1071`；`Lawn/Widget/LawnDialog.cpp:197-199,210-234`；`SexyAppFramework/widget/Dialog.cpp:448-460`；`LawnApp.cpp:690-710`；`Lawn/Board.cpp:576-598,600-797,9048-9080`；`Lawn/CutScene.cpp:496-592`；`Lawn/Plant.cpp:5081-5136`。
- HEAD 行锚：`src/Level/LevelRuntime.cs:216-220`（单次 Evaluate）；`src/Level/LevelScene.SeedChooser.cs:1006-1017`（R98 删 buzzer+源注释）、`:1024-1056`（共享静默 Accept/Repick）、`:1061-1074`（down gravebutton）、`:858-867`（Dave-locked buzzer 保留）、`:876-894`（up same-button）；`src/Data/SeedChooserAdvisor.cs:114-207`（flags/警告 oracle 对照）；`src/Data/StreetPreviewInterpreter.cs:90-188`（预览 entries）；`src/Data/Levels/5-2.json`（无 opt-in）；`src/Data/Levels/5-1.json`。

**最终判定（W5-M2 第六轮数据/交互/预览，审定 HEAD 31a53f9）：PASS — 未发现新 FAIL（0）。R98 的警告出现静默（去掉多余 buzzer）、Start down 单 tap、Dave-locked buzzer 保留、重复 Evaluate 删除均经双窗真实输入/源码对照/独立 oracle 复核；5-2 数据/预览/advisor/replay-deferral fallback 与 5-1 边界保持。未改 production/test、未 commit，仓内仅新增本报告。**
