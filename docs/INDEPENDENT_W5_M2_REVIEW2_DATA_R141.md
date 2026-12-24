# W5-M2 第二轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m2-review2-data`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review2`。
> 项目 `D:\all\项目\PVZGodotZP`，审定 HEAD=`61767fbd145030092d7009c3eabb2c1a16c1a70f`（`61767fb`，W5-M2 首轮三审 8 类 FAIL 修复后）。开工/落盘前 `git status --short` 为空；未改 production/test、未 commit；仓内只新增本报告。全部新探针/日志在仓外 `work\w5-m2-review2-data-r141` 与 `runs\w5m2r42data_800b`。
> 原版对照：`work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。`work`/`runs` 相对 `D:\all\项目\DSH工作区`。
> 已读：`FIDELITY_GATES.md`、`WORLD5_SCOPE.md`、`W5_M2_R93/R94.md`、首轮 M2 三席 `INDEPENDENT_W5_M2_REVIEW1_*`、`W5_M1_R49..R93` 各轮标题/修法/结论、`W5_M1_R93.md` 全文。范围按 lead：只验 5-2 / 5-1 边界 / 近期改动；不重扫 pre-4-1/W4 旧全量。

## 0. 结论（先给 lead）

**FAIL — R94 确实恢复了 5-2 intro、30 波 replay、官方 EN 文案、tooltip 高度、FlashWarning、seed0 等；但新发现 1 个可真实到达、可复现的流程/交互 FAIL（多警告串联：点 YES 一次就提前确认），另有 1 个低严重度源码等价偏差（planted BLOVER 错误抑制 Flyer 警告）。本轮不可 PASS。**

| 编号 | 级别 | 摘要（均为 R94/当前 HEAD 新核出） | 实测证据 |
| --- | --- | --- | --- |
| **R2-DATA-F1** | **高（交互/流程；fresh 与 replay 均可达）** | **选卡 Start 的多个警告本应逐个 YES 继续，项目却点一次 YES 就直接 ConfirmChooser。** 原版 OnStartButton 的每个 `if (!DisplayRepickWarningDialog(...)) return;` 在 YES 时继续检查后面的 Sun→Roof、8 对升级等；项目 `HandleChooserWarningDialogClick` 的 YES 直接 `ConfirmChooser`，`EvaluateStartButton` 又只返回第一条。 | §2.1；`w5m2r42data_800b/run.log:399,407-408,573,581-582`；PvZ `SeedChooserScreen.cpp:610-698,556-565,599-607`；项目 `LevelScene.SeedChooser.cs:954-998` |
| **R2-DATA-F2** | 低（源码等价 / 当前 UI 无可达入口） | `EvaluateStartButton` 的 `flyProtectionPlanted` 把 **BLOVER** 当已种保护；原版 `FlyProtectionCurrentlyPlanted` 只查还活着的 **CATTAIL/CACTUS**，BLOVER 只在“已选卡”分支。纯数据 API 实测 BLOVER 已种 → 漏 Flyer 警告。当前 UI 不传 plantedSeedIds，故非本轮 5-2 实路缺陷。 | §2.2；`run.log:566-567`；PvZ `SeedChooserScreen.cpp:585-596,680`；项目 `SeedChooserAdvisor.cs:195-197` |

**已独立复验为 PASS 的 R94 主修：**
- 5-2 fresh 真窗 boot：`Phase=Intro, tick=0, IntroEndTick=6000, DaveShiftTicks=0, StreetSlots=10, PreviewHandles=10, HouseLabel` 非空；不调用 chooser 强推，自然推进到 **Chooser @4250**（`run.log:81-92`）。`intro` 8380/5 keyframes/last6000/types5/capacity10/chooseyourseeds/no Dave 数据齐（`:67-68`）。
- 5-2 fresh 34 卡==pool、req6、5 行、FLOWER_POT idx33；真实指针选 6 → Roof warning → 真 Re-pick → 真 YES（仅此单一警告）→ 真 Battle 6卡/20盆/sun50（`:93-95,110-181,...`）。
- 官方 EN 源文案加载：所有新 warning/dialog key 非空；真指针 PUFF 为 `Nocturnal - sleeps during day`，tooltip 50；SPIKEWEED 为 `Not recommended for level`；FLOWER_POT 无 warning 且仍39；Sun 文案为官方英文，Roof 文案为 `Are you sure want to play this level without flower pots?`，按钮 YES/Re-pick 正确（`:169-180,399-408`）。
- 8 对升级的 `FirstMissingUpgradeBase` 名字/顺序/占位符元数据经纯 advisor 逐对检查 PASS（最终探针 `A1 PASS`）；真实 replay 选 `GATLING_PEA` 无 `REPEATER` 的第一次警告和英文替换正确（`:573`）。
- finished-adventure replay（独立新 boardSeed=2）：pool49、MT oracle auto-picks `[SNOW_PEA,SUNFLOWER,STARFRUIT]`、bank3 locked；`WaveCount=30, plan=30, budgets=30, flags[9,19,29], b10=5, b29=12, b29 plain8/forced9/missing4/afterMissing10/spend10`，首通对照仍20/base10=4（`:555-560`）。
- Dave-locked 真指针点击：保持 bank3，Flash counter `70,69,60,50,40,0`，颜色红→黑→…→红（`:561-563`）。

## 1. 只读边界 / 新方法 / fresh 基线

- 只读：主仓未写代码/测试、未 commit；仅本报告落盘。新探针/构建只在 `work\w5-m2-review2-data-r141\scratchproj` 完整镜像（当前 HEAD 的 src/tests/tools/docs 刷新，原资产不变），不污染主仓。
- 相比作者 R94 探针/首轮 DATA 的新方法：
  1. **真实 Viewport 指针走“警告 YES 之后”的状态机**：fresh 无日照且无花盆的 6 卡，先得 Sun 警告，再点真实 YES，检查是否继续 Roof；replay 用独立 seed2 的合法6卡同时缺两个升级基础，检查首个升级 YES 之后是否继续第二条升级警告。R94/首轮只验了 Re-pick 或单条 YES。
  2. 独立 JS MT19937 oracle 取新 replay seed2（不是作者 seed20261225）；seed2 → `[SNOW_PEA,SUNFLOWER,STARFRUIT]` 与项目实拿逐字同。
  3. 直接调用公开 advisor 的 plantedSeedIds 参数做 source oracle（不在作者自比断言内）。
  4. fresh 真窗不调用 Settle 强推，逐步 `rt.SeekTo` 观察 Intro→Chooser 实际 tick=4250。

**fresh 基线**（`work\w5-m2-review2-data-r141\run-baseline42.ps1`，全部在镜像；日志同目录）：

| 门禁 | 实测 | 日志 |
| --- | --- | --- |
| solution build | exit0，**0 errors / 239 warnings** | `build.log` |
| Core tests | **1957 passed / 0 failed / 0 skipped** | `core2.log:3` |
| CoordinateGate | PASS **203 files** | `coordinate-gate.log` |
| LevelIdGate | PASS **183 files** | `levelid-gate.log` |
| capability `--check` | current | `capability-check.log` |
| `--validate-data` | exit0；levels=50，crossIssues=0 | `validate-data.log` |
| 1-1 selftest | exit0；**239 passes / 0 failures** | `selftest-1-1.log` |
| save golden | exit0；**pass=30 fail=0**；KNOWN-REJECT 同前 | `save-golden.log` |

> 透明记录：第一次 Core 63 failed 是默认 TEMP 的 ACL（`UnauthorizedAccessException`，同首轮 DATA 报告），不是产品断言失败；`run-core-retry.ps1` 把 TEMP/TMP 指到工作区 `tmp-core` 重跑 `--no-build` 即 **1957/0**（`core2.log`）。

## 2. 新 FAIL 明细

### 2.1 R2-DATA-F1 — 多警告不串联：接受第一条后提前确认，跳过剩余原版警告

**原版（PvZ `Lawn/Widget/SeedChooserScreen.cpp`）**
- `556-565` `DisplayRepickWarningDialog` 返回 `LawnMessageBox(...) == Dialog::ID_YES`：YES=true、Re-pick=false。
- `610-698` `OnStartButton` 是顺序检查，每个 `if (!DisplayRepickWarningDialog(...)) return;`：**YES 只表示允许继续到下一项检查，不是接受并关选卡**。只有所有分支都通过后 `698` 才 `CloseSeedChooser()`。
- fresh roof 具体顺序：`627-641` 无 SUNFLOWER/TWIN_SUNFLOWER/SUN_SHROOM→**SUN_WARNING**；YES 后继续到 `656-662` roof 无 FLOWER_POT（且 HasSeedType）→**ROOF_WARNING**；都通过才结束。
- replay 升级：`688-696` 依次 `CheckSeedUpgrade(GATLINGPEA,REPEATER)`、...、`CheckSeedUpgrade(WINTERMELON,MELONPULT)`、...共8对；`599-607` 每对 YES=true 后继续下一对，任一 Re-pick(false) 才整体 return。

**项目（`src/Level/LevelScene.SeedChooser.cs`）**
- `954-983` `TryStartChooserCheckingWarnings` 只调用一次 `EvaluateStartButton`，只展示**第一条** warning；`986-998` `HandleChooserWarningDialogClick` 的 YES 分支（`:993-995`）清 key/msg 后**直接 `ConfirmChooser(_chooserSelection.ToList())`**，没有从当前 warning 下标继续推进原版剩余检查。
- `src/Data/SeedChooserAdvisor.cs:178-200` 的 `EvaluateStartButton` 是“返回第一个命中”的纯函数；`198-199` 只返回 `FirstMissingUpgradeBase` 的第一对。因此这不是单纯 UI 文案问题，数据层也没有可续跑的剩余警告列表。

**A. fresh 真窗复现（`runs\w5m2r42data_800b\run.log`，真实 `GetViewport().PushInput` 指针）**
- 新建 fresh profile Level42/unlock34/未 finished；5-2 → Intro→Chooser→Interactive34卡，真实指针选6：`[PEASHOOTER,WALL_NUT,CABBAGE_PULT,SNOW_PEA,CHERRY_BOMB,TORCHWOOD]`（无日照、无 FLOWER_POT，bank6/6）。
- `:399` 真点 Start：`key=SEED_CHOOSER_SUN_WARNING text='You haven't chosen any sun producing plants, are you sure you want to continue?' phase=Chooser ui=Interactive` — 第一条正确。
- 真点 modal YES：`:407` `key='' phase=LawnLay ui=SlidingOut confirmed=6`；`:408` FAIL S3。**原版此时应切到 `SEED_CHOOSER_ROOF_WARNING` 并保持 Chooser/Interactive/未确认**（源码 627-662）。实际直接确认 6 卡，后续 Roof 警告永久被跳过。
- 对照：同一探针在“已选 SUNFLOWER 无盆”的单一 Roof 场景，真点 YES 后才应确认（W3 PASS）；所以项目把“单警告 YES=最终确认”写死，单条时可过，多条时错。

