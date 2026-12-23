# STREET_DUCKY_R141 — StageHasPool 的额外 DUCKY_TUBE 街道预览（r144 收尾）

> 任务：`w4-street-ducky`（Timeline tree-cfd2d76d909797a1）。证据卡：`work/w4-research/cards/STREET_DUCKY.md`。
> 源码基准：[S] PvZ-Portable **d8be0dc0223d95e0758337a4bf2f091cc1441bfd**（checkout 实盘 `D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable`，docs 旧别名 `work/pvz_research/_src/PvZ-Portable`）。

## 1. 结论

- 原版 `CutScene::PlaceStreetZombies` 在 **`StageHasPool()`（Pool 或 Fog）** 时，在候选总数统计完成之后执行 `aZombieTypeCount[ZOMBIE_DUCKY_TUBE] = 1`（CutScene.cpp 555-558）。小僵尸循环 579-591 按 ZombieType 升序执行 `clamp(1 * capacity / aTotalZombieCount, 1, 1) = 1`，**必放 1 只**。`aTotalZombieCount` 不含它，因此它**不改变其它类型数量、波次候选总数与 c**(`CandidateCount` 对当前 pool/fog 波表是 0)。
- `ZOMBIE_DUCKY_TUBE` 是**完整的 ZombieType 10**（`Z_11`），不是“普通 Z_01 再叠一个鸭圈实体”。它和普通僵尸共用 `REANIM_ZOMBIE`（`Zombie` reanim），`Zombie.cpp` 257-259 走与 NORMAL 相同的 `LoadPlainZombieReanim()`；该函数 1028 的条件包含 `|| mZombieType == ZOMBIE_DUCKY_TUBE`，所以**预览/cutscene（mFromWave=-2）也显示 `Zombie_duckytube` / whitewater 前缀**。`mZombieRect = Rect(36,0,42,115)`（Zombie.cpp 204 通用初始化；类型分支不覆盖），`LoadPlainZombieReanim` 1016 把 `mZombieAttackRect` 设为 `Rect(20,0,50,115)`。
- 本轮还补了 [S] 219-237 读出的既有遗漏：`StageHasPool()` 时 **所有类型** 的街道格都禁 `x==0`（不只 Pole/Bobsled）。`StreetPreviewRules.CanUseGridCell` 已改，R129 那条错误期望已按原版改为 `column != 0 && !forbidden`。DUCKY/普通小类型的 pool/fog 合法格 = x∈1..4, y∈0..4 去掉 (4,0) = **19 格**。

## 2. 原版证据（行号）

