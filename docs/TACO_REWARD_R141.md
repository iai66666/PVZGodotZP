# TACO_REWARD_R141 — 4-4 Magic Taco 奖励三件套（基础设施 + tests）

- 任务：`w4-taco-reward`；tree=`tree-cfd2d76d909797a1`；基线 HEAD=`3ffee89`；工作目录 `D:\all\项目\PVZGodotZP`。
- 状态：**implemented + self-audited**；未 commit；**未改 `4-4.json`**；未触碰 `Actors/*`；未做独立验证（留给 lead 的三遍独立验证）。
- 范围：4-4 Taco = in-level `COIN_TACO` + AwardScreen Taco 页 + 下一关商店 magic-taco dialogue→1 钻石；数据驱动 `reward.kind="taco"`，不在通用规则里按关卡号/id 分支。
- 证据卡：`work/w4-research/cards/TACO_REWARD.md`；J 原卡 `work/w4-research/cards/J_reward_taco_note4.md`；“证据→实现→测试”见下。

## 0. 给 lead 的关键更正（已在实现中处理）

原版**不只有 GameSelector** 才弹出 `SetupForIntro(601)`：

- `AwardScreen.cpp:547-552` `AwardScreen::StartButtonPressed()`：`aLevel == 35` → `StoreScreen* aStore = ShowStoreScreen(); aStore->SetupForIntro(601); aStore->WaitForResult(true);` → 其后才 `KillAwardScreen(); PreNewGame(GAMEMODE_ADVENTURE,false)`。`aLevel = mPlayerInfo->GetLevel()`；4-4 通关后 mLevel=35。`AwardScreen.cpp:218-219` aLevel 25/35/45 主按钮 label 都是 `[CONTINUE_BUTTON]`（不是 NEXT LEVEL）。
- `GameSelector.cpp:775-782` 是**恢复入口**：退出/重进后（profile.Level=35 且 flag=true），Adventure 的 450+ tick Starting 分支 → 同一商店 601 → WaitForResult → PreNewGame。

所以正常直通是：**4-4 通关 → AwardScreen(CONTINUE) → store 601 → 603 → 钻石 → 关店 → 4-5**；GameSelector 是重进后的兜底。**两条都实现并用真实窗口探针跑到 `PendingLevelId/next = "4-5"`。**

另外两处 J 原卡没写的 Store 行为已按源补上：`StoreScreen.cpp:1104-1109` 的 hatch 开启条件是 `303 || 606 || 2601`（taco 走 606，不是 303）；603 给的是 **1 枚 COIN_DIAMOND（内部值100＝$1000）** 走 `COIN_MOTION_FROM_PRESENT` 币，不是直接 `AddCoins`。

## 1. 原版证据（[S] 参照实现 + [O] 本地 1.0.0.1051 资产）

本地参照 checkout `work/cards-r21/ref/PvZ-Portable-main/src/`（与 W4_EVIDENCE_RESOLUTION 的 [S] 同源；clean-room，**不是**原版反编译；行号按本机 checkout 重读）。

