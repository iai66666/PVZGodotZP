# W5-M3 第二轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m3-review2-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review2`。
> 项目：`D:\all\项目\PVZGodotZP`；审定生产基线 HEAD=`f2d5bc105caf97876c215f87e1529f5a716328b7`（`f2d5bc1`，W5-M3 首轮 FAIL 全修）。开工与落盘前 `git status --porcelain` 为空；本席只读 production/test/data、未 commit；仓内只新增本报告。
> 仓外证据根=`D:\all\项目\DSH工作区`（下文相对路径默认相对此根）；原版对照=`work\pvz_research\_src\PvZ-Portable\src`。
> 已读/核对：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §2（逐关表/屋顶 15 盆/intro）、§3.1（KERNEL_PULT、LADDER_ZOMBIE）、§3.3；`docs\W5_M3_R105.md`、`docs\W5_M3_R106.md` 全文；`INDEPENDENT_W5_M3_REVIEW1_{VISUAL,DATA,MECH}_R141.md` 结论/FAIL 表；`INDEPENDENT_W5_M2_REVIEW15/16/17_VISUAL_R141.md` 结论/方法摘要；原版 `Zombie.cpp`（DrawButter/Draw/UpdateReanim/GetDrawPos/GetTrackPosition/UpdateLadder）、`Board.cpp`（MakeRenderOrder/AddALadder）、`Projectile.cpp`（Draw）、`GameObject.cpp`（BeginDraw）、`Reanimator.cpp`（GetTrackMatrix）相关原文；项目 R106 diff 全部生产文件。
> 范围：只验 5-3 / 5-2 / 5-1 / 近期改动；首通范围；W5 finished-adventure replay 按 `WORLD5_SCOPE`/R96 明确 deferred，未据此判定；未重扫 4-1 之前/第四大关旧全量。

## 0. 结论（先给 lead）

**FAIL（本轮视觉 / 坐标 / 宽屏席，W5-M3 第二轮，审定生产基线 f2d5bc1）— 新视觉产品 FAIL = 1 条（W5-M3-R2-VIS-01，低：像素级错位）。**

| ID | 严重度 | 一句话 |
| --- | --- | --- |
| **W5-M3-R2-VIS-01** | 低（像素级偏移，G6 错位） | R106 新增的头顶黄油贴图 `DrawButter` 用 `trackCentre+(0,-7)` 作为居中 Sprite 的**中心**；原版是 `trackCentre-(29,36)` 作为**左上角**（=中心 `trackCentre-(3,11.5)`）。两窗截图实测样张 top-left=(670,366)，原版公式应为 (667,361.5)：偏 **(+3.0, +4.5) px**。 |

**首轮 4 条 VIS-01..04 的修复本席 fresh 双窗实跑全部通过**（详情 §2）。官方 M3 专项 `R105W5M3Probe` 本席 fresh 构建后：**800×600 56/0 exit0**（`runs\w5m3r2vis_800`）、**1280×720-Wide 56/0 exit0**（`runs\w5m3r2vis_1280`，`-NoBuild` 同一 DLL），各 5 PNG。未发现其它新的视觉 / 坐标 / 宽屏 FAIL。另有 2 条不计 FAIL 的 OBS（§4）。

W5-M3 仍需打回做这一处 1 行级定位修复并复审；不能按“视觉 PASS”合并。

## 1. 本轮 fresh 官方双窗证据（本席实跑，不是引用作者/前轮）

