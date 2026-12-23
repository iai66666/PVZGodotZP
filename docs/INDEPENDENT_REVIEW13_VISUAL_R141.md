# W4 独立验证 #13 — 视觉 / 坐标 / 宽屏派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（fresh 第十三轮，成员 `w4-review13-visual`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=6d393c4d5b55b9cbce91679734c5df7f0e9afd8e`（6d393c4，2026-12-24 06:55:40 +0800，`fix(r141): M12-01 mower shield_hit suppression, Ladder DetachShield RNG, Dancer head z-order`）。开工 `git status --porcelain` 为空；落本报告前同轮另两席已新增 `docs/INDEPENDENT_REVIEW13_DATA_R141.md`、`docs/INDEPENDENT_REVIEW13_MECHANISM_R141.md`（非本席所写）。
> 只读边界：未改 production/test、未 commit；主仓唯一新增为本报告。work-only 探针副本、脚本、日志只在 `D:/all/项目/DSH工作区/work/r13vis/` 与 `runs/r13vis_*`。
> 口径：`[S]`=`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`；`[P]`=本席本轮 fresh 真窗实跑；`[D]`=读取本仓数据/源码静态核对；`[W]`=只在 work-only HEAD 副本新增的独立探针。未运行原版 exe、未新反编译。
> 已读：`docs/FIDELITY_GATES.md` 全文；`docs/USER_BUG_LEDGER_W1_W3.md`（§0–§5 口径/契约/§6 V0–V9）；前 12 轮 VISUAL 报告（重点 RL12 全文，其余标题/结论）；`W4_REVIEW12_MOWER_CUE_ZORDER_R173.md`、`W4_REVIEW11_ALLTYPE_MOWER_R172.md`、`W4_GOLDEN_RECORD_R141.md`、`W4_LEVEL410_R141.md` 全文；本轮 `git show HEAD` 的 production/probe/test diff；[S] 的 Zombie.cpp / Board.cpp / Plant.cpp / Plant.h / ConstEnums.h 相关段。

## 0. 结论（先给 lead）

**视觉 / 坐标 / 宽屏（本席已跑范围）：FAIL — 新坐实 1 条 Round26 引入的视觉 FAIL，`R13-V01`（Dancer DropHead z-order 过修）。Round26 的 Dancer z 项未关闭，不能签发布 PASS。**

1. **R13-V01 [FAIL，新；双窗一致] Round26 把 Dancer 掉头的 z 从 `row*10+2` 改到 `actor-1 = row*10+0`，落到植物槽/地影槽：Dancer 头现在画在同排所有普通僵尸本体（`row*10+1`）和普通掉头（`row*10+2`）之下；源版是 `303007+row*10000`，高于普通僵尸本体 `303004`、普通头 `303005` 和所有植物（≤`302800`），只低于自己/Backup 等 offset 8 的本体 `303008`。** 根因是 Round26 只用「actor−1」表达源的 `mRenderOrder−1`，忽略了源 Dancer 的 `aRenderOffset=8`（普通僵尸默认 4）。同时 `row*10+0` 与植物槽同数值：后创建的植物同 z 树序更高，会盖住 Dancer 头（源 303007 严格高于一切植物）。详见 §5。
   - [P] 独立 work-only 探针 `R13VisualAuditProbe` 双窗 **15 PASS / 4 FAIL**（4 条 FAIL 恰为本席按源写的「必须高于普通僵尸/普通头/植物」断言：B5、B6、C1、D3）；800×600 与 1280×720 -Wide 的结果标准化后 27 行 0 diff。
   - 官方 R164 双窗仍 **72 PASS / 0 FAIL**（其 Scene G 只断言了「Dancer head == Dancer actor−1」这个 Round26 自己写死的字面映射，未与同排普通僵尸/植物比序，故抓不到本 FAIL）；其余旧探针/基线不因此翻红。