| 文件:函数 | 行号 | 证据摘要 |
| --- | ---: | --- |
| `LawnApp.cpp:UpdatePlayerProfileForFinishingLevel` | 1302-1327 | 冒险非终关：`SetLevel(mBoard->mLevel + 1)`（1318-1321）；`if (!HasFinishedAdventure() && mBoard->mLevel == 34) mPlayerInfo->mNeedsMagicTacoReward = 1;`（1323-1326） |
| `LawnApp.cpp:CheckForGameEnd` | 1404-1442 | 先更新 profile，再按新的 aLevel 显示 AwardScreen（首轮 aLevel<50）；首轮 4-4→aLevel=35→Taco 页 |
| `Zombie.cpp:TrySpawnLevelAward` | 7144-7282（7219-7222） | 首轮 adventure level 34 → `aCoinType = CoinType::COIN_TACO`；`PlayFoley(FOLEY_SPAWN_SUN)`；`AddCoin(centerX, centerY, COIN_TACO, COIN_MOTION_COIN)` |
| `AwardScreen.cpp:Draw` | 379-383 | aLevel==35 → `DrawBottom(g, "[FOUND_TACO]", "[TACO]", "[TACO_DESCRIPTION]");`；`DrawImage(IMAGE_TACO, 400 - w/2, 160)` |
| `AwardScreen.cpp` ctor | 218-219 | aLevel 25 || 35 || 45 → `mStartButton->SetLabel("[CONTINUE_BUTTON]")` |
| `AwardScreen.cpp:StartButtonPressed` | 547-552 | aLevel==35 → ShowStoreScreen + SetupForIntro(601) + WaitForResult(true) |
| `GameSelector.cpp:Update` | 775-782 | `mNeedsMagicTacoReward && mLevel == 35` → ShowStoreScreen + SetupForIntro(601) + WaitForResult → PreNewGame |
| `StoreScreen.cpp:SetupForIntro` | 1175-1181 | `mStartDialog = theDialogIndex; mHatchOpen=false; mBackButton->mLabel=[STORE_NEXT_LEVEL_BUTTON]; EnableButtons(false)` |
| `StoreScreen.cpp:AdvanceCrazyDaveDialog` | 1076-1124 | aMessage==303/606/2601 → hatch timer 150/open + `SOUND_HATCHBACK_OPEN`；aMessage==603 → `mNeedsMagicTacoReward=false; WriteCurrentUserConfig(); PlaySample(SOUND_DIAMOND); AddCoin(80,520,COIN_DIAMOND,COIN_MOTION_FROM_PRESENT); mVelX=0; mVelY=-5;` |
| `Coin.cpp:CoinInitialize` | 115-128, 183-188, 337-361, 405-413 | DIAMOND `mPosX–=15; mPosY–=15`、REANIM_DIAMOND（rate 50..80）；TACO `mWidth=mHeight=80`；FROM_PRESENT 的 taco 地面 −30；`mCoinAge=0` |
| `Coin.cpp:Draw` | 802-845, 961-964 | DIAMOND glow `IMAGE_AWARDPICKUPGLOW` @ pos+(−56,−66) + reanim；TACO `IMAGE_TACO` @ mPos、offset=0、scale=1 |
| `Coin.cpp:UpdateFall` | 484-495 | FROM_PRESENT：`pos+=vel; vel*=0.95; if (mCoinAge>=80) Collect()` |
| `Coin.cpp:UpdateCollected` | 610-731 | Store 内 money 目的 (662,546)；每 tick 每轴移剩余距离 1/21；`mCollectionDistance<12` → ScoreCoin；`mScale=clamp(d*.05,.5,1)`；`GetColor alpha=clamp(d*.035,.35,1)` |
| `Coin.cpp:Collect` | 1047-1247（1203-1206） | first-time adventure 且 mLevel 24/34/44 → 仅 `PlaySample(SOUND_TAP2)`（不播 SOUND_SEEDLIFT）；taco 属 level 34；`mBoard->FadeOutLevel()`；白场 600 tick |
| `Coin.cpp:ScoreCoin/GetCoinValue` | 416-465, 1305-1308 | DIAMOND 值 100 internal；`PlayerInfo::AddCoins(100)` → `GetMoneyString(100)="$1000"` |
| `Coin.cpp:IsLevelAward` | 1462-1480 | 含 `COIN_TACO`（bouncy arrow 也 true） |

### 1.1 资源（原生字节/源 sha；未造图/未造文案）

