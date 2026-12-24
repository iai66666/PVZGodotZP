# W5-M2 第四轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m2-review4-mech`。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review4`。
> 项目 `D:\all\项目\PVZGodotZP`，审定 HEAD=`37d45b17346bc6df34a1b8a463efcbfb58cc0bd3`（`37d45b1`，W5-M2 R96 键盘 modal + W5 finished replay 回退）。开工 `git status --short` 为空。本席只读：未改 production/test、未 commit，仓内只新增本文件。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。
> **重要边界（先读）**：按 lead 02:16 的“立即落盘、不再扩跑”指示，本轮**没有完成任何独立动态运行**（未跑 build/Core/官方探针/自写探针）；以下两个新 FAIL 都是审定 HEAD 上的**确定性静态源码/原版逐行对照**，触发条件与整条推导链在 §1/§2 写全。作者自报的 61/0、1957/0、144/0 不是本席复跑结果，不作为本席 PASS。报告落盘时（约 02:17）主仓工作树已被**他人**并发改动（R97 未提交：LevelRuntime.cs / LevelRuntime.ChooserStore.cs / LevelRuntime.Coins.cs / R93W5M2Probe.cs + 一份 VISUAL 报告）；本报告只审定 `37d45b1`，不审计、不背书这些 R97 改动（见 §1.6）。

## 0. 结论（先给 lead）

**FAIL（机制/音频席，HEAD 37d45b1）— 2 个新 FAIL：**

| 编号 | 级别 | 缺陷 |
| --- | --- | --- |
| **W5M2R4-MECH-01** | 高（scope 回落被破坏） | R96 的 W5 finished-profile 首通回落只在构造时生效；在 5-1/5-2 选卡器关一次 SHOP（无需购买）后，`SyncPersistedProfileAfterChooserStore` 用原始 profile 重建 snapshot → `AdventureFinished=true`、池 34/33 → **49**，8 张 dataOnly 无图卡重新进入 chooser，`ChooserIsFirstTimeAdventure` 变 false。直接违反 R96/WORLD5_SCOPE “finished profile 对 W5 回落首通数据池、不存在 pool49”。 |
| **W5M2R4-AUDIO-01** | 中 | R96 新增的警告 modal 键盘路径在 YES/NO 时都经共享方法 `PlaySfx("tap.ogg",-8)`，但原版 `LawnDialog::KeyDown` → `Dialog::ButtonDepress` **不播任何声音**；原版只有鼠标按下才 `LawnDialog::ButtonPress → PlaySample(SOUND_GRAVEBUTTON=gravebutton.ogg)`，松开才 ButtonDepress。项目自己的 store dialog 已明确按“鼠标 gravebutton / 键盘静默”实现。R96 的键盘 modal 因此新增多播 `sfx:tap.ogg`（鼠标路径的 tap.ogg 也非源，属 R94/R95 遗留，现同属 W5-M2 警告 UI 的音频偏差）。 |

**静态复验通过的部分**：R96 键盘 modal 的五键映射/拦截优先级/共用动作在源码上完整正确（§3，静态 PASS，未动态复跑）；W5 replay deferral 的数据/波表/ChooserAdventureReplay/构造 snapshot 均对上（§4），唯一缺口是 §1 的 store 重建路径。

## 1. W5M2R4-MECH-01（新 FAIL，高）— chooser store 关店撤销 W5 finished→首通回落，pool49 回归

