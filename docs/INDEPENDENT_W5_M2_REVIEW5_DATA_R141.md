# W5-M2 第五轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m2-review5-data`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review5`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`00d904fe083a2001dfc6943537e34a607e1776e3`（`00d904f`，W5-M2 R97：effective chooser profile across shop/coins + 警告 modal 键盘静默/gravebutton 按下-释放）。
> 开工 `git status --short` 为空；本席未改 production/test、未 commit；仓内只新增本报告。原版对照：`work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）；`work`/`runs` 相对 `D:\all\项目\DSH工作区`。
> 已读：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md`（§0–§2、§5–§8 的 W5 首通 / replay deferral / 5-2 / 5-1 条款）；`docs/W5_M2_R93`–`R97` 全文（含 R96/R97 回退）；`INDEPENDENT_W5_M2_REVIEW1-4` 的 DATA 全文与 REVIEW4 MECH/VISUAL 全文（REVIEW1-3 的 MECH/VISUAL 读结论/标题摘要）；`W5_M1_R49..R93` 逐份标题/结论摘要。范围按 lead：只验 5-2 / 5-1 边界 / 最近改动；不重扫 pre-4-1 与 W4 旧全量。

## 0. 结论（先给 lead）

**PASS（本席数据/交互/预览范围，HEAD 00d904f）— 未发现新 FAIL。** 第四轮两条产品级阻断/中危问题（R4-DATA-F01 / R4-MECH-01 的 W5 finished→首通回落被 SHOP→Back 撤销；R4-AUDIO-01 警告 modal 键盘 tap / 鼠标 tap 且 down 即触发）在本席 800×600 与 1280×720-Wide 两窗独立真窗探针中均复验为已修：

- finished 5-2/5-1 经**真实视口指针** SHOP→Back（0 购买）后仍 pool=34/33、cards=34/33（maxIdx=33/32）、`snapshot.AdventureFinished=false`、`snapUnlocks=34/33`、`ChooserIsFirstTimeAdventure=true`、`ChooserAdventureReplay=false`、autoPicked=0；波表仍为首通 20/10 波。随后真选 6 卡 → Start → Battle：5-2 20 波/6 卡/20 盆，5-1 10 波/6 卡/25 盆。
- **新角度（R4/R97 未覆盖）**：finished 5-2 fallback 下在真实 chooser SHOP 里**真买 PACKET_UPGRADE**（`overlay.GetItemClickRect(0)`→YES→OK，coins 1000→925，Purchases 0→1）再 Back：仍 pool=34/cards=34、snapFinished=false、firstTime=true，且 required/cap 正确变为 **7**；真选 7 张首通卡→Battle **20 波/7 卡/20 盆**。购买后的 live rebuild 没有借 `Purchases` 变化或持久化 49 unlocks 复活 pool49。
- 连续第二次 SHOP→Back 仍 pool34/cards34/未 finished；fresh 5-2 的 SHOP→Back 也保持 34/34（首通路径无回归）。
- R97 警告 modal：真实指针 **down** YES 恰新增 1 条 `sfx:gravebutton.ogg`（无 tap）且 pressed=WarningYes、仍在 SUN/idx0；**按住移出再释放** cancels（0 cue、不推进）；**同一按钮 down+up**：down 1 条 gravebutton、up 0 cue，且只有 up 才 SUN→ROOF idx1/2。Re-pick 同理；键盘 Y/N/Space/Esc/Enter（含 unknown A 吞键、两次 Enter 才确认）**每次 cue 增量 0**，Esc 不弹暂停菜单。
- 5-2 数据/route/replay deferral/advisor：独立公式重算 20 条首通预算 0 mismatch；全 Area5 opt-in=false，5-2 routed / 5-3 与 5-10 pending，5-x 仅 5-1/5-2 routed；全 5-2 fresh True Intro 6000/street preview/preview handshakes → 4250 Chooser 34 卡/req6；hover PUFF=NOCTURNAL_WARNING（官方 EN、高 50）、SPIKEWEED=NOT_RECOMMENDED_FOR_LEVEL、FLOWER_POT 无警告（高 39）；无日照无盆 6 卡 Start 得 [SUN,ROOF] 两条队列并逐条确认。
- fresh 冻结镜像基线全绿：build 0 error；Core **1957/0/0**；CoordinateGate **203 files PASS**；LevelIdGate **183 PASS**；capability **current**；validate **exit0，levels=50，crossIssues=0**；selftest **239/0**；save golden **30/0**。

