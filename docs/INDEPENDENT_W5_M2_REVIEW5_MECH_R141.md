# W5-M2 第五轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m2-review5-mech`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review5`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`00d904fe083a2001dfc6943537e34a607e1776e3`（`00d904f`，R97 第4轮修复）。开工 `git status --short` 为空；落盘时只多出另两席未跟踪的 REVIEW5 DATA/VISUAL 报告，production/test 未被本席改动，未 commit；仓内只新增本文件。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。`work`/`runs` 均相对 `D:\all\项目\DSH工作区`。
> 已读：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` 的 5-2/5-1、首通/replay deferral 与 §3.3 音频/警告相关段；`W5_M2_R93.md`..`R97.md` 全文；`INDEPENDENT_W5_M2_REVIEW1..4_{MECH,DATA,VISUAL}_R141.md`（4轮三席，MECH 全读，DATA/VISUAL 结论与关键段）；`W5_M1_R49..R93.md` 全部标题+结论并抽读 R49/R93 等关键段。
> 范围：只验 5-2 / 5-1 边界 / R93-R97 近期改动与 warning/audio 全链；不重扫 pre-4-1 与 W4 旧全量；W5 finished replay 按 R96/W5_SCOPE 明确 deferred（不要求 pool49 回放/全部图）。

## 0. 结论（先给 lead）

**FAIL（机制/音频席，HEAD 00d904f）— 1 个新 FAIL（音频偏差，低–中）：**

| 编号 | 级别 | 缺陷 | 直接证据 |
| --- | --- | --- | --- |
| **W5M2R5-AUDIO-01** | 低–中（只影响声音，不影响状态机） | **5-2 选卡 Start 触发任一警告时，警告框“出现”的瞬间多播一条 `sfx:buzzer.ogg`。** 原版 `SeedChooserScreen::OnStartButton` 的 `DisplayRepickWarningDialog → LawnMessageBox/LawnDialog` 全程没有任何 PlaySample（原版该路径只有鼠标按下按钮的 SOUND_GRAVEBUTTON；键盘 ButtonDepress 静默），SOUND_BUZZER 在选卡器只在 Dave-locked 点击（1061）出现。项目在 R93 起于 `LevelScene.SeedChooser.cs:1009` 的 `decisions.Count>0` 分支播 buzzer。 | §1；独立双窗 CueLog：Start down `sfx:tap.ogg`（源 SOUND_TAP，对）→ up 进入警告时新增 **`sfx:buzzer.ogg`**（源没有）；`runs/r5mech_indep_800/run.log:841`、`runs/r5mech_indep_1280/run.log:851` |

**R97 的两项修复经独立动态复验 PASS：**

- **W5M2R4-MECH-01（SHOP→Back 后 W5 finished→首通回落丢失）已修**：`BuildEffectiveChooserProfile` 成为构造器 / chooser-store 同步 / Dave-answer 同步的唯一入口（`LevelRuntime.cs:216,401-428`；`LevelRuntime.ChooserStore.cs:32-40`；`LevelRuntime.Coins.cs:142-150`）。本席用**更真实的 finished 形状 Level=50 + Purchases=2 + Coins=1234** 走**两次**真实 SHOP→Back：5-2 pool 34→34→34、snapshot finished=false/Unlocks34/Purchases2/Coins1234、required=8、firstTime=true、replay=false、auto0；选满 8 卡确认进 Battle，仍 **20 波/flags[9,19]/base9=4**。finished 5-1：33→33→33、required=6、选 6 张有日照无 pot 无 ROOF 警告、Battle **10 波/flags[9]**。800×600 与 1280×720-Wide 同值（§2.1）。
- **W5M2R4-AUDIO-01（警告 modal 键盘多播 tap / 鼠标 tap 代替 gravebutton）已修**：鼠标 YES/NO **down 播恰一次 `gravebutton.ogg`**、up 不再播音、仅当 up 仍在**同一按钮**才 Accept/Repick；**跨按钮结束（YES 按下、NO 松开）不触发任何动作**（与源 WidgetManager::MouseUp→mLastDownWidget+mIsOver 一致）；键盘 Y/N/Space/Esc/Enter/KpEnter **CueLog 全部不变**、不暂停、队列/未确认/最终确认均正确；**按住 YES 时键盘 Esc Repick 后再在 YES 松开**不再确认（新边界，PASS）。800/1280 同值（§2.2）。

| 本席 fresh 检查 | 结果 | 证据 |
| --- | --- | --- |
| `dotnet test ...Core.Tests`（主仓 HEAD，--no-build） | **1957 passed / 0 failed / 0 skipped** | `work/w5-review5-m2-mech-r141/core.log` |
| 官方 `R93W5M2Probe` 800×600，**不传 --locale**（profile 语言） | **79 pass / 0 fail**，exit0 | `runs/r5mech_official_800/run.log:1183` |
| 官方 `R93W5M2Probe` 1280×720-Wide，同 dll | **79 / 0**，exit0 | `runs/r5mech_official_1280/run.log:1191` |
| 官方 `R49W5M1Probe` 5-1 边界 800×600 | **144 pass / 0 fail**，VALUES 91/0，25 盆、reward FLOWER_POT | `runs/r5mech_r49_800/run.log:536,2425` |
| 本席独立 scratch 探针（新写 `W5M2Review5MechProbe`，新 seed 20261301/302/303）800×600 | **28 pass / 1 fail**（唯一 fail=C4 上述新缺陷） | `runs/r5mech_indep_800/run.log:881`（FAIL :841） |
| 同上 1280×720-Wide | **28 / 1**（同一条） | `runs/r5mech_indep_1280/run.log:891`（FAIL :851） |
| 构建（runner 内 `dotnet build PVZGodotZP.csproj -c Debug` 主仓） | exit0，0 errors | `runs/r5mech_official_800/build.log` |

## 1. 新 FAIL：W5M2R5-AUDIO-01 — 警告框出现时多播 buzzer（源无此调用）

### 1.1 项目代码（HEAD 00d904f）

- `src/Level/LevelScene.SeedChooser.cs:995-1018` `TryStartChooserCheckingWarnings()`：算出 `decisions = EvaluateStartButtonWarnings(...)`；**`decisions.Count > 0` 分支内第 1009 行 `_audio.PlaySfx("buzzer.ogg", -8f);`**，然后才 `ShowChooserStartWarning(decisions[0])`。即：每次点 Start 会弹≥1 条警告时，警告**刚出现**就响一声 buzzer（不是点击 Dave 锁卡，也不是按钮按下声）。
- 该行 **不是 R97 引入**：`git blame -L 1003,1012 src/Level/LevelScene.SeedChooser.cs` → `14257f2`（R93，W5-M2 首实现），R95 改为队列后仍在同一分支；R96/R97 只改键盘/音频时没动它。属于本轮 W5-M2 新警告 UI 的音频，**仍在本次机制/音频复验范围**（G3 “每个行为逐项列原版声音调用，无音效也须写源函数没有调用；漏一个都算 bug”）。
- R97 去掉的是 `AcceptChooserWarning/RepickChooserWarning` 里的 tap；**警告首次出现**这条 buzzer 是另一条，二者独立（R4-AUDIO-01 只修前者）。

### 1.2 原版证据（逐行；警告出现路径静默）

- `PvZ/Lawn/Widget/SeedChooserScreen.cpp:556-566` `DisplayRepickWarningDialog`：只调 `mApp->LawnMessageBox(DIALOG_CHOOSER_WARNING, "[DIALOG_WARNING]", msg, "[DIALOG_BUTTON_YES]", "[REPICK_BUTTON]", BUTTONS_YES_NO)`，无 PlaySample。
- 同文件 `:610-698` `OnStartButton`：全部是 `if (!DisplayRepickWarningDialog(...)) return;` 顺序链（614/632/637/646/651/658/666/674/682/688-696），最后 `CloseSeedChooser()`；**整函数无任何 PlaySample/PlayFoley**。
- `PvZ/LawnApp.cpp:690-710` `LawnMessageBox`：`DoDialog(...)`（712-725）→ `NewDialog`（1048）建 LawnDialog，SetFocus，WaitForResult；该段无 PlaySample。`PvZ/Lawn/Widget/LawnDialog.cpp:197-207`：唯一播样本处是 `ButtonPress → PlaySample(SOUND_GRAVEBUTTON)`；`210-234 KeyDown → Dialog::ButtonDepress` 静默。`Dialog.cpp`/`ButtonWidget.cpp` 无 PlaySample（已 grep）。
- 全源码 `SOUND_BUZZER` 调用点：`SeedChooserScreen.cpp:1061`（Dave-locked 卡点击，项目已有且 R94 起带 FlashWarning，源对）、`Board.cpp`/ `SeedPacket.cpp`/ `GameSelector.cpp` 各处（均非 OnStartButton/warning）；**OnStartButton/警告框没有 buzzer**。
- 原版鼠标按下 Start：`SeedChooserScreen.cpp:1005`（`mStartButton->IsMouseOver() → PlaySample(SOUND_TAP)`）→ 项目 down 的 `tap.ogg` 对（本席 C3）；随后 MouseUp → ButtonDepress(Start) → OnStartButton → 弹警告：**无任何新样本**。项目却多出 buzzer。

### 1.3 本席独立动态复现（两窗同值）

探针 `W5M2Review5MechProbe`（scratch 仓外，见 §6）：fresh 5-2（Level42 未 finished，pool34，seed 20261303），真指针选 6 张无日照无 pot（[PEASHOOTER,WALL_NUT,CABBAGE_PULT,SNOW_PEA,CHERRY_BOMB,SQUASH]）→ 记录 `rt.Audio.CueLog`：

| 步骤 | 本席实测 CueLog | 源应有 | 结果 |
| --- | --- | --- | --- |
| Start pointer-down | count 6→7，new `[sfx:tap.ogg]` | SOUND_TAP | PASS（C3，:838） |
| Start pointer-up 后（警告 SUN 出现、queue2、key=SUN/index0、Chooser/Interactive/unpaused/unconfirmed、官方 EN 句 `You haven't chosen any sun producing plants, are you sure you want to continue?`） | count 7→**8**，new `[sfx:buzzer.ogg]` | **无样本** | **FAIL（C4，:841）** |
| 警告 YES down | 8→9，new `[sfx:gravebutton.ogg]` | SOUND_GRAVEBUTTON | PASS（C6，:844） |
| YES up（SUN→ROOF index1，仍 Chooser/Interactive/unconfirmed） | 9→9 无新 cue | 无 | PASS（C8，:848） |
| ROOF NO down/up（同按钮） | 10→11 gravebutton，再 11→11；回 Interactive、同6、未确认、paused=false | gravebutton on down only | PASS（C9/C10，:849/:851） |
| 键盘 Y/N/Space/Esc/Enter/KpEnter | 全部 cue 不变（如 Y 14→14，Esc 16→…→16，最后 Enter 21→21） | ButtonDepress 静默 | PASS（C11-C15，:856-879） |
| 800↔1280-Wide | 同一 FAIL、同一 cue 序列/数值 | — | 两窗一致 |

