# W5-M1 第一轮独立验证 — 完整性 / 数据 / 交互 / 预览（R141）

> 验证员：`w5-review1-data`（fresh，只读）。`tree=tree-e9fc03cd373e4dd5`，`task=w5-review1`。
> 项目：`D:\all\项目\PVZGodotZP`，`HEAD=6c47186482ce480fc74dd1e3a10d6a43a3d6e438`（6c47186，R50 修正提交）。开工/收尾 `git status --short` 均无 tracked 改动；本轮只新增本文件，未改 production/test、未 commit。
> 原版证据：`work/pvz_research/_src/PvZ-Portable/src`（下称 PvZ）与 `work/pvz_research/asset-pipeline/en/properties/LawnStrings.txt`。

## 0. 结论（给 lead）

**FAIL — 本轮不能判通过。** 5-1 的数据骨架、唯一路由、波次预算、奖励/解锁主链与门禁均实测通过；但发现 **3 个新的 W5-M1 缺陷**，其中两个在 5-1 的街景预览（用户可见的 intro/chooser），一个是首次 5-1 的屋顶种植失败提示。缺陷均在实现里（数据本身 5-1 的 types/capacity/base 值正确），修复后需重跑三席独立验证。

| 编号 | 严重度 | 缺陷 | 关键证据 |
| --- | --- | --- | --- |
| **W5-DATA-F1** | 高 | 5-1 街景预览未实现屋顶放置规则：允许了屋顶禁用格 (0,0)、缺少屋顶坐标修正；Bungee 预览被当普通僵尸抽样占格，而不是原版固定位置 | fresh 5-1 probe 日志 actor#1 `(0,0)@837,76`；actor#9 Z_21 `(3,2)@999,284`；PvZ `CutScene.cpp:153-157,239-242,268-273,183-189` |
| **W5-DATA-F2** | 高 | 预览 Bungee 未走 CUTSCENE 分支：预览早返回使其播 `anim_idle` 而非 `anim_drop` loop，Altitude 恒 40；原版是 `anim_drop` loop + 40→0 sine 俯冲循环 | `BungeeComponent.cs:71-79,175-179`；`PlantZombieActors.cs:2086-2092` 早于 `2149-2150`；PvZ `Zombie.cpp:322-326,1389-1395,4347-4350` |
| **W5-DATA-F3** | 中 | 首次 5-1 在裸屋顶种普通植物时缺失原版 `ADVICE_PLANT_NEED_POT1`（"You can only plant in flower pots"）；Spikeweed 的 `NEEDS_GROUND` 提示同样缺失 | PvZ `Board.cpp:3720-3729,3761-3764`；`LevelRuntime.Battle.cs:415-454,532`；`LevelLocalization.cs` 无 NEED_POT key |

## 1. 本轮实跑（新标签/新隔离 profile）

| 检查 | 结果 | 证据（`D:\all\项目\DSH工作区\`） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln --nologo` | exit 0，0 warnings / 0 errors | 本会话命令输出 |
| Core 全量 `--no-build` | **1925 passed / 0 failed** | `work/w5-review1-data/core.log` |
| Godot headless `--validate-data`（隔离 APPDATA） | exit 0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=9 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `work/w5-review1-data/validate-data.log` |
| `CoordinateGate.ps1` / `LevelIdGate.ps1` | PASS / PASS（202 / 183 files） | `work/w5-review1-data/coordinate-gate.log`、`levelid-gate.log` |
| `CapabilityReport --check` | exit 0，report is current | `work/w5-review1-data/capability-check.log` |
| 1-1 LevelScene `--selftest --mute` | **239 passes / 0 failures** | `work/w5-review1-data/selftest-1-1.log` |
| `run-save-golden.ps1` | **pass=30 fail=0** | `work/w5-review1-data/save-golden.log` |
| **R49W5M1Probe 800×600**（新 tag `w5m1data_r49_800`） | **47 pass / 0 fail**；digest `9C054AD5209480E2` | `runs/w5m1data_r49_800/run.log` |
| **R49W5M1Probe 1280×720 `--wide=1`**（新 tag `w5m1data_r49_1280`） | **47 pass / 0 fail**；digest 同上 | `runs/w5m1data_r49_1280/run.log` |
| **R175EndToEndProbe 800×600**（新 tag `w5m1data_r175_800`） | **37 pass / 0 fail**；真实 NEXT LEVEL→5-1 LevelScene/Intro | `runs/w5m1data_r175_800/run.log` |

