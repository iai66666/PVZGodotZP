# W5-M1 第十二轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review12-visual`（独立只读；未参与 R49–R71 的制作，也未参与前十一轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review12`。
> 项目：`D:\all\项目\PVZGodotZP`；`HEAD=afffb77d9df43b4d0171b1b973b377480f23b4e2`（afffb77，R71）。开工/收尾 `git status --short` 均为空。本席未改 production/test、未 commit；仓库内唯一新增为本文档。
> 原版：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。runner：lead 指定的 `work\r142-chooser-rerun.ps1`；独立探针的仓库外 runner 为 `work\r142-review12-visual-scratch.ps1`。
> 环境：Windows 真实窗口（非 headless）、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、en、800×600 与 1280×720 `-Wide`（可见 1066×600），无 HD、非全屏。
> 已读：FIDELITY_GATES、USER_BUG_LEDGER（A/B/F/G/J、V0–V9）、WORLD5_SCOPE、W5_M1_R49/R50/R52/R54/R56/R58/R60/R62/R64/R66/R69/R71；前十一轮 VISUAL 的结论/FAIL/复核项，MECH/DATA 的结论与 FAIL；`09ced94..afffb77` diff 与源函数。

## 0. 结论（给 lead）

**PASS — 第十二轮视觉 / 坐标 / 宽屏席位 0 个新 FAIL；R71 的 3 个根因修复在双窗真窗 + 仓库外独立探针中全部独立复验成立。**

| 复核项 | 本轮结果 | 双窗关键证据（800×600 / 1280×720-Wide 同值） |
| --- | --- | --- |
| **REVIEW11-VIS-01 / R71 CellColumn** | **PASS** | 真卡 Chomper、Potato Mine 实际种在 col0..4（`ActorInstance.Column` 仍恒 0，X-derived `CellColumn`=0..4）：Chomper 两个同时候选只选异列 `StateBiting`、不咬同列；Mine 只认同列，移除同列后「仅异列」query=false 且一步不引爆，同列正控立即引爆。`R12V ...:183-222,227-291` |
| **REVIEW11-VIS-02 / R71 Blover pre-gate** | **PASS** | 非持有基准 tick50 DoSpecial/count200 → 200 步到 0 仍活 → 下一步 −1/Die（排除双扣）；持有 Grabbing：count50→49..0→−1 at grab+51、Bungee 仍 Grabbing；另验持有到 Rising：抓后 71 tick、alt=64 时在原位死亡；另验持有前 State0 计时器冻结与释放恢复。`R12V ...:296-317` |
| **REVIEW11-MECH-03 / R71 plants-first** | **PASS** | live bridge `PreserveLegacyInsertionTickOrder=false`（仅 SaveGoldenProbe:357 设 true）；旧 Bungee + 新卡 Sunflower：抓取 tick 计时器 702→701，随后 held 20 tick 不动；旧 Bungee + 新卡 Cabbage(AttackCooldown=1)：抓取同一 tick 先 `ShotActive=true`/counter 重置 286 再被 OnBungeeState=1。`R12V ...:162,169-171,177` |
| **新 FAIL** | **0** | 见 §5 新角度清单与 §1 双窗一致性 |

本轮只裁 5-1 的视觉 / 坐标 / 宽屏与 R71 直接回归；全项目发布仍由 lead 综合其他两席与全量门禁。

## 1. 本轮 fresh 实跑基线

