# W5-M1 第二十九轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review29-visual`（第二十九轮视觉只读席；未参与 R49–R92 制作，也未参与前二十八轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review29`。
> 项目：`D:/all/项目/PVZGodotZP`。审定基线 HEAD=`6431f06baeb72580af0fd2f1b60c1886a9e82bb9`（`6431f06`，R92 `fix(w5-m1): round-92 — fade-out hit tick target age1/fraction1/49; split target alpha time; remove hit+50`）。开工 `git status --short` 为空；收尾只见本席新增的 `docs/INDEPENDENT_W5_M1_REVIEW29_VISUAL_R141.md` 与另一席未跟踪的 `docs/INDEPENDENT_W5_M1_REVIEW29_MECH_R141.md`（非本席产出）。本席未改 production/test、未 commit。
> 仓外独立探针/日志/截图：`D:/all/项目/DSH工作区/work/w5-review29-visual-r141/` 与 `work/runs/w5rev29vis_*`；官方 R49 日志：`D:/all/项目/DSH工作区/runs/w5rev29vis_r49_*`。
> 原版对照：`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`（下称 PvZ）。
> 已读：`FIDELITY_GATES.md` 全文；`WORLD5_SCOPE.md` §0–§2.2、余节标题与 §5/§8 边界；`W5_M1_R49..R92.md` 各轮标题/结论/修法摘要（R88–R92 全文）；前 28 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..28}_{VISUAL,MECH,DATA}_R141.md` 共 84 份的标题与最终判定（REVIEW28 MECH/VISUAL 全文，REVIEW25–27 关键段）；`git show HEAD` 全 diff。
> 执行边界：只做官方 R49 双窗 fresh、仓外独立 scratch 探针双窗、真实 5-1 窗口/逐 tick 状态/源码核对；未跑 Core/golden/selftest/validate-data/capability/CoordinateGate/LevelIdGate/旧全量探针；未跑 HD/中文/全屏/1024×768/1920×1080/音频（runner `--mute`）。未跑者不计 PASS。

## 0. 结论（先给 lead）

**FAIL（第二十九轮视觉 / 坐标 / 宽屏席，本轮已执行范围）— 1 个新 FAIL `REVIEW29-VIS-01`（中低；G3 逐帧 FadeOut alpha/状态）。**

R92 的 **target 侧**修复目标全部独立成立：命中 tick 不再 Step 源发射器、target 在 arm 即 age=1、fraction=1/49、target 自 alpha timeValue=0；hit+n target age=n+1、fraction=(n+1)/49、targetAlpha 按 n/49；hit+49 target 仍 live 但 alpha=0 不可见；**hit+50 删除 target/Finished（不是 hit+51）**。官方 `R49W5M1Probe` 双窗各 **143 pass / 0 fail**；仓外既有回归探针（仅把旧 R90 期望按 R92 改成 age1 / hit+50）双窗各 **23 pass / 0 fail**；本席新探针 R92 时间线断言（两份 shipped trail 纯态 + 真实 5-1 SNOW_PEA）双窗全部 PASS。

但 R92 之后的 FadeOut 模型仍把**源粒子**冻结：`src/Actors/ParticleEffects.cs:619-640` 的 fade 分支只 `CrossFadeAge++`，在首个 fade Step 把 `TimeValue` 设为 `Age/(D-1)` 后不再递增 `Age`；而原版 `PvzpParticleEmitter::Update` 在 hit+1.. 仍逐 tick 对源粒子调用 `UpdateParticle`（`PvzpParticle.cpp:788-842` 尤其 `:822-829`），源粒子的 `mParticleTimeValue=age/(duration-1)` 继续推进，直到 `age>=duration` 才按 `:641-642` 持在 `duration-1`。target 的 `GetRenderParams`（`:916-945`）递归取源粒子的 from-alpha（position/scale 等同样来自源粒子），所以源侧冻结会让 FadeOut 全程（hit+2..47）的**渲染 alpha 显著偏亮**。

实测（800 与 1280-Wide 逐值相同；详见 §2）：真实 5-1 SNOW_PEA trail 命中时 a0=[9,19,14,4]（D=20），hit+10 项目 alpha=[0.853435,0.178676,0.611672,0.900089]，源公式应为 [0.337979,0.178676,0.178676,0.778372]；**48 帧中 46 帧 alpha 不符（hit+1 与 hit+48 偶然一致），最大绝对差 0.657003**；`TimeValue` 从 hit+2 起与源不同（141/192 粒子-tick 不符，最大差 0.789474）。纯 snowpea_trail seed 0x29a1 与 puff_shroom_trail seed 0x29a2 同现（最大 alpha 差 0.656928 / 0.641044）。这是 R88–R92 FadeOut 模型自 R60 起遗留的源侧简化，并非 R92 新引入；但属于本轮近期改动/5-1 可达范围（SNOW_PEA 在 5-1 选卡池，真卡真盆实测），前 28 轮三席未覆盖该逐帧源侧 aging，按 G3（粒子逐帧 x/y/alpha/scale 必须与源一致）记新 FAIL。R92 的 target 侧修复**不应回滚**。

| 本轮 fresh 检查（HEAD 6431f06） | 结果 | 证据（相对 `D:/all/项目/DSH工作区/`） |
| --- | --- | --- |
| 官方 `R49W5M1Probe` 800×600（内置 solution build） | exit0；**143 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len1068 | `runs/w5rev29vis_r49_800/run.log:14,15,535,536,2240,2243,2411`；`build.log` 0 warning/0 error |
| 官方 `R49W5M1Probe` 1280×720 Wide（同构建 `-NoBuild`） | exit0；**143 pass / 0 fail**；同 VALUES/同 digest；visible=1066x600 window=(1280,720) | `runs/w5rev29vis_r49_1280/run.log:14,15,535,536,2240,2243,2411` |
| 仓外新增 `W5Review29VisualProbe` 800×600 | exit1；**15 pass / 6 fail**（6 fail 全为同一新 FAIL：2 定义纯态×2 断言 + 真实5-1×2 断言）；R92 时间线断言全 PASS | `work/runs/w5rev29vis_p800a/run.log:18-29,177-206,207` |
| 同新增探针 1280×720 Wide | exit1；**15 pass / 6 fail**，逐值同 800（仅窗口/路径/wide 标志行不同） | `work/runs/w5rev29vis_p1280a/run.log:14,207` |
| 仓外既有回归探针（R92 期望适配）800×600 | exit0；**23 pass / 0 fail** | `work/runs/w5rev29vis_reg800/run.log:14,356,357,479` |
| 同回归探针 1280×720 Wide | exit0；**23 pass / 0 fail**，逐值同 800 | `work/runs/w5rev29vis_reg1280/run.log:14,356,357,479` |
| **新 FAIL** | **1：REVIEW29-VIS-01** | §2 |

## 1. R92 修复独立复验（target 侧全部成立）

### 1.1 官方 R49 双窗（fresh）
- `R49 R92 HIT`（两窗逐值同，`:2243`）：`hitTick=136 preHitUpdates=136 updatesAtHit=136 crossFadeAgeAtHit=1 hitAlphaOk=True preVis=4 hitVis=4 hitAlphaMin=0.5085304 crossFades=1 goneTick=186 removedAfterHit=50 updatesAtGone=186`。修前 R90 为 age0 / removed51；R92 的 age1 / removed50 两窗成立。
- `R49 R88 SNOWPEA`（`:2240`）：`step=121 trailCenterShot=(112.93,278.7) trailDur=20 trailFollowCount=135 trailMaxUpdates=185 trailAgeAt20=0 trailGoneTick=186 trailUpdatesGone=186 trailFinished=True trailCrossFades=1`；与 R92 文档的 185/186 相符；puff 行（puffZ=161、puffDrawn=11、puffGoneTick=20）未回归。
- `VALUES`（:535）两窗 `pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；`DIGEST`（:536）两窗 `9C054AD5209480E2 len=1068`。

