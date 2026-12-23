# W4 独立验证 #5 — 视觉 / 坐标 / 宽屏派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（本席视觉/坐标/宽屏，成员 `w4-review5-visual`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=80c5956fbce083a5b5cd97b50ee2b230ff153ab4`（80c5956，round-4 review 修复后）。开始时 `git status --short` 无本席改动（仅有同轮 peer 的未跟踪机制报告）。**只读**：未改 production/test、未 commit；只在主仓新增本报告；额外脚本、隔离 profile、日志、截图、work-only harness 全在 `D:/all/项目/DSH工作区/work/r5vis*` 与 `runs/r5v_*`。
> 构建：`dotnet build PVZGodotZP.csproj --nologo -v q` → exit 0，**0 errors / 105 warnings**（`work/r5vis-build.log`）。Core 全量 → **1846 passed / 0 failed**（`work/r5vis-core.log`）。CoordinateGate PASS（187 files）/ LevelIdGate PASS（168 files）。
> 口径：`[S]`=本地 PvZ-Portable `work/pvz_research/_src/PvZ-Portable/src`；`[P]`=本席 new tag 实跑/真窗/独立像素或 work-only 实测。未运行原版 exe/录像，不把 `[S]` 称作实机录像。

## 0. 结论（先给 lead）

**不通过（FAIL）。** R4-01 的 Core 状态机修好后，**真实窗口的烧灼视觉明确错误**：头已掉落的普通僵尸进入 `PHASE_ZOMBIE_BURNED` 的 300 tick 里，画面仍是正常配色（源要求纯黑），断头/断臂粒子在烧灼期间冻结，且用户可选僵尸血量读数整段消失。这不是文档自列残项，而是 HEAD 新修 R4-01 引入/遗留的可见回归。

- **R5-V1（产品视觉 FAIL，高）**：R4-01 `PHASE_ZOMBIE_BURNED` 未加黑色颜色覆盖；源 `Zombie.cpp:5684-5689` 要求该 phase 的 body 为 `Color::Black`、禁 additive。真窗 `work/r5vis/burn11_169/r5burn11_169_burned_t12.png` 中仍绿脸棕衣；`IsBurnedPhase=true/counter=288/Sprite.Visible=true`。
- **R5-V2（产品视觉 FAIL，高）**：`ZombieActor.OnSimulationTick` 的 `if (State.IsBurnedPhase) return;` 放在独立肢体/轨道粒子步进之前，导致头/臂掉落后已生成的全局粒子被冻结。真窗 work-only探针：烧灼前 6 tick 粒子 age 1→7 并移动；烧灼后 12 tick 两个粒子都停在 age=7、坐标不变（4:3/16:9 一致）。源里这是 `mApp->AddPvzpParticle` 全球系统，`SetAnimRate(0)` 不冻结它。
- **R5-V3（产品视觉 FAIL，中）**：`IsAlive` 被 R4-01 扩成在 burned phase 为 false；`Actor.SyncHealthOverlay` 用它做显示门，所以开启用户要求的僵尸血量显示后，烧灼展示期 `HealthOverlayVisible` 从 true `70/270` 变 false 空文，而 `Sprite.Visible` 仍 true。
- **仅探针/证据 FAIL（不是产品问题）**：新 seed 424243 抓出 R160 的 19 只固定 clamp 断言（R5-P1）和 HD+新 seed 抓出 R161 的“像素计数不等才算动画”启发式（R5-P2）；R129PoolPreviewProbe 仍双窗 exit1（R5-P3，已过时的 conveyor/chooser 假设，非 HEAD 新回归）。
- **续态**：第四轮过的 R151/R160/R161/R162/R163/R159/R146/R141Fog/R113(dave)/R156 与 R45 均用 new tag、独立 profile 重跑；默认 seed 全绿，R162 新截图已是真 Battle；1-10/3-10 的 cap18 预览由真窗首帧/新 seed/HD 补证，未发现新的预览错位或漏图。R4-02 非本席音频结论；R4-03 只取得 Core/状态证据，缺真实窗口的 MC sled 视觉验收（见 §4）。
- **发布判定**：至少 R5-V1/V2/V3 三个产品视觉 FAIL；按 FIDELITY_GATES §4 打回 R4-01 的视觉层（Core 不用回退）并全量重验。

