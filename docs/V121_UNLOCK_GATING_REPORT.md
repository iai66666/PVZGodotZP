# v1.0.21 — 挑战选关解锁门控与解锁动画（1051 还原）报告

- 任务：`v121-challenge-unlock-gating`（tree `tree-affe40b3447758ab`）
- 日期：2026-12-29
- 状态：**实现完成；未 commit**；主树 `dotnet build` 通过，真窗探针 7 用例全过，菜单自测 216/0，1-1 自测 243/0
- 完整证据与运行日志：`docs/evidence/v1.0.21/unlock/README.md`

## 1. 背景与目标

用户反馈“为什么没做锤僵尸（2-5）”。核查后，捶僵尸在 `MiniGameCatalog` 中本来就可玩（`MG-WHACK_A_ZOMBIE`，
MiniGames 页第 3 行第 5 列 = idx 14），但 1051 原版 `ChallengeScreen` 的解锁门控在 R165 选关菜单中未实现，
导致：要么所有格都当“可点/占位”，要么后续把部分模式变可玩后直接可见，均不符合原版。
lead 明确：**按 1051 原版保留 gating，不全开 20 项；并用足够奖杯的测试档证明解锁后捶僵尸可点**。

本任务因此实现了 1051 `ChallengeScreen::MoreTrophiesNeeded / AccomplishmentsNeeded` 的显示与点击门控、
原版解锁提示、`mHasNew*` 持久化与解锁动画（shaking → paper foley → lock_open fade），并在真窗中验证。

## 2. 实现摘要

### 2.1 门控（`src/UI/Menus/ChallengeMenuCatalog.cs`）

- 新枚举 `ChallengeGate { Unlocked, NeedsOneTrophy, Hidden }`。
- 纯函数：`IsBeaten`（只看记录，不再看 Playable）、`TrophiesGot`、`ScaryPotterBeatenCount`、
  `MoreTrophiesNeeded`、`AccomplishmentsNeeded`（Survival Endless 特例）、`IsUnlocked`、`GateFor`、
  `UnlockTooltipKey`、`HighestUnlockedEntryIndex`、`MarksNewScaryPotter`。
- 规则（1051 行号）：
  - MiniGames：冒险未完成 → idx0–2 解锁、idx3 需“完成冒险”、idx4+ 空白；冒险完成 → 解锁前缀 = 3 + 页内奖杯数，
    下一格 NeedsOne，其后空白（`MoreTrophiesNeeded` 236–333）。
  - Survival：normal 需 ≥5 flags、hard ≥10 flags 才算击败；冒险完成后前缀 = 3 + 奖杯数；
    Pool Endless（页内 idx 10）`More = 10 - 奖杯数`，`1..3` 且奖杯 < 10 时按 `AccomplishmentsNeeded` 显示 NeedsOne（363–370）。
  - Puzzle（仅 ScaryPotter）：`completed` = `P-SP-1..9` 记录 >0 的个数；普通公式 `clamp(idx - completed, 0, 9)`；
    冒险未完成且 `completed >= 3` 时 SP4 需“完成冒险”（idx3 NeedsOne）、SP5+ 空白。
- `BuildMinigames` 给 20 格全部生成记录键：`source.LevelId` 非空用其（r165-minigame 为 `MG-<KEY>`），否则 `MG-<KEY>`。
  这样奖杯计数与记录存在性不受 `Playable` 影响。
- 与既有 `MiniGameCatalog.MoreTrophiesNeededOriginal` / `SurvivalCatalog.*Original` 在自测中逐项 parity。

### 2.2 界面/交互（`src/UI/Menus/ChallengeMenuScreen.cs`）

- Hidden：只画 `Challenge_Blank`；无 tooltip、不可点。
- NeedsOneTrophy：灰图标(92) + `?` + `lock.png`（+24,+9，scale 0.7）+ 原版 tooltip；不可点。
- Unlocked：真实图标 + 名字 + 记录角标（1051 奖杯/记录）；端口未实现的模式（`!Playable`）保留灰图标 + `?` + 端口提示，
  但不会影响门控计数。
- 点击：`IsEntryClickable = GateAt(index) == Unlocked && Playable && !Limbo`；`OnPress/OnRelease/ActivateEntry` 统一。
- 解锁动画：`BeginPendingUnlockAnimation()`（消费持久化 flag 并保存；目标 = `HighestUnlockedEntryIndex`）→
  `AdvanceUnlockAnimation(delta)` 100Hz：shaking 100 tick（±2px）→ 播 `paper.ogg` → fading 50 tick
  （`lock_open.png` alpha 255→0、图标 92→255、真实名字替换 `?`）→ off。