说明：官方 `R93W5M2Probe` 的 R97 音频断言全部从“警告已显示之后”的 cue 数起测（如 $cues=8→9$），没有断言 Start up→警告出现这段新增量；所以 79/0 不能排除本缺陷（作者自测也没有覆盖 warning 出现的那声）。

### 1.4 影响 / 修法建议（供制作）

- 影响：每次会弹 Start 警告的 5-2 选卡点击，玩家在对话框出现瞬间多听一声 buzzer（源静默）。只多声音、不改状态机/队列/确认；属可复现的音频还原偏差，按 G3 是 FAIL（级别低–中，仅阻断“零新问题”判定）。
- 修法：删掉 `LevelScene.SeedChooser.cs:1009` 的 `_audio.PlaySfx("buzzer.ogg", -8f)`（只删这一行；**Dave-locked 分支 :863 的 buzzer 要保留**）。加真窗 CueLog 回归：fresh 5-2 无日照/无 pot 选 6 张 → Start down 增量恰 `[sfx:tap.ogg]`，up 后 `CueLog` 不再增，警告 key/queue 正确；并保留 R97 的 gravebutton down/up、键盘静默断言。改后重新三审全部席位。

## 2. R97 修复的独立动态复验（PASS）

### 2.1 W5M2R4-MECH-01 — 有效 chooser profile 统一入口：PASS（两窗）

