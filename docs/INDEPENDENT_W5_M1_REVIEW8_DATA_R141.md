# W5-M1 第八轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：fresh `w5-review8-data`（只读独立复验；未参与 R49–R64 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review8`。
> 项目：`D:\all\项目\PVZGodotZP`；`HEAD=4c136ef02fb181fce2e7711e9760fba901cabe2a`（4c136ef，R64）。开工与写报告前 `git status --short` 为空；本席未改 production/test、未 commit，仓库内只新增本报告。
> 原版证据：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。所有独立副本、探针、日志、截图均在仓库外 `D:\all\项目\DSH工作区\work\w5-review8-data` 与 `runs\w5rev8data_*`。
> 环境：Windows 真实窗口（非 headless）、`--mute`、隔离 APPDATA/profile、seed=20261213、en、800×600 与 1280×720 `-Wide`，无 HD、非全屏。

## 0. 结论（给 lead）

**FAIL（数据 / 交互 / 预览席位）——发现 1 个 R64 新引入的可见帧边界 FAIL：`W5-DATA8-F1`。**

R64 的 float32 修补在 Grabbing 的混合暖→冷退出边界上是正确的：作者 R49 双窗 91/0；本席另用真实 LevelScene/真实桥对 **k=1..63 全扫**，每次经 `Bridge.ApplyChillToActor(1000,.4)`，63/63 与源 float32 模型同 tick。但 R64 只改了“每步 float 舍入”，没有实现源 `Reanimator.cpp:440-446` 对 `REANIM_LOOP` 的**每圈 `mAnimTime -= 1.0f`**。`BungeeAnimProgress` 以未回绕的 float 持续累加，在 AtBottom idle 的循环末发生舍入漂移，导致真实 Bungee 动画显示错误帧 1 个 100Hz tick。

| 编号 | 严重度 | 结果 | 最小实测（800/1280 逐字同值） |
| --- | --- | --- | --- |
| **W5-DATA8-F1** | 中低（G2 可见帧；每轮一次 100Hz tick） | **新 FAIL（R64 引入 warm 边界）** | 真实 Z_21 落地 AtBottom（T0 `phase=6, elapsed=0, timer=300, progress=.512`）后继续 124 次 `rt.Step()`：源 float32 回绕 `mAnimTime=.00000179` → frame 0；项目 `BungeeAnimProgress=1.999998`（frac `.9999981`）→ Body.Cursor `18.9999` → 实际 frame **18**，仍停在最后一帧多 1 tick。 |
| 同根因附带边界 | 低（R64 前 double 也存在） | 仍为 FAIL 值，不是本轮新回归 | 落地前一 tick 已 chill（ChilledTicks=1000）：T0 `.506`，再 249 次 `rt.Step()`（共250个动画样本）源 `mAnimTime=.9999974` → frame 18；项目 `2.000005` → Cursor `.000104` → frame **0**，早回绕 1 tick。 |

其余本席范围均通过：作者 R49W5M1Probe 双窗 **91/0**（battle digest `9C054AD5209480E2` len=1068）；Core 1928/0；validate-data / selftest / golden / 静态门禁 / capability 全绿；5-1 cap/数据/池33/required6/25 盆/奖励 FLOWER_POT 与旧回归保持。**按 FIDELITY_GATES §4，发现一处即打回；该 FAIL 修复后仍需重跑三席。**

## 1. 新 FAIL 的源 - 实现 - 复现证据

### 1.1 原版先回绕，再做帧位置

- `PvZ\PvzpLib\Reanimator.h:55,195`：`SECONDS_PER_UPDATE` 是 double 的 `0.01f`；`mAnimTime`、`mAnimRate` 是 float。
- `PvZ\PvzpLib\Reanimator.cpp:427-446`：`mAnimTime += SECONDS_PER_UPDATE * mAnimRate / mFrameCount` 后，对 `REANIM_LOOP`/`REANIM_LOOP_FULL_LAST_FRAME` 有 **`while (mAnimTime >= 1.0f) { mLoopCount++; mAnimTime -= 1.0f; }`**。回绕每次更新都发生，`mAnimTime` 保持 [0,1)。
- `PvZ\PvzpLib\Reanimator.cpp:908-929` `GetFrameTime`：非 full-last-frame 的帧数为 `mFrameCount-1`，`aAnimPosition = mFrameStart + mAnimTime * aFrameCount`，`floor` 得前后帧插值；idle 的源 clip 为 `Zombie_bungi` 的 `anim_idle`（20 帧）。
- `PvZ\Lawn\Zombie.cpp:1334-1337`：落地无 cargo → AtBottom、PhaseCounter=300、`PlayZombieReanim("anim_idle", REANIM_LOOP, 5, 24.0f)`，`mAnimTime=0.5f`。

