# ROUND22 — R129 边界断言按源行位补底边合法接触（R10-P1，仅探针）

状态：HEAD 673e5fe，未 commit；仅改 `src/Dev/R129PoolPreviewProbe.cs` + docs，无 production 改动。
对应 `docs/INDEPENDENT_REVIEW10_DATA_R141.md` §4.3 R10-P1。

## 问题
seed 1618033988 双窗：402 pass / 2 fail exit1。其余 10 关 mix/totals/reopen 全 PASS；唯一失败是
3-7 的 Z_12#10（SNORKEL_ZOMBIE，street slot col3；review10 说 col3，`R129 LOG` 中 row4）：
800 pixels=4275 bbox=(647,474)-(722,599) boundaryHits=15 全部底边；wide pixels=6183
bbox=(1096,568)-(1189,719) boundaryHits=17 全部底边；rightHits=0。旧 `PreviewBoundaryAllowed`
（R7-P1 版）只允许“最右列右缘接触”，所以把合法底边接触判错。

## Source 依据（不改产品）
- `CutScene.cpp` 130-180 `PlaceAZombie`: baseY=gridY*90+70（odd gridX +30），再正常分支 Rand(15)（0..14）。
  street 合法行包含 gridY=4（底行）；合法列包含 col3。
- `CutScene.cpp` 199-264 `CanZombieGoInGridSpot`: 仅 gridX==4 && gridY==0 禁止，pool 的 gridX==0 禁止；
  普通类型 bottom row（如 (3,4)）合法。源没有“底部轮廓不得碰视口底边”的规则；底边正是舞台脚线，
  合法行的 Snorkel 轮廓到达 599/600 或 719/720 是正常贴底。
- 所以 R10-P1 是探针自设边界假设，不是产品预览错位；本次按源格位扩展边界谓词（不删除合法可见性断言）。

## 修复
- `PixelMask` 增 `BottomHits`, `LeftHits`, `TopHits`（原 `RightHits` 保留）。`MeasureMask` 分别记录
  y==height-1 / x==0 / y==0 的边界变化像素；`BoundaryHits` 原义保留。
- `PreviewBoundaryAllowed` 改为 source-derived 4 格位+完整 edge 计数：
  ```csharp
  private static bool PreviewBoundaryAllowed(int slotColumn, int slotRow, int gridColumns, int gridRows, PixelMask mask)
  {
      if (mask.LeftHits > 0 || mask.TopHits > 0) return false;
      if (mask.RightHits > 0 && slotColumn != gridColumns - 1) return false;
      if (mask.BottomHits > 0 && slotRow != gridRows - 1) return false;
      return true;
  }
  ```
  即：**最右合法街格列**的**右边缘**、**最底合法街格行**的**底边缘**接触才合法（任意 actor 类型；
  不再有 actor-id 或像素魔数特例）；左/上边缘一律非法；非最右列的右缘、非底行的底缘仍非法。
- Per-actor 判定使用 `rt.StreetSlots[i].Column`、`rt.StreetSlots[i].Row`、`street.GridColumns/GridRows`；
  detail 增 `bottomHits/leftHits/topHits/row`。全关 boundary check 改同一谓词并输出 bottomHits。
  `pixels>=60`、`all planned actors have visible pixels`、动态 seed mix/totals、slot geometry/reopen 等断言全部保留。
- 未改 preview 坐标、level data 或任何 production 代码。

## 实跑（R129）
| seed / 配置 | 800x600 | 1280x720 wide |
|---|---|---|
| **1618033988** | **404 pass / 0 fail exit0**（work/r22-r129-1618-43.log） | **404 pass / 0 fail exit0**（work/r22-r129-1618-169.log） |
| 20261213 default | **404 pass / 0 fail exit0**（work/r22-r129-default-43.log / -169.log） | 同左 |
| 987654321 | **408 pass / 0 fail exit0**（work/r22-r129-987-43.log / -169.log） | 同左 |
| 424243 HD（review runner isolated） | **412 pass / 0 fail exit0**（runs/r22v_h129_43/run.log） | **412 pass / 0 fail exit0**（runs/r22v_h129_169/run.log） |

- seed1618033988 原 402/2→修后 **404/0**。证据：43 `Z_12#10 ... pixels=4275 bbox=(647,474)-(722,599)
  boundaryHits=15 rightHits=0 bottomHits=15 leftHits=0 topHits=0 col=3 row=4`；169 `pixels=6183
  bbox=(1096,568)-(1189,719) boundaryHits=17 rightHits=0 bottomHits=17 leftHits=0 topHits=0 col=3 row=4`；
  全关 boundary detail `violations=[]`，其它 edge 全 0。
- 8 个 Round22 final log（新 seed 双窗 + default 双窗 + 987 双窗 + HD424243 双窗）ERROR=0。
- Core 全量 **1867/0**（本轮只改探针/文档）。未跑 validate/gates/selftest（无生产/数据改动）。

## 改动文件
M `src/Dev/R129PoolPreviewProbe.cs`；新增 `docs/ROUND22_R129_SOURCE_BOTTOM_BOUNDARY_R141.md`；
Round11/Round13/Round16 文档与 work card 追加 Round22 说明。未 commit。

## 限制
- 新 seed 1618033988 只跑 non-HD 双窗；424243 回归为 review-runner HD isolated 双窗；987654321/default 为 non-HD 双窗。
- 只实测 20261213 / 424243 / 987654321 / 1618033988；边界规则按源行/列格位推导，未逐一枚举所有 seed。
- 未动其它 agent（F-08/N-02/burn mower、newspaper 等）范围。
