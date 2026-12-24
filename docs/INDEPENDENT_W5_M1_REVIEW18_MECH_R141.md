# W5 M1 第十八轮独立验证 — 机制 / 音频（R141）

> Timeline：tree=`tree-e9fc03cd373e4dd5`；task=`w5-review18`。项目 `D:\all\项目\PVZGodotZP`，终判 HEAD=`a6b7153bb1b1ee00bc0d852abd37584657348481`（R82）。本席为 fresh 只读独立验证，不改 production/test、不 commit；仓库内只新增本报告。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。已读 FIDELITY_GATES 全文；USER_BUG_LEDGER 的 §0/§1 K01–K07、C 类、J08/J16、§3、§6 V0–V9；WORLD5_SCOPE §0–§2/§5–§8；W5_M1_R49..R82 各轮结论、关键修复和 R79/R81/R82 全文；前 17 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..17}_{MECH,VISUAL,DATA}_R141.md` 各卷结论/FAIL/复核项，MECH 15–17 全文。

## 0. 结论（先给 lead）

**PASS（第十八轮机制 / 音频席）— 本轮 0 个新 FAIL；REVIEW17-MECH-01 已关闭。**

R82 只改 `src/Dev/R80CoinRenderProbe.cs`（test-only oracle/fixture）和 docs，**production 零行改动**。本席 fresh 实跑确认：R82 版本 `R80CoinRenderProbe` 800×600 **47 checks / 47 pass / 0 fail**（exit0），日志实测 **gapSamples=1、preMoveSamples=24**、COLLECT removedTicks=25 / samples=4；先前失败的两条 oracle 分支均仍被断言且现在分别覆盖 gap 与 pre-move 帧。作为因果 A/B，本席仅在仓库外 scratch 暂时把 R80 探针换回 R82 父版本，旧 oracle 在该 HEAD production 上仍精确复现 **45/2**：`tick=0 viewScale=1 expScale=.5` 与合成 overlay `viewScale=1/.35 exp=.8/.56`；恢复 R82 文件后为 47/0。故 R82 是修复 oracle 契约，不是降低门槛或跳过断言。

R81 的 `HasCollectionDistance` 门控、全飞行 pre-move 公式、零 tick/自动收集生成帧、双窗状态/RNG 与音频 cue 在本席独立 scratch 探针上再跑 **800×600 / 1280×720-Wide 各 29 pass / 0 fail**：自然天空阳光 252 样本、Gold 71、Diamond 76，`preMismatch=formulaMismatch=childMismatch=geomMismatch=hasFalse=0`；双窗逐帧序列 hash 及 RNG/玩法 SIG 同值。R49 双窗各 **117/0**；R74 像素 oracle **262/0**、R105 **51/0**、R60 **71/0**；build、Core、validate、selftest、golden、双静态门禁、capability 全过。未发现新的 production / 机制 / RNG / tick / 音频调用点缺陷。

| 本轮 fresh 实测（HEAD=a6b7153） | 结果 | 判定 / 证据 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug` | exit0；成功生成；223 warnings / **0 error** | PASS；`work/w5-review18-mech-r141/build-sln.log:2-4` |
| Core tests | **1935 passed / 0 failed / 0 skipped** | PASS；`work/w5-review18-mech-r141/core-test.log:4` |
| CoordinateGate / LevelIdGate | **PASS 202 files / PASS 183 files** | PASS；`work/w5-review18-mech-r141/coordinate-gate.log`、`levelid-gate.log` |
| capability `--check` | capability report is current | PASS；`work/w5-review18-mech-r141/capability-check.log` |
| headless `--validate-data` | `levels=50 ... crossIssues=0` | PASS；`work/w5-review18-mech-r141/validate-data.log:11` |
| headless 1-1 selftest | **passes=239 failures=0** | PASS；`work/w5-review18-mech-r141/selftest-1-1.log:1379` |
| save golden | **pass=30 fail=0**，exit0 | PASS；`work/w5-review18-mech-r141/save-golden.log:12` |
| R49W5M1Probe 800×600 | exit0；**117 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len1068 | PASS；`runs/w5rev18mech_r49_800/run.log:257,536,1400` |
| R49W5M1Probe 1280×720 -Wide | exit0；**117 pass / 0 fail**；VALUES 91/0；digest 同 `9C054AD5209480E2` len1068 | PASS；`runs/w5rev18mech_r49_1280/run.log:257,536,1400` |
| **R80CoinRenderProbe 800×600（R82 oracle）** | exit0；**47 checks / 47 pass / 0 fail**；`removedTicks=25 samples=4 gapSamples=1 preMoveSamples=24`；overlay `.800/.560` | **PASS（REVIEW17-MECH-01 关闭）**；`runs/w5rev18mech_r80_800/run.log:188,190,229,231` |
| 独立 scratch 探针 800 / 1280-Wide | 各 **29 pass / 0 fail**；全样本 mismatch=0；双窗 hash/SIG 同 | PASS；`runs/w5rev18mech_p800/run.log`、`runs/w5rev18mech_p1280/run.log` |
| 旧 R74PunctZProbe `--case=all` 800 | **262 checks / 262 pass / 0 fail** | PASS；`work/w5-review18-mech-r141/runs/w5rev18mech_r74_800.log:2783` |
| 旧 R105LimbCoordsProbe `--case=all` 800 | **51 checks / 0 fail** | PASS；`work/w5-review18-mech-r141/runs/w5rev18mech_r105_800.log:176` |
| 旧 R60SunCardProbe 800 | **71 checks / 0 fail** | PASS；`work/w5-review18-mech-r141/runs/w5rev18mech_r60_800.log:397` |

