# W5-M3 第十七轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m3-review17-mech`（只读机制 / 音频席；未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review17`。
> 项目：`D:\all\项目\PVZGodotZP`；**审定代码 HEAD=`6346d9c5a11d32f0854f4d069adba53dbef58450`（6346d9c，R121 第16轮 MECH-01 / VISUAL-01/02 与用户 UI 反馈全修，并覆盖作者所记 DATA-02 无黄油立即呈现）**。开工 `git status --short` 为空；本席未改 production/test/data、未 commit，仓内只新增本文件。落盘前看到并行 DATA 席新增的未跟踪报告，不是本席改动。
> 范围：只验 **5-3 / 5-2 / 5-1边界 / R121 全链**，**首通**。W5 finished-adventure replay 按 WORLD5_SCOPE §8.11/§8.12 明确 deferred；磁力吸 Z22 Ladder 按 §8.12 defer 到 M4 前、不阻断 M3，均未声称已修、不计 PASS/FAIL。未重扫 4-1 之前或第四大关旧全量。
> 原版：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称「源」，行号基于该快照）。证据根：`D:\all\项目\DSH工作区`（未写全路径的相对此根）。本轮 scratch=`work\w5-m3-review17-mech-r141\scratchproj`。
> 已读：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` §0/§2/§8（含 §8.11/§8.12）；`docs/W5_M3_R121.md` 全文、R105..R120 的关键修法/结论；`INDEPENDENT_W5_M3_REVIEW1..16_{MECH,DATA,VISUAL}_R141.md` 逐轮结论、REVIEW16 MECH/DATA/VISUAL 全文要点；`W5_M2_REVIEW15..17_MECH_R141.md` 结论。仓内/常用 work 目录未定位到题述合并文件 `W5_M3_R105-R121.md`，本席改读逐轮原文及前轮报告，不伪称读取该合并文件。

## 0. 结论（先给 lead）

**PASS — W5-M3 第十七轮机制 / 音频席（HEAD 6346d9c，首通范围）：未确认新的产品级 FAIL，新 FAIL = 0。**

- **R121 的 R16-MECH-01（stale EatRestartPending）与 R16-VIS-01/02（无黄油破盾当 tick 立即呈现、pending 跨餐污染）修经源码对账 + fresh 官方双窗 + 本席新 seed 独立真窗复验成立**：无黄油真实桥破盾后立即 `anim_eat/cursor0/blend20 active`，下一 tick `.345/.015/blend19`；有黄油同 tick 仍停 20，冻结 k1=19..k20=0；离 Attacking 的 StopEating 在 simulation 内先清 pending，下一餐首拍为 20 非 19。
- **R121 的 Bungee 预览层修成立**：源 `CutScene.cpp:181-189` 明确普通预览 `RENDER_LAYER_LAWN`、Bungee `RENDER_LAYER_GROUND`；项目实测 preview Bungee root5 + 可见 arms 相对+2 = 7，低于全部普通预览最小8，且战斗 Bungee 的 RowBandZ 未改。
- **R121 的 chooser warning native LawnDialog 自动尺寸/石头按钮/字体/EN-CN 链成立（按官方真窗实测）**：EN SUN 413×308@(193,146)，EN ROOF-after-YES 413×254@(193,173)，CN ROOF 413×254；按钮 y308→374/y254→347，均163×46；EN DwarvenTodcraft24/15 + cn36/cn15 字体、原版 9 片 dialog frame+header、StoneButton、键盘与鼠标命中链在 M2 139项内 PASS。**仅登记一条视觉排版候选 OBS-17-M-01（正文水平中心源应 −5px，交 VISUAL 席裁定，不计机制 PASS/FAIL，见 §4）。**
- **fresh 主仓六跑全绿**：R105 M3 双窗各 **108/0**；R93 M2 双窗各 **139/0**；R49 M1 边界双窗各 **144/0**、digest 同；Core **1999/0/0**；build **0 errors / 0 warnings**；CoordinateGate / LevelIdGate PASS（205/185 files）、git diff --check exit0。
- **本轮新角度（非复读作者结果）**：在仓外 scratch 从 HEAD 全量 source 镜像后新写 `W5Review17MechR121Probe`，用未用过的 fresh seeds 2026121717–1720 在 800×600 与 1280×720-Wide 真窗各 **43/0**；独立验证无黄油即时同步、额外同tick Sync 不二次扣、无黄油逐 tick 恰一次、伤害→黄油保持20，以及「直接 sim 破盾→整格消失→下一餐」由 simulation 状态先清 pending 的 A0=20。
- **音频**：`git diff 9892dd8..HEAD -- src ':!src/Dev'` 没有 Audio/PlaySfx/PlayFoley/PlaySample/PlayMusic/CueLog/PlayCue/Rng/Random 变更；fresh M3 双窗 R108 命中/落地音频与 R106 `ladder_zombie.ogg` 恰一次仍 PASS；M2 R97 警告按键音频仍 PASS。全部 Godot 跑 `--mute`，未作实声听感/录波 PASS，本轮无新音频 FAIL。

## 1. R121 改动 / 原版规则静态对账（HEAD 6346d9c，基线 9892dd8）

### 1.1 R16-MECH-01 / R16-VIS-02：stale EatRestartPending 清理
- 源 `Zombie.cpp:8869-8877` DetachShield(LADDER)：`mZombiePhase=NORMAL`，`mIsEating` 时 `PlayZombieReanim("anim_eat", LOOP, 20, 0.0f)`，否则 `StartWalkAnim(0)`。故 pending 只是 `mIsEating` 餐内破盾的一次视觉重启动；餐结束/死亡/移除后绝不能带到下一餐。`Reanimation` blend 每100Hz无条件−1、rate0 不减的既有源核对沿用第15/16轮（R119/R120）已成立上下文。
- 全仓 non-Dev `EatRestartPending` 26处、`EatingActive=false` 15处逐处核对：spawn reset `ActorInstance.cs:665`（同一 reset 的 :724 设 EatingActive=false）；破盾置位唯一在 `ActorInstance.cs:1076`；`ActorInstance.cs:1212`（致死）、`:1280`（ApplyBurn）、`:1325`（DieWithLoot/remove）、`:1508`（BeginDeath）、`:1668`（BeginMowerSquash）；`WalkerComponent.cs:329` HeadDropped pre-beat、`:384` StopEating/无食物、`:419` 新真实吃拍；`LadderComponent.cs:22` BeginClimb、`:63` TryStopForLadder、`:238` 进入 PLACING。上述清除均与离开 Eating/Attacking 的同一处配对，未再发现 `EatingActive=false` 后仍可保留 pending 的旧出口。
- 所有非 Dev `Phase`/destructor 出口再核对：当前5-3可走到的死亡/灰烬/移除/小推车/climb/placing 打断均已包含；`WalkerComponent.cs:759` 咀嚼同类用 `DamageFlags.BypassShield`，不能写 pending；`Snorkel/Bobsled/Zamboni` 伤害不入5-3；`KillAllZombiesInRadiusRequest` 直调为 W4 Jack（非5-3 allowed/池）。`NightPlantComponents.cs:433` Ice-shroom 直调 sim 伤害是唯一未走桥的存活伤害旁路，但同函数前面已令 `IceTrapTicks>0`，本 tick ActorSimulation.Step :301-320 及 Walker TickActions :234 因 `Immobilized` 跳过吃拍（不走 :419 清 pending），再于该 tick Sync 的 frozen 分支前消费；且5-3屋顶白昼 Ice-shroom 默认睡、5-3池尚无 Coffee Bean，M3 不构成可达漏口。静态核对，不计动态PASS。
- 结论：R121 针对第16轮「餐被打断 pending 残留致下一餐 A0 19」的修复覆盖 StopEating/离 Attacking 的真实路径；R16-VIS-02 的 20快照缺失不再可达。

### 1.2 R16-VIS-01 / R16-DATA-02：无黄油破盾当 tick immediate presentation
- 源 `Zombie.cpp:8870-8873` 在破盾命中本 tick 的 `DetachShield→PlayZombieReanim` 立即置 `anim_eat` frame0/blend20（PlayReanim→StartBlend20），并不等下一 `UpdateReanim`；源命中发生在当 tick 的 zombie Update→UpdateReanim 之后。
- 项目 `ActorSceneBridge.cs:1710-1733`: `ActorSimulation.ApplyDamage` 返回后若 `actor.State.EatRestartPending` 为真，立即 `actor.SyncVisualFrame()` 一次；`ApplyShieldOnlyDamage` :1742-1749 同样。`PlantZombieActors.cs:2201-2202` 在 frozen 分支前消费 pending；`ConsumePendingEatRestart` :2565-2574 用 `SeekEatFrame(0, ..., forceRestart:true)`→`ActorSprite.cs:1125-1139` StartBlend20、switched 不 Step。R119 的 `_lastBodyBlendHostTick` mark 仍保留，因此后续同 tick `ApplyButterToActor→Sync` 的 frozen 分支不二次扣。
- 现路径顺序：命中 tick 的 projectile `/LevelRuntime.Update.cs:626-628` 在 Bridge.Tick（已含本 tick 普通吃 Sync）之后；即 immediate Sync 给出20；无黄油下一 tick 的普通 `SeekEatFrame(.015)` 步进到19；有黄油下一 tick 冻结分支只步进一次。与源时间线一致。新增 Sync 只在 pending 为真时触发，非破盾/非吃食伤害没有额外 Sync/计时或 RNG 影响。

### 1.3 追加用户问题：Bungee 选卡预览 Z 应低于普通预览
- 源 `CutScene.cpp:181-189`: 所有 preview 先得 LAWN bucket offset `(gridX%2)*2+gridY*4`，紧接着 Bungee 被明确重写为 `MakeRenderOrder(RENDER_LAYER_GROUND,0,0)`，`mRow=0, X=gridX*50+950,Y=50`。源 Board sort 按 mZPos 升序/正向 Draw，GROUND(200000) 低于 LAWN(300000)，故 Bungee 应在普通预览下。
- 项目 `ActorRenderOrderRules.cs:43-46` 新增 `PreviewZIndexFor`；`ActorSceneBridge.cs:379-389` 用最终 `State.Y`（:379 已把 request.WorldX/Y 设为 jitter 后 State）——普通仍 `5+clamp(Y/20,0,40)`，Y≥70 的地面街景预览最小8；Bungee preview root=5，`BungeeArmsOverlay` 相对+2 → 有效7；`BungeeCord` −1 → 4；`BungeeTarget` 仅 `!IsPreview` 显示（PlantZombieActors.cs:2820-2830），故 preview 没有更高的 target 层。非 preview Bungee 仍走 `BattleZIndex`，未改 State.Row/mY/hit/tooltip。
- 官方 M2 双窗 :1911/:1919 实际节点实测 root=5、arms visible、armsZrel=2、effective7、10个普通预览 min=8、全部普通公式一致；Bungee State.Row/y=0/50，near-hit/tooltip 仍选 BUCKETHEAD 的旧断言通过。未发现新 Z 回归。

### 1.4 R121 选卡警告 native LawnDialog（EN/CN、SUN/ROOF）
- 源 `SeedChooserScreen.cpp:556-565` 用 `LawnMessageBox(DIALOG_CHOOSER_WARNING,[DIALOG_WARNING],msg,[DIALOG_BUTTON_YES],[REPICK_BUTTON],BUTTONS_YES_NO)`；触发顺序 :610-662（无太阳→SUN；屋顶且已拥有 FLOWER_POT 但没带→ROOF）。项目队列/索引/YES→下一条/NO→留在 Chooser 的 R95-R98 旧链在 fresh M2 139/0 中仍 PASS。
- 源 `LawnDialog.cpp:38-54` insets(36,35,46,36)+font24/15+gold(224,187,98)；`:99-155 CalcSize`：初始宽82+ceil(header StringWidth)，最小320（107+120+93），高 base116 +（header行高−ascentPadding +10）+ 有正文（wrappedHeight+30）+ mButtonHeight24，按93x54向上取整、最低254（97+112+45）；`:237-273 Resize` 按钮 areaX=31、areaY=h−80、areaW=w−74、两按钮 gap10、min width71、按46取整、高46；`LawnApp.cpp:1956-1958 CenterDialog` 用 BOARD_WIDTH/HEIGHT800x600 居中。R121 `LevelScene.SeedChooser.cs:1181-1230` 的 x/y/w/h 与这些公式逐项相符（EN SUN413x308、ROOF413x254、按钮163x46）。
- 源 `LawnDialog.cpp:300-382`：9片 dialog tiles+1片dialog_header，3/3/3分块、header在 `(w−187)/2−5`；标题 `WriteCenteredLine`，正文默认 mTextAlign=0→`WriteString` justification0 在 x+38/w−86 的矩形内居中（`Graphics.cpp:755-763,370-382`）。R121 `LevelScene.SeedChooser.cs:1240-1277` 改调现有 `DrawNativeDialogFrame`（`LevelScene.cs:4878-4935`，对应源9片+header；不是13片，R121文字“13片”是误计，实现本身未漏所需片）与 `DrawStoneButton`（:4942-4954→`StoneButtonArt`）；标题/正文是屏幕居中路径，正文水平差见 OBS。
- 按钮/字体/hover/down 状态：EN `DwarvenTodcraft24`/`15`、`DwarvenTodcraft18GreenInset/BrightGreenInset`；CN `cn36`/`cn15` 黑 outline gold fill+cn19 绿字；46高真实石头按钮、YES左/NO或Re-pick右、按下只在该 hover rect 内。官方 M2 :194/:912（1280 :194/:919）双窗 PASS；CN 实测 `WARNING_LAYOUT rect=(193,173,413x254) ... lines=1 maxLineWidth=192 ... title=cn36 body=cn15 button=cn19 black-inset/green`；EN SUN lines3 max307，EN ROOF lines2 max284。
- `LevelScene.SeedChooser.cs:1037-1065` 缓存 rect 由 Show/Clear/Reset 重新 Layout/清空；pointer down/up、键盘 Y/Space/Enter/Esc/N、audio on down-only 仍走同一 rect 与 WarningYes/No 状态（旧M2断言在139内）。未发现 rect/queue 状态错配或新音频调用。

## 2. 本轮 fresh 主仓实跑（本席自跑，不是引用作者/并行席）

工作根 `D:\all\项目\DSH工作区`；全程真 Windows 窗（非 headless）、`--mute`、每 tag 独立 APPDATA/LOCALAPPDATA/TEMP/profile、Locale en、HD=false、非全屏；800×600 默认，1280×720 `-Wide`。runner：`work\r142-chooser-rerun.ps1`（M3/M1）和 `work\r142-chooser-rerun-r13data.ps1`（M2，同前轮CN/profile夹具；通用runner的locale/en注入会覆盖CN段故不用于M2）。全部 exit0、timedOut=False。

| 检查 | 结果 | 日志（相对 DSH工作区）及 SHA256 |
| --- | --- | --- |
| fresh solution build（M3 800 内） | **0 warning / 0 error**，84 B | `runs\w5m3r17mech_m3_800\build.log`；`FBD158BCFC7850D2765D4993DB8C6A9FDF76251BCB7B4DF700800AA5F245F3F2` |
| R105 5-3 800×600 | **108 pass / 0 fail**；`:717` SUMMARY | `runs\w5m3r17mech_m3_800\run.log`；132364 B；`E6A673DAE9E51C01F2240FC924DD7BEF45AF0C93C019EEE451667AEAFA213973` |
| R105 5-3 1280×720-Wide | **108 / 0**；`:717` | `runs\w5m3r17mech_m3_1280\run.log`；132360 B；`B86B34738B794602FFEA45B2725876D3B2D51B4A73E64BB9A972874545950288` |
| R93 5-2 chooser（EN/CN段+预览）800×600 | **139 / 0**；`:3172` | `runs\w5m3r17mech_m2_800\run.log`；604163 B；`9F58A11177AECC29F43E108B851F6C859A78EAA15F856CF9C3C2DE7E40F7934D` |
| R93 5-2 chooser 1280×720-Wide | **139 / 0**；`:3180` | `runs\w5m3r17mech_m2_1280\run.log`；605116 B；`ED5E943BA70945DA9184F08D9916AA8C4D0505AB670BB6BC647C52BCBFF22B7B` |
| R49 5-1边界 800×600 | **144 / 0**；VALUES 91/0；digest `9C054AD5209480E2` len1068 | `runs\w5m3r17mech_m1_800\run.log`；429263 B；`D6666778B9C24C7375EA697405766C08A8B512BB226AAD9559A042CDAD0394CC` |
| R49 5-1边界 1280×720-Wide | **144 / 0**；VALUES 91/0；同 digest | `runs\w5m3r17mech_m1_1280\run.log`；429276 B；`71B467CDDDBC62FD8694AF3B4EF0C86CB43B87B42F67C1F9556144F20404B895` |
| Core full（`dotnet test ... -c Debug --no-build --nologo`） | **1999 passed / 0 failed / 0 skipped**，exit0，15 s | `work\w5-m3-review17-mech-r141\core-full-tests.out`；334 B；`F0730953B3D7A737521E98DFCCDB7FF057B0B352951125AC491FED9BCB544981` |
| CoordinateGate / LevelIdGate | PASS（205 files）/ PASS（185 files） | `work\w5-m3-review17-mech-r141\coordinategate.out`、`levelidgate.out` |
| git diff --check HEAD | exit0，空 | `work\w5-m3-review17-mech-r141\diffcheck.out` |

- fresh M3 R121/R120 pins：800/1280 `:687` R120/R121 同tick破盾→黄油：破盾后已 `afterDamage clip=anim_eat cursor0 blend20/True`，butter 后 `postBlend=20/True` `auto=False` `counter400`，冻结 `k1=19A,k2=18A,k18=2A,k19=1A,k20=0,k30=0,k399=0,k400=0,k409=0`，`bad=False`；`:702` stale pending：direct sim 后 pendingTrue，整格 SUNFLOWER+POT 清空，下一 Step `Walking/EatingActivefalse/pendingfalse/EatTime0/EatLast−1`，新餐 `A0clip=anim_eat A0blend=20/True A0eat=.015 A0cursor=.345 A1=19/True`；`:713` 无黄油 immediate：`immClip=anim_eat immCursor=0 immBlend=20/True immPending=False`，`t1Clip=anim_eat t1Cursor=.345 t1Eat=.015 t1Blend=19/True`，`t2Blend=18`。
- fresh M2 R121 pins：EN native warning 与 CN native warning 双窗 PASS（:194/:912，1280 :194/:919）；preview Bungee `rootZ=5 armsZrel=2 armsVisible=True armsEff=7 minOrdZ=8 ordinary=10 formula=True`，普通清单 `BUCKETHEAD:8,CONEHEAD:10,POLEVAULTING:12,ZOMBIE:17,21,22,24,25,26,27`，双窗同值（800:1911，1280:1919）。
- fresh M1 两窗 `R49 VALUES ... pass=91 fail=0 potCount=25 ... awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`，battleHash 相同 `9C054AD5209480E2` len1068。R121 无数据/存档改动；仅回归。

## 3. 本轮新角度：仓外独立 scratch 双窗真窗（fresh seeds 2026121717–1720）

- scratch `work\w5-m3-review17-mech-r141\scratchproj`：从 review16 MECH scratch 复制，`src` 用 `robocopy /MIR` 从主仓 HEAD 全量镜像，随后只新增 scratch 内 `src\Dev\W5Review17MechR121Probe.cs/.tscn`；关键6个 R121 production 源文件 SHA256 与主仓逐一相等：ActorInstance `BD6433D2…9AE51`、Walker `5284C5EE…F021`、Ladder `9A4D4461…D21984`、ActorRenderOrderRules `9DC4D979…2184`、ActorSceneBridge `1168826C…0A25A`、LevelScene.SeedChooser `9AE45276…2AC0`。`.godot`/`assets_local` 为指向既有 review15/16 scratch 的 junction；不改主仓。
- 独立 runner `work\w5-m3-review17-mech-r141\run-scratch.ps1`，同一隔离口径，场景 `res://src/Dev/W5Review17MechR121Probe.tscn`；真实5-3 LevelScene、pointer 选六卡→Battle、`SpawnZombieAtForTest("Z_22",330,row0)`、真 `rt.Step()`、真 `IActorCombatBridge`、读真实 `Actor.Sprite.Body.CurrentAnimation/Cursor/MaxBlendCounter/HasActiveBlend/AutoAdvance`。scratch build exit0、**168 warnings / 0 errors**、22.70 s（`work\w5-m3-review17-mech-r141\runs\w5m3r17mech_indep_800b\build.log`，86 B，`E498D6E2471F1A4DA312DC3B073F882971F7EFE1CAB0438EBC094E002FF0766B`）。
- **独立 fresh-angle 结果（最终取 800b / 1280）**：