| 检查 | 本轮实测 | 证据 |
| --- | --- | --- |
| 主仓构建（lead runner，800 首次带构建） | exit0；build.log「已成功生成。0 个警告 / 0 个错误」 | `runs\w5rev12vis_800\build.log` |
| 主仓 `R49W5M1Probe` 800×600 | exit0；885 行；**100 PASS / 0 FAIL**；`R49 VALUES ... pass=89 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=2 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；battle digest `9C054AD5209480E2 len=1068`；visible=800×600 window=(800,600) | `runs\w5rev12vis_800\run.log:15,257,314,320,329,334,525,709`；29 png |
| 同探针 1280×720 `-Wide -NoBuild` | exit0；885 行；**100 PASS / 0 FAIL**；VALUES 同字段同值；同 digest；visible=1066×600 window=(1280,720) | `runs\w5rev12vis_1280\run.log` 同行号；29 png |
| 本席独立 scratch 探针 `W5Review12VisualProbe` 800×600 | exit0；407 行；**52 PASS / 0 FAIL**；summary :318 | `runs\w5rev12vis_p800b\run.log:162-318`；4 png |
| 同独立探针 1280×720 `-Wide` | exit0；407 行；**52 PASS / 0 FAIL**；visible=1066×600/window=(1280,720) | `runs\w5rev12vis_p1280b\run.log:162-318`；4 png |
| 双窗 R12V stdout 归一对照 | 各 53 条（52 PASS + SUMMARY）；遮掉 tag/路径/`visible=… window=…`/wide/out 后 **0 行差异** | 本会话比较命令；双窗 `R12V SUMMARY ... pass=52 fail=0`（:318） |
| 静态门禁（主仓 fresh） | `CoordinateGate.ps1` **PASS 202 files**；`LevelIdGate.ps1` **PASS 183 files** | `work\w5-review12-visual-r141\coordinate-gate.log`、`levelid-gate.log` |
| 工作树 | `git diff --check` 无输出；`git status --short` 空；HEAD=afffb77… | 本会话命令输出 |

实测截图（本席实看）：`...p800b_held_blover_gone_at_grab_plus_51.png` 画面底部红色纸靶上的 Bungee 张手、**手中已无绿色 Blover**；`...p800b_held_blover_dies_while_carrier_rises.png` 载具已升到屋顶上沿天空、吊着的 Blover 已消失；`...p800b_chomper_col4_skips_same_col_targets_other_col.png` 可见 col4 Chomper 对右侧异列 Bungee 张口（同列目标仍在其后存活）；1280 同名截图可见宽屏左侧扩展、HUD 锚定与同一场景。

## 2. REVIEW11-VIS-01 / R71 CellColumn 复验（PASS · 双窗同值）

**HEAD 对位**：`src\Actors\World4Pogo.cs:106-107`（Mine 改为 `BungeeTargetCol != PlantStackRules.CellColumn(plant)`）、`:116-117`（Chomper 改为 `==`）；`src\Actors\PlantStackRules.cs:198-207` 为 `PixelToGridXKeepOnBoard((int)MathF.Floor(x))`。源仍是 `PvZ\Lawn\Plant.cpp:4839-4841`（Chomper 同列 Bungee 跳过）与 `4864-4867`（Potato 只认同列 Bungee）。同时候选的 row 过滤在 skip 之前（`ActorSceneBridge.cs:1182,1229`）。

**本席独立用真卡 `TryPlantSelected` 在 col0..4 各种一棵**（不手改 `Column`、不调用 Bridge.Spawn 直放植物；选卡 `CABBAGE_PULT,SUNFLOWER,CHOMPER,POTATO_MINE,BLOVER,CHERRY_BOMB`，25 盆网格逐格确认）：

- **Chomper（row1，col0..4）**：`x=40/120/200/280/360`，`Column=0`、`CellColumn=0..4`。每列同时放两只真实 Z_21 AtBottom（同列 `targetCol=c` 在 `x`，异列 `targetCol=c+1` 在 `x+80`，StateTimer 巨大只看规则）：`TryGetZombieTargetInAttackRect(ch, x+80, x+120, 0, 60)` **每列都只返回异列**（句柄 41/44/47/50/53）；一步 `rt.Step()` 后 **State=1(StateBiting)、TargetHandle=异列**，同列 Bungee 仍 IsAlive / phase6 AtBottom / `OnBungeeState=0`。col4 也成立（`:207-208`；五列全列 `:183-221`）。
- **Chomper 非 Bungee 对照**：col2 真卡 Chomper + 普通 Z_01：query=true 并 Step 咬住普通僵尸（`:222`）——新增规则没有把普通僵尸一并跳过。
- **Potato Mine（row3，col0..4）**：`Column=0`/`CellColumn=0..4`。每列同时有同列 `targetCol=c` 与异列（`c-1`，col0 用 `targetCol1` 同位）Bungee，armed 后 `TryGetZombieTargetInRange(mine, x, x+55, 30)` **返回同列**（句柄 57/61/65/69/73），不选异列。`DieNoLoot` 同列后只剩异列：query=false，**真实 Step 后 mine 仍 IsAlive/State2 Armed、异列 Bungee HP450/450 不引爆**；再生成一只同列 Bungee，一步后机器与同列目标都死（正控）。（五列 `:227-291`，col4 `:280-288`）
- **真实自然武装/夹具边界**：col4 Mine 从真卡种下自然走 **1606 tick** 到 StateArmed（`:280`）；col0..3 为缩短观察只把 `State=StateArmed`（R49 作者同法），但种植、X、Column 均真；col4 的整段武装无 state 捷径。「只异列不引爆」在全部 5 列均以 `rt.Step()` 走生产 Mine 组件。

**裁定**：REVIEW11-VIS-01 已闭环；之前的「Column 恒 0 导致 col1..4 错咬/错引爆」没有复活。作者 R49 的 col1 断言本轮 fresh 也 PASS（`:314,320`）。

## 3. REVIEW11-VIS-02 / R71 Blover pre-gate 复验（PASS · 双窗同值）

**HEAD 对位**：`src\Actors\World4BloverBalloon.cs:48-82` 的 `TickPreGate`（DOINGSPECIAL 的 `SquishDisappearCountdown--/<0 RequestRemove+Report(Died)`）与 `Tick()` 里 `if (actor.OnBungeeState != 0) return;`；`src\Actors\ActorSimulation.cs:318-324` 仅在 `plantAbilitiesSkipped` 分支调用 `GetComponent<BloverComponent>()?.TickPreGate`，未持有路径仍由 `Tick()` 内调用（本席基准排除双扣）。源为 `PvZ\Lawn\Plant.cpp:2519-2527` 在 2542-2543 gate 之前。

1. **BLO-0 非持有整寿命（新，双扣探测）**：真卡 Blover 在 (4,4)。`StateTimer=50,SquishDisappearCountdown=200`；50 步后 State=2、StateTimer=0、count=200；再 200 步 count=0 仍活；再 1 步 count=−1、`IsAlive=false, RemoveRequested=true`（`:296`）。若 TickPreGate 在正常路径被调两次，这里会在 +101 就死——实测不是。
2. **BLO-1 持有 Grabbing（真卡 (2,4)）**：自然跑 50 tick DoSpecial（count200）；放 150-tick AtBottom 的 Z_21（`targetCol=2,x=200,row4`）150 步后 phase7 Grabbing、`BungeeTargetPlantHandle=blo.Handle`、`OnBungeeState=1`、`SquishDisappearCountdown=50`、StateTimer=0。随后逐 tick `[49,48,…,1,0]`（50 条）全 IsAlive 且 StateTimer 恒 0；**第 51 tick count=−1、IsAlive=false/RemoveRequested=true，Bungee 仍 IsAlive/phase7 Grabbing，plant AgeTicks=251**（`:301`）。截图 `...held_blover_gone_at_grab_plus_51.png`（两窗）显示 Bungee 在红色纸靶上张手、Blover 已不在。
   - **后续不崩**：从 grab+51 再 12 tick（总 63）Bungee 正常离开 Grabbing→Rising（`:303`），`BungeeTargetPlantHandle` 仍为旧句柄但 `blo.OnBungeeState` **仍=1**（`LiftTarget` 没把它错写成 2；源 `DataArrayTryToGet` 为 null 直接 return）；再 75 tick 自己 DieNoLoot 正常（`:304`）。
3. **BLO-2 持有到 Rising（新角度）**：真卡 Blover (1,0)：DoSpecial 后 80 正常 tick count120；50-tick AtBottom Bungee -> 抓取时 count=70；此后 71 tick Blover 死，此时 **Bungee 已在 Rising、altitude=64、blo.OnBungeeState=2**（`:309`），不是等 carry cleanup。截图 `...held_blover_dies_while_carrier_rises.png`（双窗）。之后 Bungee 再 67 tick 自己死亡，正常无异常（`:311`）。这独立于作者只验的 Grabbing 早期边界。
4. **BLO-3 持有前 State0 冻结/释放（新角度）**：真卡 (0,0) Blover，StateTimer=50；先生成旧 tick 的 Bungee AtBottom timer0。Step 一次：植物先 tick（50→49）后被抢：`OnBungeeState=1, State=0, StateTimer=49`；再 12 held tick 仍 49（pre-gate 只对 DOINGSPECIAL/已 Squish 生效，不把普通 Blover 的 DoSpecial 倒计时跑掉）；`DieNoLoot(b)` **立即**清 `OnBungeeState=0`（`ActorSimulation.cs:1258-1271`→`BungeeComponent.CleanupOnDeath`），随后第一步 49→48、再下一步→47（`:315-317`）。

**裁定**：REVIEW11-VIS-02 已闭环；R71 的 pre-gate 修正没有过度冻结、没有双扣、没有让 Carrier 留下悬空动画/异常。

## 4. REVIEW11-MECH-03 / R71 plants-first tick order 复验（PASS · 双窗同值）

**HEAD 对位**：`src\Level\ActorSceneBridge.cs:526-547` 稳定快照，默认先全部 `State.IsPlant`（保持相对序）再全部非植物；`ActorKind` 只有 Plant/Zombie（`src\Actors\ActorDefinitions.cs:8-12`），所以两相恰好对应源 `PvZ\Lawn\Board.cpp:4981-4995` 的 `mPlants` 全更新后才 `mZombies`。`PreserveLegacyInsertionTickOrder` 仅 `src\Dev\SaveGoldenProbe.cs:357` 设 true（grep 全库确认）；live LevelScene 的桥本轮实测为 false（`:162`）。

- **ORD-1 用 Sunflower 生产计时器（新见证物）**：先 Spawn 旧 Z_21（handle35），再真实卡 `SUNFLOWER` (4,0)（handle36）→ 确认 `b.Handle < sun.Handle`。一步 `rt.Step()` 后：Bungee phase7 Grabbing 且 `sun.OnBungeeState=1`，同时 **StateTimer 702→701**（`:169`）——植物在自己的更新槽里先扣了这次计时。再 20 held tick 恒 701（`:170`）；`DieNoLoot(b)` 立即 OnBungeeState=0，下一步 **701→700**，再下一步 **→699**（`:171`）。若是旧的插入序，Bungee 会先抓走，grab tick 的 timer 不会减 1。
- **ORD-2 用 Cabbage 的 StartShot 作更强见证（新）**：先 Spawn 旧 Z_21（handle37），再真卡 `CABBAGE_PULT` (4,2)（handle38），只把 `AttackCooldown=1`（夹具缩短）。一步后：**`ShotActive=true`、AttackCooldown 重置为 286（300−Rng.NextBelow(15) 范围 286..300）、`OnBungeeState=1`、Bungee phase7 Grabbing**（`:177`）；ShotsFired 仍 0/ShotTick 0 是源式动画延迟释放，不是没开火。作者 R49 的 cooldown=10→9 断言本轮也 PASS（`:334`）。

**裁定**：REVIEW11-MECH-03 已闭环，且 live 路径没有复用 golden 的 legacy flag（只有 SaveGoldenProbe 显式设 true）。本席不评 golden/Core（其他席范围）。

## 5. 新角度清单与「0 新 FAIL」

本轮换法（每条都双窗跑，非转述作者）：①两个植物都从真选卡种 col0..4（不再只 col1/手设 Column），同时候选「同列+异列」看真实 query 返回值并跑 Step，再孤立异列与同列正控；②col4 Mine 从真卡自然武装 1606 tick（其余列仅 state 夹具）；③Chomper 普通 Z_01 对照防过度 skip；④Blover 非持有整 251 tick 寿命探测双扣；⑤持有死亡分别落在 Grabbing（剩余 50，+51 死）与 Rising（抓后 71 tick、alt64）并追到 carrier 自己死；⑥持有前 State0 的 DoSpecial 计时器冻结/释放；⑦用 Sunflower 生产计时器与 Cabbage cooldown=1 的 StartShot 两种独立见证 plants-first；⑧live bridge flag 实测 + 全库 grep 仅 SaveGoldenProbe 设置；⑨双窗 R12V 全输出归一逐行比较（0 差异）。这些新方法**没有**发现新 FAIL。

**探针自纠（不计产品 FAIL）**：第一次 scratch 运行 `runs\w5rev12vis_p800\run.log` 有 2 条 FAIL，是我方把「DieNoLoot 清 OnBungeeState 的时点」误设为下一步：实测 DieNoLoot 当场清状态（见 `ActorSimulation.cs:1258-1271`），所以 kill 后第一步就恢复扣减。确认 `DieNoLoot` 代码与既有 R69 行为一致（Round11 也记「下一 tick 恢复」即指 kill Step 后的下一 tick）后，把两断言改为 `701→700→699` / `49→48→47`，重建双窗 **52 PASS / 0 FAIL**（`p800b`,`p1280b`）。修正只改 scratch 探针，不涉及主仓。

**残余/边界（不写成 PASS）**：本席同前十一轮只裁 5-1；未验 5-2..5-10、5-5 BungeeBlitz、5-7 Umbrella、5-10 Boss、HD/中文/全屏、音频听感、自然通关、Core/selftest/golden/capability（其他席）。未单独测 Bungee 被 IceTrapTicks 冻结时 held Blover 的 pre-gate（代码路径独立且本席未拿实窗证据，不声称 PASS）。源 `Plant.cpp:2529-2540` 的 `mWakeUpCounter` pre-gate 在本项目仍未实现（`src\Actors\PlantSleep.cs:33-37` 注明 Coffee Bean 为 dataOnly、不在本 build 可玩池；5-1 池没有 Coffee Bean）——是既有非本里程碑范围，不计本轮 FAIL。

## 6. 复现命令与证据索引

```powershell
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev12vis_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev12vis_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review12-visual-scratch.ps1 -Tag w5rev12vis_p800b -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review12VisualProbe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review12-visual-scratch.ps1 -Tag w5rev12vis_p1280b -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review12VisualProbe.tscn -TimeoutSec 600 -NoBuild
```

- 主仓 R49 双窗日志：`runs\w5rev12vis_800\run.log`、`runs\w5rev12vis_1280\run.log`（各 885 行，100 PASS/0 FAIL；R71 四条 :314/:320/:329/:334；digest :257；VALUES :525；SUMMARY :709）。
- 独立 R12V 双窗日志：`runs\w5rev12vis_p800b\run.log`、`runs\w5rev12vis_p1280b\run.log`（各 407 行，52 PASS/0 FAIL；:162-318）。截图 4 张/窗，本席实看的关键帧名见 §1/§3。
- 第一次（预期写错、已弃）scratch：`runs\w5rev12vis_p800\run.log`（52 PASS/2 FAIL，均本席探针 off-by-one，见 §5）。
- 独立探针源码（仓库外，scratch-only）：`work\w5-review12-visual-r141\scratchproj\src\Dev\W5Review12VisualProbe.cs`；`.tscn` 同目录。scratch 的 `src` 为 HEAD 逐文件副本（对比仅多历史 scratch-only `W5Review*Probe` 与 bin/obj 生成物；关键源码 SHA 与主仓一致）。
- 新代码行：`src\Actors\World4Pogo.cs:106-107,116-117`；`src\Actors\PlantStackRules.cs:198-207`；`src\Actors\ActorSimulation.cs:318-324`；`src\Actors\World4BloverBalloon.cs:48-82`；`src\Level\ActorSceneBridge.cs:200,526-547`；`src\Dev\SaveGoldenProbe.cs:357`。
- 原版行：`PvZ\Lawn\Plant.cpp:2519-2543,4839-4841,4864-4867`；`PvZ\Lawn\Board.cpp:4981-4995`；`PvZ\Lawn\Zombie.cpp:1234-1250,1341-1400`。
- 静态门禁日志：`work\w5-review12-visual-r141\coordinate-gate.log`、`...\levelid-gate.log`。

**最终判定：第十二轮视觉 / 坐标 / 宽屏席 PASS（0 新 FAIL；3 个 R71 根因双窗复验成立）。**