### 1.2 R64 当前实现少了回绕

- `src\Actors\ActorInstance.cs:117-130`：`BungeeAnimProgress` 现为 `float`；`BungeeAnimElapsed=0` 只负责清零。
- `src\Actors\BungeeComponent.cs:42-56`：`AdvanceAnim = (float)((double)progress + (double)SecondsPerUpdate * AnimRate(...) / frames)`；只做单步舍入，**没有** `REANIM_LOOP` 的 `-=1f`。AtBottom idle 在 `:256-265` 调 `AdvanceAnim(...IdleRate,IdleFrames=20)`；Diving drop `:238-243` 和 Cutscene drop `:291-292` 同样是未回绕累加。
- `src\Presentation\Actors\PlantZombieActors.cs:2764-2785`：表现层用 `bungeeAnimTime - MathF.Floor(bungeeAnimTime)` 从大 float 取小数，再 `SeekSnorkelBodyFrame` → `ReanimPlayer.SeekFramePosition(normalized*(FrameCount-1))`；`src\Presentation\Reanim\ReanimPlayer.cs:511-520,605` 以 `floor(_cursor)` 选帧。浮点累加到约 2 时每次加 `.012` 的尾数舍入已偏离源“靠近 0 加 `.012` 再回绕”的路径。

### 1.3 双窗真实运行复现（不是手算只读）

独立探针在真实 `LevelScene` 5-1 Battle 中，经真实 `rt.Bridge.Spawn` 生成 Z_21（row2、x=460、真实 Actor 节点），仅把其为复现加速而设为 `BungeePhase=Diving, Altitude=8, StateTimer=0, BungeeAnimElapsed=0`，之后全部用真实 `rt.Step()`：

```text
warm 落地 T0: phase=6 elapsed=0 timer=300 progress=.512
再 124 次 rt.Step(): elapsed=124 timer=176 clip=anim_idle
  PvZ float32 回绕模型: mAnimTime=0.00000179  -> floor(0.00000179*19)=0
  项目实际: BungeeAnimProgress=1.999998, frac=0.9999981, 实际 Body.Cursor=18.9999 -> floor=18  [FAIL]
chilled 落地前 T0: ChilledTicks=1000 -> phase=6 progress=.506 timer=300
再 249 次 rt.Step(): elapsed=249 timer=51 chilled=750
  PvZ 模型: mAnimTime=.9999974 -> floor(*19)=18
  项目: progress=2.000005, frac=.00000548, Body.Cursor=.000104 -> floor=0  [FAIL]
```

- 上述真实输出两窗逐字相同：`runs\w5rev8data_p800d\run.log:491,502`（SUMMARY `:504` pass=62 fail=2）、`runs\w5rev8data_p1280\run.log:491,502`（`:504` 同 pass/fail）。失败行各被 stdout/stderr 各打一次，计数按 SUMMARY。对应截图（各自带 tag 前缀）`…_r64_warm_idle_wrong_frame_t125.png`、`…_r64_chilled_idle_wrong_frame_t250.png`。
- **新回归判定**：R62 报告的旧 double 路径在同一 warm 序列是 `.512 + 124*.012 → 2.0000000000000013`，frac≈0（frame0，与源一致）；R64 换 float 后 `.512 + 124*(float .01f*24/20)` 得 `1.999998`（frame18），才多停最后帧 1 tick。Chilled 边界旧 double 也落 frame0，故列为同根因的既有边界，不冒充 R64 新引入。
- **修复方向**：给 LOOP 的 Bungee 进度在每次 `AdvanceAnim` 后按源执行 `while (p >= 1.0f) p -= 1.0f;`（Diving drop / AtBottom idle / preview Cutscene；Grabbing/raise 是 ONCE_AND_HOLD，不在同处回绕）。至少加 warm AtBottom elapsed=124 与 chilled-from-entry elapsed=249 的 SourceFrame==ActualFrame 断言；现作者 probe 没有这两条，故 91/0 未拦住。

## 2. R64 float 主目标的独立复验（PASS）

### 2.1 作者 fresh + 全 k 独立扫描

