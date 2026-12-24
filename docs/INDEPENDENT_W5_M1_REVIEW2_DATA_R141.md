# W5-M1 第二轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：`w5-review2-data`（fresh，只读）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review2`。
> 项目：`D:\all\项目\PVZGodotZP`；开工与收尾 `HEAD=21515827d0f0ab86e4cb7e9ccc7e6f180a59ead4`（2151582，R52 修复提交）。未改 production/test、未 commit；仓库唯一新增为本文件。
> 原版证据：`work/pvz_research/_src/PvZ-Portable/src`（下称 PvZ）。外置独立探针/日志只写在 `D:\all\项目\DSH工作区\work\w5-review2-data` 与 `runs`，不在被审仓库。

## 0. 结论（给 lead）

**FAIL — 第二轮仍不能判通过。** R52 对首轮三项数据/预览缺陷（roof preview 几何/入池上限、预览 Bungee CUTSCENE、裸屋顶提示）的已声称主体行为本轮均实测成立；5-1 数据/能力边界和首轮未闭合的“同一真实解锁史”奖励链也补齐通过。但 R52 的 roof preview 修复过度删除了一处原版 RNG：预览 Bungee 在 `PlaceAZombie` 中仍会抽两次被丢弃的 `Rand(15)`，项目现在完全不抽，导致共享 RNG 状态及后续首个消费者（战斗初始天降阳光倒计时）偏离。

| 编号 | 严重度 | 结论 |
| --- | --- | --- |
| **W5-DATA2-F1（新 FAIL）** | 中高 | 5-1 预览 Bungee 跳过原版 `PlaceAZombie` 的 Y/X 两次 `Rand(15)`；固定位置正确，但共享 RNG 顺序错。seed=20261213 实测当前 `LEVEL sky sun init countdown=646`；若补回缺失两抽，项目同一消费者会得 **564**（差 82 tick）。 |
| 首轮 DATA-F1 | 部分关闭 / 仍受 F1 影响 | 8 个普通槽位与 Bungee `(950,50),row0,PHASE_CUTSCENE`、禁格 `(0,0)`、raw Bungee=2→cap1、total19 均实测正确；仅 RNG 顺序新 FAIL。 |
| 首轮 DATA-F2 | PASS（本席范围） | 预览 Bungee phase=Cutscene、`anim_drop`、100Hz `TickPreview` alt 曲线；对照 PvZ `Zombie.cpp:1389-1396` 的完整 sin 周期确为 40→0→40→80→40，R52 对首轮简化描述的纠正正确。 |
| 首轮 DATA-F3 | PASS（本席范围） | 英文/中文、首次 5-1/重玩提示 key 与原文逐项实测通过。 |

## 1. 本轮实跑基线（HEAD 2151582）

