# W5-M1 第九轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：fresh `w5-review9-data`（第九轮独立只读验证；未参与 R49–R66 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review9`。
> 项目：`D:\all\项目\PVZGodotZP`；HEAD=`f466c9b3ef4f7b692d592cb88349d6e86a70ffa6`（f466c9b，R66 REANIM_LOOP wrap）。开工 `git status --short` 为空；写本报告前仓库内仅有同期他席未跟踪的 `docs/INDEPENDENT_W5_M1_REVIEW9_MECH_R141.md`（非本席产物）。本席未改 production/test、未 commit；只在仓库内新增本报告。
> 原版证据：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。证据日志/AppData 均在 `D:\all\项目\DSH工作区`，不进入被审仓库。
> 环境：Windows 真实窗口（非 headless）、`--mute`、隔离 APPDATA/profile、seed=20261213、en；800×600 与 1280×720 `-Wide`（可见 1066×600），无 HD。

## 0. 结论（给 lead）

**PASS（仅数据 / 交互 / 预览席位；在已执行范围内 0 个新 FAIL）。** R66 的 REANIM_LOOP wrap 与 ONCE_AND_HOLD clamp 已用 fresh 双窗作者探针实跑和原版/实现逐行核对确认；5-1 数据、能力边界、奖励链与已完成的旧回归保持通过。本轮**没有把未完成的检查冒名为通过**（见 §5）。

| 项目 | 本轮 fresh 实测 | 判定 |
| --- | --- | --- |
| 作者 `R49W5M1Probe` 800×600（`-NoBuild`） | exit0，**92 pass / 0 fail**；VALUES pass81 fail0；digest `9C054AD5209480E2` len1068 | PASS |
| 作者 `R49W5M1Probe` 1280×720 `-Wide -NoBuild` | exit0，**92 pass / 0 fail**；同 VALUES 字段、同 digest；可见 1066×600 / 窗口 1280×720 | PASS |
| R66 loop wrap（双窗实测） | warm t124 `p=1.7881393E-06`、实际/期望 frame 0；chilled-from-landing t248 `p=0.99999756`、实际/期望 frame 18；299×2 tick 逐 tick 等于 float32 source model | PASS |
| 5-1 数据 / cap / reward | 池33（含 CABBAGE_PULT、不含 FLOWER_POT）、required6、25 盆、奖励 FLOWER_POT→Level42 / hasFlowerPot=True；第二关仍 pending（未宣称通过） | PASS（本席范围） |
| 基线 | build exit0（0 errors/0 warnings）；Core **1929/0**；validate levels50/crossIssues0；双方门禁 PASS；capability current；1-1 selftest **239/0**；golden **30/0** | PASS |
| 旧回归（本轮在叫停前完成） | R175 **37/0**；PreviewRngR45 **80/0**；R129PoolPreview **405/0**；R119PreviewHint（zh-CN）**61/0**；R159World4Level410 **61/0**；R131HitFxLayer **103/0**；R134ProjectileRowLayer **101/0** | PASS（已完成项） |

## 1. 本轮 fresh 基线（本会话自己跑）

| 检查 | 实测 | 证据（`D:\all\项目\DSH工作区\work\w5-review9-data\`） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` | exit0，0 warnings / 0 errors | `build.log` |
| `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo` | exit0，**1929 passed / 0 failed** | `core.log` |
| Godot headless `--validate-data`（隔离 APPDATA） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=9 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `validate-data.log` |
| `CoordinateGate.ps1` / `LevelIdGate.ps1` | PASS 202 files / PASS 183 files | `coordinate-gate.log`、`levelid-gate.log` |
| `CapabilityReport --check --no-build` | exit0，`capability report is current` | `capability-check.log` |
| `LevelScene.tscn --level=1-1 --selftest --mute`（隔离） | exit0，**passes=239 failures=0** | `selftest-1-1.log` |
| `tools\save_golden\run-save-golden.ps1`（隔离） | exit0，**GOLDEN SAVE SUMMARY pass=30 fail=0** | `save-golden.log` |

## 2. R66 REANIM_LOOP wrap 与 ONCE_AND_HOLD clamp 复验

### 2.1 原版语义

- PvZ `PvzpLib/Reanimator.h:55`：`SECONDS_PER_UPDATE = 0.01f`（double 值），`:195` 附近 `mAnimTime` 为 float。
- PvZ `PvzpLib/Reanimator.cpp:427-469`：每 update 先 `mAnimTime += SECONDS_PER_UPDATE * mAnimRate / mFrameCount`；`mAnimRate>0` 时 REANIM_LOOP / LOOP_FULL_LAST_FRAME 做 `while (mAnimTime >= 1.0f) { mLoopCount++; mAnimTime -= 1.0f; }`；PLAY_ONCE_AND_HOLD 达 >=1 则 `mLoopCount=1; mAnimTime=1.0f`（clamp，不 wrap）。
- PvZ `Zombie.cpp:1334-1337`：无 cargo 落地 AtBottom 用 `anim_idle` REANIM_LOOP blend5 rate24，`mAnimTime=.5`；Grabbing 是 ONCE_AND_HOLD（源 `1234-1238`）。

