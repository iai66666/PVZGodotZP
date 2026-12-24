# W5-M2 第三轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m2-review3-mech`。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review3`。
> 项目 `D:\all\项目\PVZGodotZP`，审定 HEAD=`2e717f298647b4951d3a2e43548748a4c8abc4e0`（`2e717f2`，W5-M2 R95 修复三项 + 对话框 wrap）。开工 `git status --short` 为空。本席只读：未改 production/test、未 commit，仓内只新增本文件。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。仓外工作目录 `D:\all\项目\DSH工作区\work\w5-review3-m2-mech-r141`（下称 scratch）。

## 0. 结论（先给 lead）

**FAIL（1 个新 FAIL，机制/键盘交互）：R95 的三项修复（顺序警告队列、实际池 Roof 警告、fly 保护来源）在静态对照和本席独立双窗真窗探针中全部对上；但选卡警告弹窗缺少原版 `LawnDialog::KeyDown` 的键盘路径：`Y/Space/Return` 应等同 YES（接受本条并继续下一条），`Esc/N` 应等同 NO（Re-pick 返回选卡）；项目里这 5 个键全无效果，且 `Esc` 会把暂停菜单开在警告弹窗上（警告仍保留）。** 该缺陷从 R94/R95 自绘警告 modal 引入起存在，并不是 R95 代码新添，但它是本轮 fresh 只读审计发现的当前 HEAD 可复现偏差，按门禁必须报。指针路径的警告链修复本身无新问题。

| 项目 | 结果 | 证据 |
| --- | --- | --- |
| 官方 `R93W5M2Probe`（R95 版，scratch 镜像；无 locale 覆盖）800 / 1280-Wide | **各 67 pass / 0 fail**，exit0 | `work\w5-review3-m2-mech-r141\runs\r3o_r93_800\run.log`、`...\runs\r3o_r93_1280\run.log`（R93M2 SUMMARY） |
| 本席独立探针 `W5M2Review3MechProbe` 800 / 1280-Wide | 各 **44 pass / 5 fail**；5 FAIL 全属下面同一条新 FAIL 的 5 个键盘断言 | `work\w5-review3-m2-mech-r141\runs\r3mech_indep_800b\run.log`、`...\runs\r3mech_indep_1280\run.log`（R3MECH SUMMARY） |
| `dotnet test`（主仓 HEAD） | **1957 passed / 0 failed / 0 skipped** | 本席主仓终端实跑（17 s）；build `PVZGodotZP.sln` 0 warnings / 0 errors |
| R95 警告链：fresh SUN→YES→ROOF、replay 5 连警告逐条 YES、链中 Re-pick 后重算 | **PASS（本席独立探针，800/1280 各 44 项通过部分）** | §1 |
| R95 实际池：finished5-1 replay 实际 pool49 含 FLOWER_POT → ROOF；静态 pool33 对照不弹；fresh51 不弹 | **PASS** | §2 |
| R95 fly 保护：planted BLOVER 不算保护仍弹 Flyer；planted CACTUS/CATTAIL 保护；picked BLOVER 保护 | **PASS（Core 动态）** | §3 |
| 对话框 wrap（EN SUN 官方长句）| 官探针 PASS（lines≥2、maxWidth≤420）；本席 ROOF maxWidth=327 | 官探针 log；本席 §1 |

**W5M2R3-MECH-01（机制，低–中）— 选卡警告 modal 没有键盘 YES/NO（LawnDialog::KeyDown）。** 详见 §4。

**范围外 / 未跑（不写成 PASS）**：R49W5M1Probe 本席未复跑；selftest/golden/validate-data/capability/gates 本席未复跑；音频全程 `--mute`，只做 R95 改动 diff 的源码核对（R95 未改音频调用），未做听感/录波；未重扫 pre-4-1 / 第四大关旧全量。原因：lead 要求尽快收敛落盘（见 §7）。

## 1. R95 顺序警告链 —— 静态 + 独立双窗动态复验 PASS

