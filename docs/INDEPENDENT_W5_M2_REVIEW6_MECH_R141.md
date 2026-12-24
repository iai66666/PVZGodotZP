# W5-M2 第六轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m2-review6-mech`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review6`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`31a53f98e41493559011e140db4be6f99a882c5c`（`31a53f9`，R98 第5轮修复）。开工 `git status --short` 为空；落盘时只多出另席未跟踪的 `docs/INDEPENDENT_W5_M2_REVIEW6_VISUAL_R141.md`。本席只读：未改 production/test、未 commit，仓内只新增本文件；全部 scratch / 日志 / 截图在仓外 `work\w5-review6-m2-mech-r141\`（下称 `R6DIR`）与 `runs` 子目录。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。`work`/`runs` 未注明的均相对 `D:\all\项目\DSH工作区`。
> 已读：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` 的 5-2/5-1、首通/replay deferral、§3.3 警告/音频相关段；`docs/W5_M2_R93.md`..`R98.md` 全文；`INDEPENDENT_W5_M2_REVIEW1..5_*` 的标题/结论与 MECH 全文；`W5_M1_R49..R93.md` 逐份标题/结论。
> 范围：只验 5-2 / 5-1 边界 / R97–R98 近期改动与 Start 警告音频/全链；不重扫 pre-4-1 与 W4 旧全量；W5 finished replay 按 R96/W5_SCOPE 明确 deferred（不要求 pool49 回放/全部图）。**按 lead 02:55 “立即落盘、不再扩跑”指示，本轮未再补跑自写探针的 1280-Wide 版（官方探针 800 与 1280-Wide、R49 800 与 1280-Wide 均已在收束前实跑完），下面如实区分。**

## 0. 结论（先给 lead）

**PASS（机制/音频席，HEAD 31a53f9）— 未发现新的 FAIL。**

- 第五轮唯一 FAIL **W5M2R5-AUDIO-01（警告出现瞬间多播 buzzer.ogg）已在 R98 修好**：静态 diff 只删 `LevelScene.SeedChooser.cs` 的 `decisions.Count>0` 分支那一条 `_audio.PlaySfx("buzzer.ogg",-8f)`（并加源注释）；本席独立真窗 800×600 与新写探针全链复验 **Start down = 恰一次 tap → up 弹 SUN 警告新增 cue = 0（无 buzzer/tap）**；全链总 cue 增量恰 `[sfx:tap.ogg, sfx:gravebutton.ogg, sfx:gravebutton.ogg]`，无 buzzer（§1）。
- R98 同时清理的 R97 重复 `SeedChooserPolicy.Evaluate` 只删了重复同参调用（`LevelRuntime.cs:211-226` 现在每构造恰 1 次），不影响结果（§3）。
- **Dave-locked buzzer 保留**：全 SeedChooser 仅 `LevelScene.SeedChooser.cs:863` 还有 `buzzer.ogg`（`LevelScene.cs:4072` 是战斗卡拾取失败，与选卡器无关）；本席用合成 InBank+CrazyDavePicked fixture 注入后真点该卡，CueLog 恰 `buzzer.ogg` 一次、无 tap、FlashWarning=70、卡仍 InBank（§2-E，合成夹具非首通可达路径）。
- 全部 28 条独立断言 PASS（800×600，新种子 20261401..406，新探针）；官方 R93W5M2 播报 81/0 ×2 窗、R49 5-1 144/0 ×2 窗、Core 1957/0。

| 本席 fresh 检查（HEAD 31a53f9） | 结果 | 证据（相对 R6DIR，除 core.log 外） |
| --- | --- | --- |
| `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --nologo`（主仓） | **1957 passed / 0 failed / 0 skipped**，exit0 | `core.log`（SHA256 B4B4EFEA…） |
| 官方 `R93W5M2Probe` 800×600（**不传 --locale/--lang**，profile EN；首跑带 build） | **81 pass / 0 fail**，exit0，13.7 s | `runs\r6mech_official_800\run.log:1185` SUMMARY；R98 断言 `:184,:187` |
| 官方 `R93W5M2Probe` 1280×720-Wide（同二进制 `-NoBuild`） | **81 / 0**，exit0，15.5 s | `runs\r6mech_official_1280\run.log:1193` |
| 官方 `R49W5M1Probe` 5-1 边界 800×600 | **144 / 0**，VALUES 91/0，25 pots，reward FLOWER_POT | `runs\r6mech_r49_800\run.log:2425` |
| 官方 `R49W5M1Probe` 5-1 边界 1280×720-Wide | **144 / 0**，VALUES 91/0 | `runs\r6mech_r49_1280\run.log:2425` |
| 本席新写独立 scratch 探针 `W5M2Review6MechProbe` 800×600（新 seed 20261401..406） | **28 pass / 0 fail**，exit0，13.2 s | `runs\r6mech_indep_800\run.log:1047` SUMMARY；FAIL 行数 0 |
| scratch 构建（`PVZGodotZP.csproj -c Debug`） | **0 errors**（156 warnings 为既有） | `runs\r6mech_indep_800\build.log` |
| 主仓 `dotnet build`（官方 800 runner 内） | exit0 | `runs\r6mech_official_800\build.log` |

## 1. W5M2R5-AUDIO-01 的 R98 修复复验 — PASS（独立新 seed，800×600）

### 1.1 静态（HEAD 31a53f9）

- `git show --stat 31a53f9`：仅 `src/Level/LevelScene.SeedChooser.cs`（+4/-1）、`src/Level/LevelRuntime.cs`（+1/-4）、`src/Dev/R93W5M2Probe.cs`（+5/-1，仅测试断言）、R97/R98 文档；未动数据/旧关/W4/路由。
- `src/Level/LevelScene.SeedChooser.cs:1003-1016` `TryStartChooserCheckingWarnings`：`decisions.Count>0` 分支只剩 `_chooserWarningQueue.AddRange(decisions)` → 日志 → `ShowChooserStartWarning(decisions[0])`；**该分支已无任何 PlaySfx**。`ShowChooserStartWarning`（:974-987）本身不放音。
- `AcceptChooserWarning`（:1024-1045）与 `RepickChooserWarning`（:1048-1056）静默；`HandleChooserWarningDialogPress`（:1061-1074）只在 YES/NO pointer-down 播 `gravebutton.ogg`(-6f)；`HandleChooserWarningKey`（:1079-1085）Y/Space/Enter/KpEnter、Esc/N 全部静默。
- 全 `src/Level/LevelScene.SeedChooser.cs` 仅剩 :863 一处 `buzzer.ogg`（`hit.CrazyDavePicked` 的 InBank 分支，源 SeedChooserScreen.cpp:1059-1063），:716/:759/:808/:816/:831/:847 的 tap 分别是选卡/退卡/Start/Almanac/Reselect/preview Almanac（源对应 830/849/1009/1007/…，非警告路径）；:800 为 Menu gravebutton（源 1005）。
- 原版锚点确认“源静默”：SeedChooserScreen.cpp:556-566 `DisplayRepickWarningDialog` → `LawnMessageBox` 无 `PlaySample`；:610-698 `OnStartButton` 全链只有 `DisplayRepickWarningDialog` 顺序链，无任何 `PlaySample/PlayFoley`；CloseSeedChooser (:1089-1107) 与 CutScene::EndSeedChooser (:1340-1346) 无音频。Start mouse-down 的 `SOUND_TAP` 在 SeedChooserScreen.cpp:1007-1010；SOUND_BUZZER 只在 :1061。
- 官方 `R93W5M2Probe` 的 R98 新增断言（`src/Dev/R93W5M2Probe.cs:` HEAD diff 240-250 区）：独立实跑 `r6mech_official_800\run.log:184`（Start down 6→7 `[sfx:tap.ogg]`）与 `:187`（up 后 6→7→7、upNew=[]、SUN/queue2/EN/Interactive/unconfirmed）均 PASS；1280-Wide 同两断言也 81/0。

### 1.2 本席独立动态（新写 scratch 探针，不复用作者断言）

情形 A：fresh 5-2（profile Level42/AdventureFinished=false/Language=en，seed **20261401**）→真实 Intro→Chooser Interactive（pool34/required6/firstTime/bank0，`run.log:158`）。用真实 chooser pointer 选 **6 张无日照且无 FLOWER_POT**、且与上一轮不同的一组：
`[POTATO_MINE, CHOMPER, REPEATER, PUFF_SHROOM, FUME_SHROOM, SQUASH]`（`:165`，bank6/选区精确同）。

| 步骤 | 本席实测（`runs\r6mech_indep_800\run.log`） | 原版应有（逐行对照） | 结果 |
| --- | --- | --- | --- |
| Start pointer-down（bank6） | `:166` CueLog 6→7，new `[sfx:tap.ogg]`；warning 未出现；pressed=Start | SeedChooserScreen.cpp:1007-1010 `SOUND_TAP` 一次 | PASS A3 |
| Start pointer-up → 警告出现 | `:169` 7→7，**new=[]**；SUN idx0/queue2、官方 EN 句 `You haven't chosen any sun producing plants, are you sure you want to continue?`；Chooser/Interactive/unpaused/unconfirmed6/pressed None | :610-698 → LawnMessageBox 全程**无** PlaySample | **PASS A4（R98 修复成立）** |
| 警告显示中再点 Start 矩形 + 点对话框 body (400,300) | `:171` CueLog 不变、key 仍 SUN idx0/queue2、pressed=None、无确认 | LawnDialog modal 拥有输入，背景不响应；无样本 | PASS A5（新角度） |
| SUN 警告 YES pointer-down | `:172` 7→8，new `[sfx:gravebutton.ogg]`；pressed=WarningYes；仍 SUN idx0 未确认 | LawnDialog.cpp:197-207 ButtonPress→SOUND_GRAVEBUTTON | PASS A6 |
| SUN YES pointer-up | `:175` 8→8，new=[]；→ `SEED_CHOOSER_ROOF_WARNING` idx1/queue2，官方 EN 句 `Are you sure want to play this level without flower pots?`；仍 Interactive/unconfirmed6 | Dialog→下一条 LawnMessageBox 无样本 | PASS A7 |
| ROOF 警告 YES down | `:183` 8→9 `[sfx:gravebutton.ogg]` | 同上 SOUND_GRAVEBUTTON | PASS A8 |
| ROOF YES up | `:183` 9→9；清 warning/queue；确认6→LawnLay | ButtonDepress→CloseSeedChooser 无样本 | PASS A8 |
| 全链 cue 差分 | `:184` 自 Start 前起 **恰 [sfx:tap.ogg, sfx:gravebutton.ogg, sfx:gravebutton.ogg]**，全链无 `sfx:buzzer.ogg` | tap×1 + gravebutton×2 | PASS A9 |
| 确认后到 Battle | `:242` Phase=Battle，waves=20，flags=[9,19]，base9=4，非 replay | 首通 20 波 | PASS A10 |

