# W5-M1 第二十轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review20-visual`（第二十轮独立只读；未参与 R49–R83 制作，也未参与前十九轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review20`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`10a290f9ac41c3cdec08398ad40163c83be90c8a`（10a290f，R83 修复）。开工 `git status --porcelain` 为空；本席未改 production/test、未 commit；仓库内只新增本文件。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。
> 环境：Windows 真窗（非 headless）、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、en、800×600 / 1280×720-Wide（另沿用上一轮四窗探针 1024×768 / 1920×1080）；HD=false、非全屏、auto_collect=false。官方 R49 用 lead 的 `work\r142-chooser-rerun.ps1`；新探针用仓库外 `work\w5-review20-visual-r141\run-scratch.ps1`；旧探针用该目录 `run-extra.ps1`（既有 zh-Hans bootstrap profile）。
> 已读：FIDELITY_GATES 全文；USER_BUG_LEDGER §1 K01–K07、§6 V0–V9；WORLD5_SCOPE §0–§2（含 2.0–2.5）、§3.3、§5、§7–§8；W5_M1_R49..R83 各轮报告；前 19 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..19}_{VISUAL,MECH,DATA}_R141.md` 的结论 / FAIL / 复核项；R83 完整 diff（`18cc36b..10a290f`）。

## 0. 结论（先给 lead）

**FAIL（第二十轮视觉 / 坐标 / 宽屏席）— 1 个新 FAIL：`REVIEW20-VIS-01`（低–中；G2 动画状态存续）。**

R83 的两修从视觉 / 呈现侧复验均 **PASS**；官方 R49 双窗 120/0、独立 91 项双窗 91/0、四窗 24 项 24/0、旧探针与门禁全绿。但本席以新方法（读真窗 `ActorSprite.Body` 的 `Speed` / `Cursor`，而不是只读 `ActorInstance.BodyAnimationRateFps`）发现：**被植物覆盖的 FlowerPot，模拟侧 `BodyAnimationRateFps=0` 正确（P1 PASS），但呈现层 `PlayPlantIdle` 把 0 当“未设”回退到 baseFps=12 → `Body.Speed=1.0`，盆的 anim_idle 仍在播放**。原版 `Plant.cpp:495-500` 在有植物覆盆时把 `aPotReanim->mAnimRate = 0.0f`（即冻结）。800 与 1280-Wide 双窗一致：覆盆后 1 次 `Advance(0.01)`，cursor 前进 0.11077；`Engine.TimeScale=1` 20 个真实帧，cursor 前进 3.94290 / 3.97514。这是本轮新发现、在 R83 之前就存在的呈现缺陷（R83 未引入）；按“发现任何一处即打回”，本轮视觉席判 **FAIL**。

| 本轮 fresh 检查（HEAD 10a290f） | 结果 | 证据（未注明均相对 `D:\all\项目\DSH工作区\`） |
| --- | --- | --- |
| `git diff 18cc36b..10a290f` / `git show --stat HEAD` | R83 7 files / 271 insertions / 4 deletions；无未审改动 | §1 |
| sln build（R49 800 runner 内） | exit0；`已成功生成`、0 warnings / 0 errors | `runs\w5rev20vis_r49_800\build.log` |
| 官方 `R49W5M1Probe` 800×600 | exit0；**120 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len=1068 | `runs\w5rev20vis_r49_800\run.log:15,257,535,1547,1554,1567` |
| 官方同探针 1280×720 `-Wide -NoBuild` | exit0；**120 pass / 0 fail**；VALUES 91/0；digest 同上 | `runs\w5rev20vis_r49_1280\run.log:15,257,535,1547,1554,1567` |
| 本轮新探针 `W5Review20VisualProbe` 800×600（最终版 p800b） | **17 pass / 3 fail**；3 fail 全是 `REVIEW20-VIS-01` 的 P2/P3/P3b | `work\runs\w5rev20vis_p800b\run.log:165-173,185,188-191,196-209,211` |
| 同新探针 1280×720 `-Wide`（最终版 p1280b） | **17 pass / 3 fail**；同根因（双窗同值）；R83 视觉检查 PASS | `work\runs\w5rev20vis_p1280b\run.log`（同号行） |
| 独立 `W5Review17VisualProbe` 800×600 / 1280×720 `-Wide` | 各 exit0；**91 pass / 0 fail** | `work\runs\w5rev20vis_p17_800\run.log:945`、`…p17_1280\run.log:945` |
| `W5Review19VisualProbe` 800 / 1024 / 1280-Wide / 1920-Wide | 各 exit0；**24 pass / 0 fail**；四窗 digest 均 `9C054AD5209480E2` | `work\runs\w5rev20vis_p19_{800,1024,1280,1920}\run.log:205`（digest 行四窗一致） |
| 旧 `R105LimbCoordsProbe --case=all` 800 / 1280 / 1920 | exit0；**51/0 ×3** | `work\w5-review20-visual-r141\runs\w5rev20vis_r105_{800,1280,1920}.log:176` |
| 旧 `R74PunctZProbe --case=all` 800 | exit0；**262 checks / 262 pass / 0 fail** | `…\runs\w5rev20vis_r74_800.log:2783` |
| 旧 `R60SunCardProbe` 800 | exit0；**71 / 0 / 0 skipped** | `…\runs\w5rev20vis_r60_800.log:397` |
| 旧 `R80CoinRenderProbe` 800 | exit0；**47 checks / 47 pass / 0 fail** | `…\runs\w5rev20vis_r80_800.log:232` |
| Core tests（`--no-build`） | exit0；**1937 passed / 0 failed / 0 skipped** | `work\w5-review20-visual-r141\core-test.log:4` |
| CoordinateGate / LevelIdGate | exit0；**PASS 202 files / PASS 183 files** | `…\coordinate-gate.log:1`、`…\levelid-gate.log:1` |
| CapabilityReport `--check` | exit0；`capability report is current` | `…\capability-check.log:1` |
| headless `--validate-data`（隔离 APPDATA） | exit0；`levels=50 … crossIssues=0` | `…\validate-data.log:11` |
| headless 1-1 `--selftest --mute` | exit0；**passes=239 failures=0** | `…\selftest-1-1.log:1379` |

## 1. 变更边界与输入真实性

- `HEAD` = `10a290f`（`fix(w5-m1): round-83 — synchronous FlowerPot reroll RNG at plant death; lob uses pre-slope Z gate`）。`git diff --name-only 18cc36b..10a290f`：`docs/W5_M1_R83.md`、`src/Actors/ActorInstance.cs`、`src/Actors/ActorSimulation.cs`、`src/Actors/BattleProjectiles.cs`、`src/Actors/FlowerPotComponent.cs`、`src/Dev/R49W5M1Probe.cs`、`tests/PVZGodotZP.Core.Tests/World5M1CoreTests.cs`，共 271 insertions / 4 deletions。本席没有改 production/test，也没有 commit。
- 独立 scratch：把上一轮仓库外 scratch 复制为本轮 `work\w5-review20-visual-r141\scratchproj` 后，对 `git ls-files src` 的 **1309 个文件逐文件 SHA-256 与主仓 HEAD 比较：mismatch=0 / missing=0**；scratch 额外只有前轮仓库外探针 `W5Review17/18/19VisualProbe` 与本轮新增 `W5Review20VisualProbe.cs/.tscn`（另有 bin/obj 构建产物）。本轮新探针 SHA-256=`12559EC389CE34707603B2822E34BFE4E837BBC5A56666D542A36FB944C15730`。
- 所有新探针/脚本/日志/截图都在仓库外；仓库内只新增本报告。运行前 `git status --porcelain` 为空；写本文件前只见他席未跟踪的 `docs/INDEPENDENT_W5_M1_REVIEW20_{DATA,MECH}_R141.md`（非本席文件）。
- 所有 5-1 运行使用隔离 APPDATA/LOCALAPPDATA/TEMP 与临时 profile；profile 为 level 41、seeds 0..32 + SHOVEL、无 FLOWER_POT。真实窗口由 `DisplayServer.GetName()=Windows`、窗口/截图尺寸校验确认，不是 headless。官方 R49 与新探针 `-Locale en`；旧探针 `run-extra.ps1` 沿用上一轮既有 zh-Hans bootstrap profile，只影响语言。
- 本轮新角度的核心：不只看 `ActorInstance.BodyAnimationRateFps` 这个模拟状态，而是读取活场景里真实 `ActorSprite.Body`（ReanimPlayer）的 `Speed` / `Cursor`，并用 `Engine.TimeScale=1` 的真实渲染帧验证它确实在动；以及用“显示/隐藏 ProjectileLayer”的像素差独立量测 age116 的 Cabbage 到底有没有被画出来。

## 2. REVIEW20-VIS-01 — 被植物覆盖的 FlowerPot 呈现动画没有冻结（新 FAIL）

### 2.1 原版证据

- PvZ `Lawn\Plant.cpp:495-500`（`PlantInitialize` 末段）：`if (mSeedType != SEED_FLOWERPOT && IsOnBoard()) { Plant* aFlowerPot = mBoard->GetFlowerPotAt(mPlantCol, mRow); if (aFlowerPot) mApp->ReanimationGet(aFlowerPot->mBodyReanimID)->mAnimRate = 0.0f; }`。即：任何非 FlowerPot 植物种在盆上时，这个盆的 body reanim 播放速率被置 **0（冻结）**。
- 对应揭除：PvZ `Plant.cpp:4955-4963`（`Plant::Die`）把 `aPotReanim->mAnimRate = RandRangeFloat(10.0f, 15.0f)`；R83 已按此在 `RequestRemove` 同步重掷。

### 2.2 项目实现中的断点（file:line）

- `src\Actors\FlowerPotComponent.cs:47-56`：`covered = context.Host.HasPlantAbovePotAt(...)`；`if (covered) actor.BodyAnimationRateFps = 0f;`。模拟侧写 0 正确（本轮实测 P1 PASS）。
- `src\Presentation\Actors\PlantZombieActors.cs:892-914`（`PlayPlantIdle`，每个 tick 的 `ApplyVisualState` 都会走）：`var fps = State.BodyAnimationRateFps > 0f ? State.BodyAnimationRateFps : baseFps; _idleSpeed = fps / baseFps; Sprite.PlayIdle(_idleSpeed);`。**rate=0 时回退到 baseFps=12**（`Pot.json` `format.fps=12.0`，anim_idle 13 帧），于是 `_idleSpeed=1.0`。
- `src\Presentation\Actors\ActorSprite.cs:748-766`（`PlayBody`）：同一动画已播放时只更新 `Body.Speed`，不重置 cursor；`src\Presentation\Reanim\ReanimPlayer.cs:583-586`：`_Process(delta)` 在 `AutoAdvance=true` 下每帧 `Advance(delta)`（步长 = delta × 定义 fps × Speed）。所以 Speed=1.0 会持续前进。
- 全 `src\Presentation` 中没有 FlowerPot 覆盖态播放速率的特殊分支（搜索 `FlowerPot` 只命中高度偏移/提示），因此这个 0 值在呈现层被静默丢弃。

### 2.3 真实窗口实测（双窗同值）

流程：真实 `LevelScene.tscn` → `_levelId=5-1`、seed=20261213、profile level41 → `SeekTo` 走完 Intro→Chooser（en）→ `ConfirmChooser` → Battle（25 盆）→ 冻结 wave/sky countdown、`Engine.TimeScale=0` 手工 `Step`。`_battleSun=500`、`BattleCards[cabSlot].CooldownTicks=0` 后 **真实 `rt.TryPlant(cabSlot, 1, 1)`**（真实 CARD CABBAGE_PULT，种在预置 P_34 盆上；不是伪造）。取 `bridge._actors[potHandle]` 的 `Sprite.Body`。

| 观测 | 800×600 | 1280×720 Wide |
| --- | --- | --- |
| 未覆盆 control：`BodyAnimationRateFps` / `Body.Speed` | 14.1541309 / 1.1795（=rate/12） | 同 |
| `TryPlant(1,1)` + 1 `rt.Step()`：state rate / `_covered` | 0 / true | 0 / true |
| **呈现 `Sprite.Body.Speed`（应=0）** | **1.0000** | **1.0000** |
| `Body.Advance(0.01)` 前→后 cursor（应不变） | 0 → 0.11077 | 0 → 0.11077 |
| `Engine.TimeScale=1`、20 个真实帧 cursor 前→后（Δ） | 0.11077 → 4.05367（**+3.94290**） | 0.11077 → 4.08591（**+3.97514**） |
| 覆盆期间 `Body.CurrentAnimation` | anim_idle（13f） | anim_idle（13f） |

- 日志：`work\runs\w5rev20vis_p800b\run.log:165-173,185`、`work\runs\w5rev20vis_p1280b\run.log:165-173,185`（P0 control、P1、P2/P3/P3b）。
- 断言原文（两窗同样）：`R20V FAIL P2 … observedSpeed=1.00000 expectedSpeed=0 stateRate=0 baseFps=12.00 anim=anim_idle`；`R20V FAIL P3 … delta=0.11077 stateRate=0 Speed=1.0000`；`R20V FAIL P3b … delta=3.94290 Speed=1.0000`（1280：3.97514）。
- 正常状态（未覆盆）control 的 `Body.Speed=rate/12` 正常，说明“非零 rate 时呈现正确读入”；失效只发生在 rate=0 的分支。
- 截图为真实窗口渲染：`work\runs\w5rev20vis_p1280b\w5rev20vis_p1280b_P_pot_covered.png`（Cabbage-pult 已种在预置盆 (1,1) 上，25 盆/屋顶/HUD 正常）与 `…_P_pot_exposed.png`；800 同名文件在 `work\runs\w5rev20vis_p800b\`。

### 2.4 影响 / 可达性 / 修法方向（只读，不实现）

- **可达**：5-1 正常 Chooser 池含 CABBAGE_PULT 等可种植物，开局 25 个预置盆的任何一盆被种上即触发该路径。本席只实跑了 Cabbage-pult 种在 (1,1) 的一例（真实 TryPlant），但状态逻辑在 `FlowerPotComponent.Tick` 的 covered 分支对任意覆盆植物一致；呈现回退也在通用 `PlayPlantIdle`。
- **可见效果**：盆的 `anim_idle`（13 帧 @12fps）在被植物盖住期间继续循环，而源在此状态是 `mAnimRate=0` 停住。盆大部分被植物遮挡，所以严重度偏“低–中”，但这是 G2 动画状态的明确源语义差（不是坐标/判定差）。
- **为什么前 19 轮没发现**：前轮只验证了模拟态 `BodyAnimationRateFps=0`（R49/R83 等），没有读呈现层 `Body.Speed/Cursor`。代码和 0 值逻辑在 R83 之前已存在，**不是 R83 回归**；R83 的“揭除重掷”只改 rate 的非零分支，并不触及这个回退。
- **修法方向**：让呈现层区分“0=覆盖冻结”与“未设默认”。例如在 `PlayPlantIdle`/`ApplyStateAnimation` 对 `HasComponent("flowerpot")` 且 `State.BodyAnimationRateFps == 0` 设 `_idleSpeed=0`、`Body.Speed=0`（不要重置 cursor）；R83 同步重掷后下一 tick 用 `rate/baseFps` 恢复。注意不能把所有 plant 的 0 都当冻结（其它植物 0 是未设哨兵）。未实现，待修。

## 3. R83 两修 — 视觉 / 呈现侧复验（均 PASS）

### 3.1 REVIEW19-MECH-01 FlowerPot 同步重掷

- 官方 R49 双窗 `R83 REVIEW19-MECH-01 …` 均 PASS（`runs\w5rev20vis_r49_{800,1280}\run.log:1547`）：`coveredRate=0.0000 expectedRate=14.530796 deathRate=14.530796 preHash=F534C7D0556E9548 deathHash=F534CED0556EA12D … delayedSameHash=True delayedSameRate=True`，与 R83 报告逐值一致。
- 本轮新探针 P4/P5（双窗）：真实 Shovel 死亡调用返回当点（未 Step）`rateAtDeath=14.062746`（10..15）、`_covered=false`、RNG `F534C7D0556E9548`；随后 1 个 `rt.Step()` 后 rate 仍 14.062746（无延迟二抽），且**呈现层** `Body.Speed=1.1719 == 14.062746/12`（`p800b:188-191`、`p1280b:188-191`）。即死亡当点状态与可见播放都按新 rate 生效。
- 注：该修复只在“揭除”时把 rate 从 0 改回 10..15；不覆盖上节“覆盖期间 0 未冻结”的独立缺陷。

### 3.2 REVIEW19-MECH-02 Lob pre-slope 门控

- 官方 R49 双窗 `R83 REVIEW19-MECH-02 …` 均 PASS（`…\run.log:1554`）：`age115pre=-37.046528 allow115=False age116pre=-30.691952 age116post=-29.919033 allow116=False hp0=450 hpAt116=450 hpAfter=410 hitAge=117 lastLiveAge=116`。
- 本轮新探针 L1–L5（双窗，真窗渲染）：`age116 PreSlopeZ=-30.6919518`（post Z=-29.9190331）、allow=false、HP 450；**age116 时 projectile 仍在池里且确实被画出**（`LevelProjectileLayer.LastDrawnCount=1`；显隐 ProjectileLayer 的像素差：800 count=687 / 1280 count=994，bbox center 800 (418.0,216.0) → 期望 (418.6,216.9)，1280 (662.0,259.5) → 期望 (662.4,260.5)，均 ≤3px×pxScale）；下一 Step **age117** 命中：HP 450→410、hitAge=117、lob 从池移除，之后 `LastDrawnCount=0`（无晚一 tick 的残影）。两窗的这些数值逐项相同。
- 结论：多出的那 1 tick 不是“不可见却仍致命”的幽灵；画面可见、位置正确、命中在 117。

## 4. 全视觉 / 宽屏回归（fresh，HEAD 10a290f）

- 官方 `R49W5M1Probe` 800×600 与 1280×720-Wide：**各 120 pass / 0 fail**；VALUES 91/0；`R49 DIGEST battle=9C054AD5209480E2 len=1068` 两窗一致；窗口可见尺寸分别 `visible=800x600` / `visible=1066x600`（`:15`）。R81 gap/AutoCollect/full-flight、R83 两条等全部 PASS。800 runner 内的 sln build：0 warning / 0 error。
- 独立 `W5Review17VisualProbe`（第三轮仓库外探针，本轮未改）：800×600、1280×720-Wide **各 91 pass / 0 fail**（`:945`）。
- `W5Review19VisualProbe`（上一轮 4 窗缩放/像素探针，本轮未改）重跑：800 / 1024×768 / 1280×720-Wide / 1920×1080-Wide **各 24 pass / 0 fail**（`:205`）；四窗 `R19V DIGEST hash=9C054AD5209480E2 len=1068`（1024 同一 800 逻辑视口；1280/1920 rootX=133、visible=1066×600；800 rootX=0）。
- 旧探针（fresh）：R105 `--case=all` 800/1280/1920 **51/0 ×3**；R74 `--case=all` 800 **262/262**；R60 800 **71/0/0**；R80 800 **47/47**。均为 exit0。旧探针使用既有 zh-Hans bootstrap，只影响语言，几何/数值断言不变。
- 门禁：Core **1937 passed / 0 failed**；CoordinateGate **PASS 202**；LevelIdGate **PASS 183**；CapabilityReport current；validate-data `levels=50 … crossIssues=0`；1-1 selftest **239/0**。

## 5. 新 FAIL / 残余（诚实边界）

**新 FAIL：1 — `REVIEW20-VIS-01`（§2）。R83 两修视觉侧 PASS。** 除 §2 外，本轮所有 fresh 运行无红；未发现其它可定位的 production 视觉/坐标/宽屏偏差。

**未跑 / 不计 PASS**：
- 5-2..5-10（M1 只开 5-1）；完整冒险 50 关 / 整段录屏 / 真实听感 / HD=true / 全屏 / save golden（其他席）；旧 R102/R108/R113/R114/R122/R129/R139/R175 等未跑。
- 本轮新探针只在 800×600 与 1280×720-Wide 跑；1024×768、1920×1080 只重跑了上一轮的 24 项缩放/像素探针（不含本轮 R83 新断言）。
- `REVIEW20-VIS-01` 只实跑 Cabbage-pult 覆盆一例；同一状态路径对其它植物可推及，但未逐植物实跑；未量测该缺陷在自然录屏中的主观显著度（只给客观 Cursor/Speed 证据）。
- 旧 R80/R74/R60 仅 800；R105 三窗。旧探针使用 zh-Hans profile（官方 R49/新探针为 en）。

## 6. 复现命令与证据索引

```powershell
# 官方 R49 双窗（800 第一次含 sln build）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev20vis_r49_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev20vis_r49_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800 -NoBuild
# 本轮新探针（仓库外 scratch）
pwsh -NoProfile -File ...\work\w5-review20-visual-r141\run-scratch.ps1 -Tag w5rev20vis_p800b -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review20VisualProbe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File ...\run-scratch.ps1 -Tag w5rev20vis_p1280b -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review20VisualProbe.tscn -TimeoutSec 900 -NoBuild
# 上一轮 91 项 / 四窗 24 项（同 run-scratch.ps1，-Scene 分别 W5Review17VisualProbe / W5Review19VisualProbe）
# 旧探针 / 门禁
pwsh -NoProfile -File ...\work\w5-review20-visual-r141\run-old-probes.ps1   # R105×3, R74, R60（R80 单独 run-extra.ps1 -Tag w5rev20vis_r80_800）
pwsh -NoProfile -File ...\work\w5-review20-visual-r141\run-gates.ps1
```

| 证据 | 路径 / 行（相对 `D:\all\项目\DSH工作区\`） |
| --- | --- |
| R49 双窗 summary / VALUES / digest / R83 | `runs\w5rev20vis_r49_800\run.log:15,257,535,1547,1554,1567`；`runs\w5rev20vis_r49_1280\run.log` 同号行 |
| sln build | `runs\w5rev20vis_r49_800\build.log` |
| 新探针 800 / 1280 Wide（最终版） | `work\runs\w5rev20vis_p800b\run.log:164,165-173,185,188-191,196-209,211`；`work\runs\w5rev20vis_p1280b\run.log` 同号行 |
| 新探针早期版本（未含 P3b，仅为迭代记录） | `work\runs\w5rev20vis_p800\run.log:211`、`…p1280\run.log:211`（17 pass / 2 fail） |
| 新探针源码（仓库外） | `work\w5-review20-visual-r141\scratchproj\src\Dev\W5Review20VisualProbe.cs`（SHA-256 `12559EC3…15730`）、`.tscn` |
| 本轮截图 | `work\runs\w5rev20vis_p1280b\w5rev20vis_p1280b_P_pot_covered.png`、`…_P_pot_exposed.png`、`…_L_age116_visible.png`、`…_L_age116_hidden.png`、`…_L_age117_hit.png`（800 同名在 `…p800b\`） |
| 独立 91 项双窗 | `work\runs\w5rev20vis_p17_800\run.log:945`；`work\runs\w5rev20vis_p17_1280\run.log:945` |
| 四窗 24 项 | `work\runs\w5rev20vis_p19_{800,1024,1280,1920}\run.log:205`（digest 四窗 `9C054AD5209480E2`） |
| 旧回归 | `work\w5-review20-visual-r141\runs\w5rev20vis_{r105_800,r105_1280,r105_1920,r74_800,r60_800,r80_800}.log`（行号见 §0 表） |
| 门禁 | `work\w5-review20-visual-r141\{core-test.log:4,coordinate-gate.log:1,levelid-gate.log:1,capability-check.log:1,validate-data.log:11,selftest-1-1.log:1379}` |
| 缺陷源证据 | PvZ `Lawn\Plant.cpp:495-500`（mAnimRate=0）、`:4962`（RandRangeFloat 10..15）；项目 `src\Presentation\Actors\PlantZombieActors.cs:892-914`、`src\Actors\FlowerPotComponent.cs:47-56`、`src\Presentation\Actors\ActorSprite.cs:748-766`、`src\Presentation\Reanim\ReanimPlayer.cs:583-586` |

**最终判定（第二十轮视觉 / 坐标 / 宽屏席）：FAIL — 新 FAIL 1 个：`REVIEW20-VIS-01`（覆盖中的 FlowerPot 呈现 anim_idle 仍以 12fps 播放，未按源 mAnimRate=0 冻结；800/1280 双窗实测 Speed=1.0、20 真实帧 Cursor +3.94/+3.98）。R83 两修的视觉后果双窗 PASS；官方 R49 双窗 120/0、独立 91 项双窗 91/0、四窗 24 项 24/0、旧探针 51/0×3 + 262/0 + 71/0 + 47/0、Core 1937/0、gates PASS、validate 0 问题、1-1 selftest 239/0。**