### 1.2 仓外新探针的 target 时间线（纯态两份 shipped 定义）
`PvzpParticle.cpp:279-314` 的 emitter init Update、`:1200-1232` CrossFade 创建 target、`:743-772` CrossFadeParticle→SpawnParticle、`:635-673` UpdateParticle、`:641-642` 到 duration 才 hold、`:844-851` CrossFadeLerp、`:916-926` 递归 blend，在 R92 的 arm age1 / targetTimeValue=(age-1)/49 上逐项相符：
- `snowpea_trail` seed 0x29a1，14 Steps：live=2，D=20，preUpdates=14；arm `armed=True updatesAtArm=14 cfa=1 cft=50`，`preA=[0.862382352,0.918844998] armA=[0.865190864,0.920501232] armMaxDiff=0`；hit+49 前每 tick live=2、`Updates=14+k`、`CrossFadeAge=k+1`、未 Finished；hit+48 alpha 全部=target 1/49；hit+49 `CrossFadeAge=50`、live=2、`FillRenderItems` 空；hit+50 `Finished=True Updates=64(=14+50) live=0`。
- `puff_shroom_trail` seed 0x29a2，14 Steps：`preA=[0.843948901,0.938535988] armA=[0.847133636,0.939790368] armMaxDiff=0`；同一时间线全通过，hit+50 `Updates=64`、Finished、live=0。
- 注意：以上“R92 时间线 PASS”的 oracle 是**项目冻结源 alpha** 下的 target 侧公式。它只回答 R92 的 target age/fraction/targetAlpha 时间表；不是完整的源式 FadeOut 渲染（源侧见 §2）。

