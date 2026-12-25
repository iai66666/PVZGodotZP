# W5 FINAL VISUAL / 宽屏 独立验收 — R141

> 验收对象：`D:/all/项目/PVZGodotZP`，HEAD **96ae915**（工作树起点 clean；本次开始后同树另有 DATA/MECH 两席新增的未跟踪报告，本席未改它们）。
> 范围：冒险主线 **5-4..5-10** 的 **800×600 与 1280×720 真窗**主屏/关键状态；1-1..5-3 已由既有 M1–M3 多轮视觉验收覆盖，不重扫。小游戏/生存/解谜、W5 replay 不在范围（deferred）。
> 本席只读主仓 production/test/data，未 commit；仓内**只新增本文件**。探针与截图均为仓外 scratch。

## 结论：**FAIL（1 个已实拍确认的阻断）**

**F-VIS-01｜阻断｜5-10 最终 Boss Z_26（Zomboss）在实际 LevelScene 画面中完全不可见（800×600 与 1280×720 都如此）。**

- 真窗实拍（Windows / OpenGL NVIDIA，非 headless）：5-10 进入 Battle 后 tick1 的 `Z_26 state=78 ENTER, HP=40000, X=700, row=2`，以及经过 160 tick 进入 `state=79 Idle`（tick161）的两张图，画面只有夜色 `background6` 屋顶、15 个花盆、传送带、Menu/Level 5-10 与空屋顶；**Boss 所在位置没有任何 Boss 精灵**。
- 同状态在 1280×720 宽屏（逻辑可见宽约 1066，实际覆盖 [−133,933]）也完全看不到 Boss；不是 4:3 裁切掉、也不是小像素/姿态问题。
- 状态/资源确实存在，排除“Boss 根本未生成”：日志有 `REANIM loaded Zombie_boss fps=12 frames=792 tracks=72 anims=23` 与 `LEVEL actor spawned id=Z_26 handle=164 x=700.0 y=210.0 row=2`；`rt.BossHandle=164`，HP40000，state78→79，传送带初始 4 张卡 [CABBAGE_PULT,JALAPENO,CABBAGE_PULT,ICE_SHROOM]。
- 打开可选僵尸血量叠层后，Boss 位置（约屏幕 x670,y330）只显示红字 **`40000/40000`**，其背后仍是空屋顶；同时出现的 3 个 Bungee 小僵尸有完整精灵与 `450/450`。即：血条引用得到这个 actor，其他 actor 渲染正常，唯独 Boss 没有画面。
- 影响：5-10 的主线唯一挑战对象/核心主屏内容缺失，玩家整个 Boss 战看不到 Boss、无法看见其 Stomp/Bungee/DropRV/头球等攻击来源，只剩盲打。即便 R138 已证明可被植物弹道伤害/击杀，最终“Boss 战可玩”的画面与可用性不成立。按门槛的 **主屏必需内容缺失 / 可用性坏 / 严重** 判 **FAIL**；这不是已列 polish-debt 的像素或音效特效问题，也不属于 deferred 的 replay。
- 证据（800×600）：`D:/all/项目/DSH工作区/work/w5-final-visual-r141/runs/w5fv_800b/w5fv_800b_5-10_battle_boss_enter.png`、`w5fv_800b_5-10_boss_idle.png`、`w5fv_800b_5-10_boss_zombie_health_overlay.png`。
- 证据（1280×720）：`D:/all/项目/DSH工作区/work/w5-final-visual-r141/runs/w5fv_1280b/w5fv_1280b_5-10_boss_idle.png`、`w5fv_1280b_5-10_boss_zombie_health_overlay.png`（`..._5-10_battle_boss_enter.png` 同）。

## 双窗实测与未发现其它阻断的范围

| 项 | 800×600 | 1280×720 Wide |
| --- | --- | --- |
| DisplayServer/实际窗口 | Windows；`win=800x600`；`visible=800x600`；图片 800×600 | Windows；`win=1280x720`；`visible≈1066x600`；图片 1280×720 |
| 真实探针产出 | 42 张 PNG，`W5FV SUMMARY pass=57 fail=4 shots=42` | 42 张 PNG，同 57/4/42（4 条均为探针等待/常量错误，见下） |
| 日志 | `runs/w5fv_800b/run.log` | `runs/w5fv_1280b/run.log` |

