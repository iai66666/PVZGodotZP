# W5-M1 第三十一轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-review31-mech`（第三十一轮机制/音频只读席；未参与 R49–R93 制作或前 30 轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review31`。
> 项目：`D:\all\项目\PVZGodotZP`。审定 HEAD=`b827921973f465ae544c72d04a834b0f336a9730`（`docs(w5-m1): thirtieth review — all three PASS after fade-out source aging fix`）。开工 `git status --short` 为空；本席未改 production/test、未 commit，仓内只新增本文件。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。执行边界：fresh 基线门禁 + 官方 R49 双窗 fresh + 只读源码/调用点复核。按 lead 最新收束要求，完成已做的探针后直接落盘，未扩新探针、未重跑 1-1..4-10 旧全量/旧探针矩阵、未做听感/波形、HD/中文/全屏/1920、5-2..5-10。

## 0. 结论（先给 lead）

**PASS（第三十一轮机制 / 音频席，已执行范围）— 0 个新 FAIL。**

本轮不是只复述上轮：先按 `5cdb7b3..b827921` 做全量 diff，确认自第三十轮审定 HEAD 之后只新增三份 REVIEW30 文档，没有任何 production/test 改动；随后在该 exact HEAD 做 fresh 基线、800×600 与 1280×720-Wide 官方 R49 全链，并重新核对 W5 机制/音频源调用点。官方 R49 两窗各 **144 pass / 0 fail**，VALUES 各 **91 pass / 0 fail**，战斗 digest 同为 `9C054AD5209480E2`；Core **1953/0**，其余 fresh 门禁全绿。未发现需要打回的新 FAIL。

## 1. 已读 / 方法与边界

已读：`docs/FIDELITY_GATES.md` 全文；`docs/USER_BUG_LEDGER_W1_W3.md`（含 §2-C 音频、§2-F 粒子、§6 V0–V9）；`docs/WORLD5_SCOPE.md` 全文及 §4–§8；`docs/W5_M1_R49..R93.md` 现有各轮标题/修法/门禁/残余（R49/R50 音频/剩余与 R88–R93 关键段）；前 30 轮 90 份 `INDEPENDENT_W5_M1_REVIEW{,2..30}_{MECH,VISUAL,DATA}_R141.md` 逐份读入并抽取判定/FAIL/复核项。

**本轮新方法/新证据**：
1. 以审定快照差异为第一门：`git diff --name-status 5cdb7b3..HEAD` 仅 `docs/INDEPENDENT_W5_M1_REVIEW30_{DATA,MECH,VISUAL}_R141.md`，`git diff --check` 无输出。故第三十一轮不存在未审 production 修改；若上轮通过成立，本轮不应因未知代码漂移而失效。
2. 从零重跑 baseline 与双窗官方链，而非引用前轮日志：见 §2/§3，本轮新目录 `work\w5-review31-mech-r141\`，新 tag `w5rev31mech_*`。
3. 重查此前多轮集中在 Bungee 动画/粒子后容易漏掉的两类静态面：**音频调用点**与 **Cabbage/屋顶特殊目标几何口径**。只读逐项；未做扬声器听感/波形，`--mute` 仅证明调用路径/RNG 不崩。

## 2. Fresh 基线（HEAD b827921，新日志）

| 检查 | 本轮实测 | 日志（`work\w5-review31-mech-r141\`） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` | exit0，**0 errors / 229 warnings** | `build.log:2-4` |
| Core tests `--no-build` | **1953 passed / 0 failed / 0 skipped** | `core.log:4` |
| CoordinateGate / LevelIdGate | **PASS 202 files / PASS 183 files** | `coordinate-gate.log:1`、`levelid-gate.log:1` |
| capability `--check` | exit0，`capability report is current` | `capability-check.log:1` |
| `--validate-data` | exit0，`levels=50 plants=49 zombies=33 waveTable=50 actors=82 ... crossIssues=0` | `validate-data.log:11` |
| 1-1 selftest | exit0，**239 pass / 0 fail** | `selftest-1-1.log:1379` |
| save golden | **30 pass / 0 fail** | `save-golden.log:32` |

差分门：`git diff --name-status 5cdb7b3..HEAD` 只见 3 个 REVIEW30 docs（均为 A）；`git diff --check 5cdb7b3..HEAD` exit0 无输出。写报告前 `git status --short` 无本席以外改动。

## 3. 官方 R49W5M1Probe fresh 双窗

执行器：`D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1`，`-Scene res://src/Dev/R49W5M1Probe.tscn -Locale en -TimeoutSec 1800`；800 跑含 build，1280-Wide 跑 `-NoBuild`。两个进程均 exit0、timedOut=False。

| 窗口 | 关键结果 | 日志（`D:\all\项目\DSH工作区\runs\...`） |
| --- | --- | --- |
| 800×600 wide=False | **144 pass / 0 fail**；VALUES **91/0**；battle digest `9C054AD5209480E2` len1068 | `w5rev31mech_r49_800\run.log:257,535,2245,2413,3084` |
| 1280×720 wide=True（visible 1066×600） | **144 pass / 0 fail**；VALUES **91/0**；同 digest/同 len | `w5rev31mech_r49_1280\run.log:257,535,2245,2413,3079` |