## 1. 本轮 fresh 运行清单

runner=`work/r142-chooser-rerun.ps1 -Locale en -NoBuild`；800x600 默认，1280x720 加 `-Wide`。全部真窗口（日志有 Windows display、visible 800x600 或 1066x600），每个 tag 独立 APPDATA/profile。

| 新 tag（`runs/<tag>/run.log`） | Scene | 800x600 | 1280x720 -Wide |
|---|---|---:|---:|
| `r5v_151_{43,169}` | R151SplitStarDiggerProbe | 60/0 | 60/0 |
| `r5v_160_{43,169}` | R160World4YetiReplayProbe | 47/0 | 47/0 |
| `r5v_161_{43,169}` | R161RakeProbe | 33/0 | 33/0 |
| `r5v_162_{43,169}` | R162OrdinaryRakeProbe | **14/0** | **14/0** |
| `r5v_163_{43,169}` | R163RakeBobsledProbe | 9/0 | 9/0 |
| `r5v_159_{43,169}` | R159World4Level410Probe | 57/0 | 57/0 |
| `r5v_146_{43,169}` | R146VasebreakerProbe | 54/0 | 54/0 |
| `r5v_fog_{43,169}` | R141FogProbe | 67/0 | 67/0 |
| `r5v_dave_{43,169}` | R113LevelFeelProbe `-Mode dave` | 18/0 | 18/0 |
| `r5v_156_{43,169}` | R156BowlingLayerProbe | 33/0 `zs=7,17,27,37,47` | 33/0 同 |
| `r5v_45_{43,169}` | PreviewRngR45Probe（真窗口） | 80/0，661 previews | 80/0 同 |
| `r5v_129_{43,169}` | R129PoolPreviewProbe | **363/41 exit1** | **363/41 exit1**，见 R5-P3 |

全部上述（除 R129）`META exit=0`、`FAIL` 0 条。R151 DIGEST 两窗除 wide/tag 外相同（tick=1408、spX=200、spMuzzle=61.6、front/back=0、starX=280、diggerX=100、state37）；R141Fog 两窗 digest 原文为 `F4C94990584C30EA` / `680669F1E4DD841E`，摘要字段相同（wide/tag/rootX 除外）。

**R4-P1 R162 fresh PASS**：`r5v_162_{43,169}` 各 14/0；`runs/r5v_162_169/r5v_162_169_ordinary_rake_wave_attract.png` 目检是真 Battle（太阳 150、两张卡、Level 1-1、进度条、row2 草地、耙和 Z_01 均可见），不再是上一轮 Intro 旧帧。`r5v_163_*` 针对 R4-D1 的 snapshot flag guard 9/0；其限制见 §4。

### 1.1 新 seed / HD 矩阵（补第四轮未组合覆盖）

`work/r5vis-runner.ps1` 是主 runner 的 work-only 复制，仅增加 `--seed=` 透传；`-Hd` 用 runner 原有 `--hd=1` 与独立 config。

| tag | 组合 | 结果 |
|---|---|---|
| `r5v_h151_169` | 1280x720 -Wide -Hd -Seed 424243 | **60/0 exit0** |
| `r5v_h163_169` / `r5v_h163_43` | -Hd -Seed 424243 | **9/0** 两窗 |
| `r5v_h162_169` | 1280x720 -Wide -Hd -Seed 424243 | **14/0 exit0** |
| `r5v_h161_43` | 800x600 -Hd -Seed 424243 | **33/0 exit0** |
| `r5v_h161_169` | 1280x720 -Wide -Hd -Seed 424243 | **32/1 exit1，仅探针假阴性 R5-P2**；独立 PIL 证动画在变 |
| `r5v_h160_169` / `r5v_s160_169` | 1280x720 -Wide -Seed 424243，HD/非HD各一 | **46/1 exit1，仅探针固定19断言 R5-P1**；非HD也复现，与HD无关 |

### 1.2 真窗 live capture（R4-D2 cap18 的新增视觉范围）