| 检查 | 结果 | 证据（相对 `D:\all\项目\DSH工作区`） |
| --- | --- | --- |
| 主仓 fresh Debug solution build（800 runner 内，HEAD f2d5bc1，工作树 clean） | exit0；0 warnings / 0 errors；`已用时间 00:00:03.83` | `runs\w5m3r2vis_800\build.log` |
| `R105W5M3Probe` 800×600 | exit0；**56 pass / 0 fail**；5 PNG；702 行；SHA256 `D7B5287AC7F4F9FFBCF5AE3772605A068BE42636D384377301BE32500A93470A`；`:15 visible=800x600`；`:30 root position=(0,0) size=(800,600)`；`:542 SUMMARY tag=w5m3r2vis_800 wide=0 pass=56 fail=0` | `runs\w5m3r2vis_800\run.log`（`elapsedMs=7023`，含 build） |
| `R105W5M3Probe` 1280×720-Wide（同 fresh DLL，`-NoBuild -Wide`） | exit0；**56 pass / 0 fail**；5 PNG；702 行；SHA256 `D5FE727DFD7E24259F471392134669DF43C9486F3604F6B5F9B4DAB6BCAA64FE`；`:15 visible=1066x600`；`:30 WIDESCREEN attach root=LevelScene position=(133, 0) size=(800, 600) visible=(1066, 600) clip=False overflow=True`；`:542 SUMMARY tag=w5m3r2vis_1280 wide=1 pass=56 fail=0` | `runs\w5m3r2vis_1280\run.log`（`elapsedMs=8943`） |
| 两窗 PNG（各 5，本席目检了 800 的 01/02/03/04 与 1280 的 03） | 800：sha256 前缀 `9F62792D3E02EF74`(01) `60BB2BE1A4365AF4`(02) `EBB9B0DC544EC0B4`(03) `CF2B444DC1D99941`(04) `F7DED0577CBAD697`(05) | `runs\w5m3r2vis_800\w5m3r2vis_800_01..05_*.png`、`runs\w5m3r2vis_1280\w5m3r2vis_1280_01..05_*.png` |

复现命令（本轮实际执行；runner=`work\r142-chooser-rerun.ps1`，800 首次 fresh build，1280 复用同一 DLL）：

```powershell
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5m3r2vis_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5m3r2vis_1280 -Locale profile -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 600
```

两窗日志 `:247/:252/:469/:474/:516/:528/:529/:530` 的实测值逐字一致（只 tag/输出路径和 root 行不同）。

## 2. 首轮 4 条 VIS FAIL 的复验（本席 fresh 双窗 / 像素级）

- **VIS-01 LADDER 层级 — 已修，PASS。** 我的 fresh 日志 `:469`：`layer ZIndex=ZombieBodySlot(10)-1=9, strictly < RowBandZ.ZombieBody(0)=10 | layerZ=9 zombieBodyZ=10`；两窗同值。`LevelScene.cs:741` 改为 `RowBandZ.At(row, RowBandZ.ZombieBodySlot - 1)`，同 parent `_entityLayer` 下的同行 zombies 为 10/11..14，故 9 在其下、同行 plant(0) 之上，与原版 `Board.cpp:477-490`（梯子 PLANT+800=302800）低于 `Zombie.cpp:8183-8189` 的 ZOMBIE 303004、高于植物 302000 一致。**跨行也仍对**：row1 的 TALL_NUT 为 100 > 9；本席对比 r105→r106 的 800 截图 04（`work\w5-research\m3-r105-probe\r105_final2_800_04_53_ladder_on_wallnut.png` vs `runs\w5m3r2vis_800\w5m3r2vis_800_04_53_ladder_on_wallnut.png`）差异只在 **bbox=(258,90)..(342,204)**（即同行 Z_22 与梯子的重叠区，diff=4761 px），而 row1 TALL_NUT 与梯子的重叠矩形 (225..279,178..222) **逐字节相同 (diff=0)** → 跨行次序未变，改动只把同行僵尸从梯子前移到梯子后。6× 最近邻放大目检（`work\w5-m3-review2-visual-r141\crop_r2_800_ladder_6x.png`）也确认梯子仍盖在 WALL_NUT 上、被 row1 TALL_NUT 遮住、Z_22 现在盖在梯子上。
- **VIS-02 头顶黄油 — 贴图/显隐/400t 已修，但定位偏差见 §3 新 FAIL。** 日志 `:252`：`overlay=True visible=True size=52x49 counter=101`（两窗）；`:255`：`reApplied=True startCounter=400 butteredSteps=400 movedWhileButtered=False ... overlayVisibleAt0=False`。我的 800 截图 03 里用原图 `Cornpult_butter_splat.png`(52×49) 做全图模板匹配：**唯一命中 top-left=(670,366)，336 个采样点误差 avg 0.7/通道**（次优候选 err 11005）；即贴图确实可见、原图、未被遮挡。贴图路径/片段与 `Zombie::DrawButter`(6247-6295,6327-6330) 一致；位置差见 §3。
- **VIS-03 KERNEL/BUTTER DrawScale — 已修，PASS（有 1 条首帧 OBS）。** 日志 `:247`：`live KERNEL start=0 speed=-0.105579846 scale=0.95; BUTTER start=-0.879645943 speed=-0.051554598 scale=0.8`；`:22` 数据/探针同步断言 `.95/.8`。`LevelProjectileLayer.cs:158-177` 旋转分支以 frame 原生 cel 中心 `DrawSetTransform(center, rotation, (drawScale,drawScale))` 等价于 `Projectile.cpp:1057-1063` 的 centre-scale-rotate；非旋转分支把 dest 宽高乘 scale。KERNEL 首帧 `Rotation==0` 时非旋转分支把 .95 从左上角而不是中心缩放 → 约 0.5px 偏，见 OBS-01。
- **VIS-04 破盾时搬梯状态复位 — 已修，PASS。** 日志 `:529`：`carryingBefore=True shield=0/0 carrying=False placing=False climb=False override=null walkAnim=anim_walk`，`:528` DAMAGE1/DAMAGE2 覆盖 + `ArmorDropParticle_shield_Zombie_ladder_1` 节点出现，`:530` 之后 120 Step 仍 `carrying=False hasLadder44=False`，`:317` 放梯同 tick 恰一个 `ladder_zombie` cue，`:516` 非目标吃用 `anim_laddereat`。即 `ActorInstance.cs:998-1017` 的 `LadderCarrying/LadderPlacing/LadderClimbActive=false`、`WalkOverride=null`、`WalkHardCutPending=true`、Phase 回 Walking，与源 `DetachShield`(Zombie.cpp:8859-8877) → `StartWalkAnim(0)` 的外观结果一致（两窗同值）。

