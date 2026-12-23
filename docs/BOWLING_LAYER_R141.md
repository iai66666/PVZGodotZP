# 1-5 保龄球坚果按行图层（r141 用户追报）

用户：“坚果保龄球的坚果应该会根据自己被放下来时所在行调整图层，例如3行的坚果图层比四行以上低但比3行以下高，现在的图层有问题看起来怪怪的”。

## 原版依据

- PvZ-Portable `Plant::CalcRenderOrder`（Plant.cpp:504-530）在保龄球关：`aLayer=RENDER_LAYER_PROJECTILE`(305000)，`anOrder=PLANT_ORDER_NORMAL`(1)，返回 `Board::MakeRenderOrder(layer, mRow, anOrder*5 - mX + 800)` = `row*10000 + 305000 + (5 - mX + 800)`。一个渲染列表全局排序：行优先（10000/行）；同行内 mX 越小 offset 越大 = 越后画/越上（覆盖）。
- `Plant::UpdateBowling`（2500-2510）：`UP` 先 `mRow--` 再 `CalcRenderOrder()`；`DOWN` 先 `CalcRenderOrder()` 再 `mRow++`。初始化也 Calc（160）。我们按这个顺序在 `BowlingNutState.RenderOrder/RenderRow` 记录，只在状态改行的 tick 重算，不是每帧按碰撞 Row 猜。
- 旧实现：全部 ReanimPlayer 在 `_bowlingNutLayer` 下 ZIndex 默认0 → 有效 Z=5+44=49，等价 row4 slot4；所有行同一层，和原版 row band 不符。shadow 也全在一条 z=49 层。

## 修复

- `BowlingRules.CalcRenderOrder(row,mX)` 与 `RenderRowFromOrder` 保留源值。
- 每个 nut player：`ZIndex = RenderRow*10 + ProjectileSlot(2) − 44`（相对 `BowlingNutLayer` 的44）；加上 EntityRoot=5 → 有效Z 7,17,27,37,47,57（与 `ProjectileRowLayerRules` 同一行 slot2：上过同行植物0/僵尸1与弹道2，低于下一行）。row3 (37) > rows0-2，且 < row4 (47)。
- 同行 tie破：原版按 mRenderOrder 升序画，小者先画、大者在后。Godot 同 Z 按树序，`SyncBowlingNutNodes` 将 players 按 RenderOrder↑/Id↑ 排序（保留第一个 shadow gate child）。
- shadow：`_bowlingShadowLayer` 仍为 `_bowlingNutLayer` 第一个child且 `Visible` 仍可整体隐藏（兼容旧探针）；内部新增6个 `BowlingNutShadowRow_r` 子层，各 Z 与同 row nut 相同、`DrawBowlingNutShadows(canvas,row)` 只画 `nut.RenderRow==row`。同 z 的树序在玩家前面 → 影子先体后。
- 注：r141 上一修的 mX int截断算例符号说反了（页面 `BOWLING_HITBOX_R141.md` 已更正）：`_ground` aSpeed 为负，rate12.13 时 原版 `mX -= -2.27` → +2.27后截断=每tick +2，旧float是+2.27。原版更慢，同50tick行转换走100px而不是旧float113.5px。行带/相位都是源值。

## 验证

- 新增 `R156BowlingLayerProbe` 真窗800x600 boot真实1-5：通过真实传送带 AddCard + SelectBattleCard + TryPlantSelected 依次在第0..4行各发一个 WALL_NUT；`R156 SUMMARY checks=33 failures=0 zs=7,17,27,37,47`；RenderOrder=305685,315685,325685,335685,345685；5个 shadow row层同有效Z；旧 shadow gate仍index0。
- `BowlingR40Probe`：74/74，shadow像素diff changed=171/darker=171；原 float速度断言已改原版 int oracle。
- `BowlingOriginalR60Probe`：15/0。
- Core 1790/0（新 RenderOrder 规则断言、修正 AdvanceNutMx 负号样例）。
