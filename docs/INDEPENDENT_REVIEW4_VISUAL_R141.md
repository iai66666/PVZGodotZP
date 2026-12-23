# W4 独立验证 #4 — 视觉 / 坐标 / 宽屏派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（本席=视觉/坐标/宽屏，成员 `w4-review4-visual`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=d69c54f0d6b8e1070adf3c04b3d66e5009def203`（d69c54f，round8 第三轮 review 修复后）。开始时 `git status --porcelain` 为空。**只读**：未改 production/test、未 commit；只新增本报告；辅助脚本/差分只在 `D:/all/项目/DSH工作区/work/r4vis`，新运行在 `runs/r4vis_*` 与 `work/runs/r4vis_*`。
> 时间：2026-12-24 02:08–02:22 +08:00。口径同前三轮：`[S]`=本地 PvZ-Portable 源码（`work/pvz_research/_src/PvZ-Portable/src`）；`[P]`=本席本轮 fresh 真窗实跑。未运行原版 exe/录屏，不把 `[S]` 说成实机录像。
> 构建：`dotnet build PVZGodotZP.csproj --nologo -v q` → exit 0，**0 errors / 105 warnings**。`dotnet test tests/PVZGodotZP.Core.Tests/… --nologo -v q` → **1836 passed / 0 failed**。CoordinateGate(187 files) / LevelIdGate(168 files) PASS。

## 0. 结论（先给 lead）

**产品层：通过。** 第三轮视觉 FAIL（R3-V1 Digger 影子、R3-V2 rising clip、R3-V3 反向全身镜像）、仅探针 FAIL R3-V4（R161 宽屏像素区）以及 R3-D1（mSawYeti/preview）、R3-D2（stage0/普通关 RAKE）均已用**新的窗口、新的 tag、独立 profile** 逐项复验；另加 HD、新 seed 424242、zh-Hans 字幕、真实 1920×1080（R161）与 4-10 / 1-1 自然 live 捕获，**未发现新的产品层视觉/坐标/宽屏差异**。

**证据层有 1 项新问题 R4-P1（低严重度、非产品）**：`src/Dev/R162OrdinaryRakeProbe.cs:147-174` 在 `SeekTo/Step` 后**没有 await 渲染帧**就拿 `GetViewport().GetTexture().GetImage()`，所以 `…_ordinary_rake_wave_attract.png` 实际是一张 **Intro 旧帧**（裸土、房名 `r162_wave's House`、无 HUD），不是日志断言的“第一波被耙拉入 row2”画面。该探针的 PASS 断言取自 runtime state（仍成立），raw live 1-1 捕获也已证明真正的 Battle 画面正确（见 §2.5）。如按 FIDELITY_GATES §4「连续三遍零新问题」的严格口径，这一项尚未清零；**产品无需返工，只需在 R162 加 `await Frames(2)` 后重拍并双窗重跑**。

另记两条**探针限制（非产品、非新问题）**：① R151/R160/R141Fog 在 wide 内部 `WindowSetSize(1280,720)`，会覆盖 `--resolution 1920x1080`，本轮 1920 真跑只有 R161（§3）；② `-Locale cn` 不是本作合法 locale（`StartupLanguage.Normalize` 后仍 en），中文复验改用 `zh-Hans`。

## 1. 本轮 fresh 运行（全部 exit 0，原 runner `work/r142-chooser-rerun.ps1 -NoBuild`）

