# W5-M1 第二十轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：fresh `w5-review20-data`（第二十轮独立只读；未参与 R49–R83 制作，也未参与前十九轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review20`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`10a290f9ac41c3cdec08398ad40163c83be90c8a`（10a290f，R83）。开工 `git status --short` 为空；本席未改 production/test、未 commit；仓库内只新增本文件。运行末见到他席未跟踪的 `docs/INDEPENDENT_W5_M1_REVIEW20_MECH_R141.md`，不是本席产出、未触碰。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`。已读 FIDELITY_GATES 全文、USER_BUG_LEDGER、WORLD5_SCOPE、W5_M1_R49..R83（含 R83 正文），并读前 19 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..19}_{DATA,MECH,VISUAL}_R141.md`（结论/FAIL/残余）。
> 环境：Windows 真窗（非 headless）、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile；官方 R49 使用 en、HD=false、非全屏、auto_collect=false，800×600 与 1280×720 `-Wide`；旧数据回归为 800×600（R120 用 zh-CN）。

## 0. 结论（先给 lead）

**PASS（数据 / 交互 / 预览席，第二十轮）— 0 个新 FAIL。**

HEAD `10a290f` 的 R83 改动集中在 ActorInstance/ActorSimulation/BattleProjectiles/FlowerPotComponent 及 R49/Core 探针；本轮不沿用前轮计分，fresh 重跑 build、Core、双静态门禁、capability、validate-data、1-1 selftest、save golden 全绿；官方 `R49W5M1Probe` 800×600 与 1280×720 Wide 各 **120 pass / 0 fail**、VALUES 91/0、同 digest `9C054AD5209480E2`；`R80CoinRenderProbe` 800×600 **47/0**；九条旧数据回归全部退出 0、0 fail；50 关 parse/schema/cap 与 5-1 十波重算无差异。

本轮更以**新角度**补完上轮未跑完的独立 scratch 探针：**10 个不同 seed 的真实 5-1 Intro→Chooser→Battle 预览扫描 + 直接用 `rt.WaveZombiePlan` 重算原始出怪候选的独立 oracle**（不是复述 `StreetPreviewPlan` 自己的 CandidateCounts）。最终 `w5rev20data_p800d` **exit0，42 pass / 0 fail**；10 个 seed 的 preview entries、ActorIds、handles/StreetSlots、屋顶槽位合法性、Bungee 固定 (950,50) cutscene、row4 X-only 及 post-preview RNG→Battle SkySunCountdown 均成立；10 个 post-preview RNG hash 全不同。未发现可定位的新数据 / 交互 / 预览缺陷。

| 本轮 fresh 检查（HEAD 10a290f） | 实测 | 判定 |
| --- | --- | --- |
| sln build | exit0，0 errors | PASS |
| Core tests | **1937 passed / 0 failed / 0 skipped** | PASS |
| CoordinateGate / LevelIdGate | PASS 202 files / PASS 183 files | PASS |
| capability `--check` | capability report is current | PASS |
| validate-data | `LEVELS OK levels=50 ... crossIssues=0` | PASS |
| 1-1 selftest | **239 pass / 0 failures** | PASS |
| save golden | **30 pass / 0 failed**（仅既有 KNOWN-REJECT 2-5-whack-loot-r55） | PASS |
| 官方 R49 800×600 / 1280×720 Wide | **各 120/0**；VALUES 各 91/0；digest 同 | PASS |
| 官方 R80 800×600 | **47 checks / 47 pass / 0 fail** | PASS |
| 旧数据回归（fresh，800×600） | R74 262/0、R105 51/0、R60 71/0、R92 19/0、R72 67/0、R66 48/0、R139 160/0、R120zh 50/0、Sun21 22/0，均 exit0 | 9 PASS |
| 全 50 关数据 / 5-1 十波 | parse 50 文件一致；wave `MISMATCH count=0` | PASS |
| **本轮新角度：10 seed 预览 + 原始波表 oracle** | **42 pass / 0 fail**，exit0 | PASS |

## 1. 变更边界与只读性