- 作者 R49W5M1Probe 800×600：exit0，**91 pass /0 fail**；`R49 VALUES pass=80 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`（`runs\w5rev8data_r49_800\run.log:500`）；battle hash `9C054AD5209480E2` len1068（`:501`）；SUMMARY `:684`。
- 同 1280×720 `-Wide -NoBuild`：exit0，**91/0**，visible=1066×600 window=(1280,720)，同 VALUES/同 digest，SUMMARY `:684`（`runs\w5rev8data_r49_1280\run.log`）。build exit0，0 errors / 215 warnings（`...\w5rev8data_r49_800\build.log`）。
- 作者 R64 真实桥 7 点 `k49:76,k50:76,k51:75,k55:71,k60:66,k62:64,k63:63` 双窗通过（`run.log:305`）。
- **本席新法**：在仓库外 `W5Review8DataProbe` 里对 **k=1..63 全部**，逐个真实 `Bridge.Spawn Z_21` → 设 AtBottom/空目标 col8 → T0 entry tick 后走 k−1 个 warm `rt.Step()` → `Bridge.ApplyChillToActor((int)Handle,1000,.4f)` → 继续真实 Step 计到 Rising。与独立模型的 `(float)((double)t + (double)0.01f*24f/15f)`，到达 1 后改用 `12f/15f`，下一 tick 观 `mLoopCount` 等价读取 +1 对照：**63/63，bad=[]，maxGuard=124**（p800d/p1280 run.log `:487`）。
- 因而 REVIEW7-MECH-01 的 k=50..62 早 1 tick 已关闭；R64 改动没有把 Grabbing 退出/纯 warm 63/纯 chilled125/中途解冻的既有边界弄坏（原 57 项回归在独立探针双窗仍 PASS，p800d summary 62 pass 含新增4项）。

### 2.2 preview 边界的新角度（但不计 FAIL）

- 5-1 自然开场预览 Bungee `Cutscene` 在 `rt.TimelineTick=6500` 时 elapsed=651，progress=17.36；到真实 Intro→Chooser 停止时 `elapsed=676`、progress=18.02665，源 float32 回绕 frac=.02665925，项目 frac=.02665138，误差 **7.9e-6**；实际 Cursor `.213211` → frame0，与源 frame0 相同，这两个实读节点无帧差。故本席不把预览项计为本轮 FAIL；长跑未回绕问题是在 AtBottom 300t 窗口实测跨帧，才列 FAIL。
- 本席没有把“长时预览若跑 1275t 会错帧”的推演当证据；自然预览两个实读节点均未错帧。此处只列已实读的 elapsed=651/676，未对任意长跑作通过宣称。

## 3. 数据 / 能力 / 奖励 / 旧回归 fresh

### 3.1 基线与数据（全部本会话实跑）

| 检查 | 实测 | 证据（`work\w5-review8-data` 或 `runs`） |
| --- | --- | --- |
| Core 全量 `dotnet test … --no-build --nologo` | **1928 passed /0 failed** | `core.log` 尾行 |
| Godot `--validate-data` 隔离 | exit0；levels50 plants49 zombies33 actors82 crossIssues=0 | `validate-data.log:11` |
| 1-1 `LevelScene --selftest --mute` | exit0，**passes=239 failures=0** | `selftest-1-1.log:1378` |
| `run-save-golden.ps1` | exit0，**GOLDEN SAVE SUMMARY pass=30 fail=0** | `save-golden.log:32` |
| CoordinateGate / LevelIdGate | PASS 202 files / PASS 183 files | `coordinate-gate.log`、`levelid-gate.log` |
| CapabilityReport `--check` | exit0，“capability report is current” | `capability-check.log` |
| 50 关 JSON 独立 parse | schema v2×8 / v3×42；cap true×41 / false×1 / missing×8；唯一5-1 area5可路由 | `parse-levels.out` |
| 5-1 字段/哈希 | cap=true、terrain roof rows5、index41、chooser pool33 required6、allowed ZOMBIE/CONEHEAD/BUNGEE、next5-2、reward FLOWER_POT、waves10 flag9、first/replay1800、grazetheroof；5-1 SHA256 `3E1D9977…C048D8`，actors SHA256 `1827533A…E87DC`（同上轮） | `parse-levels.out`；`git diff --name-only 4bab99a..HEAD -- src/Data/Levels` 仅5-1 |
| 5-10 边界 | schema3 cap=false，未迁移；5-2..5-9 v2 pending | `parse-levels.out`、author route检查 |