**原版**：`PvZ/Lawn/Widget/SeedChooserScreen.cpp:610-698` 的 OnStartButton 是顺序链；`DisplayRepickWarningDialog`（同文件 556-566）只有 YES 返回 true 才继续到下一条检查，任何 false 直接 return；全部通过才 698 `CloseSeedChooser()`。升级段 688-695 是 8 个 `CheckSeedUpgrade` 依次求值（`||` 短路，前一个 YES 后继续检查下一个），不是只取第一个。

**HEAD 对照（静态）**：`src\Data\SeedChooserAdvisor.cs:178-207` `EvaluateStartButtonWarnings` 依次累加 SeeingStars→Puff→Sun/NightSun→Lily/Pool→Roof→ArtWallnut→ArtSunflower→Flyer→8 对 Upgrade（`SeedChooserScreen.cpp:612-695` 同序）；`UpgradePairs:148-153` 的 8 对与源 688-695 同名同序；`src\Level\LevelScene.SeedChooser.cs:982-1005` 只在 decisions 非空时入队并显示第 1 条；`1007-1038` YES 仅 `_chooserWarningIndex++`，有下一条显示下一条，队空才 `ConfirmChooser`，NO 调 `ClearChooserWarningState`；`976-980` 清 key/message/queue/index。

**本席独立真窗（新 seed 20261251；新 profile；新写断言/期望，不复制作者 probe 断言）**：
- **fresh 5-2（800 与 1280-Wide 同）**：pool34/req6/UI Interactive → 真指针选 6 张 `[PEASHOOTER,CHERRY_BOMB,WALL_NUT,POTATO_MINE,SNOW_PEA,CHOMPER]`（无 SUNFLOWER/TWIN_SUNFLOWER/SUN_SHROOM，无 FLOWER_POT）→ 真 ClickStart：queue=`SUN|ROOF`，index0，key=SUN，官方 EN 句 `You haven't chosen any sun producing plants, are you sure you want to continue?`，phase Chooser / UI Interactive / `ChooserSelected=0`。真点 YES → key=ROOF、index1、queue 仍 2、EN 句 `Are you sure want to play this level without flower pots?`，仍 Chooser/Interactive/未确认/同 6 张。
- **链中 Re-pick**：ROOF 时真点 Re-pick → key/message 清空、queue 0、index0、phase 仍 Chooser/Interactive、selection 相同 6 张、confirmed 0。
- **Re-pick 后重算**：真指针点银行卡取消 CHOMPER、POTATO_MINE（bank6→4）→ 真拾 FLOWER_POT、SUNFLOWER（bank6，含日照+pot）→ 真 Start：**无警告 key、queue 0、直接确认**，phase LawnLay，`ChooserSelected` 逐项等于 selection。
- **finished 5-2 replay（同 seed 20261251，新 finished profile，实际 pool49）**：Dave 自动 3 张=`[REPEATER,WALL_NUT,UMBRELLA_LEAF]`（与独立搜 seed 的 model 相同、InBank 锁定）→ 真指针再拾 3 张升级 `[WINTER_MELON,SPIKEROCK,COB_CANNON]`（其基础 MELON_PULT/SPIKEWEED/KERNEL_PULT 均未选）→ 选择为 6。**由本席另写的源规则期望函数（不调用 advisor）算出 5 连警告**：SUN → ROOF → Upgrade(WINTER_MELON,MELON_PULT) → Upgrade(SPIKEROCK,SPIKEWEED) → Upgrade(COB_CANNON,KERNEL_PULT)；实读 `_chooserWarningQueue` 的 key+UpgradeTo/From **逐项相同**。此后真指针 **YES×4**：每一步只前进 1 条，index=1,2,3,4，key 依次 ROOF、3 个 Upgrade，每步 phase Chooser/UI Interactive/`ChooserSelected=0`/同 6；升级正文以 `Are you sure you want to use the ` 开头且无 `{`；**第 5 次 YES**（队空）→ 清 key/message/queue/index0，phase LawnLay，confirmed 6 张含 3 升级。日志 `R3MECH OBS chain steps: 0:SUN 1:ROOF#1 2:UPGRADE#2 3:UPGRADE#3 4:UPGRADE#4`。
- **Core 顺序/全量**：独立探针调 `EvaluateStartButtonWarnings(d52, [GATLING_PEA,WINTER_MELON], wave=[BALLOON_ZOMBIE])` → `Sun|Roof|Flyer|Upgrade(GATLING_PEA←REPEATER)|Upgrade(WINTER_MELON←MELON_PULT)`，与源 627→656→680→688→689 的独立期望逐项同；`[SUNFLOWER,FLOWER_POT,GATLING_PEA,WINTER_MELON,TWIN_SUNFLOWER,SPIKEROCK]` → 3 条 Upgrade 按 `GATLING→WINTER→SPIKEROCK` 源序全返回（TWIN 因 SUNFLOWER 已选跳过）。