- 静态：`LevelRuntime.cs:216` 构造先 `_chooserProfileSnapshot = BuildEffectiveChooserProfile(chooserProfile)`；`:401-428` helper：`profile.AdventureFinished && Definition.Area==5` → `Unlocks = seedBank.chooser.Pool`（5-2 34/5-1 33）、`AdventureFinished=false`，保留 Purchases(夹 0..4)/Level/Coins/DidntPurchasePacketUpgrade；其它 profile 只拷贝。`LevelRuntime.ChooserStore.cs:32-40` 与 `LevelRuntime.Coins.cs:142-150` 均改为调用同一 helper。`ChooserAdventureReplay` 仍带 `Plan.Area != 5` 门（:389-390）。
- **本席独立探针**（不复用作者断言；新 seed/新 profile 形状；真 `HandleChooserPointerDown/Up` 点 SHOP，`DevAdvanceTicks` 到 Store interactive，真 `HandleStorePointer` down/up 点 Back）：

  **A. finished 5-2：Level=50、finished=true、Unlocks=49 植物+SHOVEL=50、Purchases=2、Coins=1234**
  - A2（:163）：初始 Chooser/Interactive，pool=34（含 FLOWER_POT、无 GATLING_PEA），snapshot `finished=False unlocks=34 level=50 purchases=2 coins=1234`，required=8（=6+2），firstTime=true，replay=false，auto=0，cards=34。
  - **A3/A4（:219/:275）**：两次真 SHOP→Back（0 购买）均 `opened=True interactive=True openAfter=False`，`pool=34->34 same=True`、`cards=34 maxIdx=33`、snapshot 仍 `finished=False unlocks=34 purchases=2 coins=1234`，required 仍 8，auto=0，bank/selection 保留。
  - A5/A6/A7（:285/:292/:350）：真实指针选 8 张（含 SUNFLOWER+FLOWER_POT）→ ClickStart **无警告**确认 → LawnLay → Battle：`waves=20 plan=20 budgets=20 flags=[9,19] base9=4`、无 introZombie、!ChooserAdventureReplay。**不是 30 波**。
  **B. finished 5-1：Level=50、finished=true、Purchases=0、Coins=0**
  - B1（:493）：初始 pool=33（无 FLOWER_POT）、snapshot finished=false/unlocks33、required6、firstTime=true、auto0、cards33。
  - **B2/B3（:549/:605）**：两次真 SHOP→Back 后 pool=33→33→33、maxIdx32、snapshot finished=false/unlocks33、required6、auto0、selection 保留。
  - B4/B5（:619/:686）：真选 6 张有日照无 pot → ClickStart **无 ROOF 警告**（pool33 无 pot）直接确认 → Battle `waves=10 plan=10 budgets=10 flags=[9]`、!replay。
  - 800 与 1280-Wide 的 A/B 数值逐项相同。