- 图片：`work/pvz_research/rebuild/r6_en/en/images/Taco.png` → 8080 B，80×80，sha256 `90C625B6BE15C31B3E4FA14CFC87FD7FB8CC1118DBF29EAE23B01DC9541646EF`。已原样复制到 `assets_local/generated/startup_slice/images/Taco.png`（同 sha256）。**`assets_local/` 被 git 忽略**；发布/其它机器必须像 `CarKeys.png` 一样带上。
- EN 文案（原本已有）：`assets_local/generated/startup_slice/text/LawnStrings_almanac_en.json` — `FOUND_TACO="You found a taco!"`、`TACO="Taco"`、`TACO_DESCRIPTION="What are you going to do with a taco?"`、`CONTINUE_BUTTON="Continue"`。`LawnStrings_en.json` 小摘录无这些 key，所以在 `LevelLocalization.EnglishRewardKeys` 补了 FOUND_TACO/TACO/TACO_DESCRIPTION（CONTINUE 已有）。
- CN 文案（原本已有）：`locale/cn_shared/strings/LawnStrings.json` — `你发现了一个玉米卷！` / `玉米卷` / `你准备拿这个玉米卷做什么呢？` / `继续`。CN 的 601 原文是 `你找到了我的魔法零件！！ {SCREAM2}`（原版误译，照用）。
- [O] 未新做 1.0.0.1051 exe 函数级反编译；原版资产/文案字节是可核的 [O]，函数行为是 [S]（J 裁决的 [O] UNVERIFIED 继续有效）。
- [W]（仅线索）：[中文 PvZ 百科·冒险模式](https://pvz.fandom.com/zh/wiki/%E5%86%92%E9%99%A9%E6%A8%A1%E5%BC%8F?variant=zh&oldid=14566) 写“玉米卷，4-4解锁，用于卖给戴夫，获得一颗钻石（1000金币）”；[PvZ Wiki·Taco](https://plantsvszombies.fandom.com/wiki/Taco?oldid=1368687) 写 first completed 4-4 获得、Dave 给 diamond 并 show new items。与 [S] 一致。本机 work 未保留贴吧读本提取文本，无法给 PDF 页（如实记录）。

## 2. 行为链（本 port 实装）

1. 首次冒险 profile（`AdventureFinished=false`）完成带 `kind=taco` 的关卡：`PersistLevelCompletion` 先推进 `profile.Level = nextOrdinal`（35，来自 4-5 的 `index`），`GrantsMagicTacoReward(kind, previousFinished)` 为 true → `profile.NeedsMagicTacoReward=true`、`profile.MagicTacoRewardLevel=nextOrdinal`，与 Level/Unlocks 同一次 `Save`（一次原子落盘）。无 seed 解锁。
2. 关卡内掉落：`WinLevel → BeginLevelAward`（通用）按 `Reward` 数据掉 `COIN_TACO`：`Taco.png` 80×80、scale1、视觉中心 +40,+40；pickup `award_pickup_arrow` @ +40,−20；collect centre +40,+40（飞向 360,160）。拾取时只 `tap2.ogg`（无 seedlift）；600 tick 白场 → `Phase.Won`。
3. AwardScreen：`FOUND_TACO` / `TACO` / `TACO_DESCRIPTION`，`Taco.png` @ (360,160) 1:1，主按钮 `CONTINUE_BUTTON`，zen_garden，白淡出 180 tick。
4. 点 CONTINUE（真实 AwardScreen）：`AwardAction=openStore` → `TriggerAwardStore` → 真实 `StoreScreenOverlay`，`IntroDialogue=true`，`IntroDialogIndex = Reward.EffectiveAwardStoreIntro = 601`。
5. Store：hatch closed/buttons locked/Dave `anim_enter`；进入后气泡 601；click-to-continue 601→602→603→604→605→606：
   - **603**：`NeedsMagicTacoReward=false`、`MagicTacoRewardLevel=0`，`Save`；`chime.ogg`；创建 COIN_DIAMOND（`mPos=(80−15,520−15)=(65,505)`，`vel=(0,−5)`）；profile.Coins **尚未变**。
   - **606**：hatch timer 150 + hatch open + `hatchback_open.ogg`；下一点击结束（无 CRAZY_DAVE_607），等 hatch timer 0 才解锁按钮。
   - 币：每 100Hz tick `pos+=vel; vel*=0.95`；age 80 `Collect()`；下一 tick 起朝 (662,546) 每轴走 1/21；pre-move 距离 <12 时 `AddCoins(100)` + `Save`。首 collected tick alpha=0.35（原版 `mCollectionDistance` 初始为 0 的 quirk）后按公式；scale clamp（与 `CoinSprite` 同一套原版公式）。
6. 点 Back（label `STORE_NEXT_LEVEL_BUTTON`）：overlay Closed → `ActivateAwardScreenNext("store-closed")` → `_awardNextLevelId="4-5"`；正常（非 selftest）走既有 `StartupTransition.RequestBattle("4-5")`。
7. 恢复入口：若玩家在 4-5 入口前退出（profile.Level=35 + flag=true），Selector 点击 Adventure → 450 tick start 动画结束后（**RequestBattle 之前**）`TryOpenMagicTacoStoreIntro`：`ShouldOpenStoreIntro(flag, profile.Level, MagicTacoRewardLevel)` → 真实 Store overlay intro 601 → Closed → `RequestBattle(ResolveAdventureLevelId())`（当前=4-5）。
8. 防重放：grant 端 `!previousFinished`；redeem 端 `603` 必须 `profile.NeedsMagicTacoReward==true`，否则只 log 不建币不入账。

## 3. 实现映射（改动文件）

新增：
- `src/Core/TacoRewardRules.cs` — RewardKind="taco"、`GrantsMagicTacoReward`、`ShouldOpenStoreIntro`、`IsRedeemDialog(603)`、`OpensHatchOnDialog(303/606/2601)`、`DefaultStoreIntroForKind`（taco 601 / 其它 301）、`DiamondCoinValue=100`、FROM_PRESENT/UpdateCollected 纯运动与 scale/alpha 公式。
- `src/UI/Menus/StoreScreenOverlay.Taco.cs` — `RedeemMagicTacoReward()`（603）、`SpawnTacoDiamondCoin()`、`AdvanceTacoDiamond()`（100Hz）、`ScoreTacoDiamondCoin()`（+100/Save）、REANIM_DIAMOND 子节点（ZIndex 3，`anim_all`，rate 65fps）与 glow，probe 只读状态属性。
- `src/Dev/R141TacoRewardProbe.cs/.tscn` — 真实窗口探针（见 §4）。
- `tests/PVZGodotZP.Core.Tests/TacoRewardR141Tests.cs` — 20 个 Core 测试（见 §4）。

修改：
- `src/Data/LevelDefinition.cs`：`LevelVocab.RewardKinds += "taco"`；新字段 `LevelRewardDefinition.AwardStoreIntro`（int?）+ `EffectiveAwardStoreIntro`；taco 默认：`DropTexture=Taco.png`、`DropScale=1`、`DropOffset=40/40`、pickup=`award_pickup_arrow`/40,−20、collect centre 40/40、`AwardTitleKey=FOUND_TACO`、`AwardNameKey=TACO`、`AwardDescriptionKey=TACO_DESCRIPTION`、`AwardArt=Taco.png`、`AwardArtY=160`、`AwardButtonLabelKey=CONTINUE_BUTTON`、`AwardAction=openStore`、`AwardStoreIntro=601`；zen_garden、白场（默认推导）。新增 `using PVZGodotZP.Core;`。
- `src/Data/LevelValidator.cs`：`awardStoreIntro` 0..10000 且只可配 `openStore`；taco：seeds 必须空、`EffectiveAwardAction==openStore`、`EffectiveAwardStoreIntro==601`。
- `src/Level/LevelScene.cs`：`TriggerAwardStore` 传 `IntroDialogIndex`；`PersistLevelCompletion` 置 flag/target（`magicTaco=… tacoTarget=…` 日志）；`AwardTitleFor` FOUND_TACO fallback；`LevelAwardHitRect` 对 carkeys/taco 都用逻辑 80×80（原版 Coin::MouseHitTest，不再用 grow(4)）。
- `src/Level/LevelRuntime.Awards.cs`：`CollectLevelAward` 对 carkeys/taco 不播 seedlift（Coin.cpp 1203-1206）。
- `src/Level/LevelLocalization.cs`：EnglishRewardKeys += FOUND_TACO/TACO/TACO_DESCRIPTION。
- `src/UI/Menus/UserProfileStore.cs`：`UserProfile.NeedsMagicTacoReward`(bool) + `MagicTacoRewardLevel`(int)；Clone/Save 回写；Normalize（清 flag→target=0；flag 且 target≤0/越界→profile.Level）。旧档缺省 false/0。
- `src/UI/Menus/StoreScreenOverlay.Dave.cs`：`IntroDialogIndex`(default 301)；`_Ready` 用它调 `SetupForIntro`；`RunStoreDaveMessageHook` 改为 `TacoRewardRules.OpensHatchOnDialog` + 603 `RedeemMagicTacoReward()`（303 与旧行为一致，日志含 msg）。
- `src/UI/Menus/StoreScreenOverlay.cs`：`_Ready` SetupForIntro(IntroDialogIndex)；`Tick()`（100Hz）与 `_dialog` 分支推进 `AdvanceTacoDiamond()`；`_Draw` 末尾 `DrawTacoDiamondCoinOverlay`。
- `src/UI/Menus/SelectorMenuScreen.cs` / `.Store.cs`：start 动画 tick>450 时先 `TryOpenMagicTacoStoreIntro(expected)` 再 RequestBattle；closed → RequestBattle（重解析 profile 等级）；复用 `_storeOverlay` 使 HasOpenDialog 生效。
- `docs/LEVEL_FORMAT.md`：reward 表该 kind 的默认值与 taco 条目。

## 4. 测试与实跑

全部日志/截图在 `work/w4-research/taco-reward-r141/`；探针运行用 `APPDATA` 指向 `…/taco-reward-r141/appdata`、`PVZ_STARTUP_ASSET_ROOT` 指向 `assets_local/generated/startup_slice`（不碰用户真档）。

| 命令 | 结果 | 证据 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.csproj --nologo` | 0 errors（100 warnings，存量为主） | 本次实跑 |
| `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --nologo` | **通过 1720 / 失败 0 / 跳过 0**（基线 1700 + 新 20） | 干净快照 `core-tests-clean.log`；共享树首次全量（并发 Actors 改动前）也 1720/0；口径详见下方 |
| `Godot_v4.8…_console.exe --path . --resolution 800x600 --fixed-fps 60 -- --scene=res://src/Dev/R141TacoRewardProbe.tscn --lang=en` | **55 pass / 0 fail**, exit 0 | `probe-en.log` + 8 PNG（`r141-taco-en_*.png`） |
| 同上 `--lang=zh-Hans` | **55 pass / 0 fail**, exit 0 | `probe-zh-Hans.log` + 8 PNG（`r141-taco-zh_*.png`） |
| `Godot… --headless --path . -- --validate-data` | exit 0；50 关 listing 正常 | `validate-data.log` |
| `Godot… --headless --path . -- --scene=res://src/Scenes/LevelScene.tscn --level=1-1 --selftest --mute` | `LEVEL SELFTEST done passes=239 failures=0` | `selftest-1-1.log` |
| `dotnet run --project tools\capabilities\CapabilityReport.csproj -- --check` | capability report is current | 本次输出 |
| `pwsh tools/fidelity/CoordinateGate.ps1`；`pwsh tools/fidelity/LevelIdGate.ps1` | PASS（176 files）/ PASS（157 files） | 本次输出 |
| 回归：`R132KeyRewardProbe.tscn --lang=en`（真实窗口） | **58 pass / 0 fail**, exit 0 | `r132-regression/probe.log` |

**Core 验证口径（如实）**：本任务第一次全量实跑（在并发 `w4-actor-blower-balloon` 的 Actors 改动落地前）是 **1720/0**；之后共享树里的 Actors 仍在改，出现与 Taco 无关的编译失败/3 个失败（`DataCrossValidatorTests.Rules_CoverAllKnownComponentTypes_AndEveryShippedParameterKey`、`DataCrossValidatorTests.ComponentParameterRules_Mutation_UnknownKey_IsRejectedForEveryComponentType`、`World3KelpR116Tests.P20_IsImplemented_TangleKelpData_ReanimBlinkPlacementAndComponent`，均为 actor/component 参数，不是本任务文件；共享树里 `TacoRewardR141Tests` 20/20 通过）。为排除并发改动干扰，用 **HEAD(3ffee89) archive + 仅本任务 15 个改动/新增文件** 的干净快照（assets_local 以 junction 挂已有原版资源）复跑：**1720 passed / 0 failed**，日志 `core-tests-clean.log`。共享树被 Actors WIP 打断时的编译失败记录保留为 `core-tests-after-concurrent-actors-fail.log`——不是本任务的代码结果。lead 合并前应在 Actors 收尾后重跑一次全量。

### 4.1 Core 新测试（`TacoRewardR141Tests`，20 项，全过）

- taco 默认值全表（drop/award/pickup/collect/art/button/action/intro）：`TacoRewardKind_DefaultsReproduceOriginalCoinAndAwardGeometryWithoutLevelId`；其它 kind 的 301 默认不回归。
- Loader：最小 `{kind:"taco"}` 可加载；显式字段可加载；taco+seeds 拒（`$.reward.seeds`）；taco+非 openStore / storeIntro≠601 拒；未 openStore 配 awardStoreIntro / 越界拒。
- 规则：`GrantsMagicTacoReward`（含大小写/空白/null/已完成）、`ShouldOpenStoreIntro`（target 35 才开、非 35 不开、legacy target0→当前 Level）、`IsRedeemDialog(603)`、`OpensHatchOnDialog(303/606/2601)`。
- 数值：`DiamondCoinValue==100 == CoinRules.GetCoinValue(Diamond)`、`GetMoneyString(100)=="$1000"`、wallet clamp。
- 运动：FROM_PRESENT 80 tick 到 Collect，`y=505−100(1−0.95^80)`；Collected 1/21 到 bank、`<12` 记分、scale/alpha 公式与 floor。

### 4.2 真实窗口探针（`R141TacoRewardProbe`，EN/ZH 各 55 pass）

注意：4-4 仍 v2，**不改任何发布 JSON**；探针在内存里把已实现 v3 的关卡（3-4）的 `definition.NextLevel="4-5"`、`definition.Reward=new LevelRewardDefinition{Kind="taco"}`，走真实 `LevelScene`、真实 chooser/intro/ready 到 Battle，再走真实 runtime/award/store/selector。

已验证的断言（详细值见 `probe-en.log` / `probe-zh-Hans.log` 每条 `R141 TACO PASS`）：

1. 资源：`Taco.png` 80×80 可加载；文件 8080 B + sha256 精确等于源 EN 资产；`LevelLocalization` 精确解析 FOUND_TACO/TACO/TACO_DESCRIPTION/CONTINUE 的 EN/ZH 值。
2. 内存数据：`ReferenceEquals(rt.Definition.Reward, definition.Reward)`，defaults 全部正确；4-4 未改。
3. `StartLevelAwardForTest(400,240)`：kind=taco、seed=""；落定 60 tick；`LevelAwardVisualRect`=(399,255,80,80) 等（coin 原点 x,y；offset 40/40）；pickup=(439,235)=coin+(40,−20)、centre=(439,295)=coin+(40,+40)。
4. 点击/Collect：cues=[sfx:tap2.ogg, win]，**无 seedlift**；600 tick 白场 → Won。
5. profile 落盘：Level 34→35、nextId="4-5"、Unlocks 20→20（无新增）、`NeedsMagicTacoReward=true`、`MagicTacoRewardLevel=35`、`AdventureFinished=false`。
6. AwardScreen：ticks 220，layer visible/fade hidden；三行文案和按钮 EN/ZH 精确等于资源；截图 `r141-taco-{en,zh}_02_taco_award_screen_*.png`；`360,160` 区域 2933 个不透明像素与 `Taco.png` 逐像素 **0 bad**。
7. 真鼠标点 CONTINUE（(324,500,156,42) 中心）→ `scene.AwardStoreOverlay` 是真实 StoreScreenOverlay：`IntroMode=true, IntroDialogIndex=601, DavePhase=Entering, hatch closed, buttons locked, msg=-1`；无立即 next-level。
8. `DevAdvanceTicks(200)`→msg 601（EN raw 含 `MAGIC TACO`；ZH `魔法零件`，bubble click-to-continue，hatch closed/locked）；602 仍 flag=true、无币；**603**：盘上 flag=false/target=0（立即 Save）、`TacoDiamondActive=true, Age=0, Pos=(65,505), Scale=1, reanim ready, _sndTacoDiamond!=null`、`PaidCount=0`，profile/disk Coins 仍=30（不是立即加）。
9. 604..606：trace `[601,602,603,604,605,606]`，606 hatchTicks=150/open/locked；下一 click → msg −1、bubble false、hatch 仍 150、仍 locked（等 timer）。
10. 60 tick 后：age60、未 collected、pos=(65,409.6069)=`505−100(1−.95^60)`、coins 仍 30；再 20 tick：age80、collected、alpha 0.35、paid 0、coins 仍 30；循环至 paid：flightTicks=82、PaidCount=1、Coins=130、earned 30→130、State.Coins==profile==disk。截图 `04_store_603_diamond_flight.png` 可见钻石 reanim（在 Dave 附近位置）。
11. 再 200 tick：hatch=0/open、unlocked、`IsInteractive=true`；点 Back：overlay 释放、`_awardNextLevelRequested=true`、`_awardNextLevelId="4-5"`、`_awardSavedLevel=35`；盘上 flag=false、Coins=130、Level=35。
12. **重放防重**：新建同 bundle 的真实 Store overlay（Intro 601，Profile=已清 flag 盘档）→ 601..603：`TacoDiamondActive=false, PaidCount=0, Coins=130`；到 606 仍开 hatch（80 tick 后=70）但 `TacoDiamondAge==-1`、未付费。
13. **Selector 恢复入口**：独立 profile（Level=35、AdventureFinished=false、Coins=1000、flag=true、target=35）；真实 `MainMenu.tscn` → Idle（83 帧）；调用 `OnAdventurePressed` 后 `_Process` 自然走 450 tick（**271 帧**，没有手动加速）→ 出现 `MagicTacoStoreOverlay`（IntroDialogIndex 601、Profile.Level 35、flag 仍 true、phase Idle、requestedLevel 解析为 4-5）；此前 `StartupTransition.IsTransitioning=false/Pending=null`（没有提前 RequestBattle）。`DevAdvanceTicks(200)`→601；Advance→603：盘 flag=false/target=0、币 active age0 pos 65,505、Coins 仍 1000；继续到 `IsInteractive`：paid=1、Coins=1100、earned=1100（只一次）；点 Back → overlay 清、`StartupTransition.IsTransitioning=true`、`PendingLevelId="4-5"`、盘 coins=1100/flag=false。
14. Normalize：flag=true,target=0 → target=35；flag=false,target=35 → target=0。

### 4.3 自攻清单（制作后）

- **资料对照**：逐条把 [S] 的 14 处（§1 表）对到实现；把 AwardScreen 的 aLevel35 分支与 CONTINUE label 补进数据默认（J 卡原来只有 GameSelector 一侧）；补 606 hatch；补 tap2-only；把 [O] 资产/文案 shas 记下。
- **不是只跑函数**：真实 `LevelScene`×2（Award 流程/selector 恢复），真实窗口 800x600 截图 + 逐像素；EN+ZH；真实鼠标点击 CONTINUE/Back。非自测：Core 全量。
- **新方法找错**：① 用 3-4 代替 4-4（只换内存数据），如实现里有关卡 id 分支必失败；② 把 Taco 只当展示/只当 seed 会挂的断言：`GetUnlockIds().Count==0`、`Unlocks 20→20`；③ 检查“603 就加钱”错误：603 时 Coins 不动，age80 时仍不动，Score 后 +100；④ 重开 601..606 确认不双发；⑤ R132 回归跑 shared Store/Dave 逻辑（58/0）。

## 5. 未完成 / 未证 / 边界（如实）

1. **[O] 1.0.0.1051 exe 函数级反编译**：本子任务未新定位，仅 [S] + [O] 资产/文案。不能宣称原版 exe 函数已证实（J 裁决同样 UNVERIFIED）。
2. **16:9 双窗**：未在 1280×720 重拍 Taco；新增均为既有 800×600 舞台坐标，无 screen-pixel 逻辑。lead 可在 4-4 迁完/双窗探针里补拍。
3. **已通关冒险后的重玩奖励替换/无 AwardScreen**：这是既有全局缺口（所有奖励）；本任务只加 taco 的防重发（603 需 flag、grant 需 !previousFinished），没有实现 `HasFinishedAdventure → COIN_AWARD_MONEY_BAG` 或非 note 关不显示 AwardScreen。4-4 首轮流程不受影响。
4. **Store 钻石 reanim 随机相位/速率**：原版 `RandRangeFloat(0,.99)` / `RandRangeFloat(50,80)`；selector/store 无共享 board RNG，实现用 phase 0 / 65fps（在范围内）。运动/缩放/alpha 常量/公式按源。
5. **SOUND_DIAMOND**：用工程现有 `chime.ogg` stand-in（r66 起、见 `LevelRuntime.Coins.cs:496` 注释）；未换原版字节。
6. **CN Taco.png**：本地 CN 目录未找到，CN 走 EN 原图（CN 文案已用原版）。
7. **真实 4-4 全关/最后一僵尸掉落**未跑（4-4 仍 v2）；`StartLevelAwardForTest` 用同一通用 BeginLevelAward；lead 迁 4-4 后建议跑真实 final-wave→COIN_TACO→Award→store→4-5（并补 16:9）。
8. Store 601..606 每句 Dave 语音未逐句复核；沿用既有语音 picker + 原字符串（EN/ZH keys 均在原 LawnStrings）。

## 6. 迁移 4-4.json 的契约（lead 用）

- 最小：`"reward": { "kind": "taco" }`（默认已含 drop/award/CONTINUE/openStore/601/Taco.png@160）。
- 可显式：`awardAction:"openStore"`, `awardStoreIntro:601`, `awardButtonLabelKey:"CONTINUE_BUTTON"`, `awardTitleKey:"FOUND_TACO"`, `awardNameKey:"TACO"`, `awardDescriptionKey:"TACO_DESCRIPTION"`, `awardArt:"Taco.png"`, `awardArtY:160`。
- **不要写 seeds**（验证器拒绝）；`unlockIds` 空。4-4 仍要按 v3 迁移（schemaVersion 3 + capabilities.levelScene + intro 等，由 lead 做）；本任务没有改任何 JSON。
- 资源：`assets_local/generated/startup_slice/images/Taco.png` 必须存在（sha256 `90C625B6…46EF`）。

## 7. 补测 r150：真实 4-4 → 4-5 端到端（lead 迁 4-4 v3 后，2026-12-23）

- 探针：`src/Dev/R150TacoEndToEndProbe.cs` / `.tscn`；真实窗口 **800×600 EN，seed=20261213**；日志 `work/w4-research/taco-reward-r141/e2e/probe-e2e.log`；**34 PASS / 0 FAIL，exit 0**；8 张截图同目录 `r150-44-e2e_*.png`（01 4-4 final wave living、02 COIN_TACO landed、03 FOUND_TACO AwardScreen、04 store 601、05 diamond scored、06 4-5 intro、07 4-5 ScaryPotter stage0、08 4-5 SPLIT_PEA AwardScreen）。
- 用**真实 shipped 4-4.json**（未改任何数据；profile Level=34、AdventureFinished=false、all plant unlocks、seed 20261213）走真实 LevelScene：Intro→chooser（6 picks: PEASHOOTER/SUNFLOWER/WALL_NUT/LILY_PAD/SEA_SHROOM/TORCHWOOD）→Battle（timeline 9780、6 cards、20 waves）→用 wave 状态直接触发第 20 波（index19）→PendingWaveSpawn 全释放（15 living：Z_15/Z_02/Z_04/Z_01/Z_17）→`KillActorWithLoot` 除最后一只外全灭 → 最后一只也 `KillActorWithLoot` → **COIN_TACO 在最后僵尸 rect 中心掉出**（pos=(860.452,240) = tracked+40,+20；kind=taco、seed=""）。
- COIN_TACO 落地 52 tick：80×80 at coin origin (712,258)、hit=(712,258,80,80)、pickup (752,238)、collect centre (752,298)；**真实鼠标点中心** → collecting，cues=[coin_collected, sfx:tap2.ogg, win]（无 seedlift）→ 600 tick 白场 → Won。
- 落盘：Level 35、NeedsMagicTacoReward=true、MagicTacoRewardLevel=35、AdventureFinished=false、coins=31（4-4 的 mower payout）、earned=31、Unlocks 不增（all unlocks 数不变）。
- AwardScreen（220 tick 后）：layer 可见/fade 隐藏；EN title/name/desc/button 精确；real click CONTINUE → 真实 AwardStoreOverlay，IntroMode/IntroDialogIndex=601、Profile.Level 35、flag true、`_awardNextLevelRequested=false`。
- Store：`DevAdvanceTicks(200)`→601（raw `YOU FOUND MY MAGIC TACO!! {SCREAM2}`，hatch closed/locked）；603：flag/target 清盘、active diamond age0 pos(65,505)、coins 仍 31、paid 0；604..606 trace `[601,602,603,604,605,606]`，606 hatch 150；606 后点击结束对话，循环到 paying：paid=1、coins=31→131、earned 31→131、IsInteractive=true。
- 点 Back：**未设 selfTest** → `_awardNextLevelRequested=true`、`_awardNextLevelId="4-5"`、StartupTransition.IsTransitioning=true、PendingLevelId="4-5"；盘上 flag=false、coins=131、Level=35。
- 真实 `ChangeSceneToFile(LevelSceneRoute.ScenePath)`：root 级 observer 在第 34 帧看到新 CurrentScene=LevelScene，`_runtime.Definition.Id=="4-5"`、phase=Intro；等真实 fade-in 到 Idle（30 帧）后冻结时钟（4-5 timeline=550）。
- 4-5 启动：v3 night、ScaryPotter active、MinigameMode=scary_potter、stage0 **15 pots**、Dave variants 含 2500、background2/HOUSE；profile 仍 Level 35、flag=false、target=0、coins=131（进入 4-5 不再加钻石）。
- 4-5 Dave 2500：真实 intro 点击推进，trace **`[2500,2501,2502]`** → Battle，**BattleStartTick=9050**；Battle start：stage0 15 pots、seed bank 隐藏（Y=−87、1 张 CHERRYBOMB、sun=0）、6 mowers idle。
- 4-5 全 3 阶段真实 ScaryPotter 打完（ops: ScaryPotterOpenPot × all、zombie damage、Dave 2700/2800 dialogue clicks；1401 loop）：stage=2、pots=0、zombies=0、最终 **SPLIT_PEA** seed award → Won、AwardScreen 标题 NEW PLANT / Split Pea / NEXT LEVEL（截图 08）。
- 4-5 结束后：**Level 36**、flag=false、target=0、AdventureFinished=false；`rt.DiamondsCollected==0`、`after.Coins==131+rt.CoinsCollected(40)==171`、earned 131→171（+40 = 6 mower×5=30 + 4-5 loot 10）、`rt.WalletCoins==after.Coins`，没有 +100 钻石；`AwardStoreOverlay==null`、无 taco 601 重触发；4-5 reward=seed SPLIT_PEA、next=4-6。
- 本轮对**游戏代码**无改动；只写 E2E 探针（并修了探针自身两处循环：Dave leaving 时不可只调 HandleBattleClick、Collect 中不可重复 CollectLevelAward），跑完 **Core 1733 passed / 0 failed**（`core-tests-after-44-migration.log`；与 lead 的 1733 口径一致）、build 0 errors。lead 的 4-4 v3 迁移/4-5 ScaryPotter 流程在真实窗口中未被破坏。