`work/r5vis/live-capture.ps1`（work-only；真实 LevelScene.tscn、独立 APPDATA、真窗口）用 `--level=… --seed=… --start-tick=4500 --capture-fps=2/3 --capture-seconds=3/4`。起始 tick 4500 是预览街景镜头位；不是从鼠标点完 Dave 的全流程，见限制。

| tag | 800x600 /1280x720 | 日志 true-window 首帧 |
|---|---|---|
| `r5v_live110_43/169` | 默认 seed 20261213 | 两窗 `preview actors=15`；候选129；`runs/r5v_live110_…/frames/frame_0000.png` 目检 15 只（6 普通/5 路障/2 撑杆/2 铁桶），无缺图 |
| `r5v_live310_43/169` | 默认 seed | 两窗 `actors=16`；候选199；`frame_0000.png` 目检 Zamboni/普通/路障/铁桶/泳圈鸭/潜水/海豚等 16 只，Ducky 泳圈可见 |
| `r5v_live110_s242_43` / `r5v_hd110_s242_169` | seed 424243，43 非HD、169 HD | 两窗 `actors=16`；候选141；`frame_0000.png` 可见新 seed 16 只整组（首帧已补拍，非上一张0.5s的镜头转场中段） |
| `r5v_live310_s242_43` / `r5v_hd310_s242_169` | seed 424243，43 非HD、169 HD | 两窗 `actors=17`；候选206；`frame_0000.png` 可见新 seed 17 只；HD 日志 `HD texture mirror root=…hd_texture_pack (validated manifest)`，无缺资源错误 |

1-10/3-10 的 15/16（默认）与16/17（新 seed）均符合源 per-type 公式的合理输出；没有把旧的容量10照搬回产品。4:3 下右侧少数预览轮廓贴/出屏边是源站位（col4/镜头）问题，不能仅凭屏幕 pixel 判错；本席没有源反证，未计 FAIL。HD 1280 两张新 seed 图（`r5v_hd110_s242_169/frames/frame_0000.png`、`r5v_hd310_s242_169/frames/frame_0000.png`）目检清晰度/颜色/层级正常。

## 2. 产品 FAIL 明细（均为 R4-01 真实窗口回归）

### R5-V1（FAIL，高）`PHASE_ZOMBIE_BURNED` body 没有黑色覆盖，仍是正常配色

- **源码 [S]** `work/pvz_research/_src/PvZ-Portable/src/Lawn/Zombie.cpp:5681-5689`：`if (mZombiePhase == PHASE_ZOMBIE_BURNED) { aColorOverride = Color(0,0,0,aFadeAlpha); aExtraAdditiveColor=Black; aEnableExtraAdditiveDraw=false; }`；该分支优先级在 mind-control/chill 之前。`Zombie.cpp:8712-8729` 把 Yeti/`!mHasHead` 等置入同一 `PHASE_ZOMBIE_BURNED` 300tick。
- **实现**：`src/Actors/ActorSimulation.cs:784-790,1187-1198` 用独立 `IsBurnedPhase` 表示 burned phase，但不把 `State.Phase` 改成任何可被颜色分支识别的状态；`src/Presentation/Actors/PlantZombieActors.cs:2631-2649` 的 `ApplyChillColor` mode 只判 `MindControlled`/`ChilledTicks`/`IceTrapTicks`，从不读 `State.IsBurnedPhase`（grep 整个 `src/Presentation` 只有 bobsled 在 `PlantZombieActors.World3R116.cs:171-180` 自己做黑 tint）。所以普通 `!mHasHead` 与 Yeti 走的通用 burned phase **没有对应绘色实现**。
- **真窗复现 [P]**：work-only `R5BurnVisualProbe` 在隔离 HEAD 副本（`work/r5vis/repo`，`git archive` 导出 + 指向原 assets_local 的 junction；非主仓）真实 `LevelScene` 1-1 Battle，1280x720（work-only direct run，见 §7）。选择 Z_01，经普通 `ActorSimulation.ApplyDamage(200, Normal)` 得 `Health=70, HeadDropped=true`，再 `ActorSimulation.ApplyBurn` 得 `IsBurnedPhase=true, BurnedPhaseCounter=300, IsAlive=false, Sprite.Visible=true`；12 次 `rt.Step()` 后 `counter=288`、body `anim_walk` 游标 `1.057837→1.057837`（body 正确停住）。截图 `work/r5vis/burn11_169/r5burn11_169_burned_t12.png` 目检：身体仍是正常绿脸/棕衣/白衬衫，不是源要求纯黑；`work/r5vis/burn11_169/r5burn11_169_headless_control_t0.png` 是烧灼前 70/270 血量、掉头粒子贴脸的同机位对照。HUD 正常显示 Level 1-1，证明不是黑幕/截错帧。
- **日志**：`work/r5vis/burn11_169/run.log`（例如 `R5BURN PASS R4-01 head-dropped Z_01 enters 300-tick burned phase...`、`burn counter decremented 12 ticks detail=counter=288 alive=False`、`R5BURN HEALTH afterBurn visible=False text= spriteVisible=True stateAlive=False`）。
- **影响/修法方向**：烧灼 3 秒是清楚可见的视觉状态，不是内部字段；源把 PHASE_ZOMBIE_BURNED 定义成黑体展示（不生成 charred 尸体）。Presentation 需要在 `ApplyChillColor`/统一颜色优先级里以 `State.IsBurnedPhase`（或等价状态）置 `Color(0,0,0,1)`+Black additive，同时保留 `SetAnimRate(0)` 的 body 保持。不要把 `IsAlive=false` 当作显示“不可见/死亡”的充分条件。