**wrap 诊断**：本席 ROOF 警告绘制后 `_chooserLastWarningLineCount=1, _chooserLastWarningMaxLineWidth=327≤420`；官方 R95 探针的 SUN 长句 PASS 断言（lines≥2、maxLineWidth≤420）在本席 67/0 复跑中通过。

## 2. R95 实际池 / HasSeedType(FLOWER_POT) —— PASS

**原版**：`SeedChooserScreen.cpp:656-662` roof 警告第三条件 `mApp->HasSeedType(SEED_FLOWERPOT)`；`LawnApp.cpp:2275-2307` default `theSeedType < GetSeedsAvailable()`；finished adventure `GetSeedsAvailable()==49`，FLOWER_POT(SeedType 33) 为真。所以 finished5-1 replay 实际 49 卡池含 pot，未选 pot 必弹 ROOF；fresh5-1 的 33 池不含 pot → 不弹。

**HEAD（R95）**：`SeedChooserAdvisor.cs:178-192` `EvaluateStartButtonWarnings` 增可选 `availableSeedIds`，`UnlockedForAutoPick:104-111` 优先用该集合；`LevelScene.SeedChooser.cs:990-991` UI 传 `_runtime.ChooserPoolSeedIds`（实际 chooser 决策池，而不是静态 `seedBank.chooser.pool`）。

**本席动态**：
- finished 5-1 replay（seed 20261251，全新 finished profile，Level 41）：real Intro→Chooser；`ChooserAdventureReplay=true`、实际 pool **49**、含 FLOWER_POT；Dave 自动 3=`[CHERRY_BOMB,SNOW_PEA,REPEATER]`=model；真指针补 `[SUNFLOWER,PEASHOOTER,WALL_NUT]` → 6 张含日照、**不含 pot**（`ChooserPoolSeedIds` 含 pot）。真 ClickStart → **恰好 1 条 ROOF**，key=ROOF，queue1，官方 EN 句，phase Chooser/Interactive/未确认；Re-pick → 清空回 Interactive、同 6、未确认。
- Core 对照（同 selection）：`availableSeedIds=actualPool49` → ROOF；`availableSeedIds=d51.SeedBank.Chooser.Pool(33)` → 空；fresh51 33 池 → 空。
- fresh 5-2 pool34 含 pot → 未选 pot 时 ROOF 警告正常（§1 已证）。

## 3. R95 fly 保护来源 —— PASS

**原版**：`SeedChooserScreen.cpp:585-596` `FlyProtectionCurrentlyPlanted` 只认 living `SEED_CATTAIL || SEED_CACTUS`；680 行的已选保护为 `CATTAIL || CACTUS || BLOVER` 三分支。

**HEAD（R95）**：`SeedChooserAdvisor.cs:198-200` planted 列表只匹配 CATTAIL/CACTUS；picked 列表仍 CATTAIL/CACTUS/BLOVER。**本席 Core 动态**（`EvaluateStartButtonWarnings`，d52，wave 传 `BALLOON_ZOMBIE`，其余条件均满 sun+pot）：
- 无保护 → Flyer；planted `[BLOVER]` → **仍 Flyer**；planted `[CACTUS]` → 空；planted `[CATTAIL]` → 空；planted `[BLOVER,CACTUS]` → 空；picked `[SUNFLOWER,FLOWER_POT,BLOVER]`（无 planted）→ 空；picked BLOVER + planted BLOVER → 空。

