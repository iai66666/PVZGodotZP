# W5-M2 第七轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m2-review7-mech`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review7`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`e3ed07c4fffb1ed0259919a23d5b28c4709e8b35`（`e3ed07c`，R98 后三席 PASS 的 docs-only 提交）。开工 `git status --short` 为空；本席只读 production/test、未 commit，仓内只新增本文件。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。仓外 scratch/日志以 `D:\all\项目\DSH工作区\work\w5-review7-m2-mech-r141`（下称 R7DIR）为根。
> 已读：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` 的 5-1/5-2、首通与 replay deferral、§3.3/§6 M2 段；`docs/W5_M2_R93`..`R98.md` 全文；`INDEPENDENT_W5_M2_REVIEW1..6_*`（MECH 全文，DATA/VISUAL 的结论、FAIL、观察与残余段）；`W5_M1_R49..R93.md` 逐份标题与结论/关键修法。
> 范围：只验 5-2 / 5-1 边界 / R97–R98 近期改动；首通范围；W5 finished replay 按 R96/WORLD5_SCOPE 明确 deferred，不要求 pool49/30 波。未重扫 pre-4-1、第四大关或旧全量。

## 0. 结论（先给 lead）

**PASS（机制/音频席，审定 HEAD e3ed07c）— 未发现、未确认新的产品级 FAIL。**

- `31a53f9..HEAD` 只有三份 REVIEW6 docs（`git diff --stat 31a53f9..HEAD`：3 files，408 insertions），production/test 与第六轮 PASS 审定的 R98 完全相同；本轮没有把作者自报或 REVIEW6 日志冒充本轮 fresh 证据。
- 本席 fresh 静态复核：`LevelScene.SeedChooser.cs:995-1016` 警告出现分支没有 `PlaySfx`；`1024-1056` 的 Accept/Repick 静默；`1061-1074` 仅 pointer-down YES/NO 播 `gravebutton.ogg`；`1079-1085` 键盘映射无音；`LevelScene.cs:4093-4100` 在暂停/chooser 快捷键前吞键。`LevelRuntime.cs:216-220` 每 chooser 构造只 `Evaluate` 一次。R98 行为在源码上保持。
- 新方法、未复用的动态角度：5-2 的 FLOWER_POT 已进卡池，故本轮第一次买了 **right-side roof cols5..8 × rows0..4 的全部 20 个右侧盆**，并在每个新盆上各叠种一棵 Cabbage-pult，共 20 盆+20 株：**20/20、20/20 通过**（S11/S13）。这是 5-1 的预置 0..4 列与 R93 只买 (4,2) 未覆盖的输入域。
- 独立探针原始输出是 `pass=21 fail=2, exit=1`。两条 raw FAIL **都是本席探针自身的 oracle 错误，不是产品缺陷**，逐条反证见 §1.2：S18 把平坡段错误要求为“Y 必须变化”；S20 用带 `.ogg` 的字符串过滤裸 Foley cue 名，故永远不匹配。未把这两条 raw FAIL 抹成 PASS，也不据此判产品 FAIL。

| 本轮 fresh 检查 | 结果 | 证据（均 R7DIR） |
| --- | --- | --- |
| 仓内 HEAD/工作树 | `e3ed07c`；开工 clean，仅新增本报告 | `git status --short`、`git diff --stat 31a53f9..HEAD` |
| scratch 与主仓关键源 SHA256 | `LevelScene.SeedChooser.cs` / `LevelRuntime.cs` / `SeedChooserAdvisor.cs` / 5-1,5-2 JSON / `WalkerComponent.cs` / `LevelRuntime.Battle.cs` 全相等 | `Get-FileHash`（本轮记录） |
| 仓外 scratch `dotnet build PVZGodotZP.csproj -c Debug --nologo` | **0 errors / 155 warnings**（既有警告） | 本轮终端 exit0；scratch 只多本席 `W5M2Review7MechProbe.cs/.tscn` |
| 本席新探针 800×600 真 Windows 窗 | raw **21 pass / 2 fail**，exit1，9.0 s；21 项通过含 S1–S17/S19/S21 与 2 张 capture。2 FAIL 均为夹具错误（§1.2） | `runs/r7mech_indep_800/run.log`（333 行；SHA256 `B95B914CF4277E2CD09B143C11571C3DFA46BCAA0DCD7F1696F06A26532F1BA7`） |
| 本席独立探针源码 | 311 行；SHA256 `A68DC96B634349B52C88D6C69D96454FD92D2CC8CA2CCEAEC48F84281F7110AF` | `scratchproj/src/Dev/W5M2Review7MechProbe.cs`；runner `run-official.ps1` SHA256 `C2D485E1A6F7E454C933EAFCCC1F6FCE4A43D681186626B4D3F5922A1182DB73` |
| 新 FAIL | **0（确认产品级）** | — |

## 1. 本轮新动态角度 — 5-2 可购买 FLOWER_POT 的右侧屋顶列与屋顶 Pole-vaulter

### 1.1 成功路径（fresh 新 profile、seed 20261507、800×600）

探针不调用作者 R93/R49 的断言，只复用同一真 `LevelScene.tscn`/`LevelRuntime`，用新 profile `W5M2Review7Fresh`（Level42、unfinished、34 解锁）与 seed **20261507**。完整流程：real Intro → Chooser Interactive（pool34）→ 经 chooser pointer handler 手动选 `[SUNFLOWER, FLOWER_POT, CABBAGE_PULT, WALL_NUT, CHERRY_BOMB, SQUASH]` → 真 Start（有日照+盆，无警告）→ Battle。随后 `TryPlantSelected/SelectBattleCard/Step/SpawnZombieAtForTest` 均走生产 runtime。

| 项目 | 实测（`runs/r7mech_indep_800/run.log`） |
| --- | --- |
| 窗口 | `display=Windows`, `visible=800x600 window=(800,600)`（S1/S2） |
| 首通/介绍/池 | `phase=Intro pool=34 firstTime=True replay=False`→`phase=Chooser ui=Interactive cards=34 guard=425`→Battle（S3/S4/S7） |
| 真实选卡确认 | selection 精确等于 6 张，`phase=LawnLay confirmed=6`，无 warning（S5/S6） |
| 5-2 预置 | 20 live `P_34`，只占 cols0..3 × rows0..4，`minX=40 maxX=280`，cols4..8 无预置盆（S9） |
| 右侧裸地控制 | 在从未预置的 (5,3) 直接选 Cabbage：`can=False try=False sun=5000`，无 `P_33` 生成（S10） |
| 买盆铺满右侧 | **20/20** cells `cols5..8 × rows0..4`：每格 `SelectBattleCard(FLOWER_POT)`→`CanPlantSelectedAt`→`TryPlantSelected` 成功；actor `P_34`、`IsBasePlant=true`、X=`40+80*col`、Y=`GridToPixelY(col,row,Roof)`（col≥5 为 `row*85+70`）、`HasFlowerPotAt(col,row)=true`、`ActorInstance.PlantCellColumn=col`（S11） |
| 买盆花费/总数 | 20×25：`sun 5000→4500`；live P_34=20→**40**（S11/S12） |
| 在每个新右侧盆上叠 Cabbage | **20/20**：`SelectBattleCard(CABBAGE_PULT)`→can/try 成功；新 `P_33` 是 normal（`IsBasePlant=false`）、盆仍 alive/base；X/Y 同源网格、`PlantCellColumn=col`、`HasFlowerPotAt` 仍 true（S13） |
| 叠种花费/总数 | 20×100：`sun 4500→2500`；live P_33=**20**（S13/S14） |
| 截图 | `r7mech_indep_800_right_side_20pots_20cabbages.png`、`..._after_vault.png` 均 SavePng OK |

对照源码：`FlowerPotRules.PreplacedRoofCells`/`PreplacedColumns(42)` 只给 4 列×5=20；`FlowerPotRules.CanPlant` 的花盆分支对空 roof 格直接 OK（195-197），普通种子需 live pot（199-200）。项目 `LevelRuntime.Battle.cs:508-568` 用同一屋顶规则、`:589-604` 以 `GridToPixelY(gridX,gridY,Roof)` 建 actor；`ActorInstance.cs:588-591` 固定 `PlantCellColumn`；`ActorSceneBridge.cs:1557-1570` 按固定列找 live/not-on-ground 盆；`Actor.cs:454-466`/`LevelScene.cs:2336-2350` 的 pot −5 高度/ghost 也用该列。实测 20+20 全中，说明 5-2 新放开的 cols5..8 未漏掉落点、基座分类、盆存活性或列查找。

### 1.2 Z_05 屋顶实际挥杆 + 两条 raw FAIL 的逐条归因

为了换角度，本轮在 5-2 真正种好 20 个右侧盆及 Cabbage 后，又在预置盆 (3,2) 种了 Wall-nut（S15：id `P_04`, x=280, y=280, hp=4000），然后 `SpawnZombieAtForTest("Z_05",470,2)` 实际跑 `rt.Step()`（S16：handle72, x470,y210）。该 Z_05 为 5-2 allowed 新进入屋顶的既有角色，最近可 vault 目标其实是刚在右侧种下的 **Cabbage (5,2) x=440**，不是 Wall-nut；日志 S17 的名称“Wall-nut target”是夹具误标，实际速度也吻合前者：`VaultSpeed=-0.285≈(trunc(469.69)-440-80)/(43/24*100)`。

- **S17 PASS（真实进入/退出 vault）**：vault start tick839、exit1019，`Vaulting`共 **180 ticks**，`Vaulted=true`，退出 `Walking`；startX469.69、startY210。
- **S19 PASS（vault 完成与净位移）**：vault 中 `X -= VaultSpeed`，负 speed 使 X 向右约 +51.24 到约520.9；源 loop-end `X-=150`，得到日志 endX**370.926**、净 −98.764。`Walking,Vaulted=true`。raw detail 的 `expectedEnd=268.453` 是探针诊断式把负 speed 的符号算反，未参与任何 pass 条件，勿引用为产品期望；按源式 `X_start − speed*180 −150 =469.69 −(−0.285×180)−150≈370.9` 与实测一致。
- **S21 PASS（范围很窄）**：Wall-nut 全程仍 hp4000；它不是此 Z05 的最近目标，故不能以此声称测了 Wall-nut 的 vault 关系，仅说明没有误伤它。

**raw FAIL S18（非产品 FAIL）— 把平坡段误要求为必须跨坡**：探针断言 `ticks==180 && maxErr<0.01 && maxY−minY>0.5`。实测 `ticks=180 maxErr=0 minY=maxY=210 span=0`。实际目标是 col5 Cabbage，导致整个 Vaulting 期间 X 从469.69向右到约520.9，`GetZombiePosYBasedOnRow` 在该区（X+40≥440）本来就是平段；源/项目 `WalkerComponent.cs:209-217` 每 tick `Y=GetZombiePosYBasedOnRow(X,row, Roof)`，这里 oracle 也恰为常量210。故 **maxErr=0 是对上原版**，span=0是正确行为；探针的 slope>0 要求是错误期望。本轮因此不宣称覆盖了屋顶左坡 Vault Y 曲线（未改夹具、未重跑，遵 lead 收束）。

**raw FAIL S20（非产品 FAIL）— CueLog 过滤了不存在的 `.ogg` 后缀**：日志 `cues=[]` 只因本席探针寻找 `CueLog` 中含 `grassstep.ogg`/`polevault.ogg` 的条目。实际 `ActorContext.Cue(cue)=>Host.PlayCue(cue)`（`ActorContext.cs`），`LevelRuntime.Host.cs:86-107` 原样转发，`LevelAudioBridge.cs:338-368` 对 Foley 走 `CueLog.Add(cue)`，条目是**裸原版名** `grassstep`/`polevault`，并不带 `.ogg`/`sfx:`。项目 Z_05 数据 `vault.timedCues` 同名，`WalkerComponent.cs:621-638` 依数据发 cue。故过滤必空，不能推出没有播；这是本席断言 bug。未修正重跑，故本轮不把“原版 +36/+72 cue 时序”计作 fresh 动态 PASS；静态调用仍在 R46/W5-M1 的既有覆盖下。

### 1.3 这为什么仍是新的有效负向证据

- 与 R93 买 (4,2)、R94/R95 关注警告/键盘、R96/R97 关注 fallback/音频、R6 关注 Start静默/完整音频链不同，本轮首次覆盖 **5-2 独有的可购买花盆在整个右侧无预置区 (cols5..8)**，并逐格核对坐标、固定列、盆/叠种层与花费，20×2 格无异常。
- 5-2 allowed 新增的既有 Z_05 也在屋顶实跑入/出 vault：180 ticks、net位移、Vaulted/Walking 与源一致；没有看到下一条产品级偏差。S18/S20 的代码行为已按源解释，非新 FAIL。

## 2. 近期 R98 / R97 静态复核（无新问题）

- R98 生产 diff 只在 Start 警告出现处删 `buzzer.ogg`；当前 `LevelScene.SeedChooser.cs:1006-1016` 只填队列/显示第一条/重绘，无 `PlaySfx`。全文件 `PlaySfx` 仅在选卡/退卡/Start down/菜单/Almanac/Reselect/store 等既有路径及 `:863` Dave-locked buzzer、`:1067/:1072` dialog pointer-down gravebutton。没有新的重复/漏音调用。
- R97/R96 的 modal 键盘静默、pointer-down gravebutton、up 同按钮才动作与 `_UnhandledKeyInput` 守卫仍在 HEAD 原行（`SeedChooser.cs:876-894,1024-1085`；`LevelScene.cs:4093-4100`），本轮未找到新机制/音频偏差。
- `LevelRuntime.cs:214-220` 仅一次 `BuildEffectiveChooserProfile`→`SeedChooserPolicy.Evaluate`；`:398-435` helper 与 `LevelRuntime.ChooserStore.cs:29-39`/`.Coins.cs:140-150` 的 W5 finished→首通门保持。此前 R5 已动态验过保留 Purchases/Coins 的两轮 SHOP→Back；本轮没有新反例。
- 对 `SeedChooserAdvisor` 的 flags/顺序/8 对升级/工具提示的先前结论只作静态重读：与 PvZ `SeedChooserScreen.cpp:568-698,854-909`、`Board.cpp:9048-9080` 未见新差异。首通 5-1/5-2 本轮实际路径（有日照+FLOWER_POT）无 warning；S3/S4 的 firstTime/replay gate 实测仍成立。

## 3. 诚实边界 / 未跑

- 按 lead 在探针首跑后的“立即落盘、不再扩跑”指示，本轮 **未补跑修正版探针、1280×720-Wide、官方 R93W5M2Probe、R49W5M1Probe、Core full、selftest/golden/validate/gates**；只 fresh build scratch + 该 800×600 探针。不能把这些未跑项写成 PASS；之前轮次报告/作者自报仅作历史证据。
- 未做听感/录波；runner 仍带 `--mute`。本轮未取得新的有效 foley 时序动态证据（S20过滤 bug）；R98 音频结论是源码对照，不是本席新 CueLog 实测。不把 S20 的[]解释为实际静音。
- S18 未覆盖左坡段 Vault Y 曲线（实际是右侧平段）；S15 的 Wall-nut 不是 vault 目标。不把 180-tick Z05 结果扩写成全部拦截/冻结/断头情况。
- 未自然打穿 20 波/奖励；未验 5-3..5-10、未重扫 pre-4-1/W4。未改 production/test、未 commit；仓内只新增本文件。scratch、探针、日志、截图全部仓外。

## 4. 证据索引 / 复现

R7DIR=`D:\all\项目\DSH工作区\work\w5-review7-m2-mech-r141`：
- `scratchproj/src/Dev/W5M2Review7MechProbe.cs`（311 行，SHA256 A68DC96B…F7110AF）、同名 `.tscn`；runner `run-official.ps1`（SHA256 C2D485E1…182DB73）。
- `runs/r7mech_indep_800/run.log`（333 行；SHA256 B95B914C…32F1BA7）：关键行 `:235` S9、`:277` S11、`:319` S13、`:327` S17、`:328` S18 raw FAIL、`:329` S19、`:330` S20 raw FAIL、`:333` SUMMARY 21/2；`:386-387` stderr 重复的 raw FAIL。S1–S8/S10/S12/S14–S16/S21 与 capture 行同日志。
- 截图 `runs/r7mech_indep_800/r7mech_indep_800_right_side_20pots_20cabbages.png`、`..._after_vault.png`。
- 主仓锚点（HEAD）：`src/FlowerPotRules.cs` 实际路径 `src/Core/FlowerPotRules.cs:118-137,193-210`；`src/Level/LevelRuntime.Battle.cs:508-568,583-604`；`src/Actors/ActorInstance.cs:588-591`；`src/Level/ActorSceneBridge.cs:1557-1570`；`src/Presentation/Actors/Actor.cs:454-466`；`src/Actors/WalkerComponent.cs:173-217,601-638,897-913`。
- 原版：PvZ `Lawn/Widget/SeedChooserScreen.cpp:556-566,610-698,977-1071`、`Lawn/Widget/LawnDialog.cpp:197-234`、`Lawn/CutScene.cpp:1036-1070`、`Lawn/Zombie.cpp:1712-1799`。

复现命令（仓外；已按本轮 runner 实测）：
```powershell
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review7-m2-mech-r141\run-official.ps1 `
  -Tag r7mech_indep_800 -Resolution 800x600 `
  -Scene res://src/Dev/W5M2Review7MechProbe.tscn `
  -Project D:\all\项目\DSH工作区\work\w5-review7-m2-mech-r141\scratchproj -NoBuild -TimeoutSec 300
```

**最终判定：W5-M2 第七轮机制/音频席，审定 HEAD e3ed07c：PASS（未发现新的产品级 FAIL）。** 5-2 新可买花盆在右侧 cols5..8 全部20格、每格叠 Cabbage 20/20 均通过；Z_05 屋顶实跑180tick完成 vault 且 Vaulted/Walking/位移/平段Y oracle一致。独立探针 raw 21/2 的两条 FAIL 已逐条证为探针 oracle 错误，非产品缺陷；没有把未跑项或错误断言写成通过。
