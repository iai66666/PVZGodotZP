# W5-M1 第三十二轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-review32-mech`（第三十二轮机制/音频只读席；未参与 R49–R93 制作，也未参与前 31 轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review32`。
> 项目：`D:\all\项目\PVZGodotZP`。审定 HEAD=`2699becdf2f027495b3e53653435b82a7a8ebf8d`（`docs(w5-m1): thirty-first review — all three PASS (2nd consecutive clean after R93)`）。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。
> 本席只读，未改 production/test，未 commit；仓内只新增本文件。同轮 DATA 席的 `INDEPENDENT_W5_M1_REVIEW32_DATA_R141.md` 为另一席位文件，非本席改动。开工 `git status --short` 为空。

## 0. 结论（先给 lead）

**PASS（第三十二轮机制 / 音频席，已执行范围）— 0 个新 FAIL。**

- **快照门**：`git diff --name-status b827921..HEAD` 只有 `docs/INDEPENDENT_W5_M1_REVIEW31_{DATA,MECH,VISUAL}_R141.md` 三个新增；`git diff --check b827921..HEAD` exit0。自第 31 轮审定的 `b827921` 起没有 production/test 改动；第 31 轮通过（及更早 R93 修复审定）的 production 快照即本轮 HEAD 的 production。
- **fresh 基线全绿**：build exit0，0 errors；Core **1953 pass / 0 fail / 0 skipped**；CoordinateGate **PASS 202 files**；LevelIdGate **PASS 183 files**；capability current；`--validate-data` `levels=50 ... crossIssues=0`；1-1 selftest **239 pass / 0 fail**；save golden **30 pass / 0 fail**。
- **官方 R49W5M1Probe fresh 双窗**（新 tag，不引用前轮日志）：800×600 与 1280×720-Wide 各 **144 pass / 0 fail**，VALUES 各 **91 pass / 0 fail**，digest 同为 `9C054AD5209480E2`（len1068）；两窗 R49 R93 SOURCE 均 `comparisons=192 sourceAgeAdvanced=True ... mismatch=0 maxDiff=0`。
- **本轮新方法（不是复述前轮）**：仓外 `W5Review32MechProbe`，新 seed `20261232u`，fresh 5-1 chooser→Battle→真实 25 个预置 `P_34` 花盆；**自然** Z_21（不手改 phase/altitude/target）的加权目标选择、重复目标格排除、完整 phase 时间线、以及 `Audio.CueLog` 中 `grassstep` / `bungee_scream` / `floop` 的 tick/顺序，独立对照 PvZ 源码公式。800×600 与 1280×720-Wide 各 **6 pass / 0 fail**，两窗逐值相同。
- **音频**：`b827921..HEAD` 无 production audio callsite 变化；新 seed 真窗 CueLog 直接验证 Bungee 三条 W5 音频在源规定的三条分支 tick 上各恰好 1 次（grassstep 65 / bungee_scream 202 / floop 753=Grabbing→Rising 当点，此时盆 OnBungeeState=2）。未做听感/波形，不把 `--mute` 探针写成听觉 PASS。

## 1. 已读 / 范围 / 本轮方法

