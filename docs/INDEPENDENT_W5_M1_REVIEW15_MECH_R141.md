# W5 M1 第十五轮独立验证 — 机制 / 音频（R141）

> 独立只读验证代理：fresh w5-review15-mech（未参与 R49–R78 制作，也未参与前十四轮）。Timeline：tree=tree-e9fc03cd373e4dd5，task=w5-review15。
> 项目：D:\all\项目\PVZGodotZP；HEAD=f38ca9909fd997126631033dd17a752f01e2ff08（f38ca99，R78）。开工与收尾 git status --short 为空（本席只新增本文档）；未改 production/test、未 commit。
> 原版对照：D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src（下称 PvZ）。已读 FIDELITY_GATES 全文；USER_BUG_LEDGER（§0、§1 K01–K07、A07/A18/B04/B11/C01/C05/C06/E08 等相关条）；WORLD5_SCOPE §0/§1；W5_M1_R78 全文、R75/R76 相关结论；REVIEW14 三席（MECH/VISUAL 全文、DATA 结论）；前轮 REVIEW13 三席结论。并读 R78 production diff 全文与 PvZ Lawn/Coin.cpp 相关函数。
> 环境：Windows 真窗（非 headless）、--mute、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、en、800×600 与 1280×720 -Wide（可见 1066×600，rootX=133）、无 HD、非全屏。scratch、探针、日志全在仓库外：work\w5-review15-mech-r141、runs\w5rev15mech_*。runner：work\r142-review15-mech-scratch.ps1；lead runner：work\r142-chooser-rerun.ps1。

## 0. 结论（先给 lead）

**FAIL（第十五轮机制 / 音频席）— R78 的宽屏 collected sun/coin scale/alpha 修复经本席独立双窗逐 tick 复验成立（PASS）；但按原版 Coin::UpdateCollected 的 mCollectionDistance 取值顺序做源码对照，发现 1 个新的低严重度 G2/G6 源差：REVIEW15-MECH-01（collected sun/coin 的 scale/alpha 用了移动后的距离，原版用移动前距离，逐 tick 曲线整体提前 1 tick；金币末帧 0.572385/0.400669 而非源 0.601005/.420703）。该源差不是 R78 引入（800 基线也如此，属既有账），但按门禁「发现任何一处即打回」本轮判 FAIL。**

| 项 | 本轮实测 | 判定 |
| --- | --- | --- |
| R78 wide-collected Sun scale/alpha | 800/1280 双窗逐 tick 254 样本：min scale 0.5 / min alpha 0.349999994；1280 末帧 viewX=-80.2459869=token−133、p=1、dd=rd=7.78001785、screenX=52.7540131 与 800 逐值同 | **PASS（关闭）** |
| R78 wide-collected Coin（Gold+Diamond） | Gold 71 样本、Diamond 76 样本，双窗每样本 AppliedScale/Alpha == 原式(实际显示距离) 无 mismatch；Gold 末帧 wide offset−133、p=1、dd=rd、scale .572384894/alpha .400669426（800 .572385013/.400669485）；Diamond 同构 | **PASS（关闭）** |
| R78 CollectedPresentationProgress / 3-arg Apply 契约 | 纯函数端点/过冲/span<=0 边界全过；非采集 Sun/Coin view 仍为 token、Position=0（R76 未回归）；15 值 sun 末帧 .25/.35 | **PASS** |
| 全链（runtime 到账、RNG、tick） | 双窗 3 自然天空 sun latency [80,85,90] 同、Sun=125、SunCollectedCount=3、totalSteps=1961、tick=3050；S SIG 与 C SIG 双窗逐字同；金币到账 72t（Gold）/77t（Diamond）、wallet 与计数正确 | **PASS** |
| 音频 | sun_collected=3、coin_collected=1（Gold）；Diamond 2 次 chime（AddCoin PlayLaunchSound + 点击 PlayCollectSound，源对应）双窗同；R78 diff 无音频调用点改动 | 未发现新 FAIL |
| **REVIEW15-MECH-01** | **新 FAIL（低；G2/G6 收集动画源差，既有、非 R78 引入）**：项目在 UpdateSuns/UpdateCoins 已把 token 移到新位置后再 Sync，CoinSprite/SunSprite 用移动后距离算 scale/alpha；原版 mCollectionDistance 由移动前 aDelta 得出（同一 tick 的 mScale/mAlpha 用移动前距离）。800 实测末帧 rd=11.4476995(prev=12.0200968) scale .572385013/alpha .400669485，而源说该 tick 应为 clamp(12.0200968*.05)=**.60100484** / clamp(12.0200968*.035)=**.420703388**；下一 tick 源 pre=11.4477<12 → ScoreCoin→Die→mDead→Board::Draw 跳过，.572/.4007 不作为可见末帧出现。1280 修后同样 .572384894/.400669426。**FAIL（新增）** | 
| 作者 R49W5M1Probe 800×600 / 1280×720 -Wide | 各 **111 pass / 0 fail**；R49 R78 SUN/COIN 两窗：wide 末帧 PlayerScale .5000/.3500，AppliedScale .572385/.400669，view−80.246/offset−133，visibleDist==runtimeDist | PASS |
| 本轮基线 | build exit0（0 warning / 0 error）；Core **1935 passed / 0 failed**；CoordinateGate **PASS 202 files**；LevelIdGate **PASS 183 files**；capability current；validate-data levels=50 ... crossIssues=0；1-1 selftest **239 pass / 0 fail** | PASS |

