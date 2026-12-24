# W5-M2 第十一轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m2-review11-visual`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review11`。
> 项目：`D:\all\项目\PVZGodotZP`。审定 HEAD=`34b6281ba82d248a20867eb38080d783f4dfac36`（`34b6281`，R100 Bungee 预览修复）。开工 `git status --short` 为空；本席只读 production/test，未 commit，仓内仅新增本报告。
> 仓外证据根：`D:\all\项目\DSH工作区`（下文相对路径均相对此根）。原版对照：`work\pvz_research\_src\PvZ-Portable\src`。

## 0. 结论（先给 lead）

**PASS（产品级）— 审定 HEAD `34b6281`、W5-M2 首通范围内，视觉 / 坐标 / 宽屏未发现新的产品 FAIL；新 FAIL = 0。**

- R100 的 Bungee 预览 rect / 重叠优先级 / tooltip 锚点在 fresh 双窗复验成立；800×600 与 1280×720-Wide 官方 `R93W5M2Probe` 各 **111 pass / 0 fail**，24+24 PNG。
- 5-1 边界 `R49W5M1Probe` fresh 双窗各 **144 pass / 0 fail**、VALUES **91/0**，两窗 battleHash 同 `9C054AD5209480E2` len1068；无回归。
- 新角度不是复述官方固定 seed：用新 seed **20261310** 在此前未实跑的 **2560×1440 Wide** 全链独立探针中实际走到 chooser/Battle/AwardScreen；最终 **56 pass / 0 fail**。新 seed 的自然 chooser-freeze Bungee 高度是 **78**（不是作者 R100 口径的 0..40）；独立原版 rect/max-mY 模型在 Bungee 四边与重叠场的 **81 点全部一致**，真实 Input hover/click 也正确选到 Bungee。
- **OBS-11-V-01（非产品 FAIL，证据口径/覆盖缺口）**：R100 文档与探针标题把 Bungee `CURVE_SIN_WAVE` 预览高度说成 0..40、运行时样例仅 alt=1，Core 只单独验 alt0/40；原版曲线实际为 0..80（见 §3）。产品代码在本席新 seed alt78 实测仍正确，故不计产品 FAIL；但作者该范围陈述不正确，测试未覆盖 >40 的真实路径。

| 本轮 fresh 检查 | 结果 | 证据 |
| --- | --- | --- |
| 官方 `R93W5M2Probe` 800×600，profile-language runner，`-NoBuild` | exit0；**111/0**；24 PNG | `work\runs\w5r11vis_m2_noloc_800\run.log:2099`；SHA256 `1C0DD19B…F1558A`，2580 行 |
| 官方 `R93W5M2Probe` 1280×720-Wide，同一 DLL，`-NoBuild` | exit0；**111/0**；24 PNG | `work\runs\w5r11vis_m2_noloc_1280\run.log:2107`；SHA256 `73C40028…E16B1E`，2580 行 |
| 官方 `R49W5M1Probe` 800×600 / 1280×720-Wide | 各 exit0；**144/0**；VALUES **91/0**；各37 PNG | `work\runs\w5r11vis_m1_{800,1280}\run.log:536,537,2425`；SHA256 `DA5579EC…6333` / `91C8CA22…937E` |
| 新方法：独立全链探针 `W5Review10VisualProbe`（scratch 扩展）+ seed20261310，2560×1440 Wide | exit0；**56/0**；18 PNG | `runs\w5r11vis_indep_2560c\run.log:730`；SHA256 `C7C32B1D…821D`；关键 R11 行 `:177-180,251,256` |
| 任务原 runner `-Locale en`（额外诊断，800/1280） | 各 **108/3**（仅探针内 CN 段） | `runs\w5r11vis_m2_{800,1280}\run.log:809,885,894` / `:816,892,901`；见 §4，已知非产品 OBS |
| **新视觉 / 坐标 / 宽屏产品 FAIL** | **0** | — |

## 1. 只读边界 / HEAD / 范围