即：R98 删除的正是唯一多出的声音；警告“出现”与连续两条警告切换时均为 0 新 cue；原始 START down tap 与 modal 按钮 down gravebutton 仍各恰一次、up 零次。截图 `r6mech_indep_800_a_sun_warning_after_r98.png`、`..._a_roof_warning_after_sun_yes.png`（`:166`附近、`:183`前 Shot 行已记）。

## 2. Start 警告全链 / 音频边界复验（本席独立 800×600，新 seed）

除 A 外，本席新写探针还覆盖以下**此前轮次未测/不同组合**的角度（均为新 profile + 新 seed，真实 `HandleChooserPointerDown/Up`、`Input.ParseInputEvent` 键、真 CueLog）：

| 场景 | 实测 | 证据 / 结果 |
| --- | --- | --- |
| **B. 只弹 ROOF 单警告**（含 SUNFLOWER、无 POT；seed 20261402；[SUNFLOWER,PEASHOOTER,WALL_NUT,CHERRY_BOMB,CHOMPER,REPEATER]） | Start down +tap、up 0 cue → ROOF **queue1 idx0**、官方 EN 句；键盘 N=Repick 静默清空（未暂停、同6、未确认）；再 Start down +tap/up 0 → 仍 ROOF；键盘 Enter=YES 作为最后一条**静默确认**→LawnLay、confirmed6；全链 delta 恰 `[tap,tap]` | `:393` B1、`:395` B2、`:398` B3、`:405` B4、`:406` B5 — PASS |
| **C. 无警告直接确认**（SUNFLOWER+FLOWER_POT） | Start down 恰 +1 tap；up **0 cue**→清 warning/queue、LawnLay、confirmed6；总 delta 仅 `[tap]`，无 buzzer | `:563` C1 — PASS |
| **D1. Start 禁用（bank0）时点击** | down+up 均 **0 cue**、pressed=None、不弹警告不确认、仍 Chooser/Interactive | `:708` D1 — PASS；源 GameButton.cpp:230-233 `IsMouseOver` 对 mDisabled 返回 false |
| **D2. 按住 Start 后拖到外 100px 松开** | down 仅 +1 tap、release outside 取消（no warning/no confirm），pressed None，仍未确认6 | `:715` D2 — PASS；源 MouseUp:952-961 `IsMouseOver` false→无 ButtonDepress |
| **D3–D7. 纯键盘全链** | Start down/up 照旧 tap only→SUN queue2；Y(静默)→ROOF idx1；N(静默)→清空；再次 Start→SUN；Space→ROOF、Esc→清空（**不弹暂停**）；再次 Start→SUN；未知 A 被吞静默；Y→ROOF；KpEnter→静默最终确认6→LawnLay。全链 delta 恰 4×tap，无 gravebutton/无 buzzer | `:718` D3、`:722` D4、`:728` D5、`:739` D6、`:740` D7 — PASS |
| **E. 保留的 Dave-locked buzzer（合成夹具）** | 真实 pointer 选1张 PEASHOOTER 落地 InBank 后，反射置 `CrazyDavePicked=true`（首通无此字段正常来源，仅夹具）；点该 InBank 卡中心：CueLog **恰 +1 `sfx:buzzer.ogg`（无 tap）**，FlashWarning counter=70，卡仍 InBank，bank/selection 不变，pressed=None；release 0 cue；之后正常选 WALL_NUT 仍 +1 tap、bank2、两卡 InBank | `:888` E1、`:889` E2、`:891` E3 — PASS；静态仅 :863 一条 buzzer；源 1059-1063 |
| **F. 第6张仍在飞时立刻点 Start** | 第6张 pointer-down 后 `_chooserSeedsInFlight=1`、state=FlyingToBank；立即 Start down：先 LandAll（inFlight→0、state InBank、bank6）再恰 +1 tap；up 0 cue→SUN queue2/Interactive/unconfirmed6/选区6 | `:1043` F1 — PASS；对应源 MouseDown:981-987 先 LandFlyingSeed，再 1007-1010 SOUND_TAP |