- **宽屏布局**：已在 5-4 chooser、5-8 chooser、5-10 battle/award 的 1280 图抽查，左右均铺到实画边、无空白侧带/黑边；bg6 的 1400×600 原图在 4:3 与 16:9 都正常铺开（5-10 夜屋顶、月亮、卫星接收器均可见）。没有发现“宽屏新增遮挡主线”的独立问题。
- **5-4..5-9 的 Intro（tick3200 街景）与 chooser 均实际抓图**；目检 5-4 chooser（800：49 张卡网格/COFFEE_BEAN 新卡可见）、5-8 chooser（1280：全网格+MARIGOLD 可见，右侧 Gargantuar 预览完整）、5-9 的 chooser（在 `w5fv_800b_5-9_melon_flight.png` 中实际屏幕仍是全 chooser 网格，MELON_PULT 卡 300 与新植物可辨）。未见空白/缺图。注意：这些带 chooser 的 Battle 图不能当作最终战斗布局目检（原因见下）。
- **Award 屏**（800 全部目检，1280 同状态已抓图）：5-4 Watering Can、5-5 GARLIC、5-6 UMBRELLA_LEAF、5-7 MARIGOLD、5-8 MELON_PULT、5-9 finalNote 文本/纸/退路 NEXT LEVEL、5-10 银向日葵奖杯与 NEXT LEVEL 都在屏内、无主图缺失、按钮未被挡。5-9 finalNote 的文字/签名/背景完整可读。
- **5-5 Bungee Blitz 传送带**：tick1 空带（0 卡，10 槽，无 sun/普通卡槽）→ tick200 第一张 `[CHERRY_BOMB]` → tick1800 实测 `[CHERRY_BOMB,PUMPKIN,FLOWER_POT,FLOWER_POT,CHOMPER]`（图中至少 4 张在带内、1 张位于铲子下/边缘），无空白或黑带；5-10 也实际看到传送带入场（tick161 第一张 CABBAGE_PULT 从右缘入，tick1000 多张在带内滑入；见 `.../w5fv_800b_5-10_conveyor_cards5.png`）。卡片从右缓慢滑入/被铲子盖住一段是原 conveyor 入场排布；未见需要本席判 FAIL 的遮挡。
- **5-8 状态已真机推进但干净战斗图未取到**：实际种植 MARIGOLD（P_39，handle129，col1 row2，sun 500→450 正确=50 成本）；真实生成 GARGANTUAR（Z_24，handle130，HP3000，X≈599.75，row0）；半血后 state69 抛出，IMP Z_25 state71 空中 alt88 X≈466.75，随后 landing→state0 alt0 X≈256.75。**因零时间探针的选卡滑出未推进，5-8/5-9 的“战斗”截图仍被 chooser 覆盖层遮住左/中部**，不能据此声称 Marigold/Imp/Melon 美术的干净布局已目检；这是本轮证据边界（另见下）。没有把它们算成产品失败。
- **5-9**：真实种下 MELON_PULT（P_40，handle159，col1 row2，sun 500→200），第 245 tick 后真实 `Projectiles=[MELON]`（tick247 截图）；但同一 chooser 覆盖层在，`w5fv_800b_5-9_melon_flight.png` 不能作为 Melon 精灵/弹道绘制的合格目检图。finalNote 奖励已目检通过。
- **5-10 可确认的无阻断项**：bg6/night 真实绘制且宽屏无侧带；初始传送带 4 卡（CABBAGE_PULT×2/JALAPENO/ICE_SHROOM）；Boss 状态/血条叠层引用存在；tick1000 时已见 3 个 Bungee 小僵尸完整精灵；随后强制击杀到 HP1/state91→Won→银向日葵 Award（`rt.ActiveAwardReward=trophy:SILVER_SUNFLOWER_TROPHY`）正常；已见 `BossDefeated` 后自己的 `w5fv_800b_5-10_boss_defeated.png`。但这些都不能替代上面的 Boss 实体缺失 FAIL。

