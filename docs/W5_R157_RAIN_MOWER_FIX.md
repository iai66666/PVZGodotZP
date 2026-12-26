# W5 R157 — 泳池小推车落地修复 + 4-10 雷雨传送带（真窗）

基线：HEAD `d855e48`（R156 已由 lead 提交）+ 本报告对应工作树改动。**本席未 commit。**

## 1) R154 泳池小推车浮空 — 已回退错误双重缩放并恢复真窗落地

### 根因/修正
- R154 把 cached frame 内的 `Graphics.scale .8` 与所谓 `OverlayScale .8` 相乘成 `.64`，同时把锚点从旧 `(-4,+11)` 改成 `(-6,+6)`；用户确认这是双重缩放错误：source 的 cached frame 内 `.8` 是**唯一一次**缩放，远画时 `g.mScaleX` 是1不是.8。
- `src/Level/LevelScene.cs` 的 `MowerIsPoolCleaner` 分支：
  - `player.Scale = new Vector2(0.8f, 0.8f)`（不再有 `.64`）。
  - `poolX = _runtime.MowerX(row) - 4f`；`poolY = mowerY - _runtime.MowerAltitude(row) + 11f`（恢复旧 `-4,+11`，不再 `-6,+6`）。
  - 删除 `poolIdle` 特判，pool idle/land 与其他 pool 状态同 anchor/scale。注释记录 R154 regression。
- **land（普通草坪）/roof（屋顶）未改**：diff 只落在 `if (_runtime.MowerIsPoolCleaner(row))` 分支；`else if MowerIsRoofCleaner` 与 `else` 的 MowerIdleDrawAnchor 原样。

### 真窗证据
- 旧探针 `R145MowerPoolProbe` 重跑：`runs/r157-mower-pool/run.log` exit0。
  - `LEVEL player...` 3-1 拥有 PoolCleaner；`R145M BEFORE x=-21 Y=273 alt=0 pool=True phase=Idle`；探针把 mower X 平移到229以完整入镜后截真窗 800x600：`runs/r157-mower-pool/pool_cleaner_idle_full.png`。
  - 4x 裁切 `work/w5-research/r157-final/r157_mower_crop_x4.png`：恢复0.8后清car（蓝白轮+喇叭）不在空中漂浮，双轮底部落在水面/阴影上，黑色椭圆阴影正位于车体下方（不再偏右/上浮）。
- 证据存档：`work/w5-research/r157-final/r157-mower-pool_pool_cleaner_idle_full.png`、`r157_mower_crop_x4.png`、`r157-mower-pool.log`。

## 2) 4-10 雷雨传送带 — 按用户实际原版体验/可通关验收重调（不再用 PvZ-Portable 公式反驳）

### 数据 `src/Data/Levels/4-10.json`
| 字段 | R156前 | R157 |
|---|---|---|
| startCountdownTicks | 200 | **100** (首卡1.0s) |
| spawnIntervalTicks byOnBeltCount max4/6/8/10 | 400/425/500/1000 | **100/100/100/100** |
| speedMultiplier | 1 | **1 未动** |
| free | true | **true 未动**（Cost0/ShowPrice=false；阳光不变） |
| entryOffsetX | 515 | **225** |
| spacingPx | 51 | **25** |
| slideTicksPerPixel | 4 | **4 未动**（传送带移动速度/卡滑动速度不变） |
| pool | LILY_PAD25, SEA_SHROOM10, MAGNET_SHROOM5, BLOVER5, CACTUS15, STARFRUIT25, SPLIT_PEA5, PUMPKIN10 | **新增 `PEASHOOTER`:20**，其余原权重保留；顺序 LILY_PAD25, PEASHOOTER20, SEA_SHROOM10, MAGNET_SHROOM5, BLOVER5, CACTUS15, STARFRUIT25, SPLIT_PEA5, PUMPKIN10（总权重120，Peashooter名义16.7%） |
- 初始卡仍 `[]`、slotCapacity仍10、crowdWeightRule/lastCardHalfWeight未动。

### 为密排出卡做的显示层小修（`src/Level/LevelRuntime.Modes.cs`）
- `ConveyorBeltRuntime.AddCard` 的拥挤兜底：`offset = prev.OffsetX + 40f` → **`offset = prev.OffsetX`**。旧 +40在 slot 基础步距50上会把新卡推到上一张右边 **90px**（>50px卡宽），在100ticks/张下卡会冲出 HUD 的 clip 区；相等 offset 即为 50px 紧排。旧慢速传送带几乎不触发该兜底。
- `RemoveBattleCardAt` 用卡后剩余卡的 offset 补偿：`MathF.Max(spacingPx, 50f)`。旧 levels spacing51→仍+51不变；R157 4-10 spacing25→用基础步距50，保持用卡后其余卡屏幕 X 连续（否则会突然左跳25px）。
- 未改其他 conveyor 关的 JSON/速度；验证只针对 4-10。

### 4-10 真窗探针 `R157RainConveyorProbe`（真 LevelScene 4-10 Stormy，800x600 与 1280x720 各 10/0）
日志：`work/w5-research/r157-final/r157-rain-800.log`、`r157-rain-1280.log`。