### 2.2 当前实现逐项对应（HEAD f466c9b）

- `src\Actors\BungeeComponent.cs:55-70`：`SecondsPerUpdate` 是 float `.01f`；`AdvanceAnim=(float)((double)progress+(double)SecondsPerUpdate*AnimRate/frames)`；`AdvanceLoopAnim` 在 float 加法后 `while (p >= 1.0f) p -= 1.0f`；`AdvanceOnceAnim` 在 `>=1` 时 clamp `1.0f`，不 wrap。
- 调用面：`BungeeComponent.cs:230` Cutscene drop、`:255-257` Diving（有 cargo 时 ONCE raise；无 cargo 时 LOOP drop）、`:263` AtBottom 入场 idle、`:268` cargo 释放后 Rising raise、`:274-279` AtBottom→Grabbing 与 idle、`:281-293` Grabbing/Rising、`:296-308` Rising/HitOuchy/Cutscene。LOOP 与 ONCE 的分类与源 clip 类型一致；Grabbing 仍由 `progress >= 1.0f`（严格）退出。
- `src\Presentation\Actors\PlantZombieActors.cs:2764-2798`：Bungee visual 直接使用已约简的 `State.BungeeAnimProgress`（Diving 无 cargo / AtBottom / Cutscene 为 loop，其余按源 ONCE clamp/`HitOuchy=1`），不再在呈现端 `progress-floor(progress)`；不会再出现无界累加的舍入路径。
- 未发现 R66 新引入的额外 clamp/wrap 顺序偏差：R66 仅改 `BungeeComponent.cs`、`PlantZombieActors.cs` 及对应 Core/probe/docs；未改数据表、路由、奖励或输入/预览代码。

### 2.3 双窗 fresh 实测（author probe；非本席自写探针，见 §5 边界）