2. **M12-01（Z07 READY mower 无多余 shield_hit）fresh 双窗 PASS**：R164 Scene H 实测 T 的 CueLog 恰 `[mower,mower_splat]`、shield 0/0、squash Dying、kills+1。
3. **基线全绿**：build exit0；Core **1876 passed / 0 failed / 0 skipped**；CoordinateGate PASS 189 files；LevelIdGate PASS 170 files；capability current；隔离 `--validate-data` exit0（`levels=50 … crossIssues=0`）；1-1 selftest **239/0**；save golden **30/0**。
4. **R129 多 seed fresh 8/8 全绿**（default / 1618033988 / 987654321 / HD 424243 × 两窗，pass 404/404/408/412 ×2，fail=0，exit0）。
5. **前 12 轮视觉回归 fresh 24/24 全绿**：12 个官方视觉探针 ×2 窗，每窗 700 checks（24 run 共 1400），全部 exit0、fail=0。
6. **mower 表静态复核未变**：`actors.json` 33 行中 26 行有 `mowerSquash`、7 行 null 恰为 `{Z_13,Z_21,Z_23,Z_24,Z_25,Z_26,Z_33}`；26 行全为 8 帧/101 update/51 tick/8fps 且 frames 与 Z_01 基类逐值相同；22 个被引用的头/臂图文件均存在；`damageStates==null` 的 15 行（dataOnly/未实现边界）未变。
- 同轮 MECHANISM 席报的 `R13-M01`（Z12 Snorkel 陆地 mower 无 51-tick squash）与 DATA 席 `R13-D01`（Z22 Ladder RNG 只 1 draw）不属本席认领范围；本席报告独立坐实 R13-V01，且与 MECHANISM 的 R13-M02（后种植物 tie，本席 C1/C2 亦复现）部分重叠。**本席从视觉角度的加码**：源 Dancer 自己的 `aRenderOffset=8` 使 head=`303007`，还严格高于同排普通僵尸本体 `303004` / 普通头 `303005`；MECHANISM 报告用默认 offset 4 得到 `303003` 的算式漏了 Dancer 自己的 offset 8，但 `Dancer head 低于普通僵尸` 这一更强 FAIL 不依赖 plant tie 也成立（B5/B6/D3）。

## 1. 实跑基线（HEAD 6d393c4，本轮 fresh）