- 官方探针同结论（两窗）：`r5mech_official_800/run.log:609,655-668,739,1041,1087-1100,1181`；`..._1280/run.log:609,662-675,746,1048,1095-1108,1189`。证明 R4 的“SHOP→Back 无购买把 34/33 变 49、firstTime 变 false、8 张 dataOnly 卡复活”不再成立；也验证了 R97 未把 Purchases/Coins 清零（作者只用 Purchases=0）。

### 2.2 W5M2R4-AUDIO-01 — 警告 modal 键盘静默 / 鼠标 gravebutton down-up：PASS（两窗）

- 静态：`LevelScene.SeedChooser.cs:1058-1071` `HandleChooserWarningDialogPress` 命中 YES/NO → 记 `WarningYes/WarningNo` 并只在该 down `PlaySfx("gravebutton.ogg",-6f)`；`:1015-1053` Accept/Repick 已无 PlaySfx；`:876-894` `HandleChooserPointerUp` 先清 pressed，仅当 `_chooserUiPhase==Interactive` 且 up 在**同一按钮矩形**才 Accept/Repick；`:1076-1082` `HandleChooserWarningKey`（Y/Space/Enter/KpEnter→Accept，Esc/N→Repick）无音；`LevelScene.cs:4093-4100` 警告键优先于暂停/chooser ESC/Space/Enter。
- 动态（C6-C15，见 §1.3 表）：YES/NO down 恰一条 `sfx:gravebutton.ogg`、无 tap；up 无新 cue；**按 YES 拖到 NO 松开**（C7）与**按 NO 拖到 YES 松开**（C9）均不 Accept/Repick、pressed 归 None、警告不变、无新 cue（与 `WidgetManager.cpp:570-600` MouseUp 只送 mLastDownWidget；`MouseDrag` 654-690 进入 leave 使 mIsOver=false；`ButtonWidget.cpp:278-295` MouseUp 需 mIsOver&&hasFocus 一致）；键盘 Y/N/Space/Esc/Enter/KpEnter **CueLog 全不变**、无暂停、队列/未确认/最终确认正确；C13 新边界（按住 YES 时 Esc Repick，再在 YES 松开）不确认、仍 Chooser/Interactive、confirmed0、pressed None、无多 cue；C15 未知键 A 被吞、KpEnter=YES、Enter 最后一条才 Confirm。
- 官方探针 R97 断言两窗均 PASS：`..._800/run.log:189-196,435-461`；`..._1280/run.log` 同行号。

