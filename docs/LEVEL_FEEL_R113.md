# r113 — 关卡体验优化：时缓 30 TPS / 波次右入口淡入 / 戴夫 16:9 左锚

> 用户要求的体验优化（非原版还原）：① 时缓慢一点改为约 30 TPS；② 16:9 时只给波生成器从右侧入口刷出的僵尸加 30 tick 透明度 0→1；③ 16:9 时 Dave 头像 / 对话气泡 / advice 文字 / 指针按左侧 HUD 向左适配。4:3 全部保持原样。无 levelID 特判，不新增素材。
>
> **r138 更新**：Tab 现在是三态速度循环 100 → 30 → 200 → 100 TPS（第 1 次 `Engine.TimeScale=0.3`，第 2 次 `=2.0`，第 3 次回 `1.0`）；暂停/模态挂起为 1.0 并保留所选档，恢复回原档（0.3 或 2.0）；离开 Battle / 重开 / 离开关卡重置 1.0。详见 `docs/SPEED_CYCLE_R138.md`。下文 §1 为 r113 原始时缓记录，其二态描述以本条为准。

## 1. 时缓：Engine.TimeScale 0.1 → 0.3（约 30 TPS）

- 唯一慢动作常量：`LevelScene.SlowModeTimeScale = 0.3f`（`src/Level/LevelScene.SettingsR109.cs`）。
- 正常：`Engine.TimeScale=1.0`，固定 100 Hz 模拟约 **100 TPS**，渲染 FPS 仍由所选上限 / vsync 决定。
- 真实 Tab 第 1 档（Slow 30 TPS）：`Engine.TimeScale=0.3` → 固定 100 Hz 模拟约 **30 TPS**（`normalTps × 0.3`）；渲染循环照常，不是渲染降到 30 FPS。
- r138 第 2 档（Fast 200 TPS）：`Engine.TimeScale=2.0` → 约 **200 TPS**；第 3 次 Tab 回 Normal/1.0 约 100 TPS。
- 暂停菜单 / 对话框：挂起为 1.0（暂停内 tick 冻结为 0），所选档位保留；恢复后回到 0.3（Slow）或 2.0（Fast）。
- 离开战斗阶段 / 重开 / 离开关卡：恢复 1.0 并清空状态（r138 三档循环）。
- 性能显示 `FPS:` / `TPS:` 的计数算法没有改，仍统计 `LevelRuntime.Advance` 实际执行的 100 Hz tick，所以真窗实测随 0.3 显示约 30（不是伪造/倍率）。
- 同步更新：`docs/PERFORMANCE_DISPLAY_R111.md` 的口径；R109 / R111 探针中的旧 0.1 / 10 TPS 期望与时间窗口（含暂停恢复 ~6 ticks / 20 帧、实时 slowTps 18..42、R111 overlay 19..43 等）；`capabilities.json` 的 `hotkeys_and_slowmo` / `fps_limit_and_stats_overlay`。

## 2. 波生成器 16:9 右侧入口：30 个 100 Hz tick 淡入

### 2.1 规则 / 适用范围

- 纯规则 `src/Actors/WaveSpawnFadeRules.cs`：`DurationTicks=30`、`TickRateHz=100`、`NormalDurationSeconds=0.3`；`AlphaAt(elapsed)` = 0 (0) → elapsed/30 (1..29) → 1 (≥30)；`IsActiveAt` 仅 0..29。
- **资格**：仅 `LevelRuntime.SpawnWave` 的波生成器请求带 `ActorSpawnRequest.WaveEntranceFade=true`。同一条请求仍保留 `RollInitializeSpawnX=true` 的右侧入口 X 生成（mPosX = 780+Rand(40)，旗帜波 +40）；**没有任何** RNG、X/Y、tick 时序、碰撞/判定/血量的变化。
- **16:9 闸门**：`LevelScene` 每帧把实际宽舞台 `WsOffsetX = WidescreenLayout.ContentOffset(visible).X > 0.01` 写入 `ActorSceneBridge.WidescreenStageActive`。`O=0`（4:3 800×600 以及 wide=OFF）时 bridge 不启动 fade，所有僵尸仍是原来的 alpha 1 即现。只看真实可见宽舞台，不只看设置位。
- **4:3 保持原样**：请求虽然带资格位，但 wide 闸门关闭 → 不进入 fade（`WaveSpawnFadeActive=false`，alpha=1）；16:9 专属，非原版。
- **只有右侧波生成器**：预览/街道（`IsPreview`）、教程/Intro10（独立场景直接 Spawn）、whack-a-zombie（`UpdateWhackWaves`，`RollInitializeSpawnX:true`）、墓碑出土（`SpawnZombiesFromGraves`，`RollInitializeSpawnX:true`）、戴夫/ dancers 召唤（`SpawnSummonedZombie`）、显式 Spawn 都不带 `WaveEntranceFade`，因此不淡入；bridge 还拒绝 `IsPreview` 请求。
- **r109 staged 错峰**：触发 tick 仍预创建整波（隐藏、不 Tick、无影子、不进快照）；staged follower 的 `BeginWaveSpawnFade()` 只在 `ReleaseStagedActor` 时调用，释放 tick 为 elapsed 0 / alpha 0，触发 tick 不消耗 fade。非 staged 的首只在触发 tick 立刻 alpha 0。
- **只跟 sim tick**：`Actor.Tick` / `Actor.Tick(host)` 每次固定 100 Hz 模拟步进 `AdvanceWaveSpawnFadeTick()`；`_Process` 只重新应用当前 alpha，不推进计数。暂停 0 tick → fade 冻结；时缓 0.3 时仍恰好 30 个 sim tick 才到 1（约 1 秒真实时间）。

