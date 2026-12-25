# W5 FINAL VISUAL — F-VIS-01 独立复验（R139 修复后）R141

> 对象：`D:/all/项目/PVZGodotZP` HEAD **023ae3af60e1cf3316266a810dbe0e0bbd28da26**（R139）。
> 限定范围：只复验原 FATAL/阻断 **F-VIS-01**（5-10 最终 Boss Z_26 不可见）在 R139 后是否关闭；重拍 **800×600 与 1280×720 Wide** 的 5-10 Boss **enter / idle / idle+僵尸血量叠层**。不扩其它新角度，不重跑全链。
> 主仓只读：未改 production/test/data，未 commit。只新增本报告；探针/截图全部在仓外 `D:/all/项目/DSH工作区/work/w5-final-visual-followup-r141`。

## 结论

- **F-VIS-01：CLOSED。** 原来“Boss Z_26 在实际 LevelScene 屏幕中完全不可见（800/1280 都无像素）”的阻断已被 R139 的 `reanim.offsetX=-700, offsetY=-210` 消除：两个分辨率、enter 与 idle 都有真实 Boss 精灵像素，hide-Boss 同帧对照和 pre-fix/post-fix 对照都只差出 Boss。
- **是否仍有阻断：否（仅限本轮 F-VIS-01 复验范围）。** 没有发现修复引入新的主屏遮挡/不可读/位置越界导致主线不可用。
- **残余 OBS（不另判 FAIL）**：800×600 下可见的是 Boss 右缘下盘/双靴+腿（124px 宽的竖条，bbox 676..799 × 0..447），完整上身/头/臂不显示；1280 Wide 能看到更多下盘/躯干及腿部（bbox 972..1279 × 0..538），仍贴右侧画边。该“仅 anim_idle 现有轨迹可见、head/arm 多轨动画未接”已在 `W5_M10_R137.md` / `W5_M10_R139.md` 明列 visual debt；本次只是复验该已列 debt 与主阻断的边界，不把它再升级成新 FAIL。

## 独立方法（fresh / 真窗 / 不采信作者 probe 结论）

- scratch 为当前 HEAD 的独立副本（`scratchproj`），只加自写 `W5FinalVisualFollowupProbe.cs/.tscn`；未复用 R139BossVisualProbe 作为结论来源。
- 每分辨率独立全新 APPDATA/run 目录与全新 profile：`profiles/fresh_w5fv2.json`（Name=w5fv2, Language=en, Level=50, Unlocks=所有植物+SHOVEL, AdventureFinished=false, Purchases=3, Coins=0）；seed=20261251。真实 `LevelScene` 5-10 → `SkipIntro()` → `rt.Step()` 到 Battle；`Engine.TimeScale=0` 冻结实时钟，仅 `rt.Step()` 推进 Enter→Idle，无旧存档复用。
- 真 Windows 窗口：不是 headless。800：`win=800x600, visible=800x600`；1280：`win=1280x720, visible=1066x600`（本席启用真实 `MenuSettings.Widescreen16x9=true + WidescreenLayout.ApplyDisplayMode` 的 W5 宽屏，不是把 4:3 画面缩到 1280；见 `W5FV2 WINDOW`）。
- 独立可见性判据：① 读 Boss 视觉节点实际属性（Actor/Sprite/Body.Visible、Modulate、GlobalPosition、anim）；② 同一 idle 帧只把 Boss Actor 根 `Visible=false` 抓 no-boss 对照，由 Python 像素差得 bbox；③ 与 R141 原 pre-fix 真窗图逐像素对比，确认差异仅 Boss 区域；④ 目检三状态图，量叠层文字 bbox。

## 实测结果

| 项 | 800×600 | 1280×720 Wide |
| --- | --- | --- |
| 窗口/截图物理像素 | Windows，800×600，非 headless | Windows，1280×720，visible=1066×600，非 headless |
| 探针 | `W5FV2 SUMMARY pass=8 fail=0 shots=4`，exit0 | 同 pass=8 fail=0 shots=4，exit0 |
| enter（tick1, state78 ENTER, HP40000, State.X=700,Y=210,row2） | Actor visible/Modulate=(1,1,1,1)，Sprite visible，Body.Visible=true，anim=`anim_idle`，spriteGlobal=(15,-8)；截图右缘已见 Boss 下盘/靴腿 | actorGlobal=(833,210)（宽屏 content offset 正常）；spriteGlobal=(148,-8)；同可见属性；截图右缘已见 Boss 躯干/牙口+腿 |
| idle（state79） | 同上，实际动画帧有变化；见截图 | 同上；见截图 |
| idle vs 同帧 no-boss 对照像素差 | **26,497 px**，bbox **(676,0)-(799,447)** | **118,923 px**，bbox **(972,0)-(1279,538)** |
| 与 R141 pre-fix 旧图逐像素对比 | 旧 idle→新 idle 差异同为 **26,497 px**、同 bbox；旧 enter→新 enter 同数 | 旧→新差异同为 **118,923 px**、同 bbox |
| 僵尸血量叠层 `SetZombieHealthDisplayEnabled(true)` | `HealthOverlayVisible=True`，text=`40000/40000`；相对无叠层 idle 新增 **1,388 px**，bbox **(689,112)-(795,127)**，红黑描边、全字在屏内且可读 | `HealthOverlayVisible=True`，text=`40000/40000`；新增 **2,006 px**，bbox **(1077,135)-(1204,153)**，叠在 Boss 灰色躯干上仍清晰可读 |