### 1.3 真实 5-1 SNOW_PEA hit（仓外新探针，800/1280 逐值同）
Boot 为真实 `LevelScene.tscn` + fresh profile（无 FLOWER_POT）、真实 Intro→Chooser→Battle（chosen=SNOW_PEA,PEASHOOTER,CABBAGE_PULT,CHOMPER,SPIKEWEED,WALL_NUT）、真实 `TryPlant` 预置盆(0,1)、真实 Z_01 row1；`rt.Step()` + `Actor.SyncVisualFrame()`：
- shot step=121：`proj=(104.93,265.700012)`，`trail=True updates=1`；
- 命中 step=57（迭代下标）：`preHitUpdates=58 updatesAtHit=58 preHitCfa=0 cfaAtHit=1 fadesDelta=1 hitsDelta=1 preLive=4 hitLive=4`；`ages=[9,19,14,4]`、`preTv=[0.421052635,0.947368443,0.684210539,0.157894731]`，`preA=[0.884519875,0.19538033,0.5898844,0.947682977]`、`hitA=[0.886876583,0.211801142,0.598254085,0.948750675]`（hit（n=0）与预公式 `preA+(1-preA)/49` 的 maxDiff=0）；
- 后续：`removedAfter=50 updAtGone=108(=58+50) finAtGone=True liveAtGone=0`；hit+1..49 `Updates=58+k`、`CrossFadeAge=k+1`、未 Finished；hit+48 alpha 全=1/49；hit+49 live>0 但无 render item；hit+50 从 `rt.ProjectileTrails` 移除且 `Finished=True`。
- 两窗 `window-state`：800 window=800x600 visible=800x600 offset=(0,0)；1280 window=1280x720 visible=1066x600 offset=(133,0)；scene root `Position.X=0/133` 仅呈现偏移，所有粒子/时间/alpha 数值逐值相同（仅窗口/S/C0/capture 行不同）。

## 2. 新 FAIL：REVIEW29-VIS-01（中低；G3；FadeOut 源粒子未继续 aging）