### 2.3 R96/R97 其它静态核对（无新问题）

- `ChooserAdventureReplay` Area5 门仍在；`5-2.json` 无 `finishedAdventureReplaySchedule` opt-in（scratch 与主仓 hash 同，数据未动）；W5 构造仍走首通波表（A7/B5 实测 20/10 波）。
- `LevelRuntime.Coins.cs:142-150` 走同一 helper（W5 无 Dave 自动路径，未作为可达 UI 复现；静态与构造/商店一致）。
- R97 未改 advisor/数据/其它关卡，故 R93-R96 已通过的警告队列/文案/wrap/FlashWarning 未重验全量，仅由官方 79/0 与独立 C1-C15 复核链关键路径。

## 3. 观察项（非 FAIL，不计入判定）

1. `src/Level/LevelRuntime.cs:216-223` **重复求值**：R97 加入 `var effectiveChooserProfile = _chooserProfileSnapshot; _chooserDecision = ...effectiveChooserProfile...` 后，紧接着原 `_chooserDecision = ... _chooserProfileSnapshot ...` 仍在，构造 chooser 时 `SeedChooserPolicy.Evaluate` 被调用两次（同对象同参数）。`Evaluate` 纯函数、无 RNG/日志副作用（已 grep 确认），**无行为差异，不计 FAIL**；建议删 217-220 或 221-223 其中一段（该重复是 R4 review 已预读到的 R97 草稿痕迹）。 
2. **fallback snapshot 的 Level 仍为持久化值 50**（A2/A3：level=50，与 R4 DATA 记录一致）；`RetailSeedsAvailable` 因 Level50 为 40，但默认 UnlockCount 的 required 来自 EffectiveCapacity（本席实测 required=8/6 正确），只是诊断字段；不作为 FAIL。若 scope 要完全首通归一化，可在 helper 中改 Level 为 Definition.Index；不在本轮要求。
3. R97 报告自述 `InitializeDave(raw chooserProfile)` 仍用原始 finished profile（finished5-1 fallback 跳过 Dave1201）——R4 已列为观察、R97 未改；本轮未扩跑 Dave 听感，沿用观察不升级 FAIL。
4. 任务 runner `work\r142-chooser-rerun.ps1` 仍无条件传 `--locale=en --lang=en`；会覆盖官方探针里的 CN profile 段（R4 VISUAL 的 OBS-01，非产品缺陷）。本席用仓外 runner 副本不传 locale 才得 79/0；引用官方 79/0 时按此口径。

## 4. 新方法（相对 R93-R96 与前三轮）

