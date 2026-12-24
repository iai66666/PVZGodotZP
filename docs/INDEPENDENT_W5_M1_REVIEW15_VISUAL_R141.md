# W5-M1 第十五轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review15-visual`（独立只读；未参与 R49–R78 制作，也未参与前十四轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review15`。
> 项目：`D:\all\项目\PVZGodotZP`；`HEAD=f38ca9909fd997126631033dd17a752f01e2ff08`（f38ca99，R78）。开工与收尾 `git status --short` 均为空；本席未改 production/test、未 commit，仓库内唯一新增为本文档。
> 原版：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。runner：lead 指定的 `work\r142-chooser-rerun.ps1`；独立探针的仓库外 runner `work\r142-review15-visual-scratch.ps1`（project 指向仓库外本轮 scratch `work\w5-review15-visual-r141\scratchproj`；其 `src` 的 5 个 R78 改动文件与主仓 HEAD SHA-256 逐文件相同）与 `work\r142-review15-extra.ps1`（R105/R74 的 --case runner）。
> 环境：Windows 真窗（非 headless）、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、en、800×600 与 1280×720 `-Wide`（可见 1066×600，rootX=133）、无 HD、非全屏。
> 已读：FIDELITY_GATES；USER_BUG_LEDGER（§1、A/B/D/F/G/J、§6 V0–V9）；WORLD5_SCOPE；W5_M1_R49/R50/R52/R54/R56/R58/R60/R62/R64/R66/R69/R71/R73/R75/R76/R78；前十四轮三审的结论 / FAIL / 复核项（各 REVIEW{,2..14}_{VISUAL,MECH,DATA}_R141.md；本轮相关 VISUAL 13/14 与 MECH/DATA14 全文段）并读 R78 diff 与源函数。

## 0. 结论（先给 lead）

**PASS — 第十五轮视觉 / 坐标 / 宽屏席：0 个新 FAIL。**
R78 对 **REVIEW14-VIS-01 / REVIEW14-MECH-01** 的宽屏 collected 阳光/金币 scale-alpha 修复，在 fresh 双窗真窗与仓库外独立探针中成立：**双窗末帧 scale/alpha 逐值等同 4:3（sun 0.5/0.35、gold/silver 0.572385/0.400669、diamond 0.575133/0.402593），末帧可见距离==runtime 原距，宽屏呈现偏移精确到达 −rootX**；**收集全过程每一帧**（sun 79 帧、每种钱币 71 帧）的 view 位置、scale、alpha 都与“实际显示位置到 same-space HUD”的源 clamp 公式一致。另以新角度复验：三币种（含 Diamond 可见 reanim）、HUD 左/右/正上方的受控阳光起点与 15 值曲线、shared punctuation 层序、R105 非采集 SunSprite、R74 像素层序，均双窗/实跑通过。