已读：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` §0–§3.1（5-1 的 10 波/flag9/BUNGEE@5,9、25 预置盆、33 卡池、奖励/音乐/天空空投等）；`docs/W5_M1_R49..R93.md` 现有全 29 份的标题/主修/门禁/残余（R49、R50、R93 全文，R52–R92 逐轮读入）；`docs/USER_BUG_LEDGER_W1_W3.md` §2-C 音频、§2-F-4 粒子、§6 V0–V9；前 31 轮 93 份 `INDEPENDENT_W5_M1_REVIEW{,2..31}_{MECH,VISUAL,DATA}_R141.md` 的最终判定/新 FAIL/复核结论逐份抽取（REVIEW30/31 MECH 与关键失败轮详读）。范围遵从 lead：只验 5-1 / W5-M1 与近期改动，不重扫 1-1..4-10 旧全量/旧探针矩阵。

**本轮换的新方法/新证据**：
1. 以审定快照差异为第一门：自 `b827921` 后只有 REVIEW31 docs，不存在未审代码漂移；并在该 exact HEAD 用新目录/新 runner tag 从零跑基线与官方双窗。
2. 前 31 轮（尤其 REVIEW30）的独立真窗集中在 SnowPea 粒子 FadeOut；本轮不重复该场景，改为 **新 seed、自然 Bungee 对预置花盆、完整生命周期 + CueLog**——直接验证以前多轮没有用自然路径覆盖的加权选目标、目标格互斥、以及 Bungee 三条 foley 的精确 tick。
3. 不用制作方 R49 的固定 seed 20261213 断言；新探针独立 seed/profile，真实 chooser 确认后在 Battle 内用 `bridge.PlantInstances`（25 个活 P_34）和 `Audio.CueLog` 读数，独立重算源公式与 tick。

## 2. Fresh 基线（HEAD 2699bec，新日志）

日志均在本轮新目录 `D:\all\项目\DSH工作区\work\w5-review32-mech-r141\`；隔离 APPDATA/LOCALAPPDATA/TMP。

| 检查 | 本轮实测 | 证据（行） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` | exit0；**0 errors / 0 warnings**（增量） | `build.log:3-4` |
| `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo` | **1953 passed / 0 failed / 0 skipped** | `core.log:4` |
| `pwsh tools\fidelity\CoordinateGate.ps1` | **PASS 202 files** | `coordinate-gate.log:1` |
| `pwsh tools\fidelity\LevelIdGate.ps1` | **PASS 183 files** | `levelid-gate.log:1` |
| capability `--check` | exit0，`capability report is current` | `capability-check.log:1` |
| `--validate-data` | exit0，`levels=50 plants=49 zombies=33 waveTable=50 actors=82 ... crossIssues=0` | `validate-data.log:11` |
| 1-1 selftest（headless，隔离） | exit0，**239 pass / 0 fail** | `selftest-1-1.log:1379` |
| `tools\save_golden\run-save-golden.ps1` | **pass=30 fail=0**（既有 KNOWN-REJECT `2-5-whack-loot-r55` 仍仅作 known-reject 记录） | `save-golden.log:32` |
| `git diff --check` | exit0，无输出 | 本轮命令 |

构建命令见 `run-baseline.ps1`；未对任何 production/test 或旧 fixture 写入。

## 3. 官方 R49W5M1Probe fresh 双窗

执行器：`D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1`，`-Scene res://src/Dev/R49W5M1Probe.tscn -Locale en -TimeoutSec 1800`；基线已先做 fresh sln build，因此两条探针均以 `-NoBuild` 运行。两进程均 exit0、timedOut=False。

| 窗口 | 结果 | 关键值 | 日志（`D:\all\项目\DSH工作区\runs\...`） |
| --- | --- | --- | --- |
| 800×600 wide=False | **144 pass / 0 fail**；VALUES **91/0** | digest `9C054AD5209480E2` len1068；R93 SOURCE 192 comparisons，0 mismatch/0 maxDiff；`potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True` | `w5rev32mech_r49_800\run.log:257,535,536,2245,2413`；3082行，SHA256 `4AF2DE7E82FF0BE806C7270E65D89A6F2EDB1FF2B887619A433D25259B99C466` |
| 1280×720 wide=True（visible 1066×600，offset 133） | **144 pass / 0 fail**；VALUES **91/0** | 同 digest/同 len；R93 SOURCE 同值；`potCount=25 ... hasFlowerPot=True` 同值 | `w5rev32mech_r49_1280\run.log:257,535,536,2245,2413`；3079行，SHA256 `8DC6FBFCFA356C241CFA0AF4093150676E26B52F9C6E7E9AD74517249195AAC4` |

两窗 `R49 R93 SOURCE` 原文：`hitSnapCount=4 comparisons=192 sourceAgeAdvanced=True sourceMismatchTicks=0 firstN=-1 maxAlphaDiff=0 scaleMismatchTicks=0 maxScaleDiff=0 posMismatchTicks=0 maxPosDiff=0 countMismatch=False`。官方链覆盖：真实 Intro→Chooser→Battle、33 卡池/25 预置盆、Cabbage lob/bypass shield、自然 Bungee 波 5/9、最终旗波 +200t 天空空投、Grabbing/Rising/释放、冰冻/减速/相位/RNG、Squash、SnowPea puff/trail 的 FadeOut、奖励 FLOWER_POT→Level42、ROOF_CLEANER owned、5-2 pending 等。

另：对本轮与上一轮 800/1280 的 `R49 PASS` 断言名集合做 `Compare-Object`，差异 0（144 条集合相同）；不是引用前轮结果，只是确认断言构图无漂移。

## 4. 本轮新独立探针 — seed 20261232u 自然 Bungee 对预置花盆