| 项 | 实测 | 证据（相对 `D:/all/项目/DSH工作区`） |
| --- | --- | --- |
| build `dotnet build PVZGodotZP.sln -c Debug --nologo` | exit0，0 errors | `work/r13vis/build.log` |
| Core `dotnet test …Core.Tests --no-build` | exit0，**1876 passed / 0 failed / 0 skipped** | `work/r13vis/core.log` |
| CoordinateGate | exit0，PASS 189 files scanned | `work/r13vis/coordinate.log` |
| LevelIdGate | exit0，PASS 170 files scanned | `work/r13vis/levelid.log` |
| capability `--check` | exit0，current | `work/r13vis/capability.log` |
| `--validate-data`（隔离 APPDATA，headless） | exit0，`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `work/r13vis/r13vis-validate-data.log` |
| 1-1 `--selftest` headless | exit0，`LEVEL SELFTEST done passes=239 failures=0` | `work/r13vis/r13vis-selftest.log` |
| `tools/save_golden/run-save-golden.ps1` | exit0，`GOLDEN SAVE SUMMARY pass=30 fail=0`（2-5 KNOWN-REJECT 仍 rejected） | `work/r13vis/r13vis-save-golden.log` |
| HEAD / 开工状态 | `6d393c4d…`；`git status --porcelain` 空 | `work/r13vis/head.txt`、`status-before.txt` |

脚本 `work/r13vis/baseline-more.ps1`（隔离 APPDATA/LOCALAPPDATA/TEMP，`PVZ_EN_DIR`/`PVZ_CN_DIR` 指原版目录）。

## 2. 官方真窗 R164（本轮 fresh 双窗）

| Tag | 窗口 | 结果 | 日志 |
| --- | --- | --- | --- |
| `r13vis_burn43` | 800×600 | **72 PASS / 0 FAIL**，exit0 | `runs/r13vis_burn43/run.log` |
| `r13vis_burn169` | 1280×720 `-Wide`（visible 1066×600） | **72 PASS / 0 FAIL**，exit0 | `runs/r13vis_burn169/run.log` |

- 两窗 `R164 BURN SUMMARY tag=… pass=72 fail=0 wide=False/True`；exit0；`work/r13vis/r13vis_burn43.out`、`r13vis_burn169.out`。
- Scene H（R12-M01）实测原文：`R164 BURN PASS R12-M01 Z07 ScreenDoor READY mower T CueLog exactly [mower,mower_splat] (NO shield_hit from TakeShieldDamage), enters squash Dying shield0/0 kills+1 detail=squash=True phase=Dying shield=0/0 kills=1/0 cueLogBefore=2 newCues=[mower,mower_splat]`。
- Scene G 的 z 断言原文：`… z dancer=20/21-1 backup=22/21+1 generic=22/21+1 …` —— 它只证明 Round26 写了 `actor−1`，**没有**与同排普通僵尸/植物比较；这个断言本身把有疑问的压缩映射写成了期望（本席 B4/D2 同样复现了 `20 == 21−1`，同时 B5/B6/C1/D3 按源比序 FAIL）。
- 官方 runner 未传 `--seed`（默认 20261213）；两窗都是真实 Windows 非 headless（日志显示 OpenGL Windows、visible 尺寸）。

## 3. 新 FAIL — R13-V01：Dancer DropHead z-order 过修

### 3.1 [S] 源版真实序（这是 FAIL 的判据）

- [S] `Lawn/Zombie.cpp:244-245`：普通僵尸 `aRenderOffset = 4`；`:651-665` `case ZOMBIE_DANCER:` 设 **`aRenderOffset = 8`**（Backup 亦 8，但只有 DANCER 的 DropHead 取 −1）；`:898` `mRenderOrder = Board::MakeRenderOrder(aRenderLayer, mRow, aRenderOffset)`；`Board.cpp:477-483` `MakeRenderOrder(layer,row,offset)=row*10000+layer+offset`；`ConstEnums.h:978-989` `RENDER_LAYER_ROW_OFFSET=10000`、`PLANT=302000`、`ZOMBIE=303000`、`PARTICLE=307000`。
- DropHead：`Zombie.cpp:3539` `aRenderOrder = mRenderOrder + 1`；`:3558-3561` `if (mZombieType == ZOMBIE_DANCER) aRenderOrder = mRenderOrder - 1;`。DropArm 恒 `:3836 mRenderOrder+1`。
- 所以 **Dancer lead**：body = `row*10000+303008`，DropHead = `row*10000+303007`。普通 Z_01：body `303004`、DropHead `303005`。植物 `Plant.cpp:504-533` `CalcRenderOrder=row*10000+302000+(anOrder*5−mX+800)`，`Plant.h:120-128` 枚举 LILYPAD0/NORMAL1/PUMPKIN2/FLYER3/CHERRYBOMB4 → 全植物落在 3020xx–3028xx（`Board.cpp:486` ladder 302800 为最高之一）；**全部 < 303007**。即：**Dancer 头在源版严格高于普通僵尸本体、普通掉头、所有植物，仅低于 Dancer/Backup 等 offset 8 的本体**（Digger offset 7 时与 head 同值，属另一既有压缩残项）。
- 旁注（未当本轮断言）：`Zombie.cpp:8183-8190 SetRow` 会把 mRenderOrder 重置成 offset 4（仅 yucky-face 换行/墓碑等路径）；普通 Dancer 入场不调用 SetRow，故标准 Dancer 为 offset 8。`SummonBackupDancer` 的 SetRow 同样把 Backup body 变 303004，不影响本结论。

### 3.2 [D] 端口 Round26 实际

- `src/Actors/ActorRenderOrderRules.cs:9-12,36-38,48-51`：压缩槽 `row*10+0`=plant（也是 GroundShadowLayer 的 z），`row*10+1`=zombie（全部僵尸同槽，源 offset 4/8 的差别本来被压缩掉），`row*10+2`=mower/armor-drop/limb；`UseRaisedRenderOrder` 时 plant 到 `row*10+3`。
- Round26 `src/Presentation/Actors/PlantZombieActors.cs:3115` `var headZIndexOffset = State.Definition.Dancer is not null ? -1 : 1;`，`:3119/3129` 传入 `SpawnLimbParticle`（`:3188` 默认 1，`:3244` `node.ZIndex = ZIndex + zIndexOffset`）。
- row2 实测：Dancer actor z=21、**head z=20**；普通 Z_01 actor z=21、普通 ZombieHead limb z=22。即 Round26 修好后 Dancer 头掉到：① 低于所有同排僵尸本体；② 低于普通掉头；③ 与植物同 z（同 parent EntityLayer，后 AddChild 的节点树序更大 → 同 z 时盖住 Dancer 头，Godot CanvasItem 同 ZIndex 按树序）。
- **为什么是「过修」**：Round26 前 head=`actor+1`=`row*10+2`=22，至少高于同排普通僵尸（22>21，符合源 303007>303004）和植物；旧值的问题只是也高于自己本体（源应低于自己 body）。新值 `−1` 把「低于自己本体」实现成「低于全部 zombie/普通 limb」，并把 head 降进 plant/地影槽。在现有 10 槽压缩下没有「(普通僵尸, offset8本体) 之间」的槽：仅把 `row*10+1` 同槽再按树序也不行。**修向（只建议，本席不改）**：给 row 增/重排压缩槽，或把 zombie 子层偏移（4/8 等）纳入统一映射，使 Dancer head 严格高于一切 plant、高于普通 zombie body/head，并低于自己/Backup 的 body；至少不能留在 row*10+0。

### 3.3 [P] 独立真窗探针（fresh work-only，`work/r13vis/repo` = git archive HEAD 6d393c4）

- 探针：`work/r13vis/repo/src/Dev/R13VisualAuditProbe.cs/.tscn`（只在 work-only 副本；真实 `LevelScene.tscn 1-1`、`Engine.TimeScale=0`、`rt.Step()` 100Hz 逐 tick、Windows 非 headless、隔离 profile、en、HD off、seed 20261213）。runner `work/r13vis/r13probe-runner.ps1`（由官方 runner 复制，root/project 指 work 副本 + Extra 透传）。
- 结果：`runs/r13vis_probe43c/run.log`（800×600）与 `runs/r13vis_probe169b/run.log`（1280×720 -Wide，visible 1066×600）均 **pass=15 fail=4**，exit1。把 tag/wide/visible 归一后 27 行 0 diff（全部检查文本完全一致）。4 条 FAIL = B5、B6、C1、D3（均为「按源必须更高」的断言失败，不是夹具/探针异常；所有夹具/落头/时长前置断言 PASS）。
- 探针实值（两窗相同）：
  - 普通对照：`B_PRE ordZ=21 dancerZ=21`；`B_ORD lethal=True headDropped=True headZ=22 limbs=particles/ZombieHead.png:z22:age0:g90:idx34:parEntityLayer`；B2（22>21）PASS。
  - Dancer 正常致死：`B_DANCER lethal=True headDropped=True headZ=20 actorZ=21 limbs=particles/ZombieDancerHead.png:z20:age0:g90:idx35:parEntityLayer`；B4（20==21−1，Round26 字面映射）PASS；**B5 FAIL** `dancerHeadZ=20 ordinaryZ=21 source=[303007 > 303004]`；**B6 FAIL** `dancerHeadZ=20 ordinaryHeadZ=22 source=[303007 > 303005]`。
  - 后种植物：`C_PLANT plantZ=20 plantIdx=36 headIdx=35 sameParent=True plantName=Actor_P_01_8`；C2（同 z 后加入 sibling 更大 → 画在头上）PASS；**C1 FAIL** `dancerHeadZ=20 plantZ=20 source=[303007 > 302505 （P_01 x300 的 CalcRenderOrder）]`；源全植物 302000–302800 均 < 303007。
  - mower T+51（Round26 改动直接路径）：T=51 前无头，`D_MOWER squashT=True noHead50=True removed=True headZ=20 actorZBefore=21 ord2Z=21 headImg=particles/ZombieDancerHead.png g=0 a=190`；同轮还出 `reanim/Zombie_Jackson_outerarm_hand.png:z22`（arm 仍 actor+1，符合源 DropArm）；D2（20==21−1）PASS；**D3 FAIL** `dancerHeadZ=20 ordinaryZ=21`。
- 截图（窗口级 PNG，供复核；不以目检替代数字）：`runs/r13vis_probe43c/r13vis_probe43c_b_dancer_vs_ordinary.png`、`…_c_dancer_head_after_later_plant.png`、`…_d_mower_dancer_head.png`；169 同三名于 `runs/r13vis_probe169b/`。
- 最小复现（probe B/C）：fresh 1-1 row2，Z_01 于 x=330、Z_09 于 x=300，AI off；`ActorSimulation.ApplyDamage(z1,10000,DamageKind.Normal,host)` 与 `ApplyDamage(zd,10000,Normal,host)` 后 `Frames/SyncVisualFrame` → 普通头 z22、Dancer 头 z20（actor z21）；再 `Bridge.Spawn(P_01, x=300,row2)` → plant z20、sibling index 36 > head 35（同 EntityLayer）→ 植物盖 Dancer 头。命令：`work/r13vis/r13probe-runner.ps1 -Tag <新名> -Locale en -Resolution 800x600 -Scene res://src/Dev/R13VisualAuditProbe.tscn -TimeoutSec 300 -NoBuild`（-Wide 则 1280x720）。
- 定级：G6「层、阴影、贴图/白边/错位：逐对比较」+ FIDELITY_GATES §4「视觉/坐标/宽屏派必须找新 FAIL」。这是 Round26 新改动直接造成的可见遮挡错误（Dancer 头被普通僵尸/后种植物盖住），**不是**把 R12 的 UNVERIFIED 线索简单转正：R12 只读到「端口 +1 vs 源 −1」，本轮用源 Dancer offset 8 的完整数序 + 双窗真窗实测坐实其修法错误。

