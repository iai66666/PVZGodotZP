# W5 M1 第十四轮独立验证 — 机制 / 音频（R141）

> 独立只读验证代理：fresh `w5-review14-mech`（未参与 R49–R76 制作，也未参与前十三轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review14`。
> 项目：`D:\all\项目\PVZGodotZP`；`HEAD=baffadaddd21484d4e106bf698d810baf4c6a8d5`（baffada，R76）。开工 `git status --short` 为空（收尾只有同轮 DATA/VISUAL 两份未跟踪报告）；本席未改 production/test、未 commit，仓库内唯一新增为本文档。
> scratch、独立探针、日志全在仓库外：`work\w5-review14-mech-r141`、`runs\w5rev14mech_*`（DSH 工作区）。runner：`work\r142-review14-mech-scratch.ps1`；lead runner `work\r142-chooser-rerun.ps1`。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。已读 FIDELITY_GATES、USER_BUG_LEDGER、WORLD5_SCOPE、W5_M1_R49/R50/R52/R54/R56/R58/R60/R62/R64/R66/R69/R71/R73/R75/R76，以及 REVIEW13 三席（重点 REVIEW13-MECH/VISUAL 全文）；并读 R75/R76 production diff、`LevelRuntime.Midlevel.cs`、`LevelScene.cs`、`LevelScene.Widescreen.cs`、`SunSprite.cs`、`CoinSprite.cs`、Plant.cpp 的 pot table。
> 环境：Windows 真窗（非 headless）、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、en、800×600 与 1280×720 `-Wide`（可见 1066×600）、无 HD、非全屏。

## 0. 结论（先给 lead）

**FAIL（第十四轮机制 / 音频席）— 找到 1 个新 FAIL：REVIEW14-MECH-01（宽屏收集阳光的缩小/淡出呈现回归；低-中，只影响 wide 呈现，不改玩法状态/到账 tick）。**

R75 对 REVIEW13 的三个 FAIL 的修复本席独立双窗复验均成立；R76 对 R75 引入的“非采集 Sun view Position=0”回归的修复也成立。新的 FAIL 是 R75 宽屏呈现改动的副作用：`SyncSunViews` 把视觉 target(-88,30) 传给 `SunSprite.Apply` 算 scale/alpha，但 `Apply` 的 distance 用的是尚未加呈现偏移的 runtime token X/Y（趋近 45,30）→ 宽屏距离恒 ≥133，scale 永远 1、alpha 永远 1；4:3 的对照在 165 个采集后视图采样里降到了 0.5/0.35。

| 项 | 本轮实测 | 判定 |
| --- | --- | --- |
| REVIEW13-VIS-01 空盆格种植格 ghost 的 `PlantFlowerPotHeightOffset` | 独立真窗双窗：Cabbage ghost 335 == 真实 P_33 sprite 335（原 340），Chomper 225 == P_07 225（原 235）；反射直接测 P_34 自身 26、无盆不偏移 | **PASS / 已关闭** |
| REVIEW13-VIS-02 旧快照 late-fail → Rebuild 后 bridge legacy 泄漏 | 双窗：fallback 后 `rt.PlantsFirstTickOrder=true`、`bridge.PreserveLegacy=false`；真场景旧 Bungee 先于新 Cabbage，cd 10→9 后被抓；捕获写 true；另测 Sun+1 失配与直接 Replay 失败的 finally 回滚 | **PASS / 已关闭** |
| REVIEW13-VIS-03 宽屏 sun 到账 target/时序 | 双窗 runtime target 均 (45,30)/(39,558)；3 枚自然天空阳光采集到账 latency 均 [80,85,90]、final Sun 125、totalSteps 1961、C SIG 两窗逐字相同；R49 双窗各 109/0 | **PASS（玩法等价）** |
| 上轮 R76：R75 引入的 non-collected Sun view Position=0 | 双窗首个天空太阳 viewPos=(411,60)==token(411,60)（wide global=544,60，rootX133） | **PASS / 已关闭** |
| **REVIEW14-MECH-01** | **新 FAIL**：wide collected sun scale/alpha 不缩小不淡出（800 min scale 0.5/min alpha 0.35；1280-Wide min 1/1，165 samples）；`LevelScene.cs:3187/3202-3214` + `SunSprite.cs:51-58` | **FAIL（新增）** |
| 作者 `R49W5M1Probe` 800×600 / 1280×720 | 各 **109 pass / 0 fail**，exit0，`R49 SUMMARY` 在两 log 的 :1382；R49 VIS03 两窗：target (45,30)/(39,558)，collect 591 → arrival 671，latency 80 | PASS（作者探针仍绿） |
| 本轮基线 | build exit0（0 errors 0 warnings）；Core **1934/0**；CoordinateGate **PASS 202 files**；LevelIdGate **PASS 183 files**；capability current；validate-data **levels=50 ... crossIssues=0** | PASS |

**判定：FAIL。** 本轮至少 1 个新 FINDING（REVIEW14-MECH-01）。它不影响 tick/sun/RNG/actor 玩法状态，按门禁字面「宽屏只允许改变渲染内容根偏移与 UI 锚定」和「逐项原版动画/表现」是 R75 新引入的 wide-only 表现回归；若 lead 将其归类为呈现低优先，也要按「发现任何一处即打回」裁决并修。不是前轮三个 FAIL 未关。

## 1. 本轮 fresh 实跑（本席自己跑）

| 检查 | 本轮实测 | 证据 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug --nologo` | exit0，0 errors / 0 warnings（4.27 s） | `work\w5-review14-mech-r141\build.log`；本会话输出 |
| `dotnet test ...Core.Tests --no-build` | exit0，**1934 passed / 0 failed** | `core.log` |
| `tools\fidelity\CoordinateGate.ps1` / `LevelIdGate.ps1` | **PASS 202 files** / **PASS 183 files** | `coordinate-gate.log`、`levelid-gate.log` |
| `CapabilityReport --check` | exit0，capability report is current | `capability-check.log` |
| `godot --headless -- --validate-data` | exit0；`LEVELS OK levels=50 plants=49 zombies=33 ... crossIssues=0` | `validate-data.log`（末行） |
| 作者 `R49W5M1Probe` 800×600 (`w5rev14mech_r49_800`) | exit0，**109 pass / 0 fail**；R49 VALUES pass89 fail0；digest `9C054AD5209480E2` len1068 | `runs\w5rev14mech_r49_800\run.log:1382` |
| 同 1280×720 -Wide -NoBuild (`w5rev14mech_r49_1280`) | exit0，**109 pass / 0 fail**；同 VALUES/同 digest；rootX133 | `runs\w5rev14mech_r49_1280\run.log:1382` |
| 本席独立 scratch 真窗探针 `W5Review14MechProbe` 800×600 | exit0，**17 pass / 0 fail** | `runs\w5rev14mech_p800a\run.log:659` |
| 同独立探针 1280×720 -Wide | exit1，**16 pass / 1 fail**（唯一 fail = REVIEW14-MECH-01 C4） | `runs\w5rev14mech_p1280a\run.log:658-659` |