| 文件 | 行号 | 行为 |
| --- | ---: | --- |
| `src/Lawn/CutScene.cpp` | 496-592 | `PlaceStreetZombies` 全体：505-542 数候选（跳过 FLAG/YETI/Bobsled 条件）；535-536 才 `++aTotalZombieCount`；**555-558 StageHasPool→DUCKY count=1（在 total 后）**；560-569 capacity 10/15/18；571-578 大 pass；579-591 小 pass 按 TypeIndex 升序 `clamp(num*cap/total,1,num)` |
| `src/Lawn/CutScene.cpp` | 130-197 | `PlaceAZombie`：`AddZombieInRow(type, gridY, -2)` (139)；`x=gridX*56+830`、`y=gridY*90+70`、奇列 +30 (141-146)；普通分支 **先 Y 后 X Rand(15)**（176-180）。DUCKY 无专属坐标。133-137 的 WAR_AND_PEAS_2 特殊分支不属于冒险街景 |
| `src/Lawn/CutScene.cpp` | 199-264 | `CanZombieGoInGridSpot`：(4,0) false 219-225；**gridX!=4 时 `gridX==0 && StageHasPool()` → 所有类型 false 233-236**；Zamboni 228-231；2x2/Zamboni/Bobsled/PoleVaulter 的 x=0/1 限制 248-261。故 DUCKY 是普通 19 格池网格 |
| `src/Lawn/CutScene.cpp` | 266-303, 305-328 | `FindPlaceForStreetZombies` 扫 x 外层 y 内层，每合法格 weight=1；`PvzpPickFromWeightedGridArray`；`FindAndPlaceZombie` 标占用→`PlaceAZombie` |
| `src/PvzpLib/PvzpCommon.cpp` | 153-178 | `PvzpPickFromWeightedGridArray`：`Sexy::Rand(aTotalWeight)` 等权扣除 → 每次 **一次 Rand(合法格数)** |
| `src/ConstEnums.h` | 1341-1357 | `ZOMBIE_INVALID=-1`,`ZOMBIE_NORMAL=0`,…`ZOMBIE_DUCKY_TUBE=10`,`ZOMBIE_SNORKEL=11`,`ZOMBIE_ZAMBONI=12`… |
| `src/Lawn/Zombie.cpp` | 83-117（94） | `gZombieDefs[10]`：`mReanimationType=REANIM_ZOMBIE`, `mZombieValue=1`, `mStartingLevel=21`, `mFirstAllowedWave=5`, `mPickWeight=0`, `mZombieName=DUCKY_TUBE_ZOMBIE` |
| `src/Lawn/Zombie.cpp` | 142-206, 241, 251-259 | 通用初始化 `mBodyHealth=270`；`mZombieRect=Rect(36,0,42,115)`(204)、初始 `mZombieAttackRect=Rect(50,0,20,115)`(205)；switch 里 DUCKY 与 NORMAL 一样只 `LoadPlainZombieReanim()`（253-259） |
| `src/Lawn/Zombie.cpp` | 932-971, 1014-1037, 10690-10697 | `SetupReanimLayers` 默认隐藏 `Zombie_duckytube` 等；967-970 DUCKY 类型 `AssignRenderGroupToPrefix("Zombie_duckytube", NORMAL)`。`LoadPlainZombieReanim` 1016 设攻击 rect `Rect(20,0,50,115)`；**1028 条件第二臂 `mZombieType==ZOMBIE_DUCKY_TUBE`** → `ReanimShowPrefix("zombie_duckytube")`(1030)、`ReanimIgnoreClipRect` ducky/outerarm_hand/innerarm3 (1031-1033)、`SetupWaterTrack` whitewater/whitewater2 (1034-1035, 10690-10697) |
| `src/Lawn/Zombie.cpp` | 9372-9560 | `DrawShadow` 无 DUCKY 分支；有 body reanim → 9506-9515 `aShadowOffsetX+=23`；9559 正常 `IMAGE_PLANTSHADOW`，Y+92；夜间 plantshadow2 → actor-local `(+8,+100)`（visualRootOffset 15,-8） |
| `src/Lawn/Board.cpp` | 8734-8737 | `StageHasPool() = BACKGROUND_3_POOL || BACKGROUND_4_FOG`；1054-1062 两种背景 rows 2/3 都是 `PLANTROW_POOL` |

`[O]`：本轮没有新增原版 exe 反编译；`docs/WORLD4_EVIDENCE_RESOLUTION.md` §I 已记 `StageHasPool→DUCKY` 只有 [S]、在 1.0.0.1051 exe 中 UNVERIFIED。源文件 SHA256 见证据卡 §1.1。

## 3. 实现

### 3.1 通用 poolStage 门

- `src/Level/LevelRuntime.cs` 构造：`var poolStage = BoardGeometry.HasPool(Plan.Terrain);`（原来是 `Definition.Terrain.Kind == "pool"`，fog 漏）。
- `src/Level/LevelRuntime.Advance.cs` `SpawnPreviewActors`：同一行 `BoardGeometry.HasPool(Plan.Terrain)`；两处共用 `BoardGeometry.HasPool`（`Pool or Fog`），无 level-id 分支。
- 全仓库生产 `StreetPreviewInterpreter.Interpret` 调用只有上述 LevelRuntime 构造（传 `poolStage`）；dev `PreviewRngR45Probe` 只跑 1-1..1-10（非池）不需要改。

### 3.2 Interpreter 的强制 DUCKY entry（不改 candidate 计数）

- `src/Data/StreetPreviewRules.cs`：`LegacyZombieDuckyTube=10`、`IsStageHasPoolForcedPreview(typeIndex)`。
- `src/Data/StreetPreviewInterpreter.cs`：
  - 多类型 path：poolStage 且 `resolvedTypes` 没有 TypeIndex 10 时，把 `data.GetZombie(10)` 加入 **entryTypes** 并排序；不加入 `composedCandidates`、不改 `countsByType`/`totalCandidates`。遍历时 poolStage 下的 10 → `entryCount=1`（`CandidateCount` 仍 `countsByType[10]`，当前数据为 0；`DerivedCount=1`）。`Entries = largeEntries.Concat(smallEntries)`，`ActorIds` 由 entries 按顺序展开 → DUCKY 首次出现位于其 TypeIndex 10 的位置（如 3-3 在 Z_12 前，4-1 在 Z_16 前）。
  - 单类型 path（`street.Type` 无 `types`）：同样在 poolStage 加 DUCKY entry（按 large→TypeIndex 排序）并保留 primary `ActorId/TypeIndex`；若 primary 就是 DUCKY，poolStage 强制 Count=1（无候选也 1）。
  - **例外/未改**：`street.Count` 显式 override 分支仍是原 port 数据 override，未叠加 DUCKY（当前 3-1..3-10、4-1 都没有该字段）；`street.Types` 类型本身若含 Z_11 也照常按强制 1 处理。