## 4. 新 FAIL：W5M2R3-MECH-01 — 选卡警告 modal 缺 LawnDialog 键盘 YES/NO

### 4.1 原版证据（逐行）
- `SeedChooserScreen.cpp:556-566`：`DisplayRepickWarningDialog(theMessage)` = `mApp->LawnMessageBox(DIALOG_CHOOSER_WARNING, "[DIALOG_WARNING]", theMessage, "[DIALOG_BUTTON_YES]", "[REPICK_BUTTON]", Dialog::BUTTONS_YES_NO)`，仅 `== Dialog::ID_YES` 返回 true。
- `LawnApp.cpp:690-710`：`LawnMessageBox` 创建带按钮的 modal LawnDialog，`mWidgetManager->SetFocus(aDialog); aDialog->WaitForResult(true);` — 弹窗持有焦点，期间按键归 dialog。
- `Lawn/Widget/LawnDialog.cpp:210-234` `LawnDialog::KeyDown`：`if (mId != DIALOG_ALMANAC)` → `KEYCODE_SPACE || KEYCODE_RETURN || 'y' || 'Y'` 调 `Dialog::ButtonDepress(Dialog::ID_YES)`；`KEYCODE_ESCAPE || 'n' || 'N'` 时若有 `mLawnNoButton` → `ButtonDepress(Dialog::ID_NO)`。本调用是 BUTTONS_YES_NO，故 No 按钮存在。结果：**Y/Space/Return 在警告弹窗上=YES 接受本条并继续 Source OnStartButton 下一条；N/Esc=NO=Re-pick 返回选卡（不弹暂停菜单、不清选择）**。

### 4.2 项目实际（HEAD 2e717f2）
- `src\Level\LevelScene.SeedChooser.cs:776-791`：警告弹窗期间 `HandleChooserPointerDown` 只把指针转给 `HandleChooserWarningDialogClick`（1007-1038），全仓没有任何警告 modal 的键盘分支（grep `_chooserWarningKey` 59 个命中中无 key 处理）。
- `src\Level\LevelScene.cs:4083` `_UnhandledKeyInput`：Phase Chooser 下 ESC 分支（4181-4188）直接 `OpenChooserMenuFromKey()`；`OpenChooserMenuFromKey`（`LevelScene.SeedChooser.cs:932-938`）与 `OpenChooserMenu`（923-929）的条件**都没有检查 `_chooserWarningKey`**，因此 ESC 会 `SetPaused(true)` 把暂停菜单开在警告 modal 上，警告 queue 原样保留。
- `Key.Space`/`Key.Enter` 分支（`LevelScene.cs:4190-4236`）在 Phase Chooser 仅 `AcceptEvent(); break;`（4227-4235 注释写“chooser remains mouse-only”，但源 chooser 本身的 mouse-only 不适用于获得焦点的 LawnMessageBox）。`Key.Y`/`Key.N` 无 case。

### 4.3 动态复现（新 seed，800×600 与 1280×720-Wide 双窗同值）
独立探针 `W5M2Review3MechProbe`：fresh 5-2 profile(pool34)、seed `20261252`（SeedFresh+1），real Intro→Chooser，真指针 picks 6 张与 §1 相同的无日照/无 pot 卡 → 真 ClickStart 得基线：`key=SEED_CHOOSER_SUN_WARNING, index=0, queue=2, paused=False, phase=Chooser, UI=Interactive`。随后用**引擎真实派发** `Input.ParseInputEvent(new InputEventKey{Keycode=K, PhysicalKeycode=K, Pressed=true})`（也先用直接 `_UnhandledKeyInput` 试过，结果完全相同），各等待一帧后读：

