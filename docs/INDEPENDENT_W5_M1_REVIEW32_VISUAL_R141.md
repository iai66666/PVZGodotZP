# W5-M1 第三十二轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review32-visual`（第三十二轮视觉只读席；未参与 R49–R93 制作，也未参与前三十一轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review32`。
> 项目：`D:/all/项目/PVZGodotZP`。审定基线 HEAD=`2699becdf2f027495b3e53653435b82a7a8ebf8d`（`2699bec`，第 31 轮三席 PASS 后 docs-only；`git show --stat HEAD` 仅 3 份 REVIEW31 文档、273 insertions；`git diff --stat 5cdb7b3..HEAD -- src tests` 为空）。开工 `git status --short` 为空；运行中只见另席 `docs/INDEPENDENT_W5_M1_REVIEW32_DATA_R141.md`（非本席产出）。本席未改 production/test、未 commit；仓内只新增本文件。
> 仓外探针/日志：`D:/all/项目/DSH工作区/work/w5-review32-visual-r141/` 与 `work/runs/w5rev32vis_*`；官方 R49 日志 `D:/all/项目/DSH工作区/runs/w5rev32vis_r49_*`（下文 `work/`、`runs/` 都相对 `D:/all/项目/DSH工作区/`）。
> 原版对照：`work/pvz_research/_src/PvZ-Portable/src`，重点 `PvzpLib/PvzpParticle.cpp:614-673,743-786,844-947,949-1026`。
> 已读：`FIDELITY_GATES.md` 全文；`USER_BUG_LEDGER_W1_W3.md` 标题与 §6 V0–V9；`WORLD5_SCOPE.md` §0–§2.5；`W5_M1_R49..R93.md` 各轮标题/结论（R88/R92/R93 全文）；前 31 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..31}_{VISUAL,MECH,DATA}_R141.md` 的标题/最终判定；`git show 5cdb7b3 -- src/Actors/ParticleEffects.cs`。
> 范围：只验 5-1/W5-M1 及近期改动；未重扫 1-1..4-10、未跑旧全量旧探针、未跑 5-2..5-10。

## 0. 结论（先给 lead）

**PASS（第三十二轮视觉 / 坐标 / 宽屏席，本轮已执行范围）— 0 个新 FAIL。**

| 本轮 fresh 检查（HEAD 2699bec） | 结果 | 证据（相对 `D:/all/项目/DSH工作区/`） |
| --- | --- | --- |
| 官方 `R49W5M1Probe` 800×600（含 solution build） | exit0；**144 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len1068 | `runs/w5rev32vis_r49_800/run.log:15,257,535,536,2241-2245,2413`；`runs/w5rev32vis_r49_800/build.log` 0 error（229 warnings） |
| 官方 `R49W5M1Probe` 1280×720 Wide（-NoBuild，同一次构建） | exit0；**144 / 0**；同 VALUES/DIGEST；visible=1066×600 window=(1280,720) | `runs/w5rev32vis_r49_1280/run.log:15,257,535,536,2243,2245,2413` |
| **新** 仓外 `W5Review32VisualProbe` 四窗 | 每窗 exit0；**各 137 pass / 0 fail**（其中 114 条是逐 tick P2，另 23 条含 8 条 capture） | `work/runs/w5rev32vis_p{800c,1024,1280,1920}/run.log:14,188,199,329,447,450,453,454` |
| `dotnet test` Core（fresh） | **1953 passed / 0 failed / 0 skipped** | `work/w5-review32-visual-r141/core.log` |
| CoordinateGate / LevelIdGate | PASS 202 files / PASS 183 files | `work/w5-review32-visual-r141/gate-coordinate.log`、`gate-levelid.log` |
| capability `--check` / validate-data | current；levels=50 crossIssues=0 | `work/w5-review32-visual-r141/capability-check.log:1`、`validate-data.log:11` |
| 1-1 `--selftest`（fresh） / save golden（fresh） | **239 / 0**；**30 / 0** | `work/w5-review32-visual-r141/selftest-1-1.log:1379`、`golden.log:32` |
| **新 FAIL** | **0** | §1–§4 |

## 1. 本轮新方法（gate §0.6）：整段逐 tick 视口像素 readback × 四窗尺度矩阵

上一轮 REVIEW31 首次做了「真实 `_projectileTrailLayer` hide/show 真实视口像素差分」，但是 seed 20261231、2 窗、只取 20 个 tick。本轮换的是：
- 把 20 个采样扩成**整个双阶段 fade 的每一 tick**：`n=0..113` 共 114 个 tick，每窗 114 条 P2 像素断言（四窗共 456 条）；
- 换 **新 seed 20261232**：两株 SNOW_PEA 首发不同步（row1 首发 step109、hit0=step167；row2 于 hit0+5 才首发，hit0+63 命中），之后两株还各以约 150 tick 间隔持续射击（hit0+86 第三发）——新相位/连续射击下的轨迹层不曾被本轮以前覆盖；
- **四窗**：800×600、**1024×768（1.28×）**、1280×720-Wide、**1920×1080-Wide（1.8×）**。1024/1920 是 R88–R93 新粒子内容首次以物理像素量测（R19 的 1024/1920 早于 R88，只测当时已有的金币 gap）；
- **逐轴** `sx`/`sy`（1280/1920 Wide 的 canvas→screen 本来略各向异性：`1.20075047/1.20000005`、`1.80112565/1.79999995`）；期望 bbox 的 X/Y 分别乘 `sx`/`sy`；
- **跨窗尺度不变量**：把实测物理像素质心/面积/质量按 `sx`,`sy` 归一化回 800×600 的舞台坐标后，四窗应给同一条 stage 轨迹（只作观测量；逐窗硬判据仍是「实测差异像素全部落在源公式预测 bbox 内」）。

### 1.1 真实路径与测量
- `res://src/Scenes/LevelScene.tscn`，`_levelId=5-1`、新 profile（Level41、seeds0..32+SHOVEL、无 FLOWER_POT）→ 真实 Intro→Chooser→Battle；`TryPlant` 在预置屋顶盆 **(0,1) 与 (0,2)** 各一颗 `SNOW_PEA`；`Bridge.Spawn` 在 row1/row2 的 x=300 各一只 `Z_01`，随后完全按 `rt.Step()` 自然更新。断言 `phase=Battle, BattleTick=1, pots=25`，`LevelScene.Position.X == WidescreenLayout.ContentOffset(visible).X`（800/1024=0；1280/1920=133）——root 偏移只在呈现根。
- 每次测量：`_projectileTrailLayer.Visible=false` → 等 2 帧 + 2 次 `FramePostDraw` → `GetViewport().GetTexture().GetImage()`；再 `Visible=true` 同法读回。两图逐像素 `|ΔR|+|ΔG|+|ΔB| / 255 > 0.008` 才计一个差异像素。每次抓帧前后 `rt.ProjectileTrails` 各 state 的 `Updates` 与 `BattleTick` 逐值不变（全样本 `stable=True`），`stateText` 快照证明抓帧本身不推进任何状态。
- 期望来自源 `PvzpParticle.cpp:1013-1022` 的旋转/缩放 quad：`hw=celW*ScaleX/2, hh=celH*ScaleY/2`，轴对齐半宽 `|cos|·hw+|sin|·hh`、半高 `|sin|·hw+|cos|·hh`；再 `x_screen=(item.X+rootX)*sx`、`y_screen=(item.Y+rootY)*sy`。`SnowFlakes.png` 实测 60×20、3×1 网格 → cel 20×20。预测用 production 的 `FillRenderItems` 项（各 state 全部存活 particle），不是复写作者 oracle。

