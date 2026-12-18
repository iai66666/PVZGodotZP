# 疯狂戴夫（Crazy Dave）开场 / 互动教程 / 卡槽升级推销（r67）

本文件描述 r67 加入的关卡开场 Crazy Dave 子系统。全部由关卡 JSON 驱动，运行时代码不按关卡 id 分支。

## 1. 数据（src/Data/Levels/*.json → `dave` 塊）

```json
"dave": {
  "musicTrack": "crazy_dave",
  "nonScrollingCutscene": false,
  "variants": [
    {
      "id": "upsell-tier7",
      "when": { "firstAdventure": true, "purchasesEquals": 0, "minCoins": 75, "maxDeclines": 1 },
      "startKey": 1501,
      "onStart": [],
      "hooks": [ { "key": 1503, "trigger": "enter", "actions": ["offerUpgrade:tier7"] } ],
      "preseed": [ { "seedId": "PEASHOOTER", "column": 5, "row": 1 } ]
    }
  ],
  "upgradeOffers": [ { "id": "tier7", "costTier": 0, "yesKey": 1510, "noKey": 1520 } ],
  "shovelTutorial": {
    "id": "shovel_clear", "pickupState": 15, "digState": 16, "keepDiggingState": 17,
    "completedState": 18, "rewindTimelineTick": 1500, "targetSeedId": "PEASHOOTER",
    "pickupAdviceKey": "ADVICE_CLICK_SHOVEL", "digAdviceKey": "ADVICE_CLICK_PLANT",
    "keepDiggingAdviceKey": "ADVICE_KEEP_DIGGING"
  },
  "moreSun": {
    "enabled": true, "firstAdventureOnly": true, "minWaveExclusive": 4, "slotIndex": 1,
    "seedId": "SUNFLOWER", "triggerBelowCount": 3, "targetCount": 3, "timerTicks": 500,
    "startAdviceKey": "ADVICE_PLANT_SUNFLOWER4", "finishedAdviceKey": "ADVICE_PLANT_SUNFLOWER5",
    "arrowTexture": "DownArrow.png"
  }
}
```

- `variants` 顺序求值，第一个 `when` 匹配的生效（`when` 省略 = 恒真）。条件为 AND：`firstAdventure`（= !UserProfile.AdventureFinished）、`purchasesEquals`、`minCoins`（内部金币单位）、`maxDeclines`（`DidntPurchasePacketUpgrade <= value`；原版 < 2 → 1）、`afterEvent`（运行时事件，如 `tutorialCompleted:shovel_clear`）。
- 命中变体后：`onStart` 动作 + `preseed` 预种植物；`startKey` 为数字 `CRAZY_DAVE_<n>` 起点。后续逐句 n+1 查本地化表，查不到即 `DaveLeave`（原版 `AdvanceCrazyDaveText`）。
- `hooks[].trigger`：`enter` = 消息刚成为当前句时；`advance` = 玩家点击/空格试图从该句继续时（可拦截，如 2406 → 开始铲子教学并离开，2410 绝不会由 2406 自然续出）。
- 动作：`showBowlingLine`、`enableGraves`、`leave`、`beginTutorial:<id>`、`offerUpgrade:<offerId>`。
- 没有任何 `dave` 块的关卡：1-1、1-2（首轮/重玩都无）、2-10（豁免）；1-3/1-4/1-6/1-7 只有 `moreSun`（没有 Dave 气泡）。

### 当前关卡配置

| 关卡 | 变体 / 行为 |
|---|---|
| 1-3, 1-4, 1-6, 1-7 | 仅 moreSun（首轮，第 5 波已出后一次/每进程）；无 Dave 气泡 |
| 1-5 | `shovel-first` (firstAdventure): 2400..2406 + preseed (5,1),(7,2),(6,3) Peashooter；2406 advance → 15；完成 → 1500 回带 + `shovel-resume` 2410..2415；`replay` (after finished adventure): 2411..2415 + onStart showBowlingLine。非滚动、无 Ready、crazy_dave 主题曲、`showShovelInIntro` |
| 2-1 / 2-2 | 首轮：201..207 / 1401..1402 |
| 2-3, 2-4 | 首轮 + Purchases=0 + coins≥75 + declined≤1：1501..1503 →(YES 1510..1511 / NO 1520) |
| 2-5 | 任意轮：401..406；405 SHOW_HAMMER 手部挂件（仅表演）；406 进入时 enableGraves（此前墓碑保持禁用/不升）；非滚动、无 Ready、crazy_dave；无 GOTY Whack 种子教学 |
| 2-6..2-9 | 首轮先 tier1（同 2-3），不满足再 tier2：Purchases=1 + coins≥500 + declined≤1 → 1551..1553 →(YES 1560 / NO 1570) |
| 2-10 | 无 Dave |

## 2. 时间线 / 冻结

