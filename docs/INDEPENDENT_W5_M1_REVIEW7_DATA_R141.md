# W5-M1 第七轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：fresh `w5-review7-data`（只读独立验证；未参与 R49–R62 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review7`。
> 项目：`D:\all\项目\PVZGodotZP`；`HEAD=674c92b8a79c5b663362eaf13d73cc1cd4ae963a`（674c92b，R62「chilled Bungee anim / freeze only AtBottom」）。开工 `git status --porcelain` 为 0 行；本席未改 production/test、未 commit；本席仓库内唯一新增为本报告（同期他席新增 REVIEW7_VISUAL/MECH 报告，非本席产物）。
> 原版证据：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。本轮独立 scratch、探针、日志、截图均在仓库外 `D:\all\项目\DSH工作区\work\w5-review7-data` 与 `runs\w5rev7data_*`。
> 环境：Windows 真窗（非 headless），`--mute`，隔离 APPDATA/profile，seed=20261213，en，800×600 与 1280×720 `-Wide`，无 HD。

## 0. 结论（给 lead）

**PASS（数据 / 交互 / 预览席位）：本轮 0 个新 FAIL，无需为数据 / 交互 / 预览项返修。**

R62 的两项主改动均被本席独立双窗复现：① chilled Bungee 的 100 Hz 动画时钟改为随 `ChilledTicks>0` 半速，并使 Grabbing 以真实 `mAnimTime` 满圈（不是固定 63 tick）退出；② `CanBeFrozen` 只在 `AtBottom` 为 true。**本席换了新角度**：不是只看作者直接 `ApplyChill` 的断言，而是用真实 `ICE_SHROOM` 数据构造生产 `IceBlastComponent` 对活 `Z_21` 逐个相位调用真实 `HitIceTrap`，并验证「Diving 中先冷再落地」「Grabbing 已入场后才被冰」「3 tick 冷中途解冻」三类边界（详见第 2 节）。上述独立探针双窗均 **57 pass / 0 fail**；5-1 data/cap/reward、route 与旧回归保持绿。

| 项目 | 本轮实测 | 判定 |
| --- | --- | --- |
| 作者 `R49W5M1Probe` 800×600（含 build） | exit0，**90 pass / 0 fail**；VALUES pass=79 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True；digest `9C054AD5209480E2` len=1068 | PASS |
| 同上 1280×720 `-Wide` `-NoBuild` | exit0，**90 pass / 0 fail**；同 VALUES 字段（只 tag/wide/像素数变）、同 digest | PASS |
| 本席仓库外独立探针 `W5Review7DataProbe` 800×600 | exit0，**57 pass / 0 fail**（tag `w5rev7data_p800b`） | PASS |
| 同独立探针 1280×720 `-Wide` | exit0，**57 pass / 0 fail**（tag `w5rev7data_p1280`）；65 行 W5R7 输出去掉 tag/wide 后仅 4 组 bbox 坐标因窗口缩放不同，其余逐字同值 | PASS |
| Core 全量 `dotnet test … --no-build` | **1927 passed / 0 failed**（含 R62 新 Core 测试） | PASS |
| Godot headless `--validate-data` | exit0；`LEVELS OK levels=50 … crossIssues=0` | PASS |
| 1-1 `LevelScene` `--selftest --mute` | **passes=239 failures=0** | PASS |
| `tools\save_golden\run-save-golden.ps1` | **GOLDEN SAVE SUMMARY pass=30 fail=0** | PASS |
| CoordinateGate / LevelIdGate | **PASS 202 files / PASS 183 files** | PASS |
| CapabilityReport `--check` | exit0，capability report is current | PASS |
| 旧回归 fresh（800×600） | R175 37/0、PreviewRng45 80/0、R129 405/0、R119 zh-CN 61/0、R159 61/0、R131 103/0、R134 101/0、R139 160/0、R92 19/19；R120 zh-CN 50/0 | PASS |
| R120 en 首次 / R123 | R120 en 49/1（已知 locale 前置）；R123 11/3（已知旧 Intro 前置），均非 W5-M1/R62 新回归（见第 4 节） | 观察 |

## 1. 本轮 fresh 基线（全部本会话自己跑，不是转述 R62）