## 1. R82 test-only 修复：源码对照 + fresh A/B（关闭 REVIEW17-MECH-01）

### 1.1 终判 commit 的范围

`git show --stat HEAD`：仅 `docs/W5_M1_R81.md`（+2 指针）、新 `docs/W5_M1_R82.md`、`src/Dev/R80CoinRenderProbe.cs`（+23/−8），没有 production/test 行为改动。HEAD 的 R80 探针 SHA-256=`798140C896DC602AD825D160262DC2C5674988B92B991318B20932469F8681C6`。开工与运行后 `git status --porcelain` 均为空（写入本报告前）。

### 1.2 R82 两处改动与原版语义吻合

- `R80CoinRenderProbe.cs:388-403`：Collected 可见帧按 `HasCollectionDistance` 分两支。`true` 才用 `clamp(CollectionDistance*.05,.5,1)` / `clamp(*.035,.35,1)`；`false`（尚未首次 collected Update 的 gap）期望 `max(.01,c.Scale)` 与 alpha `.35`。这正是 PvZ `Coin.cpp:58,69`（`mCollectionDistance=0, mScale=1`）、`:1047-1054`（Collect 只置标志，不改 scale/距离）、`:775-780`（collected 且 money 的 alpha=`clamp(cd*.035,.35,1)`，cd0→.35）、`:670-689,728-729`（首次 UpdateCollected 先算并保存 pre-move 距离，再写 scale）的语义。
- `:448-450`：合成 collected fixture 同时写 `CollectionDistance` 与 `HasCollectionDistance: collected`，代表已跑首次 collected Update 的 token；非 collected 保持 false。R81 `CoinSprite.Apply:85-92` 真按这个合约分支，所以以前不发 Has 的 fixture 测的是 gap 而非 `.8/.56` post-update token；R82 修正了测试语义。
- 断言仍是同一个 `allFormulaOk` 全扫描，只是增加两支计数与更详细日志；Check 总数不变 47。fresh 日志 `:188,190` 同时报 `gapSamples=1 preMoveSamples=24`，证明确实走过 gap 和 pre-move 两支；`:229` overlay 合成 token 输出 `scale=.800 alpha=.560`。不是跳测/减断言。

### 1.3 本轮新方法：仓库外因果 A/B（同一 HEAD production，只切换 R80 探针版本）

1. 临时在仓库外 scratch 放入 `git show HEAD^:src/Dev/R80CoinRenderProbe.cs`（R81 后、R82 前），编译后跑同一 R80 场景：exit1、**checks=47 pass=45 fail=2**。旧日志 `work/w5-review18-mech-r141/runs/w5rev18mech_r80_old_oracle.log:166`：`tick=0 state=(47,521) dist=0 viewScale=1 expScale=.5`；`:230-233`：overlay `viewAppliedScale=1 expected=.8 / alpha=.35 expected=.56`、`checks47 pass45 fail2`。两条正是 REVIEW17-MECH-01 的 gap 公式与夹具失配，不是新问题。
2. 恢复 main HEAD 的 R80 文件到 scratch（hash 与 main 一致），重建后在主仓正式 runner 再跑：exit0、**47/47/0**。当前日志 `:188,190` 有 gap/preMove 计数，`:229` overlay `.800/.560`。

因此 REVIEW17-MECH-01 的“R81 主修造成旧 R80 oracle 回归”在 `a6b7153` 已由 test-only 对齐关闭；旧 oracle 的两条失败确由 R82 覆盖的契约变化解释，未发现放宽断言、换期望掩盖生产缺陷或引入其他回归。

## 2. 全链 / R81 生产门控独立复验（PASS）