## OBS（不单独阻验收）

- **OBS-VIS-01｜5-10 Award 描述是未翻译的原始 key**：奖杯屏第二行文字显示 `SILVER_SUNFLOWER_TRO / PHY`（`SILVER_SUNFLOWER_TROPHY` 在词中硬换行），标题/名字/奖杯图正常。见 `runs/w5fv_800b/w5fv_800b_5-10_award.png` 与宽屏同名图。属于文本 polish；不单独判 FAIL。
- **OBS-VIS-02｜5-10 没有默认的专属 Boss 血条/进度 UI**：默认画面只能靠可选 A/S 僵尸血量叠层看到 `40000/40000`（源码检索亦未见 BossHealthBar 绘制）；已列于 `W5_M10_R137.md` 债。本席不因缺这条 HUD 单独判 FAIL，但它使 F-VIS-01（Boss 不可见）更严重。
- **OBS-VIS-03（探针，不是产品）**：本轮 5-4/5-6/5-7/5-8/5-9 的 post-chooser Battle 截图仍显示 chooser 面板；因 `Engine.TimeScale=0` 下只用 `rt.Step()` 推进了仿真 tick，没推进 `LevelScene` 的 chooser 滑出实时钟；此前 M1–M3 已用相同的真 UI 路径验证 chooser 正常滑出。此现象反推为 scratch 时钟未推进，**不记产品问题**；因此这些图不能用作战斗清洁构图目检。

## 探针 4 条 FAIL 的归因（均非产品 FAIL）

| run.log 中的 FAIL | 实测/原因 |
| --- | --- |
| `5-8 real MARIGOLD planted ... sun=450` | 我照搬 MELON 的断言写成 `sun==200`；MARIGOLD 成本 50，500→450 正确；P_39 handle129 row2 实际存在。**产品通过**。 |
| `5-10 HP31000 -> BungeesEnter82 ... hp=31000 state=79 guard=61` | BossComponent 的 `_idleWait` 是 100..200 tick；我只轮询了 60 tick 仍 Idle。R137 已以更长等待证实 9000 伤害→State82。**探针等待不足**。 |
| `5-10 Bungees drop phase yields real bungee zombies ... state=79 guard=0/0` | 上一行未进入 82，连锁；并非产品无 Bungee。此前 `5-10_conveyor_cards5.png` tick1000 实际已见 state83 与 3 个 Z_21 精灵。 |
| `5-10 HP19000 -> DropRV85 ... hp=19000 state=79 guard=81` | 同样只等了约 80 tick，尚未到 IdleWait 检查点；R137 有真实 State85 证据。 |

主仓未做任何探针/产品修改。探针在仓外 `D:/all/项目/DSH工作区/work/w5-final-visual-r141/scratchproj`（HEAD 的全量只读副本 + 新 `src/Dev/W5FinalVisualProbe.cs/.tscn`，均为 scratch）；`run-scratch.ps1` 只在临时 APPDATA 下跑。一次缺 `--scene` 参数的 400s 超时运行（`runs/w5fv_800b`）只到 TitleScene，**未产生/未采用任何结论**；有效双窗为 `w5fv_800b` 与 `w5fv_1280b`。

## 边界与未验证

- 未做自然整场游玩/录屏；状态由真实 `LevelScene+LevelRuntime` 的 tick 驱动和真实窗口渲染截图取证；未逐帧验证全部 Intro/动画/音效/粒子。只报告上面点名的实际抓图与状态。
- 未覆盖 1-1..5-3（已有 M1–M3 独立视觉验收）；未做 W5 replay（deferred）、小游戏/生存/解谜；未做全量逐像素/差分验收（非本席目标）。
- 5-10 mode1/mode2 的干净状态图未在本轮重新取到（探针等待不足）；本席不以其截图主张通过或失败。最终验收结论请 lead 以 **F-VIS-01** 汇总裁决。