- 作者探针（lead runner，隔离 AppData）：800×600（含 build）`runs\w5rev7data_800\run.log` 882 行、**90 PASS / 0 FAIL**，摘要第 680 行 `R49 SUMMARY tag=w5rev7data_800 pass=90 fail=0`，VALUES 第 496 行、DIGEST 第 497 行；1280×720 `-Wide -NoBuild` 同文件 `runs\w5rev7data_1280\run.log` 同 90/0、同 digest。build `runs\w5rev7data_800\build.log` exit0，0 warnings / 0 errors。
- 上述日志第 295–296 行含 R62 的 chilled 断言，第 293 行含 R60 的 blend 回归断言，均 PASS；800/1280 逐字同值（仅 tag/wide 与 pixel 数不同）。
- 独立探针只住在仓库外 `work\w5-review7-data\scratchproj`：从上一轮 scratch 复制后把 `src` 同步到 HEAD 674c92b（scratch `src` 与主仓 `src` 逐文件比对一致；另保留旧 `W5Review6DataProbe`），新增 `src\Dev\W5Review7DataProbe.cs/.tscn`；构建 `work\w5-review7-data\scratch-build.log` exit0（0 errors）。runner 为 `work\w5-review7-data\run-scratch.ps1`（与 lead runner 同参数/隔离，project 指向 scratch）。探针 800×600 tag `w5rev7data_p800b`、1280×720 `-Wide` tag `w5rev7data_p1280`；两日志各 377 行、**57 PASS / 0 FAIL**，SUMMARY 在第 322 行。
- 本轮 57 项 = 保留并 fresh 复跑的 R58/R60 层序、row0 预览/战斗像素、blend 等 48 项 + 1 条 R62 preview cursor + 8 条 R62 独立 chilled/CanBeFrozen 项。新探针不是只读数：全部走真实 `LevelScene` 5-1、真实 `LevelRuntime.Step()`、真实 `ActorSceneBridge` actor 和真实 `Body` 动画 cursor。

## 2. R62 两项改动的独立复验（原版 → 代码 → 双窗实测）

### 2.1 原版锚点与代码对应

- PvZ `Lawn\Zombie.cpp:6640-6646` `ApplyAnimRate`：`IsMovingAtChilledSpeed()`（`mChilledCounter>0`）时 `mAnimRate = theAnimRate * 0.5`；`PlayZombieReanim`（`:2898-2910`）设置 `mOriginalAnimRate` 后 `UpdateAnimSpeed()`；Bungee 走 `ZombieNotWalking` 分支，`mOriginalAnimRate` 为 clip 的 24 / 36 fps。
- PvZ `Zombie.cpp:1365-1372` Grabbing：`if (aBodyReanim->mLoopCount > 0)` 才 `BungeeLiftTarget`→`RISING`（warm entry .016 后第 63 tick；chilled entry .008 后第 125 tick）。`Zombie::Update`（`:4311-4400`）先 `UpdateZombieBungee`、之后 `Animate()`，所以退出检查看的是上一 tick 已累计的 `mAnimTime`；`:4626-4630` 在 `UpdatePlaying` 中先减 `mChilledCounter`（到 0 时 `UpdateAnimSpeed` 还原暖速）再跑 Bungee update / Animate。
- 项目 R62 对应：`src\Actors\ActorInstance.cs:114-130`（`BungeeAnimProgress` + `BungeeAnimElapsed=0` 清 progress）；`src\Actors\BungeeComponent.cs:38-46,225-280`（每 100Hz 按 `AnimWeight = ChilledTicks>0 ? 0.5 : 1.0` 的 Drop/Raise/Idle/Grab step，Grabbing 用 `progress >= 1-1e-9` 退出）；`src\Presentation\Actors\PlantZombieActors.cs:2758-2800`（normalized/rate 改读 progress 并乘同权重）；`src\Actors\NightPlantComponents.cs:260-274`（`CanBeFrozen` 末尾 Bungee AtBottom clause）；`src\Actors\ActorSimulation.cs:302-325`（`ChilledTicks--` 先于 component Tick，`AnimWeight` 读到的正是本 tick 剩余 chill 状态，和原版先减 chill→UpdateAnimSpeed→Animate 一致）。
- 本席逐 tick 核对三轮边界（warm 63、纯 chilled 125、warm entry 后只冷 3 tick 的 64）均符合上述源顺序，见第 2.3 节；不是只复述作者推算。