生产源码相对 R81 未改；本席仍 fresh 重跑而非转述上一轮。scratch `work/w5-review17-mech-r141/scratchproj` 的非 bin/obj `src` 与本席终判 HEAD 逐文件 SHA-256 相同（仅额外保留仓库外独立探针文件），并已把 scratch 的 R80 探针同步为 HEAD 的 798140…。独立探针沿用上轮只在 scratch 的 `W5Review17MechProbe.cs`（输出前缀 `R17M`）；本轮未改其断言，在新的 tag/隔离 profile/独立进程中重跑两窗。

- **自然天空阳光**：800 与 Wide 各 3 枚真实收集，latency `[80,85,90]` == 独立期望，`totalSteps=1961`、`sun=125, sunCollectedCount=3`；各 **252** collected 可见样本，`preMismatch=formulaMismatch=hasFalse=geomMismatch=0`，`preGreater=252`，`minScale=.5, minAlpha=.349999994`，seqHash 双窗同为 `6CA1EF89B13DBA5C`；S SIG 双窗同 `tick=3050 bt=1962 tl=10880 ... rng=17669071389286414005 alive=26`。证据 p800/p1280 `run.log:189` 与 S SIG 行。
- **Gold**：71 samples，`preMismatch=formulaMismatch=geomMismatch=hasFalse=0`，`preGreater=71`，seqHash 双窗 `7C4DB27E0138A031`；末可见帧 `preCD=12.0200968`（post=11.4476995）、`AppliedScale=.601004839`、`AppliedAlpha=.420703381`，到账 wallet `0→5`、coins `0→5`、levelCoins `0→1`，恰 1 `coin_collected`。wide parentOffsetX=-133，800=0，scale/alpha 同。`run.log:360` 及 nearby。
- **Diamond**：76 samples，`preMismatch=formulaMismatch=childMismatch=geomMismatch=hasFalse=0`，`lastPre=12.0732307`、post=11.4983072、scale `.603661537` / alpha `.422563076`，双窗 seqHash `93567DA0F09C785D`；child local position/scale/alpha 全匹配，wallet `5→105`、coins `5→105`、levelCoins 不变、diamonds `0→1`，2 chimes（AddCoin 的 launch + Collect 的 click，原版调用点）。`run.log:371`。
- **零 tick gap（手动点击后 `Advance(0.004)` 不产生 tick）**：Gold prior/token scale 1→gap 1、alpha .35，Has=false/CD0；Sun25 1→1/.35；Sun15 保持 prev=.5→gap .5/.35（非 .25）；半成长产阳 `token.Scale=.50000006` → gap same/.35。下一 Step 才 Has=true，用 pre-move CD 写 scale/alpha。双窗逐值同；`p800/p1280 run.log:376-388`。
- **AutoCollect 生成即 Collected 的 gap**：Gold tokenScale1→首帧1/.35；sun25 1/.35；产阳 `.400000006/.349999994`（保留部分成长，不是 1 或 .5）；diamond 1/.35。下一 Step 全 Has=true 并走 pre-move 公式。cue 与到账：Gold 1 cue/+5，sun25 1 cue/+25，产阳 1 cue/+25，diamond 2 chimes；无重复入账。`p800 run.log:390-429` 一带及对应 PASS。
- **自然 AutoCollect 天空阳光**（重新 Boot 5-1 + 真实 UpdateSuns 生成路径）：生成帧 `Collected=true Has=false cd=0 scale=1 opacity=.349999994`，`cue=1`；下一 Step Has=true/CD367.227448/scale1，到账 +25、`SunCollectedCount 0→1`、之后 cue 仍 1（生成时播，不重复）。`p800/p1280 run.log:559-561`。
- **音频调用点**：独立探针 S8 `sun_collected=3` 对应 3 次真实点击；Gold 1 coin_collected；Diamond 2 chimes；AutoCollect Gold/sun/产阳各 1 对应 cue，diamond 2 chimes；均与 source `Coin::PlayCollectSound`/`Collect`/`ScoreCoin` 事件一致（PvZ `Coin.cpp:1386-1396,1167-1187` 等），R82/R81 没有新增/挪动音频调用；未见新 FAIL。

## 3. 旧回归 / 门禁独立实跑