| 轮次证据 | 800×600 | 1280×720-Wide |
| --- | --- | --- |
| 本席新探针 `W5Review5DataR141Probe`（真实窗口、真 `GetViewport().PushInput` 指针、真引擎 `Input.ParseInputEvent` 键盘） | exit0；**53 pass / 0 fail**；`runs/w5r5data_800b/run.log:1230` | exit0；**53 pass / 0 fail**；`runs/w5r5data_1280/run.log:1241` |
| 窗口行 | `:2` window=800x600 visible=800x600 offset=(0,0) | `:2` window=1280x720 visible=1066x600 offset=(133,0) |

**非 FAIL 观察（详见 §5）**：`LevelRuntime.cs:218-223` 构造段 `_chooserDecision = …` 连续赋值 / `Evaluate` 调用了两次（完全重复、纯函数，本席两窗实测行为无差，建议清理）；fallback 仍保留 `snapshot.Level=50 → retail=40` 的旧诊断半归一化（R4 已记，非阻断）；finished 5-1 的 `InitializeDave` 用 raw profile → 本席两窗见 `daveShift=0,introEnd=6000`（R97 报告已列，W5 replay 已 deferred，不计新 FAIL）。

## 1. 只读边界 / fresh 镜像 / 基线

- **主仓只读**：未改 production/test、未 commit；本报告是唯一由本席写入主仓的文件。开工与首轮探针期间 `git status --short` 为空；写报告时仅见另一席的 `?? docs/INDEPENDENT_W5_M2_REVIEW5_VISUAL_R141.md`（**他人并发文件，不是本席所写、未纳入本席引证**），本席未触碰。
- **仓外冻结镜像**：`work/w5-m2-review5-data-r141/scratchproj`。从上一轮镜像复制后，把 `git -C D:\all\项目\PVZGodotZP archive HEAD`（00d904f）解包覆盖；随后对 `src/tests/tools/docs` 逐文件比对：**主仓 tracked 2018 个文件 missing=0**；`LevelRuntime.cs`、`LevelRuntime.ChooserStore.cs`、`LevelRuntime.Coins.cs`、`LevelScene.SeedChooser.cs`、`LevelScene.cs`、`5-2.json` 的 SHA256 与主仓 HEAD 全同。旧轮探针文件已删；只新增本席 `src/Dev/W5Review5DataR141Probe.cs/.tscn`（仓外镜像内）。
- **冻结基线**（`work/w5-m2-review5-data-r141/run-baseline5.ps1`，全部在镜像、与主仓 HEAD 同源；日志同目录）：

| 门禁 | 实测 | 日志 |
| --- | --- | --- |
| solution build (`dotnet build PVZGodotZP.sln -c Debug`) | exit0；**0 errors**（239 warnings，既有） | `build.log` |
| Core tests | **1957 passed / 0 failed / 0 skipped** | `core.log`（通过:1957） |
| CoordinateGate | **PASS 203 files** | `coordinate-gate.log` |
| LevelIdGate | **PASS 183 files** | `levelid-gate.log` |
| capability `--check` | **current** | `capability-check.log` |
| `--validate-data` | exit0；`levels=50 ... crossIssues=0` | `validate-data.log` |
| 1-1 selftest | **239 passes / 0 failures** | `selftest-1-1.log` |
| save golden | **pass=30 fail=0**；exit0；KNOWN-REJECT 同前 | `save-golden.log` |

