# W5-M2 第九轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m2-review9-data`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review9`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`dfc65bbcddd7337b9ee6c0b9e279022b54b04c5c`（`dfc65bb`，仅第八轮三席 PASS 文档；`git diff --stat dfeb5d9..HEAD -- src tests tools` 为空，产品与 R99 `dfeb5d9` 相同）。
> 开工 `git status --short` 为空；工作期间另一席新增未跟踪的 `docs/INDEPENDENT_W5_M2_REVIEW9_MECH_R141.md`（非本席）；本席仓内只新增本报告，未改 production/test、未 commit。仓外产物在 `D:\all\项目\DSH工作区\work\w5-m2-review9-data-r141\`、`runs\w5r9data_*` 与 `work\runs\w5r9off*`（下文相对 `D:\all\项目\DSH工作区`）。
> 原版对照：`work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。已读/核对 `docs/FIDELITY_GATES.md` 全文、`WORLD5_SCOPE.md`（首通/replay deferral/5-2 条款）、`W5_M2_R93`–`R99` 全文、`INDEPENDENT_W5_M2_REVIEW1..8_{DATA,MECH,VISUAL}_R141.md` 全部 24 份的结论/关键段、`W5_M1_R49..R93` 各轮标题与结论摘要。范围按 lead：只验 5-2 / 5-1 边界 / 近期改动，首通；W5 finished-adventure replay 按 W5_SCOPE/R96 明确 deferred，不重扫 pre-4-1/W4 旧全量。

## 0. 结论（先给 lead）

**PASS（本席数据 / 交互 / 预览范围，HEAD dfc65bb，800×600 与 1280×720-Wide，首通范围）— 未发现新 FAIL。**

| 项 | 本轮 fresh 实测 | 证据 |
| --- | --- | --- |
| 新角度 A：5-2 街景预览 BUNGEE 实点进图鉴 | **PASS（双窗）**：真指针 hover 到 BUNGEE 预览 → 共享 ToolTip 100×27；真指针点击 → 树暂停、打开 `Suburban Almanac - Zombies`，`SelectedZombieType=20`（BUNGEE），`Bungee Zombie` 文案/实时 reanim/高亮缩略图均实际绘出；关闭后 chooser 恢复 Interactive、tick 仍 4250、tooltip 恢复 | §2；run.log `:169,239,247`；`01_preview_bungee_tooltip.png`、`02_preview_bungee_almanac.png` |
| 新角度 B：警告 modal 背景点击 / 按住 YES 时键盘混合输入 | **PASS（双窗）**：modal 空白处点击被吞、不改选择且 0 cue；按住 YES 时真实 Escape 可静默 Re-pick，随后松鼠标不确认；重按 Start 队列重建；按住 YES 时真实 Enter 接受最后 ROOF 警告并确认同 6 卡，随后松鼠标安全；自然进 Battle 20 波/6 卡/20 盆/sun50 | §3；run.log `:265,268-269,282,341` |
| 新 seed 20261279 + 真实 post-5-1 profile | **PASS（双窗）**：真实 R175Win profile（Level42/Unlocks35/finished=false）→ Intro(6000)/Dave0/街景 slots==handles==9/house 非空 → 4250 Interactive chooser 34 卡/req6/firstTime=true/replay=false → 自然到 Battle | §4；run.log `:53-55,70-71,87-89,167-248,261-282,341` |
| 自写独立探针 | **800×600: 26 PASS / 0 FAIL；1280×720-Wide: 26 PASS / 0 FAIL**（exit0；每窗各 3 张截图） | run.log `:344` 两窗；§1、§6 |
| 官方 W5-M2 探针 `R93W5M2Probe` | **双窗 93 PASS / 0 FAIL**（scratch HEAD 源树，无 locale 覆盖 runner） | `work\runs\w5r9off_800\run.log:1754`；`work\runs\w5r9off_1280\run.log:1762` |
| 官方 5-1 边界 `R49W5M1Probe` | **双窗 144 PASS / 0 FAIL**（同上；25 盆、FLOWER_POT 奖励/路由边界等既有断言） | `work\runs\w5r9off51_800\run.log:2425`；`work\runs\w5r9off51_1280\run.log:2425` |
| 数据/路由未漂移 | **PASS**：5-2 roof5、pool34 末项 FLOWER_POT 且不含 KERNEL_PULT、20 波 flags[9,19]、reward KERNEL_PULT、next5-3、无 replay opt-in；5-1 pool33/10 波；42 routed，5-3 仍 pending v2 | run.log `:46-47`；§4 |
| Scratch 构建 | `dotnet build PVZGodotZP.sln -c Debug` → **0 errors**（159 warnings，既有/scratch） | `work\w5-m2-review9-data-r141\scratchproj` |