| 检查 | 实测结果 | 证据（`D:\all\项目\DSH工作区\`） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln --nologo` | exit0，**0 errors / 202 warnings** | 本会话命令；`work\w5-review2-data\build.log` |
| Core 全量 `--no-build` | **1926 passed / 0 failed** | `work\w5-review2-data\core.log` |
| headless `--validate-data`（隔离 APPDATA） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 ... crossIssues=0` | `work\w5-review2-data\validate-data.log` |
| `CoordinateGate.ps1` / `LevelIdGate.ps1` | PASS 202 files / PASS 183 files | `coordinate-gate.log`、`levelid-gate.log` |
| `CapabilityReport --check --no-build` | exit0，`capability report is current` | `capability-check.log` |
| 1-1 LevelScene `--selftest --mute` | **239 pass / 0 fail** | `selftest-1-1.log` |
| `run-save-golden.ps1`（设 `GODOT_BIN`） | **pass=30 fail=0** | `save-golden.log` |
| 作者 R49W5M1Probe 真窗 800×600，新 tag/profile | exit0，**59 pass / 0 fail** | `runs\w5rev2data_r49_800\run.log` |
| 作者 R49W5M1Probe 真窗 1280×720 `-Wide` | exit0，**59 pass / 0 fail**；布局/逻辑值与 800 同 | `runs\w5rev2data_r49_1280\run.log` |
| 作者 R175EndToEndProbe 800×600 | exit0，**37 pass / 0 fail** | `runs\w5rev2data_r175_800\run.log` |

## 2. 已独立确认 PASS 的数据 / 交互 / 预览

### 2.1 全 50 数据、能力边界与 5-1 字段
- 直接解析 50 个 `src/Data/Levels/*.json`：schema **v2×8 / v3×42**；`capabilities.levelScene` **true×41 / false×1 / 缺省×8**，与 `docs/CURRENT_CAPABILITIES.md` 一致。独立 scratch Godot 探针用真实 `LevelSceneRoute.IsImplemented` 计数 **routed=41**、五区仅 `5-1`（日志 `R141DATA PASS route inventory...`）。
- 5-1 独立读值：`startingSun=50`、`firstCountdown=1800`、`firstCountdownReplay=1800`、waves10/flags[9]、chooser pool33/required6/capacity10、reward `[FLOWER_POT]`、nextLevel `5-2`、Dave `1201`、introDur `8380`/house `PLAYERS_ROOF`/bg `background5.jpg` offsetX `-220`、allowed `[ZOMBIE,CONEHEAD_ZOMBIE,BUNGEE_ZOMBIE]`、intro types `[Z_01,Z_02,Z_21]` capacity10。与首轮一致，R52 未改关卡 JSON。
- `git diff --name-only 4bab99a..HEAD -- src/Data/Levels` **只有 `src/Data/Levels/5-1.json`**；5-2..5-9 仍 v2 pending，5-10 仍 v3/cap=false。
- 未把 `presentation.gameOverArt` 旧名/重玩完整规则等首轮已知边界误算为本轮 PASS；本轮 M1 仅首通 5-1。

### 2.2 roof preview 槽位/数量/上限（F1 几何与计数值）
独立 scratch 探针（`work\w5-review2-data\scratchproj\src\Dev\W5Review2DataProbe.cs`）在真实 `LevelScene` 启动后、未 Step 前读 `PreviewHandles`/`StreetSlots`；**800×600 EN 11/0、1280×720 EN 11/0、800×600 zh-CN 11/0**：
- 实测 slots：`(4,2)@1056,250; (2,3)@951,318; (2,1)@944,151; (2,0)@942,65; (0,3)@834,304; (1,1)@892,165; (2,4)@951,409; (4,4)@1057,422; (0,0)@950,50`（最后是 Bungee，不是普通占格）。
- 8 个普通预览逐个满足：不在 `(4,0)` 通用禁格，也不在 roof 新增禁用 `(0,0)`；`x = 830+col*56-5 + [0..14]`，`y = 70+row*90+odd30-(row*2-col*7+30)+[0..14]`，`Row=-2`。与 PvZ `CutScene.cpp:153-157,219-242,268-273` 一致。
- Bungee：`(950,50)`、`Row=0`、`IsPreview=true`、`BungeePhase=10(CUTSCENE)`；未占普通格；与 `CutScene.cpp:183-189,268-273,310-313` 一致。
- 原始候选 `rawBungee=2`、`rawTotal=19`；解释器 cap 后 Bungee=1，条目 `Z_01x6(c12),Z_02x2(c5),Z_21x1(c1)` 共9；其余普通按 `clamp(floor(c*10/total),1,c)` 全对。cap 对应 PvZ `CutScene.cpp:535-540`，total 保留 raw 19。
- 预览动画：作者探针双窗 676 samples、distinctAlts=73、min0/max80、`curveOk=True`、clip=`anim_drop`、phase10；本席另静态逐项核对 `CutsceneAltitudeFor` 及 `TickPreview` 对 `PvZAnimateCurve(200,0,counter,40,0,SIN_WAVE)`/`Zombie.cpp:4347-4375` 的 100Hz 递减顺序（含 0 时先求值再复位200）。

### 2.3 建议提示（F3）
独立探针通过真实 `LevelRuntime.SelectBattleCard` 选中 CABBAGE_PULT/SPIKEWEED 后读 `PlantingAdviceKeyForSelected(5,2)` 及 `LevelScene._loc.Text`：
- EN 首通：Cabbage 裸屋顶 → `ADVICE_PLANT_NEED_POT1` = `You can only plant in flower pots`；Spikeweed → `ADVICE_PLANTING_NEEDS_GROUND` = `Spikeweeds can only be planted on solid ground`；`CanPlantSelectedAt=false`。
- zh-CN 首通：上两 key 文本分别为 `你只能种在花盆里`、`地刺只能种在坚固的地面上`，与 CN V2 原文一致；均非英文 fallback。
- 重玩（AdventureFinished=true）探针：Cabbage 裸屋顶 → `ADVICE_PLANT_NEED_POT2` = `Plant a flower pot first`，Spikeweed 仍 NEEDS_GROUND；重玩池49（含 FLOWER_POT）仅作为提示分支环境，不宣称重玩模式全验。
- 对照 PvZ `Board.cpp:3720-3729,3761-3764`；项目实际显示入口 `LevelScene.cs:3867-3874` 只在 `TryPlantSelected` 失败后调用同一 `PlantingAdviceKeyForSelected`，不存在写了 key 却未接 UI 的断点。R52 的 `LevelLocalization.cs:48-51,86-88` 与探针实测一致。

### 2.4 5-1 奖励链：补齐“真实解锁史同一 profile”缺口（首轮 §4.1）
首轮指出 R49 手写 profile、R175 又把未来植物全塞 unlocked，均不是真实历史。本席在**仓库外 scratch 副本**做了两段连续实跑（原始仓库只读）：
1. 只在 scratch 的 `R175EndToEndProbe.WriteProfile` 把解锁列表改为真实 4-10 前状态：`SeedIndex<=31` 的植物 + SHOVEL = **33 个**（原仓库脚本 `:90-104` 是全植物列表，仅移除 CABBAGE_PULT，属测试夹具失真，不是产品失败）。scratch R175 800×600 **37/0**；`LEVEL award COMPLETION ... 40->41 ... added=[CABBAGE_PULT]`，真实写出 profile `Level=41, Unlocks=34, hasCabbage=true, hasPot=false, AdventureFinished=false`。证据 `work\w5-review2-data\runs\r2_chain_r175_800\run.log` 与 `...\profiles\R175Win_r2_chain_r175_800.json`。
2. 再由 scratch `R49W5M1Probe` 通过 `--profile=<同一文件>` **只读该真实持久化 profile**（仅在 scratch 给 WriteProfile 增加覆盖参数），真实启动 5-1：`pre-run profile Level41, FLOWER_POT locked`、intro→Chooser pool33 required6、实际通关落 FLOWER_POT 种子包→`CollectLevelAward`→600t→Won，**59/0**。日志 `...\r2_chain_51_800\run.log` 原文：`award COMPLETION saved source=won level 41->42 ... added=[FLOWER_POT] adventureFinished False->False finishesAdventure=False ... next=5-2`；结束 profile **Level=42, unlocks=35, hasPot=true, hasCabbage=true, AdventureFinished=false**。5-2 仍 pending。

### 2.5 旧 40 范围回归（已跑范围，不等于全量视觉/音频背书）
- 自动回归：build、Core1926/0、golden30/0、1-1 selftest239/0、validate/cap/two gates 均绿；R175 4-10 真实通→5-1 37/0；关卡 JSON 仅 5-1 曾改。
- 旧预览相关真窗：`PreviewRngR45Probe` **checks=80 failures=0**（8 seed，1-1..1-10，真实 preview actors/RNG next 值）；`R129PoolPreviewProbe` **405 pass / 0 fail**；`R119PreviewHintProbe` **61 pass / 0 fail**；`R159World4Level410Probe` **61 pass / 0 fail**。日志 `runs\w5rev2data_previewrng45\run.log`、`...r129pool`、`...r119hint`、`...r159_410`。
- 未重跑所有 W1–W4 逐帧视觉/音频/全真窗探针；本席只对上述数据/预览/奖励相关回归与静态 diff 背书。

## 3. 新 FAIL（逐条复现 + 源/项目证据）

### W5-DATA2-F1（中高）— roof preview 的 Bungee 少抽两次 PlaceAZombie jitter RNG，R52 修复过度

**原版（PvZ `Lawn/CutScene.cpp`）**：
- `FindPlaceForStreetZombies:268-273` 对 BUNGEE 直接返回 `(0,0)`（无格抽）；`FindAndPlaceZombie:310-313` 不为它置占格。R52 跳过格抽/占格这半正确。
- 但 `PlaceAZombie:139-196` 调用 `AddZombieInRow(type,0,-2)` 后：`153-157` roof 只改坐标、**不 return**；`158` 非 ZAMBONI → `163` 非 LittleTrouble → `168` 非2x2 → `172` `theGridY==0` 不为4 → **落到 `else:178-179` 依次执行 `Rand(15)`（Y）和 `Rand(15)`（X）**。直到 `183-189` 才把 BUNGEE 的 `mPosX=950,mPosY=50,mRow=0` 覆盖并设 GROUND render order。因此两次抖动的**结果被丢弃，但 RNG 调用真实发生**。

**项目（HEAD 2151582）**：
- `src/Level/LevelRuntime.Advance.cs:367-370` 对 Bungee 跳过 `PickStreetZombieCell`（正确）；`:379-405` 对其 `PreviewPosition` 回调在 `:398-399` 直接 `return (950f,50f)`，`:382` 直接置 `hasResolvedSlot=true`，因此完全绕过 `ApplyStreetZombieJitter`（通常在此抽 `NextBelow(jitterY)`、`NextBelow(jitterX)`，见 `LevelSceneMath.cs:308-311`）。
- 同文件 `:363-366` 的 R52 注释写“does NOT consume ... jitter draw”，与本席源对照相反；`docs/W5_M1_R52.md:24` 也写“不抽抖 RNG”，说明实现与报告同根错。
- 结果：Bungee 是 5-1 第9个（最后一个）预览，少两抽后当下无后续预览可立即显形，但所有后续用共享 `_rng` 的战斗初始化/波次/行选择等整体提前两次消耗。

**复现（scratch 独立探针，`W5Review2DataProbe.cs`，真实 LevelScene 5-1，seed=20261213）**：
```text
R141DATA RNG afterPreview=F53490D0556E37D3 ifTwoJitterDraws=F53496D0556E4205 skippedWouldBeY=11 X=4 actualNextSky=646 sourceExpectedNextSky=564 seed=20261213
R141DATA PASS preview RNG parity counterexample: source PlaceAZombie still draws Y/X Rand(15) for Bungee; project state equals post-preview state without those 2 draws
R141DATA PASS battle init ... observedNow=645 battleTick=1 initActual=646 actualPrediction=646 sourceExpected=564
```
即：在 `AddChild(LevelScene)` 完成、未 Step 时取 `LevelRuntime._rng`，其 `StateHash` 为 `F53490D0556E37D3`；对该 generator **Clone** 后补 `NextBelow(15)`、`NextBelow(15)`（值11、4，位置仍丢弃）得 `F53496D0556E4205`。实际下一抽 `NextRange(425,701)`=**646**，与运行日志 `LEVEL sky sun init n=0 countdown=646 seed=20261213` 一致（随后 BattleTick1 降到645）；补两抽后的同一消费者是 **564**，相差 **82个100Hz tick**。800×600 EN、1280×720 EN、zh-CN 均复现同 hash；日志 `work\w5-review2-data\runs\r2_data_800_v2\run.log`、`r2_data_wide_1280\run.log`、`r2_data_cn_800\run.log`。

**口径说明**：上面 `sourceExpectedNextSky` 是探针变量名，准确含义是“在 R52 当前共享流中补回源版遗漏的两抽后，项目下一消费者的值”，不是声称已重建原版全部启动 RNG。另发现原版 `Board.cpp:1398-1402` 在 StartLevelIntro 前（InitLevel）抽 `RandRangeInt(425,700)`，而项目 `LevelRuntime.Battle.cs:55-63` 在预览后的 InitializeBattle 抽该值；这是既有全关卡顺序差异，本席不将它另归为 R52 新缺陷，也不声称 564 是整条原版流的绝对值。无论旧顺序如何，**R52 删除源版 PlaceAZombie 明确执行的两抽**是独立、确定的新偏差，且在项目当前流中已造成可见的天降阳光时间偏移。

**修法/门禁**：Bungee 预览仍不抽格、不占格、不画参数抖动结果，但在 generic Initialize 完成后、预览 resolve 返回前，按源 `else` 分支顺序对共享 RNG 消耗 Y 再 X 两次 jitter（5-1 参数 JitterY/JitterX=15）；随后位置仍固定 `(950,50),row0`。建议 R49 probe 增加“预览后 state/下一抽”或“补两抽预测→战斗 sky-sun countdown”断言（现探针只查槽位/总数/alt/clip，故 59/0 没拦住）；不要只改日志或 digest（现 Digest 不含 RNG，无法发现）。

## 4. 未证 / 风险（不作为本轮新增 FAIL）
1. **未来首次非 5-1 的 POT1 文案风险**：`LevelRuntime.Battle.cs:485-486` 用 `!_daveAdventureFinished && Definition.Type=="adventure"` 决定 POT1。源 `Board.cpp:3722` 是 `IsFirstTimeAdventureMode() && mLevel == 41`；项目会把所有未来首次冒险 roof 关（5-2..5-9）都判 POT1，而应为 POT2。当前只有 5-1 可路由，故本轮 5-1/重玩实测均对，不计当前 FAIL；M2 打开前应按元数据/边界显式建模并加 5-2 真窗断言。
2. **未来 roof 特殊预览类型的禁格**：`StreetPreviewRules.CanUseGridCell` 在 `!poolStage` 时于 `:81-82` 早返回，只补了 roof `(0,0)`；PvZ `CutScene.cpp:248-261` 对 POLE_VAULTER/ZAMBONI/2x2 还有 `x==0`、`x==1 && gridY==0` 等限制。5-1 只有 NORMAL/CONE/BUNGEE，不触发；5-2 起含 POLE_VAULTER，开池前需补通用 roof/type 规则。
3. 重玩 5-1 的 20波/选卡 CrazyDave 自动选卡/roof 警告等整模式不在 M1 范围；本席只验了 POT2 提示分支和重玩池49，不能宣称重玩全通过。
4. 旧 40 只跑 §1/§2.5 列出的自动/预览/提示/4-10 真窗探针；没有重跑所有 W1–W4 逐帧视觉/音频/全量真窗，不能以本报告代替那两席。
5. R52 的视觉/机制修复（如绳/纸靶/arms/冰冻/燃烧等）不属本席逐项裁决；本席只确认作者探针与数据/交互路径的结果，不为其视觉/机制质量背书。

## 5. 证据索引（均在 `D:\all\项目\DSH工作区\` 下）
- 基线日志：`work\w5-review2-data\build.log`、`core.log`、`validate-data.log`、`coordinate-gate.log`、`levelid-gate.log`、`capability-check.log`、`selftest-1-1.log`、`save-golden.log`。
- 仓库原 runner 新标签：`runs\w5rev2data_r49_800\run.log`、`runs\w5rev2data_r49_1280\run.log`、`runs\w5rev2data_r175_800\run.log`、`runs\w5rev2data_previewrng45\run.log`、`runs\w5rev2data_r129pool\run.log`、`runs\w5rev2data_r119hint\run.log`、`runs\w5rev2data_r159_410\run.log`。
- 外置独立 scratch（不改被审仓库）：`work\w5-review2-data\scratchproj`（HEAD 2151582 的复制；仅加入/调整 scratch 探针）；runner `work\w5-review2-data\run-scratch.ps1`；独立预览/RNG/提示日志 `work\w5-review2-data\runs\r2_data_800_v2\run.log`、`r2_data_cn_800\run.log`、`r2_data_wide_1280\run.log`、`r2_data_replay_en_v2\run.log`；真实链日志 `runs\r2_chain_r175_800\run.log` 与 `runs\r2_chain_51_800\run.log`（profile 在 `runs\r2_chain_r175_800\profiles\R175Win_r2_chain_r175_800.json`）。
- 本报告是本席在仓库中新增的唯一文件；scratch 修改、日志、profiles、appdata 全部在仓库外。