作者真实奖励链保持：Chooser pool33 required6 → Battle 25 pots → grazetheroof → Won → `awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`（两窗 `run.log:500`；battle digest 同 `9C054AD5209480E2`）。本轮 R64 仅改浮点与测试，`git diff --name-only HEAD~1..HEAD` 6文件无数据表；独立 parse 同前。本席不再把 5-2..5-9/5-10 计 PASS。

### 3.2 旧回归（fresh 800×600，除注明；实际摘要）

- **PASS**：R175EndToEnd 37/0（`w5rev8data_r175_800`）；PreviewRngR45 80/0（`...previewrng45`）；R129PoolPreview 405/0；R119PreviewHint zh-CN 61/0；R159World410 61/0；R92GraveCoin 19/19；R131HitFxLayer 103/0；R134ProjectileRowLayer 101/0；R120ProgressZ zh-CN **50/0**（`...r120zh`）。
- **观察（不归因 W5/R64）**：R120 en 首次 49/1 仅 `locale=zh-Hans isChinese=False`，换 zh-CN 后50/0；R123PoolSeam 11/3（`...r123`）为已知 3-1 仍停 Intro 的旧探针前置，其 R60 层号项 PASS。
- **R139HealthOverlay 一次瞬时**：与外部探针并发跑时 159/1（C PIXELS 一条植物 HP 文较自身 sprite 的 overlap 强度比 .45）；随后**单独 fresh 重跑 160/0**（`runs\w5rev8data_r139b\run.log:873`）。该探针不经 R64 新逻辑，未能复现，不当作 W5 回归 FAIL；保留初跑日志而非隐藏。

## 4. 证据与命令索引

- 本报告：本席仓库内唯一新增 `docs\INDEPENDENT_W5_M1_REVIEW8_DATA_R141.md`（同期另有 `docs\INDEPENDENT_W5_M1_REVIEW8_MECH_R141.md` 等他人产物，非本席产出）。
- 独立仓库外副本：`work\w5-review8-data\scratchproj`；`src`、`assets_local` 用 robocopy /MIR 同步到 HEAD（`BungeeComponent.cs` SHA256 `AF23C68D…CD9207DC`）。`W5Review8DataProbe.cs/.tscn` 只写在副本 `src\Dev`；主仓未改。
- 主探针：`work\w5-review8-data\run-scratch.ps1`（隔离 AppData/profile，同 lead runner 的窗口/mute口径）；最终双窗日志 **`runs\w5rev8data_p800d\run.log`**、**`runs\w5rev8data_p1280\run.log`**，各 exit1、SUMMARY pass62/fail2，新 FAIL 在 `:491,502`；all-k PASS `:487`；preview OBS `:178-179`。
- 作者日志：`runs\w5rev8data_r49_800\run.log`、`...\r49_1280\run.log`（91/0；VALUES/DIGEST/SUMMARY 同位置）；`work\w5-review8-data\scratch-build.log`（exit0）。
- 基线日志：`work\w5-review8-data\{core.log,validate-data.log,selftest-1-1.log,save-golden.log,coordinate-gate.log,levelid-gate.log,capability-check.log,parse-levels.out,baseline-summary.txt}`；旧回归 `regressions.out`、`regressions-summary.txt`。
- 原版行：`PvZ\PvzpLib\Reanimator.h:55,195`；`Reanimator.cpp:427-446,908-929`；`Lawn\Zombie.cpp:1334-1337`。HEAD 行：`src\Actors\ActorInstance.cs:117-130`；`src\Actors\BungeeComponent.cs:42-56,238-264,291-292`；`src\Presentation\Actors\PlantZombieActors.cs:2764-2785`；`src\Presentation\Reanim\ReanimPlayer.cs:511-520,605`。

## 5. 诚实边界

- 本席只判数据/交互/预览；没有对全 W1–W4 视觉/听感签字，也没有重跑所有历史探针。en、无HD、非全屏；1280×720 只作为宽屏旁证。
- 真实 AtBottom 复现为加速落地把 Altitude 置8再全用真实 Step；T0 后没有直接改 StateTimer/progress/ChilledTicks，故“1 tick错帧”是运行时真实 cursor，不是手写读数。Chilled 变体在落地前设 ChilledTicks=1000（Snow Pea命中后状态；落地 Tick 先减1，T0 chilled=999），之后真实 Step。
- 本席未改 production/test、未 commit；写报告时同期他席文件非本席产物。修复 W5-DATA8-F1 后需重跑三席，尤其作者 R49 双窗与独立 AtBottom warm/chilled 两个帧边界。
