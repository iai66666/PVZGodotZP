# W5-M1 第十四轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：fresh `w5-review14-data`（第十四轮独立只读；未参与 R49–R76 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review14`。
> 项目：`D:\all\项目\PVZGodotZP`；HEAD=`baffadaddd21484d4e106bf698d810baf4c6a8d5`（baffada，R76）。开工与写报告前 `git status --short` 仅见同期 VISUAL 席未跟踪报告；本席未改 production/test、未 commit，仓库内只新增本文件。
> 原版：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。runner：`D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1`；宽屏探针使用 R76 同参数 runner 的仓库外副本。
> 已读：`FIDELITY_GATES.md`、`USER_BUG_LEDGER_W1_W3.md`（§1 契约、§6 V0–V9 全文）、`WORLD5_SCOPE.md`、`W5_M1_R49/R50/R52/R54/R56/R58/R60/R62/R64/R66/R69/R71/R73/R75/R76.md`；前 13 轮 DATA 审结论/FAIL 全文与 REVIEW13 三席全文；R75/R76 diff（`f20f53b..HEAD`）。
> 环境：Windows 真窗（非 headless）、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、en、800×600 与 1280×720 `-Wide`（可见 1066×600）、无 HD、非全屏。旧回归 R119/R120 为 zh-CN。

## 0. 结论（给 lead）

**PASS（数据 / 交互 / 预览席，第十四轮）— 0 个新 FAIL。** R75/R76 对第十三轮三条 FAIL 的相关修复，在本席独立双窗实测与独立仓库外探针中均成立；snapshot flag / 旧 golden / 5-1 数据 / 旧回归保持通过。按本席已执行范围，不阻断发布。

| 项目 | 本轮 fresh 实测 | 判定 |
| --- | --- | --- |
| 基线与门禁 | build 0 err；Core **1934/0**；validate `levels=50 ... crossIssues=0`；CoordinateGate PASS202 / LevelIdGate PASS183；capability current；1-1 selftest **239/0**；save golden **30/0** | PASS |
| 作者 `R49W5M1Probe` 800×600 / 1280×720 | 各 **109 pass / 0 fail**；VALUES pass=91 fail=0；battle digest `9C054AD5209480E2` len=1068 两窗同 | PASS |
| REVIEW13-VIS-01 盆格 ghost 高度 | R49 双窗 Chomper ghost 225 == 实际 225；Cabbage ghost 335 == 实际 335；独立探针另 6 个 seed 全等（§2.1） | PASS（已关闭） |
| REVIEW13-VIS-02 / 快照 flag | 旧 golden 30/0 无 flag 旁路；旧 golden 真实 LevelScene resume/Continue/save/reload 链 7163→7165 仍 false/legacy；legacy late-fail fallback（Sun+1 与 plant action 拒绝两类）均 runtime=true + bridge legacy=false；新 capture JSON 字面 true | PASS（已关闭） |
| REVIEW13-VIS-03 宽屏到账 | R49 两窗 `SunCollectTarget=(45,30)`、`CoinCollectTarget=(39,558)`；firstSkySun(411,60) latencyBattleTicks=80 两窗同（collect 591→arrival 671，rootX 0/133） | PASS（已关闭） |
| R76 Sun view 回归修复 | R105 `--case=all` 双窗各 51/0：`Sun token/view is NOT shifted...` 800 viewGlobalX=400、wide=533（root133+400）；独立探针未收集 sun view.Position=(400,200)，wide global=(533,200)，非 0 | PASS |
| 5-1 数据 | 独立 parse 50 关：schema v2×8 / v3×42、cap true×41 / false×1 / missing×8；5-1 SHA256 `3E1D99…48D8`、actors `1827…7DC` 未变；波次重算 MISMATCH0；R49 VALUES pot=25 / awardSeed=FLOWER_POT / savedLevel=42 / hasFlowerPot=True | PASS |
| 旧回归（fresh 800×600） | 10 条全 PASS（§4），另 R105 双窗 51/0×2、R109Wave 35/0、R69Dave 207/0 | PASS |