**一句话**：本轮换了两个前八轮未动态覆盖的角度（街景新类型 BUNGEE 的真实点击→图鉴闭环、警告 modal 的「按住鼠标 + 键盘」交叉输入）并换新 seed/真实 profile，在 800×600 与 1280×720-Wide 均通过；官方 5-2 与 5-1 回归也双窗全绿，**未发现新 FAIL**。

## 1. 只读边界 / scratch / 本轮实测

- 主仓只读：未改 production/test、未 commit。工作期间只有另一席的 `docs/INDEPENDENT_W5_M2_REVIEW9_MECH_R141.md` 出现在 `git status`；本席落盘后仅新增本报告。
- 仓外 scratch：从 REVIEW8 DATA 的 scratch 复制到 `work\w5-m2-review9-data-r141\scratchproj`；`src` 逐文件 SHA256 比对主仓：仅主仓构建输出 `bin/obj` 与旧 data 席专用 probe 文件差异，其余 production `src` 哈希一致；新增 `src\Dev\W5Review9DataR141Probe.cs/.tscn`（不复用 R8 断言）。Scratch `dotnet build PVZGodotZP.sln -c Debug` 0 errors。
- Runner `work\w5-m2-review9-data-r141\run-scratch9.ps1` 由任务 `work\r142-chooser-rerun.ps1` 同构改到 scratch，新增 `--realprofile=`、`--seed=20261279`、`--locale=en --lang=en`。真窗 800×600/1280×720、`Engine.TimeScale=0`，真实 `Viewport.PushInput` 鼠标、真实 `Input.ParseInputEvent` 键盘；所有坐标按内容偏移 `_offset`（wide=133）换算。
- 官方探针运行 `work\w5-m2-review9-data-r141\r9-official-nolocale.ps1`：同任务 runner 的副本，仅把 project 指到 scratch、去掉 CLI 的 `--locale/--lang`（沿用前轮 OBS-6 的非产品证据口径：默认 runner 会覆盖官方探针内 CN 段 3 条假 FAIL）。两次官方双窗均跑在 scratch 同一构建 DLL 上。
- 首趟 `runs\w5r9data_800\run.log` 为 25 PASS/1 FAIL：唯一 FAIL 是本席夹具误要求 `AlmanacOverlay.LastDrawCount>0`，树暂停下该 diag 字段实测 0，但 `ActiveInLevelAlmanac.Visible=True` 且截图 `w5r9data_800_02_preview_bungee_almanac.png` 清楚渲染完整 Bungee 图鉴（实时图、名字、文案、26 缩略图）；不是产品缺陷。改为断言 `Visible` 后，最终 800b 与 1280 均 26/0（见 §6 证据与 §7 诚实边界）。

## 2. 新角度 A — 5-2 街景 BUNGEE 预览的真实 hover / click → 图鉴 → 恢复

**原版锚点**：`SeedChooserScreen.cpp:1024-1033` — chooser 中非 bank/按钮的点击先 `ZombieHitTest`，若为 `ZOMBIE_WAVE_CUTSCENE` 且非 REDEYE_GARGANTUAR，则 `SOUND_TAP` + `DoAlmanacDialog(SEED_NONE, zombieType)->WaitForResult(true)`，随后 `MakeSureMusicIsPlaying(MUSIC_TUNE_CHOOSE_YOUR_SEEDS)`。街景数量 `CutScene.cpp:579-590` 逐类 `clamp(c*cap/total,1,c)`。项目实现：`src\Level\LevelScene.SeedChooser.cs:835-852`（真点预览）、`:1618-1641`（命中与图鉴条目）、`src\Level\LevelScene.Almanac.cs:82-143`（in-level 图鉴直开 zombieType）。