### 1.1 R96 承诺与本轮审定代码
- `docs/W5_M2_R96.md` §2.1/§2.2：`5-2.json` 删除 `finishedAdventureReplaySchedule`；`LevelRuntime.ChooserAdventureReplay` 增 `Plan.Area != 5`；finished profile 打开 W5 时 snapshot `Unlocks` 改该关首通池、`AdventureFinished=false`；明确“**因此 finished profile 打开 W5 也走正常首通数据池/首通选卡，不存在 pool49，无自动选卡，无 30/20 波 replay；ChooserIsFirstTimeAdventure=true**”。
- `docs/WORLD5_SCOPE.md:316`：W5 finished replay 为 M9 后债务，“之前不得恢复 W5 auto-pick/30 波入口”。
- HEAD `src/Level/LevelRuntime.cs:216-239`（构造路径，正确但没有被其他重建路径复用）：`w5FinishedReplayDisabled = chooserProfile?.AdventureFinished == true && definition.Area == 5`；此时 `snapshotUnlocks = definition.SeedBank.Chooser.Pool`（5-2=34/5-1=33），snapshot `AdventureFinished=false`；`_chooserDecision = SeedChooserPolicy.Evaluate(...)` 得到首通池。
- HEAD `src/Level/LevelRuntime.ChooserStore.cs:19-42`（**漏了同一 gate**）：`SyncPersistedProfileAfterChooserStore(UserProfile profile)` 在 `29-37` **直接** `new SeedChooserProfile { Unlocks = profile.Unlocks.ToArray(), AdventureFinished = profile.AdventureFinished, ... }`，`38` 立即 `SeedChooserPolicy.Evaluate` 并覆盖 `_chooserDecision`。这里没有 Area5/finished 回落，和 `LevelRuntime.cs:216-239` 的规则不一致。
- `src/Level/LevelRuntime.Coins.cs:140-149` 的 `SyncPersistedProfileAfterDaveAnswer` 是从旧 snapshot 复制 Unlocks/AdventureFinished（会保住回落）；因此只有 store 关店这一条是缺口。

### 1.2 触发路径（finished profile，正常 UI 可达）
1. finished profile（`AdventureFinished=true`，`Unlocks` 49 植物，Level 42/41；或 Level 任意）进入 5-2 或 5-1：R96 构造 snapshot 回落，chooser 池 34/33、`ChooserAdventureReplay=false`、`ChooserIsFirstTimeAdventure=true`。
2. 选卡器的 SHOP 按钮此时**可用**：`LevelScene.SeedChooser.Store.cs:33-34` `ChooserStoreGate = StoreRules.CanShowStoreEntry(catalog, profile.Level, profile.AdventureFinished)`；`StoreCatalog.cs:60-63` 条件含 `AdventureFinished`（OR），5-1/5-2 的 `Level` 也 ≥25。R142 既有探针已测“AdventureFinished profile Level1 也解锁 chooser Store 按钮”。
3. 点 SHOP 打开 `StoreScreenOverlay`，再点 Back/ESC 关店（**不买任何东西也可以**）：`LevelScene.SeedChooser.Store.cs:143-149` 的 `Closed` 回调无条件进 `ApplyChooserStoreClosed`；`165-190` 在 `182` 无条件调 `_runtime.SyncPersistedProfileAfterChooserStore(profile)`，`185` 再 `ApplyChooserUpdateAfterPurchase()`。
4. `SyncPersistedProfileAfterChooserStore` 用磁盘 profile 的 `Unlocks`(49)/`AdventureFinished`(true) 重建 snapshot 并 Evaluate。5-1/5-2 的 `chooser.policy` 为空 → 默认 `UnlockCount`（`SeedChooserPolicy.cs:125-131,216-258`）：`AvailableSeeds(data, 49)` → 49 个候选，`ShowChooser = 49 > EffectiveCapacity(6)` 为 true，`Pool=candidates`（49），`Required=6`；`_chooserDecision` 被覆盖。
5. `ChooserPoolSeedIds` 变 49；`ChooserIsFirstTimeAdventure`（`LevelRuntime.cs:412-413`，只看 snapshot）变 false；`ApplyChooserUpdateAfterPurchase`（`LevelScene.SeedChooser.Store.cs:201-221`）把池里缺的 15 张（49−34；含 8 张 dataOnly）加回 `_chooserSeeds`，并/或在后续按池重排。8 张 dataOnly 无植物插画（WORLD5_SCOPE:316 列名：COFFEE_BEAN/GARLIC/UMBRELLA_LEAF/MARIGOLD/GATLING_PEA/GLOOM_SHROOM/CATTAIL/GOLD_MAGNET）重新暴露，R96 要关闭的正是这个现象。
6. 结果：波表仍是构造时已生成的首通 20/10 波，但**选卡池/FirstTime 已是 finished pool49**，形成混合状态；R96 “不存在 pool49”的承诺在仅一次 SHOP 往返后被打破。5-1 还会因 pool49 含 FLOWER_POT 而重新出现 R95 已撤回的 finished ROOF 警告语义。

