# W5 紫卡九植物 第二轮独立视觉复核 — R152

> 对象：`D:/all/项目/PVZGodotZP` HEAD **9586afef7612ebe423e48b758fce7585260bf08d**（即 `9586afe`，含 R151 FIX；开始时 tracked 树干净）。
> 只读；本席仅新增本文件，未改产品/测试，未 commit。证据：`D:/all/项目/DSH工作区/work/w5-research/r152-purple-visual/`。
> 上轮：`docs/INDEPENDENT_PURPLE_VISUAL_R151.md`（基线 043f4e3）。

## 结论：**FAIL（1 个新视觉回归）；上轮 V-F1..V-F5 与主要证据缺口均已关闭**

- 上轮阻断 **V-F1 Imitater washed-out 没上屏 → 已修复 PASS**。
- 上轮 **V-F2 卡面越框 → 溢出消失，但过度缩小成 NEW FAIL（见 R152-V1）**。WinterMelon/CobCannon 卡图现在只有约 21px / 15.6px 框宽，原始 1x packet 图是 35×37 / 26×44，chooser/bank 和两个分辨率都明显缩成小点。仍是卡面还原 FAIL。
- 上轮 V-F3 Cob READY 闪、V-F4 粒子层、V-F5 卡面/ghost washed+紫标、V6 Spikerock 遮挡、R150 ghost 假截图证据：**均已关闭**（见下表）。

## 1. 上轮 FAIL/缺口逐条复核

| R151 ID | R152 结果 | 本轮独立证据 |
| --- | --- | --- |
| **V-F1** washed-out 没上屏 | **PASS / 已关闭** | [ReanimPlayer.cs](<D:/all/项目/PVZGodotZP/src/Presentation/Reanim/ReanimPlayer.cs>) L1133 现在 `Material = _imitaterFilterMaterial`（单遍 player 本体），shader 改源版 HSL。本席 scratch（仓外拷贝 HEAD）诊断 800/1280 同为 `playerMaterial=ShaderMaterial filterMaterial=True`（`r152-800.log` L465、`r152-1280.log` L464；上轮同处是 null）；`r152-800/imitater_filter_after.png` 并排普通 Peashooter(鲜绿) 与 copy(苍白) 肉眼差明确；区域 HSV sat 0.934→0.742。作者 R149 probe 另给 `bodyMat=True same=True`、copy S=.607 vs normal .813、less .663，800/1280 各 21/0（`i-800.log` L238/L242/L246、L450；`i-1280.log` L449）。 |
| **V-F2** 种子包越框 | **溢出已关；NEW FAIL（R152-V1）** | 800/1280 chooser、bank A/B 的 Winter 冰帽不再越顶，Cob 不再压左邻卡。但图缩成小点；`cards.json` L130-133/L166-181 把源绝对 aScale `.26/.35` 直接当“相对 scale”填入 → `RuntimeSeedPacket.cs` L378/L386 `frameWidth=60*.26=15.6px`(Cob)、`60*.35=21px`(Winter)；见下节。 |
| **V-F3** Cob READY 全株/反相闪 | **PASS / 已关闭** | 新 `SetTrackColor`（[ReanimPlayer.cs](<D:/all/项目/PVZGodotZP/src/Presentation/Reanim/ReanimPlayer.cs>) L889/L905）只覆写 `CobCannon_cob`；[PlantZombieActors.R148Cob.cs](<D:/all/项目/PVZGodotZP/src/Presentation/Actors/PlantZombieActors.R148Cob.cs>) L44-L45 用 `clamp(200*abs(37-age)/37+55)`。R150G 800/1280 各 9/0：`matched=75/75 min=0.2157 max=1.0000`，其他轨+body 白（`gap-800.log` L441、`gap-1280.log` L441）；截图 `gap-800/cob_ready_single_track.png`。 |
| **V-F4** 粒子层 | **PASS（代码/源映射）/残余未隔离像素** | [LevelRuntime.Update.cs](<D:/all/项目/PVZGodotZP/src/Level/LevelRuntime.Update.cs>) L500-502：BlastMark=`RowBandZ.Ground(TargetRow,2)`；Popcorn=`Projectile(TargetRow)+1`；[LevelRuntime.Particles.cs](<D:/all/项目/PVZGodotZP/src/Level/LevelRuntime.Particles.cs>) L296/L325 Winter 两重载=`Projectile(row)+1`；`ImitaterComponent.cs` L82=`ZOrder.Top`（[Actor.cs](<D:/all/项目/PVZGodotZP/src/Presentation/Actors/Actor.cs>) L930-L935 会映到 TopParticle591）。`cob-800/cob_exploded.png` 现在画面里能看到 Popcorn 后方的黑色爆炸底纹。**未做 BlastMark 单独隔离像素**；见残余风险 1。 |
| **V-F5** Imitater 卡面/ghost 未 washed+自造紫标 | **PASS / 已关闭** | 紫方块已删除（[RuntimeSeedPacket.cs](<D:/all/项目/PVZGodotZP/src/Level/RuntimeSeedPacket.cs>) Draw L326 区段无 badge）；卡面 target 用新 `BakeWashedOutArt`（同文件 L1520+）；`i-800/imitater_dialog.png` 40 张目标卡均淡灰洗白、无紫标；`i-800/imitater_bank_target.png` 淡色 Peashooter+100；`gap-800/ghost_Imitater_Peashooter.png` 与 `r152-800/ghost_IMITATER.png` ghost/preview 都淡白。 |
| 作者 R150 ghost 截图无效 | **PASS / 已关闭** | R150 probe 现已设持久 `_demoPointer`；`gap-800/ghost_Imitater_Peashooter.png` 画面真正显示苍白 ghost+valid preview；`gap-800/ghost_Imitater_invalid_pool.png` ghost 在、pool 格 preview 无；`gap-800.log` L434 PASS。**本席独立 scratch**（`_demoPointer`）同样 20/0 × 800/1280：9 卡 valid ghost+preview 本体、invalid 隐藏 preview（`r152-800.log` L468、`r152-1280.log` L467）。 |
| Spikerock hidden tracks 未视觉证实 | **PASS / 已关闭** | `sr-1280/spikerock_hidden_hp300_unobstructed.png` / `..._hp150_unobstructed.png` 无 Garg 遮挡：可见 HP300 比 HP150 少一层尖刺；`sr-1280.log` L216-219 PASS；该 probe 9/0 且真车 Z_13/Z_23 hit PASS（L226-233）。 |
| 作者 R149 报告 `fps12`、P45 shadow evidence 等文字错误 | 已修正（非产品） | P45 shadow 现已无 `base scale=1.3` 错字；P41 reanim walk/eat/death 空串；未再计入。 |