| 新 tag（`runs/…`） | Scene | 800x600 | 1280x720 -Wide |
|---|---|---|---|
| `r4vis_151_{43,169}` | R151SplitStarDiggerProbe | **60/0**，DIGEST tick=1408 spX=200 spMuzzle=61.6 front=0 back=0 starX=280 diggerX=100 state=37 | **60/0**，DIGEST 完全相同 |
| `r4vis_160_{43,169}` | R160World4YetiReplayProbe | **47/0** seed20261213 | **47/0** |
| `r4vis_161_{43,169}` | R161RakeProbe | **33/0** | **33/0**（R3-V4 已修） |
| `r4vis_162_{43,169}` | R162OrdinaryRakeProbe | **13/0** | **13/0** |
| `r4vis_159_{43,169}` | R159World4Level410Probe | **57/0** | **57/0** |
| `r4vis_146_{43,169}` | R146VasebreakerProbe | **54/0**（RAKE 3 次自然放置） | **54/0** |
| `r4vis_fog_{43,169}` | R141FogProbe | **67/0**，DIGEST `F4C94990584C30EA` | **67/0**，DIGEST 相同 |
| `r4vis_dave_{43,169}` | R113LevelFeelProbe `-Mode dave` | 18/0 | 18/0 |
| `r4vis_156_{43,169}` | R156BowlingLayerProbe | 33/0 `zs=7,17,27,37,47` | 33/0 |

parity：R151/R160/R161 的 43 与 169 PASS 行逐行比较，差异只在 `window/visible`、截图 `size`、`screenX`、像素 region 这类窗口量；Gameplay detail 全同。

## 2. 第三轮修复项逐条复验

### 2.1 R3-V1 Digger 地面影子 — PASS
- [S] `Zombie.cpp:9383-9384,9452-9462,9559`：Digger 分支 `Y+5`，前向 `X+17`、`IsWalkingBackwards` `X+14`，最终中心 `Y+97`。
- 实现：`src/Data/GameData/actors.json:11456-11465` Z_18 shadow `offsetX=2 / backwardsOffsetX=-1 / offsetY=105`（+ VisualRoot (15,-8) ⇒ +17/+14,+97）；`src/Level/ActorSceneBridge.cs:281` 与 `LevelScene.cs` house-entry 影子统一传 `ZombieAttackRules.IsWalkingBackwards(state)`；`ActorDefinitions.GroundShadowWorldX/Y` 重命名参数并保留 slope。
- [P] `r4vis_151_169/run.log`：`R3-V1 real STUNNED(36) … item=(23.5,487) expected=(23.5,487)`（X=9.5,Y=390 ⇒ +14,+97），`WALKING(37) item=(24.528,487)`，前向公式 `fwdX=27.528==X+17`；43 窗逐字相同。旧 `+23/+92` 不再出现。
- 说明：本席核对的是**真桥构建出的 GroundShadowItem 坐标**+源码公式；16:9 下图被雾/草纹理掩盖处未做独立影子像素 mask。

### 2.2 R3-V2 Digger RISING clip — PASS
- [S] `Zombie.cpp:6135-6146`：RISING/RISE_WITHOUT_AXE `mBodyY=-mAltitude`，`mPhaseCounter>20` 时 `mClipHeight=-mAltitude`。
- 实现：`src/Presentation/Actors/PlantZombieActors.cs:1893-1906` 在 `State.IsAlive` 且 state 33/35 且 `StateTimer>20` 时设 `ClipBottomLocal = 121+altitude`（scale 用同一水位线式）；≤20 及 Dying 撤。
- [P] `r4vis_151_{43,169}`：entry timer130 alt-120 **clip=1**；timer30 alt20 **clip=141**；timer20 **clip=null**；STUNNED/ WALKING `clip=null`。
- **独立像素核查 [P]**（`work/r4vis/digger_sliver_diff.py` + 目检 `work/r4vis/crop_digger_rising_169.png` / `crop_digger_stunned_169.png`）：16:9 上升帧只在地平线露出极薄一条（含头盔灯），与隧道帧差分 **1615 px，bbox (203,579)-(294,604) 高 25px**；STUNNED 帧同区差分 **9801 px，高 151px**。HD 1280 目检同（`work/runs/r4vis_hd151_169/…rising.png`）。
- 小空白：R151 未单独断言 state 35（RISE_WITHOUT_AXE）的 ClipBottomLocal（同一 else-if 已含 35；该态事件日志有 `state=35`）；本轮未另测该态像素。