### 1.2 四窗实测（同一 seed、同一 tick、同一事件序列）

| 窗口 | Wide | 逻辑 visible | rootX | sx | sy | `GetScreenTransform().Scale` | 结果 |
| --- | --- | --- | ---: | ---: | ---: | --- | --- |
| 800×600 | 否 | 800×600 | 0 | 1 | 1 | (1,1) | 137/0 |
| 1024×768 | 否 | 800×600 | 0 | 1.27999997 | 1.27999997 | (1.27999997,1.27999997) | 137/0 |
| 1280×720 | 是 | 1066×600 | 133 | 1.20075047 | 1.20000005 | 同 sx/sy | 137/0 |
| 1920×1080 | 是 | 1066×600 | 133 | 1.80112565 | 1.79999995 | 同 sx/sy | 137/0 |

- 四窗 `S2`（logs `:188`）：截图实际尺寸 == 启动窗口；`sx == window.X/visible.X`、`sy == window.Y/visible.Y`，且 `sx==GetScreenTransform().Scale.X`、`sy==...Y`；`scale-law` 行 `:189` 记下上表全部数字。`OBS window-state :14` 证实 `ds=Windows`、window == 启动分辨率、`visible` 与上表一致。
- 四窗 `P0` 开火前 hide/show 轨迹层：0 像素差异（`diff=EMPTY stable=True`）；`Z` 行四窗同：`layerZ=586 parentZ=5 effZ=591 == TopParticle`，`HighestBoardZ=590 < 591 < HUD=595`。
- 四窗事件/状态逐值相同（`OBS shot/arm/hit/shot-k/arm-k/removed-k`）：
  - row1 首发 step=109（id=1, pos=(104.93,265.700012)）；**hit0=step167**，`updates=58 cfa=1 live=4`，hit tick 不 Step（`updatesAtHit` 同值）；
  - row2 首发在 hit0+5（k=5, step=172, id=2, pos=(104.93,350.700012)）→ 第二 trail 在 **k=63** 才 arm（`updates=58 cfa=1 live=4`）；
  - **首条命中态在 k=50（hit0+50）移除；第二条在 k=113（arm+50）移除**，`C5` 四窗同：`hitStateRemovedK=50, secondArmK=63, secondRemovedK=113`；k=113 时仍剩 1 条 k=86（step253）发射的第三条 attached trail（`updates=[28] cfa=[0]`）——不是残留，是新发射；
  - 到 k=113 为止 `armed.Count==2`、`ProjectileTrailCrossFades==2`（`C3b`）；`C4`：`samples=114 lastK=113 secondArmK=63`。