- 探针/public 属性：`AdventureFinished`、`GateAt`、`IsEntryClickable`、`UnlockedCount`、`OneTrophyCount`、
  `HiddenCount`、`UnavailableCount`、`UnlockIndex`、`UnlockStateName`、`UnlockCounter`、`UnlockShakeX/Y`、
  `UnlockAnimationRunning`、`LastRequestedLevelId` 等。

### 2.3 持久化新奖杯标记（`src/UI/Menus/UserProfileStore.cs` + 三处结算）

新增 `UserProfile.HasNewMiniGame / HasNewScaryPotter / HasNewSurvival`（Clone、Save 回写；旧档默认 false）。
对齐 `LawnApp::UpdatePlayerProfileForFinishingLevel` 1361–1443：

- MiniGame（`LevelScene.Minigame.cs` `PersistMiniGameCompletion`）：首次击败 && 冒险完成 && 加完记录后页内奖杯 `<= 17`。
- ScaryPotter 普通关（`LevelScene.Vasebreaker.cs`）：首次击败 && `MarksNewScaryPotter(key, finished, before)`；
  其中 `P-SP-3` 在冒险未完成时不置位（对应源码对 `GAMEMODE_SCARY_POTTER_3` 清 `aUnlockedNewChallenge`，1408–1411）。
- Survival（`LevelScene.Survival.cs` `PersistSurvivalCompletion`）：`HasBeatenOriginal` false→true && 冒险完成 &&
  页内奖杯 `!= 8 && != 9`。

以上三处均为小范围新增块，不改变原有记录累加/保存/清 midlevel resume 的行为。

### 2.4 自测（`src/UI/Menus/ChallengeMenuSelfTest.cs`）

新增 1051 gating 穷举、原版 parity、tooltip 键、`HighestUnlockedEntryIndex`、新档 `HasNew*` 持久化与新标记规则检查；
更新了原先“只有 3 个 playable、其余全 placeholder”的过期断言（r165-minigame 会把 20 个都变为可玩）。
结果：`R165_MENU_SELFTEST pass=216 fail=0`。

### 2.5 探针（新增 `src/Dev/V121UnlockProbe.cs` / `.tscn`）

1280x720 真窗探针，7 个用例：`initial`、`mid`、`progress`、`progress_puzzle`、`progress_survival`、`e2e`、`whack_unlock`；
`e2e` / `whack_unlock` 由 root 级 watcher 跨越 `StartupTransition` 换场景后继续校验。

## 3. 验证结果（主树最终构建，2026-12-29 21:59–22:02）

| 用例/检查 | 结果 | 证据 |
|---|---|---|
| 真窗 `initial` | 18/0（3/1/16、1/1/8、3/1/7；锁 tooltip 原文；空白不可点） | `main_tree/initial/probe_initial.log` |
| 真窗 `mid` | 18/0（5/1/14、3/1/6、9/1/1） | `main_tree/mid/probe_mid.log` |
| 真窗 `progress` | 7/0（shaking idx3 → fading → off；flag 消费；4/1/15） | `main_tree/progress/probe_progress.log` + 4 张截图 |
| 真窗 `progress_puzzle` | 7/0（shaking idx1 → fading → off；2/1/7） | `main_tree/progress_puzzle/` |
| 真窗 `progress_survival` | 7/0（shaking idx7 → fading → off；8/1/2） | `main_tree/progress_survival/` |
| 真窗 `e2e`（完成→AwardScreen→选关→动画） | 7/0（记录 0→1；flag 落盘；到达即 idx3 shaking；结束 4/1/15；idx3 可点） | `main_tree/e2e/e2e_arrival.log` + 4 张截图 |
| 真窗 `whack_unlock`（12 奖杯） | 探针 5/0 + watcher 4/0（15/1/4；idx14 可点并进入 Whack 关卡） | `main_tree/whack_unlock/` |
| `--challenge-selftest` | 216/0 | `headless/stdout_v121_menu_selftest_main.txt` |
| 1-1 `--selftest` | `passes=243 failures=0` | `headless/stdout_v121_11_main.txt` |
| worktree `--challenge-selftest` | 216/0 | `headless/selftest_menu.txt` |
| worktree 1-1 `--selftest` | 243/0 | `headless/selftest_level_1-1.txt` |
| worktree `--validate-levels` | `LEVELS OK ... cards=50 crossIssues=0` | `headless/validate_levels.txt` |
| 主树 `--validate-levels`（22:06，cards 基线对齐后） | `LEVELS OK ... projectiles=17 ... cards=51 crossIssues=0` | `headless/stdout_v121_validate_main.txt` |

### 3.1 捶僵尸解锁证明（lead 要求）