- **本席新探针**：`work/w5-m2-review5-data-r141/scratchproj/src/Dev/W5Review5DataR141Probe.cs`（SHA256 `6A0825BAD8E75B70F375900682A3ACF1D8E34A5F3ED02960F0A2D6A550E92165`，548 行）+ `.tscn`；runner `work/w5-m2-review5-data-r141/run-scratch5.ps1`（任务 runner 同构，仅把 `--path`/scene 指向冻结镜像与新探针；`--locale=en --lang=en`）。两次运行：`w5r5data_800b`（800×600）、`w5r5data_1280`（1280×720 -Wide）。Engine.TimeScale=0；Intro/Chooser/Battle 推进用 `rt.SeekTo` 做确定性时间推进；鼠标全走真实 `GetViewport().PushInput(InputEventMouseMotion/…MouseButton)`，键盘全走 `Input.ParseInputEvent`（非直接调 handler）。
- **首跑透明记录**：`runs/w5r5data_800/run.log` 是探针夹具自己的 cue 下标 off-by-one（把 CueLog.Count 当新 cue 的 index 取），17 pass 后抛 `Index was out of range`；已改为取前一个 count 的下标，修复后 `800b`、1280 均 53/0。**该失败是本席夹具 bug，不是产品 FAIL**；未把首跑计入结论。

## 2. R4-DATA-F01 / R4-MECH-01 复验 — R97 effective-profile 贯穿 SHOP→Back

### 2.1 R97 修复位置（HEAD 00d904f）

- `src/Level/LevelRuntime.cs:401-424` 新增唯一 `BuildEffectiveChooserProfile(SeedChooserProfile?)`：`profile.AdventureFinished && Definition.Area == 5` → `Unlocks = Definition.SeedBank.Chooser.Pool`（5-2 34 / 5-1 33）、`AdventureFinished=false`、保留 Purchases/Level/Coins/DidntPurchasePacketUpgrade；其他 profile 拷贝（W4 不变）。
- 三个 snapshot 重建入口都经它：构造器 `LevelRuntime.cs:216`；`LevelRuntime.ChooserStore.cs:32-40`（`SyncPersistedProfileAfterChooserStore`，真实 Store `Closed` 回调）；`LevelRuntime.Coins.cs:142-148`（`SyncPersistedProfileAfterDaveAnswer`）。`ChooserAdventureReplay → _chooserProfileSnapshot is { AdventureFinished: true } && Plan.Area != 5 && …`（`LevelRuntime.cs:389`）保持 Area5 硬门。
- `LevelScene.SeedChooser.Store.cs:165-190` 的 Closed 回调仍无条件 `_runtime.SyncPersistedProfileAfterChooserStore(profile)` + `ApplyChooserUpdateAfterPurchase()`；R97 修的是 runtime 采用 effective snapshot，不是绕过 store 刷新。

### 2.2 双窗实测（`R5D` 探针，真 profile 形状：Level=50、AdventureFinished=true、Unlocks=49 植物+SHOVEL、Purchases=0）

**A. finished 5-2（800b `:474 → :537`；1280 `:481 → :545`）**

- 初始 fallback（800b `:474`）：`phase=Chooser ui=Interactive pool=34 cards=34 maxIdx=33 snapFinished=False snapUnlocks=34 snapLevel=50 firstTime=True replay=False … retail=40 req=6 autoPicked=0 bank=0 … waveCount=20 budgets=20`。
- 真指针选 SUNFLOWER + FLOWER_POT（bank2）→ 真 pointer SHOP（打开 `ChooserStoreOverlay` IntroDialogue=false）→ 真实时间等 overlay interactive（waited 118/119 frames）→ 真 pointer Back（0 购买）→ 回同一 Chooser/Interactive。
- **R97 之后（`:537`，800b）**：`phase=Chooser ui=Interactive pool=34 cards=34 maxIdx=33 snapFinished=False snapUnlocks=34 snapLevel=50 snapCoins=0 firstTime=True replay=False decisionShow=True retail=40 req=6 autoPicked=0 bank=2 selection=[SUNFLOWER,FLOWER_POT] … confirmed=0 paused=False waveCount=20 budgets=20`。
  → pool/cards 不回 49；无 GATLING_PEA / WINTER_MELON / COFFEE_BEAN / MARIGOLD；snapFinished=false/unlocks34；首通 20 波 flags[9,19]（runtime budgets flags 由 `IsFlag` 复核）。**R4 的 leak 不再出现。**
- 连续第二次 SHOP→Back（`E52-7`）仍 pool34/cards34/snapFinished=false/firstTime=true/selection2；真选其余 4 张到 6 → Start 无警告（有 SUNFLOWER+FLOWER_POT）→ Confirm six → Battle `:661`：**20 波、6 卡、20 盆、sun50**；六卡均属于 pool34。
- 800/1280 的 `E52-6` 明细除 tag 外逐字相同（见两 run.log 对应行）。