## 4. 旧视觉回归 fresh 双窗矩阵（官方 runner，全新 tag/profile）

| Probe | 800×600 | 1280×720 -Wide |
| --- | ---: | ---: |
| R151 SplitStarDigger | 60 / 0 | 60 / 0 |
| R160 World4YetiReplay | 47 / 0 | 47 / 0 |
| R161 Rake | 33 / 0 | 33 / 0 |
| R162 OrdinaryRake | 14 / 0 | 14 / 0 |
| R163 RakeBobsled | 9 / 0 | 9 / 0 |
| R159 World4Level410 | 61 / 0 | 61 / 0 |
| R141 Fog | 67 / 0 | 67 / 0 |
| R131 HitFxLayer | 103 / 0 | 103 / 0 |
| R142 ChooserStore | 37 / 0 | 37 / 0 |
| R127 ThreepeaterPreviewEdge | 189 / 0 | 189 / 0 |
| R155 PogoMagnet | 29 / 0 | 29 / 0 |
| R153 Pumpkin | 51 / 0 | 51 / 0 |

- 24 run 全部 exit=0、fail=0；每窗 700 checks、两窗 1400。逐 run 日志 `runs/r13vis_<n>_{43,169}/run.log`；汇总 `work/r13vis/matrix-results.txt`（以 `MATRIX_DONE` 结束）；矩阵脚本 `work/r13vis/matrix.ps1`。
- 这 12 个是 RL11/RL12 同口径视觉回归集；**不是前 12 轮全部探针**（历史全量约 67+ 配置）。未跑项不计 PASS（§7）。所有 run 真实 Windows 非 headless、en、HD off、非全屏、默认 seed。