- k=113 后把两颗 SNOW_PEA 的公开 `AttackCooldown` 设为 1000000（仅用于收尾，防止继续生成新 trail），再自然 `Step` 排空既有 trail：**drainSteps=81、tick=363、ProjectileTrails=0、ActiveProjectileTrailCount=0**（四窗同）；随后 `P9` hide/show：`diff=EMPTY stable=True`（无残留像素）。
- 逐 tick `P2`（每窗 114 条，四窗全 PASS）：`n=0..78` 共 79 个 tick 有非零差异像素且 bbox 全落在源 quad 期望内；**`n=79..89` 共 11 个 tick 为 EMPTY**，此时 `live=4 items=4 pos=0`——源 `snowpea_trail` 主 emitter 的 `particleScale` 轨在 `t=1` 为 0（t:0→0.3、0.1→0.4..1、0.7→0.4..1、1→0），源粒子到期后 R93 按源 hold 在 `Duration-1`（tv=1）→scale=0，与 REVIEW31 §1.4 观察一致，不是缺陷；`n=90..113` 共 24 个 tick 又有非零差异像素（来自 k=86 那次新发射的第三条 trail，按 `states=2/1` 预测包含全部存活 state）且全部 inside。**合 103 非零 + 11 空 = 114/窗**。

### 1.3 800×600 代表 tick（完整 114 行 sample 在 `work/runs/w5rev32vis_p800c/run.log:330-443`）