**B. finished 5-1 边界（800b `:806 → :864`）**

- 初始 fallback `:806`：`pool=33 cards=33 maxIdx=32 snapFinished=False snapUnlocks=33 firstTime=True replay=False req=6 autoPicked=0 … waveCount=10 budgets=10`。
- 真选 SUNFLOWER → SHOP→Back（0 购买）后 `:864`：**`pool=33 cards=33 maxIdx=32 snapFinished=False snapUnlocks=33 firstTime=True replay=False … waveCount=10 budgets=10`**；无 FLOWER_POT / GATLING_PEA；pool 无 POT。随后选 PEASHOOTER/WALL_NUT/CABBAGE_PULT/SNOW_PEA/CHERRY_BOMB 到 6 张，Start：**无 ROOF 警告**（pool33 无 POT 卡，符合源码 `HasSeedType(FLOWER_POT)` 条件），直接首通确认 → Battle `:944`：**10 波、6 卡、25 盆、sun50**。R4 F1 的 33→49 与 R95 撤回的「finished 5-1 got roof warning」都没有回来。

### 2.3 新角度：finished 5-2 fallback 下在 chooser SHOP 真购买 PACKET_UPGRADE 再 Back（`P1..P7`）

R4 只做了 0 购买；R97 自报亦只覆盖无购买。本席用另一个 finished profile（Level50、finished=true、coins=1000、Purchases=0）走**真实购买**，专门检查 `BuildEffectiveChooserProfile` 在 `Purchases/Coins` 变化后的 live rebuild：

- `P2/P3`（800b `:1137` / `:1147`）：真 pointer 开 SHOP → page0 interactive → 真 pointer 点 `StoreScreenOverlay.GetItemClickRect(0)`（PACKET_UPGRADE）→ 确认 YES → OK 关闭对话框 → `ov.State.PacketUpgrades=1, ov.State.Coins=925, ov.Profile.Purchases=1, ov.Profile.Coins=925, !ov.HasDialog && ov.IsInteractive`（**`:1147 PASS P3`**）。
- 真 pointer Back 后（**`P4`，800b `:1159`；1280 `:1170`**）：`phase=Chooser ui=Interactive pool=34 cards=34 maxIdx=33 snapFinished=False snapUnlocks=34 snapCoins=925 firstTime=True replay=False … retail=40 req=7 autoPicked=0 bank=2 selection=[SUNFLOWER,FLOWER_POT] … waveCount=20 budgets=20 wallet=925 purchases=1 cap=7`。
  → 购买后仍 fallback（pool34/firstTime/false finished），`Purchases=1`/`required=7`/`EffectiveCapacity=7` 生效，无 pool49；选择保留。
- 在 enlarge 后的 7-slot bank 真选 7 张首通卡 → Start 无警告 → Confirm 7 → Battle `:1229 P7`：**phase=Battle, waves=20, cards=7, pots=20, sun=50**，7 卡全部 ∈ pool34。
- 注：`E52-7` 的二次往返与 `F3` 的 fresh store 往返（800b `:221`：pool34 cards34 firstTime true）也都 PASS；`F3` 证明 `BuildEffectiveChooserProfile` 的普通（非 finished）拷贝路径未破坏首通 store 刷新。

## 3. R4-AUDIO-01 复验 — 警告 modal 指针按下/移出/释放 + 键盘静默

真实 `LevelAudioBridge.CueLog` 计数（非听感；runner `--mute`）；两窗同值。以下 800b 行号，1280 对应同号（`:242-248` 等）。