## 1. 本轮 fresh 基线（本会话自己跑）

工作目录：`D:\all\项目\DSH工作区\work\w5-review14-data\`。

| 检查 | 实测 | 证据 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` | exit0；**0 warnings / 0 errors** | `build.log` |
| `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo` | exit0，**1934 passed / 0 failed** | `core.log` |
| Godot headless `--validate-data`（隔离 APPDATA） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=9 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `validate-data.log` |
| `tools\fidelity\CoordinateGate.ps1` / `LevelIdGate.ps1` | `PASS 202 files` / `PASS 183 files` | `coordinate-gate.log`、`levelid-gate.log` |
| `CapabilityReport --check` | exit0，`capability report is current` | `capability-check.log` |
| `LevelScene.tscn --level=1-1 --selftest --mute`（隔离） | exit0，`SELFTEST done passes=239 failures=0` | `selftest-1-1.log` |
| `tools\save_golden\run-save-golden.ps1`（隔离） | exit0，**30 条 PASS / 0 条 FAIL**，`GOLDEN SAVE SUMMARY pass=30 fail=0`；KNOWN-REJECT 仅既有 `2-5-whack-loot-r55` | `save-golden.log`（30 PASS、0 FAIL） |
| 独立扫描 30 个旧 payload | 30/30 parse 后 `PlantsFirstTickOrder` 字段不存在；`Select-String "PlantsFirstTickOrder"` 命中 0 | 本会话命令；`parse-levels.out` |
| 作者 R49 800×600 (`w5rev14data_r49_800`) | exit0，**109 pass / 0 fail**；VALUES pass=91 fail=0；digest `9C054AD5209480E2` len=1068 | `runs\w5rev14data_r49_800\run.log:257,264,270,536,1366,1380-1382` |
| 作者 R49 1280×720 `-Wide` (`w5rev14data_r49_1280`) | exit0，**109 pass / 0 fail**；同 VALUES 字段、同 digest | `runs\w5rev14data_r49_1280\run.log` 同行号 |
| 数据 hash | 5-1.json `3E1D9977BEB6DA832104D85E83B5D6E80DE05F44C5A3448A6C5A8C0C12C048D8`；actors.json `1827533A1A4243AB104DFA307866E60945953A2D3EAF0AA2ACFFD6FA528E87DC` | `parse-levels.out` |
| 数据未漂移 | `git diff --name-only f20f53b..HEAD -- src/Data` 为空（R75/R76 未改关卡/角色数据） | 本会话命令 |

R49 双窗 VALUES（逐字段相同，仅 tag/wide 不同）：`pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`。`releasedDrops` 是采样瞬间值（该条断言为 `>=1 && carrierRising`，非固定数值），本轮两窗均为 1，不影响判定。

## 2. R75 / R76 相关修复复验（数据 / 交互 / 预览面）

### 2.1 REVIEW13-VIS-01 空盆格植物 ghost 高度：PASS（已关闭）

- 原版：`PvZ\Lawn\Plant.cpp:3538-3580` `PlantDrawHeightOffset` 先从 `Board::GetFlowerPotAt(theCol,theRow)` 取活盆；`aPot && !aPot->mSquished && seed!=FLOWERPOT` 时加 `PlantFlowerPotHeightOffset(seed,1.0f)`。`Plant.cpp:3486-3536` 在 scale=1 时：默认 −5，Chomper/Plantern −10，Scaredy-shroom 0，其余 `aScaleOffsetFix` 被 scale 公式消去。项目 `ActorDefinitions.cs:327` 的默认 −5 + actors.json 三个覆盖（P_07/P_26 = −10、P_14 = 0）与源表一致。
- 实现：`src\Core\FlowerPotRules.cs:217` 纯规则；`src\Level\LevelScene.cs:2342-2350` 的 `PlantCursorCellHeightOffset` 只对**种植格** ghost 查询 `bridge.HasFlowerPotAt(gridX,gridY)` 后加 `definition.FlowerPotHeightOffsetY`（FLOWERPOT 自身早退）；调用点 `:2452-2454`。手持 `_plantCursorGhost` 仍按 `:2443` 的 board=null 静态值。
- R49 双窗两条 PASS（`:264`/`:270`）：Chomper 真实选卡 pointer(120,300)→grid(1,1)，ghost GlobalY **225.000** == 真实种下 P_07 sprite GlobalY **225.000**（stateY 235，offset −10）；Cabbage pointer(40,375)→grid(0,2)，ghost **335.000** == 实际 **335.000**（stateY340，sprite local −5，offset −5）。
- **独立探针 `W5Review14DataProbe` 的新角度**：6 个真实 chooser 卡、6 个不同盆格，覆盖三种盆偏移类别 + 非零静态偏移，逐一种下再比较 ghost 与真实 ActorSprite（并验证铲掉植物后盆仍在、手持 ghost 值为 board=null 静态偏移）：