| 按键 | 原版 LawnDialog::KeyDown 应为 | 项目实测（800 / 1280 同） | 日志行 |
| --- | --- | --- | --- |
| `Y` | ID_YES → 下一警告 ROOF，index1 | **key 仍 SUN，index0**（无反应） | `r3mech_indep_800b\run.log` 的 `R3MECH FAIL SRC-EXPECT ... 'Y'` |
| `Space` | ID_YES → ROOF，index1 | key 仍 SUN，index0 | 同 log `... SPACE ...` |
| `Return` | ID_YES → ROOF，index1 | key 仍 SUN，index0 | 同 log `... RETURN ...` |
| `N` | ID_NO → 清警告回选卡（Interactive、不暂停） | key 仍 SUN，queue 2，paused=False（无反应） | 同 log `... 'N' ...` |
| `Esc` | ID_NO → 清警告回选卡、不暂停 | **paused=True，key 仍 SUN，queue 2，phase 仍 Chooser**（暂停菜单压在警告上） | 同 log `... ESC ...` |

探针 SUMMARY：`pass=44 fail=5`（两边），5 个 fail 即上表 5 行；其余 44 项（§1–§3）全部 PASS。

### 4.4 影响 / 修法（建议）
- 影响：低–中（仅键盘路径）。鼠标 YES/Re-pick 已完全正确；但用户按 Y/空格/回车确认、按 N/Esc 重选是原版 LawnMessageBox 标准行为；目前确认键无效果，Esc 还会意外打开暂停菜单（且暂停菜单的键盘事件可能继续吞掉选择），与 `LawnDialog.cpp:219-232` 不等价。该 modal 是 W5-M2 新增的自绘警告 UI，属本轮范围（从 R94 自绘 modal 起就缺，非 R95 引入）。
- 修法：`LevelScene._UnhandledKeyInput` 在 Phase Chooser 分派 ESC/Space/Enter 之前，若 `!string.IsNullOrEmpty(_chooserWarningKey)` 则按源处理：`Key.Y || Key.Space || Key.Enter || Key.KpEnter` → 走 YES 的同一函数（接受当前、advance/最终 Confirm）；`Key.Escape || Key.N` → 走 Re-pick 的同一函数（清 key/message/queue/index 保持 Interactive，不调用 OpenChooserMenuFromKey）；并 `AcceptEvent()` 防止落到底层 chooser/暂停。加真实窗口探针（本席已备 §4.3 场景：双窗 + 引擎派发 5 键）做回归。
- 说明：本席仅登记此新 FAIL，不改 production/test；其余 R95 修复项无新问题。

## 5. 本席复跑与证据路径

**主仓（HEAD 2e717f2）**：
- `dotnet build PVZGodotZP.sln --nologo` → 0 warning / 0 error（3.3s）。
- `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --nologo --no-build` → **1957 passed / 0 failed / 0 skipped**（17s）。
- 官方 R93W5M2Probe 用通用 runner `work\r142-chooser-rerun.ps1 -Locale en` 主仓直跑：800 `runs\r3mech_m2_800\run.log`、1280 `runs\r3mech_m2_1280\run.log` 均 **64 pass / 3 fail**。**这 3 个 fail 不是产品缺陷**：runner 的 `--locale=en` 是 session-only 覆盖（`UserProfileStore.LoadOrCreate(languageOverride)`），把探针里 `Language=zh-Hans` 的 CN profile 也强制英文（log：`CN profile ... chinese=False`，CN 文本断言实际拿到 EN 文本）。R95 作者是**不加 locale 覆盖**直接起 Godot 的（见作者 `r95c_800.log:10` userArgs 仅 scene/out/tag/wide）。故本席在 scratch 镜像用同参数**不加 --locale/--lang** 复跑官方探针：800 `/r3o_r93_800` **67/0**、1280-Wide `/r3o_r93_1280` **67/0**，exit0。