**未完成/未计入 PASS 的项（诚实边界）**：本席两次 `--scene=LevelScene.tscn --level=1-1 --selftest --mute` 在本轮并发真窗 Godot 占用主仓时均未运行到 `SELFTEST done`（日志停在 1163 byte 启动头；无残留 selftest 进程）；按 lead「立即落盘、不再扩跑」未重试，**不把 selftest 写成 PASS**（历史 239/0 不是本轮实测）。golden 30/30、R175、全屏/HD、听感/波形、5-2..5-10 本轮未跑，不用历史或他席结果冒充本席 PASS。

## 2. R75/R76 三项修复 + R76 回归的独立复验

独立探针源码：`work\w5-review14-mech-r141\scratchproj\src\Dev\W5Review14MechProbe.cs`（scratch `src` 由 HEAD 的 `src` 逐文件镜像，唯一新增是本探针与 `.tscn`；未写主仓）。所有 R14M 数值均由本轮探针实测；不是引用作者 R49 的 check 名称。

### 2.1 REVIEW13-VIS-01 ghost pot — PASS（双窗同值）

- 独立方法 A1：反射调用生产私有 `LevelScene.PlantCursorCellHeightOffset(actorId,gridX,gridY,staticHeight)` 的完整分支（不需要 5-2 选 FLOWER_POT）：`P_33`@(0,2) 0→**−5**；`P_07`@(1,1) 0→**−10**；`P_34`(FLOWER_POT 自己)@(0,2) 26→**26**（不加盆偏移）；无盆格 (9,9) P_33/P_07 均→**0**。800/1280 同值；`runs\...p800a\run.log:174`、`p1280a:174`。源对照 `Plant.cpp:3574-3580` 的 `theSeedType != SEED_FLOWERPOT` 条件与 `Plant.cpp:3486-3535` 的 −5/−10 表一致；`CursorObject.cpp:323` 用 board-aware offset。
- 真卡 hover：真 5-1 → Battle（25 盆），选 CABBAGE_PULT，`_demoPointer=(40,375)`→grid(0,2)，grid ghost 与 held ghost 都可见。**grid.GlobalPosition.Y=335**（boardY=340），`TryPlantSelected(0,2)` 后真实 P_33 ActorSprite globalY=**335**，delta=0（修复前 340 vs 335）。Chomper 指针(120,300)→grid(1,1)：ghost globalY=**225** == 真实 P_07 sprite **225**（修复前 235）。800/1280 同值。`runs\...p800a\run.log:179,182`；`p1280a:179,182`。
- 未发现新问题；本轮没有修改，只复验。