## 5. R129 多 seed 双窗 fresh（全部 exit0，fail=0）

| Seed / 配置 | 800×600 | 1280×720 -Wide |
| --- | ---: | ---: |
| 20261213 (default, HD off) | 404 / 0 | 404 / 0 |
| 1618033988 (HD off) | 404 / 0 | 404 / 0 |
| 987654321 (HD off) | 408 / 0 | 408 / 0 |
| 424243 (HD on) | 412 / 0 | 412 / 0 |

- 8 个 run 全部 exit0；日志 `runs/r13vis_r129{def,s1618,s987,hd424243}_{43,169}/run.log`；汇总 `work/r13vis/r129-results.txt`。R129 probe 需 `--seed=`，官方 runner 无该参数，故用其逐字复制加 `-Extra` 的 `work/r13vis/r13vis-runner.ps1`（root 修正到 DSH工作区；其余 flags/env 与官方一致）跑。窗口/visible 两窗记录于 SUMMARY（1280×720→1066×600），默认 seed 的 R129 边界断言 404/0 与 RL11/RL12 一致。HD 424243 的 window 行只显示 800x600/1280x720；HD 开由 `--hd=1`+settings 给出（历史同口径）。

## 6. Round26 静态复核（[S]/[D]，只读）

- **Dancer z 改动**：`PlantZombieActors.cs:3112-3131` 仅把 head（及 head extras）的 `zIndexOffset` 改成 Dancer ? −1 : 1；`:3188` 其他 SpawnLimbParticle 调用（arm 等）仍默认 +1；`applyArmDrop` 不受影响。已用 [P] 验证 head=actor−1、普通 limb 不变（B2：Z_01 head 22=21+1；D 段 Dancer arm 22）。
- **mower 表**（独立解析 `src/Data/GameData/actors.json`，`work/r13vis/mower-audit.js` → `mower-audit.txt`）：33 zombies / 26 有 `mowerSquash` / 7 null 恰 `Z_13,Z_21,Z_23,Z_24,Z_25,Z_26,Z_33`；26 行均为 `rateFps=8, updateTicks=101, durationTicks=51, frames=8` 且 frames 与 Z_01 基类逐值相同（`SHAPE_ISSUES []`）；22 个被引用头/臂图（`particles/…`→`startup_slice/images/…`、`reanim/…`→`startup_slice/reanim/textures/reanim/…`）全部存在（`missing []`）；`damageStates==null` 的 15 行 = Z_11,Z_13,Z_21,Z_22,Z_23,Z_24,Z_25,Z_26,Z_27,Z_28,Z_29,Z_30,Z_31,Z_32,Z_33（既知 dataOnly/未实现边界，未变，不重复计新 FAIL）。Z_09 `dancer` 非空、Z_10 只有 `backupDancer`。
- **M12-01 跳过 shield_hit**：`ActorSimulation.cs` `normalMowerDrop = kind==Mower && MowerSquash!=null` 跳过 `ArmorFoley.PlaysShieldHit`；普通非 mower 伤害仍走原路（R164 Scene H 与既有 AudioRng 探针不在本席重跑范围，本席只引用 fresh R164 Scene H + 静态）。**Ladder RNG** 改动非本席视觉范围（同轮 DATA 席 R13-D01 另报）。
- **Round24 主路径**（R164 双窗 72/0 全绿）未翻红：Balloon/Pogo T 头、Z07-10 mower squash、类型图、护甲先清等旧断言均在本轮 72 项内。