- 800 日志 `D:\all\项目\DSH工作区\runs\w5rev9data_r49_800\run.log:309` 原文：`R49 PASS R66 REANIM_LOOP ... warm t124 progress≈1.788e-6/frame0 (not 1.999998/frame18), chilled t248 progress≈.9999976/frame18 (not 2.000005/frame0) | warm[p=0.100003526/src=0.100003526 timer=1 phase=6] ...; chilled[p=0.30599758/src=0.30599758 chilled=701 phase=6] ...`。
- 1280 日志 `...\runs\w5rev9data_r49_1280\run.log:309` 同一输出；两窗只是 tag/wide 不同，关键数值逐字相同。冒烟摘要：`R49 SUMMARY ... pass=92 fail=0`（800 `:687`、1280 `:687`）。
- 同一 probe 仍通过 R64 的混合 warm→chilled Grabbing 退出边界（`run.log:305`）：`k49:76,k50:76,k51:75,k55:71,k60:66,k62:64,k63:63`（`stepsAfterEntry/expected`、`appliedTrue/phase8`）；说明 R66 的 wrap/clamp 没有回退 R64 的全扫描目标。
- 5-1 数据/交互/奖励仍通过：两窗 `run.log:503` VALUES 为 `pass=81 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；`:504` battle digest `9C054AD5209480E2` len1068。

## 3. 5-1 数据 / 能力 / 奖励（静态独立解析 + fresh 实跑）

- 直接解析 `src\Data\Levels\*.json`（PowerShell `ConvertFrom-Json`）：`levels=50`，schema **v2×8 / v3×42**，`capabilities.levelScene` **true×41 / false×1 / 缺省×8**；与 `docs/CURRENT_CAPABILITIES.md` 和 `CapabilityReport --check current` 一致。
- 5-1 静态读值：schema3、capabilities.levelScene=true、terrain roof/rows5、waves10/flags[9]、seedBank chooser pool33（含 CABBAGE_PULT、不含 FLOWER_POT）、required6、reward `FLOWER_POT`、next `5-2`、music `grazetheroof`；唯一可路由的第五区关是 5-1；5-10 仍 cap=false 且 5-2..5-9 仍 pending，未冒认迁移。
- 哈希（HEAD f466c9b）：`5-1.json`=`3E1D9977BEB6DA832104D85E83B5D6E80DE05F44C5A3448A6C5A8C0C12C048D8`；`actors.json`=`1827533A1A4243AB104DFA307866E60945953A2D3EAF0AA2ACFFD6FA528E87DC`（与本轮前轮一致）。R66 未改 `src/Data`。
- fresh 真窗：Chooser pool33 exact、required6，真实进 Battle 后有 25 个预置盆（5 列×5 行）；第 5/9 波 Bungee，末波后 sky drop=`2`；Cabbage 真实命中 `Z_07` 后 HP `270→230` 而 shield 保持 `1100`（绕盾）；真实通关奖励 `FLOWER_POT`，profile Level 41→42、unlock FLOWER_POT、`hasFlowerPot=True`，5-2 仍 pending。
- `validate-data`：50 levels、crossIssues0；两静态门禁均 PASS；因此 5-1 数据/能力/奖励边界保持通过。

## 4. 旧回归 fresh（叫停前完成）

以下均用 lead 的 `work\r142-chooser-rerun.ps1`、800×600、`-NoBuild`、隔离 AppData/profile，日志在 `D:\all\项目\DSH工作区\runs\w5rev9data_*\run.log`：

| 探针 tag | 实测摘要 |
| --- | --- |
| `w5rev9data_r175` | `R175 SUMMARY ... pass=37 fail=0`（4-10 真实 NEXT LEVEL→5-1 Intro） |
| `w5rev9data_previewrng45` | `PREVIEWRNG45 DONE checks=80 failures=0`（5 seed，真实 previews） |
| `w5rev9data_r129pool` | `R129 SUMMARY ... pass=405 fail=0` |
| `w5rev9data_r119hint` | `R119 SUMMARY ... pass=61 fail=0 locale=zh-Hans` |
| `w5rev9data_r159_410` | `R159 STORMY410 SUMMARY ... pass=61 fail=0` |
| `w5rev9data_r131` | `R131 SUMMARY ... pass=103 fail=0` |
| `w5rev9data_r134` | `R134 SUMMARY ... pass=101 fail=0` |

这些结果与 R66 只改 Bungee 状态机/呈现的 diff 面一致；未发现旧预览、提示、4-10 或层序探针的回归。

## 5. 诚实边界（本轮未做 / 不冒认）

1. **按 lead 立即收敛要求停止扩跑**：旧回归在 R134 之后开始的 R139 未产出 SUMMARY；R92GraveCoin、R120ProgressZ(zh-CN)、R123PoolSeam 等本轮未完成 fresh，不能写成 PASS 或 FAIL。上一轮（REVIEW8_DATA）它们的记录仍可供 lead 参考，但不代替本轮实跑。
2. **未新建仓库外独立探针**：本次 loop wrap 证据为 fresh 双窗作者 `R49W5M1Probe` 实测 + 本席重读 PvZ `Reanimator.cpp:427-469`/项目 diff 逐 call-site 对照；不是本席自写的第三套外部 oracle。R66 作者 Core 的 299-tick oracle 与本席读到的 R49 日志一致；若 lead 需要更严格的独立 k=1..63/299tick 逐值 oracle，需另行安排（但本次已按叫停收敛，未发现反例）。
3. **未做多 seed 预览**：本轮预览/奖励证据是 seed=20261213 双窗 fresh；前几轮覆盖过的多 seed 预览规则不在本轮重扫范围，不宣称任意 seed 全通过。
4. **范围**：本席只判数据 / 交互 / 预览；未重跑全 W1–W4 视觉/音频全量、5-2..5-10、5-5 BungeeBlitz、5-7 Umbrella/HitOuchy、HD/中文全窗口、重玩 5-1 全模式；不代替机制/视觉席签字。
5. 5-1 的 `presentation.gameOverArt` 旧字段、非屋顶旧关 row4 X-only 冻结兼容等已知边界仍如既往，不是本轮新 FAIL，也未当作新增验收。

## 6. 证据索引

- 主仓（唯一新增）：`docs/INDEPENDENT_W5_M1_REVIEW9_DATA_R141.md`（本文件）。写报告前另有他席未跟踪 `docs/INDEPENDENT_W5_M1_REVIEW9_MECH_R141.md`，非本席产物；本席未改任何 production/test。
- 基线：`D:\all\项目\DSH工作区\work\w5-review9-data\{build.log,core.log,validate-data.log,coordinate-gate.log,levelid-gate.log,capability-check.log,selftest-1-1.log,save-golden.log}`。
- 作者 R49 fresh 双窗：`D:\all\项目\DSH工作区\runs\w5rev9data_r49_800\run.log`、`...\w5rev9data_r49_1280\run.log`（各 92/0；R66 `:309`，R64 `:305`，VALUES `:503`，DIGEST `:504`，SUMMARY `:687`；800 可见 `:15`，1280 `:15` 可见 1066×600）。
- 旧回归：`D:\all\项目\DSH工作区\runs\w5rev9data_{r175,previewrng45,r129pool,r119hint,r159_410,r131,r134}\run.log`；`w5rev9data_r139` 无 SUMMARY（叫停，不计）。
- 原版：`work\pvz_research\_src\PvZ-Portable\src\PvzpLib\Reanimator.h:55`；`...\Reanimator.cpp:427-469`；`...\Lawn\Zombie.cpp:1234-1238,1292-1338`。项目：`src\Actors\BungeeComponent.cs:55-70,227-308`；`src\Presentation\Actors\PlantZombieActors.cs:2764-2798`。

**最终判定（数据 / 交互 / 预览席）：在已执行范围内 PASS，0 个新 FAIL；R66 loop wrap 复验通过，5-1 数据/cap/奖励与已完成旧回归保持通过。未完成的外置探针/旧回归见 §5，不能把本报告当作全 W5-M1 发布签字。**