### 2.2 整只淡入的合成

- `ActorSprite` 分开保存 `_deathAlpha`（原 mZombieFade / corpse fade）与 `_spawnFadeAlpha`（r113），统一输出 `Modulate=(1,1,1,deathAlpha×spawnAlpha)`。这保证 fade 中死亡时两个淡变相乘，既不会把死亡 alpha 覆盖掉，也不会出现半透明尸体复活；fade 不活跃时 `spawnAlpha=1`，旧死亡行为逐值不变。
- 身体 Reanim（其中含头/帽/盔甲/盾/报纸等所有 body tracks）、独立 Head（若有）、旗帜 Companion、内联层都继承 Sprite 的 `Modulate`，所以一起渐显；测试中 cone 盔甲 `anim_cone` 和 flag companion 已核对。
- 僵尸地表影子在独立 `GroundShadowLayer` 绘制，不是 Sprite 子节点：`GroundShadowItem` 增加可选 `Alpha=1`，`ActorSceneBridge.BuildGroundShadowItems` 写入活体 actor 的 `WaveSpawnFadeAlpha`，`DrawZombieShadow` 用 `DrawTextureRect(..., Color(1,1,1,item.Alpha))` 同 alpha 绘制。
- 作为 actor-root sibling 的冰封层（冰前/后）与舞者 spotlight（前/后）也在 `ZombieActor` 中乘同一 fade alpha（当前帧未绘制时不影响）。
- 纯呈现状态：`_waveSpawnFadeTicks` 不写入 `ActorState` / 中途存档 / 摘要 / 快照；读档重放到同一 tick 时由同一波次生成/release 自然重建。

### 2.3 精确 alpha 表（100 Hz sim tick）

| elapsed ticks | 0 | 1 | 5 | 10 | 15 | 20 | 24 | 29 | 30 | 31+ |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| alpha | 0 | 1/30=0.033333 | 5/30=0.166667 | 1/3=0.333333 | 0.5 | 2/3=0.666667 | 0.8 | 29/30=0.966667 | 1 | 1（完成，inactive） |

- 首只（staged 之前）在波触发 tick（1-2 实测 BattleTick=1600，seed12345，X=781，row3）为 elapsed0/alpha0；之后每 Step +1/30，到 +30 为1。
- r109 错峰例（20 tick 间隔，6 只 Z_01/Z_02/Z_03/Z_04/Z_09/Z_06 合成波）：释放 tick 分别 +0,+20,+40,+60,+80,+100；每只在各自释放 tick alpha0，再各自走 30 tick；最后一只在 +130 到1。完整逐 tick CSV 见工作目录 `runs/<tag>/fade_alpha_<tag>.csv`（合成表 + 真实 1-2 表）。

## 3. 16:9 Dave 左锚（−O；4:3 原坐标）