1. **更真实的 finished 形状 + 两次 SHOP→Back + 非零 Purchases/Coins**：Level=50、全部 49+SHOVEL、Purchases=2、Coins=1234；验首通回落快照保留 Purchases/Coins 且 required=8、完整选 8 卡进 Battle（作者探针仅 Level42/41、Purchases0、一次往返、6 卡）。
2. **warning modal 的“按下后拖到另一按钮松开”**（YES→NO 与 NO→YES 两个方向）：按源 ButtonWidget/WidgetManager 的 mIsOver/最后按下 widget 规则独立推导期望（不复制作者“release outside”单一场景）；两窗顺带验证下一击仍可正常。
3. **按住 YES 时用键盘 Esc Repick 再松开 YES**：验证 pressed 残留不会在键盘关框后误确认（C13 新边界，PASS）。
4. **警告“出现瞬间”的 CueLog 差分**：此前所有轮从警告已显示后的 cue 数起测，本席把 Start down/up 两段拆开比源 → 抓到遗留的额外 `sfx:buzzer.ogg`（W5M2R5-AUDIO-01）。新 seed 20261301/302/303。
5. 独立 probe 的期望全部由本席按源重写（不调用作者 probe 断言）；官方 probe 与 R49 仅作旁证复跑，不用作者日志替代。

## 5. 证据索引

相对 `D:\all\项目\DSH工作区\work\w5-review5-m2-mech-r141`（无特别说明）：

| 证据 | 路径 / 值 |
| --- | --- |
| 本席 runner（无 locale；可指定 -Project/-Scene） | `run-official.ps1`（主仓只读跑官方；scratch 加 `-Project ...\scratchproj`） |
| fresh scratch 镜像 | `scratchproj`（从主仓 HEAD 00d904f 复制，排除 .git/work/build 等；src/Level 关键4文件+5-2.json 与主仓 SHA256 同；只额外加本席探针） |
| 本席独立探针 | `scratchproj/src/Dev/W5M2Review5MechProbe.cs`（SHA256 3D0C1E87873C776BB47A5D72DDDE97B0A3160C8CE7AFC795211897B1C5318D5B）+ `.tscn` |
| 独立 800 日志 | `runs/r5mech_indep_800/run.log`（881 行；:841 FAIL C4，:881 SUMMARY 28/1；SHA256 25D03437585078DA95E2DC06E3BA84E3DEE7984A9BBB835690A229AD524D76D5）；关键 PASS 行 :17 A0，:163 A2，:219/:275 A3/A4，:285/:292/:350 A5-A7，:493/:549/:605/:619/:686 B1-B5，:838 C3，:841 C4 FAIL，:844 C6，:845 C7，:848 C8，:849 C9，:851 C10，:856-879 C11-C15 |
| 独立 1280-Wide 日志 | `runs/r5mech_indep_1280/run.log`（891 行；:851 FAIL C4，:891 SUMMARY 28/1；SHA256 069819C9C0B38E685B770150D035181FA45D951F6F32F02FC57A6197E0260979） |
| 官方 R93W5M2 800 / 1280 | `runs/r5mech_official_800/run.log`（:1183 SUMMARY 79/0；SHA256 72F44B402DBB50BDDF2A72DE72891F34886A7354208133A47D92DFA45801AFE7）；`runs/r5mech_official_1280/run.log`（:1191 SUMMARY 79/0；SHA256 2F69A548F85266B759832A4C089CC34E63FF3522BADE43AF6E3EBF3114A31F8E） |
| 官方 R49 5-1 800 | `runs/r5mech_r49_800/run.log`（:536 VALUES 91/0；:2425 SUMMARY 144/0；SHA256 47C8698F32987F794AE0678C7D12A953B5D9F8E2AF364D45EE219B7F6B85CDA6） |
| Core | `core.log`（1957 passed / 0 failed） |
| 截图（本席） | `runs/r5mech_indep_800/*.png` 与 `..._1280/*.png`（a_shopback_、b_shopback_、c_sun_warning、a_battle_finished52、c_after_keyboard_confirm） |
| 构建 | `runs/r5mech_official_800/build.log`（0 个错误） |
| 原版锚点 | `PvZ/Lawn/Widget/SeedChooserScreen.cpp:556-566,610-698,1005,1061`；`LawnApp.cpp:690-725,1048`；`LawnDialog.cpp:197-207,210-234`；`ButtonWidget.cpp:278-295`；`WidgetManager.cpp:570-600,654-690` |
| 主仓锚点 | `src/Level/LevelScene.SeedChooser.cs:876-894,995-1018,1021-1071,1076-1082`（buzzer :1009）；`LevelRuntime.cs:216-223,389-428`；`LevelRuntime.ChooserStore.cs:32-40`；`LevelRuntime.Coins.cs:142-150`；`LevelScene.cs:4093-4100` |

