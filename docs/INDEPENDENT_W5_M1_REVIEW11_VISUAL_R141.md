# W5-M1 第十一轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review11-visual`（独立只读；未参与 R49–R69 的制作，也未参与前九轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review11`。
> 项目：`D:\all\项目\PVZGodotZP`；`HEAD=945dea84ad2a5593192296265aa3c8343a4dabe8`（945dea8，R69）。开工 `git status --short` 为空（收尾仅有同期 DATA 席未跟踪报告，非本席改动）。本席未改 production/test、未 commit；仓库内唯一新增为本文档。
> 原版：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。runner：lead 指定的 `work\r142-chooser-rerun.ps1`；独立探针的仓库外 runner 为 `work\r142-review11-visual-scratch.ps1`。
> 环境：Windows 真实窗口（非 headless）、`--mute`、隔离 APPDATA/profile、seed=20261213、en、800×600 与 1280×720 `-Wide`（可见 1066×600），无 HD、非全屏。
> 已读：FIDELITY_GATES、USER_BUG_LEDGER（A/B/F/G/J、V0–V9）、WORLD5_SCOPE、W5_M1_R49/R50/R52/R54/R56/R58/R60/R62/R64/R66/R69；前十轮三审的结论/FAIL/复核项，并对照本轮 HEAD diff 与源函数。

## 0. 结论（给 lead）

**FAIL — 第十一轮视觉 / 坐标 / 宽屏席位找到 2 个阻断的新根因；R69-MECH-02 的修复在真实种植路径上不成立，R69-MECH-01 的门控把 Blover 的 pre-gate 消失倒计时也冻住。**

| 编号 | 级别 / 门 | 结果 | 摘要 |
| --- | --- | --- | --- |
| **REVIEW11-VIS-01** | 高（G5/G2，真实 5-1 选卡可达） | **FAIL：R69-MECH-02 修复仍不成立** | R69 两个 skip helper 直接比较 `plant.Column`；但真实种植的 Actor 由 bridge 一律以 `column: 0` 创建，所有植物（含 col1..4）的 `ActorInstance.Column` 恒 0。实际种在 col1 的 Chomper 仍会咬同列 targetCol=1 Bungee；col1 的已武装 Potato Mine 反而选中并引爆在相邻 col0 targetCol=0 Bungee 上。 |
| **REVIEW11-VIS-02** | 中高（G2 可见存续/动画状态；Blover 在 5-1 选卡池） | **新 FAIL：R69-MECH-01 门控过度** | PvZ `Plant::UpdateAbilities` 在 `OnBungeeState` gate 之前先对 `STATE_DOINGSPECIAL` 递减 `mDisappearCountdown` 并在 <0 时 Die。R69 把整个 `BloverComponent.Tick` 跳过；真实种下的 Blover 在 grab 时剩 60 tick 应于 grab+61 消失，却冻在 60 并继续被 Bungee 举到 Rising，直到 grab+138 才被 carrier cleanup 杀掉（晚 77 tick）。双窗截图可见。 |

**R69-MECH-01 的共享能力冻结本身（Cabbage / Sunflower）双窗 PASS**：真实 Cabbage 入场 tick cooldown 10→9，随后 63 个 Grabbing tick 保持 9、无新 Shot；Rising 再 20 tick 仍 9；真实 Sunflower 的 StateTimer 在 30 个 Grabbing tick 恒 1176，Grabbing 中杀 Bungee 后 OnBungeeState 归 0、下一 tick 1176→1175 恢复。故 REVIEW11-VIS-02 是“门控范围超出能力更新”的回归，不是 R69-01 主修方向错误。

**作者 R49 双窗 97/0 的绿不能证明 R69-MECH-02 已修好**：其探针在 `R49W5M1Probe.cs:816`、`:840` 手工写 `Column=1` 后再测；生产 `ActorSceneBridge.Spawn` 在 `ActorSceneBridge.cs:343-363` 始终传 `column: 0`。本席用**真实 `TryPlantSelected` 种下的** col1 Chomper/Potato Mine 复现失败。