| 序号 | 真输入 | 实测 | 800b 行 |
| --- | --- | --- | --- |
| M1 | 无日照/无盆 6 卡（PEASHOOTER,WALL_NUT,CABBAGE_PULT,SNOW_PEA,CHERRY_BOMB,TORCHWOOD）真 pointer Start | `SUN` idx0/queue2，官方 EN 文案，Interactive/unpaused/未确认 | `:234` |
| M2 | 真 pointer **down** YES（不松） | `pressed=WarningYes`；cues **9→10**，new=`sfx:gravebutton.ogg`（无 tap）；仍 SUN idx0 未确认 | `:235` |
| M3 | 保持按下移到 (500,520)，在该处 **up** | `pressed=None`；cues **10→10**；仍 SUN idx0；未接受/未 repick；Interactive | `:236` |
| M4 | 再次 down YES（cues 10→11，1 gravebutton）→ up YES | down 后 cue=11；**up 后 cue 仍 11**（0 cue），且此时才 SUN→ROOF idx1/2，仍 Interactive/未确认同6 | `:239` |
| M5 | ROOF 真 pointer down Re-pick → up 同一按钮 | down：pressed=WarningNo，cues 11→12，1 gravebutton；up：cues **12→12**，清 warning/queue，回 Interactive Chooser，同6、未确认、unpaused | `:241` |
| M6/K1 | 再 Start→SUN；真引擎 `Y` | SUN→ROOF idx1/2；**cueDelta=0**；Interactive/unpaused/未确认 | `:244` / `:247` |
| K2 | 真引擎 `N`（ROOF） | 清 warning/queue，回 Interactive Chooser，同6 未确认，**cueDelta=0** | |
| K3 | 无 warning 时真引擎 Space | 不确认、不暂停、Chooser 不变，cueDelta0 | |
| K4/K5 | Start→SUN 后真引擎 Space→ROOF；再真引擎 Escape | Space=YES→ROOF idx1/2（cueDelta0）；Escape=NO/Re-pick 清 warning，**paused=false**（不弹暂停菜单），cueDelta0 | |
| K6 | Start→SUN 后真引擎 `A` | 被 modal 吞；仍 SUN idx0 queue2，cueDelta0 | |
| K7/K8 | 真引擎 Enter 第一次、第二次 | 第1次 SUN→ROOF idx1/2 未确认（cueDelta0）；第2次队列耗尽才确认同6，`ChooserSelected=6`、Phase 离开 Chooser（cueDelta0；阶段 LawnLay） | `:270` |

随后 `F5`（800b `:328`）真推进到 Battle：20 波/20 plan、6 卡同序、20 盆、sun50。**R97 修复与 R96 键盘状态机同时成立**：down 的 gravebutton 恰好一条且不是 tap；up 不发声；移出取消；键盘所有接受/拒绝键 cue 数完全不变（包括最终 Enter 确认）。

原版依据：PvZ `Lawn/Widget/SeedChooserScreen.cpp:556-566`（DisplayRepickWarningDialog→LawnMessageBox BUTTONS_YES_NO）、`LawnDialog.cpp:197-234`（ButtonPress→PlaySample(SOUND_GRAVEBUTTON)；KeyDown 直接 Dialog::ButtonDepress（无 sample）→ Space/Return/y/Y=YES、Escape/n/N=NO）、`SexyAppFramework/widget/Dialog.cpp:448-461`。项目行锚：`LevelScene.SeedChooser.cs:884-893`（up 仅当 still-over 同 warning 按钮才 Accept/Repick）、`:1021-1052`（共享 Accept/Repick 已静默）、`:1058-1071`（down 命中才 pressed=WarningYes/No 并 `PlaySfx("gravebutton.ogg",-6f)` 一次）、`LevelScene.cs:4095-4100`（活动 warning 的键盘优先于 pause/chooser）。

## 4. 5-2 数据 / route / replay deferral / advisor

### 4.1 数据（D1–D5；800b `:16-20`）