## 2. NEW FAIL：R152-V1｜WinterMelon / CobCannon 卡图修复过头，过小（新视觉回归）

- **证据图**：`gap-800/chooser_all9.png`、`gap-1280/chooser_all9.png`（底行 200 的 Winter 只剩一小片蓝色，500 的 Cob 只剩一小团绿/黄）；`gap-800/bank_purple_A.png`、`gap-800/bank_purple_B.png` 及 1280 同。本席放大：`r152-purple-visual/chooser_bottom_x2.png`、`bankA_x2.png`、`bankB_x2.png` 中 Winter 与 Cob 在各自 50×70 紫卡里只有原来的约 1/3~1/4 大，留大片空紫底；Cattail/Gatling/Twin/Gloom/Gold/Spikerock 尺寸正常。
- **数值**：`cards.json` R151-FIX 给 COB `scaleX/Y=0.26`（L130-133）、WINTER `0.35`（L178-181）、MELON_PULT `0.35`（L166-169）。这些是源在 **200×120/160×120 大缓存** 上的绝对 aScale（源 `SeedPacket.cpp` L345-L349、L413-L418；cards evidence 自述“larger cache geometry is not enabled here”）。本仓仍是 120×120 cache，[RuntimeSeedPacket.cs](<D:/all/项目/PVZGodotZP/src/Level/RuntimeSeedPacket.cs>) L378/L386 把 ActorArtScale 当**相对** 0.5 的倍率 → 画出 60×.26=**15.6px** 的 Cob 框、60×.35=**21px** 的 Winter 框。原版 1x 的 `packet_plants.png` cel7/cel11 可见 alpha bbox 为 **44×26** / **37×35**（本席用 PIL 量得）；旧 R151 的 60px 过大，这次改成了约 1/3 大小，同样不对。MELON_PULT(P40) 同病（非九卡，不计入本表但同修）。
- **为何 gates 没抓住**：`R150GapProbe` 只查 `chooser has all 9`、bank 价目/名和 ghost Name（`gap-800.log` L186/L215/L426 等），没有断言卡图 bbox 或 relative scale。建议下一步按源缓存几何算相对倍数/偏移（Twin `.45→.9` 才是参考做法），或复现 160/200 wide cache；并给 Winter/Cob/Melon 卡图 bbox 加 pin（防止再越框/再缩小）。