双窗 VALUES 逐值相同：`potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`。两窗 `R93 SOURCE` 逐值相同：`hitSnapCount=4 comparisons=192 sourceAgeAdvanced=True sourceMismatchTicks=0 firstN=-1 maxAlphaDiff=0 scaleMismatchTicks=0 maxScaleDiff=0 posMismatchTicks=0 maxPosDiff=0 countMismatch=False`。

本轮官方链覆盖了实际 W5-M1 主行为（144 PASS 的完整清单在日志）：真实 Intro→Chooser→Battle、33 卡池/25 预置盆、Cabbage 真种/发射/抛物线/`BypassShield` 40 伤、Bungee 自然波 5/9 与最终 +200t 空投、Grabbing/Rising/释放、冰冻/减速/相位/RNG、Squash、R87 shooters 花盆 −5、SnowPea puff/trail 的 Torchwood/命中/FadeOut 时序、奖励 FLOWER_POT→Level42、ROOF_CLEANER 已购 5 行、5-2 仍 pending。关键源对照读数也保持：800/1280 `R83 LOB` 均 `age116pre=-30.691952 allow116=False hp0=450 hpAt116=450 hitAge=117 hpAfter=410`（`run.log:1553`）。

日志 SHA256：
- 800：`BB1EED7F0381C5F36A54893DBF846D132E25717E3675C3967158617E3D59AC31`（3084 行）
- 1280：`239302C1C380988874E4A151C24090F438964632D9B2408568D229BF74767003`（3079 行）

## 4. 机制 / 音频只读复核（本轮重点）

- **R93 FadeOut 源粒子 aging 保持成立**：项目 `src\Actors\ParticleEffects.cs:619-663` 的 fade 分支只在 `CrossFadeAge>=CrossFadeTotal` 删除，随后继续共享 `UpdateParticle`（`Age>=Duration` 时对 crossfade 置 `Duration-1` hold；不提前中断 fields/velocity/spin/frame/Age++）。对照 PvZ `PvzpLib\PvzpParticle.cpp:637-645,650-672`；渲染的 target fraction / target timeValue 分离在 `ParticleEffects.cs:898-907`，与同文件 `955-995` 的 arm age1 一致。两窗 fresh `R49 R93 SOURCE` 的 4 个活粒子×48 tick 全通道零差、`sourceAgeAdvanced=True`，是独立日志中的直接证据。
- **Cabbage 发射音效/RNG 顺序**：PvZ `Lawn\Plant.cpp:4543` 在 `AddProjectile` 前 `PlayFoley(FOLEY_THROW)`，`Projectile.cpp:104-107` 的 rotationSpeed 在 Create 时取共享 RNG。项目 `src\Actors\ActorSimulation.cs:1514-1557` 对 `Motion==Lobbed` 先 `ShooterComponent.CuesFor` 再 `ReleaseLobbedShot`→`SpawnLobbedProjectileRequest`，`src\Level\LevelRuntime.Host.cs:34-49` 再做 rotation 抽；非 lob 路径保持原序。Cabbage `fireCues` 是 `throw`（`FoleyCueTable.cs:192-195` 的 FOLEY_THROW 四候选）。官方 R49 的最新真弹/奖励链未报任何 cue/共享 RNG 偏差。
- **Cabbage 命中/落地音效与伤害顺序**：PvZ `Projectile.cpp:779-823,825-940` 先 `PlayImpactSound`（PAIL→shield_hit 仅；CONE/FOOTBALL/DIGGER→plastichit+hit；否则 hit；无目标也 hit），再 `TakeDamage(40,BYPASSES_SHIELD)`，再 CabbageSplat。项目 `src\Level\LevelRuntime.Update.cs:495-503` 在读到的 pre-hit `HelmetType` 上调 `ArmorFoley.AppendProjectileImpactCues`，再 `ApplyDamageToActor`；地面在 `:514-522` 走 `ProjectileImpactCues(0)`。`ArmorRules.cs:54-84` 的分支满足源表；`ActorInstance.cs:940-971` 只跳过 shield，不越过 helmet，符合 BypassShield 语义。
- **Bungee 三个 W5 音频调用点**：PvZ `Zombie.cpp:1348-1353` 无 cargo 且下潜跨 `3000-404=2596` → grassstep（项目 `src\Actors\BungeeComponent.cs:314-322`，`_grassstepAltitude=2596`）；`:1294-1298` alt<1500 → `FOLEY_BUNGEE_SCREAM` 一次并转 DivingScreaming（项目 `:325-334`）；`:1252-1274` LiftTarget 先播 `FOLEY_FLOOP`（项目 `:376-384`，无有效植物时源也在 floop 前 return，项目同）。项目 cue 表 `FoleyCueTable.cs:283-289`：bungee_scream 三候选/pitch 2.0、floop 单候选/0、grassstep 单候选/2；与 `PvzpLib\PvzpFoley.cpp:77,101,107` 一致。R93 的 production diff 只有粒子状态机/探针/测试，无新音频 callsite；官方 R49 fresh 仍 144/0。
- **RoofCleaner 仍走源 mower 音效**：PvZ `LawnMower.cpp:384-406`：非 pool 分支 rate70 + `FOLEY_LAWNMOWER`；MowZombie `:145-177` → `FOLEY_SPLAT`。项目 `src\Level\LevelRuntime.Mowers.cs:369-405` 的 `StartMower` 对 roof/pool 选 mower/pool_cleaner，非 pool `MowZombie` 调 `mower_splat`；`FoleyCueTable.cs:164,178,280` 保持源候选。官方 R49 双窗的 ROOF_CLEANER owned、触发/9-frame timeline 断言均 PASS。
- **数据/门禁未漂移**：`git diff --name-only 5cdb7b3..HEAD` 只有三份 REVIEW30 docs；production 测试/数据 hash 与第三十轮审定相同。本席没有把 5-2..5-10、空投/伞/HitOuchy/5-5 等已知后续 milestone 冒充已完成。