## 1. 本轮 fresh 实跑基线

| 检查 | 本轮实测 | 证据 |
| --- | --- | --- |
| 主仓 build + `R49W5M1Probe` 800×600 | exit0；build 0 errors（220 warnings）；**97 pass / 0 fail**；VALUES pass86 fail0；window visible=800×600；digest `9C054AD5209480E2` len=1068 | `runs\w5rev11vis_800\run.log:15,257,286,313,318,510-511,694,870`；`build.log:2-4`；28 张 png |
| 同探针 1280×720 `-Wide -NoBuild` | exit0；**97 pass / 0 fail**；window visible=1066×600 window=(1280,720)；同 VALUES 字段、同 digest | `runs\w5rev11vis_1280\run.log:15,257,286,313,318,510-511,694,870`；28 张 png |
| 双窗 R49 输出对照 | 各 101 行 `R49`；37 行原文不同 = 28 条 capture 路径 + 1 条 window + 4 条像素 A/B 计数值 + 2 条 DIGEST tag + 1 条 VALUES tag/wide + 1 条 SUMMARY tag/out；遮罩这些允许差异后**逻辑差异 0** | 本会话全量读取 `run.log` 比较；两窗同 digest/同 VALUES |
| 静态门禁（主仓 fresh） | `CoordinateGate.ps1` **PASS 202 files**；`LevelIdGate.ps1` **PASS 183 files** | 本会话命令输出；无新 viewport/screen-pixel 或关卡 id 分支 |
| 独立 scratch 真窗 `W5Review11VisualProbe` 800×600 | exit1（**故意按源期望判失败**）；**23 pass / 5 fail**；fail 归并为 2 个根因（见 §2/§3）；visible=800×600 | `runs\w5rev11vis_p800b\run.log:14,161,165-232,291`；3 png |
| 同独立探针 1280×720 `-Wide` | exit1；**23 pass / 5 fail**；visible=1066×600 window=(1280,720)；除 tag/wide/visible/summary 外所有 R11V 逻辑值逐字同 800 | `runs\w5rev11vis_p1280\run.log:14,161,165-232,291`；3 png；逐行归一对照后仅 2 行允许差异 |

主仓 R49 的 R69-01 作者断言两窗 PASS（`run.log:286`：cooldown=9 shots=1/before=1 shotActive=False phase=8）；R69-02 作者断言两窗 PASS（`:313,318`：chomper `col=1`、mine `mineCol=1`）。但后两条依赖手工设置的 Column，独立真实种植探针否定了它们。

## 2. REVIEW11-VIS-01（高）：真实植物的 Column 恒 0，R69 的 Chomper / Potato Mine 列特判在 col1..4 失效

### 2.1 源要求与 HEAD 错误位置

- 原版 `PvZ\Lawn\Plant.cpp:4839-4841`：Chomper 循环中 `if (... || (aZombie->mZombieType == ZOMBIE_BUNGEE && aZombie->mTargetCol == mPlantCol)) continue;`。`PvZ\Lawn\Plant.cpp:4864-4867`：Potato Mine `if (... && aZombie->mTargetCol != mPlantCol) continue;`。两处都是 `mPlantCol`（种植格列），不是固定 0。
- HEAD `src\Actors\World4Pogo.cs:102-105,111-114`：两个新分支用 `zombie.BungeeTargetCol != plant.Column` / `== plant.Column`。`ActorInstance.Column` 只是普通属性（`src\Actors\ActorInstance.cs:22`），构造 Initialize 时直接从入参写入（`:578`）。
- HEAD `src\Level\ActorSceneBridge.cs:343-363` 创建每个 Actor 时写死 `column: 0`。`src\Actors\PlantStackRules.cs:102-104,198-207` 已明确记载：“the scene bridge always spawns plants with Column=0”，原版 `mPlantCol` 必须用 `PlantStackRules.CellColumn(plant)` 从 X 派生；仓库其它植物规则（如 `LevelRuntime.Battle.cs:286`）也用该函数。
- 因此 R69 两个 helper 只在真正 col0 的植物上偶然正确；**任何 col1..4 的植物都被当成 col0**。`R49W5M1Probe.cs:816,840` 的测试夹具将 Column 手动改为 1，恰好绕过了真实生产值。