### 1.3 复现（供修复者/下轮探针，确定性）
- 5-2：新建 finished profile（`Unlocks`=全部 49 植物 id + SHOVEL，`AdventureFinished=true`，`Level=42`）→ `LevelScene` `_levelId="5-2"` 走真 Intro→Chooser；记录 `ChooserPoolSeedIds.Count==34`、`_chooserSeeds.Count==34`、`ChooserIsFirstTimeAdventure==true`；用真指针点 `ChooserStoreRectForTest()` 中心开 SHOP（或直接调 `OpenChooserStore`），等 overlay 有效后调用 `overlay.CloseStore()`/`ForceCloseStore()`（与 Back 同一 Closed 回调）→ `await` 数帧读：`_chooserProfileSnapshot.AdventureFinished==true`、`ChooserPoolSeedIds.Count==49`、`ChooserIsFirstTimeAdventure==false`、`_chooserSeeds.Count==49`。5-1 同法 33→49。
- 对照：fresh `AdventureFinished=false, Unlocks=34` 的 5-2 同流程池仍 34（此缺陷只在 R96 新增的 finished 回落路径触发）；W4 不受 Area5 gate 影响（未动态验证）。

### 1.4 影响/建议修法
- 影响：R96 的 scope guard 可被单个 SHOP Back 绕过，重新出现 8 张空白植物卡（视觉+交互）；`ChooserIsFirstTimeAdventure`/ROOF 警告也随之变化。严重度高于普通音频/表现项。
- 修法：把 `LevelRuntime.cs:216-239` 的“有效 chooser profile”规则抽成**唯一** helper（构造、`SyncPersistedProfileAfterChooserStore`、`SyncPersistedProfileAfterDaveAnswer` 全部走它），Area5 && finished → 首通池 + `AdventureFinished=false`；store 购得的新植物是否并入首通池（或本轮禁用 W5 chooser store）需由 scope 定，但绝不能让 `AdventureFinished`/49 池复活。加 800/1280 双窗 finished-profile→SHOP→Back 的回归断言（池 34/33、firstTime true、无 pool49、无 dataOnly 卡）。

### 1.5 报告落盘时的并发改动（非本席改动，未审计）
报告落盘前最后一次 `git status --short`（02:17）显示主仓已有**他人未提交**改动：`src/Level/LevelRuntime.cs`、`src/Level/LevelRuntime.ChooserStore.cs`、`src/Level/LevelRuntime.Coins.cs`、`src/Dev/R93W5M2Probe.cs` 及另一份 `docs/INDEPENDENT_W5_M2_REVIEW4_VISUAL_R141.md`。其中可见 “R97” 注释，正把 snapshot 重建改为 `BuildEffectiveChooserProfile`（看起来在修 §1 F1），且 `LevelRuntime.cs` 构造段留有重复的 `_chooserDecision = ...` 赋值。**这些都发生在审定 HEAD 37d45b1 之后，不是本席写入，本席未运行/未审计 R97；若 R97 要作为本轮修复入库，需重新三审并确认该重复赋值/两窗探针。** 本报告只对 `37d45b1` 负责。

## 2. W5M2R4-AUDIO-01（新 FAIL，中）— 警告 modal 的键盘 YES/NO 多播 tap.ogg；鼠标也不是原版 gravebutton.ogg