**判定：FAIL。** 本轮的新 FAIL 是 REVIEW15-MECH-01（详见 §3）。R78 相关修复本身全部 PASS，R78 未引入回归。若 lead 只裁 R78 变更本身，则 R78 可接受；但按 FIDELITY_GATES §4「发现任何一处 → 打回修复」与 G2/G6，本席必须把该源差报为新 FAIL。

## 1. 本轮 fresh 实跑（本席自己跑，未用历史冒充）

| 检查 | 本轮实测 | 证据（D:\all\项目\DSH工作区\） |
| --- | --- | --- |
| dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly | exit0；0 warnings / 0 errors | work\w5-review15-mech-r141\build.log |
| dotnet test tests\PVZGodotZP.Core.Tests --no-build --nologo | exit0，**1935 passed / 0 failed**（14s） | core.log |
| pwsh tools\fidelity\CoordinateGate.ps1 / LevelIdGate.ps1 | **PASS 202 files** / **PASS 183 files**（exit0） | coordinate-gate.log、levelid-gate.log |
| CapabilityReport --check | exit0，capability report is current | capability-check.log |
| godot --headless -- --validate-data（隔离） | exit0；LEVELS OK levels=50 plants=49 zombies=33 ... crossIssues=0 | validate-data.log |
| LevelScene.tscn --level=1-1 --selftest --mute（隔离、headless） | exit0；LEVEL SELFTEST done passes=239 failures=0 | selftest-1-1.log（143326 B） |
| 作者 R49 800×600（新 tag） | exit0；**111 pass / 0 fail**；VALUES pass=91 fail=0；R49 R78 SUN/COIN 在 :1383/:1390；SUMMARY :1392 | runs\w5rev15mech_r49_800\run.log |
| 作者 R49 1280×720 -Wide -NoBuild | exit0；**111 pass / 0 fail**；同 VALUES；同汇总 | runs\w5rev15mech_r49_1280\run.log |
| 本席独立探针 W5Review15MechProbe 800×600 | exit0，**17 pass / 0 fail**；SUMMARY :376 | runs\w5rev15mech_p800c\run.log（557 行） |
| 同独立探针 1280×720 -Wide -NoBuild | exit0，**17 pass / 0 fail**；SUMMARY :376 | runs\w5rev15mech_p1280a\run.log（557 行） |
| 探针自纠（不计产品 FAIL） | 首次 w5rev15mech_p800a 14 pass/3 fail 全是探针断言错误：①第 3 枚 sun 在 flush 段没采样；②CoinsCollected 是金额累加（0→5/0→105）不是枚数，枚数是 LevelCoinsCollected；③Diamond 有 AddCoin 的 PlayLaunchSound chime + 点击 PlayCollectSound chime=2。改正后 800c 与 1280a 各 17/0 | runs\w5rev15mech_p800a\run.log；p800b 1 fail 为 800 非 wide 时 p 概念不适用，亦探针条件 |

**未完成/未计 PASS**：save golden 30/0、R105--case=all、R102/R108/R113/R114 等旧 probe、HD、全屏、中文、听感/波形、5-2..5-10 本轮未跑；不用历史或他席结果冒充本席 PASS。

## 2. R78 宽屏修复独立复验（PASS）