**新 FAIL：无。** 未观察到任何多余/缺失 cue、状态机偏差、暂停泄漏或旧链回归。

## 3. 近期改动静态核对（无新问题）

- `LevelRuntime.cs:211-226`（HEAD）：`_chooserProfileSnapshot = BuildEffectiveChooserProfile(chooserProfile)` 后只调用 **1 次** `SeedChooserPolicy.Evaluate(..., _chooserProfileSnapshot, chooserPolicy)`，不再有 R97 草稿的重复 `var effectiveChooserProfile=...` 区块；无其它变量引用被删变量，构造/商店/Coins 使用同一 helper 不变（R97 已有，官方两窗 81/0 覆盖）。
- R97 的键盘静默、鼠标 down gravebutton / up 同按钮才 Accept/Repick 代码（:876-892、:1061-1085）仍在，R98 未改；官方 81/0 与 §2 键盘/指针结果保持。
- 本席未看到 R98 改数据/路由/旧关；`git show --stat 31a53f9` 仅 3 个源码文件（其中 1 个 Probe）+docs。未重扫数据全量（另席 DATA）。

## 4. 本轮新方法（相对 R1–R5）

1. **警告出现瞬间的 cue 差分复验**：上一轮在此抓到 W5M2R5-AUDIO-01；本轮新 seed/新 6 卡组合（无日照无 pot）复验 down 恰 1 tap、up 0 cue、连续两条警告切换 0 cue、最终确认 0 cue，并核对完整 delta 序列。
2. **警告 modal 后方的 Start 矩形与对话框 body 点击**：确认 modal 吞掉背景点击，0 cue、无提前确认（新边界 A5）。
3. **只弹 ROOF 的单警告 / 完全无警告** 两种组合的 Start-up-onward 音频（此前多聚焦 SUN→ROOF 双警告与 replay 升级链）：B/C 各 passes。
4. **禁用 Start 静默、按住 Start 拖出取消、第6张还在飞就点 Start**：音频+状态机一起验（D1/D2/F）。
5. **纯键盘完整多条队列**（Y→ROOF、N 清、Space→ROOF、Esc 清、Y→ROOF、KpEnter 最终确认、未知 A 吞掉）全部 0 cue；D3–D7。
6. **合成 Dave-locked fixture**（InBank+CrazyDavePicked=true）专门验证 R98 后保留分支的 buzzer + FlashWarning70，而不是只看静态（E）。
7. **新探针类 `W5M2Review6MechProbe`**（不复用作者探针断言/不复用上一轮断言文件）；新 profile 名与 seed 20261401..406；800×600 真窗。官方探针按无 locale 覆盖口径复跑（避免 R4 VISUAL OBS-01 的 CLI 覆盖冲突）。