### R5-V2（FAIL，高）R4-01 的 early return 冻结已脱落的头/臂粒子

- **源码 [S]**：`Zombie::ApplyBurn` 8712-8724 只对 body/`aHeadReanim` `SetAnimRate(0)`；断头/断臂来自 `mApp->AddPvzpParticle(...PARTICLE_ZOMBIE_HEAD/ARM...)`（`Zombie.cpp:3549-3586`，臂同类 3836 附近），是全球 particle system，之后每个 board tick 按自己的 age/速度/重力/寿命更新，和 owner 的 `mAnimTime` 无关。`UpdateBurn` 4302-4309 只减 counter，不改这些粒子。
- **实现**：`src/Presentation/Actors/PlantZombieActors.cs:2931-2935` 在 `OnSimulationTick()` 最前 `if (State.IsBurnedPhase) return;`，而真正推进 `_limbParticles`（ManualStep 的 `StepTick()`）的循环在 `:2968-2985`，后面还有轨道粒子 `:2988-2989`。因此冻结的不是只 body，连 detached limb 也被留成 mid-air 静帧。
- **真窗复现 [P]**（同一 work-only harness，无任何 production 改动）：Z_01 掉头后 `ZombieActor.LimbParticles.Count=2`，两者 `ManualStep=true`；`control` 烧灼前 6 tick：粒子 age **1→7**、位置 `(659.20,218.50)→(661.13,221.12)`（1-1 1280 例；4-1 1280 例为 `(659.06,203.39)→(660.44,205.48)`，hp70）。随后 `ApplyBurn`，12 次 `rt.Step()`：**两个粒子均 age=7,7，坐标完全不变**（`R5BURN LIMB burnedAfter12 age=7 pos=(661.126,221.116) beforeBurnAge=7 beforeBurnPos=(661.126,221.116) manual=True count=2 allAges=7,7`）。800x600 的独立 `r5burn43` 也 `age=7 → 7, pos 不变, allAges=7,7`；16:9 `r5burn169b` 同。
- **日志/图**：`work/r5vis/burn11_169/run.log`（1-1 1280，可见草坪）、`work/r5vis/burn169b/run.log`（4-1 1280，hp70）、`work/r5vis/burn43/run.log`（4-1 800）；图 `work/r5vis/burn11_169/r5burn11_169_{headless_control_t0,burned_t12}.png`。4-1 两窗 harness 是 `R5BURN SUMMARY pass=10 fail=1`（唯一失败是 `SOURCE-EXPECTED` 粒子冻结）；1-1 版是 `pass=9 fail=2`（多一条严格 `hp==70` 检查因自然差异70→69而红，烧灼状态/粒子/血显观察均仍成立，非产品问题）。
- **影响/修法方向**：R4-01 “only UpdateBurn runs” 只应停 body/专属头动画，不能停 `mApp` 独立粒子。把 early return 移到独立粒子推进之后，或拆出 burned-phase hold 只包住 body/companions 的 tick 推进；再把 `_limbParticles`/轨道粒子仍逐 tick 调用。