- Fresh seed **20261279**，真实 post-5-1 profile：wave plan 总 59 只含 2 FLAG → 候选 57；候选类型计数 `[0:33, 2:11, 3:4, 4:3, 20:6]`；BUNGEE 按源帽 1 → `[33,11,4,3,1]`，cap=10：`floor(c*10/57)` 后逐类 clamp min1 = **5/1/1/1/1 = 9**。项目实际 `StreetSlots=9`、`PreviewHandles=9`、`Entries=[Z_01x5(c=33),Z_02x1(c=11),Z_05x1(c=4),Z_03x1(c=3),Z_21x1(c=1)]`，**逐项与独立手算 oracle 一致**（`run.log:47-70`）；包含新 W5 类型 BUNGEE 1 只（位置 `(950,50)`）。
- 真 hover：find hit point via private `ChooserPreviewZombieAt` → actual pointer center `(608.625,57.1875)` 800 / `(874.625,57.1875)` 1280（偏移+133）；`_chooserLastTooltipRect=(582,155,100,27)` / `(715,155,100,27)`，hit=`BUNGEE_ZOMBIE`。800 截图目检：`Bungee Zombie / click to view`，悬停框与街景位置正确；wide 同。
- 真 pointer down/up 点击该点：`LEVEL chooser ALMANAC preview click type=20 id=BUNGEE_ZOMBIE`；`IsInLevelAlmanacOpen=True`、`GetTree().Paused=True`、`Overlay.Page=Zombies`、`SelectedZombieType=20`、`CurrentNameText='Bungee Zombie'`、`CurrentTitle='Suburban Almanac - Zombies'`、description 274 字符真实排版、`LiveReanimCount=1`；日志 `ALMANAC loaded Zombie_bungi`。截图 `02_preview_bungee_almanac.png` 目检：左侧第 21 个 Bungee 缩略图高亮，右侧 live Bungee 植物图/名称/“attacks from above…” 文案完整，无 raw key、无空白。
- `ov.Close()` 后：`IsInLevelAlmanacOpen=False`、`treePaused=False`、`Phase=Chooser`、UI=`Interactive`、34 卡仍同、bank0、未确认 0；`rt.TimelineTick=4250` 与打开前相同（图鉴期间冻结）；再 hover BUNGEE，tooltip rect 恢复 100×27。双窗同（`run.log:169-248`）。
- 该角度与 R7/R8 只查「预览存在/数量」不同：本轮首次**真正按到 BUNGEE 预览并实走图鉴打开/直选 type20/关闭恢复**，覆盖 W5 新预览类型，不把 Bungee 当作旧通用 Z_01 的替代。

## 3. 新角度 B — 警告 modal 的边界交互与按住鼠标时的混合键鼠

**原版锚点**：`SeedChooserScreen.cpp:610-698` 的 `OnStartButton` 逐条 `DisplayRepickWarningDialog`，YES 才继续下一检查，全过才 `CloseSeedChooser`；`LawnDialog::MouseDown` 按下记按、MouseUp 仍同按钮才 ButtonDepress（R97 既有结论）。本轮测的不是重复常规点击，而是弹窗作为 modal 吞掉背景输入及 pointer-held/keyboard 交错时有无 stale state。

真视口 pointer 依次点 6 张**无日照且无 FLOWER_POT**的 5-2 池卡：`PEASHOOTER, WALL_NUT, CHERRY_BOMB, SQUASH, SNOW_PEA, CHOMPER` → bank6、confirmed0。Start：`WARNING_SHOW 1/2 SUN`，队列 `[SUN,ROOF]`。

| 检查 | 双窗实测（800 与 wide 同值） |
| --- | --- |
| B3 modal 空白体（content 400,300）真 click | warning 仍 `SEED_CHOOSER_SUN_WARNING`/queue2/选择同 6；`CueLog 8→8`；Phase Chooser，confirmed0 |
| B4 真 pointer-down YES | `_chooserPressedButton=WarningYes`、警告仍 SUN idx0；CueLog 恰 +1 `sfx:gravebutton.ogg`（无 tap） |
| B5 仍按住 YES，同时真实引擎 `Input.ParseInputEvent(Escape)` | 静默 Repick：warning/queue 清空、Phase Chooser/Interactive、同 6 未确认、`paused=false` |
| B6 此时松鼠标仍在 YES 上 | **不确认/不损坏**：仍 Chooser/Interactive、confirmed0、`_chooserPressedButton=None` |
| B7 再真 Start | 重算同一顺序 `[SUN,ROOF]` queue2；非 stale |
| B8 真 click YES | 接受 SUN → 第二条 `SEED_CHOOSER_ROOF_WARNING`，仍 Chooser、同 6 未确认 |
| B9 按住 YES 同时真实引擎 `Enter` | 接受最后 ROOF → warning/queue 清空、Phase `LawnLay`、`ChooserSelected` 恰为上述六张 |
| B10 再松鼠标 | Phase/确认 6 卡不变，无二次确认或异常 |
| B11 自然 ReadySetPlant→Battle | Phase Battle，`WaveCount=20`、plan20、`BattleCards` 恰为所选 6、`RoofFlowerPotsPlaced=20`、Sun50、LastMusicTrack=`grazetheroof` |

