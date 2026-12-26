# W5 紫卡 最终定向复核签署 — R153（PASS）

> 对象：`D:/all/项目/PVZGodotZP` HEAD **5194281121eaa4134d46468981143b474ba0260e**（`5194281`，含 `docs/W5_PURPLE_R152_FIX.md` 所载修复）。开始时 tracked 树干净。
> 只读定向复核：只验证 R152 仍开放的 visual R152-V1 卡面缩放 / ghost 材质泄漏，以及同轮 data evidence、mech F-05 / N-01 / F-09；不扩新范围。本席仅新增本文件，未改产品/测试，未 commit。
> 证据：`D:/all/项目/DSH工作区/work/w5-research/r153-purple-visual/`；独立 scratch = `r152-purple-visual/scratchproj`（仓外拷贝，已增量覆盖 9586afe→5194281 的 src/data 并重建；本席加了 ghost-leak 断言）。

## 结论：**PASS** — 本轮指定复查项全部关闭；未在本轮范围内发现新 FAIL

| 上轮余项 | 本轮判定 | 本轮独立证据 |
| --- | --- | --- |
| **visual R152-V1** Winter/Cob 卡过小（另 MELON） | **CLOSED / PASS** | 真 wide cache 实现：cards.json WINTER `cacheWidth=160,height=120,originX=40,scale .7,offset(6,10)`；COB `200x120,origin(20,20),scale .52,offset(1,13)`；`RuntimeSeedPacket` frameWidth 乘以 `NativeWidth/120`。R150Gap 800/1280 bbox pin PASS：Melon 37×33、Winter 37×35、Cob 44×26（pos/width ±1px，height ±2.25px pose差）；`gap-800.log` L191、`gap-1280.log` L191。本席看 R153 的 chooser_all9/bank A/B 800/1280 及 2x 裁图：Winter 蓝冰帽、Cob 炮车、Melon 西瓜恢复满幅且不越框；`chooser_bottom_x2.png`/`bankA_x2.png`/`bankB_x2.png`。 |
| **N-01 ghost 漂白泄漏** | **CLOSED / PASS** | `LevelPlantPoseView.ClearImitaterCopyFilter` + 每帧非 Imitater 分支显式 clear + `ReanimPlayer.ClearImitaterWashedOutFilter`（仅清自己 filter material）；R150Gap `gap-800.log` L440 / `gap-1280.log` L440 PASS `ghostMat=null previewMat=null`，截图鲜绿。**本席独立 scratch 新增断言**：Imitater(target Peashooter) ghost 后切普通 PEASHOOTER（同 poseKey），`r153-800.log` L455、`r153-1280.log` L454 PASS 两者 Material=null，`r153-800/ghost_ordinary_peashooter_after_imitater.png` 正常鲜绿；scratch 21/0 × 两尺寸。 |
| **mech F-05** 模板进食序 | **CLOSED / PASS** | `PlantStackRules.SlotOf(ActorInstance)` 按 Imitater target 分类，`GetPlantsOnLawn` 改调实例级；R151TargetLayer 800/1280 各 9/0：真实 Z01 `FindPlantTarget` 选中 Imitater-PUMPKIN 模板 handle25（不是先插的 Sunflower24）（`layer-800.log` L437），真 chew firstTick=11，模板 HP300、Sunflower 仍300（L439）；800/1280 同 PASS L437-439、SUMMARY L451。 |
| **mech F-09** 几何/high-ground 残余 | **CLOSED（按定向范围）/ PASS，带原有边界** | Z21 BodyHeight94、Z26 Boss bodyRect(700,80,90,430)+零 attack、Z33 Garg 同 rect(-17,-38,125,154)；`MelonSplashRules` 用 live BodyHeight，HomingSpike `OverlapsLockedTarget` 增 bodyHeight；`ActorSceneBridge.RefreshHighGroundStates` 每 Bridge.Tick 由源谓词写 `OnHighGroundUpdates`。`layer-800.log` L438 PASS `plantUpdates=1 zombieUpdates=1`；Core 2064/0 包含几何/边界 pins。**真实 retail 没有 HIGH_GROUND row，live `OnHighGround` 只能测到 false；真正 high-ground 关卡 E2E 仍未验证（既有边界，不阻断）。** |
| **Data evidence 残留** | **CLOSED / PASS** | 只查 P41..P49：递归 evidence 无 `dataOnly`/`not yet implemented`/`bodyless`/`pending`；P43 plantSleep 已改事实、P49 reanim 记 `format.fps=48`（不是 fps12）、P42 顶层 2500（无 1500）、P44 `anim_shooting16f@30 counter50`。P44/P48 的 `fps12` 是真实 reanim fps，合法。 |
| **回归（上轮已关的 visual）** | **仍 PASS** | R149 21/0 × 800/1280（滤镜 active root + 上屏 HSL）；R148Cob 20/0 ×2；R150 的 Cob 单轨 READY、cob_launch 169、ghost/preview valid-invalid 仍全部 PASS。 |