- 原版 `mCrazyDaveTime = 4000 - 1500 = 2500`：存在开场 Dave 变体时，所有 cutscene 基准边界 +2500（相机、chooser slide、sod、墓碑、推车、Ready、战斗开始）。`LevelRuntime.EffectiveCutsceneTick = TimelineTick - DaveShiftTicks` 给基础相机/chooser 轨道使用。无变体（如 2-1 重玩，2-3 钱不足）shift=0，走原时间线。
- Intro 100Hz：t==2000 `CrazyDaveEnter`（anim_enter once → anim_idle loop）；t==2750 开始 `startKey`。每句停留等待输入；此时（及铲子教学 15–17 与 modal 等待时）`TimelineTick` 不增加（`DaveTimelineFrozen`）；Dave 自己的动画/眨眼仍按 tick 推进。暂停（`_paused`）时 `Advance` 不调用 → 时间线/动画都冻结，恢复不重播。
- 非滚动关（`nonScrollingCutscene`，1-5/2-5）：无变体时相机恒 0；t==4000 直接跳到 `6000+2500=8500`，再 550 mower → 9050 进战斗（原版 `IsNonScrollingCutscene`）。滚动关（2-1..2-9 其他）：无跳转；2-1 首轮战斗 11880 = 6000+2500+550+1000+1830。
- 音乐：有 Dave 变体 → `crazy_dave`（loop 0，from start）；无变体 → JSON 的 `intro.music`。`music.fadeOutStartTick` 在 Dave 激活时 +2500（2-1 等 7550→10050 = Ready 开始）；1-5/2-5 JSON 为 -1（非滚动跳过早于淡出点，原版也不会触发 4000 的 -2000 淡出）；1-5/2-5 自然结束对话时 `StopMusic(0.05s)`。
- 有 Dave 时 `HouseLabelAlpha=0`（原版 mCrazyDaveTime>0 不显示 PLAYERS_HOUSE）。

## 3. 表现（LevelScene.Dave.cs）

- 气泡：`Store_SpeechBubble2.png` at (285,20)；文本矩形 (310,26,233,144)，BrianneTod16 / CN small font，黑色，自动换行+水平垂直居中，保留手工换行；继续提示仅当无 `{NO_CLICK}`：EN `click to continue` / CN `点击继续`，Pico129/CN small font，基线 (424,160)。`{SHAKE}` 显示时 rect 按 tick 0/1px 抖动并去 tag；所有 `{...}` 控制词不绘制。
- Dave：完整 CrazyDave reanim at (0,0)；`AutoAdvance=false`，每帧从 runtime 的 100Hz 光标 `SeekFramePosition`（光标推进/循环匹配 Reanimation::Update）。嘴型：仅 Idling/HandingIdling 时按最后一句的 `{MOUTH_*}` 用 `SetTrackImageOverride("Dave_mouths", IMAGE_REANIM_CRAZYDAVE_MOUTH1/5/4/6)`。
- 眨眼：第二个 CrazyDave ReanimPlayer `anim_blink` (148..153) 15fps，`AttachInline(host,"Dave_head")`，激活时 host 隐藏 `Dave_eye`，~40 ticks 后 detach/恢复。计数器 400..800 ticks，使用独立 Mt19937（不扰动共享棋盘 RNG）。
- 手部挂件：`AttachInline` 到 `Dave_handinghand`（base frame = anim_idle_handing.start）。Wallnut: anim_idle 12fps loop，offset (100,393), scale1.2。Hammer: anim_whack_zombie once-and-hold 末尾帧，offset (62,445), scale1.5。
- 语音：DaveRules 的六族 12 个文件，3 变体族用独立 `DaveVoicePicker` 不连续重复；每句串号变化时播放/静音；专用 `DaveVoicePlayer`（Sfx bus）由 LevelScene 持有。`LevelAudioBridge.CueLog` 记录 `dave_voice:<file>`。
- 教学 Advice：项目风格黑色半透明横幅 (0,400,800,105)，浅黄描边字居中（多行 0.62x，单行 0.8x）；向下箭头 = DownArrow.png，颜色 (1,0.9,0.4)，bob 0..10px/40ticks：MoreSun 指向 slot1 卡片（card.x+25, card.y+80+bob）；铲子 state15 指向铲子按钮下方 (center, rect.bottom+15+bob)。铲子教学期间顶部 (609,0) 绘制 ShovelBank/Shovel（intro HUD），state15 铲子按 `GetFlashingColor(mainCounter,75)` 灰色闪烁；拾铲后鼠标处显示 Shovel.png 光标，可对预种植物点击铲除。
- Upsell modal：原生 LawnDialog 边框（413x310 at (313,276)，默认居中 +120,+130），金色标题 `$750`/`$5000`/`$1000`…（`CoinRules.GetMoneyString`），正文 `UPGRADE_DIALOG_BODY` 的 `{SLOTS}`=`Purchases+7`，原生石按钮 YES/NO（`DIALOG_BUTTON_YES/NO`）。模态等待时点击不推进/flout；YES/NO 仅按钮命中。
- 层级：气泡层 z59 屏幕坐标（不随相机），Dave/挂件同样屏幕空间；Advice 在 OverlayLayer z60（Dave 之上）；modal 在 overlay；暂停菜单 z70+ 之上。