证据：`runs\w5r9data_800b\run.log:258-341`，`runs\w5r9data_1280\run.log:258-341`（同号 by identical log layout）；`03_battle_after_modal_mixed_input.png` 两窗目检：战斗 6 卡对应所选、4 列 20 个盆、背景 roof、sun50。**未发现新 FAIL。**

## 4. 数据 / 路由 / 首通范围复核

- 静态独立核对（`GameDataLoader.LoadEmbedded`）：5-2 `terrain=roof rows5`；`chooser.pool=34`，末项 `FLOWER_POT`，不含 `KERNEL_PULT`；`waves.count=20`、`flagWaves=[9,19]`；`reward.seeds=[KERNEL_PULT]`；`nextLevel=5-3`；`FinishedAdventureReplaySchedule=false`；5-1 pool=33/waves=10；`LevelSceneRoute.IsImplemented` 计数 **42**，5-3 仍 false。日志两窗 `:46-47`。
- 真实 post-5-1 profile：`work\w5-review2-data\runs\r2_chain_r175_800\profiles\R175Win_r2_chain_r175_800.json` 复制到每 run 的 `profiles\real_after51_<tag>.json`（不改原文件）。加载为 `name=R175Win, Level42, Unlocks35 (含 FLOWER_POT/CABBAGE_PULT), Coins32, AdventureFinished=false, 无 KERNEL_PULT`。
- Boot 5-2：Phase Intro；IntroEndTick6000、DaveShift0、StreetSlots=9、PreviewHandles=9、House=`R175Win's House`、ChooserPool=34；自然推 tick 到 **4250** 才 `Phase=Chooser`，UI=Interactive，34 卡==pool 序，required6，firstTime=true，replay=false，bank0，ChooserSelected空，预览仍 9 个在 chooser 中（源 SeedChooserScreen 1024-1033 用预览做图鉴命中）。日志 `:49-70,89-98`。
- W5 finished replay 按 R96/W5_SCOPE=deferred，本席不宣称已实现，也不把旧 profile 的 fallback/重入债务当新 FAIL；本轮不重扫 pre-4-1 / W4 全量。`presentation.gameOverArt` 旧名、R7/R8 已记 OBS（post-5-2 重入、X 等）保持既有边界，不重报、未重验。

## 5. 官方回归（scratch 同 HEAD 源，双窗）

| 探针 | 800×600 | 1280×720 Wide | 日志 |
| --- | --- | --- | --- |
| `R93W5M2Probe`（5-2 数据/intro/chooser/警告/键盘/tooltip 等） | **93 PASS / 0 FAIL**, exit0 | **93 PASS / 0 FAIL**, exit0 | `work\runs\w5r9off_800\run.log:1754`（2108 行，328047 B）；`work\runs\w5r9off_1280\run.log:1762`（2110 行，328030 B） |
| `R49W5M1Probe`（5-1 边界/主链） | **144 PASS / 0 FAIL**, exit0 | **144 PASS / 0 FAIL**, exit0 | `work\runs\w5r9off51_800\run.log:2425`（3094 行，466262 B）；`work\runs\w5r9off51_1280\run.log:2425`（3091 行，466299 B） |

说明：以上是 scratch（与主仓源哈希一致）实跑结果，不是只引用作者报告。运行时间约 30s、29s、27s、25s；`R93W5M2Probe` 自带 CN/EN 段，故运行无 locale 覆盖 runner（否则已知 3 条假 FAIL）。

## 6. 证据索引与哈希（相对 `D:\all\项目\DSH工作区`）

- **本席最终 run**：
  - `runs\w5r9data_800b\run.log` — 69929 B，SHA256 `D8304CF6F262B39C7019CD9D3C122BE8F29A89E4A53B67A81282EDCC670F58A9`；`R9D SUMMARY tag=w5r9data_800b wide=0 pass=26 fail=0`（:344）。
  - `runs\w5r9data_1280\run.log` — 69948 B，SHA256 `BAEB635A0D4840338B641D03A4632FFEFA91355C69103FD093D5E3E219AA7759`；`R9D SUMMARY tag=w5r9data_1280 wide=1 pass=26 fail=0`（:344）。