- HEAD `34b6281`；`git show --stat 34b6281`：R100 修改 `src/Core/SeedChooserLayout.cs`、`src/Level/LevelScene.SeedChooser.cs`、`src/Dev/R93W5M2Probe.cs`、Core 测试、`W5_M2_R100.md`/指针；相对上一轮审定 `a860453` 的产品变化仅 R99/R100 已知范围。
- 范围：只验 5-2 / 5-1 边界 / 近期 R100；首通范围；W5 finished-adventure replay 按 `WORLD5_SCOPE.md`/R96 明确 deferred，不重开；不重扫 pre-4-1 与第四大关旧全量。
- 主仓只读：未改任何 production/test，未 commit。build/运行日志/截图/scratch 均在仓外。落盘前 `git status --short` 仅并行的 REVIEW11 DATA/MECH 报告与本报告。
- scratch：`work\w5-m2-review11-visual-r141\scratchproj` 从 R10 未执行的视觉 scratch 复制，并把主仓当前 `src` 全量覆盖进去；对主仓全部 authored `.cs/.json/.tscn/.tres` 逐文件 SHA 比对：**0 changed，0 missing**，只在 scratch 多出旧 scratch 遗留的若干 Dev probe 与本轮扩展的 `W5Review10VisualProbe.cs/.tscn`。所以成品行为是 HEAD `34b6281`；新增 scratch 文件不属于主仓。

## 2. R100 修复的 fresh 双窗复验（官方 oracle）

### 2.1 111 项两窗全绿

- 800：`R93M2 SUMMARY tag=w5r11vis_m2_noloc_800 wide=0 pass=111 fail=0`（`run.log:2099`）。1280-Wide：`wide=1 pass=111 fail=0`（`:2107`），日志首行窗口 `visible=1066x600 window=(1280,720)`，24 PNG/窗。
- 相对 R100 作者报告 111/0：本席是自己启动真实 Windows 窗口、运行当前 DLL 的新日志，不复用作者截图数值。官方新增 R100 段两窗关键值一致：
  - seed20261277 fresh 5-2 到 Interactive chooser tick4250，11 previews；BUCKETHEAD@(940,62)、BUNGEE@(950,50)，alt=1。
  - 800 Bungee rect `(550,71,110x94)`；1280 local `(683,71,110x94)`；符合类型专属 `(-20,+22-altitude,110x94)`，不是通用42×115。
  - 重叠世界点(997,99)：选 BUCKETHEAD（mY62>Bungee50），真实 hover 普通 tooltip `(558/691,167,128×27)`；真实 click 打开 Buckethead Almanac type4。
  - 原通用 rect 漏掉的可点区 world(940,95)：现在 hit Bungee；真实 hover tooltip `(560/693,50,100×27)`；真实 click 打开 Bungee Almanac type20；原普通 Bungee-only 控制点 world(1025,100) 仍选 Bungee、tooltip 同位。
  - 普通 Buckethead 下体独立点 world(997,170) 回归 tooltip `(558/691,167,128×27)`。
- 本席目检两窗关键图：`..._{17_r100_overlap_bucket_tooltip,19_r100_source_bungee_left_tooltip,20_r100_left_click_bungee_almanac,21_r100_bungee_tooltip_source_anchor,22_r100_ordinary_bucket_tooltip}.png`。1280 宽屏和 800 工具提示文本完整、无旧 y155 下方锚点；图鉴页 Bungee 名称/文案/缩略图高亮正常。截图路径在对应 `work\runs\...`。

### 2.2 R49 5-1 边界与摘要

