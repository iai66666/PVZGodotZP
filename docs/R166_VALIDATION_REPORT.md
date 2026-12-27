# R166 三模式原版解锁链 + 原版未解锁反馈 验收报告

最终代码：f455c21 + R166 提交（见 git log）。干净 APPDATA 1-1 selftest 239/0；R165_MENU_SELFTEST 161/0；3-2/4-6 LevelRuntime selftest 各18/0；build 0 errors。

## 修复
- R165 的"新档三模式全开"范围例外已结束。恢复原版 GameSelector SyncProfile: HasFinishedAdventure→三模式全开；三独立 flag mHasUnlockedMinigames/Puzzle/Survival。
- 原版进度解锁：3-2 (index22) first-time Adventure _waveIndex>5 时，在 DropLootPiece 的 Rand(30000) 之前掉一次 COIN_PRESENT_MINIGAMES 礼盒并 return（不消耗普通 roll）；拾取后只置 HasUnlockedMinigames。4-6 (index36) 同于是 COIN_PRESENT_PUZZLE_MODE → HasUnlockedPuzzleMode。Survival 原版无 spawn 礼盒，通关冒险三 flag 全开。礼盒可见（Present.png/CoinSprite 复用）可点，拾取才解锁并持久化（晚1tick≤10ms，走 Collected→UpdateCoins→resolve）。
- UserProfile 新增 HasUnlockedMinigames/HasUnlockedPuzzleMode/HasUnlockedSurvivalMode；Clone/Save/Normalize；旧 Unlocks token (MINIGAMES/PUZZLE/SURVIVAL 别名) 提升, 普通种子 token 不解锁。
- ApplyProfileModeLocks 恢复：AdventureFinished || 对应 flag || 旧 token；未解锁石为原版灰128外观、不可进 ChallengeMenu。
- 未解锁点击反馈：原 Toast 删除，不额外 PlayClick；按下保持原版 4模式 SOUND_GRAVEBUTTON。弹新 ModeLockedDialog: 原版 dialog tiles/Dwarven24+15/绿OK；标题 MODE_LOCKED「未解锁！」；正文 MINIGAME_LOCKED_MESSAGE「进行更多新冒险来解锁迷你游戏。」/ PUZZLE 「…解谜模式。」/ SURVIVAL「…生存模式。」；底部一个 DIALOG_BUTTON_OK「确定」。EN/CN ×4:3/16:9 都验；外点不穿透、OK 关闭、Escape/Space 关闭。legacy MainMenuScreen 同样走模态（按 profile 语言）。
- 状态持久化、重新打开菜单锁定外观/解锁正确；finished legacy profile三开，legacy tokens 正确。

## 独立复核
r166-verify 通过：自建 fresh fixture + 真窗(800x600,1066x600) postmessage；3-2真窗 present spawn(tick/wave6 rand30000=NONE)→点击礼盒→MODE UNLOCKED→只 Minigames unlocked→重开仅mini亮→可进page minigames；4-6同理→只 Puzzle。全部日志0 ERROR/Exception；无源码改动。
非阻断差异 (披露)：未接原版拾取后的UNLOCKED_* tall advice/FOLEY_ART_CHALLENGE；Esc/小键盘Enter关闭比原版footer-only略宽；flag写入晚≤10ms；未自然打穿5-10（静态 UnlockAll+finished fixture已验证）；legacy MainMenu静态复核。

## 证据
docs/evidence/R166/{mode_unlock,independent_verify}/ README/截图/日志/sha。