独立探针在真 5-1 Battle 用真实 CollectSunAt / SpawnCoinForTest(AddCoin) / CollectCoinAt 全链，每 Step 后调用真实 SyncSunViews/SyncCoinViews，逐 tick 读 runtime token、view.Position、Player.Scale.X、Player.Opacity、CoinSprite.AppliedScale/Alpha、私有 _sunWideFlightStartDistance/_coinWideFlightStartDistance，并用独立公式（不调用生产 CollectedPresentationProgress）重算。

### 2.1 Sun（自然 3 枚天空阳光，value 25）

| 观测 | 800×600 | 1280×720 -Wide |
| --- | ---: | ---: |
| latency / final Sun / totalSteps | [80,85,90] / 125 / 1961 | 同 |
| collected 样本数 / formulaMismatch / pMismatch | 254 / 0 / 0 | 254 / 0 / 0 |
| min Player.Scale.X / min Opacity | **0.5 / 0.349999994** | **0.5 / 0.349999994** |
| firstShrinkSample（仅记录） | 60 | 64（display-space 设计；端点同） |
| 末帧 #1 token / view.X / rd / dd / p | (52.7540131,30.6355762) / 52.7540131 / 7.78001785 / 7.78001785 / — | 同 token / **−80.2459869 (=token−133)** / 7.78001785 / 7.78001785 / **1** |
| 末帧 #2/#3 rd | 7.93367815 / 7.82648945 | 同 |
| 末帧 Player.Scale / Opacity（3 枚各自末帧） | .5 / .349999994 | .5 / .349999994 |
| 末帧 screenX（view.X+shift 或 view.X） | 52.7540131 / 52.9180336 / 52.8167572 | 同 800 逐值 |
| S SIG | tick=3050 bt=1962 tl=10880 sun=125 sunCol=3 sky=3 wave=1 rng=17669071389286414005 alive=26 | **逐字相同** |
| S8 value-15 Sun（GetSunScale 0.5 锚） | 81 步/80 样本，末 rd=7.94176769，scale **0.25**，alpha .349999994，mismatch 0 | 同，p=1 |

- S4/S5/S6 断言：每个已收集 sun 的末可见帧 rd<8、p==1（wide）且 dd==rd、scale .5/alpha .35、screenX==800 token；全飞行 254 样本每一条 scale/alpha == clamp(dd*.05,.5,1)*SunScaleForValue(value)（或取 view.Value==25 时）且 view.Position==token−shift*clamp((start−rd)/(start−8),0,1)。
- 源码对应：SunSprite.cs:53-71 / LevelScene.cs:3202-3227；R78 的 3-arg Apply 与 normalized progress 均实际生效；view 端点 = 4:3 原版的 52.754 屏幕位置（距 HUD 锚 7.78px）。R76 非采集宽屏 view.Position=(411,60)、GlobalPosition=(544,60)，未回归。

### 2.2 Coin（Gold、Diamond，真实 AddCoin + CollectCoinAt）

| 观测 | 800×600 | 1280×720 -Wide |
| --- | ---: | ---: |
| Gold value / 到账步数 / 样本 | 5 / 72 / 71 | 同 |
| Gold 末帧 token / parentOffsetX | (46.8565712,549.673889) / 0 | 同 token / **−133** |
| Gold 末帧 rd=dd / p / prevRd | 11.4476995 / — / 12.0200968 | 11.4476995(dd 11.4476976) / 1 / 12.0200968 |
| Gold AppliedScale / AppliedAlpha | **.572385013 / .400669485** | **.572384894 / .400669426** |
| Gold formulaMismatch / pMismatch | 0 / 0 | 0 / 0 |
| Gold wallet / CoinsCollected(金额) / LevelCoinsCollected / coin_collected cue | 0→5 / 0→5 / 0→1 / 1 | 同 |
| Diamond value / 到账步数 / 样本 | 100 / 77 / 76 | 同 |
| Diamond 末帧 rd=dd / p / AppliedScale / AppliedAlpha | 11.4983072 / — / .574915349 / .402440757 | 11.4983072 / 1 / .574915588 / .402440876 |
| Diamond child（ReanimVisible=true）local pos 与 scale/opacity | 每样本与 coin.X+15−18s、Y+17−13s 一致（childMismatch 0） | 同 0 |
| Diamond wallet / CoinsCollected / LevelCoinsCollected / DiamondsCollected / chime | 5→105 / 5→105 / 1→1 / 0→1 / 2（launch+click） | 同 |
| C SIG | tick=1238 bt=150 tl=10880 wallet=105 coinsCollected=105 levelCoins=1 diamonds=1 rng=17668976831286387859 | **逐字相同** |