- 输出：`Count`、`DerivedCount`、`Entries`、`ActorIds` 都含 DUCKY；`CandidateTypeIndices`、`CandidateCounts`、`TotalCandidateCount` 与旧值完全一致；`CandidateCount = entries.Sum(e.CandidateCount)` 仍等于 total（对当前 pool/fog 全部街景）。

### 3.3 Z_11 的预览视觉（不假装已实现）

- `src/Data/GameData/actors.json` Z_11：新增 `shadow`（同 Z_01：plantshadow/plantshadow2，actor-local 8,100）、`idle`（anim_idle/anim_idle2，12..18 / 12..24，startTimeMax .99 —— 离场 LoadReanim 的 RNG 同序）、`reanim`（Body=`Zombie`，同 Z_01 的 hiddenTracks、`poolWaterAppearance`：**`alwaysActive: true`**、show prefixes ducky+whitewater、ignoreColor/Additive/Clip 列表；**不含 landDeathKeep**、无 poolRiseAppearance）。**`status` 仍 `dataOnly`**，没加 `canGoInPool`、没加战斗组件/walk/death；`ActorCatalog` 的 data-only+visual warning 是预期的，不升 capability。
- `src/Actors/ActorDefinitions.cs`：`PoolWaterAppearanceDefinition.AlwaysActive`（默认 false）。
- `src/Presentation/Actors/PlantZombieActors.cs` `ApplyPoolWaterAppearance`：AlwaysActive 时跳过 `State.IsPreview || !Host.IsWaterRow` 的提前 return → Z_11 预览显鸭圈/白水；普通 Z_01..Z_04 仍按 r120 row/preview gate（单测断言只有 Z_11 AlwaysActive）。
- `src/Presentation/Actors/Actor.cs` `Bind`：新增 `WithoutTypeAlwaysShownPrefixes`，把 AlwaysActive 的 `ShowTrackPrefixes` 从 street `hideTracks` 的 locked 过滤列表里去掉，其余 hide（mustache/tongue/screendoor/flag）仍 locked。对应原版类型 `ReanimShowPrefix` 在默认隐藏之后生效。
- 视觉/位置：与其它 street preview 同 `StreetZombieBasePosition + ApplyStreetZombieJitter`（base 830+col*56,70+row*90+odd30；Y 后 X Rand(15)）；DUCKY 不在特殊偏移表（Zamboni 才 -52/-10 且不抽 jitter）。

### 3.4 修正：StageHasPool 全类型禁 col0

- `src/Data/StreetPreviewRules.cs` `CanUseGridCell`：`if (!poolStage) return true;` 之后加 `if (column == 0) return false;`（CutScene.cpp 233-236）；Bobsled/PoleVaulter 的 pool 合法列随之只剩 2..4（减法项变为 `column != 1`）。
- `tests/.../PoolStreetPreviewR129Tests.cs` 旧错误断言（generic pool 允许 col0）改为 `column != 0 && !forbidden`，并加 DUCKY/type2 同样断言（未删除）。`StreetDuckyR141Tests` 的 DUCKY cell/jitter 测试改为按 19 格真实池格列表做精确 `Rand` oracle 校验。

## 4. 旧测试更新与新测试

| 文件 | 改动（均为证据驱动的期望更新，不是删断言） |
| --- | --- |
| `tests/.../PoolStreetPreviewR129Tests.cs` | 3-1..3-10 快照 count +1、mix 按 TypeIndex 10 插 `Z_11x1`（candidate 总数 19/63/58/114/160/51/93/59/100/199 不变）；`expectedOrder` 把 Z_11 按原 TypeIndex 插在小 pass 中（Zamboni 仍首）；逐 entry 公式循环排除 StageHasPool forced 并单独断言 Count=1/DerivedCount=1/CandidateCount=0/候选 counts 0；`AllFourteen...` 改名 + Z_11 视觉 not-null 但 `Status=DataOnly/AlwaysActive/Idle/Shadow`，plan.ActorIds 除 Z_11 外仍全 Implemented；`PoolCellRules...` 按 [S] 修正 col0 期望 |
| `tests/.../ZombieVisualRootR42Tests.cs` | 影子数 14→15；generic shadow 列表加 Z_11（同样 (+8,+100)→ world mPos+(23,92)） |
| `tests/.../NightShadowR56Tests.cs` | shadow 数 35→36（Z_11 新 shadow 有 day/night cel） |
| `tests/.../PoolRiseSeaweedR123Tests.cs` | Z_11 断言从 `Reanim is null` 改为 `PoolRiseAppearance is null` + `Status=DataOnly` |
| `src/Dev/R120DuckyTubeProbe.cs` | 旧 “Z_11 remains dataOnly with no reanim” 断言改成新 truth（DataOnly + Zombie reanim + AlwaysActive + idle + shadow）；探针本轮未跑真窗 |
| **新增** `tests/.../StreetDuckyR141Tests.cs` | 16 例：3-1..3-10 + 4-1 的 forced entry（Count1/Candidate0/Derived1/候选 total 与 type list 不变/小 pass 按 TypeIndex 排序/在正确前后位置）；4-1 fog 精确快照（raw 9→fog 10，`Z_01x6,Z_02x2,Z_11x1,Z_16x1`，TypeIndex [0,2,10,15]，候选总数 19、candidate 列表和 counts 与 raw 相同）；全 30 个 embedded street preview 回归（仅 HasPool 关有 Z_11）；DUCKY 小类型 19 格 + 精确一次 Rand + 通用 jitter 同序；single-type path 也加 DUCKY 且只含 DUCKY 类型时强制 1；Z_11 视觉合同（status DataOnly、只有它是 AlwaysActive、无 LandDeathKeep/PoolRise、shadow/idle/reanim 完整） |