## 7. 未验 / 限制（不计 PASS）

- 未跑：前 12 轮全部探针（仅 12 个视觉探针 + R164 + R129×8 + 独立 probe）；中文/zh-Hans、全屏、1920×1080、高倍速/长跑、自然完整对局 20 波、全部 50 关预览（DATA 席负责）、4-5/5-x 未迁移关。
- 未运行原版 EN 1.0.0.1051 exe 或录像；[S] 为本地 PvZ-Portable 源；[O] 二进制/原版执行未新做（沿用项目归档证据口径）。
- 独立 probe 只覆盖 Dancer 的两条死亡路径（普通致死 Normal + READY mower T/T+51）、普通 Z_01 对照与后种 P_01；未覆盖 Dancer 的 burn/chomp/eaten 等其他掉头入口（代码都走同一 ApplyHeadDrop，静态同风险）、未覆盖 Dancer 的 yucky-face SetRow 源 quirk；`SpawnLimbParticle` 对 Dancer head extras（数据为空）无影响。B6 的 ordinaryHeadZ=22 取的是普通 Z_01 正常致死头（源 303005）。
- 截图仅窗口级，未做逐像素 alpha 合成定序；层序结论依据 [S] 完整数序、[D] 端口 ZIndex、[P] 节点 ZIndex 与同父 sibling index（Godot 同 Z 树序）。
- 未复跑其他席位的独立 probe；本席不重复认领 R13-M01/R13-D01/R13-M02。同轮三席结果请 lead 汇总；本报告仅对视觉/坐标/宽屏席独立结论负责。