**开场到满带（idle，不拿卡）**
- `phase=Battle stormy=True conveyor=True terrain=Fog`。
- 数据实测：`startCountdown=100 speedMultiplier=1 free=True cap=10 entryOffsetX=225 spacingPx=25 slide=4 intervals=[4:100,6:100,8:100,10:100]`，pool 含 `PEASHOOTER:20`。
- 真实出卡绝对 BattleTick：`[100,200,300,400,500,600,700,800,900,1000]`；相邻 gap：`[100×9]`；**平均100.00 ticks = 1.00s一张**，首卡100 ticks（1.0s）。
- 前10张实际 id：`[LILY_PAD,LILY_PAD,STARFRUIT,LILY_PAD,PEASHOOTER,SEA_SHROOM,PEASHOOTER,STARFRUIT,PEASHOOTER,PUMPKIN]`——真实抽到 **3张 PEASHOOTER**（不是只有数据里挂着）。
- 无阳光费用：全部 `Cost=0 / ShowPrice=false`，`SpendableSun 50→50` 未变。
- tick1000 满10张：offsets 全部 `0.0`；屏幕X `[91,141,191,241,291,341,391,441,491,541]`；相邻间距全 `50.0px`（≤ SeedPacketWidth50）；右缘 `591.0` = HUD clip right（Visible clip `90..591`），10张全在裁剪区内实际可见。
- 截图：`work/w5-research/r157-final/r157-rain-800_r157-rain-800_rain_belt_full_10_packed.png`（一眼可见10张排队并含豌豆射手/寒冰菇等），1280同名图。

**正常开局用卡建阵（不锁波次/不注入阳光）**
- 按真实时间线让 `rt.Step()` 1300 ticks（13s），每有卡就调用真实 `LevelRuntime.TryPlant(slot,col,row)`（免费传送带卡正常扣卡/正常进传送带流水）；未篡改波次倒计时。
- 结果：`arrivalsSeen=13, used=13, plantedSum=13, alivePlants=13, liveRows=[0,1,2,3,4,5]`。
- 分路：row0 PUMPKIN/MAGNET_SHROOM/CACTUS；row1 **PEASHOOTER**/STARFRUIT；row2 LILY_PAD×2；row3 LILY_PAD；row4 CACTUS/SPLIT_PEA/**PEASHOOTER**；row5 CACTUS/PUMPKIN。真实开局13秒已建立跨全部6行的13株，远超过“两排左右”。
- 战斗期间雷雨闪电仍正常（截图可见闪白与右侧僵尸波次来袭），说明 conveyor 在 Stormy 正常推进。
- 截图：`work/w5-research/r157-final/r157-rain-800_r157-rain-800_rain_opening_plants_two_rows.png` 及1280版。

### 测试更新
- `tests/PVZGodotZP.Core.Tests/W4Level410R141Tests.cs::Level410_Conveyor_8PoolWeights_Rules_Ramp_Intervals` 更新为 R157 数据期望：start100/entry225/spacing25/speed1/free、pool含PEASHOOTER20共9项、intervals全100。其余规则断言原样。

## 门禁（本席实跑，均在改动后）
- `dotnet build PVZGodotZP.sln -c Debug`：exit0，0 errors；`work/w5-research/r157-final/build.log`。
- Core full：**2067 passed / 0 failed / 0 skipped**；`work/w5-research/r157-final/core.log`。
- `--validate-data`：exit0，levels=50 plants=49 zombies=33 waveTable=50 actors=82 cards=50 crossIssues=0；`...\validate.log`。
- LevelScene 1-1 selftest headless：**239/0**；`...\r157-selftest.log`。
- R157RainConveyorProbe：800 **10/0**、1280 wide **10/0**；R145MowerPoolProbe exit0。
- `git diff --check`：exit0。**未 commit。**

## 改动文件
- `src/Level/LevelScene.cs`（pool cleaner idle scale=.8 anchor -4,+11；land/roof不动）
- `src/Data/Levels/4-10.json`（100tick cadence/start100/entry225/spacing25/+PEASHOOTER20；speed1/free/slide4保持）
- `src/Level/LevelRuntime.Modes.cs`（密集传送带 AddCard 兜底不再+40；用卡后 offset 以max(spacing,50)保持连续）
- `tests/PVZGodotZP.Core.Tests/W4Level410R141Tests.cs`（R157期望）
- 新增探针 `src/Dev/R157RainConveyorProbe.cs/.tscn`
- 本报告。

## 证据索引（`D:\all\项目\DSH工作区\work\w5-research\r157-final\`）
`build.log`, `core.log`, `validate.log`, `r157-selftest.log`, `r157-rain-800.log`, `r157-rain-1280.log`, `r157-mower-pool.log`, `r157-mower-pool_pool_cleaner_idle_full.png`, `r157_mower_crop_x4.png`, `r157-rain-800_r157-rain-800_rain_belt_full_10_packed.png`, `r157-rain-800_r157-rain-800_rain_opening_plants_two_rows.png`, `r157-rain-1280_...`（同名1280）。