### 2.3 R3-V3 反向全身镜像 +90 — PASS（Digger 33/36/37、Yeti 91、MC running Yeti）
- [S] `Zombie.cpp:5333-5368`：`anOpposite=IsWalkingBackwards()`（Dancer/Backup 特例）；`anOffsetX+=90*scale`、overlay `m00=-scale`。`5081-5109`：MC；Digger 33/36/37；Yeti running `!mHasObject`；Digger dying 看 `mHasObject`。
- 实现：`PlantZombieActors.cs:2734-2751` `isDancer ? (dancingIn ^ MC) : IsWalkingBackwards(State)`，`Sprite.Scale.X=-abs(base)`、`Position.X += 90*abs(base)`；共享谓词：`World4Digger.cs:170`（含 Dying/Dead+HasObject）、`ZombieAttackRules.cs:35-37`（MC OR Digger OR Yeti）。方向口径同步：`WalkerComponent.cs:352,915`、`World4BloverBalloon.cs:238`、`World4Pogo.cs:157` 改 OR。
- [P] R151 169：TUNNELING 前态 `scale=1 posX=15`；RISING `1→-1, 15→105`；STUNNED/WALKING `scale=-1 posX=105`；43 同。R160 169：running Yeti `scale 1→-1 posX 15→105`；MC running Yeti `scale=-1 posX=105, x 300.697→301.437`。
- **目检 [P]**：`work/r4vis/crop_digger_stunned_169.png`（镐在右，Digger 面朝右）；`crop_replay_yeti_running_91_169.png`、`crop_replay_yeti_eating_plant_169.png`、`crop43_replay_yeti_running_91.png`（白毛在左、脸朝右；此前 review3 三张都朝左）。`r4vis_151_169_digger_rising.png` 中上升 Digger 也是朝右的 sliver。
- Backup Dancer 仍无 `dancer` 组件（`actors.json` 是 `backupDancer`），按源码它不进 PHASE_DANCER_DANCING_IN，走 IsWalkingBackwards(=MC) 与旧 MC 结果一致，未见回归。

### 2.4 R3-V4 R161 RAKE 宽屏像素区 — PASS（fresh 33/0 双窗）
- 修复：`src/Dev/R161RakeProbe.cs:151` `PixelRegion()` 用 `WsOffsetX + image.Width/visible.Width` 把内容坐标映射到真实截图像素。
- [P] 169 log：`REGION … visible=(1066,600) img=1280x720 origin=(460,480) region=(567,528),(289,192)`；`changedPixels=1243 bbox=(658,643),(124,40)`；mask `f1=1162 f20=1242 f32=1240 f33=1242 f40=1239`。43：region=(340,440,240,160)、changed=**828**、bbox=(415,536),(103,33)、f1=770/f20=827/f32=827/f33=828/f40=828。
- **独立 PIL 复核 [P]**（`work/r4vis/diff_rake.py`，直接对 fresh PNG 全幅差分）：43 828 px bbox (415,536)-(518,569)；169 **1243 px bbox (658,643)-(782,683)**，与 review3 的独立测量一致。目检 `runs/r4vis_161_169/r4vis_161_169_rake_anim_f20.png`（耙在底行 pot 列左、黄柄明显）与 43 同源。
- 真实 1920×1080（见 §3）：region=(851,792),(433,288)，changed=**2787** bbox=(986,964),(187,60)，33/0。HD：changed=1251，33/0。新 seed 424242（rake 落在 **row0**，origin=(460,80)）changed=1239 bbox=(658,163)，33/0。