### 2.1 原版证据（逐行）
- `SeedChooserScreen.cpp:556-566` `DisplayRepickWarningDialog` → `LawnApp::LawnMessageBox(DIALOG_CHOOSER_WARNING, "[DIALOG_WARNING]", msg, "[DIALOG_BUTTON_YES]", "[REPICK_BUTTON]", Dialog::BUTTONS_YES_NO)`，`== ID_YES` 为 true。
- `LawnApp.cpp:690-710` `LawnMessageBox`：`DoDialog(...)` 创建 LawnDialog，`mWidgetManager->SetFocus(aDialog); aDialog->WaitForResult(true);` → 弹窗持焦点。
- `LawnDialog.cpp:210-234` `LawnDialog::KeyDown`：`Space || RETURN || 'y' || 'Y'` → **`Dialog::ButtonDepress(Dialog::ID_YES)`**（221，限定名直接调基类）；`ESCAPE || 'n' || 'N'` 且 `mLawnNoButton` → **`Dialog::ButtonDepress(Dialog::ID_NO)`**（227）。`Dialog::ButtonDepress`（SexyAppFramework/widget/Dialog.cpp:454-461）只设 mResult；**不调用 `LawnDialog::ButtonPress`**。
- 原版唯一播样本处：`LawnDialog.cpp:197-200` `LawnDialog::ButtonPress` → `mApp->PlaySample(Sexy::SOUND_GRAVEBUTTON)`；它由 `ButtonWidget::MouseDown`（ButtonWidget.cpp:278-285 `mButtonListener->ButtonPress(mId)`）在**鼠标按下**时调用，`ButtonWidget::MouseUp`（287-295，仍 mIsOver）才 `ButtonDepress`。→ **键盘 Y/空格/回车/N/Esc 全程静默；鼠标 YES/NO 按下播 SOUND_GRAVEBUTTON（项目对应 gravebutton.ogg），松开且仍在按钮上才触发**。

### 2.2 项目 HEAD 实际
- `src/Level/LevelScene.SeedChooser.cs:1009-1030` `AcceptChooserWarning()`：**先 `1013 _audio.PlaySfx("tap.ogg", -8f);`**，再由鼠标 `HandleChooserWarningDialogClick`（1043-1048，YES/NO）与键盘 `HandleChooserWarningKey`（1053-1059）共用。
- 同文件 `1033-1041` `RepickChooserWarning()`：**`1038 _audio.PlaySfx("tap.ogg", -8f)`**，鼠标 NO 与键盘 N/Esc 共用（且在两处都是**先清状态再播**，不影响声音结果）。
- R96 新接：`LevelScene.cs:4095-4100` warning 激活时把 `HandleChooserWarningKey(key.Keycode)` 并 `AcceptEvent()`；`HandleChooserWarningKey` 把 `Key.Y/Space/Enter/KpEnter` → `AcceptChooserWarning`，`Key.Escape/N` → `RepickChooserWarning`。→ 玩家在警告 modal 上按 Y/空格/回车/N/Esc **都会新出现一条 `sfx:tap.ogg` 音频 cue**。R95 及之前键盘无任何作用、也没有声音，所以这是 R96 新引入的多余音。
- 鼠标路径：R94/R95 起 YES/NO 在 pointer-down 即播 tap.ogg 并立即接受（`HandleChooserWarningDialogClick` 被 `HandleChooserPointerDown` 调用，`LevelScene.SeedChooser.cs:787-791`；pointer-up 被 881-882 吞掉）；按源应是按下 `gravebutton.ogg`、松开在按钮内才接受。此部分不是 R96 新增，但同属 W5-M2 警告 UI（R94 自绘 modal）的音频缺陷，按 G3 一并列出。

### 2.3 项目自证与修法
- 项目自己的 store dialog 已按原版区分：`src/UI/Menus/StoreScreenOverlay.cs:649-661` 鼠标 press `PlaySfx(_sndGraveButton)`（`306 _sndGraveButton = LoadOgg("gravebutton.ogg"); // LawnDialog::ButtonPress SOUND_GRAVEBUTTON`），`795-797` 明写 “**No sample here: ButtonWidget played SOUND_GRAVEBUTTON when the press began; keyboard confirm (LawnDialog::KeyDown -> ButtonDepress) is silent in the original.**” 同一 HEAD 的 SeedChooser `Menu` 石头按钮也播 `gravebutton.ogg`（`LevelScene.SeedChooser.cs:797-801`），GameButton 才 `tap.ogg`（`803-817`）。
- 修法：键盘分支（Y/Space/Enter/KpEnter/N/Esc）不得 `PlaySfx`；鼠标 YES/NO 在 pointer-down 命中时播 `gravebutton.ogg`（-? 与源/既有 store 一致），并改为 pointer-up 仍落在按钮内才 `AcceptChooserWarning`/`RepickChooserWarning`（可把声音从共享 Accept/Repick 移除，改在 pointer-down 播一次；键盘直接共用无音动作）。加 `CueLog` 断言：键盘 5 键前后 cue 数不变；鼠标按下新增恰一条 `sfx:gravebutton.ogg`，按住移出再松开不确认。