- 非采集态：Gold/Diamond view.Position==0、AppliedScale==token.Scale、alpha==1；Gold UsesDollarFace=true ReanimVisible=false；Diamond 反之 child visible。R78 的 3-arg Apply（Position=visualPosition−token）未破坏 800/non-collected。
- 纯函数 P1：CollectedPresentationProgress(100,100,8)=0；(100,54,8)=.5；(100,8,8)=1；(100,7.78,8)=1；(100,101,8)=0；(5,5,8) span<=0→1；coin arrive 边界 (100,12,8)=88/92、(100,20,12)=80/88 全过。P2 端点几何：shift 下 |(token−shift)−(target−shift)|==|token−target|。

### 2.3 作者 R49 与观测一致性

- R49 双窗各 111/0（上轮 109/0 + R78 新增 2 条）。R49 R78 SUN：rootShift 0/133，lastTokenX 52.754，lastViewX 52.754/−80.246，runtimeDist=visibleDist=7.7800，PlayerScale .5000，PlayerOpacity .3500。R49 R78 COIN：coinId1，steps72，lastTokenX 46.857，parentOffsetX 0.000/−133.000，runtimeDist=visibleDist=11.4477，AppliedScale .572385，AppliedAlpha .400669。
- 双窗 player state / RNG 逐字相同（§2.1/2.2 SIG），说明 R78 只改呈现，不动玩法链。

## 3. 新 FAIL — REVIEW15-MECH-01：collected sun/coin 的 scale/alpha 用移动后距离；原版 mCollectionDistance 是移动前距离（逐 tick 提前 1 tick）

### 3.1 原版（PvZ）

- Lawn\Coin.cpp:670-689（Coin::UpdateCollected）：先 aDeltaX=abs(mPosX−aDestX)、aDeltaY=...，再按 /21 移动 mPosX/mPosY，然后才 mCollectionDistance = sqrt(aDeltaY*aDeltaY + aDeltaX*aDeltaX)——**用的是移动前的 aDelta**。
- 同文件 :717-729：if (mCollectionDistance < 8(sun)/12(money)) ScoreCoin()；mScale = clamp(mCollectionDistance*0.05, 0.5, 1)*GetSunScale()。:775-780 GetColor：alpha = clamp(mCollectionDistance*0.035, 0.35, 1)。
- Board.cpp:5004-5012：Board::Update 遍历 mCoins，跳过 mDead，调用 Coin::Update()；:6180-6188：Board::Draw 遇到 mDead 跳过。故在 pre-move 距离 <12 的那一 tick，ScoreCoin→Die 置 mDead，不会把该 tick 的 .572 画出来；**最后可见的原始帧，是上一 tick：位置已走、mCollectionDistance=12.0200968，mScale=.60100484、alpha=.420703388**。
- Coin::Collect()（Coin.cpp:1047 起）只置 mIsBeingCollected，不改 mCollectionDistance；本席未用 mCollectionDistance==0 的首帧 quirk 作任何断言。

### 3.2 项目（HEAD f38ca99，与 R78 无关的既有链路）

- src\Level\LevelRuntime.Coins.cs:675-699：先算 deltaX/deltaY、distance（pre-move），随后 coin = coin with { X=nextX, Y=nextY }，再用只读局部 distance 判 <12；**没有把 mCollectionDistance 留存给呈现**。
- src\Level\LevelRuntime.Update.cs:177-196：sun 同构（distance 只用于 <8 到账，token 已替换为 nextX/nextY）。
- src\Level\LevelScene.cs:2862 AdvanceRuntime(delta) 在 :2885-2886 SyncSunViews/SyncCoinViews 之前；Sync 把 post-move token 作为 visualPosition 传入。
- src\Presentation\Actors\CoinSprite.cs:76-92：Position=visualPosition−token，current=visualPosition，distance=current.DistanceTo(collectTarget)，scale=clamp(distance*.05,.5,1)，alpha=clamp(distance*.035,.35,1)。SunSprite.cs:53-71 同（distance=visualPosition.DistanceTo(collectTarget)）。
- 结果：项目的 scale/alpha = f(移动后距离) = 原版下一 tick 的值；整段 collected 曲线比原版早 1 tick。

### 3.3 本轮实测（双窗一致）