- enter→idle 的外观不同（800 差 8,308 px；1280 差 12,037 px），但两状态都不是不可见，且不改变“Boss 已绘出”的结论。
- 修复前后差异与 no-boss 对照的像素数/bbox 完全相同，说明 R139 只增加了 Boss 精灵像素，未改到原本的夜 bg6/屋顶/15 盆/传送带/HUD（本组截图）。

## 位置 / 遮挡 / 可读（目检）

- **800×600**：背景 bg6 夜屋顶、月亮、15 盆、传送带最右的入场卡、Menu、Level 5-10 标签都在原处。Boss 出现在屏右侧 x≈676..799：最明显的是两只大金属靴/腿及灰色躯干边，贴右缘被裁切；不覆盖花盆主区，不挡传送带卡区，不挡 Menu（Menu 在 Boss 上方可见）或底部 Level。叠层开启时 `40000/40000` 在右上夜空区（y112..127），全字完整；没有叠在其它 UI 上，也不被裁断。
- **1280×720 Wide**：真实宽屏右缘能看到Boss更大的下盘/躯干（灰甲、牙口）与整只大靴，位置 x≈972..1279，仍以右侧画边裁切；不挡左侧传送带/花盆主区，Menu 绘制在其上且完整，Level 5-10 完整，无侧黑边。叠层 `40000/40000` 位于 Boss 躯干上方的红黑字，完整可读。
- **残余外观边界**：800 下只露下盘/靴腿，无头/臂/完整上身；1280 下也没有完整的源 Boss 上身组合（`anim_idle` 当前只含 inner/outer leg 与 `Boss_body2` 等下盘轨迹）。这是 R137/R139 已列的多轨视觉 debt，本轮未发现其造成新的主线不可用/遮挡/不可读。
- **方法差异备注（不采信作者数字）**：R139BossVisualProbe 源码只是 `WindowSetSize(1280x720)` 并未设置 W5 宽屏（`MenuSettings.Widescreen16x9`/`WidescreenLayout.ApplyDisplayMode`），其 1280 报告 bbox 只有 148px 宽、与我的真宽屏 bbox 308px 宽不同。本席仅用自己启用了宽屏的真实 `W5FV2 WINDOW visible=1066x600` 图作为 1280 结论；这也说明修复后在真正 W5 宽屏里露出的 Boss 比作者报告更多。

## 证据与可复现文件（全部仓外）

- 根目录：`D:/all/项目/DSH工作区/work/w5-final-visual-followup-r141/`
  - `scratchproj/src/Dev/W5FinalVisualFollowupProbe.cs`、`.tscn`；`run-scratch.ps1`；`diffshots.py`；`diff_old_new.py`。
  - 800 日志：`runs/w5fv2_800/run.log`（`W5FV2 SUMMARY tag=w5fv2_800 wide=0 pass=8 fail=0 shots=4`，exit0）。
  - 1280 日志：`runs/w5fv2_1280/run.log`（`tag=w5fv2_1280 wide=1 pass=8 fail=0 shots=4`，exit0）。
  - 800 图：`runs/w5fv2_800/w5fv2_800_5-10_enter.png`、`..._5-10_idle.png`、`..._5-10_idle_health.png`、`..._5-10_idle_noboss.png`。
  - 1280 图：`runs/w5fv2_1280/w5fv2_1280_5-10_enter.png`、`..._5-10_idle.png`、`..._5-10_idle_health.png`、`..._5-10_idle_noboss.png`。
- 修复前对照（R141 原真窗）：`D:/all/项目/DSH工作区/work/w5-final-visual-r141/runs/w5fv_800b/w5fv_800b_5-10_boss_idle.png`、`.../w5fv_1280b/w5fv_1280b_5-10_boss_idle.png`（同 seed/profile/tick）；其与本次 idle 的差仅上面 Boss bbox。

## 结论口径 / 未做

- 只回答 F-VIS-01：**CLOSED；无新阻断**。未重跑整条 5-10 通关、未重验玩法平衡、其它屏/其它debt；没有把“完整 Boss 多轨动画/专属血条/4:3 下仅下盘”升级成新的 FAIL。
- 该复验不改变此前非阻断 OBS（如 5-10 Award 描述原文 key）的归类，本轮未重新打开它们。