复现 runner 示例：`pwsh work\r142-chooser-rerun.ps1 -Tag w5m1data_r49_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 300 -NoBuild`（16:9 追加 `-Resolution 1280x720 -Wide`）。

> 注意：R49 probe 的 47/0 **没有断言预览槽位/坐标/Bungee 预览状态**（`R49W5M1Probe.cs:162-169` 只比较 intro 字段）。因此它全绿不等于预览正确；下面两个 preview FAIL 正是从这个未覆盖处发现。

## 2. 确认 PASS 的数据/完整性/奖励项

1. **全 50 数据 & 路由**：50 个 level JSON，schema v3×42 / v2×8；`capabilities.levelScene` true×41 / false×1(5-10) / 缺省×8；可路由 1-1..5-1 共 41，5-2..5-9 为 v2 pending、5-10 仍 cap=false。`CURRENT_CAPABILITIES.md:19-24,80-89` 与实测一致，`--check` current。
2. **仅 5-1 改动**：`git diff --name-only 4bab99a..HEAD -- src/Data/Levels` 只有 `src/Data/Levels/5-1.json`；旧 40 关 JSON 未动（跨表 `actors.json`、`music_schemes.json` 另有增量，见门禁测试）。
3. **5-1 v3 字段**：schemaVersion3、capabilities true、terrain roof rows5 playable0..4、startingSun50、coinDropEnabled true、firstCountdownReplay1800；`background`(background5.jpg,-220,0,0) + `presentation.background/backgroundOffsetX=-220/seedBankSlots6`；`intro`(duration8380、houseLabel PLAYERS_ROOF、types[Z_01,Z_02,Z_21]、capacity10、music、huge/siren)；`lawn`(空 sod、mowerEntryTicks550)；`readySetPlant`(enabled,duration1830)；`reward.seeds=[FLOWER_POT]`；`dave`(firstAdventure→startKey1201)；`nextLevel=5-2`。与 4-1 v3 逐项 diff：5-1 只少 `poolRise/fog`，余为上述屋顶专属值；`LevelValidator` crossIssues=0。
4. **5-1 chooser 池/上限**：pool 33 = SeedType 0..32（含 CABBAGE_PULT，不含 FLOWER_POT），required6、capacity10、seedBankSlots6。fresh 800 日志 `LEVEL chooser decision policy=unlock-count show=True available=33 cap=6 ... required=6 ...`（`runs/w5m1data_r49_800/run.log:62`），实际进入 Chooser 并选到 CABBAGE_PULT 卡。
5. **allowedZombies**：5-1 [ZOMBIE, CONEHEAD_ZOMBIE, BUNGEE_ZOMBIE]，与 PvZ `Challenge.h:436-443` gZombieAllowedLevels 的 41..50 行 `1,1,0,0,0,0,1,0,1,1` 一致；BUNGEE 的 value3/starting41/firstWave10/weight1000 与 `Zombie.cpp:104` 一致，weight0 的 IMP 未入 allowed。
6. **波次预算（我自己按源公式重算，不引用作者表）**：10 波、flag[9]、firstCountdown1800。逐波 `base=aWave/3+1`（1,1,1,2,2,2,3,3,3,4）；flag 波 plain=min(4,8)=4，points=4*2.5=10，PutZombie 后减 4 普通+1 FLAG=5；intro BUNGEE 在 index5、9 各一次（value3）；final missing 只补 CONEHEAD（value2）；spendBudget `[1,1,1,2,2,0,3,3,3,0]`，`pointsAfterMissing` 含 w5=-1（源也会负）。与 `5-1.json:83-235` 的 `forcedZombies/missingZombies/introZombie/spendBudget` **逐项无差**。fresh 800 运行时 `LEVEL wave plan pregenerated seed=20261213 mode=Points waves=10 counts=[1,1,1,1,1,1,2,3,2,7]`；w5 forced BUNGEE、w9 [4 普通,FLAG,BUNGEE,CONE] 总 7 只（`run.log:60,210`）。
7. **预览数量（非坐标）**：seed 20261213 实跑候选 19（Z_01×12、Z_02×5、Z_21×2）；原版 `floor(12*10/19)=6`、`floor(5*10/19)=2`、Bungee 候选先截 1 再 `max(1,floor(1*10/19))=1` → 6/2/1 共 9，与运行时 `Z_01x6, Z_02x2, Z_21x1` 一致（`run.log:75-76`）。所以 **数量/类型 PASS；位置/状态 FAIL**。
8. **音乐 / Dave / 奖励**：`music.track=grazetheroof`、loopOffset=176384/44100；fresh 日志 `LEVEL dave variant=first-1201 startKey=1201 shift=2500 profileFirst=1`，msg1201..1204 + 对应语音，预览先 `crazy_dave` 再 `chooseyourseeds`，battle `LEVEL battle music track=grazetheroof`（`run.log:63,80,94-97,170`）。5-1 通关后奖励 `seed FLOWER_POT`、`LevelAwardKind=seed`、`CollectLevelAward→Won at600`、persist Level 41→42、unlock FLOWER_POT 恰一次、AdventureFinished=false、5-2 仍 pending（R49 VALUES + 通过断言；`runs/w5m1data_r49_800/run.log`）。奖励后 AwardScreen 可见 FLOWER_POT，标题 YOU GOT A NEW PLANT。
9. **旧 40 关回归（本席覆盖范围内）**：Core 1925/0、golden30/0、1-1 selftest239/0、build0；旧 level JSON 未改。未重跑全部旧真窗探针（见 §4）。
10. **严格 5-1–only**：`R49W5M1Probe` 与 Core 均断言 5-2/5-10 不可路由；R175（4-10 真实 NEXT LEVEL→真实 ChangeSceneToFile→5-1 LevelScene）在 fresh 800 也 37/0。**但 R175 的 profile 不是真实解锁史**，见 §4。