## 本轮抽跑门禁 / 关键 probe（全部 exit 0）

| 项 | 结果 | 证据 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug` | **0 warnings / 0 errors**（增量） | `build.log` L9-L10 |
| Core full | **2064 / 0 / 0 skipped** | `core-full.log` L4 |
| validate-data | `LEVELS OK levels=50 plants=49 zombies=33 actors=82 projectiles=16 cards=50 crossIssues=0` | `validate.log` L11 |
| LevelScene 1-1 selftest | **239 / 0** | `selftest.log` L1379 |
| 真窗 R150GapProbe 800 / 1280 | **11/0**, **11/0** | `gap-800.log` L454、`gap-1280.log` L454 |
| 真窗 R151TargetLayerProbe 800 / 1280 | **9/0**, **9/0** | `layer-800.log` L451、`layer-1280.log` L451 |
| 真窗 R149ImitaterProbe 800 / 1280 | **21/0**, **21/0** | `i-800.log` L450、`i-1280.log` L449 |
| 真窗 R148CobProbe 800 / 1280 | **20/0**, **20/0** | `cob-800.log` L258、`cob-1280.log` L257 |
| 本席 scratch（更新到 5194281 + ghost-leak 断言）800 / 1280 | **21/0**, **21/0** | `r153-800.log` L470-471、`r153-1280.log` L469-470 |

stdout 无 not-found/missing/ ERROR / Exception / FAIL；stderr 只有既有 FinalWave/Rake/Z 'no animations found' 与一条退出 ObjectDB 泄漏警告。

## 残余风险（均为既有边界，不是本轮 FAIL）

- 真实 Boss/ladder/Dying 的 CobBig 关卡 E2E、mid-morph/Replay 重放、原版 ImitaterDialog 完整材质、BlastMark 单独像素隔离、真实音频听感、真实 high-ground 地形（retail 无 HIGH_GROUND row，live 恒 false）仍未直验。
- 上轮已记的既有 `Zombie_zamboni 'anim_walk' not found`（R147Spikerock probe 生成 Z_13 时的 stderr 警告）本轮未再跑该 probe、未处理；属非九紫卡既有事项，不属本轮范围。
- R152 V1 bbox pin 容许高度差到 2.25px（wide-cache reanim pose 与旧1x预烘sheet pose 的差异）；位置/宽度与源一致至1px内，目检正常，不判 FAIL。

## 证据关键文件

`r153-purple-visual/gap-800|1280/chooser_all9.png`、`bank_purple_A.png`、`bank_purple_B.png`、`ghost_ordinary_peashooter_after_imitater.png`、`r153-800|1280/imitater_filter_after.png` / `ghost_ordinary_peashooter_after_imitater.png`、`layer-800|1280/imitater_pumpkin_first_chew.png`、`r153-800.log` / `r153-1280.log`、`build.log|core-full.log|validate.log|selftest.log`、2x 裁图 `chooser_bottom_x2.png`/`bankA_x2.png`/`bankB_x2.png`。