| seed | 格(col,row) | baseY | static | pot | ghostY == 实际 sprite Y | held cursor Y（board=null） |
| --- | --- | --- | --- | --- | --- | --- |
| CHOMPER | (0,2) | 340 | 0 | −10 | 330.000 == 330.000 | 310.000 |
| PLANTERN | (1,1) | 235 | 0 | −10 | 225.000 == 225.000 | 205.000 |
| SCAREDY_SHROOM | (2,0) | 130 | −14 | 0 | 116.000 == 116.000 | 86.000 |
| CABBAGE_PULT | (3,1) | 195 | 0 | −5 | 190.000 == 190.000 | 165.000 |
| PUMPKIN | (4,2) | 260 | +15 | −5 | 270.000 == 270.000 | 245.000 |
| PEASHOOTER | (0,3) | 425 | 0 | −5 | 420.000 == 420.000 | 395.000 |

6/6 均在双窗逐值相同（`work\runs\w5rev14data_p800c\run.log`、`..._p1280c\run.log`；两SUMMARY `pass=19 fail=0`）。所以 R75 的修复不是只覆盖两个被点名的 seed，而是对 5-1 池内 0/−5/−10 三类盆偏移及静态非零项都成立；手持 ghost 未被误加盆偏移。

### 2.2 REVIEW13-VIS-02（快照 tick 序标志回退）与 snapshot flag / 旧 golden：PASS（已关闭）

- 代码事实（HEAD）：`LevelRuntime.cs:128-137` 构造器把复用的 bridge 的 `PreserveLegacyInsertionTickOrder` 重置为 `!_plantsFirstTickOrder`（fresh 默认 true → bridge legacy=false）；`LevelRuntime.Midlevel.cs:193-198` 在全部 early guard 之后按快照字段赋值前保存 previous flags，`:410-419` 在错误分支的 finally 内恢复 `_plantsFirstTickOrder`/bridge flag。全树 grep：该 flag 的产品赋值仅这三处（无 SaveGoldenProbe 旁路）。
- **golden 30/0 fresh**：`save-golden.log` 30 条 PASS / 0 FAIL，`SaveGoldenProbe` 无 flag setter；R73 之前的 30 个 fixture 均不含新字段（§1）。
- **旧 golden 真实生产入口**（独立探针 C0–C3，双窗相同）：`1-1-reward-landed-r85` 通过 `UserProfileStore.SaveMidlevelResume` 写入隔离 profile 的 pending-resume 槽，再实例化真实 `LevelScene` → `_Ready` → `PrepareResumeAtStartup` → `TryRestorePendingResume` → 生产 `ReplayMidlevelSnapshot`。实测 `prompt=True paused=True tick=7163/7163 battle=6125/6125 sun=150/150 plants=2/2 rtFlag=False bridgeLegacy=True`；`ContinueFromResumePrompt` + 2 次真实 `Step()` → tick7165，`SaveCurrentLevelResume` 成功，槽 payload parse 后 `TargetTick=7165`、`PlantsFirstTickOrder=false` 且 **JSON 不含该字段**、runtime 仍 false、bridge 仍 legacy；用该 recapture 再走真实 `LevelScene` 再次恢复成功（tick7165，仍 false/legacy）。
- **R75 late-fail fallback 关闭（两类失败）**：
  - R49 自身 `:1366`（Sun+1 late summary mismatch）：`fbPhase=Intro fbTick=0 fbPrompt=False fbRtBool=True fbBridgeLegacy=False fbResumeNull=True`，之后真实 battle 中旧 Bungee handle251 先、Cabbage handle252 cd10→**9** 再被抓；新 capture `PlantsFirstTickOrder=true` + JSON true。双窗同。
  - 本席新角度 D0–D3：对旧 `1-1-card-actions-r14`（缺字段）把最后一个 `plant` action `A=999`（Validate 不 range-check），走真实 `LevelScene` profile 槽 → 回放在 action tick（1154）被拒 → fail-closed `RebuildActorsAndRuntime`。实测 `prompt=False slotCleared=True Phase=Intro Tick=0`；fallback runtime `PlantsFirstTickOrder=true` 且 bridge legacy=**false**；继续自然到 Battle（tick=1038）后 `TryCaptureMidlevelSnapshot` 成功、snap flag=true、JSON 含 `"PlantsFirstTickOrder":true`、bridge 仍 false。证明修复覆盖「Action 拒绝」而非仅 `Sun+1` summary 一类（双窗相同，`p800c`/`p1280c` D0–D3）。