### R5-V3（FAIL，中）可选僵尸血量读数在 burned 300 tick 中消失，但身体仍可见

- **用户口径**：`docs/USER_BUG_LEDGER_W1_W3.md:318`（J15）：血量显示可切，僵尸本体血量以 `270/270` 形式**直接叠在僵尸身体上**；没有“烧灼中不显示”的例外。R4-01 的 burned body 源码上保留原 body 显示 300 tick（只是黑色+静止），不是被删除。
- **实现**：`src/Actors/ActorInstance.cs:502` 的 `IsAlive` 新排除 `IsBurnedPhase`；`src/Presentation/Actors/Actor.cs:303-307` 的 `SyncHealthOverlay` 用 `state.IsAlive` 调 `HealthOverlayRules.ShouldShow`，故 burned 时 label 隐藏。`State.IsAlive` 是逻辑/受击门，拿来当血量 UI 的显示门是 R4-01 的副作用；与源 `IsDeadOrDying` 为 burned 返回 true 也不矛盾，UI 是用户新增层。
- **真窗复现 [P]**：在 work-only harness 开局 `scene.SetZombieHealthDisplayEnabled(true)`。掉头后烧灼前日志 `R5BURN HEALTH beforeBurn visible=True text=70/270`（图 `r5burn11_169_headless_control_t0.png` 中红色 `70/270` 正在身体上）；`ApplyBurn`+12 tick 后 `R5BURN HEALTH afterBurn visible=False text= spriteVisible=True stateAlive=False`（`r5burn11_169_burned_t12.png` 同一僵尸无血量字，身体仍站）。两个分辨率 run 均同（`burn43`、`burn169b`）。
- **修法方向**：展示层血量显示条件改看“仍有可见 body”（例如 `State.IsAlive || State.IsBurnedPhase`），或调整 `IsAlive` 语义避免影响 presentation/health；不能把 3 秒 burned 展示当已死。

## 3. 仅探针/证据 FAIL（不计产品 FAIL，但不能在“连续三遍零新问题”时静默）

### R5-P1 — R160 的 replay preview 断言把默认 seed 的 19 只写成固定值

- **复现**：`pwsh -NoProfile -File work/r5vis-runner.ps1 -Tag r5v_s160_169 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R160World4YetiReplayProbe.tscn -TimeoutSec 300 -NoBuild -Seed 424243` → exit1 `R160 YETI REPLAY SUMMARY ... pass=46 fail=1 seed=424243`。`runs/r5v_s160_169/run.log`：`R160 FAIL replay preview: Capacity18, Yeti x1 + Ducky x1, 19 clamped slots... preview=18/18 yeti=1 ducky=1 entries=[Z_01x6,Z_02x4,Z_03x2,Z_11x1,Z_16x1,Z_17x1,Z_18x1,Z_19x1,Z_20x1]`。`r5v_h160_169`（HD）同样 46/1，同一行。
- **源公式 [S]** `CutScene.cpp:572-590`：每种小怪 `floor(c*capacity/total)` 逐类 clamp[1,c]，**没有全局凑满 capacity 的步骤**。424243 的候选 counts `[115,78,37,10,33,11,18,1]` 总数303、capacity18 → 6+4+2+1+1+1+1+1=17（再 StageHasPool 强制 Ducky=1）合计 **18**；Yeti 候选1强制1，合法。`StreetPreviewInterpreter.cs:147-152` 也按此返回 18；默认 seed20261213 恰好 19 所以旧断言过。
- **file:line**：`src/Dev/R160World4YetiReplayProbe.cs:226-230` 的 `rt.StreetPreview.Count == 19`；不是产品回归。应改为动态按源公式（或对本 seed 期望18）并保留 Yeti/Ducky 各1断言。

### R5-P2 — R161 的 HD+新 seed 右下“m20 != m40”假阴性（动画其实在动）

