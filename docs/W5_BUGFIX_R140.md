# W5 Bugfix R140 / R141 — 四个主线后验收反馈（未 commit）

> 基线 HEAD `71b86a3`（工作树含本轮修改，未commit）。报告覆盖：Zamboni烟雾残留、商店中文弹窗、16:9泳池Fog转场右边界、3-10行选择的SmoothWeight/Float32源码对齐。证据根目录：`work/w5-research/r140-bugfix/`、`work/w5-research/r141-fog-wide/`。

## 1) Zamboni 死亡/移除后 attached smoke 残留 — 已修，真窗过

- 根因：`UpdateZamboniLowHealthSmoke`/`UpdateZamboniSpikeSmoke` 把 `ParticleEffectNode` AddChild到 actor 的父层（row层，和Actor同级）。`ZombieActor.PrepareForRemoval()` 会先 `if (_limbParticles.Count == 0) return;`，两个烟节点都在该早退之后被忽略；actor/父层节点消失后smoke仍留在树上并被绘制。源 `Zombie.cpp DieNoLoot 7426-7449`→`AttachmentDie` 在实际移除时杀 attached smoke；`ApplyBurn 8691` burn时detach；dying期间 smoke仍跟随/保留。
- 修复（`PlantZombieActors.World3R116.cs`/`World3R117.cs`/`PlantZombieActors.cs`）：
  - 新增 `ReleaseZamboniLowHealthSmokeAttachment()`（含公开只读 `ZamboniLowHealthSmokeNode`）与 `ReleaseZamboniSpikeSmokeAttachment()`：从父层RemoveChild立即不绘制、QueueFree、清空字段及anchor-valid。
  - `PrepareForRemoval()` 开头无条件释放两节点（在 `_limbParticles.Count==0` 早退之前；覆盖 DieWithLoot/AshDeath/一般桥移除）。不在 dying 开始销毁：低血烟只在真实移除时释放；spike wheelie1烟仍贯穿280t dying。
  - `ApplyVisualStateCore` 的 `AshDeathStarted` 分支先释放两节点（对应 ApplyBurn detach），再 `ApplyAshDeath()`。
- 真窗（非headless，800×600，真实LevelScene 5-10，Z_13）：`R140ZamboniSmokeProbe.cs/.tscn`
  - 修前：`zamboni_before.log`；low-health lethal后 ownerRemoved=True 但 nodeValid=True/inTree=True/ref未清；spike路径owner移除后同一旧node仍valid/inTree=True，`LiveParticleCount=14`。截图 `01_low_health_smoke_before_death.png`、`02_low_health_after_death.png`、`03_spike_death_smoke_before_death.png`、`04_spike_death_after_removal.png`。
  - 修后：`zamboni_after.log` **5/0 PASS**：low-health节点死亡前在树；ownerRemoved=True后 nodeValid=False/inTree=False/ref null/namedInTree=0；spike死亡前节点在树，280t dying→owner移除后 nodeValid=False/inTree=False/getter null/namedInTree=0。

## 2) 商店购买类弹窗中文被硬覆盖英文 — 已修，真窗过

- 根因：`StoreScreenOverlay.LoadStrings` 在已载入 `store_strings.json` 的zh表后，`_chinese`分支又把 `BUY_ITEM_HEADER/BUY_ITEM/NOT_ENOUGH_MONEY/CANNOT_AFFORD_ITEM/MORE_SLOTS/NOW_YOU_CAN_CHOOSE_X_SEEDS` 六键覆盖成英文。实际zh表已有全部译文（含 VISIT_TREE_* 与 DIALOG_BUTTON是/否/确定）。
- 修复：删掉六键硬覆盖，保留已载入zh表；`T(key, EN fallback)`仍用于缺失键，EN表不变；字体/按钮逻辑未改（cn19/cn15/cn19）。
- 真窗（非headless，800×600，真实 StartupAssets 加载zh-Hans与en，StoreScreenOverlay真实绘制）：`R140StoreZhProbe.cs/.tscn` **7/0 PASS**（`store_after.log`）
  - zh购买确认：`购买这个物品？` / `你确定要购买这个物品吗？`，按钮 `[是,否]`，字体 title=cn19 body=cn15 button=cn19 hover=cn19；截图 `store_zh_buy_confirm.png`。
  - zh余额不足：`钱不够` / `你还买不起这个物品。消灭更多僵尸来赚金币吧！`，按钮 `[确定]`；截图 `store_zh_not_enough.png`。
  - zh更多卡槽：`更多卡槽！` / `现在每关你可以选择携带 7 颗种子了！`（%d已替换7），按钮 `[确定]`；人工目查截图中文字清晰：`store_zh_more_slots.png`。
  - EN仍为 `Buy this item?` / `Are you sure you want to buy this item?` / `[YES,NO]`；截图 `store_en_buy_confirm.png`。