### 2.2 双窗真实种植复现（800/1280 逐字同值）

真实 `LevelScene` 5-1、真实选卡（`CABBAGE_PULT,SUNFLOWER,CHOMPER,POTATO_MINE,BLOVER,CHERRY_BOMB`）、真实 `TryPlantSelected` 种入预置屋顶花盆；两窗可见尺寸分别 800×600 / 1066×600。

**Chomper（P_07）**：真实种在 pot `(1,2)`，log 同时给 `x=120`、`storedColumn=0`、`derivedColumn=1`（`p800b:183,186`；1280 同）。再产生两只真实 Z_21：同列 targetCol=1、x=120、handle40；异列 targetCol=2、x=200、handle41；两只均 AtBottom、`StateTimer=1000000` 只为延长观察窗（规则每 tick 查询；不改 helper 输入）。
- 生产 `bridge.TryGetZombieTargetInAttackRect(chomp, X+80, X+120, 0, 60)` 返回 **q=True, target=40=同列**，不是异列 handle41（`p800b:187`）。
- `rt.Step()` 后 Chomper **State=1(Biting), TargetHandle=40**，同列 Bungee 仍活着 phase6 AtBottom；异列目标41未选（`p800b:188`）。这正复现 REVIEW10-MECH-02 的原失败：同列目标应被跳过。
- 截图：`runs\w5rev11vis_p800b\w5rev11vis_p800b_r69_chomper_samecol_skipped_othercol_targeted.png`；1280 同名目录；画面两只 Bungee 同在 row2，Chomper 的嘴朝同列手柄的目标，非空泛 UI 截图。

**Potato Mine（P_05）**：真实种在 pot `(1,3)`，从埋地/rising 自然走 **1606 tick** 到 StateArmed(2)，无 state 捷径；此时仍 `x=120 storedColumn=0 derivedColumn=1`（`p800b:201-205`）。产生相邻 col0 targetCol=0 Bungee x=40 handle43（body 仅10px 重叠），与同列 col1 targetCol=1 Bungee x=120 handle44。
- `TryGetZombieTargetInRange(mine, X, X+55, 30)` 返回 **q=True, target=43=相邻 col0**，跳过同列 handle44（`p800b:206`）；HEAD helper 因 `0 != plant.Column(0)` 为 false 放行相邻目标。
- 随后 1 次 `rt.Step()` 地雷立即消失、同列 Bungee 与相邻 Bungee 均被爆炸杀死（`p800b:212`，companion PASS 仅证明“确实按错误 query 引爆”，不计为修复正确）。
- 真实 col2 的第二枚 P_05 同样显示 storedColumn=0（derivedColumn=2），targetCol=1 时 query=false 存活（`p800b:219-221`）——这只是因“0!=1”碰巧与正确 skip 同向，不能证明列语义正确。
- 截图：`runs\w5rev11vis_p800b\w5rev11vis_p800b_r69_mine_samecol_detonated_adjacent_skipped.png`（SPUDOW 爆后）及 1280 同名目录。

**裁定**：REVIEW11-VIS-01 FAIL，高。不是浮点/时序边角：两个 R69 helper 的同一根因让 col1..4 的整类真实种植继续错咬/错引爆。修法方向：helper 必须使用 `PlantStackRules.CellColumn(plant)`（或保证 Actor.Column 真实写入），并新增**不改 Column 的真实选卡 col1..4** 的行列交叉测试；不得把作者手动设 Column=1 当生产证据。

## 3. REVIEW11-VIS-02（新 FAIL，中高）：R69 全组件门控吞掉 Blover 的 pre-gate `mDisappearCountdown`

### 3.1 源与 HEAD