| n（hit0+n） | 状态 live / upd / cfa | 实测像素：count, bbox | 源 quad 期望 bbox（800） | 判定 |
| ---: | --- | --- | --- | --- |
| 0 | [4] / [58] / [1] | 338, (250,264)-(296,294) | (249.0,263.3)-(298.0,296.1) | inside / stable |
| 10 | [4,1] / [68,6] / [11,0] | 350, (115,269)-(307,363) | (114.4,266.0)-(310.9,365.7) | inside |
| 25 | [4,4] / [83,21] / [26,0] | 514, (134,359)-(175,382) | (132.9,358.1)-(176.9,384.6) | inside |
| 49 | [4,4] / [107,45] / [50,0] | 351, (222,358)-(259,381) | (221.1,356.2)-(261.1,382.2) | inside（首条 cfa=50 已不可见；像素来自第二条 attached trail） |
| 50 | [4] / [46] / [0] | 345, (223,358)-(262,381) | (222.9,356.8)-(264.3,381.8) | inside；首条已从 states 移除 |
| 63 | [4] / [58] / [1] | 486, (250,357)-(311,380) | (250.1,354.9)-(313.6,381.4) | inside；第二条命中 arm=1 |
| 78 | [4] / [73] / [16] | 10, (315,375)-(317,378) | (314.1,375.0)-(318.7,379.6) | inside（临近 scale→0） |
| 79 | [4] / [74] / [17] | EMPTY | items=4 pos=0 | 期望空 ⇒ 实测空 |
| 90 | [4,1] / [85,5] / [28,0] | 28, (118,274)-(123,279) | (117.8,273.9)-(124.3,280.4) | inside；第三条 trail 新粒子 |
| 100 | [4,3] / [95,15] / [38,0] | 182, (130,271)-(153,285) | (128.2,270.4)-(155.8,287.3) | inside |
| 112 | [4,4] / [107,27] / [50,0] | 518, (157,268)-(201,299) | (155.6,265.6)-(202.9,300.7) | inside（第二条 cfa=50 不可见；像素来自第三条） |
| 113 | [4] / [28] / [0] | 511, (158,269)-(203,299) | (156.5,266.6)-(204.9,301.5) | inside；第二条已从 states 移除 |

### 1.4 四窗尺度律（同样 tick，物理像素量随 sx·sy 变化而舞台坐标一致）

| n | 800×600 count / bbox | 1024×768 | 1280×720 Wide | 1920×1080 Wide | stage 质心（800 / 1024 / 1280 / 1920） |
| ---: | --- | --- | --- | --- | --- |
| 0 | 338 (250,264)-(296,294) | 546 (320,338)-(379,376) | 483 (459,316)-(515,353) | 1093 (690,475)-(773,530) | (282.21,277.43) / (283.00,277.04) / (282.48,277.34) / (282.76,277.50) |
| 25 | 514 (134,359)-(175,382) | 839 (172,459)-(225,490) | 739 (321,431)-(371,459) | 1662 (481,646)-(556,690) | (155.94,370.63) / (155.87,370.69) / (155.92,370.78) / (155.98,370.89) |
| 50 | 345 (223,358)-(262,381) | 559 (285,458)-(336,487) | 490 (428,430)-(475,457) | 1111 (641,645)-(713,686) | (243.33,369.42) / (243.82,369.38) / (243.74,369.32) / (244.01,369.48) |
| 63 | 486 (250,357)-(311,380) | 796 (321,457)-(398,487) | 689 (461,429)-(533,456) | 1564 (690,643)-(800,685) | (293.62,366.96) / (294.04,366.92) / (294.35,366.98) / (294.24,367.16) |
| 113 | 511 (158,269)-(203,299) | 850 (202,344)-(260,385) | 749 (349,323)-(404,361) | 1659 (524,484)-(607,541) | (179.25,282.18) / (179.50,282.44) / (179.43,282.37) / (179.66,282.55) |

