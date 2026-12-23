# ROUND11 PROBE FIXES — R5-P2 (R161 HD 动画判定) + R5-P3 (R129 conveyor/no-chooser + 边界)

状态：基于 9cfb5fb（HEAD，未 commit）；仅修探针期望/证据，不改产品逻辑。对应
`docs/INDEPENDENT_REVIEW5_VISUAL_R141.md` R5-P2/R5-P3 与 `docs/INDEPENDENT_REVIEW5_DATA_R141.md` R5-D2。
前序 R4-D1/R4-P1 修复 docs/VASEBREAKER_R141.md §9 保留。

## R5-P2 — R161 HD + seed 424243 的 "m20 != m40" 计数启发式误报

根因：`R161RakeProbe.cs` 用「相对 baseline 的变化像素数」来证动画：旧条件含
`m1 != m20 && m20 != m40`。HD 重采样下 f20/f40 的覆盖计数可能恰好相同（review5 复现：1245==1245），
但图像实际不同（PIL 全图 10662 px、不同哈希）。该断言假定计数不同，不是动画事实。

修复（仅探针）：
- 新 `MaskedPairDiff(before, placed, first, second, region)`：只在 `before→placed` 的 placement footprint
  mask 内，直接比较 first 与 second 两个帧的像素是否不同；与「相对 baseline 覆盖数」无关。
- clean-anim check 保留原 m>0 基线存在性，并新增成对断言：`f0→f1、f1→f20、f20→f32、f32→f33、f33→f40、f20→f40`
  分别 >0（去掉 m1!=m20 及所有 count 不等启发式）。细节日志输出每个 `maskedPairDiff` 数。

真窗实跑（review5 runner 的 HD profile 约定：`r5vis-runner.ps1 -Hd -Seed 424243`，输出到 work/runs）：
| run | 结果 | maskPlace | maskedVsF0 f1/f20/f32/f33/f40 | maskedPairDiff f0→1 / 1→20 / 20→32 / 32→33 / 33→40 / 20→40 |
|---|---|---|---|---|
| r11v_h161_43 (800x600, HD, seed424243) | **33/0 exit0** | 825 (region 340,40,240,190) | 770 / 824 / 824 / 824 / 825 | 770 / 824 / 370 / 236 / 276 / 373 |
| r11v_h161_169 (1280x720 -Wide, HD, seed424243) | **33/0 exit0** | 1247 (region 567,48,289,229) | 1160 / 1245 / 1245 / 1245 / 1245 | 1160 / 1234 / 571 / 366 / 439 / 577 |

→ HD+424243 的 f20 与 f40 覆盖计数仍相等（800:824==824, wide:1245==1245），但 direct masked pair diff
20→40 = 373 / 577 >0，正确判为动画在变。默认 seed(20261213) non-HD 双窗重跑仍各 33/0。
（实跑日志：work/runs/r11v_h161_{43,169}/run.log；默认 seed 日志 work/r161-rake{,-wide}.log）

## R5-P3 — R129PoolPreviewProbe 的旧 chooser/conveyor 假设与自设边界

1) **3-5 / 3-10 是 conveyor 无 chooser（data 驱动）**：
   - 旧代码 `isPoolLevel = levelId.StartsWith("3-")` 就对所有 3-* 调 `BootChooserAsync(chooser:true)`，
     `SeekTo(IntroEndTick)+AdvanceChooserForTest` 后成 LawnLay/ui=None；随后 `VerifyPoolAsync` 断言
     `rt.Phase==Chooser && ChooserEnabled && UI==Interactive` 失败，捕获/隔离 mask 全 0 连锁。
   - 修复：按 `definition.SeedBank.Mode == "chooser"` 决定 `poolChooserLevel`；3-5/3-10 的
     `seedBank.mode=conveyor` → `BootChooserAsync(chooser:false)`，并走 **Intro preview hold** 捕获。
     chooser关的 real+interactive+english 断言保持不变；conveyor关改断言：
     `Phase==Intro && !UsesSeedChooser && IsConveyorActive && UI!="Interactive"`。
     close/reopen 同样按 `poolChooserLevel` 要求相应状态（chooser 还 Interactive；conveyor 还 Intro/
     no chooser/conveyor），其它 plan/count/slots/actors/anim 断言不变。
   - 非 chooser 捕获时间：不是 raw 4500，而是 `SeekTo(4500 + _daveShiftTicks)`。3-5 有 dave 701 →
     `_daveShiftTicks=2500`：旧 raw4500 实际 effective tick 2000，CameraX=-126.2，预览在屏外（且本轮先恢复
     chooser 前也看到 mask0）；改后 tick=7000 camera=380（有效预览 hold），introEnd=8500。3-10 shift0 →4500。
     修复后3-5实图 work/r11-r129/r11-r129-43_3-5_chooser.png 是完整街景预览（非pool空画面）。
   - 3-5 slot jitter：旧检查以 `base..base+jitterX(50)` 为范围；LittleTrouble 数据 `JitterOffsetX/Y=-25,
     JitterX/Y=50` → 正确区间 `base-25 .. base+25`。R129 改为 `min=base+street.JitterOffsetX/Y;
     slot.X>=min && <min+JitterX/Y`（源 LevelSceneMath.ApplyStreetZombieJitter）。修复后3-5 slot geometry全过。

