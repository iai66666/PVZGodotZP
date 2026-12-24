# W5-M1 第十六轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh \`w5-review16-visual\`（独立只读；未参与 R49–R80 制作，也未参与前十五轮）。Timeline：\`tree=tree-e9fc03cd373e4dd5\`，\`task=w5-review16\`。
> 项目：\`D:\all\项目\PVZGodotZP\`。**开工 HEAD=10998c6（R79；本席实测该 HEAD 无法 build）**；验证中途 lead 更新为 **7679d3d（R80，仅 tests 5 处 MathF.Clamp→Math.Clamp）**，本报告的所有最终数据均在 7679d3d 上取得。开工 \`git status --short\` 为空；收尾仅有本文档与另一席位的 \`docs\INDEPENDENT_W5_M1_REVIEW16_MECH_R141.md\` 未跟踪（不是本席的改动）。本席未改 production/test、未 commit。
> 原版：\`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src\`（下称 PvZ）。runner：lead 指定的 \`work\r142-chooser-rerun.ps1\`；独立探针的仓库外 runner \`work\r142-review16-visual-scratch.ps1\`（project=\`work\w5-review16-visual-r141\scratchproj\`，\`src\` 从 HEAD 7679d3d 同步）与 \`work\r142-review16-extra.ps1\`（R105/R74/R60/R80 旧探针）。所有本席新增文件都在 \`work\w5-review16-visual-r141\` 与 \`runs\w5rev16vis_*\`，不在被审仓库内。
> 环境：Windows 真窗（非 headless）、\`--mute\`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、en、800×600 与 1280×720 \`-Wide\`（可见 1066×600，rootX=133）、无 HD、非全屏。独立探针内 \`Engine.TimeScale=0\` 手动 Step；慢速试验段用 \`Engine.TimeScale=0.3\`。
> 已读：FIDELITY_GATES 全文；USER_BUG_LEDGER §0/§1/§6 V0–V9；WORLD5_SCOPE §0/§1/§2.1；W5_M1_R49 与 R79 全文，R50..R78 摘要/结论及 R75/R76/R78 关键段；前十五轮三审结论（VISUAL 全部轮次的结论/FAIL 摘要，REVIEW14/15 VISUAL 与 REVIEW15 MECH 全文相关段）与 R79 diff / PvZ Coin.cpp。

## 0. 结论（先给 lead）

**FAIL — 第十六轮视觉 / 坐标 / 宽屏席：1 个新 FAIL 根因 \`REVIEW16-VIS-01\`（R79 新引入的一帧视觉回归）。**
R79 的**核心修复本身双窗逐 tick 复验通过（PASS）**：collected sun 79 帧、Gold/Silver/Diamond 各 71 帧，scale/alpha 均等于“上一帧 token 位置到目标”的 pre-move 距离经源 clamp，**800 与 1280 wide 的逐帧 scale/alpha 序列 hash 逐字相同**（sun \`DF0B209726244212\`、Gold/Silver \`5D50A1668E4B3B44\`、Diamond \`8AF46B85783AF84C\`），末帧源锚 \`.601004839/.420703381\` 双窗一致。但 R79 把 \`Collected\` 的 scale/alpha 直接读 \`CollectionDistance\`（默认 0），**任何“已 Collected、但这一帧还没跑过第一次 UpdateSuns/UpdateCoins”的同步都会缩到 0.5×valueScale、alpha .35 一帧**；本席用独立探针在双窗复现了 3 个断言失败（点击后零 tick 渲染帧的太阳/金币；AutoCollect 天空阳光首帧），并发现旧 **R74 像素遮挡探针因此从 262/0 变成 260/1**（\`sun25-silver-repro/after-click\`，click 后无 Step 的冻结帧）。按 FIDELITY_GATES “发现任何一处 → 打回修复”，本轮判 **FAIL**。

| 本轮 fresh 检查（7679d3d） | 结果 | 证据（\`D:\all\项目\DSH工作区\`） |
| --- | --- | --- |
| 官方 \`R49W5M1Probe\` 800×600 | exit0；**111 pass / 0 fail**；VALUES 91/0；R79 anchors PASS | \`runs\w5rev16vis_800\run.log:1383,1390,1392\` |
| 同探针 1280×720 \`-Wide -NoBuild\` | exit0；**111 pass / 0 fail**；同 anchors；wide viewX −80.246 / parentOffsetX −133 | \`runs\w5rev16vis_1280\run.log:1383,1390,1392\` |
| **本轮独立探针 \`W5Review16VisualProbe\`** | 双窗各 exit1：**45 pass / 3 fail**（A/B 全 PASS；C/D 的新 FAIL 见 §2） | \`runs\w5rev16vis_p800\run.log\`（1090 行，FAIL :537,557,710、SUMMARY :729）；\`…p1280\run.log\` 同行号 |
| 旧 \`R105LimbCoordsProbe --case=all\` 双窗 | 各 exit0；**51 checks / 0 fail** | \`work\w5-review16-visual-r141\runs\w5rev16vis_r105_{800,1280}.log:176\` |
| 旧 \`R74PunctZProbe --case=all\` 800 | exit1；**261 checks / 260 pass / 1 fail**（上轮 262/0）；FAIL=\`sun25-silver-repro/after-click\` 像素遮挡（R79 同根，§2.4） | \`work\w5-review16-visual-r141\runs\w5rev16vis_r74_800.log:186,2783\` |
| R79 已改未跑的旧探针 \`R60SunCardProbe\` / \`R80CoinRenderProbe\` 800 | exit0；**71/0** / **47/0** | \`…\runs\w5rev16vis_r60_800.log:397\`；\`…r80_800.log:232\` |
| build / Core（7679d3d） | build exit0（0 err / 0 warn）；Core **1935 passed / 0 failed** | \`work\w5-review16-visual-r141\build.log\`、\`core.log\` |
| 静态门禁 | CoordinateGate PASS 202 files；LevelIdGate PASS 183 files | \`…\coordinate-gate.log\`、\`levelid-gate.log\` |
| **10998c6 原 HEAD** | \`dotnet build PVZGodotZP.sln\` **exit1：5×CS0117 MathF.Clamp 不存在**（tests\World5M1CoreTests.cs:96,120,121,132,133）；lead 7679d3d 已修（§3） | 本席命令输出；7679d3d commit |
| 工作树 / 提交 | 本席未改 production/test、未 commit；仓库内只新增本文档 | 本会话命令 |

**判定边界**：本席只裁 5-1 视觉 / 坐标 / 宽屏与 R79 相关回归；全项目发布仍由 lead 综合其他两席与全量门禁（validate/selftest/golden/capability 未由本席 fresh 运行）。

## 1. R79 pre-move CollectionDistance 修复复验（PASS，双窗逐 tick）

### 1.1 代码口径（只读核对）

- \`src\Actors\SunCoin.cs:146-153\`：\`SunToken\` 新增 optional \`float CollectionDistance = 0f\`（record 末尾）；\`src\Level\LevelRuntime.Coins.cs:44-47\`：\`CoinToken\` 同字段。
- \`src\Level\LevelRuntime.Update.cs:177-200\`：collected 分支用**移动前** \`dx,dy\` 算 \`distance\`，到账判定不变，存活的 moved token 写入 \`CollectionDistance = distance\`。
- \`src\Level\LevelRuntime.Coins.cs:678-703\`：Gold/Silver/Diamond 同构；\`distance\` 用移动前 \`deltaX/deltaY\`，\`coin with {X=nextX,Y=nextY,CollectionDistance=distance}\`。
- \`src\Presentation\Actors\SunSprite.cs:60-66\`：collected 用 \`sun.CollectionDistance\` 作 \`CollectedScaleForValue(sun.Value, distance)\` 与 alpha；非 collected 不变。\`CoinSprite.cs:83-88\` 同。
- 原版 \`PvZ\Lawn\Coin.cpp:670-689\`：先 \`aDeltaX/Y=abs(mPos−dest)\`、移动 \`/21\`、再 \`mCollectionDistance=sqrt(preDelta)\`；\`:717-729\` 用此值判 ScoreCoin 与 mScale；\`:775-780\` alpha。\`:1047-1054\` \`Collect()\` 只置 \`mIsBeingCollected\`，不改 mScale/mCollectionDistance。\`:5004-5009\` Update 跳过 \`mDead\`；\`:6180-6185\` Draw 跳过 \`mDead\`。

### 1.2 本轮独立重导（不读 \`CollectionDistance\` 验证，自己用上一帧 token 位置算 expected）

独立探针 A（真实 5-1，真实 chooser→Battle，seed 20261213，stop waves/sky；自然首枚天空阳光在 battle tick 591 出现自 \`(411,60)\` value25；真实 \`CollectSunAt\`；每 \`rt.Step()\` 后调真实 \`SyncSunViews\`）：

- 79 个可见帧，**每帧** \`Player.Scale.X/Opacity\` == 源 clamp(\`pre=Dist(prevToken, (45,30))\`)；**mismatch 0**，maxScaleErr=0，maxAlphaErr=0，maxViewErr=0。
- 末可见帧：\`pre=8.16901684\`，\`post=7.78001785\`，scale **0.5**，alpha **0.349999994**；800 viewX=tokenX=52.7540131；wide viewX=−80.2459869=tokenX−133，visibleDist=7.78001785==post；p==1 仅末帧 1 个；下一条 tick 到账（Sun 50→75，count=1）。
- 800 与 wide 逐帧 (pre,scale,alpha) FNV hash **DF0B209726244212** 逐字相同；firstBelow 两窗同为 60（R79 后 wide 中段曲线与 800 相同，不再是 800:60 / wide:64）。
- 证据：\`runs\w5rev16vis_p800\run.log\` 与 \`…p1280\` 的 A 段：:183-186（SIG :186）；OBS 末帧：\`pre=8.16901684 … scale=0.5 alpha=0.349999994\`；R49 同值 \`:1383\`。

独立探针 B（3 币种，真实 \`SpawnCoinForTest(kind,300,300,Coin)\`→真实 \`CollectCoinAt\`→每 Step+真实 \`SyncCoinViews\`；每帧 expected 由**上一帧** token 位置到 \`(39,558)\` 的 pre 距离重算）：

| kind | 可见帧 | miss（scale/alpha） | viewMiss | 末帧 pre | 末帧 post | 末帧 scale / alpha | 双窗 hash |
| --- | ---: | ---: | ---: | --- | --- | --- | --- |
| Gold | 71 | 0 | 0 | 12.0200968 | 11.4476995 | **0.601004839 / 0.420703381** | 5D50A1668E4B3B44 |
| Silver | 71 | 0 | 0 | 12.0200968 | 11.4476995 | 同 Gold | 5D50A1668E4B3B44 |
| Diamond | 71 | 0 | 0 | 12.077774 | 11.5026512 | 0.60388869 / 0.422722101 | 8AF46B85783AF84C |

- wide：末帧 \`CoinSprite.Position.X=−133\`（=−rootX）、visibleDist==post（Gold/Silver 11.4476976，Diamond 11.5026512）；800 parentX=0。全飞行 \`Position == −rootX*p\`（p 用 post-move 距离归一化）viewMiss=0（wide maxViewErr 1.3e-5）。
- 金币绘制路径：Gold/Silver \`Player.Visible=false, UsesDollarFace=true\`；Diamond \`Player.Visible=true, UsesDollarFace=false, Player.Scale/Opacity==AppliedScale/Alpha\`（双窗 PASS）。
- 钱包/到账：Gold 0→5；Silver 5→6；Diamond 6→106；各 71 帧、credit 一次。
- 证据：\`…p800\run.log\` / \`…p1280\run.log\` B 段（Gold SIG :357，Diamond SIG :389；每币 per-tick/last 行相邻）。
- R49 官方双窗同值：800 \`:1390\`：\`collectionDistancePre=12.0200968\`、\`AppliedScale=0.601004839\`、\`AppliedAlpha=0.420703381\`、\`sourceGoldAnchor=True\`；wide 同 scale/alpha、\`parentOffsetX=-133.000\`。\`:1383\` SUN：\`collectionDistancePre=8.1690\`、\`PlayerScale=0.5000\`、\`PlayerOpacity=0.3500\`（双窗）。

### 1.3 未采集 / 其他 R78 契约（仍 PASS）

- 未采集 SunSprite.Position==token（800 与 wide 均不偏移）；未采集 CoinSprite parent Position=0；\`SunCollectTarget=(45,30)\`、\`CoinCollectTarget=(39,558)\` 双窗固定；scene root=rootX 133（wide）。
- R105 双窗 51/0（非采集太阳 view/target 不回退）；R49 111/0 仍包含 layer/z/动画等既有项。

## 2. 新 FAIL — \`REVIEW16-VIS-01\`（R79 新引入）：Collected 但尚未 Update 的帧读 \`CollectionDistance=0\` → scale .5×valueScale / alpha .35 一帧

### 2.1 根因（代码）

- R79 后 \`SunSprite.Apply\`（\`src\Presentation\Actors\SunSprite.cs:60-66\`）与 \`CoinSprite.Apply\`（\`CoinSprite.cs:83-88\`）对 **任何** \`Collected\` token 都用 \`CollectionDistance\` 计算 scale/alpha；字段默认 **0**（\`src\Actors\SunCoin.cs:153\`、\`src\Level\LevelRuntime.Coins.cs:47\`）。
- 但多处会先把 token 置 \`Collected=true\` 并**立即/同一渲染帧**被 \`SyncSunViews/SyncCoinViews\` 同步，而第一次 \`UpdateSuns/UpdateCoins\` 尚未给它写 CollectionDistance：
  - **点击**：\`_GuiInput\`→\`HandleBattleClick\`（\`src\Level\LevelScene.cs:3583,3899+ / 3920,3939\`）→\`CollectSunAt\`（\`LevelRuntime.Battle.cs:724-739\`，只 \`with { Collected = true }\`）或 \`CollectCoinAt\`（\`Coins.cs:546-562\`→\`BeginCoinCollection\` \`:520-535\`，只 \`with { Collected = true, FadeTicks = 0 }\`）。
  - \`LevelScene._Process\`（\`src\Level\LevelScene.cs:2843-2886\`）**每个渲染帧无条件**在 \`AdvanceRuntime(delta)\` 后调 \`SyncSunViews()/SyncCoinViews()\`（:2885-2886）；而 \`SimClock.Advance\`（\`src\Core\SimClock.cs:29-60\`）可以返回 **0 tick**（delta 未凑满 10ms：Slow 0.3×60fps≈5ms/帧、>100Hz 显示、掉帧/卡顿、\`LevelRuntime.Advance\` :15-24）。该帧就会以 Collected+CollectionDistance=0 同步。
  - **Auto Collect**（r109）：\`LevelRuntime.SettingsR109.cs:29-36\` 在 spawn 时即 \`sun with { Collected = true }\`。天空阳光在 \`UpdateSuns\` **循环之后**才 \`_suns.Add(AutoCollectSunIfEnabled(skySun))\`（\`LevelRuntime.Update.cs:325-327\`，UpdateBattle 调 UpdateSuns :43、UpdateCoins :45、AdvanceLevelEndSequenceMowerCoins :84）；同 tick 的 Sync 必然看到 Collected 且 CD=0 → **每次天空阳光固定一帧 .5/.35，下 tick 才恢复**。
  - 同根（读码，未单独断言）：\`UpdateCoins\` 的 FROM_PRESENT age>=80 → \`BeginCoinCollection\`（\`Coins.cs:705-719\`）、LAWNMOWER_COIN 创建即 \`BeginCoinCollection\`（\`Coins.cs:471-478\`，随后 \`AdvanceLevelEndSequenceMowerCoins\` 在 UpdateCoins 之后同 tick 添加）、\`AutoCollectMoneyAfterLevelAward\`（\`:609-625\`）同理。
- 源对照：\`Coin::Collect()\`（PvZ \`Coin.cpp:1047-1054\`）只置 \`mIsBeingCollected\`，**不改 mScale**（CoinInitialize \`:53-69\` 设 mCollectionDistance=0、mScale=1）；\`mScale\` 只在 \`UpdateCollected\`（\`:728-729\`）由 pre-move \`mCollectionDistance\` 更新（sun 为 \`clamp(d,*.05,.5,1)*sunScale\`）。因此**源里不存在 “distance=0 时 scale=.5×valueScale” 的状态**：Collected 尚未 Update 的帧源仍是站立 mScale（25 天空阳光=1；mIsBeingCollected=true 时 GetColor 会用 mCollectionDistance=0 → alpha .35，这一点项目 alpha .35 恰好与源 quirk 一致，但 **scale .5 无源依据**）。R79 之前旧代码用几何 distance（站立位置→目标，很远）→ clamp → 1/1，所以该 .5 帧是 **R79 新增回归**。

### 2.2 双窗实测（独立探针 C/D；\`W5Review16VisualProbe\`）

独立探针（受控、真实 5-1 Battle、\`Engine.TimeScale=0\`、真实 \`SpawnSun\`/\`SpawnCoinForTest\`/\`CollectSunAt\`/\`CollectCoinAt\`/私有 \`SyncSunViews\`/\`SyncCoinViews\`）：

| 场景 | 站立/点击前 | 点击后（未 Step，直接真实 Sync=零 tick 渲染帧） | 下一真实 Step 后 | 双窗 |
| --- | --- | --- | --- | --- |
| C sun25 @(400,300) | scale **1 / alpha 1** | **0.5 / 0.349999994**（token.Collected=True, CollectionDistance=0, token.Scale=1） | scale 1 / alpha 1（pre=446.01） | 800/1280 同 |
| C Gold @(320,300)→AddCoin top-left(310,292) | 1 / 1 | **0.5 / 0.349999994**（CD=0） | scale 1 / alpha 1（cd=379.73） | 同 |
| D AutoCollect 天空阳光（value25，skyCountdown=1，真实 Step spawn） | tokenScale=1 | **0.5 / 0.349999994**（CD=0） | scale 1 / alpha 1（cd=433.04） | 同 |
| D AutoCollect produced sun（helper 直接 SpawnProducedSun 后立即 Sync） | tokenScale=.4 | view **.5** / .35（CD=0） | 1 / 1 | 同 |

- **真实 \`_Process\` 慢速复现（非合成）**：\`Engine.TimeScale=0.3\` 后在 process_frame 信号边界（\`_Process\` 之前）真实调用 \`CollectSunAt\`，等 1 帧让该帧的 \`_Process\` 跑完再读：\`trials=2 zeroTickTrials=2 flashTrials=2 stepTrials=0\`（两次零 tick 帧都读到 **scale 0.5 / alpha 0.349999994**，\`tick\` 没变、cd=0）。证据：\`runs\w5rev16vis_p800\run.log:558-562\`（p1280 同行号）。
- 关键 FAIL 行：\`…p800\run.log:537,557,710\`（p1280 同）；OBS：\`:536,556,709\`；SUMMARY \`:729\`（45 pass / 3 fail）。截图：\`runs\w5rev16vis_p800\w5rev16vis_p800_{sun_zero_tick_click_frame,coin_zero_tick_click_frame,autocollect_sky_sun_first_frame}.png\`（p1280 同名，双窗皆存）。
- 影响：Slow 模式（30 TPS，S 键切换）下每次点击有约一半机会命中零 tick 渲染帧 → 阳光/金币缩到 0.5×valueScale、淡到 .35 一帧（下一 Step 恢复 1/1）；>100Hz 显示、卡顿后同样可能；AutoCollect 开启时**每枚天空阳光必现一帧**。一帧（10–16ms）量级，低–中；但使旧 R74 像素 oracle 变红（§2.4）。

### 2.3 旧 R74 像素遮挡探针回归（同根）

- HEAD 7679d3d 重跑 \`R74PunctZProbe --case=all\` 800×600：**261 checks / 260 pass / 1 fail**（上轮 f38ca99 时 262/0）。
- FAIL：\`sun25-silver-repro/after-click\`（\`work\w5-review16-visual-r141\runs\w5rev16vis_r74_800.log:186\`，SUMMARY :2783）。该探针 \`Engine.TimeScale=0\`（R74 :180），真实 \`Click\`（:121-135）之后在同 tick 做 occlusion（:561-562）→ 点击后太阳 Collected 且未 Step。
- 观测：上轮 after-click \`earlyVisiblePx=7635, earlyBox=(347,310)-(451,410), lateModelWinPx=1018, earlyModelWinPx=94, lateDecisivePx=596\` → PASS；本轮 \`earlyVisiblePx=1692, earlyBox=(375,337)-(423,382), lateModelWinPx=18, earlyModelWinPx=28, tiePx=18, lateDecisivePx=0\` → FAIL。太阳像素可见量 7635→1692（约 0.5 缩放 → 面积约 1/4），正是 R79 零 tick 点击帧缩到 .5/.35 的直接表现；结构 z/索引检查仍 PASS（Sun idx0 < Coin idx1、child z=0）。R74 没有生产改动，FAIL 归入 \`REVIEW16-VIS-01\` 同一根因，不另立项。

### 2.4 复现（最短）

1. 独立探针：\`work\r142-review16-visual-scratch.ps1\`，\`-Scene res://src/Dev/W5Review16VisualProbe.tscn\`（本席仓库外 \`scratchproj\src\Dev\W5Review16VisualProbe.cs/.tscn\`），800/1280 各 exit1，3 FAIL。
2. 手动：任何 5-1 Battle → 按 S 进入 Slow（Engine.TimeScale=0.3）→ 点一枚阳光/金币 → 点击帧缩半、变淡一帧后恢复；或 Settings → Auto Collect ON → 等天空阳光，首帧 .5/.35 再变 1/1。
3. 旧探针：\`work\r142-review16-extra.ps1 -Scene res://src/Dev/R74PunctZProbe.tscn -Extra '--case=all'\` → 260/1，FAIL 在 \`sun25-silver-repro/after-click\`。
4. 建议修复方向（未改码）：给“尚无 CollectionDistance”的状态加显式未设哨兵（如 -1 / bool HasCollectionDistance），collected 但未设时保持站立显示（token.Scale / alpha 1 或 fade），等第一次 UpdateSuns/UpdateCoins 后再走 pre-move 公式；或在零 tick 帧不重算显示。不能以 0 同时当“未设”和“距离为 0”。

## 3. 10998c6 原 HEAD 不可 build（已由 7679d3d 修复，记录在案）

- 开工 HEAD=10998c6，\`git status\` 空；首跑 lead runner（build sln）→ \`R142 BUILD FAIL exit=1\`，5× \`CS0117 “MathF”未包含“Clamp”的定义\`，全部在 \`tests\PVZGodotZP.Core.Tests\World5M1CoreTests.cs:96,120,121,132,133\`（环境 \`dotnet --version\`=10.0.405）。即 R79 报告所称 “Core 1935/0 / build exit0” 在 committed 10998c6 上不成立（测试文件用了不存在的 MathF.Clamp；生产 csproj 不含 tests 可能仍可编译）。
- 已向 lead 上报；lead 提交 **7679d3d**（\`fix(tests): R80 — replace unavailable MathF.Clamp with Math.Clamp; restore solution build/Core\`，仅 tests 5 处）。本席在 7679d3d fresh：\`dotnet build PVZGodotZP.sln\` exit0 0 err/0 warn；\`dotnet test --no-build\` **1935 passed / 0 failed**；随后所有双窗运行均在 7679d3d。
- 判定：10998c6 是 build gate FAIL（已关闭）；7679d3d 未改生产逻辑（diff 仅测试 Math.Clamp），本席最终 FAIL 仍由 §2 的 \`REVIEW16-VIS-01\` 决定。

## 4. 本轮换的新方法 / 新角度（gate §0.6）

1. **不只复读 \`CollectionDistance\`**：逐 tick 用**上一帧 token 位置**独立重算 pre-move 距离/scale/alpha，再去比 sprite 的 \`Player.Scale.X/Opacity\`（sun）或 \`AppliedScale/Alpha\`（coin）；同时校验 token 落盘字段；800/1280 逐帧 hash 相同（新增跨窗同序列证据）。
2. **零 tick 渲染帧 × 点击**：由 \`_Process\` 每帧无条件 Sync + \`SimClock.Advance\` 可返回 0 tick 推出“Collected 但未 Update”的帧，构造/实测了该状态（直接 Sync；并在真实 \`_Process\` + \`Engine.TimeScale=0.3\` 下 2/2 次复现 .5/.35）。
3. **AutoCollect 天空阳光 spawn 顺序**（\`UpdateSuns\` 末尾 spawn → 同 tick Sync）发现固定首帧闪烁；produced/from-present/lawnmower 读码列为同根候选。
4. **旧 R74 像素遮挡 oracle fresh 重跑**：数值上把“半透明小太阳”在真实合成照片里量出来（earlyVisiblePx 7635→1692；overlap 模型从 lateDecisive 596 变 0），不是只看属性。
5. **R79 顺带改过但未跑的 R60/R80 探针 fresh**：R60 71/0、R80 47/0；R105 双窗 51/0；R49 双窗 111/0。

## 5. 残余 / 未证（不写成 PASS）

- 未跑（本轮不扩跑）：Core golden 30/0、validate-data、selftest 239、capability、save golden、R102/R108/R113/R114/R175 等旧探针；未跑 R74 wide（该探针为 800 像素 oracle）、未跑 R60/R80 wide；未做 1920×1080、HD、中文、全屏、5-2..5-10、自然通关整关、人耳听感/录屏。
- 同根未单独断言：FROM_PRESENT age 80、LAWNMOWER_COIN、LevelAwardAutoCollect → 读码一致，未逐一造双窗失败样本。
- 本席只裁视觉/坐标/宽屏；R79 机制语义（pre-move 里程）与 R80 test fix 的最终合并由 lead 与 MECH/DATA 席汇总。
- 截图只做了 3 张关键 zero-tick/AutoCollect 证据并目视一张（缩小的太阳）；未逐张放大裁图/像素计数（R74 有数值计数）。

## 6. 复现命令与证据索引

\`\`\`powershell
# 官方 R49 双窗（7679d3d）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev16vis_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev16vis_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
# 本轮独立探针（仓库外 scratch；先建后 -NoBuild）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review16-visual-scratch.ps1 -Tag w5rev16vis_p800 -Locale en -Resolution 800x600 -TimeoutSec 900
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review16-visual-scratch.ps1 -Tag w5rev16vis_p1280 -Locale en -Resolution 1280x720 -Wide -TimeoutSec 900 -NoBuild
# 旧探针（800；R105 另加 1280）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review16-extra.ps1 -Tag w5rev16vis_r105_800 -Scene res://src/Dev/R105LimbCoordsProbe.tscn -Res 800x600 -Wide 0 -Extra '--case=all'
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review16-extra.ps1 -Tag w5rev16vis_r74_800 -Scene res://src/Dev/R74PunctZProbe.tscn -Res 800x600 -Wide 0 -Extra '--case=all' -TimeoutSec 600
\`\`\`

| 证据 | 路径 / 行 |
| --- | --- |
| R49 800 / 1280（111/0） | \`D:\all\项目\DSH工作区\runs\w5rev16vis_800\run.log:1383,1390,1392\`；\`…\w5rev16vis_1280\run.log\` 同行 |
| 本轮独立探针 800 / 1280（45 pass/3 fail） | \`…\runs\w5rev16vis_p800\run.log\`（:186 sun SIG；:357/389 coin SIG；:536-537 sun zero-tick；:556-557 coin zero-tick；:558-562 slow 真 loop；:709-710 AutoCollect；:729 SUMMARY）；\`…p1280\run.log\` 同行 |
| 探针源码（仓库外） | \`work\w5-review16-visual-r141\scratchproj\src\Dev\W5Review16VisualProbe.cs\` / \`.tscn\` |
| R74 回归 | \`work\w5-review16-visual-r141\runs\w5rev16vis_r74_800.log:186,2783\`；debug 图 \`…\out\w5rev16vis_r74_800\debug\*after-click*.png\`；上轮 \`work\w5-review15-visual-r141\runs\w5rev15vis_r74_800.log\` after-click 7635/0 |
| R105 | \`work\w5-review16-visual-r141\runs\w5rev16vis_r105_{800,1280}.log:176\` |
| R60 / R80（R79 改后未跑，本席补跑） | \`…\runs\w5rev16vis_r60_800.log:397\`；\`…\w5rev16vis_r80_800.log:232\` |
| build / Core / gates | \`work\w5-review16-visual-r141\{build.log,core.log,coordinate-gate.log,levelid-gate.log}\` |
| 关键源码 | \`src\Presentation\Actors\SunSprite.cs:60-66\`；\`CoinSprite.cs:83-88\`；\`src\Level\LevelRuntime.Update.cs:177-200,325-327\`；\`LevelRuntime.Coins.cs:44-47,678-703,471-478,520-535,705-719\`；\`src\Level\LevelScene.cs:2843-2886\`；\`src\Core\SimClock.cs:29-60\`；\`src\Actors\SunCoin.cs:146-153\`；\`src\Level\LevelRuntime.SettingsR109.cs:29-36\`；\`src\Level\LevelRuntime.Advance.cs:15-24\` |
| 原版 | \`PvZ\Lawn\Coin.cpp:53-69,670-689,717-729,775-780,1047-1054\`；\`PvZ\Lawn\Board.cpp:5004-5009,6180-6185\` |
| 文件 hash（7679d3d） | SunSprite.cs \`DA7454A031AACBCB…\`；CoinSprite.cs \`8CF144B129225E8E…\`；LevelRuntime.Update.cs \`48088A6EE3689318…\`；LevelRuntime.Coins.cs \`77F0CDF716BBDEA8…\`；LevelScene.cs \`A85C815DC549C77E…\`；SunCoin.cs \`AB26A45FC98C6ED7…\`；World5M1CoreTests.cs \`C013CEAD517BE71C…\` |

**最终判定：第十六轮视觉 / 坐标 / 宽屏席 FAIL。** 新 FAIL **REVIEW16-VIS-01**（R79 引入：点击零 tick 渲染帧 / AutoCollect 天空阳光首帧的 Collected-but-not-yet-Updated 读 CollectionDistance=0 → scale 0.5×valueScale + alpha .35 一帧；令 R74 after-click 像素 oracle 回归）；R79 的 pre-move scale/alpha 修复本身双窗逐 tick 全部 PASS（hash 逐字同、锚值正确）；10998c6 的 5×CS0117 build blocker 已由 7679d3d 修复并 fresh build/Core 1935/0 通过。