### 2.2 REVIEW13-VIS-02 fallback flag — PASS（双窗 + 直接回滚）

- B0/B1：取旧 `1-1-card-actions-r14`（旧 payload 无 `PlantsFirstTickOrder`），仅改最后 plant action `A=999`（Validate 不检查范围，仍 parse）。写隔离 profile 的 pending-resume 槽，实例化真实 `LevelScene`：`_Ready` 走 `PrepareResumeAtStartup → ReplayMidlevelSnapshot` 失败 → `ClearCurrentLevelResume("invalid-resume")` + `RebuildActorsAndRuntime()`。os 实测 `_resumePrompt=False`、pending=null、槽已清、`Tick=0`、`Phase=Intro`。`p800a\run.log` B1。
- B2（关键修复）：重建后 **`rt.PlantsFirstTickOrder=True`，`bridge.PreserveLegacyInsertionTickOrder=False`**（上一轮是 true/true）；`p800a\run.log:281`、`p1280a:281`。源码对应：`LevelRuntime.cs:128-137` 构造器把复用的 bridge 旗标复位为 `!_plantsFirstTickOrder`（新 runtime 默认 true），`LevelRuntime.Midlevel.cs:193-198` 记录 previous、`:410-419` 的 finally 在 error 路径回滚 `_plantsFirstTickOrder` 与 bridge。
- B3/B4（行为后果）：该 fallback 新局正常到 Battle 后，先 raw spawn 老 Z_21（旧句柄先）再新 P_33（可证 `idxB=0 < idxP=1`），令 `P_33.AttackCooldown=10` 后真实 `rt.Step()`：**cd=9**、`OnBungeeState=1`、`b.BungeeTargetPlantHandle=p.Handle=50`、`b.BungeePhase=7 Grabbing`。即真正 plants-first（上一轮是 cd=10）；`p800a\run.log:308`、`p1280a:308`。fallback 后 `TryCaptureMidlevelSnapshot` 得 `PlantsFirstTickOrder=true` 且 JSON 含字面 `"PlantsFirstTickOrder":true`（B3）。
- B5 另一条 late-fail：旧 `1-1-battle-oldest-r14` 把 `Sun+1` 制造 post-action summary mismatch → 同样 fail-closed rebuild；双窗 `prompt=False tick=0 Intro rtFlag=True bridgeLegacy=False`。
- B6 直接（不 Rebuild）`rt.ReplayMidlevelSnapshot(bad)` 返回 false、errLen 96，`rt.PlantsFirstTickOrder=True`、`bridgeLegacy=False`、`!IsReplayingResume`：验证 R75 新增 finally 回滚在无 rebuild 路径也生效。
- 结论：上一轮 REVIEW13-VIS-02 与 REVIEW13-MECH-01 的泄漏已关闭；未发现新的 flag 路径漏。

### 2.3 REVIEW13-VIS-03 wide sun — PASS（玩法），并复验 R76 修复