- 结论：R49 的 `VIS03`、C1–C3 与 D0–D3 相互独立、同 HEAD；旧/新/legacy/失败回退/重捕获链一致。**不计新 FAIL。**

### 2.3 REVIEW13-VIS-03（宽屏到账）＋ R76 Sun view 位置修复：PASS（已关闭）

- 代码：`SunCoin.cs:25-29` 原版常量 45/30；`LevelScene.Widescreen.cs:127-132` `SyncHudCollectTargets` 两窗恒写 `SunCollectTarget=(45,30)`、`CoinCollectTarget=(39,558)`；仅 `LevelScene.cs:3182-3245` `SyncSunViews` / `:3255-3317` `SyncCoinViews` 在 collected+wide 时按各自首帧距离比例给视图父节点补 `-WsOffsetX*progress` 的呈现偏移，不写 runtime token。R76 仅删除 `SyncSunViews` else 分支的 `view.Position = Vector2.Zero`（`git diff 9f18e80..HEAD -- src/Level/LevelScene.cs` 仅此 5 行）。
- R49 双窗 `VIS03`（`:1380`）：`sunTarget=(45.0,30.0) coinTarget=(39.0,558.0) rootX=0.0/133.0 firstSkySun=(411.0,60.0) value=25 spawnWait=590 collectBattleTick=591 collectTick=1679 arrivalBattleTick=671 arrivalTick=1759 latencyBattleTicks=80 latencySteps=80 expectedFlightTicks=79 sunBefore=50 sunAfter=75 collectedCount=1`。800 与 1280 的 runtime 到账（battle tick 671、sun 75、collected 1）完全一致；battle digest 同 `9C054AD5209480E2` len1068。
- **独立探针（R76 回归 + 宽屏呈现只改视图）**：`rt.SpawnSun(25,400,200)` 后 `view.Position=(400,200)`，800 `view.Global=(400,200)`，wide `view.Global=(533,200)`（root=(133,0)），证明 R75 的 `Position=0` 回归已消失（否则会是 (0,0)）。`CollectSunAt` + 2 次 `rt.Step` 后：800 `token=(366.995,184.195) viewPos=(366.995,184.195) extraShiftX=0`；wide `token=(366.995,184.195) viewPos=(360.662,184.195) extraShiftX=6.333`（仅 X 的呈现父位移，Y 与 token 同；属于 [0,133]）；`runtime.SunCollectTarget` 仍 (45,30)。两窗 `pass=19 fail=0`。
- **R76 旧宽屏探针断言更新后复跑**：`R105LimbCoordsProbe --case=all` 800×600 与 1280×720 `-Wide` 均 **51 checks / 0 failures**；关键行：800 `target=(45,30) root=(0,0) wide=False`、`viewGlobalX=400 rootX+sunX=400`；wide `target=(45,30) root=(133,0) wide=True`、`viewGlobalX=533 rootX+sunX=533`，Coin target 同对 (39,558)。R76 的断言改写未被用来掩盖失败（旧断言所抓的 `view.Position=0` 回归已由上面的独立探针直接验证）。

