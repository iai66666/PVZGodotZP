# W4 独立验证 #3 — 视觉 / 坐标 / 宽屏派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（本席=视觉/坐标/宽屏，成员 w4-review3-visual）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=fdf915b5e64490603006547b51a172d38d96251b`（fdf915b）；开始时 `git status --short` **0 行**。**只读**：未改 production/test、未 commit；只新增本报告，辅助脚本/截图只在 `D:/all/项目/DSH工作区/work/r3vis` 与 `runs/r3vis_*`（不在主仓）。
> 本席 fresh 重新 `dotnet build PVZGodotZP.csproj --nologo -v q` → exit 0、0 errors、104 warnings；全部以下探针都是**新 tag、独立 APPDATA/存档、真正的 Windows 窗口**（不是 headless），默认 en / HD off / 非全屏，800x600 与 1280x720 -Wide。
> 时间：2026-12-24 01:34–01:45 +08:00。口径同前两轮：`[S]`=本地 PvZ-Portable `work/pvz_research/_src/PvZ-Portable/src` 源码；`[P]`=本席本次实跑/复算。未运行原版 exe/录屏，不把 `[S]` 说成实机录屏。

## 0. 结论（先给 lead）

**不通过（FAIL）。** 第一轮 F1/F2、第二轮 N-V1 与既有宽屏/字幕/1-5 修复均已 fresh 复验通过；Yeti 重玩预览/待机、Yeti 影子和 RAKE 可见性也已看到真窗。但 **Digger 的 review2 后自列残项仍在，并新增发现 Digger/Yeti 的全身镜像缺失**；另 R161 RAKE 宽屏探针自身有 3 条硬编码像素区域失败（产品画面无此失败）。

- **R3-V1（FAIL，旧残项仍在）Digger 地面影子仍用普通僵尸分支，不是源 Digger 分支。** `actors.json` Z_18 仍 `offsetX=8, backwardsOffsetX=-4, offsetY=100`（`src/Data/GameData/actors.json:11456-11465`）；实际定义方法 @X=9.5,Y=390 得前向 `(+23,+92)`、backwards 参数 `(+11,+92)`。源码 `Zombie.cpp:9452-9462,9559`：Digger 前向 `X+17,Y+5+92=+97`、IsWalkingBackwards `X+14,Y+97`。实际桥接在 STUNNED/WALKING 还传 forward（`ActorSceneBridge.cs:281-282` 只加 Yeti 特例），得 **X 偏右 9 px、Y 高 5 px**。详见 §2.1。
- **R3-V2（FAIL，旧残项仍在）Digger 出土（RISING/RISE_WITHOUT_AXE）的源裁剪完全没实现。** `ApplyVisualState` 的 bodyClip 只有 GraveRising/池/海豚/潜水（`PlantZombieActors.cs:1874-1923`），无 Digger 分支；R151 fresh 真窗在 timer=130、alt=-120 的 `digger_rising` 帧已可见完整头部与上身/手/镐（`runs/r3vis_151_{43,169}/…_digger_rising.png`），不是源裁剪下仅剩的极顶部像素。源 `Zombie.cpp:6135-6146` 在 `mPhaseCounter>20` 要 `mClipHeight=-mAltitude`。详见 §2.2。
- **R3-V3（FAIL，本轮新发现，跨 Digger/Yeti）反向行走时的全身镜像和 +90 原点补偿缺失。** 源 `Zombie.cpp:5333-5368`：`anOpposite=IsWalkingBackwards()` → `anOffsetX+=90*scale`、overlay `m00=-scale`（面对右、朝右走）。端口 `PlantZombieActors.cs:2702-2730` 的 `ApplyMindControlPose` 只在 `dancingIn ^ State.MindControlled` 时这样做；Digger 的 RISING/STUNNED/WALKING(33/36/37) 与 Yeti 的 RUNNING(91) 都不是 mind-controlled，故仍朝左、少 +90 内容 px。Yeti fresh 截图 `replay_yeti_running_91.png` 与 `replay_yeti_walk_in.png` 同朝左，尽管日志 X 488.804→489.28 向右走；Digger fresh `digger_stunned.png/digger_rising.png` 也朝左。详见 §2.3。
- **R3-V4（仅探针 FAIL，非产品视觉 FAIL）R161 RAKE 宽屏跑出 30/3、exit 1。** 800x600 是 33/0、exit0；1280x720 fresh 的 3 条都是 `changedPixels=0`，因 `R161RakeProbe.cs:181-193,308-311` 把内容局部坐标 (460,480) 当 1280x720 截图坐标，未映射 root offset/缩放。RAKE 在 fresh 1280 真窗可见、有动画（PIL 全图差分 1232 px，bbox 658..782×643..683）。需修探针后重跑，否则“R161 已双窗”不成立。详见 §2.4。
- **已 fresh 通过**：R151 49/0 双窗（隧道粒子附着/跟随/脱离状态与位置通过；Yeti/Digger 上述静态盲点未被其断言覆盖）；R160 38/0 双窗；R159 57/0 双窗（N-01 splash 落点已正确、F2 rain offset 正确）；R141Fog 67/0 双窗（软云、16:9 右缘覆盖）；R113 dave 18/0 双窗；R146 50/0 双窗；R156 33/0 双窗；另自然 finished-profile 真窗跑到 Battle，19 只预览含 Z_20。逐项见 §3。
- **发布判定**：至少 R3-V1/V2/V3 三项产品视觉 FAIL，按 FIDELITY_GATES §4 必须打回；R3-V4 修探针后再跑宽屏。本席只给视觉/坐标/宽屏结论，不代替机制/数据席。