源码（仓外）：`work\w5-review32-mech-r141\scratchproj\src\Dev\W5Review32MechProbe.cs`（+`.tscn`；`.cs` SHA256 `7178D3A9351F7CAF998FC753377CBDC3781F3CCA323B9681AEEB6A5A79983876`）。`scratchproj` 为 HEAD 的**未改 production** 副本（`src` 内 production `.cs/.tscn/.json` 与主仓 hash 全等；仅有 build `obj` 差异和本轮 `W5Review32MechProbe.*` 及上轮旧 scratch 的 `W5Review30MechProbe.*`，本 scene 只挂 W5Review32）。runner：`work\w5-review32-mech-r141\run-scratch.ps1`。

日志：`D:\all\项目\DSH工作区\work\runs\w5rev32mech_p800g\run.log`（279 行，SHA256 `8A9839ECB11353B9CF73312477EAFBA07C0DD28CF46C256FDFEF4C0037DAE8EA`）与 `...\w5rev32mech_p1280g\run.log`（277 行，SHA256 `BB5E71B9818C87CCE27C750B0281A91F29D0ED9051AF7D3ACAC69C07B1F09728`）。两窗均 exit0，`R32M SUMMARY pass=6 fail=0`；除 window-state 行（800×600 offset(0,0) / 1280×720 visible1066×600 offset(133,0)）外，全部 R32M 行逐字相同。

### 4.1 setup

- 独立 profile Level41、新 seed `20261232`；真实 5-1 Intro→Chooser→Battle；`ChooserPoolSeedIds.Count=33`、`ChooserRequiredCount=6`。未种任何卡，直接读 `bridge.PlantInstances` 中 25 个活 `P_34`（`pots count=25 first=120,405`）。
- 从零 spawn `Z_21`（`bridge.Spawn`，AiEnabled=true，无强制 phase/altitude/target）。自然 `PickBungeeZombieTarget` 第一抽即选 `(1,0)`：`x=120, alt=3113, phase=4 Diving, top=P_34 pot=True`。25 个活盆格各 weight10000、20 个裸格 weight1；命中盆格符合源加权逻辑。
- 第二只 Bungee 在第一只 targeting `(1,0)` 时立刻 spawn：`first=(1,0) second=(2,2), alt=3066` → 不与已 targeting 格重合，`Board::BungeeIsTargetingCell` 跳过生效；随后将其 `DieNoLoot`，不计它的 cue。

### 4.2 自然 phase 时间线（不手改字段；两窗同值）

| step | 事件 | 实测 | 源公式/期望 |
| ---: | --- | --- | --- |
| 0 | spawn | alt=3113，Diving(4)；target=(1,0)；X=120；target pot=P_34 handle15 | altitude=3000+[0..150]；`GridToPixelX(1)=120` |
| 202 | Diving→DivingScreaming(5) | alt=1497；`bungee_scream` | alt<1500 首次成立：floor((3113-1500)/8)+1=202；alt=1497 |
| 390 | DivingScreaming→AtBottom(6) | alt=0，timer=300，progress=.512000024 | alt<=0 首次：ceil(3113/8)=390；`anim_idle` progress .5+step=.512 |
| 690 | AtBottom→Grabbing(7) | timer=0；盆 OnBungeeState=1；BungeeProjectileLayer=true；targetHandle=15；progress=.0159999989 | 390+300=690；entry GrabStep .016 |
| 753 | Grabbing→Rising(8) | 盆 OnBungeeState=2；`floop`；progress=.0276923068 | 690+63=753；ONCE grab 63 updates 达 1 后在下一 tick 退出并按源升空 |
| 828 | Rising→removed | alt=600；盆 IsAlive=false、OnBungeeState=0；removed=True | lift 后首 tick 才 +8：753+75=828；75×8=600；DieNoLoot 清盆 |

原版对应：`Zombie.cpp:1346-1355` Diving 每 tick -8 后 `BungeeLanding`（`:1294-1298` alt<1500→scream，`:1300-1338` alt<=0→AtBottom timer300）；`:1359-1362` counter<=0→Grabbing；`:1365-1372` body reanim loopCount→`BungeeLiftTarget`+Rising；`:1381-1386` Rising 每 tick +8，>=600 死亡。项目对应：`BungeeComponent.cs:235-312` Tick、`:314-357` StepDiving/Landing、`:359-385` StealTarget/LiftTarget；状态值与上表一致。

### 4.3 音频 CueLog（源分支对照，两窗同值）

`rt.Audio.CueLog` 从 spawn 前 start=1 到结束共 5 条：`names=[grassstep,bungee_scream,zombie_groan,floop]`，`byStep=[grassstep@65,bungee_scream@202,zombie_groan@482,floop@753]`。