### 2.4 R76 改动范围核对

- `git diff 9f18e80..HEAD --stat`：8 files / 86 insertions / 18 deletions，仅 `docs/W5_M1_R75.md`(errata)+`docs/W5_M1_R76.md`、5 个 `src/Dev/R*` 旧探针断言、`src/Level/LevelScene.cs`（仅删除 else 分支 `view.Position=Vector2.Zero`）。无产品逻辑/数据改动超出 R75 已审范围。
- `git diff f20f53b..HEAD --stat`（R73→HEAD）：产品为 `src/Actors/SunCoin.cs`、`src/Core/FlowerPotRules.cs`、`src/Level/LevelRuntime.cs`、`src/Level/LevelRuntime.Midlevel.cs`、`src/Level/LevelScene.Widescreen.cs`、`src/Level/LevelScene.cs` + R49 probe/tests；`src/Data` 为空。

## 3. 5-1 数据 / 能力 / 预览（fresh）

- 独立 parse（PowerShell，`parse-levels.ps1`→`parse-levels.out`）：50 文件；schema **2×8 / 3×42**；cap **true×41 / false×1 / missing×8**。5-1：schema3、index41、area5、cap=true、terrain roof、rows5、playable 0..4、mode chooser、pool33、required6、allowed `ZOMBIE,CONEHEAD_ZOMBIE,BUNGEE_ZOMBIE`、next `5-2`、reward `[FLOWER_POT]`、waves10、flag9、first1800、replay1800、music `grazetheroof`。池含 CABBAGE_PULT、不含 FLOWER_POT。
- 5-1 intro：`durationTicks=8380`、house PLAYERS_ROOF、types `[Z_01,Z_02,Z_21]`、capacity10；presentation seedBankSlots6、background5 offsetX −220；background offsetX −220；dave startKey1201；lawn mowerEntryTicks550；readySetPlant enabled duration1830。哈希/字段与本轮前一致。
- 波次独立重算（`wave-check.ps1`→`wave-check.out`）：10 波 base 1,1,1,2,2,2,3,3,3,4；flagWaves=9；`MISMATCH count=0`；start=1800 replay=1800；w5/w9 intro+forced BUNGEE 与 JSON 一致。
- 作者 R49 双窗 fresh 验证了真实 chooser pool33/required6、9 个街景预览（含 Bungee）、25 个预置盆、选 Cabbage/Chomper 真实种植、bare-roof 提示、奖励链等 109 条；本席独立探针另以 6 个不同真实 chooser 卡（CHOMPER/PLANTERN/SCAREDY_SHROOM/CABBAGE_PULT/PUMPKIN/PEASHOOTER）真实选卡、真实种下并铲除，ghost 坐标 6/6 与真实 ActorSprite 一致（§2.1），25 盆保持不变。

## 4. 旧回归 fresh（本会话自己跑，800×600，隔离 profile）

