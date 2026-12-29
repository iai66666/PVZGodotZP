# v1.0.21 — 挑刺 B 跨模式修复报告（B13 / B23 + 根因延伸 / B10 / B11）

- 任务：`v121-nitpick-50` B 线跨模式项（lead 指派 `v118-challenge`）；tree `tree-affe40b3447758ab`
- 日期：2026-12-29 23:41 – 2026-12-30 00:11
- 状态：**完成；未 commit**。主树 build 0 errors、menu selftest 222/0、1-1 selftest 243/0、validate OK
- 完整证据/源码摘录/日志/截图：`docs/evidence/v1.0.21/nitpick50/B_fix/README.md`

## 1. 修复内容

### B13 — 第 48 枚金向日葵的奖杯总数

- 1051：`TrophiesNeedForGoldSunflower = 48 - GetNumTrophies(SURVIVAL) - GetNumTrophies(CHALLENGE) -
  GetNumTrophies(PUZZLE)`（LawnApp.cpp 3273-3277），`HasBeatenChallenge` 语义（2510-2530）：生存 normal ≥5、
  hard ≥10；endless / 未达标 / Limbo / TREE_OF_WISDOM 不计；`Zombie::TrySpawnLevelAward` 7174-7188 用它决定
  gold_sunflower。
- 原 bug：`LevelScene.Minigame.cs` 的 `MiniGameTrophyCount` = `ChallengeRecords.Values.Count(v>0)`，把所有记录都
  当奖杯；且 Survival 的 `survivalTrophiesBefore` 只传页内奖杯数，同样不能触发 48 枚判定。
- 修：`ChallengeMenuCatalog.TrophiesAllPages(records)` = 三页 `TrophiesGot` 之和；`MiniGameTrophyCount` 用它；
  `LevelScene.cs` 的 `survivalTrophiesBefore` 也改用三页总数（AwardScreen 描述用的
  `survivalPageTrophiesBefore` 保持页内数，新增变量区分）。
- 真窗 `trophies` 5/0：38 真实（19 MG + 10 生存 + 9 SP）+ 9 个非奖杯/未知记录 → 旧计数 47、新 38；
  运行时 `_miniGameTotalTrophiesBefore=38`；首通 `WinLevel` 后 `LevelAwardKind=trophy`（旧会 gold_sunflower）。
  截图 `.../B_fix/trophies/trophies_01_award_after_win.png` 是普通金奖杯。

### B23 — 小游戏 clone `type:"adventure"` 的 Zen 掉率（及同根分支）

- 1051：`Board.cpp:9497-9522` Zen C/D 窗口用 `IsAdventureMode() && !IsFirstTimeAdventureMode()`：冒险重玩
  24/72（C+D=96），Survival Endless 3/9，其他 12/36（C+D=48）。`IsAdventureMode() = mGameMode == ADVENTURE`
  （LawnApp.cpp 2022-2025），`IsFirstTimeAdventureMode() = IsAdventureMode() && !HasFinishedAdventure()`（2539-2542）。
  挑战 clone 继承 `type:"adventure"` 但不是 Adventure Mode，必须走 12/48。
- 修：新增 `src/Level/LevelRuntime.AdventureMode.cs`：`IsAdventureMode` / `IsFirstTimeAdventureMode`（排除
  MiniGame / Survival / ScaryPotter；Adventure 1-5/2-5/3-5 保留 minigameMode 但 ChallengeModeId 为空仍算冒险）。
  同根分支逐项核对并全部改用 helper：

| 分支 | 新判断 | 1051 依据 | 结论 |
|---|---|---|---|
| `LevelRuntime.Coins.cs` Zen 窗口 | `IsAdventureMode && zenAdventureFinished` | Board.cpp 9497-9522 | 真 bug；真窗 zen 7/0：1-1 重玩 24/72/96，6 个 clone（WNB/Whack/Little Trouble/Pogo/Speed/Column，均 type=adventure）12/36/48 |
| `LevelRuntime.Coins.cs` TrySpawnModeUnlockPresent | `_daveAdventureFinished || !IsAdventureMode` | Board.cpp 9454 `IsFirstTimeAdventureMode()` | 同根；clone base 非 3-2/4-6 低可达，但条件对齐 |
| `LevelRuntime.Battle.cs` 屋顶缺花盆提示 | `IsFirstTimeAdventureMode && Definition.Index == 41` | Board.cpp 3795-3804 | 同根（fresh 档 clone 错显 NEED_POT1）；并补原缺的 mLevel==41（5-1 index=41） |
| `LevelRuntime.ScaryPotter.cs` `RakeNormalPlantRows` | `IsFirstTimeAdventureMode` | Board.cpp 1023 | 核查：SP clone 数据 Type 实为 `scary_potter`（真窗日志），旧判断本已 false；防御性统一；真窗 SP1 Rake=[0,1,2,3,4] |
| `LevelRuntime.Waves.cs` Zombologist | `IsAdventureMode && Index == StartingLevel` | B.md 引 PvZ-Portable 2645-2648；v108 Board.cpp 2404 Yeti 用 mLevel | 同根：clone 继承 adventure + base Index 可能误发成就；挑战 mLevel=0 永不匹配 |
| `LevelScene.cs` Award 主按钮标签 | `_runtime.IsAdventureMode && ...` | 同 helper | 原本已排除三模式，等价统一 |
| `LevelRuntime.R165Replay.cs` | `_daveAdventureFinished && IsAdventureMode && ...` | 同 helper | 原本已排除三模式，等价简化 |