- `grassstep@65` = ceil((3113-2596)/8)=65；源 `Zombie.cpp:1350-1353` 在 alt 首次跨过 2596 且无 cargo 时播，恰 1 次。
- `bungee_scream@202`（`screamPhase=5`，`screamAlt=1497`）= floor((3113-1500)/8)+1；源 `:1294-1298` 首次 alt<1500 且 Diving 时播，恰 1 次。
- `floop@753` 与 Grabbing→Rising 的同一 step（`lift=753`、`floopPlantState=2`）；源 `:1252-1274` 先把 `OnBungeeState` 置 RISING_WITH_BUNGEE，再 PlayFoley(FLOOP)，项目 `BungeeComponent.cs:376-385` 同序。
- `zombie_groan@482` 是 Bungee 在 AtBottom 停留期的通用僵尸 groan（Zombie 通用音循环），不是 Bungee 专属第三 cue；本检查的 grassstep/bungee_scream/floop 各恰 1 次且顺序 65<202<753。

### 4.4 本轮探针的 6 条检查（两窗均 PASS）
1. 新 seed 真实 5-1 chooser→battle，33 池/required6，25 个活预置花盆；
2. 自然 `PickBungeeZombieTarget` 选盆格（weight10000）并 Diving alt∈3000..3150、X=GridToPixelX(col)；
3. 第二只 Bungee 不选已被 targeting 的格（(1,0)→(2,2)）；
4. 自然 timeline 与源算术全等（land=ceil(a0/8)=390；AtBottom 300；Grabbing 63；Rising 75 / death=lift+75）；
5. OnBungeeState/layer/targetHandle：Grabbing=1+PROJECTILE+handle15；Rising=2；死亡后0且盆死亡；
6. CueLog 三 W5 专属 cue 各 1 次、tick=期望、floop=lift step。

说明：初版 scratch 探针曾错误假定“唯一栽种的盆是 Bungee 的唯一 weight10000 格”，并把 Rising 误算为 lift+74；按源码修正为“25 个预置盆均 weight10000”（故自然抽中任一盆格都是正确）及“lift 下一 tick 才开始 +8，75 tick 后死亡”。中间 tag 的 FAIL 是 harness 期望错误，不是产品 FAIL；最终 `p800g`/`p1280g` 为无 instrumentation 的 production 副本、6/0。

## 5. 原版对照 / 近期改动只读复核

- **R93 fade 状态机**仍与源对齐（本轮只读重核）：项目 `ParticleEffects.cs:617-663` fade 分支只在 `CrossFadeAge>=CrossFadeTotal` 删除 target，之后继续共享 `UpdateParticle` 主体；`Age>=Duration` 且 `CrossFadeTotal>0` 才 `Age=Duration-1`，fields/position/spin/Animation/Age++ 照常。源 `PvzpParticle.cpp:635-672` 同样与 `:788-829` 每 tick 调用吻合。`:898-907` target fraction/own alpha timeValue 与 R92 保持；`955-996` arm `CrossFadeAge=1` 保持。官方本轮双窗 R93 SOURCE 192 comparisons 零差是 fresh runtime 直接证据。
- **Bungee 目标/生命周期静态对照**：PvZ `Zombie.cpp:1090-1151` 的 source 权重（有植物 weight10000；跳过 grave/dirt/已 targeting/不允许的向日葵/COBCANNON/GRAVEBUSTER）与项目 `BungeeComponent.cs:129-209` 的通用规则一致；`1098` 的 9×6 循环中第 6 行是 DIRT，本项目按 host.RowCount=5，等效。`:1234-1250` Grabbing 的 layer/plant 状态、`:1252-1274` Lift 的 floop/rate、`:1294-1338` Landing 的 state/cargo/pot、`:1350-1353` grassstep、`:1365-1386` Grabbing→Rising 时序均与 `BungeeComponent.cs:235-385` 一致。本轮新 seed 实跑用 `OnBungeeState` 和 CueLog 又验证了关键入口。
- **音频 callsite**：`git diff --name-status b827921..HEAD` 只有三份 REVIEW31 docs，无 audio callsite 改动；R93 只改 ParticleEffects（fade 更新），无 PlayFoley/PlaySample/PlayMusic/StopMusic/Audio 行。官方双窗全程有 `[AUDIO]` music/预览/屋顶 layers 记录且 144/0；新 seed 的 Bungee CueLog 见 §4.3。
- **数据/门禁**：`--validate-data` levels50/crossIssues0；CoordinateGate/LevelIdGate PASS；capability current；未发现近期改动引入的机制或音频新 FAIL。