## 3. 新 FAIL：W5-M3-R2-VIS-01（低，像素级错位）— DrawButter 中心用错，头顶黄油偏右 3.0 px、偏下 4.5 px

**原版**（`Zombie.cpp:6247-6295`，调用点 6327-6330）：`DrawButter` 先算 `aOffsetX = mPosX + imageOffsetX + headX + 11`、`aOffsetY = mPosY + imageOffsetY + headY + bodyY + 21`，但普通僵尸（`mBodyReanimID != REANIMATIONID_NULL`，5-3 的 Z_01/Z_02/Z_22 全部如此）随后被 `GetTrackPosition("anim_head1", aOffsetX, aOffsetY)` **整体改写**为轨迹点（这两行 +11/+21 在正常分支被丢弃，只在无 body reanim 时用到）。然后 `aOffsetX -= mPosX + 29.0f; aOffsetY -= mPosY + 36.0f;`，最后 `PvzpDrawImageScaledF(g, IMAGE_REANIM_CORNPULT_BUTTER_SPLAT, aOffsetX, aOffsetY, 1, 1)` 以 **左上角** 定位（`PvzpCommon.cpp:772-778`，scale=1 转 `DrawImageF` 即左上角）。`GetTrackMatrix`(Reanimator.cpp:851-906) 已把 overlay 矩阵乘进去，`GetTrackPosition`(Zombie.cpp:9565-9580) 返回的就是轨迹 cel 中心的世界坐标；绘图帧原点由 `GameObject::BeginDraw`(GameObject.cpp:39-46) `Translate(mX,mY)`（`mX=int(mPosX)`，`Zombie.cpp:4396-4397`）给出。合起来：**黄油贴图左上角 = 轨迹中心 − (29, 36)**；等价地，以 52×49 居中 Sprite 的 **中心** = 轨迹中心 − (29−26, 36−24.5) = **轨迹中心 − (3, 11.5)**。

**项目**（`src\Presentation\Actors\Actor.cs:514-543`，`SyncButterOverlay`）：`Sprite2D Centered=true, ZIndex=1`（`:529-533`），位置 `:542`：

```csharp
_butterSplatOverlay.Position = body.GetTrackCenterLocal("anim_head1") + new Vector2(0f, -7f);
```