- 物理像素计数按面积比放大：n=0 `338→546→483→1093`（1.28²≈1.638、1.20075·1.2≈1.441、1.8011·1.8≈3.242；实测 546/338=1.615、483/338=1.429、1093/338=3.234，阈值/抗锯齿下的正常近似）；n=25 `514→839→739→1662`；n=63 `486→796→689→1564`。
- 跨 103 个四窗均为非空的 tick：stage 质心最大跨窗 X 差 **2.24 px**（n=13，counts 322/533/479/1057）、Y 差 **1.02 px**；上表大样本均 ≤0.79 px / ≤0.46 px。stage `normArea` 相对均值的最大偏差 12.6%（n=78，仅 counts 10/13/12/30 的极小足迹；其余大多数 <3%），`stageMass` 最大偏差 23.9%（n=90，counts 28/44/38/86）——差异集中在 3×4 px 级别的小足迹，是阈值化/亚像素边缘抗锯齿量化所致；所有逐窗硬判据（bbox 完全被源公式预测包围、期望空⇔实测 EMPTY、stable）4×114 全过。
- 另存并**实看** `work/runs/w5rev32vis_p1920/w5rev32vis_p1920_fade_00_on.png`（1920×1080，2218086 B，SHA256 `3451f802…567732`）：5-1 屋顶、25 盆、两颗 SNOW_PEA、两只 Z_01、顶栏 6 张已选卡+铲子、右上 MENU、右下 Level 5-1 均在；其 `w5rev32vis_p1920_fade_00_diffmask.png`（SHA256 `54984481…2287aa`）只出现两行雪晶的像素足迹，无其它 UI/场景伪差。

## 2. 官方 R49 双窗 fresh 与源码复核