### r113 16:9 左锚

- `SyncDaveViews` 每帧把 `_daveActorLayer.Position=(-WsOffsetX,0)`：CrazyDave host + 眨眼 + 内联 Wallnut/Hammer 挂件一起回到逻辑屏幕 x=0；16:9 O=133，4:3 O=0。
- 所有对话气泡（任意句子/说话风格/CN EN/点击提示）画在 `bubbleX=285−O`（逻辑屏幕仍 285..565）；两种 advice band 的文字 ink 也平移 −O（逻辑中心≈原 4:3 屏幕位置），底条仍跨满可见宽；箭头指针本来已随左 HUD 左锚。全屏居中 upsell modal 保持原居中。
- 真窗测量与截图见 [LEVEL_FEEL_R113.md](LEVEL_FEEL_R113.md) 与 work/r113-level-feel/REPORT.md。

## 4. 输入与存档

- Intro：左键任意位置，或（Dave 对话激活时）空格/回车 → `AdvanceDaveDialogue()`；Esc（当 Dave 或教学活跃）→ 打开暂停菜单；铲子教学 15..17 的鼠标交给铲子按钮/棋盘（右键落铲；state16 落空回到15）；模态等待时只有 YES/NO 按钮有效；其他按键不穿透。**r111 起空格/回车不再跳过无对话的 Intro、LawnLay、ReadySetPlant 动画**（这两支原为调试/测试加速，并非原版按键绑定；测试/截图探针请显式调用 `runtime.SkipIntro()` / `runtime.SeekTo()`，API 保留）。战斗中空格仍打开 GAME PAUSED（原行为）；选卡仍为鼠标操作（`SeedChooserScreen::KeyDown` 无空格/回车确认）。
- `LevelRuntime.AnswerDaveUpgrade(bool yes)`：YES → `_daveCoins -= cost; _davePurchases++`；NO → `_daveDeclines++`；切到 yesKey/noKey；触发 `DaveUpgradeAnswered(DaveUpgradeResult)`。LevelScene 订阅后用 `UserProfileStore.LoadOrCreate()` → `TrySpendCoins(profile,cost)` + `Purchases++`（YES）或 `DidntPurchasePacketUpgrade++`（NO）→ `UserProfileStore.Save(profile)`。`BankSlotCount()` 在本次游戏内按 `DavePurchases - DaveStartingPurchases` 立即加宽。
- 开发/探针 API：`SeekTo()` 在 Dave 消息/教学冻结点会自动 `DevSkipDaveToIdle()`；`DevSkipDaveToIdle()`、`DevCompleteDaveShovelTutorial()`、`DevSetDaveTutorialState(15..18 或 9..12)`、`DevSetDaveMessage(index)`；`LevelRuntime.DevResetMoreSunAdviceOnce()`；测试文本 resolver `DaveSetTextResolver`。`chooserProfile == null` 的旧直接运行时探针视为无档案 harness：Dave 关闭（仅旧战斗回归用）。

## 5. 本地化 / 资产

- 源：EN 1.0.0.1051 `main.pak` 解包（work/pvz_research/asset-pipeline/en）与 CN 安装。
- `reanim/json/CrazyDave.json`（EN decoded）+ 48 图像。`CrazyDave_body1.jpg` 是无 alpha 的 RGB，原版配套 `CrazyDave_body1_.png` 为灰度 alpha 蒙版；导入脚本合成 RGBA `CrazyDave_body1.png` 并把 JSON 的 BODY1 指向它（否则会画出黑色矩形）。
- `images/Store_SpeechBubble2.png`(280x183)、`sounds/crazydave*.ogg` x12（BGM `crazy_dave.ogg` 已有）。
- `text/LawnStrings_en.json` 合并 190 个 EN 键（CRAZY_DAVE_ 全部 175、ADVICE_/UPGRADE_/DIALOG_BUTTON_/CLICK_TO_CONTINUE…）。
- CN `cn_shared/strings/LawnStrings.json` 原生成件 1552/1553、2411–2414、604/605 被旧 parser 吞掉/粘连，修复脚本按 [KEY] 行边界重切，仅更新这些 CRAZY_DAVE_*（8 个修复，补回 4 个缺失 key，最终 CN 也有 175 个数字 key）。
- 可重放脚本：`work/r67-dave/scripts/import_dave_assets.py <project>`、`repair_cn_dave_strings.py <project>`、`apply_dave_level_data.py <project>`。