## 3. R96 键盘 modal 静态复验 — PASS（仅静态，未动态复跑）
- `LevelScene.cs:4083-4100`：`_UnhandledKeyInput` 先 `if (@event is not InputEventKey key || !key.Pressed || key.Echo) return;`（4085，过滤 KeyUp/重复），再 almanac/award-store/chooser-store early return，随后 **在 `_resumePrompt`/`_paused`/Lost/Won/战斗热键/switch(ESC/Space/Enter) 之前** 判 `_chooserWarningKey` 非空 → `HandleChooserWarningKey(key.Keycode); AcceptEvent(); return;`。因此警告期间 Esc 不会落 `OpenChooserMenuFromKey`/`SetPaused`，Space/Enter 不会落暂停或其它分支；其余未映射键被吞（原版焦点在 dialog，同样不会漏给 chooser）。
- `LevelScene.SeedChooser.cs:1053-1059`：`Key.Y or Key.Space or Key.Enter or Key.KpEnter` → `AcceptChooserWarning()`；`Key.Escape or Key.N` → `RepickChooserWarning()`。原版 `'y'/'Y'` 在 Godot 规范为 `Key.Y`（Keycode 是 Key 枚举），`KP_ENTER` 在原版 default 输入映射为 `KEYCODE_RETURN`（SexyAppFramework/platform/default/Input.cpp:233），故 `Key.KpEnter` 包含合理。
- 共用动作与 R95 语义一致：`AcceptChooserWarning` 在 `1017-1028` `index++`，不足末条 → `ShowChooserStartWarning(next)` 保持 Chooser/Interactive/未确认，队空 → `ClearChooserWarningState(); ConfirmChooser(_chooserSelection.ToList())`；`RepickChooserWarning` `1037-1040` 清 key/message/queue/index、保留选择、不触碰 `_paused`。键盘与鼠标走同一对函数，不重复确认；重复键由 Echo 过滤。
- 残留未证：未用真实窗口 `Input.ParseInputEvent` 实测五键与 CueLog（lead 02:16 收束）；未测非 US 布局/物理键位（同源 SDL keycode 为 layout-aware，项目用 Keycode 亦一致）。不把静态 PASS 写成动态 PASS。

## 4. W5 finished replay deferral 静态复验 — 除 F1 外对上
- `5-2.json` 的 `finishedAdventureReplaySchedule` 已从 HEAD 删除（`git diff 66a5b11..37d45b1`）；`LevelDefinition.cs:174` 该字段默认 false；所有 area5 无 opt-in（R96 测试断言）。
- `LevelRuntime.cs:408-409` `ChooserAdventureReplay => _chooserProfileSnapshot is { AdventureFinished:true } && Plan.Area != 5 && !Plan.IsMinigame && Handler==adventure` → W5 恒 false；`412-413` `ChooserIsFirstTimeAdventure` 在回落 snapshot 下 true。`ChooserAdventureReplay` 的 Area5 门只影响 area5，W4 仍走原条件（未动态验 W4）。
- `LevelRuntime.cs:191-194` 通用 replay 波表分支仍要求 `Definition.FinishedAdventureReplaySchedule` 且 `introduced<0`；W5 opt-in 已删 → 5-2 构造走首通 `Plan.Waves`（20/flag9,19/base aWave/3+1）；5-1 10 波。构造期 `InitializeDave(chooserProfile,...)`（272）仍用 raw profile → 见 §5。
- 初始 snapshot 回落（216-239）本身正确；`SyncPersistedProfileAfterDaveAnswer` 保留回落后的 snapshot 字段（Coins.cs:140-148）；**`SyncPersistedProfileAfterChooserStore` 不保留（§1 F1）**。