## 1. 本轮 fresh 运行清单

runner 一律 `D:/all/项目/DSH工作区/work/r142-chooser-rerun.ps1 -Locale en -TimeoutSec 300 -NoBuild`，800x600 用默认、1280x720 加 `-Wide`。

| 新 tag | Scene | 实测结果（run.log） | 出口 |
|---|---|---|---|
| `r3vis_151_43` / `r3vis_151_169` | R151SplitStarDiggerProbe | R151 SUMMARY pass=49 fail=0 ×2；DIGEST 相同（tick=1085 spX=200 spMuzzle=61.6 … diggerX=100 diggerState=37） | 0 / 0 |
| `r3vis_160_43` / `r3vis_160_169` | R160World4YetiReplayProbe | R160 YETI REPLAY SUMMARY pass=38 fail=0 ×2 | 0 / 0 |
| `r3vis_159_43` / `r3vis_159_169` | R159World4Level410Probe | R159 STORMY410 SUMMARY pass=57 fail=0 ×2 | 0 / 0 |
| `r3vis_161_43` / `r3vis_161_169` | R161RakeProbe | 43: **33/0**；169: **30/3**（3 条像素 FAIL，见 §2.4） | 0 / **1** |
| `r3vis_146_43` / `r3vis_146_169` | R146VasebreakerProbe | R146 VASEBREAKER SUMMARY pass=50 fail=0 ×2 | 0 / 0 |
| `r3vis_fog_43` / `r3vis_fog_169` | R141FogProbe | R141 SUMMARY pass=67 fail=0 ×2；alphaRangeOk=True | 0 / 0 |
| `r3vis_dave_43` / `r3vis_dave_169` | R113LevelFeelProbe -Mode dave | R113 SUMMARY case=dave checks=18 failures=0 ×2 | 0 / 0 |
| `r3vis_156_43` / `r3vis_156_169` | R156BowlingLayerProbe | R156 SUMMARY checks=33 failures=0 ×2；`zs=7,17,27,37,47` | 0 / 0 |

真窗补充：
- `r3vis_live410_yeti_preview_169`：外部只读 `work/ivis-live-capture.ps1` + **R160 生成的 finished profile**（Level40, AdventureFinished=true），`--level=4-10 --window-size=1280x720 --capture-seconds=5`，14 张可用帧（helper 的 frame_0000 因目录未建保存失败，log 有该次 ERROR；与产品无关），frames.json 记录 Intro→LawnLay→ReadySetPlant→Battle。log：`PROFILE loaded … level=40 …`、`LEVEL street preview actors=19 … Z_20x1(c=1)`；这是前两轮没做到的**自然 finished-profile 预览真窗**。frames `frame_0001.png`/`frame_0003.png`（Yeti 在右中侧，待机姿态随时间有差异）。
- `r3vis_live15_bowl_43` / `r3vis_live15_bowl_169`：1-5 `--start-phase=battle --auto-demo`，各 28 张 Battle 帧（3 张抽看）；43 帧 0012 有红 Explode-o-Nut，169 帧 0012 红坚果/帧0021 黄坚果的脚下暗影可见。
- 本席独立数值辅助：`work/r3vis/numericcheck`（外部 net10 小控制台，引用当前 built PVZGodotZP/Core/GodotSharp，不写主仓）实际调用 `ActorDefinition.GroundShadowWorldX/Y` 与 `ParticleEffectState`，输出保存 `work/r3vis/numericcheck-output.txt`。它是辅助核对，不替代真窗日志。