- 修改后运行时 `Definition.Type=="adventure"` 只剩 helper 自身与两处关卡数据自测（非运行时行为）。
- 真窗 `modes` 8/0（00:09:27–00:10:03）：fresh 1-1 adv/first=True；finished 1-1 adv=True/first=False；
  fresh MG-WALLNUT_BOWLING、fresh 屋顶 MG-COLUMN、finished MG-COLUMN/Pogo 均 `type=adventure` 但
  adv=False/first=False；SP1（type=scary_potter, fresh）adv=False，`RakeNormalPlantRows=[0,1,2,3,4]`。
- 备注：modes 中屋顶 advice 直接调用因 `_startPhase=battle` 选卡不足返回空（SKIP 不计分）；分支条件与
  真窗 `IsFirstTimeAdventureMode`/Index 输入均已核对（5-1 index=41 first=True；5-2 index=42；MG-COLUMN index=41 first=False）。

### B10 / B11 — 英文关卡内挑战名

- 1051：`ChallengeScreen.cpp:44` `[ZOMBIES_ON_SPEED]`、`:48` `[WALL_NUT_BOWLING_EXTREME]`；EN LawnStrings：
  `Zombies on Speed → Zombie Nimble Zombie Quick`、`Wall-nut Bowling Extreme → Wall-nut Bowling 2`。
- 原因：`LevelScene.cs:7597` 英文走 `_loc.Text(NameKey, Definition.DisplayName)`，EN 切片/`_lawnStrings` 无这两个 key，
  回落 DisplayName。
- 修：`LevelLocalization.EnglishDefaults` 补
  `WALL_NUT_BOWLING_EXTREME = "Wall-nut Bowling 2"`、`ZOMBIES_ON_SPEED = "Zombie Nimble Zombie Quick"`；
  不动 `MiniGameCatalog.DisplayName`（r165-minigame 文件），中文仍走 cn_shared。
- 真窗 `names` 3/0：MG-WALL_NUT_BOWLING_EXTREME 与 MG-ZOMBIES_ON_SPEED 均实际载入 English 档，
  HUD 右下角分别显示 “Wall-nut Bowling 2” / “Zombie Nimble Zombie Quick”（截图在 B_fix/names/）。

## 2. 修改文件

- `src/UI/Menus/ChallengeMenuCatalog.cs`：`TrophiesAllPages`
- `src/UI/Menus/ChallengeMenuSelfTest.cs`：+6 个 B13 检查（216 → 222）
- `src/Level/LevelScene.Minigame.cs`：`MiniGameTrophyCount` → 三页总数
- `src/Level/LevelScene.cs`：Survival 金向日葵总数输入；`survivalPageTrophiesBefore` 分离；Award 标签用 `IsAdventureMode`
- `src/Level/LevelLocalization.cs`：两个 EN 挑战名
- `src/Level/LevelRuntime.AdventureMode.cs`（新增）：`IsAdventureMode` / `IsFirstTimeAdventureMode`
- `src/Level/LevelRuntime.Coins.cs`：Zen 窗口 + TrySpawnModeUnlockPresent
- `src/Level/LevelRuntime.Battle.cs`：屋顶缺花盆提示（`IsFirstTimeAdventureMode && Index==41`）
- `src/Level/LevelRuntime.ScaryPotter.cs`：Rake 首次冒险土地行排除
- `src/Level/LevelRuntime.Waves.cs`：Zombologist
- `src/Level/LevelRuntime.R165Replay.cs`：helpers 简化
- `src/Dev/V121NitpickBProbe.cs` / `.tscn`（新增，未跟踪）：真窗探针 zen/names/trophies/modes

与 r165-minigame：分工确认 B10/B11/B13/B23 归我；他们改 Coins.cs 的 B08/B12、MiniGameCatalog/V121_SM 的
B04（IsMinigame/MinimogMode="challenge" + LevelVocab）等，互不覆盖；最终构建包含双方改动。

## 3. 验证（主树最终构建 2026-12-30 00:09–00:11）

| 检查 | 结果 |
|---|---|
| `dotnet build` | exit 0 |
| `R165_MENU_SELFTEST` | 222/0 |
| 1-1 无头自测 | passes=243 failures=0 |
| `--validate-levels` | LEVELS OK（levels=60, projectiles=17, cards=51, crossIssues=0） |
| 真窗 `trophies`（B13） | 5/0（00:10:45–00:10:49） |
| 真窗 `zen`（B23） | 7/0（00:10:25–00:10:44） |
| 真窗 `names`（B10/B11） | 3/0（00:10:05–00:10:11） |
| 真窗 `modes`（B23 根因 4 分支） | 8/0（00:09:27–00:10:03） |
| 回归 unlock `e2e` | 7/0（00:11:01；idx3 clickable=True） |
| 回归 unlock `whack_unlock` | 9/0（00:11:02–00:11:07；12 奖杯→15 解锁，idx14 可点进 Whack） |

## 4. 备注

- 未 commit。
- `modes` 期间主树偶发并发构建覆盖 DLL 的 `Cannot instantiate C# script` 竞态，重跑即过；上表均为成功运行。
- Zombologist 成就代码不在 v108 EN 反编译源码中；按 B.md 引 PvZ-Portable 与 v108 Yeti 生成行核对。
- 证据根：`docs/evidence/v1.0.21/nitpick50/B_fix/`（README 有逐项输出、源证摘录、截图索引）。