## 5. 本轮运行结果（日志）

| 命令 | 结果 | 日志 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.csproj --nologo` | **exit 0，0 warning / 0 error** | `work/w4-research/ducky-build-after-move.log` |
| `dotnet test tests/PVZGodotZP.Core.Tests/PVZGodotZP.Core.Tests.csproj --nologo` | **1677 passed / 0 failed**（1661→+16 新） | `work/w4-research/ducky-core-after.log` |
| `Godot … --headless --path . -- --validate-data` | **exit 0，LEVELS OK levels=50 plants=49 zombies=33 … crossIssues=0** | `work/w4-research/ducky-validate-data.log` |
| R143World4Level41Probe（headless 试跑） | **部分**：8 个 R143 PASS（4-1 Intro/v3 fog/6行/选卡/到 Ready→Battle 12280/DAVE801/fog 初值/水行）；日志确认真实 runtime 生成 `Z_11 handle=9 x=999.0 y=281.0 row=-2 preview=True`，`street preview actors=10 types=[Z_01x6(c=12),Z_02x2(c=5),Z_11x1(c=0),Z_16x1(c=2)]`。随后在 `Shot()` await `RenderingServer.FramePostDraw`（headless 不发）→ 120s 超时，**无 SUMMARY/截图** | `work/w4-research/ducky-r143-41.log` |

注：在写 `dotnet build` 前，临时 console 探针 `ducky-probe` 曾在 repo 的 `work/w4-research/` 下（主 csproj glob 到其 Program.cs/obj 导致 CS0579），已被 lead 移到 repo 外 `D:\all\项目\DSH工作区\work\w4-research\ducky-probe`；repo 内该目录已不存在，我未再在 repo 内运行/重建它。之后的 build 0 error 是移除后的结果。

## 6. 未证 / 未解（如实）

1. **真窗/完整 4-1 runtime 未验证**：headless R143 已 8 PASS 并证明真实 runtime 生成 Z_11（handle=9、preview、row=-2、x=999,y=281，排在 Z_16 之前），但 `Shot()` await `FramePostDraw` 在 headless 不发导致 120s 超时停止；未得到 4:3/16:9 截图，也没有“实际 Sprite 里 ducky track 可见”的运行时断言；`AlwaysActive` 绑定路径只有静态数据测试+代码审阅。请 lead 整合后跑 R143/R120 或新真窗检查。
2. **`[O]` 未证**：1.0.0.1051 exe 的 `StageHasPool→DUCKY count=1` 仍为 [S]-only（WORLD4_EVIDENCE_RESOLUTION §I 已记 UNVERIFIED）。
3. **4-2..4-10 的 streetZombies 数据尚未迁移**（当前只有 4-1 fog 有）；本实现是通用的，等数据落地自动生效。
4. **显式 `streetZombies.count` override 路径**（现有 pool/fog 关未使用）没有叠加 DUCKY；若以后 pool/fog 用显式 count，需要再决定（当前保留 port override 语义）。
5. **WAR_AND_PEAS_2 特殊分支**、DUCKY 的战斗 walk/attack/death/水死行为未实现（保持 `dataOnly`，明确不在本任务范围）。
6. **静态门禁 / 全量旧 R-probe / golden** 未跑；lead 统一跑。
7. 复用 idle 的动画帧/速率未真窗逐帧验证；仅按 [S] 同族数据与既有加载路径。

## 7. 证据卡

`work/w4-research/cards/STREET_DUCKY.md`（含 SHA256、逐条冷门特性核对、实现映射、验证/未证项、三遍验证待办）。