复现命令（要点）：
```powershell
# 主仓官方探针（不传 locale；800 带 build，1280 -NoBuild -Wide）
pwsh -NoProfile -File work\w5-review5-m2-mech-r141\run-official.ps1 -Tag r5mech_official_800 -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn
pwsh -NoProfile -File work\w5-review5-m2-mech-r141\run-official.ps1 -Tag r5mech_official_1280 -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn
# 本席 scratch 独立探针（800 / 1280）
pwsh -NoProfile -File work\w5-review5-m2-mech-r141\run-official.ps1 -Tag r5mech_indep_800 -Resolution 800x600 -Scene res://src/Dev/W5M2Review5MechProbe.tscn -Project 'D:\all\项目\DSH工作区\work\w5-review5-m2-mech-r141\scratchproj'
pwsh -NoProfile -File work\w5-review5-m2-mech-r141\run-official.ps1 -Tag r5mech_indep_1280 -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/W5M2Review5MechProbe.tscn -Project 'D:\all\项目\DSH工作区\work\w5-review5-m2-mech-r141\scratchproj'
# Core & R49
dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --nologo --no-build
pwsh -NoProfile -File work\w5-review5-m2-mech-r141\run-official.ps1 -Tag r5mech_r49_800 -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn
```

## 6. 诚实边界 / 未做

- 未自然打穿 20/10 波到结算奖励；只 SeekTo 至 Battle 核对首通波表（A7/B5）。未听感/录波（runner 全 `--mute`，音频结论只来自 `rt.Audio.CueLog` 与原版源码 `PlaySample` 逐行对照）。
- 未跑 R49 1280-Wide（只跑 800）；未跑 selftest / save-golden / validate-data / capability --check / CoordinateGate / LevelIdGate（这些不是本席主角度；作者 R97 报告与另两席可能覆盖）。
- 未重扫 pre-4-1 或 W4 旧全量真窗；未验 5-3..5-10；未要求/验证 pool49 finished replay 的美术（按 R96 deferral 不在首通范围）。
- 未改 production/test、未 commit；主仓落盘时只新增本文件（另有另席 REVIEW5 DATA/VISUAL 报告未跟踪，不是本席写入）。scratch 只在仓外。
- 本席未做“购买”路径的真实 UI 复现；Purchases/Coins 的保留用真实 finished 形状的两次 SHOP→Back（0 购买）验证通过；商店购买本身（花钱）不在本轮 R97 修复面。

## 7. 最终判定

**W5-M2 第五轮机制/音频席，审定 HEAD 00d904f：FAIL — 1 个新 FAIL：W5M2R5-AUDIO-01（5-2 Start 出现警告时项目多播 `sfx:buzzer.ogg`，原版 OnStartButton→DisplayRepickWarningDialog→LawnMessageBox 静默；位于 `LevelScene.SeedChooser.cs:1009`，R93 引入至今）。**

R97 两项修复经独立双窗动态复验 PASS：有效 chooser profile 单一入口（finished 5-2 Level50/Purchases2/Coins1234 两次 SHOP→Back 仍 34/firstTime、8 卡一战 20 波；finished 5-1 33/10 波）；警告 modal 键盘静默、鼠标 down gravebutton/up 同按钮才动作、跨按钮松开不动作、按住 YES 时 Esc Repick 后松开不确认。Core 1957/0；官方 R93 两窗 79/0；R49 800 144/0；本席独立探针两窗 28/1（唯一 fail 即新缺陷）。其余为观察项（重复 Evaluate、snapshot Level=50 等，不计 FAIL）。