**B. replay49 真窗复现（同一日志，独立 boardSeed=2，合法 6 卡）**
- 独立 MT oracle 得 auto `[SNOW_PEA,SUNFLOWER,STARFRUIT]`（`:557` R1 PASS），bank3。真实指针加 `FLOWER_POT,GATLING_PEA,WINTER_MELON` 到 required6（正好容纳，无需超 required；无 REPEATER、无 MELON_PULT）。
- 真点 Start：`:573` `key=SEED_CHOOSER_UPGRADE_WARNING text='Are you sure you want to use the Gatling Pea without the Repeater?' phase=Chooser`；第一对正确。
- 真点 YES：`:581` `key='' text='' phase=LawnLay confirmed=6 selected=[SNOW_PEA,SUNFLOWER,STARFRUIT,FLOWER_POT,GATLING_PEA,WINTER_MELON]`；`:582` FAIL U3。**原版下一对 `WINTER_MELON` 缺 `MELON_PULT` 应再次弹 `SEED_CHOOSER_UPGRADE_WARNING`（含 Winter Melon/Melon-pult）并保持未确认**；项目直接确认。之后同一路径仍能进 Battle 30波/预算30（`:639` `R4 PASS`），说明不是崩溃，是警告门禁被绕过。

**影响 / 修法方向**：玩家在 Start 前可以只确认第一条警告就绕过其余所有原版警告（no-sun、no-pot、pool、Flyer、8对升级可叠加）。这不是“弹窗外观差异”。建议把 `EvaluateStartButton` 改为返回有序的全部待确认检查/当前起点的 next-warning，YES 时从下一项继续重评；直到队列耗尽才 `ConfirmChooser`。至少补两条真窗：Sun YES→Roof、GATLING YES→WINTER_MELON。