- **D1 5-2 v3**：schema3 / capabilities.levelScene=true / index42 / roof rows5 playable[0,1,2,3,4] / startingSun50 / seedBank.chooser pool **34** 末位 `FLOWER_POT`、无 `KERNEL_PULT` / allowedZombies 5（ZOMBIE, CONEHEAD, POLE_VAULTING, BUCKETHEAD, BUNGEE）/ reward seeds `KERNEL_PULT` / next `5-3` / music `grazetheroof` / `waves.firstCountdown=1800`、`firstCountdownReplay=1800` / `waves.count=20`。
- **D2 预算独立重算**：本席在探针内按原版首通公式 `base = aWave/3+1`（aWave 0..19）独立构造 `[1,1,1,2,2,2,3,3,3,4,4,4,5,5,5,6,6,6,7,7]` 与 20 条 budget 的 `BasePoints` 逐项比 0 mismatch；`IsFlag` 仅 9/19；`PlainNormals` 只在旗波=min(base,8)（4、7）；全部 `IntroZombie` 空；forced：w10=5 项（含 FLAG_ZOMBIE）、w20=8 项（含 FLAG_ZOMBIE），其余 forced 空；w20 `MissingZombies`=4 且不含 ZOMBIE（CONEHEAD, POLE_VAULTING, BUCKETHEAD, BUNGEE）；`FlagWaves=[9,19]`、b[9]=4、b[19]=7。**0 mismatch**。
- **D3 5-2 intro**：`DurationTicks=8380`，camera 5 keyframes、最后 tick 6000；house `PLAYERS_ROOF`；street types `[Z_01,Z_02,Z_05,Z_03,Z_21]`（= allowed5 项目 actor 顺序）、capacity10；intro music `chooseyourseeds`；`presentation.seedBankSlots=6`、`background5.jpg`/offsetX −220；无 Dave block。
- **D4 replay deferral/route**：全部 Area5 的 `FinishedAdventureReplaySchedule=false`（optIn=[]）；`LevelSceneRoute.IsImplemented("5-2")=true`、5-3=false、5-10=false；5-x 仅 [5-1,5-2] implemented。运行期两窗相同：`ChooserAdventureReplay=false`、`ChooserIsFirstTimeAdventure=true`、首通 waveCount 20（5-2）/10（5-1）、budgets 20/10、flags[9,19]/[9]；没有 30/20 波、没有 auto-pick/Dave locked。
- **D5 5-1 边界**：pool33 无 POT、10 waves flags[9]、无 opt-in、reward FLOWER_POT、next 5-2（与 R49 的既有边界一致；本席未重跑 R49 144 项，仅数据/运行期 fallback 断言）。

### 4.2 fresh 5-2 真窗预览 / chooser / advisor

- **F1**（`:91`）：boot `phase=Intro tick=0 introEnd=6000 daveShift=0 streetSlots=10 previewHandles=10 house='R5Fresh52''s House' pool=34`；StreetSlots == StreetPreview.Count == PreviewHandles.Count =10（用 seed 20261252；不把 10 当硬夹具——finished 的 seed+1 得出 street=9，三者也一致）。`IntroEndTick=6000`、DaveShift0。
- **F2**（`:167`）：自然 `rt.SeekTo` 至 Chooser 首达 tick **4250**；Chooser UI Interactive、34 卡 == `ChooserPoolSeedIds`、`ChooserRequiredCount=6`、firstTime=true、replay=false、WaveCount20/plan20。
- **A1–A3**（`:222-224`）：真实 viewport hover：PUFF_SHROOM → `_chooserLastTooltipWarningKey=NOCTURNAL_WARNING`、文本=官方 EN `Nocturnal - sleeps during day`、rect **184×50**；SPIKEWEED → `NOT_RECOMMENDED_FOR_LEVEL`、官方 EN 文本；FLOWER_POT → warning 空、rect **111×39**。与 R94 源修（warning 高 = titleAscent9+2）一致。
- **M1**：6 张无日照无盆 的 Start 队列 = [SUN,ROOF] count2，SUN idx0；两窗一致。两窗在 fresh store 往返（F3）之后也能保持；键盘链 K1–K8 走完到 Battle（F5）见 §3。

### 4.3 额外边界

- 5-2 finished profile 同样走真 roof Intro（`phase=Intro introEnd=6000 daveShift=0 street=9 pool=34`）；不是 R93 的错误 no-intro oracle；无 auto-pick。
- 本席没有重跑作者 R93W5M2Probe / R49W5M1Probe 的官方 79/144 项；上述均为本席新探针独立断言。也不重扫 pre-4-1 / W4 旧全量；不重验 CN/HD/听感/截图。

## 5. 观察（非 FAIL，交 lead 判断）