## 2. FAIL 明细

### R3-V1（FAIL）Digger 地面影子仍套普通僵尸 DrawShadow 分支

**源码 [S]**（`work/pvz_research/_src/PvZ-Portable/src/Lawn/Zombie.cpp`）：
- `9383-9384`：`aShadowOffsetX=aDrawPos.mImageOffsetX; aShadowOffsetY=aDrawPos.mImageOffsetY+aDrawPos.mBodyY`；`9452-9462` Digger 分支：`aShadowOffsetY+=5`，`IsWalkingBackwards()? aShadowOffsetX+=14 : +=17`；`9559` 最终中心调用 `PvzDrawImageCenterScaledF(..., aShadowOffsetX, aShadowOffsetY+92, ...)`。即源 Digger 前向中心 `(X+17,Y+97)`、反向（RISING/STUNNED/WALKING，`Zombie.cpp:5094-5105`）中心 `(X+14,Y+97)`。普通僵尸的 `+23/+92`（`9506-9516`）分支不适用于 Digger。
- **实现**：`src/Data/GameData/actors.json:11456-11465` 的 Z_18 `shadow` 仍是普通值 `offsetX:8, backwardsOffsetX:-4, offsetY:100`，其 evidence 还写成“DrawShadow default branch for DIGGER”，与源类型分支不符。`ActorDefinition.GroundShadowWorldX/Y`（`src/Actors/ActorDefinitions.cs:508-533`）用 `actorX+VisualRootOffsetX(15)+offsetX(8)=+23`、`actorY+VisualRootOffsetY(-8)+offsetY(100)=+92`；`ActorSceneBridge.cs:281-287` 的 `shadowBackwards` 只有 `MindControlled || (Definition.Yeti!=null && !HasObject)`，**没有 Digger 的 33/36/37**。
- **实际数值（本轮 built DLL 真调用）**：@X=9.5,Y=390，Z_18 得 forward `X=32.5,Y=482`（+23,+92）、方法传 backwards=true 得 `X=20.5,Y=482`（+11,+92）。实跑 `ActorSceneBridge` 对未魅惑 STUNNED/WALKING 传 false，所以实际是 `(+23,+92)`：相对源反向应 `(+14,+97)`，**X 偏右 +9、Y 偏上 5**；前向（WALKING_WITHOUT_AXE 等）实际 `(+23,+92)` 对源 `(+17,+97)` 是 **X 偏右 +6、Y 偏上 5**。两种实际分支都不对。Z_20 的 `-12/5/120 + (15,-28)` 是真 `+3/+20,+92`，本轮未把它误判为错（见 §3）。
- **文件:行**：`src/Data/GameData/actors.json:11456-11465`；`src/Actors/ActorDefinitions.cs:508-533`；`src/Level/ActorSceneBridge.cs:281-287`；`src/Level/LevelScene.cs:1562-1566`（house-entry 同理也无 Digger backward）。R152 自列残项 `docs/DIGGER_TUNNEL_PARTICLE_R152.md:63` 仍在。
- **复现**：`r3vis_151_{43,169}`（49/0 双窗，均没有影子坐标断言，只打印 `shadow=True`）；外部 `work/r3vis/numericcheck-output.txt` 的 Z_18 段。**证据边界**：真窗 R151 截图因场景镜头平移，不能可靠按屏幕像素量影；本条用 built 方法实值 + 源公式判定，按门禁用绝对/源码坐标而非屏幕坐标。

### R3-V2（FAIL）Digger rising clip 仍未实现

