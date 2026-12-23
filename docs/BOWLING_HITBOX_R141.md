# 1-5 保龄球横向判定复查（r141 用户追报）

用户追报（2026-12-23，刚回去玩1-5）：“现在的坚果保龄球判定还是有点小，原版的横向判定还要更大一点（原版坚果即使贴图只是擦过几个脚底像素也能反弹，我们的坚果判定框是不是写小了？）”。历史同类：E26（r39/40/52/53/60/113 好几轮）。“横向”按原话优先，不能拿纵向 old bug 当解释。

## 源结论（先核原版，不先调大数）

- 原版结构 `Plant::GetPlantAttackRect`（1.0.0.1051 0x467f90；找 Bowling 分支 cmp mGameMode 0x11/0x21 或 adv level==5）在 0x467fd7 是 `sub edx,0x14`，写出的 Rect 为 `[mX, mX + mWidth−20) = [mX, mX+60)`。**宽度不是80/100**，不要凭手感加 fudge。
- `GetRectOverlap(rect1,rect2) = min(right)−max(left)`，FindTargetZombie 0x4677d2..0x4677da: `ecx = -aExtraRange` → 对 bowling aExtraRange=0，`overlap>=0` 即擦边算命中。我们原来就 >=0。
- 但原版的 rect 和坐标是 **int**：GameObject.h:42 `int32_t mX`；`Zombie::mX = static_cast<int>(mPosX)`（Zombie.cpp 896等）；`Zombie::GetZombieRect` 用 mX+36/42。我们一直用 float `nut.X` 和 snapshot.X 比，边界处最多差<1px，且 nut 的逐tick步长会不同。

## 已修（真实差异，不是改AttackWidth）

1. `src/Actors/BowlingRules.cs` 新增 `AdvanceNutMx(int mX,float aSpeed)=(int)MathF.Truncate(mX−aSpeed)`。1.0.0.1051 0x462d3c: fild mX; fsub aSpeed; 0x462d43 call 强制转换; 写回 int mX。**注意符号（r141 修正上一次口述的算例）：`_ground` 的 aSpeed 为负（X向右滚），`mX -= aSpeed` 即 `mX += |aSpeed|` 再向零截断。rate12.13 的 |aSpeed|≈2.27 → 原版每tick mX+2，不是+2.27。** 旧float比原版快：50tick行转换原版走100px，旧float走113.5px，同距离下原版行转换更密/对齐行更多 → 这是“原版容易多次反弹/我们总差一点”的实差，不是把判定调大。
2. `OverlapsAttackX` 用原版整数 Rect 算术：`(int)Truncate(nutX)` 与 `(int)Truncate(zombieX)+BodyLeft`。之前 zombie 124.01 会被我们当124.01(不碰)，原版 mX=124，body从160开始，正好 overlap==0 算碰。这会给“擦边几个像素/擦边0~1px”多还原回原版的可命中。AttackWidth 仍 60。
3. `LevelRuntime.Modes.FindTargetZombie` winner 改为按 zombie body rect 左边缘（mX+BodyLeft，原版 weight=−aZombieRect.mX）而非 raw snapshot.X。1-5 only NORMAL/CONE同body所以对本关不改选靶，但修了通用规则（若不同body）。

## 验证

- Core 全量：**1789 pass / 0 fail**（本次改动 + 与Pogo代理落盘同树时）。Bowling/Football过滤：33/0（修正旧浮点边界测试：124.01 与578.01/607.01 现在按原版int截断算碰，补125/579/608不碰）。
- BowlingOriginalR60Probe 真窗 800x600：SUMMARY checks=15 failures=0。`firstHitTick=153 x=346.00`（整数）; pair前僵尸死、同排后方Z_01未被空气反弹; 5次state转换都aligned。
- R60 probe log见 work/r60/..（本轮 run）与 DSH工作区/runs/r141_bowling_int/run.log。

## 未证/提醒

- 没有在EN 1.0.0.1051实机逐帧录像比对；结论来自1.0.0.1051全asm 0x462CE0/0x4675c0/0x467f90 + PvZ-Portable源码交叉。
- 当前不增加任何“宽容像素”，如果用户实玩后仍觉小，需拿具体位置/录屏继续找，不会以手感再乱调宽。