## 5. 证据索引

相对 `D:\all\项目\DSH工作区\work\w5-review6-m2-mech-r141`（`R6DIR`）：

| 证据 | 路径 / 值 |
| --- | --- |
| 本席 runner（无 locale 覆盖；-Project 可切 scratch） | `run-official.ps1` |
| scratch 镜像（主仓 HEAD 31a53f9 的复制，仅加本席探针；关键 src hash 与主仓同） | `scratchproj`（`LevelScene.SeedChooser.cs` SHA256 前16=0EE72E70721D5637，`LevelRuntime.cs`=680073173CCD6C7F，`R93W5M2Probe.cs`=9CD048F7982A3835，`5-2.json`=171DC3D998D23E31） |
| 本席独立探针源码 | `scratchproj\src\Dev\W5M2Review6MechProbe.cs` + `.tscn`；SHA256 1469B85C7468D87748282C4A36F2864DC336E367171720EF86B9BC3AF73352A3（35,014 bytes） |
| 独立 800 log（1383 行） | `runs\r6mech_indep_800\run.log`（SHA256 5D6C67B246AE63919F6116658EADFFAEDA8CAAFA8A78AAE0D201FE2D769F08A2）；关键行：14 A00、158 A1、165 A2、166 A3、169 A4、171 A5、172 A6、175 A7、183 A8、184 A9、242 A10、393–406 B1–B5、563 C1、708 D1、715 D2、718 D3、722 D4、728 D5、739 D6、740 D7、888–891 E1–E3、1043 F1、1047 SUMMARY 28/0 |
| 独立截图 | `runs\r6mech_indep_800\*_a_sun_warning_after_r98.png`、`*_a_roof_warning_after_sun_yes.png`、`*_f_inflight_warning.png` |
| 官方 R93W5M2 800 / 1280-Wide | `runs\r6mech_official_800\run.log`（:1185 SUMMARY 81/0；SHA256 70F14EA74663637E8A0C6034836F9811A0038111DB324BCF6C91F1C9D995C9F6）；`runs\r6mech_official_1280\run.log`（:1193 81/0；SHA256 46EC32112BFD1681939A2EEDC567603AC30C07E5F498D44AAC4DEC7051BAA3C2） |
| 官方 R49 5-1 800 / 1280-Wide | `runs\r6mech_r49_800\run.log`（:2425 144/0；SHA256 71B324B3B68DC0BA9621937221056A97472BE59DA8EE9C0D1164DDBD04B65D90）；`runs\r6mech_r49_1280\run.log`（:2425 144/0；SHA256 5BACEBD8BFD2BFC4B40057D61BAE790EC76252B6E431CC161F0FB2B52BB2F430） |
| Core | `core.log`（1957 passed / 0 failed / 0 skipped；SHA256 B4B4EFEA3391B8C20672F88198E2456BCE3F20E6EAF3E6205A2A4F212D98893B） |
| scratch build | `runs\r6mech_indep_800\build.log`（0 errors；SHA256 4F7CA5EC983AA55ACCDF21A43D4CC976216774772861DFB39B3F27EA797D5647） |
| 原版锚点 | PvZ: `Lawn/Widget/SeedChooserScreen.cpp:556-566,610-698,952-961,977-1010,1056-1063,1089-1107`；`Lawn/Widget/LawnDialog.cpp:197-234`；`Lawn/Widget/GameButton.cpp:230-233`；`Lawn/CutScene.cpp:1340-1346` |
| 主仓锚点（HEAD） | `src/Level/LevelScene.SeedChooser.cs:863,876-892,974-1016,1024-1085`（:1009-1012 为 R98 无音注释）；`src/Level/LevelRuntime.cs:211-226`；`src/Dev/R93W5M2Probe.cs:` HEAD diff；`git show --stat 31a53f9` |