- 原版 `PvZ\Lawn\Plant.cpp:2519-2527` 位于 2542-2543 的 `mIsAsleep || mSquished || mOnBungeeState != NOT_ON_BUNGEE` gate **之前**：只要 `mState == STATE_DOINGSPECIAL || mSquished`，先 `mDisappearCountdown--`，小于 0 即 `Die(); return;`。Blover 的 `DoSpecial` 在 `Plant.cpp:4300-4307` 把 State 置 `STATE_DOINGSPECIAL(2)`；`Plant.cpp:202-218,1613-1621` 的初值/自动 50 tick 触发均在本席真窗先被确认（不是读码臆测）。
- 项目对应逻辑在 `src\Actors\World4BloverBalloon.cs:45-68`：`State==StateDoingSpecial` 时先递减 `actor.SquishDisappearCountdown`、<0 则 `RequestRemove + Died`；其后的 `StateTimer`/`DoSpecial` 才是应受 gate 影响的后半段。
- R69 新增 `src\Actors\ActorSimulation.cs:318-338`：`plantAbilitiesSkipped = actor.IsPlant && actor.OnBungeeState != 0;` 成立时连 `components[i].Tick` 循环都不进入。于是对 Blover 来说，本应发生在 2542 gate **之前**的消失倒计时也被冻住。010a3be 的旧 Step 无此 skip（本轮 `git diff` 可核），属于 R69 修复过度引入的回归。

### 3.2 双窗真实种植 + 真实 Bungee component 逐 tick 复现

真实把 P_28 BLOVER 种在 pot `(0,4)`（从真实选卡/BattleCards；`BLOVER` 正是 5-1 选池33之一）：入场 State0、StateTimer50、SquishDisappearCountdown200（`p800b:224`）。真实 `Bridge.Spawn(Z_21)` 后仅把合法状态设为 row4/AtBottom/targetCol0/StateTimer190 以缩短等待；Blover 自己逐 tick 走完整生产 Tick。

| tick/事件 | 实测 | 源期望 |
| --- | --- | --- |
| 种植后第 50 次 `rt.Step()` | Blover 自动 DoSpecial：State 0→2；此时 disappear=200 | 同；DoSpecial 在 tick 尾发生 |
| 第190次 `rt.Step()` / Grab 入场 | 140 个正常（OnBungeeState 仍0）tick 后 disappear=**60**、State2、OnBungeeState=1、Bungee phase7 Grabbing | 同（140 个 pre-gate count 已先减掉） |
| Grab 后 +61 tick（AgeTicks=251） | **仍 IsAlive=true, RemoveRequested=false, State=2, OnBungeeState=1, disappear=60, BungeePhase=7 Grabbing** | 每个 held tick 先 pre-gate 减 1：60→…→0→−1，**该 tick Die/移除** |
| 继续到 grab 后 +138 tick | Blover 才 `IsAlive=false, RemoveRequested=true`，同时 Bungee Die (alt=600)；disappear 字段仍60（已冻） | 已于 grab+61 消失，不应存活到 Rising/被 carrier cleanup |

实测见 `runs\w5rev11vis_p800b\run.log:226-231` 与 `runs\w5rev11vis_p1280\run.log:226-231`（逐值同；`227` OBS NEWFAIL、`:228` FAIL、`:230` OBS LATE、`:231` FAIL）。两窗的 5 个 red assertion 中这 2 个是同一根因（早死边界 + 实际 late cleanup），报告只立 **1 个 REVIEW11-VIS-02**。

**真窗可见证据**：`runs\w5rev11vis_p800b\w5rev11vis_p800b_held_blover_still_alive_at_source_death_boundary.png` 与 1280 同名目录；在源应死的 grab+61 边界，画面左下仍完整画出 Bungee 举着绿色 Blover（连同红绳/纸靶）。这不是仅私有计数：Blover 的 sprite 仍存在且随 carrier 举到 Rising，比源多存活 77 tick（2 个 100Hz 长测显示实际死亡 tick=grab+138）。