- `git diff --name-status 18cc36b..HEAD`：`A docs/W5_M1_R83.md`、`M src/Actors/ActorInstance.cs`、`M src/Actors/ActorSimulation.cs`、`M src/Actors/BattleProjectiles.cs`、`M src/Actors/FlowerPotComponent.cs`、`M src/Dev/R49W5M1Probe.cs`、`M tests/PVZGodotZP.Core.Tests/World5M1CoreTests.cs`。**无 Level/actors/game data 文件改动**。
- 本轮所有自写探针、脚本、profile、日志均在本仓外 `D:\all\项目\DSH工作区\work\w5-review20-data\` 或 `...\work\runs\w5rev20data_*`；主仓只剩本报告（写入前已观察到他席的 MECH 报告，不代表本席）。
- 仓库外 scratch：`work/w5-review20-data/scratchproj`（由上一轮仓库外 scratch 复制，再用 HEAD 的 `src`/`tests`/根配置同步）。`verify-hashes.ps1` 对 `git ls-files -- src/* tests/*` 的 1051 文件逐项 SHA-256：**compared=1051 mismatch=0 missing=0**；scratch 额外只有仓库外探针文件。

## 2. HEAD 上 fresh 基线门禁

证据均在 `D:\all\项目\DSH工作区\work\w5-review20-data\`：

| 检查 | 实测 / 证据 |
| --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug` | exit0，0 errors（`build.log`） |
| Core tests（`--no-build`） | **1937 passed / 0 failed / 0 skipped**（`core.log`） |
| `tools/fidelity/CoordinateGate.ps1` | `COORDINATE GATE PASS ... (202 files scanned)`（`coordinate-gate.log`） |
| `tools/fidelity/LevelIdGate.ps1` | `LEVEL-ID GATE PASS ... (183 files scanned)`（`levelid-gate.log`） |
| `CapabilityReport --check` | `capability report is current`（`capability-check.log`） |
| headless `--validate-data` | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=9 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0`（`validate-data.log`） |
| headless 1-1 `--selftest --mute` | exit0；`LEVEL SELFTEST done passes=239 failures=0`（`selftest-1-1.log`） |
| `tools/save_golden/run-save-golden.ps1` | exit0；`GOLDEN SAVE SUMMARY pass=30 fail=0`（`save-golden.log`） |

运行脚本为 `run-baseline20.ps1`（只改输出目录）。

## 3. 全 50 关数据与 5-1 数据复核（fresh）

- `parse-levels.ps1` → `parse-levels.out`：`TOTAL files=50 schema counts=2x8,3x42 cap true=41 false=1 missing=8`；50 个 JSON 均可解析，v3 42 关、legacy 8 关；cap=false 仅 5-10，与既有记录一致。
- 5-1：schema=3、cap=True、terrain=roof、rows=5、playable=0..4、background5.jpg/-220、seedBankSlots=6、pool=33/required=6 含 CABBAGE_PULT 不含 FLOWER_POT；waves=10、flag=9、first/replay=1800、music=grazetheroof；reward FLOWER_POT；intro duration 8380；Dave first 1201。
- 文件 hash：`5-1.json SHA256=3E1D9977BEB6DA832104D85E83B5D6E80DE05F44C5A3448A6C5A8C0C12C048D8`，`actors.json SHA256=1827533A1A4243AB104DFA307866E60945953A2D3EAF0AA2ACFFD6FA528E87DC`（与评审 18/19 同）。
- `wave-check.ps1` → `wave-check.out`：十波 base/flag/plain/afterFlag/intro/forced 重算 **MISMATCH count=0**；flagWaves=9；start=1800 replay=1800；w5/w9 的 BUNGEE intro/forced 与 5-1 JSON 一致。

## 4. 官方探针与旧回归（fresh）

### 4.1 官方 `R49W5M1Probe` 双窗

- 800×600，`runs\w5rev20data_r49_800\run.log`：`R49 SUMMARY ... pass=120 fail=0`；`:535` `R49 VALUES ... pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；`R49 DIGEST battle=9C054AD5209480E2 len=1068`。
- 1280×720 Wide，`runs\w5rev20data_r49_1280\run.log`：同样 **120/0**、VALUES pass=91 fail=0、digest `9C054AD5209480E2` len=1068（wide=1 仅 tag/呈现字段）。
- R83 新断言在本席双窗日志中均 PASS：`R83 POT ... deathRate=14.530796 ... deathHash=F534CED0556EA12D expectedHash=F534CED0556EA12D ... delayedSameRate=True`；`R83 LOB ... age116pre=-30.691952 ... allow116=False ... hitAge=117 hpAfter=410 lastLiveAge=116`。

### 4.2 旧回归（fresh，800×600；日志 `D:\all\项目\DSH工作区\runs\w5rev20data_*\run.log`）

| 探针 | 摘要（实测） | exit |
| --- | --- | ---: |
| `R80CoinRenderProbe` | **47 checks / 47 pass / 0 fail** | 0 |
| `R74PunctZProbe --case=all` | **262 checks / 262 pass / 0 fail** | 0 |
| `R105LimbCoordsProbe --case=all` | **51 checks / 0 failures** | 0 |
| `R60SunCardProbe` | **71 checks / 0 failures / 0 skipped**, windowed=True | 0 |
| `R92GraveCoinProbe` | **19 pass / 19 checks / 0 fail** | 0 |
| `R72CoinClickProbe` | **67 pass / 0 fail** | 0 |
| `R66CoinsProbe` | **48 pass / 0 fail** | 0 |
| `R139HealthOverlayProbe` | **160 pass / 0 fail** | 0 |
| `R120ProgressZProbe`（zh-CN） | **50 pass / 0 fail**, locale=zh-Hans | 0 |
| `SunflowerR21LiveProbe`（文档参数 + SUNFLOWER profile） | **22 checks / 0 failures** | 0 |

`oldreg-console.out` 中所有 `* EXIT=0`，末尾 `OLDREG20 ALL DONE`。R80 仍 47/0，确认 R83 没破坏既有 coin-render oracle。

## 5. 本轮新方法：10 seed × 真实屋顶预览 + 原始波表独立 oracle

### 5.1 设计与为什么是新角度

前 19 轮 5-1 预览主要验证单 seed 20261213（固定 9 个 preview、total=19、nextSky=591）；上一轮（REVIEW19-DATA §5）虽设计了 10 seed 探针但 **UNVERIFIED**（两次未跑完）。本轮在新 scratch 实现并跑完，且增加上一版没有的独立 raw-wave oracle：

- 不读取 `plan.CandidateCounts` 自证；直接展开 `rt.WaveZombiePlan`，剔除 flag 类型，独立逐 type 计数并得到 raw total；再按 `StreetPreviewRules.IsBungeePreview` 对 Bungee 候选上限置 1，按 `min(c,max(1,c*capacity/total))` 计算每种 entry 数和展开 ActorIds；逐项与 `plan.TotalCandidateCount / CandidateCounts / Entries / ActorIds / Count` 对照。
- 对每个 seed 的真实 `LevelScene`（`_levelId=5-1`, `_seed=seed`, 真 profile path）在 Intro 构造完成即读取 `StreetPreview`、`PreviewHandles`、`StreetSlots` 和 bridge actor state；检查 preview 实际槽位：唯一、在屋顶 5×5 可用格、排除 (0,0)，普通 preview `Row=-2`、非 AI，row4 Y 不抖动（仅 X 在基准..+14），Bungee 固定 (950,50)/row0/`BungeePhase=Cutscene`。
- 每个 seed 在预览后克隆共享 RNG 取 `NextRange(425,701)` 作为 expectedSky；用 `rt.SkipIntro()` 快进时间线（不改预览对象/RNG），真实 `ConfirmChooser(6)` → `SkipToBattle()`，核对 Battle pots25、6 cards、music grazetheroof，并比较实际 `SkySunCountdown`（±1，10 seed 实测均为 expected-1，与 R49 seed20261213 的 expected=591/observed=590 同口径）。`SkipIntro` 只作探针时间线快进，不合成 plan 或槽位。
- seeds = `1, 2, 7, 42, 305419896, 20250101, 20261213, 20261214, 3735928559, 4294967295`。

### 5.2 结果（`work/runs/w5rev20data_p800d/run.log`；`progress.txt`）

| seed | raw counts（t0/t2/t20；total） | 独立 oracle entry 数 | count | expected→observed Sky | plan/oracle/slot/chooser |
| ---: | --- | --- | ---: | --- | --- |
| 1 | 14/4/2；20 | Z01×7, Z02×2, Z21×1 | 10 | 508→507 | 全 True |
| 2 | 14/4/2；20 | Z01×7, Z02×2, Z21×1 | 10 | 630→629 | 全 True |
| 7 | 12/5/2；19 | Z01×6, Z02×2, Z21×1 | 9 | 580→579 | 全 True |
| 42 | 10/6/2；18 | Z01×5, Z02×3, Z21×1 | 9 | 700→699 | 全 True |
| 305419896 | 12/5/2；19 | Z01×6, Z02×2, Z21×1 | 9 | 666→665 | 全 True |
| 20250101 | 12/5/2；19 | Z01×6, Z02×2, Z21×1 | 9 | 463→462 | 全 True |
| 20261213 | 12/5/2；19 | Z01×6, Z02×2, Z21×1 | 9 | 591→590 | 全 True |
| 20261214 | 16/3/2；21 | Z01×7, Z02×1, Z21×1 | 9 | 587→586 | 全 True |
| 3735928559 | 16/3/2；21 | Z01×7, Z02×1, Z21×1 | 9 | 646→645 | 全 True |
| 4294967295 | 16/3/2；21 | Z01×7, Z02×1, Z21×1 | 9 | 455→454 | 全 True |

实测总结：`R20D SUMMARY tag=w5rev20data_p800d wide=0 seeds=10 pass=42 fail=0`（exit0）。`REF seed=20261213` 仍 count=9,total=19,expectedNextSky=591,postHash=`F5348FD0556E3620`，与前轮一致。`VARIETY`：distinct post-preview RNG hash **10**、distinct total **4**、distinct count **2**；counts=[10,10,9,9,9,9,9,9,9,9]，totals=[20,20,19,18,19,19,19,21,21,21]。因此不是常量预览，且不同真实 seed 下原始波表变化、Bungee 的 raw=2 在 candidate 计数中被封顶 1、capacity=10 派生公式均与 plan 一致。

### 5.3 探针自纠（scratch-only，不是产品 FAIL）

首个复用的多 seed 草稿在同一进程对同一 seed 第 11 次实例化时停滞（前 10 seed 已全部写出 progress 且各检查为 True）；早先一轮还因未显式 `Quit` 导致 runner 等进程。最终把每次 profile 文件名加序号、去掉同进程重复实例化的 DET 支路，并在 RunAsync 末尾 `GetTree().Quit(...)`，得到 `p800d` 的 exit0 + 42/0。未把这几个 scratch harness 现象计作产品 FAIL；确定性仅由 seed20261213 的 REF 与前轮/双窗同 digest 证明，未声称完成新的同进程 11 连启压力测试。

## 6. 诚实边界 / 未证

- 范围仍为 M1 的 5-1；5-2..5-10 目前 pending/unimplemented（5-10 cap=false），未当作缺陷或已验。
- 未跑完整 50 关真窗通关/奖励存档链；golden 是既有 30 条，save golden fresh 30/0；未测试 HD=true、全屏、听感/波形。
- 旧回归只 fresh 跑上列 10 条（800×600；R120 为 zh-CN），未重跑所有历史 probe/整局 10 波自然通关；R49 双窗覆盖 5-1 的已建立链。
- 新 10 seed 探针是仓库外 scratch（`work/w5-review20-data/scratchproj/src/Dev/W5Review20DataProbe.cs/.tscn`），不是产品代码/测试；它用 `SkipIntro` 快进时间线，验证的是真实构造的 plan/slots/RNG 与真实 `ConfirmChooser→Battle`，没有完成 10 个 seed 的自然整段实时播放。
- 未发现新 FAIL；旧 REVIEW19-MECH-01/02 属 MECH 席，本轮 R49 双窗运行含其新断言且 PASS，不代替机制席裁决。

## 7. 复现 / 证据索引

- 报告唯一仓库内新增：`docs/INDEPENDENT_W5_M1_REVIEW20_DATA_R141.md`（本文件）。
- 基线：`work/w5-review20-data/{build,core,coordinate-gate,levelid-gate,capability-check,validate-data,selftest-1-1,save-golden,baseline-console}`；`parse-levels.out`、`wave-check.out`、`verify-hashes.ps1`。
- 官方：`D:\all\项目\DSH工作区\runs\w5rev20data_r49_800\run.log`（120/0，digest）、`...\w5rev20data_r49_1280\run.log`（120/0，同 digest）、`...\w5rev20data_r80_800\run.log`（47/0）；旧回归 `r74_800` 262/0、`r105_800` 51/0、`r60_800` 71/0、`r92_800` 19/0、`r72_800` 67/0、`r66_800` 48/0、`r139_800` 160/0、`r120zh_800` 50/0、`sun21c_800` 22/0。
- 新角度：`work/runs/w5rev20data_p800d/run.log`（`R20D SUMMARY ... pass=42 fail=0`）与 `progress.txt`（10 seed 的 BEGIN/END、expectedSky/observedSky）；probe 源码在 `work/w5-review20-data/scratchproj/src/Dev/W5Review20DataProbe.cs`；scratch 编译 `scratch-build.log` exit0；运行命令 `pwsh -NoProfile -File ...\work\w5-review20-data\run-scratch.ps1 -Tag w5rev20data_p800d -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review20DataProbe.tscn -TimeoutSec 120 -NoBuild`。
- 复跑入口：官方 runner `work\r142-chooser-rerun.ps1`（R49 `-Scene res://src/Dev/R49W5M1Probe.tscn`，双窗分别 800x600 / 1280x720 -Wide）；旧回归脚本 `work/w5-review20-data/run-oldreg20.ps1`；基线脚本 `work/w5-review20-data/run-baseline20.ps1`。

**最终判定（数据 / 交互 / 预览席，第二十轮）：PASS — 0 个新 FAIL。** HEAD 10a290f 的 fresh 基线、全 50 关数据、旧 golden 30/0、官方 R49 双窗 120/0、R80 47/0 与 10 条 old regression 全部通过；新增的 10 seed 原始波表/预览/RNG oracle 42/0；未改 production/test、未 commit，仓库内仅新增本报告。