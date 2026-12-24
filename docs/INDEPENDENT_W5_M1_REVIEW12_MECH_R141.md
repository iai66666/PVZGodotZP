# W5 M1 第十二轮独立验证 — 机制 / 音频（R141）

> 独立只读验证代理：`w5-review12-mech`（第十二轮 fresh；未参与 R49–R71 制作，也未参与前十一轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review12`。
> 项目 `D:\all\项目\PVZGodotZP`；HEAD=`afffb77d9df43b4d0171b1b973b377480f23b4e2`（afffb77，R71）。开工 `git status --short` 为空；期间另两席新增未跟踪 `docs/INDEPENDENT_W5_M1_REVIEW12_DATA_R141.md`、`..._VISUAL_R141.md`（非本席）。本席未改 production/test、未 commit，仓库内只新增本报告。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。
> 已读：`FIDELITY_GATES.md`、`USER_BUG_LEDGER_W1_W3.md`（§1/§6 V0–V9）、`WORLD5_SCOPE.md`、`W5_M1_R49/R50/R52/R54/R56/R58/R60/R62/R64/R66/R69/R71.md`、前十一轮三审各 REVIEW 的结论/FAIL/复核项、`SAVE_COMPATIBILITY.md`；并对照 R71 的 git diff、`ActorSceneBridge.cs`、`ActorSimulation.cs`、`World4BloverBalloon.cs`、`World4Pogo.cs`、`SaveGoldenProbe.cs`、`LevelScene.cs` 与源 `Plant.cpp`/`Board.cpp`/`Zombie.cpp`/`DataArray.h`。
> 环境：Windows 真窗、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、en、800×600 与 1280×720 `-Wide`（可见 1066×600）、无 HD、非全屏。scratch、日志全部在仓库外 `work\w5-review12-mech-r141` 与 `runs\w5rev12mech_*`。

## 0. 结论（先给 lead）

**FAIL（第十二轮机制 / 音频席）— 1 个新 FAIL：`REVIEW12-MECH-01`（高，G7 存档回放契约 / 门禁有效性）。** R71 对上一轮 3 根因的主路径修复本席已用独立真窗探针双窗复验成立：真实卡种 `CellColumn`、held Blover pre-gate 倒计时、live plants-first tick 序都 PASS。**但 R71 把「旧插入序」只留在 `SaveGoldenProbe` 一个测试 opts-out 里**：live `LevelScene` 恢复存档时用新的 plants-first（默认 false），所以 pre-R71 的 mid-level 存档回放会和 golden 期望分叉；把 golden probe 的 flag 关掉（即真正走 live 的 tick 序）后 **30 个 golden 中 27 个失败**。现有 30/30 只因 golden rig 走的是非 live 的 legacy order，不能再证明实际存档恢复路径。

| 编号 | 严重度 / 门 | 结果 | 摘要 |
| --- | --- | --- | --- |
| **REVIEW12-MECH-01** | 高（G7；跨版本存档回放） | **新 FAIL** | `ActorSceneBridge.PreserveLegacyInsertionTickOrder` 只在 `SaveGoldenProbe.cs:357` 设 true；live `LevelScene.cs:519` 的 bridge 默认 false → `ReplayMidlevelSnapshot`（`LevelScene.cs:5717`）用 plants-first 回放旧快照。把 golden probe 改回 live 默认序后 golden **27/30 个 case 失败（87 个字段 FAIL）**：2 个 replay 直接被拒（`1-1-reward-landed-r85` tick4440 'sun' rejected；`1-1-reward-close-r85` tick5282），25 个 case 的 StateDigest/EventDigest/BehaviorHash 不同（PlantDigest 10 处）。live 恢复失败会 `clearing slot and starting fresh`（`LevelScene.cs:5739-5742`）→ 旧存档被丢。 |
| R71 REVIEW11-MECH-01 `CellColumn` | 原评审项 | **PASS（双窗）** | 五个真实卡种 CHOMPER (0..4,row2)：`Column` 全 0、`CellColumn`==0..4；5×10 targetCol 矩阵 0 mismatch；真 query col1 的同列跳过/异列接受，P_05 邻列拒绝/同列接受均成立。 |
| R71 REVIEW11-MECH-02 Blover pre-gate | 原评审项 | **PASS（双窗）** | Grabbing：抓取当刻 cd=50，+1..+50 为 49..0，+51=-1/RemoveRequested、StateTimer 恒 0、Bungee 仍 Grabbing；RisingWithBungee(2)：cd=100 抓取→+63 lift 置 2→+101 在 Rising 中死；释放 Grabbing 后下一 tick 40→39 **仅一次**；对照 free 201 tick 死。 |
| R71 REVIEW11-MECH-03 plants-first | 原评审项 | **PASS（双窗）** | 老 Bungee（handle 小）先于新卡 Cabbage：1 Step 后 Cabbage cooldown 10→9、OnBungeeState=1、Bungee Grabbing/target 配对；插入 B1,C1,B2,C2 混合时两只 Cabbage 都先 tick、都 10→9；随后 Grabbing tick 保持 9。 |
| 音频 | — | 未发现新的独立音频顺序 FAIL | R71 diff 无 cue/music 改动；Blover 提前 Die 不触发源 `PlayFoley`，`BungeeLiftTarget` 找不到目标仍升空、无 floop（与源一致）。全部真窗 `--mute`，未听感/波形。 |

本席**不**把 golden flag 当作单纯的“流程争议”放过：它是本轮唯一新 FAIL，理由与复现见 §3。除它以外未找到其它可定位的新机制/音频 FAIL。

## 1. 本轮 fresh 实跑

| 检查 | 本轮实测 | 证据 |
| --- | --- | --- |
| 作者 `R49W5M1Probe` 800×600（带 build） | exit0，**100 pass / 0 fail**；VALUES pass=89 fail=0；digest `9C054AD5209480E2` len=1068 | `runs\w5rev12mech_r49_800\run.log:709`；R69/R71 断言 `:314,320,329,334` |
| 同探针 1280×720 `-Wide -NoBuild` | exit0，**100 pass / 0 fail**；同 digest/同 VALUES；visible=1066×600 window=(1280,720) | `runs\w5rev12mech_r49_1280\run.log:709` |
| Core tests `--no-build` | exit0，**1932 passed / 0 failed** | `work\w5rev12mech-core.log` |
| 静态门禁 | CoordinateGate **PASS 202 files**；LevelIdGate **PASS 183 files** | 本会话命令输出 |
| 主仓 golden（flag=true 原样） | exit0，**GOLDEN SAVE SUMMARY pass=30 fail=0** | `work\w5rev12mech-save-golden.out:32`（stdout 在 `build\save-golden-run\stdout.log`） |
| **scratch golden 仅把 flag 关掉（走 live 默认 plants-first）** | exit1，**pass=28 fail=87**；27/30 个 case 有 FAIL；仅 3 个 case 全绿 | `work\w5-review12-mech-r141\golden-off.stdout.log:1683`；详见 §3 |
| 独立 scratch 真窗探针 800×600 | exit0，**R12M pass=27 fail=0** | `runs\w5rev12mech_p800b\run.log:1155` |
| 同独立探针 1280×720 `-Wide -NoBuild` | exit0，**27 pass / 0 fail**；27 条非 SUMMARY `R12M` 行与 800 **逐字相同（Compare-Object=0）** | `runs\w5rev12mech_p1280\run.log:1155` |

独立 scratch 来源：`work\w5-review12-mech-r141\scratchproj` = 上一轮 scratch 副本 + `src` 整体 mirror 自 HEAD（只读主仓，之后 `src` 未再改；唯一在 scratch 里修改的 production 文件是实验用的 `SaveGoldenProbe.cs`，见 §3；已另加 `src\Dev\W5Review12MechProbe.cs/.tscn`）。runner：`work\r142-review12-mech-scratch.ps1`（只把 `$project` 指到本轮 scratch，隔离口径与 lead 的 `work\r142-chooser-rerun.ps1` 相同）。

## 2. 三项 R71 修复的独立复验（非转述作者）

### 2.1 CellColumn（R71-01）PASS
- 独立 scratch `W5Review12MechProbe` 在真实 5-1 LevelScene、真实 chooser、真实 `rt.TryPlantSelected` 下种 5 个 CHOMPER 到预置盆 (0..4,row2)：`A1` log `:172`：`c0 x=40 column=0 cell=0 … c4 x=360 column=0 cell=4`。即 `ActorInstance.Column` 仍为 0，R71 新用的 `PlantStackRules.CellColumn(X)` 对真实种植的 0..4 列全部等于真实格列。
- `A2` log `:176`：用这 5 个真实 Chomper + `SpawnOn(P_05,row3,x=120)`，对 targetCol = −1..8 共 5×10 组合：`ChomperSkipsTarget == (targetCol == plantCol)`、`PotatoMineSkipsTarget == (targetCol != plantCol)`，**0 mismatch**。
- `A3` `:177`：col1 Chomper X=120，Z_21 `MakeAtBottom(row2,x=120,targetCol=1)` → `TryGetZombieTargetInAttackRect` **False**；把 targetCol 改 0 → **True**（不是恒 0 时那种双向反）。`A4` `:178`：col1 Potato Mine → 邻列 targetCol0 **False**、同列 targetCol1 **True**。
- `A5` `:179`：`CellColumn(39.99/35)=0, 40=0, 119.99=0, 120=1, 359.99=3, 360=4, 679.99=7, 680=8, 900=8`，与源 `PixelToGridXKeepOnBoard`（`PvZ\Lawn\Board.cpp:8874-8884`）的 `floor→(x-40)/80→clamp→max0` 一致。
- 源要求：`mPlantCol = theGridX`（`Plant.cpp:111`）；两条 skip 比较 `mPlantCol`（`:4839-4841,4864-4867`）。HEAD `World4Pogo.cs:102-114` 已换成 `PlantStackRules.CellColumn(plant)`。

### 2.2 held Blover pre-gate（R71-02）PASS
- Grabbing：真卡 BLOVER (1,1) 自然 50t 到 DOINGSPECIAL（cd=200、StateTimer=0，`B11` `:337`）；真 Z_21 AtBottom StateTimer150 在 +150t 抓取（`B12` `:339`：OnBungeeState=1、bPhase=7、**cdAtGrab=50**）；之后 `B13` `:340`：`deathAtGrab=51, cdAtDeath=-1, phaseAtDeath=7(Grabbing), timerFrozen=True, RemoveRequested=True, IsAlive=False`，序列头 `[49,48,47,46,45]` 尾 `[4,3,2,1,0]`。
- 源：`Plant.cpp:2519-2527` 在 `:2542-2543` gate 前减 mDisappearCountdown，<0 Die/return；R71 `World4BloverBalloon.cs:48-65` 的 `TickPreGate` 从 `ActorSimulation.cs:318-323` 在 held 时调用一次；free 路径经 `Tick` 调一次。`B40` `:819`：不 held 的 BLOVER 仍 **201t** 后死、cd=-1，无双重扣。
- 新增独立覆盖（源同 rule 的 state=2 分支）：`B20-22` `:500-502`：AtBottom timer100 → 抓取当刻 cd=100；+63 lift（OnBungeeState=2, Rising）→ cd 继续 → **+101 在 Rising 中死（phaseAtDeath=8/stateAtDeath=2）**；carrier 仍按源 +138 到 alt600 DieNoLoot（`bDeadAt=138`）。`B14` `:341`：Grabbing 中 Blover 已死在 +51 后，Bungee 仍 +63 lift、+138 DieNoLoot，无异常；stale target handle 无对象。与源 `BungeeLiftTarget`（`Zombie.cpp:1252-1258`，null 则只播 anim_raise 返回、不 floop）一致。
- 新增释放检查：`B30` `:661`：抓取后持 10t（cd=40）→ `DieNoLoot(Bungee)` 清 OnBungeeState 1→0 → 下一 `rt.Step` cd **40→39**，总 grab+**51** 死（无双重 TickPreGate）。`B30` 的 `onAfter=0, cdHeld=40, cdAfter=39, deathTotal=51`。

### 2.3 plants-first tick 序（R71-03）PASS
- `E11` `:979`：先 `Spawn Z_21`（bH=219）→ 再真卡 CABBAGE_PULT (0,3)（cabH=220）；insertion `bIdx=25 < cabIdx=26`。1 次 `rt.Step()` 后 `cooldown=9`（10→9）、`OnBungeeState=1`、`bPhase=7`、`bTarget=220==cabH`。即老 Bungee 先存在也不再吞掉 Cabbage 的抓取当 tick。
- `E12` `:980`：后续 4 个 Grabbing tick cooldown 保持 9（R69 gate 仍生效）。
- `E21` `:1143`：插入 B1,C1,B2,C2（b1=255<c1=256<b2=257<c2=258）时，一 Step 两只 Cabbage 都 10→9、都 OnBungeeState=1，且各被自己的 Bungee target（b1T=256,c1H=256；b2T=258,c2H=258）。对应 `ActorSceneBridge.cs:526-547` 的先 plants 后 non-plants stable snapshot。
- 说明：`ActorKind` 只有 Plant、Zombie（`ActorDefinitions.cs:8-12`），无第三种 actor，所以「plants then non-plants」在 actor 层即 plants→zombies；这是本项成立的依据。

## 3. 新 FAIL `REVIEW12-MECH-01` — golden 的 legacy tick 序只在测试 opts-out，live 旧存档恢复走新序并失败

### 3.1 代码事实（HEAD afffb77）
- `src\Level\ActorSceneBridge.cs:200` 新增 public `PreserveLegacyInsertionTickOrder`；`:526-547` 默认 false 使用 two-phase snapshot；仅 true 才用旧 insertion `orderedActors`。
- 唯一设 true 的地方是 `src\Dev\SaveGoldenProbe.cs:357`：`var bridge = new ActorSceneBridge(assets) { PreserveLegacyInsertionTickOrder = true };`（全仓搜索只有这一处赋值）。
- live 场景 `src\Level\LevelScene.cs:519`：`_bridge = new ActorSceneBridge(_assets);` → 默认 false（plants-first）。恢复路径 `LevelScene.cs:5717` `_runtime.ReplayMidlevelSnapshot(snapshot, out error)`；失败在 `:5739-5742` 打印 `LEVEL resume replay failed: ...; clearing slot and starting fresh`，`ClearCurrentLevelResume("invalid-resume")` 后重建 runtime。
- 存档恢复的契约就是「用同 seed 新 runtime 按 tick 重跑」：`SAVE_COMPATIBILITY.md:13-15`（旧存档能否恢复完全取决于重放确定性）；`:86-90` 对 digest/帧内顺序漂移要求先定位，确认预期行为改变才走受审计的重新冻结；`:98` 把「重排共享 RNG 消费」列为存档格式的一部分。

### 3.2 本轮实验（只改仓库外 scratch 的一行）
- 在本轮 scratchproj 中把 `src\Dev\SaveGoldenProbe.cs:357` 恢复成 `new ActorSceneBridge(assets)`（flag 关；其余代码与 HEAD 相同，`tests/fixtures/saves` 从主仓原样复制；未改 payload/expected/manifest 任何字节）。
- 运行：`godot --headless --path <scratchproj> --fixed-fps 60 --mute -- --golden-saves` → **exit=1**；`runs` 对应输出 `work\w5-review12-mech-r141\golden-off.stdout.log:1683` **`GOLDEN SAVE SUMMARY pass=28 fail=87`**。
- 27/30 个 case 至少有一项 FAIL。仅 3 个全绿：`1-1-battle-oldest-r14`、`1-1-card-actions-r14`、`2-5-whack-base-r69`（全为无 plant×zombie 同 tick 的简单场景）。
- 失败字段统计：`StateDigest=25, EventDigest=25, BehaviorHash=25, PlantDigest=10, replay=2`（共 87 行 FAIL；以 manifest 的 30 case id 计 27 个 distinct id）。
- 例子：`golden-off.stdout.log:164` `GOLDEN SAVE FAIL id=1-1-reward-landed-r85 field=replay expected=ok actual=ReplayMidlevelSnapshot failed: resume action failed at tick 4440: 'sun' rejected at tick 4440 (a=0,b=0,c=0,x=444.000,y=325.000)`；`:164` 同类的 `1-1-reward-close-r85` 在 tick5282 的 `'sun'` 拒绝；`:371` `2-1-dave-battle-r69 field=StateDigest`；`:1106` `1-2-battle-r99-head field=PlantDigest`。
- 对照：HEAD 原样（flag=true）同一 golden 命令 exit0，**pass=30 fail=0**（`work\w5rev12mech-save-golden.out:32`）。

### 3.3 判定与建议
- **FAIL 的核心不是「golden 红/绿」而是「live 的旧存档恢复已经不再走 golden 验证的语义」**：live `LevelScene` 用 plants-first；`SaveGoldenProbe` 用 legacy insertion。若旧存档（pre-R71 创建的 30 个 golden payload 是真实历史存档）现在被恢复，`ReplayMidlevelSnapshot` 会用 plants-first，得到与 golden-off 相同的分叉/拒绝 → `TryRestorePendingResume` 清槽重建，玩家旧存档被当作 invalid 丢失。30/30 只证明「另有一条旧序回放能对上旧期望」，不能证明恢复路径正确。
- 建议（供 lead 裁决，本席只读未改）：若要保留 SAVE_COMPATIBILITY 跨版本契约，**旧存档的 live 恢复路径必须使用记录时的旧序**（例如在 snapshot 上做版本标记/迁移，由 `LevelScene`/runtime 按 snapshot 版本选 legacy order；不是只在 `SaveGoldenProbe` 选）。若 lead 明确宣布 pre-R71 存档不再兼容，则应按 SAVE_COMPATIBILITY 的受审计重新冻结/版本升级流程更新 expected 并记录证据，而不是保留一个只在测试里用的 prod switch。当前两种都没有发生：`golden-legacy flag` 是未审计的测试旁路，不能接受为“golden 30/30 PASS”。
- 这条 FAIL 不影响 R71 的三项 gameplay 机制修复本身（§2 全部独立 PASS），但它阻断发布/全绿结论。

## 4. 音频 / 其它观察（不计 FAIL）
- R71 diff 只改 `ActorSimulation.cs`（加 held `TickPreGate`）、`World4BloverBalloon.cs`（拆 `TickPreGate`/`Tick`）、`World4Pogo.cs`（列改用 CellColumn）、`ActorSceneBridge.cs`（tick 排序 + flag）、`SaveGoldenProbe.cs`、`R49W5M1Probe.cs`、Core test；没有新 cue/music/RNG 调用。`TickPreGate` 的 Die 无 PlayFoley（源 `Plant::Die` 也不播）；`BungeeLiftTarget` 在 plant 已 dead 时仍走 anim_raise 相位但不 floop（源 `Zombie.cpp:1252-1258` 先 Play reanim，null plant 直接 return，不播 floop），本轮 `B14/B21` 的相位/时点实测吻合。全部窗口 `--mute`，未做实际听感/波形，不能独立证明音量类问题；本轮也没有能指向音频顺序的新 FAIL。
- 未计入 FAIL 的静态线索（方向，供后续轮）：`ActorSceneBridge._actors` 是单个 `Dictionary<long,Actor>`；.NET Dictionary 在 Add/Remove 后会复用 entry 槽，C# 小样本（`work\w5-review12-mech-r141\dictprobe`）可见 `P3` 出现在 `P2` 前。R71 的 `existing relative order` 不是源 per-kind `DataArray` 的 slot-index 序（`PvZ\PvzpLib\DataArray.h:109-188` 空闲槽复用、索引升序迭代）；混合删僵尸后再种植物是否在真窗产生差异本轮未证，只记录为候选，未计数。
- 另：源 `Plant::Die` 的 FlowerPot 被解除覆盖时 `RandRangeFloat(10,15)`（`Plant.cpp:4955-4963`）在 port 是 `FlowerPotComponent.Tick` 的 transition 检测下落（`FlowerPotComponent.cs:46-59`），held Blover 于 +51 在自己 plant tick 死后，这个 RNG 会排到下一 tick；本轮未以独立 RNG oracle 确认，故只列候选，不作为 FAIL。

## 5. 范围、边界、复现
- 只裁决 W5-M1（当前可路由的 5-1）机制/音频及 R71 改动；未验 5-2..5-10、5-5、5-10。seed 仅 20261213、en、无 HD、非全屏；没跑完整自然 10 波通关。
- 未跑：validate-data、selftest、capability、其它席位旧回归全量；已跑作者 R49 双窗、Core、两静态门禁、主仓 golden、独立 scratch 双窗。其它席位的 12 轮 DATA/VISUAL 报告未作为本席结论依据。
- 独立 scratch 的探针部分状态由 `MakeAtBottom` 直接设 Z_21 的 AtBottom/targetCol/StateTimer（与历轮作者同法；Bungee 其余状态机真跑）；植物全部是真实 5-1 chooser 卡种 `rt.TryPlantSelected`，Step 是真实 `rt.Step()`。A 组的 CHOMPER 真实种了 5 株；B 组 Blover 的 50t→DOINGSPECIAL、cd 递减与死亡均为自然 Tick；E 组 Cabbage cooldown=10 是探针直接设的缩短参数（作者历轮同法）。
- 复现命令：
```powershell
# 作者 R49（主仓；800 带 build，1280 -NoBuild）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev12mech_r49_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev12mech_r49_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild
# 独立 scratch（src 已 mirror HEAD；仅 scratch 有 W5Review12MechProbe 及关闭 flag 的 SaveGoldenProbe 实验副本）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review12-mech-scratch.ps1 -Tag w5rev12mech_p800b -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review12MechProbe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review12-mech-scratch.ps1 -Tag w5rev12mech_p1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review12MechProbe.tscn -TimeoutSec 600 -NoBuild
# Core / gates
cd D:\all\项目\PVZGodotZP; dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo
pwsh tools\fidelity\CoordinateGate.ps1; pwsh tools\fidelity\LevelIdGate.ps1
# golden on (HEAD) / golden off (scratch; flag 关)：命令见 §3.2
```
- 证据索引：`runs\w5rev12mech_r49_800\run.log:314,320,329,334,709`；`runs\w5rev12mech_r49_1280\run.log:709`；`runs\w5rev12mech_p800b\run.log:172,176,177,178,179,340,341,501,502,661,819,979,980,1143,1155`；`runs\w5rev12mech_p1280\run.log:1155`；`work\w5-review12-mech-r141\golden-off.stdout.log:164,371,1106,1683`；`work\w5rev12mech-save-golden.out:32`；`work\w5rev12mech-core.log`。
- scratch 探针：`work\w5-review12-mech-r141\scratchproj\src\Dev\W5Review12MechProbe.cs/.tscn`；runner `work\r142-review12-mech-scratch.ps1`；golden-off 输出 `work\w5-review12-mech-r141\golden-off.stdout.log`。

**最终判定（第十二轮机制/音频席）：FAIL。** R71 的 `CellColumn`、held Blover pre-gate（Grabbing/Rising/释放）、plants-first tick 序三项主修复本席双窗独立复验 PASS；但 `REVIEW12-MECH-01`：golden 只在 `SaveGoldenProbe` 显式用 legacy 插入序，live `LevelScene` 恢复旧存档走 plants-first，关闭 flag 的 golden 27/30 case 失败（87 字段 FAIL，含 2 个 replay 拒绝）→ 30/30 不能作为真实存档兼容证明，旧存档 live 恢复会被清槽重建。