- **源码 [S]** `Zombie.cpp:6135-6146`：Digger RISING / RISE_WITHOUT_AXE 时 `mBodyY=-mAltitude`；`if (mPhaseCounter>20) mClipHeight=-mAltitude; else CLIP_HEIGHT_OFF`。scale1、alt=-120 的入口 tick 应底局部 = 121−mClipHeight = **121−120=1**（仅极顶部一点，不是整身），到 landing/timer<=20 才撤。
- **实现缺口**：`PlantZombieActors.cs:1874` 的 `bodyClip` 初始只判 `IsAlive && GraveRising`；`1882-1917` 只补 Dolphin/Snorkel/pool；`1923` `Sprite.SetGraveRiseClip(bodyClip)` 对 Digger 一直传 null。`ActorSprite.cs:1260-1266` 的 `SetAltitude` 只改 Position（`1284-1286`），`1294-1299` 的 ClipBottomLocal 有能力但无 Digger 调用。全 `src/Presentation/Actors` 搜 `SetGraveRiseClip` 无 Digger 分支。
- **真窗复现 [P]**：`runs/r3vis_151_43/r3vis_151_43_digger_rising.png` 与 `runs/r3vis_151_169/r3vis_151_169_digger_rising.png`（R151 `Shot("digger_rising")` 在 TUNNELING→RISING 刚转换后，日志/代码 `state=33 timer=130 alt=-120`）；放大的 `work/r3vis/digger169_rising_bbox.png`、`digger43_rising_full.png` 可见完整头部、帽灯、上身/手/镐（下部只是被窗口底边截掉），无任何贴地裁剪边，只整体下移了 120。`r3vis_151_169…` 的之后 100 tick 以后才到 timer30 alt20（此时源仍 clip，29 以下才撤）；R151 的 49 条只断言 altitude/anim/尾状态，未断言 ClipBottomLocal/像素，所以全绿没有覆盖本条。`docs/DIGGER_TUNNEL_PARTICLE_R152.md:64` 自列仍开。
- **修复方向（供 lead）**：在视觉层按源条件设 Digger 的 ClipBottomLocal（在 mPhaseCounter>20 时用 `(121+altitude)/scaleY` 等价；并保留生/死切换撤 clip、同一 tick 视觉顺序）；不要改逻辑/ActorState。

### R3-V3（FAIL，新）Digger/Yeti 的全身反向镜像 + 90 px overlay 补偿缺失

- **源码 [S]** `Zombie.cpp:5333-5368`：`bool anOpposite = IsWalkingBackwards();`（Dancer 特例除外）；`anOpposite` 时 `anOffsetX += 90*mScaleZombie`，`mOverlayMatrix.m00=-mScaleZombie`；`SetPosition(anOffsetX+30-30s, anOffsetY+120-120s)`。scale1 即 **原位置再向 +X 90 内容 px、并水平翻转整只 body reanim**。`IsWalkingBackwards`（`5081-5108`）：Digger 的 RISING/STUNNED/WALKING(33/36/37) 为真；Yeti `!mHasObject`（91 RUNNING）为真；mind-controlled 为真。
- **实现**：只有 `PlantZombieActors.cs:2702-2730` 的 `ApplyMindControlPose` 会写负 Scale：`var opposite = dancingIn ^ State.MindControlled;`（2721）；然后 `Sprite.Scale = new Vector2(-abs(base.X),base.Y)`、`Position.X +=90*abs(base.X)`（2724-2725）。对 Digger 33/36/37、Yeti 91，`MindControlled=false`、`Dancer=null` ⇒ opposite=false，`2729` 每次强制正 Scale，且从不 +90。全 `src/Presentation` grep 只有这一处负 Scale 赋值；Yeti 没有专属 Presentation 分支，Digger 的 `ApplyDiggerVisual` 也没写 Scale/Position。
- **真窗证据 [P]**：
  - Yeti：`runs/r3vis_160_169/r3vis_160_169_replay_yeti_walk_in.png` 与 `…_replay_yeti_running_91.png`，与 `runs/r3vis_160_43/…` 对照，跑动前后均**头朝左**（举的放大见 `work/r3vis/yeti169_running_bbox.png`）；但 R160 fresh log 同时报 `state=91 timer=0 hasObject=False reverse=True speed=0.8 x 488.804->489.28`（向右），且 `anim_walk` 仍播。源此时应翻转朝右并向 +90。之后 `…_replay_yeti_eating_plant.png` 里它仍朝左吃位于其右侧的 Wall-nut。
  - Digger：`r3vis_151_169_digger_rising.png` / `_digger_stunned.png`（及 43 对应帧）里 Digger 一直面朝左、举镐在左；R151 log 同时报 STUNNED 后 350 tick→WALKING，`WalkReverse=true`、`dx>0`（向右）。源应在 33 起就翻转朝右、+90。
  - 这不是 R151/R160 已有断言的重复：R151 的 F-02 只测 `ZombieBodySpan.From` 命中框（review2 §3.2 已 PASS），R160 只测 snapshot Body/Attack span、shadow 分支与当前 `anim_walk` 名字（`R160…Probe.cs:330-348`）；两者都没读 `Sprite.Scale/Position`。所以 49/0、38/0 与视觉错误可同时成立。