### 2.2 R2-DATA-F2 — planted BLOVER 错当 FlyProtectionCurrentlyPlanted（低；当前 UI 未触发）

- 原版 `SeedChooserScreen.cpp:585-596` 的 `FlyProtectionCurrentlyPlanted()` 逐活植物只比较 `SEED_CATTAIL || SEED_CACTUS`，**没有 BLOVER**。BLOVER 只出现在 `680` 的 `!PickedPlantType(SEED_BLOVER)`（已选卡保护）。
- 项目 `src/Data/SeedChooserAdvisor.cs:196` `flyProtectionPlanted = ... CATTAIL ... CACTUS ... || BLOVER`，多加了 Blover。`:197` 用它抑制 Flyer。
- 实测 `EvaluateStartButton(d52, picked:[SUNFLOWER,FLOWER_POT], firstTimeAdventure:true, waveZombieIds:[BALLOON_ZOMBIE], plantedSeedIds:[BLOVER])` 返回 **None**；按原版应为 **Flyer**（BLOVER 已种不算保护，pick 里无 CATTAIL/CACTUS/BLOVER 解除项）。同参 `plantedSeedIds:[CATTAIL]`→None 为正确对照（`run.log:566-567` A3）。
- **可达性诚实说明**：当前 UI `LevelScene.SeedChooser.cs:962-963` 没传 `plantedSeedIds`（默认空），5-2 的波表也没有 BALLOON；故当前 5-2 fresh/replay 真实玩家不会走到这条错误。它是 R94 新改的公开纯数据 API 的源码等价偏差，列低/非阻断，但建议修：`flyProtectionPlanted` 只留 CATTAIL/CACTUS。