| tag | 结果 | 日志与 SHA256 |
| --- | --- | --- |
| `w5m3r17mech_indep_800b` 800×600 | **43 pass / 0 fail**，exit0，`:884` | `work\w5-m3-review17-mech-r141\runs\w5m3r17mech_indep_800b\run.log`；190445 B；`1F693B2741890BE857B5BACE8D20C9E4CCABB8D58DE282E1053A8FC936686385` |
| `w5m3r17mech_indep_1280` 1280×720-Wide | **43 / 0**，exit0，`:884` | `work\w5-m3-review17-mech-r141\runs\w5m3r17mech_indep_1280\run.log`；190474 B；`52DED8A4A8FCFB1C79406070AB9C52BDE10BC4C6A971BCF7D90B3C81B2762601` |

**实读（两窗同值，关键行）**：
- 无黄油 R17NoButterA seed2026121717（B seed2026121720）：steady `anim_laddereat cursor=11.3849945 eat=.49499977 blend0` → 仅调 `ApplyDamageToActor(handle,500,Normal)`，**不手动 Sync**：`hit=False clip=anim_eat cur=0 blend=20/True pending=False eat=0 stateOk=True`（800 `:226,:878`）；再额外同tick `SyncVisualFrame`×3 仍 `blend=20/True`（:228）；下一自然 `rt.Step()`：`clip=anim_eat blend=19/True eat=.015 cur=.345 frames24 pending=False eating=True`（:229）；其后 k1..k24 = `19,18,17,16,15,14,13,12,11,10,9,8,7,6,5,4,3,2,1,0,0,0,0,0`，`eat=.3599999`（:230）。
- 有黄油 R17ButterA seed2026121718：仅 damage 后 `dmgClip=anim_eat dmgCur=0 dmgBlend=20/True`；再 `ApplyButterToActor`：`postClip=anim_eat postCur=0 postBlend=20/True auto=False counter400`；同tick再 Sync×2 仍20；冻结 `k1=19,k2=18,k18=2,k19=1,k20=0,k30=0 frozenBad=False counter=370 c30=anim_eat eat30=0`，仍 Attacking/EatingActive（:442-445）。
- Stale pending R17StaleA seed2026121719：col2 SUNFLOWER steady，另在 col1 预置盆真种 SUNFLOWER；**仅用 `ActorSimulation.ApplyDamage(z,500,Normal,br)` 直接置 pending**（不走桥、不 Sync）：`pendingTrue shield0 carryFalse EatingActive Attacking EatTime0`；整格 P_34+P_02 被真桥清掉后，直接 `ActorSimulation.Step`（隔离下一 Sync）得到 `afterStep phase=Walking eating=False pending=False eat=0 last=-1`（:662）；Sync 后自然走到 col1 下一餐首 Attacking tick `pending=False clip=anim_eat blend=20/True cursor=.345 eat=.015 phase=Attacking`（:666）、下一tick `clip=anim_eat blend=19/True`（:668）。A0 时 `EatingActive=False` 是源 R112 已建立的 pre-beat Attacking 姿态（真正吃拍才置 mIsEating），**不是产品偏差**。