| 本轮 fresh 检查 | 结果 | 证据（`D:\all\项目\DSH工作区\`） |
| --- | --- | --- |
| 官方 `R49W5M1Probe` 800×600（含 build，新 tag） | exit0；**111 pass / 0 fail**；VALUES pass91 fail0 potCount=25 awardSeed=FLOWER_POT savedLevel=42；battle digest `9C054AD5209480E2` len1068 | `runs\w5rev15vis_800\run.log:1392,1805`（SUMMARY/META；DIGEST :257,537；R78 :1383,1390） |
| 同探针 1280×720 `-Wide -NoBuild` | exit0；**111 pass / 0 fail**；同 digest；VIS03 逐值同 800（latencyBattleTicks=80，sunTarget(45,30) coinTarget(39,558)，rootX=133） | `runs\w5rev15vis_1280\run.log:1381,1392,1802`（R78 :1383,1390） |
| 上轮独立探针 `W5Review14VisualProbe` 在新 HEAD 复跑（仓库外 scratch） | 双窗各 exit0；**39 pass / 0 fail**（上轮同探针为 800 39/0、1280 37/2；原 FAIL 的检查现同位置 PASS） | `runs\w5rev15vis_p14_800\run.log:746`、`…p14_1280\run.log:746`（原 S 段 :382-384,:392-393） |
| **本轮新独立探针 `W5Review15VisualProbe`** | 双窗各 exit0；**42 pass / 0 fail**；A 自然天空阳光 79 帧全程 / B 三币种 71 帧全程 / C 五个受控阳光 / D 层序 | `runs\w5rev15vis_p800c\run.log:715`、`…p1280c\run.log:715`（关键行 :183-184,351-382,696-701） |
| 旧宽屏探针 `R105LimbCoordsProbe --case=all` | 双窗各 exit0；**51 checks / 0 fail**；非采集 SunSprite 未回退、target 固定 | `work\w5-review15-visual-r141\runs\w5rev15vis_r105_{800,1280}.log:117-119,176` |
| 旧层序探针 `R74PunctZProbe --case=all` | 800×600 exit0；**262 pass / 0 fail**（像素遮挡 oracle 的 shared punctuation 层序） | `work\w5-review15-visual-r141\runs\w5rev15vis_r74_800.log:2783` |
| 工作树 / 提交 | 开工收尾 `git status --short` 空；`HEAD=f38ca99…`；本轮未改 production/test | 本会话命令 |

**判定边界**：本席只裁 5-1 的视觉 / 坐标 / 宽屏与 R78 直接回归；全项目是否可发布仍由 lead 综合其他两席与全量门禁（Core/validate/selftest/golden/capability 非本席本轮实跑）。

## 1. REVIEW14-VIS-01 / MECH-01 修复复验（双窗 PASS）

### 1.1 代码口径（只读核对）

- `src\Actors\SunCoin.cs:36-44` 新纯规则 `CollectedPresentationProgress(startDistance,currentDistance,arriveDistance)`：`span=start−arrive`；`span<=0.001→1`；否则 `clamp((start−current)/span,0,1)`。
- `src\Level\LevelScene.cs:3202-3227`（sun）与 `:3288-3310`（coin）：先构造 `displayPosition=token(sun.X,sun.Y)`、`displayTarget=runtimeTarget`；仅 `Collected && 宽移>0.01` 时 `progress` 用上述规则、`displayPosition += (−shift*progress,0)`、`displayTarget = runtimeTarget+(−shift,0)`；最后一次 `view.Apply(token, displayTarget, displayPosition)`。`:3217` / `:3301`。
- `src\Presentation\Actors\SunSprite.cs:48-59`：新 3 参重载 `Position=visualPosition`，`distance=visualPosition.DistanceTo(collectTarget)`（`:59`），scale/alpha 用同一显示距离；旧 2 参 wrapper 保留 800/非采集兼容。
- `src\Presentation\Actors\CoinSprite.cs:70-85`：新 3 参重载 `Position=visualPosition−token.XY`（`:81`，parent 只带呈现偏移），`current=visualPosition`，distance/scale/alpha 用显示位置；`_Draw` 仍用 local coin.X/Y，所以整体显示=parent offset+local。旧 wrapper 保留。
- 对照 PvZ `Lawn\Coin.cpp:608-731`：`UpdateCollected` 移动后 `mCollectionDistance = sqrt(aDeltaX²+aDeltaY²)`（源用移动前 delta；见 §4 残余说明），`<8/12` 计分，`mScale=clamp(mCollectionDistance*.05,.5,1)*GetSunScale()`；`:775-790 GetColor` alpha `clamp(mCollectionDistance*.035,.35,1)`。R78 的目标就是让这些距离与“实际画在哪里”一致，本轮实测成立。

### 1.2 自然首枚天空阳光：逐帧独立重导（不是只验末帧）

独立探针 A：真实 5-1、真实 chooser→Battle（seed20261213），`_waveCountdown=1e9`，自然首枚天空阳光在 battle tick 591 出现 `(411,60)` value25；真实 `CollectSunAt` 后每个 `rt.Step()`+真实 `SyncSunViews()` 记录 `SunToken`、`SunSprite.Position`、`Player.Scale.X/Opacity`，直到到账。探针不调用生产 `CollectedPresentationProgress`，自行按
`p=clamp((start−d)/(start−8),0,1); viewX=tokenX−rootX*p; visibleDist=|(view.Position+root)−(45,30)|`
重算每一种属性，逐帧与实测比较。

| 观测 | 800×600 | 1280×720 Wide |
| --- | ---: | ---: |
| 收集后可见帧 / 到账 | 79 帧；Sun 50→75，collectedCount=1（R49 latency 80 Steps 含到账 tick） | 同 79 帧；Sun 50→75 |
| firstBelow（首个 scale<0.9995 的帧） | 59 | 63 |
| maxScreenStep（屏幕 X 相邻帧最大步长） | 16.5986 | 23.0802 |
| 末帧 token | (52.7540131, 30.6355762) | 同 |
| 末帧 SunSprite.Position.X | 52.7540131 | **−80.2459869**（=token−133） |
| 末帧 runtimeDist / visibleDist | 7.78001785 / 7.78001785 | 7.78001785 / 7.78001785 |
| 末帧 Player.Scale.X / Opacity | **0.5 / 0.35** | **0.5 / 0.35** |
| 全程逐帧 mismatches（pos/scale/alpha） | **0**（79 帧） | **0**（79 帧；maxViewErr=0,maxScaleErr=0,maxAlphaErr=0） |
| p==1 的帧数 | 1（仅末帧） | 1（仅末帧） |

证据：`runs\w5rev15vis_p800c\run.log:183-184`（800，末帧与全程 PASS）、`runs\w5rev15vis_p1280c\run.log:183-184`（wide，同）；OBS 行 `…p1280c\run.log:184` 相邻。R49 两窗同值：800 `lastViewX=52.754,radius7.78,0.5/0.35`；wide `lastViewX=−80.246,visibleDist=7.78,0.5/0.35`（`w5rev15vis_{800,1280}\run.log:1383`）。

### 1.3 钱币：Gold / Silver / Diamond 三种，逐帧同一公式

独立探针 B（真实 `SpawnCoinForTest(kind,300,300,CoinSpawnMotion.Coin)` → 真实 `CollectCoinAt` → 每 Step+真实 `SyncCoinViews`）。三种币共 213 帧，逐帧比较 `CoinSprite.Position`、`AppliedScale`、`AppliedAlpha` 与
`p=clamp((start−d)/(start−12),0,1); parentX=−rootX*p; visibleDist=|(parent+token+root)−(39,558)|`。

| kind | 帧数 | firstBelow 800/wide | maxScreenStep 800/wide | 末帧 token | 末帧 parentX（wide） | 末帧 runtime / visible dist | 末帧 AppliedScale / Alpha（800；wide） |
| --- | ---: | ---: | ---: | --- | ---: | --- | --- |
| Gold | 71 | 59 / 61 | 11.383 / 17.943 | (46.8565712, 549.673889) | −133 | 11.4476995 / 11.4476976 | 0.572385013 / 0.400669485；0.572384894 / 0.400669426 |
| Silver | 71 | 59 / 61 | 11.383 / 17.943 | 同 Gold | −133 | 同 Gold | 同 Gold |
| Diamond | 71 | 59 / 61 | 11.156 / 17.715 | (46.7000732, 549.454834) | −133 | 11.5026512 / 11.5026512 | 0.575132549 / 0.402592808；同值 |

- 全程逐帧 mismatches：**Gold/Silver/Diamond 在双窗均 0**（宽屏 maxViewErr 分别 1.335e-05 / 7.63e-06，maxScaleErr=maxAlphaErr=0；远小于阈值 0.02/0.002）。
- 末帧断言：三种币双窗均 `p==1` 仅 1 帧、`parentX=−rootX`、visibleDist≈runtimeDist（<0.01）、scale/alpha=源 clamp（非 1/1）。
- 币种绘制路径：Gold/Silver 收集期间 `Player.Visible=false, UsesDollarFace=true`；Diamond `Player.Visible=true, UsesDollarFace=false` 且 `Player.Scale.X==AppliedScale, Player.Opacity==AppliedAlpha`（双窗 PASS）。Diamond 可见 reanim 也随 parent−133 整体显示；不是只改 dollar 面。
- 到账/钱包：Gold 0→5、Silver 5→6、Diamond 6→106（`CoinsCollected` 同步），token 在到账后移除，各 71 可见帧。
- 证据：`runs\w5rev15vis_p800c\run.log:351-382` 与 `runs\w5rev15vis_p1280c\run.log:351-382`（Gold :351、Diamond :379-382；每币 spawn/click 亦 PASS）。

### 1.4 受控阳光起点：HUD 右侧 / 左侧 / 正上方 / 下方 / 15 值曲线（新角度）

独立探针 C：同一真实 5-1 Battle（停天空/波次），用生产 `rt.SpawnSun(val,x,y)` + 真实 `CollectSunAt` 起 5 组受控位置（含 HUD 左侧 `(30,30)`、正上方 `(45,15)`、下方 `(45,60)` 近/远距离，以及 value15 的 0.5 倍曲线）。每组逐帧同一重导公式（目标仍为 runtime (45,30)）。

| start (val) | 帧数 | firstBelow 800 / wide | maxScreenStep 800 / wide | 末帧 token | 末帧 viewX 800 / wide | 末帧 scale/alpha 双窗 | mismatches 双窗 |
| --- | ---: | ---: | ---: | --- | ---: | --- | ---: |
| (60,31) 25 | 13 | 0 / 11 | 0.680 / 15.034 | (52.9548187, 30.5303211) | 52.955 / −80.045 | 0.5 / 0.35 | 0 / 0 |
| (30,30) 25 | 13 | 0 / 9 | 0.680 / 13.714 | (37.0451813, 30) | 37.045 / −95.955 | 0.5 / 0.35 | 0 / 0 |
| (45,15) 25 | 13 | 0 / 10 | 0 / 14.394 | (45, 22.0451794) | 45 / −88 | 0.5 / 0.35 | 0 / 0 |
| (45,60) 25 | 28 | 8 / 21 | 0 / 8.796 | (45, 37.6528053) | 45 / −88 | 0.5 / 0.35 | 0 / 0 |
| (60,31) 15 | 13 | 0 / 0 | 0.680 / 15.034 | (52.9548187, 30.5303211) | 52.955 / −80.045 | **0.25 / 0.35** | 0 / 0 |

- 每组末帧 `p==1`、`visibleDist==runtimeDist`（7.965/7.955/7.955/7.653/7.972 各双窗同值），且 value15 末帧 scale 0.25 验证 `SunScaleForValue(15)=0.5` 乘进 collected scale，不是硬编码 0.5。
- `(45,15)` 证明 2D 距离：runtime dx=0、dy 收敛；宽屏在 p<1 时 view 仍按 X shift 插值（viewX 从 token 附近到 −88），scale/alpha 依据含水平剩余位移的实际屏幕距离；末帧 p=1 时视距=runtime 距。
- 证据：`runs\w5rev15vis_p1280c\run.log` C 段（同 `p800c` 行号；每点 PASS：`CTRL sun …` OBS 与相邻 PASS，约 :570-690）；探针输出保留每点 last frame geometry OBS。

## 2. 之前层序 / SunSprite 位置复验（PASS）

### 2.1 独立探针 D（双窗 PASS）

- **R60 root z 栈**：实测 `stage=−20 < poolCaustic=−19 < LowestBoardZ=−9`；`EntityRoot=5`；`HUD=TopUi=595`；`PunctuationLayer` 是 EntityRoot 子节点，相对 z=597，`5+597=602=TopUi+7`，且 HUD(595)<602、低于 Tooltip（未改）。`sunLayer` 与 `coinLayer` 引用同一层。
- **Sun/Coin 共用层 + 共享 DrawOrder**：新 sun（DrawOrder1）与后建 gold coin（DrawOrder2）都是该层 direct child、local z=0；`sunIndex0 < coinIndex1`，与 DrawOrder 升序一致（later-created 在上）。
- **R74 回归（R78 改 Position 后）**：真实 `CollectSunAt` 后跑 3 个 Step+双 Sync；收集中的 sun `ZIndex` 仍 0、child `Player.ZIndex` 仍 0，child index 仍 0<1——没有把 reanim child 提层，未越过 later coin；`collected=True`。`runs\w5rev15vis_p1280c\run.log:696-701`（800 同 :696-701）。
- 旧 R74 独立像素遮挡探针 fresh 800：**262 checks / 262 pass**（`work\w5-review15-visual-r141\runs\w5rev15vis_r74_800.log:2783`）；它用同帧 neither/both/one view 隐藏的像素 oracle，证明共享层里后来的 standing coin 仍盖先前的 collected sun（与 R74 修复一致）。
- 官方 R49 111/0 中包含并重跑通过的之前层序/动画项（抽查日志）：R60 chooser preview Bungee shadow/body A/B、R56 Bungee 初始 root<Plant 与 shadow 低于 body、R58 initial hit/thaw 层、Bungee 抓取纸靶/ARMS 层、R60 battle row0 普通影与 Bungee body 高于 Stage 等（`runs\w5rev15vis_1280\run.log:181-184,288-296,363-378,484,715-719`）。本席未重新逐项发明旧断言，而是 fresh 实跑同一 HEAD。

### 2.2 R105 宽屏坐标（非采集 SunSprite / 非宽移）

- `R105LimbCoordsProbe --case=all` 双窗 `51/0`（`…r105_{800,1280}.log:176`）：
  - 800：sun token(400,200)，`viewPos(400,200)`、`viewGlobal(400,200)`，root(0,0)（:117）。
  - 1280：同 token，`viewPos(400,200)`、`viewGlobal(533,200)=root133+400`（:117）。
  - 两窗 `SunCollectTarget=(45,30)`、wide=False/True 同；`Sun token/view is NOT shifted by WsOffset again` PASS（:118-119）。
- 这一路径正是 R75/R76 的“非采集太阳不到 (0,0)”回归口；R78 为 3 参 Apply 后本席重跑仍双窗过，证明 R78 没把它带回。

## 3. 本轮换的新方法 / 新角度（gate §0.6）

1. **不只验最后一帧**：对自然天空阳光收集全程 79 帧与三种钱币各 71 帧，逐帧记录 token、view Position、Player/Applied scale、alpha，并用探针内**独立**的 progress/几何/clamp 重算对照；同时检查 p==1 只在末帧、各路径误差与首缩帧——不是只读末帧或转述 R49 的 R78 两行。
2. **三币种 + 币种绘制路径**：Gold/Silver 的 dollar face 路径、Diamond 的 visible reanim 子层；确认 parent offset 对全部子层生效且 `Player.Scale/Opacity` 同步。此前 R78 只测 Gold。
3. **受控起点/数值曲线**：HUD 左、右、正上、下、近距离 5 组（含 p 变化极快、offset 影响最大的 13 帧近距轨迹）与 value15；验证 2D 距离、`SunScaleForValue` 乘数、非单调方向（HUD 左侧）下显示轨迹，不只在自然首枚 `(411,60)` 的直线路径。
4. **层序新组合**：创建 early sun → later coin（DrawOrder/child index）→ 收集 early sun 后再跑 tick，验证 shared layer、equal z、reanim child z=0、R74 语义；另跑旧 R74 像素遮挡 262 checks 与 R105 双窗。
5. 在 fresh 外部 scratch 重跑**上轮**的 `W5Review14VisualProbe`（上轮宽屏 2 FAIL 的同一断言）——本轮双窗 39/0，作为独立闭环；主/外置 src 改动文件 SHA-256 对齐 HEAD。

## 4. 残余 / 观察（不写成 PASS，但非本轮新 FAIL）

- **宽屏中间帧不与 800 逐帧恒等**：两者末帧及最后到账带的 scale/alpha 等值（§1），但宽屏前段按“实际显示距离=屏幕左锚定 HUD 距离”计算；在屏幕左 HUD 与 133px 剩余水平 span 下，宽屏开始缩小比 800 晚：自然太阳 firstBelow 63 vs 59、Gold 61 vs 59；宽屏屏幕 X 最大帧步长也更大（sun 23.08 vs 16.60、gold 17.94 vs 11.38），受控近 HUD 的 sun 用 13 帧扫过 133px 的 presentational 偏移。这是 R75 已声明的“呈现 flight 滑向屏幕锚定 HUD”设计 + R78 用实际显示距离的结果；末帧与源 clamp 一致，本席不把它列为 R78 新 FAIL。若 lead 要对宽屏**全过程**速度/尺度与 4:3 完全同轨，需要重新定义宽屏 HUD 呈现设计，不是本轮修补范围。
- **源 mCollectionDistance 的口径**：PvZ `Coin.cpp:670-729` 的 `mCollectionDistance` 是移动前 delta；项目 Sprite 用 `Step` 后的 token 距离（R49/r14 的既有期望也按此）。两者可能有一 tick 的尺度差（末段 clamp 到最小后重合；本轮末帧完全一致）。该口径 R78 未改、双窗同；不列新 FAIL，仅记录给 lead 若未来逐 tick 对源更严。
- **未重跑**（lead 在收尾指示不再扩跑）：Core / validate-data / selftest / save golden / capability（其他席范围）与本轮静态 CoordinateGate/LevelIdGate 未 fresh 重跑（前轮有 PASS 记录）；未跑 R102/R108/R113/R114 等其余旧宽屏 probes，未跑 1920×1080，未跑 HD/中文/全屏、5-2..5-10、自然通关整关、人耳听感。R74 只重跑 800，未在 wide 重跑（该探针原设计为 800×600 像素 oracle）；R105 双窗。
- **真实渲染显示**：本轮每窗生成 `sun_last_flight_before_credit.png`、`coin_last_flight_{gold,silver,diamond}.png` 等 fresh 截图（`runs\w5rev15vis_p{800c,1280c}\…png`）；因停止扩跑，未逐张放大裁图/逐像素人工查看，数值 trace 为主；上轮放大裁图已证明原 FAIL 的画面症状，本轮同点位已由数值闭合。未做录屏。

## 5. 复现命令与证据索引

```powershell
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev15vis_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev15vis_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review15-visual-scratch.ps1 -Tag w5rev15vis_p14_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review14VisualProbe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review15-visual-scratch.ps1 -Tag w5rev15vis_p14_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review14VisualProbe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review15-visual-scratch.ps1 -Tag w5rev15vis_p800c -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review15VisualProbe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review15-visual-scratch.ps1 -Tag w5rev15vis_p1280c -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review15VisualProbe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review15-extra.ps1 -Tag w5rev15vis_r105_800 -Scene res://src/Dev/R105LimbCoordsProbe.tscn -Res 800x600 -Wide 0 -Extra '--case=all'
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review15-extra.ps1 -Tag w5rev15vis_r105_1280 -Scene res://src/Dev/R105LimbCoordsProbe.tscn -Res 1280x720 -Wide 1 -Extra '--case=all'
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review15-extra.ps1 -Tag w5rev15vis_r74_800 -Scene res://src/Dev/R74PunctZProbe.tscn -Res 800x600 -Wide 0 -Extra '--case=all'
```

- 官方 R49：`D:\all\项目\DSH工作区\runs\w5rev15vis_800\run.log`（1805 行）、`…\w5rev15vis_1280\run.log`（1802 行）；R49 SUMMARY `:1392`、META `:1805/1802`；R78 SUN `:1383`、COIN `:1390`；VIS03 `:1381`；DIGEST `:257,537`。
- 上轮独立复跑：`…\runs\w5rev15vis_p14_800\run.log`（1083 行，39/0，:746）、`…p14_1280\run.log`（1075 行，39/0，:746）。
- 本轮新探针：`…\runs\w5rev15vis_p800c\run.log`、`…p1280c\run.log`（各 1079 行，42/0，:715；关键 :183-184 A、:351-382 B、C 段 ~:570-690、:696-701 D）。探针源（仓库外 scratch）：`work\w5-review15-visual-r141\scratchproj\src\Dev\W5Review15VisualProbe.cs`（SHA-256 `6D8CB6BFD51087E2EF43083F82A4DEEBF69987E805FE3B347EA80D9EBF71BE4A`）、`.tscn`。scratch 仅 external，不进入被审仓库/测试集。
- R105：`work\w5-review15-visual-r141\runs\w5rev15vis_r105_800.log` / `…1280.log`（285 行，51/0，:176；Sun view/target :117-119）。R74：`…runs\w5rev15vis_r74_800.log`（7458 行，262/262，:2783）。
- 关键源码：`src\Actors\SunCoin.cs:36-44`；`src\Level\LevelScene.cs:3182-3228,3258-3311`（R78：3202-3227,3288-3310）；`src\Presentation\Actors\SunSprite.cs:48-59`；`src\Presentation\Actors\CoinSprite.cs:70-85`；`src\Level\LevelScene.Widescreen.cs:127-133`；`src\Level\LevelLayerZ.cs:39-41,98-102`。
- 原版：`PvZ\Lawn\Coin.cpp:608-731`（`:670-689,717-729`）、`:775-790`；`PvZ\Lawn\Coin.cpp:436-465`（ScoreCoin→Die）。
- 上轮：`docs\INDEPENDENT_W5_M1_REVIEW14_VISUAL_R141.md:73-126`（FAIL 行 :15,84,94,110）；修复：`docs\W5_M1_R78.md:7-28`；`docs\W5_M1_R75.md`、`R76.md`。

**最终判定：第十五轮视觉 / 坐标 / 宽屏席 PASS — 0 个新 FAIL；REVIEW14-VIS-01 / REVIEW14-MECH-01 宽屏 collected Sun/Coin scale-alpha 修复双窗复验成立，之前层序与 SunSprite 位置无回归。**