## 3. 新 FAIL（逐条复现 + 源码证据）

### W5-DATA-F1（高）— 5-1 街景预览未实现屋顶放置规则；Bungee 预览位置完全错

**复现（fresh 800，`runs/w5m1data_r49_800/run.log:65-76`，1280 同值）**：
```
LEVEL actor spawned id=Z_01 handle=1 x=837.0 y=76.0 row=-2 ai=False preview=True ...
LEVEL actor spawned id=Z_21 handle=9 x=999.0 y=284.0 row=-2 ai=False preview=True ...
LEVEL street preview actors=9 ... types=[Z_01x6(c=12),Z_02x2(c=5),Z_21x1(c=2)] ...
LEVEL street preview layout seed=20261213 count=9 source=waves candidates=19/19 ... slots=[(0,0)@837,76;(2,0)@956,70;...;(3,2)@999,284]
```

**原版要求（PvZ `Lawn/CutScene.cpp`）**：
- `CanZombieGoInGridSpot` **239-242**：`if (mBoard->StageHasRoof() && theGridX == 0 && theGridY == 0) return false;` → 屋顶 **(0,0) 永不可抽**。本项目第一个 Z_01 正好落在 `(0,0)`。
- `PlaceAZombie` **153-157**：屋顶在通用抖动前先做 `mPosY -= theGridY*2 - theGridX*7 + 30; mPosX -= 5.0f;`。本项目 9 个槽位都是 `origin(830,70)+col*56/row*90 + odd30 + Rand(15)`，没有任何屋顶修正（例如 `(3,1)@1005,199`、`(4,4)@1063,430`）。
- `FindPlaceForStreetZombies` **268-273**：`theZombieType == ZOMBIE_BUNGEE` 直接 `(0,0)` 返回，**不调用** `PvzpPickFromWeightedGridArray`，`FindAndPlaceZombie` **310-313** 对它也不占格。`PlaceAZombie` **183-189** 随后强制 `mRenderOrder=GROUND`、`mRow=0`、`mPosX=theGridX*50+950`、`mPosY=50`（即 x=950,y=50）。本项目把 Z_21 当普通僵尸抽格/占格，落在 `(3,2)@999,284,row=-2`。原版 Bungee 预览也不应消耗那次格抽 RNG。
- `PlaceStreetZombies` **537-540**：Bungee 候选计数被压成 1（`aZombieTypeCount[BUNGEE]=1`，total 仍照常递增）。本项目 `StreetPreviewRules.cs` 没有该规则、`StreetPreviewInterpreter.cs:132-165` 用原始 candidate=2（日志 `c=2`）。对 5-1 本 seed 因 `2*10/19=1` 结果碰巧仍为 1 只，所以**潜在规则缺口**不算本次数量 FAIL；但属于同类未移植。