- **复现**：`pwsh -NoProfile -File work/r5vis-runner.ps1 -Tag r5v_h161_169 -Locale en -Resolution 1280x720 -Wide -Hd -Scene res://src/Dev/R161RakeProbe.tscn -TimeoutSec 300 -NoBuild -Seed 424243` → exit1，`R161 RAKE SUMMARY ... pass=32 fail=1 seed=424243`。`runs/r5v_h161_169/run.log` 唯一 FAIL：`clean pixels ... maskPlace=1247 ... maskedDiff f1=1160 f20=1245 f32=1245 f33=1245 f40=1245`；断言 `R161RakeProbe.cs:366-369` 要求 `m1 != m20 && m20 != m40`。
- **独立复核 [P]**：`work/r5vis/diff_h161.py` 对同 tag 原图 PIL 比较：`r5v_h161_169_rake_anim_f20.png` 与 `..._f40.png` **不同**（不同 SHA256；全图 10662 像素变化，bbox 非空；f32/f33 也互异），所以是相同 covered-pixel 计数巧合、不是插值/帧冻住。`r5v_h161_43` 同 HD+seed 通过 33/0；R4 的非HD默认/seed424242 与 HD默认也通过。
- **file:line**：`src/Dev/R161RakeProbe.cs:366-369` 把“变化像素数不同”当“动画不同”的证据，HD 重采样后不成立。应比较帧字节/hash 或 mask 内逐像素不相等计数而不是只比数量；这是探针假阳性，不是产品 R4-02/RAKE 失败。

### R5-P3 — R129PoolPreviewProbe 双窗 363/41 exit1：旧 probe 把 3-5/3-10 当 chooser

- **复现**：`r5v_129_43`/`r5v_129_169` 均 `R129 SUMMARY pass=363 fail=41 seed=20261213`，exit1，日志 `runs/r5v_129_{43,169}/run.log`。
- **归因（不是产品新错）**：`src/Data/Levels/3-5.json`、`3-10.json` 的 `seedBank.mode` 都是 `conveyor`，本来无交互 chooser；R129 的 `BootChooserAsync` 对每个 `3-*` 都 `AdvanceChooserForTest` 并断言 `rt.Phase==Chooser && ChooserUiPhase==Interactive`，实际 `phase=LawnLay ui=None`，随后在 LawnLay 抓图所以该两关 14/16 个 mask 全0、edge/重开等连锁失败。`R129PoolPreviewProbe.cs:278-295,142-169` 是 test 设计过期。
- 其余唯一非连锁：`3-4 Z_05#7`（Pole Vaulter）在 col4 的杆尖让 `bbox=(612,436)-(799,560)`/169 `(1055,523)-(1279,673)`，`boundaryHits=6/7`；这是 R129 自设“任何 silhouette 都不碰边”的假设，不是门禁/原始行为断言；本席没有源证据说 col4 Pole 是非法站位，且未归因 HEAD 新引入，**不列产品 FAIL**。
- **未核对点/限制**：R4D2 文档 §63 自认“R129 旧期望已更新但未重跑”。更新期望后仍 exit1 说明当前所谓 R129 覆盖不能当绿；要修 probe（3-5/3-10 走 non-chooser intro preview；或仅 legacy capture），并单列/重审边界断言。1-10/3-10 的真实 preview 已由 §1.2 真窗补证，不是产品漏预览。

## 4. 已验续态、修复项与限制