- 800：`:536 R49 VALUES ... pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；`:537 DIGEST battleHash=9C054AD5209480E2 battleLen=1068`；`:2425 SUMMARY pass=144 fail=0`。
- 1280-Wide：同 VALUES/同 digest；`:2425 SUMMARY pass=144 fail=0`。说明 R100 不涉及区域也未从 5-1 边界回归。

## 3. 新角度 — 新 seed、非默认大窗口、实际 >40 的 Bungee altitude

### 3.1 为什么这是新方法

- 之前官方 R100 固定 seed20261277 恰在 alt=1；R100 Core 只给 pure helper 输入 alt0/40；没有实际窗口在更高的 live altitude 验 rect 与 tooltip。R10 只留下未执行的 `W5Review10VisualProbe`（原 README §3 明确未运行）。本轮首次实际运行它，并在 scratch 加入 R11 的 Bungee 动态高度独立检查。
- 独立窗口 **2560×1440 Wide**（非默认 800×600/1280×720）：真实 Windows 窗口，`visible=1066x600 offset=(133,0) scale=2.402`（`run.log:15`）。新 seed **20261310** 是此前作者/前轮未用过的首通 5-2 布局，11 preview 含一只 Bungee@(950,50)。
- 模型不调用产品 `SeedChooserLayout.PreviewZombieScreenRect`：按原版 `Zombie.cpp:338` Bungee rect(-20,22,110×94)、`:8305-8322` GetZombieRect 的 mBodyY=-altitude、`:3043-3064` ZombieHitTest 的 max mY（严格 >，平手保留先遍历）独立计算所有 preview 的命中对象，再和真实 private hit test 比较。

### 3.2 关键实测（`runs\w5r11vis_indep_2560c\run.log`）

- `:177 R11-A PASS`：chooser Interactive/tick4250，11 previews，仅一只 Bungee@(950,50)。
- `:178 R11-B PASS`：**自然 chooser-freeze altitude = 78**（`range=78..78`，不是作者写的0..40），在其四边/内部网格 9×9=**81** 个点，独立 rect+max-mY 模型对项目实际命中对象 **0 mismatch**；包括 rect 顶部因 altitude78 到 **-6**、底部88、x683..793 的边界。
- `:179 R11-C PASS`：点 local `(738,1)` 在 alt78 Bungee rect `(683,-6,110,94)` 内且真实窗口可见；direct hit=BUNGEE_ZOMBIE。
- `:180 R11-D PASS`：真实 Input 物理像素 hover 后 `_chooserPointer=(738,1.001)`（<1px），tooltip `(693,50,100,27)`，与原版 Bungee 特判 y=mY=50、rect centre x=743 未变；位于宽屏 visible span `-133..933` 内；截图 `runs\w5r11vis_indep_2560c\w5r11vis_indep_2560c_03b_r11_bungee_dynamic_tooltip.png` 目检：顶侧 Bungee 压低出屏边（由 alt78 正常造成）、淡黄 tooltip 在顶上部无裁切。
- `:251 R11-E PASS`：真实 Input click 该 alt78 Bungee-only 区域 → `open=True selected=20`（Bungee Almanac，不是别的僵尸）。`:256 R11-F PASS`：关闭后回 Interactive chooser/11 previews/bank0，无自动选卡。
- 同一探针原有 49 条整链检查也全部通过：新 seed20261310 的真实 Intro→Chooser34→真实 Input 轮询 PUFF/FLOWER_POT tooltip→真实点6张→SUN→Re-pick→SUN→ROOF→YES→Battle20波/20盆/sun50→逐tick清场14929→KERNEL_PULT 奖励落地→Won→AwardScreen Cornpult art→真实 Input NEXT LEVEL→pending5-3；`:730 SUMMARY ... pass=56 fail=0`；18 PNG。

### 3.3 OBS-11-V-01（非产品 FAIL）— 作者 alt 0..40 的范围陈述错误，测试只到 40

- 原版 `Lawn/Zombie.cpp:1391`：`mAltitude = PvzpAnimateCurve(200,0,mPhaseCounter,40,0,CURVE_SIN_WAVE)`。`PvzpCommon.h:119-140`：`CURVE_SIN_WAVE` 的 warp=`sin(2πt)`，返回 `(0-40)*sin(2πt)+40`，故 **0..80**（t=0.25→0，t=0.75→80），不是0..40。项目 `BungeeComponent.cs:213-219` 的公式也产生0..80；实际新 seed chooser 冻结在78。
- `docs/W5_M2_R100.md:7` 写 cutscene altitude「40..0」，`:19-20` 仅alt1；`src/Dev/R93W5M2Probe.cs:478` 标题写「Bungee altitude0..40」且断言 `>=0 && <=40`。该断言只因固定 seed20261277 落在 alt1 才通过；换到合法首通 seed20261310 时 alt78 会让该范围断言误失败，而产品 rect/tooltip 实际正确（§3.2）。
- **裁定：不是当前用户可见产品缺陷，不另计新 FAIL**；是作者报告/探针 oracle 的范围错误与未覆盖 >40 真实路径。建议把 R100 文档/探针描述改成0..80，并补 alt>40 的运行时回归（本报告的 scratch R11-B/D/E 已给实证）。

## 4. 证据口径与探针自校（均非产品 FAIL）

- 任务原 runner 会向 Godot 传 `--locale=en --lang=en`，覆盖官方探针内部的 CN profile 段，故原 runner 两窗各 108/3；3 FAIL 全是探针内 CN 场景实际仍英文（`chinese=False`/`Nocturnal...`），与前轮 REVIEW2 OBS-01 同根。用仓外仅删两条 locale 覆盖、其余同内容的 `work\w5-m2-review11-visual-r141\runner-nolocale-r141vis.ps1` 重跑同 DLL，两窗均111/0。本席不把默认 runner 的108/3算产品失败，也不伪称111/0来自原 runner。
- 2560 probe 初版 T2 用「tooltip 必须在居中 800×600 内容」的断言，实际 R107 规则允许 16:9 span 的 `-O..800+O`；PUFF tooltip顶左 `-133,271` 是宽屏左侧全可见（物理 `(pos+offset)*scale` 在窗口内），已仅在 scratch 修正断言。最终 `T2` 与全部T1/T3等通过。
- 本席初版 R11 oracle 误以为 chooser 期间 `rt.Step()` 会推进 preview 且范围0..40（实际 `LevelRuntime.Advance.cs:15-18,27-29` 对 Chooser直接return，冻结高度）；试跑 `w5r11vis_indep_2560b` 的 R11-B/D/E FAIL 全因此误设，改为验证自然冻结的 alt78 并把点击点选在屏内 `(738,1)` 后，最终 `w5r11vis_indep_2560c` 同代码/同构建全部 PASS。`w5r11vis_indep_2560` 48/1、`...2560b` 53/3 是 scratch 自校中间日志，不当作产品证据/不掩盖最终56/0。

## 5. 诚实边界 / 未做

- 按 lead「立即落盘、不再扩跑」：最后只完成最终 2560×1440 Wide 独立探针；未再跑其它非默认窗口/HD。官方双窗是800×600与1280×720-Wide。未做 Core/golden/selftest/validate/capability fresh（本席只读视觉，不引用作者数字冒充自跑）；未做音频听感、未自然打完20波（官方/独立探针均为确定性清场到奖励）；未测replay/pool49；未重扫 pre-4-1/W4 旧全量。
- 2560 独立探针全链是对 R10 未执行probe的首次实跑 + 本席 scratch 增加 R11；并非全新从零写整链，新增部分聚焦 R100 alt边界。报告不把 alt>40 通过扩张成所有更高层级通用证明。

## 6. 复现命令 / 证据索引

```powershell
# 官方双窗（profile-language；无CN CLI覆盖）
pwsh -NoProfile -File work\w5-m2-review11-visual-r141\runner-nolocale-r141vis.ps1 -Tag w5r11vis_m2_noloc_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\w5-m2-review11-visual-r141\runner-nolocale-r141vis.ps1 -Tag w5r11vis_m2_noloc_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
# 5-1边界：同 runner -Scene res://src/Dev/R49W5M1Probe.tscn，800x600 及 1280x720 -Wide
# 新角度2560独立全链（scratch；只改scratch Dev probe，不改主仓）
pwsh -NoProfile -File work\w5-m2-review11-visual-r141\run-scratch11vis.ps1 -Tag w5r11vis_indep_2560c -Resolution 2560x1440 -Wide -TimeoutSec 600
```

| 证据 | 关键值/路径（相对 `D:\all\项目\DSH工作区`） |
| --- | --- |
| 官方5-2双窗no-locale | `work\runs\w5r11vis_m2_noloc_800\run.log:2099` 111/0；`...1280\run.log:2107` 111/0；各24PNG；SHA256见§0 |
| 官方5-1边界双窗 | `work\runs\w5r11vis_m1_800\run.log:536-537,2425`；`...1280\run.log` 同号；各144/0，VALUES91/0，battleHash一致 |
| 原 runner默认locale诊断 | `runs\w5r11vis_m2_800\run.log:809,885,894,2087`；1280同三条CN假FAIL；800 SHA256 `C3077B65…60E93` |
| 独立全链最终log | `runs\w5r11vis_indep_2560c\run.log:15`窗口；`:177-180,251,256` R11；`:730` 56/0；SHA256 `C7C32B1D…448821D`，853行/18PNG |
| 独立全链关键图 | `runs\w5r11vis_indep_2560c\w5r11vis_indep_2560c_03b_r11_bungee_dynamic_tooltip.png`（alt78真实hover）；`..._02_tooltip_puff.png`（宽屏左缘 tooltip） |
| 官方关键图（1280） | `work\runs\w5r11vis_m2_noloc_1280\w5r11vis_m2_noloc_1280_{17,18,19,20,21,22}_*.png`；800对应目录 |
| 原版锚点 | `work\pvz_research\_src\PvZ-Portable\src\Lawn\Zombie.cpp:1391,338,8305-8322`；`Lawn\Board.cpp:3043-3064,3270-3276`；`PvzpLib\PvzpCommon.h:119-140`；`SexyAppFramework\misc\Rect.h:91-107` |
| 主仓源码锚点 | `src\Core\SeedChooserLayout.cs:377-402`；`src\Level\LevelScene.SeedChooser.cs:1618-1642,1745-1764`；`src\Actors\BungeeComponent.cs:213-219`；`src\Level\LevelRuntime.Advance.cs:15-18,27-29` |

**最终判定：W5-M2 第十一轮视觉 / 坐标 / 宽屏席，审定 HEAD `34b6281`，首通范围：产品级 PASS；新视觉 / 坐标 / 宽屏 FAIL=0。** 唯一新增实质发现是 OBS-11-V-01（作者 alt 范围陈述/覆盖错误；产品 alt78 实测正确）。仓内只新增本报告；未改 production/test、未 commit。