**本项目缺失点**：`LevelRuntime.Advance.cs:341-415` 的 `SpawnPreviewActors` 只把 `poolStage` 传给 `PickStreetZombieCell` / `ApplyStreetZombieJitter`；`LevelSceneMath.cs:197-213` 建格只排除通用 (4,0)，`239-261` 的 `CanUseGridCell` 只有 pool 分支，`274-303` 的抖动无 roof 项；`StreetPreviewRules.cs:59-83` 也无 roof `(0,0)` 规则。`SpawnPreviewActors:377` 统一 `Row=-2`，无 Bungee 专属位置/row/层。

**影响**：5-1 的 intro/chooser 街景预览全部 9 只位置非原版；不仅视觉错位，还会让预览期间的主 RNG 序列与原版不同（屋顶少/多候选、Bungee 原本不抽格）。这是 5-1 可见范围（G4/G6）的新缺陷。修复时必须按 terrain 通用分支（不得 levelId 分支），应用 roofs 的 (0,0) 禁用 + 坐标修正 + Bungee 特殊 placement/不占格。

### W5-DATA-F2（高）— 预览 Bungee（Z_21）未走 CUTSCENE：播 anim_idle 且 Altitude 恒 40（原版 anim_drop loop + 40→0→40 sine）

**复现/实测**：同一 fresh probe：日志 `LEVEL actor spawned id=Z_21 handle=9 ... preview=True ...`；该预览 Bungee 的 State.Altitude 在 `BungeeComponent.OnSpawn` 固定为 40，`BungeeComponent.Tick` 对 preview 直接 return，故整个 intro/chooser 可见期没有原版 40→0→40 的俯冲。`ApplyVisualState` 在 **2086-2092** 先命中 `State.IsPreview || !State.AiEnabled` 并 `ApplyIdleVariant(); return;`，走不到 **2149-2150** 的 `ApplyBungeeVisual` → 它播的是数据 `Z_21.reanim.bodyIdle="anim_idle"` 的 idle 循环（`ActorSprite.PlayIdle:776-789`），不是原版 `anim_drop` loop。

**源码**：
- PvZ `Zombie.cpp:322-326`：off-board 预览 Bungee → `PHASE_BUNGEE_CUTSCENE`、`mPhaseCounter = RandRangeInt(0,200)`。
- `Zombie::IsOnBoard()` **4291-4299** 对 `mFromWave==ZOMBIE_WAVE_CUTSCENE(-2)` 返回 false（`Zombie.h:87`）；`Zombie::Update` **4311-4325** 的 `doUpdate` 对 `!IsOnBoard()` 仍为 true；**4347-4350** 每 tick 递减 `mPhaseCounter`；**4366-4368** 调 `UpdateZombieBungee`；**4375** 调 `Animate`。
- `Zombie.cpp:1389-1395`：CUTSCENE 时 `mAltitude = PvzpAnimateCurve(200,0,mPhaseCounter,40,0,CURVE_SIN_WAVE); if (mPhaseCounter<=0) mPhaseCounter=200;` → 预览 Bungee 是 **40→0→40 的 sin 循环**，且身体 `anim_drop` 循环推进。