- **R3-V1/V2/V3、R3-V4**：由 R151 60/0 双窗、R160 47/0 双窗、R161 33/0 双窗 fresh 续证；R151 DIGEST 两窗相同（tick1408…state37），R160 默认 seed47/0、R161 默认33/0。R4 后未回退。新增 HD种子 run 中 R151 60/0；R160/R161 的 1 条红只由上述 probe 假阳性，非这些旧修复。
- **R4-P1（R162 真 Battle 截图）PASS**：见 §1；`r5v_162_169_ordinary_rake_wave_attract.png` 目检 HUD+Z_01+耙，不再 Intro；43/169 各14/0，HD+seed424243 也14/0。
- **R4-D2（1-10/3-10 cap18）PASS（视觉可证范围内）**：见 §1.2；1-10 seed默认15/新16，3-10默认16/新17；43/169及1280 HD新seed首帧均可见无缺资源/漏图；R45双窗80/0（661 previews）。未触发 full 20/30 wave E2E。
- **R4-D1 R163**：双窗各9/0；但它仍是反射 FindRakeZombie+合成 flag 的 harness，验证的是 snapshot 条件与真实状态字段；**没有** 3-6/3-7/3-9/3-10 的 Zomboni 造冰→Bobsled 实际滑到 rake 的整段真窗动画。该视觉/交互路径本轮标 UNVERIFIED，不把它当完整 PASS。
- **R4-03 bobsled MC**：全 Core 1846/0 包含其状态/方向/碰撞测试，但本轮未做真实窗口的 MC sled 逐帧图/镜像/层检查；现有 R163 不是移动渲染测试。视觉验收仍 UNVERIFIED，不可由本席签全量 PASS。
- **R4-02**：停声/整队 DieNoLoot 是音频/机制派；`--mute` 下本席仅确认 Core 全量含其测试且未见视觉回归，不作音频结论。
- **Fog/雨/字幕/1-5层**：R141Fog 67/0 两窗（digest 同、copies2 coveredRight≥visible），R15957/0、R113 dave18/0、R15633/0 均续绿；本席未新测长跑/所有 W1–W3 旧探针。

## 5. 新方法（相对第4轮增量）

1. **seed=424243 + HD 组合**的 true-window 矩阵（第四轮只有 HD默认seed 与 非HD seed424242）；新 seed 抓出 R160/R161 两个判断只依赖默认seed/像素计数的脆断言。
2. **真实窗口 work-only R4-01 视觉探针**（不在主仓）：隔离 HEAD 副本，真实 1-1 与4-1 LevelScene Battle、普通伤害掉头→ApplyBurn、对照 detached particle age/位置、body游标、health overlay，4:3/16:9 各一次；抓出 R5-V1/V2/V3。
3. **1-10/3-10 真窗 live首帧**：默认/新seed、800/1280、HD新seed首帧（原来 R4D2 仅40关runner日志审计，未做视觉）；直接看过新增预览的排布、HD纹理、泳圈/海豚/雪橇等。
4. **独立 PIL差分**验证 R161 HD f20/f40，不把 probe 的“像素计数相等”误报为动画冻结。
5. **源码逐分支**核对 R4-01：`ApplyBurn` burned-phase 的源颜色覆盖与 global particle 独立性，与 port `ApplyChillColor`/early return/IsAlive门逐行对照（不只复述作者截图断言）。

## 6. 未证 / 限制 / 证据边界

- 未运行原版 1.0.0.1051 exe 或原版录像；[S] 是 PvZ-Portable 本地 source + 既有 EN 资产，没有新 [O] 反编译。
- R4-01 harness 用 `ActorSimulation.ApplyDamage`/`ApplyBurn` 公共 C# API 在真实 LevelScene Battle 状态里直接触发，未用鼠标走到自然“Chrome bomb 炸掉头后又被火树点燃”的整段输入；但 actor/visual/render 全部真实，且伤害是普通掉头路径。Yeti 走同 `BeginBurnedPhase` 由代码共享推得，未另拍 Yeti burned 真窗图（不另计独立产品条）。
- 全量未重跑：30波/20波自然 E2E、奖励/存档、CN、1920x1080、全屏、其他语言、全 W1–W3 旧探针（R122/R139/R116 等）。未把未跑算 PASS。
- R4-03/R4-D1 的 full-live 动画/交互未证（见§4）；R4-02 不属本席。
- 工作脚本/隔离副本仅位于 `work/r5vis*`；`work/r5vis/repo` 是 `git archive` 出的 work-only 副本（assets_local 用 junction、.godot复制），不是主仓改动；没有 commit。

## 7. 证据索引