### 2.2 `CanBeFrozen` 与真实 `IceBlastComponent.HitIceTrap`（新角度）

独立探针先从 `ActorCatalog.LoadEmbedded()` 取真实 `ICE_SHROOM` 定义并建生产 `IceBlastComponent`（`iceBlast` 组件存在，log `306`），然后对真实 `Z_21` 调真实 `HitIceTrap`（不是只调用规则函数）。双窗逐字段同值：

- 7 个真实 `BungeePhase` 的规则表（log `308`）：`4 Diving True/False; 5 DivingScreaming True/False; 6 AtBottom True/True; 7 Grabbing True/False; 8 Rising True/False; 9 HitOuchy True/False; 10 Cutscene True/False`（前为 `CanBeChilled` / 后为 `CanBeFrozen`）。即 **只有 AtBottom 可冻，所有相位可 chill**；对应 PvZ `Zombie.cpp:8065-8086`。
- **真实 `HitIceTrap` on Diving**（log `309`）：`chilled0=0→2000, ice=0, hp=450/450`。说明 `ApplyChill(true)` 生效（2000）、随后 `if(!CanBeFrozen) return` 让 20 点伤害与 `IceTrapTicks` 都不发生；对应 `Zombie.cpp:8392-8429` 的顺序。
- **真实 `HitIceTrap` on AtBottom**（log `311`）：`chilled=2000, ice=496`（在 400..599 fresh/cold=false 区间内）、`hp=430/450`（恰好 −20），`phase=6`；证明 AtBottom 仍可冻。
- **真实冻结后时钟停住**（log `312`）：AtBottom hit 后 `rt.Step()` 一次：`progress=0 不变, elapsed=0 不变, StateTimer=10000 不变, ice 496→495`；即 `BungeeAnimProgress` 不因冰冻推进（源 immobilized 时 `ApplyAnimRate(0)`）。
- **真实 `HitIceTrap` on 已入场 warm Grabbing**（log `314`）：入场 tick 后 `progress=.016`；HitIceTrap 后 `chilled=2000, ice=0, hp=450/450`（不伤害）；之后 4 tick 的 progress / Body normalized 均 `.024,.032,.040,.048`；到 `Rising` 共 **124 step**（入场 .016 → (2+k)×.008；不是 warm 63，也不是从 chilled 入场 .008 的 125），随后 `ChilledTicks=1876`（2000−124）、`ice=0`、Rising norm `.0138`、Body `Speed=1.5`（chill 下 36→18）。这同时验证「Grabbing 中途才被冰」不会错误套 63 或 125，并证明真实 `HitIceTrap` 门控接通。
- 结论：R62 的新 `CanBeFrozen` clause 不只是 rule 函数返回值；通过真实 Ice-shroom 组件路径，Diving/Grabbing 只 slow 不 freeze / 不伤 20，AtBottom 真实冻 496 tick + 20 伤，符合原版。

### 2.3 chilled 动画 / 时长边界（新角度）

- **Diving 期间先 cold、自然 altitude 8→0 落地 AtBottom**（log `316`）：`ApplyChill(1000,.4)` 后每 tick 的 Body normalized：落地 tick `.506`（`.5 + chilled IdleStep .006`，不是 warm .512），随后 `.512/.518/.524/.530`；`Speed=1.0`，`StateTimer=296`，`ChilledTicks=995`，`elapsed=4`。验证 R62 在「落地与 chill 同 tick」正确处理 `AnimWeight`，而作者探针是 warm 落地后才 ApplyChill。
- **Grabbing 入场 warm .016 后 `ApplyChill(3,.4)`，解冻中途**（log `321`）：tick progress / `ChilledTicks` 依次 `.024/2, .032/1, .048/0, .064/0`——第 3 tick 先减到 0，`AnimWeight` 立刻回满速（与 PvZ `UpdatePlaying` 先减 counter→UpdateAnimSpeed 再 Animate 一致）；继续到 `Rising` 共 **64 step**（不是 63），`ChilledTicks=0`，Rising warm norm `.0277`、Body `Speed=3.0`。源推演：3 chill 只多 1 tick，不是多 3 tick；实测正好 64，排除「减 counter 晚一 tick」/「冻结残留 rate」类 off-by-one。
- 作者 fresh R49 探针还提供（本席已读并复跑，不是转述）：`run.log:295` — AtBottom chill 8 tick 后 norms `.518/.524/.530/.536/.542/.548/.554/.560`、delta≈.006、Speed1.0、blend counters 4→3..0、timer300→292；`:296` — chilled entry .008 + 4 tick .016/.024/.032/.040、entry blend19、exit 125、Rising .0138 Speed1.5。两窗同值。本席 `2.2` 的真实 HitIceTrap 路径与其互补。
- **Preview 回归**（R62 改了 Cutscene 的 normalized 来源）：独立探针 log `172`：`phase=10, elapsed=651, progress=17.36, loopNorm=0.36, formula(elapsed*24*.01/9 mod1)=0.36, bodyNorm=0.36, clip=anim_drop`；证明 intro street 预览 Bungee 的 `BungeeAnimProgress` 漂移与 `anim_drop` 9 帧 cursor 一致，R62 没有破坏预览动画时钟。