**本项目**：`BungeeComponent.cs:71-79` 预览分支把 `Altitude=40f` 固定、`StateTimer=NextBelow(201)` 后直接 return；`BungeeComponent.Tick:175-177` 对 `actor.IsPreview` 直接 return；唯一 `BungeeAnimElapsed++` 在 **179**（预览到不了）。`ActorSimulation.Step:253` 对 `actor.IsPreview` 直接 return；`PlantZombieActors.cs:2086-2092` 的预览早返回在 `2149-2150` 的 Bungee 视觉分支之前，故 `ApplyBungeeVisual` 的 **2679-2682** Cutscene（`anim_drop`，由 `BungeeAnimElapsed` driven）对预览从不执行；实际走 `ApplyIdleVariant -> Sprite.PlayIdle`（`Z_21` 的 Definition.Idle 为 null，`PlayIdle` 用 `bodyIdle=anim_idle`，`ActorSprite.cs:776-789`）自动循环。Z_01/Z_02 的正确 idle 也是这条路径。

**影响**：5-1 预览中唯一的新僵尸 Bungee 以错误位置+错误 clip+错误高度（固定 40 不俯冲）出现；即使只改 F1 的位置也仍是 `anim_idle` 循环而不是原版 `anim_drop` 俯冲。修复需把预览纳入 Bungee CUTSCENE 的 phase counter/altitude 曲线与动画时钟（或等价 presentation 时钟），不能继续保持 `IsPreview` 的早期 return / 预览早返回。

### W5-DATA-F3（中）— 5-1 裸屋顶种植失败没有原版“需要花盆”提示（及 Spikeweed ground 提示）

**原版**：`Board.cpp:3720-3729` 对 `PLANTING_NEEDS_POT`：`IsFirstTimeAdventureMode() && mLevel==41` 用 `[ADVICE_PLANT_NEED_POT1]`，否则 `[ADVICE_PLANT_NEED_POT2]`；英文资产原文（`work/pvz_research/asset-pipeline/en/properties/LawnStrings.txt`）：`ADVICE_PLANT_NEED_POT1 = You can only plant in flower pots`、`ADVICE_PLANT_NEED_POT2 = Plant a flower pot first`。`Board.cpp:3761-3764` 的 `PLANTING_NEEDS_GROUND` 用 `[ADVICE_PLANTING_NEEDS_GROUND]`。

**本项目**：`Core/FlowerPotRules.cs:200` 正确返回 `NeedsPot`，`186-187` 对 Spikeweed 返 `NeedsGround`；但 `LevelRuntime.Battle.cs:505-532` 的 `CanPlantSeedAt` 只把 `FlowerPotRules.CanPlant(...) == PlantingReason.Ok` 折成 bool，reason 被丢。`LevelRuntime.Battle.cs:415-454` 的 `PlantingAdviceKeyForSelected` 只处理 water/pool 提示，屋顶裸地直接 `return string.Empty`（spikeweed 的 NeedsGround 也没有映射）。UI `LevelScene.cs:3867-3874` 仅在 key 非空时 `ShowBoardAdvice`，所以真实鼠标在 5-1 首次裸屋顶点 Cabbage-pult/Peashooter 时没有任何原版提示；`LevelLocalization.cs` 也没有 `ADVICE_PLANT_NEED_POT1/2` key（grep 全 `src` 0 命中）。fresh probe 的 `bare roof cell (5,2) rejects Cabbage-pult (needs pot)` 只证明拒绝（`can=False`），不证明提示；日志无 `LEVEL board advice`。

**影响**：W5 scope 2.4(b) 明列 5-1 必须补的“5-1 专属‘需花盆’提示”未实现；首次屋顶体验缺原版教学反馈。修复应在 `PlantingAdviceKeyForSelected` 用 terrain 通用理由分支并补两条本地化 key（不要写 levelId == 41 字符串分支；按 firstAdventure 数据/状态决定 POT1 或 POT2 的等价通用条件）。

## 4. 未证 / 覆盖缺口（不得算 PASS）