### 2.1 源：crossfade 开始后源粒子仍被 UpdateParticle 每 tick 推进
1. `Board::Update`（PvZ `Lawn/Board.cpp:5760`）在 tick 前段 `mApp->mEffectSystem->Update()`；`EffectSystem::Update`（`PvzpLib/EffectSystem.cpp:101-105`）对每个 `!mIsAttachment` 的 particle system 调 `Update()`。
2. 命中时 `Projectile::Die`（`Lawn/Projectile.cpp:1154-1166`）先 `AttachmentCrossFade`（:1160）再 `AttachmentDetach`（:1161）；`Attachment::Detach`（`PvzpLib/Attachment.cpp:524-547`，particle 分支 :538-545）把源 particle system 的 `mIsAttachment` 置 false。`AttachmentUpdateAndMove`（:727-738）因 ID 已 NULL 本 tick return。故源 emitter 从 **hit+1** 起被 `EffectSystem::Update` 每 tick 正常更新（这就是 R90/R92 的“hit tick 不 Step、hit+1.. 每 tick 一步”）。
3. `PvzpParticleEmitter::Update`（`PvzpLib/PvzpParticle.cpp:788-842`）：先 `mSystemAge++`；遍历 `mParticleList` 调 `UpdateParticle(aParticle)`（:822-829）；之后 spawn（FadeOut 的 spawnRate=0，且源 emitter 的 `mCrossFadeEmitterID` 让 UpdateSpawning 读 target 的 spawn 数据）。源 emitter 的 countdown 到 0 只是 `aDie`，不删除仍在跨渐变的粒子（`DeleteNonCrossFading` 只删 `mCrossFadeDuration<=0`，:832-840）。
4. `UpdateParticle`（`:635-673`）：源粒子被 `CrossFadeParticle` 设了 `mCrossFadeDuration=50`（`CrossFadeEmitter` :1175-1198；`CrossFadeParticle` :743-772）。在 `mParticleAge < mParticleDuration` 时它照常：`:650` 计算 `mParticleTimeValue = mParticleAge/(mParticleDuration-1)`，`:651-668` 用该 timeValue 更新 particle fields/velocity/spin/animation，`:670` `mParticleAge++`。只有**到达自然时长后** `:637-642` 的 `else if (theParticle->mCrossFadeDuration > 0)` 才把 age 持在 `duration-1`（并把 timeValue 算为 1）。**跨渐变一开始并不会冻结源粒子。**
5. target 的渲染 `GetRenderParams`（`:853-946`）：`aCrossFadeParticle = theParticle->mCrossFadeParticleID` 指向源粒子；`:920` 递归 `GetRenderParams(aCrossFadeParticle, &aCrossFadeParams)`；`:922` `aFraction = target.mParticleAge/(source.mCrossFadeDuration-1)`；`:926` `CrossFadeLerp(sourceAlpha, targetAlpha, ..., fraction)`（`:844-851`）。因此 from-alpha（以及 source 的 position/scale/stretch/spin 等参数）随源粒子 timeValue 每 tick 变化；源发射器的 Update 正是让这些 from 参数继续演化的来源。

### 2.2 项目断点（R92 只在 target 侧对了）
- `src/Actors/ParticleEffects.cs:619-640`：`if (p.CrossFadeTotal > 0)` 分支只 `p.CrossFadeAge++`（:627），`:628` `p.TimeValue = p.Age/(D-1)`，此分支**没有 `p.Age++`**，也没有像源 `:650-670` 那样每 tick 先用当前 age 算 timeValue 再 age++。于是 hit tick 的 `p.TimeValue=(a0-1)/(D-1)` 在 hit+1 变成 `a0/(D-1)`（与源 hit+1 相符），但 hit+2 起仍是 `a0/(D-1)`，而源应是 `(a0+n-1)/(D-1)`（直到 `min(a0+n,D-1)`）。实测首次不符正是 hit+2（见 §2.3）。
- 该分支 `:630-633` 用冻结的 `TimeValue` 调 `UpdateParticleField`，`p.X += p.VX; p.Y += p.VY`；所以雪晶的 FIELD_POSITION x（`snowpea_trail` / `puff_shroom_trail` 的粒子场 type6 0→20 ease-out）也不再随源 timeValue 推进（源每 tick `Evaluate(timeValue)-Evaluate(lastTimeValue)`，`PvzpParticle.cpp:650-653`；`field.X` 在源数据 0→20）。
- `FillRenderItems` `:901-915`：`:904` 的 `alpha = ReadParticleTrack(e,p,Alpha)`（源粒子当前/冻结 timeValue 的 alpha）被 `:914` `alpha += (targetAlpha-alpha)*fraction` 当作 from。target 的 `:910-913`（R92）公式本身正确；错的是 from 侧用了冻结的 `p.TimeValue`/alpha。
- `:621-624` 注释称“the source particle is held on its current frame ... Motion continues from the current field values. No natural lifetime expiry while fading”，与源不符：源只在 age≥duration 时 hold；age<duration 时照常 age/timeValue/field 推进。
- 这不是 R92 新引入：fade 分支自 R60 起如此，R92 只把 target age/fraction/target alpha 拆开。R88–R90 的断言只看 hit tick/总时长，R92 Core 只在 n=48（fraction=1，alpha 由 target 单独决定）验证了中间 alpha，因此 1..47 的 from-alpha 从未被覆盖。

