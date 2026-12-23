# 4-1 v3 迁移 / r141 — 证据卡与自审

状态：self-audited，**未独立验证**；lead 当前工作区改动，未 commit。范围仅 4-1。
依据：`docs/W4_EVIDENCE_RESOLUTION.md`（§I §K §M）、`docs/WORLD4_SCOPE.md` §4.1、原版源码
`PvZ-Portable/src/Lawn/Board.cpp`, `CutScene.cpp`, `Music.cpp`，以及原版 1.0.0.1051 的
`0x4092e0` / `0x43a900` 反编译节选（见 work/w4-research/cards）。

## 1. 数据迁移（4-1.json）

| 字段 | 值 | 证据 |
|---|---|---|
| schemaVersion / capabilities | 3 / levelScene=true | v3 模板 3-1；LevelValidator/cross validator 0 issue |
| terrain | fog, rows 6, playableRows 0..5 | Board PickBackground 1054-1062、行高80+85r（World4 证据 I） |
| fog | enabled true, leftColumn 6, no override | Board::LeftFogColumn 8773-8783；4-1=6（W4 scope） |
| poolRise.count | 2 | Board::SpawnZombiesFromPool 4744 (level31/32 aCount2; points3) |
| starter / coins | 50 / coinDropEnabled true | legacy 4-1 未变 |
| chooser | required 6, pool 25（含 SEA_SHROOM，不含 PLANTERN） | legacy 选卡池逐项保留；Plantern 是4-1奖励 |
| allowedZombies | ZOMBIE、CONEHEAD_ZOMBIE、JACK_IN_THE_BOX_ZOMBIE | legacy 4-1（[S]/[O]一致） |
| waves | 10 波, firstCountdown 1800, flags[9], forced Jack at wave5/9 | legacy 预算与 [S] 逐字段相符（K 证据 0 差异） |
| firstCountdownReplay | 1800 | 3-1 v3 同源重玩计时约定 |
| background | background4.jpg, offsetX -220, offsetY 0 | Board PickBackground=4_FOG；同模板水平偏移 |
| presentation | background4.jpg/-220, seedBankSlots 6, showShovel true, gameOverArt 沿用 4-1 | legacy presentation；house art by terrain（见§2） |
| intro | 3-1 模板；houseLabel=PLAYERS_BACKYARD；street types [Z_01,Z_02,Z_16] | CutScene 871-907 POOL/FOG→PLAYERS_BACKYARD；preview 496-591 |
| lawn | 3-1 模板（MowerEntryTicks 550；无 sodRoll） | CutScene 679-688：fog 关 mSodTime=0，mLawnMowerTime=550 |
| readySetPlant | enabled, 1830 ticks | 1.0.0.1051 0x43a900 的 1830（I 证据） |
| dave | only firstAdventure: id first-801, startKey801 | StartLevelIntro 778-789：801 only first-time & level31 |
| reward / next | PLANTERN / 4-2（4-2仍 v2 pending） | legacy / source reward；尚未打开4-2 |
| music | fog_rigormormist, loopOffsetSeconds 2.184127 | Music.cpp order0x7D=125；mptrender subsong6 order125→loop126=2.184126984s；音频实现见下 |

## 2. 为4-1接入的通用基础（已由 fog/actor 任务完成并lead重跑）

- fog 初始 countdown200/offset1065-left*80 在构造（intro之前）；CutScene roll-in 5950+dave；
  fog time 1400 加入 ready/battle 时间线；4-1 首通 BattleStart=12280、BattleTick=0。
- FogLayer z=64（在 preview 之后、Hud65之前），两种渲染路径（3D/软件 fog图）走绝对舞台坐标。
- 4-1 的 fog 行2/3 是 StageHasPool 水行（BoardGeometry.IsWaterRow = Pool|Fog），池水有 night 贴图；
  fog HouseGameOverArt：background4 overlay (-172,246) / mask (-173,133)。
- 4-1 首通第0帧 fog 残留约0.014587：源 Board::Update 先 mCutScene->Update（countdown减到0），
  再 UpdateGame 的 offset 块只在 mFogBlownCountDown>0 时执行；因此不改写为0。探针确认。
- 新角色 SeaShroom/Plantern/Jack（见 ACTORS_41.md / FOG.md）；4-1 由于 Plantern 尚不可选，
  可清雾植物仅 4-1 池中已有的 TORCHWOOD 5格。
- **r141 street preview**：StageHasPool→额外1只 DUCKY_TUBE(Z_11)且不增 candidate/total；
  pool/fog 全类型禁止 column0（CutScene 233-236）。4-1 seed20261213: count10,
  Z_01x6,Z_02x2,Z_11x1,Z_16x1, candidates19/19；Z_11 只做预览外观。见 STREET_DUCKY_R141.md。
- **r141 audio**：fog_rigormormist 三层（melody/drums/hihats）scheme1，loopOffset2.184127s；
  scheme1 层增益统一×base song volume（修掉旧6dB偏高）；启动改为 AudioServer.Lock 下预载三层同block
  对齐start（修掉层晚4096frame=92.9ms的真实竞态）。见 AUDIO_W4_R141.md。

## 3. 自审 / 测试（lead 实跑）

- `dotnet build PVZGodotZP.csproj`：0 errors。
- Core 全量：**1677 passed / 0 failed**（含 4-1 数据 4 tests、fog37、actors41 17、audio16、street-ducky16）。
- `--validate-data`：LEVELS OK levels=50 … crossIssues=0。
- CoordinateGate PASS 171 files；LevelIdGate PASS 152 files；capability report current。
- 1-1 selftest：239 pass / 0 fail。
- 金标：GOLDEN SAVE SUMMARY pass30 fail0。
- R143World4Level41Probe 真窗：800x600 pass14/0，1280x720 (-Wide) pass14/0，exit0。
  验证了 v3/fog/背景/Backyard/intro street Z16/chooser25/6/DAVE801；经过 Chooser→Ready→Battle；
  Timeline12280/BattleTick0/6 cards/countdown1800；fog left6；pool水行；fog截图；street预览10只
  incl Z_11(c=0)、total19。
- 4-1 新数据测试 `World4Level41R141Tests` 4 tests：v3/route/fog/poolRise/chooser/allowed/waves/flags；
  presentation/intro/Dave801/reward/music。
- R141AudioProbe 最终 67/0 连跑3次(syncTries1)；NightMusic36/0；R118真窗24/0；R142 37/0。
- 整合后修复：street DUCKY/col0 的前三关 bug；scheme1 层增益 -6dB；三层同步启动竞态（预加载+AudioServer.Lock+main位置对齐）。
- 未做三遍独立验证；上述均self-audit/lead gate，不等于独立验收。


## 4. 尚未完成 / 未证（不可当完成）

- 4-1 深度玩法验证尚缺：Jack爆炸/断头/磁铁等真关事件链、Torchwood清雾实种，并需 R120DuckyTube 真窗
  截图确认 Z_11 可见（headless spawn/log、数据合同、street count断言已过）。
- 4-2..4-10 尚未迁移和打开；4-5 Vasebreaker / 4-10 Stormy 大机制未做；CACTUS/BLOVER/SPLIT_PEA/
  STARFRUIT/PUMPKIN/MAGNET_SHROOM/CABBAGE_PULT 与 BALLOON/DIGGER/POGO 未做。
- 三遍独立验证未做；未打包 r141。不得对外称第四关完成。
- 1.0.0.1051 的 A/B/D-H 仍 UNVERIFIED（见 W4_EVIDENCE_RESOLUTION §M）；参数来源注原版源码/已确认证据口径。