- **影响**：不是纯美观：Digger 出土/眩晕/行走、Yeti 逃跑/攻击的朝右根位置偏 −90 内容 px（按 16:9 的 1.2 倍率约 108 窗口 px），贴图方向相反，影子/命中矩形却按反向算了，导致身体与自身命中框/影子错位感。修在统一共享判定 `ZombieAttackRules.IsWalkingBackwards(ActorInstance)`（Dancer 的特例照旧），别按 level/actorId 硬写；并同步 house-entry 等有镜像的显示路径。

### R3-V4（仅探针 FAIL）R161 RAKE 宽屏 3 条像素断言硬编码 800x600 逻辑区

- **复现**：`& '…/work/r142-chooser-rerun.ps1' -Tag r3vis_161_169 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R161RakeProbe.tscn -TimeoutSec 300 -NoBuild` → exit **1**，`R161 RAKE SUMMARY tag=r3vis_161_169 pass=30 fail=3 seed=20261213`。三条：`pixels: placing the rake changes… changedPixels=0`、`pixels: Rake reanim actually advances visibly… f0->20=0 …`、`clean pixels… maskPlace=0 …`。43 同命令 33/0。
- **原因 file:line**：`src/Dev/R161RakeProbe.cs:181-193` 的 `origin=(BoardGeometry.GridToPixelX(col)+20, GridToPixelY(...))` 是 800x600 **内容局部**；`region = new Rect2I(origin.X-120, origin.Y-40,240,190)` 再去 Intersection `GetViewport().GetVisibleRect().Size`（169 返回 1066.67x600，逻辑）。`:310-313` 第二遍 region2 同样。实际 1280x720 截图像素是物理 1280x720：`WIDESCREEN attach root=LevelScene position=(133,0) size=(800,600) visible=(1066,600)` + 窗口拉伸 1.2；Rake 逻辑 (460,480) 在截图像素约 x=658..782,y=643..683。探头拿旧 region 去裁 1280 图，当然 0。**这是探针 P0 证据 bug，不是 RAKE 产品没画。**
- **独立证明 RAKE 宽屏可见/会动**：我用 PIL 对同 tag 1280x720 原图全幅差分（`work/r3vis/diff_rake.py`）：`r3vis_161_169_rake_before_place.png → r3vis_161_169_rake_placed_f0.png` **1232 px 改变，bbox=(658,643)-(782,683)**（PIL 左闭右开：x658..781,y643..682）；`rake_anim_before→rake_anim_f0` 也 1232 px同 bbox；肉眼 `r3vis_161_169_rake_placed_f0.png / _triggered_f0/f20.png` 底行左有耙、角度从平躺到抬起，与 43 的 `work/…/r3vis_161_43_rake_…` 同源。故本条只打回**探针**：把内容坐标经 `LevelScene` 的内容 root 变换（含 16:9 root offset/1.2 缩放）映射后再裁图，或改在内容 SubViewport 截图；重跑 169 后应 33/0。若不再跑宽屏，不许把 R161 写成“双窗已验证”。

## 3. 前两轮修复 / 本轮新增项 fresh 复验（已验与限制）

### 3.1 雨（F2 + N-01）— fresh 双窗 PASS
- `r3vis_159_43`：`Visual F2 … stageCam=-220.000 boardMx=220.000 offset=-200 expectedOff=-200 tiles=126`；`TimelineTick6000 … stageCam=380.000 boardMx=-380.000 offset=300 expected=300 spawns=39 live=21`。
- `r3vis_159_169`：`stageCam=-87.000 boardMx=87.000 offset=0 expectedOff=0 tiles=126`；`…6000 stageCam=247.000 boardMx=-247.000 offset=200 expected=200`。两窗均 R159 57/0 exit0。截图 `runs/r3vis_159_43/…_intro_init_flash2_100.png`、`runs/r3vis_159_169/…_battle_tick200_flash1_time49_rain_wave.png`（真窗 1280x720，雨/池塘环纹可见）。
- **N-01 已按源修**：fresh 双窗第 1 次 UpdateRain 日志均 `Rain_splash serial=1 … alpha=100 scale=0.708`、`Rain_circle serial=2 … alpha=255 scale=1.000`、`Rain_splash serial=3 … alpha=255 scale=1.000 frames=8`；R159 断言改为 `alpha2/scale2 RNG still consumed; alpha3/scale3 on first, third default`。对照 `Challenge.cpp:4833-4850` 唯一 aSplashReanim 指针语义正确。`src/Core/StormyNightRules.cs:319-331`。