### 2.5 R3-D2 stage0 / 普通关 RAKE — 产品 PASS；1 张截图 stale（R4-P1）
- [P] R161（4-5）：constructor 后未 step 即 `phase=Intro tick=0 stage=0 pots=15 rakes=1 charges=0 used=1 pos=5,4 phase26 Anim0`；DriveToBattle→`Battle@9050, pots=15, rakes=1 charges=0`；之后自然走到 trigger T、k33 hit、k200 death（fresh 43 log `rake TRIGGERED grid=(5,4) tick=754 counter=200`）。
- [P] R162（1-1，RAKE=1）：Intro 即 `rake placed grid=(7,2) chargesLeft=0 scaryPotter=False tick=0 phase=Intro`；view `ReanimPlayer visible anim_all 8f pos=(620,280) z=19`；profile RAKE 1→0；boot 只比 RAKE=0 多消耗一个 `Rnd(1)`（oracle hash 相等）；`Battle@10380`；自然第一波 tick=1600 `rake ATTRACTING->WAITING pulls zombie row=2 wave=1`，snapshot `Z_01@row2`；chooser 4-1：Let's Rock 时不放，`placedTimeline=7000 phase=LawnLay`，`Battle@12280 col7 row0`。R146：stage0/1/2 三次自然放置 `grid=(5,4),(4,3),(3,3)` tick0/565/927，54/0。
- **自然 live 复核 [P]**：`runs/r4vis_live11_rake_169`（1-1 RAKE=1，16:9）`frame_0008.png` 见 Intro 裸土上 (col7,row2) 的耙，log `rake placed … tick=0 phase=Intro`；`runs/r4vis_live11_rake_battle_169`（`--start-tick=10000`）`frame_0012.png` 见真实 Battle：row2 草地、耙在该行黄柄可见、HUD 正常。⇒ R162 的 battle 画面在产品路径上正确。
- **R4-P1（探针证据，低）**：`runs/r4vis_162_169/r4vis_162_169_ordinary_rake_wave_attract.png` 内容仍是 Intro：裸土、`r162_wave's House`、无 HUD/种子栏，无 Z_01。原因 `R162OrdinaryRakeProbe.cs:147-174` 用 `rt.SeekTo / rt.Step` 推进后未 `await Frames(…)` 就 `GetViewport().GetTexture().GetImage()`（同次 `capture … wave attract frame` 只看 `SavePng==Ok`）。修复：170-174 行前 `await Frames(2)` 再截（并保持 `_tag`/双窗重跑）；运行时断言不用改。

### 2.6 R3-D1 mSawYeti one-shot + Yeti preview — PASS（log + 真窗图）
- [P] R160 169：`killedYeti=True waves=30 w15yeti=1` → `QueueRestartCarryForNextBoard()→queuedLevel=4-10` → 新 LevelScene `saw=True suppressed=True introduced=-1 w15spend=21 yetiWaves=[] killed=False`，preview 18/18、`Z_20x0 actorZ20=0`（`…_restart_suppressed_street_preview_no_yeti.png` 目检无白色 Yeti，鸭子仍1）；该 board `killed=False` 再 queue → 新 board `saw=False suppressed=False yetiWaves=[15] z20=1 preview=19/18`；43 窗同。
- **自然 live [P]**：`runs/r4vis_live410_yeti_preview2_169`（fresh R160 finished profile、`--level=4-10 --start-tick=6000`、16:9）：frames.json Intro→LawnLay→ReadySetPlant→Battle；`frame_0004.png` 目检街景预览 19 只内含白色 Yeti（右中，≈x1130,y390–550）；log `street preview actors=19 … Z_20x1(c=1)`。
- 备注：从 tick0 的自然 4-10 重玩会先停在 `dave variant=stormy-1101` 对白等点击（`runs/r4vis_live410_yeti_preview_169` 24 帧都 Intro/黑底 Dave 手臂）——这是对白阻塞，不是产品异常；用 `--start-tick=6000` 后正常到 Battle。