### 2.4 R60/R58 旧层序/blend 回归（本席独立复跑）

独立 57 项中保留的原 48 项双窗全 PASS，关键值（log `86, 297-305` 及随后行）：`Stage=-20 < PoolCaustic=-19 < LowestBoardZ=-9`、root 层无低于 Stage 的 CanvasItem；preview/Bungee 影与 row0 初始 Bungee 像素 A/B 仍 >0（800 hideActorDiff=7462 / 1280 12069）；R60 blend：AtBottom entry 4/norm .512、idle 4→3→2→0、Grabbing entry 19/norm .016、frozen [3,2,1,0,0] elapsed0、thaw 后 elapsed1 counter0。R62 没有回退 R60 的 row0 可见性或 blend。

## 3. 5-1 数据 / 能力 / 奖励 / 路由（fresh，本席范围）

1. **50 关 JSON 独立 parse**（`work\w5-review7-data\level-parse.txt`）：`schema 2×8 / 3×42；cap true×41 / false×1 / missing×8`（与上轮同）。**5-1**：`schema=3 index=41 area=5 cap=True terrain=roof rows=5 playable=0..4 mode=chooser pool=33 req=6 allowed=[ZOMBIE,CONEHEAD_ZOMBIE,BUNGEE_ZOMBIE] next=5-2 reward=[FLOWER_POT] waves=10 flag=9 first=1800 replay=1800 music=grazetheroof`；池含 `CABBAGE_PULT`、不含 `FLOWER_POT`；intro duration 8380、street types [Z_01,Z_02,Z_21]、house PLAYERS_ROOF、background5.jpg offsetX -220、seedBankSlots 6、lawn mowerEntryTicks 550、readySetPlant duration1830；wave5 / wave9 强制 BUNGEE（w9 forced 还含 ZOMBIE×4+FLAG）。**5-10 cap=False 仍未迁**。
2. **数据未漂移**：`git diff --name-only HEAD~1..HEAD -- src/Data` 为空（R62 未动数据）；`5-1.json SHA256=3E1D9977…C048D8`（与上轮同；完整值见第 0 节与 `work\w5-review7-data\level-parse.txt`），`actors.json SHA256=1827533A…E87DC` 同上轮。
3. **路由/能力**：独立探针 `W5R7 PASS route inventory 41 / only 5-1 in area5`（log `14`）与 `5-1 cap/data/reward`（`15`）；CapabilityReport current；不把 5-2..5-9 计通过/不计为 FAIL。
4. **真窗数据/奖励**（fresh 作者双窗，见第 0 节）：Chooser pool=33 required=6 → Battle potCount=25 → grazetheroof → Won → `awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；battle digest `9C054AD5209480E2` len1068 双窗一致。`releasedDrops=1` 是该探针结束时的实际计数值（与作者 R62 文本及上轮一致，不据此判失败）。

## 4. 旧回归 fresh 结果与已知非本轮观察

- **全绿**（800×600，tag `w5rev7data_*`，日志 `D:\all\项目\DSH工作区\runs\<tag>\run.log`）：`R175EndToEndProbe` **37/0**；`PreviewRngR45Probe` **checks=80 failures=0**（5 seed，real previews 95/92/96/94/93）；`R129PoolPreviewProbe` **405/0**；`R119PreviewHintProbe` zh-CN **61/0**；`R159World4Level410Probe` **61/0**；`R131HitFxLayerProbe` **103/0**；`R134ProjectileRowLayerProbe` **101/0**；`R139HealthOverlayProbe` **160/0**；`R92GraveCoinProbe` **19/19**；`R120ProgressZProbe` zh-CN **50/0**。
- **R120 en**：49/1，唯一 fail 为上轮同款 `locale=zh-Hans isChinese=False`（运行器 locale 前置不匹配），换 `-Locale zh-CN` 后 **50/0**（tag `w5rev7data_r120zh`）；非 W5/R62 回归。
- **R123PoolSeamProbe**：11/3（tag `w5rev7data_r123`）；失败为 `3-1 battle reached detail=phase=Intro counter=120000` 及其连锁（150 caustic triangles / top seam），与 R60 已报旧探针前置相同；其中 `R60 PoolCausticLayer…Stage=-20/-19 lowestBoard=-9` 断言本身 PASS。不归因 R62，不计新 FAIL。
- 本轮未跑所有历史 R-probe；只跑上轮数据席 10 条 + R120 zh + R123 观察。未把其它未跑探针说成 PASS。

## 5. 诚实边界 / 未做

- 本席只判数据 / 交互 / 预览，不代替机制/视觉席对全 W1–W4 动画帧、音频听感、HD/中文全窗口、所有角色状态的签字；本轮 en / 无 HD / 非全屏。
- 未对 5-2..5-10（5-5 Bungee Blitz / 5-10 Boss 等）作通过宣称；5-10 仍 cap=false。未单独起真实 Snow Pea 实弹/ICE_SHROOM 部署整链；本席用真实 `ICE_SHROOM` 数据组件直接 `HitIceTrap` 与真实 `ActorSimulation.ApplyChill` 覆盖 chilled/CanBeFrozen 主链（作者探针另有真实战斗 Cabbage 与 5-1 奖励）。
- 本席未改 production/test；本席仓库内唯一新增是本文档。同期他席的 REVIEW7_VISUAL/MECH 报告不属于本席产出，不引用其结论作为本席 PASS 依据。

## 6. 证据索引（除本报告外均在 `D:\all\项目\DSH工作区`）

- 本报告（仓库内唯一新增）：`docs\INDEPENDENT_W5_M1_REVIEW7_DATA_R141.md`。
- 作者探针 fresh：`runs\w5rev7data_800\{run.log,build.log}`（90/0）、`runs\w5rev7data_1280\run.log`（90/0）。
- 独立探针：`work\w5-review7-data\scratchproj\src\Dev\W5Review7DataProbe.cs/.tscn`（仓库外）；`work\w5-review7-data\run-scratch.ps1`；**`work\w5-review7-data\runs\w5rev7data_p800b\run.log`（57/0，377 行）**、**`…\p1280\run.log`（57/0）**。
- 基线：`work\w5-review7-data\{core.log,validate-data.log,selftest-1-1.log,save-golden.log,coordinate-gate.log,levelid-gate.log,capability-check.log,level-parse.txt,scratch-build.log,baseline-summary.txt}`；全量脚本 `run-all-baseline.ps1`。
- 独立 R62 关键行：800/1280 `run.log` 第 306–321 行（真实 `HitIceTrap` 7 相位/ Diving/AtBottom/hold/Grabbing/预冷落地/中途解冻）与第 172 行（preview cursor）；第 322 行 SUMMARY。
- 旧回归：`work\w5-review7-data\regressions.out`、`regressions-summary.txt`；`runs\w5rev7data_{r175_800,previewrng45,r129pool,r119hint,r159_410,r92,r131,r134,r139,r120,r120zh,r123}\run.log`。
- HEAD 源码行：`src\Actors\BungeeComponent.cs:38-46,225-280`；`src\Actors\ActorInstance.cs:114-130`；`src\Presentation\Actors\PlantZombieActors.cs:2758-2800`；`src\Actors\NightPlantComponents.cs:260-274,408-430`；`src\Actors\ActorSimulation.cs:302-325`。原版：`PvZ\Lawn\Zombie.cpp:1231-1236,1365-1372,4311-4400,4626-4630,6640-6646,8065-8086,8392-8429`。