### 3.2 Fog 软云 + 16:9 右缘 — fresh 双窗 PASS（目检 + 数值）
- `r3vis_fog_43/169` 均 R141 SUMMARY 67/0，alphaRangeOk=True；`r3vis_fog_169` log：`copies=2 coveredRight=995.0166 visibleRightLocal=933 singleCopyRight=915.0166 hwBase=625.0166 rootX=133`；43 `copies=1 covered=915 visibleRightLocal=800`。`LevelScene.Fog.cs:86-117` 只呈现多画 x=8 cel，digest 两窗 `F4C94990584C30EA/680669F1E4DD841E` 相同。
- 本席目检 fresh `runs/r3vis_fog_169/r3vis_fog_169_02_battle_full_fog.png`（1280x720）：雾是边缘渐淡的软云；最右 1280 宽全是连续云层，未复现首轮竖缺口；左上/右上 HUD 在雾上，未遮。43 `r3vis_fog_43_02_battle_full_fog.png` 同为软云。软件雾 `…_07_software_fog.png` 存在。
- 说明：16:9 多出的 18.3px+ 是项目延伸（原版只有 4:3），无原版 16:9 可逐像素；本席只证无硬边、coverage 数值与同源 cel。

### 3.3 字幕 / 宽屏居中 — PASS
`r3vis_dave_43/169` R113 18/0。169 log：`ADVICE_CLICK_SHOVEL contentRect=(177,522),(446,54) centerContent=400.00 centerScreen=533.00 expectedScreen=533`；MoreSun 同；43 为 400。目检 `runs/r3vis_dave_169/dave_r3vis_dave_169_advice_shovel.png`：底条贯穿1280，文字居中，未丢。R113 dave 是探针真实窗口截图，非只 headless。

### 3.4 1-5 行层 / 影子 — PASS
`r3vis_156_43/169` 均 33/0，`zs=7,17,27,37,47`，逐行 shadow Z=坚果 Z（row0..4）。另 fresh live 1-5 真窗 43/169 各28帧 Battle；169 `frame_0012.png` 红爆炸坚果/ `frame_0021.png` 黄坚果与脚下暗影可见（43 0012 同）。无新层/影回归；`R156` 无 PNG，视觉由 live 帧补。

### 3.5 Yeti（R160）— 影子/待机/动画/死亡表现「大部分 PASS，但朝右镜像 FAIL 见 R3-V3」
- fresh R160 双窗 38/0 exit0，log：running shadow item `(509.28,482)` = `X+20,Y+92`（Yeti 反向影子分支正确）；前行 `X+3,Y+92`；预览真实 `Z_20` actor：`1350 HP, anim_idle, visible, timer 1500..2000`；`street preview Count=19 / Capacity=18` 是源 per-type clamp 无全局上限，不记 bug。`real wave-15 Yeti spawn … anim_walk rate=5.529`→timer0→`state=91 HasObject=false Speed.8 X489.28`；eat 20fps；head/arm/diamond/death 日志都有。`replay_intro_preview_yeti_t0.png`、`replay_street_preview_yeti.png`、`replay_yeti_running_91.png`、`replay_yeti_eating_plant.png`、`…damaged_head_diamonds.png`、`…death_anim.png` 均为本轮新 1280/800 真窗原图。
- **待机/所谓“睡眠”**：原版 Zombie.cpp 没有 Zombie sleep 状态/anim_sleep 调用（sleep只出现在植物 Hypno/Ice 的 mIsAsleep 判定）；Yeti 重玩预览是 `anim_idle`，R160 有 assert。自然 finished profile 捕获帧 0001→0003 中 Yeti 仍在右侧待机且轮廓/嘴脸姿态有变化（不是死图）；运行到 LawnLay/Ready/Battle 后消失，未见 preview 残留。若 lead 指的是别的“睡眠”专有状态，本席只能确认原版无此概念、未发现 Yeti 等待/待机时的停留或错 pose。
- **Yeti 动画的两个限制**：截图使用 R160 文档 §4 的 `SetStormyStateForTest(Flash3,76)` 近透明闪电视觉 hook（Stormy 非 Flash 时全屏黑，属探针显示手段，非产品改状态）；没做完整20→30波自然E2E（R160 直接 SpawnWave15），未验 ApplyBurn/MowDown 残余与成就持久化（机制席范围）。