即它把 `(0,-7)` 当作 **中心** 偏移：左上角 = 轨迹中心 − (26, 24.5) + (0, −7) = **轨迹中心 − (26, 31.5)**。与原版 `−(29,36)` 相比：**x +3.0 px、y +4.5 px**。注释 `:538-540` 写的“把原版 +11/+21 折进 Sprite 中心”对正常有 body reanim 的僵尸不成立——那两项在 `GetTrackPosition` 分支被覆盖，不能折入；`-7` 是手调的近似值，不是源公式。

**实测（fresh 800 截图，非只推演）**：`runs\w5m3r2vis_800\w5m3r2vis_800_03_kernel_butter_hit.png` 的模板匹配 top-left=(670,366)。该截图时 target 逻辑 X≈656.04（日志 `:255` `frozenStartX=655.37274` 是再 Adv 3 后的值；`resumedX−afterFrozenX=−0.22205/tick` → 截图时 X=655.37274+3×0.22205=656.04；日志 `:251` counter=101）。由项目自身规则反推轨迹中心 = (670+26, 366+31.5) = **(696, 397.5)**。原版公式给出的 top-left = (696−29, 397.5−36) = **(667, 361.5)**；**实际 (670,366) → 偏 (+3.0, +4.5) px**。这个对比只用“项目自己的 `GetTrackCenterLocal` 即原版 `GetTrackPosition`”这一既有约定（`Actor.cs:622-632` 的 `TryGetBodyTrackCenterStageWorld` 注释与 W4 以来的 DropHead 用法），不涉及 +30/+120 overlay 常数之争；两窗同一状态（日志 `:252` 同值）。

**为什么计 FAIL**：`FIDELITY_GATES` G6“贴图…错位要查 pivot/origin”、§0.2“不接受看起来差不多…逐项要原版常量/函数”。这是 R106 新加的玩家可见贴图，其原点从源公式偏了 3/4.5 px，并且实现是硬编码 `(0,-7)` 手调值而非源常量。严重度低（约 3 px 量级、不影响任何玩法/坐标/宽屏），但按门禁仍是产品错位，需修复后复审。

**建议修法（1 行级）**：保持 `Centered=true` 时改为 `GetTrackCenterLocal("anim_head1") + new Vector2(-3f, -11.5f)`；或 `Centered=false` 时 `+ new Vector2(-29f, -36f)`（后者与源“左上角定位”逐字对应，更利于以后套源里 POGO/Garg 等特例）。Z_01/Z_02/Z_22 均走源的默认分支，无需按关卡/角色分支。

## 4. 不计 FAIL 的 OBS（建议顺手修，不单独阻塞）

- **OBS-01（KERNEL 首帧 0.5 px 级）**：`LevelProjectileLayer.cs:161-177` 只在 `|rotation|>1e-6` 走 centre-scale 分支；KERNEL 出生时 `Rotation==0`、`DrawScale=.95`（`:247` 的 `start=0`），此时非旋转分支以 **左上角** 缩放（`Rect2(frame.X, frame.Y, w*.95, h*.95)`）。源 `Projectile.cpp:1052-1063` 在 `aScale != 1` 时无论 rotation 都为 0 都进入 centre-scale（left=X+21*(1−.95)/2=X+0.525，top=Y+0.55）。仅 spawn 后首个 Advance 前的帧受影响，**0.525/0.55 px**、亚像素，不独计 FAIL；建议条件改 `|| MathF.Abs(drawScale-1f)>1e-6`。
- **OBS-02（通用性债务，5-3 不可达）**：`SyncButterOverlay` 只做默认 `anim_head1` 分支，未实现源 `DrawButter:6252-6291` 的按类型/相位特例（Newspaper maddening→`anim_head_look`、CATAPULT→driver head、POGO y−5、Garg −5/−15 ×1.2、Squash/Wallnut/Tallnut head 偏移）。5-3 allowed 只有 Z_01/Z_02/Z_22（均默认分支），故对 5-3 无影响，不计 FAIL；属“一处还原所有角色一起证明”的后续数据化债务。另它挂在 `Sprite` 子节点 `ZIndex=1`，会随父级 tint 继承（本次未单独验证 chilled+buttered 的组合是否与原版一致，未据此判定）。
- **OBS-03（仅注释）**：`LevelScene.cs:4478-4479` 的 `DrawLadders` 摘要仍写“layer sits at PLANT layer offset800 (above actors)”（R105 旧说法）；`Actor.cs:507-513` 的 `ApplyArmorAppearance` 旧 summary 现在叠在 `SyncButterOverlay` 上（`ApplyArmorAppearance` 自己的注释丢了）。不影响运行画面，建议清理避免下一轮误读。