- 更新可能假设中文下是EN的探针：`R137StoreWideProbe.cs` 的zh分支改为读取zh标题/正文/更多卡槽（含“7 颗种子”）/余额不足，并把 `_lang=="zh"` 放宽为 `StartsWith("zh")`；EN断言保持。默认en模式未改；该旧全量探针本轮只编译未整轮重跑。

## 3) 16:9泳池Fog chooser→battle转场右边界 — 边界安全余量已加固；真窗未捕获正gap（限制明示）

- 检查：`LevelScene.Fog.DrawFog` 只在 `span.End.X>800.01` 走宽屏扩展，`visibleRightLocal=span.End.X - _fogLayer.Position.X` 再用 `FogRules.RightColumnCopyCount(cel.X,celWidth,visibleRightLocal)`；`_fogLayer.Position`由ApplyBoardShift按 `-StageCameraX+BoardShift+shake` 更新；4:3只画原来的1份copy，完全未改。
- 真窗：新 `R141FogWideProbe.cs/.tscn`，1280×720 OpenGL真窗（宽屏 setting=true），真实LevelScene 4-1/4-2，`--natural=1`用runtime.SeekTo(ChooserEntry)完整过intro滚雾（4-2 fogOffset665/countdown200），真实 `LevelScene.ConfirmChooser` 选卡确认，随后每帧 `ProcessFrame+FramePostDraw` 读 `_lastFogRightCopyCount/_lastFogCoveredRightX`、layer.Position、StageCameraX、runtime.CameraX、WsSpan，覆盖chooser→LawnLay→ReadySetPlant→Battle。
- 结果（`work/w5-research/r141-fog-wide/fog_postdraw.log`等）：修复前逐帧**没有捕获到正gap**（gapFrames=0）；4-2最紧剩余覆盖 margin≈-1.22px，另有早期采样达 -0.10px；4-1约 -0.57px~；即边界覆盖贴近0、可能受浮点/raster取整影响。没能在本席探针实际拍出用户所述明显缺块，这一限制不应夸大。
- 修复：`DrawFog`宽屏右边界判定加 `wideRightSafetyMargin=1f`（只影响 `extendForWide` 的副本列数请求，提前一个copy切换，绝不改fog网格/opacity/时序/4:3）。修后4-2自然转场逐帧探针 **3/0 PASS**：`gapFrames=0 maxMargin=-3.55px minMargin=-645.85px`、settled Battle copies=2 coveredContent995.02≥spanEnd933；`fog_fixed.log`，截图 `02_mid_f20.png`、`02_mid_f35.png`、切换临近帧`switch_*_rightcrop.png`。
- 未完成额外双窗重跑；4:3未直接真窗复测（仅确认分支不进入、Core全套2028含FogRules）。

## 4) 3-10 行选择 SmoothWeight 与源码不等价 — 已按源式修，Core oracle/文档同步，golden digest同步