### 3.6 RAKE 可见 — 产品 PASS（800 + 1280 目检 + 数值），宽屏探针另见 R3-V4
- fresh R161 43 33/0、log：live player Rake/anim_all 8帧，`pos=(460,480)` `z=row*10-1=39`；放置前后真视口差分 828 px，bbox(415,536),(103,33)；触发 T+33 hit、T+200 death，clean pixel f1=770/f20=827/f32=827/f33=828/f40=828。`runs/r3vis_161_43/r3vis_161_43_rake_placed_f0.png` 与 clean `rake_anim_f0/f20/f32/f33/f40.png` 目检耙从平躺到抬起再落下、无残留。
- 169 fresh 虽然 3 条 pixel 断言 FAIL，真窗截图 `r3vis_161_169_rake_placed_f0.png`、`_triggered_f20.png` 清楚可见耙及角度；独立 PIL 差分 1232 px bbox(658,643)-(782,683)，证明不是全屏/镜头抖动。R146 双窗 50/0 回归。
- 限制：RAKE 被铲/被吃 rare edge、被僵尸遮挡时的精确像素、原版 16:9 不存在；本轮只验可见/动画/逻辑断言已全。R161 只跑过 43 自审是明显覆盖债。

### 3.7 Digger tunnel 粒子附着 — 数据/状态层 PASS，**截图逐像素未证**
- fresh R151 双窗 49/0：`r152 spawn: attached digger_tunnel … center=(657.962,490) z=41/actor=41`；40 tick 后 **same node / center=(630.792,490) / dx=-27.17=actorDx / live=8+1**；转 RISING `after=null visibleTunnel=0 rise=(69.5,508) z=42`；LoseAxe→PAUSE detach，RISE_WITHOUT_AXE 新世界 rise at (558.671,508)，TUNNELING 中死亡 detach 全过。旧“只在 spawn 报一次世界粒子不跟随”在状态/位置层已修，回退证据不存在。
- 外部实际 `ParticleEffectState` 模拟（`work/r3vis/numericcheck`）seed 1/2/3/0x12345678 在 40 updates: `live=9 items=9 alpha=0.417..1 bbox 约 x653..719,y465..508`（以中心690,490），说明该数据会产出可见 dirt 项，非空壳。
- **未证/注意**：R151 没打 `ParticleEffectNode.DrawnItemCount` 也没对真实截图做独立粒子像素 mask；本席放大 `work/r3vis/digger43_tunnel_8x.png` 未能清晰把独立尘土像素与脚下重影区分（场景摄像平移使绝对屏幕映射不能直接当结论）。故“粒子在真窗**实际绘制出的尘土像素**”列 UNVERIFIED，不声称完全 PASS；报告不因它新增 FAIL。附着 z/位置/生命周期/anchor 推断为正确。

## 4. 其它未验 / 边界（不计 PASS）

- **原版实机**：未运行 PvZ 原版 exe/录屏；所有“源应”是 PvZ-Portable [S]+既有 EN 证据，不是原版实机逐像素。16:9 专属部分（雾延伸、雨 remap、Yeti wide screenX）没有原版 16:9 可对。
- **分辨率/设置**：只 en、HD off、非全屏、800x600 与 1280x720；未 CN/HD/全屏/1920x1080；未长跑。音频被 runner --mute，声音内容不在本席。
- **流程**：4-10 未从首波自然打到第20/30波/奖励/5-1；R160 用真实LevelScene但 manual Step 直取 wave15; 自然 finished-profile 真窗只跑到 Battle 的早期（14 可用帧）。4-5 R161 不是整关通关。所有其它 W1–W3 角色×状态矩阵未重扫。
- **Digger 其余 R152 §4 自列残项**：`DIGGER_TUNNEL_PARTICLE_R152.md:65-67` 的 (3) type renderOrder offset 压缩仍是项目全局 row*10+1（`ActorRenderOrderRules.cs:34-51`，Digger 源 aRenderOffset=7 无数据映射）；(4) IsWalkingBackwards 的 DYING/BURNED/MOWERED 分支未加；(5) Zombie_surprise attached 仍是一发世界位 OneShotReanim（PAUSE 静止时坐标相同，未单独逐像素证明）。这些是作者已披露的已知非等价，不属于本轮新发现，但门禁严格口径下仍未闭合。
- **HD/CN/全屏/其它历史回归**：前两轮大量旧探针与 UNVERIFIED 没有本轮重扫；不把它们算本轮通过。
- **本报告外部辅助**：`work/r3vis/crop*.py`、`diff_rake.py`、`diff_dust.py`、`diffgrid.py`、`numericcheck` 均为 work 下只读分析（除其自己的输出文件），未入主仓。`r3vis_live410_yeti_preview_169` frame_0000 是外部 helper 的目录启动错误，之后 14 帧正常，不是产品 Issue。