**scratch 镜像（`work\w5-review3-m2-mech-r141\scratchproj`，与主仓 HEAD 的 src/tests/docs/assets_local/.godot 同源拷贝；只额外加本席探针 `src\Dev\W5M2Review3MechProbe.cs/.tscn`）**：
- 独立探针 runner：`work\w5-review3-m2-mech-r141\run-official-r93.ps1`（参数 Tag/Resolution/Wide/NoBuild/Scene；无 locale 覆盖）。
- 独立探针日志：`runs\r3mech_indep_800b\run.log`（44/5）、`runs\r3mech_indep_1280\run.log`（44/5）；`r3mech_indep_800`（直接 `_UnhandledKeyInput` 的早期同结果 44/5）。
- 官方探针日志：`runs\r3o_r93_800\run.log`、`runs\r3o_r93_1280\run.log`（各 67/0）。
- 本席探针截图：`runs\r3mech_indep_800b\r3mech_indep_800b_01_fresh_sun_modal_queue2.png` … `_06_replay51_roof_actual_pool49.png`（800 与 1280 各 6 张）。
- 复现命令：`pwsh -File run-official-r93.ps1 -Tag r3mech_indep_800b -Resolution 800x600 -Scene res://src/Dev/W5M2Review3MechProbe.tscn`；1280 加 `-Resolution 1280x720 -Wide -NoBuild`；官方探针 `-Scene res://src/Dev/R93W5M2Probe.tscn`（无 `-Locale`）。

## 6. 新方法 / 与作者、前两轮不同的角度

1. 新 seed **20261251/20261252**、新 profile、全新 scratch 镜像；警告期望用本席**独立重写的源顺序函数**（不调用 `SeedChooserAdvisor`）对拍，非自比。
2. 构造 **5 连警告 replay 真窗**（SUN→ROOF→Upgrade(Winter)→Upgrade(Spikerock)→Upgrade(Cob)）并逐步 YES，验证 index/key/phase/未确认/最终确认；此前作者只测 2 条（SUN+ROOF、2 升级）。
3. **链中 Re-pick 后再换卡**重置选择，验证 Start 会重新评估并直达无警告 ConfirmChooser（作者只测 Re-pick 停留）。
4. fresh 用与作者不同的 6 张卡（含 POTATO_MINE/CHOMPER）；finished5-2/5-1 replay 用 seed 20261251 的新 Dave 自动结果（作者用 20261225），复验实际 pool49 → ROOF。
5. 首次以**原版 LawnDialog 键盘行为**为角度，用真实窗口 + `Input.ParseInputEvent` 引擎派发对 warning modal 的 Y/Space/Return/N/Esc 做 A/B（得到 §4 新 FAIL）。

## 7. 诚实边界 / 未证

- 按 lead 01:5x 的“立即落盘、不再扩跑”指示，本席未再补跑 R49W5M1Probe、selftest、golden、validate-data、capability --check、CoordinateGate/LevelIdGate；这些不是本席 PASS，仅作者 R95 自报。R95 的 5-1 边界在本席探针的 finished5-1 replay/静态池对上，fresh5-1 144 项未由本席复跑。
- 音频：R95 diff 只动 `SeedChooserAdvisor`/`LevelScene.SeedChooser`/`R93W5M2Probe`/`World5M2CoreTests`/docs，未动 `PlaySfx` 调用点；本席未做听感/波形/实际音轨（窗口 `--mute`）。未发现新音频缺陷，但这不是全量音频 PASS。
- 未自然打穿 20/30 波结算；未重扫旧关全量；未改 production/test、未 commit。

**最终判定（W5-M2 第三轮机制/音频席，HEAD 2e717f2）：FAIL — 1 个新 FAIL（W5M2R3-MECH-01：警告 modal 缺 LawnDialog 键盘 Y/Space/Return=YES、N/Esc=NO；Esc 误开暂停菜单）。R95 的顺序警告队列、实际池 Roof 警告、fly 保护来源三项修复经本席静态 + 独立双窗真窗探针复验 PASS；官方探针 67/0×2、Core 1957/0。**