| 观测 | 800×600 | 1280×720 -Wide |
| --- | ---: | ---: |
| 800/1280 探针 最后可见 Gold 帧 rdist（移动后） | 11.4476995 | 11.4476976(dd)，11.4476995(rd) |
| 同 tick 的移动前 distance（=上一可见帧 rdist） | **12.0200968** | **12.0200968** |
| 项目 AppliedScale / AppliedAlpha | **.572385013 / .400669485** | **.572384894 / .400669426** |
| 原版同 tick（用 mCollectionDistance=12.0200968） | **.60100484 / .420703388** | 同左（原版无宽屏） |
| 差 | scale −.0286198（−4.76%）；alpha −.0200339 | 同 |
| 800 上一 tick 的 scale/alpha | .60100484 / .420703388（=项目 .572 的前一帧） | 同 |

- 证据行：runs\w5rev15mech_p800c\run.log:363（C gold last sample: prevRd=12.0200968, scale=0.572385013, alpha=0.400669485）；runs\w5rev15mech_p1280a\run.log:363（prevRd=12.0200968, scale=0.572384894, alpha=0.400669426）。两者 samples=71、steps=72（:362）。
- Sun 同根：SunSprite 用移动后距离（SunSprite.cs:58-59），原版同一个 mCollectionDistance 公式。Sun 因 clamp 地板（.5/.35）在末帧与项目重合，故端点值看不出；但未到 clamp 的区间（distance<20 的 scale、<28.57 的 alpha）逐 tick 也整体提前 1 tick。探针的 254 样本可复核（S5 的公式与显示距离一致，但不代表源 mCollectionDistance 顺序）。本席没有为 sun 单独量「源 pre-move 期望 vs 项目」的逐 tick 表，故数值证据以 Gold 为主；代码同构见上。

### 3.4 严重度 / 定性 / 建议（未改码）

- 严重度：**低**（100Hz 的 1 tick；金币末帧 scale .572 vs .601、alpha .401 vs .421，肉眼细看可见；阳光终点值重合）。但 G2/G6 的「动画/原版公式逐项」不允许，按「发现任何一处 → 打回」必须报 FAIL。
- **不是 R78 引入**：R78 以前 800 就是 .572385/.400669（review14 已测），本席在 R78 后的 800 也复测同值；R78 的宽屏修复没有改变这个距离语义。也**不是 wide-only**（800 也差）。
- 建议（未改）：在 SunToken/CoinToken 中保留每 tick 的 mCollectionDistance（或由上一帧位置/当前移动前坐标重算），SunSprite/CoinSprite 的 collected scale/alpha 用它；wide 仍保留 R78 的 displayed position / shifted target 布局，只把「距离」改为与源同口径（移动前 display 位置到同一 visual target）。补双窗断言：每 tick 的 view scale/alpha 对应 clamp(pre-move distance…)，Gold 末可见帧 800 应 .60100484/.420703388（wide 同级），tick 后 .572 只可在 score/dead 后、不得作为可见末帧。

## 4. 本轮换的新方法 / 新角度

1. **全飞行逐 tick 曲线**（不只末帧）：254 个 sun / 71 gold / 76 diamond 样本，每样本读 view.Position、Player scale/alpha、Applied*、private startDistance，独立重算 normalized progress 并核 view==token−shift*p；800/1280 双窗逐字 SIG 对照。
2. **值锚 / 币种扩展**：value-15 sun（GetSunScale 0.5 锚，末 scale .25/.35）、Diamond（Particle child 可见的 local anchor + parent offset 组合）、Gold 都做；上轮只量了 sky sun 25 与 Gold。
3. **源码顺序复核（本轮新 FAIL 来源）**：把 PvZ Coin::UpdateCollected 的 mCollectionDistance 计算位置与项目 UpdateSuns/UpdateCoins 的 token 写入顺序逐行对齐，并用同 tick 的 prevRd 实测算源期望 .601/.421 —— 之前各轮只用「当前 token 距离」验证项目自洽。
4. **跨窗同帧不变量**：wide 末帧 screenX==800 screenX（52.7540131/52.9180336/52.8167572），viewX + shift == token；非采集 view 仍等于 token（R76）。
5. **音频 cue**：在同一自然 pickups 计数 sun_collected=3、coin_collected=1、Diamond chime=2（launch+collect）双窗同。
6. 重新跑作者 R49 双窗与 build/Core/两 gate/capability/validate/selftest（fresh log）。