- 根因：`WaveRowPicker.SmoothWeight` 旧式 `factor1=2p/(last+1-p)+1` 把刚选中的行反而加重，且factor2也不同；源 `PvzpCommon.cpp:180-195 PvzpCalcSmoothWeight` 是 `expected1=1/p; expected2=expected1*2; advanced1=last+1-expected1; advanced2=second+1-expected2; factor1=1+advanced1/expected1*2; factor2=1+advanced2/expected2*2; clamp(.75*f1+.25*f2,.01,100)*p`。
- 修复 `src/Simulation/WaveRowPicker.cs`：逐行按源float32顺序实现（不是简化代数式），p<1e-6→0保留。刚选行(last=0,second=1)压至0.01下限，久未选行恢复。3-10 PoolOnly两水行/bobsled4x放大不改。
- 测试 `WaveRowPickerR40Tests.cs`：旧 `ReferenceSmoothFactor` 错公式换成 `SourceSmoothWeight` float32源式；旧初值期望0.383333改0.001667；single row .75；更新5行/3行相邻同排率阈值（源式实测约0.0055/0.00675，旧式~0.148/0.32段）；新增 `SmoothWeight_SourceOracle_Grid_ZeroMismatch`：7权重×last0..20×second0..20 = 3,087状态逐位float32对比 mismatch=0。
- 文档 `docs/WAVE_SYSTEM_1.0.0.1051.md:208+` 已改源式并注明旧式错误、源式/旧式同seed配对统计（源式同波相邻同排1.285%，旧错13.265%）。
- 行为纠正后 golden 1-10-battle-r99-head 的 `stateDigest`/`behaviorHash` 随正确行选择改变，已同步 `tests/fixtures/saves/golden-manifest.json` 这两个expected为实际值（其它字段/plantDigest/event等未变），golden重跑30/0。

## 验证汇总（本轮）

| 项 | 结果 |
| --- | --- |
| build | 0 errors |
| Core full | **2028 passed / 0 failed**（新增1个源oracle网格测试） |
| validate-data | exit0，levels50/actors82/actorsZombies33/projectiles13/crossIssues0 |
| LevelScene --selftest | **239/0** |
| golden | **30/0**（需GODOT_BIN+PVZ_EN_DIR/CN_DIR+STARTUP_ASSET_ROOT；1-10 digest按上述源式更新） |
| R140ZamboniSmokeProbe 真窗 | **5/0**（修前1/4 fail失败证据） |
| R140StoreZhProbe 真窗 | **7/0** |
| R141FogWideProbe 真窗 | **3/0**（修前gapFrames0但边界余量贴近0/本席加固） |
| git diff --check | exit0 |

## 改动文件（未commit）

- 生产：`PlantZombieActors.cs`、`PlantZombieActors.World3R116.cs`、`PlantZombieActors.World3R117.cs`、`StoreScreenOverlay.cs`、`LevelScene.Fog.cs`、`WaveRowPicker.cs`。
- 测试/基线：`WaveRowPickerR40Tests.cs`、`golden-manifest.json`、`docs/WAVE_SYSTEM_1.0.0.1051.md`、`R137StoreWideProbe.cs`。
- 新探针：`src/Dev/R140ZamboniSmokeProbe.cs/.tscn`、`R140StoreZhProbe.cs/.tscn`、`R141FogWideProbe.cs/.tscn`。
- 调查文档 `docs/INVESTIGATE_R142_ROW_SPAWN_310.md` 为 investigator 原有未跟踪文件，本席未改。

## 证据边界 / 未做

- Fog 真窗采样未出现正 gap；结论是“边界覆盖余量过紧已加固”，不是已拍到用户报告的整块缺口后逐像素复现。未重跑4-3..4-9逐关或双分辨率过渡；已证实4:3分支不进入。
- ApplyBurn smoke detach分支已代码接入(AshDeathStarted先释放)，但本席真窗探针只直接覆盖low-health真实移除与spike280t移除两路径，没有单独burn触发截图。
- R137StoreWideProbe旧长探针只更新zh期望并编译，未整轮真窗重跑；新R140StoreZhProbe覆盖zh三类弹窗+EN确认7/0。
- 后续高清/商店清晰度/录像新用户请求未在本轮范围。
