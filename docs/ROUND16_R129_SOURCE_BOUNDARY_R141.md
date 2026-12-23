# ROUND16 — R129 边界断言按源格位推导（R7-P1，仅探针）

状态：HEAD a6f84d3，未 commit；仅改 `src/Dev/R129PoolPreviewProbe.cs` + docs，无 production 改动。
对应 `docs/INDEPENDENT_REVIEW7_DATA_R141.md` §4.1/§7 R7-P1。

## 问题
新 seed 987654321 双窗：406 pass / 2 fail exit1（`runs/r7d_s129_43`, `runs/r7d_s129_169`）。10 关的
mix/totals/close-reopen全 PASS；仅 3-2 的 Z_08#10 Football（源合法 slot `(4,3)`，state X=1058）
的 visible-pixels 断言与因此触发的全关边界断言失败（原 bbox 到 viewport 右缘，boundaryHits/rightHits=42@800、
51@wide）。原因：R5-P3 的 `PreviewBoundaryAllowed(actorId,mask)` 只把 `Z_05` 右缘杆尖 ≤16px 作为
特例豁免——这仍是 actor id + seed 依赖的探针假设，并无 source 依据。

## Source 依据（不改产品）
- `CutScene.cpp` 130-180,219-264 允许普通类型（非 2x2/Zamboni/Bobsled/Pole）落到 gridX=4 的最右列；
  `PlaceAZombie` 给 `X=4*56+830+Rand(15)=1054..1068`（CutScene.cpp 141/178-179 等价路径）。
  观测 Z_08@(4,3) X=1058 完全合法。宽体美术在 800/1066-wide camera framing 下可合法触到右视口边缘；
  源没有“预览 silhouette 不得触视口边”的规则。review7 建议按源格位/actor 宽度推导或移除该断言。

## 修复
- 将 `PreviewBoundaryAllowed` 改为**按 slot 格位推导**：
  ```csharp
  PreviewBoundaryAllowed(int slotColumn, int gridColumns, PixelMask mask) =>
      mask.BoundaryHits == 0 ||
      (slotColumn == gridColumns - 1 && mask.RightHits == mask.BoundaryHits);
  ```
  即：boundary contact 仅允许发生在**最右合法街格列 `slotColumn == GridColumns-1`** 的**纯右边缘**；
  任意 actor 类型（不再硬编码 Z_05，也不再用 16px 魔数）。其它列（left/top/bottom 或非最右列的右缘）
  仍保持原样 fail。`pixels>=60` 可见像素断言保留。
- `MeasurePreviewPixelsAsync` 增加 `LevelRuntime rt` 参数，per-actor 边界判定使用
  `rt.StreetSlots[i].Column` 与 `street.GridColumns`；日志 detail 增 `col=`。两个 caller（VerifyPoolAsync /
  VerifyLegacyAsync）均传 rt；全关 boundary 断言改为同一 source-derived helper（check 名明确
  “only legal right edge from rightmost street column (source-derived; any actor type)”）。
- 其它 plan/mix 动态重算（Round13）、actor state/reanim/geometry/pixels/close-reopen 断言体系未删未改。

## 实跑（R129，非HD若未注明）
| seed / 配置 | 800x600 | 1280x720 wide |
|---|---|---|
| **987654321** | **408 pass / 0 fail exit0**（work/r16-r129-987-43.log） | **408 pass / 0 fail exit0**（work/r16-r129-987-169.log） |
| 20261213 default | **404 pass / 0 fail exit0**（work/r16-r129-default-43.log） | **404 pass / 0 fail exit0**（work/r16-r129-default-169.log） |
| 424243 HD+424243（review runner isolated） | **412 pass / 0 fail exit0**（runs/r16v_h129_43/run.log） | **412 pass / 0 fail exit0**（runs/r16v_h129_169/run.log） |

- seed987654321 的 3-2 证据：800 `visible pixels Z_08#10 detail=pixels=7991 bbox=(54,325)-(799,555)
  boundaryHits=42 rightHits=42 col=4`；wide `boundaryHits=51 rightHits=51 col=4`；全关 boundary check
  `edgeHits=[0...0,42,0] rightHits=[...42...] violations=[]`（169 为 51）。之前 406/2→修后 408/0。
- 所有 6 个 Round16 final log（987双窗、default双窗、HD424243双窗）ERROR=0。
- Core 全量 **1860/0**（本轮只改探针/文档）。
- 未跑 validate/gates/selftest（无生产/数据改动）。

## 改动文件
M `src/Dev/R129PoolPreviewProbe.cs`；新增 `docs/ROUND16_R129_SOURCE_BOUNDARY_R141.md`；Round13/Round11 文档/卡片追加 Round16 说明。

## 限制
- 987654321 只跑了 non-HD 双窗（review7 同样）；HD+424243 回归仍 412/0，default 404/0。
- 仅实测 20261213 / 424243 / 987654321；边界规则为 source-derived（右缘仅最右列），未逐一枚举所有 seed。
- 未改 production 预览坐标、未动 F-08/N-02/burn mower 或其它 agent。


Round22 后续（R10-P1）：R129 边界谓词按源行位补上“底行底边”合法接触（并记录 Left/Top/Bottom hits）；seed1618033988 双窗 402/2→404/0，default 404/0、987654321 408/0、HD424243 412/0；见 docs/ROUND22_R129_SOURCE_BOTTOM_BOUNDARY_R141.md。