### 2.3 源公式与实测（800×600 与 1280×720-Wide 逐值同）
源 oracle（本席独立推导，探针直接调用 shipped `ParticleTrackDefinition.Evaluate`；这些 trail 的 SystemAlpha/SystemBrightness/ParticleBrightness 均未 set 且 default=1，FadeOut ParticleAlpha 节点 lo==hi，故 interp 选择不影响 alpha）：
- 设 hit tick 源粒子 age=a0（项目 p.Age），D=20，hit+n 源 age 推进为 `a0+n`（到 D 后持 D-1）；源 timeValue `tvSrc(n)=(min(a0+n,D)-1)/(D-1)`；源 alpha `S(n)=main.ParticleAlpha.Evaluate(tvSrc(n), interp)`；target timeValue `n/49`，target alpha `T(n)=fade.ParticleAlpha.Evaluate(min(1,n/49))`；fraction `f(n)=(n+1)/49`；`alphaSrc(n)=S(n)+(T(n)-S(n))*f(n)`，n=0..48（n=49 时 T=0，源与项目都不可见）。
- 项目当前：`S_port=main.ParticleAlpha.Evaluate(a0/19, interp)` 对 n≥1 固定；`alphaPort(n)=S_port+(T(n)-S_port)*f(n)`。n=1 两者相同（项目首个 fade Step 的 `p.TimeValue=a0/19` 恰与源 hit+1 的 `(a0+1-1)/19` 一致）；n=2..47 不同；n=48 f=1 两者都=T=1/49（故恰好相同）；n=49/50 都不可见/删除。

**纯态（两份 shipped 定义；14 Steps 后 arm）**
- `snowpea_trail` seed 0x29a1：a0=[10,5]、D=20、tv0=[0.473684222,0.210526317]。`TvMismatches=94/96`（ticks=48，first=hit+2，maxAbsTvDiff=0.736842）；`AlphaMismatchTicks=46/48`（first=hit+2，maxAbsAlphaDiff=0.656928）。hit+10 逐粒子：i0 `tvPort=0.526315808 tvSrc=1 alphaPort=0.835603654 alphaSrc=0.178675547 d=0.656928122`；i1 `tvPort=0.263157904 tvSrc=0.736842096 alphaPort=0.875515103 alphaSrc=0.733907938 d=0.141607165`。
- `puff_shroom_trail` seed 0x29a2：同 a0=[10,5]、同 tv；`AlphaMismatchTicks=46/48`，maxAbsAlphaDiff=0.641044；hit+10：i0 `alphaPort=0.81971997 alphaSrc=0.178675547 d=0.641044438`；i1 `alphaPort=0.894603252 alphaSrc=0.787354887 d=0.107248366`。