1. **OBS-5-DATA-01（代码卫生）**：`src/Level/LevelRuntime.cs:217-223` 在抽 helper 后留下重复赋值——`effectiveChooserProfile` 算一次 `_chooserDecision`，紧接着又对同一 `_chooserProfileSnapshot` 再 `SeedChooserPolicy.Evaluate(...)` 一次。`Evaluate` 是纯函数（本席核过无 RNG/IO/日志副作用），两窗探针所有计数同值，故不是行为 FAIL；但属 R97 合并残留，建议下一轮清掉第一份。`ChooserPoolSeedIds` 等取自后一份，无差异。
2. **OBS-5-DATA-02（继承 R4 观察，非阻断）**：fallback snapshot 仍 `snapshot.Level=50` → 诊断 `decision.RetailSeedsAvailable=40`（原版首通 mLevel42 应 34 的数）；实际 `ChooserRequiredCount=6`（购买后 7）、`decisionShow=true`、池 34/33 正确。见两窗 `E52-1/E51-1` 的 `retail=40`。仅日志/诊断半归一化。
3. **OBS-5-DATA-03（范围边界，R97 已披露）**：`InitializeDave(chooserProfile, …)` 仍 use raw finished profile，因此 finished 5-1 回落时 `daveShift=0、introEnd=6000`（不是 fresh 首通带 Dave 1201 的 8500）；W5 replay 本轮已 deferred，fallback 是「首通选卡池/首通波表」语义，本席不把它计 FAIL。未验证 fresh 5-1 Dave 是否受影响（R49 双窗既有证据不在本次重跑）。
4. 本席首跑探针夹具 off-by-one 见 §1，不属产品 FAIL；修正后最终两窗日志为 `w5r5data_800b`、`w5r5data_1280`。

## 6. 新方法（相对 R93–R97 / 前四轮 DATA）

1. **首次覆盖「0 购买之外」的 chooser store 路径**：在 finished 5-2 的 W5 fallback 下，用真实 pointer 购买昂贵 PACKET_UPGRADE（YES→OK 双对话框），校验磁盘/overlay/runtime 的硬币与 Purchases、required 6→7，并确认 Back 后 fallback 仍保持 pool34/no pool49，再走 7 卡 Battle。这是对 R97 `BuildEffectiveChooserProfile` live rebuild 携带 `Purchases/Coins` 变化的独立压力。
2. **连续两次 SHOP→Back + fresh 5-2 store 往返**（前者旧轮未做；后者证明非 finished 的普通路径不被 helper 破坏）。
3. **两窗（800×600 与 1280×720-Wide）同一新探针逐项 53 PASS**：全部 mouse 经真 `GetViewport().PushInput`，键盘经真 `Input.ParseInputEvent`；两窗除 window/summary 外状态值同（对照两次 run.log）。上一轮 DATA 因时间收束只有 800b/1280 各 32/2；本轮在 HEAD 与新代码上重新一手验证。
4. **逐条 cue 计数状态机**：down YES / move-out+up / 再次 down-up / down Re-pick-up / Y / N / Space / Escape / A / Enter×2，每步读 `CueLog` 与 pressed/warning state，独立证明「down 1 gravebutton、up 0、键盘 0」，不只信作者 79/0。
5. **独立预算公式重算**：在探针 C# 内按 aWave/3+1 构造首通 base 序列，再对 20条 Budget 的 BasePoints/IsFlag/PlainNormals/IntroZombie/ForcedZombies/MissingZombies 全项断言（不是复制作者统计）。
6. 新 seed 20261252/53/54 的 fresh/ finished 路径：preview count 由 derive（10 vs 9）并核对 StreetSlots==StreetPreview.Count==PreviewHandles.Count，不把 10 写成夹具常量。

## 7. 诚实边界（未做）

- 未跑官方 `R93W5M2Probe` / `R49W5M1Probe` 作者探针（本席使用自己的新探针与冻结镜像）；未重扫 pre-4-1/W4 旧全量真窗；未自然打穿 20/10 波与奖励结算（SeekTo/确定时间推进到 Battle 即止）；未做 CN/HD、像素目检、听感、1920×1080、OS 级键鼠；未测作者 R97 提到的 shop→back 后 Dave 相关路径（5-2 无 Dave）；未测 W4 non-regression 的动态 replays。基线 Core/golden/validate/selftest 是镜像内全量跑，不冒称重跑官方探针数。
- 只读范围：主仓只新增本报告；未改 production/test、未 commit。写报告时主仓有另一席未跟踪的 `docs/INDEPENDENT_W5_M2_REVIEW5_VISUAL_R141.md`（非本席文件/未引用）。