### 2.7 Fog alpha / 16:9 右缘云 — PASS
- `r4vis_fog_43/169` 各 67/0，DIGEST 相同（`F4C94990584C30EA`, timeline=9780, left=5, rootX 0/133）。169：`copies=2 coveredRight=995.0166 visibleRightLocal=933 singleCopyRight=915.0166 hwBase=625.0166`；43 `copies=1 covered=915 visibleRightLocal=800`；software fog 169 `copies=2 covered=984 wanted=984`；`alphaRangeOk=True`（PopCap fog_.jpg alpha 合成软云）。
- 目检 `runs/r4vis_fog_169/r4vis_fog_169_02_battle_full_fog.png`：最右 1280 全是连续软云、无竖缺口，HUD/Menu 未被遮；43 同。

### 2.8 字幕 / 宽屏居中 — PASS（EN + zh-Hans）
- `r4vis_dave_43/169`：R113 18/0。169：`ADVICE_CLICK_SHOVEL contentRect=(177,522),(446,54) centerContent=400 centerScreen=533 expected=533`；MoreSun `centerScreen=533` 同；目检 `dave_r4vis_dave_169_advice_shovel.png` 底条贯穿 1280、文字居中。
- `work/runs/r4vis_zh_dave_169`（`-Locale zh-Hans`，169）：18/0，`zh=True`；`CLICK_SHOVEL contentRect=(303,540),(200.67,31.89) centerContent=403.33 centerScreen=536.33 expected=533`（墨迹块中心容差内）、MoreSun 537.89；目检 `dave_r4vis_zh_dave_169_advice_shovel.png` 中文“点击拾取铲子！”居中。

### 2.9 回归 — PASS
R159（雨/4-10）57/0 双窗：169 `Visual F2 … stageCam=−87 boardMx=87 offset=0`、`TimelineTick6000 stageCam=247 boardMx=−247 offset=200 spawns=39 live=21`；R146 54/0 双窗；R156 33/0 双窗（zs=7,17,27,37,47）；R141Fog/R113 见上。Core 1836/0；CoordinateGate/LevelIdGate PASS。

## 3. 本轮新方法（相对 review3 增量）

- **HD 开**（1280x720 -Wide -Hd）：R151 60/0、R160 47/0、R161 33/0（pixels 1251）；目检 HD 的 Digger rising/stunned 同构。
- **新 seed 424242**（work-only runner copy 加 `--seed=`）：R160 47/0；R161 33/0 且 rake 从 row4 换到 row0（不同像素 bbox）。
- **真实 1920×1080**：只 R161 未被探针重设窗口（`REGION … img=1920x1080 visible=(1066,600)`）→ 33/0、changed=2787。R151/R160/R141Fog 的 1080 尝试被各自 `WindowSetSize(1280,720)` 拉回 1280（`R151 META … window=(1280,720)`、`R160 PASS … window=(1280,720)`、`R141 scene … window=(1280,720)`）→ **不把它们的 1920 算通过**。
- **zh-Hans 字幕**（见 §2.8）；`-Locale cn` 会被归一化为 en（`LOCALE requested=en`），不计。
- **自然 live 捕获**：4-10 finished-profile 预览（Yeti 图）、1-1 RAKE Intro 与 Battle（两图，见 §2.5/2.6）。
- **独立 PIL 差分**：RAKE 43 828 px / 169 1243 px / 1920 2787 px 的 bbox 与探针一致；Digger rising sliver 1615 px vs stunned 9801 px。
- **4:3↔16:9 PASS detail parity**：normalise tag 后仅窗口量不同。

## 4. 未验 / 限制 / 继承的披露残项（不新增 FAIL）

- 本席未运行原版 exe/录屏；`[S]` 是 PvZ-Portable 本地源+EN 资产口径。
- 未跑整关 30 波 E2E、未从 4-10 第 0 波打到奖励；R160 仍用真实 LevelScene但 manual Step 直取 wave15；自然 live 只到 Battle 早期。R161/R162 亦非整关通关。
- 未扫 W1–W3 全角色矩阵、全屏/断电/多语言全量；HD+1920 未组合；R151/R160 的 1920 被探针限制。
- 继承 Residue（review3 已列、非本轮新增）：①`aRenderOffset=7` 压成 row*10+1（项目全局）；②`Zombie_surprise` 是世界位 OneShotReanim（PAUSE 时坐标相同、非 follow-attached）；③`DIGGER_TUNNEL` 粒子真实绘制像素 mask 仍未证（状态/节点/跟随/脱离/数量/ParticleEffectState 模拟已证）；④R3-V2 的 state35 未单测 clip。
- R113 zh 的 centerScreen 536.33 vs 533 是墨迹 bbox 中心（探针容差通过），目测居中；不是 FAIL。