**裁定**：REVIEW11-VIS-02 FAIL，新回归，属 G2 动画/状态存续与 G5 Bungee×旧植物互动。属于 5-1 可达：Blover 可由本局真实选卡、真实种盆；只要 Bungee 的合法 AtBottom 300t 窗口恰逢 Blover 已自动 DoSpecial，就需要 pre-gate 消失继续。修法方向：gate 仅跳过真正的 `UpdateAbilities` 后段/`StateTimer` 能力，不可跳过 `mDisappearCountdown` 的 pre-gate 计数（或将 Blover 的这段计数移到 gate 外；并覆盖 Blover 在 Grabbing/Rising 的存活边界）。

## 4. R69-MECH-01 主路径复验（PASS 的限定范围）与新角度

- **Cabbage 真选卡种 `(0,1)`**：`AttackCooldown=10` 只缩短等待；AtBottom timer0 Bungee 真实一步进 Grabbing。entry tick Cabbage 先 tick 一次 10→9，然后 OnBungeeState=1；此后 **63** 个 Grabbing tick中 cd恒9、ShotsFired=0、ShotActive 从未为 true；转 Rising 后 OnBungeeState=2，再20 tick cd仍9。杀 Bungee 清理后 Cabbage 随 Rising 被清理且 OnBungeeState归0（`p800b:165-171`，两窗同）。
- **新增 Sunflower 角度（作者 R69 未测的生产植物）**：真实种 `(0,2)`，StateTimer入场1176；30 个 held Grabbing tick every-tick 恒1176（生产能力确实全停）。Grabbing 中 `DieNoLoot(Bungee)` → CleanupOnDrop重置 OnBungeeState=0 后下一 tick Sunflower StateTimer **1176→1175**，仍 IsAlive（`p800b:175-179`）。这独立证明释放恢复路径，不是永久冻死。
- 两次独立观察 `AgeTicks` 分别随63/20、30个 `rt.Step()` 精确递增（`p800b:169-170,178`），说明 Actor 时钟没有整个停掉；本席在 `Engine.TimeScale=0` 手控探针里 Cabbage/Sunflower `Body.Cursor` 两窗均为0，故**不把 cursor 变化当成真实 render-delta 动画连续性的正/反证**，只列观察与残余。
- **R69-MECH-02 的 col0/手工夹具 PASS 不作为生产通过**：见 REVIEW11-VIS-01。

## 5. 坐标 / 宽屏 / 旧视觉主链

- 本轮主仓 R49 双窗仍 fresh 97/0：窗口、预览 Bungee row0 影/body 像素A/B、Stage−20/row0负槽、被举植物跟随/影子/层、纸靶>thaw、真实 Snow Pea/IceBlast 冷减速、AtBottom/Grabbing blend、299 tick loop 与原版 float32、命中粒子253>root250等断言全由同一探针本轮执行（日志列于 §1）；未见旧视觉链在 R69 后被改动或回归。
- 本席新探针的失败两窗**完全一致**，无宽屏特有差异：800 visible=800×600；1280 visible=1066×600/window1280×720；两窗 R11V stdout 归一后只有 window 与 SUMMARY(tag/wide)两行不同。故两 FAIL 均非宽屏像素逻辑造成，而是绝对字段语义/状态机。
- 静态门禁本轮 fresh PASS 202/PASS 183；R69 diff 未入任何 `GetViewport/GetVisibleRect/WindowGetSize/ContentOffset/WidescreenLayout` 逻辑。

## 6. 新方法 / 诚实边界

**本轮换法**：①不沿用作者“手工设 Column=1”；用真实 `TryPlantSelected` 种 col1..3 后**只读**其原始 Column 与 `CellColumn(X)`；②同一 row 同时放两只 Bungee（同列被 skip vs 异列合法）验证 Chomper/Potato 真会选谁，不是单目标 query；③用作者未覆盖的 Sunflower 生产 timer + Grabbing 中杀 carrier 的恢复路径检验 R69-01；④用真实 P_28 Blover 自动 DoSpecial 生命周期检查 gate 的 pre-gate 边界，逐 tick+真窗截图；⑤双窗全行机器归一对照。