**真实 fresh 5-1 SNOW_PEA（a0=[9,19,14,4]，D=20）**
- `C4`：`particleTicksMismatch=141/192 ticksWithMismatch=47 firstTick=hit+2 maxAbsTvDiff=0.789474`（a0=19 的粒子 hit 时已 tv=1，源/项目全程相同；其余 3 颗贡献 3×47=141）。
- `C5`：`mismatchTicks=46/48 firstTick=hit+2 maxAbsAlphaDiff=0.657003`（n=1、n=48 相符）。hit+10 逐粒子：
  - i0（a0=9）：`tvPort=0.473684222 tvSrc=0.947368443 aPort=0.853435278 aSrc=0.337979078 d=0.5154562`；
  - i1（a0=19）：`tvPort=1 tvSrc=1 aPort=0.178675547 aSrc=0.178675547 d=0`；
  - i2（a0=14）：`tvPort=0.736842096 tvSrc=1 aPort=0.611671686 aSrc=0.178675547 d=0.432996154`；
  - i3（a0=4）：`tvPort=0.210526317 tvSrc=0.684210539 aPort=0.900089204 aSrc=0.77837199 d=0.121717215`。
- 实际查看 1280×720 `w5rev29vis_p1280a_hit_plus10.png`（SHA256 前16 `841B46F494640CFB`，1193882 B）：屋顶 5-1 真窗、被命中 Z_01 row1、枪口雪晶仍明显可见（对应项目 alpha 0.85/0.61/0.90 等）；源同刻应已降到 0.34/0.18/0.78。截图仅作真窗佐证，判定以逐 tick 数值 + 源码为据。

### 2.4 影响 / 严重度 / 修法方向（只读建议）
- **影响**：每次 SNOW_PEA（以及共用模型的 PUFF）trail 命中/过期后 FadeOut 的 50 tick 内，hit+2..47 的源粒子 alpha 仍停在 hit+1 的取值（偏亮、偏久），而非按源先随自然时长淡出/到 0；同时 FIELD_POSITION/scale 等源侧演化因 timeValue 冻结而缺失。无 gameplay/RNG/伤害/碰撞/音频影响；pure 与真实 5-1 双窗一致。G3 要求粒子逐帧 x/y/alpha/scale 与源一致，故记 FAIL（中低）。
- **修法方向**：保留 R92 的 target 侧（CrossFadeAge 起始1、fraction=age/(total-1)、targetTimeValue=(age-1)/(total-1)、hit+50 删除）。在 fade 分支里让源粒子按 `PvzpParticle.cpp:650-670` 继续：每 tick 先以当前 `p.Age` 算 `p.TimeValue`（`age/(D-1)`），再 `p.Age++`；当 `p.Age>=D` 时按 `:641-642` 置 `p.Age=D-1`（于是 timeValue=1，源 alpha 0）并保持；不要用“crossfade 期间 return false”提前代替自然时长 hold（target 删除仍由 `CrossFadeAge>=CrossFadeTotal` 控制）。用推进后的 timeValue 做 fields 更新与 `FillRenderItems` 的 from-alpha；`LastTimeValue` 应设为上一 tick 的 timeValue。修后需同步 R92 Core 断言（n=1..47 的源式 alpha）并保留官方 R49 的 target 行。
- **不是回滚 R92**：简单回滚会把 target age/fraction/删除时点改错（REVIEW28-MECH-01）。

## 3. 覆盖边界 / 未验证（不得算 PASS）
- 未跑 Core/golden/selftest/validate-data/capability/CoordinateGate/LevelIdGate（本席视觉席，本轮按新范围只保留必要官方 R49 双窗 + 仓外独立探针；不引用他人门禁作为本席 PASS）。
- 未跑 HD=true、全屏、中文、1024×768、1920×1080、其它种子长跑、录屏、像素 alpha 差分、音频（`--mute`）。
- 未跑 5-2..5-10/Boss/5-5 Blitz；本轮只覆盖 5-1/W5-M1 近期改动。官方 R49 的 143 项覆盖了其既有断言（R49..R92 各项）；不等同于全游戏/全模式全视觉。
- 未实测 Puff 夜间真窗命中（纯态覆盖 `puff_shroom_trail` shipped 定义；真实 hit 用 5-1 SNOW_PEA；两者共用同一 fade 分支）。
- 未逐一重跑旧 R105/R74/R80/R92/R120/R139/R151 等专项；只复跑本席适配的 review28 回归探针 23 项×2。
- 未构造 `owner is null` 的独立 runtime 路径；新 FAIL 在真实 SNOW_PEA hit 与纯态两定义上成立，代码上与 owner-null 情形共用同一 `UpdateParticle` fade 分支。