## 3. 本轮 gates（HEAD 9586afe 真仓实跑）

- build：**0 errors**（190 warnings，均为 Dev probes / 旧可空告警；build.log L391-L392）。
- Core full：**2064 / 0 / 0 skipped**（core-full.log L4）。
- validate-data：exit 0，`LEVELS OK levels=50 plants=49 zombies=33 actors=82 actorPlants=49 cards=50 crossIssues=0`（validate.log L11）。
- LevelScene 1-1 selftest：**239 / 0**（selftest.log L1379，exit0）。
- 真窗复核（Windows/OpenGL，非 headless，`--width` 真设窗口，PNG 尺寸核验）：R150Gap **9/0 ×2**、R149 **21/0 ×2**、R151TargetLayer **6/0 ×2**、R148Cob **20/0 ×2**、R146P1 **12/0 ×2**（`p1-1280.log` L13：`logical=(1066,600) render=1280x720 requested=1280`）、R147P2 **16/0 ×2**、R147Spikerock **9/0（1280）**、本席 scratch **20/0 ×2**。全部 exit0；stdout 无 not-found/missing/error/exception。

## 4. 残余风险 / 未验证（不把上轮已关闭项重新打回）

1. **BlastMark 仍未孤立像素验收**；且 `RowBandZ.Ground(row,2)` 落到 `At(row,-10)`，而 `GraveOffset=-10`（[RowBandZ.cs](<D:/all/项目/PVZGodotZP/src/Core/RowBandZ.cs>) L80），与墓碑槽同 z；严格说源 RENDER_LAYER_GROUND 在墓碑之下。本轮测试行无墓碑，未观察到遮挡回归，属低风险。
2. 新增 R147Spikerock 真车 probe 在生成 Z_13 时 `sr-1280.log.err` L76 出现既有告警 `ReanimPlayer: animation 'anim_walk' not found in 'Zombie_zamboni'`（上轮 probe 未生成 Z_13，所以未出现）；不是九紫卡改动/本席不判紫卡 FAIL，但建议另开单查 Zomboni 入场动画。
3. 作者已明列且本席未重验：真实 Boss/梯子关卡端到端（F-07）、highground 真实场景、R149 完整 midlevel replay/mid-morph 重放、对话框原版 LawnDialog 材质/按钮/tooltip 仍为简化版、音频无实录听感。
4. 真窗仍是探针 tick 驱动定格，不是完整自然游玩/录屏；逐帧 blink 与 1280 全图未逐张放大目检。

## 5. 关键位置

- 本轮 gates：`build.log`、`core-full.log`、`validate.log`、`selftest.log`（均在 `D:/all/项目/DSH工作区/work/w5-research/r152-purple-visual/`）。
- 新 FAIL 图：`gap-800/chooser_all9.png`、`gap-1280/chooser_all9.png`、`gap-800/bank_purple_A.png`、`gap-800/bank_purple_B.png`、裁图 `chooser_bottom_x2.png`、`bankA_x2.png`、`bankB_x2.png`。
- 关闭证据：`i-800/imitater_wash_compare.png`、`i-800/imitater_less_wash_on_screen.png`、`i-800/imitater_dialog.png`、`i-800/imitater_bank_target.png`、`gap-800/ghost_Imitater_Peashooter.png`、`gap-800/ghost_Imitater_invalid_pool.png`、`gap-800/cob_ready_single_track.png`、`sr-1280/spikerock_hidden_hp300_unobstructed.png`、`sr-1280/spikerock_hidden_hp150_unobstructed.png`、`cob-800/cob_exploded.png`。
- 本席 scratch 证据：`r152-800/imitater_filter_after.png`、`r152-800/ghost_*.png`/`invalid_*.png`、`r152-800.log`/`r152-1280.log`。