- C1：两窗 `rt.SunCollectTarget=(45,30)`、`rt.CoinCollectTarget=(39,558)`；`scene.Position.X=wsOffset.X`（800=0，1280=133），只根偏移；`p800a\run.log:638`、`p1280a:638`。
- C2（R76 回归）：真 5-1 到 Battle 后自然首个天空太阳（spawnWait=590，Id=1，token=(411,60)，value25），`SyncSunViews()` 后 `_sunViews[1].Position=(411,60)`；wide 下 viewPos 仍 (411,60)（GlobalPosition=(544,60)=root133+token），不是 R75 的 (0,0)。两窗 PASS；`p800a\run.log:641-642`、`p1280a:641-642`。见 `LevelScene.cs:3219-3223` 的 else 恢复 `Apply(sun, sunRuntimeTarget)` 注释/代码。
- C3：同 seed、同 Chosen、同「出现即点」3 枚天空阳光（不注入 state）：collect at BattleTick **591/1187/1872**，credit 于 **671/1272/1962** → latency **80/85/90**，每枚等于原版 45,30 公式 expected；final **Sun=125, SunCollectedCount=3, totalSteps=1961**，两窗同值。`C SIG` 两窗逐字同（tick=3050 bt=1962 tl=10880 ... sun125 sunCol3 rng=17669071389286414005 alive=26）。`p800a\run.log:654,656,658(SIG)`、`p1280a:654,656,658`。作者 R49 的 `R49 VIS03` 也双窗 target同 / latencyBattleTicks=80 / collect 591→arrival 671。

### 2.4 REVIEW14-MECH-01（新 FAIL）— 宽屏 collected Sun 的 scale/alpha 不缩小不淡出

**独立证据（同 seed / 同 Chosen / 同 3 次采集时序，只差窗口）**

| 观测 | 800×600 | 1280×720 -Wide |
| --- | ---: | ---: |
| collected sun 后逐 tick 的 `_sunViews[id].Player.Scale.X` 最小值（165 个采样） | **0.5** | **1** |
| 同采样 `Player.Opacity` 最小值 | **0.349999994** | **1** |
| 3 次采集到账 latency / final Sun / totalSteps | [80,85,90] / 125 / 1961 | [80,85,90] / 125 / 1961（玩法仍相同） |
| 本席 Check C4 | PASS（`p800a\run.log:658`） | **FAIL**（`p1280a\run.log:654,658`；summary `:659` 16/1） |

以原版 4:3 为基准（SunSprite.Apply 的既有语义与 800 实测）：collected 太阳在飞近 HUD 时 scale=clamp(distance*.05,0.5,1)、alpha=clamp(distance*.035,0.35,1)；最后一帧可见应有 scale 0.5/alpha 0.35。800 实测量到这一对值。Wide 全程 1/1 → 到 HUD 时**不缩小、不淡出**，然后直接消失。**这是 R75 VIS-03 修复引入的 wide-only 呈现回归**（不是上一轮旧设计：R75 前 runtime target 为 45−133=−88，Apply 拿到的也是 −88，sun.X 也向 −88 走，距离能进收尾区间；R75 只把 runtime 改成 45，却仍把视觉 target 传给 Apply 的 distance）。

**根因（HEAD 当前行）**

- `src\Level\LevelScene.cs:3187` `sunVisualTarget = _runtime.SunCollectTarget + (-sunWideShiftX,0) = (-88,30)`；`:3202-3214` wide collected 分支 `view.Apply(sun, sunVisualTarget); view.Position += (-133*progress,0);` —— Apply 时 Position 仍是 runtime token 的 `(sun.X,sun.Y)`（目标 45,30），要等 Apply 返回之后才加 −133 的呈现偏移。
- `src\Presentation\Actors\SunSprite.cs:51-58`：`Position=(sun.X,sun.Y)`；`distance = Position.DistanceTo(collectTarget)`（这里 collectTarget 是 -88）；`scale=clamp(distance*.05,0.5,1)`、`alpha=clamp(distance*.035,0.35,1)`。Wide 下 sun.X 最终趋近 45，于是 distance→133，两项 clamp 都到 1，永远不进入 0.5/0.35 的收尾带。800 时 collectTarget 是 45，distance 能降到 8 门槛附近，得到 0.5/0.35。
- 同类代码：`LevelScene.cs:3262-3298` 的 `coinVisualTarget` 分支把 `coinVisualTarget=(39-133,558)` 传给 `CoinSprite.Apply`（`CoinSprite.cs:74-80` 同样用 coin.X/Y 对 target 的距离算 scale/alpha）。本席没有单独构造金币采集动线量它，故只标注同源风险，**不计第二条 FAIL**。
- 建议（未改码）：scale/alpha 的距离应基于「同一空间的视觉位置 vs 视觉 target」或直接传 runtime target 45,30 给 Apply 算动画、再加 −133 呈现偏移；Coin 同。补双窗「collected sun 全飞行 min(scale/alpha)」断言（本轮 C4 即复现）。
- 影响/严重度：**wide-only 视觉表现**；本席实测两窗的 tick/Sun/RNG 仅因窗口完全相同（C SIG 同），所以不是玩法时序回归。但 FIDELITY_GATES §0.2/§0.3 与 G3/G6 的「原版动画/表现逐项还原」不允许此偏差，按「发现任何一处→打回」判 FAIL；由 lead 决定按哪档返修。