**探针自校透明记录**：首次 `w5m3r17mech_indep_800`（未进最终证据）为 **41 pass / 2 fail**（`work\w5-m3-review17-mech-r141\runs\w5m3r17mech_indep_800\run.log`，191210 B，SHA256 `FA8942C1C3925AD7205E39637DC4E0A15B51D4C99C358273E3163833B6889E7E`），两条 FAIL 都是本席探针把「下餐首 Attacking 画面」误要求 `EatingActive=true`，实际读数为 `phase=Attacking eating=False pending=False clip=anim_eat blend20/True cursor.345 eat.015`，动画值全对；按 R112 源语义改为仅断言画面态后，重跑 `800b` 与 1280 各43/0。这次自校只改仓外 scratch probe 的 oracle，不改主仓产品/测试；初跑 41/2 保留为自校记录，**不计产品 FAIL**。

## 4. 非阻断观察（交 VISUAL/lead，不计本席 MECH FAIL）
- **OBS-17-M-01（视觉排版候选）**：源 `LawnDialog::Draw` 的正文矩形（`LawnDialog.cpp:370-382`）为 x=+38、width=w−86；`Graphics::WriteString` mTextAlign=0 的居中（`Graphics.cpp:755-763`）中心在 **dialog中心−5px**。项目 `LevelScene.SeedChooser.cs:1250-1269` 把标题与正文都直接以 dialog `centerX` 居中，故新警告正文相对源**偏右约5px**（标题 `WriteCenteredLine` 以dialog中心是对的）。现有 Pause/Restart 等兄弟对话框也沿用 dialog中心约定，而 `ProfileDialogOverlay.cs:1099-1109` 在 x+38/w−86 内居中更贴源；属跨对话框既有 UI 排版约定/新警告的具体视觉差异。本席没有真窗像素测量来定产品 FAIL，**交视觉席裁定**，不把它作为机制/音频 PASS 的遮挡。
- R121 报告中“13片 dialog_*”是措辞误计；实际实现按源只画9片常规 dialog_*（tl/tm/tr/cl/cm/cr/bl/bm/br）+ dialog_header（tallBottom=false），源 `LawnDialog::Draw` 正是这一组；bigbottom 三片在不 tallBottom 时不画。无功能缺陷。