## 6. 未执行 / 非阻断观察

- `--mute` 真窗只证明 cue 名称/调用路径/RNG/时序，不能替代听感/波形/混音/loop wrap 的听感 PASS；本轮未做音频波形。
- 本轮未重跑 1-1..4-10 旧全量/旧探针矩阵（lead 范围要求），未验 5-2..5-10/Boss/5-5 BungeeBlitz、HD/中文/全屏/1920、录屏；不把未执行项写成 PASS。
- 新独立探针只验 1 个新 seed（20261232u）的 1 个自然 Bungee-on-pot 生命周期；官方 R49 的固定 seed 全链仍覆盖更广；不声称穷举所有 seed/所有边缘轨迹。
- 先前轮次已录的通用口径（如 Bungee lob 矩形用通用 zHeight115、源 `mZombieRect` 94；lob 浮点 X/当前 tick rect）本轮未产生新反例，不作为新 FAIL；未重跑旧 W4 探针。

## 7. 复现命令 / 证据索引

```powershell
pwsh -NoProfile -File 'D:\all\项目\DSH工作区\work\w5-review32-mech-r141\run-baseline.ps1'
pwsh -NoProfile -File 'D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1' -Tag w5rev32mech_r49_800  -Locale en -Resolution 800x600  -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800 -NoBuild
pwsh -NoProfile -File 'D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1' -Tag w5rev32mech_r49_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800 -NoBuild
pwsh -NoProfile -File 'D:\all\项目\DSH工作区\work\w5-review32-mech-r141\run-scratch.ps1' -Tag w5rev32mech_p800g  -Locale en -Resolution 800x600  -TimeoutSec 900
pwsh -NoProfile -File 'D:\all\项目\DSH工作区\work\w5-review32-mech-r141\run-scratch.ps1' -Tag w5rev32mech_p1280g -Locale en -Resolution 1280x720 -Wide -TimeoutSec 900 -NoBuild
```

| 证据 | 位置 / 摘要 |
| --- | --- |
| 快照门 | HEAD `2699becdf2f027495b3e53653435b82a7a8ebf8d`；`b827921..HEAD` 仅 3 份 REVIEW31 docs；`git diff --check` 0 |
| fresh 基线 | `work\w5-review32-mech-r141\{build,core,coordinate-gate,levelid-gate,capability-check,validate-data,selftest-1-1,save-golden}.log`；build 0err、Core1953/0、gates202/183、validate levels50 crossIssues0、selftest239/0、golden30/0 |
| 官方 R49 800 | `runs\w5rev32mech_r49_800\run.log:257,535,536,2245,2413`；144/0、VALUES91/0、digest `9C054AD5209480E2` len1068；SHA256 `4AF2DE7E...99C466` |
| 官方 R49 1280 | `runs\w5rev32mech_r49_1280\run.log:257,535,536,2245,2413`；144/0、VALUES91/0、同 digest；SHA256 `8DC6FBFC...195AAC4` |
| 新独立探针 800 | `work\runs\w5rev32mech_p800g\run.log:163,168,173,174-182,195`；R32M 6/0，seed=20261232，a0=3113，land390/grab690/lift753/death828，cues 65/202/753；SHA256 `8A9839EC...7DAE8EA` |
| 新独立探针 1280 | `work\runs\w5rev32mech_p1280g\run.log` 同号；R32M 6/0、逐值同 800；SHA256 `BB5E71B9...1F09728` |
| 源/项目关键行 | PvZ `Zombie.cpp:1090-1151,1234-1338,1346-1386,1350-1353`、`PvzpParticle.cpp:635-672,788-829,916-944`；项目 `BungeeComponent.cs:129-209,235-385`、`ParticleEffects.cs:617-663,898-907,955-996` |

**最终判定（第三十二轮机制 / 音频席，HEAD 2699bec）：在 lead 指定的 5-1/W5-M1 与近期改动范围内 PASS，0 个新 FAIL。** Fresh 基线全绿，官方 R49 双窗各 144/0、VALUES 91/0、同 digest；本轮新 seed 独立自然 Bungee 生命周期/目标选择/CueLog 探针双窗各 6/0、逐值同，并由 `b827921..HEAD` 的 docs-only 快照门确认自第 31 轮审定起无 production/test 漂移。未执行项已列 UNVERIFIED，不外推为全游戏或完整发布签字。
