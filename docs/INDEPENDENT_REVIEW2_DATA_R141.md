# W4 第二轮独立验证报告 — 席位 3【完整性 / 数据 / 交互 / 预览】

> 代理：`w4-review2-data`（fresh，只读；未改 production/test、未 commit；唯一新增文件为本报告）
> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`
> 受审快照：`D:\all\项目\PVZGodotZP`，`HEAD=48e89b3354f351f4e9735d0f33cbac0913806c75`（752aec6 之后经 a5b1f17 第一轮报告、cc68313 review-1 修复、48e89b3 fog alpha 修复）。审计开始时 `git status --porcelain` 为 0 行；本席位只新增本报告；`git diff 752aec6..HEAD -- src/Data` 为空。
> 时间：2026-12-24 00:41–00:56 +08:00。
> 证据等级：下文路径均以 `D:\all\项目\DSH工作区` 为根；原版参照仍为项目采用的 PvZ-Portable `_src\PvZ-Portable\src`（[S]），没有新运行 1.0.0.1051 exe。

## 0. 结论

**修补项复验通过；本轮未发现新的可复现产品 FAIL。但整体发布门禁仍不通过：第一轮已登记且明说未修的阻断项仍在，不能把本轮绿灯写成“可发布”。**

- **BACK_PEA×Torchwood：PASS。** 后向豆实际转为 `BackwardsFirePeaProjectile`（FIRE_PEA/40/仍向后/镜像+55），前向普通豆与 Snow→PEA 对照未回归；默认双窗及换 seed 双窗 R151 均 **39/0**。
- **F-02 Digger 镜像体框：PASS（本轮实际覆盖的 live 状态）。** 快照/命中/索敌共用 `ZombieBodySpan.From(actor)`；真窗 WALKING Body 42/28，真实 PEA 只在镜像左缘命中（helmet 100→80、body 270）；默认与换 seed 双窗通过。
- **F-04 Starfruit altitude/BodyTopOffset：PASS。** 真窗 alt55 不索敌、alt0 对照索敌；单元测试另行隔离 BodyTopOffset=17 的分支。
- **fog alpha mask：PASS。** `fog.jpg + fog_.jpg` 合成 RGBA 在真窗生效，1280x720 右侧不再出现硬竖直缺口；真关 4-2 截图同样是软云边；4:3 原单副本公式不变。
- **数据/预览/奖励/计数：PASS（本轮实算范围内）。** 全 50 关完整性、W4 allowed/waves/budgets 全字段、chooser 前缀池、奖励链/特殊奖励、4-10 conveyor 参数、10 关预览配比均重新独立复算 0 diff。
- **仍阻断/未证（不是 PASS）：** 4-10 的 AdventureFinished→30 波/Yeti 运行时接线（仍 FAIL）、4-5 RAKE 仍近似且无绘制（仍 FAIL）、Digger 隧道粒子仍不跟随（仍未还原）、4-10 完整通关/奖励 E2E 仍 UNVERIFIED；其它既有未证见 §7。

## 1. 本轮做了什么（不是复用第一轮日志）

- 重读 `docs/FIDELITY_GATES.md`（§0–§7）、`docs/USER_BUG_LEDGER_W1_W3.md`（完整 440 行、V0–V9）、三份第一轮 `docs/INDEPENDENT_REVIEW_{DATA,MECHANISM,VISUAL}_R141.md`、`docs/SPLITSTAR_DIGGER_REVIEW_FIX_R151.md`、`docs/W4_LEVEL410_R141.md` §7、`docs/FOG_R141.md` 末尾 alpha 修复、`docs/W4_INTEGRATION_GATES_R141.md` 全文。原版回查 Plant.cpp、Projectile.cpp、Zombie.cpp、CutScene.cpp、Board.cpp、Challenge.h/.cpp、LawnApp.cpp、AwardScreen.cpp。
- 在 HEAD 48e89b3 **自己重新 build**，之后一切 runner 都是 `-NoBuild`；每条探针用唯一新 tag `rv2d_*`、新隔离 appdata/profile，日志在 `runs\<tag>\run.log`。
- **三种相对第一轮的新/独立方法**：① 新写 `work\rv2data-data-audit.py`，从原始 C++ 表重新解析并复算全部 W4 预算/池/奖励/预览，不读第一轮结论脚本；② 新写 `work\rv2data-preview-audit.py` 与 `-alt-audit.py`，从本轮双窗日志重新解析配比并对 CutScene 公式；③ 换 seed=20261224（默认 20261213）重跑 R159/R151/R155/R140/R143 双窗，并新跑旧 R116 的 Snow/普通豆/蘑菇真实转换对照。
- 机械计数：`work\rv2data-{build,core-full,capability,coordinate-gate,levelid-gate,validate-data,selftest,save-golden}.log`；提取汇总 `work\rv2data-all-summary-extract.txt`；主批 `work\rv2data-probe-summary.txt`；换 seed `work\rv2data-seed24-summary.txt`；数据/预览复核 `work\rv2data-{data,preview,preview-alt}-audit.log`。

## 2. 机械门禁（全部本轮实跑）

| 门禁 | 实测 | 证据 |
|---|---|---|
| `dotnet build PVZGodotZP.csproj --nologo` | exit 0；**0 error / 103 个既有 warning** | `work\rv2data-build.log` |
| `dotnet test tests\PVZGodotZP.Core.Tests\... --nologo` | exit 0；**1811 passed / 0 failed / 0 skipped**（1804+7 条本轮新增回归事实） | `work\rv2data-core-full.log` |
| `dotnet run --project tools\capabilities\CapabilityReport.csproj -- --check` | exit 0；`capability report is current` | `work\rv2data-capability.log` |
| CoordinateGate.ps1 | exit 0；**PASS 185 files** | `work\rv2data-coordinate-gate.log` |
| LevelIdGate.ps1 | exit 0；**PASS 166 files** | `work\rv2data-levelid-gate.log` |
| `--headless -- --validate-data`（隔离 APPDATA/TEMP，PVZ_STARTUP_ASSET_ROOT 指向 startup_slice） | exit 0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `work\rv2data-validate-data.log` |
| 1-1 selftest（headless、隔离、--mute） | exit 0；`LEVEL SELFTEST done passes=239 failures=0` | `work\rv2data-selftest.log` |
| `tools\save_golden\run-save-golden.ps1` | exit 0；`GOLDEN SAVE SUMMARY pass=30 fail=0`（42157ms） | `work\rv2data-save-golden.log` |

## 3. 数据完整性（独立机械复算）

### 3.1 全 50 关 / 路由 / 奖励链
- `rv2data-data-audit.py` 最终 **ISSUES 0**：50 个文件 index 唯一 1..50、id=area-sub、index=(area-1)*10+sub；全部 nextLevel 目标存在；W4 next 4-1→…→4-10→5-1 与预期一致；全部 reward seeds 均在 plants.json。
- schema/capabilities：**schema3+levelScene true ×40**（1-1..4-10）、**schema2+无capabilities ×9**（5-1..5-9）、**schema3+levelScene false ×1**（5-10）。
- 奖励按 LawnApp.cpp:2242–2260 `GetAwardSeedForLevel(mLevel)` 复算（4-x 对应源 mLevel 31..40）：4-1 PLANTERN(25)、4-2 CACTUS(26)、4-3 BLOVER(27)、4-4 源 mLevel34 走 Zombie.cpp:7219–7222→**taco 特殊奖励**、4-5 SPLIT_PEA(28)、4-6 STARFRUIT(29)、4-7 PUMPKIN(30)、4-8 MAGNET_SHROOM(31)、4-9 源 mLevel39 走 note→**note4**、4-10 CABBAGE_PULT(32)。数据逐项相符。4-9 的 drop/note 四张贴图实际存在（含 `ZombieNote4.png`）；4-10 `finishesAdventure` 非真。

### 3.2 allowed / waves / budgets（从 C++ 表重新算，不读旧结果）
- 从 `Challenge.h:263–269` 解析 50 个 `gZombieWaves`、从 `gZombieAllowedLevels` 解析 33 行（`{ 0 }` 聚合补零）、从 Zombie.cpp:83–115 `gZombieDefs` 解析 value/startingLevel/pickWeight：W4 allowedZombies **0 mismatch**；4-10 allowed 7 类（不含 Yeti）。
- 按 Board.cpp:600–797 重写首轮 PickZombieWaves：base=wave/3+1、flag plain=min(points,8)、乘2.5取整后扣 plain+FLAG、4-10×3、按 startingLevel 推 intro（4-1 JACK /4-3 BALLOON /4-6 DIGGER /4-8 POGO；BALLOON/DIGGER 只在 w6+末波，其余 n/2+末波）、末波按 enum 顺序补整个 allowed 表。逐波比较 index/isFlag/basePoints/plainNormals/pointsAfterFlag/pointMultiplier/pointsAfterMultiplier/introZombie/forcedZombies/missingZombies/pointsAfterMissing/spendBudget：

| 关 | 4-1 | 4-2 | 4-3 | 4-4 | 4-5 | 4-6 | 4-7 | 4-8 | 4-9 | 4-10 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| budgets | 10 | 20 | 10 | 20 | 20 | 10 | 20 | 10 | 20 | 20 |
| 差异字段 | **0** | **0** | **0** | **0** | **0** | **0** | **0** | **0** | **0** | **0** |

- 例：4-10 首通 w10=15、w19=27−19=8，`forcedZombies` 全序与 `missingZombies=[CONEHEAD,BUCKETHEAD,JACK,BALLOON,DIGGER,POGO]` 逐值相等；4-6 w6 DIGGER、4-3 w6 BALLOON 已在。与第一轮独立算表一致。

### 3.3 chooser / conveyor / 特殊模式
- `GetSeedsAvailable`/`GetAwardSeedForLevel` 前缀推导：4-1..4-4、4-6..4-9 的 chooser.pool **逐项等于**前25/26/27/28/29/30/31/32个 seed，`required=6`，0 diff；均不含当关新奖励。4-5 `mode=locked/cap1/CHERRY_BOMB`（4-5 无 chooser）；4-10 `mode=conveyor/cap10/no chooser`。
- 4-10 conveyor 对 `Challenge.cpp:1465–1484`：8 池 `(LILY_PAD25, SEA_SHROOM10, MAGNET_SHROOM5, BLOVER5, CACTUS15, STARFRUIT25, SPLIT_PEA5, PUMPKIN10)` 逐值一致；LILYPAD ramp 0..18→weight1；slotCapacity10、startCountdown200；按带数量间隔 `4→400, 6→425, 8→500, 10→1000`；crowd 3→5/4→1、lastCardHalfWeight=true 全部一致。`stormyNight.enabled=true`、`fog.enabled=false`。

## 4. 预览真实配比（从本轮运行日志重新算）

方法：读每关 800x600 与 1280x720(-Wide) 的 `LEVEL street preview actors/layout`，从 `candidateCounts` 用 `CutScene.cpp:555–589` 独立算 `clamp(count*cap/total,1,count)`（4-10 cap18，其余10），StageHasPool 额外加1只 DUCKY_TUBE（不入 total/candidate）；再比对实际 actors/总数/布局槽数。**两窗各自解析，ISSUES 0**。

| 关 | 实际预览数 / 候选 total | 实际种类（Z_xx×n） |
|---|---:|---|
| 4-1 | 10 / 19 | 01×6, 02×2, 11×1, 16×1 |
| 4-2 | 11 / 60 | 01×5, 02×3, 08×1, 11×1, 16×1 |
| 4-3 | 10 / 20 | 01×6, 02×2, 11×1, 17×1 |
| 4-4 | 10 / 60 | 01×5, 02×2, 11×1, 15×1, 17×1 |
| 4-5 | 9 / 162（另一段9/66同配比） | 01×6, 02×3（无池、无Ducky） |
| 4-6 | 10 / 17 | 01×5, 02×3, 11×1, 18×1 |
| 4-7 | 11 / 52 | 01×5, 02×2, 03×1, 11×1, 16×1, 18×1 |
| 4-8 | 10 / 19 | 01×6, 02×2, 11×1, 19×1 |
| 4-9 | 11 / 57 | 01×5, 02×2, 03×1, 11×1, 17×1, 19×1 |
| 4-10 | 18 / 122 | 01×7, 02×4, 03×2, 11×1, 16×1, 17×1, 18×1, 19×1, **20×0** |

- 4-5 的 R146 日志出现两次street预览：候选66（首段）与162（ScaryPotter流程后段），两者按公式都得9只同配比；都通过。
- **换 seed=20261224**：4-1 R151 预览 10/21 `{01×7,02×1,11×1,16×1}`（两窗相同）；4-10 预览 **17/118** `{01×7,02×2,03×3,11×1,16×1,17×1,18×1,19×1}`（两窗相同，Yeti候选/实际均0）。两窗日志均由 `rv2data-preview-alt-audit.py` 复算，0 issue。说明本轮不只在默认 seed 上签字；预览数随 seed 变，公式仍对。

## 5. 指定修复复验（原版证据→实现→真窗）

### 5.1 BACK_PEA×Torchwood + 前向/Snow 回归 — PASS
- 原版 [S] `Plant.cpp:1386–1400` 只看 mProjectileType∈{PEA,SNOW_PEA}，没有 motion 门；SPLIT_PEA 后向豆仍是 PEA。`Projectile.cpp:1204–1220` 转 FIREBALL 后保留 motion，后向要 `OverrideScale(-1,1)` 且 offset −25+80=+55；`Projectile.cpp:403–418` 普通火球→HITS_SHIELD_AND_BODY，火免时落入 BACKWARDS→BYPASS_SHIELD。
- 实现：`BattleProjectiles.cs:131,275,391,421` 按类型（非 id）判定，`BackwardsPeaProjectile:435`、`BackwardsFirePeaProjectile:451`；`LevelRuntime.World3R118.cs:78–80,105` 按新谓词分支；`LevelScene.World3R118.cs:72–74` 用 `ReanimOffsetX` 与 `Scale=(-1,1)`。
- **本轮默认 seed 双窗 R151 39/0**：`runs\rv2d_splitstar_{43,169}\run.log`：tick846 后向 LIVE 转 `FIRE_PEA motion=Backwards dmg=40 vx=−3.33 col=3 hpAtConvert=270`；前向对照 tick881 才转普通 FirePea、offset −25、无镜像；真窗 ReanimPlayer 位置 `(265.3903,155.7)=X+55,Y−25`、Scale(-1,1)、真实 parts=3。截图 `runs\rv2d_splitstar_169\rv2d_splitstar_169_splitpea_backwards_fireball.png` 已目检。
- **换 seed 20261224 双窗 R151 仍39/0**：转换 tick846/对照881不变，live parts=4（仅动画相位），宽屏前后所有 digest 数值相同（除 wide/tag）。
- 前向/Snow：本轮**新跑旧 R116World3R118Probe 双窗**，`R118 TORCH SUMMARY pass=116 fail=9` 与文档历史红同类9条（TALL_NUT/3-9已迁移等旧期望，非本轮新增）；其中实际全绿：普通 PEA→FIRE_PEA；SNOW_PEA 在火把→普通 PEA（`chill=0,dmg20,hitGrid3`），继续重叠不再变，命中 hp270→250 不加寒；无火把对照仍 chilled=1000/speed0.4；PUFF/SCAREDY 不转。日志 `runs\rv2d_legacy118_{43,169}\run.log`。本轮 R127 双窗 **189/0** 另证实前向三线直豆/同行补偿/跨行三线豆的既有火把转换未回归。

### 5.2 F-02 Digger IsWalkingBackwards 体框 — PASS（live 33/36/37）
- [S] `Zombie.cpp:5081–5109,8305–8323`：Digger RISING/STUNNED/WALKING（及 mindcontrol）true，`rectX = width120 − left50 − width28 = 42`，即 `X+42..70`；这是判定矩形，不是 Actor.X。
- 实现：`ZombieAttackRules.cs:29–44` 的 `ZombieBodySpan.From(actor)` 统一镜像；`:73` 共用 `DiggerComponent.IsWalkingBackwards`；`:79` legacy target 解析 live handle。Snapshot/弹丸/AoE/magnet/Squash/Starfruit 的所有 live 调用走该入口。
- **双窗真窗 R151 39/0**：WALKING snapshot `BodyLeft=42,BodyWidth=28`；Pin Digger X=100，真实 PEA X=108（rect右148）只命中镜像左142，`helmet 100→80, body 270`；旧50..78不会中。Core 新测试覆盖33/36/37 `(42,28)`、无斧/隧道等状态保持 `(50,28)`、普通僵尸 mindcontrol 36/42→42/84；换 seed R151 仍过。截图 `runs\rv2d_splitstar_169\*digger*`。
- 限定：真实窗口实际断言的是 WALKING 状态；RISING/STUNNED 的共享 span 由 Core 检查，不是每个状态的独立真窗。未将 Digger 的濒死 mHasObject 分支声称为已全量覆盖（它不参与本轮活着目标的命中路径）。

### 5.3 F-04 Starfruit altitude + BodyTopOffset — PASS
- [S] `Zombie.cpp:8305–8323,6160–6163,1423`：rectY=静态身体top + (Y + BodyTopOffset − Altitude)（整型）；PogoBreak 后体top偏移17。实现 `World4SplitStar.cs:285–293`。
- **真窗 R151 双窗（默认及换seed）**：P_30 col1/row2 center(160,290)，Pogo row3 X300 Y335 state21 alt55 → rectY280/centerY337/13.4° **不索敌**；alt0 →27.4° **索敌**；`reach=True withAlt=False control=True`。Core 新测试隔离 BodyTopOffset=17：Y299时17→22.8° true，0→18.5° false。两窗一致；R155 Pogo/Magnet默认29/0、换seed29/0，digest除wide/tag全同（默认 p2X391.14；换seed p2X396.653，证RNG确实变了但双窗同值）。

### 5.4 fog alpha mask — PASS
- 资产门槛：`assets_local\generated\startup_slice\images\fog_.jpg` 与 `work\pvz_research\asset-pipeline\en\images\fog_.jpg` SHA-256 同为 `303364EF...0550E`；PIL 实测两者均 1680x190 RGB，mask值域0..255（<40的像素152176、>240为57338），不是纯白常量。
- 实现 `LevelScene.Fog.cs:128–173`：仅硬件雾从 `fog.jpg` RGB + `fog_.jpg` R 通道组成 RGBA8（与 `PoolWaterEffect.ComposeWithAlphaMask` 同一约定）；软件 RGBA 路径不动。
- **本轮 R141FogProbe 双窗67/0**（比文档多出的就是新增 alpha 断言），日志明确 `LEVEL fog hardware alpha mask composed fog.jpg+fog_.jpg 1680x190`，alphaRangeOk=True。目检 `runs\rv2d_fog_169\rv2d_fog_169_02_battle_full_fog.png` 与真实关 `runs\rv2d_42_169\rv2d_42_169_4-2_battle_fog_100ticks.png`：边缘为柔和云形，非硬矩形；右缘覆盖完整无首轮亮竖条。双窗逻辑 digest 不变：battle `F4C94990584C30EA`、after `680669F1E4DD841E`；16:9副本2/cover995.0166≥933，4:3副本1/cover915.0166，软件不变。

## 6. 第二轮实跑覆盖与回归结果

### 6.1 默认 seed 20261213，en、HD off（除注明）
- **W4 关卡/角色，800x600 与1280x720 -Wide 均本轮实跑**：4-1 14/0、4-2 14/0、4-3 14/0、4-4 14/0、4-5 R146 50/0、4-6 14/0、4-7 14/0、4-8 14/0、4-9 13/0、4-10 R159 **57/0**；Fog **67/0**、World4Actors 37/0、Cactus 41/0、BloverBalloon 87/0、SplitStarDigger **39/0**、Pumpkin 51/0、PogoMagnet 29/0。单窗设计：Audio 67/0（800x600）、Taco E2E 34/0（探针固定800）。
- **旧回归双窗**：R132LittleTrouble 65/0、R140PoolConveyor 12/0、R115SeedPacketVisual 7/0、R127Threepeater 189/0、R156BowlingLayer 33 checks/0 fail、BowlingOriginalR60 15 checks/0 fail、R113LevelFeel `-Mode dave` 18/0；zh-Hans 单宽 R139HealthOverlay 43 160/0；R132KeyReward(en)58/0、R139FlagWaveDelay6/0、R137StoreWide(en,wide)61/0 单窗。
- **R159真实计数/顺序证据（不是只看SUMMARY）**：默认双窗日志均 `BattleTick200 with WAVES LIVE`，`WaveIndex1 cards1 belt400 Stormy199`，trace=`[rain@9,rain@20,...,rain@188,wave0@200,conveyor:LILY_PAD@200]`，`waveTrace12 < conveyorTrace13`；换seed20261224双窗仍57/0，同一tick trace=`...wave0@200,conveyor:STARFRUIT@200`，第一卡随seed从LILY_PAD变STARFRUIT，证波次/天气/传送带共享RNG真在跑而非关闭波次。R159仅到tick约400的专项断言，不是通关。
- **奖励 E2E**：本轮 R150 Taco E2E 34/0：4-4真鼠标COIN_TACO→600tick→Won/存档Level35→Award FOUND_TACO→CONTINUE→store601→603→钻石+100且只一次→4-5真实进关→三阶段→SPLIT_PEA奖励→Won/Level36/下一关4-6、无重复taco/钻石。R132KeyReward 58/0 同轮覆盖3-4车钥匙→301商店→关闭续Award→3-5及1-4铲子无回归，说明奖励链/存档计数未因W4改动回归。
- **R116 旧探针**：116/9×2，9条与既有 `r143_r116_800` 历史红同一批旧期望（TallNut dataOnly、3-9旧路由、中文Award旧断言等）；只把它当作 Snow/Torchwood 的 live 对照，不宣称旧探针全绿。

### 6.2 换 seed=20261224 双窗（新方法）
- 通过：R159 57/0×2；R151 39/0×2；R155 29/0×2；R140 12/0×2。
- **R143 13/1×2，非产品 bug**：日志失败行固定断言 `TotalCandidateCount==19`；seed24实际候选21、实际10只（含Ducky1），`rv2data-preview-alt-audit.py` 按 [S] CutScene 公式算为 `{01×7,02×1,11×1,16×1}=10` 正确；R151同seed也得同10/21配比。原因仅是 R143 probe 写死默认seed的19，属测试健壮性限制，不计产品FAIL；默认seed双窗R143仍14/0。

### 6.3 像素探针并发观察（不作产品 FAIL，但必须留痕）
- 首轮主批在同时运行换seed/R116三个Godot负载时，`rv2d_r139h_169` 得 **158/2 exit1**：仅 `row0→1`/`row4→5` 的 next-row real PEA 像素遮挡检查，strengthRatio 0.498/0.434 高于 below 阈值0.42。
- 随后**清空全部其他探针、单独连续重跑两次**：`rv2d_r139h_169_retry` 与 `_retry2` 都 **160/0 exit0**，对应5行0.13–0.235之间，且43为160/0。失败只在三进程并发压测时出现，单跑两遍不能复现；本席位把它定为采集flaky而非生产FAIL。证据 `runs\rv2d_r139h_169*\*pixel_stats.tsv`、`work\rv2data-r139h-retry*.txt`。

## 7. 仍在的既有阻断 / 未证（整体仍不可发布）

| 项 | 本轮状态 | 当前证据 |
|---|---|---|
| 4-10 AdventureFinished 重玩 30 波/Yeti index15/预览 Yeti | **FAIL，未修** | 全 `src` 搜索 `BuildFinishedAdventureStormySchedule` 只有定义 `src\Simulation\WaveReplayRules.cs:154`，无 LevelRuntime 调用；`docs\W4_LEVEL410_R141.md` §7.3明说F-07仍未修。R159只跑首通20波/Yeti0。 |
| 4-5 RAKE 美术/精确触发 | **FAIL，未修** | `LevelRuntime.ScaryPotter.cs:823–826` 自认80%窗口近似、`FindRakeZombie`仍按水平body span；全 `LevelScene*.cs` 无RAKE绘制（仅扣次数/持久化）；截图/渲染资产只有icon_rake，玩家买RAKE仍看不见耙。 |
| Digger 隧道粒子跟随 | **FAIL/未还原，仍在** | `World4Digger.cs:142–144` 仅spawn时 `ReportParticle`，无actor附加更新；修完F-02/F-04没有补此项。 |
| 4-10 完整 E2E / Cabbage奖励持久化 / 5-1路由 | **UNVERIFIED** | 本轮只有R159 57/0（至tick约400）、R150只到4-4→4-5。未从第一波打到20波→FINAL_SEED_PACKET→Cabbage Award→存读→5-1；Yeti重玩也未跑。 |
| 4-10 Won→FLASH3 完整11000ms、Award后/midlevel resume天气/传送带、全雨视觉像素 | **UNVERIFIED** | R159只断言tick约400内/纯规则；无新full-Won或midlevel探针。F-08的“StartPlaying同tick整段UpdateGame”残余仍按文档未全等价。 |
| 4-9 note4→4-10 完整链；4-1..4-8整关通关 | **UNVERIFIED** | 4-9奖励只有数据/本轮schema审计；4-4→4-5 taco R150已过，其余只专项；本轮不把专项当通关。 |
| G5全互动矩阵/新角色死亡状态 | **UNVERIFIED** | 本轮补了BackwardsPea TORCH、Snow/普通/三线对照、F02/F04/F1；仍未跑遍新植物×旧植物×状态（Balloon death/mower etc、寒冰/催眠/灰烬/铲掘等成对真窗）。BlowerBalloon/Pumpkin等专项绿不能替代矩阵。 |
| 雨/音频 [O]、真听音、全HD/全语言、全旧W1–W3 | **UNVERIFIED/局限** | runner全程--mute；R159是FoleyBank/voice状态而非真实听感；原版参照 [S] 非1051实机；本轮语言主要en+zh-Hans R139/R113 dave；HD off；未跑所有旧探针。 |

非阻断文档注记：`docs/FOG_R141.md:191` 写 alpha 回归“66/0”，HEAD 48e89b3 的实际 R141FogProbe 新增断言后两窗都是 **67/0**（PASS行计数67、fail0）；功能结果更强，仅文档计数旧。R151文档39/0、R159文档57/0、Core1811均与实测一致。

## 8. 复现索引 / 限制
- 本轮探针：`runs\rv2d_*`（主批55个含R139首跑；另有 `rv2d_s24_*` 换seed10个、`rv2d_legacy118_*` 2个、`rv2d_r139h_169_retry*` 2个）。每条run.log末尾有META/SUMMARY；`work\rv2data-all-summary-extract.txt`是逐tag最终摘要。
- 本轮源码/脚本仅在 `work\rv2data-*`（数据/预览审计、私有runner加了Seed参数、批量脚本），未进product；本席位在主repo唯一新增是本报告。
- 本轮没有新做1.0.0.1051反编译或原版录屏；[S]依据与第一轮相同；没有宣称严格替代其它两位第二轮席位。结论只给本席位（完整性/数据/交互/预览）实跑覆盖与剩余风险。