## 4. 复现命令与证据索引

```powershell
# 官方 R49 双窗（800 含 solution build；1280 same build -NoBuild）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev29vis_r49_800  -Locale en -Resolution 800x600  -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev29vis_r49_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800 -NoBuild
# 仓外新探针双窗（p800a 负责 scratch build；p1280a -NoBuild）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review29-visual-r141\run-scratch.ps1 -Tag w5rev29vis_p800a  -Locale en -Resolution 800x600  -Scene res://src/Dev/W5Review29VisualProbe.tscn -TimeoutSec 900
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review29-visual-r141\run-scratch.ps1 -Tag w5rev29vis_p1280a -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review29VisualProbe.tscn -TimeoutSec 900 -NoBuild
# 仓外既有回归探针（本席仅在 scratch 把旧 R90 期望 age0/removed51 改为 R92 的 age1/removed50）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review29-visual-r141\run-scratch.ps1 -Tag w5rev29vis_reg800  -Locale en -Resolution 800x600  -Scene res://src/Dev/W5Review29RegressionProbe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review29-visual-r141\run-scratch.ps1 -Tag w5rev29vis_reg1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review29RegressionProbe.tscn -TimeoutSec 600 -NoBuild
```

| 证据 | 路径 / 行 / SHA256（相对 D:/all/项目/DSH工作区/） |
| --- | --- |
| 官方 R49 800 log | `runs/w5rev29vis_r49_800/run.log` SHA256 `C55F41975875D0A0FBE4108BB2138FAD81502DA179B56EE898EDD19B395E5840`（427965 B）；window :14-15、VALUES :535、DIGEST :536、R88 :2240、R92 :2243、SUMMARY :2411 |
| 官方 R49 1280 Wide log | `runs/w5rev29vis_r49_1280/run.log` SHA256 `96B6BD7392A3225762B84C710799A5DF6CC62DBB3A1C692F9D69F3559A7634D9`（428304 B）；:15 visible=1066x600 window=(1280,720)；:535/:536/:2240/:2243/:2411 同号 |
| 官方 build | `runs/w5rev29vis_r49_800/build.log` SHA256 `CA9F59149917784AC2373FBF1C9F4999DF8323A8A8740F8797789868560E10F9`；已成功生成 0 warning/0 error 05.16s |
| 新探针 800 log | `work/runs/w5rev29vis_p800a/run.log` SHA256 `DA990158FC532E93B7C8BE966C4387D63687ADA518F63B4028901306673CBAC5`（44327 B，295 行）；纯态 :18-29、真实5-1 :177-206、SUMMARY :207 |
| 新探针 1280 Wide log | `work/runs/w5rev29vis_p1280a/run.log` SHA256 `70B3CCCC160CFED47243675FBCB5013F46CE17910E9DBDD36C0F791A1006D0FD`（44395 B）；window :14、C2 :187、C3 :204、C4 :205、C5 :206、SUMMARY :207 |
| 回归探针 800/1280 log | `work/runs/w5rev29vis_reg800/run.log` SHA256 `67D7BC91D5B5E87AD23A67D6155BCA728D7647EBA816A47EE7D5D7928FD29309`；`work/runs/w5rev29vis_reg1280/run.log` SHA256 `158F4808FEB98B9579BA415B1A8DB0897111CBD03B433DB747EA8DAA08A90409`；两窗 :356 C2、:357 C3、:479 SUMMARY 23/0 |
| 新探针源码 | `work/w5-review29-visual-r141/scratchproj/src/Dev/W5Review29VisualProbe.cs` SHA256 `578873C9A177A5F572D1EF6873B8993A5B652B02D05F85609313F23DDDB021E4`（另 `.tscn` SHA256 `F4F24E562D3F62ED505BD683CA8CFB66A088799E713D877ABFFC6CB440A03F1F`） |
| 回归探针源码 | `work/w5-review29-visual-r141/scratchproj/src/Dev/W5Review29RegressionProbe.cs` SHA256 `6DB5040F31D3E2F1020517977AFB543ED396FD9FC900D027EF602F4C4790F478`；runner `work/w5-review29-visual-r141/run-scratch.ps1` SHA256 `A30952DDC95D184BA4918656997CF8FEB67A499AF1089C83E94CE5AEF7F6114B` |
| 真窗截图 | `work/runs/w5rev29vis_p800a/` 与 `work/runs/w5rev29vis_p1280a/` 各 `*_hit_tick.png`、`*_hit_plus10.png`、`*_hit_plus30.png`、`*_hit_plus48.png`；已实际查看 `w5rev29vis_p1280a_hit_plus10.png`（SHA256 前16 `841B46F494640CFB`，1193882 B，1280×720） |
| 原版关键行 | `PvzpLib/PvzpParticle.cpp:279-314,635-673(637-642 hold,650 tv,670 age++),726-741,788-842(806-811 countdown,822-829 update,832-840 aDie),844-851,853-946(916-926 blend),1028-1031,1175-1198,1200-1232`；`PvzpLib/Attachment.cpp:385-401,524-547,727-738,859-870,899-911`；`Lawn/Projectile.cpp:942-975,1154-1166`；`PvzpLib/EffectSystem.cpp:101-105`；`Lawn/Board.cpp:5760` |
| 项目关键行 | `src/Actors/ParticleEffects.cs:617-640(619 fade branch,628 TimeValue,无 Age++),901-915(904 frozen alpha,910-914 R92 target blend),954-1002(992 arm age1)`；`src/Level/LevelRuntime.Particles.cs:107,207,242-243`；`tests/PVZGodotZP.Core.Tests/World5M1R87Tests.cs:373-420`；`src/Dev/R49W5M1Probe.cs:2293-2351` |
| 数据 | `src/Data/GameData/particles.json` `snowpea_trail` / `puff_shroom_trail`：主 emitter flags41、systemDuration20、particleDuration20、spawnRate20、particleAlpha(t0=1,t0.8=0.4..0.8,t1=0)、FIELD_ACCELERATION y5、FIELD_POSITION x0→20、particleScale 0.3→1→0、FadeOut crossFadeDuration50、particleAlpha 1→0 linear |