## 3. 已核对 PASS 的更细证据（HEAD 61767fb，800×600 真窗 final run）

最终独立探针 `scratchproj\src\Dev\W5Review42DataProbe.cs`（SHA256 见 §5），日志 `runs\w5m2r42data_800b\run.log`：**R42D SUMMARY pass=28 fail=3**（3 FAIL = §2 三条 source-oracle；无其它 unexpected FAIL；exit1 按脚本约定）。

| 组 | 实测 | 结果 / 日志 |
| --- | --- | --- |
| D1/D2/D3 | 5-2 v3/34池/allowed5/waves20 flags9,19/reward/next；intro字段8380/5 kf/PLAYERS_ROOF/types[Z_01,Z_02,Z_05,Z_03,Z_21]/cap10/chooseyourseeds/dave null；5-1池33未改且不 opt-in；5-3/5-10仍不可路由 | PASS，`:64-68` |
| F1/F2/F3 | fresh boot Intro，IntroEnd6000 shift0 street10 handles10 house非空；自然 tick4250 变 Chooser；Interactive34==pool/req6/5行/FLOWER_POT idx33 | PASS，`:81-95` |
| L1/H1-H3 | 全部警告/dialog EN key 非空；真 hover PUFF 源文案+184×50红、SPIKEWEED 文案、FLOWER_POT 111×39无 warning | PASS，`:169-180` |
| W1-W3/B1-B2 | 真指针选6（有日照无盆）→Roof→真实 Re-pick保留6不确认→再次Start→真实YES→仅此单警告下确认→Battle 6卡/20盆/sun50 | PASS，`:110-...` |
| S1/S2 | fresh 无日照无盆6卡，真指针 bank6；Start 首警告为 **generic SUN**（非 NightSun），官方英文文案正确、仍Chooser | PASS（首警告本身），`:397-399` |
| R0/R1/R2/R3 | replay也Intro（boardSeed2 StreetSlots=9，容量内随机摆放，非缺陷）；MT oracle picks3 locked/pool49；30 waves/30 budgets/flags9,19,29/b10=5,b29=12,b29 plain8 forced9 missing4 afterMissing10 spend10；首通仍20/base10=4 | PASS，`:551-560` |
| M1 | 真指针点 Dave-locked bank卡：bank3保持；counter70→69→60→50→40→0；69/60黑、70/50/0红 | PASS，`:561-563` |
| A1/A2 | 8对升级（用 SUN_SHROOM作日照、无任何基础）逐对均 Upgrade且 to/from/Key正确；2-2无日照→Sun；2-1无Puff→PuffShroom；2-1有Puff无日照→NightSun | PASS，`:564-565` |
| U1/U2 | replay seed2 真实6卡（含两个缺基础升级）；Start 第一条 GATLING_PEA/REPEATER，英文替换无大括号（`Gatling Pea`/`Repeater`）正确 | PASS（首条）；`:573` |

