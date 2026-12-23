# r140：3-10 原版是传送带（不是选卡），并核对所有 x-5 / x-10

## 结论

原版冒险模式里，每个世界的第 5 关和第 10 关都不用普通选卡：

- 1-5：Wall-nut Bowling（传送带，已正确）
- 1-10：conveyor（已正确）
- 2-5：Whack-a-Zombie（固定三张，已正确）
- 2-10：conveyor（已正确）
- 3-5：Little Trouble（传送带，已正确）
- 3-10：原版是 MiniBoss 传送带（本次之前错误地保留了 3-9 的 24 张选卡池与 required 6）

当前只路由 1-1..3-10（30 关）；4-1..5-10 仍是 legacy 未迁移，不能把没有实现的 Vasebreaker / Stormy Night / Bungee Blitz / Final Boss 数据硬切进来。等这些世界迁移时必须保持：4-5 = Vasebreaker（无普通选卡）、4-10 = Stormy Night 传送带、5-5 = Bungee Blitz 传送带、5-10 = Final Boss 传送带。r140 AdventureSpecialLevelsR140Tests 已经按“所有当前可路由的 x-5/x-10 不得有普通 chooser”断言，未来迁移漏配会直接挂测试。

## 原版证据

- LawnApp::IsMiniBossLevel()（src/LawnApp.cpp 2147-2153）：Adventure 且 mLevel == 10 || 20 || 30。
- Board::HasConveyorBeltSeedBank()（src/Lawn/Board.cpp 8627-8640）包含 IsMiniBossLevel()。
- Challenge::StartLevel()（src/Lawn/Challenge.cpp 284-289）：MiniBoss 显式设 mZombieCountDown = 100、mConveyorBeltCounter = 200。
- Challenge::UpdateConveyorBelt()（Challenge.cpp 1445-1463）mLevel == 30 的权重：
  LILY_PAD 25 / SQUASH 5 / THREEPEATER 25 / TANGLE_KELP 5 / JALAPENO 10 / SPIKEWEED 10 / TORCHWOOD 10 / TALL_NUT 10；共 8 种。
- LilyPad 权重：PvzpAnimateCurve(0,18,countPlanted+countOnBelt,25,1,LINEAR)（Challenge.cpp 1631-1634），数据字段 countWeightRamp {minCount:0,maxCount:18,endWeight:1}。
- 拥挤规则同其他 conveyor：同一张带上 >=3 → 权重5，>=4 → 权重1；上一张候选权重 /2（crowdWeightRule + lastCardHalfWeight）。
- 生成间隔 400/425/500/1000，初始 200；容量 10 免费，卡从 x=515 每 4 tick 左滑 1px。
- Music::StartGameMusic()（src/Lawn/System/Music.cpp 581-583）：mLevel 10/20/30 → MUSIC_TUNE_CONVEYER（conveyer），loop offset 15.998549（与 1-10/2-10 一致）。
- 波数：gZombieWaves[29] = 30，flags 9/19/29，原 x3 points 预算不变；首波从 1800 改为原版 100。

## 改了什么

src/Data/Levels/3-10.json：

- seedBank：chooser 24张 required6 → {mode:"conveyor", capacity:10}
- isMinigame:false、minigameMode:""、conveyorMode:"weighted_pool"，新增 conveyor 源数据（见上）
- waves.firstCountdown 1800 → 100；firstCountdownReplay 1800 → 100
- presentation.seedBankSlots 6 → 10
- music.track waterygraves_pool → conveyer，loopOffsetSeconds 0 → 15.998549

docs/CURRENT_CAPABILITIES.* 由 CapabilityReport --write 重新生成，3-10 特殊模式登记为 conveyor:weighted_pool。

旧 Core 测试更新为 conveyor 期望（World3SeaShroomR120Tests、World3PoolAudioR118Tests），新增：

- AdventureSpecialLevelsR140Tests：所有可路由 x-5/x-10 都不是 chooser；3-10 的 pool 权重、100 首波、conveyer 音乐和 10 槽。
- R140PoolConveyorProbe（真实 LevelScene，800×600，Engine.TimeScale=0）：
  - 3-10 启动是 Intro，Plan.ConveyorMode=weighted_pool、非 minigame、UsesSeedChooser=false；
  - 不出现 Chooser 阶段，Intro(8380) → ReadySetPlant(1830) → Battle；
  - BattleTick0：WaveCount30、WaveCountdownStart/WaveCountdown=100、BattleCards=0、conveyor HUD（无普通 seed bank/阳光/天降阳光）；
  - BattleTick200 第一张卡（本次 seed=20261213 为 THREEPEATER），FromConveyor、Cost0、offset515；
  - BattleTick600 第二张（JALAPENO），offset464，间隔按 count<4 → 400；
  - BattleTick2260 第一张滑到 offset0，实窗截图显示顶部多槽传送带、无选卡界面。
- 之前依赖 3-10 为 chooser 的部分旧探针（R127/R134/R118FreezeIce/R122Plants）只是换到同池的 3-9 以保留原测试目的；3-10 的新行为由 R140 单独覆盖。R127 仍 189/0。

## 验证

- build 0 errors；Core 全量通过（1593/1593，新增 2 个 R140 fact；原有相关旧期望已更新）。
- R140 真窗探针 12/0；R127 189/0。
- validate-data、capability report、golden、selftest 在打包前重跑。