- R74PunctZProbe `--case=all` 800×600 在 scratch（production 同 HEAD）fresh：**262/262/0**（R79 前曾有 260/1，现 R81/R82 仍恢复满绿）。
- R105LimbCoordsProbe `--case=all` 800：**51 checks / 0 failures**。R60SunCardProbe：**71 checks / 0 failures / 0 skipped / windowed=True**。这两项作者 R82 自述未重跑，本席已本会话重跑；未见 R81/R82 回归。
- R49 官方双窗 **117/0 each**：VALUES pass=91、potCount25、cabbageHitHealth230、shield1100、bungeeWaves[5,9]、sky2、releasedDrops1、awardSeed FLOWER_POT、savedLevel42、hasFlowerPot=True；battle digest 两窗同 `9C054AD5209480E2` len1068。R81 gap/AutoCollect 6 条每窗 PASS；未用历史计分。
- save golden `pass=30 fail=0` 为本轮本会话实际执行（需显式传 `-GodotBin` 及 EN/CN 根；首次忘传只报 runner 参数错，未计 FAIL，带参数重跑 exit0）。

## 4. 新方法、未证边界与残余（不写成 PASS）

**本轮换的新角度/方法（gate §0.6）**：① 对 R82 做同 HEAD production 的 oracle-only A/B，既能复现父版本 45/2 又能验证 HEAD 47/0；② 逐行把 R82 两个新分支/夹具映射回 PvZ Coin 初始化、Collect、GetColor、UpdateCollected 四段；③ 新跑了 R82 作者未复跑的 R60/R74/R105 和 golden；④ 用双窗独立进程复验 252/71/76 全飞行样本、手动零 tick 与多种 AutoCollect 生成源。未发现新 FAIL，不能据此虚构新 bug。

边界/未证（不冒充本轮实测）：本轮未跑 5-2..5-10、完整 50 关/整个冒险流程、HD/CN/全屏、真实听感/波形、120/240Hz 整帧长跑或全部历史探针（例如 R102/R108/R113/R114/R175 未重跑）；R80 官方探针按其固定设计仅 800×600，未声称它自身覆盖 wide；wide 的独立 29/0 与 R49 双窗另行覆盖。未做完整存档链/真实用户档（使用隔离 AppData/profile）。以上均不构成本轮机制/音频席的新 FAIL。

## 5. 复现命令 / 证据索引

- 基线：在 `D:\all\项目\PVZGodotZP` 跑 `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly`；`dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build`；`pwsh tools\fidelity\CoordinateGate.ps1`；`pwsh tools\fidelity\LevelIdGate.ps1`；`dotnet run --project tools\capabilities\CapabilityReport.csproj -- --check`；隔离 APPDATA/LOCALAPPDATA/TEMP 后 Godot console `--headless --path . -- --validate-data` 与 `--headless --path . -- --scene=res://src/Scenes/LevelScene.tscn --level=1-1 --selftest --mute`；save golden runner 传 `-GodotBin 'D:\all\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe'`。日志均在 `work/w5-review18-mech-r141/`。
- 官方旧探针（主仓 + 隔离 AppData）：`pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5rev18mech_r80_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R80CoinRenderProbe.tscn -TimeoutSec 600 -NoBuild`（47/0）；同 runner 把 Tag/R49 场景/分辨率换为 `w5rev18mech_r49_800`（117/0）与 `w5rev18mech_r49_1280 -Wide -Resolution 1280x720`（117/0）。
- 独立 scratch 探针：`work\w5-review17-mech-r141\scratchproj\src\Dev\W5Review17MechProbe.cs`（仓库外，前缀 R17M；本轮未改断言），runner `work\r142-review17-mech-scratch.ps1` 以 `w5rev18mech_p800` / `w5rev18mech_p1280 -Wide` 重跑；日志实际在 `D:\all\项目\DSH工作区\runs\w5rev18mech_p800\run.log`、`...\p1280\run.log`（各 29/0）。scratch 的 production `src` 非 bin/obj 逐文件与 HEAD SHA 相同；构建日志 `work/w5-review18-mech-r141/scratch-build.log`。
- 旧回归：`work\r142-review18-mech-extra.ps1` 调 scratch R74/R105/R60，日志 `work/w5-review18-mech-r141/runs/w5rev18mech_r{74,105,60}_800.log`。
- A/B：scratch 临时使用父版本 R80 → `...\runs\w5rev18mech_r80_old_oracle.log`（45/2）；随后恢复 HEAD hash 798140…，`scratch-restored-build.log` exit0；正式 `runs\w5rev18mech_r80_800\run.log` 47/0。

## 6. 最终判定

**第十八轮机制 / 音频席：PASS（0 新 FAIL）。** R82 test-only oracle/fixture 对齐经独立 fresh A/B 与官方 47/0 实证成立，REVIEW17-MECH-01 关闭；R81 的 HasCollectionDistance/pre-move 全链、双窗一致性、音频及既有回归本轮均复验通过。没有发现可定位的新 production、机制、RNG、tick、收集动画或音频调用点问题。