2) **3-4 Z_05 (Pole Vaulter) 的边界自设假设**：
   - 旧 `MeasurePreviewPixelsAsync`/`VerifyPoolAsync` 要求每个 actor `BoundaryHits==0`（no silhouette
     touches viewport edge）——这是探针假设，不是源门禁。3-4 的 Z_05 可在合法 col4；杆尖让
     boundaryHits=6 (800, bbox右799) /7 (1280, bbox右1279)，被误判。
   - 修复：PixelMask 新增 `RightHits`；`PreviewBoundaryAllowed(id,mask)` = `BoundaryHits==0` 或
     （`id=="Z_05"` 且 `BoundaryHits==RightHits` 且 `BoundaryHits<=16`）。其余 actor、其余三边全部
     原样 `BoundaryHits==0`；per-actor `pixels>=60` 与每 actor 可见像素断言保留。
     （<=16 是已观测 6/7 的探针小容差，非产品规则；日志会打印 boundaryHits/rightHits/violations。）
   - `MeasureMask` 同时记录 RightHits；每 actor 细节输出 `boundaryHits=... rightHits=...`。

R129 真窗重跑（seed 20261213，默认全 3-1..3-10）：
- 800x600: **R129 SUMMARY pass=404 fail=0 exit0**（work/r11-r129-43.log）
- 1280x720: visible=1066x600 **R129 SUMMARY pass=404 fail=0 exit0**（work/r11-r129-169.log）
（之前 review5 363/41 exit1；404 pass = 原 363 + 修复的 41。）

## Round11 验证
- build 0 error；**Core 全量 1851/0**（本轮无 Core 改动，仅探针；其它席可能并行增量）；validate-data
  exit0 LEVELS OK/crossIssues0；CoordinateGate PASS(187 files)；LevelIdGate PASS(168 files)。
- R161: default seed non-HD 双窗各 33/0；HD seed424243 双窗各 33/0（见上表）。
- R129: 双窗各 404/0 exit0。
- 1-1 selftest: **239/0**（备份 config→临时 auto_collect=false→finally恢复）。
- 仅改 src/Dev/R161RakeProbe.cs、src/Dev/R129PoolPreviewProbe.cs、docs（本文件 + VASEBREAKER §10 + R4D2 文档 R129 行）；未改产品逻辑；未 commit。

## 限制
- 未对其它 chooser level/随机种子逐一重跑 R129；默认 seed + 两窗已绿，3-5/3-10 采用数据决定模式。
- boundary <=16 仅是 Z_05 右缘杆尖容差；若未来真实像素边界变化需复核 source placement。
- R161 HD run 使用 review5 runner 的隔离 HD profile（与 review5 同 tag 规则）；它不是默认配置回归。


Round13 后续：R129 的 default-seed 硬编码 ExpectedPoolMix/ExpectedIds 已删除，改为按当前 seed 的 WaveZombiePlan 用 source formula 重算；HD+seed424243 双窗 412/0、default 双窗 404/0（见 docs/ROUND13_R129_SEEDED_MIX_R141.md）。


Round16 后续（R7-P1）：原 Z_05-only/16px 边界豁免已移除，改为源格位推导（仅最右列且纯右缘可触边）；seed987654321 双窗 408/0，见 docs/ROUND16_R129_SOURCE_BOUNDARY_R141.md。


Round22 后续（R10-P1）：R129 边界谓词按源行位补上“底行底边”合法接触（并记录 Left/Top/Bottom hits）；seed1618033988 双窗 402/2→404/0，default 404/0、987654321 408/0、HD424243 412/0；见 docs/ROUND22_R129_SOURCE_BOTTOM_BOUNDARY_R141.md。