## 8. 证据索引（相对 `D:/all/项目/DSH工作区`，除注明外）

- 主仓：`HEAD=6d393c4d5b55b9cbce91679734c5df7f0e9afd8e`；本席唯一新增 `docs/INDEPENDENT_REVIEW13_VISUAL_R141.md`；未 commit、未改 production/test。
- 基线：`work/r13vis/build.log`、`core.log`、`coordinate.log`、`levelid.log`、`capability.log`、`r13vis-validate-data.log`、`r13vis-selftest.log`、`r13vis-save-golden.log`、`baseline-more.ps1`、`head.txt`。
- R164：`work/r13vis/r13vis_burn43.out`、`r13vis_burn169.out`；`runs/r13vis_burn43/run.log`、`runs/r13vis_burn169/run.log`（72/0×2）。
- R129：`work/r13vis/r13vis-runner.ps1`、`r129-matrix.ps1`、`r129-results.txt`；`runs/r13vis_r129{def,s1618,s987,hd424243}_{43,169}/run.log`（8 run）。
- 视觉矩阵：`work/r13vis/matrix.ps1`、`matrix-results.txt`；`runs/r13vis_<probe>_{43,169}/run.log`（24 run）。
- 独立探针：`work/r13vis/repo/src/Dev/R13VisualAuditProbe.cs`（A/B/C/D 组；B5/B6/C1/D3 为源判据 FAIL 行）、`.tscn`；`work/r13vis/r13probe-runner.ps1`、`probe-build.log`、`probe-build2.log`、`probe-build3.log`；`runs/r13vis_probe43c/run.log`（15/4）、`runs/r13vis_probe169b/run.log`（15/4）；截图 3+3 张见 §3.3；`work/r13vis/crop_b.png`、`crop_c.png`（放大核对用）。`work/r13vis/r13vis_probe43{,b}.out` / `r13vis_probe169.out` 是修正探针自身读取已释放 actor 前的中间 run（不用于判定；43c/169b 为最终）。
- 数据静态：`work/r13vis/mower-audit.js`、`mower-audit.txt`。
- [S] 锚点：`Lawn/Zombie.cpp:244-245,651-665,898,3539,3558-3561,3836,8183-8190`；`Lawn/Board.cpp:477-483,486`；`Lawn/Plant.cpp:504-533`；`Lawn/Plant.h:120-128`；`ConstEnums.h:978-989`。
- 端口锚点：`src/Actors/ActorRenderOrderRules.cs:9-12,36-38,48-51`；`src/Presentation/Actors/PlantZombieActors.cs:3112-3131,3186-3188,3244`；`src/Actors/ActorSimulation.cs:538-569`（M12-01 跳过/Ladder）；`src/Data/GameData/actors.json`。

## 9. 判定

**视觉 / 坐标 / 宽屏（本席、本轮已跑范围）：FAIL — 新坐实 `R13-V01`（Dancer DropHead z-order 过修：head=row*10+0 落在同排普通僵尸 body/head 与植物之下；源 Dancer head=303007+row*10000 高于普通 body 303004/head 303005/全部植物）。** Round26 的 Dancer z 项未关闭；本席其余 fresh 基线/R164 72-0×2/R129 8-8/视觉矩阵 24-24 全绿，但均不能抵消该 FAIL。整体发布请 lead 合并三席：另有 MECHANISM R13-M01（Z12 Snorkel 陆地 mower 无 squash）及 R13-M02（Dancer head 后种植物 tie）等 FAIL，发布 PASS 不成立。