- **本席截图**（均 800×600 / 1280×720）：
  - `runs\w5r9data_800b\w5r9data_800b_01_preview_bungee_tooltip.png` SHA256 `A9600E44E66531979427B12173673DF8D91D4A25C14AC999AB3D750728015926`；`..._02_preview_bungee_almanac.png` `3AD6743535754C9A95B573CE70FFDE67CA423D1BD88CE306DC29DA1FD7127B54`；`..._03_battle_after_modal_mixed_input.png` `863D8ECE635D40C6A9D931ACBF903F67D6E313D4E7EBB261B2943DE8A7CE166B`。
  - `runs\w5r9data_1280\w5r9data_1280_01_preview_bungee_tooltip.png` `7915DCD29D9CA8FFD16D3637D4535DC17A12200F4F840AFAFDD15988244DD29A`；`..._02_preview_bungee_almanac.png` `3B0299617F78B6D14BD044C1E2DA1B22E27F93373DD0B9009D7503785F55E5B3`；`..._03_battle_after_modal_mixed_input.png` `22C5B67BC6DB34A8B85EDBDC501F9FD3D5376A61C78A5BCD6AC98608ED13DF10`。
- **首趟夹具异常（非产品）**：`runs\w5r9data_800\run.log`，`R9D SUMMARY ... pass=25 fail=1`（:344）；唯一 FAIL 是 `AlmanacOverlay.LastDrawCount==0` 的 diag 字段在 tree-paused 不更新，`ActiveInLevelAlmanac.Visible=True` 且同 run 截图的完整 Almanac 页面可见。改断言为 Visible 后 800b 双窗全绿；不把首趟算最终结果。
- **官方回归日志哈希**：`work\runs\w5r9off_800\run.log` `FD6AF02BF52E0593471F86A3A8C00ABDDE2194447A57A5680D0FA3B74BF13ABD`；`w5r9off_1280` `15636066FC30DD8E7A64340EDF918F5F1A1E171AF18AB8620D03E897AD135714`；`w5r9off51_800` `C96EE52D38BD08E70A8552485CC41D59011BCC418E5C289E00303D69384727F3`；`w5r9off51_1280` `FBF1439B732FD0B19C3AE05779681B107E7FEFABE6AC819AA56CF7C3DF33A493`。
- **本轮 scratch/探针**：`work\w5-m2-review9-data-r141\scratchproj\src\Dev\W5Review9DataR141Probe.cs`（28963 B，SHA256 `ABEEF0D1253626B59DC74B3283C75C853DB4556DDA214013FE576B450FDAE908`）、`.tscn`；`run-scratch9.ps1`；`r9-official-nolocale.ps1`。源码锚点：`src\Level\LevelScene.SeedChooser.cs:840-852,1618-1641,968-1107`；`src\Level\LevelScene.Almanac.cs:82-143`；`src\Data\SeedChooserAdvisor.cs:178-207`；原版 `PvZ Lawn\Widget\SeedChooserScreen.cpp:1024-1033,610-698`；`CutScene.cpp:579-590`。

## 7. 诚实边界 / 未做

- 未跑 Core / validate-data / selftest / golden / CoordinateGate / LevelIdGate / capability（本轮聚焦数据/交互/预览，lead 要求尽快收敛）；不引用作者/前轮绿数当本轮独立结果。Scratch solution build 0 errors 已独立确认；官方 R93/R49 双窗已实跑。
- 未自然打完 20 波（本席到 Battle 20 波/20 盆即停）；奖励/持久化/NEXT LEVEL 属 R7/R8 已独立验并经 R99 修，无新改动，本轮不重跑。`--mute` 下只读 CueLog，不评听感/电平；未做 1920×1080/全屏/HD/CN 全量（CN 由官方 800/1280 回归覆盖）。
- 未重扫 pre-4-1 / W4 旧全量、未验 W5 finished-adventure replay（按 W5_SCOPE/R96 deferred）、未改 production/test、未 commit。

**最终判定（W5-M2 第九轮数据 / 交互 / 预览，HEAD dfc65bb，产品同 dfeb5d9，首通范围）：PASS — 未发现新 FAIL（0）。** 自写探针双窗 26/0；官方 R93W5M2 双窗 93/0；官方 R49 双窗 144/0。新角度 BUNGEE 预览→图鉴→关闭恢复与 modal 的 pointer-held+keyboard 混合路径均成立。仓内只新增本报告。