**边界**：本席只判 W5-M1 5-1 视觉/坐标/宽屏及 R69 直接回归；未跑 Core/validate/selftest/golden/capability（其他席范围）、未验 5-2..5-10、5-5 BungeeBlitz、5-7 Umbrella、5-10 Boss、未做音频听感/HD/中文/全屏/自然通关。探针用 `Engine.TimeScale=0` + 真 runtime.Step 的真实窗口；Bungee AtBottom/目标列为缩短时间注入合法状态，Blover/Chomper/Mine 均为真实选卡种盆并跑生产组件。`ActorInstance.Column` 恒0是读生产 `Bridge.Spawn(column:0)`+实窗值双证，不是测试专有。

**本轮新增文件**：仓库内仅本文档；仓库外 `work\w5-review11-visual-r141\scratchproj`（以旧 scratch 为底，`src` 同步到 HEAD；只加 `src\Dev\W5Review11VisualProbe.cs/.tscn`；R49/ActorSimulation/World4Pogo 三文件 SHA-256 与主仓一致）、`work\r142-review11-visual-scratch.ps1`、日志/截图在 `runs\w5rev11vis_*`。未 commit。

## 7. 复现命令与证据索引

```powershell
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev11vis_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev11vis_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review11-visual-scratch.ps1 -Tag w5rev11vis_p800b -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review11VisualProbe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review11-visual-scratch.ps1 -Tag w5rev11vis_p1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review11VisualProbe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File tools\fidelity\CoordinateGate.ps1
pwsh -NoProfile -File tools\fidelity\LevelIdGate.ps1
```

- **主仓 R49 双窗**：`D:\all\项目\DSH工作区\runs\w5rev11vis_800\run.log`、`...\w5rev11vis_1280\run.log`（各 870 行/exit0/97 pass）；build `...\w5rev11vis_800\build.log`。
- **独立探针双窗**：`D:\all\项目\DSH工作区\runs\w5rev11vis_p800b\run.log`、`...\w5rev11vis_p1280\run.log`（各 291 行/exit1按源期望）；R11V 23 PASS/5 FAIL：
  - REVIEW11-VIS-01：`:186-188`（Chomper premise/query/Step）、`:205-212`（Mine premise/query/companion）、`:219-221`（col2 对照）；早先首跑 `...\w5rev11vis_p800\run.log:186-206` 同结果。
  - REVIEW11-VIS-02：`:224-231`（Blover baseline/timing/61tick/138tick）；截图 `...\w5rev11vis_p800b_held_blover_still_alive_at_source_death_boundary.png`、1280 同名目录。
- **代码行（HEAD 945dea8）**：`src\Actors\World4Pogo.cs:102-105,111-114`；`src\Actors\ActorInstance.cs:22,578`；`src\Level\ActorSceneBridge.cs:343-363`；`src\Actors\PlantStackRules.cs:102-104,198-207`；`src\Actors\ActorSimulation.cs:318-338`（R69 diff）；`src\Actors\World4BloverBalloon.cs:45-68`；`src\Dev\R49W5M1Probe.cs:815-816,839-840`。
- **原版行**：`PvZ\Lawn\Plant.cpp:202-218,1613-1621,2519-2543,2545-2590,4300-4307,4839-4841,4864-4867`。
- **探针源码**：`D:\all\项目\DSH工作区\work\w5-review11-visual-r141\scratchproj\src\Dev\W5Review11VisualProbe.cs`（scratch-only，24322 B）；runner 路径见 §6。

**最终判定：第十一轮视觉 / 坐标 / 宽屏席 FAIL。** R69-MECH-01 的共享能力冻结主路径双窗 PASS（含新增 Sunflower/释放恢复），但 R69-MECH-02 在真实种植 col1..4 失效（REVIEW11-VIS-01），且 R69-MECH-01 过度门控造成 Blover 可见存续/消失时序回归（REVIEW11-VIS-02）。需打回修复后重新三席 fresh 验证，不能据作者 97/0 判绿。