## 5. 证据索引

- fresh 日志/图：`D:/all/项目/DSH工作区/runs/r4vis_151_{43,169}/`、`r4vis_160_{43,169}/`、`r4vis_161_{43,169}/`、`r4vis_162_{43,169}/`、`r4vis_159_{43,169}/`、`r4vis_146_{43,169}/`、`r4vis_fog_{43,169}/`、`r4vis_dave_{43,169}/`、`r4vis_156_{43,169}/`（各 `run.log` + `*.png`）。
- 额外（work runner 根=work，故在 `work/` 下）：`D:/all/项目/DSH工作区/work/runs/r4vis_hd151_169`、`r4vis_hd160_169`、`r4vis_hd161_169`、`r4vis_s242_160_169`、`r4vis_s242_161_169`、`r4vis_1920_161`、`r4vis_zh_dave_169`（1920 的 151/160/fog 同目录，但被探针拉回 1280，仅记限制）。
- 自然 live：`runs/r4vis_live410_yeti_preview2_169/frames/frame_0004.png`+`frames.json`；`runs/r4vis_live11_rake_169/frames/frame_0008.png`；`runs/r4vis_live11_rake_battle_169/frames/frame_0012.png`；`runs/r4vis_live410_yeti_preview_169/run.log`（tick0 Dave 阻塞对照）。
- 独立分析：`work/r4vis/diff_rake.py`（RAKE PIL）、`work/r4vis/digger_sliver_diff.py`（sliver 差分）、`work/r4vis/parity.py`（双窗 parity）、`work/r4vis/crop_*169.png`、`work/r4vis/crop1920_*`、`work/r4vis/run_all.ps1`、`run_extra.ps1`、`r4vis-runner.ps1`（带 Seed 的 work-only runner copy）。
- 源码：[S] `Zombie.cpp:5081-5109, 5333-5368, 6135-6146, 9383-9384, 9452-9462, 9559`；实现 `PlantZombieActors.cs:1893-1906, 2734-2751`；`ActorSceneBridge.cs:281`；`World4Digger.cs:154,170`；`ActorDefinitions.cs:507-533`；`level/Runtime.ScaryPotter.cs:780,822,857`；`R161RakeProbe.cs:151`；`R162OrdinaryRakeProbe.cs:147-174`。
- 文档：`docs/DIGGER_YETI_REVIEW3_R153.md`、`docs/VASEBREAKER_R141.md` §7、`docs/W4_YETI_REPLAY_R160.md` §8、`docs/DIGGER_TUNNEL_PARTICLE_R152.md`、`docs/FIDELITY_GATES.md` §2/§4/§7、`docs/USER_BUG_LEDGER_W1_W3.md` 全底账、前三轮 `INDEPENDENT_REVIEW{,2,3}_*`。

## 6. 给 lead 的收尾建议

1. 产品层本轮无返工项；R3-V1/V2/V3/V4、R3-D1/D2 可记为 fresh 复验 PASS。
2. 修 R4-P1：`R162OrdinaryRakeProbe.cs:170-174` 截图前 `await Frames(2)`，只重跑 R162 双窗（预期仍 13/0，截图变为真实 Battle）。如要求按门禁「零新问题」连续三遍，这一条修完请再确认；是否重开全区三席由 lead 按门禁裁量。
3. 若下一轮要补 1920：先去掉/绕开 R151/R160/R141Fog 的 `WindowSetSize(1280,720)` 硬设（或把 1080 记成未验），目前 1920 只有 R161 实证。