## 5. 关联观察（不计为独立 FAIL，供 lead 决策）
- **finished profile 的回落只覆盖 chooser snapshot，不是全子系统 first-run**：`LevelRuntime.cs:272 InitializeDave(chooserProfile,...)` 传的是 raw profile；`LevelRuntime.Dave.cs:248 _daveAdventureFinished = chooserProfile?.AdventureFinished == true`；`DaveConditionsMatch`（420-425）`FirstAdventure` 用它。`5-1.json` 唯一 Dave 变体 `first-1201` 是 `when.firstAdventure=true` → finished profile 进 5-1 时即使 chooser 已回落 pool33，也**不会播 1201**（与源 finished 语义一致，但与“完全首通回落”不一致）。同理 `_daveAdventureFinished` 还驱动 `CanDropLoot`（MowerCoins.cs:44）等。W5 finished replay 既已 deferred，建议明确文档：fallback 仅限选卡池/波表，还是所有 Dave/coin 判定都应按有效 snapshot；本轮只记录，不计 FAIL。
- 5-1 finished 回落若某路径恢复 pool49（如 F1 的 store 后），`TryStartChooserCheckingWarnings` 的 Roof 分支用实际 `ChooserPoolSeedIds`（含 FLOWER_POT）会重新弹 ROOF——R95 已撤回的 finished5-1 pool49 场景借 store 复活，属 F1 后果。

## 6. 本席实际读过 / 未做（诚实边界）
- 已读：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` 的 W5 重玩/首通范围、§5 禁区、§6 M2 表、§8 债务；`docs/W5_M2_R93.md`、`R94.md`、`R95.md`、`R96.md` 全文；`INDEPENDENT_W5_M2_REVIEW1_MECH_R141.md`（结论/音频段）、`REVIEW2_MECH_R141.md` 全文、`REVIEW3_MECH_R141.md` 全文；`docs/W5_M1_R49..R93.md` 目录与标题/结论（未逐篇细读，lead 收束）；原版 SeedChooserScreen/LawnDialog/Dialog/ButtonWidget/LawnApp/LawnMessageBox 上文引用行；项目 diff `66a5b11..37d45b1`、LevelRuntime 构造/ChooserStore/Coins 快照、SeedChooserPolicy、SeedChooser warning 全部相关行、StoreScreenOverlay 声音区分、R142ChooserStoreProbe 的 SHOP 流程。
- **未做**：未 build、未 `dotnet test`、未跑官方 `R93W5M2Probe`、未跑 R49W5M1Probe、未跑本席独立双窗探针、未做听感/录波（runner 全 --mute，即使跑也只能 CueLog）；未重扫 pre-4-1/W4 旧全量；未改 production/test、未 commit。scratch 镜像 `work\w5-review4-m2-mech-r141\scratchproj` 的复制因 `.godot` 体量异常（robocopy 已复制 ~12GB）被 job_kill，不构成任何证据；主仓未被该复制改动。
- 之前作者自报的 R96 数字（Core 1957/0、800/1280 61/0、R49 144/0、golden30/0 等）本席未复跑、不转引为 PASS。

## 7. 最终判定

**W5-M2 第四轮机制/音频席，审定 HEAD 37d45b1：FAIL — 2 个新 FAIL：W5M2R4-MECH-01（W5 finished→首通回落被 chooser store 关店撤销，pool49/8 张 dataOnly 回归）；W5M2R4-AUDIO-01（警告 modal 键盘 YES/NO 多播 tap.ogg，原版 LawnDialog::KeyDown 静默；鼠标 tap.ogg 亦非 gravebutton.ogg）。R96 键盘 modal 五键/优先级静态 PASS；replay deferral 除 store 重建缺口外静态对上；均未动态复跑（lead 02:16 收束）。**