## 5. 音频面（本轮静态 + 官方断言）
- `git diff 9892dd8..HEAD -- src ':!src/Dev'` 过滤 Audio/PlaySfx/PlayFoley/PlaySample/PlayMusic/CueLog/PlayCue/Rng/Random 等：**无匹配**；R121 的 production 改动仅机制状态、预览Z、warning绘制/布局，没有新增/删除音频、随机数或数据。diff `src/Dev` 里的 Audio/Rng 命中只是更新后的 probe 断言/变量，不是播放逻辑。
- fresh M3 双窗 :254 R108 KERNEL/BUTTER命中音频（kernel_splat only / butter only，含 targetless地面）与 :479 R106 ladder摆放完成恰一次 `ladder_zombie.ogg` 均 PASS；fresh M2 139内旧 R97 warning pointer down-only gravebutton、release-outside取消、键盘静音等断言全 PASS（R121只改 Layout/绘制/命中缓存，未改音频调用）。
- 未作实声听感、录波、音量/限流长跑；全部 Godot 实跑 `--mute`。本轮无新音频 FAIL；不把 `--mute` 当听感 PASS。

## 6. 已做 / 未做 / 边界 / 最终判定
- **已做**：读 R121/source/前轮；全仓静态 pending 生命周期与旁路审查；fresh build + 官方 M3/M2/M1 双窗六跑 + Core 1999 + 两门禁 + diffcheck；仓外 scratch mirror HEAD、fresh seeds 独立 800/1280 43/0；音频 diff/断言。未重扫 pre-4-1/W4旧全量。
- **未做/不冒称 PASS**：未实跑 validate-data/golden/selftest/capability（R121作者报告中的这些数字不是本席实跑）；未自然20波打完整关/奖励/存档；未跑 HD/全屏/1366第三窗/独立 CN 新seed；未实声听感。scope 外 finished W5 replay 与磁力×Z22 Ladder 继续 deferred，未修未计 PASS/FAIL。
- **最终判定：PASS — W5-M3 第十七轮机制 / 音频席（HEAD 6346d9c，首通范围），新 FAIL=0。** R16 的 MECH-01 与 VISUAL-01/02 三项根因（stale pending、无黄油当tick呈现、跨餐 blend）已 fresh 双窗 + 新 seed 独立复验成立；R121 Bungee预览层、chooser警告自动尺寸/按钮/字体/EN-CN 官方链成立；无新音频 FAIL。OBS-17-M-01 的正文5px候选交视觉席；本席未改 production/test/data、未 commit，仓内仅新增本文件。