- 800×600（`runs/w5rev32vis_r49_800/run.log`）：`:15` visible=800x600 window=(800,600)；`:535` VALUES **pass=91 fail=0** `potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；`:257` DIGEST `battle=9C054AD5209480E2 len=1068`（`:536` 同号）；`:2413` **SUMMARY pass=144 fail=0**。`build.log` 已成功生成，229 warnings、0 errors、14.70 s。
- 1280×720-Wide（`runs/w5rev32vis_r49_1280/run.log`）：`:15` visible=1066x600 window=(1280,720)；`:535` VALUES 同号同值；`:257/:536` 同 digest；`:2413` **SUMMARY pass=144 fail=0**。
- 本轮双窗 R88/R92/R93 行（两窗逐值同，`:2241-2245`）：R88 puff `State.Center=(shotX+8,shotY+13)=(109.6,278.7)`、`Z=161`、SnowPea trail 命中 FadeOut 消失；**:2243 R92 HIT** `hitTick=136 preHitUpdates=136 updatesAtHit=136 crossFadeAgeAtHit=1 hitAlphaOk=True preVis=4 hitVis=4 hitAlphaMin=0.5085304 crossFades=1 goneTick=186 removedAfterHit=50 updatesAtGone=186`；**:2245 R93 SOURCE** `hitSnapCount=4 comparisons=192 sourceAgeAdvanced=True sourceMismatchTicks=0 maxAlphaDiff=0 scaleMismatchTicks=0 maxScaleDiff=0 posMismatchTicks=0 maxPosDiff=0 countMismatch=False`。
- 源码复核（R93 后 production 无改动）：`PvzpParticle.cpp:635-673` 只在 `mParticleAge >= mParticleDuration` 时 `LOOPS→age0` / `crossFadeDuration>0→age=duration-1`，否则删除；随后每 tick `tv=age/(duration-1)`、fields、`pos+=velocity`、spin/animation、`age++`。项目 `ParticleEffects.cs:617-663` 的 R93 删除了独立的冻结分支，落回同一 shared 主体；`FillRenderItems` `:897-908` 使用 R92 `targetTimeValue=(CrossFadeAge-1)/denom` 只混 alpha，`scale` 用源 track——shipped `snowpea_trail` / `puff_shroom_trail` 的 FadeOut emitter 仅有 alpha 轨（`particleScale.nodes=[]`、stretch 默认、无 spin/fields/位置轨），源 `GetRenderParams:916-945` 对未 authored 的通道 `CrossFadeLerp(fromSet,toSet=false)` 返回 from，所以与项目只混 alpha 等价；`t=1 → particleScale=0` 与 §1.2 的 n=79..89 EMPTY 一致。`TriggerCrossFade:982-986` arm `CrossFadeAge=1`（target age1），`LevelRuntime.Particles.cs` 的 R90 命中 tick skip 未变。
- 本轮只看 5-1 / 近期：`git diff --stat 5cdb7b3..HEAD -- src tests` 为空，故没有其它新 production 改动可审。

## 3. 探针自纠（非产品 FAIL，保留红日志）

1. **`work/runs/w5rev32vis_p800a/run.log`（初版，139 pass / 6 fail）**：沿用上一轮 seed 假设（hit0 时两条 trail 同时存在；n=49/50 必 EMPTY；hit0+70 两条皆移除；之后 P9 必零像素）。新 seed 实测：hit0=step167 时只有一条 trail（row1 首发 step109；row2 到 hit0+5 才首发）；n=49/50 时第二条仍 attached 且可见（items=4 pos=4），所以 P3 两红；k=70 时第二条还没走完（k=63 才 arm）；`C2` 在第一次 hit 前只见到 1 shot。6 个 FAIL 全为探针的旧 seed 相位假设，不是产品缺陷。
2. **`work/runs/w5rev32vis_p800b/run.log`（修正初版，279 pass / 4 fail）**：把 C2/C3 改成不依赖两条同时存在并把采样扩到 260 后，发现两株 SNOW_PEA 会持续射击（观测到 shot k=5,86,155,227；row1 又在 step253 开火）→ `ProjectileTrails.Count` 在 260 个采样内从未回到 0（C5/C3b/P9/C2 因「等所有 trail 消失」永不成立而红）。这不是产品缺陷：每条 trail 按自己的 hit+50 正常移除（实测 k=50、k=113），只是不断有新 trail。
3. **最终 `p800c / p1024 / p1280 / p1920`（各 137 pass / 0 fail）**：在第二条独立 arm 的 trail 于 k=113 被移除时停止主采样；随后把两颗 SNOW_PEA 的公开 `AttackCooldown` 设为 1000000（只做收尾，不再采样），再自然 drain 剩余的第三条（81 tick）→ `ProjectileTrails=0` → P9 空层零像素。
4. 上一轮 P1（hit 前两颗同时 attached 的帧）在本 seed **未触发**（hit 前只有一条 trail）；该场景被逐 tick P2 覆盖：例如 `p800c run.log:339` n=9 `states=2 live=[4,1] cfa=[10,0]`，第二条 attached trail 的 1 颗新粒子与第一条 fading 粒子同时被预测并实测 inside。无跳过项写成 PASS。

## 4. 诚实残余 / 未验证（不得算 PASS）

- 按 lead 新范围未重扫 1-1..4-10、未跑旧全量/旧探针（R105/R74/R60/R80/R175 等）、未跑 5-2..5-10/Boss。
- 未跑 HD=true、全屏、中文、2560×1440 或其它窗口、录屏、音频听感（runner `--mute`）。
- 1024×768 与 1920×1080 只覆盖真实 5-1 的 Intro→Chooser→Battle 后两颗 SNOW_PEA 的轨迹层逐 tick 像素/尺度路径（另加 25 盆/双窗 root offset 基础断言）；未在这两个新尺度上重跑 chooser/preview/award 的逐状态视觉链（1280 的官方 R49 覆盖这些旧链，本轮亦通过）。
- 像素来自 Godot `GetViewport().GetTexture().GetImage()` 的真实窗口渲染读回（非 OS 监视器截图）；阈值 0.008 是总 RGB 差（/255），微小量化差可能不计；判据是「源 quad 期望 bbox 包含实测 bbox」+「可见期望⇔diff>0」+「期望空⇔diff=0」，不是逐像素 alpha 数值拟合。
- 跨窗 stage 质心/面积/质量不变量只是观测量（见 §1.4 的 2.24 px / 12.6% / 23.9% 小足迹量化极值），不是硬门限；硬断言是每窗 114 条 P2 与 `stable=True`。
- 收尾的 `AttackCooldown=1000000` 只发生在全部 114 个测量样本之后，仅用于验证空层 P9；未改 production。

## 5. 复现命令与证据索引

```powershell
# 官方 R49 双窗（800 含 solution build；1280 -NoBuild 同一构建）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev32vis_r49_800  -Locale en -Resolution 800x600  -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev32vis_r49_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800 -NoBuild
# 新探针四窗（scratch 先 dotnet build PVZGodotZP.csproj -c Debug，随后 -NoBuild）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review32-visual-r141\run-scratch.ps1 -Tag w5rev32vis_p800c -Locale en -Resolution 800x600  -Scene res://src/Dev/W5Review32VisualProbe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File ...\run-scratch.ps1 -Tag w5rev32vis_p1024 -Locale en -Resolution 1024x768  -Scene res://src/Dev/W5Review32VisualProbe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File ...\run-scratch.ps1 -Tag w5rev32vis_p1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review32VisualProbe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File ...\run-scratch.ps1 -Tag w5rev32vis_p1920 -Locale en -Resolution 1920x1080 -Wide -Scene res://src/Dev/W5Review32VisualProbe.tscn -TimeoutSec 900 -NoBuild
# fresh 门禁（仓外脚本；隔离 APPDATA/LOCALAPPDATA/TEMP）
cd D:\all\项目\PVZGodotZP; dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --nologo --no-build
pwsh tools\fidelity\CoordinateGate.ps1; pwsh tools\fidelity\LevelIdGate.ps1
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review32-visual-r141\run-extra-gates.ps1   # capability --check, --validate-data, 1-1 --selftest
# golden: $env:GODOT_BIN / PVZ_EN_DIR / PVZ_CN_DIR 后 pwsh tools\save_golden\run-save-golden.ps1
```

| 证据 | 路径 / SHA256（相对 `D:/all/项目/DSH工作区/`） |
| --- | --- |
| 官方 R49 800 log | `runs/w5rev32vis_r49_800/run.log`，429030 B，SHA256 `F29E8D646F7D4F2EB017F318A387D52ED296212738CCC43CF065A7000EEC5EA8`；`:15,257,535,536,2241-2245,2413` |
| 官方 R49 1280 Wide log | `runs/w5rev32vis_r49_1280/run.log`，429044 B，SHA256 `17BE8D31B0E532BCE0A431FF02715F0E5B8AC7F8A5EA137D5256C4E74254A968` |
| 官方 build | `runs/w5rev32vis_r49_800/build.log`，SHA256 `F0CDBE191C744D16F10A84F1D6921FC60B6A19A716882645B6C6029C8B9C0178`（229 warnings / 0 errors；14.70 s） |
| 新探针 800 log | `work/runs/w5rev32vis_p800c/run.log`，117946 B，530 行，SHA256 `1AEBB0E8F9A6C0A090242224E531061D3887C5E59FC79702D4D5388B2C603427`；`:14,188,189,199,329,447,450,453,454` |
| 新探针 1024 log | `work/runs/w5rev32vis_p1024/run.log`，118158 B，SHA256 `09768855F0958FDDDC22861E3609B9066CCA7A40738EF96E57F5D3BA83252114` |
| 新探针 1280 Wide log | `work/runs/w5rev32vis_p1280/run.log`，118162 B，SHA256 `8641F7F2BD12B8479289F9CE631FD2220517BD29D159196F81D553F5C4A85477` |
| 新探针 1920 Wide log | `work/runs/w5rev32vis_p1920/run.log`，118675 B，SHA256 `F001F27AA46AC233902CBE2F1D1D32B496825CCFBDEC991FF8B975F67FB0FD40` |
| 探针源码 / 场景 / runner（仓外） | `work/w5-review32-visual-r141/scratchproj/src/Dev/W5Review32VisualProbe.cs`（36279 B，SHA256 `B6D88704B9CD16CEED5F139B81835DC4F54DDCE5942ACEB0B533428801375427`）、同名 `.tscn`（`12C6E66F…63B2A3D8`）、`run-scratch.ps1`（`7EC238CE…6A20657`）；scratch 非 bin/obj 的 `src` 与主仓 HEAD 逐文件一致，仅多两个前轮探针文件和本轮新探针 |
| 新探针截图（实看） | `work/runs/w5rev32vis_p1920/w5rev32vis_p1920_fade_00_on.png`（2218086 B，SHA256 `3451F802B6EF844D6182D1CEF8FF6BA6F32A4CA8A5D8E8A57F64E20439567732`）、`..._fade_00_diffmask.png`（`54984481A4EB61EAB1C8FD04C700CA17BEEF0A0F55E267A07A8E3D4A9C2287AA`） |
| 探针自纠红日志 | `work/runs/w5rev32vis_p800a/run.log`（139/6）、`work/runs/w5rev32vis_p800b/run.log`（279/4），均非产品 FAIL（§3） |
| Core / gates / selftest / golden | `work/w5-review32-visual-r141/core.log`（`A0E46F6D…B89060`；1953/0）；`gate-coordinate.log`（`B1638EA0…CF72D5E5`；202 files PASS）；`gate-levelid.log`（`75864C82…A1A7`；183 files PASS）；`capability-check.log`（`C38B88BC…DF7DB`；current）；`validate-data.log`（`698A52EC…0131`；`:11` levels=50 crossIssues=0）；`selftest-1-1.log`（`68A8CBA4…AC0C0A`；`:1379` passes=239 failures=0）；`golden.log`（`CBE20525…972D26`；`:32` pass=30 fail=0） |
| 原版关键行 | `PvzpLib/PvzpParticle.cpp:635-673`（UpdateParticle 源 aging/hold）、`:743-772`（CrossFadeParticle）、`:844-947`（CrossFadeLerp + GetRenderParams）、`:949-1026`（RenderParticle quad 1013-1022） |

**最终判定（第三十二轮视觉 / 坐标 / 宽屏席，审定 HEAD `2699bec`）：PASS（本轮已执行范围）— 0 个新 FAIL。** 依据：官方 R49 双窗各 144/0（VALUES 91/0，digest `9C054AD5209480E2` len1068；R88/R92/R93 同值）；仓外新探针**四窗各 137/0**（seed 20261232；真实 5-1 两颗 SNOW_PEA；production 轨迹层 hide/show 真实视口像素差分的**整段逐 tick** 114 样本，四窗共 456 条 P2；1024×768=1.28× 与 1920×1080=1.8× 首测该新粒子内容；逐轴 sx/sy 把源 quad 期望映射到屏幕、全部 inside；两条独立命中态分别恰在 hit+50 移除、第三条为新发射、drain 后空层零像素；stage 归一质心跨窗最大 2.24 px 来自极小足迹量化）；Core 1953/0；CoordinateGate 202 / LevelIdGate 183 PASS；capability current；validate-data crossIssues=0；1-1 selftest 239/0；golden 30/0。未跑项如实见 §4，不计 PASS。