## 5. 残余 / 未证（不写成 PASS）

- 未跑 save golden、R105 --case=all、R102/R108/R113/R114 旧 probe、R175、HD、全屏、中文、听感/波形、5-2..5-10；本席仅裁 5-1 + 源码。
- 未做逐像素 bbox；本席用 view/Player 属性、来源公式、截图工具（sun/coin late flight 截图已存 runs）做数值证据。
- R78 wide 中段曲线按 display-space 距离与 800 略不同（firstShrinkSample 60 vs 64），但端点/公式/屏幕锚定一致；这是 R78 被建议的 display-space 方案内在结果，本席不另计 FAIL。
- 本席首次探针 3 个 FAIL 与第 4 次 1 个 FAIL 均为探针条件错误，非产品回归（见 §1）；最终 p800c、p1280a 各 17/0。
- 「移动前 mCollectionDistance」的源差是既有账，不是 R78 新增；本席仅按本轮新角度与新证据报告，由 lead 决定是否按 gate 打回。未改 production/test、未 commit。

## 6. 复现命令 / 证据索引

~~~powershell
# 本席独立 scratch（src=HEAD f38ca99 镜像 + 仅 scratch 的 W5Review15MechProbe.cs/.tscn）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review15-mech-scratch.ps1 -Tag w5rev15mech_p800c -Locale en -Resolution 800x600 -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review15-mech-scratch.ps1 -Tag w5rev15mech_p1280a -Locale en -Resolution 1280x720 -Wide -TimeoutSec 900 -NoBuild
# 作者 R49 双窗
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev15mech_r49_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev15mech_r49_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild
~~~

- 独立探针：runs\w5rev15mech_p800c\run.log（17/0，SUMMARY :376；S summary :191、S last-visible :193、S SIG :198、S value15 :199、C gold summary :362、C gold last :363、C diamond summary :372、C SIG :375）；runs\w5rev15mech_p1280a\run.log 同行号。截图：runs\w5rev15mech_p800c\w5rev15mech_p800c_{sun_late_flight,coin_gold_late_flight}.png 与 p1280a 同名。
- 作者 R49：runs\w5rev15mech_r49_800\run.log（R49 R78 SUN :1383、COIN :1390、SUMMARY :1392）；runs\w5rev15mech_r49_1280\run.log 同。
- 基线日志：work\w5-review15-mech-r141\{build.log,core.log,coordinate-gate.log,levelid-gate.log,capability-check.log,validate-data.log,selftest-1-1.log,scratch-build.log}。
- 独立探针源码（仓库外）：work\w5-review15-mech-r141\scratchproj\src\Dev\W5Review15MechProbe.cs / .tscn；runner work\r142-review15-mech-scratch.ps1。
- 关键源码：src\Level\LevelScene.cs:3202-3227（SyncSunViews R78）、:3288-3310（SyncCoinViews R78）、:2862/:2885-2886（Advance→Sync）；src\Presentation\Actors\SunSprite.cs:53-71；CoinSprite.cs:76-109；src\Actors\SunCoin.cs:36-41；src\Level\LevelRuntime.Update.cs:177-196；LevelRuntime.Coins.cs:675-699；src\Level\LevelScene.Widescreen.cs:127-133。
- 原版：PvZ\Lawn\Coin.cpp:608-731（:662-689、:717-729）、:775-780、:1047（Collect）、:1295-1298（GetSunScale）；PvZ\Lawn\Board.cpp:5004-5012（Coin::Update 循环）、:6180-6188（Draw 跳过 mDead）。

## 7. 最终判定

**第十五轮机制 / 音频席：FAIL。** R78 的 wide-collected sun/coin scale/alpha 修复本身经独立双窗逐 tick（254/71/76 样本）复验成立、R49 双窗 111/0、全链状态/RNG/音频 cue 与基线门禁均 PASS；但源对照发现新的低严重度机制/呈现源差 **REVIEW15-MECH-01**：项目 collected sun/coin 的 scale/alpha 用移动后距离，原版 mCollectionDistance 为移动前距离（Gold 末可见帧项目 .572385/.400669，源应 .601005/.420703），逐 tick 提前 1 tick，800/wide 均如此、非 R78 引入。按 FIDELITY_GATES「发现任何一处 → 打回修复」，本轮不能给全绿；请 lead 裁决按返修处理（或明确该既有源差另行登记），再决定是否发布。