| tag | 探针 | 实测摘要 | META |
| --- | --- | --- | --- |
| `w5rev14data_r175_800` | R175EndToEndProbe | 37 pass / 0 fail | exit0 |
| `w5rev14data_previewrng45` | PreviewRngR45Probe | `PREVIEWRNG45 DONE checks=80 failures=0` | exit0 |
| `w5rev14data_r129pool` | R129PoolPreviewProbe | 405 pass / 0 fail | exit0 |
| `w5rev14data_r119hint` | R119PreviewHintProbe（zh-CN） | 61 pass / 0 fail locale=zh-Hans | exit0 |
| `w5rev14data_r159_410` | R159World4Level410Probe | 61 pass / 0 fail | exit0 |
| `w5rev14data_r131` | R131HitFxLayerProbe | 103 pass / 0 fail | exit0 |
| `w5rev14data_r134` | R134ProjectileRowLayerProbe | 101 pass / 0 fail | exit0 |
| `w5rev14data_r139` | R139HealthOverlayProbe | 160 pass / 0 fail | exit0 |
| `w5rev14data_r92` | R92GraveCoinProbe | checks=19 pass=19 fail=0 | exit0 |
| `w5rev14data_r120zh` | R120ProgressZProbe（zh-CN） | 50 pass / 0 fail locale=zh-Hans | exit0 |
| `wideprobe\runs\w5rev14data_r105_800` | R105LimbCoordsProbe `--case=all` | 51 pass / 0 fail | exit0，wide=0 |
| `wideprobe\runs\w5rev14data_r105_1280` | R105LimbCoordsProbe `--case=all` | 51 pass / 0 fail | exit0，wide=1 |
| `w5rev14data_r109wave`（附加） | R109WaveStaggerProbe | `R109WAVE SUMMARY mode=timing checks=35 failures=0` | exit0 |
| `w5rev14data_r69dave`（附加） | R69DaveResumeProbe | `R69 SUMMARY checks=207 pass=207 fail=0` | exit0 |