1. **真正同一 profile 的首通→5-1→FLOWER_POT→5-2 连续链未做**：R49 probe 的 profile 是脚本直写 `Unlocks=SeedIndex<=32`（`R49W5M1Probe.cs:78-97`）；R175 的 `WriteProfile`（`R175EndToEndProbe.cs:90-104`）却把所有 `data.Plants` 都塞进 unlocks、只移除 CABBAGE_PULT，其日志显示 4-10 通关后 unlocks 已含 FLOWER_POT/KERNEL_PULT/…/CABBAGE_PULT（`runs/w5m1data_r175_800/run.log`）。两者都证明了各自的路由/解锁逻辑，但**没有任何一次运行**从“真实 4-10 首通产出 Level41 且解锁仅 0..32”的同一 profile 继续 5-1 的 chooser→通关→FLOWER_POT→持久化 Level42→5-2 pending 全链。需要一条真实解锁史的 E2E。
2. **重玩（replay）未验**：`firstCountdownReplay=1800` 只是数据字段；`IsFirstTimeAdventureMode()==false` 时原版 5-1 会 `mNumWaves=20`（`Board.cpp:611-615`）、chooser 会 `CrazyDavePickSeeds()`（`SeedChooserScreen.cpp:203-204,226-260`）并出现 roof 警告（`656-662`，此时已解锁 FlowerPot）。W5 scope 已声明本轮首通不接 replay；本席未把它计作通过，也不作为本轮 FAIL。
3. **`presentation.gameOverArt` 仍为 day 旧值 `gameover_1_2.png`**（`5-1.json:246`）。实际 roof 通关/GameOver 走 terrain 选择的 `LevelScene.HouseGameOverArtFor(Roof)`（`LevelScene.cs:1771-1797`：无 interior、mask background5 (-220,81)），故该字段目前未被 LevelScene 生产路径消费、无本席可见功能影响；但它仍是 5-1 v3 数据里的陈旧/死字段，R49 §5.6 已承认。建议清理或在 schema 注释里明确 deprecated，避免下一关/工具误用。
4. **预览只验证了 seed 20261213**：没有多 seed/多周目预览 roster；未实现 Bungee-1 候选截断（见 F1 末）。对 5-1 当前 seed 数量恰好相同，故不单列 FAIL；将来换 seed/模式须重验。
5. **旧 40 关全量真窗探针未逐条重跑**：本席跑了 Core 1925/0、golden30/0、1-1 selftest、build、两 gate、validate+capability；没有重跑全部 W1–W4 真窗 R-probe（R50 只改过 R116 三文件并注明未重跑）。旧 40 关的数据未动+上述自动回归通过可作本席通过范围，不宣称覆盖所有旧视觉/音频。
6. **intro camera 数值**：5-1 与 4-1 的 camera keyframes 完全相同（tick0 -220 /1500 -220 /3500 380 /4500 380 /6000 0），来源是共用 CutScene 常数（PvZ `CutScene.cpp:55-82,1081-1150`；屋顶不是 non-scrolling cutscene）。本席只核对数据/源常数，未做像素比对；视觉席仍应确认。
7. **PRESENTATION R50 的“Bungee 视觉/audio/动态 offset”不是本席数据角度验收**：本席只运行 R49/R175 真窗并看数据，未做音频听感、逐帧视觉、全植物/僵尸互动矩阵；那些留给另外两席。

## 5. 给 lead 的下一步

- 打回修 W5-DATA-F1/F2/F3（建议一个 round：terrain-generic roof preview placement/occupancy + Bungee 预览 CUTSCENE 曲线/动画 + PlantingReason→advice key+本地化），补 `R49W5M1Probe` 断言：`StreetSlots` 无 (0,0)、(所有 slot 与原版 roof 修正逐项一致)、Bungee 固定 (950,50)/不占格/不抽格、预览 alt 曲线在多个采样 tick、裸屋顶 advise key+英文文本；加真实解锁史 E2E。
- 修后按 FIDELITY_GATES §4 重新做制作自审 + **三席全部**独立复验（不能只重跑本席）。
- 本报告只新增 `docs/INDEPENDENT_W5_M1_REVIEW_DATA_R141.md`；无 production/test 修改，无 commit。