**最终判定（第二十九轮视觉 / 坐标 / 宽屏席，审定 HEAD 6431f06）：FAIL — 1 个新 FAIL `REVIEW29-VIS-01`。** R92 的 target 侧修复在官方 R49 双窗 143/0、仓外回归 23/0×2、新探针两份 shipped trail 纯态 + 真实 5-1 SNOW_PEA 的 time line 断言中全部成立（arm age1/fraction1/49/targetAlpha timeValue0；hit+48 target 1/49；hit+49 不可见；hit+50 删除/Finished）。但 FadeOut 的源粒子仍被冻结：源 emitter 在 hit+1.. 由 EffectSystem 继续 UpdateParticle，源粒子 timeValue/alpha 应按 `(min(a0+n,D)-1)/(D-1)` 推进；项目 `ParticleEffects.cs:619-640` 只 `CrossFadeAge++` 不再推进 `Age`，`FillRenderItems:901-915` 用冻结 from-alpha，导致 hit+2..47 渲染 alpha 与源严重不符（真实 5-1 hit+10：项目 .853/.612/.900 vs 源 .338/.179/.778；48 帧中 46 帧不符，最大差 .657）。修改方向是保留 R92 target 侧并在 fade 分支按源继续推进源粒子 age/timeValue/fields，随后 fresh 三席复验。