## 5. 非阻断观察 / 未执行项

- **静音真窗不是听感/波形 PASS**。runner 加 `--mute`；本席只核对 cue 名、候选表、调用时机/顺序与日志，不宣称实际播放音色/音量。
- 官方 R49 是作者全链探针，本轮 fresh 跑通而非新写专项；没有新增仓外 scratch。按 lead 最新收束，不再扩大新角度。
- 先前轮次已记录的源/项目通用近似仍存在，不计本轮新 FAIL：Bungee 源 `mZombieRect=Rect(-20,22,110,94)`（PvZ `Zombie.cpp:338`），项目 `OverlapsZombieLob` 使用通用 `zHeight=115`（`src\Actors\BattleProjectiles.cs:721-733`，R19 §4 已观察）；以及 lob 碰撞用浮点 X/当前 tick rect 的通用口径候选（R24 已检查 75 条 Z_01 轨迹无反例）。本轮只读重查未产生新的可复现差异证据，不把它们擅自升格，也不把此 PASS 外推为所有速度/所有边缘轨迹已穷举。
- 未执行：1-1..4-10 全量旧探针矩阵（lead 已明确不再重扫）、5-2..5-10、Boss、HD/中文/1920/全屏、听感/波形、录屏。Core/golden/selftest 如 §2 正常保留必要回归。

## 6. 复现索引

```powershell
pwsh -NoProfile -File 'D:\all\项目\DSH工作区\work\w5-review31-mech-r141\run-baseline.ps1'
pwsh -NoProfile -File 'D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1' -Tag w5rev31mech_r49_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800
pwsh -NoProfile -File 'D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1' -Tag w5rev31mech_r49_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800 -NoBuild
```

| 证据 | 位置 / 摘要 |
| --- | --- |
| 快照门 | HEAD `b827921`；`5cdb7b3..HEAD` 仅 3 份 REVIEW30 docs，`git diff --check` 0；本轮报告落盘前工作树仅新增本文件 |
| Fresh 基线 | `work\w5-review31-mech-r141\{build,core,coordinate-gate,levelid-gate,capability-check,validate-data,selftest-1-1,save-golden}.log`；build 0 error、Core1953/0、gates PASS202/183、levels50 crossIssues0、selftest239/0、golden30/0 |
| 官方 R49 800 | `D:\all\项目\DSH工作区\runs\w5rev31mech_r49_800\run.log:257,535,1553,2245,2413,3084`；144/0，VALUES91/0，digest `9C054AD5209480E2` len1068 |
| 官方 R49 1280-Wide | `D:\all\项目\DSH工作区\runs\w5rev31mech_r49_1280\run.log:257,535,1553,2245,2413,3079`；144/0，VALUES91/0，同 digest；visible 1066×600 |
| 源/项目关键行 | PvZ `Zombie.cpp:1252-1339,1348-1353`、`LawnMower.cpp:384-406`、`Plant.cpp:4543,4564-4568,4658-4723`、`Projectile.cpp:511-640,779-940`、`PvzpParticle.cpp:637-672`；项目 `BungeeComponent.cs:314-384`、`FoleyCueTable.cs:283-289`、`LevelRuntime.Update.cs:495-522`、`LevelRuntime.Mowers.cs:369-405`、`ParticleEffects.cs:619-663,898-907,955-995` |

**最终判定（第三十一轮机制 / 音频席，HEAD b827921）：在 lead 指定的 5-1/W5-M1 与近期改动范围内 PASS，0 个新 FAIL。** Fresh 基线全绿，官方 R49 双窗各 144/0、VALUES91/0、同 digest，且上轮审定后 production/test 零改动；未发现可定位且可复现的新机制或音频回归。此结论不外推到未执行项，也不替代完整发布结论。