- 主仓基线：`git rev-parse HEAD=80c5956fbce083a5b5cd97b50ee2b230ff153ab4`；build/core/静态门禁 `work/r5vis-build.log`、`work/r5vis-core.log`、`work/r5vis-coord.log`、`work/r5vis-levelid.log`。
- fresh 日志：`runs/r5v_{151,160,161,162,163,159,146,fog,dave,156,45,129}_{43,169}/run.log`；HD/seed：`runs/r5v_{h151_169,h160_169,s160_169,h161_169,h161_43,h162_169,h163_169,h163_43}/run.log`。
- R4-01 work-only harness：`work/r5vis/repo/src/Dev/R5BurnVisualProbe.cs`（及 `.tscn`，只在该隔离副本）；运行日志 `work/r5vis/burn11_169/run.log`、`work/r5vis/burn169b/run.log`、`work/r5vis/burn43/run.log`；截图 `work/r5vis/burn11_169/r5burn11_169_{headless_control_t0,burned_t12}.png`。
- R5-P2 独立差分：`work/r5vis/diff_h161.py`；原图 `runs/r5v_h161_169/r5v_h161_169_rake_anim_f{0,1,20,32,33,40}.png`。
- R4-D2 真窗 live：`runs/r5v_live110_{43,169}/frames/frame_0000.png`、`runs/r5v_live310_{43,169}/frames/frame_0000.png`、`runs/r5v_live110_s242_43/frames/frame_0000.png`、`runs/r5v_live310_s242_43/frames/frame_0000.png`、`runs/r5v_hd110_s242_169/frames/frame_0000.png`、`runs/r5v_hd310_s242_169/frames/frame_0000.png`（及各自 `run.log`/`frames.json`，均由 `work/r5vis/live-capture.ps1` 生成；该 helper 仅 work）。
- R162 目检图：`runs/r5v_162_169/r5v_162_169_ordinary_rake_wave_attract.png`；R151/R160/R161 等原图在各 fresh tag 目录。
- 源证据：`work/pvz_research/_src/PvZ-Portable/src/Lawn/Zombie.cpp:3549-3586,3836,4302-4309,4332-4335,5681-5689,8712-8729`；`CutScene.cpp:560-590`；实现文件 `src/Actors/ActorSimulation.cs:745-819,1187-1207`、`src/Actors/ActorInstance.cs:502,515-523`、`src/Presentation/Actors/Actor.cs:226,303-337`、`src/Presentation/Actors/PlantZombieActors.cs:2631-2649,2931-2985`、`src/Dev/{R160World4YetiReplayProbe.cs:226-230,R161RakeProbe.cs:366-369,R129PoolPreviewProbe.cs:142-169,278-295}`。
- 文档：`docs/FIDELITY_GATES.md` §2/§4/§7、`docs/USER_BUG_LEDGER_W1_W3.md` 全 440 行、四轮 `INDEPENDENT_REVIEW{,2,3,4}_VISUAL_R141.md`；相关 `W4_REVIEW4_BURN_DIENOOT_BOBSLED_R164.md`、`R4D2_STREET_PREVIEW_CAPACITY.md`、`VASEBREAKER_R141.md`、`DIGGER_TUNNEL_PARTICLE_R152.md`、`DIGGER_YETI_REVIEW3_R153.md`、`SPLITSTAR_DIGGER_REVIEW_FIX_R151.md`、`W4_LEVEL410_R141.md`、`W4_YETI_REPLAY_R160.md`、`FOG_R141.md`、`W4_INTEGRATION_GATES_R141.md`。

## 8. 给 lead 的最小行动单

1. 保留 R4-01 Core 的 `IsBurnedPhase` 状态机与计数；在 `PlantZombieActors` 修复 burned phase 视觉：黑 tint（`State.IsBurnedPhase` 最高优先级）、独立 limb/track 粒子继续 tick、可选血量 overlay 继续显示。
2. 用真实窗口补 R4-01 的 head-dropped Z_01 + Yeti 烧灼回归（body 黑/静止、头臂粒子继续落下、血显不消失，4:3/16:9 + HD）；我们的 `work/r5vis` harness 可直接作为复现起点，但勿复制进主仓前先改 work-only 调用为正式测试。
3. 修 R160 固定19断言（按源动态/新seed期望18）与 R161 HD 像素计数启发式；修/停用过期 R129 的 conveyor chooser 假设并重算 3-4边界断言；重跑双窗后再交 fresh round。
4. R4-02 由音频/机制席收；R4-03/R4-D1 full-live 渲染/交互覆盖仍欠，附在重验范围。