## 4. 未跑 / 未证（不得写成 PASS）

- 按 lead 收束：**未跑 1280×720 独立探针**、未跑中文/HD/全屏/像素截图 A/B；只做了 800×600 新独立探针 + 完整 Core/门禁基线。首轮已修的数值/文案通过本轮 800 复验，不等于三席重验完成。
- 未重跑作者 R93/R94 探针、R49 5-1 专项（只静态确认 5-1 数据未动，基线覆盖）；未自然打穿 30 波 replay 结算；未穷举所有 seed（仅 20261241 fresh + 2 replay）；未听感。
- 未新写 30 波全部 budget 逐字段独立 JS oracle；本轮独立核对为 count/flags/base关键值/最终旗 forced/missing/spend + 首通边界，30 budgets 其余字段由 R94 作者报告与 Core 覆盖（不在本报告冒称逐字段）。
- R94 新加 `seeing_stars/art_challenge_wallnut/art_challenge_sunflower/last_stand` 等分支使用项目现有 `minigameMode` 词表里未出现的字符串，当前 route 无这些玩法；属未接/死分支，不算可达 FAIL，但不能当“全 OnStartButton 已接好”的通过证据。
- §2.2 的 BLOVER 偏差当前 UI 不传 plantedSeedIds，5-2 也不含气球波，故低且不单独阻断；阻断是 §2.1 的真实 fresh/replay 可达流程错误。

## 5. 证据索引（相对 `D:\all\项目\DSH工作区`，除注项目外）

- HEAD `61767fbd145030092d7009c3eabb2c1a16c1a70f`；落盘前主仓 `git status --short` 仅本报告（无 production/test 改动）。
- 原版：`work/pvz_research/_src/PvZ-Portable/src/Lawn/Widget/SeedChooserScreen.cpp:556-565,585-596,599-607,610-698`（Sun/Roof:627-662；升级:688-696；picked保护:680）。
- 项目：`src/Level/LevelScene.SeedChooser.cs:954-998`（TryStart…、YES→ConfirmChooser）；`src/Data/SeedChooserAdvisor.cs:163-200`（只返第一条、planted BLOVER 196）。
- 本轮独立源码：`work/w5-m2-review2-data-r141/scratchproj/src/Dev/W5Review42DataProbe.cs` + `.tscn`；runner `work/w5-m2-review2-data-r141/run-scratch42.ps1`；`probe-build.log`（exit0/0 errors/157 warnings）。
- **最终独立真窗日志**：`runs/w5m2r42data_800b/run.log`，1013 行，SHA256 `DEAD8CD3ADA81CAF15B2027390DC814D27DC431E698CF13C5A1B09DD769D6F96`；摘要 `:640`；关键证据 `:92,169,180,399,407-408,557-563,566-567,573,581-582`。
- 基线：`work/w5-m2-review2-data-r141/{build.log,core.log,core2.log,coordinate-gate.log,levelid-gate.log,capability-check.log,validate-data.log,selftest-1-1.log,save-golden.log}`；`run-baseline42.ps1`、`run-core-retry.ps1`。`core.log` 的 63 TEMP ACL fail 已由 `core2.log` 换 TEMP 的 1957/0 复验。
- 独立 MT19937 oracle：`work/w5-review-m2-mech-r141/oracle-dave-picks.js` 同实现（31-bit % range，seed+101+level+42）复算 boardSeed2 → `[SNOW_PEA,SUNFLOWER,STARFRUIT]`，项目日志 `:557` 实拿相同。

**最终判定（W5-M2 第二轮数据/交互/预览，HEAD 61767fb）：FAIL — R2-DATA-F1 多警告不串联（fresh Sun→Roof、replay GATLING→WINTER_MELON 两条真实指针复现，点一次 YES 即提前确认、绕过后续原版门禁）；R2-DATA-F2 为低严重度 planted Blover 源偏差。R94 的 5-2 intro、replay30、EN 文案/50px、FlashWarning、seed0/8对升级名等主修经 800 真窗与 1957 Core 基线确认存在；待修 F1 后按流程重验。**