- 统一使用战斗左 HUD 同一 `WsOffsetX = O = max(0,(visibleX−800)/2)`：1280×720 / 1920×1080 宽屏逻辑可见 1066×600 → O=133；4:3 800×600 → O=0。实坐标：`逻辑屏幕 = 内容局部 + (O,0)`。
- **头像 / 挂件**：`LevelScene.Dave.cs` 的 `SyncDaveViews` 每帧设置 `_daveActorLayer.Position=(-O,0)`。该层容纳 CrazyDave host、眨眼 overlay、内联手部挂件（Wallnut/Hammer），所以全部一起回到逻辑屏幕 x=0（原 4:3 同屏位置）；不再随居中根落在 x=O。
- **所有对话气泡**：`DrawDaveBubble` 的 `bubbleX = DaveRules.BubbleX − O`（285−O），气泡贴图、fallback 矩形、文本 rect、点击提示 “click to continue”/“点击继续” 都基于同一 bubbleX。每句/不同长度/说话风格共用该锚；2400、2404、2406 实测同一 rect；CN/EN 都适用。
- **Dave advice 文字**：`DrawDaveAdvice` 的文本 ink x 全部加 `−O`：原屏幕中心 400 → content 400−O；`HINT_STAY`(y527,h55，铲子教学) 与 `TUTORIAL_LATER`(y476,h100，MoreSun 建议) 两种 band 风格都一致。全宽黑色底条保持 `-O..800+O` 横跨整屏（不是内容）。
- **指针**：`DrawDaveArrow` / `DrawDaveShovelArrow` 的箭头中心已按 r104 左锚 HUD 使用 `card.Position.X +25 −O` / `shovel center −O`；它们从 overlay 层（root +O）画出后，逻辑屏幕正好落在左锚后的卡槽 / 铲子按钮中心，与 4:3 同屏 x。
- **保持不变**：`DrawDaveUpsellModal` 等居中模态仍按原居中对话框约定（r108 固定 modal 居中、命中 rect 不变）。本改动只移动 Dave 的出现/建议类呈现，不改变任何命中 API；对话仍是点击任意位置推进。
- 逐窗实测（内容局部 / 逻辑屏幕 x）：

| 窗口 / locale | O | actor layer X | bubble 2400/2404/2406 | HINT_STAY 文字中心(屏) | MoreSun 文字中心(屏) | 铲子箭头屏 x | MoreSun 箭头屏 x |
|---|---:|---:|---|---:|---:|---:|---:|
| 1280×720 zh-Hans | 133 | −133 | (152,20,280,183) → 屏 285..565 | 403.33 | 404.89 | 644.00 | 179.00 |
| 1920×1080 en | 133 | −133 | (152,20,280,183) → 屏 285..565 | 400.00 | 400.00 | 644.00 | 179.00 |
| 800×600 zh-Hans | 0 | 0 | (285,20,280,183) → 屏 285..565 | 403.33 | 404.89 | 644.00 | 179.00 |

> CN 文字 ink 中心略偏 400（约 +3~+5px）是原版字体 ink 左右不对称 / CN cell_w 的原中心，不是 r113 引入；同 locale 的 4:3 与 16:9 逻辑屏幕中心一致（EN 恰为 400.00）。旧 16:9 未左锚时 CN 会是 536.33 / 537.89（= 当前 +133）。

## 4. 证据 / 自动验证入口

- 单元测试：`tests/PVZGodotZP.Core.Tests/WaveSpawnFadeRulesR113Tests.cs`（5 条：30 tick/100 Hz/0.3s、端点/线性/单调/active 区间/时缓不改变计划）。
- 真窗探针：`src/Dev/R113LevelFeelProbe.cs/.tscn`（`--case=slow|fade|dave --tag=... --out=...`；必须真实窗口，headless 直接 abort）。
  - `slow`：真实 LevelScene 1-1、真实 Tab 键；墙钟测 TPS/FPS；暂停/恢复/关闭/离开重置。
  - `fade`：合成 6 种强制波次（ZOMBIE/CONEHEAD/BUCKETHEAD/FLAG/DANCING/NEWSPAPER）逐 tick 实测 132 tick（6 只），检查每只每 tick elapsed/alpha/sprite/body/shadow 完全一致；+ r109 staged 隐藏/释放；并运行真实 shipped 1-2 `LevelScene`，手动 runtime.Step 让 Engine.TimeScale=0（只有 sim tick 能推进），逐 tick 采真实 1-2 首波 31 tick；非 wave（RollInitializeSpawnX 但无 flag）与预览门禁；写 `fade_alpha_<tag>.csv`。
  - `dave`：真实 1-5 首通（shovel-first）走到 2750 的 Dave 2400/2404/2406 对话，再到 state15 CLICK_SHOVEL advice；然后真实 1-3 首通到 Battle 触发 MoreSun state9 Advice4。核对 `_daveActorLayer.Position`、`DaveBubbleLastDrawRect`、`DaveAdviceLastTextRect`、`DaveLastArrowCenter` 与截图。
- 工作目录证据：`work/r113-level-feel/REPORT.md`、`runs/`（各 run.log/shots/csv）、`shots/`（精选）、`r113-level-feel.patch`。

## 5. 回归（最终见 REPORT.md）

最终源码/binary：`dotnet build` 0 errors / 24 个既有 nullable warnings（新文件无新 warning）；Core xUnit 全套通过；golden 30/0；LevelScene selftest 239/0；R102/R107/R109/R111 再加 R113 真窗矩阵；结果/计数在报告里。