## 5. 双窗视觉 / 宽屏 / 坐标（本席实跑与目检的部分）

- **800×600**：`:15 visible=800x600`、`:30 root pos=(0,0)`。01 chooser：35 张卡池，6 张选中槽（含 KERNEL 100），无越框/拉伸（与首轮同画面，sha256 与 R106 作者一致 486214B 文件）。02 battle：15 盆仅 cols0..2 × row0..4，6 卡；`:233` `pots=15 maxX=200 cellsOk=True`。03 butter hit 见 §2/§3。04 梯子见 §2。05 after scenarios（6× 目检未做全量，探针 `:530-541` 状态通过）。
- **1280×720-Wide**：`:15 visible=1066x600`、`:30 root position=(133,0) size=(800,600) clip=False overflow=True`；本席目检 `w5m3r2vis_1280_03_kernel_butter_hit.png`：屋顶/背景铺满、HUD 左上锚定、6 卡与 15 盆、右侧僵尸与黄油贴图存在、无内容裁切；`:247/:252/:469/:529` 数值与 800 逐项相同。即同一场景同一 seed 的非 UI 值/坐标两窗一致，未见宽屏回归。
- **宽高/坐标**：未改逻辑坐标；R106 生产 diff 中只有 `DrawScale` 的呈现尺寸与 `SyncButterOverlay` 的 Sprite 位置进入呈现层，没有 GetViewport/Widescreen 类屏幕像素参与玩法（`CoordinateGate` 未在本席重跑，未引用其数字）。

## 6. 已做 / 未做（诚实边界）

- **已做**：开工 `git status --porcelain` 为空；fresh build + 官方 `R105W5M3Probe` 800×600 / 1280×720-Wide 各 56/0 exit0（各 5 PNG、日志行/哈希见 §1）；两窗日志逐项比对；读 R106 全部生产 diff（Actors/Level/Presentation/UI + actors.json/5-3.json）与 `R105W5M3Probe.cs` 56 条断言；对 800 截图做全图模板匹配（黄油 splat 定位）、6× 最近邻放大目检、r105→r106 截图差异 bbox 定位；读源 `Zombie::DrawButter/GetDrawPos/UpdateReanim/GetTrackPosition/GetTrackMatrix/BeginDraw/Projectile::Draw/Board::MakeRenderOrder/AddALadder`。
- **未做 / 不冒称 PASS**：未重跑 R93/R49/Core/golden/selftest/validate-data/capability/CoordinateGate/LevelIdGate（本轮只取证官方 M3 双窗；不把前轮或他人数字当本席新证据）；未自然打完 20 波/奖励；未跑 CN/HD/全屏；未做听感/录波；未重扫旧关全量；未建 scratch 探针（所有新结论来自只读源码 + 官方双窗截图/日志）。
- **与并行席关系**：本轮并行 DATA/MECH 席的结论以他们自己的报告为准；本席只报视觉/坐标/宽屏的新发现，不重复计他们的编号。

## 7. 最终判定

**W5-M3 第二轮视觉 / 坐标 / 宽屏席，审定生产基线 HEAD f2d5bc1（工作树 clean），首通范围：FAIL — 新视觉产品 FAIL = 1（W5-M3-R2-VIS-01，低：DrawButter 相对源公式 (+3.0, +4.5) px 错位）。** 首轮 VIS-01..04 全部修复经本席 fresh 双窗 56/0 与像素/源码复核通过；无其它新视觉/坐标/宽屏 FAIL，另有 2 条 OBS。建议按 §3 一行级修 `SyncButterOverlay` 的偏移（`(-3,-11.5)` 或改为左上角 `(-29,-36)`），再按门禁进入下一轮完整三席复审。本席未改 production/test、未 commit，仓内仅新增本文件。