## 5. 证据索引

- fresh 日志：`D:/all/项目/DSH工作区/runs/r3vis_*/run.log`（上述全部 tag；除 `r3vis_161_169` exit1 及 live helper 的 frame_0000 保存 ERROR，其余 exit0）。
- fresh 图：`runs/r3vis_151_{43,169}/r3vis_151_{43,169}_digger_{tunnel_attached_following,rising,stunned}.png`；`runs/r3vis_160_{43,169}/r3vis_160_{43,169}_replay_{street_preview_yeti,yeti_walk_in,yeti_running_91,yeti_eating_plant,yeti_damaged_head_diamonds,yeti_death_anim}.png`；`runs/r3vis_161_43/…rake_*.png`、`runs/r3vis_fog_{43,169}/…full_fog.png`、`runs/r3vis_dave_169/…advice_shovel.png`、`runs/r3vis_159_{43,169}/…`。
- 自然真窗：`runs/r3vis_live410_yeti_preview_169/frames/{frame_0001,frame_0003,frame_0005}.png`、`frames.json`、`run.log`；`runs/r3vis_live15_bowl_{43,169}/frames/{frame_0012,frame_0021}.png`、`frames.json`。
- 放大/差分：`work/r3vis/digger169_rising_bbox.png`、`digger169_stunned_full.png`、`digger43_rising_full.png`、`digger43_tunnel_8x.png`、`yeti169_running_bbox.png`、`yeti169_preview_bbox.png`、`live_yeti_frame_000{1,3}.png`、`digger_tunnel_vs_pre_crop.png`、`diff_rake.py`。
- 数值：`work/r3vis/numericcheck-output.txt`（实际 built `ActorDefinition.GroundShadowWorldX/Y` 与隧道粒子 40 tick 输出）。
- 原版源（全部本地只读）：`work/pvz_research/_src/PvZ-Portable/src/Lawn/Zombie.cpp:9383-9384,9452-9462,9559,9488-9499,5333-5368,6135-6146,5081-5108`；`Challenge.cpp:4833-4850`；`docs/DIGGER_TUNNEL_PARTICLE_R152.md:62-68`；`docs/W4_YETI_REPLAY_R160.md`。

## 6. 立即要做的三件事（建议给 lead）

1. 把 Z_18 的 DrawShadow 特有 X/Y 分支和 Backwards 判定做成**数据化 + 共享 `IsWalkingBackwards` 单一事实源**：修 `ActorSceneBridge.cs:281-287`、`LevelScene.cs:1562-1566`、`ActorDefinitions.cs:508-533`、`actors.json:11456-11465`；补真实 shadow item 坐标断言（STUNNED/WALKING/X+Y），不能只断言 `ShowsGroundShadow`。
2. 在 `ApplyVisualState` 给 Digger 33/35/36 等的 `mPhaseCounter>20` 补 ClipBottomLocal，按源生/死撤销；同一处修 `ApplyMindControlPose` 的 opposite 判定覆盖 Digger 33/36/37 与 Yeti 91（保留 Dancer 特殊式），补 `Sprite.Scale.X<0`/+90 原点/截图（Yeti running, Digger rising/stunned/walking）。
3. 修 `R161RakeProbe.cs:191-193,310-311` 的内容→截图坐标映射后 fresh 重跑 1280x720，把 30/3/exit1 变回 33/0；不要用 800x600 的 PASS 代替宽屏证据。修后再交下一轮独立复验（本轮已 FAIL，不能以“首轮两轮已收口”放行）。