## 8. 证据索引（相对 `D:\all\项目\DSH工作区`）

- 主仓 HEAD `00d904f`；镜像 `work/w5-m2-review5-data-r141/scratchproj`（tracked src/tests/tools/docs 2018 项 missing=0；关键来源 SHA 与主仓同）。
- 本席探针源码：`work/w5-m2-review5-data-r141/scratchproj/src/Dev/W5Review5DataR141Probe.cs`（SHA256 `6A0825BA…50E92165`）、`.tscn`；runner：`work/w5-m2-review5-data-r141/run-scratch5.ps1`；baseline driver `work/w5-m2-review5-data-r141/run-baseline5.ps1`。
- **800×600**：`runs/w5r5data_800b/run.log`（1464 行；SHA256 `53196C9E9095949A35201D4D5F0BFA7D62F2FFB344823E3301DDC5B517D1B167`；SUMMARY `:1230`）。关键行：window `:2`；D1 `:16`；D4 `:19`；F1 `:91`；F2 `:167`；F3 `:221`；A1–A3 `:222-224`；M1 `:234`；M2 `:235`；M3 `:236`；M4 `:239`；M5 `:241`；M6 `:244`；K8 `:270`；F5 `:328`；E52-1 `:474`；E52-6 `:537`；E52-10 `:661`；E51-1 `:806`；E51-3 `:864`；E51-6 `:944`；P3 `:1147`；P4 `:1159`；P7 `:1229`。
- **1280×720-Wide**：`runs/w5r5data_1280/run.log`（1475 行；SHA256 `A86087AD3897D2C38B1899C63249BB4E3B3C971035932AFF3C4DA6A6CECD7E17`；SUMMARY `:1241`）。关键行：window `:2`；M2–M5 `:242/243/246/248`；E52-6 `:545`；E51-3 `:874`；P4 `:1170`。
- 首跑夹具记录（不计产品）：`runs/w5r5data_800/run.log`（17 pass；探针 cue 下标 off-by-one 抛异常；修后弃用）。
- 冻结基线日志：`work/w5-m2-review5-data-r141/{build.log,core.log,coordinate-gate.log,levelid-gate.log,capability-check.log,validate-data.log,selftest-1-1.log,save-golden.log}`（同目录）。
- 原版证据：`work/pvz_research/_src/PvZ-Portable/src/Lawn/Widget/SeedChooserScreen.cpp:556-566,610-698`；`Lawn/Widget/LawnDialog.cpp:197-234`；`SexyAppFramework/widget/Dialog.cpp:448-461`；`Lawn/Board.cpp:611-615,671-674`。
- HEAD 行锚：`src/Level/LevelRuntime.cs:216-223,389,401-424`；`src/Level/LevelRuntime.ChooserStore.cs:19-69`（`:32-40` helper）；`src/Level/LevelRuntime.Coins.cs:131-151`（`:142-148` helper）；`src/Level/LevelScene.SeedChooser.cs:884-893,1021-1082`；`src/Level/LevelScene.cs:4095-4100`；`src/Level/LevelScene.SeedChooser.Store.cs:165-243`；`src/Data/Levels/5-2.json`；`src/Data/SeedChooserPolicy.cs:216-299`；`src/Data/SeedChooserAdvisor.cs`。

**最终判定（W5-M2 第五轮数据/交互/预览，审定 HEAD 00d904f）：PASS（本席范围）— 新 FAIL 0。** R4-DATA-F01 / R4-MECH-01 / R4-AUDIO-01 对应的 R97 修复在两窗独立真窗下复验成立：finished 5-2/5-1 SHOP→Back（0 购买、连续两次、一次真实 PACKET_UPGRADE 购买）后保留首通池 34/33 与 firstTime/no pool49、首通 20/10 波；警告 modal down=1 gravebutton、up=0、移出取消、键盘静默；5-2 数据/route/replay deferral/advisor 与冻结基线全绿。仅遗留 1 条代码卫生观察（重复 Evaluate，非行为）与 2 条 R4 已披露观察。