复现命令（要点）：
```powershell
# 官方 R93 5-2，双窗（不传 locale；800 带 build，1280 -NoBuild -Wide）
pwsh -NoProfile -File R6DIR\run-official.ps1 -Tag r6mech_official_800 -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn
pwsh -NoProfile -File R6DIR\run-official.ps1 -Tag r6mech_official_1280 -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn
# 本席 scratch 独立探针（800）
pwsh -NoProfile -File R6DIR\run-official.ps1 -Tag r6mech_indep_800 -Resolution 800x600 -Scene res://src/Dev/W5M2Review6MechProbe.tscn -Project 'D:\all\项目\DSH工作区\work\w5-review6-m2-mech-r141\scratchproj'
# R49 5-1 双窗 与 Core
pwsh -NoProfile -File R6DIR\run-official.ps1 -Tag r6mech_r49_800 -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn
pwsh -NoProfile -File R6DIR\run-official.ps1 -Tag r6mech_r49_1280 -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn
dotnet test D:\all\项目\PVZGodotZP\tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --nologo
```

## 6. 诚实边界 / 未做

- 按 lead 的收束指示，**自写独立探针只跑了 800×600**，未跑 1280-Wide 版本；官方 R93（81/0）与 R49（144/0）均实跑 800 与 1280-Wide 两窗。不把未跑的独立 1280 当已验证。
- runner 全程 `--mute`，音频结论来自 `rt.Audio.CueLog` 与原版源码 `PlaySample` 逐行对照；未录波/听感/音量电平验证（前几轮已列同一限制；`-6f/-8f` 增益不在 CueLog 对照内）。
- 未自然打穿 20 波到结算；A10 仅真实 Confirm→Seek 到 Battle 核对首通 20 波/flags。未跑 5-3..5-10；未重扫 pre-4-1 / W4 旧全量；另席 DATA/VISUAL 报告不在本席结论内。
- **E 的 Dave-locked 卡片是合成夹具**（反射在 scratch 运行时的 InBank seed 上置 `CrazyDavePicked=true`）：首通 W5 正常无 Dave 自动选卡，该分支仅用于证明 R98 “保留 Dave-locked buzzer”没被误删；不宣称首通可达该分支，不涉及 R96 deferred 的 pool49 replay。
- 未改 production/test、未 commit；主仓只新增本文件。scratch 镜像与全部日志只在仓外。
- 未做 build 之外的源码改动；主仓 `dotnet test` 会写 bin/obj 构建产物（gitignored，工作树不含改动）。

## 7. 最终判定

**W5-M2 第六轮机制/音频席，审定 HEAD 31a53f9：PASS — 未发现新的 FAIL。** R98 已修复 W5M2R5-AUDIO-01（Start down 恰一次 `tap.ogg` → up 弹警告 0 新 cue，无 buzzer），并保留 Dave-locked buzzer/FlashWarning 与 R97 的 modal 键盘静默、pointer-down gravebutton 语义；新 seed 独立探针 28/0、官方 R93 两窗 81/0、R49 两窗 144/0、Core 1957/0。按 lead 收束指示，独立探针未补 1280-Wide（如实列边界）。