测试档：冒险完成 + 12 个 MiniGames 记录各 1（`MG-WAR_AND_PEAS`、`MG-WALLNUT_BOWLING`、`MG-SLOT_MACHINE`、
`MG-ITS_RAINING_SEEDS`、`MG-BEGHOULED`、`MG-INVISIGHOUL`、`MG-SEEING_STARS`、`MG-ZOMBIQUARIUM`、
`MG-BEGHOULED_TWIST`、`MG-LITTLE_TROUBLE`、`MG-PORTAL_COMBAT`、`MG-COLUMN_AS_YOU_SEE_EM`）。

- 主树真窗（22:02，`playable=20`）：`unlocked=15 needsOne=1 hidden=4 unavailable=0`；
  idx 14 `MG-WHACK_A_ZOMBIE` 名称“捶僵尸”、gate=Unlocked、`IsEntryClickable(14)=true`；
  idx 15 NeedsOne；idx 16–19 Hidden。
- 真实点击：`_GuiInput` 在 idx 14 格子中心 `(710, 388.5)` 按下+抬起 → `LastRequestedLevelId=MG-WHACK_A_ZOMBIE` →
  `StartupTransition.RequestBattle` → `LevelScene`：`_levelId=MG-WHACK_A_ZOMBIE`、`ChallengeModeId=MG-WHACK_A_ZOMBIE`、
  `IsMiniGameMode=true`、`WhackAZombieActive=true`、`Phase=Battle`。
- 截图：`main_tree/whack_unlock/whack_01_unlocked_14.png`（15 解锁含“捶僵尸”/1 锁/4 空白）、
  `whack_02_level_entered.png`（关卡内锤子/夜晚草坪/右下角“捶僵尸”）。
- 对照：新档只显示 idx0–2，idx3 为“完成冒险模式来解锁”，idx4+ 空白（`main_tree/initial/initial_minigames_1280x720.png`）。

### 3.2 其它真窗要点

- `progress` 主树（Playable 20/20）中，idx3（`MG-ITS_RAINING_SEEDS`）解锁后 `IsEntryClickable(3)=true`；
  早期只有 3/14/18 个 Playable 时该格的 gate 同样是 Unlocked，但点击取决于 r165-minigame 的 builder 是否落地。
- `e2e` 同时验证：冒险完成后第一次 MiniGame 通关保持经典 AwardScreen，主按钮回到 `ChallengeSelectScene`（不是主菜单），
  到达时 `HasNewMiniGame` 已被消费并保存为 false，动画已从 idx3 counter=100 开始；
  日志 `LEVEL minigame COMPLETION saved ... record 0->1 ...`、`CHALLENGE unlock start ... flagConsumedSaved=true`、
  `CHALLENGE unlock state=fading ... foley=paper`、`CHALLENGE unlock state=off`。

## 4. 本地化核查

- `ChallengeMenuStrings.cs` Chinese 字典 vs CN V2 原版 `properties/LawnStrings.txt`：66/66 相同、0 缺失、0 乱码
  （`docs/evidence/v1.0.21/unlock/cn_string_audit.txt`）。
- 原版中文名为 **“捶僵尸”**（提手旁），不是“锤僵尸”。
- `WALL_NUT_BOWLING` 的菜单中文在原版 CN V2 为“坚果保龄球模式”（`ChallengeScreen` 用该键）；保持不动。

## 5. 备注 / 待跟进

1. **未 commit**。改动文件 7 个（`ChallengeMenuCatalog.cs`、`ChallengeMenuScreen.cs`、`ChallengeMenuSelfTest.cs`、
   `UserProfileStore.cs`、`LevelScene.Minigame.cs`、`LevelScene.Vasebreaker.cs`、`LevelScene.Survival.cs`）
   + 新增未跟踪 `src/Dev/V121UnlockProbe.cs/.tscn`。
2. 主树 `--validate-levels` 在 21:54 曾报 `CardCatalog has 51 card identities; the pinned baseline is 50`（非本任务；
   HEAD 基线 worktree 为 cards=50 通过）。r165-minigame 已把 `DataCrossValidator.BaselineCardCount` 50→51
   （GIANT_WALLNUT 为 1051 必需非 Actor 卡）；22:06 重跑 `--validate-levels` 退出 0（`cards=51 crossIssues=0`），
   22:07 菜单自测 216/0、whack_unlock 9/0（playable=20）复核通过。
3. 验证期间主树被多个并发任务反复改写到编译中断（`ActorSceneBridge`、`LevelRuntime.PortalCombat`、
   `ZombiquariumProbeDriver`、`V121SlotProbe` 等），故早期使用孤立 worktree（`work/v121_unlock/wt` = HEAD + 本任务文件）
   运行；最终主树恢复可编译后，已用主树最终构建重跑全部探针与自测。
4. 主树最终运行时 r165-minigame 已将 20/20 MiniGames 变为 Playable；如后续再改 Playable，门控计数不受影响。
5. `src/Dev/V121UnlockProbe.*` 是探针工装（不进入正式场景流）；可按团队习惯保留作回归或提交前删除。