10 条数据席常规旧回归 + R109（synthetic 旧 `WaveSpawnStaggerTicks=0` 快照/Plegacy 序）+ R69（no-Dave 旧 payload）+ R105 双窗全过。所有日志 `D:\all\项目\DSH工作区\runs\w5rev14data_*\run.log`（R105 在 `work\w5-review14-data\wideprobe\runs\`），逐日志扫描 `FAIL`/`fail=[1-9]` 命中 0。

## 5. 本轮新方法 / 对抗角度

1. **不只是在 R49 点名的 2 个 seed 上复核 ghost**：独立探针用 6 张真实 chooser 卡，覆盖源 `PlantFlowerPotHeightOffset` 的三种取值（−10 Chomper/Plantern、0 Scaredy-shroom、−5 默认），并特别取 `static≠0` 的 Scaredy(−14)/Pumpkin(+15)，逐个与真实种下的 ActorSprite GlobalY 及「铲后盆还在」比对；同时验证 held cursor 仍用 board=null 静态偏移（未把盆偏移误加到手持 ghost）。
2. **用另一类 late-fail**（记录在案的 plant action A=999 在 tick1154 被拒）而非 R49 的 `Sun+1` summary mismatch，验证 R75 的构造器 reset + finally rollback + fallback 新 capture；旧 `1-1-card-actions-r14` 走真实 `LevelScene` profile 槽。
3. **直接读 `_sunViews` 节点**验证 R76 的未收集 sun 位置（不依靠截图），并量测 collected 后 wide 的父节点 X 偏移（6.333）与 800 的 0 偏移，同时确认 runtime token 与 target 不变；避免只重新运行改过断言的 R105。
4. **旧 golden 逐字节/字段扫描**：30 个 payload 原始字符串无 `PlantsFirstTickOrder`（0 命中），与 golden30/0 及 Core 1934 交叉。旧 golden `1-1-reward-landed-r85` 走真实 pending-resume 链重新走 7163→7165 并二次恢复。
5. **重跑 R105 双窗 `--case=all`**（R76 刚改过断言），确认新断言未放宽且是 PASS；R76 的 diff 中产品只删了 `view.Position=Vector2.Zero`，其行为由方法 3 独立捕获。

## 6. 诚实边界 / 非阻断观察

- 本轮只裁 5-1 的数据/交互/预览与 R75/R76 改动；没有重跑 5-2..5-9、5-10 Boss、5-5 Bungee Blitz 的完整关卡；未做完整自然 10 波通关/奖励结算的整段自动通关。seed 只用 20261213、en（R119/R120 为 zh-CN），无 HD/全屏。
- R76 提到但本席**没有**复跑的旧宽屏探针：R102/R108/R113/R114 的其它 case、R107 等；本席只 fresh 跑了 R105 双窗 `--case=all` 与 R49/R76 独立探针。R76 对其余 case 的 autor 结果不作为本席 fresh PASS。
- 宽屏 collected sun/coin 的父节点位移是 R75 自述的**呈现近似**（按 runtime token 到原始目标的剩余距离比例，非独立原版公式）；它不进入 runtime token/credit/判定（本席已证 target/latency/token 不变）。其像素观感属 VISUAL 席/lead 裁决，本席未计 FAIL。
- 本席独立探针的最初两版自身的 `_demoPointer` 行坐标与首帧采集时机写错导致假 FAIL，已修正并保留最终 19/0 两窗日志；该探针仅在仓库外 `work\w5-review14-data\scratchproj`，不进入被审仓库。
- 未对音频/音乐/粒子等非数据面作新判断；未把前 13 轮未执行的项冒名 PASS。

## 7. 证据索引

- 仓库内唯一新增：`docs\INDEPENDENT_W5_M1_REVIEW14_DATA_R141.md`（本文件）。
- 基线：`work\w5-review14-data\{build.log,core.log,validate-data.log,coordinate-gate.log,levelid-gate.log,capability-check.log,selftest-1-1.log,save-golden.log,parse-levels.out,wave-check.out,start-git.txt}`。
- R49：`D:\all\项目\DSH工作区\runs\w5rev14data_r49_800\run.log`、`...\runs\w5rev14data_r49_1280\run.log`（均 109/0；:257 DIGEST、:264/:270 ghost、:536 VALUES、:1366 VIS02、:1380-1381 VIS03、:1382 SUMMARY）。
- 独立探针：`work\w5-review14-data\scratchproj\src\Dev\W5Review14DataProbe.cs/.tscn`（scratch 的 src 为 HEAD 逐文件镜像；scratch 唯一新增探针；主仓未改）；构建 `scratch-build.log`；runner `run-scratch.ps1`；日志 `work\runs\w5rev14data_p800c\run.log`、`work\runs\w5rev14data_p1280c\run.log`（均 `R14D SUMMARY ... pass=19 fail=0`；A ghost 6 seeds、B sun view、C old golden、D action-reject fallback）。
- 旧回归：`runs\w5rev14data_{r175_800,previewrng45,r129pool,r119hint,r159_410,r131,r134,r139,r92,r120zh,r109wave,r69dave}\run.log`；汇总 `work\w5-review14-data\run-oldreg.out`；R105：`work\w5-review14-data\wideprobe\runs\w5rev14data_r105_{800,1280}.log`（各 51/0）。
- 源行（HEAD baffada）：`src\Core\FlowerPotRules.cs:215-219`；`src\Level\LevelScene.cs:2342-2350,2452-2454,3182-3245,3255-3317`；`src\Level\LevelScene.Widescreen.cs:127-132`；`src\Actors\SunCoin.cs:25-29`；`src\Level\LevelRuntime.cs:128-137`；`src\Level\LevelRuntime.Midlevel.cs:193-198,410-420`；原版 `PvZ\Lawn\Plant.cpp:3486-3580`、`Board.cpp` `GetFlowerPotAt`（在 Board.cpp 中）；`src\Actors\ActorDefinitions.cs:327`。
- 工作树：`git status --short` 在本席写此文件前只有同期 REVIEW14 VISUAL 未跟踪报告；本席唯一新增为本文件，未改 production/test、未 commit。HEAD=`baffadaddd21484d4e106bf698d810baf4c6a8d5`。

**最终判定（数据 / 交互 / 预览席，第十四轮）：PASS — 0 个新 FAIL；第十三轮三条 FAIL 的数据/交互/预览相关修复经 R49 双窗与独立探针复核成立；旧 golden 30/0、5-1 数据、旧回归均通过。**