## 3. 音频 / 其它观察

- R75/R76 production diff 仅 `SunCoin.cs` 常量、`FlowerPotRules.cs` 纯函数、`LevelRuntime*.cs` 旗标、`LevelScene*.cs`、staged probe；**没有 PlayFoley/PlaySample/PlayMusic/StopMusic/RNG cue 调用点改动**。全套本轮真窗 `--mute`，本席只复核了既有 cue/RNG 断言随 R49 109/0 不回归；未做听感/波形/音量。
- 本轮未另找到新的音频机制 FAIL；唯一新 FAIL 是 §2.4 的 wide 呈现回归。
- 自选新方法（不是作者 109 条的复述）：(1) 反射覆盖 pot-helper 的 FLOWER_POT 自卡与无盆分支；(2) 真正让旧快照在 action 和 summary 两条 late-fail 触发 rebuild，并加不 rebuild 的直接 Replay finally 回滚；(3) 对 R76 非采集太阳读 view.Position/GlobalPosition；(4) 对 collected 飞行逐 tick 读 `Player.Scale.X/Opacity` 共 165 个样本做双窗 min A/B（发现新 FAIL）；(5) 用原版 45,30 公式独立算每枚 expected latency 并比双窗 SIG。

## 4. 复现命令 / 证据索引

```powershell
# 本席独立 scratch（src=HEAD 镜像；仅 scratch 有 W5Review14MechProbe.cs/.tscn）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review14-mech-scratch.ps1 -Tag w5rev14mech_p800a -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review14MechProbe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review14-mech-scratch.ps1 -Tag w5rev14mech_p1280a -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review14MechProbe.tscn -TimeoutSec 900 -NoBuild
# 作者 R49 双窗（lead runner）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev14mech_r49_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev14mech_r49_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild
```

- 独立探针结果：`D:\all\项目\DSH工作区\runs\w5rev14mech_p800a\run.log`（:174 A1，:179 A3，:182 A4，:281 B2，:308 B4，:638-659 C/C4/SUMMARY）；`...\w5rev14mech_p1280a\run.log`（同号；:654 minScale=1 minAlpha=1，:658 C4 FAIL，:659 SUMMARY 16/1）。
- 作者 R49：`...\runs\w5rev14mech_r49_800\run.log:1382`、`...\w5rev14mech_r49_1280\run.log:1382`（各 109/0）；`R49 VIS03` 两窗同。
- 工作日志：`work\w5-review14-mech-r141\{build.log,core.log,coordinate-gate.log,levelid-gate.log,capability-check.log,validate-data.log,selftest-1-1.log,scratch-build.log}`。
- 独立探针：`work\w5-review14-mech-r141\scratchproj\src\Dev\W5Review14MechProbe.cs`、`...tscn`；runner `work\r142-review14-mech-scratch.ps1`（scratch 的 `src` 是 HEAD 镜像，仅多此探针）。

## 5. 最终判定

**第十四轮机制 / 音频席：FAIL。** REVIEW13 的三项 FAIL 与 R76 的 Sun view 回归均已独立双窗关闭；但 R75 的宽屏 sun 呈现改动留下 **REVIEW14-MECH-01**：collected Sun 在 1280×720 -Wide 的 scale/alpha 从不进入原版 0.5/0.35 收尾带（165 samples 实测 min 1/1；800 为 0.5/0.35），根因是 `SunSprite.Apply` 用 runtime token vs 视觉 target 的错位距离（`LevelScene.cs:3187,3202-3214` + `SunSprite.cs:51-58`；Coin 有同源路径未单量）。按 FIDELITY_GATES「发现任何一处即打回」需修后再全量独立验证，不能发布。
